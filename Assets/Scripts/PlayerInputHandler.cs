using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    private void Update()
    {
        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        NetworkClient networkClient = NetworkClient.Instance;
        if (networkClient == null || !networkClient.IsRegistered)
        {
            return;
        }

        Vector3 mousePosition = Mouse.current.position.ReadValue();
        Vector3 worldPosition = Camera.main.ScreenToWorldPoint(mousePosition);
        worldPosition.z = 0;

        networkClient.SendMouseInput(worldPosition.x, worldPosition.y);
        Debug.Log($"Mouse input sent for player {networkClient.LocalPlayerId}: ({worldPosition.x}, {worldPosition.y})");
    }
}
