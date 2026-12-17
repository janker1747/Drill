using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The operator's radio and a short, non-interactive cue over the first rock.</summary>
public sealed class FirstRunTutorialView : MonoBehaviour
{
    [SerializeField] private RectTransform panel;
    [SerializeField] private TMP_Text title,body,primaryLabel,skipLabel;
    [SerializeField] private Button primaryButton,skipButton;
    [SerializeField] private Image illustration;
    [SerializeField] private ControlSpriteLibrary controlSprites;
    private RectTransform host,target;
    private TutorialSpotlight marker;
    internal RectTransform ControlTarget => target;
    private Image gesture,rockTarget;
    private Image radioRail;
    private readonly RectTransform[] signal = new RectTransform[5];
    private float receivedAt;
    private Canvas panelCanvas;
    private TMP_Text keyboardLetter;
    private Camera worldCamera;
    private GameAudio audioFeedback;
    private bool inShaft;
    private bool itemChoiceOpen, footerDocked;
    private bool hasWorldFocus;
    private Vector3 focusPosition;
    private Vector2 focusSize;
    private bool initialized;

    private static readonly Color32 Amber=new Color32(255,188,83,255);
    public enum Transmission { Guide, Warning, Success }
    private Transmission currentTransmission;
    private const int PanelSortingOrder=140; // Above item selection (80) and pause settings (120).
    private readonly Vector3[] targetCorners=new Vector3[4];
    private bool highlightOnly;
    public bool Visible=>highlightOnly || (panel!=null&&panel.gameObject.activeSelf);
    internal bool FooterVisible=>Visible&&(itemChoiceOpen||footerDocked);
    internal static Rect ReserveFooter(Rect area)
    {
        area.yMin+=Mathf.Min(area.height,area.height*.16f+16f);
        return area;
    }
    internal void SetItemChoiceOpen(bool open)=>itemChoiceOpen=open;

