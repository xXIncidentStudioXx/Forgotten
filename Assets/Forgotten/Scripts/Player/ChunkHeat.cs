using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Chunk temperatures (2026-10-29 23:33, user: "lets make it so world temp dictates chunk temps and chunk temps affects the player
    /// and player temp affects items in there inventory"; chose: each chunk keeps its own temperature that drifts toward the world's,
    /// saved; and fires both warm their chunk over time and still warm you close up).
    ///
    /// - The world (SkyAt): the open sky's temperature right now - the sun (with the season's day length), the season, rain, fog,
    ///   dimness, and -1 for every 20 blocks over sea level + 16. The earth (EarthAt): 0, +1 for every 30 blocks under sea level.
    /// - Each 32 x 32 x 32 chunk near you keeps its own air (Cell.open), drifting after the sky's: an open chunk follows it within a few
    ///   minutes (OpenDays), a shut-in one (a cave, a house) and a wet one (a lake) lag behind - holding the day's warmth into the
    ///   evening and the night's cold into the morning.
    /// - Fires warm the chunk they're in (Cell.held): a lit campfire 2 steps, a lit torch 0.25, lava 0.15 for each bit of it found (at
    ///   most 4 in all) - fully in a shut-in chunk, about a third of that in the open. It builds up over a few minutes and, once the
    ///   fire's out, fades: quickly in the open, slowly when shut in.
    /// - What you feel (BodyHeat.WorldAt): blended between the chunks round you (so there's no edge at a chunk's side) - the chunks'
    ///   air where the sky reaches you, the earth's where it doesn't, and the warmth the chunks hold on top.
    /// - Kept with the world (WorldSave version 31); chunks not visited for a day are forgotten (they've long since caught up).
    ///   Only chunks round you are brought up to date; one come back to within the day catches up for the time it was left, and one
    ///   forgotten starts again as the sky is.
    /// </summary>
    public static class ChunkHeat
    {
        public sealed class Cell
        {
            /// <summary>Its air as the sky leaves it, in steps (drifts after SkyAt).</summary>
            public float open;
            /// <summary>The warmth its fires have built up in it, in steps.</summary>
            public float held;
            /// <summary>How much of its air is under the open sky, 0..1 (-1: not looked at yet).</summary>
            public float openness = -1f;
            /// <summary>How much of it is water, 0..1.</summary>
            public float water;
            /// <summary>Its lava's pull on its warmth, in steps.</summary>
            public float lava;
            /// <summary>When it was last brought up to date, in world days.</summary>
            public double days;
        }

        // tuning
        public const float CampfireHeat = 0.75f,   // (a lit campfire's pull on its chunk: 0.75 since 2026-11-03 01:51 - "lets make fires cooler"; it was 2)
                             TorchHeat = 0.25f, LavaHeatEach = 0.15f, MaxHeld = 4f;
        /// <summary>How long (in world days - a day is an hour) a chunk's air takes to follow the sky: open, and the more for shut in or wet.</summary>
        public const float OpenDays = 0.06f, ShutDays = 0.2f, WaterDays = 0.15f;
        /// <summary>How long fires take to warm a chunk, and its warmth takes to fade - open, and the more for shut in.</summary>
        public const float RiseDays = 0.04f, CoolOpenDays = 0.03f, CoolShutDays = 0.15f;
        const double ForgetDays = 1.0;

        static readonly Dictionary<Vector3Int, Cell> cells = new Dictionary<Vector3Int, Cell>();
        static readonly Dictionary<Vector3Int, float> fires = new Dictionary<Vector3Int, float>();
        static readonly List<Vector3Int> forget = new List<Vector3Int>();
        static float tickTimer;
        static int surveyNext, ticks;
        // (2026-10-31: the clock and the held weather as the last tick had them - a jump in either, from creative's WORLD tablet, puts every
        // chunk's air straight to the sky's instead of drifting there over minutes)
        static double lastNow = -1.0;
        static WeatherKind lastForced;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cells.Clear(); fires.Clear(); forget.Clear(); tickTimer = 0f; surveyNext = ticks = 0; WorldShift = 0f; lastNow = -1.0; lastForced = null; }

        /// <summary>Creative's world warmth (2026-10-30, the inventory's WORLD tablet, user: "control world temp"): steps added to the whole world's
        /// temperature - the sky and the earth alike - so every chunk's air drifts after it (fires, water and the body's own limits as ever). 0 is
        /// as the world is; not kept with the world (every play starts at 0).</summary>
        public static float WorldShift;

        public static Vector3Int ChunkOf(Vector3 p) =>
            new Vector3Int(Mathf.FloorToInt(p.x) >> Chunk.Shift, Mathf.FloorToInt(p.y) >> Chunk.Shift, Mathf.FloorToInt(p.z) >> Chunk.Shift);
        static Vector3 Centre(Vector3Int c) => (Vector3)(c * Chunk.Size) + Vector3.one * (Chunk.Size * 0.5f);
        static double Now(BlockWorld w) => w.dayCount + (double)w.timeOfDay;

        // ------------------------------------------------------------ the world

        /// <summary>The open sky's temperature right now at height y, in steps (unrounded): the sun, the season, the weather, the height - and
        /// creative's world warmth.</summary>
        public static float SkyAt(BlockWorld world, float y) => world == null ? 0f : NaturalSky(world, y) + WorldShift;

        // the sky without creative's world warmth: what each chunk's air drifts after. (2026-10-31 01:44, user: "i belive temp is buged as it
        // wont update or change": the world warmth was drifted into the chunks like the sun, so a step of it took minutes to be felt - over a
        // day of 90 minutes a chunk in the open is about 5 minutes behind, a shut-in one 20 or more. It's added on top now, felt at once.)
        static float NaturalSky(BlockWorld world, float y)
        {
            int sea = world.generator != null ? world.generator.SeaLevel : 0;
            float sunUp = Mathf.Sin((Calendar.SunPhase(world.dayCount, world.timeOfDay) - 0.25f) * Mathf.PI * 2f);   // (the season's day length)
            float open = -1.5f + 2.5f * sunUp - 2f * Weather.RainAt(world) - 1f * Weather.FogAt(world) - 0.5f * Weather.DimnessAt(world);
            open += Calendar.SeasonWarmth(world.dayCount + world.timeOfDay);   // (the season: summer +2, spring and autumn -0.5, winter -3)
            float above = y - sea;
            if (above > 16f) open -= (above - 16f) / 20f;
            return open;
        }
        /// <summary>The earth's own steady temperature at height y, shut away from the sky: 0, warmer the deeper.</summary>
        public static float EarthAt(BlockWorld world, float y)
        {
            int sea = world != null && world.generator != null ? world.generator.SeaLevel : 0;
            return Mathf.Max(0f, sea - y) / 30f + WorldShift;   // (creative's world warmth)
        }

        // ------------------------------------------------------------ what's felt at a point (blended between chunk middles)

        /// <summary>The chunks' air round p (as the sky has left it), blended between them.</summary>
        public static float OpenAt(BlockWorld world, Vector3 p) => Blend(world, p, true) + WorldShift;   // (creative's world warmth: felt at once)
        /// <summary>The warmth the chunks round p hold from their fires, blended between them.</summary>
        public static float HeldAt(BlockWorld world, Vector3 p) => Blend(world, p, false);

        static float Blend(BlockWorld world, Vector3 p, bool open)
        {
            Vector3 g = p / Chunk.Size - Vector3.one * 0.5f;   // (in chunk middles)
            int bx = Mathf.FloorToInt(g.x), by = Mathf.FloorToInt(g.y), bz = Mathf.FloorToInt(g.z);
            float fx = g.x - bx, fy = g.y - by, fz = g.z - bz;
            float sum = 0f;
            for (int i = 0; i < 8; i++)
            {
                int dx = i & 1, dy = (i >> 1) & 1, dz = (i >> 2) & 1;
                float wgt = (dx == 1 ? fx : 1f - fx) * (dy == 1 ? fy : 1f - fy) * (dz == 1 ? fz : 1f - fz);
                if (wgt <= 0f) continue;
                var cc = new Vector3Int(bx + dx, by + dy, bz + dz);
                float v;
                if (cells.TryGetValue(cc, out var cell)) v = open ? cell.open : cell.held;
                else v = open ? NaturalSky(world, Centre(cc).y) : 0f;   // (not kept: as the sky is, holding nothing)
                sum += wgt * v;
            }
            return sum;
        }

        /// <summary>A chunk's own temperature, in steps: its air where it's open, the earth's where it's shut in, and its fires' warmth.</summary>
        public static float TempOf(BlockWorld world, Vector3Int chunk)
        {
            float y = Centre(chunk).y;
            if (!cells.TryGetValue(chunk, out var c)) return SkyAt(world, y);
            return Mathf.Lerp(EarthAt(world, y), c.open + WorldShift, Mathf.Clamp01(c.openness)) + c.held;
        }
        public static bool TryGet(Vector3Int chunk, out Cell cell) => cells.TryGetValue(chunk, out cell);

        // ------------------------------------------------------------ keeping them up to date

        /// <summary>Brings the chunks round <paramref name="at"/> (it and the 26 round it) up to date - twice a second.</summary>
        public static void Tick(BlockWorld world, Vector3 at, float dt)
        {
            if (world == null) return;
            tickTimer -= dt;
            if (tickTimer > 0f) return;
            tickTimer = 0.5f;
            double now = Now(world);

            // the day jumped (set back, or on by more than a couple of minutes' worth) or the weather was held or let go: the chunks' air is
            // put straight to the sky's, so it's felt at once rather than drifted after (2026-10-31 01:44: "temp ... wont update or change")
            bool jumped = lastNow >= 0.0 && (now < lastNow - 1e-6 || now - lastNow > 0.02);
            bool weatherHeld = Weather.Forced != lastForced;
            lastNow = now; lastForced = Weather.Forced;
            if (jumped || weatherHeld)
                foreach (var kv in cells) { kv.Value.open = NaturalSky(world, Centre(kv.Key).y); kv.Value.days = now; }

            // the lit fires, chunk by chunk
            fires.Clear();
            if (Campfires.Instance != null) Campfires.Instance.AddLitByChunk(fires, CampfireHeat);
            FurnaceStore.AddLitByChunk(fires, CampfireHeat);   // (a furnace at heat tier 3 or more - 2026-11-08 16:26)
            if (Torches.Instance != null) Torches.Instance.AddLitByChunk(fires, TorchHeat);

            var pc = ChunkOf(at);
            int k = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++, k++)
                    {
                        var cc = new Vector3Int(pc.x + dx, pc.y + dy, pc.z + dz);
                        if (!cells.TryGetValue(cc, out var cell))
                        {
                            // first seen: as the sky has it now, holding no warmth
                            cell = new Cell { days = now };
                            Survey(world, cc, cell);
                            cell.open = NaturalSky(world, Centre(cc).y);
                            cells[cc] = cell;
                            continue;
                        }
                        if (cell.openness < 0f || k == surveyNext) Survey(world, cc, cell);   // (one looked over again each tick: blocks change)
                        Bring(world, cc, cell, now);
                    }
            surveyNext = (surveyNext + 1) % 27;

            // now and then: forget chunks not visited for a day
            if (++ticks % 120 == 0)
            {
                forget.Clear();
                foreach (var kv in cells) if (now - kv.Value.days > ForgetDays) forget.Add(kv.Key);
                foreach (var cc in forget) cells.Remove(cc);
            }
        }

        // a chunk brought up to now: its air after the sky, its warmth after its fires
        static void Bring(BlockWorld world, Vector3Int cc, Cell cell, double now)
        {
            double dd = now - cell.days;
            if (dd <= 0.0) { cell.days = now; return; }   // (the clock ran back: nothing to catch up)
            float d = (float)System.Math.Min(dd, 2.0);
            float shut = 1f - Mathf.Clamp01(cell.openness);
            float tau = OpenDays + ShutDays * shut + WaterDays * cell.water;
            cell.open = Mathf.Lerp(cell.open, NaturalSky(world, Centre(cc).y), 1f - Mathf.Exp(-d / tau));
            fires.TryGetValue(cc, out float f);
            float fireTarget = Mathf.Min(MaxHeld, f + cell.lava) * (0.35f + 0.65f * shut);
            float tauH = fireTarget > cell.held ? RiseDays : CoolOpenDays + CoolShutDays * shut;
            cell.held = Mathf.Lerp(cell.held, fireTarget, 1f - Mathf.Exp(-d / tauH));
            cell.days = now;
        }

        // how open, how wet and how much lava: an 8 x 8 x 8 grid of its cells looked at
        static void Survey(BlockWorld world, Vector3Int cc, Cell cell)
        {
            var o = cc * Chunk.Size;
            if (!world.IsChunkLoaded(cc))
            {
                // not loaded: open if its middle is over the ground there, else shut in
                if (cell.openness < 0f)
                {
                    var m = Centre(cc);
                    cell.openness = m.y > world.HighestOpaque(Mathf.FloorToInt(m.x), Mathf.FloorToInt(m.z)) ? 1f : 0f;
                }
                return;
            }
            int air = 0, open = 0, wet = 0, lava = 0;
            for (int ix = 0; ix < 8; ix++)
                for (int iz = 0; iz < 8; iz++)
                {
                    int x = o.x + ix * 4 + 2, z = o.z + iz * 4 + 2;
                    int top = world.HighestOpaque(x, z);
                    for (int iy = 0; iy < 8; iy++)
                    {
                        int y = o.y + iy * 4 + 2;
                        ushort id = world.GetBlockId(new Vector3Int(x, y, z));
                        if (world.IsLiquidId(id)) { if (world.GlowsId(id)) lava++; else wet++; }
                        if (world.IsSolidId(id)) continue;
                        air++;
                        if (y > top) open++;
                    }
                }
            cell.openness = air > 0 ? open / (float)air : 0f;
            cell.water = wet / 512f;
            cell.lava = Mathf.Min(MaxHeld, lava * LavaHeatEach);
        }

        // ------------------------------------------------------------ kept with the world

        /// <summary>A new world, or a kept one opened: its chunks' temperatures as kept (none for a new one).</summary>
        public static void Begin(WorldSave kept)
        {
            cells.Clear();
            tickTimer = 0f;
            lastNow = -1.0; lastForced = null;
            WorldShift = 0f;   // (creative's world warmth isn't kept: don't carry it into the next world)
            if (kept == null) return;
            foreach (var k in kept.chunkHeat)
                cells[k.chunk] = new Cell { open = k.open, held = k.held, openness = k.openness, water = k.water, lava = k.lava, days = k.days };
        }

        /// <summary>Saved with the world: the chunks visited within the last day.</summary>
        public static void Keep(WorldSave s)
        {
            var w = BlockWorld.Instance;
            double now = w != null ? Now(w) : 0.0;
            foreach (var kv in cells)
            {
                var c = kv.Value;
                if (now - c.days > ForgetDays) continue;
                s.chunkHeat.Add(new WorldSave.KeptChunkHeat { chunk = kv.Key, open = c.open, held = c.held, openness = c.openness, water = c.water, lava = c.lava, days = c.days });
            }
        }
    }
}
