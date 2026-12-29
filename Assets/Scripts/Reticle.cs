using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Replaces the mouse cursor with a sprite, and with another one while it is over something clickable:
/// an enemy unit or a button. Added automatically; add it to the GameController object yourself to change it.
/// </summary>
public class Reticle : MonoBehaviour
{
    [Tooltip("Left empty = simple crosshair. The middle of the sprite is where you click.")]
    [SerializeField] private Sprite normalSprite;
    [Tooltip("Shown over enemies and buttons. Left empty = simple red brackets.")]
    [SerializeField] private Sprite hoverSprite;
    [Tooltip("Width and height in screen pixels.")]
    [SerializeField, Min(1f)] private float size = 45f;

    private readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private GameObject canvasObject;
    private Image image;

    private void Awake()
    {
        if (normalSprite == null)
        {
            normalSprite = PixelSprites.Create(7, IsCrosshair, Color.white, border: true);
        }

        if (hoverSprite == null)
        {
            hoverSprite = PixelSprites.Create(7, IsBrackets, new Color(1f, 0.3f, 0.25f), border: true);
        }

        canvasObject = new GameObject("Reticle", typeof(Canvas));
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // Above all other UI

        image = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(canvasObject.transform, false);
        image.rectTransform.sizeDelta = new Vector2(size, size);
        image.preserveAspect = true;
        image.raycastTarget = false; // Must not block clicks
    }

    private void OnEnable()
    {
        Cursor.visible = false;
        canvasObject.SetActive(true);
    }

    private void OnDisable()
    {
        Cursor.visible = true;
        if (canvasObject != null)
        {
            canvasObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (Mouse.current == null)
        {
            return;
        }

        Vector2 mousePosition = Mouse.current.position.ReadValue();
        image.rectTransform.position = mousePosition;
        image.sprite = IsOverButton(mousePosition) || IsOverEnemy(mousePosition) ? hoverSprite : normalSprite;
    }

    private bool IsOverButton(Vector2 mousePosition)
    {
        if (EventSystem.current == null)
        {
            return false;
        }

        var pointer = new PointerEventData(EventSystem.current) { position = mousePosition };
        EventSystem.current.RaycastAll(pointer, uiHits);
        if (uiHits.Count == 0)
        {
            return false;
        }

        Selectable selectable = uiHits[0].gameObject.GetComponentInParent<Selectable>();
        return selectable != null && selectable.IsInteractable();
    }

    private static bool IsOverEnemy(Vector2 mousePosition)
    {
        GameController game = GameController.Instance;
        return game != null && NetworkClient.Instance != null && Camera.main != null
            && game.TryGetPlayerById(NetworkClient.Instance.LocalPlayerId, out PlayerController player) && player.IsAlive
            && game.TryGetEnemyAt(Camera.main.ScreenToWorldPoint(mousePosition), player.Team, out _);
    }

    private static bool IsCrosshair(int x, int y)
    {
        int distance = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
        return (x == 0 || y == 0) && (distance == 0 || (distance >= 3 && distance <= 6));
    }

    private static bool IsBrackets(int x, int y)
    {
        int far = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y));
        int near = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y));
        return (far == 6 && near >= 3) || far == 0;
    }
}
