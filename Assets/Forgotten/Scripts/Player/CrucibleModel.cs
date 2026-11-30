using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Clay Crucible (2026-11-08 18:43, user: "Lets make a crucibal out of clay"; chose: shaped from clay at a crafting table - five in a U
    /// and one in the top middle - then fired in the furnace; small metal goes in it, and it's put in the furnace to melt it). Its model:
    /// voxels two pixels a sixteenth, each its own pixel of its picture (x across, y x LZ + z up), as CharcoalAshModel. Since 2026-11-21 20:54
    /// (user: "Lets remodel the crusibal to be a rectange with a hole in the top and a spout"; 21:30 "Lets flip it to the tall end and have the
    /// spout be a pixel hole in the top row"): a squared-off box stood on its end, 8 across, 6 deep and 10 tall (since 23:03; 6 x 5 x 8 before), under a flush lid with a hole
    /// through it, its spout two voxels through the middle of its front wall's (+z) top row - see Grid. Before: a squat square pot (since
    /// 19:11, user: "Ok let s make it more square and a darker color" - round, and lighter, till then)
    /// small - 8 across, 5 high, under a flat lid with a knob (since 19:13; 12 across, 7 high and open, a pinched lip for pouring, till then). Unfired: wet tan clay (grey till 2026-11-17 17:11),
    /// fingermarked. Fired (since 19:14, as graphite crucibles): round, tapering to its foot, a dark charcoal grey, speckled, its rim worn paler. With metal in it (Pieces, its `uses`: 1 - Holds): rusted
    /// scraps heaped in its hollow, higher the more. Its pictures baked from it (Claude's crucible/cru.py draws the same voxels).
    /// </summary>
    public static class CrucibleModel
    {
        const float Pixel = 1f / 32f;
        const int LX = 10, LY = 11, LZ = 8, Seed = 811;   // (bigger since 23:03, user: "Lets make it bigger" - 8 x 9 x 7 from 21:30)   // (stood on its end since 21:30; 8 x 6 x 14 lying down 20:54 - 21:30; 10 x 9 x 10 round before)
        /// <summary>How many small pieces of metal it holds.</summary>
        public const int Holds = 4;
        public static bool Is(ItemKind k) => k == ItemKind.UnfiredCrucible || k == ItemKind.ClayCrucible;
        /// <summary>How many pieces of metal are in it (0: empty, or unfired).</summary>
        public static int Pieces(ItemStack s) => s.kind == ItemKind.ClayCrucible ? Mathf.Clamp(s.uses, 0, Holds) : 0;
        // its look: 0 unfired, 1 + pieces fired
        static int Look(ItemStack s) => s.kind == ItemKind.UnfiredCrucible ? 0 : 1 + Pieces(s);
        public static int LookId(ItemStack s) => 950 + Look(s);

        static readonly Mesh[] meshes = new Mesh[6]; static readonly Texture2D[] texs = new Texture2D[6], icons = new Texture2D[6];
        static readonly int[][,,] grids = new int[6][,,];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            graphite = null;
            for (int i = 0; i < 6; i++)
            {
                if (Application.isPlaying) { if (bodies[i] != null) Object.Destroy(bodies[i]); if (lids[i] != null) Object.Destroy(lids[i]); }
                bodies[i] = null; lids[i] = null;
                if (Application.isPlaying) { if (meshes[i] != null) Object.Destroy(meshes[i]); if (texs[i] != null) Object.Destroy(texs[i]); if (icons[i] != null) Object.Destroy(icons[i]); }
                meshes[i] = null; texs[i] = null; icons[i] = null; grids[i] = null;
            }
        }

        // the fired crucible's grain - Stone.png's, made graphite (2026-11-23 01:01, user: "lets redo the model and cricibal texters to fit the game more")
        static Color[] graphite;
        static Color[] Graphite()
        {
            if (graphite != null) return graphite;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(System.Convert.FromBase64String(GraphitePng));
            graphite = t.width == 32 && t.height == 32 ? t.GetPixels() : new Color[32 * 32];
            if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            return graphite;
        }
        const string GraphitePng = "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";
        static double Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(s * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535.0;
            }
        }

        // 0 air, 1 clay, 2 metal, 3 its lid. Since 2026-11-21 20:54 (user: "Lets remodel the crusibal to be a rectange with a hole in the top and a
        // spout"): a squared-off box, longer than it's wide - 6 across (x 1 - 6), 8 long (z 3 - 10), 5 high (y 0 - 4), its walls and floor one
        // thick - under a flat lid flush with it (y 5) with a hole through it, 2 across and 4 long, in its middle; a spout out of its front (+z,
        // the way it tips when it's poured): a trough at its rim reaching three out past the wall - four across with low sides and a beak
        // under its root, narrowing to a lip two across - and a notch through the wall under the lid where it pours from. (Round, tapering
        // to its foot under a lid a little wider than its rim, a stepped cup inside it, till then.) Claude's crucible/cru.py draws the same.
        // (21:30, user: "Lets flip it to the tall end and have the spout be a pixel hole in the top row": stood on its end - 6 across, 5 deep,
        //  8 tall (x 1 - 6, z 1 - 5, y 0 - 7) - its lid on top (y 8) with the hole through it, 2 across and the hollow's depth; the spout no trough
        //  now but one voxel through its front wall's (+z) top row, under the lid)
        // (since 23:03 a third bigger: 8 across, 6 deep, 10 tall - x 1 - 8, z 1 - 6, y 0 - 9 - the lid at y 10, its hole and the spout two across in the middle, x 4 - 5)
        const int BX0 = 1, BX1 = 9, BZ0 = 1, BZ1 = 7, Top = 10;
        static bool Hollow(int x, int y, int z) => x >= BX0 + 1 && x < BX1 - 1 && z >= BZ0 + 1 && z < BZ1 - 1 && y >= 1 && y < Top;
        static bool Body(int x, int y, int z) => x >= BX0 && x < BX1 && z >= BZ0 && z < BZ1 && y >= 0 && y < Top;
        // (its lid's hole 4 across - x 3 - 6 - since 23:07, user: "lets make the hole on the top bigger"; 2 till then)
        // (no hole since 2026-11-22 16:06, user: "Ok lets get rid of the hole on top of the crucibale" - its lid solid; 4 across, x 3 - 6, till then)
        static bool Hole(int x, int z) => false;
        // (its spout two voxels, in its middle, since 21:34 - user: "Lets make the hole even and have it be 2 wide"; one, at x 3, 21:30 - 21:34)
        static bool Spout(int x, int y, int z) => x >= 4 && x < 6 && y == Top - 1 && z == BZ1 - 1;
        // how high what's in it lies: its hollow 9 high, 4 pieces filling it
        static readonly int[] Rows = { 0, 2, 5, 7, 9 };

        static int[,,] Grid(int look)
        {
            if (grids[look] != null) return grids[look];
            int fill = look <= 0 ? 0 : look - 1;
            var g = new int[LX, LY, LZ];
            for (int x = 0; x < LX; x++)
                for (int z = 0; z < LZ; z++)
                {
                    for (int y = 0; y < Top; y++)
                        if (Body(x, y, z) && !Hollow(x, y, z) && !Spout(x, y, z)) g[x, y, z] = 1;
                    if (x >= BX0 && x < BX1 && z >= BZ0 && z < BZ1 && !Hole(x, z)) g[x, Top, z] = 3;   // (its lid, flush, the hole through it)
                }
            for (int x = 0; x < LX; x++)
                for (int z = 0; z < LZ; z++)
                    for (int y = 1; y < 1 + Rows[Mathf.Clamp(fill, 0, Holds)]; y++)
                        if (Hollow(x, y, z)) g[x, y, z] = 2;   // (settled on its floor, filling it up, a row a piece)
            return grids[look] = g;
        }

        static Color Colour(int[,,] g, int x, int y, int z, bool fired)
        {
            double r, gg, b;
            if (g[x, y, z] == 2)
            {
                double f = 0.8 + 0.4 * Hash(x * 3 + z, y, Seed + 3);
                r = 0.56 * f; gg = 0.54 * f; b = 0.52 * f;
                if (Hash(x, z + y * 7, Seed + 4) > 0.55) { double k = 0.8 + 0.3 * Hash(x, y, Seed + 5); r = 0.5 * k; gg = 0.27 * k; b = 0.14 * k; }   // (rust)
            }
            else
            {
                // the game's own grain (2026-11-23 01:01, user: "lets redo the model and cricibal texters to fit the game more" - chose: dark grey, the game's grain): fired, Textures/Blocks/Stone.png's grain made graphite
                // (GraphitePng - its contrast a half again, about 0.17 grey); unfired, the Clay block's texture at the unfired molds' Darker - a texel a
                // voxel, a 32nd of a block, as the blocks' own (Claude's crucible/cru.py, crutex). Flat colours, specked, till then.
                if (fired)
                {
                    var t = Graphite()[(((z + y * 7) % 32 + 32) % 32) * 32 + ((x + y * 13) % 32 + 32) % 32];
                    r = t.r; gg = t.g; b = t.b;
                    double m = 1.0;
                    if (y == 0) m *= 0.85;   // (its foot)
                    if (g[x, y, z] == 1 && y == 0 && Hollow(x, 1, z)) m *= 0.42;   // (its floor, sooted)
                    if (g[x, y, z] == 1 && y == Top - 1 && Body(x, y, z)) m *= 1.12;   // (its rim, worn paler)
                    if (g[x, y, z] == 1 && z == BZ1 - 1 && y == Top - 2 && x >= 4 && x < 6) m *= 0.6;   // (a drip blackened under the spout)
                    r *= m; gg *= m; b *= m;
                }
                else
                {
                    var t = IngotMoldModel.ClayTexel32(x, y, z);
                    r = t.r * IngotMoldModel.Darker; gg = t.g * IngotMoldModel.Darker; b = t.b * IngotMoldModel.Darker;
                }
            }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        static readonly Mesh[] bodies = new Mesh[6], lids = new Mesh[6];
        /// <summary>Its cup without its lid, or its lid alone (2026-11-18 15:22, user: "put a lid on it that slide over slightly when opened": a crucible
        /// set down shows them apart, the lid sliding aside while its 3 x 3 is open - Crucibles); shared, built as Build is, the same texture.</summary>
        public static Mesh BuildPart(ItemStack s, bool lid)
        {
            int look = Look(s);
            var cache = lid ? lids : bodies;
            if (cache[look] != null) return cache[look];
            return cache[look] = MakeMesh(look, lid ? 2 : 1);
        }
        /// <summary>Its mesh as it is (unfired, or fired with what's in it); shared - don't destroy it.</summary>
        public static Mesh Build(ItemStack s)
        {
            int look = Look(s);
            if (meshes[look] != null) return meshes[look];
            return meshes[look] = MakeMesh(look, 0);
        }
        // part: 0 the whole, 1 all but the lid, 2 the lid alone
        static Mesh MakeMesh(int look, int part)
        {
            var g = Grid(look);
            bool In(int x, int y, int z) => g[x, y, z] != 0 && (part == 0 || (part == 2) == (g[x, y, z] == 3));
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && In(x, y, z);
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (!In(x, y, z)) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));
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
            var m = new Mesh { name = part == 2 ? "Clay Crucible Lid" : part == 1 ? "Clay Crucible Cup" : "Clay Crucible" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        /// <summary>Its picture, for the mesh; shared.</summary>
        public static Texture2D Texture(ItemStack s)
        {
            int look = Look(s);
            if (texs[look] != null) return texs[look];
            var g = Grid(look);
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        px[(y * LZ + z) * LX + x] = g[x, y, z] != 0 ? Colour(g, x, y, z, look > 0) : Color.clear;
            var t = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = "Clay Crucible", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            return texs[look] = t;
        }

        /// <summary>Its 64 x 64 picture as it is, baked from the model (crucible/cru.py); null if it won't load.</summary>
        public static Texture2D Icon(ItemStack s)
        {
            int look = Look(s);
            if (icons[look] != null) return icons[look];
            return icons[look] = ModelKit.LoadPng("Clay Crucible Icon", IconPng[look]);
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        // (unfired; fired with 0 - 4 pieces in it)
        static readonly string[] IconPng =
        {
            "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"
        };
    }
}
