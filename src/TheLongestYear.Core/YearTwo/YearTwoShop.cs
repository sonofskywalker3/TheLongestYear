using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>
/// What the JP shop sells in Year 2. Every Year 2 loop starts from a farm that already lived a year, so
/// the keeps and start-with rows that rebuild a year 1 farm are left out. Rows that work during play stay,
/// and so do the keeps a Year 2 season asks for: hearts, skill levels (grandpa's candles), Skull Cavern depth and ways in.
/// </summary>
public static class YearTwoShop
{
    private static readonly string[] SkillKeepPrefixes =
        { "keep_farming_level_", "keep_fishing_level_", "keep_foraging_level_", "keep_mining_level_", "keep_combat_level_" };

    private static readonly string[] YearOnePrefixes =
        { "keep_", "start_", "starter_gold_", "backpack_", UpgradeCatalog.HerdBookPrefix,
          // The cart shows everything it has in year 2.
          "cart_slot_" };

    private static readonly HashSet<string> YearOneRows = new(StringComparer.Ordinal)
    {
        AnimalPowers.KeepHorse, AnimalPowers.HorseFlute,
        // Its seeds are on Pierre's shelf in year 2 anyway.
        "pierre_year2_seeds",
    };

    /// <summary>False for a row this farm's shop leaves out. Outside Year 2 only its own rows are.</summary>
    public static bool Sells(UpgradeDefinition row, MetaState state)
    {
        if (WayKeeps.Is(row.Id)) return WayKeeps.Sells(row.Id, state);
        if (Descent.IsKeep(row.Id) || YearTwoPowers.Is(row.Id)) return state.Year2Started;
        if (!state.Year2Started) return true;
        if (row.Category is UpgradeCategory.Gifts or UpgradeCategory.AfterWin) return false;
        if (row.Id.StartsWith(HeartKeeps.IdPrefix, StringComparison.Ordinal) || StartsWithAny(row.Id, SkillKeepPrefixes)) return true;
        return !StartsWithAny(row.Id, YearOnePrefixes) && !YearOneRows.Contains(row.Id);
    }

    /// <summary>Whether the row this one follows is bought. A row Year 2 does not sell is not asked for:
    /// Swift Horse follows Keep Horse, and could never be bought.</summary>
    public static bool HasPrerequisite(UpgradeDefinition row, MetaState state)
        => row.PrerequisiteId == null || state.HasUpgrade(row.PrerequisiteId)
           || (UpgradeCatalog.TryGet(row.PrerequisiteId) is { } before && !Sells(before, state));

    private static bool StartsWithAny(string id, string[] prefixes)
        => prefixes.Any(p => id.StartsWith(p, StringComparison.Ordinal));
}
