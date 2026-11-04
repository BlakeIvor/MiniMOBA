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
    private EventBasedNetListener netListener;
    private NetManager netManager;
    private NetPeer serverPeer;

    private IPAddress serverAddress;

    private int port = 9050; // Port number for the server

    void Start()
    {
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

        netManager = new NetManager(netListener);
        netManager.Start();
    }

    // Update is called once per frame
    void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current.wKey.wasPressedThisFrame &&
            serverPeer != null &&
            serverPeer.ConnectionState == ConnectionState.Connected)
        {
            var writer = new NetDataWriter();
            writer.Put("Hello from client! The client has sent a w key press.");
            serverPeer.Send(writer, DeliveryMethod.ReliableOrdered);
            Debug.Log("Sent W-key message to server peer.");
        }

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
}
