using System;
using System.Collections.Generic;
using System.Linq;

namespace TheLongestYear.Core;

/// <summary>
/// Everything that survives a loop reset ("banked forever"): banked Junimo Points,
/// purchased upgrades, the Junimo Stash tier, and meta-condition accumulators
/// (e.g. animal species the player has ever owned across runs). Stored as per-save data and
/// committed with the game's own save (see MetaStore) — scoped to one playthrough.
/// </summary>
public sealed class MetaState
{
    /// <summary>
    /// True once this save has been claimed as a Longest Year run. Stamped by
    /// <c>ModEntry.OnSaveLoaded</c> when a NEW game is created with TLY enabled, and back-filled
    /// for pre-existing TLY saves that already carry banked meta-data. When this is false on
    /// load (a normal save the mod never started), TLY stays fully dormant and touches nothing —
    /// see <see cref="RunActivation"/>. This is the per-save opt-in: starting a new game is the
    /// only way to begin a run.
    /// </summary>
    public bool IsLongestYearRun { get; set; }

    public long JunimoPoints { get; set; }

    /// <summary>IDs of permanently purchased upgrades.</summary>
    public List<string> OwnedUpgrades { get; set; } = new();

    /// <summary>Keep chains the host pinned to the top of the shrine tabs, by chain-root id
    /// (<see cref="PinnedKeeps"/>). Empty on older saves.</summary>
    public List<string> PinnedUpgrades { get; set; } = new();

    /// <summary>True once the one-time pre-first-reset save backup has been taken (banked forever).</summary>
    public bool BackupDone { get; set; }

    /// <summary>True once the 2026-08-30 XP ladder respec has run on this save
    /// (<see cref="XpLadderRespec"/>): the old x2..x5 tiers were refunded at their old prices and
    /// removed so they can be re-bought under the +25%-per-tier ladder. Banked forever, and the
    /// only thing stopping the refund paying out twice.</summary>
    public bool XpLadderRespecDone { get; set; }

    /// <summary>Set by the 2026-10-26 XP hand-over (<see cref="XpUpgradeHandover"/>) when it
    /// removes and refunds the retired XP upgrades; the next shrine to open shows it once and
    /// clears it. Null when nothing is owed to the player.</summary>
    public XpHandoverNotice? PendingXpHandoverNotice { get; set; }

    /// <summary>
    /// Animal species the player has ever owned across all runs in this playthrough.
    /// Drives "Start with [animal]" upgrade availability via the species: meta-requirement
    /// prefix on <see cref="UpgradeDefinition.MetaRequirement"/>. Written by
    /// <c>AnimalSpeciesRecorder</c> on DayStarted and Saving, normalized by <see cref="AnimalSpecies"/>.
    /// </summary>
    public List<string> AnimalSpeciesEverOwned { get; set; } = new();

    /// <summary>Ring id (unqualified, "517") to the <see cref="CompletedResets"/> value of the loop
    /// the ring was first seen in the inventory or a ring slot. A ring power is sold from the loop
    /// after that one (<see cref="RingPowers.IsUnlocked"/>). Only rings that have a power are kept.</summary>
    public Dictionary<string, int> RingsFirstOwnedLoop { get; set; } = new();

    /// <summary>
    /// Number of completed resets in this playthrough. Incremented inside
    /// WorldResetService.PerformReset (Plan 06A). Backs the season:&lt;n&gt; meta-requirement
    /// namespace (player has done at least N resets).
    /// </summary>
    public int CompletedResets { get; set; }

    /// <summary>The MetaState.CompletedResets value the save's CURRENT bundle set was
    /// engine-generated for, or -1 if the bundles were not engine-generated (pre-engine
    /// save mid-loop, which finishes on its existing bundles — spec migration rule).
    /// When this equals CompletedResets at SaveLoaded, requirements come from the engine
    /// manifest (regenerated deterministically from the seed); otherwise the legacy
    /// read-and-classify path serves the in-flight loop.</summary>
    public int BundlesGeneratedForReset { get; set; } = -1;

