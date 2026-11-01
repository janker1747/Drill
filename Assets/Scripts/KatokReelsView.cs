using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class KatokReelsView : MonoBehaviour
{
    [Serializable] public sealed class Reel
    {public RectTransform window;public Image[] symbols;public Image lamp;}
    [Serializable] public sealed class Badge
    {public Button button;public Image icon;public TMP_Text rank;}
    [SerializeField] private KatokRunBonuses source;
    [SerializeField] private PlayerPursuitStatus statuses;
    [SerializeField] private RectTransform cabinet,tooltip;
    [SerializeField] private TMP_Text counter,tooltipTitle,tooltipDescription,statusText;
    [SerializeField] private Reel[] reels;
    [SerializeField] private Badge[] badges;
    readonly StringBuilder text=new(140);
    float tipSeconds;
    int previousDistance=-1,previousStatus=-1;
    Vector2 previousSize;
    Rect previousSafe;
    bool dirty=true,previousSpin,previousResult;
    Vector2 restingPosition;
    float layoutScale=1,offscreenX;
    KatokReelsImpactGraphic impact;
    RectTransform statusPanel;
    void Awake()
    {
        for(int i=0;i<badges.Length;i++){int index=i;badges[i].button.onClick.AddListener(()=>ShowBadge(index));}
        impact=cabinet.GetComponentInChildren<KatokReelsImpactGraphic>(true);
        if(impact==null)
        {
            var effect=new GameObject("Reel pixel impact",typeof(RectTransform),typeof(CanvasRenderer),typeof(KatokReelsImpactGraphic));
            var r=(RectTransform)effect.transform;r.SetParent(cabinet,false);
            r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
            impact=effect.GetComponent<KatokReelsImpactGraphic>();
        }
        impact.raycastTarget=false;
        var existing=transform.Find("Pursuit status panel");
        if(existing!=null)statusPanel=(RectTransform)existing;
        else
        {
            var panel=new GameObject("Pursuit status panel",typeof(RectTransform),typeof(CanvasRenderer),typeof(HubPanelGraphic));
            statusPanel=(RectTransform)panel.transform;statusPanel.SetParent(transform,false);
            var graphic=panel.GetComponent<HubPanelGraphic>();graphic.Style=HubPanelGraphic.PanelStyle.Badge;graphic.raycastTarget=false;
        }
        if(statusText!=null)
        {
            statusText.transform.SetParent(statusPanel,false);statusText.raycastTarget=false;
            MenuViewport.Pin(statusText.rectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),Vector2.zero,new Vector2(126,48));
        }
        statusPanel.gameObject.SetActive(false);
    }
    void OnEnable(){if(source!=null)source.Changed+=Dirty;if(statuses!=null)statuses.Changed+=Dirty;dirty=true;}
    void OnDisable(){if(source!=null)source.Changed-=Dirty;if(statuses!=null)statuses.Changed-=Dirty;}
    void Dirty()=>dirty=true;
    void ShowBadge(int n)
    {
        int rank=source.Run.Rank((KatokBonusKind)n);if(rank<=0)return;
        tooltipTitle.text=source.Catalog.Get((KatokBonusKind)n).title+" "+(rank==2?"II":"I");
        tooltipDescription.text=source.Catalog.Describe((KatokBonusKind)n,rank);tipSeconds=4;tooltip.gameObject.SetActive(true);
    }
    void LateUpdate()
    {
        if(source==null||source.Run==null||source.Catalog==null)return;
        bool playing=source.Player!=null&&source.Player.IsPlaying&&!source.Player.IsDead;
        Layout();RefreshStatuses(playing);
        bool visible=playing&&source.IsSpinning;
        if(cabinet.gameObject.activeSelf!=visible)cabinet.gameObject.SetActive(visible);
        if(!visible){tooltip.gameObject.SetActive(false);previousSpin=false;dirty=true;return;}
        bool spin=source.IsSpinning,result=source.ResultVisible;
        if(previousSpin!=spin||previousResult!=result){dirty=true;previousSpin=spin;previousResult=result;}
        if(tipSeconds>0&&!spin){tipSeconds=Mathf.Max(0,tipSeconds-Time.deltaTime);if(tipSeconds==0)tooltip.gameObject.SetActive(false);}
        float elapsed=source.ReelElapsed,total=source.Catalog.spinSeconds;
        AnimateCabinet();
        Vector3 bumps=Vector3.zero;
        for(int i=0;i<3;i++)
        {
            float stop=total*(.6f+i*.2f),p=spin?Mathf.Clamp01(elapsed/stop):1;
            var final=source.Run.Result[i];
            float travel=p<1?(56+(int)final)*(1-Mathf.Pow(1-p,3)):56+(int)final;
            int step=Mathf.FloorToInt(travel);float fraction=p<1?travel-step:0;
            float age=elapsed-stop,bump=age>=0&&age<.24f?Mathf.Sin(age*40)*Mathf.Exp(-age*19):0;
            bumps[i]=age>=0&&age<.24f?1-age/.24f:0;
            for(int j=0;j<3;j++)
            {
                int symbol=p>=1?((int)final+j-1+8)%8:(step+j-1+8)%8;
                var im=reels[i].symbols[j];var icon=source.Catalog.Get((KatokBonusKind)symbol).icon;
                if(im.sprite!=icon)im.sprite=icon;
                im.color=symbol==(int)KatokBonusKind.Damage?new Color(1f,.4f,.3f):Color.white;
                im.rectTransform.anchoredPosition=new Vector2(0,(j-1-fraction)*40+bump*3);
                im.rectTransform.localScale=new Vector3(1+Mathf.Abs(bump)*.08f,1-Mathf.Abs(bump)*.1f,1);
            }
            bool matched=result&&source.Run.ResultRank>0&&final==source.Run.ResultKind;
            Color light=matched?(source.Run.ResultRank==2?new Color32(255,70,55,255):new Color32(255,179,42,255)):new Color32(52,67,81,255);
            if(!result&&source.ReelElapsed>0&&p<1)light=Color.Lerp(light,new Color32(38,221,250,255),.4f+.3f*Mathf.Sin(elapsed*22-i*2));
            reels[i].lamp.color=Color.Lerp(light,Color.white,bumps[i]*.85f);
        }
        float resultAge=source.ReelElapsed-total;
        float resultPulse=resultAge>=0?Mathf.Clamp01(1-resultAge/.45f):0;
        float arrivalAge=source.SpinElapsed-source.Catalog.entranceSeconds*.72f;
        float arrival=arrivalAge>=0?Mathf.Clamp01(1-arrivalAge/.25f):0;
        Color resultColor=source.Run.ResultRank==2?new Color32(255,79,65,255):source.Run.ResultRank==1?new Color32(255,185,46,255):new Color32(49,235,255,255);
        impact.SetState(source.IsQuickSpin?0:arrival,source.IsQuickSpin?Vector3.zero:bumps,source.IsQuickSpin?0:resultPulse,resultColor,source.Run.ResultRank);
        int meters=spin?Mathf.RoundToInt(source.SpinMilestoneDepth):
            Mathf.CeilToInt(Mathf.Max(0,source.Catalog.MilestoneAt(source.Run.CompletedMilestones)-source.Player.MaximumDepth));
        if(meters!=previousDistance||dirty){counter.text=meters+" М";previousDistance=meters;}
        if(dirty)
        {
            for(int i=0;i<badges.Length;i++)
            {
                int rank=source.Run.Rank((KatokBonusKind)i);var badge=badges[i];
                badge.icon.sprite=source.Catalog.Get((KatokBonusKind)i).icon;
                badge.icon.color=rank==0?new Color(1,1,1,.22f):i==(int)KatokBonusKind.Damage?new Color(1f,.4f,.3f):Color.white;
                badge.rank.text=rank==0?"":rank==2?"II":"I";badge.button.interactable=rank>0&&!spin;
            }
            if(spin)
            {
                tipSeconds=0;tooltip.gameObject.SetActive(true);
                if(!result){tooltipTitle.text="ПРОВЕРКА КАТКА";tooltipDescription.text="Три разных символа — без усиления.";}
                else if(source.Run.ResultRank==0)
                {
                    tooltipTitle.text=source.Run.HasUpgradesAvailable?"ПРОНЕСЛО!":"КАТОК УСИЛЕН";
                    tooltipDescription.text=source.Run.HasUpgradesAvailable?
                        "Нет бонуса. Следующий шанс:\n"+Mathf.RoundToInt(source.Run.NextBonusChance(source.Catalog)*100)+"%.":
                        "Все бонусы уже усилены до II уровня.";
                }
                else
                {
                    var kind=source.Run.ResultKind;int rank=source.Run.ResultRank;
                    tooltipTitle.text=!source.Run.ResultChanged?"УЖЕ УСТАНОВЛЕНО":rank==2?"УСИЛЕННЫЙ БОНУС":"БОНУС КАТКА";
                    tooltipDescription.text=source.Catalog.Get(kind).title+
                        (kind>=KatokBonusKind.Ice?" · ЗАЛП ×"+source.Run.RocketCount(kind):"")+"\n"+
                        source.Catalog.Describe(kind,source.Run.Rank(kind)>0?source.Run.Rank(kind):rank);
                }
                if(source.IsQuickSpin&&result)
                {
                    tooltipTitle.text=source.Run.ResultRank==0?"ПРОНЕСЛО!":source.Catalog.Get(source.Run.ResultKind).title;
                    tooltipDescription.text=source.Run.ResultRank==0?"":source.Run.ResultKind>=KatokBonusKind.Ice?"ЗАЛП ×"+source.Run.RocketCount(source.Run.ResultKind):"УРОВЕНЬ "+source.Run.Rank(source.Run.ResultKind);
                }
            }
            else if(tipSeconds<=0)tooltip.gameObject.SetActive(false);
            dirty=false;
        }
        // No modal surface: the world and swipe controls remain live. Only the
        // final explanation is shown; it leaves with the cabinet.
        tooltip.gameObject.SetActive(result);
    }
    void RefreshStatuses(bool playing)
    {
        if(statuses==null||statusPanel==null||statusText==null)return;
        int ice=Mathf.CeilToInt(statuses.FrozenSeconds*10),slime=Mathf.CeilToInt(statuses.SlimeSeconds),heat=Mathf.CeilToInt(statuses.HeatSeconds),mark=Mathf.CeilToInt(statuses.MarkSeconds);
        int fire= statuses.FireStacks;
        bool visible=playing&&(ice>0||slime>0||heat>0||mark>0||fire>0);
        if(statusPanel.gameObject.activeSelf!=visible)statusPanel.gameObject.SetActive(visible);
        int key=ice+slime*32+heat*1024+mark*32768+fire*1048576;if(key==previousStatus)return;previousStatus=key;
        text.Clear();
        if(ice>0)text.Append("ЛЁД ").Append(ice/10).Append(',').Append(ice%10).Append(" с\n");
        if(slime>0)text.Append("СМОЛА ").Append(slime).Append(" с\n");
        if(heat>0)text.Append("ПЕРЕГРЕВ ").Append(heat).Append(" с\n");
        if(fire>0)text.Append("ОГОНЬ ").Append(fire).Append("/5\n");
        if(mark>0)text.Append("МЕТКА ").Append(mark).Append(" с");
        statusText.SetText(text);
        int rows=(ice>0?1:0)+(slime>0?1:0)+(heat>0?1:0)+(mark>0?1:0)+(fire>0?1:0);
        float height=Mathf.Max(20,rows*10+8);statusPanel.sizeDelta=new Vector2(130,height);
        statusText.rectTransform.sizeDelta=new Vector2(126,height-4);
    }
    public void Layout()
    {
        var host=(RectTransform)transform;var safe=MenuViewport.SafeRect(host);
        if(previousSize==host.rect.size&&previousSafe==safe)return;
        previousSize=host.rect.size;previousSafe=safe;
        float scale=Mathf.Min(safe.width*.23f/76,safe.height*.48f/292);
        scale=Mathf.Max(.1f,scale);
        MenuViewport.Pin(cabinet,new Vector2(.5f,.5f),new Vector2(0,.5f),new Vector2(safe.xMin+4*scale,safe.center.y+8*scale),new Vector2(76,248));
        restingPosition=cabinet.anchoredPosition;layoutScale=scale;
        cabinet.localScale=Vector3.one*scale;
        if(statusPanel!=null)
        {
            float height=statusPanel.sizeDelta.y>0?statusPanel.sizeDelta.y:20;
            GameplayHudLayout.GetSlots(safe,out _,out _,out Rect slot);
            float statusScale=Mathf.Min(1.4f,Mathf.Min(slot.width/130f,slot.height/Mathf.Max(58f,height)));
            MenuViewport.Pin(statusPanel,new Vector2(.5f,.5f),new Vector2(.5f,1),
                new Vector2(slot.center.x,slot.yMax),new Vector2(130,height));
            statusPanel.localScale=Vector3.one*statusScale;
        }
        // Keep the active player's central view clear. The result sits above
        // the cabinet, within its reserved upper-left region on every aspect.
        float width=Mathf.Min(184,Mathf.Max(100,(safe.width/scale)-88));
        MenuViewport.Pin(tooltip,new Vector2(0,.5f),new Vector2(0,.5f),new Vector2(0,172),new Vector2(width,88));
        offscreenX=host.rect.xMin-(80+width+24)*scale;
    }
    void AnimateCabinet()
    {
        float age=source.SpinElapsed,enter=source.Catalog.entranceSeconds;
        if(source.IsQuickSpin)
        {
            float appear=Mathf.Clamp01(age/Mathf.Max(.1f,enter));
            float leave=source.Run.Pending>(source.ResultVisible?0:1)?0:Mathf.Clamp01((age-(source.PresentationSeconds-source.Catalog.exitSeconds))/Mathf.Max(.1f,source.Catalog.exitSeconds));
            cabinet.anchoredPosition=new Vector2(Mathf.Lerp(Mathf.Lerp(offscreenX,restingPosition.x,appear),offscreenX,leave),restingPosition.y);
            cabinet.localRotation=Quaternion.identity;cabinet.localScale=Vector3.one*(layoutScale*.8f);return;
        }
        float t=Mathf.Clamp01(age/Mathf.Max(.1f,enter));
        float u=t-1,slide=1+2.25f*u*u*u+1.25f*u*u;
        float exit=Mathf.Clamp01((age-(source.PresentationSeconds-source.Catalog.exitSeconds))/Mathf.Max(.1f,source.Catalog.exitSeconds));
        float recoil=0;
        for(int i=0;i<3;i++)
        {
            float d=source.ReelElapsed-source.Catalog.spinSeconds*(.6f+i*.2f);
            if(d>=0&&d<.22f)recoil+=Mathf.Sin(d*48)*Mathf.Exp(-d*23)*(i==2?1.8f:1);
        }
        float finalAge=source.ReelElapsed-source.Catalog.spinSeconds;
        float kick=finalAge>=0&&finalAge<.4f?Mathf.Sin(finalAge*25)*Mathf.Exp(-finalAge*14)*(source.Run.ResultRank==2?1.7f:source.Run.ResultRank==1?1:.45f):0;
        float x=Mathf.LerpUnclamped(offscreenX,restingPosition.x,slide);
        x=Mathf.Lerp(x,offscreenX,exit*exit*exit);
        cabinet.anchoredPosition=new Vector2(x+recoil*layoutScale,restingPosition.y+Mathf.Round(recoil)*layoutScale);
        cabinet.localRotation=Quaternion.Euler(0,0,-4*(1-t)*(1-t)+recoil*.65f-kick*1.4f);
        float squash=Mathf.Sin(t*Mathf.PI)*.065f;
        cabinet.localScale=new Vector3(1+squash+kick*.035f,1-squash*.6f-kick*.025f,1)*layoutScale;
    }
}
