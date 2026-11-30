using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The far boundary wall, faked: its four inside faces and its hilly top as one big mesh
    /// drawn with the real stone's texture, so it can be seen rising over the fog from anywhere in the walled land
    /// without loading the real stone. Wherever the real wall's chunks are loaded (the square
    /// around the player), the stand-in cuts itself away and the real blocks show instead.
    /// It sits 1 block behind the real face so the two never overlap (the face's worn hollows
    /// are only 1 deep). Created by BlockWorld when the wall is on; colour on BlockWorld
    /// under "Far wall".
    /// It casts the sun's shadow (2026-10-27), so light doesn't come through where the real wall isn't loaded.
    /// </summary>
    public class WallImpostor : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const float Inset = 1.05f;     // behind the real face: past the worn hollows
        const float TopReach = 700f;   // how far out the top runs (the wall goes on to the world's edge)
        const float Step = 8f;         // blocks between the corners that follow the wall's hills

        static readonly int ClearId = Shader.PropertyToID("_WallImpostorClear");
        static readonly int ViewerId = Shader.PropertyToID("_WallImpostorViewer");

        Mesh mesh;
        Material material;
        MeshRenderer meshRenderer;
        int builtDistance = int.MinValue, builtTop = int.MinValue, builtHills = int.MinValue;
        Vector2Int builtCenter;

        void LateUpdate()
        {
            if (world == null) return;
            var gen = world.generator;
            if (!gen.boundaryWall) { if (meshRenderer != null) meshRenderer.enabled = false; return; }
            if (material == null)
            {
                var shader = Shader.Find("Forgotten/Wall Impostor");
                if (shader == null) { Debug.LogWarning("[Forgotten] Wall Impostor shader not found."); enabled = false; return; }
                material = new Material(shader) { name = "Far Wall" };
                gameObject.AddComponent<MeshFilter>();
                meshRenderer = gameObject.AddComponent<MeshRenderer>();
                meshRenderer.sharedMaterial = material;
                // it blocks the sun like the real wall (2026-10-27, user: "can we make the fake wall block light?"):
                // two-sided, since it's only a shell of faces and top; cut away near you in the shader's ShadowCaster pass
                meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                meshRenderer.receiveShadows = false;
            }
            if (mesh == null || builtDistance != gen.wallDistance || builtTop != gen.WallTopY || builtCenter != gen.wallCenter || builtHills != HillKey(gen))
                Build(gen);
            meshRenderer.enabled = true;

            // the real stone's own texture and bumps, so it looks like the real wall it stands in for
            var stone = world.fillBlock != null ? world.fillBlock.material : null;
            var stoneTex = stone != null && stone.HasProperty("_BaseMap") ? stone.GetTexture("_BaseMap") : null;
            if (stoneTex != null)
            {
                material.SetTexture("_BaseMap", stoneTex);
                if (stone.HasProperty("_BumpMap") && stone.GetTexture("_BumpMap") != null) material.SetTexture("_BumpMap", stone.GetTexture("_BumpMap"));
                if (stone.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", stone.GetFloat("_BumpScale"));
                material.SetColor("_Color", stone.HasProperty("_BaseColor") ? stone.GetColor("_BaseColor") : Color.white);
                material.SetFloat("_HasTex", 1f);
            }
            else
            {
                material.SetColor("_Color", world.farWallColor);
                material.SetFloat("_HasTex", 0f);
            }
            material.SetFloat("_Speckle", world.farWallSpeckle);
            // cut away inside the square where the real chunks are loaded (a little inside it,
            // so there's never a gap while the edge chunks are still being built)
            Shader.SetGlobalFloat(ClearId, Mathf.Max(0f, world.LoadRadius - 4f));
            Shader.SetGlobalVector(ViewerId, world.ViewerPosition);
        }

        void Build(WorldGenerator gen)
        {
            builtDistance = gen.wallDistance; builtTop = gen.WallTopY; builtCenter = gen.wallCenter;
            builtHills = HillKey(gen);
            float cx = gen.wallCenter.x, cz = gen.wallCenter.y;
            float face = gen.wallDistance + Inset;                    // the inside faces sit at centre ± this
            float baseTop = gen.WallTopY + 1f - 0.05f;                // just under the real top surface, at its dips
            float bottom = gen.baseHeight - Mathf.Abs(gen.amplitude) - 4f; // below the lowest ground
            // height of the top here: it follows the real wall's hills (smoothly - it's only ever seen far off)
            float TopAt(float wx, float wz) => baseTop + gen.WallHillAt(wx, wz);

            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var tris = new List<int>();

            // the four inside faces, looking in towards the middle, in strips whose tops follow the hills
            // (the hills sampled on the wall's first row of stone, just behind each face)
            float x0 = cx - face, x1 = cx + face, z0 = cz - face, z1 = cz + face;
            float rowE = cx + gen.wallDistance, rowW = cx - gen.wallDistance - 1;
            float rowN = cz + gen.wallDistance, rowS = cz - gen.wallDistance - 1;
            void Face(Vector3 from, Vector3 to, Vector3 facing, System.Func<float, float, float> top)
            {
                int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to) / Step));
                int first = verts.Count;
                for (int k = 0; k <= steps; k++)
                {
                    Vector3 p = Vector3.Lerp(from, to, k / (float)steps);
                    verts.Add(new Vector3(p.x, bottom, p.z)); normals.Add(facing);
                    verts.Add(new Vector3(p.x, top(p.x, p.z), p.z)); normals.Add(facing);
                }
                for (int k = 0; k < steps; k++)
                {
                    int qa = first + k * 2, qb = qa + 1, qc = qa + 3, qd = qa + 2;   // bottom, top, next top, next bottom
                    tris.Add(qa); tris.Add(qb); tris.Add(qc); tris.Add(qa); tris.Add(qc); tris.Add(qd);
                }
            }
            Face(new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), Vector3.left,    (x, z) => TopAt(rowE, z));
            Face(new Vector3(x0, 0, z1), new Vector3(x0, 0, z0), Vector3.right,   (x, z) => TopAt(rowW, z));
            Face(new Vector3(x1, 0, z1), new Vector3(x0, 0, z1), Vector3.back,    (x, z) => TopAt(x, rowN));
            Face(new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), Vector3.forward, (x, z) => TopAt(x, rowS));

            // the hilly top, from the face's edge out over the endless stone beyond: one grid of
            // shared corners over the whole square, leaving out the cells over the walled land
            float inner = gen.wallDistance, outer = Mathf.Ceil((gen.wallDistance + TopReach) / Step) * Step;
            var lines = new List<float>();
            for (float l = -outer; l <= outer + 0.01f; l += Step) lines.Add(l);
            if (!lines.Contains(-inner)) lines.Add(-inner);
            if (!lines.Contains(inner)) lines.Add(inner);
            lines.Sort();
            int n = lines.Count, g0 = verts.Count;
            for (int iz = 0; iz < n; iz++)
            for (int ix = 0; ix < n; ix++)
            {
                float wx = cx + lines[ix], wz = cz + lines[iz];
                float h = TopAt(wx, wz);
                // slope from the hills either side, for the light
                float dx = (TopAt(wx + 1f, wz) - TopAt(wx - 1f, wz)) * 0.5f;
                float dz = (TopAt(wx, wz + 1f) - TopAt(wx, wz - 1f)) * 0.5f;
                verts.Add(new Vector3(wx, h, wz));
                normals.Add(new Vector3(-dx, 1f, -dz).normalized);
            }
            for (int iz = 0; iz < n - 1; iz++)
            for (int ix = 0; ix < n - 1; ix++)
            {
                float mx = (lines[ix] + lines[ix + 1]) * 0.5f, mz = (lines[iz] + lines[iz + 1]) * 0.5f;
                if (Mathf.Abs(mx) < inner && Mathf.Abs(mz) < inner) continue;   // over the walled land
                int a = g0 + iz * n + ix, b = a + n, c = b + 1, d = a + 1;      // facing up
                tris.Add(a); tris.Add(b); tris.Add(c); tris.Add(a); tris.Add(c); tris.Add(d);
            }

            if (mesh == null) mesh = new Mesh { name = "Far Wall" };
            mesh.Clear();
            mesh.indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        // Everything the top's shape depends on, so a change rebuilds it.
        static int HillKey(WorldGenerator gen)
            => unchecked(gen.seed * 31 + gen.wallHillHeight * 7919 + Mathf.RoundToInt(gen.wallHillScale * 100000f));

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
