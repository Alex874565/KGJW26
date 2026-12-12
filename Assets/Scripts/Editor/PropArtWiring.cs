using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Imports and wires prop / character / UI art under Assets/Art into ArtCatalog.
/// Safe to run repeatedly (Tools / Christmas / Wire Prop Art).
/// </summary>
public static class PropArtWiring
{
    const string CatalogPath = "Assets/Resources/Carol/ArtCatalog.asset";
    const string MinorPath = "Assets/Art/Props/minorobjects.png";
    const string TreeLitPath = "Assets/Art/Props/christmas-tree-lit.png";
    const string TreePath = "Assets/Art/Tiles/christmastree.png";
    const string HousesPath = "Assets/Art/Tiles/houses.png";
    const string InteractivesPath = "Assets/Art/Tiles/interactives.png";
    const string FruitSnowPath = "Assets/Art/Tiles/fruitsnow.png";
    const string FencePath = "Assets/Art/Tiles/fence.png";
    const string ExclamationPath = "Assets/Art/Props/exclamation-mark.png";
    const string WhiteMarksPath = "Assets/Art/VFX/whitewhites.png";
    const string CandyCrossPath = "Assets/Art/UI/CloseButton.png";
    const string CharactersPath = "Assets/Art/Characters/fleeing-sprites-wip.png";
    const string UiFolder = "Assets/Art/UI";
    const float PropPpu = 64f;
    const float CharacterPpu = 52f; // Present's idle wings span one cell.
    const float TreePpu = 241f;
    const float FruitTreePpu = 200f;
    const float HousePpu = 120f; // ~3–4 tiles wide after trim
    const float MarkPpu = 64f;
    const float VfxMarkPpu = 64f;
    const float UiPpu = 100f;

    // whitewhites.png — 64×64: white bang | down arrow (tint in-game).
    const int WhiteMarkCell = 64;
    const int WhiteMarkCount = 2;
    static readonly string[] WhiteMarkNames = { "white-bang", "ping-arrow" };

    // fruitsnow.png — snowy tree | apple tree (~482×588).
    const int FruitCellW = 482;
    const int FruitCellH = 588;
    const int FruitCount = 2;
    static readonly string[] FruitNames = { "tree-snowy", "tree-apple" };
    const int FenceCell = 64;
    const int FenceCount = 3;
    static readonly string[] FenceNames = { "fence-ew", "fence-ns", "fence-post" };

    // houses.png — four buildings in a row (~498×487 cells).
    const int HouseCellW = 498;
    const int HouseCellH = 487;
    const int HouseCount = 4;
    static readonly string[] HouseNames =
    {
        "house-window-left",
        "house-round-window",
        "house-window-right",
        "market-stall"
    };

    // interactives.png — 64×64: Past clock, ping bang.
    const int InteractiveCell = 64;
    const int InteractiveCount = 2;
    static readonly string[] InteractiveNames = { "past-clock", "ping-bang" };

    // minorobjects.png — 23 cells of 64×64, left → right.
    const int MinorCell = 64;
    const int MinorCount = 23;

    static readonly string[] MinorNames =
    {
        "snow-mound",
        "snow-mound-shovel",
        "crate",
        "gift-yellow",
        "gift-red",
        "rock-small",
        "rock-medium",
        "rock-large",
        "teddy",
        "ornament",
        "pet-bowl",
        "pet-bowl-filled",
        "bowl-empty",
        "bowl-filled",
        "shovel",
        "scarf",
        "hat",
        "stocking",
        "wreath",
        "cat-grey",
        "cat-orange",
        "pet-food",
        "packet"
    };

    [InitializeOnLoadMethod]
    static void AutoWire()
    {
        EditorApplication.delayCall += TryAutoWire;
    }

