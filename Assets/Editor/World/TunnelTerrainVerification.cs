using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DG.Tweening;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>Isolated checks of streamed topology, rock rewards and real drill movement.</summary>
public static class TunnelTerrainVerification
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
    private static object Call(object target, string name, params object[] args) => target.GetType().GetMethods(Flags)
        .Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(target, args);
    private sealed class Memory : IRockEconomyStorage
    {
        public string Load() => "{\"balance\":100000}";
        public void Save(string value) { }
    }
    private static Vector2Int Pocket(RockGridSpawner grid,int section)
    {
        var path=Call(grid,"GetTunnelPath",section);
        return new Vector2Int(Get<int>(path,"PocketX"),-(int)Call(grid,"GetTunnelStartRow",section)-Get<int>(path,"PocketRow"));
    }

    public static string Run() => Run("Tests/TunnelTerrain");

    public static string Run(string outputDirectory)
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Run in Play Mode in the hub.");
        var source = Object.FindFirstObjectByType<RockEconomy>();
        var realPlayer = Object.FindFirstObjectByType<PlayerSystem>();
        string save = PlayerPrefs.GetString("Drill.RockEconomy.v1", "");
        int health = realPlayer.CurrentHealth;
        float timeScale = Time.timeScale;
        var log = new List<string>();
        void Check(bool condition, string message) => log.Add((condition ? "PASS " : "FAIL ") + message);
        var root = new GameObject("Isolated tunnel terrain verification");
        root.SetActive(false);
        try
        {
            Time.timeScale = 1;
            var actor = new GameObject("Isolated tunnel driver");
            actor.transform.SetParent(root.transform, false);
            actor.transform.position = new Vector3(40000, 0, 0);
            var p = actor.AddComponent<PlayerSystem>();
            var m = actor.AddComponent<PlayerMovement>();
            var fx = actor.AddComponent<PlayerRockEffects>();
            var items = actor.AddComponent<RunItemController>();
            var terrain = new GameObject("Isolated tunnel grid");
            terrain.transform.SetParent(root.transform, false);
            var g = terrain.AddComponent<RockGridSpawner>();
            var bank = terrain.AddComponent<RockEconomy>();
            bank.Initialize(source.Catalog, new Memory(), source.Artifacts);
            bank.Progression.TryBuy(12); bank.Progression.TryAssignScanSlot(0, 12);
            bank.Progression.TryUnlockScanSlot(1); bank.Progression.TryBuy(13); bank.Progression.TryAssignScanSlot(1, 13);
            var cameraObject = new GameObject("Isolated tunnel camera");
            cameraObject.transform.SetParent(root.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 17.77f;
            camera.aspect = 9f / 16f;
            Set(g, "player", actor.transform); Set(g, "worldCamera", camera);
            Set(g, "catalog", source.Catalog); Set(g, "economy", bank);
            Set(g, "randomizeTunnelsEachRun", false); Set(g, "tunnelSeed", 41327);
            Set(g, "useCameraBounds", false); Set(g, "horizontalRadius", 5);
            Set(g, "rowsAhead", 14); Set(g, "rowsBehind", 3);
            Set(g, "maxRockObjects", 512); Set(g, "warmPoolPerType", 0);
            Set(g, "maxCreationsPerFrame", 512); Set(g, "maxActivationsPerFrame", 512);
            Set(bank, "player", p); Set(bank, "spawner", g);
            Set(p, "economy", bank); Set(p, "rockSpawner", g);
            Set(p, "criticalHitChancePercent", 0f); Set(p, "movementSpeed", 10f);
            Set(p, "startingExperienceRequirement", 10000);
            Set(m, "playerSystem", p); Set(m, "rockSpawner", g); Set(m, "limitToCameraTop", false);
            Set(fx, "player", p); Set(fx, "grid", g); Set(fx, "catalog", source.Catalog); Set(fx, "economy", bank);
            Set(items, "player", p); Set(items, "grid", g); Set(items, "economy", bank); Set(items, "rockEffects", fx);
            var rollerObject=new GameObject("Isolated tunnel roller");
            rollerObject.transform.SetParent(root.transform,false);
            var roller=rollerObject.AddComponent<ChazerController>();
            Set(roller,"playerMovement",m);Set(roller,"playerSystem",p);Set(roller,"rockSpawner",g);
            root.SetActive(true);
            Call(g, "Start");
            var chase=g.GetComponent<TunnelChase>();
            Set(chase,"art",Object.FindFirstObjectByType<RunEncounterDirector>());
            g.enabled = m.enabled = p.enabled = items.enabled = false;
            Set(m, "metaProgressionMenu", null); Set(m, "rockShop", null); Set(m, "itemDraft", null); Set(m, "hub", null);
            Call(p, "BeginRun"); Call(p, "CompleteRunStart", false);

            int first = Get<int>(g, "firstTunnelRow"), length = Get<int>(g, "tunnelRows");
            int rewardRows = Get<int>(g, "experienceRows"), screen = Get<int>(g, "screenRows");
            int period = Get<int>(g, "tunnelPeriodRows");
            Check(length == screen * 2 && rewardRows == screen, "Tunnel spans two screen heights, followed by one reward screen");

            bool topology = true, wall = true, entrance = true;
            var path = new HashSet<Vector2Int>();
            for (int row = 1; row < length; row++)
            for (int x = -8; x <= 8; x++)
            {
                var cell = new Vector2Int(x, -first - row);
                int type = g.GetRockTypeIdAt(g.WorldAt(cell));
                if (type < 0) path.Add(cell); else wall &= type == 9;
            }
            var pocket=Pocket(g,0);
            Check(path.Remove(pocket),"A reachable bonus pocket is carved next to the main path");
            var directions = new[] { Vector2Int.down, Vector2Int.left, Vector2Int.right, Vector2Int.up };
            Check(directions.Count(d=>path.Contains(pocket+d))==1,"The pocket has one entrance from the route");
            foreach (var cell in path)
            {
                int neighbors = directions.Count(d => path.Contains(cell + d));
                bool end = cell.y == -first - 1 || cell.y == -first - length + 1;
                topology &= neighbors == (end ? 1 : 2);
            }
            var start = path.Single(c => c.y == -first - 1);
            var visited = new HashSet<Vector2Int> { start };
            var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var cell = queue.Dequeue();
                foreach (var d in directions) if (path.Contains(cell + d) && visited.Add(cell + d)) queue.Enqueue(cell + d);
            }
            topology &= visited.Count == path.Count;
            for (int x = -50; x <= 50; x++) entrance &= g.IsCellOpen(g.WorldAt(new Vector2Int(x, -first)));
            Check(path.Count >= length - 1 && topology && wall, "Outside its reward pocket the tunnel has one connected cardinal passage");
            Check(entrance, "The open entrance apron is reachable from any horizontal approach");
            Check(path.All(c => g.IsCellOpen(g.WorldAt(c)) && (bool)Call(g, "IsPursuitCellOpen", c)), "Player and pursuer agree that all tunnel floor cells are open");

            int xp = 0, samples = 0; bool softReward = true;
            Vector2Int reward = default;
            for (int row = length; row < length + rewardRows; row++)
            for (int x = -30; x <= 30; x++)
            {
                var cell = new Vector2Int(x, -first - row);
                int type = g.GetRockTypeIdAt(g.WorldAt(cell)); samples++;
                softReward &= type == 1 || type == 2 || type == 12 || type == 13;
                if (type == 2) { xp++; reward = cell; }
            }
            Check(softReward && xp > samples * .68f && xp < samples * .82f, "Reward screen has about 75 percent yellow XP rocks and retains selected special rocks");
            int gained = 0; p.ExperienceCollected += info => gained += info.Amount;
            Check(g.HitRockAt(g.WorldAt(reward), 1).Destroyed && gained > 0, "Yellow reward rocks grant real experience when drilled");

            bool stable = true;
            var before = path.ToDictionary(c => c, c => g.GetRockTypeIdAt(g.WorldAt(c)));
            actor.transform.position = g.WorldAt(new Vector2Int(80, -first - 100));
            Call(g, "RefreshAroundPlayer", g.CellAt(actor.transform.position));
            foreach (var pair in before) stable &= g.GetRockTypeIdAt(g.WorldAt(pair.Key)) == pair.Value;
            Check(stable, "Streaming away and moving sideways cannot shift an already planned tunnel");

            actor.transform.position = g.WorldAt(new Vector2Int(start.x, -first));
            bank.Progression.TryAssignScanSlot(0,0);bank.Progression.TryAssignScanSlot(1,0);
            g.ApplySelectedTypes();
            Set(roller,"<IsChasing>k__BackingField",true);
            rollerObject.transform.position=actor.transform.position+Vector3.up*g.CellSize.y*3;
            m.enabled = true;
            Set(m, "hub", null);
            var current = new Vector2Int(start.x, -first);
            var traversed = new HashSet<Vector2Int>();
            bool driven = true;
            long coinsBefore=bank.Inventory.BonusCoins;
            bool visitedPocket=false;
            bool Drive(Vector2Int direction)
            {
                p.RecoverMoves(100);
                if(!m.TryMove(direction))return false;
                var sequence=Get<Sequence>(m,"moveSequence");
                sequence.SetUpdate(UpdateType.Manual);sequence.Complete(true);
                return true;
            }
            while (traversed.Count < path.Count)
            {
                var next = directions.Select(d => current + d).First(c => path.Contains(c) && !traversed.Contains(c));
                p.RecoverMoves(100);
                if (!m.TryMove(next - current)) { driven = false; break; }
                var sequence = Get<Sequence>(m, "moveSequence");
                sequence.SetUpdate(UpdateType.Manual); sequence.Complete(true);
                driven &= g.CellAt(actor.transform.position) == next;
                current = next; traversed.Add(current);
                Call(g, "RefreshAroundPlayer", current);
                if(!visitedPocket && directions.Contains(pocket-current))
                {
                    int xpBefore=p.CurrentExperience;
                    var dir=pocket-current;
                    visitedPocket=Drive(dir)&&p.CurrentExperience==xpBefore+4&&Drive(-dir)&&Drive(dir)&&p.CurrentExperience==xpBefore+4&&Drive(-dir);
                    Set(p,"extraMovementSpeed",10f);
                }
            }
            Check(driven && traversed.Count == path.Count, "The actual drill drives the entire winding tunnel without a blocked step");
            Check(visitedPocket && bank.Inventory.BonusCoins>coinsBefore,"Coins credited on the path and pocket XP paid just once on repeat entry");
            Check(Drive(Vector2Int.down)&&!chase.IsRunning&&(bool)Call(chase,"IsSealed",current),"Exit seals behind the moving drill");
            Check(!g.IsCellOpen(g.WorldAt(current))&&!(bool)Call(g,"IsPursuitCellOpen",current),"The temporary cave-in blocks both routes");
            Check(roller.StoppedSeconds==3f,"Escaping the tunnel gives three seconds of relief");
            Check((bool)typeof(TunnelChase).GetProperty("DefersChoices",Flags).GetValue(chase),"Reward windows wait until the rubble lands");
            Call(chase,"AdvanceCollapse",.25f);
            Check(!(bool)typeof(TunnelChase).GetProperty("DefersChoices",Flags).GetValue(chase),"Choices resume while the roller is still held back");
            Call(roller,"Advance",2f);
            Check(roller.StoppedSeconds==1f,"The head start uses game time");
            Call(chase,"AdvanceCollapse",0f);
            Check((bool)Call(chase,"IsSealed",current),"Paused time leaves the cave-in intact");
            Call(chase,"AdvanceCollapse",3f);
            long earned=bank.Inventory.BonusCoins;
            Check(g.IsCellOpen(g.WorldAt(current))&&Drive(Vector2Int.up)&&Drive(Vector2Int.down)&&
                !(bool)Call(chase,"IsSealed",current)&&earned==bank.Inventory.BonusCoins,"Reopened exit cannot award another collapse or more loot");
            bank.Progression.TryAssignScanSlot(0,12);bank.Progression.TryAssignScanSlot(1,13);
            g.ApplySelectedTypes();

            int[] brownCounts = new int[4];
            for (int band = 0; band < 4; band++)
            {
                int center = band * 500 + 50;
                int sampledRows = 0;
                for (int row = center; sampledRows < 45; row++)
                {
                    if (g.GetTerrainPhaseAt(g.WorldAt(new Vector2Int(0, -row))) != RockGridSpawner.TerrainPhase.Ordinary) continue;
                    sampledRows++;
                    for (int x = -100; x <= 100; x++) if (g.GetRockTypeIdAt(g.WorldAt(new Vector2Int(x, -row))) == 9) brownCounts[band]++;
                }
            }
            Check(brownCounts.Zip(brownCounts.Skip(1), (a, b) => b > a).All(v => v), "Brown rock counts rise with depth in ordinary terrain: " + string.Join(", ", brownCounts));
            bool safeLanes = true;
            for (int row = 1; row < 2000; row++)
            {
                if (g.GetTerrainPhaseAt(g.WorldAt(new Vector2Int(0, -row))) != RockGridSpawner.TerrainPhase.Ordinary) continue;
                for (int x = -10; x <= 10; x += 5) safeLanes &= g.GetRockHealthAt(g.WorldAt(new Vector2Int(x, -row))) <= 1;
            }
            Check(safeLanes, "Ordinary terrain always retains lanes without multi-hit rocks");

            Check(items.TryTake(source.Artifacts.Get(0)) && p.DrillDamage >= 2, "Pickaxe still grants its normal drill damage bonus");
            var clay = g.WorldAt(new Vector2Int(8, -first - 2));
            Check(!g.HitRockAt(clay, 999).Destroyed && g.GetRockHealthAt(clay) == 1 && g.HitRockAt(clay, 1).Destroyed,
                "Pickaxe cannot break brown walls in one hit, even with 999 damage");

            for (int section = 0; section < 256; section++)
                g.GetRockTypeIdAt(g.WorldAt(new Vector2Int(0, -(int)Call(g, "GetTunnelStartRow", section) - 1)));
            Check(Get<Dictionary<int, int>>(g, "tunnelAnchors").Count <= 128, "Tunnel entrance memory stays bounded on long runs");
            Check(Get<System.Collections.IDictionary>(g, "tunnelPaths").Count <= 128, "Procedural path memory stays bounded with its entrance cache");

            VerifyProceduralLayouts(g, actor.transform, root, first, length, period, Check);
            VerifyPacing(g, fx, first, length, rewardRows, Check);
            VerifyVisibility(root, g, p, m, camera, first, Check);
            Capture(root, g, actor.transform, camera, first, screen,outputDirectory);

            foreach (float size in new[] { 10f, 17.77f, 24f })
            {
                camera.orthographicSize = size; Call(g, "ConfigureTunnelLayout");
                Check(Get<int>(g, "tunnelRows") == Get<int>(g, "screenRows") * 2 &&
                    Get<int>(g, "experienceRows") == Get<int>(g, "screenRows"), "Section lengths follow screen height " + size);
            }
            Check(realPlayer.CurrentHealth == health && PlayerPrefs.GetString("Drill.RockEconomy.v1", "") == save,
                "Real player health and saved progression are preserved");
        }
        catch (Exception e) { Check(false, e.ToString()); }
        finally { root.SetActive(false); Object.DestroyImmediate(root); Time.timeScale = timeScale; }
        log.Add("RESULT: " + log.Count(s => s.StartsWith("PASS")) + " passed, " + log.Count(s => s.StartsWith("FAIL")) + " failed");
        Directory.CreateDirectory(outputDirectory);
        File.WriteAllLines(Path.Combine(outputDirectory,"verification.txt"), log);
        return string.Join("\n", log);
    }

    private static void VerifyProceduralLayouts(RockGridSpawner grid, Transform actor, GameObject root,
        int first, int length, int period, Action<bool, string> check)
    {
        int seed = grid.RunTunnelSeed;
        actor.position = grid.WorldAt(Vector2Int.zero);
        var signatures = new HashSet<string>();
        bool valid = true, repeatable = true;
        var directions = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
        string Signature(int section)
        {
            var points = new HashSet<Vector2Int>();
            var shape = new List<string>();
            for (int row = 1; row < length; row++)
            for (int x = -5; x <= 5; x++)
            {
                var cell = new Vector2Int(x, -(int)Call(grid, "GetTunnelStartRow", section) - row);
                if (grid.GetRockTypeIdAt(grid.WorldAt(cell)) < 0) { points.Add(cell); shape.Add(x + ":" + row); }
            }
            var pocket=Pocket(grid,section);
            valid &= points.Remove(pocket) && directions.Count(d=>points.Contains(pocket+d))==1;
            int ends = 0;
            foreach (var cell in points)
            {
                int degree = directions.Count(d => points.Contains(cell + d));
                if (degree == 1) ends++;
                else valid &= degree == 2;
            }
            valid &= ends == 2 && points.Count >= length - 1;
            var visited = new HashSet<Vector2Int>();
            var queue = new Queue<Vector2Int>(); queue.Enqueue(points.First());
            while (queue.Count > 0)
            {
                var at = queue.Dequeue(); if (!visited.Add(at)) continue;
                foreach (var d in directions) if (points.Contains(at + d) && !visited.Contains(at + d)) queue.Enqueue(at + d);
            }
            valid &= visited.Count == points.Count;
            return string.Join(";", shape);
        }
        var randomState = UnityEngine.Random.state;
        for (int n = 0; n < 64; n++)
        {
            Set(grid, "runTunnelSeed", n); Call(grid, "ConfigureTunnelLayout");
            string shape = Signature(0); signatures.Add(shape);
            Call(grid, "ConfigureTunnelLayout"); repeatable &= Signature(0) == shape;
            for (int section = 1; section < 8; section++) Signature(section);
        }
        check(valid, "512 procedural tunnels have one continuous main route and one optional pocket");
        check(signatures.Count >= 56, "Different seeds produce varied tunnel shapes: " + signatures.Count + "/64 unique first tunnels");
        check(repeatable, "The same seed and entrance reproduce the same tunnel after rebuilding its cache");
        check(UnityEngine.Random.state.Equals(randomState), "Tunnel generation does not consume Unity's combat or visual random sequence");
        var autoSeeds = new HashSet<int>();
        bool fixedSeed = true;
        for (int i = 0; i < 4; i++)
        {
            var obj = new GameObject("Tunnel seed fixture"); obj.SetActive(false); obj.transform.SetParent(root.transform, false);
            var spawner = obj.AddComponent<RockGridSpawner>();
            Set(spawner, "randomizeTunnelsEachRun", i < 2); Set(spawner, "tunnelSeed", 19873);
            obj.SetActive(true); spawner.enabled = false;
            if (i < 2) autoSeeds.Add(spawner.RunTunnelSeed); else fixedSeed &= spawner.RunTunnelSeed == 19873;
            Object.DestroyImmediate(obj);
        }
        check(autoSeeds.Count == 2 && fixedSeed, "New run instances get fresh seeds; fixed seed mode remains reproducible");
        Set(grid, "runTunnelSeed", seed); Call(grid, "ConfigureTunnelLayout");
    }

    private static void Capture(GameObject root, RockGridSpawner grid, Transform actor, Camera camera, int first, int screen,string outputDirectory)
    {
        const int width = 360, height = 640;
        var target = new RenderTexture(width, height, 24);
        var preview = new Texture2D(width * 4, height, TextureFormat.RGB24, false);
        var active = RenderTexture.active;
        try
        {
            camera.targetTexture = target;
            camera.aspect = (float)width / height;
            camera.orthographicSize = screen * grid.CellSize.y * .5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .045f, .08f);
            camera.cullingMask = 1 << 31;
            Set(grid, "rowsAhead", screen + 2);
            Set(grid, "rowsBehind", screen + 2);
            for (int panel = 0; panel < 4; panel++)
            {
                float centerRow = first + panel * screen + (screen - 1) * .5f;
                actor.position = grid.WorldAt(new Vector2Int(0, -Mathf.RoundToInt(centerRow)));
                if (panel < 2)
                    for (int x = -2; x <= 2; x++)
                        if (grid.GetRockTypeIdAt(grid.WorldAt(new Vector2Int(x, -Mathf.RoundToInt(centerRow)))) < 0)
                        { actor.position = grid.WorldAt(new Vector2Int(x, -Mathf.RoundToInt(centerRow))); break; }
                Call(grid, "RefreshAroundPlayer", grid.CellAt(actor.position));
                // Returning types are already cached; allow replacement of a few unused types.
                for (int i = 0; i < 8 && grid.PendingCellCount > 0; i++)
                {
                    Set(grid, "creationsThisFrame", 0);
                    Call(grid, "LoadPendingCells");
                }
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 31;
                camera.transform.position = grid.WorldAt(new Vector2Int(0, -first - panel * screen)) +
                    new Vector3(0, -(screen - 1) * grid.CellSize.y * .5f, -10);
                var visibility = camera.GetComponent<TunnelVisibility>();
                if (visibility != null) Call(visibility, "Advance", 2f);
                camera.Render();
                RenderTexture.active = target;
                preview.ReadPixels(new Rect(0, 0, width, height), panel * width, 0);
            }
            preview.Apply();
            Directory.CreateDirectory(outputDirectory);
            File.WriteAllBytes(Path.Combine(outputDirectory,"preview.png"), preview.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null; RenderTexture.active = active;
            target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(preview);
        }
    }

    private static void VerifyPacing(RockGridSpawner grid, PlayerRockEffects effects, int first, int tunnel, int rich,
        Action<bool, string> check)
    {
        int free = Get<int>(grid, "freeRunRows");
        Vector3 At(int row) => grid.WorldAt(new Vector2Int(0, -row));
        check(grid.GetTerrainPhaseAt(At(first - 1)) == RockGridSpawner.TerrainPhase.Ordinary &&
            grid.GetTerrainPhaseAt(At(first)) == RockGridSpawner.TerrainPhase.Tunnel &&
            grid.GetTerrainPhaseAt(At(first + tunnel)) == RockGridSpawner.TerrainPhase.RichDeposit &&
            grid.GetTerrainPhaseAt(At(first + tunnel + rich)) == RockGridSpawner.TerrainPhase.FreeRun &&
            grid.GetTerrainPhaseAt(At(first + tunnel + rich + free)) == RockGridSpawner.TerrainPhase.Ordinary,
            "Exact phase order: ordinary terrain, tunnel, rich deposit, free run, ordinary terrain");
        bool spacing = true;
        var gaps = new HashSet<int>();
        for (int section = 0; section < 128; section++)
        {
            int start = (int)Call(grid, "GetTunnelStartRow", section);
            int end = (int)Call(grid, "GetTunnelStartRow", section + 1);
            float meters = (end - start) * grid.CellSize.y;
            spacing &= meters >= 1000f && meters <= 2000f;
            spacing &= grid.GetTerrainPhaseAt(At(start + 1)) == RockGridSpawner.TerrainPhase.Tunnel;
            gaps.Add(end - start);
        }
        check(spacing && gaps.Count > 8, "128 tunnel intervals stay between 1000 and 2000 meters and vary by seed");
        var types = new Dictionary<int, int>();
        bool soft = true;
        Vector3 shield = default; bool hasShield = false;
        for (int row = 0; row < free; row++)
        for (int x = -30; x <= 30; x++)
        {
            var position = grid.WorldAt(new Vector2Int(x, -first - tunnel - rich - row));
            int type = grid.GetRockTypeIdAt(position);
            if (!types.ContainsKey(type)) types[type] = 0;
            types[type]++;
            soft &= type == 1 || type == 2 || type == 12 || type == 13;
            if (type == 12 && grid.GetRockHealthAt(position) > 0) { shield = position; hasShield = true; }
        }
        check(soft && types.ContainsKey(1) && types[1] > free * 61 / 2 && types.ContainsKey(2),
            "Free run remains filled with soft rocks, mostly gray, plus XP rocks");
        check(types.ContainsKey(12) && types.ContainsKey(13) && !types.ContainsKey(14),
            "Free run preserves both selected special rocks and excludes unselected rocks");
        check(hasShield && grid.HitRockAt(shield, 999).Destroyed && effects.ShieldCharges > 0,
            "Selected special rocks in the free run retain their real gameplay effects");
    }

    private static void VerifyVisibility(GameObject root, RockGridSpawner grid, PlayerSystem player, PlayerMovement movement,
        Camera camera, int first, Action<bool, string> check)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Terrain/TunnelVisibility.mat");
        check(material != null && material.shader.isSupported, "Tunnel visibility material and shader are supported");
        camera.gameObject.SetActive(false);
        var effect = camera.gameObject.AddComponent<TunnelVisibility>();
        Set(effect, "grid", grid); Set(effect, "player", player); Set(effect, "movement", movement); Set(effect, "fogMaterial", material);
        camera.gameObject.SetActive(true);
        var veil = Get<SpriteRenderer>(effect, "veil");
        var oldPosition = player.transform.position;
        var oldCamera = camera.transform.position;
        var oldColor = camera.backgroundColor;
        int oldMask = camera.cullingMask;
        float oldAspect = camera.aspect;
        var target = new RenderTexture(180, 320, 24);
        var pixels = new Texture2D(180, 320, TextureFormat.RGB24, false);
        var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
        var marker = new GameObject("Visible rocket warning fixture"); marker.transform.SetParent(root.transform, false); marker.layer = 30;
        var warning = marker.AddComponent<SpriteRenderer>(); warning.sprite = veil.sprite; warning.sortingOrder = 85;
        marker.transform.localScale = Vector3.one * 2;
        try
        {
            player.transform.position = grid.WorldAt(new Vector2Int(0, -first - 8));
            Call(effect, "Advance", .1f);
            check(effect.Strength > 0 && effect.Strength < 1, "Entering the tunnel fades darkness in gradually");
            Call(effect, "Advance", 1f);
            check(effect.Strength == 1 && veil.enabled, "Tunnel interiors reach the authored reduced visibility");
            camera.transform.position = player.transform.position + new Vector3(0, 0, -10);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.white;
            camera.targetTexture = target; camera.cullingMask = 1 << 30; camera.aspect = 9f / 16f;
            veil.gameObject.layer = 30;
            marker.transform.position = player.transform.position + new Vector3(7, 12, -.1f);
            Call(effect, "Render"); camera.Render(); RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, 180, 320), 0, 0); pixels.Apply();
            var at = camera.WorldToViewportPoint(marker.transform.position);
            check(pixels.GetPixel(90, 160).grayscale > .9f && pixels.GetPixel(5, 5).grayscale < .4f,
                "Real GPU output keeps the drill area clear and darkens distant terrain");
            check(pixels.GetPixel((int)(at.x * 180), (int)(at.y * 320)).grayscale > .9f && veil.sortingOrder < warning.sortingOrder,
                "Rocket warnings render clearly above the tunnel darkness");
            camera.aspect = 16f / 9f; Call(effect, "Render"); camera.Render();
            pixels.ReadPixels(new Rect(0, 0, 180, 320), 0, 0); pixels.Apply();
            check(pixels.GetPixel(5, 5).grayscale < .4f && pixels.GetPixel(174, 314).grayscale < .4f,
                "Darkness covers landscape camera edges as well as portrait edges");
            player.transform.position += Vector3.right * 3; Call(effect, "Advance", 0f);
            check((Vector3)Get<Material>(effect, "material").GetVector("_VisionCenter") == movement.ProgressPosition,
                "The clear area follows actual drill movement through turns");
            float strength = effect.Strength; Time.timeScale = 0; Call(effect, "Advance", 1f);
            check(effect.Strength == strength, "Pause freezes visibility transitions"); Time.timeScale = 1;
            player.transform.position = grid.WorldAt(new Vector2Int(0, -first - Get<int>(grid, "tunnelRows")));
            Call(effect, "Advance", .1f);
            check(effect.Strength > 0 && effect.Strength < 1, "Exiting toward the rich deposit restores visibility gradually");
            Call(effect, "Advance", 1f);
            check(effect.Strength == 0 && !veil.enabled, "The deposit and free run restore the complete view");
            player.transform.position = grid.WorldAt(new Vector2Int(0, -first - 8)); Call(effect, "Advance", 1f);
            effect.enabled = false;
            check(effect.Strength == 0 && !veil.enabled, "Disabling the effect immediately clears darkness"); effect.enabled = true;
        }
        finally
        {
            Object.DestroyImmediate(marker); camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
            target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels);
            camera.transform.position = oldCamera; camera.backgroundColor = oldColor; camera.cullingMask = oldMask; camera.aspect = oldAspect;
            veil.gameObject.layer = 31; player.transform.position = oldPosition;
        }
    }
}
