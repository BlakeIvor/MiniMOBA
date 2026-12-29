using System;
using UnityEngine;

/// <summary>
/// Draws simple pixel sprites in code, used until real art is assigned.
/// </summary>
public static class PixelSprites
{
    /// <param name="radius">Pixels from the center to each side.</param>
    /// <param name="isFilled">Whether the pixel at an offset from the center is part of the shape.</param>
    /// <param name="border">Adds a black border, so the shape shows up on any background.</param>
    /// <returns>A sprite that is one world unit wide.</returns>
    public static Sprite Create(int radius, Func<int, int, bool> isFilled, Color color, bool border)
    {
        int size = radius * 2 + 1;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };

        for (int y = -radius; y <= radius; y++)
        {
            for (int x = -radius; x <= radius; x++)
            {
                bool isBorder = border && (isFilled(x - 1, y) || isFilled(x + 1, y) || isFilled(x, y - 1) || isFilled(x, y + 1));
                texture.SetPixel(x + radius, y + radius, isFilled(x, y) ? color : isBorder ? Color.black : Color.clear);
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
