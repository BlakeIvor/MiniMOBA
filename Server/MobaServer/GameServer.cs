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
    private const int RespawnDelayMs = 3000;
    private const bool EnablePathLogging = true;

    // Lets clients hurt themselves with the K key. Turn off once something else deals damage.
    private const bool EnableDebugCommands = true;
    private const int DebugDamage = 25;
    private const int DebugManaCost = 20;

    private readonly int port;
    private readonly NavMap map;
    private readonly Pathfinder pathfinder;
    private readonly JoinTickets tickets = new(MatchRules.MaxPlayers);

    private readonly EventBasedNetListener listener = new();
    private readonly NetManager server;
    private readonly Thread thread;

    private readonly Dictionary<NetPeer, string> connectedNames = new(); // Everyone connected, registered or not
    private readonly Dictionary<NetPeer, PlayerData> players = new();

    private Phase phase = Phase.Lobby;
    private int nextPlayerId = 1;
    private int countdownEndsAtMs;
    private long startedAtMs;

    public bool IsFinished => !thread.IsAlive;

    private int MatchTimeMs => (int)(Environment.TickCount64 - startedAtMs);

    public GameServer(int port, NavMap map)
    {
        this.port = port;
        this.map = map;
        pathfinder = new Pathfinder(map);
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

                int elapsedMs = MatchTimeMs - lastUpdateMs;
                if (elapsedMs >= UpdateIntervalMs)
                {
                    lastUpdateMs += elapsedMs;

                    if (phase == Phase.Playing)
                    {
                        RespawnPlayers();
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

            case MessageType.DebugHurtSelf:
                HandleDebugHurtSelf(player);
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

    private void DamagePlayer(PlayerData player, int amount)
    {
        if (!player.IsAlive)
        {
            return;
        }

        player.TakeDamage(amount);
        BroadcastStats(player);

        if (player.IsAlive)
        {
            return;
        }

        player.Stop();
        player.RespawnAtMs = MatchTimeMs + RespawnDelayMs;

        NetDataWriter writer = Message(MessageType.PlayerDied);
        writer.Put(player.Id);
        Broadcast(writer);
        Log($"{player.Name} died.");
    }

    private void HandleDebugHurtSelf(PlayerData player)
    {
        if (!EnableDebugCommands || phase != Phase.Playing || !player.IsAlive)
        {
            return;
        }

        player.SpendMana(DebugManaCost);
        DamagePlayer(player, DebugDamage);
    }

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

    private void BroadcastStats(PlayerData player)
    {
        NetDataWriter writer = Message(MessageType.PlayerStats);
        writer.Put(player.Id);
        writer.Put(player.Health);
        writer.Put(player.MaxHealth);
        writer.Put(player.Mana);
        writer.Put(player.MaxMana);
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
