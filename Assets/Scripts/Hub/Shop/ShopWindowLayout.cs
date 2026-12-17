using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class ShopWindowLayout : MonoBehaviour
{
    [SerializeField] private RectTransform design, title, wallet, close, header, tabs, hint, viewport, detail, footer, content, scrollbar;
    [SerializeField] private GridLayoutGroup grid;
    [SerializeField] private bool workstation;
    [SerializeField] private bool approvedComposition;
    [SerializeField] private RectTransform workstationWall;
    [SerializeField] private RawImage cabinBackground;
    [SerializeField] private RawImage cabinFloorExtension;
    [SerializeField] private WorkstationArtLayer illustratedRoom;
    [SerializeField] private WorkshopRoomSurround roomSurround;
    [SerializeField] private Rect roomRegion;
    public const float RoomWidth=941, RoomHeight=1672, IllustratedStageHeight=686;
    private const int VisibleShopCards=4;
    [SerializeField] private RectTransform workstationStage,previousButton,nextButton;
    [System.Serializable] private sealed class AuthoredRect
    {
        public RectTransform target;
        public Vector2 anchorMin,anchorMax,pivot,position,size;
        public Vector3 scale;
        public void Restore()
        {
            if(target==null)return;
            target.anchorMin=anchorMin;target.anchorMax=anchorMax;target.pivot=pivot;
            target.sizeDelta=size;target.anchoredPosition=position;target.localScale=scale;
        }
    }
    [SerializeField] private AuthoredRect[] portraitComposition;
    private Vector2 previousSize;
    private Rect previousSafeArea;
    private Vector4 previousRoomPlacement;
    private Rect previousRoomBounds;
    private Texture previousRoomTexture,previousFloorTexture;
    private bool roomReady;
    private FirstRunTutorialView tutorial;
    private int count=-1,columns=2;
    public void SetItemCount(int value){if(value==count)return;count=value;UpdateContent();}
    public void Invalidate(){previousSize=Vector2.zero;roomReady=false;Refresh();}
    private void OnEnable()
    {
        if(Application.isPlaying)tutorial=FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        Canvas.willRenderCanvases+=Refresh;roomReady=false;previousSize=Vector2.zero;Refresh();
    }
    private void OnDisable()=>Canvas.willRenderCanvases-=Refresh;
    [ContextMenu("Save Current Portrait Composition")]
    public void CapturePortraitComposition()
    {
        if(design==null)return;
        portraitComposition=new AuthoredRect[design.childCount];
        for(int i=0;i<design.childCount;i++)
        {
            var r=design.GetChild(i) as RectTransform;
            portraitComposition[i]=new AuthoredRect{target=r,anchorMin=r.anchorMin,anchorMax=r.anchorMax,
                pivot=r.pivot,position=r.anchoredPosition,size=r.sizeDelta,scale=r.localScale};
        }
    }
    private void LateUpdate()
    {
        Refresh();
        // Child Canvas bounds can settle after the host's size was cached.
        // Recheck the room placement, without rebuilding unchanged graphics.
        if(approvedComposition)RefreshRoomBackground();
    }
    private void OnRectTransformDimensionsChange()=>Refresh();
    public void Refresh()
    {
        if(design==null||grid==null)return;
        var host=(RectTransform)transform;
        Vector2 size=host.rect.size;
        var canvas=GetComponentInParent<Canvas>();
        Rect safe=approvedComposition&&canvas!=null?MenuViewport.ToLocal(host.rect,Screen.safeArea,canvas.rootCanvas.pixelRect.size):MenuViewport.SafeRect(host);
        if(tutorial!=null&&tutorial.FooterVisible)safe=FirstRunTutorialView.ReserveFooter(safe);
        if(previousSize==size&&previousSafeArea==safe)return;
        previousSize=size;previousSafeArea=safe;
        if(workstation){RefreshWorkstation(safe);return;}
        Vector2 available=safe.size;
        bool wide=available.x/Mathf.Max(1,available.y)>.8f;
        columns=wide?3:2;float width=wide?360:240;
        MenuViewport.Fit(design,MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.02f),new(width,420));
        Place(header,0,188,width-24,26);Place(title,-46,188,width-120,18);
        Place(wallet,width*.5f-62,188,72,18);Place(close,width*.5f-17,188,14,18);
        Place(tabs,0,156,width-28,26);Place(hint,0,127,width-32,28);
        Place(viewport,-5,40,width-38,146);Place(scrollbar,width*.5f-17,40,5,146);
        Place(detail,0,-109,width-28,138);Place(footer,0,-192,width-32,20);
        grid.constraint=GridLayoutGroup.Constraint.FixedColumnCount;grid.constraintCount=columns;
        float cellWidth=Mathf.Floor((width-38-(columns-1)*6)/columns);
        grid.cellSize=new(cellWidth,70);grid.spacing=new(6,6);
        UpdateContent();
    }
    private void UpdateContent()
    {
        if(content==null||grid==null)return;
        if(workstation)
        {
            int padding=approvedComposition?0:Mathf.Max(0,Mathf.FloorToInt((viewport.rect.width-grid.cellSize.x)*.5f));
            grid.padding=new RectOffset(padding,padding,0,0);
            content.sizeDelta=new Vector2(Mathf.Max(viewport.rect.width,Mathf.Max(0,count)*(grid.cellSize.x+grid.spacing.x)-grid.spacing.x+padding*2),grid.cellSize.y);
            return;
        }
        int rows=Mathf.CeilToInt(Mathf.Max(0,count)/(float)columns);
        content.sizeDelta=new(0,rows>0?rows*70+(rows-1)*6:0);
    }
    private void RefreshWorkstation(Rect safe)
    {
        if(approvedComposition){RefreshApproved(safe);return;}
        bool wide=safe.width>safe.height*1.2f;
        float width=wide?900:360;
        MenuViewport.Fit(design,MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.005f),new Vector2(width,wide?600:640));
        float top=wide?270:290;
        Place(header,0,top,width-8,44);Place(title,-width*.5f+99,top,178,31);
        Place(wallet,width*.5f-81,top,99,24);Place(close,width*.5f-24,top,22,28);
        Place(tabs,0,wide?218:244,width-28,36);Place(hint,0,wide?187:213,width-32,14);
        Place(viewport,0,wide?125:154,width-20,100);
        Place(previousButton,-width*.5f+24,wide?125:154,26,34);
        Place(nextButton,width*.5f-24,wide?125:154,26,34);
        Place(detail,wide?-170:0,wide?-100:5,wide?520:340,wide?300:196);
        Place(footer,wide?-170:0,wide?-235:-73,wide?466:284,18);
        Place(workstationStage,wide?260:0,wide?-140:-207.5f,360,225);
        grid.constraint=GridLayoutGroup.Constraint.FixedRowCount;grid.constraintCount=1;
        grid.childAlignment=TextAnchor.MiddleLeft;grid.cellSize=new Vector2(88,100);grid.spacing=new Vector2(6,0);
        UpdateContent();
    }
    private void RefreshApproved(Rect safe)
    {
        Rect area=MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.005f);
        bool wide=area.width>=area.height*.95f;
        float width=wide?Mathf.Clamp(area.width/area.height*600,720,1400):Mathf.Max(360,area.width/area.height*640);
        float height=wide?600:width*area.height/area.width;
        MenuViewport.Fit(design,area,new Vector2(width,height));
        float top=height*.5f;
        bool illustrated=illustratedRoom!=null;
        float stageAspect=RoomWidth/(illustrated?IllustratedStageHeight:612f);
        Place(header,0,top-30,width-8,44);
        Place(title,-width*.5f+99,top-30,178,31);
        Place(wallet,width*.5f-92,top-30,96,24);
        Place(close,width*.5f-24,top-30,22,28);
        Place(tabs,0,top-(illustrated?69:76),width-28,36);
        hint.gameObject.SetActive(!illustrated);
        float cardsY=top-(illustrated?144:166);
        float rowWidth=illustrated?Mathf.Min(width-20,560):width-76;
        Place(viewport,0,cardsY,rowWidth,100);
        if(!illustrated)
        {
            Place(hint,0,top-107,width-32,14);
            Place(previousButton,-width*.5f+24,cardsY,26,34);
            Place(nextButton,width*.5f-24,cardsY,26,34);
        }
        if(wide)
        {
            float leftWidth=Mathf.Clamp(width*.48f,340,540);
            float availableWidth=width-leftWidth-28;
            float stageWidth=Mathf.Min(availableWidth,350*stageAspect);
            float stageHeight=stageWidth/stageAspect;
            Place(detail,-width*.5f+leftWidth*.5f+10,-108,leftWidth,300);
            Place(footer,-width*.5f+leftWidth*.5f+10,-236,leftWidth-56,18);
            Place(workstationStage,width*.5f-availableWidth*.5f-8,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
            Place(workstationWall,width*.5f-availableWidth*.5f-8,-125,availableWidth,350);
        }
        else
        {
            float detailStart=illustrated?200:226;
            float minDetailHeight=illustrated?165:190;
            float stageWidth=Mathf.Min(width,430,Mathf.Max(280,(height-detailStart-minDetailHeight-8)*stageAspect));
            float stageHeight=stageWidth/stageAspect;
            float detailTop=top-detailStart;
            float detailBottom=-height*.5f+stageHeight+8;
            float detailHeight=Mathf.Clamp(detailTop-detailBottom,minDetailHeight,300);
            Place(detail,0,(detailTop+detailBottom)*.5f,width-20,detailHeight);
            Place(footer,0,detailBottom+14,width-76,18);
            // Furniture remains on the bottom of the screen on tall phones.
            Place(workstationStage,0,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
            Place(workstationWall,0,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
        }
        if(illustrated)
        {
            var stage=workstationStage.rect;
            var origin=workstationStage.anchoredPosition;
            float buttonY=origin.y+stage.yMin+stage.height*.47f;
            PlaceCarouselButton(previousButton,origin.x+stage.xMin+30,buttonY);
            PlaceCarouselButton(nextButton,origin.x+stage.xMax-30,buttonY);
        }
        LayoutDetail();
        RefreshRoomBackground();
        grid.constraint=GridLayoutGroup.Constraint.FixedRowCount;grid.constraintCount=1;
        grid.childAlignment=TextAnchor.MiddleLeft;
        grid.spacing=new Vector2(6,0);
        float cardWidth=illustrated?(rowWidth-(VisibleShopCards-1)*grid.spacing.x)/VisibleShopCards:88;
        grid.cellSize=new Vector2(cardWidth,100);
        UpdateContent();
        var shop=GetComponentInParent<RockShopView>();
        if(Application.isPlaying&&shop!=null&&shop.Selected!=null)Focus((RectTransform)shop.Selected.transform);
    }
    private void PlaceCarouselButton(RectTransform button,float x,float y)
    {
        if(button.GetSiblingIndex()<workstationStage.GetSiblingIndex())button.SetAsLastSibling();
        Place(button,x,y,48,68);
        var face=button.GetComponent<CrusherPixelPanel>();
        if(face.Style!=CrusherPixelPanel.PanelStyle.CarouselButton)
            face.Style=CrusherPixelPanel.PanelStyle.CarouselButton;
        var label=button.GetComponentInChildren<TMPro.TMP_Text>(true);
        Place(label.rectTransform,0,0,42,40);
        label.fontSize=20;
    }
    private void LayoutDetail()
    {
        // Reserve separate bands for title, status, description and purchase.
        bool compact=illustratedRoom!=null && detail.rect.height<195;
        SetText("Name",compact?8:14,34,23,10);
        SetText("Research Explanation",compact?42:50,18,11,8);
        var shop=GetComponentInParent<RockShopView>();
        if(shop==null)return;
        var texts=detail.GetComponentsInChildren<TMPro.TMP_Text>(true);
        foreach(var t in texts)
        {
            if(t.name=="Description")
            {
                SetText(t.name,compact?67:82,Mathf.Max(40,detail.rect.height-(compact?119:140)),14,7);
                t.alignment=TMPro.TextAlignmentOptions.TopLeft;
            }
        }
        var action=detail.Find("Action divider") as RectTransform;
        if(action!=null)MenuViewport.Pin(action,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,49),new Vector2(detail.rect.width-76,1));
        var status=detail.Find("Status divider") as RectTransform;
        if(status!=null)MenuViewport.Pin(status,new Vector2(.5f,1),new Vector2(.5f,.5f),new Vector2(0,compact?-62:-74),new Vector2(detail.rect.width-76,1));
    }
    private void SetText(string name,float top,float height,float max,float min)
    {
        var r=detail.Find(name) as RectTransform;if(r==null)return;
        r.anchorMin=new Vector2(0,1);r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,1);
        r.sizeDelta=new Vector2(-52,height);r.anchoredPosition=new Vector2(0,-top);
        var t=r.GetComponent<TMPro.TMP_Text>();if(t==null)return;
        t.enableAutoSizing=true;t.fontSizeMax=max;t.fontSizeMin=min;
        t.textWrappingMode=TMPro.TextWrappingModes.Normal;t.overflowMode=TMPro.TextOverflowModes.Ellipsis;
    }
    private void RefreshRoomBackground()
    {
        if(illustratedRoom!=null && workstationStage!=null)
        {
            var host=illustratedRoom.rectTransform;
            var origin=host.InverseTransformPoint(workstationStage.TransformPoint(workstationStage.rect.min));
            var end=host.InverseTransformPoint(workstationStage.TransformPoint(workstationStage.rect.max));
            float width=end.x-origin.x;
            var roomRect=new Rect(origin.x,origin.y,width,width*RoomHeight/RoomWidth);
            roomSurround.SetPlacement(roomRect);
            illustratedRoom.SetRoomPlacement(roomRect,roomRegion,blendEdges:false);
            return;
        }
        if(cabinBackground==null||cabinBackground.texture==null||workstationStage==null)return;
        var background=cabinBackground.rectTransform;
        var stage=workstationStage.rect;
        Vector3 lower=background.InverseTransformPoint(workstationStage.TransformPoint(new Vector3(stage.xMin,stage.yMin)));
        Vector3 upper=background.InverseTransformPoint(workstationStage.TransformPoint(new Vector3(stage.xMax,stage.yMax)));
        Rect screen=background.rect;
        float roomWidth=upper.x-lower.x;
        if(roomWidth<1||screen.width<1||screen.height<1){roomReady=false;return;}
        var placement=new Vector4(lower.x,lower.y,upper.x,upper.y);
        var floorTexture=cabinFloorExtension!=null?cabinFloorExtension.texture:null;
        if(roomReady&&previousRoomPlacement==placement&&previousRoomBounds==screen&&previousRoomTexture==cabinBackground.texture&&previousFloorTexture==floorTexture)return;
        previousRoomPlacement=placement;previousRoomBounds=screen;
        previousRoomTexture=cabinBackground.texture;previousFloorTexture=floorTexture;roomReady=true;
        float roomHeight=roomWidth*1672/941;
        cabinBackground.uvRect=new Rect((screen.xMin-lower.x)/roomWidth,(screen.yMin-lower.y)/roomHeight,screen.width/roomWidth,screen.height/roomHeight);
        if(cabinFloorExtension==null)return;
        // One floor spans the Canvas from the room's wall/floor junction to the
        // screen bottom. It is not clipped to the foreground illustration.
        float floorHeight=Mathf.Max(0,lower.y+roomHeight*(177f/1672)-screen.yMin);
        var floor=cabinFloorExtension.rectTransform;
        floor.anchorMin=new Vector2(0,0);floor.anchorMax=new Vector2(1,0);floor.pivot=new Vector2(.5f,0);
        floor.anchoredPosition=Vector2.zero;floor.sizeDelta=new Vector2(0,floorHeight);
        var texture=cabinFloorExtension.texture;
        if(texture==null)return;
        float scale=Mathf.Max(roomWidth/941,Mathf.Max(screen.width/texture.width,floorHeight/texture.height));
        float u=screen.width/(texture.width*scale),v=floorHeight/(texture.height*scale);
        cabinFloorExtension.uvRect=new Rect((1-u)*.5f,1-v,u,v);
        cabinFloorExtension.enabled=floorHeight>.01f;
    }
    public void Focus(RectTransform target)
    {
        if(!workstation||target==null)return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        var scroll=viewport.GetComponent<ScrollRect>();if(scroll!=null)scroll.StopMovement();
        float x=viewport.rect.width*.5f-(target.anchoredPosition.x+target.rect.center.x);
        if(illustratedRoom!=null)
        {
            float stride=grid.cellSize.x+grid.spacing.x;
            int selectedIndex=Mathf.RoundToInt((target.anchoredPosition.x+target.rect.xMin)/stride);
            int firstVisible=Mathf.RoundToInt(-content.anchoredPosition.x/stride);
            x=-Mathf.Clamp(firstVisible,selectedIndex-VisibleShopCards+1,selectedIndex)*stride;
        }
        content.anchoredPosition=new Vector2(Mathf.Clamp(x,Mathf.Min(0,viewport.rect.width-content.rect.width),0),0);
    }
    private static void Place(RectTransform r,float x,float y,float width,float height)
    {MenuViewport.Pin(r,new(.5f,.5f),new(.5f,.5f),new(x,y),new(width,height));}
}
