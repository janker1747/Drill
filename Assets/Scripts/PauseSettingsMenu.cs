using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Canvas-authored pause and audio settings; shares time ownership with the run.</summary>
public sealed class PauseSettingsMenu : MonoBehaviour
{
    [SerializeField] private GameObject overlay, pausePage, settingsPage;
    [SerializeField] private RectTransform design, openRect;
    [SerializeField] private Button openButton, resumeButton, settingsButton, backButton;
    [SerializeField] private Slider musicSlider, effectsSlider;
    [SerializeField] private Button musicMinus,musicPlus,effectsMinus,effectsPlus;
    [SerializeField] private Image musicMeter,effectsMeter;
    [SerializeField] private GameObject touchControlsRow;
    [SerializeField] private Toggle touchControlsToggle;
    [SerializeField] private MobileArrowControls mobileControls;
    [SerializeField] private TMP_Text musicValue, effectsValue;
    private PlayerSystem player;
    private PlayerMovement movement;
    private RunPauseController pause;
    private GameAudio audio;
    private RectTransform host;
    private RockShopView shop;
    private DeferredWorkstationArt deferredArt;
    private MetaProgressionMenu workshop;
    private HubRockSelector selector;
    private HubView hubView;
    private RunItemDraft itemDraft;
    private bool open;
    private bool ownsPause;
    private Vector2 lastSize;
    private Rect lastSafe;
    private Button languageButton;
    private TMP_Text languageLabel;

