using System.Collections.Generic;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>Notes which rings the farmer has owned, and in which loop each was first seen, into
    /// <see cref="MetaState.RingsFirstOwnedLoop"/>. A ring power is sold from the loop after that
    /// one. Rings are seen as they land in the inventory (so one picked up and sold the same day
    /// still counts) and in the two ring slots on DayStarted and Saving. In memory only: the
    /// record is written with the game's own save.</summary>
    internal static class RingOwnershipRecorder
    {
        /// <summary>The ring's own id, then the ids of the rings inside a combined ring. Nothing
        /// for an item that is not a ring.</summary>
        public static IEnumerable<string> RingIdsIn(Item item)
        {
            if (item is not Ring ring) yield break;
            yield return ring.ItemId;
            if (ring is not CombinedRing combined) yield break;
            foreach (Ring part in combined.combinedRings)
                foreach (string id in RingIdsIn(part))
                    yield return id;
        }

        /// <summary>Both ring slots, with a combined ring's parts listed one by one.</summary>
        public static List<string> WornRingIds(Farmer who)
        {
            var ids = new List<string>();
            if (who == null) return ids;
            ids.AddRange(RingIdsIn(who.leftRing.Value));
            ids.AddRange(RingIdsIn(who.rightRing.Value));
            return ids;
        }

        /// <summary>Record every ring in the inventory and the ring slots.</summary>
        public static void RecordHeld(MetaState meta, Farmer who, IMonitor monitor)
        {
            if (who == null) return;
            RecordItems(meta, who.Items, monitor);
            RecordItems(meta, new Item[] { who.leftRing.Value, who.rightRing.Value }, monitor);
        }

        /// <summary>Record the rings among these items.</summary>
        public static void RecordItems(MetaState meta, IEnumerable<Item> items, IMonitor monitor)
        {
            if (meta == null || items == null || !RunActivation.IsActive) return;
            foreach (Item item in items)
                foreach (string ringId in RingIdsIn(item))
                    if (RingPowers.Record(meta, ringId))
                        monitor.Log($"Ring recorded: {ringId} first owned in loop {meta.CompletedResets}; its power is sold from the next loop.", LogLevel.Info);
        }
    }
}
