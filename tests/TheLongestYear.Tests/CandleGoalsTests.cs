using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class CandleGoalsTests
{
    private static List<VillagerInfo> Town(int dateable, int others)
        => Enumerable.Range(0, dateable).Select(i => new VillagerInfo($"D{i}", $"D{i}", CanDate: true))
            .Concat(Enumerable.Range(0, others).Select(i => new VillagerInfo($"O{i}", $"O{i}", CanDate: false)))
            .ToList();

    [Theory]
    [InlineData(Season.Spring, 7, 79)]
    [InlineData(Season.Summer, 13, 158)]
    [InlineData(Season.Fall, 19, 237)]
    [InlineData(Season.Winter, 25, 316)]
    public void Each_season_asks_a_quarter_more_of_both(Season season, int level, int hearts)
        => Assert.Equal(new CandleTotals(level, hearts), CandleGoals.Due(season, CandleGoals.FullHearts(Town(12, 22))));

    [Fact]
    public void Villagers_from_other_mods_raise_the_hearts_asked()
    {
        int full = CandleGoals.FullHearts(Town(12, 42));

        Assert.Equal(516, full);
        Assert.Equal(129, CandleGoals.Due(Season.Spring, full).Hearts);
    }

    [Fact]
    public void Hearts_past_a_villagers_stop_do_not_count_and_an_unmet_villager_counts_none()
    {
        var points = new Dictionary<string, int> { ["D0"] = 14 * 250, ["O0"] = 10 * 250 + 249, ["Stranger"] = 2500 };

        Assert.Equal(8 + 10, CandleGoals.HeartsHeld(Town(2, 2), points));
    }

    [Theory]
    [InlineData(7, 79, true)]
    [InlineData(7, 78, false)]
    [InlineData(6, 200, false)]
    public void A_candle_needs_both_marks(int level, int hearts, bool met)
        => Assert.Equal(met, CandleGoals.Met(new CandleTotals(level, hearts), CandleGoals.Due(Season.Spring, 316)));
}
