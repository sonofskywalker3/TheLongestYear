using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using StardewValley.TerrainFeatures;
using TheLongestYear.Core;
using TheLongestYear.Loop;

namespace TheLongestYear
{
    public sealed partial class ModEntry
    {
        private const string AfterWinUsage = "afterwin state|probe|toggle <id>|forget (as a save that chose Keep playing before clear saves existed)";

        /// <summary>Debug: read the After the Win state, flip a switch, or run each power through the game's
        /// own code (a jar loaded, a crop harvested, a hit taken) and log what came of it.</summary>
        private void FixCheckAfterWin(string[] args)
        {
            string mode = args.Length > 1 ? args[1] : "state";
            MetaState meta = _meta.State;
            if (mode == "toggle" && args.Length > 2)
            {
                bool on = AfterWinPowers.Toggle(meta, args[2]);
                AfterWinLive.Changed?.Invoke(args[2]);
                this.Monitor.Log($"tly_fixcheck afterwin: {args[2]} is now {(on ? "on" : "off")}.", LogLevel.Info);
                return;
            }
            if (mode == "forget") { meta.ClearSaveName = ""; meta.VictoryAcknowledged = true; this.Monitor.Log("tly_fixcheck afterwin: the clear save record is dropped.", LogLevel.Info); return; }
            if (mode == "probe") { ProbeAfterWin(); return; }

            Farmer p = Game1.player;
            string powers = string.Join(", ", AfterWinPowers.Rows().Where(r => meta.HasUpgrade(r.Id))
                .Select(r => r.Id + (AfterWinPowers.IsOn(meta, r.Id) ? "" : " (off)")));
            this.Monitor.Log($"tly_fixcheck afterwin state: clear save '{meta.ClearSaveName}', for sale {meta.LoopedAfterWin}, owned [{powers}].", LogLevel.Info);
            this.Monitor.Log($"  gold {p.Money}, slots {p.MaxItems}, speed +{p.buffs.Speed}, luck {Game1.player.team.sharedDailyLuck.Value:0.00}, " +
                $"cooking {p.cookingRecipes.Count()}, crafting {p.craftingRecipes.Count()}, JP {meta.JunimoPoints}", LogLevel.Info);
            this.Monitor.Log("  hearts: " + string.Join(", ", p.friendshipData.Keys.Select(n => $"{n} {p.friendshipData[n].Points}")), LogLevel.Info);
            this.Monitor.Log("  bag: " + string.Join(", ", p.Items.Select((i, n) => i == null ? null : $"{n}:{i.QualifiedItemId} x{i.Stack}").Where(s => s != null)), LogLevel.Info);
        }

        /// <summary>Debug: the title screen's Load Game list, read and picked through the menu's own slots, so
        /// the Year 2 entries are seen and begun the way a click would.</summary>
        private void CmdLoadMenu(string command, string[] args)
        {
            if (Context.IsWorldReady || Game1.activeClickableMenu is not StardewValley.Menus.TitleMenu)
            {
                this.Monitor.Log("tly_loadmenu: only at the title screen.", LogLevel.Warn);
                return;
            }
            if (args.Length == 0)
            {
                StardewValley.Menus.TitleMenu.subMenu = new StardewValley.Menus.LoadGameMenu();
                this.Monitor.Log("tly_loadmenu: opened; give it a few seconds, then tly_loadmenu list.", LogLevel.Info);
                return;
            }
            if (StardewValley.Menus.TitleMenu.subMenu is not StardewValley.Menus.LoadGameMenu menu)
            {
                this.Monitor.Log("tly_loadmenu: the list is not open.", LogLevel.Warn);
                return;
            }
            var slots = menu.MenuSlots.OfType<StardewValley.Menus.LoadGameMenu.SaveFileSlot>().ToList();
            if (args[0] == "list")
            {
                for (int i = 0; i < slots.Count; i++)
                    this.Monitor.Log($"tly_loadmenu {i}: {slots[i].Farmer.Name} | {this.Helper.Reflection.GetMethod(slots[i], "slotSubName").Invoke<string>()} | {slots[i].Farmer.slotName}{(i < menu.deleteButtons.Count ? $" | delete button {menu.deleteButtons[i].visible}" : "")}", LogLevel.Info);
                this.Monitor.Log($"tly_loadmenu: {slots.Count} farm(s).", LogLevel.Info);
                return;
            }
            if (args[0] == "pick" && args.Length > 1 && int.TryParse(args[1], out int pick) && pick >= 0 && pick < slots.Count)
            {
                this.Monitor.Log($"tly_loadmenu: picking {pick}, {slots[pick].Farmer.slotName}.", LogLevel.Info);
                slots[pick].Activate();
                return;
            }
            this.Monitor.Log("Usage: tly_loadmenu | list | pick <n>", LogLevel.Warn);
        }

