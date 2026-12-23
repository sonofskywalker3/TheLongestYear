using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using CoreSeason = TheLongestYear.Core.Season;
using TheLongestYear.Core.Day28;

namespace TheLongestYear.Loop
{
    internal sealed partial class RunController
    {
        public void OnDayStarted(object sender, DayStartedEventArgs e)
        {
            // Runs before the cutscene early-return: vanilla's morning ownership pass has already
            // blanked an unowned/unnamed horse by now, and it must be repaired on day-28 mornings too.
            HorseCarryoverService.EnsureHorseNamed(_store.State, _monitor);
            // Same slot: a Keep Pet save where an extra pet has no bowl (pre-0.16.3 restores)
            // gets one now rather than at the next rewind.
            PetCarryoverService.EnsureBowlsForAllPets(_store.State, _monitor);

            if (_pendingCutscene != Day28Branch.None)
            {
                // A day-28 outcome is queued. The Day28CutsceneDriver plays the in-bed Junimo
                // scene this morning (UpdateTicked), then calls OnCutsceneEnded() to open the
                // JP shop + reset (Fail) or roll into the next season (Continue). Suppress the
                // normal season-sync/hub flow until the scene resolves — same shape as the old
                // _pendingReset early-return. Manual tly_reset intentionally stays raw.
                // Releases the driver's Restart branch (DayStartedWhileBranchPending).
                _dayStartedWhileBranchPending = true;
                // Yesterday's wildcard twist (max luck) must not reach the boosts' morning pass.
                DayEffects.Clear();
                // A voluntary restart resets as soon as the morning is clear; keep the new day's
                // date off the screen until the world is back on Spring 1.
                if (_pendingCutscene == Day28Branch.Restart)
                    Game1.displayHUD = false;
                _monitor.Log($"Day start: the {_pendingCutscene} branch is pending; the day-start flow waits for it.", LogLevel.Trace);
                return;
            }

            // A Year 2 farm just brought back to its first morning: TickArrival saves it, then starts the day.
            if (YearTwoRewind.Arriving) return;

            if (TheLongestYear.Core.YearTwo.YearTwoFarm.BeginsThisMorning(
                    _store.State, Game1.year, (CoreSeason)(int)Game1.season, Game1.dayOfMonth))
            {
                // The night's save still holds the JP, so quitting before the next one plays this
                // morning again from its start.
                _yearTwoTurnPending = true;
                return;
            }

            if (_store.State.Year2Won)
            {
                _yearThreeNoticePending = true;
                return;
            }

            // Year One Ending (spec 2026-09-06 section 5): Spring 1 of year 2 on a keep-playing
            // save shows the wall until the Year 2 update sets Year2Started. Checked before the
            // repeat-win shortcut below since a wall save has no pending choice to consume.
            if (TheLongestYear.Core.Ending.Year2WallRule.ShouldShow(Game1.year, _store.State.Year2WallArmed, _store.State.Year2Started))
            {
                ShowYear2Wall();
                return;
            }

            // Year One Ending (spec 2026-09-06 section 1): a repeat win on a save that has already
            // seen the event skips straight to the shrine + choice on the wake frame. Armed in
            // ArmEnding the night before; consumed here, before the normal season/hub flow.
            if (_pendingChoice)
            {
                _pendingChoice = false;
                SetAsideClearSave();
                TryOpenShrineThenContinue(ShowEndingChoice, focusRows: false);
                return;
            }

            DoDayStartSeasonAndHub();
        }

        private bool _yearTwoTurnPending;

        /// <summary>Nothing is playing or open, so a menu that opens now is seen.</summary>
        private static bool ScreenIsClear
            => Context.IsWorldReady && Game1.currentLocation != null && !Game1.newDay && !Game1.eventUp && Game1.farmEvent == null
               && Game1.locationRequest == null && !Game1.showingEndOfNightStuff && Game1.activeClickableMenu == null;

