using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Turns the local player's clicks into commands: attack when on an enemy, otherwise move there.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerInputHandler : MonoBehaviour
{
    private PlayerController player;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
    }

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

        if (GameController.Instance != null && GameController.Instance.TryGetEnemyAt(worldPosition, player.Team, out UnitController enemy))
        {
            networkClient.SendAttack(enemy.Id);
            return;
        }

        networkClient.SendMouseInput(worldPosition.x, worldPosition.y);
        Debug.Log($"Mouse input sent for player {networkClient.LocalPlayerId}: ({worldPosition.x}, {worldPosition.y})");
    }
}
