using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RoomMenuEditor
{
    [MenuItem("Tools/Christmas/Place Room Menu In Scene")]
    public static void Place()
    {
        var room = Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        if (room == null)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Room.unity");
            room = Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        }

        if (room == null)
        {
            Debug.LogError("No RoomUI in the open scene.");
            return;
        }

        var existing = room.transform.Find("RoomCanvas");
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("The room menu is already in this scene. Move and edit the objects under RoomCanvas. Delete RoomCanvas if you want this menu to build a fresh copy.");
            return;
        }

        room.PlaceMenuInEditor();
        EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
        var canvas = room.transform.Find("RoomCanvas");
        if (canvas != null)
        {
            Selection.activeGameObject = canvas.gameObject;
        }

        Debug.Log("Room menu placed under RoomUI. Move pieces in the Scene view, and edit button and label text on each object. Save the scene.");
    }
}
