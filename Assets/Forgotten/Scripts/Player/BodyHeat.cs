using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Temperature (2026-10-29 15:32, user: "Ok lets start work on a tempature system for the game"; chose: a body and a world
    /// temperature; made by night and day, depth and height, fire / torches / lava, and water and being wet; too cold or too hot
    /// hurts and makes you hungrier, shown on the screen - no gauge).
    ///
    /// Counted in steps since 15:55 (user: "lets change how we trake temp to a new system for symplicity im thinking 7 over all tears
    /// with each cut up in to 3 smaller internal tears"; it was degrees): 21 steps, -10 .. +10, in seven tiers of three -
    ///   Freezing -10..-8 · Cold -7..-5 · Chilly -4..-2 · Comfortable -1..+1 · Warm +2..+4 · Hot +5..+7 · Scorching +8..+10.
    ///
    /// - What you feel (FeltStep) is added up in steps and rounded:
    ///     the world (WorldAt) - out under the sky +1 at midday to -4 at midnight, rain down to -2, fog -1, dimness -0.5, and
    ///       -1 for every 20 blocks over sea level + 16; shut away from the sky (a cave, a house) the earth's own 0, +1 for every
    ///       30 blocks under sea level; in water 3 colder than the earth or air, whichever is colder;
    ///     warmth - a lit campfire up to +5 (out to 6 blocks), a lit torch +1 (out to 3), lava up to +10 (out to 6), a lit torch
    ///       or Burning Plank in your hand +1;
    ///     wet - up to -3 (soaked in water, wetted wading or in the rain; dries slowly, faster by a fire).
    /// - Your body (Step) moves one step towards what you feel at a time: a step every 15 s in the air, every 6 s in water,
    ///   every 8 s warming by a fire.
    /// - Its tier says what happens: Chilly - faint frost round the screen; Cold - more frost, hungrier; Freezing - thick
    ///   frost, hungrier still, and it hurts (a point every 10 s at -8, 6 s at -9, 3 s at -10). Warm - a faint warm tint; Hot -
    ///   an orange glow, hungrier; Scorching - a strong glow, and it hurts the same. A word when the tier changes.
    /// - The seasons (16:46, Calendar): out under the sky, summer (Ember) +2, spring (Thaw) and autumn (Rot) -0.5, winter (Frost) -3,
    ///   eased across the turn of each month; and the sun's hours follow the season's day length.
    /// - The everyday world only ever takes what you feel as far as Cold (-7) or Hot (+7) - even soaked at night, even at lava's
    ///   edge. Freezing and Scorching are kept for special areas (16:37), which add their own pull (SpecialAreaAt) past that.
    /// - Since 2026-10-30 01:54 the worst two everyday steps hurt as well: a point every 20 s at -6 / +6, every 12 s at -7 / +7.
    /// - In creative too, since 2026-10-31 (for testing). Kept with the world (WorldSave version 29: the step, and how wet).
    /// - Chunk temperatures (23:33, ChunkHeat): the world's temperature is now kept chunk by chunk - each chunk's air drifts after the
    ///   sky's (lagging when shut in or wet), and fires warm the chunk they're in over time - and WorldAt reads the chunks round you.
    ///   Your body in turn works on what you carry (CarriedHeat): food spoils faster warm and slower cold, freezes when you're cold,
    ///   fat softens and melts when you're hot, and a burning plank in hand burns down faster cold or wet.
    /// </summary>
    public class BodyHeat : MonoBehaviour
    {
        public static BodyHeat Instance { get; private set; }

        // (2026-10-31 15:28, user: "Lets add 2 adittionol sets of 3 to each end": 33 steps, -16 .. +16, in eleven tiers - Frigid and Deathcold past
        // Freezing, Searing and Infernal past Scorching. The everyday world still stops at -7 / +7; everything past it is for special areas.
        // 15:45, user: "Get rid of death cold and infrenal": the outermost tier each way taken off again - 27 steps, -13 .. +13, nine tiers)
        // (16:00, user: "Lets change frigid to frozen and searing to molten": the outer tiers renamed Frozen and Molten)
        public const int MinStep = -13, MaxStep = 13;
        /// <summary>How far the everyday world can take you: Cold and Hot at most. The two ends - Freezing and Scorching - are kept
        /// for special areas (2026-10-29 16:37, user: "Ok lets reserve the ends for special areas").</summary>
        public const int EverydayMin = -7, EverydayMax = 7;
        /// <summary>Seconds between points of health lost at the worst everyday steps (2026-10-30 01:54): -6 / +6 and -7 / +7.</summary>
        public const float HurtAt6 = 20f, HurtAt7 = 12f;
        /// <summary>
        /// A special area's pull at a point, in steps (0: none there) - added on top of everything else, and allowed past the everyday
        /// limits into Freezing or Scorching. Set by whatever makes such places (none yet), e.g. a frozen hollow or a burning deep.
        /// </summary>
        public static System.Func<BlockWorld, Vector3, float> SpecialAreaAt;
        public enum Tier { Frozen = -4, Freezing = -3, Cold = -2, Chilly = -1, Comfortable = 0, Warm = 1, Hot = 2, Scorching = 3, Molten = 4 }
        static readonly string[] TierNames = { "Frozen", "Freezing", "Cold", "Chilly", "Comfortable", "Warm", "Hot", "Scorching", "Molten" };
        /// <summary>Seconds between points of health lost at each step out from 6 (index 0 is 6 / -6 .. index 7 is 13 / -13): steadily faster,
        /// to a point every 2 s at the very end (2026-10-31 15:28, chose "escalate steadily"; to 13 since 15:45).</summary>
        static readonly float[] HurtEverySeconds = { HurtAt6, HurtAt7, 10f, 8f, 6f, 4f, 3f, 2f };

        /// <summary>The tier a step is in.</summary>
        public static Tier TierOf(int step)
        {
            step = Mathf.Clamp(step, MinStep, MaxStep);
            return step >= -1 && step <= 1 ? Tier.Comfortable : (Tier)(step > 0 ? (step + 1) / 3 : -((-step + 1) / 3));
        }
        public static string NameOf(Tier t) => TierNames[(int)t + 4];

        /// <summary>Your body's step (-13 .. +13; 0 well).</summary>
        public int Step { get; private set; }
        /// <summary>The step of what you feel right now (your body is heading there).</summary>
        public int FeltStep { get; private set; }
        /// <summary>How wet you are, 0 .. 1.</summary>
        public float Wet { get; private set; }
        public Tier BodyTier => TierOf(Step);
        /// <summary>The step what you carry goes by (CarriedHeat): your body's, in every mode. (2026-10-31 00:36, user: "lets make sure creative
        /// food rots and is affected by temp" - creative's carried things got a step of their own; 00:38, "lets also let it affect the body,
        /// creative is used for testing so it needs to be affected by these things" - now the body itself feels it in creative too.)</summary>
        public int ItemStep => Step;
        /// <summary>Waist-deep in water or swimming (not lava).</summary>
        public bool InWater => inWater;
        /// <summary>Your head's under water (not lava).</summary>
        public bool HeadUnder => headUnder;
        /// <summary>What you'd feel if you were dry, in steps (unrounded, unclamped): the world, fires close up and any special area -
        /// the Wet blight cools you in the heat when this is Warm or hotter (2026-10-31).</summary>
        public float DryFeel => worldAir + warmth + special;

        [Tooltip("Seconds for your body to move a step, in the air.")]
        public float airStepSeconds = 15f;
        [Tooltip("The same, in water.")]
        public float waterStepSeconds = 6f;
        [Tooltip("The same, warming by a fire (or lava).")]
        public float fireStepSeconds = 8f;

        PlayerController player;
        PlayerStats stats;
        float sampleTimer, stepTimer, hurtTimer, warmth, rainOn, worldAir, special;
        bool inWater, feetWet, headUnder;
        float frostShown, glowShown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; frost = glow = null; SpecialAreaAt = null; }

        void Awake()
        {
            Instance = this;
            player = GetComponent<PlayerController>();
            stats = GetComponent<PlayerStats>();
            var kept = WorldSave.Pending;
            if (kept != null && kept.hasHeat)
            {
                // (kept as a step since 15:55; the few kept in degrees before that - about 37 - come back well)
                Step = Mathf.Abs(kept.bodyHeat) > MaxStep ? 0 : Mathf.Clamp(Mathf.RoundToInt(kept.bodyHeat), MinStep, MaxStep);
                Wet = Mathf.Clamp01(kept.wet);
                kept.hasHeat = false;
            }
            ChunkHeat.Begin(kept);   // (each chunk's temperature, as kept - 23:33)
            CarriedHeat.Begin();
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Saved with the world.</summary>
        public void Keep(WorldSave s) { s.hasHeat = true; s.bodyHeat = Step; s.wet = Wet; }
        /// <summary>Woken again: well, and dry.</summary>
        public void WakeWell() { Step = 0; Wet = 0f; stepTimer = hurtTimer = 0f; }

        // ------------------------------------------------------------ the world (in steps, unrounded)

        /// <summary>The world's own temperature at p, in steps (unrounded) - no fires close up, no wet. Since 23:33 it's read from the
        /// chunks round p (ChunkHeat): their air (lagging the sky's) where the sky reaches p, the earth's where it doesn't, and the warmth
        /// their fires have built up in them on top.</summary>
        public static float WorldAt(BlockWorld world, Vector3 p)
        {
            if (world == null) return 0f;
            var c = Vector3Int.FloorToInt(p);
            float sky = Chunk.SkyAtWorld(world, c.x, c.y, c.z) / 255f;
            // under the sky: the chunks' air - the sun, the weather, the season, the height, as they've taken it on
            float open = ChunkHeat.OpenAt(world, p);
            // shut in: the earth's steady warmth, warmer the deeper
            float earth = ChunkHeat.EarthAt(world, p.y);
            float air = Mathf.Lerp(earth, open, sky);
            // water: colder than the air over it
            if (world.IsLiquid(c) && !world.GlowsId(world.GetBlockId(c))) air = Mathf.Min(air, earth) - 3f;
            return air + ChunkHeat.HeldAt(world, p);   // (and what the chunks' fires have warmed them by)
        }

        /// <summary>
        /// The temperature at a spot, as a thing lying there would take it on (2026-11-07 00:48, user: "ok droped food does not cook also have fat trun to tallow in heat"):
        /// the world's air there, the warmth of fires, torches and lava round it, kept to the everyday Cold .. Hot as yours is, and any special
        /// area's pull past that - your felt step's sum, without your wetness or your torch.
        /// </summary>
        public static int AirStepAt(BlockWorld world, Vector3 p)
        {
            if (world == null) return 0;
            int everyday = Mathf.Clamp(Mathf.RoundToInt(WorldAt(world, p) + WarmthAt(p) + LavaWarmth(world, p)), EverydayMin, EverydayMax);
            float special = 0f;
            if (SpecialAreaAt != null) { try { special = SpecialAreaAt(world, p); } catch (System.Exception) { special = 0f; } }
            return Mathf.Clamp(everyday + Mathf.RoundToInt(special), MinStep, MaxStep);
        }

        /// <summary>The warmth of lit campfires and torches round p (steps on top of the world's).</summary>
        public static float WarmthAt(Vector3 p)
        {
            float w = 0f;
            if (Campfires.Instance != null) w += Campfires.Instance.WarmthAt(p);
            w += FurnaceStore.WarmthAt(p);   // (a furnace at heat tier 3 or more - 2026-11-08 16:26)
            if (Torches.Instance != null) w += Torches.Instance.WarmthAt(p);
            return w;
        }
        /// <summary>How much of a heat source's warmth reaches d away, out to reach.</summary>
        public static float Falloff(float d, float reach) => d >= reach ? 0f : Mathf.Pow(1f - d / reach, 1.5f);

        // the nearest lava within 6 blocks: its warmth (up to +10)
        static float LavaWarmth(BlockWorld world, Vector3 p)
        {
            const int R = 6;
            var c = Vector3Int.FloorToInt(p);
            float best = R;
            for (int x = -R; x <= R; x++)
                for (int y = -R; y <= R; y++)
                    for (int z = -R; z <= R; z++)
                    {
                        var at = new Vector3Int(c.x + x, c.y + y, c.z + z);
                        ushort id = world.GetBlockId(at);
                        if (!world.IsLiquidId(id) || !world.GlowsId(id)) continue;
                        float d = Vector3.Distance(p, (Vector3)at + Vector3.one * 0.5f);
                        if (d < best) best = d;
                    }
            return 10f * Falloff(best, R);
        }

        // ------------------------------------------------------------ the body

        void Update()
        {
            var world = BlockWorld.Instance;
            if (MainMenu.IsOpen || LoadingScreen.Covering || world == null || world.IsLoading || PlayerStats.Dead) return;
            float dt = Time.deltaTime;
            Vector3 p = transform.position;
            ChunkHeat.Tick(world, p + Vector3.up * 0.9f, dt);   // (the chunks round you kept up to date - in creative too)
            // (creative too since 2026-10-31 00:38: it's for testing, so the body warms, chills, gets hungry and is hurt there as in survival)
            Vector3 mid = p + Vector3.up * 0.9f;

            // what's round you: looked at twice a second
            sampleTimer -= dt;
            if (sampleTimer <= 0f)
            {
                sampleTimer = 0.5f;
                var waist = Vector3Int.FloorToInt(mid);
                var feet = Vector3Int.FloorToInt(p + Vector3.up * 0.2f);
                inWater = (player != null && player.Swimming) || (world.IsLiquid(waist) && !world.GlowsId(world.GetBlockId(waist)));
                feetWet = world.IsLiquid(feet) && !world.GlowsId(world.GetBlockId(feet));
                warmth = WarmthAt(mid) + LavaWarmth(world, mid);
                var inv = Inventory.Instance;
                if (inv != null && (inv.Held.kind == ItemKind.Torch || inv.Held.kind == ItemKind.BurningPlank)) warmth += 1f;
                if (inv != null) warmth += inv.ClothWarmth();   // (the crude fiber cloth worn keeps some in: the four 1.5 steps - 2026-11-12, user: "Lets make crude fiber fabric armor")
                worldAir = WorldAt(world, mid);
                special = 0f;
                if (SpecialAreaAt != null) { try { special = SpecialAreaAt(world, mid); } catch (System.Exception e) { Debug.LogWarning($"[Forgotten] A special area's temperature failed: {e.Message}"); } }
                Vector3 eye = player != null && player.head != null ? player.head.position : p + Vector3.up * 1.5f;
                var ec = Vector3Int.FloorToInt(eye);
                headUnder = world.IsLiquid(ec) && !world.GlowsId(world.GetBlockId(ec));
                rainOn = Chunk.SkyAtWorld(world, ec.x, ec.y, ec.z) > 250 ? Weather.RainAt(world) : 0f;   // (out under the open sky)
                rainOn *= 1f - 0.7f * Snow.FallingAs(world.dayCount + world.timeOfDay);   // (snow wets you much less than rain - 17:03)
            }

            // wet: soaked in water, wetter wading or in the rain, dry slowly - faster by a fire, and (2026-10-31, the Wet blight, user:
            // "heat drys u faster") faster in the heat too: +0.6x for each step the air (and any special area) is over 0 - a Hot day
            // (+5) about 4x, soaked to dry in under 40 s
            if (inWater) Wet = 1f;
            else if (feetWet) Wet = Mathf.Min(1f, Wet + dt / 15f);
            else if (rainOn > 0.01f) Wet = Mathf.Min(1f, Wet + rainOn * dt / 60f);
            else Wet = Mathf.Max(0f, Wet - dt / 150f * (1f + Mathf.Max(0f, warmth) + 0.6f * Mathf.Max(0f, worldAir + special)) * Blights.DryScale);   // (Warm: 1.5x)

            // what you feel - the everyday world kept within Cold .. Hot, a special area able to take it past - and your body a step at a
            // time towards it
            int everyday = Mathf.Clamp(Mathf.RoundToInt(worldAir + warmth - 3f * Wet), EverydayMin, EverydayMax);
            FeltStep = Mathf.Clamp(everyday + Mathf.RoundToInt(special), MinStep, MaxStep);
            if (FeltStep == Step) stepTimer = 0f;
            else
            {
                float every = inWater ? waterStepSeconds : (FeltStep > Step && warmth >= 2f ? fireStepSeconds : airStepSeconds);
                stepTimer += dt;
                if (stepTimer >= every)
                {
                    stepTimer = 0f;
                    var was = BodyTier;
                    int before = Step;
                    Step += FeltStep > Step ? 1 : -1;
                    if (BodyTier != was) Say(was, BodyTier);
                    else if (Mathf.Abs(Step) == 6 && Mathf.Abs(before) == 5 && Inventory.Instance != null)
                        Inventory.Instance.Note(Step < 0 ? "the cold is starting to hurt" : "the heat is starting to hurt");   // (stepped out to -6 / +6)
                }
            }

            // what it does: hungrier when cold or hot; hurts at the far ends
            if (stats != null)
            {
                var t = BodyTier;
                float more = t == Tier.Frozen ? 3f : t == Tier.Freezing ? 2f : t == Tier.Cold ? 1f
                           : t == Tier.Molten ? 1.5f : t == Tier.Scorching ? 1f : t == Tier.Hot ? 0.5f : 0f;
                if (more > 0f) stats.Drain(stats.hungerPerSecond * dt * more);
                // from 6 out either way it hurts (2026-10-30 01:54, user: "lets make -7 -6 and +7 +6 be bad"), and faster each step on - since
                // 2026-10-31 15:28 steadily: 20 s at 6, 12 at 7, then 10, 8, 6, 4, 3, and a point every 2 s at 13 (HurtEverySeconds)
                int far = Mathf.Abs(Step);
                float hurtEvery = far >= 6 ? HurtEverySeconds[Mathf.Min(far, MaxStep) - 6] : 0f;
                if (hurtEvery > 0f)
                {
                    hurtTimer += dt;
                    if (hurtTimer >= hurtEvery) { hurtTimer = 0f; stats.Hurt(1f); }
                }
                else hurtTimer = 0f;
            }

            // and what you carry: warmed or chilled with you (CarriedHeat)
            if (Inventory.Instance != null) CarriedHeat.Tick(this, world, Inventory.Instance, dt);
        }

        // a word when the body's tier changes
        void Say(Tier was, Tier now)
        {
            var inv = Inventory.Instance;
            if (inv == null) return;
            bool warmer = now > was;
            string say;
            switch (now)
            {
                case Tier.Frozen: say = "you're frozen - the cold is in your bones"; break;
                case Tier.Freezing: say = warmer ? "you're warming up - still freezing" : "you're freezing"; break;
                case Tier.Cold: say = warmer ? "you're warming up - still cold" : "you're getting cold"; break;
                case Tier.Chilly: say = warmer ? "you're warming up - just chilly now" : "you're getting chilly"; break;
                case Tier.Comfortable: say = warmer ? "you're warm again" : "you've cooled down"; break;
                case Tier.Warm: say = warmer ? "you're getting warm" : "you're cooling down - just warm now"; break;
                case Tier.Hot: say = warmer ? "you're getting hot" : "you're cooling down - still hot"; break;
                case Tier.Scorching: say = warmer ? "you're scorching" : "you're cooling a little - still scorching"; break;
                default: say = "you're molten with heat - your skin blisters"; break;   // (Molten)
            }
            inv.Note(say);
        }

        // ------------------------------------------------------------ on the screen

        static Texture2D frost, glow;

        // frost round the edges: clear in the middle, patchy ice gathering towards the sides and thickest in the corners, crazed with
        // little bright cracks
        static Texture2D Frost()
        {
            if (frost != null) return frost;
            const int N = 256;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f;
                    float edge = Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 0.55f + new Vector2(u, v).magnitude * 0.45f;
                    float n = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.6f + Mathf.PerlinNoise(x * 0.13f + 40f, y * 0.13f + 7f) * 0.4f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1.05f, edge + (n - 0.5f) * 0.45f));
                    float fine = Mathf.PerlinNoise(x * 0.09f + 100f, y * 0.09f + 100f);
                    float crack = Mathf.Abs(fine - 0.5f) < 0.018f ? 1f : 0f;
                    float b = 0.82f + 0.18f * n + 0.15f * crack;
                    a = Mathf.Clamp01(a * (0.75f + 0.25f * n) + crack * a * 0.5f);
                    px[y * N + x] = new Color32((byte)(Mathf.Clamp01(b * 0.86f) * 255f), (byte)(Mathf.Clamp01(b * 0.94f) * 255f), (byte)(Mathf.Clamp01(b) * 255f), (byte)(a * 255f));
                }
            frost = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Frost", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            frost.SetPixels32(px); frost.Apply();
            return frost;
        }
        // heat: a soft red-orange closing in from the edges
        static Texture2D Glow()
        {
            if (glow != null) return glow;
            const int N = 128;
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f;
                    float r = new Vector2(u, v).magnitude;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, r));
                    px[y * N + x] = new Color32(255, (byte)(90 + 60 * (1f - a)), 30, (byte)(a * 255f));
                }
            glow = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Heat Glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            glow.SetPixels32(px); glow.Apply();
            return glow;
        }

        // how strongly each step shows: nothing until past 5 either way (2026-10-31 02:09, user: "lets have the heat and cold screen effect only
        // happen past 5 on both ends" - so it comes with the steps that hurt, -6 / +6 and beyond; it was from +-2), then more each step - 0.35
        // at 6, 1 at the far end
        static float Strength(int step) => Mathf.Abs(step) <= 5 ? 0f : Mathf.Lerp(0.35f, 1f, (Mathf.Abs(step) - 6) / 7f);   // (to 1 at the far end, 13)

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || PlayerStats.Dead || MainMenu.IsOpen) return;
            // (eased towards the step's strength, so a step's change fades in and out)
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 2f);
            frostShown = Mathf.Lerp(frostShown, Step < 0 ? Strength(Step) : 0f, k);
            glowShown = Mathf.Lerp(glowShown, Step > 0 ? Strength(Step) : 0f, k);
            if (frostShown <= 0.005f && glowShown <= 0.005f) return;
            GUI.depth = -15;
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            if (frostShown > 0.005f)
            {
                GUI.color = new Color(0.55f, 0.7f, 0.9f, 0.1f * frostShown);   // (the world gone a little blue)
                GUI.DrawTexture(all, Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, frostShown);
                GUI.DrawTexture(all, Frost(), ScaleMode.StretchToFill, true);
            }
            if (glowShown > 0.005f)
            {
                float beat = 0.85f + 0.15f * Mathf.Sin(Time.time * 3.1f);
                GUI.color = new Color(1f, 0.55f, 0.2f, 0.08f * glowShown);
                GUI.DrawTexture(all, Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.75f * glowShown * beat));
                GUI.DrawTexture(all, Glow(), ScaleMode.StretchToFill, true);
            }
            GUI.color = Color.white;
        }
    }
}
