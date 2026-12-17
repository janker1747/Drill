using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Passive rows of bonus and attachment sockets.</summary>
public sealed class RunLoadoutHud : MonoBehaviour
{
    private sealed class Socket
    {
        public HubPanelGraphic Frame;
        public Image Icon;
        public TMP_Text Rank,Status;
        public RunItemSlot Item;
        public int DisplayedStatus=int.MinValue;
        public float Flash;
    }
    private readonly Socket[] sockets=new Socket[RunItemInventory.Capacity];
    private readonly Vector3[] corners=new Vector3[4];
    private RunItemController items;
    private RectTransform root,host;
    private MobileArrowControls controls;
    private RectTransform experience;
    private static readonly Color Cyan=new Color32(129,215,229,255);
    private static readonly Color Amber=new Color32(239,188,103,255);

    public void Initialize(RunItemController owner,RectTransform canvas,TMP_FontAsset font)
    {
        items=owner;host=canvas;root=(RectTransform)transform;
        controls=FindFirstObjectByType<MobileArrowControls>(FindObjectsInactive.Include);
        experience=FindFirstObjectByType<UIPlayer>(FindObjectsInactive.Include)?.TutorialLevelTarget;
        for(int i=0;i<sockets.Length;i++)
        {
            bool mount=i>=5;
            var rect=CreateRect("Socket "+i,root,new Vector2(-100+(i%5)*50,mount?-24:24),new Vector2(44,43));
            var frame=rect.gameObject.AddComponent<HubPanelGraphic>();
            frame.Style=HubPanelGraphic.PanelStyle.Inset;frame.raycastTarget=false;
            var image=CreateRect("Icon",rect,new Vector2(0,3),new Vector2(36,34)).gameObject.AddComponent<Image>();
            image.preserveAspect=true;image.raycastTarget=false;
            var rank=Text("Rank",font,new Vector2(-11,-15),new Vector2(21,10),8,mount?Amber:Cyan,rect);
            var status=Text("State",font,new Vector2(8,-15),new Vector2(25,10),8,Color.white,rect);
            sockets[i]=new Socket{Frame=frame,Icon=image,Rank=rank,Status=status};
        }
        items.ItemActivated+=Activated;
        items.ItemTaken+=Activated;
        Refresh();
    }
    private void OnDestroy()
    {
        if(items==null)return;
        items.ItemActivated-=Activated;items.ItemTaken-=Activated;
    }
    private void Activated(int number)
    {
        if(items.IsStatAttachment(number))return;
        foreach(var socket in sockets)if(socket.Item!=null&&socket.Item.Number==number)socket.Flash=.55f;
    }
    public void Refresh()
    {
        int bonuses=0,mounts=0;
        foreach(var socket in sockets){socket.Item=null;socket.DisplayedStatus=int.MinValue;}
        for(int i=0;i<items.Inventory.Count;i++)
        {
            var item=items.Inventory.Get(i);
            int slot=PassiveModuleCatalog.Contains(item.Number)?5+mounts++:bonuses++;
            sockets[slot].Item=item;
        }
        for(int i=0;i<sockets.Length;i++)
        {
            var socket=sockets[i];
            bool unlocked=i%5<(i<5?items.Inventory.BonusCapacity:items.Inventory.AttachmentCapacity);
            bool filled=socket.Item!=null;
            socket.Frame.SetPopulated(filled);
            socket.Icon.enabled=filled;
            socket.Icon.sprite=filled?socket.Item.Definition.Icon:null;
            socket.Rank.text=filled?RunItemView.RankLabel(socket.Item.Definition,socket.Item.Rank):"";
            socket.Status.text=unlocked?"":(DrillLanguage.IsEnglish?"LOCK":"ЗАКР.");
            socket.Status.color=unlocked?Color.white:new Color32(104,126,142,255);
            socket.Frame.color=unlocked?Color.white:new Color(1,1,1,.32f);
        }
    }
    private void LateUpdate()
    {
        if(items==null)return;
        Layout();
        foreach(var socket in sockets)
        {
            var item=socket.Item;
            if(item==null)continue;
            socket.Flash=Mathf.Max(0,socket.Flash-Time.unscaledDeltaTime);
            socket.Icon.color=Color.Lerp(new Color(.85f,.91f,.94f,1),Color.white,socket.Flash/.55f);
            int status=item.Used?-1:item.Cooldown>0?Mathf.CeilToInt(item.Cooldown):item.Settings.every>0?1000+item.Counter:0;
            if(status==socket.DisplayedStatus)continue;
            socket.DisplayedStatus=status;
            socket.Status.text=status<0?"×":status>=1000?item.Counter+"/"+item.Settings.every:status>0?status.ToString():"";
        }
    }
    private void Layout()
    {
        var safe=GameplayHudLayout.FooterArea(host);
        var designSize=GameplayHudLayout.LoadoutSize;
        float scale=GameplayHudLayout.FooterHeight(safe)/designSize.y;
        Vector2 bottomLeft=safe.min;
        if(experience!=null&&experience.gameObject.activeInHierarchy)
        {
            experience.GetWorldCorners(corners);
            var low=host.InverseTransformPoint(corners[0]);
            float availableWidth=Mathf.Max(0,low.x-bottomLeft.x-8);
            scale=Mathf.Min(scale,availableWidth/designSize.x);
        }
        for(int i=0;i<20&&controls!=null&&controls.OverlapsControls(host,new Rect(bottomLeft,designSize*scale));i++)
            scale*=.94f;
        MenuViewport.Pin(root,Vector2.one*.5f,Vector2.zero,bottomLeft,designSize);
        root.localScale=Vector3.one*scale;
    }
    private static RectTransform CreateRect(string name,Transform parent,Vector2 position,Vector2 size)
    {
        var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent,false);
        MenuViewport.Pin(rect,Vector2.one*.5f,Vector2.one*.5f,position,size);
        return rect;
    }
    private TMP_Text Text(string name,TMP_FontAsset font,Vector2 position,Vector2 size,float fontSize,Color color,Transform parent=null)
    {
        var rect=CreateRect(name,parent!=null?parent:root,position,size);
        var text=rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font=font;text.fontSize=fontSize;text.color=color;
        text.alignment=TextAlignmentOptions.Center;text.raycastTarget=false;
        return text;
    }
}
