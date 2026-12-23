namespace TheLongestYear.Core.YearTwo;

/// <summary>
/// The places Joja wants, one a season: the island farm, the pirate cove, the volcano and the Skull Cavern.
/// A site can only be stopped in its own season, and once stopped it stays stopped until the rewind.
/// </summary>
public static class Sites
{
    public const Season Farm = Season.Spring, Cove = Season.Summer, Volcano = Season.Fall, Cavern = Season.Winter;

    /// <summary>Taro growing on the island farm that leaves Joja no room there.</summary>
    public const int TaroDue = 50;

    /// <summary>The hour the cove floods on the day the mermaid is freed.</summary>
    public const int FloodTime = 1800;

    /// <summary>Iridium nodes in the deposit on the Skull Cavern's floor 100.</summary>
    public const int DepositNodes = 9;
    public const int DepositFloor = 100;

    public static bool Open(RunState run, Season site) => run.Season == site && !run.StoppedSites.Contains(site);

    /// <returns>False when it is not this season's site, or it was stopped before.</returns>
    public static bool Stop(RunState run, Season site)
    {
        if (!Open(run, site)) return false;
        run.StoppedSites.Add(site);
        return true;
    }

    /// <summary>The mermaid is free and the tide is in: the cave stays under water for the rest of the loop.</summary>
    public static bool CoveFlooded(RunState run, int today, int time)
        => run.MermaidFreedDay >= 0 && (today > run.MermaidFreedDay || time >= FloodTime);

    /// <summary>What is left of the deposit after a look at the floor. It never grows back.</summary>
    /// <returns>True when the last of it is gone.</returns>
    public static bool DepositSeen(RunState run, int standing)
    {
        if (standing < run.DepositLeft) run.DepositLeft = standing;
        return run.DepositLeft == 0;
    }
}
