using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The world's calendar, counted from the days the world has seen (BlockWorld.dayCount, which
    /// turns over at midnight and is kept with the world): thirty days to a month, four months to
    /// a year - Thaw, Ember, Rot and Frost - so a year is 120 days (120 hours of play, at an hour a day).
    /// A world begins on the first day of Thaw, in its first year.
    /// </summary>
    public static class Calendar
    {
        public const int DaysPerMonth = 30, MonthsPerYear = 4, DaysPerYear = DaysPerMonth * MonthsPerYear;
        public static readonly string[] MonthNames = { "Thaw", "Ember", "Rot", "Frost" };

        /// <summary>The day of the month, 1 - 30.</summary>
        public static int DayOfMonth(int dayCount) => Mathf.Max(0, dayCount) % DaysPerMonth + 1;
        /// <summary>The month, 0 - 3 (an index into MonthNames).</summary>
        public static int Month(int dayCount) => Mathf.Max(0, dayCount) / DaysPerMonth % MonthsPerYear;
        /// <summary>The year, from 1.</summary>
        public static int Year(int dayCount) => Mathf.Max(0, dayCount) / DaysPerYear + 1;

        public static string MonthName(int dayCount) => MonthNames[Month(dayCount)];

        /// <summary>The date written out: "day 12 of Ember, year 1".</summary>
        public static string Date(int dayCount) => "day " + DayOfMonth(dayCount) + " of " + MonthName(dayCount) + ", year " + Year(dayCount);

        // ---- the seasons (2026-10-29 16:46, user: "Also lets set up sesions too"; chose: by month - "There are 4 mounths in the game
        // year" - changing the temperature, the day's length, the weather's odds and the look of the world, with a word when one turns).
        // Each month is a season: Thaw the spring, Ember the summer, Rot the autumn, Frost the winter. What a season does holds through
        // its month and eases into the next over the three days either side of the turn (Seasonal), so nothing jumps.
        public static readonly string[] SeasonNames = { "spring", "summer", "autumn", "winter" };
        /// <summary>The season's name ("winter") for the month dayCount is in.</summary>
        public static string SeasonName(int dayCount) => SeasonNames[Month(dayCount)];

        /// <summary>A month's value at a moment (days, with the time of day: dayCount + timeOfDay), eased into the next month's over the three
        /// days either side of the turn.</summary>
        public static float Seasonal(float days, float[] byMonth)
        {
            days = Mathf.Max(0f, days);
            int m = Mathf.FloorToInt(days / DaysPerMonth) % MonthsPerYear;
            float p = days % DaysPerMonth;
            const float Ease = 3f;
            if (p < Ease && days >= DaysPerMonth) return Mathf.Lerp(byMonth[(m + MonthsPerYear - 1) % MonthsPerYear], byMonth[m], Mathf.SmoothStep(0f, 1f, (p + Ease) / (2f * Ease)));
            if (p > DaysPerMonth - Ease) return Mathf.Lerp(byMonth[m], byMonth[(m + 1) % MonthsPerYear], Mathf.SmoothStep(0f, 1f, (p - (DaysPerMonth - Ease)) / (2f * Ease)));
            return byMonth[m];
        }

        /// <summary>How much of the day the sun is up (0.5: twelve hours): long in summer, short in winter.</summary>
        // (2026-10-30 21:21, user: "Lets make days longer 60min daytime 30 min night": two thirds of the day light in spring and autumn - 60
        // minutes of a 90-minute day - summer longer (0.75: 67.5 min light, 22.5 dark), winter shorter (0.58: 52.5 light, 37.5 dark); it was
        // 0.5, 0.62, 0.5, 0.38 of an hour-long day)
        static readonly float[] DaylightByMonth = { 0.6667f, 0.75f, 0.6667f, 0.5833f };
        public static float Daylight(float days) => Seasonal(days, DaylightByMonth);

        /// <summary>
        /// Where the sun is in its round at this time of day (0.25 rising, 0.5 at its highest, 0.75 setting, 0 / 1 lowest at midnight),
        /// with the day's length the season's: noon stays at midday and midnight at midnight, the hours of light stretched or squeezed
        /// between. BlockWorld moves the sun by it; at the equinoxes it's just the time of day.
        /// </summary>
        public static float SunPhase(int dayCount, float timeOfDay)
        {
            float d = Mathf.Clamp(Daylight(dayCount + timeOfDay), 0.1f, 0.9f);
            float rise = 0.5f - d * 0.5f, set = 0.5f + d * 0.5f;
            if (timeOfDay >= rise && timeOfDay <= set) return 0.25f + 0.5f * (timeOfDay - rise) / d;
            float into = Mathf.Repeat(timeOfDay - set, 1f);
            return Mathf.Repeat(0.75f + 0.5f * into / (1f - d), 1f);
        }

        /// <summary>The season's pull on the temperature out under the sky (BodyHeat's steps): summer warmer, winter colder.</summary>
        // (2026-10-30 03:54, user: "lets make shure frost get cold enuf for it to be a problem during the day and ember get hot enuf for it
        // to be a problem during the day": Frost -7.5, so even a clear midday out in the open is -6 and hurts, and Ember +5.5, so a clear
        // midday is +6 and hurts - shelter, shade and water are the answers; it was summer +2, winter -3)
        // (03:57, user: "lets make shure thaw is on avrage comfortable": Thaw +2.25, so its day averages 0 - chilly nights, warm afternoons; it was -0.5)
        static readonly float[] WarmthByMonth = { 2.25f, 5.5f, -0.5f, -7.5f };
        public static float SeasonWarmth(float days) => Seasonal(days, WarmthByMonth);

        /// <summary>What green things turn towards (the blocks' shaders, _SeasonColor): rgb the colour, a how far - fresh in spring, a
        /// little yellowed in summer, orange and brown in autumn, dead grey-brown in winter.</summary>
        static readonly float[] TintR = { 0.45f, 0.62f, 0.86f, 0.6f }, TintG = { 0.75f, 0.72f, 0.48f, 0.56f },
                                TintB = { 0.3f, 0.22f, 0.14f, 0.48f }, TintA = { 0f, 0.35f, 0.72f, 0.65f };
        public static Vector4 FoliageTint(float days) =>
            new Vector4(Seasonal(days, TintR), Seasonal(days, TintG), Seasonal(days, TintB), Seasonal(days, TintA));

    }

    /// <summary>
    /// The day tracker: the date written across the top of the screen for a few seconds - in the
    /// Forgotten script at first, turning back into letters as it does - when you come into a world,
    /// and again each sunrise (with the new month named, on the first day of one). It's always on
    /// the pause screen too. Made by itself when a scene loads.
    /// </summary>
    public class DayTracker : MonoBehaviour
    {
        const float FadeIn = 1f, Hold = 5.5f, FadeOut = 1.5f, Sunrise = 0.25f;

        string line = "";
        float shownAt = -100f;
        long lastSunrise = long.MinValue;   // (the last sunrise seen: days since the world began, counted at 6 in the morning)
        bool greeted;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            Make();
        }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Make();
        static void Make()
        {
            if (FindAnyObjectByType<DayTracker>() != null) return;
            new GameObject("Day Tracker").AddComponent<DayTracker>();
        }

        // in a world, playing (not behind the title, not loading)
        static bool Playing(BlockWorld w) => w != null && !w.IsLoading && !MainMenu.IsOpen && !LoadingScreen.Covering;

        void Update()
        {
            var w = BlockWorld.Instance;
            if (w == null) return;
            long sunrise = (long)Mathf.Floor(w.dayCount + w.timeOfDay - Sunrise);
            if (!Playing(w)) { if (!greeted) lastSunrise = sunrise; return; }
            if (!greeted)
            {
                // just come into the world: where it is in the year
                greeted = true;
                lastSunrise = sunrise;
                Show(Calendar.Date(w.dayCount) + ", " + Calendar.SeasonName(w.dayCount) + WeatherNote);   // (the season too, 16:46)
                return;
            }
            if (sunrise > lastSunrise)
            {
                lastSunrise = sunrise;
                if (sunrise + 1 < w.dayCount) return;   // (the clock jumped days ahead: not every one of them)
                int day = w.dayCount;
                // (the first of a month: its season comes in with it - 2026-10-29 16:46)
                Show((Calendar.DayOfMonth(day) == 1 ? "the month of " + Calendar.MonthName(day) + " begins, and " + Calendar.SeasonName(day) + " with it  -  " + Calendar.Date(day) : Calendar.Date(day)) + WeatherNote);
            }
            else if (sunrise < lastSunrise) lastSunrise = sunrise;   // (the clock was turned back)
        }

        void Show(string text) { line = text; shownAt = Time.unscaledTime; }

        /// <summary>The day's weather, after the date: "  -  bright day".</summary>
        public static string WeatherNote
        {
            get
            {
                var w = BlockWorld.Instance;
                string snow = w != null ? Snow.NameFor(Weather.Now, w.dayCount + w.timeOfDay) : null;   // (falling as snow in winter - 17:03)
                return "  -  " + (snow ?? Weather.Now.name).ToLowerInvariant();
            }
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || line.Length == 0) return;
            float age = Time.unscaledTime - shownAt;
            if (age > FadeIn + Hold + FadeOut || !Playing(BlockWorld.Instance)) return;
            float a = age < FadeIn ? age / FadeIn : age < FadeIn + Hold ? 1f : 1f - (age - FadeIn - Hold) / FadeOut;
            a = Mathf.Clamp01(a);
            float u = HudSize.ScreenUnit(Screen.height) * HudSize.Scale;
            if (style == null) style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, font = ForgottenScript.Font };
            style.fontSize = Mathf.RoundToInt(30f * u);
            string shown = ForgottenScript.Show(line, age);
            var r = new Rect(0f, Mathf.Round(70f * u), Screen.width, Mathf.Round(44f * u));
            float o = Mathf.Max(1f, Mathf.Round(2f * u));
            var was = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * a);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), shown, style);
            GUI.color = new Color(0.82f, 0.79f, 0.72f, a);
            GUI.Label(r, shown, style);
            GUI.color = was;
        }
    }
}
