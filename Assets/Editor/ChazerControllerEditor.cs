using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(ChazerController))]
public sealed class ChazerControllerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying) return;
        var chazer = (ChazerController)target;
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.IntField("Drilled Cells", chazer.DrilledCellCount);
            EditorGUILayout.Toggle("Is Chasing", chazer.IsChasing);
            EditorGUILayout.IntField("Pending Steps (Max 50)", chazer.PendingStepCount);
            EditorGUILayout.IntField("Return Steps (Max 10)", chazer.ReturnStepCount);
            EditorGUILayout.Toggle("Is Retreating", chazer.IsRetreating);
            EditorGUILayout.FloatField("Cooldown Remaining", chazer.CooldownRemaining);
        }
    }
    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
