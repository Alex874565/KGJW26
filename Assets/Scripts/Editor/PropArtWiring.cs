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
    // Single sprites are optional. A manually assigned sheet slice also works.
    const string PropFolder = "Assets/Art/Props/";
    static readonly string[] OptionalProps =
    {
        "snowman", "snowman-built", "carrot", "bed", "fireplace", "fireplace-lit"
    };
    const string MinorPath = "Assets/Art/Props/minorobjects.png";
    const string ShardsPath = "Assets/Art/Props/shards.png";
    const string FireSnowBedPath = "Assets/Art/Props/firesnowbed.png";
    const string ChairTablePath = "Assets/Art/Props/chairtable.png";
    const string TreeLitPath = "Assets/Art/Props/christmas-tree-lit.png";
    const string TreePath = "Assets/Art/Tiles/christmastree.png";
    const string HousesPath = "Assets/Art/Props/houses.png";
    const string HousesLegacyPath = "Assets/Art/Tiles/houses.png";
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

    // houses.png — four fronts in a row: left window, round window, right window, market stall.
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

    // firesnowbed.png — one row: dressed snowman, bare snowman, bed, then the hearths.
    // Gaps in the sheet decide the cell count. The warmest hearth is the lit fireplace.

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

    // shards.png — 64×64: yellow Joy | blue Kindness | red Love.
    const int ShardCell = 64;
    const int ShardCount = 3;
    static readonly string[] ShardNames = { "shard-joy", "shard-kindness", "shard-love" };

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

        if (!File.Exists(MinorPath) && !File.Exists(ShardsPath) && !File.Exists(CharactersPath)
            && !File.Exists(TreeLitPath)
            && !File.Exists(HousesPath) && !File.Exists(HousesLegacyPath) && !File.Exists(InteractivesPath)
            && !File.Exists(FruitSnowPath) && !File.Exists(WhiteMarksPath) && !File.Exists(ExclamationPath)
            && !File.Exists(FireSnowBedPath) && !File.Exists(ChairTablePath))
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

        foreach (var name in OptionalProps)
            ConfigureSingle(PropFolder + name + ".png", PropPpu, SpriteAlignment.Center, Vector2.one * 0.5f);
        ConfigureSingle(TreeLitPath, TreePpu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        ConfigureSingle(TreePath, TreePpu, SpriteAlignment.Center, new Vector2(0.5f, 0.5f));
        SliceSheet(MinorPath, MinorCell, MinorCount, MinorNames, PropPpu, trim: true);
        SliceSheet(ShardsPath, ShardCell, ShardCount, ShardNames, PropPpu, trim: true);
        SliceFireSnowBed();
        SliceSeparated(ChairTablePath, 2, new[] { "table", "chair" }, PropPpu);
        SliceSheet(CharactersPath, 64, 9, CharacterFrameNames(), CharacterPpu, trim: false);
        SliceSeparated(HouseSheet(), HouseCount, HouseNames, HousePpu);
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
        AssignOptionalProps(catalog);
        AssignFireSnowBed(catalog);
        AssignChairTable(catalog);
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
            // Obstacles use the mound with something buried in it, not the plain pile.
            catalog.fallenObstacle = minor[1];
            catalog.fallenPath = minor[0];
            catalog.crate = minor[2];
            catalog.speaker = minor[2];
            catalog.box2 = minor[2];
            catalog.presentBox = minor[3];
            catalog.box1 = minor[4];
            catalog.smallStone = minor[5];
            catalog.stones = minor[6];
            catalog.toy1 = minor[8];
            catalog.ornament = minor[9];
            catalog.toy2 = minor[9];
            catalog.petBowl = minor[10];
            catalog.petBowlFilled = minor[11];
            catalog.bowl = minor[12];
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
            catalog.packet = minor[22];
            catalog.toy3 = minor[22];
        }

        var shards = LoadSliced(ShardsPath);
        if (shards.Count >= ShardCount)
        {
            catalog.shardJoy = shards[0];
            catalog.shardKindness = shards[1];
            catalog.shardLove = shards[2];
        }

        var houses = LoadSliced(HouseSheet());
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

        var bang = LoadFirstSprite(ExclamationPath);
        if (catalog.pastMark == bang)
        {
            catalog.pastMark = null;
        }

        var whiteMarks = LoadSliced(WhiteMarksPath);
        if (whiteMarks.Count >= WhiteMarkCount)
        {
            catalog.futureMark = whiteMarks[0];
            catalog.ping = whiteMarks[1];
        }
        else if (bang != null)
        {
            catalog.futureMark = bang;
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

    static bool AssignOptionalProps(ArtCatalog catalog)
    {
        bool changed = false;
        void Assign(string name, ref Sprite slot)
        {
            var sprite = LoadFirstSprite(PropFolder + name + ".png");
            if (sprite == null || slot != null)
                return;
            slot = sprite;
            changed = true;
        }

        Assign("snowman", ref catalog.snowmanBroken);
        Assign("snowman-built", ref catalog.snowmanBuilt);
        // Always prefer the carrot prop for the snowman nose (overwrite stand-ins).
        var carrot = LoadFirstSprite(PropFolder + "carrot.png");
        if (carrot != null && catalog.nose != carrot)
        {
            catalog.nose = carrot;
            changed = true;
        }
        Assign("bed", ref catalog.bed);
        Assign("fireplace", ref catalog.fireplace);
        Assign("fireplace-lit", ref catalog.fireplaceLit);
        return changed;
    }

    static void AssignFireSnowBed(ArtCatalog catalog)
    {
        var sheet = LoadSliced(FireSnowBedPath);
        Sprite Named(string name)
        {
            for (int i = 0; i < sheet.Count; i++)
            {
                if (sheet[i].name == name)
                {
                    return sheet[i];
                }
            }

            return null;
        }

        var built = Named("snowman-built");
        var bare = Named("snowman");
        var bed = Named("bed");
        var cold = Named("fireplace");
        var lit = Named("fireplace-lit");
        if (built == null || bare == null || bed == null || lit == null)
        {
            return;
        }

        // Sheet wins over the snow-mound stand-ins and the single-file fallbacks.
        catalog.snowmanBuilt = built;
        catalog.snowmanBroken = bare;
        catalog.bed = bed;
        catalog.fireplaceLit = lit;
        if (cold != null)
        {
            catalog.fireplace = cold;
        }
    }

    static void AssignChairTable(ArtCatalog catalog)
    {
        var sheet = LoadSliced(ChairTablePath);
        Sprite Named(string name)
        {
            for (int i = 0; i < sheet.Count; i++)
            {
                if (sheet[i].name == name)
                    return sheet[i];
            }

            return null;
        }

        var table = Named("table");
        var chair = Named("chair");
        if (table == null || chair == null)
            return;
        catalog.table = table;
        catalog.chair = chair;
    }

    static bool NeedsWire()
    {
        var catalog = AssetDatabase.LoadAssetAtPath<ArtCatalog>(CatalogPath);
        if (catalog == null)
        {
            return false;
        }

        foreach (var name in OptionalProps)
        {
            string path = PropFolder + name + ".png";
            if (File.Exists(path) && AssetImporter.GetAtPath(path) is TextureImporter importer
                && (importer.textureType != TextureImporterType.Sprite || importer.filterMode != FilterMode.Point
                    || importer.spriteImportMode != SpriteImportMode.Single))
                return true;
        }
        if (AssignOptionalProps(catalog))
            return true;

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
            && (catalog.petBowl == null || catalog.ornament == null || catalog.bowl == null || catalog.smallStone == null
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

        if (File.Exists(HouseSheet())
            && (catalog.house == null || catalog.building1 == null || catalog.building2 == null
                || catalog.tableCloth == null || BadMultiple(HouseSheet(), HouseCount)))
        {
            return true;
        }

        if (File.Exists(InteractivesPath)
            && (catalog.pastMark == null || catalog.pastMark == LoadFirstSprite(ExclamationPath) || catalog.ping == null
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

        if (File.Exists(FireSnowBedPath)
            && (catalog.bed == null || catalog.fireplace == null || catalog.fireplaceLit == null
                || catalog.snowmanBroken == null || catalog.snowmanBuilt == null
                || catalog.fireplace == catalog.fireplaceLit
                || MissingSprite(FireSnowBedPath, "snowman-built")
                || MissingSprite(FireSnowBedPath, "snowman")
                || MissingSprite(FireSnowBedPath, "bed")
                || MissingSprite(FireSnowBedPath, "fireplace")
                || MissingSprite(FireSnowBedPath, "fireplace-lit")))
        {
            return true;
        }

        if (File.Exists(ChairTablePath)
            && (catalog.table == null || catalog.chair == null
                || MissingSprite(ChairTablePath, "table")
                || MissingSprite(ChairTablePath, "chair")))
        {
            return true;
        }

        if (File.Exists(ShardsPath)
            && (catalog.shardJoy == null || catalog.shardKindness == null || catalog.shardLove == null
                || BadMultiple(ShardsPath, ShardCount)
                || MissingSprite(ShardsPath, "shard-joy")
                || MissingSprite(ShardsPath, "shard-kindness")
                || MissingSprite(ShardsPath, "shard-love")))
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

    static string HouseSheet()
    {
        return File.Exists(HousesPath) ? HousesPath : HousesLegacyPath;
    }

    static bool MissingSprite(string path, string name)
    {
        var sprites = LoadSliced(path);
        for (int i = 0; i < sprites.Count; i++)
        {
            if (sprites[i].name == name)
            {
                return false;
            }
        }

        return true;
    }

    static void SliceFireSnowBed()
    {
        if (!File.Exists(FireSnowBedPath) || !TryLoadSheet(FireSnowBedPath, out var pixels, out int width, out int height))
        {
            return;
        }

        int count = ChooseRowCount(pixels, width, height, new[] { 5, 6 });
        if (count < 5)
        {
            count = width % 6 == 0 ? 6 : 5;
        }

        var rects = CutRow(pixels, width, height, count);
        if (rects == null)
        {
            Debug.LogWarning("firesnowbed.png could not be split into snowman, bed and hearth cells.");
            return;
        }

        ApplySlices(FireSnowBedPath, rects, NameFireSnowBed(pixels, width, rects), PropPpu, width, height);
    }

    public static void SliceRow(string path, int count, string[] names, float ppu)
    {
        SliceSeparated(path, count, names, ppu);
    }

    static void SliceSeparated(string path, int count, string[] names, float ppu)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || names == null || names.Length != count
            || !TryLoadSheet(path, out var pixels, out int width, out int height))
        {
            return;
        }

        var rects = CutRow(pixels, width, height, count);
        if (rects == null)
        {
            Debug.LogWarning("Could not split " + path + " into " + count + " sprites.");
            return;
        }

        ApplySlices(path, rects, names, ppu, width, height);
    }

    struct RowGap
    {
        public int start;
        public int len;
    }

    static bool TryLoadSheet(string path, out Color32[] pixels, out int width, out int height)
    {
        pixels = null;
        width = 0;
        height = 0;
        var sheet = new Texture2D(2, 2);
        try
        {
            if (!sheet.LoadImage(File.ReadAllBytes(path)))
            {
                return false;
            }

            width = sheet.width;
            height = sheet.height;
            pixels = sheet.GetPixels32();
            return true;
        }
        finally
        {
            Object.DestroyImmediate(sheet);
        }
    }

    static int ChooseRowCount(Color32[] pixels, int width, int height, int[] candidates)
    {
        var opaque = OpaqueColumns(pixels, width, height);
        var gaps = InteriorGaps(opaque);
        int best = 0;
        float bestScore = 0f;
        for (int i = 0; i < candidates.Length; i++)
        {
            float score = RowScore(gaps, width, candidates[i]);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidates[i];
            }
        }

        return best;
    }

    static float RowScore(List<RowGap> gaps, int width, int count)
    {
        if (count < 2 || !WidestGaps(gaps, count - 1, out var seps) || seps[0].len < 2)
        {
            return 0f;
        }

        int minGap = seps[0].len;
        for (int i = 1; i < seps.Length; i++)
        {
            minGap = Mathf.Min(minGap, seps[i].len);
        }

        return minGap * 10f + Uniformity(seps, width) * 50f;
    }

    static bool WidestGaps(List<RowGap> gaps, int take, out RowGap[] seps)
    {
        seps = null;
        if (take < 1 || gaps.Count < take)
        {
            return false;
        }

        var ranked = new RowGap[gaps.Count];
        for (int i = 0; i < gaps.Count; i++)
        {
            ranked[i] = gaps[i];
        }

        System.Array.Sort(ranked, (a, b) => b.len.CompareTo(a.len));
        seps = new RowGap[take];
        for (int i = 0; i < take; i++)
        {
            seps[i] = ranked[i];
        }

        System.Array.Sort(seps, (a, b) => a.start.CompareTo(b.start));
        for (int i = 0; i < seps.Length; i++)
        {
            if (seps[i].len < 2)
            {
                return false;
            }
        }

        return true;
    }

    static float Uniformity(RowGap[] seps, int width)
    {
        int minW = int.MaxValue;
        int maxW = 1;
        int left = 0;
        for (int i = 0; i <= seps.Length; i++)
        {
            int right = i < seps.Length ? seps[i].start : width;
            int span = Mathf.Max(1, right - left);
            minW = Mathf.Min(minW, span);
            maxW = Mathf.Max(maxW, span);
            if (i < seps.Length)
            {
                left = seps[i].start + seps[i].len;
            }
        }

        return (float)minW / maxW;
    }

    static Rect[] CutRow(Color32[] pixels, int width, int height, int count)
    {
        if (count < 1 || width < count)
        {
            return null;
        }

        var gaps = InteriorGaps(OpaqueColumns(pixels, width, height));
        var rects = new Rect[count];
        if (WidestGaps(gaps, count - 1, out var seps))
        {
            int left = 0;
            for (int i = 0; i < count; i++)
            {
                int right = i < seps.Length ? seps[i].start : width;
                rects[i] = TrimRect(pixels, width, height, left, right);
                if (i < seps.Length)
                {
                    left = seps[i].start + seps[i].len;
                }
            }

            return rects;
        }

        int cell = width / count;
        if (cell < 1)
        {
            return null;
        }

        for (int i = 0; i < count; i++)
        {
            int x0 = i * cell;
            int x1 = i == count - 1 ? width : x0 + cell;
            rects[i] = TrimRect(pixels, width, height, x0, x1);
        }

        return rects;
    }

    static bool[] OpaqueColumns(Color32[] pixels, int width, int height)
    {
        var opaque = new bool[width];
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                if (pixels[y * width + x].a != 0)
                {
                    opaque[x] = true;
                    break;
                }
            }
        }

        return opaque;
    }

    static List<RowGap> InteriorGaps(bool[] opaque)
    {
        var gaps = new List<RowGap>();
        int x = 0;
        while (x < opaque.Length)
        {
            if (opaque[x])
            {
                x++;
                continue;
            }

            int start = x;
            while (x < opaque.Length && !opaque[x])
            {
                x++;
            }

            if (start > 0 && x < opaque.Length)
            {
                gaps.Add(new RowGap { start = start, len = x - start });
            }
        }

        return gaps;
    }

    static Rect TrimRect(Color32[] pixels, int sheetW, int sheetH, int x0, int x1)
    {
        int left = x1;
        int right = x0;
        int bottom = sheetH;
        int top = 0;
        for (int y = 0; y < sheetH; y++)
        {
            int row = y * sheetW;
            for (int x = x0; x < x1; x++)
            {
                if (pixels[row + x].a == 0)
                {
                    continue;
                }

                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x + 1);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y + 1);
            }
        }

        return right > left
            ? new Rect(left, bottom, right - left, top - bottom)
            : new Rect(x0, 0, Mathf.Max(1, x1 - x0), sheetH);
    }

    static string[] NameFireSnowBed(Color32[] pixels, int sheetW, Rect[] rects)
    {
        var names = new string[rects.Length];
        string[] head = { "snowman-built", "snowman", "bed" };
        for (int i = 0; i < rects.Length && i < head.Length; i++)
        {
            names[i] = head[i];
        }

        int warmest = -1;
        int coldest = -1;
        int hi = -1;
        int lo = int.MaxValue;
        for (int i = 3; i < rects.Length; i++)
        {
            int warm = WarmCount(pixels, sheetW, rects[i]);
            names[i] = "fireplace-ember";
            if (warmest < 0 || warm > hi)
            {
                hi = warm;
                warmest = i;
            }

            if (coldest < 0 || warm < lo)
            {
                lo = warm;
                coldest = i;
            }
        }

        if (warmest >= 0)
        {
            names[warmest] = "fireplace-lit";
        }

        if (coldest >= 0 && coldest != warmest)
        {
            names[coldest] = "fireplace";
        }
        else if (warmest >= 0 && rects.Length > warmest + 1)
        {
            names[warmest + 1] = "fireplace";
        }
        else if (warmest > 3)
        {
            names[warmest - 1] = "fireplace";
        }

        return names;
    }

    static int WarmCount(Color32[] pixels, int sheetW, Rect rect)
    {
        int x0 = Mathf.RoundToInt(rect.x);
        int y0 = Mathf.RoundToInt(rect.y);
        int x1 = Mathf.RoundToInt(rect.xMax);
        int y1 = Mathf.RoundToInt(rect.yMax);
        int count = 0;
        for (int y = y0; y < y1; y++)
        {
            int row = y * sheetW;
            for (int x = x0; x < x1; x++)
            {
                var p = pixels[row + x];
                if (p.a > 16 && p.r > 150 && p.r > p.b + 40 && p.g > 40)
                {
                    count++;
                }
            }
        }

        return count;
    }

    static void ApplySlices(string path, Rect[] rects, string[] names, float ppu, int width, int height)
    {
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

        int maxSize = 2048;
        int need = Mathf.Max(width, height);
        while (maxSize < need && maxSize < 8192)
        {
            maxSize *= 2;
        }

        ApplyPixelArt(importer, ppu, SpriteImportMode.Multiple, maxSize);
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var existing = provider.GetSpriteRects();
        var slices = new SpriteRect[rects.Length];
        var ids = new SpriteNameFileIdPair[rects.Length];
        for (int i = 0; i < rects.Length; i++)
        {
            string name = names[i];
            var slice = System.Array.Find(existing, s => s.name == name)
                ?? new SpriteRect { name = name, spriteID = GUID.Generate() };
            slice.name = name;
            slice.rect = rects[i];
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

    static void ApplyPixelArt(TextureImporter importer, float ppu, SpriteImportMode mode, int maxSize = 2048)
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
        importer.maxTextureSize = maxSize;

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

        SetPlatform(importer, "DefaultTexturePlatform", maxSize);
        SetPlatform(importer, "Standalone", maxSize);
        SetPlatform(importer, "WebGL", maxSize);
    }

    static void SetPlatform(TextureImporter importer, string platform, int maxSize)
    {
        var ps = new TextureImporterPlatformSettings
        {
            name = platform,
            overridden = true,
            maxTextureSize = maxSize,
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
