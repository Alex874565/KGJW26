using UnityEngine;

/// <summary>
/// Local single-player: one host controls Present, Past, and Future with a split screen.
/// </summary>
public static class SoloPlay
{
    public static bool Active { get; private set; }

    public static void Begin()
    {
        Active = true;
    }

    public static void End()
    {
        Active = false;
    }
}
