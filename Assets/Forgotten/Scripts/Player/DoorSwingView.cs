using System.Collections.Generic;
using UnityEngine;
using Forgotten.Blocks;

namespace Forgotten.Player
{
    /// <summary>
    /// A crude door swinging (2026-11-27 21:05, user: "Lets make doors"; chose: it swings open on its hinge). The door's blocks change at once - open
    /// it's walked through, shut it's a wall again (BlockInteractor.ToggleDoor) - but while it turns, its two cells are left out of their chunk
    /// (DoorShape.SetSwinging) and the door, both halves, is a mesh of its own turned about the hinge pin over SwingTime: quick at first and settling,
    /// as the box's lid lifts (BoxLidView). Turned all the way, the chunk draws it again where it now lies, and the mesh goes once the chunk shows.
    /// Since 2026-11-28 17:06 (user: "Lets fix its textering and have it be one on not swap for the door") it's drawn in the door block's own material
    /// - the world's block shader, its one texture, lit by its cells' sky as the chunk lights it - so it looks the same swinging as standing, where
    /// before it was in the dropped things' shader and changed when it swapped. Any number at once, one per door.
    /// </summary>
    public class DoorSwingView : MonoBehaviour
    {
        const float SwingTime = 0.35f, GoneAfter = 1.0f;
        static readonly Dictionary<Vector3Int, DoorSwingView> swinging = new Dictionary<Vector3Int, DoorSwingView>();

        Vector3Int lower;
        BlockType door;     // (the door as made - its Upright)
        float from, to, t;
        bool done;
        float doneAt;
        MeshRenderer mr;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { swinging.Clear(); }

        /// <summary>The door whose bottom half is at this cell swung from how it stands (was: its half as it was) to open or shut.</summary>
        public static void Swing(Vector3Int lower, BlockType was, bool opening)
        {
            var world = BlockWorld.Instance;
            if (world == null || was == null || !was.door) return;
            if (swinging.TryGetValue(lower, out var old) && old != null) old.Finish();
            var up = was.Upright;
            int facing = was.facing & 3;
            var bottom = up.DoorFor(facing, false, false);
            if (bottom == null) return;
            var mat = bottom.MaterialForFace(0);   // (the door block's own: both halves are one texture)
            if (mat == null) return;
            Vector3 pivot = DoorShape.Pivot(facing);
            var go = new GameObject("Door Swinging");
            go.transform.position = (Vector3)lower + pivot;
            var v = go.AddComponent<DoorSwingView>();
            v.lower = lower; v.door = up;
            v.from = opening ? 0f : DoorShape.OpenAngle; v.to = opening ? DoorShape.OpenAngle : 0f;
            go.transform.rotation = Quaternion.AngleAxis(v.from, Vector3.up);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = LeafMesh(world, lower, facing, pivot);
            v.mr = go.AddComponent<MeshRenderer>();
            v.mr.sharedMaterial = mat;
            v.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            swinging[lower] = v;
            DoorShape.SetSwinging(lower, true); DoorShape.SetSwinging(lower + Vector3Int.up, true);
            world.RemeshCell(lower); world.RemeshCell(lower + Vector3Int.up);
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            var here = world != null ? world.GetBlockType(lower) : null;
            if (here == null || !here.door || here.Upright != door) { Finish(); return; }   // (the door gone from under it)
            if (!done)
            {
                t = Mathf.MoveTowards(t, 1f, Time.deltaTime / SwingTime);
                float e = 1f - (1f - t) * (1f - t) * (1f - t);   // (quick at first, settling)
                transform.rotation = Quaternion.AngleAxis(Mathf.Lerp(from, to, e), Vector3.up);
                if (t >= 1f)
                {
                    done = true; doneAt = Time.time;
                    DoorShape.SetSwinging(lower, false); DoorShape.SetSwinging(lower + Vector3Int.up, false);
                    world.RemeshCell(lower); world.RemeshCell(lower + Vector3Int.up);
                }
            }
            else if ((world.ChunkShows(lower) && world.ChunkShows(lower + Vector3Int.up)) || Time.time - doneAt > GoneAfter) { Finish(); return; }   // (the chunk drawing it again)
        }

        void Finish()
        {
            var world = BlockWorld.Instance;
            if (DoorShape.IsSwinging(lower) || DoorShape.IsSwinging(lower + Vector3Int.up))
            {
                DoorShape.SetSwinging(lower, false); DoorShape.SetSwinging(lower + Vector3Int.up, false);
                if (world != null) { world.RemeshCell(lower); world.RemeshCell(lower + Vector3Int.up); }
            }
            if (swinging.TryGetValue(lower, out var cur) && cur == this) swinging.Remove(lower);
            var mf = GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) Destroy(mf.sharedMesh);
            Destroy(gameObject);
        }

        // the shut door, both halves (the bottom's quads, the top's a cell up - their texture places already in the one texture's two looks), about the
        // hinge pin, in the block shader's terms: each face lit by its own cell's sky as the chunk lights it (colour r, and the corners' sky in uv 1),
        // the tangents the chunk's (Chunk.FaceTangents) for the normal map
        static Mesh LeafMesh(BlockWorld world, Vector3Int lower, int facing, Vector3 pivot)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tg = new List<Vector4>();
            var col = new List<Color32>(); var corners = new List<Vector4>(); var tris = new List<int>();
            for (int half = 0; half < 2; half++)
            {
                var off = new Vector3(0f, half, 0f) - pivot;
                byte sky = Chunk.SkyAtWorld(world, lower.x, lower.y + half, lower.z);
                var light = new Color32(sky, sky, sky, 255); var cs = Vector4.one * (sky / 255f);
                foreach (var q in DoorShape.QuadsFor(facing, false, half == 1))
                {
                    if (!q.inner && ((half == 0 && q.face == 2) || (half == 1 && q.face == 3))) continue;   // (where the halves meet: inside the door)
                    int i = v.Count;
                    v.Add(q.c0 + off); v.Add(q.c1 + off); v.Add(q.c2 + off); v.Add(q.c3 + off);
                    uv.Add(q.u0); uv.Add(q.u1); uv.Add(q.u2); uv.Add(q.u3);
                    Vector3 nrm = Chunk.Dirs[q.face]; var t = Chunk.FaceTangents[q.face * 4];
                    for (int k = 0; k < 4; k++) { n.Add(nrm); tg.Add(t); col.Add(light); corners.Add(cs); }
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                }
            }
            var mesh = new Mesh { name = "Door Swinging" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTangents(tg); mesh.SetColors(col); mesh.SetUVs(1, corners);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