    /// <summary>The loop number the CURRENT bundle board's seed derives from
    /// (<see cref="BundleEngineSeed.For"/>'s second argument). Normally equals
    /// <see cref="CompletedResets"/>; stays behind it while the player holds the board across
    /// resets (keep-bundles hold, spec 2026-08-24). -1 = never set (legacy saves), which
    /// <see cref="EffectiveBundleSeedLoop"/> resolves to CompletedResets.</summary>
    public int BundleSeedLoop { get; set; } = -1;

    /// <summary>The exact bundle data the engine last wrote to the board (<c>"Room/Index" -> value</c>),
    /// plus the derived season pins it generated under. On every later load the live board is
    /// checked against THIS and requirements are rebuilt from it (<see cref="BoardRequirements"/>),
    /// instead of re-deriving from the seed: a data mod whose Content Patcher edits shift the item
    /// pools after the reset (SVE audit, 2026-08-29) made the re-derivation disagree with a healthy
    /// board and demoted the save to the legacy read path. Null on saves written before 0.16.158
    /// (the seed re-derivation stays as their fallback) and in Vanilla board mode.
    /// <para>Exception: on Normal or Remixed with Tech's Cross-Mod Bundles loaded at the reset, it holds
    /// the final board that reset wrote, so the load can put it back after Tech's mod overwrites it
    /// (<see cref="TechBoardOfRecord"/>, spec 2026-10-08 addendum 3). The Engine manifest path never
    /// reads it on a vanilla source.</para></summary>
    public Dictionary<string, string>? WrittenBoard { get; set; }

    /// <summary>See <see cref="WrittenBoard"/>: item id -> <see cref="Season"/> as int.</summary>
    public Dictionary<string, int>? WrittenBoardSeasonPins { get; set; }

    /// <summary>The input each flavored slot of <see cref="WrittenBoard"/> names:
    /// <c>"bundleIndex:slotIndex" -> qualified item id</c>, so a Dried Fruit slot asks for dried
    /// APPLES rather than "any dried fruit" (plan 2026-09-21-flavored-bundle-slots).
    ///
    /// Stored rather than re-derived, for the same reason <see cref="WrittenBoard"/> is: a data
    /// mod that shifts the item pools would otherwise change which fruit a slot names underneath
    /// a run in progress.
    ///
    /// Null on every board written before 0.18.33, and that is what keeps this off boards already
    /// in flight. Their stacks were rolled for "any dried fruit" off the machine's throughput, and
    /// pinning a fruit onto one of those would turn 18 Dried Fruit into 90 apples. A null map
    /// means no flavors, and those slots keep the "Any Dried Fruit" label from 0.18.32.</summary>
    public Dictionary<string, string>? WrittenBoardFlavors { get; set; }

    /// <summary>How many times in a row the player has held the board at a Fail night. Drives
    /// the hold price (first hold free). Reset to 0 whenever they let the board reshuffle.</summary>
    public int ConsecutiveHolds { get; set; }

    /// <summary>True between the Fail-night hold choice and the reset that consumes it, so
    /// PerformReset can tell "player chose" from "reset arrived some other way" (console
    /// tly_reset, post-win new loop), which must reshuffle. Cleared by PerformReset.</summary>
    public bool HoldChoiceMadeForReset { get; set; }

    /// <summary>Banishes bought at a shrine for the NEXT board (<see cref="BanishRules"/>). Only a
    /// loop boundary adds to it; the reset that builds the next board empties it, honouring each
    /// banish or refunding it.</summary>
    public List<BanishPick> PendingBanishes { get; set; } = new();

    /// <summary>The banishes the CURRENT board was built under. A generation input, like the seed:
    /// the load-time re-derivation and a held board pass these, so they rebuild the same board.
    /// Replaced at every reset that builds a new board, which is how a banish expires after its loop.</summary>
    public List<BanishPick> BoardBanishes { get; set; } = new();

