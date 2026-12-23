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
using TheLongestYear.Focus;
using TheLongestYear.Integration;

namespace TheLongestYear.UI
{
    /// <summary>
    /// The Junimo Shrine upgrade shop: spend Junimo Points (mod currency in MetaState) on permanent
    /// upgrades. Built fresh as an IClickableMenu — vanilla ShopMenu's static currency switch is
    /// hardcoded to gold/festival/club/QiGems (ShopMenu.cs:802-812), so reusing it would require
    /// monkey-patching a 2400-line file. A custom menu is the "fix the data" path.
    /// </summary>
    internal sealed partial class JunimoShrineMenu : IClickableMenu
    {
        /// <summary>Keeps the list this menu builds itself. Vanilla rebuilds it from public fields
        /// whenever input switches from mouse back to controller (Game1.CheckGamepadMode), which
        /// finds none of ours and left the controller with nothing to move to until the menu was
        /// reopened (Celjhyn, 2026-11-22). Same fix as WeeklyHubMenu.</summary>
        public override void populateClickableComponentList()
        {
        }

        private const int PanelWidth = 1100;
        private const int PanelHeight = 700;
        private const int TabWidth = 200;
        private const int TabHeight = 44;   // 11 category tabs and the Pinned tab must fit the 700px panel
        private const int TabSpacing = 4;
        private const int RowHeight = 96;
        private const int RowSpacing = 8;
        private const int PanelPadding = 32;

        private const int TabIdBase = 6100;          // one id per UpgradeCategory (11 tabs: 6100..6110)
        private const int PinnedTabId = 6199;        // the Pinned tab, below the category tabs
        private const int RowSlotIdSpan = ScrollUpId - RowIdBase;   // row slot ids never reach the scroll arrows
        private const int RowIdBase = 7000;          // one id per visible row slot
        private const int ScrollUpId = 7900;
        /// <summary>The game's neighbour id meaning "ask customSnapBehavior".</summary>
        private const int CustomSnap = -7777;
        private const int ScrollDownId = 7901;

        // Cached at class load time so the gamepad-button handler doesn't have to recount on every press.
        private static readonly int CategoryCount = Enum.GetValues(typeof(UpgradeCategory)).Length;

        private readonly IMonitor _monitor;
        private readonly MetaStore _store;
        private readonly UpgradePurchaseService _purchases;

        private UpgradeCategory _activeCategory = UpgradeCategory.Loadout;
        private int _scrollIndex;
        private int _rowsPerPage;
        /// <summary>Height of one tab on the strip: a little less than TabHeight with the After the Win tab.</summary>
        private int _tabHeight = TabHeight;

        private readonly List<ClickableTextureComponent> _tabs = new List<ClickableTextureComponent>();
        /// <summary>The category of each tab. A category with nothing to sell on this farm has no tab.</summary>
        private IReadOnlyList<UpgradeCategory> _tabCategories = Array.Empty<UpgradeCategory>();
        private int TabId(int index) => TabIdBase + (int)_tabCategories[index];
        private readonly List<ClickableComponent> _rowSlots = new List<ClickableComponent>();
        private ClickableTextureComponent _scrollUp;
        private ClickableTextureComponent _scrollDown;

        private string _hoverText = "";

        // Green used for the "you already own this" confirmation rows (and their "Owned" label).
        private static readonly Color OwnedGreen = new Color(30, 120, 30);

