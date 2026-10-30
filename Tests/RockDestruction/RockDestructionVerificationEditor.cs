using UnityEditor;
using UnityEditor.SceneManagement;

public static class RockDestructionVerificationEditor
{
    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        SessionState.SetBool("Drill.RockDestruction.Verify", true);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("Drill.RockDestruction.Verify", false)) return;
            SessionState.SetBool("Drill.RockDestruction.Verify", false);
            new UnityEngine.GameObject("Rock destruction verification").AddComponent<RockDestructionVerification>();
        };
    }
}
