using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forgotten.Player
{
    /// <summary>
    /// Ores seen (2026-10-27, user: "let me see ores in ghost mode" - "lets say gravel sand and clay are ores"; 19:28
    /// "make seeing ore f9": F9 switches it on and off, any time in creative, ghost or not). While it's on, every block of sand, gravel and clay in the loaded world shows through
    /// the rock as a see-through block of its colour (sand gold, gravel blue-grey, clay rust): fainter where stone is in
    /// the way, a light tint where you can see it directly. Only the outside of each patch is drawn (faces where the ore
    /// meets something else), so a seam reads as one shape. Far patches are a little fainter (down to FarAlpha at FarFade).
    ///
    /// Which blocks count: Kinds (by BlockType.id). A real ore later is one more line there.
    ///
    /// Each loaded chunk gets its own mesh, made nearest first (BudgetMs a frame), kept until the chunk leaves or is
    /// loaded again; the chunks round you (NearChunks) are redone every RescanSeconds, for digging. Nothing is read or
    /// drawn while it's off. Not saved: every play starts with it off. (It reuses the way the short-lived cave outline worked; that file, CaveOutline.cs, is empty.)
    /// </summary>
    public class OreSight : MonoBehaviour
    {
        // the "ores": block id, colour
        static readonly (string id, Color color)[] Kinds =
        {
            ("sand",   new Color(1.00f, 0.84f, 0.42f)),
            ("gravel", new Color(0.66f, 0.72f, 0.86f)),
            ("clay",   new Color(0.90f, 0.48f, 0.32f)),
            ("iron_scrap_ore",  new Color(0.78f, 0.36f, 0.16f)),   // (iron scrap ore, rust - 2026-11-08 21:04)
            ("iron_scrap_dirt", new Color(0.62f, 0.30f, 0.14f)),
        };
        const float HiddenAlpha = 0.45f, SeenAlpha = 0.22f;   // (through rock / in plain sight, over the block itself)
        const float FarFade = 96f, FarAlpha = 0.55f;
        const int S = Chunk.Size, P = S + 2;     // (a chunk, and a chunk with one cell of its neighbours round it)
        const float BudgetMs = 3f, RescanSeconds = 2f, ListSeconds = 0.5f, Out = 0.003f;
        const int NearChunks = 1, ReachUp = 3;
        static readonly int ColorId = Shader.PropertyToID("_Color");

        /// <summary>Ores shown (F9, creative only).</summary>
        public static bool Showing { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShowing() { Showing = false; }

        // F9 (creative only, not while the menu or the inventory is up): on and off, with a note
        void UpdateKey()
        {
            if (!MainMenu.Creative) { Showing = false; return; }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.f9Key.wasPressedThisFrame || MainMenu.IsOpen || Inventory.Busy) return;
            Showing = !Showing;
            var note = Inventory.Instance;
            if (note != null) note.Say(Showing ? "ores shown (F9)" : "ores hidden (F9)");
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<OreSight>() != null) return;
            var go = new GameObject("Ore Sight");
            DontDestroyOnLoad(go);
            go.AddComponent<OreSight>();
        }

        sealed class Piece { public Mesh mesh; public ushort[] data; public float built = -999f; public bool empty = true; }

        readonly Dictionary<Vector3Int, Piece> pieces = new Dictionary<Vector3Int, Piece>();
        readonly List<Vector3Int> order = new List<Vector3Int>();
        readonly List<Vector3Int> gone = new List<Vector3Int>();
        readonly HashSet<Vector3Int> inReach = new HashSet<Vector3Int>();
        readonly byte[] cells = new byte[P * P * P];   // (0: not an ore; else 1 + its place in Kinds)
        byte[] kindOf;                                  // (by numeric block id)
        BlockRegistry kindsFor;
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Color32> colors = new List<Color32>();
        readonly List<int> tris = new List<int>();
        readonly System.Diagnostics.Stopwatch clock = new System.Diagnostics.Stopwatch();
        MaterialPropertyBlock props;
        Material seenMat, hiddenMat;
        PlayerController player;
        Vector3Int listedAt = new Vector3Int(int.MinValue, 0, 0);
        float listedTime = -999f;

        static int I(int x, int y, int z) => x + P * (z + P * y);

        void OnDestroy()
        {
            Clear();
            if (seenMat != null) Destroy(seenMat);
            if (hiddenMat != null) Destroy(hiddenMat);
        }

        void Clear()
        {
            foreach (var p in pieces.Values) if (p.mesh != null) Destroy(p.mesh);
            pieces.Clear(); order.Clear(); inReach.Clear();
            listedAt = new Vector3Int(int.MinValue, 0, 0);
        }

        void LateUpdate()
        {
            UpdateKey();
            var world = BlockWorld.Instance;
            if (!Showing || world == null || world.registry == null)
            {
                if (pieces.Count > 0) Clear();
                return;
            }
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (player == null) return;
            if (kindOf == null || kindsFor != world.registry) MakeKinds(world.registry);
            Vector3 at = player.transform.position;
            var pc = BlockWorld.ChunkOf(Vector3Int.FloorToInt(at));

            if (pc != listedAt || Time.time - listedTime > ListSeconds) List(world, pc, at);
            Build(world, pc);
            Draw(at);
        }

        // which numeric ids are ores (and which), from the registry
        void MakeKinds(BlockRegistry registry)
        {
            kindsFor = registry;
            kindOf = new byte[65536];
            for (int i = 0; i < registry.blocks.Count; i++)
            {
                var b = registry.blocks[i];
                if (b == null) continue;
                for (int k = 0; k < Kinds.Length; k++)
                    if (b.id == Kinds[k].id) kindOf[registry.IdOf(b)] = (byte)(k + 1);
            }
        }

        // the loaded chunks in reach, nearest first; chunks gone (or loaded again) are let go
        void List(BlockWorld world, Vector3Int pc, Vector3 at)
        {
            listedAt = pc; listedTime = Time.time;
            int across = Mathf.CeilToInt(world.LoadRadius / S) + 1;
            order.Clear(); inReach.Clear();
            for (int dy = -ReachUp; dy <= ReachUp; dy++)
            for (int dz = -across; dz <= across; dz++)
            for (int dx = -across; dx <= across; dx++)
            {
                var cc = new Vector3Int(pc.x + dx, pc.y + dy, pc.z + dz);
                if (world.LoadedChunkData(cc) == null) continue;
                order.Add(cc); inReach.Add(cc);
            }
            order.Sort((a, b) => Away(a, at).CompareTo(Away(b, at)));
            gone.Clear();
            foreach (var kv in pieces)
                if (!inReach.Contains(kv.Key) || world.LoadedChunkData(kv.Key) != kv.Value.data) gone.Add(kv.Key);
            foreach (var cc in gone)
            {
                if (pieces[cc].mesh != null) Destroy(pieces[cc].mesh);
                pieces.Remove(cc);
            }
        }

        static float Away(Vector3Int cc, Vector3 at) => ((Vector3)(cc * S) + Vector3.one * (S * 0.5f) - at).sqrMagnitude;

        // chunks nearest first, until this frame's budget is spent: new ones, then stale ones round you
        void Build(BlockWorld world, Vector3Int pc)
        {
            clock.Restart();
            foreach (var cc in order)
            {
                if (clock.Elapsed.TotalMilliseconds >= BudgetMs) return;
                bool near = Mathf.Abs(cc.x - pc.x) <= NearChunks && Mathf.Abs(cc.y - pc.y) <= NearChunks && Mathf.Abs(cc.z - pc.z) <= NearChunks;
                if (pieces.TryGetValue(cc, out var p) && !(near && Time.time - p.built > RescanSeconds)) continue;
                if (p == null) { p = new Piece(); pieces[cc] = p; }
                p.data = world.LoadedChunkData(cc);
                if (p.data != null) Make(world, cc, p);
                p.built = Time.time;
            }
        }

        // the six faces: outward normal, and the face's corners (a unit cell's, wound to face out)
        static readonly Vector3Int[] Dirs =
        {
            new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0),
            new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };
        static readonly Vector3[][] Corners =
        {
            new[] { new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(1, 1, 1), new Vector3(1, 0, 1) },
            new[] { new Vector3(0, 0, 1), new Vector3(0, 1, 1), new Vector3(0, 1, 0), new Vector3(0, 0, 0) },
            new[] { new Vector3(0, 1, 0), new Vector3(0, 1, 1), new Vector3(1, 1, 1), new Vector3(1, 1, 0) },
            new[] { new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1), new Vector3(0, 0, 1) },
            new[] { new Vector3(0, 0, 0), new Vector3(0, 1, 0), new Vector3(1, 1, 0), new Vector3(1, 0, 0) },
        };

        // one chunk: every face where an ore meets anything else
        void Make(BlockWorld world, Vector3Int cc, Piece piece)
        {
            var origin = cc * S - Vector3Int.one;   // (world cell of padded index 0)
            var data = piece.data;
            bool any = false;
            for (int i = 0; i < data.Length && !any; i++) any = kindOf[data[i]] != 0;
            if (!any) { piece.empty = true; SetMesh(piece, origin); return; }   // (no ore in it: skip the neighbours too)

            for (int y = 0; y < P; y++)
            for (int z = 0; z < P; z++)
            for (int x = 0; x < P; x++)
            {
                int lx = x - 1, ly = y - 1, lz = z - 1;
                ushort id = lx >= 0 && lx < S && ly >= 0 && ly < S && lz >= 0 && lz < S
                    ? data[Chunk.Index(lx, ly, lz)]
                    : world.GetBlockId(new Vector3Int(origin.x + x, origin.y + y, origin.z + z));
                cells[I(x, y, z)] = kindOf[id];
            }

            verts.Clear(); colors.Clear(); tris.Clear();
            for (int y = 1; y <= S; y++)
            for (int z = 1; z <= S; z++)
            for (int x = 1; x <= S; x++)
            {
                byte k = cells[I(x, y, z)];
                if (k == 0) continue;
                Color32 c = Kinds[k - 1].color;
                var basePos = origin + new Vector3Int(x, y, z);
                for (int f = 0; f < 6; f++)
                {
                    var d = Dirs[f];
                    if (cells[I(x + d.x, y + d.y, z + d.z)] == k) continue;   // (the same ore carries on: inside the patch)
                    int b = verts.Count;
                    Vector3 push = (Vector3)d * Out;   // (a hair outside, so it sits over the block's own face)
                    var cs = Corners[f];
                    for (int j = 0; j < 4; j++) { verts.Add(basePos + cs[j] + push); colors.Add(c); }
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            }
            piece.empty = verts.Count == 0;
            SetMesh(piece, origin);
        }

        void SetMesh(Piece piece, Vector3Int origin)
        {
            if (piece.empty)
            {
                if (piece.mesh != null) { Destroy(piece.mesh); piece.mesh = null; }
                return;
            }
            if (piece.mesh == null) piece.mesh = new Mesh { name = "Ore Sight", indexFormat = IndexFormat.UInt32 };
            var m = piece.mesh;
            m.Clear();
            m.SetVertices(verts);
            m.SetColors(colors);
            m.SetTriangles(tris, 0, false);
            m.bounds = new Bounds(origin + Vector3.one * (P * 0.5f), Vector3.one * P);
        }

        void Draw(Vector3 at)
        {
            if (hiddenMat == null) hiddenMat = NewMat(CompareFunction.Greater, 3990);   // (only where something's in front)
            if (seenMat == null) seenMat = NewMat(CompareFunction.LessEqual, 3991);
            if (seenMat == null || hiddenMat == null) return;
            if (props == null) props = new MaterialPropertyBlock();
            foreach (var p in pieces.Values)
            {
                if (p.empty || p.mesh == null) continue;
                var b = p.mesh.bounds;
                float far = Mathf.Lerp(1f, FarAlpha, Mathf.Clamp01(Mathf.Sqrt(b.SqrDistance(at)) / FarFade));
                var rp = new RenderParams(hiddenMat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = b, matProps = props };
                props.SetColor(ColorId, new Color(1f, 1f, 1f, HiddenAlpha * far));
                Graphics.RenderMesh(rp, p.mesh, 0, Matrix4x4.identity);
                rp.material = seenMat;
                props.SetColor(ColorId, new Color(1f, 1f, 1f, SeenAlpha * far));
                Graphics.RenderMesh(rp, p.mesh, 0, Matrix4x4.identity);
            }
        }

        static Material NewMat(CompareFunction test, int queue)
        {
            var sh = Shader.Find("Hidden/Internal-Colored");
            if (sh == null) return null;
            var m = new Material(sh) { name = "Ore Sight", hideFlags = HideFlags.HideAndDontSave, renderQueue = queue };
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_Cull", (int)CullMode.Back);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_ZTest", (int)test);
            return m;
        }
    }
}
