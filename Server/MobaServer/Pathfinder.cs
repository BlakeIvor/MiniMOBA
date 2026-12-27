using DotRecast.Core.Numerics;
using DotRecast.Detour;
using MobaShared;

/// <summary>
/// Finds paths on a NavMap. Holds search state, so each match needs its own.
/// </summary>
public sealed class Pathfinder
{
    private const int MaxPathPolygons = 512;

    private readonly NavMap map;
    private readonly DtNavMeshQuery query;
    private readonly DtQueryDefaultFilter filter = new();
    private readonly long[] polygons = new long[MaxPathPolygons];
    private readonly DtStraightPath[] corners = new DtStraightPath[MaxPathPolygons];

    public Pathfinder(NavMap map)
    {
        this.map = map;
        query = new DtNavMeshQuery(map.Mesh);
    }

    public NetVector2 GetNearestWalkable(NetVector2 position)
    {
        return TryFindNearest(position, out _, out RcVec3f nearest) ? ToNetVector2(nearest) : position;
    }

    /// <summary>
    /// Fills path with the corners to walk through, ending at the walkable point closest to the goal.
    /// </summary>
    public bool TryFindPath(NetVector2 start, NetVector2 goal, List<NetVector2> path)
    {
        path.Clear();

        if (!TryFindNearest(start, out long startPoly, out RcVec3f startPoint) ||
            !TryFindNearest(goal, out long goalPoly, out RcVec3f goalPoint))
        {
            return false;
        }

        DtStatus status = query.FindPath(startPoly, goalPoly, startPoint, goalPoint, filter, polygons, out int polygonCount, MaxPathPolygons);
        if (status.Failed() || polygonCount == 0)
        {
            return false;
        }

        // The goal is cut off from the start: get as close as the reachable area allows.
        if (polygons[polygonCount - 1] != goalPoly)
        {
            query.ClosestPointOnPoly(polygons[polygonCount - 1], goalPoint, out goalPoint, out _);
        }

        status = query.FindStraightPath(startPoint, goalPoint, polygons, polygonCount, corners, out int cornerCount, MaxPathPolygons, 0);
        if (status.Failed())
        {
            return false;
        }

        // The first corner is the start itself.
        for (int i = 1; i < cornerCount; i++)
        {
            path.Add(ToNetVector2(corners[i].pos));
        }

        return true;
    }

    private bool TryFindNearest(NetVector2 position, out long polygon, out RcVec3f nearest)
    {
        // Pull far-away clicks to the map's edge first, so the search range always reaches the mesh.
        map.Mesh.ComputeBounds(out RcVec3f min, out RcVec3f max);
        var center = new RcVec3f(
            Math.Clamp(position.X, min.X, max.X),
            min.Y,
            Math.Clamp(position.Y, min.Z, max.Z));

        DtStatus status = query.FindNearestPoly(center, map.Size, filter, out polygon, out nearest, out _);
        return status.Succeeded() && polygon != 0;
    }

    private static NetVector2 ToNetVector2(RcVec3f value) => new(value.X, value.Z);
}
