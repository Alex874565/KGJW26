using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class UiFactory
{
    static Font font;

    public static Font Font
    {
        get
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            return font;
        }
    }

    public static RectTransform Rect(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.AddComponent<RectTransform>();
    }

    public static CanvasGroup Panel(Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        var rect = Rect(parent, "Panel");
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        var image = rect.gameObject.AddComponent<Image>();
        // uGUI draws nothing when sprite is null.
        if (image.sprite == null)
        {
            var tex = Texture2D.whiteTexture;
            image.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        image.color = color;
        // Full-screen washes must opt into raycasts; default true blocks menus under Stage.
        image.raycastTarget = false;
        return rect.gameObject.AddComponent<CanvasGroup>();
    }

    static bool fontFallbackReady;

    static void ApplyFont(TMP_Text label)
    {
        var font = UiArt.Current != null ? UiArt.Current.font : null;
        if (font == null)
        {
            return;
        }

        if (!fontFallbackReady)
        {
            fontFallbackReady = true;
            // Pixelmax has no digits. Pixelmax Digits is the first fallback; Liberation Sans covers anything else.
            var fallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if (fallback != null && font.fallbackFontAssetTable != null && !font.fallbackFontAssetTable.Contains(fallback))
            {
                font.fallbackFontAssetTable.Add(fallback);
            }
        }

        label.font = font;
    }

    public static TMP_Text Label(Transform parent, string text, int size, TextAnchor anchor, Color color)
    {
        var rect = Rect(parent, "Label");
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        ApplyFont(label);

        label.text = text;
        label.fontSize = size;
        label.alignment = ToAlign(anchor);
        label.color = color;
        label.richText = true;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.overflowMode = TextOverflowModes.Overflow;
        label.raycastTarget = false;
        return label;
    }

    static TextAlignmentOptions ToAlign(TextAnchor anchor)
    {
        switch (anchor)
        {
            case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
            case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
            case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
            case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
            case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
            case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
            case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
            case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
            default: return TextAlignmentOptions.Center;
        }
    }

    /// <summary>Native MenuButton.png rect — MainMenu uses this × localScale 4.</summary>
    public static readonly Vector2 MenuButtonNative = new Vector2(100f, 38f);
    public const float MenuButtonScale = 4f;
    /// <summary>Visual footprint in parent space (100×38 × 4).</summary>
    public static readonly Vector2 MenuButtonSize = MenuButtonNative * MenuButtonScale;
    public const float MenuButtonAspect = 100f / 38f;
    const int MenuButtonFont = 15;

    /// <summary>Uniform scale so the bulb never stretches (same oval as MainMenu).</summary>
    public static float FitMenuButtonScale(Vector2 requested)
    {
        float wantH = requested.y > 1f ? requested.y : MenuButtonSize.y;
        float wantW = requested.x > 1f ? requested.x : MenuButtonSize.x;
        float scale = Mathf.Min(wantH / MenuButtonNative.y, wantW / MenuButtonNative.x);
        return Mathf.Clamp(scale, 1.5f, MenuButtonScale);
    }

    /// <summary>Visual footprint at the correct 100:38 oval.</summary>
    public static Vector2 FitMenuButtonSize(Vector2 requested)
    {
        return MenuButtonNative * FitMenuButtonScale(requested);
    }

    /// <summary>Exact MainMenu Play/Settings/Quit bulb (100×38 @ scale 4).</summary>
    public static Button MenuButton(Transform parent, string label, Vector2 anchored)
    {
        return MakeMenuOval(parent, label, anchored, MenuButtonScale);
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size)
    {
        return MakeMenuOval(parent, label, anchored, FitMenuButtonScale(size));
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size, int fontSize)
    {
        return MakeMenuOval(parent, label, anchored, FitMenuButtonScale(size), fontSize);
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size, int fontSize, bool fitMenuOval)
    {
        if (!fitMenuOval)
            return MakeRawButton(parent, label, anchored, size, fontSize);
        return MakeMenuOval(parent, label, anchored, FitMenuButtonScale(size), fontSize);
    }

    static Button MakeMenuOval(Transform parent, string label, Vector2 anchored, float scale, int fontSize = -1)
    {
        // Match MainMenu exactly: native 100×38 rect, uniform localScale (never stretch sizeDelta).
        if (fontSize < 0)
            fontSize = MenuButtonFont;

        var rect = Rect(parent, string.IsNullOrEmpty(label) ? "Button" : label);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchored;
        rect.sizeDelta = MenuButtonNative;
        rect.localScale = Vector3.one * scale;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        UiArt.DressButton(image);
        var button = rect.gameObject.AddComponent<Button>();
        var motion = rect.gameObject.AddComponent<UiButtonMotion>();
        motion.SetRest(scale);
        ButtonSFX.Ensure(button);
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f);
        colors.fadeDuration = 0.1f;
        button.colors = colors;

        var text = Label(rect, label, fontSize, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.9f));
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(8f, 2f);
        text.rectTransform.offsetMax = new Vector2(-14f, -2f);
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.05f, 0.06f, 0.9f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        return button;
    }

    static Button MakeRawButton(Transform parent, string label, Vector2 anchored, Vector2 size, int fontSize)
    {
        var rect = Rect(parent, string.IsNullOrEmpty(label) ? "Button" : label);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchored;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = Color.white;
        var button = rect.gameObject.AddComponent<Button>();
        rect.gameObject.AddComponent<UiButtonMotion>();
        ButtonSFX.Ensure(button);
        var text = Label(rect, label, fontSize, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.9f));
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.raycastTarget = false;
        return button;
    }

    /// <summary>Restyle an existing button to the exact MainMenu bulb oval.</summary>
    public static void DressAsMenuButton(Button button, Vector2 ignoredSize = default)
    {
        DressAsMenuButton(button, MenuButtonScale);
    }

    public static void DressAsMenuButton(Button button, float scale)
    {
        if (button == null)
            return;

        scale = Mathf.Clamp(scale, 1.5f, MenuButtonScale);
        var image = button.GetComponent<Image>() ?? button.targetGraphic as Image;
        UiArt.DressButton(image);
        if (image != null)
            image.color = Color.white;

        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        colors.disabledColor = new Color(0.78f, 0.78f, 0.78f, 0.5f);
        colors.fadeDuration = 0.1f;
        button.colors = colors;

        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = MenuButtonNative;
            rect.localScale = Vector3.one * scale;
        }

        var motion = button.GetComponent<UiButtonMotion>();
        if (motion == null)
            motion = button.gameObject.AddComponent<UiButtonMotion>();
        motion.SetRest(scale);
        ButtonSFX.Ensure(button);

        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null && text.gameObject.activeSelf)
        {
            text.fontSize = MenuButtonFont;
            text.color = new Color(1f, 0.97f, 0.9f);
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.offsetMin = new Vector2(8f, 2f);
            text.rectTransform.offsetMax = new Vector2(-14f, -2f);
            if (text.GetComponent<Outline>() == null)
            {
                var outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0.25f, 0.05f, 0.06f, 0.9f);
                outline.effectDistance = new Vector2(1.2f, -1.2f);
            }
        }
    }

    public static Button CloseButton(Transform parent, UnityEngine.Events.UnityAction onClick, Vector2 anchored, float size = 72f)
    {
        var button = MakeRawButton(parent, string.Empty, anchored, new Vector2(size, size), 28);
        var image = button.GetComponent<Image>();
        UiArt.DressClose(image);
        if (image != null && image.sprite != null)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null)
                label.gameObject.SetActive(false);
        }

        var rect = button.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(1f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(1f, 1f);
        rect.anchoredPosition = anchored;
        button.onClick.AddListener(onClick);
        return button;
    }
}
