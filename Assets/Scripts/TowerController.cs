using MobaShared;
using UnityEngine;

/// <summary>
/// A tower placed in the scene. The bake tells the server where it is; the server then runs it.
/// Name it "Red..." or "Blue..." to set its team.
/// </summary>
[RequireComponent(typeof(CircleCollider2D))]
public class TowerController : UnitController
{
    private const float KeepAimingSeconds = 1.5f; // Slightly longer than the time between two attacks

    [Tooltip("Rotated around the tower's centre to face the target.")]
    [SerializeField] private Transform[] turretParts;
    [SerializeField, Min(0f)] private float turnSpeed = 720f; // Degrees per second
    [SerializeField] private Color destroyedColor = new Color(0.3f, 0.3f, 0.3f);

    private float[] partDistances;
    private float angle;
    private UnitController target;
    private float stopAimingAt;

    protected override float FacingAngle => angle;

    // Read by the bake too, which runs without Awake
    public override float Radius => GetComponent<CircleCollider2D>().radius * transform.lossyScale.x;

    protected override void Awake()
    {
        base.Awake();
        angle = transform.eulerAngles.z;
        partDistances = new float[turretParts.Length];
        for (int i = 0; i < turretParts.Length; i++)
        {
            partDistances[i] = Vector2.Distance(turretParts[i].position, transform.position);
        }

        if (projectileSpawnPoint != null && projectileSpawnPoint.parent == transform && turretParts.Length > 0)
        {
            projectileSpawnPoint.SetParent(turretParts[0], true); // So that it turns with the barrel
        }
    }

    private void Start()
    {
        if (!IsAlive)
        {
            Bars.SetVisible(false); // Until the match starts
        }
    }

    public void Initialize(int id, Team team)
    {
        SetIdentity(id, team);
        IsAlive = true;
        Bars.SetVisible(true);
    }

    public override void Die()
    {
        IsAlive = false;
        target = null;
        Bars.SetVisible(false);

        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>())
        {
            part.color = destroyedColor;
        }
    }

    public override void FireAt(UnitController newTarget, float travelSeconds)
    {
        target = newTarget;
        stopAimingAt = Time.time + KeepAimingSeconds;
        base.FireAt(newTarget, travelSeconds);
    }

    private void Update()
    {
        if (target == null || !target.IsAlive || Time.time > stopAimingAt)
        {
            return;
        }

        Vector2 toTarget = target.transform.position - transform.position;
        float targetAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
        angle = Mathf.MoveTowardsAngle(angle, targetAngle, turnSpeed * Time.deltaTime);

        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
        for (int i = 0; i < turretParts.Length; i++)
        {
            Vector3 position = transform.position + rotation * Vector3.right * partDistances[i];
            turretParts[i].SetPositionAndRotation(position, rotation);
        }
    }
}
