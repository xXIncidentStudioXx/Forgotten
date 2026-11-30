using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// What a carried thing's been through: food's freshness, frozen, softened (2026-10-29 23:33: "player temp affects items in
    /// there inventory"). Kept in ItemStack.life on food - which, not being a tool, never used it - so it's saved with everything
    /// else (version 23's life) and needs nothing new in the save:
    ///   bits 0 - 11 how far through its present stage (0 .. 4095), bits 12 - 13 the stage (0 fresh, 1 stale, 2 rotten),
    ///   bit 14 frozen, bit 15 soft (fat and tallow gone soft in the heat).
    ///   (since 2026-11-28 22:40, user: "Lets do away with timers on items a do have midnight be the trigger for it" - no timer: bits 0 - 7 are
    ///   the midnights it's been through in its stage (TollsMask), bit 9 tomorrow's (TomorrowBit: come by in the grace before midnight, so
    ///   the next toll passes it by), bit 11 counted (CountedBit: looked over and laid out so - Stamp; food without it is new, or kept from
    ///   before, its old progress turned to midnights).)
    /// The stage, frozen and soft are part of what it is: things in different states don't stack together (ItemStack.Same).
    /// </summary>
    public static class FoodState
    {
        public const int ProgressMask = 0x0FFF, StageShift = 12, StageMask = 0x3000, FrozenBit = 0x4000, SoftBit = 0x8000, StateMask = 0xF000;
        public const int Fresh = 0, Stale = 1, Rotten = 2;
        /// <summary>A stage's length in progress units (the old timer's - only to read food kept from before it went, Stamp).</summary>
        public const int StageUnits = 4096;
        /// <summary>Midnights gone by in its stage; tomorrow's (the next toll passes it by); counted (laid out the midnight way - 2026-11-28 22:40).</summary>
        public const int TollsMask = 0x00FF, TomorrowBit = 0x0200, CountedBit = 0x0800;
        /// <summary>A toll is ringing: food first looked over now was come by just before it, in the grace, so it's tomorrow's.</summary>
        public static bool Tolling;

        /// <summary>Does it carry a state at all (meat, eggs, fat and tallow)?</summary>
        public static bool Kept(ItemStack s) => !s.IsEmpty && BeastItems.IsFoodKind(s.kind) && s.kind != ItemKind.SpoiledMeat;   // (spoiled meat carries no state: it's as far gone as it gets - 2026-10-30 03:22)
        /// <summary>Does it go on past rotten, into Spoiled Meat (raw and cooked meat - 2026-10-30 03:22, user: "lets add a spoiled meat item";
        /// chose: rotten meat left long enough turns into it)? It takes another stage's time, rotten.</summary>
        public static bool SpoilsAway(ItemStack s) => !s.IsEmpty && (s.kind == ItemKind.RawMeat || s.kind == ItemKind.CookedMeat || s.kind == ItemKind.SmokedMeat);
        /// <summary>Does it go off (everything kept but tallow and Dried Meat, which keep - dried since 2026-11-02 22:20)?</summary>
        public static bool Spoils(ItemStack s) => Kept(s) && !BeastItems.IsTallow(s) && s.kind != ItemKind.DriedMeat;
        /// <summary>Does it go soft and melt in the heat (fat and tallow)?</summary>
        public static bool Softens(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.Fat;

        public static int Stage(ItemStack s) => Kept(s) ? (s.life & StageMask) >> StageShift : Fresh;
        public static bool Frozen(ItemStack s) => Kept(s) && (s.life & FrozenBit) != 0;
        public static bool Soft(ItemStack s) => Softens(s) && (s.life & SoftBit) != 0;
        /// <summary>The same state - so they can stack (anything that carries none always is).</summary>
        public static bool SameState(ItemStack a, ItemStack b) => !Kept(a) || (a.life & StateMask) == (b.life & StateMask);

        public static void SetFrozen(ref ItemStack s, bool on) => s.life = (ushort)(on ? s.life | FrozenBit : s.life & ~FrozenBit);
        public static void SetSoft(ref ItemStack s, bool on) => s.life = (ushort)(on ? s.life | SoftBit : s.life & ~SoftBit);

        /// <summary>Midnights each stage lasts (were world days, on a timer, till 2026-11-28 22:40): raw meat 1, cooked meat 2, well done 3,
        /// burnt 4, smoked 8, a raw egg 3, a cooked one 2, raw fat 2.</summary>
        public static int TollsPerStage(ItemStack s) => Mathf.RoundToInt(DaysPerStage(s));
        static float DaysPerStage(ItemStack s)
        {
            switch (s.kind)
            {
                case ItemKind.RawMeat: return 1f;
                case ItemKind.CookedMeat: return (BeastItems.Doneness(s) == 2 ? 4f : BeastItems.Doneness(s) == 1 ? 3f : 2f) * (BeastItems.IsSmoked(s) ? 4f : 1f);   // (smoked keeps four times as long - 2026-11-02, CampfireRigs)   // (well done keeps longer, burnt longer still - 2026-10-30 01:22)
                case ItemKind.SmokedMeat: return 8f;   // (four times cooked meat's - 2026-11-02 22:20)
                case ItemKind.Egg: return s.uses == 1 ? 2f : 3f;
                case ItemKind.Fat: return 2f;
                default: return 0f;
            }
        }

        /// <summary>
        /// Food lying on the world - on a crafting table, in a campfire or on its rig, in a body's box, dropped - is the Toll's token for
        /// food (2026-11-04 20:16, user: "Lets add tokens to plants food and torches"): it goes on whether you're near or not. Since
        /// 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod", it keeps the grace as carried food does: its stage fills through the
        /// day by the world's clock, kept comfortable (Ripen - CarriedHeat feeds it the days gone by), and a stage filled turns only when the
        /// Toll rings (TollTurn) - so food put down in the hour before midnight is nowhere near full, and that toll passes it by.
        /// </summary>
        public static void Ripen(ref ItemStack s, float days, bool drift = true)   // (drift: and come round to Comfortable - not a dropped thing, which takes on its spot's own, 2026-11-07 00:48)
        {
            if (s.IsEmpty || days <= 0f) return;
            // (and coming round to Comfortable, a step every TempStepEvery seconds of a 90-minute day - its own temperature, 2026-11-07)
            if (drift && HasTemp(s)) Drift(ref s, 0, Mathf.Max(1, Mathf.RoundToInt(days * 5400f / TempStepEvery)));
            if (s.inside != null) for (int i = 0; i < s.inside.Length; i++) Ripen(ref s.inside[i], days, drift);
            Stamp(ref s);   // (no timer now - only looked over, so food come by in the grace is marked tomorrow's: 2026-11-28 22:40)
        }
        /// <summary>Its stage at midnights, worst first, for picking the stalest (2026-11-28 22:40).</summary>
        public static int Staleness(ItemStack s) => Stage(s) * 256 + ((s.life & CountedBit) != 0 ? s.life & TollsMask : 0);
        /// <summary>Food looked over the first time (2026-11-28 22:40, user: "Lets do away with timers on items a do have midnight be the trigger for it";
        /// chose: count midnights, and keep the grace): laid out the midnight way - tomorrow's if come by in the grace before midnight (Toll.InGrace,
        /// or a toll ringing now), so that toll passes it by. Food kept from the timer's days has its progress turned to midnights. Not what's inside it.</summary>
        public static void Stamp(ref ItemStack s)
        {
            if (s.IsEmpty || !Spoils(s) || (s.life & CountedBit) != 0) return;
            int prog = s.life & ProgressMask, per = TollsPerStage(s);
            int tolls = prog > 0 && per > 0 ? Mathf.Min(per - 1, prog * per / StageUnits) : 0;   // (from before: full is one toll off turning)
            bool tomorrow = prog == 0 && (Tolling || Toll.InGrace);
            s.life = (ushort)((s.life & StateMask) | CountedBit | (tomorrow ? TomorrowBit : 0) | tolls);
        }
        /// <summary>The Toll rings: one more midnight in its stage (since 2026-11-28 22:40 - no timer; tomorrow's passed by), and once it's had
        /// TollsPerStage of them it turns - fresh to stale, stale to rotten, rotten meat to Spoiled Meat. Not while frozen (no midnight counts). Things packed inside it too. Returns what happened at worst: 0 nothing, 1 stale, 2 rotten,
        /// 3 spoiled. (Carried food's and the world's alike.)</summary>
        public static int TollTurn(ref ItemStack s)
        {
            if (s.IsEmpty) return 0;
            int worst = 0;
            if (s.inside != null) for (int i = 0; i < s.inside.Length; i++) worst = Mathf.Max(worst, TollTurn(ref s.inside[i]));
            if (!Spoils(s) || Frozen(s)) return worst;
            int st = Stage(s);
            if (st >= Rotten && !SpoilsAway(s)) return worst;
            Stamp(ref s);
            if ((s.life & TomorrowBit) != 0) { s.life = (ushort)(s.life & ~TomorrowBit); return worst; }   // (come by in the grace: this toll passes it by)
            int per = TollsPerStage(s);
            if (per <= 0) return worst;
            int tolls = (s.life & TollsMask) + 1;
            if (tolls < per) { s.life = (ushort)((s.life & ~TollsMask) | tolls); return worst; }   // (its stage not yet run through)
            if (st == Rotten) { s = ItemStack.Of(ItemKind.SpoiledMeat, s.count); return 3; }   // (rotten meat kept on: Spoiled Meat - 2026-10-30 03:22)
            st++;
            s.life = (ushort)((s.life & (FrozenBit | SoftBit)) | CountedBit | st << StageShift);
            return Mathf.Max(worst, st == Stale ? 1 : 2);
        }

        // ---- its own temperature (2026-11-07 00:11, user: "lets make food have it own temp then yes"): a food's temperature, in body steps
        // (-13 .. +13, the same scale and tiers as yours), kept in its ItemStack.wear as the step + 17 (0: not known yet - it takes on the
        // temperature round it the first time it's looked at). Carried, it drifts a step every TempStepEvery seconds toward yours; lying on the
        // world, toward Comfortable (0). It freezes at Freezing (-8) and thaws back at Comfortable (-1); at Scorching (+8) the heat cooks it; a
        // bite fills more Warm, less Chilly or Cold (CarriedHeat.FillFactorOf); its picture glows its colour. Fresh off a fire it's Warm (+4).
        // Two stacks at different temperatures don't stack till they match (ItemStack.Same compares wear; Durability.Used leaves food be).
        public const int FreezeAt = -8, ThawAt = -1, CookAt = 8, OffFire = 4, TempMin = -13, TempMax = 13;
        /// <summary>Seconds it takes a food to warm or cool a step toward what's round it.</summary>
        public const float TempStepEvery = 20f;
        /// <summary>Has it a temperature of its own yet?</summary>
        public static bool HasTemp(ItemStack s) => (Kept(s) || Heats(s)) && s.wear != 0;
        /// <summary>Hot metal that keeps a temperature of its own too (2026-11-17 22:26): a fired crucible (any - it heats in the furnace's fire, its metal
        /// melting once it's as hot as can be, since 2026-11-18 00:14; one of molten metal till then), and what's cast from it (the
        /// rot iron pieces) - cooled to Warm or below it hasn't one any more (so it stacks with the rest again); molten metal cooled below
        /// Scorching sets in its crucible (Crucibles.Settle).</summary>
        public static bool Heats(ItemStack s) => !s.IsEmpty && (s.kind == ItemKind.ClayCrucible || s.kind == ItemKind.WroughtIronIngot || RotIronPiece.Is(s.kind));
        /// <summary>How hot metal glows (2026-11-21 21:52 - RotOverlay.Hot): its steps over Warm (OffFire), 1 - 9 as hot as it gets (TempMax); 0 for
        /// anything not hot metal, or cooled to Warm.</summary>
        public static int HeatLevel(ItemStack s) => Heats(s) && HasTemp(s) ? Mathf.Clamp(Temp(s, 0) - OffFire, 0, TempMax - OffFire) : 0;
        /// <summary>How hot metal glows, in eighths of a level (0 - 72), smooth between its levels (2026-11-22 03:13, user: "let make the transition
        /// between heat levels smooth"): its level less how far the cooling clock is toward its next step (CarriedHeat.StepPhase) - so it fades on
        /// all the way down to the next level as the step comes. still: not cooling (in a lit furnace's pit) - its level as it is.</summary>
        public static int GlowStep(ItemStack s, bool still = false)
        {
            int lv = HeatLevel(s);
            if (lv <= 0) return 0;
            if (!still && Temp(s, 0) < CarriedHeat.Step)   // (heating toward yours - 2026-11-23 03:13: on up toward its next level as the step comes)
                return Mathf.Clamp(Mathf.RoundToInt((lv + CarriedHeat.StepPhase) * 8f), 0, (TempMax - OffFire) * 8);
            return Mathf.Clamp(Mathf.RoundToInt((lv - (still ? 0f : CarriedHeat.StepPhase)) * 8f), 0, (TempMax - OffFire) * 8);
        }
        /// <summary>Its temperature in steps - or, if it hasn't one yet, round (what it'd take on).</summary>
        public static int Temp(ItemStack s, int round) => HasTemp(s) ? Mathf.Clamp(s.wear - 17, TempMin, TempMax) : round;
        /// <summary>Sets its temperature (food only).</summary>
        public static void SetTemp(ref ItemStack s, int t) { if (Kept(s) || Heats(s)) s.wear = (ushort)(Mathf.Clamp(t, TempMin, TempMax) + 17); }
        /// <summary>A step toward toward (by up to steps); taking it on outright if it hadn't a temperature yet. Then frozen at Freezing, thawed
        /// at Comfortable. Things packed inside it too (a backpack).</summary>
        public static void Drift(ref ItemStack s, int toward, int steps)
        {
            if (s.IsEmpty) return;
            if (s.inside != null) for (int i = 0; i < s.inside.Length; i++) Drift(ref s.inside[i], toward, steps);
            // metal: toward what's round it, up as well as down (since 2026-11-23 03:13, user: "ok lets make metel heat up and glow when it hot" - "i ment in ivintory"; only ever down, 2026-11-17 22:26 - 03:13) - carried, toward
            // your own temperature, so it heats in your pack when you're hotter than Warm and glows once it's over it (HeatLevel); with nothing hotter
            // than Warm round it, it's let go of its temperature at Warm (it stacks with the rest again); molten metal set below Scorching
            if (Heats(s))
            {
                if (!HasTemp(s) && toward <= OffFire) return;
                int h = HasTemp(s) ? Temp(s, toward) : OffFire;
                if (steps > 0) h = h < toward ? Mathf.Min(toward, h + steps) : Mathf.Max(toward, h - steps);
                SetTemp(ref s, h);
                if (Crucibles.Molten(s) && h < CookAt) Crucibles.Settle(ref s);
                else if (!Crucibles.Molten(s) && h <= OffFire && toward <= OffFire) s.wear = 0;
                return;
            }
            if (!Kept(s)) return;
            int t = HasTemp(s) ? Temp(s, toward) : toward;
            if (HasTemp(s) && steps > 0) t = t < toward ? Mathf.Min(toward, t + steps) : Mathf.Max(toward, t - steps);
            SetTemp(ref s, t);
            if (!Frozen(s) && t <= FreezeAt) { SetFrozen(ref s, true); SetSoft(ref s, false); }
            else if (Frozen(s) && t >= ThawAt) SetFrozen(ref s, false);
        }

        /// <summary>Put before its name: "Frozen " or "Soft ", then "Stale " or "Rotten ".</summary>
        public static string Prefix(ItemStack s)
        {
            if (!Kept(s)) return "";
            string p = Frozen(s) ? "Frozen " : Soft(s) ? "Soft " : "";
            int st = Stage(s);
            return p + (st == Stale ? "Stale " : st == Rotten ? "Rotten " : "");
        }
        /// <summary>How much of its usual filling it gives: fresh all of it, stale 60%, rotten a quarter.</summary>
        public static float FoodScale(ItemStack s) { int st = Stage(s); return st == Rotten ? 0.25f : st == Stale ? 0.6f : 1f; }
        public static string EatNote(ItemStack s, string usual)
        {
            int st = Stage(s);
            return st == Rotten ? "it's rotten - you force it down, and your stomach turns" : st == Stale ? usual + " - it's gone a little off" : usual;
        }
        /// <summary>After eating it: rotten food costs 2 health.</summary>
        public static void AfterEating(ItemStack s, PlayerStats stats)
        {
            if (stats == null) return;
            // spoiled meat makes you sick (2026-10-30 03:22): it costs 4 health, and it comes back up - 3 hunger lost, more than the bite gave
            if (!s.IsEmpty && s.kind == ItemKind.SpoiledMeat) { stats.Hurt(4f); stats.Drain(3f); return; }
            if (Stage(s) == Rotten) stats.Hurt(2f);
        }
        /// <summary>The state of one cooked from <paramref name="raw"/>: as stale or rotten as it was, thawed and set by the fire, and
        /// tallow always fresh (it keeps).</summary>
        public static ushort CookedLife(ItemStack raw, ItemStack cooked) => Spoils(cooked) && Kept(raw) ? (ushort)(raw.life & StageMask) : (ushort)0;

        /// <summary>The tint its picture is drawn with: frosted blue frozen, a waxy yellow soft (stale and rotten: RotOverlay, in the picture itself).</summary>
        public static Color Tint(ItemStack s, float bright)
        {
            Color c = Color.white;
            if (Kept(s))
            {
                // (stale and rotten are worked into its picture since 2026-10-30 03:44 - RotOverlay - so only frozen and soft tint it now)
                if (BeastItems.IsSmoked(s)) c *= new Color(0.8f, 0.68f, 0.58f);   // (smoked: darker, browner - 2026-11-02)
                // (frozen: frosted over in its picture since 2026-11-06 - RotOverlay.Frost - no longer tinted blue)
                if (Soft(s) && !Frozen(s)) c *= new Color(1f, 0.94f, 0.78f);
            }
            return new Color(c.r * bright, c.g * bright, c.b * bright, 1f);
        }
    }

    /// <summary>
    /// Your body's temperature working on what you carry (2026-10-29 23:33; chose all four: food spoils by warmth, freezing and thawing,
    /// heat melts and softens, fire things burn differently) - the hotbar, the pack, the making grid, the hands and what's worn, what's on
    /// the cursor, and what's packed inside a carried backpack. Ticked by BodyHeat (so not in creative).
    /// - Spoiling: meat, eggs and raw fat go fresh -> stale -> rotten, each stage DaysPerStage world days kept comfortable; faster warm
    ///   (no timer since 2026-11-28 22:40: a stage is TollsPerStage midnights, counted at each toll - FoodState.TollTurn; food come by in the
    ///   grace before midnight is tomorrow's, passed by once - FoodState.Stamp)
    ///   (on the Toll since 2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll": a stage fills through the day, warmth and cold working on it as below, and once full it turns
    ///   only when the Toll rings - OnToll; food come by in the grace before midnight is far from full, so that toll passes it by)
    ///   (since 2026-11-06 16:14, user: "Lets change how food is afectid by temp hot cooks it till it burnt and cold freezez it making it in edibule but lock at its current sate of spoil": warmth and cold
    ///   no longer hurry or slow it - it goes at its own pace, and stops dead while frozen; the heat cooks instead, below). Tallow keeps.
    ///   Stale food fills 60%; rotten a quarter, and costs 2 health.
    /// - Freezing: Freezing or colder (step -8 or under; Cold, -5, until 2026-11-07 00:03, user: "lets make it so only scorching cooks and freezing freezes the food") for 90 s, and food you carry freezes - it can't be eaten until it thaws, which it
    ///   does once you've been Comfortable or warmer for 60 s (or it's cooked). Chilly and Cold neither freeze nor thaw.
    /// - Cooking in the heat (2026-11-06 16:14, user: "Lets change how food is afectid by temp hot cooks it till it burnt and cold freezez it making it in edibule but lock at its current sate of spoil"): Hot or hotter, the meat you carry cooks a step every CookEvery seconds of heat -
    ///   Scorching 2x, Molten 4x (45 s, about 22 s; Hot cooked too, 90 s, until 2026-11-07 00:03 - only Scorching and hotter now): raw to cooked, cooked to well-done, well-done to burnt, and there it stops.
    ///   Frozen meat thaws first. As stale or rotten as it was (BeastItems.Cooked). Raw fat renders to tallow the same way (since 2026-11-07 00:48, user: "ok droped food does not cook also have fat trun to tallow in heat"); eggs don't cook so.
    /// - Heat: Hot (+5 or over) for 45 s and fat and tallow go soft; kept Hot, a soft stack loses one every 60 s, melted away. Cooled to
    ///   Warm or under (+1) for 60 s, it sets again.
    /// - Fire: a lit Burning Plank burns down faster the colder and wetter you are (BurnRate: 1 - 0.06 per step, x(1 + 0.8 wet) -
    ///   Cold and soaked about 2.5x, Hot about 0.6x); and a lit torch or burning plank goes out with your head under water.
    /// </summary>
    public static class CarriedHeat
    {
        public const float FreezeAfter = 90f, ThawAfter = 60f, SoftenAfter = 45f, SetAfter = 60f, MeltEvery = 60f;
        /// <summary>Seconds of Hot it takes the meat you carry to cook a step (Scorching twice as fast, Molten four times) - 2026-11-06 16:14.</summary>
        public const float CookEvery = 90f;
        /// <summary>The step your body's at, as it works on what you carry (BodyHeat.ItemStep), as of the last tick.</summary>
        public static int Step { get; private set; }

        /// <summary>
        /// The glow round a food's picture (2026-11-06 17:15; since 2026-11-07 00:11, user: "lets make food have it own temp then yes", the food's own
        /// temperature - FoodState.Temp - not yours): the colour of its temperature tier (TempColors, true colour - blues cold, ambers and reds
        /// hot), none Comfortable; stronger the further from Comfortable (Chilly and Warm faint, Frozen and Molten strongest), and pulsing as it
        /// nears what's coming - freezing, or the next step of cooking - faster the nearer. False when there's no glow.
        /// </summary>
        public static bool Glow(ItemStack s, out Color color)
        {
            color = Color.clear;
            int t = FoodState.Temp(s, Step), tier = (int)BodyHeat.TierOf(t);
            if (tier == 0) return false;
            float strength = 0.2f + 0.2f * Mathf.Abs(tier);   // (0.4 .. 1)
            float near = Progress(s, out float pf, out _) ? pf : 0f;
            if (near > 0f) strength += 0.22f * near * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (2.5f + 6f * near)));
            var c = TempColors.Of(t);
            color = new Color(c.r, c.g, c.b, Mathf.Clamp01(strength));
            return true;
        }
        /// <summary>
        /// How far a carried food has got toward what's coming to it next (2026-11-07 00:01; by its own temperature since 2026-11-07 00:11):
        /// cooking (it's Scorching or hotter: raw or cooked meat not yet burnt) - the heat soaked up toward its next step, an ember orange; or
        /// freezing (you're Freezing or colder and it isn't frozen yet) - how far it's cooled from Comfortable (-1) toward Freezing (-8), an icy
        /// blue. False when neither's under way.
        /// </summary>
        public static bool Progress(ItemStack s, out float f, out Color color)
        {
            f = 0f; color = Color.clear;
            if (s.IsEmpty || !FoodState.Kept(s) || FoodState.Frozen(s)) return false;
            int t = FoodState.Temp(s, Step);
            if (t >= FoodState.CookAt && BeastItems.Cooks(s))   // (fat too: rendered to tallow - 2026-11-07 00:48)
            { f = Mathf.Clamp01(cookClock / CookEvery); color = new Color(0.9f, 0.46f, 0.14f); }
            else if (Step <= FoodState.FreezeAt && t < -1)
            { f = Mathf.Clamp01((-1f - t) / (-1f - FoodState.FreezeAt)); color = new Color(0.56f, 0.78f, 0.98f); }
            return f > 0f;
        }
        /// <summary>
        /// How much a bite of this food fills you at its own temperature (2026-11-07 00:06, user: "lets have worm give a bonuse and chilly and
        /// cold take away" - "i meant the temp of the food"; chose Warm +25%, Chilly -15%, Cold -30%): Warm 1.25, Chilly 0.85, Cold 0.7; 1
        /// otherwise.
        /// </summary>
        public static float FillFactorOf(ItemStack s)
        {
            switch (BodyHeat.TierOf(FoodState.Temp(s, Step)))
            {
                case BodyHeat.Tier.Warm: return 1.25f;
                case BodyHeat.Tier.Chilly: return 0.85f;
                case BodyHeat.Tier.Cold: return 0.7f;
                default: return 1f;
            }
        }
        static Texture2D glowTex;
        /// <summary>A soft round glow, white, fading to nothing at its edge - tinted when drawn.</summary>
        public static Texture2D GlowTexture()
        {
            if (glowTex != null) return glowTex;
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Food Temperature Glow", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            t.SetPixels(px); t.Apply();
            return glowTex = t;
        }

        /// <summary>How fast a lit Burning Plank you carry burns down, against its usual (Inventory.BurnLitPlanks).</summary>
        public static float BurnRate { get; private set; } = 1f;

        static float coldFor, warmFor, hotFor, coolFor, meltClock, tick, cookClock, tempClock;
        /// <summary>The temperature clock (2026-11-22 03:13, user: "let make the transition between heat levels smooth"): how many steps it's taken, and
        /// how far it is toward its next (0 - 1). Hot metal cools on it wherever it is - carried, lying out (DroppedItems), set down (Crucibles) - so
        /// its glow can be drawn between its levels by how near the next step is (FoodState.GlowStep).</summary>
        public static int StepCount { get; private set; }
        public static float StepPhase { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Begin(); if (glowTex != null) Object.Destroy(glowTex); glowTex = null; }
        // (on the Toll: food's stages turn there - 2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll")
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void HookToll() { Toll.Tolled -= OnToll; Toll.Tolled += OnToll; Toll.Tolled -= OnWorldToll; Toll.Tolled += OnWorldToll; }

        /// <summary>The Toll rings: the food lying on the world whose stage has filled turns, wherever it is - near you or far off (FoodState.TollTurn;
        /// 2026-11-04 20:16, user: "Lets add tokens to plants food and torches" (chose: keep them going while away)).</summary>
        public static void OnWorldToll()
        {
            FoodState.Tolling = true;   // (food not looked over yet was come by in the grace: tomorrow's - 2026-11-28 22:40)
            try
            {
                RipenWorld(true);   // (what's gone by since it was last fed, first)
                TableStore.AgeFood();
                Campfires.AgeFood();
                PlayerRemains.AgeFood();
                DroppedItems.AgeFood();
            }
            finally { FoodState.Tolling = false; }
        }

        // the world's food ripened by the world's clock (comfortable: it isn't carried), fed every 1/360 of a day (15 s of a 90-minute day) -
        // the days gone by since, up to four at once (a long skip of the clock) - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod"
        static double worldFedAt = -1.0;
        static void RipenWorld(bool now = false)
        {
            var w = BlockWorld.Instance;
            if (w == null || w.IsLoading) { worldFedAt = -1.0; return; }
            double t = w.dayCount + (double)w.timeOfDay;
            if (worldFedAt < 0.0 || t < worldFedAt) { worldFedAt = t; return; }   // (a world opened, or the clock turned back: counted from here)
            float days = Mathf.Min((float)(t - worldFedAt), 4f);
            if (!now && days < 1f / 360f) return;
            worldFedAt = t;
            TableStore.RipenFood(days);
            Campfires.RipenFood(days);
            PlayerRemains.RipenFood(days);
            DroppedItems.RipenFood(days);
        }

        /// <summary>The Toll rings: every carried food whose stage has filled (its progress at the top, ProgressMask) turns - fresh to
        /// stale, stale to rotten, rotten meat to Spoiled Meat. Not while frozen (it waits, full, for a toll after it thaws).</summary>
        public static void OnToll()
        {
            var inv = Inventory.Instance;
            if (inv == null) return;
            FoodState.Tolling = true;
            try
            {
                inv.VisitCarried((ref ItemStack s) =>
                {
                    if (s.IsEmpty) return;
                    FoodState.TollTurn(ref s);
                });
            }
            finally { FoodState.Tolling = false; }
            // (no word of it since 2026-11-29 00:10, user: "lets get rid of the message intirly")
        }
        /// <summary>A world opened: the clocks started again.</summary>
        // ---- hot in the hand (2026-11-17 01:12, user: "lets make wooden tongs"; chose: they hold hot things): a thing Scorching or hotter (its own
        // temperature at FoodState.CookAt or above - food off the heat now; hot metal once it's in) held bare in either hand - the hotbar's selected
        // slot or the left hand - burns you, 1 every HotHurtEvery seconds, unless Wooden Tongs are in the other hand (or either). Said once a spell.
        public const float HotHurtEvery = 1.5f;
        static float hotHandClock; static bool hotSaid;
        /// <summary>Too hot to hold bare-handed?</summary>
        public static bool TooHotToHold(ItemStack s) => !s.IsEmpty && FoodState.HasTemp(s) && FoodState.Temp(s, 0) >= FoodState.CookAt;
        static void HotHands(BodyHeat body, Inventory inv, float dt)
        {
            var held = inv.Held; var left = inv.LeftItem;
            // (2026-11-17 22:19, user: "lets also make it so holding hot items in hand on the tool bar causes u to be hurt and when a tong is in the left
            // hand the item is held buy it"): the hot thing in your hand from the hotbar burns you unless Wooden Tongs in the left hand hold it
            // (PlayerModel.TongLoad shows it in their tips); a hot thing in the left hand itself always burns. Tongs in the hotbar hand no longer help.
            bool tongs = !left.IsEmpty && WoodenTongs.Is(left.kind);
            bool heldHot = TooHotToHold(held), leftHot = TooHotToHold(left);
            // the tongs wear as they take the heat (2026-11-17 22:16, user: "ok lets mark them as tear 1 nad give them durabilty"): 1 of their life
            // every HotHurtEvery seconds they hold something too hot (110, made of their usual parts - about 2 3/4 minutes of hot holding)
            if (tongs && heldHot)
            {
                hotSaid = false; hotHandClock += dt;
                if (hotHandClock < HotHurtEvery) return;
                hotHandClock -= HotHurtEvery;
                inv.WearLeft(1);
                return;
            }
            if (!(heldHot || leftHot)) { hotHandClock = 0f; hotSaid = false; return; }
            if (!hotSaid) { hotSaid = true; inv.Note(leftHot ? "it's too hot to hold bare-handed" : "it's too hot to hold bare-handed - Wooden Tongs in your left hand would take it"); }
            hotHandClock += dt;
            if (hotHandClock < HotHurtEvery) return;
            hotHandClock -= HotHurtEvery;
            var stats = body.GetComponent<PlayerStats>();
            if (stats != null && !PlayerStats.Dead) stats.Hurt(1f);
        }

        /// <summary>Creative: fire things burn at their usual rate.</summary>
        public static void Usual() { BurnRate = 1f; }
        public static void Begin() { coldFor = warmFor = hotFor = coolFor = meltClock = tick = cookClock = tempClock = 0f; worldFedAt = -1.0; BurnRate = 1f; Step = 0; }

        /// <summary>How fast the heat cooks the meat you carry at a body step: Scorching 2x, Molten 4x; none cooler (Hot cooked too, 1x, until
        /// 2026-11-07 00:03, user: "lets make it so only scorching cooks and freezing freezes the food").</summary>
        public static float CookRate(int step)
        {
            switch (BodyHeat.TierOf(step))
            {
                case BodyHeat.Tier.Scorching: return 2f;
                case BodyHeat.Tier.Molten: return 4f;
                default: return 0f;
            }
        }

        public static void Tick(BodyHeat body, BlockWorld world, Inventory inv, float dt)
        {
            if (body == null || world == null || inv == null) return;
            HotHands(body, inv, dt);
            int step = body.ItemStep; Step = step;   // (the body's step - or creative's own, since 2026-10-31: food goes off and freezes there too)
            BurnRate = Mathf.Clamp((1f - 0.06f * step) * (1f + 0.8f * body.Wet), 0.4f, 2.5f);

            // how long you've been cold, warm, hot and cooled (Chilly and Warm in between: neither, slipping back)
            // (each held at its own threshold, so a long spell doesn't carry over into the tiers in between)
            if (step <= -8) { coldFor = Mathf.Min(FreezeAfter, coldFor + dt); warmFor = 0f; }   // (Freezing or colder - it was Cold, -5, till 2026-11-07 00:03)
            else if (step >= -1) { warmFor = Mathf.Min(ThawAfter, warmFor + dt); coldFor = 0f; }
            else { coldFor = Mathf.Max(0f, coldFor - dt); warmFor = Mathf.Max(0f, warmFor - dt); }
            if (step >= 5) { hotFor = Mathf.Min(SoftenAfter, hotFor + dt); coolFor = 0f; }
            else if (step <= 1) { coolFor = Mathf.Min(SetAfter, coolFor + dt); hotFor = 0f; }
            else { hotFor = Mathf.Max(0f, hotFor - dt); coolFor = Mathf.Max(0f, coolFor - dt); }

            // the things themselves: looked over once a second
            tick += dt;
            if (tick < 1f) return;
            float secs = tick; tick = 0f;
            RipenWorld();   // (and the food lying on the world, by the clock - 2026-11-04 20:35)

            // (spoiling has no timer since 2026-11-28 22:40 - it goes by midnights, OnToll; below the food's only looked over, Stamp)

            bool melt = false;
            if (hotFor >= SoftenAfter) { meltClock += secs; if (meltClock >= MeltEvery) { meltClock = 0f; melt = true; } }
            else meltClock = 0f;
            bool douse = body.HeadUnder;
            // the heat's cooking: a step each CookEvery seconds of it, faster the hotter (2026-11-06 16:14)
            float cr = CookRate(step);
            bool cook = false;
            if (cr > 0f) { cookClock += secs * cr; if (cookClock >= CookEvery) { cookClock -= CookEvery; cook = true; } }
            else cookClock = Mathf.Max(0f, cookClock - secs);   // (cooled: what heat it had soaked up slips away)

            // its own temperature, a step toward yours every TempStepEvery seconds (2026-11-07 00:11, user: "lets make food have it own temp then yes")
            tempClock += secs;
            int drift = 0;
            if (tempClock >= FoodState.TempStepEvery) { drift = Mathf.FloorToInt(tempClock / FoodState.TempStepEvery); tempClock -= drift * FoodState.TempStepEvery; }
            StepCount += drift; StepPhase = tempClock / FoodState.TempStepEvery;   // (the one clock hot metal cools by, everywhere - 2026-11-22)

            int froze = 0, thawed = 0, softened = 0, set = 0, melted = 0, staled = 0, rotted = 0, doused = 0, spoiled = 0, cooked = 0, burnt = 0, rendered = 0;
            inv.VisitCarried((ref ItemStack s) =>
            {
                if (s.IsEmpty) return;
                if (douse && (s.kind == ItemKind.Torch || s.kind == ItemKind.BurningPlank)) { s = s.Doused; doused++; return; }
                // metal too: toward yours, a step every TempStepEvery - cooling in your pack, or heating in it when you're hot, glowing over Warm
                // (2026-11-23 03:13, user: "ok lets make metel heat up and glow when it hot" - "i ment in ivintory"; carried hot metal kept its heat till then - only dropped, set down or in a furnace gone out did it cool)
                if (FoodState.Heats(s)) { FoodState.Drift(ref s, step, drift); return; }
                if (!FoodState.Kept(s)) return;

                // its own temperature, toward yours - frozen once it's Freezing, thawed once it's back to Comfortable (FoodState.Drift; it
                // went by how long you'd been cold or warm till 2026-11-07 00:11)
                bool wasFrozen = FoodState.Frozen(s);
                FoodState.Drift(ref s, step, drift);
                if (!wasFrozen && FoodState.Frozen(s)) froze++; else if (wasFrozen && !FoodState.Frozen(s)) thawed++;

                // cooked by the heat once it's Scorching itself: raw to cooked, on to well-done, and burnt - there it stops (as stale or rotten
                // as it was, as hot as it was)
                if (cook && !FoodState.Frozen(s) && FoodState.Temp(s, step) >= FoodState.CookAt && BeastItems.Cooks(s))   // (and fat rendered to tallow - 2026-11-07 00:48, user: "ok droped food does not cook also have fat trun to tallow in heat")
                {
                    int n = s.count, was = FoodState.Temp(s, step);
                    var c = BeastItems.Cooked(s);
                    c.count = n;
                    FoodState.SetTemp(ref c, was);
                    s = c;
                    if (s.kind == ItemKind.Fat) rendered++; else if (BeastItems.Doneness(s) == 2) burnt++; else cooked++;
                }

                // fat: soft in the heat, set again cooled, melting away while it's kept hot
                if (FoodState.Softens(s) && !FoodState.Frozen(s))
                {
                    if (!FoodState.Soft(s) && hotFor >= SoftenAfter) { FoodState.SetSoft(ref s, true); softened++; }
                    else if (FoodState.Soft(s) && coolFor >= SetAfter) { FoodState.SetSoft(ref s, false); set++; }
                    if (melt && FoodState.Soft(s))
                    {
                        melted++;
                        if (--s.count <= 0) { s = default; return; }
                    }
                }

                // going off: no timer (2026-11-28 22:40) - it turns at midnights (OnToll); here it's only looked over, so food come by in the
                // grace before midnight is marked tomorrow's
                FoodState.Stamp(ref s);
            });

            // a word about it (the one that matters most)
            string say = doused > 0 ? "your flame hisses out in the water"
                : burnt > 0 ? "the heat has burnt the meat you carry"
                : cooked > 0 ? "the heat is cooking the meat you carry"
                : rendered > 0 ? "the heat has rendered the fat you carry down to tallow"
                : melted > 0 ? "some of the fat in your pack has melted and run"
                : spoiled > 0 ? "some meat you carry has spoiled - it's a slumped, mouldering lump now"
                : rotted > 0 ? "something you carry has gone rotten"
                : froze > 0 ? "the food you carry has frozen solid"
                : softened > 0 ? "the fat you carry is going soft in the heat"
                : thawed > 0 ? "the food you carry has thawed"
                : set > 0 ? "the fat you carry has set again"
                : staled > 0 ? "some of your food is going off"
                : null;
            if (say != null) inv.Note(say);
        }
    }
}
