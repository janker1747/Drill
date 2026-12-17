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
    private Button tutorialButton;
    private TMP_Text tutorialLabel;
    private FirstRunTutorial tutorial;
    private static PauseSettingsMenu activeMenu;
    internal static bool IsShowing => activeMenu != null && activeMenu.open;
    private Sprite volumeFill;

    private void Awake()
    {
        player=FindFirstObjectByType<PlayerSystem>(); audio=FindFirstObjectByType<GameAudio>();
        shop=FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);workshop=FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);selector=FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);deferredArt=FindFirstObjectByType<DeferredWorkstationArt>(FindObjectsInactive.Include);
        hubView=FindFirstObjectByType<HubView>(FindObjectsInactive.Include);
        if(player!=null){pause=player.GetComponent<RunPauseController>();movement=player.GetComponent<PlayerMovement>();itemDraft=player.GetComponent<RunItemDraft>();}
        tutorial = player != null ? player.GetComponent<FirstRunTutorial>() : null;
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
        StyleSettings();
        DrillLanguage.Changed+=LanguageChanged;
        overlay.SetActive(false);
    }
    private void StyleSettings()
    {
        WorkstationPalette.ApplyMonitor(design);
        if(overlay.TryGetComponent<Image>(out var shade))shade.color=WorkstationPalette.Scrim;
        if(openButton.targetGraphic is CrusherPixelPanel face)
        {
            face.WorkshopTheme=true;
            if(!face.TryGetComponent<WorkshopPanelFeedback>(out _))face.gameObject.AddComponent<WorkshopPanelFeedback>();
        }
        if(musicMeter!=null||effectsMeter!=null)
            volumeFill=Sprite.Create(Texture2D.whiteTexture,new Rect(0,0,1,1),Vector2.one*.5f);
        foreach(var meter in new[]{musicMeter,effectsMeter})
        {
            if(meter==null)continue;
            meter.sprite=volumeFill;
            meter.preserveAspect=false;
            meter.color=WorkstationPalette.Amber;
            if(meter.transform.parent.TryGetComponent<Image>(out var track))
            {
                track.sprite=null;
                track.color=WorkstationPalette.Well;
                track.rectTransform.sizeDelta=new Vector2(220,18);
                meter.rectTransform.sizeDelta=new Vector2(212,10);
            }
        }
        foreach(var step in new[]{musicMinus,musicPlus,effectsMinus,effectsPlus})
        {
            if(step==null||!(step.targetGraphic is Image image))continue;
            image.sprite=null;
            image.color=WorkstationPalette.Rim;
        }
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
        (selector!=null&&selector.IsOpen)||(hubView!=null&&hubView.DockWindowOpen)||
        (itemDraft!=null&&itemDraft.IsOpen);
    private void RefreshOpenButton(bool available,bool otherMenu)
    {
        bool visible=available&&!open&&!otherMenu&&(pause==null||pause.Reasons==RunPauseReason.None);
        if(openButton!=null&&openButton.gameObject.activeSelf!=visible)openButton.gameObject.SetActive(visible);
    }
    public void Open()
    {
        if (FirstRunTutorial.InputLesson != null) return;
        if(open||IsOtherMenuOpen()||player==null||player.IsDead||(!player.IsPlaying&&!player.CanUpgrade))return;
        if(player.IsPlaying&&(pause==null||pause.Reasons!=RunPauseReason.None))return;
        open=true;activeMenu=this;ownsPause=player.IsPlaying;
        if(ownsPause)pause.Set(RunPauseReason.Menu,true);
        movement?.DiscardInput();
        RefreshValues();overlay.SetActive(true);pausePage.SetActive(ownsPause);settingsPage.SetActive(!ownsPause);Layout();
    }
    public void ShowSettings(){if(!open)return;pausePage.SetActive(false);settingsPage.SetActive(true);}
    public void Back(){if(open&&ownsPause&&settingsPage.activeSelf){settingsPage.SetActive(false);pausePage.SetActive(true);}else Close();}
    public void Close()
    {
        if(!open)return;
        open=false;if(activeMenu==this)activeMenu=null;
        overlay.SetActive(false);movement?.DiscardInput();
        if(ownsPause&&pause!=null)pause.Set(RunPauseReason.Menu,false);
        ownsPause=false;PlayerPrefs.Save();
    }
    private void OnDisable(){if(open)Close();}
    private void OnDestroy()
    {
        DrillLanguage.Changed-=LanguageChanged;
        if(volumeFill!=null)Destroy(volumeFill);
    }
    private void CreateLanguageButton()
    {
        if(backButton==null||settingsPage==null)return;
        var go=Instantiate(backButton.gameObject,settingsPage.transform);
        go.name="Language button";
        var rect=(RectTransform)go.transform;rect.sizeDelta=new Vector2(340,36);
        languageButton=go.GetComponent<Button>();languageButton.onClick=new Button.ButtonClickedEvent();
        languageLabel=go.GetComponentInChildren<TMP_Text>(true);
        if(languageLabel!=null){languageLabel.fontSize=20;languageLabel.enableAutoSizing=true;languageLabel.fontSizeMin=12;languageLabel.fontSizeMax=20;}
        languageButton.onClick.AddListener(()=>DrillLanguage.SetEnglish(!DrillLanguage.IsEnglish));
        if (tutorial != null)
        {
            tutorialButton = Instantiate(languageButton, settingsPage.transform);
            tutorialButton.name = "Tutorial button";
            tutorialButton.onClick = new Button.ButtonClickedEvent();
            tutorialButton.onClick.AddListener(ChangeTutorial);
            tutorialLabel = tutorialButton.GetComponentInChildren<TMP_Text>(true);
        }
        LanguageChanged();
    }
    private void ChangeTutorial()
    {
        if (!open || tutorial == null || !settingsPage.activeSelf) return;
        if (tutorial.IsActive) tutorial.SkipFromSettings();
        else if (player.CanUpgrade) tutorial.ReplayFromSettings();
        else return;
        Close();
    }
    private void ArrangeSettingsRows()
    {
        // All rows use the monitor's 480x430 design coordinates, so the whole
        // composition continues to scale together in the Device Simulator.
        var page=settingsPage.transform;
        PlaceRow(page,"Title",0,165,360,42);
        PlaceRow(page,"Music label",-96,122,180,30);
        PlaceRow(page,"Music value",145,122,80,30);
        PlaceRow(page,"Music step controls",0,88,340,38);
        PlaceRow(page,"Music slider",0,88,340,30);
        PlaceRow(page,"Effects label",-96,52,180,30);
        PlaceRow(page,"Effects value",145,52,80,30);
        PlaceRow(page,"Effects step controls",0,18,340,38);
        PlaceRow(page,"Effects slider",0,18,340,30);
        PlaceRow(page,"Touch controls toggle",0,-24,340,38);
        bool touch = touchControlsRow != null && touchControlsRow.activeSelf;
        bool lesson = tutorialButton != null && tutorialButton.gameObject.activeSelf;
        int languageY = touch ? -68 : -38;
        PlaceRow(page,"Language button",0,languageY,340,38);
        PlaceRow(page,"Tutorial button",0,languageY-46,340,38);
        PlaceRow(page,"Back",0,lesson && touch ? -161 : -149,340,42);
    }
    private static void PlaceRow(Transform parent,string name,float x,float y,float width,float height)
    {
        var row=parent.Find(name) as RectTransform;
        if(row==null)return;
        row.anchoredPosition=new Vector2(x,y);
        row.sizeDelta=new Vector2(width,height);
    }
    private void LanguageChanged()
    {
        if(languageLabel!=null)languageLabel.text=DrillLanguage.IsEnglish?"LANGUAGE: ENGLISH":"ЯЗЫК: РУССКИЙ";
        if(tutorialLabel!=null)
            tutorialLabel.text=tutorial.IsActive
                ?DrillLanguage.Choose("ПРОПУСТИТЬ ОБУЧЕНИЕ","SKIP TUTORIAL")
                :DrillLanguage.Choose("ПОВТОРИТЬ ОБУЧЕНИЕ","REPLAY TUTORIAL");
    }
    private void RefreshValues()
    {
        musicSlider.SetValueWithoutNotify(audio!=null?audio.MusicSetting:1);
        effectsSlider.SetValueWithoutNotify(audio!=null?audio.EffectsSetting:1);
        if(touchControlsRow!=null)touchControlsRow.SetActive(mobileControls!=null&&mobileControls.IsSupported);
        if(touchControlsToggle!=null)touchControlsToggle.SetIsOnWithoutNotify(mobileControls!=null&&mobileControls.EnabledByPlayer);
        if(tutorialButton!=null) tutorialButton.gameObject.SetActive(tutorial.IsActive || player.CanUpgrade);
        LanguageChanged();
        ArrangeSettingsRows();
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
