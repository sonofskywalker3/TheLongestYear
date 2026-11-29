using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Pathfinding;

namespace TheLongestYear
{
    public sealed partial class ModEntry
    {
        /// <summary>How long a walk may take before it is called off (60 ticks a second).</summary>
        private const int WalkTimeoutTicks = 60 * 90;
        private const int PathSearchLimit = 30000;
        /// <summary>Ticks to wait after the path ends for a warp at its end to take the farmer.</summary>
        private const int WarpSettleTicks = 90;
        /// <summary>One tile in each direction tly_walkto takes: up, right, down, left.</summary>
        private static readonly Point[] PushSteps = { new(0, -1), new(1, 0), new(0, 1), new(-1, 0) };

        private EventHandler<UpdateTickedEventArgs> _walkWatch;

        /// <summary>Walks the farmer to a tile with the game's own path search and movement, so a way
        /// between two maps is proved the way a player proves it: every step passes the game's collision
        /// test (walls, objects, logs, boulders) and a warp is taken by stepping on it, never by a
        /// teleport. The target may be a warp tile just off the map edge. Logs the path length or that
        /// no path exists, then where the farmer ended up.</summary>
        private void CmdWalkTo(string command, string[] args)
        {
            if (!Context.IsWorldReady) { this.Monitor.Log("Load a save first.", LogLevel.Warn); return; }
            if (args.Length < 2 || !int.TryParse(args[0], out int x) || !int.TryParse(args[1], out int y))
            {
                this.Monitor.Log("Usage: tly_walkto <x> <y> [up|down|left|right]", LogLevel.Warn);
                return;
            }
            // Some maps change when the farmer walks off the edge, with no warp tile to step on
            // (Deep Woods): a direction keeps the farmer walking that way once the path is done.
            int push = args.Length < 3 ? -1 : Array.IndexOf(new[] { "up", "right", "down", "left" }, args[2].ToLowerInvariant());
            if (args.Length >= 3 && push < 0)
            {
                this.Monitor.Log("Usage: tly_walkto <x> <y> [up|down|left|right]", LogLevel.Warn);
                return;
            }
            Farmer p = Game1.player;
            GameLocation here = Game1.currentLocation;
            if (here == null || Game1.eventUp || Game1.activeClickableMenu != null || Game1.dialogueUp)
            {
                this.Monitor.Log($"tly_walkto: cannot walk now (event={Game1.eventUp}, menu={Game1.activeClickableMenu?.GetType().Name ?? "none"}, dialogue={Game1.dialogueUp}).", LogLevel.Warn);
                return;
            }
            var target = new Point(x, y);
            string from = here.Name;
            Point start = p.TilePoint;
            Stack<Point> path = PathFindController.findPath(start, target, PathFindController.isAtEndPoint, here, p, PathSearchLimit);
            if (path == null || path.Count == 0)
            {
                this.Monitor.Log($"tly_walkto: NO PATH from ({start.X},{start.Y}) to ({x},{y}) in '{from}': the way is blocked.", LogLevel.Info);
                return;
            }
            this.Monitor.Log($"tly_walkto: path of {path.Count} tile(s) from ({start.X},{start.Y}) to ({x},{y}) in '{from}'; walking.", LogLevel.Info);
            p.controller = new PathFindController(path, here, p, target);

            if (_walkWatch != null) this.Helper.Events.GameLoop.UpdateTicked -= _walkWatch;
            int ticks = 0, idle = 0;
            bool steppedOn = false;
            _walkWatch = (_, _) =>
            {
                ticks++;
                if (!Context.IsWorldReady || Game1.player == null || Game1.currentLocation == null)
                {
                    this.Helper.Events.GameLoop.UpdateTicked -= _walkWatch;
                    _walkWatch = null;
                    this.Monitor.Log("tly_walkto: the save was left before the walk ended.", LogLevel.Info);
                    return;
                }
                string now = Game1.currentLocation.Name ?? "?";
                bool moved = now != from;
                // The last step onto a warp ends the path a moment before the game changes maps, so
                // the walk is only over once the farmer has stood still for a while.
                if (!moved && Game1.player.controller == null)
                {
                    idle++;
                    // The tile beside the end, in the direction asked for, is usually the warp itself
                    // (a touch-action tile). Walk onto it with the path search first: holding a
                    // direction does not always move a farmer nobody is steering.
                    if (push >= 0 && !steppedOn)
                    {
                        steppedOn = true;
                        Point at0 = Game1.player.TilePoint;
                        Point next = at0 + PushSteps[push];
                        Stack<Point> step = Game1.currentLocation.isTileOnMap(next.X, next.Y)
                            ? PathFindController.findPath(at0, next, PathFindController.isAtEndPoint, Game1.currentLocation, Game1.player, PathSearchLimit)
                            : null;
                        if (step != null && step.Count > 0)
                        {
                            Game1.player.controller = new PathFindController(step, Game1.currentLocation, Game1.player, next);
                            target = next;
                            idle = 0;
                            return;
                        }
                    }
                    if (push >= 0 && idle <= WarpSettleTicks)
                    {
                        Game1.player.setMoving((byte)(1 << push));
                        Game1.player.faceDirection(push);
                    }
                    else if (push >= 0)
                        Game1.player.Halt();
                }
                bool settled = !moved && idle > WarpSettleTicks;
                if (!moved && !settled && ticks < WalkTimeoutTicks) return;
                this.Helper.Events.GameLoop.UpdateTicked -= _walkWatch;
                _walkWatch = null;
                Point at = Game1.player.TilePoint;
                string how = moved ? $"WARPED from '{from}' to '{now}'"
                    : at == target ? "arrived"
                    : settled ? "STOPPED short" : "TIMED OUT";
                this.Monitor.Log($"tly_walkto: {how}; farmer at ({at.X},{at.Y}) in '{now}' after {ticks} tick(s).", LogLevel.Info);
            };
            this.Helper.Events.GameLoop.UpdateTicked += _walkWatch;
        }

