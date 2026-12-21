namespace TheLongestYear.Core;

/// <summary>Spec section 1. Flat on purpose, not season-scaled (Jeff, 2026-09-28): in Spring one reroll
/// costs more than the week's whole bonus, so paid rerolls are a real choice.</summary>
public static class RerollPricing
{
    public const long BaseCost = 50;
    /// <summary>Doubling stops here so a long reroll streak cannot overflow.</summary>
    public const long MaxCost = 1_000_000;
    private const int MaxDoublings = 40;

    public static long CostOf(RerollMode mode, int rerollsAlreadyThisWeek)
        => CostOf(mode, rerollsAlreadyThisWeek, PriceOverrides.Current);

    /// <summary>The same, with the first re-roll's price read through <paramref name="prices"/>.</summary>
    internal static long CostOf(RerollMode mode, int rerollsAlreadyThisWeek, PriceTable prices)
    {
        if (mode != RerollMode.CostsJp) return 0;
        long first = prices.BaseFor(PriceKeys.Reroll, BaseCost);
        if (first >= MaxCost) return MaxCost;
        int n = System.Math.Clamp(rerollsAlreadyThisWeek, 0, MaxDoublings);
        return System.Math.Min(MaxCost, first << n);
    }
}
