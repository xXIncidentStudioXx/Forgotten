using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The dropped-item bag's model (2026-11-07, user: "lets make it look like it fits in the game"): a sack of voxels, two pixels a
    /// sixteenth as every small thing's, of the Woven Fiber Fabric's cloth (each voxel the fabric's texel at (x + z, y), so the weave runs
    /// round it), its neck tied off with a rope-fibre cord (twisted light and dark) whose loose end hangs down its side, a square tuft of
    /// cloth over the knot, a little dirt where it sits and the odd stain. Three fills (PlayerRemains picks by how many stacks it holds):
    /// 0 slack - low and spread, its top slumped over; 1 half; 2 full - tall and round. Laid out layer by layer bottom up (Profiles: half
    /// widths x and z, the cord's layer), straight-sided boxes (squarer since 01:14). Each voxel its own pixel of its picture (x across, y x LZ + z up).
    /// Meshes in blocks, the underside on y = 0, centred. Claude's bag/voxbag.py draws the same.
    /// </summary>
    public static class BagModel
    {
        const float Pixel = 1f / 32f;
        const int LX = 18, LY = 17, LZ = 16, Seed = 451;
        // (half x, half z, 1 for the cord's ring) by layer, bottom up - straight-sided boxes, a step in to the shoulder, then the neck, the
        // cord, the neck and the tuft (squarer since 01:14, user: "lets make the model more square")
        static readonly int[][,] Profiles =
        {
            new[,] { {7,6,0},{8,7,0},{8,7,0},{8,7,0},{8,7,0},{6,5,0},{2,2,0},{3,3,1},{2,2,0},{3,3,0},{3,3,0} },
            new[,] { {6,5,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{5,4,0},{2,2,0},{3,3,1},{2,2,0},{3,3,0},{3,3,0} },
            new[,] { {6,5,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{7,6,0},{5,4,0},{2,2,0},{3,3,1},{2,2,0},{3,3,0},{3,3,0} },
        };
        // (how far each layer leans over to +x: the slack one's top slumps)
        static readonly int[][] Leans =
        {
            new[] { 0,0,0,0,0,1,2,2,2,2,2 },
            new int[14],
            new int[16],
        };
        static readonly Mesh[] meshes = new Mesh[3];
        static readonly Texture2D[] texes = new Texture2D[3];
        static readonly int[][,,] grids = new int[3][,,];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < 3; i++)
            {
                if (Application.isPlaying) { if (meshes[i] != null) Object.Destroy(meshes[i]); if (texes[i] != null) Object.Destroy(texes[i]); }
                meshes[i] = null; texes[i] = null; grids[i] = null;
            }
        }

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);

        /// <summary>Which fill for a bag holding this many stacks.</summary>
        public static int FillFor(int stacks) => stacks <= 2 ? 0 : stacks <= 6 ? 1 : 2;

        // 0 air, 1 cloth, 2 cord
        static int[,,] Grid(int fill)
        {
            if (grids[fill] != null) return grids[fill];
            var g = new int[LX, LY, LZ];
            var prof = Profiles[fill]; var lean = Leans[fill];
            int layers = prof.GetLength(0), cx = LX / 2, cz = LZ / 2, cordY = 0;
            for (int y = 0; y < layers; y++)
            {
                int hx = prof[y, 0], hz = prof[y, 1], kind = prof[y, 2];
                if (kind == 1) cordY = y;
                for (int x = -hx; x < hx; x++)
                    for (int z = -hz; z < hz; z++)
                    {
                        g[cx + x + lean[y] - 1, y, cz + z] = kind == 1 ? 2 : 1;
                    }
            }
            // the cord's loose end hanging down its side
            int xe = cx + prof[cordY, 0] + lean[cordY] - 1;
            for (int k = 0; k < 3; k++)
                if (xe < LX && cordY - k >= 0 && g[xe, cordY - k, cz] == 0) g[xe, cordY - k, cz] = 2;
            return grids[fill] = g;
        }

        /// <summary>Its mesh for a fill (0 slack, 1 half, 2 full); shared - don't destroy it.</summary>
        public static Mesh Build(int fill)
        {
            fill = Mathf.Clamp(fill, 0, 2);
            if (meshes[fill] != null) return meshes[fill];
            var g = Grid(fill);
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
            var m = new Mesh { name = "Dropped Bag " + fill };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return meshes[fill] = m;
        }

        /// <summary>Its picture for a fill, for the mesh; shared.</summary>
        public static Texture2D Texture(int fill)
        {
            fill = Mathf.Clamp(fill, 0, 2);
            if (texes[fill] != null) return texes[fill];
            var g = Grid(fill);
            var fab = WovenFabricModel.Texture();
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        Color c;
                        if (g[x, y, z] == 2)
                        {
                            // rope fibre, twisted: light and dark by turns
                            c = (x + y + z) % 2 == 0 ? new Color(0.47f, 0.41f, 0.27f) : new Color(0.36f, 0.31f, 0.2f);
                            c *= 0.94f + 0.12f * Hash(x, y * 7 + z, Seed + 2);
                        }
                        else
                        {
                            c = fab != null ? fab.GetPixel((x + z) % 32, y % 32) : new Color(0.25f, 0.23f, 0.15f);   // (the weave running round it)
                            c *= 0.92f + 0.12f * Hash(x * 5 + z, y, Seed);
                            if (y <= 1) c *= 0.8f;                                    // (dirt where it sits)
                            if (Hash(x + 3 * z, y, Seed + 9) > 0.96f) c *= 0.7f;      // (a stain)
                        }
                        c.a = 1f;
                        px[(y * LZ + z) * LX + x] = c;
                    }
            var tex = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = "Dropped Bag " + fill, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return texes[fill] = tex;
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
