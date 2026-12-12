using System;

namespace TheLongestYear.Core;

/// <summary>How many rows the Junimo Stash's slots are drawn in.</summary>
public static class StashGrid
{
    /// <summary>
    /// The game draws a chest in <paramref name="gameRows"/> rows of capacity / rows slots, rounded
    /// down. When that leaves slots over, they land on an extra row below the chest's box, on top of
    /// the player's inventory (16 slots: three rows of five and one stray). This returns the most
    /// rows, up to the game's own count, that hold every slot.
    /// </summary>
    public static int Rows(int capacity, int gameRows)
    {
        int rows = gameRows;
        while (rows > 1 && capacity % rows != 0)
            rows--;
        return rows;
    }

    /// <summary>The stash slot a controller reaches going up from the player's top row: the one in
    /// the stash's bottom row nearest above, both grids being centred on each other.</summary>
    public static int SlotAbove(int playerColumn, int playerColumns, int capacity, int rows)
    {
        int columns = capacity / rows;
        int column = Math.Clamp(playerColumn - (playerColumns - columns) / 2, 0, columns - 1);
        return (rows - 1) * columns + column;
    }
}