    private void Awake()
    {
        player=FindFirstObjectByType<PlayerSystem>(); audio=FindFirstObjectByType<GameAudio>();
        shop=FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);workshop=FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);selector=FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);deferredArt=FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        hubView=FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if(player!=null){pause=player.GetComponent<RunPauseController>();movement=player.GetComponent<PlayerMovement>();itemDraft=player.GetComponent<RunItemDraft>();}
        host=transform as RectTransform;
        openButton.onClick.AddListener(Open);resumeButton.onClick.AddListener(Close);
        settingsButton.onClick.AddListener(ShowSettings);backButton.onClick.AddListener(Back);
        musicSlider.onValueChanged.AddListener(MusicChanged);effectsSlider.onValueChanged.AddListener(EffectsChanged);
        if(musicMinus!=null)musicMinus.onClick.AddListener(()=>Adjust(musicSlider,-1));
        if(musicPlus!=null)musicPlus.onClick.AddListener(()=>Adjust(musicSlider,1));
        if(effectsMinus!=null)effectsMinus.onClick.AddListener(()=>Adjust(effectsSlider,-1));
        if(effectsPlus!=null)effectsPlus.onClick.AddListener(()=>Adjust(effectsSlider,1));
        if(touchControlsToggle!=null)touchControlsToggle.onValueChanged.AddListener(TouchControlsChanged);
        CreateLanguageButton();
        DrillLanguage.Changed+=LanguageChanged;
        overlay.SetActive(false);
    }
    private void Start(){RefreshValues();Layout();}
    private void Update()
    {
        if(host.rect.size!=lastSize||Screen.safeArea!=lastSafe)Layout();
        bool available=player!=null&&!player.IsDead&&(player.IsPlaying||player.CanUpgrade);
        bool otherMenu=IsOtherMenuOpen();
        RefreshOpenButton(available,otherMenu);
        if(open&&!available){Close();return;}
        if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
        {if(open)Back();else if(available&&player.IsPlaying&&!otherMenu)Open();}
    }
    // Another window can open later in the frame than this component's Update.
    private void LateUpdate()
    {
        bool available=player!=null&&!player.IsDead&&(player.IsPlaying||player.CanUpgrade);
        RefreshOpenButton(available,IsOtherMenuOpen());
    }
    private bool IsOtherMenuOpen()=>
        (deferredArt!=null&&deferredArt.IsShowing)||
        (shop!=null&&shop.IsOpen)||(workshop!=null&&workshop.BlocksMovement)||
        (selector!=null&&selector.IsOpen)||(hubView!=null&&hubView.PilotSelectionOpen)||
        (itemDraft!=null&&itemDraft.IsOpen);
    private void RefreshOpenButton(bool available,bool otherMenu)
    {
        bool visible=available&&!open&&!otherMenu&&(pause==null||pause.Reasons==RunPauseReason.None);
        if(openButton!=null&&openButton.gameObject.activeSelf!=visible)openButton.gameObject.SetActive(visible);
    }
    public void Open()
    {
        if(open||IsOtherMenuOpen()||player==null||player.IsDead||(!player.IsPlaying&&!player.CanUpgrade))return;
        if(player.IsPlaying&&(pause==null||pause.Reasons!=RunPauseReason.None))return;
        open=true;ownsPause=player.IsPlaying;
        if(ownsPause)pause.Set(RunPauseReason.Menu,true);
        movement?.DiscardInput();
        RefreshValues();overlay.SetActive(true);pausePage.SetActive(ownsPause);settingsPage.SetActive(!ownsPause);Layout();
    }
    public void ShowSettings(){if(!open)return;pausePage.SetActive(false);settingsPage.SetActive(true);}
    public void Back(){if(open&&ownsPause&&settingsPage.activeSelf){settingsPage.SetActive(false);pausePage.SetActive(true);}else Close();}
    public void Close()
    {
        if(!open)return;
        open=false;overlay.SetActive(false);movement?.DiscardInput();
        if(ownsPause&&pause!=null)pause.Set(RunPauseReason.Menu,false);
        ownsPause=false;PlayerPrefs.Save();
    }
    private void OnDisable(){if(open)Close();}
    private void OnDestroy(){DrillLanguage.Changed-=LanguageChanged;}
    private void CreateLanguageButton()
    {
        if(backButton==null||settingsPage==null)return;
        var go=Instantiate(backButton.gameObject,settingsPage.transform);
        go.name="Language button";
        var rect=(RectTransform)go.transform;rect.anchoredPosition=new Vector2(0,-104);rect.sizeDelta=new Vector2(340,34);
        ArrangeSettingsRows();
        languageButton=go.GetComponent<Button>();languageButton.onClick=new Button.ButtonClickedEvent();
        languageLabel=go.GetComponentInChildren<TMP_Text>(true);
        if(languageLabel!=null){languageLabel.fontSize=20;languageLabel.enableAutoSizing=true;languageLabel.fontSizeMin=12;languageLabel.fontSizeMax=20;}
        languageButton.onClick.AddListener(()=>DrillLanguage.SetEnglish(!DrillLanguage.IsEnglish));
        LanguageChanged();
    }
    private void ArrangeSettingsRows()
    {
        // All rows use the monitor's 480x430 design coordinates, so the whole
        // composition continues to scale together in the Device Simulator.
        var page=settingsPage.transform;
        PlaceRow(page,"Title",0,165,360,42);
        PlaceRow(page,"Music label",-96,115,180,30);
        PlaceRow(page,"Music value",145,115,80,30);
        PlaceRow(page,"Music step controls",0,78,340,42);
        PlaceRow(page,"Music slider",0,78,340,30);
        PlaceRow(page,"Effects label",-96,37,180,30);
        PlaceRow(page,"Effects value",145,37,80,30);
        PlaceRow(page,"Effects step controls",0,-7,340,42);
        PlaceRow(page,"Effects slider",0,-7,340,30);
        PlaceRow(page,"Touch controls toggle",0,-57,340,38);
        PlaceRow(page,"Back",0,-157,340,42);
    }
    private static void PlaceRow(Transform parent,string name,float x,float y,float width,float height)
    {
        var row=parent.Find(name) as RectTransform;
        if(row==null)return;
        row.anchoredPosition=new Vector2(x,y);
        row.sizeDelta=new Vector2(width,height);
    }
    private void LanguageChanged(){if(languageLabel!=null)languageLabel.text=DrillLanguage.IsEnglish?"LANGUAGE: ENGLISH":"ЯЗЫК: РУССКИЙ";}
    private void RefreshValues()
    {
        musicSlider.SetValueWithoutNotify(audio!=null?audio.MusicSetting:1);
        effectsSlider.SetValueWithoutNotify(audio!=null?audio.EffectsSetting:1);
        if(touchControlsRow!=null)touchControlsRow.SetActive(mobileControls!=null&&mobileControls.IsSupported);
        if(touchControlsToggle!=null)touchControlsToggle.SetIsOnWithoutNotify(mobileControls!=null&&mobileControls.EnabledByPlayer);
        MusicChangedLabel(musicSlider.value);EffectsChangedLabel(effectsSlider.value);
    }
    private void MusicChanged(float value){audio?.SetMusicSetting(value);MusicChangedLabel(value);}
    private void EffectsChanged(float value){audio?.SetEffectsSetting(value);EffectsChangedLabel(value);}
    private void TouchControlsChanged(bool value){if(mobileControls!=null)mobileControls.SetEnabledByPlayer(value);}
    private void MusicChangedLabel(float value){musicValue.text=Mathf.RoundToInt(value*100)+"%";if(musicMeter!=null)musicMeter.fillAmount=value;}
    private void EffectsChangedLabel(float value){effectsValue.text=Mathf.RoundToInt(value*100)+"%";if(effectsMeter!=null)effectsMeter.fillAmount=value;}
    private static void Adjust(Slider slider,int direction)
    {if(slider!=null)slider.value=Mathf.Clamp01(Mathf.Round((slider.value+direction*.1f)*100f)/100f);}
    private void Layout()
    {
        if(host==null)return;
        lastSize=host.rect.size;lastSafe=Screen.safeArea;
        Rect safe=GameplayHudLayout.FooterArea(host);
        MenuViewport.Fit(design,safe,new Vector2(480,430));
        float buttonSize=GameplayHudLayout.FooterHeight(safe);
        MenuViewport.Pin(openRect,Vector2.one*.5f,new Vector2(1,0),new Vector2(safe.xMax,safe.yMin),Vector2.one*buttonSize);
    }
}