        /// <summary>Polled every tick (from <see cref="TickShrineWatchdog"/>): the year 1 JP shop one last
        /// time, then Year 2. It waits for a clear screen, because a shop that cannot open (a wedding or
        /// another mod's scene on waking) would cost the player every point unspent.</summary>
        private void TickYearTwoTurn()
        {
            if (!_yearTwoTurnPending || !ScreenIsClear) return;
            _yearTwoTurnPending = false;
            if (!YearTwoRewind.KeepStart()) return;
            _monitor.Log($"Year 2: last JP shop of year 1 ({_store.State.JunimoPoints} JP).", LogLevel.Info);
            TryOpenShrineThenContinue(BeginYearTwo, focusRows: false);
        }

        /// <summary>A Year 2 loop is over: its records are kept, and the farm goes back to its first morning.</summary>
        private void RewindYearTwo(string reason)
        {
            _monitor.Log($"Year 2 rewind ({reason}): loop {Run.RunNumber} ended on {Run.Season} {Run.DayOfMonth}.", LogLevel.Info);
            HandOverRetiredXpUpgrades($"year 2 rewind ({reason})");
            FestivalMemoryStore.Commit(_store.State, Run);
            WalnutLog.TakeForKeeps(_store.State, Run);
            _store.State.CompletedResets++;
            // Banks the Junimo Stash while the old farm is still there. It writes to the loaded farm's
            // data only, which is thrown away.
            _store.Save();
            Run.BeginNewRun(NewSeed());
            TheLongestYear.Integration.RewindSpringPaint.Release();
            YearTwoRewind.Start(_store.State, Run);
        }

        /// <summary>What the copy of the first morning lacks: the win's candle has gone out since, and the
        /// keeps bought in the loops go on top of it.</summary>
        private void YearTwoArrive()
        {
            TheLongestYear.Integration.GrandpaShrineReadout.BlowOut();
            int scenes = FarmerReset.MarkSeenScenes(Game1.player, _store.State.SeenEventsEver);
            _monitor.Log($"Year 2: {scenes} scene(s) watched in earlier loops will not play again.", LogLevel.Trace);
            NoteWaysAtStart();
            RunBaseline kept = RunBaselineBuilder.Build(_store.State, Run, new PlayerSnapshot(), 0);
            foreach ((int skill, int from, int to) in FarmerReset.RaiseToKeeps(
                Game1.player, kept, _store.State.CookbookRecipes, _store.State.CraftbookRecipes,
                WayKeeps.MailFor(_store.State), _monitor))
                _reset.ProfessionPicker.Enqueue(skill, to, from);
            TheLongestYear.Patches.ParrotJobGlue.BuildKept(_store.State);
            TheLongestYear.Integration.WalnutsGone.Apply(_store.State);
            Run.SkullFloor = Math.Max(Run.SkullFloor, Descent.KeptFloor(_store.State));
        }

        private void NoteWaysAtStart()
        {
            WayKeeps.NoteStart(_store.State, Game1.player.hasOrWillReceiveMail);
            _monitor.Log($"Year 2: the first morning has [{string.Join(", ", _store.State.WaysAtStart)}].", LogLevel.Trace);
        }

        /// <summary>The first morning again.</summary>
        private void YearTwoMorning()
        {
            _reset.ProfessionPicker.DrainOnDayStart();
            _monitor.Log($"Year 2: loop {Run.RunNumber} begins (seed {Run.Seed}).", LogLevel.Info);
            // Scenes were held while the farm came back.
            Game1.currentLocation.checkForEvents();
            StartYearTwoPay();
            DoDayStartSeasonAndHub();
            _store.Save();
        }

