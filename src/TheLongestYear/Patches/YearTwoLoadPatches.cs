using System.Collections.Generic;
using HarmonyLib;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Loop;

namespace TheLongestYear.Patches
{
    /// <summary>Lists the farms Year 2 can be begun from in Load Game, and marks every Year 2 farm there.</summary>
    [HarmonyPatch(typeof(LoadGameMenu))]
    internal static class YearTwoListPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPostfix]
        [HarmonyPatch("FindSaveGames")]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static void AfterFind(string filter, List<Farmer> __result)
        {
            foreach (Farmer farmer in YearTwoSave.UnbegunFarmers())
                if (string.IsNullOrWhiteSpace(filter) || Matches(farmer.Name, filter) || Matches(farmer.farmName.Value, filter))
                    Insert(__result, farmer);
        }

        /// <summary>By last save, newest first, as the game sorts the rest. A search leaves nulls in the list.</summary>
        private static void Insert(List<Farmer> farms, Farmer farmer)
        {
            int at = farms.FindIndex(other => other != null && other.saveTime < farmer.saveTime);
            farms.Insert(at < 0 ? farms.Count : at, farmer);
        }

        /// <summary>No delete button on a Year 2 not begun yet: there is no farm to delete, and the clear
        /// save behind it is the only copy of that win.</summary>
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPostfix]
        [HarmonyPatch(nameof(LoadGameMenu.UpdateButtons))]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static void AfterUpdateButtons(LoadGameMenu __instance)
        {
            for (int i = 0; i < __instance.deleteButtons.Count; i++)
                if (__instance.currentItemIndex + i < __instance.MenuSlots.Count
                    && __instance.MenuSlots[__instance.currentItemIndex + i] is LoadGameMenu.SaveFileSlot slot
                    && YearTwoSave.IsUnbegun(slot.Farmer?.slotName))
                    __instance.deleteButtons[i].visible = false;
        }

        private static bool Matches(string text, string filter)
            => text?.Contains(filter, System.StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>A Year 2 rewind that was cut short is finished before its farm is listed or loaded, and what
    /// is kept for a farm's rewinds goes when the player deletes the farm.</summary>
    [HarmonyPatch]
    internal static class YearTwoRewindPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(SaveGame), nameof(SaveGame.Load))]
        private static bool BeforeLoad(string filename) => YearTwoRewind.BeforeLoad(filename);

        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(LoadGameMenu), "FindSaveGames")]
        private static void BeforeFind() => YearTwoRewind.BeforeList();

        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(LoadGameMenu), "deleteFile")]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static void BeforeDelete(LoadGameMenu __instance, int which, out string __state)
            => __state = (__instance.MenuSlots[which] as LoadGameMenu.SaveFileSlot)?.Farmer?.slotName;

        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(LoadGameMenu), "deleteFile")]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static void AfterDelete(string __state) => YearTwoRewind.Forget(__state);
    }

    [HarmonyPatch(typeof(LoadGameMenu.SaveFileSlot))]
    internal static class YearTwoSlotPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPrefix]
        [HarmonyPatch(nameof(LoadGameMenu.SaveFileSlot.Activate))]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static bool BeforeActivate(LoadGameMenu.SaveFileSlot __instance)
        {
            if (!YearTwoSave.IsUnbegun(__instance.Farmer?.slotName))
            {
                if (YearTwoRewind.BeforeLoad(__instance.Farmer?.slotName)) return true;
                Game1.playSound("cancel");
                YearTwoRewind.ShowStuck();
                return false;
            }
            string made = YearTwoSave.Begin(__instance.Farmer.slotName);
            if (made == null)
            {
                Game1.playSound("cancel");
                return false;
            }
            __instance.Farmer.slotName = made;
            return true;
        }

        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPostfix]
        [HarmonyPatch("slotSubName")]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static void AfterSubName(LoadGameMenu.SaveFileSlot __instance, ref string __result)
        {
            if (YearTwoSave.IsYearTwo(__instance.Farmer?.slotName))
                __result = Strings.Get("load.year2", new Dictionary<string, string> { ["farm"] = __result });
        }
    }
}
