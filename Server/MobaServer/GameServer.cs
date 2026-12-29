using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;

/// <summary>
/// One match, from lobby to finish. Owns its socket, world and players, and runs on its own thread.
/// Only Start(), TryReserveSlot() and IsFinished are used from the matchmaker thread.
/// </summary>
public sealed class GameServer
{
    private enum Phase
    {
        Lobby,
        Countdown,
        Playing
    }

    private const int UpdateIntervalMs = 50;
    private const int CountdownMs = 5000;
    private const int RespawnDelayMs = 10000;
    private const bool EnablePathLogging = true;
    private const int ChaseIntervalMs = 200; // How often the path to an attack target is recalculated
    private const int FirstTowerId = 1000; // Far above any player id, since players and towers share one id space

    private readonly int port;
    private readonly NavMap map;
    private readonly Pathfinder pathfinder;
    private readonly JoinTickets tickets = new(MatchRules.MaxPlayers);

    private readonly EventBasedNetListener listener = new();
    private readonly NetManager server;
    private readonly Thread thread;

    private readonly Dictionary<NetPeer, string> connectedNames = new(); // Everyone connected, registered or not
    private readonly Dictionary<NetPeer, PlayerData> players = new();
    private readonly List<Tower> towers;
    private readonly List<Projectile> projectiles = new();

    private Phase phase = Phase.Lobby;
    private int nextPlayerId = 1;
    private int countdownEndsAtMs;
    private long startedAtMs;

    /// <summary>An attack on its way. It always hits, however the target moves; clients only draw it.</summary>
    private readonly record struct Projectile(Unit Attacker, Unit Target, int LandsAtMs);

    public bool IsFinished => !thread.IsAlive;

    private int MatchTimeMs => (int)(Environment.TickCount64 - startedAtMs);

    public GameServer(int port, NavMap map)
    {
        this.port = port;
        this.map = map;
        pathfinder = new Pathfinder(map);
        towers = map.Towers.Select((data, i) => new Tower(FirstTowerId + i, data)).ToList();
        server = new NetManager(listener);
        thread = new Thread(Run) { IsBackground = true, Name = $"Match-{port}" };
    }

    public bool TryReserveSlot(string username, out string ticket) => tickets.TryReserve(username, out ticket);

    public bool Start()
    {
        InitializeEventListeners();

        if (!server.Start(port))
        {
            return false;
        }

        startedAtMs = Environment.TickCount64;
        thread.Start();
        Log("Lobby open.");
        return true;
    }

    private void Run()
    {
        try
        {
            int lastUpdateMs = MatchTimeMs;

            while (!tickets.TryCloseIfEmpty())
            {
                server.PollEvents();
                LandProjectiles(); // Every pass rather than every update, for more exact timing

                int elapsedMs = MatchTimeMs - lastUpdateMs;
                if (elapsedMs >= UpdateIntervalMs)
                {
                    lastUpdateMs += elapsedMs;

                    if (phase == Phase.Playing)
                    {
                        RespawnPlayers();
                        UpdateTowers();
                        UpdatePlayerAttacks();
                        MovePlayers(elapsedMs / 1000f);
                    }
                    else
                    {
                        UpdateLobby();
                    }
                }

                Thread.Sleep(15);
            }
        }
        catch (Exception ex)
        {
            // One broken match must not take down the whole process.
            Log($"Match crashed: {ex}");
        }
        finally
        {
            tickets.TryClose();
            server.Stop();
        }
    }

    private void InitializeEventListeners()
    {
        listener.ConnectionRequestEvent += request =>
        {
            if (!request.Data.TryGetString(out string ticket) || !tickets.TryRedeem(ticket, out string username))
            {
                request.Reject();
                return;
            }

            connectedNames[request.Accept()] = username;
            Log($"{username} joined.");
        };

        listener.PeerDisconnectedEvent += (peer, info) =>
        {
            if (connectedNames.Remove(peer))
            {
                tickets.OnDisconnected();
            }

            if (players.Remove(peer, out PlayerData? player))
            {
                Log($"{player.Name} disconnected: {info.Reason}");
                player.TakeDamage(player.Health); // Makes everyone attacking them stop
                OnPlayerLeft(player);
            }
        };

        listener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
        {
            try
            {
                OnDataReceived(peer, reader);
            }
            finally
            {
                reader.Recycle();
            }
        };
    }

