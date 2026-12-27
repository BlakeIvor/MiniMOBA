using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;

/// <summary>
/// The global server: authenticates clients, queues them, and spawns a GameServer per match.
/// </summary>
public sealed class Matchmaker
{
    private const int Port = 9050;
    private const string ConnectKey = "TestClient";
    private const int FirstGamePort = 9051;
    private const int LastGamePort = 9060;

    private readonly IAuthenticator authenticator;
    private readonly int matchSize;
    private readonly NavMap map;

    private readonly Dictionary<NetPeer, string> authenticated = new();
    private readonly List<NetPeer> queue = new();
    private readonly Dictionary<int, GameServer> matches = new(); // keyed by port

    public Matchmaker(IAuthenticator authenticator, int matchSize, NavMap map)
    {
        this.authenticator = authenticator;
        this.matchSize = matchSize;
        this.map = map;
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

        Console.WriteLine($"Matchmaker running on port {Port}, {matchSize} player(s) per match.");

        while (true)
        {
            server.PollEvents();
            RemoveFinishedMatches();
            TryCreateMatch();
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
        Console.WriteLine($"{username} authenticated. Queue: {queue.Count}/{matchSize}");
    }

    private static void Reject(NetPeer peer, string reason)
    {
        var writer = new NetDataWriter();
        writer.Put((byte)MessageType.LoginFailed);
        writer.Put(reason);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private void TryCreateMatch()
    {
        if (queue.Count < matchSize)
        {
            return;
        }

        for (int port = FirstGamePort; port <= LastGamePort; port++)
        {
            if (matches.ContainsKey(port))
            {
                continue;
            }

            List<NetPeer> players = queue.GetRange(0, matchSize);
            var tickets = new Dictionary<string, string>(); // ticket -> username
            var ticketByPeer = new Dictionary<NetPeer, string>();

            foreach (NetPeer player in players)
            {
                string ticket = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                tickets[ticket] = authenticated[player];
                ticketByPeer[player] = ticket;
            }

            var match = new GameServer(port, tickets, map);
            if (!match.Start())
            {
                Console.WriteLine($"Could not open game port {port}, trying the next one.");
                continue;
            }

            matches[port] = match;
            queue.RemoveRange(0, matchSize);

            // The client disconnects itself once it has read this.
            foreach (NetPeer player in players)
            {
                var writer = new NetDataWriter();
                writer.Put((byte)MessageType.MatchFound);
                writer.Put(port);
                writer.Put(ticketByPeer[player]);
                player.Send(writer, DeliveryMethod.ReliableOrdered);
            }

            return;
        }
        // No free port: players stay queued until a match ends.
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