using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Pixel-art import settings + wiring for tile backgrounds and the christmas tree prop.
/// Safe to run repeatedly (Tools / Christmas / Wire Tile Art).
/// </summary>
public static class TileArtWiring
{
    const string SheetPath = "Assets/Art/Tiles/tiles bigjam-Sheet.png";
    const string TreePath = "Assets/Art/Tiles/christmastree.png";
    const string SnowPath = "Assets/Art/Tiles/snow.png";
    const string SnowyRoadPath = "Assets/Art/Tiles/snowy_road.png";
    const string FloorSheet = "Assets/Art/Tiles/floortile.png";
    static readonly string[] FloorTiles =
    {
        "wooden_floor", "wooden_floor_horizontal", "wooden_floor_rise", "wooden_floor_fall"
    };
    const string RoadPath = "Assets/Art/Tiles/road.png";
    const string WallBrickPath = "Assets/Art/Tiles/wall_brick.png";
    const string TileFolder = "Assets/Art/Tiles";
    const string CatalogPath = "Assets/Resources/Carol/ArtCatalog.asset";
    const float TilePpu = 32f;
    const float TreePpu = 241f;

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

        if (!File.Exists(SnowPath) && !File.Exists(TreePath) && !File.Exists(SheetPath) && !File.Exists(FloorSheet))
        {
            return;
        }

        if (!NeedsWire())
        {
            return;
        }

        Wire();
    }

    [MenuItem("Tools/Christmas/Wire Tile Art")]
    public static void WireMenu()
    {
        Wire();
        Debug.Log("Tile art wired (imports, tiles, ArtCatalog).");
    }

    public static void Wire()
    {
        Directory.CreateDirectory(TileFolder);

        ConfigureSingleSprite(SnowPath, TilePpu);
        ConfigureSingleSprite(SnowyRoadPath, TilePpu);
        ConfigureSingleSprite(RoadPath, TilePpu);
        ConfigureSingleSprite(WallBrickPath, TilePpu);
        ConfigureSingleSprite(TreePath, TreePpu);
        ConfigureSheet(SheetPath);
        ConfigureSheet(FloorSheet);

        var snow = LoadSprite(SnowPath);
        var snowyRoad = LoadSprite(SnowyRoadPath);
        var road = LoadSprite(RoadPath);
        var wall = LoadSprite(WallBrickPath);

        EnsureTile("ground", snow, Tile.ColliderType.None);
        EnsureTile("road", road, Tile.ColliderType.None);
        EnsureTile("snowy_road", snowyRoad, Tile.ColliderType.None);
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FloorSheet))
            if (asset is Sprite plank && System.Array.IndexOf(FloorTiles, plank.name) >= 0)
                EnsureTile(plank.name, plank, Tile.ColliderType.None);
        EnsureTile("wall", wall, Tile.ColliderType.Grid);

        ApplyToCatalog(AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath));
        PropArtWiring.ApplyToCatalog(AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath));
        AssetDatabase.SaveAssets();
    }

    public static void ApplyToCatalog(ArtCatalog catalog)
    {
        if (catalog == null)
        {
            return;
        }

        var snow = LoadSprite(SnowPath);
        var tree = LoadSprite(TreePath);

        if (snow != null)
        {
            catalog.floor = snow;
            catalog.crumble = snow;
        }

        if (tree != null)
        {
            catalog.tree = tree;
        }

        EditorUtility.SetDirty(catalog);
    }

    static bool NeedsWire()
    {
        if (BadImport(SnowPath, TilePpu) || BadImport(TreePath, TreePpu))
        {
            return true;
        }

        if (File.Exists(FloorSheet))
        {
            if (BadImport(FloorSheet, TilePpu))
                return true;
            foreach (var name in FloorTiles)
            {
                var tile = AssetDatabase.LoadAssetAtPath<Tile>(TileFolder + "/" + name + ".asset");
                if (tile == null || tile.sprite == null || tile.sprite.name != name
                    || AssetDatabase.GetAssetPath(tile.sprite) != FloorSheet)
                    return true;
            }
        }

        var ground = AssetDatabase.LoadAssetAtPath<Tile>(TileFolder + "/ground.asset");
        if (ground == null || ground.sprite == null)
        {
            return true;
        }

        var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath);
        if (catalog != null && catalog.tree == null && File.Exists(TreePath))
        {
            return true;
        }

        return false;
    }

    static bool BadImport(string path, float expectedPpu)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return true;
        }

        return importer.textureType != TextureImporterType.Sprite
            || importer.filterMode != FilterMode.Point
            || importer.mipmapEnabled
            || !Mathf.Approximately(importer.spritePixelsPerUnit, expectedPpu);
    }

    static void ConfigureSheet(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        // Keep the named slices and their stable sprite IDs from the sheet's .meta.
        ApplyPixelArtImport(importer, TilePpu, SpriteImportMode.Multiple);
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    static void ConfigureSingleSprite(string path, float ppu)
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

        ApplyPixelArtImport(importer, ppu, SpriteImportMode.Single);
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Center;
        settings.spritePivot = new Vector2(0.5f, 0.5f);
        importer.SetTextureSettings(settings);
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();
    }

    static void ApplyPixelArtImport(TextureImporter importer, float ppu, SpriteImportMode mode)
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
        settings.wrapMode = TextureWrapMode.Clamp;
        importer.SetTextureSettings(settings);
        importer.sRGBTexture = true;

        SetUncompressedPlatform(importer, "DefaultTexturePlatform");
        SetUncompressedPlatform(importer, "Standalone");
        SetUncompressedPlatform(importer, "WebGL");
        SetUncompressedPlatform(importer, "Android");
    }

    static void SetUncompressedPlatform(TextureImporter importer, string platform)
    {
        var ps = new TextureImporterPlatformSettings
        {
            name = platform,
            overridden = true,
            maxTextureSize = 2048,
            resizeAlgorithm = TextureResizeAlgorithm.Mitchell,
            format = TextureImporterFormat.RGBA32,
            textureCompression = TextureImporterCompression.Uncompressed,
            compressionQuality = 100,
            crunchedCompression = false
        };
        importer.SetPlatformTextureSettings(ps);
    }

    static Sprite LoadSprite(string path)
    {
        return File.Exists(path) ? AssetDatabase.LoadAssetAtPath<Sprite>(path) : null;
    }

    static Tile EnsureTile(string name, Sprite sprite, Tile.ColliderType colliderType)
    {
        var path = TileFolder + "/" + name + ".asset";
        var tile = AssetDatabase.LoadAssetAtPath<Tile>(path);
        if (tile == null)
        {
            tile = ScriptableObject.CreateInstance<Tile>();
            AssetDatabase.CreateAsset(tile, path);
        }

        if (sprite != null)
        {
            tile.sprite = sprite;
        }

        tile.colliderType = colliderType;
        tile.color = Color.white;
        EditorUtility.SetDirty(tile);
        return tile;
    }
}