    /// <summary>The dishes whose cooking recipes were banked in the Cookbook when the CURRENT board
    /// was built (dish ids, mapped from <see cref="CookbookRecipes"/>). A generation input like
    /// <see cref="BoardBanishes"/>: a Sneak-Peek-only dish may be asked on an Easy or Normal board
    /// only when it is here (<see cref="SneakPeekDishes"/>). Stamped only where a new board is
    /// built, so a held board and every reproduction of it read the same set. Empty on saves from
    /// before 1.2.16.</summary>
    public List<string> BoardBankedDishes { get; set; } = new();

    /// <summary>Banishes ever honoured. Sets the step on <see cref="BanishLadder"/>.</summary>
    public int BanishesHonoured { get; set; }

    /// <summary>Banishes refunded at the last reset, shown once on the next morning. Null when none.</summary>
    public List<BanishPick>? BanishRefundNotice { get; set; }

    /// <summary>Randomizer "Random bundle rewards" as it stood when the CURRENT board was built.
    /// Stamped from live config only where a new board is built (a reset that does not hold the
    /// board, and the fresh-run Engine board); a held board keeps its stamp. Every reproduction
    /// of the board (reload re-derivation, tly_genbundles) reads this, never live config, so a
    /// GMCM change applies at the next new board. False on saves from before the option.</summary>
    public bool RandomBundleRewardsBoard { get; set; }

    // Season pity (removed 2026-09-24) kept SeasonFailCounts, LastFailSeason, BoardTrimSeason,
    // BoardTrimSteps, ConsecutivePityUses, BoardEaseSeason and BoardEaseSteps here. Old saves
    // still carry those keys; SMAPI's JSON reader skips members the type no longer has, so they
    // load cleanly and any ease or trim they recorded simply stops applying.

    /// <summary>The loop number to seed bundle generation with: <see cref="BundleSeedLoop"/>
    /// when set, else <see cref="CompletedResets"/>. Both the reset-time generation and the
    /// load-time manifest re-check MUST use this, or a held board is flagged stale on reload.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int EffectiveBundleSeedLoop => BundleSeedLoop >= 0 ? BundleSeedLoop : CompletedResets;

    /// <summary>The difficulty profile this loop runs under, stamped from the live config when
    /// the loop begins. Every consumer reads THIS, never <c>config.Difficulty</c>, which is what
    /// makes a GMCM change apply at the next reset rather than mid-season.
    ///
    /// RESOLVED VALUES are stamped rather than the steps: a reload has to reproduce the reset
    /// exactly, and stamping steps would let a future release that retunes what "Hard" means silently change
    /// an in-flight run's economy.
    ///
    /// Null on a save from before difficulty modifiers existed. See
    /// <see cref="EffectiveDifficulty"/> for the fallback, which is all-Normal and therefore
    /// identical to that save's previous behaviour. Spec 2026-08-26.</summary>
    public DifficultyProfile? Difficulty { get; set; }

    /// <summary>The profile in force for ECONOMY reads (JP, prices, cart, holds): the stamp when
    /// present, otherwise resolved live from config so a player who has never reset still gets the
    /// setting he just chose.</summary>
    public DifficultyProfile EffectiveDifficulty(GameplayConfig config)
        => Difficulty ?? DifficultyResolver.Resolve(config.Difficulty, config);

    /// <summary>The profile that produced the board currently ON DISK, for re-deriving it at load.
    ///
    /// Deliberately NOT <see cref="EffectiveDifficulty"/>: that falls back to LIVE config, and a
    /// save with no stamp is one whose board was generated before difficulty modifiers existed, so
    /// it was necessarily all-Normal. Re-deriving such a board against a config the player has
    /// since changed produces a different board, the manifest check fails, and a perfectly healthy
    /// engine save is demoted to the legacy read-and-classify path (verified in game 2026-08-27).
    ///
    /// Same principle the EnableNonObjectDonations retry already encodes: the board on disk was
    /// composed with the old value and stays valid until the next reset regenerates it.</summary>
    public DifficultyProfile BoardDifficulty(GameplayConfig config)
        => Difficulty ?? DifficultyProfile.Normal(config);

