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
    private MetaProgressionMenu workshop;
    private HubRockSelector selector;
    private bool open;
    private bool ownsPause;
    private Vector2 lastSize;
    private Rect lastSafe;

    private void Awake()
    {
        player=FindFirstObjectByType<PlayerSystem>(); audio=FindFirstObjectByType<GameAudio>();
        shop=FindFirstObjectByType<RockShopView>(FindObjectsInactive.Include);workshop=FindFirstObjectByType<MetaProgressionMenu>(FindObjectsInactive.Include);selector=FindFirstObjectByType<HubRockSelector>(FindObjectsInactive.Include);
        if(player!=null){pause=player.GetComponent<RunPauseController>();movement=player.GetComponent<PlayerMovement>();}
        host=transform as RectTransform;
        openButton.onClick.AddListener(Open);resumeButton.onClick.AddListener(Close);
        settingsButton.onClick.AddListener(ShowSettings);backButton.onClick.AddListener(Back);
        musicSlider.onValueChanged.AddListener(MusicChanged);effectsSlider.onValueChanged.AddListener(EffectsChanged);
        if(musicMinus!=null)musicMinus.onClick.AddListener(()=>Adjust(musicSlider,-1));
        if(musicPlus!=null)musicPlus.onClick.AddListener(()=>Adjust(musicSlider,1));
        if(effectsMinus!=null)effectsMinus.onClick.AddListener(()=>Adjust(effectsSlider,-1));
        if(effectsPlus!=null)effectsPlus.onClick.AddListener(()=>Adjust(effectsSlider,1));
        if(touchControlsToggle!=null)touchControlsToggle.onValueChanged.AddListener(TouchControlsChanged);
        overlay.SetActive(false);
    }
    private void Start(){RefreshValues();Layout();}
    private void Update()
    {
        if(host.rect.size!=lastSize||Screen.safeArea!=lastSafe)Layout();
        bool available=player!=null&&!player.IsDead&&(player.IsPlaying||player.CanUpgrade);
        bool otherMenu=(shop!=null&&shop.IsOpen)||(workshop!=null&&workshop.BlocksMovement)||(selector!=null&&selector.IsOpen);
        openButton.gameObject.SetActive(available&&!open&&!otherMenu&&(pause==null||pause.Reasons==RunPauseReason.None));
        if(open&&!available){Close();return;}
        if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame)
        {if(open)Back();else if(available&&player.IsPlaying&&!otherMenu)Open();}
    }
    public void Open()
    {
        if(open||player==null||player.IsDead||(!player.IsPlaying&&!player.CanUpgrade))return;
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
        Rect safe=MenuViewport.Inset(MenuViewport.SafeRect(host),12);
        MenuViewport.Fit(design,safe,new Vector2(480,430));
        float buttonSize=Mathf.Clamp(safe.width*.105f,70,110);
        MenuViewport.Pin(openRect,new Vector2(.5f,.5f),new Vector2(0,1),new Vector2(safe.xMin,safe.yMax-buttonSize*1.55f),Vector2.one*buttonSize);
    }
}
