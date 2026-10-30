using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class HubScanSlotState : MaskableGraphic
{
    [SerializeField] private TMP_Text priceLabel;
    [SerializeField] private bool locked,next;
    public bool Locked=>locked;
    public void Show(bool isLocked,bool isNext,int price)
    {
        if(locked!=isLocked||next!=isNext){locked=isLocked;next=isNext;SetVerticesDirty();}
        if(priceLabel!=null)
        {
            priceLabel.gameObject.SetActive(isLocked);priceLabel.text=price+" МОНЕТ";
            priceLabel.color=isNext?new Color32(255,193,54,255):new Color32(130,156,174,255);
        }
    }
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();if(!locked)return;
        var r=rectTransform.rect;float unit=Mathf.Min(r.width/32,r.height/28);
        Vector2 c=r.center+Vector2.up*(r.height*.12f);
        Color tint=next?new Color32(255,193,54,255):new Color32(102,140,163,255);
        Box(vh,c,new Vector2(-8,-5)*unit,new Vector2(16,12)*unit,new Color32(3,11,22,255));
        Box(vh,c,new Vector2(-7,-4)*unit,new Vector2(14,10)*unit,tint);
        Box(vh,c,new Vector2(-6,6)*unit,new Vector2(3,7)*unit,tint);
        Box(vh,c,new Vector2(3,6)*unit,new Vector2(3,7)*unit,tint);
        Box(vh,c,new Vector2(-3,11)*unit,new Vector2(6,3)*unit,tint);
        Box(vh,c,new Vector2(-1,-2)*unit,new Vector2(2,5)*unit,new Color32(3,11,22,255));
    }
    private static void Box(VertexHelper vh,Vector2 center,Vector2 p,Vector2 size,Color tint)
    {
        p+=center;int i=vh.currentVertCount;
        vh.AddVert(p,tint,Vector2.zero);vh.AddVert(p+Vector2.up*size.y,tint,Vector2.zero);
        vh.AddVert(p+size,tint,Vector2.zero);vh.AddVert(p+Vector2.right*size.x,tint,Vector2.zero);
        vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
    }
}
