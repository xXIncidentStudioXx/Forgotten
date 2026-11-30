using System.Collections.Generic;
using UnityEngine;
using Forgotten.Blocks;

namespace Forgotten
{
    /// <summary>
    /// The screen the game opens on (2026-11-29 23:45, user: "lets do a loading screen in to the game at start to give it some time to
    /// load"; 23:50: "lets make it last 30 seconds and have the background be a torch illuminating a cave", 23:51: "it should look like it
    /// from in game").
    /// You stand in a cave made of the game's own stone, as it looks in the game: a winding tunnel carved the way the world's caves are
    /// (spheres along a wandering path, flat-floored), lit only by the game's own torches on its walls, flickering. Over it, the game's
    /// name comes out of the Forgotten script, and a line of writing under it. Behind it the title's tunnel is built, the world under it
    /// starts and the shaders are warmed. It stays at least MinimumSeconds (30), and until the title's backdrop is up, then goes dark and
    /// lifts off the title; the title's writing then reads from the signs as if fresh (MainMenu.StartupLifted).
    /// Every time the game is started (every press of Play in the editor); not on coming back to the title from a world.
    /// </summary>
    public class StartupScreen : MonoBehaviour
    {
        /// <summary>True while it hides the screen (the menu takes no clicks then).</summary>
        public static bool Covering { get; private set; }

        const float MinimumSeconds = 30f, MostSeconds = 60f;
        const float DarkSeconds = 0.9f, LiftSeconds = 1.4f;   // (the cave goes dark, then the black lifts off the title)
        // Where the cave is made: deep down and far off to the side (2026-11-29 23:56, user: "white tin over the whole thing looks wierd").
        // It was 3100 up, where the blocks' shader lays its pale surface mist over everything (the mist only thins away below the ground,
        // _MistDarken). Down here it's as in a real cave: no mist, no sky. Far to the side, so the fog wall's rings round you never come
        // into its view.
        // (2026-11-30 00:00, user: "the torches on walls make a wierd graphics glitch": 20000 out, the numbers for positions lose too much
        //  of their fineness, and the torches' shadows and their own-light test shimmer and tear. Brought in to 600 - still well clear of
        //  the fog wall's rings round you (48 out) - and up to -1400, just under the world's floor.)
        static readonly Vector3 CavePlace = new Vector3(600f, -1400f, 600f);
        // Every time the game starts now, in the editor too (2026-11-29 23:55, user: "lets make it do it every time so we can debug it"):
        // it was kept to once by a static flag, and with Unity's play mode set to skip reloading scripts, statics live on from one play to
        // the next, so it only ever showed the first time. Statics are cleared first thing each play.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Covering = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<StartupScreen>() != null) return;
            var go = new GameObject("Startup Screen");
            DontDestroyOnLoad(go);
            go.AddComponent<StartupScreen>();
            Covering = true;
        }

        float startedAt = -1f, readyAt = -1f, endAt = -1f;
        int framesSinceBackdrop, frames;
        bool warmed, caveTried;
        Texture2D white;
        GUIStyle title, line;
        GameObject cave;
        Camera cam;
        Vector3 camHome;
        Quaternion camLook;
        readonly List<Object> made = new List<Object>();

        static readonly string[] Lines =
        {
            "something stirs beneath the stone",
            "the dark remembers you",
            "it has been waiting",
            "the torches are being lit",
        };
        string say;

        void Awake()
        {
            white = Texture2D.whiteTexture;
            say = Lines[Random.Range(0, Lines.Length)];
        }

