using TMPro;
using UnityEngine;
using UnityEngine.UI;

[CreateAssetMenu(menuName = "Carol/UI Art", fileName = "UiArt")]
public class UiArt : ScriptableObject
{
    const string ResourcePath = "Carol/UiArt";

    static UiArt cached;

    public static UiArt Current
    {
        get
        {
            if (cached == null)
            {
                cached = Resources.Load<UiArt>(ResourcePath);
            }

            return cached;
        }
    }

    public TMP_FontAsset font;
    public Font fontFile;
    public Sprite menuButton;
    public Sprite closeButton;
    public Sprite sliderKnob;
    public Sprite[] snowflakes;

    public Sprite Flake(int index)
    {
        if (snowflakes == null || snowflakes.Length == 0)
        {
            return null;
        }

        int i = index % snowflakes.Length;
        if (i < 0)
        {
            i += snowflakes.Length;
        }

        return snowflakes[i] != null ? snowflakes[i] : snowflakes[0];
    }

    public static void DressButton(Image image)
    {
        var art = Current;
        if (image == null || art == null || art.menuButton == null)
        {
            return;
        }

        image.sprite = art.menuButton;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 1f;
    }

    public static void DressClose(Image image)
    {
        var art = Current;
        if (image == null || art == null || art.closeButton == null)
        {
            return;
        }

        image.sprite = art.closeButton;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
    }

    public static void DressKnob(Slider slider)
    {
        var art = Current;
        if (slider == null || slider.handleRect == null || art == null || art.sliderKnob == null)
        {
            return;
        }

        var image = slider.handleRect.GetComponent<Image>();
        if (image == null)
        {
            return;
        }

        image.sprite = art.sliderKnob;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        slider.handleRect.sizeDelta = new Vector2(46f, 46f);
    }

    public static void Sprinkle(RectTransform panel, float size = 42f, float inset = 10f)
    {
        var art = Current;
        if (panel == null || art == null || art.Flake(0) == null)
        {
            return;
        }

        Place(panel, art.Flake(0), new Vector2(0f, 1f), new Vector2(inset, -inset), size);
        Place(panel, art.Flake(1), new Vector2(1f, 1f), new Vector2(-inset, -inset), size);
        Place(panel, art.Flake(2), new Vector2(0f, 0f), new Vector2(inset, inset), size);
        Place(panel, art.Flake(3), new Vector2(1f, 0f), new Vector2(-inset, inset), size);
    }

    static void Place(RectTransform panel, Sprite sprite, Vector2 anchor, Vector2 pos, float size)
    {
        if (sprite == null)
        {
            return;
        }

        var rect = UiFactory.Rect(panel, "Flake");
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(size, size);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = true;
        image.raycastTarget = false;
        image.color = new Color(0.96f, 0.94f, 0.9f, 0.95f);
    }
}
