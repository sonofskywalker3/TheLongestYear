using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class ParrotJobsTests
{
    private const string Job = "VolcanoBridge", MagmaCap = "(O)851", CinderShard = "(O)848", LavaEel = "(O)162";

    [Fact]
    public void AJobTakesWholeSuppliesUntilEnoughOfThemAreIn()
    {
        var run = new RunState();
        Assert.False(ParrotJobs.IsHired(run, Job));
        ParrotJobs.Hire(run, Job, 5, new DifficultyProfile());
        Dictionary<string, ParrotSupply> asked = ParrotJobs.Asked(run, Job).Supplies.ToDictionary(x => x.ItemId);
        var bag = new Dictionary<string, int> { [MagmaCap] = asked[MagmaCap].Count - 1, [CinderShard] = 999, [LavaEel] = asked[LavaEel].Count };
        Assert.Equal(new[] { asked[CinderShard], asked[LavaEel] }, ParrotJobs.Offer(run, Job, id => bag.GetValueOrDefault(id)));
        ParrotJobs.Give(run, Job, asked[CinderShard]);

        run = JsonSerializer.Deserialize<RunState>(JsonSerializer.Serialize(run))!;
        ParrotJobs.Hire(run, Job, 5, new DifficultyProfile());   // paid for once: hiring again loses nothing already given
        Assert.Equal(2, ParrotJobs.Left(run, Job));
        Assert.DoesNotContain(ParrotJobs.Open(run, Job), s => s.ItemId == CinderShard);
        Assert.Equal(5, ParrotJobs.WalnutsInHand(run));
        ParrotJobs.Give(run, Job, asked[LavaEel]);
        ParrotJobs.Give(run, Job, asked[MagmaCap]);
        Assert.Empty(ParrotJobs.Open(run, Job));   // the fourth is not wanted any more
        Assert.Equal(0, ParrotJobs.WalnutsInHand(run));

        run.BeginNewRun(1);
        Assert.False(ParrotJobs.IsHired(run, Job));
    }

    [Fact]
    public void AnAskIsAsLargeAsTheCommunityCentersAndStaysAsItWasWhenHired()
    {
        static DifficultyProfile At(DifficultyStep step) => new()
            { AskBandLow = AskBands.For(step).Low, AskBandHigh = AskBands.For(step).High, RequireAllSlots = step == DifficultyStep.Extreme };
        const string Job = "Trader", Corn = "(O)270";
        int[] Corns(DifficultyStep step) => Enumerable.Range(0, 200).Select(seed => ParrotJobs.Size(Job, At(step), seed).Supplies.Single(s => s.ItemId == Corn).Count).ToArray();
        Assert.All(new[] { (DifficultyStep.Easy, 10, 30), (DifficultyStep.Normal, 20, 50), (DifficultyStep.Hard, 50, 65), (DifficultyStep.Extreme, 65, 80) },
            band => Assert.Equal((band.Item2, band.Item3), (Corns(band.Item1).Min(), Corns(band.Item1).Max())));
        Assert.True(ParrotJobs.Size(Job, At(DifficultyStep.Normal), 7).Supplies.Select(s => s.Count).Distinct().Count() > 3);   // one bundle's crops do not all ask the same

        var run = new RunState();
        ParrotJobs.Hire(run, Job, 10, At(DifficultyStep.Extreme));
        ParrotJobs.Hire(run, Job, 10, At(DifficultyStep.Easy));
        ParrotBundle asked = ParrotJobs.Asked(run, Job);
        Assert.Equal(asked.Supplies.Count, asked.Needed);
        Assert.InRange(asked.Supplies.Single(s => s.ItemId == Corn).Count, 65, 80);
    }

    [Fact]
    public void TheFirstParrotAsksForNothingMore()
        => Assert.DoesNotContain("Hut", ParrotJobs.All.Keys);

    [Fact]
    public void EveryJobHasAChoiceOfSuppliesNamedOnceAndEachIsOnSomeThemesCard()
        => Assert.All(ParrotJobs.All.Values, job =>
        {
            Assert.InRange(job.Needed, 3, job.Supplies.Count - 1);
            Assert.All(job.Supplies, s => Assert.True(s.Count > 0 && WeekGoals.ThemeOf(s.ItemId) != null, s.ItemId));
            Assert.Equal(job.Supplies.Count, job.Supplies.Select(s => s.ItemId).Distinct().Count());
        });
}

