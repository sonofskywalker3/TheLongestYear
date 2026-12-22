using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// The Year 2 farm on disk. Load Game lists each clear save as a farm of its own marked Year 2; loading
    /// it makes a second save from the copy, with its own id, and opens that. The clear save is only read,
    /// so the same Year 2 can be begun again after the second farm is deleted.
    ///
    /// A small marker file in the save folder names the clear save the farm came from. It is what the load
    /// list reads, since the farm's own data is only readable once it is loaded.
    /// </summary>
    internal static class YearTwoSave
    {
        private const string MarkerFile = "TheLongestYear.year2";
        private const string InfoFile = "SaveGameInfo";
        /// <summary>Stands in for a folder name until the farm is made. ':' cannot be in a real one.</summary>
        private const string SlotPrefix = "tly-year2:";
        private const string PartialSuffix = ".tly-partial";

        private static IMonitor _monitor;
        internal static void Init(IMonitor monitor) => _monitor = monitor;

        private static string SavesPath => Constants.SavesPath;

        internal static bool IsUnbegun(string slotName) => slotName?.StartsWith(SlotPrefix, StringComparison.Ordinal) == true;

        internal static bool IsYearTwo(string slotName)
            => IsUnbegun(slotName) || (!string.IsNullOrEmpty(slotName) && File.Exists(Path.Combine(SavesPath, slotName, MarkerFile)));

        /// <summary>The clear save the loaded farm was made from, or null on any other farm.</summary>
        internal static string OriginOfLoadedFarm()
        {
            string folder = Constants.CurrentSavePath;
            string marker = string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, MarkerFile);
            return marker != null && File.Exists(marker) ? File.ReadAllText(marker).Trim() : null;
        }

        /// <summary>A rewind moves the farm to a new folder, so the marker is written again after a save.</summary>
        internal static void OnSaved(MetaState meta)
        {
            string folder = Constants.CurrentSavePath;
            if (string.IsNullOrEmpty(meta?.YearTwoOrigin) || string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            string marker = Path.Combine(folder, MarkerFile);
            try
            {
                if (!File.Exists(marker)) File.WriteAllText(marker, meta.YearTwoOrigin);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _monitor?.Log($"Year 2: could not mark this save ({ex.Message}). Load Game will not show it as Year 2 until the next save.", LogLevel.Warn);
            }
        }

        /// <summary>The clear saves no farm in the Saves folder was begun from.</summary>
        private static IEnumerable<string> UnbegunClearSaves()
        {
            if (!Directory.Exists(ClearSave.Root)) return Array.Empty<string>();
            var begun = new HashSet<string>(StringComparer.Ordinal);
            if (Directory.Exists(SavesPath))
                foreach (string dir in Directory.GetDirectories(SavesPath))
                {
                    string marker = Path.Combine(dir, MarkerFile);
                    if (File.Exists(marker)) begun.Add(File.ReadAllText(marker).Trim());
                }
            return Directory.GetDirectories(ClearSave.Root)
                .Select(Path.GetFileName)
                .Where(name => !begun.Contains(name) && File.Exists(Path.Combine(ClearSave.Root, name, name)))
                .ToList();
        }

        internal static IEnumerable<Farmer> UnbegunFarmers()
        {
            foreach (string name in UnbegunClearSaves())
            {
                Farmer farmer = null;
                try
                {
                    using FileStream stream = File.OpenRead(Path.Combine(ClearSave.Root, name, InfoFile));
                    farmer = (Farmer)SaveGame.farmerSerializer.Deserialize(stream);
                    SaveGame.loadDataToFarmer(farmer);
                    farmer.slotName = SlotPrefix + name;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
                {
                    _monitor?.Log($"Year 2: the clear save {name} could not be read ({ex.Message}), so it is not listed.", LogLevel.Warn);
                    farmer = null;
                }
                if (farmer != null) yield return farmer;
            }
        }

        /// <summary>Make the second farm. Returns its folder name, or null when it could not be made.</summary>
        internal static string Begin(string slotName)
        {
            string clearSave = slotName[SlotPrefix.Length..];
            string source = Path.Combine(ClearSave.Root, clearSave);
            string partial = null;
            try
            {
                ulong id = Utility.NewUniqueIdForThisGame();
                string name = YearTwoFarm.FolderName(clearSave, id);
                while (Directory.Exists(Path.Combine(SavesPath, name))) name = YearTwoFarm.FolderName(clearSave, ++id);

                string dest = Path.Combine(SavesPath, name);
                partial = dest + PartialSuffix;
                SaveBackup.CopyDirectory(source, partial);
                string xml = File.ReadAllText(Path.Combine(partial, clearSave));
                File.WriteAllText(Path.Combine(partial, name), YearTwoFarm.WithId(xml, id));
                // The game's own "_old" files belong to the first farm's name.
                File.Delete(Path.Combine(partial, clearSave));
                File.Delete(Path.Combine(partial, clearSave + "_old"));
                File.WriteAllText(Path.Combine(partial, MarkerFile), clearSave);
                Directory.Move(partial, dest);
                _monitor?.Log($"Year 2: began {name} from the clear save {clearSave}.", LogLevel.Info);
                return name;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
            {
                _monitor?.Log($"Year 2: could not begin from {clearSave} ({ex.Message}). Nothing was changed.", LogLevel.Error);
                RemovePartial(partial);
                return null;
            }
        }

        private static void RemovePartial(string partial)
        {
            try
            {
                if (partial != null && Directory.Exists(partial)) Directory.Delete(partial, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _monitor?.Log($"Year 2: a half-made copy is left at {partial} ({ex.Message}).", LogLevel.Warn);
            }
        }
    }
}
