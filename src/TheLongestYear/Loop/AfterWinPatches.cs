using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Characters;
using StardewValley.GameData.Crops;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>Live read of the After the Win powers for the patches below. Wired on load and cleared
    /// on return to title, so it is false on any save that is not a Longest Year run.</summary>
    internal static class AfterWinLive
    {
        internal static Func<string, bool> IsOn;

        /// <summary>A power was bought or switched: refresh what does not re-read it by itself.</summary>
        internal static Action<string> Changed;

        internal static bool On(string id) => IsOn?.Invoke(id) == true;
    }

    /// <summary>Double Output (a 50% chance that a machine's result is two) and Overnight Machines
    /// (whatever is loaded is ready by morning). Runs after <see cref="MachineSpeedPatch"/>. Incubators
    /// are left alone: their "output" is the egg.</summary>
    [HarmonyPatch(typeof(StardewValley.Object), nameof(StardewValley.Object.OutputMachine))]
    internal static class AfterWinMachinePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Postfix(StardewValley.Object __instance, bool probe, bool heldObjectOnly, bool __result)
        {
            if (!__result || probe || __instance?.GetMachineData()?.IsIncubator == true) return;
            // heldObjectOnly makes the product afresh when it is collected (honey), so it rolls again.
            RollDouble(__instance);
            // A cask counts days, not minutes (AfterWinCaskPatch).
            if (!heldObjectOnly && __instance is not Cask) HurryOvernight(__instance);
        }

        internal static void RollDouble(StardewValley.Object machine)
        {
            StardewValley.Object made = machine?.heldObject.Value;
            if (made == null || made.maximumStackSize() <= 1 || !AfterWinLive.On(AfterWinPowers.DoubleOutput)
                || Game1.random.NextDouble() >= AfterWinPowers.DoubleOutputChance)
                return;
            made.Stack *= 2;
            PatchLog.Trace($"{AfterWinPowers.DoubleOutput}: {machine.Name} makes {made.Stack} {made.Name}.");
        }

        internal static void HurryOvernight(StardewValley.Object machine)
        {
            if (machine?.heldObject.Value == null || machine.MinutesUntilReady <= 0 || !AfterWinLive.On(AfterWinPowers.OvernightMachines))
                return;
            int before = machine.MinutesUntilReady;
            machine.MinutesUntilReady = AfterWinPowers.OvernightMinutes(before, Utility.CalculateMinutesUntilMorning(Game1.timeOfDay));
            if (machine.MinutesUntilReady != before)
                PatchLog.Trace($"{AfterWinPowers.OvernightMachines}: {machine.Name} ready in {machine.MinutesUntilReady} min (was {before}).");
        }
    }

    /// <summary>The same two powers for tappers, which the tree fills itself instead of through
    /// Object.OutputMachine.</summary>
    [HarmonyPatch(typeof(Tree), nameof(Tree.UpdateTapperProduct))]
    internal static class AfterWinTapperPatch
    {
        private static void Prefix(StardewValley.Object tapper, out StardewValley.Object __state)
            => __state = tapper?.heldObject.Value;

        private static void Postfix(StardewValley.Object tapper, StardewValley.Object __state)
        {
            // Unchanged: the tree had nothing new to put in it.
            if (tapper == null || ReferenceEquals(tapper.heldObject.Value, __state)) return;
            AfterWinMachinePatch.RollDouble(tapper);
            AfterWinMachinePatch.HurryOvernight(tapper);
        }
    }

    /// <summary>Overnight Machines for casks: the drink is finished (iridium) the next morning. Vanilla
    /// climbs one quality step per night, so start it on the last step.</summary>
    [HarmonyPatch(typeof(Cask), nameof(Cask.DayUpdate))]
    internal static class AfterWinCaskPatch
    {
        private const int StepBelowIridium = 2;

        private static void Prefix(Cask __instance)
        {
            StardewValley.Object held = __instance?.heldObject.Value;
            if (held == null || !AfterWinLive.On(AfterWinPowers.OvernightMachines)) return;
            if (held.Quality < StepBelowIridium) held.Quality = StepBelowIridium;
            __instance.daysToMature.Value = 0f;
        }
    }

    /// <summary>Evergreen: the farm ignores seasons the way Ginger Island does, so any crop can be
    /// planted, grows, and survives the change of season.</summary>
    [HarmonyPatch(typeof(GameLocation), nameof(GameLocation.SeedsIgnoreSeasonsHere))]
    internal static class AfterWinEvergreenPatch
    {
        private static void Postfix(GameLocation __instance, ref bool __result)
        {
            if (!__result && __instance is { IsFarm: true } && AfterWinLive.On(AfterWinPowers.Evergreen))
                __result = true;
        }
    }

    /// <summary>Giant's Harvest: every crop gives twice its normal yield on average. The crop's data is
    /// changed for the length of the one harvest call and put back in a finalizer, so every way to
    /// harvest (hand, scythe, Junimo) gets it.</summary>
    [HarmonyPatch(typeof(Crop), nameof(Crop.harvest))]
    internal static class AfterWinHarvestPatch
    {
        // Vanilla rolls the sunflower's seeds separately and ignores its stack size.
        private const string SunflowerId = "421";

        internal readonly record struct Before(CropData Data, int Min, int Max, float PerLevel, double Extra, bool Sunflower);

        private static void Prefix(Crop __instance, out Before __state)
        {
            __state = default;
            if (__instance == null || !AfterWinLive.On(AfterWinPowers.GiantsHarvest)) return;
            CropData data = __instance.GetData();
            if (data == null) return;
            __state = new Before(data, data.HarvestMinStack, data.HarvestMaxStack, data.HarvestMaxIncreasePerFarmingLevel,
                data.ExtraHarvestChance, __instance.indexOfHarvest.Value == SunflowerId);
            int min = Math.Max(1, data.HarvestMinStack);
            data.HarvestMinStack = min * 2;
            data.HarvestMaxStack = Math.Max(min, data.HarvestMaxStack) * 2;
            data.HarvestMaxIncreasePerFarmingLevel *= 2;
            data.ExtraHarvestChance = AfterWinPowers.DoubledExtraChance(data.ExtraHarvestChance);
        }

        private static void Finalizer(Crop __instance, int xTile, int yTile, JunimoHarvester junimoHarvester, Before __state)
        {
            if (__state.Data == null) return;
            __state.Data.HarvestMinStack = __state.Min;
            __state.Data.HarvestMaxStack = __state.Max;
            __state.Data.HarvestMaxIncreasePerFarmingLevel = __state.PerLevel;
            __state.Data.ExtraHarvestChance = __state.Extra;
            // A picked sunflower has turned into its seeds by now: hand over the second flower here.
            if (!__state.Sunflower || __instance.indexOfHarvest.Value == SunflowerId) return;
            Item flower = ItemRegistry.Create("(O)" + SunflowerId);
            if (junimoHarvester != null) junimoHarvester.tryToAddItemToHut(flower);
            else Game1.createItemDebris(flower, new Vector2(xTile * 64 + 32, yTile * 64 + 32), -1);
        }
    }

    /// <summary>Giant's Harvest for giant crops, which drop their own items.</summary>
    [HarmonyPatch(typeof(GiantCrop), "TryGetDrop")]
    internal static class AfterWinGiantCropPatch
    {
        private static void Postfix(Item __result)
        {
            if (__result != null && __result.maximumStackSize() > 1 && AfterWinLive.On(AfterWinPowers.GiantsHarvest))
                __result.Stack *= 2;
        }
    }

    /// <summary>Tireless: no action costs energy. The same gate as <see cref="EnergyDrainPatch"/>: only the
    /// local player, only losses, only while awake (the night and the 2am pass-out set energy too).</summary>
    [HarmonyPatch(typeof(Farmer), nameof(Farmer.Stamina), MethodType.Setter)]
    internal static class AfterWinTirelessPatch
    {
        private const int PassOutTime = 2600;

        [HarmonyPriority(Priority.Last)]
        private static void Prefix(Farmer __instance, ref float value)
        {
            if (__instance == null || !ReferenceEquals(__instance, Game1.player) || value >= __instance.Stamina) return;
            if (Game1.newDay || Game1.timeOfDay >= PassOutTime || !AfterWinLive.On(AfterWinPowers.Tireless)) return;
            value = __instance.Stamina;
        }
    }

    /// <summary>Untouchable: nothing that hits the player does damage (monsters, their shots, bombs).</summary>
    [HarmonyPatch(typeof(Farmer), nameof(Farmer.takeDamage))]
    internal static class AfterWinUntouchablePatch
    {
        private static bool Prefix(Farmer __instance)
            => !ReferenceEquals(__instance, Game1.player) || !AfterWinLive.On(AfterWinPowers.Untouchable);
    }
}
