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
using TheLongestYear.Donations;
using TheLongestYear.Integration;
using TheLongestYear.Loop;

namespace TheLongestYear.UI
{
    internal sealed partial class ShrinePreviewMenu
    {
        // ------------------------------------------------------------------ input

        public override void snapToDefaultClickableComponent()
        {
            int tabIndex = _tabOrder.IndexOf(_tab);
            currentlySnappedComponent = tabIndex >= 0 && tabIndex < _tabs.Count ? _tabs[tabIndex] : getComponentWithID(RowIdBase);
            snapCursorToCurrentSnappedComponent();
        }

        /// <summary>Controller up/down on a row (Celjhyn, Nexus posts, 2026-11-07: down never left
        /// the first row, because no row had a down neighbour). Steps through the visible rows,
        /// scrolls the list at its ends, and goes back to the current tab from the top.</summary>
        protected override void customSnapBehavior(int direction, int oldRegion, int oldID)
        {
            const int Up = 0, Down = 2;
            int slot = oldID - RowIdBase;
            if (slot < 0 || slot >= _rowsPerPage)
                return;
            int visible = Math.Min(_rowsPerPage, _rows.Count - _scrollIndex);
            if (direction == Down)
            {
                if (slot + 1 < visible) currentlySnappedComponent = getComponentWithID(oldID + 1);
                else Scroll(+1);
            }
            else if (direction == Up)
            {
                if (slot > 0) currentlySnappedComponent = getComponentWithID(oldID - 1);
                else if (_scrollIndex > 0) Scroll(-1);
                else
                {
                    int tabIndex = _tabOrder.IndexOf(_tab);
                    currentlySnappedComponent = tabIndex >= 0 && tabIndex < _tabs.Count ? _tabs[tabIndex] : currentlySnappedComponent;
                }
            }
        }

        public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons b)
        {
            if (b == Microsoft.Xna.Framework.Input.Buttons.Y && TryPinSnappedRow())
                return;
            if (b == Microsoft.Xna.Framework.Input.Buttons.LeftShoulder) { StepTab(-1); return; }
            if (b == Microsoft.Xna.Framework.Input.Buttons.RightShoulder) { StepTab(+1); return; }
            if (b == Microsoft.Xna.Framework.Input.Buttons.A && currentlySnappedComponent != null)
            {
                int id = currentlySnappedComponent.myID;
                if (id >= TabIdBase && id < TabIdBase + _tabs.Count) { SetTab(_tabOrder[id - TabIdBase]); return; }
                if (id == RestartButtonId && _restartButton != null) { RequestRestart(); return; }
                if (id == ScrollUpId) { Scroll(-1); return; }
                if (id == ScrollDownId) { Scroll(+1); return; }
                if (id >= RowIdBase && id < RowIdBase + _rowsPerPage)
                {
                    int idx = _scrollIndex + (id - RowIdBase);
                    if (idx < _rows.Count) ActivateRow(_rows[idx]);
                    return;
                }
            }
            base.receiveGamePadButton(b);
        }

        /// <summary>The shoulder buttons: the tab beside the open one, wrapping at both ends (mjlol73).
        /// The cursor goes to it only with controller-style menus on; a free cursor stays put.</summary>
        private void StepTab(int step)
        {
            int count = _tabOrder.Count;
            SetTab(_tabOrder[(_tabOrder.IndexOf(_tab) + step + count) % count]);
            if (GameMovesSnap) snapToDefaultClickableComponent();
        }

        public override void receiveScrollWheelAction(int direction)
        {
            base.receiveScrollWheelAction(direction);
            Scroll(direction > 0 ? -1 : +1);
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound);   // handles the close button
            for (int i = 0; i < _tabs.Count; i++)
            {
                if (_tabs[i].containsPoint(x, y)) { SetTab(_tabOrder[i]); return; }
            }
            if (_restartButton != null && _restartButton.containsPoint(x, y)) { RequestRestart(); return; }
            if (_tab == ShrineTab.Donate) { DonateClick(x, y); return; }
            if (_scrollUp.containsPoint(x, y)) { Scroll(-1); return; }
            if (_scrollDown.containsPoint(x, y)) { Scroll(+1); return; }

