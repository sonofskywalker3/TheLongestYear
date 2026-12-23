using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Core.YearTwo;
using TheLongestYear.Integration;

namespace TheLongestYear.UI
{
    /// <summary>One of the four things a Year 2 season asks for, as the weekly screen shows it.</summary>
    internal sealed record SeasonBox(string Header, IReadOnlyList<string> Lines, bool Passed);

    /// <summary>
    /// Year 2: four boxes under the theme cards (Jeff picked the layout, 2026-12-22), in place of the
    /// items the year 1 board asks for. A part the story has not explained yet is a header and ???.
    /// </summary>
    internal sealed partial class WeeklyHubMenu
    {
        private const int SeasonBandGap = 16;
        private const int SeasonBoxGap = 8;
        private const int SeasonBoxPad = 20;
        private const int SeasonBoxLines = 3;   // the header and two lines
        private const int SeasonTickScale = 3;
        private static readonly Rectangle TickSource = new(236, 425, 9, 9);

        /// <summary>The boxes for this farm, or null outside Year 2.</summary>
        internal static Func<IReadOnlyList<SeasonBox>> SeasonBoxes = () => null;

        private IReadOnlyList<SeasonBox> _seasonBoxes;
        private int _seasonBandY = -1;

        private static int SeasonLineHeight => Game1.smallFont.LineSpacing;

        private static int SeasonBoxHeight => SeasonBoxLines * SeasonLineHeight + SeasonBoxPad * 2;

        private int SeasonBandHeight() => _seasonBoxes == null ? 0 : SeasonBandGap + SeasonBoxHeight;

        private void LayoutSeasonBoxes(int bandTop) => _seasonBandY = _seasonBoxes == null ? -1 : bandTop + SeasonBandGap;

        private void DrawSeasonBoxes(SpriteBatch b)
        {
            if (_seasonBandY < 0) return;
            int inner = width - PanelPadding * 2;
            int boxWidth = (inner - SeasonBoxGap * (_seasonBoxes.Count - 1)) / _seasonBoxes.Count;
            for (int i = 0; i < _seasonBoxes.Count; i++)
            {
                SeasonBox box = _seasonBoxes[i];
                int x = xPositionOnScreen + PanelPadding + i * (boxWidth + SeasonBoxGap);
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    x, _seasonBandY, boxWidth, SeasonBoxHeight, Color.White, 1f, false);
                int textWidth = boxWidth - SeasonBoxPad * 2;
                DrawFitted(b, box.Header, x + SeasonBoxPad, _seasonBandY + SeasonBoxPad,
                    textWidth - (box.Passed ? TickSource.Width * SeasonTickScale : 0));
                if (box.Passed)
                    b.Draw(Game1.mouseCursors, new Vector2(x + boxWidth - SeasonBoxPad - TickSource.Width * SeasonTickScale, _seasonBandY + SeasonBoxPad),
                        TickSource, Color.White, 0f, Vector2.Zero, SeasonTickScale, SpriteEffects.None, 0.9f);
                for (int line = 0; line < box.Lines.Count; line++)
                    DrawFitted(b, box.Lines[line], x + SeasonBoxPad, _seasonBandY + SeasonBoxPad + (line + 1) * SeasonLineHeight, textWidth);
            }
        }

        /// <summary>One line, shrunk when a translation is wider than its box.</summary>
        private static void DrawFitted(SpriteBatch b, string text, int x, int y, int room)
        {
            float scale = Math.Min(1f, room / Math.Max(1f, Game1.smallFont.MeasureString(text).X));
            Utility.drawTextWithShadow(b, text, Game1.smallFont, new Vector2(x, y), Game1.textColor, scale);
        }

        private IEnumerable<string> NarrateSeasonBoxes()
            => _seasonBoxes == null ? Enumerable.Empty<string>()
                : _seasonBoxes.Select(box => box.Header + ": " + string.Join(", ", box.Lines)
                    + (box.Passed ? ", " + Strings.Get("narrate.hub.season-passed") : ""));

        /// <summary>The boxes in the order Jeff listed them.</summary>
        internal static IReadOnlyList<SeasonBox> BuildSeasonBoxes(SeasonStanding s, ICollection<GatePart> known)
            => new[] { GatePart.Friends, GatePart.SkullCavern, GatePart.Grandpa, GatePart.Morris }.Select(part =>
            {
                bool isKnown = known.Contains(part);
                return new SeasonBox(Header(part), isKnown ? Lines(part, s) : new[] { Strings.Get("year2.box.unknown") }, isKnown && s.Passes(part));
            }).ToList();

        private static string Header(GatePart part) => part switch
        {
            GatePart.Friends => Strings.Get("year2.box.friendship"),
            GatePart.SkullCavern => Strings.Get("year2.box.skull-cavern"),
            GatePart.Grandpa => Strings.Get("year2.box.grandpa"),
            _ => Strings.Get("year2.box.joja"),
        };

        private static IReadOnlyList<string> Lines(GatePart part, SeasonStanding s) => part switch
        {
            GatePart.SkullCavern => new[] { Strings.Get("year2.box.floor", new Dictionary<string, string> { ["held"] = s.Floor.ToString(), ["due"] = s.FloorDue.ToString() }) },
            GatePart.Grandpa => new[]
            {
                Strings.Get("year2.box.level", new Dictionary<string, string> { ["held"] = s.Grandpa.FarmerLevel.ToString(), ["due"] = s.GrandpaDue.FarmerLevel.ToString() }),
                Strings.Get("year2.box.hearts", new Dictionary<string, string> { ["held"] = s.Grandpa.Hearts.ToString(), ["due"] = s.GrandpaDue.Hearts.ToString() }),
            },
            GatePart.Morris => new[] { s.SiteStopped ? Strings.Get("year2.box.stopped") : Strings.Get("year2.box.not-stopped") },
            _ => new[]
            {
                Strings.Get("year2.box.team", new Dictionary<string, string> { ["held"] = s.TeamReady.ToString(), ["due"] = s.TeamDue.ToString() }),
                Strings.Get("year2.box.team-hearts", new Dictionary<string, string> { ["count"] = Team.HeartsDue.ToString() }),
            },
        };
    }
}
