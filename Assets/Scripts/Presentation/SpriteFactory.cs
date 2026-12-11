using System.Collections.Generic;
using UnityEngine;

public static class SpriteFactory
{
    static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();
    static Sprite white;

    public static Sprite White()
    {
        if (white == null)
        {
            white = Make(Color.white);
        }

        return white;
    }

    public static Sprite Resolve(Sprite assigned, Color tint)
    {
        return assigned != null ? assigned : White();
    }

    public static Sprite Make(Color color)
    {
        int key = color.GetHashCode();
        if (cache.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        var pixels = new Color[256];
        for (int i = 0; i < pixels.Length; i++)
        {
            int x = i % 16;
            int y = i / 16;
            bool edge = x == 0 || y == 0 || x == 15 || y == 15;
            pixels[i] = edge ? color * 0.72f : color;
            pixels[i].a = 1f;
        }

        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        cache[key] = sprite;
        return sprite;
    }
}
