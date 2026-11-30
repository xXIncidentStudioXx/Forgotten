using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    // ------------------------------------------------------------------------------------------------
    // Ravines (2026-10-27, user: "lets also add ravines to the surface and under ground"), after Minecraft's:
    // long, narrow, deep cuts that wander as they go, widest in the middle and pinching shut at both ends,
    // their walls stepped with ledges (each height a little wider or narrower than the next).
    //  - Surface ravines: open to the sky, a crack in the land 30-55 blocks deep at their middle (16-36 till 18:05), the
    //    floor rounded, following the ground's rise and fall along their length.
    //  - Underground ravines: the same shape closed over, tall and thin (about three times as tall as
    //    they're wide; 2.6-3.4 till 18:05), 35-75 blocks under the ground (20-50 till then), kept at least 5 under it.
    // The land is split into squares of ravineSpacing; each may hold one of each kind. Not in or near the
    // wall, and not anywhere near the sea (18:05: a ravine with the sea within about 13-16 blocks of its path isn't made). Trees, standing plants and rope grass bulbs aren't left hanging over them.
    // They cut the land only (not trees' trunks or leaves, water, the Hollow's floor or lava); tunnels
    // that meet one just open into it.
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        [Header("Ravines")]
        [Tooltip("The land is split into squares this many blocks wide; each may hold one surface ravine and one underground ravine.")]
        [Range(48, 512)] public int ravineSpacing = 128;
        [Tooltip("Chance that a square has a ravine open to the sky.")]
        [Range(0f, 1f)] public float ravineSurfaceChance = 0.22f;
        [Tooltip("Chance that a square has a ravine hidden underground.")]
        [Range(0f, 1f)] public float ravineUndergroundChance = 0.3f;

        const float RavineStep = 1.5f;
        const float RavinePinch = 14f;      // (blocks over which a ravine closes before a chunk boulder: 22:31)      // blocks between the points along a ravine's path
        const int RavineMaxLength = 100;     // blocks
        int RavineReach => RavineMaxLength + 8;

        sealed class Ravine
        {
            public bool surface;
            public int n, salt;
            public float[] px, pz, w, y, h;   // per point: centre x, z; half-width; floor (surface) or middle (underground); half-height
            public float minX, maxX, minZ, maxZ, minY, maxY;
            public int ledgeBase; public float[] ledge;   // the walls' ledges: how wide at each height (from ledgeBase up)
        }

        readonly ConcurrentDictionary<long, Ravine> ravines = new ConcurrentDictionary<long, Ravine>();
        [NonSerialized] int ravineKey = int.MinValue;

        bool RavinesOn => ravineSurfaceChance > 0f || ravineUndergroundChance > 0f;

        // Underground ravines all the way down (2026-10-27 19:59, user: "let make ravine also able to go that deep"): the depth
        // from the land down to the Hollow is split into bands of RavineBandDepth; each square may hold an underground ravine
        // in every band (band 0 the one it always could), each rolled on its own. The deepest stay a few blocks over the
        // Hollow's ceiling.
        const int RavineBandDepth = 80;
        int RavineBands => worldBottomY == int.MinValue ? 1 : Mathf.Max(1, Mathf.CeilToInt((SeaLevel - (HollowTopY + 10)) / (float)RavineBandDepth));

        // The ravine of one kind in one square (and depth band, underground) - null: none - made once and kept.
        Ravine RavineIn(int rx, int rz, bool surface, int band = 0)
        {
            int key = unchecked(seed * 31 + ravineSpacing * 7 + (int)worldType * 1009 + wallDistance * 13 + wallCenter.x * 17 + wallCenter.y * 19 + worldBottomY * 3);
            if (ravineKey != key) { ravines.Clear(); ravineKey = key; }
            if (surface) band = 0;
            long k = ((long)((rx * 2 + (surface ? 1 : 0)) & 0xFFFFFF) << 40) ^ ((long)(band & 0xFFFF) << 24) ^ (uint)(rz & 0xFFFFFF);
            if (ravines.TryGetValue(k, out var got)) return got;
            var r = MakeRavine(rx, rz, surface, band);
            ravines[k] = r;
            return r;
        }

        Ravine MakeRavine(int rx, int rz, bool surface, int band)
        {
            uint h = Hash(rx * 7 + (surface ? 1013 : 0) + band * 104729, rz, seed + 7717);
            float chance = surface ? ravineSurfaceChance : ravineUndergroundChance;
            if ((h % 10000) / 10000f >= chance) return null;
            var rnd = new SplitMix(((ulong)h << 32) ^ (uint)(seed + (surface ? 41 : 97)));
            int S = Mathf.Max(48, ravineSpacing);
            float x = rx * S + 16 + (float)rnd.NextDouble() * (S - 32);
            float z = rz * S + 16 + (float)rnd.NextDouble() * (S - 32);
            // (surface ones not in or near the wall; underground ones in the wall's rock too - 2026-10-27 20:23, user: "lets have
            //  ravine gen in the wall as wel": there the wall's top, 4 blocks down, stands for the ground over them)
            if (surface ? InWall((int)x, (int)z) || NearWall((int)x, (int)z) : OutsideWorld((int)x, (int)z)) return null;

            float length = 50f + (float)rnd.NextDouble() * (RavineMaxLength - 50);
            int n = Mathf.Max(4, Mathf.CeilToInt(length / RavineStep));
            var r = new Ravine { surface = surface, n = n, salt = (int)(h >> 8), px = new float[n], pz = new float[n], w = new float[n], y = new float[n], h = new float[n] };
            // (2026-10-27 18:05, user: "lets make ravines look better and go deeper also lets not have them gen near water":
            //  deeper and a little wider; walls in ledges of a few blocks each and swelling and narrowing along the length;
            //  the lip worn back; none near the sea)
            float maxW = surface ? 2.6f + (float)rnd.NextDouble() * 2.2f : 2.2f + (float)rnd.NextDouble() * 1.8f;
            float depth = 30f + (float)rnd.NextDouble() * 25f;                 // (surface: how deep at the middle; 16-36 before)
            float tall = 3.0f + (float)rnd.NextDouble() * 1.0f;                // (underground: height to width; 2.6-3.4 before)
            float angle = (float)rnd.NextDouble() * Mathf.PI * 2f, turn = 0f;
            float below = 35f + (float)rnd.NextDouble() * 40f + band * RavineBandDepth;   // (underground: how far under the ground at its start; 20-50 before 18:05; deeper bands further)
            // (the deepest band's ravines pierce the Hollow's roof - 2026-10-27 20:05, user: "let ravines pierce the hollow roof":
            //  their floor sits 12 under the highest the ceiling goes, so they break through it all along their middle and
            //  open into the Hollow below; the others stay at least 6 over it)
            bool piercing = !surface && band > 0 && band == RavineBands - 1 && worldBottomY != int.MinValue;
            float floorY = worldBottomY == int.MinValue ? float.MinValue : piercing ? HollowTopY - 12f : HollowTopY + 6f;
            float mid = RavineGround((int)x, (int)z) - below, drift = 0f;
            float ph1 = (float)rnd.NextDouble() * 6.28f, ph2 = (float)rnd.NextDouble() * 6.28f;
            // (the path is centred on the start point: walk back half its length first)
            x -= Mathf.Cos(angle) * length * 0.5f; z -= Mathf.Sin(angle) * length * 0.5f;
            r.minX = r.minZ = r.minY = float.MaxValue; r.maxX = r.maxZ = r.maxY = float.MinValue;
            float keepOff = maxW * 1.3f + 10f;   // (how far from the path the sea must be)
            var profA = new float[n]; var swellA = new float[n]; var groundA = new int[n]; var baseA = new float[n];   // (kept to pinch it at chunk boulders after)
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                float prof = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), 0.6f);   // (pinches shut at both ends; Max: at t = 1 the sine comes out a hair below 0, and a power of that is NaN)
                float swell = 1f + 0.18f * Mathf.Sin(i * 0.31f + ph1) + 0.08f * Mathf.Sin(i * 0.83f + ph2);   // (wider and narrower along it)
                r.px[i] = x; r.pz[i] = z;
                r.w[i] = 0.4f + maxW * prof * swell;
                profA[i] = prof; swellA[i] = swell; baseA[i] = mid + drift;
                int ground = surface ? HeightAt(Mathf.FloorToInt(x), Mathf.FloorToInt(z)) : RavineGround(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
                // not near water: the sea anywhere round this part of it, and the ravine isn't made at all
                groundA[i] = ground;
                bool nearTop = surface || band == 0;   // (the deep ones are far below any sea)
                if (nearTop && UnderSea(ground)) return null;
                if (nearTop)
                for (int k = 0; k < 8; k++)
                {
                    float a = k * Mathf.PI * 0.25f;
                    int sx = Mathf.FloorToInt(x + Mathf.Cos(a) * keepOff), sz = Mathf.FloorToInt(z + Mathf.Sin(a) * keepOff);
                    if (UnderSea(HeightAt(sx, sz))) return null;
                }
                if (surface)
                {
                    r.y[i] = ground - depth * Mathf.Pow(prof, 0.7f);             // the floor
                    r.h[i] = 0f;
                    r.minY = Mathf.Min(r.minY, r.y[i]); r.maxY = Mathf.Max(r.maxY, ground + 2f);
                }
                else
                {
                    float hh = r.w[i] * tall;
                    float yc = mid + drift;
                    yc = Mathf.Min(yc, ground - 5f - hh);                          // (stays closed over)
                    yc = Mathf.Max(yc, floorY + hh);                               // (and over the Hollow, or through its roof)
                    if (piercing) yc = floorY + hh;                                // (down at the roof all along)
                    r.y[i] = yc; r.h[i] = hh;
                    r.minY = Mathf.Min(r.minY, yc - hh); r.maxY = Mathf.Max(r.maxY, yc + hh);
                    drift += ((float)rnd.NextDouble() - 0.5f) * 0.5f;
                }
                r.minX = Mathf.Min(r.minX, x); r.maxX = Mathf.Max(r.maxX, x);
                r.minZ = Mathf.Min(r.minZ, z); r.maxZ = Mathf.Max(r.maxZ, z);
                // wander: the heading turns slowly, its turning drifting
                turn = turn * 0.85f + ((float)rnd.NextDouble() - 0.5f) * 0.12f;
                angle += turn;
                x += Mathf.Cos(angle) * RavineStep; z += Mathf.Sin(angle) * RavineStep;
            }
            // chunk boulders (2026-10-27 22:31, user: "lets make the mall respect the boulders" - WorldGeneratorCaves.cs): wherever
            // the ravine's cross-section would reach into a boulder's chunk, it pinches shut, narrowing (and, at the surface,
            // shallowing) over the RavinePinch blocks before, and opening out again after - so a ravine is broken into pieces
            // with the boulder's rock between, each piece with closed ends of its own.
            if (chunkBoulderChance > 0f)
            {
                var pinch = new float[n];
                bool any = false, open = false;
                for (int i = 0; i < n; i++)
                {
                    float w = r.w[i] + 1f;
                    float ylo = surface ? r.y[i] - 1f : r.y[i] - r.h[i] - 1f, yhi = surface ? groundA[i] + 1f : r.y[i] + r.h[i] + 1f;
                    bool blocked = !BoxClearOfBoulders(Mathf.FloorToInt(r.px[i] - w), Mathf.FloorToInt(ylo), Mathf.FloorToInt(r.pz[i] - w),
                                                       Mathf.CeilToInt(r.px[i] + w), Mathf.CeilToInt(yhi), Mathf.CeilToInt(r.pz[i] + w));
                    pinch[i] = blocked ? 0f : float.MaxValue;
                    any |= blocked;
                }
                if (any)
                {
                    // distance (in points) to the nearest blocked point, both ways along
                    for (int i = 1; i < n; i++) pinch[i] = Mathf.Min(pinch[i], pinch[i - 1] + 1f);
                    for (int i = n - 2; i >= 0; i--) pinch[i] = Mathf.Min(pinch[i], pinch[i + 1] + 1f);
                    int ramp = Mathf.Max(1, Mathf.CeilToInt(RavinePinch / RavineStep));
                    r.minY = float.MaxValue; r.maxY = float.MinValue;
                    for (int i = 0; i < n; i++)
                    {
                        float k = Mathf.Clamp01(pinch[i] / ramp);
                        k = k * k * (3f - 2f * k);   // (eased: a rounded end)
                        if (k > 0f) open = true;
                        float prof = profA[i] * k;
                        r.w[i] = k <= 0f ? 0f : (0.4f + maxW * profA[i] * swellA[i]) * k;
                        if (surface)
                        {
                            r.y[i] = groundA[i] - depth * Mathf.Pow(prof, 0.7f);
                            r.minY = Mathf.Min(r.minY, r.y[i]); r.maxY = Mathf.Max(r.maxY, groundA[i] + 2f);
                        }
                        else
                        {
                            float hh = r.w[i] * tall;
                            float yc = baseA[i];
                            yc = Mathf.Min(yc, groundA[i] - 5f - hh);
                            yc = Mathf.Max(yc, floorY + hh);
                            if (piercing) yc = floorY + hh;
                            r.y[i] = yc; r.h[i] = hh;
                            r.minY = Mathf.Min(r.minY, yc - hh); r.maxY = Mathf.Max(r.maxY, yc + hh);
                        }
                    }
                    if (!open) return null;   // (all of it in boulders)
                }
            }

            float pad = maxW * 1.5f + 3f;
            r.minX -= pad; r.maxX += pad; r.minZ -= pad; r.maxZ += pad;

            // ledges, as Minecraft's: the walls step in and out in bands a few blocks tall - each band its own
            // width (0.72-1 of the full width), the same all along the ravine
            if (float.IsNaN(r.minY) || float.IsNaN(r.maxY) || r.maxY < r.minY || r.maxY - r.minY > 512f) return null;   // (never a broken one)
            r.ledgeBase = Mathf.FloorToInt(r.minY) - 2;
            r.ledge = new float[Mathf.CeilToInt(r.maxY) - r.ledgeBase + 4];
            float f = 1f;
            for (int k = 0; k < r.ledge.Length; k++)
            {
                if (k == 0 || rnd.NextInt(3) == 0) { float q = (float)rnd.NextDouble(); f = 1f / Mathf.Sqrt(1f + q * q * 0.95f); }
                r.ledge[k] = f;
            }
            return r;
        }

        // The ravines whose box reaches this area (x0..x1, z0..z1) and heights (y0..y1), into `into`.
        void RavinesNear(int x0, int z0, int x1, int z1, int y0, int y1, List<Ravine> into)
        {
            into.Clear();
            if (!RavinesOn) return;
            int S = Mathf.Max(48, ravineSpacing), reach = RavineReach;
            for (int rz = FloorDiv(z0 - reach, S); rz <= FloorDiv(z1 + reach, S); rz++)
            for (int rx = FloorDiv(x0 - reach, S); rx <= FloorDiv(x1 + reach, S); rx++)
            for (int k = -1; k < RavineBands; k++)   // (-1: the surface one; 0 up: underground, by depth band)
            {
                var r = RavineIn(rx, rz, k < 0, Mathf.Max(0, k));
                if (r == null || r.maxX < x0 || r.minX > x1 + 1 || r.maxZ < z0 || r.minZ > z1 + 1 || r.maxY < y0 || r.minY > y1 + 1) continue;
                into.Add(r);
            }
        }

        // Where a column's middle (x + 0.5, z + 0.5) is nearest a ravine's path: the distance across, and the
        // half-width, floor/middle and half-height there. False when it's too far from the path to be cut.
        static bool RavineColumn(Ravine r, int x, int z, out float d, out float w, out float y, out float h)
        {
            d = w = y = h = 0f;
            float cx = x + 0.5f, cz = z + 0.5f;
            if (cx < r.minX || cx > r.maxX || cz < r.minZ || cz > r.maxZ) return false;
            float best = float.MaxValue; int bi = -1; float bt = 0f;
            for (int i = 0; i < r.n - 1; i++)
            {
                float ax = r.px[i], az = r.pz[i], bx = r.px[i + 1] - ax, bz = r.pz[i + 1] - az;
                float len2 = bx * bx + bz * bz;
                float t = len2 > 1e-6f ? Mathf.Clamp01(((cx - ax) * bx + (cz - az) * bz) / len2) : 0f;
                float dx = cx - (ax + bx * t), dz = cz - (az + bz * t);
                float dd = dx * dx + dz * dz;
                if (dd < best) { best = dd; bi = i; bt = t; }
            }
            if (bi < 0) return false;
            w = Mathf.Lerp(r.w[bi], r.w[bi + 1], bt);
            d = Mathf.Sqrt(best);
            if (d > w * 1.25f) return false;   // (1.25: the widest the worn lip reaches)
            y = Mathf.Lerp(r.y[bi], r.y[bi + 1], bt);
            h = Mathf.Lerp(r.h[bi], r.h[bi + 1], bt);
            return true;
        }

        // Is this height of a column (found near the ravine by RavineColumn) cut away? The walls step in and out
        // in ledges; a surface ravine's lip is worn back over its top few blocks. (ground = the column's HeightAt)
        static bool RavineCuts(Ravine r, int y, float d, float w, float yc, float h, int ground)
        {
            int li = y - r.ledgeBase;
            float ww = w * (li >= 0 && li < r.ledge.Length ? r.ledge[li] : 1f);
            if (r.surface && y > ground - 3) ww = Mathf.Max(ww, w * (1f + 0.08f * (y - ground + 3)));   // (the worn lip)
            if (d >= ww) return false;
            float q = d / ww;
            if (r.surface) return y >= yc + q * q * ww * 1.5f;   // (a rounded floor, open up to the sky)
            return Mathf.Abs(y + 0.5f - yc) <= h * Mathf.Sqrt(1f - q * q);
        }

        [ThreadStatic] static List<Ravine> ravineScratch;
        // The ravines near each 16 x 16 patch, kept per thread for 256 patches at once (2026-10-27 18:17, user: "chunks are
        // loading very slowly": with one patch kept, lookups that hop between a column, the trees and the rope grass bulbs
        // round it found the ravines afresh each time - dozens of lookups each, on every column of every chunk).
        const int RavinePatches = 256;
        [ThreadStatic] static List<Ravine>[] ravinePatchLists;
        [ThreadStatic] static long[] ravinePatchKeys;
        [ThreadStatic] static int[] ravinePatchGens;

        // What stands for the ground over an underground ravine: the land's top, or in the wall the wall's top 5 down
        // (its top 4 blocks are never cut).
        int RavineGround(int x, int z) => InWall(x, z) ? (OutsideWorld(x, z) ? int.MinValue / 2 : WallHillTopAt(x, z) - 5) : HeightAt(x, z);

        /// <summary>Is this cell of the land cut away by a ravine? (ground = this column's HeightAt)</summary>
        bool RavineAt(int x, int y, int z, int ground)
        {
            if (!RavinesOn) return false;
            bool wall = InWall(x, z);
            if (wall && OutsideWorld(x, z)) return false;
            int roof = wall ? WallHillTopAt(x, z) - 4 : ground + 1;   // (in the wall: its top 4 blocks kept)
            if (y > roof) return false;
            if (!wall && UnderSea(ground) && y > SeaLevel - 40) return false;   // (deep under the sea: may)
            bool noSurface = wall || NearWall(x, z);   // (surface ravines stay out of the wall and off its foot)
            // (the ravines near a 16 x 16 patch, found once per patch per thread: lookups come in runs)
            if (ravinePatchLists == null)
            {
                ravinePatchLists = new List<Ravine>[RavinePatches]; ravinePatchKeys = new long[RavinePatches]; ravinePatchGens = new int[RavinePatches];
                for (int i = 0; i < RavinePatches; i++) { ravinePatchLists[i] = new List<Ravine>(2); ravinePatchGens[i] = int.MinValue; }
            }
            int px = x >> 4, pz = z >> 4;
            long pk = ((long)px << 32) ^ (uint)pz;
            int slot = (px & 15) | ((pz & 15) << 4);
            var list = ravinePatchLists[slot];
            if (ravinePatchKeys[slot] != pk || ravinePatchGens[slot] != ravineKey || ravineKey == int.MinValue)
            {
                RavinesNear(px << 4, pz << 4, (px << 4) + 15, (pz << 4) + 15, int.MinValue / 2, int.MaxValue / 2, list);
                ravinePatchKeys[slot] = pk; ravinePatchGens[slot] = ravineKey;
            }
            if (list.Count == 0) return false;
            foreach (var r in list)
            {
                if (y < r.minY - 1f || y > r.maxY + 1f) continue;   // (the patch holds every depth band's)
                if (noSurface && r.surface) continue;
                if (RavineColumn(r, x, z, out float d, out float w, out float yc, out float h) && RavineCuts(r, y, d, w, yc, h, ground)) return true;
            }
            return false;
        }


        // A chunk's ravines, cut after its land is filled in (before the tunnels, the bulbs, the sea and the trees).
        void CarveRavines(Chunk chunk, ushort fill)
        {
            if (!RavinesOn) return;
            Vector3Int o = chunk.Origin;
            var list = ravineScratch ?? (ravineScratch = new List<Ravine>(4));
            RavinesNear(o.x, o.z, o.x + Chunk.Size - 1, o.z + Chunk.Size - 1, o.y, o.y + Chunk.Size - 1, list);
            if (list.Count == 0) return;
            var mine = new List<Ravine>(list);   // (HeightAt below may make other ravines, using the scratch list)
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                bool wall = InWall(wx, wz);
                if (wall && OutsideWorld(wx, wz)) continue;
                bool noSurface = wall || NearWall(wx, wz);
                int ground = HeightAt(wx, wz);
                int roof = wall ? WallHillTopAt(wx, wz) - 4 : ground + 1;   // (in the wall: its top 4 blocks kept)
                int seaCut = !wall && UnderSea(ground) ? SeaLevel - 41 : int.MaxValue;   // (under the sea: only deep down)
                foreach (var r in mine)
                {
                    if (noSurface && r.surface) continue;
                    if (!RavineColumn(r, wx, wz, out float d, out float w, out float yc, out float h)) continue;
                    int y1 = Mathf.Min(Mathf.Min(o.y + Chunk.Size - 1, roof), seaCut);
                    for (int wy = o.y; wy <= y1; wy++)
                    {
                        if (!RavineCuts(r, wy, d, w, yc, h, ground)) continue;
                        int i = Chunk.Index(x, wy - o.y, z);
                        ushort b = chunk.data[i];
                        if (b == BlockRegistry.Air || b == floorId || b == lavaId || (waterId != BlockRegistry.Air && b == waterId)) continue;
                        chunk.data[i] = BlockRegistry.Air;
                    }
                }
            }
        }
    }
}
