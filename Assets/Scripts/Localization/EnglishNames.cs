public static class EnglishNames
{
    private static readonly string[] Items = {
        "", "Hardened Pick", "Last Chance Pick", "Impact Tip", "Hydraulic Strike", "Relief Shovel",
        "Thermal Cutter", "Boring Auger", "Emergency Lamp", "Flywheel", "Heat Sink", "Steel Core",
        "Return Matrix", "Stone Plating", "Gravel Damper", "Steel Ingot", "Ore Scanner", "Coin Collector",
        "Sifter", "Experience Shards", "Golden Seal", "Detonator Crystal", "Shrapnel Fan", "Froststone",
        "Impulse Shards", "Inertia Block", "White Charm", "Shard Armor", "Repair Powder", "Shield Buffer",
        "White Ingot", "Powder Heart", "Blast Shards", "Repeat Charge", "Hot Nuggets", "Heat Ingot",
        "Green Catalyst", "Reactive Shards", "Nutrient Mix", "Stabilizer Shards", "Catalyst Ingot"
    };

    public static string Item(int id) => PassiveModuleCatalog.Contains(id)?PassiveModuleCatalog.English[PassiveModuleCatalog.Index(id)]:id > 0 && id < Items.Length ? Items[id] : "Artifact";

    public static string Rock(int id, string fallback)
    {
        switch (id)
        {
            case 1:return "Gray Rock"; case 2:return "XP Rock"; case 3:return "Tough Rock";
            case 7:return "Move Stone"; case 8:return "Puddle Stone"; case 9:return "Clay Rock";
            case 10:return "Charge Stone"; case 11:return "Impact Stone"; case 12:return "Shield Stone";
            case 13:return "Nitro Granite"; case 14:return "Lucky Stone"; case 15:return "Drill Basalt";
            case 16:return "Blast Basalt"; case 17:return "Rich Rock"; case 18:return "Free-Step Stone";
            case 19:return "Scream Quartz"; case 20:return "Beacon Stone"; case 21:return "Longstone";
            default:return string.IsNullOrEmpty(fallback) ? "Rock" : fallback;
        }
    }

    public static string RockDescription(int id, string fallback)
    {
        switch (id)
        {
            case 1:return "A common rock.";
            case 2:return "Grants 1 base experience.";
            case 3:return "A tough rock with 5 health, worth 5 coins. Available from the first run.";
            case 7:return "Restores 1 move, up to your maximum.";
            case 8:return "Leaves a puddle for 10 s. The pursuer is stopped for 3 s on contact. Each puddle triggers once.";
            case 9:return "Breaks after two damaging hits, regardless of damage.";
            case 10:return "Adds one charge to a 6 s coin combo. Payout is 1/3/6/10… coins for 1/2/3/4 charges. The combo also pays out on death.";
            case 11:return "Your next hit on a rock deals 10 damage. Empty cells do not consume the charge.";
            case 12:return "Grants a shield for 6 s. Another shield stone refreshes the timer. Blocks one hit, or two with Shield Buffer.";
            case 13:return "Move 30% faster for 3 seconds. Move recovery is unchanged.";
            case 14:return "The next 5 broken rocks grant 1 extra base XP each.";
            case 15:return "Deals 2 damage to the next 3 rocks in the direction of the hit.";
            case 16:return "Deals 2 damage to the four adjacent rocks. Does not hurt the player.";
            case 17:return "The next 5 rocks grant 1 extra coin each, up to 5 per rock.";
            case 18:return "Grants 2 free normal steps, even with no moves left.";
            case 19:return "Stops the pursuer for 1 second, even off-screen. Stop durations do not stack.";
            case 20:return "Grants 5 base experience.";
            case 21:return "Extends speed boosts by 2 s and XP, coin and free-step bonuses by one use. Does not extend shields or coin combos.";
            default:return fallback;
        }
    }
}