        /// <summary>One drawn row: a catalog entry plus whether it's an owned-confirmation row
        /// (green, no cost, not clickable) vs. a buyable row.</summary>
        private readonly struct ShrineRow
        {
            public readonly UpgradeDefinition Def;
            public readonly bool Owned;
            /// <summary>Set when the row passes every gate but the kept-building room
            /// (AnimalCapacityRule): drawn greyed with this reason, never bought.</summary>
            public readonly string BlockReason;
            /// <summary>Set on a "your focus" row: the card's theme and its live quote.</summary>
            public readonly FocusTheme? FocusTheme;
            public readonly FocusQuote Quote;
            public ShrineRow(UpgradeDefinition def, bool owned, string blockReason = null)
            { Def = def; Owned = owned; BlockReason = blockReason; FocusTheme = null; Quote = null; BanishSlot = NotBanish; }
            public ShrineRow(UpgradeDefinition def, FocusTheme theme, FocusQuote quote)
            { Def = def; Owned = false; BlockReason = null; FocusTheme = theme; Quote = quote; BanishSlot = NotBanish; }
            /// <summary>Banish rows (JunimoShrineMenu.Banish.cs): <see cref="BanishBuySlot"/> for the
            /// buy row, 0 or 1 for a banish already bought this visit, <see cref="NotBanish"/> otherwise.
            /// Banish rows have no catalog definition (Def is null).</summary>
            public readonly int BanishSlot;
            public const int NotBanish = int.MinValue;
            public const int BanishBuySlot = -1;
            public ShrineRow(int banishSlot)
            { Def = null; Owned = false; BlockReason = null; FocusTheme = null; Quote = null; BanishSlot = banishSlot; }
            public bool Buyable => !Owned && BlockReason == null;
            public bool IsFocus => FocusTheme.HasValue;
            public bool IsBanish => BanishSlot != NotBanish;
        }

        public JunimoShrineMenu(IMonitor monitor, MetaStore store, UpgradePurchaseService purchases, FocusService focus = null, bool banishRows = false)
            : base(0, 0, 0, 0, showUpperRightCloseButton: true)
        {
            _monitor = monitor;
            _store = store;
            // A villager whose first heart came today has no rows yet: take today's hearts first.
            TheLongestYear.Integration.HeartKeepGlue.Refresh(store.State, monitor);
            _purchases = purchases;
            _focus = focus;
            _banishRows = banishRows;
            // The rewind shrine (the one with banish rows) holds what is bought until it closes.
            _purchases.EndVisit();
            if (banishRows) _purchases.BeginRewindVisit();
            RefreshFocusCards();

            // #3 diagnostic: dump what the live tool reach sees the instant the spend shrine opens
            // (default category is Loadout) — distinguishes "leftover basic tool masks the upgrade"
            // from "upgraded tool not in the bag at boundary time" for the missing Keep-tool rows.
            TheLongestYear.Integration.RunReachEvaluator.LogToolSnapshot();

            RecomputeBoundsAndLayout();

            if (Game1.options.snappyMenus && Game1.options.gamepadControls)
                this.snapToDefaultClickableComponent();
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            RecomputeBoundsAndLayout();
        }

