using UnityEditor;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Imports the torch's textures (Resources/Torch) as tiny pixel art, like the blocks: point
    /// filtered, no mip-maps, not compressed, full size, with their transparency (the flame's
    /// flip-book is cut out by it). Fixes the settings by itself if they're ever changed.
    /// </summary>
    [InitializeOnLoad]
    public class TorchTextureImport : AssetPostprocessor
    {
        const string Folder = "Assets/Forgotten/Resources/Torch/";

        // (once an editor session, not after every compile - new ones are seen to as they come in, and a build checks again; 2026-10-30)
        static TorchTextureImport()
        {
            if (SessionState.GetBool("Forgotten.TorchTextureImport.Checked", false)) return;
            SessionState.SetBool("Forgotten.TorchTextureImport.Checked", true);
            EditorApplication.delayCall += Check;
        }

        // (the *_Normal ones are normal maps)
        static TextureImporterType TypeFor(string path) =>
            path.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;

        static bool Right(TextureImporter t) =>
            t.textureType == TypeFor(t.assetPath) && t.filterMode == FilterMode.Point && !t.mipmapEnabled
            && t.textureCompression == TextureImporterCompression.Uncompressed && t.npotScale == TextureImporterNPOTScale.None
            && (t.textureType == TextureImporterType.NormalMap || t.alphaIsTransparency);

        static void Set(TextureImporter t)
        {
            t.textureType = TypeFor(t.assetPath);
            t.filterMode = FilterMode.Point;
            t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.npotScale = TextureImporterNPOTScale.None;
            if (t.textureType != TextureImporterType.NormalMap)
            {
                t.alphaIsTransparency = true;
                t.alphaSource = TextureImporterAlphaSource.FromInput;
            }
            t.wrapMode = TextureWrapMode.Repeat;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is TextureImporter t && !Right(t)) { Set(t); t.SaveAndReimport(); }
            }
        }

        void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(Folder) && assetImporter is TextureImporter t) Set(t);
        }
    }
}
