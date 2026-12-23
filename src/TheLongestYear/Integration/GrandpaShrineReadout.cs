using System;
using System.Collections.Generic;
using HarmonyLib;
using StardewModdingAPI;
using StardewValley;
using StardewValley.GameData.Characters;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Integration
{
    /// <summary>
    /// In Year 2, grandpa's shrine shows how far the season's candle is: farmer level and hearts across the
    /// town, each against this season's mark (Jeff, 2026-12-22). It costs nothing and takes no diamond. The
    /// note a farm finds there the first time stays the game's own.
    /// </summary>
    internal static class GrandpaShrineReadout
    {
        /// <summary>The loaded farm's state, or null on a farm the mod does not run on.</summary>
        internal static Func<MetaState> Meta = () => null;

        internal static bool Active => Meta() is { Year2Started: true };

        internal static (CandleTotals Held, CandleTotals Due) Read(Farmer who)
        {
            List<VillagerInfo> town = Town();
            var held = new CandleTotals(who.Level, CandleGoals.HeartsHeld(town, Points(who)));
            return (held, CandleGoals.Due((Core.Season)(int)Game1.season, CandleGoals.FullHearts(town)));
        }

        internal static Dictionary<string, int> Points(Farmer who)
        {
            var points = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string name in who.friendshipData.Keys)
                points[name] = who.friendshipData[name].Points;
            return points;
        }

        internal static string Text(Farmer who)
        {
            (CandleTotals held, CandleTotals due) = Read(who);
            return Strings.Get("year2.shrine", new Dictionary<string, string>
            {
                ["level"] = held.FarmerLevel.ToString(), ["leveldue"] = due.FarmerLevel.ToString(),
                ["hearts"] = held.Hearts.ToString(), ["heartsdue"] = due.Hearts.ToString(),
            });
        }

        /// <summary>Spring 1 of Year 2: the darkness blows out the candle the win lit. The farm lights its
        /// candles from this number whenever the player walks onto it.</summary>
        internal static void BlowOut() => Game1.getFarm().grandpaScore.Value = 0;

        /// <summary>A season passed: one candle for each season so far. A rewind puts them all out.</summary>
        internal static void LightCandle() => Game1.getFarm().grandpaScore.Value = (int)Game1.season + 1;

        /// <summary>Everyone who can be befriended in this game, met or not.</summary>
        internal static List<VillagerInfo> Town()
        {
            var town = new List<VillagerInfo>();
            foreach ((string name, CharacterData data) in Game1.characterData)
                if (!GameStateQuery.IsImmutablyFalse(data.CanSocialize))
                    town.Add(new VillagerInfo(name, name, data.CanBeRomanced));
            return town;
        }
    }

    [HarmonyPatch(typeof(Farm), nameof(Farm.checkAction))]
    internal static class GrandpaShrineReadoutPatch
    {
        // ReSharper disable once UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
        [HarmonyPrefix]
        // ReSharper disable once InconsistentNaming - Harmony convention.
        private static bool BeforeCheckAction(Farm __instance, xTile.Dimensions.Location tileLocation, Farmer who, ref bool __result)
        {
            if (!GrandpaShrineReadout.Active || !__instance.hasSeenGrandpaNote) return true;
            Microsoft.Xna.Framework.Point shrine = __instance.GetGrandpaShrinePosition();
            if (tileLocation.Y != shrine.Y || Math.Abs(tileLocation.X - shrine.X) > 1) return true;
            Game1.drawObjectDialogue(GrandpaShrineReadout.Text(who));
            SeasonGate.Learn(GrandpaShrineReadout.Meta(), GatePart.Grandpa);
            __result = true;
            return false;
        }
    }
}
