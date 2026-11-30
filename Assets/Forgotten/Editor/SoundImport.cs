using UnityEditor;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Imports the game's sounds (Resources/Sounds) the way they're played (2026-10-30, see claude/sound.md):
    /// all forced to mono (a sound comes from one place in the world); short ones - footsteps, a fire flaring -
    /// decompressed when loaded and kept as ADPCM, so they start the instant they're asked for; loops
    /// (fire_*_loop) kept compressed in memory as Vorbis, which loops without a gap. Fixes the settings by
    /// itself if they're ever changed.
    /// </summary>
    [InitializeOnLoad]
    public class SoundImport : AssetPostprocessor
    {
        const string Folder = "Assets/Forgotten/Resources/Sounds/";

        // (once an editor session, not after every compile - new ones are seen to as they come in, and a build checks again; 2026-10-30)
        static SoundImport()
        {
            if (SessionState.GetBool("Forgotten.SoundImport.Checked.v2", false)) return;
            SessionState.SetBool("Forgotten.SoundImport.Checked.v2", true);
            EditorApplication.delayCall += Check;
        }

        static bool IsLoop(string path) => path.Contains("_loop");
        // (the weather is all round you, not from one place: kept stereo - 2026-10-31)
        static bool KeepStereo(string path) => path.Contains("/Sounds/Weather/");

        static AudioImporterSampleSettings Wanted(AudioImporter a)
        {
            var s = a.defaultSampleSettings;
            if (IsLoop(a.assetPath))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.7f;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.ADPCM;
            }
            return s;
        }

        static bool Right(AudioImporter a)
        {
            var s = a.defaultSampleSettings;
            var w = Wanted(a);
            return a.forceToMono == !KeepStereo(a.assetPath) && s.loadType == w.loadType && s.compressionFormat == w.compressionFormat
                && (!IsLoop(a.assetPath) || Mathf.Approximately(s.quality, w.quality));
        }

        static void Set(AudioImporter a)
        {
            a.forceToMono = !KeepStereo(a.assetPath);
            a.defaultSampleSettings = Wanted(a);
        }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetImporter.GetAtPath(path) is AudioImporter a && !Right(a)) { Set(a); a.SaveAndReimport(); }
            }
        }

        void OnPreprocessAudio()
        {
            if (assetPath.StartsWith(Folder) && assetImporter is AudioImporter a) Set(a);
        }
    }
}
