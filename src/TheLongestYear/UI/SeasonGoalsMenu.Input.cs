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
    internal sealed partial class SeasonGoalsMenu
    {
        // ---------- input ----------

        public override void performHoverAction(int x, int y)
        {
            base.performHoverAction(x, y);
            _hoverText = "";

            int visibleCount = Math.Min(_rowsPerPage, Math.Max(0, _entries.Count - _scrollIndex));
            for (int i = 0; i < visibleCount; i++)
            {
                if (!_rowRects[i].Contains(x, y)) continue;
                BundleEntry e = _entries[_scrollIndex + i];

                // Vault row: no item ingredients, so surface the "how do I satisfy this" hint here
                // (the old pinned banner spelled it out inline; on a row it lives on hover like the
                // bundle rows' item tooltips).
                if (e.IsVault)
                {
                    _hoverText = VaultHoverText(e);
                    return;
                }

                // Hover over an ingredient icon → show its name + a "missing" tag.
                for (int k = 0; k < e.MissingItems.Count; k++)
                {
                    if (IconRect(_rowRects[i], k, IconStride(e)).Contains(x, y))
                    {
                        _hoverText = MissingItemText(e, k);
                        return;
                    }
                }
            }
        }

        private static string VaultHoverText(BundleEntry e)
            => e.IsMet
                ? Strings.Get("menu.goals.vault-hover-met")
                : Strings.Get("menu.goals.vault-hover-unmet");

        /// <summary>A missing ingredient's hover text: its name, how many and the quality asked.
        /// <paramref name="spoken"/> puts a lowered line's full ask in words for a screen reader.</summary>
        private string MissingItemText(BundleEntry e, int k, bool spoken = false)
        {
            if (e.Job != null) return JobItemText(e, k);
            string itemId = e.MissingItems[k];
            int stack = StackFor(e.Bundle, itemId);
            int quality = e.Bundle.IngredientQualities.TryGetValue(itemId, out int q) ? q : 0;
            Item probe = ResolveItem(itemId, stack, quality);
            string qty = stack > 1
                ? Strings.Get("menu.goals.qty-suffix", new Dictionary<string, string> { ["count"] = stack.ToString() })
                : "";
            // A line this theme week lowered names its full ask too: " x13 (27)".
            string fullAsk = "";
            if (LoweredAsk.ForItem(LoweredAsk.WeekSlots(_run), e.Bundle.BundleIndex, itemId, quality, stack) is int full)
                fullAsk = spoken
                    ? NarrationParts.FullAsk(full)
                    : Strings.Get("goal.full-tag", new Dictionary<string, string> { ["full"] = full.ToString() });
            string qStr = QualityTags.For(quality);
            return (probe?.DisplayName ?? itemId) + qty + (spoken ? qStr + fullAsk : fullAsk + qStr)
                + (IsThisWeeksGoal(e, k) ? "\n" + Strings.Get("menu.goals.week-goal") : "");
        }

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            base.receiveLeftClick(x, y, playSound);
            if (_scrollUp.containsPoint(x, y)) { Scroll(-1); return; }
            if (_scrollDown.containsPoint(x, y)) { Scroll(+1); return; }
        }

        public override void receiveScrollWheelAction(int direction)
        {
            base.receiveScrollWheelAction(direction);
            Scroll(direction > 0 ? -1 : +1);
        }

        public override void receiveGamePadButton(Microsoft.Xna.Framework.Input.Buttons b)
        {
            // On the tab page, A arrives as a click (the game menu has no pad handling of its own),
            // so scrolling here as well would move two rows.
            if (!_asPage && b == Microsoft.Xna.Framework.Input.Buttons.A && currentlySnappedComponent != null)
            {
                int id = currentlySnappedComponent.myID;
                if (id == ScrollUpId) { Scroll(-1); return; }
                if (id == ScrollDownId) { Scroll(+1); return; }
            }
            base.receiveGamePadButton(b);
        }

        private void Scroll(int delta)
        {
            int before = _scrollIndex;
            _scrollIndex += delta;
            ClampScroll();
            if (_scrollIndex == before) return;
            Game1.playSound("shwip");
            LayoutFocus();
        }

        private void ClampScroll()
        {
            int maxStart = Math.Max(0, _entries.Count - _rowsPerPage);
            if (_scrollIndex < 0) _scrollIndex = 0;
            if (_scrollIndex > maxStart) _scrollIndex = maxStart;
        }
    }
}
