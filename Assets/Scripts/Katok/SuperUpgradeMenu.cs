using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Controls the super upgrade cards and the reactive launch overlay.</summary>
public sealed class SuperUpgradeMenu : MonoBehaviour
{
    [SerializeField] private Button openButton,closeButton,launchTap,launchButton;
    [SerializeField] private GameObject panel,launchPanel,flash;
    [SerializeField] private TMP_Text[] detail=new TMP_Text[3],buttonText=new TMP_Text[3],statusText=new TMP_Text[3];
    [SerializeField] private Button[] buttons=new Button[3];
    [SerializeField] private RectTransform pointer;
    [SerializeField] private TMP_Text flashText,launchDistance,launchHint;
    [SerializeField] private RectTransform[] celebrationRays;
    [SerializeField] private Image celebrationGlow;
    [SerializeField] private RectTransform launchGauge;
    [SerializeField] private CanvasGroup launchGaugeGroup;
    private MetaProgressionMenu menu;
    private RockEconomy economy;
    private Action<int> launchDone;
    private float launchClock,flashClock;
    private bool initialized;
    private PlayerSystem launchPlayer;
    private RunPauseController pauseController;
    private static readonly string[] Titles={"РЕАКТИВНЫЙ СТАРТ","РИКОШЕТ БУРА","ЛЕДЯНОЙ СЛЕД","НЕПРЕРЫВНЫЙ ХОД"};
    private static readonly string[] Descriptions={"Поймай момент и начни забег на глубине 500–2000 м.","Остаток урона пробивает камни по прямой. До трёх камней за удар.","Каждый десятый шаг оставляет мину, замораживающую Каток на 3 с.",
        "Зажми стрелку или WASD. На телефоне удерживай стрелку или палец после свайпа."};
    private TMP_Text driveTitle;
    public bool IsOpen=>panel!=null&&panel.activeSelf;
    public void Initialize(MetaProgressionMenu owner,PlayerSystem player,RockEconomy bank)
    {
        menu=owner;economy=bank;launchPlayer=player;pauseController=player!=null?player.GetComponent<RunPauseController>():null;if(initialized)return;initialized=true;
        if(openButton!=null)openButton.onClick.AddListener(Open);
        if(closeButton!=null)closeButton.onClick.AddListener(Close);
        if(launchTap!=null)launchTap.onClick.AddListener(FinishLaunch);
        if(launchButton!=null)launchButton.onClick.AddListener(FinishLaunch);
        AddDriveCard();
        if(panel!=null)
        {
            if(panel.TryGetComponent<Image>(out var shade))shade.color=WorkstationPalette.Scrim;
            if(closeButton!=null)WorkstationPalette.ApplyMonitor(closeButton.transform.parent);
        }
        for(int i=0;i<buttons.Length;i++){int index=i;if(buttons[i]!=null)buttons[i].onClick.AddListener(()=>Click(index));}
        if(panel!=null)panel.SetActive(false);if(launchPanel!=null)launchPanel.SetActive(false);if(flash!=null)flash.SetActive(false);
    }
    private void AddDriveCard()
    {
        int id=RockProgression.ContinuousDriveId;
        if(buttons.Length!=id||buttons[id-1]==null)return;
        var template=(RectTransform)buttons[id-1].transform.parent;
        var card=Instantiate(template,template.parent);
        card.name="Continuous drive upgrade";
        Array.Resize(ref buttons,id+1);
        Array.Resize(ref buttonText,id+1);
        Array.Resize(ref detail,id+1);
        Array.Resize(ref statusText,id+1);
        buttons[id]=card.Find("Action").GetComponent<Button>();
        buttonText[id]=buttons[id].GetComponentInChildren<TMP_Text>(true);
        detail[id]=card.Find("Description").GetComponent<TMP_Text>();
        statusText[id]=card.Find("Status").GetComponent<TMP_Text>();
        driveTitle=card.Find("Name").GetComponent<TMP_Text>();
        var icon=card.Find("Module icon").GetComponent<Image>();
        icon.enabled=false;
        var chevron=new GameObject("Hold direction icon",typeof(RectTransform),typeof(MobileArrowGraphic));
        var chevronRect=(RectTransform)chevron.transform;
        chevronRect.SetParent(icon.transform,false);
        chevronRect.anchorMin=Vector2.zero;chevronRect.anchorMax=Vector2.one;
        chevronRect.offsetMin=chevronRect.offsetMax=Vector2.zero;
        var graphic=chevron.GetComponent<MobileArrowGraphic>();graphic.Pressed=true;graphic.raycastTarget=false;
        int[] displayOrder={0,id,1,2};
        for(int row=0;row<displayOrder.Length;row++)
        {
            var rect=(RectTransform)buttons[displayOrder[row]].transform.parent;
            float top=.85f-row*.198f;
            rect.anchorMin=new Vector2(rect.anchorMin.x,top-.181f);
            rect.anchorMax=new Vector2(rect.anchorMax.x,top);
        }
    }
    private static string UpgradeTitle(int id)=>id==RockProgression.ContinuousDriveId
        ? DrillLanguage.Choose(Titles[id],"CONTINUOUS DRIVE"):Titles[id];
    private void Open()
    {
        if(menu==null||!menu.IsOpen||menu.IsTransitioning||panel==null)return;
        panel.transform.SetAsLastSibling();panel.SetActive(true);Refresh();
        if(closeButton!=null)EventSystem.current?.SetSelectedGameObject(closeButton.gameObject);
    }
    public void Close()
    {
        if(!IsOpen)return;
        panel.SetActive(false);
        if(menu.IsOpen&&!menu.IsTransitioning&&openButton!=null)
            EventSystem.current?.SetSelectedGameObject(openButton.gameObject);
    }
    private void Click(int id)
    {
        var profile=economy?.Progression;if(profile==null)return;
        if(profile.SuperOwned(id))profile.EnableSuper(id,!profile.SuperEnabled(id));
        else if(profile.BuySuper(id))
        {flashClock=2f;if(flash!=null){flash.SetActive(true);flash.transform.SetAsLastSibling();}if(flashText!=null)flashText.text=UpgradeTitle(id)+"\nУСТАНОВЛЕНО";}
        Refresh();
    }
    private void Refresh()
    {
        var profile=economy?.Progression;if(profile==null)return;
        if(driveTitle!=null)driveTitle.text=UpgradeTitle(RockProgression.ContinuousDriveId);
        for(int i=0;i<buttons.Length;i++)
        {
            bool unlocked=profile.SuperUnlocked(i),owned=profile.SuperOwned(i),enabled=profile.SuperEnabled(i);
            int price=RockProgression.SuperPrice(i);
            long missing=price-profile.Balance;
            if(detail[i]!=null)detail[i].text=i==RockProgression.ContinuousDriveId
                ? DrillLanguage.Choose(Descriptions[i],"Hold an arrow or WASD. On phones, hold an on-screen arrow or keep your finger down after swiping.")
                : Descriptions[i];
            if(statusText[i]!=null)
            {
                statusText[i].color=(!unlocked||!owned&&missing>0)?WorkstationPalette.Amber:WorkstationPalette.Olive;
                statusText[i].text=!unlocked?"ОТКРОЕТСЯ НА "+RockProgression.SuperDepth(i)+" М":
                    owned?(enabled?"УСТАНОВЛЕНО И ВКЛЮЧЕНО":"УСТАНОВЛЕНО - ВЫКЛЮЧЕНО"):
                    missing>0?DrillLanguage.Choose("НЕ ХВАТАЕТ МОНЕТ: ","COINS NEEDED: ")+missing:"ДОСТУПНО К ПОКУПКЕ";
            }
            if(buttonText[i]!=null)buttonText[i].text=!unlocked?"ЗАБЛОКИРОВАНО":!owned?"УСТАНОВИТЬ  "+price:enabled?"ВЫКЛЮЧИТЬ":"ВКЛЮЧИТЬ";
            if(buttons[i]!=null)
            {
                bool available=unlocked&&(owned||missing<=0);
                buttons[i].interactable=available;
                if(buttons[i].targetGraphic is CrusherPixelPanel buttonFace)
                    buttonFace.Style=available?CrusherPixelPanel.PanelStyle.Button:CrusherPixelPanel.PanelStyle.Inset;
                if(buttonText[i]!=null)buttonText[i].color=available?WorkstationPalette.Ink:WorkstationPalette.Cream;
            }
        }
    }
    public bool BeginLaunch(Action<int> complete)
    {
        if(launchPanel==null||economy?.Progression?.SuperEnabled(0)!=true)return false;
        if(panel!=null)panel.SetActive(false);launchDone=complete;launchClock=0;launchPanel.SetActive(true);launchPanel.transform.SetAsLastSibling();
        if(launchGaugeGroup!=null)launchGaugeGroup.alpha=0;
        pauseController?.SetReactiveSlowdown(true,1);return true;
    }
    private float LaunchPower()=>Mathf.PingPong(Mathf.Max(0,launchClock-.45f)*.62f,1f);
    private int PreviewDistance()
    {float power=LaunchPower();return power>=.84f?2000:Mathf.RoundToInt(Mathf.Lerp(500,1900,power/.84f));}
    private void FinishLaunch()
    {if(launchDone==null||launchClock<.45f||Time.timeScale<=0)return;int meters=PreviewDistance();var callback=launchDone;launchDone=null;launchPanel.SetActive(false);pauseController?.SetReactiveSlowdown(false);callback(meters);}
    public void CancelLaunch()
    {launchDone=null;if(launchPanel!=null)launchPanel.SetActive(false);pauseController?.SetReactiveSlowdown(false);}
    private void OnDisable()=>CancelLaunch();
    private void Update()
    {
        if(panel!=null&&panel.activeSelf&&(!menu.IsOpen||menu.IsTransitioning))panel.SetActive(false);
        if(launchDone!=null)
        {
            if(Time.timeScale<=0)return;
            launchClock+=Time.unscaledDeltaTime;float x=LaunchPower();
            float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01(launchClock/.45f));
            pauseController?.SetReactiveSlowdown(true,Mathf.Lerp(1,.25f,fade));
            if(launchGaugeGroup!=null)launchGaugeGroup.alpha=fade;
            if(launchHint!=null)launchHint.rectTransform.localScale=Vector3.one*(1f+.10f*Mathf.Sin(launchClock*6f));
            if(launchGauge!=null&&launchPlayer!=null&&Camera.main!=null)
            {
                var parent=launchGauge.parent as RectTransform;var canvas=launchGauge.GetComponentInParent<Canvas>();
                Vector2 screen=RectTransformUtility.WorldToScreenPoint(Camera.main,launchPlayer.transform.position);
                if(parent!=null&&RectTransformUtility.ScreenPointToLocalPointInRectangle(parent,screen,canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null,out Vector2 local))
                {
                    float side=local.x+165>parent.rect.xMax?-105:105;
                    launchGauge.anchoredPosition=new Vector2(Mathf.Clamp(local.x+side,parent.rect.xMin+135,parent.rect.xMax-135),Mathf.Clamp(local.y,parent.rect.yMin+115,parent.rect.yMax-90));
                }
            }
            if(pointer!=null)pointer.anchorMin=pointer.anchorMax=new Vector2(.5f,Mathf.Lerp(.12f,.88f,x));
            if(launchDistance!=null)launchDistance.text=PreviewDistance()+" М";
            if(launchClock>=10)FinishLaunch();
        }
        if(flashClock>0)
        {
            flashClock=Mathf.Max(0,flashClock-Time.unscaledDeltaTime);float elapsed=2-flashClock;
            if(flashText!=null)flashText.transform.localScale=Vector3.one*(1+.10f*Mathf.Sin(elapsed*12)*flashClock/2);
            if(celebrationGlow!=null)celebrationGlow.color=new Color(1,.7f,.15f,.12f+.12f*Mathf.Sin(elapsed*9));
            if(celebrationRays!=null)for(int i=0;i<celebrationRays.Length;i++)
            {var ray=celebrationRays[i];if(ray==null)continue;float angle=i*Mathf.PI*2/celebrationRays.Length+elapsed*.4f;ray.anchoredPosition=new Vector2(Mathf.Cos(angle)*150,Mathf.Sin(angle)*150);ray.localScale=new Vector3(1,1+Mathf.Sin(elapsed*5+i)*.3f,1);}
            if(flashClock==0&&flash!=null)flash.SetActive(false);
        }
    }
}
