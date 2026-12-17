public static class EnglishItemDescriptions
{
    public static string Format(int n, ItemRankSettings r, string a, string e, string c, string d, string percent, string restored)
    {
        switch (n)
        {
            case 41:return "On pickup, removes one random owned Roller bonus entirely.\nStacks in one slot; each pickup adds an antenna tine. Offered only while Roller owns a bonus.\nMedium rarity.";
            case 1: return "Drill damage: +"+a+".";
            case 2: return "With 2 moves or fewer before attacking, your drill deals "+a+" extra damage.";
            case 3: return "The first drill hit against an undamaged rock deals "+a+" extra damage.";
            case 4: return "If a rock survives the first hit, the drill automatically strikes it again after the rebound. This costs no move."+(r.amount>0?" Repeat damage: +"+a+".":"")+"\nOnce per rock.";
            case 5: return "Maximum moves: +"+percent+"%.\n"+RunItemDescriptions.Penalty("Movement speed: −5%.")+" Added capacity is filled immediately.";
            case 6: return "After a drill hit, the rock takes "+a+" extra damage after "+d+" s. Pending hits do not stack.";
            case 7: return "Break an undamaged rock in one hit to deal "+a+" damage to the next rock in the attack direction.";
            case 8: return "When you spend your last move, immediately recover "+a+" move. Cooldown: "+c+" s.";
            case 9: return "Every "+e+" paid steps restores "+a+" move. Dashes, free steps and rebounds do not count.";
            case 10: return "Move recovery time is reduced by "+percent+"%.";
            case 11: return "Every "+e+" drill hits, the drill deals "+a+" extra damage. The rock need not break.";
            case 12: return "A critical drill hit restores "+a+" move. Cooldown: "+c+" s. Critical hits deal double damage.";
            case 13: return "Maximum health: +"+a+".\nImmediately restores "+restored+" health.";
            case 14: return "Rebound after a failed break is "+percent+"% shorter. You still return to your previous cell.";
            case 15: return "Critical hit chance: +"+a+" percentage points. Critical hits deal double damage.";
            case 16: return "Selected optional rocks have "+percent+"% more spawn weight in new areas. Unselected rocks remain excluded.";
            case 17: return "Coins from rocks broken by the drill: +"+percent+"%.\n"+RunItemDescriptions.Penalty("Movement speed: −10%.")+" Fractions accumulate; also works on 5-coin rocks.";
            case 18: return "XP from rocks broken by the drill: +"+percent+"%.\nFractions accumulate. Secondary damage gains no bonus.";
            case 19: return "For every "+e+" rocks broken by the drill, gain "+a+" extra experience. Gray rocks count too.";
            case 20: return "Each new 100 m depth milestone awards "+a+" coins. Only milestones reached after acquiring this item count.";
            case 21: return "For every "+e+" rocks broken by the drill, the last one explodes, dealing "+a+" damage to four adjacent rocks.";
            case 22: return "Critical drill hits deal "+a+" damage to the two rocks beside the target. Critical hits deal double damage.";
            case 23: return "Move between cells "+percent+"% faster.\n"+RunItemDescriptions.Penalty("Each move takes 10% longer to recover.");
            case 24: return "Taking damage grants "+a+" free steps, even with no moves left. Cooldown: "+c+" s. Free steps do not stack.";
            case 25: return "The first drill hit during each dash deals "+a+" extra damage. Works with pilot dash panels.";
            case 26: return "Once per run, survive a lethal hit with 1 health and "+d+" s of invulnerability.";
            case 27: return "Taking damage deals "+a+" damage to the four adjacent rocks. Cooldown: "+c+" s.";
            case 28: return "For every "+e+" rocks broken by the drill, restore "+a+" health, up to your maximum.";
            case 29: return "Hold 2 shield charges instead of 1. Shields expire after 6 s; shield rocks refresh the timer."+(r.duration>0?"\nAfter a shield hit: "+d+" s invulnerability.":"\nEach charge blocks one hit.");
            case 30: return "When a shield blocks a hit, move "+percent+"% faster for "+d+" s. Cooldown: "+c+" s.";
            case 31: return "Explosions, drill jets and fragments deal "+a+" extra damage. Drill damage is unchanged.";
            case 32: return "Your explosions also hit the four diagonal rocks for "+a+" damage each.";
            case 33: return "Rocks surviving your explosion take "+a+" more damage after "+d+" s. Cooldown: "+c+" s. The repeat cannot trigger an explosion.";
            case 34: return "After your explosion, move "+percent+"% faster for "+d+" s. Cooldown: "+c+" s.";
            case 35: return "For every "+e+" rocks broken by the drill, fire a jet that deals "+a+" damage to the next 3 cells.";
            case 36: return "Rock speed boosts, shields and coin combos last "+percent+"% longer.\n"+RunItemDescriptions.Penalty("Maximum moves: −10%.")+" Super upgrades are unaffected.";
            case 37: return "Luck and bonus-coin effects gain "+a+" extra use. Loose rocks also grant "+a+" additional free steps.";
            case 38: return "For every "+e+" special-effect rocks broken by the drill, restore "+a+" move. Basic rocks do not count.";
            case 39: return "With shields full, breaking a shield rock grants +"+a+" XP and refreshes the 6 s shield timer.";
            case 40: return "After breaking "+e+" special-effect rocks, the next gray rock repeats the last positive effect. One charge maximum; coin combos cannot be copied.";
            default: return "";
        }
    }
}
