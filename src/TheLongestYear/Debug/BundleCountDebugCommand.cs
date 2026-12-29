using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Locations;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Loop;

namespace TheLongestYear.DebugCommands
{
    /// <summary>tly_bundlecount: headless checks for the bundle-count dial (spec
    /// 2026-10-09-bundle-count-dial).
    ///   (no args)        live bundles per room, and whether the CC's room lookup knows every bundle
    ///   set &lt;step&gt;       sets the dial in memory only (config.json is not written); next new board
    ///   open &lt;area 0-5&gt;  opens that room's page, logs the bags on it
    ///   page &lt;bundle&gt; [ingredient]  opens one bundle's page through the room page's own click, and
    ///                    logs the hover text of that ingredient (the lowered-ask line)
    ///   missed           runs the CC's checkForMissedRewards (threw KeyNotFound on a stale lookup)
    ///   pictures         the picture every bundle page draws, and whether it is on its sheet
    ///   close            closes the open menu without its exit action (no restore cutscene)
    ///   buy &lt;index|cheapest&gt;  pays a Vault bundle through the page's own purchase button</summary>
    internal static class BundleCountDebugCommand
    {
        public const string Usage =
            "Debug: bundle-count dial. Usage: tly_bundlecount [set <easy|normal|hard|extreme> | open <area 0-5> | page <bundle index> [ingredient] | close | exit | missed | pictures | buy <vault index|cheapest> | bus | value <bundle name>]. No args lists bundles per room.";

        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

        /// <summary>CommunityCenter.getAreaNumberFromName("Vault").</summary>
        private const int VaultArea = 4;

        public static void Run(IMonitor monitor, GameplayConfig config, string[] args)
        {
            string sub = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            if (sub == "set")
            {
                DifficultyStep step = DifficultySteps.Parse(args.Length > 1 ? args[1] : null);
                config.Difficulty.BundleCount = step;
                monitor.Log($"tly_bundlecount: dial set to {step} in memory (config.json not written); the next new board uses it.", LogLevel.Info);
                return;
            }
            if (!Context.IsWorldReady) { monitor.Log("Load a save first.", LogLevel.Warn); return; }
            var cc = Game1.getLocationFromName("CommunityCenter") as CommunityCenter;
            if (cc == null) { monitor.Log("tly_bundlecount: no CommunityCenter.", LogLevel.Warn); return; }

            switch (sub)
            {
                case "open":
                    Open(monitor, cc, args.Length > 1 && int.TryParse(args[1], out int area) ? area : 0);
                    return;
                case "page":
                    Page(monitor, cc, args.Length > 1 && int.TryParse(args[1], out int bundle) ? bundle : 0,
                        args.Length > 2 && int.TryParse(args[2], out int ingredient) ? ingredient : -1);
                    return;
                case "missed":
                    Missed(monitor, cc);
                    return;
                case "pictures":
                    Pictures(monitor, cc);
                    return;
                case "buy":
                    Buy(monitor, cc, args.Length > 1 ? args[1] : "cheapest");
                    return;
                case "close":
                    Close(monitor);
                    return;
                case "exit":
                    Exit(monitor);
                    return;
                case "value":
                    Value(monitor, string.Join(" ", args.Skip(1)));
                    return;
                case "bus":
                    Bus(monitor, cc);
                    return;
                default:
                    List(monitor, cc);
                    return;
            }
        }

