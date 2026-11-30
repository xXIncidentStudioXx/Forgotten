using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Moves files nothing uses any more into Assets/Trash, keeping their folders (Assets/Trash/Forgotten/Scripts/...), so they're
    /// easy to look over and delete in one go (2026-11-04, user: "put any unused model in to a new trash folder in the unity game for
    /// easy removal"). Moved with AssetDatabase.MoveAsset, so their .meta files go with them.
    ///
    /// It runs by itself once an editor session (a file already moved, or gone, is skipped), and again from
    /// Forgotten > Move Unused To Trash. To get rid of them: delete the Assets/Trash folder in the Project window.
    /// Nothing in Trash goes into a build even before it's deleted: a Resources folder is renamed "Resources (trash)" on the way in (Unity
    /// only builds in folders named exactly Resources), and Trash.asmdef - with a define nothing sets - keeps its scripts from compiling,
    /// so a moved script's start-up code doesn't run either (2026-11-04).
    /// </summary>
    [InitializeOnLoad]
    static class MoveUnusedToTrash
    {
        const string Trash = "Assets/Trash";

        // what's unused (checked 2026-11-04: nothing in the game's code refers to these)
        static readonly string[] Unused =
        {
            // empty files left behind by renames - their own comments say they can go
            "Assets/Forgotten/Scripts/Creatures/FarmAnimal.cs",    // (renamed Beast.cs, 2026-10-31)
            "Assets/Forgotten/Scripts/Creatures/FarmModels.cs",    // (renamed BeastModels.cs)
            "Assets/Forgotten/Scripts/Player/FarmItems.cs",        // (renamed BeastItems.cs)
            "Assets/Forgotten/Scripts/Creatures/Grazer.cs",        // (the Eyeless Grazer, removed 2026-10-28)
            "Assets/Forgotten/Scripts/Creatures/DarkPlayer.cs",    // (retired with the ready combat system 2026-11-10 - the full file is in "Old Combat")
            "Assets/Forgotten/Scripts/Player/GrazerItems.cs",
            // models no longer drawn
            "Assets/Forgotten/Scripts/Player/BurntStickModel.cs",  // (the burnt stick became the Burnt Down Torch, TorchModel in Torches.cs)
            "Assets/Forgotten/Resources/Creatures/Grazer.png",     // (the Eyeless Grazer's skin)
            "Assets/Forgotten/Resources/Creatures/Grazer_Normal.png",
        };

        static MoveUnusedToTrash()
        {
            if (SessionState.GetBool("Forgotten.MoveUnusedToTrash.Ran", false)) return;
            SessionState.SetBool("Forgotten.MoveUnusedToTrash.Ran", true);
            EditorApplication.delayCall += () => Move(false);
        }

        [MenuItem("Forgotten/Move Unused To Trash")]
        static void MoveNow() => Move(true);

        static void Move(bool asked)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var moved = new List<string>();
            bool any = false;
            foreach (var from in Unused) if (File.Exists(from)) any = true;
            if (any) KeepFromCompiling();
            foreach (var from in Unused)
            {
                if (!File.Exists(from)) continue;   // (moved already, or deleted)
                string to = Trash + "/" + from.Substring("Assets/".Length).Replace("/Resources/", "/Resources (trash)/");
                MakeFolders(Path.GetDirectoryName(to).Replace('\\', '/'));
                if (File.Exists(to)) to = AssetDatabase.GenerateUniqueAssetPath(to);
                string error = AssetDatabase.MoveAsset(from, to);
                if (string.IsNullOrEmpty(error)) moved.Add(from);
                else Debug.LogWarning($"[Forgotten] Couldn't move {from} to the trash: {error}");
            }

            if (moved.Count > 0)
            {
                WriteReadme();
                AssetDatabase.Refresh();
                Debug.Log($"[Forgotten] Moved {moved.Count} unused file(s) to {Trash} - look them over, then delete the folder:\n  " + string.Join("\n  ", moved));
            }
            else if (asked) Debug.Log("[Forgotten] Nothing unused left to move to the trash.");
        }

        // Trash.asmdef: the scripts in Trash go in an assembly of their own that's only built if FORGOTTEN_TRASH_COMPILE is defined -
        // which nothing does - so they stop compiling (and their start-up code stops running) the moment they're moved
        static void KeepFromCompiling()
        {
            MakeFolders(Trash);
            string path = Trash + "/Trash.asmdef";
            if (File.Exists(path)) return;
            File.WriteAllText(path, "{\n    \"name\": \"Forgotten.Trash\",\n    \"defineConstraints\": [ \"FORGOTTEN_TRASH_COMPILE\" ]\n}\n");
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        }

        static void MakeFolders(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            MakeFolders(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        static void WriteReadme()
        {
            string path = Trash + "/README.txt";
            if (File.Exists(path)) return;
            File.WriteAllText(path,
                "Files nothing in the game uses any more, moved here by Forgotten > Move Unused To Trash\n" +
                "(Assets/Forgotten/Editor/MoveUnusedToTrash.cs). Their folders are kept as they were.\n\n" +
                "When you're happy nothing is missing, delete this whole Trash folder in the Project window.\n");
        }
    }
}
