using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Keeps the shrine will not sell while the farmer owes on a loan (Ridgeside Village's, read through
/// <see cref="HasUnpaidLoan"/>). Jeff, 2026-11-28: borrowed gold may be spent inside a loop, but a keep
/// whose original is bought with gold cannot be carried out of the loop until the loan is paid back, so
/// progress bought on credit lasts that run only. Keeps earned without gold (skills, recipes, wallet
/// items, the bundle rooms' gifts) are never locked.
/// </summary>
public static class LoanLock
{
    /// <summary>True while the farmer owes on a loan. Null (no run loaded, tests) reads as no loan.</summary>
    public static Func<bool>? HasUnpaidLoan { get; set; }

    /// <summary>Keeps whose original is paid for in gold: the bus (the Vault), Robin's buildings and house
    /// upgrades, the town shortcuts, the backpack sizes, the rewards of bundles paid in gold.</summary>
    private static readonly HashSet<string> GoldBoughtKeeps = new(StringComparer.Ordinal)
    {
        "keep_bus_unlocked", "keep_shortcuts", "keep_kitchen", "keep_basement",
        "keep_coop", "keep_big_coop", "keep_deluxe_coop", "keep_barn", "keep_big_barn", "keep_deluxe_barn",
        "keep_silo", "keep_fish_pond", "early_horse", "backpack_1", "backpack_2",
        // Seven Deadly Sins' paid bundles (Jeff, 2026-11-28).
        SdsUnlocks.KeepCliffRoadId, SdsUnlocks.KeepOldMineId,
    };

    /// <summary>Keep families whose every tier is paid for in gold: Clint's tool and trash can upgrades,
    /// Willy's rods.</summary>
    private static readonly string[] GoldBoughtFamilies =
    {
        "keep_hoe_", "keep_pickaxe_", "keep_axe_", "keep_watering_can_", "keep_trash_can_", "keep_fishing_rod_",
    };

    /// <summary>True for a keep the lock applies to, whether or not a loan is owed.</summary>
    public static bool Covers(string? upgradeId)
        => upgradeId != null
           && (GoldBoughtKeeps.Contains(upgradeId)
               || GoldBoughtFamilies.Any(family => upgradeId.StartsWith(family, StringComparison.Ordinal)));

    /// <summary>On a morning with a loan owed, marks the Junimos' porch scene as owed, once a loop
    /// (Jeff, 2026-11-28: "the porch scene the first time they take out a loan in each loop"). True when
    /// it was marked now.</summary>
    public static bool OweSceneOnce(RunState run, long owed)
    {
        if (run == null || owed <= 0 || run.LoanSceneShown) return false;
        run.LoanSceneShown = true;
        run.LoanSceneOwed = true;
        return true;
    }

    /// <summary>True when this keep cannot be bought now because a loan is owed.</summary>
    public static bool Locks(string? upgradeId) => Covers(upgradeId) && HasUnpaidLoan?.Invoke() == true;
}
