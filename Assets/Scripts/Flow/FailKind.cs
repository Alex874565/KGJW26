public static class FailKind
{
    public const byte None = 0;
    public const byte Hazard = 1;
    public const byte Fall = 2;
    public const byte Collapse = 3;

    public static string Title(byte kind)
    {
        switch (kind)
        {
            case Hazard: return "Something fell on you";
            case Fall: return "You fell";
            case Collapse: return "The collapse caught you";
            default: return "Game over";
        }
    }
}
