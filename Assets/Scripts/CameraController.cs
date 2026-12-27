using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Follows the local player until WASD is pressed, then pans freely. Space locks back on.
/// The visible area is kept inside the world bounds. Expects an orthographic camera.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraController : MonoBehaviour
{
    [Tooltip("World units per second.")]
    [SerializeField, Min(0f)] private float panSpeed = 15f;

    [Header("World Bounds (yellow box in the Scene view)")]
    [SerializeField] private Vector2 boundsCenter = Vector2.zero;
    [SerializeField] private Vector2 boundsSize = new Vector2(100f, 40f);

    private Camera cam;
    private Transform player;
    private bool followingPlayer = true;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    // Runs after every Update, so the player has already moved this frame.
    private void LateUpdate()
    {
        if (player == null && !TryFindLocalPlayer())
        {
            return;
        }

        Vector2 position = transform.position;
        Vector2 pan = ReadPanInput();

        if (pan != Vector2.zero)
        {
            followingPlayer = false;
        }
        else if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            followingPlayer = true;
        }

        if (followingPlayer)
        {
            position = player.position;
        }
        else
        {
            position += pan * (panSpeed * Time.deltaTime);
        }

        position = ClampToBounds(position);
        transform.position = new Vector3(position.x, position.y, transform.position.z);
    }

    private bool TryFindLocalPlayer()
    {
        NetworkClient client = NetworkClient.Instance;
        if (client == null || !client.IsRegistered || GameController.Instance == null ||
            !GameController.Instance.TryGetPlayerById(client.LocalPlayerId, out PlayerController localPlayer))
        {
            return false;
        }

        player = localPlayer.transform;
        return true;
    }

    private static Vector2 ReadPanInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return Vector2.zero;
        }

        Vector2 pan = Vector2.zero;
        if (keyboard.wKey.isPressed) pan.y += 1f;
        if (keyboard.sKey.isPressed) pan.y -= 1f;
        if (keyboard.dKey.isPressed) pan.x += 1f;
        if (keyboard.aKey.isPressed) pan.x -= 1f;
        return pan.normalized; // Diagonals are not faster
    }

    private Vector2 ClampToBounds(Vector2 position)
    {
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;

        // If the view is larger than the bounds, there is no room to move: stay centred.
        float roomX = Mathf.Max(0f, boundsSize.x / 2f - halfWidth);
        float roomY = Mathf.Max(0f, boundsSize.y / 2f - halfHeight);

        position.x = Mathf.Clamp(position.x, boundsCenter.x - roomX, boundsCenter.x + roomX);
        position.y = Mathf.Clamp(position.y, boundsCenter.y - roomY, boundsCenter.y + roomY);
        return position;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(boundsCenter, boundsSize);
    }
}
