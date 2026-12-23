using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class ParrotJobsTests
{
    private const string Job = "VolcanoBridge", Stone = "(O)390", Wood = "(O)388", IronBar = "(O)335";

    [Fact]
    public void SuppliesCanBeBroughtAFewAtATimeAndNeverMoreThanAsked()
    {
        var run = new RunState();
        Assert.False(ParrotJobs.IsHired(run, Job));
        ParrotJobs.Hire(run, Job, 5);
        var bag = new Dictionary<string, int> { [Stone] = 20, [Wood] = 999 };
        IReadOnlyList<ParrotSupply> first = ParrotJobs.Offer(run, Job, id => bag.GetValueOrDefault(id));
        Assert.Equal(new[] { new ParrotSupply(Stone, 20), new ParrotSupply(Wood, 30) }, first);
        ParrotJobs.Give(run, Job, first);

        run = JsonSerializer.Deserialize<RunState>(JsonSerializer.Serialize(run))!;
        ParrotJobs.Hire(run, Job, 5);   // paid for once: hiring again loses nothing already given
        Assert.Equal(new[] { new ParrotSupply(Stone, 30), new ParrotSupply(IronBar, 5) }, ParrotJobs.Missing(run, Job));
        Assert.Equal(5, ParrotJobs.WalnutsInHand(run));
        ParrotJobs.Give(run, Job, ParrotJobs.Missing(run, Job));
        Assert.Empty(ParrotJobs.Missing(run, Job));
        Assert.Equal(0, ParrotJobs.WalnutsInHand(run));

        run.BeginNewRun(1);
        Assert.False(ParrotJobs.IsHired(run, Job));
    }

    [Fact]
    public void TheFirstParrotAsksForNothingMore()
        => Assert.DoesNotContain("Hut", ParrotJobs.Supplies.Keys);

    [Fact]
    public void EveryJobHasSuppliesAndNamesEachOnce()
        => Assert.All(ParrotJobs.Supplies.Values, job =>
        {
            Assert.NotEmpty(job);
            Assert.All(job, s => Assert.True(s.Count > 0));
            Assert.Equal(job.Count, job.Select(s => s.ItemId).Distinct().Count());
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
