using System.Collections.Generic;
using System.Net;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;
using MobaShared;

public class NetworkClient : MonoBehaviour
{
    public static NetworkClient Instance { get; private set; }

    private EventBasedNetListener netListener;
    private NetManager netManager;
    private NetPeer serverPeer;

    private IPAddress serverAddress;
    private int localPlayerId = -1;
    private readonly List<int> pendingSpawnPlayerIds = new List<int>();

    public bool IsRegistered => localPlayerId >= 0;
    public int LocalPlayerId => localPlayerId;

    // Players are drawn this far in the past so there is usually a newer position to blend towards.
    private const float InterpolationDelayMs = 100f;

    private bool hasServerClock;
    private double serverClockOffsetMs; // Server match time minus local time

    /// <summary>Match time, in server milliseconds, at which players should be drawn.</summary>
    public float RenderTimeMs => (float)(LocalTimeMs + serverClockOffsetMs - InterpolationDelayMs);

    private static double LocalTimeMs => Time.realtimeSinceStartupAsDouble * 1000.0;

    [SerializeField] private int port = 9050; // Matchmaker port

    [Header("Login (development)")]
    [SerializeField] private string username = ""; // Left empty = random name
    [SerializeField] private string password = "dev";

    private void Start()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        serverAddress = IPAddress.Loopback;

        if (string.IsNullOrWhiteSpace(username))
        {
            username = "Player-" + System.Guid.NewGuid().ToString("N").Substring(0, 6);
        }

