using TMPro;
using UnityEngine;
using UnityEngine.UI;

// All cameras share Present's danger level and the server clock. The front projects per pane.
public sealed class EscapeView
{
    readonly RectTransform atmosphere;
    readonly EscapeFront[] fronts = new EscapeFront[3];
    readonly RectTransform clock;
    readonly TMP_Text countdown;
    readonly Image remaining;
    float start = -1f;
    float exitY;
    float lastElapsed;
    float frontY;
    float pressure;
    float beat;
    float phase;
    Vector2 previous;
    Vector2 lead;
    int lastTenth = -1;
    Transform wave;
    SpriteRenderer waveBody;
    SpriteRenderer waveLip;
    SpriteRenderer waveCore;
    static Sprite waveSprite;

    public bool Active => start >= 0f;
    public float Zoom { get; private set; } = 1f;
    public Vector3 Offset { get; private set; }

    public EscapeView(Transform canvas)
    {
        atmosphere = UiFactory.Rect(canvas, "Collapse sky");
        Stretch(atmosphere);
        for (int i = 0; i < fronts.Length; i++)
        {
            var pane = UiFactory.Rect(atmosphere, "Collapse edge");
            Stretch(pane);
            fronts[i] = pane.gameObject.AddComponent<EscapeFront>();
            fronts[i].raycastTarget = false;
        }
        atmosphere.gameObject.SetActive(false);

        clock = UiFactory.Rect(canvas, "Flee to the entrance");
        clock.anchorMin = clock.anchorMax = new Vector2(0.5f, 1f);
        clock.pivot = new Vector2(0.5f, 1f);
        clock.anchoredPosition = new Vector2(0f, -20f);
        clock.sizeDelta = new Vector2(302f, 76f);
        var plate = clock.gameObject.AddComponent<Image>();
        plate.raycastTarget = false;
        plate.color = new Color(0.095f, 0.045f, 0.105f, 0.94f);
        var title = UiFactory.Label(clock, "FLEE", 30, TextAnchor.MiddleLeft, new Color(1f, 0.9f, 0.72f));
        title.fontStyle = FontStyles.Bold;
        Stretch(title.rectTransform);
        title.rectTransform.offsetMin = new Vector2(20f, 6f);
        countdown = UiFactory.Label(clock, "", 42, TextAnchor.MiddleRight, Color.white);
        countdown.fontStyle = FontStyles.Bold;
        Stretch(countdown.rectTransform);
        countdown.rectTransform.offsetMin = new Vector2(0f, 6f);
        countdown.rectTransform.offsetMax = new Vector2(-18f, 0f);

        var strip = UiFactory.Rect(clock, "Time to entrance");
        strip.anchorMin = strip.pivot = Vector2.zero;
        strip.anchorMax = Vector2.right;
        strip.sizeDelta = new Vector2(0f, 6f);
        strip.anchoredPosition = Vector2.zero;
        remaining = strip.gameObject.AddComponent<Image>();
        remaining.raycastTarget = false;
        clock.gameObject.SetActive(false);
    }

    static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    public void Clear()
    {
        if (!Active)
            return;
        start = -1f;
        Zoom = 1f;
        Offset = Vector3.zero;
        atmosphere.gameObject.SetActive(false);
        clock.gameObject.SetActive(false);
        if (wave != null)
        {
            Object.Destroy(wave.gameObject);
            wave = null;
            waveBody = null;
            waveLip = null;
            waveCore = null;
        }
    }

