using System.Linq;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class TeamTests
{
    [Fact]
    public void One_teammate_joins_each_season_and_the_wizard_is_never_a_pick()
    {
        var run = new RunState { Season = Season.Spring };
        Assert.False(Team.Pick(run, Team.Free));
        Assert.True(Team.Pick(run, "Pam"));
        Assert.False(Team.PickDue(run));
        Assert.False(Team.Pick(run, "Gus"));
        run.BeginNewMonth(Season.Summer);
        Assert.False(Team.Pick(run, "Pam"));
        Assert.True(Team.Pick(run, "Gus"));
        run.BeginNewRun(5);
        Assert.Empty(run.Team);
    }

    [Theory]
    [InlineData("Linus", 1500)]
    [InlineData("Kent", 1000)]
    [InlineData("Pam", 500)]
    public void The_darkness_takes_less_from_some(string name, int left)
        => Assert.Equal(left, Team.PointsAfterHit(name, 2000));

    [Fact]
    public void A_falling_out_is_a_visit_and_seven_days_apart_that_can_run_into_the_next_season()
    {
        var run = new RunState { Season = Season.Summer, DayOfMonth = 25 };
        FallingOut.Begin(run, "Emily");
        run.DayOfMonth = 26;
        Assert.Equal("Emily", FallingOut.Visitor(run));
        Assert.False(FallingOut.IsApart(run, "Gus"));
        Assert.True(FallingOut.IsFirstDay(run, "Emily"));
        run.DayOfMonth = 27;
        Assert.False(FallingOut.IsFirstDay(run, "Emily"));
        (run.Season, run.DayOfMonth) = (Season.Fall, 4);
        Assert.True(FallingOut.IsApart(run, "Emily"));
        run.DayOfMonth = 5;
        Assert.False(FallingOut.IsApart(run, "Emily"));
        Assert.Null(FallingOut.Visitor(run));   // never met on the farm: nothing left to say
        FallingOut.Begin(run, "Emily");
        run.BeginNewRun(5);
        Assert.False(FallingOut.IsApart(run, "Emily"));
    }

    [Fact]
    public void It_comes_once_in_summer_and_once_in_fall_and_waits_for_hearts_to_take()
    {
        foreach (int seed in Enumerable.Range(0, 100))
        {
            var run = new RunState { Season = Season.Spring, Seed = seed, Team = { "Pam", "Gus" } };
            run.DayOfMonth = 27;
            Assert.Null(Team.HitTonight(run, _ => 6));
            foreach (Season season in new[] { Season.Summer, Season.Fall })
            {
                run.Season = season;
                Assert.InRange(Team.HitDay(seed, season), 2, 7);
                run.DayOfMonth = Team.HitDay(seed, season) - 1;
                Assert.Null(Team.HitTonight(run, _ => 6));
                run.DayOfMonth++;
                Assert.Null(Team.HitTonight(run, _ => 0));
                Assert.Equal("Gus", Team.HitTonight(run, n => n == "Gus" ? 1 : 0));
                Assert.Null(Team.HitTonight(run, _ => 6));
            }
            run.Season = Season.Winter;
            Assert.Null(Team.HitTonight(run, _ => 6));
        }
    }
}
