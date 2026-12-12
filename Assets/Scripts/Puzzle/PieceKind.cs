using UnityEngine;

public enum PieceKind
{
    Floor = 0,
    Wall = 1,
    Entrance = 2,
    FallenObstacle = 3,
    FallenPath = 4,
    FutureFall = 5,
    Crumble = 6,
    Bell = 7,
    Door = 8,
    Feast = 9,
    Tree = 10,
    PictureSpot = 11,
    /// <summary>Present interactable prop (lever, ribbon, object). Not a color match.</summary>
    Interactable = 12,
    House = 13,
    ChristmasLights = 14,
    PresentBox = 15,
    SnowmanBroken = 16,
    SnowmanBuilt = 17,
    Stones = 18,
    CarrotBox = 19,
    Speaker = 20,
    Building1 = 21,
    Building2 = 22,
    Table = 23,
    TableCloth = 24,
    Box1 = 25,
    Box2 = 26,
    Fence = 27,
    Stocking = 28,
    PetBowl = 29,
    PetBowlFilled = 30,
    Toy1 = 31,
    Toy2 = 32,
    Toy3 = 33,
    NpcMale = 34,
    NpcFemale = 35,
    /// <summary>Gone object. Past shows it; Future makes it real; Present carries it.</summary>
    LostItem = 36,
    /// <summary>Mark where Present delivers a matching lost item.</summary>
    ItemSocket = 37,
    /// <summary>Solid until Present uses a matching carried tool on it (shovel → snow).</summary>
    ToolTarget = 38,
    /// <summary>Accepts several carried parts listed in needs; then swaps to doneLook.</summary>
    Assemble = 39,
    /// <summary>Blocks until prerequisite taskId is done (kids, locked door).</summary>
    Gate = 40,
    /// <summary>Future stands and clicks to make a carryable item real (winter apples).</summary>
    FuturePick = 41,
    /// <summary>Day goal pickup. Optional needs = tasks that must be done first.</summary>
    Shard = 42,
    /// <summary>Carryable shovel (minorobjects shovel cell).</summary>
    Shovel = 43,
    /// <summary>Carryable scarf.</summary>
    Scarf = 44,
    /// <summary>Carryable / Future-pick hat.</summary>
    Hat = 45,
    /// <summary>Snow pile art for ToolTarget / incomplete snowman.</summary>
    SnowMound = 46,
    /// <summary>Wooden crate.</summary>
    Crate = 47,
    /// <summary>Holiday wreath.</summary>
    Wreath = 48,
    /// <summary>Snow-capped yard tree (scenery / winter courtyard).</summary>
    TreeSnowy = 49,
    /// <summary>Apple tree for the Day 2 orchard pick.</summary>
    TreeApple = 50
}

public static class RoleId
{
    public const byte None = 0;
    public const byte Present = 1;
    public const byte Past = 2;
    public const byte Future = 3;
    /// <summary>Lobby seat for two players: this client will play Past and Future.</summary>
    public const byte Timekeeper = 4;

    /// <summary>UI accent taken from the flee sheet: tan body, yellow eyes, cream feathers.</summary>
    public static Color Accent(byte role)
    {
        switch (role)
        {
            case Past: return new Color(0.95f, 0.78f, 0.28f);
            case Future: return new Color(0.94f, 0.89f, 0.76f);
            case Timekeeper: return new Color(0.94f, 0.84f, 0.5f);
            default: return new Color(0.76f, 0.58f, 0.40f);
        }
    }

    /// <summary>Map ping only. Past is black, Present is tan, Future is cream.</summary>
    public static Color PingColor(byte role)
    {
        switch (role)
        {
            case Past: return new Color(0.02f, 0.02f, 0.02f);
            case Future: return new Color(0.94f, 0.89f, 0.76f);
            default: return new Color(0.76f, 0.58f, 0.40f);
        }
    }

    public static string Name(byte role)
    {
        switch (role)
        {
            case Present: return "Present";
            case Past: return "Past";
            case Future: return "Future";
            case Timekeeper: return "Past & Future";
            default: return "Spirit";
        }
    }
}

