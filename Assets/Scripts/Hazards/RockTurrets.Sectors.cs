using System.Collections.Generic;
using UnityEngine;

public sealed partial class RockTurrets
{
    // The mine has unlimited lateral travel. Fix the edge of a wall mount in
    // world space when its row first comes into view, never to the moving camera.
    private const int SectorRows = 32;
    private const int RememberedSectors = 128;
    private readonly Dictionary<int, Vector2Int> sectorCenters = new();
    private readonly Queue<int> sectorOrder = new();
    private int SectorOffset => (int)(placementSeed % SectorRows);
    internal int ActiveLimit => player.MaximumDepth >= 8500f ? 9 :
        player.MaximumDepth >= 6000f ? 7 : player.MaximumDepth >= 3000f ? 5 : 3;
    private int SingleLimit => ActiveLimit - (player.MaximumDepth >= 3000f ? 2 : 0);
    internal int GroupedCount
    {
        get { int count = 0; foreach (var t in active) if (t.Deposit.HasValue) count++; return count; }
    }
    internal int WallCount
    {
        get { int count = 0; foreach (var t in active) if (t.WallSide != 0) count++; return count; }
    }

    private void ClearSectors()
    {
        sectorCenters.Clear();
        sectorOrder.Clear();
    }

    private void RememberSector(int key, Vector2Int center)
    {
        if (sectorCenters.Count >= RememberedSectors)
            sectorCenters.Remove(sectorOrder.Dequeue());
        sectorCenters.Add(key, center);
        sectorOrder.Enqueue(key);
    }

    private bool CanTelegraph(Turret turret)
    {
        int simultaneous = 0;
        foreach (var candidate in active)
        {
            if (candidate == turret || candidate.Phase == Phase.Idle) continue;
            if (candidate.Deposit.HasValue && candidate.Deposit == turret.Deposit) return false;
            if (++simultaneous >= 2) return false;
        }
        return true;
    }

    private bool GuardedPrize(Vector2Int cell)
    {
        foreach (var turret in active) if (turret.Deposit == cell) return true;
        return false;
    }

    private bool InFormationRow(int y)
    {
        if (player.MaximumDepth < 3000f) return false;
        int row = (SectorOffset - y) & (SectorRows - 1);
        return row <= 7 || player.MaximumDepth >= 6000f && row >= 16 && row <= 22;
    }

    private bool CanFormSectors()
    {
        if (player.MaximumDepth < 3000f) return false;
        // Do not turn a single-kind forecast into an entire formation.
        int unlocked = 0;
        foreach (int depth in runUnlockDepths) if (depth <= player.MaximumDepth) unlocked++;
        return unlocked >= 2;
    }

    private void RefreshSectors(Vector2Int playerCell, Vector2Int center, int width, int height)
    {
        for (int y = center.y + height; y >= center.y - height && active.Count < ActiveLimit; y--)
        {
            if (y >= 0 || !InFormationRow(y)) continue;
            int row = SectorOffset - y;
            bool wall = row % SectorRows >= 16;
            int key = row / (SectorRows / 2);
            int side = (Hash(new Vector2Int(key, 1)) & 1) == 0 ? -1 : 1;
            if (sectorCenters.TryGetValue(key, out var saved))
            {
                if (y != saved.y || Mathf.Abs(saved.x - center.x) > width + 1) continue;
                if (wall) TryPlaceWall(saved, side, playerCell);
                else RestoreGuards(saved, playerCell);
                continue;
            }
            if (y > playerCell.y - 2) continue;
            if (wall)
            {
                for (int dx = width; dx >= Mathf.Max(1, width - 2); dx--)
                {
                    var anchor = new Vector2Int(center.x + side * dx, y);
                    float edge = (World(anchor).x - worldCamera.transform.position.x) * side;
                    if (edge + CellWidth * .75f > worldCamera.orthographicSize * worldCamera.aspect ||
                        !OnScreen(anchor) || !TryPlaceWall(anchor, side, playerCell)) continue;
                    RememberSector(key, anchor);
                    break;
                }
            }
            else
            {
                int sign = (Hash(new Vector2Int(0, y)) & 1) == 0 ? -1 : 1;
                for (int i = 0; i < width * 2 - 1; i++)
                {
                    int dx = (i + 1) / 2 * (i % 2 == 0 ? sign : -sign);
                    var prize = new Vector2Int(center.x + dx, y);
                    if (!OnScreen(prize + Vector2Int.left) || !OnScreen(prize + Vector2Int.right) ||
                        !TryPlaceGuard(prize, playerCell)) continue;
                    RememberSector(key, prize);
                    break;
                }
            }
        }
    }

