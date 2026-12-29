using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Combines grid cells into as few rectangles as it easily can, to keep the baked map small.
/// </summary>
public static class CellMerger
{
    /// <summary>Returns rectangles that cover exactly the given cells, without overlapping.</summary>
    public static List<(int X, int Y, int Width, int Height)> ToRectangles(IEnumerable<(int X, int Y)> cells)
    {
        var remaining = new HashSet<(int X, int Y)>(cells);
        var rectangles = new List<(int X, int Y, int Width, int Height)>();

        foreach ((int x, int y) in remaining.OrderBy(c => c.Y).ThenBy(c => c.X).ToList())
        {
            if (!remaining.Contains((x, y)))
            {
                continue; // Already part of an earlier rectangle
            }

            int width = 1;
            while (remaining.Contains((x + width, y)))
            {
                width++;
            }

            int height = 1;
            while (Enumerable.Range(x, width).All(column => remaining.Contains((column, y + height))))
            {
                height++;
            }

            for (int row = y; row < y + height; row++)
            {
                for (int column = x; column < x + width; column++)
                {
                    remaining.Remove((column, row));
                }
            }

            rectangles.Add((x, y, width, height));
        }

        return rectangles;
    }
}
