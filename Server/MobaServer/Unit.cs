using MobaShared;

/// <summary>How a unit attacks. Range is measured between the edges of both units.</summary>
public sealed record AttackStats(int Damage, int IntervalMs, float Range, float ProjectileSpeed);

/// <summary>
/// Anything that has health and can attack or be attacked.
/// </summary>
public abstract class Unit
{
    private readonly AttackStats attack;
    private int nextAttackAtMs;

    public int Id { get; }
    public string Name { get; }
    public Team Team { get; set; }
    public float Radius { get; }
    public int AttackDamage => attack.Damage;

    public NetVector2 CurrentPosition { get; protected set; }

    public int MaxHealth { get; }
    public int Health { get; protected set; }
    public bool IsAlive => Health > 0;

    /// <summary>Who this unit is attacking, or null.</summary>
    public Unit? AttackTarget { get; set; }

    protected Unit(int id, string name, float radius, int maxHealth, AttackStats attack)
    {
        Id = id;
        Name = name;
        Radius = radius;
        MaxHealth = maxHealth;
        this.attack = attack;
    }

    public void TakeDamage(int amount) => Health = Math.Clamp(Health - amount, 0, MaxHealth);

    public bool CanAttack(Unit other) => other.IsAlive && other.Team != Team;

    public float DistanceTo(Unit other) => DistanceTo(other.CurrentPosition);

    public float DistanceTo(NetVector2 position)
    {
        float x = position.X - CurrentPosition.X;
        float y = position.Y - CurrentPosition.Y;
        return MathF.Sqrt(x * x + y * y);
    }

    public bool IsInRange(Unit other) => DistanceTo(other) - Radius - other.Radius <= attack.Range;

    /// <summary>The closest unit that can be attacked from here, or null.</summary>
    protected Unit? FindClosestInRange(IEnumerable<Unit> units)
    {
        return units.Where(unit => CanAttack(unit) && IsInRange(unit)).MinBy(DistanceTo);
    }

    /// <summary>
    /// Attacks if the last attack was long enough ago. The cooldown survives new commands and respawning,
    /// so neither can be used to attack faster.
    /// </summary>
    /// <param name="toleranceMs">How late an attack may be, due to the update rate, without slowing the attack speed.</param>
    /// <param name="travelMs">How long the projectile takes to reach the target from here.</param>
    public bool TryAttack(Unit target, int nowMs, int toleranceMs, out int travelMs)
    {
        travelMs = 0;
        if (nowMs < nextAttackAtMs)
        {
            return false;
        }

        nextAttackAtMs = Math.Max(nextAttackAtMs, nowMs - toleranceMs) + attack.IntervalMs;
        travelMs = (int)(DistanceTo(target) / attack.ProjectileSpeed * 1000f);
        return true;
    }
}
