using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class UiArtWiring
{
    const string AssetPath = "Assets/Resources/Carol/UiArt.asset";

    static UiArtWiring()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            Wire(log: false);
        };
    }

    [MenuItem("Tools/Christmas/Wire UI Art")]
    public static void WireMenu()
    {
        Wire(log: true);
    }

    public static void Wire(bool log)
    {
        var art = AssetDatabase.LoadAssetAtPath<UiArt>(AssetPath);
        if (art == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            if (!AssetDatabase.IsValidFolder("Assets/Resources/Carol"))
            {
                AssetDatabase.CreateFolder("Assets/Resources", "Carol");
            }

            art = ScriptableObject.CreateInstance<UiArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }

        art.font = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/Fonts/Pixelmax-Regular SDF.asset");
        art.fontFile = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Pixelmax-Regular.otf");
        art.menuButton = Load("Assets/Art/UI/MenuButton.png");
        art.closeButton = Load("Assets/Art/UI/CloseButton.png");
        art.sliderKnob = Load("Assets/Art/UI/SliderKnob.png");
        art.snowflakes = new[]
        {
            LoadSheet("Assets/Art/UI/SnowFlakes9x9.png", "SnowFlakes9x9_0"),
            LoadSheet("Assets/Art/UI/SnowFlakes9x9.png", "SnowFlakes9x9_1"),
            LoadSheet("Assets/Art/UI/SnowFlakes9x9.png", "SnowFlakes9x9_2"),
            LoadSheet("Assets/Art/UI/SnowFlakes5x5.png", "SnowFlakes5x5_0")
        };

        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
        if (log)
        {
            Debug.Log("UI art wired.");
        }
    }

    static Sprite Load(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static Sprite LoadSheet(string path, string name)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath(path);
        for (int i = 0; i < assets.Length; i++)
        {
            if (assets[i] is Sprite sprite && sprite.name == name)
            {
                return sprite;
            }
        }

        return null;
    }
}
