using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RockGridSpawner))]
public sealed class RockGridSpawnerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!Application.isPlaying) return;
        var spawner = (RockGridSpawner)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Runtime Memory", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.IntField("Loaded Cells", spawner.LoadedCellCount);
            EditorGUILayout.IntField("Active Rocks", spawner.ActiveRockCount);
            EditorGUILayout.IntField("Cached Rocks", spawner.CachedRockCount);
            EditorGUILayout.IntField("Total Rocks", spawner.TotalRockCount);
            EditorGUILayout.IntField("Pending Cells", spawner.PendingCellCount);
            EditorGUILayout.IntField("Remembered Dug Cells", spawner.RememberedDugCellCount);
            EditorGUILayout.IntField("Creations Since Start", spawner.CreatedRockCount);
            var effects = spawner.GetComponent<RockDestructionEffects>();
            if (effects != null)
            {
                EditorGUILayout.IntField("Active Break Bursts", effects.ActiveBurstCount);
                EditorGUILayout.IntField("Created Break Bursts", effects.CreatedBurstCount);
                EditorGUILayout.IntField("Break Burst Limit", effects.BurstLimit);
            }
        }
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
