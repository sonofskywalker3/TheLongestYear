using System;
using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using Xunit;
using Xunit.Abstractions;

namespace TheLongestYear.Tests;

/// <summary>A week's two cards never ask mostly the same goal lines (Jeff, 2026-11-24). Player
/// report: Mining asked Slime and 2 Obsidian beside Spelunking asking Slime and 1 Star Shard.</summary>
public class DistinctOfferTests
{
    private const int Seeds = 200;
    private const int LateWeek = 4;
    private static readonly Theme[] PickedThisMonth = { Theme.Farming, Theme.Foraging, Theme.Fishing };

    private readonly ITestOutputHelper _output;

    public DistinctOfferTests(ITestOutputHelper output) => _output = output;

    private static BonusSlot Line(int bundle, int ingredient, string item = "x", int stack = 1, string bundleName = "")
        => new() { BundleIndex = bundle, IngredientIndex = ingredient, ItemId = item, Stack = stack, BundleName = bundleName };

    private static BonusSlot[] Lines(params (int Bundle, int Ingredient)[] lines)
        => lines.Select(l => Line(l.Bundle, l.Ingredient)).ToArray();

    // The report's board, late in the month: the Boiler Room's Adventurer's Bundle still wants
    // Slime, and one mineral line each is open for the two themes.
    private static readonly BonusSlot Slime = Line(20, 0, "Slime", 10, "Adventurer's");
    private static readonly BonusSlot Obsidian = Line(21, 2, "Obsidian", 2, "Geologist's");
    private static readonly BonusSlot StarShard = Line(31, 4, "Star Shard", 1, "Field Research");
    private static readonly BonusSlot Cheese = Line(13, 1, "Cheese", 1, "Artisan");
    private static readonly BonusSlot Wine = Line(13, 3, "Wine", 1, "Artisan");

    private static Dictionary<Theme, BonusSlot[]> ReportBoard(bool artisanOpen)
    {
        var board = new Dictionary<Theme, BonusSlot[]>
        {
            [Theme.Mining] = new[] { Slime, Obsidian },
            [Theme.Spelunking] = new[] { Slime, StarShard },
        };
        if (artisanOpen) board[Theme.Artisan] = new[] { Cheese, Wine };
        return board;
    }

    private static Func<Theme, IReadOnlyList<BonusSlot>> GoalsOf(Dictionary<Theme, BonusSlot[]> board)
        => t => board.TryGetValue(t, out BonusSlot[]? lines) ? lines : Array.Empty<BonusSlot>();

    public static IEnumerable<object[]> MostlySameRows() => new[]
    {
        // first card, second card, mostly the same
        new object[] { new[] { (20, 0), (21, 2) }, new[] { (20, 0), (31, 4) }, true },                       // the report: 1 of 2
        new object[] { new[] { (1, 0), (1, 1), (1, 2) }, new[] { (1, 0), (2, 0), (2, 1) }, false },           // 1 of 3
        new object[] { new[] { (1, 0), (1, 1), (1, 2), (1, 3) }, new[] { (1, 0), (1, 1), (2, 0), (2, 1) }, true }, // 2 of 4
        new object[] { new[] { (1, 0), (1, 1), (1, 2), (1, 3), (1, 4) }, new[] { (1, 0), (1, 1) }, true },    // short card inside the long one
        new object[] { new[] { (1, 0), (1, 1), (1, 2), (1, 3), (1, 4) }, new[] { (1, 0), (2, 0), (2, 1) }, false },
        new object[] { new[] { (20, 0) }, new[] { (21, 0) }, false },                                         // same ingredient index, other bundle
        new object[] { new[] { (1, 0) }, Array.Empty<(int, int)>(), false },
    };

    [Theory]
    [MemberData(nameof(MostlySameRows))]
    public void Cards_are_mostly_the_same_when_half_the_shorter_cards_lines_are_shared(
        (int, int)[] first, (int, int)[] second, bool expected)
    {
        Assert.Equal(expected, DistinctOffer.MostlySame(Lines(first), Lines(second)));
        Assert.Equal(expected, DistinctOffer.MostlySame(Lines(second), Lines(first)));
    }

    [Fact]
    public void Two_cards_that_ask_different_lines_are_dealt_as_before()
    {
        var board = Enum.GetValues<Theme>().ToDictionary(t => t, t => Lines(((int)t, 0), ((int)t, 1), ((int)t, 2)));
        for (int seed = 1; seed <= Seeds; seed++)
        {
            WeekOffer offer = DistinctOffer.ForWeek(seed, LateWeek, PickedThisMonth, GoalsOf(board));
            Assert.Equal(SelectionService.OfferForWeek(seed, LateWeek, PickedThisMonth, t => board[t].Length), offer.Cards);
            Assert.Null(offer.MergedWith);
        }
    }

