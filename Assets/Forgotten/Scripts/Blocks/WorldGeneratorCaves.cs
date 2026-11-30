using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    // ------------------------------------------------------------------------------------------------
    // Caves (2026-10-27, user: "lets look at 1.73 cave gen", then "ok lets add caves"): Minecraft Beta 1.7.3's
    // MapGenCaves, ported - "worms" that wander through the stone carving a sphere at each step.
    //  - The land is split into 16 x 16 source cells (Beta's chunks). Each makes rand(rand(rand(40)+1)+1) cave
    //    starts, but only one cell in 18 makes any (caveStartChance; Beta's 15 until 22:42), so most of the land is solid and now and then
    //    a big tangled system.
    //  - A start sits at a random spot in its cell, at Beta height rand(rand(120)+8) (leaning low), here
    //    Beta y - 59 (Beta's sea, 63, at our SeaLevel): from about 51 under the sea's top to the top of the hills.
    //  - One start in 4 first hollows out a room (a sphere up to 7.5 across, half as tall) and sends 1-4 tunnels from it.
    //  - A tunnel: width rand*2 + rand (one in 10 much wider), heading random, pitch within +-1/8; it walks about
    //    84-112 steps of a block, turning a little each step (its turning drifts and settles), climbing or diving
    //    (one in 6 steep), each step carving a sphere 1.5 + sin(pi t) x width across (flat-floored: the bottom 30%
    //    cut off), skipping one step in 4. Halfway-ish a tunnel wider than 1 splits into two going off sideways
    //    and stops.
    // All the way down and up into the wall (2026-10-27 19:50, user: "lets make all caves go down to the hollow and up in to
    // the wall"): Beta's caves fill 128 blocks of height; here a source cell rolls Beta's dice once for every 128 blocks
    // from just under the Hollow's ceiling (so the deepest break into the Hollow) up to the land's top - and in the
    // wall's columns up to near the wall's top, the caves running on into the wall's rock (never through its top: the
    // top 4 blocks are kept). Each band's starts lean low within it, as Beta's do. Caves are kept in 32-block-tall
    // pieces of each column cell, so a lookup only checks the ones near its height.
    // Changed from Beta: no lava in the deep ones (the dark stays dark; the Hollow keeps the lava); nothing carved
    // where the sea is anywhere near (Beta's own rule, kept), nor in or near the wall. Trees, plants and rope
    // grass bulbs aren't left hanging over a cave mouth. Every world type. Settings under "Caves".
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        [Header("Caves")]
        [Tooltip("Natural caves (Minecraft Beta 1.7.3's): wandering tunnels and rooms through the stone.")]
        public bool caves = true;
        [Tooltip("Chance that a 16 x 16 cell starts a cave system (Beta: 1 in 15). Higher = more caves.")]
        [Range(0f, 0.5f)] public float caveStartChance = 1f / 18f;   // (a little thinner, 2026-10-27 22:42, user: "lets thin out the caves just a little": 1 in 18, was caveSystemChance 1 in 15 - renamed so the new default applies)

        [Tooltip("Chunk boulders: lumpy clumps of whole chunks that no cave runs into, so the caves come in patches with solid rock between. Chance that a cube of 4 x 4 x 4 chunks holds one.")]
        [Range(0f, 1f)] public float chunkBoulderChance = 0.7f;
        [Tooltip("Smallest and largest chunk boulder radius, in chunks.")]
        public Vector2 chunkBoulderRadius = new Vector2(1.2f, 2.4f);

        const int CaveCell = 16, CaveRange = 8;   // (Beta: chunks of 16, caves reaching from up to 8 chunks away)

        struct CaveBall { public float x, y, z, rh, rv; }
        sealed class CaveSet
        {
            public CaveBall[] balls;
            public float minX, maxX, minZ, maxZ, minY, maxY;
        }

        readonly ConcurrentDictionary<long, CaveSet> caveSources = new ConcurrentDictionary<long, CaveSet>();
        readonly ConcurrentDictionary<long, CaveBall[]> caveCells = new ConcurrentDictionary<long, CaveBall[]>();
        [NonSerialized] int caveKey = int.MinValue;
        static readonly CaveBall[] NoBalls = new CaveBall[0];

        bool CavesOn => caves && caveStartChance > 0f;

        void CaveCheckKey()
        {
            int key = unchecked(seed * 31 + (int)worldType * 1009 + wallDistance * 13 + wallCenter.x * 17 + wallCenter.y * 19
                                + Mathf.RoundToInt(caveStartChance * 100000f) * 7 + worldBottomY * 3 + wallRise * 11
                                + Mathf.RoundToInt(chunkBoulderChance * 1000f) * 13 + Mathf.RoundToInt(chunkBoulderRadius.x * 100f) * 17 + Mathf.RoundToInt(chunkBoulderRadius.y * 100f) * 19);
            if (caveKey != key) { caveSources.Clear(); caveCells.Clear(); caveKey = key; }
        }

        // ---------------- making the caves of one source cell

        CaveSet CaveSource(int cx, int cz)
        {
            long k = ((long)cx << 32) ^ (uint)cz;
            if (caveSources.TryGetValue(k, out var got)) return got;
            var set = MakeCaves(cx, cz);
            caveSources[k] = set;
            return set;
        }

        CaveSet MakeCaves(int cx, int cz)
        {
            var rnd = new SplitMix(((ulong)Hash(cx, cz, seed + 4243) << 32) ^ Hash(cz * 7 + 3, cx, seed + 911));
            // the heights caves start in here: from just under the Hollow's ceiling up to the land's top (Beta's 127), or in
            // the wall's columns up to near its top - in bands of 128, Beta's dice rolled once for each
            int midX = cx * CaveCell + CaveCell / 2, midZ = cz * CaveCell + CaveCell / 2;
            if (OutsideWorld(midX, midZ)) return null;
            int bottom = worldBottomY == int.MinValue ? SeaLevel - 60 : HollowTopY - 2;
            int top = InWall(midX, midZ) ? WallTopY - 10 : SeaLevel + 64;
            var balls = new List<CaveBall>(256);
            for (int band = top - 128; band + 128 > bottom; band -= 128)
            {
                int n = rnd.NextInt(rnd.NextInt(rnd.NextInt(40) + 1) + 1);
                if (rnd.NextDouble() >= caveStartChance) n = 0;
                int lo = Mathf.Max(band, bottom);
                for (int i = 0; i < n; i++)
                {
                double x = cx * CaveCell + rnd.NextInt(CaveCell);
                double y = Mathf.Max(lo, band + rnd.NextInt(rnd.NextInt(120) + 8));   // (leaning low in its band, as Beta's)
                double z = cz * CaveCell + rnd.NextInt(CaveCell);
                int tunnels = 1;
                if (rnd.NextInt(4) == 0)
                {
                    CaveTunnel(rnd.Next(), balls, x, y, z, 1f + (float)rnd.NextDouble() * 6f, 0f, 0f, -1, -1, 0.5);   // a room
                    tunnels += rnd.NextInt(4);
                }
                for (int t = 0; t < tunnels; t++)
                {
                    float yaw = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    float pitch = ((float)rnd.NextDouble() - 0.5f) * 2f / 8f;
                    float width = (float)rnd.NextDouble() * 2f + (float)rnd.NextDouble();
                    if (rnd.NextInt(10) == 0) width *= (float)rnd.NextDouble() * (float)rnd.NextDouble() * 3f + 1f;
                    CaveTunnel(rnd.Next(), balls, x, y, z, width, yaw, pitch, 0, 0, 1.0);
                }
                }
            }
            if (balls.Count == 0) return null;
            var set = new CaveSet { balls = balls.ToArray(), minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue, minY = float.MaxValue, maxY = float.MinValue };
            foreach (var b in set.balls)
            {
                set.minX = Mathf.Min(set.minX, b.x - b.rh); set.maxX = Mathf.Max(set.maxX, b.x + b.rh);
                set.minZ = Mathf.Min(set.minZ, b.z - b.rh); set.maxZ = Mathf.Max(set.maxZ, b.z + b.rh);
                set.minY = Mathf.Min(set.minY, b.y - b.rv); set.maxY = Mathf.Max(set.maxY, b.y + b.rv);
            }
            return set;
        }

        // One tunnel (Beta's func_870_a): steps from `step` to `length`, a sphere at each carved one. step -1: a room.
        void CaveTunnel(ulong seedHere, List<CaveBall> balls, double x, double y, double z, float width, float yaw, float pitch,
                        int step, int length, double heightScale)
        {
            var rnd = new SplitMix(seedHere);
            float yawVel = 0f, pitchVel = 0f;
            if (length <= 0) { int r = CaveRange * CaveCell - CaveCell; length = r - rnd.NextInt(r / 4); }
            bool room = false;
            if (step == -1) { step = length / 2; room = true; }
            int branchAt = rnd.NextInt(length / 2) + length / 4;
            bool steep = rnd.NextInt(6) == 0;
            for (; step < length; step++)
            {
                double rh = 1.5 + Mathf.Sin(step * Mathf.PI / length) * width;
                double rv = rh * heightScale;
                float cp = Mathf.Cos(pitch), sp = Mathf.Sin(pitch);
                x += Mathf.Cos(yaw) * cp; y += sp; z += Mathf.Sin(yaw) * cp;
                pitch *= steep ? 0.92f : 0.7f;
                pitch += pitchVel * 0.1f; yaw += yawVel * 0.1f;
                pitchVel *= 0.9f; yawVel *= 0.75f;
                pitchVel += ((float)rnd.NextDouble() - (float)rnd.NextDouble()) * (float)rnd.NextDouble() * 2f;
                yawVel += ((float)rnd.NextDouble() - (float)rnd.NextDouble()) * (float)rnd.NextDouble() * 4f;
                if (!room && step == branchAt && width > 1f)
                {
                    CaveTunnel(rnd.Next(), balls, x, y, z, (float)rnd.NextDouble() * 0.5f + 0.5f, yaw - Mathf.PI / 2f, pitch / 3f, step, length, 1.0);
                    CaveTunnel(rnd.Next(), balls, x, y, z, (float)rnd.NextDouble() * 0.5f + 0.5f, yaw + Mathf.PI / 2f, pitch / 3f, step, length, 1.0);
                    return;
                }
                if (!room && rnd.NextInt(4) == 0) continue;
                if (CaveBallAllowed(x, y, z, rh)) balls.Add(new CaveBall { x = (float)x, y = (float)y, z = (float)z, rh = (float)rh, rv = (float)rv });
                if (room) break;
            }
        }

        // Not near the sea (Beta skipped a step with water anywhere in its box); not past the world's edge.
        bool CaveBallAllowed(double x, double y, double z, double rh)
        {
            int ix = Mathf.FloorToInt((float)x), iz = Mathf.FloorToInt((float)z);
            if (OutsideWorld(ix, iz)) return false;
            // (no part of it in a chunk boulder: the middle, and out its radius each way - so a cave ends rounded at one)
            if (chunkBoulderChance > 0f)
            {
                int iy = Mathf.FloorToInt((float)y), rr = Mathf.CeilToInt((float)rh);
                if (InChunkBoulder(ix, iy, iz) || InChunkBoulder(ix + rr, iy, iz) || InChunkBoulder(ix - rr, iy, iz)
                    || InChunkBoulder(ix, iy, iz + rr) || InChunkBoulder(ix, iy, iz - rr)
                    || InChunkBoulder(ix, iy + rr, iz) || InChunkBoulder(ix, iy - rr, iz)) return false;
            }
            if (!HasSea || y < SeaLevel - 40) return true;   // (deep down, the sea's far above)
            int r = Mathf.CeilToInt((float)rh) + 2;
            for (int k = 0; k < 5; k++)
            {
                int sx = ix + (k == 1 ? r : k == 2 ? -r : 0), sz = iz + (k == 3 ? r : k == 4 ? -r : 0);
                if (UnderSea(HeightAt(sx, sz))) return false;
            }
            return true;
        }

        // ---------------- chunk boulders (2026-10-27 22:26, user: "lets do chunk bolders ie groups of chunks that dont allow
        // cave gen in them to help thin the caves out some"): the world's chunks are grouped in cubes of 4 x 4 x 4; each
        // cube may hold one boulder, a lumpy ball of whole chunks (radius chunkBoulderRadius, in chunks, each chunk's edge
        // jittered) centred somewhere in it. No cave passes into a boulder's chunks (CaveBallAllowed): caves come in
        // patches with solid stretches of rock between. Since 22:31 the tunnel mazes, ravines and great shafts keep out too:
        // a maze piece that would touch one isn't dug (the maze turns elsewhere), a great shaft (either kind) that would
        // isn't made, and a ravine pinches shut before one and opens again after it (WorldGeneratorRavines.cs).

        const int ChunkBoulderCube = 4;

        // Is this block's chunk part of a chunk boulder?
        bool InChunkBoulder(int x, int y, int z)
        {
            int S = Chunk.Size;
            return ChunkIsBoulder(FloorDiv(x, S), FloorDiv(y, S), FloorDiv(z, S));
        }

        // Does this box (blocks x0..x1, y0..y1, z0..z1) stay clear of every chunk boulder? (22:31: the mazes, ravines and
        // great shafts keep out of them too, user: "lets make the mall respect the boulders")
        bool BoxClearOfBoulders(int x0, int y0, int z0, int x1, int y1, int z1)
        {
            if (chunkBoulderChance <= 0f) return true;
            int S = Chunk.Size;
            for (int gy = FloorDiv(y0, S); gy <= FloorDiv(y1, S); gy++)
            for (int gz = FloorDiv(z0, S); gz <= FloorDiv(z1, S); gz++)
            for (int gx = FloorDiv(x0, S); gx <= FloorDiv(x1, S); gx++)
                if (ChunkIsBoulder(gx, gy, gz)) return false;
            return true;
        }

        // Is chunk (gx, gy, gz) part of a chunk boulder?
        bool ChunkIsBoulder(int gx, int gy, int gz)
        {
            if (chunkBoulderChance <= 0f) return false;
            float lo = Mathf.Min(chunkBoulderRadius.x, chunkBoulderRadius.y), hi = Mathf.Max(chunkBoulderRadius.x, chunkBoulderRadius.y);
            uint hj = Hash(gx * 7 + gy * 131, gz * 11 - gy * 17, seed + 9133);
            float jitter = ((hj % 1000u) / 1000f - 0.5f) * 0.8f;   // (lumpy: each chunk's own nudge in or out)
            int C = ChunkBoulderCube;
            for (int cy = FloorDiv(gy, C) - 1; cy <= FloorDiv(gy, C) + 1; cy++)
            for (int cz = FloorDiv(gz, C) - 1; cz <= FloorDiv(gz, C) + 1; cz++)
            for (int cx = FloorDiv(gx, C) - 1; cx <= FloorDiv(gx, C) + 1; cx++)
            {
                uint h = Hash(cx * 3 + cy * 1013, cz * 5 - cy * 7919, seed + 9127);
                if ((h % 10000u) / 10000f >= chunkBoulderChance) continue;
                uint h2 = Hash(cz * 13 + cy * 29, cx * 17 + cy * 104729, seed + 9137);
                float bx = cx * C + (h2 % 1000u) / 1000f * C, by = cy * C + ((h2 >> 10) % 1000u) / 1000f * C, bz = cz * C + ((h >> 14) % 1000u) / 1000f * C;
                float r = lo + ((h2 >> 20) % 1000u) / 1000f * (hi - lo) + jitter;
                float dx = gx + 0.5f - bx, dy = gy + 0.5f - by, dz = gz + 0.5f - bz;
                if (dx * dx + dy * dy + dz * dz < r * r) return true;
            }
            return false;
        }

        // ---------------- which balls reach a 16 x 16 column cell

        const int CaveBand = 32;   // (each column cell's spheres kept in pieces this tall)

        CaveBall[] CaveBallsAt(int gx, int gy, int gz)
        {
            CaveCheckKey();
            long k = ((long)gx << 40) ^ ((long)(gy & 0xFFFF) << 24) ^ (uint)(gz & 0xFFFFFF);
            if (caveCells.TryGetValue(k, out var got)) return got;
            float x0 = gx * CaveCell, x1 = x0 + CaveCell, z0 = gz * CaveCell, z1 = z0 + CaveCell;
            float y0 = gy * CaveBand, y1 = y0 + CaveBand;
            List<CaveBall> list = null;
            for (int cz = gz - CaveRange; cz <= gz + CaveRange; cz++)
            for (int cx = gx - CaveRange; cx <= gx + CaveRange; cx++)
            {
                var set = CaveSource(cx, cz);
                if (set == null || set.maxX < x0 || set.minX > x1 || set.maxZ < z0 || set.minZ > z1 || set.maxY < y0 || set.minY > y1) continue;
                foreach (var b in set.balls)
                {
                    if (b.x + b.rh < x0 || b.x - b.rh > x1 || b.z + b.rh < z0 || b.z - b.rh > z1 || b.y + b.rv < y0 || b.y - b.rv > y1) continue;
                    (list ?? (list = new List<CaveBall>())).Add(b);
                }
            }
            var arr = list != null ? list.ToArray() : NoBalls;
            if (caveCells.Count > 200000) caveCells.Clear();
            caveCells[k] = arr;
            return arr;
        }

        static bool InCaveBall(in CaveBall b, int x, int y, int z)
        {
            float dx = (x + 0.5f - b.x) / b.rh, dy = (y + 0.5f - b.y) / b.rv, dz = (z + 0.5f - b.z) / b.rh;
            return dy > -0.7f && dx * dx + dy * dy + dz * dz < 1f;   // (Beta's flat floor: the bottom 30% isn't cut)
        }

        /// <summary>Is this cell carved out by a cave?</summary>
        bool CaveAt(int x, int y, int z)
        {
            if (!CavesOn) return false;
            if (InWall(x, z) && (OutsideWorld(x, z) || y > WallHillTopAt(x, z) - 4)) return false;   // (the wall's top is kept)
            var balls = CaveBallsAt(FloorDiv(x, CaveCell), FloorDiv(y, CaveBand), FloorDiv(z, CaveCell));
            for (int i = 0; i < balls.Length; i++)
                if (InCaveBall(balls[i], x, y, z)) return true;
            return false;
        }

        bool CaveKeeps(ushort b) => b == BlockRegistry.Air || b == floorId || b == lavaId || b == ropeBulbId
            || (waterId != BlockRegistry.Air && b == waterId) || IsLog(b) || IsLeaves(b);

        // A chunk's caves, carved after its land and ravines (before the tunnels, the bulbs, the sea and the trees).
        // A standing plant or loose bit left over a carved-out top goes too.
        void CarveCaves(Chunk chunk)
        {
            if (!CavesOn) return;
            Vector3Int o = chunk.Origin;
            int S = Chunk.Size;
            bool any = false;
            for (int gy = FloorDiv(o.y, CaveBand); gy <= FloorDiv(o.y + S - 1, CaveBand); gy++)
            for (int gz = FloorDiv(o.z, CaveCell); gz <= FloorDiv(o.z + S - 1, CaveCell); gz++)
            for (int gx = FloorDiv(o.x, CaveCell); gx <= FloorDiv(o.x + S - 1, CaveCell); gx++)
            {
                var balls = CaveBallsAt(gx, gy, gz);
                int cy0 = Mathf.Max(o.y, gy * CaveBand), cy1 = Mathf.Min(o.y + S - 1, gy * CaveBand + CaveBand - 1);
                int cx0 = Mathf.Max(o.x, gx * CaveCell), cx1 = Mathf.Min(o.x + S - 1, gx * CaveCell + CaveCell - 1);
                int cz0 = Mathf.Max(o.z, gz * CaveCell), cz1 = Mathf.Min(o.z + S - 1, gz * CaveCell + CaveCell - 1);
                foreach (var b in balls)
                {
                    int x0 = Mathf.Max(cx0, Mathf.FloorToInt(b.x - b.rh)), x1 = Mathf.Min(cx1, Mathf.CeilToInt(b.x + b.rh));
                    int z0 = Mathf.Max(cz0, Mathf.FloorToInt(b.z - b.rh)), z1 = Mathf.Min(cz1, Mathf.CeilToInt(b.z + b.rh));
                    int y0 = Mathf.Max(cy0, Mathf.FloorToInt(b.y - b.rv)), y1 = Mathf.Min(cy1, Mathf.CeilToInt(b.y + b.rv));
                    if (x0 > x1 || z0 > z1 || y0 > y1) continue;
                    for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        int yTop = y1;
                        if (InWall(x, z)) { if (OutsideWorld(x, z)) continue; yTop = Mathf.Min(y1, WallHillTopAt(x, z) - 4); }   // (the wall's top is kept)
                        for (int y = y0; y <= yTop; y++)
                        {
                            if (!InCaveBall(b, x, y, z)) continue;
                            int i = Chunk.Index(x - o.x, y - o.y, z - o.z);
                            if (CaveKeeps(chunk.data[i])) continue;
                            chunk.data[i] = BlockRegistry.Air;
                            any = true;
                        }
                    }
                }
            }
            // nothing left standing on air: a plant or loose bit whose ground was carved away (on the chunk's bottom
            // layer, its ground is in the chunk below: asked of the caves directly)
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            for (int y = S - 1; y >= 0; y--)
            {
                int i = Chunk.Index(x, y, z);
                if (!IsStandingGrass(chunk.data[i])) continue;
                bool gone = y > 0 ? any && chunk.data[Chunk.Index(x, y - 1, z)] == BlockRegistry.Air : CaveAt(o.x + x, o.y - 1, o.z + z);
                if (gone) chunk.data[i] = BlockRegistry.Air;
            }
        }
    }
}
