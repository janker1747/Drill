using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RunUIVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        RunUISetup.Configure();
        SessionState.SetBool("RunUI.Run", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RunUI.Run", false)) return;
            SessionState.SetBool("RunUI.Run", false);
            new GameObject("Run UI verification").AddComponent<RunUIVerification>();
        };
    }
}
