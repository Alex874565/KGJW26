using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Pixelmax has no digits, so times and codes were falling back to Liberation Sans.
/// This builds a matching digit font and puts it first in Pixelmax's fallback list.
/// </summary>
public static class PixelDigitWiring
{
    const string FontPath = "Assets/Fonts/Pixelmax-Digits.ttf";
    const string AssetPath = "Assets/Fonts/Pixelmax-Digits SDF.asset";
    const string PixelmaxPath = "Assets/Fonts/Pixelmax-Regular SDF.asset";
    const string Digits = "0123456789";
    static bool importQueued;

    [InitializeOnLoadMethod]
    static void AutoWire()
    {
        EditorApplication.delayCall += Wire;
    }

    [MenuItem("Tools/Christmas/Wire Digit Font")]
    public static void Wire()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Wire;
            return;
        }

        if (!File.Exists(FontPath))
        {
            return;
        }

        bool changed = false;
        var digits = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
        if (digits == null && AssetDatabase.LoadAssetAtPath<Font>(FontPath) == null)
        {
            if (importQueued)
            {
                return;
            }

            importQueued = true;
            AssetDatabase.ImportAsset(FontPath);
            EditorApplication.delayCall += Wire;
            return;
        }
        if (digits == null)
        {
            digits = CreateDigits();
            changed = digits != null;
        }
        else if (!digits.HasCharacters(Digits))
        {
            digits.TryAddCharacters(Digits, out _);
            EditorUtility.SetDirty(digits);
            changed = true;
        }

        var pixel = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(PixelmaxPath);
        if (digits != null && pixel != null && (pixel.fallbackFontAssetTable == null
            || pixel.fallbackFontAssetTable.Count == 0
            || pixel.fallbackFontAssetTable[0] != digits))
        {
            if (pixel.fallbackFontAssetTable == null)
            {
                pixel.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }

            pixel.fallbackFontAssetTable.Remove(digits);
            pixel.fallbackFontAssetTable.Insert(0, digits);
            EditorUtility.SetDirty(pixel);
            changed = true;
        }

        if (changed)
        {
            AssetDatabase.SaveAssets();
        }
    }

    static TMP_FontAsset CreateDigits()
    {
        var source = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (source == null)
        {
            return null;
        }

        var digits = TMP_FontAsset.CreateFontAsset(
            source, 90, 9, GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
        if (digits == null)
        {
            return null;
        }

        digits.TryAddCharacters(Digits, out _);
        digits.atlasTextures[0].name = "Pixelmax-Digits Atlas";
        digits.material.name = "Pixelmax-Digits Atlas Material";
        AssetDatabase.CreateAsset(digits, AssetPath);
        AssetDatabase.AddObjectToAsset(digits.atlasTextures[0], digits);
        AssetDatabase.AddObjectToAsset(digits.material, digits);
        return digits;
    }
}
