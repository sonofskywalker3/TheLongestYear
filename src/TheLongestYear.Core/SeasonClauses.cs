using System;
using System.Collections.Generic;
using System.Text;

namespace TheLongestYear.Core;

/// <summary>What a Condition says about the calendar season.</summary>
public enum SeasonVerdict
{
    /// <summary>No clause the reader understands names a season: any season, as far as we know.</summary>
    Unknown,
    /// <summary>The row can only fire in <see cref="SeasonReading.Seasons"/>.</summary>
    Seasons,
    /// <summary>The season clauses rule out every season: the row never fires.</summary>
    Impossible,
}

/// <summary>Whose season a spawn row's location follows, as GameLocation.GetSeason resolves it
/// (map SeasonOverride property, then the location context's SeasonOverride, then the parent
/// location, then the calendar).</summary>
public enum SeasonSource
{
    /// <summary>Resolved, and no override anywhere in the chain: the location's season is the calendar's.</summary>
    Calendar,
    /// <summary>An override pins the location's season (the island's Summer).</summary>
    Own,
    /// <summary>Not resolved (map not loaded, an invalid override value, the shared Default entry):
    /// never assumed to be the calendar.</summary>
    Unknown,
}

/// <summary>A Condition's season verdict, with the allowed seasons (calendar order) when it is
/// <see cref="SeasonVerdict.Seasons"/>, and empty otherwise.</summary>
public readonly record struct SeasonReading(SeasonVerdict Verdict, IReadOnlyList<Season> Seasons)
{
    public static readonly SeasonReading Unknown = new(SeasonVerdict.Unknown, Array.Empty<Season>());
    public static readonly SeasonReading Impossible = new(SeasonVerdict.Impossible, Array.Empty<Season>());
}

/// <summary>Reads the season clauses of a game state query the way the game evaluates them
/// (GameStateQuery.cs): the string is a comma-separated AND split by ArgUtility.SplitQuoteAware,
/// each clause is split on spaces with quotes removed, and a leading '!' negates that one clause.
///
/// Only the real season queries are read; every other query, ANY included, says nothing about
/// seasons and is skipped:
/// <list type="bullet">
/// <item><c>SEASON a [b...]</c>: arguments parse as the Season enum (a name or 0-3), as
/// ArgUtility.TryGetEnum does. Negated, its seasons are removed.</item>
/// <item><c>SEASON_DAY season day [season day...]</c>: true on one day of the named seasons, so
/// positive it narrows to those seasons. Negated it only removes single days, so it is skipped.</item>
/// <item><c>LOCATION_SEASON &lt;loc&gt; a [b...]</c>, only for <c>Here</c> / <c>Target</c> (the
/// row's own location; another map's season can differ from the calendar, e.g. IslandSouth).
/// The game compares the arguments to the season KEY as strings, so only names count:
/// "LOCATION_SEASON Here 1" never matches. Here / Target read the location's OWN season
/// (GameLocation.GetSeason honours a context or map SeasonOverride, e.g. the island's Summer), so
/// for a row at an overridden location LOCATION_SEASON gives no signal at all.</item>
/// </list>
/// A clause the game would reject (a SEASON argument that is not a season, an odd SEASON_DAY
/// pair) and a positive LOCATION_SEASON naming no season are skipped rather than read as
/// impossible: we do not drop a row on a guess. For the same reason a row is only
/// <see cref="SeasonVerdict.Impossible"/> when its calendar clauses (SEASON / SEASON_DAY) alone
/// rule out every season; when a LOCATION_SEASON clause takes part in the contradiction the
/// calendar clauses' seasons are kept (or Unknown when there are none).</summary>
public static class SeasonClauses
{
    private const string SeasonQuery = "SEASON";
    private const string SeasonDayQuery = "SEASON_DAY";
    private const string LocationSeasonQuery = "LOCATION_SEASON";
    private const string PassiveFestivalOpenQuery = "IS_PASSIVE_FESTIVAL_OPEN";
    private const string HereLocation = "Here";
    private const string TargetLocation = "Target";
    private const char NegationPrefix = '!';
    private const char Quote = '"';
    private const char Escape = '\\';
    private const char ClauseSeparator = ',';
    private const char ArgSeparator = ' ';

    private static readonly Season[] AllSeasons = { Season.Spring, Season.Summer, Season.Fall, Season.Winter };

