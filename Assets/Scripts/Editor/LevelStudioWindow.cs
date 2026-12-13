using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

public class LevelStudioWindow : EditorWindow
{
    enum Tool { Paint, Select, Erase }
    enum Panel { Brush, Piece, Links, Tasks, Level }

    static readonly string[] Panels = { "Brush", "Piece", "Links", "Tasks", "Level" };
    static readonly string[] Modes = { "Paint", "Select", "Erase" };
    static readonly string[] Layers = { "Objects", "Plates" };
    static readonly string[] Responses = { "Open", "Close" };
    static readonly string[] Conditions = { "All plates", "Any plate" };

    [SerializeField] LevelDefinition level;
    [SerializeField] PlacedPiece stamp = new PlacedPiece { kind = PieceKind.Toy1 };
    [SerializeField] Panel panel;
    [SerializeField] Tool tool;
    PieceKind brush => stamp.kind;
    bool eraseMode => tool == Tool.Erase;
    Vector2Int brushSpan => new Vector2Int(stamp.UsedSpanX(), stamp.UsedSpanY());
    PieceKind lastObject = PieceKind.FallenObstacle;
    bool plateLayer;
    bool showLinks = true;
    bool autoFit = true;
    bool help;
    string search = "";
    string cellInfo;
    Vector2 boardScroll;
    readonly Vector2[] panelScroll = new Vector2[Panels.Length];
    readonly HashSet<LevelTask> expandedTasks = new HashSet<LevelTask>();
    readonly HashSet<PlacedPiece> previewPressed = new HashSet<PlacedPiece>();
    readonly HashSet<PlacedPiece> previewOpen = new HashSet<PlacedPiece>();
    readonly Dictionary<PieceKind, PlacedPiece> recentBrushes = new Dictionary<PieceKind, PlacedPiece>();
    int selected = -1;
    PlacedPiece Selection => level != null && selected >= 0 && selected < level.pieces.Count
        ? level.pieces[selected] : null;
    int dragging = -1;
    int dragGrabX;
    int dragGrabY;
    bool dragChanged;
    bool dragBlocked;
    bool dragRecorded;
    int dragUndoGroup;
    float cellSize = 40f;
    bool showGrid = true;
    int previewSteps;
    ulong PreviewDone => previewSteps >= 64 ? ulong.MaxValue : (1UL << previewSteps) - 1UL;
    string sizingWarning;
    [System.NonSerialized] List<PlacedPiece> paintOrder;
    bool openQueued;
    bool openedScene;
    string openedPath;

    void OnEnable()
    {
        wantsMouseMove = true;
        minSize = new Vector2(760f, 480f);
        plateLayer = stamp.IsPlate;
        Undo.undoRedoPerformed += Repaint;
    }

    [MenuItem("Tools/Christmas/Level Studio")]
    public static void Open() => GetWindow<LevelStudioWindow>("Level Studio").Show();

