using MobaShared;
using UnityEngine;

/// <summary>
/// An AI unit that spawns in waves, such as a Dmon. Put this on a prefab, set its stats, and add the prefab to
/// the scene's WaveManager. The server runs the unit, so stats only change after MiniMOBA > Export Waves.
/// </summary>
[RequireComponent(typeof(SpriteRenderer))]
public class MinionController : MobileUnitController
{
    [Header("Health")]
    [SerializeField, Min(1)] private int maxHealth = 50;

    [Header("Attack")]
    [SerializeField, Min(0)] private int attackDamage = 3;
    [Tooltip("Seconds between two attacks.")]
    [SerializeField, Min(0.05f)] private float attackInterval = 1f;
    [Tooltip("World units between the edges of both units. The red circle shows it.")]
    [SerializeField, Min(0f)] private float attackRange = 3f;
    [Tooltip("World units per second.")]
    [SerializeField, Min(0.1f)] private float projectileSpeed = 12f;

    [Header("Body")]
    [Tooltip("World units per second. Players move at 4.")]
    [SerializeField, Min(0f)] private float moveSpeed = 3f;
    [Tooltip("Size for range, clicking and keeping apart, in world units. Match it to the sprite; the green circle shows it.")]
    [SerializeField, Min(0.05f)] private float radius = 0.35f;
    [Tooltip("Tints the sprite in the team's color. Turn off for art that has its own colors.")]
    [SerializeField] private bool useTeamColor = true;

    public override float Radius => radius;

    // Being pushed aside by other minions is slower than walking, and should not turn it
    protected override float MinTurningSpeed => Mathf.Max(0.1f, moveSpeed * 0.75f);

    /// <summary>The stats in the form the server loads.</summary>
    public MinionStats GetStats()
    {
        return new MinionStats
        {
            maxHealth = maxHealth,
            attackDamage = attackDamage,
            attackIntervalSeconds = attackInterval,
            attackRange = attackRange,
            projectileSpeed = projectileSpeed,
            moveSpeed = moveSpeed,
            radius = radius
        };
    }

    public void Initialize(int id, Team team)
    {
        SetIdentity(id, team);
        if (useTeamColor)
        {
            Sprite.color = TeamColors.Get(team);
        }
    }

    public override void Die()
    {
        IsAlive = false;
        Destroy(gameObject);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(transform.position, radius);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, radius + attackRange);
    }
}
