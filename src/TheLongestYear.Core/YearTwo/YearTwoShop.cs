using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>
/// What the JP shop sells in Year 2. Every Year 2 loop starts from a farm that already lived a year, so
/// the keeps and start-with rows that rebuild a year 1 farm are left out. Rows that work during play stay,
/// and so do the two kinds of keep a Year 2 season asks for: hearts and skill levels (grandpa's candles).
/// </summary>
public static class YearTwoShop
{
    private static readonly string[] SkillKeepPrefixes =
        { "keep_farming_level_", "keep_fishing_level_", "keep_foraging_level_", "keep_mining_level_", "keep_combat_level_" };

    private static readonly string[] YearOnePrefixes =
        { "keep_", "start_", "starter_gold_", "backpack_", UpgradeCatalog.HerdBookPrefix };

    private static readonly HashSet<string> YearOneRows = new(StringComparer.Ordinal)
        { AnimalPowers.KeepHorse, AnimalPowers.HorseFlute };

    /// <summary>False for a row this farm's shop leaves out. Always true outside Year 2.</summary>
    public static bool Sells(UpgradeDefinition row, MetaState state)
    {
        if (!state.Year2Started) return true;
        if (row.Category is UpgradeCategory.Gifts or UpgradeCategory.AfterWin) return false;
        if (row.Id.StartsWith(HeartKeeps.IdPrefix, StringComparison.Ordinal) || StartsWithAny(row.Id, SkillKeepPrefixes)) return true;
        return !StartsWithAny(row.Id, YearOnePrefixes) && !YearOneRows.Contains(row.Id);
    }

    private static bool StartsWithAny(string id, string[] prefixes)
        => prefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal));
}
