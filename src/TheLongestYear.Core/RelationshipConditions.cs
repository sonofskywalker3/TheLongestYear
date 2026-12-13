using System;

namespace TheLongestYear.Core;

/// <summary>
/// Reads the relationship a Data/Events key asks for: friendship points, dating, marriage or a
/// roommate. The rewind takes every relationship back to nothing, so a scene that needed one must
/// be watchable again as it is rebuilt. Dating and marriage matter as much as points: Defense
/// Division marks "dating Edward" and "married to Edward" with hidden scenes keyed on
/// <c>D Edward</c> and <c>O Edward</c> alone and turns them into story flags, so with those kept
/// as seen its story had already moved on when the next loop began (mjlol73, Nexus posts, 2026-12-13).
///
/// Only a condition a stranger fails counts. "Not married" (<c>o</c>, <c>!Spouse</c>) is true of a
/// stranger; its own negation (<c>!o</c>) is marriage again.
/// </summary>
public static class RelationshipConditions
{
    private const char SegmentSeparator = '/';

    // The game matches its one-letter names by exact case ("O" is spouse, "o" is not spouse) and
    // its long names without regard to case.
    private static readonly string[] ShortNames = { "f", "D", "O", "R" };
    private static readonly string[] LongNames = { "Friendship", "Dating", "Spouse", "Roommate" };
    private static readonly string[] ShortNotNames = { "o", "Rf" };
    private static readonly string[] LongNotNames = { "NotSpouse", "NotRoommate" };

    private const char Negation = '!';
    private const char QuerySeparator = ',';
    private static readonly string[] ShortQueryNames = { "G" };
    private static readonly string[] LongQueryNames = { "GameStateQuery" };
    private static readonly string[] RelationshipQueries =
        { "PLAYER_HEARTS", "PLAYER_FRIENDSHIP_POINTS", "PLAYER_NPC_RELATIONSHIP" };

    /// <summary>True when any condition in the event key needs a relationship.</summary>
    public static bool NeedsRelationship(string? eventKey)
    {
        if (string.IsNullOrEmpty(eventKey))
            return false;
        string[] segments = eventKey.Split(SegmentSeparator);
        for (int i = 1; i < segments.Length; i++)
            if (SegmentNeedsRelationship(segments[i].Trim()))
                return true;
        return false;
    }

    private static bool SegmentNeedsRelationship(string segment)
    {
        bool negated = segment.StartsWith(Negation);
        string condition = negated ? segment.Substring(1) : segment;
        string[] parts = condition.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return false;
        string name = parts[0];
        if (negated)
            return IsNamed(name, ShortNotNames, LongNotNames);
        if (IsNamed(name, ShortNames, LongNames))
            return true;
        return parts.Length > 1 && IsNamed(name, ShortQueryNames, LongQueryNames)
            && QueryNeedsRelationship(parts[1]);
    }

    /// <summary>A game state query's conditions all have to hold, so one relationship among them is enough.</summary>
    private static bool QueryNeedsRelationship(string query)
    {
        foreach (string part in query.Split(QuerySeparator))
        {
            string name = part.Trim(' ', '"').Split(' ', 2)[0];
            if (IsNamed(name, Array.Empty<string>(), RelationshipQueries))
                return true;
        }
        return false;
    }

    private static bool IsNamed(string name, string[] exact, string[] anyCase)
    {
        foreach (string known in exact)
            if (string.Equals(name, known, StringComparison.Ordinal))
                return true;
        foreach (string known in anyCase)
            if (string.Equals(name, known, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
