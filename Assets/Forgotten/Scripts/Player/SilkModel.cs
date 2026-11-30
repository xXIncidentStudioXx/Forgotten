using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Spider Silk's model (2026-11-07 21:18, user: "Lets look at spider sting and give it a model" - its silk, the string): a clump of silk
    /// wound on itself, of voxels two pixels a sixteenth as every small thing's - three lumps run together, low, flat and lumpy (Lumps; thinner since 21:24), the
    /// windings it was rolled up in showing as pale and grey bands round it on a slant. Just the clump since 21:23 (user: "Lets make it just a
    /// clump" - till then loose strands trailed off it across the ground and two lay wound over its top). A few dull flecks of dirt caught in
    /// it, its underside darker. Each voxel its own pixel of its picture (one pixel a voxel, x across, y x LZ + z up), as BagModel's. The mesh in blocks, its
    /// underside on y = 0, centred. Its picture (Icon) baked from it - Claude's silk/voxsilk.py draws the same voxels.
    /// </summary>
    public static class SilkModel
    {
        const float Pixel = 1f / 32f;
        const int LX = 20, LY = 7, LZ = 18, Seed = 613;
        // (the wad's lumps: centre x, y, z, half sizes x, y, z - in voxels)
        static readonly double[,] Lumps = { { 10.0, 1.4, 9.0, 5.2, 1.7, 4.4 }, { 6.5, 1.1, 7.0, 3.2, 1.3, 2.8 }, { 13.0, 1.2, 11.0, 3.0, 1.4, 3.0 } };   // (thinner since 21:24, user: "Lets make it thinner" - flatter: 2.6 / 2.0 / 2.2 high till then)
        // (loose strands: where each starts, then its steps across the ground - dx, dz - lying on y 0. None since 21:23, user: "Lets make it
        // just a clump" - three trailed off it till then)
        static readonly int[][] StrandStart = new int[0][];
        static readonly int[][] StrandSteps = new int[0][];
        // (strands wound over its top: x from, x to, z at the start, its slant - none since 21:23 either; two lay over it till then)
        static readonly double[,] Windings = new double[0, 4];

        static Mesh mesh; static Texture2D tex, icon; static int[,,] grid;
        /// <summary>Is this the silk (its model and picture are these)?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.SpiderSilk;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var o in new Object[] { mesh, tex, icon }) if (o != null && Application.isPlaying) Object.Destroy(o);
            mesh = null; tex = null; icon = null; grid = null;
        }

        static double Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(s * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535.0;
            }
        }

        // 0 air, 1 the wad, 2 a strand
        static int[,,] Grid()
        {
            if (grid != null) return grid;
            var g = new int[LX, LY, LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        for (int k = 0; k < Lumps.GetLength(0); k++)
                        {
                            double dx = (x + 0.5 - Lumps[k, 0]) / Lumps[k, 3], dy = (y + 0.5 - Lumps[k, 1]) / Lumps[k, 4], dz = (z + 0.5 - Lumps[k, 2]) / Lumps[k, 5];
                            if (dx * dx + dy * dy + dz * dz < 1.0 - 0.25 * Hash(x * 3 + z, y, Seed)) { g[x, y, z] = 1; break; }   // (lumpy: its edge bitten)
                        }
            for (int i = 0; i < StrandStart.Length; i++)
            {
                int x = StrandStart[i][0], y = StrandStart[i][1], z = StrandStart[i][2];
                var st = StrandSteps[i];
                for (int k = 0; k + 1 < st.Length; k += 2)
                {
                    int sx = st[k], sz = st[k + 1];
                    if (sx != 0 && sz != 0 && x + sx >= 0 && x + sx < LX && z >= 0 && z < LZ && g[x + sx, y, z] == 0) g[x + sx, y, z] = 2;   // (a kink: no gap at the corner)
                    x += sx; z += sz;
                    if (x >= 0 && x < LX && z >= 0 && z < LZ && g[x, y, z] == 0) g[x, y, z] = 2;
                }
            }
            for (int w = 0; w < Windings.GetLength(0); w++)
            {
                int x0 = (int)Windings[w, 0], x1 = (int)Windings[w, 1];
                for (int x = x0; x < x1; x++)
                {
                    int z = (int)System.Math.Round(Windings[w, 2] + (x - x0) * Windings[w, 3], System.MidpointRounding.ToEven);
                    if (z < 0 || z >= LZ) continue;
                    int top = -1;
                    for (int y = 0; y < LY; y++) if (g[x, y, z] != 0) top = y;
                    if (top >= 0 && top + 1 < LY) g[x, top + 1, z] = 2;
                }
            }
            return grid = g;
        }

        static Color Colour(int[,,] g, int x, int y, int z)
        {
            double r, gg, b;
            if (g[x, y, z] == 2)
            {
                double f = 0.94 + 0.1 * Hash(x, z, Seed + 3);   // (a loose strand: pale, a little sheen)
                r = 0.82 * f; gg = 0.81 * f; b = 0.77 * f;
            }
            else
            {
                // the windings as bands round it on a slant; darker on its underside; a few dull flecks of dirt caught in it
                double band = 0.5 + 0.5 * System.Math.Sin((x * 0.9 + z * 0.55 + y * 1.6) * 1.15);
                double f = 0.92 + 0.12 * Hash(x * 5 + z, y, Seed);
                r = (0.56 + 0.24 * band) * f; gg = (0.55 + 0.24 * band) * f; b = (0.51 + 0.22 * band) * f;
                if (y == 0) { r *= 0.82; gg *= 0.82; b *= 0.82; }
                if (Hash(x + 3 * z, y, Seed + 9) > 0.965) { r = 0.42; gg = 0.38; b = 0.32; }
            }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        /// <summary>Its mesh; shared - don't destroy it.</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            var g = Grid();
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && g[x, y, z] != 0;
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (g[x, y, z] == 0) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));   // (the voxel's own pixel)
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = y * Pixel, Y1 = (y + 1) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!S(x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!S(x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!S(x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!S(x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!S(x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!S(x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = "Spider Silk" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return mesh = m;
        }

        /// <summary>Its picture, for the mesh; shared.</summary>
        public static Texture2D Texture()
        {
            if (tex != null) return tex;
            var g = Grid();
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        px[(y * LZ + z) * LX + x] = g[x, y, z] != 0 ? Colour(g, x, y, z) : Color.clear;
            var t = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = "Spider Silk", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            return tex = t;
        }

        /// <summary>Its 64 x 64 picture, baked from the model (silk/voxsilk.py); null if it won't load.</summary>
        public static Texture2D Icon()
        {
            if (icon != null) return icon;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Spider Silk Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;
            return icon = t;
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        const string IconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAF1klEQVR4Xu2Yf0wcRRTHhzt+Ixxw3B0/gsVaSrBgQ6FUsfYPo7ZpYo2/SjAt2sbUPzQx0URjrY0hNmqMmtQmRtPUGP9osNWY+KOJP5K2RGogHIXWo0UkKZGD4w6Oo4VyB8eZN7Nvb+f2ENjdQ6PzSTY7O7e389533sy8GUIEAoFAIBAIBAKBQCAQCP5nJK2Gv1f7OiPYTkXl5lVpc7mYlvuiFn764euI0nkAns/+/K0sCPLV6c9VdatBQnoDHI81vrS0hIy4PSqfJvx+Vd2jj+9NiF3xMLShD985yDleWVNP27xxY1puO9dioeXpmRnOnmAwSJ9dfVfp/dDrbxpq22IkGxFmX55i4ese7OM+V1FRTp+7ui7K9daCfCbAEC+AzVbA3pEEWC10qfzxRx9ECgokwxXU129S2T809CfJyclW1U9OBlR1Y2Ne8tgTzbpsWy66GgEBsCEQYt2627h28/PzqOOxgBDjvgmu2pxspo7HkmghDBNgzZpSantRUSG9Kx0HIRBn+zm5XF3XQMuBqSm5bn5+Xi5npKfL5Z0P7dZl62Lo/ihGAQoQDi/QthYW2B0JhULEPXiFqyuvrqXPOAEiubkWMq2YOIEcSw69b922Q7fNSgz72HfffBF3HZ+dnVWJn5WVFbdDMjKiPY6Yzea47xolhG4BBvqd1PG2tgvUULvdRu/JybzhsBQWOuycM9elXi4ru5Wr93jGSG/HL1xdzd3b6HNPz2V6X7/+dnp/YPsjunzQnAkODlyMwGUy8Z+wWHLopQQcrKqqJAU2K1cPdXApgSiA93ftbuLqi4sL6aXk0mUXef+9I7oySE3qgeOxcens7lX1MGR/8YZAUpKJZGZmcJ+Ym5sjsWICU1PXSVZWJvduZ6eTDLtH5LoXX3pNkx80UuMOsCUYHmaNl5QUEbd7VH571DNGy5vrauS6dGkmByHAcWRm5iYtpqRETcCJE4QAx5HpaZY0uVzRSXRTzUZa5+zuWcrcv0WTcm3nztAI8HjYul1YaJedB4qlpRAEAtBZACe12N42m5k4yndRkC4nczIjPU12xuGw0wup3FCvyRdNfwJABBQgLS2V1gVDIU4A4ObsrCwI4PON0zvmC8i1a0OSmA65DlLohUh0tKEAtbUswmDYIPDunuYDK/ZnxX9QcuL4sYicwyuwWlm+jwIA/gk/12MI5AexQMhjiqwUYOs9d6neNZmSSHt7B63XIoCmOUCJ1+ujjyBEdvYttIxOpaayyEBgeQMgdHt62XKWn8eyRIfDJo91AJIhYMI/SbY/eB/3HRAIHEcaGtiuUwu6BUBg7MIFjgCXOtvl3+6o5XsOnUes1jyaAsNQCgajEfGb6wp5+qknOb8CgWjanJqaIv8GK4MWNOcBwP5nnlcNIZgXzv94hrPF1fUrqa7eoLLv4V07STgczf0BEKH/9z+o80pGRkbppSQUmiPtFzo0Ow/ojgAUofXkp1xu4Je2uY3N+2SbUYQtW+o4R3AX6BljwynWcSUz0kEKHpzoRbcASGPTPhoNsUK4pYSluLhIPhnCEyK7XX2WgGy8s4oWR0fZvAFLLdDd3csiRbEkNjbt1zyZa/7jUrS8+hyNiHvv38FtaJQbIQxpv3QuCBFQUc5yfMCcHO0fnFjHx9k5AgiwZ+/Kl71YEiYAcv7s96q02e+fVO3yIFNMi1k1aAR4vMQWs4dwua6Sg4daDLHdsCGwGJgsweoAjiPhcJgWlckMJlIgBE6CVquVeL0secIl10gSLgDS3z9Ai5g4YV6fm5sr1bOdYp90KJqSEl3iEokhYbQUp1o/iwQC0cNPZU+iAIDPF10FQACT2UwToiTJTPyfUeEPrIoAyPFPjtL5YCkB4FgtU9oCY0YIHHj2BcPtNfyDy+GtI4cja9eWSeOajW/YJWKqDCgFSITjyD8iANJ68kQEJzg2BJgYKMDLrxxOuH0Jb2A5HDv6Lh0aKMAbLW//K+wSCAQCgUAgEAgEAoFA8N/kL1TcICyHI6oJAAAAAElFTkSuQmCC";
    }
}
