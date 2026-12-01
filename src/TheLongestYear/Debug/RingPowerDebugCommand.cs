using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using TheLongestYear.Core;
using TheLongestYear.Donations;
using TheLongestYear.Loop;

namespace TheLongestYear.DebugCommands
{
    /// <summary>Debug: inspect and set up the ring powers without playing a loop for each ring.
    /// Every edit is in memory only and persists on the next save, like any other MetaState edit.</summary>
    internal static class RingPowerDebugCommand
    {
        public const string Name = "tly_rings";
        public const string Description =
            "Debug: the ring powers. Usage: tly_rings list | record <ringId> (owned this loop: locked until the next) | " +
            "earlier <ringId|all> (owned in an earlier loop: unlocked now) | forget <ringId|all> | buy <ringId|boostId> | stats";

        private const int MinArgsWithTarget = 2;
        private const string AllRings = "all";

        public static void Run(IMonitor monitor, MetaStore store, BoostPurchaseService purchases, string[] args)
        {
            if (!Context.IsWorldReady) { monitor.Log("Load a save first.", LogLevel.Warn); return; }
            if (!RunActivation.IsActive || store == null) { monitor.Log("tly_rings: the mod is dormant on this save.", LogLevel.Warn); return; }
            MetaState meta = store.State;
            string verb = args.Length > 0 ? args[0].ToLowerInvariant() : "list";
            string target = args.Length >= MinArgsWithTarget ? args[1] : null;

            switch (verb)
            {
                case "list":
                    List(monitor, store);
                    break;
                case "stats":
                    Stats(monitor);
                    break;
                case "record" when target != null:
                    monitor.Log(RingPowers.Record(meta, target)
                        ? $"tly_rings: {RingPowers.Normalize(target)} recorded in loop {meta.CompletedResets}."
                        : $"tly_rings: {target} not recorded (already recorded, or not a ring with a power).", LogLevel.Info);
                    break;
                case "earlier" when target != null:
                    foreach (string ringId in Targets(target))
                        meta.RingsFirstOwnedLoop[ringId] = meta.CompletedResets - 1;
                    monitor.Log($"tly_rings: {string.Join(", ", Targets(target))} marked as first owned in loop {meta.CompletedResets - 1}.", LogLevel.Info);
                    break;
                case "forget" when target != null:
                    foreach (string ringId in Targets(target))
                        meta.RingsFirstOwnedLoop.Remove(ringId);
                    monitor.Log($"tly_rings: forgot {string.Join(", ", Targets(target))}.", LogLevel.Info);
                    break;
                case "buy" when target != null:
                {
                    BoostDefinition def = Find(target);
                    if (def == null) { monitor.Log($"tly_rings: no ring power for '{target}'.", LogLevel.Warn); break; }
                    if (purchases == null) { monitor.Log("tly_rings: boost service not wired yet.", LogLevel.Warn); break; }
                    monitor.Log($"tly_rings: buy {def.Id}: {purchases.TryBuy(def.Id)}.", LogLevel.Info);
                    break;
                }
                default:
                    monitor.Log(Description, LogLevel.Warn);
                    break;
            }
        }

        private static BoostDefinition Find(string target)
            => RingPowers.All.FirstOrDefault(d => d.RingId == RingPowers.Normalize(target)
                || string.Equals(d.Id.ToString(), target, StringComparison.OrdinalIgnoreCase));

        private static List<string> Targets(string target)
            => target.Equals(AllRings, StringComparison.OrdinalIgnoreCase)
                ? RingPowers.All.Select(d => d.RingId).ToList()
                : RingPowers.All.Where(d => d == Find(target)).Select(d => d.RingId).ToList();

        private static void List(IMonitor monitor, MetaStore store)
        {
            MetaState meta = store.State;
            Farmer who = Game1.player;
            List<string> worn = RingOwnershipRecorder.WornRingIds(who);
            List<Ring> inEffect = RingPowerService.InEffect(who);
            BoostContext ctx = BoostContextBuilder.Build(store.Run);
            monitor.Log($"tly_rings: loop {meta.CompletedResets}, {RingPowers.BoughtThisLoop(store.Run)} bought this loop, worn: {(worn.Count == 0 ? "none" : string.Join(", ", worn))}.", LogLevel.Info);
            foreach (BoostDefinition def in RingPowers.All)
            {
                string owned = meta.RingsFirstOwnedLoop.TryGetValue(def.RingId, out int loop) ? $"first owned loop {loop}" : "never owned";
                monitor.Log(
                    $"  {def.Id,-18} ring {def.RingId,-3} {owned,-20} " +
                    $"{(RingPowers.IsUnlocked(meta, def.RingId) ? "unlocked" : "locked"),-8} " +
                    $"{BoostPricing.CostOf(def, store.Run, ctx),4} JP  {BoostPurchase.StateOf(meta, store.Run, def.Id, ctx),-13} " +
                    $"{(RingPowers.IsCovered(def.RingId, worn) ? "covered by a worn ring" : "")}" +
                    $"{(inEffect.Any(r => r.ItemId == def.RingId) ? "IN EFFECT" : "")}",
                    LogLevel.Info);
            }
        }

        /// <summary>The numbers the stat rings change, and the by-id checks, as the game reads them now.</summary>
        private static void Stats(IMonitor monitor)
        {
            Farmer p = Game1.player;
            monitor.Log(
                $"tly_rings: magnetic radius {p.GetAppliedMagneticRadius()}, luck level {p.LuckLevel}, defense {p.buffs.Defense}, " +
                $"immunity {p.buffs.Immunity}, attack x{p.buffs.AttackMultiplier}, knockback x{p.buffs.KnockbackMultiplier}, " +
                $"crit chance x{p.buffs.CriticalChanceMultiplier}, crit power x{p.buffs.CriticalPowerMultiplier}, " +
                $"weapon speed x{p.buffs.WeaponSpeedMultiplier}, health {p.health}/{p.maxHealth}.",
                LogLevel.Info);
            monitor.Log(
                "tly_rings: counts as worn: " + string.Join(", ",
                    RingPowers.All.Where(d => p.isWearingRing(d.RingId)).Select(d => d.RingId).DefaultIfEmpty("none")) +
                $"; lights in this location: {p.currentLocation?.sharedLights.Count() ?? 0}.",
                LogLevel.Info);
        }
    }
}