    private void OnDataReceived(NetPeer peer, NetPacketReader reader)
    {
        if (reader.AvailableBytes < 1)
        {
            return;
        }

        var messageType = (MessageType)reader.GetByte();

        if (messageType == MessageType.RegisterRequest)
        {
            HandleRegisterRequest(peer);
            return;
        }

        if (!players.TryGetValue(peer, out PlayerData? player))
        {
            return;
        }

        switch (messageType)
        {
            case MessageType.SetReady:
                HandleSetReady(player, reader);
                break;

            case MessageType.PlayerMovement:
                HandlePlayerMovement(player, reader);
                break;

            case MessageType.AttackUnit:
                HandleAttackUnit(player, reader);
                break;

            default:
                Log($"Unexpected message {messageType} from {player.Name}");
                break;
        }
    }

    // ---- Lobby ----

    private void HandleRegisterRequest(NetPeer peer)
    {
        if (players.ContainsKey(peer) || !connectedNames.TryGetValue(peer, out string? name))
        {
            return;
        }

        var player = new PlayerData(nextPlayerId++, name, peer);
        players[peer] = player;

        NetDataWriter writer = Message(MessageType.RegisterAcknowledge);
        writer.Put(player.Id);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);

        AssignTeams();
        BroadcastLobbyState();
        Log($"{name} registered as player {player.Id}. Total players: {players.Count}");
    }

    private void HandleSetReady(PlayerData player, NetPacketReader reader)
    {
        if (phase == Phase.Playing || !reader.TryGetBool(out bool ready) || player.Ready == ready)
        {
            return;
        }

        player.Ready = ready;
        BroadcastLobbyState();
    }

    private void OnPlayerLeft(PlayerData player)
    {
        if (phase == Phase.Playing)
        {
            NetDataWriter writer = Message(MessageType.PlayerLeft);
            writer.Put(player.Id);
            Broadcast(writer);
            return;
        }

        AssignTeams();
        BroadcastLobbyState();
    }

    /// <summary>Alternates teams in join order, so they stay even whoever leaves the lobby.</summary>
    private void AssignTeams()
    {
        int index = 0;
        foreach (PlayerData player in players.Values.OrderBy(p => p.Id))
        {
            player.Team = index++ % 2 == 0 ? Team.Red : Team.Blue;
        }
    }

    private bool EveryoneIsReady()
    {
        return players.Count >= 2
            && players.Count % 2 == 0
            && players.Count == connectedNames.Count
            && players.Values.All(p => p.Ready);
    }

    private void UpdateLobby()
    {
        if (phase == Phase.Lobby)
        {
            // Closing the lobby sends later players to another one instead of making the teams uneven.
            if (EveryoneIsReady() && tickets.TryClose())
            {
                phase = Phase.Countdown;
                countdownEndsAtMs = MatchTimeMs + CountdownMs;
                BroadcastLobbyState();
                Log("Everyone is ready, starting countdown.");
            }
        }
        else if (!EveryoneIsReady())
        {
            phase = Phase.Lobby;
            tickets.Reopen();
            BroadcastLobbyState();
            Log("Countdown cancelled.");
        }
        else if (MatchTimeMs >= countdownEndsAtMs)
        {
            StartMatch();
        }
    }

    private void StartMatch()
    {
        phase = Phase.Playing;
        Broadcast(Message(MessageType.MatchStarted));

        foreach (Tower tower in towers)
        {
            NetDataWriter writer = Message(MessageType.TowerSpawn);
            writer.Put(tower.Id);
            writer.Put((byte)tower.Team);
            writer.Put(tower.CurrentPosition.X);
            writer.Put(tower.CurrentPosition.Y);
            Broadcast(writer);
            BroadcastStats(tower);
        }

        foreach (PlayerData player in players.Values)
        {
            SpawnPlayer(player);
        }

        Log($"Match started with {players.Count} players.");
    }

    private void BroadcastLobbyState()
    {
        NetDataWriter writer = Message(MessageType.LobbyState);
        writer.Put(phase == Phase.Countdown ? Math.Max(0, countdownEndsAtMs - MatchTimeMs) : -1);
        writer.Put((byte)players.Count);

        foreach (PlayerData player in players.Values.OrderBy(p => p.Id))
        {
            writer.Put(player.Id);
            writer.Put(player.Name);
            writer.Put((byte)player.Team);
            writer.Put(player.Ready);
        }

        Broadcast(writer);
    }

    // ---- Match ----

    /// <summary>Spawns or respawns a player at a random spawn point that no teammate holds.</summary>
    private void SpawnPlayer(PlayerData player)
    {
        NetVector2[] spawns = map.Spawns[player.Team];
        var free = Enumerable.Range(0, spawns.Length)
            .Where(i => !players.Values.Any(other => other != player && other.Team == player.Team && other.SpawnIndex == i))
            .ToList();

        player.SpawnIndex = free[Random.Shared.Next(free.Count)];
        player.Spawn(spawns[player.SpawnIndex]);

        NetDataWriter writer = Message(MessageType.PlayerSpawn);
        writer.Put(player.Id);
        writer.Put(player.Name);
        writer.Put((byte)player.Team);
        writer.Put(player.CurrentPosition.X);
        writer.Put(player.CurrentPosition.Y);
        writer.Put(MatchTimeMs);
        Broadcast(writer);
        BroadcastStats(player);

        Log($"{player.Name} ({player.Team}) spawned at point {player.SpawnIndex}.");
    }

    private void RespawnPlayers()
    {
        foreach (PlayerData player in players.Values)
        {
            if (!player.IsAlive && MatchTimeMs >= player.RespawnAtMs)
            {
                SpawnPlayer(player);
            }
        }
    }

    // ---- Combat ----

    private void HandleAttackUnit(PlayerData player, NetPacketReader reader)
    {
        if (phase != Phase.Playing || !player.IsAlive || !reader.TryGetInt(out int targetId))
        {
            return;
        }

        Unit? target = players.Values.Concat<Unit>(towers).FirstOrDefault(unit => unit.Id == targetId);
        if (target == null || !player.CanAttack(target))
        {
            return;
        }

        // Replaces any earlier move or attack command
        player.Stop();
        player.AttackTarget = target;
        player.NextChaseAtMs = 0;
    }

    private void UpdateTowers()
    {
        foreach (Tower tower in towers)
        {
            if (!tower.IsAlive)
            {
                continue;
            }

            tower.ChooseTarget(players.Values);
            if (tower.AttackTarget != null)
            {
                TryAttack(tower, tower.AttackTarget);
            }
        }
    }

    /// <summary>Players with a target walk until it is in range, then keep attacking it.</summary>
    private void UpdatePlayerAttacks()
    {
        foreach (PlayerData player in players.Values)
        {
            if (!player.IsAlive || player.AttackTarget == null)
            {
                continue;
            }

            if (!player.CanAttack(player.AttackTarget))
            {
                player.AttackTarget = null;
                player.Stop();
            }
            else if (player.IsInRange(player.AttackTarget))
            {
                player.Stop();
                TryAttack(player, player.AttackTarget);
            }
            else if (MatchTimeMs >= player.NextChaseAtMs)
            {
                pathfinder.TryFindPath(player.CurrentPosition, GetApproachPoint(player, player.AttackTarget), player.Path);
                player.StartPath();
                player.NextChaseAtMs = MatchTimeMs + ChaseIntervalMs;
            }
        }
    }

    /// <summary>
    /// Where to walk to reach a target. A tower's centre is not walkable, so aim for the side facing the
    /// attacker; otherwise the path could lead around to the back.
    /// </summary>
    private static NetVector2 GetApproachPoint(Unit attacker, Unit target)
    {
        float distance = attacker.DistanceTo(target);
        if (target is not Tower || distance <= 0f)
        {
            return target.CurrentPosition;
        }

        float scale = (target.Radius + attacker.Radius) / distance;
        return new NetVector2(
            target.CurrentPosition.X + (attacker.CurrentPosition.X - target.CurrentPosition.X) * scale,
            target.CurrentPosition.Y + (attacker.CurrentPosition.Y - target.CurrentPosition.Y) * scale);
    }

    private void TryAttack(Unit attacker, Unit target)
    {
        int now = MatchTimeMs;
        if (!attacker.TryAttack(target, now, UpdateIntervalMs, out int travelMs))
        {
            return;
        }

        projectiles.Add(new Projectile(attacker, target, now + travelMs));

        NetDataWriter writer = Message(MessageType.ProjectileFired);
        writer.Put(attacker.Id);
        writer.Put(target.Id);
        writer.Put(travelMs);
        Broadcast(writer);
    }

    private void LandProjectiles()
    {
        int now = MatchTimeMs;
        for (int i = 0; i < projectiles.Count; i++)
        {
            Projectile projectile = projectiles[i];
            if (projectile.LandsAtMs <= now)
            {
                projectiles.RemoveAt(i--);
                DamageUnit(projectile.Target, projectile.Attacker);
            }
        }
    }

    private void DamageUnit(Unit unit, Unit attacker)
    {
        if (!unit.IsAlive)
        {
            return;
        }

        unit.TakeDamage(attacker.AttackDamage);
        BroadcastStats(unit);

        if (unit.IsAlive)
        {
            return;
        }

        unit.AttackTarget = null;
        if (unit is PlayerData player)
        {
            player.Stop();
            player.RespawnAtMs = MatchTimeMs + RespawnDelayMs;
        }

        NetDataWriter writer = Message(MessageType.UnitDied);
        writer.Put(unit.Id);
        Broadcast(writer);
        Log($"{unit.Name} was killed by {attacker.Name}.");
    }

    // ---- Movement ----

    private void HandlePlayerMovement(PlayerData player, NetPacketReader reader)
    {
        // int playerId + float x + float y
        if (phase != Phase.Playing || !player.IsAlive || reader.AvailableBytes < sizeof(int) + sizeof(float) + sizeof(float))
        {
            return;
        }

        int sentPlayerId = reader.GetInt();
        float x = reader.GetFloat();
        float y = reader.GetFloat();

        // Reject spoofed ids, and NaN or infinity, which would break pathfinding
        if (sentPlayerId != player.Id || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return;
        }

        player.AttackTarget = null; // Replaces any earlier attack command
        bool found = pathfinder.TryFindPath(player.CurrentPosition, new NetVector2(x, y), player.Path);
        player.StartPath();

        if (EnablePathLogging)
        {
            Log($"[PATH] {player.Name} request ({x:0.###},{y:0.###}) found={found} corners={player.Path.Count}");
        }
    }

    private void MovePlayers(float deltaTimeSeconds)
    {
        foreach (PlayerData player in players.Values)
        {
            if (!player.MoveAlongPath(deltaTimeSeconds))
            {
                continue;
            }

            NetDataWriter writer = Message(MessageType.PlayerMovement);
            writer.Put(player.Id);
            writer.Put(player.CurrentPosition.X);
            writer.Put(player.CurrentPosition.Y);
            writer.Put(MatchTimeMs); // Lets clients space positions evenly
            Broadcast(writer);
        }
    }

    private void BroadcastStats(Unit unit)
    {
        var player = unit as PlayerData; // Only players have mana

        NetDataWriter writer = Message(MessageType.UnitStats);
        writer.Put(unit.Id);
        writer.Put(unit.Health);
        writer.Put(unit.MaxHealth);
        writer.Put(player?.Mana ?? 0);
        writer.Put(player?.MaxMana ?? 0);
        Broadcast(writer);
    }

    // ---- Sending ----

    private static NetDataWriter Message(MessageType type)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)type);
        return writer;
    }

    private void Broadcast(NetDataWriter writer)
    {
        foreach (PlayerData player in players.Values)
        {
            player.Peer.Send(writer, DeliveryMethod.ReliableOrdered);
        }
    }

    private void Log(string message) => Console.WriteLine($"[Match {port}] {message}");
}
