using MobaShared;

/// <summary>
/// An AI unit from a wave. Walks to the enemy towers, but attacks enemy players and minions in range first.
/// </summary>
public sealed class Minion : MobileUnit
{
    public Minion(int id, Team team, WaveGroup group)
        : base(id, $"{team} {group.unitName} {id}", group.stats.radius, group.stats.maxHealth, group.stats.moveSpeed, ToAttackStats(group.stats))
    {
        Team = team;
    }

    /// <summary>
    /// Stays on an enemy unit while it is in range, otherwise picks the closest one in range. Without any,
    /// goes for the living enemy tower closest to the middle of the map.
    /// </summary>
    public void ChooseTarget(IEnumerable<Unit> units, IEnumerable<Tower> towers, NetVector2 mapCenter)
    {
        if (AttackTarget is not (null or Tower) && CanAttack(AttackTarget) && IsInRange(AttackTarget))
        {
            return;
        }

        Unit? target = FindClosestInRange(units)
            ?? towers.Where(CanAttack).MinBy(tower => tower.DistanceTo(mapCenter));

        if (target != AttackTarget)
        {
            AttackTarget = target;
            NextChaseAtMs = 0;
        }
    }

    private static AttackStats ToAttackStats(MinionStats stats)
    {
        return new AttackStats(stats.attackDamage, (int)(stats.attackIntervalSeconds * 1000f), stats.attackRange, stats.projectileSpeed);
    }
}
