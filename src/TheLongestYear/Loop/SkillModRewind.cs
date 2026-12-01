using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Takes skill mods' progress off the farmer on the rewind (which keys and why:
    /// <see cref="SkillModProgress"/>). Runs after the kept skill levels are back, so Vanilla Plus
    /// Professions can be left with the points those levels earn.
    ///
    /// Two of the mods also hold the progress in memory and write it back on the next save, so
    /// removing the keys alone would be undone:
    ///  - Simple Skills Extended 2 caches each local player's record in <c>Progress.Cache</c>
    ///    (cleared by the mod only on return to title) and serializes it on Saving. A player whose
    ///    record failed to read sits in <c>Progress.Blocked</c> until return to title; the record is
    ///    gone now, so that is cleared too.
    ///  - Vanilla Plus Professions keeps the count in <c>TalentCore.TalentCoreEntry.Value.TalentPointCount</c>,
    ///    ADDS the stored count to it on every SaveLoaded (SMAPI raises that again after the rewind),
    ///    and stores it only on DayEnding. So the new count goes into the stored key and the one in
    ///    memory is zeroed: the SaveLoaded after this reload adds the two, and a player who quits
    ///    before the first night still has the points on the next load.
    /// Apex Mastery reads the farmer's mod data every time, so the keys are all it has.
    ///
    /// Local player only and fail open, like <see cref="SpaceCoreSkillReset"/>: each step is isolated,
    /// an error is logged and the rest of the rewind goes on.
    /// </summary>
    internal sealed class SkillModRewind
    {
        // Simple Skills Extended 2's record cache, and the same class in its two earlier editions
        // (best effort for those: same author and storage, code not read).
        private static readonly (string ModId, string TypeName)[] ProgressCaches =
        {
            (SkillModProgress.SimpleSkillsExtended2ModId, "SimpleSkillsExtented2.Progress"),
            (SkillModProgress.SimpleSkillsExtendedModId, "SimpleSkillsExtended.Progress"),
            (SkillModProgress.SimpleMasteryExpansionModId, "SimpleMasteryExpansion.Progress"),
        };
        private const string ProgressCacheField = "Cache";
        private const string ProgressBlockedField = "Blocked";

        private const string VppTalentCoreType = "VanillaPlusProfessions.Talents.TalentCore";

        private readonly IModRegistry _registry;
        private readonly IMonitor _monitor;

        public SkillModRewind(IModRegistry registry, IMonitor monitor)
        {
            _registry = registry;
            _monitor = monitor;
        }

        public void Apply(Farmer p)
        {
            if (p == null || !p.IsLocalPlayer)
                return;
            List<string> removed = RemoveKeys(p);
            int caches = ClearProgressCaches();
            int? vppPoints = ResetVppTalentPoints(p);
            if (removed.Count > 0 || caches > 0 || vppPoints.HasValue)
                _monitor.Log(
                    $"Rewind: skill mod progress cleared from the farmer: {removed.Count} mod data key(s)" +
                    (removed.Count > 0 ? $" ({string.Join(", ", removed)})" : "") +
                    $", {caches} cached record(s) dropped" +
                    (vppPoints.HasValue ? $", Vanilla Plus Professions talent points set to {vppPoints.Value}." : "."),
                    LogLevel.Info);
        }

        private List<string> RemoveKeys(Farmer p)
        {
            var removed = new List<string>();
            try
            {
                foreach (string key in p.modData.Keys.Where(SkillModProgress.IsRewoundModDataKey).ToList())
                {
                    p.modData.Remove(key);
                    removed.Add(key);
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: could not clear skill mod data from the farmer: {ex.Message}", LogLevel.Warn);
            }
            return removed;
        }

        private int ClearProgressCaches()
        {
            int dropped = 0;
            foreach ((string modId, string typeName) in ProgressCaches)
            {
                if (!_registry.IsLoaded(modId))
                    continue;
                try
                {
                    Type progress = AccessTools.TypeByName(typeName);
                    if (AccessTools.Field(progress, ProgressCacheField)?.GetValue(null) is IDictionary cache)
                    {
                        dropped += cache.Count;
                        cache.Clear();
                        // Best effort: a HashSet of player ids, cleared through its own method.
                        object blocked = AccessTools.Field(progress, ProgressBlockedField)?.GetValue(null);
                        if (blocked != null)
                            AccessTools.Method(blocked.GetType(), "Clear")?.Invoke(blocked, null);
                    }
                    else
                    {
                        _monitor.Log($"Rewind: {modId} is loaded but its progress cache was not found; " +
                            "its levels may come back at the next save.", LogLevel.Warn);
                    }
                }
                catch (Exception ex)
                {
                    _monitor.Log($"Rewind: could not drop {modId}'s cached progress: {ex.Message}", LogLevel.Warn);
                }
            }
            return dropped;
        }

        /// <summary>Null when Vanilla Plus Professions is not loaded or could not be reached.</summary>
        private int? ResetVppTalentPoints(Farmer p)
        {
            if (!_registry.IsLoaded(SkillModProgress.VanillaPlusProfessionsModId))
                return null;
            try
            {
                Type core = AccessTools.TypeByName(VppTalentCoreType);
                object perScreen = AccessTools.Field(core, "TalentCoreEntry")?.GetValue(null);
                object entry = perScreen == null ? null : AccessTools.Property(perScreen.GetType(), "Value")?.GetValue(perScreen);
                var count = entry == null ? null : AccessTools.Field(core, "TalentPointCount");
                if (count == null)
                {
                    _monitor.Log("Rewind: Vanilla Plus Professions is loaded but its talent point count was not found; " +
                        "last loop's points may carry over.", LogLevel.Warn);
                    return null;
                }
                int points = SkillModProgress.VppTalentPointsFor(new[]
                {
                    p.farmingLevel.Value, p.fishingLevel.Value, p.foragingLevel.Value, p.miningLevel.Value, p.combatLevel.Value,
                });
                // Stored, not in memory: the SaveLoaded after this reload adds the stored count to the
                // one in memory, and the save that follows the rewind then holds it.
                count.SetValue(entry, 0);
                p.modData[SkillModProgress.VppTalentPointsKey] = points.ToString(System.Globalization.CultureInfo.InvariantCulture);
                (AccessTools.Field(core, "DisabledTalents")?.GetValue(null) as IList)?.Clear();
                return points;
            }
            catch (Exception ex)
            {
                _monitor.Log($"Rewind: could not reset Vanilla Plus Professions talent points: {ex.Message}", LogLevel.Warn);
                return null;
            }
        }
    }
}
