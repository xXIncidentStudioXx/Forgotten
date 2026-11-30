using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Mining feedback. Each blow knocks the block away from the face that was hit - pushed straight in, then sprung straight back
    /// (2026-11-01 00:10, user: "lets change how blocks break when using tools the side u hit moves the block away and comes back";
    /// Knock, from BlockInteractor as each blow lands). It knocks a little further the closer it is to breaking. Between blows it
    /// sits still. (Till then it rocked back and forth all the while it was being broken.) The real block is hidden by the block
    /// shader while a full copy of it (same textures, same rotations) moves, so no gaps open into the blocks around it. The copy is
    /// drawn at the block's own size (it was a little larger till 2026-11-01 01:22 - it looked to grow when hit).
    /// </summary>
    public class BreakWobble
    {
        static readonly int BreakCellId = Shader.PropertyToID("_BreakCell");
        static readonly int BreakProxyId = Shader.PropertyToID("_BreakProxy");

        /// <summary>How far a blow pushes it in (blocks): at the first blow, and just before it breaks.</summary>
        public float startPush = 0.035f, endPush = 0.06f;
        /// <summary>How long the push in takes, and the spring back (seconds).</summary>
        public float pushIn = 0.05f, springBack = 0.22f;
        public float scale = 1f;   // (its own size - 2026-11-01 01:22, user: "lets make the block not grow"; drawn 1.05 till then, so it swelled when struck)
        Vector3 knockDir;           // (away from the face hit - into the block)
        // a plant (2026-11-01 23:16, user: "plants need a breaking animation for the knife too"): its copy built as the world draws it - four
        // pictures in a # (ChunkMesher.AddCross) - standing on its cell's floor, and each cut bends it away from the blade about its foot and lets
        // it spring back; struck from above or below it's pressed down instead
        bool plant;
        int plantTall = 1;
        /// <summary>How far a cut bends a plant over (degrees), first cut and last; how far a cut from above presses it down (of its height).</summary>
        public float startBend = 12f, endBend = 22f, pressDown = 0.18f;
        float knockAt = -10f;       // (when the last blow landed)

        readonly GameObject go;
        readonly MeshRenderer renderer;
        readonly Mesh mesh;
        // the socket (2026-11-01 20:38, user: "when i hit a block and when it moves i can see thru the conected blocks and thru the world can we
        // load neboring blocks to stop this"): the faces of the blocks round it that face it - never drawn, since it covers them - drawn while
        // it's being broken, standing still in place, so when a blow pushes it in, its neighbours' own faces show in the gap, not the void
        readonly GameObject socketGo;
        readonly MeshRenderer socketRenderer;
        readonly Mesh socketMesh, scratch;
        readonly MaterialPropertyBlock mpb = new MaterialPropertyBlock();
        Vector3Int shownCell;
        ushort shownId;
        bool built;

        public BreakWobble()
        {
            go = new GameObject("Breaking Block");
            mesh = new Mesh { name = "Breaking Block" };
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // the real block's shadow stays
            mpb.SetFloat(BreakProxyId, 1f);
            go.SetActive(false);
            socketGo = new GameObject("Breaking Block Socket");
            socketMesh = new Mesh { name = "Breaking Block Socket" };
            scratch = new Mesh { name = "Breaking Block Socket (scratch)" };
            socketGo.AddComponent<MeshFilter>().sharedMesh = socketMesh;
            socketRenderer = socketGo.AddComponent<MeshRenderer>();
            socketRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            socketGo.SetActive(false);
            Hide();
        }

        // a plant's copy: ChunkMesher.AddCross's four pictures in a #, each seen from both sides, jittered and its look picked by the cell as
        // the world does it, lit by its cell's sky; the pivot at the middle of the cell's floor
        readonly System.Collections.Generic.List<Vector3> pv = new System.Collections.Generic.List<Vector3>(), pn = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector2> pu = new System.Collections.Generic.List<Vector2>();
        readonly System.Collections.Generic.List<Vector4> pt = new System.Collections.Generic.List<Vector4>(), p1 = new System.Collections.Generic.List<Vector4>();
        readonly System.Collections.Generic.List<Color32> pc = new System.Collections.Generic.List<Color32>();
        readonly System.Collections.Generic.List<int> ptri = new System.Collections.Generic.List<int>();
        Material[] BuildPlant(BlockWorld world, ushort id, BlockType type, Vector3Int cell)
        {
            pv.Clear(); pn.Clear(); pu.Clear(); pt.Clear(); p1.Clear(); pc.Clear(); ptri.Clear();
            var mat = type.MaterialForFace(0);
            byte sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z);
            var light = new Color32(sky, sky, sky, 255); var corners = Vector4.one * (sky / 255f);
            uint h = unchecked((uint)(cell.x * 73856093) ^ (uint)(cell.y * 19349663) ^ (uint)(cell.z * 83492791));
            float jx = ((h & 0xFF) / 255f - 0.5f) * 0.12f, jz = (((h >> 8) & 0xFF) / 255f - 0.5f) * 0.12f;
            const float r = 0.47f, off = 0.2f;
            int tall = Mathf.Clamp(type.crossHeight, 1, 3);
            plantTall = tall;
            float top = tall - 0.05f;
            var cm = type.material;
            int looks = cm != null && cm.HasProperty("_Frames") ? Mathf.Max(1, Mathf.RoundToInt(cm.GetFloat("_Frames"))) : 1;
            looks = Mathf.Max(1, looks / tall);
            int pick = (int)((h >> 16) % 100);
            int look = looks != 3 ? (int)((h >> 16) % (uint)looks) : pick < 45 ? 0 : pick < 80 ? 1 : 2;
            var ends = new[]
            {
                (new Vector3(-r, 0, -off + jz), new Vector3(r, 0, -off + jz)), (new Vector3(-r, 0, off + jz), new Vector3(r, 0, off + jz)),
                (new Vector3(-off + jx, 0, -r), new Vector3(-off + jx, 0, r)), (new Vector3(off + jx, 0, -r), new Vector3(off + jx, 0, r)),
            };
            const float Edge = 0.0005f;
            for (int q = 0; q < 4; q++)
                for (int side = 0; side < 2; side++)
                {
                    var a = side == 0 ? ends[q].Item1 : ends[q].Item2;
                    var b2 = side == 0 ? ends[q].Item2 : ends[q].Item1;
                    int b = pv.Count;
                    pv.Add(a); pv.Add(a + Vector3.up * top); pv.Add(b2 + Vector3.up * top); pv.Add(b2);
                    int u0 = side ^ (q & 1);
                    float v0 = look * tall + Edge, v1 = look * tall + tall - Edge;
                    float ua = u0 == 0 ? Edge : 1f - Edge, ub = 1f - ua;
                    pu.Add(new Vector2(ua, v0)); pu.Add(new Vector2(ua, v1)); pu.Add(new Vector2(ub, v1)); pu.Add(new Vector2(ub, v0));
                    var tangent = (b2 - a).normalized;
                    for (int k = 0; k < 4; k++) { pn.Add(Vector3.up); pt.Add(new Vector4(tangent.x, tangent.y, tangent.z, 1f)); pc.Add(light); p1.Add(corners); }
                    ptri.Add(b); ptri.Add(b + 1); ptri.Add(b + 2); ptri.Add(b); ptri.Add(b + 2); ptri.Add(b + 3);
                }
            mesh.Clear();
            mesh.SetVertices(pv); mesh.SetNormals(pn); mesh.SetUVs(0, pu); mesh.SetTangents(pt); mesh.SetColors(pc); mesh.SetUVs(1, p1);
            mesh.subMeshCount = 1; mesh.SetTriangles(ptri, 0, false);
            mesh.RecalculateBounds();
            return mat != null ? new[] { mat } : new Material[0];
        }

        // a stalactite's or stalagmite's copy (2026-11-07): its cell of the spike as ChunkMesher.AddSpike draws it - its place in the spike
        // counted up and down the column, the whole spike's seed from its root - lit by its cell's sky, centred on the cell as the cube's is
        readonly System.Collections.Generic.List<Vector3> kv = new System.Collections.Generic.List<Vector3>(), kn = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector2> ku = new System.Collections.Generic.List<Vector2>();
        readonly System.Collections.Generic.List<Vector4> kt = new System.Collections.Generic.List<Vector4>();
        Material[] BuildSpike(BlockWorld world, ushort id, BlockType type, Vector3Int cell)
        {
            bool hanging = type.spike == SpikeShape.Hanging;
            int rootDir = hanging ? 1 : -1;
            int toRoot = 0, toTip = 0;
            while (toRoot < SpikeModels.MaxLength - 1 && world.GetBlockId(cell + Vector3Int.up * (rootDir * (toRoot + 1))) == id) toRoot++;
            while (toTip < SpikeModels.MaxLength - 1 && world.GetBlockId(cell - Vector3Int.up * (rootDir * (toTip + 1))) == id) toTip++;
            uint seed = LyingModels.CellSeed(cell.x, cell.y + rootDir * toRoot, cell.z);
            kv.Clear(); kn.Clear(); ku.Clear(); kt.Clear(); pc.Clear(); p1.Clear(); ptri.Clear();
            SpikeModels.Build(hanging, toRoot, toTip, seed, kv, kn, ku, kt);
            byte sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z);
            var light = new Color32(sky, sky, sky, 255); var corners = Vector4.one * (sky / 255f);
            var half = Vector3.one * 0.5f;
            for (int i = 0; i < kv.Count; i++) { kv[i] -= half; pc.Add(light); p1.Add(corners); ptri.Add(i); }
            mesh.Clear();
            mesh.SetVertices(kv); mesh.SetNormals(kn); mesh.SetUVs(0, ku); mesh.SetTangents(kt); mesh.SetColors(pc); mesh.SetUVs(1, p1);
            mesh.subMeshCount = 1; mesh.SetTriangles(ptri, 0, false);
            mesh.RecalculateBounds();
            var mat = type.MaterialForFace(0);
            return mat != null ? new[] { mat } : new Material[0];
        }

        // a crude door half's copy (2026-11-27): DoorShape's quads for how it stands, lit by its cell's sky, centred on the cell as the cube's is
        Material[] BuildDoor(BlockWorld world, BlockType type, Vector3Int cell)
        {
            kv.Clear(); kn.Clear(); ku.Clear(); kt.Clear(); pc.Clear(); p1.Clear(); ptri.Clear();
            byte sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z);
            var light = new Color32(sky, sky, sky, 255); var corners = Vector4.one * (sky / 255f);
            var half = Vector3.one * 0.5f;
            foreach (var q in DoorShape.QuadsFor(type.facing, type.doorOpen, type.doorTop))
            {
                int b = kv.Count;
                Vector3 n = Chunk.Dirs[q.face];
                var tg = Chunk.FaceTangents[q.face * 4];
                kv.Add(q.c0 - half); kv.Add(q.c1 - half); kv.Add(q.c2 - half); kv.Add(q.c3 - half);
                ku.Add(q.u0); ku.Add(q.u1); ku.Add(q.u2); ku.Add(q.u3);
                for (int k = 0; k < 4; k++) { kn.Add(n); kt.Add(tg); pc.Add(light); p1.Add(corners); }
                ptri.Add(b); ptri.Add(b + 1); ptri.Add(b + 2); ptri.Add(b); ptri.Add(b + 2); ptri.Add(b + 3);
            }
            mesh.Clear();
            mesh.SetVertices(kv); mesh.SetNormals(kn); mesh.SetUVs(0, ku); mesh.SetTangents(kt); mesh.SetColors(pc); mesh.SetUVs(1, p1);
            mesh.subMeshCount = 1; mesh.SetTriangles(ptri, 0, false);
            mesh.RecalculateBounds();
            var mat = type.MaterialForFace(0);
            return mat != null ? new[] { mat } : new Material[0];
        }

        // a Glass Pane's copy (2026-11-20): PaneShape's quads for the sides it joins (a pane or a solid block beside it, as ChunkMesher works
        // it out), lit by its cell's sky, centred on the cell as the cube's is
        Material[] BuildPane(BlockWorld world, BlockType type, Vector3Int cell)
        {
            bool J(Vector3Int d)
            {
                ushort n = world.GetBlockId(cell + d);
                if (n == BlockRegistry.Air) return false;
                var t = world.registry.Get(n);
                return world.IsOpaque(n) || (t != null && t.pane);
            }
            int j = (J(Vector3Int.right) ? PaneShape.E : 0) | (J(Vector3Int.left) ? PaneShape.W : 0) | (J(new Vector3Int(0, 0, -1)) ? PaneShape.S : 0) | (J(new Vector3Int(0, 0, 1)) ? PaneShape.N : 0);
            kv.Clear(); kn.Clear(); ku.Clear(); kt.Clear(); pc.Clear(); p1.Clear(); ptri.Clear();
            byte sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z);
            var light = new Color32(sky, sky, sky, 255); var corners = Vector4.one * (sky / 255f);
            var half = Vector3.one * 0.5f;
            foreach (var q in PaneShape.QuadsFor(j))
            {
                int b = kv.Count;
                Vector3 n = Chunk.Dirs[q.face];
                var tg = Chunk.FaceTangents[q.face * 4];
                kv.Add(q.c0 - half); kv.Add(q.c1 - half); kv.Add(q.c2 - half); kv.Add(q.c3 - half);
                ku.Add(q.u0); ku.Add(q.u1); ku.Add(q.u2); ku.Add(q.u3);
                for (int k = 0; k < 4; k++) { kn.Add(n); kt.Add(tg); pc.Add(light); p1.Add(corners); }
                ptri.Add(b); ptri.Add(b + 1); ptri.Add(b + 2); ptri.Add(b); ptri.Add(b + 2); ptri.Add(b + 3);
            }
            mesh.Clear();
            mesh.SetVertices(kv); mesh.SetNormals(kn); mesh.SetUVs(0, ku); mesh.SetTangents(kt); mesh.SetColors(pc); mesh.SetUVs(1, p1);
            mesh.subMeshCount = 1; mesh.SetTriangles(ptri, 0, false);
            mesh.RecalculateBounds();
            var mat = type.MaterialForFace(0);
            return mat != null ? new[] { mat } : new Material[0];
        }

        // the six neighbours' faces that face the cell, in one mesh (centred on the cell, as the copy is), each in its block's own look:
        // each neighbour built whole as a lone block would be (Chunk.BuildBlockMesh), and only its face toward the cell kept
        static readonly Vector3Int[] Around = { Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        readonly System.Collections.Generic.List<Vector3> sv = new System.Collections.Generic.List<Vector3>(), sn = new System.Collections.Generic.List<Vector3>(), tv = new System.Collections.Generic.List<Vector3>(), tn = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector2> su = new System.Collections.Generic.List<Vector2>(), tu = new System.Collections.Generic.List<Vector2>();
        readonly System.Collections.Generic.List<Vector4> st = new System.Collections.Generic.List<Vector4>(), s1 = new System.Collections.Generic.List<Vector4>(), tt = new System.Collections.Generic.List<Vector4>(), t1 = new System.Collections.Generic.List<Vector4>();
        readonly System.Collections.Generic.List<Color32> sc = new System.Collections.Generic.List<Color32>(), tc = new System.Collections.Generic.List<Color32>();
        readonly System.Collections.Generic.List<int> ti = new System.Collections.Generic.List<int>();
        readonly System.Collections.Generic.Dictionary<Material, System.Collections.Generic.List<int>> sTris = new System.Collections.Generic.Dictionary<Material, System.Collections.Generic.List<int>>();
        readonly System.Collections.Generic.List<Material> sOrder = new System.Collections.Generic.List<Material>();
        void BuildSocket(BlockWorld world, Vector3Int cell)
        {
            sv.Clear(); sn.Clear(); su.Clear(); st.Clear(); sc.Clear(); s1.Clear(); sOrder.Clear();
            foreach (var l in sTris.Values) l.Clear();
            foreach (var d in Around)
            {
                var n = cell + d;
                ushort nid = world.GetBlockId(n);
                if (nid == BlockRegistry.Air) continue;
                var nt = world.registry.Get(nid);
                if (nt == null || nt.liquid || nt.cross || nt.lying != LyingShape.None || nt.spike != SpikeShape.None || nt.stair || nt.table || nt.box || nt.furnace || nt.anvil || nt.pane || nt.door) continue;   // (only plain cubes - and slabs, as BuildBlockMesh draws them)
                var mats = Chunk.BuildBlockMesh(world, nid, n, scratch);
                scratch.GetVertices(tv); scratch.GetNormals(tn); scratch.GetUVs(0, tu); scratch.GetTangents(tt); scratch.GetColors(tc); scratch.GetUVs(1, t1);
                Vector3 toward = -(Vector3)d;
                for (int m = 0; m < mats.Length; m++)
                {
                    scratch.GetTriangles(ti, m);
                    for (int i = 0; i + 2 < ti.Count; i += 3)
                    {
                        if (Vector3.Dot(tn[ti[i]], toward) < 0.99f) continue;   // (only the face toward the cell)
                        if (!sTris.TryGetValue(mats[m], out var list)) sTris[mats[m]] = list = new System.Collections.Generic.List<int>();
                        if (list.Count == 0) sOrder.Add(mats[m]);
                        for (int k = 0; k < 3; k++)
                        {
                            int v = ti[i + k];
                            list.Add(sv.Count);
                            sv.Add(tv[v] + (Vector3)d); sn.Add(tn[v]); su.Add(tu[v]);
                            st.Add(v < tt.Count ? tt[v] : Vector4.zero); sc.Add(v < tc.Count ? tc[v] : new Color32(255, 255, 255, 255)); s1.Add(v < t1.Count ? t1[v] : Vector4.one);
                        }
                    }
                }
            }
            socketMesh.Clear();
            socketMesh.SetVertices(sv); socketMesh.SetNormals(sn); socketMesh.SetUVs(0, su); socketMesh.SetTangents(st); socketMesh.SetColors(sc); socketMesh.SetUVs(1, s1);
            socketMesh.subMeshCount = sOrder.Count;
            for (int i = 0; i < sOrder.Count; i++) socketMesh.SetTriangles(sTris[sOrder[i]], i, false);
            socketMesh.RecalculateBounds();
            socketRenderer.sharedMaterials = sOrder.ToArray();
            socketRenderer.SetPropertyBlock(mpb);
        }

        public void Show(BlockWorld world, Vector3Int cell, float progress)
        {
            ushort id = world.GetBlockId(cell);
            if (!built || cell != shownCell || id != shownId)
            {
                var type = world.registry.Get(id);
                plant = type != null && type.cross && !type.climbable;
                if (plant)
                {
                    renderer.sharedMaterials = BuildPlant(world, id, type, cell);
                    socketMesh.Clear();   // (nothing round a plant to open into)
                }
                else if (type != null && type.spike != SpikeShape.None)
                {
                    // a stalactite or stalagmite (2026-11-07): a copy of its own cell of the spike (SpikeModels), as the world draws it - not a
                    // cube - and nothing round it to open into (it never hid its neighbours' faces)
                    plantTall = 1;
                    renderer.sharedMaterials = BuildSpike(world, id, type, cell);
                    socketMesh.Clear();
                }
                else if (type != null && type.door)
                {
                    // a crude door's half (2026-11-27): a copy of its leaf, as the world draws it - not a cube - and nothing round it to open into
                    plantTall = 1;
                    renderer.sharedMaterials = BuildDoor(world, type, cell);
                    socketMesh.Clear();
                }
                else if (type != null && type.pane)
                {
                    // a Glass Pane (2026-11-20): a copy of its sheet, joined as the world draws it - not a cube of glass - and nothing round it
                    // to open into (it never hid its neighbours' faces)
                    plantTall = 1;
                    renderer.sharedMaterials = BuildPane(world, type, cell);
                    socketMesh.Clear();
                }
                else
                {
                    plantTall = 1;
                    renderer.sharedMaterials = Chunk.BuildBlockMesh(world, id, cell, mesh);
                    BuildSocket(world, cell);   // (after the copy: BuildBlockMesh's buffers are shared)
                }
                renderer.SetPropertyBlock(mpb);
                socketGo.transform.position = BlockWorld.CenterOf(cell);
                shownCell = cell; shownId = id; built = true;
            }

            // the last blow's knock: in quickly, then springing back out with a little overshoot, then still
            float age = Time.time - knockAt, k = 0f;
            if (age < pushIn) k = Mathf.SmoothStep(0f, 1f, age / pushIn);
            else if (age < pushIn + springBack)
            {
                float s = (age - pushIn) / springBack;
                k = Mathf.Cos(s * Mathf.PI * 1.5f) * (1f - s);   // (back out past rest a hair, and settling)
            }
            float p = Mathf.Clamp01(progress);
            var tr = go.transform;
            if (plant)
            {
                // bent away from the blade about its foot - or, cut from above or below, pressed down - and springing back
                tr.position = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
                var flat = new Vector3(knockDir.x, 0f, knockDir.z);
                if (flat.sqrMagnitude > 0.01f)
                {
                    tr.rotation = Quaternion.AngleAxis(Mathf.Lerp(startBend, endBend, p) * k, Vector3.Cross(Vector3.up, flat.normalized));
                    tr.localScale = Vector3.one;
                }
                else
                {
                    tr.rotation = Quaternion.identity;
                    tr.localScale = new Vector3(1f + pressDown * 0.4f * k, 1f - pressDown * k, 1f + pressDown * 0.4f * k);
                }
                go.SetActive(true);
                socketGo.SetActive(false);
                Shader.SetGlobalVector(BreakCellId, new Vector4(cell.x, cell.y, cell.z, plantTall));
                return;
            }
            tr.position = BlockWorld.CenterOf(cell) + knockDir * (Mathf.Lerp(startPush, endPush, p) * k);
            // (straight in and out along the blow, never tipped - 2026-11-01 20:40, user: "in moves at an angle when hit id like a more staight motion
            //  back and forth"; it tipped 1.5 - 3 degrees about the axis across the blow till then)
            tr.rotation = Quaternion.identity;
            tr.localScale = Vector3.one * scale;
            go.SetActive(true);
            socketGo.SetActive(true);

            Shader.SetGlobalVector(BreakCellId, new Vector4(cell.x, cell.y, cell.z, 1f));
        }

        /// <summary>A blow has landed on the face whose outward normal is faceNormal: the block is knocked away from it, and springs back.</summary>
        public void Knock(Vector3 faceNormal)
        {
            knockDir = faceNormal.sqrMagnitude > 1e-6f ? -faceNormal.normalized : Vector3.zero;
            knockAt = Time.time;
        }

        public void Hide()
        {
            if (go != null) go.SetActive(false);
            if (socketGo != null) socketGo.SetActive(false);
            built = false;
            Shader.SetGlobalVector(BreakCellId, new Vector4(0f, -100000f, 0f, 0f));
        }
    }
}