        void Update()
        {
            if (startedAt < 0f) startedAt = Time.unscaledTime;
            frames++;
            if (!caveTried && frames >= 2 && BlockWorld.Instance != null) { caveTried = true; BuildCave(BlockWorld.Instance); }
            // the shaders warmed once, a few frames in, behind the cave's first black frames
            if (!warmed && frames == 4) { warmed = true; Shader.WarmupAllShaders(); }

            // the view drifts a little, as if you breathed
            if (cam != null)
            {
                float t = Time.unscaledTime;
                cam.transform.localPosition = camHome + new Vector3(Mathf.Sin(t * 0.21f) * 0.06f, Mathf.Sin(t * 0.37f) * 0.03f, 0f);
                cam.transform.localRotation = camLook * Quaternion.Euler(Mathf.Sin(t * 0.17f) * 0.8f, Mathf.Sin(t * 0.13f) * 1.6f, 0f);
            }

            float age = Time.unscaledTime - startedAt;
            if (endAt < 0f)
            {
                if (FindAnyObjectByType<MenuBackdrop>() != null) framesSinceBackdrop++;
                bool ready = warmed && framesSinceBackdrop > 30;
                if (ready && readyAt < 0f) readyAt = Time.unscaledTime;
                if ((ready && age >= MinimumSeconds) || age >= MostSeconds) endAt = Time.unscaledTime;
            }
            else
            {
                float e = Time.unscaledTime - endAt;
                if (e >= DarkSeconds && cave != null) ClearCave();   // (all black now: the cave goes, the title is under the black)
                if (Covering && e >= DarkSeconds + LiftSeconds * 0.35f) { Covering = false; MainMenu.StartupLifted(); }
                if (e >= DarkSeconds + LiftSeconds) Destroy(gameObject);
            }
        }

        void OnDestroy() { Covering = false; ClearCave(); }

        void ClearCave()
        {
            if (cave != null) Destroy(cave);
            cave = null; cam = null;
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear();
        }

        // ------------------------------------------------------------------ the cave

        const int NX = 44, NY = 22, NZ = 52;
        bool[,,] open;

        bool Open(int x, int y, int z) => x < 0 || y < 0 || z < 0 || x >= NX || y >= NY || z >= NZ ? false : open[x, y, z];

        // Carves a tunnel the way the world's caves are carved (Beta's: a sphere at each step of a wandering walk, flat floors), and a
        // short branch off it, into a block of solid stone.
        void Carve(System.Random rng, Vector3 p, float yaw, float pitch, int steps, float width, List<Vector3> path)
        {
            for (int s = 0; s < steps; s++)
            {
                float r = 1.5f + Mathf.Sin(Mathf.PI * s / steps) * width;
                yaw += ((float)rng.NextDouble() - 0.5f) * 0.35f;
                pitch = Mathf.Clamp(pitch * 0.7f + ((float)rng.NextDouble() - 0.5f) * 0.18f, -0.25f, 0.25f);
                p += new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                p.x = Mathf.Clamp(p.x, r + 2f, NX - r - 3f); p.y = Mathf.Clamp(p.y, r + 2f, NY - r - 3f); p.z = Mathf.Clamp(p.z, 2f, NZ - 3f);
                path?.Add(p);
                int x0 = Mathf.FloorToInt(p.x - r), x1 = Mathf.CeilToInt(p.x + r), y0 = Mathf.FloorToInt(p.y - r * 0.7f), y1 = Mathf.CeilToInt(p.y + r);
                int z0 = Mathf.FloorToInt(p.z - r), z1 = Mathf.CeilToInt(p.z + r);
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                        for (int x = x0; x <= x1; x++)
                        {
                            if (x < 1 || y < 1 || z < 1 || x >= NX - 1 || y >= NY - 1 || z >= NZ - 1) continue;
                            float dx = (x + 0.5f - p.x) / r, dy = (y + 0.5f - p.y) / r, dz = (z + 0.5f - p.z) / r;
                            if (dy < -0.7f) continue;   // (the flat floor)
                            if (dx * dx + dy * dy + dz * dz < 1f) open[x, y, z] = true;
                        }
            }
        }

