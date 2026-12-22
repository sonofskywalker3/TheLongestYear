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
                    __result.Add(farmer);
        }

        private static bool Matches(string text, string filter)
            => text?.Contains(filter, System.StringComparison.OrdinalIgnoreCase) == true;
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
            if (!YearTwoSave.IsUnbegun(__instance.Farmer?.slotName)) return true;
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
