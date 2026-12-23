using System.Collections.Generic;

namespace TheLongestYear.Core;

/// <summary>
/// Mutable per-run progress for one loop attempt. Persisted as per-save data and committed only with
/// the game's own save (see MetaStore) so it cannot be save-scummed. Lists (not sets) keep JSON
/// round-tripping simple; membership helpers enforce uniqueness.
/// </summary>
public sealed partial class RunState
{
    /// <summary>Per-run RNG seed (used by SelectionService + BonusItemSampler).
    /// Stored so reload reproduces this week's offer and bonus samples.</summary>
    public int Seed { get; set; }

    /// <summary>1-based attempt counter (loop number), for logging and the narrative layer.</summary>
    public int RunNumber { get; set; } = 1;

    public Season Season { get; set; } = Season.Spring;

    public int DayOfMonth { get; set; } = 1;

    /// <summary>The day-28 outcome the gate queued tonight and the morning has not resolved yet
    /// (Junimo scene, then rewind / next season / win screen). Persisted because the night save
    /// already writes the NEXT month's date: a quit before the scene resolves must replay it on
    /// load, not roll the run into a season the player never earned (Nexus report gmastern1,
    /// 2026-09-12). Cleared when the scene ends.</summary>
    public Day28.Day28Branch PendingDay28 { get; set; } = Day28.Day28Branch.None;

    /// <summary>A voluntary restart already ran its menus (bundle hold, upgrade menu, books)
    /// before the night, so the morning only runs the reset (Jeff, 2026-09-29: Ben saw the payout,
    /// a level-up and "Spring 6" before being asked about his bundles). Persisted with
    /// <see cref="PendingDay28"/> so a quit after the night save still resets without re-asking.</summary>
    public bool RestartMenusDone { get; set; }

    /// <summary>The season-turn porch scene owed to the farmer's next arrival on the Farm
    /// (<see cref="SeasonTurnArrival"/>, Jeff 2026-10-08): the kind's name, empty when none. Set on
    /// the Continue morning, cleared when the scene starts. Persisted so a day spent without
    /// stepping on the Farm still owes it.</summary>
    public string PendingSeasonTurn { get; set; } = "";

    /// <summary>True when a load should run the month rollover itself: the calendar moved on
    /// since the run-state was saved AND no day-28 outcome is waiting to decide what happens
    /// instead. A pending Fail rewinds rather than advances, so it must never roll over.</summary>
    public bool OwesMonthRolloverOnLoad(Season calendarSeason)
        => PendingDay28 == Day28.Day28Branch.None && calendarSeason != Season;

    /// <summary>
    /// LEGACY (pre-slot ledger, 2026-08-29): the old id-only donation ledger. Kept ONLY so saves
    /// from older versions deserialize. Never read and never written by current code; cleared on
    /// <see cref="BeginNewRun"/>. The ledger is <see cref="DonatedSlots"/>.
    /// </summary>
    public List<string> DonatedItemIds { get; set; } = new();

    /// <summary>The run's donation ledger: every Community Center slot the board shows filled, one
    /// entry per slot (spec 2026-08-29-per-slot-ledger). Mirrored from the board by
    /// ItemDonationSync on load, before the Season Goals page and before the day-end gate, and kept
    /// current in between by the live DonationObserver.</summary>
    public List<DonatedSlot> DonatedSlots { get; set; } = new();

    /// <summary>
    /// LEGACY (pre-slot redesign, 2026-07-09): the old id-only weekly bonus sample. Kept ONLY so
    /// mid-week saves from older versions deserialize and RunController can detect + migrate them
    /// (non-empty here + empty CurrentWeekBonusSlots → one-time re-sample). Never populated by
    /// current code — only cleared.
    /// </summary>
    public List<string> CurrentWeekBonusItems { get; set; } = new();

    /// <summary>
    /// The active week's sampled goal slots. Populated at selection time by
    /// RunController.PopulateBonusSlotsForCurrentSelection; a goal ticks when its exact CC slot
    /// flips complete (live state is the source of truth). Completing a sampled slot earns the
    /// 1.5× SelectionBonusMultiplier. Cleared on Select/BeginNewMonth/BeginNewRun.
    /// </summary>
    public List<BonusSlot> CurrentWeekBonusSlots { get; set; } = new();

    /// <summary>The week-of-year whose goal lines the theme week discount lowered on the board
    /// (-1 = none). <see cref="CurrentSelection"/> outlives its week, so this is what tells the
    /// day start, after a save and reload too, that last week's lines are owed their full ask
    /// back. Spec 2026-09-29-theme-week-discount.</summary>
    public int DiscountWeek { get; set; } = -1;

    /// <summary>Themes already selected this month (cleared each month): four picks from the
    /// eight themes, so at least four are never selected in a given month.</summary>
    public List<Theme> SelectedThemesThisMonth { get; set; } = new();

    /// <summary>The theme selected this week, whose bonus/liability are active. Null between weeks.</summary>
    public Theme? CurrentSelection { get; set; }

    /// <summary>
    /// Pre-pick for the FIRST week of the upcoming month, set on day 28's Sunday-night planning
    /// hub. <see cref="BeginNewMonth"/> consumes this (if present) to seed the new month's
    /// <see cref="CurrentSelection"/> so the day-28 pick survives the cross-season boundary.
    /// Null on a fresh run / after consumption.
    /// </summary>
    public Theme? NextMonthSelection { get; set; }

