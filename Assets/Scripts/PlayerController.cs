using UnityEngine;

public class PlayerController : MonoBehaviour
{
    [SerializeField] Transform playerTransform; // Reference to the player's transform

    public void MovePlayer(Vector2 targetPosition)
    {
        // Move the player to the target position
        playerTransform.position = targetPosition;
    }

    public void MovePlayer(float x, float y)
    {
        // Move the player to the target position
        playerTransform.position = new Vector2(x, y);
    }
}
