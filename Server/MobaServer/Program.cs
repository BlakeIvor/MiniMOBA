using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;
using LiteNetLib;
using LiteNetLib.Utils;
using MobaShared;


class Program
{
    static void Main(string[] args)
    {
        EventBasedNetListener listener = new EventBasedNetListener();
        var server = new NetManager(listener);

        if (!server.Start(9050))
        {
            Console.WriteLine("Failed to start server.");
            return;
        }


        Console.WriteLine("==================================================");
        Console.WriteLine("  Mini-MOBA Standalone Server Running on Port 9050 ");
        Console.WriteLine("==================================================");

        // Initialize Event Listeners
        InitializeEventListeners(listener);

        // Main server loop
        MainEventLoop(server);

    }

    // Contains the main event loop for the server, including polling for events and processing them.
    private static void MainEventLoop(NetManager server)
    {
        while (true)
        {
            // Poll for events
            server.PollEvents();
            // Sleep to reduce CPU usage
            Thread.Sleep(15);
        }
    }

    // Initialize Event Listeners
    private static void InitializeEventListeners(EventBasedNetListener listener)
    {
        // Client Connection Request Handling
        listener.ConnectionRequestEvent += (request) => {
            OnClientConnectionRequest(request);
        };

        // Client successfully connected
        listener.PeerConnectedEvent += (peer) =>
        {
            Console.WriteLine($"Client connected: {peer.Address}");
        };

        // Client disconnection handling
        listener.PeerDisconnectedEvent += (peer, reason) =>
        {
            Console.WriteLine($"Client disconnected: {peer.Address}, Reason: {reason}");
        };

        listener.NetworkReceiveEvent += (peer, reader, channelNumber, deliveryMethod) =>
        {
            OnDataReceived(peer, reader, channelNumber, deliveryMethod);
        };
    }

    // Client Connection Handling
    private static bool OnClientConnectionRequest(ConnectionRequest request)
    {
        // Handle client connection attempt
        request.Accept(); // Accept the connection

        return true; // Return true to accept the connection
    }

    // Client Disconnect Handling
    private static void OnClientDisconnect(NetPeer peer)
    {
        // Handle client disconnection
    }

    // Data Reception Handling
    private static void OnDataReceived(NetPeer peer, NetPacketReader reader, byte channelNumber, DeliveryMethod deliveryMethod)
    {
        if (reader == null)
        {
            Console.WriteLine("Received null data from client.");
            return;
        }

        try
        {
            // Must match sender write order: writer.Put("...")
            string message = reader.GetString();

            Console.WriteLine(
                $"Received from {peer.Address} on channel {channelNumber} ({deliveryMethod}): {message}");
        }
        finally
        {
            reader.Recycle();
        }
    }
}