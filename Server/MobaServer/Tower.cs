using MobaShared;

/// <summary>
/// A tower. Stands still and attacks enemy players that come close. Does not respawn.
/// </summary>
public sealed class Tower : Unit
{
    private const int TowerHealth = 300;
    private static readonly AttackStats Attack = new(Damage: 10, IntervalMs: 1000, Range: 6.5f, ProjectileSpeed: 15f);

    public Tower(int id, TowerData data) : base(id, $"{data.team} tower {id}", data.radius, TowerHealth, Attack)
    {
        Team = data.team;
        CurrentPosition = new NetVector2(data.x, data.y);
        Health = MaxHealth;
    }

    /// <summary>Stays on the same player while possible, otherwise picks the closest one in range.</summary>
    public void ChooseTarget(IEnumerable<Unit> candidates)
    {
        if (AttackTarget != null && CanAttack(AttackTarget) && IsInRange(AttackTarget))
        {
            return;
        }

        AttackTarget = candidates.Where(unit => CanAttack(unit) && IsInRange(unit)).MinBy(DistanceTo);
    }
}
