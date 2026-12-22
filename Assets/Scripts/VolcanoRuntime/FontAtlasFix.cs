// Volcano Rush - safety net for dynamic TextMeshPro fonts recovered from the build.
// A dynamic font draws its letters into its atlas texture at runtime; that texture must be
// Alpha8 and readable, otherwise the text shows as garbage pixels. If an atlas is not in that
// state, give the font a fresh Alpha8 atlas and let it rebuild its letters from the .otf file.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class FontAtlasFix
{
    static readonly HashSet<int> checkedFonts = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        Fix();
        SceneManager.sceneLoaded += (scene, mode) => Fix();
    }

    // Also call it after Resources.Load of a font that no scene uses yet (GameNotify, IntroCinematic).
    public static void Fix()
    {
        foreach (var font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
        {
            if (font == null || !checkedFonts.Add(font.GetInstanceID())) continue;
            if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic || font.sourceFontFile == null) continue;
            var atlas = font.atlasTexture;
            if (atlas != null && atlas.format == TextureFormat.Alpha8 && atlas.isReadable) continue;

            var fresh = new Texture2D(1, 1, TextureFormat.Alpha8, false) { name = font.name + " Atlas (runtime)" };
            font.atlasTextures = new[] { fresh };
            if (font.material != null) font.material.SetTexture(ShaderUtilities.ID_MainTex, fresh);
            font.ClearFontAssetData(true);
            Debug.Log($"FontAtlasFix: rebuilt atlas of '{font.name}' (was {(atlas != null ? atlas.format.ToString() : "none")})");
        }
    }
}
