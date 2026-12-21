using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewValley;
using StardewValley.Buffs;
using StardewValley.Monsters;
using StardewValley.Objects;

namespace TheLongestYear.Loop
{
    /// <summary>Stat rings (Magnet, Lucky, the gem rings, Crabshell, Immunity Band). Vanilla adds
    /// each worn item's AddEquipmentEffects when BuffManager.GetValues recalculates (BuffManager.cs
    /// GetValues, the GetEquippedItems loop); this adds the ring powers in effect to the same
    /// result. Farmer.GetEquippedItems itself is left alone: IsEquippedItem (dye, tailoring and
    /// forge menus) and the 1.6 save migrator read it too and must never see a ring that is in
    /// no slot.</summary>
    [HarmonyPatch(typeof(BuffManager), nameof(BuffManager.GetValues))]
    internal static class RingPowerStatsPatch
    {
        // ReSharper disable once InconsistentNaming
        private static void Prefix(BuffManager __instance, out bool __state)
        {
            __state = false;
            if (!RingPowerService.AnyHeld) return;
            Farmer who = Game1.player;
            if (who == null || !ReferenceEquals(__instance, who.buffs)) return;
            try
            {
                // Settles a ring swap first (it may mark the values dirty), then notes whether
                // vanilla is about to recalculate.
                if (RingPowerService.InEffect(who).Count == 0) return;
                __state = __instance.Dirty;
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.stats.prefix", $"Ring power stats (before) failed: {ex}"); }
        }

        // ReSharper disable once InconsistentNaming
        private static void Postfix(BuffEffects __result, bool __state)
        {
            if (!__state || __result == null) return;
            try
            {
                List<Ring> rings = RingPowerService.InEffect(Game1.player);
                for (int i = 0; i < rings.Count; i++)
                    rings[i].AddEquipmentEffects(__result);
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.stats", $"Ring power stats failed: {ex}"); }
        }
    }

    /// <summary>Rings vanilla asks about by id: Slime Charmer (Farmer.takeDamage, GreenSlime),
    /// Thorns and Ring of Yoba (Farmer.takeDamage), Sturdy (Buff constructor).</summary>
    [HarmonyPatch(typeof(Farmer), nameof(Farmer.isWearingRing))]
    internal static class RingPowerWornPatch
    {
        // ReSharper disable once InconsistentNaming
        private static void Postfix(Farmer __instance, string itemId, ref bool __result)
        {
            if (__result || !RingPowerService.AnyHeld) return;
            try
            {
                List<Ring> rings = RingPowerService.InEffect(__instance);
                for (int i = 0; i < rings.Count; i++)
                {
                    if (!rings[i].GetsEffectOfRing(itemId)) continue;
                    __result = true;
                    return;
                }
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.worn", $"Ring power worn check failed: {ex}"); }
        }
    }

    /// <summary>Slime Charmer's damage block, done here as well. Farmer.takeDamage asks
    /// isWearingRing("520") for it, and in the game that one call does not reach
    /// <see cref="RingPowerWornPatch"/> (seen 2026-12-21: 40 of 40 slime hits hurt with the power,
    /// none with the ring, while the Thorns and Yoba questions later in the same method were
    /// answered). So a slime's hit is turned away before the method runs.</summary>
    [HarmonyPatch(typeof(Farmer), nameof(Farmer.takeDamage), new Type[] { typeof(int), typeof(bool), typeof(Monster) })]
    internal static class RingPowerSlimeCharmPatch
    {
        private const string SlimeCharmerRingId = "520";

        // ReSharper disable once InconsistentNaming
        private static bool Prefix(Farmer __instance, Monster damager)
        {
            if (!RingPowerService.AnyHeld || !(damager is GreenSlime || damager is BigSlime)) return true;
            try
            {
                List<Ring> rings = RingPowerService.InEffect(__instance);
                for (int i = 0; i < rings.Count; i++)
                {
                    if (rings[i].GetsEffectOfRing(SlimeCharmerRingId)) return false;
                }
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.charm", $"Ring power slime check failed: {ex}"); }
            return true;
        }
    }

    /// <summary>The count form of the same question. A ring power adds one, and only while no worn
    /// ring gives its effect, so a worn ring and its power never both count.</summary>
    [HarmonyPatch(typeof(Farmer), nameof(Farmer.GetEffectsOfRingMultiplier))]
    internal static class RingPowerMultiplierPatch
    {
        // ReSharper disable once InconsistentNaming
        private static void Postfix(Farmer __instance, string ringId, ref int __result)
        {
            if (!RingPowerService.AnyHeld) return;
            try
            {
                List<Ring> rings = RingPowerService.InEffect(__instance);
                for (int i = 0; i < rings.Count; i++)
                    __result += rings[i].GetEffectsOfRingMultiplier(ringId);
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.multiplier", $"Ring power count failed: {ex}"); }
        }
    }

    /// <summary>Kill rings (Warrior, Vampire, Savage, Napalm). Vanilla calls onMonsterSlay on both
    /// ring slots inside the private GameLocation.onMonsterKilled; this does the same for the ring
    /// powers in effect once that method has run. Matched by name only: the method gained a
    /// parameter in a later 1.6 build.</summary>
    [HarmonyPatch(typeof(GameLocation), "onMonsterKilled")]
    internal static class RingPowerMonsterSlainPatch
    {
        // ReSharper disable once InconsistentNaming
        private static void Postfix(GameLocation __instance, Farmer who, Monster monster)
        {
            if (!RingPowerService.AnyHeld) return;
            try
            {
                List<Ring> rings = RingPowerService.InEffect(who);
                for (int i = 0; i < rings.Count; i++)
                    rings[i].onMonsterSlay(monster, __instance, who);
            }
            catch (Exception ex) { PatchLog.WarnOnce("ringpower.slain", $"Ring power kill effect failed: {ex}"); }
        }
    }
}
