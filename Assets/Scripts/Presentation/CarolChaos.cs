using UnityEngine;

/// <summary>
/// Small, tasteful randomness so ghosts, props, and VFX don't feel machine-perfect.
/// Keep amounts low — readable puzzle state still wins.
/// </summary>
public static class CarolChaos
{
    public static float Amount
    {
        get
        {
            float a = FeelSettings.Current.chaos;
            return a > 0.01f ? Mathf.Clamp01(a) : 0.55f;
        }
    }

    public static float Range(float min, float max)
    {
        return Mathf.Lerp(min, max, Random.value);
    }

    public static float Jitter(float center, float plusMinus)
    {
        float span = plusMinus * Amount;
        return center + Range(-span, span);
    }

    public static float ScaleJitter(float plusMinus = 0.06f)
    {
        return 1f + Range(-plusMinus, plusMinus) * Amount;
    }

    public static Color Tint(Color baseColor, float hueShift = 0.02f, float valueShift = 0.06f)
    {
        float a = Amount;
        Color.RGBToHSV(baseColor, out float h, out float s, out float v);
        h = Mathf.Repeat(h + Range(-hueShift, hueShift) * a, 1f);
        s = Mathf.Clamp01(s + Range(-0.04f, 0.05f) * a);
        v = Mathf.Clamp01(v + Range(-valueShift, valueShift) * a);
        var c = Color.HSVToRGB(h, s, v);
        c.a = baseColor.a;
        return c;
    }

    public static Vector2 Wander(float time, float phase, float amp)
    {
        float a = amp * Amount;
        return new Vector2(
            (Mathf.Sin(time * 0.73f + phase) * 0.62f + Mathf.Sin(time * 1.41f + phase * 1.7f) * 0.38f) * a,
            (Mathf.Cos(time * 0.91f + phase * 0.8f) * 0.55f + Mathf.Sin(time * 1.19f + phase * 2.1f) * 0.45f) * a);
    }

    public static Vector2 Settle(float seed)
    {
        // Stable-ish per-role offset that still differs between sessions via seed.
        float a = 0.22f * Amount;
        float x = Mathf.Sin(seed * 12.9898f) * 43758.5453f;
        float y = Mathf.Sin(seed * 78.233f) * 24634.1345f;
        x = x - Mathf.Floor(x);
        y = y - Mathf.Floor(y);
        return new Vector2((x * 2f - 1f) * a, (y * 2f - 1f) * a * 0.85f);
    }
}
