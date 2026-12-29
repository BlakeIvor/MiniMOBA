using LiteNetLib;
using MobaShared;

/// <summary>
/// One player in a match.
/// </summary>
public class PlayerData : MobileUnit
{
    private const float MovementSpeed = 4f; // World units per second
    private const float PlayerRadius = 0.5f;
    private const int PlayerHealth = 100;
    private static readonly AttackStats Attack = new(Damage: 10, IntervalMs: 1000, Range: 5f, ProjectileSpeed: 15f);

    public NetPeer Peer { get; }
    public bool Ready { get; set; }

    /// <summary>Index into the team's spawn points, or -1. No two teammates hold the same one.</summary>
    public int SpawnIndex { get; set; } = -1;

    public int MaxMana { get; } = 100;
    public int Mana { get; private set; }

    /// <summary>Match time at which a dead player comes back.</summary>
    public int RespawnAtMs { get; set; }

    public PlayerData(int id, string name, NetPeer peer)
        : base(id, name, PlayerRadius, PlayerHealth, MovementSpeed, Attack)
    {
        Peer = peer;
    }

    public override void Spawn(NetVector2 position)
    {
        base.Spawn(position);
        Mana = MaxMana;
    }
}
