
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;

internal enum MessageType : byte
{
    RegisterRequest = 0,
    RegisterAcknowledge = 1,
    PlayerSpawn = 2,
    PlayerMovement = 3,
    GameStateUpdate = 4
}

internal static class Program
{
    private const int ServerPort = 9050;
    private const string ConnectKey = "TestClient";
    private const int UpdateIntervalMs = 100;
    private const bool EnablePathLogging = true;

    private static WorldGrid worldGrid = new WorldGrid();

    private static bool gameActive = false;
    private static int nextPlayerId = 1;

    private static readonly Dictionary<NetPeer, int> peerToPlayerId = new Dictionary<NetPeer, int>();
    private static readonly Dictionary<int, NetPeer> playerIdToPeer = new Dictionary<int, NetPeer>();
    private static readonly Dictionary<int, PlayerData> playerIdToData = new Dictionary<int, PlayerData>();

    private static void Main(string[] args)
    {

        var listener = new EventBasedNetListener();
        var server = new NetManager(listener);

        if (!server.Start(ServerPort))
        {
            Console.WriteLine("Failed to start server.");
            return;
        }

        Console.WriteLine("==================================================");
        Console.WriteLine("  Mini-MOBA Standalone Server Running on Port 9050 ");
        Console.WriteLine("==================================================");

        InitializeEventListeners(listener);

        long lastUpdateTimeMs = Environment.TickCount64;

        while (true)
        {
            server.PollEvents();

            long currentTimeMs = Environment.TickCount64;
            long elapsedMs = currentTimeMs - lastUpdateTimeMs;
            if (elapsedMs >= UpdateIntervalMs)
            {
                UpdateAll(elapsedMs / 1000f);
                lastUpdateTimeMs = currentTimeMs;
            }

            Thread.Sleep(15);
        }
    }

