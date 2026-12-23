using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>One kind of supply a parrot job takes, always the whole count at once.</summary>
public readonly record struct ParrotSupply(string ItemId, int Count);

/// <summary>What a parrot job asks for: any <paramref name="Needed"/> of its supplies.
/// In <see cref="ParrotJobs.All"/> a count is what a good week or season of gathering yields, the same measure
/// the Community Center's asks are taken from; <see cref="ParrotJobs.Size"/> turns it into an ask.</summary>
public sealed record ParrotBundle(int Needed, IReadOnlyList<ParrotSupply> Supplies);

/// <summary>
/// Year 2's parrot jobs on Ginger Island. The walnuts only hire the parrot; it builds once its bundle is
/// filled. The bundles are like the Community Center's (Jeff, 2026-12-23): things from the island, food
/// parrots eat, year 2 crops, and what a finished Community Center makes easy. The items are the same every loop, the amounts are not.
/// Keys are the game's own perch names. A perch without a row here (the first parrot in Leo's hut, the
/// golden parrot, another mod's) builds for its walnuts alone, as the game has it.
/// </summary>
public static class ParrotJobs
{
    private const string Coconut = "(O)88", GoldenCoconut = "(O)791", Ginger = "(O)829", MagmaCap = "(O)851", CinderShard = "(O)848",
        DragonTooth = "(O)852", TaroRoot = "(O)830", Banana = "(O)91", Mango = "(O)834", Pineapple = "(O)832",
        Garlic = "(O)248", Kale = "(O)250", Cauliflower = "(O)190", Rhubarb = "(O)252", Strawberry = "(O)400", HotPepper = "(O)260",
        Melon = "(O)254", Corn = "(O)270", RedCabbage = "(O)266", Sunflower = "(O)421", SunflowerSeeds = "(O)431", Artichoke = "(O)274",
        Grape = "(O)398", Starfruit = "(O)268", AncientFruit = "(O)454", Apple = "(O)613", Pomegranate = "(O)637",
        Cheese = "(O)424", SpicyEel = "(O)226", FireQuartz = "(O)82",
        BlueDiscus = "(O)838", Tilapia = "(O)701", LavaEel = "(O)162", Lionfish = "(O)837", Pufferfish = "(O)128", Tuna = "(O)130",
        SuperCucumber = "(O)155", Flounder = "(O)267";

    private const int FewestNeeded = 2;

    /// <summary>The island's own yields are measured (tly_volcanocount, 40 days, 2026-12-23): a climb a day gives
    /// about 28 Magma Caps, 10 Dragon Teeth and over 99 Cinder Shards a week, wild ginger comes up 13 a day,
    /// and 32 palms drop their coconuts one day in twenty. The island's fish are the catch model run on its waters.
    /// Nothing a job asks for is behind that job, or behind one that needs it built first.</summary>
    public static readonly IReadOnlyDictionary<string, ParrotBundle> All =
        new Dictionary<string, ParrotBundle>(StringComparer.Ordinal)
        {
            // Half of what the crops yield: the island farm behind the turtle is Spring's own site.
            ["Turtle"] = Any(4, (Ginger, 50), (Coconut, 20), (Garlic, 50), (Kale, 50), (Cauliflower, 50), (Rhubarb, 50)),
            ["House"] = Any(4, (Ginger, 90), (GoldenCoconut, 4), (MagmaCap, 24), (CinderShard, 99), (Strawberry, 99), (Cheese, 56)),
            ["Bridge"] = Any(4, (BlueDiscus, 57), (Tilapia, 50), (GoldenCoconut, 4), (Ginger, 90), (MagmaCap, 24), (FireQuartz, 18)),
            ["VolcanoBridge"] = Any(3, (MagmaCap, 24), (CinderShard, 99), (FireQuartz, 18), (LavaEel, 8)),
            ["VolcanoShortcutOut"] = Any(3, (HotPepper, 99), (MagmaCap, 24), (SpicyEel, 6), (DragonTooth, 10)),
            ["Trader"] = Any(4, (SunflowerSeeds, 99), (Sunflower, 99), (Corn, 99), (GoldenCoconut, 4), (RedCabbage, 99), (Artichoke, 99)),
            ["Resort"] = Any(4, (Lionfish, 63), (Pufferfish, 12), (Tuna, 28), (SuperCucumber, 23), (Flounder, 28), (BlueDiscus, 57)),
            ["House_Mailbox"] = Any(3, (Coconut, 20), (Ginger, 90), (TaroRoot, 50), (Tuna, 28)),
            ["ParrotPlatforms"] = Any(5, (Banana, 14), (Mango, 14), (Pineapple, 50), (Apple, 14), (Pomegranate, 14), (Melon, 99), (Grape, 99)),
            ["Obelisk"] = Any(4, (Banana, 28), (Mango, 28), (DragonTooth, 10), (Starfruit, 99), (AncientFruit, 5)),
        };

