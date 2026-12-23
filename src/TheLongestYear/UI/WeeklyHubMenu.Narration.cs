using System.Collections.Generic;
using StardewValley;
using StardewValley.Menus;
using Object = StardewValley.Object;
using TheLongestYear.Core;
using TheLongestYear.Integration;

namespace TheLongestYear.UI
{
    /// <summary>The hub read aloud for a screen reader: everything the panel and the focused card
    /// draw, as text.</summary>
    internal sealed partial class WeeklyHubMenu : INarratedMenu
    {
        public string NarrationIntro()
        {
            var parts = new List<string>
            {
                _double ? Strings.Get("menu.hub.double-week") : Strings.Get("menu.hub.pick-theme"),
                Strings.Get("menu.hub.banking-tip"),
                Strings.Get("menu.hub.season-mult", new Dictionary<string, string> { ["mult"] = SeasonMultiplierDisplay() }),
            };
            if (_weatherForecast.Length > 0)
            {
                var days = new List<string>();
                foreach (ForecastDay day in _weatherForecast)
                    days.Add(Strings.Get("menu.hub.day-label", new Dictionary<string, string>
                    {
                        ["day"] = day.DayOfMonth.ToString(),
                        ["weather"] = WeatherIcons.Label(day.Weather),
                    }));
                parts.Add(Strings.Get("menu.hub.weather-header") + ": " + string.Join(", ", days));
            }
            parts.AddRange(NarrateSeasonBoxes());
            parts.Add(_double ? Strings.Get("narrate.hub.help-double") : Strings.Get("narrate.hub.help"));
            return NarrationText.Sentences(parts);
        }

        /// <summary>The snapped component and the reroll count: a reroll changes both cards in place.</summary>
        public object NarrationFocusKey => (currentlySnappedComponent?.myID ?? -1, _rerollCounter);

        public string NarrateFocus()
        {
            ClickableComponent focus = currentlySnappedComponent;
            if (focus == null) return "";
            if (focus == _leftCard) return NarrateCard(LeftSlot, _leftBonus, _leftFavoured, _leftFullAsks);
            if (focus == _rightCard) return NarrateCard(RightSlot, _rightBonus, _rightFavoured, _rightFullAsks);
            if (focus == _rerollButton) return RerollLabel();
            if (focus == _logButton) return LogButtonLabel;
            return "";
        }

        private string NarrateCard(int slot, List<Item> goals, List<bool> favoured, List<int?> fullAsks)
        {
            if (_offer.Count <= slot)
                return NarrationText.Sentences(CardName(slot, Strings.Get("menu.hub.no-offer")));

            Theme theme = _offer[slot];
            string mult = CardMultiplier.Format(CardMultiplier.ForCard(_run.Seed, OfferWeek, theme, slot, _rand, _double));
            if (IsSealed(slot))
                return NarrationText.Sentences(
                    slot == LeftSlot ? Strings.Get("narrate.hub.card-left-sealed") : Strings.Get("narrate.hub.card-right-sealed"),
                    Strings.Get("menu.hub.mystery-mult", new Dictionary<string, string> { ["mult"] = mult }));

            var parts = new List<string>
            {
                CardName(slot, ThemeDisplay.Name(theme)),
                Strings.Get("narrate.hub.bonus", new Dictionary<string, string>
                    { ["text"] = ThemeModifiers.DisplayNameFor(ThemeModifiers.For(theme).BonusId) }),
                Strings.Get("narrate.hub.drawback", new Dictionary<string, string>
                    { ["text"] = ThemeModifiers.DisplayNameFor(DrawbackFor(slot)) }),
            };
            parts.AddRange(NarrateCardReach(slot));
            if (ShowsMultiplier)
                parts.Add(Strings.Get("menu.hub.card-mult", new Dictionary<string, string> { ["mult"] = mult }));
            parts.Add(goals.Count == 0
                ? Strings.Get("menu.hub.bonus-none")
                : (_runController.IsYearTwo ? Strings.Get("year2.goals-header") : Strings.Get("narrate.hub.bonus-goals")) + " " + NarrateGoals(goals, favoured, fullAsks));
            return NarrationText.Sentences(parts);
        }

        private static string CardName(int slot, string name)
            => slot == LeftSlot
                ? Strings.Get("narrate.hub.card-left", new Dictionary<string, string> { ["name"] = name })
                : Strings.Get("narrate.hub.card-right", new Dictionary<string, string> { ["name"] = name });

        /// <summary>The quality a goal asks for, as a word; empty for normal quality.</summary>
        private static string QualityWord(int quality) => quality switch
        {
            Object.lowQuality => "",
            Object.medQuality => Strings.Get("narrate.quality.1"),
            Object.highQuality => Strings.Get("narrate.quality.2"),
            _ => Strings.Get("narrate.quality.4"),
        };

        /// <summary>"5 Parsnip", "13 gold Wood, normally 27": one line a goal, in icon order, so each is
        /// spoken as its own sentence. The screen's "13 (27)" is heard as two bare numbers (mongalongwen).</summary>
        private static string NarrateGoals(List<Item> goals, List<bool> favoured, List<int?> fullAsks)
        {
            var lines = new List<string>();
            for (int i = 0; i < goals.Count; i++)
            {
                Item item = goals[i];
                if (item == null) continue;
                if (item is HeartGoalIcon)
                {
                    lines.Add(item.DisplayName);
                    continue;
                }
                string count = item.Stack.ToString();
                string line = item.Quality > Object.lowQuality
                    ? Strings.Get("narrate.goal-quality", new Dictionary<string, string>
                        { ["count"] = count, ["quality"] = QualityWord(item.Quality), ["name"] = item.DisplayName })
                    : Strings.Get("narrate.goal", new Dictionary<string, string>
                        { ["count"] = count, ["name"] = item.DisplayName });
                if (i < fullAsks.Count && fullAsks[i] is int full)
                    line += NarrationParts.FullAsk(full);
                if (i < favoured.Count && favoured[i])
                    line += "\n" + Strings.Get("goal.favoured-line");
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }
    }
}
