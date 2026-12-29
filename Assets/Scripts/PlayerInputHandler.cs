using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Turns the local player's clicks into commands: attack when on an enemy, otherwise move there.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerInputHandler : MonoBehaviour
{
    private PlayerController player;
    private WalkableMap map;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        map = FindFirstObjectByType<WalkableMap>();
    }

    private void Update()
    {
        GameController game = GameController.Instance;
        if (game == null)
        {
            return;
        }

        if (!player.IsAlive)
        {
            game.CommandMarkers.Clear(); // Dying ends the command
            return;
        }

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

        if (game.TryGetEnemyAt(worldPosition, player.Team, out UnitController enemy))
        {
            networkClient.SendAttack(enemy.Id);
            game.CommandMarkers.ShowTarget(enemy);
            return;
        }

        networkClient.SendMouseInput(worldPosition.x, worldPosition.y);
        if (map != null && map.IsWalkable(worldPosition))
        {
            game.CommandMarkers.ShowMove(worldPosition);
        }
        else
        {
            game.CommandMarkers.Clear(); // Still walks as close as possible, but there is no exact spot to show
        }

        Debug.Log($"Mouse input sent for player {networkClient.LocalPlayerId}: ({worldPosition.x}, {worldPosition.y})");
    }
}
