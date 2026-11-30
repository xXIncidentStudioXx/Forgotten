using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A stair's shape (2026-10-26, user: "let's have 2 and 3 crude planks make half and stair blocks respectively"; chose: the
    /// steps rise away from you, turned four ways by where you look, and hung upside down under a ceiling or on an underside):
    /// a half block across the whole bottom of its cell - the step - and a half block along its back, on top of it - the rise.
    /// Upside down it's the same turned over: the half block across the top, the rise under it at the back.
    /// <para>Made as quads once, for each of the eight ways (four facings, upright or upside down): what the chunk mesher, the
    /// placing ghost and a dropped stair are all drawn from - each face's texture laid as it is on a whole block (cut, not
    /// squashed), so a stair's faces line up with the blocks beside it. Read-only after it's made: safe off the main thread.</para>
    /// </summary>
    public static class StairShape
    {
        public struct Quad
        {
            public int face;             // which way it faces: 0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z (as Chunk.Dirs)
            public Vector3 c0, c1, c2, c3;   // its corners in the cell (0 - 1), as Chunk.FaceCorners winds a whole face
            public Vector2 u0, u1, u2, u3;   // and their texture places
            public bool inner;           // inside the cell (the step's top, the riser): lit by its own cell, never hidden by a neighbour
            public sbyte look;           // whose texture it takes: 0 its own face's; else face look - 1's (a crude box's rope undersides take the side texture's rope) (2026-11-09 03:28, user: "it looks like the corner ropes tops and bottems are wood")
        }

        static readonly Quad[][] table = Make();

        /// <summary>The quads of a stair facing this way (0 +z, 1 +x, 2 -z, 3 -x: where its high back is), upside down or not.</summary>
        public static Quad[] QuadsFor(int facing, bool upsideDown) => table[(facing & 3) + (upsideDown ? 4 : 0)];

        /// <summary>Its two boxes in the cell (0 - 1): the step (the whole half across) and the rise (the back half on it).</summary>
        public static void Boxes(int facing, bool upsideDown, out Vector3 stepLo, out Vector3 stepHi, out Vector3 riseLo, out Vector3 riseHi)
        {
            float sy0 = upsideDown ? 0.5f : 0f, ry0 = upsideDown ? 0f : 0.5f;
            stepLo = new Vector3(0f, sy0, 0f); stepHi = new Vector3(1f, sy0 + 0.5f, 1f);
            Back(facing, out float x0, out float x1, out float z0, out float z1);
            riseLo = new Vector3(x0, ry0, z0); riseHi = new Vector3(x1, ry0 + 0.5f, z1);
        }

        /// <summary>The back half of the cell (where the rise is) across x and z, for a facing.</summary>
        public static void Back(int facing, out float x0, out float x1, out float z0, out float z1)
        {
            x0 = 0f; x1 = 1f; z0 = 0f; z1 = 1f;
            switch (facing & 3)
            {
                case 0: z0 = 0.5f; break;
                case 1: x0 = 0.5f; break;
                case 2: z1 = 0.5f; break;
                default: x1 = 0.5f; break;
            }
        }

        /// <summary>How high a stair stands (of its cell) under a footprint x0..x1, z0..z1 (in the cell, 0 - 1): all the way
        /// over its back, half over its step. An upside-down one is taken as whole (its gap under the top half is too low to
        /// stand in).</summary>
        public static float TopOver(int facing, bool upsideDown, float x0, float x1, float z0, float z1)
        {
            if (upsideDown) return 1f;
            Back(facing, out float bx0, out float bx1, out float bz0, out float bz1);
            const float E = 0.0005f;
            bool over = x1 > bx0 + E && x0 < bx1 - E && z1 > bz0 + E && z0 < bz1 - E;
            return over ? 1f : 0.5f;
        }

        // a face's texture place at a point of the cell, as Chunk.FaceUVs lays it on a whole block's face (unturned)
        public static Vector2 FaceUV(int f, Vector3 p)
        {
            switch (f)
            {
                case 0: return new Vector2(p.z, p.y);
                case 1: return new Vector2(1f - p.z, p.y);
                case 2: return new Vector2(p.x, p.z);
                case 3: return new Vector2(1f - p.x, p.z);
                case 4: return new Vector2(1f - p.x, p.y);
                default: return new Vector2(p.x, p.y);
            }
        }

        static Quad[][] Make()
        {
            // facing 0 (its back toward +z), upright: (face, lo, hi, inner)
            var canon = new (int f, Vector3 lo, Vector3 hi, bool inner)[]
            {
                (3, new Vector3(0, 0, 0),      new Vector3(1, 0, 1),      false),   // under
                (2, new Vector3(0, 1, 0.5f),   new Vector3(1, 1, 1),      false),   // the rise's top
                (2, new Vector3(0, 0.5f, 0),   new Vector3(1, 0.5f, 0.5f), true),   // the step's top
                (5, new Vector3(0, 0.5f, 0.5f), new Vector3(1, 1, 0.5f),  true),    // the riser
                (5, new Vector3(0, 0, 0),      new Vector3(1, 0.5f, 0),   false),   // the step's front
                (4, new Vector3(0, 0, 1),      new Vector3(1, 1, 1),      false),   // the back
                (0, new Vector3(1, 0, 0),      new Vector3(1, 0.5f, 1),   false),   // the sides: the step's part ...
                (0, new Vector3(1, 0.5f, 0.5f), new Vector3(1, 1, 1),     false),   // ... and the rise's
                (1, new Vector3(0, 0, 0),      new Vector3(0, 0.5f, 1),   false),
                (1, new Vector3(0, 0.5f, 0.5f), new Vector3(0, 1, 1),     false),
            };
            var all = new Quad[8][];
            for (int v = 0; v < 8; v++)
            {
                int facing = v & 3; bool flip = v >= 4;
                var qs = new Quad[canon.Length];
                for (int i = 0; i < canon.Length; i++)
                {
                    var (f, lo, hi, inner) = canon[i];
                    Vector3 a = Turn(lo, facing, flip), b = Turn(hi, facing, flip);
                    Vector3 n = TurnDir(Chunk.Dirs[f], facing, flip);
                    int nf = FaceOf(n);
                    Vector3 mn = Vector3.Min(a, b), mx = Vector3.Max(a, b), size = mx - mn;
                    var q = new Quad { face = nf, inner = inner };
                    Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[nf, k]]; return mn + Vector3.Scale(c, size); }
                    q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                    q.u0 = FaceUV(nf, q.c0); q.u1 = FaceUV(nf, q.c1); q.u2 = FaceUV(nf, q.c2); q.u3 = FaceUV(nf, q.c3);
                    qs[i] = q;
                }
                all[v] = qs;
            }
            return all;
        }

        // a point of the cell turned from facing 0 to this facing (about the cell's upright middle), and turned over if upside down
        static Vector3 Turn(Vector3 p, int facing, bool flip)
        {
            float x = p.x, z = p.z;
            for (int k = 0; k < facing; k++) { float nx = z, nz = 1f - x; x = nx; z = nz; }   // (+z round to +x)
            return new Vector3(x, flip ? 1f - p.y : p.y, z);
        }

        static Vector3 TurnDir(Vector3Int d, int facing, bool flip)
        {
            float x = d.x, z = d.z;
            for (int k = 0; k < facing; k++) { float nx = z, nz = -x; x = nx; z = nz; }
            return new Vector3(x, flip ? -d.y : d.y, z);
        }

        static int FaceOf(Vector3 n)
        {
            if (n.x > 0.5f) return 0; if (n.x < -0.5f) return 1;
            if (n.y > 0.5f) return 2; if (n.y < -0.5f) return 3;
            return n.z > 0.5f ? 4 : 5;
        }
    }
}

namespace Forgotten.Blocks
{
    /// <summary>
    /// A half block's ways (2026-10-26, user: "for half blocks let's hit R to flip them to stand upright and have the ability to
    /// place them on the upper and lower half of a block"): which half of its cell it fills - its spot: 0 the bottom (as made),
    /// 1 the top, 2 - 5 standing upright in the +z, +x, -z, -x half. One box; its quads made once for each spot, drawn as
    /// StairShape's are (the faces on the cell's edges outside, the one across its middle inside). Spot 0 is drawn by the chunk
    /// mesher's own short-block path, as before.
    /// </summary>
    public static class HalfShape
    {
        static readonly StairShape.Quad[][] table = Make();

        public static StairShape.Quad[] QuadsFor(int spot) => table[Mathf.Clamp(spot, 0, 5)];

