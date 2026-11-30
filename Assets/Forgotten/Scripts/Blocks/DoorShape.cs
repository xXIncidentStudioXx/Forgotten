using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A crude door's shape (2026-11-27 21:05, user: "Lets make doors"; chose: made of Crude Planks at the table - pine, birch and mixed - swinging
    /// open on its hinge, and keeping creatures out). A door is two cells tall, its bottom half and its top half each a block of its own (BlockType.door,
    /// doorTop), turned the way you looked putting it down (facing: 0 +z, 1 +x, 2 -z, 3 -x, as the furnace's) and shut or open (doorOpen). In each cell
    /// it's one leaf of boards Thick deep and the cell's full height:
    /// <code>
    ///   shut  across the cell's near side (toward you as you put it down): x 0 - 1, z 0 - Thick (facing 0)
    ///   open  swung a quarter turn away from you on its hinge - the left side, as you put it down - to lie along that side: x 0 - Thick, z 0 - 1
    /// </code>
    /// The hinge pin stands at (Thick / 2, Thick / 2) (facing 0's), so turning the shut leaf a quarter about it (x round toward z: -90 degrees about up,
    /// in Unity's terms) lays it exactly where it lies open - DoorSwingView turns it so. Every face's texture place is StairShape.FaceUV of where it is,
    /// as the stairs' and the furnace's are, so the boards are never stretched and the front reads the same shut and open. Made once; read-only after
    /// (safe off the main thread). Shut, a door is a whole solid block to walk into (BlockType.isSolid); open, not solid at all.
    /// <para>Its parts (since 21:29, user: "Lets make it a more detailed model" - one plain slab till then), in sixteenths over the whole door - x 0 - 16
    /// across, y 0 - 32 up, z 0 - 3 deep, facing 0 and shut, z 0 the side toward you - each where its painting on the front is (Claude's door/make.py,
    /// door/parts.py), and clipped to each half's cell:</para>
    /// <code>
    ///   boards    four upright at the back (z 1.5 - 3), a texel's slit between each where the seams are painted - seen through
    ///   battens   two across the front (z 0.5 - 1.5), y 4 - 6.5 and 26 - 28.5, from x 0.5 (their ends inside the lashings)
    ///   lashings  rope round each batten at the hinge side, standing out of it: x 0 - 2.5, z 0 - 1.5
    ///   grip      a rope bar on the far side a little above the middle (x 11.5 - 15, y 16 - 17), standing off the boards, a knot at each end
    /// </code>
    /// </summary>
    public static class DoorShape
    {
        /// <summary>How deep the leaf is, of a block.</summary>
        public const float Thick = 3f / 16f;
        /// <summary>How far it swings open, in degrees about up (Unity's sign: x round toward z).</summary>
        public const float OpenAngle = -90f;

        static (Vector3 lo, Vector3 hi) P(float x0, float y0, float z0, float x1, float y1, float z1) => (new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
        static readonly (Vector3 lo, Vector3 hi)[] parts =
        {
            P(0f, 0f, 1.5f, 3.5f, 32f, 3f),
            P(4f, 0f, 1.5f, 7.5f, 32f, 3f),
            P(8f, 0f, 1.5f, 11.5f, 32f, 3f),
            P(12f, 0f, 1.5f, 16f, 32f, 3f),
            P(0.5f, 4f, 0.5f, 16f, 6.5f, 1.5f),
            P(0.5f, 26f, 0.5f, 16f, 28.5f, 1.5f),
            P(0f, 3.5f, 0f, 2.5f, 7f, 1.5f),
            P(0f, 25.5f, 0f, 2.5f, 29f, 1.5f),
            P(11.5f, 16f, 0.25f, 15f, 17f, 0.75f),
            P(11f, 15.5f, 0.25f, 11.5f, 17.5f, 1.5f),
            P(15f, 15.5f, 0.25f, 15.5f, 17.5f, 1.5f),
        };
        static readonly StairShape.Quad[][] table = Make();
        /// <summary>One half's quads in its cell - the bottom's, or the top's - turned this way, shut or open.</summary>
        public static StairShape.Quad[] QuadsFor(int facing, bool open, bool top) => table[(facing & 3) + (open ? 4 : 0) + (top ? 8 : 0)];
        /// <summary>Both halves' quads together, the top's a cell up (the face where they meet left out) - the placing ghost's whole door.</summary>
        public static StairShape.Quad[] Whole(int facing, bool open)
        {
            var bottom = QuadsFor(facing, open, false); var topQs = QuadsFor(facing, open, true);
            var all = new List<StairShape.Quad>(bottom.Length + topQs.Length);
            foreach (var q in bottom) if (!(q.face == 2 && !q.inner)) all.Add(q);
            var up = Vector3.up;
            foreach (var q in topQs)
            {
                if (q.face == 3 && !q.inner) continue;
                var u = q; u.c0 += up; u.c1 += up; u.c2 += up; u.c3 += up;
                all.Add(u);
            }
            return all.ToArray();
        }
        /// <summary>The hinge pin's place in the cell (y 0) for a door turned this way.</summary>
        public static Vector3 Pivot(int facing) => FurnaceShape.Turn(new Vector3(Thick * 0.5f, 0f, Thick * 0.5f), facing);

        // the cells of the doors swinging now (DoorSwingView draws their leaf turning; the chunk leaves it out meanwhile): read by the chunk mesher
        // off the main thread, so swapped whole, never changed in place
        static volatile HashSet<Vector3Int> swinging = new HashSet<Vector3Int>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { swinging = new HashSet<Vector3Int>(); }
        /// <summary>Is the door half in this cell swinging (drawn by DoorSwingView, not the chunk)?</summary>
        public static bool IsSwinging(Vector3Int cell) { var s = swinging; return s.Count > 0 && s.Contains(cell); }
        /// <summary>Mark the door half in this cell swinging or not (its chunk must be drawn again after).</summary>
        public static void SetSwinging(Vector3Int cell, bool on)
        {
            var s = new HashSet<Vector3Int>(swinging);
            if (on ? s.Add(cell) : s.Remove(cell)) swinging = s;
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

        // one texture for the whole door (2026-11-28 17:06, user: "Lets fix its textering and have it be one on not swap for the door"; chose: one texture,
        // not two halves): its front 32 x 64, the bottom half its first look and the top half its second, stacked bottom to top - the block shader picks
        // the look from v's whole part (AnimatedUV, _Frames 2, _FrameRate 0), as the standing grass's looks. So the top half's v is lifted by 1, and every
        // v is kept a hair inside its look, so no edge row ticks over into the other half (the rope grass's floating-lines fix)
        const float LookEdge = 0.0005f;
        static Vector2 InLook(Vector2 uv, bool top) => new Vector2(uv.x, Mathf.Clamp(uv.y, LookEdge, 1f - LookEdge) + (top ? 1f : 0f));
        /// <summary>The bottom half shut, facing +z, its v in the whole texture (0 - 0.5): for things drawn with the door's texture alone, not the block
        /// shader's looks - a dropped door.</summary>
        public static StairShape.Quad[] ItemQuads()
        {
            var one = QuadsFor(0, false, false);
            var all = new StairShape.Quad[one.Length];
            for (int i = 0; i < one.Length; i++)
            {
                var q = one[i];
                q.u0.y *= 0.5f; q.u1.y *= 0.5f; q.u2.y *= 0.5f; q.u3.y *= 0.5f;
                all[i] = q;
            }
            return all;
        }

        static StairShape.Quad[][] Make()
        {
            const float E = 0.0001f;
            var all = new StairShape.Quad[16][];
            for (int v = 0; v < 16; v++)
            {
                int facing = v & 3; bool open = (v & 4) != 0, top = v >= 8;
                var qs = new List<StairShape.Quad>(64);
                foreach (var (plo, phi) in parts)
                {
                // the part in this half's cell (of a block), clipped to it; open, turned a quarter about the hinge pin (Thick / 2, Thick / 2): x round to z
                float cy = top ? 16f : 0f;
                float y0 = Mathf.Max(plo.y, cy), y1 = Mathf.Min(phi.y, cy + 16f);
                if (y1 - y0 <= 1e-4f) continue;
                Vector3 lo = new Vector3(plo.x, y0 - cy, plo.z) / 16f, hi = new Vector3(phi.x, y1 - cy, phi.z) / 16f;
                if (open) { var l2 = new Vector3(Thick - hi.z, lo.y, lo.x); var h2 = new Vector3(Thick - lo.z, hi.y, hi.x); lo = l2; hi = h2; }
                for (int f = 0; f < 6; f++)
                {
                    var d = Chunk.Dirs[f];
                    int ax = d.x != 0 ? 0 : d.y != 0 ? 1 : 2;
                    bool pos = d.x + d.y + d.z > 0;
                    Vector3 a = lo, b = hi;
                    if (pos) a[ax] = hi[ax]; else b[ax] = lo[ax];
                    Vector3 ta = FurnaceShape.Turn(a, facing), tb = FurnaceShape.Turn(b, facing);
                    Vector3 mn = Vector3.Min(ta, tb), mx = Vector3.Max(ta, tb), size = mx - mn;
                    int nf = FaceOf(TurnDir(d, facing));
                    bool edge = (nf == 0 && mx.x > 1f - E) || (nf == 1 && mn.x < E) || (nf == 2 && mx.y > 1f - E) || (nf == 3 && mn.y < E) || (nf == 4 && mx.z > 1f - E) || (nf == 5 && mn.z < E);
                    var q = new StairShape.Quad { face = nf, inner = !edge };
                    Vector3 C(int k) { var c = Chunk.Corners[Chunk.FaceCorners[nf, k]]; return mn + Vector3.Scale(c, size); }
                    q.c0 = C(0); q.c1 = C(1); q.c2 = C(2); q.c3 = C(3);
                    q.u0 = InLook(StairShape.FaceUV(nf, q.c0), top); q.u1 = InLook(StairShape.FaceUV(nf, q.c1), top);
                    q.u2 = InLook(StairShape.FaceUV(nf, q.c2), top); q.u3 = InLook(StairShape.FaceUV(nf, q.c3), top);
                    qs.Add(q);
                }
                }
                all[v] = qs.ToArray();
            }
            return all;
        }
    }
}
