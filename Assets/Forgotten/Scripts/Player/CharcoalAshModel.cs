using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Charcoal's and Ash's models (2026-11-08 15:46, user: "Lets make model for them" - the charcoal and ash of 15:02): voxels two pixels a
    /// sixteenth, as every small thing's, each voxel its own pixel of its picture (one pixel a voxel, x across, y x LZ + z up), as SilkModel's.
    /// Charcoal, in three sizes (since 16:06): one charred chunk of split wood, bigger with each size (since 16:13 - one, two and three
    /// chunks till then; Chunks) - near black, cracked along the grain (notched into their tops and sides) and checked across it, a dull blue-grey sheen here and there beside the cracks, their ends' rings showing faintly, their edges broken.
    /// Ash: a low round heap of dark grey ash (darker since 16:03), its edge ragged, specked darker, a few black cinders in it. Each mesh in blocks, its underside on
    /// y = 0, centred. Their pictures (FurnaceItems.Icon) baked from them - Claude's ashmodel/vox.py draws the same voxels.
    /// </summary>
    public static class CharcoalAshModel
    {
        const float Pixel = 1f / 32f;
        // charcoal: its chunks - x0, x1, y0, y1, z0, z1 (voxels, ends exclusive) and which way its grain runs (0 along x, 1 along z). In three
        // sizes since 16:06 (user: "Go back for charcoal lets make it come in small medium and large sizes" - back to these broken, notched
        // chunks; 16:03 - 16:06 it was one rock-like lump): each its own chunk; each grid cropped to what's in it
        // (one chunk a size since 16:13, user: "Lets make the models for charcoal small medium large" - chose one chunk each, bigger with each
        // size, like the rocks: small 7 x 4 x 5 voxels, medium 11 x 6 x 8, large 15 x 8 x 11 - Chunks[size]. 16:06 - 16:13 a small was one of
        // the heap's chunks, a medium two, a large all three: { 1, 13, 0, 6, 2, 9, 0 }, { 10, 21, 0, 5, 9, 17, 1 }, { 5, 16, 5, 10, 6, 12, 0 })
        const int CLX = 17, CLY = 9, CLZ = 13, CSeed = 701;
        static readonly int[,] Chunks = { { 1, 8, 0, 4, 1, 6, 0 }, { 1, 12, 0, 6, 1, 9, 0 }, { 1, 16, 0, 8, 1, 12, 0 } };
        // ash: its heap
        const int ALX = 18, ALY = 7, ALZ = 18, ASeed = 733;

        static readonly Mesh[] charcoalMesh = new Mesh[3]; static Mesh ashMesh; static readonly Texture2D[] charcoalTex = new Texture2D[3]; static Texture2D ashTex;
        static readonly int[][,,] charcoalGrid = new int[3][,,]; static int[,,] ashGrid;
        /// <summary>Is this charcoal or ash (their models are these)?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.Charcoal || k == ItemKind.Ash;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < 3; i++)
            {
                if (charcoalMesh[i] != null && Application.isPlaying) Object.Destroy(charcoalMesh[i]);
                if (charcoalTex[i] != null && Application.isPlaying) Object.Destroy(charcoalTex[i]);
                charcoalMesh[i] = null; charcoalTex[i] = null; charcoalGrid[i] = null;
            }
            foreach (var o in new Object[] { ashMesh, ashTex }) if (o != null && Application.isPlaying) Object.Destroy(o);
            ashMesh = null; ashTex = null; ashGrid = null;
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

        // 0 air, else 1 + the chunk's number - the whole grid, before cropping
        static int[,,] CharcoalFull(int size)
        {
            var g = new int[CLX, CLY, CLZ];
            for (int i = size; i == size; i++)   // (its own chunk)
            {
                int x0 = Chunks[i, 0], x1 = Chunks[i, 1], y0 = Chunks[i, 2], y1 = Chunks[i, 3], z0 = Chunks[i, 4], z1 = Chunks[i, 5], d = Chunks[i, 6];
                for (int x = x0; x < x1; x++)
                    for (int y = y0; y < y1; y++)
                        for (int z = z0; z < z1; z++)
                        {
                            int edges = (x == x0 || x == x1 - 1 ? 1 : 0) + (y == y1 - 1 ? 1 : 0) + (z == z0 || z == z1 - 1 ? 1 : 0);
                            if (edges >= 2 && Hash(x * 7 + z, y, CSeed + i) < 0.55) continue;   // (its edges and corners broken off)
                            int a = d == 0 ? z - z0 : x - x0;   // (across the grain)
                            bool skin = y == y1 - 1 || x == x0 || x == x1 - 1 || z == z0 || z == z1 - 1;
                            if (a % 3 == 1 && skin && Hash(x, z, CSeed + 5) < 0.8) continue;   // (a crack along the grain, notched in)
                            g[x, y, z] = 1 + i;
                        }
            }
            return g;
        }

        // a size's grid, cropped to what's in it, each voxel 1 + its colour's index in the size's colours (CharcoalColours)
        static readonly Color[][] charcoalCols = new Color[3][];
        static int[,,] CharcoalGrid(int size)
        {
            if (charcoalGrid[size] != null) return charcoalGrid[size];
            var f = CharcoalFull(size);
            int x0 = CLX, y0 = CLY, z0 = CLZ, x1 = 0, y1 = 0, z1 = 0;
            for (int x = 0; x < CLX; x++) for (int y = 0; y < CLY; y++) for (int z = 0; z < CLZ; z++)
                if (f[x, y, z] != 0) { x0 = Mathf.Min(x0, x); y0 = Mathf.Min(y0, y); z0 = Mathf.Min(z0, z); x1 = Mathf.Max(x1, x + 1); y1 = Mathf.Max(y1, y + 1); z1 = Mathf.Max(z1, z + 1); }
            var g = new int[x1 - x0, y1 - y0, z1 - z0];
            var cols = new List<Color>();
            for (int x = x0; x < x1; x++) for (int y = y0; y < y1; y++) for (int z = z0; z < z1; z++)
                if (f[x, y, z] != 0) { cols.Add(CharcoalColour(f, x, y, z)); g[x - x0, y - y0, z - z0] = cols.Count; }
            charcoalCols[size] = cols.ToArray();
            return charcoalGrid[size] = g;
        }

        /// <summary>Charcoal's size: 0 small, 1 medium, 2 large (PitWork.CharcoalSize).</summary>
        public static int SizeOf(ItemStack s) => PitWork.CharcoalSize(s);

        static Color CharcoalColour(int[,,] g, int x, int y, int z)
        {
            int i = g[x, y, z] - 1;
            int x0 = Chunks[i, 0], x1 = Chunks[i, 1], y0 = Chunks[i, 2], z0 = Chunks[i, 4], z1 = Chunks[i, 5], d = Chunks[i, 6];
            int a = d == 0 ? z - z0 : x - x0, along = d == 0 ? x - x0 : z - z0;
            double f = 0.8 + 0.4 * Hash(x * 5 + z, y, CSeed);
            double r = 0.065 * f, gg = 0.062 * f, b = 0.06 * f;
            if (a % 3 == 2 && Hash(x, y * 3 + z, CSeed + 2) < 0.45) { double s = 0.85 + 0.25 * Hash(x, y * 3 + z, CSeed + 4); r = 0.17 * s; gg = 0.175 * s; b = 0.2 * s; }   // (a dull sheen beside the cracks)
            if (along % 5 == 2 && Hash(a, y, CSeed + 7) < 0.6) { r = 0.025; gg = 0.025; b = 0.025; }   // (checks across the grain)
            bool end = (d == 0 && (x == x0 || x == x1 - 1)) || (d == 1 && (z == z0 || z == z1 - 1));
            if (end)
            {
                // its ends' rings, faint
                double ring = System.Math.Sqrt((a - (d == 0 ? 2 : 1) * 1.5) * (a - (d == 0 ? 2 : 1) * 1.5) + (y - y0 - 1) * (y - y0 - 1));
                double s = 0.8 + 0.35 * ((int)ring % 2);
                r = 0.09 * s; gg = 0.085 * s; b = 0.08 * s;
            }
            if (y == 0) { r *= 0.75; gg *= 0.75; b *= 0.75; }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        static int[,,] AshGrid()
        {
            if (ashGrid != null) return ashGrid;
            var g = new int[ALX, ALY, ALZ];
            for (int x = 0; x < ALX; x++)
                for (int z = 0; z < ALZ; z++)
                {
                    double dx = (x + 0.5 - 9.0) / 8.4, dz = (z + 0.5 - 9.0) / 8.0;
                    double r2 = dx * dx + dz * dz + 0.22 * Hash(x, z, ASeed);   // (ragged)
                    if (r2 >= 1.0) continue;
                    int h = 1 + (int)(6.4 * System.Math.Pow(1.0 - r2, 1.5) + 0.6 * Hash(x * 3, z, ASeed + 1));
                    for (int y = 0; y < System.Math.Min(h, ALY); y++) g[x, y, z] = 1;
                }
            return ashGrid = g;
        }

        static Color AshColour(int[,,] g, int x, int y, int z)
        {
            double f = 0.88 + 0.2 * Hash(x * 5 + z, y, ASeed);
            double r = 0.34 * f, gg = 0.33 * f, b = 0.32 * f;   // (darker since 16:03, user: "Make ash darker" - 0.6 / 0.59 / 0.57 till then)
            double k = Hash(x + 3 * z, y, ASeed + 9);
            if (k > 0.93) { double s = 0.85 + 0.3 * Hash(x, z, ASeed + 2); r = 0.2 * s; gg = 0.195 * s; b = 0.19 * s; }   // (darker specks)
            else if (k > 0.905) { r = 0.07; gg = 0.065; b = 0.06; }   // (a cinder, a bit of charcoal)
            else if (k < 0.06) { r = 0.47; gg = 0.46; b = 0.45; }     // (pale flecks)
            if (y == 0) { r *= 0.85; gg *= 0.85; b *= 0.85; }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        static readonly string[] SizeName = { "Small Charcoal", "Medium Charcoal", "Large Charcoal" };
        /// <summary>Its mesh (ash's, or charcoal's at its size); shared - don't destroy it.</summary>
        public static Mesh Build(ItemStack s)
        {
            if (s.kind == ItemKind.Ash) return ashMesh != null ? ashMesh : ashMesh = BuildMesh(AshGrid(), "Ash");
            int z = SizeOf(s);
            return charcoalMesh[z] != null ? charcoalMesh[z] : charcoalMesh[z] = BuildMesh(CharcoalGrid(z), SizeName[z]);
        }

        /// <summary>Its picture, for the mesh; shared.</summary>
        public static Texture2D Texture(ItemStack s)
        {
            bool ash = s.kind == ItemKind.Ash;
            int size = ash ? 0 : SizeOf(s);
            if (ash ? ashTex != null : charcoalTex[size] != null) return ash ? ashTex : charcoalTex[size];
            var g = ash ? AshGrid() : CharcoalGrid(size);
            int LX = g.GetLength(0), LY = g.GetLength(1), LZ = g.GetLength(2);
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        px[(y * LZ + z) * LX + x] = g[x, y, z] == 0 ? Color.clear : ash ? AshColour(g, x, y, z) : charcoalCols[size][g[x, y, z] - 1];
            var t = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = ash ? "Ash" : SizeName[size], filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            if (ash) ashTex = t; else charcoalTex[size] = t;
            return t;
        }

        static Mesh BuildMesh(int[,,] g, string name)
        {
            int LX = g.GetLength(0), LY = g.GetLength(1), LZ = g.GetLength(2);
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
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }
    }
}