        private void BeginYearTwo()
        {
            long left = _store.State.JunimoPoints;
            TheLongestYear.Core.YearTwo.YearTwoFarm.Begin(_store.State);
            NoteWaysAtStart();
            // Nothing of the winning loop comes along: its boosts, its totals, the darkness's marks.
            FestivalMemoryStore.Commit(_store.State, Run);
            Run.BeginNewRun(NewSeed());
            BoostEffectsService.RunChanged?.Invoke();   // this morning put the old boosts on already
            TheLongestYear.Integration.GrandpaShrineReadout.BlowOut();
            _store.Save();
            _monitor.Log($"Year 2 begins. {left} unspent JP cleared.", LogLevel.Info);
            StartYearTwoPay();
            DoDayStartSeasonAndHub();
        }

        /// <summary>The post-reset (or no-reset-this-day) day-start work: sync season from
        /// Game1.season, advance month if it changed, fire the week-start planning hub if
        /// it's a week-start morning. Extracted 2026-05-29 so the reset path can defer
        /// through a JP-spend popup and still re-enter this same logic via the menu's
        /// exitFunction callback.</summary>
        private void DoDayStartSeasonAndHub()
        {
            // What the darkness took in the night, before the hub can cover it. A changed board's
            // report waits for the Junimos' scene at the farmhouse door; the morning goes on at once.
            _sabotage?.ShowMorning();
            ShowTeamHit();
            DoDayStartSeasonAndHubCore();
        }

        private void DoDayStartSeasonAndHubCore()
        {
            // Sync state from the game date; a new month clears the month's selections (the
            // previous-day's Sunday-night day-28 pre-pick is consumed inside BeginNewMonth →
            // CurrentSelection).
            var season = (CoreSeason)(int)Game1.season;
            // Last week's discounted goal lines get their full ask back before the month rolls
            // over and before the hub previews this week's goals (spec 2026-09-29-theme-week-discount).
            RevertWeekDiscountIfStale(Calendar.WeekOfYear((int)season, Game1.dayOfMonth));
            if (season != Run.Season)
            {
                Run.BeginNewMonth(season);
                // BeginNewMonth may have just installed NextMonthSelection as CurrentSelection;
                // the bonus list still reflects last month's season, so re-sample now.
                if (Run.CurrentSelection.HasValue)
                {
                    PopulateBonusSlotsForCurrentSelection();
                    // The card was shown with this week's settings and goals; draw the drawback the
                    // same way, against the goals just sampled (DrawbackConflicts).
                    DrawLiabilitiesForSampledGoals();
                    var (bonus, liability) = RandomPairing.EffectsFor(Run, Run.CurrentSelection.Value);
                    ActiveEffectsProvider.Set(bonus, liability);
                    _monitor.Log(
                        $"Day-28 pre-pick applied: {Run.CurrentSelection} is the week-1 selection of {season} " +
                        $"(goal JP {CardMultiplier.Format(Run.CurrentGoalMultiplier)}).",
                        LogLevel.Info);

                    ApplyEmptyPoolLiftIfNeeded();

                    // Spawn the weekly tracker for the freshly-activated pre-pick.
                    _questService?.OnThemeSelected();

                    // Same reasoning as SelectByName/OnRunLoaded: vanilla already ran the day's
                    // spawnObjects pass, so a freshly-activated forage_off has to clean up.
                    if (liability == "forage_off")
                        SweepExistingForage();
                }
            }
            Run.Season = season;
            Run.DayOfMonth = Game1.dayOfMonth;

            // Wildcard days: plan the week (week start) and reveal today's twist, before the offer.
            _wildcard?.OnDayStarted(() => RandomizerForWeekPeek(Run.WeekOfYear));

            // Open the weekly planning hub on every week-start morning (days 1, 8, 15, 22).
            // This replaces the prior Sunday-night DayEnding trigger, which fired during the
            // sleep/save sequence when Game1.player.CanMove == false — MenuLauncher.CanOpen
            // blocked the menu and the hub never appeared (2026-05-26 playtest:
            // "Cannot open menu: cutscene or input lock" right before "starting spring 8").
            // OnDayStarted runs after the wake-up cutscene resolves, so the menu opens cleanly.
            //
            // OfferPresentedWeek guards against re-firing within the same week (e.g. if the
            // player saves + reloads on day 8 morning).
            // On the fresh-run intro morning the IntroSequenceDriver opens the picker at the end
            // of the Lewis->Junimo chain. Suppress the normal auto-open here so it doesn't pop on
            // the black save-creation screen (and so it isn't opened twice).
            bool introWillOpenPicker = TheLongestYear.Core.Intro.IntroGate.IsFreshIntroMorning(
                _store.State.HasSeenIntro, Run.Season, Run.DayOfMonth);

            if (!introWillOpenPicker
                && Calendar.IsWeekStart(Run.DayOfMonth)
                && Run.OfferPresentedWeek != Run.WeekOfYear)
            {
                // CurrentSelection from a previous week intentionally persists until the next
                // pick overwrites it — the hub still opens to let the player choose this week's
                // theme. OfferPresentedWeek is per-week + persists across save reload, so the
                // hub fires exactly once per week (no repeat on load).
                PresentOffer(targetWeekOfYear: Run.WeekOfYear);
            }
        }

