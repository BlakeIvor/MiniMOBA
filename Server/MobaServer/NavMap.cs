using System.Text.Json;
using DotRecast.Core.Numerics;
using DotRecast.Detour;
using DotRecast.Recast;
using DotRecast.Recast.Geom;
using MobaShared;

/// <summary>
/// Navmesh built from the map baked in Unity. Read-only once built, so all matches share one.
/// Unity's (x, y) is Recast's (x, z); Recast's y (height) is always flat here.
/// </summary>
public sealed class NavMap
{
    private const float CellSize = 0.05f; // Smaller follows walls more closely but builds slower on big maps
    private const float AgentHeight = 2f;
    private const float AgentMaxClimb = 0.5f;

    // Obstacles hang over the ground like a ceiling too low to walk under. Recast then blocks the ground
    // below and keeps players the agent radius away from it, just like it does for map edges.
    private const float ObstacleHeight = 1f;
    private const int VertsPerPoly = 6;

    public DtNavMesh Mesh { get; }

    /// <summary>Search range that covers the whole map from anywhere inside it.</summary>
    public RcVec3f Size { get; }

    /// <summary>Spawn points by team, moved onto walkable ground.</summary>
    public IReadOnlyDictionary<Team, NetVector2[]> Spawns { get; }

    public IReadOnlyList<TowerData> Towers { get; }

    public NetVector2 Center { get; }

    /// <summary>Where each team's waves appear: the middle of its spawn points.</summary>
    public IReadOnlyDictionary<Team, NetVector2> WaveSpawns { get; }

    private NavMap(DtNavMesh mesh, RcVec3f size, MapData data)
    {
        mesh.ComputeBounds(out RcVec3f min, out RcVec3f max);
        Center = new NetVector2((min.X + max.X) / 2f, (min.Z + max.Z) / 2f);
        Towers = data.towers;
        Mesh = mesh;
        Size = size;

        var pathfinder = new Pathfinder(this);
        Spawns = new Dictionary<Team, NetVector2[]>
        {
            [Team.Red] = ToSpawnPoints(data.redSpawns, Team.Red, pathfinder),
            [Team.Blue] = ToSpawnPoints(data.blueSpawns, Team.Blue, pathfinder)
        };
        WaveSpawns = Spawns.ToDictionary(
            team => team.Key,
            team => pathfinder.GetNearestWalkable(new NetVector2(team.Value.Average(p => p.X), team.Value.Average(p => p.Y))));
    }

    public static NavMap Load(string path)
    {
        var options = new JsonSerializerOptions { IncludeFields = true };
        MapData? data = JsonSerializer.Deserialize<MapData>(File.ReadAllText(path), options);

        if (data == null || data.vertices.Length < 6 || data.triangles.Length < 3)
        {
            throw new InvalidDataException("The map has no walkable triangles.");
        }

        return Build(data);
    }

    private static NavMap Build(MapData data)
    {
        int groundVertexCount = data.vertices.Length / 2;
        float[] vertices = ToRecastVertices(data.vertices, 0f)
            .Concat(ToRecastVertices(data.obstacleVertices, ObstacleHeight))
            .ToArray();
        int[] triangles = Orient(data.vertices, data.triangles, faceUp: true)
            .Concat(Orient(data.obstacleVertices, data.obstacleTriangles, faceUp: false).Select(index => index + groundVertexCount))
            .ToArray();
        var geometry = new RcSampleInputGeomProvider(vertices, triangles);

        var config = new RcConfig(
            RcPartition.WATERSHED, CellSize, CellSize,
            agentMaxSlope: 45f, AgentHeight, data.agentRadius, AgentMaxClimb,
            regionMinSize: 8, regionMergeSize: 20,
            edgeMaxLen: 12f, edgeMaxError: 1f, VertsPerPoly,
            detailSampleDist: 0f, detailSampleMaxError: 0f,
            filterLowHangingObstacles: false, filterLedgeSpans: false, filterWalkableLowHeightSpans: true,
            new RcAreaModification(1), buildMeshDetail: false);

        RcVec3f min = geometry.GetMeshBoundsMin();
        RcVec3f max = geometry.GetMeshBoundsMax();
        RcPolyMesh poly = new RcBuilder().Build(geometry, new RcBuilderConfig(config, min, max), false).Mesh;

        if (poly.npolys == 0)
        {
            throw new InvalidDataException("Nothing is walkable. The map may be too narrow for its agent radius.");
        }

        Array.Fill(poly.flags, 1, 0, poly.npolys); // Queries skip polygons that have no flags

        DtMeshData meshData = DtNavMeshBuilder.CreateNavMeshData(new DtNavMeshCreateParams
        {
            verts = poly.verts,
            vertCount = poly.nverts,
            polys = poly.polys,
            polyAreas = poly.areas,
            polyFlags = poly.flags,
            polyCount = poly.npolys,
            nvp = poly.nvp,
            walkableHeight = AgentHeight,
            walkableRadius = data.agentRadius,
            walkableClimb = AgentMaxClimb,
            bmin = poly.bmin,
            bmax = poly.bmax,
            cs = CellSize,
            ch = CellSize,
            buildBvTree = true
        });

        var mesh = new DtNavMesh();
        if (meshData == null || mesh.Init(meshData, VertsPerPoly, 0).Failed())
        {
            throw new InvalidDataException("Could not build a navmesh from the map.");
        }

        return new NavMap(mesh, new RcVec3f(max.X - min.X + 1f, AgentHeight, max.Z - min.Z + 1f), data);
    }

    private static NetVector2[] ToSpawnPoints(float[] positions, Team team, Pathfinder pathfinder)
    {
        if (positions.Length / 2 < MatchRules.MaxPlayersPerTeam)
        {
            throw new InvalidDataException($"The map needs {MatchRules.MaxPlayersPerTeam} {team} spawn points, but has {positions.Length / 2}.");
        }

        var spawns = new NetVector2[positions.Length / 2];
        for (int i = 0; i < spawns.Length; i++)
        {
            spawns[i] = pathfinder.GetNearestWalkable(new NetVector2(positions[i * 2], positions[i * 2 + 1]));
        }

        return spawns;
    }

    private static float[] ToRecastVertices(float[] vertices, float height)
    {
        var result = new float[vertices.Length / 2 * 3];
        for (int i = 0; i < vertices.Length / 2; i++)
        {
            result[i * 3] = vertices[i * 2];
            result[i * 3 + 1] = height;
            result[i * 3 + 2] = vertices[i * 2 + 1];
        }

        return result;
    }

    /// <summary>Makes all triangles wind the same way. Recast only lets players stand on ones that face up.</summary>
    private static int[] Orient(float[] v, int[] source, bool faceUp)
    {
        var triangles = (int[])source.Clone();

        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i] * 2, b = triangles[i + 1] * 2, c = triangles[i + 2] * 2;
            float cross = (v[b] - v[a]) * (v[c + 1] - v[a + 1]) - (v[b + 1] - v[a + 1]) * (v[c] - v[a]);

            if (cross > 0 == faceUp)
            {
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
        }

        return triangles;
    }
}
