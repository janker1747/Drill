using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class BackgroundScrollVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("BackgroundScroll.Run", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("BackgroundScroll.Run", false)) return;
            SessionState.SetBool("BackgroundScroll.Run", false);
            new GameObject("Background verification").AddComponent<BackgroundScrollVerification>();
        };
    }
}
