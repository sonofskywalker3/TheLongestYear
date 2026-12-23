using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>A way in that Year 2 can keep: the row, the mail that shows it was earned, and all the mail that opens it.</summary>
public sealed record WayKeep(string UpgradeId, string EarnedMail, IReadOnlyList<string> MailFlags);

/// <summary>
/// Year 2's keeps for ways in and for finished parrot jobs. One is offered only when the farm's first Year 2 morning did not have it:
/// a rewind already brings back a way in that was open that morning.
/// </summary>
public static class WayKeeps
{
    public const string BoatId = "keep_way_boat";
    public const string TheaterId = "keep_way_theater";
    /// <summary>The year 1 row, sold in Year 2 as well.</summary>
    public const string SkullKeyId = WalletKeepTable.WalletIdPrefix + "skullkey";

    private const long BoatCost = 750, TheaterCost = 500;

    public static readonly IReadOnlyList<WayKeep> All = new[]
    {
        new WayKeep(BoatId, "willyBoatFixed", new[] { "willyBackRoomInvitation", "willyBoatTicketMachine", "willyBoatHull", "willyBoatAnchor", "willyBoatFixed" }),
        new WayKeep(SkullKeyId, "HasSkullKey", WalletKeepTable.TryGet(SkullKeyId)!.MailFlags),
        new WayKeep(TheaterId, "ccMovieTheater", new[] { "abandonedJojaMartAccessible", "ccMovieTheater" }),
    }.Concat(ParrotKeeps.All.Select(k => new WayKeep(k.UpgradeId, k.Mail, new[] { k.Mail }))).ToArray();

    /// <summary>The rows only Year 2 has.</summary>
    public static IEnumerable<UpgradeDefinition> Rows()
    {
        yield return Row(BoatId, BoatCost);
        yield return Row(TheaterId, TheaterCost);
        foreach (ParrotKeep keep in ParrotKeeps.All) yield return Row(keep.UpgradeId, ParrotKeeps.Cost(keep));
    }

    public static bool Is(string upgradeId) => All.Any(w => w.UpgradeId == upgradeId);

    /// <summary>Whether this farm's shop has the row.</summary>
    public static bool Sells(string upgradeId, MetaState state)
        => state.Year2Started ? !state.WaysAtStart.Contains(upgradeId) : upgradeId == SkullKeyId;

    /// <summary>Write down what the first morning has. Called on that morning, before any keep is applied.</summary>
    public static void NoteStart(MetaState state, Func<string, bool> hasMail)
        => state.WaysAtStart = All.Where(w => hasMail(w.EarnedMail)).Select(w => w.UpgradeId).ToList();

    /// <summary>The mail of every way in this farm bought.</summary>
    public static IReadOnlyList<string> MailFor(MetaState state)
        => All.Where(w => state.HasUpgrade(w.UpgradeId)).SelectMany(w => w.MailFlags).ToList();

    private static UpgradeDefinition Row(string id, long cost)
        => new(id, UpgradeCategory.Carryover, cost, prerequisiteId: null, metaRequirement: null,
            runReachRequirement: $"{WalletKeepTable.MailMetric}:{All.First(w => w.UpgradeId == id).EarnedMail}");
}
