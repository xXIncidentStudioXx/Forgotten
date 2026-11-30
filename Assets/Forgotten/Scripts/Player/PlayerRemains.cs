using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Your body, where you fell (2026-10-25, user: "Dead Player Token - your corpse when you die"). Dying in survival,
    /// you leave your body lying there with everything you were carrying - the hotbar, the pack, the making grid,
    /// what was on the cursor and in your left hand (what you wear stays on you) - and wake back where you began with
    /// none of it. Go back and open it (right-click it - "it's also a chest, so the player needs to open it and take
    /// their stuff out", 2026-10-25): what it holds is laid out in a stone panel; click a thing to take it (as much as
    /// there's room for), or TAKE ALL. Emptied, it's gone. Esc, the inventory key or walking off shuts it.
    ///
    /// Creative's deaths count too (they're only counted there - you're whole again where you stand): each leaves a body
    /// holding a copy of everything you carry, and you keep yours.
    ///
    /// - It lies in one of the dead poses from the Player Movement preview, with the jewellery box (HiddenChest) - "let's
    ///   use the dead player poses for this" (2026-10-25): on its back clutching the box to its chest; propped against a
    ///   block with the box in its lap (only where there's a block beside where you fell to lean on); or face down, one
    ///   arm reaching, the box on the floor past its head. Picked when you fall, and kept.
    /// - The body is the player's build (the same bones and boxes the Dark Player uses), posed by PlayerModel.P, set down
    ///   with its lowest point on the ground; dull cloth and grey skin, lit by the sky it can see.
    /// - It's kept with the world (WorldSave v18: where, which way, what it holds; v19: which pose) and stays till you
    ///   come for it.
    /// - Fall out of the bottom of the world and there's nothing left to find.
    /// - At most MaxBodies at once: past that, the oldest is let go, and what it held with it.
    /// Made when first needed; one a scene.
    ///
    /// Bags (2026-11-07, user: "lets make a dropped item bag that is a block that forms from dropped items so they dont
    /// ever dissaper"): a dropped thing left lying its five minutes isn't gone - it's gathered into a sack on the ground
    /// where it lay (DroppedItems calls Bag). Another thing left close by (BagReach) goes into the same sack, like
    /// stacks joining; the sack fills out as it holds more (BagModel: woven fabric voxels, slack / half / full). Opened as a body is (right-click), "WHAT WAS LEFT HERE";
    /// emptied, it's gone. Kept with the world as a body is (its pose Bag - no new save version), its food ripening as
    /// a body's does. They settle if the ground under them goes. Each is a Great Game token in its chunk (ForEachBagToken,
    /// BagsIn - shown by F7, 01:19). MaxBags of them, apart from the bodies' MaxBodies.
    /// </summary>
    public class PlayerRemains : MonoBehaviour
    {
        public static PlayerRemains Instance { get; private set; }

        /// <summary>How far (blocks) you can be to open your body (right-click it), and walking further than Keep shuts it.</summary>
        public const float Reach = 3.5f, KeepOpen = 4.5f;
        public const int MaxBodies = 16;
        /// <summary>At most this many bags lie about (past that the oldest's things go into the next oldest); a thing
        /// left within BagReach (blocks) of a bag goes into it.</summary>
        public const int MaxBags = 96;
        public const float BagReach = 1.5f;

        /// <summary>The dead poses (the preview's): on its back with the box on its chest, propped on a block with it in
        /// its lap, face down with it past its head.</summary>
        public enum Pose : byte { OnBack = 0, Propped = 1, FaceDown = 2, Bag = 3 }

        class Body
        {
            public Vector3 at; public float yaw; public Pose pose;
            public List<ItemStack> items = new List<ItemStack>();
            public GameObject go; public Renderer[] parts;
            public Bounds bounds;   // (all of it, for aiming at)
            public float nextSky, sky = -1f;
            public OwnMaterials own;   // (its own copies of its materials, lit by the sky it sees: no property blocks, so the SRP Batcher draws it in one go - 2026-10-26)
            public bool IsBag => pose == Pose.Bag;
        }
        readonly List<Body> bodies = new List<Body>();
        BlockWorld world;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; clothMat = null; skinMat = null; bagMats = null; closedFrame = -10; }

        // ---- the box open: which body's, and when it last shut
        Body open;
        static int closedFrame = -10;
        int scrollRow;
        /// <summary>Your body's box is open (or only just shut): the rest of the game leaves the keys and clicks alone
        /// (Inventory.Busy includes it).</summary>
        public static bool Busy => (Instance != null && Instance.open != null) || Time.frameCount <= closedFrame + 1;

        /// <summary>Right-click from the eye along dir: if it's on one of your bodies within Reach, its box opens
        /// (and true - the click is used).</summary>
        public static bool TryOpen(Vector3 eye, Vector3 dir)
        {
            var me = Instance;
            if (me == null || me.bodies.Count == 0 || me.open != null || MainMenu.IsOpen || Inventory.IsOpen || PlayerStats.Dead) return false;
            var ray = new Ray(eye, dir);
            Body best = null; float bestD = Reach;
            foreach (var b in me.bodies)
                if (b.go != null && b.bounds.IntersectRay(ray, out float d) && d <= bestD) { best = b; bestD = d; }
            if (best == null) return false;
            me.open = best; me.scrollRow = 0;
            PlayerController.SetCursorLocked(false);
            return true;
        }

        void Shut()
        {
            if (open == null) return;
            open = null;
            closedFrame = Time.frameCount;
            if (!MainMenu.IsOpen && !PlayerStats.Dead) PlayerController.SetCursorLocked(true);
        }

        static PlayerRemains Get()
        {
            if (Instance == null) Instance = new GameObject("Player Remains").AddComponent<PlayerRemains>();
            return Instance;
        }
        void OnDestroy() { if (Instance == this) Instance = null; foreach (var b in bodies) { b.own?.Dispose(); b.own = null; } }

        /// <summary>Back in a kept world: the bodies it held, where they lay (called with the dropped items).</summary>
        public static void Begin(BlockWorld w)
        {
            var kept = WorldSave.Pending;
            if (kept == null || kept.bodies.Count == 0) return;
            var me = Get();
            me.world = w;
            foreach (var k in kept.bodies)
            {
                var items = new List<ItemStack>();
                foreach (var it in k.items) { var s = Inventory.FromKeptItem(it); if (!s.IsEmpty) items.Add(s); }
                if (items.Count > 0) me.Add(k.at, k.yaw, (Pose)Mathf.Clamp(k.pose, 0, 3), items, false);
            }
            kept.bodies.Clear();
        }

        /// <summary>The world's clock: the food in every body's box ripens these days (FoodState.Ripen - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod").</summary>
        public static void RipenFood(float days)
        {
            if (Instance == null) return;
            foreach (var b in Instance.bodies)
                for (int i = 0; i < b.items.Count; i++) { var s = b.items[i]; if (s.IsEmpty) continue; FoodState.Ripen(ref s, days); b.items[i] = s; }
        }
        /// <summary>The Toll rang: the food in every body's box whose stage has filled turns (FoodState.TollTurn - 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)).</summary>
        public static void AgeFood()
        {
            if (Instance == null) return;
            foreach (var b in Instance.bodies)
                for (int i = 0; i < b.items.Count; i++)
                {
                    var s = b.items[i];
                    if (s.IsEmpty) continue;
                    FoodState.TollTurn(ref s);
                    b.items[i] = s;
                }
        }

        /// <summary>The bodies lying about, for keeping with the world.</summary>
        public static void Keep(WorldSave s)
        {
            if (Instance == null) return;
            foreach (var b in Instance.bodies)
            {
                if (b.items.Count == 0) continue;
                var kb = new WorldSave.KeptBody { at = b.at, yaw = b.yaw, pose = (byte)b.pose };
                foreach (var it in b.items) kb.items.Add(Inventory.KeptItemOf(it));
                s.bodies.Add(kb);
            }
        }

        /// <summary>You've died: your body lies here (feet at at, facing yaw) holding these. Nothing's left out of the
        /// bottom of the world.</summary>
        public static void LeaveBody(Vector3 at, float yaw, List<ItemStack> items)
        {
            var w = BlockWorld.Instance;
            if (w == null || items == null || items.Count == 0) return;
            if (at.y < w.WorldFloorY - 2f) return;   // (fallen out of the world: gone)
            var me = Get();
            me.world = w;
            var kept = new List<ItemStack>();
            foreach (var s in items) if (!s.IsEmpty) kept.Add(s.Doused);   // (a lit torch goes out as you fall)
            // down onto whatever's under you (in water you'd sink to the bottom)
            at.y = GroundUnder(w, at);
            // the pose: propped against a block beside you if there is one, else on its back or face down
            var pose = Random.value < 0.5f ? Pose.OnBack : Pose.FaceDown;
            if (WallBeside(w, at, out float wallYaw)) { pose = Pose.Propped; yaw = wallYaw; }
            me.Add(at, yaw, pose, kept, true);
        }

        /// <summary>A dropped thing left lying its time (or pushed out past DroppedItems.Cap): into the bag within
        /// BagReach of where it lies, joining a like stack there, or a new bag on the ground there. Nothing out of the
        /// bottom of the world.</summary>
        public static void Bag(Vector3 at, ItemStack s)
        {
            var w = BlockWorld.Instance;
            if (w == null || s.IsEmpty) return;
            if (at.y < w.WorldFloorY - 2f) return;
            var me = Get();
            me.world = w;
            s = s.Doused;   // (a lit torch goes out in the sack)
            at.y = GroundUnder(w, at);
            Body near = null; float bestD = BagReach * BagReach;
            foreach (var b in me.bodies)
            {
                if (!b.IsBag || Mathf.Abs(b.at.y - at.y) > 1.1f) continue;
                float dx = b.at.x - at.x, dz = b.at.z - at.z, d = dx * dx + dz * dz;
                if (d <= bestD) { near = b; bestD = d; }
            }
            if (near == null)
            {
                me.Add(at, Random.Range(0f, 360f), Pose.Bag, new List<ItemStack> { s }, true);
                return;
            }
            Join(near.items, s);
            me.Build(near, false);   // (it fills out)
        }

        // ---- bag tokens (2026-11-07 01:19, user: "also give the bag a token to make the chunk" - chose: a Great Game token): every bag
        // is a token in its chunk, as the corpse tokens are - known near or far, loaded or not (the bags are always kept), drawn by F7
        // (GreatGameView) and there for the creatures to notice later (BagsIn)

        /// <summary>Every bag token: its chunk, and how many stacks the bag holds - for the F7 view.</summary>
        public static void ForEachBagToken(System.Action<Vector3Int, int> each)
        {
            if (Instance == null) return;
            foreach (var b in Instance.bodies) if (b.IsBag && b.items.Count > 0) each(BlockWorld.ChunkOf(Vector3Int.FloorToInt(b.at + Vector3.up * 0.05f)), b.items.Count);
        }
        /// <summary>How many bags lie about, how many stacks they hold between them, and in how many chunks.</summary>
        public static int BagTokenTotals(out int stacks, out int chunks)
        {
            int n = 0, s = 0; var seen = new HashSet<Vector3Int>();
            ForEachBagToken((cc, k) => { n++; s += k; seen.Add(cc); });
            stacks = s; chunks = seen.Count;
            return n;
        }

        // a stack into a list of them: onto like stacks with room first, the rest on its own
        static void Join(List<ItemStack> items, ItemStack s)
        {
            for (int i = 0; i < items.Count && s.count > 0; i++)
            {
                var o = items[i];
                if (o.IsEmpty || o.inside != null || s.inside != null || !o.Same(s) || o.count >= o.Max) continue;
                int put = Mathf.Min(s.count, o.Max - o.count);
                items[i] = o.With(o.count + put);
                s = s.With(s.count - put);
            }
            if (s.count > 0) items.Add(s);
        }

        void Add(Vector3 at, float yaw, Pose pose, List<ItemStack> items, bool fresh)
        {
            bool bag = pose == Pose.Bag;
            int Count() { int n = 0; foreach (var o in bodies) if (o.IsBag == bag) n++; return n; }
            while (Count() >= (bag ? MaxBags : MaxBodies))
            {
                int oldest = bodies.FindIndex(o => o.IsBag == bag);
                if (bag)
                {
                    // (bags aren't let go: the oldest's things go into the next oldest, or into this new one)
                    var gone = bodies[oldest];
                    int next = bodies.FindIndex(oldest + 1, o => o.IsBag);
                    var into = next >= 0 ? bodies[next] : null;
                    foreach (var it in gone.items) Join(into != null ? into.items : items, it);
                    Remove(oldest);
                    if (into != null) Build(into, false);
                }
                else Remove(oldest);   // (the oldest)
            }
            var b = new Body { at = at, yaw = yaw, pose = pose, items = items };
            Build(b, fresh);
            bodies.Add(b);
        }

        void Remove(int i)
        {
            var b = bodies[i];
            if (b == open) Shut();
            if (b.go != null) Destroy(b.go);
            b.own?.Dispose(); b.own = null;
            bodies.RemoveAt(i);
        }

        void Update()
        {
            if (world == null) world = BlockWorld.Instance;
            if (world == null || world.IsLoading || bodies.Count == 0) { if (open != null) Shut(); return; }
            foreach (var b in bodies) LightUp(b);
            if (open == null) return;
            // shut: Esc, the inventory key, a menu, dying, or walking off
            var kb = UnityEngine.InputSystem.Keyboard.current;
            var inv = Inventory.Instance;
            bool far = inv == null || (inv.transform.position - open.at).sqrMagnitude > KeepOpen * KeepOpen;
            if (MainMenu.IsOpen || PlayerStats.Dead || far || (kb != null && (kb.escapeKey.wasPressedThisFrame || GameKeys.Pressed(GameKeys.Action.Inventory)))) Shut();
        }

        // takes one of the open box's things (all of the stack there's room for); false if none of it fitted
        bool Take(int k)
        {
            var inv = Inventory.Instance;
            if (open == null || inv == null || k < 0 || k >= open.items.Count) return false;
            var s = open.items[k];
            int left = inv.PutIn(s);
            if (left <= 0) open.items.RemoveAt(k);
            else open.items[k] = s.With(left);
            return left < s.count;
        }

        void AfterTaking(bool any, bool all)
        {
            var inv = Inventory.Instance;
            if (open == null) return;
            bool bag = open.IsBag;
            if (open.items.Count == 0)
            {
                int i = bodies.IndexOf(open);
                if (i >= 0) Remove(i);
                if (inv != null) inv.Note(bag ? "you empty the bag" : "you take back what you carried");
                return;
            }
            if (bag) Build(open, false);   // (it slackens as it empties)
            if (inv != null && (!any || all)) inv.Note(any ? (bag ? "no room for the rest - it stays in the bag" : "no room for the rest - it stays with your body") : "no room for that");
        }

        GUIStyle title, small;
        void OnGUI()
        {
            if (open == null) return;
            var inv = Inventory.Instance;
            if (inv == null) return;
            GUI.depth = -12;
            float u = Inventory.HudUnit;
            float slot = Mathf.Round(54f * u), gap = Mathf.Round(6f * u), pad = Mathf.Round(18f * u);
            const int Cols = 9, ShowRows = 5;
            int n = open.items.Count, rows = Mathf.Max(1, (n + Cols - 1) / Cols), shown = Mathf.Min(rows, ShowRows);
            scrollRow = Mathf.Clamp(scrollRow, 0, Mathf.Max(0, rows - ShowRows));
            float titleH = Mathf.Round(40f * u), footH = Mathf.Round(46f * u);
            float w = Cols * slot + (Cols - 1) * gap + pad * 2f, h = titleH + shown * slot + (shown - 1) * gap + footH + pad;
            var panel = new Rect(Mathf.Round((Screen.width - w) * 0.5f), Mathf.Round(Screen.height * 0.42f - h * 0.5f), w, h);
            // the world dims behind it
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            inv.DrawPlate(panel, u);
            if (title == null) title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, font = ForgottenScript.Font };
            if (small == null) small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            title.fontSize = Mathf.RoundToInt(22f * u);
            small.fontSize = Mathf.RoundToInt(13f * u);
            var pale = new Color(0.82f, 0.79f, 0.72f, 1f);
            GUI.color = pale;
            GUI.Label(new Rect(panel.x, panel.y + Mathf.Round(6f * u), panel.width, titleH), open.IsBag ? "WHAT WAS LEFT HERE" : "WHAT YOU CARRIED", title);
            var e = Event.current;
            Vector2 mp = e.mousePosition;
            if (e.type == EventType.ScrollWheel && panel.Contains(mp)) { scrollRow += e.delta.y > 0f ? 1 : -1; e.Use(); }
            // the things, a row of nine at a time
            float x0 = panel.x + pad, y0 = panel.y + titleH;
            int clicked = -1;
            for (int r = 0; r < shown; r++)
                for (int c = 0; c < Cols; c++)
                {
                    int k = (scrollRow + r) * Cols + c;
                    var rect = new Rect(x0 + c * (slot + gap), y0 + r * (slot + gap), slot, slot);
                    var it = k < n ? open.items[k] : default;
                    bool hover = k < n && rect.Contains(mp);
                    inv.DrawLooseSlot(rect, it, hover, u);
                    if (hover && e.type == EventType.MouseDown && e.button == 0) clicked = k;
                }
            if (rows > ShowRows)
            {
                GUI.color = new Color(pale.r, pale.g, pale.b, 0.5f);
                GUI.Label(new Rect(panel.x, y0 + shown * (slot + gap) - gap, panel.width, Mathf.Round(16f * u)), "scroll for more  (" + (scrollRow + 1) + " - " + (scrollRow + shown) + " of " + rows + " rows)", small);
            }
            // TAKE ALL, and how to shut it
            var all = new Rect(panel.center.x - Mathf.Round(70f * u), panel.yMax - footH + Mathf.Round(4f * u), Mathf.Round(140f * u), Mathf.Round(30f * u));
            bool overAll = all.Contains(mp);
            GUI.color = new Color(0f, 0f, 0f, overAll ? 0.55f : 0.4f);
            GUI.DrawTexture(all, Texture2D.whiteTexture);
            GUI.color = overAll ? new Color(1f, 0.85f, 0.55f, 1f) : pale;
            GUI.Label(all, "TAKE ALL", small);
            if (Inventory.ShowHints)
            {
                GUI.color = new Color(pale.r, pale.g, pale.b, 0.45f);
                GUI.Label(new Rect(panel.x, all.yMax, panel.width, Mathf.Round(16f * u)), "click a thing to take it  -  esc to close", small);
            }
            GUI.color = Color.white;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (clicked >= 0) { bool got = Take(clicked); AfterTaking(got, false); e.Use(); }
                else if (overAll)
                {
                    bool any = false;
                    for (int k = open.items.Count - 1; k >= 0; k--) any |= Take(k);
                    AfterTaking(any, true);
                    e.Use();
                }
            }
        }

        // lit by the sky it can see (dark underground and at night), as everything else is
        void LightUp(Body b)
        {
            if (b.parts == null || Time.time < b.nextSky) return;
            b.nextSky = Time.time + 0.5f;
            if (b.IsBag) Settle(b);
            b.own?.Follow();   // (a repainted skin)
            var c = Vector3Int.FloorToInt(b.at + Vector3.up * 0.3f);
            float sky = Chunk.SkyAtWorld(world, c.x, c.y, c.z) / 255f;
            if (Mathf.Abs(sky - b.sky) < 0.004f) return;
            b.sky = sky;
            b.own?.Sky(sky);
        }

        // a bag whose ground has gone (dug out from under it) drops onto what's below
        void Settle(Body b)
        {
            var cell = Vector3Int.FloorToInt(b.at + Vector3.up * 0.01f);
            if (!world.IsChunkLoaded(BlockWorld.ChunkOf(cell))) return;
            var under = Vector3Int.FloorToInt(b.at - Vector3.up * 0.01f);
            if (world.IsSolid(under) && Mathf.Abs(under.y + world.HeightOf(under) - b.at.y) < 0.02f) return;
            float g = GroundUnder(world, b.at + Vector3.up * 0.02f);
            if (Mathf.Abs(g - b.at.y) < 0.005f) return;
            float dy = g - b.at.y;
            b.at.y = g;
            if (b.go != null) b.go.transform.position += Vector3.up * dy;
            b.bounds.center += Vector3.up * dy;
        }

        // ------------------------------------------------------------------ where it lies

        // the top of the ground under a place (the first solid block within a few below; else where it is)
        static float GroundUnder(BlockWorld w, Vector3 p)
        {
            var c = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.5f), Mathf.FloorToInt(p.z));
            for (int i = 0; i < 24; i++, c.y--)
                if (w.IsSolid(c)) { float top = c.y + w.HeightOf(c); if (top <= p.y + 0.55f) return top; }
            return p.y;
        }

        // a solid block right beside where you fell, at the floor, to lean back on (open air in front of it where you
        // lie): the yaw that faces away from it
        static bool WallBeside(BlockWorld w, Vector3 at, out float yaw)
        {
            yaw = 0f;
            var cell = Vector3Int.FloorToInt(at + Vector3.up * 0.05f);
            var dirs = new[] { Vector3Int.forward, Vector3Int.right, Vector3Int.back, Vector3Int.left };
            int start = Random.Range(0, 4);
            for (int k = 0; k < 4; k++)
            {
                var d = dirs[(start + k) % 4];
                var n = cell + d;
                if (!w.IsSolid(n) || w.HeightOf(n) < 1f || !w.IsSolid(n + Vector3Int.up)) continue;   // (a whole block, and one over it: a wall)
                if (w.IsSolid(cell) || w.IsSolid(cell + Vector3Int.up) || w.IsSolid(cell - d)) continue;   // (room to sit, legs out)
                yaw = Mathf.Atan2(-d.x, -d.z) * Mathf.Rad2Deg;   // (facing away from it)
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ how it looks

        static Material clothMat, skinMat;
        // (the player's torso as sampled from his screenshot - 52, 48, 42 - for the cloth; a grey, bloodless skin)
        static readonly Color Cloth = new Color(0.2f, 0.185f, 0.16f), Skin = new Color(0.42f, 0.4f, 0.37f);
        const float Scale = PlayerModel.Scale;

        static Material Dull(string name, Color c)
        {
            var sh = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        // the dead poses, by PlayerModel.P (the preview's numbers: DEAD_A, SIT_A, FACE_A), over the resting pose;
        // headZ is the head's roll, which P doesn't carry
        static readonly (PlayerModel.P p, float v)[] OnBackPose =
        {
            (PlayerModel.P.BodyRx, -1.57f), (PlayerModel.P.BodyZ, 0.1f), (PlayerModel.P.Spine, 0.06f), (PlayerModel.P.Neck, 0f),
            (PlayerModel.P.HeadX, -0.1f), (PlayerModel.P.HeadY, 0.75f),
            (PlayerModel.P.RH, -0.35f), (PlayerModel.P.RK, 0.75f), (PlayerModel.P.LH, -0.12f), (PlayerModel.P.LK, 0.33f),
            (PlayerModel.P.RHz, -0.12f), (PlayerModel.P.LHz, 0.1f), (PlayerModel.P.RA, 0.61f), (PlayerModel.P.LA, -0.03f),
            (PlayerModel.P.RSx, -0.2f), (PlayerModel.P.LSx, -0.2f), (PlayerModel.P.RSz, -0.05f), (PlayerModel.P.LSz, 0.05f),
            (PlayerModel.P.RSy, 0.4f), (PlayerModel.P.LSy, -0.4f), (PlayerModel.P.RE, -2.1f), (PlayerModel.P.LE, -2.1f),
        };
        static readonly (PlayerModel.P p, float v)[] ProppedPose =
        {
            (PlayerModel.P.BodyRx, -0.35f), (PlayerModel.P.Spine, 0.12f), (PlayerModel.P.Chest, 0.1f), (PlayerModel.P.Neck, 0.25f),
            (PlayerModel.P.HeadX, 0.45f), (PlayerModel.P.HeadY, 0.25f),
            (PlayerModel.P.RH, -1.29f), (PlayerModel.P.LH, -1.3f), (PlayerModel.P.RK, 0.12f), (PlayerModel.P.LK, 0.18f),
            (PlayerModel.P.RHz, -0.08f), (PlayerModel.P.LHz, 0.1f), (PlayerModel.P.RA, 0.7f), (PlayerModel.P.LA, 0.15f),
            (PlayerModel.P.LSx, 0.4f), (PlayerModel.P.LSz, -0.2f), (PlayerModel.P.LSy, 0.6f), (PlayerModel.P.LE, -0.8f), (PlayerModel.P.LWy, 1.57f),
            (PlayerModel.P.RSx, 0.4f), (PlayerModel.P.RSz, 0.2f), (PlayerModel.P.RSy, -0.6f), (PlayerModel.P.RE, -0.875f), (PlayerModel.P.RWy, -1.57f),
        };
        const float ProppedHeadZ = 0.3f;
        static readonly (PlayerModel.P p, float v)[] FaceDownPose =
        {
            (PlayerModel.P.BodyRx, 1.5708f), (PlayerModel.P.HeadX, 0.055f), (PlayerModel.P.HeadY, 1.2f),
            (PlayerModel.P.RH, 0f), (PlayerModel.P.LH, 0.02f), (PlayerModel.P.RK, 0.05f), (PlayerModel.P.LK, 0.02f),
            (PlayerModel.P.RHz, -0.06f), (PlayerModel.P.LHz, 0.08f), (PlayerModel.P.RA, 0.212f), (PlayerModel.P.LA, 0.075f),
            (PlayerModel.P.RSx, -2.9f), (PlayerModel.P.RSz, -0.2f), (PlayerModel.P.RE, -0.15f),
            (PlayerModel.P.LSx, -0.056f), (PlayerModel.P.LSz, 0.15f), (PlayerModel.P.LE, -0.091f),
        };
        // where the box goes, from the preview: on the chest bone (on its back); in the lap, SitLap down the thighs from
        // the hips (propped); on the floor FaceAhead past the head's middle along the body, FaceIn to its right, turned FaceTurn
        const float SitLap = 0.2f, SitBack = 0.236f, FaceAhead = 0.29f, FaceIn = -0.055f, FaceTurn = 0.35f;
        static readonly Vector3 BoxHalfUp = new Vector3(0f, 11 * 0.02f * 0.5f, 0f);   // (HiddenChest's middle over its feet, model units)

        // the bag: BagModel's sack of woven fabric voxels, tied with cord - slack, half or full by how many stacks it holds
        // (2026-11-07, user: "lets make it look like it fits in the game")
        static Material[] bagMats;
        void BuildBag(Body b)
        {
            if (b.go != null) Destroy(b.go);
            b.own?.Dispose(); b.own = null;
            int fill = BagModel.FillFor(b.items.Count);
            if (bagMats == null) bagMats = new Material[3];
            if (bagMats[fill] == null)
            {
                var tex = BagModel.Texture(fill);
                var m = Dull("Dropped Bag " + fill, Color.white);
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", Vector2.one); }
                m.mainTexture = tex;
                bagMats[fill] = m;
            }
            var go = new GameObject("Dropped Bag");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(b.at, Quaternion.Euler(0f, b.yaw, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = BagModel.Build(fill);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = bagMats[fill];
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            b.go = go;
            b.parts = new Renderer[] { r };
            b.bounds = new Bounds(b.at + Vector3.up * 0.25f, new Vector3(0.6f, 0.5f, 0.6f));
            b.bounds.Encapsulate(r.bounds);
            b.sky = -1f; b.nextSky = 0f;
            b.own = new OwnMaterials();
            b.own.Take(b.parts);
        }

        // the player's build (as the Dark Player's), posed, set down on the ground, with the jewellery box
        void Build(Body b, bool fresh)
        {
            if (b.IsBag) { BuildBag(b); return; }
            if (clothMat == null) clothMat = Dull("Your Body (cloth)", Cloth);
            if (skinMat == null) skinMat = Dull("Your Body (skin)", Skin);
            var go = new GameObject("Your Body");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(b.at, Quaternion.Euler(0f, b.yaw, 0f));
            var parts = new List<Renderer>();
            var bodyParts = new List<Transform>();
            Transform Pivot(Transform parent, string name, Vector3 at)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                t.localPosition = at;
                return t;
            }
            void Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = name;
                var col = p.GetComponent<Collider>(); if (col != null) Destroy(col);
                p.transform.SetParent(parent, false);
                p.transform.localPosition = centre;
                p.transform.localScale = size;
                var r = p.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                parts.Add(r);
                bodyParts.Add(p.transform);
            }
            var root = Pivot(go.transform, "Model", Vector3.zero);
            root.localScale = Vector3.one * Scale;
            var pelvis = Pivot(root, "Pelvis", new Vector3(0f, 0.95f, 0f));
            Box(pelvis, "Hips", new Vector3(0f, 0.03f, 0f), new Vector3(0.38f, 0.18f, 0.22f), clothMat);
            var spine = Pivot(pelvis, "Spine", new Vector3(0f, 0.1f, 0f));
            Box(spine, "Waist", new Vector3(0f, 0.095f, 0f), new Vector3(0.40f, 0.15f, 0.24f), clothMat);   // (a pixel shorter at its bottom, as the body's - 23:10)
            var chest = Pivot(spine, "Chest", new Vector3(0f, 0.17f, 0f));
            Box(chest, "Chest", new Vector3(0f, 0.15f, 0f), new Vector3(0.48f, 0.3f, 0.25f), clothMat);
            var neck = Pivot(chest, "Neck", new Vector3(0f, 0.28f, 0f));
            Box(neck, "Neck", new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.11f, 0.16f), skinMat);
            var head = Pivot(neck, "Head", new Vector3(0f, 0.08f, 0f));
            Box(head, "Head", new Vector3(0f, 0.12f, 0.005f), new Vector3(0.19f, 0.24f, 0.22f), skinMat);
            var shoulder = new Transform[2]; var elbow = new Transform[2]; var wrist = new Transform[2];
            var hip = new Transform[2]; var knee = new Transform[2]; var ankle = new Transform[2];
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f;   // (0: its right, side +1 at -x, as PlayerModel's arms; 1: its left)
                shoulder[i] = Pivot(chest, "Shoulder", new Vector3(-0.3f * s, 0.25f, 0f));
                Box(shoulder[i], "Upper Arm", new Vector3(0f, -0.14f, 0f), new Vector3(0.13f, 0.3f, 0.13f), clothMat);
                elbow[i] = Pivot(shoulder[i], "Elbow", new Vector3(0f, -0.27f, 0f));
                Box(elbow[i], "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.11f, 0.26f, 0.11f), clothMat);
                wrist[i] = Pivot(elbow[i], "Wrist", new Vector3(0f, -0.26f, 0f));
                Box(wrist[i], "Hand", new Vector3(0f, -0.06f, 0f), new Vector3(0.07f, 0.11f, 0.1f), skinMat);
                hip[i] = Pivot(pelvis, "Hip", new Vector3(-0.1f * s, 0f, 0f));
                Box(hip[i], "Thigh", new Vector3(0f, -0.235f, 0f), new Vector3(0.16f, 0.47f, 0.17f), clothMat);
                knee[i] = Pivot(hip[i], "Knee", new Vector3(0f, -0.45f, 0f));
                Box(knee[i], "Shin", new Vector3(0f, -0.215f, 0f), new Vector3(0.13f, 0.47f, 0.13f), clothMat);
                ankle[i] = Pivot(knee[i], "Ankle", new Vector3(0f, -0.42f, 0f));
                Box(ankle[i], "Foot", new Vector3(0f, -0.04f, 0.05f), new Vector3(0.14f, 0.08f, 0.24f), clothMat);
            }

            // the pose
            var P = new float[(int)PlayerModel.P.Count];
            var keys = b.pose == Pose.Propped ? ProppedPose : b.pose == Pose.FaceDown ? FaceDownPose : OnBackPose;
            foreach (var kv in keys) P[(int)kv.p] = kv.v;
            float F(PlayerModel.P c) => P[(int)c];
            root.localRotation = PlayerModel.Joint(F(PlayerModel.P.BodyRx), 0f, 0f);
            root.localPosition = new Vector3(0f, 0f, F(PlayerModel.P.BodyZ) * Scale);
            spine.localRotation = PlayerModel.Joint(F(PlayerModel.P.Spine), 0f, 0f);
            chest.localRotation = PlayerModel.Joint(F(PlayerModel.P.Chest), 0f, 0f);
            neck.localRotation = PlayerModel.Joint(F(PlayerModel.P.Neck), 0f, 0f);
            head.localRotation = PlayerModel.Joint(F(PlayerModel.P.HeadX), F(PlayerModel.P.HeadY), b.pose == Pose.Propped ? ProppedHeadZ : 0f);
            shoulder[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RSx), F(PlayerModel.P.RSy), F(PlayerModel.P.RSz));
            elbow[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RE), 0f, 0f);
            wrist[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RWx), F(PlayerModel.P.RWy), 0f);
            shoulder[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LSx), F(PlayerModel.P.LSy), F(PlayerModel.P.LSz));
            elbow[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LE), 0f, 0f);
            wrist[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LWx), F(PlayerModel.P.LWy), 0f);
            hip[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RH), 0f, F(PlayerModel.P.RHz));
            knee[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RK), 0f, 0f);
            ankle[0].localRotation = PlayerModel.Joint(F(PlayerModel.P.RA), 0f, 0f);
            hip[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LH), 0f, F(PlayerModel.P.LHz));
            knee[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LK), 0f, 0f);
            ankle[1].localRotation = PlayerModel.Joint(F(PlayerModel.P.LA), 0f, 0f);

            // set down: its lowest corner on the ground
            float lowest = float.MaxValue;
            foreach (var p in bodyParts)
            {
                var m = p.localToWorldMatrix;
                for (int c = 0; c < 8; c++) lowest = Mathf.Min(lowest, m.MultiplyPoint3x4(new Vector3((c & 1) != 0 ? 0.5f : -0.5f, (c & 2) != 0 ? 0.5f : -0.5f, (c & 4) != 0 ? 0.5f : -0.5f)).y);
            }
            if (lowest < float.MaxValue) root.position += Vector3.up * (b.at.y - lowest);

            // propped: back against its block - its hips SitBack in front of the block's face
            if (b.pose == Pose.Propped && fresh)
            {
                Vector3 fwd = go.transform.forward;   // (away from the block)
                var cell = Vector3Int.FloorToInt(b.at + Vector3.up * 0.05f);
                var wallCell = cell - new Vector3Int(Mathf.RoundToInt(fwd.x), 0, Mathf.RoundToInt(fwd.z));
                Vector3 face = (Vector3)wallCell + new Vector3(0.5f, 0f, 0.5f) + fwd * 0.5f;   // (the middle of its face, at the floor)
                float hipsFrom = Vector3.Dot(pelvis.position - face, fwd);
                go.transform.position += fwd * (SitBack * Scale - hipsFrom);
                b.at = go.transform.position;
            }

            // the jewellery box
            var boxParts = new List<Renderer>();
            var shader = clothMat.shader;
            if (b.pose == Pose.OnBack)
            {
                // on its chest, clutched: on the chest bone, turned over onto its back (top out), its clasp toward the feet
                var at = Pivot(chest, "Box", new Vector3(0f, 0.15f, 0.13f));
                at.localRotation = Quaternion.Euler(90f, 0f, 0f);
                HiddenChest.Build(at, BoxHalfUp, shader, boxParts);
            }
            else if (b.pose == Pose.Propped)
            {
                // in its lap: on the thighs' tops, SitLap down them from the hips, between them, upright to the thighs, clasp to the knees
                Vector3 hips = (hip[0].position + hip[1].position) * 0.5f;
                Vector3 along = ((hip[0].rotation * Vector3.down) + (hip[1].rotation * Vector3.down)).normalized;
                Vector3 up = ((hip[0].rotation * Vector3.forward) + (hip[1].rotation * Vector3.forward)).normalized;
                var at = Pivot(root, "Box", Vector3.zero);
                at.position = hips + along * (SitLap * Scale) + up * (0.085f * Scale);
                at.rotation = Quaternion.LookRotation(along, up);
                HiddenChest.Build(at, BoxHalfUp, shader, boxParts);
            }
            else
            {
                // on the floor past its head, toward its reaching right arm, a little turned, clasp toward it
                Vector3 headMid = head.TransformPoint(new Vector3(0f, 0.12f, 0f));
                Vector3 length = go.transform.forward;   // (lying on its front, head away from its feet along its facing)
                Vector3 right = -go.transform.right;      // (its right: side +1, at -x)
                Vector3 p = headMid + length * (FaceAhead * Scale) + right * (-FaceIn * Scale);
                p.y = b.at.y;
                var at = Pivot(go.transform, "Box", Vector3.zero);
                at.position = p;
                at.rotation = Quaternion.LookRotation(-length, Vector3.up) * Quaternion.Euler(0f, FaceTurn * Mathf.Rad2Deg, 0f);
                at.localScale = Vector3.one * Scale;
                HiddenChest.Build(at, BoxHalfUp, shader, boxParts);
            }
            parts.AddRange(boxParts);

            b.go = go;
            b.parts = parts.ToArray();
            b.bounds = new Bounds(b.at + Vector3.up * 0.3f, Vector3.one * 0.6f);
            foreach (var r in b.parts) if (r != null) b.bounds.Encapsulate(r.bounds);
            b.sky = -1f; b.nextSky = 0f;
            b.own?.Dispose();
            b.own = new OwnMaterials();
            b.own.Take(b.parts);
        }
    }
}
