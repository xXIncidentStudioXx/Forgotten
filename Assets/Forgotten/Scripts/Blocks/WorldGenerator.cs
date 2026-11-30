using System.Collections.Generic;
using System;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// Decides what block is at any position in an unedited world.
    /// Rolling hills from layered Perlin noise: one layer of the top block
    /// (grass), a few layers of the surface block (dirt), then the fill block
    /// (stone) all the way down, and solid fill under the world floor.
    /// Tall pines stand on the surface: a bare lower trunk, then stepped rings
    /// of leaves that narrow to a single tip. The world is a square of WorldSize
    /// blocks; a solid stone wall fills everything from wallDistance out to its edge,
    /// and past the edge is solid too.
    /// </summary>
    /// <summary>What kind of land a world has (chosen on the title screen, kept with the world).</summary>
    public enum WorldType : byte
    {
        /// <summary>Rolling hills, as always.</summary>
        Normal,
        /// <summary>Level ground at Base Height everywhere (still trees, grass, tunnels and the Hollow under it).</summary>
        Flat,
        /// <summary>The land sunk under a sea up to Base Height: a few islands, a small one where you begin.</summary>
        Water,
        /// <summary>Minecraft Beta 1.7.3's land: wild 3D-noise hills with overhangs and cliffs, plains, oceans and beaches (see WorldGeneratorOldTerrain.cs).</summary>
        Old,
    }

    [Serializable]
    public partial class WorldGenerator   // (partial: the old land is in WorldGeneratorOldTerrain.cs)
    {
        public int seed = 48213;
        /// <summary>What kind of land this world has (set from the title screen before anything's built).</summary>
        [NonSerialized] public WorldType worldType = WorldType.Normal;
        /// <summary>The still (source) water block, for the sea of a water world (set by BlockWorld).</summary>
        [NonSerialized] public ushort waterId;

        [Tooltip("Average ground height.")]
        public float baseHeight = 4f;
        [Tooltip("How far hills rise above / dip below the average.")]
        public float amplitude = 10f;
        [Tooltip("Smaller = wider, gentler hills.")]
        public float scale = 0.018f;
        [Range(1, 6)] public int octaves = 4;
        [Tooltip("Layers of top + surface block (grass + dirt) before the fill block (stone).")]
        public int surfaceDepth = 3;

        [Header("Water world")]
        [Tooltip("How far under the sea the sea floor lies, on average.")]
        [Min(4)] public int oceanDepth = 16;
        [Tooltip("How much of a water world rises out of the sea as islands (0 none - 1 a lot).")]
        [Range(0f, 1f)] public float islandAmount = 0.3f;
        [Tooltip("How far out (blocks) the island you begin on reaches.")]
        [Min(3f)] public float startIslandRadius = 10f;

        [Header("World size and wall")]
        [Tooltip("Width of the whole world in blocks, centred on Wall Center. Nothing exists past its edge.")]
        [Min(16)] public int worldSize = 10000;
        [Tooltip("A square of solid stone around the start, reaching from the world floor all the way up, and out to the edge of the world.")]
        public bool boundaryWall = true;
        [Tooltip("Blocks from the centre to the inside face of the wall, on every side.")]
        [Min(1)] public int wallDistance = 320;
        [Tooltip("Centre of the world and the walled area (x, z). The player starts at 0, 0.")]
        public Vector2Int wallCenter = Vector2Int.zero;
        [Tooltip("How much of the wall's inside face is worn away (0 = perfectly flat). Wear is only ever one block deep, and only on the top third of the wall.")]
        [Range(0f, 1f)] public float wallWearAmount = 0.4f;
        [Tooltip("How far the wall rises above the average ground height (Base Height), at the lowest dips of its top. Hills rise above this (see Wall Hill Height).")]
        [Min(1)] public int wallRise = 96;   // (was wallHeight) (renamed 2026-10-27 20:05: a scene or editor holding the old field's value kept it - the new default never applied; a new name takes the new default)
          // (3 chunks; 64, 2 chunks, until 2026-10-27 19:00 - user: "lets make it 3 chunks tall")
        [Tooltip("The wall's top rolls in hills: they rise up to this many blocks above Wall Height (0 = a flat top).")]
        [Range(0, 64)] public int wallHillHeight = 3;   // (8 until 2026-10-26 18:07, user: "make the top of the wall more flat"; 20 until 2026-10-25, "top of the wall is too hilly")
        [Tooltip("Size of the hills on the wall's top. Smaller = wider, gentler hills.")]
        [Range(0.002f, 0.08f)] public float wallHillScale = 0.009f;   // (0.014 until 2026-10-25: wider, gentler swells)
        [Tooltip("Wear starts light at the bottom of the top third and reaches the full amount this many blocks higher.")]
        [Min(1)] public int wallWearFadeIn = 4;
        [Tooltip("The wall is a rough cliff face: rock buttresses, ledges and overhangs stick out from it by up to this many blocks.")]
        [Range(0, 12)] public int cliffDepth = 2;

        [Header("Trees")]
        [Tooltip("The ground is split into squares this many blocks wide; each may hold one tree.")]
        [Range(8, 32)] public int treeSpacing = 8;
        [Tooltip("Chance that a square has a tree.")]
        [Range(0f, 1f)] public float treeChance = 0.5f;
        [Tooltip("Shortest and tallest trunk, in blocks.")]
        public Vector2Int trunkHeight = new Vector2Int(7, 11);
        [Tooltip("No trees grow within this many blocks of the boundary wall.")]
        [Min(0)] public int treeWallClearance = 8;

        [Header("Plains")]
        // (2026-10-27, user: "lets add plains area so theres not just trees every were")
        [Tooltip("How much of the land is open plains: wide areas with almost no trees and more standing grass. 0 = none.")]
        [Range(0f, 1f)] public float plainsCover = 0.35f;
        [Tooltip("Size of the plains. Smaller = bigger, fewer plains.")]
        [Range(0.002f, 0.03f)] public float plainsScale = 0.007f;
        [Tooltip("Of the trees that would grow in a plain, this share still does: a lone tree here and there.")]
        [Range(0f, 1f)] public float plainsTreeChance = 0.04f;
        [Tooltip("How much more standing grass grows in the plains (0 = no more than elsewhere).")]
        [Range(0f, 1f)] public float plainsGrass = 0.3f;

        [Header("Birch pine groves")]
        [Tooltip("How much of the land lies in groves of birch pines (pale-barked pines with thin grey needles). Every tree inside a grove is a birch pine; outside them, ordinary pines.")]
        [Range(0f, 1f)] public float birchGroveCover = 0.25f;
        [Tooltip("Size of the groves. Smaller = bigger, fewer groves.")]
        [Range(0.004f, 0.05f)] public float birchGroveScale = 0.012f;
        [Tooltip("Birch pines' trunks are this many blocks taller than a pine's.")]
        [Range(0, 6)] public int birchExtraHeight = 2;

        [Header("Tunnels")]
        [Tooltip("Chains of straight 2x2 tunnels running through the ground and the wall, each link joined to the next, some of them staircases. A few open onto the land, through the wall at ground level (see Wall Entrances).")]
        public bool tunnels = true;
        [Tooltip("How many tunnels break out through the wall's face at ground level. The first few go on different sides of the wall.")]
        [Range(1, 16)] public int wallEntrances = 6;
        [Tooltip("The world is split into squares this many blocks wide; each may hold one chain of tunnels, which stays within its square's neighbourhood.")]
        [Range(48, 256)] public int chainCellSize = 96;
        [Tooltip("Chance that a square has a chain.")]
        [Range(0f, 1f)] public float chainChance = 0.75f;
        [Tooltip("How many straight passages make up a maze (fewest, most).")]
        public Vector2Int mazePassages = new Vector2Int(32, 64);
        [Tooltip("How many of a chain's links are staircases (fewest, most).")]
        public Vector2Int chainStairs = new Vector2Int(3, 6);
        [Tooltip("Length of each straight, level link in blocks (shortest, longest).")]
        public Vector2Int linkLength = new Vector2Int(8, 24);
        [Tooltip("Chance that a staircase is a spiral shaft instead: a 5x5 hole with 1-wide steps winding round its sides, the hole running on above and below the steps.")]
        [Range(0f, 1f)] public float spiralShaftChance = 0.35f;
        [Tooltip("How far a spiral shaft's hole carries on past the top and bottom of its steps (fewest, most blocks).")]
        public Vector2Int shaftOverrun = new Vector2Int(4, 12);
        // (2026-10-27 20:27, user: "lets add a 1x1 tunnel going thru them as well and let spiral shafts stack")
        [Tooltip("Chance, for each extra flight, that a spiral shaft carries on into another one stacked straight on top (or under): up to 3 high, 24-48 blocks.")]
        [Range(0f, 1f)] public float shaftStackChance = 0.5f;
        [Tooltip("Fewest and most crawlways in each maze: straight passages one block wide and one tall that cut through it, through rock and across its passages.")]
        public Vector2Int crawlways = new Vector2Int(1, 3);
        [Tooltip("Shortest and longest crawlway (blocks).")]
        public Vector2Int crawlwayLength = new Vector2Int(14, 40);
        [Tooltip("Tunnels run at heights this many blocks apart; a staircase climbs or drops one or two of these steps.")]
        [Range(2, 16)] public int tunnelLevelStep = 4;
        [Tooltip("How far below the ground's middle height (Base Height) the tunnels reach at most. The world goes far deeper; the tunnels stay up near the surface.")]
        [Min(8)] public int tunnelMaxDepth = 60;

        [Header("Standing grass")]
        [Tooltip("How much of the ground is covered by patches of standing grass. Between the patches there's none.")]
        [Range(0f, 1f)] public float grassPatchCover = 0.3f;
        [Tooltip("How thickly standing grass grows inside a patch.")]
        [Range(0f, 1f)] public float grassPatchDensity = 0.7f;
        [Header("Rope grass bulbs and meadows")]
        [Tooltip("The land is split into squares this many blocks wide; each may have a rope grass bulb buried in it, with a meadow of rope grass over it.")]
        [Range(16, 128)] public int ropeBulbSpacing = 40;
        [Tooltip("Chance that a square has a bulb.")]
        [Range(0f, 1f)] public float ropeBulbChance = 0.3f;
        [Tooltip("How far under the surface a bulb lies (least, most blocks).")]
        public Vector2Int ropeBulbDepth = new Vector2Int(2, 5);
        [Tooltip("How far around its bulb a meadow reaches, on average (blocks). Some are a little bigger, some smaller, and their edges are ragged.")]
        [Range(2f, 14f)] public float ropeMeadowRadius = 6f;   // (6 ×0.75 - 1.25 per bulb until 2026-10-26; then 9 for every meadow - user: "let's make bulb reach consistent at 9"; then 6, the bulbs' reach too - "let's make rope grass meadow smaller")
        [Tooltip("How thickly rope grass grows in a meadow. Inside one, no ordinary standing grass grows.")]
        [Range(0f, 1f)] public float ropeMeadowDensity = 0.45f;

        [Header("Things lying on the ground")]
        [Tooltip("Chance that a patch of open grass has a rock lying on it (small, medium or large: 55/35/10%).")]
        [Range(0f, 0.1f)] public float smallRocksChance = 0.012f;
        [Tooltip("Chance that a patch of open grass has a flint lying on it (rarer; small, medium or large: 55/35/10%).")]
        [Range(0f, 0.05f)] public float flintChance = 0.003f;
        [Tooltip("Chance that a patch of open grass has a piece of scrap metal lying on it (small, medium or large: 55/35/10%).")]
        [Range(0f, 0.05f)] public float scrapChance = 0.0015f;
        [Tooltip("Chance that a spot of cave floor (or the Hollow's) has a piece of scrap metal lying on it - more of it the deeper (small, medium or large: 55/35/10%).")]
        [Range(0f, 0.05f)] public float caveScrapChance = 0.004f;
        [Tooltip("Chance that open grass near a tree has a fallen stick on it.")]
        [Range(0f, 0.2f)] public float fallenStickChance = 0.04f;
        [Tooltip("How near a tree's trunk (blocks) fallen sticks lie.")]
        [Range(1, 6)] public int fallenStickReach = 4;
        [Tooltip("Chance that open grass under a tree's crown has one of its cones lying on it (a pine's or a birch pine's, by the tree) - 2026-10-30, tree seeds.")]
        [Range(0f, 0.2f)] public float coneChance = 0.03f;
        [Tooltip("How near a tree's trunk (blocks) its cones lie.")]
        [Range(1, 6)] public int coneReach = 3;

        // Set by BlockWorld: the standing grass block, rope grass, and the rope grass bulb (0 = none).
        [NonSerialized] public ushort tallGrassId, ropeGrassId, ropeBulbId;
        // Set by BlockWorld: clay (2026-10-27) - 0 = none (see ClayIn).
        [NonSerialized] public ushort clayId;
        // Set by BlockWorld: the small things lying on the ground (0 = none).
        [NonSerialized] public ushort smallRocksId, flintId, fallenStickId, birchFallenStickId;   // (birchFallenStickId: a fallen stick under a birch pine - 2026-11-28)
        // ...and the other sizes of rock and flint ("small_rocks" is the small rock, "flint" the medium flint)
        [NonSerialized] public ushort mediumRockId, largeRockId, smallFlintId, largeFlintId;
        // ...and scrap metal in its three sizes (2026-10-28)
        [NonSerialized] public ushort smallScrapId, mediumScrapId, largeScrapId;
        // ...and the scrap plates and blades, small / medium / large (2026-11-08 18:02, user: "Lets make more scrap parts plate blade"; chose: found lying around, parts for tools (and melted down), small / medium / large): where a piece of scrap lies, now
        // and then a plate (ScrapPlateShare) or a blade (ScrapBladeShare) of its size instead
        [NonSerialized] public ushort[] scrapPlateIds = { BlockRegistry.Air, BlockRegistry.Air, BlockRegistry.Air }, scrapBladeIds = { BlockRegistry.Air, BlockRegistry.Air, BlockRegistry.Air };
        const uint ScrapPlateShare = 25, ScrapBladeShare = 20;   // (out of 100)
        ushort ScrapPart(ushort pick, uint roll)
        {
            int size = pick == smallScrapId ? 0 : pick == mediumScrapId ? 1 : pick == largeScrapId ? 2 : -1;
            if (size < 0) return pick;
            uint r = roll % 100u;
            ushort alt = r < ScrapPlateShare ? scrapPlateIds[size] : r < ScrapPlateShare + ScrapBladeShare ? scrapBladeIds[size] : BlockRegistry.Air;
            return alt != BlockRegistry.Air ? alt : pick;
        }
        bool IsScrapPart(ushort id)
        {
            if (id == BlockRegistry.Air) return false;
            for (int i = 0; i < 3; i++) if (id == scrapPlateIds[i] || id == scrapBladeIds[i]) return true;
            return false;
        }
        // ...and the deep stones' rocks, small, medium, large (2026-10-31): Old Stone's, Hollowstone's
        [NonSerialized] public ushort oldRockSmallId, oldRockMediumId, oldRockLargeId, hollowRockSmallId, hollowRockMediumId, hollowRockLargeId;
        [NonSerialized] public ushort sandRockSmallId, sandRockMediumId, sandRockLargeId;   // (sandstone's rocks - 2026-11-29)
        [Tooltip("Chance a column of the old land's open sand (beaches, dry shores) has a sandstone rock lying on it.")]
        [Range(0f, 0.1f)] public float sandRockChance = 0.012f;
        [Tooltip("Chance that an open spot of cave floor on Old Stone or Hollowstone has a rock of that stone lying on it (small, medium or large: 55/35/10%).")]
        [Range(0f, 0.1f)] public float deepRockChance = 0.02f;
        // ...and the trees' cones (2026-10-30, tree seeds): a pine's, a birch pine's
        [NonSerialized] public ushort pineConeId, birchConeId;

        // Set by BlockWorld from the registry (0 = that block doesn't exist, no trees).
        [NonSerialized] public ushort logId, leavesId;
        // Set by BlockWorld: the birch pine's blocks (0 = none: its groves grow ordinary pines).
        [NonSerialized] public ushort birchLogId, birchLeavesId;
        // Set by BlockWorld: highest buildable height (the wall only wears away below it).
        [NonSerialized] public int worldTopY = int.MaxValue;
        // Set by BlockWorld: the bottom layer of the world is lined with this (0 = nothing special).
        [NonSerialized] public ushort floorId;
        // Set by BlockWorld: lava, for the Hollow's lava pools (0 = no lava).
        [NonSerialized] public ushort lavaId;
        [NonSerialized] public int worldBottomY = int.MinValue;

        // ---------------- The Hollow: the biome at the bottom of the world ----------------
        // A vast, pitch-black cavern above a bumpy unbreakable floor with spikes, under an uneven
        // ceiling with stalactites, with huge stone boulders running from ceiling to floor. It spreads
        // under the whole world, the boundary wall included, right out to the world's edge.

        [Header("The Hollow: floor")]
        [Tooltip("How many blocks the bumpy floor rises at most (besides the spikes).")]
        [Range(0, 4)] public int floorBumps = 2;
        [Tooltip("Spikes of unbreakable stone rise this many blocks from the bottom.")]
        public Vector2Int floorSpikeHeight = new Vector2Int(5, 10);
        [Tooltip("The floor is split into squares this wide; each may hold one spike.")]
        [Range(4, 32)] public int floorSpikeSpacing = 7;
        [Tooltip("Chance that a square has a spike.")]
        [Range(0f, 1f)] public float floorSpikeChance = 0.45f;

        [Header("The Hollow: cavern")]
        [Tooltip("The Hollow: the open cavern biome above the unbreakable floor, under the whole world.")]
        [UnityEngine.Serialization.FormerlySerializedAs("bottomCave")]
        public bool hollow = true;
        [Tooltip("Lowest and highest the Hollow's ceiling sits above the bottom of the world.")]
        public Vector2Int hollowHeight = new Vector2Int(96, 104);   // (was hollowCeiling, 12-19) (renamed 2026-10-27 20:05: a scene or editor holding the old field's value kept it - the new default never applied; a new name takes the new default)   // (about 100 tall; 12-19 until 2026-10-27 19:52, user: "lets make it 100 blocks tall")
        // A world made before the deep world (its bottom at -64) keeps its old low Hollow (12-19), so it never reaches up to the land.
        bool ShallowWorld => worldBottomY > -256;
        int HollowCeilLo => ShallowWorld ? 12 : Mathf.Min(hollowHeight.x, hollowHeight.y);
        int HollowCeilHi => ShallowWorld ? 19 : Mathf.Max(hollowHeight.x, hollowHeight.y);
        [Tooltip("Stalactites hang this many blocks down from the ceiling.")]
        public Vector2Int stalactiteLength = new Vector2Int(2, 5);
        [Tooltip("Huge lumpy stone boulders from the ceiling down to the floor: one may stand in each square this wide.")]
        [Range(16, 160)] public int hollowPillarSpacing = 72;   // (more room between them, 2026-10-27 22:04, user: "lets give the collums a wider base and more space between them": was hollowColumnSpacing 42 - renamed so the new default applies)   // (2026-10-27 21:56, user: "in the hollow lets have half as many collums comming down and make thim twice as big": squares twice the area, was boulderSpacing 30 - renamed so the new default applies)
        [Tooltip("Chance that a square has a boulder.")]
        [Range(0f, 1f)] public float boulderChance = 0.55f;
        [Tooltip("Smallest and largest boulder radius (blocks), at its widest.")]
        public Vector2Int hollowColumnRadius = new Vector2Int(8, 16);   // (twice as big, 21:56: was boulderRadius 4-8)

        [Header("The Hollow: lava")]
        [Tooltip("Lava fills the lowest dips in the Hollow's bumpy floor. Higher = more of the floor dips down and fills with lava (0 = none, about 0.33 = every low spot).")]
        [Range(0f, 0.33f)] public float lavaLowSpots = 0.27f;
        [Tooltip("Only dips in some areas of the Hollow hold lava; the rest stay as empty dips. Higher = fewer lava areas (0.5 about half, 0.6 about a quarter, 0.7 very few).")]
        [Range(0f, 1f)] public float lavaRegionCutoff = 0.68f;

        [Header("The Hollow: lava sea")]
        [Tooltip("The bottom third of the Hollow is a sea of lava, sealed under a crust of obsidian three blocks thick - the Hollow's floor now; " +
                 "the columns stand up out of it. Off: the old floor of spikes and lava pools, open.")]
        public bool hollowLavaSea = true;
        // Set by BlockWorld: the crust over the lava sea (obsidian; Air = no crust, the lava open).
        [NonSerialized] public ushort hollowCrustId;
        const int HollowCrustThick = 3;
        // (2026-11-12 18:00, user: "Lets fill the bottem 3rd of the hollow with lava and put a 3 block tall layer of obsidian on top of ti"):
        // the lava's top - a third of the Hollow's lowest height up from the world's bottom (about 32: the ceiling's 91 - 104 above it) -
        // and the crust's, three over it. Not in an old shallow world's low Hollow. int.MinValue: none.
        int HollowSeaTop => !hollow || !hollowLavaSea || ShallowWorld || lavaId == BlockRegistry.Air || worldBottomY == int.MinValue
            ? int.MinValue : worldBottomY + HollowCeilLo / 3;
        int HollowCrustTop => HollowSeaTop == int.MinValue ? int.MinValue : HollowSeaTop + (hollowCrustId != BlockRegistry.Air ? HollowCrustThick : 0);

        const int MaxSpikeRadius = 3;
        int MaxBoulderReach => Mathf.CeilToInt(Mathf.Max(hollowColumnRadius.x, hollowColumnRadius.y) * BoulderBaseFlare) + 6;
        const float BoulderBaseFlare = 1.75f;   // (how much wider a column's foot is than its middle at most: 22:04)

        // Tallest cone (spike or stalactite) covering this column, 0 if none.
        int ConeAt(int x, int z, int salt, int spacing, float chance, Vector2Int heights)
        {
            int best = 0, s = spacing;
            int lo = Mathf.Min(heights.x, heights.y), hi = Mathf.Max(heights.x, heights.y);
            for (int gx = FloorDiv(x - MaxSpikeRadius, s); gx <= FloorDiv(x + MaxSpikeRadius, s); gx++)
            for (int gz = FloorDiv(z - MaxSpikeRadius, s); gz <= FloorDiv(z + MaxSpikeRadius, s); gz++)
            {
                uint h = Hash(gx, gz, seed + salt);
                if ((h % 1000) / 1000f >= chance) continue;
                int span = Mathf.Max(1, s - 4);
                int cx = gx * s + 2 + (int)((h >> 10) % (uint)span);
                int cz = gz * s + 2 + (int)((h >> 16) % (uint)span);
                int height = lo + (int)((h >> 22) % (uint)(hi - lo + 1));
                float radius = 1.6f + ((h >> 5) % 5) * 0.3f;          // 1.6 .. 2.8 blocks at the base
                float dx = x - cx, dz = z - cz;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d >= radius) continue;
                // cone: full height at the centre, sloping to nothing at the edge
                best = Mathf.Max(best, Mathf.RoundToInt(height * (1f - d / radius)));
            }
            return best;
        }

        /// <summary>Highest unbreakable block in this column: a bumpy floor with spikes rising out of it.
        /// Where it's at the very bottom of the world, the dip is filled with lava (see LavaTopAt).</summary>
        public int FloorTopAt(int x, int z)
        {
            UpdateOffsets();
            // bumps: 0..floorBumps blocks
            float n = Mathf.PerlinNoise(x * 0.19f + offsetZ * 0.3f, z * 0.19f + offsetX * 0.3f);
            int bumps = Mathf.Clamp(Mathf.FloorToInt(n * (floorBumps + 1)), 0, floorBumps);
            // The lowest dips (noise below lavaLowSpots) sink to the very bottom, where lava fills
            // them; every other low spot is raised a step so it forms a rim that holds the lava in.
            if (lavaId != BlockRegistry.Air && floorBumps > 0)
            {
                // Broad, slowly changing areas decide which dips get lava. Dips elsewhere stay as
                // empty dips, except a thin band just outside the lava areas, which is filled in
                // so lava never sits next to an empty dip it could spill into.
                if (n < lavaLowSpots)
                {
                    float region = Mathf.PerlinNoise(x * 0.03f + offsetX * 0.05f + 71.3f, z * 0.03f + offsetZ * 0.05f + 19.7f);
                    bumps = region > lavaRegionCutoff - 0.1f && region <= lavaRegionCutoff ? 1 : 0;
                }
                else bumps = Mathf.Max(bumps, 1);
            }
            return worldBottomY + Mathf.Max(bumps, ConeAt(x, z, 991, floorSpikeSpacing, floorSpikeChance, floorSpikeHeight));
        }

        /// <summary>Lowest solid block of the cave ceiling in this column (uneven, with stalactites).</summary>
        int CeilingAt(int x, int z)
        {
            UpdateOffsets();
            float n = Mathf.PerlinNoise(x * 0.045f + offsetX * 0.2f + 31.7f, z * 0.045f + offsetZ * 0.2f)
                    * 0.75f + Mathf.PerlinNoise(x * 0.16f + 9.1f, z * 0.16f + offsetX * 0.1f) * 0.25f;
            int lo = HollowCeilLo, hi = HollowCeilHi;
            int ceiling = worldBottomY + lo + Mathf.Clamp(Mathf.RoundToInt(n * (hi - lo)), 0, hi - lo);
            return ceiling - ConeAt(x, z, 4441, 6, 0.4f, stalactiteLength);
        }

        // ---- boulders: lumpy stone masses from the ceiling down to the floor ----

        struct Boulder { public float x, z, radius; public int salt; }
        // one list per thread: chunks are generated on several cores at once
        [ThreadStatic] static List<Boulder> nearBoulders;
        static List<Boulder> NearBoulders => nearBoulders ??= new List<Boulder>();

        // The boulders that could reach this column (fills NearBoulders).
        void FindBoulders(int x, int z)
        {
            NearBoulders.Clear();
            int s = hollowPillarSpacing, reach = MaxBoulderReach;
            int lo = Mathf.Min(hollowColumnRadius.x, hollowColumnRadius.y), hi = Mathf.Max(hollowColumnRadius.x, hollowColumnRadius.y);
            for (int gx = FloorDiv(x - reach, s); gx <= FloorDiv(x + reach, s); gx++)
            for (int gz = FloorDiv(z - reach, s); gz <= FloorDiv(z + reach, s); gz++)
            {
                uint h = Hash(gx, gz, seed + 7177);
                if ((h % 1000) / 1000f >= boulderChance) continue;
                int foot = Mathf.CeilToInt(hi * BoulderBaseFlare);   // (kept a whole foot in from the square's sides: room between them)
                int span = Mathf.Max(1, s - 2 * foot);
                var b = new Boulder
                {
                    x = gx * s + foot + (h >> 10) % (uint)span + 0.5f,
                    z = gz * s + foot + (h >> 16) % (uint)span + 0.5f,
                    radius = lo + (h >> 4) % (uint)(hi - lo + 1),
                    salt = (int)(h & 1023),
                };
                float dx = x + 0.5f - b.x, dz = z + 0.5f - b.z;
                float far = b.radius * BoulderBaseFlare + 6f;
                if (dx * dx + dz * dz < far * far) NearBoulders.Add(b);
            }
        }

        // Is this cell inside one of NearBoulders? Each boulder bulges out in the middle of the
        // Hollow, narrows towards the floor and ceiling, and has lumpy, uneven sides.
        bool InBoulder(int x, int y, int z)
        {
            if (NearBoulders.Count == 0) return false;
            float lo = worldBottomY, hi = worldBottomY + HollowCeilHi;
            float t = Mathf.Clamp01((y + 0.5f - lo) / Mathf.Max(hi - lo, 1f)); // 0 floor .. 1 ceiling
            float bulge = 0.7f + 0.3f * Mathf.Sin(t * Mathf.PI);                  // fat in the middle
            // ...and a wide foot spreading out over the floor (22:04): up to BoulderBaseFlare times wider at the bottom
            float footT = 1f - Mathf.Clamp01(t / 0.45f);
            bulge += (BoulderBaseFlare - 0.7f) * footT * footT;
            // ...and the same flare at the top, spreading out under the ceiling (22:52, user: "lets also make the top of the
            // hollow collums bigger like the base"): BoulderBaseFlare times wider where it meets the ceiling
            float headT = 1f - Mathf.Clamp01((1f - t) / 0.45f);
            bulge += (BoulderBaseFlare - 0.7f) * headT * headT;
            foreach (var b in NearBoulders)
            {
                float dx = x + 0.5f - b.x, dz = z + 0.5f - b.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                // lumps: noise around the boulder and up its height
                float ang = Mathf.Atan2(dz, dx);
                // (2026-10-27 22:44, user: "lets also make the hollow collums less spiral like": the height used to slide the
                //  noise along the same directions as the angle, so each lump wound round the column as it rose - a spiral.
                //  Now the height runs along its own axis of the noise: lumps swell and fade going up without turning.)
                float ay = y * 0.07f;
                float n = 0.5f * (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.3f + b.salt * 0.37f, ay + b.salt * 0.53f)
                                + Mathf.PerlinNoise(Mathf.Sin(ang) * 1.3f + b.salt * 0.21f + 17.3f, ay + b.salt * 0.29f + 5.1f));
                float r = b.radius * bulge + (n - 0.5f) * 11f;   // (lumps twice as big too, with the columns: 21:56; 11 not 8 since two noises averaged vary less)
                if (d < r) return true;
            }
            return false;
        }

        // ---- no floating scraps under cuts through the roof (2026-10-27 22:04, user: "if shaft cave ravine percie the hollow
        // they have a habbit of leaving floating blocks"): a great shaft, ravine or cave that comes down into the Hollow's
        // roof (to HollowTopY or lower) stops at its own depth, but the roof's underside is uneven, with stalactites - so
        // under the cut, wherever the ceiling hangs lower, a slab or a stalactite was left hanging between the cut and the
        // Hollow. Now, in any column such a cut reaches down into the roof, the roof under it goes too: the Hollow opens
        // straight up into the cut (the columns of stone standing from the floor are kept).

        // Is this block cut out by a great shaft, ravine or cave?
        bool RoofCutAt(int x, int y, int z, int ground)
            => (GreatShaftsOn && GreatShaftAt(x, y, z) == 1) || (RavinesOn && RavineAt(x, y, z, ground)) || (CavesOn && CaveAt(x, y, z));

        // The lowest height from `from` up to the roof's top (HollowTopY) that one of them cuts, or int.MaxValue if none.
        int RoofCutFrom(int x, int z, int from)
        {
            if (from > HollowTopY) return int.MaxValue;
            int ground = HeightAt(x, z);
            for (int y = from; y <= HollowTopY; y++)
                if (RoofCutAt(x, y, z, ground)) return y;
            return int.MaxValue;
        }

        // Open air of the Hollow? (Not past the edge of the world.)
        bool HollowAir(int x, int y, int z, int floorTop)
        {
            if (!hollow || y <= floorTop || y > HollowTopY) return false;
            if (OutsideWorld(x, z)) return false;
            int c = CeilingAt(x, z);
            if (y >= c && y >= RoofCutFrom(x, z, c)) return false;   // (the roof - unless it's a scrap left under a cut through it)
            FindBoulders(x, z);
            return !InBoulder(x, y, z);
        }

        // The top of the lava in this column's dip, or int.MinValue if there's no lava here.
        int LavaTopAt(int x, int z, int floorTop)
        {
            if (!hollow || lavaId == BlockRegistry.Air || floorBumps <= 0 || floorTop != worldBottomY) return int.MinValue;
            float region = Mathf.PerlinNoise(x * 0.03f + offsetX * 0.05f + 71.3f, z * 0.03f + offsetZ * 0.05f + 19.7f);
            return region > lavaRegionCutoff ? worldBottomY + 1 : int.MinValue;
        }

        int HollowTopY => worldBottomY + HollowCeilHi;


        float offsetX, offsetZ;
        [NonSerialized] volatile int cachedSeed = int.MinValue;
        static readonly object offsetLock = new object();

        // (safe to call from several threads: the offsets are written before the seed that marks them ready)
        void UpdateOffsets()
        {
            if (cachedSeed == seed) return;
            lock (offsetLock)
            {
                if (cachedSeed == seed) return;
                var rng = new System.Random(seed);
                offsetX = (float)rng.NextDouble() * 10000f;
                offsetZ = (float)rng.NextDouble() * 10000f;
                cachedSeed = seed;
            }
        }

        /// <summary>The top of the sea in a water world (the sea fills every column whose ground is below it).</summary>
        public int SeaLevel => Mathf.RoundToInt(baseHeight);
        /// <summary>Is there sea over this height of ground (a water world, ground below the sea's top)?</summary>
        public bool UnderSea(int groundHeight) => HasSea && groundHeight < SeaLevel;   // (a water world, or the old land's oceans and lakes)

        public int HeightAt(int x, int z)
        {
            if (worldType == WorldType.Flat) return Mathf.RoundToInt(baseHeight);
            if (worldType == WorldType.Old) return OldHeightAt(x, z);   // (the top solid block; there may be overhangs and caves under it)
            int h = HillsAt(x, z);
            if (worldType != WorldType.Water) return h;
            // a water world: the hills sunk oceanDepth under the sea, and here and there a broad
            // swell of the land lifting out of it as an island
            UpdateOffsets();
            float sea = SeaLevel;
            float floor = h - oceanDepth;
            float isl = Mathf.PerlinNoise(x * 0.0075f + offsetZ * 0.37f + 51.3f, z * 0.0075f + offsetX * 0.37f + 17.9f);
            float from = Mathf.Lerp(0.85f, 0.45f, islandAmount);   // (how high the swell must be to break the surface)
            if (isl > from) floor += (isl - from) / (1f - from) * (oceanDepth + amplitude + 10f);
            // where you begin: a small island, its shore all round, so you don't start out at sea
            float dx = x - wallCenter.x, dz = z - wallCenter.y;
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            floor = Mathf.Max(floor, sea + 3f - d * (3f / Mathf.Max(3f, startIslandRadius)));
            return Mathf.FloorToInt(floor);
        }

        // the rolling hills (a normal world's ground)
        int HillsAt(int x, int z)
        {
            UpdateOffsets();
            float n = 0f, amp = 1f, freq = scale, norm = 0f;
            for (int o = 0; o < octaves; o++)
            {
                n += Mathf.PerlinNoise(x * freq + offsetX, z * freq + offsetZ) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2f;
            }
            n /= norm;
            return Mathf.FloorToInt(baseHeight + (n - 0.5f) * 2f * amplitude);
        }

        // Clay (2026-10-27, user: "lets make clay and clay lumps"; chose: found both by water and underground): where the ground would be earth or stone -
        //  - by the water (a water world's shores and shallows: ground within ClayShore of the sea's top), patches of it in the top
        //    couple of blocks - the sea bed itself, and under the top block of the shore - where a broad noise is high;
        //  - and veins of it underground (InClayVein: flat ragged lenses, one may lie in each ClayVeinCell cube), from ClayDepth
        //    to ClayDeepest below the surface. None within ClayWallClear of the wall.
        const int ClayShore = 3, ClayDepth = 3;
        const int ClayDeepest = 28;   // (pockets no deeper than this under the ground - 2026-10-27 19:29, user: "lets make clay not generatre very low"; any depth before)
        const float ClayPatchScale = 0.12f, ClayPatchOver = 0.6f;
        // Veins (2026-10-27 19:31, user: "lets make there viens look natural"; they were round balls, one to a 12-block cell):
        // long, flat lenses lying along the ground's layers - longer one way than the other, a little dipping and bent, their
        // edges ragged - one may lie in each ClayVeinCell cube, reaching a few blocks into the next.
        const int ClayVeinCell = 16;
        const int ClayWallClear = 12;   // (no clay within this many blocks of the wall's face - 2026-10-27 19:31, user: "lets also not have them go in to the wall")
        const float ClayVeinChance = 0.3f;
        ushort ClayIn(ushort b, int x, int y, int z, int h, bool sea, ushort surface, ushort fill)
        {
            if (clayId == BlockRegistry.Air || y > h) return b;
            if (b != surface && b != fill && !(sea && y == h)) return b;
            if (boundaryWall && WallRing(x, z) >= wallDistance - ClayWallClear) return b;   // (none in or near the wall)
            if (HasSea && h >= SeaLevel - ClayShore && h <= SeaLevel + 2
                && y >= h - 2 && (sea || y < h))
            {
                UpdateOffsets();
                float n = Mathf.PerlinNoise(x * ClayPatchScale + offsetX * 0.31f + 57.3f, z * ClayPatchScale + offsetZ * 0.31f + 211.9f) * 0.8f
                        + Mathf.PerlinNoise(x * 0.45f + offsetZ * 0.29f + 7.1f, z * 0.45f + offsetX * 0.29f + 93.3f) * 0.2f;   // (ragged edges)
                if (n > ClayPatchOver) return clayId;
            }
            if (y > h - ClayDepth || y < h - ClayDeepest - 5) return b;   // (- 5: a whole vein, judged by its middle)
            // this cell's vein, and the next cell's over where one could reach in (a vein reaches at most 8 from its middle,
            // which sits 4-12 into its cell across and 5-11 up, so it never leaves its own cell's height)
            const int C = ClayVeinCell;
            int gx = FloorDiv(x, C), gy = FloorDiv(y, C), gz = FloorDiv(z, C);
            int lx = x - gx * C, lz = z - gz * C;
            int ax = lx < 4 ? gx - 1 : gx, bx = lx > C - 5 ? gx + 1 : gx;
            int az = lz < 4 ? gz - 1 : gz, bz = lz > C - 5 ? gz + 1 : gz;
            for (int cz = az; cz <= bz; cz++)
            for (int cx = ax; cx <= bx; cx++)
                if (InClayVein(cx, gy, cz, x, y, z, h)) return clayId;
            return b;
        }

        // Iron scrap ore (2026-11-08 21:04, user: "Ok let make Ieon scrap ore"; chose: in stone and in dirt both, gives random iron scrap, the Iron
        // Scrap Pickaxe takes it): small ragged clumps - in the stone (Iron Scrap Ore) and in the earth under the grass (Iron Scrap Dirt), at
        // most one to each ScrapOreCell cube, its middle 2 - 5 into it and at most 2 across, so a clump never leaves its own cube. More in the
        // stone than the earth; none within ClayWallClear of the wall.
        [NonSerialized] public ushort ironScrapOreId, ironScrapDirtId;
        const int ScrapOreCell = 8;
        const float ScrapOreStoneChance = 0.22f, ScrapOreDirtChance = 0.12f;
        ushort ScrapOreIn(ushort b, int x, int y, int z, int h, ushort surface, ushort fill)
        {
            bool stone = b == fill && ironScrapOreId != BlockRegistry.Air, earth = b == surface && y < h && ironScrapDirtId != BlockRegistry.Air;
            if (!stone && !earth) return b;
            if (boundaryWall && WallRing(x, z) >= wallDistance - ClayWallClear) return b;
            const int C = ScrapOreCell;
            int cx = FloorDiv(x, C), cy = FloorDiv(y, C), cz = FloorDiv(z, C);
            uint r = Hash(cx * 37 + cy * 5011, cz, seed + 7411);
            if ((r % 1000) >= (uint)Mathf.RoundToInt((stone ? ScrapOreStoneChance : ScrapOreDirtChance) * 1000f)) return b;
            float mx = cx * C + 2f + (r >> 10) % 4 + 0.5f, my = cy * C + 2f + (r >> 13) % 4 + 0.5f, mz = cz * C + 2f + (r >> 16) % 4 + 0.5f;
            float rad = 1.0f + ((r >> 19) % 5) * 0.2f;                    // (1 - 1.8 across from its middle)
            float dx = x + 0.5f - mx, dy = (y + 0.5f - my) * 1.3f, dz = z + 0.5f - mz;   // (a little flattened)
            float d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (d > rad + 0.5f) return b;
            uint e = Hash(x * 13 + y * 7919, z, seed + 7433);              // (a ragged edge: some of its outer blocks left out)
            if (d > rad - 0.4f && (e & 3) == 0) return b;
            return stone ? ironScrapOreId : ironScrapDirtId;
        }

        // Is this block inside the clay vein of cell (cx, cy, cz), if it has one? (h = this column's ground)
        bool InClayVein(int cx, int cy, int cz, int x, int y, int z, int h)
        {
            const int C = ClayVeinCell;
            uint r = Hash(cx * 31 + cy * 7349, cz, seed + 6113);
            if ((r % 1000) >= (uint)Mathf.RoundToInt(ClayVeinChance * 1000f)) return false;
            uint r2 = Hash(cz * 17 + cy * 911, cx, seed + 6199);
            float mx = cx * C + 4f + (r >> 10) % 9, my = cy * C + 5f + (r >> 14) % 7, mz = cz * C + 4f + r2 % 9;
            if (my < h - ClayDeepest) return false;                    // (too deep: no vein at all, not one cut flat)
            float ang = ((r2 >> 4) & 1023) / 1023f * Mathf.PI * 2f;      // which way it runs
            float len = 3f + ((r2 >> 14) % 9) * 0.5f;                    // half-length 3-7
            float wid = 1.4f + ((r2 >> 18) % 7) * 0.25f;                 // half-width 1.4-2.9
            float hgt = 1f + ((r2 >> 21) % 5) * 0.3f;                    // half-height 1-2.2: flat
            float tilt = ((int)((r >> 22) % 9) - 4) * 0.07f;             // dipping a little along its length
            float bend = ((int)((r >> 26) % 9) - 4) * 0.08f;             // and bent a little
            float dx = x + 0.5f - mx, dz = z + 0.5f - mz;
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            float u = dx * ca + dz * sa, v = -dx * sa + dz * ca;         // along it, across it
            v -= bend * u * u / len;
            float dy = y + 0.5f - my - tilt * u;
            float q = (u / len) * (u / len) + (v / wid) * (v / wid) + (dy / hgt) * (dy / hgt);
            if (q > 1.3f) return false;
            // a ragged edge: the boundary swells and pinches with a smooth noise
            float n = Mathf.PerlinNoise(x * 0.31f + mx * 0.17f + 13.7f, z * 0.31f + y * 0.53f + mz * 0.11f);
            return q <= 0.7f + n * 0.6f;
        }

        public ushort BlockAt(int y, int surfaceHeight, ushort top, ushort surface, ushort fill)
        {
            if (y > surfaceHeight) return BlockRegistry.Air;
            if (y == surfaceHeight) return top;
            return y > surfaceHeight - surfaceDepth ? surface : fill;
        }

        // Square distance (whole blocks) from the wall's centre line, the same on both sides.
        int WallRing(int x, int z) => WallRing(x, z, out _, out _);

        int WallRing(int x, int z, out int dx, out int dz)
        {
            dx = x >= wallCenter.x ? x - wallCenter.x : wallCenter.x - 1 - x;
            dz = z >= wallCenter.y ? z - wallCenter.y : wallCenter.y - 1 - z;
            return Mathf.Max(dx, dz);
        }

        /// <summary>
        /// Weathering on the inside face of the wall: shallow hollows plus scattered chips,
        /// only ever one block deep, and only on the top third of the wall above the ground.
        /// True if this wall cell has worn away.
        /// </summary>
        bool WornAway(int x, int y, int z)
        {
            if (!boundaryWall || wallWearAmount <= 0f) return false;
            int d = WallRing(x, z, out int dx, out int dz);
            // only the face you see (depth 0) can wear, never deeper
            if (d != wallDistance || d >= worldSize / 2) return false;
            int wallTop = WallHillTopAt(x, z);
            if (y > wallTop) return false;

            // only the top third of the wall (from the ground up to the top) is worn
            int ground = HeightAt(x, z);
            float start = ground + (wallTop - ground) * (2f / 3f);
            if (y < start) return false;
            float lift = Mathf.Clamp01((y - start + 1f) / wallWearFadeIn);
            float amount = wallWearAmount * Mathf.Lerp(0.1f, 1f, lift * lift);

            // position along whichever face this cell belongs to (each face gets its own pattern)
            bool xFace = dx >= dz;
            float along = (xFace ? z : x) + (xFace ? (x >= wallCenter.x ? 1000 : 2000) : (z >= wallCenter.y ? 3000 : 4000));
            UpdateOffsets();
            float n = Mathf.PerlinNoise(along * 0.11f + offsetZ * 0.01f, y * 0.16f + 7.3f);
            if (n > 1f - amount * 0.85f) return true;                                   // hollows
            return Hash(x, y * 7 + z, seed + 55) % 1000 < Mathf.RoundToInt(amount * 230f); // stray chips
        }

        /// <summary>
        /// True if this cell is rock sticking out of the wall's face in smooth waves, so the wall
        /// reads as a rippling cliff, not a flat sheet. Only the strip just inside the wall,
        /// cliffDepth blocks deep.
        /// </summary>
        bool CliffRock(int x, int y, int z)
        {
            if (!boundaryWall || cliffDepth <= 0 || y > WallPeakY) return false;
            int d = WallRing(x, z, out int dx, out int dz);
            int inward = wallDistance - 1 - d;                  // 0 = the row right at the wall
            if (inward < 0 || inward >= cliffDepth || d >= worldSize / 2) return false;
            if (y > WallHillTopAt(x, z)) return false;          // (no higher than the wall's top just behind it)

            bool xFace = dx >= dz;
            float along = (xFace ? z : x) + (xFace ? (x >= wallCenter.x ? 1000 : 2000) : (z >= wallCenter.y ? 3000 : 4000));
            UpdateOffsets();
            float o = offsetX * 0.01f;
            // two layers of smooth, slow waves (along the wall and up it), so the rock swells out
            // and sinks back in broad curves - no lone blocks sticking out
            float wide = Mathf.PerlinNoise(along * 0.022f + o, y * 0.018f + 3.1f);        // big slow swells
            float wave = Mathf.PerlinNoise(along * 0.055f + o + 40f, y * 0.045f + 11.7f);  // smaller waves on top
            float jut = (wide * 0.65f + wave * 0.45f - 0.3f) * cliffDepth * 1.6f;
            return inward < Mathf.RoundToInt(jut);
        }

        /// <summary>Height of the boundary wall's top at its lowest dips (the hills rise above this).</summary>
        public int WallTopY => Mathf.RoundToInt(baseHeight) + wallRise;

        /// <summary>Highest the wall's top reaches anywhere: the tops of its tallest hills.</summary>
        public int WallPeakY => WallTopY + Mathf.Max(0, wallHillHeight);

        /// <summary>
        /// How far the wall's top rises above WallTopY here (0 - wallHillHeight, not rounded): broad
        /// rolling hills with a rougher layer on them, rounded on top. (Safe off the main thread.)
        /// </summary>
        public float WallHillAt(float x, float z)
        {
            if (wallHillHeight <= 0) return 0f;
            UpdateOffsets();
            float s = wallHillScale;
            float n = Mathf.PerlinNoise(x * s + offsetZ * 0.7f + 211.3f, z * s + offsetX * 0.7f + 87.1f);   // (just the broad swells: the rougher layer gone, 2026-10-26 18:07 - it was 0.15 of it, 0.3 before 2026-10-25)
            n = Mathf.Clamp01((n - 0.22f) / 0.6f);
            n = n * n * (3f - 2f * n);   // rounded tops, wide low dips between them
            return n * wallHillHeight;
        }

        /// <summary>Height of the wall's top in this column (its hills included).</summary>
        public int WallHillTopAt(int x, int z) => WallTopY + Mathf.FloorToInt(WallHillAt(x, z));

        /// <summary>Top of the solid stone in a wall column: the wall's hilly top, or no limit past the world's edge.</summary>
        public int WallTopAt(int x, int z) => OutsideWorld(x, z) ? int.MaxValue : WallHillTopAt(x, z);

        // Wall cell: solid stone, or, where it's worn away, whatever the land would have there.
        ushort WallBlock(int x, int y, int z, int h, ushort top, ushort surface, ushort fill)
            => WornAway(x, y, z) ? BlockAt(y, h, top, surface, fill) : fill;

        /// <summary>True if this column is past the edge of the world.</summary>
        public bool OutsideWorld(int x, int z) => WallRing(x, z) >= worldSize / 2;

        /// <summary>True if this column is solid stone from top to bottom: the wall, or past the world's edge.</summary>
        public bool InWall(int x, int z)
        {
            int d = WallRing(x, z);
            return d >= worldSize / 2 || (boundaryWall && d >= wallDistance);
        }

        // True if a trunk here would be too close to the wall.
        bool NearWall(int x, int z) => boundaryWall && WallRing(x, z) >= wallDistance - treeWallClearance;

        // Does standing grass grow on top of this column's grass? Patchy: some meadows, some bare.
        /// <summary>How far into a plain this spot is: 0 = not in one (woodland), 1 = well in. Plains are broad,
        /// slow blobs with soft edges, where trees all but stop and the grass grows thicker.</summary>
        public float PlainsAt(int x, int z)
        {
            if (plainsCover <= 0f) return 0f;
            UpdateOffsets();
            float s = plainsScale;
            float n = Mathf.PerlinNoise(x * s + offsetX * 0.41f + 517.3f, z * s + offsetZ * 0.41f + 83.9f) * 0.8f
                    + Mathf.PerlinNoise(x * s * 3.1f + offsetZ * 0.23f + 29.1f, z * s * 3.1f + offsetX * 0.23f + 701.7f) * 0.2f;
            float edge = Mathf.Lerp(0.72f, 0.32f, plainsCover);
            return Mathf.Clamp01((n - edge) / 0.05f);
        }

        bool TallGrassAt(int x, int z)
        {
            if (tallGrassId == BlockRegistry.Air || grassPatchCover <= 0f || grassPatchDensity <= 0f) return false;
            UpdateOffsets();
            // irregular patches: broad blobs with rougher edges, and nothing at all between them
            float patch = Mathf.PerlinNoise(x * 0.055f + offsetZ * 0.02f + 13.1f, z * 0.055f + offsetX * 0.02f + 5.3f) * 0.75f
                        + Mathf.PerlinNoise(x * 0.17f + 41.7f, z * 0.17f + offsetZ * 0.03f) * 0.25f;
            if (plainsGrass > 0f) patch += PlainsAt(x, z) * plainsGrass * 0.6f;   // (the plains: bigger, more joined-up patches)
            float edge = Mathf.Lerp(0.72f, 0.36f, grassPatchCover);
            if (patch < edge) return false;
            float inside = Mathf.Clamp01((patch - edge) / 0.06f); // thins out over the patch's edge
            float chance = grassPatchDensity * inside;
            return Hash(x, z, seed + 177) % 1000 < (uint)Mathf.RoundToInt(chance * 1000f);
        }

        // ---------------- rope grass bulbs: one at most in each square of the land, a few blocks
        // under the surface, with a meadow of rope grass growing over it

        struct RopeBulb { public int x, y, z; public float radius; }

        bool RopeBulbsOn => ropeBulbId != BlockRegistry.Air && ropeBulbChance > 0f;
        int BulbSpacing => Mathf.Max(16, ropeBulbSpacing);
        int BulbReach => Mathf.CeilToInt(Mathf.Max(2f, ropeMeadowRadius)) + 2;   // farthest a meadow reaches from its bulb (and a block or two to spare)

        bool RopeBulbInCell(int gx, int gz, out RopeBulb b)
        {
            b = default;
            uint h1 = Hash(gx, gz, seed + 6151);
            if ((h1 & 0xFFFF) / 65535f >= ropeBulbChance) return false;
            uint h2 = Hash(gx, gz, seed + 9973);
            int s = BulbSpacing, margin = Mathf.Min(BulbReach, s / 2 - 1);
            int room = Mathf.Max(1, s - 2 * margin);
            b.x = gx * s + margin + (int)((h1 >> 16) % (uint)room);
            b.z = gz * s + margin + (int)((h2 & 0xFFFF) % (uint)room);
            if (InWall(b.x, b.z) || NearWall(b.x, b.z)) return false;
            int ground = HeightAt(b.x, b.z);
            if (UnderSea(ground)) return false;               // (nothing grows under the sea)
            if (worldType == WorldType.Old && !OldGrassTop(b.x, b.z)) return false;   // (nor on the old land's sand, gravel or bare stone)
            int lo = Mathf.Max(1, Mathf.Min(ropeBulbDepth.x, ropeBulbDepth.y));
            int hi = Mathf.Max(lo, Mathf.Max(ropeBulbDepth.x, ropeBulbDepth.y));
            b.y = ground - lo - (int)((h2 >> 16) % (uint)(hi - lo + 1));
            if (RavinesOn && (RavineAt(b.x, b.y, b.z, ground) || RavineAt(b.x, ground, b.z, ground))) return false;   // (not in or under a ravine)
            if (CavesOn && (CaveAt(b.x, b.y, b.z) || CaveAt(b.x, ground, b.z))) return false;   // (nor in a cave or under its mouth)
            if (GreatShaftsOn && (GreatShaftAt(b.x, b.y, b.z) != 0 || GreatShaftAt(b.x, ground, b.z) != 0)) return false;   // (nor in a great shaft)
            b.radius = Mathf.Max(2f, ropeMeadowRadius);   // (the same for every bulb)
            return true;
        }

        // Is there a bulb in this very cell (as the world grows it)?
        bool RopeBulbAt(int x, int y, int z)
        {
            if (!RopeBulbsOn) return false;
            int s = BulbSpacing;
            return RopeBulbInCell(FloorDiv(x, s), FloorDiv(z, s), out var b) && b.x == x && b.y == y && b.z == z;
        }

        // How far inside a rope grass meadow this spot is: 0 = outside, 1 = well in. Meadows are
        // round the bulbs under them, with ragged edges.
        float RopeMeadowAt(int x, int z)
        {
            if (ropeGrassId == BlockRegistry.Air || !RopeBulbsOn) return 0f;
            int s = BulbSpacing, reach = BulbReach;
            float best = 0f;
            for (int gx = FloorDiv(x - reach, s); gx <= FloorDiv(x + reach, s); gx++)
            for (int gz = FloorDiv(z - reach, s); gz <= FloorDiv(z + reach, s); gz++)
            {
                if (!RopeBulbInCell(gx, gz, out var b)) continue;
                float dx = x - b.x, dz = z - b.z;
                float d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > b.radius + 1f) continue;
                // a ragged edge: the reach wobbles a little with direction, but never past the radius (0.8 - 1 of it)
                float wob = Mathf.PerlinNoise(x * 0.23f + b.x * 0.01f + 7.7f, z * 0.23f + b.z * 0.01f + 3.1f);
                float edge = b.radius * (0.8f + Mathf.Clamp01(wob) * 0.2f);
                best = Mathf.Max(best, Mathf.Clamp01((edge - d) / 2.5f));
            }
            return best;
        }

        /// <summary>
        /// The standing plant (if any) on top of this column's grass: rope grass in its meadows,
        /// ordinary standing grass in its patches elsewhere, or nothing (Air).
        /// </summary>
        ushort StandingGrassAt(int x, int z)
        {
            float meadow = RopeMeadowAt(x, z);
            if (meadow > 0f)
            {
                // inside a meadow: rope grass in tufts, thinning out over the meadow's edge
                // (and no ordinary grass at all, so the meadows read as their own place)
                float chance = ropeMeadowDensity * meadow;
                return Hash(x, z, seed + 431) % 1000 < (uint)Mathf.RoundToInt(chance * 1000f) ? ropeGrassId : BlockRegistry.Air;
            }
            return TallGrassAt(x, z) ? tallGrassId : BlockRegistry.Air;
        }

        // True if this is one of the standing plants or loose bits trees grow through (tall grass,
        // rope grass, rocks, flint, a stick).
        bool IsStandingGrass(ushort id) => id != BlockRegistry.Air
            && (id == tallGrassId || id == ropeGrassId || id == smallRocksId || id == flintId || id == fallenStickId || id == birchFallenStickId
                || id == mediumRockId || id == largeRockId || id == smallFlintId || id == largeFlintId
                || id == smallScrapId || id == mediumScrapId || id == largeScrapId || IsScrapPart(id)
                || id == sandRockSmallId || id == sandRockMediumId || id == sandRockLargeId);

        /// <summary>
        /// What lies on top of this column's grass: standing grass or rope grass, or where there's
        /// none, now and then a few small rocks, a flint, or - near a tree - a fallen stick.
        /// </summary>
        ushort SurfaceThingAt(int x, int z)
        {
            ushort g = StandingGrassAt(x, z);
            if (g != BlockRegistry.Air) return g;
            uint roll = Hash(x, z, seed + 2741) % 100000;
            float r = roll / 100000f;
            if (flintId != BlockRegistry.Air && r < flintChance) return SizedBit(x, z, smallFlintId, flintId, largeFlintId);
            r -= flintChance;
            if (smallRocksId != BlockRegistry.Air && r >= 0f && r < smallRocksChance) return SizedBit(x, z, smallRocksId, mediumRockId, largeRockId);
            r -= smallRocksChance;
            if (r >= 0f && r < scrapChance && (smallScrapId != BlockRegistry.Air || mediumScrapId != BlockRegistry.Air)) return ScrapPart(SizedBit(x, z, smallScrapId, mediumScrapId, largeScrapId), Hash(x, z, seed + 6271));   // (a plate or blade now and then - 18:02)   // (scrap metal, 2026-10-28)
            r -= scrapChance;
            if (fallenStickId != BlockRegistry.Air && r >= 0f && r < fallenStickChance && NearTreeTrunk(x, z, fallenStickReach, out bool stickBirch)) return stickBirch && birchFallenStickId != BlockRegistry.Air ? birchFallenStickId : fallenStickId;   // (a birch pine's in its bark - 2026-11-28)
            r -= fallenStickChance;
            // a cone fallen from the tree it lies under - a pine's or a birch pine's (2026-10-30, user: "Lets add tree seeds")
            if (r >= 0f && r < coneChance && (pineConeId != BlockRegistry.Air || birchConeId != BlockRegistry.Air) && NearTreeTrunk(x, z, coneReach, out bool underBirch))
            {
                ushort cone = underBirch && birchConeId != BlockRegistry.Air ? birchConeId : pineConeId;
                return cone != BlockRegistry.Air ? cone : birchConeId;
            }
            return BlockRegistry.Air;
        }

        // What lies on the old land's open sand (2026-11-29 18:13, user: "Lets make sand stone rock set"; chose lying on sand): now and then a sandstone rock, sized as
        // the grey rocks are (SizedBit) - sandRockChance of the columns.
        ushort SandThingAt(int x, int z)
        {
            if (sandRockSmallId == BlockRegistry.Air && sandRockMediumId == BlockRegistry.Air && sandRockLargeId == BlockRegistry.Air) return BlockRegistry.Air;
            float r = Hash(x, z, seed + 2749) % 100000u / 100000f;
            return r < sandRockChance ? SizedBit(x, z, sandRockSmallId, sandRockMediumId, sandRockLargeId) : BlockRegistry.Air;
        }

        // Which size of rock or flint lies here: small 55%, medium 35%, large 10% (as with fallen sticks).
        // A size whose block doesn't exist falls back to whichever does.
        ushort SizedBit(int x, int z, ushort small, ushort medium, ushort large)
        {
            uint r = Hash(x, z, seed + 3307) % 100u;
            ushort pick = r < 55u ? small : r < 90u ? medium : large;
            if (pick != BlockRegistry.Air) return pick;
            return medium != BlockRegistry.Air ? medium : small != BlockRegistry.Air ? small : large;
        }

        // Is there a tree's trunk within reach of here (and not right here)?
        bool NearTreeTrunk(int x, int z, int reach) => NearTreeTrunk(x, z, reach, out _);
        // ...and is the nearest such tree a birch pine (for its cones - 2026-10-30)?
        bool NearTreeTrunk(int x, int z, int reach, out bool birch)
        {
            birch = false;
            if (!TreesEnabled) return false;
            int s = Spacing, best = int.MaxValue;
            for (int gx = FloorDiv(x - reach, s); gx <= FloorDiv(x + reach, s); gx++)
            for (int gz = FloorDiv(z - reach, s); gz <= FloorDiv(z + reach, s); gz++)
            {
                if (!TreeInCell(gx, gz, out var t)) continue;
                int dx = t.x - x, dz = t.z - z, d2 = dx * dx + dz * dz;
                if ((dx != 0 || dz != 0) && d2 <= reach * reach && d2 < best) { best = d2; birch = t.birch; }
            }
            return best != int.MaxValue;
        }

        // Is a tree here a birch pine? Inside a grove they all are; over the grove's edge, some.
        bool BirchAt(int x, int z, uint roll)
        {
            if (birchLogId == BlockRegistry.Air || birchGroveCover <= 0f) return false;
            UpdateOffsets();
            float s = birchGroveScale;
            float n = Mathf.PerlinNoise(x * s + offsetZ * 0.53f + 141.1f, z * s + offsetX * 0.53f + 922.6f);
            float edge = Mathf.Lerp(0.72f, 0.36f, birchGroveCover);
            float inside = Mathf.Clamp01((n - edge) / 0.06f);
            return (roll % 1000) < (uint)Mathf.RoundToInt(inside * 1000f);
        }

        /// <summary>Block at any world position, trees included (used where no chunk is loaded).</summary>
        public ushort BlockAtWorld(int x, int y, int z, ushort top, ushort surface, ushort fill)
        {
            ushort b = BlockAtWorldNoTunnels(x, y, z, top, surface, fill);
            if (b != BlockRegistry.Air && b != floorId && b != lavaId && b != ropeBulbId && (b != waterId || waterId == BlockRegistry.Air) && TunnelAt(x, y, z)) return BlockRegistry.Air;   // (a rope grass bulb isn't dug away by a tunnel, as in Fill)
            return Strata(b, x, y, z, fill);   // (the deep stone layers, as Fill puts them in - 2026-10-30)
        }

        /// <summary>The block the world grows here, trees and all, but without the tunnels (for the far land's stand-in, FarLand).</summary>
        public ushort NaturalBlockAt(int x, int y, int z, ushort top, ushort surface, ushort fill) => Strata(BlockAtWorldNoTunnels(x, y, z, top, surface, fill), x, y, z, fill);

        // The land as grown, with the ravines cut out of it (WorldGeneratorRavines.cs): only the land is cut - not trees,
        // rope grass bulbs, water, the Hollow's floor or lava - as Fill does.
        // (and the caves since 2026-10-27, WorldGeneratorCaves.cs - as Fill carves them, with a plant whose ground a cave
        //  took going too)
        ushort BlockAtWorldNoTunnels(int x, int y, int z, ushort top, ushort surface, ushort fill)
        {
            ushort b = BlockAtWorldNoRavines(x, y, z, top, surface, fill);
            bool crust = hollowCrustId != BlockRegistry.Air && b == hollowCrustId;   // (the Hollow's obsidian crust: kept, as its floor and lava are - 2026-11-12)
            if (GreatShaftsOn && b != floorId && b != lavaId && !crust && (waterId == BlockRegistry.Air || b != waterId))
            {
                int gs = GreatShaftAt(x, y, z);   // (a great shaft: its hole, or its path and ribs - WorldGeneratorShafts.cs)
                if (gs == 2) return fill;
                if (gs == 1) return BlockRegistry.Air;
            }
            if (b == BlockRegistry.Air) return b;
            if (CavesOn && IsStandingGrass(b) && CaveAt(x, y - 1, z)) return BlockRegistry.Air;
            if (b == floorId || b == lavaId || b == ropeBulbId || crust
                || (waterId != BlockRegistry.Air && b == waterId) || IsLog(b) || IsLeaves(b)) return b;
            if (RavinesOn && RavineAt(x, y, z, HeightAt(x, z))) return BlockRegistry.Air;
            if (CavesOn && CaveAt(x, y, z)) return BlockRegistry.Air;   // (in the wall too, under its top: CaveAt)
            return b;
        }

        ushort BlockAtWorldNoRavines(int x, int y, int z, ushort top, ushort surface, ushort fill)
        {
            if (y >= worldBottomY && y <= HollowTopY && floorId != BlockRegistry.Air)
            {
                int floorTop = FloorTopAt(x, z);
                if (y <= floorTop) return floorId;                         // unbreakable floor and its spikes
                if (!OutsideWorld(x, z) && y <= LavaTopAt(x, z, floorTop)) return lavaId; // lava in the low spots
                if (y <= HollowCrustTop && hollow && !OutsideWorld(x, z))                // the lava sea and its obsidian crust (2026-11-12) -
                {                                                                         // round the columns, which stand up out of it, as Fill
                    FindBoulders(x, z);
                    if (!InBoulder(x, y, z)) return y <= HollowSeaTop ? lavaId : hollowCrustId;
                }
                if (HollowAir(x, y, z, floorTop)) return BlockRegistry.Air;  // the Hollow
            }
            if (InWall(x, z) && y > WallTopAt(x, z)) return BlockRegistry.Air; // above the wall's top
            if (InWall(x, z))
                return WornAway(x, y, z) ? BlockAt(y, HeightAt(x, z), top, surface, fill) : fill; // solid at every height
            if (CliffRock(x, y, z)) return fill;
            int hh = HeightAt(x, z);
            if (y < hh && RopeBulbAt(x, y, z)) return ropeBulbId;   // (a rope grass bulb, buried)
            bool sea = UnderSea(hh);
            bool old = worldType == WorldType.Old;
            ushort b = ScrapOreIn(ClayIn(old ? OldBlockIn(OldColumn(x, z), y, top, surface, fill)   // (the old land: its own grass, earth, sand, gravel and water)
                                  : BlockAt(y, hh, sea ? surface : top, surface, fill), x, y, z, hh, sea, surface, fill), x, y, z, hh, surface, fill);   // (and iron scrap ore - 2026-11-08 21:04)   // (under the sea: no grass, bare earth; clay here and there)
            if (b != BlockRegistry.Air) return b;
            if (sea && y <= SeaLevel) return waterId;   // (the sea)
            ushort grassHere = y == hh + 1 && top != surface && !sea && !NearWall(x, z)
                ? (!old || OldGrassTop(x, z) ? SurfaceThingAt(x, z) : OldSandTop(x, z) ? SandThingAt(x, z) : BlockRegistry.Air)   // (sandstone rocks on open sand - 2026-11-29)
                : BlockRegistry.Air;
            if (!TreesEnabled) return grassHere != BlockRegistry.Air ? grassHere : b;

            int s = Spacing;
            for (int gx = FloorDiv(x - Reach, s); gx <= FloorDiv(x + Reach, s); gx++)
            for (int gz = FloorDiv(z - Reach, s); gz <= FloorDiv(z + Reach, s); gz++)
            {
                if (!TreeInCell(gx, gz, out var t)) continue;
                ushort tb = TreeBlockAt(t, x, y, z);
                if (tb != BlockRegistry.Air) return tb;
            }
            return grassHere;
        }

        /// <summary>Fills a chunk's block array: terrain first, then any trees reaching into it.</summary>
        public void Fill(Chunk chunk, ushort top, ushort surface, ushort fill, int worldFloorY)
        {
            Vector3Int o = chunk.Origin;
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                if (InWall(o.x + x, o.z + z))
                {
                    int wh = HeightAt(o.x + x, o.z + z);
                    int wallTop = WallTopAt(o.x + x, o.z + z);
                    for (int y = 0; y < Chunk.Size; y++)
                    {
                        int wy = o.y + y;
                        chunk.data[Chunk.Index(x, y, z)] = wy < worldFloorY ? fill
                            : wy > wallTop ? BlockRegistry.Air
                            : WallBlock(o.x + x, wy, o.z + z, wh, top, surface, fill);
                    }
                    continue;
                }
                int h = HeightAt(o.x + x, o.z + z);
                bool sea = UnderSea(h);
                ushort topHere = sea ? surface : top;   // (under the sea: no grass, bare earth)
                byte[] oldCol = worldType == WorldType.Old ? OldColumnCopy(o.x + x, o.z + z) : null;   // (the old land's column)
                bool cliff = boundaryWall && cliffDepth > 0 && WallRing(o.x + x, o.z + z) >= wallDistance - cliffDepth;
                ushort grassId = top != surface && !sea && h + 1 >= o.y && h + 1 < o.y + Chunk.Size && !NearWall(o.x + x, o.z + z)
                             ? (oldCol == null || OldGrassTop(o.x + x, o.z + z) ? SurfaceThingAt(o.x + x, o.z + z)
                                : OldSandTop(o.x + x, o.z + z) ? SandThingAt(o.x + x, o.z + z) : BlockRegistry.Air)   // (sandstone rocks on open sand - 2026-11-29)
                             : BlockRegistry.Air;
                int grassY = grassId != BlockRegistry.Air ? h + 1 : int.MinValue;
                for (int y = 0; y < Chunk.Size; y++)
                {
                    int wy = o.y + y;
                    chunk.data[Chunk.Index(x, y, z)] = wy < worldFloorY ? fill
                        : cliff && CliffRock(o.x + x, wy, o.z + z) ? fill
                        : wy == grassY ? grassId
                        : ScrapOreIn(ClayIn(oldCol != null ? OldBlockIn(oldCol, wy, top, surface, fill) : BlockAt(wy, h, topHere, surface, fill), o.x + x, wy, o.z + z, h, sea, surface, fill), o.x + x, wy, o.z + z, h, surface, fill);   // (clay here and there, 2026-10-27; iron scrap ore, 2026-11-08 21:04)
                }
            }

            CarveRavines(chunk, fill);   // (ravines, 2026-10-27: before the tunnels, the bulbs, the sea and the trees)
            CarveCaves(chunk);           // (Beta 1.7.3's caves, 2026-10-27)
            CarveGreatShafts(chunk, fill);   // (great shafts, 2026-10-27: their paths and ribs put in after the caves)
            if (tunnels) CarveTunnels(chunk, fill);

            // rope grass bulbs buried in this chunk - after the tunnels now, so every meadow always has its one bulb under it
            // (2026-10-26, user: "rope grass should always have 1 bulb under their group"; a tunnel used to be able to cut it away)
            if (RopeBulbsOn)
            {
                int bs = BulbSpacing;   // (not s: Fill's tree part below has its own)
                for (int gx = FloorDiv(o.x, bs); gx <= FloorDiv(o.x + Chunk.Size - 1, bs); gx++)
                for (int gz = FloorDiv(o.z, bs); gz <= FloorDiv(o.z + Chunk.Size - 1, bs); gz++)
                {
                    if (!RopeBulbInCell(gx, gz, out var bulb)) continue;
                    int lx = bulb.x - o.x, ly = bulb.y - o.y, lz = bulb.z - o.z;
                    if ((uint)lx >= Chunk.Size || (uint)ly >= Chunk.Size || (uint)lz >= Chunk.Size) continue;
                    if (bulb.y < worldFloorY) continue;
                    chunk.data[Chunk.Index(lx, ly, lz)] = ropeBulbId;
                }
            }

            // a water world's sea (and the old land's): every open cell over sunken ground, up to the sea's top
            // (after the tunnels, so none of them leaves a hole of air in it)
            if (HasSea && o.y <= SeaLevel)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    int wx = o.x + x, wz = o.z + z;
                    if (InWall(wx, wz)) continue;
                    int h = HeightAt(wx, wz);
                    if (!UnderSea(h)) continue;
                    int y0 = Mathf.Max(h + 1, o.y), y1 = Mathf.Min(SeaLevel, o.y + Chunk.Size - 1);
                    for (int wy = y0; wy <= y1; wy++)
                    {
                        int i = Chunk.Index(x, wy - o.y, z);
                        if (chunk.data[i] == BlockRegistry.Air) chunk.data[i] = waterId;
                    }
                }

            // The Hollow, at the bottom of the world: a bumpy unbreakable floor with spikes rising
            // out of it, and an open cavern above it up to an uneven ceiling.
            // (and since 2026-11-12 its bottom third a sea of lava under a crust of obsidian, round the columns - HollowSeaTop)
            int seaTop = HollowSeaTop, crustTop = HollowCrustTop;
            if (floorId != BlockRegistry.Air && o.y <= HollowTopY && o.y + Chunk.Size > worldBottomY)
                for (int z = 0; z < Chunk.Size; z++)
                for (int x = 0; x < Chunk.Size; x++)
                {
                    int wx = o.x + x, wz = o.z + z;
                    bool open = hollow && !OutsideWorld(wx, wz);
                    int floorTop = FloorTopAt(wx, wz);
                    int lavaTop = open ? LavaTopAt(wx, wz, floorTop) : int.MinValue;
                    int y0 = Mathf.Max(worldBottomY, o.y), y1 = Mathf.Min(HollowTopY, o.y + Chunk.Size - 1);
                    int ceiling = open ? CeilingAt(wx, wz) : int.MinValue;
                    if (open && ceiling <= HollowTopY)
                    {
                        // (a cut through the roof over this column? then open the roof under it too: no floating scraps -
                        //  in this chunk the cuts are already made (nothing else leaves air this deep); above it, ask them)
                        int ground = int.MinValue;
                        for (int wy = ceiling; wy <= HollowTopY; wy++)
                        {
                            bool cut;
                            if (wy >= o.y && wy < o.y + Chunk.Size) cut = chunk.data[Chunk.Index(x, wy - o.y, z)] == BlockRegistry.Air;
                            else
                            {
                                if (ground == int.MinValue) ground = HeightAt(wx, wz);
                                cut = RoofCutAt(wx, wy, wz, ground);
                            }
                            if (cut) { ceiling = wy; break; }
                        }
                    }
                    if (open) FindBoulders(wx, wz);
                    for (int wy = y0; wy <= y1; wy++)
                    {
                        if (wy <= floorTop) chunk.data[Chunk.Index(x, wy - o.y, z)] = floorId;
                        else if (wy <= lavaTop) chunk.data[Chunk.Index(x, wy - o.y, z)] = lavaId;
                        else if (wy < ceiling && !InBoulder(wx, wy, wz))
                            chunk.data[Chunk.Index(x, wy - o.y, z)] = wy <= seaTop ? lavaId : wy <= crustTop ? hollowCrustId : BlockRegistry.Air;
                    }
                }

            FillStrata(chunk, fill);   // (the deep stone layers - Old Stone, then Scorched Stone - 2026-10-30, WorldGeneratorStrata.cs)
            ScatterCaveScrap(chunk);   // (scrap metal on the cave floors, 2026-10-28)
            ScatterDeepRocks(chunk);   // (rocks of the deep stones on their cave floors, 2026-10-31)
            ScatterSpikes(chunk, fill);   // (stalactites and stalagmites, 2026-11-07 - WorldGeneratorSpikes.cs)
            ScatterWebs(chunk);   // (webs in the caves' corners, 2026-11-07 - WorldGeneratorWebs.cs)

            if (!TreesEnabled) return;
            int s = Spacing;
            for (int gx = FloorDiv(o.x - Reach, s); gx <= FloorDiv(o.x + Chunk.Size - 1 + Reach, s); gx++)
            for (int gz = FloorDiv(o.z - Reach, s); gz <= FloorDiv(o.z + Chunk.Size - 1 + Reach, s); gz++)
            {
                if (!TreeInCell(gx, gz, out var t)) continue;
                int yTop = t.baseY + t.trunk;   // leaf tip sits one above the top log
                if (yTop < o.y || t.baseY >= o.y + Chunk.Size) continue; // tree isn't in this chunk's height range

                for (int wx = t.x - Reach; wx <= t.x + Reach; wx++)
                for (int wz = t.z - Reach; wz <= t.z + Reach; wz++)
                for (int wy = t.baseY; wy <= yTop; wy++)
                {
                    int lx = wx - o.x, ly = wy - o.y, lz = wz - o.z;
                    if ((uint)lx >= Chunk.Size || (uint)ly >= Chunk.Size || (uint)lz >= Chunk.Size) continue;
                    ushort tb = TreeBlockAt(t, wx, wy, wz);
                    if (tb == BlockRegistry.Air) continue;
                    int i = Chunk.Index(lx, ly, lz);
                    ushort cur = chunk.data[i];
                    if (cur == BlockRegistry.Air || IsStandingGrass(cur)
                        || (IsLog(tb) && IsLeaves(cur))) chunk.data[i] = tb;
                }
            }
        }

        // ------------------------------------------------------------ trees

        const int Reach = 3; // how far a pine's widest ring of leaves reaches from its trunk

        bool TreesEnabled => logId != BlockRegistry.Air && treeChance > 0f;
        bool IsLog(ushort id) => id != BlockRegistry.Air && (id == logId || id == birchLogId);
        bool IsLeaves(ushort id) => id != BlockRegistry.Air && (id == leavesId || id == birchLeavesId);
        int Spacing => Mathf.Max(treeSpacing, 2 * Reach + 2);

        struct Tree
        {
            public int x, z, baseY, trunk, bare;
            public uint shape; // random bits for trimming the leaf rings
            public bool birch; // a birch pine: pale log, grey needles, a little taller and slimmer
        }

        bool TreeInCell(int gx, int gz, out Tree t)
        {
            t = default;
            uint h1 = Hash(gx, gz, seed);
            if ((h1 & 0xFFFF) / 65535f >= treeChance) return false;
            uint h2 = Hash(gx, gz, seed + 7919);

            int s = Spacing;
            int room = s - 2 * Reach;                  // keep the crown inside its own square
            t.x = gx * s + Reach + (int)((h1 >> 16) % (uint)room);
            t.z = gz * s + Reach + (int)((h2 & 0xFFFF) % (uint)room);
            if (NearWall(t.x, t.z)) return false;
            // the plains: only a lone tree here and there (thinning out over a plain's edge)
            float plain = PlainsAt(t.x, t.z);
            if (plain > 0f && (Hash(gx, gz, seed + 5381) % 1000) / 1000f < plain * (1f - plainsTreeChance)) return false;
            t.baseY = HeightAt(t.x, t.z) + 1;
            if (UnderSea(t.baseY - 1)) return false;   // (nothing grows under the sea)
            if (RavinesOn && RavineAt(t.x, t.baseY - 1, t.z, t.baseY - 1)) return false;   // (nor over a ravine, its ground cut away)
            if (CavesOn && CaveAt(t.x, t.baseY - 1, t.z)) return false;   // (nor over a cave's mouth)
            if (GreatShaftsOn && GreatShaftAt(t.x, t.baseY - 1, t.z) != 0) return false;   // (nor in a great shaft's pit)
            if (worldType == WorldType.Old && !OldGrassTop(t.x, t.z)) return false;   // (nor on the old land's sand, gravel or bare stone)
            int lo = Mathf.Max(4, Mathf.Min(trunkHeight.x, trunkHeight.y));
            int hi = Mathf.Max(lo, Mathf.Max(trunkHeight.x, trunkHeight.y));
            t.trunk = lo + (int)((h2 >> 16) % (uint)(hi - lo + 1));
            t.bare = 2 + (int)((h2 >> 28) % 2);         // logs below the lowest leaves
            t.shape = Hash(gx, gz, seed + 104729);
            t.birch = BirchAt(t.x, t.z, Hash(gx, gz, seed + 15485));
            if (t.birch)
            {
                t.trunk += birchExtraHeight;            // taller,
                t.bare += 1;                            // with more bare trunk under the needles
            }
            return true;
        }

        // Ring widths from the tip downwards: they step out, pull in a little, and step out
        // again, like the tiers of a pine. Past the end of the list it keeps alternating 3, 2.
        static readonly int[] RingRadius = { 0, 1, 1, 2, 1, 2, 3, 2, 3 };

        ushort TreeBlockAt(in Tree t, int x, int y, int z)
        {
            int dx = x - t.x, dz = z - t.z;
            int topLog = t.baseY + t.trunk - 1;

            ushort log = t.birch ? birchLogId : logId;
            ushort leaves = t.birch && birchLeavesId != BlockRegistry.Air ? birchLeavesId : leavesId;
            if (dx == 0 && dz == 0 && y >= t.baseY && y <= topLog) return log; // trunk
            if (leaves == BlockRegistry.Air) return BlockRegistry.Air;

            int depth = topLog + 1 - y;                 // 0 = the single leaf on the very top
            if (depth < 0 || y < t.baseY + t.bare) return BlockRegistry.Air;

            int r = depth < RingRadius.Length ? RingRadius[depth] : (depth % 2 == 0 ? 3 : 2);
            if (t.birch) r = Mathf.Min(r, 2);           // a birch pine's crown is slimmer
            int ax = Mathf.Abs(dx), az = Mathf.Abs(dz);
            if (Mathf.Max(ax, az) > r) return BlockRegistry.Air;
            // rounded rings: a plus at radius 1, clipped squares beyond
            if (r <= 1 ? ax + az > r : ax + az > r + 1) return BlockRegistry.Air;
            // ragged outer edge
            if (r >= 2 && ax + az >= r && EdgeGone(t, x, y, z)) return BlockRegistry.Air;
            return leaves;
        }

        /// <summary>
        /// A tree grown from a seed (2026-10-30, user: "Lets add tree seeds"): the blocks of a pine (or a birch pine) standing on the ground
        /// under (x, y, z) - its trunk from y up - shaped as the world's own trees are (TreeBlockAt), its height and trimming from seed. Each
        /// cell and its block go into the list (logs and leaves; nothing for air).
        /// </summary>
        public void GrownTree(int x, int y, int z, bool birch, uint seedBits, List<KeyValuePair<Vector3Int, ushort>> into)
        {
            if (logId == BlockRegistry.Air) return;
            var t = new Tree { x = x, z = z, baseY = y, birch = birch && birchLogId != BlockRegistry.Air };
            int lo = Mathf.Max(4, Mathf.Min(trunkHeight.x, trunkHeight.y)), hi = Mathf.Max(lo, Mathf.Max(trunkHeight.x, trunkHeight.y));
            uint h = Hash(x, z, (int)(seedBits ^ 0x5bd1e995u));
            t.trunk = lo + (int)(h % (uint)(hi - lo + 1));
            t.bare = 2 + (int)((h >> 20) % 2);
            t.shape = Hash(x * 7 + y, z * 13 - y, (int)seedBits);
            if (t.birch) { t.trunk += birchExtraHeight; t.bare += 1; }
            int top = t.baseY + t.trunk;
            for (int yy = t.baseY; yy <= top; yy++)
                for (int dx = -Reach; dx <= Reach; dx++)
                    for (int dz = -Reach; dz <= Reach; dz++)
                    {
                        ushort b = TreeBlockAt(t, x + dx, yy, z + dz);
                        if (b != BlockRegistry.Air) into.Add(new KeyValuePair<Vector3Int, ushort>(new Vector3Int(x + dx, yy, z + dz), b));
                    }
        }

        bool EdgeGone(in Tree t, int x, int y, int z)
        {
            uint h = Hash(x * 31 + y, z * 17 - y, (int)t.shape);
            return (h & 3) == 0; // about a quarter of the outermost leaves are missing
        }

        // ------------------------------------------------------------ tunnels
        // Chains of straight tunnels, two blocks wide. Each link starts exactly where the last one
        // ended and turns or carries on; level links are two blocks tall, staircases climb or drop
        // one block per block (with three blocks of headroom) to another level. Levels are a set
        // of heights tunnelLevelStep apart, shared by every chain, so chains that meet join up.
        // They stay hidden: under the ground at least 3 blocks down, and inside the wall at least
        // 2 blocks in from its face. The one exception is the entrance: a single tunnel breaking
        // out of the wall at ground level, running straight in, which starts a chain of its own.

        struct Tunnel
        {
            public bool alongX;
            public int x0, y0, z0, length; // covers x0.. (or z0..) for length blocks, 2 wide
            public bool entrance;
            public int drop;   // staircase: how far it drops from its top end (0 = level)
            public int dir;    // staircase: +1 = top end at the low-coordinate end, -1 = at the high end
            public bool narrow; // a crawlway: 1 wide and 1 tall (level only)
        }

        // A spiral staircase: a 5x5 shaft, 1-wide steps winding up its sides, one block up per block.
        // Laid out in its own frame: u across, v away from the tunnel that comes in; world =
        // origin + u * U + v * V. The way in is the middle of the v = 0 side, at the bottom (or top).
        struct Shaft
        {
            public int ox, oz, ux, uz, vx, vz;
            public int yIn, rise;      // floor height where you come in; + climbs, - drops (a multiple of 4)
            public int yLow, yHigh;    // the hole runs from yLow to yHigh (beyond the steps)
        }

        // One square's chain: its links, and a box around them for quick rejection.
        sealed class Chain
        {
            public Tunnel[] links;
            public Shaft[] shafts;
            public int minX, minY, minZ, maxX, maxY, maxZ;
        }

        const int StairFlat = 2; // level landing at each end of a staircase

        [NonSerialized] System.Collections.Concurrent.ConcurrentDictionary<long, Chain> chainCache;   // (read without the lock: 22:49, see CellChain)
        [NonSerialized] int chainCacheCount;
        [NonSerialized] int chainCacheSeed = int.MinValue;
        [NonSerialized] List<Tunnel> chainScratch;
        [NonSerialized] Tunnel[] entranceTunnels;
        [NonSerialized] Chain[] entranceChains;
        [NonSerialized] int entranceForSeed = int.MinValue, entranceForCount = -1;

        int ChainReach => Mathf.RoundToInt(chainCellSize * 0.75f) + 4; // chains stay this close to where they start

        // Tunnel mazes are worked out once and shared by every chunk they pass through. Chunks are
        // generated on several threads at once, so the cache (and the scratch lists the mazes are
        // built with) is only touched while holding this lock.
        static readonly object chainLock = new object();

        // ---- depth bands (2026-10-27 19:57, user: "also make tunnel caves go all the way down"): the mazes used to stay within
        // tunnelMaxDepth of the ground. Now each square may hold a maze in every band of tunnelMaxDepth blocks from the
        // ground down to the Hollow's ceiling (band 0 the one there always was), each rolled on its own - so the
        // built tunnels run all the way down, and the deepest come out just over the Hollow.
        int TunnelBandDepth => Mathf.Max(tunnelMaxDepth, 16);
        int TunnelBands => worldBottomY == int.MinValue ? 1 : Mathf.Max(1, Mathf.CeilToInt((Mathf.RoundToInt(baseHeight) - (HollowTopY + 3)) / (float)TunnelBandDepth));
        int TunnelBandOf(int y) => Mathf.Clamp(FloorDiv(Mathf.RoundToInt(baseHeight) - y, TunnelBandDepth), 0, TunnelBands - 1);
        const int TunnelBandReach = 120;   // (how far up or down a maze can wander from its band, with its stairs and shafts; 64 before stacked shafts)

        // The bands whose mazes might reach heights y0..y1.
        void TunnelBandsFor(int y0, int y1, out int b0, out int b1)
        {
            b0 = TunnelBandOf(y1 + TunnelBandReach); b1 = TunnelBandOf(y0 - TunnelBandReach);
        }

        Chain CellChain(int cx, int cz, int band)
        {
            // (2026-10-27 22:49, user: "when flying down to see the hollow i notice major frame drops": a maze already worked
            //  out is read without taking the lock - the game's own lookups (the player's, outside loaded chunks) used to wait
            //  here while a worker thread built some other maze, which now takes longer: great shafts, giga mazes, boulders)
            var cache = chainCache;
            if (cache != null && chainCacheSeed == seed)
            {
                long key = ((long)cx << 40) ^ ((long)(band & 0xFFFF) << 24) ^ (uint)(cz & 0xFFFFFF);
                if (cache.TryGetValue(key, out var got)) return got;
            }
            lock (chainLock) return CellChainLocked(cx, cz, band);
        }

        Chain CellChainLocked(int cx, int cz, int band)
        {
            if (chainCache == null) { chainCache = new System.Collections.Concurrent.ConcurrentDictionary<long, Chain>(); chainScratch = new List<Tunnel>(); }
            if (chainCacheSeed != seed || chainCacheCount > 100000) { chainCache.Clear(); chainCacheCount = 0; chainCacheSeed = seed; }
            long key = ((long)cx << 40) ^ ((long)(band & 0xFFFF) << 24) ^ (uint)(cz & 0xFFFFFF);
            if (chainCache.TryGetValue(key, out var c)) return c;
            c = null;
            int salt = band * 7919;   // (band 0: the same maze as before)
            uint h = Hash(cx, cz, seed + 401 + salt);
            int size0 = Mathf.Max(chainCellSize, 16);
            int bTop = band == 0 ? int.MaxValue / 2 : Mathf.RoundToInt(baseHeight) - TunnelBandDepth * band;
            int bBottom = Mathf.RoundToInt(baseHeight) - TunnelBandDepth * (band + 1);
            if (TunnelBands <= 1) bBottom = int.MinValue / 2;
            if (ShaftDoorFor(cx * size0, cz * size0, size0, bBottom, bTop, Hash(cx * 5 - 9, cz * 3 + 2, seed + 407 + salt),
                             out int dax, out int dy, out int daz, out int ddir))
            {
                // near a great shaft: always a maze, starting from a doorway onto one of its floors (WorldGeneratorShafts.cs, giga mazes)
                c = BuildChain(dax, dy, daz, ddir, Hash(cx * 7 + 1, cz * 13 - 5, seed + 404 + salt), dax, daz, false);
            }
            else if ((h % 1000) < (uint)Mathf.RoundToInt(chainChance * 1000f))
            {
                int size = size0;
                int sx = cx * size + 8 + (int)((h >> 10) % (uint)(size - 16));
                int sz = cz * size + 8 + (int)((h >> 20) % (uint)(size - 16));
                int y = PickLevel(sx, sz, Hash(cz, cx, seed + 403 + salt), band);
                if (y != int.MinValue) c = BuildChain(sx, y, sz, -1, Hash(cx * 7 + 1, cz * 13 - 5, seed + 404 + salt), sx, sz, false);
            }
            chainCache[key] = c; chainCacheCount++;
            return c;
        }

        // Highest level a tunnel here may sit at (under the ground, or inside the wall).
        int TopLevelAllowed(int x, int z)
        {
            int top = boundaryWall && WallRing(x, z) >= wallDistance ? WallTopY - 3 : HeightAt(x, z) - 4;
            return top - 1; // the tunnel's floor (it's 2 tall)
        }


        // A random level that's allowed at this spot.
        int PickLevel(int x, int z, uint h, int band)
        {
            int step = Mathf.Max(tunnelLevelStep, 2), baseY = EntranceY();
            int bandTop = Mathf.RoundToInt(baseHeight) - TunnelBandDepth * band, bandBottom = bandTop - TunnelBandDepth;
            int kLo = Mathf.CeilToInt((Mathf.Max(HollowTopY + 3, bandBottom) - baseY) / (float)step);
            int kHi = Mathf.FloorToInt((Mathf.Min(TopLevelAllowed(x, z), band == 0 ? int.MaxValue : bandTop - 1) - baseY) / (float)step);
            if (kHi < kLo) return int.MinValue;
            return baseY + (kLo + (int)(h % (uint)(kHi - kLo + 1))) * step;
        }

        static Tunnel Link(int ax, int y, int az, int dx, int dz, int run)
        {
            // from anchor (the 2x2 corner at ax, az) to anchor + run along (dx, dz), both corners included
            bool alongX = dx != 0;
            int a = alongX ? ax : az, d = alongX ? dx : dz;
            int lo = d > 0 ? a : a - run;
            return alongX
                ? new Tunnel { alongX = true, x0 = lo, y0 = y, z0 = az, length = run + 2 }
                : new Tunnel { alongX = false, x0 = ax, y0 = y, z0 = lo, length = run + 2 };
        }

        // Is this spot somewhere a tunnel at floor height y may be dug (and stay hidden)?
        bool LinkSpotOk(int x, int y, int z, bool entranceChain)
        {
            var probe = new Tunnel();
            for (int w = 0; w < 2; w++)
                if (!TunnelMayDig(probe, x + w, y, z + w) || !TunnelMayDig(probe, x + w, y + 1, z + w)) return false;
            return true;
        }

        // A place a new passage can start from: the end of one, or partway along one (a branch).
        struct MazeNode { public int x, y, z, prev, forced; public bool side; }
        [NonSerialized] List<MazeNode> nodeScratch;

        // Grows a maze: each new passage starts from the end of the newest one (carrying on) or
        // branches off somewhere already dug, the end of an older passage or partway along one,
        // so it splits, dead-ends and loops back like a maze instead of one long line.
        Chain BuildChain(int startX, int startY, int startZ, int firstDir, uint h, int homeX, int homeZ, bool fromEntrance)
        {
            var links = chainScratch; links.Clear();
            int reach = fromEntrance ? 140 : ChainReach;
            int nLo = Mathf.Max(1, Mathf.Min(mazePassages.x, mazePassages.y)), nHi = Mathf.Max(mazePassages.x, mazePassages.y);
            int n = nLo + (int)(h % (uint)(nHi - nLo + 1));
            int sLo = Mathf.Clamp(Mathf.Min(chainStairs.x, chainStairs.y), 0, n), sHi = Mathf.Clamp(Mathf.Max(chainStairs.x, chainStairs.y), 0, n);
            int stairs = sLo + (int)((h >> 8) % (uint)(sHi - sLo + 1));
            // which passages are staircases: spread through the maze (never the very first)
            var isStair = new bool[n];
            for (int k = 0, guard = 0; k < stairs && guard < 200; guard++)
            {
                int i = 1 + (int)(Hash(k + guard * 31, (int)h, seed + 405) % (uint)Mathf.Max(1, n - 1));
                if (i < n && !isStair[i]) { isStair[i] = true; k++; }
            }
            int step = Mathf.Max(tunnelLevelStep, 2);
            int lLo = Mathf.Max(3, Mathf.Min(linkLength.x, linkLength.y)), lHi = Mathf.Max(linkLength.x, linkLength.y);
            int[] dxs = { 1, 0, -1, 0 }, dzs = { 0, 1, 0, -1 };
            if (shaftScratch == null) shaftScratch = new List<Shaft>();
            var shafts = shaftScratch; shafts.Clear();
            if (nodeScratch == null) nodeScratch = new List<MazeNode>();
            var nodes = nodeScratch; nodes.Clear();
            nodes.Add(new MazeNode { x = startX, y = startY, z = startZ, prev = firstDir, forced = firstDir });
            int newest = 0;

            for (int i = 0, tries = 0; i < n && tries < n * 3; tries++)
            {
                uint hi = Hash(tries * 977 + (int)(h & 0xFFFF), (int)(h >> 16), seed + 406);
                bool stair = isStair[i];
                // where this passage starts: usually carrying on from the newest end, often a branch
                int from = newest;
                if (tries > 0 && ((hi >> 26) % 100u) >= 45u) from = (int)((hi >> 12) % (uint)nodes.Count);
                var node = nodes[from];
                int ax = node.x, y = node.y, az = node.z, prev = node.prev, forced = node.forced;

                // some staircases are spiral shafts instead
                if (stair && !node.side && step % 4 == 0 && ((hi >> 24) % 1000u) < (uint)Mathf.RoundToInt(spiralShaftChance * 1000f)
                    && TrySpiral(ref ax, ref y, ref az, ref prev, ref forced, hi, homeX, homeZ, reach, step, shafts))
                {
                    nodes.Add(new MazeNode { x = ax, y = y, z = az, prev = prev, forced = forced });
                    newest = nodes.Count - 1;
                    i++;
                    continue;
                }
                int levels = 1 + (int)((hi >> 3) % 2u);
                int run = stair ? levels * step + StairFlat : lLo + (int)((hi >> 6) % (uint)(lHi - lLo + 1));
                // try directions: carry on or turn (never straight back; a branch from partway
                // along a passage goes off to the side), first one that stays hidden
                bool placed = false;
                for (int attempt = 0; attempt < 4 && !placed; attempt++)
                {
                    int d = attempt == 0 && forced >= 0 ? forced : (int)((hi + (uint)attempt * 1013904223u) % 4u);
                    if (prev >= 0 && d == (prev + 2) % 4) continue;
                    if (node.side && d == prev) continue;
                    int ex = ax + dxs[d] * run, ez = az + dzs[d] * run;
                    if (Mathf.Abs(ex - homeX) > reach || Mathf.Abs(ez - homeZ) > reach) continue;
                    int ny = y;
                    if (stair)
                    {
                        // climb if there's room above, otherwise go down; never into the Hollow
                        bool up = ((hi >> 9) & 1) == 0;
                        int upY = y + levels * step, downY = y - levels * step;
                        bool upOk = upY <= TopLevelAllowed(ex, ez) && LinkSpotOk(ex, upY, ez, fromEntrance);
                        bool downOk = downY > HollowTopY + 2 && LinkSpotOk(ex, downY, ez, fromEntrance);
                        if (up && !upOk) up = false;
                        if (!up && !downOk) { if (upOk) up = true; else continue; }
                        ny = up ? upY : downY;
                    }
                    else if (!LinkSpotOk(ex, y, ez, fromEntrance)) continue;
                    // the middle must be diggable too
                    if (!LinkSpotOk(ax + dxs[d] * run / 2, Mathf.Max(y, ny), az + dzs[d] * run / 2, fromEntrance)) continue;

                    var t = Link(ax, Mathf.Max(y, ny), az, dxs[d], dzs[d], run);
                    {   // (meets a great shaft only standing on one of its floors: WorldGeneratorShafts.cs, 21:46)
                        TunnelBox(t, out int bx1, out int by0, out int by1, out int bz1);
                        if (!MazeMeetsShaftOk(t.x0, by0, t.z0, bx1, by1, bz1, !stair)) continue;
                    }
                    if (stair)
                    {
                        t.drop = Mathf.Abs(ny - y);
                        bool topAtStart = ny < y;                     // going down: the top is where we start
                        bool startIsLow = dxs[d] + dzs[d] > 0;        // start sits at the low-coordinate end
                        t.dir = topAtStart == startIsLow ? 1 : -1;
                    }
                    links.Add(t);
                    // a branching point partway along a level passage, for a side passage later
                    if (!stair && run >= 8)
                    {
                        int part = 3 + (int)((hi >> 18) % (uint)(run - 5));
                        nodes.Add(new MazeNode { x = ax + dxs[d] * part, y = y, z = az + dzs[d] * part, prev = d, forced = -1, side = true });
                    }
                    nodes.Add(new MazeNode { x = ex, y = ny, z = ez, prev = d, forced = -1 });
                    newest = nodes.Count - 1;
                    placed = true;
                }
                if (placed) i++;
            }
            // crawlways: a few straight 1x1 passages through the maze, from one of its passage ends or branch points,
            // running straight on through the rock and across whatever passages they meet (at floor level: crawl)
            if (links.Count > 0 && crawlways.y > 0)
            {
                int cLo = Mathf.Max(0, Mathf.Min(crawlways.x, crawlways.y)), cHi = Mathf.Max(crawlways.x, crawlways.y);
                uint hc = Hash((int)(h & 0xFFFF) + 77, (int)(h >> 16), seed + 409);
                int count = cLo + (int)(hc % (uint)(cHi - cLo + 1));
                int kLo = Mathf.Max(4, Mathf.Min(crawlwayLength.x, crawlwayLength.y)), kHi = Mathf.Max(crawlwayLength.x, crawlwayLength.y);
                for (int k = 0, guard = 0; k < count && guard < count * 6; guard++)
                {
                    uint hk = Hash(guard * 131 + (int)(hc & 0xFFFF), (int)(hc >> 16) + k, seed + 410);
                    var nd = nodes[(int)(hk % (uint)nodes.Count)];
                    int d = (int)((hk >> 8) % 4u);
                    int len = kLo + (int)((hk >> 12) % (uint)(kHi - kLo + 1));
                    int sx = nd.x + (int)((hk >> 24) & 1), sz = nd.z + (int)((hk >> 25) & 1);   // (one of the 2x2's cells)
                    int ex = sx + dxs[d] * len, ez = sz + dzs[d] * len;
                    if (Mathf.Abs(ex - homeX) > reach || Mathf.Abs(ez - homeZ) > reach) continue;
                    var probe = new Tunnel();
                    bool ok = true;
                    for (int a = 0; a <= len && ok; a += 3)
                        if (!TunnelMayDig(probe, sx + dxs[d] * a, nd.y, sz + dzs[d] * a)) ok = false;
                    if (!ok || !TunnelMayDig(probe, ex, nd.y, ez)) continue;
                    bool alongX = dxs[d] != 0;
                    int lo = (alongX ? (dxs[d] > 0 ? sx : ex) : (dzs[d] > 0 ? sz : ez));
                    if (!MazeMeetsShaftOk(alongX ? lo : sx, nd.y, alongX ? sz : lo, alongX ? lo + len : sx, nd.y, alongX ? sz : lo + len, true)) continue;
                    links.Add(alongX ? new Tunnel { alongX = true, x0 = lo, y0 = nd.y, z0 = sz, length = len + 1, narrow = true }
                                     : new Tunnel { alongX = false, x0 = sx, y0 = nd.y, z0 = lo, length = len + 1, narrow = true });
                    k++;
                }
            }
            if (links.Count == 0) return null;
            var c = new Chain { links = links.ToArray(), shafts = shafts.ToArray(), minX = int.MaxValue, minY = int.MaxValue, minZ = int.MaxValue, maxX = int.MinValue, maxY = int.MinValue, maxZ = int.MinValue };
            foreach (var t in c.links)
            {
                TunnelBox(t, out int x1, out int ty0, out int ty1, out int z1);
                c.minX = Mathf.Min(c.minX, t.x0); c.maxX = Mathf.Max(c.maxX, x1);
                c.minZ = Mathf.Min(c.minZ, t.z0); c.maxZ = Mathf.Max(c.maxZ, z1);
                c.minY = Mathf.Min(c.minY, ty0); c.maxY = Mathf.Max(c.maxY, ty1);
            }
            foreach (var sh in c.shafts)
            {
                ShaftBox(sh, out int x0, out int z0, out int x1, out int z1);
                c.minX = Mathf.Min(c.minX, x0); c.maxX = Mathf.Max(c.maxX, x1);
                c.minZ = Mathf.Min(c.minZ, z0); c.maxZ = Mathf.Max(c.maxZ, z1);
                c.minY = Mathf.Min(c.minY, sh.yLow); c.maxY = Mathf.Max(c.maxY, sh.yHigh);
            }
            return c;
        }

        [NonSerialized] List<Shaft> shaftScratch;

        static readonly int[] DirX = { 1, 0, -1, 0 }, DirZ = { 0, 1, 0, -1 };

        // The 16 cells round the inside edge of the 5x5 shaft, in walking order (local u, v).
        static readonly int[] RingU = { 0, 1, 2, 3, 4, 4, 4, 4, 4, 3, 2, 1, 0, 0, 0, 0 };
        static readonly int[] RingV = { 0, 0, 0, 0, 0, 1, 2, 3, 4, 4, 4, 4, 4, 3, 2, 1 };

        static void ShaftCell(in Shaft s, int u, int v, out int x, out int z)
        {
            x = s.ox + u * s.ux + v * s.vx;
            z = s.oz + u * s.uz + v * s.vz;
        }

        static void ShaftBox(in Shaft s, out int x0, out int z0, out int x1, out int z1)
        {
            ShaftCell(s, 0, 0, out int ax, out int az);
            ShaftCell(s, 4, 4, out int bx, out int bz);
            x0 = Mathf.Min(ax, bx); x1 = Mathf.Max(ax, bx);
            z0 = Mathf.Min(az, bz); z1 = Mathf.Max(az, bz);
        }

        // 0 = not in this shaft, 1 = open air in it, 2 = one of its steps (stays solid).
        static int ShaftAt(in Shaft s, int x, int y, int z)
        {
            if (y < s.yLow || y > s.yHigh) return 0;
            // back into local (u, v): U and V are unit axis vectors at right angles
            int dx = x - s.ox, dz = z - s.oz;
            int u = dx * s.ux + dz * s.uz, v = dx * s.vx + dz * s.vz;
            if (u < 0 || u > 4 || v < 0 || v > 4) return 0;
            if (u > 0 && u < 4 && v > 0 && v < 4) return 1;       // the open middle
            int ring = RingIndex(u, v);
            // Solid blocks, each with its top at the height you walk on: the landing you come in
            // on (ring 1 and 2), one step per ring cell after it (several laps share a column,
            // one lap = 16 blocks apart), and the landing you leave from, beside the last step.
            int steps = Mathf.Abs(s.rise), sign = s.rise >= 0 ? 1 : -1;
            if ((ring == 1 || ring == 2) && y == s.yIn - 1) return 2;
            int fromIn = sign > 0 ? y + 1 - s.yIn : s.yIn - (y + 1);   // which step would have its top here
            if (fromIn >= 1 && fromIn <= steps && (2 + fromIn) % 16 == ring) return 2;
            if (ring == (3 + steps) % 16 && y == s.yIn + sign * steps - 1) return 2;
            return 1;
        }

        static int RingIndex(int u, int v)
        {
            if (v == 0) return u;            // 0..4
            if (u == 4) return 4 + v;        // 5..8
            if (v == 4) return 12 - u;       // 9..12
            return 16 - v;                   // u == 0: 13..15
        }

        // A spiral shaft from the end of the chain so far; moves the chain on to the tunnel that
        // leaves it at the other level. False if it doesn't fit (the chain uses a normal link).
        bool TrySpiral(ref int ax, ref int y, ref int az, ref int prev, ref int forced, uint hi,
                       int homeX, int homeZ, int reach, int step, List<Shaft> shafts)
        {
            int levels = 2 + (int)((hi >> 3) % 3u);                 // 8, 12 or 16 blocks with 4-block levels
            // stacked: one flight carrying straight on into another (and another) of the same size, one shaft 2-3 times
            // as tall, its steps winding on round the same walls (2026-10-27 20:27)
            uint hs = Hash((int)hi + 5, ax * 31 + az, seed + 411);
            int flights = 1;
            while (flights < 3 && ((hs >> (flights * 9)) % 1000u) < (uint)Mathf.RoundToInt(shaftStackChance * 1000f)) flights++;
            for (int fl = flights; fl >= 1; fl--)   // (a stack that doesn't fit is tried shorter)
            {
            int rise = levels * step * fl;
            uint hx = Hash((int)hi, ax ^ az, seed + 408);
            int oLo = Mathf.Min(shaftOverrun.x, shaftOverrun.y), oHi = Mathf.Max(shaftOverrun.x, shaftOverrun.y);
            int below = oLo + (int)(hx % (uint)(oHi - oLo + 1)), above = oLo + (int)((hx >> 8) % (uint)(oHi - oLo + 1));
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int d = attempt == 0 && forced >= 0 ? forced : (int)((hi + (uint)attempt * 2654435761u) % 4u);
                if (prev >= 0 && d == (prev + 2) % 4) continue;
                // the two cells straight ahead of the chain's end are the middle of the shaft's near side
                int vx = DirX[d], vz = DirZ[d], ux = -vz, uz = vx;
                int ex = d == 0 ? ax + 2 : d == 2 ? ax - 1 : ax;      // first of the pair ahead
                int ez = d == 1 ? az + 2 : d == 3 ? az - 1 : az;
                // the pair runs along +x or +z from (ex, ez); make U point along it
                int pux = d % 2 == 0 ? 0 : 1, puz = d % 2 == 0 ? 1 : 0;
                if (ux != pux || uz != puz) { ux = pux; uz = puz; }
                var sh = new Shaft { ox = ex - ux, oz = ez - uz, ux = ux, uz = uz, vx = vx, vz = vz, yIn = y };
                bool up = ((hi >> 11) & 1) == 0;
                for (int tryDir = 0; tryDir < 2; tryDir++, up = !up)
                {
                    sh.rise = up ? rise : -rise;
                    int yOut = y + sh.rise;
                    int lowFloor = Mathf.Min(y, yOut), highFloor = Mathf.Max(y, yOut);
                    sh.yLow = lowFloor - 1 - below;
                    sh.yHigh = highFloor + 2 + above;
                    if (lowFloor <= HollowTopY + 3) continue;
                    // the way out: the landing at the far end of the steps, and the tunnel leaving it
                    int outRing = (2 + Mathf.Abs(sh.rise) + 1) % 16;   // second cell of the leaving landing
                    int firstRing = (outRing + 15) % 16;
                    int side = firstRing / 4;
                    ShaftRing(sh, firstRing, out int wx, out int wz);
                    ShaftRing(sh, outRing, out int wx2, out int wz2);
                    // outward from that side
                    int nu = side == 1 ? 1 : side == 3 ? -1 : 0, nv = side == 0 ? -1 : side == 2 ? 1 : 0;
                    int nx = nu * ux + nv * vx, nz = nu * uz + nv * vz;
                    int nd = nx > 0 ? 0 : nz > 0 ? 1 : nx < 0 ? 2 : 3;
                    int px = Mathf.Min(wx, wx2) + nx, pz = Mathf.Min(wz, wz2) + nz;     // the next 2x2 starts just outside
                    if (nx < 0) px -= 1;
                    if (nz < 0) pz -= 1;
                    if (Mathf.Abs(px - homeX) > reach || Mathf.Abs(pz - homeZ) > reach) continue;
                    // trim the overruns until the whole hole stays hidden, keeping the steps themselves
                    if (!ShaftFits(ref sh, lowFloor, highFloor)) continue;
                    ShaftBox(sh, out int gbx0, out int gbz0, out int gbx1, out int gbz1);
                    if (!MazeMeetsShaftOk(gbx0, sh.yLow, gbz0, gbx1, sh.yHigh, gbz1, false)) continue;   // (never into a great shaft)
                    if (!LinkSpotOk(px, yOut, pz, false)) continue;
                    shafts.Add(sh);
                    ax = px; az = pz; y = yOut; prev = nd; forced = nd;
                    return true;
                }
            }
            }
            return false;
        }

        static void ShaftRing(in Shaft s, int ring, out int x, out int z) => ShaftCell(s, RingU[ring], RingV[ring], out x, out z);

        // Cuts the hole's overruns back until every corner of the shaft, top to bottom, may be dug.
        bool ShaftFits(ref Shaft shaft, int lowFloor, int highFloor)
        {
            var sh = shaft; // (a local copy: ref parameters can't be used inside Clear)
            var probe = new Tunnel();
            bool Clear(int y)
            {
                for (int c = 0; c < 4; c++)
                {
                    ShaftCell(sh, c % 2 == 0 ? 0 : 4, c < 2 ? 0 : 4, out int x, out int z);
                    if (!TunnelMayDig(probe, x, y, z)) return false;
                }
                return true;
            }
            for (int yy = lowFloor - 1; yy <= highFloor + 2; yy++) if (!Clear(yy)) return false;
            while (sh.yHigh > highFloor + 2 && !Clear(sh.yHigh)) sh.yHigh--;
            while (sh.yLow < lowFloor - 1 && !Clear(sh.yLow)) sh.yLow++;
            for (int yy = sh.yLow; yy <= sh.yHigh; yy++) if (!Clear(yy)) return false;
            shaft = sh;
            return true;
        }

        /// <summary>
        /// The tunnel mouth in the wall nearest a point (for the title screen, whose cave comes out
        /// of it). outsideCell: the tunnel's outermost cell, on the land just in front of the
        /// cliff (floor height, one of its two cells across); inward: the way it runs into the wall;
        /// across: the way to its other cell across. False if there's no wall.
        /// </summary>
        public bool NearestEntrance(Vector3 to, out Vector3Int outsideCell, out Vector3Int inward, out Vector3Int across)
        {
            outsideCell = inward = across = Vector3Int.zero;
            BuildEntrance();
            if (entranceTunnels == null || entranceTunnels.Length == 0) return false;
            float best = float.MaxValue;
            foreach (var t in entranceTunnels)
            {
                int cx = wallCenter.x, cz = wallCenter.y;
                int lo = t.alongX ? t.x0 : t.z0, hi = lo + t.length - 1, centre = t.alongX ? cx : cz;
                bool outLo = Mathf.Abs(lo - centre) < Mathf.Abs(hi - centre);
                int o = outLo ? lo : hi - 1;          // (the anchor the tunnel was laid out from)
                var cell = t.alongX ? new Vector3Int(o, t.y0, t.z0) : new Vector3Int(t.x0, t.y0, o);
                float d = (new Vector3(cell.x, cell.y, cell.z) - to).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                outsideCell = cell;
                inward = t.alongX ? new Vector3Int(outLo ? 1 : -1, 0, 0) : new Vector3Int(0, 0, outLo ? 1 : -1);
                across = t.alongX ? new Vector3Int(0, 0, 1) : new Vector3Int(1, 0, 0);
            }
            return true;
        }

        // Height of the entrance tunnel's floor: one above the ground where it leaves the wall.
        int EntranceY()
        {
            BuildEntrance();
            return entranceTunnels.Length > 0 ? entranceTunnels[0].y0 : 0;
        }

        void BuildEntrance()
        {
            lock (chainLock) BuildEntranceLocked();
        }

        void BuildEntranceLocked()
        {
            if (entranceTunnels != null && entranceForSeed == seed && entranceForCount == wallEntrances) return;
            entranceForSeed = seed; entranceForCount = wallEntrances;
            entranceChains = new Chain[0];
            if (!boundaryWall) { entranceTunnels = new Tunnel[0]; return; }
            if (chainCache == null) { chainCache = new System.Collections.Concurrent.ConcurrentDictionary<long, Chain>(); chainScratch = new List<Tunnel>(); }
            // Work out every mouth first (the first one sets the height the tunnel levels are
            // counted from), then give each its own maze.
            int count = Mathf.Max(1, wallEntrances);
            var mouths = new List<Tunnel>();
            var starts = new List<Vector3Int>(); var dirs = new List<int>();
            var used = new List<Vector2Int>(); // (side, along) of mouths already placed
            uint order = Hash(seed, 9003, seed + 409);
            int firstSide = (int)(order % 4);
            for (int k = 0; k < count; k++)
            {
                // the first four go one to each side (in a shuffled order), the rest anywhere,
                // never within 48 blocks of another mouth on the same side
                for (int tries = 0; tries < 12; tries++)
                {
                    uint h = Hash(seed + k * 131, 9001 + tries, seed + 404);
                    int side = k < 4 ? (firstSide + k * ((order >> 4) % 2 == 0 ? 1 : 3)) % 4 : (int)(h % 4);
                    int along = -wallDistance + 20 + (int)((h >> 8) % (uint)Mathf.Max(1, wallDistance * 2 - 40));
                    bool clash = false;
                    foreach (var u in used) if (u.x == side && Mathf.Abs(u.y - along) < 48) { clash = true; break; }
                    if (clash) continue;
                    used.Add(new Vector2Int(side, along));
                    MakeMouth(side, along, mouths, starts, dirs);
                    break;
                }
            }
            entranceTunnels = mouths.ToArray();
            var chains = new List<Chain>();
            for (int k = 0; k < starts.Count; k++)
            {
                var st = starts[k];
                var c = BuildChain(st.x, st.y, st.z, dirs[k], Hash(seed + k * 977, 9002, seed + 407), st.x, st.z, true);
                if (c != null) chains.Add(c);
            }
            entranceChains = chains.ToArray();
        }

        // One tunnel mouth: straight in from the land through the cliff and the wall's face.
        void MakeMouth(int side, int along, List<Tunnel> mouths, List<Vector3Int> starts, List<int> dirs)
        {
            int depth = 16;
            int cx = wallCenter.x, cz = wallCenter.y;
            // the wall's face is at offset wallDistance from the centre (the +x / +z sides), or
            // wallDistance + 1 below the centre on the -x / -z sides (see WallRing)
            int face = side < 2 ? wallDistance : -wallDistance - 1;
            int dir = side < 2 ? 1 : -1;
            bool xSide = side % 2 == 0;
            int a = (xSide ? cz : cx) + along;              // where along the wall
            int outside = (xSide ? cx : cz) + face - dir * (cliffDepth + 1); // a step out in front of the cliff
            int ground = int.MinValue;
            for (int i = 0; i <= cliffDepth + 1; i++)
            for (int w = 0; w < 2; w++)
            {
                int p = outside + dir * i;
                ground = Mathf.Max(ground, xSide ? HeightAt(p, a + w) : HeightAt(a + w, p));
            }
            int y0 = ground + 1;
            int run = depth + cliffDepth + 1;
            // straight in from the land, then a chain of its own carries on from its far end
            var t = xSide ? Link(outside, y0, a, dir, 0, run) : Link(a, y0, outside, 0, dir, run);
            t.entrance = true;
            mouths.Add(t);
            int endA = outside + dir * run;
            int ex = xSide ? endA : a, ez = xSide ? a : endA;
            starts.Add(new Vector3Int(ex, y0, ez));
            dirs.Add(xSide ? (dir > 0 ? 0 : 2) : (dir > 0 ? 1 : 3));
        }

        // May this cell of this tunnel be dug out? Keeps tunnels hidden (see above).
        bool TunnelMayDig(in Tunnel t, int x, int y, int z)
        {
            if (y <= HollowTopY + 2 || y >= worldTopY - 1) return false;
            int d = WallRing(x, z);
            if (d >= worldSize / 2) return false;
            if (t.entrance) return true;
            int ground = HeightAt(x, z);
            if (boundaryWall && d >= wallDistance)
            {
                if (y > WallTopY - 3) return false;
                // near the wall's face, only below the ground (where it can't be seen)
                if (d < wallDistance + 2 && y > ground - 3) return false;
                return true;
            }
            return y <= ground - 3;
        }

        static bool InTunnel(in Tunnel t, int x, int y, int z)
        {
            int along = t.alongX ? x - t.x0 : z - t.z0, across = t.alongX ? z - t.z0 : x - t.x0;
            if (along < 0 || along >= t.length || across < 0 || across > (t.narrow ? 0 : 1)) return false;
            if (t.drop <= 0) return y >= t.y0 && y <= t.y0 + (t.narrow ? 0 : 1);
            // staircase: a level landing, then one block down per block, with three blocks of
            // headroom so you can climb back up without hitting your head, then a landing
            int i = t.dir > 0 ? along : t.length - 1 - along;   // blocks from the top end
            int floor = t.y0 - Mathf.Clamp(i - StairFlat, 0, t.drop);
            return y >= floor && y <= floor + 2;
        }

        static void TunnelBox(in Tunnel t, out int x1, out int y0, out int y1, out int z1)
        {
            int w = t.narrow ? 0 : 1;
            x1 = t.alongX ? t.x0 + t.length - 1 : t.x0 + w;
            z1 = t.alongX ? t.z0 + w : t.z0 + t.length - 1;
            y0 = t.y0 - t.drop;
            y1 = t.y0 + (t.drop > 0 ? 2 : 1);
        }

        static bool ChainTouches(Chain c, int x0, int y0, int z0, int x1, int y1, int z1)
            => c != null && c.maxX >= x0 && c.minX <= x1 && c.maxY >= y0 && c.minY <= y1 && c.maxZ >= z0 && c.minZ <= z1;

        // Calls back for each chain that might reach the box.
        void ForChainsNear(int x0, int y0, int z0, int x1, int y1, int z1, System.Action<Chain> each)
        {
            int size = Mathf.Max(chainCellSize, 16), reach = ChainReach + size + (GigaMazesOn ? MazePullReach : 0);   // (giga mazes start up to MazePullReach outside their square)
            TunnelBandsFor(y0, y1, out int b0, out int b1);
            for (int band = b0; band <= b1; band++)
            for (int cx = FloorDiv(x0 - reach, size); cx <= FloorDiv(x1 + reach, size); cx++)
            for (int cz = FloorDiv(z0 - reach, size); cz <= FloorDiv(z1 + reach, size); cz++)
            {
                var c = CellChain(cx, cz, band);
                if (ChainTouches(c, x0, y0, z0, x1, y1, z1)) each(c);
            }
            BuildEntrance();
            foreach (var ec in entranceChains)
                if (ChainTouches(ec, x0, y0, z0, x1, y1, z1)) each(ec);
        }

        bool TunnelAt(int x, int y, int z)
        {
            if (!tunnels) return false;
            BuildEntrance();
            foreach (var t in entranceTunnels)
                if (InTunnel(t, x, y, z) && TunnelMayDig(t, x, y, z)) return true;
            int size = Mathf.Max(chainCellSize, 16), reach = ChainReach + size + (GigaMazesOn ? MazePullReach : 0);   // (giga mazes start up to MazePullReach outside their square)
            TunnelBandsFor(y, y, out int b0, out int b1);
            for (int band = b0; band <= b1; band++)
            for (int cx = FloorDiv(x - reach, size); cx <= FloorDiv(x + reach, size); cx++)
            for (int cz = FloorDiv(z - reach, size); cz <= FloorDiv(z + reach, size); cz++)
                if (HitsChain(CellChain(cx, cz, band), x, y, z)) return true;
            foreach (var ec in entranceChains)
                if (HitsChain(ec, x, y, z)) return true;
            return false;
        }

        bool HitsChain(Chain c, int x, int y, int z)
        {
            if (!ChainTouches(c, x, y, z, x, y, z)) return false;
            bool inShaft = false;
            foreach (var sh in c.shafts)
            {
                int k = ShaftAt(sh, x, y, z);
                if (k == 2) return false;       // a step: stays solid
                if (k == 1) inShaft = true;
            }
            if (inShaft) return true;           // (ShaftFits already made sure it's hidden)
            foreach (var t in c.links)
                if (InTunnel(t, x, y, z) && TunnelMayDig(t, x, y, z)) return true;
            return false;
        }

        void CarveTunnels(Chunk chunk, ushort stepBlock)
        {
            var o = chunk.Origin;
            int n = Chunk.Size;
            BuildEntrance();
            foreach (var t in entranceTunnels) CarveLink(chunk, o, n, t);
            ForChainsNear(o.x, o.y, o.z, o.x + n - 1, o.y + n - 1, o.z + n - 1, c =>
            {
                foreach (var t in c.links) CarveLink(chunk, o, n, t);
                foreach (var sh in c.shafts) CarveShaft(chunk, o, n, sh, c, stepBlock);
            });
        }

        // Hollows out a spiral shaft, leaving its steps (putting back any a tunnel cut through).
        void CarveShaft(Chunk chunk, Vector3Int o, int n, in Shaft sh, Chain c, ushort stepBlock)
        {
            ShaftBox(sh, out int x0, out int z0, out int x1, out int z1);
            int xa = Mathf.Max(x0, o.x), xb = Mathf.Min(x1, o.x + n - 1);
            int za = Mathf.Max(z0, o.z), zb = Mathf.Min(z1, o.z + n - 1);
            int ya = Mathf.Max(sh.yLow, o.y), yb = Mathf.Min(sh.yHigh, o.y + n - 1);
            for (int y = ya; y <= yb; y++)
            for (int z = za; z <= zb; z++)
            for (int x = xa; x <= xb; x++)
            {
                int k = ShaftAt(sh, x, y, z);
                if (k == 0) continue;
                int i = Chunk.Index(x - o.x, y - o.y, z - o.z);
                ushort cur = chunk.data[i];
                if (cur == floorId || cur == lavaId) continue;
                if (k == 1) chunk.data[i] = BlockRegistry.Air;
                else if (cur == BlockRegistry.Air && !(GreatShaftsOn && GreatShaftAt(x, y, z) == 1)) chunk.data[i] = stepBlock;   // (no steps left hanging in a great shaft's hole: 2026-10-27 21:24, user: "smaller stair cases gen in them floating")
            }
        }

        // What steps are made of (set by Fill, the stone the world is filled with).

        void CarveLink(Chunk chunk, Vector3Int o, int n, in Tunnel t)
        {
            TunnelBox(t, out int tx1, out int ty0, out int ty1, out int tz1);
            int xa = Mathf.Max(t.x0, o.x), xb = Mathf.Min(tx1, o.x + n - 1);
            int za = Mathf.Max(t.z0, o.z), zb = Mathf.Min(tz1, o.z + n - 1);
            int ya = Mathf.Max(ty0, o.y), yb = Mathf.Min(ty1, o.y + n - 1);
            for (int y = ya; y <= yb; y++)
            for (int z = za; z <= zb; z++)
            for (int x = xa; x <= xb; x++)
            {
                int i = Chunk.Index(x - o.x, y - o.y, z - o.z);
                ushort cur = chunk.data[i];
                if (cur == BlockRegistry.Air || cur == floorId || cur == lavaId) continue;
                if (InTunnel(t, x, y, z) && TunnelMayDig(t, x, y, z)) chunk.data[i] = BlockRegistry.Air;
            }
        }

        // ---- scrap metal on cave floors (2026-10-28, user: "Lets make scrape metel pieces small medium and large"; found on the ground,
        // in caves and dug out): an open cell of a cave, a shaft or the Hollow, well under the land's top (4 blocks or more), with
        // solid ground under it in this chunk, now and then has a piece lying in it - twice as often 60 blocks down, three times at 120
        void ScatterCaveScrap(Chunk chunk)
        {
            if (caveScrapChance <= 0f || (smallScrapId == BlockRegistry.Air && mediumScrapId == BlockRegistry.Air && largeScrapId == BlockRegistry.Air)) return;
            Vector3Int o = chunk.Origin;
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                if (InWall(wx, wz)) continue;
                int h = HeightAt(wx, wz);
                if (o.y + 1 > h - 4) continue;   // (this chunk is all near the top here)
                for (int y = 1; y < Chunk.Size; y++)
                {
                    int wy = o.y + y;
                    if (wy > h - 4) break;
                    int i = Chunk.Index(x, y, z);
                    if (chunk.data[i] != BlockRegistry.Air) continue;
                    ushort below = chunk.data[Chunk.Index(x, y - 1, z)];
                    if (below == BlockRegistry.Air || below == lavaId || (waterId != BlockRegistry.Air && below == waterId) || IsStandingGrass(below) || IsLog(below) || IsLeaves(below)) continue;
                    float depth = Mathf.Clamp01((h - wy) / 120f);
                    float chance = caveScrapChance * (1f + 2f * depth);
                    uint roll = Hash(wx, wz, seed + 5113 + wy * 7919) % 100000u;
                    if (roll >= (uint)(chance * 100000f)) continue;
                    uint r = Hash(wx, wz, seed + 3313 + wy * 104729) % 100u;
                    ushort pick = r < 55u ? smallScrapId : r < 90u ? mediumScrapId : largeScrapId;
                    if (pick == BlockRegistry.Air) pick = mediumScrapId != BlockRegistry.Air ? mediumScrapId : smallScrapId != BlockRegistry.Air ? smallScrapId : largeScrapId;
                    chunk.data[i] = ScrapPart(pick, Hash(wx, wz, seed + 6277 + wy * 31337));   // (a plate or blade now and then - 2026-11-08 18:02)
                }
            }
        }

        // ---- rocks of the deep stones (2026-10-31 02:54, user: "lets also add small medium and large rocks for the new stone types"): an open cell
        // with Old Stone (or Hollowstone) under it - a cave's floor, a shaft's, the Hollow's edges - now and then has a rock of that stone
        // lying in it, small, medium or large (55/35/10%); after the scrap, so a cell with scrap keeps it
        void ScatterDeepRocks(Chunk chunk)
        {
            if (deepRockChance <= 0f || (oldStoneId == BlockRegistry.Air && deepStoneId == BlockRegistry.Air)) return;
            Vector3Int o = chunk.Origin;
            for (int z = 0; z < Chunk.Size; z++)
            for (int x = 0; x < Chunk.Size; x++)
                for (int y = 1; y < Chunk.Size; y++)
                {
                    int i = Chunk.Index(x, y, z);
                    if (chunk.data[i] != BlockRegistry.Air) continue;
                    ushort below = chunk.data[Chunk.Index(x, y - 1, z)];
                    bool old = below == oldStoneId && oldStoneId != BlockRegistry.Air, hollow = below == deepStoneId && deepStoneId != BlockRegistry.Air;
                    if (!old && !hollow) continue;
                    int wx = o.x + x, wy = o.y + y, wz = o.z + z;
                    if (Hash(wx, wz, seed + 6151 + wy * 7919) % 100000u >= (uint)(deepRockChance * 100000f)) continue;
                    uint r = Hash(wx, wz, seed + 6269 + wy * 104729) % 100u;
                    ushort s = old ? oldRockSmallId : hollowRockSmallId, m = old ? oldRockMediumId : hollowRockMediumId, l = old ? oldRockLargeId : hollowRockLargeId;
                    ushort pick = r < 55u ? s : r < 90u ? m : l;
                    if (pick == BlockRegistry.Air) pick = m != BlockRegistry.Air ? m : s != BlockRegistry.Air ? s : l;
                    if (pick != BlockRegistry.Air) chunk.data[i] = pick;
                }
        }

        static uint Hash(int x, int z, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393) ^ (uint)(z * 668265263) ^ (uint)(s * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return h ^ (h >> 16);
            }
        }

        static int FloorDiv(int a, int b) => a >= 0 ? a / b : (a - b + 1) / b;
    }
}
