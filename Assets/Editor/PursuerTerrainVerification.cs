using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PursuerTerrainVerification
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static void Set(object o, string name, object value) => o.GetType().GetField(name, Flags).SetValue(o, value);
    private static T Get<T>(object o, string name) => (T)o.GetType().GetField(name, Flags).GetValue(o);
    private static object Call(object o, string name, params object[] args) => o.GetType().GetMethods(Flags)
        .Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(o, args);
    private static void Prop(object o, string name, object value) => o.GetType().GetProperty(name, Flags).SetValue(o, value);

    public static string Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Play Mode in the hub required.");
        var log = new List<string>();
        void Check(bool ok, string name) => log.Add((ok ? "PASS " : "FAIL ") + name);
        string save = PlayerPrefs.GetString("Drill.RockEconomy.v1", "");
        var main = Object.FindFirstObjectByType<PlayerSystem>(); int mainHealth = main.CurrentHealth;
        float time = Time.timeScale;
        try
        {
            using (var f = new KatokBonusesVerification.Fixture())
            {
                var obj = new GameObject("Isolated rocket terrain"); obj.SetActive(false); obj.transform.SetParent(f.Root.transform, false);
                var grid = obj.AddComponent<RockGridSpawner>();
                Set(grid, "player", f.Actor.transform); Set(grid, "worldCamera", f.Camera);
                Set(grid, "catalog", f.Bank.Catalog); Set(grid, "useCameraBounds", false);
                Set(grid, "horizontalRadius", 4); Set(grid, "rowsAhead", 8); Set(grid, "rowsBehind", 2);
                Set(grid, "maxRockObjects", 256); Set(grid, "maxCreationsPerFrame", 256); Set(grid, "maxActivationsPerFrame", 256);
                obj.SetActive(true);
                Set(grid, "economy", null); // Include all authored types, independent of the real user's scan.
                Call(grid, "Start"); Call(grid, "LoadPendingCells"); grid.enabled = false;
                Set(f.B, "rockSpawner", grid); Set(f.B, "mines", null);
                Set(f.Items, "grid", grid); Set(f.Fx, "grid", grid);
                Set(f.M, "rockSpawner", grid); Set(f.P, "rockSpawner", grid);
                var bank = new SerializedObject(f.Bank); bank.FindProperty("spawner").objectReferenceValue = grid; bank.ApplyModifiedPropertiesWithoutUndo();
                int events = 0, experience = 0;
                grid.RockDestroyed += info => events++;
                f.P.ExperienceCollected += info => experience += info.Amount;
                long coins = f.Bank.Inventory.Coins;
                Vector3 Find(int type)
                {
                    for (int y = 1; y < 150; y++) for (int x = -30; x <= 30; x++)
                    {
                        var p = grid.WorldAt(new Vector2Int(x, -y));
                        if (grid.GetRockTypeIdAt(p) == type && grid.GetRockHealthAt(p) > 0) return p;
                    }
                    throw new InvalidOperationException("Missing type " + type);
                }
                void FireAt(Vector3 target, KatokBonusKind kind = KatokBonusKind.Ice)
                {
                    f.ReadyRocket(kind);
                    f.Fire(); Prop(f.B, "AimPosition", target);
                    Set(f.B, "previousPlayer", f.Actor.transform.position);
                }

                var clay = Find(9);
                FireAt(clay);
                int clayHealth = grid.GetRockHealthAt(clay);
                float flight = f.B.FlightRemaining;
                f.B.AdvanceAbilities(flight * .5f);
                Check(grid.GetRockHealthAt(clay) == clayHealth && f.B.HasProjectile, "Flying rockets do not damage terrain before landing");
                Time.timeScale = 0; f.B.AdvanceAbilities(0);
                Check(grid.GetRockHealthAt(clay) == clayHealth, "Paused flight does not excavate terrain"); Time.timeScale = 1;
                f.B.AdvanceAbilities(f.B.FlightRemaining + .001f);
                Check(grid.IsCellOpen(clay) && grid.GetRockHealthAt(clay) == 0, "Rocket landing destroys a two-hit brown rock immediately");

                foreach (int type in new[] { 1, 2, 3, 10, 12, 13, 14, 16, 19 })
                {
                    var target = Find(type);
                    int neighbor = grid.GetRockHealthAt(target + Vector3.right * 3);
                    FireAt(target, KatokBonusKind.Slime);
                    f.B.AdvanceAbilities(f.B.FlightRemaining + .001f);
                    Check(grid.IsCellOpen(target) && grid.GetRockHealthAt(target) == 0, "Landing clears rock type " + type);
                    Check(grid.GetRockHealthAt(target + Vector3.right * 3) == neighbor, "Impact preserves adjacent terrain for type " + type);
                }
                Check(events == 0 && experience == 0 && f.Bank.Inventory.Coins == coins && grid.DestroyedRockCount == 0,
                    "Enemy destruction grants no coins, XP, excavation credit or player rock events");
                Check(f.Fx.ShieldCharges == 0 && f.Fx.SpeedSeconds == 0 && f.Fx.LuckCharges == 0 && f.Fx.GoldCharges == 0 && f.Fx.MoneyComboCount == 0,
                    "Enemy destruction does not activate shields, speed, stored buffs or money combos");

                Check(f.Items.TryTake(f.Bank.Artifacts.Get(18)), "XP counter item can be equipped for hostile-hit regression");
                var counter = f.Items.Inventory.Find(19); int count = counter.Counter;
                var withBuffs = Find(2); FireAt(withBuffs, KatokBonusKind.Damage);
                f.Fx.ApplyEffect(RockEffectKind.Gold, f.Actor.transform.position, Vector2Int.down);
                f.Fx.ApplyEffect(RockEffectKind.Luck, f.Actor.transform.position, Vector2Int.down);
                int gold = f.Fx.GoldCharges, luck = f.Fx.LuckCharges;
                f.B.AdvanceAbilities(f.B.FlightRemaining + .001f);
                Check(f.Fx.GoldCharges == gold && f.Fx.LuckCharges == luck && counter.Counter == count && experience == 0,
                    "Enemy impacts neither consume player buff charges nor advance item counters");
                Check(!grid.DestroyRockFromPursuerAt(withBuffs) && !grid.TryDestroyRockAt(withBuffs), "Cleared impact cells cannot be claimed for a later reward");

                var loadedAt = Find(2); var loaded = grid.CellAt(loadedAt);
                f.Actor.transform.position = grid.WorldAt(loaded + Vector2Int.up);
                Call(grid, "RefreshAroundPlayer", loaded + Vector2Int.up);
                Set(grid, "creationsThisFrame", 0); Call(grid, "LoadPendingCells");
                int beforeActive = grid.ActiveRockCount;
                Check(grid.DestroyRockFromPursuerAt(loadedAt) && grid.ActiveRockCount == beforeActive - 1,
                    "Loaded impact returns its visible rock to the pool");
                Check(grid.GetRockHealthAt(loadedAt) == 0 && grid.IsCellOpen(loadedAt), "A visible explosion opens the collision cell");

                // An active objective lost to a hostile missile must cancel without its reward.
                var liveDirector = Object.FindFirstObjectByType<RunEncounterDirector>();
                var director = obj.AddComponent<RunEncounterDirector>(); director.enabled = false;
                Set(director, "grid", grid); Set(director, "player", f.P); Set(director, "economy", f.Bank); Set(director, "worldCamera", f.Camera);
                Set(director, "cargoPrefab", Get<RunEncounterView>(liveDirector, "cargoPrefab"));
                Set(grid, "encounterDirector", director);
                var anchor = grid.CellAt(Find(1));
                var cargo = Get<Array>(director, "encounters").GetValue(1);
                Set(director, "active", cargo); Call(cargo, "Begin", anchor);
                long beforeCoins = f.Bank.Inventory.Coins;
                Check(grid.DestroyRockFromPursuerAt(grid.WorldAt(anchor)) && Get<object>(director, "active") == null &&
                    f.Bank.Inventory.Coins == beforeCoins, "Destroying a locked encounter rock cancels the objective without a prize");

                var ordinary = Find(2); int xpBefore = experience;
                Check(grid.HitRockAt(ordinary, 999).Destroyed && experience > xpBefore && events == 1,
                    "The player's own drill still earns normal rock XP and events");
            }
            Check(main.CurrentHealth == mainHealth && PlayerPrefs.GetString("Drill.RockEconomy.v1", "") == save,
                "Real player and saved progression remain unchanged");
        }
        catch (Exception e) { Check(false, e.ToString()); }
        finally { Time.timeScale = time; }
        log.Add("RESULT: " + log.Count(s => s.StartsWith("PASS")) + " passed, " + log.Count(s => s.StartsWith("FAIL")) + " failed");
        Directory.CreateDirectory("Tests/PursuerTerrain"); File.WriteAllLines("Tests/PursuerTerrain/verification.txt", log);
        return string.Join("\n", log);
    }
}