        private void CmdGate(string command, string[] args)
        {
            if (!Context.IsWorldReady || !RunActivation.IsActive || !_meta.State.Year2Started)
            { this.Monitor.Log("tly_gate: load a farm in Year 2 first.", LogLevel.Warn); return; }
            if (args.Length > 0 && args[0] == "stop" && !_meta.Run.StoppedSites.Contains(_meta.Run.Season))
                _meta.Run.StoppedSites.Add(_meta.Run.Season);
            this.Monitor.Log($"tly_gate: {Integration.YearTwoGate.Describe(Integration.YearTwoGate.Read(_meta.Run, _meta.State.EffectiveDifficulty(_config).Darkness))}, taro {Patches.SiteGlue.TaroGrowing()}, deposit {_meta.Run.DepositLeft}, cove flooded {Patches.SiteGlue.CoveFlooded}.", LogLevel.Info);
        }

        private void CmdSite(string command, string[] args)
        {
            if (!Context.IsWorldReady || !RunActivation.IsActive || !_meta.State.Year2Started || args.Length == 0)
            { this.Monitor.Log("tly_site: load a farm in Year 2 first, and say what to do.", LogLevel.Warn); return; }
            GameLocation here = Game1.currentLocation;
            switch (args[0])
            {
                case "season" when args.Length > 1 && Enum.TryParse(args[1], true, out Core.Season season):
                    _meta.Run.Season = season;
                    break;
                case "taro" when args.Length > 1 && int.TryParse(args[1], out int count):
                    GameLocation farm = Game1.getLocationFromName("IslandWest");
                    for (int y = 0; y < farm.Map.Layers[0].LayerHeight && count > 0; y++)
                        for (int x = 0; x < farm.Map.Layers[0].LayerWidth && count > 0; x++)
                        {
                            var tile = new Vector2(x, y);
                            if (farm.doesTileHaveProperty(x, y, "Diggable", "Back") == null || farm.terrainFeatures.ContainsKey(tile) || farm.objects.ContainsKey(tile)) continue;
                            var dirt = new StardewValley.TerrainFeatures.HoeDirt(1, farm);
                            farm.terrainFeatures[tile] = dirt;
                            if (dirt.plant("831", Game1.player, false)) count--;
                        }
                    break;
                case "nuts":
                    while (Game1.player.team.GetDroppedLimitedNutCount("Darts") < 3) Game1.player.team.limitedNutDrops["Darts"] = Game1.player.team.GetDroppedLimitedNutCount("Darts") + 1;
                    Game1.player.team.collectedNutTracker.Add("Buried_IslandSouthEastCave_36_26");
                    break;
                case "song" when here is StardewValley.Locations.IslandSouthEast beach:
                    here.GetWeather().IsRaining = true;
                    foreach (int pitch in new[] { 600, 1500, 1300, 900, 1100 }) beach.OnFlutePlayed(pitch);
                    break;
                case "use" when args.Length > 1 && Game1.player.Items.Take(12).ToList().FindIndex(i => i?.QualifiedItemId == args[1]) is >= 0 and int slot:
                    Game1.player.CurrentToolIndex = slot;
                    Vector2 faced = Game1.player.GetGrabTile();
                    if (!here.checkAction(new xTile.Dimensions.Location((int)faced.X, (int)faced.Y), Game1.viewport, Game1.player) && Game1.player.ActiveObject is { } held)
                        held.performUseAction(here);
                    break;
                case "bomb" when here.objects.Pairs.Where(p => p.Value.modData.ContainsKey("TheLongestYear/JojaDeposit")).Select(p => (Vector2?)p.Key).FirstOrDefault() is { } node:
                    here.explode(node + Vector2.One, 7, Game1.player);
                    break;
                case "volcano" when args.Length > 1:
                    Game1.warpFarmer("VolcanoDungeon" + args[1], 0, 1, flip: false);
                    break;
                case "recount":
                    int inHand = Game1.netWorldState.Value.GoldenWalnuts;
                    Game1.game1.RecountWalnuts();
                    this.Monitor.Log($"tly_site: walnuts in hand {inHand} -> {Game1.netWorldState.Value.GoldenWalnuts}, found {Game1.netWorldState.Value.GoldenWalnutsFound}.", LogLevel.Info);
                    break;
                case "win":
                    // Everything Winter's gate asks, held: the night itself is judged as usual.
                    const int allHearts = 2500, topSkill = 15000, deepFloor = 1000;
                    foreach (Core.VillagerInfo v in Integration.GrandpaShrineReadout.Town())
                    {
                        if (!Game1.player.friendshipData.ContainsKey(v.Name)) Game1.player.friendshipData.Add(v.Name, new Friendship());
                        Game1.player.friendshipData[v.Name].Points = allHearts;
                    }
                    for (int skill = 0; skill < 5; skill++) Game1.player.gainExperience(skill, topSkill);
                    for (Core.Season s = Core.Season.Spring; s <= Core.Season.Winter; s++)
                        if (!_meta.Run.StoppedSites.Contains(s)) _meta.Run.StoppedSites.Add(s);
                    if (args.Length < 2 || args[1] != "here")   // "here": this season's gate instead
                    {
                        Game1.season = StardewValley.Season.Winter;
                        Game1.dayOfMonth = 28;
                        _meta.Run.Season = Core.Season.Winter;
                        _meta.Run.DayOfMonth = 28;
                    }
                    _meta.Run.SkullFloor = deepFloor;
                    foreach (string name in new[] { "Emily", "Leah", "Linus", "Willy" }) Core.YearTwo.Team.Pick(_meta.Run, name);
                    break;
                case "puzzles":
                    foreach (string key in new[] { "IslandShrinePuzzle", "IslandWestCavePuzzle", "BananaShrine" }) Game1.player.team.MarkCollectedNut(key);
                    break;
                case "finder":
                    this.Monitor.Log($"tly_site: {Game1.netWorldState.Value.GoldenWalnutsFound} walnuts found, {here.debris.Count(d => d.item?.QualifiedItemId == "(O)73")} on the ground, near: {Integration.WalnutFinder.Describe()}; remembered [{string.Join(",", _meta.State.PuzzlesSolved)}]; prices {string.Join(", ", (here as StardewValley.Locations.IslandLocation)?.parrotUpgradePerches.Select(p => $"{p.upgradeName.Value} {p.requiredNuts.Value}") ?? Array.Empty<string>())}.", LogLevel.Info);
                    break;
                case "trust" when args.Length > 1 && int.TryParse(args[1], out int trust):
                    _meta.Run.MorrisTrust = trust;
                    break;
                case "morris":
                    this.Monitor.Log($"tly_site: Morris: {Integration.MorrisOnIsland.Describe()}, trust {_meta.Run.MorrisTrust}, revealed [{string.Join(",", _meta.Run.RevealedSites)}], friendly [{string.Join(",", _meta.Run.FriendlySites)}], stopped [{string.Join(",", _meta.Run.StoppedSites)}].", LogLevel.Info);
                    break;
                case "talk" when here.characters.FirstOrDefault(c => c.Name == "Morris") is { } morris:
                    if (args.Length > 1) Game1.player.CurrentToolIndex = Game1.player.Items.Take(12).ToList().FindIndex(i => i?.QualifiedItemId == args[1]);
                    morris.checkAction(Game1.player, here);
                    break;
                case "warps":
                    this.Monitor.Log("tly_site: " + string.Join(", ", here.warps.Select(w => $"{w.X},{w.Y} -> {w.TargetName}")), LogLevel.Info);
                    break;
                default:
                    this.Monitor.Log("tly_site: cannot do that here.", LogLevel.Warn);
                    return;
            }
            this.Monitor.Log($"tly_site: {string.Join(" ", args)} done.", LogLevel.Info);
        }

