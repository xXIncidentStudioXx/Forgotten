using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// Blocks that glide (2026-11-07 19:43, user: "Smooth block gliding up down side to side forwards and backwards and coming to a stop on
    /// gride for later contraptions our version of redstone"; then "They will be pulled along a rail so pre defind leanghts and stops just
    /// needs to settl on grid whwn not moving"; chose: push a row of blocks ahead, carry what stands on it, shove you aside; 1 cell in 0.5 s,
    /// eased; a creative test tool).
    ///
    /// - <see cref="TryMove"/>: a block glides along one of the six ways for a set number of cells (a rail's length - 1 for now), eased in
    ///   at the start and out at the end (smoothstep over the whole run, 0.5 s a cell), and comes to rest on the grid.
    /// - It pushes the row of blocks in front of it along with it, like a piston: up to <see cref="MaxPush"/> (12). If the row is longer,
    ///   or something in it can't move (see <see cref="Movable"/>), or the cells it would go into aren't free, nothing moves.
    /// - While it glides it's out of the grid (the cells it left are air), drawn as a stand-alone copy as a falling block is; the player
    ///   collides with it as with a block (PlayerController asks <see cref="Blocks"/> and <see cref="TopUnder"/>). At the end it's a real
    ///   block again where it stopped, and its copy stays drawn till that chunk shows it.
    /// - You, standing on it, ride along (up, down and sideways). In its way, you're shoved ahead of it; if you can't be (pinned against
    ///   a wall) it waits, jammed, till you move - it never crushes you.
    /// - Only plain whole blocks move (not liquids, plants, stairs, slabs, tables, boxes and furnaces, campfires, the unbreakable).
    /// - Saving finishes every glide at once (WorldSave.Capture calls <see cref="FinishAll"/>), so nothing's lost mid-way.
    /// - Not yet: creatures and dropped items aren't carried or shoved; nothing is sent to other players while it glides (they see it
    ///   jump at the end).
    /// </summary>
    [DefaultExecutionOrder(-50)]   // (before the player moves: riders are carried, then the player's own move collides with where it is now)
    public class BlockMover : MonoBehaviour
    {
        public const int MaxPush = 12;
        public const float SecondsPerCell = 0.5f;

        static BlockMover instance;

        class Glide
        {
            public ushort id;
            public Vector3Int from;          // the cell it set off from
            public Vector3 start;            // its centre at the start
            public Vector3Int litCell;
            public GameObject go;
            public Mesh mesh;
            public MeshRenderer renderer;
            public Vector3Int restCell;      // where it came to rest (once done)
            public float doneAt;
        }

        class Move
        {
            public readonly List<Glide> blocks = new List<Glide>();
            public Vector3Int dir;
            public int cells;
            public Vector3 offset;           // how far it has come (the same for every block in one push)
            public float t;                  // seconds gone
            public bool done;
            public Vector3 Travel => (Vector3)dir * cells;
            public float Duration => SecondsPerCell * cells;
        }

        readonly List<Move> moves = new List<Move>();
        readonly Stack<Glide> pool = new Stack<Glide>();
        readonly HashSet<Vector3Int> reserved = new HashSet<Vector3Int>();   // (cells a glide has left or is going to: nothing else may start into them)
        MaterialPropertyBlock mpb;
        Forgotten.Player.PlayerController player;

        // ------------------------------------------------------------ asking

        /// <summary>Is anything gliding?</summary>
        public static bool Any => instance != null && instance.moves.Count > 0;

        /// <summary>Can this block be moved (a plain whole block)?</summary>
        public static bool Movable(BlockWorld world, Vector3Int cell)
        {
            if (world == null) return false;
            var t = world.GetBlockType(cell);
            if (t == null || t.unbreakable || !t.isSolid || t.liquid || t.cross || t.lying != LyingShape.None || t.stair || t.table) return false;
            if (t.height < 1f || t.climbable || t.replaceable) return false;
            if (t.halfTurns != null && t.halfTurns.Length > 0) return false;
            if (t.facingTurns != null && t.facingTurns.Length > 0) return false;   // (boxes, furnaces and the like - what's kept by their cell would be left behind)
            var fires = Forgotten.Player.Campfires.Instance;
            if (fires != null && fires.Has(cell)) return false;
            return true;
        }

        /// <summary>Does any gliding block's box overlap this box (the player's collision)?</summary>
        public static bool Blocks(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            if (!Any) return false;
            const float E = 0.002f;
            foreach (var m in instance.moves)
            {
                if (m.done) continue;
                foreach (var g in m.blocks)
                {
                    Vector3 c = g.start + m.offset;
                    if (x1 - E > c.x - 0.5f && x0 + E < c.x + 0.5f && y1 - E > c.y - 0.5f && y0 + E < c.y + 0.5f && z1 - E > c.z - 0.5f && z0 + E < c.z + 0.5f)
                        return true;
                }
            }
            return false;
        }

        /// <summary>
        /// PlayerController.MoveAxis's clamp against gliding blocks, as it does against the grid's: for a body box x0..x1, y0..y1 (feet to
        /// head), z0..z1 already moved by <paramref name="amount"/> along <paramref name="axis"/>, pulls <paramref name="resolved"/> back flush
        /// with any gliding block it ran into. True if it touched one.
        /// </summary>
        public static bool ClampMove(int axis, float amount, float x0, float y0, float z0, float x1, float y1, float z1, float r, float off, float height, float eps, ref float resolved)
        {
            if (!Any || amount == 0f) return false;
            bool hit = false;
            foreach (var m in instance.moves)
            {
                if (m.done) continue;
                foreach (var g in m.blocks)
                {
                    Vector3 c = g.start + m.offset;
                    float top = c.y + 0.5f, bottom = c.y - 0.5f;
                    if (top <= y0 + eps || bottom >= y1 - eps) continue;                   // (under your feet, or over your head)
                    if (x1 - eps <= c.x - 0.5f || x0 + eps >= c.x + 0.5f) continue;
                    if (z1 - eps <= c.z - 0.5f || z0 + eps >= c.z + 0.5f) continue;
                    hit = true;
                    float limit;
                    if (axis == 1) limit = amount > 0f ? bottom - height - eps : top + eps;
                    else
                    {
                        float lo = axis == 0 ? c.x - 0.5f : c.z - 0.5f, hi = axis == 0 ? c.x + 0.5f : c.z + 0.5f;
                        limit = (amount > 0f ? lo - r - eps : hi + r + eps) - off;
                    }
                    resolved = amount > 0f ? Mathf.Min(resolved, limit) : Mathf.Max(resolved, limit);
                }
            }
            return hit;
        }

        /// <summary>Is a gliding block's top right under feet at height y, across the square x0..x1, z0..z1 (standing on it)?</summary>
        public static bool TopUnder(float x0, float x1, float z0, float z1, float y)
        {
            if (!Any) return false;
            foreach (var m in instance.moves)
            {
                if (m.done) continue;
                foreach (var g in m.blocks)
                {
                    Vector3 c = g.start + m.offset;
                    float top = c.y + 0.5f;
                    if (top < y - 0.05f || top > y + 0.05f) continue;
                    if (x1 > c.x - 0.5f && x0 < c.x + 0.5f && z1 > c.z - 0.5f && z0 < c.z + 0.5f) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------ starting

        /// <summary>
        /// Glides the block at <paramref name="cell"/> <paramref name="cells"/> cells along <paramref name="dir"/> (one of the six ways),
        /// pushing the row in front of it. False (and a reason) if it can't go.
        /// </summary>
        public static bool TryMove(BlockWorld world, Vector3Int cell, Vector3Int dir, int cells, out string why)
        {
            why = null;
            if (world == null) { why = "no world"; return false; }
            if (Mathf.Abs(dir.x) + Mathf.Abs(dir.y) + Mathf.Abs(dir.z) != 1) { why = "it only moves straight along one way"; return false; }
            cells = Mathf.Clamp(cells, 1, 64);
            if (!Movable(world, cell)) { why = "that won't move"; return false; }
            if (instance == null)
            {
                var go = new GameObject("Block Mover");
                instance = go.AddComponent<BlockMover>();
            }
            return instance.Begin(world, cell, dir, cells, out why);
        }

        bool Begin(BlockWorld world, Vector3Int cell, Vector3Int dir, int cells, out string why)
        {
            why = null;
            // the row: this block and every movable one touching it ahead, up to MaxPush
            var row = new List<Vector3Int>();
            var c = cell;
            while (true)
            {
                if (reserved.Contains(c)) { why = "something's already moving there"; return false; }
                if (!world.IsChunkLoaded(BlockWorld.ChunkOf(c)) || c.y < world.WorldFloorY || c.y > world.WorldTopY) { why = "it can't go that far"; return false; }
                if (world.CanReplace(c)) break;
                if (!Movable(world, c)) { why = "something in the way won't move"; return false; }
                // (loose ground - sand, gravel - lying on it would fall through it as it went: it doesn't go)
                var above = c + Vector3Int.up;
                if (dir.y <= 0 && world.GetBlockType(above) is BlockType at && at.falls) { why = "there's loose ground on it"; return false; }
                row.Add(c);
                if (row.Count > MaxPush) { why = "too many blocks to push"; return false; }
                c += dir;
            }
            // and the way ahead of the row, its whole length: free
            for (int k = 0; k < cells; k++)
            {
                var a = row[row.Count - 1] + dir * (k + 1);
                if (reserved.Contains(a)) { why = "something's already moving there"; return false; }
                if (!world.IsChunkLoaded(BlockWorld.ChunkOf(a)) || a.y < world.WorldFloorY || a.y > world.WorldTopY) { why = "it can't go that far"; return false; }
                if (!world.CanReplace(a)) { why = "the way is blocked"; return false; }
            }

            var m = new Move { dir = dir, cells = cells };
            foreach (var rc in row)
            {
                var g = pool.Count > 0 ? pool.Pop() : NewGlide();
                g.id = world.GetBlockId(rc);
                g.from = rc;
                g.start = BlockWorld.CenterOf(rc);
                g.litCell = rc;
                g.renderer.sharedMaterials = Chunk.BuildBlockMesh(world, g.id, rc, g.mesh);
                g.renderer.SetPropertyBlock(mpb);
                g.go.transform.position = g.start;
                g.go.SetActive(true);
                m.blocks.Add(g);
            }
            // lifted out of the world (in order from the front, so nothing's left floating in between) and the cells it covers kept
            // (all at once - each chunk rebuilt once, not once a block: 2026-11-08, the stutter)
            var lifted = new List<Vector3Int>(row.Count); var airs = new List<ushort>(row.Count);
            for (int i = row.Count - 1; i >= 0; i--) { lifted.Add(row[i]); airs.Add(BlockRegistry.Air); }
            world.SetBlocks(lifted, airs);
            foreach (var g in m.blocks)
                for (int k = 0; k <= cells; k++) reserved.Add(g.from + dir * k);
            moves.Add(m);
            return true;
        }

        Glide NewGlide()
        {
            if (mpb == null) { mpb = new MaterialPropertyBlock(); mpb.SetFloat("_BreakProxy", 1f); }   // (drawn as the falling blocks are)
            var go = new GameObject("Gliding Block");
            go.transform.SetParent(transform, false);
            var g = new Glide { go = go, mesh = new Mesh { name = "Gliding Block" } };
            go.AddComponent<MeshFilter>().sharedMesh = g.mesh;
            g.renderer = go.AddComponent<MeshRenderer>();
            return g;
        }

        // ------------------------------------------------------------ gliding

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null) return;
            if (player == null) player = FindAnyObjectByType<Forgotten.Player.PlayerController>();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);

            for (int i = 0; i < moves.Count; i++)
            {
                var m = moves[i];
                if (m.done)
                {
                    // the copies stay till the chunks show the real blocks, so nothing blinks
                    bool shown = true;
                    foreach (var g in m.blocks) if (!world.ChunkShows(g.restCell) && Time.time - g.doneAt < 2f) { shown = false; break; }
                    if (shown) { foreach (var g in m.blocks) Recycle(g); moves.RemoveAt(i--); }
                    continue;
                }

                float tNext = Mathf.Min(m.t + dt, m.Duration);
                Vector3 newOffset = m.Travel * Smooth(tNext / m.Duration);
                Vector3 delta = newOffset - m.offset;

                // the player: riding it is carried; in its way is shoved ahead; pinned, the glide waits
                Vector3 oldOffset = m.offset;
                bool riding = player != null && StandsOn(m, player.transform.position, PlayerRadius());   // (on it where it was)
                m.offset = newOffset;                                                                     // (and checked against where it's going)
                if (player != null && !CarryAndShove(world, m, delta, riding)) { m.offset = oldOffset; continue; }   // (jammed this frame)

                m.t = tNext;
                foreach (var g in m.blocks)
                {
                    Vector3 p = g.start + m.offset;
                    g.go.transform.position = p;
                    var lit = Vector3Int.FloorToInt(p);
                    if (lit != g.litCell) { g.litCell = lit; g.renderer.sharedMaterials = Chunk.BuildBlockMesh(world, g.id, lit, g.mesh); }
                }
                if (m.t >= m.Duration) Arrive(world, m);
            }
        }

        static float Smooth(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        // the player box (standing, crouched or lying; lying is taken as a wider square)
        float PlayerRadius() => player.BodyHeight < 1f ? 0.9f : player.radius;
        void PlayerBox(out Vector3 p, out float r, out float h)
        {
            p = player.transform.position;
            h = player.BodyHeight;
            r = PlayerRadius();
        }

        bool Overlaps(Move m, Vector3 offset, Vector3 p, float r, float h)
        {
            const float E = 0.002f;
            foreach (var g in m.blocks)
            {
                Vector3 c = g.start + offset;
                if (p.x + r - E > c.x - 0.5f && p.x - r + E < c.x + 0.5f && p.y + h - E > c.y - 0.5f && p.y + E < c.y + 0.5f && p.z + r - E > c.z - 0.5f && p.z - r + E < c.z + 0.5f)
                    return true;
            }
            return false;
        }

        bool StandsOn(Move m, Vector3 p, float r)
        {
            foreach (var g in m.blocks)
            {
                Vector3 c = g.start + m.offset;
                float top = c.y + 0.5f;
                if (p.y < top - 0.08f || p.y > top + 0.08f) continue;
                if (p.x + r > c.x - 0.5f && p.x - r < c.x + 0.5f && p.z + r > c.z - 0.5f && p.z - r < c.z + 0.5f) return true;
            }
            return false;
        }

        // false: the player can't be got out of the way - the glide waits
        // (m.offset is already where it's going)
        bool CarryAndShove(BlockWorld world, Move m, Vector3 delta, bool riding)
        {
            PlayerBox(out var p, out float r, out float h);
            if (riding)
            {
                // riding: carried by what the block moves (put on its top exactly, so the climb up doesn't lag a frame behind)
                var to = p + delta;
                if (player.FitsHere(world, to)) { player.transform.position = to; return true; }
                if (delta.y > 0f) return false;   // (lifted into a ceiling: it waits)
                return true;                       // (sideways into a wall: you stay, and it slides out from under you)
            }
            Vector3 newOffset = m.offset;
            if (!Overlaps(m, newOffset, p, r, h)) return true;
            // in its way: pushed ahead of it, just clear of its front
            float need = 0f;
            foreach (var g in m.blocks)
            {
                Vector3 c = g.start + newOffset;
                float d;
                if (m.dir.x > 0) d = (c.x + 0.5f) - (p.x - r);
                else if (m.dir.x < 0) d = (p.x + r) - (c.x - 0.5f);
                else if (m.dir.z > 0) d = (c.z + 0.5f) - (p.z - r);
                else if (m.dir.z < 0) d = (p.z + r) - (c.z - 0.5f);
                else if (m.dir.y > 0) d = (c.y + 0.5f) - p.y;
                else d = (p.y + h) - (c.y - 0.5f);
                if (d > need && d < 1.5f) need = d;
            }
            var shoved = p + (Vector3)m.dir * (need + 0.003f);
            if (!player.FitsHere(world, shoved)) return false;   // (pinned: it waits)
            player.transform.position = shoved;
            return true;
        }

        void Arrive(BlockWorld world, Move m)
        {
            m.done = true;
            // put down from the front back, each where it stopped (or, if something was put there meanwhile, the first free cell back
            // along the way it came)
            // (all put down together at the end - each chunk rebuilt once, not once a block: 2026-11-08, the stutter - so a cell
            // already chosen by one in front counts as taken for the ones behind)
            var taken = new HashSet<Vector3Int>();
            var cells = new List<Vector3Int>(m.blocks.Count); var ids = new List<ushort>(m.blocks.Count);
            bool Free(Vector3Int c) => world.CanReplace(c) && !taken.Contains(c);
            for (int i = m.blocks.Count - 1; i >= 0; i--)
            {
                var g = m.blocks[i];
                var at = g.from + m.dir * m.cells;
                int back = 0;
                while (!Free(at) && back < m.cells) { at -= m.dir; back++; }
                if (!Free(at)) at = g.from;
                // (and if even that's been filled: the first free cell above it, as a falling block settles - never lost)
                while (!Free(at) && at.y < world.WorldTopY) at += Vector3Int.up;
                g.restCell = at;
                g.doneAt = Time.time;
                g.go.transform.position = BlockWorld.CenterOf(at);
                if (Free(at)) { taken.Add(at); cells.Add(at); ids.Add(g.id); }
            }
            world.SetBlocks(cells, ids);
            foreach (var g in m.blocks)
                for (int k = 0; k <= m.cells; k++) reserved.Remove(g.from + m.dir * k);
        }

        void Recycle(Glide g)
        {
            g.go.SetActive(false);
            pool.Push(g);
        }

        /// <summary>Every glide put straight where it's going (saving).</summary>
        public static void FinishAll()
        {
            if (instance == null) return;
            var world = BlockWorld.Instance;
            if (world == null) return;
            foreach (var m in instance.moves)
            {
                if (m.done) continue;
                m.t = m.Duration;
                m.offset = m.Travel;
                instance.Arrive(world, m);
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
