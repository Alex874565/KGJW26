using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Host-only saves. Co-op rooms live under persistentDataPath/rooms;
/// solo runs under persistentDataPath/singleplayer.
/// </summary>
public static class HostRoomAutosave
{
    public const int CurrentVersion = 3;
    const string CoopFolderName = "rooms";
    const string SoloFolderName = "singleplayer";
    const string LegacyFileName = "carol-room-autosave.json";

    public static string ActiveRoomId { get; private set; } = string.Empty;
    public static bool ActiveIsSingleplayer { get; private set; }

    static string FolderFor(bool singleplayer) =>
        Path.Combine(Application.persistentDataPath, singleplayer ? SoloFolderName : CoopFolderName);

    static string LegacyFilePath => Path.Combine(Application.persistentDataPath, LegacyFileName);

    public static void SetActiveRoom(string roomId, bool singleplayer = false)
    {
        ActiveRoomId = roomId ?? string.Empty;
        ActiveIsSingleplayer = singleplayer && !string.IsNullOrEmpty(ActiveRoomId);
    }

    public static string BeginNewRoom(string displayName = null, bool singleplayer = false)
    {
        // One click was writing a file from create, another from play, and another from the level.
        // An empty room has no piece snapshot yet, so reuse it instead of stacking copies.
        if (!string.IsNullOrEmpty(ActiveRoomId))
        {
            var current = TryLoad();
            if (current != null && current.IsValid && (current.pieceFlags == null || current.pieceFlags.Length == 0))
            {
                return ActiveRoomId;
            }
        }

        var id = Guid.NewGuid().ToString("N");
        ActiveRoomId = id;
        ActiveIsSingleplayer = singleplayer;
        var data = new RoomSaveData
        {
            version = CurrentVersion,
            roomId = id,
            singleplayer = singleplayer,
            displayName = string.IsNullOrWhiteSpace(displayName) ? "The Christmas Flee" : displayName.Trim(),
            sceneName = "Prologue",
            levelName = "Prologue",
            savedAtIso = DateTime.UtcNow.ToString("o"),
            // New rooms still need the act story card on first open.
            introClear = false
        };
        Save(data);
        return id;
    }

    public static bool ActivateExisting(string roomId)
    {
        var data = TryLoadAny(roomId);
        if (data == null)
        {
            ActiveRoomId = string.Empty;
            ActiveIsSingleplayer = false;
            return false;
        }

        ActiveRoomId = data.roomId;
        ActiveIsSingleplayer = data.singleplayer;
        return true;
    }

