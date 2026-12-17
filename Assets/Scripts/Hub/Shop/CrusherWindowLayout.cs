using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Local design units are pixels; fit the window inside the screen safe area.
[ExecuteAlways]
public sealed class CrusherWindowLayout : MonoBehaviour
{
    [SerializeField] private RectTransform design, title, depth, stage, reward, continueButton;
    private Vector2 lastSize;
    private Rect lastSafeArea;
    private TMP_Text record, finalDepth, goal, milestone;
    private RectTransform goalStrip, tokenRow;
    private CrusherStationGraphic rail;

    internal void Prepare(TMP_Text earned, TMP_Text wallet, TMP_Text bonus)
    {
        if (design == null || goalStrip != null || earned == null) return;
        if (TryGetComponent<Image>(out var shade)) shade.color = new Color32(16, 13, 23, 243);
        foreach (var panel in design.GetComponentsInChildren<CrusherPixelPanel>(true))
            if (panel.Style != CrusherPixelPanel.PanelStyle.Tray) panel.WorkshopTheme = true;
        if (depth.TryGetComponent<CrusherPixelPanel>(out var inset)) inset.enabled = false;
        if (!continueButton.TryGetComponent<WorkshopPanelFeedback>(out _))
            continueButton.gameObject.AddComponent<WorkshopPanelFeedback>();

        title.GetComponent<TMP_Text>().color = WorkstationPalette.Amber;
        record = depth.Find("Depth Caption")?.GetComponent<TMP_Text>();
        finalDepth = depth.Find("Final Depth")?.GetComponent<TMP_Text>();
        Fit(record, new(0, -17), new(200, 15), 10, WorkstationPalette.Amber);
        Fit(finalDepth, new(0, 5), new(200, 32), 25, WorkstationPalette.Cream);
        depth.sizeDelta = new(204, 46);
        tokenRow = depth.Find("Depth tokens earned") as RectTransform;
        if (tokenRow != null)
        {
            tokenRow.SetParent(design, false);
            Fit(tokenRow.GetComponent<TMP_Text>(), Vector2.zero, new(200, 16), 10, WorkstationPalette.Cream);
        }

        if (reward.Find("Reward Coin") is RectTransform coin)
        {
            coin.anchoredPosition = new(-65, 14);
            coin.sizeDelta = new(27, 27);
        }
        Fit(earned, new(14, 14), new(134, 27), 22, WorkstationPalette.Amber);
        Fit(wallet, new(0, -8), new(188, 14), 10, WorkstationPalette.Cream);
        if (bonus != null)
        {
            bonus.rectTransform.SetParent(reward, false);
            Fit(bonus, new(0, -23), new(188, 13), 9, WorkstationPalette.Olive);
        }
        goalStrip = NewRect("Depth to next token", design, new(202, 35));
        rail = goalStrip.gameObject.AddComponent<CrusherStationGraphic>();
        rail.raycastTarget = false;
        goal = Label("Distance left", earned, goalStrip, new(-31, -8), new(140, 16), 10);
        milestone = Label("Next mark", earned, goalStrip, new(70, -8), new(62, 16), 10);
        goal.alignment = TextAlignmentOptions.Left;
        milestone.alignment = TextAlignmentOptions.Right;
        milestone.color = WorkstationPalette.Amber;
        var target = NewRect("Next token", goalStrip, new(16, 12));
        target.anchoredPosition = new(93, 7);
        target.gameObject.AddComponent<Image>().raycastTarget = false;
        DepthTokenIcon.Apply(target);
        lastSize = Vector2.zero;
    }

