using System.Collections.Generic;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Integration
{
    /// <summary>The day Willy finds his boat sabotaged (Jeff, 2026-12-23): it does not run, and he works on it
    /// from morning to night. The boat back from the island is left alone, so nobody is stranded there.</summary>
    internal static class WillysBoat
    {
        internal const string Willy = "Willy";
        private const string Dock = "BoatTunnel";
        private const int Up = 0;
        private static readonly Point AtTheHull = new(6, 9);

        internal static bool IsBroken(RunState run) => run != null && FallingOut.IsFirstDay(run, Willy);

        /// <summary>Keeps him at the boat, whatever his day held.</summary>
        internal static void Tick(RunState run)
        {
            if (!IsBroken(run) || Game1.eventUp || Game1.getCharacterFromName(Willy) is not { } willy || willy.currentLocation?.Name == Dock) return;
            willy.ClearSchedule();
            willy.ignoreScheduleToday = true;
            Game1.warpCharacter(willy, Dock, AtTheHull);
            willy.faceDirection(Up);
            // The game's own frames for him at the plank: standing with his back to us, and the blow.
            willy.Sprite.setCurrentAnimation(new List<FarmerSprite.AnimationFrame> { new(8, 900), new(27, 300) });
            willy.Sprite.loop = true;
        }
    }

    /// <summary>The ticket machine sells nothing that day. Willy, right beside it, says why.</summary>
    [HarmonyPatch(typeof(BoatTunnel), nameof(BoatTunnel.checkAction))]
    internal static class WillysBoatTicketPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        // ReSharper disable InconsistentNaming - Harmony convention.
        [HarmonyPrefix]
        private static bool BeforeTicket(BoatTunnel __instance, xTile.Dimensions.Location tileLocation, ref bool __result)
        {
            if (!WillysBoat.IsBroken(FallingOutTalkPatch.Run())
                || __instance.doesTileHaveProperty(tileLocation.X, tileLocation.Y, "Action", "Buildings") != "BoatTicket"
                || !Game1.MasterPlayer.hasOrWillReceiveMail("willyBoatFixed")
                || Game1.getCharacterFromName(WillysBoat.Willy) is not { } willy) return true;
            Game1.DrawDialogue(new Dialogue(willy, null, FallingOutScript.Apart(WillysBoat.Willy, firstDay: true)));
            __result = true;
            return false;
        }
    }
}
