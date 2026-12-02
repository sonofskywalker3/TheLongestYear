using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>The week's cards after the distinct-cards rule. <paramref name="MergedWith"/> is set
/// only on a one-card offer that carries a second theme's goal lines too: the card is
/// <paramref name="Cards"/>[0], and its list is that theme's lines plus the other theme's
/// (<see cref="GoalLists.Merge"/>).</summary>
public sealed record WeekOffer(IReadOnlyList<Theme> Cards, Theme? MergedWith = null);

/// <summary>
/// The distinct-cards rule (Jeff, 2026-11-24, from a player offered Mining with Slime and Obsidian
/// beside Spelunking with Slime and a Star Shard): a week's two cards never ask mostly the same
/// goal lines.
///
/// "Mostly the same" means: at least half of the shorter card's goal lines are also on the other
/// card. A line is a bundle slot (bundle index, ingredient index), so the same item in two bundles
/// is two lines. The test does not depend on which card is first.
///
/// When the second card dealt is mostly the same as the first, the next theme in the deal order
/// that is not takes its place. When no theme is left that passes, the week has one card: the
/// first theme, carrying its own lines and the lines of the second theme that was dealt.
/// </summary>
public static class DistinctOffer
{
    /// <summary>Two cards are mostly the same when the lines they share, times this, reach the
    /// shorter card's line count: 2 = half or more.</summary>
    private const int SharedShareDivisor = 2;

    /// <summary>True when at least half of the shorter list's lines are also on the other list.
    /// An empty or missing list shares nothing.</summary>
    public static bool MostlySame(IReadOnlyList<BonusSlot>? first, IReadOnlyList<BonusSlot>? second)
    {
        HashSet<(int, int)> a = Lines(first), b = Lines(second);
        int shorter = Math.Min(a.Count, b.Count);
        if (shorter == 0) return false;
        int shared = a.Count(b.Contains);
        return shared * SharedShareDivisor >= shorter;
    }

    /// <summary>The week's offer: <see cref="SelectionService.DealOrder"/> with the distinct-cards
    /// rule applied. <paramref name="goalsFor"/> is the goal list a theme's card would ask this
    /// week; it is read once per theme.</summary>
    public static WeekOffer ForWeek(
        int seed, int weekOfYear, IReadOnlyCollection<Theme>? alreadySelectedThisMonth,
        Func<Theme, IReadOnlyList<BonusSlot>> goalsFor)
    {
        if (goalsFor == null) throw new ArgumentNullException(nameof(goalsFor));
        Func<Theme, IReadOnlyList<BonusSlot>> goals = Memo(goalsFor);
        IReadOnlyList<Theme> deal = SelectionService.DealOrder(
            seed, weekOfYear, alreadySelectedThisMonth, t => goals(t).Count);
        return Resolve(deal, goals);
    }

    /// <summary>The first theme of <paramref name="dealOrder"/> and the first later theme whose card
    /// is not mostly the same as it. No such theme: the first theme alone, merged with the second.</summary>
    public static WeekOffer Resolve(IReadOnlyList<Theme> dealOrder, Func<Theme, IReadOnlyList<BonusSlot>> goalsFor)
    {
        if (dealOrder == null) throw new ArgumentNullException(nameof(dealOrder));
        if (goalsFor == null) throw new ArgumentNullException(nameof(goalsFor));
        if (dealOrder.Count < SelectionService.OfferSize) return new WeekOffer(dealOrder.ToList());

        Theme first = dealOrder[0];
        IReadOnlyList<BonusSlot> firstGoals = goalsFor(first);
        for (int i = 1; i < dealOrder.Count; i++)
            if (!MostlySame(firstGoals, goalsFor(dealOrder[i])))
                return new WeekOffer(new[] { first, dealOrder[i] });
        return new WeekOffer(new[] { first }, dealOrder[1]);
    }

    /// <summary>The pair test a re-roll uses (<see cref="RerollCycle"/>): true when the two themes'
    /// cards are mostly the same. Each theme's list is read once.</summary>
    public static Func<Theme, Theme, bool> TooAlike(Func<Theme, IReadOnlyList<BonusSlot>> goalsFor)
    {
        if (goalsFor == null) throw new ArgumentNullException(nameof(goalsFor));
        Func<Theme, IReadOnlyList<BonusSlot>> goals = Memo(goalsFor);
        return (a, b) => MostlySame(goals(a), goals(b));
    }

    private static Func<Theme, IReadOnlyList<BonusSlot>> Memo(Func<Theme, IReadOnlyList<BonusSlot>> goalsFor)
    {
        var read = new Dictionary<Theme, IReadOnlyList<BonusSlot>>();
        return theme =>
        {
            if (!read.TryGetValue(theme, out IReadOnlyList<BonusSlot>? goals))
                read[theme] = goals = goalsFor(theme) ?? Array.Empty<BonusSlot>();
            return goals;
        };
    }

    private static HashSet<(int, int)> Lines(IReadOnlyList<BonusSlot>? goals)
    {
        var lines = new HashSet<(int, int)>();
        if (goals != null)
            foreach (BonusSlot s in goals)
                if (s != null) lines.Add((s.BundleIndex, s.IngredientIndex));
        return lines;
    }
}
