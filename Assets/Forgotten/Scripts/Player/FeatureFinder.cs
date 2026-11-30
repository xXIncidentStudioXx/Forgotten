using System.Collections.Generic;
using System.Threading.Tasks;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// F10: dots on the screen at the generated places round you, seen through the ground (2026-10-27, user: "im having a
    /// hard time finding them lets add dots in to them and the cave/tunnel cave clumps so i can find them turn on off with
    /// f10"): great shafts (red), cave systems (blue), tunnel mazes (yellow) and ravines (green), within FindRadius
    /// across, each with its distance and height. Found again every few seconds as you move. Off by default each play; a
    /// key in the corner says what the colours are. Hidden in menus and while loading. Created by BlockWorld.
    /// </summary>
    public class FeatureFinder : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const float FindRadius = 320f;      // blocks across from you
        const float RefreshSeconds = 3f;
        const float RefreshMove = 48f;      // blocks moved before looking again
        const int MaxShown = 160;           // nearest first

        bool showing;
        readonly List<FeatureMark> marks = new List<FeatureMark>();
        Task<List<FeatureMark>> looking;   // (found off the main thread: the first look over new ground generates some caves early)
        Vector3 foundAt;
        float foundTime = -999f;
        GUIStyle label, legend;
        Texture2D dot;

        static readonly Color[] Colors =
        {
            new Color(1f, 0.25f, 0.2f),    // shaft
            new Color(0.35f, 0.65f, 1f),   // caves
            new Color(1f, 0.85f, 0.25f),   // maze
            new Color(0.4f, 1f, 0.45f),    // ravine
            new Color(1f, 0.55f, 0.1f),    // horizontal great shaft (22:16)
        };
        static readonly string[] Names = { "shaft", "caves", "maze", "ravine", "h-shaft" };

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f10Key.wasPressedThisFrame && !MainMenu.IsOpen)
            {
                showing = !showing;
                foundTime = -999f;
                if (!showing) marks.Clear();
            }
            if (looking != null && looking.IsCompleted)
            {
                if (looking.Status == TaskStatus.RanToCompletion && showing) { marks.Clear(); marks.AddRange(looking.Result); }
                else if (looking.IsFaulted) Debug.LogWarning("FeatureFinder: " + looking.Exception?.GetBaseException().Message);
                looking = null;
            }
            if (!showing || world == null || world.IsLoading || looking != null) return;
            Vector3 here = world.ViewerPosition;
            float moved = new Vector2(here.x - foundAt.x, here.z - foundAt.z).magnitude;
            if (Time.unscaledTime - foundTime < RefreshSeconds && moved < RefreshMove) return;
            foundAt = here; foundTime = Time.unscaledTime;
            var gen = world.generator;
            looking = Task.Run(() =>
            {
                var found = new List<FeatureMark>();
                gen.FindFeatures(here, FindRadius, found);
                found.Sort((a, b) => (a.pos - here).sqrMagnitude.CompareTo((b.pos - here).sqrMagnitude));
                if (found.Count > MaxShown) found.RemoveRange(MaxShown, found.Count - MaxShown);
                return found;
            });
        }

        void OnGUI()
        {
            if (!showing || world == null || world.IsLoading || MainMenu.IsOpen) return;
            var cam = Camera.main;
            if (cam == null) return;
            if (dot == null) { dot = new Texture2D(1, 1); dot.SetPixel(0, 0, Color.white); dot.Apply(); }
            if (label == null)
            {
                label = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.UpperLeft };
                legend = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperRight };
            }
            Vector3 here = world.ViewerPosition;
            var old = GUI.color;
            foreach (var m in marks)
            {
                Vector3 sp = cam.WorldToScreenPoint(m.pos);
                if (sp.z <= 0f) continue;   // (behind you)
                float x = sp.x, y = Screen.height - sp.y;
                float dist = Vector3.Distance(here, m.pos);
                float s = Mathf.Lerp(12f, 5f, Mathf.Clamp01(dist / FindRadius));   // (nearer: bigger)
                var c = Colors[(int)m.kind];
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(x - s / 2f - 1f, y - s / 2f - 1f, s + 2f, s + 2f), dot);
                GUI.color = c;
                GUI.DrawTexture(new Rect(x - s / 2f, y - s / 2f, s, s), dot);
                if (dist < FindRadius * 0.6f)
                {
                    GUI.color = new Color(c.r, c.g, c.b, 0.9f);
                    GUI.Label(new Rect(x + s, y - 8f, 200f, 20f), $"{Names[(int)m.kind]} {Mathf.RoundToInt(dist)}m  y {Mathf.RoundToInt(m.pos.y)}", label);
                }
            }
            // what the colours are
            float ly = 40f;
            for (int k = 0; k < Names.Length; k++)
            {
                GUI.color = Colors[k];
                GUI.Label(new Rect(Screen.width - 230f, ly, 210f, 20f), "● " + Names[k], legend);
                ly += 17f;
            }
            GUI.color = new Color(1f, 1f, 1f, 0.7f);
            GUI.Label(new Rect(Screen.width - 230f, ly, 210f, 20f), "F10 to hide", legend);
            GUI.color = old;
        }

        void OnDestroy()
        {
            if (dot != null) Destroy(dot);
        }
    }
}
