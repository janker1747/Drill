using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Deterministic integration checks against a clone of the actual authored pursuer.
// The live player is never moved, damaged, upgraded or sent into a run.
public static class KatokVerification
{
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private static T Get<T>(object o, string key) => (T)o.GetType().GetField(key, Flags).GetValue(o);
    private static void Set(object o, string key, object value) => o.GetType().GetField(key, Flags).SetValue(o, value);
    public static string Run()
    {
        if (!Application.isPlaying) throw new InvalidOperationException("Enter Play Mode in the hub first.");
        var log = new List<string>();
        Action<bool, string> check = (ok, text) => log.Add((ok ? "PASS " : "FAIL ") + text);
        var source = Object.FindFirstObjectByType<ChazerController>(FindObjectsInactive.Include);
        var sourcePlayer = Object.FindFirstObjectByType<PlayerSystem>();
        var movement = sourcePlayer.GetComponent<PlayerMovement>();
        var grid = Object.FindFirstObjectByType<RockGridSpawner>();
        var camera = Camera.main;
        var followerProperty = typeof(PlayerMovement).GetProperty("TrailFollower", Flags);
        var follower = followerProperty.GetValue(movement);
        string save = PlayerPrefs.GetString("Drill.RockEconomy.v1", "");
        long balance = Object.FindFirstObjectByType<RockEconomy>().Progression.Balance;
        int health = sourcePlayer.CurrentHealth;
        var rootPosition = source.transform.position;
        var cameraPosition = camera.transform.position;
        int mask = camera.cullingMask;
        bool cameraEnabled = camera.enabled;
        float aspect = camera.aspect, size = camera.orthographicSize;
        var holder = new GameObject("Katok verification fixture"); holder.SetActive(false);
        GameObject previewCameraObject = null;
        try
        {
            var clone = Object.Instantiate(source.gameObject, holder.transform, false);
            clone.name = "Katok test clone";
            var chase = clone.GetComponent<ChazerController>();
            var animation = clone.GetComponent<KatokAnimation>();
            var parts = clone.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null).ToArray();
            foreach (var part in parts) part.enabled = true; // Awake must capture the authored enabled states, not the source's runtime hidden state.
            Set(animation, "playerSystem", null); // Only this fixture's visuals ignore the hub phase for controlled sampling.
            holder.SetActive(true);
            typeof(ChazerController).GetMethod("Start", Flags).Invoke(chase, null);
            var tick = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), animation, typeof(KatokAnimation).GetMethod("Advance", Flags));
            var record = (Action<Vector3, Vector3, bool>)Delegate.CreateDelegate(typeof(Action<Vector3, Vector3, bool>), chase, typeof(ChazerController).GetMethod("RecordStep", Flags));
            Action<bool> visibility = on => { foreach (var part in parts) part.enabled = on; };
            Func<Vector3> center = () => { var p = camera.ViewportToWorldPoint(new Vector3(.5f, .65f, 10)); p.z = 0; return p; };
            clone.transform.position = center();
            tick(.1f);
            check(!chase.IsChasing && !animation.IsAnimating && parts.All(r => !r.enabled), "Hub hides every Katok part and starts no animation");
            int threshold = Get<int>(chase, "drilledCellsToStart");
            for (int i = 0; i < threshold - 1; i++) record(rootPosition + Vector3.down * i * 3, rootPosition + Vector3.down * (i + 1) * 3, true);
            tick(.1f);
            check(!chase.IsChasing && !animation.IsAnimating, "The existing drilled-cell activation threshold is preserved");
            record(rootPosition, rootPosition + Vector3.down * 3, true);
            tick(.01f);
            check(chase.IsChasing && parts.All(r => r.enabled) && animation.IsAnimating, "Existing controller activation reveals all five animated parts");
            check(parts.Length == 5 && clone.GetComponentsInChildren<Animator>().Length == 0, "Five sprite parts use one lightweight visual driver");
            var playerParts = sourcePlayer.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == "body" || r.name == "Face" || r.name == "Drill" || r.name == "LeftWheel" || r.name == "RightWheel");
            var playerBounds = KatokSetup.LocalBounds(sourcePlayer.transform, playerParts);
            var own = KatokSetup.LocalBounds(clone.transform, parts);
            check(own.size.x <= playerBounds.size.x + .001f && own.size.y <= playerBounds.size.y + .001f && own.size.x >= playerBounds.size.x * .9f,
                "Full Katok footprint fits the player: " + own.size + " vs " + playerBounds.size);
            var left = Get<SpriteRenderer>(animation, "leftTrack");
            var right = Get<SpriteRenderer>(animation, "rightTrack");
            var roller = Get<SpriteRenderer>(animation, "roller");
            var beacon = Get<SpriteRenderer>(animation, "beacon");
            var body = Get<SpriteRenderer>(animation, "body");
            var leftSeen = new HashSet<Sprite>(); var rightSeen = new HashSet<Sprite>(); var rollerSeen = new HashSet<Sprite>(); var beaconSeen = new HashSet<Sprite>();
            bool rootUnchanged = true;
            for (int i = 0; i < 80; i++)
            {
                clone.transform.position += Vector3.down * .005f;
                Vector3 before = clone.transform.position; Quaternion rotation = clone.transform.rotation;
                tick(1f / 24);
                rootUnchanged &= before == clone.transform.position && rotation == clone.transform.rotation;
                leftSeen.Add(left.sprite); rightSeen.Add(right.sprite); rollerSeen.Add(roller.sprite); beaconSeen.Add(beacon.sprite);
            }
            check(leftSeen.Count == 4 && rightSeen.Count == 4 && rollerSeen.Count == 4 && beaconSeen.Count == 3,
                "Real sprite changes: left=" + leftSeen.Count + ", right=" + rightSeen.Count + ", roller=" + rollerSeen.Count + ", beacon=" + beaconSeen.Count);
            check(rootUnchanged, "Visual animation never changes the gameplay root position or rotation");
            var rollerFrames = Get<Sprite[]>(animation, "rollerFrames");
            check(rollerFrames.All(s => s.bounds.size == rollerFrames[0].bounds.size && s.pivot == rollerFrames[0].pivot), "All roller phases share registered bounds and axle pivot");
            tick(.2f); var bodyAtRest = body.transform.localPosition;
            check(!animation.IsDriveAnimating && left.sprite == Get<Sprite[]>(animation, "leftTrackFrames")[0] && roller.sprite == rollerFrames[0], "Tracks and roller return to idle after the actual movement stops");
            for (int i = 0; i < 24; i++) tick(1f / 24);
            check(body.transform.localPosition == bodyAtRest && !animation.IsDriveAnimating, "The body does not vibrate during the pause between dashes");

            foreach (Vector2 point in new[] { new Vector2(-.4f, .5f), new Vector2(1.4f, .5f), new Vector2(.5f, -.4f), new Vector2(.5f, 1.4f) })
            {
                Vector3 p = camera.ViewportToWorldPoint(new Vector3(point.x, point.y, 10)); p.z = 0; clone.transform.position = p;
                tick(.01f);
                float clock = animation.VisibleAnimationTime; var sprites = parts.Select(r => r.sprite).ToArray();
                var positions = parts.Select(r => r.transform.localPosition).ToArray();
                for (int i = 0; i < 120; i++) tick(1f / 60);
                check(!animation.IsInGameCamera && !animation.IsAnimating && animation.VisibleAnimationTime == clock &&
                    parts.Select((r, i) => r.sprite == sprites[i] && r.transform.localPosition == positions[i]).All(x => x),
                    "Offscreen " + point + ": no sprite changes, vibration or animation clock advancement");
            }
            previewCameraObject = new GameObject("Unrelated rendering camera");
            var other = previewCameraObject.AddComponent<Camera>(); other.enabled = false; other.orthographic = true;
            other.transform.position = clone.transform.position + Vector3.back * 10;
            tick(.1f);
            check(!animation.IsAnimating, "A second camera or Scene View cannot start offscreen game animation");
            clone.transform.position = center(); tick(.01f);
            check(animation.IsInGameCamera && animation.IsAnimating, "Animation resumes when the pursuer returns to the game camera");
            float resumed = animation.VisibleAnimationTime; tick(.01f);
            check(Mathf.Abs(animation.VisibleAnimationTime - resumed - .01f) < .0001f, "Resuming never catches up the offscreen animation time");
            float paused = animation.VisibleAnimationTime; var pausedSprite = beacon.sprite; tick(0);
            check(animation.VisibleAnimationTime == paused && pausedSprite == beacon.sprite && !animation.IsAnimating, "Zero game delta time freezes the visual animation");
            camera.enabled = false; tick(.1f); check(!animation.IsAnimating, "Disabled game camera stops animation"); camera.enabled = true;
            camera.cullingMask = mask & ~(1 << clone.layer); tick(.1f); check(!animation.IsAnimating, "Excluded camera layer stops animation"); camera.cullingMask = mask;
            visibility(false); tick(.1f); check(!animation.IsAnimating, "Hidden renderers cannot animate even inside the viewport"); visibility(true);
            clone.transform.position = camera.transform.position - camera.transform.forward * 2; tick(.1f);
            check(!animation.IsAnimating, "Behind-camera objects do not animate");
            clone.transform.position = camera.transform.position + camera.transform.forward * (camera.farClipPlane + 20); tick(.1f);
            check(!animation.IsAnimating, "Beyond-far-plane objects do not animate");
            foreach (float ratio in new[] { .46f, .5625f, .75f, 1f, 16f / 9 })
            {
                camera.aspect = ratio; clone.transform.position = center(); tick(.01f);
                bool inside = animation.IsInGameCamera;
                var edge = camera.ViewportToWorldPoint(new Vector3(1, .5f, 10)); edge.z = 0; clone.transform.position = edge; tick(.01f);
                check(inside && animation.IsInGameCamera, "Camera aspect " + ratio + " respects the viewport and partially visible sprites");
            }
            camera.aspect = aspect; clone.transform.position = center(); tick(.2f);
            for (int i = 0; i < 100; i++) tick(.001f);
            long allocationStart = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 10000; i++) tick(.001f);
            long allocations = GC.GetAllocatedBytesForCurrentThread() - allocationStart;
            check(allocations == 0, "10000 visible animation checks allocate " + allocations + " managed bytes");
            int objects = clone.GetComponentsInChildren<Transform>().Length;
            for (int i = 0; i < 100; i++) { clone.transform.position += Vector3.down * .001f; tick(.041667f); }
            check(clone.GetComponentsInChildren<Transform>().Length == objects, "Animation creates no runtime objects");
            CaptureAnimation(animation, sourcePlayer, other);
        }
        finally
        {
            Object.DestroyImmediate(holder);
            if (previewCameraObject != null) Object.DestroyImmediate(previewCameraObject);
            followerProperty.SetValue(movement, follower);
            typeof(ChazerController).GetMethod("UpdateProtection", Flags).Invoke(source, null);
            camera.enabled = cameraEnabled; camera.cullingMask = mask; camera.aspect = aspect; camera.orthographicSize = size; camera.transform.position = cameraPosition;
            check(source.transform.position == rootPosition && sourcePlayer.CurrentHealth == health &&
                save == PlayerPrefs.GetString("Drill.RockEconomy.v1", "") && balance == Object.FindFirstObjectByType<RockEconomy>().Progression.Balance,
                "Live pursuer, player health, wallet and save remain unchanged");
        }
        log.Add("RESULT: " + log.Count(x => x.StartsWith("PASS")) + " passed, " + log.Count(x => x.StartsWith("FAIL")) + " failed");
        Directory.CreateDirectory("Docs/Previews/Katok"); File.WriteAllLines("Docs/Previews/Katok/verification.txt", log);
        return string.Join("\n", log);
    }

    private static void CaptureAnimation(KatokAnimation animation, PlayerSystem player, Camera camera)
    {
        var actor = animation.transform;
        var display = new GameObject("Player visual comparison");
        var oldCamera = Get<Camera>(animation, "gameCamera");
        int oldMask = camera.cullingMask;
        var target = new RenderTexture(720, 480, 24); target.Create();
        var previous = RenderTexture.active;
        var pixels = new Texture2D(720, 480, TextureFormat.RGB24, false);
        try
        {
            actor.position = new Vector3(40000 - 2.1f, 40000, 0); actor.rotation = Quaternion.identity;
            display.transform.position = new Vector3(40000 + 2.1f, 40000, 0);
            foreach (var r in player.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.name == "body" || r.name == "Face" || r.name == "Drill" || r.name == "LeftWheel" || r.name == "RightWheel"))
            {
                var go = new GameObject(r.name); go.layer = 30; go.transform.SetParent(display.transform, false);
                go.transform.localPosition = r.transform.localPosition; go.transform.localRotation = r.transform.localRotation; go.transform.localScale = r.transform.localScale;
                var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = r.sprite; sr.sharedMaterial = r.sharedMaterial; sr.sortingOrder = r.sortingOrder;
            }
            foreach (var r in animation.GetComponentsInChildren<SpriteRenderer>()) r.gameObject.layer = 30;
            camera.enabled = true; camera.orthographic = true; camera.orthographicSize = 3.5f; camera.aspect = 1.5f;
            var mainData = Camera.main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var previewData = camera.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            previewData.SetRenderer(new SerializedObject(mainData).FindProperty("m_RendererIndex").intValue);
            camera.transform.position = new Vector3(40000, 40000, -10); camera.transform.rotation = Quaternion.identity;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color32(8, 17, 31, 255);
            // URP also culls Light2D objects by the camera's GameObject layer mask.
            // Keep the real global light visible while isolating this distant stage.
            camera.cullingMask = (1 << 30) | (1 << Object.FindFirstObjectByType<UnityEngine.Rendering.Universal.Light2D>().gameObject.layer);
            camera.targetTexture = target;
            Set(animation, "gameCamera", camera);
            var tick = (Action<float>)Delegate.CreateDelegate(typeof(Action<float>), animation, typeof(KatokAnimation).GetMethod("Advance", Flags));
            Directory.CreateDirectory("Docs/Previews/Katok/Frames");
            for (int i = 0; i < 16; i++)
            {
                Set(animation, "previousPosition", actor.position + Vector3.up * .01f); tick(1f / 24);
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 720, 480), 0, 0); pixels.Apply();
                File.WriteAllBytes("Docs/Previews/Katok/Frames/frame-" + i.ToString("D2") + ".png", pixels.EncodeToPNG());
                if (i == 0) File.WriteAllBytes("Docs/Previews/Katok/player-comparison.png", pixels.EncodeToPNG());
            }
        }
        finally
        {
            Set(animation, "gameCamera", oldCamera); camera.targetTexture = null; camera.cullingMask = oldMask;
            RenderTexture.active = previous; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels); Object.DestroyImmediate(display);
        }
    }
}