        /// <summary>Uses the tile at (x, y) of the current map as the action button does
        /// (GameLocation.checkAction): a shop counter, a sign, a mod's own tile action. The farmer
        /// must stand beside it, as in play. Logs whether anything answered and the menu left open.</summary>
        private void CmdTileAction(string command, string[] args)
        {
            if (!Context.IsWorldReady) { this.Monitor.Log("Load a save first.", LogLevel.Warn); return; }
            if (args.Length < 2 || !int.TryParse(args[0], out int x) || !int.TryParse(args[1], out int y))
            {
                this.Monitor.Log("Usage: tly_tileaction <x> <y>", LogLevel.Warn);
                return;
            }
            Point at = Game1.player.TilePoint;
            if (Math.Abs(at.X - x) > TileActionReach || Math.Abs(at.Y - y) > TileActionReach)
            {
                this.Monitor.Log($"tly_tileaction: the farmer at ({at.X},{at.Y}) is not beside ({x},{y}); walk there first.", LogLevel.Warn);
                return;
            }
            GameLocation here = Game1.currentLocation;
            bool acted = here.checkAction(new xTile.Dimensions.Location(x, y), Game1.viewport, Game1.player);
            string property = here.doesTileHaveProperty(x, y, "Action", "Buildings") ?? "none";
            this.Monitor.Log($"tly_tileaction: ({x},{y}) in '{here.Name}' action '{property}': {(acted ? "answered" : "nothing answered")}; "
                + $"menu={Game1.activeClickableMenu?.GetType().Name ?? "none"}.", LogLevel.Info);
        }

        /// <summary>Has the game draw the whole current map to a PNG in its Screenshots folder (the Options
        /// page's own screenshot), so what stands on a map can be looked at without the game window.</summary>
        private void CmdMapShot(string command, string[] args)
        {
            if (!Context.IsWorldReady) { this.Monitor.Log("Load a save first.", LogLevel.Warn); return; }
            string name = args.Length > 0 ? args[0] : null;
            string file = Game1.game1.takeMapScreenshot(1f, name, null);
            this.Monitor.Log($"tly_mapshot: '{Game1.currentLocation?.Name}' day {Game1.dayOfMonth} time {Game1.timeOfDay}: {(file == null ? "the game could not draw it" : "wrote " + file)}.", LogLevel.Info);
        }

        /// <summary>How far from the farmer, in tiles, tly_tileaction may act.</summary>
        private const int TileActionReach = 2;
    }
}
