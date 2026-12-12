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
    Shard = 42
}

public static class RoleId
{
    public const byte None = 0;
    public const byte Present = 1;
    public const byte Past = 2;
    public const byte Future = 3;

    public static string Name(byte role)
    {
        switch (role)
        {
            case Present: return "Present";
            case Past: return "Past";
            case Future: return "Future";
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
    /// <summary>Bits that survive a window ending or a save with no active hold.</summary>
    public const byte Kept = Triggered | Materialized | Carried;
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

    /// <summary>Wreck Past can wind up (fallen ways, or hazards that already fell).</summary>
    public static bool CanPastWind(PieceKind kind, byte flags)
    {
        if (kind == PieceKind.LostItem)
        {
            return (flags & (PieceFlags.Materialized | PieceFlags.Carried)) == 0;
        }

        if (kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath)
        {
            return true;
        }

        return IsDanger(kind) && (flags & PieceFlags.Triggered) != 0;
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
            case PieceKind.Tree: return 2;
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
            case PieceKind.Building1:
            case PieceKind.Building2: return 3;
            default: return 1;
        }
    }

    /// <summary>1 fills the span. Below 1 sits inside a single cell.</summary>
    public static float DrawScale(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.ChristmasLights: return 0.55f;
            case PieceKind.PresentBox: return 0.5f;
            case PieceKind.Stones: return 0.45f;
            case PieceKind.CarrotBox: return 0.6f;
            case PieceKind.Speaker: return 0.65f;
            case PieceKind.Box1: return 0.7f;
            case PieceKind.Box2: return 0.75f;
            case PieceKind.Fence: return 1f;
            case PieceKind.Stocking: return 0.35f;
            case PieceKind.PetBowl:
            case PieceKind.PetBowlFilled: return 0.35f;
            case PieceKind.Toy1:
            case PieceKind.Toy2:
            case PieceKind.Toy3: return 0.4f;
            case PieceKind.ItemSocket: return 0.55f;
            case PieceKind.NpcMale:
            case PieceKind.NpcFemale: return 0.85f;
            default: return 1f;
        }
    }

    public static bool Blocks(PieceKind kind)
    {
        switch (kind)
        {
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
                return true;
            default:
                return false;
        }
    }

    public static Vector3 VisualScale(PieceKind kind, int spanX, int spanY)
    {
        float scale = DrawScale(kind);
        return new Vector3(spanX * scale, spanY * scale, 1f);
    }
}
