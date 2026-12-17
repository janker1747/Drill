using UnityEngine;
using UnityEngine.UI;

public sealed class ShopCarousel:MonoBehaviour
{
    [SerializeField] private RockShopView shop;
    [SerializeField] private Button previous,next;
    private void Awake()
    {
        previous.onClick.AddListener(Previous);
        next.onClick.AddListener(Next);
        var left=previous.colors;left.disabledColor=new Color(1,1,1,.35f);previous.colors=left;
        var right=next.colors;right.disabledColor=new Color(1,1,1,.35f);next.colors=right;
    }
    public void Refresh()
    {
        previous.interactable=shop.CanSelectAdjacent(-1);
        next.interactable=shop.CanSelectAdjacent(1);
    }
    private void Previous()=>shop.SelectAdjacent(-1);
    private void Next()=>shop.SelectAdjacent(1);
}