    private Kind? DeviceAt(Vector2Int cell, Kind? avoid = null)
    {
        int start = (int)(Hash(cell) % (uint)Tints.Length);
        Kind? fallback = null;
        for (int i = 0; i < Tints.Length; i++)
        {
            int id = (start + i) % Tints.Length;
            if (id == (int)Kind.Arc || id >= runUnlockDepths.Length || player.MaximumDepth < runUnlockDepths[id] ||
                bodies == null || id >= bodies.Length || bodies[id] == null) continue;
            if ((Kind)id != avoid) return (Kind)id;
            fallback = (Kind)id;
        }
        return fallback;
    }

    private bool TryPlaceGuard(Vector2Int deposit, Vector2Int playerCell)
    {
        if (player.MaximumDepth < 3000f || active.Count + 2 > ActiveLimit ||
            grid.VisibleRockTypeAt(deposit) is not (2 or 3 or 10 or 17 or 20) ||
            !grid.IsEncounterRock(deposit) || grid.IsEncounterReserved(deposit) ||
            reinforcedRocks.ContainsKey(deposit) || (mines != null && mines.HasMine(grid.WorldAt(deposit)))) return false;
        Vector2Int left = deposit + Vector2Int.left, right = deposit + Vector2Int.right;
        if (!HostAvailable(left) || !HostAvailable(right)) return false;
        RestoreGuards(deposit, playerCell);
        return occupants.ContainsKey(left) && occupants.ContainsKey(right);
    }

    private void RestoreGuards(Vector2Int deposit, Vector2Int playerCell)
    {
        Vector2Int left = deposit + Vector2Int.left, right = deposit + Vector2Int.right;
        var first = DeviceAt(left);
        AddGuard(first, left, deposit, playerCell);
        AddGuard(DeviceAt(right, first), right, deposit, playerCell);
    }

    private void AddGuard(Kind? kind, Vector2Int cell, Vector2Int deposit, Vector2Int playerCell)
    {
        if (kind.HasValue && active.Count < ActiveLimit && TrySpawn(kind.Value, cell, playerCell, Hash(cell)))
        {
            var turret = occupants[cell];
            turret.Deposit = deposit;
            if (cell.x > deposit.x) turret.Remaining += 1.1f;
        }
    }

    private bool TryPlaceWall(Vector2Int anchor, int side, Vector2Int playerCell)
    {
        if (player.MaximumDepth < 6000f || active.Count >= ActiveLimit ||
            DeviceAt(anchor) is not Kind kind || !TrySpawn(kind, anchor, playerCell, Hash(anchor))) return false;
        occupants[anchor].WallSide = side < 0 ? -1 : 1;
        return true;
    }

    private Vector2 RenderOutcrop(Turret turret, Vector2 center, Color tint, ref int markers)
    {
        float unit = CellWidth;
        Vector2 outward = Vector2.right * turret.WallSide;
        Vector2 rail = center + outward * (.46f * unit);
        Vector2 vertical = Vector2.up * (.45f * unit);
        Vector2 lug = center - outward * (.22f * unit);
        var steel = new Color32(39, 43, 54, 255);
        DrawLine(Fitting(turret, ref markers), rail - vertical, rail + vertical, .19f * unit, steel);
        DrawLine(Fitting(turret, ref markers), rail - vertical, rail + vertical, .08f * unit, new Color32(140,153,172,255));
        DrawLine(Fitting(turret, ref markers), rail, lug, .15f * unit, steel);
        DrawLine(Fitting(turret, ref markers), rail, lug, .054f * unit, tint);
        DrawSprite(Fitting(turret, ref markers), pixel, lug, Vector2.one * (.26f * unit), steel, 45f);
        DrawSprite(Fitting(turret, ref markers), pixel, lug, Vector2.one * (.15f * unit), tint, 45f);
        return rail - outward * (.035f * unit);
    }

    private SpriteRenderer Fitting(Turret turret, ref int markers)
    {
        var view = turret.Marks[markers++] ??= MakeSprite("Wall anchor", 76);
        view.sortingOrder = 76;
        return view;
    }
}
