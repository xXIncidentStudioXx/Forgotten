using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Breaking stalactites and stalagmites (2026-11-07, user: "Lets make stalagmints and stalgtits"; chose: breaking one gives rocks, and
    /// they're just scenery). A spike's cell broken gives one rock of its stone (grey, Old Stone's or Hollowstone's): its tip a small rock,
    /// the thicker cells a medium one. Whatever of a spike is left hanging in the air, or standing on nothing, falls with it - the cells past
    /// a broken one toward the tip, or a whole spike whose stone root is broken - each giving its rock too, so nothing floats.
    /// Called from BlockInteractor.CollectBroken (what breaking gives); the world's own changes go through BlockWorld.Break.
    /// </summary>
    public static class Spikes
    {
        /// <summary>A stalactite or stalagmite.</summary>
        public static bool Is(BlockType t) => t != null && t.spike != SpikeShape.None;

        // its stone's rocks, as ItemIconArt.RockFamily names them: "" grey stone, "old" Old Stone, "hollow" Hollowstone
        static string Family(BlockType t) => t.id != null && t.id.StartsWith("old_") ? "old" : t.id != null && t.id.StartsWith("hollow_") ? "hollow" : "";

        static BlockType Rock(BlockWorld w, int size, string fam) =>
            w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Rocks && b.lyingSize == size && ItemIconArt.RockFamily(b) == fam)
            ?? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Rocks && b.lyingSize == size);

        /// <summary>What breaking this spike's cell gives: a small rock for its tip, a medium one for the rest (nothing for anything else).
        /// Asked before what lies past it toward the tip is broken (BreakLoose), as that's how its tip is told.</summary>
        public static ItemStack RockFor(BlockType t, Vector3Int cell)
        {
            if (!Is(t)) return default;
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return default;
            var beyond = cell + (t.spike == SpikeShape.Hanging ? Vector3Int.down : Vector3Int.up);
            bool tip = w.GetBlockType(beyond) != t;
            var rock = Rock(w, tip ? 0 : 1, Family(t));
            return rock != null ? ItemStack.OfBlock(rock, 1) : default;
        }

        /// <summary>After the block in this cell is broken: a stalactite under it, or a stalagmite on it, has lost what held it, and falls -
        /// every cell of it broken, each giving its rock (give). ask: tells the host of each cell broken (a client's request).</summary>
        public static void BreakLoose(Vector3Int cell, System.Action<ItemStack> give, System.Action<Vector3Int> ask)
        {
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return;
            Fall(w, cell, Vector3Int.down, SpikeShape.Hanging, give, ask);
            Fall(w, cell, Vector3Int.up, SpikeShape.Standing, give, ask);
        }

        static void Fall(BlockWorld w, Vector3Int from, Vector3Int dir, SpikeShape shape, System.Action<ItemStack> give, System.Action<Vector3Int> ask)
        {
            var c = from + dir;
            for (int i = 0; i < 2 * SpikeModels.MaxLength; i++, c += dir)
            {
                var t = w.GetBlockType(c);
                if (t == null || t.spike != shape) return;
                var rock = RockFor(t, c);
                if (!w.Break(c)) return;
                ask?.Invoke(c);
                if (!rock.IsEmpty) give?.Invoke(rock);
            }
        }
    }
}
