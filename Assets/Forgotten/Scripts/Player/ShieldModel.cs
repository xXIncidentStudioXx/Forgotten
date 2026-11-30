using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Crude Shield (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose Right
    /// Mouse held to block, the blow's damage cut and the item worn, and a crude wooden shield). Three crude planks side by side (5, 6 and 5
    /// across, the middle one a pixel longer each end, the outer ones' corners nicked), two battens across the back, lashed to them with rope
    /// at each side, and two rope loops on the back for the forearm. Voxels two pixels a sixteenth (1/32 block), 16 across (x), 18 up (y), 3
    /// deep (z: 0 the loops, 1 the battens, 2 the planks' face), each its own pixel of its picture, as IngotMoldModel. Its middle across and
    /// up at x, y 0, its back (the loops) at z 0, its face toward +z. Strapped on the forearm (PlayerModel.HoldIn). Its picture baked from it
    /// (Claude's shield/shield.py draws the same voxels; the Player Movement page's shieldVoxels too).
    /// Made to look better 2026-11-11 21:12 (user: "A shield was added lets make it look better"): 5 deep now - 0 the loops, 1 the battens
    /// (three rows each), 2 - 3 the planks (two thick), 4 a turn of rope lashed across its face at each batten, wrapped round its sides and
    /// behind; each plank its own shade of old wood, rough-cut ends, a groove down the face between them, grain streaks, two knots, grime at
    /// its foot and its tops worn paler.
    /// Three sizes since 2026-11-12 (user: "Lets make 3 shield sizes current being madium" - chose trade-offs): the Small Crude Shield, 11 across
    /// and 12 up, two planks (5 and 6), two bands; the Crude Shield as it was (the medium); the Large Crude Shield, 22 across and 26 up, four
    /// planks (5, 6, 6, 5), three bands, its forearm loops on cleats of their own. Each built from its Spec the same way (the medium's voxels
    /// and colours exactly as before); Claude's shield3/shields.py draws the same and bakes the three pictures.
    /// </summary>
    public static class ShieldModel
    {
        const float Pixel = 1f / 32f;
        const int LZ = 5, Seed = 823;
        public static bool Is(ItemKind k) => k == ItemKind.CrudeShield || k == ItemKind.SmallCrudeShield || k == ItemKind.LargeCrudeShield;
        /// <summary>0 small, 1 medium (the Crude Shield), 2 large; -1 not a shield.</summary>
        public static int SizeOf(ItemKind k) => k == ItemKind.SmallCrudeShield ? 0 : k == ItemKind.CrudeShield ? 1 : k == ItemKind.LargeCrudeShield ? 2 : -1;

        sealed class Spec
        {
            public string name; public int LX, LY; public int[] planks, y0, y1, bands, loops; public int[,] knots; public string png;
            public Mesh mesh; public Texture2D tex, icon; public int[,,] grid; public int[] starts;
        }
        static readonly Spec[] Specs =
        {
            new Spec { name = "Small Crude Shield", LX = 11, LY = 12, planks = new[] { 5, 6 }, y0 = new[] { 1, 0 }, y1 = new[] { 10, 11 }, bands = new[] { 3, 8 }, loops = new[] { 3, 8 }, knots = new[,] { { 7, 6 } }, png = SmallPng },
            new Spec { name = "Crude Shield", LX = 16, LY = 18, planks = new[] { 5, 6, 5 }, y0 = new[] { 1, 0, 1 }, y1 = new[] { 16, 17, 15 }, bands = new[] { 4, 12 }, loops = new[] { 4, 12 }, knots = new[,] { { 7, 9 }, { 13, 15 } }, png = MediumPng },
            new Spec { name = "Large Crude Shield", LX = 22, LY = 26, planks = new[] { 5, 6, 6, 5 }, y0 = new[] { 1, 0, 0, 1 }, y1 = new[] { 24, 25, 24, 23 }, bands = new[] { 4, 13, 21 }, loops = new[] { 9, 17 }, knots = new[,] { { 7, 10 }, { 14, 19 }, { 19, 5 } }, png = LargePng },
        };
        static Spec Of(ItemKind k) => Specs[Mathf.Max(0, SizeOf(k))];
        /// <summary>Its size across and up, in blocks.</summary>
        public static Vector2 Size(ItemKind k) { var s = Of(k); return new Vector2(s.LX * Pixel, s.LY * Pixel); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var s in Specs)
            {
                if (Application.isPlaying) { if (s.mesh != null) Object.Destroy(s.mesh); if (s.tex != null) Object.Destroy(s.tex); if (s.icon != null) Object.Destroy(s.icon); }
                s.mesh = null; s.tex = null; s.icon = null; s.grid = null;
            }
        }

        static double Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)(a * 73856093) ^ (uint)(b * 19349663) ^ (uint)(Seed * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535.0;
            }
        }

        static int Plank(Spec s, int x) { int at = 0; for (int i = 0; i < s.planks.Length; i++) { at += s.planks[i]; if (x < at) return i; } return s.planks.Length - 1; }
        static int[] Starts(Spec s)
        {
            if (s.starts != null) return s.starts;
            var r = new int[s.planks.Length - 1]; int at = 0;
            for (int i = 0; i < r.Length; i++) { at += s.planks[i]; r[i] = at; }
            return s.starts = r;
        }
        static bool Groove(Spec s, int x) => System.Array.IndexOf(Starts(s), x) >= 0;   // (down the face between the planks)
        // a plank's bottom and top at column x: rough-cut, a voxel up or down; the outer edges' corners worn round
        static void Ends(Spec s, int x, out int y0, out int y1)
        {
            int pl = Plank(s, x);
            y0 = s.y0[pl]; y1 = s.y1[pl];
            if (Hash(x * 7 + 3, 41) > 0.66) y1--;
            if (Hash(x * 5 + 1, 17) > 0.75) y0++;
            if (x == 0 || x == s.LX - 1) { y0++; y1--; }
        }
        // 0 air, 1 plank, 2 batten (or a loop's cleat), 3 rope (the bands), 4 rope (the forearm's loops)
        static int[,,] Grid(Spec s)
        {
            if (s.grid != null) return s.grid;
            int LX = s.LX, LY = s.LY;
            var g = new int[LX, LY, LZ];
            for (int x = 0; x < LX; x++)
            {
                Ends(s, x, out int y0, out int y1);
                for (int y = y0; y <= y1; y++) { g[x, y, 2] = 1; if (!Groove(s, x)) g[x, y, 3] = 1; }
            }
            var batten = new bool[LY];
            foreach (int y in s.bands)
            {
                for (int x = 0; x < LX; x++) if (g[x, y, 2] != 0) g[x, y, 4] = 3;   // (across the face)
                for (int z = 1; z < 5; z++) { g[0, y, z] = 3; g[LX - 1, y, z] = 3; }   // (round its sides)
                g[1, y, 0] = 3; g[LX - 2, y, 0] = 3;   // (and round the battens behind)
                for (int d = -1; d <= 1; d++) batten[y + d] = true;   // (a batten three rows deep behind each band)
            }
            for (int y = 0; y < LY; y++) if (batten[y]) for (int x = 1; x < LX - 1; x++) g[x, y, 1] = 2;
            int lx0 = LX / 2 - 2, lx1 = lx0 + 3;
            foreach (int y in s.loops)
            {
                if (!batten[y]) for (int x = lx0 - 1; x <= lx1 + 1; x++) g[x, y, 1] = 2;   // (a cleat under the loop, off the battens)
                for (int x = lx0; x <= lx1; x++) g[x, y, 0] = 4;
            }
            return s.grid = g;
        }

        static readonly double[,] Shades = { { 0.52, 0.39, 0.25 }, { 0.46, 0.35, 0.23 }, { 0.56, 0.42, 0.27 }, { 0.49, 0.37, 0.24 } };
        static Color Colour(Spec s, int x, int y, int z, int k)
        {
            double r, gg, b;
            if (k == 3 || k == 4)
            {
                int st = (x + y + z) % 3;   // (the twist's stripes, slanting)
                double f = (st == 0 ? 1.0 : st == 1 ? 0.86 : 0.74) * (0.92 + 0.12 * Hash(x * 3 + z, y));
                r = 0.66 * f; gg = 0.55 * f; b = 0.35 * f;
            }
            else if (k == 2) { double f = 0.88 + 0.12 * Hash(x, y * 7 + 1); r = 0.42 * f; gg = 0.3 * f; b = 0.19 * f; }   // (a batten)
            else
            {
                int pl = Plank(s, x);
                // old, weathered wood - each plank its own shade, each column its own grain, the grain running up it
                r = Shades[pl, 0]; gg = Shades[pl, 1]; b = Shades[pl, 2];
                double f = (0.86 + 0.22 * Hash(x * 13 + pl, 7)) * (0.94 + 0.12 * Hash(x * 3 + pl, y / 3 + 11));
                for (int i = 0; i < s.knots.GetLength(0); i++)
                {
                    double dx = x - s.knots[i, 0], dy = (y - s.knots[i, 1]) * 0.8, d = System.Math.Sqrt(dx * dx + dy * dy);
                    if (d < 0.75) f *= 0.66; else if (d < 1.6) f *= 0.88;
                }
                Ends(s, x, out int y0, out int y1);
                if (y <= y0 + 1) f *= 0.78;   // (grime at its foot)
                if (y >= y1) f *= 1.1;   // (worn paler on top)
                if (z == 2 && Groove(s, x)) f *= 0.55;   // (the groove's floor)
                if (Groove(s, x + 1) && z == 3) f *= 0.82;   // (the edge into the groove)
                if (z < 3) f *= 0.85;   // (its sides and back, a shade darker)
                r *= f; gg *= f; b *= f;
            }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        /// <summary>The Crude Shield's (the medium's) mesh.</summary>
        public static Mesh Build() => Build(ItemKind.CrudeShield);
        /// <summary>Its mesh; shared - don't destroy it. Centred across and up, its back at z 0, its face toward +z.</summary>
        public static Mesh Build(ItemKind kind)
        {
            var s = Of(kind);
            if (s.mesh != null) return s.mesh;
            var g = Grid(s); int LX = s.LX, LY = s.LY;
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && g[x, y, z] != 0;
            float ox = LX * 0.5f, oy = LY * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (g[x, y, z] == 0) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = (y - oy) * Pixel, Y1 = (y + 1 - oy) * Pixel, Z0 = z * Pixel, Z1 = (z + 1) * Pixel;
                        if (!S(x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!S(x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!S(x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!S(x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!S(x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!S(x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = s.name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return s.mesh = m;
        }

        /// <summary>The Crude Shield's (the medium's) picture.</summary>
        public static Texture2D Texture() => Texture(ItemKind.CrudeShield);
        /// <summary>Its picture, for the mesh; shared.</summary>
        public static Texture2D Texture(ItemKind kind)
        {
            var s = Of(kind);
            if (s.tex != null) return s.tex;
            var g = Grid(s); int LX = s.LX, LY = s.LY;
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        px[(y * LZ + z) * LX + x] = g[x, y, z] != 0 ? Colour(s, x, y, z, g[x, y, z]) : Color.clear;
            var t = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = s.name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            return s.tex = t;
        }

        /// <summary>The Crude Shield's (the medium's) 64 x 64 picture.</summary>
        public static Texture2D Icon() => Icon(ItemKind.CrudeShield);
        /// <summary>Its 64 x 64 picture, baked from the model (shield3/shields.py); null if it won't load.</summary>
        public static Texture2D Icon(ItemKind kind)
        {
            var s = Of(kind);
            if (s.icon != null) return s.icon;
            return s.icon = ModelKit.LoadPng(s.name + " Icon", s.png);
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        // (the three baked 2026-11-12 from one look, the medium's redone with them - the same model)
        const string SmallPng = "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";
        const string MediumPng = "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";
        const string LargePng = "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";
    }
}
