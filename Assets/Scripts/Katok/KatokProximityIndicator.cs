using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Measures threat in cells and displays the gap in the drill's metres.</summary>
public sealed class KatokProximityIndicator : MonoBehaviour
{
    internal enum Threat { Distant, Approaching, Critical }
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
    private CameraFollow follow;
    private GameAudio gameAudio;
    private MineEdgeGraphic edge;
    private TMP_Text recordLabel;
    private float nextVibration, recordTime=-1f;
    private int displayedRecord=-1;
    private bool recordEnglish, recordPassed;
    private const float RecordLeadMeters=42f, RecordCelebrateSeconds=1.45f;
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
        if(panel!=null&&label!=null)
        {
            label.textWrappingMode=TextWrappingModes.NoWrap;
            BuildSalvoRow();
            BuildEdgeFeedback();
        }
        follow=Camera.main?.GetComponent<CameraFollow>();
        gameAudio=FindFirstObjectByType<GameAudio>();
        SetVisible(false);
    }
    private void OnDisable()
    {
        SetVisible(false);
        if(edge!=null)edge.gameObject.SetActive(false);
    }

    internal Threat MeasureThreat(out float cells)
    {
        cells=float.PositiveInfinity;
        if(movement==null||pursuer==null||pursuer.IsStopped||pursuer.IsRetreating||pursuer.CooldownRemaining>0)
            return Threat.Distant;
        Vector3 delta=movement.ProgressPosition-pursuer.transform.position;
        Vector2 cell=movement.CellSize;
        cells=new Vector2(delta.x/Mathf.Max(.001f,cell.x),delta.y/Mathf.Max(.001f,cell.y)).magnitude;
        return cells<=criticalCells ? Threat.Critical : cells<=warningCells ? Threat.Approaching : Threat.Distant;
    }

    private void LateUpdate()
    {
        if(panel==null||player==null||movement==null||pursuer==null)return;
        bool running=player.IsPlaying&&!player.IsDead&&!player.IsHubLaunching;
        bool visible=running&&pursuer.isActiveAndEnabled&&pursuer.IsChasing&&!pursuer.TutorialHeld;
        SetVisible(visible);
        if(!running||Time.timeScale<=0)
        {
            if(edge!=null&&edge.gameObject.activeSelf)edge.gameObject.SetActive(false);
            return;
        }
        Rect safe=GameplayHudLayout.FooterArea(host);
        if(lastSize!=host.rect.size||lastSafe!=safe)Layout(safe);
        float distance=float.PositiveInfinity;
        Threat threat=visible ? MeasureThreat(out distance) : Threat.Distant;
        UpdateEdgeFeedback(safe,threat);
        if(!visible)return;
        Vector3 delta=movement.ProgressPosition-pursuer.transform.position;
        int meters=Mathf.CeilToInt(((Vector2)delta).magnitude*PlayerSystem.DepthMetersPerWorldUnit);
        bool alert=threat==Threat.Critical||pursuer.TunnelPursuit||pressure!=null&&(pressure.IsWarning||pressure.IsBoosting);
        if(meters!=displayedMeters||alert!=displayedWarning||lastEnglish!=DrillLanguage.IsEnglish)
        {
            displayedMeters=meters;displayedWarning=alert;
            label.SetText(DrillLanguage.IsEnglish ? (alert?"ROLLER! {0} m":"ROLLER {0} m") :
                (alert?"КАТОК! {0} м":"КАТОК {0} м"),meters);
        }
        float danger=1f-Mathf.Clamp01(distance/Mathf.Max(1f,warningCells));
        Color tint=alert?new Color32(255,100,77,255):threat==Threat.Approaching?new Color32(255,195,98,255):new Color32(111,225,171,255);
        label.color=tint;
        if(dangerFill!=null){dangerFill.rectTransform.anchorMax=new Vector2(Mathf.Max(.06f,danger),1f);dangerFill.color=tint;}
        if(icon!=null)
        {
            float pulse=alert ? .72f+.28f*Mathf.Sin(Time.time*9f) :
                threat==Threat.Approaching ? .89f+.11f*Mathf.Sin(Time.time*5f) : 1f;
            icon.color=new Color(1f,pulse,pulse,1f);
            icon.rectTransform.localScale=Vector3.one*(1f+.13f*(1f-pulse));
        }
        RefreshSalvo();
    }
    private void BuildEdgeFeedback()
    {
        edge=new GameObject("Mine edge",typeof(RectTransform),typeof(MineEdgeGraphic)).GetComponent<MineEdgeGraphic>();
        edge.transform.SetParent(host,false);
        edge.transform.SetAsFirstSibling();
        edge.raycastTarget=false;
        recordLabel=Instantiate(label,edge.transform,false);
        recordLabel.name="Record pennant";
        recordLabel.alignment=TextAlignmentOptions.Center;
        recordLabel.enableAutoSizing=true;
        recordLabel.fontSizeMin=12;recordLabel.fontSizeMax=20;
        recordLabel.textWrappingMode=TextWrappingModes.NoWrap;
        recordLabel.raycastTarget=false;
        recordLabel.color=WorkstationPalette.Cream;
        recordLabel.gameObject.SetActive(false);
        edge.gameObject.SetActive(false);
    }

    private void UpdateEdgeFeedback(Rect safe,Threat threat)
    {
        if(edge==null)return;
        bool critical=threat==Threat.Critical;
        if(critical&&Time.time>=nextVibration)
        {
            nextVibration=Time.time+1.25f;
            follow?.Shake(.052f,.13f);
        }
        // The depth counter also advances on lateral steps, so anchor the pennant to the
        // remaining metres rather than a fixed world Y coordinate.
        float best=player.Progression?.BestDepth??0f;
        float gap=best-player.MaximumDepth;
        if(best>0&&gap<0&&recordTime<0f)
        {
            recordTime=Time.time;
            gameAudio?.PlayDepthRecord();
        }
        bool passed=recordTime>=0;
        float age=passed?(Time.time-recordTime)/RecordCelebrateSeconds:0f;
        bool flag=best>0&&gap<=RecordLeadMeters&&age<1f;
        bool active=flag||threat!=Threat.Distant;
        if(edge.gameObject.activeSelf!=active)edge.gameObject.SetActive(active);
        if(!active)return;
        // Keep the entire plate above the right touch arrow, including in landscape.
        float height=safe.height*(passed ? .5f+.12f*age : .5f-.09f*gap/RecordLeadMeters);
        float scale=Mathf.Min(Mathf.Min(safe.width*.25f/132f,safe.height*.065f/36f),2.1f);
        float left=passed ? Mathf.Max(0,(age-.77f)/.23f) : Mathf.InverseLerp(35f,RecordLeadMeters,gap);
        float x=safe.width*.5f+(left*132f-132f)*scale;
        float y=Mathf.Round(height-safe.height*.5f);
        if(recordLabel.gameObject.activeSelf!=flag)recordLabel.gameObject.SetActive(flag);
        if(flag)
        {
            int meters=Mathf.FloorToInt(best+.001f);
            bool english=DrillLanguage.IsEnglish;
            if(displayedRecord!=meters||recordPassed!=passed||recordEnglish!=english)
            {
                displayedRecord=meters;recordPassed=passed;recordEnglish=english;
                if(passed)recordLabel.text=english?"RECORD!":"РЕКОРД!";
                else recordLabel.SetText(english?"{0} m":"{0} м",meters);
            }
            MenuViewport.Pin(recordLabel.rectTransform,Vector2.one*.5f,Vector2.one*.5f,
                new Vector2(x+83f*scale,y),new Vector2(90,30));
            recordLabel.rectTransform.localScale=Vector3.one*scale;
        }
        edge.Draw(threat,flag,passed,new Vector2(x,y),scale);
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
        if(edge!=null)MenuViewport.Pin(edge.rectTransform,Vector2.one*.5f,Vector2.one*.5f,safe.center,safe.size);
        Rect slot=GameplayHudLayout.PursuitFooterSlot(safe);
        float height=SalvoTop+SalvoHeight;
        float scale=Mathf.Min(slot.width/PanelWidth,slot.height/height);
        MenuViewport.Pin(panel,new Vector2(.5f,.5f),new Vector2(.5f,1),
            new Vector2(slot.center.x,slot.yMin+height*scale),new Vector2(PanelWidth,DistanceHeight));
        panel.localScale=Vector3.one*scale;
    }
}
