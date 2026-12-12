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
        level = (LevelDefinition)EditorGUILayout.ObjectField("Level", level, typeof(LevelDefinition), false);
        if (GUILayout.Button("New", GUILayout.Width(80f)))
        {
            CreateLevel();
        }

        EditorGUILayout.EndHorizontal();
        if (level == null)
        {
            EditorGUILayout.HelpBox("Choose a level asset, or create one. Paint cells, then press Play.", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);
        Undo.RecordObject(level, "Edit Level");
        level.displayName = EditorGUILayout.TextField("Name", level.displayName);
        level.nextScene = EditorGUILayout.TextField("Next scene", level.nextScene);
        level.collapseOnComplete = EditorGUILayout.Toggle("Collapse when done", level.collapseOnComplete);
        level.windup = EditorGUILayout.FloatField("Past wind-up", level.windup);
        level.openWindow = EditorGUILayout.FloatField("Past window", level.openWindow);
        level.collapseSpeed = EditorGUILayout.FloatField("Collapse speed", level.collapseSpeed);
        level.width = Mathf.Clamp(EditorGUILayout.IntField("Width", level.width), 4, 32);
        level.height = Mathf.Clamp(EditorGUILayout.IntField("Height", level.height), 4, 32);
        level.safeCell = EditorGUILayout.Vector2IntField("Escape safe cell", level.safeCell);
        EditorGUILayout.HelpBox("Present always starts one cell above the Entrance. Escape safe cell is where they land if the collapse catches them.", MessageType.None);
        level.story = EditorGUILayout.TextArea(level.story ?? "", GUILayout.MinHeight(48f));

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "Two layers, one grid. Cell (0,0) matches tilemap cell (0,0).\n" +
            "• Tilemaps (scene) — Snow, Road, Snowy road, Wooden floor on Ground / Roads, plus Background and Collision. " +
            "Paint with Window → 2D → Tile Palette. Run Tools → Christmas → Ensure Level Tilemaps once per day scene.\n" +
            "• Level Studio — the grid shows that day's tiles. Click to paint props and puzzle pieces on top. " +
            "Click the bottom-left cell of a large prop. Each small prop keeps its own cell. " +
            "Prop size comes from the sprite list.\n" +
            "Walls: paint on Collision when LevelWorld is present. The Wall brush here is only a fallback.",
            MessageType.Info);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(eraseMode))
        {
            paintBrush = DrawPaintBrushPopup(paintBrush);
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
            brushLook = DrawLookPopup(brushLook);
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
            brushHint = EditorGUILayout.TextField("Future hint", brushHint);
            brushFragile = EditorGUILayout.Toggle("Fragile (Future highlight)", brushFragile);
        }

        if (selected >= 0 && selected < level.pieces.Count)
        {
            var sel = level.pieces[selected];
            EditorGUILayout.LabelField("Selected " + sel.kind + " @" + sel.x + "," + sel.y, EditorStyles.boldLabel);
            sel.taskId = EditorGUILayout.TextField("Task id", sel.taskId ?? "");
            sel.needs = EditorGUILayout.TextField("Needs", sel.needs ?? "");
            sel.futureHint = EditorGUILayout.TextField("Future hint", sel.futureHint ?? "");
            sel.fragile = EditorGUILayout.Toggle("Fragile", sel.fragile);
            sel.look = (PieceKind)EditorGUILayout.EnumPopup("Look", sel.look);
            sel.doneLook = (PieceKind)EditorGUILayout.EnumPopup("Done look", sel.doneLook);
        }

        if (eraseMode)
        {
            EditorGUILayout.HelpBox("Erase is on — click cells to clear them. Click Erasing again to paint.", MessageType.Info);
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);
        if (WorldFor(level) == null)
        {
            EditorGUILayout.HelpBox("No tilemap for this level yet. Open its day scene, or run Tools → Christmas → Ensure Level Tilemaps.", MessageType.None);
            RequestScene();
        }
        for (int y = level.height - 1; y >= 0; y--)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            for (int x = 0; x < level.width; x++)
            {
                DrawCell(x, y);
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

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
        PieceKind.ChristmasLights,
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
        PieceKind.NpcFemale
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
        PieceKind.Interactable,
        PieceKind.House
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

        if (PieceLayout.DrawScale(kind) < 0.999f)
        {
            return "small";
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

    void DrawCell(int x, int y)
    {
        var piece = Find(x, y);
        var rect = GUILayoutUtility.GetRect(44f, 44f, GUILayout.Width(44f), GUILayout.Height(44f));
        bool anchor = piece != null && piece.x == x && piece.y == y;
        bool small = anchor
            && piece.UsedSpanX() == 1
            && piece.UsedSpanY() == 1
            && PieceLayout.DrawScale(piece.kind) < 0.999f;
        DrawTiles(rect, x, y);
        var border = new Color(0f, 0f, 0f, 0.35f);
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 1f), border);
        EditorGUI.DrawRect(new Rect(rect.x, rect.y, 1f, rect.height), border);

        string tip = piece != null && anchor ? LabelFor(CellArt(piece)) : "";
        if (GUI.Button(rect, new GUIContent(string.Empty, tip), GUIStyle.none))
        {
            Paint(x, y);
        }

        if (piece == null)
        {
            return;
        }

        if (!anchor)
        {
            var tint = Swatch(piece.kind);
            tint.a = 0.35f;
            EditorGUI.DrawRect(rect, tint);
            return;
        }

        PieceKind shown = CellArt(piece);

        var chip = new Rect(rect.x + 2f, rect.y + 2f, rect.width - 4f, rect.height - 4f);
        if (!small)
        {
            chip = rect;
        }

        DrawSprite(chip, SpriteFactory.Placeholder(shown));
        if (piece.kind == PieceKind.LostItem)
        {
            var ghost = new Color(0.45f, 0.7f, 1f, 0.85f);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 2f), ghost);
            EditorGUI.DrawRect(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f), ghost);
            EditorGUI.DrawRect(new Rect(rect.x, rect.y, 2f, rect.height), ghost);
            EditorGUI.DrawRect(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height), ghost);
        }
    }

    static PieceKind CellArt(PlacedPiece piece)
    {
        if (piece.kind == PieceKind.LostItem)
        {
            return PieceRules.LostLook(piece.look);
        }

        if (piece.kind == PieceKind.ItemSocket)
        {
            return PieceRules.SocketLook(piece.look);
        }

        return piece.kind;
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

    void DrawTiles(Rect rect, int x, int y)
    {
        var world = WorldFor(level);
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
        GUI.DrawTextureWithTexCoords(rect, texture, uv, true);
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

    static GUIStyle cellMark;

    static GUIStyle CellMark()
    {
        if (cellMark == null)
        {
            cellMark = new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 10,
                padding = new RectOffset(0, 0, 0, 0)
            };
        }

        return cellMark;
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

        int spanX = PieceLayout.SpanX(brush);
        int spanY = PieceLayout.SpanY(brush);
        if (x < 0 || y < 0 || x + spanX > level.width || y + spanY > level.height)
        {
            return;
        }

        RemoveOverlapping(x, y, spanX, spanY);
        level.pieces.Add(new PlacedPiece
        {
            kind = brush,
            x = x,
            y = y,
            spanX = spanX,
            spanY = spanY,
            taskId = string.IsNullOrWhiteSpace(brushTask) ? null : brushTask.Trim(),
            look = NeedsLookBrush(brush) ? brushLook : PieceKind.Toy1,
            doneLook = brush == PieceKind.Assemble ? brushDoneLook : PieceKind.Floor,
            needs = string.IsNullOrWhiteSpace(brushNeeds) ? string.Empty : brushNeeds.Trim(),
            futureHint = string.IsNullOrWhiteSpace(brushHint) ? string.Empty : brushHint.Trim(),
            fragile = brushFragile
        });
        selected = level.pieces.Count - 1;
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

    void RemoveOverlapping(int x, int y, int spanX, int spanY)
    {
        for (int i = level.pieces.Count - 1; i >= 0; i--)
        {
            var piece = level.pieces[i];
            if (piece.kind == PieceKind.Floor)
            {
                continue;
            }

            if (Overlaps(piece.x, piece.y, piece.UsedSpanX(), piece.UsedSpanY(), x, y, spanX, spanY))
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
        EditorGUILayout.LabelField("Tasks Future sees", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Each task is a text line Future reads, optionally with a place picture. " +
            "Match Task id to the piece’s Task id (e.g. a stocking and a lost toy both use “toy”). " +
            "A lost item and its socket share one task id. Past shows the ghost, Future stands on it and makes it real, Present carries it to the mark. " +
            "No color matching — describe a normal object Present can use.",
            MessageType.None);
        if (level.tasks == null)
        {
            level.tasks = new List<LevelTask>();
        }

        for (int i = 0; i < level.tasks.Count; i++)
        {
            var task = level.tasks[i];
            EditorGUILayout.BeginVertical("box");
            task.id = EditorGUILayout.TextField("Id", task.id);
            task.futureText = EditorGUILayout.TextField("Line", task.futureText);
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

    static Color Swatch(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Wall: return new Color(0.25f, 0.2f, 0.22f);
            case PieceKind.FallenObstacle: return new Color(0.7f, 0.4f, 0.2f);
            case PieceKind.FallenPath: return new Color(0.15f, 0.16f, 0.22f);
            case PieceKind.FutureFall: return new Color(1f, 0.35f, 0.25f);
            case PieceKind.Crumble: return new Color(0.9f, 0.75f, 0.3f);
            case PieceKind.Entrance: return new Color(0.95f, 0.85f, 0.3f);
            case PieceKind.Bell: return new Color(0.85f, 0.85f, 0.55f);
            case PieceKind.Door: return new Color(0.55f, 0.35f, 0.22f);
            case PieceKind.Feast: return new Color(0.85f, 0.55f, 0.35f);
            case PieceKind.Tree: return new Color(0.3f, 0.65f, 0.35f);
            case PieceKind.House: return new Color(0.55f, 0.35f, 0.28f);
            case PieceKind.PictureSpot: return new Color(0.7f, 0.7f, 0.85f);
            case PieceKind.Interactable: return new Color(0.55f, 0.7f, 0.9f);
            case PieceKind.LostItem: return new Color(0.65f, 0.82f, 1f);
            case PieceKind.ToolTarget: return new Color(0.85f, 0.9f, 0.95f);
            case PieceKind.Assemble: return new Color(0.55f, 0.75f, 0.45f);
            case PieceKind.Gate: return new Color(0.7f, 0.4f, 0.55f);
            case PieceKind.FuturePick: return new Color(0.45f, 0.85f, 0.5f);
            case PieceKind.Shard: return new Color(1f, 0.85f, 0.35f);
            case PieceKind.ItemSocket: return new Color(0.95f, 0.78f, 0.28f);
            case PieceKind.ChristmasLights: return new Color(1f, 0.85f, 0.35f);
            case PieceKind.PresentBox: return new Color(0.8f, 0.2f, 0.25f);
            case PieceKind.SnowmanBroken: return new Color(0.75f, 0.8f, 0.85f);
            case PieceKind.SnowmanBuilt: return new Color(0.9f, 0.95f, 1f);
            case PieceKind.Stones: return new Color(0.45f, 0.45f, 0.48f);
            case PieceKind.CarrotBox: return new Color(0.9f, 0.5f, 0.15f);
            case PieceKind.Speaker: return new Color(0.25f, 0.25f, 0.3f);
            case PieceKind.Building1: return new Color(0.45f, 0.32f, 0.22f);
            case PieceKind.Building2: return new Color(0.5f, 0.28f, 0.25f);
            case PieceKind.Table: return new Color(0.62f, 0.45f, 0.28f);
            case PieceKind.TableCloth: return new Color(0.7f, 0.25f, 0.28f);
            case PieceKind.Box1: return new Color(0.72f, 0.55f, 0.32f);
            case PieceKind.Box2: return new Color(0.55f, 0.4f, 0.25f);
            case PieceKind.Fence: return new Color(0.62f, 0.4f, 0.22f);
            case PieceKind.Stocking: return new Color(0.75f, 0.15f, 0.2f);
            case PieceKind.PetBowl: return new Color(0.35f, 0.55f, 0.75f);
            case PieceKind.PetBowlFilled: return new Color(0.25f, 0.45f, 0.7f);
            case PieceKind.Toy1: return new Color(0.85f, 0.45f, 0.6f);
            case PieceKind.Toy2: return new Color(0.4f, 0.7f, 0.45f);
            case PieceKind.Toy3: return new Color(0.55f, 0.4f, 0.75f);
            case PieceKind.NpcMale: return new Color(0.35f, 0.45f, 0.65f);
            case PieceKind.NpcFemale: return new Color(0.65f, 0.4f, 0.5f);
            default: return new Color(0.75f, 0.75f, 0.8f);
        }
    }

    static string Mark(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Wall: return "#";
            case PieceKind.Entrance: return "E";
            case PieceKind.FallenObstacle: return "B";
            case PieceKind.FallenPath: return "G";
            case PieceKind.FutureFall: return "F";
            case PieceKind.Crumble: return "C";
            case PieceKind.Bell: return "!";
            case PieceKind.Door: return "D";
            case PieceKind.Feast: return "S";
            case PieceKind.Tree: return "T";
            case PieceKind.House: return "H";
            case PieceKind.PictureSpot: return "P";
            case PieceKind.Interactable: return "I";
            case PieceKind.LostItem: return "L";
            case PieceKind.ToolTarget: return "n";
            case PieceKind.Assemble: return "&";
            case PieceKind.Gate: return "X";
            case PieceKind.FuturePick: return "a";
            case PieceKind.Shard: return "◆";
            case PieceKind.ItemSocket: return "+";
            case PieceKind.ChristmasLights: return "*";
            case PieceKind.PresentBox: return "J";
            case PieceKind.SnowmanBroken: return "z";
            case PieceKind.SnowmanBuilt: return "Z";
            case PieceKind.Stones: return "o";
            case PieceKind.CarrotBox: return "v";
            case PieceKind.Speaker: return "A";
            case PieceKind.Building1: return "1";
            case PieceKind.Building2: return "2";
            case PieceKind.Table: return "t";
            case PieceKind.TableCloth: return "w";
            case PieceKind.Box1: return "x";
            case PieceKind.Box2: return "y";
            case PieceKind.Fence: return "|";
            case PieceKind.Stocking: return "k";
            case PieceKind.PetBowl: return "u";
            case PieceKind.PetBowlFilled: return "U";
            case PieceKind.Toy1: return "7";
            case PieceKind.Toy2: return "8";
            case PieceKind.Toy3: return "9";
            case PieceKind.NpcMale: return "M";
            case PieceKind.NpcFemale: return "W";
            default: return ".";
        }
    }
}
