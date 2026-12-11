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
    House = 13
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
}

public static class PieceRules
{
    public static bool IsInteractive(PieceKind kind)
    {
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
                return true;
            default:
                return false;
        }
    }

    public static bool IsAction(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Bell:
            case PieceKind.Door:
            case PieceKind.Feast:
            case PieceKind.Tree:
            case PieceKind.PictureSpot:
            case PieceKind.Interactable:
                return true;
            default:
                return false;
        }
    }

    public static bool IsDanger(PieceKind kind)
    {
        return kind == PieceKind.FutureFall || kind == PieceKind.Crumble;
    }

    /// <summary>Wreck Past can wind up (fallen ways, or hazards that already fell).</summary>
    public static bool CanPastWind(PieceKind kind, byte flags)
    {
        if (kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath)
        {
            return true;
        }

        return IsDanger(kind) && (flags & PieceFlags.Triggered) != 0;
    }
}
