using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace TheLongestYear.Core;

/// <summary>One skill another mod adds through SpaceCore, as the shrine needs it: the skill's id, its
/// display name, the XP each level starts at (<c>XpCurve[0]</c> is level 1, so the length is the level
/// count) and the levels that offer a profession pick.</summary>
public sealed record CustomSkillInfo(
    string SkillId, string DisplayName, IReadOnlyList<int> XpCurve, IReadOnlyList<int> ProfessionLevels);

/// <summary>A custom skill with the slug its keep ids use (see <see cref="CustomSkillKeeps.Assign"/>).</summary>
public sealed record CustomSkillEntry(string Slug, CustomSkillInfo Skill)
{
    /// <summary>Keep rows offered: one per level, up to the vanilla ten (the price table ends there).</summary>
    public int MaxKeepLevel => Math.Min(Skill.XpCurve.Count, CustomSkillKeeps.MaxLevel);
}

/// <summary>
/// Shrine keeps for every skill a SpaceCore mod adds (mjlol73, Nexus 2026-11-29; Jeff: universal, no
/// per-mod list). Each skill gets the vanilla skill-keep chain: same template strings, same prices by
/// level, same "reached this loop" rule, the profession wording at the levels that pick one. The rows
/// come from what SpaceCore reports on the loaded save, so they exist only while that skill does.
///
/// Ids are <c>keep_modskill_&lt;slug&gt;_level_&lt;n&gt;</c>, the slug made from the skill id alone
/// (<see cref="Slug"/>: "spacechase0.LuckSkill" becomes "spacechase0_luckskill"), so a keep stays tied
/// to its skill across saves, loads and changes to the mod list, and can never match a vanilla
/// keep_&lt;skill&gt;_level_ prefix. A bought keep whose skill is gone stays owned and does nothing; it
/// works again if the mod comes back.
/// </summary>
public static class CustomSkillKeeps
{
    public const string IdPrefix = "keep_modskill_";
    public const string LevelInfix = "_level_";
    public const string ReachMetric = "modskill";
    public const int MaxLevel = 10;

    /// <summary>The skills on the loaded save, set by the game side on every save load; empty without
    /// SpaceCore. The reach text and the rewind read it.</summary>
    public static IReadOnlyList<CustomSkillEntry> Current { get; private set; } = Array.Empty<CustomSkillEntry>();

    public static void SetCurrent(IReadOnlyList<CustomSkillEntry> entries) => Current = entries ?? Array.Empty<CustomSkillEntry>();

    public static CustomSkillEntry? BySlug(string? slug)
        => slug == null ? null : Current.FirstOrDefault(e => e.Slug == slug);

