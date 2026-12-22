using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>One villager as the shrine needs them: the internal name friendship is stored under, the
/// name shown to the player, and whether they can be dated.</summary>
public sealed record VillagerInfo(string Name, string DisplayName, bool CanDate);

/// <summary>A villager with the slug their keep ids use.</summary>
public sealed record HeartKeepEntry(string Slug, VillagerInfo Villager)
{
    /// <summary>Hearts that can be kept: the same stops as Keep All Hearts.</summary>
    public int MaxHearts => Villager.CanDate ? HeartKeeps.MaxHeartsDateable : HeartKeeps.MaxHeartsOther;
}

/// <summary>
/// Shrine keeps for hearts, one villager at a time (Jeff, 2026-12-21). Each villager the player has
/// reached a heart with gets a chain <c>keep_heart_&lt;slug&gt;_&lt;n&gt;</c>, one row per heart, bought
/// in order. A row opens once that many hearts were reached with the villager on any loop
/// (<see cref="MetaState.MostHearts"/>, or the hearts held right now). After a rewind the villager
/// starts at the highest heart bought. Villagers come from the loaded game data, so another mod's
/// villager gets rows while that mod is installed; a keep whose villager is gone stays owned and does
/// nothing.
/// </summary>
public static class HeartKeeps
{
    public const string IdPrefix = "keep_heart_";
    public const string ReachMetric = "heart";
    public const int MaxHeartsDateable = 8;
    public const int MaxHeartsOther = 10;

    /// <summary>JP for heart 1; heart n costs n times this.</summary>
    public const long CostPerHeartNumber = 30;

    /// <summary>The same in Year 2 (Jeff, 2026-12-22).</summary>
    public const long YearTwoCostPerHeartNumber = 15;

    /// <summary>The villagers with rows on the loaded save, set by the game side.</summary>
    public static IReadOnlyList<HeartKeepEntry> Current { get; private set; } = Array.Empty<HeartKeepEntry>();

    public static void SetCurrent(IReadOnlyList<HeartKeepEntry> entries) => Current = entries ?? Array.Empty<HeartKeepEntry>();

    public static HeartKeepEntry? BySlug(string? slug)
        => slug == null ? null : Current.FirstOrDefault(e => e.Slug == slug);

    public static long Cost(int heart) => CostPerHeartNumber * heart;

    public static string KeepPrefix(string slug) => IdPrefix + slug + "_";

    public static string KeepId(string slug, int heart) => KeepPrefix(slug) + heart;

    public static int Hearts(int points) => Math.Max(0, points) / AfterWinPowers.PointsPerHeart;

    /// <summary>Raise the record to the hearts held now (name to friendship points). Never lowers it.
    /// True when anything changed.</summary>
    public static bool Record(MetaState meta, IEnumerable<KeyValuePair<string, int>> livePoints)
    {
        bool changed = false;
        foreach (KeyValuePair<string, int> live in livePoints)
        {
            int hearts = Hearts(live.Value);
            if (hearts < 1 || string.IsNullOrEmpty(live.Key)) continue;
            if (meta.MostHearts.TryGetValue(live.Key, out int best) && best >= hearts) continue;
            meta.MostHearts[live.Key] = hearts;
            changed = true;
        }
        return changed;
    }

    /// <summary>The most hearts ever reached with a villager, counting the points held now.</summary>
    public static int Reached(MetaState meta, string name, int livePoints)
        => Math.Max(Hearts(livePoints), meta.MostHearts.TryGetValue(name, out int best) ? best : 0);

    /// <summary>The villagers that get rows: those with at least one heart on record, each once, in
    /// the order given.</summary>
    public static IReadOnlyList<HeartKeepEntry> Select(IEnumerable<VillagerInfo> villagers, MetaState meta)
    {
        var entries = new List<HeartKeepEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (VillagerInfo v in villagers ?? Array.Empty<VillagerInfo>())
        {
            if (v == null || string.IsNullOrWhiteSpace(v.Name)) continue;
            if (!meta.MostHearts.TryGetValue(v.Name, out int best) || best < 1) continue;
            string slug = CustomSkillKeeps.Slug(v.Name);
            if (seen.Add(slug))
                entries.Add(new HeartKeepEntry(slug, v));
        }
        return entries;
    }

    /// <summary>Every row for <paramref name="entries"/>, villager by villager, heart 1 first.</summary>
    public static IEnumerable<UpgradeDefinition> Rows(IEnumerable<HeartKeepEntry> entries)
    {
        foreach (HeartKeepEntry entry in entries)
            for (int heart = 1; heart <= entry.MaxHearts; heart++)
            {
                var tokens = new Dictionary<string, string>
                {
                    ["villager"] = entry.Villager.DisplayName,
                    ["heart"] = heart.ToString(),
                };
                yield return new UpgradeDefinition(
                    KeepId(entry.Slug, heart), UpgradeCategory.Carryover,
                    heart == 1 ? "upgrade-tpl.keep-heart.name-one" : "upgrade-tpl.keep-heart.name",
                    heart == 1 ? "upgrade-tpl.keep-heart.desc-one" : "upgrade-tpl.keep-heart.desc",
                    tokens, Cost(heart), heart == 1 ? null : KeepId(entry.Slug, heart - 1),
                    metaRequirement: null, runReachRequirement: $"{ReachMetric}:{entry.Slug}:{heart}");
            }
    }

    /// <summary>The highest heart bought for <paramref name="entry"/> (0 = none).</summary>
    public static int KeptHearts(MetaState meta, HeartKeepEntry entry)
        => meta.HighestKeptTier(KeepPrefix(entry.Slug), entry.MaxHearts);

    /// <summary>What the rewind gives back: villager name to friendship points, for every villager
    /// with a keep.</summary>
    public static IReadOnlyDictionary<string, int> KeptPoints(MetaState meta, IEnumerable<HeartKeepEntry> entries)
    {
        var kept = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (HeartKeepEntry entry in entries)
        {
            int hearts = KeptHearts(meta, entry);
            if (hearts > 0) kept[entry.Villager.Name] = hearts * AfterWinPowers.PointsPerHeart;
        }
        return kept;
    }
}