        private void CmdGift(string command, string[] args)
        {
            NPC who = Context.IsWorldReady && args.Length > 1 ? Game1.getCharacterFromName(args[0]) : null;
            if (who == null) { this.Monitor.Log("Usage: tly_gift <villager> <item id>, on a loaded farm.", LogLevel.Warn); return; }
            int before = Game1.player.getFriendshipLevelForNPC(who.Name);
            who.receiveGift(ItemRegistry.Create<StardewValley.Object>(args[1]), Game1.player, showResponse: false);
            this.Monitor.Log($"tly_gift: {who.Name} {before} -> {Game1.player.getFriendshipLevelForNPC(who.Name)} for {args[1]}.", LogLevel.Info);
        }

        private void CmdTeam(string command, string[] args)
        {
            if (!Context.IsWorldReady || !RunActivation.IsActive || !_meta.State.Year2Started)
            { this.Monitor.Log("tly_team: load a farm in Year 2 first.", LogLevel.Warn); return; }
            if (args.Length > 1 && args[1] == "fallout") Core.YearTwo.FallingOut.Begin(_meta.Run, args[0]);   // then sleep: they come in the morning
            if (Game1.activeClickableMenu is UI.TeammatePickMenu menu && args.Length > 0)
            {
                bool ask = args.Length == 1;   // tly_team <name> mark: only mark
                this.Monitor.Log($"tly_team: {(ask ? "asked for" : "marked")} {args[0]} in the menu: {menu.Drive(args[0], ask)}.", LogLevel.Info);
                return;
            }
            string picked = args.Length == 1 ? $"pick {args[0]}: {_runController.PickTeammate(args[0])}, " : "";
            this.Monitor.Log($"tly_team: {picked}team [{string.Join(", ", _meta.Run.Team)}], pick due {Core.YearTwo.Team.PickDue(_meta.Run)}, " +
                $"hit day {Core.YearTwo.Team.HitDay(_meta.Run.Seed, _meta.Run.Season)}, hits [{string.Join(", ", _meta.Run.TeamHits)}], " +
                $"visit owed [{_meta.Run.VisitOwed}], apart [{string.Join(", ", _meta.Run.ApartUntil.Select(a => $"{a.Key} to day {a.Value}"))}].", LogLevel.Info);
        }