    /// <summary>The skill id lowercased (SpaceCore matches ids case-insensitively), with a-z and 0-9
    /// kept, a dot as an underscore and any other character as <c>-&lt;hex code&gt;-</c>. One id always gives
    /// the same slug whatever else is installed, and two different ids never share one: a hyphen appears
    /// only inside an escape, and an underscore in the id is itself escaped.</summary>
    public static string Slug(string skillId)
    {
        var sb = new StringBuilder(skillId?.Length ?? 0);
        foreach (char c in (skillId ?? "").ToLowerInvariant())
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
                sb.Append(c);
            else if (c == '.')
                sb.Append('_');
            else
                sb.Append('-').Append(((int)c).ToString("x")).Append('-');
        }
        return sb.ToString();
    }

    /// <summary>The usable skills with their slugs: blank ids and skills with no levels dropped, each id
    /// once (case-insensitively, as SpaceCore matches them), in SpaceCore's order.</summary>
    public static IReadOnlyList<CustomSkillEntry> Assign(IEnumerable<CustomSkillInfo> skills)
    {
        var entries = new List<CustomSkillEntry>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (CustomSkillInfo skill in skills ?? Array.Empty<CustomSkillInfo>())
        {
            if (skill == null || string.IsNullOrWhiteSpace(skill.SkillId) || skill.XpCurve == null || skill.XpCurve.Count == 0)
                continue;
            string slug = Slug(skill.SkillId);
            if (seen.Add(slug))
                entries.Add(new CustomSkillEntry(slug, skill));
        }
        return entries;
    }

    public static string KeepId(string slug, int level) => $"{IdPrefix}{slug}{LevelInfix}{level}";

    /// <summary>The prefix <see cref="MetaState.HighestKeptTier"/> reads for one skill's chain.</summary>
    public static string KeepPrefix(string slug) => IdPrefix + slug + LevelInfix;

    /// <summary>Every keep row for <paramref name="entries"/>, skill by skill, level 1 first. Same
    /// template keys and prices as the vanilla skill keeps; the skill's own display name is the
    /// {{skill}} token, passed through as is.</summary>
    public static IEnumerable<UpgradeDefinition> Rows(IEnumerable<CustomSkillEntry> entries)
    {
        foreach (CustomSkillEntry entry in entries)
        {
            var professionLevels = new HashSet<int>(entry.Skill.ProfessionLevels ?? Array.Empty<int>());
            for (int level = 1; level <= entry.MaxKeepLevel; level++)
            {
                var tokens = new Dictionary<string, string>
                {
                    ["skill"] = entry.Skill.DisplayName,
                    ["level"] = level.ToString(),
                };
                yield return new UpgradeDefinition(
                    KeepId(entry.Slug, level), UpgradeCategory.Carryover,
                    "upgrade-tpl.keep-skill.name",
                    professionLevels.Contains(level) ? "upgrade-tpl.keep-skill.desc-profession" : "upgrade-tpl.keep-skill.desc",
                    tokens, UpgradeCatalogGenerators.SkillKeepCost(level),
                    level == 1 ? null : KeepId(entry.Slug, level - 1),
                    metaRequirement: null, runReachRequirement: $"{ReachMetric}:{entry.Slug}:{level}");
            }
        }
    }

    /// <summary>The highest level of <paramref name="entry"/> the player keeps (0 = none).</summary>
    public static int KeptLevel(MetaState meta, CustomSkillEntry entry)
        => meta.HighestKeptTier(KeepPrefix(entry.Slug), entry.MaxKeepLevel);

    /// <summary>The XP a kept level starts at: the skill's own curve, so "no half-progress", like the
    /// vanilla keeps. 0 for level 0.</summary>
    public static int XpForLevel(CustomSkillEntry entry, int level)
        => level <= 0 ? 0 : entry.Skill.XpCurve[Math.Min(level, entry.Skill.XpCurve.Count) - 1];

    /// <summary>What the rewind sets each skill to: skill id to XP, for every skill with a keep.</summary>
    public static IReadOnlyDictionary<string, int> KeptXp(MetaState meta, IEnumerable<CustomSkillEntry> entries)
    {
        var xp = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (CustomSkillEntry entry in entries)
        {
            int level = KeptLevel(meta, entry);
            if (level > 0) xp[entry.Skill.SkillId] = XpForLevel(entry, level);
        }
        return xp;
    }

    /// <summary>The profession pickers a kept level re-opens, lowest level first: every level up to the
    /// kept one where the skill offers a pick (vanilla keeps re-open 5 and 10 the same way).</summary>
    public static IReadOnlyList<int> PickerLevels(CustomSkillEntry entry, int keptLevel)
        => (entry.Skill.ProfessionLevels ?? Array.Empty<int>())
            .Where(l => l >= 1 && l <= keptLevel).Distinct().OrderBy(l => l).ToList();

    /// <summary>True when a recipe's unlock field names one of <paramref name="levels"/>' skills at a
    /// level the player keeps: "&lt;skillId&gt; &lt;level&gt;" (the form SpaceCore's daily catch-up reads)
    /// or "s &lt;skillId&gt; &lt;level&gt;". The rewind clears recipes and SpaceCore's catch-up stops at
    /// the first skill at level 0, so the rewind grants these itself, as it does for vanilla skills.</summary>
    public static bool MeetsRecipeUnlock(string? rawData, int unlockField, IReadOnlyDictionary<string, int> levels)
    {
        if (rawData == null || levels.Count == 0) return false;
        string[] fields = rawData.Split('/');
        if (unlockField < 0 || unlockField >= fields.Length) return false;
        string[] parts = fields[unlockField].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        int start = parts.Length == 3 && parts[0] == "s" ? 1 : 0;
        if (parts.Length != start + 2) return false;
        return int.TryParse(parts[start + 1], out int need)
            && TryGetLevel(levels, parts[start], out int have) && have >= need;
    }

    private static bool TryGetLevel(IReadOnlyDictionary<string, int> levels, string skillId, out int level)
    {
        foreach (var kv in levels)
            if (string.Equals(kv.Key, skillId, StringComparison.OrdinalIgnoreCase))
            {
                level = kv.Value;
                return true;
            }
        level = 0;
        return false;
    }

    /// <summary>Skill id to kept level, for every skill with a keep.</summary>
    public static IReadOnlyDictionary<string, int> KeptLevels(MetaState meta, IEnumerable<CustomSkillEntry> entries)
    {
        var levels = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (CustomSkillEntry entry in entries)
        {
            int level = KeptLevel(meta, entry);
            if (level > 0) levels[entry.Skill.SkillId] = level;
        }
        return levels;
    }
}
