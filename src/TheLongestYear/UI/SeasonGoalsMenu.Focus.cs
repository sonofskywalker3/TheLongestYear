using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewValley;
using StardewValley.Menus;
using TheLongestYear.Core;

namespace TheLongestYear.UI
{
    /// <summary>Where a controller's cursor can stop in the log. A row with missing-item icons is
    /// entered on its first icon (the row's own stop takes that icon's place), and left and right walk
    /// the rest, so each item's name shows the way it does under a mouse. A row with no icons (met,
    /// or the bus repair row) keeps one stop on the whole row.</summary>
    internal sealed partial class SeasonGoalsMenu
    {
        private const int IconIdBase = 9000;
        /// <summary>Ids kept per row for its icons; also the most icons one row can stop on.</summary>
        private const int IconIdStride = 32;
        /// <summary>More rows than any screen shows; bounds the icon ids whatever the row count is now.</summary>
        private const int MaxRows = 64;

        /// <summary>Each visible row's box. The row's stop in <see cref="_rowSlots"/> may be smaller.</summary>
        private readonly List<Rectangle> _rowRects = new();
        /// <summary>Every icon stop past a row's first, made once per layout: [row][icon - 1].</summary>
        private readonly List<ClickableComponent[]> _iconPool = new();
        /// <summary>The icon stops the rows on screen use right now.</summary>
        private readonly List<ClickableComponent> _activeIcons = new();

        /// <summary>Called after the stops change (a scroll, a refresh), for the Collections page that
        /// keeps its own copy of them.</summary>
        internal Action FocusLayoutChanged;

        private static int IconId(int row, int icon) => IconIdBase + row * IconIdStride + icon;

        /// <summary>Up from a row: the row above; from the top row, the Collections tab on the page
        /// and the scroll arrow in the log's own menu.</summary>
        private int RowUpId(int row) => row == 0 ? (_asPage ? GameMenu.region_collectionsTab : ScrollUpId) : RowIdBase + row - 1;

        private int RowDownId(int row) => row == _rowsPerPage - 1 ? ScrollDownId : RowIdBase + row + 1;

        private static Rectangle IconRect(Rectangle row, int icon, int stride)
            => new Rectangle(row.X + 16 + icon * stride,
                row.Y + IngredientIconY, IngredientIconSize, IngredientIconSize);

        /// <summary>How many missing-item icons the row draws (the rest are the "+N more" note).</summary>
        private static int ShownIcons(BundleEntry e, Rectangle row)
            => e.IsVault || e.IsMet
                ? 0
                : IconRowFit.Shown(e.MissingItems.Count, row.Width - 32,
                    IngredientIconSize, IconStride(e),
                    hidden => (int)Math.Ceiling(Game1.smallFont.MeasureString(MoreNote(hidden)).X));

        private void BuildIconPool()
        {
            _iconPool.Clear();
            for (int i = 0; i < _rowsPerPage; i++)
            {
                var row = new ClickableComponent[IconIdStride - 1];
                for (int k = 1; k < IconIdStride; k++)
                    row[k - 1] = new ClickableComponent(Rectangle.Empty, "row-" + i + "-item-" + k) { myID = IconId(i, k), fullyImmutable = true };
                _iconPool.Add(row);
            }
        }

        /// <summary>Points the stops at what the rows on screen hold. Run after anything that changes
        /// which entry a row shows.</summary>
        private void LayoutFocus()
        {
            _activeIcons.Clear();
            for (int i = 0; i < _rowSlots.Count; i++)
            {
                Rectangle row = _rowRects[i];
                int index = _scrollIndex + i;
                int shown = index < _entries.Count ? Math.Min(IconIdStride, ShownIcons(_entries[index], row)) : 0;
                ClickableComponent slot = _rowSlots[i];
                int stride = shown > 0 ? IconStride(_entries[index]) : 0;
                slot.bounds = shown > 0 ? IconRect(row, 0, stride) : row;
                // The game points a stop back at wherever the cursor came from; put the rows and arrows
                // back on their own neighbours, so none is left pointing at an icon that has scrolled away.
                slot.upNeighborID = RowUpId(i);
                slot.downNeighborID = RowDownId(i);
                slot.rightNeighborImmutable = true;
                slot.rightNeighborID = shown > 1 ? IconId(i, 1) : ScrollUpId;
                for (int k = 1; k < shown; k++)
                {
                    ClickableComponent icon = _iconPool[i][k - 1];
                    icon.bounds = IconRect(row, k, stride);
                    icon.leftNeighborID = k == 1 ? slot.myID : IconId(i, k - 1);
                    icon.rightNeighborID = k < shown - 1 ? IconId(i, k + 1) : ScrollUpId;
                    icon.upNeighborID = slot.upNeighborID;
                    icon.downNeighborID = slot.downNeighborID;
                    _activeIcons.Add(icon);
                }
            }
            if (_scrollUp != null)
            {
                _scrollUp.leftNeighborID = RowIdBase;
                _scrollUp.upNeighborID = _asPage ? GameMenu.region_collectionsTab : -1;
                _scrollUp.downNeighborID = ScrollDownId;
            }
            if (_scrollDown != null)
            {
                _scrollDown.leftNeighborID = RowIdBase + _rowsPerPage - 1;
                _scrollDown.upNeighborID = ScrollUpId;
            }
            populateClickableComponentList();
            currentlySnappedComponent = ValidFocus(currentlySnappedComponent);
            if (!_asPage && currentlySnappedComponent != null && Game1.options.snappyMenus && Game1.options.gamepadControls)
                this.snapCursorToCurrentSnappedComponent();
            FocusLayoutChanged?.Invoke();
        }

        /// <summary><paramref name="focus"/> if the cursor can still stop there. A stop of the log's
        /// that is gone (an icon its row no longer shows, anything from before the window changed
        /// size) gives the stop with the same id, else its row's own stop, else the last row's.
        /// Stops that are not the log's (the Collections page's tabs) come back as they are.</summary>
        internal ClickableComponent ValidFocus(ClickableComponent focus)
        {
            if (focus == null || allClickableComponents.Contains(focus)) return focus;
            int id = focus.myID;
            bool isIcon = TryIcon(id, out int row, out _);
            if (!isIcon && (id < RowIdBase || id > ScrollDownId)) return focus;
            if (getComponentWithID(id) is { } same) return same;
            if (!isIcon) row = id - RowIdBase;
            return _rowSlots.Count == 0 ? null : _rowSlots[Math.Clamp(row, 0, _rowSlots.Count - 1)];
        }

        /// <summary>The row and icon an icon stop's id names (icon 1 and up; icon 0 is the row's stop).</summary>
        private bool TryIcon(int id, out int row, out int icon)
        {
            row = (id - IconIdBase) / IconIdStride;
            icon = (id - IconIdBase) % IconIdStride;
            return id >= IconIdBase && id < IconIdBase + MaxRows * IconIdStride;
        }
    }
}