        private static void List(IMonitor monitor, CommunityCenter cc)
        {
            Dictionary<string, string> data = Game1.netWorldState.Value.BundleData;
            foreach (IGrouping<string, string> room in data.Keys.GroupBy(k => k.Split('/')[0]).OrderBy(g => CommunityCenter.getAreaNumberFromName(g.Key)))
            {
                var parts = room.OrderBy(k => int.TryParse(k.Split('/')[1], out int i) ? i : -1)
                    .Select(k => $"{k.Split('/')[1]}:{data[k].Split('/')[0]}");
                monitor.Log($"tly_bundlecount: {room.Key} = {room.Count()} [{string.Join(", ", parts)}]", LogLevel.Info);
            }

            var bundleToArea = typeof(CommunityCenter).GetField("bundleToAreaDictionary", Instance)?.GetValue(cc) as Dictionary<int, int>;
            var missing = Game1.netWorldState.Value.BundleRewards.Keys.Where(k => bundleToArea == null || !bundleToArea.ContainsKey(k)).ToList();
            int completionEntries = Game1.netWorldState.Value.Bundles.Keys.Count();
            monitor.Log(
                $"tly_bundlecount: {data.Count} bundles, {completionEntries} completion entries, CC lookup {(missing.Count == 0 ? "knows every bundle" : "MISSING " + string.Join(",", missing))}.",
                missing.Count == 0 ? LogLevel.Info : LogLevel.Error);
        }

