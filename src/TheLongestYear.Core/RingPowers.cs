using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>Rules for the ring powers: shrine boosts that give the effect of a vanilla ring for the
/// rest of the loop. A power is sold once its ring was owned in an earlier loop, each one bought
/// raises the price of the rest, and a bought power is switched off while the same effect is worn.</summary>
public static class RingPowers
{
    /// <summary>Each ring power bought this loop adds this share of the base price to the others.</summary>
    public const double EscalationPerPurchase = 0.25;

    public const string GlowRing = "517";
    public const string MagnetRing = "519";
    public const string IridiumBand = "527";
    public const string GlowstoneRing = "888";

    private const string ObjectQualifier = "(O)";

    /// <summary>Other rings that give a power's whole effect under their own id. Glowstone Ring and
    /// Iridium Band carry the Glow Ring's light and the Magnet Ring's pull. Small Glow and Small
    /// Magnet are weaker and stack with the full rings in vanilla, so they are not listed.</summary>
    private static readonly IReadOnlyDictionary<string, string[]> AlsoCoveredBy = new Dictionary<string, string[]>
    {
        [GlowRing] = new[] { GlowstoneRing, IridiumBand },
        [MagnetRing] = new[] { GlowstoneRing, IridiumBand },
    };

    /// <summary>The catalog's ring power rows, in display order.</summary>
    public static IEnumerable<BoostDefinition> All => BoostCatalog.All.Where(b => b.RingId != null);

    /// <summary>An item id without its object qualifier: "(O)517" and "517" both give "517".</summary>
    public static string Normalize(string itemId)
        => itemId != null && itemId.StartsWith(ObjectQualifier, StringComparison.Ordinal)
            ? itemId.Substring(ObjectQualifier.Length)
            : itemId ?? "";

    /// <summary>Note that the farmer owns this ring in the current loop. Only rings with a power
    /// are kept, and the first loop recorded is never overwritten. True when newly recorded.</summary>
    public static bool Record(MetaState meta, string itemId)
    {
        string ringId = Normalize(itemId);
        if (meta.RingsFirstOwnedLoop.ContainsKey(ringId)) return false;
        if (!All.Any(b => b.RingId == ringId)) return false;
        meta.RingsFirstOwnedLoop[ringId] = meta.CompletedResets;
        return true;
    }

    /// <summary>True when the ring was first owned in a loop before the current one.</summary>
    public static bool IsUnlocked(MetaState meta, string ringId)
        => meta.RingsFirstOwnedLoop.TryGetValue(ringId, out int firstLoop) && firstLoop < meta.CompletedResets;

    /// <summary>True when the worn rings already give this power's effect. <paramref name="wornRingIds"/>
    /// holds both ring slots, with the parts of a combined ring listed one by one.</summary>
    public static bool IsCovered(string ringId, IReadOnlyCollection<string> wornRingIds)
        => CoveringRing(ringId, wornRingIds) != null;

    /// <summary>The worn ring that covers this power (the first match), or null when none does.</summary>
    public static string? CoveringRing(string ringId, IReadOnlyCollection<string> wornRingIds)
    {
        if (wornRingIds.Contains(ringId)) return ringId;
        return AlsoCoveredBy.TryGetValue(ringId, out string[]? others) ? others.FirstOrDefault(wornRingIds.Contains) : null;
    }

    /// <summary>Ring powers bought in the current loop. Loop rows never expire before the rewind,
    /// so the entries on the run record are the count.</summary>
    public static int BoughtThisLoop(RunState run)
        => run.ActiveBoosts.Count(b => Enum.TryParse(b.Id, out BoostId id) && BoostCatalog.Get(id).RingId != null);

    /// <summary>base x (1 + 0.25 x bought), rounded half away from zero.</summary>
    public static long Cost(long baseCost, int boughtThisLoop)
        => (long)Math.Round(baseCost * (1 + EscalationPerPurchase * boughtThisLoop), MidpointRounding.AwayFromZero);
}
