using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core.YearTwo;

/// <summary>A teammate and the hearts held with them now.</summary>
public readonly record struct TeammateHearts(string Name, int Hearts);

/// <summary>
/// Year 2's team (Jeff, 2026-12-22). The Junimos ask for one teammate on the first day of each season, and
/// a teammate stays until the loop ends. The Wizard stands with the farmer without being asked: he is never
/// picked, held to a heart level or reached by the darkness. Everyone picked must be at
/// <see cref="HeartsDue"/> hearts on every season's last night. In Summer and Fall the darkness takes hearts
/// from one of them. How many depends on the villager, and nothing in the game says which kind they are.
/// </summary>
public static class Team
{
    public const string Free = "Wizard";
    public const int HeartsDue = 6;
    public const int PointsPerHeart = 250;
    private const int FirstHitDay = 2, HitDays = 6;
    private const int DaySalt = 0x7EA1, WhoSalt = 0x7EA2;

    /// <summary>In tune with nature.</summary>
    private static readonly IReadOnlySet<string> InTune = new HashSet<string>(StringComparer.Ordinal) { "Emily", "Leah", "Linus", "Willy" };

    /// <summary>Have a darkness of their own behind them.</summary>
    private static readonly IReadOnlySet<string> Tested = new HashSet<string>(StringComparer.Ordinal) { "Elliott", "Shane", "Leo", "Kent", "Krobus" };

    /// <summary>Hearts the darkness takes from this villager.</summary>
    public static int HeartsTaken(string name) => InTune.Contains(name) ? 2 : Tested.Contains(name) ? 4 : 6;

    /// <summary>Teammates a season asks for: one more each season.</summary>
    public static int SizeDue(Season season) => (int)season + 1;

    /// <summary>The Junimos still have to be told who joins this season.</summary>
    public static bool PickDue(RunState run) => run.Team.Count < SizeDue(run.Season);

    public static bool CanPick(RunState run, string name) => name != Free && !run.Team.Contains(name);

    public static bool Pick(RunState run, string name)
    {
        if (!PickDue(run) || !CanPick(run, name)) return false;
        run.Team.Add(name);
        return true;
    }

    /// <summary>The first night of the season the darkness can reach the team. It waits for someone with a heart to take.</summary>
    public static int HitDay(int seed, Season season) => FirstHitDay + RollSeed.Mix(seed, DaySalt, (int)season) % HitDays;

    /// <summary>Who the darkness reaches tonight, or null. Once in Summer and once in Fall.</summary>
    public static string? HitTonight(RunState run, Func<string, int> heartsWith)
    {
        if (run.Season is not (Season.Summer or Season.Fall) || run.TeamHits.Contains(run.Season)
            || run.DayOfMonth < HitDay(run.Seed, run.Season)) return null;
        List<string> reachable = run.Team.Where(name => heartsWith(name) > 0).ToList();
        if (reachable.Count == 0) return null;
        run.TeamHits.Add(run.Season);
        return reachable[RollSeed.Mix(run.Seed, WhoSalt, (int)run.Season) % reachable.Count];
    }

    public static int PointsAfterHit(string name, int points) => Math.Max(0, points - HeartsTaken(name) * PointsPerHeart);
}
