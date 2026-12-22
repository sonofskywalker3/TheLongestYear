using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewValley;
using StardewValley.BellsAndWhistles;
using StardewValley.Menus;
using TheLongestYear.Core;
using TheLongestYear.Loop;
using CoreSeason = TheLongestYear.Core.Season;

namespace TheLongestYear.UI
{
    internal sealed partial class WeeklyHubMenu
    {
        // ---------- layout ----------

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            RecomputeBoundsAndLayout();
        }

        /// <summary>The compact layout (Jeff, 2026-12-21): used only when the full screen is taller
        /// than the window. No Junimo and no tip lines above the cards, the gaps closed, and the
        /// buttons beside the focus cards when those sit next to the weather calendar.</summary>
        private bool _compact;
        private const int CompactTitleTop = 16;
        private const int CompactTitleBlock = CompactTitleTop + 48 + 12;
        private const int CompactRowGap = 12;
        private const int CompactCardTrim = 28;

        /// <summary>In the compact layout the buttons take the empty corner under the focus cards.</summary>
        private bool ButtonsBesideFocus => _compact && _cartPreviewSlots == 0 && HasFocusStrip && FocusBesideWeather;

        private void RecomputeBoundsAndLayout()
        {
            _compact = false;
            Layout();
            if (height <= Game1.uiViewport.Height) return;
            _compact = true;
            Layout();
        }