public static class PieceFlags
{
    public const byte Triggered = 1;
    public const byte Winding = 2;
    public const byte Open = 4;
    /// <summary>Lost item Future has made real. Stays after Past lets go.</summary>
    public const byte Materialized = 8;
    /// <summary>Present is carrying this lost item.</summary>
    public const byte Carried = 16;
    public const byte Warned = 32;
    // A shuffled Future pick can be the right choice before it becomes physical.
    public const byte Working = 64;
    /// <summary>Bits that survive a window ending or a save with no active hold.</summary>
    public const byte Kept = Triggered | Materialized | Carried | Working;
}

public static class PieceRules
{
    public static bool IsInteractive(PieceKind kind)
    {
        if (PieceLayout.IsProp(kind))
        {
            return true;
        }

        switch (kind)
        {
            case PieceKind.FallenObstacle:
            case PieceKind.FallenPath:
            case PieceKind.FutureFall:
            case PieceKind.Crumble:
            case PieceKind.Bell:
            case PieceKind.Door:
            case PieceKind.Feast:
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple:
            case PieceKind.PictureSpot:
            case PieceKind.Interactable:
            case PieceKind.LostItem:
            case PieceKind.ItemSocket:
            case PieceKind.ToolTarget:
            case PieceKind.Assemble:
            case PieceKind.Gate:
            case PieceKind.FuturePick:
            case PieceKind.Shard:
                return true;
            default:
                return false;
        }
    }

    public static bool IsAction(PieceKind kind)
    {
        if (PieceLayout.IsProp(kind))
        {
            return true;
        }

        switch (kind)
        {
            case PieceKind.Bell:
            case PieceKind.Door:
            case PieceKind.Feast:
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple:
            case PieceKind.PictureSpot:
            case PieceKind.Interactable:
            case PieceKind.Shard:
            case PieceKind.ChristmasLights:
            case PieceKind.Speaker:
                return true;
            default:
                return false;
        }
    }

    public static bool NeedsListHas(string needs, string partId)
    {
        if (string.IsNullOrEmpty(needs) || string.IsNullOrEmpty(partId))
        {
            return false;
        }

        var parts = needs.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            if (string.Equals(parts[i].Trim(), partId.Trim(), System.StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    public static bool NeedsAllDone(string needs, System.Func<string, bool> taskDone)
    {
        if (string.IsNullOrEmpty(needs))
        {
            return true;
        }

        var parts = needs.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            string id = parts[i].Trim();
            if (id.Length == 0)
            {
                continue;
            }

            if (!taskDone(id))
            {
                return false;
            }
        }

        return true;
    }

    public static bool IsDanger(PieceKind kind)
    {
        return kind == PieceKind.FutureFall || kind == PieceKind.Crumble;
    }

    public static bool IsPassage(PieceKind kind, byte flags)
    {
        return kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath;
    }

    public static bool IsEcho(PieceKind kind) => kind == PieceKind.LostItem || kind == PieceKind.Shard;

    public static bool CanPastWind(PieceKind kind, byte flags)
    {
        if (IsEcho(kind))
            return (flags & (PieceFlags.Materialized | PieceFlags.Carried)) == 0;
        // Dangers: Past only freezes after someone pings them (Warned), or while already holding.
        if (IsDanger(kind))
        {
            return (flags & PieceFlags.Triggered) == 0
                && (flags & (PieceFlags.Warned | PieceFlags.Winding | PieceFlags.Open)) != 0;
        }

        return IsPassage(kind, flags) || kind == PieceKind.Speaker;
    }

    /// <summary>Armed hazard that a map ping can call out for Past.</summary>
    public static bool CanFutureWarn(PieceKind kind, byte flags)
    {
        return IsDanger(kind)
            && (flags & (PieceFlags.Triggered | PieceFlags.Winding | PieceFlags.Open)) == 0;
    }

    public static bool CanRestore(PlacedPiece piece, byte flags)
    {
        if ((flags & (PieceFlags.Materialized | PieceFlags.Carried)) != 0)
            return false;
        if (piece.kind == PieceKind.FuturePick)
            return !piece.shuffle || (flags & PieceFlags.Working) != 0;
        return IsEcho(piece.kind) && (flags & PieceFlags.Open) != 0;
    }

    public static PieceKind LostLook(PieceKind look)
    {
        return PropLook(look, PieceKind.Toy1);
    }

    public static PieceKind SocketLook(PieceKind look)
    {
        return PropLook(look, PieceKind.Stocking);
    }

    static PieceKind PropLook(PieceKind look, PieceKind fallback)
    {
        if (look == PieceKind.Floor || look == PieceKind.LostItem || look == PieceKind.ItemSocket
            || look == PieceKind.ToolTarget || look == PieceKind.Assemble || look == PieceKind.Gate
            || look == PieceKind.FuturePick || look == PieceKind.Shard)
        {
            return fallback;
        }

        return look;
    }
}

/// <summary>
/// Cell span, draw scale, and blocking for Level Studio props. Sizes match SPRITES.md.
/// </summary>
public static class PieceLayout
{
    public static int SpanX(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple: return 2;
            case PieceKind.House: return 3;
            case PieceKind.Building1: return 4;
            case PieceKind.Building2: return 3;
            case PieceKind.Table:
            case PieceKind.TableCloth: return 2;
            default: return 1;
        }
    }

    public static int SpanY(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple:
            case PieceKind.House:
            case PieceKind.Building1:
            case PieceKind.Building2: return 3;
            default: return 1;
        }
    }

