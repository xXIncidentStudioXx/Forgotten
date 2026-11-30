using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>A stalactite (hanging from a cave's ceiling) or a stalagmite (standing on its floor) - see BlockType.spike.</summary>
    public enum SpikeShape : byte { None = 0, Hanging = 1, Standing = 2 }

    /// <summary>
    /// Stalactites and stalagmites (2026-11-07, user: "Lets make stalagmints and stalgtits"; chose tapered models of small cubes, breaking
    /// one gives rocks, just scenery). A spike is 1 - 4 cells of the same block in a column, its root on the stone it grows from (above a
    /// stalactite, below a stalagmite). Each cell is drawn as a stack of square boxes on the grid of sixteenths, as the rocks and flint are,
    /// thinning from the root to a point two sixteenths across: the whole spike's taper is worked out from how far the cell is from its
    /// root and its tip (ChunkMesher.AddSpike counts the same block up and down the column), so the cells fit together as one spike, and
    /// a spike broken in the middle (whatever was beyond it falls - Spikes.BreakLoose) needs nothing redrawn but its own chunk.
    ///
    /// Its size, how far off the cell's middle it stands and its rings come from its root cell's seed, so every cell of it agrees.
    /// In blocks, the cell from (0,0,0) to (1,1,1). Texture coordinates are the cell's own (a face's position on its plane), so the stone's
    /// pixels line up with the stone block it hangs from. Pure maths, no Unity objects: safe on the mesher's worker threads.
    /// </summary>
    public static class SpikeModels
    {
        /// <summary>The longest a spike is drawn as (cells): more of the same block in a row than this is drawn as this long.</summary>
        public const int MaxLength = 4;

        const float U = 1f / 16f;

        static uint Mix(uint h)
        {
            unchecked { h *= 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return h; }
        }

        /// <summary>How wide (sixteenths, always even) the spike is at row k of it counted from its root (16 rows a cell), for a spike
        /// length cells long. A stalactite thins slowly then quickly to its point; a stalagmite is blunter. Now and then a row is a
        /// little wider - a ring of flowstone.</summary>
        static int Width(int length, int k, bool hanging, float scale, uint seed)
        {
            float s = (k + 0.5f) / 16f, t = s / length;
            float r = (2f + length) / 16f * scale * (hanging ? 1f : 1.05f);   // (half its width at the root: 1 cell 3/16 .. 4 cells 6/16)
            float p = hanging ? 0.9f : 0.7f;
            float hw = r * Mathf.Pow(Mathf.Max(0f, 1f - t), p);
            int half = Mathf.Max(1, Mathf.RoundToInt(hw * 16f));
            unchecked { if (t < 0.8f && Mix(seed ^ ((uint)k * 0x9E3779B1u)) % 16u == 0u) half++; }
            return Mathf.Min(14, 2 * half);
        }

        /// <summary>
        /// Adds one cell of a spike to the lists. toRoot: how many cells of it lie between this one and its root (0: this cell touches
        /// the stone); toTip: how many lie beyond it toward the tip (0: this is the tip). rootSeed: LyingModels.CellSeed of the root
        /// cell (the cell of the spike touching the stone). Every three vertices are one triangle, wound to face out.
        /// </summary>
        public static void Build(bool hanging, int toRoot, int toTip, uint rootSeed, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector4> tan)
        {
            toRoot = Mathf.Clamp(toRoot, 0, MaxLength - 1);
            toTip = Mathf.Clamp(toTip, 0, MaxLength - 1 - toRoot);
            int length = toRoot + toTip + 1;
            uint h = Mix(rootSeed | 1u);
            float scale = 0.85f + (h % 31u) / 100f;            // (0.85 - 1.15 of the usual size)
            int ox = (int)((h >> 8) % 3u) - 1, oz = (int)((h >> 12) % 3u) - 1;   // (a sixteenth off the middle, or not)
            // each row of the cell (bottom to top) and its width; runs of the same width are one box
            int runStart = 0, runWidth = -1;
            for (int y = 0; y <= 16; y++)
            {
                int w = -1;
                if (y < 16)
                {
                    int r = hanging ? 15 - y : y;              // (rows counted from the root's side of the cell)
                    w = Width(length, toRoot * 16 + r, hanging, scale, rootSeed);
                }
                if (w == runWidth) continue;
                if (runWidth > 0) Box(runStart, y, runWidth, ox, oz, v, n, uv, tan);
                runStart = y; runWidth = w;
            }
        }

        /// <summary>
        /// What of this cell of a spike you bump into (2026-11-12, user: "Lets give the a colider box"): the square round its widest part in
        /// this cell - the row nearest its root - from the cell's bottom to its top, in the cell's own coordinates (0..1 across x and z).
        /// The same size and place as the boxes Build draws, so you stop against the spike you see; its tip cell is only a little wider than
        /// its point. Arguments as Build's.
        /// </summary>
        public static void CellBox(bool hanging, int toRoot, int toTip, uint rootSeed, out float x0, out float x1, out float z0, out float z1)
        {
            toRoot = Mathf.Clamp(toRoot, 0, MaxLength - 1);
            toTip = Mathf.Clamp(toTip, 0, MaxLength - 1 - toRoot);
            int length = toRoot + toTip + 1;
            uint h = Mix(rootSeed | 1u);
            float scale = 0.85f + (h % 31u) / 100f;
            int ox = (int)((h >> 8) % 3u) - 1, oz = (int)((h >> 12) % 3u) - 1;
            int w = 2;
            for (int r = 0; r < 16; r++) w = Mathf.Max(w, Width(length, toRoot * 16 + r, hanging, scale, rootSeed));
            int sx = Mathf.Clamp(8 + ox - w / 2, 0, 16 - w), sz = Mathf.Clamp(8 + oz - w / 2, 0, 16 - w);
            x0 = sx * U; x1 = (sx + w) * U; z0 = sz * U; z1 = (sz + w) * U;
        }

        // a square box w sixteenths across, from row y0 to row y1, round the cell's middle (moved ox, oz sixteenths), kept in its cell
        static void Box(int y0, int y1, int w, int ox, int oz, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector4> tan)
        {
            int sx = Mathf.Clamp(8 + ox - w / 2, 0, 16 - w), sz = Mathf.Clamp(8 + oz - w / 2, 0, 16 - w);
            float x0 = sx * U, x1 = (sx + w) * U, z0 = sz * U, z1 = (sz + w) * U, b = y0 * U, t = y1 * U;
            Quad(new Vector3(x0, t, z0), new Vector3(x0, t, z1), new Vector3(x1, t, z1), new Vector3(x1, t, z0), v, n, uv, tan);   // top
            Quad(new Vector3(x0, b, z0), new Vector3(x1, b, z0), new Vector3(x1, b, z1), new Vector3(x0, b, z1), v, n, uv, tan);   // bottom
            Quad(new Vector3(x0, b, z0), new Vector3(x0, t, z0), new Vector3(x1, t, z0), new Vector3(x1, b, z0), v, n, uv, tan);   // -z
            Quad(new Vector3(x1, b, z1), new Vector3(x1, t, z1), new Vector3(x0, t, z1), new Vector3(x0, b, z1), v, n, uv, tan);   // +z
            Quad(new Vector3(x0, b, z1), new Vector3(x0, t, z1), new Vector3(x0, t, z0), new Vector3(x0, b, z0), v, n, uv, tan);   // -x
            Quad(new Vector3(x1, b, z0), new Vector3(x1, t, z0), new Vector3(x1, t, z1), new Vector3(x1, b, z1), v, n, uv, tan);   // +x
        }

        // a flat quad (clockwise seen from outside); u along its bottom edge, v up its side, both from the cell's own coordinates
        static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector4> tan)
        {
            var nrm = Vector3.Cross(b - a, c - a).normalized;
            var t1 = (d - a).normalized;
            var t2 = (b - a).normalized;
            Vector2 UV(Vector3 p)
            {
                float u = Vector3.Dot(p, t1), w = Vector3.Dot(p, t2);
                // (an axis running the other way: counted from the cell's far side, so it stays in 0..1 - by the axis, not the value, so a
                // corner on the cell's edge, at 0, comes out as 1 and the face isn't mirrored and stretched)
                if (t1.x + t1.y + t1.z < 0f) u += 1f;
                if (t2.x + t2.y + t2.z < 0f) w += 1f;
                return new Vector2(u, w);
            }
            void Add(Vector3 p) { v.Add(p); uv.Add(UV(p)); n.Add(nrm); tan.Add(new Vector4(t1.x, t1.y, t1.z, 1f)); }
            Add(a); Add(b); Add(c);
            Add(a); Add(c); Add(d);
        }
    }
}
