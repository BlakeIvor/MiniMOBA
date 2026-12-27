using System.IO;
using MobaShared;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Exports the scene's WalkableMap as triangles for the server's navmesh.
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

        CompositeCollider2D composite = maps[0].GetComponent<CompositeCollider2D>();
        if (composite.geometryType != CompositeCollider2D.GeometryType.Polygons)
        {
            Debug.LogError("Bake failed: set the CompositeCollider2D's Geometry Type to Polygons.", composite);
            return;
        }

        Physics2D.SyncTransforms();
        composite.GenerateGeometry();

        Mesh mesh = composite.CreateMesh(true, true); // World space
        if (mesh == null || mesh.vertexCount == 0)
        {
            Debug.LogError("Bake failed: no walkable area. Check the child colliders' Composite Operation.", composite);
            return;
        }

        Vector3[] vertices = mesh.vertices;
        var data = new MapData
        {
            agentRadius = maps[0].agentRadius,
            vertices = new float[vertices.Length * 2],
            triangles = mesh.triangles
        };
        Object.DestroyImmediate(mesh);

        for (int i = 0; i < vertices.Length; i++)
        {
            data.vertices[i * 2] = vertices[i].x;
            data.vertices[i * 2 + 1] = vertices[i].y;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
        File.WriteAllText(OutputPath, JsonUtility.ToJson(data, true) + "\n");
        AssetDatabase.Refresh();
        Debug.Log($"Baked {data.triangles.Length / 3} walkable triangles to {OutputPath}. Rebuild and restart the server to use it.");
    }
}