        public void OnDayEnding(object sender, DayEndingEventArgs e)
        {
            // Kitchen bonus: tonight's FarmAnimal.dayUpdate writes new records; yesterday's are done.
            (Run.DoubleProduceToday ??= new System.Collections.Generic.List<DoubleProduceRecord>()).Clear();
            // A new night: this morning's DayStarted mark (RunController.Restart.cs) no longer counts.
            _dayStartedWhileBranchPending = false;
            // Wildcard extra growth: tonight's crop pass sees tomorrow's date, so flag it now.
            _wildcard?.OnDayEnding();
            // Deja-vu familiarity: read today's talk/gift flags before vanilla clears them overnight.
            TheLongestYear.Integration.FamiliarityGlue.Rollup(_store.State, Run, _monitor);
            // Heart keeps: today's hearts go on the record before tonight's save.
            TheLongestYear.Integration.HeartKeepGlue.Refresh(_store.State, _monitor);
            PayYearTwoNight();
            HitTeamTonight();
            TheLongestYear.Integration.VaultPaymentSync.Reconcile(Run);
            // Mirror the ledger from the board before the gate reads it, so the gate judges exactly
            // what the player sees on the board (a deposit the observer missed cannot fail an
            // otherwise-complete season, beta report khauser13; a phantom credit cannot pass one).
            int mirroredTonight = TheLongestYear.Integration.ItemDonationSync.Reconcile(Run);
            _monitor.Log($"Day end: {mirroredTonight} filled slot(s) mirrored from the board for the gate.", LogLevel.Trace);
            if (_pendingCutscene == Day28Branch.Restart)
            {
                // Voluntary restart (RunController.Restart.cs): the player chose to rewind tonight.
                // The gate does not judge this night: no checkpoint JP, and no second outcome may
                // overwrite the queued Restart. A room finished today must not play its restoration
                // scene just before the rewind undoes it, same as a Fail night.
                SuppressResetDoomedRoomScenes();
                QuietRestartNight();
                _monitor.Log("Voluntary restart night: the day-end gate is skipped; the rewind runs in the morning.", LogLevel.Info);
                return;
            }
            bool vaultGateSatisfied = VaultRules.IsVaultGateSatisfied(Run.Season, Run, TheLongestYear.Integration.VaultBundleMap.Count());
            bool yearTwo = _store.State.Year2Started;
            RunAction action = yearTwo
                ? TheLongestYear.Integration.YearTwoGate.JudgeNight(_store.State, Run, _store.State.EffectiveDifficulty(_config).Darkness, _monitor)
                : _runManager.EvaluateDayEnd(Run, _requirements, vaultGateSatisfied);
            switch (action)
            {
                case RunAction.Continue:
                    break;

                case RunAction.AdvanceMonth:
                    _monitor.Log($"Month cleared ({Run.Season}). Advancing.", LogLevel.Info);
                    // Season-checkpoint award (spec 2026-07-14 economy Change 2): pays at the ENTERING
                    // season's multiplier so progressing always out-earns re-farming spring.
                    long checkpointJp = JpBoostHelper.Apply(_store.State, Jp.CheckpointBonus(Run.WeekOfYear + 1));
                    _store.State.JunimoPoints += checkpointJp;
                    Run.RecordJpEarned(JpSource.Checkpoints, checkpointJp);
                    _monitor.Log(
                        $"Season checkpoint passed -> +{checkpointJp} JP (now {_store.State.JunimoPoints}).",
                        LogLevel.Info);
                    Game1.addHUDMessage(new HUDMessage(
                        Strings.Get("hud.checkpoint-award", new Dictionary<string, string> { ["jp"] = checkpointJp.ToString() }),
                        HUDMessage.newQuest_type));
                    // Queue the Continue outcome for the morning (its porch scene waits for the first
                    // Farm arrival). The game still advances the date; OnCutsceneEnded runs
                    // DoDayStartSeasonAndHub, which
                    // clears the month's selections and opens the planning hub on waking.
                    _pendingCutscene = Day28Branch.Continue;
                    break;

                case RunAction.FailReset:
                    // The morning rewind un-restores every CC room. Strip any room the player
                    // FINISHED TODAY out of mailForTomorrow so its overnight restoration scene
                    // (the bus/greenhouse/minecart WorldChangeEvent) never plays — otherwise the
                    // player watches the Junimos lovingly fix the bus seconds before the loop
                    // rewinds it broken again (user feedback 2026-06-08). This also removes the
                    // bus-scene-vs-reset race that was the mechanism of #1b.
                    SuppressResetDoomedRoomScenes();
                    _pendingCutscene = Day28Branch.Fail;
                    break;

                case RunAction.Win:
                    // Winter 28 with a complete board: the same win night as any other date (below).
                    if (yearTwo) WinYearTwo();
                    break;
            }

            // Year One Ending (spec 2026-09-06 section 1): the night the board completes is the win
            // night, whatever the date. RunAction.Win (Winter 28) lands here too.
            // The Vault is not in _requirements, so its bundles are checked beside the board.
            bool boardDone = !yearTwo && BundleGate.IsFullyDone(Run.DonatedLedger(), _requirements)
                && VaultRules.IsEveryVaultBundlePaid(Run, TheLongestYear.Integration.VaultBundleMap.Count());
            if (action != RunAction.FailReset
                && TheLongestYear.Core.Ending.WinNightRule.ShouldArm(boardDone, _store.State.VictoryAcknowledged, Run.EndingArmed))
            {
                ArmEnding("board complete");
                // The ending supersedes the season-turn beat: a board completed on a day 28 that is
                // not Winter 28 queued the CONTINUE cutscene above, and playing both would put the
                // "great job, next season" Junimos in front of the ending. The checkpoint JP was
                // already paid, so only the scene is dropped. (Fail can't reach here; guarded above.)
                if (_pendingCutscene == Day28Branch.Continue)
                    _pendingCutscene = Day28Branch.None;
            }
            else if (Run.EndingArmed)
            {
                ForceTomorrowSunny();   // a festival deferred us; keep tomorrow clear too
            }

            // Darkness pushback (spec 2026-09-09): only an ordinary night of a year not yet won.
            bool yearWon = TheLongestYear.Core.Joja.JojaOffer.YearWon(Run, _store.State);
            if (TheLongestYear.Core.Sabotage.NightRoll.Rolls(!yearTwo && action == RunAction.Continue, yearWon, _pendingChoice))
                _sabotage?.RunNight();
            else
                _monitor.Log($"Darkness: no night roll (action={action}, yearWon={yearWon}, repeatWin={_pendingChoice}).", LogLevel.Trace);
            // Hub trigger now lives in OnDayStarted (above) — see note there. Sunday-night
            // DayEnding fires while the player can't open menus.
        }

