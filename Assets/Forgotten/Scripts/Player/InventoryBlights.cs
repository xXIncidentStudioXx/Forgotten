using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The blights on the screen.
    ///
    /// - The heat blight (2026-11-24 00:36, user: "lets slid the temp up to the bottem right of screen and only have it pop up when the
    ///   invintory is oprn"; from 2026-11-03 01:57 it hung from the top middle, always): whichever temperature blight you have (Cool, Warm,
    ///   Freezing or Melting - a StepBlight; only ever one at a time) slides up from below the bottom of the screen into the bottom right
    ///   corner, only while the inventory is open. Its plate: the rune at the outer (right) end, the stage's name beside it in the rune's
    ///   colour. Its right point is 18 u from the right edge and its foot 20 u off the bottom (the hotbar's). It slides up in 0.3 s with a
    ///   little overshoot and back down in 0.35 s when the inventory closes; with it open, once you're Comfortable again it stays 1.2 s
    ///   (rune emptied, name dimmed) and slides down. Going straight from one to another it just changes in place.
    /// - Every other blight (Wet, and what comes) pops in from the right edge only while the inventory is open (since 03:01 they did
    ///   always): each its own small plate, its rune at the outer end and its stage's name beside it, stacked down from 40% of the
    ///   screen's height. Opening the inventory slides them in (0.3 s, a little overshoot), closing it slides them out (0.35 s); with it
    ///   open, a blight you're rid of stays 1.2 s and slides out.
    /// - Each rune's ring shows how much of it you have, in its own colour. A blight's rune doesn't pulse when low, as the stats' do.
    /// </summary>
    public partial class Inventory
    {
        // each right-edge pop-up: how far in it is (0 off the edge - 1 in), how long since you were rid of it, and the stage name last shown
        class BlightPop { public float inAmount, goneFor; public string name = ""; }
        readonly Dictionary<Blight, BlightPop> blightPops = new Dictionary<Blight, BlightPop>();
        readonly List<Blight> blightShown = new List<Blight>();
        float blightLastT = -1f;
        // the heat blight's pop-up: how far up (0 below the screen - 1 in the corner), how long since you had none, which, and its stage name
        float heatDown, heatGoneFor;
        Blight heatBlight;
        string heatName = "";
        /// <summary>Seconds a blight's pop-up stays after you're rid of it.</summary>
        const float BlightLinger = 1.2f;

        static float EaseIn(float t) => t >= 1f ? 1f : 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);   // (ease out, a little past)

        // (called from DrawTrackers; the runes' plate and sizes are passed so the pop-ups match them)
        void DrawBlights(Rect plate, float size, float pad, float gap, float u, float px)
        {
            var all = Blights.Instance;
            if (all == null) return;
            if (Event.current.type == EventType.Repaint)
            {
                float now = Time.unscaledTime, dt = blightLastT < 0f ? 0f : Mathf.Min(now - blightLastT, 0.1f);
                blightLastT = now;
                Blight heatNow = null;
                for (int i = 0; i < all.All.Count; i++)
                {
                    var b = all.All[i];
                    bool has = b.Stage > 0;
                    if (b is StepBlight) { if (has && heatNow == null) heatNow = b; continue; }
                    if (!blightPops.TryGetValue(b, out var pop)) { pop = new BlightPop(); blightPops[b] = pop; }
                    if (has) pop.name = b.StageName(b.Stage);
                    pop.goneFor = has ? 0f : pop.goneFor + dt;
                    bool want = IsOpen && (has || (pop.inAmount > 0f && pop.goneFor < BlightLinger));   // (only with the inventory open)
                    pop.inAmount = Mathf.MoveTowards(pop.inAmount, want ? 1f : 0f, dt / (want ? 0.3f : 0.35f));
                }
                if (heatNow != null) { heatBlight = heatNow; heatName = heatNow.StageName(heatNow.Stage); heatGoneFor = 0f; }
                else heatGoneFor += dt;
                bool hwant = IsOpen && (heatNow != null || (heatDown > 0f && heatGoneFor < BlightLinger));   // (only with the inventory open)
                heatDown = Mathf.MoveTowards(heatDown, hwant ? 1f : 0f, dt / (hwant ? 0.3f : 0.35f));
            }

            float h = size + pad * 2f;                                   // (as tall as the runes' plate)
            float e = Mathf.Round(h * 0.3f / px) * px;                   // (each plate's point, as FancyPlate draws it)
            float labelW = Mathf.Round(96f * u);
            float w = labelW + size + pad * 2f;
            float lw = Mathf.Max(1f, Mathf.Round(u));

            // ---- the heat blight, in the bottom right corner (with the inventory open)
            if (heatDown > 0.001f && heatBlight != null)
            {
                float rest = Screen.height - Mathf.Round(20f * u) - h;           // (its foot level with the hotbar's)
                float hidden = Screen.height + px * 4f + Mathf.Round(10f * u);   // (below the screen, its crest and shadow too)
                float cornerX = Screen.width - Mathf.Round(18f * u) - e - w;     // (its right point 18 u from the edge)
                var hp = new Rect(Mathf.Round(cornerX), Mathf.Round(Mathf.LerpUnclamped(hidden, rest, EaseIn(Mathf.Clamp01(heatDown)))), w, h);
                FancyPlate(hp, u, px);
                bool has = heatBlight.Stage > 0;
                var col = heatBlight.Colour;
                var r = new Rect(hp.xMax - pad - size, hp.y + pad, size, size);   // (its rune at the outer end)
                TrackerRune(r, has ? heatBlight.Amount : 0f, col, heatBlight.Sign, u, px, 0f, false);
                float lx = Mathf.Round(r.x - gap - lw);
                Fill(new Rect(lx, hp.y + pad * 3f, lw, hp.height - pad * 6f), new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(lx + lw, hp.y + pad * 3f, lw, hp.height - pad * 6f), new Color(Pale.r, Pale.g, Pale.b, 0.1f));
                BlightName(new Rect(hp.x + Mathf.Round(4f * u), hp.y, lx - hp.x - Mathf.Round(10f * u), hp.height), heatName, col, has, TextAnchor.MiddleRight, u);
            }

            // ---- the rest, at the right edge (with the inventory open)
            blightShown.Clear();
            for (int i = 0; i < all.All.Count; i++)
                if (!(all.All[i] is StepBlight) && blightPops.TryGetValue(all.All[i], out var pop) && pop.inAmount > 0.001f) blightShown.Add(all.All[i]);
            int n = blightShown.Count;
            if (n == 0) return;
            float margin = Mathf.Round(18f * u);
            float step = h + Mathf.Round(14f * u) + px * 4f;
            float stackTop = Mathf.Round(Screen.height * 0.4f - (n * step - (step - h)) * 0.5f);
            float inX = Screen.width - margin - e - w;                   // (in: its right point margin from the edge)
            float travel = w + e * 2f + margin + Mathf.Round(8f * u);    // (out: clear off the edge, shadow and all)
            for (int i = 0; i < n; i++)
            {
                var b = blightShown[i];
                var pop = blightPops[b];
                var bp = new Rect(Mathf.Round(inX + (1f - EaseIn(Mathf.Clamp01(pop.inAmount))) * travel), stackTop + i * step, w, h);
                FancyPlate(bp, u, px);
                var r = new Rect(bp.xMax - pad - size, bp.y + pad, size, size);   // (its rune at the outer end)
                bool has = b.Stage > 0;
                var col = b.Colour;
                TrackerRune(r, has ? b.Amount : 0f, col, b.Sign, u, px, 0f, false);
                float lx = Mathf.Round(r.x - gap - lw);
                Fill(new Rect(lx, bp.y + pad * 3f, lw, bp.height - pad * 6f), new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(lx + lw, bp.y + pad * 3f, lw, bp.height - pad * 6f), new Color(Pale.r, Pale.g, Pale.b, 0.1f));
                BlightName(new Rect(bp.x + Mathf.Round(4f * u), bp.y, lx - bp.x - Mathf.Round(10f * u), bp.height), pop.name, col, has, TextAnchor.MiddleRight, u);
            }
        }

        // a stage's name, cut in and lit in the rune's colour (dimmed once it's gone)
        void BlightName(Rect lr, string name, Color col, bool has, TextAnchor anchor, float u)
        {
            var st = Text(Mathf.RoundToInt(17f * u), anchor);   // (Text hands back one shared style - so fetched here, just before use)
            float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.Label(new Rect(lr.x + o, lr.y + o, lr.width, lr.height), name, st);
            var lit = Color.Lerp(col, new Color(Pale.r, Pale.g, Pale.b, 1f), 0.35f);
            GUI.color = has ? new Color(lit.r, lit.g, lit.b, 0.95f) : new Color(Pale.r, Pale.g, Pale.b, 0.3f);
            GUI.Label(lr, name, st);
            GUI.color = Color.white;
        }
    }
}
