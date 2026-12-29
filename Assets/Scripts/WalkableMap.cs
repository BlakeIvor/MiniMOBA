using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Root of the map that MiniMOBA > Bake Walkable Map exports for the server. Expects child tilemaps:
/// "Ground" (walkable) and "Walls" (not walkable, even on top of ground). Both real tiles and objects
/// painted with the GameObject brush count, one cell each.
/// Other obstacles, such as towers, need a Circle or Box Collider 2D set to Difference.
/// </summary>
public class WalkableMap : MonoBehaviour
{
    [Tooltip("Players' centres are kept roughly this far from walls and map edges. At 0.5, gaps must be at least 2 tiles wide to walk through.")]
    [Min(0f)] public float agentRadius = 0.5f;

    private Tilemap ground;
    private Tilemap walls;
    private TowerController[] towers;

    private void Awake()
    {
        Tilemap[] tilemaps = GetComponentsInChildren<Tilemap>();
        ground = tilemaps.FirstOrDefault(tilemap => tilemap.name == "Ground");
        walls = tilemaps.FirstOrDefault(tilemap => tilemap.name == "Walls");
        towers = GetComponentsInChildren<TowerController>();
    }

    /// <summary>Whether a position is on open ground. Only for visuals; the server decides where units can go.</summary>
    public bool IsWalkable(Vector2 position)
    {
        return ground != null && ground.HasTile(ground.WorldToCell(position))
            && (walls == null || !walls.HasTile(walls.WorldToCell(position)))
            && towers.All(tower => Vector2.Distance(tower.transform.position, position) > tower.Radius);
    }
}
