using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CameraMovementVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("CameraMovement.Run", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CameraMovement.Run", false)) return;
            SessionState.SetBool("CameraMovement.Run", false);
            new GameObject("Camera movement verification").AddComponent<CameraMovementVerification>();
        };
    }
}
