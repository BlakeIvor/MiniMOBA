using UnityEngine;

/// <summary>
/// Outline around a unit: flat-colored copies of all its sprites, drawn behind it and shifted in every direction.
/// Removes itself when the unit dies.
/// </summary>
public class UnitOutline : MonoBehaviour
{
    private const int Directions = 8;
    private static Material material;

    private UnitController unit;
    private SpriteRenderer[] parts;
    private SpriteRenderer[] copies; // One per direction for each part
    private float width;

    public static UnitOutline Create(UnitController unit, Color color, float width)
    {
        if (material == null)
        {
            material = new Material(Resources.Load<Shader>("UnitOutline")); // In Resources so that builds include it
        }

        var outline = new GameObject($"Outline of {unit.name}").AddComponent<UnitOutline>();
        outline.unit = unit;
        outline.width = width;
        outline.parts = unit.GetComponentsInChildren<SpriteRenderer>();
        outline.CreateCopies(color);
        outline.LateUpdate();
        return outline;
    }

    private void CreateCopies(Color color)
    {
        // Behind every part, so that only the shape of the whole unit is outlined
        int sortingOrder = int.MaxValue;
        foreach (SpriteRenderer part in parts)
        {
            sortingOrder = Mathf.Min(sortingOrder, part.sortingOrder - 1);
        }

        copies = new SpriteRenderer[parts.Length * Directions];
        for (int i = 0; i < copies.Length; i++)
        {
            SpriteRenderer part = parts[i / Directions];
            var copy = new GameObject("Copy").AddComponent<SpriteRenderer>();
            copy.transform.SetParent(transform, false);
            copy.transform.localScale = part.transform.lossyScale;
            copy.sharedMaterial = material;
            copy.color = color;
            copy.sortingLayerID = part.sortingLayerID;
            copy.sortingOrder = sortingOrder;
            copies[i] = copy;
        }
    }

    // Runs after every Update, so the unit has already moved and turned this frame
    private void LateUpdate()
    {
        if (unit == null || !unit.IsAlive)
        {
            Destroy(gameObject);
            return;
        }

        for (int i = 0; i < copies.Length; i++)
        {
            SpriteRenderer part = parts[i / Directions];
            Vector3 direction = Quaternion.Euler(0f, 0f, i % Directions * 360f / Directions) * Vector3.right;
            copies[i].transform.SetPositionAndRotation(part.transform.position + direction * width, part.transform.rotation);
            copies[i].sprite = part.sprite; // May be animated
            copies[i].flipX = part.flipX;
            copies[i].flipY = part.flipY;
        }
    }
}
