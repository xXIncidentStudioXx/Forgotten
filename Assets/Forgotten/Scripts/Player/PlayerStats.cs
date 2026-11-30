using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// The player's health, mana and hunger, each out of 20 (shown as three carved bars above the
    /// hotbar - see Inventory.DrawHotbar).
    ///
    /// - Hunger slowly drains: a little all the time, more as you walk, swim and jump about. With it
    ///   three-quarters full or more, health slowly comes back (which makes you hungrier); with it
    ///   empty, health slowly drains.
    /// - Mana starts empty and doesn't come back on its own (except a point a minute on a sunny day or a full-moon night - ManaSkyNow) (2026-10-31, user: "lets have u start with no mana and
    ///   no nat mana regen"); it's only gained from something that gives it (GainMana).
    /// - Oxygen (out of 20) runs out while your head is under water or lava - in holdBreathSeconds -
    ///   and once it's gone you drown, a point of health a second; with your head out it comes back fast.
    /// - Falling more than three and a half blocks onto something hurts (not into water); lava burns;
    ///   falling out of the bottom of the world is the end of you.
    /// - In creative you don't die: reaching no health just counts a death (shown by a skull beside the runes)
    ///   and you're whole again where you stand (or, out of the bottom of the world, back where you started).
    /// - In survival, at no health you die: the world goes dark, YOU ARE FORGOTTEN comes up
    ///   in the script, and a moment later SPACE wakes you back where you started, whole
    ///   again - with nothing: what you carried lies with your body where you fell (PlayerRemains),
    ///   till you go back for it. What you wear stays on you.
    ///
    /// Nothing eats or spends mana yet: Eat, SpendMana, Hurt and Heal are here for what comes next.
    /// </summary>
    public class PlayerStats : MonoBehaviour
    {
        public static PlayerStats Instance { get; private set; }

        public const float Max = 20f;
        /// <summary>
        /// Overcharge, in tiers (2026-10-31 02:58, user: "lets make it so u can over charge your stats to 300 and the glow brighter",
        /// "well make it a tear system"): health, mana and hunger can be filled past Max up to three times it (300%). Each Max's worth
        /// is a tier - I up to 20, II up to 40, III up to 60 - and the rune glows brighter each tier (Inventory.TrackerRune).
        /// (Was three tiers of 20 up to 60; now ten, up to 1000 - see TierTops.) Only what's given (Heal, Eat, GainMana) takes them past Max; health's own slow mending stops at HealthCap (Max, or the top of the tier you've reached - kept till you die).
        /// </summary>
        /// <remarks>
        /// Ten tiers since 2026-10-31 16:27 (user: "Ok lets make it so theres 0-9 tears for the stats and at minimum it 20 and at maxamum it
        /// 1000"): tier 0 is the ordinary 0 - 20, and each tier above holds more, rising about half again each time, to 1000 at tier 9.
        /// </remarks>
        public static readonly float[] TierTops = { 20f, 30f, 50f, 75f, 115f, 175f, 270f, 420f, 650f, 1000f };
        public const float OverMax = 1000f;
        public const int Tiers = 10;   // (0 .. 9)
        /// <summary>The tier a value's in, 0 .. 9: the first whose top it doesn't go past.</summary>
        public static int TierOf(float v)
        {
            for (int t = 0; t < Tiers; t++) if (v <= TierTops[t] + 0.0001f) return t;
            return Tiers - 1;
        }
        /// <summary>The most a tier holds (20 for tier 0 .. 1000 for tier 9).</summary>
        public static float TierTop(int tier) => TierTops[Mathf.Clamp(tier, 0, Tiers - 1)];
        /// <summary>Where a tier starts (0 for tier 0, else the tier below's top).</summary>
        public static float TierBottom(int tier) => tier <= 0 ? 0f : TierTops[Mathf.Min(tier, Tiers) - 1];
        /// <summary>How far through its tier a value is, 0 .. 1 (tier 0: out of 20).</summary>
        public static float TierFill(float v)
        {
            int t = TierOf(v);
            float lo = TierBottom(t), hi = TierTop(t);
            return Mathf.Clamp01((v - lo) / Mathf.Max(0.0001f, hi - lo));
        }

        [Tooltip("Hunger lost every second just being alive.")]
        public float hungerPerSecond = 1f / 90f;
        [Tooltip("Hunger lost for every block walked or swum.")]
        public float hungerPerBlock = 1f / 220f;
        [Tooltip("Hunger lost for each jump.")]
        public float hungerPerJump = 0.05f;
        [Tooltip("Seconds between each point of health coming back while you're well fed.")]
        public float healEvery = 4f;
        [Tooltip("Hunger at or above which health comes back.")]
        public float wellFedAt = 15f;
        [Tooltip("Hunger each point of health coming back costs.")]
        public float healCost = 0.5f;
        [Tooltip("Seconds between each point of health lost while starving.")]
        public float starveEvery = 6f;
        [Tooltip("Falls up to this many blocks don't hurt; each block past it costs a point of health.")]
        public float safeFall = 3.5f;
        [Tooltip("Seconds you can hold your breath with your head under water, from full.")]
        public float holdBreathSeconds = 15f;
        [Tooltip("Seconds to get all your breath back once your head's out.")]
        public float catchBreathSeconds = 2f;
        [Tooltip("Seconds between each point of health lost while drowning (out of breath under water).")]
        public float drownEvery = 1f;

        public float Health { get; private set; } = Max;
        /// <summary>How many times you've died (counted in creative, where you don't).</summary>
        public int Deaths { get; private set; }
        /// <summary>When the last one was counted (the skull flares).</summary>
        public float DeathCountedAt { get; private set; } = -10f;
        public float Mana { get; private set; } = 0f;   // (you start with none)
        public float Hunger { get; private set; } = Max;
        /// <summary>
        /// How far health mends to on its own (2026-10-31 03:14, user: "for health once its over charge it stay at that level till u die so
        /// u regen in to it"): Max to begin with; once health is overcharged into a tier, the top of that tier (40, then 60) - kept till you
        /// die (or creative counts a death), so you mend back up into it after being hurt.
        /// </summary>
        public float HealthCap { get; private set; } = Max;
        void RaiseCap() { if (Health > HealthCap) HealthCap = TierTop(TierOf(Health)); }
        /// <summary>Breath, out of Max: runs out with your head under water, and you drown.</summary>
        public float Oxygen { get; private set; } = Max;
        /// <summary>Is your head under water (or lava) right now?</summary>
        public bool HeadUnder { get; private set; }
        float drownTimer;

        /// <summary>When health was last lost (the bar flashes).</summary>
        public float HurtAt { get; private set; } = -10f;
        /// <summary>The last hurt (2026-10-25, user: "jerk the camera in the opposite direction of the hit and do a little red pulse
        /// round the screen"): how much it took, and where it came from - HurtHasSource false for a hurt with no direction
        /// (lava, hunger, drowning). The view's jolt (ThirdPersonView) and the red pulse (OnGUI) read them.</summary>
        public float HurtAmount { get; private set; }
        public Vector3 HurtFrom { get; private set; }
        public bool HurtHasSource { get; private set; }


        /// <summary>True from the moment you die until you wake again.</summary>
        public static bool Dead => Instance != null && Instance.dead;
        bool dead;
        float diedAt;
        float burnTimer;
        /// <summary>How long after dying before you can wake.</summary>
        public float wakeAfter = 2.5f;

        PlayerController player;
        float healTimer, starveTimer;
        Vector3 lastPos;
        bool wasGrounded = true;
        float fallTop;          // the highest point since leaving the ground
        float settleUntil;      // (a moment after loading in before falls count)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            player = GetComponent<PlayerController>();
            if (GetComponent<BodyHeat>() == null) gameObject.AddComponent<BodyHeat>();   // (temperature, 2026-10-29)
            if (GetComponent<Blights>() == null) gameObject.AddComponent<Blights>();   // (blights - Wet the first, 2026-10-31)
            lastPos = transform.position;
            fallTop = transform.position.y;
            settleUntil = Time.time + 2f;
            // back in a kept world: as they were
            var kept = WorldSave.Pending;
            if (kept != null && kept.hasStats)
            {
                Health = Mathf.Clamp(kept.health, 1f, OverMax);
                HealthCap = Mathf.Clamp(kept.healthCap > 0f ? kept.healthCap : Max, Max, OverMax);
                RaiseCap();
                Mana = Mathf.Clamp(kept.mana, 0f, OverMax);
                Hunger = Mathf.Clamp(kept.hunger, 0f, OverMax);
                Deaths = Mathf.Max(0, kept.deaths);
                kept.hasStats = false;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Saved with the world.</summary>
        public void Keep(WorldSave save)
        {
            save.hasStats = true;
            save.health = Health; save.mana = Mana; save.hunger = Hunger; save.deaths = Deaths; save.healthCap = HealthCap;
            var heat = GetComponent<BodyHeat>();
            if (heat != null) heat.Keep(save);   // (your temperature and how wet you are - version 29)
        }

        // ---- for what comes next
        /// <summary>Takes amount of health; at none, you die.</summary>
        public void Hurt(float amount) => Hurt(amount, Vector3.zero, false);
        /// <summary>Takes amount of health, the blow coming from <paramref name="from"/> (a point in the world): the view is jolted
        /// away from it.</summary>
        public void Hurt(float amount, Vector3 from) => Hurt(PlateCut(ClothCut(Combat.GuardCut(from, amount))), from, true);   // (then the crude wooden plate armour - 2026-11-14 01:12)
        // (and a creature's blow, what's left of it, cut by the crude fiber cloth worn - 2026-11-12, user: "Lets make crude fiber fabric armor")
        static float PlateCut(float amount) { var inv = Inventory.Instance; return inv != null && Combat.BlowNow && amount > 0f ? inv.PlateCut(amount) : amount; }   // (crude wooden plate armour worn cuts it, after the cloth - 2026-11-14 01:12)
        static float ClothCut(float amount) { var inv = Inventory.Instance; return inv != null && Combat.BlowNow && amount > 0f ? inv.ClothCut(amount) : amount; }   // (a guard up in front of it cuts it - 2026-11-11, blocking)
        void Hurt(float amount, Vector3 from, bool hasSource)
        {
            if (dead || amount <= 0f) return;
            Health = Mathf.Max(0f, Health - amount);
            HurtAt = Time.time; HurtAmount = amount; HurtFrom = from; HurtHasSource = hasSource;
            if (Health <= 0f) { if (Inventory.Endless) CountDeath(); else Die(); }
        }

        // creative: no dying - the death is counted, and you're whole again where you stand
        void CountDeath()
        {
            Deaths++;
            DeathCountedAt = Time.time;
            Health = Max; Hunger = Max; HealthCap = Max;   // (the overcharge goes with a death)
            healTimer = starveTimer = 0f;
            // (it counts: a body where you fell, with a copy of everything you carry - you keep yours)
            var inv = Inventory.Instance;
            if (inv != null) PlayerRemains.LeaveBody(transform.position, transform.eulerAngles.y + 180f, inv.CopyEverything());
        }
        /// <summary>Dies at once (out of the bottom of the world, say).</summary>
        public void Kill()
        {
            if (dead) return;
            Health = 0f; HurtAt = Time.time;
            if (Inventory.Endless) { CountDeath(); if (player != null) player.Respawn(); ResetFall(); }   // (creative: back where you started)
            else Die();
        }
        /// <summary>Back to no deaths (creative's reset button).</summary>
        public void ResetDeaths() { Deaths = 0; DeathCountedAt = -10f; }
        void ResetFall() { lastPos = transform.position; fallTop = transform.position.y; wasGrounded = true; settleUntil = Time.time + 1f; }
        /// <summary>Called each frame you're touching lava: it burns, a few points every half second.</summary>
        public void InLava()
        {
            if (dead) return;
            burnTimer -= Time.deltaTime;
            if (burnTimer <= 0f) { burnTimer = 0.5f; Hurt(4f); }
        }

        float fireTimer;
        /// <summary>Called each frame you're standing in a lit campfire (2026-10-28, user chose "Hurts to stand in"): it burns, less
        /// than lava - 2 points every half second.</summary>
        public void InFire()
        {
            if (dead) return;
            fireTimer -= Time.deltaTime;
            if (fireTimer <= 0f) { fireTimer = 0.5f; Hurt(2f); }
        }

        void Die()
        {
            dead = true;
            diedAt = Time.unscaledTime;
            // your body stays where you fell, holding everything you carried
            var inv = Inventory.Instance;
            if (inv != null) PlayerRemains.LeaveBody(transform.position, transform.eulerAngles.y + 180f, inv.TakeEverything());
        }

        // waking again: back where you started, whole - empty-handed (your things are with your body)
        void Wake()
        {
            dead = false;
            Health = Max; Hunger = Max; Mana = 0f; Oxygen = Max; HealthCap = Max;   // (back with no mana, and no overcharge)
            healTimer = starveTimer = burnTimer = drownTimer = 0f;
            if (player != null) player.Respawn();
            ResetFall();
            var heat = GetComponent<BodyHeat>();
            if (heat != null) heat.WakeWell();
        }
        public void Heal(float amount) { if (amount > 0f) { Health = Mathf.Min(OverMax, Health + amount); RaiseCap(); } }   // (can overcharge - and the tier reached is kept)
        /// <summary>Fills hunger back up by amount (something eaten).</summary>
        public void Eat(float amount) { if (amount > 0f) Hunger = Mathf.Min(OverMax, Hunger + amount); }   // (can overcharge)
        /// <summary>How full a food of this tier can fill you (2026-11-04 01:13, user: "ok for food the tears signify unlocking the stat tears for hunger tear 0 fill up to tear 0 and tear 1 fills up to tear 1"): a food's tier (BeastItems.FoodTier) unlocks
        /// hunger's tier of the same number - tier 0 food fills you up to the top of hunger's tier 0 (20), tier 1 food to the top of tier 1
        /// (30), and so on up to tier 9 (1000).</summary>
        public static float FoodCap(int foodTier) => TierTop(Mathf.Clamp(foodTier, 0, Tiers - 1));
        /// <summary>The hunger tier you're in now, once it's past tier 0 (0 at 20 or under): unlocked by a food of that tier, it's kept
        /// up by any food while you stay in it - drop back under its bottom and you're back in the tier below, and food fills as its own
        /// tier lets again (2026-11-04 01:21, user: "ok lets make it s once a tear is unlocked u can eat lower tear food to keep it up but once u get lower back in to the lower tear it operates as normak").</summary>
        public int HungerTierIn => Hunger > Max + 0.0001f ? TierOf(Hunger) : 0;
        /// <summary>How full a food of this tier can fill you now: its own FoodCap, or the top of the hunger tier you're in if that's
        /// higher (any food keeps an unlocked tier topped up).</summary>
        public float EatCap(int foodTier) => Mathf.Max(FoodCap(foodTier), TierTop(HungerTierIn));
        /// <summary>Eats amount of a food of this tier: hunger fills by its own amount, but no higher than EatCap(foodTier) - and never
        /// down, if you're already fuller than that.</summary>
        public void Eat(float amount, int foodTier)
        {
            float cap = EatCap(foodTier);
            if (amount > 0f && Hunger < cap) Hunger = Mathf.Min(cap, Hunger + amount);
        }
        /// <summary>Can a food of this tier fill you any more (hunger under its EatCap)?</summary>
        public bool CanEat(int foodTier) => Hunger < EatCap(foodTier) - 0.01f;
        /// <summary>Takes amount of hunger (being cold or hot - BodyHeat).</summary>
        public void Drain(float amount) { if (amount > 0f) Hunger = Mathf.Max(0f, Hunger - amount); }
        /// <summary>Mana from the sky (2026-10-31 03:12, user: "lets have sunny days and full moons give mana regen 1 per min"): a point a
        /// minute while the sun's up on a Bright Day, or the moon's up full (any weather), wherever you are.</summary>
        public const float ManaSkyPerMinute = 1f;
        /// <summary>Is the sky giving mana right now: a sunny day (Bright Day, sun up) or a full moon night.</summary>
        public static bool ManaSkyNow(BlockWorld world)
        {
            if (world == null) return false;
            float sun = Calendar.SunPhase(world.dayCount, world.timeOfDay);
            bool day = sun > 0.25f && sun < 0.75f;
            if (day) return Weather.Now == Weather.BrightDay;
            return Mathf.Abs(world.MoonPhase - 0.5f) < 0.001f;
        }
        /// <summary>Adds amount of mana, up to OverMax (nothing gives it yet).</summary>
        public void GainMana(float amount) { if (amount > 0f) Mana = Mathf.Min(OverMax, Mana + amount); }
        /// <summary>Spends amount of mana, if there's that much; false if there isn't.</summary>
        public bool SpendMana(float amount)
        {
            if (Mana < amount) return false;
            Mana -= amount;
            return true;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            bool waiting = MainMenu.IsOpen || LoadingScreen.Covering || world == null || world.IsLoading;
            if (waiting)
            {
                lastPos = transform.position; fallTop = transform.position.y; wasGrounded = true;
                settleUntil = Time.time + 2f;
                return;
            }
            float dt = Time.deltaTime;
            if (dead)
            {
                // a moment in the dark, then SPACE (or ENTER) wakes you
                var kb = Keyboard.current;
                bool wake = kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
                if (Time.unscaledTime - diedAt >= wakeAfter && wake) Wake();
                return;
            }

            // hunger: drains all the time, and more as you move about
            Vector3 p = transform.position;
            Vector3 moved = p - lastPos; moved.y = 0f;
            float walked = moved.magnitude;
            if (walked > 5f) walked = 0f;   // (a jump across the world - a teleport - isn't walking)
            lastPos = p;
            float drain = hungerPerSecond * dt + hungerPerBlock * walked;

            bool grounded = player == null || player.Grounded;
            bool swimming = player != null && player.TouchingWater;   // (any water breaks a fall and isn't a jump - shallow too, where you wade: 2026-10-30, swimming needs 2 deep since)
            // falling: from the highest point since leaving the ground to where you land
            if (!grounded && !swimming) fallTop = Mathf.Max(fallTop, p.y);
            if (swimming || (player != null && (player.Flying || player.Climbing || player.Mantling || player.Hanging))) fallTop = p.y;   // (flying, or holding on to a ladder or a ledge: nothing's a fall till you let go)
            if (grounded && !wasGrounded)
            {
                float fell = fallTop - p.y;
                if (fell > safeFall && Time.time > settleUntil) Hurt(Mathf.Floor(fell - safeFall + 0.5f), transform.position + Vector3.down);   // (from below: the view jolts down)
            }
            if (!grounded && wasGrounded && !swimming) drain += hungerPerJump;   // (jumping or stepping off - a little either way)
            if (grounded) fallTop = p.y;
            wasGrounded = grounded;
            Hunger = Mathf.Max(0f, Hunger - drain * Blights.HungerScale);   // (blights: Cool uses it slower - 2026-10-31)

            // health: back slowly while well fed (costing hunger), away slowly while starving
            // (2026-10-31 03:21, user: "for healing lets have it pull from mana first before hunger": each point mended costs healCost of
            // mana if you have it, else of hunger - so with mana you mend even when not well fed)
            if ((Mana >= healCost || Hunger >= wellFedAt) && Health < HealthCap)
            {
                healTimer += dt;
                if (healTimer >= healEvery * Blights.HealEveryScale) { healTimer = 0f; Health = Mathf.Min(HealthCap, Health + 1f); if (!SpendMana(healCost)) Hunger = Mathf.Max(0f, Hunger - healCost); }   // (blights: Warm heals faster - 2026-10-31)
            }
            else healTimer = 0f;
            if (Hunger <= 0f)
            {
                starveTimer += dt;
                if (starveTimer >= starveEvery) { starveTimer = 0f; Hurt(1f); }
            }
            else starveTimer = 0f;

            // mana: no natural regen (2026-10-31) - only under a bright sun or a full moon, a point a minute, up to full (not past it)
            if (Mana < Max && ManaSkyNow(world)) Mana = Mathf.Min(Max, Mana + ManaSkyPerMinute / 60f * dt);

            // breath: runs out with your head under, back fast once it's out; with none left, you drown
            HeadUnder = IsHeadUnder(world);
            if (HeadUnder) Oxygen = Mathf.Max(0f, Oxygen - Max / Mathf.Max(0.5f, holdBreathSeconds) * dt);
            else Oxygen = Mathf.Min(Max, Oxygen + Max / Mathf.Max(0.1f, catchBreathSeconds) * dt);
            if (HeadUnder && Oxygen <= 0f)
            {
                drownTimer += dt;
                if (drownTimer >= drownEvery) { drownTimer = 0f; Hurt(1f); }
            }
            else drownTimer = 0f;
        }

        // the eye (the camera on the head) in a liquid - and below its surface, which sits a little
        // under the top of its block when there's no more of it above
        bool IsHeadUnder(BlockWorld world)
        {
            if (player != null && player.Flying) return false;
            Vector3 eye = player != null && player.head != null ? player.head.position : transform.position + Vector3.up * 1.4f;
            var cell = Vector3Int.FloorToInt(eye);
            if (!world.IsLiquid(cell)) return false;
            return world.IsLiquid(cell + Vector3Int.up) || eye.y - cell.y < 0.85f;
        }

        // hurt (2026-10-25): a quick red pulse pressing in round the edges of the screen - up in 0.08 s, gone by 0.6 s - stronger
        // for a harder hit
        const float PulseUp = 0.08f, PulseFor = 0.6f;
        void HurtPulse()
        {
            float age = Time.time - HurtAt;
            if (age < 0f || age > PulseFor) return;
            float k = age < PulseUp ? age / PulseUp : 1f - (age - PulseUp) / (PulseFor - PulseUp);
            float strength = Mathf.Clamp(0.55f + 0.15f * HurtAmount, 0.6f, 1f);
            float u = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            GUI.depth = -20;
            for (int i = 0; i < 7; i++)
            {
                float t = (i + 1) * Mathf.Round(14f * u);
                GUI.color = new Color(0.62f, 0.02f, 0.02f, 0.085f * k * strength);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - t, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, 0f, t, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width - t, 0f, t, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        // dead: the world goes dark, a red murk round the edges; the words come up in the script and
        // turn to letters; then how to wake
        GUIStyle words;
        void OnGUI()
        {
            if (!dead) { HurtPulse(); return; }
            GUI.depth = -30;   // (over everything)
            float age = Time.unscaledTime - diedAt;
            float k = Mathf.Clamp01(age / 1.2f);
            float u = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.color = new Color(0.03f, 0f, 0f, 0.88f * k);
            GUI.DrawTexture(all, Texture2D.whiteTexture);
            // (a red murk pressing in from the edges)
            for (int i = 0; i < 6; i++)
            {
                float t = (i + 1) * Mathf.Round(18f * u);
                GUI.color = new Color(0.35f, 0.02f, 0.01f, 0.07f * k);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - t, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, 0f, t, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width - t, 0f, t, Screen.height), Texture2D.whiteTexture);
            }
            if (words == null) words = new GUIStyle(GUI.skin.label) { font = ForgottenScript.Font, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow };
            words.fontSize = Mathf.RoundToInt(54f * u);
            float wordsAge = Mathf.Max(0f, age - 0.6f);
            var line = new Rect(0f, Screen.height * 0.42f - 40f * u, Screen.width, 80f * u);
            string text = ForgottenScript.Show("YOU ARE FORGOTTEN", wordsAge);
            float a = Mathf.Clamp01((age - 0.6f) / 0.8f);
            GUI.color = new Color(0f, 0f, 0f, 0.8f * a);
            GUI.Label(new Rect(line.x + 3f * u, line.y + 3f * u, line.width, line.height), text, words);
            GUI.color = new Color(0.78f, 0.16f, 0.12f, a);
            GUI.Label(line, text, words);
            if (age >= wakeAfter)
            {
                words.fontSize = Mathf.RoundToInt(20f * u);
                float b = Mathf.Clamp01((age - wakeAfter) / 0.6f) * (0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 2.5f));
                GUI.color = new Color(0.87f, 0.83f, 0.75f, 0.75f * b);
                GUI.Label(new Rect(0f, line.yMax + 30f * u, Screen.width, 30f * u), "press SPACE to wake", words);
            }
            GUI.color = Color.white;
        }
    }
}