        /// <summary>The box a half in this spot fills, in its cell (0 - 1).</summary>
        public static void Box(int spot, out Vector3 lo, out Vector3 hi)
        {
            lo = Vector3.zero; hi = Vector3.one;
            switch (spot)
            {
                case 0: hi.y = 0.5f; break;
                case 1: lo.y = 0.5f; break;
                case 2: lo.z = 0.5f; break;
                case 3: lo.x = 0.5f; break;
                case 4: hi.z = 0.5f; break;
                default: hi.x = 0.5f; break;
            }
        }

        /// <summary>Which way the empty half of the cell is from the filled one: a half put against that face makes the full block.</summary>
        public static Vector3Int OpenDir(int spot)
        {
            switch (spot)
            {
                case 0: return Vector3Int.up;
                case 1: return Vector3Int.down;
                case 2: return new Vector3Int(0, 0, -1);
                case 3: return Vector3Int.left;
                case 4: return new Vector3Int(0, 0, 1);
                default: return Vector3Int.right;
            }
        }

        /// <summary>The spot that fills the rest of the cell.</summary>
        public static int Complement(int spot) => spot <= 1 ? 1 - spot : 2 + ((spot - 2 + 2) & 3);

        /// <summary>The upright spot whose half is toward this facing (0 +z, 1 +x, 2 -z, 3 -x).</summary>
        public static int UprightToward(int facing) => 2 + (facing & 3);

        /// <summary>How high it stands (of its cell) under a footprint in the cell (0 - 1): half for the bottom, whole for the top
        /// (taken as whole: too low to stand under), and for an upright one whole where the footprint is over it, nothing where not.</summary>
        public static float TopOver(int spot, float x0, float x1, float z0, float z1)
        {
            if (spot == 0) return 0.5f;
            if (spot == 1) return 1f;
            Box(spot, out var lo, out var hi);
            const float E = 0.0005f;
            return x1 > lo.x + E && x0 < hi.x - E && z1 > lo.z + E && z0 < hi.z - E ? 1f : 0f;
        }

        static StairShape.Quad[][] Make()
        {
            var all = new StairShape.Quad[6][];
            for (int spot = 0; spot < 6; spot++)
            {
                Box(spot, out var lo, out var hi);
                var size = hi - lo;
                var qs = new StairShape.Quad[6];
                for (int f = 0; f < 6; f++)
                {
                    var d = Chunk.Dirs[f];
                    int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                    float plane = (d[ax] > 0 ? hi : lo)[ax];
                    var q = new StairShape.Quad { face = f, inner = d[ax] > 0 ? plane < 1f : plane > 0f };
                    Vector3 C(int k)
                    {
                        var p = lo + Vector3.Scale(Chunk.Corners[Chunk.FaceCorners[f, k]], size);
                        p[ax] = plane;
                        return p;
                    }
                    q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                    q.u0 = StairShape.FaceUV(f, q.c0); q.u1 = StairShape.FaceUV(f, q.c1); q.u2 = StairShape.FaceUV(f, q.c2); q.u3 = StairShape.FaceUV(f, q.c3);
                    qs[f] = q;
                }
                all[spot] = qs;
            }
            return all;
        }
    }

    /// <summary>
    /// A crude crafting table's shape. Since 2026-11-08 02:53 (user: "ok i like the chests lets make the crafting table take after it"; chose: a
    /// detailed model, box-style textures, its items still on the worktop) built as the crude box is: a framed worktop a little in from the cell's
    /// edges, its 3 x 3 grid of places sunk into it (where they always were - TableStore lays what's on them there), on four legs of split wood
    /// (no rope on them since 03:01, user: "get rid of the rope and it good"), a board apron round under the worktop, and low stretchers between the legs. In sixteenths:
    /// <code>
    ///   worktop     1 - 15 across, 11 - 13.5 up; over it the raised frame and lines to 14, the nine places (3 x 3 at 2.5, 6.5, 10.5) sunk to 13.5
    ///   legs        1.5 - 3 / 13 - 14.5 at each corner, 0 - 11 up
    ///   apron       9 - 11 up, 1 thick: x 3 - 13 at z 2 - 3 / 13 - 14; z 3 - 13 at x 2 - 3 / 13 - 14
    ///   stretchers  along x at z 1.75 - 2.75 / 13.25 - 14.25, 2 - 3.5 up; along z at x 1.75 - 2.75 / 13.25 - 14.25, 4.25 - 5.75 up
    /// </code>
    /// (Two sixteenths lower all over since 03:06, user: "ok lets make the crafting table just a little taller than the chest": its top at 14,
    /// the chest's lid at 12 - it stood 16 tall.) Its textures are laid out for it (Claude's table2/maketable.py; two texels a sixteenth) - see UV. (2026-10-27 - 11-08 it was a worktop
    /// across the whole cell, 3 thick, on four plain legs with bars between near the floor.) Not turned. Made once; read-only (safe off the main thread).
    /// </summary>
    public static class TableShape
    {
        /// <summary>The places' floor, in sixteenths up the cell: what's on the table is set on it (TableStore). 15.5 till 2026-11-08 03:06.</summary>
        public const float FloorSixteenths = 13.5f;
        const int Top = 0, Leg = 1, ApronX = 3, ApronZ = 4, StrX = 5, StrZ = 6;
        static readonly (Vector3 lo, Vector3 hi, int kind)[] parts = Parts();
        static (Vector3, Vector3, int)[] Parts()
        {
            var p = new List<(Vector3, Vector3, int)>();
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int kind) => p.Add((new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f, kind));
            const float Floor = FloorSixteenths;
            Add(1f, 11f, 1f, 15f, Floor, 15f, Top);
            float[,] lines = { { 1f, 2.5f }, { 5.5f, 6.5f }, { 9.5f, 10.5f }, { 13.5f, 15f } };
            for (int i = 0; i < 4; i++) Add(1f, Floor, lines[i, 0], 15f, 14f, lines[i, 1], Top);   // (the frame's and lines' rows across)
            foreach (float z in new[] { 2.5f, 6.5f, 10.5f })
                for (int i = 0; i < 4; i++) Add(lines[i, 0], Floor, z, lines[i, 1], 14f, z + 3f, Top);   // (and between the places along each row)
            foreach (float x in new[] { 1.5f, 13f })
                foreach (float z in new[] { 1.5f, 13f })
                    Add(x, 0f, z, x + 1.5f, 11f, z + 1.5f, Leg);   // (lashed with rope three times till 03:01, user: "get rid of the rope and it good")
            Add(3f, 9f, 2f, 13f, 11f, 3f, ApronX); Add(3f, 9f, 13f, 13f, 11f, 14f, ApronX);
            Add(2f, 9f, 3f, 3f, 11f, 13f, ApronZ); Add(13f, 9f, 3f, 14f, 11f, 13f, ApronZ);
            Add(3f, 2f, 1.75f, 13f, 3.5f, 2.75f, StrX); Add(3f, 2f, 13.25f, 13f, 3.5f, 14.25f, StrX);
            Add(1.75f, 4.25f, 3f, 2.75f, 5.75f, 13f, StrZ); Add(13.25f, 4.25f, 3f, 14.25f, 5.75f, 13f, StrZ);
            return p.ToArray();
        }
        /// <summary>Its quads, as a stair's (StairShape.Quad).</summary>
        public static readonly StairShape.Quad[] Quads = Make();

