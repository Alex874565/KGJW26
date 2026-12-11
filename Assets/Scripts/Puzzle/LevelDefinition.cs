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
    public Vector2Int safeCell = new Vector2Int(5, 2);
    [TextArea(2, 6)]
    public string story;
    public List<PlacedPiece> pieces = new List<PlacedPiece>();
    public List<LevelTask> tasks = new List<LevelTask>();

    public Vector3 CellCenter(int x, int y)
    {
        return new Vector3(x + 0.5f, y + 0.5f, 0f);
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
