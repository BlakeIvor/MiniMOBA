using MobaShared;
using System;
using System.Numerics;

/// <summary>
/// World grid and conversion between world coordinates and grid coordinates.
/// </summary>
public class WorldGrid
{
    public const float XScalar = 1.0f;
    public const float YScalar = 1.0f;

    private const int GridSize = 11;
    private const int GridCenter = GridSize / 2;

    private readonly int[][] grid = new int[GridSize][]
    {
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
        new int[GridSize] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 },
    };

    public bool IsWalkable(int x, int y)
    {
        if (x < 0 || x >= grid.Length || y < 0 || y >= grid[0].Length)
        {
            return false;
        }

        return grid[x][y] == 1;
    }

    public Vector2 GetClosestGridCell(NetVector2 position)
    {
        return GetClosestGridCell(position.X, position.Y);
    }

    public Vector2 GetClosestGridCell(float worldX, float worldY)
    {
        int approxGridX = GridCenter + (int)MathF.Round(worldX / XScalar);
        int approxGridY = GridCenter + (int)MathF.Round(worldY / YScalar);

        if (IsWalkable(approxGridX, approxGridY))
        {
            return new Vector2(approxGridX, approxGridY);
        }

        float bestDistance = float.MaxValue;
        Vector2 bestCell = new Vector2(approxGridX, approxGridY);

        for (int x = 0; x < GridSize; x++)
        {
            for (int y = 0; y < GridSize; y++)
            {
                if (!IsWalkable(x, y))
                {
                    continue;
                }

                Vector2 worldPosition = GridToWorldPosition(x, y);
                float dx = worldX - worldPosition.X;
                float dy = worldY - worldPosition.Y;
                float squaredDistance = (dx * dx) + (dy * dy);

                if (squaredDistance < bestDistance)
                {
                    bestDistance = squaredDistance;
                    bestCell = new Vector2(x, y);
                }
            }
        }

        return bestCell;
    }

    public Vector2 GridToWorldPosition(int gridX, int gridY)
    {
        float worldX = (gridX - GridCenter) * XScalar;
        float worldY = (gridY - GridCenter) * YScalar;
        return new Vector2(worldX, worldY);
    }

    public Vector2 GetClosestPosition(NetVector2 position)
    {
        return GetClosestPosition(position.X, position.Y);
    }

    public Vector2 GetClosestPosition(float worldX, float worldY)
    {
        Vector2 closestCell = GetClosestGridCell(worldX, worldY);
        return GridToWorldPosition((int)closestCell.X, (int)closestCell.Y);
    }
}
