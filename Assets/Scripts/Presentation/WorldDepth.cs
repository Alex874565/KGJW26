using UnityEngine;

/// <summary>
/// Draw order for props and spirits. Tall art rests on the south edge of its
/// footprint and grows north, so a piece rooted on a lower tile paints over
/// pieces rooted on the tiles above it.
/// </summary>
public static class WorldDepth
{
    // Each row owns a band, front to back: props, then a carried item, then
    // Present, Past, and Future. A prop on your tile covers you. A prop one
    // tile south covers you as well. Columns only break ties on the same row.
    const int MaxRow = 48;
    const int XStep = 4;
    const int XLimit = 40;
    const int PropSpan = XLimit * XStep;
    const int CarryBack = PropSpan + 2;
    const int PresentBack = PropSpan + 3;
    const int PastBack = PropSpan + 4;
    const int FutureBack = PropSpan + 5;
    const int RowSpan = FutureBack + 8;
    const int Base = 16;

    public static int ForProp(int row, int column, bool pickup)
    {
        return Slot(row, column) + (pickup ? 2 : 0);
    }

    /// <summary>In front of every prop rooted on this row, still behind the row to the south.</summary>
    public static int OnTopOfRow(int row)
    {
        return Front(row) + 2;
    }

    public static int ForMark(int row, int column, bool pickup)
    {
        return ForProp(row, column, pickup) + 1;
    }

    public static int ForSpirit(int row, byte role)
    {
        int back = role == RoleId.Present ? PresentBack
            : role == RoleId.Past ? PastBack
            : FutureBack;
        return Front(row) - back;
    }

    // Just in front of the carrier, and behind every prop on that same tile.
    public static int ForCarried(int row)
    {
        return Front(row) - CarryBack;
    }

    // Collapse and map pings stay above every row, including a carried item.
    public static int AboveBoard(int layer)
    {
        return Front(0) + RowSpan + layer;
    }

    static int Front(int row)
    {
        row = Mathf.Clamp(row, 0, MaxRow);
        return Base + (MaxRow - row) * RowSpan;
    }

    static int Slot(int row, int column)
    {
        return Front(row) - Tie(column) * XStep;
    }

    static int Tie(int column)
    {
        return Mathf.Clamp(column, 0, XLimit);
    }
}
