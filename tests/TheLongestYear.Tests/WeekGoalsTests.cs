using System.Collections.Generic;
using System.Linq;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class WeekGoalsTests
{
    private const string Bridge = "Bridge", Ginger = "(O)829", FireQuartz = "(O)82";
    private static readonly Townsperson[] Town =
        { new("Gus", 2, 10), new("Pam", 0, 10), new("Clint", 4, 10), new("Robin", 10, 10), new("Marnie", 1, 10) };

    [Fact]
    public void The_two_cards_are_never_a_theme_already_picked_and_the_walnut_card_needs_walnuts()
    {
        var picked = new[] { Theme.Fishing, Theme.Mixed, Theme.Friendship };
        var dealt = Enumerable.Range(0, 300).SelectMany(seed => WeekGoals.Offer(seed, 3, picked, walnutsLeft: 9)).ToHashSet();
        Assert.Equal(ThemeDomains.BoardThemes.Except(picked).ToHashSet(), dealt);
        Assert.All(Enumerable.Range(0, 300), seed => Assert.Equal(2, WeekGoals.Offer(seed, 3, picked, 10).Distinct().Count()));
        Assert.Contains(Theme.Walnuts, Enumerable.Range(0, 300).SelectMany(seed => WeekGoals.Offer(seed, 3, picked, 10)));
    }

    [Fact]
    public void Year_1_never_deals_the_year_2_themes()
        => Assert.All(Enumerable.Range(0, 300), seed =>
            Assert.DoesNotContain(SelectionService.OfferForWeek(seed, 5, new List<Theme>()), t => t is Theme.Friendship or Theme.Walnuts));

    [Fact]
    public void A_gathering_card_asks_for_its_open_supplies_and_fills_up_with_people()
    {
        var run = new RunState();
        ParrotJobs.Hire(run, Bridge, 10, new DifficultyProfile());
        List<WeekGoal> goals = WeekGoals.Deal(1, 5, Theme.Mining, run, Town, 0);
        Assert.Equal((WeekGoalKind.Supply, FireQuartz, ParrotJobs.Asked(run, Bridge).Supplies.Single(s => s.ItemId == FireQuartz).Count), (goals[0].Kind, goals[0].ItemId, goals[0].Due));
        Assert.Equal(WeekGoals.PerCard, goals.Count);
        Assert.All(goals.Skip(1), g => Assert.Equal(Town.Single(p => p.Name == g.Subject).Hearts + 1, g.Due));
        Assert.DoesNotContain(goals, g => g.Subject == "Robin");   // no heart left to gain
        Assert.Equal(goals.Select(g => g.Subject), WeekGoals.Deal(1, 5, Theme.Mining, run, Town.Reverse(), 0).Select(g => g.Subject));
    }

    [Fact]
    public void A_double_weeks_second_card_asks_for_nothing_the_first_does()
    {
        var run = new RunState();
        ParrotJobs.Hire(run, Bridge, 10, new DifficultyProfile());
        List<WeekGoal> first = WeekGoals.Deal(1, 5, Theme.Mining, run, Town, 0);
        List<WeekGoal> second = WeekGoals.Deal(1, 5, Theme.Mixed, run, Town, 0, list: 1, taken: first);
        Assert.Contains(second, g => g.ItemId != "" && g.ItemId != FireQuartz);
        Assert.Empty(first.Select(g => (g.Kind, g.Subject, g.ItemId)).Intersect(second.Select(g => (g.Kind, g.Subject, g.ItemId))));
    }

    [Fact]
    public void Each_kind_of_goal_is_reached_once_and_paid_once()
    {
        var run = new RunState();
        ParrotJobs.Hire(run, Bridge, 10, new DifficultyProfile());
        run.YearTwoGoals.Add(new WeekGoal { Kind = WeekGoalKind.Supply, Subject = Bridge, ItemId = Ginger, Due = 10 });
        run.YearTwoGoals.Add(new WeekGoal { Kind = WeekGoalKind.Hearts, Subject = "Gus", Due = 3 });
        run.YearTwoGoals.Add(new WeekGoal { Kind = WeekGoalKind.Walnuts, Due = 10, From = 20 });
        Assert.False(WeekGoals.Check(run, _ => 2, 29));

        ParrotJobs.Give(run, Bridge, new ParrotSupply(Ginger, 999));
        Assert.True(WeekGoals.Check(run, _ => 3, 30));
        Assert.False(WeekGoals.Check(run, _ => 0, 30));
        Assert.All(run.YearTwoGoals, g => Assert.True(g.Done));
        Assert.Equal(3, WeekGoals.MarkPaid(run.YearTwoGoals));
        Assert.Equal(0, WeekGoals.MarkPaid(run.YearTwoGoals));
    }

    [Fact]
    public void Walnuts_and_hearts_pay_once_above_what_the_loop_began_with()
    {
        var run = new RunState();
        Assert.Equal(0, YearTwoPay.ForWalnuts(run, 50, false, false));   // no starting point yet
        YearTwoPay.Start(run, 20, new Dictionary<string, int> { ["Gus"] = 2 });
        Assert.Equal(3 * YearTwoPay.Walnut, YearTwoPay.ForWalnuts(run, 23, false, false));
        Assert.Equal(0, YearTwoPay.ForWalnuts(run, 24, false, unpaid: true));
        Assert.Equal(2 * YearTwoPay.Walnut, YearTwoPay.ForWalnuts(run, 25, doubled: true, false));

        Assert.Equal(2 * YearTwoPay.Heart, YearTwoPay.ForHearts(run, new Dictionary<string, int> { ["Gus"] = 3, ["Pam"] = 1 }));
        Assert.Equal(0, YearTwoPay.ForHearts(run, new Dictionary<string, int> { ["Gus"] = 1 }));
        Assert.Equal(0, YearTwoPay.ForHearts(run, new Dictionary<string, int> { ["Gus"] = 3 }));   // lost and won back
    }

    [Theory]
    [InlineData(80, true, true, false, 100)]
    [InlineData(80, false, true, false, 80)]
    [InlineData(80, true, false, true, 60)]
    [InlineData(-40, true, true, true, -40)]
    public void The_weeks_effects_change_what_a_gift_is_worth(int amount, bool named, bool up, bool down, int expected)
        => Assert.Equal(expected, YearTwoPay.Gift(amount, named, up, down));
}
