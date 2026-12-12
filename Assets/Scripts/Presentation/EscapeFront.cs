using UnityEngine;
using UnityEngine.UI;

// One mesh per camera. Only the bright lower edge is the actual catch line.
public sealed class EscapeFront : MaskableGraphic
{
    float boundary;
    float elapsed;
    float urgency;
    float pulse;

    public void Project(Camera pane, float frontY, float seconds, float pressure, float beat)
    {
        bool visible = pane != null && pane.isActiveAndEnabled;
        if (gameObject.activeSelf != visible)
            gameObject.SetActive(visible);
        if (!visible)
            return;

        var viewport = pane.rect;
        if (rectTransform.anchorMin != viewport.min || rectTransform.anchorMax != viewport.max)
        {
            rectTransform.anchorMin = viewport.min;
            rectTransform.anchorMax = viewport.max;
            rectTransform.offsetMin = rectTransform.offsetMax = Vector2.zero;
        }
        boundary = pane.WorldToViewportPoint(new Vector3(0f, frontY, 0f)).y;
        elapsed = seconds;
        urgency = pressure;
        pulse = beat;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var r = rectTransform.rect;
        float w = r.width, h = r.height;
        if (w <= 0f || h <= 0f)
            return;

        // The catch line often sits above the camera while Present runs for the entrance.
        // Keep a visible cap on this pane until that line actually enters the frame.
        float fade = Mathf.SmoothStep(0f, 1f, elapsed / 0.2f);
        var glow = new Color(1f, 0.28f, 0.12f, fade * (0.16f + 0.28f * urgency + 0.12f * pulse));
        float side = Mathf.Min(w * 0.12f, h * 0.1f);
        Quad(mesh, r, 0, 0, side, h, glow, Clear(glow), true);
        Quad(mesh, r, w - side, 0, w, h, Clear(glow), glow, true);

        var fire = Color.Lerp(new Color(1f, 0.72f, 0.28f), new Color(1f, 0.22f, 0.1f), urgency);
        // Off the top of this camera the old cap was a 7% sliver, which read as nothing.
        // Keep a real wall on the pane and let it creep down until the world line arrives.
        float far = Mathf.Clamp01((boundary - 1f) / 1.6f);
        float edge = boundary >= 1f
            ? h * Mathf.Lerp(0.52f, 0.74f, far)
            : Mathf.Clamp(boundary, 0f, 1f) * h;
        float heat = Mathf.Max(urgency, 1f - far, Mathf.InverseLerp(1.15f, 0.35f, boundary));
        Quad(mesh, r, 0, Mathf.Max(0f, edge - h * 0.16f), w, edge, Clear(fire),
            WithAlpha(fire, fade * (0.28f + 0.4f * heat + 0.12f * pulse)));

        if (edge < h - 1f)
        {
            var soot = new Color(0.05f, 0.02f, 0.08f, fade * 0.94f);
            Quad(mesh, r, 0, edge, w, h, soot, soot);
            float step = Mathf.Max(10f, h / 48f);
            for (float x = 0f; x < w; x += step)
            {
                float noise = Mathf.PerlinNoise(x / step * 0.39f, elapsed * 3f);
                float rise = step * (0.8f + Mathf.Floor(noise * 5f));
                Quad(mesh, r, x, edge, x + step, edge + rise, WithAlpha(fire, 0.9f), Clear(fire));
            }

            var rim = Color.Lerp(fire, new Color(1f, 0.95f, 0.7f), 0.45f + pulse * 0.4f);
            float rimH = Mathf.Max(6f, h * (0.012f + 0.01f * heat));
            Quad(mesh, r, 0, edge, w, edge + rimH, rim, rim);
        }

        // Wind-blown sparks stay inside this pane. No particles or per-frame allocations.
        int count = Mathf.CeilToInt(w / 38f);
        for (int i = 0; i < count; i++)
        {
            float life = Mathf.Repeat(elapsed * (0.72f + i % 5 * 0.13f) + i * 0.618f, 1f);
            float x = w * Mathf.Repeat(i * 0.382f + 0.035f * Mathf.Sin(i + elapsed * 2f), 1f);
            float y = edge - h * life * (0.07f + 0.11f * heat + (i % 3) * 0.025f);
            float size = h * (0.0025f + (i % 3) * 0.001f);
            var spark = WithAlpha(fire, fade * (1f - life) * 0.85f);
            Quad(mesh, r, x, y, x + size, y + size * (1.4f + heat), spark, spark);
        }
    }

    static Color Clear(Color c) => WithAlpha(c, 0f);
    static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    static void Quad(VertexHelper mesh, Rect bounds, float left, float bottom, float right, float top,
        Color32 a, Color32 b, bool horizontal = false)
    {
        left = Mathf.Max(0f, left);
        bottom = Mathf.Max(0f, bottom);
        right = Mathf.Min(bounds.width, right);
        top = Mathf.Min(bounds.height, top);
        if (left >= right || bottom >= top)
            return;
        int n = mesh.currentVertCount;
        mesh.AddVert(new Vector2(left, bottom) + bounds.min, a, Vector2.zero);
        mesh.AddVert(new Vector2(left, top) + bounds.min, horizontal ? a : b, Vector2.zero);
        mesh.AddVert(new Vector2(right, top) + bounds.min, b, Vector2.zero);
        mesh.AddVert(new Vector2(right, bottom) + bounds.min, horizontal ? b : a, Vector2.zero);
        mesh.AddTriangle(n, n + 1, n + 2);
        mesh.AddTriangle(n, n + 2, n + 3);
    }
}
