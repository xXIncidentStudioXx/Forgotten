using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The little models of things lying loose on the ground (BlockType.lying), made of small boxes
    /// on a grid of sixteenths of a block, lined up with the world like the blocks: chunky stepped
    /// stones; a flat flint stepping down to a point; a square stick, sometimes with a twig. One builder
    /// for everywhere they're seen: lying in the world (ChunkMesher.AddLying), dropped and held
    /// (DroppedItems), and their inventory pictures (ItemIcons).
    ///
    /// In blocks, resting on y = 0. Texture coordinates are laid on each face's own plane (the
    /// block's texture is a solid tile of the stuff, at a block's pixel size) at a block's pixel size and kept inside a small solid
    /// patch of the block's texture (ColourRect), so a model is coloured like its icon. Pure maths,
    /// no Unity objects: safe on the mesher's worker threads.
    /// </summary>
    public static class LyingModels
    {
        /// <summary>The part of the block's texture (u0, v0, u1, v1) the model's faces are cut from: all
        /// of it - each texture is a solid tile of its stuff (the rock's stone, the flint, the stick's
        /// bark, its grain running along u), like a block's.</summary>
        public static Vector4 ColourRect(LyingShape shape) => new Vector4(0f, 0f, 1f, 1f);

        /// <summary>Is it scrap metal - the pickaxe-head pieces, or the plates and blades (2026-11-08 18:02, user: "Lets make more scrap parts plate blade"; chose: found lying around, parts for tools (and melted down), small / medium / large)?</summary>
        public static bool IsScrap(LyingShape shape) => shape == LyingShape.Scrap || shape == LyingShape.ScrapPlate || shape == LyingShape.ScrapBlade;

        /// <summary>The seed of a cell's model - the same in the world (ChunkMesher) and the placing ghost.</summary>
        public static uint CellSeed(int x, int y, int z) => (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);

        /// <summary>A fallen stick's size from its spot's seed: 0 small (55%), 1 medium (35%), 2 large (10%).
        /// The model (Build) and what picking it up gives (BlockInteractor) both go by this.</summary>
        public static int StickSize(uint seed)
        {
            uint h = seed * 2654435761u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13;
            uint r = h % 100u;
            return r < 55u ? 0 : r < 90u ? 1 : 2;
        }

        /// <summary>
        /// Adds the model to the lists: as it lies in a cell (spread over 0..1 across, from the
        /// cell's own seed) when cell is true, or gathered round the middle (x, z = 0) as one item.
        /// Every three vertices are one triangle (wound to face out); tangents follow u.
        /// size: 0 small, 1 medium, 2 large - for rocks and flint it's the block's own (BlockType.lyingSize: each size
        /// is its own block, as they can be put down again); a stick lying in a cell goes by its spot instead (StickSize).
        /// </summary>
        public static void Build(LyingShape shape, uint seed, bool cell, int size, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector4> tan)
        {
            size = Mathf.Clamp(size, 0, 2);
            var b = new Builder { v = v, n = n, uv = uv, tan = tan, rect = ColourRect(shape), h = seed | 1u };
            float mid = cell ? 0.5f : 0f;
            switch (shape)
            {
                case LyingShape.Rocks:
                {
                    // just the one stone, somewhere in the cell (an item: in the middle). Its size, in sixteenths
                    // across: small 2, medium 3-4, large 5-6 (as an item: 2, 4, 6)
                    float px = cell ? b.Rand(0.3f, 0.7f) : 0f, pz = cell ? b.Rand(0.3f, 0.7f) : 0f;
                    int across = size == 0 ? 2 : size == 1 ? (cell ? 3 + (int)(b.Next() % 2) : 4) : (cell ? 5 + (int)(b.Next() % 2) : 6);
                    if (size == 2 && cell) { px = Mathf.Clamp(px, 0.4f, 0.6f); pz = Mathf.Clamp(pz, 0.4f, 0.6f); }   // (kept inside its cell)
                    b.Stone(new Vector3(px, 0f, pz), across);
                    break;
                }
                case LyingShape.Flint:
                {
                    float fx = cell ? b.Rand(0.35f, 0.65f) : 0f, fz = cell ? b.Rand(0.35f, 0.65f) : 0f;
                    if (size == 2 && cell) { fx = Mathf.Clamp(fx, 0.45f, 0.55f); fz = Mathf.Clamp(fz, 0.45f, 0.55f); }   // (the large one is most of a block long: kept inside its cell)
                    b.Flint(new Vector3(fx, 0f, fz), (b.Next() & 1) == 0, size);
                    // (one piece: no loose chip beside it any more - 2026-10-25, user: "make sure they're all one piece")
                    break;
                }
                case LyingShape.Stick:
                {
                    // three sizes, fixed by the spot (StickSize): small 5-7 sixteenths, no twig; medium 10-13,
                    // a twig 1 time in 3; large 15-16 and two thick, a twig 1 time in 2. (As an item: medium.)
                    if (cell) size = StickSize(seed);
                    bool alongX = cell ? (b.Next() & 1) == 0 : true;
                    int len = size == 0 ? 5 + (int)(b.Next() % 3) : size == 1 ? (cell ? 10 + (int)(b.Next() % 4) : 12) : 15 + (int)(b.Next() % 2);
                    var c = new Vector3(mid + (cell ? b.Rand(-0.1f, 0.1f) : 0f), 0f, mid + (cell ? b.Rand(-0.1f, 0.1f) : 0f));
                    if (size == 2) c = new Vector3(cell ? 0.5f : 0f, 0f, cell ? 0.5f : 0f);   // (a whole block long: kept in the middle)
                    bool twig = size == 0 ? false : size == 1 ? (!cell || (b.Next() % 3) == 0) : (b.Next() & 1) == 0;
                    b.Stick(c, len, size == 2 ? 2 : 1, alongX, twig);
                    break;
                }
                case LyingShape.Scrap:
                {
                    // a torn piece of old sheet metal (2026-10-28, user: "Lets make scrape metel pieces small medium and large"):
                    // small about 3 x 3 sixteenths, medium 6 x 5, large 9 x 7 - kept inside its cell
                    float sx = cell ? b.Rand(0.35f, 0.65f) : 0f, sz = cell ? b.Rand(0.35f, 0.65f) : 0f;
                    if (size == 2 && cell) { sx = Mathf.Clamp(sx, 0.45f, 0.55f); sz = Mathf.Clamp(sz, 0.45f, 0.55f); }
                    b.Scrap(new Vector3(sx, 0f, sz), cell ? (b.Next() & 1) == 0 : true, size, cell);
                    break;
                }
                case LyingShape.ScrapPlate:
                case LyingShape.ScrapBlade:
                {
                    // more scrap parts (2026-11-08 18:02, user: "Lets make more scrap parts plate blade"; chose: found lying around, parts for tools (and melted down), small / medium / large): a rusted plate, riveted, its corners
                    // torn - small 5 x 4 sixteenths, medium 8 x 6, large 12 x 8; and a rusted blade, its back thicker, running to a point -
                    // small a broken piece 6 long, medium 10, large 15 with its tang. Kept inside its cell (the large ones in its middle)
                    float sx = cell ? b.Rand(0.35f, 0.65f) : 0f, sz = cell ? b.Rand(0.35f, 0.65f) : 0f;
                    if (size == 2 && cell) { sx = 0.5f; sz = 0.5f; }
                    else if (size == 1 && cell) { sx = Mathf.Clamp(sx, 0.45f, 0.55f); sz = Mathf.Clamp(sz, 0.45f, 0.55f); }
                    b.ScrapPart(new Vector3(sx, 0f, sz), cell ? (b.Next() & 1) == 0 : true, shape == LyingShape.ScrapBlade, size, cell);
                    break;
                }
                case LyingShape.Cone:
                {
                    // a cone fallen from a tree (2026-10-30, user: "Lets add tree seeds"; chose cones lying under the trees, shaken on the grid
                    // for their seeds): lying on its side - its body, its tip, and its stem a sixteenth up at the other end. A pine's (size 0)
                    // 4 x 3 x 3 sixteenths with a 2 x 2 x 2 tip; a birch pine's (1) slimmer, 3 x 2 x 2 with a 1 x 1 x 1 tip
                    float cx = cell ? b.Rand(0.3f, 0.7f) : 0f, cz = cell ? b.Rand(0.3f, 0.7f) : 0f;
                    b.Cone(new Vector3(cx, 0f, cz), cell ? (b.Next() & 1) == 0 : true, size >= 1);
                    break;
                }
            }
        }

        /// <summary>
        /// The model as an item, for dropping, holding and its inventory picture: fitted into a unit
        /// cube centred on the origin (as wide as it is long, at most 1), resting on y = -0.5 - the
        /// same size and footing as a dropped block's little cube. Main thread only (it makes a Mesh).
        /// </summary>
        public static Mesh ItemMesh(LyingShape shape, int size, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tan = new List<Vector4>();
            Build(shape, 0x9E3779B9u ^ (uint)shape * 2654435761u, false, size, v, n, uv, tan);
            if (v.Count == 0) return null;
            var min = v[0]; var max = v[0];
            foreach (var p in v) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            float across = Mathf.Max(max.x - min.x, max.z - min.z, 0.001f);
            // rocks and flint keep their sizes apart: one fixed scale each, the large one about filling the cube
            // (a stick is fitted to it)
            float k = shape == LyingShape.Rocks ? 2.3f : shape == LyingShape.Flint || IsScrap(shape) ? 1.25f : shape == LyingShape.Cone ? 1.25f : 1f / across;   // (a cone as the flint, 2026-10-30)   // (scrap as flint, 2026-10-28)
            var mid = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            for (int i = 0; i < v.Count; i++) v[i] = (v[i] - mid) * k + new Vector3(0f, -0.5f, 0f);
            var tris = new int[v.Count];
            var col = new Color[v.Count];
            for (int i = 0; i < tris.Length; i++) { tris[i] = i; col[i] = Color.black; }   // (black: no fire glow)
            var mesh = new Mesh { name = name + " Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTangents(tan); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A growing tree's model (2026-11-26 22:10, user: "lets work on the sapling model" - chose: make them 3D, all three stages): the seedling, sapling or young tree (stage 0, 1, 2) of a pine or birch pine, made of
        /// pixels a thirty-second of a block - a trunk, and tiers of needles round it, wide at the foot and narrowing up to a spire, as the
        /// world's trees are; each a little different, from its cell's seed. Its bottom middle at (0.5, 0, 0.5) of the cell. The block's texture:
        /// the bark its left half, the needles its right (as the cones' core and scales).
        /// </summary>
        public static void BuildSapling(int stage, bool birch, uint seed, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Vector4> tan)
        {
            var b = new Builder { v = v, n = n, uv = uv, tan = tan, rect = new Vector4(0f, 0f, 1f, 1f), h = seed | 1u };
            b.Sapling(Mathf.Clamp(stage, 0, 2), birch);
        }

        sealed class Builder
        {
            // ---- a growing tree (BuildSapling): its pixels - x and z across from its middle, y up from the ground - 0 its bark, 1 its needles
            public void Sapling(int stage, bool birch)
            {
                var vox = new Dictionary<Vector3Int, int>();
                void Put(int x, int y, int z, int part) { var k = new Vector3Int(x, y, z); if (part == 0 || !vox.ContainsKey(k)) vox[k] = part; }
                float Hash(int x, int y, int z) { uint q = h ^ (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791); q ^= q >> 13; q *= 1274126177u; q ^= q >> 16; return (q & 0xFFFF) / 65535f; }
                if (stage == 0)
                {
                    // the seedling: a stem a pixel thick, 5 - 7 tall, a tuft of needles at its top - a cross of them, another wider one under it
                    int hgt = 5 + (int)(Next() % 3);
                    for (int y = 0; y < hgt; y++) Put(0, y, 0, 0);
                    Put(0, hgt, 0, 1); Put(0, hgt + 1, 0, 1);
                    foreach (var d in new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) })
                    {
                        Put(d.x, hgt, d.y, 1);
                        if (Hash(d.x, 1, d.y) < 0.8f) { Put(d.x, hgt - 2, d.y, 1); Put(d.x * 2, hgt - 2, d.y * 2, 1); }
                    }
                    if (birch) { vox.Remove(new Vector3Int(0, hgt + 1, 0)); }   // (a birch pine's tuft rounder, no tip)
                }
                else
                {
                    // the sapling and young tree: a trunk two pixels across (the bark), up through tiers of needles - each tier a rounded
                    // layer 3 (sapling) or 4 (young) thick, its top pixel row pulled in a pixel, ragged at its edge; the tiers narrowing up
                    // to a spire. A birch pine's slimmer and its tiers closer.
                    bool young = stage == 2;
                    int tiers = young ? 6 : 4, thick = young ? 4 : 3;
                    float rmax = young ? (birch ? 6.5f : 8f) : (birch ? 4.2f : 5.2f), rmin = young ? 2f : 1.5f;
                    int foot = young ? 8 : 4, gap = young ? (birch ? 5 : 6) : (birch ? 3 : 4);   // (the tiers close, a pixel or two of trunk between)
                    int top = foot + (tiers - 1) * gap + thick;
                    int hgt = top + (young ? 4 : 3) + (int)(Next() % 2);
                    for (int y = 0; y < top; y++) for (int x = -1; x <= 0; x++) for (int z = -1; z <= 0; z++) Put(x, y, z, 0);
                    for (int t = 0; t < tiers; t++)
                    {
                        float f = tiers == 1 ? 0f : t / (float)(tiers - 1);
                        float r = Mathf.Lerp(rmax, rmin, f) + (Next() % 3) * 0.25f - 0.25f;
                        int y0 = foot + t * gap;
                        for (int dy = 0; dy < thick; dy++)
                        {
                            float rr = r - (dy == thick - 1 ? 1f : 0f) - (dy == 0 ? 0.3f : 0f);
                            int R = Mathf.CeilToInt(rr) + 1;
                            for (int x = -R; x < R; x++)
                                for (int z = -R; z < R; z++)
                                {
                                    float cx = x + 0.5f, cz = z + 0.5f, d = Mathf.Sqrt(cx * cx + cz * cz);
                                    if (d > rr) continue;
                                    if (d > rr - 1.2f && Hash(x, y0 + dy, z) < 0.3f) continue;   // (ragged at the edge)
                                    Put(x, y0 + dy, z, 1);
                                }
                        }
                    }
                    // the spire: needles up past the top tier, a pixel or two across, then one
                    for (int y = top; y < hgt; y++)
                    {
                        if (y < top + 2) { for (int x = -1; x <= 0; x++) for (int z = -1; z <= 0; z++) Put(x, y, z, 1); }   // (two across just over the top tier)
                        else Put(-1, y, -1, 1);   // (then one, to its tip)
                    }
                }
                // its faces: each pixel's sides that nothing of it covers (not the ground under it)
                var keep = rect;
                var mid = new Vector3(0.5f, 0.002f, 0.5f);
                foreach (var kv in vox)
                {
                    var p = kv.Key;
                    rect = kv.Value == 0 ? new Vector4(keep.x, keep.y, (keep.x + keep.z) * 0.5f, keep.w) : new Vector4((keep.x + keep.z) * 0.5f, keep.y, keep.z, keep.w);
                    var lo = mid + new Vector3(p.x, p.y, p.z) / 32f;
                    var hi = lo + Vector3.one / 32f;
                    for (int f = 0; f < 6; f++)
                    {
                        int wx = f == 3 ? -1 : f == 4 ? 1 : 0, wy = f == 0 ? 1 : f == 5 ? -1 : 0, wz = f == 1 ? -1 : f == 2 ? 1 : 0;
                        if (f == 5 && p.y == 0) continue;
                        if (vox.ContainsKey(new Vector3Int(p.x + wx, p.y + wy, p.z + wz))) continue;
                        PixelFace(lo, hi, f);
                    }
                }
                rect = keep;
            }

            public List<Vector3> v, n; public List<Vector2> uv; public List<Vector4> tan;
            public Vector4 rect; public uint h;

            public uint Next() { h ^= h << 13; h ^= h >> 17; h ^= h << 5; return h; }
            public float Rand(float a, float b) => a + (Next() & 0xFFFF) / 65535f * (b - a);

            // ---- everything is made of small boxes on a grid of sixteenths of a block, lined up with
            // the world (no turning), like the blocks themselves

            const float U = 1f / 16f;
            const float TexPixels = 32f;   // (the rock, flint and stick tiles are 32 x 32: two pixels to a sixteenth)
            static float Snap(float f) => Mathf.Round(f * 16f) / 16f;
            static float Grid(float f) => Mathf.Floor(f * 16f + 0.001f) / 16f;
            static Vector3 OnGrid(Vector3 p) => new Vector3(Grid(p.x), p.y, Grid(p.z));

            // a box w x t x d sixteenths, its bottom middle at (at.x, at.y, at.z) snapped to the grid;
            // its five showing faces (not the bottom), each texture laid at a block's pixel size
            public void Box(Vector3 at, int w, int t, int d)
            {
                // (the middle snapped down onto the grid, then half the size back - whole sixteenths,
                // so neighbouring boxes meet exactly)
                float x0 = Grid(at.x) - (w / 2) * U, z0 = Grid(at.z) - (d / 2) * U, y0 = Snap(at.y) + 0.002f;
                float x1 = x0 + w * U, z1 = z0 + d * U, y1 = y0 + t * U;
                Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0));   // top
                Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0));   // -z
                Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1));   // +z
                Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0));   // -x
                Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1));   // +x
            }

            // a flat quad (clockwise seen from outside), its two triangles sharing one texture placement
            // which way a texture's grain (its u) should run on the faces being made: zero for the usual way (along each face's
            // bottom edge). A stick sets it to its own length, so the bark's grain runs along it on every side (2026-10-26, user:
            // "make sure the stick texture fits and is not stretched" - on a stick lying along z, and on twigs, the top's
            // grain ran across it, a sixteenth wide, smeared into two pixels)
            public Vector3 grain;

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var nrm = Vector3.Cross(b - a, c - a).normalized;
                Vector3 eu = d - a, ev = b - a;                             // u runs along the bottom edge, v up the side...
                bool swap = grain != Vector3.zero && Mathf.Abs(Vector3.Dot(ev.normalized, grain)) > 0.9f;
                if (swap) { var e = eu; eu = ev; ev = e; }                   // ...unless the grain runs up it: then u goes that way
                var t1 = eu.normalized;
                var t2 = ev.normalized;
                float tw = swap ? (Vector3.Dot(Vector3.Cross(nrm, t1), t2) >= 0f ? 1f : -1f) : 1f;   // (the bumps' handedness, turned)
                // (from a random spot where the whole face still fits on the tile, so nothing is stretched)
                float spanU = eu.magnitude, spanV = ev.magnitude;
                float u0 = rect.x + Rand(0f, Mathf.Max(0f, rect.z - rect.x - spanU));
                float v0 = rect.y + Rand(0f, Mathf.Max(0f, rect.w - rect.y - spanV));
                // (snapped down to a whole texture pixel - the tiles are 32 across, a sixteenth is two of them - so every face
                // starts and ends on a pixel's edge: no pixel shows cut part-way at a face's edge; 2026-10-26, user: "make sure
                // the pixels fit and are not cut off")
                u0 = Mathf.Floor(u0 * TexPixels + 0.001f) / TexPixels;
                v0 = Mathf.Floor(v0 * TexPixels + 0.001f) / TexPixels;
                Vector2 UV(Vector3 p)
                {
                    var q = p - a;
                    return new Vector2(Mathf.Clamp(u0 + Vector3.Dot(q, t1), rect.x + 0.001f, rect.z - 0.001f),
                                       Mathf.Clamp(v0 + Vector3.Dot(q, t2), rect.y + 0.001f, rect.w - 0.001f));
                }
                void Add(Vector3 p) { v.Add(p); uv.Add(UV(p)); n.Add(nrm); tan.Add(new Vector4(t1.x, t1.y, t1.z, tw)); }
                Add(a); Add(b); Add(c);
                Add(a); Add(c); Add(d);
            }

            // a chunky stone: a base box with a smaller one stacked on it, off to one side, and from 3 across
            // up (medium and large) the whole thing lying on its side (size: about how many sixteenths across
            // the base is)
            public void Stone(Vector3 at, int size)
            {
                at = OnGrid(at);
                int w = size + (int)(Next() % 2), d = Mathf.Max(2, size - (int)(Next() % 2)), t = Mathf.Max(2, size - 1 + (int)(Next() % 2));   // (chunky: nearly as tall as wide)
                if (size < 3) { Box(at, w, t, d); return; }
                // the smaller one on top: always wholly on the base (worked in whole sixteenths from the base's
                // corner, slid anywhere it still fits) - it used to overhang the edge now and then
                int w2 = Mathf.Max(1, w - 2), d2 = Mathf.Max(1, d - 1 - (int)(Next() % 2));
                int sx = (int)(Next() % (uint)(w - w2 + 1)), sz = (int)(Next() % (uint)(d - d2 + 1));
                // then the whole stone flipped over onto its side, a quarter turn toward one of the four sides, the
                // smaller one now on its flank (2026-10-25, user: "flip the medium and large rocks on their side")
                int turn = (int)(Next() % 4);
                var boxes = new[] { Turn(0, 0, 0, w, t, d, w, d, turn), Turn(sx, t, sz, w2, 1, d2, w, d, turn) };
                boxes[1].y = 0;   // (the smaller one down on the ground beside it, not hanging off its flank in the air)
                int minX = int.MaxValue, maxX = int.MinValue, minZ = int.MaxValue, maxZ = int.MinValue;
                foreach (var q in boxes)
                {
                    minX = Mathf.Min(minX, q.x); maxX = Mathf.Max(maxX, q.x + q.w);
                    minZ = Mathf.Min(minZ, q.z); maxZ = Mathf.Max(maxZ, q.z + q.d);
                }
                int ox = Mathf.FloorToInt((minX + maxX) / 2f), oz = Mathf.FloorToInt((minZ + maxZ) / 2f);   // (centred on the spot)
                foreach (var q in boxes)
                    Box(at + new Vector3((q.x - ox + q.w / 2) * U, q.y * U, (q.z - oz + q.d / 2) * U), q.w, q.h, q.d);
            }

            // a box (corner x, y, z; size w, h, d, in sixteenths) of a stone w0 wide and d0 deep, turned a
            // quarter over: its top toward +x, -x, +z or -z
            static (int x, int y, int z, int w, int h, int d) Turn(int x, int y, int z, int w, int h, int d, int w0, int d0, int turn)
            {
                switch (turn)
                {
                    case 0:  return (y, w0 - x - w, z, h, w, d);
                    case 1:  return (-y - h, w0 - x - w, z, h, w, d);
                    case 2:  return (x, d0 - z - d, y, w, d, h);
                    default: return (x, d0 - z - d, -y - h, w, d, h);
                }
            }

            // a flint: a flat slab stepping down to a point at one end (a wedge made of steps)
            public void Flint(Vector3 at, bool alongX, int size)
            {
                at = OnGrid(at);                                     // (so its steps meet whatever the spot)
                // (steps from the thick end: length, width; heights 2, 2, 1, 1 sixteenths)
                // (length, width, height of each step from the thick end, in sixteenths: small 4 long, medium 8, large 13)
                var steps = size == 0 ? new[] { (2, 2, 1), (1, 2, 1), (1, 1, 1) }
                          : size == 1 ? new[] { (2, 3, 2), (2, 3, 2), (2, 2, 1), (1, 1, 1) }   // (7 long - its first step 2, was 3 - 2026-10-30 03:11, user: "make the medium flint slightly smaller")
                          : new[] { (4, 4, 3), (3, 4, 2), (3, 3, 2), (2, 2, 1), (1, 1, 1) };
                int total = 0; foreach (var st in steps) total += st.Item1;
                float x = -(total / 2) * U;                           // (starting on a whole sixteenth, so the steps meet)
                bool first = true;
                foreach (var (l, wd, t) in steps)
                {
                    if (first && size >= 1 && t >= 2)
                    {
                        // the thick back end with one pixel chipped off its top corner (2026-10-26, user: "chip off one of the
                        // pixels on the back of the medium and large flint"): all but its top layer, then that layer in two
                        // pieces round the missing sixteenth - the back corner on the +z (or +x) side (flipped from -z, 02:03:
                        // user: "flip the side it's on")
                        float w0 = -(wd / 2) * U;                                   // (its near side, across)
                        Piece(at, alongX, x, w0, 0, l, wd, t - 1);                  // below the top layer
                        Piece(at, alongX, x + U, w0, t - 1, l - 1, wd, 1);          // the top layer, bar its back sixteenth...
                        Piece(at, alongX, x, w0, t - 1, 1, wd - 1, 1);              // ...and that back sixteenth, bar its corner
                    }
                    else
                    {
                        float mid = x + l * U * 0.5f;
                        var p = alongX ? at + new Vector3(mid, 0f, 0f) : at + new Vector3(0f, 0f, mid);
                        if (alongX) Box(p, l, t, wd); else Box(p, wd, t, l);
                    }
                    first = false;
                    x += l * U;
                }
            }

            // a box of a flint by its corner: `along` from the flint's middle along its length, `across` from it across,
            // `up` sixteenths up; l long, wd wide, t high (all in whole sixteenths)
            void Piece(Vector3 at, bool alongX, float along, float across, int up, int l, int wd, int t)
            {
                float midAlong = along + (l / 2) * U, midAcross = across + (wd / 2) * U;   // (Box takes it back to the corner)
                var p = alongX ? at + new Vector3(midAlong, up * U, midAcross) : at + new Vector3(midAcross, up * U, midAlong);
                if (alongX) Box(p, l, t, wd); else Box(p, wd, t, l);
            }

            // a piece of scrap: a flat plate of sheet metal a sixteenth thick, its outline torn ragged (each row of it chipped back
            // from either end, never past its middle, so it's always one piece); a medium or large one has one long edge bent up (a
            // lip two high), and a rivet or two left standing on it. w long (along x, or z), d deep, in sixteenths.
            public void Scrap(Vector3 at, bool alongX, int size, bool cell)
            {
                at = OnGrid(at);
                if (size >= 1) { PickHead(at, alongX, cell && (Next() & 1) == 0, size == 2 ? PickRows : HalfPickRows); return; }
                if (size >= 0) { PickHead(at, alongX, cell && (Next() & 1) == 0, SmallPickRows); return; }   // (the small one a piece of the pickaxe head too - 2026-10-30 02:56; the torn plate below is no longer reached)   // (the large one an old pickaxe head - 20:07; the medium one half of one, broken through its eye - 20:25)
                // (as an item: small 4 x 3, medium 8 x 4 - long, for its two slots across; the large one is a pickaxe head, PickHead)
                int w = size == 0 ? 3 + (cell ? (int)(Next() % 2) : 1) : size == 1 ? (cell ? 6 + (int)(Next() % 3) : 8) : 9 + (cell ? (int)(Next() % 2) : 1);
                int d = size == 0 ? 3 : size == 1 ? 4 + (cell ? (int)(Next() % 2) : 0) : 4 + (cell ? (int)(Next() % 2) : 1);   // (the large one thinner since 19:59, user: "Lets make the big piece thinner" - 4-5 across; was 6-7)
                int chip = size == 0 ? 1 : 2;                       // (how far a row's ends may be torn back)
                bool lip = size >= 1, lipFar = (Next() & 1) == 0;  // (the bent-up edge: the near or far long side)
                int rivets = size == 0 ? 0 : size == 1 ? (int)(Next() % 2) : 1 + (int)(Next() % 2);
                int x0 = -(w / 2), z0 = -(d / 2);                    // (its corner, in sixteenths from the spot)
                // pointy at one end (19:53, user: "And pointy on one end"): the rows taper in toward its middle at the far end - the
                // outer rows cut back most - to a point one or two rows wide; the near end stays torn and ragged. Lying in a cell it
                // may point either way (flip)
                bool flip = cell && (Next() & 1) == 0;
                int reach = Mathf.Max(1, (d - 1) / 2);                 // (rows from the middle to the edge)
                float half = (d - 1) * 0.5f, step = 0.6f * w / reach;
                for (int j = 0; j < d; j++)
                {
                    bool edge = j == 0 || j == d - 1;
                    int cl = (int)(Next() % (uint)(chip + 1));
                    if (edge && size >= 1) cl = Mathf.Max(cl, 1);   // (the blunt end's corners torn off)
                    int dist = Mathf.FloorToInt(Mathf.Abs(j - half));   // (the middle row - or two - 0: they run out to the point)
                    int cr = Mathf.Min(w - chip - 1, Mathf.FloorToInt(dist * step + 0.5f) + (int)(Next() % 2u));   // (the point)
                    int len = w - cl - cr;
                    int t = lip && j == (lipFar ? d - 1 : 0) ? 2 : 1;
                    int from = x0 + cl;
                    if (flip) from = -from - len;
                    Row(at, alongX, from, z0 + j, len, t);
                }
                // rivets: a sixteenth standing up on the plate, toward its blunt end (never on the lip, a torn end or the point)
                for (int r = 0; r < rivets; r++)
                {
                    int rx = x0 + chip + (int)(Next() % (uint)Mathf.Max(1, (w - 2 * chip) / 2));
                    if (flip) rx = -rx - 1;
                    int rz = z0 + 1 + (int)(Next() % (uint)Mathf.Max(1, d - 2));
                    var p = alongX ? at + new Vector3((rx + 0.5f) * U, U, (rz + 0.5f) * U) : at + new Vector3((rz + 0.5f) * U, U, (rx + 0.5f) * U);
                    Box(p, 1, 1, 1);
                }
            }

            // the large piece of scrap (2026-10-28 20:07, user: "Lets make the large piece look like a pick axe head"; it was a torn plate
            // pointed at one end): a rusted pickaxe head lying on its side - two arms curving down from the middle to points, 13 sixteenths
            // tip to tip, and a raised collar (2 high) round the eye in the middle where the handle went, the eye itself an open hole.
            // Rows across it, top to bottom: '1' plate a sixteenth high, '2' the collar, '.' nothing. flip: the arms curve the other way.
            static readonly string[] PickRows =
            {
                "....22222....",
                ".11112.21111.",
                "111..222..111",
                "11.........11",
                "1...........1",
            };
            // the medium piece (20:25, user: "Lets make the medium piece look simaler to the large piece"): half a pickaxe head - one arm
            // and the collar broken off through the eye (so a Large Scrap beaten apart gives its two halves)
            static readonly string[] HalfPickRows =
            {
                "....222.",
                ".11112.2",
                "111..22.",
                "11......",
                "1.......",
            };
            // the small piece (2026-10-30 02:56, user: "lets make the small scrap metel look like the others some what"; it was a torn plate
            // pointed at one end): a piece of the pickaxe head - an arm's tip curving down to its point, a stub of the collar standing on
            // its broken end (so a Medium Scrap beaten apart gives two of these)
            static readonly string[] SmallPickRows =
            {
                "...2",
                ".112",
                "111.",
                "11..",
                "1...",
            };
            // the scrap plates and blades (2026-11-08 18:02, user: "Lets make more scrap parts plate blade"; chose: found lying around, parts for tools (and melted down), small / medium / large), as the pickaxe-head pieces' rows: '1' a sixteenth
            // high, '2' two (a plate's rivets; a blade's thicker back and its tang), '.' nothing
            static readonly string[] PlateSmall =
            {
                ".1111",
                "11211",
                "11111",
                "1111.",
            };
            // the medium plate half of the large one (2026-11-24 01:00, user: "i meant make the medium plate look like half of a large plate u got it the other way around"): the large's rows cut down the middle, its left six columns -
            // 6 x 8, the cut edge straight (its own 8 x 6 plate till then; the large two of these laid side by side 00:53 - 01:00, put back)
            static readonly string[] PlateMedium =
            {
                "...111",
                "..1211",
                ".11111",
                "111111",
                "111111",
                "111111",
                "121111",
                "111111",
            };
            static readonly string[] PlateLarge =
            {
                "...111111111",
                "..1211111121",
                ".11111111111",
                "111111111111",
                "111111111111",
                "111111111111",
                "121111111121",
                "111111111...",
            };
            static readonly string[] BladeSmall =
            {
                "22222.",
                "111111",
            };
            static readonly string[] BladeMedium =
            {
                "222222222.",
                "1111111111",
                ".11111111.",
            };
            // (the large one larger since 20:55, user: "Lets make the large blade larger" - 20 long with its tang, 5 across; 15 by 4 till then. It
            // reaches past its cell a little either side, lying in the middle of it)
            static readonly string[] BladeLarge =
            {
                ".....22222222222....",
                "22222111111111111...",
                ".....111111111111111",
                ".....11111111111111.",
                "......1111111111....",
            };
            public void ScrapPart(Vector3 at, bool alongX, bool blade, int size, bool cell)
            {
                at = OnGrid(at);
                var rows = blade ? (size == 0 ? BladeSmall : size == 1 ? BladeMedium : BladeLarge) : (size == 0 ? PlateSmall : size == 1 ? PlateMedium : PlateLarge);
                PickHead(at, alongX, cell && (Next() & 1) == 0, rows);
            }
            void PickHead(Vector3 at, bool alongX, bool flip, string[] rows)
            {
                int w = rows[0].Length, x0 = -(w / 2), z0 = -(rows.Length / 2);
                for (int j = 0; j < rows.Length; j++)
                {
                    string row = rows[j];
                    int across = z0 + j;
                    if (flip) across = -across - 1;
                    for (int i = 0; i < w;)
                    {
                        char c = row[i];
                        if (c == '.') { i++; continue; }
                        int k = i; while (k < w && row[k] == c) k++;
                        Row(at, alongX, x0 + i, across, k - i, c == '2' ? 2 : 1);
                        i = k;
                    }
                }
            }

            // one row of a scrap plate: from `from` sixteenths along, `across` across (both from the spot), len long, t high
            void Row(Vector3 at, bool alongX, int from, int across, int len, int t)
            {
                if (len <= 0) return;
                float mid = (from + len / 2) * U, mc = (across + 0.5f) * U;   // (Box takes it back to the corner)
                if (alongX) Box(at + new Vector3(mid, 0f, mc), len, t, 1); else Box(at + new Vector3(mc, 0f, mid), 1, t, len);
            }

            // a stick: a long square rod one sixteenth thick (and one tall), lying along x or z, and
            // maybe a short twig off its side at a right angle
            // a cone lying on its side, along x or z (2026-10-30; redone 17:40, user: "Lets make the pine cones look better" - it was three plain
            // boxes; made of pixels 17:52, user: "The colors are a bit off and theres some texture flikering" - its rings and lips were boxes laid
            // over each other, their faces fighting): a set of pixels (a thirty-second of a block, a texel each), only the faces that show drawn -
            // rings narrowing from a blunt base by its stem to a pointed tip, each from 4 across rounded (its corners cut), and round the middle
            // rings their scales, a lip a pixel long standing a pixel proud - the shingled look. The rings' pixels laid from the left half of its
            // tile (darker), the scales' from the right (lighter). Rings: where it starts along it, how long, how far across, how far across its
            // lip (0 none). A pine's 16 pixels long, 8 across at its scales; a birch pine's 12 and 6
            static readonly int[,] PineRings = { { -6, 2, 4, 0 }, { -4, 2, 6, 8 }, { -2, 2, 6, 8 }, { 0, 2, 6, 8 }, { 2, 2, 4, 6 }, { 4, 2, 2, 4 }, { 6, 1, 2, 0 } };
            static readonly int[,] BirchRings = { { -4, 2, 2, 0 }, { -2, 2, 4, 6 }, { 0, 2, 4, 6 }, { 2, 2, 2, 4 }, { 4, 1, 2, 0 } };
            static bool InRing(int d, int y, int c, float cy)
            {
                float dy = Mathf.Abs(y + 0.5f - cy), dc = Mathf.Abs(c + 0.5f);
                if (d >= 4) return (dy < d * 0.5f && dc < (d - 2) * 0.5f) || (dy < (d - 2) * 0.5f && dc < d * 0.5f);
                return dy < d * 0.5f && dc < d * 0.5f;
            }
            public void Cone(Vector3 at, bool alongX, bool birch)
            {
                at = OnGrid(at);
                var rings = birch ? BirchRings : PineRings;
                int nr = rings.GetLength(0), stemAt = birch ? -6 : -8, dmax = 0, end = int.MinValue;
                for (int i = 0; i < nr; i++) { dmax = Mathf.Max(dmax, Mathf.Max(rings[i, 2], rings[i, 3])); end = Mathf.Max(end, rings[i, 0] + rings[i, 1]); }
                float cy = dmax * 0.5f, y0 = Snap(at.y) + 0.002f;
                int la = end - stemAt, half = dmax / 2;
                // its pixels: -1 none, 0 the cone, 1 its scales - along, up, across (across from -half)
                var vox = new sbyte[la, dmax, dmax];
                for (int a = 0; a < la; a++) for (int y = 0; y < dmax; y++) for (int c = 0; c < dmax; c++) vox[a, y, c] = -1;
                for (int i = 0; i < nr; i++)
                {
                    int a0 = rings[i, 0], len = rings[i, 1], d = rings[i, 2], lip = rings[i, 3];
                    for (int a = a0; a < a0 + len; a++)
                        for (int y = 0; y < dmax; y++)
                            for (int c = -half; c < half; c++)
                            {
                                if (InRing(d, y, c, cy)) vox[a - stemAt, y, c + half] = 0;
                                else if (lip > 0 && a == a0 && InRing(lip, y, c, cy)) vox[a - stemAt, y, c + half] = 1;
                            }
                }
                int sy = Mathf.FloorToInt(cy - 0.5f);
                vox[0, sy, half - 1] = 0; vox[1, sy, half - 1] = 0;   // (its stem: a pixel thick)
                var keep = rect;
                var origin = new Vector3(at.x, y0, at.z);
                for (int a = 0; a < la; a++)
                    for (int y = 0; y < dmax; y++)
                        for (int c = 0; c < dmax; c++)
                        {
                            int part = vox[a, y, c];
                            if (part < 0) continue;
                            rect = part == 0 ? new Vector4(keep.x, keep.y, (keep.x + keep.z) * 0.5f, keep.w) : new Vector4((keep.x + keep.z) * 0.5f, keep.y, keep.z, keep.w);
                            // the pixel in blocks, turned to lie along z if it does
                            float pa = a + stemAt, pc = c - half;
                            var lo = origin + (alongX ? new Vector3(pa, y, pc) : new Vector3(pc, y, pa)) / 32f;
                            var hi = lo + Vector3.one / 32f;
                            for (int f = 0; f < 6; f++)
                            {
                                // f: 0 top, 1 -z, 2 +z, 3 -x, 4 +x, 5 bottom (in the world) - its neighbour that way in the cone's own pixels
                                int wx = f == 3 ? -1 : f == 4 ? 1 : 0, wy = f == 0 ? 1 : f == 5 ? -1 : 0, wz = f == 1 ? -1 : f == 2 ? 1 : 0;
                                int na = a + (alongX ? wx : wz), ny = y + wy, nc = c + (alongX ? wz : wx);
                                bool open = na < 0 || na >= la || ny < 0 || ny >= dmax || nc < 0 || nc >= dmax || vox[na, ny, nc] < 0;
                                if (open) PixelFace(lo, hi, f);
                            }
                        }
                rect = keep;
            }

            // one face of a box between two corners, in blocks, not snapped to the sixteenths (a cone's pixels - 2026-10-30):
            // f 0 top, 1 -z, 2 +z, 3 -x, 4 +x, 5 bottom
            void PixelFace(Vector3 lo, Vector3 hi, int f)
            {
                float x0 = lo.x, y0 = lo.y, z0 = lo.z, x1 = hi.x, y1 = hi.y, z1 = hi.z;
                switch (f)
                {
                    case 0: Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0)); break;
                    case 1: Quad(new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y0, z0)); break;
                    case 2: Quad(new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), new Vector3(x0, y0, z1)); break;
                    case 3: Quad(new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), new Vector3(x0, y0, z0)); break;
                    case 4: Quad(new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x1, y0, z1)); break;
                    default: Quad(new Vector3(x0, y0, z1), new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1)); break;
                }
            }

            public void Stick(Vector3 at, int len, int thick, bool alongX, bool twig)
            {
                at = OnGrid(at);
                grain = alongX ? Vector3.right : Vector3.forward;          // (the bark's grain along the stick)
                if (alongX) Box(at, len, thick, thick); else Box(at, thick, thick, len);
                grain = Vector3.zero;
                if (!twig) return;
                // a twig off one side, at a right angle, starting right at the stick's edge (worked in whole
                // sixteenths, so it touches whatever the stick's thickness)
                int off = (int)(Next() % 5) - 2, tl = 3 + (int)(Next() % 2), side = (Next() & 1) == 0 ? 1 : -1;
                float across = alongX ? at.z : at.x;
                float edge = side > 0 ? across + (thick - thick / 2) * U : across - (thick / 2) * U;   // (the stick's side face)
                float start = side > 0 ? edge : edge - tl * U;                                         // (the twig's near end)
                float mid = start + (tl / 2) * U;                                                      // (so Box puts it back at start)
                var t = alongX ? new Vector3(at.x + off * U, at.y, mid) : new Vector3(mid, at.y, at.z + off * U);
                grain = alongX ? Vector3.forward : Vector3.right;          // (the twig's along the twig)
                if (alongX) Box(t, 1, 1, tl); else Box(t, tl, 1, 1);
                grain = Vector3.zero;
            }
        }
    }
}
