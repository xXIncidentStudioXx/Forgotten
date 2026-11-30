using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Food going off, worked into its looks (2026-10-30 03:44, user: "lets bake spoiling/rotting in to a texture overlay for there models"): a stale or rotten copy of a texture - a food model's own sheet (its
    /// look on the ground and in the hand: DroppedItems) or its picture (the inventory: Inventory.DrawItem) - made once and kept. Stale: dulled toward a
    /// drying grey-yellow, a few grey-green patches, the odd darker speck. Rotten: grey-green and darker, bruised purple-brown in patches, pale
    /// mould, dark rotted spots - on its way to Spoiled Meat's lump (SpoiledMeatModel). Worked by texel; on a picture by blocks of its pixels about a
    /// model texel across (q), so its spots are the model's size. Rows counted from the bottom (as Unity's). Clear pixels left clear. A texture
    /// that can't be read comes back as it was. (Claude's rot/rot.py is the same, ported, for previews.) Frozen food frosted over the same way (Frost,
    /// 2026-11-06 - in place of the blue tint it had).
    /// </summary>
    public static class RotOverlay
    {
        static readonly Dictionary<(Texture, int), Texture2D> made = new Dictionary<(Texture, int), Texture2D>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { MadeCache.Clear(made); }

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        /// <summary>One texel gone off: stage 1 stale, 2 rotten (FoodState).</summary>
        public static Color Rot(Color c, int x, int y, int stage)
        {
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f, a = c.a;
            if (stage == 1)
            {
                c = Color.Lerp(c, new Color(g, g * 0.97f, g * 0.8f), 0.35f) * 0.93f;                                   // (dulled, drying)
                if (Noise(x, y, 701, 3f) > 0.7f) c = Color.Lerp(c, new Color(0.45f, 0.42f, 0.30f), 0.35f);            // (grey-green patches)
                if (Hash(x, y, 703) > 0.95f) c *= 0.8f;                                                                 // (a darker speck)
            }
            else if (stage >= 2)   // (no longer used for the look: Rotten, 17:10)
            {
                c = Color.Lerp(c, new Color(g * 0.78f, g * 0.86f, g * 0.62f), 0.6f) * 0.86f;                          // (grey-green, darker)
                if (Noise(x, y, 711, 3.5f) > 0.58f) c = Color.Lerp(c, new Color(0.34f, 0.24f, 0.25f), 0.45f);         // (bruised)
                if (Noise(x, y, 713, 2.5f) > 0.66f && Hash(x, y, 715) < 0.6f) c = Color.Lerp(c, new Color(0.62f, 0.66f, 0.55f), 0.55f);   // (pale mould)
                if (Hash(x, y, 717) > 0.92f) c = Color.Lerp(c, new Color(0.16f, 0.17f, 0.12f), 0.7f);                // (dark rot)
            }
            c.a = a;
            return c;
        }

        static float Smooth(float a, float b, float x) { if (x <= a) return 0f; if (x >= b) return 1f; float t = (x - a) / (b - a); return t * t * (3f - 2f * t); }

        // mould: a fuzzy round colony in about half the cells cs texels across, its edge ragged; how far inside one (0 outside, 1 at its middle)
        static float Mould(float x, float y, float cs, int s)
        {
            float best = 0f;
            int cx0 = Mathf.FloorToInt(x / cs), cy0 = Mathf.FloorToInt(y / cs);
            for (int cy = cy0 - 1; cy <= cy0 + 1; cy++)
                for (int cx = cx0 - 1; cx <= cx0 + 1; cx++)
                {
                    if (Hash(cx, cy, 731 + s) > 0.4f) continue;
                    float px = (cx + Hash(cx, cy, 733 + s)) * cs, py = (cy + Hash(cx, cy, 735 + s)) * cs, r = cs * (0.2f + Hash(cx, cy, 737 + s) * 0.22f);
                    float d = Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) / r;
                    best = Mathf.Max(best, 1f - d - (Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 739 + s) - 0.5f) * 0.5f);
                }
            return best;
        }

        /// <summary>
        /// One texel rotten (2026-10-30 17:10, user: "The rotten texture could use some work" - it was a flat grey-green wash, blotched in
        /// square blocks): x, y in the model's texels (fractions of one on a picture), edge true by a clear pixel, s the texture's own seed.
        /// Its own light and shade kept under every colour laid on. Gone grey-brown and dull, darker at its edges; big soft patches of decay - a
        /// bruised purple-brown rim round a wet olive-black core; fuzzy round colonies of pale grey-green mould, whitest in their middles;
        /// a wet glint, the odd fly-black speck. (Claude's items page rot.js is the same.)
        /// </summary>
        public static Color Rotten(Color c, float x, float y, bool edge, int s)
        {
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f, a = c.a, sh = 0.55f + 0.9f * g;
            c = Color.Lerp(c, new Color(g * 0.9f, g * 0.9f, g * 0.6f), 0.62f) * (edge ? 0.74f : 0.84f);
            float n = Noise(x, y, 711 + s, 4f) + (Noise(x, y, 719 + s, 1.6f) - 0.5f) * 0.3f;
            float rim = Smooth(0.5f, 0.57f, n) - Smooth(0.62f, 0.68f, n), core = Smooth(0.64f, 0.72f, n);
            c = Color.Lerp(c, new Color(0.42f * sh, 0.24f * sh, 0.27f * sh), 0.6f * rim);
            c = Color.Lerp(c, new Color(0.2f * sh, 0.22f * sh, 0.12f * sh), 0.8f * core);
            float m = Mould(x, y, 3.6f, s);
            if (m > 0f)
            {
                c = Color.Lerp(c, new Color(0.56f * sh, 0.64f * sh, 0.5f * sh), 0.85f);
                if (m > 0.5f) c = Color.Lerp(c, new Color(0.82f, 0.84f, 0.75f), 0.5f);
            }
            if (Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 741 + s) > 0.985f && core < 0.5f) c = Color.Lerp(c, new Color(0.8f, 0.82f, 0.66f), 0.4f);
            if (Hash(Mathf.FloorToInt(x), Mathf.FloorToInt(y), 717 + s) > 0.975f) c = Color.Lerp(c, new Color(0.09f, 0.09f, 0.06f), 0.7f);
            c.a = a;
            return c;
        }

        /// <summary>
        /// One texel frozen (2026-11-06 16:21, user: "Lets do an frozen texture like the spoil one" - it was a flat blue tint): x, y in the model's texels,
        /// rim 0..1 how near a clear pixel (1 at the very edge, 0.3 a texel in), s the texture's own seed. Its colour drained cold - greyed and
        /// pushed blue, its own light and shade kept; a thick white rime crusted along its edges, thinning inward; soft patches of hoar frost
        /// across it; fine frost speckle; the odd bright ice glint.
        /// </summary>
        public static Color Frost(Color c, float x, float y, float rim, int s)
        {
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f, a = c.a, sh = 0.6f + 0.7f * g;
            c = Color.Lerp(c, new Color(g * 0.82f + 0.04f, g * 0.94f + 0.07f, g * 1.08f + 0.13f), 0.22f);   // (drained cold)
            float hoar = Smooth(0.62f, 0.76f, Noise(x, y, 751 + s, 3f) + (Noise(x, y, 753 + s, 1.3f) - 0.5f) * 0.35f);
            c = Color.Lerp(c, new Color(0.78f * sh + 0.18f, 0.84f * sh + 0.17f, 0.9f * sh + 0.16f), 0.3f * hoar);   // (hoar frost patches)
            float crust = rim * (0.75f + 0.25f * Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 755 + s));
            c = Color.Lerp(c, new Color(0.88f, 0.92f, 0.97f), Mathf.Clamp01(crust) * 0.7f);   // (rime along its edges)
            if (Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 757 + s) > 0.9f) c = Color.Lerp(c, new Color(0.85f, 0.9f, 0.96f), 0.3f);   // (frost speckle)
            if (Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 759 + s) > 0.975f) c = Color.Lerp(c, new Color(0.97f, 0.99f, 1f), 0.8f);    // (an ice glint)
            c.a = a;
            return c;
        }

        // a steady seed from a texture's name, so each food's rot falls differently
        static int Seed(string name)
        {
            unchecked { uint h = 2166136261u; if (name != null) foreach (char ch in name) { h ^= ch; h *= 16777619u; } return (int)(h % 997u); }
        }

        /// <summary>The texture stale (1) or rotten (2) - and frozen over (Frost, 2026-11-06 16:21, user: "Lets do an frozen texture like the spoil one") -
        /// made once; itself if it's fresh and not frozen, null or can't be read.</summary>
        public static Texture2D For(Texture2D src, int stage, bool frozen)
        {
            if (!frozen) return For(src, stage);
            if (src == null) return src;
            var key = ((Texture)src, 10 + Mathf.Max(0, stage));
            if (made.TryGetValue(key, out var have)) return have != null ? have : src;
            var under = For(src, stage);   // (gone off first, as it was when it froze)
            Texture2D t = null;
            try
            {
                if (under != null && under.isReadable)
                {
                    int w = under.width, h = under.height;
                    float qf = w >= 27 ? w / 18f : 1f;   // (a picture: its pixels in the model's texels)
                    int b = Mathf.Max(1, Mathf.RoundToInt(qf * 0.5f)), e1 = Mathf.Max(1, Mathf.RoundToInt(qf)), seed = Seed(src.name);
                    var was = under.GetPixels(); var px = (Color[])was.Clone();
                    bool Clear(int xx, int yy) => xx < 0 || xx >= w || yy < 0 || yy >= h || was[yy * w + xx].a <= 0.01f;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = y * w + x;
                            if (was[i].a <= 0.01f) continue;
                            // how near a clear pixel: 1 within half a texel of the edge, 0.3 within a texel
                            float rim = Clear(x + b, y) || Clear(x - b, y) || Clear(x, y + b) || Clear(x, y - b) ? 1f
                                : Clear(x + e1, y) || Clear(x - e1, y) || Clear(x, y + e1) || Clear(x, y - e1) ? 0.3f : 0f;
                            float bx = (x / b + 0.5f) * b, by = (y / b + 0.5f) * b;
                            px[i] = Frost(was[i], bx / qf, by / qf, rim, seed);
                        }
                    t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + " (Frozen)", filterMode = src.filterMode, wrapMode = src.wrapMode };
                    t.SetPixels(px); t.Apply();
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't make {src.name} frozen: {e.Message}"); t = null; }
            MadeCache.Trim(made, k => k.Item1 == null);
            made[key] = t;
            return t != null ? t : src;
        }

        // ---- hot metal glowing (2026-11-21 21:52, user: "Lets make a hot/molten overlay for metels like how we do frozen/stale for meats and have it
        // slowly fade away as it cools down"): heat 1 - 9 (FoodState.HeatLevel - its steps over Warm; 9 as hot as it gets, molten in the furnace),
        // a dull red blush at the first, through cherry and orange to a yellow-white; patchy, cooler and hotter patches; its own light and shade
        // kept under it; the odd white-hot spark when it's very hot. As it cools a step every FoodState.TempStepEvery it fades a level, gone at
        // Warm. (Claude's hot/hot.py is the same, for previews.)
        static readonly float[] HotAt = { 0f, 0.3f, 0.55f, 0.78f, 1f };
        static readonly Color[] HotCol = { new Color(0.30f, 0.03f, 0.01f), new Color(0.62f, 0.08f, 0.02f), new Color(0.92f, 0.26f, 0.04f), new Color(1f, 0.55f, 0.12f), new Color(1f, 0.88f, 0.55f) };
        static Color HotRamp(float t)
        {
            t = Mathf.Clamp01(t);
            for (int i = 1; i < HotAt.Length; i++)
                if (t <= HotAt[i]) return Color.Lerp(HotCol[i - 1], HotCol[i], (t - HotAt[i - 1]) / (HotAt[i] - HotAt[i - 1]));
            return HotCol[HotCol.Length - 1];
        }
        /// <summary>One texel hot: x, y in the model's texels (fractions of one on a picture), heat 1 - 9, s the texture's own seed.</summary>
        public static Color Hot(Color c, float x, float y, float heat, int s)   // (heat a float since 2026-11-22: smooth between levels)
        {
            float h = Mathf.Clamp(heat, 0f, 9f) / 9f, a0 = c.a;
            float g = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            float patch = Noise(x, y, 771 + s, 3f) + (Noise(x, y, 773 + s, 1.2f) - 0.5f) * 0.4f;
            Color glow = HotRamp(h * (0.82f + 0.36f * patch)) * (0.7f + 0.6f * Mathf.Min(1f, g * 2.2f));   // (cooler and hotter patches; its own light and shade under it)
            float a = Mathf.Min(1f, 0.12f + 0.8f * Mathf.Pow(h, 0.8f));                                     // (barely a blush just off Warm; all glow as hot as it gets)
            c = Color.Lerp(c, glow, a);
            if (heat >= 6 && Hash(Mathf.FloorToInt(x * 2f), Mathf.FloorToInt(y * 2f), 777 + s) > 0.985f) c = Color.Lerp(c, new Color(1f, 0.95f, 0.75f), 0.4f);   // (a spark of white-hot)
            c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = a0;
            return c;
        }
        /// <summary>The texture glowing hot (heat 1 - 9), made once; itself if heat is 0, it's null or can't be read.</summary>
        public static Texture2D HotFor(Texture2D src, int heat) => HotEighths(src, heat * 8);
        /// <summary>The texture glowing hot, its heat in eighths of a level (1 - 72: FoodState.GlowStep - smooth between levels, 2026-11-22), made once.</summary>
        public static Texture2D HotEighths(Texture2D src, int eighths)
        {
            if (src == null || eighths <= 0) return src;
            eighths = Mathf.Min(eighths, 72);
            float heat = eighths / 8f;
            var key = ((Texture)src, 100 + eighths);
            if (made.TryGetValue(key, out var have)) return have != null ? have : src;
            Texture2D t = null;
            try
            {
                if (src.isReadable)
                {
                    int w = src.width, h = src.height;
                    float qf = w >= 27 ? w / 18f : 1f;   // (a picture: its pixels in the model's texels)
                    int b = Mathf.Max(1, Mathf.RoundToInt(qf * 0.5f)), seed = Seed(src.name);
                    var px = src.GetPixels();
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                        {
                            int i = y * w + x;
                            if (px[i].a <= 0.01f) continue;
                            float bx = (x / b + 0.5f) * b, by = (y / b + 0.5f) * b;
                            px[i] = Hot(px[i], bx / qf, by / qf, heat, seed);
                        }
                    t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + " (Hot " + eighths + "/8)", filterMode = src.filterMode, wrapMode = src.wrapMode };
                    t.SetPixels(px); t.Apply();
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't make {src.name} hot: {e.Message}"); t = null; }
            MadeCache.Trim(made, k => k.Item1 == null);
            made[key] = t;
            return t != null ? t : src;
        }

        /// <summary>The texture stale (1) or rotten (2), made once; itself if it's fresh, null or can't be read.</summary>
        public static Texture2D For(Texture2D src, int stage)
        {
            if (src == null || stage <= 0) return src;
            var key = ((Texture)src, stage);
            if (made.TryGetValue(key, out var have)) return have != null ? have : src;
            Texture2D t = null;
            try
            {
                if (src.isReadable)
                {
                    int w = src.width, h = src.height, q = Mathf.Max(1, Mathf.RoundToInt(w / 18f));   // (a picture: blocks of pixels about a model texel across)
                    var px = src.GetPixels();
                    if (stage == 1)
                    {
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                int i = y * w + x;
                                if (px[i].a <= 0.01f) continue;
                                px[i] = Rot(px[i], x / q, y / q, stage);
                            }
                    }
                    else
                    {
                        // rotten (17:10): worked in the model's texels - a picture's pixels in blocks half a texel across, so its spots are
                        // pixel-sharp - and darker where it meets a clear pixel
                        float qf = w >= 27 ? w / 18f : 1f;
                        int b = Mathf.Max(1, Mathf.RoundToInt(qf * 0.5f)), e1 = Mathf.Max(1, Mathf.RoundToInt(qf)), seed = Seed(src.name);
                        var was = (Color[])px.Clone();
                        bool Clear(int xx, int yy) => xx >= 0 && xx < w && yy >= 0 && yy < h && was[yy * w + xx].a <= 0.01f;
                        for (int y = 0; y < h; y++)
                            for (int x = 0; x < w; x++)
                            {
                                int i = y * w + x;
                                if (was[i].a <= 0.01f) continue;
                                bool edge = Clear(x + e1, y) || Clear(x - e1, y) || Clear(x, y + e1) || Clear(x, y - e1);
                                float bx = (x / b + 0.5f) * b, by = (y / b + 0.5f) * b;
                                px[i] = Rotten(was[i], bx / qf, by / qf, edge, seed);
                            }
                    }
                    t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + (stage == 1 ? " (Stale)" : " (Rotten)"), filterMode = src.filterMode, wrapMode = src.wrapMode };
                    t.SetPixels(px); t.Apply();
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't make {src.name} go off: {e.Message}"); t = null; }
            MadeCache.Trim(made, k => k.Item1 == null);
            made[key] = t;
            return t != null ? t : src;
        }
    }
}
