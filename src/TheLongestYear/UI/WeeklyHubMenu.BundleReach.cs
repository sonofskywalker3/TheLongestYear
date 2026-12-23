using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;

namespace TheLongestYear.UI
{
    /// <summary>
    /// Each card's "Easier" and "Harder" rows (Jeff, 2026-12-01: "on the cards have it show a 'more
    /// difficult' section and an 'easier' section to compare"): the items to look for that its bonus
    /// speeds up and that its drawback slows down. An item is listed when the season's gate still needs
    /// something from its bundle and it is on an open line, obtainable this week, that the modifier bears on
    /// (<see cref="ModifierReach"/>); halved sell prices bear on the Vault. Same icons and hover as
    /// the row under the cards. Not shown on the day-28 screen or on a face-down card. Also a Bundle
    /// Log button beside Re-roll, which opens the full log over this screen.
    /// </summary>
    internal sealed partial class WeeklyHubMenu
    {
        private const int ReachIconSize = 28;
        private const int ReachIconGap = 4;
        private const int ReachRowGap = 4;
        private const int ReachLabelGap = 8;
        /// <summary>Height the card grows by to make room for the two rows.</summary>
        private const int ReachRoom = 40;
        private const int LogButtonId = 5103;
        private const int ButtonGap = 24;

        private sealed record CardReach(List<ShortBundle> Easier, List<ShortBundle> Harder);

        private readonly Dictionary<int, CardReach> _cardReach = new Dictionary<int, CardReach>();
        /// <summary>Icon bounds as last drawn, per card slot, for the hover.</summary>
        private readonly Dictionary<int, List<(Rectangle Bounds, ShortBundle Bundle)>> _reachBounds =
            new Dictionary<int, List<(Rectangle, ShortBundle)>>();

        private readonly Func<IClickableMenu> _openBundleLog;
        private ClickableComponent _logButton;

        private bool ShowsReach => !_isPreSelectForNextMonth && _run != null && !_runController.IsYearTwo;

        private void LoadCardReach()
        {
            _cardReach.Clear();
            _reachBounds.Clear();
            if (!ShowsReach) return;
            for (int slot = 0; slot < _offer.Count; slot++)
            {
                if (IsSealed(slot)) continue;
                try
                {
                    var reach = new CardReach(
                        ReachIcons(ThemeModifiers.For(_offer[slot]).BonusId),
                        ReachIcons(DrawbackFor(slot)));
                    _cardReach[slot] = reach;
                    _monitor.Log($"Planning hub: {ThemeDisplay.Name(_offer[slot])} card, easier {reach.Easier.Count}, harder {reach.Harder.Count}: " +
                        string.Join(" | ", reach.Easier.Concat(reach.Harder).Select(s => s.Hover.Split('\n')[0])), StardewModdingAPI.LogLevel.Trace);
                }
                catch (Exception ex)
                {
                    TheLongestYear.Loop.PatchLog.TraceOnce("hub-card-reach",
                        $"Planning hub: a card's easier and harder bundles could not be read ({ex.GetType().Name}: {ex.Message}); the rows are left out.");
                }
            }
        }

        private List<ShortBundle> ReachIcons(string modifierId)
        {
            ModifierReach reach = ModifierReach.For(modifierId);
            return ShortBundleIcons((bundle, slot) => reach.BearsOnItems && CanHaveThisWeek(bundle, slot) && reach.Bears(FactsOf(slot.ItemId)),
                vault: reach.Vault);
        }

        private HashSet<string> _cropHarvests;

        /// <summary>What the reach rules read about an item: its kind and category, whether a crop
        /// grows it, and whether the mines or forage are its only source.</summary>
        private ItemFacts FactsOf(string itemId)
        {
            _cropHarvests ??= new HashSet<string>(
                (Game1.cropData ?? new Dictionary<string, StardewValley.GameData.Crops.CropData>()).Values
                    .Where(c => !string.IsNullOrEmpty(c?.HarvestItemId))
                    .Select(c => BundleParsing.NormalizeItemId(c.HarvestItemId)),
                StringComparer.Ordinal);
            string id = BundleParsing.NormalizeItemId(itemId);
            int category = ItemRegistry.GetData(id)?.Category ?? 0;
            ItemSourceProfile source = _runController.GoalSourceOf?.Invoke(id) ?? ItemSourceProfile.Open;
            return new ItemFacts(_runController.ItemKindOf(id), category, _cropHarvests.Contains(id), source.MineOnly, source.ForageOnly);
        }

        /// <summary>The two rows on a card, from <paramref name="top"/>. Returns the y under them.</summary>
        private int DrawCardReach(SpriteBatch b, int slot, int left, int top, int right)
        {
            if (!_cardReach.TryGetValue(slot, out CardReach reach)) return top;
            var bounds = new List<(Rectangle, ShortBundle)>();
            _reachBounds[slot] = bounds;
            int y = DrawReachRow(b, Strings.Get("menu.hub.easier"), new Color(34, 110, 34), reach.Easier, left, top, right, bounds);
            return DrawReachRow(b, Strings.Get("menu.hub.harder"), new Color(160, 34, 34), reach.Harder, left, y + ReachRowGap, right, bounds);
        }

