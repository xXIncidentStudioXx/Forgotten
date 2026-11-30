using System.Collections.Generic;
using UnityEngine;
using Forgotten.Blocks;

namespace Forgotten.Player
{
    /// <summary>
    /// A crude box's lid swung open while its page is up (2026-11-08 02:11, user: "ok lets make it open and look at it ui"): opened, the box
    /// is drawn without its lid (BoxShape.OpenQuads - the chest hollow inside) and the lid is a mesh of its own (BoxShape.LidQuads, in the
    /// box's own textures), hinged along its far edge from you and lifted OpenAngle degrees over OpenTime - just cracked open; shut, it swings back down and,
    /// once the chunk is drawn with its lid again, goes. Lit by how much sky its cell sees, as a dropped thing is. One at a time - yours.
    /// </summary>
    public class BoxLidView : MonoBehaviour
    {
        const float OpenAngle = 20f, OpenTime = 0.3f, GoneAfter = 1.0f;   // (just cracked open since 02:18, user: "lets juts make it crak open" - 108 degrees till then)
        static BoxLidView current;
        static readonly int SkyId = Shader.PropertyToID("_Sky");
        static Shader litShader;
        static readonly Dictionary<Material, Material> mats = new Dictionary<Material, Material>();

        Vector3Int cell;
        Vector3 axis;
        float t;            // (0 shut - 1 open)
        bool closing, shutDrawn;
        float shutAt;
        MeshRenderer mr;
        MaterialPropertyBlock block;
        float nextSky;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { current = null; litShader = null; mats.Clear(); }

        /// <summary>The box at this cell opened, by someone standing at viewer: its lid swings up on the edge away from them.</summary>
        public static void Open(Vector3Int cell, BlockType bt, Vector3 viewer)
        {
            var world = BlockWorld.Instance;
            if (world == null || bt == null) return;
            if (current != null) current.Finish();
            // the hinge: along the box's far edge from you (the lid lifts toward you)
            Vector3 c = (Vector3)cell + new Vector3(0.5f, 0f, 0.5f);
            Vector3 d = viewer - c;
            const float Lo = 10f / 16f, Edge = 14.75f / 16f;
            Vector3 pivot; Vector3 axis;
            if (Mathf.Abs(d.z) >= Mathf.Abs(d.x))
            {
                bool youSouth = d.z < 0f;   // (you at -z: hinged at +z, the -z edge lifting)
                pivot = new Vector3(0.5f, Lo, youSouth ? Edge : 1f - Edge);
                axis = youSouth ? Vector3.right : Vector3.left;
            }
            else
            {
                bool youWest = d.x < 0f;    // (you at -x: hinged at +x)
                pivot = new Vector3(youWest ? Edge : 1f - Edge, Lo, 0.5f);
                axis = youWest ? Vector3.back : Vector3.forward;
            }
            var go = new GameObject("Box Lid");
            go.transform.position = (Vector3)cell + pivot;
            var v = go.AddComponent<BoxLidView>();
            v.cell = cell; v.axis = axis;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = LidMesh(pivot);
            v.mr = go.AddComponent<MeshRenderer>();
            v.mr.sharedMaterials = new[] { Mat(bt.MaterialForFace(0)), Mat(bt.MaterialForFace(2)), Mat(bt.MaterialForFace(3)) };
            v.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            current = v;
            BoxShape.SetOpen(cell, true);
            world.RemeshCell(cell);
        }

        /// <summary>The page shut: the lid swings back down.</summary>
        public static void Close() { if (current != null) current.closing = true; }

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || !BoxStore.IsBox(world.GetBlockType(cell))) { Finish(); return; }   // (the box gone from under it)
            t = Mathf.MoveTowards(t, closing ? 0f : 1f, Time.deltaTime / OpenTime);
            float e = closing ? t * t * (3f - 2f * t) : 1f - (1f - t) * (1f - t) * (1f - t) * (1f - 0.35f * t);   // (up quick and settling; down easing in)
            transform.rotation = Quaternion.AngleAxis(OpenAngle * e, axis);
            if (closing && t <= 0f)
            {
                if (!shutDrawn) { shutDrawn = true; shutAt = Time.time; BoxShape.SetOpen(cell, false); world.RemeshCell(cell); }
                else if (world.ChunkShows(cell) || Time.time - shutAt > GoneAfter) { Finish(); return; }   // (the chunk drawn with its lid again)
            }
            if (Time.time >= nextSky)
            {
                nextSky = Time.time + 0.25f;
                float sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f;
                if (block == null) block = new MaterialPropertyBlock();
                mr.GetPropertyBlock(block); block.SetFloat(SkyId, sky); mr.SetPropertyBlock(block);
            }
        }

        void Finish()
        {
            if (BoxShape.IsOpen(cell)) { BoxShape.SetOpen(cell, false); var w = BlockWorld.Instance; if (w != null) w.RemeshCell(cell); }
            if (current == this) current = null;
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            Destroy(gameObject);
        }

        // the lid's quads, about its hinge: sides, top and bottom as three submeshes (the block's side, top and bottom materials)
        static Mesh LidMesh(Vector3 pivot)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>();
            var sides = new List<int>(); var top = new List<int>(); var bottom = new List<int>();
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var q in BoxShape.LidQuads)
            {
                int i = v.Count;
                v.Add(q.c0 - pivot); v.Add(q.c1 - pivot); v.Add(q.c2 - pivot); v.Add(q.c3 - pivot);
                uv.Add(q.u0); uv.Add(q.u1); uv.Add(q.u2); uv.Add(q.u3);
                for (int k = 0; k < 4; k++) { n.Add(normals[q.face]); col.Add(Color.black); }   // (black: no fire glow, no coals - without colours the Torch Wood shader read them white and drew its coals over the lid, black - 2026-11-08 02:38, user: "the chest lid turns black when its opened")
                int tf = q.look > 0 ? q.look - 1 : q.face; var to = tf == 2 ? top : tf == 3 ? bottom : sides;   // (q.look: another face's texture - 2026-11-09)
                to.Add(i); to.Add(i + 1); to.Add(i + 2); to.Add(i); to.Add(i + 2); to.Add(i + 3);
            }
            var mesh = new Mesh { name = "Box Lid" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(sides, 0); mesh.SetTriangles(top, 1); mesh.SetTriangles(bottom, 2);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // a material for a face of it, as a dropped thing's (DroppedItems.Mat): the block's own texture, lit, its sky set per renderer
        static Material Mat(Material face)
        {
            if (face == null) return null;
            if (mats.TryGetValue(face, out var m) && m != null) return m;
            if (litShader == null) litShader = Shader.Find("Forgotten/Torch Wood");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            var tex = face.mainTexture;
            m = new Material(litShader) { name = "Box Lid " + (tex != null ? tex.name : "") };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (face.HasProperty("_BumpMap") && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", face.GetTexture("_BumpMap"));
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Sky")) m.SetFloat("_Sky", 1f);
            mats[face] = m;
            return m;
        }
    }
}
