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
    private RectTransform host,target,marker;
    private Image[] markerEdges;
    private Image gesture,rockTarget;
    private Canvas panelCanvas;
    private readonly Image[] otherKeys=new Image[4];
    private static readonly Vector2[] KeyDirections={Vector2.up,Vector2.down,Vector2.left,Vector2.right};
    private Camera worldCamera;
    private GameAudio audioFeedback;
    private bool inShaft;
    private bool itemChoiceOpen, footerDocked;
    private bool hasWorldFocus;
    private Vector3 focusPosition;
    private Vector2 focusSize;
    private bool initialized;

    private static readonly Color32 Amber=new Color32(255,188,83,255);
    private const int PanelSortingOrder=140; // Above item selection (80) and pause settings (120).
    private readonly Vector3[] targetCorners=new Vector3[4];
    public bool Visible=>panel!=null&&panel.gameObject.activeSelf;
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

        var rail=MakeImage(panel,"Radio status",Amber).rectTransform;
        rail.anchorMin=new Vector2(0,0);rail.anchorMax=new Vector2(0,1);
        rail.pivot=new Vector2(0,.5f);rail.anchoredPosition=new Vector2(5,0);rail.sizeDelta=new Vector2(4,-14);
        marker=new GameObject("Launch target",typeof(RectTransform)).GetComponent<RectTransform>();
        marker.SetParent(transform,false);
        markerEdges=new Image[4];
        for(int i=0;i<4;i++)markerEdges[i]=MakeImage(marker,"Highlight",Amber);
        gesture=MakeImage(transform,"Operator input cue",Color.white);
        gesture.preserveAspect=true;
        rockTarget=MakeImage(transform,"First rock target",Amber);
        rockTarget.preserveAspect=true;
        rockTarget.transform.SetSiblingIndex(gesture.transform.GetSiblingIndex());
        for(int i=0;i<otherKeys.Length;i++)
        {
            otherKeys[i]=MakeImage(transform,"Keyboard cue "+KeyDirections[i],Color.white);
            otherKeys[i].preserveAspect=true;
        }
        Hide();
    }
    private static Image MakeImage(Transform parent,string name,Color color)
    {
        var obj=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));obj.transform.SetParent(parent,false);
        var image=obj.GetComponent<Image>();image.color=color;image.raycastTarget=false;return image;
    }
    public void ShowRadio(string line,Sprite icon,bool inMine,RectTransform control,bool dockToFooter=false)
    {
        Initialize();
        bool newMessage=body.text!=line;
        string heading=DrillLanguage.IsEnglish?"DISPATCH  /  CHANNEL 01":"ДИСПЕТЧЕР  /  КАНАЛ 01";
        if(Visible&&!newMessage&&title.text==heading&&inShaft==inMine&&target==control&&
            footerDocked==dockToFooter&&illustration.sprite==icon)return;
        inShaft=inMine;
        footerDocked=dockToFooter;
        target=control;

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
    public void Hide()
    {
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
        foreach(var key in otherKeys)if(key!=null)key.gameObject.SetActive(false);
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
            foreach(var key in otherKeys)key.gameObject.SetActive(false);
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
        float side=Mathf.Min(Mathf.Clamp(safe.width*.15f,84,128),Mathf.Min(safe.width/3.8f,safe.height/2.8f));
        float stride=side*1.12f;
        var halfSize=new Vector2(stride+side*.54f,stride*.5f+side*.54f);
        float horizontal=direction.x<-.5f?1f:-1f;
        var center=playerPoint+new Vector2(horizontal*(cellSide*.6f+halfSize.x+12),side*.15f);
        center.x=Mathf.Clamp(center.x,safe.xMin+halfSize.x+8,safe.xMax-halfSize.x-8);
        center.y=Mathf.Clamp(center.y,safe.yMin+halfSize.y+8,safe.yMax-halfSize.y-8);
        var origin=center-Vector2.up*(stride*.5f);
        int active=Mathf.Abs(direction.x)>Mathf.Abs(direction.y)?(direction.x<0?2:3):(direction.y<0?1:0);
        for(int i=0;i<otherKeys.Length;i++)
        {
            // Arrow-key layout: up above the left/down/right row.
            var offset=i==0?Vector2.up*stride:i==2?Vector2.left*stride:i==3?Vector2.right*stride:Vector2.zero;
            var key=otherKeys[i];
            key.sprite=controlSprites.Key(KeyDirections[i],false);
            key.color=new Color(1,1,1,alpha*.72f);
            MenuViewport.Pin(key.rectTransform,Vector2.one*.5f,Vector2.one*.5f,origin+offset,Vector2.one*side);
            key.gameObject.SetActive(i!=active&&key.sprite!=null);
            if(i==active)MenuViewport.Pin(gesture.rectTransform,Vector2.one*.5f,Vector2.one*.5f,origin+offset,Vector2.one*(side*1.08f));
        }
    }
    private void LateUpdate()
    {
        if(!Visible)return;
        Layout();UpdateMarker();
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
        float width=Mathf.Min(safe.width*.78f,900f);
        float scale=Mathf.Min(1,width/630f);
        bool docked=itemChoiceOpen||footerDocked;
        Vector2 size=new Vector2(width/scale,safe.height*(docked?.16f:inShaft?.18f:.255f)/scale);
        float margin=size.x*.055f;
        float top=size.y*.075f;
        float headerHeight=Mathf.Min(66,size.y*.18f);
        float textTop=top+headerHeight+size.y*.04f;
        var topLeft=new Vector2(0,1);
        MenuViewport.Pin(illustration.rectTransform,topLeft,topLeft,new Vector2(margin,-top),Vector2.one*headerHeight);
        float titleX=margin+(illustration.sprite!=null?headerHeight+14:0);
        MenuViewport.Pin(title.rectTransform,topLeft,topLeft,new Vector2(titleX,-top),new Vector2(size.x-titleX-margin,headerHeight));
        MenuViewport.Pin(body.rectTransform,topLeft,topLeft,new Vector2(margin,-textTop),new Vector2(size.x-2*margin,size.y-textTop-top));
        float halfWidth=size.x*scale*.5f,halfHeight=size.y*scale*.5f;
        Vector2 center=new Vector2(safe.center.x,safe.yMax-halfHeight-8);
        if(docked)center.y=safe.yMin+8+halfHeight;
        else if(inShaft)
        {
            center.y=safe.yMin+8+halfHeight;
            if(TryGetWorldFocus(out var low,out var high)&&
                low.x<center.x+halfWidth&&high.x>center.x-halfWidth&&
                low.y<center.y+halfHeight+8&&high.y>center.y-halfHeight)
                center.y=Mathf.Clamp(high.y+8+halfHeight,center.y,safe.center.y-halfHeight);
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
            center.y=Mathf.Clamp(center.y,safe.yMin+halfHeight,safe.yMax-halfHeight);
        }
        MenuViewport.Pin(panel,Vector2.one*.5f,Vector2.one*.5f,center,size);
        panel.localScale=Vector3.one*scale;
    }

    private void UpdateMarker()
    {
        if(marker==null)return;
        bool world=TryGetWorldFocus(out var a,out var b);
        bool show=world||(target!=null&&target.gameObject.activeInHierarchy);
        marker.gameObject.SetActive(show);if(!show)return;
        if(!world)
        {
            target.GetWorldCorners(targetCorners);
            var canvas=target.GetComponentInParent<Canvas>();var camera=canvas!=null&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
            var hostCanvas=host.GetComponentInParent<Canvas>();var hostCamera=hostCanvas!=null&&hostCanvas.renderMode!=RenderMode.ScreenSpaceOverlay?hostCanvas.worldCamera:null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(camera,targetCorners[0]),hostCamera,out a);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(host,RectTransformUtility.WorldToScreenPoint(camera,targetCorners[2]),hostCamera,out b);
        }
        float pulse=(Mathf.Sin(Time.unscaledTime*5f)+1f)*.5f;
        float pad=6+4*pulse, width=Mathf.Abs(b.x-a.x)+pad*2,height=Mathf.Abs(b.y-a.y)+pad*2;
        marker.anchorMin=marker.anchorMax=new Vector2(.5f,.5f);marker.pivot=new Vector2(.5f,.5f);
        marker.anchoredPosition=(a+b)*.5f;marker.sizeDelta=new Vector2(width,height);
        for(int i=0;i<4;i++)
        {
            var edge=markerEdges[i].rectTransform;edge.anchorMin=edge.anchorMax=new Vector2(.5f,.5f);edge.pivot=new Vector2(.5f,.5f);
            edge.sizeDelta=i<2?new Vector2(width,4):new Vector2(4,height);
            edge.anchoredPosition=i==0?new Vector2(0,height*.5f):i==1?new Vector2(0,-height*.5f):i==2?new Vector2(-width*.5f,0):new Vector2(width*.5f,0);
            markerEdges[i].color=new Color(1f,.67f,.2f,.55f+.45f*pulse);
        }
    }
}
