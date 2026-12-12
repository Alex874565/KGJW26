using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public class LevelStudioWindow : EditorWindow
{
    LevelDefinition level;
    PieceKind brush = PieceKind.Toy1;
    PieceKind paintBrush = PieceKind.Toy1;
    PieceKind brushLook = PieceKind.Toy1;
    PieceKind brushDoneLook = PieceKind.SnowmanBuilt;
    bool eraseMode;
    string brushTask = "";
    string brushNeeds = "";
    string brushHint = "";
    bool brushFragile;
    Vector2 scroll;
    int selected = -1;
    PieceIcon brushIcon;
    Vector2Int brushSpan;
    float brushScale = 1f;
    float cellSize = 40f;
    bool showGrid = true;
    int previewSteps;
    ulong PreviewDone => previewSteps >= 64 ? ulong.MaxValue : (1UL << previewSteps) - 1UL;
    string sizingWarning;
    void OnEnable() => wantsMouseMove = true;
    bool openQueued;
    bool openedScene;
    string openedPath;

    [MenuItem("Tools/Christmas/Level Studio")]
    public static void Open()
    {
        var window = GetWindow<LevelStudioWindow>("Level Studio");
        window.minSize = new Vector2(720f, 520f);
        window.Show();
    }

    void OnGUI()
    {
        EditorGUILayout.BeginHorizontal();
        var previous = level;
        level = (LevelDefinition)EditorGUILayout.ObjectField("Level", level, typeof(LevelDefinition), false);
        if (GUILayout.Button("New", GUILayout.Width(80f)))
        {
            CreateLevel();
        }

        EditorGUILayout.EndHorizontal();
        if (previous != level)
        {
            selected = -1;
            sizingWarning = null;
            previewSteps = 0;
        }
        if (level == null)
        {
            EditorGUILayout.HelpBox("Choose a level asset, or create one. Paint cells, then press Play.", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Undo.RecordObject(level, "Edit Level");
        level.displayName = EditorGUILayout.TextField("Name", level.displayName);
        level.nextScene = EditorGUILayout.TextField("Next scene", level.nextScene);
        level.teachControls = EditorGUILayout.Toggle("Tutorial prompts", level.teachControls);
        level.collapseOnComplete = EditorGUILayout.Toggle("Collapse when done", level.collapseOnComplete);
        level.windup = EditorGUILayout.FloatField("Past wind-up", level.windup);
        level.openWindow = EditorGUILayout.FloatField("Past window", level.openWindow);
        level.collapseSpeed = EditorGUILayout.FloatField("Collapse speed", level.collapseSpeed);
        level.warmthTasks = EditorGUILayout.TextField("Warmth tasks", level.warmthTasks ?? "");
        level.escapeHint = EditorGUILayout.TextField("Flee directions", level.escapeHint ?? "");
        level.width = Mathf.Clamp(EditorGUILayout.IntField("Width", level.width), 4, 32);
        level.height = Mathf.Clamp(EditorGUILayout.IntField("Height", level.height), 4, 32);
        level.safeCell = EditorGUILayout.Vector2IntField("Flee safe cell", level.safeCell);
        EditorGUILayout.HelpBox("Present always starts one cell above the Entrance. Flee safe cell is where they land if the collapse catches them.", MessageType.None);
        level.story = EditorGUILayout.TextArea(level.story ?? "", GUILayout.MinHeight(48f));

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "Two layers, one grid. Cell (0,0) matches tilemap cell (0,0).\n" +
            "• Tilemaps (scene) — Snow, Road, Snowy road, Wooden floor on Ground / Roads, plus Background and Collision. " +
            "Paint with Window → 2D → Tile Palette. Run Tools → Christmas → Ensure Level Tilemaps once per day scene.\n" +
            "• Level Studio — the grid shows that day's tiles. Click to paint props and puzzle pieces on top. " +
            "Shift-click an existing piece to edit it. Click the bottom-left cell of a large prop. " +
            "Footprint sets occupied cells. Art scale changes the drawn size. Hold Alt over the board to compare with Present.\n" +
            "Walls: paint on Collision when LevelWorld is present. The Wall brush here is only a fallback.",
            MessageType.Info);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(eraseMode))
        {
            var nextBrush = DrawPaintBrushPopup(paintBrush);
            if (nextBrush != paintBrush)
            {
                paintBrush = nextBrush;
                brushIcon = PieceIcon.None;
                brushSpan = Vector2Int.zero;
                brushScale = 1f;
            }
            if (!eraseMode)
            {
                brush = paintBrush;
            }
        }

        brushTask = EditorGUILayout.TextField("Task id", brushTask);
        var erasePressed = GUILayout.Toggle(eraseMode, eraseMode ? "Erasing" : "Erase", "Button", GUILayout.Width(78f));
        if (erasePressed != eraseMode)
        {
            eraseMode = erasePressed;
            brush = eraseMode ? PieceKind.Floor : paintBrush;
        }

        EditorGUILayout.EndHorizontal();
        if (!eraseMode && NeedsLookBrush(brush))
        {
            var look = DrawLookPopup(brushLook);
            if (look != brushLook)
                brushSpan = Vector2Int.zero;
            brushLook = look;
        }

        if (!eraseMode && (brush == PieceKind.Assemble || brush == PieceKind.ToolTarget || brush == PieceKind.Shard || brush == PieceKind.Gate))
        {
            brushNeeds = EditorGUILayout.TextField("Needs (csv task ids)", brushNeeds);
        }

        if (!eraseMode && brush == PieceKind.Assemble)
        {
            brushDoneLook = DrawLookPopup(brushDoneLook, "Done look");
        }

        if (!eraseMode)
        {
            var icon = (PieceIcon)EditorGUILayout.EnumPopup("Brush icon", brushIcon);
            if (icon != brushIcon)
                brushSpan = Vector2Int.zero;
            brushIcon = icon;
            var natural = DefaultSpan(brush, brushLook, brushIcon);
            if (brushSpan == Vector2Int.zero)
                brushSpan = natural;
            brushSpan = DrawSize("Brush footprint", brushSpan, natural, ref brushScale);
            brushHint = EditorGUILayout.TextField("Future hint", brushHint);
            brushFragile = EditorGUILayout.Toggle("Fragile (Future highlight)", brushFragile);
        }

        var world = WorldFor(level);
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        if (selected >= 0 && selected < level.pieces.Count)
        {
            var sel = level.pieces[selected];
            EditorGUILayout.LabelField("Selected " + sel.kind + " @" + sel.x + "," + sel.y, EditorStyles.boldLabel);
            sel.taskId = EditorGUILayout.TextField("Task id", sel.taskId ?? "");
            if (sel.kind == PieceKind.LostItem)
                sel.startsReal = EditorGUILayout.Toggle("Starts real", sel.startsReal);
            if (sel.kind == PieceKind.Interactable || sel.kind == PieceKind.FuturePick)
                sel.shuffle = EditorGUILayout.Toggle("Shuffle working choice", sel.shuffle);
            if (sel.kind == PieceKind.Gate)
                EditorGUILayout.HelpBox("Use a matching pickup task ID for a key delivery. Use Needs for automatic opening.", MessageType.Info);
            if (sel.kind == PieceKind.Speaker || sel.kind == PieceKind.Shard)
                EditorGUILayout.HelpBox(sel.kind == PieceKind.Speaker ? "Past powers the speaker while Present plays it."
                    : "Past reveals the shard, Future restores it and Present takes it.", MessageType.Info);
            if (sel.kind == PieceKind.LostItem || sel.kind == PieceKind.FuturePick || sel.kind == PieceKind.ItemSocket)
                sel.choiceGroup = EditorGUILayout.TextField("Choice group", sel.choiceGroup ?? "");
            sel.label = EditorGUILayout.TextField(sel.LegacyMemory ? "Ghost label (Past)" : "Present label", sel.label ?? "");
            sel.pastHint = EditorGUILayout.TextField("Past memory", sel.pastHint ?? "");
            sel.duringTask = EditorGUILayout.TextField("Only during task", sel.duringTask ?? "");
            sel.icon = (PieceIcon)EditorGUILayout.EnumPopup("Icon", sel.icon);
            if (sel.kind == PieceKind.Assemble)
                sel.doneIcon = (PieceIcon)EditorGUILayout.EnumPopup("Finished icon", sel.doneIcon);
            if (sel.kind == PieceKind.ToolTarget && string.IsNullOrEmpty(sel.taskId))
                EditorGUILayout.HelpBox("A target without a task lets Present try the tool and keep it.", MessageType.Info);
            sel.needs = EditorGUILayout.TextField("Needs", sel.needs ?? "");
            sel.futureHint = EditorGUILayout.TextField("Future hint", sel.futureHint ?? "");
            sel.fragile = EditorGUILayout.Toggle("Fragile", sel.fragile);
            sel.look = (PieceKind)EditorGUILayout.EnumPopup("Look", sel.look);
            sel.doneLook = (PieceKind)EditorGUILayout.EnumPopup("Done look", sel.doneLook);
            var oldSpan = new Vector2Int(sel.UsedSpanX(), sel.UsedSpanY());
            var size = DrawSize("Selected footprint", oldSpan, DefaultSpan(sel.kind, sel.look, sel.icon), ref sel.visualScale);
            if (size != oldSpan)
            {
                if (Fits(world, sel.x, sel.y, size, sel))
                {
                    sel.spanX = size.x;
                    sel.spanY = size.y;
                    sizingWarning = null;
                }
                else
                    sizingWarning = "This footprint crosses a wall, another object or the board edge.";
            }
            var preview = ArtRect(sel, catalog, out _);
            var drawn = preview.size / cellSize;
            EditorGUILayout.LabelField($"Visible size   {drawn.x:0.00} × {drawn.y:0.00} tiles", EditorStyles.miniLabel);
        }

        if (eraseMode)
        {
            EditorGUILayout.HelpBox("Erase is on — click cells to clear them. Click Erasing again to paint.", MessageType.Info);
        }

        if (!string.IsNullOrEmpty(sizingWarning))
            EditorGUILayout.HelpBox(sizingWarning, MessageType.Warning);

        EditorGUILayout.Space(4f);
        EditorGUILayout.BeginHorizontal();
        showGrid = GUILayout.Toggle(showGrid, "Cell guides", GUILayout.Width(110));
        if (GUILayout.Button("Start", GUILayout.Width(55))) previewSteps = 0;
        if (GUILayout.Button("Finished", GUILayout.Width(75))) previewSteps = level.tasks.Count;
        cellSize = EditorGUILayout.IntSlider("Zoom", Mathf.RoundToInt(cellSize), 20, 76);
        EditorGUILayout.EndHorizontal();
        if (level.tasks.Count > 0)
        {
            int maxSteps = Mathf.Min(64, level.tasks.Count);
            previewSteps = EditorGUILayout.IntSlider("Preview tasks done", Mathf.Min(previewSteps, maxSteps), 0, maxSteps);
            if (previewSteps > 0)
                EditorGUILayout.LabelField("Through " + level.tasks[previewSteps - 1].id + "   ·   Start restores original placements.", EditorStyles.miniLabel);
        }
        else previewSteps = 0;
        if (world == null)
        {
            EditorGUILayout.HelpBox("Open this level's scene to preview the tilemaps and collision.", MessageType.Info);
            RequestScene();
        }
        DrawBoard(world, catalog);

        EditorGUILayout.Space(8f);
        DrawTasks();
        EditorGUILayout.EndScrollView();

        if (GUI.changed)
        {
            EditorUtility.SetDirty(level);
        }
    }

    static readonly PieceKind[] PropBrushes =
    {
        PieceKind.Tree,
        PieceKind.TreeSnowy,
        PieceKind.TreeApple,
        PieceKind.ChristmasLights,
        PieceKind.House,
        PieceKind.PresentBox,
        PieceKind.SnowmanBroken,
        PieceKind.SnowmanBuilt,
        PieceKind.Stones,
        PieceKind.CarrotBox,
        PieceKind.Speaker,
        PieceKind.Building1,
        PieceKind.Building2,
        PieceKind.Table,
        PieceKind.TableCloth,
        PieceKind.Box1,
        PieceKind.Box2,
        PieceKind.Fence,
        PieceKind.Stocking,
        PieceKind.PetBowl,
        PieceKind.PetBowlFilled,
        PieceKind.Toy1,
        PieceKind.Toy2,
        PieceKind.Toy3,
        PieceKind.NpcMale,
        PieceKind.NpcFemale,
        PieceKind.Shovel,
        PieceKind.Scarf,
        PieceKind.Hat,
        PieceKind.SnowMound,
        PieceKind.Crate,
        PieceKind.Wreath
    };

    static readonly PieceKind[] PuzzleBrushes =
    {
        PieceKind.Wall,
        PieceKind.Entrance,
        PieceKind.FallenObstacle,
        PieceKind.FallenPath,
        PieceKind.FutureFall,
        PieceKind.Crumble,
        PieceKind.LostItem,
        PieceKind.ItemSocket,
        PieceKind.ToolTarget,
        PieceKind.Assemble,
        PieceKind.Gate,
        PieceKind.FuturePick,
        PieceKind.Shard,
        PieceKind.Bell,
        PieceKind.Door,
        PieceKind.Feast,
        PieceKind.PictureSpot,
        PieceKind.Interactable
    };

    static PieceKind DrawPaintBrushPopup(PieceKind current)
    {
        var labels = new List<string>(PropBrushes.Length + PuzzleBrushes.Length + 2);
        var kinds = new List<PieceKind>(labels.Capacity);
        var headers = new List<bool>(labels.Capacity);
        labels.Add("Props");
        kinds.Add(PieceKind.Floor);
        headers.Add(true);
        for (int i = 0; i < PropBrushes.Length; i++)
        {
            labels.Add("  " + PropLabel(PropBrushes[i]));
            kinds.Add(PropBrushes[i]);
            headers.Add(false);
        }

        labels.Add("Puzzle");
        kinds.Add(PieceKind.Floor);
        headers.Add(true);
        for (int i = 0; i < PuzzleBrushes.Length; i++)
        {
            labels.Add("  " + LabelFor(PuzzleBrushes[i]));
            kinds.Add(PuzzleBrushes[i]);
            headers.Add(false);
        }

        int index = 1;
        for (int i = 0; i < kinds.Count; i++)
        {
            if (!headers[i] && kinds[i] == current)
            {
                index = i;
            }
        }

        int next = EditorGUILayout.Popup("Brush", index, labels.ToArray());
        if (headers[next])
        {
            return current;
        }

        return kinds[next];
    }

    static PieceKind DrawLookPopup(PieceKind current, string title = "Looks like")
    {
        var labels = new string[PropBrushes.Length];
        int index = 0;
        for (int i = 0; i < PropBrushes.Length; i++)
        {
            labels[i] = LabelFor(PropBrushes[i]);
            if (PropBrushes[i] == current)
            {
                index = i;
            }
        }

        int next = EditorGUILayout.Popup(title, index, labels);
        return PropBrushes[next];
    }

    static bool NeedsLookBrush(PieceKind kind)
    {
        return kind == PieceKind.LostItem || kind == PieceKind.ItemSocket || kind == PieceKind.Assemble
            || kind == PieceKind.ToolTarget || kind == PieceKind.Gate || kind == PieceKind.FuturePick
            || kind == PieceKind.Shard;
    }

    static string PropLabel(PieceKind kind)
    {
        string size = SizeTag(kind);
        string name = LabelFor(kind);
        return string.IsNullOrEmpty(size) ? name : name + "  ·  " + size;
    }

    static string SizeTag(PieceKind kind)
    {
        int spanX = PieceLayout.SpanX(kind);
        int spanY = PieceLayout.SpanY(kind);
        if (spanX > 1 || spanY > 1)
        {
            return spanX + "×" + spanY;
        }

        return "";
    }

    static string LabelFor(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Interactable: return "Interactable (Present)";
            case PieceKind.LostItem: return "Lost item (ghost)";
            case PieceKind.ItemSocket: return "Socket (stocking, bowl, …)";
            case PieceKind.ToolTarget: return "Tool target (snow)";
            case PieceKind.Assemble: return "Assemble";
            case PieceKind.Gate: return "Gate (kids/door)";
            case PieceKind.FuturePick: return "Future pick (apples)";
            case PieceKind.Shard: return "Shard";
            case PieceKind.PictureSpot: return "Picture spot";
            case PieceKind.FallenObstacle: return "Fallen obstacle";
            case PieceKind.FallenPath: return "Fallen path";
            case PieceKind.FutureFall: return "Future fall";
            case PieceKind.Tree: return "Christmas tree";
            case PieceKind.TreeSnowy: return "Snowy tree";
            case PieceKind.TreeApple: return "Apple tree";
            case PieceKind.House: return "House";
            case PieceKind.ChristmasLights: return "Christmas lights";
            case PieceKind.PresentBox: return "Present box";
            case PieceKind.SnowmanBroken: return "Snowman destructed";
            case PieceKind.SnowmanBuilt: return "Snowman built";
            case PieceKind.Stones: return "Stones";
            case PieceKind.CarrotBox: return "Box of carrots";
            case PieceKind.Speaker: return "Speaker";
            case PieceKind.Building1: return "Building 1";
            case PieceKind.Building2: return "Building 2";
            case PieceKind.Table: return "Table";
            case PieceKind.TableCloth: return "Table with cloth";
            case PieceKind.Box1: return "Box 1";
            case PieceKind.Box2: return "Box 2";
            case PieceKind.Fence: return "Fence";
            case PieceKind.Stocking: return "Christmas stocking";
            case PieceKind.PetBowl: return "Pet bowl";
            case PieceKind.PetBowlFilled: return "Pet bowl filled";
            case PieceKind.Toy1: return "Toy 1";
            case PieceKind.Toy2: return "Toy 2";
            case PieceKind.Toy3: return "Toy 3";
            case PieceKind.NpcMale: return "NPC male";
            case PieceKind.NpcFemale: return "NPC female";
            case PieceKind.Shovel: return "Shovel";
            case PieceKind.Scarf: return "Scarf";
            case PieceKind.Hat: return "Hat";
            case PieceKind.SnowMound: return "Snow mound";
            case PieceKind.Crate: return "Crate";
            case PieceKind.Wreath: return "Wreath";
            default: return kind.ToString();
        }
    }

    void CreateLevel()
    {
        var path = EditorUtility.SaveFilePanelInProject("New level", "Level", "asset", "Save the level asset");
        if (string.IsNullOrEmpty(path))
        {
            return;
        }

        var created = ScriptableObject.CreateInstance<LevelDefinition>();
        created.displayName = "New day";
        created.width = 12;
        created.height = 10;
        AssetDatabase.CreateAsset(created, path);
        level = created;
    }

    void OnDisable()
    {
        if (!openedScene || string.IsNullOrEmpty(openedPath))
        {
            return;
        }

        var scene = EditorSceneManager.GetSceneByPath(openedPath);
        if (scene.isLoaded && !scene.isDirty && EditorSceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(scene, true);
        }

        openedScene = false;
        openedPath = null;
    }

    static Vector2Int DefaultSpan(PieceKind kind, PieceKind look, PieceIcon icon)
    {
        return new Vector2Int(PieceLayout.DefaultWidth(kind, look, icon), PieceLayout.DefaultHeight(kind, look));
    }

    Vector2Int DrawSize(string label, Vector2Int span, Vector2Int natural, ref float scale)
    {
        EditorGUILayout.BeginHorizontal();
        var value = EditorGUILayout.Vector2IntField(label, span);
        if (GUILayout.Button("Natural size", GUILayout.Width(105f)))
        {
            value = natural;
            scale = 1f;
        }
        EditorGUILayout.EndHorizontal();
        scale = EditorGUILayout.Slider("Art scale", scale > 0f ? scale : 1f, 0.35f, 2.5f);
        return new Vector2Int(Mathf.Clamp(value.x, 1, level.width), Mathf.Clamp(value.y, 1, level.height));
    }

    bool Fits(LevelWorld world, int x, int y, Vector2Int size, PlacedPiece ignore)
    {
        if (x < 0 || y < 0 || x + size.x > level.width || y + size.y > level.height)
            return false;
        foreach (var piece in level.pieces)
            if (piece != ignore && piece.kind != PieceKind.Floor &&
                Overlaps(piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY(), x, y, size.x, size.y))
                return false;

        if (world != null && world.collision != null)
            for (int j = y; j < y + size.y; j++)
            for (int i = x; i < x + size.x; i++)
                if (world.collision.HasTile(new Vector3Int(i, j, 0)))
                    return false;
        return true;
    }

    Rect CellRect(int x, int y, int width, int height)
    {
        return new Rect(x * cellSize, (level.height - y - height) * cellSize, width * cellSize, height * cellSize);
    }

    static void OutlineCell(Rect rect, Color tint)
    {
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), tint);
        EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), tint);
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), tint);
        EditorGUI.DrawRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), tint);
    }

    Rect ArtRect(PlacedPiece piece, ArtCatalog catalog, out Sprite sprite)
    {
        ulong done = PreviewDone;
        bool used = level.IsSpent(piece, done);
        sprite = PieceView.ResolveArt(piece, catalog, used && piece.kind == PieceKind.Assemble,
            false, out var size, level.AssemblyParts(piece, done));
        Vector3 center = level.FootprintCenter(piece);
        if ((used && level.ReplaceSocket(piece)) ||
            (piece.kind == PieceKind.ToolTarget && level.TaskDone(done, piece.taskId)))
            return Rect.zero;
        if (used && piece.IsPickup)
        {
            if (!PieceView.TryDelivery(level, done, piece, size, catalog, out var position, out float scale))
                return Rect.zero;
            if (!position.HasValue)
            {
                var cleared = level.pieces.Find(p => p.kind == PieceKind.ToolTarget
                    && PieceRules.NeedsListHas(p.needs, piece.taskId) && level.TaskDone(done, p.taskId));
                if (cleared != null)
                    position = level.FootprintCenter(cleared);
            }
            center = position ?? center;
            size *= scale;
        }
        var draw = new Rect(Vector2.zero, size * cellSize);
        draw.center = new Vector2(center.x, level.height - center.y - PieceLayout.ArtLift(size, piece.UsedSpanY())) * cellSize;
        return draw;
    }

    void DrawPiece(PlacedPiece piece, ArtCatalog catalog)
    {
        var rect = CellRect(piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY());
        if (piece.kind == PieceKind.Wall)
        {
            EditorGUI.DrawRect(rect, new Color(0.25f, 0.2f, 0.22f));
            return;
        }
        var draw = ArtRect(piece, catalog, out var sprite);
        if (draw.width <= 0f)
            return;
        Color original = GUI.color;
        bool used = level.IsSpent(piece, PreviewDone);
        if (used)
            GUI.color *= new Color(1f, 1f, 1f, PieceView.SpentAlpha);
        DrawSprite(draw, sprite);
        GUI.color = original;
        if (!used && piece.kind == PieceKind.LostItem && !piece.startsReal)
            OutlineCell(rect, new Color(0.45f, 0.7f, 1f, 0.85f));
    }

    void DrawBoard(LevelWorld world, ArtCatalog catalog)
    {
        float width = level.width * cellSize;
        float height = level.height * cellSize;
        EditorGUILayout.BeginHorizontal();
        GUILayout.FlexibleSpace();
        var board = GUILayoutUtility.GetRect(width, height, GUILayout.Width(width), GUILayout.Height(height));
        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        GUI.BeginGroup(board);
        var evt = Event.current;
        if (evt.type == EventType.MouseMove || evt.type == EventType.KeyDown || evt.type == EventType.KeyUp)
            Repaint();
        if (evt.type == EventType.Repaint)
        {
            // Complete the ground pass first so a sprite can extend across cells without seams.
            for (int y = 0; y < level.height; y++)
            for (int x = 0; x < level.width; x++)
            {
                var cell = CellRect(x, y, 1, 1);
                DrawTiles(world, cell, x, y);
                if (showGrid)
                {
                    var border = new Color(0, 0, 0, 0.24f);
                    EditorGUI.DrawRect(new Rect(cell.x, cell.y, cell.width, 1), border);
                    EditorGUI.DrawRect(new Rect(cell.x, cell.y, 1, cell.height), border);
                }
            }
            foreach (var p in level.pieces)
                if (p.kind != PieceKind.Floor && !p.IsPickup)
                    DrawPiece(p, catalog);
            foreach (var p in level.pieces)
                if (p.IsPickup)
                    DrawPiece(p, catalog);
            if (selected >= 0 && selected < level.pieces.Count)
            {
                var p = level.pieces[selected];
                OutlineCell(CellRect(p.x, p.y, p.UsedSpanX(), p.UsedSpanY()), Color.yellow);
            }
        }

        bool inside = new Rect(0f, 0f, width, height).Contains(evt.mousePosition);
        if (inside && evt.alt)
        {
            var player = catalog != null ? catalog.ForRole(RoleId.Present) : null;
            if (player != null && evt.type == EventType.Repaint)
            {
                var frame = new Rect(Vector2.zero, player.rect.size * (cellSize / player.pixelsPerUnit));
                frame.center = evt.mousePosition;
                DrawSprite(frame, player);
            }
        }
        else if (inside)
        {
            int x = Mathf.FloorToInt(evt.mousePosition.x / cellSize);
            int y = level.height - 1 - Mathf.FloorToInt(evt.mousePosition.y / cellSize);
            var existing = Find(x, y);
            bool select = evt.shift;
            if (select && (existing == null || existing.kind == PieceKind.Wall))
            {
                for (int i = level.pieces.Count - 1; i >= 0; i--)
                {
                    var p = level.pieces[i];
                    if (p.kind == PieceKind.Wall || p.kind == PieceKind.Floor ||
                        !ArtRect(p, catalog, out _).Contains(evt.mousePosition))
                        continue;
                    existing = p;
                    break;
                }
            }
            bool fits = select || eraseMode || Fits(world, x, y, brushSpan, existing);
            if (evt.type == EventType.Repaint)
            {
                if (!select && !eraseMode && fits && existing == null)
                {
                    Color saved = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.65f);
                    DrawPiece(NewPiece(x, y), catalog);
                    GUI.color = saved;
                }
                var span = select || eraseMode ? Vector2Int.one : brushSpan;
                var bounds = (select || eraseMode) && existing != null
                    ? CellRect(existing.x, existing.y, existing.UsedSpanX(), existing.UsedSpanY())
                    : CellRect(x, y, span.x, span.y);
                OutlineCell(bounds, !fits || eraseMode ? Color.red : Color.cyan);
            }
            if (evt.type == EventType.MouseDown && evt.button == 0)
            {
                sizingWarning = null;
                if (select)
                    selected = existing == null ? -1 : level.pieces.IndexOf(existing);
                else if (fits)
                    Paint(x, y);
                else
                    sizingWarning = "Leave room for the whole footprint. This placement would cover another piece, wall or board edge.";
                GUI.changed = true;
                evt.Use();
                Repaint();
            }
        }
        GUI.EndGroup();
    }

    LevelWorld WorldFor(LevelDefinition def)
    {
        if (def == null)
        {
            return null;
        }

        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            var world = WorldInScene(EditorSceneManager.GetSceneAt(i), def);
            if (world != null)
            {
                return world;
            }
        }

        return null;
    }

    void RequestScene()
    {
        if (openQueued || level == null || WorldFor(level) != null)
        {
            return;
        }

        openQueued = true;
        var def = level;
        EditorApplication.delayCall += () =>
        {
            openQueued = false;
            if (this == null || level != def || WorldFor(def) != null)
            {
                return;
            }

            var path = ScenePathFor(def);
            if (string.IsNullOrEmpty(path))
            {
                return;
            }

            EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            openedScene = true;
            openedPath = path;
            Repaint();
        };
    }

    static LevelWorld WorldInScene(Scene scene, LevelDefinition def)
    {
        if (!scene.isLoaded)
        {
            return null;
        }

        var roots = scene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            var directors = roots[i].GetComponentsInChildren<LevelDirector>(true);
            for (int d = 0; d < directors.Length; d++)
            {
                if (directors[d].level != def)
                {
                    continue;
                }

                return directors[d].GetComponent<LevelWorld>() ?? directors[d].GetComponentInChildren<LevelWorld>(true);
            }
        }

        return null;
    }

    static string ScenePathFor(LevelDefinition def)
    {
        var guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(def));
        if (string.IsNullOrEmpty(guid))
        {
            return null;
        }

        var scenes = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" });
        for (int i = 0; i < scenes.Length; i++)
        {
            var scenePath = AssetDatabase.GUIDToAssetPath(scenes[i]);
            if (File.ReadAllText(scenePath).Contains(guid))
            {
                return scenePath;
            }
        }

        return null;
    }

    static void DrawTiles(LevelWorld world, Rect rect, int x, int y)
    {
        var cell = new Vector3Int(x, y, 0);
        bool any = false;
        if (world != null)
        {
            any |= DrawMap(rect, world.background, cell);
            any |= DrawMap(rect, world.ground, cell);
            any |= DrawMap(rect, world.roads, cell);
            any |= DrawMap(rect, world.collision, cell);
        }

        if (!any)
        {
            EditorGUI.DrawRect(rect, new Color(0.2f, 0.22f, 0.2f));
        }
    }

    static bool DrawMap(Rect rect, Tilemap map, Vector3Int cell)
    {
        if (map == null)
        {
            return false;
        }

        var sprite = map.GetSprite(cell);
        if (sprite == null || sprite.texture == null)
        {
            return false;
        }

        var texture = sprite.texture;
        var tr = sprite.textureRect;
        var uv = new Rect(tr.x / texture.width, tr.y / texture.height, tr.width / texture.width, tr.height / texture.height);
        Color savedColor = GUI.color;
        GUI.color *= map.GetColor(cell) * map.color;
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
        GUI.color = savedColor;
        return true;
    }

    static void DrawSprite(Rect rect, Sprite sprite)
    {
        if (sprite == null || sprite.texture == null)
        {
            return;
        }

        var texture = sprite.texture;
        var tr = sprite.textureRect;
        var uv = new Rect(tr.x / texture.width, tr.y / texture.height, tr.width / texture.width, tr.height / texture.height);
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
    }


    PlacedPiece Find(int x, int y)
    {
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (piece.kind != PieceKind.Floor && piece.Covers(x, y))
            {
                return piece;
            }
        }

        return null;
    }

    void Paint(int x, int y)
    {
        if (eraseMode || brush == PieceKind.Floor)
        {
            RemoveCovering(x, y);
            selected = -1;
            return;
        }

        RemoveCovering(x, y);
        level.pieces.Add(NewPiece(x, y));
        selected = level.pieces.Count - 1;
    }

    PlacedPiece NewPiece(int x, int y)
    {
        return new PlacedPiece
        {
            kind = brush, x = x, y = y,
            spanX = brushSpan.x, spanY = brushSpan.y,
            icon = brushIcon, visualScale = brushScale,
            taskId = string.IsNullOrWhiteSpace(brushTask) ? null : brushTask.Trim(),
            look = NeedsLookBrush(brush) ? brushLook : PieceKind.Toy1,
            doneLook = brush == PieceKind.Assemble ? brushDoneLook : PieceKind.Floor,
            needs = string.IsNullOrWhiteSpace(brushNeeds) ? string.Empty : brushNeeds.Trim(),
            futureHint = string.IsNullOrWhiteSpace(brushHint) ? string.Empty : brushHint.Trim(),
            fragile = brushFragile
        };
    }

    void RemoveCovering(int x, int y)
    {
        for (int i = level.pieces.Count - 1; i >= 0; i--)
        {
            if (level.pieces[i].kind != PieceKind.Floor && level.pieces[i].Covers(x, y))
            {
                level.pieces.RemoveAt(i);
            }
        }
    }


    static bool Overlaps(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh)
    {
        return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
    }

    void DrawTasks()
    {
        EditorGUILayout.LabelField("Task order", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "The first unfinished task leads. Tasks that share a wave number are available together. " +
            "Put prerequisites before the objects they unlock. " +
            "A pickup and its destination share an ID. Use Only during task for a decoy or clue and " +
            "While carrying for a second clue on the same task. Reordering affects saves that use this board.",
            MessageType.Info);
        if (level.tasks == null)
        {
            level.tasks = new List<LevelTask>();
        }

        for (int i = 0; i < level.tasks.Count; i++)
        {
            var task = level.tasks[i];
            EditorGUILayout.BeginVertical("box");
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Task " + (i + 1), EditorStyles.boldLabel);
            int move = 0;
            using (new EditorGUI.DisabledScope(i == 0))
                if (GUILayout.Button("Up", GUILayout.Width(54))) move = -1;
            using (new EditorGUI.DisabledScope(i == level.tasks.Count - 1))
                if (GUILayout.Button("Down", GUILayout.Width(54))) move = 1;
            EditorGUILayout.EndHorizontal();
            if (move != 0)
            {
                Undo.RecordObject(level, "Change task order");
                level.tasks.RemoveAt(i);
                level.tasks.Insert(i + move, task);
                EditorUtility.SetDirty(level);
                GUIUtility.ExitGUI();
            }
            task.id = EditorGUILayout.TextField("Id", task.id);
            if (string.IsNullOrWhiteSpace(task.id) || level.TaskIndex(task.id) != i || i >= 64)
                EditorGUILayout.HelpBox("Use a unique ID and keep the board within 64 tasks.", MessageType.Warning);
            task.futureText = EditorGUILayout.TextField("Line", task.futureText);
            task.carryText = EditorGUILayout.TextField("While carrying", task.carryText ?? "");
            task.wave = EditorGUILayout.IntField("Wave", task.wave);
            task.picture = EditorGUILayout.Toggle("Place picture", task.picture);
            if (task.picture)
            {
                task.pictureCaption = EditorGUILayout.TextField("Caption", task.pictureCaption);
                task.pictureSprite = (Sprite)EditorGUILayout.ObjectField("Image", task.pictureSprite, typeof(Sprite), false);
            }

            if (GUILayout.Button("Remove task"))
            {
                level.tasks.RemoveAt(i);
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndVertical();
        }

        if (GUILayout.Button("Add task"))
        {
            level.tasks.Add(new LevelTask { id = "task", futureText = "Use the object" });
        }
    }

}
