using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Campfires (2026-10-28 16:28, user: "Lets make a camp fire"; chose: made from sticks and fiber, "Light it, burns down", and
    /// light radius, light torches/planks, hurts to stand in). A teepee of sticks over a bed of ash standing on top of a block, in
    /// the air cell above it (CampfireModel). Placed unlit; lit with a Burning Plank or a lit torch held to it; while lit it burns
    /// its fuel down (seconds) and goes out when that's gone - sticks fed to it (right-click with one) add more. Lit, it gives a big
    /// warm light (shadowed, the nearest few), lights an unlit or put-out torch or a put-out Burning Plank held to it, and burns
    /// you if you stand in it. Knocked down (left-click) one never lit comes back as a Campfire; one that has burnt just scatters.
    /// Kept with the world (WorldSave.campfires, version 26). Made by BlockInteractor, next to the torches; not shared over the net yet.
    /// </summary>
    public class Campfires : MonoBehaviour
    {
        /// <summary>Seconds of burning a new campfire has (5 minutes).</summary>
        public const float StartFuel = 300f;
        /// <summary>The most it can hold (15 minutes).</summary>
        public const float MaxFuel = 900f;
        public Color lightColor = new Color(1f, 0.62f, 0.3f);
        public float lightRange = 15f;
        public float lightIntensity = 2.8f;
        [Min(0)] public int shadowedFires = 2;

        public class Fire
        {
            public GameObject go;
            public Light light;
            public bool lit;
            public bool burnt;     // has been lit at some time (charred)
            public float fuel;     // seconds of burning left
            public byte sticks;    // which sticks it was made of (CampfireModel.StickKind: two bits each)
            public float sky = -1f;
            public float shadow;
            public bool wantShadow;
            // its menu (2026-10-29 00:59, user: "lets have a crafting menu for the campfire"): since 02:10 (user: "lets just make the campfire a
            // 3x3 void inventory like the players and get rid of the side slots") a 3 x 3 of the pack's kind - each thing kept at its anchor
            // place, a big one spread over its shape (Inventory.ShapeOf) - holding what's to burn (fed in one at a time as it burns low, while
            // it's lit) and what's to cook (each done where it lies). It had nine one-thing places and three cooking places beside them
            public readonly ItemStack[] grid = new ItemStack[GridPlaces];
            public readonly ItemStack[] cook = new ItemStack[6];   // (the old cooking places, 00:59 - 02:10: only read from saves of then, and let fall)
            public readonly float[] cookT = new float[GridPlaces];   // (each anchor place's time over the flames)
            // what's in its 3 x 3, shown lying in it (2026-10-29 02:36, user: "lets also make it so items put in the campfire to burn are
            // shown in the camp fire"): `shown` what it was built for (ThingsHash), `things` their models
            public int shown = int.MinValue;
            public Transform things;
            // a Spit Roaster or Smoker Stick on it (2026-11-02 19:20 - CampfireRigs): which (CampfireRigs.None / Spit / Smoker), the meat on its
            // three places, and how long each has been on toward its next step
            public byte rig;
            public byte rigSticks;   // (which sticks the rig's made of - its item's uses, CampfireRigs.StickKind: 2026-11-02 20:36)
            public readonly ItemStack[] rack = new ItemStack[CampfireRigs.Places];
            public readonly float[] rackT = new float[CampfireRigs.Places];
            // the 2 x 2 in its fire pit (2026-11-08 03:59, user: "lets put a 4x4 grid in the fire on the right side for both camp and furnace ui" -
            // "i mean a 2x2", chose: real places): four places of one stack each, anything at all; nothing is done to what's there yet
            public readonly ItemStack[] pit = new ItemStack[PitPlaces];
            // (charring and ash - 2026-11-08 15:02, PitWork: how long each of its 2 x 2's places' wood has charred, and seconds burnt toward the next ash;
            // neither kept in the save)
            public readonly float[] pitT = new float[PitPlaces];
            public float ashT;
            // (2026-11-08 16:21, user: "Ok lets make charcoal the better fire fuel and make it make the flames hotter just internaly": seconds of
            // charcoal still burning in it - while there are, its fire is hotter (PitWork.CharcoalHeat): what it cooks, roasts, smokes and chars
            // goes faster. Nothing shows it. Not kept in the save)
            public float hotT;
            public float Heat => hotT > 0f ? PitWork.CharcoalHeat : 1f;
            /// <summary>Its heat tier, 0 - 9 (PitWork.Tier): the charcoal still burning in it - 2026-11-08 16:26.</summary>
            public int Tier => PitWork.Tier(lit, hotT, PitWork.CharcoalCampfireTier);   // (charcoal doesn't take it past 1 - 2026-11-08 17:41)
        }
        /// <summary>How far apart the things in it lie (a place of its 3 x 3 to the next, in blocks).</summary>
        const float ThingSpread = 0.17f;
        /// <summary>The things lying in it against their dropped size.</summary>
        const float ThingScale = 0.8f;
        /// <summary>Places of things to burn in its menu (3 x 3).</summary>
        public const int GridPlaces = 9;
        /// <summary>Its 3 x 3's side.</summary>
        public const int GridSide = 3;
        /// <summary>Places in the 2 x 2 in its fire pit (kept after its 3 x 3's, in the same list).</summary>
        public const int PitPlaces = 4;
        /// <summary>Seconds over the flames for one thing in it to be done.</summary>
        public const float CookTime = 8f;
        /// <summary>It took the next thing to burn from its menu when it had less than this left (seconds) - unused since 2026-11-02 19:17: it now eats what's in its menu till it's full.</summary>
        public const float FeedBelow = 30f;

        readonly Dictionary<Vector3Int, Fire> placed = new Dictionary<Vector3Int, Fire>();
        public static Campfires Instance { get; private set; }

        /// <summary>The world's clock: the food left in every campfire's 3 x 3 and on its rig ripens these days (FoodState.Ripen -
        /// 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod").</summary>
        public static void RipenFood(float days)
        {
            if (Instance == null) return;
            foreach (var f in Instance.placed.Values)
            {
                for (int k = 0; k < f.grid.Length; k++) FoodState.Ripen(ref f.grid[k], days);
                for (int k = 0; k < f.rack.Length; k++) FoodState.Ripen(ref f.rack[k], days);
                for (int k = 0; k < f.pit.Length; k++) FoodState.Ripen(ref f.pit[k], days);
            }
        }
        /// <summary>The Toll rang: the food left in every campfire's 3 x 3 and on its rig whose stage has filled turns (FoodState.TollTurn -
        /// 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)); each shows it as it's drawn again (ThingsHash).</summary>
        public static void AgeFood()
        {
            if (Instance == null) return;
            foreach (var f in Instance.placed.Values)
            {
                for (int k = 0; k < f.grid.Length; k++) FoodState.TollTurn(ref f.grid[k]);
                for (int k = 0; k < f.rack.Length; k++) FoodState.TollTurn(ref f.rack[k]);
                for (int k = 0; k < f.pit.Length; k++) FoodState.TollTurn(ref f.pit[k]);
            }
        }
        void Awake() { Instance = this; }   // (the 3D view of a fire's rig on its page, RigView3D, added here 2026-11-02 19:41 - 2026-11-03 00:30, went with it)
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var kept = WorldSave.Pending;
            if (kept != null && kept.campfires.Count > 0)
            {
                foreach (var f in kept.campfires)
                {
                    var fire = Put(f.at, f.lit, f.burnt, f.fuel, f.sticks);
                    // (what's in its menu - version 28)
                    for (int k = 0; f.grid != null && k < f.grid.Count && k < GridPlaces; k++) fire.grid[k] = Inventory.FromKeptItem(f.grid[k]);
                    for (int k = GridPlaces; f.grid != null && k < f.grid.Count && k < GridPlaces + PitPlaces; k++) fire.pit[k - GridPlaces] = Inventory.FromKeptItem(f.grid[k]);   // (its fire pit's 2 x 2, after them - 2026-11-08 03:59)
                    // (its Spit Roaster or Smoker Stick and the meat on it, kept in the old cooking places since 2026-11-02 - CampfireRigs; else
                    // anything in the old cooking places - saves from 00:59 - 02:10 - into the 3 x 3 if it fits, else let fall there)
                    bool rigged = CampfireRigs.Restore(fire, f.cook);
                    if (rigged) Build(f.at, fire);
                    for (int k = 0; !rigged && f.cook != null && k < f.cook.Count; k++)
                    {
                        var it = Inventory.FromKeptItem(f.cook[k]);
                        if (!it.IsEmpty && !Stow(fire.grid, it)) DroppedItems.Pop(it, f.at);
                    }
                }
                kept.campfires.Clear();
            }
        }

        /// <summary>Every campfire, for keeping with the world.</summary>
        public static void Keep(WorldSave s)
        {
            if (Instance == null) return;
            foreach (var kv in Instance.placed)
            {
                var grid = new List<WorldSave.KeptItem>(GridPlaces); var cook = CampfireRigs.Keep(kv.Value);   // (cook: its rig and the meat on it since 2026-11-02 - empty if it has none)
                foreach (var it in kv.Value.grid) grid.Add(Inventory.KeptItemOf(it));
                bool inPit = false; foreach (var it in kv.Value.pit) if (!it.IsEmpty) inPit = true;
                if (inPit) foreach (var it in kv.Value.pit) grid.Add(Inventory.KeptItemOf(it));   // (its fire pit's 2 x 2 after the 3 x 3, when there's anything in it - 2026-11-08 03:59)
                s.campfires.Add(new WorldSave.KeptFire { at = kv.Key, lit = kv.Value.lit, burnt = kv.Value.burnt, fuel = kv.Value.fuel, sticks = kv.Value.sticks, grid = grid, cook = cook });
            }
        }

        // ---- its hit box: what you aim at (round the teepee and its ash)
        public static readonly Vector3 HitCenter = new Vector3(0.5f, 0.3f, 0.5f), HitHalf = new Vector3(0.36f, 0.3f, 0.36f);   // (up to 0.6: the poles' tips, 23:16)

        public bool Has(Vector3Int cell) => placed.ContainsKey(cell);
        /// <summary>The warmth of the lit campfires round p (BodyHeat, 2026-10-29): up to 5 steps each, out to 6 blocks (BodyHeat's 21 steps since 15:55; 22 degrees before).</summary>
        // (2026-11-03 01:51, user: "ok lets make fires cooler so two could be used with out over heating": a fire's warmth close up is up to
        // +3.5 (it was +5), and fires side by side don't pile up past that - with two in a sealed hut (each warming the chunk 0.75 - ChunkHeat)
        // you're at +5 at most, Hot but not hurt)
        public const float CloseWarmth = 3.5f, CloseReach = 6f;
        // (hotter outside at heat tiers 3, 6 and 9 - 2026-11-08 16:26, PitWork.OutLevel: a level more is +1 close up and 1.5 blocks further,
        // and half again its pull on its chunk; fires side by side still don't pile up past the warmest one's close warmth)
        public const float WarmthPerLevel = 1f, ReachPerLevel = 1.5f, ChunkPerLevel = 0.5f;
        public float WarmthAt(Vector3 p)
        {
            float w = 0f, cap = 0f;
            foreach (var kv in placed)
            {
                if (!kv.Value.lit) continue;
                int lv = PitWork.OutLevel(kv.Value.Tier);
                float close = CloseWarmth + WarmthPerLevel * lv, reach = CloseReach + ReachPerLevel * lv;
                Vector3 c = (Vector3)kv.Key + new Vector3(0.5f, 0.3f, 0.5f);
                if ((c - p).sqrMagnitude >= reach * reach) continue;
                w += close * BodyHeat.Falloff(Vector3.Distance(c, p), reach);
                cap = Mathf.Max(cap, close);
            }
            return Mathf.Min(w, cap);   // (two fires close together warm you no more than standing at the warmest)
        }
        /// <summary>Adds <paramref name="each"/> for every lit one to the chunk it's in (ChunkHeat: fires warm their chunk over time).</summary>
        public void AddLitByChunk(Dictionary<Vector3Int, float> into, float each)
        {
            foreach (var kv in placed)
            {
                if (!kv.Value.lit) continue;
                var cc = new Vector3Int(kv.Key.x >> Chunk.Shift, kv.Key.y >> Chunk.Shift, kv.Key.z >> Chunk.Shift);
                into.TryGetValue(cc, out float had);
                into[cc] = had + each * (1f + ChunkPerLevel * PitWork.OutLevel(kv.Value.Tier));   // (more at heat tiers 3, 6, 9 - 2026-11-08 16:26)
            }
        }
        public bool IsLit(Vector3Int cell) => placed.TryGetValue(cell, out var f) && f.lit;
        public Fire At(Vector3Int cell) => placed.TryGetValue(cell, out var f) ? f : null;

        /// <summary>The nearest campfire the ray hits within maxDist.</summary>
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out float dist)
        {
            cell = default; dist = maxDist;
            bool found = false;
            foreach (var kv in placed)
            {
                Vector3 c = (Vector3)kv.Key + HitCenter;
                if (Torches.RayBox(origin, dir, c - HitHalf, c + HitHalf, out float t) && t < dist) { dist = t; cell = kv.Key; found = true; }
            }
            return found;
        }

        /// <summary>Puts down a new campfire (unlit, full of its first fuel) in an air cell over a block.</summary>
        /// sticks: what it was made of (the item's ItemStack.uses - CampfireModel.StickKind), so it's built of the same.
        public bool Place(Vector3Int cell, byte sticks)
        {
            if (placed.ContainsKey(cell)) return false;
            Put(cell, false, false, StartFuel, sticks);
            return true;
        }

        Fire Put(Vector3Int cell, bool lit, bool burnt, float fuel, byte sticks)
        {
            if (placed.TryGetValue(cell, out var old)) { if (old.go != null) Destroy(old.go); placed.Remove(cell); }
            var f = new Fire { lit = lit && fuel > 0f, burnt = burnt || lit, fuel = Mathf.Clamp(fuel, 0f, MaxFuel), sticks = sticks };
            placed[cell] = f;
            Build(cell, f);
            return f;
        }

        void Build(Vector3Int cell, Fire f)
        {
            if (f.go != null) Destroy(f.go);
            f.light = null;
            var go = new GameObject($"Campfire {cell.x},{cell.y},{cell.z}");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
            f.go = go;
            CampfireModel.Build(go.transform, f.lit, f.burnt, f.sticks);
            var world = BlockWorld.Instance;
            f.sky = world != null ? Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f : 1f;
            f.things = null;
            ShowThings(f);   // (what's in it lying in it - 02:36)
            CampfireModel.SetSky(go.transform, f.sky);
            if (!f.lit) return;
            var flame = TorchModel.BuildFlame(go.transform, new Vector3(0f, 0.04f, 0f), CampfireModel.FlameScale);
            var lgo = new GameObject("Light");
            lgo.transform.SetParent(go.transform, false);
            // (low in the fire, inside the teepee - under where the poles cross - so the poles stand between it and the world and throw their
            // own long shadows out across the ground round it: 2026-10-29 02:08, user: "the campfire probably should cast a shadow from
            // itself". It was at 0.7, over the poles' tips - in the bigger flame's middle - from 23:21, and 0.55 before)
            lgo.transform.localPosition = new Vector3(0f, 0.45f, 0f);   // (0.45 since 02:22, user: "wierd shady" - at 0.12 it lit the poles only from inside, black, and they threw great black wedges across the ground; now just over where they cross, lighting them from above, their shadows falling in under them)   // (0.12: the poles a good 0.15 off it - the shadow camera sees nothing nearer than its near plane, 0.1)
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = lightColor;
            l.range = lightRange;
            l.intensity = lightIntensity;
            l.shadows = LightShadows.None;
            l.shadowStrength = 0f;
            l.shadowNearPlane = 0.1f;
            lgo.AddComponent<TorchFlicker>().flame = flame;
            f.light = l;
            f.shadow = 0f;
            nextShadowPick = 0f;
        }

        /// <summary>Lights it (if it has fuel). False if there's none there, it's lit already, or it has nothing left to burn.</summary>
        public bool Kindle(Vector3Int cell)
        {
            if (!placed.TryGetValue(cell, out var f) || f.lit) return false;
            if (f.burnt) return false;   // (burnt down to its ash pile, it won't light again - 2026-10-29 02:49, user: "lets also make the ash pile smaller and unable to be relit")
            if (f.fuel <= 0f && TakeFuel(f, out float more, MaxFuel)) f.fuel = Mathf.Min(MaxFuel, more);   // (burnt out, with something to burn in its menu: that catches - 02:16)
            if (f.fuel <= 0f) return false;
            f.lit = true; f.burnt = true;
            Build(cell, f);
            return true;
        }

        /// <summary>Feeds it: seconds more fuel, up to MaxFuel. False if there's none there or it's full.</summary>
        public bool Feed(Vector3Int cell, float seconds)
        {
            if (!placed.TryGetValue(cell, out var f) || f.fuel >= MaxFuel - 1f) return false;
            f.fuel = Mathf.Min(MaxFuel, f.fuel + seconds);
            return true;
        }

        /// <summary>Sets a Spit Roaster or Smoker Stick on it (2026-11-02 - CampfireRigs). False if there's no fire there or it has one on.</summary>
        public bool SetRig(Vector3Int cell, byte rig, byte sticks = 0)
        {
            if (!placed.TryGetValue(cell, out var f) || f.rig != CampfireRigs.None || rig == CampfireRigs.None) return false;
            f.rig = rig; f.rigSticks = (byte)(sticks & 63);
            for (int k = 0; k < CampfireRigs.Places; k++) f.rackT[k] = 0f;
            if (f.go != null) ShowThings(f);
            return true;
        }
        /// <summary>Takes its rig off (the meat on it must be off first). False if it has none, or meat on it.</summary>
        public bool TakeRig(Vector3Int cell, out byte rig) => TakeRig(cell, out rig, out _);
        /// <summary>Takes its rig off, and which sticks it's made of (the item's uses).</summary>
        public bool TakeRig(Vector3Int cell, out byte rig, out byte sticks)
        {
            rig = CampfireRigs.None; sticks = 0;
            if (!placed.TryGetValue(cell, out var f) || f.rig == CampfireRigs.None) return false;
            foreach (var it in f.rack) if (!it.IsEmpty) return false;
            rig = f.rig; sticks = f.rigSticks; f.rig = CampfireRigs.None; f.rigSticks = 0;
            if (f.go != null) ShowThings(f);
            return true;
        }

        /// <summary>Takes it away; what it was given back (null if there's none). A Campfire item comes back only from one never lit.</summary>
        public bool Remove(Vector3Int cell, out bool wasFresh, out byte sticks)
        {
            wasFresh = false; sticks = 0;
            if (!placed.TryGetValue(cell, out var f)) return false;
            sticks = f.sticks;
            wasFresh = !f.burnt && !f.lit;
            if (f.go != null) Destroy(f.go);
            placed.Remove(cell);
            // (what was in its menu falls where it stood - 00:59; and its rig and the meat on it - 2026-11-02)
            foreach (var it in f.grid) if (!it.IsEmpty) DroppedItems.Pop(it, cell);
            if (f.rig != CampfireRigs.None) { var ri = ItemStack.Of(CampfireRigs.KindOf(f.rig), 1); ri.uses = f.rigSticks; DroppedItems.Pop(ri, cell); }
            foreach (var it in f.rack) if (!it.IsEmpty) DroppedItems.Pop(it, cell);
            foreach (var it in f.pit) if (!it.IsEmpty) DroppedItems.Pop(it, cell);   // (and what was in its fire pit's 2 x 2 - 2026-11-08 03:59)
            return true;
        }

        /// <summary>Campfires whose block is gone (or whose cell has filled) fall apart; the never-lit ones' cells go in fresh.</summary>
        public void RemoveUnsupported(BlockWorld world, List<KeyValuePair<Vector3Int, byte>> fresh)
        {
            gone.Clear();
            foreach (var kv in placed)
                if (!world.HasBlock(kv.Key - Vector3Int.up) || world.HasBlock(kv.Key)) gone.Add(kv.Key);
            foreach (var c in gone) { if (Remove(c, out bool wasFresh, out byte st) && wasFresh && fresh != null) fresh.Add(new KeyValuePair<Vector3Int, byte>(c, st)); }
            foreach (var kv in placed)
            {
                float sky = Chunk.SkyAtWorld(world, kv.Key.x, kv.Key.y, kv.Key.z) / 255f;
                if (Mathf.Abs(sky - kv.Value.sky) < 0.002f || kv.Value.go == null) continue;
                kv.Value.sky = sky;
                CampfireModel.SetSky(kv.Value.go.transform, sky);
            }
        }
        readonly List<Vector3Int> gone = new List<Vector3Int>();

        float nextShadowPick, burnTick;
        readonly List<Fire> byDistance = new List<Fire>();
        readonly List<Vector3Int> outNow = new List<Vector3Int>();

        void Update()
        {
            CampfireModel.RenderPending();   // (pictures asked for while the inventory was drawing - 23:21)
            CampfireRigs.RenderPending();   // (and the spit's and smoker's - 2026-11-02)
            // burning down: a second of fuel a second while lit; out when it's gone (the logs left charred)
            burnTick += WorldClock.Delta;   // (faster with time sped up, what's cooking too - 2026-11-07, WorldClock)
            if (burnTick >= 0.25f)
            {
                float dt = burnTick; burnTick = 0f;
                outNow.Clear();
                foreach (var kv in placed)
                {
                    var f = kv.Value;
                    if (!f.lit) continue;
                    f.fuel -= dt;
                    // it eats what's in its menu till it's full (2026-11-02 19:17, user: "lets make it eat fuel till it maxes out"): the first
                    // thing in its nine places that fits under MaxFuel whole goes on, again and again - nothing burnt for nothing. A big one that
                    // won't fit yet waits till it has burnt down enough (a cut log at 7 minutes left). It took the next thing only once it was
                    // under FeedBelow (00:59 - 19:17)
                    { if (f.fuel < 0f) f.fuel = 0f; while (TakeFuel(f, out float more, MaxFuel - f.fuel)) f.fuel += more; }
                    if (f.fuel <= 0f) { f.fuel = 0f; outNow.Add(kv.Key); continue; }
                    float hot = dt * f.Heat;   // (with charcoal burning, everything it does goes faster - 2026-11-08 16:21)
                    f.hotT = Mathf.Max(0f, Mathf.Min(f.hotT - dt, f.fuel));
                    Cook(f, hot);
                    PitWork.Char(f.pit, 0, PitPlaces, f.pitT, hot);   // (wood in its fire pit's 2 x 2 charring, and its fuel's ash - 2026-11-08 15:02)
                    PitWork.Ash(f.pit, 0, PitPlaces, ref f.ashT, dt);
                    CampfireRigs.Work(f, hot);   // (the spit roasting, the smoker smoking - 2026-11-02)
                }
                foreach (var c in outNow) { var f = placed[c]; f.lit = false; Build(c, f); }
                // what's in them, shown lying in them, when that has changed (put in, taken out, burnt, cooked - 02:36)
                foreach (var f in placed.Values)
                    if (f.go != null && ThingsHash(f) != f.shown) { ShowThings(f); CampfireModel.SetSky(f.go.transform, f.sky); }
            }
            // standing in a lit one burns
            var stats = PlayerStats.Instance;
            if (stats != null)
            {
                Vector3 p = stats.transform.position;
                foreach (var kv in placed)
                {
                    if (!kv.Value.lit) continue;
                    Vector3 c = (Vector3)kv.Key + new Vector3(0.5f, 0f, 0.5f);
                    if (Mathf.Abs(p.x - c.x) < 0.62f && Mathf.Abs(p.z - c.z) < 0.62f && p.y > c.y - 0.2f && p.y < c.y + 0.6f) { stats.InFire(); break; }
                }
            }
            // shadows: only the nearest few lit ones (each costs a redraw of the world six times a frame), fading in and out
            var cam = Camera.main;
            if (Time.time >= nextShadowPick && cam != null)
            {
                nextShadowPick = Time.time + 0.25f;
                byDistance.Clear();
                foreach (var f in placed.Values) { if (f.light != null) byDistance.Add(f); else f.wantShadow = false; }
                Vector3 p = cam.transform.position;
                byDistance.Sort((a, b) => (a.go.transform.position - p).sqrMagnitude.CompareTo((b.go.transform.position - p).sqrMagnitude));
                for (int i = 0; i < byDistance.Count; i++) byDistance[i].wantShadow = i < shadowedFires && (byDistance[i].go.transform.position - p).sqrMagnitude < lightRange * lightRange * 4f;
            }
            float step = Time.deltaTime / 0.6f;
            foreach (var f in placed.Values)
            {
                if (f.light == null) continue;
                float target = f.wantShadow ? 1f : 0f;
                if (f.shadow == target && (f.shadow > 0f) == (f.light.shadows != LightShadows.None)) continue;
                f.shadow = Mathf.MoveTowards(f.shadow, target, step);
                if (f.shadow > 0f)
                {
                    if (f.light.shadows == LightShadows.None) f.light.shadows = LightShadows.Hard;
                    f.light.shadowStrength = Mathf.SmoothStep(0f, 1f, f.shadow);
                }
                else f.light.shadows = LightShadows.None;
            }
        }

        // ---- what's in its 3 x 3, lying in it (2026-10-29 02:36): each thing once (not the whole stack), as it looks dropped but a little
        // smaller, laid out as its menu is - its place's spot in a 3 x 3 under the teepee, 0.17 apart (the far row of the menu the far side
        // of the fire; a big one at the middle of the places it covers), each at its own turn. Lit, they lie on the ground under the
        // flames; put out, on the ash heap. They cast no shadows (the flame's light is right over them).
        static int ThingsHash(Fire f)
        {
            if (DroppedItems.Instance == null) return int.MinValue + 1;   // (no looks yet: tried again next tick)
            int h = f.burnt && !f.lit ? 7 : 3;
            h = h * 31 + CampfireRigs.Hash(f);   // (its rig and the meat on it - 2026-11-02)
            for (int k = 0; k < GridPlaces; k++)
            {
                var s = f.grid[k];
                h = h * 31 + (s.IsEmpty ? 0 : System.HashCode.Combine(s.kind, s.block, Durability.LookOf(s)));
            }
            return h == int.MinValue ? 1 : h;
        }

        void ShowThings(Fire f)
        {
            if (f.things != null) { f.things.gameObject.SetActive(false); Destroy(f.things.gameObject); }
            f.things = null;
            f.shown = ThingsHash(f);
            if (DroppedItems.Instance == null) { f.shown = int.MinValue; return; }   // (asked again next tick)
            if (f.go == null) return;
            Transform root = null;
            bool onAsh = f.burnt && !f.lit;
            for (int k = 0; k < GridPlaces; k++)
            {
                var s = f.grid[k];
                if (s.IsEmpty || !DroppedItems.LookFor(s, out var mesh, out var mats, out float scale, out var offset)) continue;
                var fp = Foot(s, k) ?? new[] { k };
                float cx = 0f, cz = 0f;
                foreach (int c in fp) { cx += c % GridSide - 1; cz += 1 - c / GridSide; }
                cx /= fp.Length; cz /= fp.Length;
                float x = cx * ThingSpread, z = cz * ThingSpread;
                float sc = scale * ThingScale;
                float low = (offset.y + mesh.bounds.min.y) * sc;
                float ground = onAsh ? CampfireModel.AshHeight(x, z) : 0f;
                var rot = Quaternion.Euler(0f, k * 67f + 23f, 0f);
                if (root == null) { root = new GameObject("Things").transform; root.SetParent(f.go.transform, false); }
                var go = new GameObject("Model");   // ("Model": told the sky as the fire is - CampfireModel.SetSky)
                go.transform.SetParent(root, false);
                go.transform.localPosition = new Vector3(x, ground - low + 0.002f, z) + rot * (offset * sc);
                go.transform.localRotation = rot;
                go.transform.localScale = Vector3.one * sc;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = true;
            }
            // its Spit Roaster or Smoker Stick, and the meat on it (2026-11-02 - CampfireRigs)
            if (f.rig != CampfireRigs.None)
            {
                if (root == null) { root = new GameObject("Things").transform; root.SetParent(f.go.transform, false); }
                CampfireRigs.Show(f, root);
            }
            f.things = root;
        }

        // the first thing in its nine places that burns: one of it taken, and how long it burns
        /// <summary>One of the first thing in its 3 x 3 that burns and adds no more than `room` seconds (so the fire isn't overfilled).</summary>
        static bool TakeFuel(Fire f, out float seconds, float room)
        {
            seconds = 0f;
            for (int k = 0; k < GridPlaces; k++)
            {
                float s = FuelOf(f.grid[k]);
                if (s <= 0f || s > room + 0.01f) continue;
                if (f.grid[k].kind == ItemKind.Charcoal) f.hotT += s;   // (charcoal on: the fire hotter while it burns - 2026-11-08 16:21)
                if (--f.grid[k].count <= 0) f.grid[k] = default;
                seconds = s;
                return true;
            }
            return false;
        }

        // cooking, while it burns: each thing in its 3 x 3 that cooks is done after CookTime over the flames, one of the stack at a time -
        // what it becomes put back in the 3 x 3 (where it was, if that was the last of it; else wherever it fits, or onto one like it). With
        // no room for it, it waits, done, till there is
        static void Cook(Fire f, float dt)
        {
            for (int k = 0; k < GridPlaces; k++)
            {
                var done = CookResult(f.grid[k]);
                if (done.IsEmpty) { f.cookT[k] = 0f; continue; }
                f.cookT[k] += dt;
                if (f.cookT[k] < CookTime) continue;
                var was = f.grid[k];
                if (--f.grid[k].count <= 0) f.grid[k] = default;
                if (Stow(f.grid, done, k)) { f.cookT[k] = 0f; continue; }
                f.grid[k] = was;               // (no room: back as it was, done the moment there is)
                f.cookT[k] = CookTime;
            }
        }

        // ---- its 3 x 3, as the pack's: a thing kept at its anchor place (k: 0 .. 8, left to right, top to bottom), a big one spread over its
        // shape from there
        /// <summary>The places s would take with its anchor at k (null if it would run off the 3 x 3).</summary>
        public static int[] Foot(ItemStack s, int k)
        {
            var shape = Inventory.ShapeOf(s);
            if (shape == null) return new[] { k };
            int col = k % GridSide, row = k / GridSide;
            var cells = new int[shape.Length];
            for (int i = 0; i < shape.Length; i++)
            {
                int c = col + shape[i].x, r = row + shape[i].y;
                if (c < 0 || c >= GridSide || r < 0 || r >= GridSide) return null;
                cells[i] = r * GridSide + c;
            }
            return cells;
        }
        /// <summary>Which anchor place covers each place (-1: none, or its own).</summary>
        public static int[] Cover(ItemStack[] grid)
        {
            var cover = new int[GridPlaces];
            for (int k = 0; k < GridPlaces; k++) cover[k] = -1;
            for (int k = 0; k < GridPlaces; k++)
            {
                if (grid[k].IsEmpty) continue;
                var fp = Foot(grid[k], k);
                if (fp == null) continue;
                foreach (int c in fp) if (c != k) cover[c] = k;
            }
            return cover;
        }
        /// <summary>Is there room for s with its anchor at k?</summary>
        public static bool Fits(ItemStack[] grid, int[] cover, ItemStack s, int k)
        {
            if (!Burns(s)) return false;   // (only fuel goes in - 2026-10-31 18:54, user: "lets also limit what can be put in a campfire to fuel")
            var fp = Foot(s, k);
            if (fp == null) return false;
            foreach (int c in fp) if (!grid[c].IsEmpty || cover[c] >= 0) return false;
            return true;
        }
        /// <summary>Puts s in the 3 x 3: onto one like it with room first, then the first place it fits (first at `first`, if given). False
        /// if it won't all go in (then nothing is changed).</summary>
        public static bool Stow(ItemStack[] grid, ItemStack s, int first = -1)
        {
            if (s.IsEmpty) return true;
            for (int k = 0; k < GridPlaces; k++)
                if (!grid[k].IsEmpty && grid[k].Same(s) && grid[k].count + s.count <= grid[k].Max) { grid[k].count += s.count; return true; }
            var cover = Cover(grid);
            if (first >= 0 && Fits(grid, cover, s, first)) { grid[first] = s; return true; }
            for (int k = 0; k < GridPlaces; k++) if (Fits(grid, cover, s, k)) { grid[k] = s; return true; }
            return false;
        }

        /// <summary>Can it go in a campfire's 3 x 3 - does it burn (FuelOf)? Only fuel goes in (2026-10-31 18:54, user: "lets also limit what
        /// can be put in a campfire to fuel"): raw meat, eggs, raw fat, torches and put-out planks are no longer cooked or lit there - they're
        /// held to the lit fire instead (right-click), and meat goes over it on a skewer. Anything already in a fire from before still cooks.</summary>
        public static bool Burns(ItemStack s) => FuelOf(s) > 0f;

        /// <summary>What one of it comes out as, done over a campfire (empty: it doesn't cook): raw meat cooked, a raw egg cooked (BeastItems);
        /// an unlit or put-out torch lit; a put-out Burning Plank burning again (its wood and what's left of it kept).</summary>
        public static ItemStack CookResult(ItemStack s)
        {
            if (s.IsEmpty) return default;
            if (BeastItems.Cooks(s)) return BeastItems.Cooked(s);
            if (s.kind == ItemKind.UnlitTorch || s.kind == ItemKind.PutOutTorch) { var t = s.With(1); if (t.kind == ItemKind.PutOutTorch) t.uses |= Torches.OnceOut; if (Torches.InGrace) t.uses |= Torches.Tomorrow; t.kind = ItemKind.Torch; return t; }   // (a put-out one marked relit - Torches.OnceOut, 2026-11-04)
            if (s.kind == ItemKind.PutOutPlank) { var t = s.With(1); t.kind = ItemKind.BurningPlank; return t; }
            return default;
        }

        /// <summary>Seconds a thing burns in a campfire's menu (0: it doesn't): the sticks as when fed by hand (StickFuel), and the
        /// rest of the wood - a crude plank 4 minutes, a crude plank square 2, a cut log 8, a burnt plank 1 - and a rope fiber 15 s.</summary>
        public static float FuelOf(ItemStack s)
        {
            if (s.IsEmpty) return 0f;
            if (Skewer.Loaded(s)) return 0f;   // (a stick with meat on it isn't burnt - 2026-10-30 00:47, Skewer)
            float st = StickFuel(s.kind);
            if (st > 0f) return st;
            switch (s.kind)
            {
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: return 240f;
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: return 120f;
                case ItemKind.CutLog: case ItemKind.CutBirchLog: return 480f;
                case ItemKind.BurntPlank: return 60f;
                case ItemKind.Charcoal: return PitWork.CharcoalFuel(s);   // (by its size since 16:06 - small 4 minutes, medium 8, large 12 since 16:21; 2 / 4 / 6 16:06 - 16:21; 6 for all 15:02 - 16:06 - PitWork)
                case ItemKind.BurntTorch: return 180f;   // (charred, it burns long and low, as charcoal does: 3 minutes - 2026-11-03 20:32)
                case ItemKind.RopeFiber: return 15f;
                case ItemKind.Fat: return BeastItems.IsTallow(s) ? 180f * BeastItems.FatScale(s) : 0f;   // (tallow, 3 minutes - 21:35; raw fat renders first, it doesn't burn; by its size since 01:48 - small 1.5 min, large 5.25)
                default: return 0f;
            }
        }

        /// <summary>Seconds of burning a stick adds when fed to a campfire (0: not a stick): a fallen stick small 1, medium 2,
        /// large 3 minutes; a crude stick, hewn and drier, short 2, medium 3, long 4.</summary>
        public static float StickFuel(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.SmallStick: return 60f;
                case ItemKind.Stick: return 120f;
                case ItemKind.LargeStick: return 180f;
                case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick: return 120f;
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return 180f;
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return 240f;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// The look of a campfire: three sticks leant together in a teepee over a bed of grey ash, a block's floor across at its widest
    /// - the sticks boxes in the cut logs' sheet (CutLogModel.Texture: split wood along them, end grain at their ends), as the crude
    /// sticks are. Burnt (lit before, out now) the sticks are charred dark. Its fire is the torch's flame (TorchModel.BuildFlame),
    /// bigger. Origin at the middle of the cell's floor.
    /// </summary>
    public static class CampfireModel
    {
        /// <summary>The flame's size against the torch's (its four flip-book planes - 0.37 tall at 1).</summary>
        public const float FlameScale = 2.4f;   // (bigger since 2026-10-28 23:21, user: "lets make the fire biiger for the camp fire" - 0.89 tall, over the poles' tips; was 1.55)
        static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>(), bundles = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>();
        static Material wood, birchWood, bark, ash, birchBark;   // (birchBark: a fallen birch stick's - 2026-11-28)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { meshes.Clear(); bundles.Clear(); icons.Clear(); pending.Clear(); failed.Clear(); outMesh = null; charEnd = null; ashBed = null; ashTex = null; charTex = null; fiber = null; wood = birchWood = bark = ash = birchBark = null; }

        // ---- its sticks are the ones it was made of (2026-10-28 18:39, user: "Lets have the campfire model respect the stick textures
        // use in it"): the item keeps them in ItemStack.uses, two bits a stick (the first stick's lowest) - 0 a (fallen) Medium Stick,
        // its bark; 1 a Crude Medium Stick, the cut log's wood; 2 a Crude Birch Medium Stick, the birch's - and so does the placed fire.
        /// <summary>A stick's kind for its look (0 bark, 1 crude, 2 crude birch).</summary>
        public static int StickKind(ItemKind k) => k == ItemKind.CrudeMediumStick ? 1 : k == ItemKind.CrudeBirchMediumStick ? 2 : 0;
        /// <summary>A stick's kind for its look, and 3 for a fallen birch stick (its bark - 2026-11-28).</summary>
        public static int StickKind(ItemStack s) => Durability.BirchStick(s) ? 3 : StickKind(s.kind);
        static int KindOf(byte sticks, int k) => (sticks >> (2 * k)) & 3;   // (3: a fallen birch stick's bark - 2026-11-28)

        static void Materials()
        {
            if (wood != null) return;
            var lit = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var tex = CutLogModel.Texture(false);
            wood = new Material(lit) { name = "Campfire Sticks" };
            if (wood.HasProperty("_BaseMap")) wood.SetTexture("_BaseMap", tex);
            wood.mainTexture = tex;
            if (wood.HasProperty("_Glow")) wood.SetFloat("_Glow", 0f);
            if (wood.HasProperty("_Sky")) wood.SetFloat("_Sky", 1f);
            birchWood = WithTex(wood, CutLogModel.Texture(true), "Campfire Birch Sticks");
            // (a fallen stick's bark: the lying stick block's own tile, as the dropped stick is drawn - 32 across, grain along u)
            Texture barkTex = null;
            var bw = BlockWorld.Instance;
            var sb = bw != null && bw.registry != null ? bw.registry.blocks.Find(x => x != null && x.lying == LyingShape.Stick && x.id != "birch_fallen_stick") : null;
            if (sb != null) { var fm = sb.MaterialForFace(0); if (fm != null) barkTex = fm.mainTexture; }
            bark = barkTex != null ? WithTex(wood, barkTex, "Campfire Bark Sticks") : wood;
            // (and a fallen birch stick's: the birch fallen stick block's tile - 2026-11-28)
            Texture birchBarkTex = null;
            var bsb = bw != null && bw.registry != null ? bw.registry.blocks.Find(x => x != null && x.id == "birch_fallen_stick") : null;
            if (bsb != null) { var fm = bsb.MaterialForFace(0); if (fm != null) birchBarkTex = fm.mainTexture; }
            birchBark = birchBarkTex != null ? WithTex(wood, birchBarkTex, "Campfire Birch Bark Sticks") : bark;
            ash = new Material(lit) { name = "Campfire Ash" };
            if (ash.HasProperty("_Glow")) ash.SetFloat("_Glow", 0f);
            if (ash.HasProperty("_Sky")) ash.SetFloat("_Sky", 1f);
            Tint(ash, new Color(0.24f, 0.23f, 0.22f));
        }
        static Material WithTex(Material from, Texture t, string name)
        {
            var m = new Material(from) { name = name };
            if (t == null) return m;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
            return m;
        }
        static void Tint(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        /// <summary>Its materials: the sticks (bark, crude, crude birch), the ash, then the fiber.</summary>
        public static Material[] Mats() { Materials(); return new[] { bark, wood, birchWood, ash, Fiber(), birchBark }; }   // (5: a fallen birch stick's bark - 2026-11-28)

        // a stick's box in its own look: into its kind's submesh (0 bark, 1 crude, 2 crude birch), laid on its sheet - the bark's 32
        // tile, its grain along it, a strip each (k); or the cut log's 64 sheet, split wood along it, end grain at its ends
        static void StickBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int>[] by, int kind, int k, Vector3 foot, Quaternion rot, Vector3 size)
        {
            if (kind == 0 || kind == 3) Box(v, n, uv, by[kind], foot, rot, size, 1f, new Vector2(1f, 3f + k * 8f), new Vector2(26f, 2f + k * 6f), 32f);   // (3: a birch stick's bark - 2026-11-28)
            else Box(v, n, uv, by[kind], foot, rot, size, 1f, new Vector2(2f + k * 2f, 28f), new Vector2(36f + k, 42f), 64f);
        }
        // the rope fiber's own texture, on the wood's shader
        static Material Fiber()
        {
            Materials();
            if (fiber == null)
            {
                // (the String's texture since 2026-11-02 20:36, user: "lets make the camp fire model reflect this change" - it's made with a String
                // now, not a Rope Fiber - lashing, bands and the tinder in its middle alike; the spit and the smoker are tied with it too)
                fiber = new Material(wood) { name = "Campfire String" };
                var ft = StringModel.Texture();
                if (ft != null) { if (fiber.HasProperty("_BaseMap")) fiber.SetTexture("_BaseMap", ft); fiber.mainTexture = ft; }
                else Tint(fiber, new Color(0.62f, 0.55f, 0.3f));
            }
            return fiber;
        }

        /// <summary>The mesh, of these sticks: submeshes 0-2 the sticks (bark, crude, crude birch), 3 the ash, 4 the fiber (Mats).</summary>
        public static Mesh BuildMesh(byte sticks)
        {
            int key = sticks & 63;
            if (meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var by = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() }; var ashTris = new List<int>(); var fib = new List<int>();
            const float S = 1f / 16f;
            // (no ash bed under it any more - 2026-10-28 23:05, user: "ok get rid of the gray platform"; it was an 11 x 0.6 x 11 slab of grey)
            // the sticks: three (the recipe's - 2026-10-28 17:36, user: "Lets have it 3 sticks"; six till then), leant in to cross over
            // the middle, 6 up, and carry on past it - their tips splaying out above the lashing like a teepee's poles (23:16, user:
            // "ok lets make the top of the placed campfire look better"; they used to stop at the middle, 8.2 up, in a knot)
            var cross = Vector3.up * (5f * S);   // (5 up since 2026-10-29 00:23, user: "lets slide the campfire in to the ground slightly" - the poles' feet sunk a sixteenth into the ground; it was 6)
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120f + 15f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 foot = dir * (4.8f * S) + Vector3.up * (-0.9f * S);   // (sunk into the ground since 00:23; on it, 0.1 up, from 23:05)
                Vector3 top = cross + (cross - foot).normalized * (3.8f * S);
                var axis = top - foot;
                float len = axis.magnitude, th = 1.5f * S;   // (a touch thinner than the bundle's 1.7, so the crossing reads)
                var rot = Quaternion.FromToRotation(Vector3.up, axis / len) * Quaternion.Euler(0f, k * 37f, 0f);
                // (split wood along it - a different strip of the grain for each - its end grain at the ends)
                StickBox(v, n, uv, by, KindOf(sticks, k), k, foot, rot, new Vector3(th, len, th));
            }
            // the fiber (2026-10-28 17:49, user: "Lets have the fiber hold it to gether at top and have some at the bottom center"): a
            // lashing round the three where they meet (a band 3.8 across, 1 high, from 6.9 up), and a tuft of tinder on the ash in the
            // middle - two little heaps, one turned across the other
            // (the lashing since 23:16: two snug turns round the crossing, one over the other and turned across it - it was one band,
            // 3.8 across, 1 high, at 6.9)
            Box(v, n, uv, fib, cross + Vector3.up * (-0.9f * S), Quaternion.Euler(0f, 15f, 0f), new Vector3(2.8f * S, 0.8f * S, 2.8f * S), 1f, new Vector2(0f, 0f), new Vector2(6f, 6f));
            Box(v, n, uv, fib, cross + Vector3.up * (-0.2f * S), Quaternion.Euler(0f, 60f, 0f), new Vector3(2.5f * S, 0.7f * S, 2.5f * S), 1f, new Vector2(4f, 3f), new Vector2(10f, 6f));
            Box(v, n, uv, fib, new Vector3(0f, 0.02f * S, 0f), Quaternion.identity, new Vector3(2.6f * S, 0.9f * S, 2.6f * S), 1f, new Vector2(3f, 9f), new Vector2(12f, 4f));
            Box(v, n, uv, fib, new Vector3(0f, 0.02f * S, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(1.8f * S, 1.4f * S, 1.8f * S), 1f, new Vector2(9f, 2f), new Vector2(2f, 14f));
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;
            mesh = new Mesh { name = "Campfire " + key };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = cols;
            mesh.subMeshCount = 6;
            for (int b = 0; b < 3; b++) mesh.SetTriangles(by[b], b);
            mesh.SetTriangles(ashTris, 3);
            mesh.SetTriangles(fib, 4);
            mesh.SetTriangles(by[3], 5);   // (a birch stick's bark - 2026-11-28)
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            meshes[key] = mesh;
            return mesh;
        }

        // ---- put out (2026-10-28 17:53, user: "Lets have put out have the sticks shorter and on laying on the ground"): the teepee burnt
        // all the way down - since 18:15 just a small pile of char (it was the sticks burnt short and fallen in, 17:53, their ends
        // black on a heap of ash, 18:09). Fed after (fuel back in it, not lit yet) it stays like this till lit.
        static Mesh outMesh;
        static Material charEnd, ashBed;
        static Texture2D ashTex, charTex;

        // ---- the heap left when it has burnt: its shape as it was (18:15) - better textured since 2026-10-29 02:41 (user: "make the ash pill
        // for the camp fire look better", then "i meant just teaxter the ash pile better"; a reshaping of it at 02:37 was taken back). The char
        // in a cracked charcoal texture dusted with ash, the flecks of ash in a speckled grey one - they were flat colours. Things left in
        // it lie on top of it (AshHeight).
        // (x, y, z, across, high, deep, turn; in sixteenths) - the char lumps, then the two flecks of ash
        static readonly float[,] Lumps =
        {
            { 0f, 0f, 0f, 5f, 0.9f, 4.2f, 10f }, { 0.2f, 0.9f, -0.1f, 3.6f, 0.8f, 3f, 40f }, { -0.1f, 1.7f, 0.2f, 2f, 0.7f, 1.8f, 70f },
            { 2.4f, 0f, -1f, 1.6f, 0.8f, 1.2f, 25f }, { -2.2f, 0f, 1.4f, 1.4f, 0.7f, 1.4f, -15f }, { 0.6f, 0f, 2.6f, 1f, 0.6f, 1f, 50f },
            { -1f, 0.9f, -0.7f, 1.2f, 0.5f, 1.2f, 30f }, { 1.3f, 0.9f, 1f, 0.9f, 0.4f, 0.9f, 5f },
        };
        const int CharLumps = 6;
        /// <summary>The pile's size against the table above (smaller since 2026-10-29 02:49, user: "lets also make the ash pile smaller").</summary>
        const float PileScale = 0.6f;
        /// <summary>The put-out heap's height over the ground at (x, z) from its middle (blocks; 0 off it).</summary>
        public static float AshHeight(float x, float z)
        {
            const float S = PileScale / 16f;
            float top = 0f;
            for (int k = 0; k < Lumps.GetLength(0); k++)
            {
                // (into the lump's own turn: Box turns it by Euler(0, turn, 0) about its foot)
                float dx = x - Lumps[k, 0] * S, dz = z - Lumps[k, 2] * S;
                float a = -Lumps[k, 6] * Mathf.Deg2Rad;
                float lx = Mathf.Cos(a) * dx + Mathf.Sin(a) * dz, lz = -Mathf.Sin(a) * dx + Mathf.Cos(a) * dz;
                if (Mathf.Abs(lx) <= Lumps[k, 3] * S * 0.5f && Mathf.Abs(lz) <= Lumps[k, 5] * S * 0.5f)
                    top = Mathf.Max(top, (Lumps[k, 1] + Lumps[k, 4]) * S);
            }
            return top;
        }
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }
        // the ash: grey, cloudy in patches, white flecks and black crumbs (32 a block)
        static Texture2D AshTexture()
        {
            if (ashTex != null) return ashTex;
            const int N = 32;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float n = Hash(x, y, 1);
                    float m = 0.5f * (Hash(x >> 1, y >> 1, 2) + Hash(x >> 2, y >> 2, 3));
                    float g = 0.4f + 0.17f * m + 0.05f * (n - 0.5f);
                    Color c = new Color(g * 1.02f, g, g * 0.95f);
                    if (n > 0.94f) c = new Color(0.74f, 0.73f, 0.7f);              // (white flecks)
                    else if (n < 0.06f) c = new Color(0.1f, 0.09f, 0.085f);         // (crumbs of char)
                    else if (n < 0.12f) c *= 0.75f;
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            ashTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Campfire Ash", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            ashTex.SetPixels(px); ashTex.Apply();
            return ashTex;
        }
        // charcoal: near black, cracked into little blocks (4 x 3 texels, every other row shifted), each with a dull sheen along its top
        // and a warm brown cast here and there, dusted with grey ash - a little settled in the cracks (32 a sheet)
        static Texture2D CharTexture()
        {
            if (charTex != null) return charTex;
            const int N = 32;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int row = y / 3, xx = x + (row % 2) * 2;
                    bool crack = y % 3 == 0 || xx % 4 == 0;
                    float n = Hash(x, y, 6), cell = Hash(xx / 4, row, 5), dust = Hash(x >> 2, y >> 2, 8);
                    Color c;
                    if (crack) c = n < 0.08f + 0.17f * dust ? new Color(0.3f, 0.29f, 0.27f) : new Color(0.02f, 0.018f, 0.016f);   // (ash settled in the cracks)
                    else
                    {
                        float g = 0.06f + 0.06f * cell + 0.02f * n + (y % 3 == 2 ? 0.035f : 0f);
                        c = new Color(g * 1.1f, g * 0.98f, g * 0.88f);
                        if (cell > 0.8f) c = Color.Lerp(c, new Color(0.17f, 0.11f, 0.07f), 0.5f);         // (a brown, not quite burnt through)
                        if (n > 0.9f && dust > 0.4f) c = new Color(0.46f, 0.45f, 0.43f);                    // (a grain of ash)
                    }
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            charTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Campfire Char", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            charTex.SetPixels(px); charTex.Apply();
            return charTex;
        }

        /// <summary>The put-out campfire's materials: the sticks' own wood (unused), the ash, and the charcoal.</summary>
        public static Material[] OutMats()
        {
            Materials();
            if (ashBed == null) ashBed = WithTex(wood, AshTexture(), "Campfire Ash Heap");
            if (charEnd == null) charEnd = WithTex(wood, CharTexture(), "Campfire Char");
            return new[] { wood, ashBed, charEnd };
        }
        /// <summary>The put-out campfire's mesh: a small pile of char - submesh 0 (empty) sticks, 1 flecks of ash, 2 the char (OutMats).</summary>
        public static Mesh BuildOutMesh()
        {
            if (outMesh != null) return outMesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var sticks = new List<int>(); var ashTris = new List<int>(); var chars = new List<int>();
            const float S = PileScale / 16f;   // (0.6 of its old size since 02:49: about 3 across and 1.4 high)
            // just a small pile of char (2026-10-28 18:15, user: "Let male the put out one just a small pile of char"): lumps of
            // charcoal heaped low in the middle of where it stood, a little over 5 across and 2.4 high, a few grey flecks of ash on it -
            // no sticks, no bed, no fiber. Each lump on its own part of the textures (side0 / end0), so no two look alike
            for (int k = 0; k < Lumps.GetLength(0); k++)
            {
                bool isChar = k < CharLumps;
                Box(v, n, uv, isChar ? chars : ashTris, new Vector3(Lumps[k, 0] * S, Lumps[k, 1] * S, Lumps[k, 2] * S), Quaternion.Euler(0f, Lumps[k, 6], 0f),
                    new Vector3(Lumps[k, 3] * S, Lumps[k, 4] * S, Lumps[k, 5] * S), 1f, new Vector2(k * 5f, k * 7f), new Vector2(k * 9f + 3f, k * 4f + 11f), 32f);
            }
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;
            outMesh = new Mesh { name = "Campfire (Put Out)" };
            outMesh.SetVertices(v); outMesh.SetNormals(n); outMesh.SetUVs(0, uv); outMesh.colors = cols;
            outMesh.subMeshCount = 3;
            outMesh.SetTriangles(sticks, 0);
            outMesh.SetTriangles(ashTris, 1);
            outMesh.SetTriangles(chars, 2);
            outMesh.RecalculateBounds(); outMesh.RecalculateTangents();
            return outMesh;
        }

        // a box standing up from foot along rot's up, size (x across, y long, z across); its long faces laid along the sheet from
        // side0 (texels: along the box's length 32 a block, across it its thickness), its ends on the end grain from end0
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 foot, Quaternion rot, Vector3 size, float fromFoot, Vector2 side0, Vector2 end0, float sheet = 64f)
        {
            Vector3 h = size * 0.5f;
            Vector3 c = foot + rot * new Vector3(0f, h.y, 0f);   // (its foot on foot)
            for (int ax = 0; ax < 3; ax++)
                for (int s = 0; s < 2; s++)
                {
                    var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                    int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                    int b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        var p = Vector3.zero;
                        p[ax] = s == 1 ? h[ax] : -h[ax];
                        p[a1] = (k == 1 || k == 2) ? h[a1] : -h[a1];
                        p[a2] = k >= 2 ? h[a2] : -h[a2];
                        v.Add(c + rot * p); n.Add(rot * nrm);
                        // texels: an end (ax 1) on the end grain; a long face along the grain (its length y up the sheet's u)
                        Vector2 t;
                        if (ax == 1) t = end0 + new Vector2((p.x + h.x) * 32f, (p.z + h.z) * 32f);
                        else { float across = ax == 0 ? p.z + h.z : p.x + h.x; t = side0 + new Vector2((p.y + h.y) * 32f, across * 32f); }
                        uv.Add(t / sheet);
                    }
                    // (wound to face out)
                    var w0 = v[b + 1] - v[b]; var w1 = v[b + 2] - v[b];
                    bool flip = Vector3.Dot(Vector3.Cross(w0, w1), rot * nrm) < 0f;
                    if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                    else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                }
        }

        // ---- the Campfire as an item - in the pack, on the hotbar, in the hand and dropped (2026-10-28 17:04, user: "Lets make the
        // ininvintory model a bundle of sticks and fiber"): three sticks laid together lengthways (two below, one on top), 12 sixteenths
        // long, bound near each end with a band of rope fiber. Put down, it's the teepee.
        static Material fiber;
        /// <summary>The bundle's mesh, of these sticks: submeshes 0-2 the sticks (bark, crude, crude birch), 3 the fiber bands
        /// (BundleMats). Its foot on y 0, its length along x, centred.</summary>
        public static Mesh BuildBundle(byte sticks)
        {
            int key = sticks & 63;
            if (bundles.TryGetValue(key, out var bundle) && bundle != null) return bundle;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var by = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() }; var bands = new List<int>();
            const float S = 1f / 16f, L = 14f * S, T = 1.7f * S;   // (14 long since 17:25 - "make the model fit" its 1 x 3; was 12)
            var along = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            Vector3[] at = { new Vector3(-L / 2f, 0f, -0.95f * S), new Vector3(-L / 2f, 0f, 0.95f * S), new Vector3(-L / 2f + 0.4f * S, 1.45f * S, 0f) };
            for (int k = 0; k < 3; k++)
                StickBox(v, n, uv, by, KindOf(sticks, k), k, at[k] + new Vector3(0f, T / 2f, 0f), along * Quaternion.Euler(0f, k * 53f, 0f), new Vector3(T, L, T));
            // (bound twice, a little in from each end - since 2026-11-02 21:23 (user: "the camp fire now uses string so it should reflect that on
            // the item model") with string: three thin turns round the three at each, each a little askew, and a loose end of it hanging off the
            // second down the side. It was a wide band of rope fiber, 1.3 across, till the recipe took a String)
            // (21:27, user: "make it look like the spit roster string": as the Spit Roaster's and Smoker Stick's are tied - CampfireRigs.RigMesh - a
            // single wrap of string at each, 0.7 across, its texture at their scale, and the loose end off the second as theirs hangs; it was
            // three thin turns at each from 21:23)
            foreach (float x in new[] { -L * 0.3f, L * 0.3f })
                Box(v, n, uv, bands, new Vector3(x, -0.1f * S, 0f), Quaternion.identity, new Vector3(0.7f * S, 3.4f * S, 3.9f * S), 1f, new Vector2(0f, 0f), new Vector2(4f, 4f), 16f);
            Box(v, n, uv, bands, new Vector3(L * 0.3f + 0.3f * S, 0.4f * S, 1.9f * S), Quaternion.Euler(0f, 0f, 160f) * Quaternion.Euler(20f, 0f, 0f), new Vector3(0.35f * S, 2.6f * S, 0.35f * S), 1f, new Vector2(3f, 0f), new Vector2(3f, 4f), 16f);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;
            bundle = new Mesh { name = "Campfire Bundle " + key };
            bundle.SetVertices(v); bundle.SetNormals(n); bundle.SetUVs(0, uv); bundle.colors = cols;
            bundle.subMeshCount = 5;
            for (int b = 0; b < 3; b++) bundle.SetTriangles(by[b], b);
            bundle.SetTriangles(bands, 3);
            bundle.SetTriangles(by[3], 4);   // (a birch stick's bark - 2026-11-28)
            bundle.RecalculateBounds(); bundle.RecalculateTangents();
            bundles[key] = bundle;
            return bundle;
        }
        /// <summary>The bundle's materials: the sticks (bark, crude, crude birch), then the fiber (the rope fiber's own texture).</summary>
        public static Material[] BundleMats()
        {
            Materials();
            return new[] { bark, wood, birchWood, Fiber(), birchBark };   // (4: a fallen birch stick's bark - 2026-11-28)
        }

        /// <summary>Builds the campfire (no fire - Campfires puts that on) under parent.</summary>
        public static Transform Build(Transform parent, bool lit, bool burnt, byte sticks)
        {
            var go = new GameObject("Model");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = burnt && !lit ? BuildOutMesh() : BuildMesh(sticks);   // (put out: fallen in - 17:53)
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = burnt && !lit ? OutMats() : Mats();
            // (casts no shadow: its own light sits in among the poles, so they only ever shadowed themselves and threw a dark patch on the
            // ground under the fire - 2026-10-29 02:47, user: "still cast shadow on self". The fire's light still casts the world's shadows)
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static MaterialPropertyBlock block;
        static readonly int SkyId = Shader.PropertyToID("_Sky");
        /// <summary>How much open sky its cell sees (0 in a cave, 1 outside), as the torches' wood is told.</summary>
        public static void SetSky(Transform t, float sky)
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.gameObject.name != "Model") continue;
                r.GetPropertyBlock(block);
                block.SetFloat(SkyId, Mathf.Clamp01(sky));
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Its picture for the pack and the hotbar: the real model of the item - its bundle of sticks and fiber (17:04), photographed once from a little above and to the side,
        /// three-quarter on as the torch is, against nothing, lit by a warm light of its own; far below the world. size: 64 for one
        /// slot, 128 over its 2 x 2 in the pack. Null if it can't be made.
        /// </summary>
        public static Texture2D RenderIcon(int size, bool tall = false, byte sticks = 0)
        {
            GameObject stage = null;
            RenderTexture rt = null;
            var before = RenderTexture.active;
            try
            {
                stage = new GameObject("Campfire Icon Stage");
                stage.transform.position = new Vector3(0f, -5000f, 0f);
                var holder = new GameObject("Campfire").transform;
                holder.SetParent(stage.transform, false);
                // (the item: its bundle of sticks and fiber - 17:04)
                var bgo = new GameObject("Model");
                bgo.transform.SetParent(holder, false);
                bgo.transform.localRotation = tall ? Quaternion.Euler(0f, -25f, 0f) * Quaternion.Euler(0f, 0f, 90f) : Quaternion.Euler(0f, 20f, 0f);   // (tall: stood on end, over its 1 x 3 - 17:25)
                bgo.AddComponent<MeshFilter>().sharedMesh = BuildBundle(sticks);
                bgo.AddComponent<MeshRenderer>().sharedMaterials = BundleMats();
                SetSky(holder, 1f);
                var light = new GameObject("Icon Light").AddComponent<Light>();
                light.transform.SetParent(stage.transform, false);
                light.transform.localPosition = new Vector3(-0.55f, 0.85f, -0.45f);
                light.type = LightType.Point; light.range = 3f; light.intensity = 2.2f;
                light.color = new Color(1f, 0.9f, 0.78f); light.shadows = LightShadows.None;
                var bounds = holder.GetComponentInChildren<MeshRenderer>().bounds;
                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = bounds.center + new Vector3(-1f, 0.62f, -1f);
                cam.transform.LookAt(bounds.center);
                int w = tall ? size / 3 : size;   // (tall: a third as wide - over its 1 x 3, 17:25)
                float hx = 0f, hy = 0f;
                for (int k = 0; k < 8; k++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1));
                    var lp = cam.transform.InverseTransformPoint(corner);
                    hx = Mathf.Max(hx, Mathf.Abs(lp.x)); hy = Mathf.Max(hy, Mathf.Abs(lp.y));
                }
                cam.orthographic = true;
                cam.aspect = w / (float)size;
                cam.orthographicSize = Mathf.Max(hy, hx / cam.aspect) * 1.06f;
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.allowHDR = false; cam.allowMSAA = false;
                rt = RenderTexture.GetTemporary(w, size, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var icon = new Texture2D(w, size, TextureFormat.RGBA32, false) { name = tall ? "Campfire Tall Icon" : "Campfire Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                icon.ReadPixels(new Rect(0, 0, w, size), 0, 0);
                icon.Apply();
                cam.targetTexture = null;
                return icon;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Couldn't render the campfire's picture ({e.Message}).");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                // (hidden at once: Destroy only happens at the end of the frame, and the pictures are taken one after another in the same
                // frame - each one used to catch the bundles of the ones before it, lying in the same spot, across it - 2026-10-28 23:10,
                // user: "the invintory icon is messed up")
                if (stage != null) { stage.SetActive(false); Object.Destroy(stage); }
            }
        }

        /// <summary>Its pictures (photographed the first time they're wanted): one slot, or over its 1 x 3 in the pack (2026-10-28 17:25,
        /// user: "Ok lets make it 1x3 and make the model fit"; 1 x 2 at 17:18, 1 x 4 at 17:21 - 64 x 192, the bundle stood on end, its
        /// sticks 14 long so it fills it).</summary>
        /// sticks: the item's ItemStack.uses - which sticks it's made of (each mix photographed once).
        /// (2026-10-28 23:21, user: "ok i dont see it" - a campfire of mixed sticks showed nothing: its picture was first wanted while the
        /// inventory was drawing (OnGUI, inside the render pipeline's own frame), where a camera can't render - URP threw "UniversalCameraData
        /// has already been created" every frame. Asked for there, a picture is now put off to Campfires.Update and the all-bark one
        /// stands in till it's made.)
        public static Texture2D Icon(bool laid, byte sticks = 0)
        {
            var baked = CampfirePictures.Get(laid, sticks);   // (baked ahead for every mix since 23:24 - the photographs below only if one's missing)
            if (baked != null) return baked;
            int key = (sticks & 63) * 2 + (laid ? 1 : 0);
            if (icons.TryGetValue(key, out var t) && t != null) return t;
            if (Event.current != null)   // (drawing the GUI: not now)
            {
                pending.Add(key);
                int plain = laid ? 1 : 0;
                return key != plain && icons.TryGetValue(plain, out var stand) ? stand : null;
            }
            return Make(key);
        }
        static readonly HashSet<int> pending = new HashSet<int>();
        static readonly HashSet<int> failed = new HashSet<int>();
        static Texture2D Make(int key)
        {
            if (failed.Contains(key)) return null;
            bool laid = (key & 1) != 0; byte sticks = (byte)(key >> 1);
            var t = laid ? RenderIcon(192, true, sticks) : RenderIcon(64, false, sticks);
            if (t != null) icons[key] = t; else failed.Add(key);   // (one that can't be made isn't tried again every frame)
            return t;
        }
        /// <summary>Takes the pictures asked for while the GUI was drawing (Campfires.Update, outside any rendering).</summary>
        public static void RenderPending()
        {
            if (pending.Count == 0) return;
            var keys = new List<int>(pending);
            pending.Clear();
            foreach (var k in keys) if (!icons.ContainsKey(k)) Make(k);
        }
    }
}
