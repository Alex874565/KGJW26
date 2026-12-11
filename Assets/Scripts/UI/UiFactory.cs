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
        image.color = color;
        return rect.gameObject.AddComponent<CanvasGroup>();
    }

    public static Text Label(Transform parent, string text, int size, TextAnchor anchor, Color color)
    {
        var rect = Rect(parent, "Label");
        var label = rect.gameObject.AddComponent<Text>();
        label.font = Font;
        label.text = text;
        label.fontSize = size;
        label.alignment = anchor;
        label.color = color;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        return label;
    }

    public static Button Button(Transform parent, string label, Vector2 anchored, Vector2 size)
    {
        var rect = Rect(parent, label);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchored;
        rect.sizeDelta = size;
        var image = rect.gameObject.AddComponent<Image>();
        image.color = new Color(0.18f, 0.16f, 0.22f, 0.95f);
        var button = rect.gameObject.AddComponent<Button>();
        var text = Label(rect, label, 28, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.82f));
        text.rectTransform.anchorMin = Vector2.zero;
        text.rectTransform.anchorMax = Vector2.one;
        text.rectTransform.offsetMin = Vector2.zero;
        text.rectTransform.offsetMax = Vector2.zero;
        text.raycastTarget = false;
        return button;
    }
}
