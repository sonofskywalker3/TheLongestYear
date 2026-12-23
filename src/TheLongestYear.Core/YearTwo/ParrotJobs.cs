using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>One kind of supply a parrot job takes, always the whole count at once.</summary>
public readonly record struct ParrotSupply(string ItemId, int Count);

/// <summary>What a parrot job asks for: any <paramref name="Needed"/> of its supplies.</summary>
public sealed record ParrotBundle(int Needed, IReadOnlyList<ParrotSupply> Supplies);

/// <summary>
/// Year 2's parrot jobs on Ginger Island. The walnuts only hire the parrot; it builds once its bundle is
/// filled. The bundles are like the Community Center's (Jeff, 2026-12-23): things from the island, food
/// parrots eat, year 2 crops, and what a finished Community Center makes easy. They are the same every loop.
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

    /// <summary>Nothing a job asks for is behind that job, or behind one that needs it built first.</summary>
    public static readonly IReadOnlyDictionary<string, ParrotBundle> All =
        new Dictionary<string, ParrotBundle>(StringComparer.Ordinal)
        {
            ["Turtle"] = Any(4, (Ginger, 5), (Coconut, 5), (Garlic, 5), (Kale, 5), (Cauliflower, 5), (Rhubarb, 3)),
            ["House"] = Any(4, (Ginger, 10), (GoldenCoconut, 1), (MagmaCap, 3), (CinderShard, 10), (Strawberry, 5), (Cheese, 3)),
            ["Bridge"] = Any(4, (BlueDiscus, 1), (Tilapia, 2), (GoldenCoconut, 2), (Ginger, 10), (MagmaCap, 3), (FireQuartz, 3)),
            ["VolcanoBridge"] = Any(3, (MagmaCap, 5), (CinderShard, 20), (FireQuartz, 5), (LavaEel, 1)),
            ["VolcanoShortcutOut"] = Any(3, (HotPepper, 10), (MagmaCap, 5), (SpicyEel, 1), (DragonTooth, 1)),
            ["Trader"] = Any(4, (SunflowerSeeds, 20), (Sunflower, 5), (Corn, 10), (GoldenCoconut, 2), (RedCabbage, 3), (Artichoke, 3)),
            ["Resort"] = Any(4, (Lionfish, 1), (Pufferfish, 1), (Tuna, 1), (SuperCucumber, 1), (Flounder, 1), (BlueDiscus, 1)),
            ["House_Mailbox"] = Any(2, (Coconut, 5), (Ginger, 5), (TaroRoot, 5)),
            ["ParrotPlatforms"] = Any(5, (Banana, 3), (Mango, 3), (Pineapple, 3), (Apple, 3), (Pomegranate, 3), (Melon, 3), (Grape, 5)),
            ["Obelisk"] = Any(4, (Banana, 5), (Mango, 5), (DragonTooth, 2), (Starfruit, 5), (AncientFruit, 3)),
        };

    public static bool IsHired(RunState run, string job) => run.ParrotSupplies.ContainsKey(job);

    public static void Hire(RunState run, string job, int walnuts)
    {
        if (!All.ContainsKey(job)) throw new ArgumentException($"No supplies are listed for '{job}'.", nameof(job));
        run.ParrotSupplies.TryAdd(job, new Dictionary<string, int>());
        run.ParrotWalnuts.TryAdd(job, walnuts);
    }

    /// <summary>Walnuts paid for jobs not built yet. The game counts spent walnuts by what stands.</summary>
    public static int WalnutsInHand(RunState run)
        => run.ParrotSupplies.Keys.Where(job => !IsFilled(run, job)).Sum(job => run.ParrotWalnuts.GetValueOrDefault(job));

    public static bool IsGiven(RunState run, string job, ParrotSupply supply)
        => run.ParrotSupplies[job].GetValueOrDefault(supply.ItemId) >= supply.Count;

    /// <summary>How many of the supplies were given.</summary>
    public static int Given(RunState run, string job) => All[job].Supplies.Count(s => IsGiven(run, job, s));

    /// <summary>How many more supplies the job takes before it is built.</summary>
    public static int Left(RunState run, string job) => Math.Max(0, All[job].Needed - Given(run, job));

    public static bool IsFilled(RunState run, string job) => Left(run, job) == 0;

    /// <summary>The supplies the job would still take, in its listed order. Empty when it can be built.</summary>
    public static IReadOnlyList<ParrotSupply> Open(RunState run, string job)
        => IsFilled(run, job) ? Array.Empty<ParrotSupply>() : All[job].Supplies.Where(s => !IsGiven(run, job, s)).ToList();

    /// <summary>The supplies the player could hand over now.</summary>
    /// <param name="carried">How many of an item id the player carries.</param>
    public static IReadOnlyList<ParrotSupply> Offer(RunState run, string job, Func<string, int> carried)
        => Open(run, job).Where(s => carried(s.ItemId) >= s.Count).ToList();

    public static void Give(RunState run, string job, ParrotSupply supply)
        => run.ParrotSupplies[job][supply.ItemId] = supply.Count;

    private static ParrotBundle Any(int needed, params (string Id, int Count)[] supplies)
        => new(needed, supplies.Select(s => new ParrotSupply(s.Id, s.Count)).ToArray());
}