    /// <summary>Set when this week's offer was one card carrying two themes' goals
    /// (<see cref="DistinctOffer"/>): the second theme, whose lines joined
    /// <see cref="CurrentSelection"/>'s list. Null on every other week. The caller sets it right
    /// after <see cref="Select"/>.</summary>
    public Theme? MergedGoalTheme { get; set; }

    /// <summary><see cref="MergedGoalTheme"/> of the day-28 pre-pick card, carried over when
    /// <see cref="BeginNewMonth"/> applies the pre-pick.</summary>
    public Theme? NextMonthMergedGoalTheme { get; set; }

    /// <summary>The drawback paired with <see cref="CurrentSelection"/> this week (randomizer
    /// pairings). Null means the theme's own drawback (old saves, pairings off). The caller sets
    /// it right after <see cref="Select"/>.</summary>
    public string? CurrentLiabilityId { get; set; }

    /// <summary>The randomizer multiplier on this week's goal JP (the weekly bonus shares and the
    /// goal-slot donation bonus), stored at selection so payment never recomputes it. 1.0 for old
    /// saves, pairings that predate it, and every pick made off the hub cards.</summary>
    public double CurrentGoalMultiplier { get; set; } = 1.0;

    /// <summary>The goal multiplier of the day-28 pre-pick card, carried into
    /// <see cref="CurrentGoalMultiplier"/> when <see cref="BeginNewMonth"/> applies the pre-pick.</summary>
    public double NextMonthGoalMultiplier { get; set; } = 1.0;

    /// <summary>The week-of-year for which the planning hub last presented an offer (-1 = never).
    /// Used so a re-trigger mid-week is a no-op — the hub only opens once per target week.</summary>
    public int OfferPresentedWeek { get; set; } = -1;

    /// <summary>The offer week the hub's re-roll state below belongs to (-1 = none). For the
    /// day-28 pre-pick hub this is next month's week 1. State for any other week is stale and
    /// ignored (Nijah, Nexus 2026-09-28: a re-roll is kept for the week when the hub closes).</summary>
    public int RerollWeek { get; set; } = -1;

    /// <summary>The week <see cref="RandomizerSnapshot"/> was taken for; -1 when none.</summary>
    public int RandomizerWeek { get; set; } = -1;

    /// <summary>Wildcard days: the week (of year) whose day is in <see cref="WildcardDay"/>; -1 = none.</summary>
    public int WildcardWeek { get; set; } = -1;

    /// <summary>Wildcard days: this week's wildcard day-of-month; 0 = none.</summary>
    public int WildcardDay { get; set; }

    /// <summary>Wildcard days: the twist, set when the day is revealed; null until then.</summary>
    public string? WildcardTwist { get; set; }

    /// <summary>Wildcard days: the day-of-month the twist was revealed, so a reload re-applies it.</summary>
    public int WildcardTwistDay { get; set; }

    /// <summary>Wildcard days: set at the end of an extra_growth day so tonight's crop pass adds its
    /// tick (the overnight hooks already see tomorrow's date); cleared the next morning.</summary>
    public bool WildcardGrowthNight { get; set; }

    /// <summary>Wildcard days: the snow day or night event whose overnight half runs tonight, set
    /// at DayEnding of that day (<see cref="WildcardDays.NightTwistTonight"/>); cleared the next morning.</summary>
    public string? WildcardNightTwist { get; set; }

    /// <summary>Random Cart Days: the week (of year) whose rolled days are in <see cref="CartDays"/>; -1 = none.</summary>
    public int CartDaysWeek { get; set; } = -1;

    /// <summary>Random Cart Days: this week's rolled cart days (day-of-month), stored the first time they are asked for.</summary>
    public List<int> CartDays { get; set; } = new();

    /// <summary>Random Cart Days with Ridgeside Village: where the cart stands on each day of
    /// <see cref="CartDays"/>, in the same order (<see cref="CartSchedule.ForestPlace"/> or
    /// <see cref="CartSchedule.HikeTrailPlace"/>). Empty when no place was rolled: every day is the Forest's.</summary>
    public List<int> CartPlaces { get; set; } = new();

    /// <summary>The Randomizer settings as they stood when this week's offer was first shown.</summary>
    public RandomizerSettings? RandomizerSnapshot { get; set; }

    /// <summary>This week's Randomizer settings. The first call in a week stores a copy of
    /// <paramref name="live"/>; later calls that week return the copy, so a setting changed mid-week
    /// waits for the next weekly offer.</summary>
    public RandomizerSettings RandomizerFor(int weekOfYear, RandomizerSettings live)
    {
        if (RandomizerWeek == weekOfYear && RandomizerSnapshot != null) return RandomizerSnapshot;
        RandomizerWeek = weekOfYear;
        RandomizerSnapshot = (live ?? new RandomizerSettings()).Clone();
        return RandomizerSnapshot;
    }

