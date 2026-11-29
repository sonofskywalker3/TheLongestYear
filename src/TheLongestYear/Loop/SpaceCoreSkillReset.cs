using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Integration;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Rewinds SpaceCore custom skills (Luck Skill, Cooking, Archaeology, ...) the same as the
    /// vanilla five (Jeff, 2026-10-30). Soft integration: nothing happens without SpaceCore. A skill
    /// with a shrine keep (CustomSkillKeeps, 2026-11-29) goes to its kept level's XP; every other
    /// custom skill goes to 0.
    ///
    /// Three places hold the XP, and all three are set:
    ///  1. SpaceCore's live table, through its API (AddExperienceForCustomSkill with the difference
    ///     to the target; it does not clamp). It also tells farmhands the new value.
    ///  2. SpaceCore's saved table in <c>Game1.CustomData</c>. loadForNewGame keeps CustomData and
    ///     SMAPI raises SaveLoaded again after the rewind, where SpaceCore replaces its live table
    ///     with the saved one. Without this step the rewind is undone a moment later; a kept skill
    ///     with no saved entry gets one.
    ///  3. SpaceCore's queue of level-up menus for tonight (reflection, best effort), the
    ///     custom-skill twin of <c>Farmer.newLevels</c>: a queued menu would hand out a profession
    ///     for a level the player no longer has. Raising a kept skill from 0 queues one menu per
    ///     level, so this runs after phase 1.
    /// Custom professions live in <c>Farmer.professions</c> (by vanilla id), which FarmerReset
    /// already clears. A kept skill re-picks them after the rewind (CustomSkillPickers), the way
    /// vanilla keeps re-pick theirs.
    ///
    /// Host only, on purpose: the rewind resets only <c>Game1.player</c>'s vanilla skills
    /// (WorldResetService passes Game1.player to FarmerReset; farmhands are untouched, and
    /// the README lists multiplayer as untested). Zeroing farmhands' custom skills
    /// while their vanilla skills stay would be a half reset, so their saved rows are left as
    /// they are. If the rewind ever resets farmhands, zero their rows here too.
    ///
    /// Fail open: each phase (and each skill) is isolated. A SpaceCore change must never throw
    /// out of FarmerReset, which would leave a half-applied rewind.
    /// </summary>
    internal sealed class SpaceCoreSkillReset
    {
        private readonly IModRegistry _registry;
        private readonly IMonitor _monitor;
        private readonly Func<IReadOnlyDictionary<string, int>> _keptXp;

        /// <param name="keptXp">Skill id to the XP its keep restores, for every kept custom skill.</param>
        public SpaceCoreSkillReset(IModRegistry registry, IMonitor monitor, Func<IReadOnlyDictionary<string, int>> keptXp)
        {
            _registry = registry;
            _monitor = monitor;
            _keptXp = keptXp;
        }

        /// <summary>Rewind every custom skill for <paramref name="p"/>, the local player.</summary>
        public void Apply(Farmer p)
        {
            try
            {
                if (p == null || !p.IsLocalPlayer)
                    return;
                if (!_registry.IsLoaded(CustomSkillReset.SpaceCoreModId))
                {
                    _monitor.Log("Rewind: SpaceCore is not installed; no custom skills to reset.", LogLevel.Trace);
                    return;
                }

                IReadOnlyDictionary<string, int> targets = _keptXp?.Invoke()
                    ?? new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                List<string> reset = ResetLiveXp(p, targets);
                IReadOnlyList<string> savedSet = Context.IsMainPlayer ? SetSavedTable(p, targets) : Array.Empty<string>();
                int queued = ClearQueuedLevelUps();

                string names = reset.Count > 0 ? string.Join(", ", reset) : "none changed";
                string kept = targets.Count > 0 ? string.Join(", ", targets.Select(t => $"{t.Key}={t.Value}")) : "none";
                _monitor.Log(
                    $"Rewind: SpaceCore custom skills set (kept XP: {kept}): {names}. Saved entries changed: {savedSet.Count}" +
                    (queued > 0 ? $"; dropped {queued} queued custom level-up menu(s)." : "."),
                    LogLevel.Info);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: SpaceCore custom-skill reset failed; the rest of the rewind goes on. {ex}", LogLevel.Warn);
            }
        }

        /// <summary>Phase 1: move each skill's live XP to its target (kept XP or 0) through the API.</summary>
        private List<string> ResetLiveXp(Farmer p, IReadOnlyDictionary<string, int> targets)
        {
            var reset = new List<string>();
            ISpaceCoreApi api;
            string[] skills;
            try
            {
                api = _registry.GetApi<ISpaceCoreApi>(CustomSkillReset.SpaceCoreModId);
                if (api == null)
                {
                    _monitor.Log("Rewind: SpaceCore is loaded but its API could not be read; clearing only its saved skill data.", LogLevel.Warn);
                    return reset;
                }
                skills = api.GetCustomSkills();
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: could not read SpaceCore's skill list (phase: live XP): {ex.Message}", LogLevel.Warn);
                return reset;
            }

            foreach (string skill in CustomSkillReset.SkillsToReset(skills))
            {
                try
                {
                    int xp = api.GetExperienceForCustomSkill(p, skill);
                    int target = targets.TryGetValue(skill, out int kept) ? kept : 0;
                    if (xp == target)
                        continue;
                    api.AddExperienceForCustomSkill(p, skill, CustomSkillReset.AmountTo(xp, target));
                    reset.Add($"{skill} ({xp} -> {target} XP)");
                }
                catch (Exception ex)
                {
                    _monitor.Log($"Rewind: could not reset SpaceCore skill {skill} (phase: live XP): {ex.Message}", LogLevel.Warn);
                }
            }
            return reset;
        }

        /// <summary>Phase 2: set this player's row in the saved table, in both places SMAPI reads
        /// it from (Game1.CustomData first, then SaveGame.loaded's copy).</summary>
        private IReadOnlyList<string> SetSavedTable(Farmer p, IReadOnlyDictionary<string, int> targets)
        {
            IReadOnlyList<string> changedMost = Array.Empty<string>();
            try
            {
                foreach (IDictionary<string, string> data in SavedDataFields())
                {
                    // A missing entry is no reason to skip: a kept skill needs its row written.
                    data.TryGetValue(CustomSkillReset.SpaceCoreSkillsDataKey, out string json);
                    var outcome = CustomSkillReset.SetPlayerInSavedTable(
                        json, p.UniqueMultiplayerID, targets, out string rewritten, out IReadOnlyList<string> changed);
                    if (outcome == CustomSkillReset.SavedTableOutcome.Unexpected)
                    {
                        _monitor.Log(
                            "Rewind: SpaceCore's saved skill data is not in the expected shape; left as is, so SpaceCore " +
                            "may reload last loop's custom skill XP on the next load.", LogLevel.Warn);
                        continue;
                    }
                    if (outcome != CustomSkillReset.SavedTableOutcome.Changed)
                        continue;
                    data[CustomSkillReset.SpaceCoreSkillsDataKey] = rewritten;
                    if (changed.Count > changedMost.Count)
                        changedMost = changed;
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: could not clear SpaceCore's saved skill data (phase: saved data): {ex.Message}", LogLevel.Warn);
            }
            return changedMost;
        }

        private static IEnumerable<IDictionary<string, string>> SavedDataFields()
        {
            if (Game1.CustomData != null)
                yield return Game1.CustomData;
            if (SaveGame.loaded?.CustomData != null && !ReferenceEquals(SaveGame.loaded.CustomData, Game1.CustomData))
                yield return SaveGame.loaded.CustomData;
        }

        /// <summary>Phase 3: SpaceCore.Skills.NewLevels (internal) is tonight's queue of custom
        /// level-up menus for the local player. Best effort: a renamed member skips this step.</summary>
        private int ClearQueuedLevelUps()
        {
            try
            {
                var skillsType = AccessTools.TypeByName("SpaceCore.Skills");
                if (skillsType == null || AccessTools.Property(skillsType, "NewLevels")?.GetValue(null) is not IList queue)
                {
                    _monitor.Log("Rewind: SpaceCore's level-up queue was not found; skipped clearing it.", LogLevel.Warn);
                    return 0;
                }
                int count = queue.Count;
                queue.Clear();
                return count;
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: could not clear SpaceCore's level-up queue (phase: level-up queue): {ex.Message}", LogLevel.Warn);
                return 0;
            }
        }
    }
}
