using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;

/// <summary>
/// One match. Owns its socket, world and players, and runs on its own thread.
/// Only Start() and IsFinished are used from the matchmaker thread.
/// </summary>
public sealed class GameServer
{
    private const int UpdateIntervalMs = 100;
    private const int JoinTimeoutMs = 10000;
    private const bool EnablePathLogging = true;

    private readonly int port;
    private readonly Dictionary<string, string> unusedTickets; // ticket -> username
    private readonly int expectedPlayers;

    private readonly EventBasedNetListener listener = new();
    private readonly NetManager server;
    private readonly Thread thread;
    private readonly WorldGrid worldGrid = new();

    private bool gameActive;
    private int nextPlayerId = 1;
    private long startedAtMs;

    private readonly HashSet<NetPeer> connectedPeers = new();
    private readonly Dictionary<NetPeer, int> peerToPlayerId = new();
    private readonly Dictionary<int, NetPeer> playerIdToPeer = new();
    private readonly Dictionary<int, PlayerData> playerIdToData = new();

    public bool IsFinished => !thread.IsAlive;

    public GameServer(int port, Dictionary<string, string> tickets)
    {
        this.port = port;
        unusedTickets = tickets;
        expectedPlayers = tickets.Count;
        server = new NetManager(listener);
        thread = new Thread(Run) { IsBackground = true, Name = $"Match-{port}" };
    }

    public bool Start()
    {
        InitializeEventListeners();

        if (!server.Start(port))
        {
            return false;
        }

        startedAtMs = Environment.TickCount64;
        thread.Start();
        Log($"Match started, waiting for {expectedPlayers} player(s).");
        return true;
    }

    private bool JoinWindowOpen => Environment.TickCount64 - startedAtMs < JoinTimeoutMs;

