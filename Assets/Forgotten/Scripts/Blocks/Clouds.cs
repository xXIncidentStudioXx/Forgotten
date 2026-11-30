using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A layer of chunky, blocky clouds high over the world, drifting slowly in one direction.
    /// Each cloud is piled up from layers of blocks: thin and ragged at its edges, building up
    /// into lumpy towers in the middle, with an uneven underside. One tile of clouds (a pattern
    /// that repeats seamlessly) is built once and drawn several times around the player.
    /// Grey by day, nearly black at night, and gone underground.
    /// Created automatically by BlockWorld; settings are on BlockWorld under "Clouds".
    /// </summary>
    public class Clouds : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const int Cells = 64; // cloud blocks across one repeating tile
        // How much further than BlockWorld's Cloud Distance the clouds reach before they fade into
        // the horizon (so they're seen coming from much further off, not appearing close by)
        const float Reach = 2.2f;

        Mesh mesh;
        Material material;
        float tileSize;
        int builtSeed = int.MinValue, builtLayers = -1;
        float builtCover = -1f, builtCell = -1f, builtLayerH = -1f;
        float drift;

        void LateUpdate()
        {
            if (world == null || !world.clouds) return;
            if (material == null)
            {
                var shader = Shader.Find("Forgotten/Clouds");
                if (shader == null) { Debug.LogWarning("[Forgotten] Clouds shader not found."); enabled = false; return; }
                material = new Material(shader) { name = "Clouds" };
            }
            if (mesh == null || builtSeed != world.generator.seed || builtCover != world.cloudCover
                || builtCell != world.cloudBlockSize || builtLayerH != world.cloudLayerHeight || builtLayers != world.cloudMaxLayers)
                Build();

            // colour: by day, by night, and darkening away underground like the fog does
            var view = world.ViewerPosition;
            float under = Mathf.InverseLerp(world.fogDarkenStartY, world.fogDarkenFullY, view.y);
            float day = world.dayNightCycle ? world.DayAmount : 1f;
            var col = Color.Lerp(world.cloudNightColor, world.CloudColorNow, day) * (1f - under);   // (heavier and greyer on a Dim Day)
            material.SetColor("_Color", col);
            material.SetColor("_HorizonColor", world.SurfaceFogColor * (1f - under));
            material.SetFloat("_Alpha", world.CloudOpacityNow * (1f - under));
            material.SetFloat("_CloudHeight", Mathf.Max(0.5f, world.cloudLayerHeight) * Mathf.Max(1, world.cloudMaxLayers));
            float far = world.cloudDistance * Reach;
            material.SetFloat("_FadeStart", far * 0.55f);
            material.SetFloat("_FadeEnd", far);
            // (the camera has to draw that far, up at the clouds' height)
            var cam = Camera.main;
            if (cam != null)
            {
                float up = Mathf.Abs(world.cloudBottomY - view.y) + Mathf.Max(0.5f, world.cloudLayerHeight) * Mathf.Max(1, world.cloudMaxLayers);
                float need = Mathf.Sqrt(far * far + up * up) + 8f;
                if (cam.farClipPlane < need) cam.farClipPlane = need;
            }
            if (under >= 1f) return;

            drift += world.cloudSpeed * Time.deltaTime;
            drift %= tileSize;

            // draw enough copies of the tile to cover everything out to the fade distance
            float ox = drift, oz = 0f; // the clouds drift along +x
            int x0 = Mathf.FloorToInt((view.x - far - ox) / tileSize), x1 = Mathf.FloorToInt((view.x + far - ox) / tileSize);
            int z0 = Mathf.FloorToInt((view.z - far - oz) / tileSize), z1 = Mathf.FloorToInt((view.z + far - oz) / tileSize);
            for (int i = x0; i <= x1; i++)
            for (int j = z0; j <= z1; j++)
            {
                var pos = new Vector3(ox + i * tileSize, world.cloudBottomY, oz + j * tileSize);
                Graphics.DrawMesh(mesh, Matrix4x4.Translate(pos), material, 0, null, 0, null,
                                  UnityEngine.Rendering.ShadowCastingMode.Off, false);
            }
        }

        // One seamless tile of clouds: each column of the tile gets a bottom and top layer from
        // wrapping noise (thicker where the cloud is denser), and only outside faces are made.
        void Build()
        {
            builtSeed = world.generator.seed; builtCover = world.cloudCover;
            builtCell = world.cloudBlockSize; builtLayerH = world.cloudLayerHeight; builtLayers = world.cloudMaxLayers;
            float c = Mathf.Max(1f, world.cloudBlockSize), h = Mathf.Max(0.5f, world.cloudLayerHeight);
            int maxLayers = Mathf.Max(1, world.cloudMaxLayers);
            tileSize = Cells * c;

            var rng = new System.Random(builtSeed * 31 + 7);
            float[,] Grid(int n) { var g = new float[n, n]; for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) g[x, y] = (float)rng.NextDouble(); return g; }
            float Sample(float[,] g, int n, float u, float v)
            {
                float fx = u * n, fy = v * n;
                int xa = Mathf.FloorToInt(fx), ya = Mathf.FloorToInt(fy);
                float tx = Mathf.SmoothStep(0, 1, fx - xa), ty = Mathf.SmoothStep(0, 1, fy - ya);
                int xb = (xa + 1) % n, yb = (ya + 1) % n; xa %= n; ya %= n;
                return Mathf.Lerp(Mathf.Lerp(g[xa, ya], g[xb, ya], tx), Mathf.Lerp(g[xa, yb], g[xb, yb], tx), ty);
            }
            var coarse = Grid(6); var mid = Grid(12); var fine = Grid(24); var lumps = Grid(32); var under = Grid(16);
            var bottom = new int[Cells, Cells];
            var top = new int[Cells, Cells];   // exclusive; top <= bottom means no cloud
            float threshold = 1f - Mathf.Clamp01(world.cloudCover);
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            {
                float u = x / (float)Cells, v = z / (float)Cells;
                float n = Sample(coarse, 6, u, v) * 0.5f + Sample(mid, 12, u, v) * 0.32f + Sample(fine, 24, u, v) * 0.18f;
                n = Mathf.Clamp01((n - 0.5f) * 2.2f + 0.5f);
                if (n <= threshold) continue;
                // how far inside the cloud this column is: 0 at the edge, 1 at the densest middle
                float e = Mathf.Clamp01((n - threshold) / Mathf.Max(1f - threshold, 0.05f));
                e = Mathf.Sqrt(e); // build up quickly from the edge so clouds look puffy, not like hills
                // lumpy tops: a little extra or less height here and there
                float lump = (Sample(lumps, 32, u, v) - 0.5f) * 1.6f;
                int t = Mathf.Clamp(1 + Mathf.RoundToInt(e * (maxLayers - 1) + lump), 1, maxLayers);
                // ragged underside: thin edges mostly hang a layer higher than the cloud's middle
                int b = (e < 0.35f && maxLayers > 1 && Sample(under, 16, u, v) < 0.6f) ? 1 : 0;
                if (t <= b) t = b + 1;
                bottom[x, z] = b; top[x, z] = t;
            }
            bool Solid(int x, int y, int z)
            {
                x = (x % Cells + Cells) % Cells; z = (z % Cells + Cells) % Cells;
                return y >= bottom[x, z] && y < top[x, z];
            }

            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 cc, Vector3 d, Vector3 n)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(cc); verts.Add(d);
                for (int k = 0; k < 4; k++) normals.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }
            for (int z = 0; z < Cells; z++)
            for (int x = 0; x < Cells; x++)
            for (int y = bottom[x, z]; y < top[x, z]; y++)
            {
                float x0 = x * c, x1 = x0 + c, z0 = z * c, z1 = z0 + c, y0 = y * h, y1 = y0 + h;
                if (!Solid(x, y + 1, z)) Quad(new Vector3(x0, y1, z0), new Vector3(x0, y1, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.up);
                if (!Solid(x, y - 1, z)) Quad(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x0, y0, z1), Vector3.down);
                if (!Solid(x - 1, y, z)) Quad(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.left);
                if (!Solid(x + 1, y, z)) Quad(new Vector3(x1, y0, z1), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), Vector3.right);
                if (!Solid(x, y, z - 1)) Quad(new Vector3(x1, y0, z0), new Vector3(x0, y0, z0), new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), Vector3.back);
                if (!Solid(x, y, z + 1)) Quad(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward);
            }

            if (mesh == null) mesh = new Mesh { name = "Clouds" };
            mesh.Clear();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
