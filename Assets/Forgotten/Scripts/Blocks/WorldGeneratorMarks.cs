using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>What kind of generated place a marker points at (FeatureFinder, F10).</summary>
    public enum FeatureKind : byte { Shaft, Caves, Maze, Ravine, HShaft }

    /// <summary>A generated place to point at: where it is (about its middle), what it is, and how big (blocks across).</summary>
    public struct FeatureMark
    {
        public Vector3 pos;
        public FeatureKind kind;
        public float size;
    }

    // ------------------------------------------------------------------------------------------------
    // Finding the generated places (2026-10-27, user: "im having a hard time finding them lets add dots in to them and the
    // cave/tunnel cave clumps so i can find them turn on off with f10"): the great shafts, cave systems, tunnel mazes and
    // ravines within a distance, as the world grows them (FeatureFinder draws them). Asks the same caches the chunks are
    // made from, so a first look over new ground does some of the generating early.
    // ------------------------------------------------------------------------------------------------
    public partial class WorldGenerator
    {
        /// <summary>Every great shaft, cave system, tunnel maze and ravine whose middle lies within `radius` (across) of `at`.</summary>
        public void FindFeatures(Vector3 at, float radius, List<FeatureMark> into)
        {
            into.Clear();
            int ax = Mathf.FloorToInt(at.x), az = Mathf.FloorToInt(at.z), r = Mathf.CeilToInt(radius);
            bool Near(float x, float z) => (x - at.x) * (x - at.x) + (z - at.z) * (z - at.z) <= radius * radius;

            // great shafts: one may be in each square of ShaftRegion chunk columns
            if (GreatShaftsOn)
            {
                int S = Chunk.Size, R = ShaftRegion * S;
                for (int rz = FloorDiv(az - r, R); rz <= FloorDiv(az + r, R); rz++)
                for (int rx = FloorDiv(ax - r, R); rx <= FloorDiv(ax + r, R); rx++)
                {
                    foreach (var found in GreatShaftsIn(rx, rz))
                    {
                        float mx = found.cx * S + S / 2f, mz = found.cz * S + S / 2f;
                        if (!Near(mx, mz)) continue;
                        into.Add(new FeatureMark { pos = new Vector3(mx, (found.top + found.bottom) * 0.5f, mz), kind = FeatureKind.Shaft, size = S });
                    }
                }
            }

            // horizontal great shafts (22:16): the middle of each bore
            if (HShaftsOn)
            {
                int S = Chunk.Size, R = ShaftRegion * S;
                for (int rz = FloorDiv(az - r, R) - 2; rz <= FloorDiv(az + r, R) + 2; rz++)
                for (int rx = FloorDiv(ax - r, R) - 2; rx <= FloorDiv(ax + r, R) + 2; rx++)
                    foreach (var h in HShaftsIn(rx, rz))
                    {
                        float mx = h.alongX ? h.cx0 * S + h.len * S / 2f : h.cx0 * S + S / 2f;
                        float mz = h.alongX ? h.cz0 * S + S / 2f : h.cz0 * S + h.len * S / 2f;
                        if (!Near(mx, mz)) continue;
                        into.Add(new FeatureMark { pos = new Vector3(mx, (h.bottom + h.top) * 0.5f, mz), kind = FeatureKind.HShaft, size = h.len * S });
                    }
            }

            // cave systems: each 16 x 16 source cell's caves, at the middle of their spheres
            if (CavesOn)
            {
                CaveCheckKey();
                for (int cz = FloorDiv(az - r, CaveCell); cz <= FloorDiv(az + r, CaveCell); cz++)
                for (int cx = FloorDiv(ax - r, CaveCell); cx <= FloorDiv(ax + r, CaveCell); cx++)
                {
                    var set = CaveSource(cx, cz);
                    if (set == null || set.balls.Length == 0) continue;
                    // (each band's starts make their own clump: grouped by height, 128 apart)
                    var sums = new Dictionary<int, Vector4>();
                    foreach (var b in set.balls)
                    {
                        int band = FloorDiv(Mathf.FloorToInt(b.y), 128);
                        sums.TryGetValue(band, out var s);
                        sums[band] = s + new Vector4(b.x, b.y, b.z, 1f);
                    }
                    foreach (var kv in sums)
                    {
                        var m = kv.Value / kv.Value.w;
                        if (!Near(m.x, m.z)) continue;
                        into.Add(new FeatureMark { pos = new Vector3(m.x, m.y, m.z), kind = FeatureKind.Caves, size = Mathf.Sqrt(kv.Value.w) * 2f });
                    }
                }
            }

            // tunnel mazes: each square's maze in each depth band, at the middle of its box
            if (tunnels)
            {
                int size = Mathf.Max(chainCellSize, 16);
                for (int band = 0; band < TunnelBands; band++)
                for (int cz = FloorDiv(az - r, size); cz <= FloorDiv(az + r, size); cz++)
                for (int cx = FloorDiv(ax - r, size); cx <= FloorDiv(ax + r, size); cx++)
                {
                    var c = CellChain(cx, cz, band);
                    if (c == null) continue;
                    float mx = (c.minX + c.maxX) * 0.5f, mz = (c.minZ + c.maxZ) * 0.5f;
                    if (!Near(mx, mz)) continue;
                    into.Add(new FeatureMark { pos = new Vector3(mx, (c.minY + c.maxY) * 0.5f, mz), kind = FeatureKind.Maze, size = Mathf.Max(c.maxX - c.minX, c.maxZ - c.minZ) });
                }
            }

            // ravines: the middle of each one's path
            if (RavinesOn)
            {
                int S = Mathf.Max(48, ravineSpacing);
                for (int rz = FloorDiv(az - r, S); rz <= FloorDiv(az + r, S); rz++)
                for (int rx = FloorDiv(ax - r, S); rx <= FloorDiv(ax + r, S); rx++)
                for (int k = -1; k < RavineBands; k++)
                {
                    var rv = RavineIn(rx, rz, k < 0, Mathf.Max(0, k));
                    if (rv == null) continue;
                    int i = rv.n / 2;
                    if (!Near(rv.px[i], rv.pz[i])) continue;
                    float y = rv.surface ? rv.y[i] + 10f : rv.y[i];
                    into.Add(new FeatureMark { pos = new Vector3(rv.px[i], y, rv.pz[i]), kind = FeatureKind.Ravine, size = rv.n * RavineStep });
                }
            }
        }
    }
}