    void OnGUI()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Level Studio", EditorStyles.boldLabel, GUILayout.Width(90));
        var previous = level;
        level = (LevelDefinition)EditorGUILayout.ObjectField(level, typeof(LevelDefinition), false, GUILayout.MaxWidth(285));
        if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(50)))
            CreateLevel();
        GUILayout.FlexibleSpace();
        if (level != null)
            GUILayout.Label($"{level.width} × {level.height}     {level.pieces.Count} pieces     {level.tasks.Count} tasks", EditorStyles.miniLabel);
        help = GUILayout.Toggle(help, "Help", EditorStyles.toolbarButton, GUILayout.Width(52));
        EditorGUILayout.EndHorizontal();
        if (previous != level)
        {
            selected = dragging = -1;
            sizingWarning = null;
            previewSteps = 0;
            expandedTasks.Clear();
            previewPressed.Clear();
            recentBrushes.Clear();
            boardScroll = Vector2.zero;
            autoFit = true;
            if (panel == Panel.Piece) panel = Panel.Brush;
        }
        if (level == null)
        {
            EditorGUILayout.HelpBox("Choose a level above or create a level asset to start painting.", MessageType.Info);
            return;
        }

        HandleKeys();
        var world = WorldFor(level);
        var catalog = Resources.Load<ArtCatalog>("Carol/ArtCatalog");
        if (world == null)
            RequestScene();

        if (help)
            EditorGUILayout.HelpBox("B paints, V selects, E erases and F fits the board. Drag to move. Shift-click inspects without painting. Hold Alt to compare with Present. " +
                "Paint from the bottom-left cell. The footprint controls occupied cells and art scale controls the drawing. " +
                "Switch between Objects and Plates to work on overlapping pieces.\n" +
                "Use Window → 2D → Tile Palette for ground, roads, background and collision. Run Tools → Christmas → Ensure Level Tilemaps if LevelWorld is missing. " +
                "The Wall brush is a fallback. Both grids share the same origin.", MessageType.Info);

        Undo.RecordObject(level, "Edit Level");
        EditorGUILayout.BeginHorizontal();
        float sidebar = Mathf.Clamp(position.width * 0.30f, 312, 392);
        EditorGUILayout.BeginVertical(GUILayout.Width(sidebar), GUILayout.ExpandHeight(true));
        var next = (Panel)GUILayout.Toolbar((int)panel, Panels, GUILayout.Height(24));
        if (next != panel)
        {
            panel = next;
            GUI.FocusControl(null);
            if (panel == Panel.Brush) SetTool(Tool.Paint);
            if (panel == Panel.Piece || panel == Panel.Links) SetTool(Tool.Select);
        }

        int index = (int)panel;
        panelScroll[index] = EditorGUILayout.BeginScrollView(panelScroll[index], GUILayout.Width(sidebar));
        float oldWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 115;
        EditorGUI.BeginChangeCheck();
        switch (panel)
        {
            case Panel.Brush: DrawBrush(world, catalog); break;
            case Panel.Piece: DrawSelection(world, catalog); break;
            case Panel.Links: DrawConnections(); break;
            case Panel.Tasks: DrawTasks(); break;
            case Panel.Level: DrawSettings(); break;
        }
        if (EditorGUI.EndChangeCheck() && (index == (int)Panel.Piece || index == (int)Panel.Tasks || index == (int)Panel.Level))
            EditorUtility.SetDirty(level);
        EditorGUIUtility.labelWidth = oldWidth;
        EditorGUILayout.EndScrollView();
        EditorGUILayout.EndVertical();

        EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        DrawTools();
        DrawBoard(world, catalog);
        DrawPreview();
        EditorGUILayout.EndVertical();
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label(cellInfo ?? (world == null ? "Open the level scene to preview tilemaps and collision." : "Shift-click to inspect  ·  Drag to move  ·  Alt for player scale"), EditorStyles.miniLabel);
        GUILayout.FlexibleSpace();
        GUILayout.Label(Selection == null ? "" : $"Selected   {LabelFor(Selection.kind)}   ({Selection.x}, {Selection.y})", EditorStyles.miniLabel);
        EditorGUILayout.EndHorizontal();
    }

    void SetTool(Tool next)
    {
        tool = next;
        sizingWarning = null;
        GUI.FocusControl(null);
        if (tool == Tool.Paint)
        {
            plateLayer = stamp.IsPlate;
            panel = Panel.Brush;
        }
    }

    void HandleKeys()
    {
        var e = Event.current;
        if (e.type != EventType.KeyDown || EditorGUIUtility.editingTextField || e.control || e.command || e.alt || dragging >= 0)
            return;
        switch (e.keyCode)
        {
            case KeyCode.B: SetTool(Tool.Paint); break;
            case KeyCode.V: SetTool(Tool.Select); break;
            case KeyCode.E: SetTool(Tool.Erase); break;
            case KeyCode.F: autoFit = true; break;
            default: return;
        }
        e.Use();
        Repaint();
    }

    void DrawTools()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        var mode = (Tool)GUILayout.Toolbar((int)tool, Modes, EditorStyles.toolbarButton, GUILayout.Width(163));
        if (mode != tool) SetTool(mode);
        GUILayout.Space(6);
        bool plates = GUILayout.Toolbar(plateLayer ? 1 : 0, Layers, EditorStyles.toolbarButton, GUILayout.Width(120)) == 1;
        if (plates != plateLayer)
        {
            plateLayer = plates;
            if (tool == Tool.Paint)
                ChooseBrush(plates ? PieceKind.PressurePlate : lastObject);
        }
        GUILayout.FlexibleSpace();
        showGrid = GUILayout.Toggle(showGrid, "Grid", EditorStyles.toolbarButton, GUILayout.Width(44));
        showLinks = GUILayout.Toggle(showLinks, "Links", EditorStyles.toolbarButton, GUILayout.Width(48));
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.BeginHorizontal();
        string hint = eraseMode ? "Erase on " + Layers[plateLayer ? 1 : 0] + " layer"
            : tool == Tool.Select ? "Click to inspect or drag to move" : "Painting   " + LabelFor(brush);
        GUILayout.Label(hint, EditorStyles.miniBoldLabel, GUILayout.ExpandWidth(true));
        if (GUILayout.Button("Fit", EditorStyles.miniButton, GUILayout.Width(36))) autoFit = true;
        EditorGUI.BeginChangeCheck();
        float zoom = GUILayout.HorizontalSlider(cellSize, 10, 76, GUILayout.Width(80));
        if (EditorGUI.EndChangeCheck())
        {
            autoFit = false;
            cellSize = Mathf.Round(zoom);
        }
        GUILayout.Label(Mathf.RoundToInt(cellSize) + " px", EditorStyles.miniLabel, GUILayout.Width(38));
        EditorGUILayout.EndHorizontal();
        if (!string.IsNullOrEmpty(sizingWarning))
            EditorGUILayout.HelpBox(sizingWarning, MessageType.Warning);
    }

    void DrawPreview()
    {
        int max = Mathf.Min(64, level.tasks.Count);
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
        GUILayout.Label("Preview", EditorStyles.miniBoldLabel, GUILayout.Width(55));
        if (GUILayout.Button("Start", EditorStyles.toolbarButton, GUILayout.Width(48)))
        {
            previewSteps = 0;
            previewPressed.Clear();
        }
        using (new EditorGUI.DisabledScope(max == 0))
            previewSteps = EditorGUILayout.IntSlider(Mathf.Min(previewSteps, max), 0, max);
        if (GUILayout.Button("Finished", EditorStyles.toolbarButton, GUILayout.Width(65))) previewSteps = max;
        EditorGUILayout.EndHorizontal();
        GUILayout.Label(previewSteps == 0 ? "Original placements" : "Tasks complete through " + level.tasks[previewSteps - 1].id, EditorStyles.miniLabel);
    }

    static void Heading(string text)
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
    }

    void DrawSettings()
    {
        Heading("Day");
        level.displayName = EditorGUILayout.TextField("Name", level.displayName);
        level.nextScene = EditorGUILayout.TextField("Next scene", level.nextScene);
        level.teachControls = EditorGUILayout.Toggle("Tutorial prompts", level.teachControls);
        level.warmthTasks = EditorGUILayout.TextField("Warmth tasks", level.warmthTasks ?? "");
        EditorGUILayout.LabelField("Story", EditorStyles.miniBoldLabel);
        level.story = EditorGUILayout.TextArea(level.story ?? "", EditorStyles.textArea, GUILayout.MinHeight(76));
        EditorGUILayout.HelpBox(
            "Tag lines with You:, Holly:, Musical:, or Narrator:. Narrator shows no name — only the tinted text. Untagged text is Narrator. Enter shows all / next line; hold Enter 1.5s to skip.\n" +
            "Stage: background + Holly unless dark. Cutscene fades in over both. Directives: [Dark] [Light] [Cutscene] [CutsceneOff].",
            MessageType.None);
        EditorGUILayout.LabelField("Ending story (after escape)", EditorStyles.miniLabel);
        level.endingStory = EditorGUILayout.TextArea(level.endingStory ?? "", EditorStyles.textArea, GUILayout.MinHeight(48));
        level.storyImage = (Sprite)EditorGUILayout.ObjectField("Story background", level.storyImage, typeof(Sprite), false);
        level.storyHolly = (Sprite)EditorGUILayout.ObjectField("Story Holly (idle)", level.storyHolly, typeof(Sprite), false);
        level.storyHollyTalk = (Sprite)EditorGUILayout.ObjectField("Story Holly (talk)", level.storyHollyTalk, typeof(Sprite), false);
        level.storyCutscene = (Sprite)EditorGUILayout.ObjectField("Story cutscene (fallback)", level.storyCutscene, typeof(Sprite), false);
        level.endingCutscene = (Sprite)EditorGUILayout.ObjectField("Epilogue cutscene", level.endingCutscene, typeof(Sprite), false);
        SerializedObject so = new SerializedObject(level);
        so.Update();
        EditorGUILayout.PropertyField(so.FindProperty("storyCutscenes"), true);
        so.ApplyModifiedProperties();
        level.storyDark = EditorGUILayout.Toggle("Start dark", level.storyDark);
        level.storyRolesImage = (Sprite)EditorGUILayout.ObjectField("Flee tutorial art", level.storyRolesImage, typeof(Sprite), false);
        Heading("Board");
        level.width = Mathf.Clamp(EditorGUILayout.IntField("Width", level.width), 4, 32);
        level.height = Mathf.Clamp(EditorGUILayout.IntField("Height", level.height), 4, 32);
        EditorGUILayout.HelpBox("Present starts one cell above the entrance.", MessageType.None);
        Heading("Past");
        level.windup = EditorGUILayout.FloatField("Wind-up", level.windup);
        level.openWindow = EditorGUILayout.FloatField("Open window", level.openWindow);
        Heading("Escape");
        level.collapseOnComplete = EditorGUILayout.Toggle("Collapse on finish", level.collapseOnComplete);
        level.collapseSpeed = EditorGUILayout.FloatField("Collapse speed", level.collapseSpeed);
        level.escapeHint = EditorGUILayout.TextField("Flee directions", level.escapeHint ?? "");
        level.safeCell = EditorGUILayout.Vector2IntField("Flee safe cell", level.safeCell);
        EditorGUILayout.HelpBox("The party returns to this cell after a failed escape.", MessageType.None);
    }

    void ChooseBrush(PieceKind kind)
    {
        if (!stamp.IsPlate) lastObject = stamp.kind;
        plateLayer = kind == PieceKind.PressurePlate;
        if (kind != stamp.kind)
        {
            var look = stamp.look;
            // Landmarks keep a 1×1 footprint so a wide "Looks like" (library, bed) can sit on one plate.
            var size = kind == PieceKind.PictureSpot ? Vector2Int.one : DefaultSpan(kind, look);
            recentBrushes[stamp.kind] = stamp;
            stamp = recentBrushes.TryGetValue(kind, out var saved) ? saved : new PlacedPiece
            {
                kind = kind, look = look, spanX = size.x, spanY = size.y,
                doneLook = kind == PieceKind.Assemble ? PieceKind.SnowmanBuilt : PieceKind.Floor,
                connectionId = kind == PieceKind.PressurePlate || kind == PieceKind.Gate ? stamp.connectionId : ""
            };
            if (kind == PieceKind.PictureSpot && stamp.UsedSpanX() * stamp.UsedSpanY() != 1)
            {
                stamp.spanX = 1;
                stamp.spanY = 1;
            }
        }
        search = "";
        panelScroll[(int)Panel.Brush] = Vector2.zero;
        SetTool(Tool.Paint);
    }

    void DrawBrush(LevelWorld world, ArtCatalog catalog)
    {
        Heading("Paint a piece");
        EditorGUILayout.BeginHorizontal();
        search = EditorGUILayout.TextField(search, EditorStyles.toolbarSearchField);
        if (GUILayout.Button("Clear", EditorStyles.miniButton, GUILayout.Width(44)))
        {
            search = "";
            GUI.FocusControl(null);
        }
        EditorGUILayout.EndHorizontal();
        if (search.Length > 0)
        {
            bool found = false;
            foreach (var list in new[] { PuzzleBrushes, PropBrushes })
            foreach (var kind in list)
            {
                if (LabelFor(kind).IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0
                    && kind.ToString().IndexOf(search, System.StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                found = true;
                if (GUILayout.Button(PropLabel(kind), EditorStyles.miniButton))
                {
                    ChooseBrush(kind);
                    return;
                }
            }
            if (!found)
                EditorGUILayout.HelpBox("No matching brushes.", MessageType.None);
            return;
        }
        var chosen = DrawPaintBrushPopup(brush);
        if (chosen != brush) ChooseBrush(chosen);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Plate", EditorStyles.miniButtonLeft)) ChooseBrush(PieceKind.PressurePlate);
        if (GUILayout.Button("Gate", EditorStyles.miniButtonMid)) ChooseBrush(PieceKind.Gate);
        if (GUILayout.Button("Fall", EditorStyles.miniButtonMid)) ChooseBrush(PieceKind.FutureFall);
        if (GUILayout.Button("Lost item", EditorStyles.miniButtonRight)) ChooseBrush(PieceKind.LostItem);
        EditorGUILayout.EndHorizontal();
        DrawProperties(stamp, world, catalog, true);
    }

    void Inspect(PlacedPiece piece)
    {
        selected = piece == null ? -1 : level.pieces.IndexOf(piece);
        if (piece == null) return;
        panel = Panel.Piece;
        panelScroll[(int)Panel.Piece] = Vector2.zero;
        tool = Tool.Select;
        plateLayer = piece.IsPlate;
        sizingWarning = null;
        GUI.FocusControl(null);
        Repaint();
    }

    void DrawSelection(LevelWorld world, ArtCatalog catalog)
    {
        var piece = Selection;
        if (piece == null)
        {
            EditorGUILayout.HelpBox("Select a piece on the board or Shift-click it with any brush.", MessageType.Info);
            return;
        }
        Heading(LabelFor(piece.kind) + $"   ({piece.x}, {piece.y})");
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Use as brush", EditorStyles.miniButton))
        {
            stamp = piece.Copy();
            search = "";
            SetTool(Tool.Paint);
        }
        if (GUILayout.Button("Remove", EditorStyles.miniButton, GUILayout.Width(75)))
        {
            level.pieces.RemoveAt(selected);
            selected = -1;
            EditorUtility.SetDirty(level);
            EditorGUILayout.EndHorizontal();
            return;
        }
        EditorGUILayout.EndHorizontal();
        foreach (var other in level.pieces)
            if (piece.IsPlate != other.IsPlate && other.kind != PieceKind.Floor
                && Overlaps(piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY(), other.x, other.y, other.UsedSpanX(), other.UsedSpanY())
                && GUILayout.Button("Select " + LabelFor(other.kind) + " on other layer", EditorStyles.miniButton))
                Inspect(other);
        DrawProperties(piece, world, catalog, false);
    }

    void DrawProperties(PlacedPiece piece, LevelWorld world, ArtCatalog catalog, bool painting)
    {
        var kind = piece.kind;
        if (piece.IsPlate || PieceRules.CanLink(kind))
            DrawLinkFields(piece);

        if (!piece.IsPlate)
        {
            if (kind == PieceKind.PictureSpot)
                DrawPlacement(piece);
            else
                DrawInteraction(piece);
        }

        Heading("Clues");
        piece.label = EditorGUILayout.TextField(piece.LegacyMemory ? "Ghost label" : "Present label", piece.label ?? "");
        piece.pastHint = EditorGUILayout.TextField("Past memory", piece.pastHint ?? "");
        piece.futureHint = EditorGUILayout.TextField("Future hint", piece.futureHint ?? "");

        Heading("Appearance and footprint");
        if (NeedsLookBrush(kind))
        {
            var look = DrawLookPopup(piece.look);
            if (painting && look != piece.look)
            {
                var natural = DefaultSpan(kind, look);
                piece.spanX = natural.x;
                piece.spanY = natural.y;
            }
            piece.look = look;
        }
        if (kind == PieceKind.Assemble)
            piece.doneLook = DrawLookPopup(piece.doneLook, "Done look");
        var old = new Vector2Int(piece.UsedSpanX(), piece.UsedSpanY());
        var size = DrawSize(old, DefaultSpan(kind, piece.look), ref piece.visualScale);
        if (size != old)
        {
            if (painting || Fits(world, piece.x, piece.y, size, piece, piece))
            {
                piece.spanX = size.x;
                piece.spanY = size.y;
                sizingWarning = null;
            }
            else
                sizingWarning = "This footprint crosses a wall, another object or the board edge.";
        }
        if (!piece.IsPlate)
        {
            if (PieceRules.CanLink(kind))
            {
                piece.collision = EditorGUILayout.Popup("Collision", piece.collision, CollisionModes);
                if (piece.HasLink && piece.collision != 0)
                    EditorGUILayout.HelpBox("Use Automatic so the link can change collision.", MessageType.Warning);
            }
            else
                piece.collision = CollisionToggle("Collision", piece.collision, PieceBlocks(piece));
        }
        var drawn = ArtRect(piece, catalog, out var sprite).size / cellSize;
        EditorGUILayout.LabelField($"Visible size   {drawn.x:0.00} × {drawn.y:0.00} tiles", EditorStyles.miniLabel);
        if (sprite != null && drawn.x > 0f)
        {
            var frame = GUILayoutUtility.GetRect(1, 80, GUILayout.ExpandWidth(true));
            var preview = new Rect(Vector2.zero, drawn * Mathf.Min(76 / drawn.y, frame.width / drawn.x));
            preview.center = frame.center;
            if (Event.current.type == EventType.Repaint)
                DrawSprite(preview, sprite);
        }
    }

    void DrawInteraction(PlacedPiece piece)
    {
        var kind = piece.kind;
        Heading("Interaction");
        piece.taskId = EditorGUILayout.TextField("Task ID", piece.taskId ?? "");
        if (kind == PieceKind.LostItem)
            piece.startsReal = EditorGUILayout.Toggle("Starts real", piece.startsReal);
        if (kind == PieceKind.Interactable || kind == PieceKind.FuturePick)
            piece.shuffle = EditorGUILayout.Toggle("Shuffle choice", piece.shuffle);
        if (piece.IsPickup && string.IsNullOrWhiteSpace(piece.taskId))
            EditorGUILayout.HelpBox(piece.shuffle ? "Shuffled choices require a task ID." : "A blank task ID makes a reusable weight. Choose Crate for a movable box.",
                piece.shuffle ? MessageType.Warning : MessageType.None);
        if (kind == PieceKind.Gate)
            EditorGUILayout.HelpBox("A key uses the matching pickup task ID. Needs lists prerequisites. Linked gates also require the plate condition.", MessageType.None);
        if (kind == PieceKind.Speaker || kind == PieceKind.Shard)
            EditorGUILayout.HelpBox(kind == PieceKind.Speaker ? "Past winds the music box while Present plays it."
                : "Past reveals the shard, Future restores it and Present takes it.", MessageType.None);
        if (piece.IsPickup || kind == PieceKind.ItemSocket)
            piece.choiceGroup = EditorGUILayout.TextField("Choice group", piece.choiceGroup ?? "");
        if (kind == PieceKind.ToolTarget && string.IsNullOrEmpty(piece.taskId))
            EditorGUILayout.HelpBox("A target without a task lets Present try the tool and keep it.", MessageType.None);
        piece.needs = EditorGUILayout.TextField(new GUIContent("Needs", "Comma-separated task IDs"), piece.needs ?? "");
        piece.duringTask = EditorGUILayout.TextField("Only during task", piece.duringTask ?? "");
        piece.fragile = EditorGUILayout.Toggle(new GUIContent("Fragile", "Highlight as unsafe for Future"), piece.fragile);
    }

    void DrawPlacement(PlacedPiece piece)
    {
        Heading("Placement");
        string previous = piece.placeTask ?? "";
        string chosen = DrawIdPopup("Object", piece.placeTask, "None");
        if (chosen != previous)
        {
            piece.placeTask = chosen;
            if (string.IsNullOrEmpty(chosen))
                piece.placeRadius = 0f;
            else if (piece.placeRadius <= 0f)
                piece.placeRadius = 1.25f;
        }
        if (string.IsNullOrEmpty(piece.placeTask))
            EditorGUILayout.HelpBox("A visual clue. Choose an object to require Present to put that object down here. Can sit on a pressure plate without pressing it.", MessageType.None);
        else
        {
            piece.placeRadius = EditorGUILayout.Slider(new GUIContent("Drop within",
                "The put-down must land inside this distance. About 1.2 is one tile of slack."),
                piece.placeRadius, 0.5f, 3f);
            EditorGUILayout.HelpBox("Paint on the Objects layer (1×1). Stack on a plate from the Plates layer — only the real object presses it.", MessageType.None);
        }

        Heading("Shown");
        piece.duringTask = DrawIdPopup("During task", piece.duringTask,
            string.IsNullOrEmpty(piece.placeTask) ? "Always" : "Until the object is set");
        if (string.IsNullOrEmpty(piece.duringTask) && !string.IsNullOrEmpty(piece.placeTask))
            EditorGUILayout.HelpBox("The mark stays up until that object is set.", MessageType.None);
    }

    string DrawIdPopup(string label, string current, string noneLabel)
    {
        var ids = new List<string> { "" };
        var labels = new List<string> { noneLabel };
        if (level.tasks != null)
        {
            for (int i = 0; i < level.tasks.Count; i++)
            {
                var task = level.tasks[i];
                if (task == null || string.IsNullOrWhiteSpace(task.id) || ids.Contains(task.id))
                    continue;
                ids.Add(task.id);
                string name = PickupLabel(task.id);
                labels.Add(string.IsNullOrEmpty(name) ? task.id : name + "   ·   " + task.id);
            }
        }
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var other = level.pieces[i];
            if (other == null || !other.IsPickup || string.IsNullOrWhiteSpace(other.taskId) || ids.Contains(other.taskId))
                continue;
            ids.Add(other.taskId);
            string name = string.IsNullOrWhiteSpace(other.label) ? other.taskId : other.label;
            labels.Add(name + "   ·   " + other.taskId);
        }
        if (!string.IsNullOrEmpty(current) && !ids.Contains(current))
        {
            ids.Add(current);
            labels.Add(current);
        }
        int index = Mathf.Max(0, ids.IndexOf(current ?? ""));
        return ids[EditorGUILayout.Popup(label, index, labels.ToArray())];
    }

    string PickupLabel(string taskId)
    {
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var other = level.pieces[i];
            if (other != null && other.IsPickup && other.taskId == taskId && !string.IsNullOrWhiteSpace(other.label))
                return other.label;
        }
        return "";
    }

    static readonly string[] CollisionModes = { "Automatic", "Always solid", "Walk through" };

    void DrawLinkFields(PlacedPiece piece)
    {
        Heading(piece.IsPlate ? "Pressure plate" : "Plate control");
        EditorGUILayout.BeginHorizontal();
        piece.connectionId = EditorGUILayout.TextField("Connection ID", piece.connectionId ?? "");
        var choices = new List<string> { "Pick" };
        foreach (var other in level.pieces)
        {
            if (!other.IsPlate && !other.HasLink) continue;
            string id = other.connectionId?.Trim();
            if (!string.IsNullOrEmpty(id) && !choices.Contains(id)) choices.Add(id);
        }
        using (new EditorGUI.DisabledScope(choices.Count == 1))
        {
            int choice = EditorGUILayout.Popup(0, choices.ToArray(), GUILayout.Width(55));
            if (choice > 0)
            {
                GUI.FocusControl(null);
                piece.connectionId = choices[choice];
            }
        }
        EditorGUILayout.EndHorizontal();
        if (piece.IsPlate)
        {
            if (string.IsNullOrWhiteSpace(piece.connectionId))
                EditorGUILayout.HelpBox("Give this plate and its target the same Connection ID.", MessageType.Info);
            piece.plateWeights = (PlateWeight)EditorGUILayout.EnumFlagsField("Pressed by", piece.plateWeights);
            piece.latchPlate = EditorGUILayout.Toggle("Stay pressed", piece.latchPlate);
            EditorGUILayout.HelpBox("Paint a Future fall on the same cell to drop snow onto this plate. A held obstacle lifts off its plate.", MessageType.None);
        }
        else if (piece.HasLink)
        {
            piece.anyPlate = EditorGUILayout.Popup("Require", piece.anyPlate ? 1 : 0, Conditions) == 1;
            piece.closeWhenPressed = EditorGUILayout.Popup("When pressed", piece.closeWhenPressed ? 1 : 0, Responses) == 1;
            piece.stayOpenAfterCrossing = EditorGUILayout.Toggle(new GUIContent("Keep exit open",
                "Once Present crosses from one side to the opposite side while the link holds it open, this exit stays open for the rest of the day."), piece.stayOpenAfterCrossing);
            if (PieceRules.IsDanger(piece.kind))
                EditorGUILayout.HelpBox("The link controls the wreck after the fall. Leave this ID blank if the fall itself should weigh down a plate.", MessageType.None);
        }
    }

    void DrawConnections()
    {
        previewOpen.Clear();
        Heading("Pressure connections");
        EditorGUILayout.HelpBox("Use the same ID on one or more plates and their targets. Stack a fall (blank ID) or a clue landmark on a plate from the Objects layer — the landmark does not press until Present puts the real object down. Use the Objects and Plates layers to edit each separately.", MessageType.Info);
        if (GUILayout.Button("Paint a pressure plate"))
            ChooseBrush(PieceKind.PressurePlate);
        Heading("Test plates");
        EditorGUILayout.HelpBox("Toggle a plate to preview its signal. Open targets fade on the board. The preview assumes fallen snow and uses the task slider for gate prerequisites.", MessageType.None);
        if (GUILayout.Button("Release all", EditorStyles.miniButton))
            previewPressed.Clear();
        var groups = new Dictionary<string, List<PlacedPiece>>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var p in level.pieces)
        {
            if (!p.IsPlate && !p.HasLink) continue;
            var key = (p.connectionId ?? "").Trim();
            if (!groups.TryGetValue(key, out var group))
                groups.Add(key, group = new List<PlacedPiece>());
            group.Add(p);
        }
        foreach (var pair in groups)
        {
            var group = pair.Value;
            Heading(pair.Key.Length == 0 ? "Missing ID" : pair.Key);
            int plates = 0;
            int pressed = 0;
            foreach (var piece in group)
            {
                if (!piece.IsPlate) continue;
                plates++;
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Toggle(previewPressed.Contains(piece), $"Plate ({piece.x}, {piece.y})"))
                {
                    previewPressed.Add(piece);
                    pressed++;
                }
                else previewPressed.Remove(piece);
                if (GUILayout.Button(piece.latchPlate ? "Edit latch" : "Edit", EditorStyles.miniButton, GUILayout.Width(76)))
                    Inspect(piece);
                EditorGUILayout.EndHorizontal();
                if (piece.plateWeights == PlateWeight.None)
                    EditorGUILayout.HelpBox("Nothing can press this plate.", MessageType.Warning);
            }
            EditorGUILayout.LabelField($"{pressed} of {plates} pressed    ·    {group.Count - plates} targets", EditorStyles.miniLabel);
            if (plates == 0 || plates == group.Count)
                EditorGUILayout.HelpBox(plates == 0 ? "No plate has this ID." : "No target has this ID.", MessageType.Warning);
            foreach (var piece in group)
            {
                if (piece.IsPlate) continue;
                bool open = PressureLinks.SignalOpens(piece, pressed, plates)
                    && (piece.kind != PieceKind.Gate || ((string.IsNullOrEmpty(piece.taskId) || level.TaskDone(PreviewDone, piece.taskId))
                    && PieceRules.NeedsAllDone(piece.needs, id => level.TaskDone(PreviewDone, id))));
                if (open) previewOpen.Add(piece);
                string state = open ? "Open" : "Closed";
                if (GUILayout.Button($"{LabelFor(piece.kind)}   ({piece.x}, {piece.y})    {state}", EditorStyles.miniButton))
                    Inspect(piece);
                if (piece.HasLink && PressureLinks.CanWeigh(piece.kind) && level.pieces.Exists(plate => plate.IsPlate
                    && Overlaps(plate.x, plate.y, plate.UsedSpanX(), plate.UsedSpanY(), piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY())))
                    EditorGUILayout.HelpBox("A linked target cannot also act as a weight. Clear the obstacle ID to use its weight.", MessageType.Warning);
            }
        }
    }

    static readonly PieceKind[] PropBrushes =
    {
        PieceKind.Tree,
        PieceKind.TreeSnowy,
        PieceKind.TreeApple,
        PieceKind.PresentBox,
        PieceKind.Box1,
        PieceKind.SnowmanBroken,
        PieceKind.SnowmanBuilt,
        PieceKind.Nose,
        PieceKind.Stones,
        PieceKind.SmallStone,
        PieceKind.Bed,
        PieceKind.Table,
        PieceKind.Chair,
        PieceKind.Fireplace,
        PieceKind.FireplaceLit,
        PieceKind.Fence,
        PieceKind.Library,
        PieceKind.Post,
        PieceKind.Stocking,
        PieceKind.Bowl,
        PieceKind.Feast,
        PieceKind.PetBowl,
        PieceKind.PetBowlFilled,
        PieceKind.PetFood,
        PieceKind.Packet,
        PieceKind.Toy1,
        PieceKind.NpcMale,
        PieceKind.NpcFemale,
        PieceKind.Shovel,
        PieceKind.Scarf,
        PieceKind.Hat,
        PieceKind.SnowMound,
        PieceKind.Crate,
        PieceKind.Wreath,
        PieceKind.Ornament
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
        PieceKind.PressurePlate,
        PieceKind.FuturePick,
        PieceKind.Shard,
        PieceKind.Speaker,
        PieceKind.SolidProp,
        PieceKind.PictureSpot,
        PieceKind.Interactable
    };

    static int CollisionToggle(string label, int mode, bool natural)
    {
        bool on = mode == 1 || (mode == 0 && natural);
        bool next = EditorGUILayout.Toggle(label, on);
        if (next == on)
        {
            return mode;
        }

        return next == natural ? 0 : (next ? 1 : 2);
    }


    static bool PieceBlocks(PlacedPiece piece)
    {
        return piece.kind == PieceKind.Wall || piece.kind == PieceKind.House || PieceLayout.Blocks(piece.kind)
            || piece.SolidFurniture;
    }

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
        // Keep legacy or unset values intact when opening an old board.
        int index = System.Array.IndexOf(PropBrushes, current);
        var labels = new List<string>();
        foreach (var prop in PropBrushes)
            labels.Add(LabelFor(prop));
        if (index < 0)
        {
            index = labels.Count;
            labels.Add(current == PieceKind.Floor ? "Default" : LabelFor(current));
        }
        int next = EditorGUILayout.Popup(title, index, labels.ToArray());
        return next == index ? current : PropBrushes[next];
    }

    static bool NeedsLookBrush(PieceKind kind)
    {
        return kind == PieceKind.LostItem || kind == PieceKind.ItemSocket || kind == PieceKind.Assemble
            || kind == PieceKind.ToolTarget || kind == PieceKind.Gate || kind == PieceKind.FuturePick
            || kind == PieceKind.Shard || kind == PieceKind.PictureSpot || kind == PieceKind.SolidProp;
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
            case PieceKind.Gate: return "Gate";
            case PieceKind.PressurePlate: return "Pressure plate";
            case PieceKind.FuturePick: return "Future pick";
            case PieceKind.Shard: return "Shard";
            case PieceKind.PictureSpot: return "Clue landmark";
            case PieceKind.FallenObstacle: return "Fallen obstacle";
            case PieceKind.FallenPath: return "Fallen path";
            case PieceKind.FutureFall: return "Future fall";
            case PieceKind.Tree: return "Christmas tree";
            case PieceKind.TreeSnowy: return "Snowy tree";
            case PieceKind.TreeApple: return "Apple tree";
            case PieceKind.PresentBox: return "Yellow parcel";
            case PieceKind.Box1: return "Red parcel";
            case PieceKind.SnowmanBroken: return "Snowman base";
            case PieceKind.SnowmanBuilt: return "Dressed snowman";
            case PieceKind.Nose: return "Snowman nose";
            case PieceKind.Stones: return "Stone";
            case PieceKind.SmallStone: return "Small stone";
            case PieceKind.Feast: return "Full bowl";
            case PieceKind.Speaker: return "Wind-up music box";
            case PieceKind.SolidProp: return "Solid scenery";
            case PieceKind.Table: return "Table";
            case PieceKind.Chair: return "Chair";
            case PieceKind.Fence: return "Fence";
            case PieceKind.Library: return "Library";
            case PieceKind.Stocking: return "Christmas stocking";
            case PieceKind.PetBowl: return "Pet bowl";
            case PieceKind.PetBowlFilled: return "Pet bowl filled";
            case PieceKind.Toy1: return "Teddy";
            case PieceKind.Toy2: return "Toy 2";
            case PieceKind.Toy3: return "Toy 3";
            case PieceKind.NpcMale: return "Grey cat";
            case PieceKind.NpcFemale: return "Orange cat";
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
        Undo.undoRedoPerformed -= Repaint;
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

    static Vector2Int DefaultSpan(PieceKind kind, PieceKind look)
    {
        return new Vector2Int(PieceLayout.DefaultWidth(kind, look), PieceLayout.DefaultHeight(kind, look));
    }

    Vector2Int DrawSize(Vector2Int span, Vector2Int natural, ref float scale)
    {
        var value = EditorGUILayout.Vector2IntField("Footprint", span);
        scale = EditorGUILayout.Slider("Art scale", scale > 0f ? scale : 1f, 0.35f, 2.5f);
        if (GUILayout.Button("Natural size", EditorStyles.miniButton))
        {
            value = natural;
            scale = 1f;
        }
        return new Vector2Int(Mathf.Clamp(value.x, 1, level.width), Mathf.Clamp(value.y, 1, level.height));
    }

    static bool CanSitOnPlate(PlacedPiece piece)
    {
        return piece.IsPickup || piece.kind == PieceKind.PictureSpot || PressureLinks.CanWeigh(piece.kind);
    }

    bool Fits(LevelWorld world, int x, int y, Vector2Int size, PlacedPiece candidate, PlacedPiece ignore)
    {
        if (x < 0 || y < 0 || x + size.x > level.width || y + size.y > level.height)
            return false;
        foreach (var piece in level.pieces)
        {
            if (piece == ignore || piece.kind == PieceKind.Floor ||
                !Overlaps(piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY(), x, y, size.x, size.y))
                continue;
            if (piece.IsPlate == candidate.IsPlate)
                return false;
            // Plate + object stack. Landmarks mark a plate without weighing it.
            var objectPiece = piece.IsPlate ? candidate : piece;
            if (!CanSitOnPlate(objectPiece))
                return false;
        }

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
        sprite = PieceView.ResolveArt(piece, catalog, (used && piece.kind == PieceKind.Assemble)
            || (panel == Panel.Links && piece.IsPlate && previewPressed.Contains(piece)),
            false, out var size, level.IsBuried(piece, done));
        Vector3 center = level.FootprintCenter(piece);
        if ((used && LevelDefinition.ReplaceSocket(piece)) ||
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

    void DrawSortedPieces(ArtCatalog catalog)
    {
        if (paintOrder == null)
        {
            paintOrder = new List<PlacedPiece>();
        }

        paintOrder.Clear();
        for (int i = 0; i < level.pieces.Count; i++)
        {
            var piece = level.pieces[i];
            if (piece.kind != PieceKind.Floor)
            {
                paintOrder.Add(piece);
            }
        }

        // North and east first, so a piece rooted on a lower tile paints over the row above it.
        paintOrder.Sort(CompareDepth);
        for (int i = 0; i < paintOrder.Count; i++)
        {
            DrawPiece(paintOrder[i], catalog);
        }
    }

    static int CompareDepth(PlacedPiece a, PlacedPiece b)
    {
        if (a.IsPlate != b.IsPlate) return a.IsPlate ? -1 : 1;
        int row = b.y.CompareTo(a.y);
        if (row != 0)
        {
            return row;
        }

        int col = b.x.CompareTo(a.x);
        if (col != 0)
        {
            return col;
        }

        return a.IsPickup.CompareTo(b.IsPickup);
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
        bool fade = used && !PieceView.SitsOnAssembly(level, piece);
        GUI.color *= PieceView.RestColor(piece, catalog, used, fade ? 1f : 0f);
        if (panel == Panel.Links && previewOpen.Contains(piece))
            GUI.color *= new Color(1f, 1f, 1f, 0.22f);
        DrawSprite(draw, sprite);
        GUI.color = original;
        if (piece.kind == PieceKind.PictureSpot && piece.placeRadius > 0f)
        {
            Handles.BeginGUI();
            Color ring = Handles.color;
            Handles.color = new Color(0.95f, 0.72f, 0.28f, 0.95f);
            Handles.DrawWireDisc(rect.center, Vector3.forward, piece.placeRadius * cellSize);
            Handles.color = ring;
            Handles.EndGUI();
        }
        if (!used && piece.kind == PieceKind.LostItem && !piece.startsReal)
            OutlineCell(rect, new Color(0.45f, 0.7f, 1f, 0.85f));
    }

    void DrawLinks()
    {
        if (!showLinks && panel != Panel.Links)
            return;
        var selectedPiece = Selection;
        string focus = selectedPiece != null && (selectedPiece.IsPlate || selectedPiece.HasLink)
            ? selectedPiece.connectionId?.Trim() : null;
        Color original = Handles.color;
        Handles.BeginGUI();
        foreach (var source in level.pieces)
        {
            if (!source.IsPlate) continue;
            var from = CellRect(source.x, source.y, source.UsedSpanX(), source.UsedSpanY());
            var id = source.connectionId?.Trim();
            bool active = !string.IsNullOrEmpty(id) && string.Equals(id, focus, System.StringComparison.OrdinalIgnoreCase);
            var tint = active ? new Color(1f, 0.81f, 0.25f) : new Color(0.35f, 0.93f, 0.89f, 0.85f);
            OutlineCell(from, string.IsNullOrEmpty(id) ? Color.red : tint);
            if (string.IsNullOrEmpty(id)) continue;
            Handles.color = tint;
            foreach (var target in level.pieces)
            {
                if (!target.HasLink || !string.Equals(target.connectionId.Trim(), id, System.StringComparison.OrdinalIgnoreCase))
                    continue;
                var to = CellRect(target.x, target.y, target.UsedSpanX(), target.UsedSpanY());
                OutlineCell(to, tint);
                Handles.DrawDottedLine(from.center, to.center, active ? 3f : 5f);
            }
        }
        Handles.color = original;
        Handles.EndGUI();
    }

    void DrawBoard(LevelWorld world, ArtCatalog catalog)
    {
        var viewport = GUILayoutUtility.GetRect(1, 1, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
        if (viewport.width > 1 && autoFit)
        {
            cellSize = Mathf.Clamp(Mathf.Floor(Mathf.Min((viewport.width - 14) / level.width,
                (viewport.height - 14) / level.height)), 10, 76);
            boardScroll = Vector2.zero;
        }
        float width = level.width * cellSize;
        float height = level.height * cellSize;
        if (Event.current.type == EventType.Repaint)
            EditorGUI.DrawRect(viewport, EditorGUIUtility.isProSkin ? new Color(0.11f, 0.12f, 0.14f) : new Color(0.45f, 0.47f, 0.5f));
        bool onCanvas = viewport.Contains(Event.current.mousePosition);
        var content = new Rect(0, 0, Mathf.Max(viewport.width - 16, width + 10), Mathf.Max(viewport.height - 16, height + 10));
        boardScroll = GUI.BeginScrollView(viewport, boardScroll, content);
        var board = new Rect((content.width - width) / 2, (content.height - height) / 2, width, height);
        GUI.BeginGroup(board);
        var evt = Event.current;
        if (evt.type == EventType.MouseMove || evt.type == EventType.KeyDown || evt.type == EventType.KeyUp)
            Repaint();
        if (evt.type == EventType.Repaint)
        {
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
            DrawSortedPieces(catalog);
            DrawLinks();
            var p = Selection;
            if (p != null)
                OutlineCell(CellRect(p.x, p.y, p.UsedSpanX(), p.UsedSpanY()), Color.yellow);
            cellInfo = null;
        }

        bool inside = onCanvas && new Rect(0f, 0f, width, height).Contains(evt.mousePosition);
        if (inside && evt.alt && dragging < 0)
        {
            var player = catalog != null ? catalog.ForRole(RoleId.Present) : null;
            if (player != null && evt.type == EventType.Repaint)
            {
                var frame = new Rect(Vector2.zero, player.rect.size * (cellSize / player.pixelsPerUnit));
                frame.center = evt.mousePosition;
                DrawSprite(frame, player);
            }
        }
        else if (inside || dragging >= 0)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt(evt.mousePosition.x / cellSize), 0, level.width - 1);
            int y = Mathf.Clamp(level.height - 1 - Mathf.FloorToInt(evt.mousePosition.y / cellSize), 0, level.height - 1);
            var existing = Find(x, y, plateLayer);
            bool select = evt.shift || tool == Tool.Select;
            var under = select || (!eraseMode && existing == null && evt.type == EventType.MouseDown)
                ? PieceUnderMouse(x, y, evt.mousePosition, catalog) : existing;
            if (!select && under != null && under.IsPlate != plateLayer)
                under = null;
            bool fits = select || eraseMode || dragging >= 0 || Fits(world, x, y, brushSpan, stamp, existing);
            if (evt.type == EventType.Repaint)
            {
                cellInfo = $"({x}, {y})    " + (under == null ? "Empty" : LabelFor(under.kind));
                if (under != null && !string.IsNullOrWhiteSpace(under.connectionId))
                    cellInfo += "    ·    " + under.connectionId;
                if (dragging < 0 && !select && !eraseMode && fits && existing == null)
                {
                    Color saved = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 0.65f);
                    DrawPiece(NewPiece(x, y), catalog);
                    GUI.color = saved;
                }
                var span = select || eraseMode ? Vector2Int.one : brushSpan;
                var bounds = (select || eraseMode) && under != null
                    ? CellRect(under.x, under.y, under.UsedSpanX(), under.UsedSpanY())
                    : CellRect(x, y, span.x, span.y);
                if (dragging >= 0 && dragging < level.pieces.Count)
                {
                    var moving = level.pieces[dragging];
                    bounds = CellRect(moving.x, moving.y, moving.UsedSpanX(), moving.UsedSpanY());
                }
                OutlineCell(bounds, dragBlocked || !fits || (eraseMode && !select) ? Color.red : Color.cyan);
            }
            if (evt.type == EventType.MouseDown && evt.button == 0 && inside)
            {
                sizingWarning = null;
                dragBlocked = false;
                GUI.FocusControl(null);
                if (select)
                    Inspect(under);
                if (under != null && (select || (!eraseMode && under.kind != PieceKind.Wall)))
                {
                    dragging = level.pieces.IndexOf(under);
                    selected = dragging;
                    dragGrabX = x - under.x;
                    dragGrabY = y - under.y;
                    dragChanged = false;
                    dragRecorded = false;
                    dragUndoGroup = Undo.GetCurrentGroup();
                }
                else if (!select && fits)
                    Paint(x, y);
                else if (!select)
                {
                    sizingWarning = stamp.kind == PieceKind.PictureSpot
                        ? "Clue landmark needs a free Objects cell (1×1). Use the Objects layer; plates stay underneath."
                        : "This placement would cover an incompatible piece, a wall or the board edge.";
                }
                evt.Use();
                Repaint();
            }
            else if (evt.type == EventType.MouseDrag && evt.button == 0 && dragging >= 0)
            {
                MoveDragged(world, x, y);
                evt.Use();
                Repaint();
            }
            else if (evt.type == EventType.MouseUp && evt.button == 0 && dragging >= 0)
            {
                if (dragRecorded)
                    Undo.CollapseUndoOperations(dragUndoGroup);
                if (!dragChanged && !select && !eraseMode && inside && Fits(world, x, y, brushSpan, stamp, existing))
                    Paint(x, y);
                dragging = -1;
                dragBlocked = false;
                evt.Use();
                Repaint();
            }
        }
        GUI.EndGroup();
        GUI.EndScrollView();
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


    PlacedPiece PieceUnderMouse(int x, int y, Vector2 mouse, ArtCatalog catalog)
    {
        var cell = Find(x, y, plateLayer);
        if (cell != null && cell.kind != PieceKind.Wall)
            return cell;
        for (int i = level.pieces.Count - 1; i >= 0; i--)
        {
            var piece = level.pieces[i];
            if (piece.IsPlate != plateLayer || piece.kind == PieceKind.Wall || piece.kind == PieceKind.Floor)
                continue;
            if (ArtRect(piece, catalog, out _).Contains(mouse))
                return piece;
        }
        return cell ?? Find(x, y, !plateLayer);
    }

    void MoveDragged(LevelWorld world, int x, int y)
    {
        if (dragging < 0 || dragging >= level.pieces.Count)
        {
            dragging = -1;
            return;
        }

        var piece = level.pieces[dragging];
        int nx = x - dragGrabX;
        int ny = y - dragGrabY;
        if (nx == piece.x && ny == piece.y)
        {
            dragBlocked = false;
            return;
        }

        dragChanged = true;
        var size = new Vector2Int(piece.UsedSpanX(), piece.UsedSpanY());
        if (!Fits(world, nx, ny, size, piece, piece))
        {
            dragBlocked = true;
            return;
        }

        dragBlocked = false;
        if (!dragRecorded)
        {
            Undo.RecordObject(level, "Move piece");
            dragRecorded = true;
        }
        piece.x = nx;
        piece.y = ny;
        EditorUtility.SetDirty(level);
        dragChanged = true;
        GUI.changed = true;
    }

    PlacedPiece Find(int x, int y, bool plates)
    {
        foreach (var piece in level.pieces)
            if (piece.IsPlate == plates && piece.kind != PieceKind.Floor && piece.Covers(x, y))
                return piece;
        return null;
    }

    void Paint(int x, int y)
    {
        var old = Find(x, y, plateLayer);
        if (old != null)
            level.pieces.Remove(old);
        selected = -1;
        if (!eraseMode && brush != PieceKind.Floor)
        {
            level.pieces.Add(NewPiece(x, y));
            selected = level.pieces.Count - 1;
        }
        EditorUtility.SetDirty(level);
    }

    PlacedPiece NewPiece(int x, int y)
    {
        var piece = stamp.Copy();
        piece.x = x;
        piece.y = y;
        piece.taskId = piece.taskId?.Trim();
        piece.placeTask = piece.placeTask?.Trim();
        piece.duringTask = piece.duringTask?.Trim();
        piece.connectionId = piece.connectionId?.Trim();
        piece.needs = piece.needs?.Trim();
        piece.futureHint = piece.futureHint?.Trim();
        return piece;
    }

    static bool Overlaps(int ax, int ay, int aw, int ah, int bx, int by, int bw, int bh)
    {
        return ax < bx + bw && ax + aw > bx && ay < by + bh && ay + ah > by;
    }

    void DrawTasks()
    {
        Heading("Task order");
        EditorGUILayout.HelpBox("The first unfinished task leads. Tasks with the same positive wave can be done together. Reordering affects saves. Use matching IDs for pickups and destinations.", MessageType.None);
        for (int i = 0; i < level.tasks.Count; i++)
        {
            var task = level.tasks[i];
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.BeginHorizontal();
            bool expanded = EditorGUILayout.Foldout(expandedTasks.Contains(task),
                (i + 1) + "   " + task.id + (task.wave > 0 ? $"    ·    Wave {task.wave}" : ""), true);
            if (expanded) expandedTasks.Add(task);
            else expandedTasks.Remove(task);
            int move = 0;
            using (new EditorGUI.DisabledScope(i == 0))
                if (GUILayout.Button("Up", EditorStyles.miniButtonLeft, GUILayout.Width(38))) move = -1;
            using (new EditorGUI.DisabledScope(i == level.tasks.Count - 1))
                if (GUILayout.Button("Down", EditorStyles.miniButtonRight, GUILayout.Width(48))) move = 1;
            EditorGUILayout.EndHorizontal();
            if (move != 0)
            {
                level.tasks.RemoveAt(i);
                level.tasks.Insert(i + move, task);
                EditorUtility.SetDirty(level);
                GUIUtility.ExitGUI();
            }
            if (string.IsNullOrWhiteSpace(task.id) || level.TaskIndex(task.id) != i || i >= 64)
                EditorGUILayout.HelpBox("Use a unique ID and keep the board within 64 tasks.", MessageType.Warning);
            if (expanded)
            {
                task.id = EditorGUILayout.TextField("ID", task.id);
                task.wave = EditorGUILayout.IntField("Wave", task.wave);
                EditorGUILayout.LabelField("Future's clue", EditorStyles.miniBoldLabel);
                task.futureText = EditorGUILayout.TextArea(task.futureText ?? "", EditorStyles.textArea, GUILayout.MinHeight(38));
                EditorGUILayout.LabelField("While carrying", EditorStyles.miniBoldLabel);
                task.carryText = EditorGUILayout.TextArea(task.carryText ?? "", EditorStyles.textArea, GUILayout.MinHeight(38));
                task.picture = EditorGUILayout.Toggle("Place picture", task.picture);
                if (task.picture)
                {
                    task.pictureCaption = EditorGUILayout.TextField("Caption", task.pictureCaption);
                    task.pictureSprite = (Sprite)EditorGUILayout.ObjectField("Image", task.pictureSprite, typeof(Sprite), false);
                }
                if (GUILayout.Button("Remove task", EditorStyles.miniButton))
                {
                    expandedTasks.Remove(task);
                    level.tasks.RemoveAt(i);
                    EditorUtility.SetDirty(level);
                    GUIUtility.ExitGUI();
                }
            }
            EditorGUILayout.EndVertical();
        }
        if (GUILayout.Button("Add task"))
        {
            var added = new LevelTask { id = "task", futureText = "Use the object" };
            level.tasks.Add(added);
            expandedTasks.Add(added);
            EditorUtility.SetDirty(level);
        }
    }

}
