using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public static class HubSceneLayoutPreview
{
    private const string ReferencePath = "Tests/HubAuthoredLayout/reference.json";
    [Serializable] private sealed class Element
    {
        public string path;
        public Vector2 size, position, anchorMin, anchorMax, pivot;
        public Vector3 scale;
    }
    [Serializable] private sealed class Reference
    {
        public Element[] elements;
    }
    private static Reference reference;

    public static void CaptureReference(HubView view)
    {
        var data = new SerializedObject(view);
        var content = (RectTransform)data.FindProperty("design").objectReferenceValue;
        reference = new Reference
        {
            elements = content.GetComponentsInChildren<RectTransform>(true).Where(r => r != content).Select(r => new Element
            {
                path = PathWithin(r, content), size = r.rect.size, position = r.anchoredPosition,
                anchorMin = r.anchorMin, anchorMax = r.anchorMax, pivot = r.pivot, scale = r.localScale
            }).ToArray()
        };
        Directory.CreateDirectory("Tests/HubAuthoredLayout");
        File.WriteAllText(ReferencePath, JsonUtility.ToJson(reference, true));
    }

    public static void Validate(HubView view, RectTransform root, Rect safe, string name, Action<bool, string> check)
    {
        if (reference == null) reference = JsonUtility.FromJson<Reference>(File.ReadAllText(ReferencePath));
        var data = new SerializedObject(view);
        var panel = (RectTransform)data.FindProperty("shade").objectReferenceValue;
        var content = (RectTransform)data.FindProperty("design").objectReferenceValue;
        var layout = view.GetComponent<HubSceneLayout>();
        Rect panelBounds = Bounds(root, panel), contentBounds = Bounds(root, content);
        var expected = layout.ReferencePanelSize;
        check(Mathf.Abs(panelBounds.width / panelBounds.height - expected.x / expected.y) < .001f,
            name + " panel retains the scene-authored aspect ratio");
        check(panelBounds.height <= safe.height * layout.MaximumHeightFraction + .1f,
            name + " menu never exceeds the authored height share");
        check(Contains(safe, panelBounds) && Contains(panelBounds, contentBounds),
            name + " complete authored composition fits the safe area");
        check(reference.elements.All(e => Matches(content.Find(e.path) as RectTransform, e)),
            name + " every authored child keeps its size, anchors, position and scale");
        var backing = root.Find("Grid occlusion backing") as RectTransform;
        Rect cover = Bounds(root, backing);
        check(backing.GetComponent<Image>().color.a == 1 && cover.xMin <= root.rect.xMin + .1f &&
            cover.xMax >= root.rect.xMax - .1f && cover.yMax >= panelBounds.yMax - .1f,
            name + " opaque backing covers rocks across the full viewport width");
        check(content.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy)
            .All(b => Contains(panelBounds, Bounds(root, (RectTransform)b.transform))),
            name + " all authored buttons remain inside the panel");
        foreach (var field in new[] { "pilotRect", "badge" })
        {
            var rect = (RectTransform)data.FindProperty(field).objectReferenceValue;
            if (rect != null) check(Contains(safe, Bounds(root, rect)) && Bounds(root, rect).yMin >= panelBounds.yMax - .1f,
                name + " " + field + " stays above the compact menu and within safe bounds");
        }
    }

    private static bool Matches(RectTransform r, Element e) => r != null &&
        Vector2.Distance(r.rect.size, e.size) < .03f && Vector2.Distance(r.anchoredPosition, e.position) < .03f &&
        Vector2.Distance(r.anchorMin, e.anchorMin) < .001f && Vector2.Distance(r.anchorMax, e.anchorMax) < .001f &&
        Vector2.Distance(r.pivot, e.pivot) < .001f && Vector3.Distance(r.localScale, e.scale) < .001f;

    private static string PathWithin(Transform target, Transform root)
    {
        string path = target.name;
        while (target.parent != root) { target = target.parent; path = target.name + "/" + path; }
        return path;
    }
    private static Rect Bounds(RectTransform root, RectTransform target)
    {
        var corners = new Vector3[4]; target.GetWorldCorners(corners);
        Vector2 min = root.InverseTransformPoint(corners[0]), max = root.InverseTransformPoint(corners[2]);
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
    private static bool Contains(Rect outer, Rect inner) => inner.xMin >= outer.xMin - .1f && inner.xMax <= outer.xMax + .1f &&
        inner.yMin >= outer.yMin - .1f && inner.yMax <= outer.yMax + .1f;
}
