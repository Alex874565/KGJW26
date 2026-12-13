using UnityEngine;

// A shared pixel-art floor switch for the brush, board preview and all three cameras.
public static class PressurePlateArt
{
    static Sprite up;
    static Sprite down;

    public static Sprite Get(bool pressed)
    {
        if (pressed)
            return down != null ? down : down = Draw(true);
        return up != null ? up : up = Draw(false);
    }

    static Sprite Draw(bool pressed)
    {
        const int size = 24;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[size * size];
        Color32 ink = new Color32(45, 37, 46, 255);
        Color32 dark = new Color32(102, 62, 53, 255);
        Color32 brass = new Color32(212, 135, 67, 255);
        Color32 light = new Color32(255, 228, 149, 255);
        Color32 on = new Color32(152, 255, 202, 255);
        Color32 enamel = pressed ? new Color32(31, 116, 95, 255) : new Color32(67, 70, 87, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int dx = Mathf.Min(x, size - 1 - x);
            int dy = Mathf.Min(y, size - 1 - y);
            int edge = Mathf.Min(dx, dy);
            if (dx + dy < 4)
                continue;
            Color32 color = ink;
            if (edge >= 1 && dx + dy > 4)
                color = y < 3 || x >= 21 ? dark : brass;
            if (edge == 2 && dx + dy > 6)
                color = pressed ? on : light;
            if (edge == 3 && dx + dy > 7)
                color = ink;
            if (edge >= 4)
                color = !pressed && y < 7 ? dark : enamel;
            if (dx == 3 && dy == 3)
                color = light;
            // A raised diamond sinks into the frame and lights up when weighted.
            int d = Mathf.Abs(2 * x - 23) + Mathf.Abs(2 * y - (pressed ? 23 : 25));
            if (d <= 10)
                color = pressed ? on : light;
            if (d <= 6 && !pressed)
                color = enamel;
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
            size, 0, SpriteMeshType.FullRect);
        sprite.name = pressed ? "Pressure plate (down)" : "Pressure plate (up)";
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}
