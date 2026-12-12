using System;
using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>The "After the Win" powers: big, balance-breaking upgrades for looping on once the year
/// is won. They are sold only after a win and "Loop again", and never before a clear save (the won
/// run, set aside for Year 2) exists, so nothing here can reach Year 2. Each can be switched off and
/// on again at the Junimo shrine.</summary>
public static class AfterWinPowers
{
    public const string DoubleJp = "won_double_jp";
    public const string HalfPrice = "won_half_price";
    public const string KeepHearts = "won_keep_hearts";
    public const string KeepGold = "won_keep_gold";
    public const string KeepRecipes = "won_keep_recipes";
    public const string KeepBackpack = "won_keep_backpack";
    public const string DoubleOutput = "won_double_output";
    public const string OvernightMachines = "won_overnight_machines";
    public const string Evergreen = "won_evergreen";
    public const string GiantsHarvest = "won_giants_harvest";
    public const string Tireless = "won_tireless";
    public const string Untouchable = "won_untouchable";
    public const string LuckyEveryDay = "won_lucky";
    public const string FleetFoot = "won_fleet_foot";

    /// <summary>The meta requirement on every row (see <see cref="MetaState.MeetsMetaRequirement"/>).</summary>
    public const string Requirement = "won:looped";

    public const double DoubleJpBonus = 1.0;
    public const double PriceDiscount = 0.5;
    public const double DoubleOutputChance = 0.5;

    /// <summary>Friendship points per heart, and the most hearts a villager keeps: a single villager you
    /// can date stops at 8 until you are dating again, everyone else at 10.</summary>
    public const int PointsPerHeart = 250;
    private const int MaxHearts = 10;
    private const int MaxHeartsNotDating = 8;

    private static readonly (string Id, long Cost)[] Table =
    {
        (DoubleJp, 2000), (HalfPrice, 2000),
        (KeepHearts, 2500), (KeepGold, 2000), (KeepRecipes, 1500), (KeepBackpack, 1500),
        (DoubleOutput, 2000), (OvernightMachines, 2500), (Evergreen, 3000), (GiantsHarvest, 2500),
        (Tireless, 1500), (Untouchable, 2000), (LuckyEveryDay, 750), (FleetFoot, 1000),
    };

    public static IEnumerable<UpgradeDefinition> Rows()
    {
        foreach ((string id, long cost) in Table)
            yield return new UpgradeDefinition(id, UpgradeCategory.AfterWin, cost, metaRequirement: Requirement);
    }

    /// <summary>Owned and not switched off.</summary>
    public static bool IsOn(MetaState? meta, string id)
        => meta != null && meta.HasUpgrade(id) && !meta.SwitchedOffPowers.Contains(id);

    /// <summary>Flip an owned power. Returns whether it is on afterwards.</summary>
    public static bool Toggle(MetaState meta, string id)
    {
        if (!meta.HasUpgrade(id)) return false;
        if (!meta.SwitchedOffPowers.Remove(id)) meta.SwitchedOffPowers.Add(id);
        return IsOn(meta, id);
    }

    /// <summary>The player won and chose to loop: open the tab, but only once the won run is set aside.
    /// Returns whether the powers are for sale.</summary>
    public static bool TryUnlock(MetaState meta)
    {
        if (!string.IsNullOrEmpty(meta.ClearSaveName)) meta.LoopedAfterWin = true;
        return meta.LoopedAfterWin;
    }

    /// <summary>The JP shop's price factor for this player: the difficulty's, halved by Half Price.</summary>
    public static double PriceFactor(MetaState meta, double difficultyFactor)
        => IsOn(meta, HalfPrice) ? difficultyFactor * PriceDiscount : difficultyFactor;

    /// <summary>Friendship points a villager starts the next loop with.</summary>
    public static int KeptFriendship(int points, bool canDate)
        => Math.Clamp(points, 0, (canDate ? MaxHeartsNotDating : MaxHearts) * PointsPerHeart);

    /// <summary>A crop's extra-harvest chance is rolled again after every success, so chance c gives
    /// c / (1 - c) extra on average. This is the chance that gives twice that.</summary>
    public static double DoubledExtraChance(double chance)
        => chance <= 0 ? chance : 2 * chance / (1 + chance);

    /// <summary>Minutes left on a machine that has to be ready by the next morning.</summary>
    public static int OvernightMinutes(int minutes, int minutesUntilMorning)
        => Math.Min(minutes, Math.Max(0, minutesUntilMorning));
}
