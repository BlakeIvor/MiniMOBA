using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public int playerID;

    private void Awake()
    {
        GetComponent<SpriteRenderer>().color = Random.ColorHSV(); // Assign a random color to the player sprite
    }

    private void OnDestroy()
    {
        if (GameController.Instance != null)
        {
            GameController.Instance.RemovePlayer(this);
        }
    }

    public void MovePlayer(Vector2 targetPosition)
    {
        // Move the player to the target position
        transform.position = targetPosition;
    }

    public void MovePlayer(float x, float y)
    {
        // Move the player to the target position
        transform.position = new Vector2(x, y);
    }

    public void SetPlayerId(int newPlayerId)
    {
        // Implementation for setting the player's ID
        playerID = newPlayerId;
    }
}
