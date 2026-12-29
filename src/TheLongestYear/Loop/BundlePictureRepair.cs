using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>Load-time fill for TLY Custom boards saved before 1.2.78, which hold no pictures
    /// (<see cref="BundlePictures"/>): the live board and the stored board of record both get them.
    /// Only the picture field changes. Host only.</summary>
    internal static class BundlePictureRepair
    {
        /// <summary>Returns the number of live bundles given a picture.</summary>
        public static int Run(IMonitor monitor, MetaState state)
        {
            if (!Context.IsMainPlayer || BundleSourceNames.IsVanilla(state?.BundleSource)) return 0;
            var worldState = Game1.netWorldState?.Value;
            if (worldState?.BundleData == null) return 0;

            IReadOnlyDictionary<string, string> pictures = VanillaBundlePool.PicturesByName();
            if (state?.WrittenBoard != null)
                foreach (string key in state.WrittenBoard.Keys.ToList())
                    if (BundlePictures.Fill(key, state.WrittenBoard[key], pictures) is string stored)
                        state.WrittenBoard[key] = stored;

            var updates = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> entry in worldState.BundleData)
                if (BundlePictures.Fill(entry.Key, entry.Value, pictures) is string filled)
                    updates[entry.Key] = filled;
            if (updates.Count == 0) return 0;
            worldState.SetBundleData(updates);
            monitor?.Log($"Board repair: {updates.Count} bundle(s) had no picture of their own; filled in.", LogLevel.Info);
            return updates.Count;
        }
    }
}
