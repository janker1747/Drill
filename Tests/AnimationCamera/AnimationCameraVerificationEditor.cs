using UnityEditor;
using UnityEditor.SceneManagement;

public static class AnimationCameraVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("Drill.AnimationCamera.Verify", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Drill.AnimationCamera.Verify", false)) return;
            SessionState.SetBool("Drill.AnimationCamera.Verify", false);
            new UnityEngine.GameObject("Animation and camera verification").AddComponent<AnimationCameraVerification>();
        };
    }
}
