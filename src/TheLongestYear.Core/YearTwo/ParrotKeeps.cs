using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>A parrot job that can be kept.</summary>
/// <param name="Job">The game's name for its perch.</param>
/// <param name="Mail">The mail the game marks it built with.</param>
/// <param name="Walnuts">The game's price for it.</param>
public sealed record ParrotKeep(string Job, string UpgradeId, string Mail, int Walnuts);

/// <summary>
/// Keeps for finished parrot jobs. A kept job stands on the first morning, and the walnuts it cost are out of
/// every later loop (<see cref="WalnutLog"/>). Leo's first parrot has no keep.
/// </summary>
public static class ParrotKeeps
{
    public const string IdPrefix = "keep_parrot_";
    private const long CostPerWalnut = 15;
    private const string FirstParrotMail = "Island_FirstParrot";
    private const int FirstParrotWalnuts = 1;
    private const int CheapNumerator = 3, CheapDenominator = 4; // a quarter off, rounded up

    public static readonly IReadOnlyList<ParrotKeep> All = new[]
    {
        new ParrotKeep("Turtle", IdPrefix + "turtle", "Island_Turtle", 10),
        new ParrotKeep("Bridge", IdPrefix + "bridge", "Island_UpgradeBridge", 10),
        new ParrotKeep("Trader", IdPrefix + "trader", "Island_UpgradeTrader", 10),
        new ParrotKeep("Resort", IdPrefix + "resort", "Island_Resort", 20),
        new ParrotKeep("House", IdPrefix + "house", "Island_UpgradeHouse", 20),
        new ParrotKeep("House_Mailbox", IdPrefix + "mailbox", "Island_UpgradeHouse_Mailbox", 5),
        new ParrotKeep("Obelisk", IdPrefix + "obelisk", "Island_W_Obelisk", 20),
        new ParrotKeep("ParrotPlatforms", IdPrefix + "platforms", "Island_UpgradeParrotPlatform", 10),
        new ParrotKeep("VolcanoBridge", IdPrefix + "volcano_bridge", "Island_VolcanoBridge", 5),
        new ParrotKeep("VolcanoShortcutOut", IdPrefix + "volcano_exit", "Island_VolcanoShortcutOut", 5),
    };

    public static IEnumerable<ParrotKeep> Bought(MetaState state) => All.Where(k => state.HasUpgrade(k.UpgradeId));

    /// <summary>Walnuts paid for what stands on the island, a kept job's too.</summary>
    /// <param name="hasMail">Whether the farmer has this mail, which says a job is built.</param>
    public static int WalnutsPaid(MetaState state, Func<string, bool> hasMail)
        => (hasMail(FirstParrotMail) ? FirstParrotWalnuts : 0)
           + All.Where(k => hasMail(k.Mail)).Sum(k => state.WalnutsKept.TryGetValue(k.UpgradeId, out int kept) ? kept : Price(k, state));

    /// <summary>The walnuts this farm's parrot takes for the job.</summary>
    public static int Price(ParrotKeep job, MetaState state)
        => state.HasUpgrade(YearTwoPowers.CheapParrots) ? (job.Walnuts * CheapNumerator + CheapDenominator - 1) / CheapDenominator : job.Walnuts;

    public static long Cost(ParrotKeep keep) => keep.Walnuts * CostPerWalnut;
}