    private void Awake()=>Initialize();
    private void Initialize()
    {
        if(initialized)return;initialized=true;
        host=transform.parent as RectTransform;
        worldCamera=Camera.main;
        audioFeedback=FindFirstObjectByType<GameAudio>();
        primaryButton.gameObject.SetActive(false);
        skipButton.gameObject.SetActive(false);
        title.alignment=TextAlignmentOptions.MidlineLeft;
        body.alignment=TextAlignmentOptions.MidlineLeft;
        title.color=Amber;
        body.color=new Color32(228,243,247,255);
        title.raycastTarget=body.raycastTarget=false;
        title.fontSizeMin=14;title.fontSizeMax=32;
        body.textWrappingMode=TextWrappingModes.Normal;
        body.enableAutoSizing=true;
        body.fontSizeMin=12;
        body.fontSizeMax=48;

        radioRail=MakeImage(panel,"Radio status",Amber);
        var rail=radioRail.rectTransform;
        rail.anchorMin=new Vector2(0,0);rail.anchorMax=new Vector2(0,1);
        rail.pivot=new Vector2(0,.5f);rail.anchoredPosition=new Vector2(5,0);rail.sizeDelta=new Vector2(4,-14);
        for(int i=0;i<signal.Length;i++)
            signal[i]=MakeImage(panel,"Radio meter "+i,Amber).rectTransform;
        var focusCanvas=gameObject.AddComponent<Canvas>();
        focusCanvas.overrideSorting=true;
        focusCanvas.sortingOrder=PanelSortingOrder-1;
        focusCanvas.additionalShaderChannels=host.GetComponentInParent<Canvas>().additionalShaderChannels;
        marker=new GameObject("Tutorial spotlight",typeof(RectTransform),typeof(CanvasRenderer),typeof(TutorialSpotlight)).GetComponent<TutorialSpotlight>();
        marker.raycastTarget=false;
        var bounds=marker.rectTransform;
        bounds.SetParent(transform,false);
        bounds.SetAsFirstSibling();
        bounds.anchorMin=Vector2.zero;bounds.anchorMax=Vector2.one;
        bounds.offsetMin=bounds.offsetMax=Vector2.zero;
        gesture=MakeImage(transform,"Operator input cue",Color.white);
        gesture.preserveAspect=true;
        rockTarget=MakeImage(transform,"First rock target",Amber);
        rockTarget.preserveAspect=true;
        rockTarget.transform.SetSiblingIndex(gesture.transform.GetSiblingIndex());
        var shortcut=new GameObject("Keyboard alternate key",typeof(RectTransform),typeof(CanvasRenderer),typeof(TextMeshProUGUI));
        shortcut.transform.SetParent(transform,false);
        keyboardLetter=shortcut.GetComponent<TMP_Text>();
        keyboardLetter.font=body.font;
        keyboardLetter.alignment=TextAlignmentOptions.Center;
        keyboardLetter.raycastTarget=false;
        Hide();
    }
    private static Image MakeImage(Transform parent,string name,Color color)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));obj.transform.SetParent(parent,false);
        var image=obj.GetComponent<Image>();image.color=color;image.raycastTarget=false;return image;
    }
    public void ShowRadio(string line,Sprite icon,bool inMine,RectTransform control,bool dockToFooter=false,
        Transmission transmission=Transmission.Guide)
    {
        Initialize();
        highlightOnly=false;
        bool newMessage=body.text!=line;
        string heading=DrillLanguage.IsEnglish?"DISPATCH  /  CHANNEL 01":"ДИСПЕТЧЕР  /  КАНАЛ 01";
        if(Visible&&!newMessage&&currentTransmission==transmission&&title.text==heading&&inShaft==inMine&&target==control&&
            footerDocked==dockToFooter&&illustration.sprite==icon)return;
        inShaft=inMine;
        footerDocked=dockToFooter;
        target=control;

        currentTransmission=transmission;
        Color32 ink=transmission switch
        {
            Transmission.Warning=>new Color32(255,143,91,255),
            Transmission.Success=>new Color32(168,222,136,255),
            _=>Amber
        };
        receivedAt=Time.unscaledTime;
        radioRail.color=title.color=ink;
        foreach (var bar in signal) bar.GetComponent<Image>().color=ink;
        title.text=heading;
        body.text=line;
        illustration.sprite=icon;
        illustration.gameObject.SetActive(icon!=null);
        if(newMessage)audioFeedback?.PlayTutorialCue();
        transform.SetAsLastSibling();panel.gameObject.SetActive(true);
        if(panelCanvas==null)
        {
            panelCanvas=panel.GetComponent<Canvas>();
            if(panelCanvas==null)panelCanvas=panel.gameObject.AddComponent<Canvas>();
            panelCanvas.additionalShaderChannels=host.GetComponentInParent<Canvas>().additionalShaderChannels;
        }
        panelCanvas.overrideSorting=true;
        panelCanvas.sortingOrder=PanelSortingOrder;
        Layout();UpdateMarker();
    }
    // Let players watch the conveyor and read the payout while the brackets point to Continue.
    internal void HighlightReturn(RectTransform button)
    {
        Hide();
        target=button;
        inShaft=footerDocked=false;
        highlightOnly=button!=null;
        UpdateMarker();
    }

    public void Hide()
    {
        highlightOnly=false;
        target=null;
        hasWorldFocus=false;
        if(marker!=null)marker.gameObject.SetActive(false);
        if(panel!=null)panel.gameObject.SetActive(false);
        ClearGesture();
    }
    public bool CanFocus(Vector3 position)
    {
        if(worldCamera==null)return false;
        Vector3 screen=worldCamera.WorldToScreenPoint(position);
        return screen.z>=worldCamera.nearClipPlane&&Screen.safeArea.Contains((Vector2)screen);
    }
    public void SetWorldFocus(bool visible,Vector3 position,Vector2 size)
    {
        hasWorldFocus=visible;
        focusPosition=position;
        focusSize=size;
    }
    public void ClearGesture()
    {
        if(gesture!=null)gesture.gameObject.SetActive(false);
        if(rockTarget!=null)rockTarget.gameObject.SetActive(false);
        if(keyboardLetter!=null)keyboardLetter.gameObject.SetActive(false);
    }
    public void ShowGesture(Vector3 from,Vector3 to,float phase,bool touch)
    {
        if(worldCamera==null||controlSprites==null){ClearGesture();return;}
        Vector3 a=worldCamera.WorldToScreenPoint(from),b=worldCamera.WorldToScreenPoint(to);
        if(b.z<=0 || !Screen.safeArea.Contains((Vector2)b)){ClearGesture();return;}
        var direction=((Vector2)(b-a)).normalized;
        bool pressed=phase>=.22f&&phase<.78f;
        float travel=touch?Mathf.Lerp(.25f,.76f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.22f,.78f,phase))):.38f;
        Vector2 screen=Vector2.Lerp(a,b,travel);
        var canvas=host.GetComponentInParent<Canvas>();
        var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host,screen,camera,out var point);
        var safe=MenuViewport.SafeRect(host);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host,b,camera,out var rockPoint);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host,a,camera,out var playerPoint);
        float targetSide=Vector2.Distance(playerPoint,rockPoint)*.95f;
        float alpha=Mathf.Clamp01((1-phase)*6);
        if(touch)
        {
            keyboardLetter.gameObject.SetActive(false);
            float side=Mathf.Clamp(safe.width*.09f,44,76);
            MenuViewport.Pin(gesture.rectTransform,Vector2.one*.5f,Vector2.one*.5f,point,Vector2.one*side);
        }
        else LayoutKeyboardCue(playerPoint,direction,targetSide,alpha,safe);
        gesture.sprite=touch?controlSprites.Hand(pressed):controlSprites.Key(direction,pressed);
        gesture.rectTransform.localRotation=Quaternion.identity;
        gesture.color=new Color(1,1,1,alpha);
        gesture.gameObject.SetActive(gesture.sprite!=null);
        MenuViewport.Pin(rockTarget.rectTransform,Vector2.one*.5f,Vector2.one*.5f,rockPoint,Vector2.one*targetSide);
        rockTarget.sprite=controlSprites.Brackets(phase*1.4f);
        rockTarget.color=new Color(1f,.74f,.33f,alpha);
        rockTarget.gameObject.SetActive(rockTarget.sprite!=null);
    }
    private void LayoutKeyboardCue(Vector2 playerPoint,Vector2 direction,float cellSide,float alpha,Rect safe)
    {
        float side=Mathf.Min(Mathf.Clamp(safe.width*.055f,36,64),Mathf.Min(safe.width,safe.height)*.15f);
        bool horizontal=Mathf.Abs(direction.x)>Mathf.Abs(direction.y);
        var offset=(horizontal?Vector2.up:Vector2.left)*(cellSide*.55f+side*.78f);
        var center=playerPoint+offset;
        center.x=Mathf.Clamp(center.x,safe.xMin+side,safe.xMax-side);
        center.y=Mathf.Clamp(center.y,safe.yMin+side*.6f,safe.yMax-side*.6f);
        MenuViewport.Pin(gesture.rectTransform,Vector2.one*.5f,Vector2.one*.5f,center+Vector2.left*side*.35f,Vector2.one*side);
        MenuViewport.Pin(keyboardLetter.rectTransform,Vector2.one*.5f,Vector2.one*.5f,center+Vector2.right*side*.45f,new Vector2(side*.65f,side));
        keyboardLetter.text=horizontal?(direction.x<0?"A":"D"):(direction.y<0?"S":"W");
        keyboardLetter.fontSize=side*.51f;
        keyboardLetter.color=new Color(1,1,1,alpha);
        keyboardLetter.gameObject.SetActive(true);
    }
    private void LateUpdate()
    {
        if(!Visible)return;
        if(!highlightOnly)Layout();
        UpdateMarker();
    }
    private bool TryGetWorldFocus(out Vector2 low,out Vector2 high)
    {
        low=high=default;
        if(!inShaft||!hasWorldFocus||!CanFocus(focusPosition))return false;
        var canvas=host.GetComponentInParent<Canvas>();
        var camera=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
        var halfSize=(Vector3)(focusSize*.5f);
        var bottom=worldCamera.WorldToScreenPoint(focusPosition-halfSize);
        var top=worldCamera.WorldToScreenPoint(focusPosition+halfSize);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host,bottom,camera,out low);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(host,top,camera,out high);
        return true;
    }
    private void Layout()
    {
        var safe=MenuViewport.SafeRect(host);
        bool portrait=safe.height>safe.width;
        bool hangar=portrait&&!inShaft&&!footerDocked&&target!=null&&target.GetComponentInParent<HubView>()!=null;
        float width=Mathf.Min(safe.width*(hangar?.67f:.78f),900f);
        float scale=Mathf.Min(1,width/630f);
        bool docked=itemChoiceOpen||footerDocked;
        Vector2 size=new Vector2(width/scale,safe.height*(docked?.16f:inShaft?.15f:portrait?.135f:.205f)/scale);
        float margin=size.x*.055f;
        float top=size.y*.075f;
        float headerHeight=Mathf.Min(66,size.y*.18f);
        float textTop=top+headerHeight+size.y*.04f;
        var topLeft=new Vector2(0,1);
        MenuViewport.Pin(illustration.rectTransform,topLeft,topLeft,new Vector2(margin,-top),Vector2.one*headerHeight);
        float titleX=margin+(illustration.sprite!=null?headerHeight+14:0);
        float barPitch=Mathf.Clamp(Mathf.Round(headerHeight*.32f),5f,11f);
        float meterWidth=barPitch*signal.Length;
        MenuViewport.Pin(title.rectTransform,topLeft,topLeft,new Vector2(titleX,-top),new Vector2(size.x-titleX-margin-meterWidth-8,headerHeight));
        // A short, stepped radio response on receipt, then settle to a quiet carrier.
        int tick=Mathf.FloorToInt((Time.unscaledTime-receivedAt)*10f);
        for (int i=0;i<signal.Length;i++)
        {
            float gain=tick<9 ? .25f+((tick*3+i*2+tick*i)%5)*.16f : (i==2?.48f:.19f);
            MenuViewport.Pin(signal[i],topLeft,new Vector2(.5f,.5f),
                new Vector2(size.x-margin-meterWidth+barPitch*(i+.5f),-top-headerHeight*.5f),
                new Vector2(barPitch-2,Mathf.Max(2f,Mathf.Round(headerHeight*gain))));
        }
        MenuViewport.Pin(body.rectTransform,topLeft,topLeft,new Vector2(margin,-textTop),new Vector2(size.x-2*margin,size.y-textTop-top));
        float halfWidth=size.x*scale*.5f,halfHeight=size.y*scale*.5f;
        Vector2 center=new Vector2(safe.center.x,safe.yMax-halfHeight-8);
        if(docked)center.y=safe.yMin+8+halfHeight;
        else if(inShaft)
        {
            // Keep the distance and salvo timer readable during pursuit lessons.
            center.y=safe.yMin+GameplayHudLayout.FooterHeight(safe)+18+halfHeight;
            if(TryGetWorldFocus(out var low,out var high)&&
                low.x<center.x+halfWidth&&high.x>center.x-halfWidth&&
                low.y<center.y+halfHeight+8&&high.y>center.y-halfHeight)
                center.y=Mathf.Clamp(high.y+8+halfHeight,center.y,Mathf.Max(center.y,safe.center.y-halfHeight));
        }
        else if(target!=null && target.gameObject.activeInHierarchy)
        {
            target.GetWorldCorners(targetCorners);
            var src=target.GetComponentInParent<Canvas>();
            var dst=host.GetComponentInParent<Canvas>();
            var srcCam=src.renderMode==RenderMode.ScreenSpaceOverlay?null:src.worldCamera;
            var dstCam=dst.renderMode==RenderMode.ScreenSpaceOverlay?null:dst.worldCamera;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(srcCam,targetCorners[0]),dstCam,out var low);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(srcCam,targetCorners[2]),dstCam,out var high);
            center.x=Mathf.Clamp((low.x+high.x)*.5f,safe.xMin+halfWidth,safe.xMax-halfWidth);
            center.y=high.y+8+halfHeight;
            if(center.y+halfHeight>safe.yMax)center.y=low.y-8-halfHeight;
            if(high.y < safe.yMin+safe.height*.24f)
                center.y=safe.yMax-safe.height*(portrait?.207f:.20f);
            if(hangar && center.y>safe.center.y) center.x=safe.xMin+safe.width*.04f+halfWidth;
            center.y=Mathf.Clamp(center.y,safe.yMin+halfHeight,safe.yMax-halfHeight);
        }
        MenuViewport.Pin(panel,Vector2.one*.5f,Vector2.one*.5f,center,size);
        panel.localScale=Vector3.one*scale;
    }

    private void UpdateMarker()
    {
        if(marker==null)return;
        bool world=TryGetWorldFocus(out var a,out var b);
        bool show=!itemChoiceOpen&&(world||(target!=null&&target.gameObject.activeInHierarchy));
        marker.gameObject.SetActive(show);if(!show)return;
        if(!world)
        {
            target.GetWorldCorners(targetCorners);
            var canvas=target.GetComponentInParent<Canvas>();var camera=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            var hostCanvas=host.GetComponentInParent<Canvas>();var hostCamera=hostCanvas!=null&&hostCanvas.renderMode!=RenderMode.ScreenSpaceOverlay?hostCanvas.worldCamera:null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(camera,targetCorners[0]),hostCamera,out a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(camera,targetCorners[2]),hostCamera,out b);
        }
        marker.Focus(a,b,inShaft,highlightOnly);
    }
}
