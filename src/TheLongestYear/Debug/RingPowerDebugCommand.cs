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
            "earlier <ringId|all> (owned in an earlier loop: unlocked now) | forget <ringId|all> | buy <ringId|boostId> | stats | " +
            "wear <ringId|off> (put a real ring in the left slot the way the inventory does, or take it off) | " +
            "kill (from half health, a Green Slime beside you, killed by you: the on-kill rings fire) | " +
            "hit [slime|bat] [times] (that monster beside you deals contact damage: the on-hit rings fire) | " +
            "debuff (how long a new Slimed debuff would last)";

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
                case "wear" when target != null:
                    Wear(monitor, target);
                    break;
                case "kill":
                    Kill(monitor);
                    break;
                case "hit":
                    Hit(monitor, target ?? SlimeAttacker, args.Length > MinArgsWithTarget && int.TryParse(args[2], out int times) && times > 0 ? times : 1);
                    break;
                case "debuff":
                    monitor.Log($"tly_rings: a new Slimed debuff would last {new Buff(SlimedBuffId).millisecondsDuration} ms.", LogLevel.Info);
                    break;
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

        private const string Off = "off";
        private const int KillDamage = 9999;
        private const int TileSize = 64;

        /// <summary>Equips through <see cref="Farmer.Equip{TItem}(TItem, Netcode.NetRef{TItem})"/>, the call the
        /// inventory page makes, so the ring's own equip and unequip run.</summary>
        private static void Wear(IMonitor monitor, string target)
        {
            Farmer p = Game1.player;
            Ring ring = target.Equals(Off, StringComparison.OrdinalIgnoreCase) ? null : new Ring(RingPowers.Normalize(target));
            Ring old = p.Equip(ring, p.leftRing);
            monitor.Log($"tly_rings: left ring slot now {(ring == null ? "empty" : ring.ItemId)} (was {old?.ItemId ?? "empty"}).", LogLevel.Info);
            Stats(monitor);
        }

        /// <summary>A Green Slime one tile to the player's right, then damage that kills it, dealt by the
        /// player through the game's own damage path, so the kill reaches the on-kill ring code.</summary>
        private static void Kill(IMonitor monitor)
        {
            Farmer p = Game1.player;
            GameLocation here = p.currentLocation;
            var spot = new Microsoft.Xna.Framework.Vector2(p.Position.X + TileSize, p.Position.Y);
            var slime = new StardewValley.Monsters.GreenSlime(spot, 0);
            here.characters.Add(slime);
            // From half health, so a kill heal (Vampire) shows.
            p.health = Math.Min(p.health, p.maxHealth / 2);
            int healthBefore = p.health;
            float speedBefore = p.buffs.Speed;
            int debrisBefore = here.debris.Count;
            int spritesBefore = here.temporarySprites.Count;
            bool hit = here.damageMonster(slime.GetBoundingBox(), KillDamage, KillDamage, false, p);
            monitor.Log(
                $"tly_rings: kill {(hit ? "landed" : "missed")}, slime {(here.characters.Contains(slime) ? "still here" : "gone")}; " +
                $"health {healthBefore} -> {p.health}/{p.maxHealth}, speed buff {speedBefore} -> {p.buffs.Speed}, " +
                $"debris {debrisBefore} -> {here.debris.Count}, sprites {spritesBefore} -> {here.temporarySprites.Count}, buffs: {string.Join(", ", p.buffs.AppliedBuffIds.DefaultIfEmpty("none"))}.",
                LogLevel.Info);
        }

        private const string SlimeAttacker = "slime";
        private const string SlimedBuffId = "13";
        private const int HitDamage = 20;
        private const int HitStartHealth = 60;

        /// <summary>A monster one tile to the player's right deals contact damage through
        /// <see cref="Farmer.takeDamage"/>, the call a monster's touch makes, so the on-hit rings are asked.
        /// Each hit starts from the same health with the invincibility window cleared.</summary>
        private static void Hit(IMonitor monitor, string kind, int times)
        {
            Farmer p = Game1.player;
            GameLocation here = p.currentLocation;
            var spot = new Microsoft.Xna.Framework.Vector2(p.Position.X + TileSize, p.Position.Y);
            StardewValley.Monsters.Monster monster = kind.Equals(SlimeAttacker, StringComparison.OrdinalIgnoreCase)
                ? new StardewValley.Monsters.GreenSlime(spot, 0)
                : new StardewValley.Monsters.Bat(spot);
            here.characters.Add(monster);
            monster.currentLocation = here;   // a slime's touch plays a sound there
            int hurt = 0, blocked = 0, monsterStart = monster.Health;
            for (int i = 0; i < times; i++)
            {
                p.health = Math.Min(p.maxHealth, HitStartHealth);
                p.temporarilyInvincible = false;
                p.buffs.Remove(YobaBuffId);
                bool hadBlessing = p.hasBuff(YobaBuffId);
                p.takeDamage(HitDamage, false, monster);
                if (p.health < HitStartHealth) hurt++;
                else if (!hadBlessing && p.hasBuff(YobaBuffId)) blocked++;
            }
            monitor.Log(
                $"tly_rings: {times} hit(s) from a {monster.GetType().Name}: hurt {hurt}, blessed instead {blocked}, " +
                $"untouched {times - hurt - blocked}; last health {p.health}/{p.maxHealth}; monster health {monsterStart} -> {monster.Health}.",
                LogLevel.Info);
            here.characters.Remove(monster);
            p.temporarilyInvincible = false;
            p.health = p.maxHealth;
        }

        private const string YobaBuffId = "21";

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