        private int DrawReachRow(SpriteBatch b, string label, Color ink, List<ShortBundle> icons, int left, int top, int right,
            List<(Rectangle, ShortBundle)> bounds)
        {
            Utility.drawTextWithShadow(b, label, Game1.smallFont,
                new Vector2(left, TextInk.CentredY(Game1.smallFont, label, top, ReachIconSize)), ink);
            int x = left + (int)Game1.smallFont.MeasureString(label).X + ReachLabelGap;
            if (icons.Count == 0)
            {
                string none = Strings.Get("menu.hub.reach-none");
                Utility.drawTextWithShadow(b, none, Game1.smallFont,
                    new Vector2(x, TextInk.CentredY(Game1.smallFont, none, top, ReachIconSize)), Game1.textColor);
                return top + ReachIconSize;
            }
            int fit = Math.Max(1, (right - x + ReachIconGap) / (ReachIconSize + ReachIconGap));
            int shown = icons.Count;
            string more = "";
            if (shown > fit)
            {
                string widest = Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = icons.Count.ToString() });
                int noteRoom = (int)Game1.smallFont.MeasureString(widest).X + ReachIconGap;
                shown = Math.Max(1, (right - x - noteRoom + ReachIconGap) / (ReachIconSize + ReachIconGap));
                more = Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = (icons.Count - shown).ToString() });
            }
            for (int i = 0; i < shown; i++)
            {
                var r = new Rectangle(x + i * (ReachIconSize + ReachIconGap), top, ReachIconSize, ReachIconSize);
                DrawBundleIcon(b, icons[i], r);
                bounds.Add((r, icons[i]));
            }
            if (more.Length > 0)
                Utility.drawTextWithShadow(b, more, Game1.smallFont,
                    new Vector2(x + shown * (ReachIconSize + ReachIconGap), TextInk.CentredY(Game1.smallFont, more, top, ReachIconSize)),
                    Game1.textColor);
            return top + ReachIconSize;
        }

        private void DrawBundleIcon(SpriteBatch b, ShortBundle bundle, Rectangle r)
        {
            if (bundle.Item != null)
                // drawInMenu centres the sprite in a 64-pixel frame from the point given, whatever the scale.
                bundle.Item.drawInMenu(b, new Vector2(r.Center.X - IconFrameCentre, r.Center.Y - IconFrameCentre),
                    r.Width / 64f, 1f, 0.86f, StackDrawType.Hide, Color.White, false);
            else
                b.Draw(Game1.mouseCursors, r, ShortCoinSource, Color.White);
        }

        private string CardReachHover(int x, int y)
        {
            foreach (List<(Rectangle Bounds, ShortBundle Bundle)> icons in _reachBounds.Values)
                foreach ((Rectangle bounds, ShortBundle bundle) in icons)
                    if (bounds.Contains(x, y))
                        return bundle.Hover;
            return null;
        }

        /// <summary>The card's two rows for the screen reader: the bundle names in each.</summary>
        private IEnumerable<string> NarrateCardReach(int slot)
        {
            if (!_cardReach.TryGetValue(slot, out CardReach reach)) yield break;
            yield return Strings.Get("narrate.hub.easier", new Dictionary<string, string> { ["items"] = ReachNames(reach.Easier) });
            yield return Strings.Get("narrate.hub.harder", new Dictionary<string, string> { ["items"] = ReachNames(reach.Harder) });
        }

        private static string ReachNames(List<ShortBundle> icons)
            => icons.Count == 0 ? Strings.Get("menu.hub.reach-none") : string.Join(", ", icons.Select(i => i.Hover.Split('\n')[0]));

        // ---------- the Bundle Log button ----------

        private string LogButtonLabel => Strings.Get("menu.goals.tab-label");

        private void OpenBundleLog()
        {
            IClickableMenu log = _openBundleLog?.Invoke();
            if (log == null) return;
            SetChildMenu(log);
            Game1.playSound("bigSelect");
        }

        private void DrawLogButton(SpriteBatch b)
        {
            if (_logButton == null) return;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                _logButton.bounds.X, _logButton.bounds.Y, _logButton.bounds.Width, _logButton.bounds.Height,
                Color.White, 1f, false);
            Vector2 size = Game1.smallFont.MeasureString(LogButtonLabel);
            Utility.drawTextWithShadow(b, LogButtonLabel, Game1.smallFont,
                new Vector2(_logButton.bounds.X + (_logButton.bounds.Width - size.X) / 2f,
                    _logButton.bounds.Y + (_logButton.bounds.Height - size.Y) / 2f), Game1.textColor);
        }
    }
}
