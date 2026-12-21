using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace TheLongestYear.Core;

/// <summary>The prices a player set in <c>prices.json</c> (Jeff, 2026-12-21). It holds only the prices
/// the player changed. Each one stands in for the row's Normal price, so the difficulty price factor,
/// the After the Win half price and every ladder that climbs from a base still apply on top.
/// Immutable: a new file means a new table.</summary>
public sealed class PriceTable
{
    /// <summary>The most a price may be set to. Keeps every later multiplication inside a long.</summary>
    public const long MaxPrice = 1_000_000;

    public static readonly PriceTable Empty = new(new Dictionary<string, long>());

    private readonly IReadOnlyDictionary<string, long> _prices;

    private PriceTable(IReadOnlyDictionary<string, long> prices) => _prices = prices;

    public int Count => _prices.Count;

    public bool Has(string key) => key != null && _prices.ContainsKey(key);

    /// <summary>The player's price for <paramref name="key"/>, or <paramref name="normal"/> when the
    /// file does not name it.</summary>
    public long BaseFor(string key, long normal)
        => key != null && _prices.TryGetValue(key, out long price) ? price : normal;

    /// <summary>Builds the table from the file's entries. A price below zero or above
    /// <see cref="MaxPrice"/> is left out and its key returned in <paramref name="refused"/>.
    /// Zero is allowed: the row is free. Keys are matched exactly.</summary>
    public static PriceTable From(IEnumerable<KeyValuePair<string, long>> entries, out IReadOnlyList<string> refused)
    {
        if (entries == null) throw new ArgumentNullException(nameof(entries));
        var kept = new Dictionary<string, long>(StringComparer.Ordinal);
        var bad = new List<string>();
        foreach (KeyValuePair<string, long> entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Key)) continue;
            if (entry.Value < 0 || entry.Value > MaxPrice) bad.Add(entry.Key);
            else kept[entry.Key] = entry.Value;
        }
        refused = bad;
        return kept.Count == 0 ? Empty : new PriceTable(kept);
    }

    /// <summary>Reads the text of <c>prices.json</c>: one object, each key a row and each value a whole
    /// number of JP. Comments and a trailing comma are allowed. A value that is not a whole number is
    /// refused like a price out of range. Text that is not such an object gives the empty table and says
    /// why in <paramref name="error"/>; nothing is thrown, because a bad file must not stop the game.</summary>
    public static PriceTable Parse(string json, out IReadOnlyList<string> refused, out string? error)
    {
        error = null;
        var entries = new List<KeyValuePair<string, long>>();
        var notNumbers = new List<string>();
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json ?? "", ReadOptions);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                refused = notNumbers;
                error = "the file must hold one { } block of \"id\": price lines";
                return Empty;
            }
            foreach (JsonProperty line in doc.RootElement.EnumerateObject())
            {
                if (line.Value.ValueKind == JsonValueKind.Number && line.Value.TryGetInt64(out long price))
                    entries.Add(new KeyValuePair<string, long>(line.Name, price));
                else
                    notNumbers.Add(line.Name);
            }
        }
        catch (JsonException ex)
        {
            refused = notNumbers;
            error = ex.Message;
            return Empty;
        }
        PriceTable table = From(entries, out IReadOnlyList<string> outOfRange);
        refused = notNumbers.Concat(outOfRange).ToList();
        return table;
    }

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The keys in the file that name nothing sold right now (a typo, a renamed or removed
    /// row, or a row of a mod that is not installed), sorted. They do nothing; the caller says so.</summary>
    public IReadOnlyList<string> UnknownKeys(IEnumerable<string> knownKeys)
    {
        var known = new HashSet<string>(knownKeys, StringComparer.Ordinal);
        return _prices.Keys.Where(k => !known.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
    }
}

/// <summary>The table every price is read through. Set once when the mod loads the player's file;
/// <see cref="PriceTable.Empty"/> until then, and in tests.</summary>
public static class PriceOverrides
{
    public static PriceTable Current { get; private set; } = PriceTable.Empty;

    public static void Use(PriceTable table) => Current = table ?? PriceTable.Empty;
}

/// <summary>One line of the list the mod writes for players to copy from.</summary>
public sealed record PriceReferenceRow(string Key, string Name, long NormalPrice);

/// <summary>The names a price goes by in the player's file. An upgrade goes by its own id.</summary>
public static class PriceKeys
{
    public const string Reroll = "reroll";
    private const string BanishPrefix = "banish_";
    private const string BoostPrefix = "boost_";
    private const string BoostNameKeyPrefix = "boost.";
    private const string NameKeySuffix = ".name";

    /// <summary>The key of banish step <paramref name="step"/>, counted from 1.</summary>
    public static string Banish(int step) => BanishPrefix + step;

    /// <summary>"boost_rain_dance" for the row whose name key is "boost.rain_dance.name".</summary>
    public static string Boost(BoostDefinition def)
    {
        string name = def.NameKey;
        if (name.StartsWith(BoostNameKeyPrefix, StringComparison.Ordinal) && name.EndsWith(NameKeySuffix, StringComparison.Ordinal))
            name = name.Substring(BoostNameKeyPrefix.Length, name.Length - BoostNameKeyPrefix.Length - NameKeySuffix.Length);
        return BoostPrefix + name;
    }

    /// <summary>A boost whose price is worked out from a keep's price (Crash Course, Elevator Pass)
    /// has no price of its own to set.</summary>
    public static bool IsComputed(BoostDefinition def) => def.Id is BoostId.CrashCourse or BoostId.ElevatorPass;

    /// <summary>Every price a player can set, with its Normal price: the upgrades on sale right now
    /// (rows other mods' skills and books add included), the boosts with a price of their own, the
    /// first re-roll and each banish step. A Gift of the Junimos is listed at the ladder's first step.</summary>
    public static IReadOnlyList<PriceReferenceRow> Reference()
    {
        var rows = new List<PriceReferenceRow>();
        foreach (UpgradeDefinition u in UpgradeCatalog.All)
            rows.Add(new PriceReferenceRow(u.Id, u.DisplayName, GiftLadder.IsGift(u) ? GiftLadder.BaseCost : u.Cost));
        foreach (BoostDefinition b in BoostCatalog.All)
            if (!IsComputed(b))
                rows.Add(new PriceReferenceRow(Boost(b), Strings.Get(b.NameKey), b.Cost));
        rows.Add(new PriceReferenceRow(Reroll, Reroll, RerollPricing.BaseCost));
        for (int step = 1; step <= BanishLadder.Costs.Count; step++)
            rows.Add(new PriceReferenceRow(Banish(step), Banish(step), BanishLadder.Costs[step - 1]));
        return rows;
    }
}
