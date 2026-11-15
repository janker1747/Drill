using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shows the direct distance to the pursuer in grid-cell units.</summary>
public sealed class KatokProximityIndicator : MonoBehaviour
{
    private const float PanelWidth = 160f, DistanceHeight = 42f, SalvoTop = 44f, SalvoHeight = 39f;
    [SerializeField] private ChazerController pursuer;
    [SerializeField] private PlayerSystem player;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private RectTransform panel;
    [SerializeField] private Image icon, dangerFill;
    [SerializeField] private TMP_Text label;
    [SerializeField, Min(1)] private float warningCells=12f, criticalCells=5f;
    private RectTransform host;
    private Vector2 lastSize;
    private Rect lastSafe;
    private int displayedMeters=-1;
    private bool shown;
    private bool displayedWarning;
    private KatokPressure pressure;
    private KatokRunBonuses bonuses;
    private TMP_Text salvoLabel;
    private Image salvoFill;
    private int displayedSeconds=-1;
    private KatokRunBonuses.SalvoDisplay displayedSalvo;
    private bool lastEnglish;
    internal RectTransform TutorialDistanceTarget=>panel;

    private void Awake()
    {
        host=(RectTransform)transform;
        if(player==null)player=FindFirstObjectByType<PlayerSystem>();
        if(movement==null&&player!=null)movement=player.GetComponent<PlayerMovement>();
        if(pursuer==null)pursuer=FindFirstObjectByType<ChazerController>();
        if(pursuer!=null)
        {
            pressure=pursuer.GetComponent<KatokPressure>();
            bonuses=pursuer.GetComponent<KatokRunBonuses>();
        }
        if(panel!=null&&label!=null)BuildSalvoRow();
        SetVisible(false);
    }
    private void OnDisable()=>SetVisible(false);
    private void LateUpdate()
    {
        if(panel==null||player==null||movement==null||pursuer==null)return;
        bool visible=player.IsPlaying&&!player.IsDead&&pursuer.isActiveAndEnabled&&pursuer.IsChasing&&!pursuer.TutorialHeld;
        SetVisible(visible);if(!visible)return;
        Rect safe=GameplayHudLayout.FooterArea(host);
        if(lastSize!=host.rect.size||lastSafe!=safe)Layout(safe);
        Vector3 delta=movement.ProgressPosition-pursuer.transform.position;
        Vector2 cell=movement.CellSize;
        float distance=new Vector2(delta.x/Mathf.Max(.001f,cell.x),delta.y/Mathf.Max(.001f,cell.y)).magnitude;
        // World units are the same metres used by the depth counter.
        int meters=Mathf.CeilToInt(((Vector2)delta).magnitude);
        bool alert=pressure!=null&&(pressure.IsWarning||pressure.IsBoosting);
        if(meters!=displayedMeters||alert!=displayedWarning){displayedMeters=meters;displayedWarning=alert;label.SetText(alert?"КАТОК!  {0} Мт":"КАТОК  {0} Мт",meters);}
        float danger=1f-Mathf.Clamp01(distance/Mathf.Max(1f,warningCells));
        Color tint=alert||distance<=criticalCells?new Color32(255,75,53,255):distance<=warningCells?new Color32(255,185,49,255):new Color32(83,218,238,255);
        label.color=tint;
        if(dangerFill!=null){dangerFill.rectTransform.anchorMax=new Vector2(Mathf.Max(.06f,danger),1f);dangerFill.color=tint;}
        if(icon!=null)
        {
            float pulse=alert||distance<=criticalCells?.75f+.25f*Mathf.Sin(Time.unscaledTime*8f):1f;
            icon.color=new Color(1f,pulse,pulse,1f);
            icon.rectTransform.localScale=Vector3.one*(alert||distance<=criticalCells?1f+.06f*(1f-pulse):1f);
        }
        RefreshSalvo();
    }
    private void BuildSalvoRow()
    {
        var row=new GameObject("Salvo timer",typeof(RectTransform),typeof(HubPanelGraphic));
        var rect=(RectTransform)row.transform;rect.SetParent(panel,false);
        MenuViewport.Pin(rect,new Vector2(0,1),new Vector2(0,1),new Vector2(0,-SalvoTop),new Vector2(PanelWidth,SalvoHeight));
        var background=row.GetComponent<HubPanelGraphic>();background.Style=HubPanelGraphic.PanelStyle.Inset;background.raycastTarget=false;
        salvoLabel=Instantiate(label,rect,false);
        salvoLabel.name="Time until salvo";salvoLabel.raycastTarget=false;
        salvoLabel.alignment=TextAlignmentOptions.Center;
        salvoLabel.enableAutoSizing=true;salvoLabel.fontSizeMin=11;salvoLabel.fontSizeMax=19;
        MenuViewport.Pin(salvoLabel.rectTransform,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-2),new Vector2(148,24));
        var track=AddBar(rect,"Salvo track",new Color32(48,46,49,255));
        MenuViewport.Pin(track.rectTransform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,5),new Vector2(144,8));
        salvoFill=AddBar(track.rectTransform,"Time remaining",new Color32(255,177,56,255));
        salvoFill.rectTransform.anchorMin=Vector2.zero;salvoFill.rectTransform.anchorMax=Vector2.one;
        salvoFill.rectTransform.offsetMin=salvoFill.rectTransform.offsetMax=Vector2.zero;
    }
    private static Image AddBar(RectTransform parent,string name,Color color)
    {
        var bar=new GameObject(name,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        bar.transform.SetParent(parent,false);bar.color=color;bar.raycastTarget=false;
        return bar;
    }
    private void RefreshSalvo()
    {
        if(salvoLabel==null||salvoFill==null)return;
        float seconds=0,duration=1;
        var state=bonuses!=null?bonuses.GetSalvoDisplay(out seconds,out duration):KatokRunBonuses.SalvoDisplay.Unarmed;
        bool en=DrillLanguage.IsEnglish;
        int whole=Mathf.CeilToInt(seconds);
        if(whole!=displayedSeconds||state!=displayedSalvo||lastEnglish!=en)
        {
            displayedSeconds=whole;displayedSalvo=state;lastEnglish=en;
            switch(state)
            {
                case KatokRunBonuses.SalvoDisplay.Countdown: salvoLabel.SetText(en?"SALVO IN {0} s":"ЗАЛП ЧЕРЕЗ {0} с",whole);break;
                case KatokRunBonuses.SalvoDisplay.Aiming: salvoLabel.SetText(en?"AIMING  {0} s":"ПРИЦЕЛ  {0} с",whole);break;
                case KatokRunBonuses.SalvoDisplay.Firing: salvoLabel.text=en?"SALVO INCOMING":"ИДЁТ ЗАЛП";break;
                case KatokRunBonuses.SalvoDisplay.Ready: salvoLabel.text=en?"SALVO READY":"ЗАЛП ГОТОВ";break;
                case KatokRunBonuses.SalvoDisplay.Paused: salvoLabel.text=en?"SALVO PAUSED":"ЗАЛП НА ПАУЗЕ";break;
                default: salvoLabel.text=en?"NO ROCKETS YET":"РАКЕТ ПОКА НЕТ";break;
            }
        }
        bool urgent=state==KatokRunBonuses.SalvoDisplay.Aiming||state==KatokRunBonuses.SalvoDisplay.Firing;
        salvoLabel.color=urgent?new Color32(255,155,91,255):new Color32(255,230,174,255);
        salvoFill.color=urgent?new Color32(255,99,66,255):new Color32(255,177,56,255);
        float fill=state==KatokRunBonuses.SalvoDisplay.Ready||state==KatokRunBonuses.SalvoDisplay.Firing?1f:Mathf.Clamp01(seconds/duration);
        salvoFill.rectTransform.anchorMax=new Vector2(fill,1f);
    }
    private void SetVisible(bool value)
    {
        if(panel!=null&&panel.gameObject.activeSelf!=value)panel.gameObject.SetActive(value);
        if(shown==value)return;shown=value;if(!value){displayedMeters=-1;displayedSeconds=-1;}
    }
    private void Layout(Rect safe)
    {
        lastSize=host.rect.size;lastSafe=safe;
        Rect slot=GameplayHudLayout.PursuitFooterSlot(safe);
        float height=SalvoTop+SalvoHeight;
        float scale=Mathf.Min(slot.width/PanelWidth,slot.height/height);
        MenuViewport.Pin(panel,new Vector2(.5f,.5f),new Vector2(.5f,1),
            new Vector2(slot.center.x,slot.yMin+height*scale),new Vector2(PanelWidth,DistanceHeight));
        panel.localScale=Vector3.one*scale;
    }
}
