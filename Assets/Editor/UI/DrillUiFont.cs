using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

public static class DrillUiFont
{
    public const string Path = "Assets/TextMesh Pro/Resources/Fonts & Materials/PixeloidSans-Bold SDF.asset";

    public static TMP_FontAsset Load()
    {
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Path);
        if (font == null) throw new InvalidOperationException("PixeloidSans-Bold SDF is missing.");
        const string characters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя %+-−–:.,…×/()←→—!?";
        string needed = new string(characters.Distinct().Where(c => !font.HasCharacter(c)).ToArray());
        if (needed.Length > 0)
        {
            font.atlasPopulationMode = AtlasPopulationMode.Dynamic;
            font.isMultiAtlasTexturesEnabled = true;
            if (!font.TryAddCharacters(needed, out string missing))
                throw new InvalidOperationException("PixeloidSans-Bold SDF misses: " + missing);
        }
        // Bake UI glyphs in the Editor so browser builds do not create font atlases during play.
        font.atlasPopulationMode = AtlasPopulationMode.Static;
        EditorUtility.SetDirty(font);
        return font;
    }

    public static void ApplyToScene(UnityEngine.SceneManagement.Scene scene)
    {
        var font = Load();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var text in root.GetComponentsInChildren<TMP_Text>(true))
            {
                text.font = font;
                text.fontSharedMaterial = font.material;
                EditorUtility.SetDirty(text);
            }
    }
}
