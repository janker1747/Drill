using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class RockEconomyVerificationEditor
{
    public static void Run()
    {
        ShopWindowSetup.Run();
        PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillEconomyVerification";
        SessionState.SetBool("Drill.Economy.Verify",true);EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]private static void Initialize()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("Drill.Economy.Verify",false))return;
            SessionState.SetBool("Drill.Economy.Verify",false);new GameObject("Economy verification").AddComponent<RockEconomyVerification>();
        };
    }
    public static void BuildWebGL()
    {
        RockEconomySetup.Run();PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillEconomyVerification";
        new GameObject("Economy verification").AddComponent<RockEconomyVerification>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),"Assets/Scenes/EconomyBrowserTests.unity");
        System.IO.File.WriteAllText("Assets/link.xml","<linker><assembly fullname=\"Assembly-CSharp\" preserve=\"all\" /></linker>");AssetDatabase.Refresh();
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.exceptionSupport=WebGLExceptionSupport.FullWithStacktrace;PlayerSettings.WebGL.initialMemorySize=128;
#if UNITY_WEBGL
        // Functional verification build; shipping performance settings stay in the main project.
        UnityEditor.WebGL.UserBuildSettings.codeOptimization=UnityEditor.WebGL.WasmCodeOptimization.BuildTimes;
#endif
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{"Assets/Scenes/EconomyBrowserTests.unity"},locationPathName="../RockEconomyWebGL",target=BuildTarget.WebGL,options=BuildOptions.None});
        EditorApplication.Exit(result.summary.result==BuildResult.Succeeded?0:1);
    }
}
