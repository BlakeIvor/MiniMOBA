using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Numerics;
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
        var netPacketProcessor = new NetPacketProcessor();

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

        // Get byte stream from reader
        byte[] data = reader.GetRemainingBytes();

        // Process the received data depending on type
        switch(data[0]) // Assuming the first byte indicates the type of message
        {
            case 1: // Example: Player movement
                HandlePlayerMovement(peer, data);
                break;
            case 2: // Example: Player action
                PrintMessage(peer, data);
                break;
            default:
                Console.WriteLine($"Unknown data type received from {peer.Address}");
                break;
        }
    }

    private static void HandlePlayerMovement(NetPeer peer, byte[] data)
    {
        // Handle player movement data
        Vector2 goalLocation = new Vector2(BitConverter.ToSingle(data, 1), BitConverter.ToSingle(data, 5));
        SendLocationToClient(peer, goalLocation);

    }

    private static void SendLocationToClient(NetPeer peer, Vector2 goalLocation)
    {
        // Create a packet to send back to the client
        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)1); // Message type for location update
        writer.Put(goalLocation.X);
        writer.Put(goalLocation.Y);
        peer.Send(writer, DeliveryMethod.ReliableOrdered);
    }

    private static void PrintMessage(NetPeer peer, byte[] data)
    {
        string message = System.Text.Encoding.UTF8.GetString(data, 1, data.Length - 1); // Assuming the first byte is the type
        Console.WriteLine($"Message from {peer.Address}: {message}");
    }
}