    void PlaceWave(LevelDefinition level, float frontY)
    {
        if (level == null)
        {
            return;
        }

        if (wave == null)
        {
            var root = new GameObject("CollapseWave");
            wave = root.transform;
            var sprite = WaveSprite();
            waveBody = WaveStrip(root.transform, sprite, new Color(0.04f, 0.015f, 0.06f, 0.94f), WorldDepth.AboveBoard(0));
            waveLip = WaveStrip(root.transform, sprite, new Color(1f, 0.42f, 0.08f, 1f), WorldDepth.AboveBoard(1));
            waveCore = WaveStrip(root.transform, sprite, new Color(1f, 0.93f, 0.62f, 1f), WorldDepth.AboveBoard(2));
        }

        float width = level.width + 6f;
        float top = level.height + 8f;
        float body = Mathf.Max(1.2f, top - frontY);
        float x = level.width * 0.5f;
        waveBody.transform.position = new Vector3(x, frontY, 0f);
        waveBody.transform.localScale = new Vector3(width, body, 1f);
        waveLip.transform.position = new Vector3(x, frontY - 0.08f, 0f);
        waveLip.transform.localScale = new Vector3(width, 0.72f, 1f);
        waveCore.transform.position = new Vector3(x, frontY, 0f);
        waveCore.transform.localScale = new Vector3(width, 0.16f, 1f);
        float flicker = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 17f);
        waveLip.color = new Color(1f, 0.38f + 0.12f * flicker, 0.06f, 1f);
    }

    static SpriteRenderer WaveStrip(Transform parent, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(parent.childCount == 0 ? "Night" : "Edge");
        go.transform.SetParent(parent, false);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = color;
        renderer.sortingOrder = order;
        return renderer;
    }

    static Sprite WaveSprite()
    {
        if (waveSprite != null)
        {
            return waveSprite;
        }

        var tex = Texture2D.whiteTexture;
        waveSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0f), tex.width);
        waveSprite.name = "CollapseWave";
        return waveSprite;
    }

    public void Step(GameFlow flow, LevelDefinition level, Vector2 present, float front)
    {
        float elapsed = Mathf.Max(0f, (float)flow.ServerNow - flow.CollapseStart.Value);
        if (start != flow.CollapseStart.Value)
        {
            start = flow.CollapseStart.Value;
            lastElapsed = elapsed;
            previous = present;
            lead = Vector2.zero;
            phase = 0f;
            lastTenth = -1;
            var entrance = level.pieces.Find(p => p.kind == PieceKind.Entrance);
            exitY = entrance != null ? entrance.y + 0.5f : 0f;
            atmosphere.SetAsFirstSibling();
            atmosphere.gameObject.SetActive(true);
            clock.gameObject.SetActive(true);
        }

        float dt = Mathf.Clamp(elapsed - lastElapsed, 0f, 0.1f);
        lastElapsed = elapsed;
        float speed = Mathf.Max(0.01f, level.collapseSpeed);
        PlaceWave(level, front);
        float seconds = Mathf.Max(0f, (front - exitY) / speed);
        float fraction = seconds / Mathf.Max(0.01f, elapsed + seconds);
        // Running sideways or stopping at a beam can bring the front close well before zero.
        float close = Mathf.InverseLerp(3.2f, 0.45f, (front - present.y) / speed);
        float urgency = Mathf.Max(close, Mathf.Max(1f - fraction, Mathf.InverseLerp(4f, 0.8f, seconds)));
        phase = Mathf.Repeat(phase + dt * Mathf.Lerp(1.05f, 2.25f, urgency), 1f);
        float pulse = Mathf.Pow(1f - phase, 3f);
        var hot = Color.Lerp(new Color(1f, 0.76f, 0.37f), new Color(1f, 0.35f, 0.24f), urgency);
        countdown.color = Color.Lerp(hot, Color.white, 0.12f + pulse * 0.42f);
        remaining.color = hot;
        remaining.rectTransform.anchorMax = new Vector2(fraction, 0f);
        int tenth = Mathf.CeilToInt(seconds * 10f);
        if (lastTenth != tenth)
        {
            lastTenth = tenth;
            countdown.text = $"{tenth / 10}.{tenth % 10}s";
        }

        var feel = FeelSettings.Current;
        float motion = Mathf.Clamp01(feel.escapeCameraMotion);
        float impact = Mathf.Sin(Mathf.Clamp01(elapsed / 0.34f) * Mathf.PI);
        float widen = Mathf.SmoothStep(0f, 1f, (elapsed - 0.12f) / 0.72f);
        Zoom = 1f + motion * (0.13f * widen - 0.055f * impact);
        if (dt > 0f)
        {
            var travel = (present - previous) / (dt * Mathf.Max(0.1f, feel.moveSpeed));
            var direction = Vector2.ClampMagnitude(travel, 1f);
            lead = Vector2.Lerp(lead, direction, 1f - Mathf.Exp(-8f * dt));
            previous = present;
        }
        float strength = feel.cameraShakeStrength * (0.08f + 0.52f * urgency * pulse);
        var tremor = new Vector2(Mathf.Sin(elapsed * 37f), Mathf.Sin(elapsed * 49f)) * strength;
        Offset = (lead * (widen * 0.96f) + tremor) * motion;
        frontY = front;
        pressure = urgency;
        beat = pulse;
    }

    public void Project(Camera main, Camera past, Camera future)
    {
        if (!Active)
            return;
        fronts[0].Project(main, frontY, lastElapsed, pressure, beat);
        fronts[1].Project(past, frontY, lastElapsed, pressure, beat);
        fronts[2].Project(future, frontY, lastElapsed, pressure, beat);
    }
}
