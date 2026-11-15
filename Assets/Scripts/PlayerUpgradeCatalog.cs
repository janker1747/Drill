using System;
using UnityEngine;

public enum PlayerUpgradeStat { Moves, Damage, Health, Speed, Recovery, BonusSlots, AttachmentSlots }

[CreateAssetMenu(menuName="Drill/Player Upgrade Catalog",fileName="Player Upgrade Catalog")]
public sealed class PlayerUpgradeCatalog : ScriptableObject
{
    [Serializable] public sealed class Entry
    {
        public PlayerUpgradeStat stat;
        public string title;
        [TextArea] public string description;
        public Sprite icon;
        [Min(.001f)] public float step=1;
        [Min(1)] public int maxLevels=10;
        [Min(0)] public int firstPrice=25,priceIncrease=15;
        public string Id=>stat.ToString();
        public bool IsAtLevelLimit(int level)=>level>=int.MaxValue || (stat!=PlayerUpgradeStat.Moves && level>=maxLevels);
        public long Price(int level)=>Math.Max(0,(long)firstPrice+(long)Math.Max(0,priceIncrease)*Math.Max(0,level));
    }
    [SerializeField] private Entry[] entries=Array.Empty<Entry>();
    public int Count=>entries?.Length??0;
    public Entry Get(int i)=>i>=0&&i<Count?entries[i]:null;
    public Entry Find(PlayerUpgradeStat stat)
    {for(int i=0;i<Count;i++)if(entries[i]!=null&&entries[i].stat==stat)return entries[i];return null;}
}