    /// <summary>True when the condition has an un-negated top-level clause whose query key is one of
    /// <paramref name="closedQueries"/> (a layer's ClosedQueries): the row can never hold in a loop. A
    /// negated clause and a clause inside an <c>ANY</c> are left alone, so this only ever removes a row.</summary>
    public static bool NamesClosedQuery(string? condition, IReadOnlySet<string>? closedQueries)
    {
        if (string.IsNullOrWhiteSpace(condition) || closedQueries == null || closedQueries.Count == 0) return false;
        foreach (string clause in Split(condition))
        {
            string trimmed = clause.Trim();
            if (trimmed.Length == 0 || trimmed[0] == NegationPrefix) continue;
            string[] tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (closedQueries.Contains(tokens[0])) return true;
        }
        return false;
    }

    /// <summary>Splits a Condition into its top-level clauses on commas outside double quotes,
    /// keeping quotes and escapes (GameStateQuery.SplitRaw). A backslash-escaped quote (\") does
    /// not open or close a quoted section, so a quoted ANY argument never leaks into the outer AND.</summary>
    public static IEnumerable<string> Split(string condition)
    {
        int start = 0;
        bool quoted = false;
        for (int i = 0; i < condition.Length; i++)
        {
            char c = condition[i];
            if (c == Escape && i + 1 < condition.Length && condition[i + 1] == Quote) { i++; continue; }
            if (c == Quote) quoted = !quoted;
            else if (c == ClauseSeparator && !quoted)
            {
                yield return condition.Substring(start, i - start);
                start = i + 1;
            }
        }
        yield return condition.Substring(start);
    }

    /// <summary>Splits one clause into its arguments on spaces outside quotes, removing the quotes
    /// and turning \" into a literal quote (ArgUtility.SplitBySpaceQuoteAware).</summary>
    public static IReadOnlyList<string> Args(string clause)
    {
        var args = new List<string>();
        var current = new StringBuilder();
        bool quoted = false, inArg = false;
        for (int i = 0; i < clause.Length; i++)
        {
            char c = clause[i];
            if (c == Escape && i + 1 < clause.Length && clause[i + 1] == Quote) { current.Append(Quote); inArg = true; i++; continue; }
            if (c == Quote) { quoted = !quoted; inArg = true; continue; }
            if (c == ArgSeparator && !quoted)
            {
                if (inArg && current.Length > 0) args.Add(current.ToString());
                current.Clear();
                inArg = false;
                continue;
            }
            current.Append(c);
            inArg = true;
        }
        if (current.Length > 0) args.Add(current.ToString());
        return args;
    }

    /// <summary>The season verdict of a whole Condition: positive season clauses intersect,
    /// negated SEASON / LOCATION_SEASON clauses subtract, everything else is skipped.
    /// <paramref name="locationHasOwnSeason"/>: the row's location overrides its season (context or
    /// map SeasonOverride), so LOCATION_SEASON Here / Target says nothing about the calendar.</summary>
    public static SeasonReading Read(string? condition, bool locationHasOwnSeason = false)
    {
        if (string.IsNullOrWhiteSpace(condition)) return SeasonReading.Unknown;
        HashSet<Season>? calendar = null;   // SEASON / SEASON_DAY only
        HashSet<Season>? allowed = null;    // every season clause read
        foreach (string clause in Split(condition))
        {
            IReadOnlyList<string> args = Args(clause.Trim());
            if (args.Count == 0) continue;
            string key = args[0];
            bool negated = key.Length > 1 && key[0] == NegationPrefix;
            if (negated) key = key.Substring(1);

            bool locationQuery = string.Equals(key, LocationSeasonQuery, StringComparison.OrdinalIgnoreCase);
            if (locationQuery && locationHasOwnSeason) continue;
            HashSet<Season>? named = NamedSeasons(key, args, negated);
            if (named == null) continue;
            allowed = Combine(allowed, named, negated);
            if (!locationQuery) calendar = Combine(calendar, named, negated);
        }
        if (allowed == null) return SeasonReading.Unknown;
        if (allowed.Count == 0)
        {
            // Only the calendar clauses can prove a row never fires; a LOCATION_SEASON clause in
            // the contradiction may be reading a season the model cannot see.
            if (calendar == null) return SeasonReading.Unknown;
            if (calendar.Count == 0) return SeasonReading.Impossible;
            allowed = calendar;
        }
        var ordered = new List<Season>();
        foreach (Season s in AllSeasons)
            if (allowed.Contains(s)) ordered.Add(s);
        return new SeasonReading(SeasonVerdict.Seasons, ordered);
    }

