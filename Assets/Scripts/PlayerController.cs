using UnityEngine;

public class PlayerController : MonoBehaviour
{
    public int playerID;

    private readonly PositionInterpolator interpolator = new PositionInterpolator();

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

    /// <summary>
    /// Queues a server position. The first one is applied at once; later ones are blended in Update.
    /// </summary>
    public void MovePlayer(float x, float y, float serverTimeMs)
    {
        if (!interpolator.HasPosition)
        {
            transform.position = new Vector2(x, y);
        }

        interpolator.Add(x, y, serverTimeMs);
    }

    private void Update()
    {
        if (!interpolator.HasPosition || NetworkClient.Instance == null)
        {
            return;
        }

        interpolator.Sample(NetworkClient.Instance.RenderTimeMs, out float x, out float y);
        transform.position = new Vector2(x, y);
    }

    public void SetPlayerId(int newPlayerId)
    {
        // Implementation for setting the player's ID
        playerID = newPlayerId;
    }
}
