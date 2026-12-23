using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>The four parts of a Year 2 season, in the order their gatekeepers speak when several fail.</summary>
public enum GatePart { Friends, Morris, SkullCavern, Grandpa }

/// <summary>Where a Year 2 season stands, today or on its last night.</summary>
/// <param name="Teammates">Everyone picked so far, in the order they joined.</param>
/// <param name="TeamDue">How many the season asks for.</param>
public sealed record SeasonStanding(
    Season Season, IReadOnlyList<TeammateHearts> Teammates, int TeamDue,
    bool SiteStopped, int Floor, int FloorDue, CandleTotals Grandpa, CandleTotals GrandpaDue)
{
    /// <summary>Teammates at the level the team is held to.</summary>
    public int TeamReady => Teammates.Count(t => t.Hearts >= Team.HeartsDue);

    public bool Passes(GatePart part) => part switch
    {
        GatePart.Friends => TeamReady == Teammates.Count && Teammates.Count >= TeamDue,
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
    private const int FloorsPerSeason = 50;
    private const int ExtremeFloorFactor = 2;

    /// <summary>The game numbers the Skull Cavern's floors on from the mine's last one.</summary>
    private const int LastMineFloor = 120;
    /// <summary>The quarry's mine is the same kind of place under a number of its own.</summary>
    private const int QuarryMine = 77377;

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
        int HeartsWith(string name) => points.TryGetValue(name, out int held) ? HeartKeeps.Hearts(held) : 0;
        return new SeasonStanding(
            run.Season, run.Team.Select(n => new TeammateHearts(n, HeartsWith(n))).ToList(), Team.SizeDue(run.Season),
            run.StoppedSites.Contains(run.Season),
            run.SkullFloor, FloorDue(run.Season, level),
            new CandleTotals(farmerLevel, CandleGoals.HeartsHeld(villagers, points)),
            CandleGoals.Due(run.Season, CandleGoals.FullHearts(villagers)));
    }

    /// <summary>The player has found out what one part of a season asks. Kept through rewinds.</summary>
    public static void Learn(MetaState meta, GatePart part)
    {
        if (!meta.KnownSeasonParts.Contains(part)) meta.KnownSeasonParts.Add(part);
    }

    /// <summary>Whose failure a failed season is told as: one part only, and one not known yet when there is one.</summary>
    public static GatePart ToldBy(IReadOnlyList<GatePart> failed, ICollection<GatePart> known)
        => failed.Where(p => !known.Contains(p)).Concat(failed).First();

    /// <summary>What a Year 2 night does. Only a season's last night is judged.</summary>
    public static RunAction Judge(SeasonStanding standing, int dayOfMonth)
    {
        if (!Calendar.IsMonthEnd(dayOfMonth)) return RunAction.Continue;
        if (standing.Failed.Count > 0) return RunAction.FailReset;
        return standing.Season == Season.Winter ? RunAction.Win : RunAction.AdvanceMonth;
    }
}
