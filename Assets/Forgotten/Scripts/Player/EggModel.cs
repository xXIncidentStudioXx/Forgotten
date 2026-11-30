using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The egg's models (2026-11-03 16:29, user: "lets give the egg a model"), two pixels a sixteenth as every small thing's:
    ///   - a raw Egg: a little boxy egg standing up, 12 pixels tall, of stepped boxes (BuildRaw; 16:40, user: "mor boxy for the egg" - a
    ///     rounded egg of voxels till then; standing since 16:47, user: "lets have the egg sit up right" - it lay on its side): on a 6 x 6
    ///     foot 2 high (its fuller end), its middle 8 x 8 x 5 high, a 6 x 6 step 3 high, a 4 x 4 tip 2 high - its shell a smooth warm
    ///     brown-cream with a few dark speckles and pale flecks, each voxel its own pixel of its picture (TextureRaw: one pixel a voxel, x
    ///     across, y x 8 + z up);
    ///     (the Cooked Egg is out of the game for now - 16:47, user: "get riid of the cooked egg for now" - eggs don't cook; its fried model
    ///     below is kept, and still shows any one kept from before)
    ///   - a Cooked Egg: fried flat (BuildFried) - its set white a wobbled blob 14 x 12, a pixel high, browned crisp round its edge and in
    ///     bubbles, the yolk off its middle standing up 2 and 3 pixels, set orange-yellow with a glint - built as the cuts of meat are, every
    ///     pixel a little column, its sides wherever the next is lower, a row of its picture a level up its sides (TextureFried).
    /// Its pictures (Icon) baked from these (Claude's egg/voxegg.py and egg/bake.py). The meshes in blocks, their undersides on y = 0, centred.
    /// </summary>
    public static class EggModel
    {
        const float Pixel = 1f / 32f;
        // the raw egg's voxel box; the fried egg's outline and its levels
        const int LX = 8, LY = 12, LZ = 8, RawSeed = 421;
        // (its boxes, in pixels: x0, x1, y0, y1, z0, z1 - the foot, the middle, the step, the tip)
        static readonly int[,] RawBoxes = { { 0, 8, 2, 7, 0, 8 }, { 1, 7, 0, 2, 1, 7 }, { 1, 7, 7, 10, 1, 7 }, { 2, 6, 10, 12, 2, 6 } };
        const int FW = 14, FH = 12, FLevels = 3, FriedSeed = 431;
        static Mesh rawMesh, friedMesh; static Texture2D rawTex, friedTex, rawIcon, friedIcon; static int[,] friedMask; static bool[,,] occ;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // (destroyed, not just forgotten: with the editor's domain reload off they'd outlive the play - 2026-11-04)
            foreach (var o in new Object[] { rawMesh, friedMesh, rawTex, friedTex, rawIcon, friedIcon }) if (o != null && Application.isPlaying) Object.Destroy(o);
            rawMesh = friedMesh = null; rawTex = friedTex = rawIcon = friedIcon = null; friedMask = null; occ = null;
        }

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        /// <summary>Its mesh: the raw egg or the fried one.</summary>
        public static Mesh Build(bool cooked) => cooked ? BuildFried() : BuildRaw();
        /// <summary>Its picture, for the mesh.</summary>
        public static Texture2D Texture(bool cooked) => cooked ? TextureFried() : TextureRaw();

        // ---- the raw egg: voxels
        static bool[,,] Occ()
        {
            if (occ != null) return occ;
            var o = new bool[LX, LY, LZ];
            for (int b = 0; b < RawBoxes.GetLength(0); b++)
                for (int x = RawBoxes[b, 0]; x < RawBoxes[b, 1]; x++)
                    for (int y = RawBoxes[b, 2]; y < RawBoxes[b, 3]; y++)
                        for (int z = RawBoxes[b, 4]; z < RawBoxes[b, 5]; z++)
                            o[x, y, z] = true;
            return occ = o;
        }
        static bool Solid(bool[,,] o, int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && o[x, y, z];

        static Mesh BuildRaw()
        {
            if (rawMesh != null) return rawMesh;
            var o = Occ();
            int y0 = LY;
            for (int x = 0; x < LX; x++) for (int y = 0; y < LY; y++) for (int z = 0; z < LZ; z++) if (o[x, y, z] && y < y0) y0 = y;
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (!o[x, y, z]) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));   // (the voxel's own pixel)
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = (y - y0) * Pixel, Y1 = (y + 1 - y0) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!Solid(o, x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!Solid(o, x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!Solid(o, x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!Solid(o, x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!Solid(o, x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!Solid(o, x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            return rawMesh = Finish("Egg", v, n, uv, tris);
        }

        static Texture2D TextureRaw()
        {
            if (rawTex != null) return rawTex;
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        float r = Hash(x * 31 + z, y, RawSeed);
                        var c = new Color(0.81f, 0.72f, 0.59f) * (0.98f + 0.04f * Hash(x, y * 17 + z, RawSeed + 11));   // (the shell, a smooth warm brown-cream)
                        if (r > 0.93f) c = Color.Lerp(c, new Color(0.52f, 0.42f, 0.31f), 0.45f);                          // (speckles)
                        else if (r < 0.04f) c = Color.Lerp(c, new Color(0.92f, 0.88f, 0.80f), 0.3f);                      // (pale flecks)
                        c.a = 1f;
                        px[(y * LZ + z) * LX + x] = c;
                    }
            int R = LY * LZ;   // (each voxel its own pixel: row y x 8 + z, from the bottom as the mesh's v)
            var tex = new Texture2D(LX, R, TextureFormat.RGBA32, false) { name = "Egg", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return rawTex = tex;
        }

        // ---- the fried egg: columns
        static bool FriedInside(int x, int y, out float edge)
        {
            edge = 0f;
            float cx = (FW + 1) * 0.5f, cy = (FH + 1) * 0.5f;
            float dx = (x - cx) / (FW * 0.5f), dy = (y - cy) / (FH * 0.5f);
            float a = Mathf.Atan2(dy, dx);
            float rr = 1f - 0.18f * Noise(a * 3f + 5f, 0f, FriedSeed - 10, 1f) - 0.08f * Noise(a * 7f, 1f, FriedSeed - 8, 1f);
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            if (dist > rr) return false;
            edge = rr - dist;
            return true;
        }
        // how far a pixel is from the yolk's middle (a little off the white's)
        static float Yolk(int x, int y)
        {
            float yx = (FW + 1) * 0.5f - 1f, yy = (FH + 1) * 0.5f - 0.5f;
            float dx = x - yx, dy = (y - yy) * 1.1f;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
        static int[,] FriedMask()
        {
            if (friedMask != null) return friedMask;
            var m = new int[FW + 2, FH + 2];
            for (int y = 0; y < FH + 2; y++)
                for (int x = 0; x < FW + 2; x++)
                    if (FriedInside(x, y, out _)) { float d = Yolk(x, y); m[x, y] = d < 1.5f ? 3 : d < 2.7f ? 2 : 1; }
            return friedMask = m;
        }

        static Mesh BuildFried()
        {
            if (friedMesh != null) return friedMesh;
            var mk = FriedMask();
            int W = mk.GetLength(0), H = mk.GetLength(1);
            float ox = W * 0.5f, oz = H * 0.5f, rows = H * (1 + FLevels);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float Ht(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? mk[x, y] * Pixel : 0f;
            Vector2 T(int px, int py) => new Vector2((px + 0.5f) / W, (py + 0.5f) / rows);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (mk[x, y] <= 0) continue;
                    float th = mk[x, y] * Pixel;
                    float x0 = (x - ox) * Pixel, x1 = (x + 1 - ox) * Pixel, z0 = (y - oz) * Pixel, z1 = (y + 1 - oz) * Pixel;
                    Quad(v, n, uv, tris, new Vector3(x0, th, z0), new Vector3(x1, th, z0), new Vector3(x1, th, z1), new Vector3(x0, th, z1), Vector3.up, T(x, y));
                    Quad(v, n, uv, tris, new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.down, T(x, y));
                    float lH = Ht(x - 1, y), rH = Ht(x + 1, y), bH = Ht(x, y - 1), fH = Ht(x, y + 1);
                    for (int l = 0; l < mk[x, y] && l < FLevels; l++)
                    {
                        float ya = l * Pixel, yb = (l + 1) * Pixel;
                        var t = T(x, H * (1 + l) + y);
                        if (lH <= ya) Quad(v, n, uv, tris, new Vector3(x0, ya, z0), new Vector3(x0, yb, z0), new Vector3(x0, yb, z1), new Vector3(x0, ya, z1), Vector3.left, t);
                        if (rH <= ya) Quad(v, n, uv, tris, new Vector3(x1, ya, z0), new Vector3(x1, ya, z1), new Vector3(x1, yb, z1), new Vector3(x1, yb, z0), Vector3.right, t);
                        if (bH <= ya) Quad(v, n, uv, tris, new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x0, yb, z0), Vector3.back, t);
                        if (fH <= ya) Quad(v, n, uv, tris, new Vector3(x0, ya, z1), new Vector3(x0, yb, z1), new Vector3(x1, yb, z1), new Vector3(x1, ya, z1), Vector3.forward, t);
                    }
                }
            return friedMesh = Finish("Cooked Egg", v, n, uv, tris);
        }

        static Texture2D TextureFried()
        {
            if (friedTex != null) return friedTex;
            int W = FW + 2, H = FH + 2;
            var px = new Color[W * H * (1 + FLevels)];
            for (int k = 0; k < px.Length; k++) px[k] = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!FriedInside(x, y, out float edge)) continue;
                    float r = Hash(x, y, FriedSeed), d = Yolk(x, y);
                    Color c;
                    if (d < 2.7f)
                    {
                        c = Color.Lerp(new Color(0.86f, 0.60f, 0.20f), new Color(0.74f, 0.48f, 0.14f), 0.2f + 0.6f * Noise(x, y, FriedSeed, 2f));   // (the yolk, set)
                        if (d > 2.1f) c = Color.Lerp(c, new Color(0.80f, 0.72f, 0.52f), 0.35f);                                                        // (its edge running into the white)
                        if (r > 0.88f && d < 1.6f) c = Color.Lerp(c, new Color(0.95f, 0.80f, 0.45f), 0.5f);                                            // (a glint)
                    }
                    else
                    {
                        c = Color.Lerp(new Color(0.82f, 0.79f, 0.72f), new Color(0.74f, 0.71f, 0.63f), 0.2f + 0.5f * Noise(x, y, FriedSeed + 3, 2.5f)); // (the white, set)
                        if (Noise(x, y, FriedSeed + 5, 2f) > 0.66f) c = Color.Lerp(c, new Color(0.70f, 0.60f, 0.44f), 0.35f);                          // (browned bubbles)
                        if (edge < 0.14f) c = Color.Lerp(c, new Color(0.58f, 0.42f, 0.24f), 0.65f);                                                   // (its crisp browned edge)
                    }
                    c *= 0.95f + 0.1f * Hash(x, y, FriedSeed + 11);
                    c.a = 1f;
                    px[y * W + x] = c;
                    for (int l = 0; l < FLevels; l++)
                    {
                        var sc = c * ((0.74f + 0.05f * l) * (0.92f + 0.16f * Hash(x, y, FriedSeed + 31 + l * 7)));
                        sc.a = 1f;
                        px[(H * (1 + l) + y) * W + x] = sc;
                    }
                }
            var tex = new Texture2D(W, H * (1 + FLevels), TextureFormat.RGBA32, false) { name = "Cooked Egg", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return friedTex = tex;
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }
        static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        /// <summary>Its one-slot picture (64 x 64), baked from the model; null if it won't load.</summary>
        public static Texture2D Icon(bool cooked)
        {
            var have = cooked ? friedIcon : rawIcon;
            if (have != null) return have;
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = cooked ? "Cooked Egg Icon" : "Egg Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(cooked ? FriedPng : RawPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                if (cooked) friedIcon = t; else rawIcon = t;
                return t;
            }
            catch { return null; }
        }

        // (Claude's egg/voxegg.py out.png y:200, and egg/bake.py cooked out.png y:200 - the shapes and pictures above, ported, lit as stick2/render.py's)
        const string RawPng = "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";
        const string FriedPng = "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";
    }
}
