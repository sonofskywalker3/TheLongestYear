using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class SitesTests
{
    [Fact]
    public void ASiteIsStoppedOnceAndOnlyInItsOwnSeason()
    {
        var run = new RunState { Season = Season.Summer };
        Assert.False(Sites.Stop(run, Sites.Farm));
        Assert.True(Sites.Stop(run, Sites.Cove));
        Assert.False(Sites.Stop(run, Sites.Cove));
        Assert.Equal(new[] { Season.Summer }, run.StoppedSites);
    }

    [Theory]
    [InlineData(-1, 60, 2600, false)]
    [InlineData(40, 40, 1750, false)]
    [InlineData(40, 40, 1800, true)]
    [InlineData(40, 41, 600, true)]
    public void TheCoveFloodsTheEveningTheMermaidIsFreed(int freed, int today, int time, bool flooded)
        => Assert.Equal(flooded, Sites.CoveFlooded(new RunState { MermaidFreedDay = freed }, today, time));

    [Theory]
    [InlineData(49, 0)]
    [InlineData(50, 50)]
    [InlineData(112, 100)]
    public void TheTotemGoesToTheDeepestFiftiethFloor(int deepest, int floor)
    {
        var run = new RunState { SkullFloor = deepest };
        Assert.Equal(floor, Descent.TotemFloor(deepest));
        Assert.Equal(floor > 0, Descent.TotemDue(run));
        run.QiTotemGiven = true;
        Assert.False(Descent.TotemDue(run));
    }

    [Fact]
    public void TheDeepestKeptFloorCounts()
    {
        Assert.Equal(0, Descent.KeptFloor(new MetaState()));
        Assert.Equal(100, Descent.KeptFloor(new MetaState { OwnedUpgrades = { "keep_cavern_50", "keep_cavern_100" } }));
        Assert.Equal("keep_cavern_350", UpgradeCatalog.TryGet("keep_cavern_400")!.PrerequisiteId);
    }

    [Fact]
    public void TheDepositNeverGrowsBack()
    {
        var run = new RunState();
        Assert.False(Sites.DepositSeen(run, 4));
        Assert.False(Sites.DepositSeen(run, 9));
        Assert.Equal(4, run.DepositLeft);
        Assert.True(Sites.DepositSeen(run, 0));
        run.BeginNewRun(1);
        Assert.Equal(Sites.DepositNodes, run.DepositLeft);
    }
}
