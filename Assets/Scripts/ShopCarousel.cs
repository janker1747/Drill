using UnityEngine;
using UnityEngine.UI;

public sealed class ShopCarousel:MonoBehaviour
{
    [SerializeField] private RockShopView shop;
    [SerializeField] private Button previous,next;
    private void Awake(){previous.onClick.AddListener(Previous);next.onClick.AddListener(Next);}
    private void Previous()=>shop.SelectAdjacent(-1);
    private void Next()=>shop.SelectAdjacent(1);
}