    /// <summary>Which board this save runs under — <see cref="BundleSourceNames.Engine"/> (TLY
    /// writes its own board every loop) or <see cref="BundleSourceNames.Vanilla"/> (keep the
    /// game's Standard/Remixed or another bundle mod's board, regenerated the same way on every
    /// reset). Stamped from the Advanced Options choice on the new-game load and re-stamped from
    /// <see cref="ChosenBundleSource"/> at every reset; SaveLoaded reads THIS, so a change of
    /// choice only takes effect at the next reset (spec 2026-08-21).</summary>
    public string BundleSource { get; set; } = BundleSourceNames.Engine;

    /// <summary>The player's board choice for THIS save (Engine / Normal / Remixed), applied at
    /// its next reset. Set by the new-game Advanced Options dropdown and by the in-game settings
    /// menu. Null on saves from before 0.18.80, which keep the board they run under (see
    /// <see cref="BundleSourceNames.ForSave"/>). Kept per save because the config is shared by
    /// every save.</summary>
    public string? ChosenBundleSource { get; set; }

    /// <summary>The player's vanilla Standard/Remixed choice ("Default" / "Remixed") — what
    /// <c>Game1.bundleType</c> must be set to before <c>loadForNewGame</c> on a Vanilla-mode
    /// reset. Vanilla never persists it (Nexus bug 1108030). Null until captured (new game) or
    /// inferred from the live board against the Data/Bundles asset.</summary>
    public string? VanillaBundleType { get; set; }

    /// <summary>"Allow mod items in custom bundles" for THIS save, applied at its next reset (see
    /// <see cref="CustomBoardModItems"/>). Written on the new-game load from the config default;
    /// null only on saves from before the option, which read it as on.</summary>
    public bool? AllowModItemsInCustomBundles { get; set; }

    /// <summary>Whether the TLY Custom board on disk was generated with other mods' items allowed.
    /// Stamped with <see cref="WrittenBoard"/>; load-time re-derivation reads this, never the live
    /// choice, so toggling the option mid-loop leaves the current board valid. Null on boards
    /// written before the option.</summary>
    public bool? BoardAllowsModItems { get; set; }

    /// <summary>The save's choice, a missing value read as an existing save (on).</summary>
    public bool ModItemsChosen() => CustomBoardModItems.Chosen(AllowModItemsInCustomBundles);

    /// <summary>The value the board on disk was built with (see <see cref="BoardAllowsModItems"/>).</summary>
    public bool ModItemsOnBoard() => CustomBoardModItems.OnBoard(BoardAllowsModItems, AllowModItemsInCustomBundles);

    /// <summary>
    /// True once the player has chosen "Keep playing" after winning the loop (CC restored on
    /// Winter 28). Set inside the post-win JP-spend → choice flow; when true, the Winter 28
    /// Win evaluation skips the JP-spend popup AND the choice dialog so the player can play
    /// indefinitely without being asked again. Manual <c>tly_reset</c> still works.
    /// 2026-05-29 spec: continue-after-victory mode.
    /// </summary>
    public bool VictoryAcknowledged { get; set; }

    /// <summary>Year One Ending: the staged ending event has played once on this save. A later win
    /// skips the event and goes straight to the shrine and the choice.</summary>
    public bool EndingSeen { get; set; }

    /// <summary>Junimo scenes that have played at least once on this save: the season turns
    /// (SeasonTurn.SeenName values) and the rewind (Rewind.RewindSkipRule.SeenName). A seen scene is
    /// skippable next time.</summary>
    public HashSet<string> SeasonTurnsSeen { get; set; } = new();

    /// <summary>Strike scenes (DarknessEvent names) that have ever played on this save. A seen scene
    /// can be skipped (spec 2026-09-21).</summary>
    public HashSet<string> StrikeScenesSeen { get; set; } = new();

    /// <summary>Morris's offer scene has played at least once on this save, so it is skippable.</summary>
    public bool JojaOfferEverSeen { get; set; }

