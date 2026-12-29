using MobaShared;
using UnityEngine;

public class PlayerController : UnitController
{
    private readonly PositionInterpolator interpolator = new PositionInterpolator();

    public override float Radius => Sprite.bounds.extents.x;

    public void Initialize(int id, Team team, bool isLocal)
    {
        SetIdentity(id, team);
        name = $"Player {id} ({team})";
        Sprite.color = TeamColors.Get(team);
        GetComponent<PlayerInputHandler>().enabled = isLocal; // Otherwise every player object would send our clicks
    }

    /// <summary>Appears at a position at once, without sliding there from the old one.</summary>
    public void Spawn(float x, float y, float serverTimeMs)
    {
        interpolator.Clear();
        interpolator.Add(x, y, serverTimeMs);
        transform.position = new Vector2(x, y);
        IsAlive = true;
        SetVisible(true);
    }

    /// <summary>Hides the player until the server respawns it.</summary>
    public override void Die()
    {
        IsAlive = false;
        SetVisible(false);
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
        Sprite.enabled = visible;
        Bars.SetVisible(visible);
    }
}
