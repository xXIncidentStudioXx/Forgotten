using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forgotten.Player
{
    /// <summary>
    /// Things lying loose in the world: what a broken block or a knocked-down torch leaves, what's
    /// thrown out of the pack (the drop key, or a click outside the inventory's tablets), and
    /// anything that couldn't be put away.
    ///
    /// Each is a little copy of itself - a block a quarter the size of one, anything else its
    /// picture pushed out into a slab - lying still where it settles (since 2026-10-29), lit the way the
    /// torches are (dark where the sky can't reach). It falls, slides a little and settles; it burns
    /// up in lava and sinks slowly through water. Walk near and it's drawn to you and taken into the
    /// pack (or onto the making grid), if there's room; if there isn't, it stays where it is.
    /// Like stacks lying close together become one. Left lying five minutes, it's gathered into a bag on the ground (PlayerRemains.Bag - 2026-11-07), so nothing's ever lost but to lava or the bottom of the world.
    /// They're kept with the world (version 13). Only the player who dropped them sees them: they
    /// aren't shared with others playing in the same world.
    /// </summary>
    public class DroppedItems : MonoBehaviour
    {
        public static DroppedItems Instance { get; private set; }

        /// <summary>How long (seconds) a thing lies loose before it's gathered into a bag (PlayerRemains.Bag).</summary>
        public const float Lifetime = 300f;
        /// <summary>At most this many lie loose at once (past that the oldest is bagged).</summary>
        public const int Cap = 256;
        const float Radius = 0.13f, Gravity = -22f, PickupReach = 1.05f, PullReach = 2.6f, MergeReach = 0.7f;
        const float BlockSize = 0.26f, SlabSize = 0.42f;

        class Drop
        {
            public ItemStack item;
            public int glow;   // (how hot it's drawn, in eighths - 2026-11-22)
            public Vector3 pos, vel;
            public float age, pickupAt, spin, sky = -1f, nextSky, nextRoom;
            public float lift;   // (how far its look is raised so its lowest point is just on the ground - 2026-10-29)
            public bool resting, roomy = true;
            public GameObject go;
            public Transform look;
            public MeshRenderer renderer;
        }
        readonly List<Drop> drops = new List<Drop>();

        // how each kind of thing looks lying down (made once, kept while the world is)
        class Look { public Mesh mesh; public Material[] mats; public float scale; public Vector3 offset; }
        readonly Dictionary<(ItemKind, BlockType, int), Look> looks = new Dictionary<(ItemKind, BlockType, int), Look>();   // (the int: a tool's handle, Durability.Handle - 2026-10-27)
        readonly List<Object> made = new List<Object>();

        BlockWorld world;
        PlayerController player;
        float nextFind, nextMerge;
        MaterialPropertyBlock block;
        static readonly int SkyId = Shader.PropertyToID("_Sky");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        static DroppedItems Get()
        {
            if (Instance == null)
            {
                var go = new GameObject("Dropped Items");
                Instance = go.AddComponent<DroppedItems>();
            }
            return Instance;
        }

        void Awake() { if (Instance == null) Instance = this; }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var d in drops) if (d.go != null) Destroy(d.go);
            drops.Clear();
            foreach (var o in made) if (o != null) Destroy(o);
            made.Clear();
            looks.Clear();
        }

        /// <summary>Once a world starts: sets things up, and lays back down what was lying about when it was kept.</summary>
        public static void Begin(BlockWorld w)
        {
            var me = Get();
            me.world = w;
            PlayerRemains.Begin(w);   // (and your bodies, where you fell)
            TableStore.Begin(w);      // (and what was left on the crafting tables - 2026-10-27)
            var kept = WorldSave.Pending;
            if (kept == null || kept.drops.Count == 0) return;
            foreach (var k in kept.drops)
            {
                var it = Inventory.FromKeptItem(k.item);
                if (!it.IsEmpty) { me.Add(it, k.at, Vector3.zero, 0.5f); var d = me.drops[me.drops.Count - 1]; d.age = k.age; d.pickupAt = k.age + 0.5f; }   // (its time lying there goes on - it restarted on every load, 2026-10-30)
            }
            kept.drops.Clear();
        }

        /// <summary>The world's clock: food lying loose ripens these days (FoodState.Ripen - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod").</summary>
        public static void RipenFood(float days)
        {
            if (Instance == null) return;
            foreach (var d in Instance.drops) if (!d.item.IsEmpty && FoodState.Kept(d.item)) FoodState.Ripen(ref d.item, days, false);   // (its temperature its spot's own - HeatFood)
        }
        // ---- food lying loose takes on the temperature of its spot (2026-11-07 00:48, user: "ok droped food does not cook also have fat trun to tallow in heat"): looked over
        // every second - its own temperature a step toward the spot's every FoodState.TempStepEvery seconds (BodyHeat.AirStepAt: the air,
        // fires, torches, lava, special areas round it), frozen at Freezing and thawed at Comfortable as it is in your pack; and once it's
        // Scorching itself, cooked a step each CarriedHeat.CookEvery seconds of its spot's heat (Scorching 2x, Molten 4x) - meat on to
        // burnt, raw fat rendered to tallow - laid down again as what it's become
        float heatTick, heatSteps; int metalSeen = -1;
        readonly Dictionary<Drop, float> cooking = new Dictionary<Drop, float>();
        void HeatFood(float dt)
        {
            heatTick += dt;
            if (heatTick < 1f) return;
            float secs = heatTick; heatTick = 0f;
            heatSteps += secs / FoodState.TempStepEvery;
            int steps = Mathf.FloorToInt(heatSteps); heatSteps -= steps;
            int sc = CarriedHeat.StepCount, metalSteps = metalSeen < 0 ? 0 : Mathf.Max(0, sc - metalSeen); metalSeen = sc;
            int n = drops.Count;
            for (int i = 0; i < n; i++)
            {
                var d = drops[i];
                // hot metal lying out cools as it does carried, a step every FoodState.TempStepEvery - its glow fading with it, its look made again
                // each time it cools a level (2026-11-21 23:52; it kept its heat lying out till then)
                // (on the one clock hot metal cools by - CarriedHeat.StepCount - and drawn smooth between its levels, in eighths: 2026-11-22)
                if (!d.item.IsEmpty && FoodState.Heats(d.item) && (FoodState.HasTemp(d.item) || d.glow > 0))
                {
                    if (metalSteps > 0 && FoodState.HasTemp(d.item)) FoodState.Drift(ref d.item, 0, metalSteps);
                    int g = FoodState.GlowStep(d.item);
                    if (g != d.glow && d.renderer != null) { var hl = LookOf(d.item); if (hl != null && hl.mats != null) d.renderer.sharedMaterials = hl.mats; }
                    d.glow = g;
                    continue;
                }
                if (d.item.IsEmpty || !FoodState.Kept(d.item)) continue;
                int air = BodyHeat.AirStepAt(world, d.pos + Vector3.up * 0.2f);
                FoodState.Drift(ref d.item, air, steps);
                float rate = CarriedHeat.CookRate(air);
                if (rate <= 0f || FoodState.Frozen(d.item) || FoodState.Temp(d.item, air) < FoodState.CookAt || !BeastItems.Cooks(d.item)) { cooking.Remove(d); continue; }
                cooking.TryGetValue(d, out float c);
                c += secs * rate;
                if (c < CarriedHeat.CookEvery) { cooking[d] = c; continue; }
                cooking.Remove(d);
                int count = d.item.count, was = FoodState.Temp(d.item, air);
                var done = BeastItems.Cooked(d.item);
                done.count = count;
                FoodState.SetTemp(ref done, was);
                float age = d.age; var at = d.pos;
                Remove(i); i--; n--;
                Add(done, at, Vector3.zero, 0.3f);
                drops[drops.Count - 1].age = age;
            }
            if (cooking.Count > 0) { var gone = new List<Drop>(); foreach (var k in cooking.Keys) if (!drops.Contains(k)) gone.Add(k); foreach (var k in gone) cooking.Remove(k); }
        }

        /// <summary>The Toll rang: food lying loose whose stage has filled turns (FoodState.TollTurn - 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)); one turned to Spoiled Meat
        /// lies there as that.</summary>
        public static void AgeFood()
        {
            if (Instance == null) return;
            var me = Instance;
            int n = me.drops.Count;
            for (int i = 0; i < n; i++)
            {
                var d = me.drops[i];
                if (d.item.IsEmpty || !FoodState.Kept(d.item)) continue;
                var kind = d.item.kind;
                var aged = d.item;
                FoodState.TollTurn(ref aged);
                if (aged.kind == kind) { d.item = aged; continue; }
                // (another thing now - Spoiled Meat: laid down again in its place as that, its time lying there kept)
                float age = d.age; var at = d.pos;
                me.Remove(i); i--; n--;
                me.Add(aged, at, Vector3.zero, 0.3f);
                var nd = me.drops[me.drops.Count - 1]; nd.age = age;
            }
        }

        /// <summary>Puts something down loose in the world at a place, moving so (blocks a second);
        /// it can't be picked up for pickupDelay seconds.</summary>
        public static void Spawn(ItemStack s, Vector3 at, Vector3 velocity, float pickupDelay = 0.35f)
        {
            if (s.IsEmpty || BlockWorld.Instance == null) return;
            Get().Add(s.Doused, at, velocity, pickupDelay);
        }

        /// <summary>A broken block's or a knocked-down torch's leavings: popped up out of its cell.</summary>
        public static void Pop(ItemStack s, Vector3Int cell)
        {
            var at = (Vector3)cell + new Vector3(0.5f, 0.35f, 0.5f);
            var v = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2.5f, 3.5f), Random.Range(-1.2f, 1.2f));
            Spawn(s, at, v, 0.3f);
        }

        /// <summary>Thrown out of the hand: out in front of the eyes, the way they're looking.</summary>
        public static void Throw(ItemStack s, Transform eye)
        {
            if (eye == null) return;
            Vector3 f = eye.forward;
            var at = eye.position + f * 0.45f - Vector3.up * 0.3f;
            // (not into a wall: if there's one right in front, it's let go just in front of the face)
            var w = BlockWorld.Instance;
            if (w != null && w.IsSolid(Vector3Int.FloorToInt(at))) at = eye.position - Vector3.up * 0.3f;
            Spawn(s, at, f * 4.5f + Vector3.up * 1.6f, 1.5f);
        }

        /// <summary>What's lying about, for keeping with the world.</summary>
        public static void Keep(WorldSave s)
        {
            PlayerRemains.Keep(s);   // (your bodies, where you fell, go with it)
            TableStore.Keep(s);      // (and what's on the crafting tables)
            if (Instance == null) return;
            foreach (var d in Instance.drops)
                if (!d.item.IsEmpty) s.drops.Add(new WorldSave.KeptDrop { at = d.pos, item = Inventory.KeptItemOf(d.item), age = d.age });
        }

        void Add(ItemStack s, Vector3 at, Vector3 velocity, float pickupDelay)
        {
            if (drops.Count >= Cap) { var o = drops[0]; if (!o.item.IsEmpty) PlayerRemains.Bag(o.pos, o.item); Remove(0); }   // (the oldest: into a bag)
            var d = new Drop { item = s, pos = at, vel = velocity, pickupAt = pickupDelay, spin = Random.Range(0f, 360f) };
            d.go = new GameObject("Dropped " + s.Name);
            d.go.transform.SetParent(transform, false);
            d.go.transform.position = at;
            var lookGo = new GameObject("Look");
            d.look = lookGo.transform;
            d.look.SetParent(d.go.transform, false);
            var look = LookOf(s);
            var model = new GameObject("Model");
            model.transform.SetParent(d.look, false);
            model.transform.localScale = Vector3.one * look.scale;
            model.transform.localPosition = look.offset * look.scale;
            // (resting: its lowest point just on the ground, Radius under its middle - it lies still there since 2026-10-29)
            float low = look.mesh != null ? (look.offset.y + look.mesh.bounds.min.y) * look.scale : -0.5f * look.scale;
            d.lift = -Radius - low + 0.004f;
            model.AddComponent<MeshFilter>().sharedMesh = look.mesh;
            d.renderer = model.AddComponent<MeshRenderer>();
            d.renderer.sharedMaterials = look.mats;
            d.renderer.shadowCastingMode = ShadowCastingMode.Off;
            d.renderer.receiveShadows = true;
            drops.Add(d);
            Show(d, 0f);
        }

        void Remove(int i)
        {
            var d = drops[i];
            if (d.go != null) Destroy(d.go);
            drops.RemoveAt(i);
        }

        // ------------------------------------------------------------ every frame

        void Update()
        {
            if (world == null) world = BlockWorld.Instance;
            if (world == null || drops.Count == 0) return;
            if (player == null && Time.unscaledTime >= nextFind) { player = FindAnyObjectByType<PlayerController>(); nextFind = Time.unscaledTime + 1f; }
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;   // (paused)
            HeatFood(dt);
            var inv = Inventory.Instance;
            bool canTake = player != null && inv != null && !PlayerStats.Dead && !MainMenu.IsOpen && !LoadingScreen.Covering;
            Vector3 body = player != null ? player.transform.position + Vector3.up * 0.75f : Vector3.zero;

            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                if (d.go == null) { drops.RemoveAt(i); continue; }
                d.age += dt;
                if (d.pos.y < world.WorldFloorY - 8) { Remove(i); continue; }   // (out of the bottom of the world: gone)
                if (d.age >= Lifetime && (d.resting || d.age >= Lifetime + 60f)) { if (!d.item.IsEmpty) PlayerRemains.Bag(d.pos, d.item); Remove(i); continue; }   // (left lying: into a bag)
                var cell = Vector3Int.FloorToInt(d.pos);
                if (!world.IsChunkLoaded(BlockWorld.ChunkOf(cell))) continue;   // (its chunk's away: it waits there)

                // near you: drawn in, and taken
                if (canTake && d.age >= d.pickupAt)
                {
                    Vector3 to = body - d.pos;
                    float dist = to.magnitude;
                    if (dist < PullReach)
                    {
                        if (Time.time >= d.nextRoom) { d.roomy = inv.HasRoomFor(d.item); d.nextRoom = Time.time + 0.3f; }
                        if (d.roomy)
                        {
                            if (dist < PickupReach)
                            {
                                int left = inv.TakeIn(d.item);
                                if (left <= 0) { Remove(i); continue; }
                                d.item.count = left; d.roomy = false;
                            }
                            else
                            {
                                d.vel = Vector3.Lerp(d.vel, to / dist * 7f, 1f - Mathf.Exp(-dt * 9f));
                                d.pos += d.vel * dt;
                                d.resting = false;
                                Show(d, dt);
                                continue;
                            }
                        }
                    }
                }
                if (!Move(d, dt)) { Remove(i); continue; }
                Show(d, dt);
            }

            if (Time.time >= nextMerge) { nextMerge = Time.time + 0.5f; Merge(); }
        }

        // falls, slides and settles; false if it's gone (burnt up in lava)
        bool Move(Drop d, float dt)
        {
            var here = world.GetBlockType(Vector3Int.FloorToInt(d.pos));
            bool liquid = here != null && here.liquid;
            if (liquid && here.glows) return false;   // (lava: burnt up)
            if (d.resting)
            {
                if (Blocked(d.pos)) { PushUp(d); return true; }   // (a block put down where it lies: on top of it)
                if (Blocked(d.pos + Vector3.down * (Radius + 0.04f)) && !liquid) return true;   // (still held up)
                d.resting = false;
            }

            d.vel.y += (liquid ? Gravity * 0.12f : Gravity) * dt;
            if (liquid) d.vel *= Mathf.Exp(-dt * 4f);   // (sinking slowly through water)
            Vector3 p = d.pos;

            // across, one way then the other (bouncing a little off walls)
            float nx = p.x + d.vel.x * dt;
            if (Blocked(new Vector3(nx + Mathf.Sign(d.vel.x) * Radius, p.y, p.z))) d.vel.x *= -0.25f; else p.x = nx;
            float nz = p.z + d.vel.z * dt;
            if (Blocked(new Vector3(p.x, p.y, nz + Mathf.Sign(d.vel.z) * Radius))) d.vel.z *= -0.25f; else p.z = nz;

            // up and down
            float ny = p.y + d.vel.y * dt;
            if (d.vel.y <= 0f)
            {
                var foot = new Vector3(p.x, ny - Radius, p.z);
                if (Blocked(foot))
                {
                    var c = Vector3Int.FloorToInt(foot);
                    p.y = c.y + world.HeightOf(c) + Radius;
                    d.vel.y = d.vel.y < -4f ? -d.vel.y * 0.2f : 0f;   // (a little bounce if it came down hard)
                    float slide = Mathf.Exp(-dt * 12f);
                    d.vel.x *= slide; d.vel.z *= slide;
                    if (d.vel.y == 0f && d.vel.x * d.vel.x + d.vel.z * d.vel.z < 0.02f) { d.vel = Vector3.zero; d.resting = true; }
                }
                else p.y = ny;
            }
            else
            {
                if (Blocked(new Vector3(p.x, ny + Radius, p.z))) d.vel.y = 0f;
                else p.y = ny;
            }
            d.pos = p;
            if (Blocked(d.pos)) PushUp(d);
            return true;
        }

        // is this point inside something solid (the solid part of a short block's cell only)?
        bool Blocked(Vector3 p)
        {
            var c = Vector3Int.FloorToInt(p);
            if (!world.IsSolid(c)) return false;
            return p.y - c.y < world.HeightOf(c) - 0.001f;
        }

        // shut in (something put down where it lay): up onto the first free place above
        void PushUp(Drop d)
        {
            var c = Vector3Int.FloorToInt(d.pos);
            for (int k = 0; k < 8; k++, c += Vector3Int.up)
            {
                var at = new Vector3(d.pos.x, c.y + world.HeightOf(c) + Radius, d.pos.z);
                if (!Blocked(at) && !Blocked(at + Vector3.up * Radius)) { d.pos = at; d.vel = Vector3.zero; d.resting = false; return; }
            }
        }

        // lying still where it came to rest - on the ground, at the turn it landed at - and lit as its cell is (2026-10-29 02:29, user:
        // "make it so dropped items just sit on the floor no float or rotation"; they turned slowly and bobbed till then)
        void Show(Drop d, float dt)
        {
            d.go.transform.position = d.pos;
            d.look.localRotation = Quaternion.Euler(0f, d.spin, 0f);   // (spin: the random turn it was dropped at - it no longer turns)
            d.look.localPosition = new Vector3(0f, d.lift, 0f);        // (its lowest point just on the ground)
            if (Time.time < d.nextSky || world == null) return;
            d.nextSky = Time.time + 0.5f;
            var c = Vector3Int.FloorToInt(d.pos);
            float sky = Chunk.SkyAtWorld(world, c.x, c.y, c.z) / 255f;
            if (Mathf.Abs(sky - d.sky) < 0.004f) return;
            d.sky = sky;
            if (block == null) block = new MaterialPropertyBlock();
            d.renderer.GetPropertyBlock(block);
            block.SetFloat(SkyId, sky);
            d.renderer.SetPropertyBlock(block);
        }

        // like stacks lying close together become one
        void Merge()
        {
            for (int i = drops.Count - 1; i > 0; i--)
            {
                var a = drops[i];
                if (a.item.inside != null) continue;
                for (int j = i - 1; j >= 0; j--)
                {
                    var b = drops[j];
                    if (b.item.inside != null || !b.item.Same(a.item) || b.item.count + a.item.count > a.item.Max) continue;
                    if ((b.pos - a.pos).sqrMagnitude > MergeReach * MergeReach) continue;
                    b.item.count += a.item.count;
                    b.age = Mathf.Min(a.age, b.age);
                    b.pickupAt = Mathf.Min(b.pickupAt, b.age + Mathf.Max(0f, a.pickupAt - a.age));
                    Remove(i);
                    break;
                }
            }
        }

        // ------------------------------------------------------------ how they look

        static Shader litShader;
        static Shader Lit
        {
            get
            {
                if (litShader == null) litShader = Shader.Find("Forgotten/Torch Wood");
                if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
                return litShader;
            }
        }

        // how a thing held in the hand looks (PlayerModel: a block carried in the hand, 2026-10-23 02:45) - the same as
        // it does dropped: a block a little cube of its own faces
        public static bool LookFor(ItemStack s, out Mesh mesh, out Material[] mats)
        {
            mesh = null; mats = null;
            if (Instance == null || s.IsEmpty) return false;
            var l = Instance.LookOf(s);
            if (l == null || l.mesh == null) return false;
            mesh = l.mesh; mats = l.mats;
            return true;
        }

        /// <summary>Its dropped look, with its size and offset (its model drawn at offset * scale, scaled by scale) - for things shown
        /// lying in a campfire (2026-10-29 02:36).</summary>
        public static bool LookFor(ItemStack s, out Mesh mesh, out Material[] mats, out float scale, out Vector3 offset)
        {
            mesh = null; mats = null; scale = 1f; offset = Vector3.zero;
            if (Instance == null || s.IsEmpty) return false;
            var l = Instance.LookOf(s);
            if (l == null || l.mesh == null) return false;
            mesh = l.mesh; mats = l.mats; scale = l.scale; offset = l.offset;
            return true;
        }

        Look LookOf(ItemStack s)
        {
            var key = (s.kind, s.kind == ItemKind.Block ? s.block : null, Durability.LookOf(s));   // (a tool's handle - and a shovel's blade - 2026-10-27)
            if (looks.TryGetValue(key, out var l)) return l;
            // a cord of spider silk (2026-11-07 21:26 - SilkCord): the fiber one's model, in silk
            if (SilkCord.Is(s))
            {
                var pl = LookOf(SilkCord.Plain(s));
                l = pl == null ? null : new Look { mesh = pl.mesh, mats = SilkCord.Mats(pl.mats), scale = pl.scale, offset = pl.offset };
                looks[key] = l;
                return l;
            }
            // a skewer (2026-10-30 00:47): its stick's look with the meat's slice run onto it near its far end - Skewer (before the sharpened one's: a skewer is a
            // sharpened stick too since 00:58 - its plain look is the sharpened stick's, point and all)
            if (Skewer.Loaded(s))
            {
                var b = LookOf(Skewer.Plain(s));
                l = b;
                if (b != null && b.mesh != null && b.mats != null && b.scale > 0f)
                {
                    var join = new List<CombineInstance>();
                    var mats = new List<Material>(b.mats);
                    int verts = b.mesh.vertexCount;
                    for (int k = 0; k < b.mesh.subMeshCount; k++) join.Add(new CombineInstance { mesh = b.mesh, subMeshIndex = k, transform = Matrix4x4.identity });
                    // every piece on it, the first nearest the point, each a little further back (up to three - 2026-10-31)
                    float back = 0f;
                    for (int i = 0; i < Skewer.Count(s); i++)
                    {
                        var meatLook = LookOf(Skewer.Piece(s, i));
                        if (meatLook == null || meatLook.mesh == null || meatLook.mats == null) continue;
                        float ms = meatLook.scale * 0.8f / b.scale;
                        var onStick = Skewer.MeatOn(b.mesh.bounds, SharpStick.LongAxis(b.mesh), ms, meatLook.mesh.bounds, 0.88f, back - Skewer.Forward(Skewer.Piece(s, i), meatLook.mesh.bounds, ms));   // (a small cut further up the point - 19:43)   // (0.88 of a sharpened stick's mesh with its point in it - about the stick's own end, the point through the meat: 2026-10-30 01:31, "put it on the tip")
                        for (int k = 0; k < meatLook.mesh.subMeshCount; k++) join.Add(new CombineInstance { mesh = meatLook.mesh, subMeshIndex = k, transform = onStick });
                        for (int k = 0; k < meatLook.mesh.subMeshCount; k++) mats.Add(meatLook.mats[Mathf.Min(k, meatLook.mats.Length - 1)]);
                        verts += meatLook.mesh.vertexCount;
                        back += Skewer.Gap(meatLook.mesh.bounds, ms);
                    }
                    if (join.Count > b.mesh.subMeshCount)
                    {
                        var both = new Mesh { name = b.mesh.name + " (Skewer)" };
                        if (verts > 65000) both.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                        both.CombineMeshes(join.ToArray(), false, true);
                        both.RecalculateBounds();
                        made.Add(both);
                        l = new Look { mesh = both, mats = mats.ToArray(), scale = b.scale, offset = b.offset };
                    }
                }
                looks[key] = l;
                return l;
            }
            // a sharpened stick (2026-10-29 17:27): its stick's look with a whittled point on its end - SharpStick
            if (SharpStick.Is(s))
            {
                var plain = s; plain.uses = (byte)(plain.uses & ~SharpStick.Bit);
                var b = LookOf(plain);
                l = b != null && b.mesh != null ? new Look { mesh = SharpStick.WithPoint(b.mesh, b.mats != null && b.mats.Length > 0 ? b.mats[0] : null), mats = SharpStick.WithCarved(b.mats), scale = b.scale, offset = b.offset } : b;
                looks[key] = l;
                return l;
            }
            // a tool lashed with silk (2026-11-13, user: "Lets make it so silk rope able to be use for tools"): its plain look, its sheet's rope in silk - SilkLashing
            if (SilkLashing.Is(s))
            {
                var b = LookOf(SilkLashing.Plain(s));
                l = b != null && b.mesh != null ? new Look { mesh = b.mesh, mats = SilkLashing.Mats(b.mats), scale = b.scale, offset = b.offset } : null;
                looks[key] = l;
                return l;
            }
            // a tool on a spider's leg (2026-11-13 17:35, user: "Lets allow spider legs to be use as a stick for tools and show on model"): its
            // fallen-stick look with the leg's joints, on the leg's tile - SpiderHandle
            if (SpiderHandle.Is(s))
            {
                var b = LookOf(SpiderHandle.Plain(s));
                l = b != null && b.mesh != null ? new Look { mesh = SpiderHandle.Mesh(s, b.mesh), mats = SpiderHandle.Mats(b.mats), scale = b.scale, offset = b.offset } : null;
                looks[key] = l;
                return l;
            }
            try
            {
                if (s.kind == ItemKind.Block && s.block != null && s.block.lying != LyingShape.None) l = ModelLook(s.block);   // (rocks, flint: their little model)
                else if (SpiderLeg.Is(s)) l = LegLook(SpiderLeg.SizeOf(s.kind));   // (a spider leg: its own model, at the stick's size - 2026-11-07 21:37)
                else if (s.kind == ItemKind.SmallStick || s.kind == ItemKind.Stick || s.kind == ItemKind.LargeStick)
                    l = StickLook(s.kind == ItemKind.SmallStick ? 0 : s.kind == ItemKind.Stick ? 1 : 2, Durability.BirchStick(s));   // (a birch stick in its bark - 2026-11-28)   // (a stick: its model too, 2026-10-26)
                else if (s.kind == ItemKind.RopeFiber) l = FiberLook();   // (rope fiber: its bundle model, 2026-10-26)
                else if (s.kind == ItemKind.ShortRope) l = RopeLook();     // (short rope: its model, 2026-10-26)
                else if (s.kind == ItemKind.ShortString) l = StringLook(); // (short string: its thin cord, 2026-10-26)
                else if (s.kind == ItemKind.String) l = HankLook();        // (string: its little hank, 2026-10-26)
                else if (s.kind == ItemKind.LongString) l = LongHankLook(); // (long string: its bigger hank, 2026-10-26)
                else if (s.kind == ItemKind.Rope) l = CoilLook();          // (rope: its coil, 2026-10-26)
                else if (s.kind == ItemKind.LongRope) l = LongCoilLook();  // (long rope: its bigger coil, 2026-10-26)
                else if (s.kind == ItemKind.FlintAxe) l = AxeLook(Durability.HandleLook(s));
                else if (StoneHammer.Is(s.kind)) l = HammerLook(Durability.HandleLook(s));   // (the Stone Hammer - 2026-11-17 00:58; as the axe since 19:17)
                else if (WoodenTongs.Is(s.kind)) l = TongsLook(Durability.HandleLook(s));   // (Wooden Tongs - 2026-11-17 01:12)
                else if (s.kind == ItemKind.ScrapAxe) l = ScrapToolLook(ScrapAxeModel.Build(Durability.HandleLook(s)), Durability.HandleLook(s));   // (the Iron Scrap Axe and Shovel: their models - 2026-11-12)
                else if (s.kind == ItemKind.ScrapShovel) l = ScrapToolLook(ScrapShovelModel.Build(Durability.HandleLook(s)), Durability.HandleLook(s));
                else if (s.kind == ItemKind.ScrapSword) l = ScrapToolLook(ScrapSwordModel.Build(Durability.HandleLook(s)), Durability.HandleLook(s));   // (the Iron Scrap Sword - 2026-11-27)
                else if (s.kind == ItemKind.ScrapPickaxe) l = PickLook(Durability.HandleLook(s));   // (the scrap metal pickaxe: its model, 2026-10-31)       // (the flint axe: its model, 2026-10-26)
                else if (s.kind == ItemKind.Backpack) l = BackpackLook();  // (the backpack: its model, 2026-10-26 22:47)
                else if (s.kind == ItemKind.RopeBelt) l = BeltLook();      // (the rope belt: its model, 2026-10-26 23:47)
                else if (ClayLumpModel.Is(s.kind)) l = ClayLumpLook(s.kind);
                else if (BrickModel.Is(s.kind)) l = BrickLook(s.kind == ItemKind.FiredBrick);
                else if (ClayStick.Is(s.kind)) l = ClayStickLook(s.kind);   // (2026-11-22 21:22, user: "let make a clay stick")   // (the bricks - 2026-11-17 18:56)   // (a clay lump: its model, 2026-10-27; by size 2026-11-17)
                else if (s.kind == ItemKind.Shovel) l = ShovelLook(Durability.HandleLook(s), Durability.BirchBladed(s));   // (the wooden shovel: its model, 2026-10-27)
                else if (s.kind == ItemKind.FlintKnife) l = KnifeLook(Durability.HandleLook(s));   // (the flint knife: its model, 2026-10-26)
                else if (CrudeCloth.Is(s.kind)) l = ClothItemLook(s.kind);   // (the crude fiber cloth: its own item model - 2026-11-16; till then folded cloth, 2026-11-12)
                else if (s.kind == ItemKind.WovenFabric) l = FabricLook(); // (woven fiber fabric: its folded cloth, 2026-10-26)
                else if (s.kind == ItemKind.CutLog || s.kind == ItemKind.CutBirchLog) l = CutLogLook(s.kind == ItemKind.CutBirchLog);   // (cut logs, 2026-10-26)
                else if (s.kind == ItemKind.CrudePlank || s.kind == ItemKind.CrudeBirchPlank || CrudePlate.Is(s.kind)) l = PlankLook(s.kind == ItemKind.CrudeBirchPlank || (CrudePlate.Is(s.kind) && (s.uses & 1) != 0));   // (a birch piece a birch plank - 02:18)   // (crude wooden plate armour dropped: a plank, for now - 2026-11-14 01:12)
                else if (CampfireRigs.Is(s.kind)) l = new Look { mesh = CampfireRigs.RigMesh(CampfireRigs.RigOf(s.kind), false, (byte)(s.uses & 63)), mats = CampfireRigs.Mats(), scale = BlockSize * 1.5f, offset = new Vector3(0f, -0.5f, 0f) };   // (the spit roaster and smoker stick: their bundles of sticks, as the campfire's - 2026-11-02)
                else if (s.kind == ItemKind.Campfire) l = new Look { mesh = CampfireModel.BuildBundle(s.uses), mats = CampfireModel.BundleMats(), scale = BlockSize * 1.5f, offset = new Vector3(0f, -0.5f, 0f) };   // (a campfire: as an item its bundle of sticks and fiber, its foot on the ground - 2026-10-28 17:04)   // (crude planks, 2026-10-26)
                else if (s.kind == ItemKind.CrudeSquare || s.kind == ItemKind.CrudeBirchSquare) l = SquareLook(s.kind == ItemKind.CrudeBirchSquare);   // (plank squares, 2026-10-26)
                else if (s.kind == ItemKind.CrudeStick || s.kind == ItemKind.CrudeBirchStick) l = CrudeStickLook(s.kind == ItemKind.CrudeBirchStick);   // (crude large sticks, 2026-10-26)
                else if (s.kind == ItemKind.CrudeMediumStick || s.kind == ItemKind.CrudeBirchMediumStick) l = CrudeMediumStickLook(s.kind == ItemKind.CrudeBirchMediumStick);   // (crude medium sticks, 2026-10-26)
                else if (s.kind == ItemKind.CrudeShortStick || s.kind == ItemKind.CrudeBirchShortStick) l = CrudeShortStickLook(s.kind == ItemKind.CrudeBirchShortStick);   // (crude short sticks, 2026-10-26)
                else if (BoneModel.SizeOf(s.kind) >= 0) l = BoneLook(BoneModel.SizeOf(s.kind));   // (bones, 2026-10-29)
                else if (WoodenNeedle.Is(s.kind)) l = WoodenNeedleLook(s);   // (the Wooden Needle - 2026-11-15)
                else if (Sewing.Is(s.kind)) l = SewingLook(s);   // (the Crude Spool and the Sewing Kit - 2026-11-15)
                else if (BoneBitsModel.Is(s.kind)) l = BoneBitsLook(s.kind == ItemKind.BoneNeedle);   // (bone meal's heap, the bone needle - 2026-10-30 01:41)
                else if (BeastItems.IsMeatCut(s.kind)) l = MeatLook(s);   // (the crude cuts' models, 2026-10-29 18:15; smoked and dried too, 2026-11-02)
                else if (s.kind == ItemKind.SpoiledMeat) l = SpoiledLook();
                else if (s.kind == ItemKind.Egg) l = EggLook(s.uses == 1);
                // (an egg: its own model, raw or fried - 2026-11-03 16:29)   // (spoiled meat: its lump - 2026-10-30 03:22)
                else if (SilkModel.Is(s.kind)) l = SilkLook();   // (Spider Silk's wad - 2026-11-07 21:18)
                else if (CharcoalAshModel.Is(s.kind)) l = CharcoalAshLook(s);
                else if (ShieldModel.Is(s.kind)) l = ShieldLook(s.kind);   // (the crude shield - 2026-11-11)
                else if (WroughtIronIngot.Is(s.kind)) l = IngotLook();   // (the Wrought Iron Ingot - 2026-11-16)
                else if (RotIronPiece.Is(s.kind)) l = IronPieceLook(s.kind);   // (Rot Iron Thirds and Nuggets - 2026-11-17 00:39)
                else if (IngotMoldModel.Is(s.kind)) l = MoldLook(s);   // (the clay ingot mold - 2026-11-11 01:49)
                else if (CrucibleModel.Is(s.kind)) l = CrucibleLook(s);   // (the clay crucible - 2026-11-08 18:43)   // (charcoal's chunks, ash's heap - 2026-11-08 15:46)
                else if (SpiderChitinModel.Is(s.kind)) l = ChitinLook(SpiderChitinModel.Stage(s));
                else if (SpiderHeadModel.Is(s.kind)) l = HeadLook();   // (the spider's head - 2026-11-07 22:03)   // (a shard of the spider's shell - 2026-11-07 21:52)
                else if (TreeSeeds.Is(s.kind)) l = SeedLook(TreeSeeds.IsBirch(s.kind));   // (tree seeds: the little winged seed - 2026-10-30)
                else if (s.kind == ItemKind.Fat) l = FatLook(BeastItems.IsTallow(s), BeastItems.FatSize(s));   // (fat and tallow, 21:35; their sizes, 2026-10-30 01:48)
                // their own models, not a slab of their picture (2026-10-30 19:57, user: "Ok lets update item that have been dropped to use there model")
                else if (s.kind == ItemKind.Torch || s.kind == ItemKind.PutOutTorch || s.kind == ItemKind.UnlitTorch || s.kind == ItemKind.BurntTorch) l = TorchLook(s.kind, Durability.HandleLook(s));
                else if (s.kind == ItemKind.BurningPlank || s.kind == ItemKind.PutOutPlank || s.kind == ItemKind.BurntPlank) l = BurntPlankLook(s);
                else if (s.kind == ItemKind.Block && s.block != null && !s.block.cross) l = CubeLook(s.block);
                if (l == null) l = SlabLook(s);
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't make how a dropped {s.Name} looks: {e.Message}"); l = null; }
            if (l == null) l = PlainLook();
            if (FoodState.Kept(s) && (FoodState.Stage(s) > 0 || FoodState.Frozen(s))) l = Rotted(l, FoodState.Stage(s), FoodState.Frozen(s));   // (frozen frosted over too - 2026-11-06)   // (stale or rotten food's look gone off - 2026-10-30 03:44, user: "lets bake spoiling/rotting in to a texture overlay for there models")
            int heat = FoodState.GlowStep(s);   // (in eighths of a level - smooth between them, 2026-11-22)
            if (heat > 0) l = Heated(l, heat);   // (hot metal glowing, fading as it cools - 2026-11-21 21:52, RotOverlay.Hot)
            looks[key] = l;
            return l;
        }

        // a look glowing hot (2026-11-21 21:52): its materials' textures hot (RotOverlay.HotFor) and lit by themselves a little (_SelfLit: seen in
        // the dark, the hotter the more), the mesh as it is
        Look Heated(Look l, int heat)   // (heat in eighths of a level, 1 - 72, since 2026-11-22)
        {
            if (l == null || l.mats == null) return l;
            var mats = new Material[l.mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var m = l.mats[i];
                // (its texture is _BaseMap - the item shader has no _MainTex, so mainTexture is empty: found 2026-11-22, the held crucible wasn't hot)
                var tex = m == null ? null : (m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture) as Texture2D;
                var hot = RotOverlay.HotEighths(tex, heat);
                if (m == null || hot == null || hot == tex) { mats[i] = m; continue; }
                var r = new Material(m) { name = m.name + " (Hot " + heat + ")" };
                if (r.HasProperty("_BaseMap")) r.SetTexture("_BaseMap", hot);
                r.mainTexture = hot;
                if (r.HasProperty("_SelfLit")) r.SetFloat("_SelfLit", 0.85f * heat / 72f);
                made.Add(r);
                mats[i] = r;
            }
            return new Look { mesh = l.mesh, mats = mats, scale = l.scale, offset = l.offset };
        }

        // a look gone off (2026-10-30 03:44): its materials' textures stale or rotten (RotOverlay), the mesh as it is
        Look Rotted(Look l, int stage, bool frozen = false)
        {
            if (l == null || l.mats == null) return l;
            var mats = new Material[l.mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var m = l.mats[i];
                var tex = m != null ? m.mainTexture as Texture2D : null;
                var off = RotOverlay.For(tex, stage, frozen);
                if (m == null || off == null || off == tex) { mats[i] = m; continue; }
                var r = new Material(m) { name = m.name + (stage == 1 ? " (Stale)" : stage >= 2 ? " (Rotten)" : "") + (frozen ? " (Frozen)" : "") };
                if (r.HasProperty("_BaseMap")) r.SetTexture("_BaseMap", off);
                r.mainTexture = off;
                made.Add(r);
                mats[i] = r;
            }
            return new Look { mesh = l.mesh, mats = mats, scale = l.scale, offset = l.offset };
        }

        // a model's own picture sheet (its top, then a row a level up its sides - the meat, fat, bone meal, spoiled meat): Mat, without its
        // first-frame crop for tall textures (2026-10-30 03:44 - these sheets are taller than wide, and Mat would have shown only their bottom)
        Material SheetMat(Texture tex)
        {
            var m = Mat(tex, null);
            if (m != null && m.HasProperty("_BaseMap")) m.SetTextureScale("_BaseMap", Vector2.one);
            return m;
        }

        Material Mat(Texture tex, Texture bump)
        {
            var sh = Lit;
            if (sh == null) sh = Shader.Find("Sprites/Default");
            var m = new Material(sh) { name = "Dropped " + (tex != null ? tex.name : "Thing") };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (tex != null && tex.height > tex.width && m.HasProperty("_BaseMap"))   // (an animation's frames: just the first)
                m.SetTextureScale("_BaseMap", new Vector2(1f, tex.width / (float)tex.height));
            if (bump != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", bump);
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Sky")) m.SetFloat("_Sky", 1f);
            made.Add(m);
            return m;
        }

        Material FaceMat(Material face)
        {
            if (face == null) return null;
            Texture tex = face.mainTexture, bump = face.HasProperty("_BumpMap") ? face.GetTexture("_BumpMap") : null;
            // a grass side: the dirt drawn under its band (the side texture only holds the band)
            if (face.HasProperty("_HasUnder") && face.GetFloat("_HasUnder") > 0.5f && face.HasProperty("_UnderTex") && face.GetTexture("_UnderTex") != null)
            {
                tex = face.GetTexture("_UnderTex");
                bump = face.HasProperty("_UnderBump") ? face.GetTexture("_UnderBump") : null;
            }
            return tex != null ? Mat(tex, bump) : null;
        }

        // a block: a little cube (as tall as the block is), its sides, top and bottom as the block's
        Look CubeLook(BlockType b)
        {
            var side = FaceMat(b.MaterialForFace(0));
            if (side == null) return null;
            var top = b.topMaterial != null ? FaceMat(b.topMaterial) ?? side : side;
            var bottom = b.bottomMaterial != null ? FaceMat(b.bottomMaterial) ?? side : side;
            float h = b.liquid ? 1f : Mathf.Clamp(b.height, 0.05f, 1f);
            var mesh = b.door ? StairMesh(b, DoorShape.ItemQuads()) : b.stair ? StairMesh(b) : b.table ? StairMesh(b, TableShape.Quads) : b.box ? StairMesh(b, BoxShape.Quads) : b.furnace ? StairMesh(b, FurnaceShape.QuadsFor(0)) : b.anvil ? StairMesh(b, AnvilShapes.QuadsFor(b, 0)) : b.pane ? StairMesh(b, PaneShape.QuadsFor(0)) : CubeMesh(h, b.name);   // (a Glass Pane: its sheet, standing alone - 2026-11-20)   // (a Crude Furnace: its own shape, 2026-11-07)   // (a crafting table: its worktop on legs, 2026-10-27)   // (a stair: its own shape, 2026-10-26)
            // iron scrap ore and dirt: the rusted shards standing out of every face, as the block in the world has them (ChunkMesher.AddShards) -
            // a fourth part in the scrap's own material (2026-11-24 21:37, user: "lets update the item model to refelct the block")
            if (b.id == "iron_scrap_ore" || b.id == "iron_scrap_dirt")
            {
                var reg = world != null ? world.registry : (BlockWorld.Instance != null ? BlockWorld.Instance.registry : null);
                var scrap = reg != null ? reg.blocks.Find(x => x != null && x.id == "small_scrap") : null;
                var shardMat = scrap != null ? FaceMat(scrap.MaterialForFace(0)) : null;
                if (shardMat != null)
                {
                    var sharded = WithShards(mesh, b.id == "iron_scrap_ore" ? 0x5C2Au : 0x3D17u);
                    Object.Destroy(mesh);
                    made.Add(sharded);
                    return new Look { mesh = sharded, mats = new[] { side, top, bottom, shardMat }, scale = BlockSize, offset = Vector3.zero };
                }
            }
            made.Add(mesh);
            return new Look { mesh = mesh, mats = new[] { side, top, bottom }, scale = BlockSize, offset = Vector3.zero };   // (its foot just at the ground)
        }

        // the cube with iron scrap ore's shards on all six faces - ChunkMesher.AddShards' and ShardBox's own making (2 - 3 jagged bits a face, each
        // 2 - 4 sixteenths one way and 1 - 3 the other, standing 1 - 2 out, now and then a smaller one on it; the texture a sixteenth to a sixteenth,
        // u along the face's first axis, v its second), from one seed so every one looks the same; a fourth submesh
        static Mesh WithShards(Mesh cube, uint seed)
        {
            var v = new List<Vector3>(cube.vertices); var n = new List<Vector3>(cube.normals); var uv = new List<Vector2>(); cube.GetUVs(0, uv);
            var col = new List<Color>(cube.colors); var shards = new List<int>();
            const float U = 1f / 16f;
            var centre = new Vector3(0.5f, 0.5f, 0.5f);
            void Box(Vector3 lo, Vector3 hi, int f, uint h)
            {
                int back = f ^ 1; var size = hi - lo;
                for (int g = 0; g < 6; g++)
                {
                    if (g == back) continue;
                    Vector3Int nn = Chunk.Dirs[g];
                    Chunk.FaceAxes(nn, out var ga, out var gb);
                    float la = Mathf.Abs(Vector3.Dot(size, ga)), lb = Mathf.Abs(Vector3.Dot(size, gb));
                    h = h * 22695477u + 1u;
                    float u0 = ((h >> 9) % 12) / 16f, v0 = ((h >> 13) % 12) / 16f;
                    int i = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = Chunk.Corners[Chunk.FaceCorners[g, k]];
                        v.Add(lo + Vector3.Scale(c, size) - centre);
                        var fu = Chunk.FaceUVs[k];
                        uv.Add(new Vector2(u0 + fu.x * la, v0 + fu.y * lb));
                        n.Add(nn); col.Add(Color.black);
                    }
                    shards.Add(i); shards.Add(i + 1); shards.Add(i + 2); shards.Add(i); shards.Add(i + 2); shards.Add(i + 3);
                }
            }
            for (int f = 0; f < 6; f++)
            {
                Vector3Int d = Chunk.Dirs[f];
                Chunk.FaceAxes(d, out var ax, out var bx);
                uint h = seed * 2654435761u ^ (uint)(f * 40503 + 17); h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                int count = 2 + (int)(h & 1);
                Vector3 faceMid = centre + (Vector3)d * 0.5f;
                for (int s = 0; s < count; s++)
                {
                    h = h * 1664525u + 1013904223u;
                    int wa = 2 + (int)((h >> 8) % 3), wb = 1 + (int)((h >> 11) % 3), up = 1 + (int)((h >> 14) % 2);
                    if (((h >> 15) & 1) == 0) { int t = wa; wa = wb; wb = t; }
                    int ca = 2 + (int)((h >> 17) % (uint)(13 - wa)), cb = 2 + (int)((h >> 21) % (uint)(13 - wb));
                    Vector3 a0 = faceMid + (Vector3)ax * ((ca - 8) * U) + (Vector3)bx * ((cb - 8) * U);
                    Vector3 p1 = a0 + (Vector3)ax * (wa * U) + (Vector3)bx * (wb * U) + (Vector3)d * (up * U);
                    float e = 0.0007f * (s * 2 + 1);   // (a different hair grown on each, so overlapping bits never share a plane - 2026-11-24 21:45, user: "theres texter flikering on the ore")
                    Box(Vector3.Min(a0, p1) - Vector3.one * e, Vector3.Max(a0, p1) + Vector3.one * e, f, h);
                    if (((h >> 25) & 3) == 0 && wa >= 2 && wb >= 2)
                    {
                        Vector3 q0 = a0 + (Vector3)d * (up * U) + (Vector3)ax * U;
                        Vector3 q1 = q0 + (Vector3)ax * ((wa - 1) * U) + (Vector3)bx * U + (Vector3)d * U;
                        float e2 = 0.0007f * (s * 2 + 2);
                        Box(Vector3.Min(q0, q1) - Vector3.one * e2, Vector3.Max(q0, q1) + Vector3.one * e2, f, h >> 3);
                    }
                }
            }
            var mesh = new Mesh { name = cube.name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col);
            mesh.subMeshCount = 4;
            for (int sm = 0; sm < 3; sm++) mesh.SetTriangles(cube.GetTriangles(sm), sm);
            mesh.SetTriangles(shards, 3);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // a unit cube h tall standing on y = 0 (centred across); submeshes: sides, top, bottom
        static Mesh CubeMesh(float h, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>();
            var sides = new List<int>(); var top = new List<int>(); var bottom = new List<int>();
            float y0 = -0.5f, y1 = -0.5f + h;
            void Quad(List<int> to, Vector3 bl, Vector3 tl, Vector3 tr, Vector3 br, Vector3 normal, float vTop)
            {
                int i = v.Count;
                v.Add(bl); v.Add(tl); v.Add(tr); v.Add(br);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0f, vTop)); uv.Add(new Vector2(1f, vTop)); uv.Add(new Vector2(1f, 0f));
                for (int k = 0; k < 4; k++) { n.Add(normal); col.Add(Color.black); }   // (black: no fire glow)
                to.Add(i); to.Add(i + 1); to.Add(i + 2); to.Add(i); to.Add(i + 2); to.Add(i + 3);
            }
            // (each face wound clockwise as seen from outside; the sides cut down, not squashed)
            Quad(sides, new Vector3(-0.5f, y0, -0.5f), new Vector3(-0.5f, y1, -0.5f), new Vector3(0.5f, y1, -0.5f), new Vector3(0.5f, y0, -0.5f), Vector3.back, h);
            Quad(sides, new Vector3(0.5f, y0, 0.5f), new Vector3(0.5f, y1, 0.5f), new Vector3(-0.5f, y1, 0.5f), new Vector3(-0.5f, y0, 0.5f), Vector3.forward, h);
            Quad(sides, new Vector3(0.5f, y0, -0.5f), new Vector3(0.5f, y1, -0.5f), new Vector3(0.5f, y1, 0.5f), new Vector3(0.5f, y0, 0.5f), Vector3.right, h);
            Quad(sides, new Vector3(-0.5f, y0, 0.5f), new Vector3(-0.5f, y1, 0.5f), new Vector3(-0.5f, y1, -0.5f), new Vector3(-0.5f, y0, -0.5f), Vector3.left, h);
            Quad(top, new Vector3(-0.5f, y1, -0.5f), new Vector3(-0.5f, y1, 0.5f), new Vector3(0.5f, y1, 0.5f), new Vector3(0.5f, y1, -0.5f), Vector3.up, 1f);
            Quad(bottom, new Vector3(0.5f, y0, -0.5f), new Vector3(0.5f, y0, 0.5f), new Vector3(-0.5f, y0, 0.5f), new Vector3(-0.5f, y0, -0.5f), Vector3.down, 1f);
            var mesh = new Mesh { name = name + " Dropped" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(sides, 0); mesh.SetTriangles(top, 1); mesh.SetTriangles(bottom, 2);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // a stair (2026-10-26): its step and rise (StairShape, as it's put down facing +z), centred as the cube is; submeshes as
        // the cube's: sides, top, bottom
        static Mesh StairMesh(BlockType b, StairShape.Quad[] quads = null)   // (or any shape's quads: a crafting table's, 2026-10-27)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>();
            var sides = new List<int>(); var top = new List<int>(); var bottom = new List<int>();
            Vector3[] normals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            var centre = new Vector3(0.5f, 0.5f, 0.5f);
            foreach (var q in quads ?? StairShape.QuadsFor(b.stairFacing, b.stairUpsideDown))
            {
                int i = v.Count;
                v.Add(q.c0 - centre); v.Add(q.c1 - centre); v.Add(q.c2 - centre); v.Add(q.c3 - centre);
                uv.Add(q.u0); uv.Add(q.u1); uv.Add(q.u2); uv.Add(q.u3);
                for (int k = 0; k < 4; k++) { n.Add(normals[q.face]); col.Add(Color.black); }
                int tf = q.look > 0 ? q.look - 1 : q.face; var to = tf == 2 ? top : tf == 3 ? bottom : sides;   // (q.look: another face's texture - 2026-11-09)
                to.Add(i); to.Add(i + 1); to.Add(i + 2); to.Add(i); to.Add(i + 2); to.Add(i + 3);
            }
            var mesh = new Mesh { name = b.name + " Dropped" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(col);
            mesh.subMeshCount = 3;
            mesh.SetTriangles(sides, 0); mesh.SetTriangles(top, 1); mesh.SetTriangles(bottom, 2);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // rocks, a flint, a stick (BlockType.lying): their little model, as they lie on the ground, at
        // a dropped block's size, coloured from the block's texture
        Look ModelLook(BlockType b)
        {
            var mat = FaceMat(b.MaterialForFace(0));
            if (mat == null) return null;
            var mesh = LyingModels.ItemMesh(b.lying, b.lyingSize, b.name);
            if (mesh == null) return null;
            made.Add(mesh);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };   // (its foot just at the ground)
        }

        // a stick item (small, medium, large): its model, in the fallen stick's bark - smaller or bigger by its size
        // (the model is fitted to the cube, so the size is put back here). Null without the fallen stick block: a slab then.
        Look StickLook(int stickSize, bool birch = false)
        {
            var w = BlockWorld.Instance;
            // (a birch stick: the birch fallen stick block's bark - 2026-11-28)
            var bark = w != null && w.registry != null ? w.registry.blocks.Find(x => x != null && x.lying == LyingShape.Stick && (x.id == "birch_fallen_stick") == birch) : null;
            if (bark == null) return null;
            var mat = FaceMat(bark.MaterialForFace(0));
            if (mat == null) return null;
            var mesh = LyingModels.ItemMesh(LyingShape.Stick, stickSize, bark.name);
            if (mesh == null) return null;
            made.Add(mesh);
            float k = stickSize == 0 ? 0.55f : stickSize == 1 ? 1f : 1.25f;
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * k, offset = Vector3.zero };
        }

        // a spider leg (2026-11-07 21:37, user: "lets add spider legs as an item and model it works like sticks"): its model (SpiderLeg), fitted as a
        // stick's and drawn at the stick of its size's scale
        Look LegLook(int size)
        {
            var mesh = SpiderLeg.Build(size);
            if (mesh == null) return null;
            float k = size == 0 ? 0.55f : size == 1 ? 1f : 1.25f;
            return new Look { mesh = mesh, mats = new[] { Mat(SpiderLeg.Texture(), null) }, scale = BlockSize * 1.25f * k, offset = Vector3.zero };
        }

        // crude planks (2026-10-26): a rough hewn board (CrudePlankModel), in the cut logs' sheets
        Look PlankLook(bool birch)
        {
            var mesh = CrudePlankModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CrudePlankModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // crude plank squares (2026-10-26 21:12): half a plank (CrudeSquareModel), in the cut logs' sheets
        Look SquareLook(bool birch)
        {
            var mesh = CrudeSquareModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CrudeSquareModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // crude large sticks (2026-10-26 21:22): a strip cut along a plank (CrudeStickModel), in the cut logs' sheets
        Look CrudeStickLook(bool birch)
        {
            var mesh = CrudeStickModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CrudeStickModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };   // (at 1, as the regular sticks: its 20 sixteenths the Large Stick's length - 21:32)
        }

        // crude medium sticks (2026-10-26 21:30): half a crude large stick (CrudeMediumStickModel), in the cut logs' sheets
        Look CrudeMediumStickLook(bool birch)
        {
            var mesh = CrudeMediumStickModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CrudeMediumStickModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };   // (at 1: its 16 sixteenths the Medium Stick's length - 21:32)
        }

        // crude short sticks (2026-10-26 21:35): half a crude medium stick (CrudeShortStickModel), at 1 as the other crude sticks
        Look CrudeShortStickLook(bool birch)
        {
            var mesh = CrudeShortStickModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CrudeShortStickModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // cut logs (2026-10-26): a split quarter of a log (CutLogModel), in the log's or the birch's wood
        Look CutLogLook(bool birch)
        {
            var mesh = CutLogModel.Build();
            if (mesh == null) return null;
            var mat = Mat(CutLogModel.Texture(birch), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // woven fiber fabric (2026-10-26): its folded cloth (WovenFabricModel), at the rope fiber's size
        Look FabricLook()
        {
            var mesh = WovenFabricModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(WovenFabricModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // the flint knife (2026-10-26): its model (FlintKnifeModel), about as long as a medium stick lies
        Look KnifeLook(int handle)   // (handle: its handle's wood - a crude stick's shows, 2026-10-27)
        {
            var mesh = FlintKnifeModel.Build(handle);   // (a bone handle has its knuckles, 2026-10-30)
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(FlintKnifeModel.Texture(handle), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.75f, offset = Vector3.zero };
        }

        // the flint axe (2026-10-26): its model (FlintAxeModel), lying on its side - about as long as a large stick lies
        // the rope belt (2026-10-26 23:47): its loop of rope (RopeBeltModel), in the rope's texture
        Look BeltLook()
        {
            var mesh = RopeBeltModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(RopeBeltModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // the backpack (2026-10-26 22:47): its model (BackpackModel), standing on the ground
        Look BackpackLook()
        {
            var mesh = BackpackModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(BackpackModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // the wooden shovel (2026-10-27): its model (ShovelModel), lying flat - as long as the axe lies
        Look ShovelLook(int handle, bool birchBlade)   // (its blade's wood too, 01:09)
        {
            var mesh = ShovelModel.Build(handle);   // (a bone handle has its knuckles, 2026-10-30)
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(ShovelModel.Texture(handle, birchBlade), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }

        // a clay lump (2026-10-27): its model (ClayLumpModel), at a small rock's size
        Look ClayLumpLook(ItemKind k)
        {
            var mesh = ClayLumpModel.Build(k);   // (each size its own shape - 2026-11-17)
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(ClayLumpModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        Look ScrapToolLook(Mesh mesh, int handle)   // (the Iron Scrap Axe and Shovel, on the pick's sheet - 2026-11-12)
        {
            if (mesh == null) return null;
            made.Add(mesh);
            return new Look { mesh = mesh, mats = new[] { Mat(ScrapPickaxeModel.Texture(handle), null) }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }

        Look PickLook(int handle)   // (2026-10-31: as the axe's)
        {
            var mesh = ScrapPickaxeModel.Build(handle);
            if (mesh == null) return null;
            made.Add(mesh);
            return new Look { mesh = mesh, mats = new[] { Mat(ScrapPickaxeModel.Texture(handle), null) }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }

        Look AxeLook(int handle)   // (handle: its handle's wood - a crude stick's shows, 2026-10-27)
        {
            var mesh = FlintAxeModel.Build(handle);   // (a bone handle has its knuckles, 2026-10-30)
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(FlintAxeModel.Texture(handle), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }

        // long rope (2026-10-26): its bigger coil (LongRopeModel)
        Look LongCoilLook()
        {
            var mesh = LongRopeModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(LongRopeModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 1.15f, offset = Vector3.zero };
        }

        // rope (2026-10-26): its coil (RopeModel), as the short rope's look
        Look CoilLook()
        {
            var mesh = RopeModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(RopeModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // short rope (2026-10-26): its length of laid rope (ShortRopeModel), as the fiber's look
        Look RopeLook()
        {
            var mesh = ShortRopeModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(ShortRopeModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // short string (2026-10-26 20:47): its thin cord (ShortStringModel), in the short rope's texture, as the short rope's look
        Look StringLook()
        {
            var mesh = ShortStringModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(ShortStringModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // string (2026-10-26 20:54): its little hank of cord (StringModel), in the rope's texture
        Look HankLook()
        {
            var mesh = StringModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(StringModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // long string (2026-10-26 20:57): its bigger hank of cord (LongStringModel), in the rope's texture
        Look LongHankLook()
        {
            var mesh = LongStringModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(LongStringModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // rope fiber (2026-10-26): its bundle of straw strands (RopeFiberModel), in its own fibre texture
        Look FiberLook()
        {
            var mesh = RopeFiberModel.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(RopeFiberModel.Texture(), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.9f, offset = Vector3.zero };
        }

        // anything else (and standing grass): its inventory picture pushed out into a slab of pixels
        Look SlabLook(ItemStack s)
        {
            var inv = Inventory.Instance;
            var icon = inv != null ? inv.IconFor(s) : null;
            if (icon == null) return null;
            var art = ItemIcons.Readable(icon, 32);
            if (art == null) return null;
            made.Add(art);
            var mesh = ItemIcons.PixelSlab(art, 1.5f);
            if (mesh == null) return null;
            var cols = new Color[mesh.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            mesh.colors = cols;
            mesh.RecalculateTangents();   // (the lighting's bumps need them)
            made.Add(mesh);
            // (the slab spans 0 - 1 across and up: stood on its foot, centred)
            return new Look { mesh = mesh, mats = new[] { Mat(art, null) }, scale = SlabSize, offset = new Vector3(-0.5f, -0.3f, 0f) };
        }

        // ---- things whose models are built of parts (2026-10-30 19:57, user: "Ok lets update item that have been dropped to use there model" - the
        // torches, the burning planks, the test pickaxe and the rusted blade lay as a slab of their picture): the parts built as the hand builds
        // them, joined into one mesh (a submesh each, in its own material), turned to lie on their side, their longest side `length` long

        // the parts under root joined: every mesh but a flame's, turned by turn, centred, its longest side length long (scale); root destroyed
        Look Joined(Transform root, Quaternion turn, float length, string name)
        {
            var join = new List<CombineInstance>(); var mats = new List<Material>();
            var toRoot = root.worldToLocalMatrix;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                bool flame = false;
                for (var t = mf.transform; t != null && t != root; t = t.parent) if (t.name.Contains("Flame")) flame = true;   // (no flame on the ground)
                var mr = mf.GetComponent<MeshRenderer>();
                if (flame || mr == null) continue;
                for (int k = 0; k < mf.sharedMesh.subMeshCount; k++)
                {
                    join.Add(new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = k, transform = Matrix4x4.Rotate(turn) * toRoot * mf.transform.localToWorldMatrix });
                    var ms = mr.sharedMaterials;
                    mats.Add(ms != null && ms.Length > 0 ? ms[Mathf.Min(k, ms.Length - 1)] : null);
                }
            }
            Destroy(root.gameObject);
            if (join.Count == 0) return null;
            var mesh = new Mesh { name = name + " (Dropped)" };
            mesh.CombineMeshes(join.ToArray(), false, true);
            // centred across, and its colours black where its parts had none (no fire glow)
            var b = mesh.bounds; var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++) v[i] -= new Vector3(b.center.x, 0f, b.center.z);
            mesh.vertices = v;
            if (mesh.colors == null || mesh.colors.Length != v.Length) { var cols = new Color[v.Length]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.black; mesh.colors = cols; }
            mesh.RecalculateBounds();
            made.Add(mesh);
            float longest = Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z, 0.001f);
            return new Look { mesh = mesh, mats = mats.ToArray(), scale = length / longest, offset = Vector3.zero };
        }

        static Transform Workbench(string name) => new GameObject(name).transform;   // (at the world's origin, unturned: its parts built under it)

        // a torch (lit, put out or not lit yet; its stick - Durability.Handle): TorchModel's, lying on its side, no flame
        Look TorchLook(ItemKind kind, int handle)
        {
            var root = Workbench("Dropped Torch");
            TorchModel.Build(root, 1f, kind == ItemKind.Torch, kind == ItemKind.UnlitTorch, handle, kind == ItemKind.BurntTorch);   // (burnt down - 2026-11-04, user: "lets just make it a burnt down tourch")
            return Joined(root, Quaternion.Euler(0f, 0f, 90f), 0.24f, "Torch");
        }

        // a Burning Plank, put out or burnt: the crude plank's own model (and its wood) with its end burnt, as the hand holds it
        Look BurntPlankLook(ItemStack s)
        {
            bool birch = (s.uses & Durability.BirchBlade) != 0;
            var b = LookOf(ItemStack.Of(birch ? ItemKind.CrudeBirchPlank : ItemKind.CrudePlank, 1));
            if (b == null || b.mesh == null || b.mats == null) return null;
            bool burnt = s.kind == ItemKind.BurntPlank;
            var mesh = burnt ? PlayerModel.BurntShortMesh(b.mesh) : PlayerModel.BurntPlankMesh(b.mesh);
            var mats = burnt ? PlayerModel.BurntShortMats(b.mats, birch) : PlayerModel.BurntPlankMats(b.mats, birch);
            if (mesh == null || mats == null) return null;
            return new Look { mesh = mesh, mats = mats, scale = b.scale, offset = b.offset };
        }


        // a bone (2026-10-29 17:59): its model (BoneModel), in old ivory, its length its size's
        Look BoneLook(int size)
        {
            var mesh = BoneModel.Build(size);
            if (mesh == null) return null;
            var mat = Mat(BoneModel.Texture(size), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f, offset = Vector3.zero };   // (at the crude sticks' scale - 20:53, made like the sticks: its sixteenths theirs)
        }

        // bone meal and the bone needle (2026-10-30 01:41, user: "ok lets do a bone meal and bone needle model"): their models (BoneBitsModel) -
        // the needle in the bone's own sheet at the bones' scale (its sixteenths theirs), the heap of meal at the meat slices' (its pixels theirs)
        Look BoneBitsLook(bool needle)
        {
            var mesh = needle ? BoneBitsModel.BuildNeedle() : BoneBitsModel.BuildMeal();
            if (mesh == null) return null;
            var mat = needle ? Mat(BoneModel.Texture(), null) : SheetMat(BoneBitsModel.MealTexture());
            return new Look { mesh = mesh, mats = new[] { mat }, scale = needle ? BlockSize * 1.25f : 0.45f, offset = Vector3.zero };
        }

        // the Wooden Needle (2026-11-15): the Bone Needle's shape in the cut log's split wood, at the bone needle's scale
        Look WoodenNeedleLook(ItemStack s)
        {
            var mesh = WoodenNeedle.Build();
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { Mat(WoodenNeedle.Texture(s), null) }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // the crude fiber cloth's item models (2026-11-16 - ClothItemModel): the weave, the stitch cord and the dark of its openings, at the needles' scale
        Look ClothItemLook(ItemKind k)
        {
            var mesh = ClothItemModel.Build(k);
            if (mesh == null) return null;
            var t = ClothItemModel.Textures();
            return new Look { mesh = mesh, mats = new[] { Mat(t[0], null), Mat(t[1], null), Mat(t[2], null) }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // the Crude Spool and the Sewing Kit (2026-11-15): their model (Sewing) - the spool's wood, the wound string, the kit's needle - at the needles' scale
        Look SewingLook(ItemStack s)
        {
            var mesh = Sewing.MeshOf(s);
            if (mesh == null) return null;
            var t = Sewing.Textures(s);
            return new Look { mesh = mesh, mats = new[] { Mat(t[0], null), Mat(t[1], null), Mat(t[2], null) }, scale = BlockSize * 1.25f, offset = Vector3.zero };
        }

        // a crude cut of meat (2026-10-29 18:15): its model (MeatModel) - the chunk, the joint, the slab, a chicken's leg - in its meat's
        // texture, raw or cooked; 0.45 of its size in sixteenths (a joint about a third of a block long; 0.7 till 18:48, user: "Lets make them
        // smaller")
        Look MeatLook(ItemStack s)
        {
            int sp = BeastItems.LookOf(s), cut = BeastItems.Cut(s);   // (Spider Meat its own - 2026-11-07 22:12)
            var mesh = MeatModel.Build(sp, cut, MeatModel.ShapeOf(BeastItems.MeatStage(s)));   // (a slice of meat since 19:01; burnt, shrunk smaller - 2026-10-30 01:34; dried, a thin strip - 2026-11-02)
            if (mesh == null) return null;
            var mat = SheetMat(MeatModel.Texture(sp, BeastItems.MeatStage(s), cut));   // (raw, cooked, well done or burnt - 2026-10-30 01:22; smoked or dried - 2026-11-02)
            return new Look { mesh = mesh, mats = new[] { mat }, scale = 0.45f * MeatModel.SizeOf(sp, cut), offset = Vector3.zero };
        }

        // fat (2026-10-29 21:35): its model (FatModel) - a lumpy chunk, or tallow's little cake - at the meat slices' scale
        // a tree seed (2026-10-30): its model (TreeSeeds), at bone meal's scale
        Look SeedLook(bool birch)
        {
            var mesh = TreeSeeds.Build(birch);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { Mat(TreeSeeds.Texture(birch), null) }, scale = 0.45f, offset = Vector3.zero };
        }

        // spoiled meat (2026-10-30 03:22): its lump (SpoiledMeatModel), at the meat slices' scale
        Look SpoiledLook()
        {
            var mesh = SpoiledMeatModel.Build();
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(SpoiledMeatModel.Texture()) }, scale = 0.45f, offset = Vector3.zero };
        }

        Look FatLook(bool tallow, int size = 1)
        {
            var mesh = FatModel.Build(tallow, size);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(FatModel.Texture(tallow, size)) }, scale = 0.45f, offset = Vector3.zero };
        }

        // an egg (2026-11-03 16:29, user: "lets give the egg a model"): its model (EggModel) - the little egg lying on its side, or fried flat - at
        // the meat slices' scale
        Look EggLook(bool cooked)
        {
            var mesh = EggModel.Build(cooked);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(EggModel.Texture(cooked)) }, scale = 0.45f, offset = Vector3.zero };
        }

        // Spider Silk (2026-11-07 21:18, user: "Lets look at spider sting and give it a model"): its model (SilkModel) - the wad of silk, strands
        // trailing - at the meat slices' scale, as the egg
        // Charcoal and Ash (2026-11-08 15:46, user: "Lets make model for them"): their models (CharcoalAshModel) - three charred chunks, a low
        // heap of ash - at the meat slices' scale, as the silk
        // the Clay Crucible (2026-11-08 18:43): its model (CrucibleModel) as it is - unfired, fired, with metal in it - at the meat slices' scale
        // the Clay Ingot Mold (2026-11-11 01:49): its model (IngotMoldModel) as it is - unfired, fired, cast - at the crucible's scale
        // the Crude Shield (2026-11-11): its model (ShieldModel)
        Look ShieldLook(ItemKind kind)   // (any of the three sizes - 2026-11-12)
        {
            var mesh = ShieldModel.Build(kind);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(ShieldModel.Texture(kind)) }, scale = 0.9f, offset = Vector3.zero };
        }
        // the Wrought Iron Ingot (2026-11-16): its model (WroughtIronIngot), voxels as the mold's, at the mold's scale
        Look IngotLook()
        {
            var mesh = WroughtIronIngot.Build();
            if (mesh == null) return null;
            var mat = SheetMat(WroughtIronIngot.Sheet());
            if (mat != null && mat.HasProperty("_Metal")) mat.SetFloat("_Metal", WroughtIronIngot.Metal);   // (metallic - 2026-11-17, user: "ok lets make the igot metalic")
            return new Look { mesh = mesh, mats = new[] { mat }, scale = 0.45f, offset = Vector3.zero };
        }
        // Rot Iron Thirds and Nuggets (2026-11-17 00:39): cut from the ingot - its voxels, its scale, its shine
        Look IronPieceLook(ItemKind k)
        {
            var mesh = RotIronPiece.Build(k);
            if (mesh == null) return null;
            var mat = SheetMat(RotIronPiece.Sheet(k));
            // not shiny (2026-11-23 15:20, user: "ok lets make the rot iron not shiny"): rusted through, dull - no metal's highlights (TorchWood's _Metal 0);
            // the ingot's shine (WroughtIronIngot.Metal) till then. The Wrought Iron Ingot keeps its own (WroughtLook).
            if (mat != null && mat.HasProperty("_Metal")) mat.SetFloat("_Metal", 0f);
            // (the Rot Iron Ball at the rods' size too since 2026-11-18 17:18: its 40th voxels the crude sticks' pixel there)
            // (a plate or stick at scrap's size - its sixteenths as a scrap piece's, BlockSize x 1.25 x 1.25 - 2026-11-18 16:22; 0.45 till then, as the rest still)
            return new Look { mesh = mesh, mats = new[] { mat }, scale = RotIronPiece.PlateOrStick(k) || k == ItemKind.RotIronBall || k == ItemKind.RotIronChisel ? BlockSize * 1.25f * 1.25f : 0.45f   /* (the chisel at the rods' size and pixel - 2026-11-19 00:23) */, offset = Vector3.zero };
        }
        // the Stone Hammer (2026-11-17 00:58): its model (StoneHammer), with its handle's wood, at the axe's size - built as the axe is since 19:17
        Look HammerLook(int handle)
        {
            var mesh = StoneHammer.Build(handle);
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(StoneHammer.Texture(handle), null);
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }
        // Wooden Tongs (2026-11-17 01:12): their model (WoodenTongs) at the axe's size - built as the axe is since 20:49
        Look TongsLook(int handle)
        {
            var mesh = WoodenTongs.Build();
            if (mesh == null) return null;
            made.Add(mesh);
            var mat = Mat(WoodenTongs.Texture(handle), null);   // (their sticks' wood or bone - 21:02)
            return new Look { mesh = mesh, mats = new[] { mat }, scale = BlockSize * 1.25f * 0.85f, offset = Vector3.zero };
        }
        // the bricks (2026-11-17 18:56): their model (BrickModel), at the ingot's scale
        Look BrickLook(bool fired)
        {
            var mesh = BrickModel.Build();
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(BrickModel.Sheet(fired)) }, scale = 0.45f, offset = Vector3.zero };
        }
        // the clay sticks (2026-11-22 21:22, user: "let make a clay stick"): their model (ClayStick), at the rods' size - its 40th voxels the crude sticks' pixel there
        Look ClayStickLook(ItemKind k)
        {
            var mesh = ClayStick.Build(ClayStick.Size(k));   // (by size since 2026-11-25 12:53)
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(ClayStick.Sheet(k)) }, scale = BlockSize * 1.25f * 1.25f, offset = Vector3.zero };
        }
        Look MoldLook(ItemStack s)
        {
            var mesh = IngotMoldModel.Build(s);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(IngotMoldModel.Texture(s)) }, scale = 0.45f, offset = Vector3.zero };
        }
        Look CrucibleLook(ItemStack s)
        {
            var mesh = CrucibleModel.Build(s);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(CrucibleModel.Texture(s)) }, scale = 0.45f, offset = Vector3.zero };
        }
        Look CharcoalAshLook(ItemStack s)
        {
            var mesh = CharcoalAshModel.Build(s);   // (charcoal at its size - 16:06)
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(CharcoalAshModel.Texture(s)) }, scale = 0.45f, offset = Vector3.zero };
        }

        Look SilkLook()
        {
            var mesh = SilkModel.Build();
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(SilkModel.Texture()) }, scale = 0.45f, offset = Vector3.zero };
        }

        // Spider Chitin (2026-11-07 21:52, user: "Now lets do spider chitin"): its model (SpiderChitinModel) - a broken shard of the spider's shell,
        // in its own colours - at the meat slices' scale, as the silk
        Look ChitinLook(int stage)   // (whole, a half or a square - 22:00)
        {
            var mesh = SpiderChitinModel.Build(stage);
            if (mesh == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(SpiderChitinModel.Texture(stage)) }, scale = 0.45f, offset = Vector3.zero };
        }

        // the Spider Head (2026-11-07 22:03, user: "Ok now lets do a spiders head"): its model (SpiderHeadModel) - the spider's own head boxes in
        // its own skin - at half the spider's size (a hand's width across)
        Look HeadLook()
        {
            var mesh = SpiderHeadModel.Build();
            var skin = SpiderHeadModel.Skin();
            if (mesh == null || skin == null) return null;
            return new Look { mesh = mesh, mats = new[] { SheetMat(skin) }, scale = 0.5f, offset = Vector3.zero };
        }

        // nothing better to show: a plain grey lump
        Look PlainLook()
        {
            var tex = Texture2D.whiteTexture;
            var m = Mat(tex, null);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.45f, 0.43f, 0.4f, 1f));
            var mesh = CubeMesh(1f, "Thing");
            made.Add(mesh);
            return new Look { mesh = mesh, mats = new[] { m, m, m }, scale = BlockSize * 0.8f, offset = Vector3.zero };
        }
    }
}
