using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Patches;

namespace TheLongestYear.Integration
{
    /// <summary>Reads the game's walnuts for <see cref="WalnutLog"/>, and on a loop's first morning puts the
    /// ones a kept parrot job took in the state the game leaves them in once found.</summary>
    internal static class WalnutsGone
    {
        private const string Walnut = "(O)73", BuriedPrefix = "Buried_", BushPrefix = "Bush_", BirdieReward = "gotBirdieReward", TigerSlimeMail = "tigerSlimeNut";
        private const int WalnutBush = 4, SkeletonPieces = 6, SnakePieces = 9, BatPiece = 9, FrogPiece = 10;

        internal static Dictionary<string, int> Now()
            => WalnutLog.Now(Game1.player.team.collectedNutTracker, Game1.player.team.limitedNutDrops.Pairs, Game1.netWorldState.Value.GoldenCoconutCracked);

        internal static void Apply(MetaState meta)
        {
            Dictionary<string, int> taken = WalnutLog.Taken(meta);
            if (taken.Count == 0) return;
            foreach ((string source, int count) in taken)
            {
                if (WalnutLog.Repeating.ContainsKey(source)) Game1.player.team.limitedNutDrops[source] = Game1.player.team.GetDroppedLimitedNutCount(source) + count;
                else if (source != WalnutLog.GoldenCoconut) Game1.player.team.MarkCollectedNut(source);
                Finish(source);
            }
            // Some of these places drop their walnut when they change.
            foreach (IslandLocation island in Game1.locations.OfType<IslandLocation>())
                island.debris.RemoveWhere(d => (d.item?.QualifiedItemId ?? d.itemId.Value) == Walnut);
            int all = taken.Values.Sum(), left = WalnutLog.LeftOver(meta);
            Game1.netWorldState.Value.GoldenWalnutsFound += all;
            Game1.netWorldState.Value.GoldenWalnuts += left;
            ParrotJobGlue.Monitor.Log($"Year 2: {all} walnut(s) went to kept parrot jobs, {left} left in hand: {string.Join(", ", taken.Select(t => $"{t.Key} {t.Value}"))}.", StardewModdingAPI.LogLevel.Info);
        }

        private static void Finish(string source)
        {
            if (source.StartsWith(BuriedPrefix, StringComparison.Ordinal)) Game1.netWorldState.Value.FoundBuriedNuts.Add(source[BuriedPrefix.Length..]);
            if (source.StartsWith(BushPrefix, StringComparison.Ordinal))
                foreach (GameLocation place in Game1.locations)
                    foreach (Bush bush in place.largeTerrainFeatures.OfType<Bush>())
                        if (bush.size.Value == WalnutBush && source == $"{BushPrefix}{place.Name}_{bush.Tile.X}_{bush.Tile.Y}")
                        {
                            bush.tileSheetOffset.Value = 0;
                            bush.setUpSourceRect();
                        }
            switch (source)
            {
                case WalnutLog.GoldenCoconut: Game1.netWorldState.Value.GoldenCoconutCracked = true; break;
                case "Birdie": Game1.player.mailReceived.Add(BirdieReward); break;
                case "TigerSlimeNut": Game1.player.mailReceived.Add(TigerSlimeMail); break;
                case "TreeNut": Island<IslandHut>().treeNutObtained.Value = true; break;
                case "TreeNutShot": Island<IslandNorth>().treeNutShot.Value = true; break;
                case "SandDuggy": Island<IslandWest>().sandDuggy.Value.whacked.Value = true; break;
                case "IslandWestCavePuzzle": Island<IslandWestCave1>().completed.Value = true; break;
                case "Mermaid": Island<IslandSouthEast>().mermaidPuzzleFinished.Value = true; break;   // her song can still be played
                case "StardropPool": Island<IslandSouthEast>().fishedWalnut.Value = true; break;
                case "BananaShrine":
                    Island<IslandEast>().bananaShrineComplete.Value = Island<IslandEast>().bananaShrineNutAwarded.Value = true;
                    break;
                case "IslandGourmand1" or "IslandGourmand2" or "IslandGourmand3":
                    IslandFarmCave cave = Island<IslandFarmCave>();
                    cave.gourmandRequestsFulfilled.Value = Math.Max(cave.gourmandRequestsFulfilled.Value, source[^1] - '0');
                    break;
                case "IslandShrinePuzzle":
                    IslandShrine shrine = Island<IslandShrine>();
                    shrine.puzzleFinished.Value = true;
                    foreach (ItemPedestal pedestal in new[] { shrine.northPedestal, shrine.southPedestal, shrine.eastPedestal, shrine.westPedestal })
                        pedestal.locked.Value = true;
                    break;
                case "IslandLeftPlantRestored": Island<IslandFieldOffice>().plantsRestoredLeft.Value = true; break;
                case "IslandRightPlantRestored": Island<IslandFieldOffice>().plantsRestoredRight.Value = true; break;
                case "IslandCenterSkeletonRestored": Donated(0, SkeletonPieces); Island<IslandFieldOffice>().centerSkeletonRestored.Value = true; break;
                case "IslandSnakeRestored": Donated(SkeletonPieces, SnakePieces); Island<IslandFieldOffice>().snakeRestored.Value = true; break;
                case "IslandBatRestored": Donated(BatPiece, BatPiece + 1); Island<IslandFieldOffice>().batRestored.Value = true; break;
                case "IslandFrogRestored": Donated(FrogPiece, FrogPiece + 1); Island<IslandFieldOffice>().frogRestored.Value = true; break;
            }
        }

        private static void Donated(int from, int to)
        {
            for (int piece = from; piece < to; piece++) Island<IslandFieldOffice>().piecesDonated[piece] = true;
        }

        private static T Island<T>() where T : IslandLocation => Game1.locations.OfType<T>().First();
    }
}
