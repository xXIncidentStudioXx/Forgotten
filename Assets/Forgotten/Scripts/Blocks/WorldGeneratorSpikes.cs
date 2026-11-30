using UnityEngine;

namespace Forgotten.Blocks
{
    // Stalactites and stalagmites (2026-11-07, user: "Lets make stalagmints and stalgtits"; chose tapered models, rocks when broken, just
    // scenery - SpikeModels draws them). Under a cave's stone ceiling now and then a stalactite hangs, 1 - 4 blocks long; on a stone floor a
    // stalagmite stands. Only in the regular caves (2026-11-08, user: "lets have them spawn only in regular caves not tunnel caves or chunk
    // caves"), and the ravines and the Hollow (00:46, "lets let the grow in ravines and hollow"): the cell a spike starts in must be carved by
    // the Beta caves (CaveAt) or a ravine (RavineAt), or lie in the Hollow's height (SpikeSpot) - not the tunnel mazes or the great shafts (the
    // chunk-sized holes, up and across), unless one of those runs through them there. They come in patches - a broad noise thickens and thins them, so some caves bristle with them and most have few.
    // Each is of the stone it grows from: grey stone's, Old Stone's or Hollowstone's (its own blocks, so breaking one gives that stone's rock).
    // A spike is only ever put where its root, all of it and a gap of air past its tip lie in the chunk being made, so each chunk decides
    // its own from what's in it and nothing depends on the order chunks are made in. Not within SpikeTopClear of the surface.
    public partial class WorldGenerator
    {
        // Set by BlockWorld: the spikes of each stone - [0] grey stone, [1] Old Stone, [2] Hollowstone (Air: that one doesn't exist).
        [System.NonSerialized] public ushort[] stalactiteIds = new ushort[3], stalagmiteIds = new ushort[3];

        [Header("Stalactites and stalagmites")]
        [Tooltip("At most, of the stone ceilings in a thick patch, how many have a stalactite hanging from them (thinner patches fewer, most caves few).")]
        [Range(0f, 1f)] public float stalactiteChance = 0.14f;
        [Tooltip("At most, of the stone floors in a thick patch, how many have a stalagmite standing on them.")]
        [Range(0f, 1f)] public float stalagmiteChance = 0.08f;

        const int SpikeTopClear = 6;   // (none within this many blocks of the ground's top: the shallow caves open to the sky stay bare)

        // which stone a block is: 0 grey stone, 1 Old Stone, 2 Hollowstone, -1 none of them
        int SpikeStone(ushort b, ushort fill)
        {
            if (b == BlockRegistry.Air) return -1;
            if (b == fill) return 0;
            if (b == oldStoneId) return 1;
            if (b == deepStoneId) return 2;
            return -1;
        }

        // how thick the spikes are round here, 0..1: patches of a broad noise (a little different with height, so caves above each other differ)
        float SpikePatch(int x, int y, int z)
        {
            float n = Mathf.PerlinNoise(x * 0.06f + offsetX * 0.29f + 137.3f, z * 0.06f + y * 0.11f + offsetZ * 0.29f + 911.7f);
            float d = Mathf.Clamp01((n - 0.38f) / 0.4f);
            return d * d;
        }

        // where a spike may start (2026-11-08): a cell of a regular cave, of a ravine, or of the Hollow (its whole height - the stalagmites stand
        // on its columns and edges, as its floor is the unbreakable stone); not the tunnel mazes or the great shafts. ground: the column's HeightAt
        bool SpikeSpot(int x, int y, int z, int ground)
        {
            if (hollow && y > worldBottomY && y <= HollowTopY && !OutsideWorld(x, z)) return true;
            if (CaveAt(x, y, z)) return true;
            return RavinesOn && RavineAt(x, y, z, ground);
        }

        // a spike's length from its own roll: 1 (30%), 2 (35%), 3 (25%), 4 (10%)
        static int SpikeLength(uint r)
        {
            r %= 100u;
            return r < 30u ? 1 : r < 65u ? 2 : r < 90u ? 3 : 4;
        }