    // The footprint is the space on the floor, independent of how high the art rises.
    public static int DefaultWidth(PieceKind kind, PieceKind look, PieceIcon icon)
    {
        if (kind == PieceKind.LostItem || kind == PieceKind.FuturePick)
            return 1;
        switch (icon)
        {
            case PieceIcon.Bed:
            case PieceIcon.Kennel:
            case PieceIcon.Shelf:
            case PieceIcon.Hearth:
            case PieceIcon.Fire:
            case PieceIcon.Arch:
            case PieceIcon.Stairs:
            case PieceIcon.Awning:
            case PieceIcon.SnowmanBase:
            case PieceIcon.Snowman: return 2;
            case PieceIcon.Table:
            case PieceIcon.Dinner: return 3;
        }
        return SpanX(ArtKind(kind, look));
    }

    public static int DefaultHeight(PieceKind kind, PieceKind look)
    {
        return kind == PieceKind.LostItem || kind == PieceKind.FuturePick ? 1 : SpanY(ArtKind(kind, look));
    }

    // Limits per painted cell in world units. The smaller axis fit preserves the sprite's aspect.
    // Icons take precedence because a bed, a peg and a plate can all use the same socket kind.
    static Vector2 ArtLimits(PieceKind kind, PieceIcon icon)
    {
        switch (icon)
        {
            case PieceIcon.StarSock:
            case PieceIcon.MoonSock: return new Vector2(0.82f, 0.88f);
            case PieceIcon.Hook: return new Vector2(0.66f, 0.66f);
            case PieceIcon.Berry:
            case PieceIcon.Mint: return new Vector2(0.57f, 0.47f);
            case PieceIcon.Bed: return new Vector2(1f, 1.32f);
            case PieceIcon.Window: return new Vector2(1.26f, 1.2f);
            case PieceIcon.Stove: return new Vector2(1.24f, 1.52f);
            case PieceIcon.Train:
            case PieceIcon.BellCar:
            case PieceIcon.Wagon: return new Vector2(0.94f, 0.76f);
            case PieceIcon.Kite: return new Vector2(0.85f, 1.05f);
            case PieceIcon.Apple: return new Vector2(0.59f, 0.59f);
            case PieceIcon.Kennel: return new Vector2(0.93f, 1.65f);
            case PieceIcon.Child: return new Vector2(0.98f, 1.32f);
            case PieceIcon.Key: return new Vector2(0.74f, 0.48f);
            case PieceIcon.Lock: return new Vector2(1.02f, 1.25f);
            case PieceIcon.Logs: return new Vector2(1.02f, 0.94f);
            case PieceIcon.Matches: return new Vector2(0.64f, 0.74f);
            case PieceIcon.Hearth:
            case PieceIcon.Fire: return new Vector2(1f, 1.65f);
            case PieceIcon.Chair: return new Vector2(1f, 1.2f);
            case PieceIcon.Table:
            case PieceIcon.Dinner: return new Vector2(0.98f, 1.5f);
            case PieceIcon.Garland:
            case PieceIcon.Lights: return new Vector2(1.28f, 0.86f);
            case PieceIcon.Handbell: return new Vector2(0.68f, 0.76f);
            case PieceIcon.Drawing: return new Vector2(0.94f, 0.9f);
            case PieceIcon.Beam: return new Vector2(1.32f, 1.18f);
            case PieceIcon.Joy:
            case PieceIcon.Love:
            case PieceIcon.Kindness: return new Vector2(1.08f, 1.12f);
            case PieceIcon.Shelf: return new Vector2(1f, 1.42f);
            case PieceIcon.Threshold: return new Vector2(1.3f, 1.36f);
            case PieceIcon.Plate: return new Vector2(0.83f, 0.72f);
            case PieceIcon.Arch:
            case PieceIcon.Stairs: return new Vector2(1f, 1.74f);
            case PieceIcon.Speaker: return new Vector2(1f, 1.21f);
            case PieceIcon.SnowmanBase:
            case PieceIcon.Snowman: return new Vector2(0.91f, 1.85f);
            case PieceIcon.Supper: return new Vector2(0.94f, 0.87f);
            case PieceIcon.Carrots: return new Vector2(1.1f, 1.12f);
            case PieceIcon.Carrot: return new Vector2(0.78f, 0.82f);
            case PieceIcon.Awning: return new Vector2(1f, 1.27f);
            case PieceIcon.Fence:
            case PieceIcon.BrokenFloor:
            case PieceIcon.Shop:
            case PieceIcon.SnowPile: return Vector2.one;
        }

        switch (kind)
        {
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple: return new Vector2(2.12f, 1.76f);
            case PieceKind.SnowmanBuilt: return new Vector2(1.45f, 1.82f);
            case PieceKind.SnowmanBroken: return new Vector2(1.28f, 1.22f);
            case PieceKind.SnowMound: return Vector2.one;
            case PieceKind.Table:
            case PieceKind.TableCloth: return new Vector2(1f, 1.3f);
            case PieceKind.ChristmasLights: return new Vector2(0.87f, 0.87f);
            case PieceKind.PresentBox: return new Vector2(0.83f, 0.83f);
            case PieceKind.Stones: return new Vector2(0.61f, 0.52f);
            case PieceKind.CarrotBox:
            case PieceKind.Speaker:
            case PieceKind.Box1:
            case PieceKind.Box2:
            case PieceKind.Crate: return new Vector2(0.97f, 1.08f);
            case PieceKind.Stocking: return new Vector2(0.82f, 0.88f);
            case PieceKind.PetBowl:
            case PieceKind.PetBowlFilled: return new Vector2(0.75f, 0.55f);
            case PieceKind.Toy1: return new Vector2(0.76f, 0.8f);
            case PieceKind.Toy2:
            case PieceKind.Toy3: return new Vector2(0.68f, 0.68f);
            case PieceKind.NpcMale:
            case PieceKind.NpcFemale: return new Vector2(0.86f, 0.94f);
            case PieceKind.Shovel: return new Vector2(1.12f, 1.18f);
            case PieceKind.Scarf: return new Vector2(0.94f, 0.8f);
            case PieceKind.Hat: return new Vector2(0.81f, 0.73f);
            case PieceKind.Wreath: return new Vector2(0.9f, 0.9f);
            case PieceKind.Door: return new Vector2(1.12f, 1.62f);
            case PieceKind.Bell: return new Vector2(0.69f, 0.75f);
            default: return Vector2.one;
        }
    }

