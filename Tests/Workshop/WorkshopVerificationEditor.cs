using UnityEditor;
using UnityEngine;

public static class WorkshopVerificationEditor
{
    public static void Run()
    {
        MetaProgressionSetup.Run();MetaProgressionSetup.Run();
        PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillWorkshopVerification";
        SessionState.SetBool("Drill.Workshop.Verify",true);EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]private static void Initialize()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("Drill.Workshop.Verify",false))return;
            SessionState.SetBool("Drill.Workshop.Verify",false);new GameObject("Workshop verification").AddComponent<WorkshopVerification>();
        };
    }
}