    /// <summary>On load: a save made mid-week before the Randomizer existed has no snapshot for a
    /// week whose offer was already shown (or whose theme is already picked), so the first read
    /// would take whatever the live config says now. That week ran with everything off, so store
    /// an all-off snapshot for it. True when the snapshot was stored (final review M1).</summary>
    public bool SnapshotOffIfWeekAlreadyOffered()
    {
        int week = WeekOfYear;
        if (RandomizerWeek == week && RandomizerSnapshot != null) return false;
        bool offered = OfferPresentedWeek == week;
        bool pickedThisWeek = CurrentSelection.HasValue && DiscountWeek == week;
        if (!offered && !pickedThisWeek) return false;
        RandomizerWeek = week;
        RandomizerSnapshot = new RandomizerSettings();
        return true;
    }

    /// <summary>Pair keys (<see cref="RerollCycle.PairKey"/>) shown on the hub during
    /// <see cref="RerollWeek"/>, the first offer included.</summary>
    public List<string> RerollSeenPairs { get; set; } = new();

    /// <summary>The re-rolled offer on the hub for <see cref="RerollWeek"/>, shown again when the
    /// hub reopens that week.</summary>
    public List<Theme> RerolledOffer { get; set; } = new();

    /// <summary>How many re-rolls were made during <see cref="RerollWeek"/> (seeds the next one).</summary>
    public int RerollCount { get; set; }

    /// <summary>Store a re-rolled offer for <paramref name="week"/>. Seen pairs are kept by the caller.</summary>
    public void RecordReroll(int week, IEnumerable<Theme> offer, int count)
    {
        RerollWeek = week;
        RerolledOffer = new List<Theme>(offer ?? System.Array.Empty<Theme>());
        RerollCount = count;
    }

    /// <summary>The stored re-rolled offer for <paramref name="week"/>, or null when there is none,
    /// it belongs to another week, or it holds a theme in <paramref name="excluded"/> (picked since).</summary>
    public IReadOnlyList<Theme>? RerolledOfferFor(int week, IEnumerable<Theme>? excluded = null)
    {
        if (RerollWeek != week || RerolledOffer == null || RerolledOffer.Count == 0) return null;
        if (excluded != null)
            foreach (Theme t in excluded)
                if (RerolledOffer.Contains(t)) return null;
        return RerolledOffer;
    }

    /// <summary>Drop the hub's re-roll state (a pick, a new month, a new loop).</summary>
    public void ClearReroll()
    {
        RerollWeek = -1;
        (RerollSeenPairs ??= new()).Clear();
        (RerolledOffer ??= new()).Clear();
        RerollCount = 0;
    }

    /// <summary>Bundle indices whose completion JP bonus has already been awarded this run.</summary>
    public List<int> AwardedBundleCompletions { get; set; } = new();

    /// <summary>Room/area numbers whose completion JP bonus has already been awarded this run.</summary>
    public List<int> AwardedRoomCompletions { get; set; } = new();

    /// <summary>Deja-vu dialogue: villagers who already said their line this loop (one each).</summary>
    public List<string> DejaVuShownTo { get; set; } = new();

    /// <summary>Deja-vu dialogue: days-played stamp of the last line anywhere in town (-1 = none).</summary>
    public int DejaVuLastDay { get; set; } = -1;

    /// <summary>Festival memories (deja-vu phase 2): what the player did at each festival THIS loop,
    /// by festival id. Merged into MetaState.FestivalMemories at the rewind and never read as a memory
    /// before then, so a line is always about an earlier loop.</summary>
    public Dictionary<string, FestivalMemory> FestivalLog { get; set; } = new();

    /// <summary>Festival memories: festivals whose one memory for this loop has been heard.</summary>
    public List<string> FestivalMemoryHeard { get; set; } = new();

    /// <summary>Deja-vu rollup: Farmer.eventsSeen as of the last rollup, so tonight's new heart
    /// events can be counted by difference.</summary>
    public List<string> EventsSeenAtDayStart { get; set; } = new();

    /// <summary>
    /// Vault bundle indices paid this run (vanilla 1.6.15: 23=2500g, 24=5000g, 25=10000g, 26=25000g).
    /// Each season's gate requires the bundle of matching tier to be paid by day 28; missing it
    /// fails the run. Owning keep_bus_unlocked pays none of them.
    /// </summary>
    public List<int> VaultBundlesPaid { get; set; } = new();

    /// <summary>Deepest mine floor reached this run. Used by RunBaseline to cap the
    /// restored mine elevator floor on reset (cap-not-grant). Updated by
    /// PeakMineFloorTracker (mod-side) on Player.Warped into a MineShaft.</summary>
    public int PeakMineFloor { get; set; }

    /// <summary>Year 2: deepest Skull Cavern floor reached this loop.</summary>
    public int SkullFloor { get; set; }

    /// <summary>Year 2: the seasons whose site Joja was stopped at this loop.</summary>
    public List<Season> StoppedSites { get; set; } = new();

    /// <summary>Year 2: the day (Game1.Date.TotalDays) the island's mermaid was freed. -1 = not this loop.</summary>
    public int MermaidFreedDay { get; set; } = -1;

    /// <summary>Year 2: the seasons whose site was stopped the friendly way. Always in <see cref="StoppedSites"/> too.</summary>
    public List<Season> FriendlySites { get; set; } = new();

    /// <summary>Year 2: the seasons whose site Morris was met at, so its plan and both ways to stop it are known.</summary>
    public List<Season> RevealedSites { get; set; } = new();

