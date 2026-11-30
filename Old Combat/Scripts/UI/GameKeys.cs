using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The keys the game is played with, changeable in the settings (kept in PlayerPrefs).
    /// The player, the torch and the pause key all ask here instead of naming keys themselves.
    /// </summary>
    public static class GameKeys
    {
        public enum Action { Forward, Back, Left, Right, Jump, Crouch, LieDown, Torch, Pause, Inventory, LeanLeft, LeanRight, Drop, Ready }   // (Ready 2026-10-24: R, the weapon up / at ease)

        public static readonly string[] Names = { "FORWARD", "BACK", "LEFT", "RIGHT", "JUMP", "CROUCH", "LIE DOWN", "SWAP HANDS", "PAUSE", "INVENTORY", "LEAN LEFT", "LEAN RIGHT", "DROP", "READY" };
        static readonly Key[] Defaults = { Key.W, Key.S, Key.A, Key.D, Key.Space, Key.C, Key.Z, Key.F, Key.Backquote, Key.Tab, Key.Q, Key.E, Key.G, Key.R };
        static Key[] keys;

        static string PrefKey(Action a) => "forgotten.key." + a;

        // Version 2 (2026-10-22): crouch moved from Left Shift to C, the inventory from E to Tab.
        const string VersionPref = "forgotten.keys.version";
        const int KeysVersion = 2;

        /// <summary>Once: a key still on its old default (saved by a swap) follows the new default,
        /// and anything else saved on C or Tab gives it up (it gets the old Shift / E instead).</summary>
        static void Migrate()
        {
            if (PlayerPrefs.GetInt(VersionPref, 1) >= KeysVersion) return;
            MoveDefault(Action.Crouch, Key.LeftShift);
            MoveDefault(Action.Inventory, Key.E);
            PlayerPrefs.SetInt(VersionPref, KeysVersion);
            PlayerPrefs.Save();
        }

        static void MoveDefault(Action a, Key oldDefault)
        {
            string p = PrefKey(a);
            if (PlayerPrefs.HasKey(p) && PlayerPrefs.GetInt(p) != (int)oldDefault) return;   // chosen by the player: keep it
            PlayerPrefs.DeleteKey(p);
            Key now = Defaults[(int)a];
            for (int i = 0; i < Defaults.Length; i++)
            {
                if (i == (int)a) continue;
                string q = PrefKey((Action)i);
                if (PlayerPrefs.HasKey(q) ? PlayerPrefs.GetInt(q) == (int)now : Defaults[i] == now)
                    PlayerPrefs.SetInt(q, (int)oldDefault);
            }
        }

        static Key[] All
        {
            get
            {
                if (keys != null) return keys;
                Migrate();
                keys = new Key[Defaults.Length];
                for (int i = 0; i < keys.Length; i++)
                {
                    int saved = PlayerPrefs.GetInt(PrefKey((Action)i), (int)Defaults[i]);
                    keys[i] = System.Enum.IsDefined(typeof(Key), saved) && saved != (int)Key.None ? (Key)saved : Defaults[i];
                }
                // an action never set by the player whose default another one has taken (an action added
                // later - lean, say - whose key was already given to something else): left without a key
                for (int i = 0; i < keys.Length; i++)
                {
                    if (PlayerPrefs.HasKey(PrefKey((Action)i))) continue;
                    for (int j = 0; j < keys.Length; j++)
                        if (j != i && keys[j] == keys[i] && PlayerPrefs.HasKey(PrefKey((Action)j))) { keys[i] = Key.None; break; }
                }
                return keys;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => keys = null;

        public static Key Get(Action a) => All[(int)a];

        /// <summary>Gives an action a new key; whatever had that key gets this one's old key instead.</summary>
        public static void Set(Action a, Key k)
        {
            var all = All;
            Key old = all[(int)a];
            for (int i = 0; i < all.Length; i++)
                if (i != (int)a && all[i] == k) { all[i] = old; PlayerPrefs.SetInt(PrefKey((Action)i), (int)old); }
            all[(int)a] = k;
            PlayerPrefs.SetInt(PrefKey(a), (int)k);
            PlayerPrefs.Save();
        }

        /// <summary>Puts these actions' keys back as they first were.</summary>
        public static void Reset(params Action[] which)
        {
            var all = All;
            foreach (var a in which) { all[(int)a] = Defaults[(int)a]; PlayerPrefs.DeleteKey(PrefKey(a)); }
            PlayerPrefs.Save();
        }

        static UnityEngine.InputSystem.Controls.KeyControl Control(Action a)
        {
            var kb = Keyboard.current;
            Key k = Get(a);
            return kb == null || k == Key.None ? null : kb[k];
        }

        public static bool Held(Action a) { var c = Control(a); return c != null && c.isPressed; }
        public static bool Pressed(Action a) { var c = Control(a); return c != null && c.wasPressedThisFrame; }

        /// <summary>The key's name as it's printed on this keyboard.</summary>
        public static string Label(Action a)
        {
            var c = Control(a);
            string s = c != null && !string.IsNullOrEmpty(c.displayName) ? c.displayName : Get(a).ToString();
            return s.ToUpperInvariant();
        }
    }

    /// <summary>
    /// How big the HUD is drawn - the hotbar and its bars, the crosshair, what's in your hands, the
    /// inventory's tablets - on top of the usual sizing to the screen (a setting: DISPLAY, HUD SIZE;
    /// kept in PlayerPrefs). 1 = as designed, from half to double.
    /// </summary>
    public static class HudSize
    {
        public const float Min = 0.5f, Max = 2f;
        const string PrefKey = "forgotten.hudScale";
        static float scale = -1f;

        public static float Scale
        {
            get
            {
                if (scale < 0f) scale = Mathf.Clamp(PlayerPrefs.GetFloat(PrefKey, 1f), Min, Max);
                return scale;
            }
            set
            {
                scale = Mathf.Clamp(Mathf.Round(value * 20f) / 20f, Min, Max);   // (in steps of 5%)
                PlayerPrefs.SetFloat(PrefKey, scale);
            }
        }

        public static void Reset() { PlayerPrefs.DeleteKey(PrefKey); scale = -1f; }

        /// <summary>The screen height (pixels) at which the HUD is drawn at its designed size; on taller
        /// screens it grows and on shorter ones it shrinks with them. (Was 1080, which left it small in
        /// anything short of a full 1080p screen - a game view in the editor, a smaller window.)</summary>
        public const float ReferenceHeight = 800f;

        /// <summary>The HUD's sizing to a screen this tall (before the HUD size setting): its height over
        /// ReferenceHeight, kept between min and 2.5.</summary>
        public static float ScreenUnit(float height, float min = 0.6f) => Mathf.Clamp(height / ReferenceHeight, min, 2.5f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => scale = -1f;
    }
}
