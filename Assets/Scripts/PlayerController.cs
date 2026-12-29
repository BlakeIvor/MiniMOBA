using MobaShared;
using UnityEngine;

[RequireComponent(typeof(OverheadBars))]
public class PlayerController : MonoBehaviour
{
    public int playerID;

    private readonly PositionInterpolator interpolator = new PositionInterpolator();
    private SpriteRenderer sprite;
    private OverheadBars bars;

    private void Awake()
    {
        sprite = GetComponent<SpriteRenderer>();
        bars = GetComponent<OverheadBars>();
    }

    public void Initialize(int id, Team team, bool isLocal)
    {
        playerID = id;
        name = $"Player {id} ({team})";
        sprite.color = TeamColors.Get(team);
        GetComponent<PlayerInputHandler>().enabled = isLocal; // Otherwise every player object would send our clicks
    }

    /// <summary>Appears at a position at once, without sliding there from the old one.</summary>
    public void Spawn(float x, float y, float serverTimeMs)
    {
        interpolator.Clear();
        interpolator.Add(x, y, serverTimeMs);
        transform.position = new Vector2(x, y);
        SetVisible(true);
    }

    /// <summary>Hides the player until the server respawns it.</summary>
    public void Die() => SetVisible(false);

    public void SetStats(int health, int maxHealth, int mana, int maxMana)
    {
        bars.SetHealth(health, maxHealth);
        bars.SetMana(mana, maxMana);
    }

    /// <summary>
    /// Queues a server position, which Update blends towards.
    /// </summary>
    public void MovePlayer(float x, float y, float serverTimeMs)
    {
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

    private void SetVisible(bool visible)
    {
        sprite.enabled = visible;
        bars.SetVisible(visible);
    }
}
