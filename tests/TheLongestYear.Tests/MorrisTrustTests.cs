using System.Linq;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using Xunit;

namespace TheLongestYear.Tests;

public class MorrisTrustTests
{
    private static RunState Met(int trust) => new()
    {
        Season = Season.Spring, DayOfMonth = 3, MorrisTrust = trust, RevealedSites = { Season.Spring },
    };

    [Fact]
    public void WithTrustTheSitesGiftStopsItTheFriendlyWay()
    {
        RunState run = Met(MorrisTrust.Due(Season.Spring));
        Assert.Equal(MorrisAnswer.CallsItOff, MorrisTrust.Offer(run, MorrisTrust.SiteGift(Season.Spring)));
        Assert.Equal(new[] { Season.Spring }, run.StoppedSites);
        Assert.Equal(new[] { Season.Spring }, run.FriendlySites);
    }

    [Fact]
    public void WithoutTrustOrBeforeTheRevealHeHandsItBack()
    {
        RunState cold = Met(MorrisTrust.Due(Season.Spring) - 1), unmet = Met(1000);
        unmet.RevealedSites.Clear();
        foreach (RunState run in new[] { cold, unmet })
        {
            Assert.Equal(MorrisAnswer.HandsBack, MorrisTrust.Offer(run, MorrisTrust.SiteGift(Season.Spring)));
            Assert.Empty(run.StoppedSites);
        }
    }

    [Fact]
    public void AConfrontedSiteIsNotAlsoFriendly()
    {
        RunState run = Met(1000);
        Sites.Stop(run, Season.Spring);
        Assert.Equal(MorrisAnswer.HandsBack, MorrisTrust.Offer(run, MorrisTrust.SiteGift(Season.Spring)));
        Assert.Empty(run.FriendlySites);
    }

    [Fact]
    public void HeKeepsTwoWantedThingsAWeek()
    {
        RunState run = Met(0);
        string wanted = MorrisTrust.Wants(run.WeekOfYear)[0];
        Assert.Equal(MorrisAnswer.HandsBack, MorrisTrust.Offer(run, "(O)72"));
        Assert.Equal(MorrisAnswer.Keeps, MorrisTrust.Offer(run, wanted));
        Assert.Equal(MorrisAnswer.Keeps, MorrisTrust.Offer(run, wanted));
        int trust = run.MorrisTrust;
        Assert.Equal(MorrisAnswer.HandsBack, MorrisTrust.Offer(run, wanted));
        Assert.Equal(trust, run.MorrisTrust);
        run.DayOfMonth += 7;
        Assert.Equal(MorrisAnswer.Keeps, MorrisTrust.Offer(run, MorrisTrust.Wants(run.WeekOfYear)[0]));
    }

    [Fact]
    public void NoSiteGiftIsEverAPlainWant()
        => Assert.Empty(Enumerable.Range(0, 20).SelectMany(MorrisTrust.Wants)
            .Intersect(new[] { Season.Spring, Season.Summer, Season.Fall, Season.Winter }.Select(MorrisTrust.SiteGift)));

    [Fact]
    public void AWordCountsOnceADayAndARewindForgetsEverything()
    {
        RunState run = Met(0);
        Assert.True(MorrisTrust.Talked(run, 5));
        Assert.False(MorrisTrust.Talked(run, 5));
        MorrisTrust.Replied(run, respected: true);
        Assert.True(run.MorrisTrust > 0);
        run.BeginNewRun(1);
        Assert.Equal(0, run.MorrisTrust);
        Assert.True(MorrisTrust.Talked(run, 5));
    }

    [Fact]
    public void ASpringOnTheIslandIsEnoughForItsSite()
    {
        RunState run = Met(0);
        for (int day = 15; day <= 28; day++)
        {
            run.DayOfMonth = day;
            MorrisTrust.Talked(run, day);
            MorrisTrust.Offer(run, MorrisTrust.Wants(run.WeekOfYear)[0]);
        }
        Assert.True(run.MorrisTrust >= MorrisTrust.Due(Season.Spring));
    }

    [Fact]
    public void EachSetupIsARealParrotJob()
        => Assert.All(new[] { Season.Spring, Season.Summer, Season.Fall, Season.Winter }.SelectMany(MorrisTrust.Setup),
            job => Assert.Contains(job, ParrotJobs.Supplies.Keys));
}
