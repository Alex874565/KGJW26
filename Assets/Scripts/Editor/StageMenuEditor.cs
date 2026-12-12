using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class StageMenuEditor
{
    const string Path = "Assets/Resources/Carol/StageMenus.prefab";

    const string Hint = "Stage menus are in Assets/Resources/Carol/StageMenus. Story is the act card. Roles holds the Past, Present, and Future cards — edit those and every act copies them. Turn on Pause, Help, GameOver, Hit, or Ending to edit those screens. Help's sections live under Help → HelpScroll → Viewport → Content. Ending's Epilogue text is the closing speech. Save the prefab. The main menu and settings are objects in the Main Menu scene.";

    [MenuItem("Tools/Christmas/Edit Stage Menus")]
    public static void Edit()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.Log("Exit Play mode, then run this again to edit the act, pause, help, and game over screens.");
            return;
        }

        try
        {
            EnsurePrefab();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            return;
        }

        PrefabStageUtility.OpenPrefab(Path);
        Debug.Log(Hint);
    }

    static int tries;

    [InitializeOnLoadMethod]
    static void Watch()
    {
        EditorApplication.delayCall += EnsureWhenReady;
    }

    static void EnsureWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            if (tries++ < 20)
            {
                EditorApplication.delayCall += EnsureWhenReady;
            }

            return;
        }

        tries = 0;

        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>(Path) != null)
        {
            return;
        }

        try
        {
            EnsurePrefab();
            Debug.Log(Hint);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    public static void EnsurePrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Path) != null)
        {
            return;
        }

        var preview = EditorSceneManager.NewPreviewScene();
        var host = new GameObject("StageMenuBuilder");
        var root = new GameObject("StageMenus", typeof(RectTransform));
        try
        {
            SceneManager.MoveGameObjectToScene(host, preview);
            SceneManager.MoveGameObjectToScene(root, preview);
            var stage = host.AddComponent<Stage>();
            stage.BuildOverlayMenus(root.transform);
            var rect = root.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            root.AddComponent<GraphicRaycaster>();
            ShowForEditing(root);
            PrefabUtility.SaveAsPrefabAsset(root, Path);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    static void ShowForEditing(GameObject root)
    {
        var tags = root.GetComponentsInChildren<StageMenuTag>(true);
        for (int i = 0; i < tags.Length; i++)
        {
            var tagged = tags[i];
            if (tagged.kind == StageMenuTag.Kind.Story)
            {
                tagged.gameObject.SetActive(true);
                var group = tagged.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    group.alpha = 1f;
                }
            }
            else if (tagged.kind == StageMenuTag.Kind.StoryContinue || tagged.kind == StageMenuTag.Kind.StorySkip)
            {
                tagged.gameObject.SetActive(true);
                var group = tagged.GetComponent<CanvasGroup>();
                if (group != null)
                {
                    group.alpha = 1f;
                }
            }
        }
    }
}
