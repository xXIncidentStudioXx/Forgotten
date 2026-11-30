using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace Forgotten.Blocks
{
    // ------------------------------------------------------------------------------------------------
    // The "OLD" world type (2026-10-27, user: "lets look at old minecraft terrain gen as an example";
    // chose Beta 1.7.3, "the original for now so we can see what it looks like").
    //
    // Minecraft Beta 1.7.3's land, as its ChunkProviderGenerate grew it:
    //  - a 3D density field worked out on a coarse grid (a point every 4 blocks across and 8 up, 17 up
    //    a column over 128 blocks) and smoothed in between; a block is stone where the density is above 0;
    //  - the density at a point: a blend of two 16-octave noises, chosen between by an 8-octave one,
    //    minus how far the point is above the column's "middle" (12 per cell, 4 times as much below it),
    //    divided by a roughness. The middle and roughness come from two slow 2D noises (10 and 16
    //    octaves) and the climate: where the depth noise is low the middle sinks (the sea), where the
    //    scale noise is high the land goes wild (overhangs, floating bits, cliffs);
    //  - the top 3 cells fade to -10 so nothing reaches the top;
    //  - air under the sea's top is water;
    //  - then the surface: from the top down, the first stone under air becomes grass with dirt under it
    //    (3 or so deep, by a noise), sand and gravel beaches near the sea's top, bare stone where the
    //    depth noise is low, gravel with the grass gone in places;
    //    under the water, sand with patches of gravel instead of dirt (ours, 2026-10-27 21:54).
    //
    // Beta's y 0..127 (sea at 64, its top water block 63) sits here with its 63 at SeaLevel: so the land
    // reaches about Base Height + 64 at the very most (just under the wall's top); below Beta's 0 it's
    // all stone, as the deep world always is. The noises are Ken Perlin's improved noise, as Beta's,
    // seeded from the world's seed (not Java's Random, so a Beta seed won't give Beta's world).
    // The one change: the land near the world's centre is kept above the sea, so you never begin in it.
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        /// <summary>Is there a sea in this world (a water world's, or the old land's oceans and lakes)?</summary>
        public bool HasSea => (worldType == WorldType.Water || worldType == WorldType.Old) && waterId != BlockRegistry.Air;

        // sand and gravel for the old land's beaches (set by BlockWorld; 0 = none: earth and stone instead)
        [NonSerialized] public ushort sandId, gravelId;
        // sandstone under the sand (set by BlockWorld; 0 = none: stone instead - 2026-11-27)
        [NonSerialized] public ushort sandstoneId;

        const int OldHeight = 128, OldCells = 17, OldSea = 64;
        const double OldScale = 684.412;
        const float OldStartRadius = 48f;   // (blocks round the centre kept above the sea)

        // Beta's own block codes, before they're turned into this world's ids
        const byte OAir = 0, OStone = 1, OGrass = 2, ODirt = 3, OSand = 4, OGravel = 5, OWater = 6, OSandstone = 7;

        // Beta y for one of ours (its 63, the sea's top block, at SeaLevel)
        int OldY(int y) => y - SeaLevel + (OldSea - 1);
        int FromOldY(int by) => by + SeaLevel - (OldSea - 1);

        // ---------------- the noises

        struct SplitMix
        {
            ulong s;
            public SplitMix(ulong seed) { s = seed; }
            public ulong Next() { unchecked { ulong z = (s += 0x9E3779B97F4A7C15UL); z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL; z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL; return z ^ (z >> 31); } }
            public double NextDouble() => (Next() >> 11) * (1.0 / (1UL << 53));
            public int NextInt(int n) => (int)(Next() % (ulong)n);
        }

        /// <summary>Ken Perlin's improved noise, with its own shuffle and offset (as Beta's NoiseGeneratorPerlin).</summary>
        sealed class ImprovedNoise
        {
            readonly int[] p = new int[512];
            readonly double xo, yo, zo;

            public ImprovedNoise(ref SplitMix r)
            {
                xo = r.NextDouble() * 256.0; yo = r.NextDouble() * 256.0; zo = r.NextDouble() * 256.0;
                for (int i = 0; i < 256; i++) p[i] = i;
                for (int i = 0; i < 256; i++)
                {
                    int j = r.NextInt(256 - i) + i;
                    int t = p[i]; p[i] = p[j]; p[j] = t;
                    p[i + 256] = p[i];
                }
            }

            static double Fade(double t) => t * t * t * (t * (t * 6.0 - 15.0) + 10.0);
            static double Lerp(double t, double a, double b) => a + t * (b - a);
            static double Grad(int hash, double x, double y, double z)
            {
                int h = hash & 15;
                double u = h < 8 ? x : y, v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
                return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
            }

            public double Noise(double x, double y, double z)
            {
                x += xo; y += yo; z += zo;
                double fx = Math.Floor(x), fy = Math.Floor(y), fz = Math.Floor(z);
                int X = (int)((long)fx & 255), Y = (int)((long)fy & 255), Z = (int)((long)fz & 255);
                x -= fx; y -= fy; z -= fz;
                double u = Fade(x), v = Fade(y), w = Fade(z);
                int A = p[X] + Y, AA = p[A] + Z, AB = p[A + 1] + Z, B = p[X + 1] + Y, BA = p[B] + Z, BB = p[B + 1] + Z;
                return Lerp(w, Lerp(v, Lerp(u, Grad(p[AA], x, y, z), Grad(p[BA], x - 1, y, z)),
                                       Lerp(u, Grad(p[AB], x, y - 1, z), Grad(p[BB], x - 1, y - 1, z))),
                               Lerp(v, Lerp(u, Grad(p[AA + 1], x, y, z - 1), Grad(p[BA + 1], x - 1, y, z - 1)),
                                       Lerp(u, Grad(p[AB + 1], x, y - 1, z - 1), Grad(p[BB + 1], x - 1, y - 1, z - 1))));
            }
        }

        /// <summary>Octaves as Beta's NoiseGeneratorOctaves: each one half the frequency and twice the strength of the last.</summary>
        sealed class OctaveNoise
        {
            readonly ImprovedNoise[] gens;
            public OctaveNoise(ref SplitMix r, int octaves)
            {
                gens = new ImprovedNoise[octaves];
                for (int i = 0; i < octaves; i++) gens[i] = new ImprovedNoise(ref r);
            }
            public double Sample(double x, double y, double z, double sx, double sy, double sz)
            {
                double sum = 0.0, f = 1.0;
                for (int i = 0; i < gens.Length; i++)
                {
                    sum += gens[i].Noise(x * sx * f, y * sy * f, z * sz * f) / f;
                    f *= 0.5;
                }
                return sum;
            }
        }

        // (made once per seed; safe across threads: everything is written before the seed that marks it ready)
        OctaveNoise oMinLimit, oMaxLimit, oMain, oBeach, oSurfaceDepth, oScale, oDepth;
        [NonSerialized] volatile int oldSeed = int.MinValue;
        static readonly object oldLock = new object();
        static int oldGeneration;   // (bumped whenever the noises are remade, so the per-thread caches start over)
        // Caches (2026-10-27, user: "im noticing some frame drops"): over the walled land, flat arrays - no object per entry
        // for the garbage collector to walk (the dictionaries of millions of entries before could stall a frame) - and
        // small capped dictionaries for anything outside it (the wall's own columns).
        int[] oldHeightGrid;      // block columns: the top's height, int.MinValue = not worked out yet
        double[] oldCellGrid;     // coarse columns: 17 densities each
        int[] oldCellDone;        // coarse columns: 1 once its densities are in
        int oldGridX, oldGridZ, oldGridSpan, oldCellX, oldCellZ, oldCellSpan;
        int oldGridDistance = int.MinValue; Vector2Int oldGridCenter;
        readonly ConcurrentDictionary<long, double[]> oldCells = new ConcurrentDictionary<long, double[]>();
        readonly ConcurrentDictionary<long, int> oldHeights = new ConcurrentDictionary<long, int>();
        const int OldGridMax = 2048;   // (wider than this, the walled land isn't kept in arrays)

        void OldInit()
        {
            if (oldSeed == seed && oldGridDistance == wallDistance && oldGridCenter == wallCenter) return;
            lock (oldLock)
            {
                if (oldSeed == seed && oldGridDistance == wallDistance && oldGridCenter == wallCenter) return;
                oldSeed = int.MinValue;   // (not ready while it's remade)
                int span = 2 * wallDistance + 32;
                if (span <= OldGridMax)
                {
                    oldGridSpan = span; oldGridX = wallCenter.x - span / 2; oldGridZ = wallCenter.y - span / 2;
                    oldHeightGrid = new int[span * span];
                    for (int i = 0; i < oldHeightGrid.Length; i++) oldHeightGrid[i] = int.MinValue;
                    oldCellSpan = span / 4 + 3; oldCellX = FloorDiv(oldGridX, 4) - 1; oldCellZ = FloorDiv(oldGridZ, 4) - 1;
                    oldCellGrid = new double[oldCellSpan * oldCellSpan * OldCells];
                    oldCellDone = new int[oldCellSpan * oldCellSpan];
                }
                else { oldHeightGrid = null; oldCellGrid = null; oldCellDone = null; oldGridSpan = 0; oldCellSpan = 0; }
                oldGridDistance = wallDistance; oldGridCenter = wallCenter;
                var r = new SplitMix(unchecked((ulong)(uint)seed * 0x2545F4914F6CDD1DUL + 0x1234567UL));
                oMinLimit = new OctaveNoise(ref r, 16);
                oMaxLimit = new OctaveNoise(ref r, 16);
                oMain = new OctaveNoise(ref r, 8);
                oBeach = new OctaveNoise(ref r, 4);
                oSurfaceDepth = new OctaveNoise(ref r, 4);
                oScale = new OctaveNoise(ref r, 10);
                oDepth = new OctaveNoise(ref r, 16);
                oldCells.Clear(); oldHeights.Clear();
                oldGeneration++;
                System.Threading.Thread.MemoryBarrier();
                oldSeed = seed;
            }
        }

        static long ColumnKey(int a, int b) => ((long)a << 32) ^ (uint)b;

        // Beta's climate (temperature x humidity, which sets how wild the land may get): slow noise round
        // its usual values - temperature about 0.7, humidity about 0.5.
        double OldClimate(int x, int z)
        {
            UpdateOffsets();
            float t = Mathf.PerlinNoise(x * 0.004f + offsetX * 0.13f + 311.7f, z * 0.004f + offsetZ * 0.13f + 57.1f) * 0.7f
                    + Mathf.PerlinNoise(x * 0.016f + offsetX * 0.13f + 91.3f, z * 0.016f + offsetZ * 0.13f + 413.9f) * 0.3f;
            float hm = Mathf.PerlinNoise(x * 0.008f + offsetZ * 0.17f + 731.1f, z * 0.008f + offsetX * 0.17f + 211.3f) * 0.7f
                     + Mathf.PerlinNoise(x * 0.03f + offsetZ * 0.17f + 17.9f, z * 0.03f + offsetX * 0.17f + 99.1f) * 0.3f;
            double temp = Math.Max(0.0, Math.Min(1.0, 0.7 + (t - 0.5) * 0.45));
            temp = 1.0 - (1.0 - temp) * (1.0 - temp);
            double hum = Math.Max(0.0, Math.Min(1.0, 0.5 + (hm - 0.5) * 0.45));
            return temp * hum;
        }

        [ThreadStatic] static double[] tcCellScratch;

        /// <summary>The 17 density points up one coarse column (cell cx, cz: blocks cx*4, cz*4), as Beta's func_4061_a, copied into `into`.</summary>
        void OldCell(int cx, int cz, double[] into)
        {
            int gi = -1;
            if (oldCellGrid != null)
            {
                int gx = cx - oldCellX, gz = cz - oldCellZ;
                if ((uint)gx < (uint)oldCellSpan && (uint)gz < (uint)oldCellSpan)
                {
                    gi = gz * oldCellSpan + gx;
                    if (System.Threading.Volatile.Read(ref oldCellDone[gi]) == 1) { Array.Copy(oldCellGrid, gi * OldCells, into, 0, OldCells); return; }
                }
            }
            long key = ColumnKey(cx, cz);
            if (gi < 0 && oldCells.TryGetValue(key, out var got)) { Array.Copy(got, into, OldCells); return; }
            var d = tcCellScratch ?? (tcCellScratch = new double[OldCells]);

            double scaleN = oScale.Sample(cx, 10.0, cz, 1.121, 1.0, 1.121);
            double depthN = oDepth.Sample(cx, 10.0, cz, 200.0, 1.0, 200.0);

            double d3 = OldClimate(cx * 4 + 2, cz * 4 + 2);
            double d4 = 1.0 - d3; d4 *= d4; d4 *= d4; d4 = 1.0 - d4;
            double d5 = (scaleN + 256.0) / 512.0;
            d5 *= d4;
            if (d5 > 1.0) d5 = 1.0;
            double d6 = depthN / 8000.0;
            if (d6 < 0.0) d6 = -d6 * 0.3;
            d6 = d6 * 3.0 - 2.0;
            if (d6 < 0.0)
            {
                d6 /= 2.0;
                if (d6 < -1.0) d6 = -1.0;
                d6 /= 1.4;
                d6 /= 2.0;
                d5 = 0.0;
            }
            else
            {
                if (d6 > 1.0) d6 = 1.0;
                d6 /= 8.0;
            }
            if (d5 < 0.0) d5 = 0.0;
            d5 += 0.5;
            d6 = d6 * OldCells / 16.0;
            double d7 = OldCells / 2.0 + d6 * 4.0;

            // (ours: round the world's centre the land's middle is lifted just over the sea, so you begin on land)
            float ddx = cx * 4 + 2 - wallCenter.x, ddz = cz * 4 + 2 - wallCenter.y;
            float w = Mathf.Clamp01(1f - Mathf.Sqrt(ddx * ddx + ddz * ddz) / OldStartRadius);
            if (w > 0f) d7 = Math.Max(d7, d7 + (8.9 - d7) * (w * w * (3f - 2f * w)));

            for (int j = 0; j < OldCells; j++)
            {
                double d9 = (j - d7) * 12.0 / d5;
                if (d9 < 0.0) d9 *= 4.0;
                double sel = (oMain.Sample(cx, j, cz, OldScale / 80.0, OldScale / 160.0, OldScale / 80.0) / 10.0 + 1.0) / 2.0;
                double d8;
                if (sel < 0.0) d8 = oMinLimit.Sample(cx, j, cz, OldScale, OldScale, OldScale) / 512.0;
                else if (sel > 1.0) d8 = oMaxLimit.Sample(cx, j, cz, OldScale, OldScale, OldScale) / 512.0;
                else
                {
                    double a = oMinLimit.Sample(cx, j, cz, OldScale, OldScale, OldScale) / 512.0;
                    double b = oMaxLimit.Sample(cx, j, cz, OldScale, OldScale, OldScale) / 512.0;
                    d8 = a + (b - a) * sel;
                }
                d8 -= d9;
                if (j > OldCells - 4)
                {
                    double t = (j - (OldCells - 4)) / 3.0;
                    d8 = d8 * (1.0 - t) + -10.0 * t;
                }
                d[j] = d8;
            }
            Array.Copy(d, into, OldCells);
            if (gi >= 0)
            {
                Array.Copy(d, 0, oldCellGrid, gi * OldCells, OldCells);
                System.Threading.Volatile.Write(ref oldCellDone[gi], 1);   // (after the values: a reader that sees 1 sees them)
            }
            else
            {
                if (oldCells.Count > 20000) oldCells.Clear();
                oldCells[key] = (double[])d.Clone();
            }
        }

        // A block column of the old land, in Beta's codes (index = Beta y), cached a few per thread.
        [ThreadStatic] static long[] tcKeys;
        [ThreadStatic] static byte[][] tcCols;
        [ThreadStatic] static int[] tcGen;
        [ThreadStatic] static double[] tcDens, tcC00, tcC10, tcC01, tcC11;
        [ThreadStatic] static byte[] tcFillCol;
        const int TcSize = 2048;

        byte[] OldColumn(int x, int z)
        {
            OldInit();
            if (tcKeys == null)
            {
                tcKeys = new long[TcSize]; tcCols = new byte[TcSize][]; tcGen = new int[TcSize]; tcDens = new double[OldCells];
                tcC00 = new double[OldCells]; tcC10 = new double[OldCells]; tcC01 = new double[OldCells]; tcC11 = new double[OldCells];
            }
            long key = ColumnKey(x, z);
            int slot = (int)((uint)(x * 73856093 ^ z * 19349663) % TcSize);
            if (tcCols[slot] != null && tcKeys[slot] == key && tcGen[slot] == oldGeneration) return tcCols[slot];

            // the density up this column, from the 4 coarse columns round it
            int cx = FloorDiv(x, 4), cz = FloorDiv(z, 4);
            double fx = (x - cx * 4) / 4.0, fz = (z - cz * 4) / 4.0;
            double[] c00 = tcC00, c10 = tcC10, c01 = tcC01, c11 = tcC11;
            OldCell(cx, cz, c00); OldCell(cx + 1, cz, c10); OldCell(cx, cz + 1, c01); OldCell(cx + 1, cz + 1, c11);
            for (int j = 0; j < OldCells; j++)
            {
                double a = c00[j] + (c10[j] - c00[j]) * fx, b = c01[j] + (c11[j] - c01[j]) * fx;
                tcDens[j] = a + (b - a) * fz;
            }

            // the surface's own noise and rolls for this column (Beta's sand, gravel and depth noises)
            const double s = 0.03125;
            uint h = Hash(x, z, seed + 8191);
            double r1 = (h & 0xFFFF) / 65536.0, r2 = ((h >> 16) & 0xFFFF) / 65536.0;
            uint h2 = Hash(z, x, seed + 1237);
            double r3 = (h2 & 0xFFFF) / 65536.0;
            bool sand = oBeach.Sample(x, z, 0.0, s, s, 1.0) + r1 * 0.2 > 0.0;
            double gravelNoise = oBeach.Sample(x, 109.0134, z, s, 1.0, s) + r2 * 0.2;
            bool gravel = gravelNoise > 3.0;
            // (sea and lake beds: sand, with patches of gravel - 2026-10-27 21:54, user: "lets make lake/ocean beds sand or
            //  gravel not dirt". Beta left them dirt, under its grass-less top.)
            byte bed = gravelNoise > 0.5 ? OGravel : OSand;
            int depth = (int)(oSurfaceDepth.Sample(x, z, 0.0, s * 2.0, s * 2.0, s * 2.0) / 3.0 + 3.0 + r3 * 0.25);
            // (sandstone under a run of sand, 1 - 4 deep, as Beta's sandstone under its beaches - 2026-11-27, user: "Lets make sand stone
            //  to go under sand". Beta's was 0 - 3; ours always at least 1, so sand never lies straight on the stone or over a cave's air)
            int sandstoneDepth = 1 + (int)((h2 >> 16) & 3);

            var col = tcCols[slot] ?? (tcCols[slot] = new byte[OldHeight]);   // (the slot's own array, reused: no garbage. A caller
                                                                              //  that holds on to a column takes a copy: OldColumnCopy)
            int j1 = -1;
            byte top = OGrass, filler = ODirt;
            for (int by = OldHeight - 1; by >= 0; by--)
            {
                int cy = by >> 3;
                double dens = tcDens[cy] + (tcDens[cy + 1] - tcDens[cy]) * ((by & 7) / 8.0);
                if (dens <= 0.0)
                {
                    if (by < OldSea) col[by] = OWater;   // (water doesn't end a run, as in Beta)
                    else { col[by] = OAir; j1 = -1; }
                    continue;
                }
                if (j1 == -1)
                {
                    if (depth <= 0) { top = OAir; filler = OStone; }
                    else if (by >= OldSea - 4 && by <= OldSea + 1)
                    {
                        top = OGrass; filler = ODirt;
                        if (gravel) { top = OAir; filler = OGravel; }
                        if (sand) { top = OSand; filler = OSand; }
                    }
                    if (by < OldSea && top == OAir) top = OWater;
                    if (by < OldSea - 1 && filler == ODirt) filler = bed;   // (under water: a sand or gravel bed, not dirt)
                    j1 = depth;
                    col[by] = by >= OldSea - 1 ? top : filler;
                }
                else if (j1 > 0)
                {
                    j1--; col[by] = filler;
                    if (j1 == 0 && filler == OSand) { j1 = sandstoneDepth; filler = OSandstone; }   // (the sand ends: sandstone under it)
                }
                else col[by] = OStone;
            }
            tcCols[slot] = col; tcKeys[slot] = key; tcGen[slot] = oldGeneration;
            return col;
        }

        /// <summary>This world's block for one of the old land's codes.</summary>
        ushort OldId(byte code, ushort top, ushort surface, ushort fill)
        {
            switch (code)
            {
                case OAir: return BlockRegistry.Air;
                case OGrass: return top;
                case ODirt: return surface;
                case OSand: return sandId != BlockRegistry.Air ? sandId : surface;
                case OGravel: return gravelId != BlockRegistry.Air ? gravelId : fill;
                case OSandstone: return sandstoneId != BlockRegistry.Air ? sandstoneId : fill;
                case OWater: return waterId;
                default: return fill;
            }
        }

        /// <summary>The old land's block at a height in a column already worked out (below Beta's 0: stone).</summary>
        ushort OldBlockIn(byte[] col, int y, ushort top, ushort surface, ushort fill)
        {
            int by = OldY(y);
            if (by < 0) return fill;
            if (by >= OldHeight) return BlockRegistry.Air;
            return OldId(col[by], top, surface, fill);
        }

        /// <summary>A column of the old land the caller may keep while it works out others (one per thread, reused).</summary>
        byte[] OldColumnCopy(int x, int z)
        {
            var c = OldColumn(x, z);
            var into = tcFillCol ?? (tcFillCol = new byte[OldHeight]);
            Buffer.BlockCopy(c, 0, into, 0, OldHeight);
            return into;
        }

        /// <summary>The highest solid block of the old land in this column (water isn't solid).</summary>
        int OldHeightAt(int x, int z)
        {
            OldInit();
            int gi = -1;
            if (oldHeightGrid != null)
            {
                int gx = x - oldGridX, gz = z - oldGridZ;
                if ((uint)gx < (uint)oldGridSpan && (uint)gz < (uint)oldGridSpan)
                {
                    gi = gz * oldGridSpan + gx;
                    int g = oldHeightGrid[gi];
                    if (g != int.MinValue) return g;
                }
            }
            long key = ColumnKey(x, z);
            if (gi < 0 && oldHeights.TryGetValue(key, out int got)) return got;
            byte[] col = OldColumn(x, z);
            int by = OldHeight - 1;
            while (by >= 0 && (col[by] == OAir || col[by] == OWater)) by--;
            int h = FromOldY(by);   // (by -1: nothing at all, the stone under Beta's 0 is the top)
            if (gi >= 0) oldHeightGrid[gi] = h;   // (an int is written whole; two threads write the same value)
            else
            {
                if (oldHeights.Count > 200000) oldHeights.Clear();
                oldHeights[key] = h;
            }
            return h;
        }

        /// <summary>Is this column's top block grass (where plants, trees and rope grass bulbs may be)?</summary>
        bool OldGrassTop(int x, int z)
        {
            int by = OldY(OldHeightAt(x, z));
            return by >= 0 && by < OldHeight && OldColumn(x, z)[by] == OGrass;
        }

        /// <summary>True if this column of the old land is topped with open sand - sand with air over it, not under water (a beach, a dry
        /// shore): where sandstone rocks lie (2026-11-29, user: "Lets make sand stone rock set").</summary>
        bool OldSandTop(int x, int z)
        {
            int by = OldY(OldHeightAt(x, z));
            if (by < 0 || by >= OldHeight) return false;
            var col = OldColumn(x, z);
            return col[by] == OSand && (by + 1 >= OldHeight || col[by + 1] == OAir);
        }
    }
}