    static void TryAutoWire()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryAutoWire;
            return;
        }

        if (!File.Exists(MinorPath) && !File.Exists(CharactersPath) && !File.Exists(TreeLitPath)
            && !File.Exists(HousesPath) && !File.Exists(InteractivesPath) && !File.Exists(FruitSnowPath)
            && !File.Exists(WhiteMarksPath) && !File.Exists(ExclamationPath))
        {
            return;
        }

        if (!NeedsWire())
        {
            return;
        }

        Wire();
    }

    [MenuItem("Tools/Christmas/Wire Prop Art")]
    public static void WireMenu()
    {
        Wire();
        Debug.Log("Prop / character / UI art wired into ArtCatalog.");
    }

    public static void Wire()
    {
        Directory.CreateDirectory("Assets/Art/Props");
        Directory.CreateDirectory("Assets/Art/Characters");
        Directory.CreateDirectory(UiFolder);

        ConfigureSingle(TreeLitPath, TreePpu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        ConfigureSingle(TreePath, TreePpu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        SliceSheet(MinorPath, MinorCell, MinorCount, MinorNames, PropPpu, trim: true);
        SliceSheet(CharactersPath, 64, 9, CharacterFrameNames(), CharacterPpu, trim: false);
        SliceSheet(HousesPath, HouseCellW, HouseCellH, HouseCount, HouseNames, HousePpu, trim: true);
        SliceSheet(InteractivesPath, InteractiveCell, InteractiveCount, InteractiveNames, MarkPpu, trim: true);
        SliceSheet(FruitSnowPath, FruitCellW, FruitCellH, FruitCount, FruitNames, FruitTreePpu, trim: true);
        SliceSheet(FencePath, FenceCell, FenceCount, FenceNames, PropPpu, trim: false);
        SliceSheet(WhiteMarksPath, WhiteMarkCell, WhiteMarkCount, WhiteMarkNames, VfxMarkPpu, trim: true);
        ConfigureSingle(ExclamationPath, MarkPpu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        ConfigureUiFolder();

        ApplyToCatalog(AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath));
        AssetDatabase.SaveAssets();
    }

    public static void ApplyToCatalog(ArtCatalog catalog)
    {
        if (catalog == null)
        {
            return;
        }

        var minor = LoadSliced(MinorPath);
        var chars = LoadSliced(CharactersPath);
        var treeLit = LoadFirstSprite(TreeLitPath);
        var tree = LoadFirstSprite(TreePath);

        if (tree != null)
        {
            catalog.tree = tree;
        }

        if (treeLit != null)
        {
            catalog.treeLit = treeLit;
        }

        // Fleeing sheet: Present (0-2), Past (3-5), Future (6-8) — idle = first frame.
        if (chars.Count >= 9)
        {
            catalog.present = chars[0];
            catalog.past = chars[3];
            catalog.future = chars[6];
            catalog.presentFrames = new[] { chars[0], chars[1], chars[2] };
            catalog.pastFrames = new[] { chars[3], chars[4], chars[5] };
            catalog.futureFrames = new[] { chars[6], chars[7], chars[8] };
        }

        if (minor.Count >= MinorCount)
        {
            // Indices match MinorNames / minorobjects.png left → right.
            catalog.snowMound = minor[0];
            catalog.snowmanBroken = minor[0];
            catalog.snowmanBuilt = minor[1];
            catalog.crate = minor[2];
            catalog.box2 = minor[2];
            catalog.speaker = minor[2];
            catalog.presentBox = minor[3];
            catalog.box1 = minor[4];
            catalog.stones = minor[6];
            catalog.toy1 = minor[8];
            catalog.christmasLights = minor[9];
            catalog.toy2 = minor[9];
            catalog.petBowl = minor[10];
            catalog.petBowlFilled = minor[11];
            catalog.feast = minor[13];
            catalog.shovel = minor[14];
            catalog.interactable = minor[14];
            catalog.scarf = minor[15];
            catalog.hat = minor[16];
            catalog.stocking = minor[17];
            catalog.wreath = minor[18];
            catalog.npcMale = minor[19];
            catalog.npcFemale = minor[20];
            catalog.petFood = minor[21];
            catalog.carrotBox = minor[21];
            catalog.packet = minor[22];
            catalog.toy3 = minor[22];
        }

        var houses = LoadSliced(HousesPath);
        if (houses.Count >= HouseCount)
        {
            catalog.house = houses[0];
            catalog.building2 = houses[1];
            catalog.building1 = houses[2];
            catalog.tableCloth = houses[3];
        }

        var canes = LoadFirstSprite(CandyCrossPath);
        if (canes != null)
        {
            catalog.candyCross = canes;
        }

        var marks = LoadSliced(InteractivesPath);
        if (marks.Count >= InteractiveCount)
        {
            catalog.pastMark = marks[0];
            // Prefer the VFX arrow below when present.
            if (catalog.ping == null)
            {
                catalog.ping = marks[1];
            }
        }

        var whiteMarks = LoadSliced(WhiteMarksPath);
        if (whiteMarks.Count >= WhiteMarkCount)
        {
            catalog.futureMark = whiteMarks[0];
            catalog.ping = whiteMarks[1];
        }
        else
        {
            var bang = LoadFirstSprite(ExclamationPath);
            if (bang != null)
            {
                catalog.futureMark = bang;
            }
        }

        var fences = LoadSliced(FencePath);
        if (fences.Count >= FenceCount)
        {
            catalog.fence = fences[0];
            catalog.fenceNorthSouth = fences[1];
            catalog.fenceCorner = fences[2];
        }

        var fruit = LoadSliced(FruitSnowPath);
        if (fruit.Count >= FruitCount)
        {
            catalog.treeSnowy = fruit[0];
            catalog.treeApple = fruit[1];
        }

        EditorUtility.SetDirty(catalog);
    }

    static bool NeedsWire()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath);
        if (catalog == null)
        {
            return false;
        }

        if (File.Exists(CharactersPath)
            && (catalog.present == null
                || catalog.presentFrames == null
                || catalog.presentFrames.Length < 3
                || catalog.pastFrames == null
                || catalog.pastFrames.Length < 3
                || catalog.futureFrames == null
                || catalog.futureFrames.Length < 3))
        {
            return true;
        }

        if (File.Exists(MinorPath)
            && (catalog.petBowl == null
                || catalog.shovel == null
                || catalog.snowMound == null
                || catalog.interactable != catalog.shovel))
        {
            return true;
        }

        if (File.Exists(TreeLitPath) && catalog.treeLit == null)
        {
            return true;
        }

        if (File.Exists(HousesPath)
            && (catalog.house == null || catalog.building1 == null || catalog.building2 == null
                || catalog.tableCloth == null || BadMultiple(HousesPath, HouseCount)))
        {
            return true;
        }

        if (File.Exists(InteractivesPath)
            && (catalog.pastMark == null || catalog.ping == null
                || BadMultiple(InteractivesPath, InteractiveCount)))
        {
            return true;
        }

        if (File.Exists(FencePath) && (catalog.fenceNorthSouth == null || catalog.fenceCorner == null
            || BadMultiple(FencePath, FenceCount)))
        {
            return true;
        }

        if (File.Exists(FruitSnowPath)
            && (catalog.treeSnowy == null || catalog.treeApple == null
                || BadMultiple(FruitSnowPath, FruitCount)))
        {
            return true;
        }

        if (File.Exists(WhiteMarksPath)
            && (catalog.futureMark == null || catalog.ping == null
                || BadMultiple(WhiteMarksPath, WhiteMarkCount)))
        {
            return true;
        }

        if (File.Exists(MinorPath) && BadMultiple(MinorPath, MinorCount))
        {
            return true;
        }

        return false;
    }

    static bool BadMultiple(string path, int expected)
    {
        var sprites = LoadSliced(path);
        return sprites.Count < expected;
    }

    static string[] CharacterFrameNames()
    {
        var names = new string[9];
        string[] roles = { "present", "past", "future" };
        for (int r = 0; r < 3; r++)
        {
            for (int f = 0; f < 3; f++)
            {
                names[r * 3 + f] = roles[r] + "-flee-" + f;
            }
        }

        return names;
    }

    static void ConfigureUiFolder()
    {
        if (!Directory.Exists(UiFolder))
        {
            return;
        }

        foreach (var file in Directory.GetFiles(UiFolder, "*.png"))
        {
            var path = file.Replace('\\', '/');
            var idx = path.IndexOf("Assets/");
            if (idx >= 0)
            {
                path = path.Substring(idx);
            }

            float ppu = path.Contains("SnowFlakes") ? 16f : UiPpu;
            ConfigureSingle(path, ppu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        }
    }

    static void ConfigureSingle(string path, float ppu, SpriteAlignment align, Vector2 pivot)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(path);
            importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }
        }

        ApplyPixelArt(importer, ppu, SpriteImportMode.Single);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)align;
        settings.spritePivot = pivot;
        importer.SetTextureSettings(settings);
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    static void SliceSheet(string path, int cell, int count, string[] names, float ppu, bool trim)
    {
        SliceSheet(path, cell, cell, count, names, ppu, trim);
    }

    static void SliceSheet(string path, int cellW, int cellH, int count, string[] names, float ppu, bool trim)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            AssetDatabase.ImportAsset(path);
            importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                return;
            }
        }

        ApplyPixelArt(importer, ppu, SpriteImportMode.Multiple);
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var existing = provider.GetSpriteRects();
        var slices = new SpriteRect[count];
        var ids = new SpriteNameFileIdPair[count];
        // Only independent props are trimmed. Animation frames must keep a shared pivot.
        var bounds = trim ? PropBounds(path, cellW, cellH, count) : null;
        for (int i = 0; i < count; i++)
        {
            string name = names[i];
            var slice = System.Array.Find(existing, s => s.name == name)
                ?? new SpriteRect { name = name, spriteID = GUID.Generate() };
            slice.rect = trim ? bounds[i] : new Rect(i * cellW, 0, cellW, cellH);
            slice.alignment = SpriteAlignment.Center;
            slice.pivot = new Vector2(0.5f, 0.5f);
            slices[i] = slice;
            ids[i] = new SpriteNameFileIdPair(name, slice.spriteID);
        }

        provider.SetSpriteRects(slices);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(ids);
        provider.Apply();
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    static Rect[] PropBounds(string path, int cellW, int cellH, int count)
    {
        // Read the original PNG once in the editor. Runtime textures stay non-readable.
        var sheet = new Texture2D(2, 2);
        try
        {
            if (!sheet.LoadImage(File.ReadAllBytes(path))
                || sheet.width < count * cellW || sheet.height < cellH)
            {
                throw new InvalidDataException("Invalid prop sheet dimensions for " + path);
            }

            var pixels = sheet.GetPixels32();
            var rects = new Rect[count];
            for (int i = 0; i < count; i++)
            {
                int left = cellW, bottom = cellH, right = 0, top = 0;
                for (int y = 0; y < cellH; y++)
                {
                    for (int x = 0; x < cellW; x++)
                    {
                        if (pixels[y * sheet.width + i * cellW + x].a == 0)
                        {
                            continue;
                        }

                        left = Mathf.Min(left, x);
                        bottom = Mathf.Min(bottom, y);
                        right = Mathf.Max(right, x + 1);
                        top = Mathf.Max(top, y + 1);
                    }
                }

                rects[i] = right > left
                    ? new Rect(i * cellW + left, bottom, right - left, top - bottom)
                    : new Rect(i * cellW, 0, cellW, cellH);
            }

            return rects;
        }
        finally
        {
            Object.DestroyImmediate(sheet);
        }
    }

    static void ApplyPixelArt(TextureImporter importer, float ppu, SpriteImportMode mode)
    {
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = mode;
        importer.spritePixelsPerUnit = ppu;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.sRGBTexture = true;
        importer.maxTextureSize = 2048;

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.textureType = TextureImporterType.Sprite;
        settings.spriteMode = (int)mode;
        settings.spritePixelsPerUnit = ppu;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        settings.spriteExtrude = 1;
        settings.spriteGenerateFallbackPhysicsShape = false;
        settings.alphaIsTransparency = true;
        settings.mipmapEnabled = false;
        settings.filterMode = FilterMode.Point;
        importer.SetTextureSettings(settings);

        SetPlatform(importer, "DefaultTexturePlatform");
        SetPlatform(importer, "Standalone");
        SetPlatform(importer, "WebGL");
    }

    static void SetPlatform(TextureImporter importer, string platform)
    {
        var ps = new TextureImporterPlatformSettings
        {
            name = platform,
            overridden = true,
            maxTextureSize = 2048,
            format = TextureImporterFormat.RGBA32,
            textureCompression = TextureImporterCompression.Uncompressed,
            compressionQuality = 100
        };
        importer.SetPlatformTextureSettings(ps);
    }

    static List<Sprite> LoadSliced(string path)
    {
        var list = new List<Sprite>();
        if (!File.Exists(path))
        {
            return list;
        }

        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (asset is Sprite sprite)
            {
                list.Add(sprite);
            }
        }

        list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        // Named slices sort alphabetically — re-order by rect.x when possible.
        list.Sort((a, b) => a.rect.x.CompareTo(b.rect.x));
        return list;
    }

    static Sprite LoadFirstSprite(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