        private void Layout()
        {
            int rowGap = _compact ? CompactRowGap : PanelPadding;
            // Weather now reserves a fixed calendar strip (header + number row + icon row); cart
            // (if ever shown) still uses stacked text rows below it.
            int weatherBlockH = _weatherSageSlots > 0 ? (WeatherHeaderH + WeatherNumberRowH + WeatherIconRowH) : 0;
            int cartRowsH = _cartPreviewSlots > 0
                ? (_cartPreviewSlots * PreviewRowHeight) + ((_cartPreviewSlots - 1) * PreviewSpacing)
                : 0;
            int previewBlock = (weatherBlockH > 0 || cartRowsH > 0)
                ? weatherBlockH + (weatherBlockH > 0 && cartRowsH > 0 ? PreviewSpacing : 0) + cartRowsH + rowGap
                : 0;

            int titleBlock = _compact
                ? CompactTitleBlock
                : 24 + (_junimoTexture != null ? JunimoSpriteSize + 12 : 0) + 48 + 32 + 20 + SeasonMultLineHeight;

            width = (CardWidth * 2) + CardSpacing + (PanelPadding * 2);
            // Reserve space for the button row below preview rows / cards: the Bundle Log button, and
            // the reroll button when it is enabled (Randomizer Rerolls is not Off; off by default).
            bool hasReroll = _rand.Rerolls != RerollMode.Off;
            bool hasLog = _openBundleLog != null;
            int rerollBlock = (hasReroll || hasLog) && !ButtonsBesideFocus ? RerollButtonHeight + 24 : 0;
            int heightWithoutShortBand = titleBlock + CardHeight + previewBlock + SeasonBandHeight() + FocusBandHeight() + rerollBlock + PanelPadding;
            FitShortBand(heightWithoutShortBand);
            height = heightWithoutShortBand + ShortBandHeight();

            xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
            yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;

            int cardsY = yPositionOnScreen + titleBlock;
            int cardsLeftX = xPositionOnScreen + PanelPadding;
            int cardsRightX = cardsLeftX + CardWidth + CardSpacing;

            _leftCard = new ClickableComponent(new Rectangle(cardsLeftX, cardsY, CardWidth, CardHeight),
                _offer.Count > 0 ? ThemeDisplay.Name(_offer[0]) : "left-card")
            {
                myID = CardIdLeft,
                rightNeighborID = CardIdRight,
                downNeighborID = FirstRowIdBelowCards() != -1 ? FirstRowIdBelowCards() : (hasReroll ? RerollButtonId : hasLog ? LogButtonId : -1)
            };
            _rightCard = new ClickableComponent(new Rectangle(cardsRightX, cardsY, CardWidth, CardHeight),
                _offer.Count > 1 ? ThemeDisplay.Name(_offer[1]) : "right-card")
            {
                myID = CardIdRight,
                leftNeighborID = CardIdLeft,
                downNeighborID = FirstRowIdBelowCards() != -1 ? FirstRowIdBelowCards() : (hasLog ? LogButtonId : hasReroll ? RerollButtonId : -1)
            };

            _weatherRows.Clear();
            _cartRows.Clear();

            int rowX = xPositionOnScreen + PanelPadding;
            int rowWidth = width - (PanelPadding * 2);
            // The bundles still short for the season sit straight under the cards; everything below moves down.
            LayoutShortBundles(cardsY + CardHeight);
            LayoutSeasonBoxes(cardsY + CardHeight + ShortBandHeight());
            int belowCards = cardsY + CardHeight + ShortBandHeight() + SeasonBandHeight();
            int rowY = belowCards + rowGap;

            // Weather is now a non-interactive calendar block (day-number row + icon row), matching
            // the planning-shrine board — not stacked text rows. Reserve its strip, then cart rows
            // (if any) flow below it.
            _weatherBlockX = rowX;
            _weatherCells.Clear();
            if (_weatherSageSlots > 0)
            {
                _weatherBlockY = rowY;
                // Hover bounds span the number + icon rows of each day column (matches the shrine
                // board), so the draw loop and the hover hit-test stay in lockstep.
                int numY = _weatherBlockY + WeatherHeaderH;
                for (int i = 0; i < _weatherForecast.Length; i++)
                {
                    int cellX = _weatherBlockX + i * WeatherCellWidth;
                    var bounds = new Rectangle(cellX, numY, WeatherCellWidth, WeatherNumberRowH + WeatherIconRowH);
                    _weatherCells.Add((bounds, _weatherForecast[i]));
                }
                rowY += WeatherHeaderH + WeatherNumberRowH + WeatherIconRowH + PreviewSpacing;
            }
            else
            {
                _weatherBlockY = -1;
            }

            for (int i = 0; i < _cartPreviewSlots; i++)
            {
                var row = new ClickableComponent(new Rectangle(rowX, rowY, rowWidth, PreviewRowHeight),
                    "cart-" + i)
                {
                    myID = CartIdBase + i,
                    upNeighborID = i == 0
                        ? (_weatherSageSlots > 0
                            ? (WeatherIdBase + _weatherSageSlots - 1)
                            : CardIdLeft)
                        : (CartIdBase + i - 1),
                    downNeighborID = i == _cartPreviewSlots - 1 ? -1 : (CartIdBase + i + 1)
                };
                _cartRows.Add(row);
                rowY += PreviewRowHeight + PreviewSpacing;
            }

            // The focus cards: beside the weather calendar, or in their own band under the cards
            // (after the calendar and any cart rows when those are drawn).
            LayoutFocusStrip(_weatherSageSlots > 0 || _cartPreviewSlots > 0 ? rowY : belowCards + FocusBandGap);

            // Reroll debug button — centred horizontally, sits in the bottom strip of the
            // panel just above its border. Lets the playtester cycle through theme offers
            // without resetting the run. Not gameplay-balanced; QA-only, gated behind
            // Randomizer Rerolls not being Off (off by default). When disabled it isn't built or added,
            // so receiveLeftClick / DrawRerollButton (both null-guarded) skip it entirely.
            // The Bundle Log button sits beside it; the pair is centred together.
            int buttonY = yPositionOnScreen + height - RerollButtonHeight - 16;
            int logWidth = Math.Max(RerollButtonWidth, (int)Game1.smallFont.MeasureString(LogButtonLabel).X + 48);
            int rowWidthButtons = (hasReroll ? RerollButtonWidth : 0) + (hasLog ? logWidth : 0) + (hasReroll && hasLog ? ButtonGap : 0);
            int buttonX = xPositionOnScreen + (width - rowWidthButtons) / 2;
            if (ButtonsBesideFocus)
            {
                buttonY = _weatherBlockY + WeatherHeaderH + WeatherNumberRowH + WeatherIconRowH - RerollButtonHeight;
                buttonX = xPositionOnScreen + width - PanelPadding - rowWidthButtons;
            }
            if (hasReroll)
            {
                _rerollButton = new ClickableComponent(
                    new Rectangle(buttonX, buttonY, RerollButtonWidth, RerollButtonHeight),
                    "reroll")
                {
                    myID = RerollButtonId,
                    upNeighborID = CardIdLeft,
                    rightNeighborID = hasLog ? LogButtonId : -1,
                };
                buttonX += RerollButtonWidth + ButtonGap;
            }
            else
            {
                _rerollButton = null;
            }
            _logButton = hasLog
                ? new ClickableComponent(new Rectangle(buttonX, buttonY, logWidth, RerollButtonHeight), "bundle-log")
                {
                    myID = LogButtonId,
                    upNeighborID = _offer.Count > 1 ? CardIdRight : CardIdLeft,
                    leftNeighborID = hasReroll ? RerollButtonId : -1,
                }
                : null;

            allClickableComponents = new List<ClickableComponent>();
            allClickableComponents.Add(_leftCard);
            allClickableComponents.Add(_rightCard);
            allClickableComponents.AddRange(_cartRows);
            if (_rerollButton != null)
                allClickableComponents.Add(_rerollButton);
            if (_logButton != null)
                allClickableComponents.Add(_logButton);

            _leftCountShrink = ComputeBonusIconBounds(_leftCard, _leftBonus, _leftFullAsks, _leftBonusBounds);
            _rightCountShrink = ComputeBonusIconBounds(_rightCard, _rightBonus, _rightFullAsks, _rightBonusBounds);
        }

        /// <summary>Bonus icon row sits at the bottom of the card, centred horizontally on the drawn
        /// sprites, whose centres the counts share; spacing from <see cref="PlanBonusRow"/>.
        /// Returns the factor the card's counts are drawn at.</summary>
        private float ComputeBonusIconBounds(ClickableComponent card, List<Item> items, List<int?> fullAsks, List<Rectangle> bounds)
        {
            bounds.Clear();
            if (card == null || items.Count == 0) return 1f;

            IconCountRow.Plan plan = PlanBonusRow(items, fullAsks);
            float left = card.bounds.X + (card.bounds.Width - plan.Width) / 2f;
            int y = card.bounds.Y + card.bounds.Height - BonusBottomMargin - BonusIconSize;
            foreach (float centre in plan.Centres)
                bounds.Add(new Rectangle((int)(left + centre) - IconFrameCentre, y, BonusIconSize, BonusIconSize));
            return plan.Shrink;
        }

        private int FirstRowIdBelowCards()
        {
            // Weather is a non-interactive calendar now; only cart rows (if any) are snap targets.
            if (_cartPreviewSlots > 0) return CartIdBase;
            return -1;
        }

        public override void snapToDefaultClickableComponent()
        {
            currentlySnappedComponent = _leftCard;
            this.snapCursorToCurrentSnappedComponent();
        }
    }
}
