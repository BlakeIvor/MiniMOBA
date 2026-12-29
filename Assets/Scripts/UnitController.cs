using MobaShared;
using UnityEngine;

/// <summary>
/// Anything with health that can attack or be attacked, as shown on this client.
/// </summary>
[RequireComponent(typeof(OverheadBars))]
public abstract class UnitController : MonoBehaviour
{
    public int Id { get; private set; }
    public Team Team { get; private set; }
    public bool IsAlive { get; protected set; }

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
        ProjectileVisual.Launch(this, target, travelSeconds, Sprite.sharedMaterial);
    }
}
