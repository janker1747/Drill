using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class CameraStreamingVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("Drill.CameraStreaming.Verify", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Drill.CameraStreaming.Verify", false)) return;
            SessionState.SetBool("Drill.CameraStreaming.Verify", false);
            new GameObject("Experience collection verification").AddComponent<CameraStreamingVerification>();
        };
    }

    public static void BuildWebGL()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        new GameObject("Experience collection verification").AddComponent<CameraStreamingVerification>();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), "Assets/CameraStreamingBrowserTests.unity");
        // Verification only: preserve members invoked through reflection in the test runner.
        System.IO.File.WriteAllText("Assets/link.xml", "<linker><assembly fullname=\"Assembly-CSharp\" preserve=\"all\" /></linker>");
        AssetDatabase.Refresh();
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.FullWithStacktrace;
        PlayerSettings.WebGL.initialMemorySize = 64;
        PlayerSettings.runInBackground = true;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/CameraStreamingBrowserTests.unity" },
            locationPathName = "../CameraStreamingWebGL",
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        });
        EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
