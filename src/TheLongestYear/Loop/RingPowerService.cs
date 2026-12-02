using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Objects;
using TheLongestYear.Core;

namespace TheLongestYear.Loop
{
    /// <summary>The runtime side of the ring powers. Each bought power is a real vanilla
    /// <see cref="Ring"/> held here, never in the inventory or a ring slot. The patches in
    /// <c>RingPowerPatches</c> make the game treat the ones in effect as worn, so vanilla's own ring
    /// code produces every effect. A held ring is out of effect while the farmer wears a ring with
    /// the same effect (<see cref="RingPowers.IsCovered"/>), so nothing ever doubles.
    /// <para>The Glow Ring's light is handled here rather than by patches: the per-tick pass moves
    /// the light with the farmer, and takes it from the old location to the new one on a warp, by
    /// calling the ring's own onLeaveLocation / onNewLocation / update.</para></summary>
    internal static class RingPowerService
    {
        private static readonly List<Ring> None = new();

        private static IMonitor _monitor;
        private static Func<RunState> _run;

        /// <summary>One ring per power bought this loop.</summary>
        private static readonly List<Ring> Held = new();
        /// <summary>The held rings in effect now (not covered by a worn ring). Replaced, never
        /// edited, so a caller part-way through the list is not disturbed.</summary>
        private static List<Ring> _inEffect = None;
        /// <summary>Where the rings in effect have their light.</summary>
        private static GameLocation _location;
        private static Ring _left, _right;
        private static bool _stale;

        public static void Attach(IMonitor monitor, Func<RunState> run)
        {
            _monitor = monitor;
            _run = run;
        }

        /// <summary>True when any power is bought: lets the hot patches leave early.</summary>
        public static bool AnyHeld => Held.Count > 0;

        /// <summary>The held rings acting as worn for this farmer right now. Empty on a save the
        /// mod is dormant on and for anyone but the local player.</summary>
        public static List<Ring> InEffect(Farmer who)
        {
            if (Held.Count == 0 || who == null || !RunActivation.IsActive || !ReferenceEquals(who, Game1.player))
                return None;
            Settle(who);
            return _inEffect;
        }

        /// <summary>Rebuild the held rings from the ring powers active today. Called at day start
        /// (which covers a load and the morning after the rewind) and after a purchase.</summary>
        public static void Refresh()
        {
            Farmer who = Game1.player;
            RunState run = _run?.Invoke();
            if (!RunActivation.IsActive || !Context.IsWorldReady || run == null || who == null)
            {
                Clear();
                return;
            }

            int today = Calendar.DayOfYear((int)Game1.season, Game1.dayOfMonth);
            List<string> wanted = RingPowers.All
                .Where(def => BoostState.IsActive(run, def.Id, today))
                .Select(def => def.RingId)
                .ToList();

            foreach (Ring gone in Held.Where(r => !wanted.Contains(r.ItemId)).ToList())
            {
                Held.Remove(gone);   // Settle below takes its light away
                _monitor?.Log($"Ring power ended: {gone.ItemId}.", LogLevel.Trace);
            }
            foreach (string ringId in wanted.Where(id => Held.All(r => r.ItemId != id)))
            {
                Held.Add(new Ring(ringId));
                _monitor?.Log($"Ring power in effect: {ringId}.", LogLevel.Trace);
            }
            _stale = true;
            Settle(who);
        }

        /// <summary>Once a tick: follow a ring swap or a warp, then let each ring in effect move
        /// its light.</summary>
        public static void Tick()
        {
            Farmer who = Game1.player;
            List<Ring> rings = InEffect(who);
            GameLocation here = who?.currentLocation;
            if (rings.Count == 0 || here == null) return;
            for (int i = 0; i < rings.Count; i++)
                rings[i].update(Game1.currentGameTime, here, who);
        }

        /// <summary>Forget everything (return to title, or a save the mod is dormant on). The
        /// world the lights were in is gone or about to be replaced, so nothing is removed.</summary>
        public static void Clear()
        {
            Held.Clear();
            _inEffect = None;
            _location = null;
            _left = _right = null;
            _stale = false;
        }

        /// <summary>Bring the in-effect list and the lights in step with what the farmer wears and
        /// where they stand. Cheap when neither changed.</summary>
        private static void Settle(Farmer who)
        {
            Ring left = who.leftRing.Value, right = who.rightRing.Value;
            GameLocation here = who.currentLocation;
            bool wornChanged = _stale || !ReferenceEquals(left, _left) || !ReferenceEquals(right, _right);
            bool moved = !ReferenceEquals(here, _location);
            if (!wornChanged && !moved) return;

            List<Ring> before = _inEffect;
            List<Ring> now = before;
            if (wornChanged)
            {
                List<string> worn = RingOwnershipRecorder.WornRingIds(who);
                now = Held.Where(r => !RingPowers.IsCovered(r.ItemId, worn)).ToList();
            }

            // Record the new state before calling into the rings, so a nested call sees it settled.
            GameLocation was = _location;
            _inEffect = now;
            _location = here;
            _left = left;
            _right = right;
            _stale = false;

            foreach (Ring ring in before)
            {
                if (was != null && (moved || !now.Contains(ring))) ring.onLeaveLocation(who, was);
            }
            foreach (Ring ring in now)
                if (here != null && (moved || !before.Contains(ring))) ring.onNewLocation(who, here);

            if (wornChanged && (now.Count != before.Count || now.Except(before).Any()))
                who.buffs.Dirty = true;
        }
    }
}
