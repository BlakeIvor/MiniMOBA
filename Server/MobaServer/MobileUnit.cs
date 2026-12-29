using System.Numerics;
using MobaShared;

/// <summary>
/// A unit that can walk along a path.
/// </summary>
public abstract class MobileUnit : Unit
{
    private readonly float movementSpeed; // World units per second
    private int nextCorner;
    private NetVector2 lastSentPosition;

    /// <summary>Match time at which the path to an attack target may be recalculated.</summary>
    public int NextChaseAtMs { get; set; }

    /// <summary>Corners left to walk through. Call StartPath after refilling it.</summary>
    public List<NetVector2> Path { get; } = new();

    protected MobileUnit(int id, string name, float radius, int maxHealth, float movementSpeed, AttackStats attack)
        : base(id, name, radius, maxHealth, attack)
    {
        this.movementSpeed = movementSpeed;
    }

    /// <summary>Puts the unit at a position with full health, without any orders.</summary>
    public virtual void Spawn(NetVector2 position)
    {
        CurrentPosition = position;
        lastSentPosition = position;
        Health = MaxHealth;
        AttackTarget = null;
        NextChaseAtMs = 0;
        Stop();
    }

    public void StartPath() => nextCorner = 0;

    public void Stop()
    {
        Path.Clear();
        nextCorner = 0;
    }

    public void MoveTo(NetVector2 position) => CurrentPosition = position;

    /// <summary>Returns true once for every change of position, so that only units that moved are sent.</summary>
    public bool TakeHasMoved()
    {
        bool moved = CurrentPosition.X != lastSentPosition.X || CurrentPosition.Y != lastSentPosition.Y;
        lastSentPosition = CurrentPosition;
        return moved;
    }

    public void MoveAlongPath(float deltaTimeSeconds)
    {
        var current = new Vector2(CurrentPosition.X, CurrentPosition.Y);
        float remaining = movementSpeed * deltaTimeSeconds;

        while (remaining > 0 && nextCorner < Path.Count)
        {
            var corner = new Vector2(Path[nextCorner].X, Path[nextCorner].Y);
            float distance = Vector2.Distance(current, corner);

            if (distance > remaining)
            {
                current += (corner - current) / distance * remaining;
                break;
            }

            current = corner;
            remaining -= distance;
            nextCorner++;
        }

        CurrentPosition = new NetVector2(current.X, current.Y);
    }
}
