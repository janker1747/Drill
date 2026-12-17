using System.Collections.Generic;
using UnityEngine;

/// <summary>One set of reusable markers for the deepest tunnel reached in this run.</summary>
public sealed class TunnelChase : MonoBehaviour
{
    private const float CollapseSeconds = 3f;
    private const float FallSeconds = .22f;
    private sealed class Pickup
    {
        public Vector2Int Cell;
        public SpriteRenderer Marker;
        public bool Crystal, Collected;
    }

    private RockGridSpawner grid;
    private PlayerMovement movement;
    private PlayerSystem player;
    private RockEconomy economy;
    private RunEncounterDirector art;
    private ChazerController roller;
    private GameAudio sounds;
    private Sprite rubbleSprite;
    private readonly List<Pickup> pickups = new();
    private readonly SpriteRenderer[] debris = new SpriteRenderer[3];
    private int deepest = -1, pickupCount;
    private bool escaped;
    private Vector2Int mouth;
    private float collapseTime;
    public bool IsRunning { get; private set; }
    internal bool DefersChoices => IsRunning || collapseTime > CollapseSeconds-FallSeconds;
    internal bool IsSealed(Vector2Int cell) => collapseTime > 0 && cell == mouth;

    internal void Initialize(RockGridSpawner terrain, PlayerMovement driver, RockEconomy bank,
        RunEncounterDirector director, RockTypeDefinition clay)
    {
        grid = terrain;
        movement = driver;
        player = driver.GetComponent<PlayerSystem>();
        economy = bank;
        art = director;
        roller = movement.TrailFollower;
        sounds = FindFirstObjectByType<GameAudio>();
        if (clay?.RockSprites != null && clay.RockSprites.Length > 0) rubbleSprite = clay.RockSprites[0];
        movement.StepCompleted += OnStep;
        if(player != null) player.RunPhaseChanged += OnPhase;
    }

    private void OnDestroy()
    {
        if (movement != null) movement.StepCompleted -= OnStep;
        if (player != null) player.RunPhaseChanged -= OnPhase;
    }

    private void OnPhase(RunPhase phase)
    {
        if (phase == RunPhase.Playing) return;
        IsRunning = false;
        deepest = -1;
        escaped = false;
        collapseTime = 0;
        SetMarkers(false);
        foreach(var stone in debris) if(stone != null) stone.enabled = false;
    }

    private void OnStep(Vector3 from, Vector3 to, bool drilled)
    {
        if (!isActiveAndEnabled || player == null || !player.IsPlaying || player.IsDead || player.IsHubLaunching) return;
        var cell = grid.CellAt(to);
        if (grid.TryGetTunnelRow(cell, out int section, out int row) && section >= deepest)
        {
            grid.GetPassage(section, Mathf.Max(1,row), out var left, out var right, out bool pocket, out int pocketX);
            bool inPassage = cell.x >= left.x && cell.x <= right.x || row>0 && pocket && cell.x==pocketX;
            if (section > deepest && inPassage) Prepare(section);
            if (section == deepest && !escaped && inPassage && !IsRunning)
            {
                IsRunning = true;
                SetMarkers(true);
                player.ObserveDiary(DiaryEntryId.Tunnel);
                if (roller != null && roller.IsChasing)
                {
                    sounds?.PlayTunnelEntry();
                    grid.NotifyTunnelEntered();
                }
            }
            if (IsRunning && section == deepest && inPassage)
            {
                Collect(cell);
                return;
            }
        }

        if (!IsRunning) return;
        IsRunning = false;
        SetMarkers(false);
        if (grid.CellAt(from) != mouth || cell != mouth + Vector2Int.down) return;
        escaped = true;
        collapseTime = CollapseSeconds;
        roller?.StopFor(CollapseSeconds);
        sounds?.PlayTunnelCollapse();
        AnimateDebris();
    }

