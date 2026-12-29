using MobaShared;

public class PlayerController : MobileUnitController
{
    public override float Radius => Sprite.localBounds.extents.x * transform.lossyScale.x; // Not affected by turning

    public void Initialize(int id, Team team, bool isLocal)
    {
        SetIdentity(id, team);
        name = $"Player {id} ({team})";
        GetComponent<PlayerInputHandler>().enabled = isLocal; // Otherwise every player object would send our clicks
    }

    /// <summary>Hides the player until the server respawns it.</summary>
    public override void Die()
    {
        IsAlive = false;
        Sprite.enabled = false;
        Bars.SetVisible(false);
    }
}
