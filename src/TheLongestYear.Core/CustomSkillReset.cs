using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TheLongestYear.Core
{
    /// <summary>
    /// Pure parts of the rewind's custom-skill reset (Jeff, 2026-10-30: "Yes, reset them like
    /// vanilla skills"). SpaceCore keeps each custom skill's XP (Luck Skill, Cooking,
    /// Archaeology, ...) in its own table, not on the Farmer, so the vanilla skill wipe never
    /// reached it and every custom level survived the loop. Luck Skill then copies its level
    /// into vanilla <c>luckLevel</c>, which counts toward the mastery threshold.
    /// </summary>
    public static class CustomSkillReset
    {
        /// <summary>SpaceCore's mod id; its SMAPI save-data key for skill XP is "skills".</summary>
        public const string SpaceCoreModId = "spacechase0.SpaceCore";

        /// <summary>The <c>Game1.CustomData</c> key SMAPI files SpaceCore's skill XP under
        /// (SMAPI DataHelper.GetSaveFileKey: <c>smapi/mod-data/{modId}/{key}</c>, lowercased).
        /// Shape: <c>{ "&lt;multiplayerId&gt;": { "&lt;skillId&gt;": xp } }</c>.</summary>
        public static readonly string SpaceCoreSkillsDataKey = $"smapi/mod-data/{SpaceCoreModId}/skills".ToLowerInvariant();

        /// <summary>The <c>Game1.CustomData</c> key of SpaceCore's deepest floor per dungeon (its save
        /// key "spacechase0.SpaceCore_DeepestDungeonLevels", DungeonImpl.cs): the stops its dungeons'
        /// elevators offer, Sword and Sorcery's Deep Dark among them. Shape: <c>{ "&lt;dungeonId&gt;": floor }</c>.</summary>
        public static readonly string SpaceCoreDungeonDepthDataKey =
            $"smapi/mod-data/{SpaceCoreModId}/{SpaceCoreModId}_DeepestDungeonLevels".ToLowerInvariant();

        /// <summary>The skills to wipe from SpaceCore's own list: each id once, blanks dropped,
        /// in SpaceCore's order. Null (no SpaceCore API) means none.</summary>
        public static IReadOnlyList<string> SkillsToReset(IEnumerable<string>? customSkills)
        {
            if (customSkills == null)
                return Array.Empty<string>();
            return customSkills
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        /// <summary>The XP change that takes a skill from <paramref name="currentXp"/> to
        /// <paramref name="targetXp"/>. SpaceCore's AddExperience adds the amount without clamping, so
        /// this is exact.</summary>
        public static int AmountTo(int currentXp, int targetXp) => targetXp - currentXp;

        /// <summary>What <see cref="SetPlayerInSavedTable"/> found in the saved table.</summary>
        public enum SavedTableOutcome
        {
            /// <summary>Some of the player's XP changed; the rewritten JSON is returned.</summary>
            Changed,
            /// <summary>Every value was already what the rewind wants (or there was nothing to zero).</summary>
            NothingToChange,
            /// <summary>The JSON does not parse, or is not { id: { skill: xp } } for this player.
            /// The caller warns: SpaceCore will reload the old XP from it.</summary>
            Unexpected,
        }

        /// <summary>
        /// Set one player's entries in SpaceCore's saved skill table to what the rewind leaves: a kept
        /// skill (<paramref name="targets"/>, by SpaceCore's registered id) at its kept XP, every other
        /// entry at 0. Other players' entries are left as they are. SpaceCore re-reads this table on
        /// SaveLoaded, which SMAPI raises again after the rewind, so the live table alone is not enough.
        /// A kept skill with no saved entry (or no row, or no table yet) is added, or the reload would
        /// leave it at 0. Saved keys match a target case-insensitively, as SpaceCore matches skill ids.
        /// <paramref name="rewritten"/> is the new JSON when the outcome is Changed, else null;
        /// <paramref name="changed"/> lists the skills whose saved XP changed.
        /// </summary>
        public static SavedTableOutcome SetPlayerInSavedTable(
            string? json, long playerId, IReadOnlyDictionary<string, int> targets,
            out string? rewritten, out IReadOnlyList<string> changed)
        {
            rewritten = null;
            changed = Array.Empty<string>();
            JsonObject table;
            if (string.IsNullOrWhiteSpace(json))
            {
                table = new JsonObject();
            }
            else
            {
                JsonNode? root;
                try
                {
                    root = JsonNode.Parse(json);
                }
                catch (JsonException)
                {
                    return SavedTableOutcome.Unexpected;
                }
                if (root is not JsonObject parsed)
                    return SavedTableOutcome.Unexpected;
                table = parsed;
            }

            string playerKey = playerId.ToString();
            JsonNode? rowNode = table[playerKey];
            if (rowNode != null && rowNode is not JsonObject)
                return SavedTableOutcome.Unexpected;
            var skills = rowNode as JsonObject ?? new JsonObject();

            var done = new List<string>();
            // Keys SpaceCore will read back for a kept skill: its registered id exactly (its live table
            // is case-sensitive), so a saved key in other casing still gets the canonical one added.
            var covered = new HashSet<string>(StringComparer.Ordinal);
            foreach (string skill in skills.Select(kv => kv.Key).ToList())
            {
                int want = TargetFor(targets, skill, out bool kept);
                if (kept && targets.Keys.Contains(skill, StringComparer.Ordinal)) covered.Add(skill);
                if (skills[skill] is JsonValue value && value.TryGetValue(out int xp) && xp == want)
                    continue;
                skills[skill] = want;
                done.Add(skill);
            }
            foreach (var target in targets)
            {
                if (covered.Contains(target.Key) || target.Value == 0)
                    continue;
                skills[target.Key] = target.Value;
                done.Add(target.Key);
            }

            if (done.Count == 0)
                return SavedTableOutcome.NothingToChange;
            if (rowNode == null)
                table[playerKey] = skills;
            changed = done;
            rewritten = table.ToJsonString();
            return SavedTableOutcome.Changed;
        }

        private static int TargetFor(IReadOnlyDictionary<string, int> targets, string skill, out bool kept)
        {
            foreach (var target in targets)
                if (string.Equals(target.Key, skill, StringComparison.OrdinalIgnoreCase))
                {
                    kept = true;
                    return target.Value;
                }
            kept = false;
            return 0;
        }
    }
}
