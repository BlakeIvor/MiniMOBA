using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Health and mana bars drawn above a unit, each with its number. Builds its own UI, so it only
/// needs adding to a prefab. The unit's own scale and rotation do not affect the bars.
/// </summary>
public class OverheadBars : MonoBehaviour
{
    private const float PixelsPerUnit = 100f;

    [Header("Layout (world units)")]
    [SerializeField] private float heightAboveUnit = 0.95f;
    [SerializeField] private Vector2 barSize = new Vector2(1.5f, 0.2f);
    [SerializeField] private float gap = 0.03f;
    [SerializeField] private bool showMana = true;

    [Header("Colors")]
    [SerializeField] private Color healthColor = new Color(0.2f, 0.7f, 0.25f);
    [SerializeField] private Color manaColor = new Color(0.2f, 0.45f, 0.95f);
    [SerializeField] private Color backgroundColor = new Color(0.1f, 0.1f, 0.1f, 0.85f);

    private struct Bar
    {
        public RectTransform Fill;
        public TMP_Text Label;
    }

    private GameObject root;
    private Bar health;
    private Bar mana;

    private void Awake()
    {
        root = new GameObject("OverheadBars", typeof(Canvas));
        root.transform.SetParent(transform, false);
        KeepUpright();
        Vector3 unitScale = transform.lossyScale;
        root.transform.localScale = new Vector3(1f / unitScale.x, 1f / unitScale.y, 1f / unitScale.z) / PixelsPerUnit;

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1; // Needed by TextMeshPro
        canvas.sortingOrder = 100; // Above every unit

        float offset = showMana ? (barSize.y + gap) / 2f : 0f;
        health = CreateBar("Health", offset, healthColor);
        if (showMana)
        {
            mana = CreateBar("Mana", -offset, manaColor);
        }
    }

    // Units may turn, but their bars stay level above them
    private void LateUpdate() => KeepUpright();

    private void KeepUpright()
    {
        root.transform.SetPositionAndRotation(transform.position + Vector3.up * heightAboveUnit, Quaternion.identity);
    }

    public void SetHealth(int current, int max) => SetBar(health, current, max);

    public void SetMana(int current, int max)
    {
        if (showMana)
        {
            SetBar(mana, current, max);
        }
    }

    public void SetVisible(bool visible) => root.SetActive(visible);

    private static void SetBar(Bar bar, int current, int max)
    {
        bar.Fill.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01((float)current / max) : 0f, 1f);
        bar.Label.text = $"{current} / {max}";
    }

    private Bar CreateBar(string barName, float y, Color color)
    {
        RectTransform background = CreateImage(barName, root.transform, backgroundColor);
        background.sizeDelta = barSize * PixelsPerUnit;
        background.anchoredPosition = new Vector2(0f, y * PixelsPerUnit);

        RectTransform fill = CreateImage("Fill", background, color);
        Stretch(fill);

        var label = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        label.transform.SetParent(background, false);
        Stretch(label.rectTransform);
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = barSize.y * PixelsPerUnit * 0.75f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;

        return new Bar { Fill = fill, Label = label };
    }

    private static RectTransform CreateImage(string imageName, Transform parent, Color color)
    {
        var image = new GameObject(imageName, typeof(RectTransform)).AddComponent<Image>();
        image.transform.SetParent(parent, false);
        image.color = color;
        image.raycastTarget = false;
        return image.rectTransform;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
