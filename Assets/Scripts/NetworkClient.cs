using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;
using LiteNetLib;
using System;
using UnityEngine.InputSystem;
using LiteNetLib.Utils;

public class NetworkClient : MonoBehaviour
{
    public static NetworkClient Instance { get; private set; } // Singleton instance
    int clientId = 0; // Unique identifier for the client

    private EventBasedNetListener netListener;
    private NetManager netManager;
    private NetPeer serverPeer;

    private IPAddress serverAddress;

    private int port = 9050; // Port number for the server
    [SerializeField]private PlayerController playerController;

    void Start()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject); // Ensure only one instance exists
            return;
        }

        serverAddress = IPAddress.Loopback; // Use loopback address for localhost testing

        AddNetListeners();

        // Get localhost IP address and connect to the server
        
        ConnectToServer();
    }

    private void AddNetListeners()
    {
        netListener = new EventBasedNetListener();

        netListener.PeerConnectedEvent += peer =>
        {
            serverPeer = peer;
            Debug.Log($"Connected to server: {peer.Address}");
        };

        netListener.PeerDisconnectedEvent += (peer, info) =>
        {
            if (peer == serverPeer) serverPeer = null;
            Debug.LogWarning($"Disconnected: {info.Reason}");
        };

        netListener.NetworkReceiveEvent += (fromPeer, dataReader, channelNumber, deliveryMethod) =>
        {
            byte messageType = dataReader.GetByte();
            switch (messageType)
            {
                case 1: // Location update
                    float x = dataReader.GetFloat();
                    float y = dataReader.GetFloat();
                    Debug.Log($"Received location update from server: ({x}, {y})");
                    // Update the player's position
                    playerController.MovePlayer(x, y);
                    break;
                default:
                    Debug.LogWarning($"Unknown message type received: {messageType}");
                    break;
            }
        };

        netManager = new NetManager(netListener);
        netManager.Start();
    }

    // Update is called once per frame
    void Update()
    {
        netManager.PollEvents();
    }

    void ConnectToServer()
    {
        // Convert to System.Net.IPEndpoint and connect to the server
        var ipEndpoint = new IPEndPoint(serverAddress, port); // Loopback address for localhost, port 9050 (Used in testing)

        netManager.Connect(ipEndpoint, "TestClient"); // in form of IPEndpoint, key string

        if (netManager.IsRunning)
        {
            Debug.Log("Client is running and attempting to connect to the server.");
        }
        else
        {
            Debug.LogError("Failed to start the client.");
        }
    }

    // Method to send mouse input data to the server
    public void SendMouseInput(float x, float y)
    {
        // Implementation for sending mouse input data to the server
        NetDataWriter writer = new NetDataWriter();
        writer.Put((byte)1); // Message type for location update
        writer.Put(x);
        writer.Put(y);
        serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
    }
}