    private void Prepare(int section)
    {
        SetMarkers(false);
        deepest = section;
        escaped = false;
        IsRunning = false;
        pickupCount = 0;
        for (int row = 1; row < grid.TunnelRows; row++)
        {
            grid.GetPassage(section,row,out var left,out var right,out bool pocket,out int pocketX);
            if (left != right)
            {
                grid.GetPassage(section,row+1,out var next,out _,out _,out _);
                AddPickup(new Vector2Int(next.x,left.y), false);
            }
            else if ((row-1)%3 == 0) AddPickup(left,false);
            if (pocket) AddPickup(new Vector2Int(pocketX,left.y),true);
            if (row == grid.TunnelRows-1) mouth = left;
        }
    }

    private SpriteRenderer Marker(string label, Sprite sprite, float cellWidth)
    {
        var obj = new GameObject(label);
        obj.transform.SetParent(transform,false);
        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sortingOrder = 12;
        SetSprite(renderer,sprite,cellWidth);
        return renderer;
    }

    private void SetSprite(SpriteRenderer marker, Sprite sprite, float width)
    {
        marker.sprite = sprite;
        if (sprite != null) marker.transform.localScale = Vector3.one * (grid.CellSize.x*width/sprite.bounds.size.x);
    }

    private void AddPickup(Vector2Int cell, bool crystal)
    {
        var sprite = crystal ? art?.ExperienceSprite : art?.CoinSprite;
        if (sprite == null) return;
        if (pickupCount == pickups.Count)
            pickups.Add(new Pickup { Marker = Marker("Tunnel pickup",sprite,.45f) });
        var pickup = pickups[pickupCount++];
        pickup.Cell = cell;
        pickup.Collected = false;
        pickup.Crystal = crystal;
        SetSprite(pickup.Marker,sprite,crystal ? .75f : .45f);
        pickup.Marker.transform.position = grid.WorldAt(cell);
        pickup.Marker.enabled = false;
    }

    private void Collect(Vector2Int cell)
    {
        for (int i = 0; i < pickupCount; i++)
        {
            var pickup = pickups[i];
            if (pickup.Collected || pickup.Cell != cell) continue;
            pickup.Collected = true;
            pickup.Marker.enabled = false;
            if (pickup.Crystal) player.AddExperience(4,grid.WorldAt(cell),pickup.Marker.sprite);
            else economy?.Inventory?.AddBonus(1);
            sounds?.PlayTunnelPickup(pickup.Crystal,i);
        }
    }

    private void SetMarkers(bool visible)
    {
        for (int i=0;i<pickupCount;i++) pickups[i].Marker.enabled = visible && !pickups[i].Collected;
    }

    private void Update()
    {
        if (Time.deltaTime<=0) return;
        if (IsRunning)
        {
            for (int i=0;i<pickupCount;i++)
            {
                var pickup=pickups[i];
                if(pickup.Collected)continue;
                float wave=Mathf.Sin(Time.time*4f-i*.6f);
                pickup.Marker.transform.position=grid.WorldAt(pickup.Cell)+Vector3.up*(wave*.055f*grid.CellSize.y);
            }
        }
        AdvanceCollapse(Time.deltaTime);
    }

    private void AdvanceCollapse(float seconds)
    {
        if(collapseTime<=0 || seconds<=0)return;
        collapseTime=Mathf.Max(0,collapseTime-seconds);
        AnimateDebris();
    }

    private void AnimateDebris()
    {
        if(rubbleSprite==null)return;
        float fall=Mathf.Clamp01((CollapseSeconds-collapseTime)/FallSeconds);
        for(int i=0;i<debris.Length;i++)
        {
            var stone=debris[i];
            if(stone==null)debris[i]=stone=Marker("Fallen tunnel rock",rubbleSprite,.68f);
            stone.enabled=collapseTime>0;
            stone.transform.position=grid.WorldAt(mouth)+new Vector3((i-1)*grid.CellSize.x*.26f,
                ((i==1 ? .16f : -.16f)+(1-fall*fall)*.6f)*grid.CellSize.y,-.1f);
            stone.transform.rotation=Quaternion.Euler(0,0,(i-1)*(22+15*fall));
        }
    }
}
