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
    /// The bundles still short for this season, under the cards (Celjhyn, Nexus posts 2026-11-22: easy
    /// to get deep into a week without checking which bundles the season needs; Jeff's design,
    /// 2026-11-24): one icon per bundle that the season's gate still needs something from, the Vault
    /// included, and hovering an icon lists what it still needs. The same check the Bundle Log and the
    /// gate use (<see cref="BundleRequirement.MissingForSeason"/>, <see cref="VaultRules"/>), read once
    /// when the screen opens. Not shown on the day-28 screen, which picks for the month after.
    /// </summary>
    internal sealed partial class WeeklyHubMenu
    {
        private const int ShortIconSize = 40;
        private const int ShortIconGap = 8;
        private const int ShortLabelHeight = 28;
        private const int ShortBandGap = 12;
        /// <summary>The names listed in a hover before "+N more".</summary>
        private const int ShortHoverNames = 8;

        private const string JunimoNoteTexture = "LooseSprites\\JunimoNote";
        /// <summary>The gold coin in Cursors, as the Bundle Log's Vault row draws it.</summary>
        private static readonly Rectangle ShortCoinSource = new Rectangle(280, 410, 16, 16);

        private sealed record ShortBundle(Rectangle? NoteSource, string Hover);

        private readonly List<ShortBundle> _shortBundles = new List<ShortBundle>();
        private readonly List<Rectangle> _shortBounds = new List<Rectangle>();
        private Texture2D _junimoNoteTexture;
        private int _shortBandY = -1;

        /// <summary>Height the band takes under the cards; 0 when every bundle is on track.</summary>
        private int ShortBandHeight() => _shortBundles.Count == 0 ? 0
            : ShortBandGap + ShortLabelHeight + ShortRows() * ShortIconSize + (ShortRows() - 1) * ShortIconGap;

        /// <summary>Icons a row holds: the panel is always two cards wide.</summary>
        private static int ShortIconsPerRow()
            => Math.Max(1, (CardWidth * 2 + CardSpacing + ShortIconGap) / (ShortIconSize + ShortIconGap));

        /// <summary>Early in a season most bundles are still short, so the icons wrap.</summary>
        private int ShortRows() => (_shortBundles.Count + ShortIconsPerRow() - 1) / ShortIconsPerRow();

        private void LoadShortBundles()
        {
            _shortBundles.Clear();
            if (_isPreSelectForNextMonth || _run == null)
                return;
            try
            {
                CoreSeason season = _run.Season;
                SlotLedger donated = _run.DonatedLedger();
                IReadOnlyDictionary<string, string> board = Game1.netWorldState?.Value?.BundleData;

                int vaultCount = TheLongestYear.Integration.VaultBundleMap.Count();
                if (!VaultRules.IsVaultGateSatisfied(season, _run, vaultCount))
                {
                    int owed = Math.Max(1, VaultRules.RequiredPaid(season, vaultCount) - VaultRules.PaidCount(_run));
                    _shortBundles.Add(new ShortBundle(null,
                        Strings.Get("menu.goals.bus-repair") + "\n" + NeedsLine(season, owed) + "\n" + Strings.Get("menu.goals.vault-hover-unmet")));
                }

                foreach (BundleRequirement bundle in _runController.Requirements
                    .OrderBy(r => r.Theme).ThenBy(r => r.Name, StringComparer.Ordinal))
                {
                    (int count, IReadOnlyList<string> ids) = bundle.MissingForSeason(season, donated);
                    if (count <= 0) continue;
                    _shortBundles.Add(new ShortBundle(NoteSourceFor(board, bundle.BundleIndex),
                        bundle.Name + "\n" + NeedsLine(season, count) + "\n" + ItemNames(ids)));
                }
                if (_shortBundles.Count > 0)
                    _junimoNoteTexture ??= Game1.content.Load<Texture2D>(JunimoNoteTexture);
                _monitor.Log($"Planning hub: {_shortBundles.Count} bundle(s) still short this season: " +
                    string.Join(" | ", _shortBundles.Select(s => s.Hover.Replace("\n", " / "))), StardewModdingAPI.LogLevel.Trace);
            }
            catch (Exception ex)
            {
                TheLongestYear.Loop.PatchLog.TraceOnce("hub-short-bundles",
                    $"Planning hub: the bundles still short could not be read ({ex.GetType().Name}: {ex.Message}); the band is left out.");
                _shortBundles.Clear();
            }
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

        private static string ItemNames(IReadOnlyList<string> ids)
        {
            var names = new List<string>();
            foreach (string id in ids.Distinct().Take(ShortHoverNames))
            {
                string name = id;
                try { name = ItemRegistry.GetDataOrErrorItem(id).DisplayName; }
                catch (Exception) { /* an id the registry cannot read shows as written */ }
                names.Add(name);
            }
            int hidden = ids.Distinct().Count() - names.Count;
            if (hidden > 0)
                names.Add(Strings.Get("menu.goals.more", new Dictionary<string, string> { ["count"] = hidden.ToString() }));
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

        private void LayoutShortBundles(int bandTop)
        {
            _shortBounds.Clear();
            _shortBandY = -1;
            if (_shortBundles.Count == 0) return;
            _shortBandY = bandTop + ShortBandGap;
            int left = xPositionOnScreen + PanelPadding;
            int perRow = ShortIconsPerRow();
            for (int i = 0; i < _shortBundles.Count; i++)
                _shortBounds.Add(new Rectangle(
                    left + (i % perRow) * (ShortIconSize + ShortIconGap),
                    _shortBandY + ShortLabelHeight + (i / perRow) * (ShortIconSize + ShortIconGap),
                    ShortIconSize, ShortIconSize));
        }

        private void DrawShortBundles(SpriteBatch b)
        {
            if (_shortBandY < 0) return;
            Utility.drawTextWithShadow(b,
                Strings.Get("menu.hub.short-bundles", new Dictionary<string, string> { ["count"] = _shortBundles.Count.ToString() }),
                Game1.smallFont, new Vector2(xPositionOnScreen + PanelPadding, _shortBandY), Game1.textColor);
            for (int i = 0; i < _shortBounds.Count; i++)
            {
                ShortBundle bundle = _shortBundles[i];
                if (bundle.NoteSource is Rectangle source && _junimoNoteTexture != null)
                    b.Draw(_junimoNoteTexture, _shortBounds[i], source, Color.White);
                else
                    b.Draw(Game1.mouseCursors, _shortBounds[i], ShortCoinSource, Color.White);
            }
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