    [Fact]
    public void A_second_card_that_is_mostly_the_same_is_dealt_again()
    {
        var board = ReportBoard(artisanOpen: true);
        bool printed = false;
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var before = SelectionService.OfferForWeek(seed, LateWeek, PickedThisMonth, t => GoalsOf(board)(t).Count);
            WeekOffer after = DistinctOffer.ForWeek(seed, LateWeek, PickedThisMonth, GoalsOf(board));

            Assert.Equal(before[0], after.Cards[0]);
            Assert.Equal(2, after.Cards.Count);
            Assert.Null(after.MergedWith);
            Assert.False(DistinctOffer.MostlySame(board[after.Cards[0]], board[after.Cards[1]]));
            // Mining and Spelunking never share the week; Artisan takes the second card.
            Assert.Contains(Theme.Artisan, after.Cards);

            if (!printed && before.Contains(Theme.Mining) && before.Contains(Theme.Spelunking))
            {
                Print("A third theme can ask different lines", seed, board, before, after);
                printed = true;
            }
        }
        Assert.True(printed, "no seed dealt Mining beside Spelunking, so the report's offer was never exercised");
    }

    [Fact]
    public void With_no_other_theme_to_deal_one_card_carries_both_lists()
    {
        var board = ReportBoard(artisanOpen: false);
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var before = SelectionService.OfferForWeek(seed, LateWeek, PickedThisMonth, t => GoalsOf(board)(t).Count);
            WeekOffer after = DistinctOffer.ForWeek(seed, LateWeek, PickedThisMonth, GoalsOf(board));

            Assert.Equal(new[] { before[0] }, after.Cards);
            Assert.Equal(before[1], after.MergedWith);
            List<BonusSlot> card = GoalLists.Merge(board[after.Cards[0]], board[after.MergedWith!.Value]);
            Assert.Equal(new[] { "Obsidian", "Slime", "Star Shard" }, card.Select(s => s.ItemId).OrderBy(id => id, StringComparer.Ordinal));

            if (seed == 1) Print("No other theme can ask anything", seed, board, before, after);
        }
    }

    [Fact]
    public void Each_themes_goals_are_read_once()
    {
        var board = ReportBoard(artisanOpen: true);
        var reads = new Dictionary<Theme, int>();
        DistinctOffer.ForWeek(3, LateWeek, PickedThisMonth, t =>
        {
            reads[t] = reads.TryGetValue(t, out int n) ? n + 1 : 1;
            return GoalsOf(board)(t);
        });
        Assert.All(reads.Values, n => Assert.Equal(1, n));
    }

    [Fact]
    public void A_one_card_deal_is_left_alone()
    {
        WeekOffer offer = DistinctOffer.Resolve(new[] { Theme.Mining }, GoalsOf(ReportBoard(artisanOpen: false)));
        Assert.Equal(new[] { Theme.Mining }, offer.Cards);
        Assert.Null(offer.MergedWith);
    }

    // ---------- the example offers Jeff asked to see ----------

    private void Print(string title, int seed, Dictionary<Theme, BonusSlot[]> board,
        IReadOnlyList<Theme> before, WeekOffer after)
    {
        _output.WriteLine($"=== {title} (seed {seed}, week {LateWeek}, picked this month: {string.Join(", ", PickedThisMonth)}) ===");
        _output.WriteLine("Themes that can ask this week:");
        foreach (Theme t in board.Keys.OrderBy(t => (int)t))
            _output.WriteLine($"  {t}: {Describe(board[t])}");
        _output.WriteLine("Before the rule:");
        foreach (Theme t in before)
            _output.WriteLine($"  card {t}: {Describe(board[t])}");
        _output.WriteLine($"  mostly the same: {DistinctOffer.MostlySame(board[before[0]], board[before[1]])}");
        _output.WriteLine("After the rule:");
        if (after.MergedWith is Theme merged)
            _output.WriteLine($"  one card {after.Cards[0]} (with {merged}'s lines): {Describe(GoalLists.Merge(board[after.Cards[0]], board[merged]))}");
        else
            foreach (Theme t in after.Cards)
                _output.WriteLine($"  card {t}: {Describe(board[t])}");
        _output.WriteLine("");
    }

    private static string Describe(IEnumerable<BonusSlot> lines)
        => string.Join(", ", lines.Select(s => $"{s.Stack} {s.ItemId} [{s.BundleName} #{s.IngredientIndex}]"));
}
