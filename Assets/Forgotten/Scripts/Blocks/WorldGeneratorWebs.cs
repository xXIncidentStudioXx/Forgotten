using UnityEngine;

namespace Forgotten.Blocks
{
    // Webs in the caves (2026-11-07 22:54, user: "Lets make a web block"; chose: found in caves and spun by spiders): an open cell well under
    // the ground (WebMinDepth or more below the surface) tucked into a corner - stone over it and a wall beside it, or walls on two sides - now
    // and then has a web in it. They gather where spiders would nest: the caves are cut into patches (WebPatch blocks across, WebPatchTall
    // high), a few of which (webPatchChance) are thick with them (caveWebChance of their corners); elsewhere only the odd one (webStrayChance).
    // More of them the deeper. After the stalactites, so a cell with one keeps it. Only cells with all their neighbours in this chunk are
    // looked at (the chunk's outer cells are left), so no chunk's webs hang on what another chunk might change.
    public partial class WorldGenerator
    {
        // Set by BlockWorld: the web (0 = none: no webs).
        [System.NonSerialized] public ushort webId;
        [Tooltip("In a patch of cave where spiders nest, the chance that a corner (stone over it and a wall beside, or walls on two sides) has a web in it.")]
        [Range(0f, 0.5f)] public float caveWebChance = 0.12f;
        [Tooltip("How many of the caves' patches are spiders' nests, thick with webs.")]
        [Range(0f, 1f)] public float webPatchChance = 0.15f;
        [Tooltip("Outside a nest, the chance that a cave corner has a web all the same.")]
        [Range(0f, 0.05f)] public float webStrayChance = 0.004f;
        const int WebMinDepth = 8, WebPatch = 12, WebPatchTall = 8;
        // (no webs made with the world for now - 2026-11-08 22:29, user: "Lets also make cobwebs not gen any were yet"; true to bring them back)
        static readonly bool WebsInWorld = false;   // (static readonly, not const: no "unreachable code" warning while it's off)

        void ScatterWebs(Chunk chunk)
        {
            if (!WebsInWorld) return;   // (none for now - 2026-11-08 22:29)
            if (webId == BlockRegistry.Air || (caveWebChance <= 0f && webStrayChance <= 0f)) return;
            Vector3Int o = chunk.Origin;
            int S = Chunk.Size;
            for (int z = 1; z < S - 1; z++)
            for (int x = 1; x < S - 1; x++)
            {
                int wx = o.x + x, wz = o.z + z;
                if (InWall(wx, wz)) continue;
                int h = HeightAt(wx, wz);
                if (o.y + 1 > h - WebMinDepth) continue;   // (this chunk is all near the top here)
                for (int y = 1; y < S - 1; y++)
                {
                    int wy = o.y + y;
                    if (wy > h - WebMinDepth) break;
                    int i = Chunk.Index(x, y, z);
                    if (chunk.data[i] != BlockRegistry.Air) continue;
                    if (WebLiquid(chunk.data[Chunk.Index(x, y - 1, z)])) continue;   // (not over lava or water)
                    bool roof = WebWall(chunk.data[Chunk.Index(x, y + 1, z)]);
                    int sides = (WebWall(chunk.data[Chunk.Index(x - 1, y, z)]) ? 1 : 0) + (WebWall(chunk.data[Chunk.Index(x + 1, y, z)]) ? 1 : 0)
                              + (WebWall(chunk.data[Chunk.Index(x, y, z - 1)]) ? 1 : 0) + (WebWall(chunk.data[Chunk.Index(x, y, z + 1)]) ? 1 : 0);
                    if (!(roof && sides >= 1) && sides < 2) continue;   // (a corner: stone over it and a wall beside, or two walls)
                    bool nest = Hash(FloorDiv(wx, WebPatch), FloorDiv(wz, WebPatch), seed + 6271 + FloorDiv(wy, WebPatchTall) * 31337) % 10000u
                                < (uint)(webPatchChance * 10000f);
                    float depth = Mathf.Clamp01((h - wy) / 160f);
                    float chance = (nest ? caveWebChance : webStrayChance) * (1f + depth) * (roof && sides >= 2 ? 1.5f : 1f);   // (deeper, and snug in a corner, more)
                    uint roll = Hash(wx, wz, seed + 7717 + wy * 7919) % 100000u;
                    if (roll >= (uint)(chance * 100000f)) continue;
                    chunk.data[i] = webId;
                }
            }
        }

        // a web's anchor: solid stone or earth - not air, a liquid, a plant or loose bit, another web, or a stalactite
        bool WebWall(ushort id)
        {
            if (id == BlockRegistry.Air || id == webId || WebLiquid(id) || IsStandingGrass(id)) return false;
            if (id == oldRockSmallId || id == oldRockMediumId || id == oldRockLargeId || id == hollowRockSmallId || id == hollowRockMediumId || id == hollowRockLargeId) return false;
            if (stalactiteIds != null) foreach (var s in stalactiteIds) if (s != BlockRegistry.Air && id == s) return false;
            if (stalagmiteIds != null) foreach (var s in stalagmiteIds) if (s != BlockRegistry.Air && id == s) return false;
            return true;
        }
        bool WebLiquid(ushort id) => id != BlockRegistry.Air && (id == lavaId || (waterId != BlockRegistry.Air && id == waterId));
    }
}
