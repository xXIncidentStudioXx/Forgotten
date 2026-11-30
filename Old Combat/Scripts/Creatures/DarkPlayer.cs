using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// The Dark Player (2026-10-24, user: "add Dark Player, a creative-only hostile mob for testing"): a sparring foe
    /// for the fighting - the player's own build, all in shadow, with two red eyes, holding a stick. It walks up to you in
    /// the ready stance and fights as you do: the same seven swings and the stab, the same timings (Combat's stick,
    /// SwingSlow), and the same nine blocks - so hits, parries and blocks can be tried both ways.
    ///
    /// - It swings once you're in its reach and it faces you; the blow lands partway through the release if you're still
    ///   within its reach in front of it. Your guard stops it only where your weapon meets its stick (Combat.ParryWith).
    /// - Winding a blow up at it, about half the time it raises a block just before yours comes (the block for the side
    ///   yours comes from). Blocked, your blow stops dead (Combat.BlockedAt); otherwise it's hurt and flinches - a blow
    ///   it was winding up is broken off. It flashes dark red when hurt (HurtFlash).
    /// - 10 health (a stick does 1.5, an overhead 2.5); dead, it falls back and is gone a few seconds later.
    /// - Creative only: put down from its spawn on the CREATURES page; outside creative it vanishes. Not saved with the world.
    /// </summary>
    public class DarkPlayer : MonoBehaviour
    {
        public static readonly List<DarkPlayer> All = new List<DarkPlayer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); bodyMat = null; eyeMat = null; stickMat = null; }

        public const float MaxHealth = 10f;
        const float Scale = PlayerModel.Scale;
        const float Height = 1.82f * Scale, Radius = 0.3f;
        // its walking, by your rules (2026-10-24, user: "update the dark player to use these"): your top speed, halved in the ready stance
        // (it's always in it), backing up at half, sideways at 0.4 (PlayerController's ReadySpeedFactor, backSpeedFactor, crouchSpeedFactor)
        const float FullSpeed = 3f, ReadyFactor = 0.5f, BackFactor = 0.5f, SideFactor = 0.4f, TurnRate = 260f;
        const float WalkSpeed = FullSpeed * ReadyFactor;   // (1.5: forward in the ready stance)
        // and your side step: full speed (no ready halving) for SideStepTime, easing back over the last SideStepEase - it side-steps
        // your blow, now and then, instead of blocking it (SideStepChance of the times it doesn't block)
        const float SideStepTime = 0.5f, SideStepEase = 0.15f, SideStepCooldown = 1f, SideStepChance = 0.5f;   // (as yours since 23:37: shorter, and a cooldown)
        float sideStepAt = -10f;
        Vector2 sideStepKeys;   // (the way it steps, as movement keys - see KeysFor)
        bool willStep;
        // a side step isn't only a dodge (user: "side stepping could be used to reposition a swing"): picking a blow, now and then it
        // side-steps the way that blow needs and swings out of the step, RepositionLead into it
        const float RepositionChance = 0.4f, RepositionLead = 0.4f;
        // crouching to reach you (2026-10-24, user: "if he's standing on a block he tries to swing standing - he should crouch to land those
        // hits"; then "just use what the player can do - no new animations"): above you by CrouchAbove or more it crouches as you do (Shift) -
        // your crouch pose (PlayerModel.Walk's: the hips down to 0.5 and back 0.08, the legs reaching the feet, bent over 0.32, chest 0.12,
        // neck and head down), eased in and out. Crouched it goes at your crouching speed (0.4) and doesn't side-step (you can't, crouched)
        const float CrouchAbove = 0.5f, CrouchSpeed = 0.4f;
        const float StandHips = 0.95f, CrouchHips = 0.5f, CrouchHipsBack = -0.08f, CrouchSpine = 0.32f, CrouchChest = 0.12f, CrouchHead = -0.38f;   // (the player's)
        const float CrouchDrop = (StandHips - CrouchHips) * Scale;   // (how much lower it is, crouched)
        float crouch01;
        // and, as yours, its blows come from the way it's walking (2026-10-24, user: "make sure it follows the need to move in the direction
        // to do the swings"): it picks a blow, walks the way that gives it (Combat.Wind's sectors) for AimWalk, then swings - still walking
        // that way through the wind-up. Standing still is the overhead; a combo's next blow needs no walking, as yours.
        const float AimWalk = 0.3f;
        bool aiming; float aimUntil; Vector2 aimKeys; Combat.Blow aimBlow;
        // the movement keys that give each blow (x: + walking left, y: + forward - as Combat reads them)
        static Vector2 KeysFor(Combat.Blow b)
        {
            switch (b)
            {
                case Combat.Blow.SlashRight: return new Vector2(1f, 0f);
                case Combat.Blow.DownRight: return new Vector2(1f, 1f);
                case Combat.Blow.DownLeft: return new Vector2(-1f, 1f);
                case Combat.Blow.SlashLeft: return new Vector2(-1f, 0f);
                case Combat.Blow.UpLeft: return new Vector2(-1f, -1f);
                case Combat.Blow.Stab: return new Vector2(0f, -1f);
                case Combat.Blow.UpRight: return new Vector2(1f, -1f);
                default: return Vector2.zero;   // (the overhead: standing still)
            }
        }
        // walking those keys, by your rules: sideways 0.4, back 0.5, the two together capped at 1, at ready-stance speed - or, side-stepping
        // (full 0..1), up toward full speed
        Vector3 WalkKeys(Vector2 k, float full = 0f)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector3 wish = right * (-k.x * SideFactor) + Forward * (k.y * (k.y < 0f ? BackFactor : 1f));
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            return wish * (FullSpeed * Mathf.Lerp(ReadyFactor, 1f, full));
        }
        bool SideStep(Vector2 keys) { if (Time.time - sideStepAt < SideStepTime + SideStepCooldown) return false; sideStepAt = Time.time; sideStepKeys = keys; return true; }   // (false: still cooling down)
        const float Reach = 2.5f, StrikeRange = 1.0f, KeepOff = 0.65f, Damage = 1.5f, GuardCone = 75f;   // (StrikeRange: about the stick's reach - its hit box has to touch you, 01:27; the preview's dummy stood 0.87 away)
        // the stick's timings, as the player's (Combat: windup 0.38, release 0.2, recover 0.32 - all SwingSlow 1.8 longer)
        const float Slow = 1.8f, WindupFor = 0.38f, ReleaseFor = 0.2f, RecoverFor = 0.32f, ParryRecoverFor = 0.25f, FlinchFor = 0.4f, StaggerFor = 0.7f;
        const float BlockChance = 0.5f;
        static readonly Color BodyColour = new Color(0.07f, 0.07f, 0.09f), EyeColour = new Color(0.95f, 0.08f, 0.04f), StickColour = new Color(0.13f, 0.1f, 0.08f);

        /// <summary>Puts one down standing at feet, facing yaw (degrees).</summary>
        public static DarkPlayer Spawn(Vector3 feet, float yaw)
        {
            var go = new GameObject("Dark Player");
            go.transform.position = feet;
            var d = go.AddComponent<DarkPlayer>();
            d.yaw = yaw;
            return d;
        }

        void OnEnable() { All.Add(this); if (tieAngle == 0f) tieAngle = Random.Range(1f, 360f); }
        float tieAngle;   // (its own way to step aside when exactly on top of another: KeepApart / Unstack - picked as it comes in, not in a field initialiser, where Unity won't allow Random)
        void OnDisable() { All.Remove(this); }
        void OnDestroy() => own.Dispose();

        // ------------------------------------------------------------------ the fight

        Combat.Phase now = Combat.Phase.Idle;   // (Idle, Windup, Release, Recover, Parry, ParryRecover, Flinch)
        bool dead;
        float phaseStart, phaseLen;
        Combat.Blow blow;
        Combat.Cover cover;
        float PhaseT => phaseLen <= 0f ? 1f : Mathf.Clamp01((Time.time - phaseStart) / phaseLen);
        void Enter(Combat.Phase p, float len) { now = p; phaseStart = Time.time; phaseLen = len; }

        float health = MaxHealth, hurtAt = -10f, diedAt, yaw, vy, nextSwingAt;
        bool struck, decided, willBlock;
        // its combos (as yours: up to Combat.MaxCombo in a row, each out of the last one's end): ComboChance to chain each time
        int combo; bool chainedIn; Combat.Blow prevBlow;
        const float ComboChance = 0.55f;
        PlayerController player;

        Vector3 Forward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

        /// <summary>Its hit box: the body standing, turned with it.</summary>
        float NowHeight => Toppled ? 0.45f * Scale : Height - CrouchDrop * crouch01;   // (lower crouched; knocked over, lying low)
        public Vector3 HitCentre => transform.position + Vector3.up * (NowHeight * 0.5f);
        public Vector3 HitHalf => new Vector3(0.3f, NowHeight * 0.5f, 0.2f);
        public Quaternion HitRotation => Quaternion.Euler(0f, yaw, 0f);
        public bool Alive => !dead;

        // ------------------------------------------------------------------ formations
        // (2026-10-24, user: "formations for dark players so they try to flank you and surround you in a fight"): the Dark Players near
        // you share the ring round you - evenly spaced (two: either side of you, three: a third of the way round each, ...), the ring
        // turned to suit where they already stand, each keeping its order round you (none cross through another). Each walks round to
        // its place, as you walk - sideways, facing you, at ready speed, or a side step to get there quicker - waiting just out of reach
        // (RingWait) till it's there, and only then comes in to swing. One alone just comes straight in.
        const float FormationRange = 12f, RingWait = 1.7f, PlaceSlack = 25f, StepToPlace = 50f, StepToPlaceEvery = 1.6f;
        static int slotsFrame = -1;
        float slotYaw;          // (its place round you: the way from you to it, degrees)
        bool hasSlot;
        float nextPlaceStep;
        /// <summary>At (near enough) its place in the ring - or with no ring to keep.</summary>
        bool InPlace => !hasSlot || Mathf.Abs(Mathf.DeltaAngle(AngleRound(), slotYaw)) < PlaceSlack;
        float AngleRound()
        {
            if (player == null) return 0f;
            Vector3 d = transform.position - player.transform.position;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }
        static void Formation(PlayerController pc)
        {
            if (slotsFrame == Time.frameCount) return;
            slotsFrame = Time.frameCount;
            var ring = new List<DarkPlayer>();
            foreach (var d in All) { d.hasSlot = false; if (d != null && d.Alive && pc != null && (d.transform.position - pc.transform.position).sqrMagnitude < FormationRange * FormationRange) ring.Add(d); }
            int n = ring.Count;
            if (n < 2) return;   // (one alone: no ring)
            foreach (var d in ring) d.player = pc;
            ring.Sort((a, b) => a.AngleRound().CompareTo(b.AngleRound()));
            float step = 360f / n, bestTurn = 0f, bestCost = float.MaxValue;
            // the ring's turn that moves them least (each to the place its order round you gives it)
            for (float t = 0f; t < step; t += 3f)
            {
                float c = 0f;
                for (int i = 0; i < n; i++) { float da = Mathf.DeltaAngle(ring[i].AngleRound(), -180f + t + i * step); c += da * da; }
                if (c < bestCost) { bestCost = c; bestTurn = t; }
            }
            for (int i = 0; i < n; i++) { ring[i].slotYaw = -180f + bestTurn + i * step; ring[i].hasSlot = true; }
        }
        // the way it walks for the ring this frame: round you toward its place (sideways, as it faces you) and in or out to the range
        // it should be at - as movement keys, walked by your rules (WalkKeys)
        Vector3 FormationWalk(Vector3 to, float dist)
        {
            Formation(player);
            float off = hasSlot ? Mathf.DeltaAngle(AngleRound(), slotYaw) : 0f;
            bool there = Mathf.Abs(off) < PlaceSlack;
            float range = there ? StrikeRange * 0.85f : RingWait;
            Vector3 toYou = dist > 0.01f ? to / dist : Forward;
            Vector3 round = Vector3.Cross(Vector3.up, toYou);   // (round you - the way its angle round you shrinks)
            Vector3 v = Vector3.zero;
            if (dist > range + 0.1f) v += toYou;
            else if (dist < Mathf.Min(range - 0.15f, KeepOff)) v -= toYou;
            else if (dist < range - 0.3f) v -= toYou * 0.6f;
            if (Mathf.Abs(off) > 6f) v += round * -Mathf.Sign(off) * Mathf.Clamp01(Mathf.Abs(off) / 30f);
            if (v.sqrMagnitude < 1e-4f) return Vector3.zero;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            Vector2 keys = new Vector2(-Vector3.Dot(v, right), Vector3.Dot(v, Forward));
            if (keys.sqrMagnitude > 1f) keys.Normalize();
            // a long way round: a side step to get there quicker (not crouched, now and then)
            if (Mathf.Abs(off) > StepToPlace && crouch01 < 0.5f && Time.time >= nextPlaceStep && Mathf.Abs(keys.x) > 0.5f)
            { SideStep(new Vector2(Mathf.Sign(keys.x), 0f)); nextPlaceStep = Time.time + StepToPlaceEvery; }
            return WalkKeys(keys);
        }

        /// <summary>The nearest living Dark Player along a ray, within max blocks (dist: how far), or null.</summary>
        public static DarkPlayer Pick(Vector3 origin, Vector3 dir, float max, out float dist)
        {
            DarkPlayer best = null; dist = max;
            foreach (var d in All)
            {
                if (d == null || d.dead || d.root == null) continue;
                var inv = Quaternion.Inverse(Quaternion.Euler(0f, d.yaw, 0f));
                Vector3 o = inv * (origin - d.HitCentre), r = inv * dir, h = d.HitHalf;
                if (Torches.RayBox(o, r, -h, h, out float t) && t >= 0f && t < dist) { dist = t; best = d; }
            }
            return best;
        }

        // shoved (2026-10-24: your push, out of the middle block): knocked back away from you - ShoveSpeed at first, dying away at
        // ShoveDecay (about 0.6 of a block) - and staggered (whatever it was doing stops); a push into its guard shoves it back as well,
        // staggering it a little less
        const float ShoveSpeed = 3.5f, ShoveDecay = 10f, ShoveStagger = 0.6f, ShoveGuardStagger = 0.35f;
        Vector3 shoveVel;
        public void Shove(Vector3 from, bool onBody)
        {
            if (dead) return;
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) away = -Forward;
            shoveVel = away.normalized * ShoveSpeed;
            // (2026-10-24, user: "have push knock those hit by it over, using the two new animations for falling over"): pushed on the
            // body it goes over - onto its back if shoved from in front of it, onto its face from behind - lies there, and gets up
            if (onBody) { Topple(Vector3.Dot(away, Forward) < 0f); }
            float st = onBody ? ToppleFall + ToppleLie + ToppleUp : ShoveGuardStagger;
            Enter(Combat.Phase.Flinch, st);
            combo = 0; chainedIn = false; wantChain = false; aiming = false;
            nextSwingAt = Mathf.Max(nextSwingAt, Time.time + st + 0.3f);
        }

        // its guard broken by your heavy blow (2026-11-04 20:56, user: "For combat lets make heavy swings break blocks" - Combat.SweepWeapon):
        // knocked back half a shove's worth and staggered out of its block for Combat.GuardBreakFor - whatever it meant to do next waits
        public void GuardBreak(Vector3 from)
        {
            if (dead) return;
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-6f) away = -Forward;
            shoveVel = away.normalized * ShoveSpeed * 0.5f;
            Enter(Combat.Phase.Flinch, Combat.GuardBreakFor);
            combo = 0; chainedIn = false; wantChain = false; aiming = false;
            nextSwingAt = Mathf.Max(nextSwingAt, Time.time + Combat.GuardBreakFor + 0.3f);
        }

        /// <summary>Struck from <paramref name="from"/> for damage: true if it landed, false if its guard stopped it.</summary>
        // knocked over: PlayerModel's fall (SampleFall) on this body - FallFor going over, ToppleLie lying there, ToppleUp getting back
        // up (blended back into its own stance); its lowest point kept on the ground
        const float ToppleFall = PlayerModel.FallFor, ToppleLie = 1.4f, ToppleUp = 0.8f;
        float toppleAt = -10f; bool toppleBack;
        readonly float[] fallPose = new float[(int)PlayerModel.P.Count];
        bool Toppled => !dead && Time.time - toppleAt < ToppleFall + ToppleLie + ToppleUp;
        void Topple(bool onBack) { toppleAt = Time.time; toppleBack = onBack; }

        public bool Hit(Vector3 from, float damage, bool guardByFacing = true)
        {
            if (dead) return false;
            Vector3 to = from - transform.position; to.y = 0f;
            // (a weapon's blow has already been tested against its stick - GuardTouches; fists, with no box, still go by facing)
            if (guardByFacing && now == Combat.Phase.Parry && (to.sqrMagnitude < 1e-6f || Vector3.Angle(Forward, to) <= GuardCone)) return false;   // (blocked)
            health -= damage;
            hurtAt = Time.time;
            HurtSound.Play(HitCentre, HurtSound.DarkPitch);   // (2026-10-24: hurt - the thump, lower)
            if (health <= 0f) { Die(from); return true; }
            // (2026-10-24, user: "make taking damage not stop attacks"): a blow it's winding up or swinging - or a combo - carries on;
            // hurt while doing nothing else it flinches
            if (now == Combat.Phase.Idle)
            {
                Enter(Combat.Phase.Flinch, FlinchFor);
                nextSwingAt = Mathf.Max(nextSwingAt, Time.time + FlinchFor + 0.2f);
            }
            return true;
        }

        void Die(Vector3 from)
        {
            dead = true; diedAt = Time.time;
            // it falls back, away from the blow: turned to face where it came from first (it nearly always already does)
            Vector3 to = from - transform.position; to.y = 0f;
            if (to.sqrMagnitude > 1e-6f) yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        }

        void Update()
        {
            if (!MainMenu.Creative) { Destroy(gameObject); return; }   // (creative only)
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering) return;
            if (root == null) Build();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (player == null) player = Bodies.FindPlayer();
            var here = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            if (world.IsLiquid(here) && world.GlowsId(world.GetBlockId(here))) { Destroy(gameObject); return; }   // (into lava: gone)

            UpdateSky(world);
            UpdateHurtFlash();

            if (dead)
            {
                Move(world, Vector3.zero, dt);
                AnimateDead();
                if (Time.time - diedAt > 5f) Destroy(gameObject);
                return;
            }
            // (creative's ghost: it doesn't see you - it stands where it is, at ease)
            if (PlayerController.Ghost) { Move(world, Vector3.zero, dt); Animate(dt); return; }

            Vector3 to = player != null ? player.transform.position - transform.position : Vector3.zero; to.y = 0f;
            float dist = to.magnitude;
            bool swinging = now == Combat.Phase.Windup || now == Combat.Phase.Release || now == Combat.Phase.Recover || now == Combat.Phase.Bounce;
            // it turns to face you - but, as you, not in the middle of a swing
            if (!swinging && now != Combat.Phase.Flinch && dist > 0.01f)
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, TurnRate * dt);
            float facing = dist > 0.01f ? Vector3.Angle(Forward, to) : 0f;
            // above you (on a block, say) and near: crouch, so the blows come in low enough
            float above = player != null ? transform.position.y - player.transform.position.y : 0f;
            float crouchWant = player != null && dist < Reach && above >= CrouchAbove ? 1f : 0f;   // (crouched or not, as you)
            crouch01 = Mathf.MoveTowards(crouch01, crouchWant, dt * 4f);
            bool crouched = crouch01 > 0.5f;

            // walking (in the ready stance; not while swinging or staggered): round you to its place in the ring (Formation), held off
            // at RingWait while it gets there, then in to striking range; backing off if you're right on it
            Vector3 want = Vector3.zero;
            if (player != null && (now == Combat.Phase.Idle || now == Combat.Phase.Parry || now == Combat.Phase.ParryRecover))
                want = FormationWalk(to, dist);
            // picking its blow: walking the way that gives it (and on through the wind-up)
            if (aiming || (now == Combat.Phase.Windup && !chainedIn)) want = WalkKeys(aimKeys);
            // side-stepping (a dodge, or into a blow): the way it steps, at full speed, easing back to stance speed at the end - on into
            // the wind-up when it's swinging out of it, but not once the blow's let go
            float stepSince = Time.time - sideStepAt;
            bool canStep = now == Combat.Phase.Idle || now == Combat.Phase.Parry || now == Combat.Phase.ParryRecover || now == Combat.Phase.Windup;
            if (stepSince < SideStepTime && canStep)
            {
                float full = stepSince < SideStepTime - SideStepEase ? 1f : 1f - Mathf.Clamp01((stepSince - (SideStepTime - SideStepEase)) / SideStepEase);
                want = WalkKeys(sideStepKeys, full);
            }
            if (crouched) { sideStepAt = -10f; willStep = false; }   // (no side steps crouched)
            want *= Mathf.Lerp(1f, CrouchSpeed, crouch01);
            want += KeepApart(to, dist, swinging);
            want += shoveVel; shoveVel = Vector3.MoveTowards(shoveVel, Vector3.zero, ShoveDecay * dt);   // (shoved: carried back)
            Vector3 before = transform.position;
            Move(world, want, dt);
            Unstack(world);
            Vector3 moved = transform.position - before; moved.y = 0f;
            walkAmt = Mathf.MoveTowards(walkAmt, Mathf.Clamp01(moved.magnitude / Mathf.Max(dt, 1e-4f) / WalkSpeed), dt * 6f);
            walkPhase += moved.magnitude / Scale * 2.6f * (Vector3.Dot(moved, Forward) >= 0f ? 1f : -1f);

            var pc = Combat.Instance;
            bool theyWindUp = pc != null && pc.Now == Combat.Phase.Windup;
            if (!theyWindUp) decided = false;
            if (now != Combat.Phase.Idle) aiming = false;   // (hurt, blocking: it stops picking its blow)
            switch (now)
            {
                case Combat.Phase.Idle:
                    // your blow coming: about half the time it gets its block up just before it lands - the side it comes from
                    if (theyWindUp && dist < Reach + 1f)
                    {
                        if (!decided) { decided = true; willBlock = Random.value < BlockChance; willStep = !willBlock && Random.value < SideStepChance; }
                        float left = pc.PhaseLength * (1f - pc.PhaseT);
                        if (willBlock && left < 0.22f) { cover = CoverFor(pc.Current); Enter(Combat.Phase.Parry, left + ReleaseFor * Slow + 0.2f); break; }
                        // or a side step out of its way, just before it comes (once per blow)
                        if (willStep && left < 0.35f) { willStep = false; SideStep(new Vector2(Random.value < 0.5f ? -1f : 1f, 0f)); }
                    }
                    if (theyWindUp) aiming = false;   // (your blow coming: it stops picking its own)
                    if (aiming && Time.time >= aimUntil)
                    {
                        aiming = false; combo = 1; chainedIn = false;
                        StartBlow(1f);
                    }
                    else if (!aiming && player != null && dist <= StrikeRange && facing < 20f && Time.time >= nextSwingAt && !theyWindUp && InPlace)
                    {
                        aimBlow = (Combat.Blow)Random.Range(0, 8); aimKeys = KeysFor(aimBlow);
                        if (aimKeys == Vector2.zero) { combo = 1; chainedIn = false; StartBlow(1f); }   // (the overhead: from standing)
                        else if (!crouched && Random.value < RepositionChance) { aiming = true; aimUntil = Time.time + RepositionLead; SideStep(aimKeys); }   // (stepping into it)
                        else { aiming = true; aimUntil = Time.time + AimWalk; }
                    }
                    break;
                case Combat.Phase.Windup:
                    if (PhaseT >= 1f) { struck = false; havePrev = false; Enter(Combat.Phase.Release, ReleaseFor * Slow * (heavy ? 1.15f : 1f)); }
                    break;
                case Combat.Phase.Release:
                    if (PhaseT >= 1f)
                    {
                        wantChain = combo < Combat.MaxCombo && dist <= StrikeRange * 1.3f && Random.value < ComboChance;
                        Enter(Combat.Phase.Recover, RecoverFor * Slow * (combo >= Combat.MaxCombo ? 1.3f : 1f));
                    }
                    break;
                case Combat.Phase.Recover:
                    // a combo: on into the next blow, out of this one's end (as yours: from a fifth of the way through the recovery)
                    if (wantChain && PhaseT >= 0.2f) { wantChain = false; prevBlow = blow; combo++; chainedIn = true; StartBlow(0.75f); break; }
                    if (PhaseT >= 1f) { Enter(Combat.Phase.Idle, 0f); combo = 0; chainedIn = false; nextSwingAt = Time.time + Random.Range(0.5f, 1.5f); }
                    break;
                case Combat.Phase.Parry:
                    // held while your blow is still coming at it (a heavy's long wind-up, a combo's next blow). As yours, the block keeps
                    // the direction it went up in (2026-10-24): a blow from another side and it lets go, to block again (from Idle) if it can
                    {
                        bool coming = pc != null && dist < Reach + 1f && (pc.Now == Combat.Phase.Windup || pc.Now == Combat.Phase.Release);
                        if (coming && CoverFor(pc.Current) != cover) { Enter(Combat.Phase.ParryRecover, ParryRecoverFor); decided = false; break; }
                        if (PhaseT >= 1f && !coming) Enter(Combat.Phase.ParryRecover, ParryRecoverFor);
                    }
                    break;
                case Combat.Phase.ParryRecover:
                case Combat.Phase.Flinch:
                case Combat.Phase.Bounce:
                    if (PhaseT >= 1f) Enter(Combat.Phase.Idle, 0f);
                    break;
            }
            Animate(dt);
            if (now == Combat.Phase.Release && !struck) StrikeTest();
        }

        // the blow lands only where its stick's hit box touches you (2026-10-24, user: "weapons only do damage if their red box
        // collides with the model"): box against each of your body's zone boxes, posed as you are, at a few steps between last
        // frame's box and this one's. Your guard up then stops it (it staggers); else you're hurt - more on the head, less on a limb
        // (PlayerModel.DamageScale)
        Matrix4x4 prevBox;
        bool havePrev;
        /// <summary>Its stick's hit box (the unit box under this matrix); false before it has a body.</summary>
        public bool StickBox(out Matrix4x4 box)
        {
            box = Matrix4x4.identity;
            if (stickHolder == null) return false;
            box = stickHolder.localToWorldMatrix * PlayerModel.StickHitBoxLocal;
            return true;
        }
        void StrikeTest()
        {
            if (!StickBox(out var box)) return;
            var from = havePrev ? prevBox : box;
            prevBox = box; havePrev = true;
            var model = player != null && !PlayerStats.Dead ? PlayerModel.Of(player) : null;
            var world = BlockWorld.Instance;
            for (int s = 1; s <= 4; s++)
            {
                var m = BoxHit.Lerp(from, box, s / 4f);
                // into a block of the world (2026-10-24): stopped there with a knock, and it rebounds
                if (world != null && BoxHit.World(world, m, out var at))
                {
                    struck = true;
                    ClashSound.Play(at, ClashSound.Knock);
                    float u = PhaseT; bounceFrom = u * u * u * (u * (u * 6f - 15f) + 10f);
                    Enter(Combat.Phase.Bounce, Combat.BounceFor);
                    combo = 0; chainedIn = false; wantChain = false;
                    nextSwingAt = Time.time + Combat.BounceFor + 0.3f;
                    return;
                }
                if (model == null) continue;
                // your guard: only if its stick meets your weapon (2026-10-24 - the block has to be where the blow comes) - it rebounds
                // a heavy breaks your guard (2026-11-04 20:56 - Combat.BreakGuard): you're staggered out of it, and the blow carries on into you
                if (heavy) Combat.BreakGuard(m);
                if (Combat.ParryWith(m)) { struck = true; float u = PhaseT; bounceFrom = u * u * u * (u * (u * 6f - 15f) + 10f); Enter(Combat.Phase.Bounce, StaggerFor); combo = 0; chainedIn = false; wantChain = false; nextSwingAt = Time.time + StaggerFor + 0.4f; return; }
                for (int i = 0; i < model.ZoneBoxCount; i++)
                {
                    var t = model.ZoneBox(i, out var zone);
                    if (t == null || !BoxHit.Overlap(m, t.localToWorldMatrix)) continue;
                    struck = true;
                    var stats = PlayerStats.Instance;
                    if (stats != null) stats.Hurt(Damage * PlayerModel.DamageScale(zone) * (heavy ? 2f : 1f), transform.position);   // (from it: the view jolts away)
                    Noise.Make(player.transform.position, 6f, this);
                    return;
                }
            }
        }

        /// <summary>Its guard up and this box (your weapon's) meeting its stick: blocked (2026-10-24 - the weapons have to connect).</summary>
        public bool GuardTouches(Matrix4x4 attack) => !dead && now == Combat.Phase.Parry && StickBox(out var sb) && BoxHit.Overlap(attack, sb);

        /// <summary>Shows its body's boxes (F3: HitBoxView).</summary>
        public void DrawParts(HitBoxView view, Color c) { foreach (var p in parts) if (p != null) view.Draw(p.localToWorldMatrix, c); }

        /// <summary>Does this box (the unit box under the matrix) touch any part of its body?</summary>
        public bool Touches(Matrix4x4 box)
        {
            foreach (var p in parts) if (p != null && BoxHit.Overlap(box, p.localToWorldMatrix)) return true;
            return false;
        }

        bool wantChain, heavy;
        float heavyAt;
        const float HeavyChance = 0.3f;
        float bounceFrom;   // (its blow stopped by your guard: how far along its path, 0..1 - it rebounds from there)
        // a new blow, picked at random, its wind-up (chained: quicker, as yours)
        void StartBlow(float quicker)
        {
            blow = chainedIn ? Combat.ComboNext(prevBlow) : aimBlow;   // (a combo: back and forth, as yours; else the blow the way it walked gives)
            // now and then a heavy (as yours: a longer wind-up, the body drawn further round, a slower release, twice the damage)
            heavy = !chainedIn && Random.value < HeavyChance; heavyAt = Time.time;
            float wind = WindupFor + (blow == Combat.Blow.Overhead ? 0.08f : blow == Combat.Blow.Stab || blow == Combat.Blow.UpRight || blow == Combat.Blow.UpLeft ? 0.04f : 0f);
            Enter(Combat.Phase.Windup, wind * Slow * quicker * (heavy ? 1.7f : 1f));
        }

        // which of its blocks meets your blow: the side it comes from, as it sees it (your right is its left)
        static Combat.Cover CoverFor(Combat.Blow b)
        {
            switch (b)
            {
                case Combat.Blow.SlashRight: return Combat.Cover.Left;
                case Combat.Blow.SlashLeft: return Combat.Cover.Right;
                case Combat.Blow.Overhead: return Combat.Cover.High;
                case Combat.Blow.UpRight: return Combat.Cover.HighLeft;
                case Combat.Blow.UpLeft: return Combat.Cover.HighRight;
                case Combat.Blow.DownRight: return Combat.Cover.LowLeft;
                case Combat.Blow.DownLeft: return Combat.Cover.LowRight;
                case Combat.Blow.Rising: return Combat.Cover.Low;   // (the upward swing: met low)
                case Combat.Blow.Push: return Combat.Cover.Middle;
                default: return Combat.Cover.Middle;   // (the stab)
            }
        }

        // ------------------------------------------------------------------ moving

        // keeping apart (2026-10-24, user: "enemies have a habit of stacking into one block to attack the player"): each Dark
        // Player pushes off any other within SpreadDist, harder the closer; near you that push is turned mostly sideways, so a
        // crowd works its way round you rather than queuing up in one spot (less of it while swinging). And none ever stands
        // inside another: closer than MinGap, the two are pushed straight apart (Unstack).
        const float SpreadDist = 1.15f, MinGap = 0.6f;
        Vector3 KeepApart(Vector3 to, float dist, bool swinging)
        {
            Vector3 apart = Vector3.zero;
            foreach (var o in All)
            {
                if (o == null || o == this || o.dead) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m >= SpreadDist || Mathf.Abs(transform.position.y - o.transform.position.y) > 1.5f) continue;
                if (m < 1e-3f) { d = Quaternion.Euler(0f, tieAngle, 0f) * Vector3.forward; m = 1e-3f; }   // (exactly on top: some way, each its own)
                apart += d / m * (1f - m / SpreadDist);
            }
            if (apart.sqrMagnitude < 1e-8f) return Vector3.zero;
            Vector3 push = apart * (WalkSpeed * 1.4f);
            if (dist > 0.01f && dist < StrikeRange * 1.8f)
            {
                Vector3 toward = to / dist;
                push -= toward * (Vector3.Dot(push, toward) * 0.7f);   // (round you, not just back)
            }
            if (swinging) push *= 0.3f;
            return Vector3.ClampMagnitude(push, WalkSpeed);
        }
        void Unstack(BlockWorld world)
        {
            foreach (var o in All)
            {
                if (o == null || o == this || o.dead) continue;
                Vector3 d = transform.position - o.transform.position; d.y = 0f;
                float m = d.magnitude;
                if (m >= MinGap || Mathf.Abs(transform.position.y - o.transform.position.y) > 1.5f) continue;
                if (m < 1e-3f) { d = Quaternion.Euler(0f, tieAngle, 0f) * Vector3.forward; m = 1e-3f; }
                Vector3 p = transform.position;
                if (TryStep(world, ref p, d / m * ((MinGap - m) * 0.5f), true)) transform.position = p;   // (half each: the other does the rest)
            }
        }

        // walks (want: blocks a second, level), stepping up a block or a slab, sliding along walls; falls
        void Move(BlockWorld world, Vector3 want, float dt)
        {
            Vector3 p = transform.position;
            float ground = GroundUnder(world, p);
            bool grounded = p.y <= ground + 0.01f;
            Vector3 step = want * dt;
            if (step.sqrMagnitude > 1e-10f)
            {
                if (!TryStep(world, ref p, step, grounded) && !TryStep(world, ref p, new Vector3(step.x, 0f, 0f), grounded)) TryStep(world, ref p, new Vector3(0f, 0f, step.z), grounded);
            }
            ground = GroundUnder(world, p);
            if (p.y > ground + 0.001f) { vy -= 22f * dt; p.y += vy * dt; if (p.y <= ground) { p.y = ground; vy = 0f; } }
            else { p.y = ground; vy = 0f; }
            if (p.y < world.WorldFloorY - 8f) { Destroy(gameObject); return; }
            transform.position = p;
        }

        bool TryStep(BlockWorld world, ref Vector3 p, Vector3 step, bool grounded)
        {
            if (step.sqrMagnitude < 1e-12f) return false;
            Vector3 dir = step.normalized, ahead = p + step + dir * Radius;
            var c = new Vector3Int(Mathf.FloorToInt(ahead.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(ahead.z));
            bool low = world.IsSolid(c), mid = world.IsSolid(c + Vector3Int.up);
            if (!low && !mid) { p += step; return true; }
            if (low && !mid && grounded && !world.IsSolid(c + Vector3Int.up * 2))
            {
                float top = c.y + world.HeightOf(c);
                if (top - p.y <= 1.05f && !world.IsSolid(Vector3Int.FloorToInt(p) + Vector3Int.up * 2)) { p += step; p.y = Mathf.Max(p.y, top); return true; }
            }
            return false;
        }

        static float GroundUnder(BlockWorld world, Vector3 p)
        {
            var c = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.5f), Mathf.FloorToInt(p.z));
            for (int i = 0; i < 8; i++, c.y--)
                if (world.IsSolid(c)) { float top = c.y + world.HeightOf(c); if (top <= p.y + 0.55f) return top; }
            return -999f;
        }

        // ------------------------------------------------------------------ the body (the player's build: PlayerModel.Build)

        static Material bodyMat, eyeMat, stickMat;
        Transform root, pelvis, spine, chest, neck, head, stickHolder;
        readonly Transform[] shoulder = new Transform[2], elbow = new Transform[2], wrist = new Transform[2], hip = new Transform[2], knee = new Transform[2], ankle = new Transform[2];
        readonly Vector3[] shoulderBase = new Vector3[2];
        readonly List<Renderer> bodyR = new List<Renderer>();
        // its own copies of its materials, the sky and hurt flash set on them (no property block, so the SRP Batcher can draw
        // its boxes together; 2026-10-26, see Forgotten.Player.OwnMaterials)
        readonly OwnMaterials own = new OwnMaterials();
        readonly List<Transform> parts = new List<Transform>();   // (its body's boxes - what a blow can hit: not the eyes or the stick)
        MaterialPropertyBlock mpb;
        float walkAmt, walkPhase, slide, slideIn, flashShown, nextSky, sky = 1f;
        const int Free = 0, Sword = 1;   // (Free: the left arm, at -x; Sword: the right, at +x - side -1, the weapon arm as the player's)

        static void MakeShared()
        {
            if (bodyMat != null) return;
            var lit = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            bodyMat = new Material(lit) { name = "Dark Player" };
            Dull(bodyMat, BodyColour);
            stickMat = new Material(lit) { name = "Dark Player Stick" };
            Dull(stickMat, StickColour);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            eyeMat = new Material(unlit != null ? unlit : lit) { name = "Dark Player Eyes" };
            if (eyeMat.HasProperty("_BaseColor")) eyeMat.SetColor("_BaseColor", EyeColour);
            eyeMat.color = EyeColour;
        }
        static void Dull(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        }

        Transform Pivot(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }
        Renderer Box(Transform parent, string name, Vector3 centre, Vector3 size, Material m, bool body = true, bool part = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (body) bodyR.Add(r);
            if (body && part) parts.Add(go.transform);
            return r;
        }

        void Build()
        {
            MakeShared();
            mpb = new MaterialPropertyBlock();
            transform.rotation = Quaternion.identity;
            root = Pivot(transform, "Dark Player Model", Vector3.zero);
            root.localScale = Vector3.one * Scale;
            pelvis = Pivot(root, "Pelvis", new Vector3(0f, 0.95f, 0f));
            Box(pelvis, "Hips", new Vector3(0f, 0.03f, 0f), new Vector3(0.38f, 0.18f, 0.22f), bodyMat);
            spine = Pivot(pelvis, "Spine", new Vector3(0f, 0.1f, 0f));
            Box(spine, "Waist", new Vector3(0f, 0.085f, 0f), new Vector3(0.40f, 0.17f, 0.24f), bodyMat);
            chest = Pivot(spine, "Chest", new Vector3(0f, 0.17f, 0f));
            Box(chest, "Chest", new Vector3(0f, 0.15f, 0f), new Vector3(0.48f, 0.3f, 0.25f), bodyMat);
            neck = Pivot(chest, "Neck", new Vector3(0f, 0.28f, 0f));
            Box(neck, "Neck", new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.11f, 0.16f), bodyMat);
            head = Pivot(neck, "Head", new Vector3(0f, 0.08f, 0f));
            Box(head, "Head", new Vector3(0f, 0.12f, 0.005f), new Vector3(0.19f, 0.24f, 0.22f), bodyMat);
            // the eyes: two red slits where the player's eye hollows are, just proud of the face (lit by nothing - they glow in the dark)
            for (int i = 0; i < 2; i++)
                Box(head, "Eye", new Vector3(i == 0 ? 0.038f : -0.038f, 0.15f, 0.117f), new Vector3(0.04f, 0.024f, 0.006f), eyeMat, false);
            for (int i = 0; i < 2; i++)
            {
                float s = i == Free ? 1f : -1f;   // (as PlayerModel.MakeArm: side +1 at -x)
                shoulder[i] = Pivot(chest, "Shoulder", new Vector3(-0.3f * s, 0.25f, 0f));
                shoulderBase[i] = shoulder[i].localPosition;
                Box(shoulder[i], "Upper Arm", new Vector3(0f, -0.14f, 0f), new Vector3(0.13f, 0.3f, 0.13f), bodyMat);
                elbow[i] = Pivot(shoulder[i], "Elbow", new Vector3(0f, -0.27f, 0f));
                Box(elbow[i], "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.11f, 0.26f, 0.11f), bodyMat);
                wrist[i] = Pivot(elbow[i], "Wrist", new Vector3(0f, -0.26f, 0f));
                Box(wrist[i], "Fist", new Vector3(0f, -0.06f, 0f), new Vector3(0.07f, 0.11f, 0.1f), bodyMat);
                hip[i] = Pivot(pelvis, "Hip", new Vector3(-0.1f * s, 0f, 0f));
                Box(hip[i], "Thigh", new Vector3(0f, -0.235f, 0f), new Vector3(0.16f, 0.47f, 0.17f), bodyMat);
                knee[i] = Pivot(hip[i], "Knee", new Vector3(0f, -0.45f, 0f));
                Box(knee[i], "Shin", new Vector3(0f, -0.215f, 0f), new Vector3(0.13f, 0.47f, 0.13f), bodyMat);
                var ankle = Pivot(knee[i], "Ankle", new Vector3(0f, -0.42f, 0f));
                this.ankle[i] = ankle;
                Box(ankle, "Foot", new Vector3(0f, -0.04f, 0.05f), new Vector3(0.14f, 0.08f, 0.24f), bodyMat);
            }
            // the stick, in the right fist as the player holds his (PlayerModel.StickInFist / StickGrip)
            stickHolder = Pivot(wrist[Sword], "Stick", PlayerModel.StickGrip);
            stickHolder.localRotation = PlayerModel.StickInFist;
            Box(stickHolder, "Stick", new Vector3(0f, 0.25f, 0f), new Vector3(0.034f, 0.75f, 0.034f), stickMat, true, false);
            own.Take(bodyR);
            own.Sky(sky);
        }

        // the sky it sees (darker under cover, as everything is)
        void UpdateSky(BlockWorld world)
        {
            if (mpb == null || Time.time < nextSky) return;
            nextSky = Time.time + 0.3f;
            Vector3 c = transform.position + Vector3.up * 1f;
            sky = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            own.Sky(sky);
        }

        // hurt: dark red, fading over a second (HurtFlash) - the stick too
        void UpdateHurtFlash()
        {
            if (mpb == null) return;
            float f = HurtFlash.Amount(hurtAt);
            if (f <= 0f && flashShown <= 0f) return;
            flashShown = f;
            own.Tint(f, HurtFlash.Tint);
        }

        void Animate(float dt)
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            // the stick arm: the ready stance, with the blow or block over it - the player's own poses (PlayerModel.WeaponPose)
            var ready = PlayerModel.WeaponReady;
            float w = 0f; Vector4 bb = Vector4.zero;
            PlayerModel.ArmAngles k = ready;
            if (now != Combat.Phase.Idle && now != Combat.Phase.Flinch) k = PlayerModel.WeaponPose(now, blow, cover, PhaseT, out w, out bb, chainedIn, prevBlow, bounceFrom, heavy ? Mathf.Clamp01((Time.time - heavyAt) / 0.3f) : 0f);
            float L(float a, float b) => Mathf.Lerp(a, b, w);
            shoulder[Sword].localRotation = PlayerModel.Joint(L(ready.sx, k.sx), L(ready.sy, k.sy), L(ready.sz, k.sz));
            elbow[Sword].localRotation = PlayerModel.Joint(L(ready.e, k.e), 0f, 0f);
            wrist[Sword].localRotation = PlayerModel.Joint(L(ready.wx, k.wx), L(ready.wy, k.wy), 0f);
            slide = Mathf.MoveTowards(slide, L(0f, k.slide), dt * 2f);
            slideIn = Mathf.MoveTowards(slideIn, L(0f, k.slideIn), dt * 2f);
            shoulder[Sword].localPosition = shoulderBase[Sword] + new Vector3(-Mathf.Sign(shoulderBase[Sword].x) * (0.35f * slide + slideIn), 0f, slide);

            // staggered or flinching: knocked back at the chest, the head with it
            float fl = now == Combat.Phase.Flinch ? Mathf.Sin(PhaseT * Mathf.PI) : 0f;
            // the body into it (as the player's: + the ready stance's own turn)
            float chestY = -0.12f + w * bb.x, pelvisY = -0.06f + w * bb.y, bend = Mathf.Lerp(0.04f, CrouchSpine, crouch01) + w * bb.z - 0.3f * fl, lean = w * bb.w;
            // crouched: the hips down and back, as yours
            float hipsY = Mathf.Lerp(StandHips, CrouchHips, crouch01), hipsZ = CrouchHipsBack * crouch01;
            pelvis.localPosition = new Vector3(0f, hipsY, hipsZ);
            pelvis.localRotation = PlayerModel.Joint(0f, pelvisY, 0f);
            spine.localRotation = PlayerModel.Joint(bend, chestY * 0.5f, lean);
            chest.localRotation = PlayerModel.Joint(-0.15f * fl + CrouchChest * crouch01, chestY * 0.5f, 0f);
            head.localRotation = PlayerModel.Joint(-0.04f * w - 0.5f * w * bb.z + 0.2f * fl + CrouchHead * crouch01, -(chestY + pelvisY) * 0.85f, 0f);

            // walking: the legs swinging (the hips' twist undone, so the feet keep pointing ahead), the free arm against them
            float sw = Mathf.Sin(walkPhase) * walkAmt;
            for (int i = 0; i < 2; i++)
            {
                float leg = i == 0 ? sw : -sw;
                float lift = Mathf.Max(0f, Mathf.Cos(walkPhase + (i == 0 ? 0f : Mathf.PI))) * walkAmt;
                // crouched (the hips lowered and back): the leg folded to reach its foot on the ground below, the foot kept flat
                float th = 0f, kn = 0f;
                if (crouch01 > 0f) LegReach(hipsY - AnkleY, -hipsZ, out th, out kn);
                float g = 1f - 0.5f * crouch01;   // (the stride shorter crouched)
                hip[i].localRotation = Quaternion.AngleAxis(-pelvisY * Mathf.Rad2Deg, Vector3.up) * PlayerModel.Joint(-0.45f * leg * g - th, 0f, 0f);
                knee[i].localRotation = PlayerModel.Joint(0.05f + 0.7f * lift * g + kn, 0f, 0f);
                ankle[i].localRotation = PlayerModel.Joint(th - kn, 0f, 0f);
            }
            shoulder[Free].localRotation = PlayerModel.Joint(0.35f * sw - 0.1f, 0f, -0.08f);
            elbow[Free].localRotation = PlayerModel.Joint(-0.25f - 0.15f * walkAmt, 0f, 0f);
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.identity;
            if (Toppled) ApplyTopple();
        }
        // knocked over: every joint to the fall's pose (and the body pitched over), blended back into the stance just set while it gets up;
        // then set down so its lowest point is on the ground
        void ApplyTopple()
        {
            float t = Time.time - toppleAt;
            PlayerModel.SampleFall(toppleBack, t / ToppleFall, null, fallPose);
            float up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - ToppleFall - ToppleLie) / ToppleUp));   // (0 down .. 1 back up)
            float F(PlayerModel.P c) => fallPose[(int)c];
            void J(Transform tr, Quaternion q) { if (tr != null) tr.localRotation = Quaternion.Slerp(q, tr.localRotation, up); }
            J(root, PlayerModel.Joint(F(PlayerModel.P.BodyRx), 0f, 0f));
            root.localPosition = Vector3.Lerp(new Vector3(0f, 0f, F(PlayerModel.P.BodyZ) * Scale), root.localPosition, up);
            J(spine, PlayerModel.Joint(F(PlayerModel.P.Spine), 0f, 0f));
            J(chest, PlayerModel.Joint(F(PlayerModel.P.Chest), 0f, 0f));
            J(neck, PlayerModel.Joint(F(PlayerModel.P.Neck), 0f, 0f));
            J(head, PlayerModel.Joint(F(PlayerModel.P.HeadX), F(PlayerModel.P.HeadY), 0f));
            J(pelvis, Quaternion.identity);
            // (the player's R side is its side +1 - here Free; L, side -1, is the stick arm - Sword)
            J(shoulder[Free], PlayerModel.Joint(F(PlayerModel.P.RSx), F(PlayerModel.P.RSy), F(PlayerModel.P.RSz)));
            J(elbow[Free], PlayerModel.Joint(F(PlayerModel.P.RE), 0f, 0f));
            J(wrist[Free], PlayerModel.Joint(F(PlayerModel.P.RWx), F(PlayerModel.P.RWy), 0f));
            J(shoulder[Sword], PlayerModel.Joint(F(PlayerModel.P.LSx), F(PlayerModel.P.LSy), F(PlayerModel.P.LSz)));
            J(elbow[Sword], PlayerModel.Joint(F(PlayerModel.P.LE), 0f, 0f));
            J(wrist[Sword], PlayerModel.Joint(F(PlayerModel.P.LWx), F(PlayerModel.P.LWy), 0f));
            J(hip[Free], PlayerModel.Joint(F(PlayerModel.P.RH), 0f, F(PlayerModel.P.RHz)));
            J(knee[Free], PlayerModel.Joint(F(PlayerModel.P.RK), 0f, 0f));
            J(ankle[Free], PlayerModel.Joint(F(PlayerModel.P.RA), 0f, 0f));
            J(hip[Sword], PlayerModel.Joint(F(PlayerModel.P.LH), 0f, F(PlayerModel.P.LHz)));
            J(knee[Sword], PlayerModel.Joint(F(PlayerModel.P.LK), 0f, 0f));
            J(ankle[Sword], PlayerModel.Joint(F(PlayerModel.P.LA), 0f, 0f));
            // set down: its lowest corner on the ground (the feet's level)
            float lowest = float.MaxValue;
            foreach (var p in parts)
            {
                if (p == null) continue;
                var m = p.localToWorldMatrix;
                for (int c = 0; c < 8; c++) lowest = Mathf.Min(lowest, m.MultiplyPoint3x4(new Vector3((c & 1) != 0 ? 0.5f : -0.5f, (c & 2) != 0 ? 0.5f : -0.5f, (c & 4) != 0 ? 0.5f : -0.5f)).y);
            }
            if (lowest < float.MaxValue) root.localPosition += Vector3.up * (transform.position.y - lowest);
        }
        // the crouch's legs: the thigh's swing forward and the knee's bend that put the ankle dy below and dz ahead of the hip
        // (bones 0.45 and 0.42, as built); none standing
        const float Thigh = 0.45f, Shin = 0.42f, AnkleY = StandHips - Thigh - Shin;
        static void LegReach(float dy, float dz, out float thigh, out float knee)
        {
            float D = Mathf.Clamp(Mathf.Sqrt(dy * dy + dz * dz), 0.05f, Thigh + Shin - 1e-4f);
            float inner = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + Shin * Shin - D * D) / (2f * Thigh * Shin), -1f, 1f));
            float atHip = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + D * D - Shin * Shin) / (2f * Thigh * D), -1f, 1f));
            thigh = Mathf.Atan2(dz, dy) + atHip; knee = Mathf.PI - inner;
            // (standing straight: D at full length - both come out as zero)
        }

        // dead: it falls back away from the blow, and lies there
        void AnimateDead()
        {
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            float e = Mathf.Clamp01((Time.time - diedAt) / 0.6f);
            e = e * e;   // (falling faster as it goes)
            root.localRotation = Quaternion.AngleAxis(-88f * e, Vector3.right);   // (onto its back: its top away from the blow)
            root.localPosition = Vector3.up * (0.1f * Scale * e);
            spine.localRotation = PlayerModel.Joint(0.1f, 0f, 0f);
            head.localRotation = PlayerModel.Joint(-0.3f * e, 0.4f * e, 0f);
            for (int i = 0; i < 2; i++) { knee[i].localRotation = PlayerModel.Joint(0.3f * e, 0f, 0f); }
        }
    }
}
