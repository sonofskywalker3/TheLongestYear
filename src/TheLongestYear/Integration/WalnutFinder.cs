using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.TerrainFeatures;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Patches;

namespace TheLongestYear.Integration
{
    /// <summary>Year 2's Walnut Finder: a parrot calls when a walnut in a bush or in the ground is close, and a walnut hangs over the place.</summary>
    internal static class WalnutFinder
    {
        private const int Reach = 7, WalnutBush = 4, HoldsWalnut = 1;
        private const float MarkScale = 4f, BobHeight = 8f, BobPeriod = 250f, MarkSolidity = 0.8f;
        private const string Walnut = "(O)73";

        private static readonly List<Vector2> Near = new();
        private static string _where;

        /// <summary>Once a second: what is close now. The parrot calls once for each as the farmer comes near.</summary>
        internal static void Tick()
        {
            GameLocation here = Game1.currentLocation;
            List<Vector2> now = SiteGlue.Active != null && here is IslandLocation island && ParrotJobGlue.Meta().HasUpgrade(YearTwoPowers.WalnutFinder)
                ? Hidden(island).Where(t => Vector2.Distance(t, Game1.player.Tile) <= Reach).ToList() : new();
            if (_where == here?.NameOrUniqueName ? now.Except(Near).Any() : now.Count > 0) Game1.playSound("parrot_squawk");
            _where = here?.NameOrUniqueName;
            Near.Clear();
            Near.AddRange(now);
        }

        internal static void Draw(SpriteBatch b)
        {
            if (Near.Count == 0 || !Context.IsWorldReady || Game1.eventUp || Game1.currentLocation?.NameOrUniqueName != _where) return;
            float bob = BobHeight * (float)Math.Sin(Game1.currentGameTime.TotalGameTime.TotalMilliseconds / BobPeriod);
            var mark = ItemRegistry.GetDataOrErrorItem(Walnut);
            Rectangle source = mark.GetSourceRect();
            foreach (Vector2 tile in Near)
                b.Draw(mark.GetTexture(), Game1.GlobalToLocal(Game1.viewport, new Vector2(tile.X + 0.5f, tile.Y - 0.5f) * Game1.tileSize + new Vector2(0f, bob)),
                    source, Color.White * MarkSolidity, 0f, source.Size.ToVector2() / 2f, MarkScale, SpriteEffects.None, 1f);
        }

        internal static string Describe() => Near.Count == 0 ? "none near" : string.Join(" ", Near.Select(t => $"{t.X},{t.Y}"));

        private static IEnumerable<Vector2> Hidden(IslandLocation island)
            => island.buriedNutPoints.Where(p => !Game1.player.team.collectedNutTracker.Contains($"Buried_{island.Name}_{p.X}_{p.Y}")).Select(p => p.ToVector2())
                .Concat(island.largeTerrainFeatures.OfType<Bush>().Where(b => b.size.Value == WalnutBush && b.tileSheetOffset.Value == HoldsWalnut).Select(b => b.Tile));
    }
}
