using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PlacedPiece
{
    public PieceKind kind;
    public int x;
    public int y;
    public string taskId;
    public string label;
    public string pastHint;
    [Tooltip("Only offer this clue or decoy during this task. Empty uses the piece task ID.")]
    public string duringTask;
    [Tooltip("Items and sockets with the same group offer identical placement prompts. Only matching IDs complete.")]
    public string choiceGroup;
    [Tooltip("Lost item starts in the living world, ready for Present.")]
    public bool startsReal;
    [Tooltip("One action or Future pick with this task ID works per run. Future sees the other choices marked.")]
    public bool shuffle;
    public PieceIcon icon;
    public PieceIcon doneIcon;
    // Older ghost pieces stored Past's memory in label.
    public bool LegacyMemory => kind == PieceKind.LostItem && !startsReal && string.IsNullOrEmpty(pastHint);
    public string PastMemory => LegacyMemory ? label : pastHint;
    [Tooltip("Cells wide from this anchor. 0 uses the catalog. A tree with no span stays 1×1.")]
    public int spanX;
    [Tooltip("Cells tall from this anchor. 0 uses the catalog. A tree with no span stays 1×1.")]
    public int spanY;
    [Tooltip("Multiplier for the visible sprite. The footprint stays fixed. Zero uses the natural size.")]
    public float visualScale = 1f;
    public float VisualScale => visualScale > 0f ? visualScale : 1f;
    public bool SolidFurniture => (kind == PieceKind.ItemSocket || kind == PieceKind.PictureSpot
        || kind == PieceKind.Assemble) && PieceLayout.SolidFurniture(icon);
    public bool IsPickup => kind == PieceKind.LostItem || kind == PieceKind.FuturePick;
    public bool DrawsParts => icon == PieceIcon.SnowmanBase || icon == PieceIcon.Hearth;
    [Tooltip("Sprite a lost item / socket / assemble / pick uses.")]
    public PieceKind look = PieceKind.Toy1;
    [Tooltip("Assemble done sprite, or Gate/ToolTarget art override.")]
    public PieceKind doneLook = PieceKind.Floor;
    [Tooltip("Comma-separated task ids: assemble parts, tool required, or shard prerequisites.")]
    public string needs = string.Empty;
    [Tooltip("Only Future sees this hint on the piece.")]
    public string futureHint = string.Empty;
    [Tooltip("Future sees a danger highlight; Present should not use this prop.")]
    public bool fragile;

    public bool HasStoredSpan()
    {
        return spanX >= 1 && spanY >= 1;
    }

    public int UsedSpanX()
    {
        if (HasStoredSpan())
        {
            return spanX;
        }

        // Days saved before the Christmas tree brush stored a span are one cell.
        if (kind == PieceKind.Tree)
        {
            return 1;
        }

        return PieceLayout.DefaultWidth(kind, look, icon);
    }

    public int UsedSpanY()
    {
        if (HasStoredSpan())
        {
            return spanY;
        }

        if (kind == PieceKind.Tree)
        {
            return 1;
        }

        return PieceLayout.DefaultHeight(kind, look);
    }

    public bool Covers(int cx, int cy)
    {
        return cx >= x && cy >= y && cx < x + UsedSpanX() && cy < y + UsedSpanY();
    }
}

[Serializable]
public class LevelTask
{
    public string id;
    [TextArea(1, 3)]
    [Tooltip("What Future reads. Point at a normal object to interact with, not a color.")]
    public string futureText = string.Empty;
    [Tooltip("Optional second clue for Future while Present carries the current item.")]
    public string carryText;
    public bool picture;
    public string pictureCaption = string.Empty;
    [Tooltip("Reference image of a place on the map for Future.")]
    public Sprite pictureSprite;
    [Tooltip("Tasks with the same number above 0 are all available at once. 0 waits its turn.")]
    public int wave;
}

[CreateAssetMenu(menuName = "Carol/Level", fileName = "Level")]
public class LevelDefinition : ScriptableObject
{
    public string displayName;
    public bool teachControls;
    public string nextScene;
    public bool collapseOnComplete;
    public float windup = 0.75f;
    public float openWindow = 1.6f;
    public float collapseSpeed = 1.65f;
    [Tooltip("Comma-separated tasks that gradually warm the floor and walls.")]
    public string warmthTasks;
    public string escapeHint;
    public int width = 12;
    public int height = 10;
    [Tooltip("Where Present lands if the collapse catches the party (near the day's goal).")]
    public Vector2Int safeCell = new Vector2Int(5, 2);
    [TextArea(2, 6)]
    public string story;
    public List<PlacedPiece> pieces = new List<PlacedPiece>();
    public List<LevelTask> tasks = new List<LevelTask>();

    public Vector3 CellCenter(int x, int y)
    {
        return new Vector3(x + 0.5f, y + 0.5f, 0f);
    }

