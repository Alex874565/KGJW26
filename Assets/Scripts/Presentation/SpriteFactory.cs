using System.Collections.Generic;
using UnityEngine;

public static class SpriteFactory
{
    static readonly Dictionary<int, Sprite> cache = new Dictionary<int, Sprite>();
    static Sprite white;

    public static Sprite White()
    {
        if (white == null)
        {
            white = Make(Color.white);
        }

        return white;
    }

    public static Sprite Resolve(Sprite assigned, Color tint)
    {
        return assigned != null ? assigned : White();
    }

    /// <summary>Colored, labeled stand-in used until real art is assigned.</summary>
    public static Sprite Placeholder(PieceKind kind)
    {
        int key = (int)kind;
        if (placeholders.TryGetValue(key, out var existing))
        {
            return existing;
        }

        const int size = 40;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        var fill = PlaceholderColor(kind);
        var ink = Luma(fill) > 0.62f ? new Color(0.12f, 0.1f, 0.12f, 1f) : Color.white;
        var edge = fill * 0.55f;
        edge.a = 1f;
        for (int i = 0; i < pixels.Length; i++)
        {
            int x = i % size;
            int y = i / size;
            bool border = x < 2 || y < 2 || x >= size - 2 || y >= size - 2;
            pixels[i] = border ? edge : fill;
        }

        string word = PlaceholderWord(kind);
        int scale = 2;
        int glyphW = 3 * scale;
        int gap = scale;
        int textW = word.Length * glyphW + Mathf.Max(0, word.Length - 1) * gap;
        int textH = 5 * scale;
        int originX = (size - textW) / 2;
        int originY = (size - textH) / 2;
        for (int c = 0; c < word.Length; c++)
        {
            DrawGlyph(pixels, size, word[c], originX + c * (glyphW + gap), originY, scale, ink);
        }

        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        sprite.name = "Placeholder " + word;
        placeholders[key] = sprite;
        return sprite;
    }

    static readonly Dictionary<int, Sprite> placeholders = new Dictionary<int, Sprite>();

