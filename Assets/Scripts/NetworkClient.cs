using System.Collections;
using System.Collections.Generic;
using System.Net;
using UnityEngine;
using LiteNetLib;

public class NetworkClient : MonoBehaviour
{
    EventBasedNetListener netListener;
    NetManager netManager;

    void Start()
    {
        netListener = new EventBasedNetListener();

        netListener.PeerConnectedEvent += (server) => {
            Debug.Log($"Connected to server: {server}");
        };

        netManager = new NetManager(netListener);
        netManager.Start();

        // Get localhost IP address and connect to the server
        
        ConnectToServer();
    }

    // Update is called once per frame
    void Update()
    {
        netManager.PollEvents();
    }

    void ConnectToServer()
    {
        // Convert to System.Net.IPEndpoint and connect to the server
        var ipEndpoint = new IPEndPoint(IPAddress.Loopback, 9050); // Loopback address for localhost, port 9050 (Used in testing)
        Debug.Log("Connected to: " + ipEndpoint.ToString());
        netManager.Connect(ipEndpoint, "TestClient"); // in form of IPEndpoint, key string
    }
}
