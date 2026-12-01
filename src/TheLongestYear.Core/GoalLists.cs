using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>The two goal lists of a double theme week (spec section 6). Activity themes and Mixed
/// take single lines across any bundle, so both cards can sample the same Community Center line.</summary>
public static class GoalLists
{
    /// <summary>The second card's goals without any (bundle, ingredient) line the first card already
    /// owns, in their original order. The first card always keeps a shared line.</summary>
    public static List<BonusSlot> Dedupe(IReadOnlyList<BonusSlot>? first, IReadOnlyList<BonusSlot>? second)
    {
        var owned = new HashSet<(int, int)>();
        if (first != null)
            foreach (BonusSlot s in first)
                if (s != null) owned.Add((s.BundleIndex, s.IngredientIndex));

        var kept = new List<BonusSlot>();
        if (second == null) return kept;
        foreach (BonusSlot s in second)
            if (s != null && owned.Add((s.BundleIndex, s.IngredientIndex)))
                kept.Add(s);
        return kept;
    }

    /// <summary>The first week of the first loop asks one goal a card, to ramp a new player in
    /// (Jeff, 2026-12-01; players were getting hung up on finishing every theme every week). Every
    /// other week, and every later loop, keeps the whole list. The one kept is the first line the
    /// season's gate needs, or the card's first line when none is due. The offer itself still counts
    /// the full sample, so which themes are offered does not change.</summary>
    public const int RampRun = 1;
    public const int RampWeek = 1;

    public static IReadOnlyList<BonusSlot> FirstWeekRamp(IReadOnlyList<BonusSlot> card, int runNumber, int weekOfYear)
    {
        if (card == null || card.Count <= 1 || runNumber != RampRun || weekOfYear != RampWeek)
            return card ?? new List<BonusSlot>();
        BonusSlot kept = card[0];
        foreach (BonusSlot slot in card)
            if (slot != null && slot.Due) { kept = slot; break; }
        return new List<BonusSlot> { kept };
    }

    /// <summary>One card carrying two themes' goals (<see cref="DistinctOffer"/>): every line of
    /// <paramref name="first"/>, then the lines of <paramref name="second"/> it does not already hold.
    /// Each theme's sample keeps to what a bundle can still take, but two samples together can ask
    /// a bundle for more lines than it needs, and the extra one could never be deposited. So a line
    /// of <paramref name="second"/> is left out once its bundle already has
    /// <paramref name="remainingNeedForBundle"/> lines on the card (null = no cap).</summary>
    public static List<BonusSlot> Merge(
        IReadOnlyList<BonusSlot>? first, IReadOnlyList<BonusSlot>? second,
        System.Func<int, int>? remainingNeedForBundle = null)
    {
        List<BonusSlot> merged = Dedupe(null, first);
        var perBundle = new Dictionary<int, int>();
        foreach (BonusSlot s in merged)
            perBundle[s.BundleIndex] = perBundle.TryGetValue(s.BundleIndex, out int n) ? n + 1 : 1;
        foreach (BonusSlot s in Dedupe(merged, second))
        {
            perBundle.TryGetValue(s.BundleIndex, out int taken);
            if (remainingNeedForBundle != null && taken >= remainingNeedForBundle(s.BundleIndex)) continue;
            perBundle[s.BundleIndex] = taken + 1;
            merged.Add(s);
        }
        return merged;
    }
}
