using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputHandler : MonoBehaviour
{
    private void Update()
    {
        if(Mouse.current.leftButton.wasPressedThisFrame) // Left mouse button clicked
        {
            Vector3 mousePosition = Mouse.current.position.ReadValue();
            Vector3 worldPosition = Camera.main.ScreenToWorldPoint(mousePosition);
            worldPosition.z = 0; // Set z to 0 for 2D
            // Send the mouse input to the server
            NetworkClient networkClient = NetworkClient.Instance;
            if (networkClient != null)
            {
                networkClient.SendMouseInput(worldPosition.x, worldPosition.y);
                Debug.Log("Mouse input sent to network client: " + "(" + worldPosition.x + ", " + worldPosition.y + ")");
            }
        }
    }
}