        /// <summary>Arm the Year One Ending for tomorrow morning: the run flag and a sunny forecast
        /// for the Town scene. Idempotent.</summary>
        public void ArmEnding(string reason)
        {
            if (Run.EndingArmed)
            {
                _monitor.Log($"Win night ({reason}): ending already armed.", LogLevel.Trace);
                return;
            }
            if (_store.State.EndingSeen)
            {
                // The event already played on this save: a later win goes straight to the shrine
                // and the choice on the wake frame (spec section 1, "once per save, choice every time").
                _monitor.Log($"Win night ({reason}): ending already seen, queuing shrine + choice for the morning.", LogLevel.Info);
                _pendingChoice = true;
                return;
            }
            // The ending owns the next Farm arrival; a season turn never watched is dropped, not
            // played after the ending.
            if (SeasonTurnOwed is SeasonTurnKind dropped)
            {
                Run.PendingSeasonTurn = "";
                _monitor.Log($"Win night: the {dropped} season-turn scene was still owed; the ending replaces it.", LogLevel.Info);
            }
            Run.EndingArmed = true;
            ForceTomorrowSunny();
            _monitor.Log($"Win night ({reason}): ending armed for tomorrow morning, weather forced sunny.", LogLevel.Info);
        }

        /// <summary>A repeat win's shrine + choice, owed to the next OnDayStarted. In-memory only:
        /// quitting that night loses the prompt, and the next win re-arms it.</summary>
        private bool _pendingChoice;

