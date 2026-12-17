using UnityEngine;

[CreateAssetMenu(menuName="Drill/Scan Slot Progression",fileName="Scan Slot Progression")]
public sealed class ScanSlotCatalog : ScriptableObject
{
    [SerializeField] private int[] prices={0,250,500,1000};
    public int Price(int index)=>index<=0?0:index>=RockProgression.MaxOptionalRocks?int.MaxValue:
        prices!=null&&index<prices.Length?Mathf.Max(1,prices[index]):DefaultPrice(index);
    public static int DefaultPrice(int index)=>index==1?250:index==2?500:index==3?1000:0;
}
