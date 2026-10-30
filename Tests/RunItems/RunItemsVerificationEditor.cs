using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RunItemsVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        RunItemsSetup.Run();RunItemsSetup.Run();
        PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillRunItemsVerification";
        SessionState.SetBool("Drill.Items.Verify",true);EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod] private static void Initialize()
    {
        EditorApplication.playModeStateChanged+=state=>
        {if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("Drill.Items.Verify",false))return;SessionState.SetBool("Drill.Items.Verify",false);new GameObject("Run Items Verification").AddComponent<RunItemsVerification>();};
    }
    public static void BuildWebGL()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        RunItemsSetup.Run();
        PlayerSettings.companyName="CodexVerification";PlayerSettings.productName="DrillRunItemsBrowserVerification";
        new GameObject("Browser verification").AddComponent<RunItemsBrowserVerification>();
        var scene=EditorSceneManager.GetActiveScene();EditorSceneManager.SaveScene(scene,"Assets/Scenes/RunItemsBrowserTests.unity");
        PlayerSettings.WebGL.compressionFormat=WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.exceptionSupport=WebGLExceptionSupport.FullWithStacktrace;
        PlayerSettings.WebGL.initialMemorySize=128;
        UnityEditor.WebGL.UserBuildSettings.codeOptimization=UnityEditor.WebGL.WasmCodeOptimization.BuildTimes;
        var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{scene.path},locationPathName="../RunItemsWebGL",target=BuildTarget.WebGL,options=BuildOptions.Development});
        Directory.CreateDirectory("../../Tests/RunItems");File.WriteAllText("../../Tests/RunItems/WebGL-build.txt",report.summary.result+"\nBytes: "+report.summary.totalSize+"\nTime: "+report.summary.totalTime);
        EditorApplication.Exit(report.summary.result==UnityEditor.Build.Reporting.BuildResult.Succeeded?0:1);
    }
}
