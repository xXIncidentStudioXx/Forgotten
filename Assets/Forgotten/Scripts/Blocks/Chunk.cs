using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A 32x32x32 piece of the world. Stores block ids and turns them into one
    /// mesh containing only faces that touch air, with one submesh per
    /// material used (blocks can have different top / side / bottom materials).
    /// </summary>
    public class Chunk
    {
        public const int Size = 32;
        public const int Shift = 5;          // Size == 1 << Shift
        public const int Mask = Size - 1;
        public const int Volume = Size * Size * Size;

        public readonly Vector3Int coord;
        public readonly ushort[] data;
        public bool edited;      // changed by the player; kept in memory when unloaded
        public bool meshDirty = true;

        GameObject go;

        // Glowing blocks (lava) light their surroundings: the chunk is split into 8x8x8 boxes,
        // and each box with glowing faces gets one warm, flickering light at their middle.
        readonly List<GameObject> glowLights = new List<GameObject>();
        MeshFilter filter;
        MeshRenderer renderer;
        bool hasMesh;

        /// <summary>How the chunk is drawn. Chunks past the fog wall can't be seen, so they
        /// are skipped, or only drawn into the shadow map if their shadow could reach the visible area.</summary>
        public enum Visibility { Shown, ShadowOnly, Hidden }
        Visibility visibility = Visibility.Shown;

        public void SetVisibility(Visibility v)
        {
            if (v == visibility) return;
            visibility = v;
            ApplyVisibility();
        }

        // ---- fading in and out (2026-10-26 18:01, user: "for blocks loaded in and out, instead of popping in and out let's have
        // them fade in and out"): a chunk coming into sight - its first time drawn, or back from behind the fog - fades in over
        // FadeSeconds; one going out of sight, or unloaded while still seen, fades out before it's hidden or gone. The block
        // shader drops its pixels in a dither (_ChunkHide: 0 all there .. 1 all gone), set on the renderer only while it fades,
        // so the rest of the time chunks draw as before. Shadows aren't faded. A chunk changed by an edit (its mesh rebuilt) is
        // never faded - only whole chunks appearing and going. Nothing fades while the world is loading (Chunk.FadesOn).
        public const float FadeSeconds = 0.6f;
        /// <summary>Whether chunks fade at all just now (BlockWorld: not while loading).</summary>
        public static bool FadesOn;
        static readonly List<Chunk> fading = new List<Chunk>();
        static MaterialPropertyBlock fadeBlock;
        static readonly int HideId = Shader.PropertyToID("_ChunkHide");
        float shown;          // (how far it's in: 0 .. 1)
        bool everShown;       // (drawn before: a later mesh coming in, from an edit, doesn't fade)
        bool dying;           // (unloaded: going, then destroyed)
        bool meshedOnce;      // (its mesh has been worked out before, even if it was empty)
        bool Wanted => !dying && hasMesh && visibility == Visibility.Shown;

        void ApplyVisibility()
        {
            if (renderer == null) return;
            bool want = Wanted;
            if (!FadesOn) { shown = want ? 1f : 0f; if (want) everShown = true; Settle(); return; }
            if (want && !everShown && shown <= 0f) { everShown = true; StartFade(); return; }
            everShown |= want;
            if (want && shown >= 1f) { Settle(); return; }
            if (!want && shown <= 0f) { Settle(); return; }
            StartFade();
        }
        // where it's going, as it's got there (drawn or not, and its shadows), with no fade showing
        void Settle()
        {
            if (renderer == null) return;
            bool want = Wanted;
            renderer.enabled = (want || (hasMesh && !dying && visibility == Visibility.ShadowOnly));
            renderer.shadowCastingMode = visibility == Visibility.ShadowOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            renderer.SetPropertyBlock(null);
        }
        void StartFade()
        {
            renderer.enabled = true;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            if (!fading.Contains(this)) fading.Add(this);
            Show();
        }
        void Show()
        {
            if (fadeBlock == null) fadeBlock = new MaterialPropertyBlock();
            fadeBlock.SetFloat(HideId, 1f - shown * shown * (3f - 2f * shown));
            renderer.SetPropertyBlock(fadeBlock);
        }

        /// <summary>Moves every fading chunk on by dt (BlockWorld, every frame).</summary>
        public static void TickFades(float dt)
        {
            for (int i = fading.Count - 1; i >= 0; i--)
            {
                var c = fading[i];
                if (c.renderer == null) { fading.RemoveAt(i); continue; }
                bool want = c.Wanted;
                c.shown = Mathf.MoveTowards(c.shown, want ? 1f : 0f, dt / FadeSeconds);
                if ((want && c.shown >= 1f) || (!want && c.shown <= 0f))
                {
                    fading.RemoveAt(i);
                    if (c.dying) { c.DestroyNow(); continue; }
                    c.Settle();
                }
                else c.Show();
            }
        }
        /// <summary>Every chunk still fading out after being unloaded: gone at once (the world going).</summary>
        public static void EndFades()
        {
            foreach (var c in fading) if (c.dying) c.DestroyNow();
            fading.Clear();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { fading.Clear(); fadeBlock = null; FadesOn = false; }
        Mesh mesh;

        public Chunk(Vector3Int coord, ushort[] data)
        {
            this.coord = coord;
            this.data = data;
        }

        public Vector3Int Origin => coord * Size;

        public static int Index(int x, int y, int z) => x + (z << Shift) + (y << (Shift * 2));

        // ------------------------------------------------------------ meshing

        internal static readonly Vector3Int[] Dirs =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1),
        };

        internal static readonly Vector3[] Corners =
        {
            new Vector3(0, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 1, 0), new Vector3(0, 1, 0),
            new Vector3(0, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 1, 1), new Vector3(0, 1, 1),
        };

        // Per face (same order as Dirs): bottom-left, top-left, top-right, bottom-right
        // as seen from outside the block, so the quad winds clockwise (Unity front face).
        internal static readonly int[,] FaceCorners =
        {
            { 1, 2, 6, 5 }, // +x
            { 4, 7, 3, 0 }, // -x
            { 3, 7, 6, 2 }, // +y
            { 1, 5, 4, 0 }, // -y
            { 5, 6, 7, 4 }, // +z
            { 0, 3, 2, 1 }, // -z
        };

        internal static readonly Vector2[] FaceUVs = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };

        // Tangent (direction the texture's u runs in, w = bitangent sign) for every face
        // and each of the 4 texture rotations, so normal maps turn with the texture.
        internal static readonly Vector4[] FaceTangents = BuildTangents();

        static Vector4[] BuildTangents()
        {
            var t = new Vector4[6 * 4];
            for (int f = 0; f < 6; f++)
            {
                Vector3 p0 = Corners[FaceCorners[f, 0]], p1 = Corners[FaceCorners[f, 1]], p3 = Corners[FaceCorners[f, 3]];
                Vector3 n = Dirs[f];
                for (int r = 0; r < 4; r++)
                {
                    Vector2 uv0 = FaceUVs[r], uv1 = FaceUVs[(1 + r) & 3], uv3 = FaceUVs[(3 + r) & 3];
                    Vector3 dP1 = p1 - p0, dP2 = p3 - p0;
                    Vector2 d1 = uv1 - uv0, d2 = uv3 - uv0;
                    float det = d1.x * d2.y - d2.x * d1.y;
                    Vector3 tangent = (dP1 * d2.y - dP2 * d1.y) / det;
                    Vector3 bitangent = (dP2 * d1.x - dP1 * d2.x) / det;
                    float w = Vector3.Dot(Vector3.Cross(n, tangent), bitangent) < 0 ? -1f : 1f;
                    t[f * 4 + r] = new Vector4(tangent.x, tangent.y, tangent.z, w);
                }
            }
            return t;
        }

        // Stable per-face pseudo-random number, so a block keeps its rotation when the chunk rebuilds.
        internal static int FaceRotation(int x, int y, int z, int f)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(f * 2654435761u);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (int)(h & 3);
            }
        }

        // Scratch buffers for BuildBlockMesh (main thread only). Chunk meshes are built by
        // ChunkMesher, which has its own buffers so it can run on any thread.
        static readonly List<Vector3> Verts = new List<Vector3>(64);
        static readonly List<Vector3> Normals = new List<Vector3>(64);
        static readonly List<Vector2> UVs = new List<Vector2>(64);
        static readonly List<Vector4> Tangents = new List<Vector4>(64);
        static readonly List<Color32> Colors = new List<Color32>(64);   // r = how much sky the face sees
        static readonly List<Vector4> CornerSky = new List<Vector4>(64);
        static readonly Dictionary<Material, List<int>> Tris = new Dictionary<Material, List<int>>();
        static readonly List<Material> Order = new List<Material>();

        // Skylight fades out gradually under cover: a spot SkyReach blocks (or more) from the
        // nearest open sky is pitch black; one block in is only slightly darker.
        public const int SkyReach = 8;

        // Light for 0..SkyReach blocks from open sky, eased so it fades gently then sinks to black.
        internal static readonly byte[] SkyFalloff = BuildFalloff();
        static byte[] BuildFalloff()
        {
            var f = new byte[SkyReach + 2];
            for (int r = 0; r <= SkyReach + 1; r++)
            {
                float t = 1f - r / (float)(SkyReach + 1);   // 1 = open sky, 0 = too far in
                f[r] = (byte)Mathf.RoundToInt(255f * t * t * (3f - 2f * t));
            }
            return f;
        }

        // How much sky light reaches the air cell at (x, y, z), read straight from the live world
        // (main thread only; used for single blocks, e.g. falling ones). Full if nothing opaque is
        // above it. Otherwise light has to find its way in from open sky through air (or leaves),
        // like water, losing a bit with every block it travels: a sealed room is pitch black, a
        // room with a doorway glows near the door and darkens further in.
        public static byte SkyAtWorld(BlockWorld world, int x, int y, int z) => SkyFalloff[SkyDistance(world, x, y, z)];

        // Search space for the light path: a cube SkyReach blocks out each way.
        const int D = 2 * SkyReach + 1;
        static readonly int[] Seen = new int[D * D * D];
        static readonly int[] Queue = new int[D * D * D];
        static readonly byte[] Steps = new byte[D * D * D];
        static int searchId;
        static readonly int[] StepX = { 1, -1, 0, 0, 0, 0 }, StepY = { 0, 0, 1, -1, 0, 0 }, StepZ = { 0, 0, 0, 0, 1, -1 };

        // Fewest blocks (through air) from (x, y, z) to a spot open to the sky; SkyReach + 1 if none is close.
        static int SkyDistance(BlockWorld world, int x, int y, int z)
        {
            if (world.ColumnTop(x, z) < y) return 0;
            if (++searchId == int.MaxValue) { System.Array.Clear(Seen, 0, Seen.Length); searchId = 1; }

            int start = SkyReach + SkyReach * D + SkyReach * D * D;
            int head = 0, tail = 0;
            Queue[tail++] = start; Seen[start] = searchId; Steps[start] = 0;
            while (head < tail)
            {
                int i = Queue[head++];
                int steps = Steps[i];
                if (steps >= SkyReach) continue;
                int ox = i % D, oz = (i / D) % D, oy = i / (D * D);
                for (int k = 0; k < 6; k++)
                {
                    int nx = ox + StepX[k], ny = oy + StepY[k], nz = oz + StepZ[k];
                    if ((uint)nx >= D || (uint)ny >= D || (uint)nz >= D) continue;
                    int n = nx + nz * D + ny * D * D;
                    if (Seen[n] == searchId) continue;
                    Seen[n] = searchId;
                    int wx = x + nx - SkyReach, wy = y + ny - SkyReach, wz = z + nz - SkyReach;
                    if (world.IsOpaque(world.GetBlockId(new Vector3Int(wx, wy, wz)))) continue;
                    if (world.ColumnTop(wx, wz) < wy) return steps + 1;   // found the sky
                    Steps[n] = (byte)(steps + 1);
                    Queue[tail++] = n;
                }
            }
            return SkyReach + 1;
        }

        // The face's two in-plane axes (matching the shader): x faces use (z, y), y faces (x, z), z faces (x, y).
        internal static void FaceAxes(Vector3Int n, out Vector3Int a, out Vector3Int b)
        {
            if (n.x != 0) { a = new Vector3Int(0, 0, 1); b = new Vector3Int(0, 1, 0); }
            else if (n.y != 0) { a = new Vector3Int(1, 0, 0); b = new Vector3Int(0, 0, 1); }
            else { a = new Vector3Int(1, 0, 0); b = new Vector3Int(0, 1, 0); }
        }

        // ------------------------------------------------------------ rebuilding

        // Each rebuild gets a number; a mesh built in the background is only used if no newer
        // rebuild has happened since it was started.
        internal int meshSerial;
        /// <summary>True while this chunk's mesh is being built on a worker thread.</summary>
        internal bool meshing;
        /// <summary>True once the chunk's mesh shows its current blocks.</summary>
        public bool MeshReady => !meshDirty && !meshing;

        static readonly ChunkMesher MainMesher = new ChunkMesher();
        static readonly MeshInput MainInput = new MeshInput();
        static readonly MeshOutput MainOutput = new MeshOutput();

        /// <summary>Rebuilds the mesh right now, on this thread (used for the player's own edits,
        /// so they show the same frame). Streaming rebuilds go through BlockWorld's worker threads.</summary>
        public void Rebuild(BlockWorld world)
        {
            meshDirty = false;
            world.PrepareMeshInput(this, MainInput);
            MainMesher.Build(MainInput, MainOutput);
            ApplyMesh(world, MainOutput);
        }

        /// <summary>Uploads a finished mesh (main thread).</summary>
        public void ApplyMesh(BlockWorld world, MeshOutput m)
        {
            if (m.verts.Count == 0)
            {
                hasMesh = false;
                meshedOnce = true;
                ApplyVisibility();
                UpdateGlowLights(world, m.glow);
                if (mesh != null) mesh.Clear();
                return;
            }

            EnsureObject(world.transform);
            mesh.Clear();
            mesh.indexFormat = m.verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(m.verts);
            mesh.SetNormals(m.normals);
            mesh.SetUVs(0, m.uvs);
            mesh.SetTangents(m.tangents);
            mesh.SetColors(m.colors);
            mesh.SetUVs(1, m.cornerSky);
            mesh.subMeshCount = m.order.Count;
            var mats = new Material[m.order.Count];
            for (int i = 0; i < m.order.Count; i++)
            {
                mesh.SetTriangles(m.tris[m.order[i]], i, false);
                mats[i] = m.info.materials[m.order[i]];
            }
            mesh.RecalculateBounds();
            UpdateGlowLights(world, m.glow);
            renderer.sharedMaterials = mats;
            // (an empty chunk given its first blocks by an edit, in sight: they're there at once - only whole chunks fade in)
            if (!hasMesh && meshedOnce && visibility == Visibility.Shown) { everShown = true; shown = 1f; }
            hasMesh = true;
            meshedOnce = true;
            ApplyVisibility();
        }

        /// <summary>
        /// Builds a stand-alone mesh of one block (all 6 faces, centred on the origin) that
        /// looks exactly like that block in the world: same materials and texture rotations.
        /// Returns the materials, one per submesh.
        /// </summary>
        public static Material[] BuildBlockMesh(BlockWorld world, ushort id, Vector3Int cell, Mesh target)
        {
            Verts.Clear(); Normals.Clear(); UVs.Clear(); Tangents.Clear(); Order.Clear();
            foreach (var list in Tris.Values) list.Clear();

            var type = world.registry.Get(id);
            bool rotates = type != null && type.randomRotation;
            bool upright = type != null && type.topMaterial != null;
            // (a short block - a slime's corpse - sits on the bottom of its cell: top lowered, sides cut down)
            float height = type != null && !type.liquid && !type.cross ? Mathf.Clamp(type.height, 0.05f, 1f) : 1f;
            var half = Vector3.one * 0.5f;
            Colors.Clear(); CornerSky.Clear();

            for (int f = 0; f < 6; f++)
            {
                var mat = world.MaterialFor(id, f);
                if (mat == null) continue;
                if (!Tris.TryGetValue(mat, out var tris)) Tris[mat] = tris = new List<int>(64);
                if (tris.Count == 0) Order.Add(mat);

                bool isSide = f != 2 && f != 3;
                int rot = rotates && !(isSide && upright) ? FaceRotation(cell.x, cell.y, cell.z, f) : 0;
                float underRot = rotates && isSide && upright ? FaceRotation(cell.x, cell.y, cell.z, f) * 2f : 0f;
                var front = cell + Dirs[f];
                byte sky = SkyAtWorld(world, front.x, front.y, front.z);
                int b = Verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    var corner = Corners[FaceCorners[f, k]];
                    var fuv = FaceUVs[(k + rot) & 3];
                    if (height < 1f)
                    {
                        if (f == 2) corner.y = height;
                        else if (isSide) { corner.y = corner.y > 0.5f ? height : 0f; fuv.y = corner.y; }
                    }
                    Verts.Add(corner - half);
                    Normals.Add(Dirs[f]);
                    UVs.Add(new Vector2(fuv.x + underRot, fuv.y));
                    Tangents.Add(FaceTangents[f * 4 + rot]);
                    Colors.Add(new Color32(sky, sky, sky, 255));
                    CornerSky.Add(Vector4.one * (sky / 255f));
                }
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            target.Clear();
            target.SetVertices(Verts);
            target.SetNormals(Normals);
            target.SetUVs(0, UVs);
            target.SetTangents(Tangents);
            target.SetColors(Colors);
            target.SetUVs(1, CornerSky);
            target.subMeshCount = Order.Count;
            var mats = new Material[Order.Count];
            for (int i = 0; i < Order.Count; i++)
            {
                target.SetTriangles(Tris[Order[i]], i, false);
                mats[i] = Order[i];
            }
            target.RecalculateBounds();
            return mats;
        }

        void EnsureObject(Transform parent)
        {
            if (go != null) return;
            go = new GameObject($"Chunk {coord.x},{coord.y},{coord.z}");
            go.transform.SetParent(parent, false);
            go.transform.position = Origin;
            filter = go.AddComponent<MeshFilter>();
            renderer = go.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.On;
            mesh = new Mesh { name = go.name };
            mesh.MarkDynamic();
            filter.sharedMesh = mesh;
        }

        // the lava's lights, kept and moved rather than destroyed and made again on every re-mesh (2026-10-26: up to 64 a chunk)
        void UpdateGlowLights(BlockWorld world, Vector4[] glowBoxes)
        {
            if (go == null)
            {
                foreach (var old in glowLights) if (old != null) Object.Destroy(old);
                glowLights.Clear();
                return;
            }
            int used = 0;
            for (int i = 0; i < glowBoxes.Length; i++)
            {
                var g = glowBoxes[i];
                if (g.w <= 0) continue;
                GameObject lgo = null;
                while (used < glowLights.Count && (lgo = glowLights[used]) == null) glowLights.RemoveAt(used);
                Light l;
                if (lgo == null)
                {
                    lgo = new GameObject("Lava Glow");
                    lgo.transform.SetParent(go.transform, false);
                    l = lgo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.shadows = LightShadows.None;
                    lgo.AddComponent<GlowFlicker>();
                    glowLights.Add(lgo);
                }
                else l = lgo.GetComponent<Light>();
                used++;
                lgo.transform.localPosition = new Vector3(g.x / g.w, g.y / g.w + 1.2f, g.z / g.w);
                l.color = world.lavaLightColor;
                l.range = world.lavaLightRange;
                float intensity = world.lavaLightIntensity * Mathf.Clamp(Mathf.Sqrt(g.w) / 4f, 0.5f, 1.4f); // bigger pools glow brighter
                l.intensity = intensity;
                lgo.GetComponent<GlowFlicker>()?.SetBase(intensity);
            }
            for (int i = glowLights.Count - 1; i >= used; i--)
            {
                if (glowLights[i] != null) Object.Destroy(glowLights[i]);
                glowLights.RemoveAt(i);
            }
        }

        /// <summary>Unloaded: if it's being seen, it fades out first (then goes); otherwise it goes at once.</summary>
        public void Destroy(bool fade)
        {
            if (fade && FadesOn && renderer != null && renderer.enabled && Wanted && shown > 0f)
            {
                dying = true;
                StartFade();
                return;
            }
            DestroyNow();
        }
        public void Destroy() => DestroyNow();
        void DestroyNow()
        {
            if (mesh != null) Object.Destroy(mesh);
            if (go != null) Object.Destroy(go);
            go = null; mesh = null;
            glowLights.Clear();
        }
    }

    /// <summary>Slow, uneven flicker for lava light.</summary>
    public class GlowFlicker : MonoBehaviour
    {
        Light l;
        float baseIntensity, seed;

        bool hasBase;
        void Start()
        {
            l = GetComponent<Light>();
            if (!hasBase) baseIntensity = l.intensity;
            seed = Random.value * 100f;
        }

        /// <summary>How bright it is before flickering (when a kept light is moved to another pool).</summary>
        public void SetBase(float intensity) { baseIntensity = intensity; hasBase = true; }

        void Update()
        {
            float n = Mathf.PerlinNoise(seed, Time.time * 1.3f);
            l.intensity = baseIntensity * Mathf.Lerp(0.75f, 1.1f, n);
        }
    }
}
