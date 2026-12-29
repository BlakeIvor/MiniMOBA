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
                case MessageType.UnitsMoved:
                    HandleUnitsMovedMessage(dataReader);
                    break;
                case MessageType.MinionSpawn:
                    HandleMinionSpawnMessage(dataReader);
                    break;
                case MessageType.LobbyState:
                    HandleLobbyStateMessage(dataReader);
                    break;
                case MessageType.MatchStarted:
                    GameController.Instance?.StartGame();
                    break;
                case MessageType.UnitStats:
                    HandleUnitStatsMessage(dataReader);
                    break;
                case MessageType.UnitDied:
                    HandleUnitDiedMessage(dataReader);
                    break;
                case MessageType.TowerSpawn:
                    HandleTowerSpawnMessage(dataReader);
                    break;
                case MessageType.ProjectileFired:
                    HandleProjectileFiredMessage(dataReader);
                    break;
                case MessageType.PlayerLeft:
                    HandlePlayerLeftMessage(dataReader);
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
        Debug.Log($"Login sent for {username}. Waiting for a lobby.");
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

    private void HandleLobbyStateMessage(NetDataReader dataReader)
    {
        int countdownMs = dataReader.GetInt();
        int count = dataReader.GetByte();
        var players = new List<LobbyPlayer>(count);

        for (int i = 0; i < count; i++)
        {
            players.Add(new LobbyPlayer
            {
                Id = dataReader.GetInt(),
                Name = dataReader.GetString(),
                Team = (Team)dataReader.GetByte(),
                Ready = dataReader.GetBool()
            });
        }

        GameController.Instance?.ShowLobby(players, localPlayerId, countdownMs);
    }

    private void HandleUnitStatsMessage(NetDataReader dataReader)
    {
        int unitId = dataReader.GetInt();
        int health = dataReader.GetInt();
        int maxHealth = dataReader.GetInt();
        int mana = dataReader.GetInt();
        int maxMana = dataReader.GetInt();

        if (TryGetUnit(unitId, out UnitController unit))
        {
            unit.SetStats(health, maxHealth, mana, maxMana);
        }
    }

    private void HandleUnitDiedMessage(NetDataReader dataReader)
    {
        GameController.Instance?.KillUnit(dataReader.GetInt());
    }

    private void HandleTowerSpawnMessage(NetDataReader dataReader)
    {
        int towerId = dataReader.GetInt();
        Team team = (Team)dataReader.GetByte();
        float x = dataReader.GetFloat();
        float y = dataReader.GetFloat();
        GameController.Instance?.SpawnTower(towerId, team, x, y);
    }

    private void HandleProjectileFiredMessage(NetDataReader dataReader)
    {
        int attackerId = dataReader.GetInt();
        int targetId = dataReader.GetInt();
        int travelMs = dataReader.GetInt();

        if (TryGetUnit(attackerId, out UnitController attacker) && TryGetUnit(targetId, out UnitController target))
        {
            attacker.FireAt(target, travelMs / 1000f);
        }
    }

    private void HandlePlayerLeftMessage(NetDataReader dataReader)
    {
        int playerId = dataReader.GetInt();
        GameController.Instance?.RemovePlayer(playerId);
        Debug.Log($"Player {playerId} left.");
    }

    private static bool TryGetUnit(int unitId, out UnitController unit)
    {
        unit = null;
        return GameController.Instance != null && GameController.Instance.TryGetUnitById(unitId, out unit);
    }

    private void HandleUnitsMovedMessage(NetDataReader dataReader)
    {
        int serverTimeMs = dataReader.GetInt();
        int count = dataReader.GetInt();
        UpdateServerClock(serverTimeMs);

        for (int i = 0; i < count; i++)
        {
            int unitId = dataReader.GetInt();
            float x = dataReader.GetFloat();
            float y = dataReader.GetFloat();

            if (TryGetUnit(unitId, out UnitController unit) && unit is MobileUnitController mobileUnit)
            {
                mobileUnit.MoveTo(x, y, serverTimeMs);
            }
        }
    }

    private void HandleMinionSpawnMessage(NetDataReader dataReader)
    {
        int minionId = dataReader.GetInt();
        int groupIndex = dataReader.GetInt();
        Team team = (Team)dataReader.GetByte();
        float x = dataReader.GetFloat();
        float y = dataReader.GetFloat();
        int serverTimeMs = dataReader.GetInt();
        UpdateServerClock(serverTimeMs);

        GameController.Instance?.SpawnMinion(minionId, groupIndex, team, x, y, serverTimeMs);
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
        int playerId = dataReader.GetInt();
        string playerName = dataReader.GetString();
        Team team = (Team)dataReader.GetByte();
        float x = dataReader.GetFloat();
        float y = dataReader.GetFloat();
        int serverTimeMs = dataReader.GetInt();
        UpdateServerClock(serverTimeMs);

        GameController.Instance?.SpawnPlayer(playerId, team, playerId == localPlayerId, x, y, serverTimeMs);
        Debug.Log($"{playerName} spawned on team {team}.");
    }

    private void HandleRegisterAcknowledgeMessage(NetDataReader dataReader)
    {
        if (dataReader.AvailableBytes >= sizeof(int))
        {
            localPlayerId = dataReader.GetInt();
            hasServerClock = false; // Each match has its own clock
            Debug.Log($"Registration acknowledged. Local player ID: {localPlayerId}");
        }
        else
        {
            Debug.Log("Registration acknowledged without player ID payload.");
        }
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

    public void SetReady(bool ready)
    {
        if (!IsConnected() || !IsRegistered)
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.SetReady);
        writer.Put(ready);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    /// <summary>Tells the server to keep attacking a unit, walking into range first if needed.</summary>
    public void SendAttack(int targetId)
    {
        if (!IsConnected() || !IsRegistered)
        {
            return;
        }

        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)MessageType.AttackUnit);
        writer.Put(targetId);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }
}
