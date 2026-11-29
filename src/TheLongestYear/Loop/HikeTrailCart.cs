using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using TheLongestYear.Core;
using xTile;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// Random Cart Days with Ridgeside Village: makes the Traveling Cart stand on the Hike Trail on the
    /// days rolled for it and nowhere there otherwise. Ridgeside draws its cart with two map patches on
    /// its Hike Trail map, its open cart on Wednesdays until 20:00 and the same cart shut after. This lays
    /// those two patches, read from the player's own copy of the mod at run time, on a rolled day that is
    /// not Wednesday, and on a Wednesday that was not rolled it puts the corner back as the mod's own map
    /// has it, with no cart. It also clears the grass under the cart as Ridgeside does on its own cart
    /// mornings. Nothing of the mod is shipped here. When its files cannot be read, every Hike Trail day falls back to the Forest.
    /// Dormant without the mod, off a run, or with Random Cart Days off.
    /// </summary>
    internal sealed class HikeTrailCart
    {
        private const string MapAsset = "Maps/Custom_Ridgeside_RSVTheHike";
        private const string CartFile = "Assets/Maps/DynamicMaps/RSVTheHike_Cart.tmx";
        private const string ClosedFile = "Assets/Maps/DynamicMaps/RSVTheHike_Cart-Empty.tmx";
        private const string BaseFile = "Assets/Maps/OutdoorMaps/Custom_Ridgeside_RSVTheHike.tmx";
        internal const string LocationName = "Custom_Ridgeside_RSVTheHike";
        private const string DirectoryProperty = "DirectoryPath";

        /// <summary>The patches' source and target areas, as in Ridgeside's own two patches
        /// (Data/DynamicChanges/MapChanges.json, "RSV: Traveling Cart at Hike Trail").</summary>
        private static readonly Rectangle SourceArea = new(0, 0, 9, 5);
        private static readonly Rectangle TargetArea = new(48, 20, 9, 5);

        private static HikeTrailCart _instance;

        private readonly IModHelper _helper;
        private readonly IMonitor _monitor;
        private Map _cart, _closed, _bare;
        private bool _probed;
        private int _lastTime = -1;

        public HikeTrailCart(IModHelper helper, IMonitor monitor)
        {
            _helper = helper;
            _monitor = monitor;
            _instance = this;
            helper.Events.Content.AssetRequested += this.OnAssetRequested;
            // Read the maps once a save is in, on the main thread, so the cart-day check at night only looks them up.
            helper.Events.GameLoop.SaveLoaded += (_, _) => this.ProbeIfWanted();
            helper.Events.GameLoop.DayStarted += (_, _) => this.Refresh();
            helper.Events.GameLoop.TimeChanged += this.OnTimeChanged;
            helper.Events.GameLoop.ReturnedToTitle += (_, _) => _lastTime = -1;
        }

        /// <summary>True when Ridgeside's cart tiles were read, so a day can be the Hike Trail's.</summary>
        internal static bool TilesAvailable => _instance is { _probed: true, _cart: not null, _closed: not null, _bare: not null };

        private void ProbeIfWanted()
        {
            if (RunActivation.IsActive && CartDaysPatch.HikeTrail?.Invoke() == true) this.Probe();
        }

        private static bool On => Context.IsWorldReady && CartDaysPatch.PlacesOn(Game1.seasonIndex, Game1.dayOfMonth);

        /// <summary>Reads the two maps from the installed mod, once. False, with one log line, when the
        /// mod's folder or either file cannot be had.</summary>
        private bool Probe()
        {
            if (_probed) return _cart != null && _closed != null && _bare != null;
            _probed = true;
            try
            {
                IModInfo mod = _helper.ModRegistry.Get(RsvUnlocks.ModId);
                string folder = mod?.GetType().GetProperty(DirectoryProperty, BindingFlags.Public | BindingFlags.Instance)?.GetValue(mod) as string;
                if (string.IsNullOrEmpty(folder))
                    throw new InvalidOperationException("the mod's folder is not known");
                IContentPack pack = _helper.ContentPacks.CreateTemporary(folder, RsvUnlocks.ModId + ".TLY.CartTiles",
                    "Ridgeside cart tiles", "Read by The Longest Year", "The Longest Year", new SemanticVersion(1, 0, 0));
                _cart = pack.ModContent.Load<Map>(CartFile);
                _closed = pack.ModContent.Load<Map>(ClosedFile);
                _bare = pack.ModContent.Load<Map>(BaseFile);
                _monitor.Log("Hike Trail cart: read Ridgeside Village's cart maps.", LogLevel.Trace);
            }
            catch (Exception ex)
            {
                _cart = _closed = _bare = null;
                _monitor.Log($"Hike Trail cart: Ridgeside Village's cart maps could not be read ({ex.GetType().Name}: {ex.Message}); "
                    + "a cart day rolled for the Hike Trail is spent in the Forest.", LogLevel.Warn);
            }
            return _cart != null && _closed != null && _bare != null;
        }

        private void OnAssetRequested(object sender, AssetRequestedEventArgs e)
        {
            if (!e.NameWithoutLocale.IsEquivalentTo(MapAsset) || !On) return;
            CartSchedule.HikeTrailTiles tiles = CartSchedule.HikeTrailTilesFor(
                CartDaysPatch.AtHikeTrail(Game1.seasonIndex, Game1.dayOfMonth), Game1.dayOfMonth, Game1.timeOfDay);
            if (tiles == CartSchedule.HikeTrailTiles.Leave || !this.Probe()) return;
            // The cart maps are the corner alone; the bare corner is cut from the mod's whole map.
            Map source = tiles == CartSchedule.HikeTrailTiles.Cart ? _cart : tiles == CartSchedule.HikeTrailTiles.Closed ? _closed : _bare;
            Rectangle from = tiles == CartSchedule.HikeTrailTiles.Bare ? TargetArea : SourceArea;
            // The cart is laid as Ridgeside lays it, layer by layer. The bare corner replaces every layer:
            // the cart's pig, harness and shadow sit on layers the corner's own tiles do not use.
            PatchMapMode mode = tiles == CartSchedule.HikeTrailTiles.Bare ? PatchMapMode.Replace : PatchMapMode.ReplaceByLayer;
            // After Content Patcher's own patches of this map.
            e.Edit(asset => asset.AsMap().PatchMap(source, from, TargetArea, mode), AssetEditPriority.Late);
            _monitor.Log($"Hike Trail cart: day {Game1.dayOfMonth}, {Game1.timeOfDay}: {tiles} tiles laid.", LogLevel.Trace);
        }

        /// <summary>At 20:00 the cart leaves, as Ridgeside's does.</summary>
        private void OnTimeChanged(object sender, TimeChangedEventArgs e)
        {
            bool crossed = _lastTime >= 0 && _lastTime < CartSchedule.HikeTrailClosingTime && e.NewTime >= CartSchedule.HikeTrailClosingTime;
            _lastTime = e.NewTime;
            if (crossed) this.Refresh();
        }

        private void Refresh()
        {
            if (Context.IsWorldReady) _lastTime = Game1.timeOfDay;
            if (!RunActivation.IsActive || CartDaysPatch.HikeTrail?.Invoke() != true) return;
            this.Probe();
            _helper.GameContent.InvalidateCache(MapAsset);
            this.ClearGrassUnderCart();
        }

        /// <summary>On a morning the cart stands here, the grass on its two front rows goes, as Ridgeside
        /// clears it on its own cart mornings; without that it grows through the cart.</summary>
        private void ClearGrassUnderCart()
        {
            if (!On || Game1.timeOfDay >= CartSchedule.HikeTrailClosingTime || !CartDaysPatch.AtHikeTrail(Game1.seasonIndex, Game1.dayOfMonth)) return;
            GameLocation trail = Game1.getLocationFromName(LocationName);
            if (trail == null) return;
            foreach (Vector2 tile in new System.Collections.Generic.List<Vector2>(trail.terrainFeatures.Keys))
                if (trail.terrainFeatures[tile] is StardewValley.TerrainFeatures.Grass && CartSchedule.IsUnderHikeTrailCart((int)tile.X, (int)tile.Y))
                    trail.terrainFeatures.Remove(tile);
        }
    }
}
