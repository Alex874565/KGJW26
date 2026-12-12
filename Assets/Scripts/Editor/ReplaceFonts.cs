using UnityEngine;
using UnityEditor;
using TMPro;

public class ReplaceFonts : EditorWindow
{
    private TMP_FontAsset newFont;

    [MenuItem("Tools/Replace Fonts")]
    public static void Open()
    {
        GetWindow<ReplaceFonts>("Replace Fonts");
    }

    private void OnGUI()
    {
        newFont = (TMP_FontAsset)EditorGUILayout.ObjectField(
            "New Font",
            newFont,
            typeof(TMP_FontAsset),
            false
        );

        if (GUILayout.Button("Replace Fonts in Open Scenes"))
        {
            if (newFont == null)
                return;

            TMP_Text[] texts = FindObjectsByType<TMP_Text>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

            foreach (TMP_Text text in texts)
            {
                Undo.RecordObject(text, "Replace Font");

                text.font = newFont;

                PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                EditorUtility.SetDirty(text);
            }

            Debug.Log($"Updated {texts.Length} text elements.");
        }
    }
}