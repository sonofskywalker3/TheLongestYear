using System;
using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>
/// Ridgeside Village state the mod keeps in the farmer's mod data, which the rewind keeps unless it is
/// named here. The loan (Menus/Loan.cs, 2.5.17): borrowing adds the gold, writes the balance under
/// <see cref="LoanModDataKey"/> and sets the mail flag RSV.TakenLoan. The rewind resets the gold and clears
/// the mail, so the balance goes with them: the loop that borrowed is over, and nothing of it is owed or
/// held in the next one.
/// </summary>
public static class RsvUnlocks
{
    /// <summary>The Content Patcher pack's id: the one the layer is keyed by.</summary>
    public const string ModId = "Rafseazz.RSVCP";

    /// <summary>The farmer mod data key holding what is still owed on the loan.</summary>
    public const string LoanModDataKey = "RSV.loan";

    /// <summary>Rivera's Secret (Data/Powers, unlocked by having seen this scene): the mod doubles the sale
    /// price of its 19 fish and adds half again to fish smoked from them (Patches/WalletItem.cs).</summary>
    public const string RiveraSecretEvent = "75160380";

    /// <summary>The shrine row that carries Rivera's Secret across the rewind.</summary>
    public const string RiveraSecretKeepId = "keep_wallet_riverasecret";

    /// <summary>True for a shrine row that is only offered with Ridgeside Village installed.</summary>
    public static bool IsRsvRow(string? upgradeId)
        => string.Equals(upgradeId, RiveraSecretKeepId, StringComparison.Ordinal);

    /// <summary>Story scenes whose having been seen is itself the progress: a map patch, a shop counter or
    /// an order board is keyed on the scene, while the mail and orders that led to it are cleared by the
    /// rewind. None carries friendship in its key or grants mail, a recipe or a quest, so the seen
    /// re-seed carried each into every later loop (2.5.17, Data/Events/Events.json and
    /// Data/DynamicChanges/MapChanges.json):
    /// <list type="bullet">
    /// <item>75160377, the first visit to the Ridge: while it is unseen Farm Type Manager stands the large
    /// log across the way to the Ridge Forest, so it rewinds for the log to come back.</item>
    /// <item>75160187, the first visit to the Ridge Forest: Jio's shop counter in the Ninja House.</item>
    /// <item>75160254, 75160255, 75160257, 75160258, 75160259: the spirit story up to the Ridge Falls
    /// bridge, which 75160259 lays and which arms the relics.</item>
    /// <item>75160256, 75160263, 75160264: the portal, the cleansed Spirit Realm (the Summit Farm's way in,
    /// the Village's teleport tiles) and the Ninja order board.</item>
    /// <item>75160207: the town order board.</item>
    /// <item>75160266 to 75160270: the phantom greenhouse.</item>
    /// <item>75160181, 75160182, 75160384, 75160385: the abandoned house on the Hike Trail.</item>
    /// <item>75160189, 75160190: the minecart repair, whose order's mail is cleared.</item>
    /// </list>
    /// The Bus Stop arrival (75160186) and Lenny's tour (75160086) open nothing and stay seen.</summary>
    public static IReadOnlySet<string> RewoundEventIds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "75160377", "75160187", "75160254", "75160255", "75160257", "75160258", "75160259",
        "75160256", "75160263", "75160264", "75160207",
        "75160266", "75160267", "75160268", "75160269", "75160270",
        "75160181", "75160182", "75160384", "75160385", "75160189", "75160190",
    };

    /// <summary>What is still owed, from the stored balance text: 0 when the key is absent, paid off
    /// (the mod writes "0") or unreadable.</summary>
    public static long LoanBalance(string? stored)
        => long.TryParse(stored, out long balance) && balance > 0 ? balance : 0;

    /// <summary>The host's mod data key holding the day count on which the mod was first loaded on the
    /// save; its timed scenes wait a number of days past it (CustomCPTokens.cs, the RSVInstallDay token).</summary>
    public const string InstallDayModDataKey = "RSVInstallDay";

    /// <summary>The install day a farm started with the mod has. The rewind sets the days played back to 1,
    /// so a later install day would leave the timed scenes waiting for days a loop never reaches.</summary>
    public const string InstallDayAfterRewind = "1";

    /// <summary>True for a farmer mod data key the rewind clears.</summary>
    public static bool IsRewoundModDataKey(string? key)
        => string.Equals(key, LoanModDataKey, StringComparison.Ordinal);
}
