using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace Forgotten.Blocks
{
    // ------------------------------------------------------------------------------------------------
    // Great shafts (2026-10-27, user: "lets add a chunk size shafts that are 3-7 chunks deep and are ribbed with paths
    // around them as they go down and can pirce the hollow"):
    //  - A square hole exactly one chunk column across (32 x 32, on the chunk grid), 3-7 chunks (96-224 blocks) deep.
    //  - Floors two blocks out from its walls all the way round, one every greatShaftFloorEvery blocks down, with no
    //    stairs between them (21:24, user: "lets have 2 blocks out floors with no stairs anymore"; until then a path wound
    //    down round the walls, and until 21:15 ribs ringed them).
    //  - All buried (none open at the surface since 21:15): found by digging, a cave, tunnel or
    //    ravine. Some go down through the Hollow's roof, the floors ending at its roof.
    //  - As common as ravines (21:24, user: "lets make it as common as ravines"): as many to the area as the ravines of
    //    every kind and depth band, so a square of 5 x 5 chunk columns may hold several. In the land (not near the wall's
    //    foot or the sea) or wholly in the wall's rock.
    // Settings under "Great shafts".
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        [Header("Great shafts")]
        [Tooltip("Huge square shafts a chunk across, with floors round their walls every so far down.")]
        public bool greatShafts = true;
        [Tooltip("How common great shafts are next to ravines: 1 = as many to the area as the ravines (surface and every underground band together), 2 = twice as many.")]
        [Range(0f, 4f)] public float greatShaftRavineRatio = 2f;   // (21:36, user: "they still seem rare": 2, was greatShaftsPerRavine 1 - renamed so the new default applies; greatShaftOdds 0.6 a square before 21:24)
        [Tooltip("Blocks between one floor and the next down a great shaft.")]
        [Range(4, 64)] public int greatShaftFloorEvery = 16;
        [Tooltip("Tunnel mazes whose square lies within 64 blocks of a great shaft start from a doorway in its wall at one of its floors, so the shaft joins them into one giant maze.")]
        public bool greatShaftGigaMazes = true;
        [Tooltip("Shallowest and deepest a great shaft goes, in chunks (32 blocks each).")]
        public Vector2Int greatShaftChunks = new Vector2Int(3, 7);
        [Tooltip("Share of the buried ones that go down through the Hollow's roof.")]
        [Range(0f, 1f)] public float greatShaftPierceChance = 0.3f;

        const int ShaftRegion = 5;          // chunk columns to a side of the square that may hold one (8 until 20:53)

        sealed class GreatShaft
        {
            public int cx, cz;              // its chunk column
            public int top, bottom;         // the hole's highest and lowest air (the first floor is greatShaftFloorEvery under top)
            public bool surface;            // open to the sky: each column is cut up to its own ground (or the wall's top)
            public bool wall;               // in the wall's rock (2026-10-27 20:53, user: "lets am make the gen in the wall as well")
        }

        readonly ConcurrentDictionary<long, GreatShaft[]> greatShaftCache = new ConcurrentDictionary<long, GreatShaft[]>();
        static readonly GreatShaft[] NoShafts = new GreatShaft[0];
        [NonSerialized] int greatShaftKey = int.MinValue;

        bool GreatShaftsOn => greatShafts && (greatShaftRavineRatio > 0f || HShaftsOn);   // (or just the horizontal ones: WorldGeneratorHShafts.cs)

        // The great shafts of the square of ShaftRegion x ShaftRegion chunk columns (rx, rz).
        GreatShaft[] GreatShaftsIn(int rx, int rz)
        {
            int key = unchecked(seed * 31 + (int)worldType * 1009 + wallDistance * 13 + wallCenter.x * 17 + wallCenter.y * 19 + worldBottomY * 3 + wallRise * 7
                                + Mathf.RoundToInt(greatShaftRavineRatio * 1000f) * 23 + greatShaftFloorEvery * 29);
            if (greatShaftKey != key) { greatShaftCache.Clear(); greatShaftKey = key; }
            long k = ((long)rx << 32) ^ (uint)rz;
            if (!greatShaftCache.TryGetValue(k, out var list)) { list = MakeGreatShafts(rx, rz); greatShaftCache[k] = list; }
            return list;
        }

        // The great shaft in chunk column (gx, gz), if there is one.
        GreatShaft GreatShaftFor(int gx, int gz)
        {
            foreach (var s in GreatShaftsIn(FloorDiv(gx, ShaftRegion), FloorDiv(gz, ShaftRegion)))
                if (s.cx == gx && s.cz == gz) return s;
            return null;
        }

        // How many great shafts a square should hold on average: the ravines' count to the same area (a surface one and one
        // in each underground band may lie in each square of ravineSpacing), times greatShaftRavineRatio.
        float GreatShaftsPerSquare()
        {
            float perRavineSquare = ravineSurfaceChance + ravineUndergroundChance * RavineBands;
            float ravineArea = Mathf.Max(48, ravineSpacing), shaftArea = ShaftRegion * Chunk.Size;
            return greatShaftRavineRatio * perRavineSquare * (shaftArea * shaftArea) / (ravineArea * ravineArea);
        }

        GreatShaft[] MakeGreatShafts(int rx, int rz)
        {
            float want = GreatShaftsPerSquare();
            uint hc = Hash(rx * 3 + 17, rz * 5 - 3, seed + 6661);
            int count = Mathf.FloorToInt(want) + (((hc % 10000) / 10000f) < want - Mathf.Floor(want) ? 1 : 0);
            count = Mathf.Min(count, 8);
            if (count <= 0) return NoShafts;
            var list = new System.Collections.Generic.List<GreatShaft>(count);
            for (int t = 0; t < count * 12 && list.Count < count; t++)   // (more tries than wanted: some spots won't do - by the wall's foot, across its face)
            {
                uint hx = Hash(rx * 7 + t * 131, rz * 11 - t * 17, seed + 6679);
                int cx = rx * ShaftRegion + (int)(hx % ShaftRegion), cz = rz * ShaftRegion + (int)((hx >> 8) % ShaftRegion);
                bool clash = false;   // (never side by side: a column of rock at least between two)
                foreach (var o in list) if (Mathf.Abs(o.cx - cx) <= 1 && Mathf.Abs(o.cz - cz) <= 1) { clash = true; break; }
                if (clash) continue;
                var s = MakeGreatShaft(cx, cz, rx * 7919 + t * 104729, rz * 6151 - t * 15485863);
                if (s != null) list.Add(s);
            }
            return list.Count == 0 ? NoShafts : list.ToArray();
        }

        GreatShaft MakeGreatShaft(int cx, int cz, int rx, int rz)
        {
            uint h = Hash(rx * 3 + 17, rz * 5 - 3, seed + 6661);
            uint h2 = Hash(rz, rx, seed + 6673);
            int S = Chunk.Size, x0 = cx * S, z0 = cz * S;
            // all in the land (and not near the wall), or all in the wall's rock (not past the world's edge) - never across the
            // wall's face: the four corners and the middle, 8 out
            int groundMin = int.MaxValue, inWall = 0;
            for (int k = 0; k < 5; k++)
            {
                int px = k == 4 ? x0 + S / 2 : x0 + (k % 2 == 0 ? -8 : S + 7), pz = k == 4 ? z0 + S / 2 : z0 + (k < 2 ? -8 : S + 7);
                if (OutsideWorld(px, pz)) return null;
                if (InWall(px, pz)) { inWall++; groundMin = Mathf.Min(groundMin, WallHillTopAt(px, pz)); continue; }
                if (NearWall(px, pz)) return null;
                int g = HeightAt(px, pz);
                // (under the sea and lakes too since 21:36, user: "they still seem rare" - all buried now, 12+ under the bed)
                groundMin = Mathf.Min(groundMin, g);
            }
            if (inWall != 0 && inWall != 5) return null;
            bool wallShaft = inWall == 5;
            int lo = Mathf.Max(1, Mathf.Min(greatShaftChunks.x, greatShaftChunks.y)), hi = Mathf.Max(greatShaftChunks.x, greatShaftChunks.y);
            int depth = (lo + (int)((h2 >> 12) % (uint)(hi - lo + 1))) * S;
            bool deepWorld = worldBottomY != int.MinValue;
            int roof = deepWorld ? HollowTopY : int.MinValue / 2;       // (the Hollow's highest ceiling)
            var s = new GreatShaft { cx = cx, cz = cz, wall = wallShaft };
            float roll2 = ((h >> 4) % 1000u) / 1000f;
            // (never open at the surface, 2026-10-27 21:15, user: "lets have the chunk shafts not pearce the suface": all buried,
            // their top at least 12 under the lowest ground round them - found by digging, a cave, tunnel or ravine)
            if (deepWorld && roll2 < greatShaftPierceChance)
            {
                s.top = roof - 8 + depth;                                 // (its bottom 8 under the Hollow's highest ceiling: through the roof)
                if (s.top > groundMin - 12) s.top = groundMin - 12;
            }
            else
            {
                int highest = groundMin - 12, lowest = (deepWorld ? roof + 8 : worldBottomY + 8) + depth;
                if (lowest > highest) lowest = highest;
                // (2026-10-27 21:44, user: "im only seeing them around and bellow y -500": the roll was (h >> 20) % 10000, but h >> 20
                //  is only 12 bits (0..4095), so it never got past 41% of the way up - every shaft sat in the deepest part.
                //  Now a full 0..1 roll, so their tops spread evenly from 12 under the ground down to just over the Hollow.)
                float up = (Hash(rz * 13 + 5, rx * 11 - 7, seed + 6689) % 100000u) / 100000f;
                s.top = lowest + (int)(up * (highest - lowest));
            }
            s.bottom = s.top - depth + 1;
            if (deepWorld) s.bottom = Mathf.Max(s.bottom, roof - 8);   // (never further than just through the roof)
            else s.bottom = Mathf.Max(s.bottom, -60);
            if (s.bottom > s.top - 16) return null;
            if (!BoxClearOfBoulders(x0, s.bottom, z0, x0 + S - 1, s.top, z0 + S - 1)) return null;   // (not through a chunk boulder: 22:31)
            return s;
        }

        int ShaftGround(GreatShaft s, int x, int z) => s.wall ? WallHillTopAt(x, z) : HeightAt(x, z);

        // Is this cell of the shaft's square on its floors' ring (the two cells in from the walls)?
        static bool ShaftOnLedge(int lx, int lz)
        {
            const int E = Chunk.Size - 1;   // 31
            return lx <= 1 || lz <= 1 || lx >= E - 1 || lz >= E - 1;
        }

        // ---- floors on the mazes' levels (21:46, user: "lets also make sure the connecting mazes line up with the floors"):
        // the tunnel mazes' passages lie on a grid of levels (EntranceY + k * tunnelLevelStep, their floor-level air), so the
        // shafts' floors are put on that same grid - every greatShaftFloorEvery blocks rounded to a whole number of levels,
        // counted from the same height in every shaft - and a floor's top is a level's floor. A maze passage may only meet
        // a great shaft standing on one of its floors (MazeMeetsShaftOk): no stairs, spiral shafts or passages at other
        // heights break into one.
        [NonSerialized] int floorGridY, floorGridSeed = int.MinValue;
        int FloorGridY()
        {
            if (floorGridSeed != seed) { floorGridY = EntranceY(); floorGridSeed = seed; }   // (y written before the seed: a racing reader at worst works it out again)
            return floorGridY;
        }
        int ShaftFloorEvery()
        {
            int step = Mathf.Max(tunnelLevelStep, 2);
            return Mathf.Max(step, Mathf.RoundToInt(Mathf.Max(4, greatShaftFloorEvery) / (float)step) * step);
        }

        // Is there a floor at this height? Where the air over it is on the mazes' grid of levels, every ShaftFloorEvery
        // blocks, with headroom under the shaft's top.
        bool ShaftFloorAt(GreatShaft s, int y)
        {
            if (y >= s.top - 2 || y < s.bottom) return false;
            int every = ShaftFloorEvery();
            return ((y + 1 - FloorGridY()) % every + every) % every == 0;
        }

        // May a maze passage (box x0..x1, y0..y1, z0..z1, its floor-level air at y0) be dug here? Not into a great shaft's
        // column unless it's level (not a staircase or spiral shaft) and stands on one of that shaft's floors.
        bool MazeMeetsShaftOk(int x0, int y0, int z0, int x1, int y1, int z1, bool level)
        {
            if (!BoxClearOfBoulders(x0, y0, z0, x1, y1, z1)) return false;   // (nor into a chunk boulder: 22:31, WorldGeneratorCaves.cs)
            if (!GreatShaftsOn) return true;
            int S = Chunk.Size;
            for (int gz = FloorDiv(z0, S); gz <= FloorDiv(z1, S); gz++)
            for (int gx = FloorDiv(x0, S); gx <= FloorDiv(x1, S); gx++)
            {
                var s = GreatShaftFor(gx, gz);
                if (s != null && y1 + 1 >= s.bottom && y0 - 1 <= s.top)   // (touching its air from above or below counts too)
                {
                    if (!level || !ShaftFloorAt(s, y0 - 1)) return false;
                    if (worldBottomY != int.MinValue && y0 - 1 <= HollowTopY) return false;
                }
                foreach (var hs in HShaftsAt(gx, gz))   // (horizontal ones, 22:16: only standing on their floor)
                {
                    if (y1 + 1 < hs.bottom || y0 - 1 > hs.top) continue;
                    if (!level || y0 != hs.bottom) return false;
                }
            }
            return true;
        }

        // ---- giga mazes (21:27, user: "lets have them pull near buy mazes to them to make a giga maze"): a tunnel maze whose
        // square lies within MazePullReach of a great shaft (greatShaftGigaMazes) always grows (whatever chainChance says) and starts
        // from a doorway in the shaft's wall, standing on one of its floors (within the maze's depth band), on the side
        // facing the square, heading straight out. Every maze round a shaft, at every depth, so opens onto it: the shaft is
        // the hub that joins them into one.
        // (the doorway must lie within MazePullReach of the maze's square: the chunks look for mazes that much further out)
        const int MazePullReach = 64;
        bool GigaMazesOn => GreatShaftsOn && greatShaftGigaMazes;

        bool ShaftDoorFor(int sqX0, int sqZ0, int sqSize, int yLo, int yHi, uint h, out int ax, out int y, out int az, out int dir)
        {
            ax = az = y = 0; dir = -1;
            if (!GigaMazesOn) return false;
            int midX = sqX0 + sqSize / 2, midZ = sqZ0 + sqSize / 2;
            int S = Chunk.Size, R = ShaftRegion * S, pull = sqSize / 2 + MazePullReach + S;
            GreatShaft best = null; float bestD = float.MaxValue;
            for (int rz = FloorDiv(midZ - pull - S, R); rz <= FloorDiv(midZ + pull, R); rz++)
            for (int rx = FloorDiv(midX - pull - S, R); rx <= FloorDiv(midX + pull, R); rx++)
                foreach (var s in GreatShaftsIn(rx, rz))
                {
                    float dx = s.cx * S + S / 2f - midX, dz = s.cz * S + S / 2f - midZ, d = dx * dx + dz * dz;
                    if (d > (float)pull * pull || d >= bestD) continue;
                    if (s.top <= yLo || s.bottom >= yHi) continue;
                    best = s; bestD = d;
                }
            if (best == null) return false;
            // the floors within the band (and over the Hollow's roof, with room for the passage)
            int every = ShaftFloorEvery(), grid = FloorGridY();
            int fHi = Mathf.Min(yHi - 2, best.top - 3), fLo = Mathf.Max(yLo, best.bottom);
            if (worldBottomY != int.MinValue) fLo = Mathf.Max(fLo, HollowTopY + 2);
            // the floors there: floor tops f with (f + 1 - grid) a multiple of every
            int kLo = Mathf.CeilToInt((fLo + 1 - grid) / (float)every), kHi = Mathf.FloorToInt((fHi + 1 - grid) / (float)every);
            if (kHi < kLo) return false;
            int floorY = grid + (kLo + (int)(h % (uint)(kHi - kLo + 1))) * every - 1;
            y = floorY + 1;   // (the passage's floor-level air: standing on the shaft's floor, on the mazes' grid)
            // the side facing the square's middle, somewhere along it
            int x0 = best.cx * S, z0 = best.cz * S;
            float ox = midX - (x0 + S / 2f), oz = midZ - (z0 + S / 2f);
            int along = 2 + (int)((h >> 12) % (uint)(S - 5));
            if (Mathf.Abs(ox) >= Mathf.Abs(oz))
            {
                if (ox >= 0) { ax = x0 + S - 2; dir = 0; } else { ax = x0; dir = 2; }
                az = z0 + along;
            }
            else
            {
                if (oz >= 0) { az = z0 + S - 2; dir = 1; } else { az = z0; dir = 3; }
                ax = x0 + along;
            }
            // close enough to the square? (its 2x2 corner within MazePullReach of it)
            int gx = Mathf.Max(0, Mathf.Max(sqX0 - ax, ax + 1 - (sqX0 + sqSize - 1)));
            int gz = Mathf.Max(0, Mathf.Max(sqZ0 - az, az + 1 - (sqZ0 + sqSize - 1)));
            return gx <= MazePullReach && gz <= MazePullReach;
        }

        /// <summary>0 = not in a great shaft; 1 = in its hole (air); 2 = one of its floors (stone).</summary>
        int GreatShaftAt(int x, int y, int z)
        {
            if (!GreatShaftsOn) return 0;
            int v = VerticalShaftAt(x, y, z);
            if (v != 0) return v;
            return HShaftAt(x, y, z) ? 1 : 0;   // (a horizontal one's bore: WorldGeneratorHShafts.cs)
        }

        int VerticalShaftAt(int x, int y, int z)
        {
            int S = Chunk.Size;
            var s = GreatShaftFor(FloorDiv(x, S), FloorDiv(z, S));
            if (s == null || y < s.bottom) return 0;
            int lx = x - s.cx * S, lz = z - s.cz * S;
            if (y > s.top)
            {
                if (!s.surface) return 0;
                return y <= ShaftGround(s, x, z) + 1 ? 1 : 0;        // (a pit: open all the way up to its own ground, or the wall's top)
            }
            if (!ShaftOnLedge(lx, lz)) return 1;
            if (worldBottomY != int.MinValue && y <= HollowTopY) return 1;   // (no floors where the Hollow may be: they end at its roof)
            return ShaftFloorAt(s, y) ? 2 : 1;   // (floors two out from the walls, no stairs: 21:24)
        }

        // A chunk's piece of a great shaft (after its land, ravines and caves; before the tunnels, bulbs, sea and trees).
        void CarveGreatShafts(Chunk chunk, ushort fill)
        {
            if (!GreatShaftsOn) return;
            Vector3Int o = chunk.Origin;
            int S = Chunk.Size;
            int gx = FloorDiv(o.x, S), gz = FloorDiv(o.z, S);
            var s = GreatShaftFor(gx, gz);
            var hs = HShaftsAt(gx, gz);   // (and the horizontal ones through this column, 22:16)
            int yLo = int.MaxValue, yHi = int.MinValue;
            if (s != null) { yLo = s.bottom; yHi = s.surface ? int.MaxValue : s.top; }
            foreach (var h in hs) { yLo = Mathf.Min(yLo, h.bottom); yHi = Mathf.Max(yHi, h.top); }
            if (yLo > yHi || o.y > yHi || o.y + S - 1 < yLo) return;
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                int top = s != null && s.surface ? Mathf.Max(yHi, ShaftGround(s, wx, wz) + 1) : yHi;
                int y0 = Mathf.Max(o.y, yLo), y1 = Mathf.Min(o.y + S - 1, top);
                for (int wy = y0; wy <= y1; wy++)
                {
                    int i = Chunk.Index(x, wy - o.y, z);
                    ushort b = chunk.data[i];
                    if (b == floorId || b == lavaId || (waterId != BlockRegistry.Air && b == waterId)) continue;
                    int k = GreatShaftAt(wx, wy, wz);
                    if (k == 2) chunk.data[i] = fill;
                    else if (k == 1) chunk.data[i] = BlockRegistry.Air;
                }
            }
        }
    }
}