    /// <summary>The loop (RunState.RunNumber) Morris and the player parted ways in: a No at his
    /// counter or the fourth unanswered letter. 0 = never. Permanent: no reset clears it.</summary>
    public int JojaRejectedLoop { get; set; }

    /// <summary>The rejection came from the fourth "make a decision" letter, not a No at Morris's
    /// counter. False on a save rejected before this was recorded, which counts as in person.</summary>
    public bool JojaRejectedByLetter { get; set; }

    /// <summary>Morris has said his once-only line after a rejection by letter ("You must not have
    /// read my letter").</summary>
    public bool JojaLetterRefusalShown { get; set; }

    /// <summary>Unused since 2026-09-21 (the first-strike letters were replaced by the overnight
    /// scenes). Kept so a save written before then still loads.</summary>
    public HashSet<string> SabotageLettersSent { get; set; } = new();

    /// <summary>This save has already reached a Winter (spec 2026-09-15 Part B, 2.6): the first
    /// Winter a save reaches has its guaranteed tamper on Winter 1, every later Winter on a random
    /// night of week 1. Set the first time a Winter night of day 7 or later runs, or the moment the
    /// guaranteed tamper lands, whichever comes first, so a first Winter that never found a fair
    /// target still counts as reached. Per save, never reset by a loop.</summary>
    public bool FirstWinterTamperSeen { get; set; }

    /// <summary>Year One Ending: the player chose Keep playing on this version or later. Spring 1 of
    /// year 2 shows the "Year 2 is coming" wall until <see cref="Year2Started"/> is set by the Year 2
    /// update. Cleared, with VictoryAcknowledged, when the wall's Loop again runs.</summary>
    public bool Year2WallArmed { get; set; }

    /// <summary>Folder name of this farm's clear save: the won run as it stood before the player chose to
    /// loop again or keep playing, which Year 2 starts from. Empty until a win. Made once, never replaced.</summary>
    public string ClearSaveName { get; set; } = "";

    /// <summary>The player has won, has a clear save, and chose to loop on: the After the Win powers
    /// are for sale (<see cref="AfterWinPowers.TryUnlock"/>).</summary>
    public bool LoopedAfterWin { get; set; }

    /// <summary>After the Win powers the player owns but has switched off.</summary>
    public HashSet<string> SwitchedOffPowers { get; set; } = new();

    /// <summary>The clear save this farm was begun from, on a Year 2 farm. Empty on every other farm.</summary>
    public string YearTwoOrigin { get; set; } = "";

    /// <summary>The last Year 2 rewind this farm went through. A save that holds a rewind's id has arrived.</summary>
    public string YearTwoRewindId { get; set; } = "";

    /// <summary>The farm is in Year 2.</summary>
    public bool Year2Started { get; set; }

    /// <summary>Year 2: the ways in the farm already had on its first morning (<see cref="YearTwo.WayKeeps"/>).</summary>
    public List<string> WaysAtStart { get; set; } = new();

    /// <summary>Year 2 was won last night, or the farm waits at the notice that Year 3 is coming.</summary>
    public bool Year2Won { get; set; }

    /// <summary>The copy of the won Year 2 that Year 3 will begin from. Empty until there is one.</summary>
    public string YearTwoClearSaveName { get; set; } = "";

    /// <summary>Year 2: walnut puzzles solved in any loop, by the game's names for their walnuts.</summary>
    public List<string> PuzzlesSolved { get; set; } = new();

    /// <summary>Year 2: the walnuts kept parrot jobs took. They are not there to find in any later loop.</summary>
    public List<YearTwo.WalnutFind> WalnutsTaken { get; set; } = new();

    /// <summary>Year 2: what each kept parrot job took, by its row in the shop.</summary>
    public Dictionary<string, int> WalnutsKept { get; set; } = new();

    /// <summary>Year 2: the parts of a season the story has explained, on this loop or an earlier one.
    /// The others show as ???.</summary>
    public List<YearTwo.GatePart> KnownSeasonParts { get; set; } = new();

