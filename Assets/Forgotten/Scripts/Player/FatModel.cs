using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Fat's models (2026-10-29 21:35, user: "Lets add fat as an item"; chose a raw chunk, like the meat). Built as the meat slices are
    /// (MeatModel): an outline seen from above, two pixels a sixteenth, every pixel of it a little column, its sides wherever the next is
    /// lower. Raw Fat a lumpy waxy chunk - its outline a wobbled blob, its top rising and falling in lumps (3 to 6 pixels) - creamy white,
    /// threaded with pink where meat still clings, a waxy glint. Tallow (fat rendered at a campfire) a little round cake set in the bottom
    /// of a pot - near round, flat-topped, 4 pixels, its rim a pixel higher - smooth pale yellow, a darker crust at the rim. Its picture
    /// (Icon) baked from these (Claude's fatbake/bake.py). The mesh in blocks, its underside on y = 0, centred.
    /// </summary>
    public static class FatModel
    {
        const float Pixel = 1f / 32f;   // (two pixels a sixteenth)
        // its sizes (2026-10-30 01:48, user: "lets cut fat and tallow up into small medium and large"): raw 10 x 7, 14 x 10, 18 x 13; a cake of
        // tallow 8, 12, 16 across - small, medium, large (the medium as it was)
        static readonly int[] RawW = { 10, 14, 18 }, RawH = { 7, 10, 13 }, CakeD = { 8, 12, 16 };
        const int Levels = 6;   // (the picture's rows for its sides: a row of pixels a level up its edge, under its top - 2026-10-30 01:46)

        static readonly Mesh[] meshes = new Mesh[6];   // (raw small, medium, large, then tallow's)
        static readonly Texture2D[] textures = new Texture2D[6], icons = new Texture2D[6];
        static readonly int[][,] masks = new int[6][,];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { for (int i = 0; i < 6; i++) { meshes[i] = null; textures[i] = null; icons[i] = null; masks[i] = null; } }
        static int Idx(bool tallow, int size) => (tallow ? 3 : 0) + Mathf.Clamp(size, 0, 2);
        // its heights' foot: raw, a small lump a pixel lower (2 at its edge rising to 4; the others 3 to 6); a small cake a pixel lower too
        static int Base(bool tallow, int size) => size == 0 ? (tallow ? 3 : 2) : (tallow ? 4 : 3);

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        static void Size(bool tallow, int size, out int w, out int h) { size = Mathf.Clamp(size, 0, 2); if (tallow) { w = h = CakeD[size]; } else { w = RawW[size]; h = RawH[size]; } }

        // its outline at (x, y) of its picture (w + 2 by h + 2): in it, and how far in from its edge (of its own radius)
        static bool Inside(bool tallow, int size, int x, int y, out float edge)
        {
            edge = 0f;
            Size(tallow, size, out int w, out int h);
            float cx = (w + 1) * 0.5f, cy = (h + 1) * 0.5f;
            float dx = (x - cx) / (w * 0.5f), dy = (y - cy) / (h * 0.5f);
            float a = Mathf.Atan2(dy, dx), rr, dist;
            if (tallow) { rr = 1f - 0.04f * Noise(a * 3f, 0f, 211, 1f); dist = Mathf.Sqrt(dx * dx + dy * dy); }   // (a cake: near round)
            else
            {
                rr = 1f - 0.2f * Noise(a * 3f + 2f, 0f, 207, 1f) - 0.08f * Noise(a * 7f, 1f, 209, 1f);           // (a lumpy blob)
                dist = Mathf.Pow(Mathf.Pow(Mathf.Abs(dx), 2.2f) + Mathf.Pow(Mathf.Abs(dy), 2.2f), 1f / 2.2f);
            }
            if (dist > rr) return false;
            edge = rr - dist;
            return true;
        }

        // each pixel's height (0: not in it): raw, 3 at its edge rising in lumps to 6; tallow, 4 across, its rim a pixel higher
        static int[,] Mask(bool tallow, int size)
        {
            int i = Idx(tallow, size), b = Base(tallow, size);
            if (masks[i] != null) return masks[i];
            Size(tallow, size, out int w, out int h);
            var m = new int[w + 2, h + 2];
            for (int y = 0; y < h + 2; y++)
                for (int x = 0; x < w + 2; x++)
                {
                    if (!Inside(tallow, size, x, y, out float edge)) continue;
                    if (tallow) m[x, y] = edge < 0.16f ? b + 1 : b;
                    else m[x, y] = b + Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(edge * 6f, 1.6f) + 1.6f * Noise(x, y, 213, 3.5f)), 0, b);
                }
            return masks[i] = m;
        }

        /// <summary>Its mesh (raw fat, or tallow; small, medium or large), in blocks.</summary>
        public static Mesh Build(bool tallow, int size = 1)
        {
            int i = Idx(tallow, size);
            if (meshes[i] != null) return meshes[i];
            var mask = Mask(tallow, size);
            int W = mask.GetLength(0), H = mask.GetLength(1);
            float ox = W * 0.5f, oz = H * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float Ht(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? mask[x, y] * Pixel : 0f;
            float rows = H * (1 + Levels);   // (the picture: its top, then a row for each level of its sides)
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, int px, int py)
            {
                int at = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var t = new Vector2((px + 0.5f) / W, (py + 0.5f) / rows);   // (the face's own pixel)
                for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (mask[x, y] <= 0) continue;
                    float th = mask[x, y] * Pixel;
                    float x0 = (x - ox) * Pixel, x1 = (x + 1 - ox) * Pixel, z0 = (y - oz) * Pixel, z1 = (y + 1 - oz) * Pixel;
                    Quad(new Vector3(x0, th, z0), new Vector3(x1, th, z0), new Vector3(x1, th, z1), new Vector3(x0, th, z1), Vector3.up, x, y);
                    Quad(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.down, x, y);
                    // a side wherever the next pixel is lower, a pixel high for each level, each level its own row of the picture (2026-10-30
                    // 01:46: one flat colour the whole side till then)
                    float lH = Ht(x - 1, y), rH = Ht(x + 1, y), bH = Ht(x, y - 1), fH = Ht(x, y + 1);
                    for (int l = 0; l < mask[x, y] && l < Levels; l++)
                    {
                        float ya = l * Pixel, yb = (l + 1) * Pixel;
                        int row = H * (1 + l) + y;
                        if (lH <= ya) Quad(new Vector3(x0, ya, z0), new Vector3(x0, yb, z0), new Vector3(x0, yb, z1), new Vector3(x0, ya, z1), Vector3.left, x, row);
                        if (rH <= ya) Quad(new Vector3(x1, ya, z0), new Vector3(x1, ya, z1), new Vector3(x1, yb, z1), new Vector3(x1, yb, z0), Vector3.right, x, row);
                        if (bH <= ya) Quad(new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x0, yb, z0), Vector3.back, x, row);
                        if (fH <= ya) Quad(new Vector3(x0, ya, z1), new Vector3(x0, yb, z1), new Vector3(x1, yb, z1), new Vector3(x1, ya, z1), Vector3.forward, x, row);
                    }
                }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = (tallow ? "Tallow " : "Fat ") + size };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return meshes[i] = m;
        }

        /// <summary>Its picture (muted and grained as the other items since 2026-10-30 01:46, user: "lets make fat and tallow look better"): on top,
        /// seen from above (its outline's size + 2 each way) - raw, waxy cream clouded a little darker, its lumps the lighter the higher they
        /// stand, threaded with dull pink where meat clings, a waxy glint, its edge torn darker; tallow, pale yellow, faint rings where it set, a
        /// darker crust round its rim, a few specks - each pixel a little lighter or darker. Above that, a row for each level up its sides (Levels;
        /// level 0 at its foot, darkest): its top's colour there, shaded and grained. Outside it, clear.</summary>
        public static Texture2D Texture(bool tallow, int size = 1)
        {
            int i = Idx(tallow, size), b = Base(tallow, size);
            if (textures[i] != null) return textures[i];
            Size(tallow, size, out int w, out int h);
            var mask = Mask(tallow, size);
            int W = w + 2, H = h + 2, seed = tallow ? 231 : 221;
            var px = new Color[W * H * (1 + Levels)];
            for (int k = 0; k < px.Length; k++) px[k] = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!Inside(tallow, size, x, y, out float edge)) continue;
                    float r = Hash(x, y, seed);
                    Color c;
                    if (!tallow)
                    {
                        c = Color.Lerp(new Color(0.88f, 0.83f, 0.71f), new Color(0.76f, 0.7f, 0.58f), 0.15f + 0.5f * Noise(x, y, seed, 2.5f));
                        c *= 0.9f + 0.04f * (mask[x, y] - b);                                                                                        // (its lumps: the higher, the lighter)
                        float wv = Mathf.Sin(x * 0.6f - y * 0.5f + Noise(x, y, seed + 5, 4f) * 5f);
                        if (Mathf.Abs(wv) < 0.18f && Noise(x, y, seed + 3, 4f) > 0.55f) c = Color.Lerp(c, new Color(0.6f, 0.34f, 0.32f), 0.6f);   // (meat clinging)
                        if (r > 0.96f) c = Color.Lerp(c, new Color(0.97f, 0.95f, 0.9f), 0.35f);                                                     // (a waxy glint)
                        if (edge < 0.1f) c = Color.Lerp(c, new Color(0.5f, 0.44f, 0.37f), 0.55f);                                                   // (its torn edge)
                        c *= 0.94f + 0.12f * Hash(x, y, seed + 11);
                    }
                    else
                    {
                        c = Color.Lerp(new Color(0.86f, 0.79f, 0.57f), new Color(0.74f, 0.66f, 0.45f), 0.2f + 0.35f * Noise(x, y, seed, 3f));
                        if (edge >= 0.16f)
                        {
                            float d = Mathf.Sqrt((x - (w + 1) * 0.5f) * (x - (w + 1) * 0.5f) + (y - (h + 1) * 0.5f) * (y - (h + 1) * 0.5f)) / 2.2f + 0.3f * Noise(x, y, seed + 7, 3f);
                            if (d - Mathf.Floor(d) < 0.25f) c *= 0.93f;                                  // (faint rings, as it set)
                        }
                        else c = Color.Lerp(c, new Color(0.48f, 0.38f, 0.22f), 0.55f);                   // (a crust at its rim)
                        if (r > 0.96f) c = Color.Lerp(c, new Color(0.4f, 0.3f, 0.18f), 0.6f);            // (a speck)
                        c *= 0.94f + 0.12f * Hash(x, y, seed + 11);
                    }
                    c.a = 1f;
                    px[y * W + x] = c;
                    for (int l = 0; l < Levels; l++)   // (its sides: a row a level, its top's colour shaded darker toward its foot, grained)
                    {
                        var sc = c * ((0.7f + 0.06f * l) * (0.9f + 0.2f * Hash(x, y, seed + 31 + l * 7)));
                        sc.a = 1f;
                        px[(H * (1 + l) + y) * W + x] = sc;
                    }
                }
            var tex = new Texture2D(W, H * (1 + Levels), TextureFormat.RGBA32, false) { name = (tallow ? "Tallow " : "Fat ") + size, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return textures[i] = tex;
        }

        /// <summary>Its one-slot picture (64 x 64), baked from the model and its picture as every model item's is; null if it won't load.</summary>
        public static Texture2D Icon(bool tallow, int size = 1)
        {
            int i = Idx(tallow, size);
            if (icons[i] != null) return icons[i];
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = (tallow ? "Tallow" : "Fat") + " Icon " + size };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng[i]))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return icons[i] = t;
            }
            catch { return null; }
        }

        // (Claude's fatbake/bake.py raw|tallow <size> <out> y:200 - raw small, medium, large, then tallow's (sizes since 01:48) - the mask and picture above, ported, lit as stick2/render.py's: raw fat, tallow; re-baked
        // 2026-10-30 01:46 for the muted, grained pictures and the sides in rows)
        static readonly string[] IconPng =
        {
            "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"
        };
    }
}