    /// <summary>Year 2: how far Morris trusts the farmer. Never shown (<see cref="YearTwo.MorrisTrust"/>).</summary>
    public int MorrisTrust { get; set; }
    /// <summary>Year 2: the day (Game1.Date.TotalDays) of the last word with Morris.</summary>
    public int MorrisTalkedDay { get; set; } = -1;
    /// <summary>Year 2: the week <see cref="MorrisGifts"/> counts.</summary>
    public int MorrisGiftWeek { get; set; } = -1;
    public int MorrisGifts { get; set; }
    /// <summary>Year 2: the lines Morris only says once a loop that he has said.</summary>
    public List<string> MorrisSaid { get; set; } = new();

    /// <summary>Year 2: Mr. Qi's totem was handed over this loop.</summary>
    public bool QiTotemGiven { get; set; }

    /// <summary>Year 2: iridium nodes still standing in the deposit on Skull Cavern floor 100.</summary>
    public int DepositLeft { get; set; } = YearTwo.Sites.DepositNodes;

    /// <summary>Year 2: the parrot jobs whose walnuts are paid this loop, each with the supplies handed
    /// over so far by item id.</summary>
    public Dictionary<string, Dictionary<string, int>> ParrotSupplies { get; set; } = new();

    /// <summary>Year 2: what each of those jobs asked for when it was hired, by item id, and how many of those it takes.</summary>
    public Dictionary<string, Dictionary<string, int>> ParrotAsks { get; set; } = new();
    public Dictionary<string, int> ParrotTakes { get; set; } = new();

    /// <summary>Year 2: the walnuts each of those jobs cost.</summary>
    public Dictionary<string, int> ParrotWalnuts { get; set; } = new();

    /// <summary>Year 2: the teammates picked this loop, in order. The Wizard is always on the team and never listed.</summary>
    public List<string> Team { get; set; } = new();

    /// <summary>Year 2: the seasons the darkness already reached the team in.</summary>
    public List<Season> TeamHits { get; set; } = new();

    /// <summary>Year 2: who still has to come to the porch about a falling out. Empty for nobody.</summary>
    public string VisitOwed { get; set; } = "";

    /// <summary>Year 2: the last day of the year each of them keeps away from the farmer.</summary>
    public Dictionary<string, int> ApartUntil { get; set; } = new();

    /// <summary>Year 2: this week's goals, both cards' on a double week. Replaced by each pick.</summary>
    public List<YearTwo.WeekGoal> YearTwoGoals { get; set; } = new();

    /// <summary>Year 2: what each walnut source had given on the loop's first morning. Null = not looked yet.</summary>
    public Dictionary<string, int>? WalnutsAtStart { get; set; }

    /// <summary>Year 2: the walnuts found this loop, first to last.</summary>
    public List<YearTwo.WalnutFind> WalnutsFoundInOrder { get; set; } = new();

    /// <summary>Year 2: walnuts found that JP was already paid for. -1 = the loop has no starting point yet.</summary>
    public int WalnutsPaid { get; set; } = -1;

    /// <summary>Year 2: the most hearts with each villager that JP was already paid for this loop.</summary>
    public Dictionary<string, int> HeartsPaid { get; set; } = new();

    /// <summary>The day (Game1.Date.TotalDays) whose Traveling Cart selection is remembered in
    /// <see cref="CartStockIds"/>; -1 = none. Makes the cart cap per DAY: buying an item leaves
    /// a gap instead of pulling the next item up (Nexus post, lexihope, 2026-08-25).</summary>
    public int CartStockDay { get; set; } = -1;

    /// <summary>Qualified item ids the cart exposed first on <see cref="CartStockDay"/>.</summary>
    public List<string> CartStockIds { get; set; } = new();

    /// <summary>Festival whose main event (Egg Hunt, ice fishing, Flower Dance, grange judging) has
    /// already been played, paired with <see cref="FestivalMainEventDay"/>. See FestivalMainEvent:
    /// TLY festivals do not end the day, so without this the player can walk out and back in and run
    /// the main event again (Jeff, 2026-08-26: three Egg Hunts in one day on emmalution stream).</summary>
    public string FestivalMainEventId { get; set; } = "";

    /// <summary>The day (Game1.Date.TotalDays) <see cref="FestivalMainEventId"/> was played on;
    /// -1 = none. Keying on the day means the stamp expires at the next sunrise on its own.</summary>
    public int FestivalMainEventDay { get; set; } = -1;

    /// <summary>True when this week's theme quest has been completed (every sampled goal slot
    /// donated; the goal count varies by season, see BonusItemSampler.DefaultMaxCountBySeason)
    /// and the liability is lifted for the rest of the week. Also set by the empty-pool
    /// auto-lift when no goal slots could be sampled this week (see
    /// RunController.ApplyEmptyPoolLiftIfNeeded). The weekly JP is paid per goal and guarded by
    /// BonusSlot.Paid (rule D), not by this flag. Reset on theme select, month transition, and
    /// run reset. Persisted via MetaStore so a save+reload mid-week keeps the lifted state.</summary>
    public bool LiabilitySuppressedThisWeek { get; set; }

    /// <summary>Every boost bought this run, active or expired-but-not-yet-pruned (the Active tab
    /// shows "expires tonight" from the entry). Pruned on DayStarted, cleared by BeginNewRun.
    /// Spec 2026-08-29 shrine tabs + JP Boosts, section 1.2.</summary>
    public List<ActiveBoost> ActiveBoosts { get; set; } = new();

