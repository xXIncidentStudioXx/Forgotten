using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The far land over the fog, faked (2026-10-27, user: "there are parts that go over the fog wall i like that but i want
    /// to see them from farther away like the wall can we make fake renders for them"): every bit of the land that rises
    /// above the fog's lid - hilltops, spires, overhangs, the trees on them - as stand-in meshes of plain cubes over the
    /// whole walled land, drawn the way the far wall's stand-in is (the "Forgotten/Wall Impostor" shader, with each block's
    /// own textures). Like the far wall it cuts itself away where the real chunks are loaded, so the real blocks show near
    /// you and the stand-in carries on past them, as far as the land goes.
    ///
    /// With what's been built and dug (user: "can we do the same for player built structers"): the world's changes
    /// (BlockWorld.Edits) are laid over the generated land, so a tower raised over the fog shows from afar, and a hilltop
    /// dug away is gone from it too. The land is in pieces a chunk column (32 x 32) each; a change up in its band redoes
    /// just its piece (and the next piece over, at an edge), a couple of seconds later.
    ///
    /// Only full cubes (no standing grass, rocks, stairs, slabs or water); leaves are drawn solid. Built on a worker
    /// thread. Created by BlockWorld.
    /// </summary>
    public class FarLand : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const float Inset = 0.03f;   // faces sit this far inside their block, so a real block in the same place always wins
        const int Below = 2;         // cubes are drawn from this far under the fog's lid (6 until 2026-10-27 17:35: less to draw)
        const int TreeRoom = 18;     // how far above its ground a column may still have something (a tree) in it
        const int Tile = 4;          // the land is first sampled every this many blocks, to skip the low ground quickly
        const int Piece = 2 * Chunk.Size;   // one mesh per 2 x 2 chunk columns (one per chunk column until 17:35: fewer draws)
        const int ApplyPerFrame = 6;
        const float StartDelay = 5f;   // seconds after the world has loaded before the far land is first built
        float loadedAt = -1f;
        volatile bool cancelled;       // (set when this is destroyed: a build under way stops)        // finished pieces made into meshes a frame at most (no hitch when a whole build lands)
        const float RedoDelay = 2f;  // seconds after a change before its piece is redone (changes in a burst go together)

        // what each block id draws as: a material slot for its top, sides and bottom
        struct Look { public bool cube; public int top, side, bottom; public bool leaves; }

        readonly List<Material> materials = new List<Material>();   // (our own copies, on the stand-in shader)
        readonly Dictionary<Vector2Int, GameObject> pieces = new Dictionary<Vector2Int, GameObject>();
        readonly Dictionary<Vector2Int, MeshRenderer> pieceRenderers = new Dictionary<Vector2Int, MeshRenderer>();   // (each piece's, kept: not looked up every frame)
        readonly List<Built> toApply = new List<Built>();
        string builtKey;
        volatile bool working;
        List<Built> pending;
        readonly object pendingLock = new object();

        // what the worker keeps between builds (only ever touched by one worker at a time)
        Look[] looks;
        ushort top, surface, fill;
        int lo;
        WorldGenerator gen;
        Dictionary<long, int> heights = new Dictionary<long, int>();
        Dictionary<long, ushort[]> columns = new Dictionary<long, ushort[]>();

        // pieces waiting to be redone after a change, and when
        readonly HashSet<Vector2Int> dirty = new HashSet<Vector2Int>();
        float redoAt = -1f;

        class Built
        {
            public string key;
            public Vector2Int piece;
            public bool all;   // (a whole build: every piece not in the list is empty)
            public List<Vector3> verts = new List<Vector3>();
            public List<Vector3> normals = new List<Vector3>();
            public List<int>[] tris;
        }

        void LateUpdate()
        {
            if (world == null) return;
            var g = world.generator;
            string key = g.seed + "|" + (int)g.worldType + "|" + g.wallDistance + "|" + g.wallCenter + "|" + g.boundaryWall;

            // finished pieces: make their meshes
            List<Built> done = null;
            lock (pendingLock) { if (pending != null) { done = pending; pending = null; } }
            if (done != null) { if (done.Exists(b => b.key == key && b.all)) toApply.Clear(); toApply.AddRange(done); }
            if (toApply.Count > 0)
            {
                int n = Mathf.Min(ApplyPerFrame, toApply.Count);
                Apply(toApply.GetRange(0, n), key);
                toApply.RemoveRange(0, n);
            }
            HideNear();

            // changes made up in the band since last time: their pieces (and the next over, at an edge) are redone soon
            if (world.recentEditsOverflow) { world.recentEditsOverflow = false; world.recentEdits.Clear(); builtKey = null; }
            if (world.recentEdits.Count > 0)
            {
                foreach (var c in world.recentEdits)
                {
                    if (c.y < lo - 1) continue;
                    var p = PieceOf(c.x, c.z);
                    dirty.Add(p);
                    int lx = c.x - p.x * Piece, lz = c.z - p.y * Piece;
                    if (lx == 0) dirty.Add(p + Vector2Int.left);
                    if (lx == Piece - 1) dirty.Add(p + Vector2Int.right);
                    if (lz == 0) dirty.Add(p + Vector2Int.down);
                    if (lz == Piece - 1) dirty.Add(p + Vector2Int.up);
                }
                world.recentEdits.Clear();
                if (dirty.Count > 0 && redoAt < 0f) redoAt = Time.unscaledTime + RedoDelay;
            }

            if (working) return;
            // (not while the world is loading, nor for a few seconds after: the chunks round you come first)
            if (world.IsLoading) { loadedAt = -1f; return; }
            if (loadedAt < 0f) loadedAt = Time.unscaledTime;
            if (Time.unscaledTime < loadedAt + StartDelay) return;
            if (key != builtKey)
            {
                if (!Prepare()) return;
                builtKey = key;
                dirty.Clear(); redoAt = -1f;
                Begin(key, null);
            }
            else if (redoAt >= 0f && Time.unscaledTime >= redoAt && dirty.Count > 0)
            {
                var list = new List<Vector2Int>(dirty);
                dirty.Clear(); redoAt = -1f;
                Begin(key, list);
            }
        }

        static Vector2Int PieceOf(int x, int z) => new Vector2Int(Mathf.FloorToInt(x / (float)Piece), Mathf.FloorToInt(z / (float)Piece));

        // Hand a build to a worker: every piece (only = null), or just these.
        void Begin(string key, List<Vector2Int> only)
        {
            // the changes up in the band, copied here (the world's own list is only safe on this thread)
            var changes = new Dictionary<Vector3Int, ushort>();
            foreach (var kv in world.Edits) if (kv.Key.y >= lo - 1) changes[kv.Key] = kv.Value;
            working = true;
            // (its own thread, at low priority - 2026-10-27 18:17, user: "chunks are loading very slowly": it used to take
            //  one of the shared pool's threads, the ones the chunks are made on, for many seconds at a time)
            var thread = new System.Threading.Thread(() =>
            {
                List<Built> r = null;
                try { r = Build(key, only, changes); }
                catch (System.Exception e) { Debug.LogException(e); }
                if (!cancelled) lock (pendingLock) { if (r != null) { if (pending == null) pending = r; else pending.AddRange(r); } }
                working = false;
            }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "Far Land" };
            thread.Start();
        }

        // The table of looks (on the main thread: it reads the blocks' materials) and the world's ground blocks.
        bool Prepare()
        {
            var reg = world.registry;
            if (reg == null || world.fillBlock == null) return false;
            ushort t = world.topBlock != null ? reg.IdOf(world.topBlock) : (ushort)0;
            ushort s = world.surfaceBlock != null ? reg.IdOf(world.surfaceBlock) : (ushort)0;
            ushort f = reg.IdOf(world.fillBlock);
            if (s == 0) return false;
            if (t == 0) t = s;

            var shader = Shader.Find("Forgotten/Wall Impostor");
            if (shader == null) { Debug.LogWarning("[Forgotten] Wall Impostor shader not found (far land)."); enabled = false; return false; }
            ClearPieces();
            foreach (var m in materials) if (m != null) Destroy(m);
            materials.Clear();
            var slots = new Dictionary<(Material, bool), int>();
            int Slot(Material src, bool turn)
            {
                if (src == null) return -1;
                if (slots.TryGetValue((src, turn), out int found)) return found;
                var m = new Material(shader) { name = "Far Land " + src.name };
                var tex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null;
                if (tex != null)
                {
                    m.SetTexture("_BaseMap", tex);
                    if (src.HasProperty("_BumpMap") && src.GetTexture("_BumpMap") != null) m.SetTexture("_BumpMap", src.GetTexture("_BumpMap"));
                    if (src.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", src.GetFloat("_BumpScale"));
                    m.SetFloat("_HasTex", 1f);
                }
                else m.SetFloat("_HasTex", 0f);
                var c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                c.a = 1f;
                m.SetColor("_Color", c);
                m.SetFloat("_Turn", turn ? 1f : 0f);
                m.SetFloat("_Speckle", world.farWallSpeckle);
                int slot = materials.Count; materials.Add(m); slots[(src, turn)] = slot;
                return slot;
            }

            int n = reg.blocks.Count + 1;
            var table = new Look[n];
            for (int i = 1; i < n; i++)
            {
                var b = reg.Get((ushort)i);
                if (b == null || b.liquid || b.cross || b.lying != LyingShape.None || b.spike != SpikeShape.None || b.stair || b.height < 0.99f) continue;   // (nor a stalactite or stalagmite - 2026-11-07)
                bool spin = b.randomRotation;
                bool upright = b.topMaterial != null;   // (a separate top - grass - keeps its sides upright)
                table[i] = new Look
                {
                    cube = true,
                    top = Slot(b.MaterialForFace(2), spin),
                    side = Slot(b.MaterialForFace(0), spin && !upright),
                    bottom = Slot(b.MaterialForFace(3), spin),
                    leaves = b.seeThrough,
                };
            }

            // (a new world: the worker starts afresh)
            looks = table; top = t; surface = s; fill = f; gen = world.generator;
            lo = Mathf.FloorToInt(world.fogLevel + world.fogHeightAbove - 4f) - Below;   // (the fog's lid, as BlockWorld.UpdateVisibility has it)
            heights = new Dictionary<long, int>();
            columns = new Dictionary<long, ushort[]>();
            return true;
        }

        // ---------------- on a worker

        int Height(int x, int z)
        {
            long k = ((long)x << 32) ^ (uint)z;
            if (heights.TryGetValue(k, out int h)) return h;
            h = gen.InWall(x, z) ? int.MinValue : gen.HeightAt(x, z);
            heights[k] = h;
            return h;
        }

        // the generated blocks of one column from lo up (null: nothing of the land reaches up there)
        ushort[] Column(int x, int z)
        {
            long k = ((long)x << 32) ^ (uint)z;
            if (columns.TryGetValue(k, out var c)) return c;
            int h = Height(x, z);
            c = null;
            if (h != int.MinValue && h + TreeRoom >= lo)
            {
                int hi = h + TreeRoom;
                c = new ushort[hi - lo + 1];
                bool any = false;
                for (int y = lo; y <= hi; y++)
                {
                    ushort b = gen.NaturalBlockAt(x, y, z, top, surface, fill);
                    if (b < looks.Length && looks[b].cube) { c[y - lo] = b; any = true; }
                }
                if (!any) c = null;
            }
            if (columns.Count > 300000) columns.Clear();   // (kept small: they're quick to work out again)
            columns[k] = c;
            return c;
        }

        bool IsCube(ushort b) => b != 0 && b < looks.Length && looks[b].cube;

        // the block here as it is now: a change if there's one, else as the land grew (cubes only, 0 otherwise)
        ushort At(int x, int y, int z, Dictionary<Vector3Int, ushort> changes)
        {
            if (y < lo) return 0;
            if (changes.TryGetValue(new Vector3Int(x, y, z), out ushort ch)) return IsCube(ch) ? ch : (ushort)0;
            if (gen.InWall(x, z)) return 0;   // (the wall is the far wall's)
            var c = Column(x, z);
            return c == null || y - lo >= c.Length ? (ushort)0 : c[y - lo];
        }

        List<Built> Build(string key, List<Vector2Int> only, Dictionary<Vector3Int, ushort> changes)
        {
            var result = new List<Built>();
            if (!gen.boundaryWall) { result.Add(new Built { key = key, all = true, tris = new List<int>[0] }); return result; }
            int reach = gen.wallDistance;
            int x0 = gen.wallCenter.x - reach, x1 = gen.wallCenter.x + reach - 1;
            int z0 = gen.wallCenter.y - reach, z1 = gen.wallCenter.y + reach - 1;

            // the highest change in each column (a tower on low ground still gets looked at)
            var changeTop = new Dictionary<long, int>();
            foreach (var kv in changes)
            {
                if (!IsCube(kv.Value)) continue;
                long k = ((long)kv.Key.x << 32) ^ (uint)kv.Key.z;
                if (!changeTop.TryGetValue(k, out int t) || kv.Key.y > t) changeTop[k] = kv.Key.y;
            }
            var piecesWithChanges = new HashSet<Vector2Int>();
            foreach (var kv in changes) piecesWithChanges.Add(PieceOf(kv.Key.x, kv.Key.z));

            List<Vector2Int> todo = only;
            if (todo == null)
            {
                todo = new List<Vector2Int>();
                var a = PieceOf(x0, z0); var b = PieceOf(x1, z1);
                for (int pz = a.y; pz <= b.y; pz++)
                for (int px = a.x; px <= b.x; px++) todo.Add(new Vector2Int(px, pz));
            }

            int slotsCount = 0;
            foreach (var l in looks) if (l.cube) slotsCount = Mathf.Max(slotsCount, Mathf.Max(l.top, Mathf.Max(l.side, l.bottom)) + 1);

            foreach (var p in todo)
            {
                if (cancelled) break;
                var r = new Built { key = key, piece = p, all = only == null, tris = new List<int>[slotsCount] };
                for (int i = 0; i < slotsCount; i++) r.tris[i] = new List<int>();
                int px0 = Mathf.Max(p.x * Piece, x0), px1 = Mathf.Min(p.x * Piece + Piece - 1, x1);
                int pz0 = Mathf.Max(p.y * Piece, z0), pz1 = Mathf.Min(p.y * Piece + Piece - 1, z1);
                bool changed = piecesWithChanges.Contains(p);
                for (int tz = pz0; tz <= pz1; tz += Tile)
                for (int tx = px0; tx <= px1; tx += Tile)
                {
                    if (!changed)
                    {
                        // a tile whose ground is well under the lid at every sample is skipped
                        int best = int.MinValue;
                        for (int sz = 0; sz <= Tile; sz += Tile / 2)
                        for (int sx = 0; sx <= Tile; sx += Tile / 2)
                            best = Mathf.Max(best, Height(Mathf.Min(tx + sx, x1), Mathf.Min(tz + sz, z1)));
                        if (best == int.MinValue || best + TreeRoom + 8 < lo) continue;   // (8: room for a bump between samples)
                    }
                    for (int z = tz; z < tz + Tile && z <= pz1; z++)
                    for (int x = tx; x < tx + Tile && x <= px1; x++)
                    {
                        var col = gen.InWall(x, z) ? null : Column(x, z);
                        int hi = col != null ? lo + col.Length - 1 : lo - 1;
                        if (changeTop.TryGetValue(((long)x << 32) ^ (uint)z, out int ct)) hi = Mathf.Max(hi, ct);
                        for (int y = lo; y <= hi; y++)
                        {
                            ushort b = At(x, y, z, changes);
                            if (b == 0) continue;
                            var look = looks[b];
                            Face(r, look, x, y, z, 0, At(x + 1, y, z, changes));
                            Face(r, look, x, y, z, 1, At(x - 1, y, z, changes));
                            Face(r, look, x, y, z, 2, At(x, y + 1, z, changes));
                            if (y > lo) Face(r, look, x, y, z, 3, At(x, y - 1, z, changes));
                            Face(r, look, x, y, z, 4, At(x, y, z + 1, changes));
                            Face(r, look, x, y, z, 5, At(x, y, z - 1, changes));
                        }
                    }
                }
                result.Add(r);
            }
            return result;
        }

        static readonly Vector3[] Normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        // One face of a cube, if its neighbour doesn't hide it (a solid cube does; leaves only hide leaves).
        void Face(Built r, Look look, int x, int y, int z, int face, ushort next)
        {
            if (IsCube(next) && (!looks[next].leaves || look.leaves)) return;
            int slot = face == 2 ? look.top : face == 3 ? look.bottom : look.side;
            if (slot < 0) return;
            Vector3 n = Normals[face];
            // the face's middle, a hair inside the block, and its two edges
            Vector3 c = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) + n * (0.5f - Inset);
            Vector3 u, v;
            if (face < 2) { u = new Vector3(0, 0, 0.5f); v = new Vector3(0, 0.5f, 0); }
            else if (face < 4) { u = new Vector3(0.5f, 0, 0); v = new Vector3(0, 0, 0.5f); }
            else { u = new Vector3(0.5f, 0, 0); v = new Vector3(0, 0.5f, 0); }
            int i = r.verts.Count;
            r.verts.Add(c - u - v); r.verts.Add(c + u - v); r.verts.Add(c + u + v); r.verts.Add(c - u + v);
            for (int k = 0; k < 4; k++) r.normals.Add(n);
            var t = r.tris[slot];
            // (the shader draws both sides, so the winding doesn't matter)
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        // ---------------- back on the main thread

        void Apply(List<Built> list, string key)
        {
            foreach (var r in list)
            {
                if (r.key != key) continue;   // (from a world since left)
                pieces.TryGetValue(r.piece, out var go);
                if (r.verts.Count == 0)
                {
                    if (go != null) { DestroyPiece(go); pieces.Remove(r.piece); pieceRenderers.Remove(r.piece); }
                    continue;
                }
                if (go == null)
                {
                    go = new GameObject("Far Land " + r.piece.x + "," + r.piece.y);
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    pieces[r.piece] = go;
                    pieceRenderers[r.piece] = mr;
                }
                var mf = go.GetComponent<MeshFilter>();
                var mesh = mf.sharedMesh;
                if (mesh == null) { mesh = new Mesh { name = go.name }; mf.sharedMesh = mesh; }
                mesh.Clear();
                mesh.indexFormat = r.verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
                mesh.SetVertices(r.verts);
                mesh.SetNormals(r.normals);
                // only the materials this piece uses
                var used = new List<int>();
                for (int i = 0; i < r.tris.Length; i++) if (r.tris[i].Count > 0) used.Add(i);
                mesh.subMeshCount = used.Count;
                var mats = new Material[used.Count];
                for (int k = 0; k < used.Count; k++)
                {
                    mesh.SetTriangles(r.tris[used[k]], k, false);
                    mats[k] = used[k] < materials.Count ? materials[used[k]] : null;
                }
                mesh.RecalculateBounds();
                go.GetComponent<MeshRenderer>().sharedMaterials = mats;
            }
        }

        // A piece wholly inside the square where the real chunks are loaded is cut away by the shader anyway:
        // don't draw it at all (its vertices cost even when every pixel is cut).
        void HideNear()
        {
            float clear = Mathf.Max(0f, world.LoadRadius - 4f);   // (as WallImpostor sets _WallImpostorClear)
            Vector3 v = world.ViewerPosition;
            foreach (var kv in pieces)
            {
                if (kv.Value == null) continue;
                float ax = kv.Key.x * Piece, az = kv.Key.y * Piece;
                float far = Mathf.Max(Mathf.Max(Mathf.Abs(ax - v.x), Mathf.Abs(ax + Piece - v.x)), Mathf.Max(Mathf.Abs(az - v.z), Mathf.Abs(az + Piece - v.z)));
                if (!pieceRenderers.TryGetValue(kv.Key, out var mr) || mr == null) pieceRenderers[kv.Key] = mr = kv.Value.GetComponent<MeshRenderer>();
                bool show = far > clear;
                if (mr != null && mr.enabled != show) mr.enabled = show;
            }
        }

        static void DestroyPiece(GameObject go)
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            Destroy(go);
        }

        void ClearPieces()
        {
            foreach (var go in pieces.Values) if (go != null) DestroyPiece(go);
            pieces.Clear(); pieceRenderers.Clear();
        }

        void OnDestroy()
        {
            cancelled = true;
            ClearPieces();
            foreach (var m in materials) if (m != null) Destroy(m);
        }
    }
}