    /// <summary>
    /// True once the player has completed the day-1 Lewis-porch + CC-Junimo intro cutscene
    /// (or skipped it via Esc). Set by <c>IntroEventInjector</c> in <c>OnSaving</c> whenever
    /// the per-run mail flag <c>tly_intro_cc_seen</c> is present, then suppresses the intro
    /// on every subsequent loop reset via the <c>tly_intro_done</c> mail flag injected on
    /// save load. 2026-05-29 spec: v1.1 narrative tier — see TODO.md "Co-opted day-1 intro
    /// cutscene" entry for the full beat list.
    /// </summary>
    public bool HasSeenIntro { get; set; }

    /// <summary>Legacy single-pet snapshot (pre 0.13.0). Migrated into <see cref="PetStates"/>
    /// by PetCarryover.MigrateLegacy; null afterwards.</summary>
    public PetSnapshot? PetState { get; set; }

    /// <summary>Every pet on the farm at the last snapshot (keep_pet, 0.13.0: Nexus 1122901,
    /// a second pet bought from Marnie was the only one kept).</summary>
    public List<PetSnapshot> PetStates { get; set; } = new();

    /// <summary>
    /// Snapshot of the player's stable + horse (tile, name, hat) captured before a loop reset and
    /// restored after, when the <c>early_horse</c> ("Keep Horse") upgrade is owned. Null when the
    /// upgrade isn't owned or no stable has been built yet — the upgrade is pure carry-over (no
    /// auto-build), so the stable is only ever placed where the player built it.
    /// </summary>
    public HorseSnapshot? HorseState { get; set; }

    /// <summary>
    /// Last-known tile per kept-building family ("coop"/"barn"/"silo"), refreshed from the live
    /// farm before every loop reset. The reset rebuilds each kept building at its family's spot
    /// (footprint force-cleared) so player placement survives loops; entries persist even when
    /// the building is missing at snapshot time (demolished mid-run), remembering the last run
    /// that had one. Empty for fresh metas — the reset falls back to fixed default tiles.
    /// </summary>
    public Dictionary<string, BuildingSpot> KeptBuildingSpots { get; set; } = new();

    /// <summary>
    /// Quest ids the player has completed across all runs in this playthrough. Backs the
    /// quest:&lt;id&gt; meta-requirement namespace. Producer is part of a later plan; declared
    /// here so future plans don't have to touch the state class.
    /// </summary>
    public List<string> CompletedQuestsEver { get; set; } = new();

    /// <summary>
    /// Mail flags the player has ever received across all runs in this playthrough. Backs
    /// the mail:&lt;flag&gt; meta-requirement namespace. Producer is part of a later plan.
    /// </summary>
    public List<string> MailFlagsEverReceived { get; set; } = new();

    /// <summary>
    /// Every vanilla event id the player has ever seen across all runs in this playthrough.
    /// Producer is <c>ModEntry.OnSaving</c> (merges <c>Farmer.eventsSeen</c> in). On reset,
    /// <c>FarmerReset</c> re-seeds <c>Farmer.eventsSeen</c> from this set (minus the replayable
    /// ids in <see cref="EventGatingTables"/>) instead of clearing it, so a scene the player has
    /// already watched never replays on a later loop (event-gating Phase 1).
    /// </summary>
    public List<string> SeenEventsEver { get; set; } = new();

    /// <summary>Deja-vu dialogue (spec 2026-08-27): cumulative interaction points per villager
    /// (internal name) across EVERY loop. Talk +1, gift +3, heart event +10, rolled up nightly by
    /// FamiliarityRollup. Hearts themselves still reset; this is the only thing that remembers.</summary>
    public Dictionary<string, int> VillagerFamiliarity { get; set; } = new();

    /// <summary>Heart keeps: the most hearts ever reached with each villager (internal name), on any
    /// loop. A heart keep opens up to this. Raised by <see cref="HeartKeeps.Record"/>, never lowered.</summary>
    public Dictionary<string, int> MostHearts { get; set; } = new();

