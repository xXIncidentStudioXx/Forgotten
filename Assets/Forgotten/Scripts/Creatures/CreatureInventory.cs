using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// What a creature carries: its own small inventory (stacks of things, like the player's). Every
    /// creature has one (CreatureKeeper gives it one if it hasn't). It goes with the creature
    /// wherever it goes: into its token when its chunk unloads, back into it when the chunk loads,
    /// and into a saved world.
    ///
    /// Nothing fills it yet - it's here for what's to come (what a rat drags off, what a slime has
    /// engulfed, what they drop when they die).
    /// </summary>
    public class CreatureInventory : MonoBehaviour
    {
        [Tooltip("How many stacks it can carry.")]
        public int capacity = 9;

        readonly List<ItemStack> items = new List<ItemStack>();


        /// <summary>The creature's inventory (given it one if it hasn't).</summary>
        public static CreatureInventory On(GameObject creature) =>
            creature.TryGetComponent<CreatureInventory>(out var inv) ? inv : creature.AddComponent<CreatureInventory>();

        /// <summary>Puts something in (onto stacks of the same first). Returns how many didn't fit.</summary>
        public int Add(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            int left = s.count;
            for (int i = 0; i < items.Count && left > 0; i++)
                if (items[i].Same(s) && items[i].count < s.Max)
                {
                    int n = Mathf.Min(left, s.Max - items[i].count);
                    var it = items[i]; it.count += n; items[i] = it; left -= n;
                }
            while (left > 0 && items.Count < capacity)
            {
                int n = Mathf.Min(left, s.Max);
                items.Add(s.With(n)); left -= n;
            }
            return left;
        }


        /// <summary>A copy of what it's carrying.</summary>
        public List<ItemStack> Snapshot() => new List<ItemStack>(items);

        /// <summary>Sets what it's carrying (replacing what it had).</summary>
        public void Set(IEnumerable<ItemStack> stacks)
        {
            items.Clear();
            if (stacks == null) return;
            foreach (var s in stacks) if (!s.IsEmpty) items.Add(s);
        }

        // ---- kept in a saved world (the same way the player's things are)

        public static List<WorldSave.KeptItem> ToKept(IEnumerable<ItemStack> stacks)
        {
            var list = new List<WorldSave.KeptItem>();
            if (stacks != null) foreach (var s in stacks) if (!s.IsEmpty) list.Add(Kept(s));
            return list;
        }

        public static List<ItemStack> FromKept(IEnumerable<WorldSave.KeptItem> kept)
        {
            var list = new List<ItemStack>();
            if (kept != null) foreach (var k in kept) { var s = Back(k); if (!s.IsEmpty) list.Add(s); }
            return list;
        }

        static WorldSave.KeptItem Kept(ItemStack s)
        {
            var k = new WorldSave.KeptItem { kind = (ushort)s.kind, block = s.block, count = s.count, life = s.life, wear = s.wear, uses = s.uses, turn = s.turn };
            if (s.inside != null)
            {
                k.inside = new List<WorldSave.KeptItem>(s.inside.Length);
                foreach (var it in s.inside) k.inside.Add(it.IsEmpty ? new WorldSave.KeptItem() : Kept(it));
            }
            return k;
        }

        static ItemStack Back(WorldSave.KeptItem k)
        {
            var s = ItemStack.Of((ItemKind)k.kind, Mathf.Min(k.count, Inventory.MaxStack), k.block);
            s.life = k.life; s.wear = k.wear; s.uses = k.uses; s.turn = k.turn;   // (a tool's durability; a head's times; its turn)
            if (k.inside != null && k.inside.Count > 0)
            {
                s.inside = new ItemStack[k.inside.Count];
                for (int i = 0; i < k.inside.Count; i++) { var it = Back(k.inside[i]); s.inside[i] = it.IsEmpty ? default : it; }
            }
            return s;
        }
    }
}
