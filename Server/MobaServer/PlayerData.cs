using System.Numerics;
using LiteNetLib;
using MobaShared;

/// <summary>
/// One player in a match: who they are, their stats, and where they are walking.
/// </summary>
public class PlayerData
{
    private const float MovementSpeed = 4f; // World units per second

    private int nextCorner;

    public int Id { get; }
    public string Name { get; }
    public NetPeer Peer { get; }

    public Team Team { get; set; }
    public bool Ready { get; set; }

    /// <summary>Index into the team's spawn points, or -1. No two teammates hold the same one.</summary>
    public int SpawnIndex { get; set; } = -1;

    public int MaxHealth { get; } = 100;
    public int Health { get; private set; }
    public int MaxMana { get; } = 100;
    public int Mana { get; private set; }

    public bool IsAlive => Health > 0;

    /// <summary>Match time at which a dead player comes back.</summary>
    public int RespawnAtMs { get; set; }

    public NetVector2 CurrentPosition { get; private set; }

    /// <summary>Corners left to walk through. Call StartPath after refilling it.</summary>
    public List<NetVector2> Path { get; } = new();

    public PlayerData(int id, string name, NetPeer peer)
    {
        Id = id;
        Name = name;
        Peer = peer;
    }

    /// <summary>Puts the player at a position, standing still, with full health and mana.</summary>
    public void Spawn(NetVector2 position)
    {
        CurrentPosition = position;
        Health = MaxHealth;
        Mana = MaxMana;
        Stop();
    }

    public void TakeDamage(int amount) => Health = Math.Clamp(Health - amount, 0, MaxHealth);

    public void SpendMana(int amount) => Mana = Math.Clamp(Mana - amount, 0, MaxMana);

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
