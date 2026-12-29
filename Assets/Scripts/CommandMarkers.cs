using UnityEngine;

/// <summary>
/// Shows the local player's last command: a short-lived circle where they walk to, or an outline around the unit
/// they attack. Added automatically; add it to the GameController object yourself to change it.
/// </summary>
public class CommandMarkers : MonoBehaviour
{
    private const int MarkerSortingOrder = 2; // Above the ground and walls, below towers and units

    [Header("Move circle")]
    [Tooltip("Left empty = simple ring.")]
    [SerializeField] private Sprite moveSprite;
    [SerializeField] private Color moveColor = new Color(0.4f, 1f, 0.45f);
    [Tooltip("World units.")]
    [SerializeField, Min(0.1f)] private float moveSize = 1f;
    [Tooltip("Seconds. The circle shrinks and fades out over this time.")]
    [SerializeField, Min(0.05f)] private float moveDuration = 0.7f;

    [Header("Target outline")]
    [SerializeField] private Color outlineColor = Color.white;
    [Tooltip("World units.")]
    [SerializeField, Min(0.01f)] private float outlineWidth = 0.08f;

    private SpriteRenderer moveMarker;
    private float moveMarkerAge;
    private UnitOutline outline;

    private void Awake()
    {
        if (moveSprite == null)
        {
            moveSprite = PixelSprites.Create(12, IsRing, Color.white, border: false);
        }

        moveMarker = new GameObject("Move Marker").AddComponent<SpriteRenderer>();
        moveMarker.sprite = moveSprite;
        moveMarker.sortingOrder = MarkerSortingOrder;
        moveMarker.enabled = false;
    }

    public void ShowMove(Vector2 position)
    {
        Clear();
        moveMarkerAge = 0f;
        moveMarker.transform.position = position;
        moveMarker.enabled = true;
        UpdateMoveMarker();
    }

    public void ShowTarget(UnitController target)
    {
        Clear();
        outline = UnitOutline.Create(target, outlineColor, outlineWidth);
    }

    public void Clear()
    {
        moveMarker.enabled = false;
        if (outline != null)
        {
            Destroy(outline.gameObject);
            outline = null;
        }
    }

    private void Update()
    {
        if (moveMarker.enabled)
        {
            moveMarkerAge += Time.deltaTime;
            UpdateMoveMarker();
        }
    }

    private void UpdateMoveMarker()
    {
        float progress = moveMarkerAge / moveDuration;
        if (progress >= 1f)
        {
            moveMarker.enabled = false;
            return;
        }

        float spriteWidth = moveSprite.bounds.size.x;
        moveMarker.transform.localScale = Vector3.one * (moveSize / spriteWidth * Mathf.Lerp(1f, 0.4f, progress));
        moveMarker.color = new Color(moveColor.r, moveColor.g, moveColor.b, moveColor.a * (1f - progress * progress));
    }

    private static bool IsRing(int x, int y)
    {
        int squared = x * x + y * y;
        return squared <= 12.5f * 12.5f && squared >= 10f * 10f;
    }
}