    private static void InitializeEventListeners(EventBasedNetListener listener)
    {
        listener.ConnectionRequestEvent += request =>
        {
            if (gameActive)
            {
                request.Reject();
                return;
            }

            request.AcceptIfKey(ConnectKey);
        };

        listener.PeerConnectedEvent += peer =>
        {
            Console.WriteLine($"Client connected: {peer.Address}");
        };

        listener.PeerDisconnectedEvent += (peer, reason) =>
        {
            if (peerToPlayerId.TryGetValue(peer, out var playerId))
            {
                peerToPlayerId.Remove(peer);
                playerIdToPeer.Remove(playerId);
                playerIdToData.Remove(playerId);
                Console.WriteLine($"Player {playerId} disconnected: {reason.Reason}");
            }
            else
            {
                Console.WriteLine($"Client disconnected: {peer.Address}, Reason: {reason.Reason}");
            }
        };

        listener.NetworkReceiveEvent += (peer, reader, channelNumber, deliveryMethod) =>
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

    private static void OnDataReceived(NetPeer peer, NetPacketReader reader)
    {
        if (reader.AvailableBytes < 1)
        {
            Console.WriteLine("Received malformed packet with no message type.");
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
                Console.WriteLine($"Unknown data type {messageType} from {peer.Address}");
                break;
        }
    }

    private static void HandleRegisterRequest(NetPeer peer)
    {
        if (peerToPlayerId.ContainsKey(peer))
        {
            SendRegisterAcknowledge(peer, peerToPlayerId[peer]);
            return;
        }

        int playerId = nextPlayerId++;

        var existingPlayerIds = new List<int>(playerIdToPeer.Keys);

        peerToPlayerId[peer] = playerId;
        playerIdToPeer[playerId] = peer;

        NetVector2 spawnPosition = GetDefaultSpawnPosition();
        playerIdToData[playerId] = new PlayerData(spawnPosition, spawnPosition);

        SendRegisterAcknowledge(peer, playerId);

        for (int i = 0; i < existingPlayerIds.Count; i++)
        {
            SendPlayerSpawn(peer, existingPlayerIds[i]);
        }

        BroadcastPlayerSpawn(playerId);
        BroadcastPlayerPosition(playerId, spawnPosition);

        Console.WriteLine($"Player registered: {playerId}. Total players: {playerIdToPeer.Count}");
    }

    private static void SendRegisterAcknowledge(NetPeer peer, int playerId)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.RegisterAcknowledge);
        writer.Put(playerId);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private static void SendPlayerSpawn(NetPeer targetPeer, int playerId)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.PlayerSpawn);
        writer.Put(playerId);
        targetPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private static void BroadcastPlayerSpawn(int playerId)
    {
        foreach (var peer in playerIdToPeer.Values)
        {
            SendPlayerSpawn(peer, playerId);
        }
    }

    private static void HandlePlayerMovement(NetPeer peer, NetPacketReader reader)
    {
        if (!gameActive)
        {
            if (EnablePathLogging)
            {
                Console.WriteLine("[PATH] Movement input ignored because game is inactive.");
            }
            return;
        }

        if (!peerToPlayerId.TryGetValue(peer, out var mappedPlayerId))
            return;

        // int playerId + float x + float y
        if (reader.AvailableBytes < sizeof(int) + sizeof(float) + sizeof(float))
            return;

        int sentPlayerId = reader.GetInt();
        float x = reader.GetFloat();
        float y = reader.GetFloat();

        // Prevent spoofing / mismatch
        if (sentPlayerId != mappedPlayerId)
            return;

        if (!playerIdToData.TryGetValue(mappedPlayerId, out var playerData))
        {
            NetVector2 spawnPosition = GetDefaultSpawnPosition();
            playerData = new PlayerData(spawnPosition, spawnPosition);
            playerIdToData[mappedPlayerId] = playerData;
        }

        NetVector2 startPosition = playerData.CurrentPosition;
        NetVector2 requestedGoal = new NetVector2(x, y);

        playerData.CalculateNewPath(startPosition, requestedGoal, worldGrid);

        if (EnablePathLogging)
        {
            Vector2 startGrid = worldGrid.GetClosestGridCell(startPosition);
            Vector2 goalGrid = worldGrid.GetClosestGridCell(requestedGoal);
            Console.WriteLine(
                $"[PATH] Player {mappedPlayerId} request world({requestedGoal.X:0.###},{requestedGoal.Y:0.###}) " +
                $"startGrid({startGrid.X},{startGrid.Y}) goalGrid({goalGrid.X},{goalGrid.Y}) " +
                $"found={playerData.LastPathFound} checkpoints={playerData.PathCheckpointCount}");
        }
    }

    private static void HandleGameStateUpdate(NetPeer peer, NetPacketReader reader)
    {
        if (!peerToPlayerId.TryGetValue(peer, out var playerId))
        {
            Console.WriteLine($"Game state update ignored from unregistered peer {peer.Address}");
            return;
        }

        if (reader.AvailableBytes < sizeof(int))
        {
            Console.WriteLine($"Malformed game state packet from player {playerId}");
            return;
        }

        int gameState = reader.GetInt();

        gameActive = gameState == 0;

        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.GameStateUpdate);
        writer.Put(gameState);

        foreach (var targetPeer in playerIdToPeer.Values)
        {
            targetPeer.Send(writer, DeliveryMethod.ReliableOrdered);
        }

        Console.WriteLine($"Game state updated to {gameState} by player {playerId}");
    }

    private static void UpdateAll(float deltaTimeSeconds)
    {
        if (!gameActive)
        {
            return;
        }

        UpdatePlayerPositions(deltaTimeSeconds);
    }

    private static void UpdatePlayerPositions(float deltaTimeSeconds)
    {
        foreach (var entry in playerIdToData)
        {
            int playerId = entry.Key;
            PlayerData playerData = entry.Value;

            if (!playerData.MoveAlongPath(deltaTimeSeconds))
            {
                continue;
            }

            BroadcastPlayerPosition(playerId, playerData.CurrentPosition);

            if (EnablePathLogging)
            {
                Console.WriteLine($"[PATH] Player {playerId} moved to ({playerData.CurrentPosition.X:0.###},{playerData.CurrentPosition.Y:0.###}), remaining checkpoints={playerData.PathCheckpointCount}");
            }
        }
    }

    private static void BroadcastPlayerPosition(int playerId, NetVector2 position)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.PlayerMovement);
        writer.Put(playerId);
        writer.Put(position.X);
        writer.Put(position.Y);

        foreach (var targetPeer in playerIdToPeer.Values)
        {
            targetPeer.Send(writer, DeliveryMethod.ReliableOrdered);
        }
    }

    private static NetVector2 GetDefaultSpawnPosition()
    {
        var closest = worldGrid.GetClosestPosition(0, 0);
        return new NetVector2(closest.X, closest.Y);
    }
}