    /// <summary>Crash Course: levels bought this loop per skill index (cap 2). Earned level =
    /// current level minus this; a bought level is never keepable.</summary>
    public Dictionary<int, int> SkillLevelsBoughtThisLoop { get; set; } = new();

    /// <summary>Crash Course: levels bought this loop across all skills (the n in 3^(n-1)).</summary>
    public int SkillLevelsBoughtTotal { get; set; }

    /// <summary>Rain Dance / Storm Call: the day of year the override applies to, and the weather.</summary>
    public int WeatherOverrideDay { get; set; } = -1;
    public string? WeatherOverride { get; set; }

    /// <summary>Legacy (0.16.117 to 0.16.158, never released): migrated into ActiveBoosts by
    /// BoostState.MigrateLegacy on load.</summary>
    public int YearTwoSeedsWeek { get; set; } = -1;
    public int SneakPeekSeason { get; set; } = -1;

    /// <summary>Animals owed a second product today (Kitchen bonus animal_double_product).
    /// Written by the night's FarmAnimal.dayUpdate, consumed when the product is collected,
    /// cleared on DayEnding (before the next night's update) and on a run reset.</summary>
    public List<DoubleProduceRecord> DoubleProduceToday { get; set; } = new();

    /// <summary>Year One Ending (spec 2026-09-06): set at bedtime on the night the board completes.
    /// The EndingEventDriver plays the ending the first time the player steps onto the farm the next
    /// morning, then clears it. Survives a quit overnight.</summary>
    public bool EndingArmed { get; set; }

    // ---- Darkness pushback (spec 2026-09-09) ----
    /// <summary>Week of the year the blight counter below belongs to; -1 until blight first strikes.</summary>
    public int BlightWeek { get; set; } = -1;
    /// <summary>Nights blight has struck in <see cref="BlightWeek"/>.</summary>
    public int BlightNightsThisWeek { get; set; }
    /// <summary>Week of the year a donation last came undone; -1 until it happens.</summary>
    public int LastReversionWeek { get; set; } = -1;
    /// <summary>Days of the year (Winter) a requirement was rewritten this loop.</summary>
    public List<int> TamperDays { get; set; } = new();
    /// <summary>Every rewrite this loop, for tly_sabotage status and the log.</summary>
    public List<Sabotage.TamperRecord> Tampers { get; set; } = new();
    /// <summary>The Junimos' porch scene about a loan is waiting for the farmer's next arrival on the Farm.</summary>
    public bool LoanSceneOwed { get; set; }
    /// <summary>The loan scene has been owed once this loop: a second loan in the same loop plays nothing.</summary>
    public bool LoanSceneShown { get; set; }
    /// <summary>Morning HUD lines the night pass queued; drained by the next OnDayStarted.</summary>
    public List<Sabotage.SabotageReport> PendingSabotageReports { get; set; } = new();

    // ---- Darkness rework (spec 2026-09-15 Part B) ----
    /// <summary>Week of the year <see cref="DarknessChance"/> belongs to; -1 until the first roll.</summary>
    public int DarknessChanceWeek { get; set; } = -1;
    /// <summary>The week's current strike chance, after this week's decay. Meaningless when
    /// <see cref="DarknessChanceWeek"/> is not the current week.</summary>
    public double DarknessChance { get; set; }
    /// <summary>This loop's one unmoderated reversion has fired (Hard and Extreme).</summary>
    public bool UnmoderatedReversionSpent { get; set; }
    /// <summary>This loop's one unmoderated tamper has fired (Hard and Extreme).</summary>
    public bool UnmoderatedTamperSpent { get; set; }
    /// <summary>This Winter's guaranteed week-1 tamper has landed.</summary>
    public bool GuaranteedTamperDone { get; set; }
    /// <summary>This Winter's guaranteed tamper was postponed by a collision (Jeff, 2026-10-07): it
    /// stays owed past week 1 until it lands.</summary>
    public bool GuaranteedTamperPostponed { get; set; }
    /// <summary>DarknessEvent names of strikes postponed because their scene could not have the
    /// night, waiting for the next free night (designer, 2026-10-07; see
    /// <see cref="Sabotage.StrikeQueue"/>). Oldest first. Cleared at the loop reset.</summary>
    public List<string> QueuedStrikes { get; set; } = new();
    /// <summary>Names of the DarknessEvent values that have struck this loop (spec 2026-09-21: the
    /// guarantee and the once-per-loop scenes both read it).</summary>
    public HashSet<string> StruckEvents { get; set; } = new();
    /// <summary>DarknessEvent names whose overnight strike scene has already played this loop
    /// (spec 2026-09-21): a kind's scene is due only the first time it strikes in a loop.</summary>
    public HashSet<string> StrikeScenesPlayed { get; set; } = new();

    /// <summary>Villagers who saw a strike scene and still owe the player one line about it
    /// (see <see cref="Sabotage.WitnessLines"/>). Cleared at the loop reset.</summary>
    public List<Sabotage.WitnessRecord> WitnessLines { get; set; } = new();