    internal static RectTransform NewRect(string name, Transform parent, Vector2 size)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        return rect;
    }

    internal static TMP_Text Label(string name, TMP_Text reference, Transform parent, Vector2 position, Vector2 size, float fontSize)
    {
        var label = NewRect(name, parent, size).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = reference.font;
        label.fontSharedMaterial = reference.fontSharedMaterial;
        label.alignment = TextAlignmentOptions.Center;
        Fit(label, position, size, fontSize, WorkstationPalette.Cream);
        return label;
    }

    private static void Fit(TMP_Text label, Vector2 position, Vector2 size, float fontSize, Color32 color)
    {
        if (label == null) return;
        label.rectTransform.anchoredPosition = position;
        label.rectTransform.sizeDelta = size;
        label.raycastTarget = false;
        label.color = color;
        label.fontSize = label.fontSizeMax = fontSize;
        label.fontSizeMin = Mathf.Min(7, fontSize);
        label.enableAutoSizing = true;
        label.textWrappingMode = TextWrappingModes.NoWrap;
    }

    internal void ShowRun(RockProgression profile)
    {
        if (profile == null || rail == null) return;
        string metres = DrillLanguage.Choose(" м", " m");
        int reached = Mathf.FloorToInt(profile.LastDepth);
        int gain = reached - Mathf.FloorToInt(profile.PreviousBestDepth);
        if (finalDepth != null) finalDepth.text = reached + metres;
        if (record != null)
        {
            record.color = profile.LastRunWasRecord ? WorkstationPalette.Amber : WorkstationPalette.Olive;
            record.text = profile.LastRunWasRecord
                ? DrillLanguage.Choose("НОВЫЙ РЕКОРД", "NEW RECORD") + (profile.PreviousBestDepth > 0 && gain > 0 ? "  +" + gain + metres : "")
                : DrillLanguage.Choose("РЕКОРД  ", "BEST  ") + Mathf.FloorToInt(profile.BestDepth) + metres;
        }
        int next = profile.NextDepthTokenMilestone;
        if (next == 0)
        {
            rail.SetProgress(1);
            goal.text = DrillLanguage.Choose("ВСЕ ЖЕТОНЫ СОБРАНЫ", "ALL TOKENS COLLECTED");
            milestone.text = "";
            return;
        }
        // The entire preceding run maps onto the bar, including retries short of an old mark.
        rail.SetProgress(profile.LastDepth / next);
        int left = Mathf.Max(0, next - reached);
        goal.color = left <= 30 ? WorkstationPalette.Amber : WorkstationPalette.Cream;
        goal.text = RockProgression.TokenReward(next) > 1
            ? DrillLanguage.Choose($"ДО 2 ЖЕТОНОВ {left} м", $"{left} m TO 2 TOKENS")
            : DrillLanguage.Choose($"ДО ЖЕТОНА {left} м", $"{left} m TO TOKEN");
        milestone.text = next + metres;
    }

    private void OnEnable()=>Refresh();
    private void LateUpdate()=>Refresh();
    private void OnRectTransformDimensionsChange()=>Refresh();
    public void Refresh()
    {
        if(design==null)return;
        var host=(RectTransform)transform;
        Vector2 size=host.rect.size; Rect safe=Screen.safeArea;
        if(size==lastSize&&safe==lastSafeArea)return;
        lastSize=size;lastSafeArea=safe;
        float sw=Mathf.Max(1,Screen.width),sh=Mathf.Max(1,Screen.height);
        Vector2 available=new(size.x*safe.width/sw,size.y*safe.height/sh);
        bool wide=available.x>available.y*1.04f;
        bool station = goalStrip != null;
        Vector2 dimensions=station ? (wide ? new(460,260) : new(240,430)) : (wide?new(440,240):new(240,400));
        design.sizeDelta=dimensions;
        design.anchoredPosition=new Vector2(((safe.center.x/sw)-.5f)*size.x,((safe.center.y/sh)-.5f)*size.y);
        float scale=Mathf.Min(available.x/dimensions.x,available.y/dimensions.y)*.96f;
        design.localScale=Vector3.one*Mathf.Max(.01f,scale);
        if (station)
        {
            float x = wide ? 108 : 0;
            title.anchoredPosition = wide ? new(-109, 101) : new(0, 192);
            depth.anchoredPosition = new(x, wide ? 95 : 160);
            stage.anchoredPosition = wide ? new(-109, -16) : new(0, 52);
            stage.localScale = Vector3.one * (wide ? .95f : .76f);
            reward.anchoredPosition = new(x, wide ? 24 : -66);
            reward.sizeDelta = new(208, 72);
            if (tokenRow != null) tokenRow.anchoredPosition = new(x, wide ? -26 : -114);
            goalStrip.anchoredPosition = new(x, wide ? -58 : -144);
            continueButton.anchoredPosition = new(x, wide ? -98 : -183);
            continueButton.sizeDelta = new(208, 34);
            return;
        }
        title.anchoredPosition=new(0,wide?95:173);
        depth.anchoredPosition=new(0,wide?74:146);
        stage.anchoredPosition=wide?new(-100,-23):new(0,15);
        stage.localScale=Vector3.one*(wide?.72f:1f);
        reward.anchoredPosition=wide?new(106,9):new(0,-123);
        reward.sizeDelta=wide?new(184,66):new(210,66);
        continueButton.anchoredPosition=wide?new(106,-64):new(0,-175);
        continueButton.sizeDelta=wide?new(184,29):new(210,29);
    }
}
