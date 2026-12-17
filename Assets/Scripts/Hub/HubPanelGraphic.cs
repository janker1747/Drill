using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Small, texture-free pixel console panels. Borders keep their thickness when resized.</summary>
[AddComponentMenu("UI/Drill Console Panel")]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class HubPanelGraphic : MaskableGraphic, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public enum PanelStyle { Panel, Primary, Inset, Brackets, Badge, Frame, Selected }
    [SerializeField] private PanelStyle style;
    [SerializeField] private bool populated = true;
    private bool pressed;
    [SerializeField] private bool workstationTheme;
    public bool WorkstationTheme { get => workstationTheme; set { workstationTheme = value; SetVerticesDirty(); } }
    public PanelStyle Style { get => style; set { style = value; SetVerticesDirty(); } }
    public void SetPopulated(bool value) { if (populated == value) return; populated = value; SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0 || r.height <= 0) return;
        Color edge = workstationTheme ? WorkstationPalette.Ink : Ink;
        Color rim = workstationTheme ? WorkstationPalette.Rim : Rim;
        Color accent = workstationTheme ? WorkstationPalette.Orange : Cyan;
        Color light = workstationTheme ? WorkstationPalette.Olive : new Color32(53, 110, 149, 255);
        Color fill = style == PanelStyle.Primary ? (workstationTheme ? WorkstationPalette.Orange : Orange) :
            style == PanelStyle.Selected ? WorkstationPalette.Selected :
            workstationTheme ? (style == PanelStyle.Inset ? WorkstationPalette.Well : WorkstationPalette.Face) :
            style == PanelStyle.Inset ? new Color32(10, 25, 40, 255) : Navy;
        if (style == PanelStyle.Brackets)
        {
            float length = Mathf.Min(12, Mathf.Min(r.width, r.height) * .3f);
            Corners(mesh, r, length, edge, 4);
            Corners(mesh, Inset(r, 1), length - 1,
                workstationTheme ? (populated ? light : rim) : populated ? new Color32(119, 166, 191, 255) : Muted, 3);
            return;
        }
        bool small = style == PanelStyle.Inset || style == PanelStyle.Badge;
        float cut = small ? 2 : 4;
        Bevel(mesh, r, cut, edge);
        Bevel(mesh, Inset(r, 1), Mathf.Max(1, cut - 1), workstationTheme ?
            (style == PanelStyle.Primary || style == PanelStyle.Selected ? accent : rim) : small ? Rim : new Color32(30, 85, 124, 255));
        Rect face = Inset(r, small ? 2 : 3);
        if (pressed) { face.yMax -= 1; }
        Bevel(mesh, face, Mathf.Max(1, cut - 2), fill);
        Rect top = new Rect(face.xMin + cut, face.yMax - 1, Mathf.Max(0, face.width - cut * 2), 1);
        Quad(mesh, top, style == PanelStyle.Primary ? (workstationTheme ? WorkstationPalette.Amber : Amber) : light);
        Quad(mesh, new Rect(face.xMin + cut, face.yMin, Mathf.Max(0, face.width - cut * 2), 1),
            style == PanelStyle.Primary ? new Color32(177, 77, 8, 255) : edge);
        if (style != PanelStyle.Badge)
            Corners(mesh, r, small ? 4 : Mathf.Min(9, r.height * .25f),
                workstationTheme ? (style == PanelStyle.Frame || style == PanelStyle.Primary || style == PanelStyle.Selected ? accent : light) : small ? Rim : Cyan,
                small ? 1 : 3);
    }

    private void Corners(VertexHelper mesh, Rect r, float length, Color tint, float thickness)
    {
        for (int x = 0; x < 2; x++) for (int y = 0; y < 2; y++)
        {
            float px = x == 0 ? r.xMin + 2 : r.xMax - 2 - length;
            float py = y == 0 ? r.yMin + 2 : r.yMax - 2 - thickness;
            Quad(mesh, new Rect(px, py, length, thickness), tint);
            px = x == 0 ? r.xMin + 2 : r.xMax - 2 - thickness;
            py = y == 0 ? r.yMin + 2 : r.yMax - 2 - length;
            Quad(mesh, new Rect(px, py, thickness, length), tint);
            if (style != PanelStyle.Inset && populated)
                Quad(mesh, new Rect(px, y == 0 ? r.yMin + 2 : r.yMax - 3, 1, 1),
                    workstationTheme ? WorkstationPalette.Cream : new Color32(193, 249, 255, 255));
        }
    }

    private void Bevel(VertexHelper mesh, Rect r, float cut, Color tint)
    {
        if (r.width <= 0 || r.height <= 0) return;
        cut = Mathf.Min(cut, Mathf.Min(r.width, r.height) * .5f);
        int start = mesh.currentVertCount;
        mesh.AddVert(r.center, tint * color, Vector2.zero);
        var points = new[] { new Vector2(r.xMin + cut, r.yMin), new Vector2(r.xMax - cut, r.yMin),
            new Vector2(r.xMax, r.yMin + cut), new Vector2(r.xMax, r.yMax - cut),
            new Vector2(r.xMax - cut, r.yMax), new Vector2(r.xMin + cut, r.yMax),
            new Vector2(r.xMin, r.yMax - cut), new Vector2(r.xMin, r.yMin + cut) };
        foreach (var p in points) mesh.AddVert(p, tint * color, Vector2.zero);
        for (int i = 0; i < 8; i++) mesh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % 8);
    }
    private void Quad(VertexHelper mesh, Rect r, Color tint)
    {
        if (r.width <= 0 || r.height <= 0) return;
        int start = mesh.currentVertCount; Color32 c = tint * color;
        mesh.AddVert(new Vector2(r.xMin, r.yMin), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMin, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMax), c, Vector2.zero);
        mesh.AddVert(new Vector2(r.xMax, r.yMin), c, Vector2.zero);
        mesh.AddTriangle(start, start + 1, start + 2); mesh.AddTriangle(start + 2, start + 3, start);
    }
    private static Rect Inset(Rect r, float n) => new Rect(r.x + n, r.y + n, r.width - n * 2, r.height - n * 2);
    private static readonly Color Ink = new Color32(3, 11, 22, 255), Navy = new Color32(15, 35, 55, 255),
        Rim = new Color32(39, 108, 149, 255), Cyan = new Color32(62, 221, 244, 255),
        Muted = new Color32(69, 108, 130, 255), Orange = new Color32(237, 137, 10, 255), Amber = new Color32(255, 193, 54, 255);
    public void OnPointerDown(PointerEventData data)
    {
        var button = GetComponent<Button>();
        if (data.button == PointerEventData.InputButton.Left && button != null && button.IsInteractable())
        { pressed = true; SetVerticesDirty(); }
    }
    public void OnPointerUp(PointerEventData data) => Release();
    public void OnPointerExit(PointerEventData data) => Release();
    private void Release() { if (!pressed) return; pressed = false; SetVerticesDirty(); }
    protected override void OnDisable() { pressed = false; base.OnDisable(); }
}
