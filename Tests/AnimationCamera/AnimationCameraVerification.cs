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

// Copied into the disposable verification project, never included in the game.
public sealed class AnimationCameraVerification : MonoBehaviour
{
    private readonly StringBuilder report = new();
    private readonly List<UnityEngine.Object> owned = new();
    private int checks, failures;
    private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static void Set(object target, string field, object value) => target.GetType().GetField(field, Flags).SetValue(target, value);
    private static T Get<T>(object target, string field) => (T)target.GetType().GetField(field, Flags).GetValue(target);
    private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method, Flags).Invoke(target, args);
    private void Check(bool condition, string name)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + name);
    }

    private Animator AddAnimator(GameObject root, string name, string controller)
    {
        var child = new GameObject(name, typeof(SpriteRenderer));
        child.transform.SetParent(root.transform, false);
        var animator = child.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Prefabs/Animation/" + controller);
        return animator;
    }

    private void Sample(Animator animator, float time)
    {
        animator.Update(0f);
        animator.Update(time);
    }

    private static void Finish(PlayerMovement movement) => Get<Sequence>(movement, "moveSequence").Complete(true);

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        IEnumerator runner = Run();
        while (true)
        {
            object current;
            bool more;
            try { more = runner.MoveNext(); current = more ? runner.Current : null; }
            catch (Exception exception) { Check(false, exception.ToString()); break; }
            if (!more) break;
            yield return current;
        }
        for (int i = owned.Count - 1; i >= 0; i--) if (owned[i] != null) DestroyImmediate(owned[i]);
        report.AppendLine($"RESULT: {checks - failures}/{checks} passed");
        string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../Tests/AnimationCamera/PlayMode-results.txt"));
        File.WriteAllText(path, report.ToString());
        Debug.Log(report.ToString());
        EditorApplication.Exit(failures == 0 ? 0 : 1);
    }

    private IEnumerator Run()
    {
        yield return null;
        var sheet = AssetDatabase.LoadAllAssetsAtPath("Assets/Scenes/DigAssets_VerySmallSquares/DigAssets/DigAssets_Sheet-export.png").OfType<Sprite>().ToArray();
        Check(sheet.Length > 300, "Original sheet sprites import with their preserved IDs");
        string[] clips = { "WheelAnimation/RightWheelRide", "WheelAnimation/LeftWheelRide", "DrillAnimation/Drilling" };
        foreach (string path in clips)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/Prefabs/Animation/" + path + ".anim");
            var binding = AnimationUtility.GetObjectReferenceCurveBindings(clip).Single();
            var keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);
            int expected = path.Contains("Drilling") ? 6 : 4;
            Check(keys.Select(key => key.value).Distinct().Count() == expected && keys.All(key => key.value is Sprite && sheet.Contains((Sprite)key.value)), path + " uses all original sprite frames");
            Check(clip.isLooping && clip.frameRate == 24f, path + " loops at 24 FPS");
        }

        var player = new GameObject("Player");
        owned.Add(player);
        player.SetActive(false);
        var left = AddAnimator(player, "LeftWheel", "WheelAnimation/LeftWheelController.controller");
        var right = AddAnimator(player, "RightWheel", "WheelAnimation/RigthWheelController.controller");
        var drill = AddAnimator(player, "Drill", "DrillAnimation/DrillAnimatorController.controller");
        var movement = player.AddComponent<PlayerMovement>();
        var state = player.AddComponent<PlayerSystem>();
        var animation = player.AddComponent<PlayerAnimation>();
        Set(movement, "limitToCameraTop", false);
        player.SetActive(true);
        Set(state, "extraMovementSpeed", 0f);
        Set(state, "extraDamage", 0);
        Set(state, "<CurrentMoves>k__BackingField", 10);
        Set(state, "<CurrentHealth>k__BackingField", 1);
        Set(state, "<Phase>k__BackingField", RunPhase.Playing);
        state.enabled = false;
        // Keep input from affecting the deterministic tween/controller samples.
        yield return null;
        foreach (var animator in new[] { left, right, drill }) Sample(animator, 0f);
        Sprite idleLeft = left.GetComponent<SpriteRenderer>().sprite;
        Sprite idleRight = right.GetComponent<SpriteRenderer>().sprite;
        Sprite idleDrill = drill.GetComponent<SpriteRenderer>().sprite;
        Check(!left.GetBool("isMove") && !right.GetBool("isMove") && !drill.GetBool("isMove"), "All parts start in idle");
        foreach (var animator in new[] { left, right, drill }) Sample(animator, 0.3f);
        Check(left.GetComponent<SpriteRenderer>().sprite == idleLeft && right.GetComponent<SpriteRenderer>().sprite == idleRight && drill.GetComponent<SpriteRenderer>().sprite == idleDrill,
            "Idle sprites remain still instead of playing a ride cycle on startup");
        Check(movement.TryMove(Vector2Int.right), "Manual step starts");
        Check(left.GetBool("isMove") && right.GetBool("isMove") && !drill.GetBool("isMove"), "Movement immediately starts both tracks without drilling empty space");
        Sample(left, 0.06f); Sample(right, 0.06f);
        Check(left.GetComponent<SpriteRenderer>().sprite != idleLeft && right.GetComponent<SpriteRenderer>().sprite != idleRight, "Both tracks actually change sprite during movement");
        Finish(movement);
        Call(animation, "LateUpdate");
        Check(left.GetBool("isMove") && right.GetBool("isMove"), "Short steps retain a brief visible animation coast");
        Set(animation, "tracksUntil", Time.time - 1f);
        Set(animation, "drillUntil", Time.time - 1f);
        Call(animation, "LateUpdate");
        Sample(left, 0.001f); Sample(right, 0.001f);
        Check(!left.GetBool("isMove") && left.GetComponent<SpriteRenderer>().sprite == idleLeft && right.GetComponent<SpriteRenderer>().sprite == idleRight, "Tracks return to static idle after coasting");

        var rock = new GameObject("Test rock", typeof(SpriteRenderer));
        owned.Add(rock); rock.SetActive(false);
        rock.GetComponent<SpriteRenderer>().sprite = sheet[0];
        var type = ScriptableObject.CreateInstance<RockTypeDefinition>();
        owned.Add(type);
        Set(type, "prefab", rock); Set(type, "maxHealth", 5);
        var gridRoot = new GameObject("Test grid"); owned.Add(gridRoot); gridRoot.SetActive(false);
        var grid = gridRoot.AddComponent<RockGridSpawner>();
        Set(grid, "player", player.transform); Set(grid, "rockTypes", new[] { type });
        Set(grid, "useCameraBounds", false); Set(grid, "horizontalRadius", 2);
        Set(grid, "rowsAhead", 4); Set(grid, "rowsBehind", 1); Set(grid, "warmPoolPerType", 0);
        gridRoot.SetActive(true); Call(grid, "Start"); grid.enabled = false;
        Set(movement, "rockSpawner", grid);
        Check(movement.TryMove(Vector2Int.down) && movement.IsDrilling, "Nonlethal hit is recognized as drilling");
        Check(drill.GetBool("isMove"), "Rock impact immediately starts drill animation");
        Sample(drill, 0.06f);
        Check(drill.GetComponent<SpriteRenderer>().sprite != idleDrill, "Drill actually changes through the six sheet frames");
        Set(movement, "automaticStep", true); Call(animation, "LateUpdate");
        Check(left.speed >= 1.75f && right.speed >= 1.75f, "Dash boosts track playback speed");
        Set(movement, "automaticStep", false); Finish(movement);
        Set(animation, "tracksUntil", Time.time - 1f); Set(animation, "drillUntil", Time.time - 1f);
        Call(animation, "LateUpdate"); Sample(drill, 0.001f);
        Check(!drill.GetBool("isMove") && drill.GetComponent<SpriteRenderer>().sprite == idleDrill, "Drill returns to idle after rebound and coast");
        movement.TryMove(Vector2Int.down);
        state.TakeDamage(100);
        Check(!left.GetBool("isMove") && !right.GetBool("isMove") && !drill.GetBool("isMove"), "Death immediately stops all animation parameters");
        Call(movement, "Update");

        var target = new GameObject("Camera target"); owned.Add(target);
        var cameraRoot = new GameObject("Follow camera"); owned.Add(cameraRoot); cameraRoot.SetActive(false);
        var follow = cameraRoot.AddComponent<CameraFollow>();
        Set(follow, "target", target.transform);
        cameraRoot.transform.position = Vector3.back * 10f;
        cameraRoot.SetActive(true); follow.enabled = false;
        Check(Mathf.Approximately(Get<float>(follow, "smoothTime"), 0.38f) && Get<float>(follow, "maxFollowSpeed") == 30f,
            "Camera defaults use softer damping and a bounded catch-up speed");
        var endpoints = new List<Vector3>();
        foreach (int fps in new[] { 30, 60, 120 })
        {
            cameraRoot.transform.position = Vector3.back * 10f;
            Set(follow, "velocity", Vector3.zero); Set(follow, "previousTargetY", 0f);
            target.transform.position = new Vector3(9f, -9f, 0f);
            bool bounded = true, monotonic = true;
            Vector3 previous = cameraRoot.transform.position;
            for (int i = 0; i < fps; i++)
            {
                Call(follow, "Follow", 1f / fps);
                Vector3 next = cameraRoot.transform.position;
                bounded &= Vector3.Distance(previous, next) <= 30f / fps + 0.001f;
                monotonic &= next.y <= previous.y && next.y >= -9f && next.x >= previous.x && next.x <= 9f;
                previous = next;
            }
            endpoints.Add(cameraRoot.transform.position);
            Check(bounded && monotonic, "At " + fps + " FPS camera catches up within speed cap and without overshoot");
        }
        Check(Vector3.Distance(endpoints[0], endpoints[2]) < 0.1f, "Camera response stays consistent across 30/60/120 FPS");
        float heldY = cameraRoot.transform.position.y;
        target.transform.position = new Vector3(12f, -8f, 0f);
        Call(follow, "Follow", 1f / 60f);
        Check(cameraRoot.transform.position.y == heldY, "Upward player movement preserves the downward-only camera rule");
        Check(cameraRoot.transform.position.z == -10f, "Following preserves camera Z");
        Vector3 paused = cameraRoot.transform.position;
        Call(follow, "Follow", 0f);
        Check(cameraRoot.transform.position == paused, "Zero delta time leaves camera still");
        target.transform.position = new Vector3(12f, -100f, 0f);
        Call(follow, "Follow", 1f / 60f);
        Check(Vector3.Distance(paused, cameraRoot.transform.position) <= 0.501f, "A large dash displacement cannot snap the camera");
        Set(follow, "followDownOnly", false);
        target.transform.position = new Vector3(12f, 10f, 0f);
        for (int i = 0; i < 120; i++) Call(follow, "Follow", 1f / 60f);
        Check(cameraRoot.transform.position.y > 9f, "Two-way follow option still works");

        string scene = File.ReadAllText(Path.Combine(Application.dataPath, "../SceneBindings.txt"));
        Check(scene.Contains("guid: a7844fc587aa4c6f8d26c2766e6bf243") && scene.Contains("leftTrack: {fileID: 1665636996}") && scene.Contains("drill: {fileID: 1301169005}"),
            "DrillGame scene connects the animation component to its actual child animators");
        Check(scene.Contains("smoothTime: 0.38") && scene.Contains("maxFollowSpeed: 30"), "DrillGame camera uses the new settings");
    }
}
