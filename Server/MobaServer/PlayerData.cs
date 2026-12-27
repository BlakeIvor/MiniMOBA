using System.Numerics;
using MobaShared;

/// <summary>
/// A player's current position and the path it is walking.
/// </summary>
public class PlayerData
{
    private const float MovementSpeed = 5f; // World units per second

    private int nextCorner;

    public NetVector2 CurrentPosition { get; private set; }

    /// <summary>Corners left to walk through. Call StartPath after refilling it.</summary>
    public List<NetVector2> Path { get; } = new();

    public PlayerData(NetVector2 position)
    {
        CurrentPosition = position;
    }

    public void StartPath() => nextCorner = 0;

    /// <summary>Returns true if the player moved.</summary>
    public bool MoveAlongPath(float deltaTimeSeconds)
    {
        if (deltaTimeSeconds <= 0 || nextCorner >= Path.Count)
        {
            return false;
        }

        var current = new Vector2(CurrentPosition.X, CurrentPosition.Y);
        float remaining = MovementSpeed * deltaTimeSeconds;

        while (remaining > 0 && nextCorner < Path.Count)
        {
            var corner = new Vector2(Path[nextCorner].X, Path[nextCorner].Y);
            float distance = Vector2.Distance(current, corner);

            if (distance > remaining)
            {
                current += (corner - current) / distance * remaining;
                break;
            }

            current = corner;
            remaining -= distance;
            nextCorner++;
        }

        CurrentPosition = new NetVector2(current.X, current.Y);
        return true;
    }
}