    /// <summary>Year One Ending: per-villager counts behind the score (talks, gifts, birthday gifts,
    /// heart events, and the loops each happened in). Feeds the ending's assembled line.</summary>
    public Dictionary<string, VillagerMemory> VillagerMemory { get; set; } = new();

    /// <summary>Festival memories (deja-vu phase 2, spec 2026-10-09): the latest record of each
    /// festival from earlier loops, by festival id. Merged from RunState.FestivalLog at every rewind
    /// (FestivalMemoryStore.Commit); a skipped festival keeps its older record.</summary>
    public Dictionary<string, FestivalMemory> FestivalMemories { get; set; } = new();

    /// <summary>Every Flower Dance partner from every earlier loop, oldest first, one per loop. Never
    /// pruned, so the first loop's partner can still remember the dance in loop five.</summary>
    public List<BondMemory> DancePartners { get; set; } = new();

    /// <summary>Every Winter Star secret friend (the villager the player gave to) from every earlier
    /// loop, with the gift and how it went over. Oldest first, never pruned.</summary>
    public List<BondMemory> WinterStarRecipients { get; set; } = new();

    /// <summary>
    /// Cooking recipe IDs banked in the Cookbook across runs. Keys match
    /// <c>Farmer.cookingRecipes</c> dictionary keys (vanilla recipe id strings, e.g. "Fried_Egg").
    /// On reset, every entry is re-granted to <c>Farmer.cookingRecipes[id] = 0</c>
    /// (the vanilla "learned but never cooked" marker). Slot count is controlled by
    /// which Cookbook I/II/III upgrades the player owns.
    /// </summary>
    public List<string> CookbookRecipes { get; set; } = new();

    /// <summary>
    /// Crafting recipe IDs banked in the Craftbook across runs. Keys match
    /// <c>Farmer.craftingRecipes</c> dictionary keys (vanilla recipe id strings, e.g. "Wood Fence").
    /// On reset, every entry is re-granted to <c>Farmer.craftingRecipes[id] = 0</c>.
    /// </summary>
    public List<string> CraftbookRecipes { get; set; } = new();

    /// <summary>
    /// Animals registered in the Herd Book, one per slot, sorted by slot (spec 2026-09-25). Each is
    /// refreshed from its live animal just before a reset and rebuilt, hearts included, right after
    /// the starting animals. An entry whose animal or building is missing stays for next time.
    /// </summary>
    public List<HerdEntry> HerdBook { get; set; } = new();

    /// <summary>
    /// String IDs of indicator bubbles the player has already dismissed. Prevents the ?/!
    /// bubble from re-appearing after a reset. Values are "tly.cookbook", "tly.craftbook",
    /// and "tly.fireplace". Using <see cref="HashSet{T}"/> so duplicate dismissals are
    /// idempotent; the JSON serializer preserves this as a unique array.
    /// </summary>
    public HashSet<string> DismissedIndicators { get; set; } = new();

    /// <summary>
    /// Items banked in the Junimo Stash across runs. Serialized as part of MetaState
    /// on the game's Saving event (never eagerly). Restored into the world chest on
    /// every reset by <c>JunimoStashService.PopulateFromMeta</c>.
    /// </summary>
    public List<StashItemRecord> StashItems { get; set; } = new();

    /// <summary>Items the last rewind dropped on the ground, kept until the first night so a quit
    /// before picking them up does not lose them (see <see cref="ResetGroundDrops"/>).</summary>
    public List<PendingGroundDrop> PendingResetDrops { get; set; } = new();

    /// <summary>
    /// Current slot capacity of the Junimo Stash. Every save gets 4 slots from day 1
    /// (the Junimos bring the chest with them); each owned stash_N upgrade adds 4 more.
    /// stash_1 to stash_5 → 8 / 12 / 16 / 20 / 24 slots total.
    /// </summary>
    public int StashSlotCount => 4 + HighestKeptTier("stash_", UpgradeCatalog.StashMaxTier) * 4;

