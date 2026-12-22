using System;
using HarmonyLib;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;
using TheLongestYear.Loop;

namespace TheLongestYear.Patches
{
    /// <summary>Year 2's Friendship and Walnuts weeks change what a gift is worth (<see cref="YearTwoPay.Gift"/>).
    /// Only the friendship a gift itself gives: talking, quests and scenes are untouched.</summary>
    // ReSharper disable InconsistentNaming - Harmony convention.
    // ReSharper disable UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
    [HarmonyPatch]
    internal static class YearTwoGiftPatches
    {
        private static string _giving;

        [HarmonyPrefix, HarmonyPatch(typeof(NPC), nameof(NPC.receiveGift))]
        private static void BeforeGift(NPC __instance) => _giving = GrandpaShrineReadout.Active ? __instance.Name : null;

        [HarmonyFinalizer, HarmonyPatch(typeof(NPC), nameof(NPC.receiveGift))]
        private static void AfterGift() => _giving = null;

        [HarmonyPrefix, HarmonyPatch(typeof(Farmer), nameof(Farmer.changeFriendship))]
        private static void BeforeChange(ref int amount, NPC n)
        {
            if (_giving == null || n?.Name != _giving || ParrotJobGlue.Run() is not { } run) return;
            amount = YearTwoPay.Gift(amount,
                run.YearTwoGoals.Exists(g => g.Kind == WeekGoalKind.Hearts && string.Equals(g.Subject, _giving, StringComparison.Ordinal)),
                ActiveEffectsProvider.ActiveBonus(YearTwoPay.GiftsUp), ActiveEffectsProvider.ActiveLiability(YearTwoPay.GiftsDown));
        }
    }
}
