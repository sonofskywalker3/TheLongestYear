using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Objects;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Marks the time the game spends building the stash's menu, so
    /// <see cref="JunimoStashGridPatch"/> changes that chest's grid and no other.
    /// </summary>
    [HarmonyPatch]
    internal static class JunimoStashMenuBuildPatch
    {
        /// <summary>Slots of the stash whose menu is being built, or 0.</summary>
        internal static int BuildingCapacity { get; private set; }

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (ConstructorInfo ctor in typeof(ItemGrabMenu).GetConstructors())
                if (Array.Exists(ctor.GetParameters(), p => p.Name == "sourceItem"))
                    yield return ctor;
        }

        private static void Prefix(Item sourceItem)
        {
            // The phone game sizes its chest grid with its own code.
            if (Constants.TargetPlatform == GamePlatform.Android) return;
            BuildingCapacity = sourceItem is Chest chest
                && chest.modData?.ContainsKey(JunimoStashService.StashModDataKey) == true
                    ? chest.GetActualCapacity()
                    : 0;
        }

        // A finalizer, so a throwing constructor cannot leave the mark on for the next chest.
        private static void Finalizer() => BuildingCapacity = 0;
    }

    /// <summary>
    /// Draws the stash's slots in full rows (<see cref="StashGrid"/>). The menu works out its
    /// controller neighbours from the grid's own row count, so they follow.
    /// </summary>
    [HarmonyPatch]
    internal static class JunimoStashGridPatch
    {
        private const int HalfSlotWidth = 32;

        private static IEnumerable<MethodBase> TargetMethods() => typeof(InventoryMenu).GetConstructors();

        private static void Prefix(ref int xPosition, bool playerInventory, int capacity, ref int rows)
        {
            if (playerInventory || capacity <= 0 || rows <= 0) return;
            if (capacity != JunimoStashMenuBuildPatch.BuildingCapacity) return;

            int fullRows = StashGrid.Rows(capacity, rows);
            if (fullRows == rows) return;

            // The game centred the grid for its own column count.
            xPosition -= (capacity / fullRows - capacity / rows) * HalfSlotWidth;
            rows = fullRows;
        }
    }

    /// <summary>
    /// Going up from the player's items into the stash with a controller. The game shifts the slot
    /// number for the difference in width after it has picked the row, so from the ends of the
    /// player's row it lands on the wrong row of the stash, at the far side.
    /// </summary>
    [HarmonyPatch(typeof(ItemGrabMenu), "customSnapBehavior")]
    internal static class JunimoStashSnapUpPatch
    {
        private const int Up = 0;
        private const int FirstChestSlotId = 53910;

        // ReSharper disable once InconsistentNaming — Harmony convention.
        private static bool Prefix(ItemGrabMenu __instance, int direction, int oldID)
        {
            if (direction != Up || Constants.TargetPlatform == GamePlatform.Android) return true;
            if (__instance.sourceItem is not Chest chest
                || chest.modData?.ContainsKey(JunimoStashService.StashModDataKey) != true)
                return true;

            InventoryMenu grid = __instance.ItemsToGrabMenu;
            InventoryMenu player = __instance.inventory;
            if (!__instance.showReceivingMenu || grid == null || player == null) return true;

            int playerColumns = player.capacity / player.rows;
            if (oldID < 0 || oldID >= playerColumns) return true;

            ClickableComponent target = __instance.getComponentWithID(
                FirstChestSlotId + StashGrid.SlotAbove(oldID, playerColumns, grid.capacity, grid.rows));
            if (target == null) return true;

            __instance.currentlySnappedComponent = target;
            __instance.snapCursorToCurrentSnappedComponent();
            return false;
        }
    }
}
