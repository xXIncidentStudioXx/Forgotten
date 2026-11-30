using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Crude Furnace (2026-11-07, user: "Lets make a furnace from clay stone and gravel"; chose: it melts scrap into metal and fires clay
    /// into bricks, made at a crafting table, of rocks, a stone-and-clay oven, a full block): each furnace keeps three places - what's to be
    /// worked (In: a Clay Lump, or scrap metal of any size - shown lying in its hollow, ShowInside), what it burns (Fuel: anything a campfire burns, Campfires.FuelOf, as long), and
    /// what's come out (Out: taken, never put). While there's something to work and room for what it makes, it takes one of its fuel and
    /// burns it down; each thing worked takes WorkTime over the fire. Out of fuel or of work, what's burning burns out, and what was being
    /// worked cools back. Lit, its block is swapped for its lit copy (the mouth aglow, BlockType.facingTurns - a lava glow's light with it)
    /// where the world's loaded round it, and back once it's out. Right-clicked (BlockInteractor), the pack opens with its three places on
    /// the top tablet (Inventory.OpenFurnace) - the open page works on the furnace's own places, not a copy. Broken - or found gone - what's
    /// in it goes into a bag where it stood (PlayerRemains.Bag). Kept with the world in WorldSave.tables beside the crafting tables and the
    /// boxes: an entry of four places is a furnace's - its three, and a fourth carrying how it burns (KeptCount: no new save version).
    /// Made when first needed; one a scene.
    /// (Since 2026-11-08 17:05: it burns whatever's in its fuel 3 x 3 - shaped as the pack's - as long as there is any; clay and scrap are worked
    /// in the 2 x 2 in its fire (PitWork.Char), WorkTime each; its middle column's three places are attachments, taking nothing yet.)
    /// </summary>
    public class FurnaceStore : MonoBehaviour
    {
        public const string Id = "crude_furnace";
        // its places since 2026-11-08 03:42, user: "ok let make the funace ui like the campfrir one"; chose: the full campfire layout: In, then nine fuel places (Fuel ... Fuel + FuelCells - 1: a 3 x 3 as the campfire's), Out, and a spare
        // place that takes nothing yet (it had one fuel place, at 1, and Out at 2 - OldKeptCount: those kept so load as they were)
        // (and four more since 2026-11-08 03:59, user: "lets put a 4x4 grid in the fire on the right side for both camp and furnace ui" - "i mean a 2x2", chose: real places: Pit ... Pit + PitCells - 1, a 2 x 2 in
        // its fire pit taking anything, nothing done to it yet; MidKeptCount: kept with the twelve places of 03:42 - 03:59)
        public const int In = 0, Fuel = 1, FuelCells = 9, Out = Fuel + FuelCells, Spare = Out + 1, Pit = Spare + 1, PitCells = 4, Places = Pit + PitCells, KeptCount = Places + 1, MidKeptCount = 13, OldKeptCount = 4;
        public static bool IsPit(int k) => k >= Pit && k < Pit + PitCells;
        /// <summary>Is place k one of its nine fuel places?</summary>
        public static bool IsFuel(int k) => k >= Fuel && k < Fuel + FuelCells;
        /// <summary>Is this many kept items a furnace's (this layout's, or the one-fuel-place layout of 2026-11-07)?</summary>
        public static bool IsKept(int count) => count == KeptCount || count == MidKeptCount || count == OldKeptCount;
        // the first of its fuel places with something that burns in it (-1: none)
        static int FirstFuel(Furnace f) { for (int k = Fuel; k < Fuel + FuelCells; k++) if (Burns(f.slots[k])) return k; return -1; }
        // one of the first thing in its fuel 3 x 3 that burns and adds no more than `room` seconds - as a campfire's TakeFuel (17:33); charcoal
        // counts toward its hotT; `burning` the last one taken (shown in its hollow)
        static bool TakeFuel(Furnace f, float room, out float seconds)
        {
            seconds = 0f;
            for (int k = Fuel; k < Fuel + FuelCells; k++)
            {
                float s = Campfires.FuelOf(f.slots[k]);
                if (s <= 0f || s > room + 0.01f) continue;
                if (f.slots[k].kind == ItemKind.Charcoal) f.hotT += s;
                f.burning = f.slots[k].With(1);
                if (--f.slots[k].count <= 0) f.slots[k] = default;
                seconds = s;
                return true;
            }
            return false;
        }
        /// <summary>Seconds over the fire for one thing to be worked.</summary>
        public const float WorkTime = 12f;
        /// <summary>How near (blocks) a furnace must be for its block to be swapped lit / out (the rest catch up as you come near).</summary>
        const float ShowReach = 96f;

        public class Furnace
        {
            public readonly ItemStack[] slots = new ItemStack[Places];
            public float burn, burnFor;   // (seconds of the fuel burning left, and how long it burns in all - since 17:33 its fire's fuel as a campfire's: up to Campfires.MaxFuel, burnFor that)
            // (seconds of charcoal in its fire, as a campfire's hotT - 17:33: its heat (PitWork.CharcoalHeat) and heat tier go by it; kept in the save where In's work was)
            public float hotT;
            public float work;            // (seconds the thing in it has been worked)
            public readonly float[] pitT = new float[PitCells];   // (how long each of its fire pit's places' wood has charred - 2026-11-08 15:02, PitWork)
            public float ashT;            // (seconds burnt toward its next ash)
            public bool Lit => burn > 0f;
            /// <summary>Its heat tier, 0 - 9 (PitWork.Tier): what's left of the charcoal burning in it - 2026-11-08 16:26.</summary>
            public int Tier => PitWork.Tier(Lit, hotT, PitWork.CharcoalFurnaceTier);   // (charcoal takes it to 2 at most - 17:41)   // (the charcoal in its fire, as a campfire's since 17:33 - the piece burning's left till then)
            // what's shown in its hollow (19:49, user: "Lets give it an interior to put fire and items in it"): the thing being worked at the
            // back, what it burns at the front on the ash under the fire's flame - `burning` the last one taken to burn, shown while it does
            // and its Fuel place is empty; `shownHash` what it was built for
            public ItemStack burning;
            public GameObject shown;
            public int shownHash = int.MinValue;
        }

        static FurnaceStore instance;

        // its warmth outside (2026-11-08 16:26): none below heat tier 3 (as before); from 3, 6 and 9 (PitWork.OutLevel 1 - 3) it warms you near
        // it - up to 1.5 a level close up, out to 3 + 1.5 a level blocks - and its chunk, half a campfire's pull a level (ChunkHeat)
        public const float WarmthPerLevel = 1.5f, ReachBase = 3f, ReachPerLevel = 1.5f, ChunkPerLevel = 0.5f;
        /// <summary>The warmth of the hot furnaces round p (BodyHeat): the warmest one's, not piled up.</summary>
        // (warming from heat tier 1, a third of a level more each tier - 2026-11-25 21:45, user: "Lets make it start at 1 and go up from there": lit at all it warms you a little, tier 2 - charcoal's
        //  most - twice that, and at 3, 6 and 9 just as before; none below tier 3 till then)
        static float WarmLevel(int tier) => tier / 3f;
        public static float WarmthAt(Vector3 p)
        {
            if (instance == null) return 0f;
            float best = 0f;
            foreach (var kv in instance.furnaces)
            {
                float lv = WarmLevel(kv.Value.Tier);
                if (lv <= 0f) continue;
                float reach = ReachBase + ReachPerLevel * lv;
                Vector3 c = (Vector3)kv.Key + new Vector3(0.5f, 0.5f, 0.5f);
                if ((c - p).sqrMagnitude >= reach * reach) continue;
                best = Mathf.Max(best, WarmthPerLevel * lv * BodyHeat.Falloff(Vector3.Distance(c, p), reach));
            }
            return best;
        }
        /// <summary>Adds each x ChunkPerLevel x its level for every hot furnace to the chunk it's in (ChunkHeat).</summary>
        public static void AddLitByChunk(Dictionary<Vector3Int, float> into, float each)
        {
            if (instance == null) return;
            foreach (var kv in instance.furnaces)
            {
                float lv = WarmLevel(kv.Value.Tier);   // (from tier 1 too - 2026-11-25 21:45)
                if (lv <= 0f) continue;
                var cc = new Vector3Int(kv.Key.x >> Chunk.Shift, kv.Key.y >> Chunk.Shift, kv.Key.z >> Chunk.Shift);
                into.TryGetValue(cc, out float had);
                into[cc] = had + each * ChunkPerLevel * lv;
            }
        }
        readonly Dictionary<Vector3Int, Furnace> furnaces = new Dictionary<Vector3Int, Furnace>();
        readonly List<Vector3Int> scratch = new List<Vector3Int>();
        float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        static FurnaceStore Get()
        {
            if (instance == null)
            {
                var go = new GameObject("Crude Furnaces");
                instance = go.AddComponent<FurnaceStore>();
            }
            return instance;
        }
        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var f in furnaces.Values) if (f.shown != null) Destroy(f.shown);
        }

        /// <summary>Is this a furnace block (any way round, lit or not)?</summary>
        public static bool IsFurnace(BlockType t) => t != null && t.Upright.id == Id;

        /// <summary>The furnace at this cell, made if it has none yet (its places are live - the open page works on them).</summary>
        public static Furnace At(Vector3Int cell)
        {
            var me = Get();
            if (!me.furnaces.TryGetValue(cell, out var f)) me.furnaces[cell] = f = new Furnace();
            return f;
        }
        /// <summary>The furnace at this cell if it has one (null if not).</summary>
        public static Furnace Find(Vector3Int cell) => instance != null && instance.furnaces.TryGetValue(cell, out var f) ? f : null;

        // ---- what goes in, and what comes out
        /// <summary>What one of it comes out as, worked in the furnace (empty: it isn't worked there): a Clay Lump fired into a Fired Clay
        /// Brick; scrap metal melted down - small into one Crude Metal Bar, medium two, large three.</summary>
        public static ItemStack Result(ItemStack s)
        {
            if (s.IsEmpty) return default;
            // (an Unfired Brick fired into a Fired Clay Brick since 2026-11-17 18:56, user: "lets also make unfired bricks and fired bricks"; a Clay Lump fired straight into one till then)
            if (s.kind == ItemKind.UnfiredBrick) return ItemStack.Of(ItemKind.FiredBrick, 1);
            if (ClayStick.Is(s.kind) && ClayStick.FiredOf(s.kind) != ItemKind.Empty) return ItemStack.Of(ClayStick.FiredOf(s.kind), 1);   // (the medium and small too - 2026-11-25 12:53, user: "Unfired/fired Large Clay Stick lets add medium and small versions")   // (the clay stick fired - 2026-11-22 21:22, user: "let make a clay stick")
            // (no metal melts by itself in the furnace since 2026-11-18 00:13, user: "Lets make every metel need the crucibal to be melted": it melts
            // only in a Clay Crucible - PitWork.Turns, Crucibles.Melted; scrap melted down into Crude Metal Bars by itself till then)
            if (s.kind == ItemKind.UnfiredCrucible) return ItemStack.Of(ItemKind.ClayCrucible, 1);   // (the crucible fired - 18:43)
            if (s.kind == ItemKind.UnfiredIngotMold) return IngotMoldModel.Fired(s);   // (a mold fired - what was pressed into it kept, 2026-11-16; the ingot mold since 2026-11-11 01:49)
            return default;
        }
        /// <summary>Can it go in the furnace's In place?</summary>
        public static bool Works(ItemStack s) => !Result(s).IsEmpty;
        /// <summary>Can it go in its Fuel place (it burns in a campfire)?</summary>
        public static bool Burns(ItemStack s) => Campfires.FuelOf(s) > 0f;
        /// <summary>Is there room in Out for what the thing in In makes?</summary>
        static bool Room(Furnace f, out ItemStack made)
        {
            made = Result(f.slots[In]);
            if (made.IsEmpty) return false;
            var o = f.slots[Out];
            return o.IsEmpty || (o.Same(made) && o.count + made.count <= o.Max);
        }

        // ---- kept with the world (through WorldSave.tables: TableStore)
        /// <summary>A furnace as it was kept (from TableStore.Begin): its three places, then how it burns (count: seconds worked x 10,
        /// life: seconds of burning left x 10, wear: how long its fuel burns in all x 10).</summary>
        public static void Load(Vector3Int at, List<WorldSave.KeptItem> items)
        {
            var f = At(at);
            if (items == null) return;
            int stateAt;
            if (items.Count == OldKeptCount)   // (kept before 2026-11-08 03:42: In, its one fuel place, Out, then how it burns)
            {
                f.slots[In] = Inventory.FromKeptItem(items[0]); f.slots[Fuel] = Inventory.FromKeptItem(items[1]); f.slots[Out] = Inventory.FromKeptItem(items[2]);
                stateAt = 3;
            }
            else
            {
                stateAt = items.Count - 1;   // (its places, as many as it was kept with - twelve 03:42 - 03:59, sixteen since - then how it burns)
                for (int k = 0; k < Places && k < stateAt; k++) f.slots[k] = Inventory.FromKeptItem(items[k]);
            }
            if (items.Count > stateAt)
            {
                var st = items[stateAt];
                f.burn = st.life / 10f; f.burnFor = Campfires.MaxFuel;   // (its fire as a campfire's since 17:33 - burnFor the piece's whole till then)
                f.hotT = items.Count == KeptCount && st.wear == 1 ? st.count / 10f : 0f;   // (charcoal in its fire, kept where In's work was - marked by wear 1 since 17:33)
                f.work = 0f;
            }
        }
        /// <summary>The furnaces with something in them or burning, for keeping (from TableStore.Keep).</summary>
        public static void Keep(WorldSave s)
        {
            if (instance == null) return;
            foreach (var kv in instance.furnaces)
            {
                var f = kv.Value;
                bool any = f.Lit;
                for (int k = 0; k < Places && !any; k++) if (!f.slots[k].IsEmpty) any = true;
                if (!any) continue;
                var items = new List<WorldSave.KeptItem>(KeptCount);
                for (int k = 0; k < Places; k++) items.Add(Inventory.KeptItemOf(f.slots[k]));
                items.Add(new WorldSave.KeptItem { count = Mathf.RoundToInt(f.hotT * 10f), life = (ushort)Mathf.Clamp(Mathf.RoundToInt(f.burn * 10f), 0, 65535), wear = 1 });   // (count: its charcoal's seconds x 10, wear 1 marking it so - 17:33; count In's work, wear the piece's whole, till then)
                s.tables.Add(new WorldSave.KeptTable { at = kv.Key, items = items });
            }
        }

        /// <summary>The furnace at this cell is gone (broken): what was in it goes into a bag where it stood, and its places are emptied (the
        /// open page shows them gone, rather than handing them out twice).</summary>
        public static void Spill(Vector3Int cell)
        {
            if (instance == null || !instance.furnaces.TryGetValue(cell, out var f)) return;
            instance.furnaces.Remove(cell);
            if (f.shown != null) Destroy(f.shown);
            f.shown = null; f.shownHash = int.MinValue;
            var at = (Vector3)cell + new Vector3(0.5f, 0.02f, 0.5f);
            for (int k = 0; k < Places; k++) { if (!f.slots[k].IsEmpty) PlayerRemains.Bag(at, f.slots[k]); f.slots[k] = default; }
            f.burn = 0f; f.work = 0f; f.hotT = 0f;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var f in furnaces.Values)
            {
                // its fire fed as a campfire's is (2026-11-08 17:33, user: "Ok lets make the furnace burn fuel like the camp fire does"): it eats what's
                // in its fuel 3 x 3 till its fire is full - the first thing there that fits under Campfires.MaxFuel whole goes on, again and again (a
                // big one waits till it has burnt down enough) - and burns the lot down a second a second; its flame stands as high as the fuel in it
                // against MaxFuel (burnFor). Charcoal put on counts toward hotT. (17:05 - 17:33 it lit one piece at a time when nothing burned, the
                // flame as high as that piece's left; before that only with work in In and room in Out.) It needs no lighting: any fuel in it, it burns
                f.burnFor = Campfires.MaxFuel;
                while (TakeFuel(f, Campfires.MaxFuel - f.burn, out float more)) f.burn += more;
                f.hotT = Mathf.Max(0f, Mathf.Min(f.hotT, f.burn));
                if (f.burn > 0f)
                {
                    float b = Mathf.Min(dt, f.burn);   // (wood in its fire pit's 2 x 2 charring while it burns, and its fuel's ash - 2026-11-08 15:02)
                    float heat = f.hotT > 0f ? PitWork.CharcoalHeat : 1f;   // (charcoal in its fire: hotter, everything faster - 2026-11-08 16:21; by hotT since 17:33)
                    f.hotT = Mathf.Max(0f, f.hotT - dt);
                    PitWork.Char(f.slots, Pit, PitCells, f.pitT, b * heat, true, f.Tier);   // (its heat tier - how hot a crucible gets there, 2026-11-18 00:20)   // (clay and scrap worked there too since 17:05, WorkTime each - In and Out are gone)
                    PitWork.Ash(f.slots, Pit, PitCells, ref f.ashT, b);
                    f.burn = Mathf.Max(0f, f.burn - dt);
                }
                else PitWork.Cool(f.slots, Pit, PitCells, f.pitT, dt);   // (out: a crucible in it cools - 2026-11-18 00:20)
                f.work = 0f;   // (In's work: none since 17:05)
            }
            var world = BlockWorld.Instance;
            if (world == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 0.5f;
            // its block lit or out as it burns (only where the world's loaded, and near); a furnace gone some other way than a blow lets
            // what's in it go into a bag
            var eye = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            scratch.Clear();
            foreach (var kv in furnaces)
            {
                var cell = kv.Key;
                if (!world.IsChunkLoaded(BlockWorld.ChunkOf(cell))) { Hide(kv.Value); continue; }
                var t = world.GetBlockType(cell);
                if (t != null && !IsFurnace(t)) { if (!(Inventory.Instance != null && Inventory.Instance.AtFurnaceCell(cell))) scratch.Add(cell); continue; }
                if (t == null || ((Vector3)cell + Vector3.one * 0.5f - eye).sqrMagnitude > ShowReach * ShowReach) { Hide(kv.Value); continue; }
                ShowInside(world, cell, kv.Value, t.facing);
                bool lit = kv.Value.Lit;
                if (t.facingLit == lit) continue;
                var want = t.Upright.FacingFor(t.facing, lit);
                if (want != null && want != t) world.SetBlock(cell, world.registry.IdOf(want));
            }
            foreach (var cell in scratch) Spill(cell);
        }

        // ---- inside it, seen through its mouth (19:49, user: "Lets give it an interior to put fire and items in it"): the thing being worked
        // lying on the ash at the back of the hollow, what it burns at the front (its Fuel place's - or, that empty, the one burning), and lit,
        // the fire's flame standing up off it with a little warm light in the hollow (the block's own glow lights round it - FurnaceShape,
        // glows). Each thing as it looks dropped, fitted to the hollow, a little askew; dimmed by how much sky its cell sees, and more for being
        // inside. Built again when what's in it, its fire or its way round changes; let go when it's far or its chunk isn't there.
        static readonly int SkyId = Shader.PropertyToID("_Sky");
        static MaterialPropertyBlock skyBlock;
        static void Hide(Furnace f)
        {
            if (f.shown != null) Destroy(f.shown);
            f.shown = null; f.shownHash = int.MinValue;
        }
        static int LookHash(ItemStack s) => s.IsEmpty ? 0 : System.HashCode.Combine(s.kind, s.block, Durability.LookOf(s));
        void ShowInside(BlockWorld world, Vector3Int cell, Furnace f, int facing)
        {
            int ff = FirstFuel(f);
            var fuel = ff >= 0 ? f.slots[ff] : f.Lit ? f.burning : default;   // (the next of its fuel to burn - its nine places since 2026-11-08 03:42)
            var worked = default(ItemStack);   // (at the back: the first thing in the 2 x 2 in its fire since 17:05 - what was in In till then)
            for (int k = Pit; k < Pit + PitCells && worked.IsEmpty; k++) worked = f.slots[k];
            int h = System.HashCode.Combine(f.Lit, facing & 3, LookHash(worked), LookHash(fuel));
            if (h == int.MinValue) h = 1;
            if (h != f.shownHash || f.shown == null)
            {
                if (f.shown != null) Destroy(f.shown);
                f.shown = null;
                f.shownHash = h;
                if (DroppedItems.Instance == null) { f.shownHash = int.MinValue; return; }   // (no looks yet: next time)
                var root = new GameObject("Furnace " + cell);
                root.transform.SetParent(transform, false);
                root.transform.position = cell;
                Lay(root.transform, worked, FurnaceShape.WorkAt, facing, 4f / 16f, 17f);
                Lay(root.transform, fuel, FurnaceShape.FireAt, facing, 5f / 16f, -23f);
                if (f.Lit)
                {
                    var at = FurnaceShape.Turn(FurnaceShape.FireAt, facing) + new Vector3(0f, 1.2f / 16f, 0f);
                    TorchModel.BuildFlame(root.transform, at, 0.9f);
                    var lgo = new GameObject("Light");
                    lgo.transform.SetParent(root.transform, false);
                    lgo.transform.localPosition = FurnaceShape.Turn(new Vector3(0.5f, 6f / 16f, 6f / 16f), facing);
                    var l = lgo.AddComponent<Light>();
                    l.type = LightType.Point; l.color = new Color(1f, 0.55f, 0.25f); l.range = 3.5f; l.intensity = 1.4f; l.shadows = LightShadows.None;
                }
                f.shown = root;
            }
            // (the sky its cell sees, dimmed inside the hollow)
            float sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f * 0.55f;
            if (skyBlock == null) skyBlock = new MaterialPropertyBlock();
            foreach (var r in f.shown.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.gameObject.name != "Model") continue;
                r.GetPropertyBlock(skyBlock);
                skyBlock.SetFloat(SkyId, sky);
                r.SetPropertyBlock(skyBlock);
            }
        }
        // one thing lying on the ash at `at` (facing 0's place in the cell), as it looks dropped, its biggest side `fit`, turned `yaw`
        static void Lay(Transform root, ItemStack s, Vector3 at, int facing, float fit, float yaw)
        {
            if (s.IsEmpty || !DroppedItems.LookFor(s, out var mesh, out var mats) || mesh == null) return;
            var b = mesh.bounds;
            float sc = fit / Mathf.Max(b.size.x, b.size.z, b.size.y * 0.8f, 0.0001f);
            var go = new GameObject("Model");
            go.transform.SetParent(root, false);
            var rot = Quaternion.Euler(0f, yaw + 90f * (facing & 3), 0f);
            go.transform.localRotation = rot;
            go.transform.localScale = Vector3.one * sc;
            go.transform.localPosition = FurnaceShape.Turn(at, facing) + new Vector3(0f, 0.002f, 0f) - rot * new Vector3(b.center.x, b.min.y, b.center.z) * sc;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>
    /// What the furnace makes (2026-11-07): the Crude Metal Bar, melted from scrap, and the Fired Clay Brick, a clay lump fired - and what any
    /// fire leaves (2026-11-08 15:02, user: "Lets make ash and charcoal"): Charcoal, wood charred in a fire pit's 2 x 2, and Ash, from fuel
    /// burnt (PitWork) - their names and pictures (64 x 64, baked from boxes in the cube icons' view - Claude's furnace/items.py, ash/items.py).
    /// Dropped or held the bar and brick show as a slab of their picture, as every thing without a model of its own; charcoal and ash have
    /// their own models since 2026-11-08 15:46 (CharcoalAshModel).
    /// </summary>
    public static class FurnaceItems
    {
        public static bool Is(ItemKind k) => k == ItemKind.FiredBrick || k == ItemKind.Charcoal || k == ItemKind.Ash;
        // (charcoal by its size since 16:06: Small, Medium, Large Charcoal - PitWork.CharcoalSize)
        static readonly string[] CharcoalNames = { "Small Charcoal", "Medium Charcoal", "Large Charcoal" };
        public static string Name(ItemStack s) => s.kind == ItemKind.Charcoal ? CharcoalNames[PitWork.CharcoalSize(s)] : Name(s.kind);
        public static string Name(ItemKind k) => k == ItemKind.FiredBrick ? "Fired Clay Brick" : k == ItemKind.Charcoal ? "Medium Charcoal" : k == ItemKind.Ash ? "Ash" : "";
        static Texture2D metal, brick, ash; static readonly Texture2D[] charcoal = new Texture2D[3];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { metal = null; brick = null; ash = null; for (int i = 0; i < 3; i++) charcoal[i] = null; }
        public static Texture2D Icon(ItemStack s)
        {
            if (s.kind != ItemKind.Charcoal) return Icon(s.kind);
            int z = PitWork.CharcoalSize(s);
            return charcoal[z] != null ? charcoal[z] : charcoal[z] = Load(z == 0 ? CharcoalSmallPng : z == 2 ? CharcoalLargePng : CharcoalPng, CharcoalNames[z]);
        }
        public static Texture2D Icon(ItemKind k)
        {
            if (k == ItemKind.FiredBrick) return BrickModel.Icon(true);   // (baked from its model since 2026-11-17 18:56)
            if (k == ItemKind.Charcoal) return Icon(PitWork.Charcoal(1, 1));
            if (k == ItemKind.Ash) return ash != null ? ash : ash = Load(AshPng, "Ash");
            return null;
        }
        // (baked from their models since 2026-11-08 15:46 - CharcoalAshModel, ashmodel/vox.py: charcoal's three sizes drawn at one scale, a low heap of ash;
        // drawn as boxes till then - ash/items.py)
        const string CharcoalPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAG7klEQVR4Xu2a6XPbRBjG13fsHG6Snk4p9CBJ0zZtJ1DKDAzDR/5qvjBMocBAm6Q5qKFHEtIctXP4lG3mWfmVX61WluREaT/oN6OpspYlvc++164rREREREREREREREToPH70RQdH6A8KQCzAtQPjZvSTX387k+f3IzmwVQGo1+vy6kwmI/89PDwM8O1wORMBCAjRaDTCtSgg8YDXnxr1RlN7r9np6TPNEaHG4NzsjM2YTCYtDo+OHYb//bIY0xm+srYW6vuBUB5wmxlOD9jZ27cMz4+NWuepZMo673R6elWqVfH6zZtQ3o8zUAjcnZvVuumtmzc63HjQarflwSkfHIpsNmszXs5GLCYNx8GZv3ung+PU4o8RSGGd4YvLKzEqc7tslhOJhPZ90+m0Y9xoGqJSrchx5gTiXH5Me49ni0uB3rsfvm6k1vGjoyNzdlu9mc3nx2wCtNvmhKVSZqFpGS3be2RzWfl3rVazxlEhIAAZ3miaiTKdMsPkuGKK9LL4j6/39oNnGXx4/57D9eJxc3a5AKXSgUgmksJoGbbnGob5d0zRmsc7Mf/ga3n6qrhkuweEaHbF4FBYnMQjPJXkAnCDia3td2JyfNwhdtPQlznEvgr6g9m5Bcf4+uqf1hgXYDiXc1yLvIFq4mfWOZ5f4AJUa2ZHB5eE4SoQQvUAmmly9ZGREfm1VCpldYgcCJHsujzxYvGpFCCZNB0WyZLeQ02YIIgQnlWA4o4Dl2wrmX38XF60O20Rj9tv+XDhW3mowCAKDyKdSovi+nOxtvyH7fK9/ffi4NDMO+p7qPfgOcUPnh4w/flNKwdQ7IOd3T35L2o6zQwHQtydf2wbW3z2xBb71Bbj+zBepSM61nMICM1FJoO5EG83NqVdlLz7LboCCdBsmpkcHR0XgIAhqge4gdBQvQhACBiuos40wLN0AlydKmgfqxPCswpQwuGhUK/rFzRIkjio9KkvTZ5ya+aB9YKry79b56XygXV+4fykzQj6Lt3z1sx96/Pl50/leXbITLBBVp+eOYCAEImE83LdjDebhjYW47GYPDgzcwvi5vS8zXiwufWftvQheeLgXJ66LnKaygAhvJbenh6g0k8E3sUBmq2cUvqKa3/Jz6/dmLNuv/DlN/L8yc8/2h5J5U/tIF8Vl0WlUhGXCp9Z18finhHtILAA/aCSR2WKgEcACg1aGO3s/STHYfz6ilnzJyfMngKZn0NCYPZhuI5qdw1Bn1MYLb1YdVXGdwgAXbZHz6/2/RBC9QYAIbZ3dm3vPjY6YhnP+e77H8TcvUe2sXQqKWKiI4a7bbSFcSwmxs+JqcIV2/XYgRod7a08dXj6jK4RAlQFzk9OWPdtNJrW7Ldavd6fenmwXypZ1+sWO/CeO/Nf2d51b/edKO1tON7/uFIVly5ecIwj9mn7jUAu0HnCwCEAxXXoenw3KEfAs3jYLD37RX7lcuF6T1y2MILhOijhIV9QJfDaggskAFZ0iaR9mUu1XK0Gme6yt+5jD5C8hUKMvMqol6WdyUzeIQTHK9P3wzMHVNlyFUAEdWkLIERck4UhRKPpbyMUhvOQIt7vvhUTmgVXLjvkML5SrTm6R+CWCH15gCoCSNCSuG1f5+tEADoRyGt0cQzUmSURdDMOwzmUo6gtdsOXAATt2uSyveWomxBksK7HV/HbufkxnKB2+OpUQfbVbusBzxBYWV13VAoIsbW9bbMDQqibHjTzbttjsZj98W6dG2ZXNR5j6qwDhIXaRoM7t+071IQvDyARpgpXbKsUiIBSRj040IkgQ8ZljxAiHB9XxfCwc6NEZ6BujAznhFIFNja3pDeoQlRrZlniW9wU3+qKj8rn/vtePwAggrxHKiGa3W00jl/Dg+LZCPUjn893eDND5WwoMyQ3RwiMkwdwTzCvj4kk8w7yBKw+0TnCpYEqAI3rKJXN3x4vXpiUfUC/VvhEAhCfXvtEhgbv/uABVNdtXSHbFqdx9Ped7i4yDwXexHAB+hkPSICNTXNjpB++coAXr16bv+BQxiWsHWG2BObdH2eQlRz3DC6KH8OJUxGAoJrrFMLsFZKsi4QQaJspV6S6n/FVX1Bq3Z/hg+BZBgcBQrx+89bhfobRciQ/JMkOyxcE3x3yAs3XIMbLSfG6+UkgEaYKZjNCUAXABidBix3aO/ADjHbrPP0SqgAExaQqBO0tptP2LS4v3Gb7ZfFfz6SnciYCqEKgfHoZqYOqwtCQ+V9tiEEMJ85UAKJcLsuZymWzvoTAjOvW9ScxnAjsMmHAf3zhOYDHd637sxygjvQ0+CAeoEK5AD+4ADdXP03DP2gIuAEhdL8AnYaru/FReIAbYRr+UYI1hbrSjIiIiIiIiIiIiAiH/wFQ2lbyODS7mQAAAABJRU5ErkJggg==";   // (the medium; the small and large below - 16:06)
        const string CharcoalSmallPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADZUlEQVR4Xu2YWU/bUBCFHRNng0ASBLQFWgRladVVrao+9Of3AVVISBVbyloVBOoKAewsdlzNOOMlNkuUuS0P80mWHcex7zl3Zu44miYIgiAIgiAIgiAIgiAISnn/7q0Lm9KH9ECqh2v74vXL5242m43dY/nTyj8bQxLpvlT1SKPRwF+AEefn5z3+Wg3KDHj2dMkP87WNrcgs3xXxAHv4hYWHqTeaWnFoEE81m03c1xst3O/u7bGP47awPfg64d24V5TA/2EEmwEL83MoK2MYqLfdDlQ2W95Mv3rzIeLF6spH/GwY0Uzcqn5hG9dNsNcAEOu2o6LOaskFL5vpmNUVEg+np91icUhb39hUbgTbAygCADCAOK3VYpMwNlpJnJiLS9M/DwZgJDltbbNaZRtnN2wRMFgo4L0vzUCElwqeG7qua5VyCY+dzrkBXcfPswsvIuP6vLqMwokni4uYTyqMYDOAACNqtQsUTNybGPePbdsOjh0nNiP7O2uR2Sdsx9bmH3t1Zntnly0i2G4EKUBRAAYQuXwuJtI0rVjhc11Xy2QysWsd29GcdtSo0UoZr+PoIlkNoNE7dhC+A+kBPG0Yhmb66RE8Nt35PgwYQddmM0H7XCoNxwzq1wj2FADSae+24XAPxEdptbyUoKXQsizcwDDCtCw8zOc9M+idgqOjZDMAcp4KHgFGuFq869H1VKRPQFGdJRHEExPjY3hIBhDwTkHdZL+wGQBQ4Qsvg1cBJuCs5qI1ojQyrF2ali8eeHB/Avf0MsUJqwFByHpLYSHvLY3XQV0idJAgPAkKdavuvU2ODBdxv77Zf38QrFV9slXdjhVU0zKxuoeBj7bt4BaGjAgDwpPy/OT7DxbxANsqEGZ6atJXneuEOBU7IGxKpTziN090TSFh6QR+n575jzk+PmEZu5IU+HZ4hIMLG3Ed1D9wFbZeYEuBJMCISOdn27g0plIabjdhWvXYJTDzXLMPKDWAIOHdgAk/f/2JnW/Zdkx8vdFgC/swSlKgV8gEanTCgHCVKDdg/+ArBvvU5KR7eOTVBmLm0UMsluWuFhdEU5+gmltkolqWFudd+hcJ6H6dJnb3DpSMVXkE3AbqAVqdv87CqBJO3AkDklAt/M4BqTA3O3PF/8WCIAiCIAiCIAiCIAiCwMVfcUFmzHEQXLQAAAAASUVORK5CYII=";
        const string CharcoalLargePng = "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";
        const string AshPng = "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";
        static Texture2D Load(string png, string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!t.LoadImage(System.Convert.FromBase64String(png))) return null;
            t.filterMode = FilterMode.Point;
            return t;
        }
    }

    /// <summary>
    /// What a fire pit's 2 x 2 does while its fire burns (2026-11-08 15:02, user: "Lets make ash and charcoal"; chose: wood in the fire's 2 x 2
    /// chars into charcoal, burnt fuel leaves ash, charcoal a fuel) - the campfire's (Campfires.Fire.pit) and the furnace's (FurnaceStore.Pit) alike.
    /// Charring: one piece of a stack of wood at a time, after its time in the flames, becomes charcoal (Chars: a cut log 2 large in 2 minutes,
    /// a crude plank 2 medium in 1, a plank square, long crude stick or large stick 1 medium in 30 s, a burnt plank 1 small in 15 s). What it makes goes onto
    /// charcoal in the 2 x 2 with room, else an empty place there; the stack's last piece becomes it where it lay. No room: it waits, charred,
    /// till there is. Ash: a heap for every 4 minutes of fuel burnt (a crude plank's worth), onto ash in the 2 x 2, else an empty place there;
    /// no room, it's lost.
    /// </summary>
    public static class PitWork
    {
        /// <summary>Charcoal's size (2026-11-08 16:06, user: "Go back for charcoal lets make it come in small medium and large sizes"): 0 small,
        /// 1 medium, 2 large - kept in `uses` (0 medium, so charcoal made 15:02 - 16:06 is medium; 1 small; 2 large), so sizes don't stack together.</summary>
        public static int CharcoalSize(ItemStack s) => s.uses == 1 ? 0 : s.uses == 2 ? 2 : 1;
        /// <summary>n charcoal of this size (0 small, 1 medium, 2 large).</summary>
        public static ItemStack Charcoal(int size, int n) { var c = ItemStack.Of(ItemKind.Charcoal, n); c.uses = (byte)(size == 0 ? 1 : size == 2 ? 2 : 0); return c; }
        /// <summary>Seconds a charcoal burns, by its size: small 4 minutes, medium 8 (a cut log's), large 12 - the better fuel since 2026-11-08 16:21
        /// (user: "Ok lets make charcoal the better fire fuel and make it make the flames hotter just internaly"; 2 / 4 / 6 16:06 - 16:21, 6 for
        /// all 15:02 - 16:06).</summary>
        public static float CharcoalFuel(ItemStack s) { int z = CharcoalSize(s); return z == 0 ? 240f : z == 2 ? 720f : 480f; }
        /// <summary>How much hotter a fire is while charcoal burns in it (2026-11-08 16:21): what it cooks, roasts, smokes, chars and works goes
        /// this much faster - a campfire's (Campfires.Fire.Heat) and a furnace's alike. Nothing shows it; it warms you no more.</summary>
        public const float CharcoalHeat = 1.5f;
        /// <summary>A fire's heat with this burning in it: CharcoalHeat for charcoal, else 1.</summary>
        public static float HeatOf(ItemStack burning) => !burning.IsEmpty && burning.kind == ItemKind.Charcoal ? CharcoalHeat : 1f;
        /// <summary>Seconds of charcoal burning for each heat tier above 1.</summary>
        public const float TierSeconds = 100f;
        /// <summary>
        /// A fire's heat tier, 0 - 9 (2026-11-08 16:26, user: "Ok for both furnace and campfire let put 0-9 our symbols right above the fire to represent heat tears 0 off 1 on and as it goes up every 3rd tear ie 3 6 9 make the funace / campfire hotter externaly"; chose: charcoal burning raises it, our own glyphs, it warms the area): 0 out, 1 lit, and a tier more for every TierSeconds of charcoal still burning in it, up to 9 -
        /// a large charcoal alone puts a fire at 9, a medium at 6, a small at 4, falling as it burns down. Shown as its mark over the fire on its
        /// page (Inventory.DrawHeatTier); every third tier (OutLevel: 3, 6, 9) the fire warms what's round it more.
        /// </summary>
        public static int Tier(bool lit, float charcoalSeconds) => !lit ? 0 : 1 + Mathf.Clamp(Mathf.CeilToInt(charcoalSeconds / TierSeconds - 0.001f), 0, 8);
        /// <summary>A fire's heat tier with charcoal able to raise it no higher than `most` (2026-11-08 17:41, user: "Ok lets make charcoal only able
        /// to bump up the furanace to tear 2 and not able to bump up the camp fire past tear 1": a furnace's to CharcoalFurnaceTier, a campfire's
        /// to CharcoalCampfireTier - it no longer warms either more outside; hotter fuels to come may go higher).</summary>
        public static int Tier(bool lit, float charcoalSeconds, int most) => Mathf.Min(Tier(lit, charcoalSeconds), lit ? Mathf.Max(1, most) : 0);
        public const int CharcoalFurnaceTier = 2, CharcoalCampfireTier = 1;
        /// <summary>How much hotter a fire is outside at this tier: 0 below 3, 1 from 3, 2 from 6, 3 at 9.</summary>
        public static int OutLevel(int tier) => tier / 3;
        /// <summary>Seconds of fuel burnt for each heap of ash.</summary>
        public const float AshEvery = 240f;
        /// <summary>Does it char in a fire pit - into what charcoal, after how long (seconds) in the flames? (By size since 16:06: a cut log 2 large
        /// in 2 minutes, a crude plank 2 medium in 1, a crude plank square 1 medium in 30 s, a long crude stick or a large stick 1 medium in 30 s, a
        /// burnt plank 1 small in 15 s; 15:02 - 16:06 a log gave 3, a plank 2, the rest 1, all one size.)</summary>
        public static bool Chars(ItemStack s, out ItemStack made, out float time)
        {
            made = default; time = 0f;
            if (s.IsEmpty || Skewer.Loaded(s)) return false;
            switch (s.kind)
            {
                case ItemKind.CutLog: case ItemKind.CutBirchLog: made = Charcoal(2, 2); time = 120f; return true;
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: made = Charcoal(1, 2); time = 60f; return true;
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: made = Charcoal(1, 1); time = 30f; return true;
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: case ItemKind.LargeStick: made = Charcoal(1, 1); time = 30f; return true;
                case ItemKind.BurntPlank: made = Charcoal(0, 1); time = 15f; return true;
                default: return false;
            }
        }
        /// <summary>What it becomes in a fire pit, and after how long: charred (Chars); in a furnace's (furnace) a clay lump or scrap worked too
        /// (FurnaceStore.Result, WorkTime each - since 2026-11-08 17:05; in its In place till then).</summary>
        /// <summary>A small piece of scrap metal - scrap, plate or blade (2026-11-08 18:43): these melt only in a Clay Crucible.</summary>
        public static bool IsSmallMetal(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.Block && s.block != null && LyingModels.IsScrap(s.block.lying) && s.block.lyingSize == 0;
        public static bool Turns(ItemStack s, bool furnace, out ItemStack made, out float time)
        {
            // a Clay Crucible with metal in it, in a furnace (18:43): its pieces melted into Crude Metal Bars, one each, CruciblePieceTime a piece
            // - the bars put in the 2 x 2 beside it, the crucible left empty where it was (Char)
            // (a crucible doesn't turn on a clock since 2026-11-18 00:14 - it heats, HeatCrucible; melted CruciblePieceTime a unit from 2026-11-17 22:26)
            if (s.kind == ItemKind.ClayCrucible) { made = default; time = 0f; return false; }
            if (furnace && FurnaceStore.Works(s)) { made = FurnaceStore.Result(s); time = FurnaceStore.WorkTime; return true; }
            return Chars(s, out made, out time);
        }
        /// <summary>How far along (0 - 1) the thing in a pit place is, t seconds in (0: nothing turning there).</summary>
        public static float Progress(ItemStack s, float t, bool furnace) => t > 0f && Turns(s, furnace, out _, out float time) ? t / time : 0f;
        /// <summary>The wood in places start ... start + n - 1 of `a` charring for dt seconds - and in a furnace (furnace), clay and scrap
        /// worked; t[i] each place's time so far.</summary>
        public static void Char(ItemStack[] a, int start, int n, float[] t, float dt, bool furnace = false, int tier = 1)
        {
            for (int i = 0; i < n; i++)
            {
                int k = start + i;
                if (furnace && a[k].kind == ItemKind.ClayCrucible) { HeatCrucible(ref a[k], ref t[i], dt, tier); continue; }   // (it heats - 2026-11-18 00:14; as hot as the fire's tier lets it, 00:20)
                if (furnace && FoodState.Heats(a[k])) { HeatMetal(ref a[k], ref t[i], dt, tier); continue; }   // (metal heats too, and glows - 2026-11-23 03:11, user: "ok lets make metel heat up and glow when it hot")
                if (!Turns(a[k], furnace, out var made, out float time)) { t[i] = 0f; continue; }
                t[i] += dt;
                if (t[i] < time) continue;
                if (a[k].count <= 1) { a[k] = made; t[i] = 0f; continue; }
                if (Put(a, start, n, made)) { a[k].count--; t[i] = 0f; }
                else t[i] = time;   // (no room for it: it waits)
            }
        }
        /// <summary>Seconds a crucible in the furnace's fire takes to get a step hotter (FoodState's steps, -13 .. 13), empty - and more a unit of metal
        /// in it (2026-11-18 00:14, user: "Also let use the heat system so the crucibal itself gets hotter instead of a bar"): from Comfortable to as
        /// hot as can be, 13 steps - an ingot's worth about 25 s, a plate's (36) about 43 s.</summary>
        public const float CrucibleStepTime = 1.5f, CrucibleStepPerUnit = 0.05f / Crucibles.Scale;   // (a worth point's 0.05 s - its units eighths since 18:09)
        /// <summary>How hot a fire of this heat tier gets a crucible over it (2026-11-18 00:20, user: "dont forget the flame stringth lets have that
        /// matter as well"): a wood fire (tier 1) to 10 - Scorching, too hot to hold, molten metal kept molten, but nothing melts; charcoal in it
        /// (tier 2 and up) as hot as can be (13), where the metal melts. (Charcoal works faster too - its CharcoalHeat on the time.)</summary>
        public static int CrucibleTop(int tier) => tier >= 2 ? FoodState.TempMax : tier >= 1 ? 10 : 0;
        // a crucible over the fire (00:14): a step nearer the fire's top (CrucibleTop - 00:20) every CrucibleStepTime (+ a little for its metal), t its
        // time toward the next; as hot as can be, the metal in it - pieces, or set metal - melts (Crucibles.Melted); molten metal cooled below
        // Scorching in a fire too weak sets (it can't, at 10)
        static void HeatCrucible(ref ItemStack c, ref float t, float dt, int tier)
        {
            int top = CrucibleTop(tier), temp = FoodState.Temp(c, 0);
            float step = CrucibleStepTime + CrucibleStepPerUnit * Crucibles.Units(c);
            t += dt;
            while (t >= step && temp != top) { t -= step; temp += temp < top ? 1 : -1; }
            if (temp == top) t = 0f;
            FoodState.SetTemp(ref c, temp);
            if (Crucibles.Molten(c) && temp < FoodState.CookAt) Crucibles.Settle(ref c);
            if (temp >= FoodState.TempMax && !Crucibles.Molten(c) && Crucibles.Units(c) > 0 && c.count <= 1 && !Crucibles.Mixed(c)) c = Crucibles.Melted(c);   // (sand and metal together don't melt - 2026-11-20)
        }
        /// <summary>Seconds a piece of metal in the furnace's fire takes to get a step hotter (2026-11-23 03:11, user: "ok lets make metel heat up and glow when it hot") - a stack the same; from Comfortable to a
        /// wood fire's 10 about 15 s, to charcoal's 13 about 20.</summary>
        public const float MetalStepTime = 1.5f;
        // metal in the furnace's fire pit (2026-11-23 03:11, user: "ok lets make metel heat up and glow when it hot"): the rot iron pieces and the Wrought Iron Ingot (FoodState.Heats) a step nearer the fire's top
        // (CrucibleTop: a wood fire 10, Scorching - charcoal 13) every MetalStepTime, glowing as it comes over Warm (FoodState.HeatLevel - RotOverlay);
        // it doesn't melt there - only in a crucible. Out of the fire it cools as hot metal does, a step every TempStepEvery, done with at Warm.
        static void HeatMetal(ref ItemStack c, ref float t, float dt, int tier)
        {
            int top = CrucibleTop(tier), temp = FoodState.Temp(c, 0);
            t += dt;
            while (t >= MetalStepTime && temp < top) { t -= MetalStepTime; temp++; }
            if (temp >= top) t = 0f;
            FoodState.SetTemp(ref c, temp);   // (a temperature of its own while it's in the fire; cooled to Warm out of it, it's let go again - FoodState.Drift)
        }
        /// <summary>A furnace gone out (00:20): the crucibles in its fire pit cool a step toward Comfortable every FoodState.TempStepEvery - molten
        /// metal setting in them below Scorching (FoodState.Drift).</summary>
        public static void Cool(ItemStack[] a, int start, int n, float[] t, float dt)
        {
            for (int i = 0; i < n; i++)
            {
                int k = start + i;
                if (!FoodState.Heats(a[k]) || !FoodState.HasTemp(a[k])) continue;   // (hot metal too - 2026-11-23 03:11, user: "ok lets make metel heat up and glow when it hot")
                t[i] += dt;
                while (t[i] >= FoodState.TempStepEvery && FoodState.HasTemp(a[k])) { t[i] -= FoodState.TempStepEvery; FoodState.Drift(ref a[k], 0, 1); }
            }
        }
        /// <summary>Fuel burnt for dt seconds: its ash, a heap each AshEvery, put in places start ... start + n - 1 of `a`.</summary>
        public static void Ash(ItemStack[] a, int start, int n, ref float ashT, float dt)
        {
            ashT += dt;
            while (ashT >= AshEvery) { ashT -= AshEvery; Put(a, start, n, ItemStack.Of(ItemKind.Ash, 1)); }
        }
        // the whole of it onto one like it with room, else into an empty place; false: no room
        static bool Put(ItemStack[] a, int start, int n, ItemStack s)
        {
            for (int k = start; k < start + n; k++) if (a[k].Same(s) && a[k].count + s.count <= a[k].Max) { a[k].count += s.count; return true; }
            for (int k = start; k < start + n; k++) if (a[k].IsEmpty) { a[k] = s; return true; }
            return false;
        }
    }
}
