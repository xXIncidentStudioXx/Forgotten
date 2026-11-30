using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Forgotten.Player
{
    /// <summary>
    /// The ready combat system is retired (2026-11-10, user: "im going to do away with the ready combat system for now but id like to
    /// keep what we have to referance for other things so put it all in a folder Called Old Combat"). The whole of it - this file as it
    /// was (the ready stance on R, the walking-picked swings, blocks, heavies, combos, ripostes, guard breaks, weapon hit-box sweeps), the
    /// Dark Player, and every file it touched as they were - is kept, not compiled, in the project's "Old Combat" folder (next to Assets).
    ///
    /// What's left here is only the shape the rest of the game still reads, all at rest: never ready, never swinging or guarding, never
    /// taking the mouse (OwnsLeft / OwnsRight false), nothing parried (ParryWith / BreakGuard false) - so the poses, creatures and the
    /// controller that ask about it simply never see a fight. Left Mouse on a rat or an animal strikes it with whatever is held
    /// (BlockInteractor, as before), blocks break and tools work as ever. Still live: the hurt thump when you lose health, and the shared
    /// pieces below it (HurtFlash, BoxHit, ClashSound, HurtSound) that other things use.
    /// </summary>
    public class Combat : MonoBehaviour
    {
        public enum Phase { Idle, Aim, Windup, Release, Recover, Parry, ParryRecover, Flinch, Bounce }
        public enum Blow { SlashRight, SlashLeft, Overhead, Stab, UpRight, UpLeft, DownRight, DownLeft, Rising, Push }
        public enum Cover { Middle, High, Low, Left, Right, HighLeft, HighRight, LowLeft, LowRight }

        /// <summary>The local player's (the one with a BlockInteractor).</summary>
        public static Combat Instance { get; private set; }

        // ---- at rest, always (the old fight's state, read by PlayerModel, PlayerController and the creatures) ----
        public Phase Now => Phase.Idle;
        public Blow Current => Blow.SlashRight;
        public float PhaseT => 1f;
        public Cover Covering => Cover.Middle;
        public bool Ready => false;
        public Vector3 AimPoint => transform.position + transform.forward;
        public bool Swinging => false;
        public float Reach => 2.5f;
        public Blow PrevBlow => Blow.SlashRight;
        public bool ChainedIn => false;
        public bool FromGuard => false;
        public Cover GuardFrom => Cover.Middle;
        public bool Heavy => false;
        public float HeavyAmt => 0f;
        public float BounceFrom => 0f;

        /// <summary>Fighting never takes Left Mouse now: BlockInteractor has it (breaking, tools, striking a rat or an animal).</summary>
        public static bool OwnsLeft(BlockInteractor b) => false;
        /// <summary>Nor Right Mouse: there's no guard.</summary>
        public static bool OwnsRight(BlockInteractor b) => false;
        /// <summary>No guard to stop a blow: whatever bites or strikes you lands.</summary>
        public static bool ParryWith(Matrix4x4 attack) { lastAttack = attack; lastAttackAt = Time.time; return false; }
        // (the attack's own box, kept for GuardCut a moment after: the blow it lands with comes the same frame - 2026-11-12 01:13, user: "lets
        //  just make it a hit box and adjust its sizes")
        static Matrix4x4 lastAttack; static float lastAttackAt = -9f;
        /// <summary>Is a creature's blow landing now (its box handed in this frame)? Cloth worn cuts only those - not falls or burns (2026-11-12).</summary>
        public static bool BlowNow => Time.time - lastAttackAt <= 0.05f;

        // ---- blocking (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose Right Mouse held, the damage cut and the item worn, and a crude wooden shield) ----
        // Right Mouse held with something to block with raises a guard (Guarding): a Crude Shield (in the left hand, or the right) - or a tool or
        // weapon in the right hand (the axe, the scrap pick, the flint knife, the shovel, the Rusted Blade, a Large Bone). A creature's blow
        // landing from within GuardCone of where you look (PlayerStats.Hurt with where it came from - GuardCut) is cut - the shield takes
        // ShieldCut of it, a tool ToolCut - and wears what blocked it by GuardWear, with a knock. Not while Right Mouse is wanted for something
        // else (BlockInteractor.RightClaimed: putting a block down, eating, butchering or shearing, a skewer, a torch). While guarding, Left Mouse
        // doesn't swing. PlayerModel raises the arm (GuardPose).
        public const float ShieldCut = 0.9f, ToolCut = 0.5f, GuardCone = 75f;
        // Three shields since 2026-11-12 (user: "Lets make 3 shield sizes current being madium" - chose trade-offs): the small one takes 75% within
        // 60 degrees, the Crude Shield (the medium) as it was, the large 95% within 90 - and you walk at LargeGuardSpeed of your pace behind it
        // (PlayerController). How long each lasts is its recipe's (Durability): the small 45, the medium 75, the large 105.
        public const float SmallShieldCut = 0.75f, LargeShieldCut = 0.95f, SmallShieldCone = 60f, LargeShieldCone = 90f, LargeGuardSpeed = 0.6f;
        public static float CutOf(ItemKind shield) => shield == ItemKind.SmallCrudeShield ? SmallShieldCut : shield == ItemKind.LargeCrudeShield ? LargeShieldCut : ShieldCut;
        public static float ConeOf(ItemKind shield) => shield == ItemKind.SmallCrudeShield ? SmallShieldCone : shield == ItemKind.LargeCrudeShield ? LargeShieldCone : GuardCone;
        /// <summary>The shield guarding (or Empty: a tool).</summary>
        public ItemKind GuardKind { get; private set; }
        /// <summary>How much of your pace you keep while guarding: slower behind the large shield.</summary>
        public float GuardSpeed => Guarding && GuardShield && GuardKind == ItemKind.LargeCrudeShield ? LargeGuardSpeed : 1f;
        const int GuardWear = 1;
        public bool Guarding { get; private set; }
        /// <summary>Guarding with a shield (else a tool or weapon in the right hand).</summary>
        public bool GuardShield { get; private set; }
        /// <summary>When the guard last took a blow (PlayerModel jolts it).</summary>
        public float GuardHitAt { get; private set; } = -9f;
        public static bool Blocks(ItemKind k) => k == ItemKind.FlintAxe || k == ItemKind.StoneHammer || k == ItemKind.ScrapPickaxe || k == ItemKind.ScrapAxe || k == ItemKind.ScrapShovel || k == ItemKind.ScrapSword || k == ItemKind.FlintKnife || k == ItemKind.Shovel || k == ItemKind.LargeBone;
        /// <summary>What you'd block with if you raised the guard now - a shield (left hand first) or a tool or weapon in the right hand - and its
        /// cone; false with nothing to block with. For the hit box view (2026-11-12 01:09, user: "lets see the blocking hit boxes").</summary>
        public static bool BlockerNow(out bool shield, out ItemKind kind, out float cone)
        {
            shield = false; kind = ItemKind.Empty; cone = GuardCone;
            var inv = Inventory.Instance; if (inv == null) return false;
            var held = inv.Held; var left = inv.Worn(Inventory.Gear.LeftHand);
            if (!left.IsEmpty && ShieldModel.Is(left.kind)) { shield = true; kind = left.kind; }
            else if (!held.IsEmpty && ShieldModel.Is(held.kind)) { shield = true; kind = held.kind; }
            else if (!held.IsEmpty && Blocks(held.kind) && !Chiselling(held, left)) kind = held.kind;
            else return false;
            cone = shield ? ConeOf(kind) : GuardCone;
            return true;
        }
        /// <summary>Where the guard's cone is measured from and toward: your feet, and where you look (flat) - as GuardCut.</summary>
        public static bool GuardFrame(out Vector3 at, out Vector3 look)
        {
            var c = Instance; at = Vector3.zero; look = Vector3.forward;
            if (c == null) return false;
            var cam = Camera.main;
            look = cam != null ? cam.transform.forward : c.transform.forward; look.y = 0f;
            if (look.sqrMagnitude < 1e-4f) return false;
            look.Normalize(); at = c.transform.position;
            return true;
        }
        BlockInteractor placer;
        void UpdateGuard()
        {
            Guarding = false;
            var inv = Inventory.Instance; var mouse = Mouse.current;
            if (placer == null) placer = GetComponent<BlockInteractor>();
            if (inv == null || mouse == null || placer == null || !placer.CanAct || !mouse.rightButton.isPressed || placer.RightClaimed) return;
            var held = inv.Held; var left = inv.Worn(Inventory.Gear.LeftHand);
            bool shieldLeft = !left.IsEmpty && ShieldModel.Is(left.kind), shieldRight = !held.IsEmpty && ShieldModel.Is(held.kind);
            if (shieldLeft || shieldRight) { Guarding = true; GuardShield = true; GuardKind = shieldLeft ? left.kind : held.kind; return; }
            if (!held.IsEmpty && Blocks(held.kind) && !Chiselling(held, left)) { Guarding = true; GuardShield = false; GuardKind = ItemKind.Empty; }
        }
        // (2026-11-19 02:38, user: "also get rid of blocking when the hammer and chisel is in use": the Stone Hammer in the hand with a Rot Iron
        // Chisel in the left is a mason's pair, not a guard - no tool guard then, as PlayerModel's Chiselling)
        static bool Chiselling(ItemStack held, ItemStack left) =>
            !held.IsEmpty && held.kind == ItemKind.StoneHammer && !left.IsEmpty && left.kind == ItemKind.RotIronChisel;
        /// <summary>A creature's blow of <paramref name="amount"/> from <paramref name="from"/> (a point in the world), through the guard: cut and
        /// the blocker worn if it's up and the blow is in front; as it was if not.</summary>
        public static float GuardCut(Vector3 from, float amount)
        {
            var c = Instance; if (c == null || !c.Guarding || amount <= 0f) return amount;
            // a hit box now, not a cone (2026-11-12 01:13, user: "lets just make it a hit box and adjust its sizes"): blocked only if the blow's
            // own box (ParryWith, this frame) meets the guard's (PlayerModel.GuardBox - on the shield, or the guarding hand) - so it has to
            // come at what you hold up; a blow with no box (a stake from below) lands
            if (Time.time - lastAttackAt > 0.05f) return amount;
            var model = PlayerModel.Of(c.GetComponent<PlayerController>());
            if (model == null || !model.GuardBox(out var guard, out bool up) || !up || !BoxesMeet(guard, lastAttack)) return amount;
            var cam = Camera.main;
            Vector3 look = cam != null ? cam.transform.forward : c.transform.forward; look.y = 0f;
            var inv = Inventory.Instance;
            bool shieldLeft = inv != null && !inv.Worn(Inventory.Gear.LeftHand).IsEmpty && ShieldModel.Is(inv.Worn(Inventory.Gear.LeftHand).kind);
            if (inv != null) { if (c.GuardShield && shieldLeft) inv.WearLeft(GuardWear); else inv.WearHeld(GuardWear); }
            c.GuardHitAt = Time.time;
            ClashSound.Play(c.transform.position + Vector3.up * 1.1f + look.normalized * 0.5f, ClashSound.Knock);
            return amount * (1f - (c.GuardShield ? CutOf(c.GuardKind) : ToolCut));
        }

        /// <summary>Do two boxes meet - each the unit cube (-0.5..0.5) under its matrix, turned and stretched any way (separating axes)?</summary>
        public static bool BoxesMeet(Matrix4x4 a, Matrix4x4 b)
        {
            Vector3 ca = a.MultiplyPoint3x4(Vector3.zero), cb = b.MultiplyPoint3x4(Vector3.zero), d = cb - ca;
            var A = new Vector3[3]; var B = new Vector3[3]; var ea = new float[3]; var eb = new float[3];
            for (int i = 0; i < 3; i++)
            {
                Vector3 u = a.GetColumn(i), v = b.GetColumn(i);
                ea[i] = u.magnitude * 0.5f; eb[i] = v.magnitude * 0.5f;
                A[i] = ea[i] > 1e-6f ? u / (ea[i] * 2f) : Vector3.zero; B[i] = eb[i] > 1e-6f ? v / (eb[i] * 2f) : Vector3.zero;
            }
            bool Apart(Vector3 axis)
            {
                if (axis.sqrMagnitude < 1e-8f) return false;
                float ra = 0f, rb = 0f;
                for (int i = 0; i < 3; i++) { ra += ea[i] * Mathf.Abs(Vector3.Dot(A[i], axis)); rb += eb[i] * Mathf.Abs(Vector3.Dot(B[i], axis)); }
                return Mathf.Abs(Vector3.Dot(d, axis)) > ra + rb;
            }
            for (int i = 0; i < 3; i++) { if (Apart(A[i]) || Apart(B[i])) return false; }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (Apart(Vector3.Cross(A[i], B[j]))) return false;
            return true;
        }

        // ---- the bash (2026-11-16 17:36, user: "lets make a bash/push from blocking"): Left Mouse while guarding shoves the guard straight out
        // (PlayerModel.GuardPose - out over 0.09 s, held, back) and, as it gets there (BashLands), shoves back every creature in front of you
        // within BashReach (BashCone either way of where you look, about your height): a block with the shield (the small 0.75, the large 1.5),
        // 0.6 with a tool - Beast.Bash / Rat.Bash: it's broken off whatever it was at (a swipe, a bite, its raised legs) and carried back. Unhurt.
        // Landed on anything, the blocker wears 1 and knocks; one every BashEvery. The guard stays up through it
        public const float BashEvery = 0.8f, BashLands = 0.09f, BashReach = 2f, BashCone = 70f, BashTool = 0.6f;
        public static float BashDistOf(bool shield, ItemKind k) => !shield ? BashTool : k == ItemKind.SmallCrudeShield ? 0.75f : k == ItemKind.LargeCrudeShield ? 1.5f : 1f;
        /// <summary>When the last bash was thrown (the guard's arm shoved out - PlayerModel).</summary>
        public float BashAt { get; private set; } = -9f;
        float nextBashAt = -9f; bool bashPending;
        void UpdateBash()
        {
            var mouse = Mouse.current;
            if (Guarding && mouse != null && mouse.leftButton.wasPressedThisFrame && Time.time >= nextBashAt)
            {
                BashAt = Time.time; nextBashAt = Time.time + BashEvery; bashPending = true;
            }
            if (!bashPending || Time.time < BashAt + BashLands) return;
            bashPending = false;
            if (!GuardFrame(out var at, out var look)) return;
            float dist = BashDistOf(GuardShield, GuardKind), cosCone = Mathf.Cos(BashCone * Mathf.Deg2Rad);
            bool In(Vector3 p)
            {
                Vector3 d = p - at; float dy = d.y; d.y = 0f;
                float m = d.magnitude;
                return m <= BashReach && dy > -1.2f && dy < 1.8f && (m < 0.3f || Vector3.Dot(d / m, look) >= cosCone);
            }
            int landed = 0;
            for (int i = Beast.All.Count - 1; i >= 0; i--) { var b = Beast.All[i]; if (b != null && !b.IsDead && In(b.transform.position) && b.Bash(at, dist)) landed++; }
            for (int i = Rat.All.Count - 1; i >= 0; i--) { var r = Rat.All[i]; if (r != null && In(r.transform.position) && r.Bash(at, dist)) landed++; }
            if (landed == 0) return;
            var inv = Inventory.Instance;
            bool shieldLeft = inv != null && !inv.Worn(Inventory.Gear.LeftHand).IsEmpty && ShieldModel.Is(inv.Worn(Inventory.Gear.LeftHand).kind);
            if (inv != null) { if (GuardShield && shieldLeft) inv.WearLeft(GuardWear); else inv.WearHeld(GuardWear); }
            ClashSound.Play(at + Vector3.up * 1.1f + look * 0.6f, ClashSound.Knock * 0.9f);
            Forgotten.Creatures.Noise.Make(at + look, 6f, this);
        }

        float lastHurt = -9f;
        void Awake() { if (GetComponent<BlockInteractor>() != null) Instance = this; }
        void OnDestroy() { if (Instance == this) Instance = null; }
        void Update()
        {
            UpdateGuard();
            UpdateBash();
            // the thump of being hurt (2026-10-24) - heard as your own, not placed
            var stats = PlayerStats.Instance;
            if (stats != null && stats.HurtAt > lastHurt)
            {
                lastHurt = stats.HurtAt;
                HurtSound.Play(transform.position + Vector3.up * 1.2f, 1f, false);
            }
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
    /// A heavy swing ready (2026-11-12 15:39, user: "Ok heavy attaks a clunky to use" - the charge unclear): made here, no file - a short
    /// creak, as a rope or a leather grip drawn tight: a train of little stick-slip clicks, quickening (38 to 64 a second), each rung through
    /// a woody resonance, swelling in and gone in a quarter second, under a faint low thrum. Played for you (not placed), once a hold, as the
    /// wind-up comes full (BlockInteractor.HeavyFull).
    /// </summary>
    public static class HeavyReadySound
    {
        static AudioClip clip;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { clip = null; }

        public const float Volume = 0.55f;

        public static void Play()
        {
            if (clip == null) clip = Make();
            var cam = Camera.main;
            var go = new GameObject("Heavy Ready");
            if (cam != null) go.transform.position = cam.transform.position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip; src.volume = Volume; src.pitch = Random.Range(0.95f, 1.05f);
            src.spatialBlend = 0f; src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        static AudioClip Make()
        {
            const int rate = 44100; const float len = 0.26f;
            int n = (int)(rate * len);
            var data = new float[n];
            var rng = new System.Random(23);
            // a two-pole resonator (the wood) rung by each click
            float f0 = 620f, q = 9f, w = 2f * Mathf.PI * f0 / rate, r = Mathf.Exp(-w / (2f * q)), a1 = 2f * r * Mathf.Cos(w), a2 = -r * r;
            float y1 = 0f, y2 = 0f, phase = 0f, thrum = 0f, peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, k = t / len;
                float rateHz = Mathf.Lerp(38f, 64f, k);
                phase += rateHz / rate;
                float x = 0f;
                if (phase >= 1f) { phase -= 1f; x = 0.6f + 0.4f * (float)rng.NextDouble(); }   // (a click: the grip slipping a hair)
                x += ((float)rng.NextDouble() * 2f - 1f) * 0.02f;
                float y = x + a1 * y1 + a2 * y2; y2 = y1; y1 = y;
                thrum += 2f * Mathf.PI * Mathf.Lerp(85f, 110f, k) / rate;
                float env = Mathf.Min(1f, t / 0.05f) * Mathf.Clamp01((len - t) / 0.08f);
                float v = (y * 0.9f + Mathf.Sin(thrum) * 0.25f) * env;
                data[i] = v; peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.8f;
            var c = AudioClip.Create("Heavy Ready", n, 1, rate, false);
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
        public const float RatPitch = 1.9f;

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