        void BuildCave(BlockWorld world)
        {
            var reg = world.registry;
            if (reg == null) return;
            BlockType Find(string id) => reg.blocks.Find(b => b != null && b.id == id);
            var stoneType = Find("stone") ?? Find("unbreakable_stone");
            if (stoneType == null) return;
            ushort stone = reg.IdOf(stoneType);
            var gravelType = Find("gravel") ?? Find("dirt");
            ushort gravel = gravelType != null ? reg.IdOf(gravelType) : stone;

            var rng = new System.Random(System.Environment.TickCount);
            open = new bool[NX, NY, NZ];
            var path = new List<Vector3>();
            var start = new Vector3(NX * 0.5f, 7f, 3f);
            Carve(rng, start, ((float)rng.NextDouble() - 0.5f) * 0.4f, 0f, 46, 2.1f, path);
            if (path.Count > 20)   // (a branch going off into the dark)
                Carve(rng, path[16], (rng.NextDouble() < 0.5 ? -1f : 1f) * 1.1f, -0.1f, 24, 1.4f, null);

            cave = new GameObject("Startup Cave");
            cave.transform.position = CavePlace;
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var tangents = new List<Vector4>(); var colors = new List<Color32>(); var corners = new List<Vector4>();
            var tris = new Dictionary<Material, List<int>>(); var order = new List<Material>();
            var dark0 = new Color32(0, 0, 0, 255);   // (no sky in here: only the torches)
            for (int y = 0; y < NY; y++)
                for (int z = 0; z < NZ; z++)
                    for (int x = 0; x < NX; x++)
                    {
                        if (open[x, y, z]) continue;
                        // a little gravel lying on the floor here and there
                        bool floorBit = Open(x, y + 1, z) && ((x * 73856093 ^ z * 19349663) & 7) == 0;
                        ushort id = floorBit ? gravel : stone;
                        var bt = reg.Get(id);
                        bool rotates = bt != null && bt.randomRotation;
                        for (int f = 0; f < 6; f++)
                        {
                            var d = Chunk.Dirs[f];
                            if (!Open(x + d.x, y + d.y, z + d.z)) continue;
                            var mat = world.MaterialFor(id, f);
                            if (mat == null) continue;
                            if (!tris.TryGetValue(mat, out var list)) { tris[mat] = list = new List<int>(); order.Add(mat); }
                            int rot = rotates ? Chunk.FaceRotation(x, y, z, f) : 0;
                            int b = verts.Count;
                            for (int k = 0; k < 4; k++)
                            {
                                verts.Add(new Vector3(x, y, z) + Chunk.Corners[Chunk.FaceCorners[f, k]]);
                                normals.Add(d);
                                uvs.Add(Chunk.FaceUVs[(k + rot) & 3]);
                                tangents.Add(Chunk.FaceTangents[f * 4 + rot]);
                                colors.Add(dark0);
                                corners.Add(Vector4.zero);
                            }
                            list.Add(b); list.Add(b + 1); list.Add(b + 2);
                            list.Add(b); list.Add(b + 2); list.Add(b + 3);
                        }
                    }
            var mesh = new Mesh { name = "Startup Cave", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents); mesh.SetColors(colors); mesh.SetUVs(1, corners);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++) mesh.SetTriangles(tris[order[i]], i);
            mesh.RecalculateBounds();
            made.Add(mesh);
            var rock = new GameObject("Rock");
            rock.transform.SetParent(cave.transform, false);
            rock.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = rock.AddComponent<MeshRenderer>();
            mr.sharedMaterials = order.ToArray();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            // the torches: one on the wall a few steps ahead, one far down the tunnel
            Vector3 eye = path.Count > 1 ? path[1] : start;
            Vector3 ahead = path.Count > 8 ? path[7] : eye + Vector3.forward * 5f;
            PlaceTorch(ahead, 1, 2.3f, true);
            if (path.Count > 26) PlaceTorch(path[25], -1, 1.6f, false);

