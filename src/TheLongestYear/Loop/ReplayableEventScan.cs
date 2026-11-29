using System;
using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData;
using StardewValley.GameData.Museum;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Runtime-built set of event ids that GRANT a run-wipe-able unlock (recipe / mail flag / quest)
    /// and therefore must re-fire each loop — the general analogue of the hardcoded vanilla furnace/cave
    /// ids in <see cref="EventGatingTables.Default"/>. Scanned from the live save's Data/Events at
    /// SaveLoaded (so a MOD's teach/unlock cutscene replays too), then OR'd with Default by
    /// <see cref="FarmerReset"/> when re-seeding eventsSeen. Cleared on deactivate. The detection
    /// predicate + collection are pure in Core (unit-tested); this is the content-loading shell.
    /// </summary>
    internal static class ReplayableEventScan
    {
        private static HashSet<string> _ids = new(StringComparer.Ordinal);

        /// <summary>True if the scan flagged this event id as a wipe-able unlock grant.</summary>
        public static bool IsReplayable(string eventId) => _ids.Contains(eventId);

        /// <summary>Drop the scan (deactivate / non-TLY save / return to title).</summary>
        public static void Clear() => _ids = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Rebuild the flagged-id set from the live save's events. <paramref name="enabled"/> = false
        /// (config kill-switch) leaves the set empty so only Default's vanilla ids apply.
        /// </summary>
        public static void Populate(
            IGameContentHelper content,
            IEnumerable<GameLocation> liveLocations,
            IEnumerable<string> baseReplayableIds,
            ISet<string> exclude,
            bool enabled,
            bool resendBetterStartGift,
            bool sveInstalled,
            bool sdsInstalled,
            bool sbvInstalled,
            bool rsvInstalled,
            IMonitor monitor)
        {
            if (!enabled)
            {
                Clear();
                monitor.Log(
                    "Replayable-cutscene auto-detection disabled (config) — only vanilla furnace/cave ids replay.",
                    LogLevel.Trace);
                return;
            }

            // Primary source: every loaded location's name. Using the live world (not a hardcoded list)
            // covers mod-added locations such as SVE's Custom_AdventurerSummit. Deduped.
            var locationNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (GameLocation loc in liveLocations)
                if (!string.IsNullOrEmpty(loc?.Name))
                    locationNames.Add(loc.Name);

            var events = new List<(string id, string script)>();
            var keys = new List<(string id, string key)>();
            var timed = new List<(string id, string key, string script)>();
            foreach (string loc in locationNames)
            {
                Dictionary<string, string> data;
                try
                {
                    data = content.Load<Dictionary<string, string>>($"Data/Events/{loc}");
                }
                catch (Exception ex)
                {
                    // No event data file for this location (expected for most maps).
                    PatchLog.Trace($"Data/Events/{loc}: not loaded ({ex.GetType().Name}); skipped.");
                    continue;
                }
                if (data == null) continue;

                foreach (KeyValuePair<string, string> kv in data)
                {
                    int slash = kv.Key.IndexOf('/');
                    string id = slash < 0 ? kv.Key : kv.Key.Substring(0, slash);
                    events.Add((id, kv.Value ?? ""));
                    keys.Add((id, kv.Key));
                    timed.Add((id, kv.Key, kv.Value ?? ""));
                }
            }

            _ids = EventGatingTables.CollectReplayableIds(events, baseReplayableIds, exclude);
            // Countdown scenes (TimerTopicEvents): a scene that starts a conversation topic another
            // scene waits out. The rewind clears every topic, so the starting scene must replay or
            // the wait reads as already over (Defense Division's stay timer).
            var timerIds = new List<string>();
            foreach (string id in TimerTopicEvents.EventIds(timed))
            {
                if (exclude != null && exclude.Contains(id)) continue;
                if (_ids.Add(id)) timerIds.Add(id);
            }
            // Museum reward markers (Data/MuseumRewards "MarkEventSeen"): the rewind empties the
            // museum and the reward pays out again, so its marker must not be re-seeded either. The
            // 60-donation marker 295672 gates Gunther's Rusty Key visit (Farm 66); re-seeded, the
            // visit played on the next loop's first morning and handed the key back unbought.
            int markers = 0;
            foreach (string id in LoadMuseumRewardMarkers(content))
            {
                if (exclude != null && exclude.Contains(id)) continue;
                if (_ids.Add(id)) markers++;
            }
            // Trigger action markers (Data/TriggerActions "MarkEventSeen"): the rewind clears the
            // trigger-action record so those rows fire again; re-seeding their marker would let a
            // scene gated on it play early next loop.
            int triggerMarkers = 0;
            foreach (string id in LoadTriggerActionMarkers(content, resendBetterStartGift))
            {
                if (exclude != null && exclude.Contains(id)) continue;
                if (_ids.Add(id)) triggerMarkers++;
            }
            // Power scenes (Data/Powers "PLAYER_HAS_SEEN_EVENT"): the scene is the power, so it
            // rewinds with the loop like Bear's Knowledge unless its keep is owned.
            int powerMarkers = 0;
            HashSet<string> powerIds = LoadPowerEventIds(content);
            foreach (string id in powerIds)
            {
                if (exclude != null && exclude.Contains(id)) continue;
                if (_ids.Add(id)) powerMarkers++;
            }

            // Stardew Valley Expanded's story orders and scene-only unlocks (SveUnlocks), plus the
            // scene each one's key requires, where SVE puts the real requirement.
            int sveMarkers = 0;
            if (sveInstalled)
            {
                var seeds = new HashSet<string>(SveUnlocks.RewoundEventIds, StringComparer.Ordinal);
                seeds.UnionWith(powerIds);
                seeds.ExceptWith(baseReplayableIds);
                foreach (string id in SveUnlocks.RewoundEventIds)
                {
                    if (exclude != null && exclude.Contains(id)) continue;
                    if (_ids.Add(id)) sveMarkers++;
                }
                sveMarkers += EventGatingTables.AddDirectPrerequisites(keys, seeds, _ids, exclude);
            }

            // Seven Deadly Sins' scene-only unlocks and its Wolf Staff pickup flag (SdsUnlocks).
            int sdsMarkers = 0;
            if (sdsInstalled)
                foreach (string id in SdsUnlocks.RewoundEventIds)
                {
                    if (exclude != null && exclude.Contains(id)) continue;
                    if (_ids.Add(id)) sdsMarkers++;
                }

            // Sunberry Village's Bottom, Golden Sunberry, Moonberry shop and Alpaca scenes (SbvUnlocks).
            int sbvMarkers = 0;
            if (sbvInstalled)
                foreach (string id in SbvUnlocks.RewoundEventIds)
                {
                    if (exclude != null && exclude.Contains(id)) continue;
                    if (_ids.Add(id)) sbvMarkers++;
                }

            // Ridgeside Village's story scenes that a map patch, a shop or an order board is keyed on (RsvUnlocks).
            int rsvMarkers = 0;
            if (rsvInstalled)
                foreach (string id in RsvUnlocks.RewoundEventIds)
                {
                    if (exclude != null && exclude.Contains(id)) continue;
                    if (_ids.Add(id)) rsvMarkers++;
                }

            int grants = _ids.Count;
            // Chain roots: relationship-gated scenes (skipped by the re-seed, so they replay) and
            // the vanilla always-replayable ids. A scene gated "e <root>" replays with its root.
            var roots = new HashSet<string>(RelationshipEventIndex.Ids, StringComparer.Ordinal);
            roots.UnionWith(baseReplayableIds);
            EventGatingTables.PropagateChains(keys, _ids, roots, exclude);
            monitor.Log(
                $"Replayable-cutscene scan: flagged {grants} unlock-granting event id(s) " +
                $"({markers} museum reward marker(s), {triggerMarkers} trigger action marker(s), " +
                $"{powerMarkers} power scene(s), {sveMarkers} Stardew Valley Expanded unlock scene(s), " +
                $"{sdsMarkers} Seven Deadly Sins unlock marker(s), {sbvMarkers} Sunberry Village unlock scene(s), " +
                $"{timerIds.Count} countdown scene(s){(timerIds.Count > 0 ? " [" + string.Join(",", timerIds) + "]" : "")}) and " +
                $"{_ids.Count - grants} chained follow-up(s) across {locationNames.Count} location(s).",
                LogLevel.Trace);
        }

        /// <summary>Event ids the museum rewards mark seen, read from the live Data/MuseumRewards.</summary>
        private static IEnumerable<string> LoadMuseumRewardMarkers(IGameContentHelper content)
        {
            Dictionary<string, MuseumRewards> rewards;
            try
            {
                rewards = content.Load<Dictionary<string, MuseumRewards>>("Data/MuseumRewards");
            }
            catch (Exception ex)
            {
                PatchLog.Trace($"Data/MuseumRewards: not loaded ({ex.GetType().Name}); no reward markers.");
                return Array.Empty<string>();
            }
            if (rewards == null) return Array.Empty<string>();
            var lists = new List<IEnumerable<string>>();
            foreach (MuseumRewards reward in rewards.Values)
                lists.Add(reward?.RewardActions);
            return MuseumRewardMarkers.EventIds(lists);
        }

        /// <summary>Event ids that Data/Powers rows read as their unlock.</summary>
        private static HashSet<string> LoadPowerEventIds(IGameContentHelper content)
        {
            Dictionary<string, StardewValley.GameData.Powers.PowersData> powers;
            try
            {
                powers = content.Load<Dictionary<string, StardewValley.GameData.Powers.PowersData>>("Data/Powers");
            }
            catch (Exception ex)
            {
                PatchLog.Trace($"Data/Powers: not loaded ({ex.GetType().Name}); no power scenes.");
                return new HashSet<string>(StringComparer.Ordinal);
            }
            var conditions = new List<string>();
            if (powers != null)
                foreach (StardewValley.GameData.Powers.PowersData power in powers.Values)
                    conditions.Add(power?.UnlockedCondition);
            return PowerEventMarkers.EventIds(conditions);
        }

        /// <summary>Event ids the trigger actions mark seen, read from the live Data/TriggerActions.</summary>
        private static IEnumerable<string> LoadTriggerActionMarkers(IGameContentHelper content, bool resendBetterStartGift)
        {
            List<TriggerActionData> rows;
            try
            {
                rows = content.Load<List<TriggerActionData>>("Data/TriggerActions");
            }
            catch (Exception ex)
            {
                PatchLog.Trace($"Data/TriggerActions: not loaded ({ex.GetType().Name}); no trigger action markers.");
                return Array.Empty<string>();
            }
            if (rows == null) return Array.Empty<string>();
            var parsed = new List<TriggerActionMarkers.Row>(rows.Count);
            foreach (TriggerActionData row in rows)
                if (row != null)
                    parsed.Add(new TriggerActionMarkers.Row(row.Id, row.Action, row.Actions));
            return TriggerActionMarkers.EventIds(parsed, resendBetterStartGift);
        }
    }
}
