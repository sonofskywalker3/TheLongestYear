using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>The four parts of a Year 2 season, in the order their gatekeepers speak when several fail.</summary>
public enum GatePart { Friends, Morris, SkullCavern, Grandpa }

/// <summary>The core five, each with the hearts held now.</summary>
public readonly record struct FriendHearts(string Name, int Hearts);

/// <summary>Where a Year 2 season stands, today or on its last night.</summary>
/// <param name="HeartsDue">The level the core five and the others are held to this season.</param>
/// <param name="Core">The core five, in their fixed order.</param>
/// <param name="OthersAtLevel">Villagers outside the five at that level or above.</param>
public sealed record SeasonStanding(
    Season Season, int HeartsDue, IReadOnlyList<FriendHearts> Core, int OthersAtLevel,
    bool SiteStopped, int Floor, int FloorDue, CandleTotals Grandpa, CandleTotals GrandpaDue)
{
    public bool Passes(GatePart part) => part switch
    {
        GatePart.Friends => Core.All(f => f.Hearts >= HeartsDue) && OthersAtLevel >= SeasonGate.OthersDue,
        GatePart.Morris => SiteStopped,
        GatePart.SkullCavern => Floor >= FloorDue,
        GatePart.Grandpa => CandleGoals.Met(Grandpa, GrandpaDue),
        _ => throw new ArgumentOutOfRangeException(nameof(part)),
    };

    /// <summary>The parts that fail, in the gatekeepers' order. Empty when the season passes.</summary>
    public IReadOnlyList<GatePart> Failed => Enum.GetValues<GatePart>().Where(p => !Passes(p)).ToList();
}

/// <summary>
/// The Year 2 season gate: friendship, the season's site, Skull Cavern depth and grandpa. All four must
/// pass on the season's last night, and failing any one fails the season.
/// </summary>
public static class SeasonGate
{
    /// <summary>The five the Junimos name (Jeff, 2026-12-22).</summary>
    public static readonly IReadOnlyList<string> CoreFive = new[] { "Emily", "Leah", "Linus", "Willy", "Wizard" };

    public const int OthersDue = 5;
    private const int HeartsPerSeason = 2;
    private const int FloorsPerSeason = 50;
    private const int ExtremeFloorFactor = 2;

    /// <summary>The game numbers the Skull Cavern's floors on from the mine's last one.</summary>
    private const int LastMineFloor = 120;
    /// <summary>The quarry's mine is the same kind of place under a number of its own.</summary>
    private const int QuarryMine = 77377;

    public static int HeartsDue(Season season) => HeartsPerSeason * ((int)season + 1);

    public static int FloorDue(Season season, DifficultyStep level)
        => FloorsPerSeason * ((int)season + 1) * (level == DifficultyStep.Extreme ? ExtremeFloorFactor : 1);

    /// <summary>The Skull Cavern floor of a mine level, 0 for the mine and the quarry.</summary>
    public static int SkullFloor(int mineLevel)
        => mineLevel is > LastMineFloor and not QuarryMine ? mineLevel - LastMineFloor : 0;

    /// <param name="villagers">Everyone who can be befriended in the loaded game.</param>
    /// <param name="points">Friendship points by villager name; a villager not met yet is absent.</param>
    public static SeasonStanding Read(
        RunState run, IReadOnlyCollection<VillagerInfo> villagers, IReadOnlyDictionary<string, int> points,
        int farmerLevel, DifficultyStep level)
    {
        int due = HeartsDue(run.Season);
        int HeartsWith(string name) => points.TryGetValue(name, out int held) ? HeartKeeps.Hearts(held) : 0;
        return new SeasonStanding(
            run.Season, due,
            CoreFive.Select(n => new FriendHearts(n, HeartsWith(n))).ToList(),
            villagers.Select(v => v.Name).Distinct(StringComparer.Ordinal)
                .Count(n => !CoreFive.Contains(n) && HeartsWith(n) >= due),
            run.StoppedSites.Contains(run.Season),
            run.SkullFloor, FloorDue(run.Season, level),
            new CandleTotals(farmerLevel, CandleGoals.HeartsHeld(villagers, points)),
            CandleGoals.Due(run.Season, CandleGoals.FullHearts(villagers)));
    }

    /// <summary>What a Year 2 night does. Only a season's last night is judged.</summary>
    public static RunAction Judge(SeasonStanding standing, int dayOfMonth)
    {
        if (!Calendar.IsMonthEnd(dayOfMonth)) return RunAction.Continue;
        if (standing.Failed.Count > 0) return RunAction.FailReset;
        return standing.Season == Season.Winter ? RunAction.Win : RunAction.AdvanceMonth;
    }
}
