using System.Linq;
using TheLongestYear.Core;
using Xunit;

namespace TheLongestYear.Tests;

public class GoalListsTests
{
    private static BonusSlot Slot(int bundle, int ingredient, string item = "x")
        => new() { BundleIndex = bundle, IngredientIndex = ingredient, ItemId = item };

    [Fact]
    public void A_line_on_both_lists_stays_with_the_first_card()
    {
        var first = new[] { Slot(1, 0), Slot(2, 3) };
        var second = new[] { Slot(5, 1, "a"), Slot(2, 3, "shared"), Slot(6, 0, "b") };

        var kept = GoalLists.Dedupe(first, second);

        Assert.Equal(new[] { "a", "b" }, kept.Select(s => s.ItemId));
    }

    [Fact]
    public void Same_bundle_different_line_is_not_shared()
    {
        var kept = GoalLists.Dedupe(new[] { Slot(2, 3) }, new[] { Slot(2, 4, "keep"), Slot(3, 3, "keep2") });
        Assert.Equal(new[] { "keep", "keep2" }, kept.Select(s => s.ItemId));
    }

    [Fact]
    public void No_overlap_keeps_the_second_list_in_order()
    {
        var second = new[] { Slot(9, 0, "c"), Slot(4, 2, "a"), Slot(7, 1, "b") };
        var kept = GoalLists.Dedupe(new[] { Slot(1, 1) }, second);
        Assert.Equal(new[] { "c", "a", "b" }, kept.Select(s => s.ItemId));
    }

    [Fact]
    public void Empty_or_null_inputs_are_safe()
    {
        Assert.Empty(GoalLists.Dedupe(new[] { Slot(1, 1) }, null));
        Assert.Single(GoalLists.Dedupe(null, new[] { Slot(1, 1) }));
        Assert.Empty(GoalLists.Dedupe(new[] { Slot(1, 1) }, new[] { Slot(1, 1) }));
    }

    [Fact]
    public void A_merged_card_holds_every_line_of_both_lists_once()
    {
        var first = new[] { Slot(1, 0, "a"), Slot(2, 3, "shared") };
        var second = new[] { Slot(2, 3, "shared again"), Slot(6, 0, "b") };

        var merged = GoalLists.Merge(first, second);

        Assert.Equal(new[] { "a", "shared", "b" }, merged.Select(s => s.ItemId));
    }

    [Fact]
    public void A_merged_card_never_asks_a_bundle_for_more_lines_than_it_still_needs()
    {
        // Bundle 2 takes two more items. Each list asks two of its lines, three between them.
        var first = new[] { Slot(2, 0, "a"), Slot(2, 1, "b") };
        var second = new[] { Slot(2, 0, "a again"), Slot(2, 2, "one too many"), Slot(6, 0, "c") };

        var merged = GoalLists.Merge(first, second, bundle => bundle == 2 ? 2 : int.MaxValue);

        Assert.Equal(new[] { "a", "b", "c" }, merged.Select(s => s.ItemId));
    }

    [Theory]
    // Loop 1, week 1: one goal, the first line the gate needs.
    [InlineData(1, 1, new[] { "due" })]
    // Any later week or loop keeps the card whole.
    [InlineData(1, 2, new[] { "filler", "due", "also due" })]
    [InlineData(2, 1, new[] { "filler", "due", "also due" })]
    public void Only_the_first_week_of_the_first_loop_asks_a_single_goal(int run, int week, string[] expected)
    {
        var card = new[] { Slot(1, 0, "filler"), Slot(2, 0, "due"), Slot(3, 0, "also due") };
        card[1].Due = true;
        card[2].Due = true;

        Assert.Equal(expected, GoalLists.FirstWeekRamp(card, run, week).Select(s => s.ItemId));
    }

    [Fact]
    public void The_single_goal_is_the_cards_first_line_when_none_is_due()
        => Assert.Equal(new[] { "a" },
            GoalLists.FirstWeekRamp(new[] { Slot(1, 0, "a"), Slot(2, 0, "b") }, 1, 1).Select(s => s.ItemId));
}
