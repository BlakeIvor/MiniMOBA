using System.Numerics;
using LiteNetLib;
using MobaShared;

/// <summary>
/// One player in a match: who they are, their stats, and where they are walking.
/// </summary>
public class PlayerData : Unit
{
    private const float MovementSpeed = 4f; // World units per second
    private const float PlayerRadius = 0.5f;
    private const int PlayerHealth = 100;
    private static readonly AttackStats Attack = new(Damage: 10, IntervalMs: 1000, Range: 5f, ProjectileSpeed: 15f);

    private int nextCorner;

    public NetPeer Peer { get; }

    public bool Ready { get; set; }

    /// <summary>Index into the team's spawn points, or -1. No two teammates hold the same one.</summary>
    public int SpawnIndex { get; set; } = -1;

    public int MaxMana { get; } = 100;
    public int Mana { get; private set; }

    /// <summary>Match time at which a dead player comes back.</summary>
    public int RespawnAtMs { get; set; }

    /// <summary>Match time at which the path to an attack target may be recalculated.</summary>
    public int NextChaseAtMs { get; set; }

    /// <summary>Corners left to walk through. Call StartPath after refilling it.</summary>
    public List<NetVector2> Path { get; } = new();

    public PlayerData(int id, string name, NetPeer peer) : base(id, name, PlayerRadius, PlayerHealth, Attack)
    {
        Peer = peer;
    }

    /// <summary>Puts the player at a position, standing still, with full health and mana.</summary>
    public void Spawn(NetVector2 position)
    {
        CurrentPosition = position;
        Health = MaxHealth;
        Mana = MaxMana;
        AttackTarget = null;
        Stop();
    }

    public void StartPath() => nextCorner = 0;

    public void Stop()
    {
        Path.Clear();
        nextCorner = 0;
    }

    /// <summary>Returns true if the player moved.</summary>
    public bool MoveAlongPath(float deltaTimeSeconds)
    {
        if (deltaTimeSeconds <= 0 || nextCorner >= Path.Count)
        {
            return false;
        }

        var current = new Vector2(CurrentPosition.X, CurrentPosition.Y);
        float remaining = MovementSpeed * deltaTimeSeconds;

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
        return true;
    }
}