        /// <summary>Logs the live BundleData entry of every bundle named <paramref name="name"/> (the text
        /// before the entry's first '/'), as the Community Center reads it right now.</summary>
        private static void Value(IMonitor monitor, string name)
        {
            var hits = Game1.netWorldState.Value.BundleData
                .Where(kv => string.Equals(kv.Value.Split('/')[0], name, System.StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (hits.Count == 0) { monitor.Log($"tly_bundlecount value: no live bundle named '{name}'.", LogLevel.Warn); return; }
            foreach (var kv in hits)
                monitor.Log($"tly_bundlecount value: {kv.Key} = {kv.Value}", LogLevel.Info);
        }

        /// <summary>Every bundle's picture as its page draws it (JunimoNoteMenu.draw), read off the
        /// page's own Bundle objects, with an ERROR for one that falls outside its sheet or is empty there.</summary>
        private static void Pictures(IMonitor monitor, CommunityCenter cc)
        {
            const int Size = 32, NoteTop = 180;
            int bad = 0, total = 0;
            for (int area = 0; area <= VaultArea + 1; area++)
            {
                var note = new JunimoNoteMenu(area, cc.bundlesDict());
                foreach (Bundle b in note.bundles)
                {
                    total++;
                    var sheet = b.bundleTextureOverride ?? note.noteTexture;
                    int index = b.bundleTextureIndexOverride >= 0 ? b.bundleTextureIndexOverride : b.bundleIndex;
                    var source = new Microsoft.Xna.Framework.Rectangle(index * Size % sheet.Width,
                        (b.bundleTextureOverride == null ? NoteTop : 0) + Size * (index * Size / sheet.Width), Size, Size);
                    bool drawn = sheet.Bounds.Contains(source);
                    if (drawn)
                    {
                        var pixels = new Microsoft.Xna.Framework.Color[Size * Size];
                        sheet.GetData(0, source, pixels, 0, pixels.Length);
                        drawn = pixels.Any(p => p.A > 0);
                    }
                    if (!drawn) bad++;
                    monitor.Log($"tly_bundlecount pictures: {b.bundleIndex}:{b.name} -> {sheet.Name}:{index} {(drawn ? "ok" : "NOTHING THERE")}",
                        drawn ? LogLevel.Info : LogLevel.Error);
                }
            }
            monitor.Log($"tly_bundlecount pictures: {total} bundle(s), {bad} with nothing to draw.", bad == 0 ? LogLevel.Info : LogLevel.Error);
        }

        private static void Open(IMonitor monitor, CommunityCenter cc, int area)
        {
            // The page shows "???" for every name until the player can read Junimo text.
            Game1.player.mailReceived.Add("canReadJunimoText");
            var note = new JunimoNoteMenu(area, cc.bundlesDict());
            Game1.activeClickableMenu = note;
            monitor.Log(
                $"tly_bundlecount: opened area {area} ({CommunityCenter.getAreaNameFromNumber(area)}) with {note.bundles.Count} bag(s): " +
                string.Join(", ", note.bundles.Select(b => $"{b.bundleIndex}:{b.name}@{b.bounds.X},{b.bounds.Y}")),
                LogLevel.Info);
        }

        /// <summary>Opens bundle <paramref name="bundleIndex"/>'s page the way a click on its bag does,
        /// then runs the page's hover on <paramref name="ingredient"/> (when given) and logs the text.</summary>
        private static void Page(IMonitor monitor, CommunityCenter cc, int bundleIndex, int ingredient)
        {
            string key = Game1.netWorldState.Value.BundleData.Keys
                .FirstOrDefault(k => int.TryParse(k.Split('/')[1], out int i) && i == bundleIndex);
            if (key == null) { monitor.Log($"tly_bundlecount page: no bundle {bundleIndex}.", LogLevel.Warn); return; }
            Open(monitor, cc, CommunityCenter.getAreaNumberFromName(key.Split('/')[0]));
            if (Game1.activeClickableMenu is not JunimoNoteMenu note) return;
            Bundle bag = note.bundles.FirstOrDefault(b => b.bundleIndex == bundleIndex);
            if (bag == null) { monitor.Log($"tly_bundlecount page: bundle {bundleIndex} is not on its room page.", LogLevel.Warn); return; }
            note.receiveLeftClick(bag.bounds.Center.X, bag.bounds.Center.Y, playSound: false);
            if (ingredient < 0 || ingredient >= note.ingredientList.Count)
            {
                monitor.Log($"tly_bundlecount page: opened bundle {bundleIndex} ({bag.name}).", LogLevel.Info);
                return;
            }
            Microsoft.Xna.Framework.Point at = note.ingredientList[ingredient].bounds.Center;
            note.performHoverAction(at.X, at.Y);
            monitor.Log($"tly_bundlecount page: bundle {bundleIndex} ({bag.name}) ingredient {ingredient} hover = " +
                        JunimoNoteMenu.hoverText.Replace("\n", " | "), LogLevel.Info);
        }

        /// <summary>Buys one Vault bundle through the Vault page's own purchase button (the vanilla
        /// money path: gold taken, bundle and reward flagged, room completion checked). Gives the
        /// farmer the shortfall first. Leaves the page open (close it with "close" in a later batch).</summary>
        private static void Buy(IMonitor monitor, CommunityCenter cc, string which)
        {
            // TLY's donation observer only pays a bag it saw incomplete on an earlier tick, so the
            // page must already be open: open it first, then buy in the next batch.
            if (Game1.activeClickableMenu is not JunimoNoteMenu note || note.whichArea != VaultArea)
            {
                Open(monitor, cc, VaultArea);
                monitor.Log("tly_bundlecount buy: opened the Vault page; send buy again in the next batch.", LogLevel.Info);
                return;
            }
            Bundle bundle = which == "cheapest"
                ? note.bundles.Where(b => !b.complete).OrderBy(b => b.ingredients.Last().stack).FirstOrDefault()
                : note.bundles.FirstOrDefault(b => int.TryParse(which, out int index) && b.bundleIndex == index);
            if (bundle == null)
            {
                monitor.Log($"tly_bundlecount buy: no open Vault bundle '{which}'.", LogLevel.Warn);
                return;
            }
            int price = bundle.ingredients.Last().stack;
            if (Game1.player.Money < price)
                Game1.player.Money = price;
            int before = Game1.player.Money;
            typeof(JunimoNoteMenu).GetMethod("setUpBundleSpecificPage", Instance)?.Invoke(note, new object[] { bundle });
            if (note.purchaseButton == null)
            {
                monitor.Log("tly_bundlecount buy: the Vault page has no purchase button.", LogLevel.Error);
                return;
            }
            var exitBefore = note.exitFunction;
            note.receiveLeftClick(note.purchaseButton.bounds.Center.X, note.purchaseButton.bounds.Center.Y);
            // The page stays open so TLY's donation observer sees the bag complete on its next tick,
            // as it would for a player; send "close" (no restore cutscene) or "exit" (vanilla's exit,
            // which runs the restore cutscene when this purchase finished the room) in a later batch.
            bool roomDone = note.exitFunction != exitBefore;
            if (!roomDone) note.exitFunction = null;
            monitor.Log(
                $"tly_bundlecount buy: {bundle.bundleIndex}:{bundle.name} price {price:N0}g, gold {before:N0} -> {Game1.player.Money:N0}, " +
                $"paid {cc.bundles[bundle.bundleIndex][0]}, reward flag {cc.bundleRewards[bundle.bundleIndex]}, " +
                $"ccVault queued {Game1.player.mailForTomorrow.Any(m => m.StartsWith("ccVault"))}" +
                (roomDone ? "; the room is complete, \"exit\" runs vanilla's restore cutscene." : "."),
                LogLevel.Info);
        }

        /// <summary>Closes whatever menu is open (a page left open by <c>open</c>) without its exit
        /// action, so no restore cutscene runs.</summary>
        private static void Close(IMonitor monitor)
        {
            if (Game1.activeClickableMenu is IClickableMenu menu)
            {
                menu.exitFunction = null;
                menu.exitThisMenu(playSound: false);
            }
            monitor.Log("tly_bundlecount: menu closed.", LogLevel.Info);
        }

        /// <summary>Closes the open page WITH its exit action, as the player closing it does: after the
        /// last bundle of a room that is vanilla's restore cutscene (JunimoNoteMenu.restoreAreaOnExit).</summary>
        private static void Exit(IMonitor monitor)
        {
            if (Game1.activeClickableMenu is not IClickableMenu menu) { monitor.Log("tly_bundlecount exit: no menu open.", LogLevel.Info); return; }
            bool hasExit = menu.exitFunction != null;
            menu.exitThisMenu(playSound: false);
            monitor.Log($"tly_bundlecount exit: {menu.GetType().Name} closed with its exit action ({(hasExit ? "restore cutscene queued" : "none")}).", LogLevel.Info);
        }

        /// <summary>Keep Bus Unlocked's reach, each path on its own: every Vault bundle on this board paid
        /// this run, and the Vault room repaired (area complete or the ccVault mail), then the live check.</summary>
        private static void Bus(IMonitor monitor, CommunityCenter cc)
        {
            var paid = Integration.RunReachEvaluator.PaidThisRun();
            int[] board = Integration.VaultBundleMap.Indices().ToArray();
            bool roomRepaired = Integration.RunReachEvaluator.VaultRoomRepaired();
            bool paidPath = VaultRules.IsBusRepaired(paid, board, vaultRoomComplete: false);
            bool roomPath = VaultRules.IsBusRepaired(System.Array.Empty<int>(), board, roomRepaired);
            bool areaFlag = cc.areasComplete.Count > CommunityCenter.AREA_Vault && cc.areasComplete[CommunityCenter.AREA_Vault];
            monitor.Log(
                $"tly_bundlecount bus: board Vault [{string.Join(", ", board)}], paid this run [{string.Join(", ", paid)}]; " +
                $"every-bundle-paid path {paidPath}; room-repaired path {roomPath} (areasComplete[Vault] {areaFlag}, " +
                $"ccVault received {Game1.MasterPlayer.mailReceived.Contains("ccVault")}, ccVault tomorrow {Game1.player.mailForTomorrow.Any(m => m.StartsWith("ccVault"))}); " +
                $"Keep Bus Unlocked reach met {Integration.RunReachEvaluator.Meets(VaultRules.BusReachMetric)}, owned {UpgradeChecker.HasUpgrade?.Invoke(VaultRules.KeepBusUnlockedId) == true}.",
                LogLevel.Info);
        }

        private static void Missed(IMonitor monitor, CommunityCenter cc)
        {
            MethodInfo method = typeof(CommunityCenter).GetMethod("checkForMissedRewards", Instance);
            try
            {
                method?.Invoke(cc, null);
                monitor.Log("tly_bundlecount: checkForMissedRewards ran clean.", LogLevel.Info);
            }
            catch (TargetInvocationException ex)
            {
                monitor.Log($"tly_bundlecount: checkForMissedRewards threw {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}", LogLevel.Error);
            }
        }
    }
}
