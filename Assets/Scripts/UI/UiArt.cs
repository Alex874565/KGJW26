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

    [Tooltip("Pixelmax Regular — default UI font.")]
    public TMP_FontAsset font;
    public Font fontFile;
    public Sprite menuButton;
    public Sprite closeButton;
    public Sprite sliderKnob;
    [Tooltip("Main-menu panel / card frame (Art/UI/Container.png).")]
    public Sprite container;
    [Tooltip("Title-screen parallax back layer.")]
    public Sprite titleBack;
    [Tooltip("Title-screen parallax middle layer.")]
    public Sprite titleMiddle;
    [Tooltip("Title-screen parallax front layer.")]
    public Sprite titleFront;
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

    public static TMP_FontAsset RegularFont => Current != null ? Current.font : null;

    /// <summary>Force Pixelmax Regular on every TMP under root (never Outline).</summary>
    public static void ApplyRegularFonts(Transform root)
    {
        if (root == null)
            return;

        var regular = RegularFont;
        if (regular == null)
            return;

        var texts = root.GetComponentsInChildren<TMP_Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            if (texts[i] == null)
                continue;
            texts[i].font = regular;
            if (regular.material != null)
                texts[i].fontSharedMaterial = regular.material;
        }

        var inputs = root.GetComponentsInChildren<TMP_InputField>(true);
        for (int i = 0; i < inputs.Length; i++)
        {
            if (inputs[i] != null)
                inputs[i].fontAsset = regular;
        }
    }

    public static void DressButton(Image image)
    {
        var art = Current;
        if (image == null || art == null || art.menuButton == null)
        {
            return;
        }

        // Match MainMenu: Simple draw of the bulb sprite (never 9-slice — that warps the oval).
        image.sprite = art.menuButton;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 1f;
    }

    /// <summary>Main-menu Container frame on any panel / card Image.</summary>
    public static void DressContainer(Image image)
    {
        if (image == null)
            return;

        var sprite = ContainerSprite();
        if (sprite == null)
            return;

        image.sprite = sprite;
        image.type = Image.Type.Sliced;
        image.color = Color.white;
        image.pixelsPerUnitMultiplier = 1f;
    }

    static Sprite ContainerSprite()
    {
        var art = Current;
        if (art != null && art.container != null)
            return art.container;
        return Resources.Load<Sprite>("Carol/UI/Container");
    }

    static Sprite TitleLayer(string fieldFallback, string resourceName)
    {
        var art = Current;
        if (art != null)
        {
            if (fieldFallback == "back" && art.titleBack != null) return art.titleBack;
            if (fieldFallback == "middle" && art.titleMiddle != null) return art.titleMiddle;
            if (fieldFallback == "front" && art.titleFront != null) return art.titleFront;
        }

        return Resources.Load<Sprite>("Carol/UI/" + resourceName);
    }

    /// <summary>Full-screen title parallax (Back / Middle / Front) under menu content.</summary>
    public static MenuParallax BuildTitleParallax(Transform parent)
    {
        if (parent == null)
            return null;

        var back = TitleLayer("back", "TitleBack");
        var middle = TitleLayer("middle", "TitleMiddle");
        var front = TitleLayer("front", "TitleFront");
        if (back == null && middle == null && front == null)
        {
            Debug.LogWarning("UiArt: title parallax sprites missing (Carol/UI/Title*).");
            return null;
        }

        var existing = parent.Find("TitleParallax");
        if (existing != null)
            Object.DestroyImmediate(existing.gameObject);

        var root = Rect(parent, "TitleParallax");
        root.SetAsFirstSibling();
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        root.pivot = new Vector2(0.5f, 0.5f);

        // Slightly oversized so parallax motion never shows empty edges.
        var layers = new System.Collections.Generic.List<(RectTransform rect, float strength)>(3);
        if (back != null)
            layers.Add((MakeParallaxLayer(root, "Back", back), 5f));
        if (middle != null)
            layers.Add((MakeParallaxLayer(root, "Middle", middle), 10f));
        if (front != null)
            layers.Add((MakeParallaxLayer(root, "Front", front), 15f));

        var parallax = root.gameObject.AddComponent<MenuParallax>();
        parallax.Bind(layers.ToArray());
        return parallax;
    }

    static RectTransform MakeParallaxLayer(Transform parent, string name, Sprite sprite)
    {
        var rect = Rect(parent, name);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(-40f, -40f);
        rect.offsetMax = new Vector2(40f, 40f);
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.preserveAspect = false;
        image.raycastTarget = false;
        image.color = Color.white;
        return rect;
    }

    static RectTransform Rect(Transform parent, string name)
    {
        return UiFactory.Rect(parent, name);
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
