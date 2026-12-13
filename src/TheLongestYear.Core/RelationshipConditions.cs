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
/// Only the positive form counts. "Not married" (<c>o</c>, <c>!Spouse</c>) is true of a stranger.
/// </summary>
public static class RelationshipConditions
{
    private const char SegmentSeparator = '/';

    // The game matches its one-letter names by exact case ("O" is spouse, "o" is not spouse) and
    // its long names without regard to case.
    private static readonly string[] ShortNames = { "f", "D", "O", "R" };
    private static readonly string[] LongNames = { "Friendship", "Dating", "Spouse", "Roommate" };

    /// <summary>True when any condition in the event key needs a relationship.</summary>
    public static bool NeedsRelationship(string? eventKey)
    {
        if (string.IsNullOrEmpty(eventKey))
            return false;
        string[] segments = eventKey.Split(SegmentSeparator);
        for (int i = 1; i < segments.Length; i++)
        {
            string[] args = segments[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (args.Length > 0 && IsRelationshipName(args[0]))
                return true;
        }
        return false;
    }

    private static bool IsRelationshipName(string name)
    {
        foreach (string known in ShortNames)
            if (string.Equals(name, known, StringComparison.Ordinal))
                return true;
        foreach (string known in LongNames)
            if (string.Equals(name, known, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }
}
