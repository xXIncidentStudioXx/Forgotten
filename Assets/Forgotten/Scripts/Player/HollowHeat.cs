using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Hollow is Scorching (2026-10-30 18:07, user: "Lets make the hollow scourching") - the first special temperature area,
    /// through BodyHeat.SpecialAreaAt, the hook kept for taking you past the everyday limits. Down there the earth alone already
    /// takes you to the everyday ceiling (+7, Hot); this adds its pull on top:
    /// - anywhere in the cavern: +1, so +8 - Scorching, a point of health every 10 s;
    /// - within 8 blocks of its lava: +4, so +11 - Molten, every 5 s;
    /// - within 3 blocks of the lava: +6, so +13 - the hottest Molten step, every 2 s (+7, Infernal, 15:28 - 15:45);
    ///   (+2 / +3 - +9 and +10 - until 2026-10-31 15:28, when the scale grew to +16 and the Hollow was given the room past Scorching)
    /// - in the rock over its roof, the last 12 blocks before you break in: a pull fading from +1 at the roof (+0.5 or more - six blocks
    ///   over it - rounds to a whole step), so you feel it coming as you dig down.
    /// Nothing everyday cools it: wet and the night are lost under the earth's heat. Worlds with no Hollow (or none set up) have none of it.
    /// </summary>
    public static class HollowHeat
    {
        public const float Cavern = 1f, NearLava = 4f, AtLava = 6f;
        public const float NearReach = 8f, AtReach = 3f, AboveReach = 12f;

        // (after BodyHeat clears the hook on a fresh start, SubsystemRegistration; added to whatever else is hooked)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            var before = BodyHeat.SpecialAreaAt;
            if (before == null) BodyHeat.SpecialAreaAt = At;
            else BodyHeat.SpecialAreaAt = (w, p) => before(w, p) + At(w, p);
        }

        /// <summary>The top of the Hollow's cavern (its roof at its highest) - as WorldGenerator.HollowTopY works it out - or
        /// int.MinValue when the world has none.</summary>
        public static int TopY(BlockWorld world)
        {
            var g = world != null ? world.generator : null;
            if (g == null || !g.hollow || g.worldBottomY == int.MinValue) return int.MinValue;
            bool shallow = g.worldBottomY > -256;   // (worlds made before the deep world keep the old low Hollow, 12 - 19 tall)
            return g.worldBottomY + (shallow ? 19 : Mathf.Max(g.hollowHeight.x, g.hollowHeight.y));
        }

        /// <summary>The Hollow's pull at p, in steps (0 outside it).</summary>
        public static float At(BlockWorld world, Vector3 p)
        {
            int top = TopY(world);
            if (top == int.MinValue) return 0f;
            if (p.y > top + AboveReach) return 0f;
            if (p.y > top) return Cavern * (1f - (p.y - top) / AboveReach);   // (in the rock over its roof)
            float lava = NearestLava(world, p);
            return lava <= AtReach ? AtLava : lava <= NearReach ? NearLava : Cavern;
        }

        // the nearest lava round p within NearReach across, looked for from a little under to a little over (it lies in the floor's dips)
        static float NearestLava(BlockWorld world, Vector3 p)
        {
            int r = Mathf.CeilToInt(NearReach);
            var c = Vector3Int.FloorToInt(p);
            float best = float.MaxValue;
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                    for (int y = -4; y <= 2; y++)
                    {
                        var at = new Vector3Int(c.x + x, c.y + y, c.z + z);
                        ushort id = world.GetBlockId(at);
                        if (!world.IsLiquidId(id) || !world.GlowsId(id)) continue;
                        float d = Vector3.Distance(p, (Vector3)at + Vector3.one * 0.5f);
                        if (d < best) best = d;
                    }
            return best;
        }
    }
}
