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
        ParrotJobs.Hire(run, Job);
        var bag = new Dictionary<string, int> { [Stone] = 20, [Wood] = 999 };
        IReadOnlyList<ParrotSupply> first = ParrotJobs.Offer(run, Job, id => bag.GetValueOrDefault(id));
        Assert.Equal(new[] { new ParrotSupply(Stone, 20), new ParrotSupply(Wood, 30) }, first);
        ParrotJobs.Give(run, Job, first);

        run = JsonSerializer.Deserialize<RunState>(JsonSerializer.Serialize(run))!;
        ParrotJobs.Hire(run, Job);   // paid for once: hiring again loses nothing already given
        Assert.Equal(new[] { new ParrotSupply(Stone, 30), new ParrotSupply(IronBar, 5) }, ParrotJobs.Missing(run, Job));
        ParrotJobs.Give(run, Job, ParrotJobs.Missing(run, Job));
        Assert.Empty(ParrotJobs.Missing(run, Job));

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
