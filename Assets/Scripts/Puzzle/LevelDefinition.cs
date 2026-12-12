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
    [Tooltip("Cells wide from this anchor. 0 uses the catalog. A tree with no span stays 1×1.")]
    public int spanX;
    [Tooltip("Cells tall from this anchor. 0 uses the catalog. A tree with no span stays 1×1.")]
    public int spanY;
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

        return PieceLayout.SpanX(kind);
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

        return PieceLayout.SpanY(kind);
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
    public bool picture;
    public string pictureCaption = string.Empty;
    [Tooltip("Reference image of a place on the map for Future.")]
    public Sprite pictureSprite;
}

[CreateAssetMenu(menuName = "Carol/Level", fileName = "Level")]
public class LevelDefinition : ScriptableObject
{
    public string displayName;
    public string nextScene;
    public bool collapseOnComplete;
    public float windup = 0.75f;
    public float openWindow = 1.6f;
    public float collapseSpeed = 1.65f;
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
}
