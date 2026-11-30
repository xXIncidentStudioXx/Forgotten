using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Forgotten.Player
{
    /// <summary>
    /// Fighting, Chivalry-style (2026-10-23, at the user's request: "a fighting system like Chivalry").
    ///
    /// Click Left Mouse to strike. Which blow comes from the way you're walking as you click (2026-10-23 05:25, user:
    /// "keep the seven directions but they're picked by the direction the player is walking in" - it used to be a mouse
    /// flick): seven directions (03:15, "up, side to side and the 4 corners") - walking forward (W) an overhead; walking
    /// left (A) a slash from the right and right (D) one from the left (05:54: from the side the sword trails to); the
    /// forward corners (W+A / W+D) a cut from up high on the right / left coming down across; the back corners (S+A / S+D)
    /// a rising cut from low on the right / left; walking back (S) the stab; standing still, a slash from the right. The blow starts winding up the moment you click (no flick to wait for). Every blow has a wind-up (readable: the arm drawn back), a release (the only part that hurts: swept
    /// along its real path, each thing it passes through hit once) and a recovery. Left Mouse again late in the
    /// recovery chains straight into the next blow, its wind-up shorter.
    ///
    /// Right Mouse parries: a short guard that stops a blow from in front, then a moment to recover. There's no feinting
    /// (2026-10-25: "we're not going to feint") - Right Mouse during a wind-up does nothing. A blow parried gives you a
    /// riposte: the next wind-up is much quicker. Taking a hit during a wind-up or release flinches you and breaks the
    /// blow off. No stamina.
    ///
    /// The Rusted Blade or a stick - bare hands don't fight (the fist set is gone, 2026-10-25). For now it strikes rats (Rat.Hit) and a rat's
    /// bite can be parried (Rat asks TryParry). Built to take other fighters later: anything can ask TryParry(from)
    /// before it lands a blow on you.
    ///
    /// Who gets the mouse: fighting takes Left Mouse when a blade is held, a rat is aimed at, nothing is aimed at
    /// in reach, or a blow or guard is already under way - otherwise (a block aimed at with a bare hand or a tool)
    /// Left Mouse breaks blocks as before (BlockInteractor asks OwnsLeft). Right Mouse is the guard with a bare hand
    /// or a blade (OwnsRight); with a block or a torch in hand it still places. PlayerModel draws all of it.
    /// </summary>
    public class Combat : MonoBehaviour
    {
        public enum Phase { Idle, Aim, Windup, Release, Recover, Parry, ParryRecover, Flinch, Bounce }   // (Bounce 2026-10-24: a blocked blow rebounding)
        public enum Blow { SlashRight, SlashLeft, Overhead, Stab, UpRight, UpLeft, DownRight, DownLeft, Rising, Push }   // (the last four: the corners, 2026-10-23 03:15)

        /// <summary>The local player's (the one with a BlockInteractor).</summary>
        public static Combat Instance { get; private set; }

        public Phase Now { get; private set; } = Phase.Idle;
        public Blow Current { get; private set; } = Blow.SlashRight;
        /// <summary>How long the current phase lasts, and how far through it (0..1).</summary>
        public float PhaseLength { get; private set; } = 1f;
        public float PhaseT => PhaseLength <= 0f ? 1f : Mathf.Clamp01((Time.time - phaseStart) / PhaseLength);
        public float PhaseTime => Time.time - phaseStart;
        /// <summary>Holding something to fight with: the Rusted Blade. Sticks of every size are not weapons (2026-10-25, user: "make the medium stick and large stick not weapons").</summary>
        public bool Armed => HeldSharp || HeldKind == ItemKind.LargeBone || HeldKind == ItemKind.Blade || HeldKind == ItemKind.FlintAxe || HeldKind == ItemKind.FlintKnife || HeldKind == ItemKind.Shovel;   // (and the wooden shovel, 2026-10-27)   // (and the flint knife, 2026-10-26 19:07)   // (the flint axe too, 2026-10-26: it chops wood, and from the ready stance it fights)
        /// <summary>Where the guard covers (2026-10-24, user: "blocking - by direction"): picked by the way you're walking as you guard -
        /// still the middle; W high, S low, A left, D right; the corners between. PlayerModel draws the block for it.</summary>
        public enum Cover { Middle, High, Low, Left, Right, HighLeft, HighRight, LowLeft, LowRight }
        public Cover Covering { get; private set; } = Cover.Middle;
        /// <summary>The weapon up in the ready stance (2026-10-24, user: "ready stance - to go into it hold a viable weapon and hit R"):
        /// GameKeys Ready (R) toggles it while armed; putting the weapon away ends it. Armed and not ready, the mouse does nothing
        /// (user: "trying to use a weapon outside of ready stance does nothing").</summary>
        public bool Ready { get; private set; }
        /// <summary>Where the blow is aimed: straight out from the eye, the weapon's reach away.</summary>
        public Vector3 AimPoint => eye != null ? eye.position + AimRot * Vector3.forward * Reach : transform.position + transform.forward;
        /// <summary>A blow under way (wind-up to the end of its recovery): the body holds the way it faced when the blow
        /// began - you can look round, but he doesn't turn till it's done (PlayerModel.TurnBody). (2026-10-24)</summary>
        public bool Swinging => Now == Phase.Aim || Now == Phase.Windup || Now == Phase.Release || Now == Phase.Recover || Now == Phase.Bounce;
        Quaternion swingRot = Quaternion.identity;   // (where the eye looked as the blow began)
        Quaternion AimRot => Swinging ? swingRot : (eye != null ? eye.rotation : transform.rotation);
        /// <summary>When a blow last connected, and when you last parried one (for the body's jolts).</summary>
        public float LandedAt { get; private set; } = -9f;
        public float ParriedAt { get; private set; } = -9f;
        public bool Riposting => Time.time < riposteUntil;

        // ---- the weapons (blocks from the eye; seconds; damage) ----
        struct Weapon { public float reach, windup, release, recover, damage, parry, stab, cut; }   // (stab, cut: a stab's and any other blow's damage this many times - 0 for 1; a sharpened stick's, 2026-10-29)
        static readonly Weapon Blade = new Weapon { reach = 2.5f, windup = 0.38f, release = 0.2f, recover = 0.32f, damage = 2f, parry = 0.32f };
        // the flint axe (2026-10-26, user: "chop wood and fight"): heavier at the head than the blade - a little slower to wind up,
        // through and back, a little slower to guard, and it hits harder (a rat in two blows, an overhead or a heavy in one)
        static readonly Weapon Axe = new Weapon { reach = 2.5f, windup = 0.44f, release = 0.22f, recover = 0.38f, damage = 2.5f, parry = 0.34f };
        // the flint knife (2026-10-26 19:07, user: "fight - fast, short reach"): quick in, through and back, a short guard, light blows
        // (a rat in two, an overhead 2.5); its reach is its short hit box
        // the wooden shovel (2026-10-27, user: fight with it): a flat wooden blade on a stick - slow and blunt, a little short of the
        // axe's reach, a slower guard; it hits a little less hard than the axe (a rat in two)
        static readonly Weapon ShovelW = new Weapon { reach = 2.4f, windup = 0.48f, release = 0.24f, recover = 0.42f, damage = 2f, parry = 0.36f };
        static readonly Weapon Knife = new Weapon { reach = 2.0f, windup = 0.26f, release = 0.14f, recover = 0.24f, damage = 1.5f, parry = 0.28f };
        // (the medium stick - reach 2.5, wind-up 0.38, release 0.2, recover 0.32, damage 1.5, parry 0.32 - and the large stick -
        // 2.8, 0.48, 0.24, 0.42, 2.25, 0.36 - were weapons until 2026-10-25, user: "make the medium stick and large stick not weapons")
        // (2026-10-24, user: "slow the swings down") the blade's and stick's wind-up, release and recovery are all this many times
        // longer (guards unchanged). 1 = the old speed; the preview's slow demos are about 2.6.
        const float SwingSlow = 1.8f;
        // sharpened sticks (2026-10-29 17:27, user: "Ok lets add shrapend sticks"; chose a stabbing weapon - SharpStick): crude spears -
        // light, their point doing the work: a stab twice the damage, a swing or cut 0.6 of it. The short ones quick and close as the
        // knife, the medium ones about the blade's reach, the large ones the furthest of anything (a third of a block past the blade),
        // slow to wind up and guard. A rat in two stabs with the medium one, in one heavy stab with the large one.
        static readonly Weapon SpearShort = new Weapon { reach = 2.0f, windup = 0.26f, release = 0.14f, recover = 0.24f, damage = 1f, parry = 0.28f, stab = 2f, cut = 0.6f };
        static readonly Weapon SpearMedium = new Weapon { reach = 2.6f, windup = 0.36f, release = 0.2f, recover = 0.3f, damage = 1.25f, parry = 0.32f, stab = 2f, cut = 0.6f };
        static readonly Weapon SpearLong = new Weapon { reach = 3.0f, windup = 0.46f, release = 0.24f, recover = 0.4f, damage = 1.5f, parry = 0.36f, stab = 2f, cut = 0.6f };
        // a Large Bone swung as a club (2026-10-29 17:59: bones): heavy and blunt - about the axe's reach and weight, a little slower, hits
        // hard with a swing (a rat in two, an overhead in one) but a stab with it is only a shove (0.6)
        static readonly Weapon Club = new Weapon { reach = 2.4f, windup = 0.42f, release = 0.22f, recover = 0.38f, damage = 2.25f, parry = 0.34f, stab = 0.6f, cut = 1f };
        /// <summary>The held thing's blow this many times its weapon's damage: a stab or not.</summary>
        float BlowMul => Current == Blow.Stab ? (W.stab > 0f ? W.stab : 1f) : (W.cut > 0f ? W.cut : 1f);
        static bool HeldSharp { get { var inv = Inventory.Instance; return inv != null && SharpStick.Is(inv.Held); } }
        float Slow => Armed ? SwingSlow : 1f;
        Weapon W => HeldKind == ItemKind.LargeBone ? Club : HeldSharp ? (SharpStick.Size(HeldKind) == 0 ? SpearShort : SharpStick.Size(HeldKind) == 2 ? SpearLong : SpearMedium) : HeldKind == ItemKind.FlintAxe ? Axe : HeldKind == ItemKind.FlintKnife ? Knife : HeldKind == ItemKind.Shovel ? ShovelW : Blade;   // (no fists: bare hands don't fight, 2026-10-25; sticks don't either)
        public float Reach => W.reach + (Current == Blow.Stab ? 0.3f : 0f);

        const float AimTime = 0.09f;            // (how long a flick has to show which way)
        const float AimFlick = 10f;             // (pixels of mouse travel that count as a flick)
        const float ChainFrom = 0.2f;           // (Left Mouse after this share of the recovery chains on - 0.4 till the combos, 2026-10-24)
        // combos (2026-10-24, user: "add combos - up to three swings in a row"): Left Mouse during a blow's release or recovery chains
        // the next blow (picked by the keys held then), flowing straight out of the last one's end; three in a row at most - the third
        // can't be chained, and its recovery is a little longer (ComboEndRecover) before you can swing again
        public const int MaxCombo = 3;
        const float ComboEndRecover = 1.3f;
        /// <summary>Which blow of the combo this is (1 the first .. MaxCombo), and the one it was chained out of (when ChainedIn).</summary>
        public int Combo { get; private set; }
        public Blow PrevBlow { get; private set; }
        public bool ChainedIn => chained;
        /// <summary>This blow was turned out of a held block (2026-10-24) - wound up from that block's pose; GuardFrom is which block.</summary>
        public bool FromGuard { get; private set; }
        public Cover GuardFrom { get; private set; }
        /// <summary>A combo's next blow (2026-10-24, user: "have it swinging back and forth between the two sides"): the one that
        /// starts where this one ended - the slash from the right ends on his left, so the slash from the left comes back; the cut
        /// from up-right ends low on the left, so the rising cut from down-left goes back up (and the mirrors); the overhead and the
        /// stab follow each other.</summary>
        // a blocked blow (2026-10-24, user: "a blocked swing reverses the swing animation a bit, then returns to the ready stance"):
        // it rebounds - the swing run backwards from where it was stopped (BounceFrom: how far along its path, 0..1) - then eases
        // back to the ready stance; BounceFor seconds in all, nothing else to be done meanwhile (PlayerModel.BounceKey draws it)
        public const float BounceFor = 0.55f;
        // heavy blows: Left Mouse held this long into the wind-up; the wind-up from there this much longer, the release this much
        // slower, the damage this many times
        const float HeavyHold = 0.22f, HeavyWind = 1.7f, HeavyRelease = 1.15f, HeavyDamage = 2f;
        /// <summary>This blow is a heavy one; HeavyAmt eases in over a third of a second once it is (the body drawn further round).</summary>
        public bool Heavy { get; private set; }
        float heavyAt;
        public float HeavyAmt => Heavy ? Mathf.Clamp01((Time.time - heavyAt) / 0.3f) : 0f;
        public float BounceFrom { get; private set; }
        static float ReleaseEase(float u) => u * u * u * (u * (u * 6f - 15f) + 10f);   // (how far along its path a release is, as drawn)

        public static Blow ComboNext(Blow b)
        {
            switch (b)
            {
                case Blow.SlashRight: return Blow.SlashLeft;
                case Blow.SlashLeft: return Blow.SlashRight;
                case Blow.UpRight: return Blow.DownLeft;
                case Blow.DownLeft: return Blow.UpRight;
                case Blow.UpLeft: return Blow.DownRight;
                case Blow.DownRight: return Blow.UpLeft;
                case Blow.Overhead: return Blow.Stab;
                case Blow.Rising: return Blow.Overhead;   // (up, then back down)
                default: return Blow.Overhead;   // (the stab)
            }
        }
        bool CanChain => Combo < MaxCombo;
        float RecoverFor => W.recover * Slow * (Combo >= MaxCombo ? ComboEndRecover : 1f);
        const float ChainQuicker = 0.75f;       // (a chained blow's wind-up)
        const float FromGuardQuicker = 0.75f;   // (a blow out of a held block: its wind-up)
        const float RiposteQuicker = 0.55f;     // (a riposte's wind-up)
        const float RiposteFor = 0.7f;          // (how long after a parry a riposte can start)
        const float ParryRecover = 0.25f;
        const float FlinchFor = 0.32f;

        PlayerController pc;
        BlockInteractor bi;
        Transform eye;
        float phaseStart, riposteUntil, lastHurt = -9f;
        bool chained, queued, queuedParry;
        Vector2 flick;
        readonly System.Collections.Generic.HashSet<Rat> struck = new System.Collections.Generic.HashSet<Rat>();
        float lastSweep;   // (how far through the release the last sweep reached, 0..1)
        readonly System.Collections.Generic.HashSet<DarkPlayer> struckDark = new System.Collections.Generic.HashSet<DarkPlayer>();
        readonly System.Collections.Generic.HashSet<TrainingDummy> struckDummy = new System.Collections.Generic.HashSet<TrainingDummy>();
        readonly System.Collections.Generic.HashSet<Beast> struckAnimal = new System.Collections.Generic.HashSet<Beast>();   // (farm animals, 2026-10-28)
        /// <summary>When a blow of yours was last blocked (a Dark Player's guard): it stops dead, straight into the recovery.</summary>
        public float BlockedAt { get; private set; } = -9f;

        static ItemKind HeldKind
        {
            get { var inv = Inventory.Instance; return inv != null && !inv.Held.IsEmpty ? inv.Held.kind : ItemKind.Empty; }
        }

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            bi = GetComponent<BlockInteractor>();
            if (bi != null) Instance = this;
        }
        void OnDestroy() { if (Instance == this) Instance = null; }

        /// <summary>Does fighting take Left Mouse this frame (else BlockInteractor breaks blocks with it)? Decided once a
        /// frame - the first to ask fixes it - so BlockInteractor and Combat always agree whichever runs first.</summary>
        public static bool OwnsLeft(BlockInteractor b)
        {
            var c = Instance;
            if (c == null || b == null) return false;
            if (c.leftFrame != Time.frameCount) { c.leftFrame = Time.frameCount; c.leftOwned = c.DecideLeft(b); }
            return c.leftOwned;
        }
        /// <summary>Does fighting take Right Mouse (the guard) this frame? (Decided once a frame, as OwnsLeft.)</summary>
        public static bool OwnsRight(BlockInteractor b)
        {
            var c = Instance;
            if (c == null || b == null) return false;
            if (c.rightFrame != Time.frameCount) { c.rightFrame = Time.frameCount; c.rightOwned = c.CanFight && (c.Now != Phase.Idle || (c.Armed && (c.Ready || (!b.AimingAtLying && !b.AimingAtBody && !b.AimingAtShearable && !HeldSharp)))); }   // (a sharpened stick guards only in the ready stance: out of it Right Mouse plants it as a stake, skewers meat - 2026-10-29)   // (the ready stance is its own thing - in it the mouse is fighting's, 2026-10-26, user: "ready stance is its own thing so it's dominant when it's on"; armed but not ready, aimed at something lying on the ground, Right Mouse picks it up)   // (bare-handed: no guard for now)
            return c.rightOwned;
        }
        int leftFrame = -1, rightFrame = -1;
        bool leftOwned, rightOwned;
        bool DecideLeft(BlockInteractor b)
        {
            if (!CanFight) return false;
            if (Now != Phase.Idle) return true;
            var held = HeldKind;
            if (held == ItemKind.Blade) return true;   // (a stick's click goes to BlockInteractor, as a bare hand's)
            if (held == ItemKind.FlintAxe || held == ItemKind.FlintKnife || held == ItemKind.Shovel) return Ready;
            if (HeldSharp || held == ItemKind.LargeBone) return Ready;   // (a bone club too, 2026-10-29)   // (a sharpened stick fights from the ready stance, as the axe; out of it its click is a stick's - 2026-10-29)   // (the shovel too, 2026-10-27: out of the stance its click digs)   // (the knife too: out of the stance its click cuts)   // (the flint axe fights from the ready stance; out of it, its click chops - BlockInteractor)
            return false;   // (bare hands don't fight - the fist set is gone, 2026-10-25; a bare-hand click goes back to BlockInteractor, which only strikes a rat or knocks a torch down)
        }

        /// <summary>A blow is about to land on you from <paramref name="from"/>: is it parried? (True: it's stopped -
        /// don't hurt them. You get a riposte.)</summary>
        /// <summary>A blow (its weapon's box, or a biting creature's box) is about to land on you: does your guard stop it? Only
        /// with the guard up AND the blow meeting what you block with - your weapon (PlayerModel.GuardTouches) - so the block has to
        /// be where the blow comes (2026-10-24, user: "block direction should matter - the weapons need to connect"). True: it's
        /// stopped (a ting where they met, and the riposte as before).</summary>
        // a heavy blow breaks a guard (2026-11-04 20:56, user: "For combat lets make heavy swings break blocks" - in combat, blocking): a Dark
        // Player's heavy meeting your guard knocks it aside - a knock, 2 uses off your weapon as a guarded blow, and you're staggered out of it
        // (GuardBreakFor, the guard gone, Right Mouse has to be pressed again) - and the blow carries on into you. Yours does the same to its
        // guard (SweepWeapon, DarkPlayer.GuardBreak). True if your guard was there and was broken.
        public const float GuardBreakFor = 0.6f;
        /// <summary>When your guard was last broken by a heavy blow.</summary>
        public float GuardBrokenAt { get; private set; } = -9f;
        public static bool BreakGuard(Matrix4x4 attack)
        {
            var c = Instance;
            if (c == null || c.Now != Phase.Parry) return false;
            if (c.model == null) { c.model = c.GetComponent<PlayerModel>(); if (c.model == null) c.model = PlayerModel.Of(c.pc); }
            if (c.model == null || !c.model.GuardTouches(attack)) return false;
            c.GuardBrokenAt = Time.time;
            Inventory.Instance?.WearHeld(2);
            ClashSound.Play(attack.GetColumn(3), ClashSound.Knock);
            c.holding = false;
            c.Enter(Phase.Flinch, GuardBreakFor);
            return true;
        }
        public static bool ParryWith(Matrix4x4 attack)
        {
            var c = Instance;
            if (c == null || c.Now != Phase.Parry) return false;
            if (c.model == null) { c.model = c.GetComponent<PlayerModel>(); if (c.model == null) c.model = PlayerModel.Of(c.pc); }
            if (c.model == null || !c.model.GuardTouches(attack)) return false;
            c.ParriedAt = Time.time;
            c.riposteUntil = Time.time + RiposteFor;
            Inventory.Instance?.WearHeld(2);   // (your guard took the blow: 2 uses off the weapon - 2026-10-26, durability)
            ClashSound.Play(attack.GetColumn(3));
            if (!c.holding) c.Enter(Phase.Idle, 0f);
            return true;
        }


        bool CanFight
        {
            get
            {
                if (pc == null || bi == null || !bi.CanAct || PlayerStats.Dead) return false;
                if (pc.Climbing || pc.Hanging || pc.Mantling || pc.CurrentStance == PlayerController.Stance.Prone) return false;
                return true;
            }
        }

        /// <summary>When a blow or guard was last under way (the body keeps its ready stance a while after: PlayerModel).</summary>
        public float ActiveAt { get; private set; } = -99f;
        void LateUpdate() { if (Now != Phase.Idle) ActiveAt = Time.time; }
        void Enter(Phase p, float length)
        {
            Now = p; PhaseLength = length; phaseStart = Time.time;
            if (p != Phase.Idle) ActiveAt = Time.time;
            if (p == Phase.Flinch || p == Phase.Idle) { queued = false; queuedParry = false; }   // (a blow broken off: nothing left waiting)
        }

        void Update()
        {
            if (eye == null && pc != null) eye = pc.head != null ? pc.head : (Camera.main != null ? Camera.main.transform : null);
            var mouse = Mouse.current;
            if (mouse == null || bi == null) return;
            if (!Armed) { Ready = false; if (Now != Phase.Idle && Now != Phase.Flinch) Enter(Phase.Idle, 0f); }   // (no weapon in hand any more - put away, or fallen apart (durability): whatever it was doing stops)
            else if (CanFight && GameKeys.Pressed(GameKeys.Action.Ready)) Ready = !Ready;
            if (!CanFight) { if (Now != Phase.Idle) Enter(Phase.Idle, 0f); return; }

            // a hit taken no longer breaks a blow off (2026-10-24, user: "make taking damage not stop attacks") - the blow carries on;
            // only being hurt while doing nothing at all gives the little flinch
            var stats = PlayerStats.Instance;
            if (stats != null && stats.HurtAt > lastHurt)
            {
                lastHurt = stats.HurtAt;
                HurtSound.Play(transform.position + Vector3.up * 1.2f, 1f, false);   // (2026-10-24: the thump of being hurt - heard as your own, not placed)
                if (Now == Phase.Idle) Enter(Phase.Flinch, FlinchFor);
            }

            bool canUse = Armed && Ready;   // (a weapon only swings or guards from the ready stance; bare hands don't fight)
            bool left = mouse.leftButton.wasPressedThisFrame && OwnsLeft(bi) && canUse;
            bool right = mouse.rightButton.wasPressedThisFrame && OwnsRight(bi) && canUse;

            switch (Now)
            {
                case Phase.Idle:
                    if (right) Guard();
                    else if (left) StartAim(false);
                    break;

                case Phase.Aim:
                    flick += mouse.delta.ReadValue();
                    if (PhaseTime >= AimTime || flick.magnitude >= AimFlick) Wind();
                    break;

                case Phase.Windup:
                    // (no feinting - 2026-10-25, "we're not going to feint": Right Mouse during a wind-up does nothing, the blow goes on)
                    // a heavy blow (2026-10-24, user: "add heavy swings"): Left Mouse still held HeavyHold into the wind-up - armed - and it
                    // becomes heavy: the rest of the wind-up drawn out (HeavyWind longer, carrying on from where it is), the body drawn
                    // further round, the release a little slower, twice the damage
                    if (!Heavy && Armed && mouse.leftButton.isPressed && PhaseTime >= HeavyHold && PhaseT < 1f)
                    {
                        Heavy = true; heavyAt = Time.time;
                        float u = PhaseT, len = PhaseLength * HeavyWind;
                        PhaseLength = len; phaseStart = Time.time - u * len;   // (the same point of the wind-up, just slower from here)
                    }
                    if (PhaseT >= 1f) { struck.Clear(); struckDark.Clear(); struckDummy.Clear(); struckAnimal.Clear(); lastSweep = 0f; havePrevBox = false; Enter(Phase.Release, W.release * Slow * (Heavy ? HeavyRelease : 1f)); }
                    break;

                case Phase.Release:
                    Sweep(PhaseT);
                    if (left && CanChain) queued = true;
                    if (right) queuedParry = true;
                    if (PhaseT >= 1f) Enter(Phase.Recover, RecoverFor);
                    break;

                case Phase.Recover:
                    if (left && PhaseT >= ChainFrom && CanChain) queued = true;
                    if (right) queuedParry = true;
                    if (queuedParry && PhaseT >= ChainFrom) { queuedParry = false; queued = false; Guard(); break; }
                    if (queued && PhaseT >= ChainFrom) { queued = false; StartAim(true); break; }
                    if (PhaseT >= 1f) { queued = false; queuedParry = false; Enter(Phase.Idle, 0f); }
                    break;

                case Phase.Parry:
                    // held (2026-10-24, user: "make it so you can hold a block"): the guard stays up as long as Right Mouse is held (a tap
                    // still gives the short guard). Its direction is the one picked when the block went up, kept until you let go
                    // (user: "when you do a block that direction is held till you stop blocking") - the keys only move you meanwhile
                    holding = mouse.rightButton.isPressed && canUse && OwnsRight(bi);
                    // (2026-10-24, user: "a held block can be turned into an attack from that direction by hitting the swing button"):
                    // Left Mouse with the block held - the blow that starts on the side it guards, wound up straight out of it
                    if (left && holding) { SwingFromGuard(); break; }
                    if (PhaseT >= 1f && !holding) Enter(Phase.ParryRecover, ParryRecover);
                    break;

                case Phase.Bounce:
                    if (PhaseT >= 1f) Enter(Phase.Idle, 0f);
                    break;

                case Phase.ParryRecover:
                case Phase.Flinch:
                    if (PhaseT >= 1f) Enter(Phase.Idle, 0f);
                    break;
            }
        }

        void Guard()
        {
            queued = false;
            Covering = CoverFromKeys();
            holding = true;
            Enter(Phase.Parry, W.parry);
        }
        static Cover CoverFromKeys()
        {
            float x = (GameKeys.Held(GameKeys.Action.Left) ? 1f : 0f) - (GameKeys.Held(GameKeys.Action.Right) ? 1f : 0f);   // (+ walking left)
            float y = (GameKeys.Held(GameKeys.Action.Forward) ? 1f : 0f) - (GameKeys.Held(GameKeys.Action.Back) ? 1f : 0f);
            return y > 0f ? (x > 0f ? Cover.HighLeft : x < 0f ? Cover.HighRight : Cover.High)
                 : y < 0f ? (x > 0f ? Cover.LowLeft : x < 0f ? Cover.LowRight : Cover.Low)
                 : x > 0f ? Cover.Left : x < 0f ? Cover.Right : Cover.Middle;
        }
        bool holding;   // (Right Mouse still held: the guard stays up)

        void StartAim(bool chain)
        {
            chained = chain;
            PrevBlow = Current;
            Combo = chain ? Combo + 1 : 1;
            // the way you're walking: right (+x) / left, forward (+y) / back - read as a flick would have been
            // (05:54, user: "when walking left have him swing from the right and vice versa" - the sword already trails to the
            // side away from the way he walks, so it comes from there: walking left (A) is the blow from the right, W+A from
            // up-right, S+A rising from down-right; and the mirror walking right)
            float x = (GameKeys.Held(GameKeys.Action.Left) ? 1f : 0f) - (GameKeys.Held(GameKeys.Action.Right) ? 1f : 0f);
            float y = (GameKeys.Held(GameKeys.Action.Forward) ? 1f : 0f) - (GameKeys.Held(GameKeys.Action.Back) ? 1f : 0f);
            flick = new Vector2(x, y) * (AimFlick * 2f);
            Wind();   // (straight into the wind-up)
        }

        // the blow out of a held block: the one that starts on the side the block guards (left: the slash from the left, high-right: the
        // cut from up-right, high: the overhead, middle or low: the stab ...), its wind-up from the block's pose and quicker
        static Blow BlowFromCover(Cover c)
        {
            switch (c)
            {
                case Cover.Left: return Blow.SlashLeft;
                case Cover.Right: return Blow.SlashRight;
                case Cover.High: return Blow.Overhead;
                case Cover.HighLeft: return Blow.UpLeft;
                case Cover.HighRight: return Blow.UpRight;
                case Cover.LowLeft: return Blow.DownLeft;
                case Cover.LowRight: return Blow.DownRight;
                case Cover.Low: return Blow.Rising;   // (2026-10-24, user: "for the low block, an attack from it - an upward swing")
                default: return Blow.Push;   // (middle: a push, 2026-10-24, user: "for middle block let's have it be a push instead of a stab")
            }
        }
        void SwingFromGuard()
        {
            chained = false; queued = false; queuedParry = false; holding = false;
            PrevBlow = Current; Combo = 1; Heavy = false;
            FromGuard = true; GuardFrom = Covering;
            Current = BlowFromCover(Covering);
            float wind = (W.windup + (Current == Blow.Overhead ? 0.08f : Current == Blow.Stab || Current == Blow.UpRight || Current == Blow.UpLeft || Current == Blow.Rising ? 0.04f : 0f)) * Slow * FromGuardQuicker;
            if (!Swinging) swingRot = eye != null ? eye.rotation : transform.rotation;
            if (Riposting) { wind *= RiposteQuicker; riposteUntil = 0f; }
            Enter(Phase.Windup, wind);
        }

        // which blow, from the way you're walking (as a flick): the side it's drawn back to
        void Wind()
        {
            Vector2 f = flick;
            Heavy = false;
            FromGuard = false;
            if (chained) Current = ComboNext(PrevBlow);   // (a combo swings back and forth: from where the last blow ended)
            else if (f.magnitude < AimFlick * 0.5f) Current = Blow.Overhead;   // (standing still: the downward blow - 2026-10-24, user: "make the standing swing the downward swing"; was the slash from the right)
            else
            {
                // eight 45-degree sectors round the flick: right, up-right, up, up-left, left, down-left, down (the stab), down-right
                float a = Mathf.Repeat(Mathf.Atan2(f.y, f.x) * Mathf.Rad2Deg + 22.5f, 360f);
                int s = Mathf.Clamp((int)(a / 45f), 0, 7);
                // (2026-10-24, the corners as the preview has them since the diagonal guards: W+A rising from down-right, W+D rising from
                // down-left, S+D from up-left, S+A from up-right - each from the guard that diagonal's walk holds)
                Blow[] bySector = { Blow.SlashRight, Blow.DownRight, Blow.Overhead, Blow.DownLeft, Blow.SlashLeft, Blow.UpLeft, Blow.Stab, Blow.UpRight };
                Current = bySector[s];
            }
            float wind = W.windup + (Current == Blow.Overhead ? 0.08f : Current == Blow.Stab ? 0.04f : Current == Blow.UpRight || Current == Blow.UpLeft ? 0.04f : 0f);
            wind *= Slow;
            // the facing the blow is held to: where you look as it begins (a chained blow keeps the last one's - the body hasn't turned)
            if (!Swinging) swingRot = eye != null ? eye.rotation : transform.rotation;
            if (Riposting) { wind *= RiposteQuicker; riposteUntil = 0f; }
            else if (chained) wind *= ChainQuicker;
            Enter(Phase.Windup, wind);
        }

        // The blow's path, as seen from the eye: a direction for how far through the release (u 0..1). A slash
        // sweeps across from its side (70 degrees out to 60 past), an overhead comes down from high (60 up to 35 down),
        // a stab drives straight out, a corner cut diagonally from its corner (55 out and 45 up, or 35 down) to past the
        // opposite one.
        Vector3 PathDir(float u)
        {
            if (eye == null) return transform.forward;
            float yaw = 0f, pitch = 0f;
            switch (Current)
            {
                case Blow.SlashRight: yaw = Mathf.Lerp(85f, -75f, u); pitch = Mathf.Lerp(-10f, 8f, u); break;
                case Blow.SlashLeft: yaw = Mathf.Lerp(-85f, 75f, u); pitch = Mathf.Lerp(-10f, 8f, u); break;
                case Blow.Overhead: yaw = Mathf.Lerp(8f, -4f, u); pitch = Mathf.Lerp(-70f, 40f, u); break;
                case Blow.Rising: yaw = Mathf.Lerp(-4f, 8f, u); pitch = Mathf.Lerp(40f, -70f, u); break;
                case Blow.Push: yaw = 0f; pitch = 8f; break;   // (straight out at belly height)   // (the overhead the other way: up from low ahead)
                case Blow.Stab: yaw = 0f; pitch = 3f; break;
                case Blow.UpRight: yaw = Mathf.Lerp(65f, -55f, u); pitch = Mathf.Lerp(-55f, 35f, u); break;     // (from up to the right, down across)
                case Blow.UpLeft: yaw = Mathf.Lerp(-65f, 55f, u); pitch = Mathf.Lerp(-55f, 35f, u); break;
                case Blow.DownRight: yaw = Mathf.Lerp(65f, -55f, u); pitch = Mathf.Lerp(40f, -35f, u); break;    // (from low on the right, rising across)
                case Blow.DownLeft: yaw = Mathf.Lerp(-65f, 55f, u); pitch = Mathf.Lerp(40f, -35f, u); break;
            }
            return AimRot * (Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);   // (held to where you looked as the blow began)
        }

        // sweep the stretch of the path since last frame for things in reach; each struck once a blow
        // A weapon's blow (2026-10-24, user: "weapons only do damage if their red box collides with the model"): only what the
        // weapon's hit box (PlayerModel.WeaponHitBox) actually touches is struck - a rat's box, a Dark Player's body parts - tested
        // box against box at a few steps between last frame's box and this one's, so a quick swing can't pass through. True if
        // it was a weapon blow (handled); false to fall back to the eye's rays (only if there's no hit box to sweep).
        PlayerModel model;
        Matrix4x4 prevBox;
        bool havePrevBox;
        float lastBoxT;   // (how far through the release the last frame's box was)
        const int BoxSteps = 4;
        // a use off the weapon in hand (2026-10-26, durability: a blow landed, or stopped by a guard or a wall)
        static void Wear(int n) => Inventory.Instance?.WearHeld(n);
        bool SweepWeapon()
        {
            if (!Armed) return false;
            if (model == null) { model = GetComponent<PlayerModel>(); if (model == null) model = PlayerModel.Of(pc); }
            if (model == null || !model.WeaponHitBox(out var box)) return false;
            var from = havePrevBox ? prevBox : box;
            if (!havePrevBox) lastBoxT = PhaseT;
            prevBox = box; havePrevBox = true;
            float dmg = (W.damage + (Current == Blow.Overhead ? 1f : 0f)) * (Heavy ? HeavyDamage : 1f) * BlowMul;
            bool push = Current == Blow.Push;   // (a push does no harm: it shoves them back - DarkPlayer.Shove - and a rat just takes fright)
            if (push) dmg = 0f;
            for (int s = 1; s <= BoxSteps; s++)
            {
                var m = BoxHit.Lerp(from, box, s / (float)BoxSteps);
                // into a block of the world (2026-10-24, user: "blocks in the world also block attacks"): stopped there, a knock, and it
                // rebounds - as off a guard
                var world = BlockWorld.Instance;
                if (world != null && BoxHit.World(world, m, out var at))
                {
                    BlockedAt = Time.time;
                    ClashSound.Play(at, ClashSound.Knock);
                    Wear(1);   // (into a wall: 1 use - durability)
                    BounceFrom = ReleaseEase(Mathf.Lerp(lastBoxT, PhaseT, s / (float)BoxSteps));
                    Enter(Phase.Bounce, BounceFor);
                    return true;
                }
                for (int i = Rat.All.Count - 1; i >= 0; i--)
                {
                    if (i >= Rat.All.Count) continue;
                    var rat = Rat.All[i];
                    if (rat == null || struck.Contains(rat)) continue;
                    if (!BoxHit.Overlap(m, Matrix4x4.TRS(rat.HitCentre, rat.HitRotation, rat.HitHalf * 2f))) continue;
                    struck.Add(rat);
                    rat.Hit(transform.position, dmg);
                    LandedAt = Time.time;
                    Noise.Make(rat.transform.position, 6f, this);
                    Wear(1);   // (a blow landed: 1 use)
                }
                // farm animals (2026-10-28): where the weapon touches its body, neck or head - hurt, and it runs (a push only sends it running)
                for (int i = Beast.All.Count - 1; i >= 0; i--)
                {
                    if (i >= Beast.All.Count) continue;
                    var animal = Beast.All[i];
                    if (animal == null || struckAnimal.Contains(animal)) continue;
                    // the spider's guard - its front legs raised before its face (2026-11-07, user: "Lets have in gaurd with is legs"), as a
                    // Dark Player's: a heavy blow breaks it (knocked stumbling back, Beast.GuardBreak) and carries on into it; a push meeting it
                    // shoves it all the same; any other blow is stopped dead with a knock of chitin and rebounds (Beast.GuardHeld - it may bite back)
                    if (Heavy && !push && animal.GuardTouches(m)) { ClashSound.Play(m.GetColumn(3), ClashSound.Knock); Noise.Make(animal.transform.position, 6f, this); animal.GuardBreak(transform.position); Wear(1); }
                    if (push && animal.GuardTouches(m)) { struckAnimal.Add(animal); ClashSound.Play(m.GetColumn(3), ClashSound.Knock); Noise.Make(animal.transform.position, 6f, this); animal.Hit(transform.position, 0f); LandedAt = Time.time; Wear(1); continue; }
                    if (animal.GuardTouches(m)) { struckAnimal.Add(animal); BlockedAt = Time.time; Wear(1); ClashSound.Play(m.GetColumn(3), ClashSound.Knock); Noise.Make(animal.transform.position, 6f, this); animal.GuardHeld(transform.position); BounceFrom = ReleaseEase(PhaseT); Enter(Phase.Bounce, BounceFor); return true; }
                    if (!animal.Touches(m)) continue;
                    struckAnimal.Add(animal);
                    var animalAt = animal.transform.position;
                    animal.Hit(transform.position, push ? 0f : dmg * animal.HitScale(m));   // (the spider's legs: a blow there lands for less - 2026-11-07)
                    Noise.Make(animalAt, 6f, this);   // (after the blow: the herd runs from you)
                    LandedAt = Time.time;
                    Wear(1);   // (a blow landed: 1 use)
                }
                // training dummies (2026-10-26): the blow lands and rocks it back; the plain one wears the weapon as any landed blow
                // (1 use), the Evil Dummy breaks it outright - and then this blow is over
                for (int i = TrainingDummy.All.Count - 1; i >= 0; i--)
                {
                    if (i >= TrainingDummy.All.Count) continue;
                    var dummy = TrainingDummy.All[i];
                    if (dummy == null || struckDummy.Contains(dummy) || !dummy.Touches(m)) continue;
                    struckDummy.Add(dummy);
                    dummy.Hit(transform.position);
                    LandedAt = Time.time;
                    if (dummy.Evil) { Wear(ushort.MaxValue); Enter(Phase.Idle, 0f); return true; }
                    Wear(1);
                }
                for (int i = DarkPlayer.All.Count - 1; i >= 0; i--)
                {
                    if (i >= DarkPlayer.All.Count) continue;
                    var dark = DarkPlayer.All[i];
                    if (dark == null || !dark.Alive || struckDark.Contains(dark)) continue;
                    // a heavy blow breaks its guard (2026-11-04 20:56, user: "For combat lets make heavy swings break blocks"): knocked aside with a
                    // knock, it's staggered out of its block (DarkPlayer.GuardBreak) - and the blow carries on into it, below
                    if (Heavy && !push && dark.GuardTouches(m)) { ClashSound.Play(m.GetColumn(3), ClashSound.Knock); Noise.Make(dark.transform.position, 6f, this); dark.GuardBreak(transform.position); Wear(1); }
                    // its block: only if your weapon meets its stick with its guard up (2026-10-24) - stopped dead with a ting, rebounding
                    // a push meeting its guard shoves it back all the same, guard and all - and doesn't rebound
                    if (push && dark.GuardTouches(m)) { struckDark.Add(dark); ClashSound.Play(m.GetColumn(3), ClashSound.Knock); Noise.Make(dark.transform.position, 6f, this); dark.Shove(transform.position, false); LandedAt = Time.time; Wear(1); continue; }
                    if (dark.GuardTouches(m)) { struckDark.Add(dark); BlockedAt = Time.time; Wear(1); ClashSound.Play(m.GetColumn(3)); Noise.Make(dark.transform.position, 6f, this); BounceFrom = ReleaseEase(PhaseT); Enter(Phase.Bounce, BounceFor); return true; }
                    if (!dark.Touches(m)) continue;
                    struckDark.Add(dark);
                    Noise.Make(dark.transform.position, 6f, this);
                    Wear(1);   // (a blow landed - or a push: 1 use)
                    if (push) { dark.Shove(transform.position, true); LandedAt = Time.time; continue; }
                    if (dark.Hit(transform.position, dmg, false)) LandedAt = Time.time;
                }
            }
            lastBoxT = PhaseT;
            return true;
        }

        void Sweep(float upTo)
        {
            if (eye == null) return;
            if (SweepWeapon()) return;
            float from = lastSweep;
            lastSweep = upTo;
            if (Current == Blow.Stab) { from = upTo; }   // (a stab: the one line, every frame)
            int steps = Mathf.Max(1, Mathf.CeilToInt((upTo - from) * 16f));
            var world = BlockWorld.Instance;
            for (int i = 0; i <= steps; i++)
            {
                float u = Mathf.Lerp(from, upTo, i / (float)steps);
                Vector3 dir = PathDir(u);
                float reach = Reach;
                if (Current == Blow.Stab) reach *= Mathf.Lerp(0.5f, 1f, upTo);   // (driven out)
                // (not through a wall: stopped at the first block in the way)
                if (world != null) reach = Mathf.Min(reach, BlockDistance(world, eye.position, dir, reach));
                var rat = Rat.Pick(eye.position, dir, reach, out _);
                if (rat != null && !struck.Contains(rat))
                {
                    struck.Add(rat);
                    float dmg = (W.damage + (Current == Blow.Overhead ? 1f : 0f)) * BlowMul;
                    rat.Hit(transform.position, dmg);
                    LandedAt = Time.time;
                    Noise.Make(rat.transform.position, 6f, this);
                }
                var animalHit = Beast.Pick(eye.position, dir, reach, out _);   // (a farm animal, 2026-10-28)
                if (animalHit != null && !struckAnimal.Contains(animalHit) && animalHit.BlocksFrom(transform.position))   // (the spider's guard takes it - 2026-11-07)
                {
                    struckAnimal.Add(animalHit);
                    if (Heavy) animalHit.GuardBreak(transform.position);
                    else { BlockedAt = Time.time; ClashSound.Play(eye.position + dir * reach * 0.8f, ClashSound.Knock); animalHit.GuardHeld(transform.position); Enter(Phase.Recover, W.recover * Slow); return; }
                    struckAnimal.Remove(animalHit);   // (its guard broken: the blow lands, below)
                }
                if (animalHit != null && !struckAnimal.Contains(animalHit))
                {
                    struckAnimal.Add(animalHit);
                    var animalHitAt = animalHit.transform.position;
                    animalHit.Hit(transform.position, (W.damage + (Current == Blow.Overhead ? 1f : 0f)) * BlowMul);
                    LandedAt = Time.time;
                    Noise.Make(animalHitAt, 6f, this);
                }
                // a Dark Player (creative only, for testing - 2026-10-24): hurt, or its guard stops the blow dead
                var dark = DarkPlayer.Pick(eye.position, dir, reach, out _);
                if (dark != null && !struckDark.Contains(dark))
                {
                    struckDark.Add(dark);
                    float dmg = (W.damage + (Current == Blow.Overhead ? 1f : 0f)) * BlowMul;
                    Noise.Make(dark.transform.position, 6f, this);
                    if (dark.Hit(transform.position, dmg)) LandedAt = Time.time;
                    else { BlockedAt = Time.time; ClashSound.Play(eye.position + dir * reach * 0.8f); Enter(Phase.Recover, W.recover * Slow); return; }
                }
            }
        }

        // how far along a ray the first solid block is (or max)
        static float BlockDistance(BlockWorld world, Vector3 o, Vector3 d, float max)
        {
            const float step = 0.1f;
            for (float t = step; t <= max; t += step)
            {
                var c = Vector3Int.FloorToInt(o + d * t);
                if (world.IsSolid(c)) return Mathf.Max(0f, t - step);
            }
            return max;
        }
    }

    static class CombatBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }
        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();
        static void Attach()
        {
            foreach (var b in Object.FindObjectsByType<BlockInteractor>())
                if (b.GetComponent<Combat>() == null) b.gameObject.AddComponent<Combat>();
        }
    }

    /// <summary>
    /// The flash when something takes damage (2026-10-24, user: "when player / creature takes damage they turn dark red for
    /// a second and it fades"): full dark red for a moment, then fading out over the rest of a second. Drawn by multiplying
    /// the body's tint (_BaseColor, through its MaterialPropertyBlock) - PlayerModel for the player, Rat for rats.
    /// </summary>
    public static class HurtFlash
    {
        public const float Length = 1f, Hold = 0.12f;
        public static readonly Color Red = new Color(0.8f, 0.08f, 0.06f, 1f);   // (times the skin's texture: a dark red)

        /// <summary>How red (0..1), <paramref name="hurtAt"/> being when the damage was taken.</summary>
        public static float Amount(float hurtAt)
        {
            float t = Time.time - hurtAt;
            if (t < 0f || t >= Length) return 0f;
            return t < Hold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - Hold) / (Length - Hold));
        }

        /// <summary>The tint to draw with: the usual one turned toward dark red by amount a.</summary>
        public static Color Tint(Color usual, float a) => Color.Lerp(usual, Red, a);
    }

    /// <summary>Box against box (2026-10-24): each box the unit cube (-0.5..0.5) under a matrix (turned, scaled, placed) - an exact
    /// separating-axis test, as the preview's dummy uses.</summary>
    public static class BoxHit
    {
        public static bool Overlap(Matrix4x4 a, Matrix4x4 b)
        {
            Vector3 ca = a.GetColumn(3), cb = b.GetColumn(3), d = cb - ca;
            var ha = new Vector3[] { (Vector3)a.GetColumn(0) * 0.5f, (Vector3)a.GetColumn(1) * 0.5f, (Vector3)a.GetColumn(2) * 0.5f };
            var hb = new Vector3[] { (Vector3)b.GetColumn(0) * 0.5f, (Vector3)b.GetColumn(1) * 0.5f, (Vector3)b.GetColumn(2) * 0.5f };
            for (int i = 0; i < 3; i++) { if (Apart(ha[i], d, ha, hb)) return false; if (Apart(hb[i], d, ha, hb)) return false; }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                    if (Apart(Vector3.Cross(ha[i], hb[j]), d, ha, hb)) return false;
            return true;
        }
        static bool Apart(Vector3 axis, Vector3 d, Vector3[] ha, Vector3[] hb)
        {
            float l = axis.magnitude;
            if (l < 1e-6f) return false;   // (parallel edges: no axis here)
            axis /= l;
            float ra = Mathf.Abs(Vector3.Dot(ha[0], axis)) + Mathf.Abs(Vector3.Dot(ha[1], axis)) + Mathf.Abs(Vector3.Dot(ha[2], axis));
            float rb = Mathf.Abs(Vector3.Dot(hb[0], axis)) + Mathf.Abs(Vector3.Dot(hb[1], axis)) + Mathf.Abs(Vector3.Dot(hb[2], axis));
            return Mathf.Abs(Vector3.Dot(d, axis)) > ra + rb;
        }
        /// <summary>Does the box run into a solid block of the world (a slab only as high as it is; not liquids)? at: that block's middle.</summary>
        public static bool World(BlockWorld world, Matrix4x4 box, out Vector3 at)
        {
            at = default;
            Vector3 c = box.GetColumn(3), a0 = box.GetColumn(0), a1 = box.GetColumn(1), a2 = box.GetColumn(2);
            Vector3 e = new Vector3(Mathf.Abs(a0.x) + Mathf.Abs(a1.x) + Mathf.Abs(a2.x), Mathf.Abs(a0.y) + Mathf.Abs(a1.y) + Mathf.Abs(a2.y), Mathf.Abs(a0.z) + Mathf.Abs(a1.z) + Mathf.Abs(a2.z)) * 0.5f;
            Vector3Int lo = Vector3Int.FloorToInt(c - e), hi = Vector3Int.FloorToInt(c + e);
            for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    for (int z = lo.z; z <= hi.z; z++)
                    {
                        var cell = new Vector3Int(x, y, z);
                        if (!world.IsSolid(cell) || world.IsLiquid(cell)) continue;
                        float h = Mathf.Clamp(world.HeightOf(cell), 0.05f, 1f);
                        var m = Matrix4x4.zero;
                        m.m00 = 1f; m.m11 = h; m.m22 = 1f; m.m33 = 1f;
                        m.m03 = x + 0.5f; m.m13 = y + h * 0.5f; m.m23 = z + 0.5f;
                        if (Overlap(box, m)) { at = new Vector3(x + 0.5f, y + h * 0.5f, z + 0.5f); return true; }
                    }
            return false;
        }

        /// <summary>Partway from one box to another (near enough for the small steps between frames).</summary>
        public static Matrix4x4 Lerp(Matrix4x4 a, Matrix4x4 b, float t)
        {
            var m = new Matrix4x4();
            for (int i = 0; i < 16; i++) m[i] = Mathf.Lerp(a[i], b[i], t);
            return m;
        }
    }

    /// <summary>
    /// The ting of a blow stopped by a block (2026-10-24, user: "add tinging - hitting a block stops the attack"): made here, no
    /// sound file - a few bright, slightly out-of-tune partials (as a struck bar rings) dying away over a third of a second, with a
    /// short click of noise at the strike. Played where the blow met the guard, pitched a little differently each time.
    /// </summary>
    public static class ClashSound
    {
        static AudioClip clip;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { clip = null; }

        public const float Volume = 0.8f;
        /// <summary>The pitch for a blow into a block of the world: the same ring, much lower - a dull knock.</summary>
        public const float Knock = 0.45f;

        public static void Play(Vector3 at, float pitch = 1f)
        {
            if (clip == null) clip = Make();
            var go = new GameObject("Ting");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Volume;
            src.pitch = pitch * Random.Range(0.92f, 1.08f);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = 24f;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        static AudioClip Make()
        {
            const int rate = 44100; const float len = 0.45f;
            int n = (int)(rate * len);
            var data = new float[n];
            float[] freq = { 2480f, 3710f, 5230f, 6890f, 8120f };   // (inharmonic, as a bar or blade rings)
            float[] amp = { 1f, 0.62f, 0.4f, 0.24f, 0.12f };
            float[] decay = { 9f, 12f, 16f, 22f, 30f };           // (the higher ones die first)
            var rng = new System.Random(7);
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, v = 0f;
                for (int k = 0; k < freq.Length; k++) v += amp[k] * Mathf.Exp(-decay[k] * t) * Mathf.Sin(2f * Mathf.PI * freq[k] * t + k);
                v *= Mathf.Min(1f, t / 0.0015f);   // (no click from a hard start)
                if (t < 0.012f) v += ((float)rng.NextDouble() * 2f - 1f) * 0.9f * (1f - t / 0.012f);   // (the strike)
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.9f;
            var c = AudioClip.Create("Ting", n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }
    }

    /// <summary>
    /// The sound of being hurt (2026-10-24, user: "add a hurt sound"): made here, no file - a dull body thump (a low tone dropping
    /// 170 to 55 Hz, dying in a fifth of a second) under a short breathy grunt (noise through two vocal-ish resonances, ~0.12 s).
    /// Played for you (not placed: your own), and placed where a Dark Player (lower) or a rat (much higher) is hit.
    /// </summary>
    public static class HurtSound
    {
        static AudioClip clip;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { clip = null; }

        public const float Volume = 0.9f;
        public const float DarkPitch = 0.8f, RatPitch = 1.9f;

        public static void Play(Vector3 at, float pitch = 1f, bool placed = true)
        {
            if (clip == null) clip = Make();
            var go = new GameObject("Hurt");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Volume;
            src.pitch = pitch * Random.Range(0.93f, 1.07f);
            src.spatialBlend = placed ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = 20f;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        static AudioClip Make()
        {
            const int rate = 44100; const float len = 0.32f;
            int n = (int)(rate * len);
            var data = new float[n];
            var rng = new System.Random(11);
            float phase = 0f, peak = 0f;
            // two resonators (a rough "uh" vowel) fed with noise, for the grunt
            float r1a = 0f, r1b = 0f, r2a = 0f, r2b = 0f;
            Resonator(520f, 90f, rate, out float a1, out float b1, out float c1);
            Resonator(1150f, 140f, rate, out float a2, out float b2, out float c2);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = Mathf.Lerp(170f, 55f, Mathf.Clamp01(t / 0.18f));
                phase += 2f * Mathf.PI * f / rate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 16f) * Mathf.Min(1f, t / 0.002f);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float y1 = a1 * noise + b1 * r1a + c1 * r1b; r1b = r1a; r1a = y1;
                float y2 = a2 * noise + b2 * r2a + c2 * r2b; r2b = r2a; r2a = y2;
                float env = Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-Mathf.Max(0f, t - 0.03f) * 22f);
                float grunt = (y1 + 0.6f * y2) * env;
                float v = thump * 1f + grunt * 0.55f;
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.9f;
            var c = AudioClip.Create("Hurt", n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        // a two-pole resonator at f Hz, bandwidth bw Hz: y = a*x + b*y1 + c*y2
        static void Resonator(float f, float bw, int rate, out float a, out float b, out float c)
        {
            float r = Mathf.Exp(-Mathf.PI * bw / rate);
            b = 2f * r * Mathf.Cos(2f * Mathf.PI * f / rate);
            c = -r * r;
            a = 1f - r;
        }
    }
}