    /// <summary>Bundle slots a reversion emptied and the player has not filled again: the bundle
    /// menu marks each in the tainted purple (designer, 2026-10-08). Rules in
    /// <see cref="Sabotage.DarkenedSlots"/>. Cleared at the loop reset.</summary>
    public List<DonatedSlot> DarkenedSlots { get; set; } = new();

    // ---- Morris's offer (spec 2026-09-25-joja-offer-design). Per loop: a rewind starts all four over. ----

    /// <summary>Day of year (1..112) the offer scene played this loop, -1 = not yet this loop.</summary>
    public int JojaSceneSeenDay { get; set; } = -1;

    /// <summary>This loop's "come see me" letter days (day of year), planned on the first morning
    /// that needs them and keeping only the days from that morning on (eight on a fresh loop,
    /// fewer on a run first planned mid-year). Entry i is letter i+1. Empty = not planned yet.</summary>
    public List<int> JojaLetterDays { get; set; } = new();

    /// <summary>How many "come see me" letters went out this loop.</summary>
    public int JojaLettersSent { get; set; }

    /// <summary>How many "make a decision" letters went out this loop.</summary>
    public int JojaDecisionLettersSent { get; set; }

    /// <summary>Record that an animal is owed a second product today. Idempotent per animal.</summary>
    public void RecordDoubleProduce(long animalId, string produceId)
    {
        DoubleProduceToday ??= new List<DoubleProduceRecord>();
        if (DoubleProduceToday.Exists(r => r.AnimalId == animalId)) return;
        DoubleProduceToday.Add(new DoubleProduceRecord { AnimalId = animalId, ProduceId = produceId ?? "" });
    }

    /// <summary>Take (and remove) the animal's owed product, if any.</summary>
    public bool TryTakeDoubleProduce(long animalId, out string produceId)
    {
        DoubleProduceRecord? record = DoubleProduceToday?.Find(r => r.AnimalId == animalId);
        if (record == null)
        {
            produceId = "";
            return false;
        }
        DoubleProduceToday!.Remove(record);
        produceId = record.ProduceId;
        return true;
    }

    /// <summary>Record having reached the given floor this run. Idempotent for shallower
    /// floors — only deeper reaches update the peak.</summary>
    public void RecordMineFloor(int floor)
    {
        if (floor > PeakMineFloor)
            PeakMineFloor = floor;
    }

    public int WeekOfYear => Calendar.WeekOfYear((int)Season, DayOfMonth);

    public int WeekInMonth => Calendar.WeekInMonth(DayOfMonth);

    public bool IsSelected(Theme theme) => SelectedThemesThisMonth.Contains(theme);

    /// <summary>Record a bundle-completion award; returns false if it was already awarded this run.</summary>
    public bool TryMarkBundleAwarded(int bundleIndex)
    {
        if (AwardedBundleCompletions.Contains(bundleIndex))
            return false;
        AwardedBundleCompletions.Add(bundleIndex);
        return true;
    }

    /// <summary>Record a room-completion award; returns false if it was already awarded this run.</summary>
    public bool TryMarkRoomAwarded(int area)
    {
        if (AwardedRoomCompletions.Contains(area))
            return false;
        AwardedRoomCompletions.Add(area);
        return true;
    }

    /// <summary>Record a vault bundle as paid this run; returns false if it was already recorded
    /// (keeps <see cref="VaultBundlesPaid"/> deduped so the count maxes at 4).</summary>
    public bool TryMarkVaultBundlePaid(int bundleIndex)
    {
        if (VaultBundlesPaid.Contains(bundleIndex))
            return false;
        VaultBundlesPaid.Add(bundleIndex);
        return true;
    }

    /// <summary>Record a filled slot. Idempotent per (bundle, ingredient) pair; returns true when
    /// the slot was newly added. A repeated id in one bundle is two slots and two entries.</summary>
    public bool RecordDonation(int bundleIndex, int ingredientIndex, string itemId)
    {
        DonatedSlots ??= new List<DonatedSlot>();
        if (DonatedSlots.Exists(s => s.BundleIndex == bundleIndex && s.IngredientIndex == ingredientIndex))
            return false;
        DonatedSlots.Add(new DonatedSlot { BundleIndex = bundleIndex, IngredientIndex = ingredientIndex, ItemId = itemId ?? "" });
        return true;
    }

    /// <summary>The mirror write: the ledger becomes exactly the given slots (the board's state).</summary>
    public void ReplaceDonations(IEnumerable<DonatedSlot> slots)
    {
        var next = new List<DonatedSlot>();
        var seen = new HashSet<(int, int)>();
        foreach (DonatedSlot s in slots ?? System.Array.Empty<DonatedSlot>())
            if (seen.Add((s.BundleIndex, s.IngredientIndex)))
                next.Add(new DonatedSlot { BundleIndex = s.BundleIndex, IngredientIndex = s.IngredientIndex, ItemId = s.ItemId ?? "" });
        DonatedSlots = next;
    }

    /// <summary>The ledger as a read view for the gate, the page and the sims.</summary>
    public SlotLedger DonatedLedger() => new SlotLedger(DonatedSlots ?? new List<DonatedSlot>());

