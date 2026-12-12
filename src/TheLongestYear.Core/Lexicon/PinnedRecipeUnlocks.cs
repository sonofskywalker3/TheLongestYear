using System;
using System.Collections.Generic;

namespace TheLongestYear.Core.Lexicon;

/// <summary>Recipe unlocks a supported mod's layer names (<see cref="LayerInputs.RecipeUnlocks"/>).
///
/// A mod can teach a recipe by a letter or a scene and write its data unlock as "null" or "mail",
/// which the rules read as "not in year 1" (a dish) or "the special-order mail week" (a machine).
/// Vanilla's own such recipes are a hand table (<see cref="Obtainability.MadeSources"/>' event-taught
/// unlocks); a layer names its mod's the same way, in the game's own unlock words ("s Fishing 2",
/// "f Wizard 4", "default"), and every reader then sees that unlock in place of the data's. The
/// game's own data is never changed: a pinned asset is read from a copy.</summary>
public static class PinnedRecipeUnlocks
{
    public const string CraftingAsset = "Data/CraftingRecipes";
    public const string CookingAsset = "Data/CookingRecipes";

    /// <summary>The slash field that holds the unlock, by asset: a crafting row is
    /// "ingredients/unused/yield/big craftable/unlock/name", a cooking row
    /// "ingredients/unused/yield/unlock/name" (CraftingRecipe.cs 112-140).</summary>
    public static readonly IReadOnlyDictionary<string, int> UnlockFields = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        [CraftingAsset] = 4,
        [CookingAsset] = 3,
    };

    /// <summary>A copy of the recipe rows with each named recipe's unlock field replaced. A recipe
    /// the game does not hold, or a row too short to have the field, changes nothing. Returns
    /// <paramref name="live"/> itself when nothing applies.</summary>
    public static Dictionary<string, string> Apply(string asset, Dictionary<string, string> live, IReadOnlyDictionary<string, string>? unlocks)
    {
        if (live == null) throw new ArgumentNullException(nameof(live));
        if (unlocks == null || unlocks.Count == 0 || !UnlockFields.TryGetValue(asset ?? "", out int field)) return live;
        Dictionary<string, string>? read = null;
        foreach (var (key, unlock) in unlocks)
        {
            if (!live.TryGetValue(key, out string? row) || row == null) continue;
            string[] fields = row.Split('/');
            if (fields.Length <= field || fields[field] == unlock) continue;
            fields[field] = unlock;
            read ??= new Dictionary<string, string>(live, live.Comparer);
            read[key] = string.Join("/", fields);
        }
        return read ?? live;
    }

    /// <summary>Words in an unlock that names a skill level: the skill and the level.</summary>
    private const int BareSkillUnlockTokens = 2;

    /// <summary>The "s" the rules read in front of a skill unlock ("s Fishing 2").</summary>
    private const string SkillUnlockPrefix = "s ";

    /// <summary>A skill level every farmer has from the first day. SpaceCore teaches a recipe of that
    /// level on load (Cooking Skill Redux writes the Cookout Kit as "moonslime.Cooking 0"), so it is read
    /// as the game's own "default" unlock, known from day 1, not as a level the player has to reach.</summary>
    private const int KnownFromTheStartLevel = 0;

    private const string KnownFromTheStart = "default";

    /// <summary>A copy of the recipe rows with every unlock that names a level of a skill another mod
    /// adds through SpaceCore ("moonslime.Archaeology 3") written as the rules read a vanilla skill
    /// unlock ("s moonslime.Archaeology 3"). SpaceCore teaches such a recipe when the player reaches
    /// that level of the skill (SkillLevelUpMenu.GetCraftingRecipesForLevel and
    /// GetCookingRecipesForLevel), just as the game teaches "Mining 2" at Mining 2; without this the
    /// rules took the skill's id for an unknown word, so the recipe's dish or crafted item was not in
    /// year 1 while a machine of the same mod was dated by its level. Only an unlock of exactly a
    /// listed skill id (spelled exactly, as SpaceCore's level-up matches it by Contains) and a whole number changes; anything
    /// else, and the game's own data, is left as it was. Returns <paramref name="live"/> itself when
    /// nothing applies.</summary>
    public static Dictionary<string, string> ReadCustomSkillUnlocks(
        string asset, Dictionary<string, string> live, IReadOnlyCollection<string>? skillIds)
    {
        if (live == null) throw new ArgumentNullException(nameof(live));
        if (skillIds == null || skillIds.Count == 0 || !UnlockFields.TryGetValue(asset ?? "", out int field)) return live;
        var skills = new HashSet<string>(skillIds, StringComparer.Ordinal);
        Dictionary<string, string>? read = null;
        foreach (var (key, row) in live)
        {
            if (row == null) continue;
            string[] fields = row.Split('/');
            if (fields.Length <= field) continue;
            string[] tokens = fields[field].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length != BareSkillUnlockTokens || !skills.Contains(tokens[0]) || !int.TryParse(tokens[1], out int level)) continue;
            fields[field] = level <= KnownFromTheStartLevel ? KnownFromTheStart : SkillUnlockPrefix + tokens[0] + " " + tokens[1];
            read ??= new Dictionary<string, string>(live, live.Comparer);
            read[key] = string.Join("/", fields);
        }
        return read ?? live;
    }
}
