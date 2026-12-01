using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// What the rewind shrine can put back with "Undo all" (Nijah, Nexus posts 2026-11-20; Jeff
/// 2026-11-24: "undo all for the reset store, nothing there can't be reversed before continuing"):
/// everything a visit can change, as it stood when the shrine opened. Purchases at the rewind shrine
/// only record until the shrine closes, so putting these back is the whole undo: the JP, the owned
/// upgrades, the banishes waiting for the next board, and which focus cards are bought.
/// </summary>
public sealed class ShrineVisit
{
    private readonly long _jp;
    private readonly List<string> _owned;
    private readonly List<BanishPick> _banishes;
    private readonly List<(FocusHand Hand, bool Bought, string? BoughtUpgradeId)> _hands;

    private ShrineVisit(MetaState state, IEnumerable<FocusHand> hands)
    {
        _jp = state.JunimoPoints;
        _owned = state.OwnedUpgrades.ToList();
        // Copies, not the live records: taking one banish back reprices the ones left in place.
        _banishes = state.PendingBanishes.Select(Copy).ToList();
        _hands = (hands ?? Enumerable.Empty<FocusHand>()).Select(h => (h, h.Bought, h.BoughtUpgradeId)).ToList();
    }

    public static ShrineVisit Begin(MetaState state, IEnumerable<FocusHand> hands) => new(state, hands);

    private static BanishPick Copy(BanishPick pick)
        => new() { Kind = pick.Kind, Key = pick.Key, Label = pick.Label, Paid = pick.Paid };

    private static bool Same(BanishPick a, BanishPick b)
        => a.SameTarget(b) && a.Paid == b.Paid;

    /// <summary>True once the visit has bought anything: an upgrade, a focus card or a banish.</summary>
    public bool HasPurchases(MetaState state)
        => state.OwnedUpgrades.Count != _owned.Count
           || state.PendingBanishes.Count != _banishes.Count
           || state.PendingBanishes.Where((pick, i) => !Same(pick, _banishes[i])).Any()
           || _hands.Any(h => h.Hand.Bought != h.Bought);

    /// <summary>The upgrades bought this visit that are still owned.</summary>
    public IReadOnlyList<string> Bought(MetaState state)
    {
        var before = new HashSet<string>(_owned);
        return state.OwnedUpgrades.Where(id => !before.Contains(id)).ToList();
    }

    /// <summary>The JP <see cref="UndoAll"/> would return right now.</summary>
    public long RefundNow(MetaState state) => _jp - state.JunimoPoints;

    /// <summary>Put everything back as it was when the shrine opened. Returns the JP that came back.</summary>
    public long UndoAll(MetaState state)
    {
        long refunded = _jp - state.JunimoPoints;
        state.JunimoPoints = _jp;
        state.OwnedUpgrades.Clear();
        state.OwnedUpgrades.AddRange(_owned);
        state.PendingBanishes.Clear();
        state.PendingBanishes.AddRange(_banishes.Select(Copy));
        foreach ((FocusHand hand, bool bought, string? boughtId) in _hands)
        {
            hand.Bought = bought;
            hand.BoughtUpgradeId = boughtId;
        }
        return refunded;
    }
}
