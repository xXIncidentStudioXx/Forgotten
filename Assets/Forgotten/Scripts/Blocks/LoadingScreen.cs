using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The loading screen: you stand in a real cave of the world you're loading, one near where you'll start (2026-11-10 04:02, user:
    /// "lets change the loading screen to the reg caves"), found and copied up out of the way while the world builds. If none is found
    /// nearby, the old flat stone wall instead. Either way you're in the dark, and torchlight is the loading
    /// bar: it glides across the wall from left to right as the world is built round the
    /// player, lighting the stone as it goes. It always
    /// stays up for at least BlockWorld's Min Loading Seconds, so there's time to read the hints
    /// that come one after another; once the world is ready (and the torch fully lit) it sinks
    /// to black and the game shows through. Created automatically by BlockWorld.
    /// </summary>
    public class LoadingScreen : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;
        public float fadeSeconds = 0.8f;
        [Tooltip("Seconds each hint stays up.")]
        public float hintSeconds = 7.5f;

        /// <summary>True while the loading screen covers the game (the player waits).</summary>
        public static bool Covering { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Covering = false;

        static readonly string[] Hints =
        {
            "Torches keep the dark back. Hold one in your left hand with F.",
            "A torch can be fixed to a wall. It will burn there long after you've gone.",
            "Tunnels run all through the wall. A few of them open onto the land.",
            "Some passages turn into stairs. Some fall away into shafts.",
            "The fog follows you. It always has.",
            "Nothing lives at the bottom of the world. Only the lava.",
            "Sand and gravel fall when nothing holds them up.",
            "Grass creeps back over bare earth, given time.",
            "Shift to crouch. Z to lie flat.",
            "` stops the world for a while.",
            "T turns noon to midnight. Hold [ or ] to wind the day back or on.",
            "The wall is sixty-four blocks high. No one has seen the other side.",
            "Night comes slowly here. The moon is not always kind.",
            "If you hear nothing, keep walking.",
        };
        float shown;          // smoothed progress (the torch's light follows it)
        float visibleFor;     // how long it's actually been on screen (not hidden behind the title)
        float dark;           // black over everything, at the end: 0 -> 1 hides the cave, 1 -> 0 shows the game
        bool sinking, cleared;
        int hint;
        float hintAge;
        GUIStyle note, tip;

        // the cave
        const float Height = 2600f;     // built high above the player, out of the world's way
        GameObject cave;
        Camera cam, mainCam;
        int mainMask;
        Light torchLight;
        Transform torch;
        readonly List<Object> made = new List<Object>();

        void Start()
        {
            hint = Random.Range(0, Hints.Length);
            Covering = true;
        }

        void OnDestroy()
        {
            Covering = false;
            ClearCave();
        }

        // It stays up at least this long (or BlockWorld's Min Loading Seconds, if that's longer).
        public float minimumSeconds = 30f;
        float MinSeconds => Mathf.Max(minimumSeconds, world != null ? world.minLoadingSeconds : 0f);

        void Update()
        {
            if (world == null) { Destroy(this); return; }
            // behind the title screen it waits: the world keeps building, but the clock, the
            // torch and the hints only start once you've chosen to play
            if (MainMenu.IsOpen) { Covering = true; return; }
            // (once the title's tunnel has gone: it hands the game camera back as it goes)
            if (cave == null && !cleared && FindAnyObjectByType<MenuBackdrop>() == null)
            {
                // a real cave near you, looked for a little each frame; the flat wall if none turns up
                if (!searched) SearchCave();
                if (searched) { if (found) BuildRealCave(); else BuildCave(); }
            }

            float dt = Time.unscaledDeltaTime;
            visibleFor += dt;
            hintAge += dt;
            if (hintAge >= hintSeconds) { hintAge = 0f; hint = (hint + 1) % Hints.Length; }

            // the torch follows whichever is slower: the world, or the minimum time
            float timeDone = MinSeconds > 0f ? Mathf.Clamp01(visibleFor / MinSeconds) : 1f;
            // (once the world says it's done, that's all the way, whatever its count says)
            float worldDone = world.IsLoading ? world.LoadProgress : 1f;
            // (it keeps creeping on with the time even if the world's count stalls for a while,
            // so it never seems stuck; only the last stretch waits for the world)
            float target = Mathf.Min(timeDone, Mathf.Max(worldDone, 0.85f * timeDone));
            shown = Mathf.MoveTowards(shown, target, dt * 0.6f);
            UpdateTorch();

            bool done = !world.IsLoading && visibleFor >= MinSeconds && shown >= 0.999f;
            if (done && !sinking) sinking = true;
            if (sinking && !cleared)
            {
                // the cave sinks to black...
                dark = Mathf.MoveTowards(dark, 1f, dt / 0.45f);
                if (dark >= 1f) ClearCave();
            }
            else if (cleared)
            {
                // ...and the game comes up out of it
                dark = Mathf.MoveTowards(dark, 0f, dt / Mathf.Max(fadeSeconds, 0.01f));
                if (dark <= 0.3f) Covering = false; // (let the player move as it clears)
                if (dark <= 0f) Destroy(this);
            }
        }

        // ------------------------------------------------------------------ the cave

        // What's open: the dark in front of a flat wall, whose face is at z = 3, running well past
        // the edges of the screen to either side; the cave's roof comes down low (its underside
        // at y = 2), just over your head, across the top of the view.
        static bool Open(int x, int y, int z) => x >= -9 && x <= 9 && y >= -3 && y <= 1 && z >= -2 && z <= 2;

        static uint Hash(int x, int y, int z)
        {
            uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);
            h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
            return h;
        }

        // ------------------------------------------------------------------ a real cave (2026-11-10)

        bool searched, found, realCave;
        Vector3Int spot;          // the open cell you stand in (world coordinates)
        Vector3Int lookDir;       // the way you face along it
        int searchRing, searchStep, searchBudgetUsed;
        float searchTime;
        const int SearchRadius = 48, SearchStep = 3, SearchPerFrame = 2500;
        const int DigFrom = 8, DigTo = 110;   // (how far under the ground it looks: below the tunnels' shallowest, above the deep)

        bool Rock(int x, int y, int z)
        {
            ushort id = world.GetBlockId(new Vector3Int(x, y, z));
            if (!world.IsOpaque(id)) return false;
            var t = world.registry.Get(id);
            return t == null || !t.liquid;
        }
        bool Air(int x, int y, int z)
        {
            ushort id = world.GetBlockId(new Vector3Int(x, y, z));
            if (id == BlockRegistry.Air) return true;
            var t = world.registry.Get(id);
            return t != null && !t.liquid && !t.isSolid;   // (a plant or a web is still open; water isn't)
        }

        // Walks out in square rings from you, column by column, down from just under the ground: a cell you could stand in, with rock
        // under it, headroom over it, a roof somewhere above, and room round it - a cave, not a crack. A few thousand looks a frame.
        void SearchCave()
        {
            searchTime += Time.unscaledDeltaTime;
            var p = world.ViewerPosition;
            int px = Mathf.FloorToInt(p.x), pz = Mathf.FloorToInt(p.z);
            int budget = SearchPerFrame;
            while (budget > 0)
            {
                if (searchRing * SearchStep > SearchRadius || searchTime > 8f) { searched = true; found = false; return; }
                int side = searchRing * 2 + 1, perimeter = searchRing == 0 ? 1 : side * 4 - 4;
                if (searchStep >= perimeter) { searchRing++; searchStep = 0; continue; }
                int k = searchStep++, r = searchRing, ox, oz;
                if (r == 0) { ox = 0; oz = 0; }
                else if (k < side) { ox = -r + k; oz = -r; }
                else if (k < side * 2 - 1) { ox = r; oz = -r + (k - side + 1); }
                else if (k < side * 3 - 2) { ox = r - (k - side * 2 + 2); oz = r; }
                else { ox = -r; oz = r - (k - side * 3 + 3); }
                int cx = px + ox * SearchStep, cz = pz + oz * SearchStep;
                int ground = world.generator.HeightAt(cx, cz);
                for (int y = ground - DigFrom; y > ground - DigTo; y--)
                {
                    budget--;
                    if (!Air(cx, y, cz)) continue;
                    budget -= 3;
                    if (!Rock(cx, y - 1, cz) || !Air(cx, y + 1, cz) || !Air(cx, y + 2, cz)) continue;
                    if (Roomy(cx, y, cz, ref budget)) { spot = new Vector3Int(cx, y, cz); searched = true; found = true; return; }
                    y -= 3;   // (not here: skip past this pocket)
                }
            }
        }

        bool Roomy(int x, int y, int z, ref int budget)
        {
            // open cells round it, at foot and head height: a cave has plenty
            int open = 0;
            for (int dy = 0; dy <= 2; dy++)
                for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                        if (Air(x + dx, y + dy, z + dz)) open++;
            budget -= 147;
            if (open < 60) return false;
            // and a roof: rock somewhere in the dozen cells over it (not a ravine open to the sky)
            for (int dy = 3; dy <= 14; dy++) { budget--; if (Rock(x, y + dy, z)) return true; }
            return false;
        }

        // Copies the cave round the spot up into the loading cave, block for block: every face of rock that looks into the open, in its
        // own block's material. You stand in it facing the longest way open.
        void BuildRealCave()
        {
            const int RX = 15, RYdown = 6, RYup = 12;
            int nx = RX * 2 + 1, ny = RYdown + RYup + 1, nz = nx;
            var ids = new ushort[nx + 2, ny + 2, nz + 2];
            var rock = new bool[nx + 2, ny + 2, nz + 2];
            for (int iy = 0; iy < ny + 2; iy++)
                for (int iz = 0; iz < nz + 2; iz++)
                    for (int ix = 0; ix < nx + 2; ix++)
                    {
                        int x = spot.x - RX - 1 + ix, y = spot.y - RYdown - 1 + iy, z = spot.z - RX - 1 + iz;
                        ushort id = world.GetBlockId(new Vector3Int(x, y, z));
                        ids[ix, iy, iz] = id;
                        var t = world.IsOpaque(id) ? world.registry.Get(id) : null;
                        rock[ix, iy, iz] = world.IsOpaque(id) && (t == null || !t.liquid);
                    }

            // the way to face: of the eight ways round, the one open furthest at eye height
            Vector3Int best = new Vector3Int(0, 0, 1); int bestRun = -1;
            for (int a = 0; a < 8; a++)
            {
                var d = new Vector3Int(Mathf.RoundToInt(Mathf.Sin(a * Mathf.PI / 4f)), 0, Mathf.RoundToInt(Mathf.Cos(a * Mathf.PI / 4f)));
                int run = 0;
                for (int s2 = 1; s2 <= RX - 1; s2++)
                {
                    int ix = RX + 1 + d.x * s2, iz = RX + 1 + d.z * s2, iy = RYdown + 1 + 1;
                    if (rock[ix, iy, iz] || rock[ix, iy + 1, iz]) break;
                    run++;
                }
                if (run > bestRun) { bestRun = run; best = d; }
            }
            lookDir = best;

            var p = world.ViewerPosition;
            cave = new GameObject("Loading Cave");
            cave.transform.position = new Vector3(Mathf.Floor(p.x), Height, Mathf.Floor(p.z));
            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var tangents = new List<Vector4>(); var colors = new List<Color32>(); var corners = new List<Vector4>();
            var tris = new Dictionary<Material, List<int>>(); var order = new List<Material>();
            var dark0 = new Color32(0, 0, 0, 255);
            for (int iy = 1; iy <= ny; iy++)
                for (int iz = 1; iz <= nz; iz++)
                    for (int ix = 1; ix <= nx; ix++)
                    {
                        if (!rock[ix, iy, iz]) continue;
                        ushort id = ids[ix, iy, iz];
                        var bt = world.registry.Get(id);
                        bool rotates = bt != null && bt.randomRotation;
                        int wx = spot.x - RX - 1 + ix, wy = spot.y - RYdown - 1 + iy, wz = spot.z - RX - 1 + iz;
                        for (int f = 0; f < 6; f++)
                        {
                            var d = Chunk.Dirs[f];
                            if (rock[ix + d.x, iy + d.y, iz + d.z]) continue;
                            var mat = world.MaterialFor(id, f);
                            if (mat == null) continue;
                            if (!tris.TryGetValue(mat, out var list)) { tris[mat] = list = new List<int>(); order.Add(mat); }
                            int rot = rotates ? Chunk.FaceRotation(wx, wy, wz, f) : 0;
                            int b = verts.Count;
                            var local = new Vector3(wx - spot.x, wy - spot.y, wz - spot.z);
                            for (int k = 0; k < 4; k++)
                            {
                                verts.Add(local + Chunk.Corners[Chunk.FaceCorners[f, k]]);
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
            var mesh = new Mesh { name = "Loading Cave", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents); mesh.SetColors(colors); mesh.SetUVs(1, corners);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++) mesh.SetTriangles(tris[order[i]], i);
            mesh.RecalculateBounds();
            made.Add(mesh);
            var rockGo = new GameObject("Rock");
            rockGo.transform.SetParent(cave.transform, false);
            rockGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = rockGo.AddComponent<MeshRenderer>();
            mr.sharedMaterials = order.ToArray();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            realCave = true;
            BuildTorch(Vector3.zero, Vector3.back);   // (placed by UpdateTorch, in front of you)

            var cg = new GameObject("Loading Camera");
            cg.transform.SetParent(cave.transform, false);
            cg.transform.localPosition = new Vector3(0.5f, 1.6f, 0.5f);   // (standing in the spot, at eye height)
            cg.transform.localRotation = Quaternion.LookRotation(new Vector3(lookDir.x, 0f, lookDir.z)) * Quaternion.Euler(6f, 0f, 0f);
            cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 40f;
            cam.fieldOfView = 70f;
            mainCam = Camera.main;
            if (mainCam != null)
            {
                cam.depth = mainCam.depth + 20f;
                mainMask = mainCam.cullingMask;
                mainCam.cullingMask = 0;
            }
        }

        void BuildCave()
        {
            var reg = world.registry;
            var stoneType = reg.blocks.Find(b => b != null && b.id == "stone") ?? reg.blocks.Find(b => b != null && b.id == "unbreakable_stone");
            if (stoneType == null) { cleared = true; return; }
            ushort stone = reg.IdOf(stoneType);
            bool rotates = stoneType.randomRotation;

            var p = world.ViewerPosition;
            cave = new GameObject("Loading Cave");
            cave.transform.position = new Vector3(Mathf.Floor(p.x), Height, Mathf.Floor(p.z));

            var verts = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
            var tangents = new List<Vector4>(); var colors = new List<Color32>(); var corners = new List<Vector4>();
            var tris = new Dictionary<Material, List<int>>(); var order = new List<Material>();
            var dark0 = new Color32(0, 0, 0, 255); // no sky in here: only the torch
            for (int y = -4; y <= 6; y++)
            for (int z = -3; z <= 3; z++)
            for (int x = -10; x <= 10; x++)
            {
                if (Open(x, y, z)) continue;
                for (int f = 0; f < 6; f++)
                {
                    var d = Chunk.Dirs[f];
                    if (!Open(x + d.x, y + d.y, z + d.z)) continue;
                    var mat = world.MaterialFor(stone, f);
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
            var mesh = new Mesh { name = "Loading Cave" };
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
            mesh.SetTangents(tangents); mesh.SetColors(colors); mesh.SetUVs(1, corners);
            mesh.subMeshCount = order.Count;
            for (int i = 0; i < order.Count; i++) mesh.SetTriangles(tris[order[i]], i);
            mesh.RecalculateBounds();
            made.Add(mesh);
            var rock = new GameObject("Rock");
            rock.transform.SetParent(cave.transform, false);
            rock.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = rock.AddComponent<MeshRenderer>();
            r.sharedMaterials = order.ToArray();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;

            BuildTorch(new Vector3(0f, 1f, 2f), Vector3.back);   // (moved along the wall as it loads)

            // the camera: back from the wall, looking at the torch
            var cg = new GameObject("Loading Camera");
            cg.transform.SetParent(cave.transform, false);
            cg.transform.localPosition = new Vector3(0.5f, 1.35f, 1.0f);   // (two blocks from the wall)
            cg.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);   // (tipped a little down, towards the torch and the floor)
            cam = cg.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 30f;
            cam.fieldOfView = 70f;
            mainCam = Camera.main;
            if (mainCam != null)
            {
                cam.depth = mainCam.depth + 20f;
                mainMask = mainCam.cullingMask;
                mainCam.cullingMask = 0;   // (the world isn't drawn meanwhile; it carries on loading)
            }
        }

        // A torch like the ones you place, leaning out from the wall of the given cell.
        void BuildTorch(Vector3 cell, Vector3 outOfWall)
        {
            var go = new GameObject("Torch");
            go.transform.SetParent(cave.transform, false);
            torch = go.transform;
            go.transform.localPosition = new Vector3(cell.x + 0.5f, cell.y + 0.04f, cell.z + 0.5f) - outOfWall * 0.45f;
            go.transform.localRotation = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, outOfWall));
            // (no torch to see: just its light, gliding over the stone)
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(go.transform, false);
            torchLight = lgo.AddComponent<Light>();   // (the light is the torch: at the torch's own place)
            torchLight.type = LightType.Point;
            torchLight.color = new Color(1f, 0.7f, 0.4f);
            torchLight.shadows = LightShadows.Hard;
            torchLight.shadowNearPlane = 0.1f;
            UpdateTorch();
        }

        // The torch is the bar: from the left of the screen to the right as the world loads,
        // lighting the stone round it, flickering all the while.
        const float FromX = -1.6f, ToX = 2.6f;   // (the camera looks straight at x = 0.5)
        const float LightZ = 2.1f;               // (the wall's face is at z = 3, the camera at z = 1)
        const float LightY = 1.05f;              // (held at the hand, a little below the camera's eyes at 1.35)
        void UpdateTorch()
        {
            if (torchLight == null) return;
            if (torch != null && realCave && cam != null)
            {
                // held out in front of you, carried across from your left to your right as the world loads
                var c = cam.transform;
                var fwd = new Vector3(lookDir.x, 0f, lookDir.z).normalized;
                var right = Vector3.Cross(Vector3.up, fwd);
                torch.localPosition = c.localPosition + fwd * 1.3f + right * Mathf.Lerp(-1.5f, 1.5f, shown) + Vector3.down * 0.35f;
            }
            else if (torch != null)
            {
                var p = torch.localPosition;
                p.x = Mathf.Lerp(FromX, ToX, shown);
                p.y = LightY;   // (at about the height of your eyes)
                p.z = LightZ;   // (well out from the wall, towards you)
                torch.localPosition = p;
            }
            float n = Mathf.PerlinNoise(3.7f, Time.unscaledTime * 6f);
            torchLight.intensity = (realCave ? 2.6f : 2.1f) * Mathf.Lerp(0.8f, 1.1f, n);
            torchLight.range = realCave ? 6f : 2.6f;   // (a cave is deeper than the wall: the light reaches a little way down it)
        }

        void ClearCave()
        {
            if (cleared) return;
            cleared = true;
            if (mainCam != null) mainCam.cullingMask = mainMask;
            if (cave != null) Destroy(cave);
            foreach (var m in made) if (m != null) Destroy(m);
            made.Clear();
        }

        // ------------------------------------------------------------------ the writing

        void OnGUI()
        {
            if (MainMenu.IsOpen) return; // the title screen is in front (it shows its own tunnel)
            GUI.depth = -1000; // over everything else
            float w = Screen.width, h = Screen.height, u = h / 1080f;
            var white = Texture2D.whiteTexture;
            if (cave == null && !cleared)
            {
                GUI.color = Color.black;   // (the frame before the cave is built)
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
            }

            if (note == null)
            {
                note = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
                tip = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
                note.font = tip.font = ForgottenScript.MenuFont; // (the menus' letters, IM Fell, with the script's signs - 2026-11-11 01:55, user: "make sure the hint text uses the same font as the menus")
            }
            // (bigger, brighter, and with a dark shadow under each line, so it reads over lit stone - 04:02, user: "the discreption text is
            //  hard to read"; it was 15 / 19 at about half brightness)
            note.fontSize = Mathf.RoundToInt(18 * u);
            tip.fontSize = Mathf.RoundToInt(25 * u);

            if (!cleared)
            {
                // a line saying what's happening, and the hint, fading in and out
                // (no dark band behind it now - 01:55, user: "get rid of that black bacround for it"; the shadow under each line stays)
                string status = ForgottenScript.Show(world.IsLoading ? "the world is gathering itself..." : "it is waiting for you", visibleFor);
                var statusR = new Rect(0, h * 0.865f, w, 28 * u);
                Shadowed(statusR, status, note, new Color(0.7f, 0.66f, 0.6f, 1f - dark), u);
                float inOut = Mathf.Clamp01(hintAge / 0.6f) * Mathf.Clamp01((hintSeconds - hintAge) / 0.6f);
                float tw = Mathf.Min(1000f * u, w * 0.85f);
                Shadowed(new Rect((w - tw) * 0.5f, h * 0.775f, tw, 72 * u), ForgottenScript.Show(Hints[hint], hintAge), tip, new Color(0.9f, 0.86f, 0.78f, (1f - dark) * inOut), u);   // (each hint starts in signs)
            }
            if (dark > 0f)
            {
                GUI.color = new Color(0f, 0f, 0f, dark);
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
            }
            GUI.color = Color.white;
        }

        // writing with a dark shadow a little down and right of it, and a fainter one all round
        static void Shadowed(Rect r, string text, GUIStyle style, Color c, float u)
        {
            float o = Mathf.Max(1f, Mathf.Round(2f * u));
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.5f);
            GUI.Label(new Rect(r.x - o * 0.5f, r.y, r.width, r.height), text, style);
            GUI.Label(new Rect(r.x + o * 0.5f, r.y - o * 0.5f, r.width, r.height), text, style);
            GUI.color = new Color(0f, 0f, 0f, c.a * 0.9f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, style);
            GUI.color = c;
            GUI.Label(r, text, style);
        }
    }
}