        void ScatterSpikes(Chunk chunk, ushort fill)
        {
            if (stalactiteChance <= 0f && stalagmiteChance <= 0f) return;
            if (stalactiteIds == null || stalagmiteIds == null) return;
            bool any = false;
            for (int k = 0; k < 3; k++) any |= stalactiteIds[k] != BlockRegistry.Air || stalagmiteIds[k] != BlockRegistry.Air;
            if (!any) return;
            Vector3Int o = chunk.Origin;
            const int S = Chunk.Size;
            // (a chunk of sky, or of solid rock, has nothing for a spike to hang in: skipped before any heights are worked out)
            bool hasAir = false, hasStone = false;
            for (int i = 0; i < chunk.data.Length && !(hasAir && hasStone); i++)
            {
                ushort d = chunk.data[i];
                if (d == BlockRegistry.Air) hasAir = true;
                else if (SpikeStone(d, fill) >= 0) hasStone = true;
            }
            if (!hasAir || !hasStone) return;
            for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                int top = HeightAt(wx, wz) - SpikeTopClear;
                if (o.y > top) continue;   // (this chunk is all near the top here)
                // stalactites: an open cell under stone (the root), hanging down from it
                if (stalactiteChance > 0f)
                for (int y = S - 2; y >= 1; y--)
                {
                    int wy = o.y + y;
                    if (wy > top) continue;
                    if (chunk.data[Chunk.Index(x, y, z)] != BlockRegistry.Air) continue;
                    int stone = SpikeStone(chunk.data[Chunk.Index(x, y + 1, z)], fill);
                    if (stone < 0) continue;
                    ushort id = stalactiteIds[stone];
                    if (id == BlockRegistry.Air) continue;
                    float chance = stalactiteChance * SpikePatch(wx, wy, wz);
                    if (chance <= 0f || Hash(wx, wz, seed + 7411 + wy * 7919) % 100000u >= (uint)(chance * 100000f)) continue;
                    if (!SpikeSpot(wx, wy, wz, top + SpikeTopClear)) continue;   // (only in the caves, ravines and the Hollow - 2026-11-08)
                    int len = SpikeLength(Hash(wx, wz, seed + 7537 + wy * 104729));
                    // (room for it and a gap of air past its tip, all in this chunk: shortened to fit, or none)
                    int room = 0;
                    while (room < len + 1 && y - room >= 0 && chunk.data[Chunk.Index(x, y - room, z)] == BlockRegistry.Air) room++;
                    len = Mathf.Min(len, room - 1);
                    if (len < 1) continue;
                    for (int i = 0; i < len; i++) chunk.data[Chunk.Index(x, y - i, z)] = id;
                    y -= len;   // (past it: no spike hung under its own tip)
                }
                // stalagmites: an open cell over stone, standing up from it
                if (stalagmiteChance > 0f)
                for (int y = 1; y < S - 1; y++)
                {
                    int wy = o.y + y;
                    if (wy > top) break;
                    if (chunk.data[Chunk.Index(x, y, z)] != BlockRegistry.Air) continue;
                    int stone = SpikeStone(chunk.data[Chunk.Index(x, y - 1, z)], fill);
                    if (stone < 0) continue;
                    ushort id = stalagmiteIds[stone];
                    if (id == BlockRegistry.Air) continue;
                    float chance = stalagmiteChance * SpikePatch(wx, wy, wz);
                    if (chance <= 0f || Hash(wx, wz, seed + 7643 + wy * 7919) % 100000u >= (uint)(chance * 100000f)) continue;
                    if (!SpikeSpot(wx, wy, wz, top + SpikeTopClear)) continue;   // (only in the caves, ravines and the Hollow - 2026-11-08)
                    int len = SpikeLength(Hash(wx, wz, seed + 7759 + wy * 104729));
                    int room = 0;
                    while (room < len + 1 && y + room < S && chunk.data[Chunk.Index(x, y + room, z)] == BlockRegistry.Air) room++;
                    len = Mathf.Min(len, room - 1);
                    if (len < 1) continue;
                    for (int i = 0; i < len; i++) chunk.data[Chunk.Index(x, y + i, z)] = id;
                    y += len;
                }
            }
        }
    }
}
