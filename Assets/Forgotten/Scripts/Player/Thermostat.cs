using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Creative's thermostat (2026-10-31 01:16, user: "i need a themastat hud icon for creative on the top"). A small pixel
    /// thermometer at the top left of the screen (top middle till 2026-11-03), in creative only, so temperature can be read while testing:
    /// - the column of the glass is your body's step (BodyHeat.Step, -10 .. +10), coloured by its tier;
    /// - the little arrow beside the glass is what you feel right now (FeltStep), where the body is heading;
    /// - beside it, the tier's name, and the two numbers ("body -3  feels -5").
    /// Survival keeps no gauge (temperature there is only shown by the frost and the glow).
    /// </summary>
    public class Thermostat : MonoBehaviour
    {
        // Off (2026-11-24 00:39, user: "lets get rid of the temp counter in the top left corner"): no longer made at start. The code is kept;
        // put the line below back to have it again.
        // [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<Thermostat>() != null) return;
            var go = new GameObject("Thermostat");
            DontDestroyOnLoad(go);
            go.AddComponent<Thermostat>();
        }

        // the tiers' colours, Freezing .. Scorching
        static readonly Color Glass = new Color(0.82f, 0.79f, 0.72f, 0.95f);
        static readonly Color Inside = new Color(0.06f, 0.06f, 0.07f, 0.85f);
        static readonly Color Shade = new Color(0f, 0f, 0f, 0.45f);

        const int TubeRows = 18;   // (the glass's inside, in pixels; the body's 21 steps spread over it)

        GUIStyle nameStyle, numStyle;
        float shown = 0f;          // (the column, eased so it slides between steps)
        bool started;

        static readonly int[] TierEdges = { -11, -8, -5, -2, 2, 5, 8, 11 };
        static Color ColorOf(int step) => TempColors.Of(step);   // (the Temperature Lab's colours since 2026-10-31 02:01 - TempColors; TierColors no longer used)

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var world = BlockWorld.Instance;
            var heat = BodyHeat.Instance;
            if (!MainMenu.Creative || MainMenu.IsOpen || PlayerStats.Dead || heat == null || world == null || world.IsLoading || LoadingScreen.Covering) return;

            int body = heat.Step, felt = heat.FeltStep;
            float target = (body - BodyHeat.MinStep) / (float)(BodyHeat.MaxStep - BodyHeat.MinStep);
            shown = started ? Mathf.Lerp(shown, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f)) : target;
            started = true;

            float u = HudSize.ScreenUnit(Screen.height) * HudSize.Scale;
            float p = Mathf.Max(1f, Mathf.Round(2f * u));            // (one of the icon's pixels)
            const int W = 9, H = 26;                                   // (the icon, in its pixels)
            float textW = Mathf.Round(150f * u);
            float total = W * p + Mathf.Round(8f * u) + textW;
            float x0 = Mathf.Round(16f * u), y0 = Mathf.Round(10f * u);   // (top left since 2026-11-03 02:08, user: "move the creative temp over to the left"; it was top middle)
            GUI.depth = -20;
            var was = GUI.color;

            // a dim backing so it reads over the sky or snow
            Fill(new Rect(x0 - 6f * u, y0 - 4f * u, total + 12f * u, H * p + 8f * u), new Color(0f, 0f, 0f, 0.28f));

            void Px(int x, int y, int w, int h, Color c) => Fill(new Rect(x0 + x * p, y0 + y * p, w * p, h * p), c);

            // the glass: a tube with a round bulb at the bottom (a pixel of shadow down and right)
            Px(3, 1, 5, 20, Shade); Px(2, 20, 7, 6, Shade);
            Px(2, 0, 5, 20, Glass);                                    // tube
            Px(1, 19, 7, 5, Glass); Px(2, 18, 5, 7, Glass);            // bulb (corners cut)
            Px(3, 1, 3, TubeRows + 1, Inside);
            Px(2, 20, 5, 3, Inside); Px(3, 19, 3, 5, Inside);

            // the column: the bulb always full, the tube up to the body's step
            var col = ColorOf(body);
            Px(2, 20, 5, 3, col); Px(3, 19, 3, 5, col);
            float rise = shown * TubeRows;
            if (rise > 0f) Fill(new Rect(x0 + 3 * p, y0 + (1 + TubeRows - rise) * p, 3 * p, rise * p), col);
            Px(3, 20, 1, 1, new Color(1f, 1f, 1f, 0.5f));              // (a glint on the bulb)

            // marks on the glass: the comfortable middle, and each tier's edge
            foreach (int s in TierEdges)   // (the nine tiers' edges since 2026-10-31 15:45)
            {
                int row = RowOf(s < 0 ? s + 1 : s - 1);
                Px(0, row, 2, 1, s == -2 || s == 2 ? new Color(Glass.r, Glass.g, Glass.b, 0.55f) : new Color(Glass.r, Glass.g, Glass.b, 0.3f));
            }
            Px(0, RowOf(0), 2, 1, Glass);

            // what you feel: a small arrow on the right, pointing at the glass
            int fr = RowOf(felt);
            var fc = ColorOf(felt);
            Px(8, fr - 1, 1, 3, fc); Px(7, fr, 1, 1, fc);

            // the words
            if (nameStyle == null)
            {
                nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false, font = ForgottenScript.Font };
                numStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            }
            nameStyle.fontSize = Mathf.RoundToInt(22f * u);
            numStyle.fontSize = Mathf.RoundToInt(13f * u);
            float tx = x0 + W * p + Mathf.Round(8f * u), half = H * p * 0.5f;
            Text(new Rect(tx, y0, textW, half), BodyHeat.NameOf(heat.BodyTier), nameStyle, Color.Lerp(col, Color.white, 0.35f), u);
            Text(new Rect(tx, y0 + half, textW, half), "body " + Signed(body) + "   feels " + Signed(felt), numStyle, new Color(0.82f, 0.79f, 0.72f), u);

            GUI.color = was;
        }

        // the row on the tube for a step (the top inside row is 1, the bottom TubeRows)
        static int RowOf(int step)
        {
            float t = (Mathf.Clamp(step, BodyHeat.MinStep, BodyHeat.MaxStep) - BodyHeat.MinStep) / (float)(BodyHeat.MaxStep - BodyHeat.MinStep);
            return 1 + TubeRows - Mathf.Clamp(Mathf.RoundToInt(t * TubeRows), 1, TubeRows);
        }

        static string Signed(int v) => v > 0 ? "+" + v : v.ToString();

        static void Fill(Rect r, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
        }

        static void Text(Rect r, string s, GUIStyle st, Color c, float u)
        {
            float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), s, st);
            GUI.color = c;
            GUI.Label(r, s, st);
        }
    }
}
