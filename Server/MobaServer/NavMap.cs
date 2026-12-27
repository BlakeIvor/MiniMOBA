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
    private const int VertsPerPoly = 6;

    public DtNavMesh Mesh { get; }

    /// <summary>Search range that covers the whole map from anywhere inside it.</summary>
    public RcVec3f Size { get; }

    private NavMap(DtNavMesh mesh, RcVec3f size)
    {
        Mesh = mesh;
        Size = size;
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
        var geometry = new RcSampleInputGeomProvider(ToRecastVertices(data.vertices), FaceUp(data));

        var config = new RcConfig(
            RcPartition.WATERSHED, CellSize, CellSize,
            agentMaxSlope: 45f, AgentHeight, data.agentRadius, AgentMaxClimb,
            regionMinSize: 8, regionMergeSize: 20,
            edgeMaxLen: 12f, edgeMaxError: 1f, VertsPerPoly,
            detailSampleDist: 0f, detailSampleMaxError: 0f,
            filterLowHangingObstacles: false, filterLedgeSpans: false, filterWalkableLowHeightSpans: false,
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

        return new NavMap(mesh, new RcVec3f(max.X - min.X + 1f, AgentHeight, max.Z - min.Z + 1f));
    }

    private static float[] ToRecastVertices(float[] vertices)
    {
        var result = new float[vertices.Length / 2 * 3];
        for (int i = 0; i < vertices.Length / 2; i++)
        {
            result[i * 3] = vertices[i * 2];
            result[i * 3 + 2] = vertices[i * 2 + 1];
        }

        return result;
    }

    /// <summary>Recast only treats upward-facing triangles as ground, so make them all wind the same way.</summary>
    private static int[] FaceUp(MapData data)
    {
        var triangles = (int[])data.triangles.Clone();
        float[] v = data.vertices;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            int a = triangles[i] * 2, b = triangles[i + 1] * 2, c = triangles[i + 2] * 2;
            float cross = (v[b] - v[a]) * (v[c + 1] - v[a + 1]) - (v[b + 1] - v[a + 1]) * (v[c] - v[a]);

            if (cross > 0)
            {
                (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            }
        }

        return triangles;
    }
}
