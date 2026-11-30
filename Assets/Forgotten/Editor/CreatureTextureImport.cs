using UnityEditor;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Imports the creatures' textures (Resources/Creatures) as tiny pixel art, like the blocks and
    /// the torch: point filtered, no mip-maps, not compressed, full size, repeating. The *_Normal ones
    /// are normal maps. Fixes the settings by itself if they're ever changed.
    /// </summary>
    [InitializeOnLoad]
    public class CreatureTextureImport : AssetPostprocessor
    {
        const string Folder = "Assets/Forgotten/Resources/Creatures/";

        // (once an editor session, not after every compile - new ones are seen to as they come in, and a build checks again; 2026-10-30)
        static CreatureTextureImport()
        {
            if (SessionState.GetBool("Forgotten.CreatureTextureImport.Checked", false)) return;
            SessionState.SetBool("Forgotten.CreatureTextureImport.Checked", true);
            EditorApplication.delayCall += Check;
        }

        static TextureImporterType TypeFor(string path) =>
            path.EndsWith("_Normal.png") ? TextureImporterType.NormalMap : TextureImporterType.Default;

        static bool Right(TextureImporter t) =>
            t.textureType == TypeFor(t.assetPath) && t.filterMode == FilterMode.Point && !t.mipmapEnabled
            && t.textureCompression == TextureImporterCompression.Uncompressed && t.npotScale == TextureImporterNPOTScale.None
            && t.wrapMode == TextureWrapMode.Repeat;

        static void Set(TextureImporter t)
        {
            t.textureType = TypeFor(t.assetPath);
            t.filterMode = FilterMode.Point;
            t.mipmapEnabled = false;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.npotScale = TextureImporterNPOTScale.None;
            t.wrapMode = TextureWrapMode.Repeat;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/'))) return;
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
