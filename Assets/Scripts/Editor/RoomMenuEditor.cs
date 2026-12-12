using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RoomMenuEditor
{
    const string EditHint = "RoomRow is the sample for every saved room. Change its colors, text, layout, or Join and Delete labels, and add anything else under it — Play copies that sample and fills in the room name and date. EmptyRoom, just under it, is the message when there are no rooms; turn it on to edit it. Both live under RoomCanvas → Home → RoomsScroll → Viewport → Content. Save the scene.";

    static bool scheduled;
    static int tries;

    [InitializeOnLoadMethod]
    static void WatchScenes()
    {
        EditorSceneManager.sceneOpened += (_, __) => ScheduleEnsure();
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                ScheduleEnsure();
            }
        };
        ScheduleEnsure();
    }

    static void ScheduleEnsure()
    {
        if (scheduled)
        {
            return;
        }

        scheduled = true;
        EditorApplication.delayCall += () =>
        {
            scheduled = false;
            EnsureInOpenScenes();
        };
    }

    static void EnsureInOpenScenes()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (tries++ < 20)
            {
                ScheduleEnsure();
            }

            return;
        }

        tries = 0;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        var room = UnityEngine.Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        if (room == null || EditorUtility.IsPersistent(room))
        {
            return;
        }

        try
        {
            var report = room.EnsureRoomTemplates();
            Finish(room.gameObject.scene, report.addedRow || report.addedEmpty);
            if (report.addedRow || report.addedEmpty)
            {
                Debug.Log(EditHint);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    [MenuItem("Tools/Christmas/Place Room Menu In Scene")]
    public static void Place()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.Log("Exit Play mode, then run this again to edit the room menu.");
            return;
        }

        var room = UnityEngine.Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        if (room == null)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Room.unity");
            room = UnityEngine.Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        }

        if (room == null)
        {
            Debug.LogError("No RoomUI in the open scene.");
            return;
        }

        var existing = room.transform.Find("RoomCanvas");
        if (existing == null)
        {
            room.PlaceMenuInEditor();
            Finish(room.gameObject.scene, true);
            var canvas = room.transform.Find("RoomCanvas");
            if (canvas != null && !Application.isBatchMode)
            {
                Selection.activeGameObject = canvas.gameObject;
            }

            Debug.Log("Room menu placed under RoomUI. " + EditHint);
            return;
        }

        RoomUI.RoomTemplateReport report;
        try
        {
            report = room.EnsureRoomTemplates();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            return;
        }

        Finish(room.gameObject.scene, report.addedRow || report.addedEmpty);
        if (!Application.isBatchMode)
        {
            var focus = report.roomRow != null ? report.roomRow : existing.gameObject;
            Selection.activeGameObject = focus;
            EditorGUIUtility.PingObject(focus);
        }

        Debug.Log(EditHint);
    }

    public static void AddRoomRowTemplates()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Room.unity");
        var room = UnityEngine.Object.FindAnyObjectByType<RoomUI>(FindObjectsInactive.Include);
        if (room == null)
        {
            Debug.LogError("No RoomUI in the Room scene.");
            if (Application.isBatchMode)
            {
                EditorApplication.Exit(1);
            }

            return;
        }

        var report = room.EnsureRoomTemplates();
        Finish(scene, report.addedRow || report.addedEmpty);
        if (!report.addedRow && !report.addedEmpty)
        {
            Debug.Log("Room row samples are already in the Room scene.");
        }
        else
        {
            Debug.Log(EditHint);
        }

        if (Application.isBatchMode)
        {
            EditorApplication.Exit(report.roomRow != null ? 0 : 1);
        }
    }

    static void Finish(Scene scene, bool changed)
    {
        if (!changed || !scene.IsValid())
        {
            return;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        if (Application.isBatchMode)
        {
            EditorSceneManager.SaveScene(scene);
        }
    }
}
