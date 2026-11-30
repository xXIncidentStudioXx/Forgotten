using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Several of the game's shaders are only looked up by name while it runs (Shader.Find):
    /// the sky, clouds, fog wall, far wall, torch and block outline. Unity only puts shaders
    /// into a built game when something in the project points at them, so in a build those
    /// lookups would find nothing and the fog, sky and clouds would be missing.
    ///
    /// This keeps one small material per shader in Assets/Forgotten/Resources/ShaderKeep.
    /// Everything in a Resources folder always goes into the build, and the materials take
    /// their shaders with them. It runs by itself whenever the editor loads scripts, and once
    /// more just before every build, so nothing needs doing by hand. (Materials rather than the
    /// "Always Included Shaders" list, because that list compiles every variant of a shader,
    /// which for URP's Simple Lit makes builds take far longer.)
    /// </summary>
    [InitializeOnLoad]
    public class KeepShadersInBuild : IPreprocessBuildWithReport
    {
        const string Folder = "Assets/Forgotten/Resources/ShaderKeep";

        // Every shader the game finds by name at run time.
        static readonly string[] Shaders =
        {
            "Forgotten/Square Sun Sky",
            "Forgotten/Clouds",
            "Forgotten/Fog Wall",
            "Forgotten/Wall Impostor",
            "Forgotten/Pixel Lit Block",
            "Universal Render Pipeline/Simple Lit",   // torch stick, the pale slime
            "Universal Render Pipeline/Unlit",        // torch flame
            "Sprites/Default",                        // the outline round the block you're aiming at
            "Forgotten/Wall Text",                    // the menu's writing on the tunnel walls
            "Forgotten/Torch Flame",                  // the torches' flip-book flames
            "Forgotten/Torch Wood",                   // the torches' stick and head
            "Forgotten/Slime Jelly",                  // the pale slime
            "Forgotten/Ghost",                        // see-through stand-ins for what you're about to put down
        };

        // (once an editor session, not after every compile - new ones are seen to as they come in, and a build checks again; 2026-10-30)
        static KeepShadersInBuild()
        {
            if (SessionState.GetBool("Forgotten.KeepShadersInBuild.Checked", false)) return;
            SessionState.SetBool("Forgotten.KeepShadersInBuild.Checked", true);
            EditorApplication.delayCall += Ensure;
        }

        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Ensure();

        static void Ensure()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool made = false;
            foreach (var name in Shaders)
            {
                string path = $"{Folder}/{name.Replace('/', '_').Replace(' ', '_')}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
                var shader = Shader.Find(name);
                if (shader == null) { Debug.LogWarning($"[Forgotten] Shader '{name}' not found, so it can't be kept for builds."); continue; }
                if (existing != null)
                {
                    if (existing.shader != shader) { existing.shader = shader; EditorUtility.SetDirty(existing); made = true; }
                    continue;
                }
                if (!AssetDatabase.IsValidFolder(Folder))
                {
                    Directory.CreateDirectory(Folder);
                    AssetDatabase.Refresh();
                }
                AssetDatabase.CreateAsset(new Material(shader) { name = name }, path);
                made = true;
            }
            // and Simple Lit with a normal map (the torch's wood): that variant of the shader is
            // only kept if a material in the build uses it
            {
                const string bumpPath = Folder + "/Simple_Lit_Normal_Map.mat";
                var lit = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(bumpPath) == null)
                {
                    if (!AssetDatabase.IsValidFolder(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }
                    var m = new Material(lit) { name = "Simple Lit (normal map)" };
                    m.EnableKeyword("_NORMALMAP");
                    AssetDatabase.CreateAsset(m, bumpPath);
                    made = true;
                }
            }
            // and Simple Lit see-through with a normal map (the pale slime's jelly)
            {
                const string jellyPath = Folder + "/Simple_Lit_Transparent_Normal_Map.mat";
                var lit = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (lit != null && AssetDatabase.LoadAssetAtPath<Material>(jellyPath) == null)
                {
                    if (!AssetDatabase.IsValidFolder(Folder)) { Directory.CreateDirectory(Folder); AssetDatabase.Refresh(); }
                    var m = new Material(lit) { name = "Simple Lit (see-through, normal map)" };
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.EnableKeyword("_NORMALMAP");
                    m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    AssetDatabase.CreateAsset(m, jellyPath);
                    made = true;
                }
            }
            if (made)
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[Forgotten] Shaders found by name are now kept for builds (Assets/Forgotten/Resources/ShaderKeep).");
            }
        }
    }
}
