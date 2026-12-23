using System;
using HarmonyLib;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Integration
{
    /// <summary>Each villager's own words for their falling out. Someone with no row here has none written yet.</summary>
    internal static class FallingOutScript
    {
        internal static bool IsWritten(string name) => Visit(name) != null;

        /// <summary>What they come to the porch to say; "#$b#" starts a new page.</summary>
        internal static string Visit(string name) => name switch
        {
            "Emily" => Strings.Get("year2.falling-out.emily.visit"),
            "Leah" => Strings.Get("year2.falling-out.leah.visit"),
            "Linus" => Strings.Get("year2.falling-out.linus.visit"),
            "Willy" => Strings.Get("year2.falling-out.willy.visit"),
            _ => null,
        };

        /// <summary>What they say to the farmer while they keep away.</summary>
        /// <param name="firstDay">It is still the day they came by.</param>
        internal static string Apart(string name, bool firstDay) => name switch
        {
            "Emily" => Strings.Get("year2.falling-out.emily.apart"),
            "Leah" => Strings.Get("year2.falling-out.leah.apart"),
            "Linus" => Strings.Get("year2.falling-out.linus.apart"),
            "Willy" when firstDay => Strings.Get("year2.falling-out.willy.repairing"),
            "Willy" => Strings.Get("year2.falling-out.willy.apart"),
            _ => null,
        };
    }

    /// <summary>Someone keeping away from the farmer has one line, and takes no gift or delivery.</summary>
    [HarmonyPatch(typeof(NPC), nameof(NPC.checkAction))]
    internal static class FallingOutTalkPatch
    {
        internal static Func<RunState> Run = () => null;

        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        // ReSharper disable InconsistentNaming - Harmony convention.
        [HarmonyPrefix]
        private static bool BeforeTalk(NPC __instance, Farmer who, ref bool __result)
        {
            if (Run() is not { } run || !who.IsLocalPlayer || Game1.eventUp || Game1.dialogueUp || !who.CanMove
                || __instance.IsInvisible || __instance.isSleeping.Value || !FallingOut.IsApart(run, __instance.Name)
                || FallingOutScript.Apart(__instance.Name, FallingOut.IsFirstDay(run, __instance.Name)) is not { } line) return true;
            __instance.faceTowardFarmerForPeriod(4000, 3, faceAway: false, who);
            Game1.DrawDialogue(new Dialogue(__instance, null, line));
            __result = true;
            return false;
        }
    }
}
