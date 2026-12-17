using System;
using System.Collections.Generic;

// Run inventory contains only stable IDs, variant indices and integer counters, never sprites.
public sealed class RunRockInventory
{
    public readonly struct Entry
    {
        public readonly int TypeId, VariantIndex;
        public readonly long Count, Coins;
        public Entry(int typeId, int variantIndex, long count, long coins = 0) { TypeId = typeId; VariantIndex = variantIndex; Count = count; Coins = coins; }
    }
    private readonly Entry[] entries;
    private readonly Dictionary<int, int> offsets = new();
    private readonly Dictionary<int, int> variants = new();
    public long RunNumber { get; }
    public long Coins { get; private set; }
    public long BonusCoins {get;private set;}
    public long RockCoins=>Coins-BonusCoins;
    public long TotalRocks { get; private set; }
    public bool Frozen { get; private set; }
    public int EntryCount => entries.Length;
    public Entry Get(int index) => entries[index];

    public RunRockInventory(RockCatalog catalog, long runNumber = 0)
    {
        RunNumber = runNumber;
        int count = 0;
        for (int i = 0; i < catalog.Count; i++)
        {
            var type = catalog.Get(i);
            if (type == null || type.Kind != RockTypeDefinition.BlockKind.Rock || offsets.ContainsKey(type.TypeId)) continue;
            offsets.Add(type.TypeId, count); variants.Add(type.TypeId, type.VariantCount);
            count += type.VariantCount;
        }
        entries = new Entry[count];
        foreach (var pair in offsets)
            for (int variant = 0; variant < variants[pair.Key]; variant++)
                entries[pair.Value + variant] = new Entry(pair.Key, variant, 0);
    }

    public bool Record(int typeId, int variant, int value)
    {
        if (Frozen || !offsets.TryGetValue(typeId, out int offset) || variant < 0 || variant >= variants[typeId]) return false;
        int index = offset + variant;
        Entry old = entries[index];
        if (old.Count == long.MaxValue || TotalRocks == long.MaxValue) return false;
        TotalRocks++;
        int coins = Math.Max(0, Math.Min(5, value));
        entries[index] = new Entry(typeId, variant, old.Count + 1, old.Coins > long.MaxValue - coins ? long.MaxValue : old.Coins + coins);
        Coins = Coins > long.MaxValue - coins ? long.MaxValue : Coins + coins;
        return true;
    }
    public void Freeze() => Frozen = true;
    public bool AddBonus(long amount)
    {
        if(Frozen||amount<=0)return false;
        long add=Math.Min(amount,long.MaxValue-Coins);Coins+=add;BonusCoins+=add;return add>0;
    }
}
