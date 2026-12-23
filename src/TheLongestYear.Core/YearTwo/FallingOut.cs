

namespace TheLongestYear.Core.YearTwo;

/// <summary>
/// Year 2: what a teammate the darkness reached does about it (Jeff, 2026-12-23). The next morning they come
/// to the farm's porch and say why, and then they keep away from the farmer for a while. The hearts are
/// already gone by then (<see cref="Team.HitTonight"/>).
/// </summary>
public static class FallingOut
{
    private const int DaysApart = 7, DaysPerSeason = 28;

    /// <summary>Tonight's falling out: the visit is owed from tomorrow, and the days apart are counted from then.</summary>
    public static void Begin(RunState run, string name)
    {
        run.VisitOwed = name;
        run.ApartUntil[name] = Today(run) + DaysApart;
    }

    /// <summary>The villager keeps away from the farmer today.</summary>
    public static bool IsApart(RunState run, string name) => run.ApartUntil.TryGetValue(name, out int last) && Today(run) <= last;

    /// <summary>Today is the morning they come by, the first of the days apart.</summary>
    public static bool IsFirstDay(RunState run, string name) => run.ApartUntil.TryGetValue(name, out int last) && Today(run) == last - DaysApart + 1;

    /// <summary>Who still has to come by, or null. Someone who has stopped keeping away has nothing left to say.</summary>
    public static string? Visitor(RunState run) => run.VisitOwed is { Length: > 0 } name && IsApart(run, name) ? name : null;

    private static int Today(RunState run) => (int)run.Season * DaysPerSeason + run.DayOfMonth;
}
