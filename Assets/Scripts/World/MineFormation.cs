/// The dock and the streamer read the same run number. No reroll on a menu refresh.
public enum MineFormation { CrystalVeins, SoftSeams, BoulderPockets }

public static class MineForecast
{
    public static MineFormation ForRun(long runNumber)
    {
        return runNumber <= 0 ? MineFormation.CrystalVeins : (MineFormation)((runNumber - 1) % 3);
    }

    public static int RockId(MineFormation formation) => formation switch
    {
        MineFormation.CrystalVeins => 2,
        MineFormation.SoftSeams => 1,
        _ => 3
    };

    public static string Title(MineFormation formation) => formation switch
    {
        MineFormation.CrystalVeins => DrillLanguage.Choose("ЖИЛЫ ОПЫТНЯКА", "XP VEINS"),
        MineFormation.SoftSeams => DrillLanguage.Choose("МЯГКИЕ ПЛАСТЫ", "SOFT SEAMS"),
        _ => DrillLanguage.Choose("ГНЁЗДА КРЕПНЯКА", "TOUGH ROCK POCKETS")
    };
}
