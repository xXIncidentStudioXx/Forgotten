using UnityEngine;

namespace Forgotten.Blocks
{
    // Stone layers deep down (2026-10-30, user: "Lets make 2 new stone types for under ground so the bottem half of the world can be
    // made out off diffrent stone and the bottem half of that another material"):
    //  - Old Stone: the bottom half of the world, from halfway between the ground (Base Height) and the world's floor - darker,
    //    colder, harder stone in thin flat layers;
    //  - Deep Stone: the bottom half of that (the lowest quarter), down round the Hollow - the unbreakable floor's dark mottle,
    //    a shade lighter (18:34, user: "Lets have it not scorched and just slightly lighter than unbrakable stone"; it was
    //    Scorched Stone, reddish-black, until then).
    // Only the plain stone the world is filled with (the fill block) turns: not clay, earth, the Hollow's floor, lava or anything
    // else. Each border wobbles up and down a few blocks across the world (StrataWobble), and the two stones are mixed together
    // for a few blocks either side of it (StrataBlend), so the change is ragged, not a flat line.
    // Only in deep worlds (StrataMinDepth: the old 64-deep worlds keep their stone).
    public partial class WorldGenerator
    {
        // Set by BlockWorld: the two deep stones (0 = that one doesn't exist: the stone above carries on down).
        [System.NonSerialized] public ushort oldStoneId, deepStoneId;

        const int StrataMinDepth = 256;     // (a world must go at least this far below the ground to have the layers)
        const float StrataWobble = 6f;      // how far (blocks) a border rises and falls across the world
        const int StrataBlend = 3;          // the two stones mixed this many blocks either side of a border

        bool StrataOn => (oldStoneId != BlockRegistry.Air || deepStoneId != BlockRegistry.Air)
                         && worldBottomY != int.MinValue && Mathf.RoundToInt(baseHeight) - worldBottomY >= StrataMinDepth;

        // The two borders over this column: where Old Stone starts (b1, halfway down), and Deep Stone (b2, three quarters).
        void StrataBorders(int x, int z, out int b1, out int b2)
        {
            UpdateOffsets();
            int top = Mathf.RoundToInt(baseHeight);
            int depth = top - worldBottomY;
            float w1 = (Mathf.PerlinNoise(x * 0.021f + offsetX * 0.37f + 311.7f, z * 0.021f + offsetZ * 0.37f + 47.9f) - 0.5f) * 2f * StrataWobble
                     + (Mathf.PerlinNoise(x * 0.11f + offsetZ * 0.23f + 5.3f, z * 0.11f + offsetX * 0.23f + 812.1f) - 0.5f) * 3f;
            float w2 = (Mathf.PerlinNoise(x * 0.019f + offsetZ * 0.41f + 93.1f, z * 0.019f + offsetX * 0.41f + 618.3f) - 0.5f) * 2f * StrataWobble
                     + (Mathf.PerlinNoise(x * 0.12f + offsetX * 0.19f + 701.9f, z * 0.12f + offsetZ * 0.19f + 33.3f) - 0.5f) * 3f;
            b1 = top - depth / 2 + Mathf.RoundToInt(w1);
            b2 = top - depth * 3 / 4 + Mathf.RoundToInt(w2);
        }

        // Which stone the fill becomes at height y under borders b1 and b2 (mixed near each border).
        ushort StrataStone(int x, int y, int z, int b1, int b2, ushort fill)
        {
            if (y > b1 + StrataBlend) return fill;
            ushort old = oldStoneId != BlockRegistry.Air ? oldStoneId : fill;
            ushort deep = deepStoneId != BlockRegistry.Air ? deepStoneId : old;
            ushort upper = fill, lower = old;
            int border = b1;
            if (y <= b1 - StrataBlend - 1)
            {
                if (y > b2 + StrataBlend) return old;
                if (y < b2 - StrataBlend) return deep;
                upper = old; lower = deep; border = b2;
            }
            // within the blend: the deeper stone more likely the further down (a 1-in-(2·Blend+2) step each block)
            int below = border + StrataBlend - y;   // 0 at the top of the blend .. 2·Blend at its bottom
            uint r = Hash(x * 7 + y * 131, z * 13 - y * 17, seed + 8821);
            return (r % (uint)(2 * StrataBlend + 2)) <= (uint)below ? lower : upper;
        }

        /// <summary>The block with the deep stone layers in it: plain fill stone turned to Old Stone or Deep Stone by depth.</summary>
        ushort Strata(ushort b, int x, int y, int z, ushort fill)
        {
            if (b != fill || b == BlockRegistry.Air || !StrataOn) return b;
            int top = Mathf.RoundToInt(baseHeight);
            if (y > top - (top - worldBottomY) / 2 + (int)StrataWobble + 3 + StrataBlend) return b;   // (well above the first border: nothing to do)
            StrataBorders(x, z, out int b1, out int b2);
            return StrataStone(x, y, z, b1, b2, fill);
        }

        // The deep stone layers put into a chunk as made (Fill, after everything that cuts or adds stone).
        void FillStrata(Chunk chunk, ushort fill)
        {
            if (!StrataOn || fill == BlockRegistry.Air) return;
            Vector3Int o = chunk.Origin;
            int top = Mathf.RoundToInt(baseHeight);
            int highest = top - (top - worldBottomY) / 2 + (int)StrataWobble + 3 + StrataBlend;
            if (o.y > highest) return;   // (the whole chunk is above the first border)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                StrataBorders(wx, wz, out int b1, out int b2);
                int yTop = Mathf.Min(Chunk.Size - 1, b1 + StrataBlend - o.y);
                for (int y = 0; y <= yTop; y++)
                {
                    int i = Chunk.Index(x, y, z);
                    if (chunk.data[i] != fill) continue;
                    chunk.data[i] = StrataStone(wx, o.y + y, wz, b1, b2, fill);
                }
            }
        }
    }
}
