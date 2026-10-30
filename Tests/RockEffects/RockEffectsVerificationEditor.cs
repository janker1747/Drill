using UnityEditor;
using UnityEngine;
public static class RockEffectsVerificationEditor
{
    public static void Run()
    {
        RockEffectsSetup.Run();RockEffectsSetup.Run();
        System.IO.Directory.CreateDirectory("../../Tests/RockEffects");
        System.IO.File.Copy("Assets/Scenes/DrillGame.unity","../../Tests/RockEffects/ValidatedScene.unity",true);
        PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillRockEffectsVerification";
        SessionState.SetBool("Drill.RockEffects.Verify",true);EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]private static void Initialize()
    {
        EditorApplication.playModeStateChanged+=state=>{if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("Drill.RockEffects.Verify",false))return;SessionState.SetBool("Drill.RockEffects.Verify",false);new GameObject("Rock effect verification").AddComponent<RockEffectsVerification>();};
    }
}
