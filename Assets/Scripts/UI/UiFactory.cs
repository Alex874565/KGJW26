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

    /// <summary>Main-menu sized MenuButton (wide, 40pt label).</summary>
    public static Button MenuButton(Transform parent, string label, Vector2 anchored)
    {
        return Button(parent, label, anchored, new Vector2(560f, 90f), 40);
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size)
    {
        return Button(parent, label, anchored, size, 28);
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size, int fontSize)
    {
        var rect = Rect(parent, label);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchored;
        rect.sizeDelta = size;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.18f, 0.16f, 0.22f, 0.95f);
        UiArt.DressButton(image);
        var button = rect.gameObject.AddComponent<Button>();
        rect.gameObject.AddComponent<UiButtonMotion>();
        ButtonSFX.Ensure(button);
        if (image.sprite != null)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.75f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
        }

        var text = Label(rect, label, fontSize, TextAnchor.MiddleCenter, new Color(1f, 0.97f, 0.9f));
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = new Vector2(18f, 4f);
        text.rectTransform.offsetMax = new Vector2(-18f, -2f);
        text.raycastTarget = false;
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.25f, 0.05f, 0.06f, 0.9f);
        outline.effectDistance = new Vector2(1.2f, -1.2f);
        return button;
    }

    /// <summary>Restyle an existing button to match the main menu MenuButton look.</summary>
    public static void DressAsMenuButton(Button button, Vector2 size)
    {
        if (button == null)
        {
            return;
        }

        var image = button.GetComponent<Image>() ?? button.targetGraphic as Image;
        UiArt.DressButton(image);
        if (image != null && image.sprite != null)
        {
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
            colors.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.75f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
        }

        if (button.GetComponent<UiButtonMotion>() == null)
        {
            button.gameObject.AddComponent<UiButtonMotion>();
        }

        ButtonSFX.Ensure(button);
        var rect = button.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = size;
        }

        var text = button.GetComponentInChildren<TMP_Text>(true);
        if (text != null && text.gameObject.activeSelf)
        {
            text.fontSize = 40;
            text.color = new Color(1f, 0.97f, 0.9f);
        }
    }

    public static Button CloseButton(Transform parent, UnityEngine.Events.UnityAction onClick, Vector2 anchored, float size = 72f)
    {
        var button = Button(parent, string.Empty, anchored, new Vector2(size, size));
        var image = button.GetComponent<Image>();
        UiArt.DressClose(image);
        if (image != null && image.sprite != null)
        {
            var label = button.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.gameObject.SetActive(false);
            }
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
