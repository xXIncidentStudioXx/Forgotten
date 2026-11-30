using UnityEditor;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Keeps the game's font (Resources/ForgottenText.ttf) imported for sharp text: hinted
    /// (letters snapped to the pixel grid), drawn at whatever size is asked for, and with the
    /// font itself kept in the build. Fixes the settings by itself if they're ever changed.
    /// </summary>
    [InitializeOnLoad]
    public class ForgottenFontImport : AssetPostprocessor
    {
        const string Path = "Assets/Forgotten/Resources/ForgottenText.ttf";

        static ForgottenFontImport() => EditorApplication.delayCall += Check;

        static bool Right(TrueTypeFontImporter t) =>
            t.fontRenderingMode == FontRenderingMode.HintedSmooth && t.fontTextureCase == FontTextureCase.Dynamic && t.includeFontData;

        static void Set(TrueTypeFontImporter t)
        {
            t.fontRenderingMode = FontRenderingMode.HintedSmooth;
            t.fontTextureCase = FontTextureCase.Dynamic;
            t.includeFontData = true;
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetImporter.GetAtPath(Path) is TrueTypeFontImporter t && !Right(t))
            {
                Set(t);
                t.SaveAndReimport();
            }
        }

        void OnPreprocessAsset()
        {
            if (assetPath == Path && assetImporter is TrueTypeFontImporter t) Set(t);
        }
    }
}
