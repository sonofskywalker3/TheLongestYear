using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;
using SObject = StardewValley.Object;

namespace TheLongestYear.Patches
{
    /// <summary>Year 2: how each of Joja's sites is stopped by standing in their way (<see cref="Sites"/>).</summary>
    internal static class SiteGlue
    {
        private const string Taro = "830", Gem = "(O)74", IridiumNode = "765", NodeMark = "TheLongestYear/JojaDeposit";
        private const int IridiumNodeHits = 16, LastMineFloor = 120;
        private const string DartsNut = "Darts", CoveNut = "Buried_IslandSouthEastCave_36_26";
        private const int DartsNuts = 3;
        /// <summary>The beach tile in front of the cave, and the rows its mouth takes up.</summary>
        private static readonly Point CoveDoor = new(29, 19);
        private static readonly int[] CoveMouthRows = { 18, 19 };

        internal static Func<RunState> Run = () => null;

        /// <summary>A site was stopped. Told once per site.</summary>
        internal static Action<TheLongestYear.Core.Season> Stopped = _ => { };

        /// <summary>This farm's run while it is in Year 2, otherwise null.</summary>
        internal static RunState Active => GrandpaShrineReadout.Active ? Run() : null;

        internal static bool Open(TheLongestYear.Core.Season site) => Active is { } run && Sites.Open(run, site);

        internal static void Stop(TheLongestYear.Core.Season site)
        {
            if (Active is { } run && Sites.Stop(run, site)) Stopped(site);
        }

        /// <summary>Once a second and before the night's judging: the sites that are looked at rather than told.</summary>
        internal static void Look()
        {
            if (Open(Sites.Farm) && TaroGrowing() >= Sites.TaroDue) Stop(Sites.Farm);
            if (Open(Sites.Cavern) && Game1.currentLocation is MineShaft shaft && IsDepositFloor(shaft)
                && Sites.DepositSeen(Run(), shaft.objects.Values.Count(o => o.modData.ContainsKey(NodeMark))))
                Stop(Sites.Cavern);
            if (CoveFlooded && Context.IsPlayerFree) HoldBackAtCove();
        }

        /// <summary>The water washes out whoever is in the cave, and stands in its mouth.</summary>
        private static void HoldBackAtCove()
        {
            if (Game1.currentLocation is IslandSouthEastCave)
                Game1.warpFarmer("IslandSouthEast", CoveDoor.X, CoveDoor.Y, Game1.right);
            if (Game1.currentLocation is not IslandSouthEast beach) return;
            foreach (int y in CoveMouthRows) beach.setTileProperty(CoveDoor.X + 1, y, "Back", "Passable", "F");
            string text = Strings.Get("year2.site.cove-flooded");
            Point at = Game1.player.TilePoint;
            if (at.X == CoveDoor.X && CoveMouthRows.Contains(at.Y) && !Game1.doesHUDMessageExist(text))
                Game1.addHUDMessage(new HUDMessage(text) { noIcon = true });
        }

        internal static int TaroGrowing()
            => Game1.getLocationFromName("IslandWest") is not { } farm ? 0
                : farm.terrainFeatures.Values.OfType<HoeDirt>().Concat(farm.objects.Values.OfType<StardewValley.Objects.IndoorPot>().Select(p => p.hoeDirt.Value))
                    .Count(d => d?.crop is { } crop && !crop.dead.Value && crop.indexOfHarvest.Value == Taro);

        /// <summary>The mermaid heard her song. The sea takes the cave, unless a walnut is still in it.</summary>
        internal static void HearSong()
        {
            if (!Open(Sites.Cove)) return;
            if (!CoveIsEmpty())
            {
                Game1.addHUDMessage(new HUDMessage(Strings.Get("year2.site.cove-not-empty")) { noIcon = true });
                return;
            }
            Run().MermaidFreedDay = Game1.Date.TotalDays;
            Stop(Sites.Cove);
        }

        private static bool CoveIsEmpty()
            => Game1.player.team.GetDroppedLimitedNutCount(DartsNut) >= DartsNuts && Game1.player.team.collectedNutTracker.Contains(CoveNut);

        internal static bool CoveFlooded => Active is { } run && Sites.CoveFlooded(run, Game1.Date.TotalDays, Game1.timeOfDay);

        internal static bool HoldsGem(Farmer who) => who?.ActiveObject?.QualifiedItemId == Gem;

        internal static void DropGem(Farmer who, string answer)
        {
            if (answer != "Yes" || !HoldsGem(who) || !Open(Sites.Volcano)) return;
            who.reduceActiveItemByOne();
            Game1.playSound("fireball");
            Stop(Sites.Volcano);
        }

