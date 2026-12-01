using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Shrine keeps for every power book another mod adds (mjlol73, Nexus 2026-12-01; universal like
/// <see cref="CustomSkillKeeps"/>, no per-mod list). The game treats any object in the book category as
/// a book: reading it raises the stat named after its item id (Object.readBook), and that stat is the
/// power. The rewind wipes stats by default, so a kept book is that stat set back to 1, the same as the
/// vanilla Keep &lt;book&gt; rows (<see cref="BookKeepTable"/>).
///
/// One row per book, <c>keep_modbook_&lt;slug&gt;</c> with the slug <see cref="CustomSkillKeeps.Slug"/>
/// makes from the item id, so a keep stays tied to its book whatever else is installed. The rows come
/// from the object data on the loaded save, so they exist only while the book does; a bought keep whose
/// book is gone stays owned and does nothing. The row shows once the book is read in a loop (the
/// vanilla "book" reach, keyed by the item id).
/// </summary>
public static class CustomBookKeeps
{
    public const string IdPrefix = "keep_modbook_";

    /// <summary>The game's book category (Object.booksCategory).</summary>
    public const int BookCategory = -102;

    /// <summary>One price for every mod book. A mod book's power cannot be judged from its data, so
    /// there are no bands; 500 is deliberately on the high side (Jeff, 2026-12-01: "500 just in case").
    /// A book a player asks to have looked at can get its own price, up or down by its use.</summary>
    public const long Cost = 500;

    // Vanilla books that are not powers: reading them grants XP or recipes instead of a lasting stat.
    private const string SkillBookPrefix = "SkillBook_";
    private static readonly HashSet<string> NotPowers = new(StringComparer.Ordinal) { "PurpleBook", "Book_QueenOfSauce" };

    private static readonly HashSet<string> VanillaBooks =
        new(BookKeepTable.Entries.Select(b => b.StatKey), StringComparer.Ordinal);

    /// <summary>The mod books on the loaded save (item ids), set by the game side on every save load.</summary>
    public static IReadOnlyList<string> Current { get; private set; } = Array.Empty<string>();

    public static void SetCurrent(IReadOnlyList<string> itemIds) => Current = itemIds ?? Array.Empty<string>();

    /// <summary>True for an object another mod adds that the game reads as a power book: in the book
    /// category, not one of the vanilla books (those have their own rows or are not powers), and with an
    /// id the reach text can carry (the requirement format splits on a colon).</summary>
    public static bool IsCustomBook(string? itemId, int category)
        => category == BookCategory
           && !string.IsNullOrWhiteSpace(itemId)
           && !itemId.Contains(':')
           && !itemId.StartsWith(SkillBookPrefix, StringComparison.Ordinal)
           && !NotPowers.Contains(itemId)
           && !VanillaBooks.Contains(itemId);

    /// <summary>The custom books among <paramref name="objects"/> (item id and category), each once, in
    /// id order so the shrine lists them the same way on every load.</summary>
    public static IReadOnlyList<string> Select(IEnumerable<KeyValuePair<string, int>> objects)
    {
        var seenSlugs = new HashSet<string>(StringComparer.Ordinal);
        return (objects ?? Array.Empty<KeyValuePair<string, int>>())
            .Where(o => IsCustomBook(o.Key, o.Value))
            .Select(o => o.Key)
            .OrderBy(id => id, StringComparer.Ordinal)
            .Where(id => seenSlugs.Add(CustomSkillKeeps.Slug(id)))
            .ToList();
    }

    public static string KeepId(string itemId) => IdPrefix + CustomSkillKeeps.Slug(itemId);

    /// <summary>One keep row per book, with the vanilla book keep's strings; the name comes from the
    /// game through the item: token.</summary>
    public static IEnumerable<UpgradeDefinition> Rows(IEnumerable<string> itemIds)
    {
        foreach (string itemId in itemIds ?? Array.Empty<string>())
        {
            var tokens = new Dictionary<string, string> { ["book"] = $"item:(O){itemId}" };
            yield return new UpgradeDefinition(
                KeepId(itemId), UpgradeCategory.Carryover,
                "upgrade-tpl.keep-book.name", "upgrade-tpl.keep-book.desc", tokens,
                Cost, prerequisiteId: null,
                metaRequirement: null, runReachRequirement: BookKeepTable.ReachFor(itemId));
        }
    }

    /// <summary>The stat keys the rewind sets back to 1: every current book whose keep is owned.</summary>
    public static IReadOnlyList<string> KeptStats(MetaState meta, IEnumerable<string> itemIds)
        => (itemIds ?? Array.Empty<string>()).Where(id => meta.HasUpgrade(KeepId(id))).ToList();
}
