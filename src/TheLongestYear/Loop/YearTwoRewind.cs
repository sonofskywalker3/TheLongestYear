using System;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;

namespace TheLongestYear.Loop
{
    /// <summary>
    /// A failed Year 2 goes back to the first morning of Year 2. No reset can rebuild a farm someone has
    /// lived in for a year, so it comes from a copy of the save (<see cref="YearTwoRewindFiles"/>). The game
    /// goes through the title screen, which is where every mod lets go of the old world, and loads the farm
    /// again as any load does. What the loops keep (MetaState) rides in the rewind file.
    /// </summary>
    internal static class YearTwoRewind
    {
        private const string ModFolder = "TheLongestYear";
        private const string FarmsFolder = "YearTwo";
        private const int FileVersion = 1;
        /// <summary>Ticks between the title screen appearing and the load, so every mod's own title
        /// cleanup has run.</summary>
        private const int TitleSettleTicks = 10;
        private const int MaxSaveAttempts = 3;

        /// <summary>The same settings SMAPI reads save data with: without Replace, a list that starts with
        /// entries would get the saved ones added to them.</summary>
        private static readonly JsonSerializerSettings Json = new() { ObjectCreationHandling = ObjectCreationHandling.Replace };
        private static readonly object FileLock = new();

        private sealed class Carried
        {
            public int Version { get; set; }
            public string Id { get; set; }
            public MetaState Meta { get; set; }
            public RunState Run { get; set; }
        }

        private static IMonitor _monitor;
        /// <summary>The farm to load once the title screen has settled.</summary>
        private static string _loadNext;
        private static int _titleTicks;
        /// <summary>The farm whose save folder now holds the first morning, until it is loaded.</summary>
        private static string _rebuilt;
        private static bool _written;
        private static int _saveAttempts;

        /// <summary>The rewound farm is loaded and not yet saved. Play waits for the save.</summary>
        internal static bool Arriving { get; private set; }

        /// <summary>From before the rebuilt farm loads until its morning starts, no scene may begin.</summary>
        internal static bool HoldsScenes => _rebuilt != null || Arriving;

        internal static void Init(IMonitor monitor) => _monitor = monitor;

        private static string Root => Path.Combine(Constants.DataPath, ModFolder, FarmsFolder);
        private static YearTwoRewindFiles FilesOf(string name) => new(Constants.SavesPath, Root, name);

        /// <summary>Set this morning's farm aside before Year 2 begins. False when it could not be: Year 2
        /// must not begin then, since no rewind could bring it back.</summary>
        internal static bool KeepStart()
        {
            try
            {
                lock (FileLock) FilesOf(Constants.SaveFolderName).KeepStart();
                _monitor.Log($"Year 2: the first morning of {Constants.SaveFolderName} is set aside.", LogLevel.Info);
                return true;
            }
            catch (Exception ex) when (IsFileProblem(ex))
            {
                _monitor.Log($"Year 2: the first morning could not be set aside, so Year 2 does not begin: {ex.Message}", LogLevel.Error);
                TellThenLeave(Strings.Get("year2.not-kept"));
                return false;
            }
        }

        /// <summary>The loop is over and its shop closed: write what is kept, then leave for the title.</summary>
        internal static void Start(MetaState meta, RunState nextRun)
        {
            string name = Constants.SaveFolderName;
            meta.YearTwoRewindId = Guid.NewGuid().ToString("N");
            try
            {
                string json = JsonConvert.SerializeObject(
                    new Carried { Version = FileVersion, Id = meta.YearTwoRewindId, Meta = meta, Run = nextRun }, Json);
                lock (FileLock) FilesOf(name).Commit(json);
            }
            catch (Exception ex) when (IsFileProblem(ex))
            {
                _monitor.Log($"Year 2 rewind: could not be written, nothing was changed: {ex.Message}", LogLevel.Error);
                TellThenLeave(Strings.Get("year2.rewind-failed"));
                return;
            }
            _monitor.Log($"Year 2 rewind {meta.YearTwoRewindId}: {name} goes back to its first morning.", LogLevel.Info);
            _loadNext = name;
            _titleTicks = 0;
            Game1.displayHUD = true;
            Game1.ExitToTitle();
        }

        /// <summary>Every tick, on a loaded farm or not: load the farm again once the title has settled.</summary>
        internal static void Tick()
        {
            if (_loadNext == null || Context.IsWorldReady || Game1.exitToTitle || Game1.activeClickableMenu is not TitleMenu) return;
            if (++_titleTicks < TitleSettleTicks) return;
            string name = _loadNext;
            _loadNext = null;
            // The load is refused here, not inside it: closing the title screen with nothing loading
            // behind it leaves a black window.
            if (!BeforeLoad(name))
            {
                ShowStuck();
                return;
            }
            SaveGame.Load(name);
            Game1.exitActiveMenu();
        }

        /// <summary>The title screen the game passes through is not the player's to see: black until the
        /// game's own loading screen takes over.</summary>
        internal static void DrawCover(SpriteBatch b)
        {
            if (_loadNext != null)
                b.Draw(Game1.staminaRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height), Color.Black);
        }