    private void Run()
    {
        try
        {
            long lastUpdateTimeMs = Environment.TickCount64;

            // Stay alive while players are connected, or could still arrive.
            while (connectedPeers.Count > 0 || (unusedTickets.Count > 0 && JoinWindowOpen))
            {
                server.PollEvents();

                long currentTimeMs = Environment.TickCount64;
                long elapsedMs = currentTimeMs - lastUpdateTimeMs;
                if (elapsedMs >= UpdateIntervalMs)
                {
                    if (gameActive)
                    {
                        UpdatePlayerPositions(elapsedMs / 1000f);
                    }

                    lastUpdateTimeMs = currentTimeMs;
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
            server.Stop();
        }
    }

    private void InitializeEventListeners()
    {
        listener.ConnectionRequestEvent += request =>
        {
            // Each ticket works exactly once.
            if (!request.Data.TryGetString(out string ticket) || !unusedTickets.Remove(ticket, out string? username))
            {
                request.Reject();
                return;
            }

            NetPeer peer = request.Accept();
            connectedPeers.Add(peer);
            Log($"{username} joined from {peer.Address}");
        };

        listener.PeerDisconnectedEvent += (peer, info) =>
        {
            connectedPeers.Remove(peer);

            if (peerToPlayerId.Remove(peer, out int playerId))
            {
                playerIdToPeer.Remove(playerId);
                playerIdToData.Remove(playerId);
                Log($"Player {playerId} disconnected: {info.Reason}");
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

        switch (messageType)
        {
            case MessageType.RegisterRequest:
                HandleRegisterRequest(peer);
                break;

            case MessageType.PlayerMovement:
                HandlePlayerMovement(peer, reader);
                break;

            case MessageType.GameStateUpdate:
                HandleGameStateUpdate(peer, reader);
                break;

            default:
                Log($"Unknown data type {messageType} from {peer.Address}");
                break;
        }
    }

    private void HandleRegisterRequest(NetPeer peer)
    {
        if (peerToPlayerId.TryGetValue(peer, out int existingId))
        {
            SendRegisterAcknowledge(peer, existingId);
            return;
        }

        int playerId = nextPlayerId++;
        var existingPlayerIds = new List<int>(playerIdToPeer.Keys);

        peerToPlayerId[peer] = playerId;
        playerIdToPeer[playerId] = peer;

        NetVector2 spawnPosition = GetDefaultSpawnPosition();
        playerIdToData[playerId] = new PlayerData(spawnPosition, spawnPosition);

        SendRegisterAcknowledge(peer, playerId);

        foreach (int id in existingPlayerIds)
        {
            SendPlayerSpawn(peer, id);
            SendPlayerPosition(peer, id, playerIdToData[id].CurrentPosition);
        }

        foreach (NetPeer target in playerIdToPeer.Values)
        {
            SendPlayerSpawn(target, playerId);
        }

        BroadcastPlayerPosition(playerId, spawnPosition);
        Log($"Player registered: {playerId}. Total players: {playerIdToPeer.Count}");
    }

    private static void SendRegisterAcknowledge(NetPeer peer, int playerId)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.RegisterAcknowledge);
        writer.Put(playerId);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private static void SendPlayerSpawn(NetPeer target, int playerId)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.PlayerSpawn);
        writer.Put(playerId);
        target.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private static void SendPlayerPosition(NetPeer target, int playerId, NetVector2 position)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.PlayerMovement);
        writer.Put(playerId);
        writer.Put(position.X);
        writer.Put(position.Y);
        target.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private void BroadcastPlayerPosition(int playerId, NetVector2 position)
    {
        foreach (NetPeer target in playerIdToPeer.Values)
        {
            SendPlayerPosition(target, playerId, position);
        }
    }

    private void HandlePlayerMovement(NetPeer peer, NetPacketReader reader)
    {
        if (!gameActive || !peerToPlayerId.TryGetValue(peer, out int playerId))
        {
            return;
        }

        // int playerId + float x + float y
        if (reader.AvailableBytes < sizeof(int) + sizeof(float) + sizeof(float))
        {
            return;
        }

        int sentPlayerId = reader.GetInt();
        float x = reader.GetFloat();
        float y = reader.GetFloat();

        // Prevent spoofing / mismatch
        if (sentPlayerId != playerId || !playerIdToData.TryGetValue(playerId, out PlayerData? playerData))
        {
            return;
        }

        NetVector2 startPosition = playerData.CurrentPosition;
        NetVector2 requestedGoal = new NetVector2(x, y);

        playerData.CalculateNewPath(startPosition, requestedGoal, worldGrid);

        if (EnablePathLogging)
        {
            Vector2 startGrid = worldGrid.GetClosestGridCell(startPosition);
            Vector2 goalGrid = worldGrid.GetClosestGridCell(requestedGoal);
            Log($"[PATH] Player {playerId} request world({x:0.###},{y:0.###}) " +
                $"startGrid({startGrid.X},{startGrid.Y}) goalGrid({goalGrid.X},{goalGrid.Y}) " +
                $"found={playerData.LastPathFound} checkpoints={playerData.PathCheckpointCount}");
        }
    }

    private void HandleGameStateUpdate(NetPeer peer, NetPacketReader reader)
    {
        if (!peerToPlayerId.TryGetValue(peer, out int playerId) || reader.AvailableBytes < sizeof(int))
        {
            return;
        }

        int gameState = reader.GetInt();

        if (gameState == 0 && playerIdToPeer.Count < expectedPlayers && JoinWindowOpen)
        {
            Log("Start ignored: still waiting for players.");
            return;
        }

        gameActive = gameState == 0;

        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.GameStateUpdate);
        writer.Put(gameState);

        foreach (NetPeer target in playerIdToPeer.Values)
        {
            target.Send(writer, DeliveryMethod.ReliableOrdered);
        }

        // No late joins once the game is running.
        if (gameActive)
        {
            unusedTickets.Clear();
        }

        Log($"Game state updated to {gameState} by player {playerId}");
    }

    private void UpdatePlayerPositions(float deltaTimeSeconds)
    {
        foreach (var (playerId, playerData) in playerIdToData)
        {
            if (!playerData.MoveAlongPath(deltaTimeSeconds))
            {
                continue;
            }

            BroadcastPlayerPosition(playerId, playerData.CurrentPosition);

            if (EnablePathLogging)
            {
                Log($"[PATH] Player {playerId} moved to ({playerData.CurrentPosition.X:0.###},{playerData.CurrentPosition.Y:0.###}), " +
                    $"remaining checkpoints={playerData.PathCheckpointCount}");
            }
        }
    }

    private NetVector2 GetDefaultSpawnPosition()
    {
        Vector2 closest = worldGrid.GetClosestPosition(0, 0);
        return new NetVector2(closest.X, closest.Y);
    }

    private void Log(string message) => Console.WriteLine($"[Match {port}] {message}");
}