using UnityEngine;

/// <summary>
/// Marks the composite collider that defines where players can walk. Child colliders set to
/// Merge add ground; child colliders set to Difference cut out walls.
/// Run MiniMOBA > Bake Walkable Map after changing it.
/// </summary>
[RequireComponent(typeof(CompositeCollider2D))]
public class WalkableMap : MonoBehaviour
{
    [Tooltip("Players' centres are kept roughly this far from walls and map edges.")]
    [Min(0f)] public float agentRadius = 0.5f;
}
