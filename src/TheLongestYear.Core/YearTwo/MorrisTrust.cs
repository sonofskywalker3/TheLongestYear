using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>What Morris does with something held out to him.</summary>
public enum MorrisAnswer
{
    /// <summary>He has no use for it and gives it back.</summary>
    HandsBack,
    /// <summary>It is one of the few things he cares about this week. He keeps it.</summary>
    Keeps,
    /// <summary>It is what the site's reveal named, and he trusts the farmer enough: the site is stopped.</summary>
    CallsItOff,
}

/// <summary>
/// Morris on the island (the friendly way to stop a site). His trust starts at nothing every loop, and the
/// game never shows it or what he likes. What he cares about changes each week and is the same in every loop,
/// so only what the player learned carries over.
/// </summary>
public static class MorrisTrust
{
    // Stand-in numbers until this has been played.
    private const int Talk = 5, Reply = 15, Gift = 30, GiftsAWeek = 2, TrustPerSite = 100;

    /// <summary>What a friendly stop needs. It climbs through the year.</summary>
    public static int Due(Season site) => TrustPerSite * ((int)site + 1);

    // One of each a week. The lists differ in length, so the same three do not come round together in a year.
    private static readonly string[] Dishes = { "(O)206", "(O)198", "(O)211", "(O)215", "(O)196", "(O)201", "(O)200" };
    private static readonly string[] Treats = { "(O)395", "(O)88", "(O)346", "(O)91", "(O)614" };
    private static readonly string[] Keepsakes = { "(O)392", "(O)103", "(O)797", "(O)394" };

    /// <summary>The few things he cares about in a week of the year.</summary>
    public static IReadOnlyList<string> Wants(int week)
        => new[] { Dishes[week % Dishes.Length], Treats[week % Treats.Length], Keepsakes[week % Keepsakes.Length] };

    /// <summary>What each site's reveal says he would like.</summary>
    public static string SiteGift(Season site) => site switch
    {
        Sites.Farm => "(O)906",     // Poi
        Sites.Cove => "(O)166",     // Treasure Chest
        Sites.Volcano => "(O)903",  // Ginger Ale
        Sites.Cavern => "(O)386",   // Iridium Ore, sent in as the impure sample
        _ => throw new ArgumentOutOfRangeException(nameof(site)),
    };

    /// <summary>The parrot jobs that must stand before Morris shows himself at a site.</summary>
    public static IReadOnlyList<string> Setup(Season site) => site switch
    {
        Sites.Farm => new[] { "Turtle", "Trader" },
        Sites.Cove => new[] { "Resort" },
        Sites.Volcano => new[] { "VolcanoBridge" },
        _ => Array.Empty<string>(),
    };

    public static bool Meets(RunState run, Func<string, bool> built) => Setup(run.Season).All(built);

    /// <summary>A word with him, once a day.</summary>
    /// <returns>False when they already spoke today.</returns>
    public static bool Talked(RunState run, int today)
    {
        if (run.MorrisTalkedDay == today) return false;
        run.MorrisTalkedDay = today;
        run.MorrisTrust += Talk;
        return true;
    }

    /// <summary>An answer to one of his questions.</summary>
    public static void Replied(RunState run, bool respected)
        => run.MorrisTrust = Math.Max(0, run.MorrisTrust + (respected ? Reply : -Reply));

    /// <summary>Something is held out to him. Only a thing he keeps, or the site's gift when he takes it, is used up.</summary>
    public static MorrisAnswer Offer(RunState run, string itemId)
    {
        if (run.RevealedSites.Contains(run.Season) && Sites.Open(run, run.Season) && itemId == SiteGift(run.Season))
        {
            if (run.MorrisTrust < Due(run.Season)) return MorrisAnswer.HandsBack;
            run.FriendlySites.Add(run.Season);
            Sites.Stop(run, run.Season);
            return MorrisAnswer.CallsItOff;
        }
        int week = run.WeekOfYear;
        if (!Wants(week).Contains(itemId)) return MorrisAnswer.HandsBack;
        if (run.MorrisGiftWeek != week) { run.MorrisGiftWeek = week; run.MorrisGifts = 0; }
        if (run.MorrisGifts >= GiftsAWeek) return MorrisAnswer.HandsBack;
        run.MorrisGifts++;
        run.MorrisTrust += Gift;
        return MorrisAnswer.Keeps;
    }
}
