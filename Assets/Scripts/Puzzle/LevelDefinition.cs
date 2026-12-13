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
    [Tooltip("Picture spots only. The pickup task Present must put down on this landmark. Empty uses Only during task while Place within is set.")]
    public string placeTask;
    [Tooltip("Picture spots only. The put-down must land within this distance of the landmark. 0 keeps the landmark visual. About 1.2 is one tile of slack.")]
    public float placeRadius;
    public string PlaceObjectId
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(placeTask))
                return placeTask.Trim();
            if (placeRadius > 0f && !string.IsNullOrWhiteSpace(duringTask))
                return duringTask.Trim();
            return "";
        }
    }
    public bool IsDropSpot => kind == PieceKind.PictureSpot && placeRadius > 0f && !string.IsNullOrEmpty(PlaceObjectId);
    [Tooltip("Items and sockets with the same group offer identical placement prompts. Only matching IDs complete.")]
    public string choiceGroup;
    [Tooltip("Lost item starts in the living world, ready for Present.")]
    public bool startsReal;
    [Tooltip("One action or Future pick with this task ID works per run. Future sees the other choices marked.")]
    public bool shuffle;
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
        || kind == PieceKind.Assemble) && PieceLayout.SolidFurniture(look);
    public bool IsPickup => kind == PieceKind.LostItem || kind == PieceKind.FuturePick;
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
    // 0 keeps the piece type's collision. 1 always blocks. 2 can be walked through.
    public int collision;

    // Pressure links are independent of task order. Blank IDs leave existing pieces alone.
    public string connectionId;
    public PlateWeight plateWeights = PlateWeight.All;
    public bool latchPlate;
    public bool anyPlate;
    public bool closeWhenPressed;
    public bool stayOpenAfterCrossing;
    public bool IsPlate => kind == PieceKind.PressurePlate;
    public bool HasLink => PieceRules.CanLink(kind) && !string.IsNullOrWhiteSpace(connectionId);
    public PlacedPiece Copy() => (PlacedPiece)MemberwiseClone();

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

        return PieceLayout.DefaultWidth(kind, look);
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
    [TextArea(2, 6)]
    [Tooltip("Shown after a successful escape before the next act (or as the final curtain).")]
    public string endingStory;
    [Tooltip("Stage background under Holly. Ignored while the card is dark.")]
    public Sprite storyImage;
    [Tooltip("Holly idle pose over the background (holly1). Hidden while the card is dark.")]
    public Sprite storyHolly;
    [Tooltip("Holly talking pose (holly2). Used while a Holly: line is on screen.")]
    public Sprite storyHollyTalk;
    [Tooltip("First cutscene (also used when storyCutscenes is empty). Prefer storyCutscenes for multi-beat intros.")]
    public Sprite storyCutscene;
    [Tooltip("Cutscenes faded in by each [Cutscene] cue, in order, over background + Holly.")]
    public Sprite[] storyCutscenes;
    [Tooltip("Final curtain / epilogue cutscene. When set, ShowEnding uses this instead of storyCutscenes.")]
    public Sprite endingCutscene;
    [Tooltip("Start on a black screen with no Holly. Story lines can also use [Dark] / [Light].")]
    public bool storyDark;
    [Tooltip("Flee tutorial art (Story/flee.png). Shown on the Run back escape briefing and the role how-to.")]
    public Sprite storyRolesImage;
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

    // Snowman stays a mound until Present packs it (first need). Dig is a separate prior task.
    public bool IsBuried(PlacedPiece piece, ulong done)
    {
        if (piece.kind != PieceKind.Assemble || piece.look != PieceKind.SnowmanBroken
            || string.IsNullOrEmpty(piece.needs))
            return false;
        int comma = piece.needs.IndexOf(',');
        string pack = comma < 0 ? piece.needs : piece.needs.Substring(0, comma);
        return !TaskDone(done, pack.Trim());
    }

    public bool IsSpent(PlacedPiece piece, ulong done)
    {
        if (piece.kind == PieceKind.Assemble)
        {
            // Parts have to be placed. Sharing a task id with a wreath or socket must not finish the prop.
            if (!string.IsNullOrWhiteSpace(piece.needs))
                return PieceRules.NeedsAllDone(piece.needs, id => TaskDone(done, id));
            return TaskDone(done, piece.taskId);
        }
        return (piece.IsPickup || piece.kind == PieceKind.ItemSocket || PieceRules.IsAction(piece.kind))
            && TaskDone(done, piece.taskId);
    }

    // Keep lit landmarks bright while ordinary finished props fade.
    public static bool IsLit(PlacedPiece piece, bool complete)
    {
        return piece.look == PieceKind.FireplaceLit || (complete && piece.kind == PieceKind.Assemble
            && (piece.doneLook == PieceKind.FireplaceLit || piece.doneLook == PieceKind.Tree));
    }

    public static bool ReplaceSocket(PlacedPiece socket)
    {
        // A delivery replaces the place marker. Physical supports stay underneath the item.
        return socket.kind == PieceKind.ItemSocket
            && (socket.look == PieceKind.Scarf || socket.look == PieceKind.Ornament);
    }

    public bool HasGroundPlacement(string taskId)
    {
        if (string.IsNullOrEmpty(taskId) || pieces == null)
            return false;
        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (piece != null && piece.IsDropSpot && piece.PlaceObjectId == taskId)
                return true;
        }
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

    public static DeliveryPose Fit(PlacedPiece item, Vector2 size, PlacedPiece target, Vector2 art,
        bool hasSnowman)
    {
        float x = 0f, y = 0f, width = 1f, height = 1f;
        if (target.kind == PieceKind.Assemble)
        {
            string[] slots = target.needs.Split(',');
            int index = Array.FindIndex(slots, id => id.Trim() == item.taskId);
            if (target.look == PieceKind.SnowmanBroken && hasSnowman)
            {
                // Hat, scarf, nose and two buttons, relative to the artist's bare snowman.
                switch (index)
                {
                    case 1: y = 0.42f; width = 0.65f; height = 0.31f; break;
                    case 2: y = 0.06f; width = 0.75f; height = 0.26f; break;
                    case 3: y = 0.22f; width = 0.27f; height = 0.15f; break;
                    case 4: y = -0.13f; width = 0.17f; height = 0.09f; break;
                    case 5: y = -0.28f; width = 0.17f; height = 0.09f; break;
                }
            }
            else if (target.look == PieceKind.Tree)
            {
                // Topper, then left and right branches, then lower branches.
                switch (index)
                {
                    case 0: y = 0.36f; width = 0.28f; height = 0.22f; break;
                    case 1: x = -0.2f; y = 0.06f; width = 0.26f; height = 0.22f; break;
                    case 2: x = 0.2f; y = -0.16f; width = 0.24f; height = 0.26f; break;
                    default:
                        x = ((index % 3) - 1) * 0.2f;
                        y = -0.28f;
                        width = 0.22f;
                        height = 0.2f;
                        break;
                }
            }
            else if (target.look == PieceKind.Table)
            {
                switch (index)
                {
                    case 0: x = -0.32f; y = 0.02f; width = 0.28f; height = 0.5f; break;
                    case 1: x = 0.32f; y = 0.02f; width = 0.28f; height = 0.5f; break;
                    default: y = 0.12f; width = 0.36f; height = 0.28f; break;
                }
            }
            else if (target.look == PieceKind.Fireplace)
            {
                switch (index)
                {
                    case 0: y = -0.08f; width = 0.62f; height = 0.32f; break;
                    default: x = 0.3f; y = 0.16f; width = 0.22f; height = 0.2f; break;
                }
            }
            else
            {
                // Lay out loose parts in a stable order until the completed sprite takes over.
                int skip = target.look == PieceKind.SnowmanBroken ? 1 : 0;
                int count = Math.Max(1, slots.Length - skip);
                x = (Math.Max(0, index - skip) + 0.5f) / count - 0.5f;
                y = 0.18f;
                width = 0.9f / count;
                height = 0.68f;
            }
        }
        else switch (target.look)
        {
            case PieceKind.Bed:
                x = 0.15f; y = 0.1f; width = 0.42f; height = 0.58f;
                break;
            case PieceKind.Bowl:
                y = 0.23f; width = 0.6f; height = 0.7f;
                break;
            case PieceKind.Crate:
                y = 0.43f; width = 0.88f; height = 1.24f;
                break;
            case PieceKind.Post:
            case PieceKind.Fence:
                y = 0.06f; width = 0.85f; height = 0.82f;
                break;
            case PieceKind.Stocking:
                x = 0.13f; y = 0.38f; width = 0.68f; height = 0.52f;
                break;
        }
        return new DeliveryPose
        {
            offset = new Vector2(x * art.x, y * art.y + PieceLayout.ArtLift(art, target.UsedSpanY())),
            scale = Mathf.Min(1f, Mathf.Min(art.x * width / size.x, art.y * height / size.y))
        };
    }
}
