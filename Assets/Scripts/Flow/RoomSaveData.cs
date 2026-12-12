using System;

/// <summary>
/// Snapshot of a co-op room written on the host machine.
/// Piece window timers are stored as remaining seconds so they survive a restart.
/// </summary>
[Serializable]
public class RoomSaveData
{
    public int version = 1;
    public string roomId = string.Empty;
    public string displayName = string.Empty;
    public bool singleplayer;
    public string sceneName = string.Empty;
    public string levelName = string.Empty;
    public string savedAtIso = string.Empty;
    public ulong tasksDone;
    public bool introClear = true;
    public bool ended;
    public bool collapseActive;
    public float collapseElapsed;
    public int collapseResets;
    public float presentX;
    public float presentY;
    public int[] pieceFlags = Array.Empty<int>();
    public float[] pieceRemaining = Array.Empty<float>();
    public float[] pieceX = Array.Empty<float>();
    public float[] pieceY = Array.Empty<float>();

    public bool IsValid =>
        version > 0
        && !string.IsNullOrEmpty(roomId)
        && !string.IsNullOrEmpty(sceneName)
        && !ended;
}