    /// <summary>Play start: one cell above the Entrance, or safeCell if there is none.</summary>
    public Vector3 StartWorld()
    {
        if (pieces != null)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                if (pieces[i].kind != PieceKind.Entrance)
                {
                    continue;
                }

                int x = pieces[i].x;
                int y = pieces[i].y + 1;
                if (y < 0)
                {
                    y = pieces[i].y;
                }

                if (y >= height)
                {
                    y = Mathf.Max(0, height - 1);
                }

                return CellCenter(x, y);
            }
        }

        return CellCenter(safeCell.x, safeCell.y);
    }

    public Vector3 EscapeSafeWorld()
    {
        return CellCenter(safeCell.x, safeCell.y);
    }

    public Vector3 FootprintCenter(PlacedPiece piece)
    {
        return new Vector3(piece.x + piece.UsedSpanX() * 0.5f, piece.y + piece.UsedSpanY() * 0.5f, 0f);
    }

    public int CurrentTaskIndex(ulong done)
    {
        for (int i = 0; tasks != null && i < tasks.Count && i < 64; i++)
            if ((done & (1UL << i)) == 0)
                return i;
        return -1;
    }

    public int TaskIndex(string id)
    {
        if (string.IsNullOrEmpty(id) || tasks == null)
        {
            return -1;
        }

        for (int i = 0; i < tasks.Count; i++)
        {
            if (tasks[i].id == id)
            {
                return i;
            }
        }

        return -1;
    }

    public int InteractiveCount()
    {
        int count = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            if (PieceRules.IsInteractive(pieces[i].kind))
            {
                count++;
            }
        }

        return count;
    }

    public bool TaskDone(ulong done, string id)
    {
        int index = TaskIndex(id);
        return index >= 0 && index < 64 && (done & (1UL << index)) != 0;
    }

    // Both the studio and live play reconstruct the drawing from saved task bits.
    public int AssemblyParts(PlacedPiece piece, ulong done)
    {
        if (piece.kind != PieceKind.Assemble || !piece.DrawsParts || string.IsNullOrEmpty(piece.needs))
            return 0;
        int result = 0;
        var ids = piece.needs.Split(',');
        for (int i = 0; i < ids.Length && i < 6; i++)
            if (TaskDone(done, ids[i].Trim()))
                result |= 1 << i;
        return result;
    }

    public bool IsSpent(PlacedPiece piece, ulong done)
    {
        if (piece.kind == PieceKind.Assemble)
            return TaskDone(done, piece.taskId) || (!string.IsNullOrWhiteSpace(piece.needs)
                && PieceRules.NeedsAllDone(piece.needs, id => TaskDone(done, id)));
        return (piece.IsPickup || piece.kind == PieceKind.ItemSocket || PieceRules.IsAction(piece.kind))
            && TaskDone(done, piece.taskId);
    }

    // A floor marker is replaced by the delivery. Keep physical furniture and hanging hooks.
    public bool ReplaceSocket(PlacedPiece socket)
    {
        if (socket.kind != PieceKind.ItemSocket)
            return false;
        if (socket.icon != PieceIcon.Hook && socket.icon != PieceIcon.Plate)
            return false;
        foreach (var item in pieces)
            if (item.IsPickup && item.taskId == socket.taskId)
                return socket.icon == PieceIcon.Plate ? item.icon == PieceIcon.Chair
                    : item.look != PieceKind.Stocking && item.look != PieceKind.ChristmasLights;
        return false;
    }

    public PlacedPiece DeliveryTarget(string id)
    {
        if (string.IsNullOrEmpty(id))
            return null;
        PlacedPiece assembly = null;
        foreach (var piece in pieces)
        {
            if ((piece.kind == PieceKind.ItemSocket || piece.kind == PieceKind.Gate) && piece.taskId == id)
                return piece;
            if (piece.kind == PieceKind.Assemble && assembly == null && PieceRules.NeedsListHas(piece.needs, id))
                assembly = piece;
        }
        return assembly;
    }
}

// Coordinates are fractions of the destination drawing, measured from its center.
public struct DeliveryPose
{
    public Vector2 offset;
    public float scale;

    public static DeliveryPose Fit(PlacedPiece item, Vector2 size, PlacedPiece target, Vector2 art)
    {
        float x = 0f, y = 0f, width = 1f, height = 1f;
        if (target.kind == PieceKind.Assemble)
        {
            // Reserve a stable slot for every part of a custom recipe, even on restore.
            string[] slots = target.needs.Split(',');
            int index = Array.FindIndex(slots, id => id.Trim() == item.taskId);
            x = (Math.Max(0, index) + 0.5f) / slots.Length - 0.5f;
            width = 0.86f / slots.Length;
            height = 0.68f;
        }
        else switch (target.icon)
        {
            case PieceIcon.Bed:
                x = 0.15f; y = 0.1f; width = 0.42f; height = 0.58f;
                break;
            case PieceIcon.Plate:
                y = 0.18f; width = 0.8f; height = 0.84f;
                break;
            case PieceIcon.Arch:
                y = 0.23f; width = 0.86f; height = 0.5f;
                break;
            case PieceIcon.Stairs:
                x = 0.26f; y = 0.1f; width = 0.4f; height = 0.58f;
                break;
            case PieceIcon.Hook:
                y = -0.75f;
                x = item.look == PieceKind.Stocking ? -0.16f : 0f;
                width = 2f; height = 1.5f;
                break;
            default:
                if (target.look == PieceKind.Stocking)
                {
                    x = 0.13f; y = 0.38f; width = 0.68f; height = 0.52f;
                }
                break;
        }
        return new DeliveryPose
        {
            offset = new Vector2(x * art.x, y * art.y + PieceLayout.ArtLift(art, target.UsedSpanY())),
            scale = Mathf.Min(1f, Mathf.Min(art.x * width / size.x, art.y * height / size.y))
        };
    }
}
