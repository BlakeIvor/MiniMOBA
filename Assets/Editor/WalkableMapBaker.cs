using System.Collections.Generic;
using System.IO;
using System.Linq;
using MobaShared;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Exports the scene's WalkableMap (see that class for its setup) for the server's navmesh, plus the towers and team spawn points.
/// </summary>
public static class WalkableMapBaker
{
    private const string OutputPath = "Shared/Maps/map.json"; // Relative to the project root

    [MenuItem("MiniMOBA/Bake Walkable Map")]
    public static void Bake()
    {
        WalkableMap[] maps = Object.FindObjectsByType<WalkableMap>(FindObjectsSortMode.None);
        if (maps.Length != 1)
        {
            Debug.LogError($"Bake failed: expected one WalkableMap in the open scene, found {maps.Length}.");
            return;
        }

        if (!TryReadSpawns("RedSpawn", out float[] redSpawns) || !TryReadSpawns("BlueSpawn", out float[] blueSpawns))
        {
            return;
        }

        if (!TryFindTilemap(maps[0], "Ground", out Tilemap ground) || !TryFindTilemap(maps[0], "Walls", out Tilemap walls))
        {
            return;
        }

        HashSet<(int X, int Y)> groundCells = ReadCells(ground);
        HashSet<(int X, int Y)> wallCells = ReadCells(walls);
        var walkable = new HashSet<(int X, int Y)>(groundCells);
        walkable.ExceptWith(wallCells);

        if (walkable.Count == 0)
        {
            Debug.LogError("Bake failed: no walkable cells. Paint the Ground tilemap.", ground);
            return;
        }

        var vertices = new List<float>();
        var triangles = new List<int>();
        foreach (var rect in CellMerger.ToRectangles(walkable))
        {
            AddConvexPolygon(vertices, triangles, new Vector2[]
            {
                ground.CellToWorld(new Vector3Int(rect.X, rect.Y, 0)),
                ground.CellToWorld(new Vector3Int(rect.X + rect.Width, rect.Y, 0)),
                ground.CellToWorld(new Vector3Int(rect.X + rect.Width, rect.Y + rect.Height, 0)),
                ground.CellToWorld(new Vector3Int(rect.X, rect.Y + rect.Height, 0))
            });
        }

        var obstacleVertices = new List<float>();
        var obstacleTriangles = new List<int>();
        int obstacles = AddObstacles(maps[0], ground, walls, obstacleVertices, obstacleTriangles);

        if (!TryReadTowers(maps[0], out TowerData[] towers))
        {
            return;
        }

        var data = new MapData
        {
            agentRadius = maps[0].agentRadius,
            vertices = vertices.ToArray(),
            triangles = triangles.ToArray(),
            obstacleVertices = obstacleVertices.ToArray(),
            obstacleTriangles = obstacleTriangles.ToArray(),
            redSpawns = redSpawns,
            blueSpawns = blueSpawns,
            towers = towers
        };

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, JsonUtility.ToJson(data, true) + "\n");
        AssetDatabase.Refresh();
        Debug.Log($"Baked {walkable.Count} walkable cells ({groundCells.Count} ground, {wallCells.Count} walls), {obstacles} other obstacles, {towers.Length} towers " +
            $"and {(redSpawns.Length + blueSpawns.Length) / 2} spawn points to {OutputPath}. Rebuild and restart the server to use it.");
    }

    private static bool TryFindTilemap(WalkableMap map, string tilemapName, out Tilemap tilemap)
    {
        tilemap = map.GetComponentsInChildren<Tilemap>().FirstOrDefault(t => t.name == tilemapName);
        if (tilemap == null)
        {
            Debug.LogError($"Bake failed: WalkableMap needs an active child tilemap named {tilemapName}.", map);
        }

        return tilemap != null;
    }

    /// <summary>Finds painted cells, whether they hold real tiles or objects from the GameObject brush.</summary>
    private static HashSet<(int X, int Y)> ReadCells(Tilemap tilemap)
    {
        var cells = new HashSet<(int X, int Y)>();

        foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
        {
            if (tilemap.HasTile(cell))
            {
                cells.Add((cell.x, cell.y));
            }
        }

        foreach (Transform child in tilemap.transform)
        {
            if (child.gameObject.activeInHierarchy)
            {
                Vector3Int cell = tilemap.WorldToCell(child.position);
                cells.Add((cell.x, cell.y));
            }
        }

        return cells;
    }

    /// <summary>Adds colliders that are not part of the tilemaps, such as towers. Returns how many.</summary>
    private static int AddObstacles(WalkableMap map, Tilemap ground, Tilemap walls, List<float> vertices, List<int> triangles)
    {
        int count = 0;
        foreach (Collider2D collider in map.GetComponentsInChildren<Collider2D>())
        {
            if (collider.compositeOperation != Collider2D.CompositeOperation.Difference ||
                collider.transform.IsChildOf(ground.transform) || collider.transform.IsChildOf(walls.transform))
            {
                continue;
            }

            Vector2[] outline;
            if (collider is CircleCollider2D circle)
            {
                outline = Enumerable.Range(0, 24)
                    .Select(i => i * 2f * Mathf.PI / 24f)
                    .Select(angle => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * circle.radius)
                    .ToArray();
            }
            else if (collider is BoxCollider2D box)
            {
                Vector2 half = box.size / 2f;
                outline = new[] { -half, new Vector2(half.x, -half.y), half, new Vector2(-half.x, half.y) };
            }
            else
            {
                Debug.LogWarning($"Bake skipped {collider.name}: only Circle and Box colliders are supported as obstacles.", collider);
                continue;
            }

            AddConvexPolygon(vertices, triangles,
                outline.Select(point => (Vector2)collider.transform.TransformPoint(point + collider.offset)).ToArray());
            count++;
        }

        return count;
    }

    /// <summary>Reads the map's towers. A tower's team comes from its name, such as "RedTower".</summary>
    private static bool TryReadTowers(WalkableMap map, out TowerData[] towers)
    {
        var found = new List<TowerData>();
        towers = null;

        foreach (TowerController tower in map.GetComponentsInChildren<TowerController>())
        {
            bool isRed = tower.name.StartsWith("Red");
            if (!isRed && !tower.name.StartsWith("Blue"))
            {
                Debug.LogError($"Bake failed: rename {tower.name} so it starts with Red or Blue, to show its team.", tower);
                return false;
            }

            found.Add(new TowerData
            {
                team = isRed ? Team.Red : Team.Blue,
                x = tower.transform.position.x,
                y = tower.transform.position.y,
                radius = tower.Radius
            });
        }

        towers = found.ToArray();
        return true;
    }

    private static void AddConvexPolygon(List<float> vertices, List<int> triangles, Vector2[] outline)
    {
        int first = vertices.Count / 2;
        foreach (Vector2 point in outline)
        {
            vertices.Add(point.x);
            vertices.Add(point.y);
        }

        for (int i = 2; i < outline.Length; i++)
        {
            triangles.Add(first);
            triangles.Add(first + i - 1);
            triangles.Add(first + i);
        }
    }

    /// <summary>Reads the world positions of a region's children whose names start with "SpawnPoint".</summary>
    private static bool TryReadSpawns(string regionName, out float[] positions)
    {
        var found = new List<float>();
        GameObject region = GameObject.Find(regionName);

        if (region != null)
        {
            foreach (Transform child in region.transform)
            {
                if (child.name.StartsWith("SpawnPoint"))
                {
                    found.Add(child.position.x);
                    found.Add(child.position.y);
                }
            }
        }

        positions = found.ToArray();
        if (positions.Length / 2 >= MatchRules.MaxPlayersPerTeam)
        {
            return true;
        }

        Debug.LogError($"Bake failed: {regionName} needs at least {MatchRules.MaxPlayersPerTeam} active children named SpawnPoint, found {positions.Length / 2}.", region);
        return false;
    }
}