/// <summary>Jeff, 2026-12-23: a kept parrot job takes the first walnuts found that loop out of every later one.</summary>
public class WalnutLogTests
{
    private static Dictionary<string, int> Found(params (string Source, int Count)[] finds) => finds.ToDictionary(f => f.Source, f => f.Count);

    private static (MetaState, RunState) Loop(params (string Source, int Count)[] inOrder)
    {
        var run = new RunState();
        WalnutLog.Start(run, new());
        var now = new Dictionary<string, int>();
        foreach ((string source, int count) in inOrder)
        {
            now[source] = now.GetValueOrDefault(source) + count;
            WalnutLog.Look(run, now);
        }
        return (new MetaState { Year2Started = true }, run);
    }

    [Fact]
    public void BirdiesFiveGoTogetherAndTheSpareOnesAreInHand()
    {
        (MetaState meta, RunState run) = Loop(("Bush_A", 1), ("Birdie", 5));
        meta.OwnedUpgrades.Add("keep_parrot_volcano_bridge");   // 5 walnuts
        WalnutLog.TakeForKeeps(meta, run);
        Assert.Equal(Found(("Bush_A", 1), ("Birdie", 5)), WalnutLog.Taken(meta));
        Assert.Equal(1, WalnutLog.LeftOver(meta));
    }

    [Fact]
    public void AKeepTakesTheFirstOnesFoundAndTheNextKeepTakesFromTheLoopItWasBoughtIn()
    {
        (MetaState meta, RunState run) = Loop(("Bush_A", 1), ("IslandFishing", 1), ("Buried_B", 1), ("IslandFishing", 2), ("Bush_C", 1), ("Bush_D", 1));
        meta.OwnedUpgrades.Add("keep_parrot_volcano_bridge");   // 5 walnuts
        WalnutLog.TakeForKeeps(meta, run);
        Assert.Equal(Found(("Bush_A", 1), ("IslandFishing", 3), ("Buried_B", 1)), WalnutLog.Taken(meta));
        Assert.Equal(0, WalnutLog.LeftOver(meta));

        WalnutLog.TakeForKeeps(meta, run);   // nothing new was kept
        Assert.Equal(5, meta.WalnutsTaken.Sum(f => f.Count));

        (_, RunState next) = Loop(("Bush_D", 1), ("IslandGourmand1", 5));
        meta.OwnedUpgrades.Add("keep_parrot_mailbox");   // 5 more
        WalnutLog.TakeForKeeps(meta, next);
        Assert.Equal(1, WalnutLog.LeftOver(meta));   // a puzzle goes whole
        Assert.Equal(5, WalnutLog.Taken(meta)["IslandGourmand1"]);
    }

    [Fact]
    public void AKeepTakesWhatTheParrotWasPaidAndNothingFromBeforeTheLoop()
    {
        var run = new RunState();
        WalnutLog.Start(run, Found(("Bush_A", 1), ("MusselStone", 2)));
        WalnutLog.Look(run, Found(("Bush_A", 1), ("MusselStone", 5), ("Bush_B", 1), ("Bush_C", 1)));
        var meta = new MetaState { Year2Started = true, OwnedUpgrades = { "keep_parrot_volcano_exit" } };
        run.ParrotWalnuts["VolcanoShortcutOut"] = 4;
        WalnutLog.TakeForKeeps(meta, run);
        Assert.Equal(Found(("MusselStone", 3), ("Bush_B", 1)), WalnutLog.Taken(meta));
    }

    [Fact]
    public void TheGoldenParrotsMarksAreReadAsWhatThereIs()
        => Assert.Equal(Found(("Darts", 3), ("Mermaid", 5), ("Bush_A", 1), (WalnutLog.GoldenCoconut, 1)),
            WalnutLog.Now(new[] { "Darts", "Mermaid", "Bush_A" }, Found(("Darts", 9999), ("Mermaid", 9999), ("Bush_A", 9999)), coconutCracked: true));
}
