using UnityEditor;
using UnityEngine;

public static class HubVerificationEditor
{
    public static void Run()
    {
        HubSetup.Run();
        // Rebuilding either existing window must retain valid hub button references.
        ShopWindowSetup.Run();
        MetaProgressionSetup.Run();
        PlayerSettings.companyName = "CodexVerification";
        PlayerSettings.productName = "DrillHubVerification";
        SessionState.SetBool("Drill.Hub.Verify", true);
        EditorApplication.isPlaying = true;
    }
    [InitializeOnLoadMethod] private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Drill.Hub.Verify", false)) return;
            SessionState.SetBool("Drill.Hub.Verify", false);
            new GameObject("Hub verification").AddComponent<HubVerification>();
        };
    }
}
