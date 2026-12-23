using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Pure visibility rules for the Junimo Shrine keep shop, shared by the purchase menu and the
/// read-only preview. A keep is BUYABLE when it is not owned, its chain prerequisite is owned,
/// its cross-run MetaRequirement is met, its in-run RunReachRequirement is met, AND an animal keep
/// fits the kept buildings' room (<see cref="AnimalCapacityRule"/>). The reach
/// check is injected as a delegate so this stays pure/testable (the glue passes a live evaluator).
/// </summary>
public static class KeepShopFilter
{
    /// <summary>The rows this farm's shop has in a category, bought or not, catalog order.</summary>
    public static IReadOnlyList<UpgradeDefinition> Rows(UpgradeCategory category, MetaState state)
        => UpgradeCatalog.ByCategory(category).Where(d => YearTwo.YearTwoShop.Sells(d, state)).ToList();

    /// <summary>The shop's tabs, in order: every category this farm's shop has rows in. After the Win waits
    /// until the player has won and looped.</summary>
    public static IReadOnlyList<UpgradeCategory> Tabs(MetaState state)
        => Enum.GetValues<UpgradeCategory>()
            .Where(c => (c != UpgradeCategory.AfterWin || state.LoopedAfterWin) && Rows(c, state).Count > 0).ToList();

    /// <summary>True if <paramref name="def"/> should be offered for purchase right now.</summary>
    public static bool IsBuyable(UpgradeDefinition def, MetaState state, Func<string?, bool> reachMet)
    {
        if (!YearTwo.YearTwoShop.Sells(def, state))
            return false;
        if (state.HasUpgrade(def.Id))
            return false;
        if (!YearTwo.YearTwoShop.HasPrerequisite(def, state))
            return false;
        if (!state.MeetsMetaRequirement(def.MetaRequirement))
            return false;
        if (def.RunReachRequirement != null && !reachMet(def.RunReachRequirement))
            return false;
        if (AnimalCapacityRule.WouldOverflow(state, def.Id))
            return false;
        return true;
    }

    /// <summary>True when <paramref name="def"/> passes every gate but the kept-building room
    /// (<see cref="AnimalCapacityRule"/>): the menus show it greyed with the reason instead of
    /// hiding it, so the player knows a bigger coop or barn keep opens it.</summary>
    public static bool IsRoomBlocked(UpgradeDefinition def, MetaState state, Func<string?, bool> reachMet)
    {
        if (state.HasUpgrade(def.Id))
            return false;
        if (!YearTwo.YearTwoShop.HasPrerequisite(def, state))
            return false;
        if (!state.MeetsMetaRequirement(def.MetaRequirement))
            return false;
        if (def.RunReachRequirement != null && !reachMet(def.RunReachRequirement))
            return false;
        return AnimalCapacityRule.WouldOverflow(state, def.Id);
    }

    /// <summary>The room-blocked keeps in a category, catalog order preserved.</summary>
    public static IReadOnlyList<UpgradeDefinition> RoomBlockedInCategory(
        UpgradeCategory category, MetaState state, Func<string?, bool> reachMet)
    {
        var blocked = new List<UpgradeDefinition>();
        foreach (UpgradeDefinition def in Rows(category, state))
            if (IsRoomBlocked(def, state, reachMet))
                blocked.Add(def);
        return blocked;
    }

    /// <summary>The buyable keeps in a category, catalog order preserved.</summary>
    public static IReadOnlyList<UpgradeDefinition> BuyableInCategory(
        UpgradeCategory category, MetaState state, Func<string?, bool> reachMet)
    {
        var visible = new List<UpgradeDefinition>();
        foreach (UpgradeDefinition def in Rows(category, state))
            if (IsBuyable(def, state, reachMet))
                visible.Add(def);
        return visible;
    }

    /// <summary>
    /// The OWNED keeps in a category that should be shown as a green "you already have this"
    /// confirmation row (no cost). A keep qualifies when it is owned, it is the TOP owned tier
    /// in its chain (its successor isn't also owned), AND its successor isn't currently buyable
    /// (a buyable next-tier row already implies the lower tier is owned, so we don't double up).
    /// Standalone owned keeps (no successor) always qualify. Catalog order preserved.
    /// </summary>
    public static IReadOnlyList<UpgradeDefinition> OwnedLeavesInCategory(
        UpgradeCategory category, MetaState state, Func<string?, bool> reachMet)
    {
        var leaves = new List<UpgradeDefinition>();
        foreach (UpgradeDefinition def in Rows(category, state))
        {
            if (!state.HasUpgrade(def.Id))
                continue;
            UpgradeDefinition? successor = FindSuccessor(category, state, def.Id);
            if (successor != null && state.HasUpgrade(successor.Id))
                continue;                                       // a higher tier is owned — not the leaf
            if (successor != null && IsBuyable(successor, state, reachMet))
                continue;                                       // next tier already shown as buyable
            leaves.Add(def);
        }
        return leaves;
    }

    /// <summary>Owned tiers and all tiers in a category, counted over the catalog's definitions
    /// (not the shown rows): the "3/12" on the shrine tabs and Plan tab headers.</summary>
    public static (int Owned, int Total) CategoryProgress(UpgradeCategory category, MetaState state)
    {
        IReadOnlyList<UpgradeDefinition> all = Rows(category, state);
        int owned = 0;
        foreach (UpgradeDefinition def in all)
            if (state.HasUpgrade(def.Id)) owned++;
        return (owned, all.Count);
    }

    /// <summary>The "3/12" text for <see cref="CategoryProgress"/>.</summary>
    public static string CategoryProgressText(UpgradeCategory category, MetaState state)
    {
        (int owned, int total) = CategoryProgress(category, state);
        return Strings.Get("menu.shrine.tab-count", new Dictionary<string, string>
        {
            ["owned"] = owned.ToString(),
            ["total"] = total.ToString(),
        });
    }

    /// <summary>The next tier in a chain: the catalog entry whose prerequisite is <paramref name="id"/>.
    /// Chains are linear within a category, so the first match is the unique successor (null if none).</summary>
    private static UpgradeDefinition? FindSuccessor(UpgradeCategory category, MetaState state, string id)
    {
        foreach (UpgradeDefinition def in Rows(category, state))
            if (def.PrerequisiteId == id)
                return def;
        return null;
    }
}
