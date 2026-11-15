using UnityEngine;

/// <summary>Stable existing item numbers; shared by shop data, gameplay and mounted art.</summary>
public static class PassiveModuleCatalog
{
    public const int AntennaNumber=41;
    public static readonly int[] Numbers={18,5,23,10,15,28,16,36,17,14,41};
    public static readonly int[] Prices={0,140,200,0,180,240,180,220,220,0,320};
    public static readonly string[] Names={"Фонарь исследователя","Топливная капсула","Дополнительный двигатель","Система охлаждения","Силовой проводник","Ремонтная кассета","Сканер пород","Плата стабилизации","Манипуляторы-сборщики","Усиленная подвеска","Антенна-глушитель"};
    public static readonly string[] English={"Explorer Searchlight","Fuel Capsule","Auxiliary Engine","Cooling System","Power Conduit","Repair Cassette","Ore Scanner","Stabilization Board","Collector Arms","Reinforced Suspension","Signal Jammer"};
    public static int Index(int number)=>System.Array.IndexOf(Numbers,number);
    public static bool Contains(int number)=>Index(number)>=0;
    public static bool IsStarter(int number)=>number==18||number==10||number==14;
    public static ItemRankSettings Rank(int index,int rank)
    {
        int i=Mathf.Clamp(rank-1,0,2);
        switch(index)
        {
            case 0:return new(new[]{.1f,.2f,.3f}[i]);
            case 1:return new(.2f+.1f*i,auxiliary:-.05f);
            case 2:return new(.25f+.1f*i,auxiliary:.1f);
            case 3:return new(new[]{.08f,.15f,.22f}[i]);
            case 4:return new(new[]{5,8,12}[i]);
            case 5:return new(1,every:20-4*i);
            case 6:return new(new[]{.2f,.35f,.5f}[i]);
            case 7:return new(new[]{.25f,.4f,.6f}[i],auxiliary:-.1f);
            case 8:return new(.2f+.1f*i,auxiliary:-.1f);
            case 10:return new(1);
            default:return new(new[]{.15f,.25f,.35f}[i]);
        }
    }
}
