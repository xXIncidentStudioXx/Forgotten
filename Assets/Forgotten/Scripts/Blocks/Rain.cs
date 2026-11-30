using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The rain, on Rain Days (Weather: Drizzle, Rain Day, Downpour): thin grey streaks falling round
    /// you, as many as the day's rain is hard, slanting a little in a wind that shifts from day to day.
    ///
    /// It falls only where the sky's open: each streak is let go when it comes down to the top of its
    /// column (the highest block that shuts out the sky - a roof, the ground, water), so it doesn't
    /// rain under a roof, in a cave or underground, and from inside you see it falling past the door.
    /// It's dim at night like everything else (lit by how much day there is). One particle system that
    /// follows the camera; made by itself when a scene loads.
    ///
    /// In winter it falls as snow (2026-10-29 17:03, user: "Lets do snow" - Snow.IsSnowing): soft white flakes, a third as many,
    /// drifting down slowly and wandering as they come, let go at the tops of their columns the same way.
    /// </summary>
    public class Rain : MonoBehaviour
    {
        /// <summary>How many streaks a second at the hardest rain (a Downpour).</summary>
        public const float MaxRate = 2600f;
        const float Fall = 17f, Above = 14f, Across = 34f, Life = 2f;

        ParticleSystem ps;
        ParticleSystem.Particle[] drops;
        Material mat;
        Texture2D streak, flake;
        float shownRain = -1f;
        int mode = -1;   // 0 rain, 1 snow (as it's set up now)
        /// <summary>Snowflakes a second at the hardest snow, and how fast they fall (blocks a second).</summary>
        const float SnowRateShare = 0.33f, SnowFall = 1.9f, SnowAbove = 9f, SnowLife = 6f;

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
            if (FindAnyObjectByType<Rain>() != null) return;
            new GameObject("Rain").AddComponent<Rain>();
        }

        void Awake()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 5f;
            main.startLifetime = Life;
            main.startSpeed = 0f;
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(MaxRate * Life * 1.1f);
            main.gravityModifier = 0f;
            main.startColor = Color.white;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Across, 0.5f, Across);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            // (all three in the same mode - two constants - as the particle system needs)
            vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.y = new ParticleSystem.MinMaxCurve(-Fall * 1.08f, -Fall * 0.92f);
            vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.045f;
            r.lengthScale = 1f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 0f;
            var shader = Shader.Find("Sprites/Default");   // (kept in builds: see KeepShadersInBuild)
            if (shader != null)
            {
                mat = new Material(shader) { name = "Rain" };
                mat.mainTexture = streak = Streak();
                r.sharedMaterial = mat;
            }
            drops = new ParticleSystem.Particle[main.maxParticles];
        }

        void OnDestroy()
        {
            if (mat != null) Destroy(mat);
            if (streak != null) Destroy(streak);
            if (flake != null) Destroy(flake);
        }

        // a soft thin streak: brightest down its middle, fading at the ends
        static Texture2D Streak()
        {
            const int W = 4, H = 32;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Rain Streak", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float across = 1f - Mathf.Abs((x + 0.5f) / W * 2f - 1f);
                    float along = Mathf.Sin((y + 0.5f) / H * Mathf.PI);
                    px[y * W + x] = new Color(1f, 1f, 1f, across * along);
                }
            t.SetPixels(px);
            t.Apply(false);
            return t;
        }

        // a snowflake: a soft round blob, a brighter middle
        static Texture2D Flake()
        {
            const int N = 8;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Snowflake", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - r) * Mathf.Clamp01(1.3f - r));
                }
            t.SetPixels(px);
            t.Apply(false);
            return t;
        }

        // rain or snow: the particles set up for one or the other
        void SetMode(int m)
        {
            mode = m;
            bool snow = m == 1;
            var main = ps.main;
            main.startLifetime = snow ? SnowLife : Life;
            main.startSize = snow ? new ParticleSystem.MinMaxCurve(0.045f, 0.085f) : new ParticleSystem.MinMaxCurve(0.025f, 0.04f);
            var noise = ps.noise;
            noise.enabled = snow;   // (flakes wander as they fall)
            if (snow) { noise.strength = 0.7f; noise.frequency = 0.35f; noise.scrollSpeed = 0.25f; noise.quality = ParticleSystemNoiseQuality.Low; }
            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = snow ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
            if (mat != null)
            {
                if (snow && flake == null) flake = Flake();
                mat.mainTexture = snow ? flake : streak;
            }
            shownRain = -1f;   // (the wind and colour set again)
        }

        void LateUpdate()
        {
            var world = BlockWorld.Instance;
            var cam = Camera.main;
            float rain = world != null && !world.IsLoading && !MainMenu.IsOpen ? Weather.RainAt(world) : 0f;
            if (cam == null || world == null) rain = 0f;
            bool snowing = Snow.IsSnowing(world);
            if (mode != (snowing ? 1 : 0)) SetMode(snowing ? 1 : 0);

            var emission = ps.emission;
            emission.rateOverTime = rain * MaxRate * (snowing ? SnowRateShare : 1f);
            if (rain > 0.001f && !ps.isPlaying) ps.Play();
            if (rain <= 0.001f && ps.isPlaying && ps.particleCount == 0) ps.Stop();
            if (cam == null || world == null) return;

            // round the camera, up in the sky over it
            var at = cam.transform.position;
            transform.SetPositionAndRotation(new Vector3(at.x, at.y + (snowing ? SnowAbove : Above), at.z), Quaternion.identity);

            // the wind: a slant, different each day, harder in harder rain
            if (Mathf.Abs(rain - shownRain) > 0.01f || Time.frameCount % 60 == 0)
            {
                shownRain = rain;
                int day = Weather.DayOf(world);
                float ang = Hash01(world.generator.seed, day) * Mathf.PI * 2f, strength = Mathf.Lerp(0.5f, 4.5f, rain) * (snowing ? 0.35f : 1f);
                var vel = ps.velocityOverLifetime;
                float wx = Mathf.Cos(ang) * strength, wz = Mathf.Sin(ang) * strength;
                float fall = snowing ? SnowFall : Fall;
                vel.x = new ParticleSystem.MinMaxCurve(wx * 0.9f, wx * 1.1f);
                vel.y = new ParticleSystem.MinMaxCurve(-fall * (snowing ? 1.25f : 1.08f), -fall * (snowing ? 0.75f : 0.92f));
                vel.z = new ParticleSystem.MinMaxCurve(wz * 0.9f, wz * 1.1f);
                // pale grey rain (white snow), dim at night and as the light goes
                float light = Mathf.Lerp(0.12f, 1f, world.DayAmount);
                var main = ps.main;
                main.startColor = snowing ? new Color(0.92f * light, 0.94f * light, 0.97f * light, Mathf.Lerp(0.6f, 0.85f, rain))
                                          : new Color(0.72f * light, 0.75f * light, 0.8f * light, Mathf.Lerp(0.22f, 0.4f, rain));
            }

            // each streak let go where it comes down to the top of its column (a roof, the ground, water)
            int n = ps.GetParticles(drops);
            bool changed = false;
            for (int i = 0; i < n; i++)
            {
                var p = drops[i].position;
                int top = world.ColumnTop(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
                if (p.y < top + 1f) { drops[i].remainingLifetime = 0f; changed = true; }
            }
            if (changed) ps.SetParticles(drops, n);
        }

        static float Hash01(int seed, int day)
        {
            uint h = (uint)seed * 0x27D4EB2Du ^ (uint)day * 0x165667B1u;
            h ^= h >> 15; h *= 0x85EBCA6Bu; h ^= h >> 13;
            return (h & 0xFFFF) / 65536f;
        }
    }
}