        static StairShape.Quad[] Make()
        {
            var all = new List<StairShape.Quad>();
            foreach (var (lo, hi, kind) in parts)
            {
                Vector3 size = hi - lo;
                for (int f = 0; f < 6; f++)
                {
                    if (kind == Top && f == 3 && lo.y > 0.9f) continue;                          // (a raised piece's underside: on the worktop)
                    if ((kind == Leg || kind == ApronX || kind == ApronZ) && f == 2) continue;   // (under the worktop)
                    if ((kind == ApronX || kind == StrX) && f <= 1) continue;                    // (their ends: against the legs)
                    if ((kind == ApronZ || kind == StrZ) && f >= 4) continue;
                    var d = Chunk.Dirs[f];
                    int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                    bool pos = d.x + d.y + d.z > 0;
                    float plane = pos ? hi[ax] : lo[ax];
                    var q = new StairShape.Quad { face = f, inner = pos ? plane < 0.9999f : plane > 0.0001f };
                    Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[f, k]]; return lo + Vector3.Scale(c, size); }
                    q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                    Vector2 U(Vector3 c) => UV(kind, f, c, lo, hi, plane);
                    q.u0 = U(q.c0); q.u1 = U(q.c1); q.u2 = U(q.c2); q.u3 = U(q.c3);
                    all.Add(q);
                }
            }
            return all.ToArray();
        }

        // where a corner lands on its texture (two texels a sixteenth; v up from the picture's foot). The side texture, rows from the top:
        //   0 - 5 the worktop's edge; 6 - 9 the apron (x 6 - 26); x 0 - 2 and 29 - 31, rows 6 - 31, the left and right legs (the mixed table's
        //   left legs pine, its right birch); 24 - 26 a stretcher (x 6 - 26); 29 - 30 the dark of a place's walls.
        // The top texture is the worktop from above, as on a whole block (its frame, the nine places dark, the lines between); its outer two
        // texels, the frame's outer strip, are the stretchers' tops, the grain along each. Undersides as a whole block's.
        static Vector2 UV(int kind, int f, Vector3 c, Vector3 lo, Vector3 hi, float plane)
        {
            const float T = 1f / 32f;
            if (f == 3) return StairShape.FaceUV(f, c);
            bool side = f != 2;
            float along = f <= 1 ? c.z - lo.z : c.x - lo.x;
            float up = c.y - lo.y;
            switch (kind)
            {
                case Top:
                    if (!side) return StairShape.FaceUV(f, c);
                    if (Mathf.Abs(plane - 1f / 16f) < 0.0001f || Mathf.Abs(plane - 15f / 16f) < 0.0001f) return new Vector2(StairShape.FaceUV(f, c).x, c.y + 2f / 16f);   // (its edge)
                    return new Vector2(StairShape.FaceUV(f, c).x, T + (c.y - FloorSixteenths / 16f));   // (a place's wall: the dark)
                case Leg: return new Vector2((lo.x > 0.5f ? 29f * T : 0f) + along, c.y + 2f / 16f);
                case ApronX: case ApronZ: return new Vector2(6f * T + along, 22f * T + up);
                default:   // (a stretcher)
                    if (side) return new Vector2(6f * T + along, 5f * T + up);
                    if (kind == StrX) return new Vector2(c.x, 1f - (c.z - lo.z) / (hi.z - lo.z) * 2f * T);
                    return new Vector2((c.x - lo.x) / (hi.x - lo.x) * 2f * T, c.z);
            }
        }
    }
}

namespace Forgotten.Blocks
{
    /// <summary>
    /// The Crude Furnace's shape (2026-11-07 19:49, user: "Lets give it an interior to put fire and items in it and lets not have it be a full
    /// block and a bit rounded at the top"): a hearth of gravel and stone a little in from the cell's edges, three walls and a front with a wide
    /// arched mouth round a hollow inside (8 x 7 x 8 sixteenths, a bed of ash on its floor), and over it a dome stepped in toward a chimney's
    /// nub. Facing 0 (looked +z as it was put down) its mouth is toward -z; turned four ways as a stair is. All in sixteenths:
    /// <code>
    ///   hearth 1 - 15 across, 0 - 3 up        walls 2 - 4 / 12 - 14 / back 12 - 14, 3 - 10 up     mouth 4 - 12 across, 3 - 8 up
    ///   ash bed 4 - 12, 3 - 3.25              dome 2.5 - 13.5 (10 - 11.5), 3.5 - 12.5 (- 12.5), 5 - 11 (- 13.5), nub 6.5 - 9.5 (- 14.25)
    /// </code>
    /// <para>Every face's texture laid as on a whole block (StairShape.FaceUV) - the side's stones, the top's clay cap and its sooty smoke hole -
    /// but the faces that look into the hollow: the walls' inner faces on the side texture's top four rows (soot-blackened stone, which no outer
    /// face reaches: the shape is 14.25 sixteenths tall), the ash bed's top on the top texture's sooty middle, the roof's underside on its black
    /// hole. Only the hearth's underside is on the cell's edge (hidden against an opaque block); the rest is inside it. Claude's furnace/shape.py
    /// draws the same. Read-only: safe off the main thread.</para>
    /// </summary>
    public static class FurnaceShape
    {
        /// <summary>The ash bed's top, inside: where the fire and what's in the furnace lie (of a block).</summary>
        public const float FloorY = 3.25f / 16f;
        /// <summary>Where in the hollow (facing 0, of a block) the fire is, and where what's being worked lies - behind it.</summary>
        public static readonly Vector3 FireAt = new Vector3(0.5f, FloorY, 6.5f / 16f), WorkAt = new Vector3(0.5f, FloorY, 10f / 16f);
        // (the hollow: 4 - 12 across and back, 3 - 10 up - its faces no longer told apart, 2026-11-10)
        const float E = 0.0001f;
        static readonly (Vector3 lo, Vector3 hi)[] parts =
        {
            P(1f, 0f, 1f, 15f, 3f, 15f),                                              // the hearth
            P(2f, 3f, 2f, 4f, 10f, 14f), P(12f, 3f, 2f, 14f, 10f, 14f), P(4f, 3f, 12f, 12f, 10f, 14f),   // the walls: left, right, back
            P(4f, 7f, 2f, 5f, 8f, 4f), P(11f, 7f, 2f, 12f, 8f, 4f), P(4f, 8f, 2f, 12f, 10f, 4f),         // the mouth: its arch's corners, the lintel
            P(4f, 3f, 4f, 12f, 3.25f, 12f),                                           // the bed of ash inside (parts[Ash])
            // the dome, stepped in, and the chimney on it - each layer a ring round the smoke hole, a square shaft (Hole0 - Hole1 across
            // and back) open from the chimney's top down into the hollow (2026-11-10 20:49, user: "lets put a hole on the top"; till then
            // solid, the hole only painted on the top texture, and the chimney a nub 6.5 - 9.5, 13.5 - 14.25 up)
            R(2.5f, 10f, 2.5f, 13.5f, 11.5f, 13.5f, 0), R(2.5f, 10f, 2.5f, 13.5f, 11.5f, 13.5f, 1), R(2.5f, 10f, 2.5f, 13.5f, 11.5f, 13.5f, 2), R(2.5f, 10f, 2.5f, 13.5f, 11.5f, 13.5f, 3),
            R(3.5f, 11.5f, 3.5f, 12.5f, 12.5f, 12.5f, 0), R(3.5f, 11.5f, 3.5f, 12.5f, 12.5f, 12.5f, 1), R(3.5f, 11.5f, 3.5f, 12.5f, 12.5f, 12.5f, 2), R(3.5f, 11.5f, 3.5f, 12.5f, 12.5f, 12.5f, 3),
            R(5f, 12.5f, 5f, 11f, 13.5f, 11f, 0), R(5f, 12.5f, 5f, 11f, 13.5f, 11f, 1), R(5f, 12.5f, 5f, 11f, 13.5f, 11f, 2), R(5f, 12.5f, 5f, 11f, 13.5f, 11f, 3),
            R(5.5f, 13.5f, 5.5f, 10.5f, 14.5f, 10.5f, 0), R(5.5f, 13.5f, 5.5f, 10.5f, 14.5f, 10.5f, 1), R(5.5f, 13.5f, 5.5f, 10.5f, 14.5f, 10.5f, 2), R(5.5f, 13.5f, 5.5f, 10.5f, 14.5f, 10.5f, 3),
        };
        const int Ash = 7;
        /// <summary>The smoke hole through the top, across and back (sixteenths).</summary>
        public const float Hole0 = 6.5f, Hole1 = 9.5f;
        static (Vector3, Vector3) P(float x0, float y0, float z0, float x1, float y1, float z1) => (new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f);
        // one of the four pieces of a layer's ring round the hole: 0 the front strip, 1 the back strip, 2 left of the hole, 3 right of it
        static (Vector3, Vector3) R(float x0, float y0, float z0, float x1, float y1, float z1, int k) =>
            k == 0 ? P(x0, y0, z0, x1, y1, Hole0) : k == 1 ? P(x0, y0, Hole1, x1, y1, z1) : k == 2 ? P(x0, y0, Hole0, Hole0, y1, Hole1) : P(Hole1, y0, Hole0, x1, y1, Hole1);

        static readonly StairShape.Quad[][] table = Make();
        /// <summary>Its quads facing this way (0 +z, 1 +x, 2 -z, 3 -x: the way you looked putting it down - its mouth toward you).</summary>
        public static StairShape.Quad[] QuadsFor(int facing) => table[facing & 3];