    public static string PlaceholderWord(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Wall: return "WALL";
            case PieceKind.Entrance: return "IN";
            case PieceKind.FallenObstacle: return "BEAM";
            case PieceKind.FallenPath: return "HOLE";
            case PieceKind.FutureFall: return "FALL";
            case PieceKind.Crumble: return "CRMB";
            case PieceKind.Tree: return "TREE";
            case PieceKind.TreeSnowy: return "SNOW";
            case PieceKind.TreeApple: return "APPL";
            case PieceKind.ChristmasLights: return "LITE";
            case PieceKind.PresentBox: return "GIFT";
            case PieceKind.SnowmanBroken: return "SNO-";
            case PieceKind.SnowmanBuilt: return "SNOW";
            case PieceKind.Stones: return "ROCK";
            case PieceKind.CarrotBox: return "CART";
            case PieceKind.Speaker: return "SPKR";
            case PieceKind.Building1: return "BLD1";
            case PieceKind.Building2: return "BLD2";
            case PieceKind.Table: return "TABL";
            case PieceKind.TableCloth: return "CLTH";
            case PieceKind.Box1: return "BOX1";
            case PieceKind.Box2: return "BOX2";
            case PieceKind.Fence: return "FENC";
            case PieceKind.Stocking: return "SOCK";
            case PieceKind.PetBowl: return "BOWL";
            case PieceKind.PetBowlFilled: return "FULL";
            case PieceKind.Toy1: return "TOY1";
            case PieceKind.Toy2: return "TOY2";
            case PieceKind.Toy3: return "TOY3";
            case PieceKind.NpcMale: return "MAN";
            case PieceKind.NpcFemale: return "LADY";
            case PieceKind.ToolTarget: return "DIG";
            case PieceKind.Assemble: return "MAKE";
            case PieceKind.Gate: return "GATE";
            case PieceKind.FuturePick: return "PICK";
            case PieceKind.Shard: return "SHRD";
            case PieceKind.LostItem: return "GONE";
            case PieceKind.ItemSocket: return "HERE";
            default: return "ITEM";
        }
    }

    public static Color PlaceholderColor(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Wall: return new Color(0.25f, 0.2f, 0.22f);
            case PieceKind.Entrance: return new Color(0.95f, 0.85f, 0.3f);
            case PieceKind.FallenObstacle: return new Color(0.7f, 0.4f, 0.2f);
            case PieceKind.FallenPath: return new Color(0.15f, 0.16f, 0.22f);
            case PieceKind.FutureFall: return new Color(1f, 0.35f, 0.25f);
            case PieceKind.Crumble: return new Color(0.9f, 0.75f, 0.3f);
            case PieceKind.Tree: return new Color(0.3f, 0.65f, 0.35f);
            case PieceKind.ChristmasLights: return new Color(1f, 0.85f, 0.35f);
            case PieceKind.PresentBox: return new Color(0.8f, 0.2f, 0.25f);
            case PieceKind.SnowmanBroken: return new Color(0.75f, 0.8f, 0.85f);
            case PieceKind.SnowmanBuilt: return new Color(0.9f, 0.95f, 1f);
            case PieceKind.Stones: return new Color(0.45f, 0.45f, 0.48f);
            case PieceKind.CarrotBox: return new Color(0.9f, 0.5f, 0.15f);
            case PieceKind.Speaker: return new Color(0.25f, 0.25f, 0.3f);
            case PieceKind.Building1: return new Color(0.45f, 0.32f, 0.22f);
            case PieceKind.Building2: return new Color(0.5f, 0.28f, 0.25f);
            case PieceKind.Table: return new Color(0.62f, 0.45f, 0.28f);
            case PieceKind.TableCloth: return new Color(0.7f, 0.25f, 0.28f);
            case PieceKind.Box1: return new Color(0.72f, 0.55f, 0.32f);
            case PieceKind.Box2: return new Color(0.55f, 0.4f, 0.25f);
            case PieceKind.Fence: return new Color(0.62f, 0.4f, 0.22f);
            case PieceKind.Stocking: return new Color(0.75f, 0.15f, 0.2f);
            case PieceKind.PetBowl: return new Color(0.35f, 0.55f, 0.75f);
            case PieceKind.PetBowlFilled: return new Color(0.25f, 0.45f, 0.7f);
            case PieceKind.Toy1: return new Color(0.85f, 0.45f, 0.6f);
            case PieceKind.Toy2: return new Color(0.4f, 0.7f, 0.45f);
            case PieceKind.Toy3: return new Color(0.55f, 0.4f, 0.75f);
            case PieceKind.NpcMale: return new Color(0.35f, 0.45f, 0.65f);
            case PieceKind.NpcFemale: return new Color(0.65f, 0.4f, 0.5f);
            case PieceKind.LostItem: return new Color(0.65f, 0.82f, 1f);
            case PieceKind.ItemSocket: return new Color(0.95f, 0.78f, 0.28f);
            default: return new Color(0.75f, 0.75f, 0.8f);
        }
    }

    static float Luma(Color color)
    {
        return color.r * 0.3f + color.g * 0.59f + color.b * 0.11f;
    }

    static void DrawGlyph(Color[] pixels, int size, char letter, int originX, int originY, int scale, Color ink)
    {
        string rows = Glyph(letter);
        for (int row = 0; row < 5; row++)
        {
            int bits = rows[row] - '0';
            if (rows[row] >= 'a')
            {
                bits = rows[row] - 'a' + 10;
            }

            for (int col = 0; col < 3; col++)
            {
                int mask = 1 << (2 - col);
                if ((bits & mask) == 0)
                {
                    continue;
                }

                for (int sy = 0; sy < scale; sy++)
                {
                    for (int sx = 0; sx < scale; sx++)
                    {
                        int x = originX + col * scale + sx;
                        int y = originY + (4 - row) * scale + sy;
                        if (x >= 0 && y >= 0 && x < size && y < size)
                        {
                            pixels[y * size + x] = ink;
                        }
                    }
                }
            }
        }
    }

    /// <summary>Five rows, each a base-8 digit of a 3-wide bitmap. Top row first.</summary>
    static string Glyph(char letter)
    {
        switch (letter)
        {
            case 'A': return "25755";
            case 'B': return "65657";
            case 'C': return "74447";
            case 'D': return "65556";
            case 'E': return "74647";
            case 'F': return "74644";
            case 'G': return "74557";
            case 'H': return "55755";
            case 'I': return "72227";
            case 'J': return "11157";
            case 'K': return "55655";
            case 'L': return "44447";
            case 'M': return "57755";
            case 'N': return "75555";
            case 'O': return "75557";
            case 'P': return "75744";
            case 'R': return "75755";
            case 'S': return "74717";
            case 'T': return "72222";
            case 'U': return "55557";
            case 'W': return "55575";
            case 'X': return "55255";
            case 'Y': return "55722";
            case '0': return "75557";
            case '1': return "26227";
            case '2': return "71747";
            case '3': return "71717";
            case '-': return "00700";
            default: return "00000";
        }
    }

    static Sprite visionFall;
    static Sprite visionRing;
    static Sprite pingRing;
    static Sprite memoryHalo;
    static Sprite hazardHalo;
    static Sprite pastClock;
    static Sprite futureCross;
    static Sprite futureSpawn;
    static int markStyleVersion;
    static Sprite visionVignette;
    static Texture2D filmGrain;

    const int MarkStyleVersion = 2;

    static void EnsureMarkStyle()
    {
        if (markStyleVersion == MarkStyleVersion)
        {
            return;
        }

        pastClock = null;
        futureCross = null;
        markStyleVersion = MarkStyleVersion;
    }

    /// <summary>Past rewind-clock mark. Catalog art wins when assigned.</summary>
    public static Sprite PastClock(ArtCatalog catalog = null)
    {
        if (catalog != null && catalog.pastMark != null)
        {
            return catalog.pastMark;
        }

        EnsureMarkStyle();
        if (pastClock != null)
        {
            return pastClock;
        }

        pastClock = MakeIconMark(clock: true);
        return pastClock;
    }

    /// <summary>Danger and wrong-object X. Candy-cane cross when assigned.</summary>
    public static Sprite FutureCross(ArtCatalog catalog = null)
    {
        if (catalog != null && catalog.candyCross != null)
        {
            return catalog.candyCross;
        }

        EnsureMarkStyle();
        if (futureCross != null)
        {
            return futureCross;
        }

        futureCross = MakeIconMark(clock: false);
        return futureCross;
    }

    /// <summary>White bang over an object Future can materialize. Tinted by the caller.</summary>
    public static Sprite FutureExclamation(ArtCatalog catalog = null)
    {
        if (catalog != null && catalog.futureMark != null)
        {
            return catalog.futureMark;
        }

        return FutureSpawn();
    }

    /// <summary>Plus over an object Future can bring into the world.</summary>
    public static Sprite FutureSpawn()
    {
        if (futureSpawn != null)
        {
            return futureSpawn;
        }

        futureSpawn = MakeSpawnMark();
        return futureSpawn;
    }

    static Sprite MakeSpawnMark()
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.clear;
        }

        var ink = new Color(0.55f, 0.86f, 1f, 0.98f);
        var glow = new Color(0.75f, 0.55f, 1f, 0.55f);
        DrawLine(pixels, size, 16, 6, 16, 25, ink);
        DrawLine(pixels, size, 15, 6, 15, 25, ink);
        DrawLine(pixels, size, 6, 16, 25, 16, ink);
        DrawLine(pixels, size, 6, 15, 25, 15, ink);
        DrawLine(pixels, size, 17, 7, 17, 24, glow);
        DrawLine(pixels, size, 7, 17, 24, 17, glow);
        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        sprite.name = "Future Spawn Mark";
        return sprite;
    }

    static Sprite MakeIconMark(bool clock)
    {
        const int size = 32;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = Color.clear;
        }

        if (clock)
        {
            // Sepia clock with enough contrast to read on warm beams.
            var rim = new Color(0.95f, 0.78f, 0.42f, 0.95f);
            var face = new Color(1f, 0.9f, 0.68f, 0.72f);
            var hand = new Color(0.28f, 0.14f, 0.06f, 1f);
            float cx = 15.5f;
            float cy = 15.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r <= 13.4f && r >= 11.2f)
                    {
                        pixels[y * size + x] = rim;
                    }
                    else if (r < 11.2f)
                    {
                        pixels[y * size + x] = face;
                    }
                }
            }

            DrawLine(pixels, size, 16, 16, 16, 7, hand);
            DrawLine(pixels, size, 15, 16, 15, 7, hand);
            DrawLine(pixels, size, 16, 16, 22, 12, hand);
            DrawLine(pixels, size, 16, 15, 22, 11, hand);
            pixels[16 * size + 16] = hand;
        }
        else
        {
            // Clean danger X — no thick outline glow.
            var ink = new Color(0.92f, 0.22f, 0.18f, 0.95f);
            DrawLine(pixels, size, 7, 7, 24, 24, ink);
            DrawLine(pixels, size, 8, 7, 25, 24, ink);
            DrawLine(pixels, size, 7, 8, 24, 25, ink);
            DrawLine(pixels, size, 24, 7, 7, 24, ink);
            DrawLine(pixels, size, 23, 7, 6, 24, ink);
            DrawLine(pixels, size, 24, 8, 7, 25, ink);
        }

        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        sprite.name = clock ? "Past Clock Mark" : "Future Cross Mark";
        return sprite;
    }

    /// <summary>Drop cached procedural marks so style tweaks show after domain reload.</summary>
    public static void ClearMarkCache()
    {
        pastClock = null;
        futureCross = null;
        futureSpawn = null;
        markStyleVersion = 0;
    }

    static void DrawLine(Color[] pixels, int size, int x0, int y0, int x1, int y1, Color color)
    {
        int dx = Mathf.Abs(x1 - x0);
        int dy = Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1;
        int sy = y0 < y1 ? 1 : -1;
        int err = dx - dy;
        while (true)
        {
            if (x0 >= 0 && y0 >= 0 && x0 < size && y0 < size)
            {
                pixels[y0 * size + x0] = color;
            }

            if (x0 == x1 && y0 == y1)
            {
                break;
            }

            int e2 = 2 * err;
            if (e2 > -dy)
            {
                err -= dy;
                x0 += sx;
            }

            if (e2 < dx)
            {
                err += dx;
                y0 += sy;
            }
        }
    }

    /// <summary>Soft cracked ground stain Future sees where something will give way.</summary>
    public static Sprite VisionFall()
    {
        if (visionFall == null || visionFall.name != "Vision Fall Soft2")
        {
            visionFall = MakeVision(VisionStyle.Fall);
        }

        return visionFall;
    }

    /// <summary>Soft cool ring for useful Future picks.</summary>
    public static Sprite VisionRing()
    {
        if (visionRing == null || visionRing.name != "Vision Ring Soft")
        {
            visionRing = MakeVision(VisionStyle.CoolRing);
        }

        return visionRing;
    }

    /// <summary>White ring so role tint shows cleanly on map pings.</summary>
    public static Sprite PingRing()
    {
        if (pingRing == null || pingRing.name != "Ping Ring")
        {
            pingRing = MakeVision(VisionStyle.PingRing);
        }

        return pingRing;
    }

    /// <summary>Warm memory halo for Past aim targets.</summary>
    public static Sprite MemoryHalo()
    {
        if (memoryHalo == null || memoryHalo.name != "Memory Halo")
        {
            memoryHalo = MakeVision(VisionStyle.WarmHalo);
        }

        return memoryHalo;
    }

    /// <summary>Soft red hazard halo for fragile / danger marks.</summary>
    public static Sprite HazardHalo()
    {
        if (hazardHalo == null || hazardHalo.name != "Hazard Halo")
        {
            hazardHalo = MakeVision(VisionStyle.HazardHalo);
        }

        return hazardHalo;
    }

    enum VisionStyle
    {
        Fall,
        CoolRing,
        WarmHalo,
        HazardHalo,
        PingRing
    }

    /// <summary>Cold edge darkening for Future's own view.</summary>
    public static Sprite VisionVignette()
    {
        if (visionVignette != null)
        {
            return visionVignette;
        }

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0.35f, 1.15f, r);
                pixels[y * size + x] = new Color(0.04f, 0.05f, 0.1f, a * 0.72f);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        visionVignette = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        visionVignette.name = "Vision Vignette";
        return visionVignette;
    }

    /// <summary>Sparse specks for Past's film gate. Mostly clear so the world still reads.</summary>
    public static Texture2D FilmGrain()
    {
        if (filmGrain != null && filmGrain.name == "Film Grain Sparse")
        {
            return filmGrain;
        }

        if (filmGrain != null)
        {
            Object.Destroy(filmGrain);
            filmGrain = null;
        }

        // Sparse on purpose — a full-screen RawImage at even 10% coverage reads as static.
        const int size = 128;
        filmGrain = new Texture2D(size, size, TextureFormat.RGBA32, false);
        filmGrain.wrapMode = TextureWrapMode.Repeat;
        filmGrain.filterMode = FilterMode.Point;
        var pixels = new Color[size * size];
        var rng = new System.Random(19);
        for (int i = 0; i < pixels.Length; i++)
        {
            double roll = rng.NextDouble();
            if (roll > 0.992)
            {
                pixels[i] = new Color(0.9f, 0.82f, 0.62f, 0.28f);
            }
            else if (roll < 0.008)
            {
                pixels[i] = new Color(0.1f, 0.06f, 0.04f, 0.22f);
            }
            else
            {
                pixels[i] = Color.clear;
            }
        }

        filmGrain.SetPixels(pixels);
        filmGrain.Apply();
        filmGrain.name = "Film Grain Sparse";
        return filmGrain;
    }

    static Sprite MakeVision(VisionStyle style)
    {
        const int size = 96;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        float half = (size - 1) * 0.5f;
        float[] rays = { 0.15f, 1.05f, 2.2f, 3.4f, 4.55f, 5.5f };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float ring = Mathf.Exp(-Mathf.Pow((r - 0.62f) / 0.08f, 2f));
                float soft = Mathf.Exp(-Mathf.Pow(r / 0.85f, 2f)) * 0.12f;
                float crack = 0f;
                if (style == VisionStyle.Fall || style == VisionStyle.HazardHalo)
                {
                    float ang = Mathf.Atan2(dy, dx);
                    for (int i = 0; i < rays.Length; i++)
                    {
                        float d = Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, rays[i] * Mathf.Rad2Deg)) / 90f;
                        float along = Mathf.SmoothStep(0.1f, 0.25f, r) * Mathf.SmoothStep(0.75f, 0.3f, r);
                        crack = Mathf.Max(crack, Mathf.SmoothStep(0.045f, 0f, d) * along);
                    }
                }

                // Fall mark is a soft round stain — keep corners fully clear so it is not a red tile.
                float circle = 1f - Mathf.SmoothStep(0.78f, 0.98f, r);
                float stain = style == VisionStyle.Fall
                    ? Mathf.SmoothStep(0.7f, 0.05f, r) * 0.16f
                    : 0f;
                float alpha = Mathf.Clamp01((ring * 0.85f + soft + crack * 0.55f + stain) * circle);
                if (style == VisionStyle.PingRing)
                {
                    float band = Mathf.Exp(-Mathf.Pow((r - 0.52f) / 0.16f, 2f));
                    float core = Mathf.Exp(-Mathf.Pow(r / 0.22f, 2f));
                    alpha = Mathf.Clamp01(band * 0.78f + core * 0.42f);
                }
                Color rgb;
                switch (style)
                {
                    case VisionStyle.Fall:
                        rgb = Color.Lerp(new Color(0.9f, 0.32f, 0.22f), new Color(1f, 0.58f, 0.36f), crack);
                        break;
                    case VisionStyle.HazardHalo:
                        rgb = new Color(1f, 0.38f, 0.28f);
                        break;
                    case VisionStyle.WarmHalo:
                        rgb = new Color(1f, 0.86f, 0.55f);
                        break;
                    case VisionStyle.PingRing:
                        rgb = Color.white;
                        break;
                    default:
                        rgb = new Color(0.78f, 0.88f, 1f);
                        break;
                }

                rgb.a = alpha;
                pixels[y * size + x] = rgb;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        // Larger PPU so the mark sits as a soft halo, not a filled cell tile.
        float ppu = style == VisionStyle.Fall ? 72f : 56f;
        var sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu);
        switch (style)
        {
            case VisionStyle.Fall:
                sprite.name = "Vision Fall Soft2";
                break;
            case VisionStyle.WarmHalo:
                sprite.name = "Memory Halo";
                break;
            case VisionStyle.HazardHalo:
                sprite.name = "Hazard Halo";
                break;
            case VisionStyle.PingRing:
                sprite.name = "Ping Ring";
                break;
            default:
                sprite.name = "Vision Ring Soft";
                break;
        }

        return sprite;
    }

    static float Mote(float x, float y, float cx, float cy)
    {
        float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        return Mathf.SmoothStep(0.035f, 0.01f, d);
    }

    public static Sprite Make(Color color)
    {
        int key = color.GetHashCode();
        if (cache.TryGetValue(key, out var existing))
        {
            return existing;
        }

        var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        var pixels = new Color[256];
        for (int i = 0; i < pixels.Length; i++)
        {
            int x = i % 16;
            int y = i / 16;
            bool edge = x == 0 || y == 0 || x == 15 || y == 15;
            pixels[i] = edge ? color * 0.72f : color;
            pixels[i].a = 1f;
        }

        texture.SetPixels(pixels);
        texture.Apply();
        var sprite = Sprite.Create(texture, new Rect(0, 0, 16, 16), new Vector2(0.5f, 0.5f), 16f);
        cache[key] = sprite;
        return sprite;
    }
}
