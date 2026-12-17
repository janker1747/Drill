using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

/// Run on a fresh isolated hub, then leave Play Mode. Does not read or write a live player's wallet.
public static class DrillFeelVerification
{
    const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static int checks;
    static void Check(bool ok, string detail)
    {
        if (!ok) throw new InvalidOperationException(detail);
        checks++;
    }

    static object Call(object owner, string method, params object[] args) =>
        owner.GetType().GetMethod(method, Flags).Invoke(owner, args);
    static T Field<T>(object owner, string name) =>
        (T)owner.GetType().GetField(name, Flags).GetValue(owner);
    static void Set(object owner, string name, object value) =>
        owner.GetType().GetProperty(name, Flags).SetValue(owner, value);

    public static string Run()
    {
        var player = Object.FindFirstObjectByType<PlayerSystem>();
        if (!Application.isPlaying || RockEconomy.VerificationStorage == null || !player.CanUpgrade)
            throw new InvalidOperationException("Use PlayWithFreshProfile in DrillGame, then run in the hub.");
        checks = 0;
        var grid = Object.FindFirstObjectByType<RockGridSpawner>();
        var dial = Object.FindFirstObjectByType<DrillTachometer>(FindObjectsInactive.Include);
        Check(dial != null && dial.TryGetComponent<CanvasRenderer>(out _), "Missing RPM renderer");
        Check(player.GetComponent<DrillMotionFX>().enabled, "No drill rig");
        var s = new DrillStreak();
        for (int i = 0; i < 10; i++) s.Strike(true, true);
        s.Tick(1);
        Check(s.Count == 10, "A moment to turn should not cool the drill");
        s.Strike(false, true);
        s.Strike(true, false);
        Check(s.Count == 8, "Resistance costs two, finishing a damaged rock cannot add heat");
        s.Tick(5f);
        Check(s.Count == 0, "Coasting must cool the engine");
        for (int i = 0; i < 15; i++) s.Strike(true, true);
        Check(!s.Active && s.Count == 15, "Early boost");
        s.Strike(true, true);
        s.Tick(0);
        Check(s.Active && s.Gauge == 1 && s.Count == 0, "Activation or pause changed the timer");
        s.Tick(2.9f);
        for (int i = 0; i < 16; i++) s.Strike(true, true);
        Check(s.Active && s.Count == 0 && s.Gauge < .04f, "Boost recharged itself");
        s.Tick(.11f);
        Check(!s.Active && s.Heat == 0, "Boost must end at zero");

        var initial = grid.Formation;
        var depth = player.MaximumDepth;
        var turrets = grid.GetComponent<RockTurrets>();
        try
        {
            Check(MineForecast.ForRun(1) != MineForecast.ForRun(2) &&
                MineForecast.ForRun(2) != MineForecast.ForRun(3) &&
                MineForecast.ForRun(1) == MineForecast.ForRun(4), "Forecast rotation");
            var baseline = new int[24,21];
            for (int run = 1; run <= 3; run++)
            {
                Set(grid, "Formation", MineForecast.ForRun(run));
                int changed = 0;
                bool preserved = true;
                for (int row = 0; row < 24; row++)
                for (int col = 0; col < 21; col++)
                {
                    var cell = new Vector2Int(col - 10, -row - 11);
                    int id = grid.GetRockTypeIdAt(grid.WorldAt(cell));
                    if (run == 1) baseline[row,col] = id;
                    if (id == baseline[row,col]) continue;
                    changed++;
                    if (col % 5 == 0) { preserved = false; continue; }
                    int other = col + (col % 5 % 2 == 1 ? 1 : -1);
                    preserved &= baseline[row,other] == id &&
                        grid.GetRockTypeIdAt(grid.WorldAt(new Vector2Int(other-10, cell.y))) == baseline[row,col];
                }
                Check(preserved && (run == 1 || changed > 0), "Seam placement must change routes while preserving pair inventories");
            }
            Set(grid, "Formation", initial);
            Check(grid.Formation == MineForecast.ForRun(Object.FindFirstObjectByType<RockEconomy>().Inventory.RunNumber),
                "Forecast and actual mine differ");

            Call(turrets, "ConfigureRun", 12);
            var here = grid.CellAt(player.transform.position);
            var active = Field<IList>(turrets, "active");
            bool guard = false, wall = false;
            Set(player, "MaximumDepth", 2900f);
            Check(!(bool)Call(turrets, "CanFormSectors"), "Guards unlocked early");
            Set(player, "MaximumDepth", 3000f);
            Check(!(bool)Call(turrets,"TryPlaceWall",new Vector2Int(-3,-1),-1,here), "Wall unlocked early");
            for (int y = -1; y > -25 && !guard; y--)
            for (int x = -4; x <= 4 && !guard; x++)
                guard = (bool)Call(turrets,"TryPlaceGuard",new Vector2Int(x,y),here);
            Check(guard && active.Count == 2, "No guarded deposit in loaded rocks");
            var prize = Field<Vector2Int?>(active[0],"Deposit");
            Check(prize.HasValue && Field<Vector2Int?>(active[1],"Deposit") == prize &&
                !grid.IsEncounterRock(prize.Value), "Another encounter can take the guarded prize");
            Set(player,"MaximumDepth",6500f);
            for (int y = -1; y > -25 && !wall; y--)
                wall = (bool)Call(turrets,"TryPlaceWall",new Vector2Int(-3,y),-1,here);
            Check(wall && active.Count == 3 && Field<int>(active[2],"WallSide") == -1, "No wall mount");
            foreach (var unit in active)
                Check(Field<Vector2Int>(unit,"Cell").x % 5 != 0, "Soft lane obstructed");
            var effects = player.GetComponent<PlayerRockEffects>();
            var kind = Field<object>(active[0],"Type").GetType();
            var cellAt = new Vector2Int(1,-2);
            Call(turrets,"GrantPerk",Enum.Parse(kind,"Slime"),cellAt);
            Check(player.PursuitStatus.SlimeImmunitySeconds > 0 && effects.HasArmedPuddles, "Resin perk");
            Call(turrets,"GrantPerk",Enum.Parse(kind,"Compressor"),cellAt);
            Check(effects.SpeedSeconds > 0 && effects.FreeSteps == 2, "Compressor perk");
            Call(turrets,"GrantPerk",Enum.Parse(kind,"Barricade"),cellAt);
            Check(effects.HasShield, "Barricade perk");
            while(effects.ConsumeFreeStep()) {}
            int NearbyHealth() => grid.GetRockHealthAt(grid.WorldAt(cellAt+Vector2Int.down))
                + grid.GetRockHealthAt(grid.WorldAt(cellAt+Vector2Int.up))
                + grid.GetRockHealthAt(grid.WorldAt(cellAt+Vector2Int.left))
                + grid.GetRockHealthAt(grid.WorldAt(cellAt+Vector2Int.right));
            int before = NearbyHealth();
            Call(turrets,"GrantPerk",Enum.Parse(kind,"Arc"),cellAt);
            Check((NearbyHealth() < before || effects.FreeSteps > 0) && player.DrillCombo == 0, "Arc discharge");
        }
        finally
        {
            Set(grid, "Formation", initial);
            Set(player, "MaximumDepth", depth);
            Call(turrets, "ResetLiveState");
        }
        return checks+" checks passed. Leave Play Mode to discard the test profile.";
    }
}
