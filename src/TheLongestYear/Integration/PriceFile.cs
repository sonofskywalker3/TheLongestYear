using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using TheLongestYear.Core;

namespace TheLongestYear.Integration
{
    /// <summary>The player's price file (Jeff, 2026-10-26 and 2026-12-21). <c>prices.json</c> sits next to
    /// <c>config.json</c> and holds only the prices the player changed, as <c>"id": price</c> lines. It is
    /// read once when the game starts; a change needs a restart. Beside it the mod writes
    /// <c>prices-reference.txt</c>, every id with its Normal price, to copy lines from. The reference is
    /// written again when a save loads, because rows for other mods' skills and books exist only then.
    /// All the pricing itself is in <see cref="PriceTable"/> and the Core pricing classes.</summary>
    internal sealed class PriceFile
    {
        public const string FileName = "prices.json";
        public const string ReferenceFileName = "prices-reference.txt";
        private const int KeyColumnWidth = 44;
        private const int PriceColumnWidth = 9;

        private readonly IModHelper _helper;
        private readonly IMonitor _monitor;

        private PriceFile(IModHelper helper, IMonitor monitor)
        {
            _helper = helper;
            _monitor = monitor;
        }

        /// <summary>Call once from Entry, after the mod's own SaveLoaded handlers are registered, so the
        /// reference is written once the save's extra rows are in the catalog.</summary>
        public static void Hook(IModHelper helper, IMonitor monitor)
        {
            var file = new PriceFile(helper, monitor);
            helper.Events.GameLoop.GameLaunched += (_, _) => file.Load();
            helper.Events.GameLoop.SaveLoaded += file.OnSaveLoaded;
        }

        private string PathOf(string name) => Path.Combine(_helper.DirectoryPath, name);

        private void Load()
        {
            string path = PathOf(FileName);
            PriceTable table = PriceTable.Empty;
            if (File.Exists(path))
            {
                string text;
                try
                {
                    text = File.ReadAllText(path);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    _monitor.Log($"{FileName} could not be opened ({ex.Message}). Every price is the normal one.", LogLevel.Warn);
                    text = null;
                }
                if (text != null)
                {
                    table = PriceTable.Parse(text, out IReadOnlyList<string> refused, out string error);
                    if (error != null)
                        _monitor.Log($"{FileName} could not be read: {error}. Every price is the normal one.", LogLevel.Warn);
                    else if (refused.Count > 0)
                        _monitor.Log(
                            $"{FileName}: ignored {string.Join(", ", refused)}. A price is a whole number from 0 to {PriceTable.MaxPrice}.",
                            LogLevel.Warn);
                    if (table.Count > 0)
                        _monitor.Log($"{FileName}: {table.Count} price(s) set by the player are in use.", LogLevel.Info);
                }
            }
            PriceOverrides.Use(table);
            this.WriteReference();
        }

        [EventPriority(EventPriority.Low)]
        private void OnSaveLoaded(object sender, SaveLoadedEventArgs e)
        {
            this.WriteReference();
            IReadOnlyList<string> unknown = PriceOverrides.Current.UnknownKeys(PriceKeys.Reference().Select(r => r.Key));
            if (unknown.Count > 0)
                _monitor.Log(
                    $"{FileName}: nothing on sale is called {string.Join(", ", unknown)}, so those lines do nothing. " +
                    $"{ReferenceFileName} lists every id.",
                    LogLevel.Warn);
        }

        private void WriteReference()
        {
            var text = new StringBuilder();
            text.AppendLine("The Longest Year: every price you can change, with its normal price in Junimo Points.");
            text.AppendLine("The mod rewrites this file every time the game starts and a save loads. Do not edit it.");
            text.AppendLine();
            text.AppendLine($"To change a price, make a file called {FileName} in this folder with only the lines you want, like this:");
            text.AppendLine();
            text.AppendLine("{");
            text.AppendLine("    \"keep_coop\": 300,");
            text.AppendLine("    \"reroll\": 25");
            text.AppendLine("}");
            text.AppendLine();
            text.AppendLine("Then restart the game. An upgrade price you set is its Normal price: the Upgrade prices setting still");
            text.AppendLine("raises or lowers it. 0 makes a row free. A ring power still costs more with each one you buy in a loop,");
            text.AppendLine("and each re-roll in a week still costs double the last. A Gift of the Junimos still costs that much");
            text.AppendLine("again for every Gift you own. Crash Course and Elevator Pass follow the normal price of the keep");
            text.AppendLine("they stand in for and cannot be set. The cost of keeping your board is in config.json (BundleHoldCosts).");
            text.AppendLine();
            foreach (PriceReferenceRow row in PriceKeys.Reference())
                text.AppendLine($"{row.Key.PadRight(KeyColumnWidth)} {row.NormalPrice.ToString().PadLeft(PriceColumnWidth)}   {row.Name}");
            try
            {
                File.WriteAllText(PathOf(ReferenceFileName), text.ToString());
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                _monitor.Log($"{ReferenceFileName} could not be written ({ex.Message}).", LogLevel.Trace);
            }
        }
    }
}
