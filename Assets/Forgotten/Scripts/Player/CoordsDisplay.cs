using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// Where you are, in the top-left corner (2026-10-27, user: "i need to be able to see cords in game"):
    /// the block you're standing in (x, y, z), which way you're facing, and the chunk it's in.
    /// F7 shows or hides it (remembered between plays). Hidden on the title screen, the pause menu and
    /// while the world loads. Created by BlockWorld.
    /// </summary>
    public class CoordsDisplay : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const string PrefKey = "Forgotten.ShowCoords";
        bool showing = true;
        GUIStyle style, shadow;

        void Awake()
        {
            try { showing = PlayerPrefs.GetInt(PrefKey, 1) != 0; } catch { showing = true; }
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f7Key.wasPressedThisFrame && !MainMenu.IsOpen)
            {
                showing = !showing;
                try { PlayerPrefs.SetInt(PrefKey, showing ? 1 : 0); } catch { }
            }
        }

        static string Facing(Vector3 f)
        {
            // +z north, +x east (as the world's axes run)
            if (Mathf.Abs(f.x) > Mathf.Abs(f.z)) return f.x > 0 ? "east (+x)" : "west (-x)";
            return f.z > 0 ? "north (+z)" : "south (-z)";
        }

        void OnGUI()
        {
            if (!showing || world == null || world.IsLoading || MainMenu.IsOpen) return;
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.UpperLeft };
                style.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
                shadow = new GUIStyle(style);
                shadow.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
            }
            Vector3 p = world.ViewerPosition;
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            var cam = Camera.main;
            string facing = cam != null ? Facing(cam.transform.forward) : "";
            string text = $"X {x}   Y {y}   Z {z}\nfacing {facing}\nchunk {x >> Chunk.Shift}, {y >> Chunk.Shift}, {z >> Chunk.Shift}";
            // temperatures, for testing (2026-10-29 23:33): the chunk you're in (and the warmth its fires hold), what you feel, your body
            var cc = new Vector3Int(x >> Chunk.Shift, y >> Chunk.Shift, z >> Chunk.Shift);
            string held = ChunkHeat.TryGet(cc, out var cell) && cell.held >= 0.05f ? $" (fires +{cell.held:0.0})" : "";
            text += $"\nchunk temp {ChunkHeat.TempOf(world, cc):+0.0;-0.0;0.0}{held}";
            var heat = BodyHeat.Instance;
            if (heat != null && !Inventory.Endless) text += $"\nfeel {heat.FeltStep:+0;-0;0}   body {heat.Step:+0;-0;0} ({BodyHeat.NameOf(heat.BodyTier)})";
            var r = new Rect(12, 10, 460, 110);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), text, shadow);
            GUI.Label(r, text, style);
        }
    }
}