    /// <summary>Double theme week: the second picked theme and its per-week state (all cleared by
    /// <see cref="Select"/>, <see cref="BeginNewMonth"/> and <see cref="BeginNewRun"/>).</summary>
    public Theme? SecondSelection { get; set; }
    public List<BonusSlot> SecondWeekBonusSlots { get; set; } = new();
    public string? SecondLiabilityId { get; set; }
    public double SecondGoalMultiplier { get; set; } = 1.0;
    public bool SecondLiabilitySuppressedThisWeek { get; set; }
    public bool IsDoubleWeekSelection => SecondSelection.HasValue;

    /// <summary>The week's random shrine donation goals (Randomizer). ListIndex 0 belongs to the
    /// first theme (cleared by <see cref="Select"/>), 1 to the double-week second theme (cleared by
    /// <see cref="SelectSecond"/>); all cleared by BeginNewMonth and BeginNewRun.</summary>
    public List<ShrineGoal> CurrentWeekShrineGoals { get; set; } = new();

    public void SelectSecond(Theme theme)
    {
        SecondSelection = theme;
        if (!SelectedThemesThisMonth.Contains(theme))
            SelectedThemesThisMonth.Add(theme);
        (SecondWeekBonusSlots ??= new()).Clear();
        (CurrentWeekShrineGoals ??= new()).RemoveAll(g => g.ListIndex == 1);
        ClearSecondState(keepSelection: true);
    }

    private void ClearSecondState(bool keepSelection = false)
    {
        if (!keepSelection) SecondSelection = null;
        SecondLiabilityId = null;
        SecondGoalMultiplier = 1.0;
        SecondLiabilitySuppressedThisWeek = false;
    }

    private void ClearSecondSelection()
    {
        (CurrentWeekShrineGoals ??= new()).RemoveAll(g => g.ListIndex == 1);
        (SecondWeekBonusSlots ??= new()).Clear();
        ClearSecondState();
    }

    /// <summary>Select a theme for this week: set current and add to the month's selections set.
    /// Also clears <see cref="LiabilitySuppressedThisWeek"/> — a fresh pick must always start
    /// with the liability active, otherwise the player could keep cycling themes to skip
    /// drawbacks entirely.</summary>
    public void Select(Theme theme)
    {
        CurrentSelection = theme;
        MergedGoalTheme = null;
        CurrentLiabilityId = null;
        CurrentGoalMultiplier = 1.0;
        ClearSecondSelection();
        CurrentWeekShrineGoals.RemoveAll(g => g.ListIndex == 0);
        if (!SelectedThemesThisMonth.Contains(theme))
            SelectedThemesThisMonth.Add(theme);
        LiabilitySuppressedThisWeek = false;
        // A fresh pick must start from zero goals — the previous week's sampled slots don't carry over.
        CurrentWeekBonusSlots.Clear();
        (YearTwoGoals ??= new()).Clear();
        // The pick consumes the week's offer, re-rolled or not.
        ClearReroll();
    }

    /// <summary>A week with no theme (the empty-offer backstop): last week's pick, drawback, goal
    /// slots and shrine goals end, so nothing of it carries on. The month's picks stay counted.</summary>
    public void SkipWeek()
    {
        CurrentSelection = null;
        MergedGoalTheme = null;
        CurrentLiabilityId = null;
        CurrentGoalMultiplier = 1.0;
        ClearSecondSelection();
        CurrentWeekShrineGoals.Clear();
        CurrentWeekBonusItems.Clear();
        CurrentWeekBonusSlots.Clear();
        (YearTwoGoals ??= new()).Clear();
        LiabilitySuppressedThisWeek = false;
        ClearReroll();
    }

    /// <summary>Advance to a new month: change season, reset to day 1, clear selections. Donations
    /// persist. If <see cref="NextMonthSelection"/> was set (Sunday-night day-28 pre-pick), apply
    /// it as the new month's week-1 selection before clearing.</summary>
    public void BeginNewMonth(Season season)
    {
        Season = season;
        DayOfMonth = 1;
        SelectedThemesThisMonth.Clear();
        CurrentSelection = null;
        MergedGoalTheme = null;
        CurrentLiabilityId = null;
        CurrentGoalMultiplier = 1.0;
        ClearSecondSelection();
        CurrentWeekShrineGoals.Clear();
        CurrentWeekBonusItems.Clear();
        CurrentWeekBonusSlots.Clear();
        (YearTwoGoals ??= new()).Clear();
        LiabilitySuppressedThisWeek = false;
        ClearReroll();

        // Consume the day-28 pre-pick (if any). The controller still needs to call
        // PopulateBonusSlotsForCurrentSelection AFTER this so the new month's goal slots
        // match the new season — see RunController.OnDayStarted.
        if (NextMonthSelection.HasValue)
        {
            Select(NextMonthSelection.Value);
            CurrentGoalMultiplier = NextMonthGoalMultiplier;
            MergedGoalTheme = NextMonthMergedGoalTheme;
            NextMonthSelection = null;
        }
        NextMonthMergedGoalTheme = null;
        NextMonthGoalMultiplier = 1.0;
    }

