using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// One blight (2026-10-31, user: "lets add wet as a blight"). Blights are one of three kinds of buff / debuff, each with its own
    /// rules - wounds come from injuries and are always bad; curses are brought on by what you wear and wield, good or bad; blights
    /// come from the world round you, or from what you eat and drink, and can be good or bad (or both, as things stand).
    ///
    /// A blight has stages (0: you haven't got it), an amount (0..1, shown as the ring round its rune), a colour for its rune and
    /// whether it's helping you right now. Blights (the component) keeps the player's, ticks them, and adds up what they do.
    /// </summary>
    public abstract class Blight
    {
        /// <summary>What it's called in code and saves ("wet").</summary>
        public abstract string Id { get; }
        /// <summary>The sign on its rune (Inventory.SignArt).</summary>
        public abstract string Sign { get; }
        /// <summary>Its stage now: 0 none, then 1.. (set by Blights from StageNow).</summary>
        public int Stage { get; internal set; }
        /// <summary>How much of it you have, 0..1 (the ring of marks round its rune).</summary>
        public abstract float Amount { get; }
        /// <summary>A stage's name ("Damp").</summary>
        public abstract string StageName(int stage);
        /// <summary>Is it doing you good right now?</summary>
        public virtual bool Helping => false;
        /// <summary>Its rune's colour (may change with whether it's helping).</summary>
        public abstract Color Colour { get; }
        /// <summary>Your walking speed is multiplied by this (1: no change).</summary>
        public virtual float SpeedScale => 1f;
        /// <summary>Extra hunger, in multiples of the everyday drain (0: none).</summary>
        public virtual float ExtraHunger => 0f;
        /// <summary>All the hunger you use (living, walking, swimming, jumping) is multiplied by this (1: no change; less is slower).</summary>
        public virtual float HungerScale => 1f;
        /// <summary>The time between points of health coming back while well fed is multiplied by this (less: faster healing).</summary>
        public virtual float HealEveryScale => 1f;
        /// <summary>How far your footsteps carry is multiplied by this (less: quieter).</summary>
        public virtual float StepNoiseScale => 1f;
        /// <summary>How fast you dry off is multiplied by this (more: faster).</summary>
        public virtual float DryScale => 1f;
        /// <summary>The stage it should be at now.</summary>
        public abstract int StageNow();
        /// <summary>Each frame (not while dead, loading or in the menu), after its stage is brought up to date.</summary>
        public virtual void Tick(Blights owner, float dt) { }
        /// <summary>A word when its stage changes (null: nothing said).</summary>
        public virtual string StageNote(int was, int now) => null;
    }

    /// <summary>
    /// Wet, the first blight (2026-10-31 02:46). How wet you are is BodyHeat.Wet (soaked in water at once, wetter wading or in the rain,
    /// drying slowly - faster in the warmth, and since today faster in the heat as well). By how wet you are:
    ///   Damp (from 0.05) - Wet (from 0.34) - Soaked (from 0.67); it only drops a stage once 0.03 under its start, so it doesn't flicker.
    /// What it does (user's choices):
    ///   - Cools you: you feel up to 3 steps colder (BodyHeat). In the cold that's bad; in the heat it's the good side - the rune turns a
    ///     cool green while what you'd feel dry is Warm or hotter (DryFeel 2 or more), and slate blue otherwise.
    ///   - Heavier and slower: Wet walks at 0.95, Soaked at 0.88 (not in water deep enough to be waist-deep - that's slow already);
    ///     and hungrier, the everyday drain +0.25 Wet, +0.5 Soaked.
    ///   - Dripping: Wet drips every 2.5 s (heard 2.5 blocks), Soaked every 1.2 s (4 blocks) - rats and the rest hear it (Noise), even
    ///     standing still. Not in water.
    /// </summary>
    public sealed class WetBlight : Blight
    {
        /// <summary>Where each stage starts: Damp, Wet, Soaked.</summary>
        public static readonly float[] StageAt = { 0.05f, 0.34f, 0.67f };
        /// <summary>How far under a stage's start you have to dry before it drops.</summary>
        public const float Ease = 0.03f;
        static readonly string[] Names = { "Dry", "Damp", "Wet", "Soaked" };
        /// <summary>Its rune: slate blue chilling you, a cool green cooling you in the heat.</summary>
        public static readonly Color Chilling = new Color(0.38f, 0.50f, 0.68f, 1f);
        public static readonly Color Cooling = new Color(0.40f, 0.80f, 0.70f, 1f);
        float dripTimer;

        public override string Id => "wet";
        public override string Sign => "wet";
        public override float Amount => BodyHeat.Instance != null ? BodyHeat.Instance.Wet : 0f;
        public override string StageName(int stage) => Names[Mathf.Clamp(stage, 0, Names.Length - 1)];
        public override bool Helping => BodyHeat.Instance != null && BodyHeat.Instance.DryFeel >= 2f;
        public override Color Colour => Helping ? Cooling : Chilling;
        public override float SpeedScale
        {
            get
            {
                var heat = BodyHeat.Instance;
                if (heat != null && heat.InWater) return 1f;   // (waist-deep or swimming: slow already)
                return Stage >= 3 ? 0.88f : Stage == 2 ? 0.95f : 1f;
            }
        }
        public override float ExtraHunger => Stage >= 3 ? 0.5f : Stage == 2 ? 0.25f : 0f;

        public override int StageNow()
        {
            float w = Amount;
            int s = 0;
            for (int i = 0; i < StageAt.Length; i++) if (w >= StageAt[i]) s = i + 1;
            if (s < Stage && w >= StageAt[Stage - 1] - Ease) s = Stage;   // (drying: only down once a little under its start)
            return s;
        }

        public override void Tick(Blights owner, float dt)
        {
            var heat = BodyHeat.Instance;
            if (Stage < 2 || heat == null || heat.InWater || heat.HeadUnder) { dripTimer = 0f; return; }
            dripTimer += dt;
            float every = Stage >= 3 ? 1.2f : 2.5f;
            if (dripTimer >= every)
            {
                dripTimer = 0f;
                Noise.Make(owner.transform.position, Stage >= 3 ? 4f : 2.5f, owner);   // (dripping: heard, even standing still)
            }
        }

        public override string StageNote(int was, int now)
        {
            if (now > was) return now == 1 ? "you're damp" : now == 2 ? "you're getting wet" : "you're soaked through";
            return now == 0 ? "you've dried off" : now == 1 ? "you're drying off - just damp now" : "you're drying off - still wet";
        }
    }

    /// <summary>
    /// A blight that comes from your body's temperature (BodyHeat.Step, -10 .. +10): you have it while your body is within its steps,
    /// From (the mildest) to To (the worst). Its amount (the rune's ring) is how far into them you are. The temperature system already
    /// says when your body changes tier ("you're getting chilly" ...), so these say nothing of their own.
    /// (2026-10-31 03:15, user: "lets add posotive cool warm and negative freezing and melting".)
    /// </summary>
    public abstract class StepBlight : Blight
    {
        /// <summary>The mildest step it covers and the worst (the same sign; From no further from 0 than To).</summary>
        protected abstract int From { get; }
        protected abstract int To { get; }
        /// <summary>The stage at each step into it (index 0 = From).</summary>
        protected abstract int[] StageAtDepth { get; }
        /// <summary>The name of each stage (index 0 = none).</summary>
        protected abstract string[] Names { get; }

        protected static int BodyStep => BodyHeat.Instance != null ? BodyHeat.Instance.Step : 0;
        int Span => Mathf.Abs(To - From) + 1;
        /// <summary>How many steps into it your body is (0: not in it; 1: at From).</summary>
        protected int Depth
        {
            get
            {
                int s = BodyStep;
                if (From < 0) return s <= From && s >= To ? From - s + 1 : 0;
                return s >= From && s <= To ? s - From + 1 : 0;
            }
        }
        public override float Amount => Depth / (float)Span;
        public override int StageNow() { int d = Depth; return d <= 0 ? 0 : StageAtDepth[Mathf.Min(d, StageAtDepth.Length) - 1]; }
        public override string StageName(int stage) => Names[Mathf.Clamp(stage, 0, Names.Length - 1)];
        public override string StageNote(int was, int now) => null;   // (BodyHeat already has its word)
    }

    /// <summary>Cool, good (body Chilly: -2 .. -4): calm and steady - hunger used 20% slower (all of it), footsteps carry 20% less far.
    /// Stages Brisk (-2), Cool (-3), Crisp (-4).</summary>
    public sealed class CoolBlight : StepBlight
    {
        static readonly int[] stages = { 1, 2, 3 };
        static readonly string[] names = { "", "Brisk", "Cool", "Crisp" };
        public override string Id => "cool";
        public override string Sign => "cool";
        protected override int From => -2;
        protected override int To => -4;
        protected override int[] StageAtDepth => stages;
        protected override string[] Names => names;
        public override bool Helping => true;
        public override Color Colour => new Color(0.56f, 0.70f, 0.98f, 1f);   // (a clear periwinkle)
        public override float HungerScale => Stage > 0 ? 0.8f : 1f;
        public override float StepNoiseScale => Stage > 0 ? 0.8f : 1f;
    }

    /// <summary>Warm, good (body Warm: +2 .. +4): health comes back faster while well fed (every 3 s, not 4), and you dry off 1.5x
    /// faster. Stages Mild (+2), Warm (+3), Toasty (+4).</summary>
    public sealed class WarmBlight : StepBlight
    {
        static readonly int[] stages = { 1, 2, 3 };
        static readonly string[] names = { "", "Mild", "Warm", "Toasty" };
        public override string Id => "warm";
        public override string Sign => "warm";
        protected override int From => 2;
        protected override int To => 4;
        protected override int[] StageAtDepth => stages;
        protected override string[] Names => names;
        public override bool Helping => true;
        public override Color Colour => new Color(0.98f, 0.64f, 0.40f, 1f);   // (a soft ember)
        public override float HealEveryScale => Stage > 0 ? 0.75f : 1f;
        public override float DryScale => Stage > 0 ? 1.5f : 1f;
    }

    /// <summary>Freezing, bad (body -5 and colder - the Cold, Freezing and Frozen tiers, -5 .. -13 since the scale grew to 27 steps): on top
    /// of what the cold already does (hunger, frost, hurting from -6), stiff limbs - walking at 0.95 Cold (-5 .. -7), 0.9 Freezing
    /// (-8 .. -10), 0.8 Frozen (-11 .. -13). (03:15 - 2026-11-03 it ended at -10, with Freezing at -6/-7 and Frozen from -8.)</summary>
    public sealed class FreezingBlight : StepBlight
    {
        static readonly int[] stages = { 1, 1, 1, 2, 2, 2, 3, 3, 3 };
        static readonly string[] names = { "", "Cold", "Freezing", "Frozen" };
        public override string Id => "freezing";
        public override string Sign => "freezing";
        protected override int From => -5;
        protected override int To => -13;
        protected override int[] StageAtDepth => stages;
        protected override string[] Names => names;
        public override Color Colour => new Color(0.74f, 0.90f, 1.00f, 1f);   // (frost)
        public override float SpeedScale => Stage >= 3 ? 0.8f : Stage == 2 ? 0.9f : Stage == 1 ? 0.95f : 1f;
    }

    /// <summary>Melting, bad (body +5 and hotter - the Hot, Scorching and Molten tiers, +5 .. +13 since the scale grew to 27 steps): on top
    /// of what the heat already does (hunger, the glow, hurting from +6), thirsty - hungrier still: the everyday drain +0.25 Hot
    /// (+5 .. +7), +0.5 Scorching (+8 .. +10), +0.75 Molten (+11 .. +13). (03:15 - 2026-11-03 it ended at +10, named Hot / Melting /
    /// Burning Up.)</summary>
    public sealed class MeltingBlight : StepBlight
    {
        static readonly int[] stages = { 1, 1, 1, 2, 2, 2, 3, 3, 3 };
        static readonly string[] names = { "", "Hot", "Scorching", "Molten" };
        public override string Id => "melting";
        public override string Sign => "melting";
        protected override int From => 5;
        protected override int To => 13;
        protected override int[] StageAtDepth => stages;
        protected override string[] Names => names;
        public override Color Colour => new Color(1.00f, 0.40f, 0.14f, 1f);   // (fire)
        public override float ExtraHunger => Stage >= 3 ? 0.75f : Stage == 2 ? 0.5f : Stage == 1 ? 0.25f : 0f;
    }

    /// <summary>
    /// The player's blights (added by PlayerStats.Awake): each one's stage kept up to date, what they do added up - walking speed
    /// (SpeedScale, read by PlayerController) and extra hunger - and a word when a stage changes. Shown on their own plate that pops
    /// out right of the runes (Inventory.DrawBlights). For now there's one: Wet.
    /// </summary>
    public class Blights : MonoBehaviour
    {
        public static Blights Instance { get; private set; }
        /// <summary>Every blight the player can have (whether they have it now or not - see Blight.Stage).</summary>
        public readonly List<Blight> All = new List<Blight>();
        /// <summary>Walking speed from your blights, all multiplied together (1: none slowing you).</summary>
        public static float SpeedScale => Instance != null ? Instance.speed : 1f;
        /// <summary>All your blights' hunger, heal, footstep and drying scales multiplied together (1: no change) - read by PlayerStats,
        /// PlayerNoise and BodyHeat.</summary>
        public static float HungerScale => Instance != null ? Instance.hungerScale : 1f;
        public static float HealEveryScale => Instance != null ? Instance.healScale : 1f;
        public static float StepNoiseScale => Instance != null ? Instance.noiseScale : 1f;
        public static float DryScale => Instance != null ? Instance.dryScale : 1f;

        float speed = 1f, hungerScale = 1f, healScale = 1f, noiseScale = 1f, dryScale = 1f;
        bool synced;   // (false: the next stage changes are taken quietly - on coming into a world, and on waking)
        PlayerStats stats;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            Instance = this;
            stats = GetComponent<PlayerStats>();
            All.Add(new WetBlight());
            // the temperature blights (2026-10-31 03:15): two good, two bad
            All.Add(new CoolBlight());
            All.Add(new WarmBlight());
            All.Add(new FreezingBlight());
            All.Add(new MeltingBlight());
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>The player's blight of that kind.</summary>
        public T Get<T>() where T : Blight
        {
            for (int i = 0; i < All.Count; i++) if (All[i] is T t) return t;
            return null;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            if (MainMenu.IsOpen || LoadingScreen.Covering || world == null || world.IsLoading) { synced = false; return; }
            if (PlayerStats.Dead) { synced = false; speed = hungerScale = healScale = noiseScale = dryScale = 1f; return; }
            float dt = Time.deltaTime;
            float sp = 1f, hunger = 0f, hs = 1f, he = 1f, ns = 1f, ds = 1f;
            var inv = Inventory.Instance;
            for (int i = 0; i < All.Count; i++)
            {
                var b = All[i];
                int now = b.StageNow();
                if (now != b.Stage)
                {
                    int was = b.Stage;
                    b.Stage = now;
                    if (synced && inv != null)
                    {
                        string say = b.StageNote(was, now);
                        if (!string.IsNullOrEmpty(say)) inv.Note(say);
                    }
                }
                b.Tick(this, dt);
                sp *= b.SpeedScale;
                hunger += b.ExtraHunger;
                hs *= b.HungerScale; he *= b.HealEveryScale; ns *= b.StepNoiseScale; ds *= b.DryScale;
            }
            synced = true;
            speed = sp; hungerScale = hs; healScale = he; noiseScale = ns; dryScale = ds;
            if (stats != null && hunger > 0f) stats.Drain(stats.hungerPerSecond * dt * hunger);
        }
    }
}
