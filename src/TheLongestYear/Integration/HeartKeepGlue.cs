using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Characters;
using TheLongestYear.Core;

namespace TheLongestYear.Integration
{
    /// <summary>The game side of the heart keeps (<see cref="HeartKeeps"/>): reads the farmer's
    /// friendships into the record of most hearts reached, and gives every villager on that record
    /// their shrine rows.</summary>
    internal static class HeartKeepGlue
    {
        /// <summary>Drop the rows (a save the mod is not running on).</summary>
        public static void Clear()
        {
            HeartKeeps.SetCurrent(System.Array.Empty<HeartKeepEntry>());
            UpgradeCatalog.SetHeartRows(System.Array.Empty<UpgradeDefinition>());
        }

        /// <summary>Raise the record to the hearts held now, then rebuild the rows from it. Runs on
        /// save load, every morning and every night; the record is written with the save.</summary>
        public static void Refresh(MetaState meta, IMonitor monitor)
        {
            Farmer p = Game1.player;
            if (meta == null || p == null) return;
            var live = new List<KeyValuePair<string, int>>();
            foreach (string name in p.friendshipData.Keys)
                if (NPC.TryGetData(name, out _))
                    live.Add(new KeyValuePair<string, int>(name, p.friendshipData[name].Points));
            bool changed = HeartKeeps.Record(meta, live);

            var villagers = new List<VillagerInfo>();
            foreach (string name in meta.MostHearts.Keys.OrderBy(n => n, System.StringComparer.Ordinal))
                if (NPC.TryGetData(name, out CharacterData data))
                    villagers.Add(new VillagerInfo(name, NPC.GetDisplayName(name), data.CanBeRomanced));
            IReadOnlyList<HeartKeepEntry> entries = HeartKeeps.Select(villagers, meta);
            HeartKeeps.SetCurrent(entries);
            UpgradeCatalog.SetHeartRows(HeartKeeps.Rows(entries));
            if (changed)
                monitor?.Log($"Heart keeps: most hearts reached is now [{string.Join(", ", meta.MostHearts.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value}"))}]; rows for {entries.Count} villager(s).", LogLevel.Trace);
        }

        /// <summary>The most hearts ever reached with the villager a keep slug names, counting the
        /// hearts held now; -1 for a slug with no rows.</summary>
        public static int Reached(MetaState meta, Farmer p, string slug)
        {
            if (meta == null || HeartKeeps.BySlug(slug) is not HeartKeepEntry entry) return -1;
            string name = entry.Villager.Name;
            int live = p != null && p.friendshipData.TryGetValue(name, out Friendship f) && f != null ? f.Points : 0;
            return HeartKeeps.Reached(meta, name, live);
        }
    }
}
