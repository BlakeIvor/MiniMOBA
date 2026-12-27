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
    }
}