        private void RecomputeBoundsAndLayout()
        {
            width = Math.Min(PanelWidth, Game1.uiViewport.Width - 64);
            height = Math.Min(PanelHeight, Game1.uiViewport.Height - 64);
            xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
            yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;

            int listX = xPositionOnScreen + PanelPadding + TabWidth + 16;
            // Title bar, then the budget line and the "Affordable only" toggle above the rows.
            int listY = yPositionOnScreen + 80 + HeaderBandHeight;
            int listWidth = width - (listX - xPositionOnScreen) - PanelPadding;
            int listHeight = height - 80 - HeaderBandHeight - PanelPadding;
            // The last row needs no spacing below it.
            _rowsPerPage = Math.Max(1, (listHeight + RowSpacing) / (RowHeight + RowSpacing));

            // Tabs (vertical strip on the left)
            _tabs.Clear();
            _tabCategories = KeepShopFilter.Tabs(_store.State);
            IReadOnlyList<UpgradeCategory> categories = _tabCategories;
            if (!categories.Contains(_activeCategory)) _activeCategory = categories[0];
            _tabHeight = TabHeight;
            // The panel has room for every category but After the Win at full height.
            if (categories.Contains(UpgradeCategory.AfterWin))
                _tabHeight = (categories.Count * (TabHeight + TabSpacing)) / (categories.Count + 1) - TabSpacing;
            for (int i = 0; i < categories.Count; i++)
            {
                int tabX = xPositionOnScreen + PanelPadding;
                int tabY = yPositionOnScreen + 80 + (i * (_tabHeight + TabSpacing));
                var tab = new ClickableTextureComponent(
                    name: ThemeDisplay.CategoryName(categories[i]),
                    bounds: new Rectangle(tabX, tabY, TabWidth, _tabHeight),
                    label: null,
                    hoverText: ThemeDisplay.CategoryName(categories[i]),
                    texture: Game1.mouseCursors,
                    sourceRect: new Rectangle(16, 368, 16, 16), // simple panel slice — re-skin later
                    scale: 1f)
                {
                    myID = TabId(i),
                    upNeighborID = i == 0 ? -1 : TabId(i - 1),
                    downNeighborID = i == categories.Count - 1 ? PinnedTabId : TabId(i + 1),
                    rightNeighborID = RowIdBase,
                    rightNeighborImmutable = true,
                };
                _tabs.Add(tab);
            }
            _pinnedTabButton = BuildPinnedTab(categories.Count);

            // Row slots (visible window into ByCategory).
            _rowSlots.Clear();
            for (int i = 0; i < _rowsPerPage; i++)
            {
                int rowY = listY + (i * (RowHeight + RowSpacing));
                var slot = new ClickableComponent(new Rectangle(listX, rowY, listWidth - 56, RowHeight),
                    "row-" + i)
                {
                    myID = RowIdBase + i,
                    upNeighborID = CustomSnap,
                    downNeighborID = CustomSnap,
                    leftNeighborID = TabId(0),
                    // Otherwise the game rewrites a row's up and down neighbours to wherever the snap came from.
                    upNeighborImmutable = true,
                    downNeighborImmutable = true,
                };
                _rowSlots.Add(slot);
            }

            // Scroll arrows on the right
            int arrowX = listX + listWidth - 48;
            _scrollUp = new ClickableTextureComponent("scroll-up",
                new Rectangle(arrowX, listY, 44, 48), null, null,
                Game1.mouseCursors, new Rectangle(421, 459, 11, 12), 4f)
            {
                myID = ScrollUpId,
                upNeighborID = AffordableToggleId,
                downNeighborID = ScrollDownId,
                leftNeighborID = RowIdBase
            };
            _scrollDown = new ClickableTextureComponent("scroll-down",
                new Rectangle(arrowX, listY + listHeight - 48, 44, 48), null, null,
                Game1.mouseCursors, new Rectangle(421, 472, 11, 12), 4f)
            {
                myID = ScrollDownId,
                upNeighborID = ScrollUpId,
                leftNeighborID = RowIdBase + _rowsPerPage - 1
            };

            _affordableToggle = BuildAffordableToggle(listX, listWidth, listY - HeaderBandHeight);
            _yearTwoToggle = _store.State.Year2Started ? BuildYearTwoToggle(_affordableToggle) : null;
            _undoButton = BuildUndoButton(listY - HeaderBandHeight);

            this.initializeUpperRightCloseButton();

            // Base populateClickableComponentList uses GetType().GetFields() which defaults to PUBLIC only,
            // so our private fields would be skipped. Build the list ourselves.
            allClickableComponents = new List<ClickableComponent>();
            allClickableComponents.AddRange(_tabs);
            allClickableComponents.Add(_pinnedTabButton);
            allClickableComponents.AddRange(_rowSlots);
            allClickableComponents.Add(_scrollUp);
            allClickableComponents.Add(_scrollDown);
            allClickableComponents.Add(_affordableToggle);
            if (_yearTwoToggle != null) allClickableComponents.Add(_yearTwoToggle);
            allClickableComponents.Add(_undoButton);
            LinkUndoButton();
            if (upperRightCloseButton != null)
                allClickableComponents.Add(upperRightCloseButton);

            ClampScroll();
            // The components above are new objects: keep the snap on the one with the same id, and off
            // a row slot the new size no longer has.
            if (currentlySnappedComponent != null)
            {
                ClickableComponent same = getComponentWithID(currentlySnappedComponent.myID);
                if (same != null) currentlySnappedComponent = same;
                RepairRowSnap();
            }
        }