        internal static bool IsDepositFloor(MineShaft shaft) => shaft.mineLevel == LastMineFloor + Sites.DepositFloor;

        /// <summary>What is left of the deposit, in one patch where the most of it fits.</summary>
        internal static void PlaceDeposit(MineShaft shaft)
        {
            RunState run = Run();
            var size = shaft.Map.Layers[0].LayerSize;
            List<Vector2> best = new();
            for (int x = 1; x < size.Width - 1; x++)
                for (int y = 1; y < size.Height - 1; y++)
                {
                    List<Vector2> free = Patch(x, y).Where(shaft.isTileClearForMineObjects).ToList();
                    if (free.Count > best.Count) best = free;
                }
            foreach (Vector2 tile in best.Take(run.DepositLeft))
            {
                var node = new SObject(IridiumNode, 1) { MinutesUntilReady = IridiumNodeHits };
                node.modData[NodeMark] = "1";
                shaft.objects[tile] = node;
            }
        }

        internal static void OpenHole(MineShaft shaft)
        {
            var size = shaft.Map.Layers[0].LayerSize;
            List<Vector2> free = (from x in Enumerable.Range(1, size.Width - 2) from y in Enumerable.Range(1, size.Height - 2) select new Vector2(x, y))
                .Where(shaft.isTileClearForMineObjects).ToList();
            if (free.Count == 0) return;
            Vector2 tile = free[Game1.random.Next(free.Count)];
            shaft.createLadderDown((int)tile.X, (int)tile.Y, forceShaft: true);
        }

        private static IEnumerable<Vector2> Patch(int x, int y)
            => from dx in Enumerable.Range(-1, 3) from dy in Enumerable.Range(-1, 3) select new Vector2(x + dx, y + dy);
    }

    // ReSharper disable InconsistentNaming - Harmony convention.
    // ReSharper disable UnusedMember.Local - discovered by the manual PatchClassProcessor scan.
    [HarmonyPatch(typeof(IslandSouthEast), nameof(IslandSouthEast.OnMermaidPuzzleSuccess))]
    internal static class MermaidSongPatch
    {
        [HarmonyPostfix]
        private static void AfterSong() => SiteGlue.HearSong();
    }

    [HarmonyPatch(typeof(IslandSouthEastCave), nameof(IslandSouthEastCave.isPirateNight))]
    internal static class FloodedPiratesPatch
    {
        [HarmonyPostfix]
        private static void AfterIsPirateNight(ref bool __result) => __result = __result && !SiteGlue.CoveFlooded;
    }

    /// <summary>A Prismatic Shard used on the lava at the top of the volcano goes in, once the player says so.</summary>
    [HarmonyPatch(typeof(Caldera))]
    internal static class VolcanoGemPatch
    {
        [HarmonyPrefix, HarmonyPatch(nameof(Caldera.checkAction))]
        private static bool BeforeAction(Caldera __instance, xTile.Dimensions.Location tileLocation, Farmer who, ref bool __result)
        {
            if (!SiteGlue.HoldsGem(who) || !SiteGlue.Open(Sites.Volcano) || !__instance.isWaterTile(tileLocation.X, tileLocation.Y)) return true;
            __instance.createQuestionDialogue(Strings.Get("year2.site.gem"), __instance.createYesNoResponses(), SiteGlue.DropGem);
            __result = true;
            return false;
        }

        [HarmonyPostfix, HarmonyPatch(nameof(Caldera.isActionableTile))]
        private static void AfterActionable(Caldera __instance, int xTile, int yTile, Farmer who, ref bool __result)
            => __result |= SiteGlue.HoldsGem(who) && SiteGlue.Open(Sites.Volcano) && __instance.isWaterTile(xTile, yTile);
    }

    /// <summary>What Year 2 adds to a floor of the Skull Cavern: Joja's deposit, and the holes the player bought.</summary>
    [HarmonyPatch(typeof(MineShaft), "populateLevel")]
    internal static class CavernFloorPatch
    {
        [HarmonyPostfix]
        private static void AfterPopulate(MineShaft __instance)
        {
            if (SiteGlue.IsDepositFloor(__instance) && SiteGlue.Open(Sites.Cavern)) SiteGlue.PlaceDeposit(__instance);
            if (SiteGlue.Active != null && SeasonGate.SkullFloor(__instance.mineLevel) > 0 && ParrotJobGlue.Meta().HasUpgrade(YearTwoPowers.Holes))
                SiteGlue.OpenHole(__instance);
        }
    }
}