        private void CmdWalnut(string command, string[] args)
        {
            if (!Context.IsWorldReady || !RunActivation.IsActive || !_meta.State.Year2Started)
            { this.Monitor.Log("tly_walnut: load a farm in Year 2 first.", LogLevel.Warn); return; }
            const int walnutBush = 4;
            GameLocation here = Game1.currentLocation;
            var left = here.largeTerrainFeatures.OfType<StardewValley.TerrainFeatures.Bush>()
                .Where(b => b.size.Value == walnutBush && b.tileSheetOffset.Value == 1).ToList();
            if (args.Length > 1 && args[0] == "shake" && int.TryParse(args[1], out int count))
                foreach (var bush in left.Take(count).ToList())
                {
                    bush.shake(bush.Tile, doEvenIfStillShaking: true);
                    int dropped = here.debris.RemoveWhere(d => (d.item?.QualifiedItemId ?? d.itemId.Value) == "(O)73");
                    if (dropped > 0) Game1.player.foundWalnut(dropped);
                    left.Remove(bush);
                }
            Core.YearTwo.WalnutLog.Look(_meta.Run, Integration.WalnutsGone.Now());
            static string Of(IEnumerable<Core.YearTwo.WalnutFind> finds) => string.Join(", ", finds.Select(f => $"{f.Source} {f.Count}"));
            this.Monitor.Log($"tly_walnut: {here.Name}, {left.Count} bushes left; {Game1.netWorldState.Value.GoldenWalnuts} in hand, " +
                $"{Game1.netWorldState.Value.GoldenWalnutsFound} found; this loop [{Of(_meta.Run.WalnutsFoundInOrder)}]; " +
                $"taken for good [{Of(_meta.State.WalnutsTaken)}].", LogLevel.Info);
        }

        private void CmdParrot(string command, string[] args)
        {
            if (!Context.IsWorldReady || Game1.currentLocation is not StardewValley.Locations.IslandLocation island)
            { this.Monitor.Log("tly_parrot: stand on a Ginger Island map first.", LogLevel.Warn); return; }
            foreach (var perch in island.parrotUpgradePerches)
            {
                string name = perch.upgradeName.Value;
                if (args.Length > 1 && args[1] == "supply" && args[0] == name && Core.YearTwo.ParrotJobs.IsHired(_meta.Run, name))
                    foreach (var supply in Core.YearTwo.ParrotJobs.Open(_meta.Run, name))   // what it still takes, into the backpack
                        Game1.player.addItemToInventoryBool(ItemRegistry.Create(supply.ItemId, supply.Count));
                bool acted = args.Length > 0 && args[0] == name
                    && perch.CheckAction(new xTile.Dimensions.Location(perch.tilePosition.X, perch.tilePosition.Y), Game1.player);
                string given = _meta.Run.ParrotSupplies.TryGetValue(name, out var had) ? string.Join(", ", had.Select(g => $"{g.Value} {g.Key}")) : "not hired";
                this.Monitor.Log($"tly_parrot: {name} {perch.currentState.Value}, {perch.requiredNuts.Value} walnuts of {Game1.netWorldState.Value.GoldenWalnuts}, " +
                    $"available {perch.IsAvailable()}, given [{given}]{(acted ? $", acted: '{(Game1.activeClickableMenu as StardewValley.Menus.DialogueBox)?.getCurrentString()}'" : "")}.", LogLevel.Info);
            }
        }