        /// <summary>The shrine closing ends the visit: what was bought at the rewind shrine takes effect.</summary>
        protected override void cleanupBeforeExit()
        {
            base.cleanupBeforeExit();
            _purchases.EndVisit();
        }

        public override void emergencyShutDown()
        {
            base.emergencyShutDown();
            _purchases.EndVisit();
        }

        public override void snapToDefaultClickableComponent()
        {
            currentlySnappedComponent = _pinnedTab ? _pinnedTabButton
                : _tabs.Count > 0 ? getComponentWithID(TabIdBase + (int)_activeCategory) : null;
            if (currentlySnappedComponent != null)
                this.snapCursorToCurrentSnappedComponent();
        }

        public override void performHoverAction(int x, int y)
        {
            base.performHoverAction(x, y);
            _hoverText = "";
            if (_debugHoverRow >= 0 && _debugHoverRow < _rowSlots.Count)
            {
                x = _rowSlots[_debugHoverRow].bounds.Center.X;
                y = _rowSlots[_debugHoverRow].bounds.Center.Y;
            }

            if (UndoShown && _undoButton.containsPoint(x, y))
            {
                _hoverText = UndoHoverText();
                return;
            }
            IReadOnlyList<ShrineRow> rows = VisibleRows(out _, out _);
            for (int i = 0; i < rows.Count; i++)
            {
                if (_rowSlots[i].containsPoint(x, y))
                {
                    _hoverText = RowHoverText(rows[i]);
                    return;
                }
            }
        }

        /// <summary>A row's tooltip: name, description (with its tier ladder) and its cost or state.</summary>
        private string RowHoverText(ShrineRow row)
        {
            if (row.IsBanish) return BanishHover(row);
            UpgradeDefinition def = row.Def;
            string footer = row.IsFocus
                ? FocusFooter(row)
                : row.Owned
                ? Strings.Get("menu.shrine.owned")
                : row.BlockReason != null
                ? row.BlockReason
                : Strings.Get("menu.shrine.cost", new Dictionary<string, string> { ["cost"] = _purchases.EffectiveCost(def).ToString() });
            footer += PinnedFooter(row);
            return Strings.Get("menu.shrine.hover", new Dictionary<string, string>
            {
                ["name"] = def.DisplayName,
                ["description"] = def.Description + LadderBlock(row),
                ["footer"] = footer,
            });
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound);

            for (int i = 0; i < _tabs.Count; i++)
                if (_tabs[i].containsPoint(x, y)) { SetActiveCategory(_tabCategories[i]); return; }
            if (_pinnedTabButton.containsPoint(x, y)) { ShowPinnedTab(); return; }

            if (_scrollUp.containsPoint(x, y)) { Scroll(-1); return; }
            if (_scrollDown.containsPoint(x, y)) { Scroll(+1); return; }
            if (_affordableToggle.containsPoint(x, y)) { ToggleAffordableOnly(); return; }
            if (_yearTwoToggle?.containsPoint(x, y) == true) { ToggleYearTwoOnly(); return; }
            if (UndoShown && _undoButton.containsPoint(x, y)) { UndoAll(); return; }

            IReadOnlyList<ShrineRow> rows = VisibleRows(out _, out _);
            for (int i = 0; i < rows.Count; i++)
                if (_rowSlots[i].containsPoint(x, y))
                {
                    if (rows[i].Buyable) TryBuy(rows[i]);    // owned and room-blocked rows are display-only
                    return;
                }
        }

        public override void receiveScrollWheelAction(int direction)
        {
            base.receiveScrollWheelAction(direction);
            Scroll(direction > 0 ? -1 : +1);
        }

