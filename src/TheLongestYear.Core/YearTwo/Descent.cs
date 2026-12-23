using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>
/// Year 2's ways back down the Skull Cavern. Mr. Qi's totem goes to the deepest 50th floor reached in the
/// loop, and the JP shop keeps that depth through a rewind, one 50 at a time. A kept floor counts as reached.
/// </summary>
public static class Descent
{
    public const int TotemStep = 50;
    /// <summary>The deepest floor a season ever asks for, on Extreme.</summary>
    public const int DeepestKeep = 400;
    public const string KeepPrefix = "keep_cavern_";
    /// <summary>Reach metric: the deepest Skull Cavern floor of this loop. The game's own record goes back to year 1.</summary>
    public const string ReachMetric = "cavern";
    private const long CostPerStep = 200, FirstCost = 400; // stand-ins

    /// <summary>The floor the totem goes to, 0 before the first step.</summary>
    public static int TotemFloor(int deepest) => deepest / TotemStep * TotemStep;

    public static bool TotemDue(RunState run) => !run.QiTotemGiven && TotemFloor(run.SkullFloor) > 0;

    private static IEnumerable<int> KeepFloors => Enumerable.Range(1, DeepestKeep / TotemStep).Select(i => i * TotemStep);

    public static int KeptFloor(MetaState state) => KeepFloors.Where(f => state.HasUpgrade(KeepPrefix + f)).DefaultIfEmpty().Max();

    public static bool IsKeep(string upgradeId) => upgradeId.StartsWith(KeepPrefix, StringComparison.Ordinal);

    public static IEnumerable<UpgradeDefinition> Rows()
        => KeepFloors.Select(floor => new UpgradeDefinition(KeepPrefix + floor, UpgradeCategory.Carryover,
            "upgrade-tpl.keep-cavern.name", "upgrade-tpl.keep-cavern.desc", new Dictionary<string, string> { ["floor"] = floor.ToString() },
            FirstCost + (floor / TotemStep - 1) * CostPerStep, floor == TotemStep ? null : KeepPrefix + (floor - TotemStep),
            metaRequirement: null, runReachRequirement: $"{ReachMetric}:{floor}"));
}
