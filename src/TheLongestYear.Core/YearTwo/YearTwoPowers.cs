using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>The powers only a Year 2 farm's JP shop sells.</summary>
public static class YearTwoPowers
{
    /// <summary>Every floor of the Skull Cavern opens with a hole on it.</summary>
    public const string Holes = "cavern_holes";
    /// <summary>Nobody's hearts fade for not being spoken to.</summary>
    public const string HeartsStay = "hearts_no_fade";

    // Stand-in prices until the economy is tuned.
    private static readonly IReadOnlyDictionary<string, long> Costs = new Dictionary<string, long> { [Holes] = 1500, [HeartsStay] = 750 };

    public static IEnumerable<UpgradeDefinition> Rows()
        => Costs.Select(c => new UpgradeDefinition(c.Key, UpgradeCategory.Efficiency, c.Value, prerequisiteId: null, metaRequirement: null, runReachRequirement: null));

    public static bool Is(string upgradeId) => Costs.ContainsKey(upgradeId);
}
