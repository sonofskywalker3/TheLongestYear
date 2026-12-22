using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>One kind of supply a parrot job takes.</summary>
public readonly record struct ParrotSupply(string ItemId, int Count);

/// <summary>
/// Year 2's parrot jobs on Ginger Island. The walnuts only hire the parrot; it builds once it has its
/// supplies, which suit the job and are the same every loop. They can be brought a few at a time.
/// Keys are the game's own perch names. A perch without a row here (the first parrot in Leo's hut, the
/// golden parrot, another mod's) builds for its walnuts alone, as the game has it.
/// </summary>
public static class ParrotJobs
{
    private const string Wood = "(O)388", Stone = "(O)390", Hardwood = "(O)709", Fiber = "(O)771", Coal = "(O)382",
        IronBar = "(O)335", GoldBar = "(O)336", IridiumBar = "(O)337", RefinedQuartz = "(O)338",
        CinderShard = "(O)848", DragonTooth = "(O)852", Seaweed = "(O)152", Coconut = "(O)88", Banana = "(O)91";

    public static readonly IReadOnlyDictionary<string, IReadOnlyList<ParrotSupply>> Supplies =
        new Dictionary<string, IReadOnlyList<ParrotSupply>>(StringComparer.Ordinal)
        {
            ["Turtle"] = Job((Seaweed, 30), (Coconut, 5)),
            ["Bridge"] = Job((Wood, 100), (Stone, 50), (Hardwood, 10)),
            ["Trader"] = Job((Wood, 50), (Fiber, 30), (Coal, 5)),
            ["Resort"] = Job((Wood, 200), (Hardwood, 30), (RefinedQuartz, 5)),
            ["House"] = Job((Wood, 150), (Stone, 100), (Hardwood, 10)),
            ["House_Mailbox"] = Job((Wood, 20), (IronBar, 1)),
            ["Obelisk"] = Job((IridiumBar, 5), (DragonTooth, 5), (Banana, 5)),
            ["ParrotPlatforms"] = Job((Hardwood, 10), (GoldBar, 5), (Fiber, 20)),
            ["VolcanoBridge"] = Job((Stone, 50), (Wood, 30), (IronBar, 5)),
            ["VolcanoShortcutOut"] = Job((Stone, 50), (IronBar, 5), (CinderShard, 10)),
        };

    public static bool IsHired(RunState run, string job) => run.ParrotSupplies.ContainsKey(job);

    public static void Hire(RunState run, string job, int walnuts)
    {
        if (!Supplies.ContainsKey(job)) throw new ArgumentException($"No supplies are listed for '{job}'.", nameof(job));
        run.ParrotSupplies.TryAdd(job, new Dictionary<string, int>());
        run.ParrotWalnuts.TryAdd(job, walnuts);
    }

    /// <summary>Walnuts paid for jobs not built yet. The game counts spent walnuts by what stands.</summary>
    public static int WalnutsInHand(RunState run)
        => run.ParrotSupplies.Keys.Where(job => Missing(run, job).Count > 0).Sum(job => run.ParrotWalnuts.GetValueOrDefault(job));

    /// <summary>What the job still lacks, in its listed order. Empty when it can be built.</summary>
    public static IReadOnlyList<ParrotSupply> Missing(RunState run, string job)
    {
        Dictionary<string, int> given = run.ParrotSupplies[job];
        return Supplies[job]
            .Select(s => s with { Count = s.Count - given.GetValueOrDefault(s.ItemId) })
            .Where(s => s.Count > 0).ToList();
    }

    /// <summary>What would be handed over now: everything missing that the player carries.</summary>
    /// <param name="carried">How many of an item id the player carries.</param>
    public static IReadOnlyList<ParrotSupply> Offer(RunState run, string job, Func<string, int> carried)
        => Missing(run, job).Select(s => s with { Count = Math.Min(s.Count, carried(s.ItemId)) })
            .Where(s => s.Count > 0).ToList();

    public static void Give(RunState run, string job, IEnumerable<ParrotSupply> handed)
    {
        Dictionary<string, int> given = run.ParrotSupplies[job];
        foreach (ParrotSupply s in handed)
            given[s.ItemId] = given.GetValueOrDefault(s.ItemId) + s.Count;
    }

    private static IReadOnlyList<ParrotSupply> Job(params (string Id, int Count)[] supplies)
        => supplies.Select(s => new ParrotSupply(s.Id, s.Count)).ToArray();
}