        /// <summary>A point of the cell (facing 0's) where it is with the furnace turned to this facing.</summary>
        public static Vector3 Turn(Vector3 p, int facing)
        {
            float x = p.x, z = p.z;
            for (int k = 0; k < (facing & 3); k++) { float nx = z, nz = 1f - x; x = nx; z = nz; }
            return new Vector3(x, p.y, z);
        }
        static Vector3 TurnDir(Vector3Int d, int facing)
        {
            float x = d.x, z = d.z;
            for (int k = 0; k < (facing & 3); k++) { float nx = z, nz = -x; x = nx; z = nz; }
            return new Vector3(x, d.y, z);
        }
        static int FaceOf(Vector3 n)
        {
            if (n.x > 0.5f) return 0; if (n.x < -0.5f) return 1;
            if (n.y > 0.5f) return 2; if (n.y < -0.5f) return 3;
            return n.z > 0.5f ? 4 : 5;
        }

        static StairShape.Quad[][] Make()
        {
            var all = new StairShape.Quad[4][];
            for (int v = 0; v < 4; v++)
            {
                var qs = new List<StairShape.Quad>();
                for (int pi = 0; pi < parts.Length; pi++)
                    for (int f = 0; f < 6; f++)
                    {
                        var (lo, hi) = parts[pi];
                        var d = Chunk.Dirs[f];
                        int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                        bool pos = d.x + d.y + d.z > 0;
                        Vector3 a = lo, b = hi;
                        if (pos) a[ax] = hi[ax]; else b[ax] = lo[ax];
                        // the ash bed's top takes the top texture's sooty middle; every other face inside - the walls, the roof's underside, the
                        // shaft - its own place on the outside's textures, as the outside's faces (2026-11-10 20:49, user: "fix the interior textures
                        // to match the outside": the inner walls had the side texture's dark top strip stretched down them, the roof the hole)
                        bool ash = pi == Ash && f == 2;
                        Vector3 ta = Turn(a, v), tb = Turn(b, v);
                        Vector3 mn = Vector3.Min(ta, tb), mx = Vector3.Max(ta, tb), size = mx - mn;
                        int nf = FaceOf(TurnDir(d, v));
                        bool edge = (nf == 0 && mx.x > 1f - E) || (nf == 1 && mn.x < E) || (nf == 2 && mx.y > 1f - E) || (nf == 3 && mn.y < E) || (nf == 4 && mx.z > 1f - E) || (nf == 5 && mn.z < E);
                        var q = new StairShape.Quad { face = nf, inner = !edge };
                        Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[nf, k]]; return mn + Vector3.Scale(c, size); }
                        q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                        Vector2 U(Vector3 c)
                        {
                            if (!ash) return StairShape.FaceUV(nf, c);
                            return new Vector2(0.3f + 0.4f * (c.x - mn.x) / Mathf.Max(E, size.x), 0.3f + 0.4f * (c.z - mn.z) / Mathf.Max(E, size.z));
                        }
                        q.u0 = U(q.c0); q.u1 = U(q.c1); q.u2 = U(q.c2); q.u3 = U(q.c3);
                        qs.Add(q);
                    }
                all[v] = qs.ToArray();
            }
            return all;
        }
    }
}

