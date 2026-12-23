using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>Walnuts from one place, in the order they were found.</summary>
/// <param name="Source">The game's own name for the walnut or its puzzle.</param>
/// <param name="Count">How many it gave.</param>
public sealed record WalnutFind(string Source, int Count);

/// <summary>
/// Which walnuts were found, in order, and which are gone for good. Walnuts are puzzles (Jeff, 2026-12-23):
/// a kept parrot job takes the first ones found that loop out of every later loop, as many as it cost, or
/// the easy ones could pay for something new each time and the hard ones would never be needed.
/// </summary>
public static class WalnutLog
{
    public const string GoldenCoconut = "GoldenCoconut";

    /// <summary>What a puzzle gives when it is not one walnut.</summary>
    private static readonly IReadOnlyDictionary<string, int> Worth = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["IslandCenterSkeletonRestored"] = 6, ["IslandSnakeRestored"] = 3, ["IslandWestCavePuzzle"] = 3, ["Mermaid"] = 5,
        ["BananaShrine"] = 3, ["IslandGourmand1"] = 5, ["IslandGourmand2"] = 5, ["IslandGourmand3"] = 5, ["IslandShrinePuzzle"] = 5,
    };

    /// <summary>The walnuts that come a few at a time, and the most each gives.</summary>
    public static readonly IReadOnlyDictionary<string, int> Repeating = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["TigerSlimeNut"] = 1, ["MusselStone"] = 5, ["IslandFarming"] = 5, ["IslandFishing"] = 5, ["VolcanoNormalChest"] = 1,
        ["VolcanoRareChest"] = 1, ["VolcanoBarrel"] = 5, ["VolcanoMining"] = 5, ["VolcanoMonsterDrop"] = 5,
        ["Island_N_BuriedTreasureNut"] = 1, ["Island_W_BuriedTreasureNut"] = 1, ["Island_W_BuriedTreasureNut2"] = 1,
        ["Darts"] = 3, [Birdie] = 5,
    };

    /// <summary>On the game's list of repeating ones, but she gives them all at once and only once.</summary>
    private const string Birdie = "Birdie";

    public static int WorthOf(string source) => Worth.GetValueOrDefault(source, 1);

    /// <summary>Everything found so far: each source and what it has given.</summary>
    /// <param name="collected">The game's list of single walnuts and puzzles.</param>
    /// <param name="repeating">The game's counts of the ones that come a few at a time.</param>
    public static Dictionary<string, int> Now(IEnumerable<string> collected, IEnumerable<KeyValuePair<string, int>> repeating, bool coconutCracked)
    {
        var now = new Dictionary<string, int>(StringComparer.Ordinal);
        // The golden parrot puts every name on both lists, and its counts far over what there is.
        foreach (string source in collected)
            if (!Repeating.ContainsKey(source)) now[source] = WorthOf(source);
        foreach ((string source, int count) in repeating)
            if (Repeating.TryGetValue(source, out int most) && count > 0) now[source] = Math.Min(count, most);
        if (coconutCracked) now[GoldenCoconut] = 1;
        return now;
    }

    /// <summary>The loop's first morning: what is found already is not this loop's.</summary>
    public static void Start(RunState run, Dictionary<string, int> now)
    {
        run.WalnutsAtStart = new Dictionary<string, int>(now, StringComparer.Ordinal);
        run.WalnutsFoundInOrder = new List<WalnutFind>();
    }

    /// <summary>Write down what is new since the last look.</summary>
    public static void Look(RunState run, Dictionary<string, int> now)
    {
        if (run.WalnutsAtStart == null) { Start(run, now); return; }
        foreach ((string source, int count) in now)
        {
            int before = run.WalnutsAtStart.GetValueOrDefault(source) + run.WalnutsFoundInOrder.Where(f => f.Source == source).Sum(f => f.Count);
            if (count > before) run.WalnutsFoundInOrder.Add(new WalnutFind(source, count - before));
        }
    }

    /// <summary>At the end of a loop: each parrot job kept since the last one takes the first walnuts of this
    /// loop, as many as it cost. A puzzle that gives several goes whole, and so does Birdie; what it gave over the cost is in hand
    /// on the first morning (<see cref="LeftOver"/>).</summary>
    public static void TakeForKeeps(MetaState meta, RunState run)
    {
        foreach (ParrotKeep keep in ParrotKeeps.Bought(meta))
            if (!meta.WalnutsKept.ContainsKey(keep.UpgradeId))
                meta.WalnutsKept[keep.UpgradeId] = run.ParrotWalnuts.TryGetValue(keep.Job, out int paid) ? paid : ParrotKeeps.Price(keep, meta);
        int still = meta.WalnutsKept.Values.Sum() - meta.WalnutsTaken.Sum(f => f.Count);
        foreach (WalnutFind find in run.WalnutsFoundInOrder)
        {
            if (still <= 0) return;
            int count = Repeating.ContainsKey(find.Source) && find.Source != Birdie ? Math.Min(find.Count, still) : find.Count;
            meta.WalnutsTaken.Add(find with { Count = count });
            still -= count;
        }
    }

    /// <summary>What each place has given for good.</summary>
    public static Dictionary<string, int> Taken(MetaState meta)
        => meta.WalnutsTaken.GroupBy(f => f.Source, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Sum(f => f.Count), StringComparer.Ordinal);

    /// <summary>Walnuts in hand on the first morning: taken with a puzzle, but not spent by a kept job.</summary>
    public static int LeftOver(MetaState meta) => Math.Max(0, meta.WalnutsTaken.Sum(f => f.Count) - meta.WalnutsKept.Values.Sum());
}
