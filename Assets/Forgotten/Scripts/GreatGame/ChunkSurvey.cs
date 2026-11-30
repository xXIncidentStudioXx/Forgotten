using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.TheGreatGame
{
    /// <summary>
    /// The Great Game, first step: every chunk (32 x 32 x 32 blocks) is judged once, as the world is
    /// first made, on whether anything could go there:
    ///  - Green: there's ground to stand on - a solid block with two blocks of open air over it
    ///    (room for someone to stand), in at least a few places.
    ///  - Yellow: no ground to stand on, but mostly open - the sky, or water.
    ///  - Blue: ground to stand on, but under cover - caves and tunnels underground, or hollows in
    ///    the wall: most of its places to stand are under the land's surface (or inside the wall),
    ///    as the world grows it. Where the slime cubes and rats live.
    ///  - Red: not viable - solid rock all through, or lava.
    /// It's judged from the chunk as the world made it (before anything anyone has changed), and
    /// kept for as long as the world is open (see BlockWorld.TryGetSurvey). The same seed always
    /// gives the same judgement.
    /// </summary>
    public enum Viability : byte { Green, Yellow, Red, Blue }

    /// <summary>What a chunk was found to be, as first made.</summary>
    public struct ChunkSurvey
    {
        public Viability viability;
        /// <summary>Places to stand: solid blocks with two open blocks over them.</summary>
        public int footholds;
        /// <summary>Of those, how many are under cover: below the land's surface, or inside the wall (not saved: 0 in kept ratings).</summary>
        public int covered;
        /// <summary>Of the chunk: how much is open air, water, lava and solid (0 - 1 each).</summary>
        public float air, water, lava, solid;
    }

    public static class ChunkSurveyor
    {
        /// <summary>How many places to stand make a chunk green.</summary>
        public const int GreenFootholds = 4;
        /// <summary>How much of a chunk has to be open (air or water) for it to be yellow, not red.</summary>
        public const float YellowOpen = 0.5f;

        // what each kind of block is, for the survey: by block id
        public const byte Open = 0, Solid = 1, Water = 2, Lava = 3;

        /// <summary>A table of what each block id is (made on the main thread; read on any).</summary>
        public static byte[] Kinds(BlockWorld world)
        {
            var reg = world.registry;
            int n = reg != null ? reg.blocks.Count + 1 : 1;
            var k = new byte[n];
            for (ushort id = 1; id < n; id++)
            {
                var t = reg.Get(id);
                if (t == null) { k[id] = Open; continue; }
                k[id] = t.liquid ? (t.glows ? Lava : Water) : t.isSolid && !t.cross ? Solid : Open;
            }
            return k;
        }

        /// <summary>Judges one chunk's blocks (safe to run off the main thread). above: the two layers of
        /// blocks over its top (as the world grows them: AboveLayers), so ground on its top layer is only
        /// ground if there's room over it; null - not known: its top layer isn't counted as ground.
        /// cover: for each column (z * Size + x), the height of the land's surface there as the world
        /// grows it (or of the wall's top, in the wall: Cover) - places to stand below it are under cover;
        /// null - not known: none are.</summary>
        public static ChunkSurvey Survey(ushort[] data, byte[] kinds, ushort[] above = null, int[] cover = null, int chunkY = 0)
        {
            const int S = Chunk.Size;
            byte K(int x, int y, int z)
            {
                ushort id;
                if (y >= S)
                {
                    if (above == null) return Solid;   // (not known: taken as shut)
                    id = above[((y - S) * S + z) * S + x];
                }
                else id = data[Chunk.Index(x, y, z)];
                return id < kinds.Length ? kinds[id] : Solid;
            }
            int air = 0, water = 0, lava = 0, solid = 0, footholds = 0, covered = 0;
            for (int y = 0; y < S; y++)
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                    {
                        byte k = K(x, y, z);
                        if (k == Open) air++; else if (k == Water) water++; else if (k == Lava) lava++; else solid++;
                        if (k != Solid) continue;
                        // ground: two open blocks over it (past the chunk's top: the chunk above's, as grown -
                        // so solid rock all through isn't taken for ground along its top)
                        bool a1 = K(x, y + 1, z) == Open;
                        bool a2 = K(x, y + 2, z) == Open;
                        if (a1 && a2)
                        {
                            footholds++;
                            // under cover: where you'd stand is below the surface (or in the wall)
                            if (cover != null && chunkY * S + y + 1 < cover[z * S + x]) covered++;
                        }
                    }
            float v = S * S * S;
            var s = new ChunkSurvey { footholds = footholds, covered = covered, air = air / v, water = water / v, lava = lava / v, solid = solid / v };
            s.viability = covered >= GreenFootholds && covered * 2 >= footholds ? Viability.Blue   // (mostly under cover: a cave)
                        : footholds >= GreenFootholds ? Viability.Green : s.air + s.water >= YellowOpen ? Viability.Yellow : Viability.Red;
            return s;
        }

        /// <summary>The two layers of blocks just over a chunk's top, as the world grows them (for Survey;
        /// safe off the main thread, as generating is). Null if there's no ground being grown (surface 0).</summary>
        public static ushort[] AboveLayers(WorldGenerator gen, Vector3Int cc, ushort top, ushort surface, ushort fill)
        {
            if (gen == null || surface == 0) return null;
            const int S = Chunk.Size;
            var a = new ushort[2 * S * S];
            int x0 = cc.x * S, y0 = (cc.y + 1) * S, z0 = cc.z * S;
            for (int l = 0; l < 2; l++)
                for (int z = 0; z < S; z++)
                    for (int x = 0; x < S; x++)
                        a[(l * S + z) * S + x] = gen.BlockAtWorld(x0 + x, y0 + l, z0 + z, top, surface, fill);
            return a;
        }

        /// <summary>For each column of a chunk (z * Size + x): the height of the land's surface as the world grows
        /// it, or the wall's top in the wall - what's below it is under cover. (Safe off the main thread.)</summary>
        public static int[] Cover(WorldGenerator gen, Vector3Int cc)
        {
            if (gen == null) return null;
            const int S = Chunk.Size;
            var c = new int[S * S];
            int x0 = cc.x * S, z0 = cc.z * S;
            for (int z = 0; z < S; z++)
                for (int x = 0; x < S; x++)
                {
                    int wx = x0 + x, wz = z0 + z;
                    c[z * S + x] = gen.InWall(wx, wz) ? Mathf.Min(gen.WallTopAt(wx, wz), gen.WallPeakY) : gen.HeightAt(wx, wz);
                }
            return c;
        }

        /// <summary>Judges a chunk as the world grows it: Survey, with the layers over it and its cover worked out.</summary>
        public static ChunkSurvey Judge(ushort[] data, byte[] kinds, WorldGenerator gen, Vector3Int cc, ushort top, ushort surface, ushort fill)
            => Survey(data, kinds, AboveLayers(gen, cc, top, surface, fill), Cover(gen, cc), cc.y);

        public static Color ColorOf(Viability v) =>
            v == Viability.Green ? new Color(0.35f, 0.95f, 0.4f) : v == Viability.Yellow ? new Color(1f, 0.85f, 0.25f)
          : v == Viability.Blue ? new Color(0.3f, 0.55f, 1f) : new Color(1f, 0.3f, 0.25f);

        /// <summary>Its name, as F7 shows it.</summary>
        public static string NameOf(Viability v) =>
            v == Viability.Green ? "GREEN - ground to stand on" : v == Viability.Yellow ? "YELLOW - open air or water"
          : v == Viability.Blue ? "BLUE - caves: ground under cover (underground, or in the wall)" : "RED - not viable";
    }
}