    /// <summary>Start a fresh loop attempt: reset to Spring 1, wipe ledger + selections, set the new seed.</summary>
    public void BeginNewRun(int seed)
    {
        RunNumber += 1;
        Seed = seed;
        // A day-28 outcome still queued belongs to the old loop (a debug tly_reset after a gate
        // night): left set, the next load replayed its scene on the new loop's Spring 1.
        PendingDay28 = Day28.Day28Branch.None;
        RestartMenusDone = false;
        Season = Season.Spring;
        DayOfMonth = 1;
        DonatedItemIds.Clear();
        (DonatedSlots ??= new()).Clear();
        SelectedThemesThisMonth.Clear();
        CurrentSelection = null;
        CurrentLiabilityId = null;
        NextMonthSelection = null;
        MergedGoalTheme = null;
        NextMonthMergedGoalTheme = null;
        CurrentGoalMultiplier = 1.0;
        ClearSecondSelection();
        NextMonthGoalMultiplier = 1.0;
        AwardedBundleCompletions.Clear();
        AwardedRoomCompletions.Clear();
        VaultBundlesPaid.Clear();
        CurrentWeekShrineGoals.Clear();
        CurrentWeekBonusItems.Clear();
        CurrentWeekBonusSlots.Clear();
        (YearTwoGoals ??= new()).Clear();
        // The rewind rewrites the whole board, so no discounted line is left to put back.
        DiscountWeek = -1;
        RestartMenusDone = false;
        OfferPresentedWeek = -1;
        ResetFocus();
        ClearReroll();
        RandomizerWeek = -1;
        RandomizerSnapshot = null;
        CartDaysWeek = -1;
        (CartDays ??= new()).Clear();
        (CartPlaces ??= new()).Clear();
        WildcardWeek = -1;
        WildcardDay = 0;
        WildcardTwist = null;
        WildcardTwistDay = 0;
        WildcardGrowthNight = false;
        WildcardNightTwist = null;
        PeakMineFloor = 0;
        SkullFloor = 0;
        (StoppedSites ??= new()).Clear();
        (FriendlySites ??= new()).Clear();
        (RevealedSites ??= new()).Clear();
        MorrisTrust = 0;
        MorrisTalkedDay = -1;
        MorrisGiftWeek = -1;
        MorrisGifts = 0;
        (MorrisSaid ??= new()).Clear();
        MermaidFreedDay = -1;
        QiTotemGiven = false;
        DepositLeft = YearTwo.Sites.DepositNodes;
        (ParrotSupplies ??= new()).Clear();
        (ParrotWalnuts ??= new()).Clear();
        (ParrotAsks ??= new()).Clear();
        (ParrotTakes ??= new()).Clear();
        (YearTwoGoals ??= new()).Clear();
        (Team ??= new()).Clear();
        (TeamHits ??= new()).Clear();
        VisitOwed = "";
        (ApartUntil ??= new()).Clear();
        WalnutsPaid = -1;
        WalnutsAtStart = null;
        (WalnutsFoundInOrder ??= new()).Clear();
        (HeartsPaid ??= new()).Clear();
        CartStockDay = -1;
        // A rewind means the festival has not happened yet for this farmer: the calendar is back
        // at Spring 1, so loop 2 hits the same TotalDays and would inherit loop 1 stamp and
        // refuse the Egg Hunt forever. Once per DAY, not once per playthrough (Jeff, 2026-08-26).
        FestivalMainEventId = "";
        FestivalMainEventDay = -1;
        (CartStockIds ??= new()).Clear();
        (DoubleProduceToday ??= new()).Clear();
        LiabilitySuppressedThisWeek = false;
        ActiveBoosts.Clear();
        SkillLevelsBoughtThisLoop.Clear();
        SkillLevelsBoughtTotal = 0;
        WeatherOverrideDay = -1;
        WeatherOverride = null;
        YearTwoSeedsWeek = -1;
        SneakPeekSeason = -1;
        // A new run cannot have a win night pending: a reset taken while the ending was armed
        // (tly_reset the same night, or a fail-night reset racing a win) left the flag set for
        // the whole next loop, which forced every night sunny and, since 2026-09-09, silenced the
        // darkness (live run, 2026-09-09).
        EndingArmed = false;
        BlightWeek = -1;
        BlightNightsThisWeek = 0;
        LoopBlightNights = 0;
        StartJpLedger();
        LastReversionWeek = -1;
        (TamperDays ??= new()).Clear();
        (Tampers ??= new()).Clear();
        (PendingSabotageReports ??= new()).Clear();
        PendingSeasonTurn = "";
        LoanSceneOwed = false;
        LoanSceneShown = false;
        DarknessChanceWeek = -1;
        DarknessChance = 0.0;
        UnmoderatedReversionSpent = false;
        UnmoderatedTamperSpent = false;
        GuaranteedTamperDone = false;
        GuaranteedTamperPostponed = false;
        (QueuedStrikes ??= new()).Clear();
        (StruckEvents ??= new()).Clear();
        (StrikeScenesPlayed ??= new()).Clear();
        (WitnessLines ??= new()).Clear();
        (DarkenedSlots ??= new()).Clear();
        JojaSceneSeenDay = -1;
        (JojaLetterDays ??= new()).Clear();
        JojaLettersSent = 0;
        JojaDecisionLettersSent = 0;
        // Deja-vu caps are per loop. The weekly stamp is a DaysPlayed value, which the rewind puts
        // back to 1, so a kept stamp would block every line until the new loop passed the old one.
        DejaVuRules.ResetForNewLoop(this);
        // Festival memories: this loop's log was committed to meta just before (FinalizeReset).
        (FestivalLog ??= new()).Clear();
        (FestivalMemoryHeard ??= new()).Clear();
    }
}
