using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class LevelStudioWindow : EditorWindow
{
    LevelDefinition level;
    PieceKind brush = PieceKind.Bell;
    PieceKind paintBrush = PieceKind.Bell;
    bool eraseMode;
    string brushTask = "";
    Vector2 scroll;
    int selected = -1;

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
        level.safeCell = EditorGUILayout.Vector2IntField("Start cell", level.safeCell);
        level.story = EditorGUILayout.TextArea(level.story ?? "", GUILayout.MinHeight(48f));

        EditorGUILayout.Space(6f);
        EditorGUILayout.HelpBox(
            "Two layers, one grid:\n" +
            "• Tilemaps (scene) — Ground / Roads / Background / Collision. Paint with Window → 2D → Tile Palette. " +
            "Run Tools → Christmas → Ensure Level Tilemaps once per day scene.\n" +
            "• Level Studio (this window) — puzzle objects only (bell, door, fallen beam, Future hazards, interactables). " +
            "Cell (0,0) matches tilemap cell (0,0).\n" +
            "Walls: paint on Collision tilemap when LevelWorld is present; Wall brush here is only a fallback.",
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
        if (eraseMode)
        {
            EditorGUILayout.HelpBox("Erase is on — click cells to clear them. Click Erasing again to paint.", MessageType.Info);
        }

        EditorGUILayout.Space(4f);
        EditorGUILayout.LabelField("Grid", EditorStyles.boldLabel);
        for (int y = level.height - 1; y >= 0; y--)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            for (int x = 0; x < level.width; x++)
            {
                var piece = Find(x, y);
                var color = piece == null ? new Color(0.2f, 0.22f, 0.2f) : Swatch(piece.kind);
                var previous = GUI.backgroundColor;
                GUI.backgroundColor = color;
                if (GUILayout.Button(piece == null ? "" : Mark(piece.kind), GUILayout.Width(28f), GUILayout.Height(28f)))
                {
                    Paint(x, y);
                }

                GUI.backgroundColor = previous;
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

    static PieceKind DrawPaintBrushPopup(PieceKind current)
    {
        var kinds = new[]
        {
            PieceKind.Wall,
            PieceKind.Entrance,
            PieceKind.FallenObstacle,
            PieceKind.FallenPath,
            PieceKind.FutureFall,
            PieceKind.Crumble,
            PieceKind.Bell,
            PieceKind.Door,
            PieceKind.Feast,
            PieceKind.Tree,
            PieceKind.House,
            PieceKind.PictureSpot,
            PieceKind.Interactable
        };
        var labels = new string[kinds.Length];
        var index = 0;
        for (var i = 0; i < kinds.Length; i++)
        {
            labels[i] = LabelFor(kinds[i]);
            if (kinds[i] == current)
            {
                index = i;
            }
        }

        index = EditorGUILayout.Popup("Brush", index, labels);
        return kinds[Mathf.Clamp(index, 0, kinds.Length - 1)];
    }

    static string LabelFor(PieceKind kind)
    {
        switch (kind)
        {
            case PieceKind.Interactable: return "Interactable (Present)";
            case PieceKind.PictureSpot: return "Picture spot";
            case PieceKind.FallenObstacle: return "Fallen obstacle";
            case PieceKind.FallenPath: return "Fallen path";
            case PieceKind.FutureFall: return "Future fall";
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

    PlacedPiece Find(int x, int y)
    {
        for (int i = 0; i < level.pieces.Count; i++)
        {
            if (level.pieces[i].x == x && level.pieces[i].y == y && level.pieces[i].kind != PieceKind.Floor)
            {
                return level.pieces[i];
            }
        }

        return null;
    }

    void Paint(int x, int y)
    {
        for (int i = level.pieces.Count - 1; i >= 0; i--)
        {
            if (level.pieces[i].x == x && level.pieces[i].y == y)
            {
                level.pieces.RemoveAt(i);
            }
        }

        if (brush == PieceKind.Floor)
        {
            return;
        }

        level.pieces.Add(new PlacedPiece
        {
            kind = brush,
            x = x,
            y = y,
            taskId = string.IsNullOrWhiteSpace(brushTask) ? null : brushTask.Trim()
        });
        selected = level.pieces.Count - 1;
    }

    void DrawTasks()
    {
        EditorGUILayout.LabelField("Tasks Future sees", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Each task is a text line Future reads, optionally with a place picture. " +
            "Match Task id to the piece’s Task id (e.g. paint a Bell with task id “bell”, then add a task with id “bell”). " +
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
            default: return ".";
        }
    }
}