    public bool HasUpgrade(string id) => OwnedUpgrades.Contains(id);

    /// <summary>
    /// Return the highest integer N such that an upgrade with id "<paramref name="prefix"/>{N}"
    /// is owned, where 1 ≤ N ≤ <paramref name="maxTier"/>. Returns 0 if none in range are
    /// owned. Used by the reset baseline builder to find the highest "keep" tier the player
    /// has banked for a given tool/skill/floor chain — the cap-not-grant model.
    /// </summary>
    public int HighestKeptTier(string prefix, int maxTier)
    {
        int best = 0;
        foreach (string id in OwnedUpgrades)
        {
            if (!id.StartsWith(prefix, StringComparison.Ordinal))
                continue;
            string suffix = id.Substring(prefix.Length);
            if (!int.TryParse(suffix, out int n))
                continue;
            if (n < 1 || n > maxTier)
                continue;
            if (n > best)
                best = n;
        }
        return best;
    }

    /// <summary>
    /// Evaluate a meta-requirement string against current banked state. Format is "ns:value".
    /// Recognised namespaces:
    /// <list type="bullet">
    ///   <item><term>species:&lt;name&gt;</term><description>Animal species ever owned (case-insensitive). Vanilla Stardew is inconsistent about casing in Data/FarmAnimals vs FarmAnimal.type.</description></item>
    ///   <item><term>upgrade:&lt;id&gt;</term><description>Permanently purchased upgrade id (case-sensitive; our own lowercase ids).</description></item>
    ///   <item><term>upgrades:&lt;id1&gt;,&lt;id2&gt;,...</term><description>Comma-separated upgrade ids, ALL must be owned (conjunction).</description></item>
    ///   <item><term>quest:&lt;id&gt;</term><description>Quest id ever completed across all runs (case-sensitive; vanilla quest ids are lowercase by convention).</description></item>
    ///   <item><term>mail:&lt;flag&gt;</term><description>Mail flag ever received across all runs (case-insensitive). Vanilla CC code uses mixed casing for mail flags.</description></item>
    ///   <item><term>season:&lt;n&gt;</term><description>True when CompletedResets &gt;= n. "season" here means run-number / number of completed resets, NOT the in-game calendar season (Spring/Summer/Fall/Winter).</description></item>
    /// </list>
    /// Unknown namespaces return false (default-deny) so future-added namespaces remain
    /// forward-compatible with older code paths.
    /// </summary>
    public bool MeetsMetaRequirement(string? requirement)
    {
        if (string.IsNullOrEmpty(requirement))
            return true;
        int colon = requirement.IndexOf(':');
        if (colon <= 0)
            return false;
        string ns = requirement.Substring(0, colon);
        string value = requirement.Substring(colon + 1);
        return ns switch
        {
            // Normalized on both sides so a save that recorded "White Chicken" (the old
            // ApplyStartingAnimals) still opens species:Chicken (spec 2026-09-25).
            "species" => AnimalSpeciesEverOwned.Any(owned => AnimalSpecies.Matches(owned, value)),
            "upgrade" => OwnedUpgrades.Contains(value, StringComparer.Ordinal),
            // "upgrades" = conjunction: EVERY comma-separated id must be owned. Added for the
            // retired xp_mult_all capstone (spec 2026-07-14 economy Change 3).
            "upgrades" => value.Length > 0 && value
                .Split(',')
                .All(id => OwnedUpgrades.Contains(id.Trim(), StringComparer.Ordinal)),
            "quest"   => CompletedQuestsEver.Contains(value, StringComparer.Ordinal),
            "mail"    => MailFlagsEverReceived.Contains(value, StringComparer.OrdinalIgnoreCase),
            // "season" = run number (CompletedResets), NOT the in-game calendar season.
            "won"     => value == "looped" && LoopedAfterWin,
            "season"  => int.TryParse(value, out int threshold) && CompletedResets >= threshold,
            _ => false
        };
    }
}
