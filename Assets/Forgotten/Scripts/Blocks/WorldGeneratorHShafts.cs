using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    // ------------------------------------------------------------------------------------------------
    // Horizontal great shafts (2026-10-27 22:16, user: "lets add horizontal great shafts"):
    //  - A straight square bore one chunk across and one chunk tall (32 x 32), running along x or z, 3-7 chunks long
    //    (horizontalShaftChunks), on the chunk grid sideways (it fills whole chunk columns along its length). Flat floor,
    //    flat ends, all buried: its roof at least 12 under the lowest ground along it (or the wall's top - they may run
    //    into or through the wall's rock - or the bed under water). Never into the Hollow: its floor 8 or more over the
    //    Hollow's roof.
    //  - Its floor is on the great shafts' floor grid (ShaftFloorEvery from the mazes' levels), so where one meets a
    //    vertical great shaft its floor is level with one of that shaft's floors, and a maze passage may only meet one
    //    standing on its floor (MazeMeetsShaftOk), as with the vertical ones.
    //  - How common: horizontalShaftRavineRatio times the ravines' count to the area (as the vertical ones).
    // A block in one is part of a great shaft (GreatShaftAt answers 1, air): so trees, bulbs, maze steps, the Hollow's
    // roof and everything else that keeps clear of great shafts keeps clear of these too.
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        [Tooltip("Horizontal great shafts: straight square bores a chunk across and a chunk tall, running along x or z.")]
        public bool horizontalShafts = true;
        [Tooltip("How common horizontal great shafts are next to ravines: 1 = as many to the area as the ravines.")]
        [Range(0f, 4f)] public float horizontalShaftRavineRatio = 1f;
        [Tooltip("Shortest and longest a horizontal great shaft runs, in chunks (32 blocks each).")]
        public Vector2Int horizontalShaftChunks = new Vector2Int(3, 7);

        const int HShaftHeight = 32;

        sealed class HShaft
        {
            public int cx0, cz0;       // its first chunk column (the low end)
            public bool alongX;
            public int len;            // chunk columns long
            public int bottom, top;    // its lowest and highest air (bottom: standing on its floor)
            public bool Covers(int gx, int gz) => alongX ? gz == cz0 && gx >= cx0 && gx < cx0 + len
                                                         : gx == cx0 && gz >= cz0 && gz < cz0 + len;
        }

        readonly ConcurrentDictionary<long, HShaft[]> hShaftRegions = new ConcurrentDictionary<long, HShaft[]>();
        readonly ConcurrentDictionary<long, HShaft[]> hShaftColumns = new ConcurrentDictionary<long, HShaft[]>();
        static readonly HShaft[] NoHShafts = new HShaft[0];
        [NonSerialized] int hShaftKey = int.MinValue;

        bool HShaftsOn => greatShafts && horizontalShafts && horizontalShaftRavineRatio > 0f;
        int HShaftMaxLen => Mathf.Clamp(Mathf.Max(horizontalShaftChunks.x, horizontalShaftChunks.y), 1, 16);

        void HShaftCheckKey()
        {
            int key = unchecked(seed * 31 + (int)worldType * 1009 + wallDistance * 13 + wallCenter.x * 17 + wallCenter.y * 19 + worldBottomY * 3 + wallRise * 7
                                + Mathf.RoundToInt(horizontalShaftRavineRatio * 1000f) * 23 + horizontalShaftChunks.x * 37 + horizontalShaftChunks.y * 41
                                + greatShaftFloorEvery * 29 + tunnelLevelStep * 43);
            if (hShaftKey != key) { hShaftRegions.Clear(); hShaftColumns.Clear(); hShaftKey = key; }
        }

        // The horizontal great shafts started in square (rx, rz) of ShaftRegion x ShaftRegion chunk columns.
        HShaft[] HShaftsIn(int rx, int rz)
        {
            HShaftCheckKey();
            long k = ((long)rx << 32) ^ (uint)rz;
            if (!hShaftRegions.TryGetValue(k, out var list)) { list = MakeHShafts(rx, rz); hShaftRegions[k] = list; }
            return list;
        }

        // The horizontal great shafts running through chunk column (gx, gz).
        HShaft[] HShaftsAt(int gx, int gz)
        {
            if (!HShaftsOn) return NoHShafts;
            HShaftCheckKey();
            long k = ((long)gx << 32) ^ (uint)gz;
            if (hShaftColumns.TryGetValue(k, out var got)) return got;
            List<HShaft> found = null;
            int m = HShaftMaxLen;
            for (int rz = FloorDiv(gz - m, ShaftRegion); rz <= FloorDiv(gz + m, ShaftRegion); rz++)
            for (int rx = FloorDiv(gx - m, ShaftRegion); rx <= FloorDiv(gx + m, ShaftRegion); rx++)
                foreach (var h in HShaftsIn(rx, rz))
                    if (h.Covers(gx, gz)) (found ??= new List<HShaft>(1)).Add(h);
            var arr = found == null ? NoHShafts : found.ToArray();
            if (hShaftColumns.Count > 200000) hShaftColumns.Clear();
            hShaftColumns[k] = arr;
            return arr;
        }

        HShaft[] MakeHShafts(int rx, int rz)
        {
            float perRavineSquare = ravineSurfaceChance + ravineUndergroundChance * RavineBands;
            float ravineArea = Mathf.Max(48, ravineSpacing), shaftArea = ShaftRegion * Chunk.Size;
            float want = horizontalShaftRavineRatio * perRavineSquare * (shaftArea * shaftArea) / (ravineArea * ravineArea);
            uint hc = Hash(rx * 5 - 11, rz * 3 + 29, seed + 7717);
            int count = Mathf.FloorToInt(want) + (((hc % 10000) / 10000f) < want - Mathf.Floor(want) ? 1 : 0);
            count = Mathf.Min(count, 6);
            if (count <= 0) return NoHShafts;
            var list = new List<HShaft>(count);
            for (int t = 0; t < count * 12 && list.Count < count; t++)
            {
                var h = MakeHShaft(rx, rz, t);
                if (h == null) continue;
                bool clash = false;   // (not running alongside one already here, at the same heights)
                foreach (var o in list)
                    if (o.alongX == h.alongX && Mathf.Abs((o.alongX ? o.cz0 - h.cz0 : o.cx0 - h.cx0)) <= 1
                        && h.bottom <= o.top + 8 && o.bottom <= h.top + 8) { clash = true; break; }
                if (!clash) list.Add(h);
            }
            return list.Count == 0 ? NoHShafts : list.ToArray();
        }

        HShaft MakeHShaft(int rx, int rz, int t)
        {
            uint h1 = Hash(rx * 13 + t * 7919, rz * 17 - t * 104729, seed + 7723);
            uint h2 = Hash(rz * 19 + t * 31, rx * 23 + t * 15485863, seed + 7727);
            uint h3 = Hash(rx * 29 - t * 6151, rz * 31 + t * 977, seed + 7741);
            int S = Chunk.Size;
            int cx = rx * ShaftRegion + (int)(h1 % ShaftRegion), cz = rz * ShaftRegion + (int)((h1 >> 8) % ShaftRegion);
            bool alongX = ((h1 >> 16) & 1) == 0;
            int lo = Mathf.Max(1, Mathf.Min(horizontalShaftChunks.x, horizontalShaftChunks.y)), hi = HShaftMaxLen;
            int len = lo + (int)(h2 % (uint)(hi - lo + 1));
            bool back = ((h1 >> 17) & 1) == 1;   // (runs back from its square's column, or on from it)
            var s = new HShaft { alongX = alongX, len = len, cx0 = cx, cz0 = cz };
            if (back) { if (alongX) s.cx0 = cx - len + 1; else s.cz0 = cz - len + 1; }
            // the ground along it: each column's four corners (8 out) and middle; never past the world's edge
            int groundMin = int.MaxValue;
            for (int i = 0; i < len; i++)
            {
                int gx = alongX ? s.cx0 + i : s.cx0, gz = alongX ? s.cz0 : s.cz0 + i;
                int x0 = gx * S, z0 = gz * S;
                for (int k = 0; k < 5; k++)
                {
                    int px = k == 4 ? x0 + S / 2 : x0 + (k % 2 == 0 ? -8 : S + 7), pz = k == 4 ? z0 + S / 2 : z0 + (k < 2 ? -8 : S + 7);
                    if (OutsideWorld(px, pz)) return null;
                    int g = InWall(px, pz) ? WallHillTopAt(px, pz) : HeightAt(px, pz);
                    groundMin = Mathf.Min(groundMin, g);
                }
            }
            // its floor: on the floor grid, between 8 over the Hollow's roof (or near the old world's bottom) and low enough
            // that its roof is 12 under the ground
            bool deepWorld = worldBottomY != int.MinValue;
            int lowestBottom = deepWorld ? HollowTopY + 9 : -58;
            int highestBottom = groundMin - 12 - HShaftHeight + 1;
            int every = ShaftFloorEvery(), grid = FloorGridY();
            int kLo = Mathf.CeilToInt((lowestBottom - grid) / (float)every), kHi = Mathf.FloorToInt((highestBottom - grid) / (float)every);
            if (kHi < kLo) return null;
            float roll = (h3 % 100000u) / 100000f;
            s.bottom = grid + (kLo + Mathf.Min(kHi - kLo, (int)(roll * (kHi - kLo + 1)))) * every;
            s.top = s.bottom + HShaftHeight - 1;
            int ex0 = s.cx0 * S, ez0 = s.cz0 * S;   // (not through a chunk boulder: 22:31)
            if (!BoxClearOfBoulders(ex0, s.bottom, ez0, ex0 + (alongX ? len * S : S) - 1, s.top, ez0 + (alongX ? S : len * S) - 1)) return null;
            return s;
        }

        // Is this block in a horizontal great shaft's bore?
        bool HShaftAt(int x, int y, int z)
        {
            if (!HShaftsOn) return false;
            int S = Chunk.Size;
            foreach (var s in HShaftsAt(FloorDiv(x, S), FloorDiv(z, S)))
                if (y >= s.bottom && y <= s.top) return true;
            return false;
        }
    }
}
