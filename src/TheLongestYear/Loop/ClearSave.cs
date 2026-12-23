using System;
using System.IO;
using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// The clear save: a copy of the won run, taken before the player chooses to loop again or keep
    /// playing. Year 2 will start from it, so looping on after a win cannot carry extra upgrades or JP
    /// into Year 2. Made once per farm and never replaced (<see cref="MetaState.ClearSaveName"/>).
    ///
    /// It is the save the game wrote last night, with the win armed and the JP unspent. It sits in its
    /// own folder beside Saves: a rewind deletes the old save folder, and reinstalling the mod deletes
    /// anything kept in the mod's folder.
    /// </summary>
    internal static class ClearSave
    {
        private const string ModFolder = "TheLongestYear";
        private const string SavesFolder = "ClearSaves", YearTwoFolder = "ClearSavesYear2";
        private const string PartialSuffix = ".partial";
        /// <summary>Long enough to read once the load has faded in.</summary>
        private const float NoticeMilliseconds = 12000f;

        internal static string Root => Path.Combine(Constants.DataPath, ModFolder, SavesFolder);
        /// <summary>The won Year 2 farms, for Year 3. Apart from the others: those are what Load Game offers as Year 2.</summary>
        private static string YearTwoRoot => Path.Combine(Constants.DataPath, ModFolder, YearTwoFolder);

        /// <summary>Make the copy if this farm has none. Returns true only when it was made now.</summary>
        internal static bool Ensure(MetaState meta, IMonitor monitor, string when)
        {
            if (!string.IsNullOrEmpty(meta.ClearSaveName) || Copy(Root, monitor, when) is not { } name) return false;
            meta.ClearSaveName = name;
            return true;
        }

        /// <summary>The same for a won Year 2. The first win is kept, as in year 1.</summary>
        internal static void EnsureYearTwo(MetaState meta, IMonitor monitor)
        {
            if (string.IsNullOrEmpty(meta.YearTwoClearSaveName) && Copy(YearTwoRoot, monitor, "Year 2 win") is { } name) meta.YearTwoClearSaveName = name;
        }

        /// <returns>The copy's name, or null when it could not be made.</returns>
        private static string Copy(string root, IMonitor monitor, string when)
        {
            if (!Context.IsMainPlayer) return null;
            string source = Constants.CurrentSavePath;
            if (string.IsNullOrEmpty(source) || !Directory.Exists(source))
            {
                monitor.Log($"Clear save ({when}): no save folder found; it will be tried again.", LogLevel.Warn);
                return null;
            }

            string name = new DirectoryInfo(source).Name;
            string dest = Path.Combine(root, name);
            string partial = dest + PartialSuffix;
            try
            {
                // A finished copy under this name is of this same loop: made, then the game was quit
                // before the next save could remember it.
                if (!Directory.Exists(dest))
                {
                    Directory.CreateDirectory(root);
                    if (Directory.Exists(partial)) Directory.Delete(partial, recursive: true);
                    SaveBackup.CopyDirectory(source, partial);
                    Directory.Move(partial, dest);
                }
                monitor.Log($"Clear save ({when}): this year is set aside at {dest}", LogLevel.Info);
                return name;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                monitor.Log($"Clear save ({when}): could not copy the save ({ex.Message}). It will be tried again.", LogLevel.Error);
                return null;
            }
        }

        /// <summary>On load: a player who won before clear saves existed and kept playing has not looped
        /// since, so the farm as it stands is still their won run.</summary>
        internal static void EnsureForKeepPlaying(MetaState meta, IMonitor monitor)
        {
            if (meta.VictoryAcknowledged && Ensure(meta, monitor, "loaded after Keep playing"))
                Game1.addHUDMessage(new HUDMessage(Strings.Get("hud.clear-save"), HUDMessage.newQuest_type) { timeLeft = NoticeMilliseconds });
        }
    }
}
