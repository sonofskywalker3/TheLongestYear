using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class SeasonGateTests
{
    private const int Heart = 250;
    private static readonly VillagerInfo[] Town = SeasonGate.CoreFive
        .Concat(new[] { "Gus", "Pam", "Clint", "Marnie", "Robin", "Evelyn" })
        .Select(n => new VillagerInfo(n, n, false)).ToArray();

    /// <summary>A Spring that passes exactly: two hearts with the five and five others, floor 50.</summary>
    private static (RunState Run, Dictionary<string, int> Points) PassingSpring()
        => (new RunState { Season = Season.Spring, DayOfMonth = 28, SkullFloor = 50, StoppedSites = { Season.Spring } },
            Town.ToDictionary(v => v.Name, v => v.Name == "Evelyn" ? 0 : v.Name == "Gus" ? 9 * Heart : 2 * Heart));

    private static SeasonStanding Read(RunState run, Dictionary<string, int> points, int level = 7, DifficultyStep step = DifficultyStep.Normal)
        => SeasonGate.Read(run, Town, points, level, step);

    [Fact]
    public void ASeasonPassesOnlyWhenAllFourPartsDo()
    {
        (RunState run, Dictionary<string, int> points) = PassingSpring();
        // 27 of the 110 hearts here are asked for by Spring, rounded up to 28.
        points["Pam"] = 3 * Heart;
        Assert.Empty(Read(run, points).Failed);
        Assert.Equal(RunAction.AdvanceMonth, SeasonGate.Judge(Read(run, points), 28));
        Assert.Equal(new[] { GatePart.Grandpa }, Read(run, points, level: 6).Failed);

        run.SkullFloor = 49;
        Assert.Equal(new[] { GatePart.SkullCavern }, Read(run, points).Failed);
        run.StoppedSites.Clear();
        points["Willy"] = 2 * Heart - 1;
        points["Gus"] = 10 * Heart;
        SeasonStanding failed = Read(run, points);
        Assert.Equal(new[] { GatePart.Friends, GatePart.Morris, GatePart.SkullCavern }, failed.Failed);
        Assert.Equal(RunAction.FailReset, SeasonGate.Judge(failed, 28));
        Assert.Equal(RunAction.Continue, SeasonGate.Judge(failed, 27));
    }

    [Fact]
    public void FiveOthersAreNeededBesideTheCore()
    {
        (RunState run, Dictionary<string, int> points) = PassingSpring();
        points["Robin"] = Heart;
        Assert.Equal(4, Read(run, points).OthersAtLevel);
        Assert.False(Read(run, points).Passes(GatePart.Friends));
        points.Remove("Robin");
        points["Evelyn"] = 2 * Heart;
        Assert.True(Read(run, points).Passes(GatePart.Friends));
    }

    [Fact]
    public void OnlyThisSeasonsSiteCounts()
    {
        (RunState run, Dictionary<string, int> points) = PassingSpring();
        run.Season = Season.Summer;
        Assert.False(Read(run, points).Passes(GatePart.Morris));
    }

    [Fact]
    public void WinterIsTheWin()
    {
        (RunState run, Dictionary<string, int> points) = PassingSpring();
        run.Season = Season.Winter;
        run.SkullFloor = 200;
        run.StoppedSites.Add(Season.Winter);
        foreach (string name in points.Keys.ToList()) points[name] = 10 * Heart;
        Assert.Equal(RunAction.Win, SeasonGate.Judge(Read(run, points, level: 25), 28));
    }

    [Theory]
    [InlineData(Season.Spring, 2, 50, 100)]
    [InlineData(Season.Summer, 4, 100, 200)]
    [InlineData(Season.Fall, 6, 150, 300)]
    [InlineData(Season.Winter, 8, 200, 400)]
    public void MarksClimbEverySeason(Season season, int hearts, int floor, int extremeFloor)
    {
        Assert.Equal(hearts, SeasonGate.HeartsDue(season));
        Assert.Equal(floor, SeasonGate.FloorDue(season, DifficultyStep.Hard));
        Assert.Equal(extremeFloor, SeasonGate.FloorDue(season, DifficultyStep.Extreme));
    }

    [Theory]
    [InlineData(120, 0)]
    [InlineData(121, 1)]
    [InlineData(170, 50)]
    [InlineData(77377, 0)]   // the quarry
    public void SkullFloorLeavesTheOtherMinesOut(int mineLevel, int floor)
        => Assert.Equal(floor, SeasonGate.SkullFloor(mineLevel));

    [Fact]
    public void ALoopsProgressIsSavedAndEndsWithTheLoop()
    {
        RunState run = JsonSerializer.Deserialize<RunState>(JsonSerializer.Serialize(PassingSpring().Run))!;
        Assert.Equal(50, run.SkullFloor);
        Assert.Equal(new[] { Season.Spring }, run.StoppedSites);
        run.BeginNewRun(1);
        Assert.Equal(0, run.SkullFloor);
        Assert.Empty(run.StoppedSites);
    }
}
