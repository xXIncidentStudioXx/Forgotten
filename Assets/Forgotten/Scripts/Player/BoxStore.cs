using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// What's kept in each Crude Box (2026-11-07, user: "Lets make a box to put stuff in"; chose: crude planks and rope fiber, a full block,
    /// holding 9 x 3 like the pack): every box keeps its own 27 places, laid out as the pack's - a big thing over its shape (Foot), kept at
    /// its anchor place. Left-clicked (BlockInteractor), the pack opens with the box's places on the top tablet (Inventory.OpenBox); while
    /// it's open they're copied here each frame (Sync). A box broken - or found gone - lets what's in it go into a bag where it stood
    /// (PlayerRemains.Bag). Kept with the world in WorldSave.tables beside the crafting tables (an entry with more than nine places is a
    /// box's - no new save version; TableStore.Begin hands them here, TableStore.Keep asks for them). The food in it ripens with the world's
    /// clock and turns at the Toll, as on a table (TableStore.RipenFood / AgeFood call here). Made when first needed; one a scene.
    /// </summary>
    public class BoxStore : MonoBehaviour
    {
        // (two pages of 9 x 3 since 16:55, user: "lets make its plat made of wood planks and 2 pages": PagePlaces each, a big thing kept to its page)
        // (9 x 4 a page since 2026-11-11 19:20, user: "Ok lets mske crates a 4x9 rows instead of 3": 72 places in all - a box kept before then, its
        //  two pages of 9 x 3 (OldPlaces), is read with each page's places where they were, the fourth row empty - FromOld)
        public const int Cols = 9, Rows = 4, PagePlaces = Cols * Rows, Pages = 2, Places = PagePlaces * Pages;
        const int OldPagePlaces = 27, OldPlaces = OldPagePlaces * Pages;
        /// <summary>A place in a box kept as two pages of 9 x 3 (before 2026-11-11), in the 9 x 4 pages.</summary>
        static int FromOld(int k) => k / OldPagePlaces * PagePlaces + k % OldPagePlaces;
        public const string Id = "crude_box", BirchId = "crude_birch_box", MixedId = "crude_mixed_box";   // (each wood its own box - 18:04, user: "Ok lets make varents for the wood types")
        static BoxStore instance;
        readonly Dictionary<Vector3Int, ItemStack[]> boxes = new Dictionary<Vector3Int, ItemStack[]>();
        readonly List<Vector3Int> scratch = new List<Vector3Int>();
        float nextCheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; }

        static BoxStore Get()
        {
            if (instance == null)
            {
                var go = new GameObject("Crude Boxes");
                instance = go.AddComponent<BoxStore>();
            }
            return instance;
        }
        void OnDestroy() { if (instance == this) instance = null; }

        /// <summary>Is this a box block?</summary>
        public static bool IsBox(BlockType t) => t != null && (t.id == Id || t.id == BirchId || t.id == MixedId);
        /// <summary>Is this the birch box?</summary>
        public static bool IsBirch(BlockType t) => t != null && t.id == BirchId;
        /// <summary>Is this the mixed box (pine and birch planks together - 2026-11-07, user: "Lets do a mixed box and mixed crafting table")?</summary>
        public static bool IsMixed(BlockType t) => t != null && t.id == MixedId;

        // ---- kept with the world (through WorldSave.tables: TableStore)
        /// <summary>A box as it was kept (from TableStore.Begin).</summary>
        public static void Load(Vector3Int at, List<WorldSave.KeptItem> items)
        {
            var me = Get();
            var on = new ItemStack[Places];
            bool old = items != null && items.Count == OldPlaces;   // (kept as two pages of 9 x 3)
            for (int k = 0; k < Places && items != null && k < items.Count; k++) on[old ? FromOld(k) : k] = Inventory.FromKeptItem(items[k]);
            me.boxes[at] = on;
        }
        /// <summary>The boxes with something in them, for keeping (from TableStore.Keep).</summary>
        public static void Keep(WorldSave s)
        {
            if (instance == null) return;
            foreach (var kv in instance.boxes)
            {
                if (Empty(kv.Value)) continue;
                var items = new List<WorldSave.KeptItem>(Places);
                foreach (var it in kv.Value) items.Add(Inventory.KeptItemOf(it));
                s.tables.Add(new WorldSave.KeptTable { at = kv.Key, items = items });
            }
        }

        // ---- the food in them: the world's clock and the Toll (from TableStore's)
        public static void RipenFood(float days)
        {
            if (instance == null) return;
            foreach (var kv in instance.boxes) for (int k = 0; k < kv.Value.Length; k++) FoodState.Ripen(ref kv.Value[k], days);
        }
        public static void AgeFood()
        {
            if (instance == null) return;
            foreach (var kv in instance.boxes) for (int k = 0; k < kv.Value.Length; k++) if (!kv.Value[k].IsEmpty) FoodState.TollTurn(ref kv.Value[k]);
        }

        // ---- opened
        /// <summary>A copy of what's in the box at this cell (27 places; empty if nothing is).</summary>
        public static ItemStack[] Take(Vector3Int cell)
        {
            var on = new ItemStack[Places];
            if (instance != null && instance.boxes.TryGetValue(cell, out var kept)) for (int k = 0; k < Places; k++) on[k] = Copy(kept[k]);
            return on;
        }
        /// <summary>The box's places now (while it's open - or what it's left with when it shuts).</summary>
        public static void Sync(Vector3Int cell, ItemStack[] grid)
        {
            var me = Get();
            if (Empty(grid)) { me.boxes.Remove(cell); return; }
            if (!me.boxes.TryGetValue(cell, out var on)) me.boxes[cell] = on = new ItemStack[Places];
            for (int k = 0; k < Places; k++) on[k] = Copy(grid[k]);   // (a copy: a backpack's insides mustn't be shared with the screen's)
        }
        // ---- picked up full and set down again (2026-11-08 22:45, user: "Lets make it so u can pick up crates when full but needs both hands empty and we will do a special animation for it")
        /// <summary>Is there anything in the box at this cell?</summary>
        public static bool HasItems(Vector3Int cell) => instance != null && instance.boxes.TryGetValue(cell, out var on) && !Empty(on);
        /// <summary>A box item carried with things in it (its inside).</summary>
        public static bool Full(ItemStack s)
        {
            if (s.IsEmpty || s.kind != ItemKind.Block || !IsBox(s.block) || s.inside == null) return false;
            foreach (var it in s.inside) if (!it.IsEmpty) return true;
            return false;
        }
        /// <summary>How many things are in a box item carried full.</summary>
        public static int Count(ItemStack s)
        {
            if (!Full(s)) return 0;
            int n = 0; foreach (var it in s.inside) if (!it.IsEmpty) n += it.count;
            return n;
        }
        /// <summary>Lifted whole: what's in the box at this cell, taken out of the store (nothing spills) - null if nothing was.</summary>
        public static ItemStack[] Lift(Vector3Int cell)
        {
            if (instance == null || !instance.boxes.TryGetValue(cell, out var on) || Empty(on)) return null;
            instance.boxes.Remove(cell);
            var all = new ItemStack[Places];
            for (int k = 0; k < Places; k++) all[k] = Copy(on[k]);
            return all;
        }
        /// <summary>A box carried full, set down at this cell: what was in it is in it again.</summary>
        public static void SetDown(Vector3Int cell, ItemStack s)
        {
            if (!Full(s)) return;
            var me = Get();
            var on = new ItemStack[Places];
            bool old = s.inside.Length == OldPlaces;   // (carried since before the fourth row - kept as two pages of 9 x 3)
            for (int k = 0; k < Places && k < s.inside.Length; k++) on[old ? FromOld(k) : k] = Copy(s.inside[k]);
            me.boxes[cell] = on;
        }

        /// <summary>The box at this cell is gone (broken): what was in it goes into a bag where it stood.</summary>
        public static void Spill(Vector3Int cell)
        {
            if (instance == null || !instance.boxes.TryGetValue(cell, out var on)) return;
            instance.boxes.Remove(cell);
            var at = (Vector3)cell + new Vector3(0.5f, 0.02f, 0.5f);
            foreach (var it in on) if (!it.IsEmpty) PlayerRemains.Bag(at, it);
        }

        // ---- its 9 x 3, as the pack's: a thing kept at its anchor place (k: 0 .. 26, left to right, top to bottom), a big one spread over
        // its shape from there
        /// <summary>The places s would take with its anchor at k (null if it would run off its page's 9 x 3).</summary>
        /// <summary>(cols: how wide its places are - a Crude Box's 9 (four rows since 2026-11-11), a placed crucible's 3 (Crucibles, 2026-11-08;
        /// three rows).)</summary>
        public static int[] Foot(ItemStack s, int k, int cols = Cols)
        {
            var shape = Inventory.ShapeOf(s);
            if (shape == null) return new[] { k };
            int rows = cols == Cols ? Rows : Crucibles.Rows;
            int pp = cols * rows;
            int page = k / pp, col = (k % pp) % cols, row = (k % pp) / cols;
            var cells = new int[shape.Length];
            for (int i = 0; i < shape.Length; i++)
            {
                int c = col + shape[i].x, r = row + shape[i].y;
                if (c < 0 || c >= cols || r < 0 || r >= rows) return null;
                cells[i] = page * pp + r * cols + c;
            }
            return cells;
        }
        /// <summary>Which anchor place covers each place (-1: none, or its own).</summary>
        public static int[] Cover(ItemStack[] grid, int cols = Cols)
        {
            int n = grid.Length;
            var cover = new int[n];
            for (int k = 0; k < n; k++) cover[k] = -1;
            for (int k = 0; k < n; k++)
            {
                if (grid[k].IsEmpty) continue;
                var fp = Foot(grid[k], k, cols);
                if (fp == null) continue;
                foreach (int c in fp) if (c != k) cover[c] = k;
            }
            return cover;
        }
        /// <summary>Is there room for s with its anchor at k?</summary>
        public static bool Fits(ItemStack[] grid, int[] cover, ItemStack s, int k, int cols = Cols)
        {
            var fp = Foot(s, k, cols);
            if (fp == null) return false;
            foreach (int c in fp) if (!grid[c].IsEmpty || cover[c] >= 0) return false;
            return true;
        }
        /// <summary>Puts as much of s as will go into the 9 x 3: onto ones like it with room, then the first places it fits (a big thing
        /// turned a quarter if it won't go as it is). Returns how many didn't fit.</summary>
        public static int Stow(ItemStack[] grid, ItemStack s, int cols = Cols)
        {
            if (s.IsEmpty) return 0;
            s = s.Doused;   // (a lit torch goes out in the box)
            int left = s.count, n0 = grid.Length;
            for (int k = 0; k < n0 && left > 0; k++)
                if (!grid[k].IsEmpty && grid[k].Same(s) && grid[k].count < grid[k].Max) { int n = Mathf.Min(left, grid[k].Max - grid[k].count); grid[k].count += n; left -= n; }
            if (left <= 0) return 0;
            var cover = Cover(grid, cols);
            if (Inventory.ShapeOf(s) != null)
            {
                var put = s.With(left);
                for (int k = 0; k < n0; k++) if (Fits(grid, cover, put, k, cols)) { grid[k] = put; return 0; }
                var turned = put; turned.turn = (byte)((put.turn + 1) & 3);
                for (int k = 0; k < n0; k++) if (Fits(grid, cover, turned, k, cols)) { grid[k] = turned; return 0; }
                return left;
            }
            for (int k = 0; k < n0 && left > 0; k++)
                if (grid[k].IsEmpty && cover[k] < 0) { int n = Mathf.Min(left, s.Max); grid[k] = s.With(n); left -= n; }
            return left;
        }

        static bool Empty(ItemStack[] on)
        {
            for (int k = 0; k < on.Length; k++) if (!on[k].IsEmpty) return false;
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
            var world = BlockWorld.Instance;
            if (world == null || Time.time < nextCheck) return;
            nextCheck = Time.time + 1f;
            // (a box gone some other way - not by a blow: what was in it goes into a bag; only where the world is there to ask)
            scratch.Clear();
            foreach (var cell in boxes.Keys)
            {
                var t = world.GetBlockType(cell);
                if (t != null && !IsBox(t) && !(Inventory.Instance != null && Inventory.Instance.AtBoxCell(cell))) scratch.Add(cell);
            }
            foreach (var cell in scratch) Spill(cell);
        }
    }
}
