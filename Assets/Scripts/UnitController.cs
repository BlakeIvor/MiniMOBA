using MobaShared;
using UnityEngine;

/// <summary>
/// Anything with health that can attack or be attacked, as shown on this client.
/// </summary>
[RequireComponent(typeof(OverheadBars))]
public abstract class UnitController : MonoBehaviour
{
    [Tooltip("Where projectiles come out. Use a child object at the tip of the weapon; on towers, a child of a turret part so that it turns along. Left empty = the unit's center.")]
    [SerializeField] private Transform projectileSpawnPoint;

    public int Id { get; private set; }
    public Team Team { get; private set; }
    public bool IsAlive { get; protected set; }

    /// <summary>Direction the unit faces right now, in degrees: 0 = right, 90 = up.</summary>
    protected abstract float FacingAngle { get; }

    /// <summary>World units around the centre that count as clicking on this unit.</summary>
    public abstract float Radius { get; }

    protected SpriteRenderer Sprite { get; private set; }
    protected OverheadBars Bars { get; private set; }

    protected virtual void Awake()
    {
        Sprite = GetComponent<SpriteRenderer>();
        Bars = GetComponent<OverheadBars>();
    }

    protected void SetIdentity(int id, Team team)
    {
        Id = id;
        Team = team;
    }

    public void SetStats(int health, int maxHealth, int mana, int maxMana)
    {
        Bars.SetHealth(health, maxHealth);
        Bars.SetMana(mana, maxMana);
    }

    public abstract void Die();

    /// <summary>Shows an attack that lands after the given time. The server handles the damage.</summary>
    public virtual void FireAt(UnitController target, float travelSeconds)
    {
        ProjectileVisual.Launch(GetProjectileStart(target), target, travelSeconds, Sprite.sharedMaterial);
    }

    /// <summary>
    /// The spawn point's position once the unit faces the target. It may still be turning, and the projectile
    /// should not come out of its back.
    /// </summary>
    private Vector2 GetProjectileStart(UnitController target)
    {
        Vector2 center = transform.position;
        if (projectileSpawnPoint == null)
        {
            return center;
        }

        Vector3 local = transform.InverseTransformPoint(projectileSpawnPoint.position);
        if (Sprite.flipY)
        {
            local.y = -local.y; // Mirroring a sprite does not move its child objects
        }

        Vector2 offset = (Vector2)transform.TransformPoint(local) - center;
        Vector2 toTarget = (Vector2)target.transform.position - center;
        float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
        return center + (Vector2)(Quaternion.Euler(0f, 0f, targetAngle - FacingAngle) * offset);
    }
}
