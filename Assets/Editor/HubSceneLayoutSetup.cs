using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public static class HubSceneLayoutSetup
{
    [MenuItem("Tools/Drill/Use Current Hub Layout As Reference")]
    public static void Run()
    {
        if (Application.isPlaying) throw new InvalidOperationException("Capture the authored layout outside Play Mode.");
        var view = Object.FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if (view == null) throw new InvalidOperationException("Open the scene with the hub.");
        Undo.RegisterFullObjectHierarchyUndo(view.gameObject, "Capture authored hub layout");
        Canvas.ForceUpdateCanvases();
        HubSceneLayoutPreview.CaptureReference(view);
        var data = new SerializedObject(view);
        RectTransform Get(string name) => (RectTransform)data.FindProperty(name).objectReferenceValue;
        var shade = Get("shade");
        var backing = view.transform.Find("Grid occlusion backing") as RectTransform;
        if (backing == null)
        {
            backing = new GameObject("Grid occlusion backing", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
                .GetComponent<RectTransform>();
            backing.SetParent(view.transform, false); backing.SetAsFirstSibling();
        }
        var image = backing.GetComponent<Image>(); image.color = new Color32(9, 13, 21, 255);
        image.sprite = null; image.raycastTarget = false;
        backing.anchorMin = Vector2.zero; backing.anchorMax = new Vector2(1, 0);
        backing.pivot = new Vector2(.5f, 0); backing.anchoredPosition = Vector2.zero;
        var corners = new Vector3[4]; shade.GetWorldCorners(corners);
        var root = (RectTransform)view.transform;
        backing.sizeDelta = new Vector2(0, root.InverseTransformPoint(corners[2]).y - root.rect.yMin);
        var layout = view.GetComponent<HubSceneLayout>();
        if (layout == null) layout = view.gameObject.AddComponent<HubSceneLayout>();
        layout.Capture(shade, Get("design"), Get("pilotRect"), Get("badge"), backing);
        EditorUtility.SetDirty(layout);
        EditorSceneManager.MarkSceneDirty(view.gameObject.scene);
        EditorSceneManager.SaveScene(view.gameObject.scene);
    }
}
