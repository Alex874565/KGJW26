using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Keeps Resources/Carol/TransitionArt.asset filled with Story cutscene sprites.
/// </summary>
public static class StoryTransitionWiring
{
    const string AssetPath = "Assets/Resources/Carol/TransitionArt.asset";
    const string StoryFolder = "Assets/Art/Story";

    // Story cutscenes used as random scene-transition curtains.
    static readonly string[] Prefer =
    {
        "wrath_intro.png",
        "past_intro.png",
        "future_intro.png",
        "present_intro.png",
        "act_cutscene.png",
        "christmasstory.png"
    };

    [InitializeOnLoadMethod]
    static void AutoWire()
    {
        EditorApplication.delayCall += TryWire;
    }

    static void TryWire()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryWire;
            return;
        }

        if (!Directory.Exists(StoryFolder))
        {
            return;
        }

        Wire();
    }

    [MenuItem("Tools/Christmas/Wire Transition Art")]
    public static void WireMenu()
    {
        Wire();
        Debug.Log("Transition cutscenes wired into TransitionArt.");
    }

    public static void Wire()
    {
        Directory.CreateDirectory("Assets/Resources/Carol");
        var art = AssetDatabase.LoadAssetAtPath<TransitionArt>(AssetPath);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<TransitionArt>();
            AssetDatabase.CreateAsset(art, AssetPath);
        }

        for (int i = 0; i < Prefer.Length; i++)
        {
            EnsureStorySprite(StoryFolder + "/" + Prefer[i]);
        }

        var list = new List<Sprite>();
        var seen = new HashSet<string>();
        void Add(string fileName)
        {
            string path = StoryFolder + "/" + fileName;
            if (!File.Exists(path) || !seen.Add(path))
            {
                return;
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null)
            {
                list.Add(sprite);
            }
        }

        for (int i = 0; i < Prefer.Length; i++)
        {
            Add(Prefer[i]);
        }

        bool changed = art.cutscenes == null || art.cutscenes.Length != list.Count;
        if (!changed)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (art.cutscenes[i] != list[i])
                {
                    changed = true;
                    break;
                }
            }
        }

        if (!changed)
        {
            return;
        }

        art.cutscenes = list.ToArray();
        EditorUtility.SetDirty(art);
        AssetDatabase.SaveAssets();
    }

    static void EnsureStorySprite(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            return;
        }

        bool dirty = importer.textureType != TextureImporterType.Sprite
            || importer.spriteImportMode != SpriteImportMode.Single
            || importer.mipmapEnabled
            || importer.npotScale != TextureImporterNPOTScale.None
            || !importer.alphaIsTransparency;
        if (!dirty)
        {
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.alphaIsTransparency = true;
        importer.SaveAndReimport();
    }
}