    public static bool SolidFurniture(PieceIcon icon)
    {
        return icon == PieceIcon.Bed || icon == PieceIcon.Stove || icon == PieceIcon.Hearth
            || icon == PieceIcon.Fire || icon == PieceIcon.Kennel || icon == PieceIcon.Shelf;
    }

    public static bool Blocks(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.House:
            case PieceKind.Building1:
            case PieceKind.Building2:
            case PieceKind.Fence:
            case PieceKind.Table:
            case PieceKind.TableCloth:
            case PieceKind.Box1:
            case PieceKind.Box2:
            case PieceKind.CarrotBox:
            case PieceKind.SnowmanBroken:
            case PieceKind.SnowmanBuilt:
            case PieceKind.NpcMale:
            case PieceKind.NpcFemale:
            case PieceKind.ToolTarget:
            case PieceKind.Gate:
            case PieceKind.SnowMound:
            case PieceKind.Crate:
                return true;
            default:
                return false;
        }
    }

    public static bool IsProp(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.ChristmasLights:
            case PieceKind.PresentBox:
            case PieceKind.SnowmanBroken:
            case PieceKind.SnowmanBuilt:
            case PieceKind.Stones:
            case PieceKind.CarrotBox:
            case PieceKind.Speaker:
            case PieceKind.Tree:
            case PieceKind.TreeSnowy:
            case PieceKind.TreeApple:
            case PieceKind.House:
            case PieceKind.Building1:
            case PieceKind.Building2:
            case PieceKind.Table:
            case PieceKind.TableCloth:
            case PieceKind.Box1:
            case PieceKind.Box2:
            case PieceKind.Fence:
            case PieceKind.Stocking:
            case PieceKind.PetBowl:
            case PieceKind.PetBowlFilled:
            case PieceKind.Toy1:
            case PieceKind.Toy2:
            case PieceKind.Toy3:
            case PieceKind.NpcMale:
            case PieceKind.NpcFemale:
            case PieceKind.Shovel:
            case PieceKind.Scarf:
            case PieceKind.Hat:
            case PieceKind.SnowMound:
            case PieceKind.Crate:
            case PieceKind.Wreath:
                return true;
            default:
                return false;
        }
    }

    public static PieceKind ArtKind(PieceKind kind, PieceKind look)
    {
        if (kind == PieceKind.LostItem || kind == PieceKind.FuturePick)
            return PieceRules.LostLook(look);

        if (look != PieceKind.Floor && (kind == PieceKind.ItemSocket || kind == PieceKind.Assemble
            || kind == PieceKind.ToolTarget || kind == PieceKind.Gate || kind == PieceKind.Shard))
            return PieceRules.SocketLook(look);

        // Tree brush can preview a yard variant via look without changing the piece kind.
        if (kind == PieceKind.Tree
            && (look == PieceKind.TreeSnowy || look == PieceKind.TreeApple))
        {
            return look;
        }

        return kind;
    }

    public static bool IsTree(PieceKind kind)
    {
        return kind == PieceKind.Tree || kind == PieceKind.TreeSnowy || kind == PieceKind.TreeApple;
    }

    public static Vector2 ArtSize(PieceKind art, Sprite sprite, int spanX, int spanY,
        PieceIcon icon = PieceIcon.None, float visualScale = 1f)
    {
        var limits = ArtLimits(art, icon);
        float scale = visualScale > 0f ? visualScale : 1f;
        var target = new Vector2(spanX * limits.x, spanY * limits.y) * scale;
        if (sprite == null)
            return target;
        var pixels = sprite.rect.size;
        return pixels * Mathf.Min(target.x / pixels.x, target.y / pixels.y);
    }

    public static float ArtLift(Vector2 size, int spanY)
    {
        // Tall props stand on the lower edge of their footprint. Small props stay centered.
        return Mathf.Max(0f, size.y - spanY) * 0.5f;
    }
}
