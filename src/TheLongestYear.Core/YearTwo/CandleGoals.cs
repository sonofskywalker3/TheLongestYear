using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>What grandpa's candle is judged on: farmer level and hearts across the town.</summary>
public readonly record struct CandleTotals(int FarmerLevel, int Hearts);

/// <summary>
/// Grandpa's part of a Year 2 season (Jeff, 2026-12-22): one point per farmer level and one per heart,
/// everything counted whether brought in from Year 1 or earned since, and a quarter more of EACH due by
/// every season's last night. A villager counts up to the hearts that can be kept with them (8 for one
/// who can be dated, 10 for anyone else). Every villager in the player's game raises the total, so a
/// mod that adds villagers asks for more hearts and never makes a candle easier.
/// </summary>
public static class CandleGoals
{
    public const int FullFarmerLevel = 25;
    private const int SeasonsPerYear = 4;

    /// <summary>Every heart that counts, for the villagers of the loaded game.</summary>
    public static int FullHearts(IEnumerable<VillagerInfo> villagers)
        => Counted(villagers).Sum(Cap);

    /// <summary>The hearts held now, each villager only up to what counts.</summary>
    /// <param name="points">Friendship points by villager name; a villager not met yet is absent.</param>
    public static int HeartsHeld(IEnumerable<VillagerInfo> villagers, IReadOnlyDictionary<string, int> points)
        => Counted(villagers).Sum(v => points.TryGetValue(v.Name, out int held) ? Math.Min(HeartKeeps.Hearts(held), Cap(v)) : 0);

    /// <summary>Both marks due by the last night of <paramref name="season"/>, rounded up.</summary>
    public static CandleTotals Due(Season season, int fullHearts)
        => new(Share(FullFarmerLevel, season), Share(fullHearts, season));

    public static bool Met(CandleTotals held, CandleTotals due)
        => held.FarmerLevel >= due.FarmerLevel && held.Hearts >= due.Hearts;

    private static int Share(int full, Season season)
        => (full * ((int)season + 1) + SeasonsPerYear - 1) / SeasonsPerYear;

    private static int Cap(VillagerInfo villager)
        => villager.CanDate ? HeartKeeps.MaxHeartsDateable : HeartKeeps.MaxHeartsOther;

    private static IEnumerable<VillagerInfo> Counted(IEnumerable<VillagerInfo> villagers)
        => villagers.Where(v => !string.IsNullOrWhiteSpace(v.Name)).DistinctBy(v => v.Name);
}