        /// <summary>Controller up/down on a row: step through the visible rows and scroll the list at
        /// its ends, the same as the planning shrine. Left goes to the tabs.</summary>
        protected override void customSnapBehavior(int direction, int oldRegion, int oldID)
        {
            const int Up = 0, Down = 2;
            int slot = oldID - RowIdBase;
            if (slot < 0 || slot >= _rowsPerPage)
                return;
            int visible = VisibleRows(out int total, out int start).Count;
            if (direction == Down)
            {
                if (slot + 1 < visible) currentlySnappedComponent = getComponentWithID(oldID + 1);
                else if (start + _rowsPerPage < total) Scroll(+1);
            }
            else if (direction == Up)
            {
                if (slot > 0) currentlySnappedComponent = getComponentWithID(oldID - 1);
                else if (start > 0) Scroll(-1);
                else currentlySnappedComponent = _affordableToggle;   // the top row goes up to the toggle
            }
        }

        public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons b)
        {
            if (b == Microsoft.Xna.Framework.Input.Buttons.Y && TryPinSnappedRow())
                return;
            if (b == Microsoft.Xna.Framework.Input.Buttons.LeftTrigger)
            {
                ToggleAffordableOnly();
                return;
            }
            if (b == Microsoft.Xna.Framework.Input.Buttons.RightTrigger)
            {
                UndoAll();
                return;
            }
            if (b == Microsoft.Xna.Framework.Input.Buttons.A && currentlySnappedComponent != null)
            {
                int id = currentlySnappedComponent.myID;
                if (id == AffordableToggleId) { ToggleAffordableOnly(); return; }
                if (id == YearTwoToggleId) { ToggleYearTwoOnly(); return; }
                if (id == UndoButtonId) { UndoAll(); return; }
                if (id >= TabIdBase && id < TabIdBase + CategoryCount) { SetActiveCategory((UpgradeCategory)(id - TabIdBase)); return; }
                if (id == PinnedTabId) { ShowPinnedTab(); return; }
                if (id == ScrollUpId) { Scroll(-1); return; }
                if (id == ScrollDownId) { Scroll(+1); return; }
                if (id >= RowIdBase && id < RowIdBase + _rowsPerPage)
                {
                    IReadOnlyList<ShrineRow> rows = VisibleRows(out _, out _);
                    int slot = id - RowIdBase;
                    if (slot < rows.Count && rows[slot].Buyable) TryBuy(rows[slot]);
                    return;
                }
            }
            base.receiveGamePadButton(b);
        }

        /// <summary>Game tick of the last purchase attempt. With gamepad controls, one A
        /// press dispatches BOTH receiveGamePadButton and a synthesized receiveLeftClick in
        /// the same update tick (areGamePadControlsImplemented() is false); after the first
        /// purchase the bought row disappears and the NEXT tier slides into the same slot,
        /// so the second dispatch bought it too — "buying upgrades maxed possible levels"
        /// (Nexus 1122027: Mine Upgrade 1 + 2 for ~200 JP in one press).</summary>
        private int _lastPurchaseTick = -1;

        private void TryBuy(ShrineRow row)
        {
            if (Game1.ticks == _lastPurchaseTick)
                return; // duplicate dispatch of the same press — see _lastPurchaseTick
            _lastPurchaseTick = Game1.ticks;
            if (row.IsBanish) { ClickBanish(row); return; }
            if (row.IsFocus) BuyFocus(row);
            else _purchases.TryPurchase(row.Def.Id);
            // A plain keep can lower a focus card's price (it kept one of the card's lower rungs),
            // so the focus quotes are taken again. The catalog rows redraw from MetaState next frame.
            RefreshFocusCards();
            _pinnedRowsTick = -1;
            ClampScroll();
            RepairRowSnap();
            LinkUndoButton();
        }

        /// <summary>With a controller, a snap left on a row slot that no longer holds a row (the last
        /// row was bought, or the window shrank) moves to the last row there is, or to the open tab.
        /// From an empty slot A did nothing and up and down could not leave.</summary>
        private void RepairRowSnap()
        {
            if (!Game1.options.snappyMenus || !Game1.options.gamepadControls || currentlySnappedComponent == null)
                return;
            int slot = currentlySnappedComponent.myID - RowIdBase;
            if (slot < 0 || slot >= RowSlotIdSpan)
                return;
            int last = Math.Min(VisibleRows(out _, out _).Count, _rowSlots.Count) - 1;
            if (slot <= last && getComponentWithID(RowIdBase + slot) == currentlySnappedComponent)
                return;
            if (last >= 0) currentlySnappedComponent = getComponentWithID(RowIdBase + Math.Min(slot, last));
            else snapToDefaultClickableComponent();
            snapCursorToCurrentSnappedComponent();
        }

        /// <summary>Debug (tly_openshop &lt;tab&gt; [hoverRow] [scroll]): show a tab, optionally scrolled, and
        /// hover a visible row, so the tab and its tooltip can be screenshotted without a mouse.</summary>
        /// <summary>Row slot the debug command pins the hover to (-1: follow the mouse).</summary>
        private int _debugHoverRow = -1;

        internal void DebugShow(UpgradeCategory category, int hoverRow, int scroll)
        {
            _activeCategory = category;
            _pinnedTab = false;
            DebugShowRows(hoverRow, scroll);
        }

        /// <summary>Debug (tly_openshop pinned [hoverRow] [scroll]): the same for the Pinned tab.</summary>
        internal void DebugShowPinned(int hoverRow, int scroll)
        {
            _pinnedTab = true;
            DebugShowRows(hoverRow, scroll);
        }

        private void DebugShowRows(int hoverRow, int scroll)
        {
            _scrollIndex = scroll;
            ClampScroll();
            _debugHoverRow = hoverRow;
            if (hoverRow >= 0 && hoverRow < _rowSlots.Count)
                performHoverAction(_rowSlots[hoverRow].bounds.Center.X, _rowSlots[hoverRow].bounds.Center.Y);
            IReadOnlyList<ShrineRow> rows = VisibleRows(out int total, out int start);
            _monitor.Log($"tly_openshop: tab {(_pinnedTab ? "Pinned" : _activeCategory.ToString())}, rows {start}..{start + rows.Count - 1} of {total}: " +
                         string.Join(", ", rows.Select(r => r.IsBanish ? "banish" + (r.BanishSlot >= 0 ? $" (pending {r.BanishSlot})" : "") : r.Def.Id +(r.IsFocus ? " (your focus)" : r.Owned ? " (owned)" : r.BlockReason != null ? " (blocked)" : ""))) +
                         (_hoverText.Length > 0 ? "; hover: " + _hoverText.Replace("\n", " / ") : ""),
                LogLevel.Info);
        }

        private void SetActiveCategory(UpgradeCategory category)
        {
            _pinnedTab = false;
            _activeCategory = category;
            _scrollIndex = 0;
            Game1.playSound("smallSelect");
        }

        private void Scroll(int delta)
        {
            int before = _scrollIndex;
            _scrollIndex += delta;
            ClampScroll();
            if (_scrollIndex != before)
                Game1.playSound("shwip");
        }

        /// <summary>
        /// All catalog entries in the active category that should be VISIBLE in the shrine
        /// shop: not owned, prereq satisfied (or no prereq), meta-requirement satisfied
        /// (or no meta-requirement). Chain-locked rows disappear entirely — the player only
        /// sees the next purchasable tier in each chain.
        /// </summary>
        /// <summary>Rows for the active category: buyable keeps first (catalog order), then the
        /// owned-confirmation "leaf" rows (green, no cost) so the player can see what they already
        /// have and read its effect to test it.</summary>
        private IReadOnlyList<ShrineRow> VisibleCatalogForActiveCategory()
        {
            if (_pinnedTab)
                return ApplyAffordableFilter(PinnedRows());
            // Pinned chains lead the tab, above focus and banish rows; suggested keeps follow them.
            // The affordable toggle filters before paging.
            return ApplyAffordableFilter(SuggestedAfterPinned(PinnedFirst(CategoryRows(_activeCategory, everyRow: true))));
        }

        /// <summary>One category's rows in tab order. <paramref name="everyRow"/> adds the rows that are
        /// not something to buy (banish rows, owned rows), which only the category's own tab shows.</summary>
        private List<ShrineRow> CategoryRows(UpgradeCategory category, bool everyRow)
        {
            // "Your focus" rows lead the tab; the plain row for the same upgrade is dropped.
            List<ShrineRow> rows = FocusRows(category, out HashSet<string> focusIds);
            if (everyRow)
                rows.AddRange(BanishRows(category));
            foreach (UpgradeDefinition def in
                KeepShopFilter.BuyableInCategory(category, _store.State, RunReachEvaluator.Meets))
                if (!focusIds.Contains(def.Id))
                    rows.Add(new ShrineRow(def, owned: false, LoanLock.Locks(def.Id) ? Strings.Get("shrine.loan-locked") : null));
            foreach (UpgradeDefinition def in
                KeepShopFilter.RoomBlockedInCategory(category, _store.State, RunReachEvaluator.Meets))
                if (!focusIds.Contains(def.Id))
                    rows.Add(new ShrineRow(def, owned: false, AnimalCapacityRule.BlockReason(_store.State, def.Id)));
            if (!everyRow)
                return rows;
            foreach (UpgradeDefinition def in
                KeepShopFilter.OwnedLeavesInCategory(category, _store.State, RunReachEvaluator.Meets))
                if (!focusIds.Contains(def.Id)) rows.Add(new ShrineRow(def, owned: true));
            return rows;
        }

        private void ClampScroll()
        {
            int total = VisibleCatalogForActiveCategory().Count;
            int maxStart = Math.Max(0, total - _rowsPerPage);
            if (_scrollIndex < 0) _scrollIndex = 0;
            if (_scrollIndex > maxStart) _scrollIndex = maxStart;
        }

        private IReadOnlyList<ShrineRow> VisibleRows(out int total, out int startIndex)
        {
            IReadOnlyList<ShrineRow> all = VisibleCatalogForActiveCategory();
            total = all.Count;
            startIndex = _scrollIndex;
            int count = Math.Min(_rowsPerPage, total - startIndex);
            return all.Skip(startIndex).Take(count).ToList();
        }

        public override void draw(SpriteBatch b)
        {
            b.Draw(Game1.fadeToBlackRect, new Rectangle(0, 0, Game1.uiViewport.Width, Game1.uiViewport.Height),
                Color.Black * 0.5f);

            IClickableMenu.drawTextureBox(b, xPositionOnScreen, yPositionOnScreen, width, height, Color.White);

            SpriteText.drawStringHorizontallyCenteredAt(b, Strings.Get("menu.shrine.title"),
                xPositionOnScreen + width / 2, yPositionOnScreen + 24);

            string jp = Strings.Get("menu.shrine.jp",
                new Dictionary<string, string> { ["jp"] = _store.State.JunimoPoints.ToString() });
            Vector2 jpSize = Game1.dialogueFont.MeasureString(jp);
            Utility.drawTextWithShadow(b, jp, Game1.dialogueFont,
                new Vector2(xPositionOnScreen + width - PanelPadding - jpSize.X, yPositionOnScreen + 24),
                Game1.textColor);

            // TabStrip scales a long label (e.g. "Obtainability") down to fit inside the frame.
            for (int i = 0; i < _tabs.Count; i++)
                TabStrip.DrawTab(b, _tabs[i].bounds, ThemeDisplay.CategoryTabName(_tabCategories[i]),
                    !_pinnedTab && _tabCategories[i] == _activeCategory, TabCount(_tabCategories[i]));
            TabStrip.DrawTab(b, _pinnedTabButton.bounds, Strings.Get("menu.shrine.tab.pinned"), _pinnedTab, PinnedTabCount());
            DrawHeaderBand(b);
            DrawUndoButton(b);


            IReadOnlyList<ShrineRow> rows = VisibleRows(out int total, out int startIndex);
            for (int i = 0; i < rows.Count; i++)
            {
                DrawRow(b, _rowSlots[i], rows[i]);
                DrawPinStar(b, _rowSlots[i], rows[i]);
                DrawSuggestedMark(b, _rowSlots[i], rows[i]);
            }
            DrawPinHint(b);

            string emptyNote = rows.Count == 0 ? EmptyNote() : null;
            if (emptyNote != null && _rowSlots.Count > 0)
            {
                Rectangle area = _rowSlots[0].bounds;
                string note = Game1.parseText(emptyNote, Game1.smallFont, area.Width - 32);
                Utility.drawTextWithShadow(b, note, Game1.smallFont,
                    new Vector2(area.X + 16, area.Y + 12), Game1.textColor);
            }

            _scrollUp.draw(b, _scrollIndex > 0 ? Color.White : Color.Gray, 1f);
            _scrollDown.draw(b, (startIndex + _rowsPerPage) < total ? Color.White : Color.Gray, 1f);

            base.draw(b);
            if (!string.IsNullOrEmpty(_hoverText))
                HoverText.Draw(b, _hoverText,
                    _debugHoverRow >= 0 && _debugHoverRow < _rowSlots.Count ? _rowSlots[_debugHoverRow].bounds.Center.X : -1,
                    _debugHoverRow >= 0 && _debugHoverRow < _rowSlots.Count ? _rowSlots[_debugHoverRow].bounds.Bottom : -1);
            Game1.mouseCursorTransparency = 1f;
            this.drawMouse(b);
        }

        private void DrawRow(SpriteBatch b, ClickableComponent slot, ShrineRow row)
        {
            if (row.IsBanish)
            {
                DrawBanishRow(b, slot, row);
                return;
            }

            UpgradeDefinition def = row.Def;

            if (row.IsFocus)
            {
                DrawFocusRow(b, slot, row);
                return;
            }

            if (row.Owned)
            {
                // Owned confirmation row: green, no cost, display-only.
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    slot.bounds.X, slot.bounds.Y, slot.bounds.Width, slot.bounds.Height, Color.White, 1f, false);
                Utility.drawTextWithShadow(b, def.DisplayName, Game1.dialogueFont,
                    new Vector2(slot.bounds.X + 16, slot.bounds.Y + 12), OwnedGreen);
                Utility.drawTextWithShadow(b, Strings.Get("menu.shrine.owned"), Game1.smallFont,
                    new Vector2(slot.bounds.X + 16, slot.bounds.Y + 56), OwnedGreen);
                return;
            }

            if (row.BlockReason != null)
            {
                // Room-blocked: greyed like an unaffordable row, the reason where the cost goes.
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    slot.bounds.X, slot.bounds.Y, slot.bounds.Width, slot.bounds.Height, Color.White * 0.55f, 1f, false);
                Utility.drawTextWithShadow(b, def.DisplayName, Game1.dialogueFont,
                    new Vector2(slot.bounds.X + 16, slot.bounds.Y + 12), Game1.textColor * 0.6f);
                Utility.drawTextWithShadow(b, row.BlockReason, Game1.smallFont,
                    new Vector2(slot.bounds.X + 16, slot.bounds.Y + 56), Color.Red);
                return;
            }

            long cost = _purchases.EffectiveCost(def);
            bool affordable = _store.State.JunimoPoints >= cost;

            Color tint = affordable ? Color.White : Color.White * 0.55f;

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                slot.bounds.X, slot.bounds.Y, slot.bounds.Width, slot.bounds.Height, tint, 1f, false);

            Utility.drawTextWithShadow(b, def.DisplayName, Game1.dialogueFont,
                new Vector2(slot.bounds.X + 16, slot.bounds.Y + 12), Game1.textColor);

            string statusLine = Strings.Get("menu.shrine.cost", new Dictionary<string, string> { ["cost"] = cost.ToString() })
                + (!affordable ? Strings.Get("menu.shrine.insufficient") : "");
            Utility.drawTextWithShadow(b, statusLine, Game1.smallFont,
                new Vector2(slot.bounds.X + 16, slot.bounds.Y + 56),
                affordable ? Game1.textColor : Color.Red);
        }
    }
}