    private static HashSet<Season> Combine(HashSet<Season>? set, HashSet<Season> named, bool negated)
    {
        if (negated)
        {
            set = set == null ? new HashSet<Season>(AllSeasons) : new HashSet<Season>(set);
            set.ExceptWith(named);
            return set;
        }
        if (set == null) return new HashSet<Season>(named);
        set = new HashSet<Season>(set);
        set.IntersectWith(named);
        return set;
    }

    /// <summary>One step of GameLocation.GetSeason's chain, for one location: its map's
    /// SeasonOverride property value (null when unset) and whether its location context sets a
    /// SeasonOverride. Returns <see cref="SeasonSource.Own"/> for a valid map override (a season
    /// name or 0-3, as Utility.TryParseEnum reads it) or a context override,
    /// <see cref="SeasonSource.Unknown"/> for a nonempty map value that is not a season (the game
    /// logs it and moves on; we do not guess), and null when this location sets nothing and the
    /// parent decides.</summary>
    public static SeasonSource? OverrideStep(string? mapSeasonOverride, bool contextHasSeasonOverride)
    {
        if (!string.IsNullOrWhiteSpace(mapSeasonOverride))
            return TryParseSeasonEnum(mapSeasonOverride.Trim(), out _) ? SeasonSource.Own : SeasonSource.Unknown;
        return contextHasSeasonOverride ? SeasonSource.Own : null;
    }

    /// <summary>The festival ids of the top-level, non-negated <c>IS_PASSIVE_FESTIVAL_OPEN &lt;id&gt;</c>
    /// clauses, in order. Never looks inside ANY or another query's quoted arguments.</summary>
    public static IEnumerable<string> PassiveFestivalsRequired(string? condition)
    {
        if (string.IsNullOrWhiteSpace(condition)) yield break;
        foreach (string clause in Split(condition))
        {
            IReadOnlyList<string> args = Args(clause.Trim());
            if (args.Count > 1 && string.Equals(args[0], PassiveFestivalOpenQuery, StringComparison.OrdinalIgnoreCase))
                yield return args[1];
        }
    }

    /// <summary>The seasons one season query names, or null when the clause is not one we read
    /// (see the class comment).</summary>
    private static HashSet<Season>? NamedSeasons(string key, IReadOnlyList<string> args, bool negated)
    {
        var seasons = new HashSet<Season>();
        if (string.Equals(key, SeasonQuery, StringComparison.OrdinalIgnoreCase))
        {
            for (int i = 1; i < args.Count; i++)
            {
                if (!TryParseSeasonEnum(args[i], out Season s)) return null;   // the game errors
                seasons.Add(s);
            }
            return seasons.Count > 0 ? seasons : null;
        }
        if (string.Equals(key, SeasonDayQuery, StringComparison.OrdinalIgnoreCase))
        {
            if (negated || args.Count < 3 || args.Count % 2 == 0) return null;
            for (int i = 1; i + 1 < args.Count; i += 2)
            {
                if (!TryParseSeasonEnum(args[i], out Season s) || !int.TryParse(args[i + 1], out _)) return null;
                seasons.Add(s);
            }
            return seasons;
        }
        if (string.Equals(key, LocationSeasonQuery, StringComparison.OrdinalIgnoreCase))
        {
            if (args.Count < 3) return null;
            if (!string.Equals(args[1], HereLocation, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(args[1], TargetLocation, StringComparison.OrdinalIgnoreCase))
                return null;
            for (int i = 2; i < args.Count; i++)
                if (TryParseSeasonName(args[i], out Season s))
                    seasons.Add(s);
            if (seasons.Count == 0) return null;   // never matches when positive, removes nothing when negated
            return seasons;
        }
        return null;
    }

    /// <summary>A SEASON argument as ArgUtility.TryGetEnum reads it: a name or a defined number
    /// (0-3). Enum.TryParse alone would also accept any other integer.</summary>
    private static bool TryParseSeasonEnum(string token, out Season season)
        => Enum.TryParse(token, ignoreCase: true, out season) && Enum.IsDefined(typeof(Season), season);

    /// <summary>True only for a season name (spring, summer, fall, winter, any case): the strings
    /// LOCATION_SEASON compares against.</summary>
    private static bool TryParseSeasonName(string token, out Season season)
    {
        foreach (Season s in AllSeasons)
            if (string.Equals(token, s.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                season = s;
                return true;
            }
        season = default;
        return false;
    }
}
