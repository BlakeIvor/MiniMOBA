using System.Collections.Generic;
using System.Net;
using LiteNetLib;
using LiteNetLib.Utils;
using UnityEngine;

public class NetworkClient : MonoBehaviour
{
    public static NetworkClient Instance { get; private set; }

    private const byte RegisterRequestMessageType = 0;
    private const byte RegisterAcknowledgeMessageType = 1;
    private const byte PlayerSpawnMessageType = 2;
    private const byte PlayerMovementMessageType = 3;
    private const byte GameStateMessageType = 4;

    private EventBasedNetListener netListener;
    private NetManager netManager;
    private NetPeer serverPeer;

    private IPAddress serverAddress;
    private int localPlayerId = -1;
    private readonly List<int> pendingSpawnPlayerIds = new List<int>();

    public bool IsRegistered => localPlayerId >= 0;
    public int LocalPlayerId => localPlayerId;

    [SerializeField] private int port = 9050;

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
            Debug.Log($"Connected to server: {peer.Address}");
            RegisterClient();
        };

        netListener.PeerDisconnectedEvent += (peer, info) =>
        {
            if (peer == serverPeer)
            {
                serverPeer = null;
            }

            Debug.LogWarning($"Disconnected: {info.Reason}");
        };

        netListener.NetworkReceiveEvent += (fromPeer, dataReader, channelNumber, deliveryMethod) =>
        {
            if (dataReader.AvailableBytes < 1)
            {
                Debug.LogWarning("Received malformed packet with no message type.");
                return;
            }

            byte messageType = dataReader.GetByte();

            switch (messageType)
            {
                case RegisterAcknowledgeMessageType:
                    HandleRegisterAcknowledgeMessage(dataReader);
                    break;
                case PlayerSpawnMessageType:
                    HandlePlayerSpawnMessage(dataReader);
                    break;
                case PlayerMovementMessageType:
                    HandleLocationMessage(dataReader);
                    break;
                case GameStateMessageType:
                    HandleGameStateMessage(dataReader);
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
            Debug.Log("Client is running and attempting to connect to the server.");
        }
        else
        {
            Debug.LogError("Failed to start the client.");
        }
    }

    private void RegisterClient()
    {
        if (!IsConnected())
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put(RegisterRequestMessageType);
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
        int requiredBytes = sizeof(int) + sizeof(float) + sizeof(float);
        if (dataReader.AvailableBytes < requiredBytes)
        {
            Debug.LogWarning("Received malformed location packet.");
            return;
        }

        int playerId = dataReader.GetInt();
        float x = dataReader.GetFloat();
        float y = dataReader.GetFloat();

        if (GameController.Instance == null)
        {
            return;
        }

        if (GameController.Instance.TryGetPlayerById(playerId, out PlayerController player))
        {
            player.MovePlayer(x, y);
            return;
        }

        Debug.LogWarning($"Location update for unknown player {playerId}.");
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
        writer.Put(PlayerMovementMessageType);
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
        writer.Put(GameStateMessageType);
        writer.Put(gameState);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }
}