    public static bool IsHired(RunState run, string job) => run.ParrotSupplies.ContainsKey(job);

    /// <summary>What the job asks for this loop at this difficulty: every amount rolled on its own, by the roll a
    /// Community Center ask gets, and as many of its supplies as that difficulty takes.</summary>
    /// <param name="seed">The loop's seed: the same loop always asks the same.</param>
    public static ParrotBundle Size(string job, DifficultyProfile difficulty, int seed)
    {
        ParrotBundle all = All[job];
        var rng = new Random(unchecked(seed * 31 + All.Keys.TakeWhile(k => k != job).Count()));
        int needed = difficulty.RequireAllSlots ? all.Supplies.Count
            : Math.Clamp(all.Needed + difficulty.RequiredSlotsDelta, FewestNeeded, all.Supplies.Count);
        return new ParrotBundle(needed, all.Supplies
            .Select(s => s with { Count = AskBands.Roll(s.Count, difficulty, rng) }).ToArray());
    }

    /// <summary>The job is taken and what it asks for is settled: a later change of difficulty does not move it.</summary>
    public static void Hire(RunState run, string job, int walnuts, DifficultyProfile difficulty)
    {
        if (!All.ContainsKey(job)) throw new ArgumentException($"No supplies are listed for '{job}'.", nameof(job));
        if (!run.ParrotSupplies.TryAdd(job, new Dictionary<string, int>())) return;
        run.ParrotWalnuts[job] = walnuts;
        ParrotBundle asked = Size(job, difficulty, run.Seed);
        run.ParrotAsks[job] = asked.Supplies.ToDictionary(s => s.ItemId, s => s.Count);
        run.ParrotTakes[job] = asked.Needed;
    }

    /// <summary>What a hired job asked for.</summary>
    public static ParrotBundle Asked(RunState run, string job)
        => run.ParrotAsks.TryGetValue(job, out Dictionary<string, int>? asks)
            ? new ParrotBundle(run.ParrotTakes.GetValueOrDefault(job), asks.Select(a => new ParrotSupply(a.Key, a.Value)).ToArray())
            : Size(job, new DifficultyProfile(), run.Seed);

    /// <summary>Walnuts paid for jobs not built yet. The game counts spent walnuts by what stands.</summary>
    public static int WalnutsInHand(RunState run)
        => run.ParrotSupplies.Keys.Where(job => !IsFilled(run, job)).Sum(job => run.ParrotWalnuts.GetValueOrDefault(job));

    public static bool IsGiven(RunState run, string job, ParrotSupply supply)
        => run.ParrotSupplies[job].GetValueOrDefault(supply.ItemId) >= supply.Count;

    /// <summary>How many of the supplies were given.</summary>
    public static int Given(RunState run, string job) => Asked(run, job).Supplies.Count(s => IsGiven(run, job, s));

    /// <summary>How many more supplies the job takes before it is built.</summary>
    public static int Left(RunState run, string job) => Math.Max(0, Asked(run, job).Needed - Given(run, job));

    public static bool IsFilled(RunState run, string job) => Left(run, job) == 0;

    /// <summary>The supplies the job would still take, in its listed order. Empty when it can be built.</summary>
    public static IReadOnlyList<ParrotSupply> Open(RunState run, string job)
        => IsFilled(run, job) ? Array.Empty<ParrotSupply>() : Asked(run, job).Supplies.Where(s => !IsGiven(run, job, s)).ToList();

    /// <summary>The supplies the player could hand over now.</summary>
    /// <param name="carried">How many of an item id the player carries.</param>
    public static IReadOnlyList<ParrotSupply> Offer(RunState run, string job, Func<string, int> carried)
        => Open(run, job).Where(s => carried(s.ItemId) >= s.Count).ToList();

    public static void Give(RunState run, string job, ParrotSupply supply)
        => run.ParrotSupplies[job][supply.ItemId] = supply.Count;

    private static ParrotBundle Any(int needed, params (string Id, int Count)[] supplies)
        => new(needed, supplies.Select(s => new ParrotSupply(s.Id, s.Count)).ToArray());
}
