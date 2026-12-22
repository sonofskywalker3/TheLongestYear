using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using TheLongestYear.Core;
using CoreSeason = TheLongestYear.Core.Season;
using TheLongestYear.Core.Day28;

namespace TheLongestYear.Loop
{
    internal sealed partial class RunController
    {
        /// <summary>Open the planning hub for a specific upcoming week. Sunday-night flow passes
        /// <c>Run.WeekOfYear + 1</c> (and a <paramref name="seasonOverride"/> on day 28) so the
        /// offer pool reflects what the player is actually choosing for.</summary>
        public void PresentOffer(int? targetWeekOfYear = null, CoreSeason? seasonOverride = null)
        {
            int week = targetWeekOfYear ?? Run.WeekOfYear;

            if (Run.OfferPresentedWeek == week)
            {
                _monitor.Log($"PresentOffer: already shown for week {week}, skipping.", LogLevel.Trace);
                return;
            }

            var selectionsForOffer = seasonOverride.HasValue
                ? (System.Collections.Generic.IReadOnlyCollection<Theme>)System.Array.Empty<Theme>()
                : Run.SelectedThemesThisMonth;
            WeekOffer plan = OfferPlanFor(week, seasonOverride ?? Run.Season, selectionsForOffer);
            IReadOnlyList<Theme> offer = plan.Cards;
            // Even after the refill from this month's picks the offer can run short: say in the
            // log which gate lines no theme can ask this week, and why (player report, 0.19.97).
            // The one-card week is not short of themes: its card carries the second theme's lines.
            if (plan.MergedWith is Theme merged)
                _monitor.Log(
                    $"Week {week} offer is one card: {offer[0]} and {merged} asked mostly the same lines and no other theme asked different ones, " +
                    $"so {offer[0]} carries both lists.",
                    // Trace: the single card can be the face-down one, which Info never names.
                    LogLevel.Trace);
            else if (offer.Count < SelectionService.OfferSize)
                LogUnaskableGateLines(week, seasonOverride ?? Run.Season, offer, selectionsForOffer);

            // Backstop (khauser13 soft lock): the hub has no close button by design — a forced
            // 1-of-N choice — so an EMPTY offer would hard-lock the player. The month rollover
            // fix in OnRunLoaded removes the known cause (a stale month exhausting all 5 themes),
            // but if any state ever exhausts the pool again, skip the week instead of locking:
            // mark it presented (no theme, no bonus, no liability) and move on.
            if (offer.Count == 0)
            {
                // The loop's focus cards normally come up ahead of the hub. With no hub to open they
                // would wait a week, so deal them now and come back to the empty week after the last.
                if (!seasonOverride.HasValue && week == Run.WeekOfYear && _launcher?.FocusPicksComeFirst() == true)
                {
                    _deferredOffer = (week, seasonOverride);
                    return;
                }
                _monitor.Log(
                    $"Week {week} offer is EMPTY (selected this month: " +
                    $"[{string.Join(",", Run.SelectedThemesThisMonth)}]). Skipping the theme pick " +
                    "this week instead of opening an unclosable hub.",
                    LogLevel.Warn);
                Run.OfferPresentedWeek = week;
                _deferredOffer = null;
                // This week's own offer (not a day-28 pre-pick for next month, which BeginNewMonth
                // clears anyway): end last week's pick, goals and drawback so the week really runs
                // with none of them.
                if (!seasonOverride.HasValue && week == Run.WeekOfYear)
                {
                    Run.SkipWeek();
                    ActiveEffectsProvider.Clear();
                    _questService?.OnThemeSelected();   // drops last week's quest, adds none
                    // Never silent (player report, 0.19.97): no hub opened and the player could
                    // not tell why. Say there is no theme and what the season still needs.
                    ShowNoThemeWeekMessage();
                }
                return;
            }

            string seasonTag = seasonOverride.HasValue ? $" (for {seasonOverride.Value})" : "";
            // The face-down card shows as "?" at Info; the real offer goes to Trace (final review I2).
            RandomizerSettings offerRand = RandomizerForWeekPeek(week);
            // A stored re-roll replaces the seeded pair when the hub opens, so log the pair that will show.
            var restored = Run.RerolledOfferFor(week, RerollExclusions(week, seasonOverride ?? Run.Season, selectionsForOffer));
            var shown = restored ?? offer;
            string restoredTag = restored != null ? " [restored re-roll]" : "";
            bool doubleOffer = IsDoubleWeekOffer(week, shown.Count, prePick: seasonOverride.HasValue);
            _monitor.Log(
                $"Week {week}{seasonTag} selection offer: " +
                $"{string.Join(" OR ", CardMultiplier.OfferLabels(shown, Run.Seed, week, offerRand, doubleOffer))}{restoredTag}{(doubleOffer ? " [double week]" : "")} (opening planning hub).",
                LogLevel.Info);
            if (CardMultiplier.AnySealed(shown.Count, Run.Seed, week, offerRand, doubleOffer))
                _monitor.Log($"Week {week} offer with the face-down card: {string.Join(" OR ", shown)}.", LogLevel.Trace);

            bool opened = _launcher?.OpenWeeklyHub(seasonOverride) ?? false;
            if (opened)
            {
                // Mark the week presented ONLY once the hub is genuinely on screen. Advancing
                // it before a confirmed open (the original bug) marks the week "offered" even
                // when the open was refused, so the day-start guard never re-fires it and the
                // theme picker is lost for the week (2026-06-05 playtest: win → "start a new
                // loop" → no theme picker, because the keep-playing DialogueBox was still the
                // active menu when this ran).
                Run.OfferPresentedWeek = week;
                _deferredOffer = null;
            }
            else
            {
                // Surface busy (menu/cutscene up). Keep OfferPresentedWeek unadvanced and stash
                // the offer; TryDrainDeferredOffer re-attempts it once activeClickableMenu clears.
                _deferredOffer = (week, seasonOverride);
                _monitor.Log(
                    $"Planning hub blocked (a menu/cutscene is up); deferring the week {week} offer to a free tick.",
                    LogLevel.Trace);
            }
        }

        /// <summary>Re-attempt a planning-hub open that <see cref="PresentOffer"/> deferred because
        /// the menu surface was busy. ModEntry's update loop calls this each tick once
        /// <c>Game1.activeClickableMenu</c> is clear; a no-op when nothing is pending.</summary>
        public void TryDrainDeferredOffer()
        {
            if (_deferredOffer is not { } pending)
                return;
            // Clear first so a still-blocked re-open simply re-stashes via PresentOffer rather
            // than looping. The week is not yet marked presented, so PresentOffer's own guard
            // lets the retry through.
            _deferredOffer = null;
            // A deferred offer for a week that's no longer current is garbage (the week rolled
            // over, or a reset replaced the run while it sat pending) — drop it instead of
            // presenting a picker for a week the player is no longer in.
            if (pending.week != Run.WeekOfYear)
            {
                _monitor.Log(
                    $"Dropping stale deferred offer for week {pending.week} (current week {Run.WeekOfYear}).",
                    LogLevel.Trace);
                return;
            }
            PresentOffer(pending.week, pending.season);
        }
    }
}
