using StardewModdingAPI;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.Interactables;
using TheLongestYear.Donations;
using TheLongestYear.Focus;
using TheLongestYear.Loop;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.UI
{
    /// <summary>
    /// Centralises opening the planning hub and shrine shop. Exposes Open* methods called by RunController
    /// at week-start and by debug commands. Guards against opening over an existing menu or before a save
    /// is loaded. There is no hotkey: the hub opens on week-start mornings (RunController.PresentOffer).
    /// </summary>
    internal sealed class MenuLauncher
    {
        private const int FirstWeek = 1;

        private readonly IMonitor _monitor;
        private readonly GameplayConfig _config;
        private readonly MetaStore _store;
        private readonly RunController _runController;
        private readonly UpgradePurchaseService _purchases;
        private readonly FocusService _focus;

        public MenuLauncher(IMonitor monitor, GameplayConfig config, MetaStore store,
            RunController runController, UpgradePurchaseService purchases, FocusService focus)
        {
            _monitor = monitor;
            _config = config;
            _store = store;
            _runController = runController;
            _purchases = purchases;
            _focus = focus;
        }

        /// <summary>Open the planning hub. If <paramref name="seasonOverride"/> is set (Sunday-night
        /// day-28 case), the menu shows next season's bundles + bonus preview and routes the pick
        /// to <see cref="RunState.NextMonthSelection"/> rather than CurrentSelection.</summary>
        /// <returns><c>true</c> if the hub actually opened; <c>false</c> if it was blocked
        /// (no save, a menu/cutscene already up, or the loop's focus card picks opened first).
        /// Callers use the result to decide whether the week's offer counts as presented — see
        /// <see cref="RunController.PresentOffer"/>.</returns>
        public bool OpenWeeklyHub(CoreSeason? seasonOverride = null)
        {
            if (!CanOpen()) return false;
            // The loop's focus card picks come before the week-1 hub. Returning false leaves the
            // week unpresented, so the deferred offer opens the hub once the last pick closes.
            if (seasonOverride == null && TryOpenFocusPick()) return false;

            CoreSeason offerSeason = seasonOverride ?? _store.Run.Season;
            // Offer pool: for cross-month, ignore current month's selections (empty list).
            var selectionsForOffer = seasonOverride.HasValue
                ? (System.Collections.Generic.IReadOnlyCollection<Theme>)System.Array.Empty<Theme>()
                : _store.Run.SelectedThemesThisMonth;
            var offer = _runController.OfferFor(
                seasonOverride.HasValue ? _store.Run.WeekOfYear + 1 : _store.Run.WeekOfYear,
                offerSeason,
                selectionsForOffer);
            // The hub only closes on a pick, so with no cards it would never close. PresentOffer skips
            // such a week before it gets here; this stops the callers that come straight in.
            if (offer.Count == 0)
            {
                _monitor.Log($"Planning hub not opened: week {_store.Run.WeekOfYear} has no theme to offer.", LogLevel.Warn);
                return false;
            }

            Game1.activeClickableMenu = new WeeklyHubMenu(
                _monitor, _runController, _config, _store.Run,
                offer, offerSeason, isPreSelectForNextMonth: seasonOverride.HasValue,
                weatherSageSlots: _runController.WeatherSageTier(),
                // Cart preview removed from the hub — Cart Whisperer is now bundle-sense on the shrine.
                cartPreviewSlots: 0,
                getJp: () => _store.State.JunimoPoints,
                spendJp: n => _store.State.JunimoPoints -= n,
                openBundleLog: NewBundleLog);
            // The face-down card shows as "?" at Info; the real offer goes to Trace (final review I2).
            int offerWeek = seasonOverride.HasValue ? _store.Run.WeekOfYear + 1 : _store.Run.WeekOfYear;
            RandomizerSettings offerRand = _runController.RandomizerForWeekPeek(offerWeek);
            bool doubleOffer = _runController.IsDoubleWeekOffer(offerWeek, offer.Count, prePick: seasonOverride.HasValue);
            _monitor.Log(
                $"Opened planning hub (week {_store.Run.WeekOfYear}{(seasonOverride.HasValue ? $" → {offerSeason}" : "")}, " +
                $"offer: {string.Join(",", CardMultiplier.OfferLabels(offer, _store.Run.Seed, offerWeek, offerRand, doubleOffer))}).",
                LogLevel.Info);
            if (CardMultiplier.AnySealed(offer.Count, _store.Run.Seed, offerWeek, offerRand, doubleOffer))
                _monitor.Log($"Planning hub offer with the face-down card: {string.Join(",", offer)}.", LogLevel.Trace);
            return true;
        }

        /// <summary>True while this loop's focus card picks still have to be made, opening the next
        /// one if the screen is free. For a week with no theme to offer: the planning hub that
        /// normally brings the picks up never opens, so the week waits on this instead.</summary>
        public bool FocusPicksComeFirst()
        {
            if (_focus == null || !Context.IsMainPlayer || !FocusPickDue(_store.Run)) return false;
            // Something else is on screen: still due, and nothing is dealt until it clears.
            return !CanOpen() || TryOpenFocusPick();
        }

        /// <summary>The focus cards are a year 1 thing: Year 2 deals none.</summary>
        private bool FocusPickDue(RunState run)
            => !_store.State.Year2Started && (FocusPicks.NeedsDeal(run) || (run.WeekOfYear == FirstWeek && FocusPicks.Pending(run)));

        /// <summary>Opens the next focus card pick when this is week 1 and a pick is still due,
        /// dealing the hands first if needed. A run that was never dealt (a save updated mid-loop)
        /// gets its picks at the next hub whatever the week. Returns false (open the hub) when
        /// every hand is already picked or was dealt empty.</summary>
        private bool TryOpenFocusPick()
        {
            if (_focus == null || !Context.IsMainPlayer) return false;
            RunState run = _store.Run;
            if (!FocusPickDue(run)) return false;

            _focus.EnsureDealt();
            FocusHand next = FocusPicks.NextToPick(_store.Run);
            if (next == null)
            {
                _monitor.Log("Focus cards: no hand has a card to pick; opening the planning hub.", LogLevel.Trace);
                return false;
            }
            Game1.activeClickableMenu = new FocusPickMenu(_monitor, () => _store.Run, _focus, next.Theme);
            _monitor.Log($"Opened the focus card pick for {next.Theme} (cards: {string.Join(",", next.Chains)}).", LogLevel.Info);
            return true;
        }

        /// <param name="focusRows">Show the "your focus" rows. Only the rewind shrine (the loop is
        /// ending) does: a keep-only buy at the win shrine, before "Keep playing", would hand nothing
        /// over for the rest of the run.</param>
        /// <summary>The shrine is gone, however it went: what the visit bought takes effect
        /// (<see cref="UpgradePurchaseService.EndVisit"/>; nothing happens when it already ran).</summary>
        public void EndShrineVisit() => _purchases.EndVisit();

        public void OpenShrineShop(bool focusRows = false)
        {
            if (!CanOpen())
                return;
            TheLongestYear.Integration.VaultPaymentSync.Reconcile(_store.Run);

            Game1.activeClickableMenu = new JunimoShrineMenu(_monitor, _store, _purchases, focusRows ? _focus : null, banishRows: focusRows);
            _monitor.Log($"Opened Junimo Shrine (JP: {_store.State.JunimoPoints}).", LogLevel.Info);
            // The XP hand-over runs just before the rewind shrine, so its refund is spendable here.
            if (NoticeMenu.ShowXpHandoverIfPending(_store.State, Game1.activeClickableMenu))
                _monitor.Log("Showed the XP hand-over notice over the Junimo Shrine.", LogLevel.Info);
        }

        /// <summary>The loop recap page shown at the rewind, before the shrine (spec 2026-11-10).</summary>
        public void OpenLoopRecap(LoopSummary summary)
        {
            if (summary == null || !CanOpen()) return;
            Game1.activeClickableMenu = new LoopRecapMenu(summary);
            _monitor.Log($"Opened the loop {summary.LoopNumber} recap ({summary.Suggestions.Count} suggestion(s)).", LogLevel.Info);
        }

        /// <summary>Open the one book (<see cref="OneBookMenu"/>) on <paramref name="tab"/>, or its
        /// first tab when that section is not owned. Does nothing when no section is owned.</summary>
        /// <param name="subtitleFor">Line under each tab's title (the rewind night), or null.</param>
        public void OpenBook(BookTab tab, System.Func<BookTab, string> subtitleFor = null)
        {
            if (!CanOpen()) return;
            System.Collections.Generic.IReadOnlyList<BookTab> tabs = OneBook.TabsFor(_store.State);
            if (tabs.Count == 0)
            {
                _monitor.Log($"Book not opened on {tab}: no section is owned.", LogLevel.Info);
                return;
            }
            var menu = new OneBookMenu(_monitor, _store.State, tabs, tab, subtitleFor);
            Game1.activeClickableMenu = menu;
            _monitor.Log($"Opened the book on the {menu.ActiveTab} tab (tabs: {string.Join(", ", tabs)}).", LogLevel.Info);
        }

        public void OpenCookbook() => OpenBook(BookTab.Cookbook);

        public void OpenCraftbook() => OpenBook(BookTab.Craftbook);

        public void OpenHerdBook() => OpenBook(BookTab.HerdBook);

        /// <summary>UX2: per-season goal tracker, separate from the weekly hub selection surface.
        /// Opened on demand via the SeasonGoalsHotkey config.</summary>
        public void OpenSeasonGoals()
        {
            if (!CanOpen()) return;
            Game1.activeClickableMenu = NewBundleLog();
            _monitor.Log(
                $"Opened Season Goals ({_store.Run.Season} day {_store.Run.DayOfMonth}, " +
                $"{_runController.Requirements.Count} bundles tracked).",
                LogLevel.Info);
        }

        /// <summary>A Bundle Log with the donations read fresh: opened on its own, or over the weekly
        /// screen from its Bundle Log button.</summary>
        private SeasonGoalsMenu NewBundleLog()
        {
            TheLongestYear.Integration.VaultPaymentSync.Reconcile(_store.Run);
            TheLongestYear.Integration.ItemDonationSync.Reconcile(_store.Run);
            return new SeasonGoalsMenu(_monitor, _store.Run, _store.State, _runController.Requirements);
        }

        /// <summary>The Bundle Log the Collections page's Bundle Log side tab shows, inside a page whose box is <paramref name="bounds"/>:
        /// the same log the book opens. Null before a save is loaded.</summary>
        public SeasonGoalsMenu CreateBundleLogPage(Microsoft.Xna.Framework.Rectangle bounds)
        {
            if (!Context.IsWorldReady || _store.Run == null) return null;
            return new SeasonGoalsMenu(_monitor, _store.Run, _store.State, _runController.Requirements, bounds);
        }

        private bool CanOpen()
        {
            if (!Context.IsWorldReady)
            {
                _monitor.Log("Cannot open menu: no save loaded.", LogLevel.Warn);
                return false;
            }
            if (Game1.activeClickableMenu != null)
            {
                _monitor.Log("Cannot open menu: another menu is already open.", LogLevel.Trace);
                return false;
            }
            // Only block on an active event — NOT on !Game1.player.CanMove. SMAPI fires
            // DayStarted before the wake-up animation finishes clearing input locks, so on
            // day 8+ wake-ups CanMove is still false at the moment OnDayStarted calls us,
            // and the hub silently swallows itself ("Cannot open menu: cutscene or input
            // lock" trace in the 2026-05-26 night-2 playtest log, lines 278-279). eventUp
            // is the cutscene-real check; CanMove was an over-defensive guard added earlier.
            // Day-1 fresh-run path is unaffected: CanMove is already true on fresh load.
            // Block on an active vanilla event OR an overnight FarmEvent. farmEvent is a SEPARATE
            // flag from eventUp (Game1.cs:1023/1025) and plays with eventUp == false — so a shrine
            // or hub opened here during the CC bus-repair WorldChangeEvent would be torn down by the
            // event's end-of-play warp without firing its exitFunction (#1b). Defer past both.
            if (Game1.eventUp || Game1.farmEvent != null)
            {
                _monitor.Log(
                    $"Cannot open menu: cutscene/overnight event active (eventUp={Game1.eventUp}, " +
                    $"farmEvent={Game1.farmEvent?.GetType().Name ?? "none"}).", LogLevel.Trace);
                return false;
            }
            return true;
        }
    }
}
