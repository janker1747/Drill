using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StartFlowVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        PlayerSettings.companyName = "CodexVerification";
        PlayerSettings.productName = "DrillStartFlowVerification";
        SessionState.SetBool("Drill.StartFlow.Verify", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Drill.StartFlow.Verify", false)) return;
            SessionState.SetBool("Drill.StartFlow.Verify", false);
            new GameObject("Start flow verification").AddComponent<StartFlowVerification>();
        };
    }
}
