using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>One kind of weather a day can have.</summary>
    public class WeatherKind
    {
        /// <summary>Its name in code (lowercase), and as it's written in the game.</summary>
        public string id, name;
        /// <summary>How likely it is, against the others (each day's weather is one of them, weighted by this).</summary>
        public float weight = 1f;
        /// <summary>How overcast it is: 0 clear, 1 a low grey lid of cloud over everything (BlockWorld's
        /// Weather settings say what that looks like: the sun's light, the sky, the fog, the clouds).</summary>
        public float dim;
        /// <summary>How hard it rains: 0 dry, 1 a downpour (see Rain).</summary>
        public float rain;
        /// <summary>How thick the fog is: 0 none (just the wall far out, as always), 1 a blind fog -
        /// the wall a few blocks off and everything nearer fading into it (BlockWorld's Weather: fog settings).</summary>
        public float fog;
    }

    /// <summary>
    /// The weather. Each day has one kind of weather, from sunrise to the next sunrise, chosen from
    /// the world's seed and the day - so a world always has the same weather on the same day (kept
    /// worlds and friends joining one see the same), and nothing needs saving. A world's first day is
    /// always a Bright Day.
    ///
    ///  - Bright Day: the world as it has always been - clear, the sun and moon out, the clouds and
    ///    fog as they are. It changes nothing.
    ///  - Dim Day: overcast. A low grey lid of cloud: the sun a pale smudge behind it, its light weak,
    ///    flat and cold (shadows faint), the sky and fog grey, the clouds heavy and dark, everything a
    ///    little gloomier and drained of colour; by night the moon and stars mostly hidden.
    ///  - Rain Days, overcast and raining, in three strengths: Drizzle (a fine thin rain), Rain Day,
    ///    and Downpour (rain coming down in sheets). The rain only falls where the sky's open above
    ///    - not under a roof, not underground (see Rain).
    ///  - Fog Days, the fog wall closed in round you, in three thicknesses: Misty Day (a pale haze, the
    ///    far land lost), Foggy Day (grey, close), and Blind Fog (a few blocks and then nothing).
    /// The change from one day's weather to the next comes on over the hour or so before sunrise.
    /// </summary>
    /// <summary>
    /// Snow (2026-10-29 17:03, user: "Lets do snow"). In the cold of the year what falls is snow, not rain (FallingAs: all of it in
    /// Frost, none in the rest, eased across the turn of the month). It lies on open ground (Cover, 0 .. 1): building up while it
    /// snows - a day of steady snow lays about two thirds of a cover - and going again when the days warm (spring's midday sun) or
    /// rain falls on it. Worked out from the weather itself (the days since the start of the last winter, two hours at a time), so
    /// it needs nothing kept with the world and is the same for everyone. The blocks' shaders draw it (_SnowCover, set by BlockWorld):
    /// patches of white on the tops of blocks under the open sky, thickening to a whole cover. Rain draws the falling flakes.
    /// </summary>
    public static class Snow
    {
        /// <summary>How much of what falls is snow at this moment (days: dayCount + timeOfDay): 1 in winter, 0 the rest of the year.</summary>
        public static float FallingAs(float days) => Mathf.Clamp01((-1f - Calendar.SeasonWarmth(days)) / 1.5f);
        /// <summary>Is what's falling now snow (more than half of it)?</summary>
        public static bool IsSnowing(BlockWorld w) => w != null && FallingAs(w.dayCount + w.timeOfDay) > 0.5f;

        static float cachedAt = -1000f, cached;
        static int cachedSeed;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cachedAt = -1000f; cached = 0f; }

        /// <summary>How much snow lies on open ground now (0 none - 1 a whole cover).</summary>
        public static float Cover(BlockWorld w)
        {
            if (w == null || w.generator == null) return 0f;
            float now = w.dayCount + w.timeOfDay;
            int seed = w.generator.seed;
            if (seed == cachedSeed && now >= cachedAt && now - cachedAt < 1f / 96f) return cached;   // (worked out again every quarter hour)
            const float Back = 40f, Step = 1f / 12f;
            float cover = 0f;
            for (float t = Mathf.Max(0f, now - Back); t < now; t += Step)
            {
                float fall = Weather.RainAtTime(seed, t), asSnow = FallingAs(t);
                cover += fall * asSnow * 1.2f * Step;
                // warmth out under the sky (as BodyHeat has it, without the weather): midday in spring melts it, rain washes it away
                int d = Mathf.FloorToInt(t);
                float sunUp = Mathf.Sin((Calendar.SunPhase(d, t - d) - 0.25f) * Mathf.PI * 2f);
                float warm = Calendar.SeasonWarmth(t) - 1.5f + 2.5f * sunUp;
                if (warm > -0.5f) cover -= (warm + 0.5f) * 0.35f * Step;
                cover -= fall * (1f - asSnow) * 0.8f * Step;
                cover = Mathf.Clamp01(cover);
            }
            cachedAt = now; cachedSeed = seed; cached = cover;
            return cover;
        }

        /// <summary>The day's weather as it's called when it falls as snow: "light snow", "snowfall", "blizzard" (null: not snow).</summary>
        public static string NameFor(WeatherKind k, float days)
        {
            if (k == null || k.rain <= 0f || FallingAs(days) <= 0.5f) return null;
            return k.rain < 0.4f ? "Light Snow" : k.rain < 0.8f ? "Snowfall" : "Blizzard";
        }
    }

    public static class Weather
    {
        public static readonly WeatherKind BrightDay = new WeatherKind { id = "bright_day", name = "Bright Day", weight = 0.2f, dim = 0f };
        public static readonly WeatherKind DimDay = new WeatherKind { id = "dim_day", name = "Dim Day", weight = 0.42f, dim = 1f };
        // rain, in three strengths (about 23 days in 100 between them, the hardest the rarest)
        public static readonly WeatherKind Drizzle = new WeatherKind { id = "drizzle", name = "Drizzle", weight = 0.11f, dim = 0.85f, rain = 0.22f };
        public static readonly WeatherKind RainDay = new WeatherKind { id = "rain_day", name = "Rain Day", weight = 0.08f, dim = 1f, rain = 0.55f };
        public static readonly WeatherKind Downpour = new WeatherKind { id = "downpour", name = "Downpour", weight = 0.04f, dim = 1f, rain = 1f };
        // fog, in three thicknesses (about 15 days in 100 between them, the thickest the rarest)
        public static readonly WeatherKind MistyDay = new WeatherKind { id = "misty_day", name = "Misty Day", weight = 0.07f, dim = 0.5f, fog = 0.35f };
        public static readonly WeatherKind FoggyDay = new WeatherKind { id = "foggy_day", name = "Foggy Day", weight = 0.05f, dim = 0.75f, fog = 0.7f };
        public static readonly WeatherKind BlindFog = new WeatherKind { id = "blind_fog", name = "Blind Fog", weight = 0.03f, dim = 0.9f, fog = 1f };

        /// <summary>Creative's weather (2026-10-30, the inventory's WORLD tablet, user: "lets add weather controls to the world tablet"): a kind
        /// held whatever the day (null: as the day has it). It takes over at once, with no easing; not kept with the world.</summary>
        public static WeatherKind Forced;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetForced() { Forced = null; }

        /// <summary>Every kind of weather there is.</summary>
        public static readonly WeatherKind[] Kinds = { BrightDay, DimDay, Drizzle, RainDay, Downpour, MistyDay, FoggyDay, BlindFog };

        /// <summary>Of a weather day, the part (0 - 1) over which the next day's weather comes on:
        /// its last tenth - about an hour and a half of the world's day before sunrise.</summary>
        public const float ChangeOver = 0.1f;

        /// <summary>How overcast it is right now in this world (0 - 1): today's weather, easing into
        /// tomorrow's over the end of the night.</summary>
        public static float DimnessAt(BlockWorld w) => Blend(w, 0);
        /// <summary>How hard it's raining right now (0 - 1), eased from one day's to the next the same way.</summary>
        public static float RainAt(BlockWorld w) => Blend(w, 1);
        /// <summary>How thick the fog is right now (0 - 1), eased the same way.</summary>
        public static float FogAt(BlockWorld w) => Blend(w, 2);

        static float Of(WeatherKind k, int what) => what == 0 ? k.dim : what == 1 ? k.rain : k.fog;

        static float Blend(BlockWorld w, int what) => w == null || w.generator == null ? 0f : BlendAt(w.generator.seed, w.dayCount + w.timeOfDay, what);
        /// <summary>How hard it's raining (or snowing) at any moment (days: dayCount + timeOfDay) of a world from this seed.</summary>
        public static float RainAtTime(int seed, float days) => BlendAt(seed, days, 1);

        static float BlendAt(int seed, float days, int what)
        {
            if (Forced != null) return Of(Forced, what);   // (creative's weather, held)
            float pos = days - 0.25f;
            int day = Mathf.FloorToInt(pos);
            float into = pos - day;
            var k0 = For(seed, day);
            float today = Of(k0, what);
            if (into < 1f - ChangeOver) return today;
            var k1 = For(seed, day + 1);
            float tomorrow = Of(k1, what);
            return Mathf.Lerp(today, tomorrow, Mathf.SmoothStep(0f, 1f, (into - (1f - ChangeOver)) / ChangeOver));
        }

        /// <summary>The weather's day: which day's weather it is now (it turns over at sunrise, 6 in the morning).</summary>
        public static int DayOf(BlockWorld w) => w == null ? 0 : Mathf.FloorToInt(w.dayCount + w.timeOfDay - 0.25f);

        /// <summary>The weather of a weather day in a world grown from this seed.</summary>
        public static WeatherKind For(int seed, int day)
        {
            // a world's first day (and the early hours before its first sunrise) is always a Bright Day
            if (day <= 0) return BrightDay;
            if (Kinds.Length == 1) return Kinds[0];
            // (each kind's odds as the season has them - 2026-10-29: Calendar's months)
            int month = Calendar.Month(day);
            float total = 0f;
            for (int i = 0; i < Kinds.Length; i++) total += Odds(i, month);
            if (total <= 0f) return Kinds[0];
            // (a number from the seed and the day, the same every time: 0 - 1)
            uint h = (uint)seed * 0x9E3779B1u ^ (uint)day * 0x85EBCA77u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            float pick = (h & 0xFFFFFF) / (float)0x1000000 * total;
            for (int i = 0; i < Kinds.Length; i++)
            {
                pick -= Odds(i, month);
                if (pick < 0f) return Kinds[i];
            }
            return Kinds[Kinds.Length - 1];
        }

        // ---- the seasons' weather (2026-10-29 16:46, user: "Also lets set up sesions too" - chose that they change the weather's odds):
        // each kind's weight times its month's share. Spring (Thaw) showery; summer (Ember) bright, a few downpours; autumn (Rot) grey,
        // wet and misty; winter (Frost) dim and foggy, little rain. In Kinds' order: bright, dim, drizzle, rain, downpour, misty, foggy,
        // blind fog
        static readonly float[][] SeasonOdds =
        {
            new[] { 1f,   1f,   1.6f, 1.5f, 1.2f, 1.2f, 1f,   0.8f },   // Thaw (spring)
            new[] { 2.2f, 0.8f, 0.6f, 0.5f, 0.9f, 0.5f, 0.4f, 0.3f },   // Ember (summer)
            new[] { 0.7f, 1.2f, 1.4f, 1.4f, 1.2f, 1.6f, 1.6f, 1.3f },   // Rot (autumn)
            new[] { 0.6f, 1.3f, 1.5f, 1.3f, 0.6f, 1.2f, 1.3f, 1.5f },   // Frost (winter) - its rain falls as snow (Snow), so more of it since 17:03
        };
        static float Odds(int kind, int month)
        {
            float w = Mathf.Max(0f, Kinds[kind].weight);
            var row = SeasonOdds[Mathf.Clamp(month, 0, SeasonOdds.Length - 1)];
            return kind < row.Length ? w * row[kind] : w;
        }

        /// <summary>The weather now, in the world being played (Bright Day if there's none).</summary>
        public static WeatherKind Now
        {
            get
            {
                var w = BlockWorld.Instance;
                if (Forced != null) return Forced;   // (creative's weather, held)
                return w == null || w.generator == null ? BrightDay : For(w.generator.seed, DayOf(w));
            }
        }
    }
}
