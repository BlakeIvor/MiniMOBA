using MobaShared;
using UnityEngine;

/// <summary>
/// A unit that the server moves around, such as a player or minion. Turns towards where it walks, or towards
/// its target while standing still.
/// </summary>
public abstract class MobileUnitController : UnitController
{
    [Header("Turning (only visual)")]
    [Tooltip("Direction the art faces, in degrees: 0 = right, 90 = up, 180 = left.")]
    [SerializeField] private float artAngle;
    [Tooltip("Mirrors the sprite while it faces left, so art seen from the front or side is never upside down. Leave off for art seen from above.")]
    [SerializeField] private bool keepUpright;
    [Tooltip("Degrees per second.")]
    [SerializeField, Min(0f)] private float turnSpeed = 540f;

    // Attacks arrive before the unit is drawn standing still, so walking does not end one right away
    private const float KeepTargetSeconds = 0.4f;

    private readonly PositionInterpolator interpolator = new PositionInterpolator();
    private Vector2 velocity;
    private float angle;
    private UnitController target;
    private float targetSetAt;

    protected override float FacingAngle => angle;

    /// <summary>World units per second at which the unit counts as walking.</summary>
    protected virtual float MinTurningSpeed => 1f;

    /// <summary>Appears at a position at once, without sliding there from the old one.</summary>
    public void Spawn(float x, float y, float serverTimeMs)
    {
        interpolator.Clear();
        interpolator.Add(x, y, serverTimeMs);
        transform.position = new Vector2(x, y);
        velocity = Vector2.zero;
        target = null;
        SetAngle(Team == Team.Red ? 0f : 180f); // Towards the enemy side
        IsAlive = true;
        Sprite.enabled = true;
        Bars.SetVisible(true);
    }

    /// <summary>
    /// Queues a server position, which Update blends towards.
    /// </summary>
    public void MoveTo(float x, float y, float serverTimeMs)
    {
        interpolator.Add(x, y, serverTimeMs);
    }

    public override void FireAt(UnitController newTarget, float travelSeconds)
    {
        target = newTarget;
        targetSetAt = Time.time;
        base.FireAt(newTarget, travelSeconds);
    }

    private void Update()
    {
        if (!interpolator.HasPosition || NetworkClient.Instance == null)
        {
            return;
        }

        interpolator.Sample(NetworkClient.Instance.RenderTimeMs, out float x, out float y);
        Vector2 position = new Vector2(x, y);
        Vector2 moved = position - (Vector2)transform.position;
        transform.position = position;

        if (Time.deltaTime > 0f)
        {
            // Smoothed, so that small bumps do not make the unit twitch
            velocity = Vector2.Lerp(velocity, moved / Time.deltaTime, 1f - Mathf.Exp(-10f * Time.deltaTime));
            Turn();
        }
    }

    private void Turn()
    {
        if (velocity.magnitude >= MinTurningSpeed)
        {
            TurnTowards(velocity);
            if (Time.time > targetSetAt + KeepTargetSeconds)
            {
                target = null; // Walked away from it
            }
        }
        else if (target != null && target.IsAlive)
        {
            TurnTowards(target.transform.position - transform.position);
        }
    }

    private void TurnTowards(Vector2 direction)
    {
        float goal = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        SetAngle(Mathf.MoveTowardsAngle(angle, goal, turnSpeed * Time.deltaTime));
    }

    private void SetAngle(float newAngle)
    {
        angle = newAngle;
        float rotation = angle - artAngle;

        if (keepUpright)
        {
            // Close to straight up or down, keep the current side so that the sprite does not flicker
            float upright = Mathf.Cos(rotation * Mathf.Deg2Rad);
            if (Mathf.Abs(upright) > 0.1f)
            {
                Sprite.flipY = upright < 0f;
            }

            if (Sprite.flipY)
            {
                rotation = angle + artAngle; // Mirroring also mirrors the direction the art faces
            }
        }

        transform.rotation = Quaternion.Euler(0f, 0f, rotation);
    }
}
