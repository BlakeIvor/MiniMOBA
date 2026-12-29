using UnityEngine;

/// <summary>
/// Purely visual projectile that follows its target and arrives when the server applies the damage.
/// </summary>
public class ProjectileVisual : MonoBehaviour
{
    private const float Size = 0.3f; // World units
    private static readonly Color ProjectileColor = new Color(1f, 0.85f, 0.3f);
    private static Sprite squareSprite;

    private UnitController target;
    private Vector2 start;
    private float travelSeconds;
    private float elapsedSeconds;

    public static void Launch(UnitController attacker, UnitController target, float travelSeconds, Material material)
    {
        if (squareSprite == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            squareSprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), texture.width);
        }

        var projectileObject = new GameObject("Projectile");
        projectileObject.transform.position = attacker.transform.position;
        projectileObject.transform.localScale = Vector3.one * Size;

        var sprite = projectileObject.AddComponent<SpriteRenderer>();
        sprite.sprite = squareSprite;
        sprite.sharedMaterial = material;
        sprite.color = ProjectileColor;
        sprite.sortingOrder = 50; // Above units, below their bars

        var projectile = projectileObject.AddComponent<ProjectileVisual>();
        projectile.target = target;
        projectile.start = attacker.transform.position;
        projectile.travelSeconds = travelSeconds;
    }

    private void Update()
    {
        elapsedSeconds += Time.deltaTime;

        if (target == null || !target.IsAlive || elapsedSeconds >= travelSeconds)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = Vector2.Lerp(start, target.transform.position, elapsedSeconds / travelSeconds);
    }
}