        AddNetListeners();
        ConnectToServer();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }

        if (netManager != null)
        {
            netManager.Stop();
        }
    }

    private void AddNetListeners()
    {
        netListener = new EventBasedNetListener();

        netListener.PeerConnectedEvent += peer =>
        {
            serverPeer = peer;
            Debug.Log($"Connected to server: {peer.Address}:{peer.Port}");

            if (peer.Port == port)
            {
                Login();
            }
            else
            {
                RegisterClient();
            }
        };

        netListener.PeerDisconnectedEvent += (peer, info) =>
        {
            if (peer == serverPeer)
            {
                serverPeer = null;
            }

            Debug.Log($"Disconnected from port {peer.Port}: {info.Reason}");
        };

        netListener.NetworkReceiveEvent += (fromPeer, dataReader, channelNumber, deliveryMethod) =>
        {
            if (dataReader.AvailableBytes < 1)
            {
                Debug.LogWarning("Received malformed packet with no message type.");
                return;
            }

            MessageType messageType = (MessageType)dataReader.GetByte();

            switch (messageType)
            {
                case MessageType.RegisterAcknowledge:
                    HandleRegisterAcknowledgeMessage(dataReader);
                    break;
                case MessageType.PlayerSpawn:
                    HandlePlayerSpawnMessage(dataReader);
                    break;
                case MessageType.PlayerMovement:
                    HandleLocationMessage(dataReader);
                    break;
                case MessageType.GameStateUpdate:
                    HandleGameStateMessage(dataReader);
                    break;
                case MessageType.LoginFailed:
                    Debug.LogError($"Login failed: {dataReader.GetString()}");
                    break;
                case MessageType.MatchFound:
                    HandleMatchFoundMessage(fromPeer, dataReader);
                    break;
                default:
                    Debug.LogWarning($"Unknown message type received: {messageType}");
                    break;
            }
        };

        netManager = new NetManager(netListener);
        netManager.Start();
    }

    private void Update()
    {
        netManager?.PollEvents();
        ProcessPendingSpawns();
    }

    private void ConnectToServer()
    {
        var ipEndpoint = new IPEndPoint(serverAddress, port);

        netManager.Connect(ipEndpoint, "TestClient");

        if (netManager.IsRunning)
        {
            Debug.Log("Client is running and attempting to connect to the matchmaker.");
        }
        else
        {
            Debug.LogError("Failed to start the client.");
        }
    }

    private void Login()
    {
        if (!IsConnected())
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.LoginRequest);
        writer.Put(username);
        writer.Put(password);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
        Debug.Log($"Login sent for {username}. Waiting for a match.");
    }

    private void HandleMatchFoundMessage(NetPeer matchmaker, NetDataReader dataReader)
    {
        int gamePort = dataReader.GetInt();
        string ticket = dataReader.GetString();

        serverPeer = null;
        netManager.DisconnectPeer(matchmaker);
        netManager.Connect(new IPEndPoint(serverAddress, gamePort), ticket);
        Debug.Log($"Match found. Joining game server on port {gamePort}.");
    }

    private void RegisterClient()
    {
        if (!IsConnected())
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.RegisterRequest);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
        Debug.Log("Client registration sent.");
    }

    private void HandleGameStateMessage(NetDataReader dataReader)
    {
        if (dataReader.AvailableBytes < sizeof(int))
        {
            Debug.LogWarning("Received malformed game state packet.");
            return;
        }

        int gameState = dataReader.GetInt();
        Debug.Log($"Received game state update from server: {gameState}");

        if (gameState == 0 && GameController.Instance != null)
        {
            GameController.Instance.StartGame();
        }
    }

    private void HandleLocationMessage(NetDataReader dataReader)
    {
        int requiredBytes = sizeof(int) + sizeof(float) + sizeof(float) + sizeof(int);
        if (dataReader.AvailableBytes < requiredBytes)
        {
            Debug.LogWarning("Received malformed location packet.");
            return;
        }

        int playerId = dataReader.GetInt();
        float x = dataReader.GetFloat();
        float y = dataReader.GetFloat();
        int serverTimeMs = dataReader.GetInt();
        UpdateServerClock(serverTimeMs);

        if (GameController.Instance == null)
        {
            return;
        }

        if (GameController.Instance.TryGetPlayerById(playerId, out PlayerController player))
        {
            player.MovePlayer(x, y, serverTimeMs);
            return;
        }

        Debug.LogWarning($"Location update for unknown player {playerId}.");
    }

    private void UpdateServerClock(int serverTimeMs)
    {
        double offset = serverTimeMs - LocalTimeMs;

        // Average out network jitter so it does not show up as uneven movement.
        serverClockOffsetMs = hasServerClock ? serverClockOffsetMs + (offset - serverClockOffsetMs) * 0.1 : offset;
        hasServerClock = true;
    }

    private void HandlePlayerSpawnMessage(NetDataReader dataReader)
    {
        if (dataReader.AvailableBytes < sizeof(int))
        {
            Debug.LogWarning("Received malformed player spawn packet.");
            return;
        }

        int newPlayerId = dataReader.GetInt();
        QueueOrSpawnPlayer(newPlayerId);
    }

    private void HandleRegisterAcknowledgeMessage(NetDataReader dataReader)
    {
        if (dataReader.AvailableBytes >= sizeof(int))
        {
            localPlayerId = dataReader.GetInt();
            hasServerClock = false; // Each match has its own clock
            Debug.Log($"Registration acknowledged. Local player ID: {localPlayerId}");
            QueueOrSpawnPlayer(localPlayerId);
        }
        else
        {
            Debug.Log("Registration acknowledged without player ID payload.");
        }
    }

    private void QueueOrSpawnPlayer(int playerId)
    {
        if (GameController.Instance == null)
        {
            if (!pendingSpawnPlayerIds.Contains(playerId))
            {
                pendingSpawnPlayerIds.Add(playerId);
            }

            return;
        }

        GameController.Instance.SpawnPlayer(playerId);
        Debug.Log($"Player spawned with client ID: {playerId}");
    }

    private void ProcessPendingSpawns()
    {
        if (GameController.Instance == null || pendingSpawnPlayerIds.Count == 0)
        {
            return;
        }

        for (int i = 0; i < pendingSpawnPlayerIds.Count; i++)
        {
            GameController.Instance.SpawnPlayer(pendingSpawnPlayerIds[i]);
            Debug.Log($"Processed deferred spawn for player ID: {pendingSpawnPlayerIds[i]}");
        }

        pendingSpawnPlayerIds.Clear();
    }

    private bool IsConnected()
    {
        return serverPeer != null && serverPeer.ConnectionState == ConnectionState.Connected;
    }

    public void SendMouseInput(float x, float y)
    {
        if (!IsConnected())
        {
            return;
        }

        if (!IsRegistered)
        {
            Debug.LogWarning("Movement input ignored because client registration is not complete yet.");
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.PlayerMovement);
        writer.Put(localPlayerId);
        writer.Put(x);
        writer.Put(y);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    public void UpdateGameState(int gameState)
    {
        if (!IsConnected())
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.GameStateUpdate);
        writer.Put(gameState);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }
}