namespace Forgotten.Blocks
{
    /// <summary>
    /// The crude boxes' shape (2026-11-08 00:58, user: "ok lets make the crude box not take up a full blockand mor detaled"): no longer a
    /// whole block - a chest of boards 12 x 9 x 12 sixteenths standing on two runners, held at its corners by upright posts of split wood that
    /// reach down to the ground, each post lashed round with rope twice; a lid over it a little wider, two thick, with its two rope straps
    /// raised over it and down its front and back. All of it in its own wood (Crude_Box_ / Crude_Birch_Box_ / Crude_Mixed_Box_ Side and Top,
    /// laid out for this shape since 2026-11-08 02:04 - see UV). In sixteenths:
    /// <code>
    ///   runners  2.5 - 13.5 along x, under the body at z 2.5 - 4 and 12 - 13.5, 0 - 1 up
    ///   body     2 - 14 across, 1 - 10 up
    ///   posts    1.5 - 3 / 13 - 14.5 at each corner, 0 - 10 up; lashed at 1.5 - 2.5 and 7.5 - 8.5 (1.25 - 3.25)
    ///   lid      1.5 - 14.5 across, 10 - 12 up
    ///   straps   x 5.1 - 6.2 and 10 - 11.1, 0.4 proud over the lid and down its front and back edges
    /// </code>
    /// Not turned: the same every way. Made once; read-only after (safe off the main thread).
    /// </summary>
    public static class BoxShape
    {
        const int Body = 0, Post = 1, Ring = 2, Lid = 3, Runner = 4, Strap = 5, StrapDrop = 6, Wall = 7, Floor = 8, Tuck = 9;
        // open (2026-11-08 02:11, user: "ok lets make it open and look at it ui"): the body a hollow - four walls a sixteenth thick round a
        // floor a sixteenth up - and no lid on it (the lid's its own mesh then, LidQuads, swung up on its hinge by BoxLidView)
        static (Vector3, Vector3, int)[] Parts(bool open)
        {
            var p = new List<(Vector3, Vector3, int)>();
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int kind) => p.Add((new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f, kind));
            Add(2.5f, 0f, 2.5f, 13.5f, 1f, 4f, Runner); Add(2.5f, 0f, 12f, 13.5f, 1f, 13.5f, Runner);
            if (!open) Add(2f, 1f, 2f, 14f, 10f, 14f, Body);
            else
            {
                Add(2f, 1f, 2f, 14f, 10f, 3f, Wall); Add(2f, 1f, 13f, 14f, 10f, 14f, Wall);
                Add(2f, 1f, 3f, 3f, 10f, 13f, Wall); Add(13f, 1f, 3f, 14f, 10f, 13f, Wall);
                Add(3f, 1f, 3f, 13f, 2f, 13f, Floor);
            }
            foreach (float x in new[] { 1.5f, 13f })
                foreach (float z in new[] { 1.5f, 13f })
                {
                    Add(x, 0f, z, x + 1.5f, 10f, z + 1.5f, Post);
                    Add(x - 0.25f, 1.5f, z - 0.25f, x + 1.75f, 2.5f, z + 1.75f, Ring);
                    Add(x - 0.25f, 7.5f, z - 0.25f, x + 1.75f, 8.5f, z + 1.75f, Ring);
                }
            if (!open) AddLid(p);
            return p.ToArray();
        }
        static void AddLid(List<(Vector3, Vector3, int)> p)
        {
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int kind) => p.Add((new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f, kind));
            Add(1.5f, 10f, 1.5f, 14.5f, 12f, 14.5f, Lid);
            // (each strap exactly over its painted stripe - the top texture's x 9 - 11 and 21 - 23, of the lid's 13 sixteenths from 1.5 - so none of the
            //  paint shows beside it: 2026-11-11 02:03, user: "the line marks were ther is rope texture bleeding over on the lid" - they stood at 5.1 and
            //  10, 1.1 wide, a sliver of the stripe left beside each)
            const float W = 13f * 3f / 32f;
            foreach (float x in new[] { 1.5f + 13f * 9f / 32f, 1.5f + 13f * 21f / 32f })
            {
                Add(x, 12f, 1.25f, x + W, 12.3f, 14.75f, Strap);   // (0.3 proud over the lid - 0.4 till 2026-11-09 03:34)
                // (the rope over the lid's edge, down its front and back and tucked under it - 2026-11-09 03:23, user: "the rope on the crude crate is
                // kind of messed up": till then each drop hung on below the lid, standing off the body in the air, and its sides took a squashed
                // piece of the rope)
                // (the drops stop under the strap, at 12: up to 12.3 till 2026-11-11 02:03, user: "the curcel is texture flickering" - the strap's end and the
                //  drop's front, and their sides, lay in the same planes where it bends over the lid's edge, and fought)
                Add(x, 9.75f, 1.25f, x + W, 12f, 1.5f, StrapDrop); Add(x, 9.75f, 14.5f, x + W, 12f, 14.75f, StrapDrop);
                Add(x, 9.75f, 1.5f, x + W, 10f, 2.25f, Tuck); Add(x, 9.75f, 13.75f, x + W, 10f, 14.5f, Tuck);
            }
        }
        /// <summary>Its quads, as a stair's (StairShape.Quad): shut.</summary>
        public static readonly StairShape.Quad[] Quads = Make(Parts(false), false);
        /// <summary>Open: the hollow chest without its lid.</summary>
        public static readonly StairShape.Quad[] OpenQuads = Make(Parts(true), true);
        /// <summary>The lid alone (with its straps), in the cell as it lies shut - for BoxLidView to swing up.</summary>
        public static readonly StairShape.Quad[] LidQuads = MakeLid();
        static StairShape.Quad[] MakeLid() { var p = new List<(Vector3, Vector3, int)>(); AddLid(p); return Make(p.ToArray(), false); }

        // the cells of the boxes standing open (yours, while its page is up): read by the chunk mesher off the main thread, so swapped
        // whole, never changed in place
        static volatile HashSet<Vector3Int> openCells = new HashSet<Vector3Int>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { openCells = new HashSet<Vector3Int>(); }
        /// <summary>Is the box at this cell standing open (drawn without its lid)?</summary>
        public static bool IsOpen(Vector3Int cell) { var s = openCells; return s.Count > 0 && s.Contains(cell); }
        /// <summary>Mark the box at this cell open or shut (its chunk must be drawn again after).</summary>
        public static void SetOpen(Vector3Int cell, bool open)
        {
            var s = new HashSet<Vector3Int>(openCells);
            if (open ? s.Add(cell) : s.Remove(cell)) openCells = s;
        }

        static StairShape.Quad[] Make((Vector3 lo, Vector3 hi, int kind)[] parts, bool open)
        {
            var all = new List<StairShape.Quad>();
            foreach (var (lo, hi, kind) in parts)
            {
                Vector3 size = hi - lo;
                for (int f = 0; f < 6; f++)
                {
                    if ((kind == Body || kind == Runner) && f == 2) continue;   // (under the lid; a runner's top under the body)
                    if (kind == Post && f == 2 && !open) continue;            // (a post's top: under the lid - open, it shows)
                    if (kind == Strap && f == 3) continue;                    // (a strap's underside: on the lid)
                    if (kind == Floor && f != 2) continue;                    // (the floor: only its top shows, inside the walls)
                    if (kind == StrapDrop && (f == 2 || f == 3)) continue;   // (a drop's top under the strap, its foot on the tuck)
                    if (kind == Tuck && f != 3) continue;                     // (the rope tucked under the lid: only its underside shows)
                    var d = Chunk.Dirs[f];
                    int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                    bool pos = d.x + d.y + d.z > 0;
                    float plane = pos ? hi[ax] : lo[ax];
                    var q = new StairShape.Quad { face = f, inner = pos ? plane < 0.9999f : plane > 0.0001f };
                    if (kind == Ring && f == 3) q.look = 1;   // (a lashing's underside: rope, from the side texture - not the planks underneath)
                    if (kind == Tuck) q.look = 1;             // (the rope tucked under the lid: the side texture's rope too)
                    if ((kind == Post || kind == Wall) && f == 2) q.look = 1;   // (a post's top, seen with the lid up: its own split wood from the side texture - it took a pale bit of the lid's top till 2026-11-09 03:36)
                    if (kind == Floor) q.look = 4;            // (the open box's floor: the planks of its underside - it took the lid's top, rope stripes and all, till (2026-11-09 03:34, user: "the bottem of the box has rope texter on it also the top rope has a wierd lip down alone the top"))
                    if (kind == Strap && f != 2) q.look = 3;  // (a strap's sides and ends: the top texture's rope stripe, as its top - no darker lip down its edge)
                    Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[f, k]]; return lo + Vector3.Scale(c, size); }
                    q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                    Vector2 U(Vector3 c) => UV(kind, f, c, lo, hi);
                    q.u0 = U(q.c0); q.u1 = U(q.c1); q.u2 = U(q.c2); q.u3 = U(q.c3);
                    all.Add(q);
                }
            }
            return all.ToArray();
        }

        // where a corner lands on its texture (two texels a sixteenth; v up from the picture's foot). The side texture is laid out for this shape
        // (claude/box2/make2.py, 2026-11-08 02:04, user: "ok let make the texturing better"), as the box seen from the side:
        //   rows 0 - 3 the lid's edge (x 3 - 28 for its 13 sixteenths); rows 4 - 21 the body's boards (x 4 - 27); x 0 - 2 and 29 - 31, rows
        //   4 - 23 the left and right posts (so the mixed box's left posts are pine, its right birch); rows 22 - 23 a runner; rows 24 - 27 rope,
        //   its strands slanting along it (the lashings, the straps' sides; down the straps' drops the rope runs down them).
        // On the top texture (the lid from above, in its frame): the lid's top the whole of it; a strap's top the rope under it (x 9 - 11),
        // running front to back. Undersides and the ground faces as a whole block's.
        static Vector2 UV(int kind, int f, Vector3 c, Vector3 lo, Vector3 hi)
        {
            const float T = 1f / 32f;
            if (kind == Ring && f == 3) return new Vector2(c.x, 4f * T + (c.z - lo.z) / (hi.z - lo.z) * 4f * T);   // (rope, on the side texture (2026-11-09 03:28, user: "it looks like the corner ropes tops and bottems are wood"))
            if (f == 3) return StairShape.FaceUV(f, c);
            bool side = f != 2;
            float along = f <= 1 ? c.z - lo.z : c.x - lo.x;   // (how far across the face from its low edge, in blocks)
            float upAt = c.y - lo.y;
            switch (kind)
            {
                case Wall when f == 2:   // (a wall's top edge, seen with the lid up: a board's edge from the side texture - it took the lid's top, rope stripes and all, till 2026-11-09 03:36)
                    return hi.x - lo.x > hi.z - lo.z ? new Vector2(c.x, 0.5f + (c.z - lo.z)) : new Vector2(c.z, 0.5f + (c.x - lo.x));
                case Body: case Wall: return side ? new Vector2(StairShape.FaceUV(f, c).x, c.y + 0.25f) : StairShape.FaceUV(f, c);
                case Floor: return StairShape.FaceUV(3, c);
                case Post:
                    if (f == 2) return new Vector2((lo.x > 0.5f ? 29f * T : 0f) + (c.x - lo.x), 0.5f + (c.z - lo.z));   // (its top: the post's own wood)
                    return new Vector2((lo.x > 0.5f ? 29f * T : 0f) + along, c.y + 0.25f);
                case Ring:
                    if (side) return new Vector2(along, 4f * T + upAt * 2f);
                    return new Vector2(9f * T + (c.x - lo.x) / (hi.x - lo.x) * 3f * T, c.z);   // (its top: the top texture's rope stripe, as a strap's - it took the lid's boards till 2026-11-09 03:28)
                case Lid:
                    if (!side) return new Vector2((c.x - lo.x) / (hi.x - lo.x), (c.z - lo.z) / (hi.z - lo.z));
                    return new Vector2(3f * T + along, 28f * T + upAt);
                case Runner: return new Vector2(4f * T + along, 8f * T + upAt);
                case Strap:
                    if (!side) return new Vector2(9f * T + (c.x - lo.x) / (hi.x - lo.x) * 3f * T, c.z);
                    // (its sides and ends: the top texture's rope stripe, the edge texels of it, as if the rope's top ran on down round its side)
                    return f <= 1 ? new Vector2((f == 0 ? 11.5f : 9.5f) * T, c.z) : new Vector2(9f * T + (c.x - lo.x) / (hi.x - lo.x) * 3f * T, c.z);
                case Tuck: return new Vector2(c.z, 4f * T + (c.x - lo.x) / (hi.x - lo.x) * 4f * T);
                default:   // (StrapDrop: the rope running down it, its four rows across its width - or its depth, on its sides)
                    {
                        float across = f <= 1 ? (c.z - lo.z) / (hi.z - lo.z) : (c.x - lo.x) / (hi.x - lo.x);
                        return new Vector2(c.y, 4f * T + across * 4f * T);
                    }
            }
        }
    }
}

