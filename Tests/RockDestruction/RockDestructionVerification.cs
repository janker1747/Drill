using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DG.Tweening;
using UnityEditor;
using UnityEngine;

// Runs only in the disposable verification project.
public sealed class RockDestructionVerification : MonoBehaviour
{
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private readonly StringBuilder report = new();
    private readonly List<UnityEngine.Object> owned = new();
    private int checks, failures;
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, Flags).SetValue(target, value);
    private static T Get<T>(object target, string name) => (T)target.GetType().GetField(name, Flags).GetValue(target);
    private static void Call(object target, string name, params object[] args) => target.GetType().GetMethod(name, Flags).Invoke(target, args);
    private void Check(bool condition, string name)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + name);
    }

    private sealed class Fixture
    {
        public GameObject Root;
        public GameObject Prototype;
        public PlayerSystem State;
        public PlayerMovement Movement;
        public RockGridSpawner Grid;
        public RockDestructionEffects Effects;
        public RockTypeDefinition Type;
        public Vector3 Target => new(0f, -3f, 0.1f);

        public SpriteRenderer Find(Vector3 position)
        {
            foreach (Transform child in Grid.transform)
                if (child.gameObject.activeSelf && (child.position - position).sqrMagnitude < 0.01f && child.TryGetComponent(out SpriteRenderer renderer))
                    return renderer;
            return null;
        }
    }

    private Fixture Create(RockTypeDefinition source, Material material)
    {
        var f = new Fixture { Root = new GameObject("Fixture " + source.name), Type = Instantiate(source) };
        owned.Add(f.Root); owned.Add(f.Type);
        f.Root.SetActive(false);
        f.Prototype = Instantiate(source.Prefab, f.Root.transform);
        f.Prototype.SetActive(false);
        foreach (SpriteRenderer renderer in f.Prototype.GetComponentsInChildren<SpriteRenderer>(true)) renderer.sharedMaterial = material;
        Set(f.Type, "prefab", f.Prototype);
        var player = new GameObject("Test Player"); player.transform.SetParent(f.Root.transform);
        f.Movement = player.AddComponent<PlayerMovement>();
        f.State = player.AddComponent<PlayerSystem>();
        var grid = new GameObject("Test Grid"); grid.transform.SetParent(f.Root.transform);
        f.Grid = grid.AddComponent<RockGridSpawner>();
        Set(f.Grid, "player", player.transform);
        Set(f.Grid, "rockTypes", new[] { f.Type });
        Set(f.Grid, "useCameraBounds", false); Set(f.Grid, "horizontalRadius", 3);
        Set(f.Grid, "rowsAhead", 5); Set(f.Grid, "rowsBehind", 1);
        Set(f.Grid, "maxRockObjects", 64); Set(f.Grid, "warmPoolPerType", 0);
        Set(f.State, "rockSpawner", f.Grid); Set(f.State, "startingExperienceRequirement", 10000);
        Set(f.Movement, "playerSystem", f.State); Set(f.Movement, "rockSpawner", f.Grid);
        Set(f.Movement, "limitToCameraTop", false);
        f.Root.SetActive(true);
        Set(f.State, "extraDamage", 0); Set(f.State, "extraMovementSpeed", 0f);
        Set(f.State, "<CurrentHealth>k__BackingField", 2); Set(f.State, "<CurrentMoves>k__BackingField", 100);
        Set(f.State, "<Phase>k__BackingField", RunPhase.Playing);
        Call(f.Grid, "Start"); f.Grid.enabled = false;
        for (int i = 0; i < 100 && f.Grid.PendingCellCount > 0; i++) Call(f.Grid, "LateUpdate");
        f.Effects = f.Grid.GetComponent<RockDestructionEffects>();
        return f;
    }

    private static GameObject Latest(RockDestructionEffects effects)
    {
        Array slots = Get<Array>(effects, "bursts");
        int index = (Get<int>(effects, "nextBurst") + slots.Length - 1) % slots.Length;
        return Get<GameObject>(slots.GetValue(index), "Root");
    }

    private static Action<float> Advance(RockDestructionEffects effects) => (Action<float>)Delegate.CreateDelegate(
        typeof(Action<float>), effects, typeof(RockDestructionEffects).GetMethod("Advance", Flags));

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        yield return null;
        try { Run(); }
        catch (Exception exception) { Check(false, exception.ToString()); }
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) DestroyImmediate(owned[i]);
        report.AppendLine($"RESULT: {checks - failures}/{checks} passed");
        string output = OutputDirectory;
        Directory.CreateDirectory(output);
        File.WriteAllText(Path.Combine(output, "PlayMode-results.txt"), report.ToString());
        Debug.Log(report.ToString());
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private static string OutputDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Tests/RockDestruction"));

    private void Run()
    {
        Shader shader = Shader.Find("Sprites/Default");
        Check(shader != null, "Sprite shader is available in verification editor");
        var material = new Material(shader); owned.Add(material);
        var sources = new[] { "Default Rock Type", "XP Rock Type", "Red Rock Type" }
            .Select(name => AssetDatabase.LoadAssetAtPath<RockTypeDefinition>("Assets/Prefabs/DrillGame/" + name + ".asset")).ToArray();
        var sheet = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png");
        foreach (RockTypeDefinition source in sources)
        {
            Check(source != null && source.DestructionFragments.Length == 3 && source.DestructionFragments.All(sprite => sprite != null && sprite.texture == sheet),
                source.name + " uses three shared original-sheet fragments");
            Fixture f = Create(source, material);
            var advance = Advance(f.Effects);
            Check(f.Effects != null && f.Effects.CreatedBurstCount == 0 && f.Grid.PendingCellCount == 0, source.name + " needs no burst objects before destruction");
            SpriteRenderer renderer = f.Find(f.Target);
            Check(renderer != null, source.name + " loads its actual rock prefab");
            int rewards = 0;
            f.Grid.RockDestroyed += info => rewards++;
            int experience = f.State.CurrentExperience;
            if (source.MaxHealth > 1)
            {
                RockHitResult partial = f.Grid.HitRockAt(f.Target, 1);
                Check(!partial.Destroyed && partial.RemainingHealth == 4 && f.Effects.ActiveBurstCount == 0 && rewards == 0,
                    "A surviving 5 HP red rock cracks without playing destruction or awarding XP");
            }
            Vector3 originalScale = renderer.transform.lossyScale;
            Color originalColor = renderer.color;
            int originalOrder = renderer.sortingOrder;
            RockHitResult hit = f.Grid.HitRockAt(f.Target, 5);
            Check(hit.Destroyed && f.Grid.IsCellOpen(f.Target) && f.Grid.GetRockHealthAt(f.Target) == 0,
                source.name + " frees the cell immediately on the lethal hit");
            Check(!renderer.gameObject.activeInHierarchy && f.Effects.ActiveBurstCount == 1,
                source.name + " returns terrain object to its pool while the independent burst plays");
            Check(rewards == 1 && f.Grid.DestroyedRockCount == 1 && f.State.CurrentExperience == experience + (source.TypeId == 2 ? 1 : 0),
                source.name + " awards exactly one destruction and the correct XP");
            SpriteRenderer[] pieces = Latest(f.Effects).GetComponentsInChildren<SpriteRenderer>();
            Check(pieces.Length == 6 && pieces.Select(piece => piece.sprite).Distinct().Count() == 3 && pieces.All(piece => source.DestructionFragments.Contains(piece.sprite)),
                source.name + " burst contains six fragments from its own color family");
            Check(pieces.All(piece => piece.color == originalColor && piece.sharedMaterial == material && piece.sortingOrder == originalOrder &&
                Vector3.Distance(piece.transform.lossyScale, originalScale) < 0.001f), source.name + " preserves tint, shared material, size and sorting");
            Check(pieces.All(piece => Vector3.Distance(piece.bounds.center, f.Target) < 0.6f), source.name + " centers off-center sheet fragments on the destroyed cell");
            Vector3 initialPosition = pieces[0].transform.position;
            Quaternion initialRotation = pieces[0].transform.rotation;
            advance(0f);
            Check(pieces[0].transform.position == initialPosition, source.name + " burst pauses at zero delta time");
            advance(f.Effects.Duration * 0.6f);
            Check(pieces[0].transform.position != initialPosition && pieces[0].transform.rotation != initialRotation &&
                pieces[0].color.a > 0f && pieces[0].color.a < originalColor.a && pieces[0].transform.lossyScale.x < originalScale.x,
                source.name + " fragments fly, rotate, shrink and fade");
            f.Grid.HitRockAt(f.Target, 5);
            Check(rewards == 1 && f.Effects.ActiveBurstCount == 1, source.name + " revisiting the empty cell never repeats the burst or reward");
            advance(f.Effects.Duration);
            Check(f.Effects.ActiveBurstCount == 0 && !Latest(f.Effects).activeSelf, source.name + " burst deactivates after its lifetime");
            Check(f.Movement.TryMove(Vector2Int.down), source.name + " destroyed cell remains traversable");
            Get<Sequence>(f.Movement, "moveSequence").Complete(true);
            Check((f.Movement.transform.position - new Vector3(0f, -3f, 0f)).sqrMagnitude < 0.001f, source.name + " destruction does not delay the next grid step");

            if (source.TypeId == 1) Capture(f, renderer, source.DestructionFragments, material);
            for (int i = 1; i <= 60; i++) f.Grid.HitRockAt(new Vector3(i * 3f, -6f, 0f), 5);
            Check(f.Effects.CreatedBurstCount == f.Effects.BurstLimit && f.Effects.ActiveBurstCount == f.Effects.BurstLimit,
                source.name + " rapid destruction stays within the fixed 16-burst pool");
            Check(f.Grid.TotalRockCount <= f.Grid.RockObjectLimit, source.name + " effect pooling does not grow the terrain-object budget");
            advance(1f);
            Check(f.Effects.ActiveBurstCount == 0, source.name + " all reused bursts expire cleanly");

            var style = new RockBreakStyle(source.DestructionFragments);
            SpriteRenderer appearance = f.Prototype.GetComponent<SpriteRenderer>();
            appearance.color = new Color(0.8f, 0.6f, 0.9f, 0.7f);
            appearance.sortingOrder = -4;
            UnityEngine.Random.State random = UnityEngine.Random.state;
            f.Effects.Play(style, f.Target, Quaternion.identity, Vector3.one * 3f, appearance, 42);
            Check(UnityEngine.Random.state.Equals(random), source.name + " visual randomness does not change gameplay Random state");
            Check(Latest(f.Effects).GetComponentsInChildren<SpriteRenderer>().All(piece => piece.color == appearance.color && piece.sortingOrder == -4),
                source.name + " reused burst resets its previous alpha and appearance");
            f.Effects.enabled = false;
            Check(f.Effects.ActiveBurstCount == 0 && !Latest(f.Effects).activeSelf, source.name + " disabling effects hides all active fragments");
            f.Effects.enabled = true;
            f.Effects.Play(style, f.Target, Quaternion.identity, Vector3.one * 3f, appearance, 43);
            Check(f.Effects.ActiveBurstCount == 1 && f.Effects.CreatedBurstCount == 16, source.name + " effects resume by reusing the same objects");
            f.Effects.Play(new RockBreakStyle(new Sprite[] { null }), f.Target, Quaternion.identity, Vector3.one, appearance, 44);
            Check(f.Effects.ActiveBurstCount == 1, source.name + " absent fragment configuration safely skips the effect");
            advance(1f);
            for (int i = 0; i < 32; i++) { f.Effects.Play(style, f.Target, Quaternion.identity, Vector3.one, appearance, (uint)i); advance(1f); }
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i++) { f.Effects.Play(style, f.Target, Quaternion.identity, Vector3.one, appearance, (uint)i); advance(1f); }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            Check(allocated == 0 && f.Effects.CreatedBurstCount == 16, source.name + " 1000 warmed bursts allocate " + allocated + " managed bytes");
        }

        var panel = AssetDatabase.LoadAssetAtPath<RockTypeDefinition>("Assets/Prefabs/DrillGame/Dash Down Type.asset");
        Fixture panelFixture = Create(panel, material);
        Check(!panelFixture.Grid.HitRockAt(panelFixture.Target, 5).HadRock && !panelFixture.Grid.TryDestroyRockAt(panelFixture.Target) && panelFixture.Effects.ActiveBurstCount == 0,
            "Dash panels remain reusable and never emit rock destruction effects");
        string scene = File.ReadAllText(Path.Combine(Application.dataPath, "../SceneBindings.txt"));
        Check(scene.Contains("guid: db01f4867f1c4c83b458b23c9c0843af") && scene.Contains("maxBursts: 16") && scene.Contains("duration: 0.32"),
            "DrillGame scene exposes configured destruction pool and lifetime on Grid");
    }

    private void Capture(Fixture f, SpriteRenderer source, Sprite[] sprites, Material material)
    {
        // Capture the actual Unity effect, isolated on its own layer.
        string folder = Path.Combine(OutputDirectory, "Frames"); Directory.CreateDirectory(folder);
        var cameraRoot = new GameObject("Preview camera"); owned.Add(cameraRoot);
        var camera = cameraRoot.AddComponent<Camera>(); camera.enabled = false;
        camera.orthographic = true; camera.orthographicSize = 3f;
        camera.transform.position = f.Target + Vector3.back * 10f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color32(34, 32, 52, 255);
        camera.cullingMask = 1 << 30;
        var texture = new RenderTexture(192, 192, 16); texture.Create();
        camera.targetTexture = texture;
        var intact = new GameObject("Preview intact", typeof(SpriteRenderer)); owned.Add(intact);
        intact.layer = 30; intact.transform.position = f.Target; intact.transform.localScale = Vector3.one * 3f;
        var intactRenderer = intact.GetComponent<SpriteRenderer>(); intactRenderer.sprite = source.sprite; intactRenderer.sharedMaterial = material;
        var style = new RockBreakStyle(sprites);
        var advance = Advance(f.Effects);
        for (int frame = 0; frame < 11; frame++)
        {
            if (frame == 1)
            {
                intact.SetActive(false);
                f.Effects.Play(style, f.Target, Quaternion.identity, Vector3.one * 3f, source, 312);
                foreach (SpriteRenderer piece in Latest(f.Effects).GetComponentsInChildren<SpriteRenderer>()) piece.gameObject.layer = 30;
            }
            if (frame > 1) advance(1f / 24f);
            camera.Render();
            RenderTexture previous = RenderTexture.active; RenderTexture.active = texture;
            var image = new Texture2D(192, 192, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, 192, 192), 0, 0); image.Apply();
            File.WriteAllBytes(Path.Combine(folder, "frame-" + frame.ToString("D2") + ".png"), image.EncodeToPNG());
            DestroyImmediate(image); RenderTexture.active = previous;
        }
        camera.targetTexture = null; texture.Release(); DestroyImmediate(texture);
        advance(1f);
    }
}
