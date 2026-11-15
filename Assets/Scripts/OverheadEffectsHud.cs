using TMPro;
using UnityEngine;

/// <summary>Reusable, non-interactive effect badges positioned above the drill.</summary>
[DisallowMultipleComponent]
public sealed class OverheadEffectsHud : MonoBehaviour
{
    [SerializeField] private PlayerSystem player;
    [SerializeField] private RectTransform host;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField, Min(0)] private float worldOffset = 1.9f;
    private PlayerRockEffects rocks;
    private PlayerPursuitStatus hostile;
    private EnergyBatteryPowerup battery;
    private RunItemController items;
    private RectTransform root;
    private Canvas parentCanvas;
    private Material textMaterial;
    private const int Count=14;
    private const float Width=220, Height=39, Gap=4, ColumnGap=24;
    private sealed class Badge
    {
        public RectTransform Rect;
        public CanvasGroup Group;
        public TextMeshProUGUI Text;
        public float Previous,Peak,Alpha;
        public int LastNumber=int.MinValue, LastExtra=int.MinValue;
        public bool LastEnglish;
    }
    private readonly Badge[] badges=new Badge[Count];
    private static readonly Color Positive=new(.21f,.86f,1f,1), Negative=new(1f,.38f,.22f,1), Gold=new(1f,.7f,.18f,1);
    private void Awake()
    {
        if(player==null)player=GetComponent<PlayerSystem>();
        if(player!=null){rocks=player.GetComponent<PlayerRockEffects>();hostile=player.GetComponent<PlayerPursuitStatus>();battery=player.GetComponent<EnergyBatteryPowerup>();items=player.GetComponent<RunItemController>();}
        if(worldCamera==null)worldCamera=Camera.main;
        if(host==null){enabled=false;return;}
        parentCanvas=host.GetComponentInParent<Canvas>();
        if(font!=null&&font.material!=null)
        {
            textMaterial=new Material(font.material);
            if(textMaterial.HasProperty("_OutlineWidth"))textMaterial.SetFloat("_OutlineWidth",.24f);
            if(textMaterial.HasProperty("_OutlineColor"))textMaterial.SetColor("_OutlineColor",Color.black);
        }
        var obj=new GameObject("Player overhead effect indicators",typeof(RectTransform));
        root=(RectTransform)obj.transform;root.SetParent(host,false);root.anchorMin=root.anchorMax=host.pivot;root.pivot=new Vector2(.5f,0);
        root.sizeDelta=Vector2.zero;
        for(int i=0;i<Count;i++)badges[i]=CreateBadge(i);
    }
    private Badge CreateBadge(int index)
    {
        var obj=new GameObject("Effect "+index,typeof(RectTransform),typeof(CanvasGroup));
        var rect=(RectTransform)obj.transform;rect.SetParent(root,false);rect.anchorMin=rect.anchorMax=new Vector2(.5f,0);rect.pivot=new Vector2(.5f,0);rect.sizeDelta=new Vector2(Width,Height);
        var group=obj.GetComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=false;group.interactable=false;
        var labelObject=new GameObject("Name",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
        var label=labelObject.GetComponent<TextMeshProUGUI>();if(font!=null)label.font=font;label.raycastTarget=false;
        if(textMaterial!=null)label.fontSharedMaterial=textMaterial;
        label.fontSize=26;label.enableAutoSizing=true;label.fontSizeMin=18;label.fontSizeMax=26;label.alignment=TextAlignmentOptions.Center;label.textWrappingMode=TextWrappingModes.NoWrap;label.overflowMode=TextOverflowModes.Ellipsis;
        var lr=label.rectTransform;lr.SetParent(rect,false);lr.anchorMin=Vector2.zero;lr.anchorMax=Vector2.one;lr.offsetMin=new Vector2(2,2);lr.offsetMax=new Vector2(-2,-2);
        obj.SetActive(false);return new Badge{Rect=rect,Group=group,Text=label};
    }
    private void LateUpdate()
    {
        if(root==null||player==null||worldCamera==null)return;
        bool playing=player.IsPlaying&&!player.IsDead;
        var view=worldCamera.WorldToViewportPoint(player.transform.position);
        bool visible=playing&&view.z>0&&view.x>=0&&view.x<=1&&view.y>=0&&view.y<=1;
        var canvasCamera=parentCanvas!=null&&parentCanvas.renderMode!=RenderMode.ScreenSpaceOverlay?parentCanvas.worldCamera:null;
        var screen=worldCamera.WorldToScreenPoint(player.transform.position+Vector3.up*worldOffset);
        if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(host,screen,canvasCamera,out Vector2 local))visible=false;
        bool english=DrillLanguage.IsEnglish;int shown=0;
        for(int i=0;i<Count;i++)
        {
            Sample(i,out float current,out float fixedPeak,out int number,out int extra,out Color color);
            var badge=badges[i];bool exists=playing&&current>0;bool on=visible&&exists;
            if(exists)
            {
                if(badge.Previous<=0||current>badge.Previous+.001f)badge.Peak=fixedPeak>0?fixedPeak:current;
                if(fixedPeak>0)badge.Peak=fixedPeak;
                badge.Previous=current;
            }
            else {badge.Previous=0;badge.Peak=0;}
            badge.Alpha=Mathf.MoveTowards(badge.Alpha,on?1f:0f,Time.unscaledDeltaTime/.12f);
            bool render=badge.Alpha>0;
            if(badge.Rect.gameObject.activeSelf!=render)badge.Rect.gameObject.SetActive(render);
            if(!render)continue;
            badge.Group.alpha=badge.Alpha;badge.Text.color=color;
            float fraction=on&&badge.Peak>0?Mathf.Clamp01(current/badge.Peak):0;
            badge.Rect.localScale=Vector3.one*fraction;
            if(badge.LastNumber!=number||badge.LastExtra!=extra||badge.LastEnglish!=english)
            {badge.LastNumber=number;badge.LastExtra=extra;badge.LastEnglish=english;SetLabel(badge.Text,i,number,extra,english);}
            badge.Rect.anchoredPosition=new Vector2(0,shown*(Height+Gap));shown++;
        }
        if(shown==0)return;
        int columns=shown>5?2:1,rows=(shown+columns-1)/columns;
        int position=0;
        for(int i=0;i<Count;i++)if(badges[i].Rect.gameObject.activeSelf)
        {
            int column=position/rows,row=position%rows;
            badges[i].Rect.anchoredPosition=new Vector2((column-(columns-1)*.5f)*(Width+ColumnGap),row*(Height+Gap));position++;
        }
        Rect safe=MenuViewport.SafeRect(host);float totalWidth=columns*Width+(columns-1)*ColumnGap,totalHeight=rows*Height+(rows-1)*Gap;
        local.x=Mathf.Clamp(local.x,safe.xMin+totalWidth*.5f,safe.xMax-totalWidth*.5f);
        local.y=Mathf.Clamp(local.y,safe.yMin,safe.yMax-totalHeight);
        root.anchoredPosition=local;
    }
    private void Sample(int index,out float value,out float peak,out int number,out int extra,out Color color)
    {
        value=peak=0;number=extra=0;color=Positive;
        switch(index)
        {
            case 0:if(battery!=null){value=battery.Remaining;peak=battery.Duration;}break;
            case 1:if(rocks!=null){value=rocks.MoneyComboSeconds;peak=PlayerRockEffects.ComboLifetime;extra=rocks.MoneyComboCount;color=Gold;}break;
            case 2:if(rocks!=null){value=rocks.ShieldSeconds;peak=PlayerRockEffects.ShieldLifetime;extra=rocks.ShieldCharges;}break;
            case 3:if(rocks!=null)value=rocks.SpeedSeconds;if(items!=null)value=Mathf.Max(value,items.SpeedRemaining);break;
            case 4:if(hostile!=null)value=hostile.FrozenSeconds;color=Negative;break;
            case 5:if(hostile!=null)value=hostile.SlimeSeconds;color=Negative;break;
            case 6:if(hostile!=null)value=hostile.HeatSeconds;color=Negative;break;
            case 7:if(hostile!=null)value=hostile.MarkSeconds;color=Negative;break;
            case 8:if(rocks!=null)value=rocks.LuckCharges;color=Gold;break;
            case 9:if(rocks!=null)value=rocks.GoldCharges;color=Gold;break;
            case 10:if(rocks!=null)value=rocks.FreeSteps;color=Gold;break;
            case 11:if(rocks!=null&&rocks.HasMeteor){value=1;peak=1;}break;
            case 12:if(hostile!=null&&hostile.FireStacks>0){extra=hostile.FireStacks;value=5-extra;peak=5;}color=Negative;break;
            case 13:if(items!=null)value=items.Invulnerability;break;
        }
        number=Mathf.CeilToInt(value);
    }
    private static void SetLabel(TextMeshProUGUI text,int index,int number,int extra,bool en)
    {
        switch(index)
        {
            case 0:text.SetText(en?"ENERGY {0}s":"ЭНЕРГИЯ {0}с",number);break;
            case 1:text.SetText(en?"CHARGE x{0} +{1} {2}s":"ЗАРЯД x{0} +{1} {2}с",extra,(float)((long)extra*((long)extra+1)/2),number);break;
            case 2:text.SetText(en?"SHIELD x{0} {1}s":"ЩИТ x{0} {1}с",extra,number);break;
            case 3:text.SetText(en?"SPEED {0}s":"СКОРОСТЬ {0}с",number);break;
            case 4:text.SetText(en?"ICE {0}s":"ЛЁД {0}с",number);break;
            case 5:text.SetText(en?"SLIME {0}s":"СМОЛА {0}с",number);break;
            case 6:text.SetText(en?"HEAT {0}s":"ПЕРЕГРЕВ {0}с",number);break;
            case 7:text.SetText(en?"MARK {0}s":"МЕТКА {0}с",number);break;
            case 8:text.SetText(en?"XP +1 x{0}":"ОПЫТ +1 x{0}",number);break;
            case 9:text.SetText(en?"COINS +1 x{0}":"МОНЕТЫ +1 x{0}",number);break;
            case 10:text.SetText(en?"FREE STEPS x{0}":"БЕСПЛ. ХОДЫ x{0}",number);break;
            case 11:text.SetText(en?"POWER HIT":"УДАР 10");break;
            case 12:text.SetText(en?"FIRE {0}/5":"ОГОНЬ {0}/5",extra);break;
            case 13:text.SetText(en?"PROTECTION {0}s":"ЗАЩИТА {0}с",number);break;
        }
    }
    private void OnEnable(){if(root!=null)root.gameObject.SetActive(true);}
    private void OnDisable(){if(root!=null)root.gameObject.SetActive(false);}
    private void OnDestroy(){if(root!=null)Destroy(root.gameObject);if(textMaterial!=null)Destroy(textMaterial);}
}
