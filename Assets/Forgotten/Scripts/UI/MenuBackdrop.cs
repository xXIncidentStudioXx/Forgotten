using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The title screen's background: you stand in a 2x2 stone tunnel, like the real ones,
    /// just short of where it meets another tunnel running left and right, and face the bare
    /// stone wall across the junction, a torch burning on it to either side of you. Round the
    /// corner to the left, the side tunnel opens into a spiral shaft like the game's own (a
    /// 5x5 hole with steps winding down its sides): choosing Single Player takes the view
    /// there, and the worlds are written on its walls. Round the corner to the right, the side
    /// tunnel becomes a straight staircase going down: that's where Multiplayer takes you.
    /// Choosing Leave pulls the view back down your own tunnel into the dark. Choosing Settings
    /// turns you round: far down your own tunnel is a white light, its mouth, and the view
    /// goes down to it and out into the open: the real world, seen from where the player stands
    /// (or, if it's still loading, a misty field below a cliff), where the settings are.
    ///
    /// It's built high above the player (where the world's mist and fog never reach), drawn
    /// by its own camera while the title screen is up, and thrown away when the game starts.
    /// Created by MainMenu.
    /// </summary>
    public class MenuBackdrop : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        const float Height = 2000f;   // how far above the player it's built
        const int X0 = -12, X1 = 23, Y0 = -24, Y1 = 10, Z0 = -23, Z1 = 26; // the block of rock it's cut from

        // the layout (blocks, relative to the camera's tunnel, which is x 0..1)
        const int Cross = 10;       // the crossing tunnel runs along x at z = Cross, Cross + 1; its far wall is at Cross + 2
        // Behind you, your tunnel comes out of a cliff face into the open: everything at z <= OutZ
        // is outside (open above the ground at y = 0), and the cliff's face is the plane z = OutZ + 1.
        const int OutZ = -24;
        public const float MouthZ = OutZ + 1;

        Camera cam, mainCam;
        int mainMask;
        CameraClearFlags mainClear;
        Color mainBackground;
        readonly List<Material> made = new List<Material>();
        Vector3 camBase;

        void Start()
        {
            if (world == null) { Destroy(gameObject); return; }
            FindEntrance(world.ViewerPosition);
            var p = world.ViewerPosition;
            // centred on the player sideways, so the ground mist (measured from the fog wall
            // around the player) never reaches it
            transform.position = homePos = new Vector3(Mathf.Floor(p.x) - 1f, Height, Mathf.Floor(p.z) - 2f);

            BuildRock();
            // a torch on the wall ahead, to either side of you (the same distance each way)
            AddTorch(new Vector3(-2f, 1f, Cross + 1), Vector3.back, false);  // in the top block, as if placed there in the game
            AddTorch(new Vector3(3f, 1f, Cross + 1), Vector3.back, false);
            // round the corner to the left: one on each side wall of the shaft, near you (in front of the crossing tunnel)
            AddTorch(new Vector3(ShaftX - 1, 1f, ShaftZ), Vector3.forward, false);     // left wall
            AddTorch(new Vector3(ShaftX - 1, 1f, ShaftZ + 4), Vector3.back, false);    // right wall
            // round the corner to the right, at the head of the stairs: one on the right wall, over the first steps
            AddTorch(new Vector3(StairTopX + 2, 1f, Cross), Vector3.forward, false);

            // the camera: standing in the tunnel, facing the wall across the junction
            var go = new GameObject("Menu Camera");
            go.transform.SetParent(transform, false);
            camBase = JunctionPose.p; // a few blocks back from the junction
            cam = go.AddComponent<Camera>();
            Place(JunctionPose, true); // held still, facing the wall (a little down, so the floor ahead shows)
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 80f;
            BuildOutside();
            mainCam = Camera.main;
            if (mainCam != null)
            {
                cam.fieldOfView = MenuFov;   // (the Field of view setting is for the game; the menu keeps its own)
                cam.depth = mainCam.depth + 10f;
                // the world camera draws nothing meanwhile (the world still loads behind it)
                mainMask = mainCam.cullingMask; mainClear = mainCam.clearFlags; mainBackground = mainCam.backgroundColor;
                mainCam.cullingMask = 0;
                mainCam.clearFlags = CameraClearFlags.SolidColor;
                mainCam.backgroundColor = Color.black;
            }
        }

        void OnDestroy()
        {
            if (mainCam != null)
            {
                mainCam.cullingMask = mainMask;
                mainCam.clearFlags = mainClear;
                mainCam.backgroundColor = mainBackground;
            }
            foreach (var m in meshes) if (m != null) Destroy(m);
            EndWarmUp();
            if (world != null) world.sunNoonOverride = null;   // (the sun's own path again)
            // the world loads round the player again
            if (world != null && viewerProxy != null && world.viewer == viewerProxy)
            {
                world.viewer = oldViewer;
                world.RestartLoading();   // (the loading screen waits for the land round the player)
            }
            if (viewerProxy != null) Destroy(viewerProxy.gameObject);
            if (mistMesh != null) Destroy(mistMesh);
            foreach (var m in made) if (m != null) Destroy(m);
            if (fieldTorch != null) Destroy(fieldTorch);
        }

        // ------------------------------------------------------------------ the rock

        // Right: the side tunnel's right arm runs level to StairTopX, then two level blocks,
        // then one block down for every block along (with three blocks of headroom), 8 down
        // in all, then a level passage on into the dark - like the game's own staircases.
        public const int StairTopX = 7;
        const int StairDrop = 8;
        static int StairFloor(int x) => -Mathf.Clamp(x - StairTopX - 1, 0, StairDrop);

        // Left: a spiral shaft like the game's. Its near side (where the tunnel comes in) is the
        // column x = ShaftX; it runs 5 blocks on towards -x and covers z ShaftZ..ShaftZ + 4, so
        // the tunnel (z Cross, Cross + 1) arrives at the middle of its near side.
        public const int ShaftX = -6, ShaftZ = Cross - 1;
        const int ShaftDrop = 16, ShaftLow = -ShaftDrop - 6, ShaftHigh = 8;
        public const int CrossShaftX = ShaftX - 3;
        const int TunnelEndZ = ShaftZ - 30;     // the crossing tunnel's far end on the left (where the light is)   // the tunnel crossing the shaft (2 wide) runs along z here

        // 0 = not the shaft, 1 = open, 2 = a step (as in the world generator's ShaftAt).
        static int ShaftCell(int x, int y, int z)
        {
            if (y < ShaftLow || y > ShaftHigh) return 0;
            int u = z - ShaftZ, v = ShaftX - x;                   // u across the shaft, v away from the tunnel
            if (u < 0 || u > 4 || v < 0 || v > 4) return 0;
            if (u > 0 && u < 4 && v > 0 && v < 4) return 1;        // the open middle
            int ring = v == 0 ? u : u == 4 ? 4 + v : v == 4 ? 12 - u : 16 - v; // round the sides
            if ((ring == 1 || ring == 2) && y == -1) return 2;     // the landing you come in on
            int fromIn = -(y + 1);                                 // which step has its top here (going down)
            if (fromIn >= 1 && fromIn <= ShaftDrop && (2 + fromIn) % 16 == ring) return 2;
            if (ring == (3 + ShaftDrop) % 16 && y == -ShaftDrop - 1) return 2; // the landing at the bottom
            return 1;
        }

        // What's carved out.
        static bool Open(int x, int y, int z)
        {
            if (z <= OutZ) return y >= 0;                                                 // outside: open sky over the ground
            if (x >= 0 && x <= 1 && z > OutZ && z <= Cross + 1) return y >= 0 && y <= 1;  // the tunnel you stand in (it runs a long way back, out of the cliff)
            int sh = ShaftCell(x, y, z);
            if (sh != 0) return sh == 1;                                                   // the shaft on the left
            // a tunnel crossing the shaft from side to side (left to right as you look in), out into the dark both ways
            if (x >= CrossShaftX && x <= CrossShaftX + 1 && z >= TunnelEndZ && z <= ShaftZ + 15) return y >= 0 && y <= 1;
            if (z < Cross || z > Cross + 1) return false;
            if (x > ShaftX && x < StairTopX) return y >= 0 && y <= 1;                     // the tunnel across the junction
            int bottom = StairTopX + 1 + StairDrop;
            if (x >= StairTopX && x <= bottom) { int f = StairFloor(x); return y >= f && y <= f + 2; } // the stairs on the right
            if (x > bottom && x <= bottom + 5) return y >= -StairDrop && y <= -StairDrop + 1; // the passage below them
            return false;
        }

        // One mesh being put together from block faces.
        sealed class Faces
        {
            public readonly List<Vector3> verts = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<Vector2> uvs = new List<Vector2>();
            public readonly List<Vector4> tangents = new List<Vector4>(), corners = new List<Vector4>();
            public readonly List<Color32> colors = new List<Color32>();
            public readonly Dictionary<Material, List<int>> tris = new Dictionary<Material, List<int>>();
            public readonly List<Material> order = new List<Material>();
        }

        void BuildRock()
        {
            var reg = world.registry;
            ushort Find(string id)
            {
                var t = reg.blocks.Find(bt => bt != null && bt.id == id);
                return t != null ? reg.IdOf(t) : (ushort)0;
            }
            ushort stone = Find("stone");
            if (stone == 0) stone = Find("unbreakable_stone");
            if (stone == 0) return;

            var dark = new Color32(0, 0, 0, 255); // no sky reaches in here: only the torches light it
            var open = new Color32(255, 255, 255, 255); // (out of the cliff, the sky lights everything)
            void Face(Faces m, ushort id, int x, int y, int z, int f, bool outside)
            {
                var mat = world.MaterialFor(id, f);
                if (mat == null) return;
                var type = reg.Get(id);
                bool rotates = type != null && type.randomRotation;
                var d = Chunk.Dirs[f];
                if (!m.tris.TryGetValue(mat, out var list)) { m.tris[mat] = list = new List<int>(); m.order.Add(mat); }
                int rot = rotates ? Chunk.FaceRotation(x, y, z, f) : 0;
                int b = m.verts.Count;
                for (int k = 0; k < 4; k++)
                {
                    m.verts.Add(new Vector3(x, y, z) + Chunk.Corners[Chunk.FaceCorners[f, k]]);
                    m.normals.Add(d);
                    m.uvs.Add(Chunk.FaceUVs[(k + rot) & 3]);
                    m.tangents.Add(Chunk.FaceTangents[f * 4 + rot]);
                    m.colors.Add(outside ? open : dark);
                    m.corners.Add(outside ? Vector4.one : Vector4.zero);
                }
                list.Add(b); list.Add(b + 1); list.Add(b + 2);
                list.Add(b); list.Add(b + 2); list.Add(b + 3);
            }

            // the tunnels inside, the cliff face outside, and the field below it
            var inside = new Faces(); var cliff = new Faces(); var field = new Faces();
            for (int y = Y0; y <= Y1; y++)
            for (int z = Z0; z <= Z1; z++)
            for (int x = X0; x <= X1; x++)
            {
                if (Open(x, y, z)) continue;
                for (int f = 0; f < 6; f++)
                {
                    var d = Chunk.Dirs[f];
                    if (!Open(x + d.x, y + d.y, z + d.z)) continue; // only faces looking into the tunnel (or out of the cliff)
                    bool outside = z + d.z <= OutZ;
                    Face(outside ? cliff : inside, stone, x, y, z, f, outside);   // all stone, like the real tunnels
                }
            }
            // outside: a wide flat field of grass running off into the mist
            ushort grass = Find("grass");
            if (grass == 0) grass = stone;
            for (int z = OutZ - GroundDepth; z <= OutZ; z++)
            for (int x = -GroundHalfWidth; x <= GroundHalfWidth; x++)
                Face(field, grass, x, -1, z, 2, true);                // (face 2 = the top)

            tunnelRenderer = Build(inside, "Tunnel", true);
            cliffRenderer = Build(cliff, "Cliff", true);
            fieldRenderer = Build(field, "Field", true);
        }

        MeshRenderer Build(Faces m, string name, bool shadows)
        {
            if (m.verts.Count == 0) return null;
            var me = new Mesh { name = "Menu " + name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            me.SetVertices(m.verts); me.SetNormals(m.normals); me.SetUVs(0, m.uvs);
            me.SetTangents(m.tangents); me.SetColors(m.colors); me.SetUVs(1, m.corners);
            me.subMeshCount = m.order.Count;
            for (int i = 0; i < m.order.Count; i++) me.SetTriangles(m.tris[m.order[i]], i);
            me.RecalculateBounds();
            meshes.Add(me);
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = me;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = m.order.ToArray();
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return r;
        }
        readonly List<Mesh> meshes = new List<Mesh>();

        // ------------------------------------------------------------------ torches

        // A torch like the ones you place: leaning out from the wall of the given cell.
        Light AddTorch(Vector3 cell, Vector3 outOfWall, bool far)
        {
            var go = new GameObject(far ? "Far Torch" : "Torch");
            go.transform.SetParent(transform, false);
            torches.Add(go);
            go.transform.localPosition = new Vector3(cell.x + 0.5f, cell.y + 0.04f, cell.z + 0.5f) - outOfWall * 0.495f; // exactly where a placed torch sits
            go.transform.localRotation = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, outOfWall));

            var flame = Forgotten.Player.TorchModel.Build(go.transform, 0f);   // (the same torch as in the game; deep in the tunnel, so no sky light)

            var lgo = new GameObject("Light");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0, 0.42f, 0);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.range = far ? 9f : 10f;
            l.intensity = far ? 1.9f : 2.2f;
            l.shadows = LightShadows.Hard;
            l.shadowNearPlane = 0.1f;
            if (!far)
            {
                var f = lgo.AddComponent<Forgotten.Player.TorchFlicker>();
                f.flame = flame;
            }
            return l;
        }

        // ------------------------------------------------------------------ writing on the walls

        /// <summary>True once the tunnel and its camera exist.</summary>
        public bool Ready => cam != null;

        // ------------------------------------------------------------------ outside (settings)

        const int GroundDepth = 60, GroundHalfWidth = 50;
        const int MistCards = 26;
        const float MistNear = 3f, MistFar = 42f;  // the last card is solid: nothing shows past it
        Mesh mistMesh;
        Color32[] mistColors;
        Transform mouthGlow;
        Light mouthLight;
        GameObject mistObject;

        /// <summary>How white the screen should be washed: full as you pass out of the tunnel's
        /// mouth into the daylight (eyes not used to it yet), nothing elsewhere.</summary>
        public float Glare { get; private set; }
        /// <summary>How black the screen should be: going back into the cave, a moment of dark.</summary>
        public float Dark { get; private set; }
        const float DarkHold = 0.45f, DarkReach = 2.2f; // blocks either side of the change: fully black, then fading
        /// <summary>How bright the open air behind the menu is (0 inside, or at night).</summary>
        public float OutsideBrightness { get; private set; }

        // The mist outside: see-through sheets hung in front of the camera one behind another,
        // each hidden where the ground or rock is nearer, so the further away something is the
        // more sheets cover it, until the last (solid) one hides everything beyond.
        void BuildOutside()
        {
            var shader = Shader.Find("Forgotten/Wall Text");
            if (shader != null)
            {
                var mat = new Material(shader) { name = "Menu Mist", mainTexture = Texture2D.whiteTexture };
                made.Add(mat);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int j = 0; j < MistCards; j++)                    // farthest first, so they blend in order
                {
                    float d = Mathf.Lerp(MistFar, MistNear, j / (float)(MistCards - 1)), s = d * 3f;
                    int b = v.Count;
                    v.Add(new Vector3(-s, -s, d)); v.Add(new Vector3(-s, s, d)); v.Add(new Vector3(s, s, d)); v.Add(new Vector3(s, -s, d));
                    for (int k = 0; k < 4; k++) uv.Add(new Vector2(0.5f, 0.5f));
                    t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
                }
                mistColors = new Color32[v.Count];
                mistMesh = new Mesh { name = "Menu Mist" };
                mistMesh.SetVertices(v); mistMesh.SetUVs(0, uv); mistMesh.colors32 = mistColors; mistMesh.SetTriangles(t, 0);
                mistMesh.bounds = new Bounds(new Vector3(0, 0, MistFar * 0.5f), Vector3.one * MistFar * 6f);
                var go = mistObject = new GameObject("Mist");
                go.transform.SetParent(cam.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mistMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

            // the white light: the open air seen from down in the tunnel, too bright to see into
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "The Way Out";
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(1f, 1f, MouthZ - 0.02f);
            glow.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // facing back up the tunnel
            glow.transform.localScale = new Vector3(2f, 2f, 1f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var m = new Material(unlit) { name = "The Way Out" };
                m.SetColor("_BaseColor", Color.white);
                made.Add(m);
                glow.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mouthGlow = glow.transform;
            // and the pale light it throws a little way in
            var lgo = new GameObject("Light From Outside");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(1f, 1f, MouthZ + 0.7f);
            var l = mouthLight = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.92f, 0.95f, 1f);
            l.range = 9f;
            l.intensity = 1.4f;
            l.shadows = LightShadows.None;
        }

        // Every frame: the mist, the sky colour and the glare, from where the camera is.
        void UpdateOutside()
        {
            float z = curPos.z;
            float outside = Mathf.Clamp01((MouthZ + 0.5f - z) / 2.5f);   // 0 in the tunnel, 1 a few blocks out
            float past = z - MouthZ;                                      // how far in from the mouth
            Glare = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(Mathf.Abs(past - 0.3f) / 3f)) * 0.97f;
            Dark = 0f;
            if (Returning)
            {
                // going back in from the daylight: no glare, but the eyes take a moment in the dark -
                // the view sinks to black and comes back, and at its blackest you're back in the
                // tunnel up here (so the change can't be seen)
                Glare = 0f;
                float from = Mathf.Abs(z - HomeSwitchZ);
                Dark = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((from - DarkHold) / DarkReach));
            }
            if (mouthGlow != null) mouthGlow.gameObject.SetActive(past > 0.25f && !inWorld);
            Color air = world != null ? world.SurfaceFogColor : new Color(0.9f, 0.91f, 0.92f);
            if (inWorld)
            {
                OutsideBrightness = outside * (0.299f * air.r + 0.587f * air.g + 0.114f * air.b);
                CopyLook(true);   // (follows the game camera's anti-aliasing as it's changed)
                return;           // (the world has its own sky and fog)
            }
            cam.backgroundColor = Color.Lerp(Color.black, air, outside);
            OutsideBrightness = outside * (0.299f * air.r + 0.587f * air.g + 0.114f * air.b);
            if (mistMesh == null) return;
            mistObject.SetActive(outside > 0f);           // (nothing to draw down in the tunnel)
            if (outside <= 0f) return;
            var c = (Color32)air;
            for (int j = 0; j < MistCards; j++)
            {
                float a = (j == 0 ? 1f : 0.085f) * outside;
                c.a = (byte)Mathf.RoundToInt(a * 255f);
                for (int k = 0; k < 4; k++) mistColors[j * 4 + k] = c;
            }
            mistMesh.colors32 = mistColors;
        }

        // ---- leaving: the view slides back down the tunnel, away from the torches, into the dark
        float leaveStart = -1f;
        public const float LeaveSeconds = 1.6f;
        const float LeaveDistance = 14f;
        const float LeanForward = 0.2f, LeanPart = 0.18f; // a small step in first, then away

        public void StartLeaving() { if (leaveStart < 0f) leaveStart = Time.unscaledTime; }
        /// <summary>0 = not leaving, 1 = gone into the dark.</summary>
        public float LeaveProgress => leaveStart < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - leaveStart) / LeaveSeconds);

        // ---- the two places the view can be, and the way between them

        struct Pose
        {
            public Vector3 p; public float yaw, pitch;
            public Pose(float x, float y, float z, float yaw, float pitch) { p = new Vector3(x, y, z); this.yaw = yaw; this.pitch = pitch; }
        }

        static readonly Pose JunctionPose = new Pose(1f, 1.45f, Cross - 2.8f, 0f, 5f);
        // the routes from the junction: forward, round the corner, and along to the edge of the shaft
        // (left) or the head of the stairs (right)
        static readonly Pose[][] Routes =
        {
            null,
            new[]
            {
                JunctionPose,
                new Pose(1f, 1.45f, Cross - 0.7f, 0f, 3f),
                new Pose(0.85f, 1.45f, Cross + 0.8f, -55f, 4f),
                new Pose(-1f, 1.45f, Cross + 1f, -88f, 3f),
                new Pose(ShaftX + 1.7f, 1.45f, Cross + 1f, -90f, 2f),   // at the edge of the shaft, looking straight across it
            },
            new[]
            {
                JunctionPose,
                new Pose(1f, 1.45f, Cross - 0.7f, 0f, 3f),
                new Pose(1.15f, 1.45f, Cross + 0.8f, 55f, 4f),
                new Pose(2.2f, 1.45f, Cross + 1f, 88f, 7f),
                new Pose(StairTopX - 4.6f, 1.45f, Cross + 1f, 90f, 10f), // a little way before the stairs
            },
        };
        public const float MoveSeconds = 2.2f;

        // Spot 3 (settings): set off backwards, turning round on the way, then down your own tunnel, ever faster
        // at first and easing at the end, out of the cliff and a few blocks into the open.
        public const float SettingsSeconds = 5f;

        // Back from the settings: set off backwards, turning round to face the cliff on the way, into the cave's mouth and up
        // the tunnel to the junction, ending facing its wall as at the start.
        Pose ReturnPose(float t)
        {
            float run = Smoother(t);                               // setting off first...
            float turn = Smoother((t - 0.1f) / 0.32f);             // ...then turning round on the way
            float z = Mathf.Lerp(OutsideStandZ, JunctionPose.p.z, run);
            return new Pose(1f, EyeY(z), z,
                            180f + 180f * turn, Mathf.Lerp(1f, JunctionPose.pitch, run));
        }
        const float OutsideStandZ = OutZ - 6f;
        // the eye stays level all the way out (no dipping with the ground)
        static float EyeY(float z) => 1.45f;

        Pose SettingsPose(float t)
        {
            float run = Smoother(t);                               // setting off first...
            float turn = Smoother((t - 0.1f) / 0.32f);             // ...then turning round on the way
            float z = Mathf.Lerp(JunctionPose.p.z, OutsideStandZ, run);
            return new Pose(1f, EyeY(z), z,
                            Mathf.Lerp(JunctionPose.yaw, 180f, turn), Mathf.Lerp(JunctionPose.pitch, 1f, turn));
        }

        /// <summary>Where the view is resting: 0 = facing the junction wall, 1 = at the shaft (single
        /// player), 2 = at the stairs (multiplayer), 3 = outside (settings), -1 = on the way.</summary>
        public int Spot => moveStart >= 0f ? -1 : at;
        /// <summary>Where the view is resting, or on its way to.</summary>
        public int Heading => moveStart >= 0f ? (going ? routeTo : 0) : at;
        int at, routeTo;            // where it rests; the route it's on (1 or 2)
        bool going;                 // along the route away from the junction (or back)
        float moveStart = -1f;

        /// <summary>From the junction to place 1, 2 or 3.</summary>
        public void GoTo(int spot) { if (moveStart < 0f && at == 0 && spot > 0) { routeTo = spot; going = true; moveStart = Time.unscaledTime; } }
        public void GoToJunction()
        {
            if (moveStart >= 0f || at <= 0) return;
            routeTo = at; going = false; moveStart = Time.unscaledTime;
        }
        bool Returning => moveStart >= 0f && !going && routeTo == 3;

        // Where the camera is heading this frame; it eases after it (see LateUpdate), which
        // takes the edge off every move. snap = jump straight there (the first frame).
        Vector3 aimPos;
        Quaternion aimRot = Quaternion.identity;
        bool aimed;
        const float Follow = 14f;      // how tightly the camera follows (higher = closer)

        void Place(Pose p, bool snap = false)
        {
            if (cam == null) return;
            aimPos = p.p;
            aimRot = Quaternion.Euler(p.pitch, p.yaw, 0f);
            if (snap || !aimed) { curPos = aimPos; curRot = aimRot; Apply(); }
            aimed = true;
        }

        // ---- the glow of the chosen line: a faint warm light just in front of it, lighting the
        // stone (or bark) round it, gliding from line to line
        Light glowLight;
        WallText glowAt;
        int glowFrame = -1;
        float glowLevel;
        const float GlowIntensity = 0.25f, GlowRange = 1.4f, GlowOut = 0.22f;

        /// <summary>Call each frame with the chosen line (or null): it glows faintly.</summary>
        public void Glow(WallText w, float strength = 1f) { glowAt = w; glowFrame = Time.frameCount; glowStrength = Mathf.Clamp01(strength); }
        float glowStrength = 1f;

        void UpdateGlow()
        {
            bool want = glowAt != null && glowFrame >= Time.frameCount - 1 && glowAt.renderer != null && glowAt.renderer.gameObject.activeInHierarchy;
            if (glowLight == null)
            {
                if (!want) return;
                var go = new GameObject("Chosen Glow");
                go.transform.SetParent(transform, false);
                glowLight = go.AddComponent<Light>();
                glowLight.type = LightType.Point;
                glowLight.color = new Color(1f, 0.82f, 0.58f);
                glowLight.range = GlowRange;
                glowLight.intensity = 0f;
                glowLight.shadows = LightShadows.None;
                glowLight.renderMode = LightRenderMode.ForcePixel;
            }
            float dt = Time.unscaledDeltaTime;
            if (want)
            {
                var target = glowAt.renderer.bounds.center + transform.TransformDirection(glowAt.normal) * GlowOut;
                var t = glowLight.transform;
                // a jump if it's just lit (or far off); otherwise it glides across
                if (glowLevel <= 0.01f || (t.position - target).sqrMagnitude > 9f) t.position = target;
                else t.position = Vector3.Lerp(t.position, target, 1f - Mathf.Exp(-18f * dt));
            }
            glowLevel = Mathf.MoveTowards(glowLevel, want ? 1f : 0f, dt * 4f);
            float breathe = 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 2.3f);
            glowLight.intensity = GlowIntensity * glowLevel * breathe * glowStrength;
            glowLight.enabled = glowLevel > 0.001f;
        }

        void LateUpdate()
        {
            if (cam != null) UpdateGlow();
            if (cam == null || !aimed) return;
            float k = 1f - Mathf.Exp(-Follow * Time.unscaledDeltaTime);
            curPos = Vector3.Lerp(curPos, aimPos, k);
            curRot = Quaternion.Slerp(curRot, aimRot, k);
            Apply();
        }

        // Where the view is, in the tunnel's own coordinates (smoothed). The camera always sits
        // there; out past the tunnel's mouth, once the world has loaded, the whole tunnel is
        // moved down into the real world instead, onto one of the tunnels that open out of the
        // big wall - so outside you see the real land, sky and fog, and turning round you see
        // the wall and the cave mouth you came out of, just as they are in the game.
        Vector3 curPos;
        Quaternion curRot = Quaternion.identity;
        bool inWorld;          // the tunnel is down in the real world now
        bool triedWorld;       // (looked for a place this time out; no use looking every frame)
        Vector3 homePos;       // where the tunnel is built, high above everything
        readonly List<GameObject> torches = new List<GameObject>();
        GameObject fieldTorch;   // outside, standing where a tree was cleared away (only while out in the world)
        MeshRenderer tunnelRenderer, cliffRenderer, fieldRenderer;
        const float WorldSwitchZ = MouthZ - 0.5f;  // going out: a little way out of the mouth, the glare at its whitest
        const float HomeSwitchZ = MouthZ + 1.5f;   // coming back: far enough in that only the tunnel shows

        /// <summary>True while the tunnel is down in the real world (out of the cave's mouth).</summary>
        public bool InWorld => inWorld;

        void Apply()
        {
            if (curPos.z > HomeSwitchZ) { triedWorld = false; if (inWorld) SetInWorld(false); }
            if (!inWorld && !triedWorld && !Returning && curPos.z < WorldSwitchZ)
            {
                triedWorld = true;
                if (world != null && !world.IsLoading && mainCam != null) SetInWorld(true);
            }
            cam.transform.localPosition = curPos;
            cam.transform.localRotation = curRot;
        }

        // ---- out in the real world: the tunnel is one of the wall's own entrance tunnels

        // A torch stuck in the ground out in the open (a real-world spot, so it isn't moved with the
        // tunnel); shown only while you're out there.
        void PlantFieldTorch()
        {
            if (fieldTorch != null) return;
            // up on the higher blocks just to the left of the cleared spot (as you look out from the
            // tree): the first column along that stands taller than the spot itself
            int z0 = (int)OutsideStandZ - 8;
            var c = ToWorld(entranceAt, entranceTurn, new Vector3Int(-6, 0, z0));
            int y = world.SurfaceY(c.x, c.z);
            for (int x = -5; x <= -1; x++)
            {
                var o = ToWorld(entranceAt, entranceTurn, new Vector3Int(x, 0, z0));
                int oy = world.SurfaceY(o.x, o.z);
                if (oy > y && !world.IsLiquid(new Vector3Int(o.x, oy - 1, o.z))) { c = o; y = oy; break; }
            }
            var foot = new Vector3Int(c.x, y, c.z);
            if (world.IsLiquid(foot + Vector3Int.down)) return;
            if (world.HasBlock(foot)) Decorate(foot, BlockRegistry.Air);   // (no standing grass in its way)
            fieldTorch = new GameObject("Field Torch");
            fieldTorch.transform.position = new Vector3(foot.x + 0.5f, foot.y, foot.z + 0.5f);
            var flame = Forgotten.Player.TorchModel.Build(fieldTorch.transform, 1f);   // (out under the sky)
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(fieldTorch.transform, false);
            lgo.transform.localPosition = Forgotten.Player.TorchModel.LightAt;
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.range = 10f;
            l.intensity = 2.2f;
            l.shadows = LightShadows.Hard;
            l.shadowNearPlane = 0.1f;
            lgo.AddComponent<Forgotten.Player.TorchFlicker>().flame = flame;
            fieldTorch.SetActive(inWorld);
        }

        /// <summary>Out in the real world, standing by the tree (its trunk has the settings on it).</summary>
        public bool TreeReady => inWorld && hasTree;
        /// <summary>Goes up by one each time the tunnel goes down into the world (the writing is redone).</summary>
        public int TreeVersion { get; private set; }
        bool hasTree;

        // In the tunnel's coordinates: the tree you stop beside (two blocks ahead of you, a little
        // to your left), and its trunk's face towards you.
        static readonly Vector3Int TrunkCell = new Vector3Int(2, 0, (int)OutsideStandZ - 3);
        const float TrunkFaceZ = OutsideStandZ - 2f;

        // Where the tunnel goes in the world: lined up with the nearest of the tunnels that open
        // out of the big wall onto the land (its first block into the cliff is the first block of
        // this tunnel past its mouth), so you come out of the wall itself.
        bool hasEntrance;
        Vector3Int entranceAt;           // the tunnel's corner (0, 0, 0) in the world
        Quaternion entranceTurn = Quaternion.identity;
        float treeFoot;                  // the tree's foot, up from the tunnel's floor
        bool treeGrown;
        Transform viewerProxy, oldViewer;

        // Turned by the yaw (a multiple of 90), then moved by a.
        static Vector3Int ToWorld(Vector3Int a, Quaternion r, Vector3Int local) =>
            a + Vector3Int.FloorToInt(r * (local + new Vector3(0.5f, 0.5f, 0.5f)));

        void FindEntrance(Vector3 near)
        {
            hasEntrance = false;
            if (world == null || world.generator == null) return;
            if (!world.generator.NearestEntrance(near, out var outside, out var inward, out var across)) return;
            var r = Quaternion.LookRotation(inward);                     // the tunnel's +z runs into the wall
            var right = Vector3Int.RoundToInt(r * Vector3.right);
            // the tunnel's two cells across are this one and the next across; its x = 0 is
            // whichever of them comes first going along its +x
            var first = right == across ? outside : outside + across;
            // the tunnel's cell (0, 0, OutZ) is the entrance's outermost cell
            entranceAt = first - Vector3Int.FloorToInt(r * (new Vector3Int(0, 0, OutZ) + new Vector3(0.5f, 0.5f, 0.5f)));
            entranceTurn = r;
            hasEntrance = true;
            // the sun and moon cross the sky up and to the right of where you stop out there
            {
                const float az = 38f * Mathf.Deg2Rad, el = 24f * Mathf.Deg2Rad;
                Vector3 f = r * Vector3.back, side = r * Vector3.left;   // (you face the tunnel's -z; its -x is your right)
                world.sunNoonOverride = f * (Mathf.Cos(el) * Mathf.Cos(az)) + side * (Mathf.Cos(el) * Mathf.Sin(az)) + Vector3.up * Mathf.Sin(el);
            }
            // the world loads round where you'll stop out there, not round the player, while
            // the title is up (back to the player when the game starts)
            var proxy = new GameObject("Menu Viewer");
            viewerProxy = proxy.transform;
            viewerProxy.position = entranceAt + r * new Vector3(1f, 1.45f, OutsideStandZ);
            oldViewer = world.viewer;
            world.viewer = viewerProxy;
        }

        // ---- warming up: the first look at the real world used to stutter (its meshes, shaders,
        // shadows and post effects all being set up at once). Once the land out there has
        // loaded and the tree has grown, a hidden camera looks at it for a few frames, so that
        // work is done while you're still on the title.
        float warmAt = -1f;
        int warmFrames;
        Camera warmCam;
        RenderTexture warmTexture;

        void WarmUp()
        {
            if (warmAt < 0f || Time.unscaledTime < warmAt || mainCam == null) return;
            if (warmCam == null)
            {
                if (warmFrames > 0) return;   // (done)
                var go = new GameObject("Menu Warm-Up Camera");
                warmCam = go.AddComponent<Camera>();
                warmTexture = new RenderTexture(320, 180, 24) { name = "Menu Warm-Up" };
                warmCam.targetTexture = warmTexture;
                warmCam.cullingMask = mainMask;
                warmCam.clearFlags = mainClear;
                warmCam.backgroundColor = mainBackground;
                warmCam.farClipPlane = mainCam.farClipPlane;
                warmCam.nearClipPlane = mainCam.nearClipPlane;
                warmCam.fieldOfView = MenuFov;
                warmCam.depth = cam.depth - 1f;
                go.transform.SetPositionAndRotation(entranceAt + entranceTurn * new Vector3(1f, 1.45f, OutsideStandZ),
                                                    entranceTurn * Quaternion.Euler(1f, 180f, 0f));
                var src = mainCam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                var dst = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (src != null) { dst.renderPostProcessing = src.renderPostProcessing; dst.antialiasing = src.antialiasing; }
                // and the letters the tree's writing needs, put in the font's texture now
                if (font == null) font = ForgottenScript.MenuFont;
                font.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789:.x\u00B0 " + ForgottenScript.AllSigns, TextSize);
            }
            if (++warmFrames >= 4) EndWarmUp();
        }

        void EndWarmUp()
        {
            if (warmCam != null) Destroy(warmCam.gameObject);
            if (warmTexture != null) { warmTexture.Release(); Destroy(warmTexture); }
            warmCam = null; warmTexture = null;
        }

        // A tree like the game's pines, real blocks in the world, beside where you stop. Grown
        // once the land round there has loaded.
        void GrowTree()
        {
            treeGrown = true;
            var reg = world.registry;
            var logType = reg.blocks.Find(b => b != null && b.id == "log");
            var leafType = reg.blocks.Find(b => b != null && b.id == "leaves");
            if (logType == null) return;
            ushort log = reg.IdOf(logType), leaf = leafType != null ? reg.IdOf(leafType) : (ushort)0;
            var col = ToWorld(entranceAt, entranceTurn, TrunkCell);
            int foot = world.SurfaceY(col.x, col.z);
            treeFoot = foot - entranceAt.y;
            const int trunk = 8, bare = 3;
            int topLog = foot + trunk - 1;
            int[] rings = { 0, 1, 1, 2, 1, 2 };
            for (int y = foot; y <= topLog + 1; y++)
            for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
            {
                var c = new Vector3Int(col.x + dx, y, col.z + dz);
                if (dx == 0 && dz == 0 && y <= topLog) { Decorate(c, log); continue; }
                if (leaf == 0 || y < foot + bare) continue;
                int depth = topLog + 1 - y, rr = depth < rings.Length ? rings[depth] : 2;
                int ax = Mathf.Abs(dx), az = Mathf.Abs(dz);
                if (Mathf.Max(ax, az) > rr || (rr <= 1 ? ax + az > rr : ax + az > rr + 1)) continue;
                if (rr >= 2 && ax + az >= rr && ((dx * 7 + dz * 13 + y * 5) & 3) == 0) continue; // a ragged edge
                if (!world.HasBlock(c) || world.CanReplace(c)) Decorate(c, leaf);
            }
            hasTree = true;

            // clear any trees standing ahead and to your right (they crowd the view)
            for (int z = (int)OutsideStandZ - 18; z <= (int)OutsideStandZ - 2; z++)
            for (int x = -12; x <= -3; x++)   // (not so near that its leaves would take the tree's)
            {
                var spot = ToWorld(entranceAt, entranceTurn, new Vector3Int(x, 0, z));
                for (int y = entranceAt.y - 4; y <= entranceAt.y + 6; y++)
                {
                    var c = new Vector3Int(spot.x, y, spot.z);
                    if (world.GetBlockId(c) != log || world.GetBlockId(c + Vector3Int.down) == log) continue;
                    // the foot of a trunk: take the trunk, and the leaves round its top
                    int top = y;
                    while (world.GetBlockId(new Vector3Int(c.x, top + 1, c.z)) == log) top++;
                    for (int ty = y; ty <= top; ty++) Decorate(new Vector3Int(c.x, ty, c.z), BlockRegistry.Air);
                    if (leaf != 0)
                        for (int ly = y + 1; ly <= top + 2; ly++)
                        for (int lx = -3; lx <= 3; lx++)
                        for (int lz = -3; lz <= 3; lz++)
                        {
                            var l = new Vector3Int(c.x + lx, ly, c.z + lz);
                            if (world.GetBlockId(l) == leaf) Decorate(l, BlockRegistry.Air);
                        }
                    break;
                }
            }

            // a torch standing on the ground ahead and to your right, where a tree was cleared away
            PlantFieldTorch();

            // and tall grass on the ground to your right, as there is round the tree
            var tallType = reg.blocks.Find(b => b != null && b.id == "tall_grass");
            if (tallType == null) return;
            ushort tall = reg.IdOf(tallType);
            for (int z = (int)OutsideStandZ - 6; z <= (int)OutsideStandZ + 4; z++)
            for (int x = -5; x <= -1; x++)
            {
                if (Mathf.Abs((x * 73856093) ^ (z * 19349663)) % 5 > 2) continue;      // (patchy: about half)
                var c = ToWorld(entranceAt, entranceTurn, new Vector3Int(x, 0, z));
                var top = new Vector3Int(c.x, world.SurfaceY(c.x, c.z), c.z);
                if (world.HasBlock(top) || !world.IsSolid(top + Vector3Int.down)) continue;
                if (world.IsLiquid(top + Vector3Int.down)) continue;
                Decorate(top, tall);
            }
        }

        // Moves the tunnel down onto the wall's entrance, and settles the ground and the tree.
        bool FindPlace()
        {
            if (!hasEntrance || world == null || world.IsLoading) return false;
            if (!treeGrown) GrowTree();
            transform.SetPositionAndRotation(entranceAt, entranceTurn);
            TreeVersion++;
            return true;
        }

        /// <summary>Writes a line on the tree's trunk, up from its foot by the given height.</summary>
        public WallText WriteOnTree(string text, float up, float height) =>
            Write(text, new Vector3(TrunkCell.x + 0.5f, treeFoot + up, TrunkFaceZ), Vector3.forward, height, TextAnchor.MiddleCenter);

        /// <summary>A slide bar on the tree's trunk: a dark groove with a pale fill, filling from
        /// the left (as you look at it).</summary>
        public class WallBar
        {
            public GameObject root;
            public Transform fill;
            public Material backMat, fillMat;
            public float width;
            Vector3 start, end;      // its two ends, left and right as you look (the tunnel's coordinates)

            public static WallBar Make(Transform parent, Vector3 centre, float width, float height, Shader unlit, List<Material> made)
            {
                var b = new WallBar { width = width };
                b.root = new GameObject("Wall Bar");
                b.root.transform.SetParent(parent, false);
                // you look along -z at it, so its left end (as you see it) is towards +x
                b.start = centre + Vector3.right * width * 0.5f;
                b.end = centre - Vector3.right * width * 0.5f;
                b.backMat = new Material(unlit) { name = "Bar Groove" };
                b.fillMat = new Material(unlit) { name = "Bar Fill" };
                made.Add(b.backMat); made.Add(b.fillMat);
                Quad(b.root.transform, centre + Vector3.forward * 0.012f, new Vector3(width, height, 1f), b.backMat);
                b.fill = Quad(b.root.transform, centre + Vector3.forward * 0.016f, new Vector3(width, height * 0.7f, 1f), b.fillMat).transform;
                return b;
            }

            static GameObject Quad(Transform parent, Vector3 pos, Vector3 scale, Material m)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(q.GetComponent<Collider>());
                q.transform.SetParent(parent, false);
                q.transform.localPosition = pos;
                q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // (facing +z, towards you)
                q.transform.localScale = scale;
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                return q;
            }

            public bool Visible { set { if (root.activeSelf != value) root.SetActive(value); } }

            public void Set(float f, Color groove, Color fillColour)
            {
                f = Mathf.Clamp01(f);
                backMat.SetColor("_BaseColor", groove);
                fillMat.SetColor("_BaseColor", fillColour);
                var s = fill.localScale; s.x = Mathf.Max(0.0001f, width * f); fill.localScale = s;
                var p = Vector3.Lerp(start, end, f * 0.5f); p.z = fill.localPosition.z; fill.localPosition = p;
            }

            /// <summary>Where along the bar (0 = left, 1 = right) a screen point is; false if it's not near the bar.</summary>
            public bool Hit(Camera cam, Vector2 screen, out float f)
            {
                f = 0f;
                if (cam == null || !root.activeInHierarchy) return false;
                // (its ends are where it was put; the whole bar may have been moved since)
                var a = cam.WorldToScreenPoint(root.transform.TransformPoint(start));
                var b = cam.WorldToScreenPoint(root.transform.TransformPoint(end));
                if (a.z <= 0f || b.z <= 0f) return false;
                f = Mathf.InverseLerp(a.x, b.x, screen.x);
                float y = Mathf.Lerp(a.y, b.y, f);
                return screen.x >= Mathf.Min(a.x, b.x) - 8f && screen.x <= Mathf.Max(a.x, b.x) + 8f && Mathf.Abs(screen.y - y) < 12f;
            }
        }

        /// <summary>Writes a line on the trunk's side to your right (as you look at it), up from its foot.</summary>
        public WallText WriteOnTreeSide(string text, float up, float height) =>
            Write(text, new Vector3(TrunkCell.x, treeFoot + up, TrunkCell.z + 0.5f), Vector3.left, height, TextAnchor.MiddleCenter);

        /// <summary>Puts a slide bar on the tree's trunk, up from its foot by the given height.</summary>
        public WallBar BarOnTree(float up, float width, float height)
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return null;
            return WallBar.Make(transform, new Vector3(TrunkCell.x + 0.5f, treeFoot + up, TrunkFaceZ), width, height, unlit, made);
        }


        void SetInWorld(bool on)
        {
            if (on && !FindPlace()) return;   // not loaded yet: stay up here, with the field below the cliff
            inWorld = on;
            if (on)
            {
                cam.cullingMask = mainMask;
                cam.clearFlags = mainClear;
                cam.backgroundColor = mainBackground;
                cam.farClipPlane = mainCam.farClipPlane;
                cam.nearClipPlane = mainCam.nearClipPlane;
            }
            else
            {
                transform.SetPositionAndRotation(homePos, Quaternion.identity);
                cam.cullingMask = ~0;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.farClipPlane = 80f;
                cam.nearClipPlane = 0.05f;
            }
            if (mistObject != null) mistObject.SetActive(false);
            // down there the wall's own tunnel, cliff and land are real: none of this one's rock
            // shows (or shades anything), nor its torches deep in, nor the light at its mouth
            if (tunnelRenderer != null) tunnelRenderer.enabled = !on;
            if (cliffRenderer != null) cliffRenderer.enabled = !on;
            if (fieldRenderer != null) fieldRenderer.enabled = !on;
            if (mouthLight != null) mouthLight.enabled = !on;
            if (mouthGlow != null && on) mouthGlow.gameObject.SetActive(false);
            foreach (var t in torches) if (t != null) t.SetActive(!on);
            if (fieldTorch != null) fieldTorch.SetActive(on);
            CopyLook(on);
        }

        // the game's own camera look (post effects, anti-aliasing) while out in the world
        bool savedLook, lookPost;
        UnityEngine.Rendering.Universal.AntialiasingMode lookAA;
        void CopyLook(bool on)
        {
            var dst = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            var src = mainCam != null ? mainCam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() : null;
            if (dst == null || src == null) return;
            if (on)
            {
                if (!savedLook) { savedLook = true; lookPost = dst.renderPostProcessing; lookAA = dst.antialiasing; }
                dst.renderPostProcessing = src.renderPostProcessing;
                dst.antialiasing = src.antialiasing;
            }
            else if (savedLook) { dst.renderPostProcessing = lookPost; dst.antialiasing = lookAA; }
        }

        // An even-speed version of a route: the curve through its points sampled finely, with
        // the distance along it, so a move goes the same speed through tight bends and long
        // straights alike.
        sealed class Path
        {
            public Pose[] at; public float[] dist; public float length;
            public Pose Sample(float s)
            {
                float want = Mathf.Clamp01(s) * length;
                int lo = 0, hi = dist.Length - 1;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (dist[mid] <= want) lo = mid; else hi = mid; }
                float span = dist[hi] - dist[lo];
                float u = span > 1e-5f ? (want - dist[lo]) / span : 0f;
                Pose a = at[lo], b = at[hi];
                return new Pose(Mathf.Lerp(a.p.x, b.p.x, u), Mathf.Lerp(a.p.y, b.p.y, u), Mathf.Lerp(a.p.z, b.p.z, u),
                                Mathf.Lerp(a.yaw, b.yaw, u), Mathf.Lerp(a.pitch, b.pitch, u));
            }
        }

        static Path MakePath(Pose[] route)
        {
            const int samples = 800;
            var p = new Path { at = new Pose[samples + 1], dist = new float[samples + 1] };
            for (int i = 0; i <= samples; i++)
            {
                p.at[i] = Along(route, i / (float)samples);
                p.dist[i] = i == 0 ? 0f : p.dist[i - 1] + Vector3.Distance(p.at[i - 1].p, p.at[i].p)
                                          + 0.01f * Mathf.Abs(p.at[i].yaw - p.at[i - 1].yaw); // (turning on the spot counts a little too)
            }
            p.length = p.dist[samples];
            return p;
        }

        static Path[] routePaths;
        static Path beginPath;
        static Path RoutePath(int i) { if (routePaths == null) routePaths = new Path[Routes.Length]; return routePaths[i] ??= MakePath(Routes[i]); }
        static Path BeginPath => beginPath ??= MakePath(BeginRoute);

        // Eases in and out with no jolt at either end (smoother than smoothstep).
        static float Smoother(float t) { t = Mathf.Clamp01(t); return t * t * t * (t * (t * 6f - 15f) + 10f); }

        // Smoothly along the route (a Catmull-Rom curve through its points), s = 0..1.
        static Pose Along(Pose[] route, float s)
        {
            int n = route.Length - 1;
            float f = Mathf.Clamp01(s) * n;
            int i = Mathf.Min((int)f, n - 1);
            float u = f - i;
            Pose a = route[Mathf.Max(i - 1, 0)], b = route[i], c = route[i + 1], d = route[Mathf.Min(i + 2, n)];
            Vector3 CR(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3) =>
                0.5f * (2f * p1 + (p2 - p0) * u + (2f * p0 - 5f * p1 + 4f * p2 - p3) * u * u + (3f * p1 - p0 - 3f * p2 + p3) * u * u * u);
            var pos = CR(a.p, b.p, c.p, d.p);
            var ang = CR(new Vector3(a.yaw, a.pitch), new Vector3(b.yaw, b.pitch), new Vector3(c.yaw, c.pitch), new Vector3(d.yaw, d.pitch));
            return new Pose(pos.x, pos.y, pos.z, ang.x, ang.y);
        }

        // ---- beginning: from the edge of the shaft, across to the crossing tunnel on the left and
        // down it, towards a white light at its end (then the game starts)
        // Straight on out over the hole, then a short, smooth quarter turn (a quarter circle, the
        // view always facing the way it's going) into the tunnel's mouth, then straight down the
        // tunnel, ever faster.
        static readonly Pose[] BeginRoute = BuildBeginRoute();

        static Pose[] BuildBeginRoute()
        {
            var route = new List<Pose>();
            float sz = Cross + 1f;                               // the middle of the side tunnel
            float ex = CrossShaftX + 1f;                         // the middle of the tunnel it turns into
            // first straight on, out over the hole, then a short, tight turn
            route.Add(new Pose(ShaftX + 1.7f, 1.45f, sz, -90f, 2f));   // where the view stands
            float sx = ShaftX + 0.5f;                            // where the turn starts (just at the edge of the hole)
            float r = sx - ex;                                   // the turn's radius: it ends lined up with the tunnel
            float cx = sx, cz = sz - r;                          // the turn's centre (to the left)
            const int steps = 9;
            // the straight bit before the turn, in steps like the turn's
            float sx0 = ShaftX + 1.7f, step0 = r * Mathf.PI * 0.5f / steps;
            int lead = Mathf.Max(1, Mathf.CeilToInt((sx0 - sx) / step0));
            for (int i = 1; i < lead; i++)
                route.Add(new Pose(Mathf.Lerp(sx0, sx, i / (float)lead), 1.45f, sz, -90f, Mathf.Lerp(2f, 1f, i / (float)lead)));
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)steps * 90f;                // 0 = facing -x, 90 = facing -z
                float rad = a * Mathf.Deg2Rad;
                float pitch = Mathf.Lerp(1f, 0f, i / (float)steps);
                route.Add(new Pose(cx - r * Mathf.Sin(rad), 1.45f, cz + r * Mathf.Cos(rad), -90f - a, pitch));
            }
            // then straight down the tunnel to just short of the light, in steps about as long as
            // the turn's (one long step after short ones would make the curve kink as it joins)
            float step = r * Mathf.PI * 0.5f / steps, endZ = TunnelEndZ + 1.4f;
            int count = Mathf.Max(1, Mathf.CeilToInt((cz - endZ) / step));
            for (int i = 1; i <= count; i++)
                route.Add(new Pose(ex, 1.45f, Mathf.Lerp(cz, endZ, i / (float)count), -180f, 0f));
            return route.ToArray();
        }
        // ---- what the backdrop changes in the world (its pine, the trees felled round it, the grass,
        // the field torch's spot): each cell as it was first, so it can all be put back - the world
        // you go on to play in is the one the seed grows, not with the title's scenery saved into it
        readonly List<KeyValuePair<Vector3Int, ushort>> decorated = new List<KeyValuePair<Vector3Int, ushort>>();
        readonly HashSet<Vector3Int> decoratedCells = new HashSet<Vector3Int>();

        void Decorate(Vector3Int c, ushort id)
        {
            if (decoratedCells.Add(c)) decorated.Add(new KeyValuePair<Vector3Int, ushort>(c, world.GetBlockId(c)));
            world.SetBlockSoon(c, id);
        }

        /// <summary>Puts back everything the backdrop changed in the world, and forgets the changes
        /// (so they aren't kept with a new world, or sent to anyone joining it).</summary>
        public void Undecorate()
        {
            if (world == null) return;
            for (int i = decorated.Count - 1; i >= 0; i--)
            {
                var kv = decorated[i];
                if (world.GetBlockId(kv.Key) != kv.Value) world.SetBlockSoon(kv.Key, kv.Value);
            }
            decorated.Clear();
            decoratedCells.Clear();
            world.ForgetEdits();   // (the title's world has no changes of anyone's: all of them were the backdrop's, or followed from them)
        }

        public const float BeginSeconds = 4.2f;
        float beginStart = -1f;
        Light endLight;

        /// <summary>0 = not begun, 1 = arrived at the light.</summary>
        public float BeginProgress => beginStart < 0f ? 0f : Mathf.Clamp01((Time.unscaledTime - beginStart) / BeginSeconds);

        public void StartBegin()
        {
            if (beginStart >= 0f || moveStart >= 0f || at != 1) return;
            beginStart = Time.unscaledTime;
            // the light at the end of the tunnel: a white glow on its end wall, and the light it throws
            float endZ = TunnelEndZ;                        // the tunnel's last cell (its end wall is just past it)
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(glow.GetComponent<Collider>());
            glow.name = "The Light";
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(CrossShaftX + 1f, 1f, endZ + 0.01f);
            glow.transform.localRotation = Quaternion.Euler(0f, 180f, 0f); // facing back up the tunnel
            glow.transform.localScale = new Vector3(2f, 2f, 1f);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                var m = new Material(unlit) { name = "The Light" };
                m.SetColor("_BaseColor", Color.white);
                made.Add(m);
                glow.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            glow.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var lgo = new GameObject("Light At The End");
            lgo.transform.SetParent(transform, false);
            lgo.transform.localPosition = new Vector3(CrossShaftX + 1f, 1f, endZ + 0.8f);
            endLight = lgo.AddComponent<Light>();
            endLight.type = LightType.Point;
            endLight.color = new Color(1f, 0.98f, 0.94f);
            endLight.range = 14f;
            endLight.intensity = 0.5f;
            endLight.shadows = LightShadows.None;
        }

        void Update()
        {
            if (cam == null) return;
            if (hasEntrance && !treeGrown && world != null && !world.IsLoading) { GrowTree(); warmAt = Time.unscaledTime + 1f; }
            WarmUp();
            UpdateOutside();
            // the font's letters live in a texture Unity rebuilds when new ones are needed
            // writing still turning back into letters
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var w = texts[i];
                if (w.mesh == null) { texts.RemoveAt(i); continue; }
                if (w.Changing && w.renderer.gameObject.activeInHierarchy) w.Refresh();
            }
            if (textMat != null && font != null && textMat.mainTexture != font.material.mainTexture)
                textMat.mainTexture = font.material.mainTexture;
            if (beginStart >= 0f)
            {
                float bt = BeginProgress;
                // from a standstill, speeding up all the way (no slowing at the end)
                float be = Mathf.Pow(bt, 2.2f);
                Place(BeginPath.Sample(be));
                if (endLight != null) endLight.intensity = Mathf.Lerp(0.5f, 6f, bt * bt); // brighter as you near it
                return;
            }
            if (moveStart >= 0f)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - moveStart) / (routeTo == 3 ? SettingsSeconds : MoveSeconds));
                if (routeTo == 3) Place(going ? SettingsPose(t) : ReturnPose(t));
                else { float e = Smoother(t); Place(RoutePath(routeTo).Sample(going ? e : 1f - e)); }
                if (t >= 1f) { moveStart = -1f; at = going ? routeTo : 0; }
                return;
            }
            if (leaveStart < 0f) return;
            float lt = LeaveProgress;
            float z;
            if (lt < LeanPart)
                z = LeanForward * Smoother(lt / LeanPart);                                       // lean in towards the wall...
            else
                z = Mathf.Lerp(LeanForward, -LeaveDistance, Smoother((lt - LeanPart) / (1f - LeanPart))); // ...then pulled back into the dark
            Place(new Pose(camBase.x, camBase.y, camBase.z + z, JunctionPose.yaw, JunctionPose.pitch));
        }
        public Camera Cam => cam;
        const float MenuFov = 70f;

        // the faces of the walls, in the tunnel's own coordinates (see Open)
        public const float LeftWallX = 0f, RightWallX = 2f, FarWallZ = Cross + 2;
        public const float NearZ = Cross - 1.7f, JunctionZ = Cross;
        // the side tunnel's two walls (z), and the shaft's walls: its two sides (z) and far wall (x)
        public const float SideNearWallZ = Cross, SideFarWallZ = Cross + 2;
        public const float ShaftLeftWallZ = ShaftZ, ShaftRightWallZ = ShaftZ + 5, ShaftFarWallX = ShaftX - 4;

        /// <summary>A line of text lying flat on a wall, as if written there.</summary>
        public class WallText
        {
            public TextMesh mesh;
            public Vector3 normal;       // the way the wall it's on faces (the tunnel's coordinates)
            public MeshRenderer renderer;

            // Scripted: the writing shows in the Forgotten script first, turning back into letters
            // (see ForgottenScript); otherwise it shows just as written
            public bool Scripted;
            string raw = "";
            float shownAt;
            bool held;
            public string Text { set { raw = value ?? ""; Refresh(); } }
            public Color Color { set => mesh.color = value; }
            public bool Visible
            {
                set
                {
                    if (renderer.gameObject.activeSelf == value) return;
                    renderer.gameObject.SetActive(value);
                    if (value && !held) Decode();   // (back in view: read it again)
                }
            }
            /// <summary>Shows it all in signs until Decode (e.g. while the view travels to it).</summary>
            public void Hold() { held = true; Refresh(); }
            /// <summary>From now, it turns back into letters.</summary>
            public void Decode() { held = false; shownAt = Time.unscaledTime; Refresh(); }
            /// <summary>Reads it again from the signs, unless it's being held in signs.</summary>
            public void Again() { if (!held) Decode(); }
            public bool Changing => Scripted && (held || Time.unscaledTime - shownAt < ForgottenScript.Seconds + 0.05f);
            /// <summary>Lays the letters out again (after the font's texture has been rebuilt).</summary>
            public void Relay() { var t = mesh.text; mesh.text = ""; mesh.text = t; }
            public void Refresh()
            {
                string s = !Scripted ? raw : ForgottenScript.Show(raw, held ? -1f : Time.unscaledTime - shownAt);
                if (mesh.text != s) mesh.text = s;
            }

            /// <summary>Is this screen point (pixels, from the bottom left) over the text?</summary>
            public bool Hit(Camera cam, Vector2 screen)
            {
                if (cam == null || !renderer.gameObject.activeInHierarchy) return false;
                var b = renderer.bounds;
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                for (int i = 0; i < 8; i++)
                {
                    var c = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    var p = cam.WorldToScreenPoint(c);
                    if (p.z <= 0f) return false;
                    x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); y0 = Mathf.Min(y0, p.y); y1 = Mathf.Max(y1, p.y);
                }
                const float pad = 6f;
                return screen.x >= x0 - pad && screen.x <= x1 + pad && screen.y >= y0 - pad && screen.y <= y1 + pad;
            }
        }

        static Font font;
        const int TextSize = 64;
        readonly List<WallText> texts = new List<WallText>();
        /// <summary>All the scripted writing in view turns back from the signs again, from now (the start-up screen lifting, 2026-11-29).</summary>
        public void ReadAgain()
        {
            foreach (var w in texts) if (w != null && w.Scripted && w.renderer != null && w.renderer.gameObject.activeInHierarchy) w.Again();
        }

        // When the font's texture is rebuilt (new letters or signs needed), every line on the
        // walls is laid out again at once, so none shows scrambled letters for a frame.
        void OnEnable() => Font.textureRebuilt += FontRebuilt;
        void OnDisable() => Font.textureRebuilt -= FontRebuilt;
        bool relaying;
        void FontRebuilt(Font f)
        {
            if (f != font || relaying) return;
            if (textMat != null) textMat.mainTexture = f.material.mainTexture;
            relaying = true;   // (laying out again could itself ask for a rebuild)
            try { foreach (var w in texts) if (w.mesh != null) w.Relay(); }
            finally { relaying = false; }
        }
        Material textMat; // the wall text's material: the font's letters, hidden behind the rock

        // The material for writing on the walls: the font's letters drawn with a shader that
        // respects what's in front of them (Unity's own text shader draws on top of everything).
        Material TextMaterial()
        {
            if (textMat != null) return textMat;
            var shader = Shader.Find("Forgotten/Wall Text");
            if (shader == null || font == null) return font != null ? font.material : null;
            textMat = new Material(shader) { name = "Wall Text", mainTexture = font.material.mainTexture };
            made.Add(textMat);
            return textMat;
        }

        /// <summary>
        /// Writes a line of text on a wall. position: where the line starts (or its middle,
        /// for a centred anchor), on the wall's face, in the tunnel's coordinates. wallNormal:
        /// the way the wall faces (out into the tunnel). height: of a line, in blocks.
        /// </summary>
        /// <summary>A thin solid line on the stone where a piece of wall writing is, centred on it, shown and hidden with it (it's the
        /// writing's child). For the lines between the saved worlds (2026-11-10 03:49).</summary>
        public void SolidLine(WallText t, float width, float thickness, Color c)
        {
            if (t == null || t.renderer == null) return;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null) return;
            var m = new Material(unlit) { name = "Wall Line" };
            // see-through, so it reads as cut into the stone rather than painted over it
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", c);
            made.Add(m);
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.Destroy(q.GetComponent<Collider>());
            q.name = "Wall Line";
            q.transform.SetParent(t.renderer.transform, false);
            q.transform.localPosition = new Vector3(0f, 0f, -0.002f);   // (a hair out from the writing, towards you)
            q.transform.localRotation = Quaternion.identity;            // (a quad faces -z, as the writing does)
            q.transform.localScale = new Vector3(width, thickness, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public WallText Write(string text, Vector3 position, Vector3 wallNormal, float height, TextAnchor anchor, Vector3? textUp = null)
        {
            if (font == null) font = ForgottenScript.MenuFont;
            var go = new GameObject("Wall Text");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = position + wallNormal * 0.01f;          // just off the stone
            // readable from the tunnel; on the floor, the tops of the letters point away from you
            go.transform.localRotation = Quaternion.LookRotation(-wallNormal, textUp ?? Vector3.up);
            var tm = go.AddComponent<TextMesh>();
            tm.font = font;
            // the glyphs drawn at about the size they'll be on screen (much bigger and they're
            // shrunk on screen, which looks grainy; much smaller and they're blown up, which looks soft)
            tm.fontSize = TextSize;   // (one size for all, so the font's texture isn't rebuilt over and over)
            tm.characterSize = height * 10f / tm.fontSize;      // (a line is about fontSize * characterSize / 10 tall)
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleCenter || anchor == TextAnchor.UpperCenter || anchor == TextAnchor.LowerCenter
                ? TextAlignment.Center : TextAlignment.Left;
            var r = go.GetComponent<MeshRenderer>();
            var mat = TextMaterial();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var w = new WallText { mesh = tm, renderer = r, normal = wallNormal };
            w.Decode();
            w.Text = text;
            texts.Add(w);
            return w;
        }

    }
}
