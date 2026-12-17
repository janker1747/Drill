using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

public sealed class BackgroundScrollVerification : MonoBehaviour
{
    private readonly StringBuilder report = new();
    private int checks, failures;
    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private void Check(bool condition, string label)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + label);
    }
    private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.001f;

    private IEnumerator Start()
    {
        yield return null;
        var player = new GameObject("Player");
        var state = player.AddComponent<PlayerSystem>();
        // This movement fixture needs more steps than the game's default move budget.
        Set(state, "maxMoves", 20);
        state.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(state, null);
        state.enabled = false;
        var movement = player.AddComponent<PlayerMovement>();
        movement.enabled = false;
        Set(movement, "limitToCameraTop", false);
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 8f;
        camera.aspect = 0.5625f;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        var back = new GameObject("Back");
        back.transform.position = new Vector3(0f, 0f, 1f);
        back.transform.SetParent(player.transform);
        var renderer = back.AddComponent<SpriteRenderer>();
        renderer.sprite = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Terrain/Background/BackSoilHighRes.png");
        renderer.sharedMaterial = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Terrain/Background/BackScrolling.mat");
        renderer.sortingOrder = -100;
        var scroll = back.AddComponent<BackgroundScroll>();
        scroll.enabled = false;
        Check(back.transform.parent == null, "Background detaches from rotating player");

        void Complete(Vector2Int direction)
        {
            Check(movement.TryMove(direction), "Real player step accepted: " + direction);
            Set(movement, "stepElapsed", 1f);
            movement.GetType().GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
            scroll.RefreshBackground();
        }
        Complete(Vector2Int.right);
        Check(Near(scroll.ScrollOffset.x, 3f), "Right step scrolls texture left by one cell");
        Complete(Vector2Int.left);
        Check(Near(scroll.ScrollOffset.x, 0f), "Left step scrolls texture right by one cell");
        Complete(Vector2Int.down);
        Check(Near(scroll.ScrollOffset.y, 21f), "Down step scrolls texture up and wraps UV offset");
        Vector2 beforeUp = scroll.ScrollOffset;
        Vector3 positionBeforeUp = back.transform.position;
        Complete(Vector2Int.up);
        Check(scroll.ScrollOffset == beforeUp, "Up step does not scroll the texture");
        Check(back.transform.position == positionBeforeUp && player.transform.position.y > back.transform.position.y,
            "Up step leaves background fixed while player climbs relative to the grid");
        Check(back.transform.rotation == Quaternion.identity, "Background stays upright after all drill rotations");
        var properties = new MaterialPropertyBlock();
        renderer.GetPropertyBlock(properties);
        Vector4 uv = properties.GetVector("_BackScroll");
        Check(Near(uv.x, beforeUp.x) && Near(uv.y, beforeUp.y), "Shader receives actual scroll offset");

        Vector4 anchorBeforeUp = properties.GetVector("_BackAnchor");
        Check(movement.TryMove(Vector2Int.up), "Start interpolated upward step");
        Set(movement, "stepElapsed", 0.075f);
        movement.GetType().GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
        scroll.RefreshBackground();
        renderer.GetPropertyBlock(properties);
        Check(back.transform.position == positionBeforeUp && properties.GetVector("_BackAnchor") == anchorBeforeUp &&
            properties.GetVector("_BackScroll") == uv,
            "Sprite and shader coordinates stay fixed during upward interpolation");
        Set(movement, "stepElapsed", 1f);
        movement.GetType().GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
        scroll.RefreshBackground();
        Complete(Vector2Int.down);
        Check(back.transform.position == positionBeforeUp && scroll.ScrollOffset == beforeUp,
            "Returning down above the held depth keeps soil fixed with the held camera");
        Complete(Vector2Int.down);
        Check(Near(back.transform.position.y, positionBeforeUp.y) && scroll.ScrollOffset == beforeUp,
            "Up and down round trip does not shift grid or accumulate background drift");
        Complete(Vector2Int.down);
        Check(Near(back.transform.position.y, positionBeforeUp.y - 3f) && Near(scroll.ScrollOffset.y, 18f),
            "Descending below the held depth resumes sprite following and UV scrolling together");

        Vector2 beforeIdle = scroll.ScrollOffset;
        scroll.RefreshBackground();
        Check(scroll.ScrollOffset == beforeIdle, "Idle frame does not scroll");
        Check(movement.TryMove(Vector2Int.right), "Start smooth step");
        Check(!movement.TryMove(Vector2Int.left), "Command during step is rejected");
        scroll.RefreshBackground();
        Check(scroll.ScrollOffset == beforeIdle, "Rejected command and unstarted interpolation do not scroll");
        Set(movement, "stepElapsed", 0.075f);
        movement.GetType().GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
        scroll.RefreshBackground();
        Check(scroll.ScrollOffset.x > 0f && scroll.ScrollOffset.x < 3f, "Background scrolls during smooth interpolation");
        Set(movement, "stepElapsed", 1f);
        movement.GetType().GetMethod("UpdateStep", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(movement, null);
        scroll.RefreshBackground();

        player.transform.position += new Vector3(-240003f, -240000f, 0f);
        scroll.RefreshBackground();
        Check(scroll.ScrollOffset.x >= 0f && scroll.ScrollOffset.x < 24f &&
            scroll.ScrollOffset.y >= 0f && scroll.ScrollOffset.y < 24f, "Long travel keeps UV coordinates bounded");
        Check(Near(scroll.ScrollOffset.x, 0f), "Negative horizontal wrap keeps the correct texture phase");
        camera.transform.position = player.transform.position + new Vector3(2f, -6f, -10f);
        camera.aspect = 2f;
        camera.orthographicSize = 12f;
        scroll.RefreshBackground();
        Bounds bounds = renderer.bounds;
        Check(bounds.min.x <= camera.transform.position.x - 24f && bounds.max.x >= camera.transform.position.x + 24f &&
            bounds.min.y <= camera.transform.position.y - 12f && bounds.max.y >= camera.transform.position.y + 12f,
            "One sprite covers resized landscape viewport and held camera offset");
        Check(UnityEditor.ShaderUtil.GetShaderMessages(renderer.sharedMaterial.shader).Length == 0,
            "Background shader imports without diagnostics");
        var texture = renderer.sprite.texture;
        var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath("Assets/Art/Terrain/Background/BackSoilHighRes.png");
        Check(texture.width == 2048 && texture.height == 2048 && importer.maxTextureSize == 2048,
            "Final sprite imports at full 2048 x 2048 resolution");
        Check(texture.wrapMode == TextureWrapMode.Repeat && !texture.isReadable,
            "Texture repeats without retaining a CPU pixel copy");
        Check(properties.GetVector("_BackCellSize") == new Vector4(3f, 3f, 0f, 0f),
            "Grid matches player cell dimensions");
        report.AppendLine($"RESULT: {checks - failures}/{checks} passed");
        File.WriteAllText(Path.GetFullPath("../BackgroundScroll-results.txt"), report.ToString());
        Debug.Log(report.ToString());
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