            for (int i = 0; i < _rowsPerPage; i++)
            {
                int idx = _scrollIndex + i;
                if (idx >= _rows.Count) break;
                Row row = _rows[idx];
                int rowY = _listY + i * RowHeight;
                if (row.Kind == RowKind.LockedToggle && _rowSlots[i].containsPoint(x, y))
                {
                    ActivateRow(row);
                    return;
                }
                // With controller-style menus the cursor sits on the snapped row, not on its Buy
                // button, and a screen reader's click key clicks there: the row stands for its button.
                bool onSnappedRow = GameMovesSnap && currentlySnappedComponent?.myID == RowIdBase + i
                    && _rowSlots[i].containsPoint(x, y);
                if ((HasButton(row) || HasFocusButton(row) || HasSwitch(row)) && (onSnappedRow || BoostButtonBounds(rowY).Contains(x, y)))
                {
                    ActivateRow(row);
                    return;
                }
            }
        }

        private static bool GameMovesSnap => Game1.options.snappyMenus && Game1.options.gamepadControls;

        /// <summary>Game tick of the last row activation. One gamepad A press arrives as both a
        /// button and a synthesized click at the snapped row in the same tick, and must act once.</summary>
        private int _lastActivateTick = -1;

        /// <summary>Gamepad A / click on a row: toggle a Locked section, buy a boost or buy a focus card.</summary>
        private void ActivateRow(Row row)
        {
            if (Game1.ticks == _lastActivateTick) return;
            _lastActivateTick = Game1.ticks;
            if (row.Kind == RowKind.LockedToggle)
            {
                if (!_expandedLocked.Remove(row.Category)) _expandedLocked.Add(row.Category);
                Game1.playSound("shwip");
                BuildRows();
                ClampScroll();
                return;
            }
            if (HasSwitch(row))
            {
                FlipSwitch(row);
                return;
            }
            if (row.Kind == RowKind.FocusCard)
            {
                BuyFocus(row);
                return;
            }
            if (!HasButton(row) || StateOf(row) != BoostRowState.Buy) return;
            _buyBoost(row.Boost.Id, row.Skill);   // sound, HUD and logging all live in the callback
            BuildRows();                          // the row's control flips to Active on success
            ClampScroll();
        }

        /// <summary>Close the shrine and hand over to the mod's yes/no. The question box would
        /// replace this menu anyway; closing first keeps the hand-off clean. Answering No reopens
        /// the shrine (RunController.AskVoluntaryRestart).</summary>
        private void RequestRestart()
        {
            Game1.playSound("smallSelect");
            exitThisMenuNoSound();
            _requestRestart();
        }

        public override void performHoverAction(int x, int y)
        {
            base.performHoverAction(x, y);
            _hoverText = "";
            if (_tab == ShrineTab.Donate) { DonateHover(x, y); return; }

            foreach (var (bounds, item, price, name) in _cartCells)
            {
                if (bounds.Contains(x, y))
                {
                    _hoverText = CartItemText(name, price);
                    return;
                }
            }
            foreach (var (bounds, day) in _weatherCells)
            {
                if (bounds.Contains(x, y))
                {
                    _hoverText = WeatherDayText(day);
                    return;
                }
            }

            for (int i = 0; i < _rowsPerPage; i++)
            {
                int idx = _scrollIndex + i;
                if (idx >= _rows.Count) break;
                if (_rows[idx].Tooltip != null && _rowSlots[i].containsPoint(x, y))
                {
                    _hoverText = RowHoverText(_rows[idx]);
                    return;
                }
            }
        }

        private static string CartItemText(string name, int price)
            => Strings.Get("menu.shrine-preview.cart-item-hover", new Dictionary<string, string>
            {
                ["name"] = name,
                ["price"] = price.ToString(),
            });

        private static string WeatherDayText(ForecastDay day)
            => Strings.Get("menu.shrine-preview.weather-day-hover", new Dictionary<string, string>
            {
                ["day"] = day.DayOfMonth.ToString(),
                ["weather"] = WeatherIcons.Label(day.Weather),
            });

        private string RowHoverText(Row row) => row.Tooltip + PinnedSuffix(row);
    }
}
