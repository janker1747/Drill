using UnityEditor;
using UnityEditor.SceneManagement;

// Reuse the purchase/save regression against the migrated scene, without rebuilding its windows.
public static class WorkstationVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        PlayerSettings.companyName="CodexVerification";
        PlayerSettings.productName="DrillWorkshopVerification";
        SessionState.SetBool("Drill.Workshop.Verify",true);
        EditorApplication.isPlaying=true;
    }
}
