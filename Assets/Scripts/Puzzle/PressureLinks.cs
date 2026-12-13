using System;
using System.Collections.Generic;

[Flags]
public enum PlateWeight
{
    None = 0,
    Present = 1,
    LooseItems = 2,
    FallenObstacles = 4,
    All = Present | LooseItems | FallenObstacles
}

/// <summary>Host-side pressure logic. Only state changes go through the existing piece sync.</summary>
public sealed class PressureLinks
{
    sealed class Output
    {
        public int index;
        public List<int> inputs;
        public int entrySide;
        public bool inDoorway;
    }

    readonly List<PlacedPiece> pieces;
    readonly List<int> plates = new List<int>();
    readonly List<int> items = new List<int>();
    readonly Dictionary<int, List<int>> wrecks = new Dictionary<int, List<int>>();
    readonly List<Output> outputs = new List<Output>();
    readonly Func<int, PieceSync> read;
    readonly Action<int, PieceSync> write;
    readonly Func<int, bool> available;

    public PressureLinks(List<PlacedPiece> interactive, Func<int, PieceSync> read,
        Action<int, PieceSync> write, Func<int, bool> available)
    {
        pieces = interactive;
        this.read = read;
        this.write = write;
        this.available = available;
        var groups = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (piece.IsPickup)
                items.Add(i);
            if (!piece.IsPlate)
                continue;

            plates.Add(i);
            if (!string.IsNullOrWhiteSpace(piece.connectionId))
            {
                string key = piece.connectionId.Trim();
                if (!groups.TryGetValue(key, out var group))
                    groups.Add(key, group = new List<int>());
                group.Add(i);
            }

            var sources = new List<int>();
            wrecks.Add(i, sources);
            if ((piece.plateWeights & PlateWeight.FallenObstacles) == 0)
                continue;

            for (int j = 0; j < pieces.Count; j++)
            {
                var other = pieces[j];
                // A driven piece can't also drive a plate. This prevents oscillating loops.
                if (other.HasLink || !CanWeigh(other.kind))
                    continue;
                if (piece.x < other.x + other.UsedSpanX() && other.x < piece.x + piece.UsedSpanX()
                    && piece.y < other.y + other.UsedSpanY() && other.y < piece.y + piece.UsedSpanY())
                    sources.Add(j);
            }
        }

        for (int i = 0; i < pieces.Count; i++)
        {
            var piece = pieces[i];
            if (!piece.HasLink)
                continue;
            groups.TryGetValue(piece.connectionId.Trim(), out var group);
            outputs.Add(new Output { index = i, inputs = group });
        }
    }

    public static bool CanWeigh(PieceKind kind) => PieceRules.IsDanger(kind)
        || kind == PieceKind.FallenObstacle || kind == PieceKind.FallenPath;

    public bool UsesWreck(int index)
    {
        foreach (var list in wrecks.Values)
            if (list.Contains(index))
                return true;
        return false;
    }

    bool Weighted(int index, float x, float y)
    {
        var plate = pieces[index];
        if ((plate.plateWeights & PlateWeight.Present) != 0 && plate.Covers((int)Math.Floor(x), (int)Math.Floor(y)))
            return true;

        if ((plate.plateWeights & PlateWeight.LooseItems) != 0)
        {
            foreach (int i in items)
            {
                var item = read(i);
                if ((item.flags & (PieceFlags.Materialized | PieceFlags.Carried)) != PieceFlags.Materialized)
                    continue;
                if (plate.Covers((int)Math.Floor(item.x), (int)Math.Floor(item.y)) && available(i))
                    return true;
            }
        }

        foreach (int i in wrecks[index])
        {
            byte flags = read(i).flags;
            if (PieceRules.IsPassage(pieces[i].kind, flags) && (flags & PieceFlags.Open) == 0)
                return true;
        }
        return false;
    }

    bool ShouldOpen(Output output, PlacedPiece piece, byte flags)
    {
        if ((flags & PieceFlags.LinkLockedOpen) != 0)
            return true;
        if (output.inputs == null || !available(output.index))
            return false;
        if (PieceRules.IsDanger(piece.kind) && (flags & PieceFlags.Triggered) == 0)
            return false;

        int pressed = 0;
        foreach (int i in output.inputs)
            if ((read(i).flags & PieceFlags.PlatePressed) != 0)
                pressed++;
        return SignalOpens(piece, pressed, output.inputs.Count);
    }

    // Also used by Level Studio to try combinations without moving the real party.
    public static bool SignalOpens(PlacedPiece piece, int pressed, int total)
    {
        if (total == 0) return false;
        bool signal = piece.anyPlate ? pressed > 0 : pressed == total;
        return signal != piece.closeWhenPressed;
    }

    // Opposite edges have opposite signs. Don't close a door on Present's collider.
    static int Side(PlacedPiece p, float x, float y, float radius)
    {
        float dx = x - p.x - p.UsedSpanX() * 0.5f;
        float dy = y - p.y - p.UsedSpanY() * 0.5f;
        float horizontal = Math.Abs(dx) - p.UsedSpanX() * 0.46f;
        float vertical = Math.Abs(dy) - p.UsedSpanY() * 0.46f;
        if (Math.Max(horizontal, vertical) < radius)
            return 0;
        return horizontal > vertical ? Math.Sign(dx) : Math.Sign(dy) * 2;
    }

    // Read every input first so results are independent of paint order.
    public bool Evaluate(float x, float y, float radius, bool resetCrossings = false)
    {
        bool save = false;
        foreach (int i in plates)
        {
            var state = read(i);
            bool pressed = (state.flags & PieceFlags.PlatePressed) != 0;
            if (pressed && pieces[i].latchPlate)
                continue;
            if (pressed == Weighted(i, x, y))
                continue;
            state.flags ^= PieceFlags.PlatePressed;
            write(i, state);
            save |= pieces[i].latchPlate;
        }

        foreach (var output in outputs)
        {
            var p = pieces[output.index];
            var state = read(output.index);
            byte original = state.flags;
            bool open = ShouldOpen(output, p, original);
            int side = Side(p, x, y, radius);
            if (resetCrossings)
            {
                output.entrySide = 0;
                output.inDoorway = false;
            }
            if (side == 0 && (original & PieceFlags.LinkOpen) != 0)
            {
                open = true;
                output.inDoorway = true;
            }
            if (side != 0)
            {
                if (p.stayOpenAfterCrossing && output.inDoorway && output.entrySide == -side
                    && (original & PieceFlags.LinkOpen) != 0 && (original & PieceFlags.LinkLockedOpen) == 0)
                {
                    state.flags |= PieceFlags.LinkLockedOpen;
                    save = true;
                    open = true;
                }
                output.entrySide = open ? side : 0;
                output.inDoorway = false;
            }
            if (open)
                state.flags |= PieceFlags.LinkOpen;
            else
                state.flags &= unchecked((byte)~PieceFlags.LinkOpen);
            if (state.flags != original)
                write(output.index, state);
        }
        return save;
    }
}
