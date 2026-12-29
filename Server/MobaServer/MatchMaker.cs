using System;
using System.Collections.Generic;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;

/// <summary>
/// The global server: authenticates clients and sends each to a match lobby, starting matches as needed.
/// </summary>
public sealed class Matchmaker
{
    private const int Port = 9050;
    private const string ConnectKey = "TestClient";
    private const int FirstGamePort = 9051;
    private const int LastGamePort = 9060;

    private readonly IAuthenticator authenticator;
    private readonly NavMap map;
    private readonly WaveData waves;

    private readonly Dictionary<NetPeer, string> authenticated = new();
    private readonly List<NetPeer> queue = new();
    private readonly Dictionary<int, GameServer> matches = new(); // keyed by port

    public Matchmaker(IAuthenticator authenticator, NavMap map, WaveData waves)
    {
        this.authenticator = authenticator;
        this.map = map;
        this.waves = waves;
    }

    public void Run()
    {
        var listener = new EventBasedNetListener();
        var server = new NetManager(listener);

        listener.ConnectionRequestEvent += request => request.AcceptIfKey(ConnectKey);

        listener.PeerDisconnectedEvent += (peer, info) =>
        {
            authenticated.Remove(peer);
            queue.Remove(peer);
        };

        listener.NetworkReceiveEvent += (peer, reader, channel, deliveryMethod) =>
        {
            try
            {
                if (reader.AvailableBytes >= 1 && (MessageType)reader.GetByte() == MessageType.LoginRequest)
                {
                    HandleLogin(peer, reader);
                }
            }
            finally
            {
                reader.Recycle();
            }
        };

        if (!server.Start(Port))
        {
            Console.WriteLine($"Failed to start matchmaker on port {Port}.");
            return;
        }

        Console.WriteLine($"Matchmaker running on port {Port}.");

        while (true)
        {
            server.PollEvents();
            RemoveFinishedMatches();
            PlaceQueuedPlayers();
            Thread.Sleep(15);
        }
    }

    private void HandleLogin(NetPeer peer, NetPacketReader reader)
    {
        if (authenticated.ContainsKey(peer))
        {
            return;
        }

        if (!reader.TryGetString(out string username) ||
            !reader.TryGetString(out string password) ||
            !authenticator.TryAuthenticate(username, password))
        {
            Reject(peer, "Invalid credentials.");
            return;
        }

        if (authenticated.ContainsValue(username))
        {
            Reject(peer, "That user is already logged in.");
            return;
        }

        authenticated[peer] = username;
        queue.Add(peer);
        Console.WriteLine($"{username} authenticated.");
    }

    private static void Reject(NetPeer peer, string reason)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.LoginFailed);
        writer.Put(reason);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    /// <summary>Sends queued players to an open lobby, starting new ones as needed.</summary>
    private void PlaceQueuedPlayers()
    {
        while (queue.Count > 0)
        {
            NetPeer player = queue[0];

            if (!TryReserveSlot(authenticated[player], out int port, out string ticket))
            {
                return; // Every port is busy: players stay queued until a match ends.
            }

            queue.RemoveAt(0);

            // The client disconnects itself once it has read this.
            var writer = new NetDataWriter();
            writer.Put((byte)MessageType.MatchFound);
            writer.Put(port);
            writer.Put(ticket);
            player.Send(writer, DeliveryMethod.ReliableOrdered);
        }
    }

    private bool TryReserveSlot(string username, out int port, out string ticket)
    {
        foreach (var entry in matches)
        {
            if (entry.Value.TryReserveSlot(username, out ticket))
            {
                port = entry.Key;
                return true;
            }
        }

        for (port = FirstGamePort; port <= LastGamePort; port++)
        {
            if (matches.ContainsKey(port))
            {
                continue;
            }

            // Reserve first: a match with nobody on the way closes itself.
            var match = new GameServer(port, map, waves);
            if (match.TryReserveSlot(username, out ticket) && match.Start())
            {
                matches[port] = match;
                return true;
            }
        }

        ticket = "";
        return false;
    }

    private void RemoveFinishedMatches()
    {
        var finished = new List<int>();

        foreach (var entry in matches)
        {
            if (entry.Value.IsFinished)
            {
                finished.Add(entry.Key);
            }
        }

        foreach (int port in finished)
        {
            matches.Remove(port);
            Console.WriteLine($"Match on port {port} closed.");
        }
    }
}