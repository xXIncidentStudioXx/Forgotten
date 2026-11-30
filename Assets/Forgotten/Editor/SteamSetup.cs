using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Gets the project ready for playing together over Steam, by itself:
    ///  - adds Steamworks.NET (from its Git address) if it isn't in the project yet,
    ///  - once it is, turns on FORGOTTEN_STEAM, which switches the game's Steam code on
    ///    (Scripts/Net/SteamLink.cs; without it the game builds with Steam turned off),
    ///  - and puts a steam_appid.txt holding 480 (Valve's test game, "Spacewar") beside the
    ///    project, so Steam starts in the editor until the game has its own Steam app id.
    /// Git needs to be installed for the package to be added from its Git address; if it can't
    /// be, the Console says so (it can also be added by hand: Window > Package Manager > + >
    /// Install package from git URL, with the address below).
    /// </summary>
    [InitializeOnLoad]
    public static class SteamSetup
    {
        public const string PackageUrl = "https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net";
        const string Define = "FORGOTTEN_STEAM";
        const string TriedKey = "Forgotten.SteamSetup.Tried";

        static AddRequest adding;

        static SteamSetup() => EditorApplication.delayCall += Check;

        [MenuItem("Forgotten/Steam/Set Up Again")]
        static void SetUpAgain() { SessionState.SetBool(TriedKey, false); Check(); }

        static void Check()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            WriteAppId();
            // (looked for by name in the assemblies Steamworks.NET comes as - not by walking every loaded assembly, which Unity warns
            // can hand back unloaded ones; 2026-11-04)
            bool present = Type.GetType("Steamworks.SteamAPI, com.rlabrecque.steamworks.net", false) != null
                        || Type.GetType("Steamworks.SteamAPI, Steamworks.NET", false) != null
                        || UnityEditor.Compilation.CompilationPipeline.GetAssemblies().Any(x => x.name == "com.rlabrecque.steamworks.net");
            SetDefine(present);
            if (present || adding != null || SessionState.GetBool(TriedKey, false)) return;
            SessionState.SetBool(TriedKey, true);   // (once a session: don't keep trying if it fails)
            Debug.Log("[Forgotten] Adding Steamworks.NET for playing together over Steam...");
            adding = Client.Add(PackageUrl);
            EditorApplication.update += WaitForAdd;
        }

        static void WaitForAdd()
        {
            if (adding == null || !adding.IsCompleted) return;
            EditorApplication.update -= WaitForAdd;
            if (adding.Status == StatusCode.Success)
                Debug.Log("[Forgotten] Steamworks.NET added. Steam play turns on once the scripts have recompiled.");
            else
                Debug.LogWarning("[Forgotten] Couldn't add Steamworks.NET (" + adding.Error?.message + "). Is Git installed? " +
                                 "It can be added by hand: Window > Package Manager > + > Install package from git URL: " + PackageUrl);
            adding = null;
        }

        static void SetDefine(bool on)
        {
            var target = NamedBuildTarget.Standalone;
            var defines = PlayerSettings.GetScriptingDefineSymbols(target).Split(';').Where(d => d.Length > 0).ToList();
            bool has = defines.Contains(Define);
            if (has == on) return;
            if (on) defines.Add(Define); else defines.Remove(Define);
            PlayerSettings.SetScriptingDefineSymbols(target, string.Join(";", defines));
            Debug.Log(on ? "[Forgotten] Steam play is on (FORGOTTEN_STEAM)." : "[Forgotten] Steam play is off: Steamworks.NET isn't in the project.");
        }

        // steam_appid.txt beside the project (Steam reads it when the game isn't started by Steam)
        static void WriteAppId()
        {
            try
            {
                string path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "steam_appid.txt");
                if (!File.Exists(path)) File.WriteAllText(path, "480");
            }
            catch (Exception e) { Debug.LogWarning("[Forgotten] Couldn't write steam_appid.txt: " + e.Message); }
        }
    }

    /// <summary>Puts steam_appid.txt beside a built game too (until it's started through Steam itself).</summary>
    public class SteamAppIdInBuild : UnityEditor.Build.IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;
        public void OnPostprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            try
            {
                string from = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "steam_appid.txt");
                string dir = Path.GetDirectoryName(report.summary.outputPath);
                if (File.Exists(from) && !string.IsNullOrEmpty(dir)) File.Copy(from, Path.Combine(dir, "steam_appid.txt"), true);
            }
            catch (Exception e) { Debug.LogWarning("[Forgotten] Couldn't copy steam_appid.txt into the build: " + e.Message); }
        }
    }
}
