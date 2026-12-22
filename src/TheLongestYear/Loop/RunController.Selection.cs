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
        /// <summary>Select one of this week's offered themes (driven by the UI; debug command + UI).</summary>
        /// <param name="slot">The hub card position the pick came from (0 left, 1 right); it sets
        /// this week's goal multiplier. -1 (console and debug picks) pays 1x.</param>
        /// <param name="mergedWith">The second theme whose lines the hub's single card carried
        /// (<see cref="DistinctOffer"/>). A pick checked against the offer reads it from there.</param>
        public void SelectByName(string themeName, bool skipOfferCheck = false, int slot = -1, Theme? mergedWith = null)
        {
            if (!Enum.TryParse(themeName, ignoreCase: true, out Theme theme))
            {
                _monitor.Log($"Unknown theme '{themeName}'. Options: {string.Join(", ", Enum.GetNames(typeof(Theme)))}.", LogLevel.Warn);
                return;
            }

            // skipOfferCheck = true: invoked from the playtest re-roll path on the hub. The
            // canonical OfferForWeek is seeded-deterministic and reflects only the originally
            // rolled pair, so a rerolled theme would always be rejected here. The reroll path
            // already filters against SelectedThemesThisMonth, so the only invariant we'd
            // lose by skipping is "the theme was in this week's official offer" — by design.
            if (!skipOfferCheck)
            {
                WeekOffer plan = OfferPlanFor(Run.WeekOfYear, Run.Season, Run.SelectedThemesThisMonth);
                IReadOnlyList<Theme> offer = plan.Cards;
                if (!offer.Contains(theme))
                {
                    _monitor.Log($"{theme} is not offered this week. Offer: {string.Join(", ", offer)}.", LogLevel.Warn);
                    return;
                }
                mergedWith = plan.MergedWith;
            }

            // A re-pick or re-roll replaces the goal lines, so the old ones go back to full first.
            RevertWeekDiscount("re-pick");
            Run.Select(theme);
            Run.MergedGoalTheme = mergedWith == theme ? null : mergedWith;
            RandomizerSettings rand = RandomizerForWeekPeek(Run.WeekOfYear);
            Run.CurrentGoalMultiplier = slot < 0 ? 1.0 : CardMultiplier.ForCard(Run.Seed, Run.WeekOfYear, theme, slot, rand);
            CommitSelection();
        }

        /// <summary>Source profile per goal item id, for <see cref="DrawbackConflicts"/>: wired by
        /// ModEntry from the generation's item pools (<see cref="ItemSourceIndex.From"/>). The
        /// default places nothing, so a drawback is never redrawn when the pools are unknown.</summary>
        public Func<string, ItemSourceProfile> GoalSourceOf { get; set; } = _ => ItemSourceProfile.Open;

        /// <summary>True when a walkable shop sells the item by that week (the engine pools' shop
        /// weeks). Set by ModEntry; the weekly screen leaves such items off its "look for" rows.</summary>
        public Func<string, int, bool> SoldInShopBy { get; set; } = (_, _) => false;

        /// <summary>The drawback a card gets for its goal lines: the seeded draw, redrawn when it
        /// would hard-block one of <paramref name="goals"/> (<see cref="RandomPairing"/>). The hub
        /// preview and the committed pick both come through here so the card the player sees is
        /// the card the week gets.</summary>
        public string DrawbackFor(Theme theme, int weekOfYear, bool random, Theme? otherCard, IEnumerable<BonusSlot> goals)
            => RandomPairing.LiabilityFor(Run.Seed, weekOfYear, theme, random, otherCard,
                (goals ?? Array.Empty<BonusSlot>()).Select(g => g.ItemId), GoalSourceOf);

        /// <summary>Draw this week's drawback(s) from the goal lines just sampled. On a double week
        /// both drawbacks run all week, so each is checked against BOTH lists.</summary>
        private void DrawLiabilitiesForSampledGoals()
        {
            if (!Run.CurrentSelection.HasValue) return;
            Theme theme = Run.CurrentSelection.Value;
            bool random = RandomizerForWeekPeek(Run.WeekOfYear).RandomPairings;
            List<BonusSlot> goals = AllWeekGoalSlots();
            if (Run.SecondSelection is Theme second)
            {
                Run.CurrentLiabilityId = DrawbackFor(theme, Run.WeekOfYear, random, second, goals);
                Run.SecondLiabilityId = DrawbackFor(second, Run.WeekOfYear, random, theme, goals);
            }
            else
                Run.CurrentLiabilityId = DrawbackFor(theme, Run.WeekOfYear, random, null, goals);
        }

        /// <summary>Double theme week (spec section 6): take both cards. The first card keeps every
        /// single-pick rule (left slot multiplier, its own drawback); the second gets its own drawback,
        /// right slot multiplier and goal list (minus any line the first card already owns).</summary>
        public void SelectBoth(Theme first, Theme second, bool skipOfferCheck = false)
        {
            if (!skipOfferCheck)
            {
                var offer = OfferFor(Run.WeekOfYear, Run.Season, Run.SelectedThemesThisMonth);
                if (!offer.Contains(first) || !offer.Contains(second))
                {
                    _monitor.Log($"{first} + {second} is not this week's offer. Offer: {string.Join(", ", offer)}.", LogLevel.Warn);
                    return;
                }
            }

            RevertWeekDiscount("re-pick");
            Run.Select(first);
            RandomizerSettings rand = RandomizerForWeekPeek(Run.WeekOfYear);
            Run.CurrentGoalMultiplier = CardMultiplier.ForCard(Run.Seed, Run.WeekOfYear, first, FirstCardSlot, rand, doubleWeek: true);
            Run.SelectSecond(second);
            Run.SecondGoalMultiplier = CardMultiplier.ForCard(Run.Seed, Run.WeekOfYear, second, SecondCardSlot, rand, doubleWeek: true);
            CommitSelection();
        }

        private const int FirstCardSlot = 0, SecondCardSlot = 1;
        private const string ForageOffLiability = "forage_off";

        /// <summary>The shared tail of a pick: consume the offer, sample the goals, set the effects,
        /// add the quest(s) and sweep forage. Run.Select (and SelectSecond on a double week) already ran.</summary>
        private void CommitSelection()
        {
            Theme theme = Run.CurrentSelection.Value;
            // A made pick CONSUMES the week's offer, however it was made (hub card, rerolled
            // card, console). Mark the week presented and drop any deferred re-present for it —
            // otherwise a stale deferred offer (stashed while a picker was already up) drains the
            // moment the pick closes the hub and opens a SECOND picker, whose next pick then
            // overwrites this one (2026-07-09 playtest: picked Farming, ghost picker popped,
            // Mixed overwrote Farming).
            Run.OfferPresentedWeek = Run.WeekOfYear;
            if (_deferredOffer is { } stale && stale.week == Run.WeekOfYear)
                _deferredOffer = null;
            PopulateBonusSlotsForCurrentSelection();
            // The drawback is drawn AFTER the goals are sampled so it can be checked against them:
            // a mines_closed week never asks for a mine fish, a forage_off week never for forage.
            DrawLiabilitiesForSampledGoals();
            var (bonus, liability) = RandomPairing.EffectsFor(Run, theme);
            ActiveEffectsProvider.Set(bonus, liability);
            string liability2 = null;
            if (Run.SecondSelection is Theme second)
            {
                var (bonus2, secondLiability) = RandomPairing.SecondEffectsFor(Run, second);
                liability2 = secondLiability;
                ActiveEffectsProvider.SetSecond(bonus2, liability2);
            }
            ApplyEmptyPoolLiftIfNeeded();
            _monitor.Log(
                $"Selected {theme} (bonus {bonus}, liability {liability}, goal JP {CardMultiplier.Format(Run.CurrentGoalMultiplier)}). " +
                $"Goal slots this week: [{string.Join(", ", Run.CurrentWeekBonusSlots.Select(s => $"{s.ItemId}@{s.BundleName}#{s.IngredientIndex}"))}].",
                LogLevel.Info);
            if (Run.MergedGoalTheme is Theme merged)
                _monitor.Log($"One-card week: {theme}'s goals include {merged}'s lines (the two cards asked mostly the same).", LogLevel.Info);
            if (Run.SecondSelection is Theme also)
                _monitor.Log(
                    $"Double week: also selected {also} (bonus {ActiveEffectsProvider.SecondBonusId}, liability {liability2}, " +
                    $"goal JP {CardMultiplier.Format(Run.SecondGoalMultiplier)}). Second goal slots: " +
                    $"[{string.Join(", ", Run.SecondWeekBonusSlots.Select(s => $"{s.ItemId}@{s.BundleName}#{s.IngredientIndex}"))}].",
                    LogLevel.Info);

            // Surface the weekly theme + bonus checklist as a quest entry.
            _questService?.OnThemeSelected();

            // Sweep already-spawned forage if forage_off just activated — vanilla's day-start
            // spawnObjects already ran on each outdoor location during the load/sleep sequence
            // (well before the player got to the planning hub), so the Harmony prefix on
            // future spawnObjects calls is too late for today's wild forage on the maps.
            if (liability == ForageOffLiability || liability2 == ForageOffLiability)
                SweepExistingForage();
        }

        /// <summary>Sample the per-week goal slots for the current selection and store them on
        /// RunState. Clears the legacy id list so post-migration saves stop carrying it.</summary>
        private void PopulateBonusSlotsForCurrentSelection()
        {
            RevertWeekDiscount("goals re-sampled");
            Run.CurrentWeekBonusSlots.Clear();
            Run.CurrentWeekBonusItems.Clear();
            if (!Run.CurrentSelection.HasValue) return;
            if (IsYearTwo)
            {
                DealYearTwoGoals();
                return;
            }
            // The one-card week (DistinctOffer): the card carries the second theme's lines too.
            // Never on a double week, which takes two cards.
            var sample = SampleSlotsForCard(
                Run.CurrentSelection.Value, Run.SecondSelection.HasValue ? null : Run.MergedGoalTheme, Run.Season, Run.WeekOfYear);
            Run.CurrentWeekBonusSlots.AddRange(sample);
            // Double week: the second card's list, without any line the first card already owns.
            (Run.SecondWeekBonusSlots ??= new System.Collections.Generic.List<BonusSlot>()).Clear();
            if (Run.SecondSelection is Theme second)
            {
                Run.SecondWeekBonusSlots.AddRange(GoalLists.Dedupe(
                    Run.CurrentWeekBonusSlots, SampleSlotsForTheme(second, Run.Season, Run.WeekOfYear)));
                // Dedupe may have taken the second card's favoured line; pick again from what is left.
                MarkFavoured(Run.SecondWeekBonusSlots);
            }
            ApplyWeekDiscount();
            // Random shrine donations: top each list up (only lists that have none, so a reload never re-rolls).
            RollShrineGoals();
        }

        /// <summary>Empty goal pool (everything for this theme already donated): no quest this
        /// week, drawback auto-lifted, no weekly JP bonus (spec 2026-07-09 §3). The
        /// LiabilitySuppressedThisWeek flag doubles as the completion-reward idempotency guard,
        /// so setting it here also prevents a later JP payout.</summary>
        private void ApplyEmptyPoolLiftIfNeeded()
        {
            if (IsYearTwo) return;   // its cards never ask for the board, so an empty board lifts nothing
            LiftFirstListIfEmpty();
            LiftSecondListIfEmpty();
        }

        private void LiftFirstListIfEmpty()
        {
            if (!Run.CurrentSelection.HasValue) return;
            // Shrine goals (Randomizer) keep the list alive: the lift needs both kinds empty.
            if (!ShrineGoalRules.ListIsEmpty(Run.CurrentWeekBonusSlots.Count, ShrineGoalRules.OfList(Run.CurrentWeekShrineGoals, FirstShrineList))) return;
            if (Run.LiabilitySuppressedThisWeek) return;

            Run.LiabilitySuppressedThisWeek = true;
            ActiveEffectsProvider.SuppressLiability();
            // A double week names the theme, since the other list's drawback stays on.
            Game1.addHUDMessage(new HUDMessage(
                Run.IsDoubleWeekSelection
                    ? Strings.Get("hud.nothing-to-donate-named", new Dictionary<string, string> { ["theme"] = ThemeDisplay.Name(Run.CurrentSelection.Value) })
                    : Strings.Get("hud.nothing-to-donate"),
                HUDMessage.newQuest_type));
            _monitor.Log(
                $"Weekly goal pool for {Run.CurrentSelection} is empty (every line it could ask is donated or too big for this week) - " +
                "no quest this week; drawback auto-lifted, no weekly JP bonus.",
                LogLevel.Info);
        }

        /// <summary>Double week: the second list lifts its own drawback when it is empty (every line
        /// it could ask for is donated, or the first card owns them all).</summary>
        private void LiftSecondListIfEmpty()
        {
            if (Run.SecondSelection is not Theme second) return;
            if (!ShrineGoalRules.ListIsEmpty(Run.SecondWeekBonusSlots.Count, ShrineGoalRules.OfList(Run.CurrentWeekShrineGoals, SecondShrineList))) return;
            if (Run.SecondLiabilitySuppressedThisWeek) return;

            Run.SecondLiabilitySuppressedThisWeek = true;
            ActiveEffectsProvider.SuppressSecondLiability();
            Game1.addHUDMessage(new HUDMessage(
                Strings.Get("hud.nothing-to-donate-named", new Dictionary<string, string> { ["theme"] = ThemeDisplay.Name(second) }),
                HUDMessage.newQuest_type));
            _monitor.Log(
                $"Second weekly goal pool for {second} is empty - no second quest; its drawback auto-lifted, no weekly JP bonus for it.",
                LogLevel.Info);
        }

        /// <summary>Day-28 Sunday-night flow: store the player's pick for week 1 of next month.</summary>
        /// <param name="slot">The hub card position (0 left, 1 right); -1 pays 1x. The multiplier is
        /// stored now with the live settings the day-28 hub showed, and applied by BeginNewMonth.</param>
        /// <param name="mergedWith">The second theme whose lines the hub's single card carried, or null.</param>
        public void PreSelectForNextMonth(Theme theme, int slot = -1, Theme? mergedWith = null)
        {
            Run.NextMonthSelection = theme;
            Run.NextMonthMergedGoalTheme = mergedWith == theme ? null : mergedWith;
            Run.NextMonthGoalMultiplier = slot < 0
                ? 1.0
                : CardMultiplier.ForCard(Run.Seed, Run.WeekOfYear + 1, theme, slot, _config.Randomizer ?? new RandomizerSettings());
            _monitor.Log(
                $"Pre-pick set: {theme} will be the week-1 selection of {NextSeason(Run.Season)} " +
                $"(goal JP {CardMultiplier.Format(Run.NextMonthGoalMultiplier)}).",
                LogLevel.Info);
        }
    }
}
