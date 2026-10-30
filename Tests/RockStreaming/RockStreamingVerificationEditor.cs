using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RockStreamingVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        SessionState.SetBool("RockStreaming.Run", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("RockStreaming.Run", false)) return;
            SessionState.SetBool("RockStreaming.Run", false);
            new GameObject("Rock streaming verification").AddComponent<RockStreamingVerification>();
        };
    }

    public static void BuildWebGL()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        new GameObject("Rock streaming verification").AddComponent<RockStreamingVerification>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/Scenes/RockStreamingBrowserTests.unity");
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
        PlayerSettings.WebGL.initialMemorySize = 64;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/RockStreamingBrowserTests.unity" },
            locationPathName = "../RockStreamingWebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        Debug.Log("Rock streaming WebGL build: " + report.summary.result);
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
