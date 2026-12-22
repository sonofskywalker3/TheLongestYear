using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using TheLongestYear.Core;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.UI
{
    /// <summary>
    /// The items to look for this week, in one row under the cards (Celjhyn, Nexus posts 2026-11-22:
    /// easy to get deep into a week without checking which bundles the season needs). One icon per
    /// item on an open line of a bundle the season's gate still needs something from, when the item
    /// can be had this week, and the Vault's coin while its gate is unmet; hovering an icon names the
    /// item and each bundle it is for. Jeff, 2026-12-01: the first version listed every bundle still
    /// short (28 in Spring, "focus on ones that are week appropriate"), and its bundle-colour icons
    /// could not be told apart ("I'd prefer a subset of 'items to look for this week'"). Read once
    /// when the screen opens. Icons past the row's end are counted in a "+N more" note; the Bundle
    /// Log button opens the full log. Not shown on the day-28 screen, which picks for the month
    /// after, nor when the row would push the screen off a small display.
    /// </summary>
    internal sealed partial class WeeklyHubMenu
    {
        private const int ShortIconSize = 32;
        private const int ShortIconGap = 6;
        private const int ShortBandGap = 8;
        private const int ShortLabelGap = 12;
        /// <summary>Space the whole screen keeps clear of the display's edge before the row is dropped.</summary>
        private const int ShortViewportMargin = 16;

        private const string JunimoNoteTexture = "LooseSprites\\JunimoNote";
        /// <summary>The gold coin in Cursors, as the Bundle Log's Vault row draws it.</summary>
        private static readonly Rectangle ShortCoinSource = new Rectangle(280, 410, 16, 16);

        /// <summary>One icon: the item to look for (null = the Vault's coin) and its hover text, the
        /// item's name first. Bundle colours were not told apart (six greens in one row; Jeff,
        /// 2026-12-01: "I'd prefer a subset of 'items to look for this week'").</summary>
        private sealed record ShortBundle(Item Item, string Hover);

        private readonly List<ShortBundle> _shortBundles = new List<ShortBundle>();
        private readonly List<Rectangle> _shortBounds = new List<Rectangle>();
        private int _shortBandY = -1;
        private bool _shortHidden;
        private string _shortMore = "";

        /// <summary>Height the row takes under the cards; 0 with nothing short or no room for it.</summary>
        private int ShortBandHeight() => _shortBundles.Count == 0 || _shortHidden ? 0 : ShortBandGap + ShortIconSize;

        /// <summary>Decide whether the row fits: <paramref name="heightWithoutIt"/> is the screen's
        /// height with no row. A screen that would not fit the display leaves it out.</summary>
        private void FitShortBand(int heightWithoutIt)
            => _shortHidden = _shortBundles.Count > 0
               && heightWithoutIt + ShortBandGap + ShortIconSize > Game1.uiViewport.Height - ShortViewportMargin;

        private void LoadShortBundles()
        {
            _shortBundles.Clear();
            // Year 2 has no board to look for: its season boxes stand here.
            if (_isPreSelectForNextMonth || _run == null || _seasonBoxes != null)
                return;
            try
            {
                _shortBundles.AddRange(ShortBundleIcons(CanHaveThisWeek, vault: true));
                _monitor.Log($"Planning hub: {_shortBundles.Count} item(s) to look for this week: " +
                    string.Join(" | ", _shortBundles.Select(s => s.Hover.Replace("\n", " / "))), StardewModdingAPI.LogLevel.Trace);
            }
            catch (Exception ex)
            {
                TheLongestYear.Loop.PatchLog.TraceOnce("hub-short-bundles",
                    $"Planning hub: the bundles still short could not be read ({ex.GetType().Name}: {ex.Message}); the row is left out.");
                _shortBundles.Clear();
            }
        }

        /// <summary>The items to look for: every open line <paramref name="line"/> accepts in a bundle
        /// the season's gate still needs something from, one icon per item (the exact item the board
        /// asks, so a flavored line shows its fruit or fish), in the Bundle Log's order. The hover names
        /// the item and each bundle it is for. With <paramref name="vault"/>, the Vault's coin comes
        /// first while its gate is unmet.</summary>
        private List<ShortBundle> ShortBundleIcons(Func<BundleRequirement, BundleSlot, bool> line, bool vault)
        {
            var icons = new List<ShortBundle>();
            CoreSeason season = _run.Season;
            SlotLedger donated = _run.DonatedLedger();

            int vaultCount = TheLongestYear.Integration.VaultBundleMap.Count();
            if (vault && !VaultRules.IsVaultGateSatisfied(season, _run, vaultCount))
            {
                int owed = Math.Max(1, VaultRules.RequiredPaid(season, vaultCount) - VaultRules.PaidCount(_run));
                icons.Add(new ShortBundle(null,
                    Strings.Get("menu.goals.bus-repair") + "\n" + NeedsLine(season, owed) + "\n" + Strings.Get("menu.goals.vault-hover-unmet")));
            }

            var order = new List<string>();
            var items = new Dictionary<string, (Item Item, List<string> Bundles)>(StringComparer.Ordinal);
            foreach (BundleRequirement bundle in _runController.Requirements
                .OrderBy(r => r.Theme).ThenBy(r => r.Name, StringComparer.Ordinal))
            {
                (int count, IReadOnlyList<string> _) = bundle.MissingForSeason(season, donated);
                if (count <= 0) continue;
                foreach (BundleSlot slot in bundle.Slots)
                {
                    if (donated.IsFilled(bundle.BundleIndex, slot.IngredientIndex) || !line(bundle, slot)) continue;
                    Item item = ExactItem(bundle, slot);
                    if (item == null) continue;
                    string key = item.QualifiedItemId + "|" + item.DisplayName;
                    if (!items.TryGetValue(key, out var entry))
                    {
                        entry = (item, new List<string>());
                        items[key] = entry;
                        order.Add(key);
                    }
                    string forBundle = Strings.Get("goal.bundle-line", new Dictionary<string, string> { ["bundle"] = bundle.Name })
                        + " " + NeedsLine(season, count);
                    if (!entry.Bundles.Contains(forBundle)) entry.Bundles.Add(forBundle);
                }
            }
            foreach (string key in order)
            {
                (Item item, List<string> bundles) = items[key];
                icons.Add(new ShortBundle(item, item.DisplayName + "\n" + string.Join("\n", bundles)));
            }
            return icons;
        }

        /// <summary>The exact item a line asks (a flavored line names its fruit or fish); null when the
        /// id cannot be read.</summary>
        private Item ExactItem(BundleRequirement bundle, BundleSlot slot)
        {
            try
            {
                Item exact = TheLongestYear.Loop.SabotageService.CreateExact(
                    slot.ItemId, _runController.BoardFlavorOf(bundle.BundleIndex, slot.IngredientIndex));
                return exact ?? ItemRegistry.Create(slot.ItemId, allowNull: true);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private HashSet<(int Bundle, int Ingredient)> _askable;

        /// <summary>True when the week's goals could ask this line
        /// (<see cref="TheLongestYear.Loop.RunController.AskableLinesThisWeek"/>) and it is something
        /// to look for: an item a shop sells by now is bought, not found (Jeff, 2026-12-01: "leave
        /// off things that you can buy ... like those saplings").</summary>
        private bool CanHaveThisWeek(BundleRequirement bundle, BundleSlot slot)
        {
            _askable ??= _runController.AskableLinesThisWeek(_run.Season, _run.WeekOfYear);
            return _askable.Contains((bundle.BundleIndex, slot.IngredientIndex))
                   && !_runController.SoldInShopBy(BundleParsing.NormalizeItemId(slot.ItemId), _run.WeekOfYear);
        }

        /// <summary>"needs N before Summer 1", the Bundle Log's own badge.</summary>
        private static string NeedsLine(CoreSeason season, int count)
            => season == CoreSeason.Winter
                ? Strings.Get("menu.goals.badge-needs-end", new Dictionary<string, string> { ["count"] = count.ToString() })
                : Strings.Get("menu.goals.badge-needs-before", new Dictionary<string, string>
                {
                    ["count"] = count.ToString(),
                    ["season"] = SeasonGoalsMenu.SeasonName((CoreSeason)((int)season + 1)),
                });

        private string ShortLabel()
            => Strings.Get("menu.hub.short-bundles", new Dictionary<string, string> { ["count"] = _shortBundles.Count.ToString() });

        private void LayoutShortBundles(int bandTop)
        {
            _shortBounds.Clear();
            _shortBandY = -1;
            _shortMore = "";
            if (ShortBandHeight() == 0) return;
            _shortBandY = bandTop + ShortBandGap;
            int left = xPositionOnScreen + PanelPadding + (int)Game1.smallFont.MeasureString(ShortLabel()).X + ShortLabelGap;
            int room = xPositionOnScreen + width - PanelPadding - left;
            int fit = Math.Max(1, (room + ShortIconGap) / (ShortIconSize + ShortIconGap));
            int shown = _shortBundles.Count;
            if (shown > fit)
            {
                // Leave the end of the row for the "+N more" note.
                string widest = Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = _shortBundles.Count.ToString() });
                int noteRoom = (int)Game1.smallFont.MeasureString(widest).X + ShortIconGap;
                shown = Math.Max(1, (room - noteRoom + ShortIconGap) / (ShortIconSize + ShortIconGap));
                _shortMore = Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = (_shortBundles.Count - shown).ToString() });
            }
            for (int i = 0; i < shown; i++)
                _shortBounds.Add(new Rectangle(left + i * (ShortIconSize + ShortIconGap), _shortBandY, ShortIconSize, ShortIconSize));
        }

        private void DrawShortBundles(SpriteBatch b)
        {
            if (_shortBandY < 0) return;
            string label = ShortLabel();
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(xPositionOnScreen + PanelPadding, TextInk.CentredY(Game1.smallFont, label, _shortBandY, ShortIconSize)),
                Game1.textColor);
            for (int i = 0; i < _shortBounds.Count; i++)
            {
                DrawBundleIcon(b, _shortBundles[i], _shortBounds[i]);
            }
            if (_shortMore.Length > 0 && _shortBounds.Count > 0)
                Utility.drawTextWithShadow(b, _shortMore, Game1.smallFont,
                    new Vector2(_shortBounds[^1].Right + ShortIconGap, TextInk.CentredY(Game1.smallFont, _shortMore, _shortBandY, ShortIconSize)),
                    Game1.textColor);
        }

        private string ShortBundleHover(int x, int y)
        {
            for (int i = 0; i < _shortBounds.Count; i++)
                if (_shortBounds[i].Contains(x, y))
                    return _shortBundles[i].Hover;
            return null;
        }
    }
}
