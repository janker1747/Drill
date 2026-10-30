using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MetaProgressionVerificationEditor
{
    public static void Run()
    {
        foreach (string suffix in new[] { "Moves", "Damage", "Health", "Speed" })
            PlayerPrefs.DeleteKey("Drill.MetaProgression." + suffix);
        PlayerPrefs.Save();
        EditorSceneManager.OpenScene("Assets/Scenes/DrillGame.unity");
        SessionState.SetBool("MetaProgression.Run", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("MetaProgression.Run", false)) return;
            SessionState.SetBool("MetaProgression.Run", false);
            new GameObject("Meta progression verification").AddComponent<MetaProgressionVerification>();
        };
    }
}
