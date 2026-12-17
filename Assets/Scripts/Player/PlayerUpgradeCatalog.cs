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
        public string Id=>stat.ToString();
        public bool IsAtLevelLimit(int level) => level >= maxLevels;
    }

    public static long DepthTokenPrice(int currentLevel)
    {
        if (currentLevel <= 0) return 1;
        return currentLevel < 3 ? 2 : 3;
    }

    [SerializeField] private Entry[] entries=Array.Empty<Entry>();
    public int Count=>entries?.Length??0;
    public Entry Get(int i)=>i>=0&&i<Count?entries[i]:null;
    public Entry Find(PlayerUpgradeStat stat)
    {for(int i=0;i<Count;i++)if(entries[i]!=null&&entries[i].stat==stat)return entries[i];return null;}
}
