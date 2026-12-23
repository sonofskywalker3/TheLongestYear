using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Patches;

namespace TheLongestYear.Integration
{
    /// <summary>
    /// Year 2's Solved Puzzles: the gem birds' shrine, the crystal cave and the banana shrine, once solved on
    /// this farm, pay their walnuts in later loops as soon as they are visited. The mermaid is left out, since
    /// her song is what stops a site. Keys are the game's own names for the walnuts.
    /// </summary>
    internal static class SolvedPuzzles
    {
        private const string Shrine = "IslandShrinePuzzle", Crystals = "IslandWestCavePuzzle", Banana = "BananaShrine", Walnut = "(O)73";
        private static readonly string[] Keys = { Shrine, Crystals, Banana };
        private static readonly int[] CrystalWalnutTiles = { 5, 6, 7 };

        /// <summary>Once a second: remember what was solved, and pay for the one the farmer stands in.</summary>
        internal static void Tick()
        {
            if (SiteGlue.Active == null) return;
            MetaState meta = ParrotJobGlue.Meta();
            ISet<string> found = Game1.player.team.collectedNutTracker;
            foreach (string key in Keys)
                if (found.Contains(key) && !meta.PuzzlesSolved.Contains(key)) meta.PuzzlesSolved.Add(key);
            if (!meta.HasUpgrade(YearTwoPowers.SolvedPuzzles) || Game1.currentLocation is not { } here) return;
            string due = here switch { IslandShrine => Shrine, IslandWestCave1 => Crystals, IslandEast => Banana, _ => null };
            if (due == null || !meta.PuzzlesSolved.Contains(due) || found.Contains(due)) return;
            ParrotJobGlue.Monitor.Log($"Year 2: {due} was solved in an earlier loop; it pays its walnuts.", StardewModdingAPI.LogLevel.Info);
            Solve(here, due);
        }

        private static void Solve(GameLocation here, string key)
        {
            switch (here)
            {
                case IslandShrine shrine when !shrine.puzzleFinished.Value:
                    Game1.player.team.MarkCollectedNut(key);
                    shrine.puzzleFinished.Value = true;
                    foreach (ItemPedestal pedestal in new[] { shrine.northPedestal, shrine.southPedestal, shrine.eastPedestal, shrine.westPedestal })
                        pedestal.locked.Value = true;
                    shrine.OnPuzzleFinish();
                    break;
                case IslandWestCave1 cave when !cave.completed.Value:
                    Game1.player.team.MarkCollectedNut(key);
                    cave.completed.Value = true;
                    foreach (int x in CrystalWalnutTiles) Game1.createObjectDebris(Walnut, x, 1, cave);
                    Game1.playSound("fireball");
                    cave.addCompletionTorches();
                    break;
                case IslandEast east when !east.bananaShrineComplete.Value:
                    east.bananaShrineComplete.Value = true;
                    east.SpawnBananaNutReward();
                    east.AddGorillaShrineTorches(0);
                    break;
            }
        }
    }
}
