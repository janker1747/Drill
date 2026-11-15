using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public sealed class MetaUpgradeWindowLayout : MonoBehaviour
{
    [SerializeField] private RectTransform design;
    [SerializeField] private bool workstation;
    [SerializeField] private RectTransform workstationStage;
    [SerializeField] private bool approvedWorkshop;
    [SerializeField] private bool pixelWorkshop;
    [SerializeField] private RectTransform header,title,wallet,close,selectorBar,monitor;
    [SerializeField] private RawImage room,floor;
    [SerializeField] private WorkstationArtLayer illustratedRoom;
    [SerializeField] private WorkshopRoomSurround roomSurround;
    [SerializeField] private Rect illustratedRegion;
    [SerializeField] private float illustratedAspect=1.5988f;
    private Vector4 previousPlacement;
    private Rect previousRoomRect;
    private bool roomReady;
    private FirstRunTutorialView tutorial;
    public bool ApprovedWorkshop=>approvedWorkshop;
    public bool PixelWorkshop=>pixelWorkshop;
    private Vector2 previousSize;
    private Rect previousSafe;
    public void Invalidate(){previousSize=Vector2.zero;Refresh();}
    private void OnEnable()
    {
        if(Application.isPlaying)tutorial=FindFirstObjectByType<FirstRunTutorialView>(FindObjectsInactive.Include);
        Canvas.willRenderCanvases+=Refresh;previousSize=Vector2.zero;roomReady=false;Refresh();
    }
    private void OnDisable()=>Canvas.willRenderCanvases-=Refresh;
    private void LateUpdate(){Refresh();if(approvedWorkshop)RefreshRoom();}
    public void Refresh()
    {
        if(design==null)return;var host=(RectTransform)transform;var size=host.rect.size;
        // The whole modal slides. Its local safe rectangle must not cancel that
        // translation by projecting the stationary screen back into the modal.
        var canvas=GetComponentInParent<Canvas>();
        Rect safe=approvedWorkshop&&canvas!=null?MenuViewport.ToLocal(host.rect,Screen.safeArea,canvas.rootCanvas.pixelRect.size):MenuViewport.SafeRect(host);
        if(tutorial!=null&&tutorial.FooterVisible)safe=FirstRunTutorialView.ReserveFooter(safe);
        if(size==previousSize&&safe==previousSafe)return;previousSize=size;previousSafe=safe;
        if(approvedWorkshop){RefreshApproved(safe);return;}
        if(workstation)
        {
            bool wide=safe.width>safe.height*1.2f;float width=wide?900:360;
            MenuViewport.Fit(design,MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.015f),new Vector2(width,wide?600:700));
            Pin("Header",0,wide?270:325,width-24,32);
            Pin("Title",-width*.5f+105,wide?270:325,175,23);
            Pin("Wallet",width*.5f-84,wide?270:325,100,20);
            Pin("Close",width*.5f-24,wide?270:325,20,24);
            Pin("Hint",wide?-170:0,wide?225:280,wide?500:320,30);
            var rows=design.GetComponentsInChildren<MetaUpgradeRow>(true);
            for(int i=0;i<rows.Length;i++)MenuViewport.Pin((RectTransform)rows[i].transform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(wide?-170:0,(wide?174:230)-i*56),new Vector2(wide?520:332,52));
            Pin("Status",wide?-170:0,wide?-155:-80,wide?500:320,24);
            MenuViewport.Pin(workstationStage,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(wide?260:0,wide?-140:-235),new Vector2(332,208));
            return;
        }
        MenuViewport.Fit(design,MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.02f),new(300,420));
    }
    private void RefreshApproved(Rect safe)
    {
        if(pixelWorkshop){RefreshPixelWorkshop(safe);return;}
        Rect area=MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.006f);
        bool wide=area.width>=area.height*.95f;
        float width=wide?Mathf.Clamp(area.width/area.height*600,720,1200):Mathf.Max(360,area.width/area.height*640);
        float height=wide?600:width*area.height/area.width;
        MenuViewport.Fit(design,area,new Vector2(width,height));
        float top=height*.5f;
        Place(header,0,top-30,width-8,44);Place(title,-width*.5f+95,top-30,174,32);
        Place(wallet,width*.5f-107,top-30,122,25);Place(close,width*.5f-23,top-30,23,28);
        int count=selectorBar.childCount;
        int columns=wide?count:Mathf.Min(4,count);
        int rows=Mathf.CeilToInt((float)count/columns);
        float selectorHeight=rows==1?80:108;
        Place(selectorBar,0,top-60-selectorHeight*.5f,wide?Mathf.Min(width-24,900):width-16,selectorHeight);
        float cardWidth=(selectorBar.rect.width-(columns-1)*4)/columns;
        float cardHeight=(selectorHeight-(rows-1)*4)/rows;
        for(int i=0;i<count;i++)
        {
            var card=selectorBar.GetChild(i) as RectTransform;
            Place(card,-selectorBar.rect.width*.5f+cardWidth*.5f+(i%columns)*(cardWidth+4),selectorHeight*.5f-cardHeight*.5f-(i/columns)*(cardHeight+4),cardWidth,cardHeight);
            card.localScale=Vector3.one;
            foreach(var text in card.GetComponentsInChildren<TMPro.TMP_Text>())
            {
                // Keep the existing selector content within the shorter two-row cards.
                var pos=text.rectTransform.anchoredPosition;
                pos.y=Mathf.Clamp(pos.y,-cardHeight*.5f+7,cardHeight*.5f-7);
                text.rectTransform.anchoredPosition=pos;
            }
            var icon=card.GetComponentInChildren<WorkshopStatIcon>();
            if(icon!=null){icon.rectTransform.sizeDelta=Vector2.one*(rows==1?30:20);icon.rectTransform.anchoredPosition=new Vector2(0,rows==1?12:10);}
        }
        if(wide)
        {
            float panelWidth=Mathf.Min(500,width*.47f),available=width-panelWidth-36;
            float stageWidth=Mathf.Min(available,420*941f/742);
            float stageHeight=stageWidth*742/941;
            Place(monitor,-width*.5f+panelWidth*.5f+14,-63,panelWidth,380);
            Place(workstationStage,width*.5f-available*.5f-8,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
        }
        else
        {
            float monitorStart=66+selectorHeight;
            float stageWidth=Mathf.Min(width,430,Mathf.Max(240,(height-monitorStart-210-9)*941/742));
            float stageHeight=stageWidth*742/941;
            float monitorTop=top-monitorStart,monitorBottom=-height*.5f+stageHeight+9;
            float monitorHeight=Mathf.Clamp(monitorTop-monitorBottom,210,270);
            Place(monitor,0,(monitorTop+monitorBottom)*.5f,width-20,monitorHeight);
            Place(workstationStage,0,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
        }
        Top("Upgrade Title",17,30);Top("Upgrade Level",49,17);Top("Divider",70,1);
        Top("Description",76,wide?50:25);
        var comparison=monitor.Find("Value Comparison") as RectTransform;
        float comparisonHeight=wide?105:45;
        MenuViewport.Pin(comparison,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,wide?160:86),new Vector2(monitor.rect.width-60,comparisonHeight));
        float box=(comparison.rect.width-36)*.5f;
        Place(comparison.Find("Current") as RectTransform,-comparison.rect.width*.5f+box*.5f,0,box,comparisonHeight);
        Place(comparison.Find("Next") as RectTransform,comparison.rect.width*.5f-box*.5f,0,box,comparisonHeight);
        foreach(string name in new[]{"Current","Next"})
        {
            var value=comparison.Find(name+"/Value").GetComponent<TMPro.TMP_Text>();
            value.rectTransform.anchoredPosition=new Vector2(0,wide?10:2);
            value.rectTransform.sizeDelta=new Vector2(-8,wide?64:27);
            value.fontSizeMax=wide?40:24;
        }
        Place(comparison.Find("Arrow") as RectTransform,0,0,30,34);
        MenuViewport.Pin(monitor.Find("Purchase") as RectTransform,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,wide?65:42),new Vector2(monitor.rect.width-48,wide?50:38));
        MenuViewport.Pin(monitor.Find("Status") as RectTransform,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,wide?29:15),new Vector2(monitor.rect.width-58,8));
        RefreshRoom();
    }
    private void RefreshPixelWorkshop(Rect safe)
    {
        Rect area=MenuViewport.Inset(safe,Mathf.Min(safe.width,safe.height)*.008f);
        bool wide=area.width>=area.height*.95f;
        float width=wide?Mathf.Clamp(area.width/area.height*600,720,1200):Mathf.Max(360,area.width/area.height*640);
        float height=wide?600:Mathf.Max(640,width*area.height/area.width);
        MenuViewport.Fit(design,area,new Vector2(width,height));
        float top=height*.5f;
        Place(header,0,top-25,width-8,42);
        Place(title,-width*.5f+103,top-25,176,32);
        Place(wallet,width*.5f-80,top-25,80,25);
        Place(close,width*.5f-24,top-25,28,30);
        var walletCoin=header.Find("Wallet Coin") as RectTransform;
        if(walletCoin!=null)Place(walletCoin,width*.5f-138,0,14,16);
        int count=selectorBar.childCount;
        int columns=wide?count:4,rows=Mathf.CeilToInt((float)count/columns);
        bool illustrated=illustratedRoom!=null;
        float barHeight=wide?94:illustrated?122:138;
        Place(selectorBar,0,top-54-barHeight*.5f,wide?Mathf.Min(width-24,1000):width-20,barHeight);
        float cardHeight=(barHeight-(rows-1)*6)/rows;
        for(int i=0;i<count;i++)
        {
            int row=i/columns,rowCount=Mathf.Min(columns,count-row*columns);
            float cardWidth=(selectorBar.rect.width-(rowCount-1)*6)/rowCount;
            var card=(RectTransform)selectorBar.GetChild(i);
            Place(card,-selectorBar.rect.width*.5f+cardWidth*.5f+(i%columns)*(cardWidth+6),barHeight*.5f-cardHeight*.5f-row*(cardHeight+6),cardWidth,cardHeight);
            card.localScale=Vector3.one;
            bool compact=illustrated&&!wide;
            Place(card.Find("Icon") as RectTransform,0,cardHeight*.5f-(wide?23:compact?12:15),wide?30:compact?20:22,wide?30:compact?20:22);
            Place(card.Find("Label") as RectTransform,0,wide?0:compact?1:3,cardWidth-10,wide?17:compact?11:13);
            Place(card.Find("Level") as RectTransform,0,wide?-18:-10,cardWidth-10,compact?10:13);
            Place(card.Find("Price") as RectTransform,0,-cardHeight*.5f+(compact?7:11),cardWidth-14,compact?12:14);
            var label=card.Find("Label").GetComponent<TMPro.TMP_Text>();label.fontSizeMax=wide?11:9;
            var button=card.GetComponent<Button>();
            button.navigation=new Navigation{mode=Navigation.Mode.Explicit,
                selectOnLeft=selectorBar.GetChild(Mathf.Max(0,i-1)).GetComponent<Button>(),
                selectOnRight=selectorBar.GetChild(Mathf.Min(count-1,i+1)).GetComponent<Button>(),
                selectOnUp=row>0?selectorBar.GetChild(Mathf.Min(i-columns,columns-1)).GetComponent<Button>():close.GetComponent<Button>(),
                selectOnDown=i+columns<count?selectorBar.GetChild(i+columns).GetComponent<Button>():monitor.Find("Purchase").GetComponent<Button>()};
        }
        if(wide)
        {
            float panelWidth=Mathf.Min(510,width*.49f),available=width-panelWidth-36;
            float stageWidth=Mathf.Min(available,390*941f/742),stageHeight=stageWidth*742/941;
            Place(monitor,-width*.5f+panelWidth*.5f+14,-65,panelWidth,350);
            Place(workstationStage,width*.5f-available*.5f-8,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
        }
        else
        {
            float monitorStart=illustrated?186:202;
            float monitorHeight=illustrated?Mathf.Clamp(height*.31f,200,230):Mathf.Clamp(height*.34f,220,250),monitorTop=top-monitorStart;
            Place(monitor,0,monitorTop-monitorHeight*.5f,width-20,monitorHeight);
            float stageWidth=Mathf.Min(width,430,Mathf.Max(180,(height-monitorStart-monitorHeight-(illustrated?8:4))*(illustrated?1/.90f:1)*941/742));
            float stageHeight=stageWidth*742/941;
            Place(workstationStage,0,-height*.5f+stageHeight*.5f,stageWidth,stageHeight);
        }
        Top("Upgrade Title",wide?18:illustrated?10:12,wide?32:illustrated?24:26);
        Top("Upgrade Level",wide?54:illustrated?35:40,illustrated&&!wide?14:16);Top("Divider",wide?80:illustrated?53:59,1);
        Top("Description",wide?90:illustrated?58:66,wide?36:illustrated?22:26);
        var comparison=(RectTransform)monitor.Find("Value Comparison");
        float comparisonHeight=wide?80:illustrated?44:48;
        MenuViewport.Pin(comparison,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,wide?166:illustrated?94:104),new Vector2(monitor.rect.width-52,comparisonHeight));
        float box=(comparison.rect.width-34)*.5f;
        foreach(string name in new[]{"Current","Next"})
        {
            var r=(RectTransform)comparison.Find(name);Place(r,(name=="Current"?-1:1)*(comparison.rect.width-box)*.5f,0,box,comparisonHeight);
            var caption=(RectTransform)r.Find("Caption");
            MenuViewport.Pin(caption,new Vector2(.5f,1),new Vector2(.5f,1),new Vector2(0,-3),new Vector2(box-12,12));
            var value=r.Find("Value").GetComponent<TMPro.TMP_Text>();
            MenuViewport.Pin(value.rectTransform,new Vector2(.5f,0),new Vector2(.5f,0),new Vector2(0,3),new Vector2(box-10,wide?54:29));
            value.fontSizeMax=wide?36:26;
        }
        Place(comparison.Find("Arrow") as RectTransform,0,0,28,30);
        Bottom("Benefit",wide?103:illustrated?58:67,wide?23:illustrated?14:16,40);
        Bottom("Purchase",wide?60:illustrated?32:37,wide?46:illustrated?32:34,36);
        Bottom("Purchase Hint",wide?25:illustrated?9:11,wide?14:illustrated?10:11,36);
        var super=design.Find("Super upgrades button") as RectTransform;
        if(super!=null)Place(super,-width*.5f+104,-height*.5f+23,190,36);
        RefreshRoom();
    }
    private void Bottom(string child,float y,float h,float padding)
    {
        var r=monitor.Find(child) as RectTransform;if(r==null)return;
        MenuViewport.Pin(r,new Vector2(.5f,0),new Vector2(.5f,.5f),new Vector2(0,y),new Vector2(monitor.rect.width-padding,h));
    }
    private void Top(string child,float top,float height)
    {
        var r=monitor.Find(child) as RectTransform;if(r==null)return;
        r.anchorMin=new Vector2(0,1);r.anchorMax=Vector2.one;r.pivot=new Vector2(.5f,1);
        r.anchoredPosition=new Vector2(0,-top);r.sizeDelta=new Vector2(-58,height);
    }
    private void RefreshRoom()
    {
        if(illustratedRoom!=null&&workstationStage!=null)
        {
            var illustrationRect=illustratedRoom.rectTransform;
            var lower=illustrationRect.InverseTransformPoint(workstationStage.TransformPoint(workstationStage.rect.min));
            var upper=illustrationRect.InverseTransformPoint(workstationStage.TransformPoint(workstationStage.rect.max));
            float imageWidth=upper.x-lower.x;
            var imagePlacement=new Rect(lower.x,lower.y,imageWidth,imageWidth*illustratedAspect);
            if(roomSurround!=null)roomSurround.SetPlacement(imagePlacement);
            illustratedRoom.SetRoomPlacement(imagePlacement,illustratedRegion);
            return;
        }
        if(room==null||room.texture==null||workstationStage==null)return;
        var background=room.rectTransform;Rect bounds=background.rect,stage=workstationStage.rect;
        var low=background.InverseTransformPoint(workstationStage.TransformPoint(stage.min));
        var high=background.InverseTransformPoint(workstationStage.TransformPoint(stage.max));
        float width=high.x-low.x;if(width<1||bounds.width<1||bounds.height<1){roomReady=false;return;}
        var placement=new Vector4(low.x,low.y,high.x,high.y);
        if(roomReady&&placement==previousPlacement&&bounds==previousRoomRect)return;
        roomReady=true;previousPlacement=placement;previousRoomRect=bounds;
        float roomHeight=width*1672/941;
        room.uvRect=new Rect((bounds.xMin-low.x)/width,(bounds.yMin-low.y)/roomHeight,bounds.width/width,bounds.height/roomHeight);
        if(floor==null||floor.texture==null)return;
        float floorHeight=Mathf.Max(0,low.y+width*247/941-bounds.yMin);
        var f=floor.rectTransform;f.anchorMin=Vector2.zero;f.anchorMax=new Vector2(1,0);f.pivot=new Vector2(.5f,0);f.anchoredPosition=Vector2.zero;f.sizeDelta=new Vector2(0,floorHeight);
        float scale=Mathf.Max(width/941,Mathf.Max(bounds.width/floor.texture.width,floorHeight/floor.texture.height));
        float u=bounds.width/(floor.texture.width*scale),v=floorHeight/(floor.texture.height*scale);
        floor.uvRect=new Rect((1-u)*.5f,1-v,u,v);floor.enabled=floorHeight>.01f;
    }
    private static void Place(RectTransform target,float x,float y,float w,float h)=>MenuViewport.Pin(target,Vector2.one*.5f,Vector2.one*.5f,new Vector2(x,y),new Vector2(w,h));
    private void Pin(string name,float x,float y,float w,float h)
        =>MenuViewport.Pin(design.Find(name) as RectTransform,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(x,y),new Vector2(w,h));
}