            // the camera: standing at the tunnel's start, looking down it
            var cg = new GameObject("Startup Camera");
            cg.transform.SetParent(cave.transform, false);
            int ex = Mathf.FloorToInt(eye.x), ez = Mathf.FloorToInt(eye.z), ey = Mathf.FloorToInt(eye.y);
            while (ey > 1 && Open(ex, ey - 1, ez)) ey--;   // (down to the floor under you)
            camHome = new Vector3(eye.x, ey + 1.6f, eye.z);   // (standing on it, at eye height)
            var lookAt = (path.Count > 12 ? path[11] : ahead) + Vector3.down * 0.4f;
            camLook = Quaternion.LookRotation(lookAt - camHome);
            cg.transform.localPosition = camHome; cg.transform.localRotation = camLook;
            cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            cam.fieldOfView = 70f;
            cam.depth = 100f;   // (over every other camera: the title's and the world's go on underneath, unseen)
        }

        // A torch like the ones you place, on the side wall (side +1 right, -1 left of the way the tunnel goes) near this point of it.
        void PlaceTorch(Vector3 at, int side, float intensity, bool flicker)
        {
            int y = Mathf.FloorToInt(at.y);
            // down to the floor, then up a block and a half
            int fy = y; while (fy > 1 && Open(Mathf.FloorToInt(at.x), fy - 1, Mathf.FloorToInt(at.z))) fy--;
            int ty = fy + 1;
            int x = Mathf.FloorToInt(at.x), z = Mathf.FloorToInt(at.z);
            if (!Open(x, ty, z)) return;
            while (Open(x + side, ty, z)) x += side;   // (out to the wall)
            var outOfWall = new Vector3(-side, 0f, 0f);
            var go = new GameObject("Torch");
            go.transform.SetParent(cave.transform, false);
            go.transform.localPosition = new Vector3(x + 0.5f, ty + 0.04f, z + 0.5f) - outOfWall * 0.495f;   // (exactly where a placed torch sits)
            go.transform.localRotation = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, outOfWall));
            var flame = Forgotten.Player.TorchModel.Build(go.transform, 0f);
            Forgotten.Player.TorchModel.SetSky(go.transform, 0f);   // (as the game's torches: its own light left out of its own lighting, now it's in place)
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0, 0.42f, 0);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.7f, 0.4f);
            l.range = 10f;
            l.intensity = intensity;
            // shadows as the game's nearest torches cast them, soft and not quite full; the far one none (00:00)
            l.shadows = flicker ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = 0.85f;
            l.shadowNearPlane = 0.1f;
            l.shadowBias = 0.05f; l.shadowNormalBias = 0.4f;
            if (flicker) { var f = lgo.AddComponent<Forgotten.Player.TorchFlicker>(); f.flame = flame; }
        }

        // ------------------------------------------------------------------ over it

        void OnGUI()
        {
            if (startedAt < 0f) return;
            GUI.depth = -10000;
            float w = Screen.width, h = Screen.height;
            float u = h / 1080f;
            float age = Time.unscaledTime - startedAt;
            var was = GUI.color;

            // the black: in at the start (the cave fades up out of it), back in at the end, then lifting off the title
            float black;
            if (endAt < 0f) black = 1f - Mathf.Clamp01((age - 0.3f) / 2.5f);
            else
            {
                float e = Time.unscaledTime - endAt;
                black = e < DarkSeconds ? e / DarkSeconds : 1f - Mathf.Clamp01((e - DarkSeconds) / LiftSeconds);
            }
            if (cave == null && endAt < 0f) black = 1f;   // (no cave yet, or none could be made: plain black)
            black = black * black * (3f - 2f * black);
            GUI.color = new Color(0f, 0f, 0f, black);
            GUI.DrawTexture(new Rect(0, 0, w, h), white);

            float textFade = endAt < 0f ? 1f : 1f - Mathf.Clamp01((Time.unscaledTime - endAt) / DarkSeconds);
            if (title == null)
            {
                title = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                line = new GUIStyle { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                title.font = line.font = ForgottenScript.MenuFont;
            }
            title.fontSize = Mathf.RoundToInt(72f * u);
            line.fontSize = Mathf.RoundToInt(24f * u);
            title.normal.textColor = line.normal.textColor = Color.white;

            // the name, coming up out of the dark and out of the script
            float inT = Mathf.Clamp01((age - 1.2f) / 2f);
            float textA = inT * inT * (3f - 2f * inT) * textFade;
            string name = ForgottenScript.Show("F O R G O T T E N", age - 1.6f);
            var tr = new Rect(0, h * 0.2f - 45f * u, w, 90f * u);
            Shadowed(tr, name, title, new Color(0.88f, 0.86f, 0.82f, textA), u);

            // a line of writing at the foot, read from the script
            float lineA = Mathf.Clamp01((age - 3f) / 1.5f) * textFade;
            string said = ForgottenScript.Show(say, age - 3.2f);
            Shadowed(new Rect(0, h * 0.86f, w, 34f * u), said, line, new Color(0.74f, 0.71f, 0.66f, lineA), u);

            GUI.color = was;
        }

        static void Shadowed(Rect r, string text, GUIStyle style, Color c, float u)
        {
            float o = Mathf.Max(1f, Mathf.Round(3f * u));
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.9f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, style);
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.4f);
            GUI.Label(new Rect(r.x - o * 0.5f, r.y, r.width, r.height), text, style);
            GUI.color = c;
            GUI.Label(r, text, style);
        }
    }
}
