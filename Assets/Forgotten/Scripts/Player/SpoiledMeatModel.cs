using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Spoiled Meat's model (2026-10-30 03:22, user: "lets add a spoiled meat item"; chose: rotten meat left long enough turns into it -
    /// CarriedHeat; eating it makes you sick; kept for rituals later; one shapeless lump whatever cut it was). Built as fat's lump is (FatModel):
    /// an outline seen from above, two pixels a sixteenth, every pixel a little column, its sides wherever the next is lower. A slumped lump
    /// 13 x 10 pixels, low (2 at its edge, rising in soft lumps to 4), its outline sagging out of shape. Grey-green gone off, bruised purple-brown
    /// in patches, pale mould, dark rotted spots, a wet glint, its slumped edge darker. Its picture (Icon) baked from these (Claude's
    /// spoiled/bake.py, saved as claude/spoiled/bake.py). The mesh in blocks, its underside on y = 0, centred.
    /// </summary>
    public static class SpoiledMeatModel
    {
        const float Pixel = 1f / 32f;
        const int W0 = 13, H0 = 10, Levels = 4, Seed = 411;
        static Mesh mesh; static Texture2D texture, icon; static int[,] mask;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; texture = null; icon = null; mask = null; }

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        // its sagging outline at (x, y) of its picture (W0 + 2 by H0 + 2): in it, and how far in from its edge
        static bool Inside(int x, int y, out float edge)
        {
            edge = 0f;
            float cx = (W0 + 1) * 0.5f, cy = (H0 + 1) * 0.5f;
            float dx = (x - cx) / (W0 * 0.5f), dy = (y - cy) / (H0 * 0.5f);
            float a = Mathf.Atan2(dy, dx);
            float rr = 1f - 0.25f * Noise(a * 3f + 5f, 0f, 401, 1f) - 0.1f * Noise(a * 6f, 1f, 403, 1f);
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            if (dist > rr) return false;
            edge = rr - dist;
            return true;
        }

        // each pixel's height (0: not in it): 2 at its edge, rising in soft lumps to 4
        static int[,] Mask()
        {
            if (mask != null) return mask;
            var m = new int[W0 + 2, H0 + 2];
            for (int y = 0; y < H0 + 2; y++)
                for (int x = 0; x < W0 + 2; x++)
                    if (Inside(x, y, out float edge)) m[x, y] = 2 + Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(edge * 5f, 1.2f) + 1.4f * Noise(x, y, 405, 3f)), 0, 2);
            return mask = m;
        }

        /// <summary>Its mesh, in blocks.</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            var mk = Mask();
            int W = mk.GetLength(0), H = mk.GetLength(1);
            float ox = W * 0.5f, oz = H * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float Ht(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? mk[x, y] * Pixel : 0f;
            float rows = H * (1 + Levels);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, int px, int py)
            {
                int at = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                var t = new Vector2((px + 0.5f) / W, (py + 0.5f) / rows);
                for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (mk[x, y] <= 0) continue;
                    float th = mk[x, y] * Pixel;
                    float x0 = (x - ox) * Pixel, x1 = (x + 1 - ox) * Pixel, z0 = (y - oz) * Pixel, z1 = (y + 1 - oz) * Pixel;
                    Quad(new Vector3(x0, th, z0), new Vector3(x1, th, z0), new Vector3(x1, th, z1), new Vector3(x0, th, z1), Vector3.up, x, y);
                    Quad(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.down, x, y);
                    float lH = Ht(x - 1, y), rH = Ht(x + 1, y), bH = Ht(x, y - 1), fH = Ht(x, y + 1);
                    for (int l = 0; l < mk[x, y] && l < Levels; l++)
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
            var m = new Mesh { name = "Spoiled Meat" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return mesh = m;
        }

        /// <summary>Its picture: on top, seen from above - grey-green gone off, bruised purple-brown in patches, pale mould, dark rotted spots, a
        /// wet glint, its slumped edge darker, each pixel a little lighter or darker; above that a row for each level up its sides, shaded darker
        /// toward its foot and grained. Outside it, clear.</summary>
        public static Texture2D Texture()
        {
            if (texture != null) return texture;
            var mk = Mask();
            int W = W0 + 2, H = H0 + 2;
            var px = new Color[W * H * (1 + Levels)];
            for (int k = 0; k < px.Length; k++) px[k] = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!Inside(x, y, out float edge)) continue;
                    float r = Hash(x, y, Seed);
                    var c = Color.Lerp(new Color(0.40f, 0.40f, 0.30f), new Color(0.31f, 0.30f, 0.24f), 0.2f + 0.5f * Noise(x, y, Seed, 2.5f));   // (grey-green, gone off)
                    c *= 0.92f + 0.04f * (mk[x, y] - 2);
                    if (Noise(x, y, Seed + 2, 4f) > 0.6f) c = Color.Lerp(c, new Color(0.34f, 0.24f, 0.25f), 0.5f);                  // (bruised)
                    if (Noise(x, y, Seed + 6, 2f) > 0.68f && r < 0.5f) c = Color.Lerp(c, new Color(0.62f, 0.66f, 0.55f), 0.6f);     // (pale mould)
                    if (r > 0.9f) c = Color.Lerp(c, new Color(0.16f, 0.17f, 0.12f), 0.7f);                                          // (dark rot)
                    else if (r < 0.03f) c = Color.Lerp(c, new Color(0.7f, 0.72f, 0.6f), 0.3f);                                      // (a wet glint)
                    if (edge < 0.12f) c = Color.Lerp(c, new Color(0.22f, 0.2f, 0.15f), 0.5f);                                       // (its slumped edge)
                    c *= 0.94f + 0.12f * Hash(x, y, Seed + 11);
                    c.a = 1f;
                    px[y * W + x] = c;
                    for (int l = 0; l < Levels; l++)
                    {
                        var sc = c * ((0.7f + 0.08f * l) * (0.9f + 0.2f * Hash(x, y, Seed + 31 + l * 7)));
                        sc.a = 1f;
                        px[(H * (1 + l) + y) * W + x] = sc;
                    }
                }
            var tex = new Texture2D(W, H * (1 + Levels), TextureFormat.RGBA32, false) { name = "Spoiled Meat", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return texture = tex;
        }

        /// <summary>Its one-slot picture (64 x 64), baked from the model; null if it won't load.</summary>
        public static Texture2D Icon()
        {
            if (icon != null) return icon;
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Spoiled Meat Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return icon = t;
            }
            catch { return null; }
        }

        // (Claude's spoiled/bake.py out.png - y:200 - the mask and picture above, ported, lit as stick2/render.py's)
        const string IconPng = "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";
    }
}
