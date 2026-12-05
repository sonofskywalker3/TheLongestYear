using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Integration
{
    /// <summary>
    /// Reads the skills other mods add through SpaceCore, for the shrine's custom skill keeps
    /// (<see cref="CustomSkillKeeps"/>). The id list and display names come from SpaceCore's API; the XP
    /// curve and the profession levels are not in the API, so they are read from SpaceCore's public
    /// <c>Skills.GetSkill(id)</c> by reflection (<c>Skill.ExperienceCurve</c>, <c>ProfessionsForLevels[].Level</c>).
    /// Fail open: no SpaceCore, or a skill whose curve cannot be read, gives no rows (logged), never an error.
    /// </summary>
    internal static class SpaceCoreSkillCatalog
    {
        /// <summary>Every custom skill on the loaded save, with its keep slug. Empty without SpaceCore.</summary>
        public static IReadOnlyList<CustomSkillEntry> Read(IModRegistry registry, IMonitor monitor)
        {
            if (!registry.IsLoaded(CustomSkillReset.SpaceCoreModId))
                return Array.Empty<CustomSkillEntry>();
            try
            {
                ISpaceCoreApi api = registry.GetApi<ISpaceCoreApi>(CustomSkillReset.SpaceCoreModId);
                if (api == null)
                {
                    monitor.Log("Custom skill keeps: SpaceCore's API could not be read; no keep rows for its skills.", LogLevel.Warn);
                    return Array.Empty<CustomSkillEntry>();
                }
                var getSkill = AccessTools.Method(AccessTools.TypeByName("SpaceCore.Skills"), "GetSkill", new[] { typeof(string) });
                if (getSkill == null)
                {
                    monitor.Log("Custom skill keeps: SpaceCore.Skills.GetSkill was not found; no keep rows for its skills.", LogLevel.Warn);
                    return Array.Empty<CustomSkillEntry>();
                }

                var infos = new List<CustomSkillInfo>();
                foreach (string id in CustomSkillReset.SkillsToReset(api.GetCustomSkills()))
                {
                    try
                    {
                        object skill = getSkill.Invoke(null, new object[] { id });
                        if (skill == null || AccessTools.Property(skill.GetType(), "ExperienceCurve")?.GetValue(skill) is not int[] curve || curve.Length == 0)
                        {
                            monitor.Log($"Custom skill keeps: {id} has no readable XP curve; no keep rows for it.", LogLevel.Warn);
                            continue;
                        }
                        string name = api.GetDisplayNameOfCustomSkill(id);
                        infos.Add(new CustomSkillInfo(id, string.IsNullOrWhiteSpace(name) ? id : name, curve, ProfessionLevels(skill)));
                    }
                    catch (Exception ex)
                    {
                        monitor.Log($"Custom skill keeps: could not read SpaceCore skill {id}: {ex.Message}", LogLevel.Warn);
                    }
                }
                IReadOnlyList<CustomSkillEntry> entries = CustomSkillKeeps.Assign(infos);
                monitor.Log("Custom skill keeps: " + (entries.Count == 0 ? "no SpaceCore skills."
                    : string.Join(", ", entries.Select(e =>
                        $"{e.Skill.SkillId} '{e.Skill.DisplayName}' as {e.Slug} ({e.Skill.XpCurve.Count} levels, picks at [{string.Join(",", e.Skill.ProfessionLevels)}])"))),
                    LogLevel.Info);
                return entries;
            }
            catch (Exception ex)
            {
                monitor.Log($"Custom skill keeps: could not read SpaceCore's skills: {ex.Message}", LogLevel.Warn);
                return Array.Empty<CustomSkillEntry>();
            }
        }

        /// <summary>The ids of the skills SpaceCore holds, for the lexicon's recipe reading; empty without
        /// SpaceCore or when its API cannot be read (logged).</summary>
        public static IReadOnlyList<string> Ids(IModRegistry registry, Action<string> warn)
        {
            if (!registry.IsLoaded(CustomSkillReset.SpaceCoreModId))
                return Array.Empty<string>();
            try
            {
                ISpaceCoreApi api = registry.GetApi<ISpaceCoreApi>(CustomSkillReset.SpaceCoreModId);
                return api == null ? Array.Empty<string>() : CustomSkillReset.SkillsToReset(api.GetCustomSkills());
            }
            catch (Exception ex)
            {
                warn($"Lexicon: could not read SpaceCore's skills, so recipes taught at their levels are not dated: {ex.Message}");
                return Array.Empty<string>();
            }
        }

        private static IReadOnlyList<int> ProfessionLevels(object skill)
        {
            var levels = new List<int>();
            if (AccessTools.Property(skill.GetType(), "ProfessionsForLevels")?.GetValue(skill) is IEnumerable pairs)
                foreach (object pair in pairs)
                    if (pair != null && AccessTools.Property(pair.GetType(), "Level")?.GetValue(pair) is int level)
                        levels.Add(level);
            return levels.Distinct().OrderBy(l => l).ToList();
        }

        /// <summary>The live (unbuffed) level of a custom skill for the local player; -1 when it cannot be read.</summary>
        public static int LiveLevel(IModRegistry registry, Farmer p, string skillId)
        {
            try
            {
                ISpaceCoreApi api = registry?.GetApi<ISpaceCoreApi>(CustomSkillReset.SpaceCoreModId);
                return api == null || p == null ? -1 : api.GetLevelForCustomSkill(p, skillId);
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}