        internal static void ShowStuck()
            => TitleMenu.subMenu = new ConfirmationDialog(Strings.Get("year2.rewind-stuck"), CloseNote, CloseNote);

        private static void CloseNote(Farmer who) => TitleMenu.subMenu = null;

        internal static void OnReturnedToTitle()
        {
            Arriving = false;
            _written = false;
            _saveAttempts = 0;
            _rebuilt = null;
        }

        /// <summary>Before the game reads a save, whoever asked for it: a rewind that was cut short is
        /// finished first. False when it could not be: the farm must not be played then, because the next
        /// rebuild that works would throw those days away.</summary>
        internal static bool BeforeLoad(string name)
        {
            _rebuilt = null;
            if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name)) return true;
            lock (FileLock)
            {
                try
                {
                    YearTwoRewindFiles files = FilesOf(name);
                    if (!files.Pending) return true;
                    YearTwoRebuild did = files.Rebuild(Read(files).Id);
                    if (did == YearTwoRebuild.Rebuilt) _rebuilt = name;
                    _monitor.Log($"Year 2 rewind: {name}: {did}.", LogLevel.Info);
                    return true;
                }
                catch (Exception ex) when (IsFileProblem(ex))
                {
                    _monitor.Log($"Year 2 rewind: {name} could not be brought back, so it is not opened: {ex.Message}", LogLevel.Error);
                    return false;
                }
            }
        }

        /// <summary>Before Load Game reads the Saves folder: a rewind cut short can have left the farm out of
        /// it, or half saved, and Load Game lists neither.</summary>
        internal static void BeforeList()
        {
            if (!Directory.Exists(Root)) return;
            foreach (string name in Directory.GetDirectories(Root).Select(Path.GetFileName))
                BeforeLoad(name);
        }

        /// <summary>The player deleted the farm: what was kept for its rewinds goes with it.</summary>
        internal static void Forget(string name)
        {
            if (string.IsNullOrEmpty(name) || name != Path.GetFileName(name)) return;
            if (Directory.Exists(Path.Combine(Constants.SavesPath, name))) return;
            string kept = Path.Combine(Root, name);
            try
            {
                lock (FileLock)
                    if (Directory.Exists(kept)) Directory.Delete(kept, recursive: true);
            }
            catch (Exception ex) when (IsFileProblem(ex))
            {
                _monitor.Log($"Year 2: {kept} could not be removed ({ex.Message}).", LogLevel.Warn);
            }
        }

        /// <summary>On load, before anything reads the mod's data: a farm just brought back takes what the
        /// loops keep from the rewind file, not from the old copy.</summary>
        internal static bool TryAdopt(out MetaState meta, out RunState run)
        {
            meta = null;
            run = null;
            string name = _rebuilt;
            _rebuilt = null;
            if (name == null || name != Constants.SaveFolderName) return false;
            Carried carried;
            lock (FileLock) carried = Read(FilesOf(name));
            meta = carried.Meta;
            run = carried.Run;
            Arriving = true;
            return true;
        }

        /// <summary>Every tick while <see cref="Arriving"/>: put back what is kept, save the farm, then let
        /// the morning start.</summary>
        internal static void TickArrival(Action arrive, Action morning)
        {
            if (!Arriving || ResetSave.Pending || Game1.newDay || Game1.eventUp || Game1.farmEvent != null || Game1.activeClickableMenu != null) return;
            if (_written)
            {
                Arriving = false;
                _written = false;
                _saveAttempts = 0;
                morning();
                return;
            }
            if (_saveAttempts++ < MaxSaveAttempts)
            {
                // Before the save, or leaving the game on this first day would lose it.
                if (_saveAttempts == 1) arrive();
                ResetSave.Start(_monitor, onWritten: Arrived, after: () => { });
                return;
            }
            // The rewind file is still there, so the next load brings the farm back again.
            Arriving = false;
            TellThenLeave(Strings.Get("year2.rewind-failed"));
        }

        private static void Arrived()
        {
            _written = true;
            try
            {
                lock (FileLock) FilesOf(Constants.SaveFolderName).Finish();
                _monitor.Log("Year 2 rewind: done.", LogLevel.Info);
            }
            catch (Exception ex) when (IsFileProblem(ex))
            {
                // The save holds this rewind's id, so the next load knows it has arrived.
                _monitor.Log($"Year 2 rewind: done, but its files could not be cleared yet ({ex.Message}).", LogLevel.Warn);
            }
        }

        private static Carried Read(YearTwoRewindFiles files)
        {
            Carried carried = JsonConvert.DeserializeObject<Carried>(files.ReadRewind(), Json);
            if (carried?.Meta == null || carried.Run == null || string.IsNullOrEmpty(carried.Id))
                throw new InvalidDataException("the rewind file is not complete");
            if (carried.Version != FileVersion)
                throw new InvalidDataException($"the rewind file is version {carried.Version}; this version of the mod reads {FileVersion}");
            return carried;
        }

        private static void TellThenLeave(string text)
        {
            Game1.displayHUD = true;
            Game1.drawObjectDialogue(text);
            Game1.afterDialogues = () => Game1.ExitToTitle();
        }

        private static bool IsFileProblem(Exception ex) => ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;
    }
}