namespace Forgotten.Blocks
{
    /// <summary>
    /// The Stone Anvil's shape (2026-11-18, user: "Ok lets make an anvil" - chose: stone first, iron later; a full block's place; 20:05, "Lets
    /// make the stone one more crude"; 20:10, "A little more blocky"; 20:12, "Lets make the top flat and give it a crafting grid"; 20:36, "Lets
    /// carve them in to it like the crafting table"; 20:40, the foot smaller; 20:45, "Lets scale it up some and make its texter in line with
    /// the crafting table"): a few heavy blocks of stone stacked into an anvil - one block of a foot, a thick waist, a top block with nine
    /// places carved into it, a square chunk of a horn. Facing 0 (looking +z putting it down) its length runs along x, the horn at +x - to
    /// your right as you stand at it. In sixteenths:
    /// <code>
    ///   foot   2 - 14 x, 0 - 4.5 up, 3 - 13 z (since 2026-11-19 03:25 a ring of four strips round the waist, so its top isn't stretched)
    ///   waist  3.5 - 12.5, 0 - 10, 4 - 12
    ///   top    1 - 14, 10 - 13.75, 2 - 14; the rim over it to 14.5 - a frame 1.5 wide at the ends, 1 at front and back, lines half a
    ///          sixteenth between - round the nine places, 3 x 3, sunk to 13.75: x 2.5 - 5.5, 6 - 9, 9.5 - 12.5; z 3 - 6, 6.5 - 9.5, 10 - 13
    ///   horn   14 - 15.75, 10.5 - 13.5, 5 - 11
    /// </code>
    /// Its own textures, laid out for it as the crafting table's are (two texels a sixteenth - Claude's anvil/anvil2.py): Stone_Anvil_Top
    /// the top seen from above - the rim's frame and lines lit, mitred at the corners, the places dark - with the horn's top beside it and
    /// at texel rows 14 - 15.5 a strip for the foot's top (each foot strip laid on it a texel a texel, its outer edge on the lit row); Stone_Anvil_Side by height - the foot, the waist, the top block and the rim's edge -
    /// its rows over 15 sixteenths the dark of the places' walls. Undersides the bottom texture (Stone), as a whole block's. Laid out
    /// unturned, so the pictures turn with it. Made once for each facing; read-only after (safe off the main thread).
    /// </summary>
    public static class AnvilShape
    {
        const float E = 0.0001f;
        const int Foot = 0, Waist = 1, Top = 2, Rim = 3, Horn = 4;
        /// <summary>Its places' floor, in sixteenths up the cell: what's on its grid lies on it (TableStore); the rim round them is at 14.5.</summary>
        public const float FloorSixteenths = 13.75f;
        const float RimTop = 14.5f;
        static readonly (Vector3 lo, Vector3 hi, int kind)[] parts = Parts();
        static (Vector3, Vector3, int)[] Parts()
        {
            var p = new List<(Vector3, Vector3, int)>();
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int kind) => p.Add((new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f, kind));
            // (the foot a ring of strips round the waist, which runs to the ground - 2026-11-19 03:25, user: "also it looks like the stone anvil has
            //  some texture screeching": its whole top had been squeezed onto the 1.5-sixteenth strip)
            Add(2f, 0f, 3f, 14f, 4.5f, 4f, Foot); Add(2f, 0f, 12f, 14f, 4.5f, 13f, Foot); Add(2f, 0f, 4f, 3.5f, 4.5f, 12f, Foot); Add(12.5f, 0f, 4f, 14f, 4.5f, 12f, Foot);
            Add(3.5f, 0f, 4f, 12.5f, 10f, 12f, Waist);
            Add(1f, 10f, 2f, 14f, FloorSixteenths, 14f, Top);
            Add(14f, 10.5f, 5f, 15.75f, 13.5f, 11f, Horn);
            // the rim: its rows across (the frame front and back, the lines), then between the places along each row (the frame at the ends, the lines)
            float[,] zl = { { 2f, 3f }, { 6f, 6.5f }, { 9.5f, 10f }, { 13f, 14f } };
            float[,] xl = { { 1f, 2.5f }, { 5.5f, 6f }, { 9f, 9.5f }, { 12.5f, 14f } };
            float[,] zp = { { 3f, 6f }, { 6.5f, 9.5f }, { 10f, 13f } };
            for (int i = 0; i < 4; i++) Add(1f, FloorSixteenths, zl[i, 0], 14f, RimTop, zl[i, 1], Rim);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++) Add(xl[i, 0], FloorSixteenths, zp[j, 0], xl[i, 1], RimTop, zp[j, 1], Rim);
            return p.ToArray();
        }

        /// <summary>Where (of a block, facing 0 turned to this facing) the grid's place k lies: the middle of its carved place - left to right
        /// and far row first as on the making page, laid along +z as a crafting table's.</summary>
        public static Vector3 PlaceAt(int k, int facing)
        {
            var p = new Vector3((7.5f + 3.5f * (k % 3 - 1)) / 16f, FloorSixteenths / 16f, (8f + 3.5f * (k / 3 - 1)) / 16f);
            return FurnaceShape.Turn(p, facing);
        }

        static readonly StairShape.Quad[][] table = Make();
        /// <summary>Its quads facing this way (0 +z, 1 +x, 2 -z, 3 -x: the way you looked putting it down).</summary>
        public static StairShape.Quad[] QuadsFor(int facing) => table[facing & 3];

        static StairShape.Quad[][] Make()
        {
            var all = new StairShape.Quad[4][];
            for (int v = 0; v < 4; v++)
            {
                var qs = new List<StairShape.Quad>();
                foreach (var (lo, hi, kind) in parts)
                    for (int f = 0; f < 6; f++)
                    {
                        if (f == 3 && kind == Rim) continue;   // (the rim's underside: on the top block)
                        var d = Chunk.Dirs[f];
                        int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                        bool pos = d.x + d.y + d.z > 0;
                        Vector3 a = lo, b = hi;
                        if (pos) a[ax] = hi[ax]; else b[ax] = lo[ax];
                        Vector3 ta = FurnaceShape.Turn(a, v), tb = FurnaceShape.Turn(b, v);
                        Vector3 mn = Vector3.Min(ta, tb), mx = Vector3.Max(ta, tb), size = mx - mn;
                        int nf = FaceOf(TurnDir(d, v));
                        bool edge = (nf == 0 && mx.x > 1f - E) || (nf == 1 && mn.x < E) || (nf == 2 && mx.y > 1f - E) || (nf == 3 && mn.y < E) || (nf == 4 && mx.z > 1f - E) || (nf == 5 && mn.z < E);
                        var q = new StairShape.Quad { face = nf, inner = !edge };
                        Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[nf, k]]; return mn + Vector3.Scale(c, size); }
                        q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                        // its texture laid out unturned: each corner back where it was facing 0, on the face it was
                        int back = (4 - v) & 3;
                        Vector2 U(Vector3 c) => UV(kind, f, FurnaceShape.Turn(c, back), lo, hi);
                        q.u0 = U(q.c0); q.u1 = U(q.c1); q.u2 = U(q.c2); q.u3 = U(q.c3);
                        qs.Add(q);
                    }
                all[v] = qs.ToArray();
            }
            return all;
        }

        // where a corner (facing 0) lands on its texture - f the face it's on, facing 0
        static Vector2 UV(int kind, int f, Vector3 c, Vector3 lo, Vector3 hi)
        {
            if (f == 3) return StairShape.FaceUV(3, c);                                                                   // (undersides: Stone, as a whole block's)
            if (f == 2)
            {
                if (kind == Foot)   // (a foot strip's top: on the strip a texel a texel - along x as it lies, or turned if it runs along z - its outer edge on the lit row)
                {
                    if (hi.x - lo.x >= hi.z - lo.z) return new Vector2(c.x, 15.5f / 16f - (lo.z < 3.5f / 16f ? c.z - 3f / 16f : 13f / 16f - c.z));
                    return new Vector2(c.z, 15.5f / 16f - (lo.x < 2.5f / 16f ? c.x - 2f / 16f : 14f / 16f - c.x));
                }
                return StairShape.FaceUV(2, c);                                                                           // (the rim, the places' floor, the horn: where they are)
            }
            float u = StairShape.FaceUV(f, c).x;
            if (kind == Rim)
            {
                var d = Chunk.Dirs[f];
                int ax = d.x != 0 ? 0 : 2;
                float plane = d.x + d.z > 0 ? hi[ax] : lo[ax];
                float outer = d.x + d.z > 0 ? 14f / 16f : ax == 0 ? 1f / 16f : 2f / 16f;
                if (Mathf.Abs(plane - outer) > E) return new Vector2(u, 15f / 16f + (c.y - FloorSixteenths / 16f));   // (a place's wall: the dark)
            }
            return new Vector2(u, c.y);
        }
        static Vector3 TurnDir(Vector3Int d, int facing)
        {
            float x = d.x, z = d.z;
            for (int k = 0; k < (facing & 3); k++) { float nx = z, nz = -x; x = nx; z = nz; }
            return new Vector3(x, d.y, z);
        }
        static int FaceOf(Vector3 n)
        {
            if (n.x > 0.5f) return 0; if (n.x < -0.5f) return 1;
            if (n.y > 0.5f) return 2; if (n.y < -0.5f) return 3;
            return n.z > 0.5f ? 4 : 5;
        }
    }
}