        /// <summary>A repeat win's choice is owed this morning: the year is won though no ending is
        /// armed. Read by Morris's letters, which run before OnDayStarted consumes it.</summary>
        public bool IsRepeatWinChoicePending => _pendingChoice;

        /// <summary>Clear skies for the ending morning's Town scene (and for a morning the event was
        /// deferred past). Same three-write idiom the boost effects use.</summary>
        private void ForceTomorrowSunny()
        {
            const string sunny = "Sun";
            Game1.weatherForTomorrow = sunny;
            Game1.netWorldState.Value.WeatherForTomorrow = sunny;
            Game1.netWorldState.Value.GetWeatherForLocation(DefaultWeatherContext).WeatherForTomorrow = sunny;
        }

        /// <summary>The net world state's location-weather context every non-island location shares
        /// (same key WeatherModificationsPatch and BoostEffectsService write).</summary>
        private const string DefaultWeatherContext = "Default";

        /// <summary>Remove this-night's CC room-restoration mail so the matching overnight
        /// WorldChangeEvent doesn't play on a fail loop (the rewind un-restores the room, so the
        /// scene would show a repair the world is about to undo). Only rooms completed TODAY carry a
        /// mailForTomorrow entry — rooms finished on earlier days already played their scene and are
        /// untouched. A no-op (other than a trace) when nothing was finished today. The list +
        /// removal live in <see cref="CcRestorationMail"/> (shared with the reset purge).</summary>
        private void SuppressResetDoomedRoomScenes()
        {
            var stripped = CcRestorationMail.PurgeFromMailForTomorrow(Game1.player);
            if (stripped.Count > 0)
                _monitor.Log(
                    $"Fail loop: suppressed {stripped.Count} reset-doomed CC restoration scene(s) " +
                    $"([{string.Join(", ", stripped)}]) — no \"fix the bus\" cutscene before the rewind undoes it.",
                    LogLevel.Info);
            else
                _monitor.Log("Fail loop: no CC room finished today, so no overnight restoration scene to suppress.", LogLevel.Trace);
        }

        private static CoreSeason NextSeason(CoreSeason s) => s switch
        {
            CoreSeason.Spring => CoreSeason.Summer,
            CoreSeason.Summer => CoreSeason.Fall,
            CoreSeason.Fall => CoreSeason.Winter,
            _ => CoreSeason.Spring
        };
    }
}
