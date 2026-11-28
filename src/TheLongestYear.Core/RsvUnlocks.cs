using System;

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

    /// <summary>What is still owed, from the stored balance text: 0 when the key is absent, paid off
    /// (the mod writes "0") or unreadable.</summary>
    public static long LoanBalance(string? stored)
        => long.TryParse(stored, out long balance) && balance > 0 ? balance : 0;

    /// <summary>True for a farmer mod data key the rewind clears.</summary>
    public static bool IsRewoundModDataKey(string? key)
        => string.Equals(key, LoanModDataKey, StringComparison.Ordinal);
}
