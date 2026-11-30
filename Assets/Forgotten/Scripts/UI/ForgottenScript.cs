using System.Text;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The Forgotten script: the game's own signs for A-Z and 0-9. Writing first appears in the
    /// signs, then turns back into plain letters one at a time, in a scattered order, over a
    /// few seconds - as if your eyes slowly made sense of it.
    ///
    /// The signs live in the game's font, Resources/ForgottenText.ttf (Liberation Sans with the
    /// signs added at U+E000 onwards: A-Z, then 0-9), so a line can mix signs and letters.
    /// </summary>
    public static class ForgottenScript
    {
        /// <summary>How long a piece of writing takes to turn all the way back into letters.</summary>
        public const float Seconds = 2.6f;

        const string Order = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        /// <summary>The signs for the kinds of world: survival (a flame), creative (a block) and
        /// passive (a closed eye); and for single player (one figure) and multiplayer (two).</summary>
        public const char SurvivalSign = '\uE024', CreativeSign = '\uE025', PassiveSign = '\uE026',
                          SinglePlayerSign = '\uE027', MultiplayerSign = '\uE028';
        const int FirstSign = 0xE000;

        static Font font;
        static bool? hasSigns;

        /// <summary>The game's font (letters and signs). Falls back to Unity's own if it's missing.</summary>
        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Resources.Load<Font>("ForgottenText");
                    hasSigns = null;
                    if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                }
                return font;
            }
        }

        static Font menuFont;
        /// <summary>The menus' font (2026-11-10, user: "ok lets use it for the menu text"): Resources/ForgottenMenu.ttf - IM Fell
        /// English SC with the same signs at U+E000 onwards. Falls back to the game's font if it's missing.</summary>
        public static Font MenuFont
        {
            get
            {
                if (menuFont == null) menuFont = Resources.Load<Font>("ForgottenMenu");
                return menuFont != null ? menuFont : Font;
            }
        }

        static bool HasSigns => hasSigns ??= Font != null && Font.HasCharacter((char)FirstSign);

        /// <summary>Every sign, for putting them in the font's texture ahead of time.</summary>
        public static string AllSigns
        {
            get
            {
                var sb = new StringBuilder(Order.Length);
                for (int i = 0; i < Order.Length; i++) sb.Append((char)(FirstSign + i));
                sb.Append(SurvivalSign).Append(CreativeSign).Append(PassiveSign).Append(SinglePlayerSign).Append(MultiplayerSign);
                return sb.ToString();
            }
        }

        static int SignIndex(char c)
        {
            if (c >= 'a' && c <= 'z') c = (char)(c - 32);
            return c >= 'A' && c <= 'Z' ? c - 'A' : c >= '0' && c <= '9' ? 26 + c - '0' : -1;
        }

        static readonly StringBuilder built = new StringBuilder(128);
        static uint[] keys = new uint[64];

        /// <summary>
        /// The text as it should look, age seconds after it first appeared: all signs at first
        /// (or with age below 0), each letter turning back at its own moment, plain text from
        /// Seconds on. Anything that isn't a letter or number is left as it is.
        /// </summary>
        public static string Show(string text, float age)
        {
            if (string.IsNullOrEmpty(text) || age >= Seconds || !HasSigns) return text;
            int n = 0;
            for (int i = 0; i < text.Length; i++) if (SignIndex(text[i]) >= 0) n++;
            if (n == 0) return text;
            if (keys.Length < n) keys = new uint[Mathf.NextPowerOfTwo(n)];
            for (int k = 0; k < n; k++) keys[k] = Mix((uint)k * 2654435761u ^ (uint)n * 40503u);
            built.Clear();
            int at = 0;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                int s = SignIndex(c);
                if (s < 0) { built.Append(c); continue; }
                // where this letter comes in the scattered order decides when it turns back
                int rank = 0;
                uint mine = keys[at];
                for (int k = 0; k < n; k++) if (keys[k] < mine || (keys[k] == mine && k < at)) rank++;
                float turns = Seconds * (rank + 1) / (n + 1f);
                built.Append(age < turns ? (char)(FirstSign + s) : c);
                at++;
            }
            return built.ToString();
        }

        /// <summary>The text in signs for good (letters and numbers never turn back).</summary>
        public static string Sealed(string text) => HasSigns ? Show(text, -1f) : text;

        static uint Mix(uint h)
        {
            h ^= h >> 16; h *= 0x7feb352d; h ^= h >> 15; h *= 0x846ca68b; h ^= h >> 16;
            return h;
        }
    }
}
