using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;
using StardewValley.Network;
using StardewValley.Quests;
using TheLongestYear.Core;
using TheLongestYear.Core.Availability;
using TheLongestYear.Donations;
using TheLongestYear.Integration;
using TheLongestYear.Loop;
using TheLongestYear.UI;
namespace TheLongestYear
{
    public sealed partial class ModEntry
    {
        /// <summary>One debug command: its name, its console help and its handler.</summary>
        private readonly record struct DebugCommand(string Name, string Help, Action<string, string[]> Run);

        /// <summary>Every tly_* command, registered with the SMAPI console AND served by the debug
        /// file bridge from this one table, so the two can never drift apart again (the hygiene
        /// review found three console-only and three bridge-only commands).</summary>
        private IEnumerable<DebugCommand> DebugCommandTable()
        {
            yield return new DebugCommand("tly_meta", "Print The Longest Year meta-state (requires a loaded save).", this.PrintMeta);
            yield return new DebugCommand("tly_loadsave", "Load a save by folder name from the title screen (debug/automation). Usage: tly_loadsave <saveFolderName>", this.CmdLoadSave);
            yield return new DebugCommand("tly_engage", "Get engaged to a villager the way a proposal does (vanilla's debug engaged recipe), for testing the rewind's marriage clear. Add 'orphan' to drop the friendship entry and keep the spouse name: the save state versions before 0.19.117 left behind. Usage: tly_engage <npc> [orphan]", this.CmdEngage);
            yield return new DebugCommand("tly_marriage", "Print the farmer's spouse, that villager's friendship status and where they are (read-only).", this.CmdMarriage);
            yield return new DebugCommand("tly_listsaves", "From the title screen, list the saves the load screen can read (read-only).", this.CmdListSaves);
            yield return new DebugCommand("tly_loadmenu", "At the title screen: open the real Load Game list, or act on the open one (debug/automation). Usage: tly_loadmenu | list | pick <n>", this.CmdLoadMenu);
            yield return new DebugCommand("tly_candle", "Year 2: act on grandpa's shrine through the farm's own action, and log what it shows (debug). Usage: tly_candle [start] (start marks this farm as in Year 2)", this.CmdCandle);
            yield return new DebugCommand("tly_site", "Year 2: do what stops one of Joja's sites (debug). Usage: tly_site season <spring|summer|fall|winter> (which site is this season's, in memory) | taro <n> (plant that many on the island farm) | nuts (mark the cove's walnuts found) | song (play the mermaid's notes, in rain, on her beach) | use <item id> (hold it and press the action button on the tile faced, or use it where it stands) | bomb (a mega bomb on the deposit) | warps (list this map's) | volcano <floor> | recount (as the chat command does) | win (make it a Winter 28 that passes; then sleep) | puzzles (mark the three walnut puzzles solved this loop) | finder (walnuts near, and what this map's parrots ask) | morris (where he is) | trust <n> | talk [item id to hold out] (to Morris, on his map)", this.CmdSite);
            yield return new DebugCommand("tly_gate", "Year 2: log where the season's four parts stand (debug). Usage: tly_gate [stop] (stop marks this season's site as stopped)", this.CmdGate);
            yield return new DebugCommand("tly_walnut", "Year 2: log the walnuts found this loop in order, and those kept jobs took (debug). Usage: tly_walnut [shake <n>] (shake up to n walnut bushes on this map and pick the walnuts up).", this.CmdWalnut);
            yield return new DebugCommand("tly_parrot", "Ginger Island: list this map's parrot perches, or act on one as the player does; 'supply' first puts what the job still takes in the backpack (debug). Usage: tly_parrot [name [supply]]", this.CmdParrot);
            yield return new DebugCommand("tly_totitle", "Exit to the title screen without saving (debug/automation), so tly_newgame / tly_loadsave can run next.", this.CmdToTitle);
            yield return new DebugCommand("tly_modslot", "Equip an item in another mod's SpaceCore equipment slot through SpaceCore's own API, which runs the slot's validator, then report the slot (debug; for the rewind's slot clear). Usage: tly_modslot <slotId> [qualifiedItemId], or tly_modslot register to add a test slot of TLY's own", this.CmdModSlot);
            yield return new DebugCommand("tly_buildings", "List every building on the farm with its type and tile (read-only; for keep-building audits).", this.CmdBuildings);
            yield return new DebugCommand("tly_newgame", "Create a new TLY farm from the title screen without the character screen (debug/automation). Usage: tly_newgame <standard|riverland|forest|hilltop|wilderness|fourcorners|beach|meadowlands> [skipintro|arrival] [custom|standard|remixed] [name]", this.CmdNewGame);
            yield return new DebugCommand("tly_addjp", "Add Junimo Points in memory; persists on the next save. Usage: tly_addjp <amount>", this.AddJp);
            yield return new DebugCommand("tly_knowsrecipe", "Debug read-only: report whether the farmer knows a recipe (crafting and cooking) plus the five skill levels. Usage: tly_knowsrecipe <recipe name>", this.CmdKnowsRecipe);
            yield return new DebugCommand("tly_addmoney", "Add gold to the loaded farmer (debug). Usage: tly_addmoney <amount>", this.AddMoney);
            yield return new DebugCommand("tly_additem", "Grant an item to the farmer (debug). Usage: tly_additem <qualifiedId> [count] | query <item query>", this.CmdAddItem);
            yield return new DebugCommand("tly_removehorse", "Remove the stable + horse, clear the carryover snapshot, and drop the Keep Horse upgrade so it's re-buyable (debug — clean slate for a Keep-Horse carryover test).", this.CmdRemoveHorse);
            yield return new DebugCommand("tly_reset", "Force an in-place reset to Spring 1 (debug). An optional seed loop pins the board the new run generates (same number tly_genbundles takes), so two runs can be played on the same board. Usage: tly_reset [seedLoop]", this.ForceReset);
            yield return new DebugCommand("tly_sleep", "End the day where the farmer stands, as if they went to bed (debug/automation; vanilla's own debug sleep recipe, no pass-out penalty).", this.CmdSleep);
            yield return new DebugCommand("tly_setday", "Jump the in-game date to <day> of the current season so you can sleep straight into that day's gate (e.g. day 28) without grinding a month. Sleep to trigger it. Usage: tly_setday <day>", this.CmdSetDay);
            yield return new DebugCommand("tly_failreset", "Simulate a day-28 gate-miss reset: opens the JP shrine, then resets to Spring 1 on close (debug — exercises the natural loop-reset path the JP-refund bug lived in).", this.CmdFailReset);
            yield return new DebugCommand("tly_win", "Arm the Year One Ending for tomorrow morning (debug; sleep, then step outside).", this.CmdForceWin);
            yield return new DebugCommand("tly_remember", "Seed the save's memory of a villager so they qualify as the ending's speaker (debug). Usage: tly_remember <Name> [tier 1-4]", this.CmdRemember);
            yield return new DebugCommand("tly_seasonturn", "Replay a season-turn Junimo scene now, no continuation (debug). Usage: tly_seasonturn <summer|fall|winter>", this.CmdSeasonTurn);
            yield return new DebugCommand("tly_ending", "Replay the Year One Ending event now, no continuation (debug). Usage: tly_ending [speaker <Name>]", this.CmdEnding);
            yield return new DebugCommand("tly_sabotage", "Darkness pushback (debug). Usage: tly_sabotage status | arm <blight|revert|tamper> | blight [crops] [spoil] | revert | tamper | fair <itemId> [level] | travelcheck [save] | report | scene crows | scene thief | scene hall | scene cloud | scene [old] [new] [mass] | fixture [scarecrow [scarecrows=2]] [rows=<n>] [here [junimo]] [confirm] | edge | giftbox | circle | breakscene <crows|thief|hall|cloud|off> [pick|setup]. 'arm' strikes on tonight's real roll (sleep into it); the others strike at once.", this.CmdSabotage);
            yield return new DebugCommand("tly_year2wall", "Show the Spring 1 year-2 wall dialog now (debug).", (c, a) => { if (Context.IsWorldReady) _runController?.DebugShowYear2Wall(); else this.Monitor.Log("Load a save first.", LogLevel.Warn); });
            yield return new DebugCommand("tly_restart", "Debug: press the Junimo Shrine's Restart the year button. Opens the same yes/no (tly_answer 0 = Yes, 1 = No); refuses and logs why when the button would be hidden.", this.CmdRestart);
            yield return new DebugCommand("tly_answer", "Pick a response on the open question dialogue without the mouse (debug). Usage: tly_answer <n> (0-based), or tly_answer key [n] for the Escape/N key path.", this.CmdAnswer);
            yield return new DebugCommand("tly_resetif", "Reset only if the loaded farmer's name matches. Usage: tly_resetif <name>", this.ResetIfNameMatches);
            yield return new DebugCommand("tly_leaktest", "Reset twice and report any state that leaks between runs (debug).", this.LeakTest);
            yield return new DebugCommand("tly_select", "Select a theme. With the planning hub open this is the card click (any theme, hub closes); otherwise it forces the theme for the current week. Usage: tly_select <theme> [left|right]", this.CmdSelect);
            yield return new DebugCommand("tly_offer", "Show this week's selection offer.", this.CmdOffer);
            yield return new DebugCommand("tly_skipscene", "Finish whichever day-28 scene is on screen as if clicked through: the CONTINUE card, either rewind Junimo beat, or the rewind Town pan. One beat per call; 'all' presses the rewind's skip button (debug/automation).", this.CmdSkipScene);
            yield return new DebugCommand("tly_donate", "Simulate a CC donation. Usage: tly_donate <itemId>", this.CmdDonate);
            yield return new DebugCommand("tly_runstate", "Print the current run state.", this.CmdRunState);
            yield return new DebugCommand("tly_cart", "Log the Traveling Cart's shown stock today, or 'sweep <n>' its Year 2 slot over n seeded days. Read-only.", this.CmdCart);
            yield return new DebugCommand("tly_yeartwo", "Write every item's year 1 / year 2 sort (needs the CC complete = year 2) to a file in the mod folder. Usage: tly_yeartwo [fileName]", this.CmdYearTwo);
            yield return new DebugCommand("tly_netstate", "Print the NetWorldState fields the keep/wipe audit rules, for smoking a reset.", this.CmdNetState);
            yield return new DebugCommand("tly_gatecheck", "Audit the live board's season gates: for every bundle and every season, what the gate demands against what is actually obtainable by then. Flags anything IMPOSSIBLE (would brick the run) and anything FREE (gate demands nothing). Read-only.", this.CmdGateCheck);
            yield return new DebugCommand("tly_gateneeds", "Print, per bundle, what the current season's day-28 gate still needs (the same numbers the Season Goals page shows) plus the vault. Read-only.", this.CmdGateNeeds);
            yield return new DebugCommand("tly_volcanocount", "Measure: what a full volcano climb holds, averaged over [days] generated days (default 10), and today's wild ginger.", this.CmdVolcanoCount);
            yield return new DebugCommand("tly_crabpots", "Measure real crab pot yields: 'place [n]' drops n baited pots per water zone (default 10), bare runs the daily collect-and-rebait into that season's crab chest, 'report' prints them. Usage: tly_crabpots [place|report] [count]", this.CmdCrabPots);
            yield return new DebugCommand("tly_sweepforage", "Take every spawned forage item on every map and put it in the sweep chest on the Farm (a real harvest, for measuring what a season actually yields). Run 'clear' first, then once a day, then 'report'. Usage: tly_sweepforage [clear|report]", this.CmdSweepForage);
            yield return new DebugCommand("tly_forageyield", "Simulate how much of each forage item a player could gather by a cutoff day if every reachable map were cleared every day, and print the 20-80% band a requirement should sit in. Forage only. Read-only. Usage: tly_forageyield [spring|summer|fall|winter|<day>] [itemId]", this.CmdForageYield);
            yield return new DebugCommand("tly_playseason", "Debug: simulate a minimal compliant player for the current season (donate exactly what every gate demands by day 28, pay the vault; 'goals' also deposits this week's goal slots; 'goalsonly' deposits only the goal slots; 'quarter <k>' donates only the first k/4 of the season's share, cumulative across k=1..4, and pays the vault on k=4). Real CC slot flips. Follow with tly_setday 28 and a sleep. Usage: tly_playseason [goals|goalsonly|quarter <1-4>]", this.CmdPlaySeason);
            yield return new DebugCommand("tly_goals", "Log the weekly goals every theme would offer on the LIVE board for a season (the same sample and counts the planning hub shows, theme week discount included). Read-only. Usage: tly_goals [spring|summer|fall|winter] [weekOfYear]", this.CmdGoals);
            yield return new DebugCommand("tly_themepool", "Print each theme's askable weekly-goal count for the current week (rule C's number), or, with a theme, every candidate line with due/filler, effort, tier and weight. Read-only. Usage: tly_themepool [theme]", this.CmdThemePool);
            yield return new DebugCommand("tly_bundleitems", "Write JSON listing every bundle the engine can place under this save's difficulty and every item each can ask for, with the quantity range the sizing rules allow. Nothing is rolled. Usage: tly_bundleitems [fileName]", this.CmdBundleItems);
            yield return new DebugCommand("tly_dumpbundles", "Write a Markdown catalogue of every bundle the engine can produce, with every item each one can ask for and how its quantity is decided. Reads LIVE game data, so it covers whatever content mods are installed. Usage: tly_dumpbundles [fileName]", this.CmdDumpBundles);
            yield return new DebugCommand(
                "tly_warpgraph",
                "Print every loaded location and its warp targets, for verifying reachability derivation. Usage: tly_warpgraph [filter]",
                this.CmdWarpGraph);
            yield return new DebugCommand("tly_dumpavailability", "Write a Markdown listing of every item in every bundle on the LIVE board with the earliest season the engine says it can exist, why, and the season its gate demands it. Usage: tly_dumpavailability [fileName]", this.CmdDumpAvailability);
            yield return new DebugCommand("tly_itemmodel", "Print the derived availability model for one item id or every ingredient of a bundle. Usage: tly_itemmodel <itemId|bundleName>", this.CmdItemModel);
            yield return new DebugCommand(TheLongestYear.DebugCommands.ModelDumpCommand.Name, TheLongestYear.DebugCommands.ModelDumpCommand.Description,
                (c, a) => this.CmdDumpModel(a));
            yield return new DebugCommand("tly_dumpeffort", "Write a Markdown review of the derived item effort model: every pool item by theme with its effort, tier (quartile within the theme's pool), source and game-data basis. Usage: tly_dumpeffort [fileName]", this.CmdDumpEffort);
            yield return new DebugCommand("tly_obtain", "Item obtainability model (phase 2, not used by gameplay). Usage: tly_obtain <itemId> [startDay 1-112] | tly_obtain compare [fileName]", this.CmdObtain);
            yield return new DebugCommand(TheLongestYear.DebugCommands.LexiconCommand.Name, TheLongestYear.DebugCommands.LexiconCommand.Description,
                (c, a) => TheLongestYear.DebugCommands.LexiconCommand.Run(this.Monitor, _lastObtainabilityInputs, this.Helper.DirectoryPath, a, this.LexiconSaveContextNow));
            yield return new DebugCommand("tly_difficulty", "Read-only: print the configured difficulty steps, the steps this loop is actually running under, and every resolved value. Attach this to any balance report.", this.CmdDifficulty);
            yield return new DebugCommand("tly_catalog", "Print the bundle-derived CC catalog summary.", this.CmdCatalog);
            yield return new DebugCommand("tly_classify", "Re-run bundle classification over the live BundleData and log the summary (diagnostics only — does not touch the active run). Pairs with 'debug ShuffleBundles' to exercise remixed classification in memory.", this.CmdClassify);
            yield return new DebugCommand("tly_genbundles", "Generate (diagnostics only) the engine bundle set for a loop: nothing written or persisted. Logs each room's picked bundles + slot counts, the manifest classification summary, and a determinism self-check (regenerates off the same seed and diffs). Requires a loaded save (the seed uses Game1.player.UniqueMultiplayerID). Usage: tly_genbundles [seedLoop] [custom|standard|remixed] (default: the current board's seed loop, custom = the TLY engine set; standard/remixed audit the board vanilla would build for that Advanced Options choice)", this.CmdGenBundles);
            yield return new DebugCommand("tly_trophytest", "Diagnostics-only proof that the weapon/hat donation patches accept (W)13/(H)8/(O)520 as valid Gil's Trophies ingredients. Builds ephemeral items + a detached synthetic Bundle (never touches the real CC board) and logs PASS/FAIL per id. Requires a loaded save.", this.CmdTrophyTest);
            yield return new DebugCommand("tly_testdonate", "Simulate a CC donation through the JP service. Usage: tly_testdonate <qualifiedId> [count]", this.CmdTestDonate);
            yield return new DebugCommand("tly_hubcards", "Log each planning hub card: slot, theme (? if face down), drawback, goal multiplier (debug).", this.CmdHubCards);
            yield return new DebugCommand("tly_shrinegoals", "List this week's random shrine donation goals: index, list, item, stack, deposited, paid (debug).", this.CmdShrineGoals);
            yield return new DebugCommand("tly_shrinedonate", "Donate shrine goal N through the statue's donate path, spawning the stack into the inventory if missing (debug). Usage: tly_shrinedonate <index>", this.CmdShrineDonate);
            yield return new DebugCommand("tly_openhub", "Open the weekly planning hub menu (debug).", this.CmdOpenHub);
            yield return new DebugCommand("tly_reroll", "Press the planning hub's re-roll button N times, or close and reopen the hub (debug). Usage: tly_reroll [count|reopen|paid]", this.CmdReroll);
            yield return new DebugCommand("tly_seasongoals", "Open the Season Goals page, the same one the Bundle Log book opens (debug).", this.CmdSeasonGoals);
            yield return new DebugCommand("tly_press", "Debug: press a button for one tick through SMAPI, as a real key or controller press (no window focus needed), then log the open menu and page. SMAPI reads no input while the game window is in the background, so a button press needs the window in front; 'hotkey' runs the Bundle Log hotkey's press directly instead. Usage: tly_press <SButton> (e.g. P, LeftStick) | hotkey", this.CmdPress);
            yield return new DebugCommand("tly_bundletab", "Open the game menu on the Collections page with its Bundle Log side tab (debug). Usage: tly_bundletab [notes] [log] [scroll <rows>] [hover] [snapcheck] [shot <path.png>]. notes: build the page as if a secret note had been read, so the Secret Notes tab shows too; log: select the tab, showing the Bundle Log in place of the collection; scroll: move the shown log that many rows down; hover: show the tab's label in the shot; snapcheck: log the controller neighbours and check the way back to a collection; shot: save the menu as a PNG at once, without showing the window.", this.CmdBundleTab);
            yield return new DebugCommand("tly_driedprobe", "Diagnostics: what each mushroom and fruit dries into, and whether vanilla's PreserveType names resolve as item ids. Read-only.", this.CmdDriedProbe);
            yield return new DebugCommand("tly_flavors", "Diagnostics: for every flavored bundle slot on the live board (Dried Fruit, Dried Mushrooms, Smoked Fish), show which fruit/mushroom/fish it names and how it reads. Read-only.", this.CmdFlavors);
            yield return new DebugCommand("tly_bundlesource", "Diagnostics: show or set the loaded save's bundle source / vanilla type in memory (persists on the next save). Usage: tly_bundlesource [Engine|Vanilla] [Default|Remixed] — also sets the save's chosen source so the next reset honours it.", this.CmdBundleSource);
            yield return new DebugCommand("tly_jpbudget", "Diagnostics only: log the maximum JP the CURRENT loop's board can pay out, per season + total (earliest-obtainable-season model) and a hoard-for-Winter ceiling. Baseline economy, no jp_boost. Usage: tly_jpbudget [verbose]", this.CmdJpBudget);
            yield return new DebugCommand("tly_pin", "Debug: pin or unpin an upgrade's chain in the shrine. Usage: tly_pin <upgradeId>", this.CmdPin);
            yield return new DebugCommand("tly_openshop", "Open the Junimo Shrine upgrade shop (debug).", this.CmdOpenShop);
            yield return new DebugCommand("tly_listupgrades", "List the upgrade catalog grouped by category.", this.CmdListUpgrades);
            yield return new DebugCommand("tly_dumpevents", "Audit Data/Events for furnace/cave/early-scene ids (debug — logs candidates so the event-gating tables use real ids, not guesses).", this.CmdDumpEvents);
            yield return new DebugCommand("tly_dumpreplayable", "Audit which Data/Events cutscenes the loop treats as REPLAYABLE (re-fire each loop): logs each unlock-granting event id, the matched grant command, whether it's excluded, and the active exclusion set (debug — diagnoses 'an event keeps replaying').", this.CmdDumpReplayable);
            yield return new DebugCommand("tly_hearts", "Heart keeps: each villager's hearts now, most ever reached and highest heart kept, then the heart rows the JP shop offers (debug).", this.CmdHearts);
            yield return new DebugCommand("tly_buyupgrade", "Buy an upgrade by id (debug). Usage: tly_buyupgrade <id>", this.CmdBuyUpgrade);
            yield return new DebugCommand("tly_retiredxp", "Debug: give this save retired XP upgrades (no JP charged) to test the Exp Boost hand-over, or show what the next rewind would refund. Usage: tly_retiredxp status | tly_retiredxp grant <xp_mult_id>...", this.CmdRetiredXp);
            yield return new DebugCommand("tly_boost", "Buy a shrine boost today (debug, the same purchase the shrine's Buy button makes), or list the roster with each row's state. Usage: tly_boost list | tly_boost <id> [farming|fishing|foraging|mining|combat]", this.CmdBoost);
            yield return new DebugCommand("tly_focus", "Debug: show the focus card hands with each card's live quote, force a re-deal, pick a card, buy the picked card, or clear the hands. Usage: tly_focus show | deal | pick <tools|buildings|knacks> <chainId> | card <n> | buy <tools|buildings|knacks> [keeponly] | reset", this.CmdFocus);
            yield return new DebugCommand("tly_favour", "Debug: force this week's favoured goal (double per-item JP) onto a committed goal, clear every flag, or just log the flags. Usage: tly_favour [itemId|clear]", this.CmdFavour);
            yield return new DebugCommand("tly_wildcard", "Debug: show this week's wildcard day and twist, or set today's twist (headless twist checks). Usage: tly_wildcard [twistId|clear]", this.CmdWildcard);
            yield return new DebugCommand("tly_moddata", "Diagnostics only: print the farmer's mod data keys and values, optionally only those starting with a prefix. Usage: tly_moddata [prefix]", this.CmdModData);
            yield return new DebugCommand("tly_xp", "Diagnostics only: print each skill's level and XP (SpaceCore skills too, with professions), the total level and Mastery XP. Debug: tly_xp <customSkillId> <amount> adds XP to a SpaceCore skill.", this.CmdXp);
            yield return new DebugCommand("tly_boostexpire", "Debug: run the boosts' day-start pass now (prune expired entries, re-apply buffs, lucky day).", (cmd, a) => _boostEffects?.OnDayStarted());
            yield return new DebugCommand("tly_dismiss", "Debug: dismiss the active menu headlessly (a LevelUpMenu via its OK button, a dialogue box via its own close, anything else via exitThisMenu). Lets the bridge get past end-of-night menus.", this.CmdDismiss);
            yield return new DebugCommand("tly_pad", "Debug: press one controller button through the game's own controller path, no pad needed. Usage: tly_pad <Button> (Y, LeftTrigger, A, B, DPadUp, DPadDown, ...)", this.CmdPad);
            yield return new DebugCommand("tly_menuclick", "Debug: a left or right click at a UI point, through the open menu's own click handler. Usage: tly_menuclick left|right x y", this.CmdMenuClick);
            yield return new DebugCommand("tly_openshrine", "Debug: open the planning shrine on a tab (active|boosts|focus|plan|donate) exactly as the statue does, so every tab's rows build and draw headlessly. Donate shows only on weeks with shrine goals. Usage: tly_openshrine [active|boosts|focus|plan|donate]", this.CmdOpenShrine);
            yield return new DebugCommand("tly_tv", "Debug: run the Queen of Sauce weekly-recipe lookup the TV uses (no mouse needed) and log the returned dialogue plus whether the recipe landed in cookingRecipes. Exercises the Sneak Peek boost patch. NOT read-only: this is the real grant path, so it teaches the player that episode's recipe exactly as watching the TV would.", this.CmdTv);
            yield return new DebugCommand("tly_dejavu", "Deja-vu dialogue debug. Usage: tly_dejavu [status | set <npc> <n> | force <npc> | reset]", this.CmdDejaVu);
            yield return new DebugCommand(TheLongestYear.DebugCommands.FestivalMemoryCommand.Name, TheLongestYear.DebugCommands.FestivalMemoryCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.FestivalMemoryCommand.Run(this.Monitor, _meta?.State, () => _meta?.Run, _config, a));
            yield return new DebugCommand("tly_readbook","Debug: mark a power book as read (sets its Book_* stat). No args lists every Book_* stat. Usage: tly_readbook [Book_Id]", this.CmdReadBook);
            yield return new DebugCommand("tly_ordersboard", TheLongestYear.DebugCommands.OrdersBoardCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.OrdersBoardCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_openbundle", TheLongestYear.DebugCommands.OpenBundleCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.OpenBundleCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_bundlecount", TheLongestYear.DebugCommands.BundleCountDebugCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.BundleCountDebugCommand.Run(this.Monitor, _config, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.MenuShotCommand.Name, TheLongestYear.DebugCommands.MenuShotCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.MenuShotCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_settings", "Debug: open this mod's settings page scrolled to a row (title screen or in a save). Usage: tly_settings [row]", this.CmdSettings);
            yield return new DebugCommand(TheLongestYear.DebugCommands.WorldShotCommand.Name, TheLongestYear.DebugCommands.WorldShotCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.WorldShotCommand.Run(this.Monitor, this.Helper, a));
            yield return new DebugCommand("tly_wallet", TheLongestYear.DebugCommands.WalletDebugCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.WalletDebugCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_cropprobe", TheLongestYear.DebugCommands.CropProbeCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.CropProbeCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_spawnprobe", TheLongestYear.DebugCommands.SpawnProbeCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.SpawnProbeCommand.Run(this.Monitor, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.MineSweepCommand.Name, TheLongestYear.DebugCommands.MineSweepCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.MineSweepCommand.Run(this.Monitor, this.Helper, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.PerfectionDebugCommand.Name, TheLongestYear.DebugCommands.PerfectionDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.PerfectionDebugCommand.Run(this.Monitor, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.BankRecipesDebugCommand.Name,TheLongestYear.DebugCommands.BankRecipesDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.BankRecipesDebugCommand.Run(this.Monitor, _meta?.State, a));
            yield return new DebugCommand("tly_payvault", "Mark a Vault bundle as paid this run (debug; a real payment is picked up by VaultPaymentSync). Usage: tly_payvault <season|index>", this.CmdPayVault);
            yield return new DebugCommand("tly_hold", "Debug: apply the Fail-night hold choice in memory without a fail night. Usage: tly_hold keep|reshuffle|status. keep deducts JP per the config curve; the next reset (tly_reset) then honours it. Must be followed by tly_reset before sleeping; a real Fail night after tly_hold keep charges the next tier again.", this.CmdHold);
            yield return new DebugCommand("tly_banish", "Debug: the shrine's Banish purchase. Usage: tly_banish status | open | list <bundles|items> | pick <bundles|items> <n> | cancel <n>. open/list/pick need the Junimo Shrine up (tly_openshop, tly_failreset); pick buys exactly as a click.", this.CmdBanish);
            yield return new DebugCommand("tly_mapshot", "Debug: have the game draw the whole current map to a PNG in its Screenshots folder, to look at a map without the game window. Usage: tly_mapshot [name]", this.CmdMapShot);
            yield return new DebugCommand("tly_tileaction", "Debug: use a tile of the current map as the action button does (a shop counter, a sign, a mod's tile action); the farmer must stand beside it. Usage: tly_tileaction <x> <y>", this.CmdTileAction);
            yield return new DebugCommand("tly_walkto", "Debug: walk the farmer to a tile of the current map with the game's own path search and movement (no teleport), to prove a way is open; a warp tile on the way or at the end is taken by stepping on it. Logs the path length or that no path exists, then where the farmer ended up. A direction after the tile keeps the farmer walking that way off the map edge. Usage: tly_walkto <x> <y> [up|down|left|right]", this.CmdWalkTo);
            yield return new DebugCommand("tly_mixedseeds", "Debug: plant Mixed Seeds n times (default 400) on the tile to the farmer's right through the game's own placement call, and tally which seed went into the ground. The tile and the held item are put back. Usage: tly_mixedseeds [n]", this.CmdMixedSeeds);
            yield return new DebugCommand("tly_mixedseedpool", "Debug: print the Mixed Seeds pool another mod keeps (Item Extensions) as this mod reads it, each seed's share of a bag by season, the bags a farmer can gather and when, and the quantity basis of each crop only the pool gives. Read-only.", this.CmdMixedSeedPool);
            yield return new DebugCommand("tly_weedsweep", "Debug: count every weed on every map and cut them all (no drops), to measure how many Mixed Seeds a day of weed cutting is worth (a weed drops them 2.5% of the time). keep n leaves n standing on each map. Usage: tly_weedsweep [count | keep <n>]", this.CmdWeedSweep);
            yield return new DebugCommand("tly_here", "Print the player's current tile coords (debug — useful for tuning interactable tile coords).", this.CmdHere);
            yield return new DebugCommand("tly_lights", "Debug: dump every light source in the current location with its context, colour, alpha, radius and fadeOut, plus the ambient and the lighting thresholds.", this.CmdLights);
            yield return new DebugCommand("tly_tiles", "Debug: print the tile index on every layer for a rectangle of the current map (tly_tiles x y [w] [h]). Diff two runs of it to find what the game swaps and when.", this.CmdTiles);
            yield return new DebugCommand("tly_witness", "Debug: the strike-scene witness lines. Usage: tly_witness list | peek <npc> | show <npc> | talk <npc> | click | arm <Linus|Shane> | fresh <npc>. 'talk' runs the NPC's real checkAction for the player (the player must be in his location and free to move) and logs what opened; 'show' just opens his top dialogue; 'click' pages an open dialogue box on (skipping the typing and the safety timer) and logs what it shows; 'arm' records his witness line as if he saw last night's scene and makes this morning's call now (queued, or held for a day when he has not been met); 'fresh' re-arms his first-meeting Introduction so the held-for-a-day path can be replayed.", this.CmdWitness);
            yield return new DebugCommand("tly_eventstep", "Debug: report the running event's current command, its actors and any dialogue box, and click a speak box on so a headless run can step through an event.", this.CmdEventStep);
            yield return new DebugCommand("tly_opencookbook",
                "Open the Cookbook menu directly (debug).",
                this.CmdOpenCookbook);
            yield return new DebugCommand("tly_opencraftbook",
                "Open the Craftbook menu directly (debug).",
                this.CmdOpenCraftbook);
            yield return new DebugCommand("tly_openherdbook",
                "Open the Herd Book menu directly (debug).",
                this.CmdOpenHerdBook);
            yield return new DebugCommand(TheLongestYear.DebugCommands.AnimalPowersDebugCommand.Name, TheLongestYear.DebugCommands.AnimalPowersDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.AnimalPowersDebugCommand.Run(this.Monitor, _meta?.State, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.RingPowerDebugCommand.Name, TheLongestYear.DebugCommands.RingPowerDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.RingPowerDebugCommand.Run(this.Monitor, _meta, _boostPurchases, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.HerdBookDebugCommand.Name, TheLongestYear.DebugCommands.HerdBookDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.HerdBookDebugCommand.Run(this.Monitor, _meta?.State, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.JojaDebugCommand.Name, TheLongestYear.DebugCommands.JojaDebugCommand.Description,
                (cmd, a) => TheLongestYear.DebugCommands.JojaDebugCommand.Run(this.Monitor, _meta, a, _jojaOffer));
            yield return new DebugCommand("tly_hud",
                "Log the HUD and fade state (displayHUD, eventUp, freezeControls, fade, menu, time, day). Read-only debug.",
                this.CmdHud);
            yield return new DebugCommand("tly_activeeffects",
                "Print the currently active theme bonus and liability.",
                this.CmdActiveEffects);
            yield return new DebugCommand("tly_setstash",
                "Anchor the Junimo Stash chest to the tile you are facing on the Farm. Writes config.json.",
                this.CmdSetStash);
            yield return new DebugCommand("tly_openstash",
                "Open the Junimo Stash chest directly (debug).",
                this.CmdOpenStash);
            yield return new DebugCommand("tly_stashclear",
                "Clear all items from the Junimo Stash MetaState (debug — DESTRUCTIVE).",
                this.CmdStashClear);
            yield return new DebugCommand("tly_wipemeta",
                "Wipe MetaState (JP, owned upgrades, stash contents, dismissed indicators) without " +
                "deleting the save. Persists immediately. Reload the save to fully apply " +
                "(some services cache the MetaState reference). DESTRUCTIVE.",
                this.CmdWipeMeta);
            yield return new DebugCommand("tly_replayintro",
                "Replay the opening: clears the intro flags, then starts the arrival event directly at the bus stop " +
                "(warps there first and asks to be run again if not already there, since the vanilla dayOfMonth==0 " +
                "precondition can't be re-triggered by warping alone). Debug only: not reliable past the bus stop, " +
                "and a tly_reset after a stalled replay strands the save. Use a fresh tly_newgame <type> arrival " +
                "farm to watch the whole opening.",
                this.CmdReplayIntro);
            yield return new DebugCommand("tly_addpet",
                "Debug: add a pet to the Farm, or list every pet with its location and bowl. " +
                "Usage: tly_addpet <Cat|Dog> [name] [breed] | tly_addpet check",
                this.CmdAddPet);
            yield return new DebugCommand("tly_fixbridge",
                "Debug: mark the beach bridge repaired (Beach.bridgeFixed), or report the flag + the " +
                "bridge tiles so a reset can be checked to un-fix it. Usage: tly_fixbridge | tly_fixbridge check",
                this.CmdFixBridge);
            yield return new DebugCommand("tly_stashrod",
                "Debug: drop an Iridium Rod with bait, a spinner and an Auto-Hook enchantment into the " +
                "Junimo Stash chest, or print every stashed tool's slots + enchantments. " +
                "Usage: tly_stashrod | tly_stashrod check",
                this.CmdStashRod);
            yield return new DebugCommand("tly_dumpsprite", "Write Characters/<Name> to test-output/sprite-<Name>.png so its colours can be read (debug). Usage: tly_dumpsprite Morris", this.CmdDumpSprite);
            yield return new DebugCommand("tly_stashnest",
                "Debug: exercise the stash nesting rule and item identity. Usage: tly_stashnest <hats|ring|gear|legacy|fill|wear|worn|check>",
                (cmd, a) => { if (Context.IsWorldReady) StashNestingDebug.Run(a, this.Monitor, _stashService); });
            yield return new DebugCommand("tly_decor",
                "Debug: set up and inspect Keep Farm Decor cases. Usage: tly_decor <clumps|path x y|fence x y|check x y>",
                (cmd, a) => { if (Context.IsWorldReady) FarmDecorDebug.Run(a, this.Monitor); });
            yield return new DebugCommand("tly_housefurn",
                "Debug: set up and inspect Keep Farmhouse Furniture cases. Usage: tly_housefurn <list|place id x y [rotations]|fill x y|check>",
                (cmd, a) => { if (Context.IsWorldReady) FarmhouseFurnitureDebug.Run(a, _meta.State, this.Monitor); });
            yield return new DebugCommand("tly_team",
                "Year 2: log the team, or pick a teammate as the Junimos' question does. Usage: tly_team [villager]",
                this.CmdTeam);
            yield return new DebugCommand("tly_gift",
                "Debug: give a villager an item through the game's own gift path and log the friendship it gave. Usage: tly_gift <villager> <item id>",
                this.CmdGift);
            yield return new DebugCommand("tly_giftbox",
                "Debug: report or open a vanilla one-time gift box. Usage: tly_giftbox <Location> <x> <y> [warp|open]",
                this.CmdGiftBox);
            yield return new DebugCommand("tly_festival",
                "Debug: 'state' logs the festival clock gates (timer, control sequence, shouldTimePass, tool state); 'contest' starts the ice fishing contest on the current festival; 'mainevent' answers the host's start question with yes (exercises the once-per-day block and its leave offer).",
                this.CmdFestival);
            yield return new DebugCommand("tly_stashmenu",
                "Debug: open the Junimo stash and log what the menu carries (context, source item, Chests Anywhere keys).",
                this.CmdStashMenu);
            yield return new DebugCommand("tly_ringtest",
                "Debug: open the Community Center note and log whether <qualifiedId> (default (O)529) would highlight for pickup. Usage: tly_ringtest [id]",
                this.CmdRingTest);
            yield return new DebugCommand("tly_day28continue",
                "Debug: queue the day-28 CONTINUE (gate passed) Junimo cutscene now and roll into the next season after it, without a real passing day 28.",
                this.CmdDay28Continue);
            yield return new DebugCommand(TheLongestYear.DebugCommands.RarityStepCommand.Name,
                "Debug: re-stamp this loop's rarity difficulty step in memory and rebuild the availability model for it. " + TheLongestYear.DebugCommands.RarityStepCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.RarityStepCommand.Run(this.Monitor, _config, _meta?.State,
                    BuildAvailabilityModelFor, _enginePools, _catalog.Select(c => c.Id), DisplayName,
                    this.Helper.DirectoryPath, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.CircleProbeCommand.Name,
                "Debug: run the chest placement check on every tile of each Circle of Warding here and list mods patching it. " + TheLongestYear.DebugCommands.CircleProbeCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.CircleProbeCommand.Run(this.Monitor, a));
            yield return new DebugCommand("tly_fixcheck", FixCheckUsage, this.CmdFixCheck);
            yield return new DebugCommand("tly_fishspots", FishSpotsUsage, this.CmdFishSpots);
            yield return new DebugCommand(TheLongestYear.DebugCommands.MenuNavCommand.Name,
                "Debug: press the controller d-pad (or A) in the open menu, as a controller player would, and log where the snap lands. Never moves the real mouse. " + TheLongestYear.DebugCommands.MenuNavCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.MenuNavCommand.Run(this.Monitor, a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.RecipeBookBackOutCommand.Name,
                "Debug: check every way of backing out of the Cookbook and Craftbook (click, Escape, menu key, pad B). " + TheLongestYear.DebugCommands.RecipeBookBackOutCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.RecipeBookBackOutCommand.Run(this.Monitor,
                    () => _launcher?.OpenCookbook(), () => _launcher?.OpenCraftbook(), a));
            yield return new DebugCommand(TheLongestYear.DebugCommands.FinalizerProbeCommand.Name,
                "Debug: check whether a blocking garbage collection on the game thread would hang. " + TheLongestYear.DebugCommands.FinalizerProbeCommand.Usage,
                (cmd, a) => TheLongestYear.DebugCommands.FinalizerProbeCommand.Run(this.Monitor, a));
        }

        /// <summary>The bridge's view of <see cref="DebugCommandTable"/>, built once in Entry.</summary>
        private Dictionary<string, Action<string, string[]>> _debugCommands;

        /// <summary>Register every command with the console and build the bridge's lookup.</summary>
        private void RegisterDebugCommands(IModHelper helper)
        {
            _debugCommands = new Dictionary<string, Action<string, string[]>>(StringComparer.OrdinalIgnoreCase);
            foreach (DebugCommand c in DebugCommandTable())
            {
                helper.ConsoleCommands.Add(c.Name, c.Help, c.Run);
                _debugCommands[c.Name] = c.Run;
            }
            // Console only: a one-off probe of the Town map for the rewind pan's endpoints.
            Integration.TownRouteProbe.Register(helper, this.Monitor);
        }

        /// <summary>Debug: the day-28 CONTINUE cutscene without a passing day 28.</summary>
        private void CmdDay28Continue(string command, string[] args)
        {
            if (!Context.IsWorldReady) { this.Monitor.Log("Load a save first.", LogLevel.Warn); return; }
            _runController?.DebugForceContinueCutscene();
        }
    }
}
