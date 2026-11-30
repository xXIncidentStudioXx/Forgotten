using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// A rat: a big, skittish thing of the tunnel mazes - near a block long nose to rump, two with its
    /// tail (see Scale).
    ///
    /// It runs about the tunnels in quick dashes, stopping to sniff, and keeps away from you: come
    /// within a few blocks of it (further if you carry a lit torch), or make a noise near it, and it
    /// bolts - off along the tunnels, as far from you as it can get.
    ///
    /// Unless it's bold (see Bold): in the dark - no lit torch in your hand or on a wall near you, no
    /// sky to speak of where you stand - or in a pack of three or more round you (torch or not). Bold,
    /// it creeps in on you, low, lunges and nips (a point of health), backs off a few blocks, and
    /// after a few seconds comes again.
    ///
    /// It's a scavenger. It smells out slime cubes' corpses (Slime Corpse blocks) not far off, runs to
    /// them and gnaws them away: a whole block of corpse down to a half, a half to nothing, a while
    /// each - so the dead don't lie in the tunnels for ever. Its gnawing is a faint noise, that slimes
    /// can hear.
    ///
    /// It goes from block to block (see Feet and Steps): along floors, up and down steps of a block,
    /// over slabs, down drops of two; never through liquid. Built of boxes like the slime, with its
    /// own skin (Resources/Creatures/Rat.png, Rat_Normal.png), lit as the torches are (dark where the
    /// sky can't reach), and two tiny eyes that glint dull red even in the dark.
    ///
    /// New rats come into the world as tokens: see CreatureKeeper (Seed, ComeOut).
    ///
    /// It can be struck (see Hit): it flinches and bolts. A few blows (maxHealth: three with your
    /// hand, two with a pickaxe) kill it: it jerks, rolls over onto its side, legs stiff, twitches a
    /// moment and lies still - a corpse, that stays where it fell (kept with the world by
    /// CreatureKeeper, as a "rat_corpse"). Other rats smell their dead and eat them.
    ///
    /// It's solid: you can't walk through it (see PushOut - PlayerController is pushed out of it).
    /// </summary>
    public class Rat : MonoBehaviour
    {
        [Tooltip("How fast it scurries about when nothing's bothering it (blocks a second).")]
        public float walkSpeed = 1.8f;
        [Tooltip("How fast it runs from you (blocks a second).")]
        public float runSpeed = 4.2f;
        [Tooltip("How near you can come (blocks) before it runs.")]
        public float fleeRadius = 6f;
        [Tooltip("How near you can come (blocks) with a lit torch before it runs - it can't abide the light.")]
        public float fleeRadiusLit = 10f;
        [Tooltip("Seconds it keeps running after it last noticed you.")]
        public float calmAfter = 3f;
        [Tooltip("How far (blocks) it can smell a slime's corpse.")]
        public int smellRadius = 10;
        [Tooltip("Seconds of gnawing to eat away half a block of corpse.")]
        public float gnawFor = 12f;
        [Tooltip("How long it stops between dashes, least and most (seconds).")]
        public Vector2 pauseFor = new Vector2(0.4f, 2.5f);
        [Tooltip("How often, stopping after a dash, it sits up on its haunches to sniff the air (0 never, 1 always).")]
        public float sitUpChance = 0.35f;
        [Tooltip("How long it stays sat up, least and most (seconds).")]
        public Vector2 sitFor = new Vector2(1.8f, 4f);

        [Header("Biting")]
        [Tooltip("How far off (blocks) a bold rat notices you and comes for you.")]
        public float noticeRadius = 12f;
        [Tooltip("How fast it creeps in on you (blocks a second).")]
        public float creepSpeed = 1.3f;
        [Tooltip("How near (blocks) it gets before it lunges.")]
        public float biteReach = 1.1f;
        [Tooltip("Health a nip takes.")]
        public float biteDamage = 1f;
        [Tooltip("Seconds, least and most, after a nip before it comes again.")]
        public Vector2 backOffFor = new Vector2(3f, 5f);
        [Tooltip("How many rats round you (this one too) make a pack bold enough to bite - torch or not.")]
        public int packSize = 3;
        [Tooltip("How near each other (blocks) rats must be to count as a pack.")]
        public float packRadius = 6f;
        [Tooltip("Sky light where you stand (0-255) below which it's dark enough, with no torch about, for one rat on its own to dare.")]
        public int darkBelow = 60;

        [Header("Health")]
        [Tooltip("Blows it takes to kill (a blow with your hand is 1, with a pickaxe 2).")]
        public float maxHealth = 3f;
        [Tooltip("Seconds of gnawing for a rat to eat a dead one (more rats at it, sooner).")]
        public float eatCorpseFor = 20f;

        /// <summary>Every (living) rat there is.</summary>
        public static readonly List<Rat> All = new List<Rat>();
        /// <summary>Every dead rat lying about (loaded).</summary>
        public static readonly List<Rat> Corpses = new List<Rat>();
        /// <summary>What a dead rat is kept as with a saved world (see CreatureKeeper).</summary>
        public const string CorpseKind = "rat_corpse";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Corpses.Clear(); furMat = null; eyeMat = null; deadEyeMat = null; Forgotten.Player.MadeCache.Clear(meshes); corpseHalf = null; corpseFull = null; }

        /// <summary>How much bigger it's drawn than the boxes it's built of (Build): 1.5 - near a block
        /// nose to rump, two with its tail, its back 0.35 up, 0.68 sat up.</summary>
        public const float Scale = 1.5f;
        // how much room it needs over its feet (blocks) - its back, a little over; sat up it ducks
        const float Room = 0.4f * Scale;

        /// <summary>Makes a rat with its feet at foot.</summary>
        public static Rat Spawn(Vector3 foot, int seed)
        {
            var go = new GameObject("Rat");
            go.transform.position = foot;
            go.transform.rotation = Quaternion.Euler(0f, (seed % 360 + 360) % 360, 0f);
            var r = go.AddComponent<Rat>();
            r.seed = seed;
            return r;
        }

        /// <summary>A dead rat, lying where it was (on its side), its feet at foot, facing yaw - as
        /// kept with a saved world, or in a chunk that unloaded.</summary>
        public static Rat SpawnCorpse(Vector3 foot, float yaw)
        {
            // (kept with the side it lies on folded into its yaw: 720 more, on its right - see KeptYaw)
            bool onRight = yaw >= 360f;
            yaw = Mathf.Repeat(yaw, 360f);
            var go = new GameObject("Rat (dead)");
            go.SetActive(false);   // (so it's never on the living list, even for a moment)
            go.transform.position = foot;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var r = go.AddComponent<Rat>();
            r.seed = Mathf.RoundToInt(yaw * 7f) + 1;
            r.dead = true; r.diedAt = -100f;   // (long dead: lying still already)
            r.side = onRight ? -1f : 1f;
            go.SetActive(true);
            return r;
        }

        /// <summary>Dead (a corpse lying about)?</summary>
        public bool IsDead => dead;
        /// <summary>Which way it faces (its body turns, not its transform).</summary>
        public float Yaw => yaw;
        /// <summary>A dead one, as kept with the world: which way it faces, and 720 more if it lies on
        /// its right side (SpawnCorpse undoes it).</summary>
        public float KeptYaw => Mathf.Repeat(yaw, 360f) + (side < 0f ? 720f : 0f);

        /// <summary>Somewhere a rat could stand, at or just around foot: the feet there, or false.</summary>
        public static bool StandAt(BlockWorld world, Vector3 foot, out Vector3 feet)
        {
            var c = Vector3Int.FloorToInt(foot + Vector3.up * 0.05f);
            for (int dy = 0; dy >= -1; dy--)
            {
                var n = c + Vector3Int.up * dy;
                float f = Feet(world, n);
                if (!float.IsNaN(f)) { feet = new Vector3(n.x + 0.5f, f, n.z + 0.5f); return true; }
            }
            feet = default; return false;
        }

        int seed;
        System.Random rng;
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        void OnEnable() { if (dead) Corpses.Add(this); else All.Add(this); }
        void OnDisable() { All.Remove(this); Corpses.Remove(this); }
        void OnDestroy() => own.Dispose();

        PlayerController player;
        bool dead; float diedAt, health = -1f;
        /// <summary>The block it's in (or last stood in): its walk runs block to block (see Bodies).</summary>
        public Vector3Int Node => node;
        float eaten;   // (dead: how much of it the rats have eaten, 0..1)

        void Start()
        {
            rng = new System.Random(seed);
            if (health < 0f) health = maxHealth;
            Build();
            var world = BlockWorld.Instance;
            if (world != null) node = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            pauseUntil = Time.time + R(0.2f, 1f);
        }

        // ------------------------------------------------------------ where it can go

        // The block a rat stands in: the height of its feet there, or NaN if it can't stand there.
        // Air over a whole block: on that block. A slab (a short solid block - a slime's corpse):
        // on top of it, if there's room. Never in liquid, or on it.
        static float Feet(BlockWorld world, Vector3Int c)
        {
            if (world.IsLiquid(c)) return float.NaN;
            if (world.IsSolid(c))
            {
                float h = world.HeightOf(c);
                if (h >= 1f) return float.NaN;                                     // (a whole block: no room)
                float top = c.y + h;
                if (world.IsSolid(c + Vector3Int.up) && c.y + 1 - top < Room) return float.NaN;
                return top;
            }
            var below = c + Vector3Int.down;
            if (!world.IsSolid(below) || world.HeightOf(below) < 1f) return float.NaN;   // (nothing under it - or a slab: it stands in the slab's own block)
            return c.y;
        }

        static readonly Vector3Int[] Dirs = { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };

        // where it can get to in one step from c: along, up a block (or a slab), down a block or two
        static void Steps(BlockWorld world, Vector3Int c, float feet, List<Vector3Int> into)
        {
            into.Clear();
            foreach (var d in Dirs)
            {
                var side = c + d;
                // level (or onto a slab beside it)
                float f = Feet(world, side);
                if (!float.IsNaN(f) && Mathf.Abs(f - feet) <= 0.55f) { into.Add(side); continue; }
                // up a block: room over it to climb
                var up = side + Vector3Int.up;
                if (!world.IsSolid(c + Vector3Int.up))
                {
                    f = Feet(world, up);
                    if (!float.IsNaN(f) && f - feet > 0f && f - feet <= 1.05f) { into.Add(up); continue; }
                }
                // down a block or two: the way over the edge open
                if (world.IsSolid(side) || world.IsLiquid(side)) continue;
                for (int dy = 1; dy <= 2; dy++)
                {
                    var down = side + Vector3Int.down * dy;
                    f = Feet(world, down);
                    if (!float.IsNaN(f)) { into.Add(down); break; }
                    if (world.IsSolid(down) || world.IsLiquid(down)) break;
                }
            }
        }

        static Vector3 FootOf(BlockWorld world, Vector3Int c)
        {
            float f = Feet(world, c);
            return new Vector3(c.x + 0.5f, float.IsNaN(f) ? c.y : f, c.z + 0.5f);
        }

        // A search outward from where it is, step by step, up to maxSteps away (and no more than
        // maxNodes blocks looked at). For each block reached: the block it was reached from.
        readonly Dictionary<Vector3Int, Vector3Int> from = new Dictionary<Vector3Int, Vector3Int>();
        readonly Dictionary<Vector3Int, int> stepsTo = new Dictionary<Vector3Int, int>();
        readonly Queue<Vector3Int> open = new Queue<Vector3Int>();
        readonly List<Vector3Int> stepBuf = new List<Vector3Int>(8);
        void Search(BlockWorld world, Vector3Int start, int maxSteps, int maxNodes, HashSet<Vector3Int> stopAt = null)
        {
            from.Clear(); stepsTo.Clear(); open.Clear();
            from[start] = start; stepsTo[start] = 0; open.Enqueue(start);
            // (blocks other bodies are in aren't on its way: another rat's, a slime's, a Dark Player's - see Bodies)
            var taken = Bodies.TakenFor(this);
            while (open.Count > 0 && from.Count < maxNodes)
            {
                var c = open.Dequeue();
                if (stopAt != null && stopAt.Contains(c)) { reached = c; return; }
                int s = stepsTo[c];
                if (s >= maxSteps) continue;
                Steps(world, c, Feet(world, c), stepBuf);
                foreach (var n in stepBuf)
                {
                    if (from.ContainsKey(n) || taken.Contains(n)) continue;
                    from[n] = c; stepsTo[n] = s + 1; open.Enqueue(n);
                }
            }
            reached = null;
        }
        Vector3Int? reached;

        readonly List<Vector3Int> path = new List<Vector3Int>();
        int pathAt;
        void PathTo(Vector3Int goal)
        {
            path.Clear();
            var c = goal;
            int guard = 0;
            while (from.TryGetValue(c, out var p) && p != c && guard++ < 512) { path.Add(c); c = p; }
            path.Reverse();
            pathAt = 0;
        }

        // ------------------------------------------------------------ what it does

        enum Doing { Pausing, Scurrying, Fleeing, Gnawing, Stalking, Lunging, BackingOff }
        Doing doing = Doing.Pausing;
        Vector3Int node;                 // the block it's in (or last stood in)
        float pauseUntil, calmAt, nextSniff, nextGnawNoise, gnawStart, fallSpeed, nextSky, skyAt = 1f;
        Vector3 threat; bool frightened;
        bool bold; float nextBoldCheck, nextAttackAt, nextStalkPlan, lungeStart, lungeRise, lungeReach; bool bitThisLunge;
        Vector3Int gnawing;              // the corpse it's eating
        float moved;                     // how far it went this frame (for its legs)

        /// <summary>A sound, at at, carrying reach blocks (see Noise): close enough, and it bolts.
        /// (Other rats' gnawing it's used to.)</summary>
        public void Hear(Vector3 at, float reach, Object source = null)
        {
            if (source is Rat || bold) return;   // (bold, a noise doesn't put it off)
            float d = Vector3.Distance(at, transform.position);
            if (d > reach) return;
            Frighten(at);
        }

        void Frighten(Vector3 from)
        {
            threat = from;
            calmAt = Time.time + calmAfter;
            frightened = true;
            if (doing != Doing.Fleeing && Time.time >= nextFleePlan) planFlee = true;   // (not every frame, if it's cornered)
        }
        bool planFlee;
        float nextFleePlan;

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering || root == null) return;
            UpdateHurtFlash();
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (PlayerController.Ghost) player = null;   // (creative's ghost: it doesn't know you're there)
            else if (player == null) player = Bodies.FindPlayer();
            moved = 0f;

            // into lava (or lava come to it): gone
            var here = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            if (world.IsLiquid(here) && world.GlowsId(world.GetBlockId(here))) { Destroy(gameObject); return; }

            // dead: it lies there (dropping if what's under it goes), till the rats have eaten it
            if (dead)
            {
                if (eaten >= 1f) { Destroy(gameObject); return; }
                Fall(world, dt);
                Look(world);
                AnimateDead();
                return;
            }

            // shoved off by your guard (Combat's bash): carried back along the ground, nothing else meanwhile
            if (Time.time - bashAt < BashTime) { BashStep(world); Animate(dt); return; }

            // nothing under it any more: it drops to whatever's below
            if (Fall(world, dt)) { Animate(dt); return; }

            // bold (in the dark, or in a pack)? then it comes for you; if not, it keeps away
            if (Time.time >= nextBoldCheck) { nextBoldCheck = Time.time + 0.5f; bold = Bold(world); }
            bool attacking = doing == Doing.Stalking || doing == Doing.Lunging || doing == Doing.BackingOff;
            if (bold)
            {
                frightened = false; planFlee = false;
                if (!attacking && Time.time >= nextAttackAt && doing != Doing.Fleeing) { doing = Doing.Stalking; nextStalkPlan = 0f; path.Clear(); }
            }
            else
            {
                if (doing == Doing.Stalking || doing == Doing.Lunging) { doing = Doing.Pausing; pauseUntil = Time.time + R(0.2f, 0.6f); }
                // you: too near (nearer still is fine if you're dark), and it runs
                if (player != null)
                {
                    Vector3 you = player.transform.position;
                    float reach = HoldingLight() ? fleeRadiusLit : fleeRadius;
                    if (Vector3.Distance(you, transform.position) < reach) Frighten(you);
                }
            }
            if (frightened && Time.time >= calmAt && doing != Doing.Fleeing) frightened = false;

            if (planFlee) { planFlee = false; PlanFlee(world); }

            switch (doing)
            {
                case Doing.Pausing:
                    if (Time.time >= pauseUntil) Decide(world);
                    break;
                case Doing.Scurrying:
                case Doing.Fleeing:
                    if (!Walk(world, dt, doing == Doing.Fleeing ? runSpeed : walkSpeed))
                    {
                        // got there (or the way's gone): a moment still, sniffing
                        if (doing == Doing.Fleeing && frightened && Time.time < calmAt) { PlanFlee(world); break; }
                        if (doing == Doing.Scurrying && wantGnaw && spotFor.TryGetValue(node, out var spot) && spot == gnawing) { StartGnaw(); break; }   // (only once it's really there)
                        wantGnaw = false;
                        doing = Doing.Pausing; pauseUntil = Time.time + R(pauseFor.x, pauseFor.y);
                        // (now and then it sits up on its haunches a while, front paws up, sniffing the air)
                        if (!frightened && rng.NextDouble() < sitUpChance && RoomToSit(world)) { pauseUntil = Time.time + R(sitFor.x, sitFor.y); sitUntil = pauseUntil - 0.3f; }
                    }
                    break;
                case Doing.Gnawing:
                    Gnaw(world);
                    break;
                case Doing.Stalking:
                    Stalk(world, dt);
                    break;
                case Doing.Lunging:
                    Lunge();
                    break;
                case Doing.BackingOff:
                    if (!Walk(world, dt, runSpeed)) { doing = Doing.Pausing; pauseUntil = Time.time + R(0.4f, 1.2f); }
                    break;
            }
            Look(world);
            Animate(dt);
        }

        // room over it to sit up (0.68 blocks: on a slab, under a low ceiling, it hasn't)
        bool RoomToSit(BlockWorld world)
        {
            float f = Feet(world, node);
            if (float.IsNaN(f)) return false;
            return f - node.y + 0.46f * Scale <= 1f || !world.IsSolid(node + Vector3Int.up);
        }

        // ---- biting

        // Bold enough to come for you: you're near enough, alive, and either it's dark (no lit torch in
        // your hand or on a wall near you, little sky where you stand) or there are enough of them
        // round you to make a pack (then a torch doesn't put them off).
        bool Bold(BlockWorld world)
        {
            if (player == null || PlayerStats.Dead) return false;
            Vector3 you = player.transform.position;
            if (Vector3.Distance(you, transform.position) > noticeRadius) return false;
            int pack = 0;
            foreach (var r in All)
                if (r != null && Vector3.Distance(r.transform.position, transform.position) <= packRadius && Vector3.Distance(r.transform.position, you) <= noticeRadius) pack++;
            if (pack >= packSize) return true;
            if (HoldingLight()) return false;
            var at = Vector3Int.FloorToInt(you + Vector3.up * 0.5f);
            if (Chunk.SkyAtWorld(world, at.x, at.y, at.z) >= darkBelow) return false;
            var torches = Torches.Instance;
            if (torches != null)
                for (int x = -4; x <= 4; x++)
                    for (int y = -3; y <= 3; y++)
                        for (int z = -4; z <= 4; z++)
                            if (torches.IsLit(at + new Vector3Int(x, y, z))) return false;   // (a torch burning near you lights you)
            return true;
        }

        readonly HashSet<Vector3Int> nearYou = new HashSet<Vector3Int>();

        // creeping in on you, low, the way to you worked out afresh as you move; near enough: it lunges
        void Stalk(BlockWorld world, float dt)
        {
            if (player == null) { doing = Doing.Pausing; pauseUntil = Time.time + 0.5f; return; }
            Vector3 you = player.transform.position, me = transform.position;
            Vector3 flat = new Vector3(you.x - me.x, 0f, you.z - me.z);
            if (flat.magnitude <= biteReach && Mathf.Abs(you.y - me.y) < 1.2f)
            {
                doing = Doing.Lunging; lungeStart = Time.time; bitThisLunge = false;
                // (the leap: up to your waist - half your height, lower crouched, hardly at all lying down - and in at you)
                float waist = you.y + player.BodyHeight * WaistAt;
                lungeRise = Mathf.Clamp(waist - (me.y + JawsUp), 0f, 1.1f);
                lungeReach = Mathf.Clamp(flat.magnitude - player.radius - NoseAhead + 0.1f, 0.15f, 0.8f);
                wantYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
                return;
            }
            if (Time.time >= nextStalkPlan || pathAt >= path.Count)
            {
                nextStalkPlan = Time.time + 0.6f;
                SnapNode(world);
                var yc = Vector3Int.FloorToInt(you + Vector3.up * 0.05f);
                // (somewhere to stand within a nip of you - your own block, or one beside you near enough;
                // if there's none, anywhere next to you)
                nearYou.Clear();
                for (int pass = 0; pass < 2 && nearYou.Count == 0; pass++)
                    for (int x = -1; x <= 1; x++)
                        for (int z = -1; z <= 1; z++)
                            for (int y = -1; y <= 1; y++)
                            {
                                var c = yc + new Vector3Int(x, y, z);
                                float f = Feet(world, c);
                                if (float.IsNaN(f)) continue;
                                if (pass == 0 && (new Vector2(c.x + 0.5f - you.x, c.z + 0.5f - you.z).magnitude > biteReach - 0.05f || Mathf.Abs(f - you.y) >= 1.2f)) continue;
                                nearYou.Add(c);
                            }
                if (nearYou.Contains(node)) { path.Clear(); path.Add(node); pathAt = 0; }   // (in the right block: to its middle, within a nip of you)
                else
                {
                    Search(world, node, 24, 1500, nearYou);
                    if (reached == null) { doing = Doing.Pausing; pauseUntil = Time.time + R(0.8f, 1.6f); nextAttackAt = Time.time + 1f; return; }   // (no way to you)
                    PathTo(reached.Value);
                }
            }
            if (pathAt < path.Count) Walk(world, dt, creepSpeed);
            else if (flat.sqrMagnitude > 1e-4f) wantYaw = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;   // (right by you: facing you)
        }

        // The leap (2026-10-24; was a low thrust along the ground): a crouch (LungeWindup), then up off the
        // ground at you in an arc (LungeAir) - at the top of it its jaws are at your waist, and it bites
        // there - and down again where it leapt from (its feet never leave its block: the leap is drawn,
        // root.localPosition, and its hit box goes with it); then back it goes.
        const float LungeWindup = 0.12f, LungeAir = 0.42f, LungeTime = LungeWindup + LungeAir;
        const float WaistAt = 0.52f;     // (your waist: this much of your height up)
        const float JawsUp = 0.25f;      // (its jaws, standing: this high over its feet)
        const float NoseAhead = 0.55f;   // (its nose: this far ahead of its feet)
        void Lunge()
        {
            if (player == null) { doing = Doing.Pausing; pauseUntil = Time.time + 0.5f; return; }
            float k = (Time.time - lungeStart) / LungeTime;
            if (!bitThisLunge && Time.time - lungeStart >= LungeWindup + LungeAir * 0.5f)   // (at the top of the leap)
            {
                bitThisLunge = true;
                Vector3 you = player.transform.position, me = transform.position;
                if (new Vector2(you.x - me.x, you.z - me.z).magnitude <= biteReach + 0.35f && Mathf.Abs(you.y - me.y) < 1.4f)
                {
                    // (your guard up in time, facing it: the nip is parried - it's knocked back and keeps off a moment)
                    // (2026-10-24: parried only if the bite meets your weapon - a low guard, down where it is; its box a little grown: the jaws)
                    if (Combat.ParryWith(Matrix4x4.TRS(HitCentre, HitRotation, HitHalf * 3f))) { flinchAt = Time.time; nextAttackAt = Mathf.Max(nextAttackAt, Time.time + 2f); }
                    else
                    {
                        var stats = PlayerStats.Instance;
                        if (stats != null) stats.Hurt(biteDamage, transform.position);   // (from the rat: the view jolts away from it)
                    }
                }
            }
            if (k >= 1f) BackOff(BlockWorld.Instance);
        }

        // after a nip: off a few blocks from you, a while, then (if still bold) again
        void BackOff(BlockWorld world)
        {
            nextAttackAt = Time.time + R(backOffFor.x, backOffFor.y);
            SnapNode(world);
            Search(world, node, 6, 300);
            Vector3 you = player != null ? player.transform.position : transform.position;
            Vector3Int best = node; float bestD = -1f;
            foreach (var kv in stepsTo)
            {
                float d = Vector3.Distance(new Vector3(kv.Key.x + 0.5f, kv.Key.y, kv.Key.z + 0.5f), you);
                if (d > bestD) { bestD = d; best = kv.Key; }
            }
            if (best == node) { doing = Doing.Pausing; pauseUntil = Time.time + 1f; return; }
            PathTo(best);
            doing = Doing.BackingOff;
        }

        // ---- its hit box: what you aim at, and hit (see BlockInteractor)
        //
        // A box turned with it, a little bigger than its body so it's not fiddly to hit: 0.4 wide,
        // 0.48 high, 1 long, round its body and head (its tail's left out). Sat up, it's taller and
        // shorter; lunging, it goes with it.
        static readonly Vector3 BoxCentre = new Vector3(0f, 0.21f, 0.13f), BoxHalf = new Vector3(0.2f, 0.24f, 0.5f);
        static readonly Vector3 SatCentre = new Vector3(0f, 0.36f, -0.06f), SatHalf = new Vector3(0.2f, 0.38f, 0.3f);
        float SitEased => sit * sit * (3f - 2f * sit);
        /// <summary>The middle of its hit box, in the world.</summary>
        public Vector3 HitCentre => transform.position + (root != null ? root.localPosition : Vector3.zero) + HitRotation * Vector3.Lerp(BoxCentre, SatCentre, SitEased);
        /// <summary>Half its hit box's size, along its own axes (x across, y up, z nose to rump).</summary>
        public Vector3 HitHalf => Vector3.Lerp(BoxHalf, SatHalf, SitEased);
        /// <summary>Which way its hit box is turned (with it).</summary>
        public Quaternion HitRotation => Quaternion.Euler(0f, yaw, 0f);

        /// <summary>The nearest rat along a ray, within max blocks (dist: how far), or null.</summary>
        public static Rat Pick(Vector3 origin, Vector3 dir, float max, out float dist)
        {
            Rat best = null; dist = max;
            foreach (var r in All)
            {
                if (r == null || r.root == null) continue;
                var inv = Quaternion.Inverse(r.HitRotation);
                Vector3 o = inv * (origin - r.HitCentre), d = inv * dir, h = r.HitHalf;
                if (Torches.RayBox(o, d, -h, h, out float t) && t >= 0f && t < dist) { dist = t; best = r; }
            }
            return best;
        }

        /// <summary>Struck (by you, from where you are), taking damage (of its maxHealth): it bolts -
        /// even a bold one breaks off and keeps away a while. Enough blows, and it's dead. True if
        /// that killed it.</summary>
        public bool Hit(Vector3 from, float damage = 1f)
        {
            if (dead) return false;
            if (health < 0f) health = maxHealth;   // (struck before it's had a frame)
            health -= damage;
            hurtAt = Time.time;   // (the dark red flash: HurtFlash)
            HurtSound.Play(transform.position + Vector3.up * 0.15f, HurtSound.RatPitch);   // (2026-10-24: hurt - the thump, small and high)
            if (health <= 0f) { Die(from); return true; }
            bold = false; nextBoldCheck = Time.time + 6f;   // (a while before it dares again)
            nextAttackAt = Mathf.Max(nextAttackAt, Time.time + 6f);
            if (doing == Doing.Stalking || doing == Doing.Lunging || doing == Doing.BackingOff || doing == Doing.Gnawing) doing = Doing.Pausing;
            sitUntil = 0f;
            nextFleePlan = 0f;
            Frighten(from);
            flinchAt = Time.time;
            return false;
        }
        float flinchAt = -10f;

        // ---- bashed (2026-11-16 17:36, user: "lets make a bash/push from blocking"): your guard shoved into it - carried dist back from you over
        // BashTime (stopping at a wall or a drop of more than half a block, up or down a step as it goes), then it breaks off and keeps away a
        // while, as struck - unhurt
        const float BashTime = 0.3f;
        float bashAt = -9f, bashWas, bashDist; Vector3 bashDir = Vector3.back;
        /// <summary>Shoved by your guard from <paramref name="from"/>, <paramref name="dist"/> blocks: true if it was.</summary>
        public bool Bash(Vector3 from, float dist)
        {
            if (dead) return false;
            bold = false; nextBoldCheck = Time.time + 6f;
            nextAttackAt = Mathf.Max(nextAttackAt, Time.time + 6f);
            doing = Doing.Pausing; path.Clear(); sitUntil = 0f; nextFleePlan = 0f;
            Frighten(from);
            flinchAt = Time.time;
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            bashDir = away.normalized; bashAt = Time.time; bashWas = 0f; bashDist = dist;
            return true;
        }
        void BashStep(BlockWorld world)
        {
            float u = Mathf.Clamp01((Time.time - bashAt) / BashTime), pr = u * u * (3f - 2f * u);
            Vector3 p = transform.position, q = p + bashDir * ((pr - bashWas) * bashDist);
            bashWas = pr;
            var c = Vector3Int.FloorToInt(q + Vector3.up * 0.3f);
            float f = Feet(world, c);
            if (float.IsNaN(f) || Mathf.Abs(f - p.y) > 0.55f) { c = Vector3Int.FloorToInt(q + Vector3.up * 0.05f); f = Feet(world, c); }
            if (float.IsNaN(f) || Mathf.Abs(f - p.y) > 0.55f) { bashAt = -9f; return; }   // (a wall, or a drop: it stops there)
            q.y = f; transform.position = q; node = c;
        }

        // killed: off the living, onto the dead - it jerks, rolls onto its side, twitches, lies still
        void Die(Vector3 from)
        {
            dead = true; diedAt = Time.time; flinchAt = Time.time;
            doing = Doing.Pausing; path.Clear(); sit = 0f; sitUntil = 0f; low = 0f; bold = false; frightened = false;
            All.Remove(this);
            if (!Corpses.Contains(this)) Corpses.Add(this);
            gameObject.name = "Rat (dead)";
            // (it rolls away from the blow: onto the side away from you)
            Vector3 away = transform.position - from; away.y = 0f;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            side = Vector3.Dot(away, right) >= 0f ? -1f : 1f;
            foreach (var e in eyeR) if (e != null) e.sharedMaterial = DeadEyes();
        }
        float side = 1f;   // (dead: which side it lies on - +1 rolled to its left, -1 to its right)

        static Material deadEyeMat;
        static Material DeadEyes()
        {
            if (deadEyeMat != null) return deadEyeMat;
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            deadEyeMat = new Material(unlit != null ? unlit : eyeMat.shader) { name = "Rat Eye (dead)", color = new Color(0.05f, 0.04f, 0.04f) };
            return deadEyeMat;
        }

        // ---- solid: you can't walk through it
        //
        // Its body as a box, turned with it (a little smaller than the hit box; the lunge and the
        // flinch don't move it), and how far to push something round and upright - your body, a
        // square radius across and height high, its feet at feet - out of every rat it's in, sideways.

        static readonly Vector3 SolidHalf = new Vector3(0.16f, 0.24f, 0.43f);
        static readonly Vector3 SolidSatHalf = new Vector3(0.16f, 0.38f, 0.26f);

        /// <summary>How far (sideways) to move a body (feet at feet, a square 2·radius across, height
        /// high) so it's in no living rat (a dead one lies low: you step over it). Zero if it's in none.</summary>
        public static Vector3 PushOut(Vector3 feet, float radius, float height)
        {
            Vector3 push = Vector3.zero;
            Vector3 p = feet;
            {
                foreach (var r in All)
                {
                    if (r == null || r.root == null || r.dead) continue;
                    var rot = Quaternion.Euler(0f, r.yaw, 0f);
                    float se = r.SitEased;
                    Vector3 c = r.transform.position + rot * Vector3.Lerp(BoxCentre, SatCentre, se);
                    Vector3 h = Vector3.Lerp(SolidHalf, SolidSatHalf, se);
                    // up and down: only if your body and its overlap (standing above it, no)
                    if (p.y >= c.y + h.y - 0.05f || p.y + height <= c.y - h.y) continue;
                    // sideways: the separating axes of a square and a turned rectangle
                    Vector3 rx = rot * Vector3.right, rz = rot * Vector3.forward;
                    Vector3 d = new Vector3(p.x + push.x - c.x, 0f, p.z + push.z - c.z);
                    float best = float.MaxValue; Vector3 bestAxis = Vector3.zero; bool apart = false;
                    for (int a = 0; a < 4 && !apart; a++)
                    {
                        Vector3 ax = a == 0 ? Vector3.right : a == 1 ? Vector3.forward : a == 2 ? rx : rz;
                        float dist = Vector3.Dot(d, ax);
                        float mine = radius * (Mathf.Abs(ax.x) + Mathf.Abs(ax.z));
                        float its = h.x * Mathf.Abs(Vector3.Dot(rx, ax)) + h.z * Mathf.Abs(Vector3.Dot(rz, ax));
                        float overlap = mine + its - Mathf.Abs(dist);
                        if (overlap <= 0f) { apart = true; break; }
                        if (overlap < best) { best = overlap; bestAxis = dist >= 0f ? ax : -ax; }
                    }
                    if (apart) continue;
                    push += bestAxis * best;
                }
            }
            push.y = 0f;
            return Vector3.ClampMagnitude(push, 0.5f);
        }

        bool HoldingLight()
        {
            var inv = Inventory.Instance;
            return inv != null && ((!inv.Held.IsEmpty && inv.Held.kind == ItemKind.Torch) ||
                                   (!inv.Worn(Inventory.Gear.LeftHand).IsEmpty && inv.Worn(Inventory.Gear.LeftHand).kind == ItemKind.Torch));
        }

        bool Fall(BlockWorld world, float dt)
        {
            Vector3 p = transform.position;
            var c = Vector3Int.FloorToInt(p + Vector3.up * 0.05f);
            float f = Feet(world, c);
            bool walking = doing == Doing.Scurrying || doing == Doing.Fleeing || ((doing == Doing.Stalking || doing == Doing.BackingOff) && pathAt < path.Count);
            if (walking) return false;   // (between blocks, on its way: Walk keeps it on the ground)
            if (!float.IsNaN(f) && f >= p.y - 0.06f)
            {
                // on its feet here (or a slab put down under it: up onto it)
                if (f > p.y) { p.y = f; transform.position = p; }
                fallSpeed = 0f; node = c;
                return false;
            }
            // buried - a block put down on it, or water come over it: up out of it, if there's
            // somewhere to stand just above; if not, it's gone (drowned, crushed)
            if (float.IsNaN(f) && (world.IsLiquid(c) || (world.IsSolid(c) && world.HeightOf(c) >= 1f)))
            {
                for (int dy = 1; dy <= 3; dy++)
                {
                    var n = c + Vector3Int.up * dy;
                    float nf = Feet(world, n);
                    if (!float.IsNaN(nf)) { p.y = nf; transform.position = p; node = n; fallSpeed = 0f; if (doing == Doing.Gnawing) doing = Doing.Pausing; return false; }
                }
                Destroy(gameObject);
                return true;
            }
            // the floor below: the first block down it could stand in
            float floor = float.NaN; Vector3Int land = c;
            if (!float.IsNaN(f)) floor = f;   // (the floor of the block it's in, below it)
            else for (int dy = 1; dy < 40; dy++)
            {
                var n = c + Vector3Int.down * dy;
                float nf = Feet(world, n);
                if (!float.IsNaN(nf) && nf <= p.y + 0.06f) { floor = nf; land = n; break; }
                if (world.IsLiquid(n)) break;
            }
            if (float.IsNaN(floor)) { if (p.y < world.WorldFloorY - 4) Destroy(gameObject); fallSpeed = Mathf.Min(fallSpeed + 20f * dt, 30f); p.y -= fallSpeed * dt; transform.position = p; return true; }
            fallSpeed = Mathf.Min(fallSpeed + 20f * dt, 30f);
            p.y = Mathf.Max(floor, p.y - fallSpeed * dt);
            transform.position = p;
            if (p.y <= floor + 0.001f) { node = land; fallSpeed = 0f; if (doing == Doing.Gnawing) doing = Doing.Pausing; }
            return true;
        }

        // the block it's actually in now (it may be part way into the next one), if it can stand there
        void SnapNode(BlockWorld world)
        {
            var c = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            if (!float.IsNaN(Feet(world, c))) node = c;
        }

        // what next, when it's stopped: food it can smell, or a dash somewhere near
        void Decide(BlockWorld world)
        {
            SnapNode(world);
            if (!frightened && FindCorpse(world)) return;
            Search(world, node, 7, 220);
            var options = new List<Vector3Int>();
            foreach (var kv in stepsTo) if (kv.Value >= 2) options.Add(kv.Key);
            if (options.Count == 0) { pauseUntil = Time.time + R(1f, 3f); return; }
            PathTo(options[rng.Next(options.Count)]);
            wantGnaw = false;
            doing = Doing.Scurrying;
        }

        // away from what frightened it: of everywhere it can get to, the furthest from it
        void PlanFlee(BlockWorld world)
        {
            nextFleePlan = Time.time + 0.5f;
            SnapNode(world);
            Search(world, node, 16, 900);
            Vector3Int best = node; float bestScore = float.MinValue;
            Vector3 t = threat;
            foreach (var kv in stepsTo)
            {
                Vector3 at = new Vector3(kv.Key.x + 0.5f, kv.Key.y, kv.Key.z + 0.5f);
                float score = Vector3.Distance(at, t) - kv.Value * 0.15f;
                if (score > bestScore) { bestScore = score; best = kv.Key; }
            }
            if (best == node) { doing = Doing.Pausing; pauseUntil = Time.time + 0.5f; return; }   // (cornered: it cowers)
            PathTo(best);
            wantGnaw = false;
            doing = Doing.Fleeing;
        }

        // ---- the corpses

        static BlockType corpseHalf, corpseFull;
        static void FindCorpseTypes(BlockWorld world)
        {
            if (corpseHalf == null) corpseHalf = world.TypeById("slime_corpse");
            if (corpseFull == null) corpseFull = world.TypeById("slime_corpse_full");
        }
        bool IsCorpse(BlockWorld world, Vector3Int c)
        {
            var t = world.GetBlockType(c);
            return t != null && (t == corpseHalf || t == corpseFull);
        }

        bool wantGnaw;
        readonly HashSet<Vector3Int> spots = new HashSet<Vector3Int>();
        readonly Dictionary<Vector3Int, Vector3Int> spotFor = new Dictionary<Vector3Int, Vector3Int>();
        float nextSmell;

        readonly Dictionary<Vector3Int, Rat> deadAt = new Dictionary<Vector3Int, Rat>();
        bool onDead;   // (eating a dead rat - gnawRat - not a slime's corpse)
        Rat gnawRat;

        // a slime's corpse (or a dead rat) it can smell, and somewhere to stand and eat it from that it can get to
        bool FindCorpse(BlockWorld world)
        {
            if (Time.time < nextSmell) return false;
            nextSmell = Time.time + 2f;
            FindCorpseTypes(world);
            spots.Clear(); spotFor.Clear(); deadAt.Clear();
            int r = smellRadius;
            // its own dead: where each lies, and the blocks beside it
            Vector3 me = transform.position;
            foreach (var dr in Corpses)
            {
                if (dr == null || dr.root == null || dr.eaten >= 1f) continue;
                Vector3 dp = dr.transform.position;
                if (Mathf.Abs(dp.x - me.x) > r || Mathf.Abs(dp.z - me.z) > r || Mathf.Abs(dp.y - me.y) > 3.5f) continue;
                var dc = Vector3Int.FloorToInt(dp + Vector3.up * 0.05f);
                if (deadAt.ContainsKey(dc)) continue;
                deadAt[dc] = dr;
                AddSpot(world, dc, dc);
                foreach (var dir in Dirs) AddSpot(world, dc + dir, dc);
            }
            if (corpseHalf != null)
            for (int x = -r; x <= r; x++)
                for (int z = -r; z <= r; z++)
                    for (int y = -3; y <= 3; y++)
                    {
                        var c = node + new Vector3Int(x, y, z);
                        if (!IsCorpse(world, c)) continue;
                        // on top of it, or beside it
                        AddSpot(world, c, c);
                        AddSpot(world, c + Vector3Int.up, c);
                        foreach (var d in Dirs) { AddSpot(world, c + d, c); AddSpot(world, c + d + Vector3Int.up, c); }
                    }
            if (spots.Count == 0) return false;
            if (spots.Contains(node)) { Target(spotFor[node]); path.Clear(); StartGnaw(); return true; }
            Search(world, node, 30, 2500, spots);
            if (reached == null) return false;
            Target(spotFor[reached.Value]);
            PathTo(reached.Value);
            wantGnaw = true;
            doing = Doing.Scurrying;
            return true;
        }
        // what it's going to eat: the corpse in that block (a dead rat lying there, or slime corpse)
        void Target(Vector3Int c)
        {
            gnawing = c;
            onDead = deadAt.TryGetValue(c, out gnawRat) && gnawRat != null;
            if (!onDead) gnawRat = null;
        }

        void AddSpot(BlockWorld world, Vector3Int at, Vector3Int corpse)
        {
            if (spots.Contains(at) || float.IsNaN(Feet(world, at))) return;
            spots.Add(at); spotFor[at] = corpse;
        }

        void StartGnaw()
        {
            wantGnaw = false;
            doing = Doing.Gnawing;
            gnawStart = Time.time;
        }

        void Gnaw(BlockWorld world)
        {
            if (frightened) { doing = Doing.Pausing; pauseUntil = Time.time; return; }
            if (onDead)
            {
                // a dead rat: bit by bit (with others at it, the sooner), till it's gone
                if (gnawRat == null || gnawRat.eaten >= 1f || Vector3.Distance(gnawRat.transform.position, transform.position) > 1.8f)
                { onDead = false; gnawRat = null; doing = Doing.Pausing; pauseUntil = Time.time + R(0.5f, 1.5f); return; }
                if (Time.time >= nextGnawNoise) { nextGnawNoise = Time.time + 1.5f; Noise.Make(transform.position, 3f, this); }
                gnawRat.eaten += Mathf.Min(Time.deltaTime, 0.1f) / Mathf.Max(1f, eatCorpseFor);
                return;
            }
            if (!IsCorpse(world, gnawing)) { doing = Doing.Pausing; pauseUntil = Time.time + R(0.5f, 1.5f); return; }   // (gone: someone else ate it, or it was broken)
            if (Time.time >= nextGnawNoise) { nextGnawNoise = Time.time + 1.5f; Noise.Make(transform.position, 3f, this); }   // (a faint, wet gnawing)
            if (Time.time - gnawStart < gnawFor) return;
            // half a block of it eaten: a whole block down to a half, a half to nothing
            var t = world.GetBlockType(gnawing);
            ushort to = t == corpseFull && corpseHalf != null ? world.registry.IdOf(corpseHalf) : BlockRegistry.Air;
            world.SetBlock(gnawing, to);
            if (WorldNet.IsClient) WorldNet.RequestBlock?.Invoke(gnawing, to);
            gnawStart = Time.time;   // (and on with the rest of it, if there's more)
        }

        // ---- moving

        // along the path it's on; false once it's there (or the way's blocked)
        bool Walk(BlockWorld world, float dt, float speed)
        {
            if (pathAt >= path.Count) return false;
            var next = path[pathAt];
            if (float.IsNaN(Feet(world, next))) { path.Clear(); return false; }   // (the way's changed: blocked, or dug away)
            Vector3 p = transform.position, to = FootOf(world, next);
            Vector3 flat = new Vector3(to.x - p.x, 0f, to.z - p.z);
            float step = speed * dt;
            Vector3 face = flat.sqrMagnitude > 1e-6f ? flat : Vector3.zero;
            if (flat.magnitude <= step)
            {
                p.x = to.x; p.z = to.z; p.y = to.y;
                moved += flat.magnitude;
                node = next; pathAt++;
            }
            else
            {
                Vector3 m = flat.normalized * step;
                p.x += m.x; p.z += m.z;
                // (up or down to the next block's floor as it crosses into it, a little hop up a step)
                float k = 1f - flat.magnitude;   // (0 leaving the last block's middle .. 1 at the next one's)
                float fromY = FootOf(world, node).y;
                float rise = to.y - fromY;
                p.y = rise > 0f ? fromY + rise * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 1.6f)) : fromY + rise * Mathf.Clamp01((k - 0.4f) * 2.5f);
                moved += step;
            }
            transform.position = p;
            if (face != Vector3.zero) wantYaw = Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg;
            return pathAt < path.Count || flat.magnitude > step;
        }

        // ------------------------------------------------------------ how it looks

        Transform root, bodyPivot, headPivot;
        readonly Transform[] legs = new Transform[4];
        readonly Transform[] tail = new Transform[7];
        readonly List<MeshRenderer> furR = new List<MeshRenderer>();
        // its fur's own copy of the material, its sky and hurt flash set on it (no property block: the SRP Batcher draws its
        // boxes - and every rat's - together; 2026-10-26, see OwnMaterials)
        readonly OwnMaterials own = new OwnMaterials();
        MaterialPropertyBlock mpb;
        float wantYaw, yaw, gait, sniffT;
        float sit, sitUntil;   // (how far it's sat up, 0..1; and till when it stays so)
        Quaternion headBase = Quaternion.identity;   // (its head's pose before sitting up tilts it)
        static Material furMat, eyeMat;
        static readonly Dictionary<(Vector4, Vector3), Mesh> meshes = new Dictionary<(Vector4, Vector3), Mesh>();

        // regions of its skin (u0, v0, u1, v1)
        static readonly Vector4 Back = new Vector4(0f, 0f, 0.5f, 0.5f), Belly = new Vector4(0.5f, 0f, 1f, 0.5f),
                                Skin = new Vector4(0f, 0.5f, 0.5f, 1f), HeadFur = new Vector4(0.5f, 0.5f, 1f, 1f);

        static void MakeMaterials()
        {
            if (furMat != null) return;
            var skin = Resources.Load<Texture2D>("Creatures/Rat");
            var bumps = Resources.Load<Texture2D>("Creatures/Rat_Normal");
            // lit as the torches are: the sky's light, dying away under cover; the sun only where it can see the sky
            var lit = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            furMat = new Material(lit) { name = "Rat Fur" };
            if (skin != null) { furMat.SetTexture("_BaseMap", skin); furMat.mainTexture = skin; }
            if (bumps != null && furMat.HasProperty("_BumpMap")) furMat.SetTexture("_BumpMap", bumps);
            if (furMat.HasProperty("_Glow")) furMat.SetFloat("_Glow", 0f);              // (no fire of its own)
            if (furMat.HasProperty("_Smoothness")) furMat.SetFloat("_Smoothness", 0f);
            if (skin == null) furMat.color = new Color(0.3f, 0.27f, 0.24f);
            // its eyes: tiny, dull red, glinting even in the dark
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            eyeMat = new Material(unlit != null ? unlit : lit) { name = "Rat Eye", color = new Color(0.32f, 0.05f, 0.03f) };
        }

        // Its skin is laid on at one density everywhere - TexelsPerUnit texels to a unit of box (its own
        // units, before Scale): the back's 0.4 length is one whole 16-texel quarter of the skin, a face
        // half that size shows half a quarter. (Each face used to show a whole quarter, whatever its size:
        // squeezed onto the small faces, stretched along the long ones.) Which part of the quarter a face
        // shows is picked from its box's size and the face (Patch), so neighbouring faces differ. On the
        // bare pink skin the tail's rings run across the longer side of a face - across the tail.
        const float TexelsPerUnit = 40f;
        const int Quarter = 16, AtlasSize = 32;

        static readonly Vector3[] FaceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };

        // which texels of the quarter a face shows: a hash of its box's size (to the thousandth) and the face
        // (the same sums as the preview pages')
        static uint Patch(Vector3 size, int face)
        {
            unchecked
            {
                uint h = (uint)(Mathf.RoundToInt(size.x * 1000f) * 73856093) ^ (uint)(Mathf.RoundToInt(size.y * 1000f) * 19349663)
                       ^ (uint)(Mathf.RoundToInt(size.z * 1000f) * 83492791) ^ (uint)(face * 40503 + 1);
                h ^= h >> 13; h *= 0x5bd1e995u; h ^= h >> 15;
                return h;
            }
        }

        // a unit box (it's scaled to size), each face showing its own patch of one region of the skin, as many
        // texels as its size calls for; vertex colours black (the torch shader's fire glow and coals read them: none here)
        static Mesh BoxMesh(Vector4 uv, Vector3 size, bool rings)
        {
            var key = (uv, size);
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var verts = new Vector3[24]; var uvs = new Vector2[24]; var cols = new Color[24]; var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = FaceNormals[f];
                Vector3 v = f == 2 || f == 3 ? Vector3.forward : Vector3.up;   // (up the face; on the top and bottom, forward)
                Vector3 u = Vector3.Cross(n, v);                               // (across it, as you look at it)
                float su = Mathf.Abs(Vector3.Dot(u, size)), sv = Mathf.Abs(Vector3.Dot(v, size));
                bool turn = rings && su > sv;   // (rings across the long way)
                int pw = Mathf.Clamp(Mathf.RoundToInt((turn ? sv : su) * TexelsPerUnit), 1, Quarter);
                int ph = Mathf.Clamp(Mathf.RoundToInt((turn ? su : sv) * TexelsPerUnit), 1, Quarter);
                uint h = Patch(size, f);
                int ox = (int)(h % (uint)(Quarter - pw + 1)), oy = (int)((h >> 11) % (uint)(Quarter - ph + 1));
                float tu0 = uv.x + ox / (float)AtlasSize, tv0 = uv.y + oy / (float)AtlasSize;
                float tu1 = tu0 + pw / (float)AtlasSize, tv1 = tv0 + ph / (float)AtlasSize;
                for (int c = 0; c < 4; c++)
                {
                    float a = c >= 2 ? 1f : 0f, b = c == 1 || c == 2 ? 1f : 0f;   // (corners: 0,0  0,1  1,1  1,0)
                    int i = f * 4 + c;
                    verts[i] = n * 0.5f + u * (a - 0.5f) + v * (b - 0.5f);
                    uvs[i] = turn ? new Vector2(Mathf.Lerp(tu0, tu1, b), Mathf.Lerp(tv0, tv1, a))
                                  : new Vector2(Mathf.Lerp(tu0, tu1, a), Mathf.Lerp(tv0, tv1, b));
                    cols[i] = new Color(0f, 0f, 0f, 1f);
                }
                // (clockwise seen from outside, as Unity draws front faces)
                tris[f * 6] = f * 4; tris[f * 6 + 1] = f * 4 + 1; tris[f * 6 + 2] = f * 4 + 2;
                tris[f * 6 + 3] = f * 4; tris[f * 6 + 4] = f * 4 + 2; tris[f * 6 + 5] = f * 4 + 3;
            }
            m = new Mesh { name = "Rat Part" };
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            m.RecalculateTangents();
            meshes[key] = m;
            return m;
        }

        Transform Pivot(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        // a box hung from a pivot: centred at (centre), size (size), the pivot itself never scaled
        void Part(Transform pivot, string name, Vector3 centre, Vector3 size, Vector4 uv, bool eye = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(uv, size, uv == Skin);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = eye ? eyeMat : furMat;
            r.shadowCastingMode = eye ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            if (!eye) furR.Add(r); else eyeR.Add(r);
        }
        readonly List<MeshRenderer> eyeR = new List<MeshRenderer>();

        // Nose to tail about a block. Its feet at the root; +z is forward.
        void Build()
        {
            MakeMaterials();
            root = Pivot(transform, "Rat Body", Vector3.zero);
            root.localScale = Vector3.one * Scale;   // (everything below in the boxes' own sizes; drawn this much bigger)
            const float legH = 0.07f;
            bodyPivot = Pivot(root, "Body", new Vector3(0f, legH + 0.08f, 0f));
            Part(bodyPivot, "Back", new Vector3(0f, 0.01f, 0f), new Vector3(0.19f, 0.15f, 0.40f), Back);
            Part(bodyPivot, "Belly", new Vector3(0f, -0.05f, 0.01f), new Vector3(0.17f, 0.05f, 0.34f), Belly);
            Part(bodyPivot, "Haunch", new Vector3(0f, 0.02f, -0.15f), new Vector3(0.21f, 0.14f, 0.14f), Back);
            // head: on a pivot at the front of the body, so it can sniff and gnaw
            headPivot = Pivot(bodyPivot, "Head", new Vector3(0f, 0.02f, 0.19f));
            Part(headPivot, "Skull", new Vector3(0f, 0.01f, 0.07f), new Vector3(0.14f, 0.12f, 0.15f), HeadFur);
            Part(headPivot, "Snout", new Vector3(0f, -0.015f, 0.16f), new Vector3(0.08f, 0.07f, 0.07f), HeadFur);
            Part(headPivot, "Nose", new Vector3(0f, -0.005f, 0.2f), new Vector3(0.03f, 0.03f, 0.025f), Skin);
            Part(headPivot, "Ear L", new Vector3(-0.05f, 0.08f, 0.04f), new Vector3(0.055f, 0.06f, 0.018f), Skin);
            Part(headPivot, "Ear R", new Vector3(0.05f, 0.08f, 0.04f), new Vector3(0.055f, 0.06f, 0.018f), Skin);
            Part(headPivot, "Eye L", new Vector3(-0.071f, 0.025f, 0.1f), new Vector3(0.012f, 0.022f, 0.022f), Skin, true);
            Part(headPivot, "Eye R", new Vector3(0.071f, 0.025f, 0.1f), new Vector3(0.012f, 0.022f, 0.022f), Skin, true);
            // legs: each from a hip at the body's underside, swinging
            Vector3[] hips = { new Vector3(-0.07f, -0.07f, 0.12f), new Vector3(0.07f, -0.07f, 0.12f), new Vector3(-0.075f, -0.07f, -0.13f), new Vector3(0.075f, -0.07f, -0.13f) };
            for (int i = 0; i < 4; i++)
            {
                legs[i] = Pivot(bodyPivot, "Leg " + i, hips[i]);
                Part(legs[i], "Leg", new Vector3(0f, -0.035f, 0f), new Vector3(0.04f, 0.08f, 0.045f), Belly);
                Part(legs[i], "Foot", new Vector3(0f, -0.075f, 0.015f), new Vector3(0.045f, 0.015f, 0.06f), Skin);
            }
            // the tail: seven lengths, each hung from the end of the last, thinning; it droops to the
            // ground and trails along it
            Transform at = Pivot(bodyPivot, "Tail", new Vector3(0f, -0.01f, -0.21f));
            for (int i = 0; i < tail.Length; i++)
            {
                float th = Mathf.Lerp(0.035f, 0.012f, i / (float)(tail.Length - 1));
                tail[i] = at;
                Part(at, "Tail " + i, new Vector3(0f, 0f, -0.05f), new Vector3(th, th, 0.1f), Skin);
                at = Pivot(at, "Tail " + (i + 1), new Vector3(0f, 0f, -0.1f));
            }
            mpb = new MaterialPropertyBlock();
            own.Take(furR);
            own.Sky(skyAt);
            yaw = wantYaw = transform.eulerAngles.y;
            transform.rotation = Quaternion.identity;
            if (dead)
            {
                foreach (var e in eyeR) if (e != null) e.sharedMaterial = DeadEyes();
                AnimateDead();
            }
        }

        // Dead: a jerk as the blow lands, then over onto its side (0.35 s), legs out stiff, the
        // tail lying curled on the ground; its legs twitch a moment, and then it's still. As the
        // rats eat it, it shrinks away.
        //
        // Rolled onto its side about the line nose to tail, its body would sink into the floor and
        // swing off to the side: so it's lifted (0.105 - its haunch's half width) and moved back
        // over where it stood.
        void AnimateDead()
        {
            float since = Time.time - diedAt;
            float k = Mathf.Clamp01((since - 0.12f) / 0.35f);
            k = k * k * (3f - 2f * k);
            float roll = side * 90f * k;
            float jerk = since < 0.12f ? Mathf.Sin(since / 0.12f * Mathf.PI) : 0f;   // (the blow: a jolt up)
            var turn = Quaternion.Euler(0f, yaw, 0f);
            root.localRotation = turn * Quaternion.Euler(0f, 0f, roll);
            float shrink = 1f - 0.5f * Mathf.Clamp01(eaten);
            root.localScale = Vector3.one * (Scale * shrink);
            root.localPosition = turn * new Vector3(side * 0.15f * k, 0.105f * k + 0.05f * jerk, 0f) * (Scale * shrink);
            bodyPivot.localPosition = new Vector3(0f, 0.15f, 0f);
            bodyPivot.localRotation = Quaternion.identity;
            bodyPivot.localScale = Vector3.one;
            // legs: stiff, splayed a little; twitching for a couple of seconds after
            float twitch = since < 2.5f ? (1f - since / 2.5f) * k : 0f;
            for (int i = 0; i < 4; i++)
            {
                float splay = i < 2 ? -22f : 18f;
                float tw = twitch * Mathf.Sin(since * (17f + i * 3.3f) + i * 1.9f) * 14f * (Mathf.Sin(since * 2.3f + i) > 0.2f ? 1f : 0.15f);
                legs[i].localRotation = Quaternion.Euler(Mathf.Lerp(0f, splay, k) + tw, 0f, 0f);
            }
            // head: lolling, chin in, down toward the ground
            headPivot.localRotation = Quaternion.Euler(18f * k, -side * 12f * k, 0f);   // (rolled over, its own -x is down: side +1 to its left)
            // tail: down to the ground off its rump, then lying curled along it
            for (int i = 0; i < tail.Length; i++)
            {
                Quaternion rest = i == 0 ? Quaternion.Euler(0f, side * 60f, 0f)
                                : i == 1 ? Quaternion.Euler(10f, -side * 60f, 0f)
                                : Quaternion.Euler(14f, 0f, 0f);
                tail[i].localRotation = Quaternion.Slerp(tail[i].localRotation, rest, k);
            }
        }

        // struck: the fur flashes dark red and fades over a second (HurtFlash; 2026-10-24) - on its own material (OwnMaterials),
        // back to its usual colour once faded
        float hurtAt = -10f, flashShown;
        void UpdateHurtFlash()
        {
            if (mpb == null) return;
            float f = HurtFlash.Amount(hurtAt);
            if (f <= 0f && flashShown <= 0f) return;
            flashShown = f;
            own.Tint(f, HurtFlash.Tint);
        }

        // the sky it sees (it darkens under cover, as the blocks do)
        void Look(BlockWorld world)
        {
            if (Time.time < nextSky) return;
            nextSky = Time.time + 0.3f;
            Vector3 c = transform.position + Vector3.up * 0.2f;
            skyAt = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            own.Sky(skyAt);
        }

        void Animate(float dt)
        {
            float t = Time.time;
            // sat up, or not (and how far, eased)
            bool wantSit = doing == Doing.Pausing && Time.time < sitUntil && !frightened;
            sit = Mathf.MoveTowards(sit, wantSit ? 1f : 0f, dt * (wantSit ? 3.5f : doing == Doing.Pausing ? 4f : 12f));
            float se = sit * sit * (3f - 2f * sit);
            // turning to face the way it's going (or the corpse it's eating)
            if (doing == Doing.Gnawing)
            {
                Vector3 to = new Vector3(gnawing.x + 0.5f - transform.position.x, 0f, gnawing.z + 0.5f - transform.position.z);
                if (to.sqrMagnitude > 0.01f) wantYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            }
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 720f * dt);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // its legs: a quick scurry, faster the faster it goes
            float speed = dt > 0f ? moved / dt : 0f;
            gait += moved * 9f;
            float swing = Mathf.Clamp01(speed / 2f) * 38f;
            for (int i = 0; i < 4; i++)
            {
                float ph = (i == 0 || i == 3) ? 0f : Mathf.PI;   // (diagonal pairs together)
                legs[i].localRotation = Quaternion.Euler(Mathf.Sin(gait + ph) * swing, 0f, 0f);
            }
            float bob = Mathf.Abs(Mathf.Sin(gait)) * 0.014f * Mathf.Clamp01(speed / 2f);
            bodyPivot.localPosition = new Vector3(0f, 0.15f + bob, 0f);
            bodyPivot.localRotation = Quaternion.Euler(speed > 3f ? -4f : 0f, 0f, 0f);

            // its head: twitching about, sniffing, when still; down and nodding when it gnaws
            if (doing == Doing.Gnawing)
                headPivot.localRotation = Quaternion.Euler(26f + Mathf.Sin(t * 19f) * 7f, Mathf.Sin(t * 3.1f) * 6f, 0f);
            else if (speed < 0.2f)
            {
                if (t >= nextSniff) { nextSniff = t + R(0.15f, 0.7f); sniffT = R(-25f, 25f); }
                var want = Quaternion.Euler(-6f + Mathf.Sin(t * 23f) * 2.5f, sniffT, 0f);   // (nose up a little, quivering)
                headPivot.localRotation = Quaternion.Slerp(headBase, want, 1f - Mathf.Exp(-14f * dt));
            }
            else headPivot.localRotation = Quaternion.Slerp(headBase, Quaternion.Euler(4f, 0f, 0f), 1f - Mathf.Exp(-10f * dt));
            headBase = headPivot.localRotation;

            // its tail: down to the ground off its rump, then trailing along it, swishing
            float sway = 9f + Mathf.Clamp01(speed / 3f) * 10f;
            for (int i = 0; i < tail.Length; i++)
            {
                float droop = i == 0 ? -32f : i == 1 ? 12f : i == 2 ? 10f : i == 3 ? 7f : 0f;   // (negative: down, as it points back)
                // (sat up, its rump's on the ground: the tail lies flat along it)
                droop = i == 0 ? Mathf.Lerp(droop, 62f * se, se) : Mathf.Lerp(droop, 0f, se);
                tail[i].localRotation = Quaternion.Euler(droop, Mathf.Sin(t * 3.2f - i * 0.8f) * sway / (1f + i * 0.15f), 0f);
            }

            if (se > 0.0001f) SitUp(se, t);

            // creeping in: low to the ground, head out and still, ears back
            float wantLow = doing == Doing.Stalking || doing == Doing.Lunging ? 1f : 0f;
            low = Mathf.MoveTowards(low, wantLow, dt * 5f);
            if (low > 0.001f)
            {
                var bp = bodyPivot.localPosition; bp.y -= 0.035f * low; bodyPivot.localPosition = bp;
                headPivot.localRotation = Quaternion.Slerp(headPivot.localRotation, Quaternion.Euler(6f, 0f, 0f), low * 0.85f);
            }
            // the lunge: the whole of it thrown forward and back, head up then snapping down
            root.localPosition = Vector3.zero;
            // struck: a flinch - jolted back and squashed a moment
            float since = Time.time - flinchAt;
            if (since < 0.25f)
            {
                float j = Mathf.Sin(since / 0.25f * Mathf.PI);
                root.localPosition = root.localRotation * Vector3.back * (0.12f * j * Scale);
                bodyPivot.localScale = new Vector3(1f + 0.12f * j, 1f - 0.18f * j, 1f);
            }
            else bodyPivot.localScale = Vector3.one;
            if (doing == Doing.Lunging)
            {
                float leapT = Time.time - lungeStart;
                if (leapT < LungeWindup)
                {
                    // gathering itself: lower still, rump up a little, head down
                    float w = Mathf.Sin(leapT / LungeWindup * Mathf.PI * 0.5f);
                    var bp = bodyPivot.localPosition; bp.y -= 0.03f * w; bodyPivot.localPosition = bp;
                    bodyPivot.localRotation = bodyPivot.localRotation * Quaternion.Euler(6f * w, 0f, 0f);
                    headPivot.localRotation = Quaternion.Euler(10f * w, 0f, 0f);
                }
                else
                {
                    // in the air: up and in at you and down again; nose up as it rises, down as it falls; forelegs
                    // reaching, hind legs kicked out behind; head up, then snapping down at the top (the bite)
                    float a = Mathf.Clamp01((leapT - LungeWindup) / LungeAir);
                    float arc = Mathf.Sin(a * Mathf.PI);
                    root.localPosition = root.localRotation * Vector3.forward * (lungeReach * arc) + Vector3.up * (lungeRise * arc);
                    float steep = lungeRise > 0.01f ? Mathf.Atan2(lungeRise, Mathf.Max(0.2f, lungeReach)) * Mathf.Rad2Deg : 10f;
                    bodyPivot.localRotation = bodyPivot.localRotation * Quaternion.Euler(-Mathf.Min(steep, 50f) * Mathf.Cos(a * Mathf.PI) * Mathf.Sqrt(arc), 0f, 0f);
                    float reach = Mathf.Clamp01(arc * 3f);
                    legs[0].localRotation = legs[1].localRotation = Quaternion.Euler(-60f * reach, 0f, 0f);
                    legs[2].localRotation = legs[3].localRotation = Quaternion.Euler(50f * reach, 0f, 0f);
                    headPivot.localRotation = Quaternion.Euler(a < 0.5f ? -25f * (a / 0.5f) : -25f + 45f * Mathf.Clamp01((a - 0.5f) / 0.2f), 0f, 0f);
                }
            }
        }
        float low;   // (how far it's crouched, creeping in: 0..1)

        // Sat up on its haunches: its body reared back about its hind hips (they stay where they
        // were, its hind feet on the ground), its front paws tucked up at its chest, its head held
        // level, still sniffing (its tail lies flat behind: see the tail, above). It eases up and
        // down; anything that sets it moving drops it at once. se: how far up, eased, 0..1.
        void SitUp(float se, float t)
        {
            float a = -62f * se;                                  // (the body's tilt: nose up)
            var tilt = Quaternion.Euler(a, 0f, 0f);
            var hip = new Vector3(0f, -0.07f, -0.13f);            // (about its hind hips)
            bodyPivot.localPosition = new Vector3(0f, 0.15f, 0f) + hip - tilt * hip;
            bodyPivot.localRotation = tilt;
            // hind legs straight down still; front paws held up at its chest, fidgeting
            for (int i = 2; i < 4; i++) legs[i].localRotation = Quaternion.Euler(-a, 0f, 0f);
            float paws = (-8f - Mathf.Sin(t * 5.3f) * 4f) * se;
            legs[0].localRotation = Quaternion.Euler(paws, 0f, 0f);
            legs[1].localRotation = Quaternion.Euler(paws + Mathf.Sin(t * 4.1f + 1f) * 3f * se, 0f, 0f);
            // head: brought level again (and a little up), the sniffing going on as it was
            headPivot.localRotation = Quaternion.Euler(47f * se, 0f, 0f) * headBase;
        }
    }
}
