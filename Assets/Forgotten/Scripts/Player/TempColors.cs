using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The temperature colours, one for each of the seven tiers (2026-10-31 02:01, user: "lets make the creative menus use the temp colors we
    /// use here as weel" - the Temperature Lab artifact's palette, its dark theme, the one drawn on dark ground): Freezing deep blue, Cold blue,
    /// Chilly pale blue, Comfortable sage, Warm amber, Hot orange, Scorching ember red. Used by creative's thermostat and the WORLD tablet's
    /// calendar.
    /// </summary>
    public static class TempColors
    {
        static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);

        /// <summary>Frozen, Freezing, Cold, Chilly, Comfortable, Warm, Hot, Scorching, Molten. (Past Freezing and Scorching since 2026-10-31:
        /// Frozen indigo, Molten deep crimson.)</summary>
        public static readonly Color[] ByTier =
        {
            Hex(0x2b3f80), Hex(0x3d6aa3), Hex(0x5a8cc0), Hex(0x93b6d2), Hex(0x8c9a73),
            Hex(0xd29a5e), Hex(0xd0703a), Hex(0xb43d1c), Hex(0x8a1f1a),
        };

        /// <summary>The colour of a step's tier.</summary>
        public static Color Of(int step) => ByTier[(int)BodyHeat.TierOf(step) + 4];
        /// <summary>The same for a temperature in steps, rounded.</summary>
        public static Color OfSteps(float steps) => Of(Mathf.RoundToInt(steps));

        /// <summary>
        /// A day's average out under the open sky at sea level, dry, as the Temperature Lab's calendar works it out: the sun over the season's
        /// day length (its mean, -1.5 + 2.5 x (2/pi) x (2 x daylight - 1)), the season, that day's own weather (or the one held), and creative's
        /// world warmth - kept to the everyday -7 .. +7, so it's what you'd feel.
        /// </summary>
        public static float DayAverage(BlockWorld w, int day)
        {
            float mid = day + 0.5f;
            float d = Mathf.Clamp(Calendar.Daylight(mid), 0.1f, 0.9f);
            float sun = -1.5f + 2.5f * (2f / Mathf.PI) * (2f * d - 1f);
            var k = Weather.Forced ?? (w != null && w.generator != null ? Weather.For(w.generator.seed, day) : null);
            float weather = k == null ? 0f : -2f * k.rain - k.fog - 0.5f * k.dim;
            return Mathf.Clamp(sun + Calendar.SeasonWarmth(mid) + weather + ChunkHeat.WorldShift, BodyHeat.EverydayMin, BodyHeat.EverydayMax);
        }
    }
}
