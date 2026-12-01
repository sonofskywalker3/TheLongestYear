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
    /// The bundles you can work on this week, in one row under the cards (Celjhyn, Nexus posts
    /// 2026-11-22: easy to get deep into a week without checking which bundles the season needs).
    /// One icon per bundle that the season's gate still needs something from AND that has an open
    /// line whose item can be had this week, the Vault included while its gate is unmet; hovering an
    /// icon names the bundle, what the gate still needs, and those lines. Jeff, 2026-12-01, on the
    /// first version that listed every bundle still short (28 in Spring): "focus on ones that are
    /// week appropriate". The same gate check the Bundle Log uses
    /// (<see cref="BundleRequirement.MissingForSeason"/>, <see cref="VaultRules"/>), read once when
    /// the screen opens. Icons past the row's end are counted in a "+N more" note; the Bundle Log
    /// button opens them all. Not shown on the day-28 screen, which picks for the month after, nor
    /// when the row would push the screen off a small display.
    /// </summary>
    internal sealed partial class WeeklyHubMenu
    {
        private const int ShortIconSize = 32;
        private const int ShortIconGap = 6;
        private const int ShortBandGap = 8;
        private const int ShortLabelGap = 12;
        /// <summary>Space the whole screen keeps clear of the display's edge before the row is dropped.</summary>
        private const int ShortViewportMargin = 16;
        /// <summary>The names listed in a hover before "+N more".</summary>
        private const int ShortHoverNames = 8;

        private const string JunimoNoteTexture = "LooseSprites\\JunimoNote";
        /// <summary>The gold coin in Cursors, as the Bundle Log's Vault row draws it.</summary>
        private static readonly Rectangle ShortCoinSource = new Rectangle(280, 410, 16, 16);

        /// <summary>One bundle icon: its sprite (null = the Vault's coin) and its hover text.</summary>
        private sealed record ShortBundle(Rectangle? NoteSource, string Hover);

        private readonly List<ShortBundle> _shortBundles = new List<ShortBundle>();
        private readonly List<Rectangle> _shortBounds = new List<Rectangle>();
        private Texture2D _junimoNoteTexture;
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
            if (_isPreSelectForNextMonth || _run == null)
                return;
            try
            {
                _shortBundles.AddRange(ShortBundleIcons((_, slot) => CanHaveThisWeek(slot.ItemId), vault: true));
                _monitor.Log($"Planning hub: {_shortBundles.Count} bundle(s) can be worked on this week: " +
                    string.Join(" | ", _shortBundles.Select(s => s.Hover.Replace("\n", " / "))), StardewModdingAPI.LogLevel.Trace);
            }
            catch (Exception ex)
            {
                TheLongestYear.Loop.PatchLog.TraceOnce("hub-short-bundles",
                    $"Planning hub: the bundles still short could not be read ({ex.GetType().Name}: {ex.Message}); the row is left out.");
                _shortBundles.Clear();
            }
        }

        /// <summary>The bundles the season's gate still needs something from that have an open line
        /// <paramref name="line"/> accepts, one icon each, in the Bundle Log's order; the hover lists
        /// those lines. With <paramref name="vault"/>, the Vault comes first while its gate is unmet.</summary>
        private List<ShortBundle> ShortBundleIcons(Func<BundleRequirement, BundleSlot, bool> line, bool vault)
        {
            var icons = new List<ShortBundle>();
            CoreSeason season = _run.Season;
            SlotLedger donated = _run.DonatedLedger();
            IReadOnlyDictionary<string, string> board = Game1.netWorldState?.Value?.BundleData;

            int vaultCount = TheLongestYear.Integration.VaultBundleMap.Count();
            if (vault && !VaultRules.IsVaultGateSatisfied(season, _run, vaultCount))
            {
                int owed = Math.Max(1, VaultRules.RequiredPaid(season, vaultCount) - VaultRules.PaidCount(_run));
                icons.Add(new ShortBundle(null,
                    Strings.Get("menu.goals.bus-repair") + "\n" + NeedsLine(season, owed) + "\n" + Strings.Get("menu.goals.vault-hover-unmet")));
            }

            foreach (BundleRequirement bundle in _runController.Requirements
                .OrderBy(r => r.Theme).ThenBy(r => r.Name, StringComparer.Ordinal))
            {
                (int count, IReadOnlyList<string> _) = bundle.MissingForSeason(season, donated);
                if (count <= 0) continue;
                var open = bundle.Slots
                    .Where(slot => !donated.IsFilled(bundle.BundleIndex, slot.IngredientIndex) && line(bundle, slot))
                    .ToList();
                if (open.Count == 0) continue;
                icons.Add(new ShortBundle(NoteSourceFor(board, bundle.BundleIndex),
                    bundle.Name + "\n" + NeedsLine(season, count) + "\n" + LineNames(bundle, open)));
            }
            if (icons.Count > 0)
                _junimoNoteTexture ??= Game1.content.Load<Texture2D>(JunimoNoteTexture);
            return icons;
        }

        /// <summary>True when the item can be had in the week the screen opens (the same test the
        /// week's goals are drawn under).</summary>
        private bool CanHaveThisWeek(string itemId) => _runController.IsObtainableInWeek(itemId, _run.WeekOfYear);

        /// <summary>"needs N before Summer 1", the Bundle Log's own badge.</summary>
        private static string NeedsLine(CoreSeason season, int count)
            => season == CoreSeason.Winter
                ? Strings.Get("menu.goals.badge-needs-end", new Dictionary<string, string> { ["count"] = count.ToString() })
                : Strings.Get("menu.goals.badge-needs-before", new Dictionary<string, string>
                {
                    ["count"] = count.ToString(),
                    ["season"] = SeasonGoalsMenu.SeasonName((CoreSeason)((int)season + 1)),
                });

        /// <summary>The names of <paramref name="lines"/>, each the exact item the board asks (a
        /// flavored line names its fruit or fish, as the cards do), each name once.</summary>
        private string LineNames(BundleRequirement bundle, IEnumerable<BundleSlot> lines)
        {
            var names = new List<string>();
            foreach (BundleSlot slot in lines)
            {
                string name = slot.ItemId;
                try
                {
                    Item exact = TheLongestYear.Loop.SabotageService.CreateExact(
                        slot.ItemId, _runController.BoardFlavorOf(bundle.BundleIndex, slot.IngredientIndex));
                    name = exact?.DisplayName ?? ItemRegistry.GetDataOrErrorItem(slot.ItemId).DisplayName;
                }
                catch (Exception) { /* an id that cannot be read shows as written */ }
                if (!names.Contains(name)) names.Add(name);
            }
            int hidden = names.Count - ShortHoverNames;
            if (hidden > 0)
            {
                names.RemoveRange(ShortHoverNames, hidden);
                names.Add(Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = hidden.ToString() }));
            }
            return string.Join(", ", names);
        }

        /// <summary>The bundle's own sprite on the Junimo note, by its colour (Bundle.cs: the board's
        /// fourth field picks one of the note's 16-pixel bundle sprites).</summary>
        private static Rectangle? NoteSourceFor(IReadOnlyDictionary<string, string> board, int bundleIndex)
        {
            const int ColorField = 3;
            if (board != null)
                foreach (KeyValuePair<string, string> entry in board)
                {
                    string[] key = entry.Key.Split('/');
                    if (key.Length < 2 || !int.TryParse(key[1], out int index) || index != bundleIndex)
                        continue;
                    string[] fields = entry.Value.Split('/');
                    if (fields.Length > ColorField && int.TryParse(fields[ColorField], out int color))
                        return new Rectangle(color * 256 % 512, 244 + color * 256 / 512 * 16, 16, 16);
                }
            return new Rectangle(0, 244, 16, 16);
        }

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
                ShortBundle bundle = _shortBundles[i];
                if (bundle.NoteSource is Rectangle source && _junimoNoteTexture != null)
                    b.Draw(_junimoNoteTexture, _shortBounds[i], source, Color.White);
                else
                    b.Draw(Game1.mouseCursors, _shortBounds[i], ShortCoinSource, Color.White);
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
