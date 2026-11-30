using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A square wall of fog around the player, BlockWorld.fogRadius blocks out on each side,
    /// that glides along with them. It's made of several nested, see-through
    /// square rings of drifting, pixelated mist: faint
    /// on the inside, solid at the outer edge, so the world fades into it and nothing
    /// behind it can be seen. BlockWorld doesn't load anything past the outer edge.
    /// Created automatically by BlockWorld.
    ///
    /// Each ring is one plane a side again (2026-10-26 17:41, user: "go back on the fog changes so they're back to one plane each
    /// side"): the plates (cut 2026-10-25 for colouring them going into the wall and under water, then upright columns with
    /// one cut below the ground) and their colours are gone. Its darkening in the boundary wall's rock, down a tunnel and
    /// below the lowest ground is the shader's, pixel by pixel, as before the plates. (The vertex colour the shader lays
    /// over last is left at alpha 0: nothing of its own.)
    /// </summary>
    public class FogWall : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        static readonly int CenterId = Shader.PropertyToID("_FogWallCenter");
        static readonly int MistId = Shader.PropertyToID("_FogWallMist");
        static readonly int ColorId = Shader.PropertyToID("_FogWallColor");
        static readonly int PulseId = Shader.PropertyToID("_FogPulse");
        static readonly int RockWallId = Shader.PropertyToID("_FogRockWall");
        static readonly int UnderId = Shader.PropertyToID("_FogUnderY");
        static readonly int OuterId = Shader.PropertyToID("_FogOuterRadius");
        static readonly int MistSurfaceId = Shader.PropertyToID("_MistSurfaceColor");
        static readonly int MistDeepId = Shader.PropertyToID("_MistDeepColor");
        static readonly int MistDarkenId = Shader.PropertyToID("_MistDarken");

        readonly List<GameObject> layers = new List<GameObject>();
        readonly List<Material> layerMaterials = new List<Material>();
        // the faint inner layers (wisps of mist in front of the solid wall) and their daytime opacity
        readonly List<Material> wispMaterials = new List<Material>();
        readonly List<float> wispAlphas = new List<float>();
        float appliedWispFade = -1f;
        Color appliedColor = new Color(-1, -1, -1, -1);
        Texture2D noise;
        Vector2 center, centerVelocity;
        bool placed;

        void Start() => Rebuild();

        // a colour as the shaders want it: in linear light when the project draws in linear (as Material.SetColor does for the
        // wall's _Color; a global set by vector is sent exactly as given)
        static Vector4 Linear(Color c) => QualitySettings.activeColorSpace == ColorSpace.Linear ? (Vector4)c.linear : (Vector4)c;

        void LateUpdate()
        {
            if (world == null) return;
            // The wall glides along after the player, a little behind, and wanders slowly on its
            // own, so it never feels pinned to you. It stays at a fixed height.
            var p = world.ViewerPosition;
            var target = new Vector2(p.x, p.z);
            if (!placed) { center = target; placed = true; }
            float t = Time.time;
            var wander = new Vector2(Mathf.PerlinNoise(t * 0.04f, 3.7f) - 0.5f, Mathf.PerlinNoise(9.2f, t * 0.04f) - 0.5f) * (2f * world.fogWander);
            center = Vector2.SmoothDamp(center, target + wander, ref centerVelocity, Mathf.Max(world.fogFollowSeconds, 0.01f));
            var lag = center - target;
            if (lag.magnitude > world.fogMaxLag) { center = target + lag.normalized * world.fogMaxLag; }
            // Drift: the whole thing (wall, lid and ground mist) sways slowly left/right and
            // forward/back on its own, never quite repeating (two slow noise layers per axis).
            float ds = world.fogDriftSpeed;
            var drift = new Vector2(
                (Mathf.PerlinNoise(t * 0.05f * ds, 11.3f) - 0.5f) * 1.4f + (Mathf.PerlinNoise(t * 0.13f * ds, 27.9f) - 0.5f) * 0.6f,
                (Mathf.PerlinNoise(41.7f, t * 0.05f * ds) - 0.5f) * 1.4f + (Mathf.PerlinNoise(63.1f, t * 0.13f * ds) - 0.5f) * 0.6f);
            drift = Vector2.ClampMagnitude(drift * world.fogDrift, world.fogDrift);
            transform.position = new Vector3(center.x + drift.x, world.fogLevel, center.y + drift.y);

            // Pulse: the whole wall slowly swells towards the player and draws back, like breathing.
            float pulse = world.fogPulseCycleSeconds > 0f
                ? Mathf.Sin(Time.time * Mathf.PI * 2f / world.fogPulseCycleSeconds) : 0f;
            // (on a fog day the wall closes in round you - only how it looks: what's loaded stays the same)
            float radius = world.fogRadius - world.FogCloseIn - pulse * world.fogPulseBlocks * (1f - 0.6f * world.Fogginess);     // positive pulse = closer
            float scale = radius / Mathf.Max(world.fogRadius, 0.01f);
            transform.localScale = new Vector3(scale, 1f, scale);
            Shader.SetGlobalFloat(PulseId, pulse);
            var gen = world.generator;
            Shader.SetGlobalVector(RockWallId, new Vector4(gen.wallCenter.x, gen.boundaryWall ? gen.wallDistance : 0, gen.wallCenter.y, gen.WallTopY));
            Shader.SetGlobalFloat(UnderId, gen.baseHeight - Mathf.Abs(gen.amplitude) - 6f); // below the lowest ground

            // Tell the block shader where the wall is, so terrain sinks into mist in front of it.
            var c = transform.position;
            Shader.SetGlobalVector(CenterId, new Vector4(c.x, c.y, c.z, radius));
            // the outside of the fog wall's thickest layer: past this there's only the lid
            Shader.SetGlobalFloat(OuterId, (world.fogRadius + world.fogDepth) * scale + 1f);
            // the ground mist thins away at dusk and gathers again at dawn
            float day = world.dayNightCycle ? world.DayAmount : 1f;
            float mist = world.mistStrength * day * day; // thins out early in the evening
            // (in fog the mist builds up over a wider band in front of the closed-in wall, and fully)
            float mistWidth = world.mistWidth * (1f - 0.4f * world.Fogginess);
            mist = Mathf.Lerp(mist, Mathf.Max(mist, day * day), world.Fogginess);
            Shader.SetGlobalVector(MistId, new Vector4(mistWidth, mist, world.fogHeightAbove - 4f, 0)); // mist up to the fog lid
            // darker the deeper you are, to match the darkness underground
            var col = world.CurrentFogColor;
            // at night the wall and its lid go black, so they still shut out the sky (stars and
            // moon) behind them instead of letting it show
            if (world.dayNightCycle) col = Color.Lerp(Color.black, col, world.DayAmount);
            // (Fog seen down a tunnel is darkened by the fog shader itself: wherever the fog lies
            // inside rock. Out in the open it keeps its daylight colour, even seen from inside.)
            Shader.SetGlobalVector(ColorId, Linear(col));
            // the ground mist goes by the height of each misted spot, with the same rule
            // and darkens to black with the night (like the wall) instead of hazing things grey
            // (2026-10-26 17:54, user: "weather has a habit of looking weird" - on a grey day the mist on the land and the trees
            // in it came out far paler than the fog wall behind: these globals went to the shaders as they are, while the wall's
            // own colour (a material's) is turned to linear light first - the same grey, but the mist's read as linear, so 0.5
            // showed as 0.73. Now all three are sent in linear light, as the wall's is.)
            Shader.SetGlobalVector(MistSurfaceId, Linear(Color.Lerp(Color.black, world.SurfaceFogColor, day)));
            Shader.SetGlobalVector(MistDeepId, Linear(world.deepFogColor));
            Shader.SetGlobalVector(MistDarkenId, new Vector4(world.fogDarkenStartY, world.fogDarkenFullY, 0, 0));
            // the wisps of mist in front of the wall thin away at night, leaving just the dark wall
            float wispFade = world.dayNightCycle ? world.DayAmount : 1f;
            if (Mathf.Abs(wispFade - appliedWispFade) > 0.002f)
            {
                appliedWispFade = wispFade;
                for (int i = 0; i < wispMaterials.Count; i++)
                    if (wispMaterials[i] != null) wispMaterials[i].SetFloat("_Alpha", wispAlphas[i] * wispFade);
            }
            if (col != appliedColor)
            {
                appliedColor = col;
                foreach (var m in layerMaterials) if (m != null) m.SetColor("_Color", col);
            }
        }


        public void Rebuild()
        {
            if (world == null) return;
            ClearLayers();

            var shader = Shader.Find("Forgotten/Fog Wall");
            if (shader == null) { Debug.LogWarning("[Forgotten] Fog Wall shader not found."); return; }
            if (noise == null) noise = MakeNoise(64, 1234);

            int n = Mathf.Max(2, world.fogLayers);
            // always reach well below the bottom of the world, so you can't look underneath it
            float below = Mathf.Max(world.fogDepthBelow, world.fogLevel - world.WorldFloorY + 24f);
            float above = world.fogHeightAbove, height = below + above;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);              // 0 = innermost, 1 = outer edge
                float radius = world.fogRadius + world.fogDepth * t;
                bool outer = i == n - 1;

                var go = new GameObject($"Fog Layer {i + 1}");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = SquareRing(radius, -below, above);
                var r = go.AddComponent<MeshRenderer>();
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;

                var m = new Material(shader) { name = go.name };
                m.SetTexture("_NoiseTex", noise);
                m.SetColor("_Color", world.CurrentFogColor);
                layerMaterials.Add(m);
                // inner layers are faint wisps; together they thicken; the last one is solid
                float alpha = outer ? 1f : Mathf.Lerp(0.12f, 0.3f, t);
                m.SetFloat("_Alpha", alpha);
                if (!outer) { wispMaterials.Add(m); wispAlphas.Add(alpha); }
                m.SetFloat("_NoiseAmount", outer ? 0f : 0.75f);
                // about one noise pixel per 0.4 block, so the mist is chunky like everything else
                float around = Mathf.Round(8f * radius / 26f);
                m.SetVector("_Tiling", new Vector4(around, Mathf.Round(height / 26f), i * 0.37f, i * 0.61f));
                m.SetVector("_Scroll", new Vector4((i % 2 == 0 ? 1f : -1f) * (0.004f + 0.002f * i), 0.006f, 0, 0));
                // solid up to the fog lid, then fade into the sky over the last 4 blocks
                m.SetFloat("_FadeTop", 1f - 4f / height);
                m.renderQueue = 3000 + (n - i); // draw the outer (far) layers first
                r.sharedMaterial = m;

                layers.Add(go);

                if (outer)
                {
                    // a solid floor under everything, closing the bottom of the fog wall
                    var floor = new GameObject("Fog Floor");
                    floor.transform.SetParent(transform, false);
                    floor.AddComponent<MeshFilter>().sharedMesh = FloorQuad(radius, -below);
                    var fr = floor.AddComponent<MeshRenderer>();
                    fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    fr.receiveShadows = false;
                    fr.sharedMaterial = m;
                    layers.Add(floor);

                    // a lid of fog spreading out from the top of the wall, so from up high you look
                    // out over a sea of fog instead of the unloaded world beyond. It faces up only,
                    // so from the ground it's never seen.
                    var lidMat = new Material(m) { name = "Fog Lid" };
                    lidMat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                    layerMaterials.Add(lidMat);
                    var lid = new GameObject("Fog Lid");
                    lid.transform.SetParent(transform, false);
                    lid.AddComponent<MeshFilter>().sharedMesh = LidRing(radius, 4000f, above - 4f);
                    var lr = lid.AddComponent<MeshRenderer>();
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    lr.receiveShadows = false;
                    lr.sharedMaterial = lidMat;
                    layers.Add(lid);
                }
            }
        }

        // A flat square ring facing up, from `inner` to `outer` blocks out on each side.
        static Mesh LidRing(float inner, float outer, float y)
        {
            var verts = new List<Vector3>(); var tris = new List<int>();
            void Rect(float x0, float z0, float x1, float z1)
            {
                int b = verts.Count;
                verts.Add(new Vector3(x0, y, z0)); verts.Add(new Vector3(x0, y, z1));
                verts.Add(new Vector3(x1, y, z1)); verts.Add(new Vector3(x1, y, z0));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }
            Rect(-outer, inner, outer, outer);     // north
            Rect(-outer, -outer, outer, -inner);   // south
            Rect(inner, -inner, outer, inner);     // east
            Rect(-outer, -inner, -inner, inner);   // west
            var mesh = new Mesh { name = "Fog Lid" };
            mesh.SetVertices(verts);
            var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            foreach (var v in verts) { normals.Add(Vector3.up); uvs.Add(new Vector2(v.x / (outer * 2f), 0.5f)); }
            mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.SetColors(new Color[verts.Count]);   // (no plate colour of its own: alpha 0)
            mesh.bounds = new Bounds(new Vector3(0, y, 0), new Vector3(outer * 2f, 2f, outer * 2f));
            return mesh;
        }

        static Mesh FloorQuad(float half, float y)
        {
            var mesh = new Mesh { name = "Fog Floor" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-half, y, -half), new Vector3(-half, y, half),
                new Vector3(half, y, half), new Vector3(half, y, -half),
            });
            mesh.SetNormals(new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up });
            // uv.y = 0.5 keeps it clear of the shader's fade at the top of the wall
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f) });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.SetColors(new Color[4]);   // (no plate colour of its own: alpha 0)
            mesh.bounds = new Bounds(new Vector3(0, y, 0), new Vector3(half * 2 + 12f, 2f, half * 2 + 12f));
            return mesh;
        }

        // Four walls forming a square around the y axis, `half` blocks out on each side, from y0 to y1: one plane a side
        // (back to this 2026-10-26 17:41, from the plates). uv.x runs once around the square, uv.y from bottom to top;
        // normals point outwards. Vertex colours alpha 0 (the shader's plate colour: none).
        static Mesh SquareRing(float half, float y0, float y1)
        {
            Vector3[] corners =
            {
                new Vector3(-half, 0, -half), new Vector3(half, 0, -half),
                new Vector3(half, 0, half), new Vector3(-half, 0, half),
            };
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int side = 0; side < 4; side++)
            {
                Vector3 a = corners[side], c = corners[(side + 1) % 4];
                Vector3 outward = -Vector3.Cross(c - a, Vector3.up).normalized;
                int b = verts.Count;
                verts.Add(new Vector3(a.x, y0, a.z)); verts.Add(new Vector3(a.x, y1, a.z));
                verts.Add(new Vector3(c.x, y0, c.z)); verts.Add(new Vector3(c.x, y1, c.z));
                for (int q = 0; q < 4; q++) normals.Add(outward);
                uvs.Add(new Vector2(side / 4f, 0f)); uvs.Add(new Vector2(side / 4f, 1f));
                uvs.Add(new Vector2((side + 1) / 4f, 0f)); uvs.Add(new Vector2((side + 1) / 4f, 1f));
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 2); tris.Add(b + 1); tris.Add(b + 3);
            }
            var mesh = new Mesh { name = "Fog Ring" };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetColors(new Color[verts.Count]); mesh.SetTriangles(tris, 0);
            float pad = 6f; // room for the pulse
            mesh.bounds = new Bounds(new Vector3(0, (y0 + y1) * 0.5f, 0), new Vector3(half * 2 + pad * 2, y1 - y0 + pad, half * 2 + pad * 2));
            return mesh;
        }

        // Tileable blocky value noise (two octaves), point-filtered for a pixel look.
        static Texture2D MakeNoise(int size, int seed)
        {
            var rng = new System.Random(seed);
            float[,] Grid(int cells)
            {
                var g = new float[cells, cells];
                for (int y = 0; y < cells; y++)
                for (int x = 0; x < cells; x++) g[x, y] = (float)rng.NextDouble();
                return g;
            }
            float Sample(float[,] g, int cells, float u, float v)
            {
                float fx = u * cells, fy = v * cells;
                int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
                float tx = Mathf.SmoothStep(0, 1, fx - x0), ty = Mathf.SmoothStep(0, 1, fy - y0);
                int x1 = (x0 + 1) % cells, y1 = (y0 + 1) % cells; x0 %= cells; y0 %= cells;
                return Mathf.Lerp(Mathf.Lerp(g[x0, y0], g[x1, y0], tx), Mathf.Lerp(g[x0, y1], g[x1, y1], tx), ty);
            }
            var coarse = Grid(6); var fine = Grid(16);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, name = "Fog Noise",
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                float n = Sample(coarse, 6, u, v) * 0.65f + Sample(fine, 16, u, v) * 0.35f;
                byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(n * 255f), 0, 255);
                px[y * size + x] = new Color32(b, b, b, 255);
            }
            tex.SetPixels32(px);
            tex.Apply(false);
            return tex;
        }

        void ClearLayers()
        {
            foreach (var l in layers)
            {
                if (l == null) continue;
                Destroy(l.GetComponent<MeshFilter>().sharedMesh);
                Destroy(l.GetComponent<MeshRenderer>().sharedMaterial);
                Destroy(l);
            }
            layers.Clear();
            layerMaterials.Clear();
            wispMaterials.Clear();
            wispAlphas.Clear();
            appliedWispFade = -1f;
            appliedColor = new Color(-1, -1, -1, -1);
        }

        void OnDestroy()
        {
            Shader.SetGlobalVector(MistId, Vector4.zero); // no mist without a wall
            ClearLayers();
            if (noise != null) Destroy(noise);
        }
    }
}
