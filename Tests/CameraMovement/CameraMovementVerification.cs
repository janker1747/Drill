using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

public sealed class CameraMovementVerification : MonoBehaviour
{
    private readonly StringBuilder report = new StringBuilder();
    private int checks, failures;
    private static void Set(object target, string field, object value)
        => target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    private static Action Tick(object target, string method)
        => (Action)Delegate.CreateDelegate(typeof(Action), target,
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic));
    private void Check(bool condition, string message)
    {
        checks++;
        if (!condition) failures++;
        report.AppendLine((condition ? "PASS " : "FAIL ") + message);
    }
    private static void CompleteStep(PlayerMovement movement)
    {
        Set(movement, "stepElapsed", 1f);
        Tick(movement, "UpdateStep")();
    }
    private IEnumerator Start()
    {
        yield return null;
        GameObject player = new GameObject("Player");
        var state = player.AddComponent<PlayerSystem>();
        state.enabled = false;
        var movement = player.AddComponent<PlayerMovement>();
        movement.enabled = false;
        GameObject cameraObject = new GameObject("Camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.transform.position = new Vector3(0f, 0f, -10f);
        var follow = cameraObject.AddComponent<CameraFollow>();
        follow.enabled = false;
        Set(follow, "target", player.transform);
        Set(follow, "smoothTime", 0f);
        Action followTick = Tick(follow, "LateUpdate");
        player.transform.position = new Vector3(4f, -6f, 0f);
        followTick();
        Check(camera.transform.position == new Vector3(4f, -6f, -10f), "Camera follows down and sideways, preserving Z");
        player.transform.position = new Vector3(6f, -3f, 0f);
        followTick();
        Check(camera.transform.position == new Vector3(6f, -6f, -10f), "Upward player movement keeps camera Y and follows X");
        player.transform.position = new Vector3(6f, -5f, 0f);
        followTick();
        Check(camera.transform.position.y == -6f, "Camera does not climb when returning inside the current view");
        player.transform.position = new Vector3(6f, -9f, 0f);
        followTick();
        Check(camera.transform.position.y == -9f, "Descending beyond the held camera position resumes following");
        Set(follow, "smoothTime", 0.18f);
        player.transform.position = new Vector3(6f, -15f, 0f);
        followTick();
        float beforeReverse = camera.transform.position.y;
        Check(beforeReverse < -9f, "Smooth following moves the camera down");
        player.transform.position = new Vector3(6f, -14f, 0f);
        followTick();
        Check(camera.transform.position.y == beforeReverse, "Reversing upward clears vertical smoothing inertia immediately");
        Set(follow, "smoothTime", 0f);
        Set(follow, "followDownOnly", false);
        player.transform.position = new Vector3(6f, -8f, 0f);
        followTick();
        Check(camera.transform.position.y == -8f, "Inspector toggle restores two-way camera following");

        Set(movement, "boundsCamera", camera);
        Set(movement, "topBoundaryPadding", 1.5f);
        camera.transform.position = new Vector3(0f, 0f, -10f);
        player.transform.position = Vector3.zero;
        int moves = state.CurrentMoves;
        Check(movement.TryMove(Vector2Int.up), "Upward step within the camera top is accepted");
        Set(follow, "followDownOnly", true);
        Set(follow, "offset", new Vector2(0f, -2f));
        followTick();
        Check(camera.transform.position.y == 0f, "Camera freezes on the first frame of an upward step, before position changes");
        Check(!movement.TryMove(Vector2Int.up), "A second command cannot spend a move during an active step");
        CompleteStep(movement);
        Check(player.transform.position == new Vector3(0f, 3f, 0f) && state.CurrentMoves == moves - 1,
            "Accepted step stays on the grid and spends exactly one move");
        Quaternion rotation = player.transform.rotation;
        Check(!movement.TryMove(Vector2Int.up) && state.CurrentMoves == moves - 1 && player.transform.rotation == rotation,
            "Step past camera top is blocked without spending a move or rotating");
        player.transform.position = Vector3.zero;
        camera.transform.position = new Vector3(0f, -3f, -10f);
        Check(!movement.TryMove(Vector2Int.up), "Upper boundary follows the current camera position");
        camera.orthographicSize = 8f;
        Check(movement.TryMove(Vector2Int.up), "Changing camera size updates the boundary without rebuilding it");
        CompleteStep(movement);
        camera.transform.position = new Vector3(0f, 0f, -10f);
        camera.orthographicSize = 6f;
        Check(!movement.TryMove(Vector2Int.up), "Inspector padding keeps player clearance below the top");
        Set(movement, "topBoundaryPadding", 0f);
        Check(movement.TryMove(Vector2Int.up), "A step exactly at the top is accepted with zero padding");
        CompleteStep(movement);
        Set(movement, "limitToCameraTop", false);
        Check(movement.TryMove(Vector2Int.up), "Inspector toggle disables the upper boundary");
        CompleteStep(movement);
        moves = state.CurrentMoves;
        Check(!movement.TryMove(Vector2Int.zero) && !movement.TryMove(Vector2Int.one) && state.CurrentMoves == moves,
            "Invalid directions do not spend moves");
        report.AppendLine($"RESULT: {checks - failures}/{checks} passed");
        string result = report.ToString();
        File.WriteAllText(Path.GetFullPath("../CameraMovement-results.txt"), result);
        Debug.Log(result);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.Exit(failures == 0 ? 0 : 1);
#endif
    }
}