        private void CmdCandle(string command, string[] args)
        {
            if (!Context.IsWorldReady || !RunActivation.IsActive) { this.Monitor.Log("tly_candle: load a farm first.", LogLevel.Warn); return; }
            if (args.Length > 0 && args[0] == "start") _meta.State.Year2Started = true;
            Farm farm = Game1.getFarm();
            Point shrine = farm.GetGrandpaShrinePosition();
            int diamonds = Game1.player.Items.CountId("(O)72");
            bool handled = farm.checkAction(new xTile.Dimensions.Location(shrine.X, shrine.Y), Game1.viewport, Game1.player);
            string shown = (Game1.activeClickableMenu as StardewValley.Menus.DialogueBox)?.getCurrentString();
            this.Monitor.Log($"tly_candle: year 2 {_meta.State.Year2Started}, handled {handled}, menu {Game1.activeClickableMenu?.GetType().Name ?? "none"}, " +
                $"text '{shown}', diamonds {diamonds} -> {Game1.player.Items.CountId("(O)72")}, candles {farm.grandpaScore.Value}.", LogLevel.Info);
        }

        private void ProbeAfterWin()
        {
            const int jars = 40;
            Farm farm = Game1.getFarm();
            Farmer p = Game1.player;

            int doubled = 0, longest = 0;
            for (int i = 0; i < jars; i++)
            {
                var jar = ItemRegistry.Create<StardewValley.Object>("(BC)15");
                jar.Location = farm;
                jar.performObjectDropInAction(ItemRegistry.Create("(O)24"), false, p);
                if (jar.heldObject.Value?.Stack > 1) doubled++;
                longest = Math.Max(longest, jar.MinutesUntilReady);
            }
            this.Monitor.Log($"tly_fixcheck afterwin probe: {jars} preserves jars, {doubled} doubled, longest wait {longest} min " +
                $"(minutes until morning {Utility.CalculateMinutesUntilMorning(Game1.timeOfDay)}).", LogLevel.Info);

            var cask = new Cask(Vector2.Zero) { Location = farm };
            cask.heldObject.Value = ItemRegistry.Create<StardewValley.Object>("(O)348");
            cask.agingRate.Value = 1f;
            cask.daysToMature.Value = cask.GetDaysForQuality(0);
            cask.DayUpdate();
            this.Monitor.Log($"  cask after one night: quality {cask.heldObject.Value.Quality}, {cask.MinutesUntilReady} min.", LogLevel.Info);

            foreach (string seed in new[] { "472", "431", "485" })
                ProbeCrop(farm, seed);

            string seasons = string.Join(", ", new[] { "472", "480", "490", "499" }
                .Select(s => $"{s}:{Crop.IsInSeason(farm, s)}"));
            this.Monitor.Log($"  in season on the farm in {Game1.season} (parsnip, tomato, pumpkin, ancient): {seasons}; " +
                $"in town: {Crop.IsInSeason(Game1.getLocationFromName("Town"), "490")}.", LogLevel.Info);

            int health = p.health;
            p.takeDamage(10, overrideParry: true, null);
            int afterHit = p.health;
            p.health = health;
            p.temporarilyInvincible = false;
            float stamina = p.Stamina;
            p.Stamina -= 10f;
            this.Monitor.Log($"  a hit for 10: health {health} -> {afterHit}. A 10 energy action: {stamina} -> {p.Stamina}.", LogLevel.Info);
            p.Stamina = stamina;
        }

        private void ProbeCrop(Farm farm, string seed)
        {
            const int harvests = 20;
            const int tileX = 0, tileY = 0;
            int got = 0;
            string product = null;
            for (int i = 0; i < harvests; i++)
            {
                var dirt = new HoeDirt(0, farm) { Tile = new Vector2(tileX, tileY) };
                dirt.crop = new Crop(seed, tileX, tileY, farm);
                dirt.crop.growCompletely();
                product = dirt.crop.indexOfHarvest.Value;
                int bagBefore = InBag(product), groundBefore = Ground(farm, product);
                dirt.crop.harvest(tileX, tileY, dirt);
                got += InBag(product) - bagBefore + Ground(farm, product) - groundBefore;
            }
            var data = new Crop(seed, tileX, tileY, farm).GetData();
            this.Monitor.Log($"  {harvests} harvests of {product}: {got} picked; crop data now min {data.HarvestMinStack} max {data.HarvestMaxStack}.", LogLevel.Info);

            static int InBag(string id) => Game1.player.Items.CountId("(O)" + id);
            static int Ground(Farm f, string id) => f.debris.Concat(Game1.currentLocation == f ? Enumerable.Empty<Debris>() : Game1.currentLocation.debris)
                .Count(d => d.item?.ItemId == id || d.itemId.Value == "(O)" + id);
        }
    }
}