    public static List<RoomSaveData> List(bool singleplayer = false)
    {
        MigrateLegacyIfNeeded();
        var list = new List<RoomSaveData>();
        try
        {
            var folder = FolderFor(singleplayer);
            EnsureFolder(folder);
            foreach (var path in Directory.GetFiles(folder, "*.json"))
            {
                var data = ReadFile(path);
                if (data != null && data.IsValid && data.singleplayer == singleplayer)
                {
                    list.Add(data);
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Room saves could not be listed: " + exception.Message);
        }

        list.Sort((a, b) => string.CompareOrdinal(b.savedAtIso, a.savedAtIso));
        return list;
    }

    public static RoomSaveData TryLoad()
    {
        if (string.IsNullOrEmpty(ActiveRoomId))
        {
            return null;
        }

        return TryLoad(ActiveRoomId, ActiveIsSingleplayer);
    }

    public static RoomSaveData TryLoad(string roomId)
    {
        return TryLoadAny(roomId);
    }

    public static RoomSaveData TryLoad(string roomId, bool singleplayer)
    {
        MigrateLegacyIfNeeded();
        if (string.IsNullOrEmpty(roomId))
        {
            return null;
        }

        return ReadFile(PathFor(roomId, singleplayer));
    }

    static RoomSaveData TryLoadAny(string roomId)
    {
        MigrateLegacyIfNeeded();
        if (string.IsNullOrEmpty(roomId))
        {
            return null;
        }

        return ReadFile(PathFor(roomId, false)) ?? ReadFile(PathFor(roomId, true));
    }

    public static void Save(RoomSaveData data)
    {
        if (data == null || string.IsNullOrEmpty(data.sceneName))
        {
            return;
        }

        if (string.IsNullOrEmpty(data.roomId))
        {
            data.roomId = string.IsNullOrEmpty(ActiveRoomId) ? Guid.NewGuid().ToString("N") : ActiveRoomId;
        }

        if (string.IsNullOrEmpty(data.displayName))
        {
            data.displayName = string.IsNullOrEmpty(data.levelName) ? data.sceneName : data.levelName;
        }

        // Drop legacy "Singleplayer ·" labels — one rooms list for every party size.
        if (data.displayName.StartsWith("Singleplayer", StringComparison.OrdinalIgnoreCase))
        {
            data.displayName = data.displayName
                .Replace("Singleplayer · ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Singleplayer", "The Christmas Flee", StringComparison.OrdinalIgnoreCase)
                .Replace("Christmas play", "The Christmas Flee", StringComparison.OrdinalIgnoreCase)
                .Trim();
            if (string.IsNullOrEmpty(data.displayName))
            {
                data.displayName = "The Christmas Flee";
            }
        }

        data.version = CurrentVersion;
        data.savedAtIso = DateTime.UtcNow.ToString("o");
        ActiveRoomId = data.roomId;
        ActiveIsSingleplayer = data.singleplayer;

        try
        {
            var folder = FolderFor(data.singleplayer);
            EnsureFolder(folder);
            var path = PathFor(data.roomId, data.singleplayer);
            var temp = path + ".tmp";
            // Atomic replace so a crash mid-write cannot leave a half JSON that fails to load.
            File.WriteAllText(temp, JsonUtility.ToJson(data, true));
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            File.Move(temp, path);
            // Same id must not live in both rooms/ and singleplayer/.
            var twin = PathFor(data.roomId, !data.singleplayer);
            if (File.Exists(twin))
            {
                File.Delete(twin);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Room save could not be written: " + exception.Message);
        }
    }

    public static void Delete(string roomId)
    {
        if (string.IsNullOrEmpty(roomId))
        {
            return;
        }

        try
        {
            var coop = PathFor(roomId, false);
            var solo = PathFor(roomId, true);
            if (File.Exists(coop))
            {
                File.Delete(coop);
            }

            if (File.Exists(solo))
            {
                File.Delete(solo);
            }

            if (ActiveRoomId == roomId)
            {
                ActiveRoomId = string.Empty;
                ActiveIsSingleplayer = false;
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Room save could not be deleted: " + exception.Message);
        }
    }

    public static void Clear()
    {
        if (!string.IsNullOrEmpty(ActiveRoomId))
        {
            Delete(ActiveRoomId);
        }
    }

    public static string Summarize(RoomSaveData data)
    {
        if (data == null || !data.IsValid)
        {
            return string.Empty;
        }

        var name = DisplayName(data);
        var when = SavedWhen(data);
        return string.IsNullOrEmpty(when) ? name : name + "  ·  " + when;
    }

    public static string DisplayName(RoomSaveData data)
    {
        if (data == null)
        {
            return string.Empty;
        }

        var name = string.IsNullOrEmpty(data.displayName)
            ? (string.IsNullOrEmpty(data.levelName) ? data.sceneName : data.levelName)
            : data.displayName;
        if (string.IsNullOrEmpty(name))
        {
            return "The Christmas Flee";
        }

        if (name.StartsWith("Singleplayer", StringComparison.OrdinalIgnoreCase))
        {
            name = name
                .Replace("Singleplayer · ", "", StringComparison.OrdinalIgnoreCase)
                .Replace("Singleplayer", "The Christmas Flee", StringComparison.OrdinalIgnoreCase)
                .Replace("Christmas play", "The Christmas Flee", StringComparison.OrdinalIgnoreCase)
                .Trim();
        }

        return string.IsNullOrEmpty(name) ? "The Christmas Flee" : name;
    }

    public static string SavedWhen(RoomSaveData data)
    {
        return data == null ? string.Empty : FormatWhen(data.savedAtIso);
    }

    public static RoomSaveData Capture(GameFlow flow, LevelDirector level)
    {
        if (flow == null || !flow.IsServer || !flow.IsSpawned)
        {
            return null;
        }

        if (string.IsNullOrEmpty(ActiveRoomId))
        {
            return null;
        }

        var sceneName = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(sceneName) || sceneName == "SampleScene" || sceneName == "Room" || sceneName == "MainMenu")
        {
            return null;
        }

        if (flow.Ended.Value)
        {
            return null;
        }

        var existing = TryLoad();
        // Keep the folder the room was opened in; don't fork a twin when 1P seats all spirits.
        var solo = existing != null
            ? existing.singleplayer
            : (ActiveIsSingleplayer || flow.Solo.Value || SoloPlay.Active);
        var levelLabel = level != null && level.level != null ? level.level.displayName : sceneName;
        var data = new RoomSaveData
        {
            version = CurrentVersion,
            roomId = ActiveRoomId,
            singleplayer = solo,
            displayName = existing != null && !string.IsNullOrEmpty(existing.displayName)
                ? existing.displayName
                : levelLabel,
            sceneName = sceneName,
            levelName = levelLabel,
            tasksDone = flow.TasksDone.Value,
            introClear = flow.IntroClear.Value,
            ended = false,
            collapseActive = flow.CollapseStart.Value >= 0f,
            collapseElapsed = flow.CollapseStart.Value >= 0f
                ? Mathf.Max(0f, (float)flow.ServerNow - flow.CollapseStart.Value)
                : 0f,
            collapseResets = flow.CollapseResets.Value
        };

        var present = PartyMember.WithRole(RoleId.Present);
        if (present != null)
        {
            var position = present.transform.position;
            data.presentX = position.x;
            data.presentY = position.y;
        }
        else if (level != null && level.level != null)
        {
            var start = level.level.StartWorld();
            data.presentX = start.x;
            data.presentY = start.y;
        }

        var count = flow.Pieces.Count;
        data.pieceFlags = new int[count];
        data.pieceRemaining = new float[count];
        data.pieceX = new float[count];
        data.pieceY = new float[count];
        var now = (float)flow.ServerNow;
        for (var i = 0; i < count; i++)
        {
            var piece = flow.Pieces[i];
            data.pieceFlags[i] = piece.flags;
            data.pieceX[i] = piece.x;
            data.pieceY[i] = piece.y;
            if ((piece.flags & (PieceFlags.Winding | PieceFlags.Open)) != 0 && piece.until > now)
            {
                data.pieceRemaining[i] = piece.until - now;
            }
            else
            {
                data.pieceRemaining[i] = 0f;
            }
        }

        return data;
    }

    static string PathFor(string roomId, bool singleplayer) =>
        Path.Combine(FolderFor(singleplayer), roomId + ".json");

    static void EnsureFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
    }

    static RoomSaveData ReadFile(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            var data = JsonUtility.FromJson<RoomSaveData>(json);
            if (data == null)
            {
                return null;
            }

            if (string.IsNullOrEmpty(data.roomId))
            {
                data.roomId = Path.GetFileNameWithoutExtension(path);
            }

            // Files under singleplayer/ are solo even if an old save omitted the flag.
            if (path.Replace('\\', '/').Contains("/" + SoloFolderName + "/"))
            {
                data.singleplayer = true;
            }

            if (data.version < 1 || string.IsNullOrEmpty(data.sceneName) || data.ended)
            {
                return null;
            }

            return data;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Room save could not be read: " + exception.Message);
            return null;
        }
    }

    static void MigrateLegacyIfNeeded()
    {
        try
        {
            if (!File.Exists(LegacyFilePath))
            {
                return;
            }

            var json = File.ReadAllText(LegacyFilePath);
            var data = JsonUtility.FromJson<RoomSaveData>(json);
            if (data != null && !string.IsNullOrEmpty(data.sceneName) && !data.ended)
            {
                if (string.IsNullOrEmpty(data.roomId))
                {
                    data.roomId = Guid.NewGuid().ToString("N");
                }

                if (string.IsNullOrEmpty(data.displayName))
                {
                    data.displayName = string.IsNullOrEmpty(data.levelName) ? data.sceneName : data.levelName;
                }

                data.singleplayer = false;
                data.version = CurrentVersion;
                Save(data);
            }

            File.Delete(LegacyFilePath);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Legacy room save could not be migrated: " + exception.Message);
        }
    }

    static string FormatWhen(string iso)
    {
        if (string.IsNullOrEmpty(iso))
        {
            return string.Empty;
        }

        if (!TryParseUtc(iso, out var utc))
        {
            return string.Empty;
        }

        var local = DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        string clock = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (local.Date == DateTime.Now.Date)
        {
            return clock;
        }

        if (local.Date == DateTime.Now.Date.AddDays(-1))
        {
            return "Yesterday " + clock;
        }

        return local.ToString("d MMM", CultureInfo.InvariantCulture) + " " + clock;
    }

    static bool TryParseUtc(string iso, out DateTime utc)
    {
        utc = default;
        if (string.IsNullOrEmpty(iso))
        {
            return false;
        }

        // Unity throws if RoundtripKind is combined with AssumeLocal / AssumeUniversal.
        // A thrown parse used to abort the room row before Join and Delete were created.
        if (TryParseStyle(iso, DateTimeStyles.RoundtripKind, out utc)
            || TryParseStyle(iso, DateTimeStyles.None, out utc))
        {
            if (utc.Kind == DateTimeKind.Local)
            {
                utc = utc.ToUniversalTime();
            }
            else if (utc.Kind != DateTimeKind.Utc)
            {
                utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
            }

            return true;
        }

        // 2026-12-12T18:05:00...
        if (iso.Length >= 16 && iso[10] == 'T')
        {
            string stamp = iso.Length >= 19 ? iso.Substring(0, 19) : iso.Substring(0, 16);
            string pattern = stamp.Length >= 19 ? "yyyy-MM-ddTHH:mm:ss" : "yyyy-MM-ddTHH:mm";
            if (DateTime.TryParseExact(stamp, pattern, CultureInfo.InvariantCulture, DateTimeStyles.None, out utc))
            {
                utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
                return true;
            }
        }

        return false;
    }

    static bool TryParseStyle(string iso, DateTimeStyles styles, out DateTime utc)
    {
        try
        {
            return DateTime.TryParse(iso, CultureInfo.InvariantCulture, styles, out utc);
        }
        catch (ArgumentException)
        {
            utc = default;
            return false;
        }
    }
}