namespace Forgotten.Blocks
{
    /// <summary>
    /// The Rot Iron Anvil's shape (2026-11-19 02:41, user: "lets make a rot iron anvil" - chose: cast in a big clay mold; a proper anvil; its grid as
    /// the Stone Anvil's; 02:53, "ok the top need the 3x3 crafting grooves and that hole near the end is to close to the edge"; 02:56, "lets compare it
    /// to the other tables and make the texture look better" - scaled up to the Stone Anvil's and the table's size, its places 3 x 3 as theirs, and
    /// its parts' edges lit and shadowed as theirs; 03:04, "i meant the texture also it should look like the other rot iron items" - painted in the
    /// rot iron plate's own rust, as the ingot, plates and rods are, the rim only a touch lighter, no pale steel; 03:07, "lets avoud streching the
    /// pixels" - the base and step built as rings round the waist, so each top showing is a narrow strip laid a texel a texel on the top texture's
    /// plain band, none squeezed; 03:18, "lets give the top of the rot iron anvil a biger border like the other crafting tables" - the face widened
    /// round the same places, its frame 1.25 at the ends and 1 front and back, the body with it, the heel and horn a little shorter): a smith's anvil cast
    /// in rot iron - a footed base and a step, a narrow waist, a flared body, a face with nine places sunk into it (a rim round and between them, as
    /// the Stone Anvil's and the crafting table's), a heel (its hardy hole in the texture, in from its edges), and a horn stepping in twice to a
    /// blunt point. Facing 0 its length runs along x, the horn at +x - to your right as you stand at it. In sixteenths:
    /// <code>
    ///   base   1 - 14 x, 0 - 2.5 up, 2.5 - 13.5 z;  step 2 - 13, 0 - 4, 3.5 - 12.5 (each a ring of four strips round what stands on it)
    ///   waist  4 - 11, 0 - 9, 5 - 11;  body 2 - 13.5, 9 - 11, 2.5 - 13.5
    ///   face   1.5 - 14, 11 - 13.75, 2 - 14; the rim over it to 14.5 - a frame 1.25 at the ends, 1 front and back, lines 0.5 - round the
    ///          places, 3 x 3, sunk to 13.75: x 2.75 - 5.75, 6.25 - 9.25, 9.75 - 12.75; z 3 - 6, 6.5 - 9.5, 10 - 13
    ///   heel   0.25 - 1.5, 11.5 - 14.5, 5 - 11 (its hardy hole 0.5 - 1.25, 7.625 - 8.375)
    ///   horn   14 - 15, 11.5 - 14, 5.5 - 10.5;  its point 15 - 16, 12 - 13.5, 6.5 - 9.5 (two blocky steps since 03:21)
    /// </code>
    /// Its textures (Rot_Iron_Anvil_Top / _Side / _Bottom, Claude's ironanvil/make.py) laid out unturned where each face is - so they turn with it -
    /// but for the base's and step's strips' tops (on the top texture's plain band, z 14 - 16, unstretched - turned for the strips along z) and the places' walls (the side texture's rows over 15.25
    /// sixteenths, dark). Made once for each facing; read-only after.
    /// </summary>
    public static class IronAnvilShape
    {
        const float E = 0.0001f;
        const int Waist = 1, Body = 2, Face = 3, Horn = 4, Rim = 5, Strip = 6;
        const float FX0 = 1.5f, FX1 = 14f, FZ0 = 2f, FZ1 = 14f, RimTop = 14.5f;   // (the face: wider round the same places since 03:18)
        /// <summary>Its places' floor, in sixteenths up the cell: what's on its grid lies there (TableStore); the rim round them is at 14.5.</summary>
        public const float FloorSixteenths = 13.75f;
        static readonly (Vector3 lo, Vector3 hi, int kind)[] parts = Parts();
        static (Vector3, Vector3, int)[] Parts()
        {
            var p = new List<(Vector3, Vector3, int)>();
            void Add(float x0, float y0, float z0, float x1, float y1, float z1, int kind) => p.Add((new Vector3(x0, y0, z0) / 16f, new Vector3(x1, y1, z1) / 16f, kind));
            // (the base, step, waist and body broader since 03:01, user: "the top stick out to mutch" - the face now half a sixteenth past the body)
            // (03:07: the base and its step as rings of strips round the waist, which runs down to the ground - so no top is squeezed onto the band)
            Add(1f, 0f, 2.5f, 14f, 2.5f, 3.5f, Strip); Add(1f, 0f, 12.5f, 14f, 2.5f, 13.5f, Strip); Add(1f, 0f, 3.5f, 2f, 2.5f, 12.5f, Strip); Add(13f, 0f, 3.5f, 14f, 2.5f, 12.5f, Strip);
            Add(2f, 0f, 3.5f, 13f, 4f, 5f, Strip); Add(2f, 0f, 11f, 13f, 4f, 12.5f, Strip); Add(2f, 0f, 5f, 4f, 4f, 11f, Strip); Add(11f, 0f, 5f, 13f, 4f, 11f, Strip);
            Add(4f, 0f, 5f, 11f, 9f, 11f, Waist); Add(2f, 9f, 2.5f, 13.5f, 11f, 13.5f, Body);
            Add(FX0, 11f, FZ0, FX1, FloorSixteenths, FZ1, Face); Add(0.25f, 11.5f, 5f, FX0, RimTop, 11f, Face);
            // (the horn since 03:21, user: "the cone should be more blocky": two chunky steps on whole texels, not three thin ones)
            Add(14f, 11.5f, 5.5f, 15f, 14f, 10.5f, Horn); Add(15f, 12f, 6.5f, 16f, 13.5f, 9.5f, Horn);
            float[,] zl = { { 2f, 3f }, { 6f, 6.5f }, { 9.5f, 10f }, { 13f, 14f } };
            float[,] xl = { { 1.5f, 2.75f }, { 5.75f, 6.25f }, { 9.25f, 9.75f }, { 12.75f, 14f } };
            float[,] zp = { { 3f, 6f }, { 6.5f, 9.5f }, { 10f, 13f } };
            for (int i = 0; i < 4; i++) Add(FX0, FloorSixteenths, zl[i, 0], FX1, RimTop, zl[i, 1], Rim);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++) Add(xl[i, 0], FloorSixteenths, zp[j, 0], xl[i, 1], RimTop, zp[j, 1], Rim);
            return p.ToArray();
        }
        /// <summary>Where (of a block, facing 0 turned to this facing) the grid's place k lies: the middle of its sunk place - left to right and far row first.</summary>
        public static Vector3 PlaceAt(int k, int facing)
        {
            var p = new Vector3((7.75f + 3.5f * (k % 3 - 1)) / 16f, FloorSixteenths / 16f, (8f + 3.5f * (k / 3 - 1)) / 16f);
            return FurnaceShape.Turn(p, facing);
        }
        static readonly StairShape.Quad[][] table = Make();
        /// <summary>Its quads facing this way (0 +z, 1 +x, 2 -z, 3 -x: the way you looked putting it down).</summary>
        public static StairShape.Quad[] QuadsFor(int facing) => table[facing & 3];
        static StairShape.Quad[][] Make()
        {
            var all = new StairShape.Quad[4][];
            for (int v = 0; v < 4; v++)
            {
                var qs = new List<StairShape.Quad>();
                int back = (4 - v) & 3;
                foreach (var (lo, hi, kind) in parts)
                    for (int f = 0; f < 6; f++)
                    {
                        if (f == 3 && kind == Rim) continue;   // (the rim's underside: on the face)
                        var d = Chunk.Dirs[f];
                        int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                        bool pos = d.x + d.y + d.z > 0;
                        Vector3 a = lo, b = hi;
                        if (pos) a[ax] = hi[ax]; else b[ax] = lo[ax];
                        Vector3 ta = FurnaceShape.Turn(a, v), tb = FurnaceShape.Turn(b, v);
                        Vector3 mn = Vector3.Min(ta, tb), mx = Vector3.Max(ta, tb), size = mx - mn;
                        int nf = FaceOf(TurnDir(d, v));
                        bool edge = (nf == 0 && mx.x > 1f - E) || (nf == 1 && mn.x < E) || (nf == 2 && mx.y > 1f - E) || (nf == 3 && mn.y < E) || (nf == 4 && mx.z > 1f - E) || (nf == 5 && mn.z < E);
                        var q = new StairShape.Quad { face = nf, inner = !edge };
                        Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[nf, k]]; return mn + Vector3.Scale(c, size); }
                        q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                        Vector2 U(Vector3 c) => UV(kind, f, FurnaceShape.Turn(c, back), lo, hi);   // (laid out unturned, on the face it was)
                        q.u0 = U(q.c0); q.u1 = U(q.c1); q.u2 = U(q.c2); q.u3 = U(q.c3);
                        qs.Add(q);
                    }
                all[v] = qs.ToArray();
            }
            return all;
        }
        static Vector2 UV(int kind, int f, Vector3 c, Vector3 lo, Vector3 hi)
        {
            if (f == 2 && kind == Strip)   // (a ring's top: on the plain band, a texel a texel - along x as it lies, or turned if it runs along z)
                return hi.x - lo.x >= hi.z - lo.z ? new Vector2(c.x, 14f / 16f + (c.z - lo.z)) : new Vector2(c.z, 14f / 16f + (c.x - lo.x));
            if (kind == Rim && f != 2 && f != 3)
            {
                var d = Chunk.Dirs[f];
                int ax = d.x != 0 ? 0 : 2;
                bool posd = d.x + d.z > 0;
                float plane = posd ? hi[ax] : lo[ax];
                float outer = (ax == 0 ? (posd ? FX1 : FX0) : (posd ? FZ1 : FZ0)) / 16f;
                if (Mathf.Abs(plane - outer) > E) return new Vector2(StairShape.FaceUV(f, c).x, 15.25f / 16f + (c.y - FloorSixteenths / 16f));   // (a place's wall: the dark)
            }
            return StairShape.FaceUV(f, c);
        }
        static Vector3 TurnDir(Vector3Int d, int facing)
        {
            float x = d.x, z = d.z;
            for (int k = 0; k < (facing & 3); k++) { float nx = z, nz = -x; x = nx; z = nz; }
            return new Vector3(x, d.y, z);
        }
        static int FaceOf(Vector3 n)
        {
            if (n.x > 0.5f) return 0; if (n.x < -0.5f) return 1;
            if (n.y > 0.5f) return 2; if (n.y < -0.5f) return 3;
            return n.z > 0.5f ? 4 : 5;
        }
    }

    /// <summary>
    /// A Glass Pane's shape (2026-11-20 22:41, user: "Lets make glass planes" - chose: a thin upright sheet that joins the panes and walls beside
    /// it): a sheet a sixteenth thick (7.5 - 8.5) through the middle of its cell, full height, reaching out to each of its four sides that joins -
    /// another pane, or a solid block (ChunkMesher works out which). With no join, or one alone, it runs straight through (along x with none).
    /// Laid out on a 32 x 32 grid, a texel a cell, and its faces only where filled meets empty - so nothing inside the sheet shows through the
    /// glass, and no end face where it meets what it joins - each face's texture where it is, a texel a texel (never stretched). Made once for
    /// each of the 16 joins; read-only after (safe off the main thread). Claude's glass/make.py draws the same.
    /// </summary>
    public static class PaneShape
    {
        /// <summary>Its joins: +x, -x, -z, +z.</summary>
        public const int E = 1, W = 2, S = 4, N = 8;
        const int G = 32, T0 = 15, T1 = 17;   // (the grid, and the sheet's cells across its thickness)
        const float Eps = 0.0001f;
        static readonly StairShape.Quad[][] table = Make();
        /// <summary>Its quads, joined on these sides (E | W | S | N).</summary>
        public static StairShape.Quad[] QuadsFor(int join) => table[join & 15];
        /// <summary>What's drawn for these joins: none, or one alone, runs straight through.</summary>
        public static int ShapeOf(int join) => join == 0 || join == E || join == W ? E | W : join == N || join == S ? N | S : join;

        static StairShape.Quad[][] Make()
        {
            var all = new StairShape.Quad[16][];
            for (int j = 0; j < 16; j++) all[j] = Build(j);
            return all;
        }
        static StairShape.Quad[] Build(int join)
        {
            int m = ShapeOf(join);
            var g = new bool[G, G];   // [x, z]
            for (int x = 0; x < G; x++)
                for (int z = 0; z < G; z++)
                {
                    bool midX = x >= T0 && x < T1, midZ = z >= T0 && z < T1;
                    g[x, z] = (midX && midZ)
                        || (midZ && (((m & E) != 0 && x >= T1) || ((m & W) != 0 && x < T0)))
                        || (midX && (((m & N) != 0 && z >= T1) || ((m & S) != 0 && z < T0)));
                }
            // past the cell's edge: the neighbour it joins (no end face there), else open air
            bool Filled(int x, int z)
            {
                if (x >= 0 && z >= 0 && x < G && z < G) return g[x, z];
                if (x >= G) return (join & E) != 0 && z >= T0 && z < T1;
                if (x < 0) return (join & W) != 0 && z >= T0 && z < T1;
                if (z >= G) return (join & N) != 0 && x >= T0 && x < T1;
                return (join & S) != 0 && x >= T0 && x < T1;
            }
            var qs = new List<StairShape.Quad>();
            // its sides facing +x and -x: runs of cells down z where filled meets empty
            for (int x = 0; x < G; x++)
                for (int s = 0; s < 2; s++)
                {
                    int dx = s == 0 ? 1 : -1;
                    float px = (x + (dx > 0 ? 1 : 0)) / (float)G;
                    for (int z = 0; z < G;)
                    {
                        if (!g[x, z] || Filled(x + dx, z)) { z++; continue; }
                        int z0 = z;
                        while (z < G && g[x, z] && !Filled(x + dx, z)) z++;
                        qs.Add(Face(s == 0 ? 0 : 1, new Vector3(px, 0f, z0 / (float)G), new Vector3(px, 1f, z / (float)G)));
                    }
                }
            // facing +z and -z: runs across x
            for (int z = 0; z < G; z++)
                for (int s = 0; s < 2; s++)
                {
                    int dz = s == 0 ? 1 : -1;
                    float pz = (z + (dz > 0 ? 1 : 0)) / (float)G;
                    for (int x = 0; x < G;)
                    {
                        if (!g[x, z] || Filled(x, z + dz)) { x++; continue; }
                        int x0 = x;
                        while (x < G && g[x, z] && !Filled(x, z + dz)) x++;
                        qs.Add(Face(s == 0 ? 4 : 5, new Vector3(x0 / (float)G, 0f, pz), new Vector3(x / (float)G, 1f, pz)));
                    }
                }
            // its top and bottom: the filled cells as rectangles (rows of the same run merged)
            var seen = new bool[G, G];
            for (int z = 0; z < G; z++)
                for (int x = 0; x < G;)
                {
                    if (!g[x, z] || seen[x, z]) { x++; continue; }
                    int x0 = x;
                    while (x < G && g[x, z] && !seen[x, z]) x++;
                    int x1 = x, z1 = z + 1;
                    while (z1 < G && RowFits(g, seen, x0, x1, z1)) z1++;
                    for (int i = x0; i < x1; i++) for (int k = z; k < z1; k++) seen[i, k] = true;
                    qs.Add(Face(2, new Vector3(x0 / (float)G, 1f, z / (float)G), new Vector3(x1 / (float)G, 1f, z1 / (float)G)));
                    qs.Add(Face(3, new Vector3(x0 / (float)G, 0f, z / (float)G), new Vector3(x1 / (float)G, 0f, z1 / (float)G)));
                }
            return qs.ToArray();
        }
        // the same run of cells, x0 - x1, filled on row z and no wider
        static bool RowFits(bool[,] g, bool[,] seen, int x0, int x1, int z)
        {
            for (int i = x0; i < x1; i++) if (!g[i, z] || seen[i, z]) return false;
            return (x0 == 0 || !g[x0 - 1, z]) && (x1 == G || !g[x1, z]);
        }
        // a face f over mn - mx (flat on its axis): wound as a whole block's face, its texture where it is
        static StairShape.Quad Face(int f, Vector3 mn, Vector3 mx)
        {
            var size = mx - mn;
            bool edge = (f == 0 && mx.x > 1f - Eps) || (f == 1 && mn.x < Eps) || (f == 2 && mx.y > 1f - Eps) || (f == 3 && mn.y < Eps) || (f == 4 && mx.z > 1f - Eps) || (f == 5 && mn.z < Eps);
            var q = new StairShape.Quad { face = f, inner = !edge };
            Vector3 C(int k) => mn + Vector3.Scale(Chunk.Corners[Chunk.FaceCorners[f, k]], size);
            q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
            q.u0 = StairShape.FaceUV(f, q.c0); q.u1 = StairShape.FaceUV(f, q.c1); q.u2 = StairShape.FaceUV(f, q.c2); q.u3 = StairShape.FaceUV(f, q.c3);
            return q;
        }
    }

    /// <summary>Which anvil's shape a block has - the Stone Anvil's (AnvilShape) or the Rot Iron Anvil's (IronAnvilShape) - 2026-11-19.</summary>
    public static class AnvilShapes
    {
        public static StairShape.Quad[] QuadsFor(BlockType b, int facing) => b != null && b.ironAnvil ? IronAnvilShape.QuadsFor(facing) : AnvilShape.QuadsFor(facing);
        public static Vector3 PlaceAt(BlockType b, int k, int facing) => b != null && b.ironAnvil ? IronAnvilShape.PlaceAt(k, facing) : AnvilShape.PlaceAt(k, facing);
    }
}
