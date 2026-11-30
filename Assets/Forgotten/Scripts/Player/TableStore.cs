using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// What's left on each crafting table (2026-10-27 02:18, user: "ok let make it have an inventory and hold the items also visually
    /// show those items on the grid"): every table keeps its own nine places - what's put on its 3 x 3 grid stays on it when you walk
    /// off, and is there again when you come back (Inventory.OpenTable takes it up, CloseTable puts it back; while the table's open
    /// the grid is copied here each frame, Sync). Each thing lies on the table's top in its sunken place (TableShape: 3 x 3
    /// sixteenths at 2.5, 6.5 and 10.5 each way, its floor TableShape.FloorSixteenths up - 13.5 since 2026-11-08 03:06, 15.5 till then) as a little copy of how it looks dropped
    /// (DroppedItems.LookFor), fitted to the place, lit by the table's sky light. A table broken - or found gone - lets what's on it
    /// fall where it stood. Kept with the world (WorldSave.tables, version 25). Made when first needed; one a scene.
    /// </summary>
    public class TableStore : MonoBehaviour
    {
        public const int Places = 9;
        static TableStore instance;
        readonly Dictionary<Vector3Int, ItemStack[]> tables = new Dictionary<Vector3Int, ItemStack[]>();
        readonly Dictionary<Vector3Int, GameObject> shown = new Dictionary<Vector3Int, GameObject>();
        readonly HashSet<Vector3Int> dirty = new HashSet<Vector3Int>();
        readonly List<Vector3Int> scratch = new List<Vector3Int>();
        BlockWorld world;
        float nextCheck;
        static readonly int SkyId = Shader.PropertyToID("_Sky");
        MaterialPropertyBlock block;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        static TableStore Get()
        {
            if (instance == null)
            {
                var go = new GameObject("Crafting Tables");
                instance = go.AddComponent<TableStore>();
            }
            return instance;
        }

        void OnDestroy()
        {
            if (instance == this) instance = null;
            foreach (var g in shown.Values) if (g != null) Destroy(g);
            shown.Clear();
        }

        /// <summary>Once a world starts: what was left on its tables when it was kept.</summary>
        public static void Begin(BlockWorld w)
        {
            var me = Get();
            me.world = w;
            var kept = WorldSave.Pending;
            if (kept == null || kept.tables.Count == 0) return;
            foreach (var t in kept.tables)
            {
                if (Crucibles.IsKept(t.items)) { Crucibles.Load(t.at, t.items); continue; }   // (a placed Clay Crucible: one place, the crucible with what's in it - 2026-11-08 20:30)
                if (t.items != null && FurnaceStore.IsKept(t.items.Count)) { FurnaceStore.Load(t.at, t.items); continue; }   // (a Crude Furnace's three places and how it burns - 2026-11-07)
                if (t.items != null && t.items.Count > Places) { BoxStore.Load(t.at, t.items); continue; }   // (a Crude Box's 27 places, kept beside the tables - 2026-11-07)
                var on = new ItemStack[Places];
                for (int k = 0; k < Places && t.items != null && k < t.items.Count; k++) on[k] = Inventory.FromKeptItem(t.items[k]);
                me.tables[t.at] = on;
                me.dirty.Add(t.at);
            }
            kept.tables.Clear();
        }

        /// <summary>What's on a table, for keeping with the world (only tables with something on them).</summary>
        public static void Keep(WorldSave s)
        {
            Crucibles.Keep(s);   // (the placed Clay Crucibles, kept beside the tables: one place each - 2026-11-08 20:30)
            FurnaceStore.Keep(s);   // (the Crude Furnaces, kept beside the tables: four places each - 2026-11-07)
            if (instance == null) { BoxStore.Keep(s); return; }
            foreach (var kv in instance.tables)
            {
                if (Empty(kv.Value)) continue;
                var items = new List<WorldSave.KeptItem>(Places);
                foreach (var it in kv.Value) items.Add(Inventory.KeptItemOf(it));
                s.tables.Add(new WorldSave.KeptTable { at = kv.Key, items = items });
            }
            BoxStore.Keep(s);   // (the Crude Boxes, kept beside the tables: more than nine places each - 2026-11-07)
        }

        /// <summary>The world's clock: the food left on every table ripens these days (FoodState.Ripen - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod").</summary>
        public static void RipenFood(float days)
        {
            if (instance == null) { BoxStore.RipenFood(days); return; }
            foreach (var kv in instance.tables) for (int k = 0; k < kv.Value.Length; k++) FoodState.Ripen(ref kv.Value[k], days);
            BoxStore.RipenFood(days);   // (and in the boxes)
        }
        /// <summary>The Toll rang: the food left on every table whose stage has filled turns (FoodState.TollTurn - 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)).</summary>
        public static void AgeFood()
        {
            BoxStore.AgeFood();   // (and in the boxes)
            if (instance == null) return;
            foreach (var kv in instance.tables)
            {
                bool changed = false;
                for (int k = 0; k < kv.Value.Length; k++)
                {
                    var was = kv.Value[k];
                    if (was.IsEmpty) continue;
                    FoodState.TollTurn(ref kv.Value[k]);
                    if (!Alike(was, kv.Value[k])) changed = true;
                }
                if (changed) instance.dirty.Add(kv.Key);
            }
        }

        /// <summary>A copy of what's on the table at this cell (nine places; empty if nothing is).</summary>
        public static ItemStack[] Take(Vector3Int cell)
        {
            var on = new ItemStack[Places];
            if (instance != null && instance.tables.TryGetValue(cell, out var kept)) for (int k = 0; k < Places; k++) on[k] = Copy(kept[k]);
            return on;
        }

        /// <summary>The table's places now (the grid, while it's open at it - or what it's left with when it shuts).</summary>
        public static void Sync(Vector3Int cell, ItemStack[] grid)
        {
            var me = Get();
            if (!me.tables.TryGetValue(cell, out var on))
            {
                if (Empty(grid, Places)) return;
                me.tables[cell] = on = new ItemStack[Places];
            }
            bool changed = false;
            for (int k = 0; k < Places; k++)
                if (!Alike(on[k], grid[k])) { on[k] = Copy(grid[k]); changed = true; }   // (a copy: a backpack's insides mustn't be shared with the grid's)
            if (!changed) return;
            if (Empty(on)) me.tables.Remove(cell);
            me.dirty.Add(cell);
        }

        /// <summary>The table at this cell is gone (broken): what was on it falls where it stood.</summary>
        public static void Spill(Vector3Int cell)
        {
            if (instance == null || !instance.tables.TryGetValue(cell, out var on)) return;
            instance.tables.Remove(cell);
            instance.dirty.Add(cell);
            foreach (var it in on) if (!it.IsEmpty) DroppedItems.Pop(it, cell);
        }

        static bool Empty(ItemStack[] on, int n = Places)
        {
            for (int k = 0; k < n && k < on.Length; k++) if (!on[k].IsEmpty) return false;
            return true;
        }
        // (what's packed inside and its turn count too - two backpacks or skewers alike outside but holding different things
        // aren't the same, or swapping one for the other in a click went unnoticed and duplicated one's contents, 2026-10-30)
        static bool Alike(ItemStack a, ItemStack b)
        {
            if (a.IsEmpty != b.IsEmpty) return false;
            if (a.IsEmpty) return true;
            if (a.kind != b.kind || a.block != b.block || a.count != b.count || a.life != b.life || a.wear != b.wear || a.uses != b.uses || a.turn != b.turn) return false;
            int an = a.inside != null ? a.inside.Length : 0, bn = b.inside != null ? b.inside.Length : 0;
            if (an != bn) return false;
            for (int i = 0; i < an; i++) if (!Alike(a.inside[i], b.inside[i])) return false;
            return true;
        }
        static ItemStack Copy(ItemStack s)
        {
            if (s.inside == null) return s;
            var c = s;
            c.inside = new ItemStack[s.inside.Length];
            for (int i = 0; i < s.inside.Length; i++) c.inside[i] = Copy(s.inside[i]);
            return c;
        }

        void Update()
        {
            if (world == null) world = BlockWorld.Instance;
            if (world == null) return;
            // (a table gone some other way - not by a blow: what was on it falls; only where the world is there to ask)
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + 1f;
                scratch.Clear();
                foreach (var cell in tables.Keys)
                {
                    var t = world.GetBlockType(cell);
                    if (t != null && !t.table && !t.anvil && !(Inventory.Instance != null && Inventory.Instance.AtTableCell(cell))) scratch.Add(cell);
                }
                foreach (var cell in scratch) Spill(cell);
                // the light on what's shown
                foreach (var kv in shown)
                {
                    if (kv.Value == null) continue;
                    float sky = Chunk.SkyAtWorld(world, kv.Key.x, kv.Key.y, kv.Key.z) / 255f;
                    if (block == null) block = new MaterialPropertyBlock();
                    foreach (var r in kv.Value.GetComponentsInChildren<MeshRenderer>())
                    {
                        r.GetPropertyBlock(block);
                        block.SetFloat(SkyId, sky);
                        r.SetPropertyBlock(block);
                    }
                }
            }
            if (dirty.Count == 0) return;
            scratch.Clear();
            scratch.AddRange(dirty);
            dirty.Clear();
            foreach (var cell in scratch) Show(cell);
        }

        // each thing on the table, in its sunken place, fitted to it
        void Show(Vector3Int cell)
        {
            if (shown.TryGetValue(cell, out var old) && old != null) Destroy(old);
            shown.Remove(cell);
            if (!tables.TryGetValue(cell, out var on) || Empty(on)) return;
            var root = new GameObject("Table " + cell);
            root.transform.SetParent(transform, false);
            root.transform.position = cell;
            const float Fit = 2.6f / 16f;   // (a place is 3 sixteenths across: a little room round it)
            var bt = world != null ? world.GetBlockType(cell) : null;
            bool anvil = bt != null && bt.anvil;   // (a Stone Anvil: on its flat top, turned with it - AnvilShape.PlaceAt, 2026-11-18)
            for (int k = 0; k < Places; k++)
            {
                if (on[k].IsEmpty) continue;
                if (!DroppedItems.LookFor(on[k], out var mesh, out var mats) || mesh == null) continue;
                var b = mesh.bounds;
                float big = Mathf.Max(b.size.x, b.size.z, b.size.y * 0.8f, 0.0001f), s = Fit / big;
                var go = new GameObject(on[k].Name);
                go.transform.SetParent(root.transform, false);
                float px = (4f + 4f * (k % 3)) / 16f, pz = (4f + 4f * (k / 3)) / 16f;
                // (k: the 3 x 3's places left to right, top to bottom, as on the making page - top the far row, -z... laid along +z here)
                go.transform.localRotation = Quaternion.Euler(0f, (k * 37) % 30 - 15, 0f);   // (a little askew, each its own way)
                go.transform.localScale = Vector3.one * s;
                var at = anvil ? AnvilShapes.PlaceAt(bt, k, bt.facing) : new Vector3(px, TableShape.FloorSixteenths / 16f, pz);
                go.transform.localPosition = at - go.transform.localRotation * new Vector3(b.center.x, b.min.y, b.center.z) * s;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            shown[cell] = root;
            nextCheck = 0f;   // (lit at once)
        }
    }
}
