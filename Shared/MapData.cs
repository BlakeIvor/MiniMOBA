using System;

namespace MobaShared
{
    /// <summary>
    /// Walkable terrain baked by the Unity editor and loaded by the server.
    /// </summary>
    [Serializable]
    public class MapData
    {
        public float agentRadius;
        public float[] vertices = Array.Empty<float>();  // x0, y0, x1, y1, ...
        public int[] triangles = Array.Empty<int>();      // three vertex indices per triangle
        // Obstacles standing on the walkable area, such as towers. Same layout as above.
        public float[] obstacleVertices = Array.Empty<float>();
        public int[] obstacleTriangles = Array.Empty<int>();

        public float[] redSpawns = Array.Empty<float>();   // x0, y0, x1, y1, ...
        public float[] blueSpawns = Array.Empty<float>();
        public TowerData[] towers = Array.Empty<TowerData>();
    }

    [Serializable]
    public class TowerData
    {
        public Team team;
        public float x;
        public float y;
        public float radius;
    }
}
