using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using TheLongestYear.Core;
using TheLongestYear.Loop;

namespace TheLongestYear.UI
{
    /// <summary>The Boosts tab's "Residual powers" group: one row per ring power. A locked row is
    /// greyed and says which ring to own. A row whose effect is already worn keeps its Buy button
    /// and says which worn ring it duplicates.</summary>
    internal sealed partial class ShrinePreviewMenu
    {
        private const string ObjectQualifier = "(O)";
        private const string RowTextJoin = " - ";

        private static string RingName(string ringId)
            => ItemRegistry.GetData(ObjectQualifier + ringId)?.DisplayName ?? ringId;

        private void AddRingPowerRows()
        {
            _rows.Add(Header(Strings.Get("shrine.boosts.group.residual")));
            List<string> worn = RingOwnershipRecorder.WornRingIds(Game1.player);
            foreach (BoostDefinition power in RingPowers.All)
            {
                string tooltip = Strings.Get(power.DescKey);
                string wornNote = null;
                if (RingPowers.CoveringRing(power.RingId, worn) is string covering)
                {
                    wornNote = Strings.Get("shrine.boosts.ring-worn", new Dictionary<string, string> { ["ring"] = RingName(covering) });
                    tooltip += "\n\n" + Strings.Get("shrine.boosts.ring-worn-note", new Dictionary<string, string> { ["ring"] = RingName(covering) });
                }
                _rows.Add(new Row
                {
                    Kind = RowKind.Boost, Boost = power, Tooltip = tooltip,
                    Requirement = RingLockText(power), Note = wornNote,
                });
            }
        }

        /// <summary>Why a ring power is not sold yet, or null when it is unlocked. A ring first
        /// owned this loop unlocks its power at the next one.</summary>
        private string RingLockText(BoostDefinition power)
        {
            if (RingPowers.IsUnlocked(_state, power.RingId)) return null;
            return _state.RingsFirstOwnedLoop.ContainsKey(power.RingId)
                ? Strings.Get("shrine.boosts.ring-next-loop")
                : Strings.Get("shrine.boosts.ring-locked", new Dictionary<string, string> { ["ring"] = RingName(power.RingId) });
        }

        private static bool IsLockedRingPower(Row row) => row.Boost?.RingId != null && row.Requirement != null;

        /// <summary>A locked ring power: "Residual Magnetism - Own the Magnet Ring in a loop to unlock".</summary>
        private static string LockedRingTitle(Row row) => Strings.Get(row.Boost.NameKey) + RowTextJoin + row.Requirement;

        private void DrawLockedRingRow(SpriteBatch b, Row row, int rowY)
            => Utility.drawTextWithShadow(b, LockedRingTitle(row), Game1.smallFont,
                new Vector2(_listX + 24, rowY + 6), LockedGray);

        /// <summary>The row name with its "duplicates the ring you are wearing" note, when the
        /// note fits left of <paramref name="rightEdge"/>. Otherwise the name alone: the hover
        /// text carries the note either way.</summary>
        private static string WithWornNote(Row row, string name, int x, int rightEdge)
        {
            if (row.Boost.RingId == null || row.Note == null) return name;
            string full = name + RowTextJoin + row.Note;
            return x + Game1.smallFont.MeasureString(full).X <= rightEdge ? full : name;
        }

        /// <summary>A bought ring power shows no price: the next one costs more than this one did.</summary>
        private static bool ShowsCost(BoostDefinition boost, BoostRowState state)
            => state == BoostRowState.Buy || (state == BoostRowState.Active && boost.RingId == null);
    }
}
