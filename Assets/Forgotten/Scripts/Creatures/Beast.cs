using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>The beasts (Beast), in ItemStack.uses order: what a spawn is of.</summary>
    public enum Species : byte { Cow = 0, Sheep = 1, Pig = 2, Chicken = 3, Bear = 4, Quail = 5, Spider = 6 }

    /// <summary>
    /// The beasts - the ordinary animals, as against the monsters (2026-10-31, user: "Lets just count things as Beast and monsters";
    /// the class was FarmAnimal till then): the cows, sheep, pigs and chickens of the open land, and the bear of the caves.
    ///
    /// The farm animals (2026-10-28, user: "lets make the basics cow sheep pig chiken to lul in a sense of normalcy"; they
    /// replace the Eyeless Grazer, and chose: behave like the grazer; cows give hide, sheep wool, chickens feathers and eggs,
    /// pigs just meat). Ordinary animals of the open land, built of boxes like the rat - so the strange things stand out.
    ///
    /// They behave as the grazer did (wary): graze and wander; you near: they stop and watch you; nearer: they walk off; too
    /// near standing, rushed, struck, a loud noise, or one of the herd bolting: they run. Crouch to creep up close enough to
    /// strike. Killed, each falls on its side, and butchered with a flint knife leaves its meat (Beast Meat, in crude cuts),
    /// bones and fat and what else it gives; a chicken also lays an egg now and then. The bear (2026-10-31) is territorial
    /// instead: ThinkBear. Each one's spec (Specs) holds its numbers; Build its model.
    /// True to size beside the player and skinned as he is (2026-10-28 21:08): its model (BeastModels, made by Claude's fit/gen.py)
    /// is boxes on pivots, each box with its own unfolded faces on its skin at the player's 60 px a block - Resources/Creatures/
    /// Cow.png, Sheep.png, Pig.png, Chicken.png, Bear.png (+ _Normal), painted in his dull palette for where each pixel is on the body.
    /// </summary>
    public class Beast : MonoBehaviour
    {
        public Species species;

        // ------------------------------------------------------------------ each species' numbers

        sealed class Spec
        {
            public string name, kind, skin;
            public float walk, wary, run, notice, keepAway, keepAwayCrouched, closeBolt, health;
            public Vector2 fleeFor;
            public Vector2Int meat, extra; public ItemKind extraKind;   // (what it leaves when killed besides its meat; Empty: nothing)
            public float bodyUp => BeastModels.All[(int)sp].bodyUp;       // (its body pivot's height - from its model)
            public float lift => BeastModels.All[(int)sp].lift;           // (half its width: lying on its side)
            public Species sp;
            public Vector3 solidHalf; public float solidUp;             // (its body's box, turned with it: you're pushed out of it)
            public float squareHalf, squareHeight;                      // (as a square body, for Bodies' easing apart)
            public float radius, reach;                                 // (round its middle, and how far its chest is ahead: for its way)
            public bool tall;                                           // (needs two blocks of room or more; else one)
            public int room;                                            // (how many blocks of room it needs - 3 for the bear, twice as big)
            public float hurtPitch, flinch;
            // poses: the neck's angle from upright (forward +) and the head's pitch in the world (down +)
            public Vector2 graze, watch, walkPose, fleePose;
            public float strideWalk, strideRun, swingWalk, swingRun, kneeWalk, kneeRun;   // (gait: cycles a block, hip swing, knee bend)
            public bool biped;
            public float peckTilt;   // (pecking, it tips forward over its feet this far - a chicken)
            public float turnRadius;   // (turning on the spot: how far round its feet go for a turn - about half its length)
            // the bear's (2026-10-31): it doesn't run from you - it holds its ground (keepAway its territory; closeBolt: nearer, it
            // charges at once), and swipes from swipeReach (feet to yours) for swipeDamage
            public bool territorial;
            public float swipeReach, swipeDamage;
            public float nose;   // (how far ahead of its feet its front reaches, low enough to meet a block, walking or running: where it looks for a step to jump - 2026-11-04)
            public bool plantigrade;   // (flat-footed on long paws, as a bear: its forefeet too swing forward from the knee as they step, so
                                       // its toes don't dip into the ground)
            // the spider's (2026-11-07): it hunts you - creeping at stalk, lunging at lunge from lungeAt, biting from biteReach for
            // biteDamage. Its eight legs are its own (SpiderLegs); it walks up a step of one without a hop
            public bool spider;
            public float stalk, lunge, lungeAt, biteReach, biteDamage;
        }

        static readonly Spec[] Specs =
        {
            new Spec   // a cow: big, brown and white, slow; beef and hide
            {
                name = "Cow", kind = "cow", skin = "Creatures/Cow", sp = Species.Cow, nose = 1.48f,
                walk = 0.8f, wary = 1.4f, run = 4.6f, notice = 12f, keepAway = 4f, keepAwayCrouched = 1.6f, closeBolt = 2f, health = 10f, fleeFor = new Vector2(4f, 7f),
                meat = new Vector2Int(1, 3), extraKind = ItemKind.Hide, extra = new Vector2Int(0, 2),
                solidHalf = new Vector3(0.35f, 0.76f, 0.81f), solidUp = 0.76f, squareHalf = 0.54f, squareHeight = 1.76f,   // (1.74 to the top of its head since its neck was shortened - 2026-11-03; 2 blocks from 2026-10-28 21:46)
                radius = 0.37f, reach = 1.08f, tall = true, hurtPitch = 0.5f, flinch = 1f,
                graze = new Vector2(158f, 100f), watch = new Vector2(25f, 4f), walkPose = new Vector2(55f, 18f), fleePose = new Vector2(70f, 8f),   // (neck further down to graze: it's shorter - 2026-11-03)
                strideWalk = 0.96f, strideRun = 0.22f, swingWalk = 20f, swingRun = 32f, kneeWalk = 35f, kneeRun = 55f, turnRadius = 0.95f,
            },
            new Spec   // a sheep: woolly, cream; mutton and wool
            {
                name = "Sheep", kind = "sheep", skin = "Creatures/Sheep", sp = Species.Sheep, nose = 1.02f,
                walk = 0.8f, wary = 1.5f, run = 4.8f, notice = 12f, keepAway = 4.5f, keepAwayCrouched = 1.6f, closeBolt = 2.1f, health = 8f, fleeFor = new Vector2(4f, 7f),
                meat = new Vector2Int(1, 2), extraKind = ItemKind.Wool, extra = new Vector2Int(1, 2),
                solidHalf = new Vector3(0.32f, 0.46f, 0.48f), solidUp = 0.46f, squareHalf = 0.4f, squareHeight = 1.15f,   // (bigger with the cow - 2026-10-30)
                radius = 0.32f, reach = 0.67f, tall = true, hurtPitch = 1f, flinch = 0.7f,
                graze = new Vector2(130f, 100f), watch = new Vector2(25f, 4f), walkPose = new Vector2(55f, 18f), fleePose = new Vector2(70f, 8f),
                strideWalk = 1.93f, strideRun = 0.43f, swingWalk = 22f, swingRun = 34f, kneeWalk = 40f, kneeRun = 60f, turnRadius = 0.61f,
            },
            new Spec   // a pig: pink, low, rooting; pork
            {
                name = "Pig", kind = "pig", skin = "Creatures/Pig", sp = Species.Pig, nose = 1.03f,   // (its head out on its shoulder bump - 2026-11-05)
                walk = 0.7f, wary = 1.3f, run = 4.4f, notice = 10f, keepAway = 3.5f, keepAwayCrouched = 1.4f, closeBolt = 1.8f, health = 10f, fleeFor = new Vector2(4f, 7f),
                meat = new Vector2Int(1, 3), extraKind = ItemKind.Empty, extra = new Vector2Int(0, 0),
                solidHalf = new Vector3(0.31f, 0.44f, 0.62f), solidUp = 0.44f, squareHalf = 0.43f, squareHeight = 0.89f,   // (bigger with the cow - 2026-10-30)
                radius = 0.31f, reach = 0.81f, tall = false, hurtPitch = 0.8f, flinch = 0.7f,
                graze = new Vector2(36f, 72f), watch = new Vector2(0f, 0f), walkPose = new Vector2(15f, 12f), fleePose = new Vector2(10f, 5f),   // (graze 36: its head lower since 2026-11-05)
                strideWalk = 2f, strideRun = 0.45f, swingWalk = 25f, swingRun = 38f, kneeWalk = 30f, kneeRun = 50f, turnRadius = 0.67f,
            },
            new Spec   // a chicken: small, white, quick; chicken and feathers, and eggs it lays
            {
                name = "Chicken", kind = "chicken", skin = "Creatures/Chicken", sp = Species.Chicken, nose = 0.29f,
                walk = 0.7f, wary = 1.4f, run = 3.6f, notice = 8f, keepAway = 2.5f, keepAwayCrouched = 1f, closeBolt = 1.4f, health = 4f, fleeFor = new Vector2(3f, 6f),
                meat = new Vector2Int(1, 1), extraKind = ItemKind.Feather, extra = new Vector2Int(0, 2),
                solidHalf = new Vector3(0.11f, 0.19f, 0.17f), solidUp = 0.19f, squareHalf = 0.14f, squareHeight = 0.57f,   // (bigger, and rebuilt - 2026-10-30)
                radius = 0.1f, reach = 0.27f, tall = false, hurtPitch = 1.8f, flinch = 0.25f,
                graze = new Vector2(70f, 85f), watch = new Vector2(0f, 0f), walkPose = new Vector2(10f, 5f), fleePose = new Vector2(25f, 0f),
                strideWalk = 3.8f, strideRun = 1.1f, swingWalk = 30f, swingRun = 45f, kneeWalk = 40f, kneeRun = 55f, biped = true, peckTilt = 55f, turnRadius = 0.27f,
            },
            new Spec   // a bear (2026-10-31, user: "Lets make a bear"): an ordinary brown bear, heavy and low; it dens in the caves and
            {          // comes out by night (CreatureKeeper). Territorial: it ignores you at a distance; come too close or hit it and it
                       // warns you, charges, swipes - then backs off once you're driven away. Meat, fat, bones, its hide, claws and teeth.
                name = "Bear", kind = "bear", skin = "Creatures/Bear", sp = Species.Bear, nose = 2.8f,   // (twice as big - 2026-11-05, user: "lets make the bear twice as big")
                walk = 0.9f, wary = 1.4f, run = 4.4f, notice = 14f, keepAway = 7f, keepAwayCrouched = 4.5f, closeBolt = 3f, health = 24f, fleeFor = new Vector2(5f, 8f),
                meat = new Vector2Int(2, 4), extraKind = ItemKind.BearHide, extra = new Vector2Int(1, 1),
                solidHalf = new Vector3(0.78f, 1.3f, 1.5f), solidUp = 1.3f, squareHalf = 1.2f, squareHeight = 2.6f,   // (its back ~2.6 over its hump; ~4.1 long)
                radius = 0.78f, reach = 2.0f, tall = true, room = 3, hurtPitch = 0.35f, flinch = 0.35f,
                graze = new Vector2(150f, 85f), watch = new Vector2(75f, 5f), walkPose = new Vector2(95f, 20f), fleePose = new Vector2(90f, 8f),
                strideWalk = 0.6f, strideRun = 0.15f, swingWalk = 13f, swingRun = 26f, kneeWalk = 30f, kneeRun = 50f, turnRadius = 1.7f,
                territorial = true, swipeReach = 3.1f, swipeDamage = 4f, plantigrade = true,
            },
            new Spec   // a quail (2026-11-06, user: "Ok lets make a Quails"; chose: like the chickens but smaller, a plain brown Coturnix): small,
            {          // round and streaky; it pecks about in coveys on the open land and scuttles off from you. A small cut, feathers, a bone
                name = "Quail", kind = "quail", skin = "Creatures/Quail", sp = Species.Quail, nose = 0.34f,   // (as big as the chicken - 2026-11-06, user: "Lets make quails bigger same size as chikins")
                walk = 0.7f, wary = 1.3f, run = 3.4f, notice = 8f, keepAway = 2.5f, keepAwayCrouched = 1f, closeBolt = 1.4f, health = 2f, fleeFor = new Vector2(3f, 6f),
                meat = new Vector2Int(1, 1), extraKind = ItemKind.Feather, extra = new Vector2Int(1, 2),
                solidHalf = new Vector3(0.15f, 0.18f, 0.2f), solidUp = 0.18f, squareHalf = 0.18f, squareHeight = 0.57f,   // (the chicken's height; ~0.6 long - half that till 2026-11-06 21:31)
                radius = 0.14f, reach = 0.26f, tall = false, hurtPitch = 2.1f, flinch = 0.25f,
                graze = new Vector2(70f, 85f), watch = new Vector2(0f, 0f), walkPose = new Vector2(10f, 5f), fleePose = new Vector2(20f, 0f),
                strideWalk = 6f, strideRun = 1.25f, swingWalk = 30f, swingRun = 45f, kneeWalk = 40f, kneeRun = 55f, biped = true, peckTilt = 35f, turnRadius = 0.27f,
            },
            new Spec   // the spider (2026-11-07, user: "Lets make a spider with the stance of a mosqito 4 by 4 blocks in size"; chose: a stalker that
            {          // hunts you, deep caves only, spider parts when butchered): a wolf spider's body held high on eight long legs, ~4 across
                name = "Spider", kind = "spider", skin = "Creatures/Spider", sp = Species.Spider, nose = 1.2f,   // (2 x 2 since 2026-11-07 17:18 - half its size)
                walk = 1.1f, wary = 2.6f, run = 4.5f, notice = 22f, keepAway = 0f, keepAwayCrouched = 0f, closeBolt = 0f, health = 30f, fleeFor = new Vector2(3f, 5f),
                meat = new Vector2Int(2, 3), extraKind = ItemKind.Empty, extra = new Vector2Int(0, 0),
                solidHalf = new Vector3(0.27f, 0.29f, 0.63f), solidUp = 0.96f,   // (fitted round its carapace and drooping abdomen - 21:15; (0.33, 0.21, 0.65) at 1.02 before)
                 squareHalf = 0.65f, squareHeight = 1.75f,   // (taller, its abdomen smaller - 17:30)   // (its body only - its legs step over what's under them; half as big again since "Lets make the body bigger")
                radius = 0.375f, reach = 0.75f, tall = false, room = 2, hurtPitch = 0.7f, flinch = 0.15f,   // (room 2 since 2026-11-09 19:27, "lets have them aboide 1 tall holes": it walks a 2 x 2 tunnel, never into a 1-high one; it squeezed through 1 x 2s and crawlways before)
                graze = Vector2.zero, watch = Vector2.zero, walkPose = Vector2.zero, fleePose = Vector2.zero,
                strideWalk = 1f, strideRun = 1f, swingWalk = 0f, swingRun = 0f, kneeWalk = 0f, kneeRun = 0f, turnRadius = 0f,
                spider = true, stalk = 0.7f, lunge = 7.5f, lungeAt = 6f, biteReach = 1.45f, biteDamage = 5f,
            },
        };
        Spec S => Specs[(int)species];
        static Spec SpecOf(Species s) => Specs[Mathf.Clamp((int)s, 0, Specs.Length - 1)];

        /// <summary>Its kind with CreatureKeeper ("cow", "sheep", "pig", "chicken", "bear", "quail").</summary>
        public static string KindOf(Species s) => SpecOf(s).kind;
        /// <summary>Its name ("Cow"...).</summary>
        public static string NameOf(Species s) => SpecOf(s).name;
        /// <summary>How many blocks of room it needs over its feet (1, 2 - or the bear 3).</summary>
        public static int Room(Species s) => Mathf.Max(SpecOf(s).tall ? 2 : 1, SpecOf(s).room);
        int RoomNeeded => roomNow > 0 ? roomNow : Room(species);
        int roomNow;   // (for the moment, this much room instead - the spider wandering: see SpiderWander)
        // anything solid in the blocks from - to over c?
        static bool Blocked(BlockWorld world, Vector3Int c, int from, int to)
        {
            for (int k = from; k <= to; k++) if (world.IsSolid(c + Vector3Int.up * k)) return true;
            return false;
        }

        [Tooltip("Seconds between a chicken's eggs, least and most.")]
        public Vector2 eggEvery = new Vector2(300f, 600f);
        [Tooltip("Seconds a dead one lies before it sinks away.")]
        public float lieFor = 180f;   // (3 minutes since 2026-10-29, so there's time to butcher it; 25 s before)
        [Tooltip("Coming at it faster than this (blocks a second - faster than you walk: a leap, a fall) within rushRadius, it bolts.")]
        public float rushSpeed = 3.3f, rushRadius = 8f;
        [Tooltip("Others of its herd (its own kind) this near one that bolts bolt too.")]
        public float alarmRadius = 12f;

        /// <summary>Every living farm animal.</summary>
        public static readonly List<Beast> All = new List<Beast>();
        /// <summary>Every dead one still lying about.</summary>
        public static readonly List<Beast> Dead = new List<Beast>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Dead.Clear(); Forgotten.Player.MadeCache.Clear(mats); Forgotten.Player.MadeCache.Clear(eyeMats); Forgotten.Player.MadeCache.Clear(meshes); silkMat = null; }   // (destroyed, not just let go: the editor keeps them otherwise)

        /// <summary>One of these with its feet at feet, facing yaw.</summary>
        public static Beast Spawn(Species s, Vector3 feet, float yaw)
        {
            var go = new GameObject(SpecOf(s).name);
            go.SetActive(false);   // (its species set before it's on the lists)
            go.transform.position = feet;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var a = go.AddComponent<Beast>();
            a.species = s;
            a.yaw = a.wantYaw = yaw;
            go.SetActive(true);
            return a;
        }

        // ---- its body, kept (2026-10-30): a dead one not yet butchered, put away when its chunk unloads and kept with the
        // world, as a dead rat is - as "farm_corpse:<species>:<side>:<seconds it's lain>" (CreatureKeeper)
        public const string CorpsePrefix = "farm_corpse:";
        /// <summary>Its kept kind while it lies dead (null if it isn't).</summary>
        public string CorpseKind => dead && !dropped && Time.time - diedAt < lieFor ? CorpsePrefix + (int)species + ":" + (side < 0f ? -1 : 1) + ":" + Mathf.FloorToInt(Time.time - diedAt)
            + (species == Species.Sheep ? ":" + WoolStage : "") : null;   // (a sheep's wool after that - 2026-11-05)
        /// <summary>A dead body kept as CorpseKind made again, lying as it was. False if the kind isn't one.</summary>
        public static bool SpawnCorpse(string kind, Vector3 feet, float yaw)
        {
            if (kind == null || !kind.StartsWith(CorpsePrefix)) return false;
            var p = kind.Substring(CorpsePrefix.Length).Split(':');
            if (p.Length < 3 || !int.TryParse(p[0], out int sp) || sp < 0 || sp > (int)Species.Quail
                || !int.TryParse(p[1], out int sd) || !int.TryParse(p[2], out int lain)) return true;   // (one of ours, but spoilt: dropped)
            var go = new GameObject(SpecOf((Species)sp).name + " (dead)");
            go.SetActive(false);
            go.transform.position = feet;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var a = go.AddComponent<Beast>();
            a.species = (Species)sp;
            a.yaw = a.wantYaw = yaw;
            a.dead = true; a.health = 0f; a.side = sd < 0 ? -1f : 1f;
            a.diedAt = Time.time - Mathf.Max(0, lain);   // (onto the Dead list as it wakes: OnEnable)
            if (p.Length >= 4 && int.TryParse(p[3], out int wool)) a.deadWool = Mathf.Clamp(wool, 0, WoolFull);   // (a sheep's wool)
            go.SetActive(true);
            return true;
        }

        /// <summary>Could one stand with its feet here (solid ground under, room over it, no water)?</summary>
        public static bool StandAt(BlockWorld world, Species s, Vector3 foot, out Vector3 feet)
        {
            int room = Room(s);
            var c = Vector3Int.FloorToInt(foot + Vector3.up * 0.05f);
            for (int dy = 0; dy >= -1; dy--)
            {
                var n = c + Vector3Int.up * dy;
                if (Clear(world, n, room) && world.IsSolid(n + Vector3Int.down) && !world.IsLiquid(n + Vector3Int.down))
                {
                    var below = n + Vector3Int.down;
                    feet = new Vector3(n.x + 0.5f, below.y + world.HeightOf(below), n.z + 0.5f);
                    return true;
                }
            }
            feet = default; return false;
        }
        // air (or nothing solid) in this cell - and the one over it, for a tall one - and no liquid
        static bool Clear(BlockWorld world, Vector3Int c, int room)   // (room blocks up from c open: no solid, no water)
        {
            for (int k = 0; k < room; k++) if (world.IsSolid(c + Vector3Int.up * k) || world.IsLiquid(c + Vector3Int.up * k)) return false;
            return true;
        }

        /// <summary>How many of this species are alive (for CreatureKeeper).</summary>
        public static int Count(Species s) { int n = 0; foreach (var a in All) if (a != null && a.species == s) n++; return n; }
        /// <summary>The living of this species (for CreatureKeeper).</summary>
        public static IEnumerable<Transform> LivingOf(Species s)
        {
            for (int i = All.Count - 1; i >= 0; i--) if (All[i] != null && All[i].species == s) yield return All[i].transform;
        }

        public bool IsDead => dead;
        /// <summary>Which way it faces.</summary>
        public float Yaw => yaw;
        /// <summary>Its body as an upright square box (for Bodies): half across, and how tall.</summary>
        public float SquareHalf => S.squareHalf;
        public float SquareHeight => S.squareHeight;

        void OnEnable() { if (dead) { if (!Dead.Contains(this)) Dead.Add(this); } else if (!All.Contains(this)) All.Add(this); }
        void OnDisable()
        {
            All.Remove(this); Dead.Remove(this);
            // (killed and gone unbutchered - rotted away, or left behind: what it had goes with it, 2026-10-29)
        }
        void OnDestroy() => own.Dispose();

        PlayerController player;
        float health = -1f;
        void Start()
        {
            if (health < 0f) health = S.health;
            rng = new System.Random(UnityEngine.Random.Range(1, int.MaxValue));   // (GetInstanceID is obsolete in Unity 6.6 - a compile error)
            Build();
            doing = Doing.Grazing; until = Time.time + R(1f, 6f);
            lastYouDist = -1f;
            nextEgg = Time.time + R(eggEvery.x, eggEvery.y);
        }
        System.Random rng = new System.Random();   // (reseeded in Start; here so a noise heard before then can't find it missing)
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ------------------------------------------------------------------ what it does

        enum Doing { Grazing, Walking, Watching, Wary, Fleeing, Warning, Charging, Swiping, BackingOff, Resting, Sleeping, Stalking, Frozen, Lunging, Biting, Pouncing, Grabbing, Dangling, Stumbling, Guarding }   // (Stalking - Biting: the spider's - 2026-11-07)   // (Warning - BackingOff the bear's; Resting, Sleeping: lying down - 2026-11-05)
        Doing doing;
        float until;               // (how long it keeps doing it)
        float walkLeft;            // (walking: how far it still means to go)
        Vector3 threat;            // (fleeing: from what)
        float lastYouDist, closing, nextGlance, nextEgg;
        bool dead;
        float diedAt, hurtAt = -10f, flinchAt = -10f, side = 1f, nextSky, sky = 1f, flashShown, vy;
        bool dropped, airborne;
        float moved;   // (how far it went this frame - for its legs)

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering || root == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            if (player == null) player = Bodies.FindPlayer();
            moved = 0f;

            // into lava (or lava come to it): gone
            var here = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            if (world.IsLiquid(here) && world.GlowsId(world.GetBlockId(here))) { Destroy(gameObject); return; }

            UpdateSky(world);
            UpdateHurtFlash();
            UpdateWool();
            if (dead)
            {
                Settle(world, dt);
                if (S.spider)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, yaw, 0f), 1f - Mathf.Exp(-ClimbTurnEase * dt));
                    spSnap *= Mathf.Exp(-ClimbSnapEase * dt); root.localPosition = Quaternion.Inverse(transform.rotation) * spSnap;   // (fallen off a wall)
                    SpiderDead(dt);
                }
                else AnimateDead();
                return;
            }

            if (S.spider && !spReattached) { spReattached = true; Reattach(world); }   // (back from a save: onto the wall or ceiling it was on)
            if (winding) { WindStep(world, dt); Settle(world, dt); }   // (winding up to hop up a block: gathering itself, still walking if it was)
            else if (hopping) HopStep(world, dt);   // (hopping up a block: on through the hop)
            else if (pouncing) PounceStep(world, dt);   // (the spider in its leap: no falling - it flies)
            else if (dangling) DangleStep(world, dt);   // (hanging on its thread)
            else if (climbing) ThinkClimb(world, dt);   // (the spider on a wall or a ceiling: no falling - it holds on)
            else
            {
                if (Time.time - bashAt < BashTime) BashStep(world);   // (shoved off by your guard: carried back, nothing else meanwhile)
                else Think(world, dt);
                Settle(world, dt);
                if (S.spider) KeepSpace(world, dt);
                LayEgg();
            }
            LandStep(dt);
            if (S.spider)
            {
                // (its frame: on a wall or a ceiling, its up the surface's normal - turned to it, eased, over a corner)
                var wantRot = climbing ? Quaternion.LookRotation(climbFwd, surfN) : Quaternion.Euler(0f, yaw, 0f);
                if ((pouncing && leapOff && !climbing) || dangling) { }   // (leaping off a wall or ceiling - PounceStep turns it over in the air; dangling - DangleStep hangs it)
                else if (climbing || Time.time < spUnwindUntil) transform.rotation = Quaternion.Slerp(transform.rotation, wantRot, 1f - Mathf.Exp(-ClimbTurnEase * dt));
                else transform.rotation = wantRot;
                AnimateSpider(dt);
                HangFromThread();
                // (no longer spins webs about as it goes - 2026-11-10, user: "stop with them randomly placing webs all over"; webs are only
                // the ones the world makes in caves now. SpinWeb is kept, unused, should it come back)
            }
            else { Animate(dt); transform.rotation = Quaternion.Euler(0f, yaw, 0f); }
        }

        // ---- webs (2026-11-07 22:54, user: "Lets make a web block"; chose: found in caves and spun by spiders): every SpinEvery seconds or so a
        // spider leaves a web in a cell beside it - one tucked into a corner (a block over it and one beside it, or blocks on two sides), the
        // snuggest it can find - never where you are, and not while there are MaxWebsNear webs or more within WebsReach of it already
        static readonly Vector2 SpinEvery = new Vector2(25f, 60f);
        const int MaxWebsNear = 6, WebsReach = 6;
        float nextSpin = -1f;
        void SpinWeb(BlockWorld world)
        {
            if (nextSpin < 0f) { nextSpin = Time.time + R(SpinEvery.x, SpinEvery.y); return; }
            if (Time.time < nextSpin || world.registry == null) return;
            nextSpin = Time.time + R(SpinEvery.x, SpinEvery.y);
            var webType = world.registry.blocks.Find(b => b != null && b.web);
            if (webType == null) return;
            ushort web = world.registry.IdOf(webType);
            var me = Vector3Int.FloorToInt(transform.position + transform.up * 0.3f);
            int near = 0;
            for (int x = -WebsReach; x <= WebsReach; x++)
            for (int y = -2; y <= 2; y++)
            for (int z = -WebsReach; z <= WebsReach; z++)
                if (world.GetBlockId(me + new Vector3Int(x, y, z)) == web && ++near >= MaxWebsNear) return;
            bool Solid(Vector3Int c) { var bt = world.GetBlockType(c); return bt != null && bt.isSolid && !bt.cross && !bt.liquid; }
            bool You(Vector3Int c)
            {
                if (player == null || PlayerStats.Dead) return false;
                var p = player.transform.position;
                return c.x >= Mathf.FloorToInt(p.x - 0.5f) && c.x <= Mathf.FloorToInt(p.x + 0.5f) && c.z >= Mathf.FloorToInt(p.z - 0.5f) && c.z <= Mathf.FloorToInt(p.z + 0.5f)
                    && c.y >= Mathf.FloorToInt(p.y) && c.y <= Mathf.FloorToInt(p.y + player.BodyHeight);
            }
            Vector3Int best = default; int bestScore = 0;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
            {
                var c = me + new Vector3Int(x, y, z);
                if (world.GetBlockId(c) != BlockRegistry.Air || You(c)) continue;
                bool roof = Solid(c + Vector3Int.up);
                int sides = (Solid(c + Vector3Int.left) ? 1 : 0) + (Solid(c + Vector3Int.right) ? 1 : 0) + (Solid(c + new Vector3Int(0, 0, 1)) ? 1 : 0) + (Solid(c + new Vector3Int(0, 0, -1)) ? 1 : 0);
                if (!(roof && sides >= 1) && sides < 2) continue;   // (not a corner)
                int score = ((roof ? 2 : 0) + sides) * 10 + rng.Next(10);
                if (score > bestScore) { bestScore = score; best = c; }
            }
            if (bestScore == 0) return;
            world.SetBlock(best, web);
            if (WorldNet.IsClient) WorldNet.RequestBlock?.Invoke(best, web);
        }

        // Room round it for its legs (2026-11-10, user: "they should use there legs to keep space from walls blocks and eachother so there not
        // so much clipping"): on the ground it eases itself away from walls taller than a step within LegClear (at its knees' height and
        // over), and from other spiders nearer than SpiderGap (their legs spread, centre to centre), KeepRate at the most - not while it
        // lunges, is off to a wall to climb it, or is in a 2-wide passage (its legs are drawn in there)
        const float LegClear = 1.2f, SpiderGap = 2.6f, KeepRate = 0.9f;
        void KeepSpace(BlockWorld world, float dt)
        {
            if (airborne || climbing || doing == Doing.Lunging || seekingWall || spNw > 0.3f || spSq > 0.3f) return;
            Vector3 me = transform.position, push = Vector3.zero;
            for (int a = 0; a < 8; a++)
            {
                Vector3 f = Quaternion.Euler(0f, a * 45f, 0f) * Vector3.forward;
                for (float d = 0.3f; d <= LegClear; d += 0.15f)
                    if (SolidAt(world, me + f * d + Vector3.up * 1.2f) || SolidAt(world, me + f * d + Vector3.up * 1.8f)) { push -= f * (1f - d / LegClear); break; }
            }
            foreach (var o in All)
            {
                if (o == null || o == this || o.dead || !o.S.spider || o.climbing || o.airborne) continue;
                Vector3 to = me - o.transform.position;
                if (Mathf.Abs(to.y) > 1.5f) continue;
                to.y = 0f; float d = to.magnitude;
                if (d >= SpiderGap) continue;
                Vector3 away = d > 1e-3f ? to / d : Quaternion.Euler(0f, (GetHashCode() & 255) * 1.41f, 0f) * Vector3.forward;
                push += away * (1f - d / SpiderGap) * 1.5f;
            }
            if (push.sqrMagnitude < 0.01f) return;
            push = Vector3.ClampMagnitude(push, 1f);
            Move(world, push * (KeepRate * dt), 1);
        }

        // you: how far (flat), if you're about
        bool YouAt(out Vector3 you, out float dist)
        {
            you = default; dist = float.MaxValue;
            if (player == null || PlayerStats.Dead || PlayerController.Ghost) return false;
            you = player.transform.position;
            dist = Vector3.Distance(new Vector3(you.x, 0f, you.z), new Vector3(transform.position.x, 0f, transform.position.z));
            if (Mathf.Abs(you.y - transform.position.y) > 12f) return false;
            return true;
        }

        // lying down (2026-11-05, user: "Lets do sitting and sleeping"): the farm animals sleep at night (the day's light, BlockWorld.DayAmount,
        // under SleepBelow - each at its own time, sleepJitter - till it's over WakeAbove), and by day lie down to rest now and then (RestChance
        // of the times it'd walk on, for RestFor seconds), chewing, watching you; the bear sleeps by day (over BearSleepAbove, till under
        // BearWakeBelow). Asleep, it wakes if you come within WakeNear of its keepAway (crouched, of keepAwayCrouched)
        const float SleepBelow = 0.3f, WakeAbove = 0.42f, BearSleepAbove = 0.55f, BearWakeBelow = 0.4f, RestChance = 0.15f, WakeNear = 0.6f;
        static readonly Vector2 RestFor = new Vector2(20f, 60f);
        float sleepJitter = float.NaN;
        static float DayLight => BlockWorld.Instance != null ? BlockWorld.Instance.DayAmount : 1f;
        bool Lying => doing == Doing.Resting || doing == Doing.Sleeping;

        void Think(BlockWorld world, float dt)
        {
            if (float.IsNaN(sleepJitter)) sleepJitter = R(-0.08f, 0.08f);
            var s = S;
            bool seen = YouAt(out var you, out float d);
            // how fast you're closing on it (smoothed)
            if (seen && lastYouDist >= 0f && dt > 0f) closing = Mathf.Lerp(closing, (lastYouDist - d) / dt, 1f - Mathf.Exp(-6f * dt));
            else closing = 0f;
            lastYouDist = seen ? d : -1f;

            if (s.spider) { ThinkSpider(world, dt, seen, you, d); return; }   // (the spider: it hunts you - 2026-11-07)
            if (s.territorial) { if (ThinkBear(world, dt, seen, you, d)) return; }   // (the bear: its own ways - 2026-10-31)
            else if (doing == Doing.Sleeping)
            {
                // asleep (2026-11-05, user: "Lets do sitting and sleeping"): it lies on through the night. Come near (keepAway, crouched
                // keepAwayCrouched - half that) and it wakes, and gets up watching you; struck or a loud noise, it bolts (Hit, Hear)
                float wake = (Crouched ? s.keepAwayCrouched : s.keepAway) * WakeNear;
                if (seen && d < wake) { doing = Doing.Watching; until = Time.time + R(5f, 10f); }
                else if (DayLight > WakeAbove + sleepJitter) { doing = Doing.Grazing; until = Time.time + R(1f, 4f); }   // (morning)
                return;
            }
            else if (doing != Doing.Fleeing && seen)
            {
                // rushed at, or come right up to standing: it bolts
                if ((d < rushRadius && closing > rushSpeed) || (!Crouched && d < s.closeBolt)) { Flee(you, true); }
                // too near: it walks off, keeping an eye on you
                else if (d < (Crouched ? s.keepAwayCrouched : s.keepAway))
                {
                    if (doing != Doing.Wary) { doing = Doing.Wary; until = Time.time + 1.5f; }
                }
                else if (d < s.notice && doing != Doing.Wary && doing != Doing.Watching && doing != Doing.Resting && (doing != Doing.Grazing || Time.time >= until - 0.01f || rng.NextDouble() < dt * 0.8f))
                {
                    doing = Doing.Watching; until = Time.time + R(5f, 10f);   // (lying resting, it only turns its head to you)
                }
            }
            // night: one by one (at their own times) they bed down where they are, and sleep
            if (!s.territorial && DayLight < SleepBelow - sleepJitter && (doing == Doing.Grazing || doing == Doing.Resting || (doing == Doing.Watching && (!seen || d > s.notice))) && rng.NextDouble() < dt * 0.12f)
            { doing = Doing.Sleeping; return; }

            switch (doing)
            {
                case Doing.Grazing:
                    if (Time.time >= until)
                    {
                        if (rng.NextDouble() < RestChance) { doing = Doing.Resting; until = Time.time + R(RestFor.x, RestFor.y); }   // (by day it lies down now and then)
                        else StartWalk();
                    }
                    break;
                case Doing.Resting:
                    if (Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(2f, 5f); }
                    break;
                case Doing.Walking:
                    if (walkPath != null) { if (FollowPath(world, dt, s.walk, 1) != 1 || Time.time >= until) { walkPath = null; doing = Doing.Grazing; until = Time.time + R(4f, 10f); } break; }   // (off to its spot)
                    if (!Steer(world, dt, wantYaw, s.walk, 1) || walkLeft <= 0f || Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(4f, 10f); }
                    walkLeft -= moved;
                    break;
                case Doing.Watching:
                    if (!seen || d >= s.notice * 1.15f) { doing = Doing.Grazing; until = Time.time + R(2f, 6f); break; }
                    // (its body slowly turned toward you when its head can't turn far enough)
                    float toYou = Mathf.Atan2(you.x - transform.position.x, you.z - transform.position.z) * Mathf.Rad2Deg;
                    if (Mathf.Abs(Mathf.DeltaAngle(yaw, toYou)) > 70f) { wantYaw = toYou; yaw = Mathf.MoveTowardsAngle(yaw, toYou, 30f * dt); }
                    // now and then it drops its head a moment to graze - and looks up again
                    if (Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(2f, 4f); }
                    break;
                case Doing.Wary:
                    if (!seen) { doing = Doing.Grazing; until = Time.time + R(2f, 5f); break; }
                    {
                        float away = Mathf.Atan2(transform.position.x - you.x, transform.position.z - you.z) * Mathf.Rad2Deg;
                        Steer(world, dt, away, s.wary, 1);
                        if (d > (Crouched ? s.keepAwayCrouched : s.keepAway) + 3f) { doing = Doing.Watching; until = Time.time + R(4f, 8f); }
                    }
                    break;
                case Doing.Fleeing:
                    {
                        float away = Mathf.Atan2(transform.position.x - threat.x, transform.position.z - threat.z) * Mathf.Rad2Deg;
                        Steer(world, dt, away, s.run, s.biped ? 6 : 3);   // (a chicken flutters down further)
                        if (Time.time >= until) { doing = Doing.Watching; until = Time.time + R(3f, 6f); }
                    }
                    break;
            }
        }

        bool Crouched => player != null && player.CurrentStance != PlayerController.Stance.Standing;

        void StartWalk()
        {
            doing = Doing.Walking;
            wantYaw = yaw + R(-120f, 120f);
            walkLeft = R(2f, 7f);
            until = Time.time + walkLeft / Mathf.Max(0.1f, S.walk) + 3f;
            // (a spot to go and stand on: a block near it it can reach, found by walking the blocks out from it - 2026-11-09 19:15)
            walkPath = null;
            var world = BlockWorld.Instance;
            if (world != null && PickSpot(world, S.spider ? WanderDrop : 1, S.spider ? WanderRoom : RoomNeeded))
            {
                walkLeft = 999f; until = Time.time + walkPath.Count * 1.2f / Mathf.Max(0.1f, S.walk) + 4f;
            }
        }

        // Going somewhere (2026-11-09 19:15, user: "ok so when loaded in lets have them pick a nearby avalibal block and go stand on it"):
        // wandering, it picks a block near it to go and stand on and walks there - not just off a random way till it's gone far enough.
        // PickSpot walks the blocks out from where it stands (level, up a block, down off an edge as far as it will step down), only
        // through blocks it has room in, up to SpotSteps away; of those at least SpotMin away it takes one at random - the spider, of a
        // few at random, the one furthest from any wall or edge (WallPush), so it stands out in the open. FollowPath walks it there block
        // by block; there, it stops (and idles); no headway for SpotStuckFor s, it gives up and stands where it is.
        const int SpotSteps = 12, SpotMin = 3, SpotNodes = 700;
        const float SpotStuckFor = 2.5f;
        List<Vector3> walkPath; int walkPathI; float walkCheckAt; Vector3 walkCheckPos;
        static readonly Vector3Int[] Ways4 = { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
        bool Standable(BlockWorld world, Vector3Int c, int room) => world.IsSolid(c + Vector3Int.down) && !world.IsLiquid(c + Vector3Int.down) && Clear(world, c, room);
        bool PickSpot(BlockWorld world, int maxDrop, int room)
        {
            Vector3 me = transform.position;
            var start = new Vector3Int(Mathf.FloorToInt(me.x), Mathf.FloorToInt(me.y + 0.05f), Mathf.FloorToInt(me.z));
            var from = new Dictionary<Vector3Int, Vector3Int> { [start] = start };
            var depth = new Dictionary<Vector3Int, int> { [start] = 0 };
            var queue = new Queue<Vector3Int>(); queue.Enqueue(start);
            var far = new List<Vector3Int>();
            while (queue.Count > 0 && from.Count < SpotNodes)
            {
                var c = queue.Dequeue(); int dc = depth[c];
                if (dc >= SpotMin) far.Add(c);
                if (dc >= SpotSteps) continue;
                foreach (var w in Ways4)
                {
                    var n = c + w; Vector3Int? to = null;
                    if (Standable(world, n, room)) to = n;
                    else if (world.IsSolid(n)) { var up = n + Vector3Int.up; if (Standable(world, up, room) && Clear(world, c, room + 1)) to = up; }   // (up a block)
                    else if (Clear(world, n, room))   // (an edge: down off it, as far as it steps down)
                        for (int k = 1; k <= maxDrop; k++)
                        {
                            var m = n + Vector3Int.down * k;
                            if (world.IsLiquid(m)) break;
                            if (world.IsSolid(m)) break;
                            if (Standable(world, m, room)) { to = m; break; }
                        }
                    if (!to.HasValue || from.ContainsKey(to.Value)) continue;
                    from[to.Value] = c; depth[to.Value] = dc + 1; queue.Enqueue(to.Value);
                }
            }
            if (far.Count == 0) return false;
            Vector3Int pick = far[rng.Next(far.Count)];
            if (S.spider)   // (the spider: out in the open)
            {
                float best = -1f;
                for (int t = 0; t < 8; t++)
                {
                    var c = far[rng.Next(far.Count)];
                    WallPush(world, new Vector3(c.x + 0.5f, c.y, c.z + 0.5f), out _, out float nearest);
                    float sc = Mathf.Min(nearest, WallFeel) + (float)rng.NextDouble() * 0.6f;
                    if (sc > best) { best = sc; pick = c; }
                }
            }
            var path = new List<Vector3>();
            for (var c = pick; c != start; c = from[c]) path.Add(new Vector3(c.x + 0.5f, c.y, c.z + 0.5f));
            path.Reverse();
            walkPath = path; walkPathI = 0; walkCheckAt = Time.time + SpotStuckFor; walkCheckPos = me;
            return path.Count > 0;
        }
        // (on along its path: 1 still going, 0 there, -1 stuck - gave up)
        int FollowPath(BlockWorld world, float dt, float speed, int maxDrop)
        {
            if (walkPath == null) return -1;
            Vector3 me = transform.position;
            while (walkPathI < walkPath.Count)
            {
                Vector3 to = walkPath[walkPathI];
                if (new Vector2(to.x - me.x, to.z - me.z).magnitude < 0.35f && Mathf.Abs(to.y - me.y) < 1.2f) walkPathI++;
                else break;
            }
            if (walkPathI >= walkPath.Count) { walkPath = null; return 0; }
            if (Time.time >= walkCheckAt)
            {
                if ((me - walkCheckPos).magnitude < 0.3f) { walkPath = null; return -1; }
                walkCheckAt = Time.time + SpotStuckFor; walkCheckPos = me;
            }
            Vector3 tgt = walkPath[walkPathI];
            float heading = Mathf.Atan2(tgt.x - me.x, tgt.z - me.z) * Mathf.Rad2Deg;
            if (!Steer(world, dt, heading, speed, maxDrop)) { walkPath = null; return -1; }
            return 1;
        }

        // off and running, away from from; its herd too (alarm: those of its kind near it that aren't running already)
        void Flee(Vector3 from, bool alarm)
        {
            if (doing != Doing.Fleeing || alarm) threat = from;   // (one running already, sent off again by another: it keeps to its way)
            if (doing != Doing.Fleeing) until = Time.time + R(S.fleeFor.x, S.fleeFor.y);
            else until = Mathf.Max(until, Time.time + S.fleeFor.x);
            doing = Doing.Fleeing;
            if (!alarm) return;
            foreach (var a in All)
                if (a != null && a != this && !a.dead && a.species == species && a.doing != Doing.Fleeing && (a.transform.position - transform.position).sqrMagnitude < alarmRadius * alarmRadius)
                    a.Flee(from, false);
        }

        // ---- the bear (2026-10-31, user: "Lets make a bear"; chose territorial): it forages and ignores you at a distance, and
        // watches you nearer. Come within its territory (keepAway; crouched, keepAwayCrouched) and it warns you - faces you, head
        // low, huffing, popping its jaw and slapping a forepaw down; back away and it lets you go. Stay, come nearer (closeBolt),
        // or strike it, and it charges (now and then a bluff, stopping short and warning again), rears and swipes from swipeReach
        // - a parry turns the blow - then backs off a few blocks and watches; come in again and it does it again. Driven off far
        // enough (you run), it gives up the chase. Badly hurt (a quarter of its health left) it runs from you instead.
        float warnedAt = -9f, swipeAt = -9f, calmUntil, nextHuff, nextPop, roaredAt = -9f, popAt = -9f, huffAt = -9f, jawOpen;
        bool swung, bluff, parried;
        const float SwipeTime = 0.8f, SwipeStrike = 0.38f;   // (the swipe: rearing to the blow at SwipeStrike, down again by SwipeTime)

        bool BadlyHurt => health > 0f && health <= S.health * 0.25f;

        // true if it took this frame (its own ways); false leaves grazing, walking, watching and fleeing to Think's own
        bool ThinkBear(BlockWorld world, float dt, bool seen, Vector3 you, float d)
        {
            var s = S;
            float territory = Crouched ? s.keepAwayCrouched : s.keepAway;
            Vector3 me = transform.position;
            float toYou = seen ? Mathf.Atan2(you.x - me.x, you.z - me.z) * Mathf.Rad2Deg : yaw;
            switch (doing)
            {
                case Doing.Warning:
                    if (!seen || d > territory + 2f) { doing = Doing.Watching; until = Time.time + R(4f, 8f); calmUntil = Time.time + 2f; return true; }   // (you went: it lets you)
                    wantYaw = toYou; yaw = Mathf.MoveTowardsAngle(yaw, toYou, 120f * dt);
                    if (Time.time >= nextHuff) { nextHuff = Time.time + R(1.1f, 1.7f); huffAt = Time.time; BearSounds.Huff(Mouth); }
                    if (Time.time >= nextPop) { nextPop = Time.time + R(0.5f, 0.9f); popAt = Time.time; BearSounds.JawPop(Mouth); }
                    if (closing < -0.3f) until = Mathf.Max(until, Time.time + 0.4f);   // (backing away from it: it holds, and lets you go)
                    else if ((d < s.closeBolt && (Time.time - warnedAt > 0.6f || closing > 0.3f)) || (Time.time >= until && d < territory)) Charge(true);
                    else if (Time.time >= until) { doing = Doing.Watching; until = Time.time + R(4f, 8f); calmUntil = Time.time + 2f; }   // (backed off out of its ground and stood: it lets you be)
                    return true;
                case Doing.Charging:
                    if (!seen || d > territory * 1.8f || Time.time >= until) { BackOff(you, seen); return true; }   // (driven off - you ran: it lets you go)
                    if (bluff && d < s.closeBolt + 1f) { bluff = false; Warn(R(1f, 1.8f)); return true; }   // (a bluff: it stops short, just outside closeBolt)
                    if (d <= s.swipeReach && Mathf.Abs(you.y - me.y) < 1.6f)
                    {
                        doing = Doing.Swiping; swipeAt = Time.time; swung = false; parried = false;
                        BearSounds.Growl(Mouth);
                        return true;
                    }
                    if (!Steer(world, dt, toYou, s.run, 2)) BackOff(you, seen);   // (no way to you)
                    return true;
                case Doing.Swiping:
                    if (seen) { wantYaw = toYou; yaw = Mathf.MoveTowardsAngle(yaw, toYou, (Time.time - swipeAt < SwipeStrike ? 140f : 40f) * dt); }
                    if (!swung && Time.time - swipeAt >= SwipeStrike) { swung = true; Swipe(); }
                    if (Time.time - swipeAt >= SwipeTime) BackOff(you, seen);
                    return true;
                case Doing.BackingOff:
                    if (seen)
                    {
                        float away = Mathf.Atan2(me.x - you.x, me.z - you.z) * Mathf.Rad2Deg;
                        Steer(world, dt, away, s.wary, 1);
                    }
                    if (Time.time >= until) { doing = Doing.Watching; until = Time.time + R(4f, 8f); }   // (calm again at calmUntil - BackOff)
                    return true;
                case Doing.Fleeing:
                    return false;
                case Doing.Sleeping:   // (by day, in its den: come close and it wakes - angry)
                    if (seen && d < (Crouched ? s.keepAwayCrouched : s.keepAway) * WakeNear && Mathf.Abs(you.y - me.y) < 1.6f) { Warn(R(2.2f, 3.2f)); return true; }
                    if (DayLight < BearWakeBelow - sleepJitter) { doing = Doing.Grazing; until = Time.time + R(1f, 4f); }   // (evening: out it comes)
                    return true;
                case Doing.Resting:
                    if (Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(2f, 5f); }
                    if (seen && d < territory && Time.time >= calmUntil && Mathf.Abs(you.y - me.y) < 1.6f) { Warn(R(2.2f, 3.2f)); return true; }
                    return true;
                default:   // grazing, walking, watching, (wary)
                    if (doing == Doing.Wary) doing = Doing.Watching;
                    if (seen && d < territory && Time.time >= calmUntil && Mathf.Abs(you.y - me.y) < 1.6f)   // (not you up out of its reach)
                    {
                        if (BadlyHurt) { Flee(you, false); return true; }
                        if (d < s.closeBolt) Charge(false);   // (right on it: no warning)
                        else Warn(R(2.2f, 3.2f));
                        return true;
                    }
                    if (seen && d < s.notice && doing != Doing.Watching && (doing != Doing.Grazing || Time.time >= until - 0.01f || rng.NextDouble() < dt * 0.8f))
                    { doing = Doing.Watching; until = Time.time + R(5f, 10f); }
                    // by day it beds down and sleeps (in its den, mostly - CreatureKeeper keeps it in the caves by day)
                    if (DayLight > BearSleepAbove + sleepJitter && doing != Doing.Walking && (!seen || d > s.notice) && rng.NextDouble() < dt * 0.12f) { doing = Doing.Sleeping; return true; }
                    if (doing == Doing.Grazing && Time.time >= until - 0.01f && rng.NextDouble() < RestChance) { doing = Doing.Resting; until = Time.time + R(RestFor.x, RestFor.y); return true; }
                    return false;
            }
        }

        // where its voice comes from: its mouth (or near enough)
        Vector3 Mouth => head != null ? head.position : transform.position + Vector3.up * S.bodyUp;

        void Warn(float time)
        {
            doing = Doing.Warning; until = Time.time + time; warnedAt = Time.time;
            nextHuff = Time.time; nextPop = Time.time + R(0.3f, 0.6f);
        }

        // off at you (warned: it may bluff - stop short; struck: never)
        void Charge(bool warned)
        {
            bluff = warned && rng.NextDouble() < 0.3;
            doing = Doing.Charging; until = Time.time + R(4f, 6f);
            if (Time.time - roaredAt > 2f) { roaredAt = Time.time; BearSounds.Roar(Mouth); }
        }

        // back off from you a few blocks (longer if you turned its blow), then watch you
        void BackOff(Vector3 you, bool seen)
        {
            doing = seen ? Doing.BackingOff : Doing.Watching;
            until = Time.time + (parried ? R(3f, 4.5f) : R(1.8f, 3f));
            calmUntil = until + R(0.8f, 1.6f);
        }

        // the blow, at the top of its swing: you, in front of it and within reach, are struck - unless your guard meets its paw
        void Swipe()
        {
            if (!YouAt(out var you, out float d)) return;
            Vector3 me = transform.position, fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 flat = new Vector3(you.x - me.x, 0f, you.z - me.z);
            if (d > S.swipeReach + 0.6f || Mathf.Abs(you.y - me.y) > 1.6f || (flat.sqrMagnitude > 1e-4f && Vector3.Dot(flat.normalized, fwd) < 0.35f)) return;   // (missed)
            var paw = me + fwd * (S.swipeReach * 0.8f) + Vector3.up * 0.9f;
            if (Combat.ParryWith(Matrix4x4.TRS(paw, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.9f, 0.9f, 0.9f)))) { parried = true; flinchAt = Time.time; return; }
            var stats = PlayerStats.Instance;
            if (stats != null) stats.Hurt(S.swipeDamage, me);   // (the view jolts away from it)
        }

        // ------------------------------------------------------------------ the spider
        // (2026-11-07, user: "Lets make a spider with the stance of a mosqito 4 by 4 blocks in size"; chose: a stalker that hunts you,
        // deep caves only, new spider parts when butchered). It wanders the deep caves slowly. Seeing you (within notice, nothing solid
        // between) it stalks you - creeps toward you, low. Look at it (it in the middle of your view, nothing between) and it freezes,
        // stock still, turning slowly to face you; look away and it creeps on. Within lungeAt it lunges - rearing its front legs, it
        // comes at you at lunge, hissing - and from biteReach bites (a parry turns it) for biteDamage, then backs off into the dark a few
        // seconds and starts again. So close (within half lungeAt) that even your eyes on it don't hold it, it lunges anyway. Struck, it
        // lunges at once; badly hurt (a quarter of its health) it scuttles off. A noise draws it, creeping, to where it was.
        Vector3 lastSeen;
        float biteAt = -9f, nextChatter;
        bool bit;
        // (a longer wind-up - 2026-11-12, user: "Ok lets give the atacks more of a winde up": drawn back further and held, quivering, before
        // the snap - BiteStrike was 0.32, BiteTime 0.7. The snap itself is as quick as ever)
        const float BiteTime = 1.0f, BiteStrike = 0.63f, BiteTrackTill = 0.4f;

        // nothing solid between a and b
        static bool Sees(BlockWorld world, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; float len = d.magnitude; int n = Mathf.CeilToInt(len / 0.4f);
            for (int i = 1; i < n; i++) if (world.IsSolid(Vector3Int.FloorToInt(a + d * (i / (float)n)))) return false;
            return true;
        }

        // Cone of vision (2026-11-07, user: "Ok lets give him a cone of vission"): the spider only sees what its eyes face -
        //  - the front eyes: VisionHalf either side of where its body points (its own forward, so on a wall or a ceiling too),
        //  - the three on top: TopVisionHalf about its own up, nearer (TopVisionRange) - so above it, or over its back on a ceiling,
        //  - hanging on its thread: DangleVisionHalf about straight down (it hangs looking at what's under it), the top eyes outward,
        //  - close enough (FeelRange) it feels you through its legs, seen or not, wall or no wall,
        //  - once it has you it keeps you KeepSightFor after you slip out of the cone (it's turning after you), within KeepSightRange.
        // Line of sight still needed for all but feeling. Behind it, out of the cone, you can creep up on it.
        const float VisionHalf = 70f, VisionEyeAhead = 0.6f, TopVisionHalf = 55f, TopVisionRange = 12f, DangleVisionHalf = 75f;
        const float FeelRange = 2.2f, KeepSightFor = 1.5f, KeepSightRange = 10f;
        float lastSawAt = -99f;

        bool SpiderSees(BlockWorld world, Vector3 eye, Vector3 fwd, Vector3 up, float half, Vector3 you)
        {
            Vector3 at = you + Vector3.up * 1.2f, to = at - eye;
            float dist = to.magnitude;
            if (dist > S.notice) return false;
            if (dist < FeelRange) { lastSawAt = Time.time; return true; }   // (felt)
            Vector3 dir = to / dist;
            bool inView = Vector3.Angle(fwd, dir) < half
                || (dist < TopVisionRange && Vector3.Angle(up, dir) < TopVisionHalf)
                || (Time.time - lastSawAt < KeepSightFor && dist < KeepSightRange);
            if (!inView || !Sees(world, eye, at)) return false;
            lastSawAt = Time.time;
            return true;
        }

        void ThinkSpider(BlockWorld world, float dt, bool seen, Vector3 you, float d)
        {
            var s = S;
            Vector3 me = transform.position;
            bool near = seen && d < s.notice && Mathf.Abs(you.y - me.y) < 4f && SpiderSees(world, me + transform.up * s.bodyUp + transform.forward * VisionEyeAhead, transform.forward, transform.up, VisionHalf, you);
            if (near) lastSeen = you;
            float toYou = Mathf.Atan2(lastSeen.x - me.x, lastSeen.z - me.z) * Mathf.Rad2Deg;
            // (you winding up a swing at it, close: now and then its legs come up to guard - see Guarding)
            if (near && d < GuardRange && (doing == Doing.Stalking || doing == Doing.Frozen || doing == Doing.Lunging || doing == Doing.BackingOff || doing == Doing.Grazing || doing == Doing.Walking)
                && (YouWindingUp() || guardNext) && Time.time >= nextGuardRoll && Time.time >= guardOffUntil)
            {
                nextGuardRoll = Time.time + 0.8f;
                bool after = guardNext; guardNext = false;
                if (after || rng.NextDouble() < GuardChance) { doing = Doing.Guarding; guardUntil = Time.time + R(0.9f, 1.4f); guardAt = Time.time; return; }
            }
            switch (doing)
            {
                case Doing.Guarding:
                    // facing you, legs up; held while you keep swinging (a little), then on at you again
                    wantYaw = toYou; yaw = Mathf.MoveTowardsAngle(yaw, toYou, 120f * dt);
                    if (YouSwinging() && Time.time - guardAt < GuardMost) guardUntil = Mathf.Max(guardUntil, Time.time + 0.25f);
                    if (Time.time >= guardUntil) { if (near && d < s.lungeAt) Lunge(); else { doing = Doing.Stalking; until = Time.time + R(6f, 10f); } }
                    return;
                case Doing.Stalking:
                    if (near)
                    {
                        until = Time.time + R(6f, 10f);
                        // (it no longer freezes when you look at it - 2026-11-09, user: "ok lets get rid of the freezes thing")
                        if (d < s.lungeAt) { if (!TryPounce(world, you, d)) Lunge(); return; }
                    }
                    else if (Time.time >= until || (lastSeen - me).sqrMagnitude < 1.5f) { doing = Doing.Grazing; until = Time.time + R(2f, 6f); return; }   // (lost you)
                    // (a wall in its way, or you up above it: up the wall after you)
                    if ((!Steer(world, dt, toYou, s.stalk * Creep, 1) || lastSeen.y - me.y > ClimbIfAbove) && TryClimb(world, toYou, R(20f, 30f))) return;
                    return;
                case Doing.Frozen:
                    // (no more freezing when looked at - 2026-11-09: one left frozen from before goes straight on at you)
                    doing = Doing.Stalking; until = Time.time + R(6f, 10f); return;
                case Doing.Lunging:
                    if (!seen || Time.time >= until) { Retreat(); return; }
                    if (d <= s.biteReach && Mathf.Abs(you.y - me.y) < 2f)
                    {
                        if (Time.time >= nextGrab && BehindYou() && rng.NextDouble() < GrabChance) { StartGrab(); return; }   // (sometimes it seizes you instead - from behind only, 2026-11-12)
                        doing = Doing.Biting; biteAt = Time.time; bit = false; parried = false;
                        SpiderSounds.Chatter(Mouth);
                        return;
                    }
                    if (d > PounceMin && TryPounce(world, you, d)) return;   // (still a way off: it may spring the rest)
                    if (!Steer(world, dt, toYou, s.lunge * Creep, 1) && !TryClimb(world, toYou, R(20f, 30f))) Retreat();   // (no way to you - not even up the wall)
                    return;
                case Doing.Grabbing:
                    GrabStep(world, dt, seen, you);
                    return;
                case Doing.Stumbling:
                    {
                        float u = Mathf.Clamp01((Time.time - stumbleAt) / StumbleTime), pr = Sm(u);
                        if (!Move(world, stumbleDir * ((pr - stumbleWas) * StumbleDist), 1)) u = 1f;   // (into something: it stops there)
                        stumbleWas = pr;
                        if (u >= 1f) Lunge();
                    }
                    return;
                case Doing.Dangling:
                case Doing.Pouncing:
                    return;
                case Doing.Biting:
                    if (holding) HoldYou(you);   // (still in its legs as it bites)
                    if (seen) { wantYaw = toYou; yaw = Mathf.MoveTowardsAngle(yaw, toYou, (Time.time - biteAt < BiteTrackTill ? 160f : 40f) * dt); }   // (it follows you while drawing back - then it's set: step aside)
                    if (!bit && Time.time - biteAt >= BiteStrike) { bit = true; Bite(); }
                    if (Time.time - biteAt >= BiteTime) Retreat();
                    return;
                case Doing.BackingOff:
                    {
                        // (2026-11-08 00:25, user: "backing of should just be it walking backward quikly": still facing you, legs going, quick)
                        float away = Mathf.Atan2(me.x - lastSeen.x, me.z - lastSeen.z) * Mathf.Rad2Deg;
                        SteerBack(world, dt, away, away + 180f, s.wary * Creep, 1);
                        if (Time.time >= until) { doing = Doing.Stalking; until = Time.time + R(6f, 10f); }
                    }
                    return;
                case Doing.Fleeing:
                    {
                        float away = Mathf.Atan2(me.x - threat.x, me.z - threat.z) * Mathf.Rad2Deg;
                        Steer(world, dt, away, s.run * Creep, 2);
                        if (Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(4f, 8f); }
                    }
                    return;
                case Doing.Sleeping:
                    // (asleep: blind to you - but it feels you come close (SleepFeel), or wakes in its own time; woken, it's stock still, then on you)
                    if ((seen && d < SleepFeel) || Time.time >= until)
                    {
                        if (seen && d < s.notice) { lastSeen = you; lastSawAt = Time.time; doing = Doing.Stalking; until = Time.time + R(6f, 10f); SpiderSounds.Hiss(Mouth); }   // (woken: hissing, on at you - no longer stock still first, 2026-11-09)
                        else { doing = Doing.Grazing; until = Time.time + R(3f, 9f); }
                    }
                    return;
                default:   // (wandering: still a while, then off a little way, slowly)
                    if (near && !BadlyHurt) { doing = Doing.Stalking; until = Time.time + R(6f, 10f); return; }
                    // (going nowhere: turning on the spot, a while walking but not moved - 2026-11-10, user: "there just stanging there spinning" -
                    // it goes up a wall by it if it can, and else settles down and stays put a good while, not turning about trying)
                    if ((me - spinFrom).sqrMagnitude > SpinMoved * SpinMoved) { spinFrom = me; spinWalked = 0f; }
                    else if (doing == Doing.Walking && (spinWalked += dt) > SpinStuckFor)
                    {
                        spinFrom = me; spinWalked = 0f; walkPath = null; seekingWall = false;
                        for (int q = 0; q < 4; q++) if (TryClimb(world, wantYaw + 90f * q, R(ClimbStay.x, ClimbStay.y))) return;
                        doing = Doing.Grazing; until = Time.time + R(SpinRest.x, SpinRest.y); nextCentreLook = until; centreTries = CentreTriesMax;
                        return;
                    }
                    // (long without sight of you, standing idle: now and then it sinks down asleep a while)
                    if (doing == Doing.Grazing && Time.time - lastSawAt > SleepAfter && rng.NextDouble() < dt * SleepChance) { doing = Doing.Sleeping; until = Time.time + R(SleepFor.x, SleepFor.y); return; }
                    // (up the walls on its own: now and then, with a wall beside it, it climbs - up to the ceiling to wait there a while -
                    // 2026-11-09, user: "let htem wander up walls to cellings on ther own")
                    if ((doing == Doing.Walking || doing == Doing.Grazing) && rng.NextDouble() < dt * WallClimbChance)
                        for (int q = 0; q < 4; q++) if (TryClimb(world, wantYaw + 90f * q, R(ClimbStay.x, ClimbStay.y))) return;
                    if (doing == Doing.Walking)
                    {
                        if (!SpiderWander(world, dt))
                        {
                            // (a wall: sometimes up it - to wait up on the ceiling a while; boxed in a while, up it whatever way it can)
                            if (rng.NextDouble() < ClimbWanderChance && TryClimb(world, wantYaw, R(ClimbStay.x, ClimbStay.y))) return;
                            if (wanderFails >= 3) for (int q = 0; q < 4; q++) if (TryClimb(world, wantYaw + 90f * q, R(ClimbStay.x, ClimbStay.y))) { wanderFails = 0; return; }
                            doing = Doing.Grazing; until = Time.time + R(wanderFails >= 2 ? 0.5f : 3f, wanderFails >= 2 ? 2f : 9f); seekingWall = false;
                        }
                        else if (walkLeft <= 0f || Time.time >= until) { doing = Doing.Grazing; until = Time.time + R(3f, 9f); seekingWall = false; }
                        walkLeft -= moved;
                    }
                    else if (doing == Doing.Grazing && Time.time >= nextCentreLook && !seekingWall)
                    {
                        // (standing idle hard by a wall: it moves out into the open, toward the middle of where it is - 2026-11-09)
                        nextCentreLook = Time.time + R(0.8f, 1.6f);
                        // (by a wall it'd rather go up it - 2026-11-10; and it only moves out when the walls are clearly more on one side
                        // (CentreMinPush) - in a passage with walls both sides it was turning about forever - and only CentreTriesMax times)
                        if (WallPush(world, me, out Vector3 push, out float nearest) && nearest < IdleClear)
                            for (int q = 0; q < 4; q++) if (TryClimb(world, wantYaw + 90f * q, R(ClimbStay.x, ClimbStay.y))) return;
                        if (WallPush(world, me, out push, out nearest) && nearest < IdleClear && push.magnitude > CentreMinPush && centreTries < CentreTriesMax)
                        {
                            centreTries++;
                            doing = Doing.Walking; wantYaw = Mathf.Atan2(push.x, push.z) * Mathf.Rad2Deg;
                            walkLeft = Mathf.Clamp(IdleClear + 0.6f - nearest, 0.6f, 2.5f); until = Time.time + walkLeft / Mathf.Max(0.1f, s.walk) + 2f;
                            return;
                        }
                        if (Time.time >= until) { StartWalk(); centreTries = 0; }
                    }
                    else if (Time.time >= until)
                    {
                        StartWalk();
                        if (rng.NextDouble() < SeekWallChance && WallWay(world, me, out float wallYaw)) { walkPath = null; wantYaw = wallYaw; walkLeft = WallLook + 2f; until = Time.time + (WallLook + 2f) / Mathf.Max(0.1f, s.walk) + 3f; seekingWall = true; }   // (off to a wall, to climb it)
                        else seekingWall = false;
                    }
                    return;
            }
        }

        // Off the walls, out in the middle (2026-11-09 17:03, user: "lets try to have them avod standing right nexts to walls and have
        // them center thims selfs to an area"): walls within WallFeel round it (at its body's height, 12 ways) push it away from them, the
        // nearer the harder - its wandering bent that way (WallShy), and standing idle within IdleClear of a wall it walks out toward the
        // middle of where it is. Not while it's off to a wall to climb it (seekingWall).
        const float WallFeel = 3f, WallShy = 1.4f, IdleClear = 1.5f, CentreMinPush = 0.35f, SpinMoved = 0.35f, SpinStuckFor = 3f;
        const int CentreTriesMax = 2;
        static readonly Vector2 SpinRest = new Vector2(6f, 12f);
        bool seekingWall; float nextCentreLook, spinWalked; int centreTries; Vector3 spinFrom;
        bool WallPush(BlockWorld world, Vector3 me, out Vector3 push, out float nearest)
        {
            push = Vector3.zero; nearest = float.MaxValue;
            for (int a = 0; a < 12; a++)
            {
                Vector3 f = Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward;
                for (float d = 0.4f; d <= WallFeel; d += 0.3f)
                {
                    Vector3 p = me + f * d;
                    bool wall = SolidAt(world, p + Vector3.up * 0.6f) || SolidAt(world, p + Vector3.up * 1.2f);
                    bool drop = !SolidAt(world, p + Vector3.down * 0.5f) && !SolidAt(world, p + Vector3.down * 1.5f) && !SolidAt(world, p + Vector3.down * 2.5f);   // (a drop is an edge too)
                    if (!wall && !drop) continue;
                    nearest = Mathf.Min(nearest, d);
                    push -= f * (1f - d / WallFeel);
                    break;
                }
            }
            if (push.sqrMagnitude > 1e-4f) push = push.normalized * Mathf.Clamp01(push.magnitude);
            return nearest < float.MaxValue && push.sqrMagnitude > 1e-4f;
        }

        // (a way to the nearest wall two blocks high within 8, of 8 round it - for it to walk to and climb)
        // Walls and ceilings over the floor (2026-11-10, user: "they should prefer being on the walls and cellings over on the floor"): on the
        // ground it mostly heads off to a wall (SeekWallChance, was 0.5) and goes up any it's by (WallClimbChance, was 0.12 a second), and
        // stays up a good while (ClimbStay, was 25 - 60 s) - done, most often (StayUpChance) it just moves on across the ceiling or up
        // the wall somewhere new instead of coming down. It looks further for a wall (WallLook, was 8)
        const float WallClimbChance = 0.5f, SeekWallChance = 0.85f, StayUpChance = 0.7f, WallLook = 14f;
        static readonly Vector2 ClimbStay = new Vector2(90f, 240f), StayMore = new Vector2(60f, 180f);
        bool WallWay(BlockWorld world, Vector3 me, out float heading)
        {
            heading = 0f; float best = float.MaxValue;
            for (int a = 0; a < 8; a++)
            {
                float h = a * 45f + R(-15f, 15f); Vector3 f = Quaternion.Euler(0f, h, 0f) * Vector3.forward;
                for (float d = 1f; d <= WallLook && d < best; d += 0.5f)
                    if (SolidAt(world, me + f * d + Vector3.up * 0.5f)) { if (SolidAt(world, me + f * d + Vector3.up * 1.5f)) { best = d; heading = h; } break; }
            }
            return best < float.MaxValue;
        }

        // Idle and asleep (2026-11-08 03:48, user: "lets see idle and sleeping animations for it"): standing between its wanders (Grazing) it
        // fidgets, a cycle IdleLoop long - grooms a front leg at its jaws, taps the ground ahead, shifts its weight (AnimateSpider, as the
        // preview's IDLE). Long without sight of you (SleepAfter), idle, it now and then (SleepChance a second) sinks down asleep SleepFor -
        // body low, legs drawn in, front legs folded before its face, breathing slow, a leg twitching now and then (the preview's SLEEP).
        // Asleep it's blind; it feels you within SleepFeel, and wakes stock still (Frozen) and hissing
        const float SleepAfter = 40f, SleepChance = 0.03f, SleepFeel = 3.5f;
        static readonly Vector2 SleepFor = new Vector2(40f, 120f);
        const float IdleLoop = 12f, IdleDraw = 0.11f, IdleDrawHz = 2.2f, IdleTapLift = 0.3f, IdleTapAhead = 0.18f;
        static readonly Vector3[] IdleGroom = { new Vector3(1.5f, 4.3f, 0f), new Vector3(9.0f, 11.4f, 1f) };   // (from, to, which front leg: 0 left, 1 right)
        static readonly Vector3 IdleTap = new Vector3(5.4f, 7.2f, 1f), IdleGroomAt = new Vector3(0.09f, -0.24f, 0.84f);
        static readonly Vector2 IdleShift = new Vector2(7.4f, 8.9f);
        const float SleepBody = 0.44f, SleepPitch = 4f, SleepReach = 0.66f, SleepBreathe = 4.6f, SleepTwitchEvery = 3.7f, SleepTwitchFor = 0.3f, SleepIn = 0.9f, SleepOut = 4f;
        // (front feet apart either side of its fangs, not crossed in front of its face, and its second legs out wide of them so the knees
        // don't meet - 2026-11-10, user: "the front 2 legs clip in the sleep animation"; were (0.07, 0.02, 1.0) and (0.42, 0, 0.78))
        // (then resting on the ground out ahead, not folded up at all - 2026-11-10 01:59, user: "let the front legs rest just avoid clipping")
        static readonly Vector3 SleepFront = new Vector3(0.55f, 0f, 1.45f), SleepSecond = new Vector3(0.85f, 0f, 0.6f);
        float spSleep, spIdleAt = float.NaN; bool spWasIdle;
        static float IdleEnv(float c, float a0, float a1, float edge = 0.45f)
        {
            if (c <= a0 || c >= a1) return 0f;
            float u = Mathf.Min(1f, Mathf.Min((c - a0) / edge, (a1 - c) / edge)); return u * u * (3f - 2f * u);
        }

        // Wandering without getting stuck (2026-11-08 23:23, user: "spiders get suck in weird spots when wandering around" - it walked into
        // crawlspaces a block high, onto ledges under low roofs, and stood there for good, legs hanging over the edge):
        //  - wandering it keeps to places two blocks high (WanderRoom) - it squeezes through low ones only hunting you;
        //  - found under a roof a block over it, it crawls out (room 1) the nearest way to where it can stand up again (CrawlOut);
        //  - every way shut twice running (wanderFails), it will step down off a ledge as far as WanderDropStuck, not only one block;
        //  - three times running, it climbs out up whichever wall it can (ThinkSpider).
        //  - and since 2026-11-09 ("spiders seem to not realise the can go every were and seem to get suck standing at ledges"): it steps
        //    down off any ledge up to WanderDrop (it's a spider - it was one block, like the farm animals), and with its way shut it picks
        //    another open way at once (OpenWay) and goes on, rather than standing there; only with every way shut does it stop or climb.
        const int WanderRoom = 2, WanderDropStuck = 4, WanderDrop = 4;
        int wanderFails;
        bool SpiderWander(BlockWorld world, float dt)
        {
            Vector3 me = transform.position;
            if (walkPath != null)   // (off to its spot: there, it stops)
            {
                roomNow = WanderRoom;
                int r = FollowPath(world, dt, S.walk * Creep, WanderDrop);
                roomNow = 0;
                if (r == 0) { walkLeft = 0f; return true; }
                if (r == 1) { wanderFails = 0; return true; }
                walkLeft = 0f; return true;   // (stuck: it stands where it is a while, then picks another)
            }
            var cell = new Vector3Int(Mathf.FloorToInt(me.x), Mathf.FloorToInt(me.y + 0.05f), Mathf.FloorToInt(me.z));
            bool cramped = world.IsSolid(cell + Vector3Int.up);
            float heading = wantYaw;
            if (cramped && CrawlOut(world, me, out float outYaw)) { heading = outYaw; wantYaw = outYaw; }
            else if (!seekingWall && WallPush(world, me, out Vector3 push, out _))   // (kept off the walls, toward the middle of the way)
            {
                Vector3 f = Quaternion.Euler(0f, heading, 0f) * Vector3.forward + push * WallShy;
                if (f.sqrMagnitude > 1e-4f) heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            }
            roomNow = cramped ? 1 : WanderRoom;
            float before = moved;
            bool ok = Steer(world, dt, heading, S.walk * Creep, Mathf.Max(WanderDrop, wanderFails >= 2 ? WanderDropStuck : 1));
            if (!ok && OpenWay(world, me, wantYaw, out float other)) { wantYaw = other; ok = Steer(world, dt, other, S.walk * Creep, WanderDrop); }
            roomNow = 0;
            if (!ok) { wanderFails++; return false; }
            if (moved > before) wanderFails = 0;
            return true;
        }
        // (an open way to go from here, any of 12 round it - the nearest to the way it was going first, so it wanders on, not back)
        bool OpenWay(BlockWorld world, Vector3 me, float from, out float heading)
        {
            heading = from; float bestOff = float.MaxValue;
            for (int a = 0; a < 12; a++)
            {
                float h = a * 30f, off = Mathf.Abs(Mathf.DeltaAngle(from, h)) + (float)rng.NextDouble() * 25f;
                if (off >= bestOff || !Open(world, me, Quaternion.Euler(0f, h, 0f) * Vector3.forward, WanderDrop)) continue;
                bestOff = off; heading = h;
            }
            return bestOff < float.MaxValue;
        }
        // (the nearest way out from under a low roof: the heading along which, crawling a block high over ground no more than a block
        // down, it first comes to two blocks of room)
        bool CrawlOut(BlockWorld world, Vector3 me, out float heading)
        {
            heading = 0f; float best = float.MaxValue;
            int y = Mathf.FloorToInt(me.y + 0.05f);
            for (int a = 0; a < 16; a++)
            {
                float yawA = a * 22.5f; Vector3 f = Quaternion.Euler(0f, yawA, 0f) * Vector3.forward;
                for (float d = 0.5f; d <= 6f && d < best; d += 0.5f)
                {
                    Vector3 p = me + f * d;
                    var c = new Vector3Int(Mathf.FloorToInt(p.x), y, Mathf.FloorToInt(p.z));
                    if (world.IsSolid(c) || world.IsLiquid(c)) break;   // (a wall: not this way)
                    if (!world.IsSolid(c + Vector3Int.down) && !world.IsSolid(c + Vector3Int.down * 2)) break;   // (a drop: not this way)
                    if (!world.IsSolid(c + Vector3Int.up)) { best = d; heading = yawA; break; }   // (room to stand)
                }
            }
            return best < float.MaxValue;
        }

        void Lunge()
        {
            doing = Doing.Lunging; until = Time.time + 2.5f;
            SpiderSounds.Hiss(Mouth);
        }

        // back off into the dark a few seconds (longer if you turned its bite), then stalk you again
        void Retreat()
        {
            holding = false;
            doing = Doing.BackingOff;
            until = Time.time + (parried ? R(4f, 6f) : R(2.5f, 4f));
        }

        // its bite, at the end of its strike: you, in front of it and within reach, are bitten - unless your guard meets its jaws
        void Bite()
        {
            if (!YouAt(out var you, out float d)) return;
            Vector3 me = transform.position, fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 flat = new Vector3(you.x - me.x, 0f, you.z - me.z);
            if (d > S.biteReach + 0.6f || Mathf.Abs(you.y - me.y) > 2f || (flat.sqrMagnitude > 1e-4f && Vector3.Dot(flat.normalized, fwd) < 0.4f)) return;   // (missed)
            var jaws = head != null ? head.position : me + fwd * S.biteReach + Vector3.up * 1f;
            if (Combat.ParryWith(Matrix4x4.TRS(jaws, Quaternion.Euler(0f, yaw, 0f), new Vector3(0.9f, 0.9f, 0.9f)))) { parried = true; flinchAt = Time.time; return; }
            var stats = PlayerStats.Instance;
            if (stats != null) stats.Hurt(S.biteDamage, me);
        }

        // ---- its other attacks (2026-11-07, user: "Lets work on the attacks"; chose a better bite, a pounce, and a grab and drag; danger as
        // it was). Its bite is a strike now (AnimateSpider, SpiderStrike - the same in the preview's spiderStrike): drawn back and up, fangs
        // spread wide and front legs raised, then snapped forward and down onto you as the bite lands (BiteStrike), then pulled back.
        // Pouncing: stalking or lunging at you from PounceMin .. PounceMax off (now and then - PounceChance, at most once in PounceEvery),
        // with nothing in the way and room over it, it crouches (PounceCrouch), springs, and flies an arc (PounceSpeed, higher the further)
        // to land just short of where you were. Landing within PounceHitReach of you it knocks into you (PounceDamage, unless your guard
        // meets it) and then bites, or seizes you; it can't stop or turn in the air, and a block in its way drops it there.
        // Grabbing: close enough to bite, now and then (GrabChance, at most once in GrabEvery) it seizes you in its front legs instead -
        // your guard turns it - and drags you back away from where you were, facing you, holding you GrabHold in front of it (PlayerController
        // .Pull: you go where it drags you, and can't jump); after GrabTime it bites you, still holding you, and lets go. Strike it, or
        // struggle free (Jump pressed GrabBreakPresses times), and it drops you and backs off; get pulled clear (a wall between) and it's lost you
        const float PounceMin = 2.8f, PounceMax = 6.5f, PounceChance = 0.5f, PounceEvery = 4f, PounceCrouch = 0.85f,   /* (crouched longer, deeper - was 0.45: 2026-11-12) */ PounceSpeed = 8f,
                    PounceLand = 0.3f, PounceHitReach = 1.6f, PounceDamage = 2f;
        // (only from behind you - 2026-11-12, user: "lets have it only try to grab the player from the back not the front": it's more than
        // GrabBehind degrees off the way you're looking; face it and it bites instead)
        const float GrabBehind = 110f;
        bool BehindYou()
        {
            var cam = Camera.main; if (cam == null) return false;
            Vector3 look = cam.transform.forward; look.y = 0f;
            Vector3 to = transform.position - cam.transform.position; to.y = 0f;
            if (look.sqrMagnitude < 1e-4f || to.sqrMagnitude < 1e-4f) return false;
            return Vector3.Angle(look, to) > GrabBehind;
        }
        const float GrabWind = 0.5f, GrabChance = 0.35f, GrabEvery = 6f, GrabTime = 3.5f, GrabHold = 1.25f, GrabDrag = 0.85f, GrabLetGoFar = 2.4f;
        const int GrabBreakPresses = 4;
        bool pouncing, holding; float pounceAt, pounceFly, pounceH, landAt = -9f, nextPounce, nextGrab, grabAt; int grabPresses;
        Vector3 pounceFrom, pounceTo;

        /// <summary>Springs at you (at you, d off) if it will and can - see above.</summary>
        bool TryPounce(BlockWorld world, Vector3 you, float d)
        {
            if (Time.time < nextPounce || d < PounceMin || d > PounceMax || spSq > 0.3f || airborne || climbing) return false;
            nextPounce = Time.time + 1.2f;   // (it thinks about it once in a while, not every moment)
            if (rng.NextDouble() > PounceChance) return false;
            Vector3 me = transform.position, flat = new Vector3(you.x - me.x, 0f, you.z - me.z);
            if (flat.sqrMagnitude < 0.01f || Mathf.Abs(you.y - me.y) > 1.5f) return false;
            Vector3 dir = flat.normalized, to = new Vector3(you.x, you.y, you.z) - dir * 0.9f;
            float dist = Vector3.Distance(me, to), h = 0.6f + 0.12f * dist;
            // (room for it: nothing between, and over it at the top of its arc)
            Vector3 mid = Vector3.Lerp(me, to, 0.5f) + Vector3.up * (h + S.bodyUp);
            if (!Sees(world, me + Vector3.up * S.bodyUp, mid) || !Sees(world, mid, to + Vector3.up * S.bodyUp) || SolidAt(world, mid + Vector3.up * 0.5f)) return false;
            pouncing = true; doing = Doing.Pouncing; pounceAt = Time.time; pounceFrom = me; pounceTo = to;
            pounceFly = Mathf.Clamp(dist / PounceSpeed, 0.3f, 0.75f); pounceH = h; nextPounce = Time.time + PounceEvery;
            yaw = wantYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            SpiderSounds.Hiss(Mouth);
            return true;
        }

        void PounceStep(BlockWorld world, float dt)
        {
            float t = Time.time - pounceAt;
            if (t < PounceCrouch) return;   // (crouched, gathering itself)
            float u = (t - PounceCrouch) / pounceFly;
            if (u >= 1f) { PounceLanded(); return; }
            if (leapOff) { LeapOffStep(world, u); return; }
            Vector3 p = Vector3.Lerp(pounceFrom, pounceTo, u) + Vector3.up * (4f * pounceH * u * (1f - u));
            // (a block where its body would go: it drops there)
            Vector3 b = p + Vector3.up * (S.bodyUp * 0.8f);
            if (SolidAt(world, b) || SolidAt(world, b + Vector3.up * 0.4f) || SolidAt(world, b + transform.forward * 0.6f))
            {
                pouncing = false; vy = 0f; doing = Doing.Lunging; until = Time.time + 1.5f; landAt = Time.time; ReplantFeet();
                return;
            }
            transform.position = p;
        }

        void PounceLanded()
        {
            pouncing = false; vy = 0f; landAt = Time.time; transform.position = pounceTo; ReplantFeet();
            if (leapOff) { leapOff = false; climbing = false; surfN = Vector3.up; transform.rotation = Quaternion.Euler(0f, yaw, 0f); spLastYaw = yaw; }
            SpiderSounds.Tap(pounceTo); SpiderSounds.Tap(pounceTo + transform.forward * 0.6f);
            if (!pounceAttack) { pounceAttack = true; doing = Doing.Grazing; until = Time.time + R(1f, 3f); return; }   // (only getting down: it goes on)
            if (!YouAt(out var you, out float d) || d > PounceHitReach || Mathf.Abs(you.y - pounceTo.y) > 1.5f) { doing = Doing.Lunging; until = Time.time + 1.5f; return; }   // (missed you)
            // (it lands on you - unless your guard meets it)
            var jaws = head != null ? head.position : transform.position + transform.forward * 0.7f + Vector3.up * S.bodyUp;
            if (Combat.ParryWith(Matrix4x4.TRS(jaws, Quaternion.Euler(0f, yaw, 0f), new Vector3(1.1f, 1.1f, 1.1f)))) { parried = true; flinchAt = Time.time; Retreat(); return; }
            var stats = PlayerStats.Instance;
            if (stats != null) stats.Hurt(PounceDamage, transform.position);
            if (BehindYou() && rng.NextDouble() < 0.5) StartGrab();   // (from behind only - 2026-11-12)
            else { doing = Doing.Biting; biteAt = Time.time; bit = false; parried = false; SpiderSounds.Chatter(Mouth); }
        }

        // (its feet looked up afresh - landed from a leap)
        void ReplantFeet() { if (spPlantY != null) for (int q = 0; q < spPlantY.Length; q++) { spPlantY[q] = float.NaN; spSwung[q] = false; } }

        // it seizes you in its front legs - unless your guard turns it
        void StartGrab()
        {
            nextGrab = Time.time + GrabEvery;
            var jaws = head != null ? head.position : transform.position + transform.forward * 0.7f + Vector3.up * S.bodyUp;
            if (Combat.ParryWith(Matrix4x4.TRS(jaws, Quaternion.Euler(0f, yaw, 0f), new Vector3(1f, 1f, 1f)))) { parried = true; flinchAt = Time.time; Retreat(); return; }
            // (it rears up behind you first, GrabWind, legs raised - then seizes you if you're still there: 2026-11-12)
            doing = Doing.Grabbing; holding = false; grabAt = Time.time; grabPresses = 0;
            SpiderSounds.Hiss(Mouth);
        }

        // (you, held GrabHold in front of it: dragged to there)
        void HoldYou(Vector3 you)
        {
            if (player == null) { holding = false; return; }
            Vector3 hold = transform.position + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * GrabHold;
            Vector3 pull = (hold - you) / 0.12f; pull.y = 0f;
            player.Pull(Vector3.ClampMagnitude(pull, 6f));
        }

        void GrabStep(BlockWorld world, float dt, bool seen, Vector3 you)
        {
            Vector3 me = transform.position;
            if (!seen || player == null || PlayerStats.Dead) { holding = false; Retreat(); return; }
            Vector3 flat = new Vector3(you.x - me.x, 0f, you.z - me.z);
            if (!holding)   // (rearing up, about to seize you)
            {
                yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg, 120f * dt); wantYaw = yaw;
                if (Time.time - grabAt < GrabWind) return;
                if (flat.magnitude > S.biteReach + 0.8f || Mathf.Abs(you.y - me.y) > 1.5f) { Retreat(); return; }   // (you got away)
                var jaws = head != null ? head.position : me + Vector3.up * S.bodyUp;
                if (Combat.ParryWith(Matrix4x4.TRS(jaws, Quaternion.Euler(0f, yaw, 0f), Vector3.one))) { parried = true; flinchAt = Time.time; Retreat(); return; }
                holding = true; grabAt = Time.time; SpiderSounds.Chatter(Mouth);
                return;
            }
            if (flat.magnitude > GrabLetGoFar || Mathf.Abs(you.y - me.y) > 1.5f) { holding = false; Retreat(); return; }   // (you came out of its legs)
            if (GameKeys.Pressed(GameKeys.Action.Jump) && ++grabPresses >= GrabBreakPresses) { holding = false; flinchAt = Time.time; Retreat(); return; }   // (struggled free)
            // facing you, it backs off with you - round whatever's in its way
            float toYou = Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, toYou, 90f * dt); wantYaw = yaw;
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            if (!Move(world, -fwd * (GrabDrag * dt), 1)) yaw += 70f * dt;
            HoldYou(you);
            if (Time.time - grabAt >= GrabTime) { doing = Doing.Biting; biteAt = Time.time; bit = false; parried = false; SpiderSounds.Chatter(Mouth); }   // (and now it bites, still holding you)
        }

        // ---- guarding with its legs (2026-11-07, user: "Lets have in gaurd with is legs"): close to you (GuardRange) as you wind up a swing,
        // now and then (GuardChance, thought about at most every 0.8 s) its front legs come up crossed before its face, the next pair half up,
        // its body drawn back and low, jaws spread (AnimateSpider, spGuard) - held GuardFor, longer while you keep swinging (to GuardMost).
        // Your blow meeting its guard (GuardTouches - a box of its raised legs before its face; Combat.SweepWeapon, as a Dark Player's guard):
        // stopped dead with a knock of chitin and rebounding (a jolt through it - GuardHeld) - and half the time it bites straight back. Your
        // heavy blow breaks its guard (GuardBreak): it's knocked stumbling back a block, its guard down a while, and the blow carries on into
        // it. A push meeting its guard only shoves it
        const float GuardRange = 2.8f, GuardChance = 0.45f, GuardMost = 2.5f;
        float guardUntil, guardAt, nextGuardRoll, guardOffUntil, guardJoltAt = -9f, spGuard; bool guardNext;
        // (to one side - 2026-11-07 21:11, user: "Lets have it block left or right": it reads which side your swing comes from - your
        // slashes from your right (SlashRight, UpRight, DownRight) or your left - and guards that side of itself (spGuardSide, its own x, eased:
        // the legs on that side raised high and out, the other front leg half up, turned a little to meet it, leaning away); overheads, stabs,
        // rising blows and pushes it meets with both front legs crossed. Its guard box is moved to that side, so a blow from the other side
        // gets past it)
        float spGuardSide;
        // (the new blows - overhead and poke, 2026-11-11 - come straight on: it meets them all with both front legs crossed. It read your
        // slashes' side from the old Combat till then)
        float GuardSideNow() => 0f;
        // (the new combat, 2026-11-12, user: "combat was changes so the spider needs to block the players new attacks": Left Mouse held draws a
        // blow back (BlockInteractor.Heavy01) and it lands when let go - that draw is what it sees coming; and having just been struck,
        // GuardAfterHit of the time its legs come up against the next. Blocking is done in Hit now (there's no weapon box sweep): a blow from
        // within GuardFront of its face, its guard up, is stopped - a heavy (BlockInteractor.HeavyAt this frame) breaks it)
        static BlockInteractor you8;
        static BlockInteractor YouHand()
        {
            if (you8 == null) you8 = Object.FindAnyObjectByType<BlockInteractor>();
            return you8;
        }
        static bool YouWindingUp() { var b = YouHand(); return b != null && b.Heavy01 > 0.05f; }
        static bool YouSwinging() { var b = YouHand(); return b != null && (b.Heavy01 > 0.05f || Time.time - Mathf.Max(b.HeavyAt, b.ToolLetGoAt) < 0.4f); }
        static bool HeavyBlowNow() { var b = YouHand(); return b != null && Time.time - b.HeavyAt < 0.05f; }
        const float GuardFront = 70f, GuardAfterHit = 0.4f, GuardOffAfterBreak = 2.5f, GuardBiteBack = 0.5f;
        bool GuardStops(Vector3 from)
        {
            if (!S.spider || dead || doing != Doing.Guarding || spGuard < 0.5f || Time.time < guardOffUntil) return false;
            Vector3 to = from - transform.position; to.y = 0f;
            Vector3 fwd = transform.forward; fwd.y = 0f;
            return to.sqrMagnitude > 1e-4f && fwd.sqrMagnitude > 1e-4f && Vector3.Angle(fwd, to) <= GuardFront;
        }

        // its raised legs as a box before its face
        Matrix4x4 GuardBox() => Matrix4x4.TRS(transform.position + transform.rotation * new Vector3(0.38f * spGuardSide, S.bodyUp + 0.15f, 0.85f), transform.rotation, new Vector3(1.2f - 0.35f * Mathf.Abs(spGuardSide), 1.1f, 0.55f));

        /// <summary>Does this blow (the unit box under the matrix) meet its guard - its legs raised before it? (the spider's)</summary>
        public bool GuardTouches(Matrix4x4 attack) => !dead && S.spider && doing == Doing.Guarding && spGuard > 0.5f && Time.time >= guardOffUntil && BoxHit.Overlap(attack, GuardBox());




        // ---- stumbling (2026-11-07, user: "Lets see it stumble in each drection a block"): struck on the ground, it's knocked StumbleDist
        // (a block) away from the blow (StumbleSpread either way) over StumbleTime - its body thrown ahead of its legs, tipped that way and down,
        // its legs scrambling in short quick steps to catch it (AnimateSpider) - then it comes at you (Lunge). Into something, it stops there
        const float StumbleTime = 0.55f, StumbleDist = 1f, StumbleSpread = 25f;
        float stumbleAt = -9f, stumbleWas; Vector3 stumbleDir = Vector3.back;
        // ---- bashed (2026-11-16 17:36, user: "lets make a bash/push from blocking"): your guard shoved into it (Combat's bash) - whatever it was
        // at is broken off. The spider stumbles a block back, its legs scrambling (as struck), and its raised legs are knocked down a while; the
        // bear's carried dist back over BashTime and backs off from you (as if you'd turned its blow); a grazing beast's carried back and runs
        const float BashTime = 0.35f;
        float bashAt = -9f, bashWas, bashDist; Vector3 bashDir = Vector3.back;
        /// <summary>Shoved by your guard from <paramref name="from"/>, <paramref name="dist"/> blocks: true if it was (not on a wall, a ceiling, its
        /// thread or in a leap).</summary>
        public bool Bash(Vector3 from, float dist)
        {
            if (dead) return false;
            if (S.spider)
            {
                if (climbing || pouncing || dangling) return false;
                if (holding) holding = false;   // (it lets you go)
                if (doing == Doing.Guarding) guardOffUntil = Time.time + GuardOffAfterBreak;
                guardJoltAt = Time.time; flinchAt = Time.time;
                StartStumble(from);
                return true;
            }
            if (S.territorial) { flinchAt = Time.time; parried = true; BackOff(from, true); }
            else Hit(from, 0f);   // (a push: it flinches and runs, its herd with it)
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            bashDir = away.normalized; bashAt = Time.time; bashWas = 0f; bashDist = dist;
            return true;
        }
        void BashStep(BlockWorld world)
        {
            float pr = Sm((Time.time - bashAt) / BashTime);
            if (!Move(world, bashDir * ((pr - bashWas) * bashDist), 1)) bashAt = -9f;   // (into something: it stops there)
            bashWas = pr;
        }

        void StartStumble(Vector3 from)
        {
            Vector3 away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            stumbleDir = Quaternion.Euler(0f, R(-StumbleSpread, StumbleSpread), 0f) * away.normalized;
            doing = Doing.Stumbling; stumbleAt = Time.time; stumbleWas = 0f;
        }

        // ---- dangling on a thread (2026-11-07, user: "Lets see the dangle down from above on a string"): on a ceiling with you nearly under
        // it (within DangleNear across, well below), or now and then while it waits up there (DangleChance), it lets itself down head first on a
        // line of silk from its spinnerets - its thread (Silk) from where it hung on the ceiling (danAnchor), its spinnerets kept at the thread's
        // end (HangFromThread), its legs drawn up and twitching (AirFeet), slowly turning. Hunting, it goes down till it hangs DangleOver over
        // you, turning to you; and once you're right under it (DropNear across) it lets go and drops onto you, turning over as it falls (as its
        // leap off a ceiling - LeapOffStep), and bites or seizes you. Waiting, it hangs DangleHang down a while. Struck, it drops; lost you, or
        // its time up, it climbs back up its thread onto the ceiling. Something below it, it goes no lower
        const float DangleNear = 2.5f, DangleOver = 2.3f, DangleChance = 0.05f, DropNear = 1.6f, DangleDown = 0.9f, DangleUp = 1.4f;
        static readonly Vector2 DangleHang = new Vector2(1.5f, 3f);
        bool dangling, danRising; Vector3 danAnchor; float danLen, danWant, danUntil, danAt, danYaw, spDangle; Transform spinT;

        /// <summary>Lets itself down on a thread from the ceiling it's on (hunting: over you); false if there's no room below.</summary>
        bool StartDangle(BlockWorld world, bool hunting)
        {
            if (!climbing || surfN.y > -0.5f || spinT == null || Time.time < nextLeap) return false;
            Vector3 me = transform.position;
            for (float a = 0.4f; a <= 2.6f; a += 0.45f) if (SolidAt(world, me + Vector3.down * a)) return false;   // (no room under it)
            nextLeap = Time.time + 2f;
            dangling = true; climbing = false; danRising = false; danAnchor = me; danLen = 0.25f; danAt = Time.time;
            danWant = R(DangleHang.x, DangleHang.y); danUntil = Time.time + (hunting ? R(8f, 14f) : R(6f, 12f));
            danYaw = yaw; doing = hunting ? Doing.Stalking : Doing.Dangling;
            spLastPosSet = false;
            return true;
        }

        void DangleStep(BlockWorld world, float dt)
        {
            var s = S;
            bool seen = YouAt(out var you, out float flat);
            Vector3 end = danAnchor + Vector3.down * danLen;
            bool near = seen && Vector3.Distance(you, end) < s.notice && SpiderSees(world, end + Vector3.down * 0.3f, Vector3.down, Quaternion.Euler(0f, danYaw, 0f) * Vector3.forward, DangleVisionHalf, you);
            if (near) { lastSeen = you; until = Time.time + R(6f, 10f); if (doing != Doing.Stalking) doing = Doing.Stalking; }
            bool hunting = near || (doing == Doing.Stalking && Time.time < until);
            float floorY = GroundUnder(world, end + Vector3.down * 0.5f);
            float most = floorY > -998f ? danAnchor.y - (floorY + 2.0f) : danWant;   // (its body kept up off whatever's below)
            float want = danRising ? 0f : hunting && seen ? danAnchor.y - (you.y + DangleOver) : danWant;
            want = Mathf.Clamp(want, 0.25f, Mathf.Max(0.25f, most));
            if (SolidAt(world, end + Vector3.down * 1.6f)) want = Mathf.Min(want, danLen);   // (something just below it: no lower)
            danLen = Mathf.MoveTowards(danLen, want, (danRising ? DangleUp : DangleDown) * dt);
            // turning: slowly round, or to you
            if (hunting && seen) danYaw = Mathf.MoveTowardsAngle(danYaw, Mathf.Atan2(you.x - danAnchor.x, you.z - danAnchor.z) * Mathf.Rad2Deg, 40f * dt);
            else danYaw += 12f * dt;
            float t = Time.time;
            var hang = Quaternion.Euler(0f, danYaw + 180f, 0f) * Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(Mathf.Sin(t * 1.3f) * 3.5f, 0f, Mathf.Sin(t * 0.9f) * 3f);
            transform.rotation = Quaternion.Slerp(transform.rotation, hang, 1f - Mathf.Exp(-5f * dt));
            yaw = danYaw;
            // right over you, hanging there: it lets go onto you
            if (near && !danRising && Time.time - danAt > 1f && new Vector2(you.x - end.x, you.z - end.z).magnitude < DropNear && Mathf.Abs(danLen - want) < 0.3f) { DropFromThread(true); return; }
            if (!danRising && Time.time >= danUntil && !near) danRising = true;   // (time's up, and you're not here: back up)
            if (danRising && danLen <= 0.26f)   // (back up on the ceiling)
            {
                dangling = false; Silk(false, default, default);
                climbing = true; surfN = Vector3.down; climbFwd = Quaternion.Euler(0f, danYaw, 0f) * Vector3.forward;
                spSnap += transform.position - danAnchor; transform.position = danAnchor;
                doing = Doing.Walking; climbUntil = Time.time + R(ClimbStay.x, ClimbStay.y) * 0.5f; spGoingDown = false; spLastPosSet = false;   // (up there a good while yet - 2026-11-10)
            }
        }

        // (its spinnerets at its thread's end, its thread drawn - after it's posed)
        void HangFromThread()
        {
            if (!dangling || spinT == null) return;
            Vector3 end = danAnchor + Vector3.down * danLen;
            transform.position += end - spinT.position;
            Silk(true, danAnchor, end);
        }

        /// <summary>Lets go of its thread - onto you (attack), or just down under it.</summary>
        void DropFromThread(bool attack)
        {
            var world = BlockWorld.Instance;
            dangling = false; Silk(false, default, default);
            if (world == null || body == null) return;
            Vector3 b0 = body.position, land;
            Vector3 dirF = Quaternion.Euler(0f, danYaw, 0f) * Vector3.forward;
            if (attack && YouAt(out var you, out float flat))
            {
                Vector3 f = new Vector3(you.x - b0.x, 0f, you.z - b0.z);
                if (f.sqrMagnitude > 0.01f) dirF = f.normalized;
                land = new Vector3(you.x, b0.y, you.z) - dirF * 0.9f;
            }
            else land = new Vector3(b0.x, b0.y, b0.z);
            float g = GroundUnder(world, land);
            if (g < -998f) return;   // (nothing under it: Settle lets it fall)
            land.y = g;
            pouncing = true; leapOff = true; leapCeil = true; leapHump = 0f; pounceAttack = attack; doing = Doing.Pouncing;
            pounceAt = Time.time - PounceCrouch;   // (no crouch: it just lets go)
            leapFromRot = transform.rotation; pounceFrom = transform.position; pounceTo = land;
            leapBody0 = b0; leapBody1 = land + Vector3.up * S.bodyUp;
            pounceFly = Mathf.Clamp(Mathf.Sqrt(2f * Mathf.Max(0.3f, b0.y - leapBody1.y) / 22f) + 0.1f, 0.35f, 0.9f);
            yaw = wantYaw = Mathf.Atan2(dirF.x, dirF.z) * Mathf.Rad2Deg;
            if (attack) SpiderSounds.Hiss(Mouth);
        }

        // its thread: a fine pale line (made the first time it's wanted)
        LineRenderer silk; static Material silkMat;
        void Silk(bool on, Vector3 from, Vector3 to)
        {
            if (silk == null)
            {
                if (!on) return;
                silk = gameObject.AddComponent<LineRenderer>();
                silk.positionCount = 2; silk.useWorldSpace = true; silk.startWidth = silk.endWidth = 0.015f;
                silk.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; silk.receiveShadows = false;
                if (silkMat == null) { var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"); if (sh != null) silkMat = new Material(sh) { name = "Spider Silk" }; }
                if (silkMat != null) silk.sharedMaterial = silkMat;
                silk.startColor = silk.endColor = new Color(0.86f, 0.85f, 0.8f, 0.55f);
            }
            silk.enabled = on;
            if (on) { silk.SetPosition(0, from); silk.SetPosition(1, to); }
        }

        // ---- leaping down off a wall or a ceiling (2026-11-07, user: "Lets see the jump from walls and ceiling down to get around or attack"):
        // hunting, on a wall or a ceiling with you below it (within LeapAttack, in sight - and, if you're looking at it, only once you're close),
        // it springs off at you - crouched against the face, then out and down, turning over in the air to land on its feet facing you, just
        // short of you (as a pounce - PounceLanded: it knocks into you, then bites or seizes you). Off a ceiling it drops clear first and then
        // turns over (else its legs would sweep the ceiling); off a wall it pushes out in a low arc. Done hanging about up there it leaps down
        // to the floor a little way out to get round (LeapOut), instead of dropping or walking down. A block in its way drops it there
        const float LeapAttack = 6.5f, LeapMax = 8f, LeapOut = 2.5f;
        bool leapOff, leapCeil, pounceAttack = true; float leapHump, nextLeap; Quaternion leapFromRot; Vector3 leapBody0, leapBody1;

        /// <summary>Leaps off the wall or ceiling it's on, down to target's floor (attack: at you, landing just short); false if it can't.</summary>
        bool TryLeapDown(BlockWorld world, Vector3 target, bool attack)
        {
            if (!climbing || pouncing || surfN.y > 0.5f || Time.time < nextLeap) return false;
            nextLeap = Time.time + 0.6f;
            Vector3 me = transform.position, body0 = me + surfN * S.bodyUp;
            Vector3 flat = target - body0; flat.y = 0f;
            Vector3 dirF = flat.sqrMagnitude > 0.01f ? flat.normalized : new Vector3(surfN.x, 0f, surfN.z).normalized;
            if (dirF.sqrMagnitude < 0.5f) dirF = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            Vector3 land = attack ? target - dirF * 0.9f : target;
            float g = GroundUnder(world, land + Vector3.up * 0.5f);
            if (g < -998f) return false;
            land.y = g;
            if (SolidAt(world, land + Vector3.up * 0.5f) || SolidAt(world, land + Vector3.up * 1.2f)) return false;   // (no room to land)
            Vector3 body1 = land + Vector3.up * S.bodyUp;
            float dist = Vector3.Distance(body0, body1);
            if (dist > LeapMax || dist < 1.2f || !Sees(world, body0, body1)) return false;
            pouncing = true; leapOff = true; pounceAttack = attack; doing = Doing.Pouncing; pounceAt = Time.time;
            leapCeil = surfN.y < -0.5f; leapHump = leapCeil ? 0f : 0.35f;
            pounceFrom = me; pounceTo = land; leapBody0 = body0; leapBody1 = body1;
            pounceFly = Mathf.Clamp(dist / PounceSpeed, 0.45f, 0.8f); nextPounce = Time.time + PounceEvery;
            yaw = wantYaw = Mathf.Atan2(dirF.x, dirF.z) * Mathf.Rad2Deg;   // (how it'll land facing)
            if (attack) SpiderSounds.Hiss(Mouth);
            return true;
        }

        // down to the floor a little way out from where it is, to get round
        bool LeapToFloor(BlockWorld world)
        {
            Vector3 me = transform.position, out1 = Mathf.Abs(surfN.y) < 0.5f ? new Vector3(surfN.x, 0f, surfN.z) : new Vector3(climbFwd.x, 0f, climbFwd.z);
            if (out1.sqrMagnitude < 0.01f) return false;
            return TryLeapDown(world, me + out1.normalized * LeapOut + surfN * 0.6f, false);
        }

        // in the air off the face: its body's middle along the way, turning over to its feet (its root under its body by its own up)
        void LeapOffStep(BlockWorld world, float u)
        {
            if (climbing) { climbing = false; leapFromRot = transform.rotation; surfN = Vector3.up; }   // (off)
            float e = leapCeil ? Sm((u - 0.2f) / 0.7f) : Sm(Mathf.Min(1f, u * 1.4f));
            Quaternion q = Quaternion.Slerp(leapFromRot, Quaternion.Euler(0f, yaw, 0f), e);
            Vector3 b = Vector3.Lerp(leapBody0, leapBody1, u);
            b.y = Mathf.Lerp(leapBody0.y, leapBody1.y, leapCeil ? Mathf.Pow(u, 1.5f) : u) + 4f * leapHump * u * (1f - u);
            if (u > 0.15f && (SolidAt(world, b) || SolidAt(world, b + q * Vector3.forward * 0.6f)))   // (a block in its way: it drops there)
            {
                pouncing = false; leapOff = false; vy = 0f; landAt = Time.time; ReplantFeet(); spUnwindUntil = Time.time + 1.5f;
                doing = pounceAttack ? Doing.Lunging : Doing.Grazing; until = Time.time + 1.5f; pounceAttack = true;
                return;
            }
            transform.rotation = q;
            transform.position = b - q * Vector3.up * S.bodyUp;
        }

        // its bite as a strike, tb seconds into it (see above): false outside it
        // (its feet kept where they are on the ground, and the strike swung in from its left or right - side -1 / 1, picked afresh each
        // bite: drawn back off to that side (dx; its +x its left), turned a little back in (yaw), leaning out (roll), then swept across -
        // 2026-11-07, user: "Lets keep the feet on the ground for bite and have from left or right for it")
        // (wind 0.55, was 0.24 - drawn back further (StBack, StUp, StSideOut, StOpen were 0.2, 16, 0.26, 52) and quivering in its last
        // StQuiver of it; hit 0.12 after, the same snap - 2026-11-12)
        const float StQuiver = 0.45f, StQuiverAmt = 0.018f;
        const float StWind = 0.55f, StHit = 0.67f, StEnd = 1.0f, StBack = 0.3f, StReach = 0.75f,   // (0.34 till 20:05, user: "It needs to hit the player so have it go forward some more": its fangs now reach ~1.4 ahead, into you at its biteReach)
                    StDrop = 0.12f, StUp = 24f, StDown = 12f, StOpen = 60f,
                    StSideOut = 0.32f, StSideOver = 0.08f, StTurnIn = 9f, StTurnOver = 6f, StLean = 7f;
        static float Sm(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        static bool SpiderStrike(float tb, float side, out float dz, out float dy, out float dp, out float jaw, out float dx, out float yawOff, out float roll)
        {
            dz = dy = dp = jaw = dx = yawOff = roll = 0f;
            float sd = side < 0f ? -1f : 1f;
            if (tb < 0f || tb >= StEnd) return false;
            if (tb < StWind)
            {
                float k = Sm(tb / (StWind * (1f - StQuiver))), qv = Sm((tb / StWind - (1f - StQuiver)) / StQuiver * 3f);   // (drawn back, then held there quivering)
                dz = -StBack * k + StQuiverAmt * qv * Mathf.Sin(tb * 71f); dy = 0.04f * k + StQuiverAmt * 0.6f * qv * Mathf.Sin(tb * 53f + 1f);
                dp = -StUp * k; jaw = StOpen * k + 5f * qv * Mathf.Sin(tb * 47f); dx = StSideOut * sd * k; yawOff = -StTurnIn * sd * k; roll = -StLean * sd * k;
                return true;
            }
            if (tb < StHit)
            {
                float k = Sm((tb - StWind) / (StHit - StWind));
                dz = Mathf.Lerp(-StBack, StReach, k); dy = Mathf.Lerp(0.04f, -StDrop, k); dp = Mathf.Lerp(-StUp, StDown, k); jaw = Mathf.Lerp(StOpen, -6f, k);
                dx = Mathf.Lerp(StSideOut * sd, -StSideOver * sd, k); yawOff = Mathf.Lerp(-StTurnIn * sd, StTurnOver * sd, k); roll = Mathf.Lerp(-StLean * sd, StLean * 0.4f * sd, k);
                return true;
            }
            float k3 = Sm((tb - StHit) / (StEnd - StHit));
            dz = StReach * (1f - k3); dy = -StDrop * (1f - k3); dp = StDown * (1f - k3); jaw = (-6f + Mathf.Sin(tb * 40f) * 6f) * (1f - k3);
            dx = -StSideOver * sd * (1f - k3); yawOff = StTurnOver * sd * (1f - k3); roll = StLean * 0.4f * sd * (1f - k3);
            return true;
        }
        // its feet in the air, leaping (its own frame, from its home and its body's height): front reaching ahead, hind trailing
        static readonly Vector3[] AirFeet = { new Vector3(0.8f, -0.42f, 0.6f), new Vector3(0.85f, -0.72f, 0.22f), new Vector3(0.85f, -0.78f, -0.1f), new Vector3(0.8f, -0.62f, -0.42f) };
        float spGrab, stDz, stDy, stDp, stJaw, stDx, stYaw, stRoll, spBiteSeen = -99f, spBiteSide = 1f;

        // ---- climbing (2026-11-07, user: "Lets see him go up and down hill and walking on walls and celling"): it walks up walls and
        // across ceilings upside down as easily as the floor - its up the surface's normal (surfN, always along an axis: a block's face),
        // its forward along it (climbFwd), its frame turned to them eased over ClimbTurnEase (Update). It goes on crawling (ClimbStep):
        // a block ahead at its body's height (a wall rising from the floor, a ceiling over a wall, a wall from a ceiling, the floor at the
        // foot of a wall) and it turns onto that face - its forward its old up; past the edge of what it's on (the top of a wall, a ledge)
        // and it goes over and round onto the face beyond - its forward its old down. Each move its root jumps to the new face; the jump
        // is eased out of its look (spSnap). Back onto a floor it walks as before (climbing over).
        // Hunting, it goes up a wall in its way, or when you're up above it (ClimbIfAbove); wandering, now and then up a wall it meets
        // (ClimbWanderChance), to hang on the ceiling a while. On a wall or a ceiling it comes the shortest way across toward you, and
        // freezes there when you look at it as it does on the ground; on a ceiling over you (within DropReach across, DropBelow under)
        // it lets go and drops onto you, lunging. Done hanging about it walks down the wall, or drops from the ceiling. Killed, or what
        // it holds broken, or stuck, it lets go and falls (LetGo)
        const float ClimbTurnEase = 7f, ClimbIfAbove = 2.5f, ClimbWanderChance = 1f,   // (was 0.35, then 0.8 - every wall it walks into it goes up, 2026-11-10)
                     DropReach = 1.3f, DropBelow = 7f, ClimbSnapEase = 6f;
        bool climbing; Vector3 surfN = Vector3.up, climbFwd = Vector3.forward, spSnap; float climbUntil, climbStuck, spUnwindUntil; bool spGoingDown;

        static bool SolidAt(BlockWorld world, Vector3 p) => world.IsSolid(Vector3Int.FloorToInt(p));
        // (the axis nearest v, as a unit vector)
        static Vector3 AxisOf(Vector3 v)
        {
            float ax = Mathf.Abs(v.x), ay = Mathf.Abs(v.y), az = Mathf.Abs(v.z);
            if (ax >= ay && ax >= az) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
            if (ay >= az) return new Vector3(0f, Mathf.Sign(v.y), 0f);
            return new Vector3(0f, 0f, Mathf.Sign(v.z));
        }
        static int AxisIndex(Vector3 a) => Mathf.Abs(a.x) > 0.5f ? 0 : Mathf.Abs(a.y) > 0.5f ? 1 : 2;

        /// <summary>Up the wall ahead (heading, degrees) - a wall two blocks high or more, close in front - for a while (for, seconds,
        /// before it comes down if it's not hunting you). False if there's no wall, or it's squeezed in a tunnel.</summary>
        bool TryClimb(BlockWorld world, float heading, float forSec)
        {
            if (spSq > 0.3f || airborne) return false;
            Vector3 me = transform.position, f = AxisOf(Quaternion.Euler(0f, heading, 0f) * Vector3.forward);
            bool wall = false;
            for (float a = 0.6f; a <= 1.3f && !wall; a += 0.35f) wall = SolidAt(world, me + f * a + Vector3.up * 0.5f) && SolidAt(world, me + f * a + Vector3.up * 1.5f);
            if (!wall) return false;
            climbing = true; surfN = Vector3.up; climbFwd = f; climbUntil = Time.time + forSec; climbStuck = 0f; spGoingDown = false;
            if (float.IsNaN(spBodyY)) spBodyY = me.y + S.bodyUp;
            return true;
        }

        // onto a new face: its up nn, its forward nf, its root at np - the jump eased out of its look
        void OntoFace(Vector3 nn, Vector3 nf, Vector3 np)
        {
            spSnap += transform.position - np;
            transform.position = np; surfN = nn; climbFwd = nf;
            if (nn.y > 0.5f)   // (back on a floor: walking again)
            {
                climbing = false; vy = 0f; spUnwindUntil = Time.time + 1.5f;
                yaw = Mathf.Atan2(nf.x, nf.z) * Mathf.Rad2Deg; wantYaw = yaw; spLastYaw = yaw;
            }
        }

        /// <summary>It lets go of the wall or ceiling it's on: out from it, upright, and falls (Settle).</summary>
        void LetGo()
        {
            var world = BlockWorld.Instance;
            if (!climbing) return;
            climbing = false; spUnwindUntil = Time.time + 1.5f; vy = 0f;
            Vector3 me = transform.position, n = surfN, h = new Vector3(climbFwd.x, 0f, climbFwd.z);
            if (h.sqrMagnitude < 0.01f) h = new Vector3(n.x, 0f, n.z);
            if (h.sqrMagnitude > 0.01f) { yaw = Mathf.Atan2(h.x, h.z) * Mathf.Rad2Deg; wantYaw = yaw; spLastYaw = yaw; }
            // (its body where it was: its root that far out from the face it held, and under its body - as far as there's room)
            Vector3 np = me;
            float up = S.bodyUp;
            if (n.y < -0.5f) np = me + Vector3.down * Mathf.Min(2f * up, Room(world, me + Vector3.down * 0.05f, Vector3.down, 2f * up));
            else if (n.y < 0.5f) np = me + n * Mathf.Min(up, Room(world, me + Vector3.up * 0.5f, n, up)) + Vector3.down * Mathf.Min(up, Room(world, me, Vector3.down, up));
            spSnap += me - np;
            transform.position = np; surfN = Vector3.up;
        }
        // (how far from p along dir before a solid block, up to max)
        static float Room(BlockWorld world, Vector3 p, Vector3 dir, float max)
        {
            if (world == null) return max;
            for (float a = 0.1f; a <= max; a += 0.1f) if (SolidAt(world, p + dir * a)) return Mathf.Max(0f, a - 0.1f);
            return max;
        }

        // a step across the surface it's on, toward want (world): false if it can't go on
        bool ClimbStep(BlockWorld world, float dt, Vector3 want, float speed)
        {
            Vector3 n = surfN, d = want - n * Vector3.Dot(want, n);
            if (d.sqrMagnitude < 1e-4f) d = climbFwd;
            d.Normalize();
            climbFwd = Vector3.RotateTowards(climbFwd, d, 160f * Mathf.Deg2Rad * dt, 0f);
            climbFwd = (climbFwd - n * Vector3.Dot(climbFwd, n)).normalized;
            if (climbFwd.sqrMagnitude < 0.5f) climbFwd = AxisOf(d);
            Vector3 me = transform.position, f = climbFwd, fa = AxisOf(f);
            int k = AxisIndex(fa);
            // a block ahead at its body's height: onto its face
            for (int j = 0; j < 2; j++)
            {
                Vector3 probe = me + n * (j == 0 ? 0.5f : 1.2f) + fa * 0.9f;
                if (!SolidAt(world, probe)) continue;
                var cell = Vector3Int.FloorToInt(probe);
                float plane = fa[k] > 0f ? cell[k] : cell[k] + 1f;
                Vector3 np = me + n * 0.5f; np[k] = plane;
                OntoFace(-fa, n, np);
                return true;
            }
            float step = speed * dt;
            Vector3 ahead = me + f * step;
            // past the edge of what it's on: over and round onto the face beyond
            if (!SolidAt(world, ahead - n * 0.3f) && !SolidAt(world, ahead + fa * 0.3f - n * 0.3f))
            {
                var cell = Vector3Int.FloorToInt(me - n * 0.3f);
                if (!world.IsSolid(cell)) return false;   // (nothing under it at all - LetGo, from ThinkClimb)
                float plane = fa[k] > 0f ? cell[k] + 1f : cell[k];
                Vector3 np = me - n * 0.5f; np[k] = plane;
                if (SolidAt(world, np + fa * 0.5f)) return false;
                OntoFace(fa, -n, np);
                return true;
            }
            if (SolidAt(world, ahead + n * 0.5f)) return false;
            transform.position = ahead; moved += step;
            return true;
        }

        // on a wall or a ceiling: after you, or hanging about, or coming down
        void ThinkClimb(BlockWorld world, float dt)
        {
            var s = S;
            Vector3 me = transform.position, mid = me + surfN * s.bodyUp;
            if (!SolidAt(world, me - surfN * 0.3f)) { LetGo(); return; }   // (what it held is gone)
            if (doing == Doing.Fleeing) { LetGo(); return; }   // (hurt: it drops and runs)
            bool seen = YouAt(out var you, out float flat);
            float d = seen ? Vector3.Distance(you, me) : float.MaxValue;
            bool near = seen && d < s.notice && SpiderSees(world, mid + transform.forward * VisionEyeAhead, transform.forward, transform.up, VisionHalf, you);
            if (near) { lastSeen = you; until = Time.time + R(6f, 10f); }
            bool hunting = near || ((doing == Doing.Stalking || doing == Doing.Lunging || doing == Doing.Frozen) && Time.time < until);
            Vector3 want; float speed;
            if (hunting)
            {
                if (doing != Doing.Lunging && doing != Doing.Frozen) doing = Doing.Stalking;
                Vector3 to = lastSeen + Vector3.up * 1.0f - me;
                // on the ceiling over you: it lets go, down onto you
                // (you nearly under it, well below: it lets itself down on a thread over you)
                if (near && surfN.y < -0.5f && me.y - you.y > DangleOver + 0.5f && new Vector2(you.x - me.x, you.z - me.z).magnitude < DangleNear && StartDangle(world, true)) return;
                // (you below it, close enough: it leaps off at you - looked at, only once you're near)
                if (near && you.y < me.y - 0.5f && d < LeapAttack && TryLeapDown(world, you, true)) return;
                if (near && surfN.y < -0.5f && new Vector2(to.x, to.z).magnitude < DropReach && me.y - you.y < DropBelow) { LetGo(); Lunge(); return; }   // (no room to leap: it drops)
                // (it no longer stops dead when you look at it - 2026-11-09; close, it chatters as it comes)
                if (doing == Doing.Frozen) doing = Doing.Stalking;
                if (near && d < s.lungeAt && Time.time >= nextChatter) { nextChatter = Time.time + R(2.5f, 4.5f); SpiderSounds.Chatter(Mouth); }
                want = to; speed = d < s.lungeAt ? s.lunge * 0.6f : s.stalk * 1.4f;
            }
            else
            {
                if (doing != Doing.Walking && doing != Doing.Grazing) doing = Doing.Walking;
                speed = s.walk;
                if (Time.time >= climbUntil && !spGoingDown && !(spGoingDown = rng.NextDouble() >= StayUpChance))
                {
                    // (done here, but it'd rather stay up: off a new way across the ceiling, or on up/along the wall - 2026-11-10)
                    climbUntil = Time.time + R(StayMore.x, StayMore.y);
                    Vector3 side = Vector3.Cross(surfN, Vector3.up); if (side.sqrMagnitude < 0.1f) side = Vector3.right;
                    Vector3 side2 = Vector3.Cross(surfN, side.normalized);
                    Vector3[] ways = { side.normalized, -side.normalized, side2, -side2 };
                    climbFwd = AxisOf(ways[surfN.y < -0.5f ? rng.Next(4) : rng.Next(2)]);   // (on a wall: along it - it goes on up to the ceiling anyway)
                    doing = Doing.Walking;
                    want = Mathf.Abs(surfN.y) < 0.5f ? Vector3.up : climbFwd;
                }
                else if (Time.time >= climbUntil)   // (done: down the wall, or it drops from the ceiling)
                {
                    if (LeapToFloor(world)) return;   // (leaps down to the floor a little way out)
                    if (surfN.y < -0.5f) { LetGo(); return; }
                    want = Vector3.down;
                }
                else if (surfN.y < -0.5f && doing == Doing.Walking && rng.NextDouble() < dt * 0.25f) { doing = Doing.Grazing; return; }   // (up on the ceiling: it waits)
                else if (doing == Doing.Grazing) { if (surfN.y < -0.5f && rng.NextDouble() < dt * DangleChance) StartDangle(world, false); return; }   // (waiting on the ceiling: now and then it lets itself down a way, and hangs)
                else want = Mathf.Abs(surfN.y) < 0.5f ? Vector3.up : climbFwd;   // (up the wall to the ceiling, then across it)
            }
            if (ClimbStep(world, dt, want, speed)) climbStuck = 0f;
            else if ((climbStuck += dt) > 1.5f) LetGo();   // (stuck: it lets go)
        }

        // a ray from 'from' along dir (up to dir's length times far): the first solid block's surface it meets
        static bool CastSolid(BlockWorld world, Vector3 from, Vector3 dir, float far, out Vector3 hit)
        {
            hit = default;
            if (world == null || SolidAt(world, from)) return false;
            float len = dir.magnitude * far; if (len < 1e-4f) return false;
            Vector3 u = dir / dir.magnitude; float a = 0f;
            for (float b = 0.1f; b <= len + 0.05f; b += 0.1f)
            {
                if (!SolidAt(world, from + u * b)) { a = b; continue; }
                for (int i = 0; i < 6; i++) { float m = (a + b) * 0.5f; if (SolidAt(world, from + u * m)) b = m; else a = m; }
                hit = from + u * b; return true;
            }
            return false;
        }
        // on a wall or a ceiling (or turning over a corner): the surface under a point of its frame (local, on its plane) - out from its
        // body through the point, onto whatever it meets; else straight down from over it, its own down. In its frame (local); the point
        // itself if there's nothing
        // Nothing there - past an edge, over a lip a block thin (2026-11-07 23:07, user: "Lets make it look better"): a foot (k, its leg)
        // feels round the edge - from a little off where it wanted, back along its way toward its body (the top of a thin lip beyond its
        // edge, the underside behind it) - and else sweeps from where it wanted down under its body and round behind, taking the nearest
        // hold to where it wanted that its leg can reach (FootReach from its hip), so it wraps over the edge instead of hanging in the air
        const float FootReach = 2.7f;
        // Each foot on a wall or ceiling held where it was set down (spSHold) for as long as it's down, and swung through the air from there
        // to its next hold (spSAim, eased toward, settled for the last of its swing) along a curve out past both faces - not looked up afresh
        // every frame, which threw its feet from face to face as it turned a corner or went over a lip (2026-11-07 23:13, user: "The legs wig
        // out"). Its body gone on so that its leg would go through the rock to a hold, it steps that foot quickly (QuickStep) to one it can reach
        const float LegYawRate = 300f, SurfGap = 2.4f;
        const float QuickStep = 0.22f, HoldSlack = 0.3f, HoldNear = 0.75f, HoldStray = 1.3f, MinHold = 0.9f;
        Vector3[] spSHold, spSFrom, spSAim, spSUp, spSQFrom, spSQUp; bool[] spSHas, spSSwing; float[] spSQAt, spYawW, spRaise;
        Vector3[] spSLast;
        Vector3 SurfaceFoot(BlockWorld world, int k, Vector3 aim, float ph, bool moving, float dt, float t)
        {
            if (spSLast == null || spSLast.Length != hipList.Count) spSLast = new Vector3[hipList.Count];
            Vector3 w8 = SurfaceFoot0(world, k, aim, ph, moving, dt, t);
            spSLast[k] = w8;   // (where the foot is now - a swing or a quick step begun mid-step starts from here, not with a jump)
            return w8;
        }
        Vector3 SurfaceFoot0(BlockWorld world, int k, Vector3 aim, float ph, bool moving, float dt, float t)
        {
            int n = hipList.Count;
            if (spSHold == null || spSHold.Length != n)
            {
                spSHold = new Vector3[n]; spSFrom = new Vector3[n]; spSAim = new Vector3[n]; spSUp = new Vector3[n]; spSQFrom = new Vector3[n]; spSQUp = new Vector3[n];
                spSHas = new bool[n]; spSSwing = new bool[n]; spSQAt = new float[n];
                for (int q = 0; q < n; q++) spSQAt[q] = float.NaN;
            }
            Vector3 hipW = hipList[k].position, upW = transform.up;
            if (!spSHas[k] || Vector3.Distance(spSHold[k], hipW) > SpL1 + SpTib + SpMet + 0.3f)   // (just come onto a face, or left behind: set down afresh)
            { spSHold[k] = aim; spSAim[k] = aim; spSHas[k] = true; spSSwing[k] = false; spSQAt[k] = float.NaN; }
            float ease = 1f - Mathf.Exp(-14f * dt), easeSwing = 1f - Mathf.Exp(-SwingAimRate * dt);
            if (ph < Swing8 && spWalk > 0.05f && moving)
            {
                if (!spSSwing[k]) { spSSwing[k] = true; spSFrom[k] = spSHas[k] && spSLast[k] != Vector3.zero ? spSLast[k] : spSHold[k]; spSAim[k] = aim; spSUp[k] = upW; spSQAt[k] = float.NaN; }
                float u = ph / Swing8;
                if (u < 0.6f) spSAim[k] = Vector3.Lerp(spSAim[k], aim, easeSwing);
                Vector3 sideW = transform.right * Mathf.Sign(transform.InverseTransformPoint(hipW).x);
                return SwingArc(spSFrom[k], spSAim[k], spSUp[k], upW, u * u * (3f - 2f * u), hipW, sideW);
            }
            if (spSSwing[k]) { spSSwing[k] = false; spSHold[k] = spSAim[k]; }
            if (float.IsNaN(spSQAt[k]))
            {
                Vector3 toH = spSHold[k] - hipW; float dH = toH.magnitude, dAim = Vector3.Distance(aim, spSHold[k]);
                // (also re-set, quickly, a foot left too far out (stretched), drawn in under its hip (cramped), or strayed well off where it
                // should be - on a wall or ceiling its legs were left all scrunched up, and others strung out far: 2026-11-09 19:23)
                bool blocked = dH > 0.2f && CastSolid(world, hipW, toH / dH, dH - 0.2f, out _);
                bool off = dH > SpL1 + SpTib + SpMet - HoldSlack || dH < HoldNear || dAim > HoldStray;
                if (dAim > 0.2f && (blocked || off)) { spSQAt[k] = t; spSQFrom[k] = spSLast[k] != Vector3.zero ? spSLast[k] : spSHold[k]; spSQUp[k] = upW; }
            }
            if (!float.IsNaN(spSQAt[k]))
            {
                float u = Mathf.Min(1f, (t - spSQAt[k]) / QuickStep);
                if (u < 0.6f) spSHold[k] = Vector3.Lerp(spSHold[k], aim, ease);
                Vector3 w = SwingArc(spSQFrom[k], spSHold[k], spSQUp[k], upW, u * u * (3f - 2f * u));
                if (u >= 1f) spSQAt[k] = float.NaN;
                return w;
            }
            return spSHold[k];
        }
        // (from a to b along a curve out past the faces they're on - through a point out from both its ups at lift-off and now, more for a
        // longer reach and for one round a corner)
        // (a swing - not a quick step - is also taken round wide of its hip (given hip), not in under it: its knee jerked up as the foot went
        // close by under it, now its feet swing further ahead - 2026-11-12; SwingAimRate eased gentler, was 14)
        const float SwingAimRate = 7f;
        static Vector3 SwingArc(Vector3 a, Vector3 b, Vector3 up0, Vector3 up1, float k, Vector3? hip = null, Vector3 side = default)
        {
            Vector3 upM = up0 + up1; upM = upM.sqrMagnitude < 1e-4f ? up1 : upM.normalized;
            float span = Vector3.Distance(a, b);
            Vector3 ctrl = (a + b) * 0.5f + upM * (0.12f + 0.45f * span * (1f - 0.5f * Vector3.Dot(up0, up1)));
            if (hip.HasValue)
            {
                Vector3 hf = hip.Value - ctrl, outV = hf - up1 * Vector3.Dot(hf, up1);
                float dOut = outV.magnitude, want = MinHold * 1.1f;
                if (dOut < want) { Vector3 away = dOut > 1e-3f ? -outV / dOut : side; ctrl += away * ((want - dOut) * 2f); }
            }
            return a * ((1f - k) * (1f - k)) + ctrl * (2f * k * (1f - k)) + b * (k * k);
        }
        Vector3 SurfaceUnder(BlockWorld world, Vector3 local, int k = -1)
        {
            Vector3 P = transform.TransformPoint(local), C = transform.TransformPoint(new Vector3(local.x * 0.25f, S.bodyUp, local.z * 0.25f));
            bool got = CastSolid(world, C, P - C, 1.45f, out var hit) || CastSolid(world, P + transform.up * 0.6f, -transform.up, 1.2f, out hit);
            // (a hold right in under its hip - a wall close beside it in a narrow shaft - folds its leg up tight: it looks round for one
            // further out first, MinHold from its hip at least, and keeps the near one only if there's none - 2026-11-09 19:23)
            if (got && (k < 0 || k >= hipList.Count || Vector3.Distance(hit, hipList[k].position) >= MinHold)) return transform.InverseTransformPoint(hit);
            if (k < 0 || k >= hipList.Count) return local;
            Vector3 nearHold = got ? hit : P; bool haveNear = got;
            Vector3 hipW = hipList[k].position, back = transform.forward * -(local.z >= 0f ? 1f : -1f);
            if (CastSolid(world, P + transform.up * 0.25f, back, 1.6f, out hit) && Vector3.Distance(hit, hipW) <= FootReach && Vector3.Distance(hit, hipW) >= MinHold) return transform.InverseTransformPoint(hit);
            if (CastSolid(world, P + transform.up * 0.6f, back, 1.6f, out hit) && Vector3.Distance(hit, hipW) <= FootReach && Vector3.Distance(hit, hipW) >= MinHold) return transform.InverseTransformPoint(hit);
            Vector3 dn = (P - C).normalized, side = Vector3.Cross(dn, transform.up);
            if (side.sqrMagnitude < 1e-6f) side = transform.right;
            side.Normalize();
            float bestD = float.MaxValue; Vector3 best = haveNear ? transform.InverseTransformPoint(nearHold) : local;
            for (float ang = 12f; ang <= 168f; ang += 12f)
            {
                Vector3 dir = Quaternion.AngleAxis(-ang, side) * dn;
                if (!CastSolid(world, C, dir, 2.6f, out hit)) continue;
                float dh = Vector3.Distance(hit, hipW);
                if (dh > FootReach || dh < MinHold) continue;
                float dd = Vector3.Distance(hit, P);
                if (dd < bestD) { bestD = dd; best = transform.InverseTransformPoint(hit); }
            }
            return best;
        }

        // ---- its legs (Beast.SpiderLegs; the preview's poseSpider): each leg turns out from its side (its own heading - LegOut, degrees
        // from straight ahead, front pair to back) and reaches its foot far out (LegReach8, from its hip, flat); its thigh rises steeply to a
        // knee well above its back and its long shin comes down to the ground, as a mosquito stands - each leg worked out (two bones, its
        // knee kept up) from where its foot is, its tarsus meeting the ground at Tarsus degrees. Walking, its legs go in two sets of four
        // (left 1 and 3 with right 2 and 4, then the others), each foot planted while its set is down and swung forward through the air
        // while the other holds it (Stride, Swing of each step, lifted Lift); turning on the spot it steps round. Every foot goes down on
        // whatever ground is under it (GroundAt - up onto a block, down into a dip), and its body rides at bodyUp over the mean of its
        // feet's ground, tipped a little to match, eased - so a step up is climbed, not hopped. Stalking it creeps low (StalkDrop); frozen
        // it stands stock still and high; lunging it rears its front legs; biting, its jaws spread and work. Each foot set down taps.
        static readonly float[] LegOut = { 32f, 68f, 112f, 150f }, LegReach8 = { 0.85f, 0.78f, 0.78f, 0.88f };   // (half since it was made 2 x 2 - 17:18)
        // (its shin in two since "Lets put a nother bend in the shin" - 18:03: the tibia SpTib, a second joint bent SpBend (down, as the knee bends),
        // the metatarsus SpMet - worked out as one bone from knee to ankle, its length and its turn off the tibia)
        const float SpTib = 0.8f, SpMet = 0.75f, SpBend = -28f;
        const float ThighMax = 82f, FootOver = 0.3f, HipOver = 0.45f, StepFree = 0.5f, UpOut = 0.35f, AcrossGap = 0.15f;
        float spZAhead = float.PositiveInfinity, spZBack = float.PositiveInfinity;   // (a face across its way, on a wall or ceiling: SpiderLeg)
        const float BendAt = 1.0f, BendSpan = 0.4f, BendFlex = 30f, BendSwing = 28f, BendMin = -6f, BendMax = -78f;
        Vector3 spLastPos; bool spLastPosSet;
        float[] spPlantO, spLiftO, spLandO, spLandOE;
        static readonly float[] SpotTry = { 0f, 0.3f, -0.3f, 0.55f, -0.55f, 0.8f, -0.8f, -1.05f, -1.3f };
        // (no foot down in a wall - 2026-11-10, user: "they should use there legs to keep space from walls blocks and eachother so there not
        // so much clipping": GroundAt gives a wall more than two high its own level, so a foot went down inside it. A spot in a wall, or
        // within FootGap of one out along its leg, is passed over - drawn further in along the leg (the -0.8 .. -1.3 tries) instead)
        const float FootGap = 0.18f;
        static bool WallColumn(BlockWorld world, float x, float z, float y)
        {
            var c = new Vector3Int(Mathf.FloorToInt(x), Mathf.FloorToInt(y + 0.05f), Mathf.FloorToInt(z));
            return world.IsSolid(c + Vector3Int.up) && world.IsSolid(c + Vector3Int.up * 2) || world.IsSolid(c) && world.IsSolid(c + Vector3Int.up) && world.IsSolid(c + Vector3Int.up * 2);
        }
        // where a foot goes down near local (its own frame) - out along its leg (rad) or in, by o - and the ground's height there (see above)
        void Spot(BlockWorld world, Vector3 local, Vector2 rad, float top, float gRef, float gWay, Vector3 drift, out float o, out float g)
        {
            float bestS = float.MaxValue, bo = 0f, bg = float.NaN, lo = 0f, lg = float.PositiveInfinity, y = transform.position.y;
            for (int j = 0; j < SpotTry.Length; j++)
            {
                float oj = SpotTry[j];
                Vector3 w = transform.TransformPoint(local + new Vector3(rad.x, 0f, rad.y) * oj) + drift;
                Vector3 outW = transform.TransformDirection(new Vector3(rad.x, 0f, rad.y)) * FootGap;
                if (WallColumn(world, w.x, w.z, y) || WallColumn(world, w.x + outW.x, w.z + outW.z, y)) continue;   // (in a wall, or right against one)
                float gj = GroundAt(world, w.x, w.z, y);
                if (gj < lg) { lg = gj; lo = oj; }
                if (gj > top) continue;
                float sc = (gj > gWay + StepFree ? Mathf.Max(0f, gj - gRef - StepFree) * 3f : 0f) + Mathf.Abs(oj) * 0.5f;
                if (sc < bestS) { bestS = sc; bo = oj; bg = gj; }
            }
            if (float.IsNaN(bg) && float.IsInfinity(lg))   // (walls all round it: as far in along its leg as it goes)
            {
                lo = SpotTry[SpotTry.Length - 1];
                Vector3 w = transform.TransformPoint(local + new Vector3(rad.x, 0f, rad.y) * lo) + drift;
                lg = GroundAt(world, w.x, w.z, y);
            }
            if (float.IsNaN(bg)) { bo = lo; bg = lg; }
            o = bo + Mathf.Max(0f, bg - gRef) * UpOut; g = bg;
        }
        float[] spSwing, spPlantY, spLiftY, spLandE, spLandY; bool[] spSwung;
        const float SpL1 = 1.2f, SpL2 = 1.5f, SpLt = 0.25f,   // (0.95, 1.1 till "Lets make the abdomins smaller and make him taller" - 17:30)
                   RearUp = 0.35f, RearOut = 0.25f,   // (1.35, 1.95 till its body grew half as big again; SpLt: its tarsus and claw)
                    Tarsus = 62f, Stride8 = 0.45f, Swing8 = 0.38f, Lift8 = 0.22f, MaxHz8 = 4.5f, StalkDrop = 0.19f;
        // squeezing through a tunnel too tight for it (2026-11-07, user: "Lets see him creep thru a 2x2 tunnel" - Tight: under three blocks
        // of roof, or walls nearer than two each side): its body sinks to SqBody over the ground, and its legs turn in along its way (SqOut)
        // and reach far ahead and behind (SqReach), its feet kept within SqHalf of its middle - its knees come down under a roof two up,
        // its front legs feeling along the tunnel well ahead of it. It creeps (SqSpeed of its pace), steps shorter (SqStride), lifts its
        // feet less and can't rear. Eased in and out (spSq)
        static readonly float[] SqOut = { 8f, 20f, 160f, 172f }, SqReach = { 2.85f, 2.8f, 2.8f, 2.85f };
        const float SqHalf = 0.38f, SqBody = 0.38f,   // (0.3 till its jaws grew - 18:09)
                   SqSpeed = 0.6f, SqStride = 0.6f;
        float spSq; bool tight; float nextTightCheck;
        float Creep => Mathf.Lerp(1f, SqSpeed, spSq) * Mathf.Lerp(1f, NwSpeed, spNw);
        // In a 2 x 2 tunnel (2026-11-07 22:37, user: "Work on the clipping for in a 2x2 tunnel" - Narrow: a roof two up, or walls a passage
        // only two wide either side): not squeezed, still upright and walking, but its legs swung round along its way (NwOut) and reaching
        // further ahead and behind (NwReach), its feet kept within NwHalf of its middle so its knees and shins stay off the walls; its body
        // a little lower (NwBody); its legs never straighter than standing and its thighs never up past NwThigh (guarding, NwGuardThigh) so
        // its knees stay under the roof. Its bite's swing to the side, turn and lean kept to NwStrike of them, its guard legs nearer its
        // middle (NwGuardIn), lower (NwGuardDown) and further ahead (NwGuardAhead), and it rears to lunge only NwRear as high. It walks
        // NwSpeed of its pace, steps NwStride as long, and keeps to the middle of a two-wide passage (CentreIn). Eased in and out (spNw)
        // (legs spread out more - 2026-11-10, user: "let him spread his legs out some in the 2x2 hole": feet 0.62 out from its middle on
        // average, was 0.48 - as far as they go with its shins still clear of the walls, tried in the preview's tunnel)
        static readonly float[] NwOut = { 22f, 40f, 138f, 156f }, NwReach = { 1.55f, 1.42f, 1.1f, 1.25f };
        const float NwHalf = 0.65f, NwBody = 0.82f, NwStride = 0.8f, NwSpeed = 0.85f, NwStrike = 0.25f, NwGuardIn = 0.45f, NwGuardDown = 0.16f,
                    NwGuardAhead = 0.4f, NwRear = 0.35f, NwThigh = 60f, NwGuardThigh = 50f, NwCentreRate = 1.5f;
        float spNw; bool narrow; int narrowAxis = -1; float narrowMid;
        bool Narrow(BlockWorld world)
        {
            var c = Vector3Int.FloorToInt(transform.position + Vector3.up * 0.05f);
            narrowAxis = -1;
            bool Wall(int dx, int dz) => world.IsSolid(c + new Vector3Int(dx, 0, dz)) || world.IsSolid(c + new Vector3Int(dx, 1, dz));
            // (walls with only two blocks between them, one axis or the other: the middle of that passage, for CentreIn)
            for (int ax = 0; ax < 2; ax++)
            {
                int L = 0, Rt = 0;
                for (int a = 1; a <= 2 && L == 0; a++) if (ax == 0 ? Wall(-a, 0) : Wall(0, -a)) L = a;
                for (int b = 1; b <= 2 && Rt == 0; b++) if (ax == 0 ? Wall(b, 0) : Wall(0, b)) Rt = b;
                if (L > 0 && Rt > 0 && L + Rt - 1 <= 2) { narrowAxis = ax; narrowMid = ((ax == 0 ? c.x : c.z) - L + 1 + (ax == 0 ? c.x : c.z) + Rt) * 0.5f; return true; }
            }
            return world.IsSolid(c + Vector3Int.up * 2);   // (a roof two up: a 2-high passage, however wide)
        }
        // (in a two-wide passage: eased over to its middle, so its legs have the room each side)
        void CentreIn(float dt)
        {
            if (narrowAxis < 0 || spNw < 0.3f || climbing || pouncing || dangling || airborne) return;
            Vector3 p = transform.position; float now = narrowAxis == 0 ? p.x : p.z;
            float to = Mathf.MoveTowards(now, narrowMid, NwCentreRate * spNw * dt);
            if (narrowAxis == 0) p.x = to; else p.z = to;
            transform.position = p;
        }
        Vector3[] spHome, spHomeOpen, spHomeTight, spHomeNarrow; int[] spSet; float[] spLastPh;
        float spGait, spWalk, spCrouch, spRear, spJaw, spBodyY = float.NaN, spLastYaw = float.NaN; bool spWasSurf; float spTilt; float[] spGH;
        const float TiltOf = 0.75f, TiltMax = 20f, TiltEase = 3f;

        // the top of the ground under (x, z), near y (from 2.5 over it to 3 under); y itself if there's none
        // (the ground under a foot at x, z, for a body standing at y: if that column is solid at its level, the top of that step (up to two
        // over); else the first ground below (up to three down). Not the top of a roof over it: it looked from 2.5 up, so under a roof a
        // block thick a foot went up through it onto its top - 2026-11-08 23:23, "spiders get suck in weird spots")
        static float GroundAt(BlockWorld world, float x, float z, float y)
        {
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z), cy0 = Mathf.FloorToInt(y + 0.05f);
            var c0 = new Vector3Int(cx, cy0, cz);
            if (world.IsSolid(c0))
            {
                int cy = cy0;
                while (cy < cy0 + 2 && world.IsSolid(new Vector3Int(cx, cy + 1, cz))) cy++;
                var top = new Vector3Int(cx, cy, cz);
                return world.IsSolid(top + Vector3Int.up) ? y : cy + world.HeightOf(top);   // (a wall more than two high: no footing there)
            }
            for (int cy = cy0 - 1; cy >= Mathf.FloorToInt(y - 3f); cy--)
            {
                var c = new Vector3Int(cx, cy, cz);
                if (world.IsSolid(c)) return cy + world.HeightOf(c);
            }
            return y;
        }

        void SpiderLeg(int k, Vector3 footWorld)
        {
            var hip = hipList[k]; Vector3 hp = hip.localPosition;
            Vector3 p = body.InverseTransformPoint(footWorld);
            float dx = p.x - hp.x, dy = p.y - hp.y, dz = p.z - hp.z, U = Mathf.Sqrt(dx * dx + dz * dz), yawL = Mathf.Atan2(-dx, -dz) * Mathf.Rad2Deg;
            // (with its foot near under its hip, which way its leg heads swings wildly: there it keeps to the way it was heading, easing back
            // to it the nearer under the foot is - 2026-11-07 23:13, user: "The legs wig out")
            if (spYawW == null || spYawW.Length != hipList.Count) { spYawW = new float[hipList.Count]; spRaise = new float[hipList.Count]; for (int q = 0; q < spYawW.Length; q++) spYawW[q] = float.NaN; }
            if (float.IsNaN(spYawW[k])) spYawW[k] = yawL;
            float lim8 = LegYawRate * Time.deltaTime;   // (and never swinging round faster than LegYawRate a second - 2026-11-09)
            yawL = spYawW[k] + Mathf.Clamp(Mathf.DeltaAngle(spYawW[k], yawL) * Mathf.Clamp01((U - 0.15f) / 0.45f), -lim8, lim8); spYawW[k] = yawL;
            float at = Tarsus * Mathf.Deg2Rad, Ua = U - SpLt * Mathf.Cos(at), Va = dy + SpLt * Mathf.Sin(at);
            // its shin's second joint working (2026-11-07, user: "Let him use the bend on the shin"): bent more as its foot comes in close
            // under it (crouched, stepping up, drawn in) and straighter as it reaches far out - round SpBend at its standing reach BendAt,
            // BendFlex degrees for each BendSpan nearer, within BendMax .. BendMin (squeezed, no straighter than SpBend, its knees kept
            // under the roof) - and curled BendSwing further as the foot swings through the air (spSwing)
            float cmp = Mathf.Clamp((BendAt - Mathf.Sqrt(Ua * Ua + Va * Va)) / BendSpan, -1f, 1f), swg = spSwing != null && k < spSwing.Length ? spSwing[k] : 0f;
            float bendDeg = Mathf.Clamp(SpBend - BendFlex * cmp - BendSwing * swg, BendMax, Mathf.Lerp(BendMin, SpBend, Mathf.Max(spSq, spNw)));
            float be = bendDeg * Mathf.Deg2Rad, l2 = Mathf.Sqrt(SpTib * SpTib + SpMet * SpMet + 2f * SpTib * SpMet * Mathf.Cos(be));
            float d = Mathf.Clamp(Mathf.Sqrt(Ua * Ua + Va * Va), Mathf.Abs(SpL1 - l2) + 0.01f, SpL1 + l2 - 0.001f);
            float ph = Mathf.Atan2(Va, Ua), al = Mathf.Acos(Mathf.Clamp((SpL1 * SpL1 + d * d - l2 * l2) / (2f * SpL1 * d), -1f, 1f));
            float t1 = ph + al;
            // (its thigh never swings up past ThighMax over its own side - a foot up on a block as high as its hip threw its knee over
            // its back to the other side (2026-11-07, user: "Over rough ground looks weird"); held there, its shin's second joint bends
            // or opens to make up the reach from that knee to its foot)
            // (in a 2 x 2 tunnel lower - NwThigh, and NwGuardThigh for its raised guard legs - so its knees stay under the roof)
            float thMax = Mathf.Lerp(ThighMax, Mathf.Lerp(NwThigh, NwGuardThigh, (k >> 1) <= 1 ? spGuard : 0f), spNw) * Mathf.Deg2Rad;
            if (t1 > thMax)
            {
                t1 = thMax;
                float kx0 = SpL1 * Mathf.Cos(t1), ky0 = SpL1 * Mathf.Sin(t1), need = Mathf.Sqrt((Ua - kx0) * (Ua - kx0) + (Va - ky0) * (Va - ky0));
                float cb = Mathf.Clamp((need * need - SpTib * SpTib - SpMet * SpMet) / (2f * SpTib * SpMet), -1f, 1f);
                be = Mathf.Clamp(-Mathf.Acos(cb), BendMax * Mathf.Deg2Rad, BendMin * Mathf.Deg2Rad);
                bendDeg = be * Mathf.Rad2Deg;
                l2 = Mathf.Sqrt(SpTib * SpTib + SpMet * SpMet + 2f * SpTib * SpMet * Mathf.Cos(be));
            }
            // (a face across its way ahead of its body or behind - the underside of a lip over it on a wall, the wall at the foot of one, a
            // lip hanging from a ceiling: spZAhead / spZBack, in its body's frame - its knee and its shin's joint kept AcrossGap short of it:
            // its thigh raised till they are, its shin made up to reach its foot - 2026-11-07 22:57, user: "Lets see him climb over a 1 block
            // thin 2 block tall lip on a wall and celing")
            float zLim = dz >= 0f ? spZAhead : spZBack, raiseT = 0f;
            if (!float.IsInfinity(zLim) && U > 1e-4f)
            {
                float ez = Mathf.Abs(dz) / U, room = Mathf.Abs(zLim - hp.z) - AcrossGap;
                float Far(float th, float b)
                {
                    float d2 = Mathf.Atan2(SpMet * Mathf.Sin(b), SpTib + SpMet * Mathf.Cos(b)), kx0 = SpL1 * Mathf.Cos(th), ky0 = SpL1 * Mathf.Sin(th);
                    float tt2 = Mathf.Atan2(Va - ky0, Ua - kx0) - d2;
                    return Mathf.Max(kx0, kx0 + SpTib * Mathf.Cos(tt2)) * ez;
                }
                if (Far(t1, be) > room)
                {
                    float th = t1 + 1.5f * Mathf.Deg2Rad;
                    for (; th <= 115f * Mathf.Deg2Rad; th += 1.5f * Mathf.Deg2Rad)
                    {
                        float kx0 = SpL1 * Mathf.Cos(th), ky0 = SpL1 * Mathf.Sin(th), need = Mathf.Sqrt((Ua - kx0) * (Ua - kx0) + (Va - ky0) * (Va - ky0));
                        float cb = Mathf.Clamp((need * need - SpTib * SpTib - SpMet * SpMet) / (2f * SpTib * SpMet), -1f, 1f);
                        if (Far(th, Mathf.Clamp(-Mathf.Acos(cb), BendMax * Mathf.Deg2Rad, BendMin * Mathf.Deg2Rad)) <= room) break;
                    }
                    raiseT = Mathf.Min(th, 115f * Mathf.Deg2Rad) - t1;
                }
            }
            // (the raise eased in and out, not snapped on as a face comes into reach - 23:13, "The legs wig out")
            spRaise[k] = Mathf.Lerp(spRaise[k], raiseT, 1f - Mathf.Exp(-12f * Time.deltaTime));
            if (spRaise[k] > 1e-3f)
            {
                t1 += spRaise[k];
                float kx0 = SpL1 * Mathf.Cos(t1), ky0 = SpL1 * Mathf.Sin(t1), need = Mathf.Sqrt((Ua - kx0) * (Ua - kx0) + (Va - ky0) * (Va - ky0));
                float cb = Mathf.Clamp((need * need - SpTib * SpTib - SpMet * SpMet) / (2f * SpTib * SpMet), -1f, 1f);
                be = Mathf.Clamp(-Mathf.Acos(cb), BendMax * Mathf.Deg2Rad, BendMin * Mathf.Deg2Rad); bendDeg = be * Mathf.Rad2Deg;
            }
            float de = Mathf.Atan2(SpMet * Mathf.Sin(be), SpTib + SpMet * Mathf.Cos(be));   // (knee to ankle, against the tibia)
            float kx = SpL1 * Mathf.Cos(t1), ky = SpL1 * Mathf.Sin(t1), t2 = Mathf.Atan2(Va - ky, Ua - kx) - de;
            hip.localRotation = Quaternion.Euler(0f, yawL, 0f) * Quaternion.Euler(t1 * Mathf.Rad2Deg + 90f, 0f, 0f);
            kneeList[k].localRotation = Quaternion.Euler((t2 - t1) * Mathf.Rad2Deg, 0f, 0f);
            if (k < shinList.Count) shinList[k].localRotation = Quaternion.Euler(bendDeg, 0f, 0f);
            if (k < ankleList.Count) ankleList[k].localRotation = Quaternion.Euler((-at - t2 - be) * Mathf.Rad2Deg, 0f, 0f);
        }

        void AnimateSpider(float dt)
        {
            var s = S; var world = BlockWorld.Instance; float t = Time.time;
            int n = hipList.Count;
            if (spHome == null)
            {
                spHome = new Vector3[n]; spHomeOpen = new Vector3[n]; spHomeTight = new Vector3[n]; spHomeNarrow = new Vector3[n]; spSet = new int[n]; spLastPh = new float[n];
                for (int k = 0; k < n; k++)
                {
                    int i = Mathf.Min(k >> 1, 3); float sd = (k & 1) == 1 ? 1f : -1f;
                    Vector3 hp = hipList[k].localPosition;
                    float o = LegOut[i] * Mathf.Deg2Rad, r = LegReach8[i], oq = SqOut[i] * Mathf.Deg2Rad, rq = SqReach[i];
                    spHomeOpen[k] = new Vector3(hp.x + sd * Mathf.Sin(o) * r, 0f, hp.z + Mathf.Cos(o) * r);
                    spHomeTight[k] = new Vector3(Mathf.Clamp(hp.x + sd * Mathf.Sin(oq) * rq, -SqHalf, SqHalf), 0f, hp.z + Mathf.Cos(oq) * rq);
                    float on = NwOut[i] * Mathf.Deg2Rad, rn = NwReach[i];
                    spHomeNarrow[k] = new Vector3(Mathf.Clamp(hp.x + sd * Mathf.Sin(on) * rn, -NwHalf, NwHalf), 0f, hp.z + Mathf.Cos(on) * rn);
                    spSet[k] = ((k >> 1) + (sd > 0f ? 1 : 0)) % 2;
                }
            }
            // (no squeezing through 1 x 2 tunnels any more - 2026-11-09 19:27, user: "get rid of 1x2 tunnnel crawl and lets have them aboide 1 tall
            // holes" - its room is 2, so it doesn't go into them. On a wall or ceiling with little room out from it (SurfGap - a shaft two wide)
            // it hugs it as in a 2 x 2 tunnel - 19:23, "when wall/celling they offten get the legs all scrunched up")
            if (world != null && t >= nextTightCheck)
            {
                nextTightCheck = t + 0.2f; tight = false;
                bool onFace = climbing || transform.up.y < 0.995f;
                if (onFace) narrowAxis = -1;
                narrow = onFace ? CastSolid(world, transform.position + transform.up * 0.1f, transform.up, SurfGap, out _) : Narrow(world);
            }
            spSq = Mathf.Lerp(spSq, tight ? 1f : 0f, 1f - Mathf.Exp(-2.5f * dt));
            spNw = Mathf.Lerp(spNw, narrow ? 1f : 0f, 1f - Mathf.Exp(-2.5f * dt));
            for (int k = 0; k < n; k++) spHome[k] = Vector3.Lerp(Vector3.Lerp(spHomeOpen[k], spHomeNarrow[k], spNw), spHomeTight[k], spSq);
            CentreIn(dt);
            if (float.IsNaN(spLastYaw)) spLastYaw = yaw;
            float turnRate = dt > 0f ? Mathf.DeltaAngle(spLastYaw, yaw) / dt : 0f; spLastYaw = yaw;
            // how it's actually going, in its own frame - ahead and sideways - so its legs step whichever way it moves while it faces
            // ahead (pushed, backing, sidling: 2026-11-07, user: "Lets see in go in each drection while facing forward"); a jump of its
            // root (onto a new face, a step settled onto) isn't walking
            float speed = dt > 0f ? moved / dt : 0f, side = 0f;
            Vector3 dp = transform.position - spLastPos; spLastPos = transform.position;
            if (!climbing) dp.y = 0f;   // (settling up or down a step isn't walking)
            if (spLastPosSet && dt > 0f && dp.sqrMagnitude < 0.25f * 0.25f)
            {
                Vector3 lv = transform.InverseTransformDirection(dp) / dt;
                float cap = Mathf.Max(s.run, s.lunge) * 1.5f;
                speed = Mathf.Clamp(lv.z, -cap, cap); side = Mathf.Clamp(lv.x, -cap, cap);
            }
            spLastPosSet = true;
            if (pouncing || dangling) { speed = 0f; side = 0f; }   // (in the air, or on its thread: no stepping)
            // (leaping: crouched for its spring, then in the air - its legs drawn up, reaching; landed, it soaks the landing up)
            float springA = 0f, airA = 0f;
            if (pouncing)
            {
                float pt = Time.time - pounceAt;
                if (pt < PounceCrouch) springA = Sm((pt - PounceCrouch + 0.65f) / 0.5f) * (1f + 0.04f * Mathf.Sin(pt * 60f) * Sm((pt - PounceCrouch + 0.3f) / 0.3f));   // (sinking, then trembling)
                else { float u = (pt - PounceCrouch) / pounceFly; airA = Sm(u / 0.18f) * Sm((1f - u) / 0.14f); springA = Mathf.Max(0f, 1f - u / 0.15f); }
            }
            else if (Time.time - landAt < PounceLand) springA = 0.7f * (1f - Sm((Time.time - landAt) / PounceLand));
            spDangle = Mathf.Lerp(spDangle, dangling ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            spGuard = Mathf.Lerp(spGuard, doing == Doing.Guarding ? 1f : 0f, 1f - Mathf.Exp(-12f * dt));   // (its legs up quick)
            spGuardSide = Mathf.Lerp(spGuardSide, doing == Doing.Guarding ? GuardSideNow() : 0f, 1f - Mathf.Exp(-10f * dt));
            float gS = Mathf.Sign(spGuardSide), gA = Mathf.Abs(spGuardSide);
            float joltA = Time.time - guardJoltAt < 0.25f ? Mathf.Sin(Mathf.PI * (Time.time - guardJoltAt) / 0.25f) : 0f;
            airA = Mathf.Max(airA, spDangle);   // (on its thread: its legs drawn up, as in a leap - twitching)
            // (holding you in its front legs: where you are, in its frame)
            spGrab = Mathf.Lerp(spGrab, holding ? 1f : 0f, 1f - Mathf.Exp(-8f * dt));
            Vector3 grabL = player != null ? transform.InverseTransformPoint(player.transform.position + Vector3.up * 1.0f) - new Vector3(0f, 0f, 0.18f) : new Vector3(0f, 1f, 1.1f);
            if (biteAt != spBiteSeen) { spBiteSeen = biteAt; spBiteSide = rng.NextDouble() < 0.5 ? -1f : 1f; }   // (a new bite: from its left or its right)
            bool striking = doing == Doing.Biting && SpiderStrike(Time.time - biteAt, spBiteSide, out stDz, out stDy, out stDp, out stJaw, out stDx, out stYaw, out stRoll);
            if (!striking) stDz = stDy = stDp = stJaw = stDx = stYaw = stRoll = 0f;
            float nwK = Mathf.Lerp(1f, NwStrike, spNw);   // (in a 2 x 2 tunnel: its strike's swing and its guard's turn kept in)
            stDx *= nwK; stYaw *= nwK; stRoll *= nwK;
            float w = turnRate * Mathf.Deg2Rad, vmax = 0f;
            var vel = new Vector3[n];
            for (int k = 0; k < n; k++) { vel[k] = new Vector3(side + w * spHome[k].z, 0f, speed - w * spHome[k].x); vmax = Mathf.Max(vmax, vel[k].magnitude); }
            bool moving = vmax > 0.03f;
            spWalk = Mathf.Lerp(spWalk, moving ? 1f : 0f, 1f - Mathf.Exp(-6f * dt));
            // (stumbling: its legs scrambling - short quick steps; its body thrown the way it's knocked, tipped that way and down)
            float stK = doing == Doing.Stumbling ? Mathf.Sin(Mathf.PI * Mathf.Clamp01((Time.time - stumbleAt) / StumbleTime)) : 0f;
            Vector3 stL = stK > 0f ? transform.InverseTransformDirection(stumbleDir) * stK : Vector3.zero;
            float Ls = Stride8 * (doing == Doing.Lunging ? 1.6f : 1f) * Mathf.Lerp(1f, SqStride, spSq) * Mathf.Lerp(1f, NwStride, spNw) * (1f - 0.4f * stK);
            float gaitHz = moving ? Mathf.Min(vmax * (1f - Swing8) / Ls, MaxHz8 * (1f + stK)) : 0f;
            if (moving) spGait += gaitHz * dt;
            float crouchT = doing == Doing.Stalking ? 1f : doing == Doing.Lunging ? 0.5f : doing == Doing.Frozen ? -0.25f : 0f;
            spCrouch = Mathf.Lerp(spCrouch, crouchT, 1f - Mathf.Exp(-3f * dt));
            spRear = Mathf.Lerp(spRear, (doing == Doing.Lunging ? 1f : doing == Doing.Grabbing && !holding ? 1.3f : 0f) * (1f - spSq) * Mathf.Lerp(1f, NwRear, spNw), 1f - Mathf.Exp(-(doing == Doing.Grabbing ? 9f : 6f) * dt));   // (reared up higher as it's about to seize you)   // (biting: its strike instead)
            spJaw = Mathf.Lerp(spJaw, doing == Doing.Biting || doing == Doing.Lunging ? 1f : 0f, 1f - Mathf.Exp(-10f * dt));
            // (idle and asleep - see IdleLoop)
            bool asleep = doing == Doing.Sleeping, idleNow = doing == Doing.Grazing && !moving;
            spSleep = Mathf.Lerp(spSleep, asleep ? 1f : 0f, 1f - Mathf.Exp(-(asleep ? SleepIn : SleepOut) * dt));
            if (idleNow && !spWasIdle) spIdleAt = t - (float)rng.NextDouble() * 3f;
            spWasIdle = idleNow;
            float ic = idleNow ? Mathf.Repeat(t - spIdleAt, IdleLoop) : -1f;
            float gE0 = ic >= 0f ? IdleEnv(ic, IdleGroom[0].x, IdleGroom[0].y) : 0f, gE1 = ic >= 0f ? IdleEnv(ic, IdleGroom[1].x, IdleGroom[1].y) : 0f;
            float tapE = ic >= 0f ? IdleEnv(ic, IdleTap.x, IdleTap.y, 0.3f) : 0f, shiftE = ic >= 0f ? IdleEnv(ic, IdleShift.x, IdleShift.y, 0.5f) : 0f;
            float shiftU = ic >= 0f ? (ic - IdleShift.x) / (IdleShift.y - IdleShift.x) : 0f, groomAny = Mathf.Max(gE0, gE1);
            float groomSd = gE0 >= gE1 ? (IdleGroom[0].z > 0.5f ? 1f : -1f) : (IdleGroom[1].z > 0.5f ? 1f : -1f);

            Vector3 me = transform.position;
            // (on a wall or a ceiling, or not yet upright again: its feet and body found in its own frame - SurfaceUnder; on the floor, as
            // before, the ground under each - GroundAt. Heights below are then in its frame, and spBodyY its body's height in it)
            bool onSurf = world != null && (climbing || transform.up.y < 0.995f);
            if (onSurf != spWasSurf && !float.IsNaN(spBodyY)) spBodyY += onSurf ? -me.y : me.y;
            spWasSurf = onSurf;
            float baseY = onSurf ? 0f : me.y;
            spSnap *= Mathf.Exp(-ClimbSnapEase * dt);
            root.localPosition = Quaternion.Inverse(transform.rotation) * spSnap; root.localRotation = Quaternion.identity;
            // its body over its feet's ground (eased: a step is climbed). The ground under each foot's home is smoothed over half a block
            // ahead and behind, so a step's edge passing under it isn't a jump; the line best through those, front to back, is its slope,
            // and it tips TiltOf that, no more than TiltMax, eased over TiltEase (2026-11-07, user: "The way he tilts going up and down
            // hill is bad" - it snapped between level and 40 degrees at every step's edge)
            float gSum = 0f, zSum = 0f;
            var gH = spGH != null && spGH.Length == n ? spGH : (spGH = new float[n]);
            for (int k = 0; k < n; k++)
            {
                float g = 0f;
                for (int j = -2; j <= 2; j++)
                {
                    Vector3 hl = spHome[k] + Vector3.forward * (j * 0.25f);
                    if (onSurf) g += SurfaceUnder(world, hl).y;
                    else
                    {
                        // (a block taller than its feet would stand on - over its back - doesn't lift its body either)
                        Vector3 hw = transform.TransformPoint(hl); float v = world != null ? GroundAt(world, hw.x, hw.z, me.y) : me.y;
                        if (!float.IsNaN(spBodyY) && v > spBodyY + FootOver) v = spPlantY != null && k < spPlantY.Length && !float.IsNaN(spPlantY[k]) ? Mathf.Min(v, spPlantY[k]) : me.y;
                        g += v;
                    }
                }
                gH[k] = g / 5f; gSum += gH[k]; zSum += spHome[k].z;
            }
            float gMean = gSum / n, zMean = zSum / n, sxy = 0f, sxx = 0f;
            for (int k = 0; k < n; k++) { float dz = spHome[k].z - zMean; sxy += dz * (gH[k] - gMean); sxx += dz * dz; }
            float tiltT = Mathf.Clamp(-Mathf.Atan(sxx > 1e-6f ? sxy / sxx : 0f) * Mathf.Rad2Deg * TiltOf, -TiltMax, TiltMax);
            spTilt = Mathf.Lerp(spTilt, tiltT, 1f - Mathf.Exp(-TiltEase * dt));
            float bodyUpNow = Mathf.Lerp(Mathf.Lerp(s.bodyUp - StalkDrop * spCrouch, NwBody, spNw), SqBody, spSq);
            float want = gSum / n + bodyUpNow;
            // (and high enough that no foot it has up on a block stands over its hips: HipOver over its highest foot's ground)
            if (!onSurf && spPlantY != null)
            {
                float hi = float.NegativeInfinity;
                for (int k = 0; k < n && k < spPlantY.Length; k++)
                {
                    if (!float.IsNaN(spPlantY[k])) hi = Mathf.Max(hi, spPlantY[k]);
                    if (spSwung[k] && !float.IsNaN(spLandE[k])) hi = Mathf.Max(hi, spLandE[k]);
                }
                if (!float.IsNegativeInfinity(hi)) want = Mathf.Max(want, hi + HipOver * (1f - Mathf.Max(spSq, spNw)));
            }
            want = Mathf.Lerp(want, gSum / n + SleepBody, onSurf ? 0f : spSleep);   // (asleep: sunk low)
            spBodyY = float.IsNaN(spBodyY) ? want : Mathf.Lerp(spBodyY, want, 1f - Mathf.Exp(-5f * dt));
            if (airA > 0.01f) spBodyY = Mathf.Lerp(spBodyY, onSurf ? bodyUpNow : me.y + bodyUpNow, airA);   // (flying: its body where it is, not over the ground below)
            float bob = (moving ? Mathf.Sin(spGait * Mathf.PI * 4f) * 0.015f * spWalk : Mathf.Sin(t * 1.3f) * 0.006f) * (1f - spSleep)
                        + Mathf.Sin(t * 2f * Mathf.PI / SleepBreathe) * 0.014f * spSleep - 0.04f * Mathf.Sin(Mathf.PI * shiftU) * shiftE;   // (asleep: slow deep breaths; idle: settling as it shifts)
            body.localPosition = new Vector3(stDx + 0.18f * stL.x - 0.08f * spGuardSide * spGuard * nwK + 0.07f * Mathf.Sin(2f * Mathf.PI * shiftU) * shiftE - 0.03f * groomSd * groomAny, spBodyY - baseY + bob - 0.32f * springA + stDy - 0.1f * spGrab - 0.1f * stK - 0.1f * spGuard,
                                             -0.075f * spRear + stDz + 0.12f * spGrab + 0.18f * stL.z - 0.15f * spGuard - 0.08f * joltA);
            float pitch = spTilt + SleepPitch * spSleep - 3f * groomAny - 14f * spRear + (doing == Doing.Stalking ? 3f : 0f) + stDp - 10f * springA - 12f * airA + 8f * spGrab - 10f * spGuard - 6f * joltA;
            body.localRotation = Quaternion.Euler(pitch + 18f * stL.z, stYaw + 15f * spGuardSide * spGuard * nwK, Mathf.Sin(spGait * Mathf.PI * 2f) * 1.5f * spWalk + stRoll - 18f * stL.x + 8f * spGuardSide * spGuard * nwK + 3f * groomSd * groomAny + 2.5f * Mathf.Sin(2f * Mathf.PI * shiftU) * shiftE);
            // (on a wall or a ceiling: a face across its way ahead of its body or behind, within 3 - where, along its body's own forward)
            spZAhead = spZBack = float.PositiveInfinity;
            if (onSurf && world != null)
                for (int sg = -1; sg <= 1; sg += 2)
                    for (float a = 0.1f; a <= 3f; a += 0.1f)
                        if (SolidAt(world, body.position + body.forward * (sg * a))) { if (sg > 0) spZAhead = a; else spZBack = -a; break; }

            for (int k = 0; k < n; k++)
            {
                int i = k >> 1;
                Vector3 v = vel[k]; float vl = v.magnitude;
                Vector3 dir = vl > 1e-4f ? v / vl : Vector3.forward;
                float ph = Mathf.Repeat(spGait + spSet[k] * 0.5f + i * 0.06f, 1f), off, lift = 0f;
                if (spSwing == null || spSwing.Length != n) spSwing = new float[n];
                spSwing[k] = 0f;
                if (ph < Swing8) { float u = ph / Swing8; off = Ls * (SwingCurve(u, Swing8) - 0.5f); lift = Lift8 * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 1.5f); spSwing[k] = Mathf.Sin(Mathf.PI * u) * spWalk; }
                else off = Ls * (0.5f - (ph - Swing8) / (1f - Swing8));
                float gScale = spWalk * Mathf.Min(1f, vl / Mathf.Max(0.05f, vmax));
                off *= gScale; lift *= spWalk * (1f - 0.6f * spSq);
                Vector3 local = spHome[k] + dir * off;
                if (doing == Doing.Lunging && i == 0) local.z += RearOut * spRear;
                // (on a wall or ceiling a swinging foot aims for where it'll come down - ahead by half its stride and by how far its body goes on
                // in the rest of the swing - not for where the foot is in its swing now: it set down short and trailed behind, its front legs
                // most - 2026-11-12, user: "When spiders are climing walls and cellings there front legs lag behind a little". In the preview's
                // climb its feet sat 0.36 - 0.62 behind where they do walking on the floor; now -0.22 at the front, the rest as on the floor)
                Vector3 localAim = local;
                if (ph < Swing8) { localAim = spHome[k] + dir * (Ls * (0.5f + (Swing8 - ph) / (1f - Swing8)) * gScale); if (doing == Doing.Lunging && i == 0) localAim.z += RearOut * spRear; }
                Vector3 fw = transform.TransformPoint(local);
                if (onSurf && spPlantY != null) for (int q = 0; q < spPlantY.Length; q++) { spPlantY[q] = float.NaN; spSwung[q] = false; }   // (looked up afresh once it's back on the floor)
                if (!onSurf && spSHas != null) spSHas[k] = false;   // (on the floor: its wall and ceiling holds let go)
                if (onSurf)   // (its foot on whatever its leg reaches - floor, wall or ceiling - lifted off it along its own up)
                {
                    Vector3 fl = SurfaceUnder(world, localAim, k);
                    fl = transform.InverseTransformPoint(SurfaceFoot(world, k, transform.TransformPoint(fl), ph, moving, dt, t));
                    if (airA > 0f)   // (leapt off a face, or on its thread: legs drawn up in the air - twitching on its thread)
                    {
                        Vector3 a8 = AirFeet[Mathf.Min(i, 3)], tw = new Vector3(0f, Mathf.Sin(t * 2.7f + k * 1.9f), Mathf.Cos(t * 2.1f + k * 2.3f)) * (0.06f * spDangle);
                        fl = Vector3.Lerp(fl, new Vector3(spHome[k].x * a8.x, spBodyY + a8.y, spHome[k].z + a8.z) + tw, airA);
                    }
                    fl.y += lift + (i == 0 && spRear > 0.01f ? RearUp * spRear : 0f);
                    fw = transform.TransformPoint(fl);
                    SpiderLeg(k, fw);
                    if (moving && spLastPh[k] < Swing8 && ph >= Swing8 && spWalk > 0.5f) SpiderSounds.Tap(fw);
                    spLastPh[k] = ph;
                    continue;
                }
                // each foot keeps the height it was set down at for as long as it's down (2026-11-07, user: "Legs for up and down hill
                // seem jitery": each was looked up afresh every frame, popping a block up or down as a step's edge passed under it). Swung,
                // it goes from the height it was lifted at to the ground where it'll come down - looked for where it'll be when it lands
                // (its body moving on meanwhile), that guess eased as it firms up - smooth at both ends; up a step it has risen by 0.7 of
                // its swing, down one it waits till 0.3, so it clears the edge
                if (spPlantY == null || spPlantY.Length != n) { spPlantY = new float[n]; spLiftY = new float[n]; spLandE = new float[n]; spLandY = new float[n]; spSwung = new bool[n]; spPlantO = new float[n]; spLiftO = new float[n]; spLandO = new float[n]; spLandOE = new float[n]; for (int q = 0; q < n; q++) spPlantY[q] = float.NaN; }
                // (never on anything up over its own back - a block two high beside it - and, given the choice, not up on a lone block a
                // whole step over the ground its body's over (not the way ahead rising): beside it instead, a little nearer in or further
                // out along its leg (Spot). Where it must go up, that foot is set further out (UpOut), so its leg stays reaching -
                // 2026-11-07, user: "Over rough ground looks weird")
                Vector2 rad = new Vector2(spHome[k].x, spHome[k].z); rad = rad.sqrMagnitude > 1e-6f ? rad.normalized : Vector2.up;
                float g;
                if (world == null) g = me.y;
                else
                {
                    float top = spBodyY + FootOver, gRef = spBodyY - bodyUpNow;
                    Vector3 way = transform.TransformDirection(new Vector3(side, 0f, speed)); way.y = 0f; way = way.sqrMagnitude > 1e-4f ? way.normalized : transform.forward;
                    float gWay = Mathf.Max(gRef, Mathf.Max(GroundAt(world, me.x + way.x * 0.6f, me.z + way.z * 0.6f, me.y), GroundAt(world, me.x + way.x * 1.2f, me.z + way.z * 1.2f, me.y)));
                    if (float.IsNaN(spPlantY[k])) { Spot(world, local, rad, top, gRef, gWay, Vector3.zero, out spPlantO[k], out spPlantY[k]); }
                    if (ph < Swing8)
                    {
                        float u = ph / Swing8, left = gaitHz > 0f ? (Swing8 - ph) / gaitHz : 0f;
                        if (!spSwung[k]) { spSwung[k] = true; spLiftY[k] = spPlantY[k]; spLiftO[k] = spPlantO[k]; spLandE[k] = float.NaN; }
                        Vector3 landL = spHome[k] + dir * (Ls * 0.5f * spWalk * Mathf.Min(1f, vl / Mathf.Max(0.05f, vmax)));
                        Spot(world, landL, rad, top, gRef, gWay, transform.TransformDirection(new Vector3(side, 0f, speed)) * left, out float oGuess, out float guess);
                        float firm = Mathf.Min(1f, 1f - Mathf.Exp(-25f * dt) + u * u);
                        if (float.IsNaN(spLandE[k])) { spLandE[k] = guess; spLandOE[k] = oGuess; }
                        else { spLandE[k] = Mathf.Lerp(spLandE[k], guess, firm); spLandOE[k] = Mathf.Lerp(spLandOE[k], oGuess, firm); }
                        spLandY[k] = guess; spLandO[k] = oGuess;
                        float oNow = Mathf.Lerp(spLiftO[k], spLandOE[k], SwingCurve(u, Swing8));
                        local += new Vector3(rad.x, 0f, rad.y) * oNow; fw = transform.TransformPoint(local);
                        float gL = spLandE[k], l0 = spLiftY[k];
                        float uu = gL > l0 ? Mathf.Min(1f, u / 0.7f) : Mathf.Max(0f, (u - 0.3f) / 0.7f), e = uu * uu * (3f - 2f * uu);
                        g = Mathf.Lerp(l0, gL, e) + Mathf.Abs(gL - l0) * Mathf.Pow(Mathf.Sin(Mathf.PI * u), 2f) * 0.2f;
                    }
                    else
                    {
                        if (spSwung[k]) { spSwung[k] = false; spPlantY[k] = spLandY[k]; spPlantO[k] = spLandO[k]; }
                        if (!moving && spWalk < 0.05f)   // (stood still: settled onto what's under it)
                        {
                            Spot(world, local, rad, top, gRef, gWay, Vector3.zero, out float o2, out float g2);
                            float e8 = 1f - Mathf.Exp(-8f * dt);
                            spPlantY[k] = Mathf.Lerp(spPlantY[k], g2, e8); spPlantO[k] = Mathf.Lerp(spPlantO[k], o2, e8);
                        }
                        local += new Vector3(rad.x, 0f, rad.y) * spPlantO[k]; fw = transform.TransformPoint(local);
                        g = spPlantY[k];
                    }
                }
                fw.y = g + lift;
                if (i == 0 && spRear > 0.01f) fw.y += RearUp * spRear;   // (rearing: its front legs up, reaching)
                if (airA > 0f || spGrab > 0.01f || spGuard > 0.01f || spSleep > 0.01f || ic >= 0f)
                {
                    Vector3 fl = transform.InverseTransformPoint(fw);
                    float sdk = (k & 1) == 1 ? 1f : -1f;
                    if (spSleep > 0.01f)   // (asleep: drawn in close round it, front legs folded before its face, the second pair forward under them)
                    {
                        Vector3 hl = hipList[k].localPosition; float rr = Mathf.Lerp(1f, SleepReach, spSleep);
                        fl.x = hl.x + (fl.x - hl.x) * rr; fl.z = hl.z + (fl.z - hl.z) * rr;
                        if (i == 0) fl = Vector3.Lerp(fl, new Vector3(sdk * SleepFront.x, fl.y + SleepFront.y, SleepFront.z), spSleep);   // (resting on the ground)
                        else if (i == 1) fl = Vector3.Lerp(fl, new Vector3(sdk * SleepSecond.x, fl.y, SleepSecond.z), spSleep);
                        int tk = Mathf.FloorToInt(t / SleepTwitchEvery); float tu = (t - tk * SleepTwitchEvery) / SleepTwitchFor;   // (dreaming: one leg twitches)
                        if ((tk * 5) % 8 == k && tu < 1f) fl.y += 0.07f * Mathf.Sin(Mathf.PI * tu) * spSleep;
                    }
                    if (ic >= 0f && i == 0)   // (idle: grooming a front leg at its jaws; tapping the ground ahead)
                    {
                        float gi = sdk < 0f ? 0f : 1f, gE = (IdleGroom[0].z == gi ? gE0 : 0f) + (IdleGroom[1].z == gi ? gE1 : 0f);
                        if (gE > 0f) fl = Vector3.Lerp(fl, new Vector3(sdk * IdleGroomAt.x, (spBodyY - me.y) + IdleGroomAt.y, IdleGroomAt.z + IdleDraw * Mathf.Sin(2f * Mathf.PI * IdleDrawHz * ic)), gE);
                        if (gi == IdleTap.z && tapE > 0f) { float tu = (ic - IdleTap.x) / (IdleTap.y - IdleTap.x); fl.z += IdleTapAhead * tapE; fl.y += IdleTapLift * tapE * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * tu)); }
                    }
                    if (airA > 0f) { Vector3 a8 = AirFeet[Mathf.Min(i, 3)]; fl = Vector3.Lerp(fl, new Vector3(spHome[k].x * a8.x, (spBodyY - me.y) + a8.y, spHome[k].z + a8.z), airA); }
                    if (spGrab > 0.01f && i == 0) fl = Vector3.Lerp(fl, new Vector3(grabL.x + sdk * 0.26f, grabL.y + 0.05f, grabL.z - 0.08f), spGrab);   // (its front legs round you)
                    if (spGuard > 0.01f && i <= 1)   // (its guard: front legs crossed high before its face, the next pair half up)
                    {
                        Vector3 g8 = i == 0 ? new Vector3(-0.1f, 0.38f, 1.0f) : new Vector3(0.5f, 0.05f, 0.85f);
                        float gy = spBodyY - me.y, gIn = Mathf.Lerp(1f, NwGuardIn, spNw), gDn = NwGuardDown * spNw, gAh = NwGuardAhead * spNw;   // (in a 2 x 2 tunnel: in, down, ahead)
                        Vector3 mid = new Vector3(sdk * g8.x * gIn, gy + g8.y - gDn - 0.12f * joltA, g8.z + gAh - 0.1f * joltA), sideT = fl;
                        // (to one side: that side's front and second legs high and out; the other front leg half up; the other second leg down)
                        if (sdk == gS) { Vector3 q8 = i == 0 ? new Vector3(0.55f, 0.45f, 0.85f) : new Vector3(0.82f, 0.22f, 0.55f); sideT = new Vector3(sdk * q8.x * gIn, gy + q8.y - gDn - 0.12f * joltA, q8.z + gAh - 0.1f * joltA); }
                        else if (i == 0) sideT = new Vector3(sdk * 0.22f, gy + 0.12f - 0.12f * joltA, 0.95f - 0.1f * joltA);
                        fl = Vector3.Lerp(fl, Vector3.Lerp(mid, sideT, gA), spGuard);
                    }
                    fw = transform.TransformPoint(fl);
                }
                SpiderLeg(k, fw);
                // a foot set down: a tap
                if (moving && spLastPh[k] < Swing8 && ph >= Swing8 && spWalk > 0.5f) SpiderSounds.Tap(fw);
                spLastPh[k] = ph;
            }
            // its jaws: spread and working as it bites
            float chew8 = doing == Doing.Biting || spGrab > 0.5f ? Mathf.Sin(t * 22f) * 8f : groomAny > 0f ? (-9f + Mathf.Sin(t * 15f) * 6f) * groomAny : 0f;   // (grooming: jaws working on its leg)
            if (head != null) head.localRotation = Quaternion.Euler(striking ? -stJaw : -28f * Mathf.Max(Mathf.Max(spJaw, spGuard * 1.2f), Mathf.Max(airA, spGrab)) * (1f - spSleep) + chew8, 0f, 0f);
            if (neck != null) neck.localRotation = Quaternion.identity;
        }

        // dead: its body sinks to the ground and its legs curl in over it, as a dead spider's do
        Quaternion[] spDeadFrom; float spDeadY;
        // dead (2026-11-07 21:39, user: "Lets make the dead spider roll over on it back and curell up"): it rolls over sideways (away from the
        // blow - side) onto its back in a last spasm (DeadRollFrom .. +DeadRollFor, its body flung up DeadLift as it turns, slid DeadSlide that
        // way), its legs first drawn in tight (thighs up, knees and shins folded hard, so they're short as it turns) and then, as it comes over,
        // round, drawn up together over its belly - thighs nearly straight up, knees and shin joints folded hard, feet curled in (21:45, user: "Legs for dead look funky": a wide cage till then); resting on its carapace, twitching a few times as it dies (DeadTwitch)
        const float DeadRollFrom = 0.1f, DeadRollFor = 0.9f, DeadRestY = 0.33f, DeadLift = 0.8f, DeadSlide = 0.22f, DeadTwitch = 3.5f;
        void SpiderDead(float dt)
        {
            float since = Time.time - diedAt, u = (since - DeadRollFrom) / DeadRollFor, r = Sm(u), e1 = Sm(u / 0.4f), e2 = Sm((u - 0.35f) / 0.65f);
            int n = hipList.Count;
            if (spDeadFrom == null)
            {
                spDeadFrom = new Quaternion[n * 4];
                for (int i = 0; i < n; i++) { spDeadFrom[i * 4] = hipList[i].localRotation; spDeadFrom[i * 4 + 1] = kneeList[i].localRotation; spDeadFrom[i * 4 + 2] = i < ankleList.Count ? ankleList[i].localRotation : Quaternion.identity; spDeadFrom[i * 4 + 3] = i < shinList.Count ? shinList[i].localRotation : Quaternion.identity; }
                spDeadY = body.localPosition.y;
            }
            float sd0 = side < 0f ? -1f : 1f;
            body.localPosition = new Vector3(sd0 * DeadSlide * r, Mathf.Lerp(spDeadY, DeadRestY, r) + DeadLift * Mathf.Sin(Mathf.PI * r), 0f);
            body.localRotation = Quaternion.Euler(4f * (1f - r), 0f, sd0 * 180f * r);
            float tw = since < DeadTwitch ? Mathf.Sin(since * 9f) * Mathf.Sin(since * 2.3f) * (1f - since / DeadTwitch) : 0f;   // (dying twitches)
            for (int k2 = 0; k2 < n; k2++)
            {
                int i = k2 >> 1; float sd = (k2 & 1) == 1 ? 1f : -1f, o = LegOut[Mathf.Min(i, 3)] * Mathf.Deg2Rad;
                var Y = Quaternion.Euler(0f, Mathf.Atan2(-sd * Mathf.Sin(o), -Mathf.Cos(o)) * Mathf.Rad2Deg, 0f);
                hipList[k2].localRotation = Quaternion.Slerp(Quaternion.Slerp(spDeadFrom[k2 * 4], Y * Quaternion.Euler(115f, 0f, 0f), e1), Y * Quaternion.Euler(15f + 6f * tw * (k2 % 3 - 1), 0f, 0f), e2);
                kneeList[k2].localRotation = Quaternion.Slerp(Quaternion.Slerp(spDeadFrom[k2 * 4 + 1], Quaternion.Euler(-150f, 0f, 0f), e1), Quaternion.Euler(-140f + 10f * tw * ((k2 + 1) % 2), 0f, 0f), e2);
                if (k2 < ankleList.Count) ankleList[k2].localRotation = Quaternion.Slerp(Quaternion.Slerp(spDeadFrom[k2 * 4 + 2], Quaternion.Euler(-85f, 0f, 0f), e1), Quaternion.Euler(-60f, 0f, 0f), e2);
                if (k2 < shinList.Count) shinList[k2].localRotation = Quaternion.Slerp(Quaternion.Slerp(spDeadFrom[k2 * 4 + 3], Quaternion.Euler(-85f, 0f, 0f), e1), Quaternion.Euler(-70f, 0f, 0f), e2);
            }
            if (head != null) head.localRotation = Quaternion.Euler(-10f * r, 0f, 0f);
        }

        /// <summary>A sound at at carrying reach blocks: a loud one near it sends it running; footsteps only make it watch.</summary>
        public void Hear(Vector3 at, float reach, Object source = null)
        {
            if (dead || source is Beast || doing == Doing.Fleeing) return;   // (running already: it keeps to its way)
            float d = Vector3.Distance(at, transform.position);
            if (d > reach) return;
            if (S.spider)   // (the spider: a noise draws it - it comes creeping to see)
            {
                if (doing == Doing.Grazing || doing == Doing.Walking) { doing = Doing.Stalking; lastSeen = at; until = Time.time + R(6f, 10f); }
                return;
            }
            if (S.territorial)   // (the bear runs from no noise: it stops and looks)
            {
                if (doing == Doing.Grazing || doing == Doing.Walking || doing == Doing.Resting || (doing == Doing.Sleeping && d < reach * 0.5f)) { doing = Doing.Watching; until = Time.time + R(4f, 8f); }
                return;
            }
            if (doing == Doing.Sleeping && source is PlayerNoise && d >= reach * 0.5f) return;   // (asleep, footsteps a way off don't wake it)
            bool steps = source is PlayerNoise;   // (your footsteps: it watches you, or walks off - coming too near is closeBolt's)
            if (reach >= 10f || (!steps && d < reach * 0.4f)) Flee(at, true);
            else if (doing == Doing.Grazing || doing == Doing.Walking || doing == Doing.Resting || doing == Doing.Sleeping) { doing = Doing.Watching; until = Time.time + R(4f, 8f); }
        }

        // a chicken lays an egg now and then, where it stands (not while it's running or in the air)
        void LayEgg()
        {
            if (species != Species.Chicken || Time.time < nextEgg || doing == Doing.Fleeing || airborne) return;
            nextEgg = Time.time + R(eggEvery.x, eggEvery.y);
            DroppedItems.Spawn(ItemStack.Of(ItemKind.Egg, 1), transform.position + Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, 0.1f, -0.2f), new Vector3(0f, 0.5f, 0f), 0.6f);
        }

        // ---- moving: turning to face the way it wants, and walking forward; round what's in the way

        float wantYaw, yaw;
        static readonly float[] Tries = { 0f, 40f, -40f, 80f, -80f, 120f, -120f, 160f, -160f };

        // walks backward toward heading (degrees) at speed, still turned to face (degrees) - whichever of a few headings near it is open
        // (the spider backing off, facing you - 2026-11-08). False if every way is shut.
        bool SteerBack(BlockWorld world, float dt, float heading, float face, float speed, int maxDrop)
        {
            float best = float.NaN;
            foreach (var off in Tries)
            {
                float h = heading + off;
                var f = Quaternion.Euler(0f, h, 0f) * Vector3.forward;
                if (Open(world, transform.position, f, maxDrop)) { best = h; break; }
            }
            wantYaw = face;
            yaw = Mathf.MoveTowardsAngle(yaw, face, 160f * dt);
            if (float.IsNaN(best)) return false;
            return Move(world, Quaternion.Euler(0f, best, 0f) * Vector3.forward * (speed * dt), maxDrop);
        }

        // walks toward heading (degrees) at speed, turned to whichever of a few headings near it is open; maxDrop: how far
        // down it will step (fleeing it leaps further). False if every way is shut.
        bool Steer(BlockWorld world, float dt, float heading, float speed, int maxDrop)
        {
            // (2026-11-28 22:34, user: "Cows get stuck on blocks often": the ways were only looked down from its middle, so it'd pick one its
            // long body couldn't go - Move refusing it every frame, the cow pressed against the block. Now a way must be open for its body
            // too (BodyGoes), and a way it just couldn't go is left alone a moment (wayShut) so it takes the next. First pass: open for its
            // body and not just shut; then, failing that, open from its middle as before)
            float best = float.NaN;
            for (int pass = 0; pass < 2 && float.IsNaN(best); pass++)
                foreach (var off in Tries)
                {
                    float h = heading + off;
                    var f = Quaternion.Euler(0f, h, 0f) * Vector3.forward;
                    if (!Open(world, transform.position, f, maxDrop)) continue;
                    if (pass == 0 && !S.spider && (WayShut(h) || !BodyGoes(world, h, f))) continue;
                    best = h; break;
                }
            if (float.IsNaN(best)) return false;
            wantYaw = best;
            float turn = (speed > 3f ? 320f : 110f) * dt;
            yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, turn);
            float facing = Mathf.Cos(Mathf.DeltaAngle(yaw, wantYaw) * Mathf.Deg2Rad);
            if (facing <= 0.2f) return true;   // (turning on the spot first)
            var fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            // (still turning toward the open way it found, and the way it's facing now shut - the ledge it's turning from: it goes on
            // turning, not giving up - 2026-11-09, user: "spiders ... seem to get suck standing at ledges when the have many ways to go")
            if (!Move(world, fwd * (speed * facing * dt), maxDrop))
            {
                if (facing < 0.97f) { yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, turn); return true; }
                // (facing it and still couldn't go: that way's shut a moment - next frame it turns to another, not pressing on - 2026-11-28)
                if (!S.spider && !WayShut(yaw)) { wayShutYaw = yaw; wayShutUntil = Time.time + WayShutFor; return true; }
                return false;
            }
            return true;
        }

        // a way it found it couldn't go, for a moment (Steer), and whether its body can set off along heading h: turned that way and a short
        // step on, no further into blocks than it is now (BodyIn)
        const float WayShutFor = 1.5f, WayShutWide = 35f, BodyLook = 0.3f;
        float wayShutYaw, wayShutUntil = -1f;
        bool WayShut(float h) => Time.time < wayShutUntil && Mathf.Abs(Mathf.DeltaAngle(h, wayShutYaw)) < WayShutWide;
        bool BodyGoes(BlockWorld world, float h, Vector3 f)
        {
            Vector3 p = transform.position;
            float now = BodyIn(world, p, yaw, out _), then = BodyIn(world, p + f * BodyLook, h, out _);
            return then <= BodyInEps || then < now - 0.0005f;
        }

        // is the way along dir open from p: no wall (a step of one is fine), room over it, ground not too far down, no water
        bool Open(BlockWorld world, Vector3 p, Vector3 dir, int maxDrop)
        {
            var s = S;
            for (int k = 1; k <= 2; k++)
            {
                Vector3 ahead = p + dir * (s.reach * 0.5f * k + 0.1f);
                var c = new Vector3Int(Mathf.FloorToInt(ahead.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(ahead.z));
                bool low = world.IsSolid(c);
                if (low)
                {
                    float top = c.y + world.HeightOf(c);
                    if (top - p.y > 1.05f || Blocked(world, c, 1, RoomNeeded)) return false;
                    continue;   // (a step up)
                }
                if (world.IsLiquid(c) || !Clear(world, c + Vector3Int.up, RoomNeeded - 1)) return false;
                // the ground there: no more than maxDrop down, and not water
                bool ground = false;
                for (int dy = 1; dy <= maxDrop + 1; dy++)
                {
                    var b = c + Vector3Int.down * dy;
                    if (world.IsLiquid(b)) return false;
                    if (world.IsSolid(b)) { ground = true; break; }
                }
                if (!ground) return false;
            }
            return true;
        }

        // one step along the ground (up a block if it must); false if it couldn't go
        bool Move(BlockWorld world, Vector3 step, int maxDrop)
        {
            if (step.sqrMagnitude < 1e-12f) return true;
            var s = S;
            Vector3 p = transform.position;
            var dir = step.normalized;
            if (!Open(world, p, dir, maxDrop)) return false;
            // a step up a little ahead of its nose (2026-11-04, user: "Ok lets see the animals jump up a block"): it hops up onto it (Hop);
            // a little step it walks up
            float spd = step.magnitude / Mathf.Max(1e-4f, Time.deltaTime);
            if (!s.spider && StepUpAt(world, p, dir, spd)) return true;   // (the spider walks up a step on its long legs - no hop)
            if (!s.spider && StepDownAt(world, p, dir, spd)) return true;   // (a drop ahead: it hops down off it)
            Vector3 to = p + step;
            // its middle mustn't go into a wall either (sideways of the way it's going)
            var mid = new Vector3Int(Mathf.FloorToInt(to.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(to.z));
            if (world.IsSolid(mid))
            {
                float top = mid.y + world.HeightOf(mid);
                if (top - p.y > 1.05f || Blocked(world, mid, 1, RoomNeeded)) return false;
                if (top - p.y > JumpOver && !s.spider) return StartHop(world, p, dir, mid, top);   // (come at it slantwise: it hops from here, if it can)
                to.y = top;   // (up a little step)
            }
            else if (Blocked(world, mid, 1, RoomNeeded - 1)) return false;
            // its whole body mustn't go into a block either, only its middle was checked till 2026-11-28 (see BodyIn): a step that would put
            // it further in isn't taken (one that brings it out is)
            if (!s.spider)
            {
                float inNow = BodyIn(world, p, yaw, out _), inThen = BodyIn(world, to, yaw, out _);
                if (inThen > BodyInEps && inThen > inNow - 0.0005f)
                {
                    // (its body would go into a block - brushing a corner, coming at a wall slantwise: it slides along it, the step's x or z
                    // alone, the bigger first, level - 2026-11-28, "Cows get stuck on blocks often": it stopped dead there)
                    bool xFirst = Mathf.Abs(step.x) >= Mathf.Abs(step.z);
                    for (int k = 0; k < 2; k++)
                    {
                        var part = (k == 0) == xFirst ? new Vector3(step.x, 0f, 0f) : new Vector3(0f, 0f, step.z);
                        if (part.sqrMagnitude < 1e-10f) continue;
                        var t2 = p + part;
                        var c2 = new Vector3Int(Mathf.FloorToInt(t2.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(t2.z));
                        if (world.IsSolid(c2) || Blocked(world, c2, 1, RoomNeeded - 1)) continue;
                        float g = GroundUnder(world, t2);
                        if (g <= -998f || p.y - g > 0.55f) continue;   // (not sliding off an edge)
                        float in2 = BodyIn(world, t2, yaw, out _);
                        if (in2 > BodyInEps && in2 > inNow - 0.0005f) continue;
                        transform.position = t2; moved += part.magnitude; return true;
                    }
                    return false;
                }
            }
            transform.position = to;
            moved += step.magnitude;
            return true;
        }

        // ---- its body against the blocks (2026-11-28, user: "cow stuck" - a cow half inside a grass step: only the middle of a beast was
        // ever checked against the blocks - Open, Move's `mid` - so a long body (a cow is 1.6 long) walking along a step's edge, or turning
        // beside it, went into the step and stayed there). Its body's box - solidHalf, turned with it, a little slimmer (BodyShrink) so it
        // can still brush past - from BodyFloor over its feet (over a lip it walks up, JumpOver) to the top of it: how far it's into solid
        // blocks (each block's depth along the shallowest way out, summed), and the way out (pushOut: each block's way out, by its depth,
        // along the world's x or z). Move won't step further in; Settle eases it back out if it's found in anyway.
        const float BodyFloor = 0.35f, BodyShrink = 0.9f, BodyInEps = 0.002f, BodyOutSpeed = 2.5f;
        float BodyIn(BlockWorld world, Vector3 at, float yawDeg, out Vector3 pushOut)
        {
            pushOut = Vector3.zero;
            var s = S;
            float hx = s.solidHalf.x * BodyShrink, hz = s.solidHalf.z * BodyShrink;
            float y0 = at.y + BodyFloor, y1 = at.y + s.solidUp + s.solidHalf.y;
            if (y1 <= y0) return 0f;
            float r = yawDeg * Mathf.Deg2Rad, cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            // (its right and forward along the ground, as Quaternion.Euler(0, yaw, 0) turns them)
            float ux = cs, uz = -sn, fx = sn, fz = cs;
            float ex = hx * Mathf.Abs(ux) + hz * Mathf.Abs(fx), ez = hx * Mathf.Abs(uz) + hz * Mathf.Abs(fz);
            int xa = Mathf.FloorToInt(at.x - ex), xb = Mathf.FloorToInt(at.x + ex), za = Mathf.FloorToInt(at.z - ez), zb = Mathf.FloorToInt(at.z + ez);
            int ya = Mathf.FloorToInt(y0), yb = Mathf.FloorToInt(y1 - 1e-4f);
            float total = 0f;
            for (int x = xa; x <= xb; x++)
                for (int z = za; z <= zb; z++)
                    for (int y = ya; y <= yb; y++)
                    {
                        var c = new Vector3Int(x, y, z);
                        if (!world.IsSolid(c)) continue;
                        float top = y + world.HeightOf(c);
                        if (top <= y0 || y >= y1) continue;
                        // its turned box against the block's square (the four ways that could part them); the shallowest is how far in
                        float dx = x + 0.5f - at.x, dz = z + 0.5f - at.z;
                        float px = ex + 0.5f - Mathf.Abs(dx), pz = ez + 0.5f - Mathf.Abs(dz);
                        if (px <= 0f || pz <= 0f) continue;
                        float pu = hx + 0.5f * (Mathf.Abs(ux) + Mathf.Abs(uz)) - Mathf.Abs(dx * ux + dz * uz);
                        float pf = hz + 0.5f * (Mathf.Abs(fx) + Mathf.Abs(fz)) - Mathf.Abs(dx * fx + dz * fz);
                        if (pu <= 0f || pf <= 0f) continue;
                        float depth = Mathf.Min(Mathf.Min(px, pz), Mathf.Min(pu, pf));
                        total += depth;
                        // out along the world's x or z, whichever is shallower, away from the block
                        if (px < pz) pushOut.x -= Mathf.Sign(dx) * Mathf.Min(px, depth + 0.01f);
                        else pushOut.z -= Mathf.Sign(dz) * Mathf.Min(pz, depth + 0.01f);
                    }
            return total;
        }

        // found with its body in a block (turned into it, a block put beside it, a landing): eased back out, BodyOutSpeed a second, to where
        // its feet have room and ground - or, with no way out sideways that's free, it stays (Move still lets it walk out)
        void EaseOut(BlockWorld world, float dt)
        {
            if (S.spider || dead || hopping) return;
            Vector3 p = transform.position;
            float d = BodyIn(world, p, yaw, out var push);
            if (d <= BodyInEps) return;
            if (push.sqrMagnitude < 1e-8f) push = -(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward) * d;   // (in evenly both sides: back the way it came)
            Vector3 np = p + Vector3.ClampMagnitude(push, BodyOutSpeed * dt);
            var c = new Vector3Int(Mathf.FloorToInt(np.x), Mathf.FloorToInt(np.y + 0.05f), Mathf.FloorToInt(np.z));
            if (!Clear(world, c, RoomNeeded)) return;
            float g = GroundUnder(world, np);
            if (g <= -998f || p.y - g > 1.05f) return;
            if (BodyIn(world, np, yaw, out _) >= d) return;
            transform.position = np;
        }

        // ---- up a block (2026-11-04, user: "Ok lets see the animals jump up a block", then "They look wierd" - it sprang straight up and
        // floated over till then): a little before its nose would reach a step it hops - one hop, up and forward in an arc, far enough
        // that it comes down with its hind feet over the top too. It barely moves forward at first (so its head clears the edge),
        // rises over the top and comes down onto it; its body stays level (it tipped with the arc till
        // 2026-11-05) and its legs are drawn up under it in the middle of it. A step no higher than JumpOver it just walks up.
        // Before it hops it winds up (2026-11-04, user: "lets do a little more of a build up for the jump"): coming up to the step it
        // looks up at it, then sinks into a crouch, its rear lowest, and springs out of it - the crouch let go in the first eighth of the
        // hop as its legs push off. (Quicker running.)
        // Since "the air time looks weird and lets move them closer to the block" (the same day - it rose 0.35 over the top and hung
        // there, drifting down slowly, from 0.3 further back): it stops just short of the step (HopAhead) and flies like a thrown
        // thing - up fast, slowing to just over the top (HopApex), and a short drop onto it under HopGravity; its time in the air comes
        // from that (about 0.45 s up a block). Forward it eases in (so its head clears the edge first) and keeps going to land.
        // Since "lets keep them in motion no stopping" (2026-11-05): walking or running at a step it doesn't stop - it winds up as it
        // covers the last of the way (StepUpAt looks that much further ahead), crouching as it strides, and takes off at the speed it was
        // going (hopV0). From a stand it still winds up where it stands.
        const float JumpOver = 0.3f, HopAhead = 0.08f, HopApex = 0.1f,   // (0.1 over the top since "we can probaly lower the height of the jump a bit", 2026-11-05)
                            HopGravity = 24f, WindTime = 0.65f, WindTimeChicken = 0.35f;
        // down a block (2026-11-05, user: "ok now lets see them go down a block"): walking at a drop (more than JumpOver, no more than
        // DownMost) it doesn't stop - it glances down and gathers itself as it goes (a shorter, smaller wind-up: DownWind), takes off as its
        // forefeet reach the edge (DownAhead short of it), and is thrown out over it in a little hop (DownApex over where it was) - quick
        // at first, slowing as it comes down (DownM0, DownM1: its start and end speeds against the average) - far enough that all of it,
        // rump and tail too, lands DownPast beyond the edge; it takes the bigger drop deeper in its legs (DownLand times a landing)
        const float DownAhead = 0.05f, DownApex = 0.12f, DownM0 = 1.7f, DownM1 = 0.45f, DownPast = 0.15f, DownWind = 0.4f, DownWindChicken = 0.25f,
                    DownLand = 1.35f, DownMost = 3.05f;
        // running at it (fleeing, charging - 2026-11-05, user: "lets see them do it while fleeing"): the wind-up a third as long, it takes
        // off AheadRun s of its speed further back (a chicken, all of it below the top, three times that) and bounds higher (ApexRun over the
        // top, so its feet clear the edge at speed); up or down it hops on as far as its speed carries it through the air - landing further
        // on, never checked
        const float AheadRun = 0.035f, ApexRun = 0.25f;
        const float HopPast = 0.2f;   // (how far its hind hips land past the edge going up, of its hip height - so a bigger beast's bigger feet clear it)
        bool Running => doing == Doing.Fleeing || doing == Doing.Charging;
        bool hopDown;           // (this hop is down off a drop)
        float downMin, hopK;    // (down: how far at least, from where it began winding up; how much it just carries on at its speed)
        float landK = 1f;    // (how deep this landing goes, against an ordinary one)
        float rearZ = float.NaN;   // (how far its rump and tail reach behind its middle)
        float tuck, slope, hopU, hopT, hopUp, hopD, hopRise, hopTilt, hopTuck, windT, windW, hopCrouch, hopLook;
        float windSpeed, windLeft, windGone, hopV0;   // (winding up on the move: how fast, how far to go to take off, how far come; its
                                                      // speed taking off)
        bool hopping, winding;
        List<Transform>[] legBoxes;
        float[] crouchHip, crouchKnee;   // (each leg's folding in the crouch, kept for the push-off)
        // the crouch before a hop: how far its body sinks and moves back (of how high its hind hips stand), and tips nose up (degrees)
        const float CrouchDrop = 0.12f, CrouchBack = 0.06f, CrouchPitch = 3f;
        // landing (2026-11-05, user: "lets give them more of a landing"): it takes the drop in its legs - sinking deeper, its weight thrown
        // forward onto its forelegs (nose down) - for LandTime s: down hard in the first LandDown s, and up again slowly
        const float LandDrop = 0.17f, LandBack = -0.03f, LandPitch = -4f, LandTime = 0.42f, LandDown = 0.07f;
        float landT = -1f;   // (seconds since it landed a hop; -1: not landing)
        bool landing;        // (its crouch is a landing's)

        // the gallop: RunSwing - the part of a stride a foot's in the air; RunStrideLen - how far a foot's swept back under it in its stance
        // (of its hip height); lift - how high it's swung (forelegs, hind legs); drop, bob - how much lower it runs and how much it bounds
        // (of its hip height); RunRock - degrees it rocks (nose down as its forelegs take it, up as its hind legs drive); RunMaxHz - strides a
        // second at most (a chicken RunChickenHz): a short-legged beast takes longer strides than its legs make, rather than scrabble
        const float RunSwing = 0.65f, RunStrideLen = 0.95f, RunLiftFore = 0.38f, RunLiftHind = 0.3f, RunDrop = 0.07f, RunBob = 0.06f, RunRock = 5f,
                    RunMaxHz = 4f, RunChickenHz = 7f;
        float runK, runLs = 1f;   // (how much it's galloping - eased in and out; its stride's ground in its stance)
        float HipHeight => S.bodyUp + hipList[hipList.Count - 1].localPosition.y;
        float RunStride(float speed) => Mathf.Max(RunStrideLen * HipHeight, speed * (1f - RunSwing) / (S.biped ? RunChickenHz : RunMaxHz));
        void EnsureLegBoxes()
        {
            if (legBoxes == null) { legBoxes = new List<Transform>[hipList.Count]; for (int i = 0; i < hipList.Count; i++) legBoxes[i] = BoxesUnder(hipList[i]); }
        }
        // walking (2026-11-05, user: "lets work on that walking it a bit jank" - its legs swung by set angles till then, its feet sliding and
        // dipping): its feet planted too, four beats - each foot down for most of a step, swept back at the speed it walks, then lifted a little
        // and set down ahead; its body bobbing gently twice a step and its head nodding with them (its stride from strideWalk, as before)
        const float WalkSwing = 0.35f, WalkLiftFore = 0.13f, WalkLiftHind = 0.1f, WalkDrop = 0.02f, WalkBob = 0.012f, WalkNod = 2.5f;
        float walkK;   // (how much it's walking with its feet planted - eased in and out)
        // a gait with its feet planted: w - how much of it; run - the gallop (else the walk); Ls - how far a foot's swept back in its stance
        void GaitIK(float w, bool run, float Ls)
        {
            var s = S;
            if (hipList.Count == 0) return;
            float H = HipHeight, g = gait;
            float swing = run ? RunSwing : WalkSwing, drop = run ? RunDrop : WalkDrop, bob = run ? RunBob : WalkBob;
            var bp = body.localPosition;
            bp.y += -H * drop * w + H * bob * w * (run ? 0.5f + 0.5f * Mathf.Cos(2f * Mathf.PI * (g - 0.3f)) : Mathf.Abs(Mathf.Cos(2f * Mathf.PI * g)));
            body.localPosition = bp;
            if (run) body.localRotation = body.localRotation * Quaternion.Euler(RunRock * w * Mathf.Sin(2f * Mathf.PI * (g - 0.05f)) * (s.biped ? 0.3f : 1f), 0f, 0f);
            float th = 2f * Mathf.Atan2(body.localRotation.x, body.localRotation.w), c = Mathf.Cos(-th), sn = Mathf.Sin(-th);
            for (int i = 0; i < hipList.Count; i++)
            {
                bool fore = !s.biped && i < 2;
                float off = s.biped ? i * 0.5f : run ? (fore ? 0f : 0.5f) + (i % 2) * 0.08f : i == 0 ? 0.25f : i == 1 ? 0.75f : i == 2 ? 0f : 0.5f;
                float ph = Mathf.Repeat(g + off, 1f), dz, fy;
                if (ph < swing) { float u = ph / swing, sl = Mathf.Sin(Mathf.PI * u); dz = Ls * (SwingCurve(u, swing) - 0.5f); fy = H * (fore ? (run ? RunLiftFore : WalkLiftFore) : (run ? RunLiftHind : WalkLiftHind)) * sl * Mathf.Sqrt(sl); }   // (swung forward, lifted)
                else { float u = (ph - swing) / (1f - swing); dz = Ls * (0.5f - u); fy = 0f; }   // (on the ground, swept back)
                Vector3 hp = hipList[i].localPosition;
                float l1 = -kneeList[i].localPosition.y, l2 = -ankleList[i].localPosition.y;   // (thigh, shin: hip to knee, knee to ankle)
                float footH = s.bodyUp + hp.y + kneeList[i].localPosition.y + ankleList[i].localPosition.y;   // (its ankle stands this high over its foot's place)
                float wy = fy + footH - bp.y, wz = hp.z + dz - bp.z, ty = wy * c - wz * sn, tz = wy * sn + wz * c;
                LegReach(ty - hp.y, tz - hp.z, l1, l2, !fore || s.plantigrade, out float h, out float kn);
                hipList[i].localRotation = Quaternion.Slerp(hipList[i].localRotation, Quaternion.Euler(h, 0f, 0f), w);
                kneeList[i].localRotation = Quaternion.Slerp(kneeList[i].localRotation, Quaternion.Euler(kn, 0f, 0f), w);
                if (fy == 0f) legPlant[i] += w;   // (a foot on the ground isn't eased - it'd slide)
            }
        }
        // a foot's swing forward, smoothed (2026-11-05, user: "Lets smooth out there leg movments so there not so snapy"): it leaves the
        // ground still going back at the speed it was swept back, turns, and comes down already going back again - not stopping dead at each
        // end and starting off at once; and it's lifted and set down softly (sin squared)
        static float SwingCurve(float u, float sw)
        {
            float m = -0.5f * sw / (1f - sw), u2 = u * u, u3 = u2 * u;   // (its speed at each end, against the swing's average)
            return m * (u3 - 2f * u2 + u) + (3f * u2 - 2f * u3) + m * (u3 - u2);
        }
        // its legs eased (same day): each joint follows its pose a moment (a twentieth of a second or so) behind, so a change of gait, a
        // crouch let go or a landing flows instead of snapping - but not a foot planted on the ground, which would slide
        const float LegEase = 40f;   // (22 at first - user: "They look a little floaty")
        Quaternion[] legPrevQ;
        float[] legPlant = new float[8];
        // lying down - resting, or asleep (2026-11-05, user: "Lets do sitting and sleeping"): it goes down forelegs first (its front kneeling,
        // nose down), then its hind end, and settles on its belly, its legs folded flat beside it; getting up, its hind end first (both ways
        // over LieTime). Each leg: its thigh tipped (from straight down) just far enough that its knee clears the ground (thick - how thick
        // its legs are), its shin turned flat along the ground - a foreleg's knee forward, its hoof tucked back under it; a hind leg's (a
        // chicken's, a bear's forelegs') joint back, its foot forward. Its front (or rear) kept up as high as its folding legs still need it.
        // It breathes, slower asleep. Per kind: rest, sleep - its neck and head (as neckA, headP); sink - how far its belly settles in
        struct LieKind { public Vector2 rest, sleep; public float sink, thick, tuckNeck; }
        static readonly LieKind[] LieKinds =
        {
            new LieKind { rest = new Vector2(20f, 10f), sleep = new Vector2(55f, 45f), sink = 0.01f, thick = 0.2f },   // a cow
            new LieKind { rest = new Vector2(20f, 10f), sleep = new Vector2(70f, 55f), sink = 0.01f, thick = 0.11f },   // a sheep
            new LieKind { rest = new Vector2(5f, 5f), sleep = new Vector2(10f, 20f), sink = 0.01f, thick = 0.13f },   // a pig
            new LieKind { rest = new Vector2(0f, 0f), sleep = new Vector2(-15f, 35f), sink = 0.005f, thick = 0.02f, tuckNeck = 0.035f },   // a chicken
            new LieKind { rest = new Vector2(60f, 10f), sleep = new Vector2(55f, 45f), sink = 0.02f, thick = 0.45f },   // a bear (its forepaws out in front)
            new LieKind { rest = new Vector2(0f, 0f), sleep = new Vector2(-10f, 35f), sink = 0.008f, thick = 0.03f, tuckNeck = 0.04f },   // a quail
            new LieKind { thick = 0.1f },   // (the spider never lies down)
        };
        const float LieTime = 1.6f, Breath = 1.5f;
        float lieK, sleepK, bellyH = float.NaN, neckY0 = float.NaN;
        Quaternion[] lieHipQ, lieKneeQ;
        // how high the underside of its body stands, standing (not its legs, neck or head)
        float BellyHeight()
        {
            if (!float.IsNaN(bellyH)) return bellyH;
            var own = new List<Transform>();
            foreach (var mf in body.GetComponentsInChildren<MeshFilter>(true))
            {
                bool skip = false;
                for (var p = mf.transform.parent; p != null && p != body; p = p.parent) if (p == neck || hipList.Contains(p)) { skip = true; break; }
                if (!skip && mf.gameObject.activeInHierarchy) own.Add(mf.transform);
            }
            Vector3 rp = root.localPosition, bp = body.localPosition; Quaternion rq = root.localRotation, bq = body.localRotation;
            root.localPosition = Vector3.zero; root.localRotation = Quaternion.identity; body.localPosition = new Vector3(0f, S.bodyUp, 0f); body.localRotation = Quaternion.identity;
            bellyH = LowestOf(own);
            root.localPosition = rp; root.localRotation = rq; body.localPosition = bp; body.localRotation = bq;
            return bellyH;
        }
        void Lie(float dt, float t, bool lying, bool asleep)
        {
            var s = S; var P = LieKinds[(int)species];
            lieK = Mathf.Clamp01(lieK + (lying ? 1f : runK > 0f || doing == Doing.Fleeing || doing == Doing.Charging ? -3f : -1f) * dt / LieTime);   // (bolting, it's up quicker)
            sleepK = Mathf.Clamp01(sleepK + (asleep && lieK > 0.9f ? 0.5f : -3f) * dt);
            if (lieK <= 0f || hipList.Count == 0) return;
            float r = lieK, f = s.biped ? Smooth(r) : Smooth(r * 2f), h = s.biped ? Smooth(r) : Smooth(r * 2f - 1f);   // (down: forelegs, then hind; up: hind, then forelegs)
            float drop = BellyHeight() + P.sink, zf = hipList[0].localPosition.z, zr = hipList[hipList.Count - 1].localPosition.z;
            float breathe = Mathf.Sin(t * 2f * Mathf.PI / (asleep ? Breath * 2.2f : Breath)) * 0.004f * (s.biped ? 0.5f : 1f) * Smooth(r * 2f - 1f) * (species == Species.Bear ? 2f : 1f);
            Vector3 b0 = body.localPosition; Quaternion q0 = body.localRotation;
            int n = hipList.Count;
            if (lieHipQ == null || lieHipQ.Length != n) { lieHipQ = new Quaternion[n]; lieKneeQ = new Quaternion[n]; }
            for (int i = 0; i < n; i++) { lieHipQ[i] = hipList[i].localRotation; lieKneeQ[i] = kneeList[i].localRotation; }
            EnsureLegBoxes();
            float df = f * drop, dr = h * drop;
            for (int it = 0; it < 3; it++)
            {
                float span = s.biped ? 1f : zf - zr, mid = s.biped ? df : dr + (df - dr) * (0f - zr) / span, pitch = s.biped ? 0f : Mathf.Atan2(df - dr, span) * Mathf.Rad2Deg;   // (+ nose down)
                body.localPosition = b0 - new Vector3(0f, mid - breathe, 0f);
                body.localRotation = q0 * Quaternion.Euler(pitch, 0f, 0f);
                float cp = Mathf.Cos(pitch * Mathf.Deg2Rad), sp = Mathf.Sin(pitch * Mathf.Deg2Rad);
                for (int i = 0; i < n; i++)
                {
                    hipList[i].localRotation = lieHipQ[i]; kneeList[i].localRotation = lieKneeQ[i];
                    bool fore = !s.biped && i < 2; float k = fore ? f : h;
                    if (k <= 0.001f) continue;
                    Vector3 hp = hipList[i].localPosition;
                    float l1 = -kneeList[i].localPosition.y, yh = body.localPosition.y + hp.y * cp - hp.z * sp - P.thick * 0.5f;
                    float th = Mathf.Acos(Mathf.Clamp(yh / l1, -1f, 1f)) * Mathf.Rad2Deg; bool back = !fore || s.plantigrade;
                    hipList[i].localRotation = Quaternion.Slerp(lieHipQ[i], Quaternion.Euler((back ? th : -th) - pitch, 0f, 0f), k);
                    kneeList[i].localRotation = Quaternion.Slerp(lieKneeQ[i], Quaternion.Euler(back ? -(90f + th) : 90f + th, 0f, 0f), k);
                }
                PlaceFeet();
                float digF = 0f, digH = 0f;
                for (int i = 0; i < n; i++) { float dig = -LowestOf(legBoxes[i]); if (!s.biped && i < 2) digF = Mathf.Max(digF, dig); else digH = Mathf.Max(digH, dig); }
                if (s.biped) digF = digH;
                if (digF <= 0.002f && digH <= 0.002f) break;
                df = Mathf.Max(0f, df - digF); dr = Mathf.Max(0f, dr - digH);
            }
        }
        void SmoothLegs(float dt)
        {
            int n = hipList.Count;
            if (legPrevQ == null || legPrevQ.Length != n * 3)
            {
                legPrevQ = new Quaternion[n * 3];
                for (int i = 0; i < n; i++) { legPrevQ[i * 3] = hipList[i].localRotation; legPrevQ[i * 3 + 1] = kneeList[i].localRotation; legPrevQ[i * 3 + 2] = i < ankleList.Count ? ankleList[i].localRotation : Quaternion.identity; }
            }
            float k = 1f - Mathf.Exp(-LegEase * Mathf.Max(0f, dt));
            for (int i = 0; i < n; i++)
            {
                float kL = k + (1f - k) * Mathf.Min(1f, legPlant[i]); legPlant[i] = 0f;
                for (int j = 0; j < 3; j++)
                {
                    Transform b = j == 0 ? hipList[i] : j == 1 ? kneeList[i] : i < ankleList.Count ? ankleList[i] : null;
                    if (b == null) continue;
                    if (dt > 0f) b.localRotation = Quaternion.Slerp(legPrevQ[i * 3 + j], b.localRotation, kL);
                    legPrevQ[i * 3 + j] = b.localRotation;
                }
            }
        }
        // its feet (2026-11-05, user: "lets make there hoove's/feet have a top part that connects with the leg so we can tilt/rotate the foot"):
        // each hoof or foot turned on its ankle to lie flat on the ground - whatever its leg is doing - and curled under as it's lifted
        // (FootCurl at FootLift of its hip height up), and as its legs are drawn up in the air
        // (FootDead: lifted less than this - of its hip height - it stays flat, so a foot nudged up out of the ground isn't curled back into it;
        // a short-legged quail crouched lower and lower walking without it - 2026-11-06)
        const float FootCurl = 55f, FootLift = 0.3f, FootDead = 0.06f;
        static float XAngle(Quaternion q) => 2f * Mathf.Atan2(q.x, q.w) * Mathf.Rad2Deg;
        void PlaceFeet()
        {
            if (ankleList.Count == 0 || hipList.Count == 0) return;
            var s = S;
            float H = HipHeight, tilt = -(slope + hopTilt) + XAngle(body.localRotation);
            for (int i = 0; i < ankleList.Count && i < hipList.Count; i++)
            {
                Vector3 hp = hipList[i].localPosition;
                float footH = s.bodyUp + hp.y + kneeList[i].localPosition.y + ankleList[i].localPosition.y;
                float up = transform.InverseTransformPoint(ankleList[i].position).y - footH;   // (how far its foot's off the ground)
                float curl = FootCurl * Mathf.Max(Mathf.Clamp01((up - FootDead * H) / ((FootLift - FootDead) * H)), Mathf.Max(tuck, hopTuck));
                ankleList[i].localRotation = Quaternion.Euler(-(tilt + XAngle(hipList[i].localRotation) + XAngle(kneeList[i].localRotation)) + curl, 0f, 0f);
            }
        }
        // its feet kept out of the ground (2026-11-05): a foot whose edge would dig in - its shin tipped at the end of a stride - is reached for
        // again as much higher, its leg bending to fit (two bones)
        void KeepFeetUp()
        {
            var s = S;
            EnsureLegBoxes();
            var bp = body.localPosition;
            float th = 2f * Mathf.Atan2(body.localRotation.x, body.localRotation.w), c = Mathf.Cos(th), sn = Mathf.Sin(th);
            for (int i = 0; i < hipList.Count; i++)
            {
                float dig = -LowestOf(legBoxes[i]);
                if (dig <= 0.002f) continue;
                Vector3 hp = hipList[i].localPosition;
                float l1 = -kneeList[i].localPosition.y, l2 = -ankleList[i].localPosition.y;   // (thigh, shin: hip to knee, knee to ankle)
                Quaternion hq = hipList[i].localRotation, kq = kneeList[i].localRotation;
                float h0 = 2f * Mathf.Atan2(hq.x, hq.w), k0 = 2f * Mathf.Atan2(kq.x, kq.w);
                bool back = k0 < -1e-3f || (k0 <= 1e-3f && ((!s.biped && i >= 2) || s.plantigrade || s.biped));
                // (where its foot is, in its root's frame)
                float fy0 = hp.y - l1 * Mathf.Cos(h0) - l2 * Mathf.Cos(h0 + k0), fz0 = hp.z - l1 * Mathf.Sin(h0) - l2 * Mathf.Sin(h0 + k0);
                float ry = bp.y + fy0 * c - fz0 * sn, rz = bp.z + fy0 * sn + fz0 * c, lift = 0f;
                for (int it = 0; it < 3 && dig > 0.002f; it++)
                {
                    lift += dig;
                    float wy = ry + lift - bp.y, wz = rz - bp.z, ty = wy * c + wz * sn, tz = -wy * sn + wz * c;
                    LegReach(ty - hp.y, tz - hp.z, l1, l2, back, out float h, out float kn);
                    hipList[i].localRotation = Quaternion.Euler(h, 0f, 0f); kneeList[i].localRotation = Quaternion.Euler(kn, 0f, 0f);
                    dig = -LowestOf(legBoxes[i]);
                }
            }
        }
        // two bones reaching a point (y, z) from the hip: the hip's and knee's turns (degrees; + swings the foot back) for a thigh l1 and
        // a shin l2, both hanging straight down at rest; jointBack: the knee pointing backward (a hock) rather than forward
        static void LegReach(float y, float z, float l1, float l2, bool jointBack, out float hip, out float knee)
        {
            float d = Mathf.Clamp(Mathf.Sqrt(y * y + z * z), Mathf.Abs(l1 - l2) + 1e-4f, l1 + l2 - 1e-4f);
            float aim = Mathf.Atan2(-z, -y), bend = Mathf.Acos(Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f));
            float thigh = aim + (jointBack ? bend : -bend);
            float sy = y + l1 * Mathf.Cos(thigh), sz = z + l1 * Mathf.Sin(thigh), shin = Mathf.Atan2(-sz, -sy);
            hip = thigh * Mathf.Rad2Deg; knee = (shin - thigh) * Mathf.Rad2Deg;
        }
        Vector3 hopFrom, hopDir;

        // a step up (higher than JumpOver, no more than a block, room over it) a little ahead of its nose, along dir? It hops (true).
        // speed: how fast it's going - it looks that much further ahead, as it winds up on the move (2026-11-05, user: "lets keep them
        // in motion no stopping")
        bool StepUpAt(BlockWorld world, Vector3 p, Vector3 dir, float speed)
        {
            if (hopping || winding || airborne) return false;
            var ahead = p + dir * (S.nose + 0.04f + HopAhead + speed * WindFor() + (Running ? speed * AheadRun * (S.biped ? 3f : 1f) : 0f));
            var c = new Vector3Int(Mathf.FloorToInt(ahead.x), Mathf.FloorToInt(p.y + 0.05f), Mathf.FloorToInt(ahead.z));
            if (!world.IsSolid(c)) return false;
            float top = c.y + world.HeightOf(c);
            return StartHop(world, p, dir, c, top, speed);
        }
        float WindFor() => (S.biped ? WindTimeChicken : WindTime) * (doing == Doing.Fleeing || doing == Doing.Charging ? 0.35f : 1f);
        // hops from p along dir up onto the step c (its top at top): far enough to land with its hind feet over it - less if something's
        // in the way there. False if it can't (too high, no room over it, nowhere to land)
        bool StartHop(BlockWorld world, Vector3 p, Vector3 dir, Vector3Int c, float top, float speed = 0f)
        {
            float rise = top - p.y;
            if (rise <= JumpOver || rise > 1.05f) return false;
            var s = S;
            if (Blocked(world, c, 1, RoomNeeded)) return false;
            // how far along dir to the step's near edge (where the line meets its cell)
            float edge = 0f;
            for (int ax = 0; ax < 3; ax += 2)
            {
                float d = ax == 0 ? dir.x : dir.z, o = ax == 0 ? p.x : p.z, lo = ax == 0 ? c.x : c.z;
                if (Mathf.Abs(d) < 1e-4f) continue;
                float t = ((d > 0f ? lo : lo + 1f) - o) / d;
                if (t > edge) edge = t;
            }
            float zr = hipList.Count >= 4 ? hipList[hipList.Count - 1].localPosition.z : 0f;
            bool run = Running;
            HopTimes(rise, run);
            float want = Mathf.Max(edge - zr + HopPast * HipHeight, speed * hopT);   // (far enough for its hind feet - further if its speed carries it)
            // somewhere to come down: on the top, with room over it (and its body's room), along the way
            for (float d = want; d >= edge + 0.25f; d -= 0.1f)
            {
                var land = p + dir * d;
                var lc = new Vector3Int(Mathf.FloorToInt(land.x), Mathf.FloorToInt(top + 0.05f), Mathf.FloorToInt(land.z));
                if (Blocked(world, lc, 0, RoomNeeded - 1) || !world.IsSolid(lc + Vector3Int.down)) continue;
                winding = true; windT = 0f; hopU = 0f; landT = -1f;
                hopDown = false;
                windW = WindFor();
                // (on the move it keeps going as it winds up, and hops as it gets to where its nose is just short of the step: the wind-up
                // as long as that takes - at least a quarter second - so it never stops; standing, it winds up where it stands)
                windLeft = Mathf.Max(0f, edge - s.nose - 0.04f - HopAhead - (run ? speed * AheadRun * (s.biped ? 3f : 1f) : 0f)); windGone = 0f;
                windSpeed = speed > 0.05f ? speed : 0f;
                if (windSpeed > 0f) windW = Mathf.Clamp(windLeft / windSpeed, Mathf.Min(0.25f, windW), windW);
                hopFrom = p; hopDir = dir; hopD = d; hopRise = rise;
                return true;
            }
            return false;
        }
        // a hop's time in the air and how long it rises (hopT, hopUp), for a rise (below 0: down): thrown up to its apex over the higher
        // of where it was and where it lands, and falling from there
        void HopTimes(float rise, bool run)
        {
            float peak = Mathf.Max(rise, 0f) + (rise < 0f ? DownApex : run ? ApexRun : HopApex);
            hopUp = Mathf.Sqrt(2f * peak / HopGravity); hopT = hopUp + Mathf.Sqrt(2f * (peak - rise) / HopGravity);
        }
        // how far along dir from p to where the line enters column c (its near edge)
        static float EdgeAlong(Vector3 p, Vector3 dir, Vector3Int c)
        {
            float edge = 0f;
            for (int ax = 0; ax < 3; ax += 2)
            {
                float d = ax == 0 ? dir.x : dir.z, o = ax == 0 ? p.x : p.z, lo = ax == 0 ? c.x : c.z;
                if (Mathf.Abs(d) < 1e-4f) continue;
                float t = ((d > 0f ? lo : lo + 1f) - o) / d;
                if (t > edge) edge = t;
            }
            return edge;
        }
        float WindForDown() => (S.biped ? DownWindChicken : DownWind) * (doing == Doing.Fleeing || doing == Doing.Charging ? 0.35f : 1f);
        // a drop (more than JumpOver, no more than DownMost) a little ahead of its forefeet, along dir - as far again as it covers winding
        // up at speed? It hops down off it (true), if there's somewhere to land past it
        bool StepDownAt(BlockWorld world, Vector3 p, Vector3 dir, float speed)
        {
            if (hopping || winding || airborne || hipList.Count == 0) return false;
            var s = S;
            float zf = hipList[0].localPosition.z;
            var probe = p + dir * (zf + DownAhead + 0.1f + speed * WindForDown());
            var c = new Vector3Int(Mathf.FloorToInt(probe.x), Mathf.FloorToInt(p.y - 0.5f), Mathf.FloorToInt(probe.z));   // (the space past the edge)
            if (Blocked(world, c, 0, RoomNeeded)) return false;
            float low = GroundUnder(world, new Vector3(probe.x, p.y, probe.z));
            if (low < -998f) return false;
            float drop = p.y - low;
            if (drop <= JumpOver || drop > DownMost) return false;
            for (int k = 1; k <= Mathf.CeilToInt(drop); k++) if (world.IsLiquid(c + Vector3Int.down * (k - 1))) return false;
            float edge = EdgeAlong(p, dir, c);
            if (float.IsNaN(rearZ))
            {
                if (allBoxes.Count == 0) foreach (var r in rends) if (r != null) allBoxes.Add(r.transform);
                rearZ = 0f;
                foreach (var bx in allBoxes)
                    for (int k = 0; k < 8; k++)
                    {
                        float z = transform.InverseTransformPoint(bx.TransformPoint(new Vector3((k & 1) - 0.5f, ((k >> 1) & 1) - 0.5f, ((k >> 2) & 1) - 0.5f))).z;
                        if (z < rearZ) rearZ = z;
                    }
            }
            bool run = Running;
            HopTimes(low - p.y, run);
            downMin = edge - rearZ + DownPast;
            float d = Mathf.Max(downMin, speed * hopT);   // (all of it past the edge - further if its speed carries it)
            // somewhere to come down: level with the ground it saw, open, with room over it
            var land = p + dir * d;
            if (Mathf.Abs(GroundUnder(world, new Vector3(land.x, low + 0.3f, land.z)) - low) > 0.3f) return false;
            var lc = new Vector3Int(Mathf.FloorToInt(land.x), Mathf.FloorToInt(low + 0.05f), Mathf.FloorToInt(land.z));
            if (Blocked(world, lc, 0, RoomNeeded)) return false;
            winding = true; windT = 0f; hopU = 0f; landT = -1f;
            hopDown = true;
            windW = WindForDown();
            windLeft = Mathf.Max(0f, edge - zf - DownAhead); windGone = 0f;
            windSpeed = speed > 0.05f ? speed : 0f;
            if (windSpeed > 0f) windW = Mathf.Clamp(windLeft / windSpeed, Mathf.Min(0.2f, windW), windW);
            hopFrom = p; hopDir = dir; hopD = d; hopRise = low - p.y;
            return true;
        }
        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        // just landed a hop, a frame of it: taking the drop in its legs (hopCrouch, as a landing) and coming up again as it goes on
        void LandStep(float dt)
        {
            landing = false;
            if (landT < 0f) return;
            if (winding || hopping || dead) { landT = -1f; return; }
            float l = landK * (landT < LandDown ? Smooth01(landT / LandDown) : 1f - Smooth01((landT - LandDown) / (LandTime - LandDown)));
            landT += dt;
            hopCrouch = l; landing = true;
            if (landT >= LandTime) { landT = -1f; hopCrouch = 0f; landing = false; }
        }
        // the wind-up before it, a frame of it: standing, looking up at the step, sinking into the crouch - then off
        void WindStep(BlockWorld world, float dt)
        {
            windT += dt;
            float wu = windT / Mathf.Max(0.05f, windW);
            hopLook = hopDown ? -Mathf.Min(1f, wu / 0.4f) : Mathf.Min(1f, wu / 0.35f);   // (looking up at the step - or down at the drop)
            hopCrouch = Smooth01((wu - 0.3f) / 0.7f) * (hopDown ? 0.7f : 1f);
            // (still walking the last of the way, if it was)
            float go = Mathf.Min(windSpeed * dt, windLeft);
            if (go > 0f)
            {
                Vector3 to = transform.position + hopDir * go;
                if (!world.IsSolid(Vector3Int.FloorToInt(to + Vector3.up * 0.05f))) { transform.position = to; windLeft -= go; windGone += go; moved += go; }
                else windLeft = 0f;
            }
            if (wu >= 1f)
            {
                winding = false; hopping = true; hopU = 0f; hopFrom = transform.position;
                hopD = Mathf.Max(0.3f, hopD - windGone); hopV0 = windGone > 0f ? windSpeed : 0f;   // (taking off at the speed it was going)
                // (down: thrown out fast and slowing from a walk - running, just carrying on at its speed)
                hopK = hopDown ? Mathf.Clamp01((hopV0 * hopT / Mathf.Max(0.05f, downMin - windGone) - 0.5f) / 0.5f) : 0f;
            }
        }
        // the hop, a frame of it
        void HopStep(BlockWorld world, float dt)
        {
            Vector3 was = transform.position;
            hopU = Mathf.Min(1f, hopU + dt / hopT);
            float ht = hopU * hopT;
            // (forward: going on at the speed it took off at - from a stand, eased in - and keeping on to land)
            // (down off a drop: thrown out fast, slowing as it comes down)
            float m0 = hopDown ? Mathf.Lerp(DownM0, 1f, hopK) : Mathf.Min(1.2f, hopV0 * hopT / Mathf.Max(0.05f, hopD)), m1 = hopDown ? Mathf.Lerp(DownM1, 1f, hopK) : 1f;
            float u2 = hopU * hopU, u3 = u2 * hopU;
            Vector3 to = hopFrom + hopDir * (hopD * (m0 * (u3 - 2f * u2 + hopU) + (3f * u2 - 2f * u3) + m1 * (u3 - u2)));
            to.y = hopFrom.y + HopGravity * hopUp * ht - HopGravity * ht * ht * 0.5f;   // (thrown: up fast, slowing to the apex, dropping onto the top)
            // (struck something on the way - a block put in its path: it drops where it is)
            var tc = Vector3Int.FloorToInt(to + Vector3.up * 0.05f);
            if (world.IsSolid(tc) && tc.y + world.HeightOf(tc) > to.y + 0.05f) { hopping = false; hopTilt = hopTuck = hopCrouch = hopLook = 0f; return; }
            transform.position = to;
            airborne = hopU < 1f;   // (a chicken flaps)
            Vector3 flat = to - was; flat.y = 0f;
            moved += flat.magnitude;
            hopTilt = 0f;   // (level all through it - 2026-11-05, user: "get rid of the rotation in the air"; it tipped with the arc till then)
            hopTuck = Mathf.Sin(Mathf.PI * Mathf.Max(0f, (hopU - 0.12f) / 0.88f));   // (its legs push off first, then draw up)
            hopCrouch = Mathf.Max(0f, 1f - hopU / 0.12f) * (hopDown ? 0.7f : 1f);
            hopLook = hopDown ? -Mathf.Max(0f, 1f - hopU * 2f) : Mathf.Max(0f, 1f - hopU * 1.5f);   // (head held up longer now it doesn't tip up - its nose clears the edge)
            if (hopU >= 1f) { hopping = false; hopTilt = hopTuck = hopCrouch = hopLook = 0f; vy = 0f; landT = 0f; landK = hopDown ? DownLand : 1f; }
        }

        // onto the ground under it: falling if there's nothing under it (a chicken flutters down), up out of a block put on it
        void Settle(BlockWorld world, float dt)
        {
            Vector3 p = transform.position;
            float ground = GroundUnder(world, p);
            // its forefeet and hind feet can stand at different heights - its forefeet up on a step, its hind feet still below (or
            // walking down off one): its feet's height between them, and its body tipped to match (slope, for Animate)
            slope = 0f;
            if (!dead && hipList.Count >= 4 && !S.spider)   // (the spider's feet each find their own ground - SpiderLegs)
            {
                var fw = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float zf = hipList[0].localPosition.z, zr = hipList[hipList.Count - 1].localPosition.z;
                float gF = GroundUnder(world, p + fw * (zf - 0.05f)), gR = GroundUnder(world, p + fw * (zr + 0.15f));   // (a hind foot near the edge already stepping up)
                if (gF > -998f && gR > -998f && zf - zr > 0.05f && Mathf.Abs(gF - gR) > 0.01f)
                {
                    // tipped no more than 28 degrees: the higher pair's feet kept on their ground, the lower pair's let hang; once its
                    // middle is over the higher ground it stands level on that
                    float sl = Mathf.Clamp(Mathf.Atan2(gF - gR, zf - zr) * Mathf.Rad2Deg, -28f, 28f), tn = Mathf.Tan(sl * Mathf.Deg2Rad);
                    float between = gF > gR ? gF - zf * tn : gR - zr * tn;
                    if (between > ground) { ground = between; slope = sl; }
                }
            }
            if (ground <= -998f) { if (p.y < world.WorldFloorY - 8) { Destroy(gameObject); return; } }
            // (no ground found under it because the land under it isn't loaded yet: it waits where it is, not falling down through
            // nothing to the bottom of the world - 2026-11-11)
            if (ground <= -998f && !LandUnderLoaded(world, p)) { vy = 0f; airborne = false; return; }
            airborne = p.y > ground + 0.001f;
            if (airborne)
            {
                vy -= 22f * dt;
                if (S.biped && !dead) vy = Mathf.Max(vy, -2.5f);   // (wings out: it floats down - a chicken, a quail)
                p.y = Mathf.Max(ground, p.y + vy * dt); if (p.y <= ground) vy = 0f;
            }
            else { p.y = ground; vy = 0f; }
            transform.position = p;
            // buried (a block put where it stands): up out of it, if there's room, or it's crushed
            var c = Vector3Int.FloorToInt(p + Vector3.up * 0.05f);
            if (world.IsSolid(c) && c.y + world.HeightOf(c) > p.y + 0.05f)
            {
                for (int dy = 1; dy <= 3; dy++)
                    if (Clear(world, c + Vector3Int.up * dy, RoomNeeded)) { p.y = c.y + dy; transform.position = p; return; }
                if (!dead) Die(p + Vector3.up);
                return;
            }
            EaseOut(world, dt);   // (its body in a block beside it - 2026-11-28: out of it)
        }

        // Back from a saved world (2026-11-11, user: "When spiders spwan back in from loading a save many fall to there deaths"): a spider is
        // saved just where it was - up on a ceiling or a wall too - but came back as if on the floor, its feet in the rock it was clinging
        // to: "buried", so it was put up on top of that rock (out into whatever's above - a drop) or crushed. Now, the first frame it's
        // out, if there's rock just over its back it takes hold of that ceiling, and rock right beside it, that wall (its back to it) -
        // and climbs on from there
        bool spReattached;
        void Reattach(BlockWorld world)
        {
            if (climbing || dangling || pouncing || dead) return;
            Vector3 me = transform.position;
            Vector3 fwd = AxisOf(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            Vector3 n = Vector3.zero, f = fwd;
            if (SolidAt(world, me + Vector3.up * 0.12f) && !SolidAt(world, me + Vector3.down * 0.4f)) n = Vector3.down;   // (on a ceiling)
            else
            {
                Vector3[] sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
                foreach (var d in sides)
                    if (SolidAt(world, me + d * 0.12f + Vector3.up * 0.3f) && !SolidAt(world, me - d * 0.4f + Vector3.up * 0.3f)) { n = -d; f = Vector3.up; break; }   // (on a wall)
            }
            if (n == Vector3.zero) return;   // (on the floor, as most are)
            climbing = true; surfN = n; climbFwd = f; climbStuck = 0f; spGoingDown = false; airborne = false; vy = 0f;
            climbUntil = Time.time + R(ClimbStay.x, ClimbStay.y) * 0.5f; doing = Doing.Walking;
            transform.rotation = Quaternion.LookRotation(climbFwd, surfN);
            spLastPosSet = false;
        }

        static bool LandUnderLoaded(BlockWorld world, Vector3 p)
        {
            int cs = Chunk.Size;
            var cc = new Vector3Int(Mathf.FloorToInt(p.x / cs), Mathf.FloorToInt(p.y / cs), Mathf.FloorToInt(p.z / cs));
            for (int i = 0; i < 3; i++, cc.y--)
            {
                if (cc.y * cs + cs <= world.WorldFloorY) return true;
                if (!world.IsChunkLoaded(cc)) return false;
            }
            return true;
        }

        static float GroundUnder(BlockWorld world, Vector3 p)
        {
            var c = new Vector3Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y + 0.5f), Mathf.FloorToInt(p.z));
            for (int i = 0; i < 64; i++, c.y--)
                if (world.IsSolid(c)) { float top = c.y + world.HeightOf(c); if (top <= p.y + 0.55f) return top; }
            return -999f;
        }

        // ------------------------------------------------------------------ struck, and dying

        /// <summary>Struck (by you, from where you are) for damage: it flinches and runs - and its herd with it. True if that
        /// killed it.</summary>
        public bool Hit(Vector3 from, float damage = 1f)
        {
            if (dead) return false;
            if (health < 0f) health = S.health;
            // (its legs up before it, your blow from the front: stopped with a knock of chitin, a jolt through it - and half the time it bites
            // straight back. A heavy breaks its guard: it's knocked stumbling back, its guard down a while, and the blow lands - 2026-11-12)
            if (damage > 0f && GuardStops(from))
            {
                guardJoltAt = Time.time;
                if (HeavyBlowNow())
                {
                    guardOffUntil = Time.time + GuardOffAfterBreak;
                    ClashSound.Play(transform.position + Vector3.up * S.bodyUp, ClashSound.Knock * 0.8f);
                    // (and on into it below)
                }
                else
                {
                    ClashSound.Play(transform.position + Vector3.up * S.bodyUp, ClashSound.Knock * 1.4f);
                    guardUntil = Mathf.Max(guardUntil, Time.time + 0.4f);
                    if (rng.NextDouble() < GuardBiteBack) { doing = Doing.Biting; biteAt = Time.time; bit = false; parried = false; SpiderSounds.Chatter(Mouth); }
                    return false;
                }
            }
            bool guardBroken = S.spider && doing == Doing.Guarding && Time.time < guardOffUntil;
            health -= damage;
            flinchAt = Time.time;
            if (damage > 0f) { hurtAt = Time.time; HurtSound.Play(transform.position + Vector3.up * S.bodyUp, S.hurtPitch); }   // (not for a push)
            if (S.spider)   // (the spider comes at you at once - badly hurt, it scuttles off into the dark)
            {
                if (dangling) { if (health > 0f) DropFromThread(false); }   // (struck on its thread: it drops)
                else if (holding) { holding = false; flinchAt = Time.time; if (health > 0f) Retreat(); }   // (struck while it holds you: it lets you go)
                else if (pouncing) { }   // (in the air: it comes on regardless)
                else if (health > 0f && health <= S.health * 0.25f) Flee(from, false);
                else if (health > 0f && doing != Doing.Biting && doing != Doing.Fleeing)
                {
                    if (!climbing && !airborne && damage > 0f) StartStumble(from);   // (knocked a block away from the blow first - then at you)
                    else Lunge();
                    // (struck, it may raise its legs against the next - once it's found its feet, if it's still close)
                    if (!guardBroken && damage > 0f && Time.time >= guardOffUntil && rng.NextDouble() < GuardAfterHit) guardNext = true;
                }
            }
            else if (S.territorial)   // (the bear comes for you - unless it's badly hurt: then it runs)
            {
                if (health > 0f && health <= S.health * 0.25f) Flee(from, false);
                else if (health > 0f && doing != Doing.Swiping && doing != Doing.Fleeing) Charge(false);
            }
            else Flee(from, true);   // (it runs - and its herd, from you; killed too)
            if (health <= 0f) { Die(from); return true; }
            return false;
        }

        void Die(Vector3 from)
        {
            if (climbing) LetGo();   // (killed on a wall or a ceiling: it falls)
            holding = false; pouncing = false; leapOff = false;   // (killed holding you, or in its leap: it lets go, it drops)
            if (dangling) { dangling = false; Silk(false, default, default); }   // (killed on its thread: it falls)
            hopping = winding = false; hopTilt = hopTuck = hopCrouch = hopLook = 0f;   // (killed mid-hop: it falls)
            deadWool = WoolStage;   // (a sheep's wool as it was when it died - kept with its body)
            dead = true; diedAt = Time.time;
            All.Remove(this);
            if (!Dead.Contains(this)) Dead.Add(this);
            gameObject.name = S.name + " (dead)";
            // (it goes over away from the blow)
            Vector3 away = transform.position - from; away.y = 0f;
            var right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            side = Vector3.Dot(away, right) >= 0f ? -1f : 1f;
            Noise.Make(transform.position, 6f, this);
        }

        // ------------------------------------------------------------------ a sheep's wool
        // (2026-11-05, user: "lets give the sheep wool stages"; chose four stages, three days to grow back, and more wool the fuller it is):
        // stage 0 shorn - its fleece gone, its pale stubbly skin showing - 1 short, 2 half, 3 full. Shorn with a flint knife (Right Mouse
        // held on it, BlockInteractor) it gives its wool - full 2 - 3, half 1 - 2, short 1 - and grows it back a stage a day, full again
        // after WoolDays world days. Butchered, it gives the wool it has. A new sheep is full.
        // How long since it was shorn rides with it as a marked wool item in what it carries (CreatureInventory - so it's kept when its
        // chunk unloads and with a saved world, without a new kind of save): the world day it was shorn, in sixteenths, in its wear; gone
        // once it's full again. Dead, its wool is kept in its body's kind (CorpseKind).
        public const int WoolFull = 3;
        const float WoolDays = 3f;
        const byte WoolMark = 0xA5;   // (the marked item's uses: it's no ordinary wool)
        int deadWool = -1, woolShown = -1;
        float nextWoolCheck;
        static float WorldDay => BlockWorld.Instance != null ? BlockWorld.Instance.dayCount + BlockWorld.Instance.timeOfDay : Time.time / 5400f;
        static int Day16 => Mathf.FloorToInt(WorldDay * 16f) & 0xFFFF;
        bool WoolMarkAt(out CreatureInventory inv, out int index, out ItemStack mark)
        {
            inv = null; index = -1; mark = default;
            if (!TryGetComponent(out inv)) return false;
            var items = inv.Snapshot();
            for (int i = 0; i < items.Count; i++)
                if (items[i].kind == ItemKind.Wool && items[i].uses == WoolMark) { index = i; mark = items[i]; return true; }
            return false;
        }
        /// <summary>A sheep's wool: 0 shorn, 1 short, 2 half, 3 full (other beasts 0).</summary>
        public int WoolStage
        {
            get
            {
                if (species != Species.Sheep) return 0;
                if (dead) return deadWool >= 0 ? deadWool : WoolFull;
                if (!WoolMarkAt(out var inv, out int idx, out var mark)) return WoolFull;
                float days = ((Day16 - mark.wear) & 0xFFFF) / 16f;
                int stage = Mathf.Min(WoolFull, Mathf.FloorToInt(days * WoolFull / WoolDays));
                if (stage >= WoolFull)   // (grown back: the mark gone)
                {
                    var items = inv.Snapshot(); items.RemoveAt(idx); inv.Set(items);
                }
                return stage;
            }
        }
        /// <summary>A living sheep with wool to shear?</summary>
        public bool Shearable => species == Species.Sheep && !dead && WoolStage > 0;
        /// <summary>Shorn (a flint knife): its wool tossed out beside it, and it starts growing it back. False if there's none to take.</summary>
        public bool Shear()
        {
            int stage = Shearable ? WoolStage : 0;
            if (stage <= 0) return false;
            int n = stage >= WoolFull ? Random.Range(2, 4) : stage == 2 ? Random.Range(1, 3) : 1;
            var at = transform.position + Vector3.up * (S.bodyUp + 0.1f);
            for (int i = 0; i < n; i++)
            {
                var v = new Vector3(Random.Range(-1f, 1f), Random.Range(1.5f, 2.5f), Random.Range(-1f, 1f));
                DroppedItems.Spawn(ItemStack.Of(ItemKind.Wool, 1), at + new Vector3(Random.Range(-0.2f, 0.2f), 0f, Random.Range(-0.2f, 0.2f)), v, 0.5f);
            }
            var inv = CreatureInventory.On(gameObject);
            var items = inv.Snapshot();
            items.RemoveAll(x => x.kind == ItemKind.Wool && x.uses == WoolMark);
            var mark = ItemStack.Of(ItemKind.Wool, 1); mark.uses = WoolMark; mark.wear = (ushort)Day16;
            items.Add(mark);
            inv.Set(items);
            flinchAt = Time.time;   // (a start)
            nextWoolCheck = 0f; UpdateWool();
            return true;
        }
        // its wool shown as grown (now and then - it grows by the day)
        readonly List<(Transform t, Vector3 full, Vector3 skin)> woolBoxes = new List<(Transform, Vector3, Vector3)>();
        void UpdateWool()
        {
            if (species != Species.Sheep || Time.time < nextWoolCheck) return;
            nextWoolCheck = Time.time + 1f;
            int k = WoolStage;
            if (k == woolShown) return;
            woolShown = k; bellyH = float.NaN;   // (its belly's height changes with its fleece)
            if (woolBoxes.Count == 0)
            {
                var model = BeastModels.All[(int)species];
                Vector3 SizeOf(string name) { foreach (var b in model.boxes) if (b.name == name) return b.size; return Vector3.zero; }
                Vector3 body = SizeOf("Shorn Body"), neckSkin = SizeOf("Shorn Neck");
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    string nm = r.gameObject.name;
                    Vector3 full = r.transform.localScale;
                    if (nm == "Fleece") woolBoxes.Add((r.transform, full, body));
                    else if (nm == "Neck") woolBoxes.Add((r.transform, full, neckSkin));
                    else if (nm == "Wool Cap" || nm == "Leg Wool") woolBoxes.Add((r.transform, full, full * 0.55f));
                }
            }
            float u = k <= 0 ? 0f : (k - 1f) / (WoolFull - 1f);   // (out from just over its skin to full)
            foreach (var (t, full, skin) in woolBoxes)
            {
                t.gameObject.SetActive(k > 0);
                t.localScale = new Vector3(Mathf.Lerp(Mathf.Min(full.x, skin.x * 1.08f), full.x, u), Mathf.Lerp(Mathf.Min(full.y, skin.y * 1.08f), full.y, u), Mathf.Lerp(Mathf.Min(full.z, skin.z * 1.08f), full.z, u));
            }
        }

        // what it leaves, butchered (since 2026-10-29 17:59, user: "lets look at animal drop and make them better lets start with bones" -
        // chose "Butcher the body"; it fell from it by itself a moment after it died till then): its raw meat, what else it gives, and its
        // bones - a cow 1 - 2 Large Bones and a Medium; a sheep or a pig 1 - 2 Medium Bones; a chicken 1 - 2 Small - tossed up out of the
        // body onto the ground beside it
        void Leave()
        {
            dropped = true;
            var s = S;
            var all = new List<ItemStack>();
            // its meat in crude cuts, all a flint knife can make (18:08, user: "Since we only have a flint knife lets make a set of small medium
            // and large crude cuts" - BeastItems.RawCut; Raw Meat by count, s.meat, till then): a cow a large cut and 1 - 2 medium; a sheep a
            // medium and maybe a small; a pig a large and 0 - 2 small; a chicken a small
            void Cuts(int cut, int lo, int hi) { int n = Random.Range(lo, hi + 1); for (int i = 0; i < n; i++) all.Add(BeastItems.RawCut(species, cut)); }
            switch (species)
            {
                case Species.Cow: Cuts(2, 1, 1); Cuts(1, 1, 2); break;
                case Species.Sheep: Cuts(1, 1, 1); Cuts(0, 0, 1); break;
                case Species.Pig: Cuts(2, 1, 1); Cuts(0, 0, 2); break;
                case Species.Bear: Cuts(2, 2, 2); Cuts(1, 1, 2); break;   // (two large cuts and 1 - 2 medium - 2026-10-31)
                case Species.Spider: Cuts(1, 2, 3); break;   // (the meat of its legs: 2 - 3 medium cuts - 2026-11-07)
                default: Cuts(0, 1, 1); break;
            }
            int ne = s.extraKind == ItemKind.Empty ? 0 : Mathf.Max(0, Random.Range(s.extra.x, s.extra.y + 1));
            if (species == Species.Sheep)   // (its wool as grown: full 1 - 2, half 1, short 0 - 1, shorn none - 2026-11-05)
            {
                int w = WoolStage;
                ne = w >= WoolFull ? Random.Range(1, 3) : w == 2 ? 1 : w == 1 ? Random.Range(0, 2) : 0;
            }
            for (int i = 0; i < ne; i++) all.Add(ItemStack.Of(s.extraKind, 1));
            switch (species)
            {
                case Species.Cow: all.Add(ItemStack.Of(ItemKind.LargeBone, Random.Range(1, 3))); all.Add(ItemStack.Of(ItemKind.MediumBone, 1)); break;
                case Species.Sheep: case Species.Pig: all.Add(ItemStack.Of(ItemKind.MediumBone, Random.Range(1, 3))); break;
                case Species.Bear: all.Add(ItemStack.Of(ItemKind.LargeBone, Random.Range(1, 3))); all.Add(ItemStack.Of(ItemKind.MediumBone, Random.Range(1, 3))); break;
                case Species.Quail: all.Add(ItemStack.Of(ItemKind.SmallBone, 1)); break;   // (one small bone - 2026-11-06)
                case Species.Spider: break;   // (no bones - its shell is its skeleton: its chitin, below)
                default: all.Add(ItemStack.Of(ItemKind.SmallBone, Random.Range(1, 3))); break;
            }
            // and its fat (21:35, user: "Lets add fat as an item"; chose every animal, a pig the most): a pig 2 - 3, a cow 1 - 2, a sheep 1 - 2,
            // a chicken 0 - 1
            int nf = species == Species.Quail || species == Species.Spider ? 0 : species == Species.Bear ? Random.Range(3, 5) : species == Species.Pig ? Random.Range(2, 4) : species == Species.Cow || species == Species.Sheep ? Random.Range(1, 3) : Random.Range(0, 2);
            // (in sizes since 2026-10-30 01:48, user: "lets cut fat and tallow up into small medium and large": a pig's first piece large, the rest
            // medium; a cow's medium; a sheep's first medium, the rest small; a chicken's small)
            for (int fp = 0; fp < nf; fp++)
                all.Add(BeastItems.FatPiece(species == Species.Bear ? (fp < 2 ? 2 : 1) : species == Species.Pig ? (fp == 0 ? 2 : 1) : species == Species.Cow ? 1 : species == Species.Sheep ? (fp == 0 ? 1 : 0) : 0));   // (a bear the fattest: 3 - 4, two large - 2026-10-31)
            // a bear's claws and teeth (2026-10-31, user chose them): 2 - 4 claws, 1 - 3 teeth
            if (species == Species.Bear)
            {
                all.Add(ItemStack.Of(ItemKind.BearClaw, Random.Range(2, 5)));
                all.Add(ItemStack.Of(ItemKind.BearTooth, Random.Range(1, 4)));
            }
            // a spider's silk, fangs and plates of its shell (2026-11-07, user chose new spider parts): 3 - 5 silk, its 2 fangs, 2 - 3 chitin
            if (species == Species.Spider)
            {
                all.Add(ItemStack.Of(ItemKind.SpiderSilk, Random.Range(3, 6)));
                all.Add(ItemStack.Of(ItemKind.SpiderFang, 2));
                all.Add(ItemStack.Of(ItemKind.SpiderChitin, Random.Range(2, 4)));
                // and its legs (2026-11-07 21:37, user: "lets add spider legs as an item ... it works like sticks"; chose all sizes, as many as the
                // tool's tier allows): 2 - 4 with the flint knife (tier 1), 4 - 6 at tier 2, 6 - 8 at 3 or more - SpiderLeg
                all.AddRange(Forgotten.Player.SpiderLeg.Butchered(butcherTier));
                all.Add(ItemStack.Of(ItemKind.SpiderHead, 1));   // (and its head, every time - 2026-11-07 22:03, user: "Ok now lets do a spiders head")
            }
            var at = transform.position + Vector3.up * (species == Species.Spider ? 0.45f : s.lift + 0.2f);
            foreach (var st in all)
                for (int i = 0; i < st.count; i++)
                {
                    var v = new Vector3(Random.Range(-1.2f, 1.2f), Random.Range(2f, 3f), Random.Range(-1.2f, 1.2f));
                    DroppedItems.Spawn(st.With(1), at + new Vector3(Random.Range(-0.25f, 0.25f), 0f, Random.Range(-0.25f, 0.25f)), v, 0.5f);
                }
        }

        int butcherTier = 1;   // (the tier of the tool it's butchered with: a spider's legs by it - SpiderLeg.Butchered, 2026-11-07 21:37)
        /// <summary>Has it been butchered (its meat, hide and bones taken)?</summary>
        public bool Butchered => dropped;
        /// <summary>Butchered with a knife (BlockInteractor, 2026-10-29): what it gives tossed out beside it, and the body gone. False if
        /// it's alive, or done already.</summary>
        public bool Butcher(int tier = 1)
        {
            if (!dead || dropped) return false;
            butcherTier = tier;   // (how many legs a spider gives - 2026-11-07 21:37)
            Leave();
            Destroy(gameObject);
            return true;
        }

        /// <summary>Its body lying dead: the box round it (the world's axes) - for aiming at it and its outline.</summary>
        public bool DeadBounds(out Vector3 centre, out Vector3 half)
        {
            centre = default; half = default;
            if (!dead || dropped || root == null) return false;
            bool any = false; var b = new Bounds();
            foreach (var r in rends)   // (its own renderers - not a fresh array each frame, for aiming)
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) return false;
            centre = b.center; half = b.extents + new Vector3(0.02f, 0.02f, 0.02f);
            return true;
        }
        /// <summary>The nearest dead, unbutchered farm animal along a ray within max blocks (dist: how far), or null.</summary>
        public static Beast PickDead(Vector3 origin, Vector3 dir, float max, out float dist)
        {
            Beast best = null; dist = max;
            foreach (var a in Dead)
            {
                if (a == null || !a.DeadBounds(out var c, out var h)) continue;
                if (Torches.RayBox(origin, dir, c - h, c + h, out float t) && t >= 0f && t < dist) { dist = t; best = a; }
            }
            return best;
        }

        // ------------------------------------------------------------------ hit boxes, and being solid

        /// <summary>Its body's box, for the aim outline (turned with it).</summary>
        public Vector3 HitCentre => S.spider ? SpiderSolidCentre : transform.position + Vector3.up * S.solidUp;
        public Vector3 HitHalf => S.solidHalf + new Vector3(0.02f, 0.02f, 0.02f);
        public Quaternion HitRotation => S.spider && body != null ? body.rotation : Quaternion.Euler(0f, yaw, 0f);   // (the spider's: turned with its body)

        /// <summary>Does this box (the unit cube under the matrix) touch its body or head?</summary>
        // a better hit box for the spider (2026-11-07 21:15, user: "Lets see a better hit box for it"): struck anywhere on its body - carapace,
        // raised head, abdomen and its rear, jaws - and on its legs' long bones (which also push you aside: LegPush); its solid body
        // (what you're pushed out of - PushOut, HitCentre) fitted round its carapace and abdomen and going with its body as it moves, rears,
        // stumbles or climbs (SpiderSolidCentre)
        readonly List<Transform> legHitParts = new List<Transform>();
        // (the middle of its solid body: round its carapace and abdomen, with its body)
        Vector3 SpiderSolidCentre => body != null ? body.TransformPoint(new Vector3(0f, S.solidUp - S.bodyUp, -0.09f)) : transform.position + Vector3.up * S.solidUp;

        public bool Touches(Matrix4x4 box)
        {
            if (dead) return false;
            foreach (var p in hitParts) if (p != null && BoxHit.Overlap(box, p.localToWorldMatrix)) return true;
            return false;
        }
        /// <summary>Draws its hit boxes (F3).</summary>
        public void DrawParts(HitBoxView view, Color c) { foreach (var p in hitParts) if (p != null) view.Draw(p.localToWorldMatrix, c); }

        /// <summary>The nearest living farm animal along a ray within max blocks (dist: how far), or null.</summary>
        public static Beast Pick(Vector3 origin, Vector3 dir, float max, out float dist)
        {
            Beast best = null; dist = max;
            foreach (var a in All)
            {
                if (a == null || a.dead || a.root == null) continue;
                foreach (var p in a.hitParts)
                {
                    if (p == null) continue;
                    var inv = p.worldToLocalMatrix;
                    Vector3 o = inv.MultiplyPoint3x4(origin), d = inv.MultiplyVector(dir);
                    if (Torches.RayBox(o, d, new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, 0.5f), out float t) && t >= 0f && t < dist) { dist = t; best = a; }
                }
            }
            return best;
        }

        /// <summary>How far (sideways) to move a body (feet at feet, a square 2·radius across, height high) so it's in no
        /// living farm animal: each its body's box, from the ground to its back, turned with it. Zero if it's in none.</summary>
        public static Vector3 PushOut(Vector3 feet, float radius, float height)
        {
            Vector3 push = Vector3.zero;
            foreach (var a in All)
            {
                if (a == null || a.dead || a.root == null) continue;
                var s = a.S;
                var rot = Quaternion.Euler(0f, s.spider && a.body != null ? a.body.eulerAngles.y : a.yaw, 0f);
                Vector3 c = s.spider ? a.SpiderSolidCentre : a.transform.position + Vector3.up * s.solidUp, h = s.solidHalf;   // (the spider's: with its body)
                if (feet.y >= c.y + h.y - 0.05f || feet.y + height <= c.y - h.y) continue;
                Vector3 rx = rot * Vector3.right, rz = rot * Vector3.forward;
                Vector3 d = new Vector3(feet.x + push.x - c.x, 0f, feet.z + push.z - c.z);
                float best = float.MaxValue; Vector3 bestAxis = Vector3.zero; bool apart = false;
                for (int k = 0; k < 4 && !apart; k++)
                {
                    Vector3 ax = k == 0 ? Vector3.right : k == 1 ? Vector3.forward : k == 2 ? rx : rz;
                    float along = Vector3.Dot(d, ax);
                    float mine = radius * (Mathf.Abs(ax.x) + Mathf.Abs(ax.z));
                    float its = h.x * Mathf.Abs(Vector3.Dot(rx, ax)) + h.z * Mathf.Abs(Vector3.Dot(rz, ax));
                    float overlap = mine + its - Mathf.Abs(along);
                    if (overlap <= 0f) { apart = true; break; }
                    if (overlap < best) { best = overlap; bestAxis = along >= 0f ? ax : -ax; }
                }
                if (apart) continue;
                push += bestAxis * best;
            }
            foreach (var a in All) if (a != null && !a.dead && a.root != null && a.S.spider) push += a.LegPush(feet + push, radius, height);
            push.y = 0f;
            return Vector3.ClampMagnitude(push, 0.5f);
        }

        // Its legs solid too (2026-11-10, user: "lets make his legs be a clossion hit box"): each leg box (thigh, shin, foot - the same ones
        // you hit) as a rod down its length, LegSolidMin thick at least; you can't walk through one - pushed out sideways, off where the
        // rod passes by you, between your feet and the top of your head. (Standing on one isn't a thing: you're only pushed aside)
        const float LegSolidMin = 0.08f;
        Vector3 LegPush(Vector3 feet, float radius, float height)
        {
            Vector3 push = Vector3.zero;
            foreach (var p in legHitParts)
            {
                if (p == null) continue;
                var m = p.localToWorldMatrix;
                Vector3 cx = m.GetColumn(0), cy = m.GetColumn(1), cz = m.GetColumn(2), mid = m.GetColumn(3);
                float lx = cx.magnitude, ly = cy.magnitude, lz = cz.magnitude;
                Vector3 axis; float thick;
                if (lx >= ly && lx >= lz) { axis = cx; thick = (ly + lz) * 0.25f; }
                else if (ly >= lz) { axis = cy; thick = (lx + lz) * 0.25f; }
                else { axis = cz; thick = (lx + ly) * 0.25f; }
                thick = Mathf.Max(thick, LegSolidMin);
                Vector3 a = mid - axis * 0.5f, b = mid + axis * 0.5f;
                // (just the part of it between your feet and your head)
                float lo = feet.y + 0.05f, hi = feet.y + height, ta = 0f, tb = 1f;   // (a foot's tip flat on the ground under you doesn't count)
                if (Mathf.Abs(b.y - a.y) > 1e-4f)
                {
                    float t0 = (lo - a.y) / (b.y - a.y), t1 = (hi - a.y) / (b.y - a.y);
                    if (t0 > t1) { float q = t0; t0 = t1; t1 = q; }
                    ta = Mathf.Max(ta, t0); tb = Mathf.Min(tb, t1);
                    if (ta > tb) continue;
                }
                else if (a.y < lo - thick || a.y > hi + thick) continue;
                Vector3 pa = Vector3.Lerp(a, b, ta), pb = Vector3.Lerp(a, b, tb);
                // (nearest point of it to you, across)
                Vector2 P = new Vector2(feet.x + push.x, feet.z + push.z), A = new Vector2(pa.x, pa.z), B = new Vector2(pb.x, pb.z), AB = B - A;
                float u = AB.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(P - A, AB) / AB.sqrMagnitude) : 0f;
                Vector2 off = P - (A + AB * u); float d = off.magnitude, need = radius + thick;
                if (d >= need) continue;
                Vector2 dir;
                if (d > 1e-4f) dir = off / d;
                else { Vector3 c = SpiderSolidCentre; Vector2 away = P - new Vector2(c.x, c.z); dir = away.sqrMagnitude > 1e-8f ? away.normalized : Vector2.right; }   // (right on it: away from its body)
                float by = need - d;
                push += new Vector3(dir.x, 0f, dir.y) * by;
            }
            return push;
        }

        // ------------------------------------------------------------------ how it looks

        Transform root, body, neck, head, tail, jaw;
        Quaternion jawRest = Quaternion.identity;
        readonly List<Transform> hipList = new List<Transform>(), kneeList = new List<Transform>(), ankleList = new List<Transform>(), shinList = new List<Transform>(), ears = new List<Transform>(), wings = new List<Transform>(), lids = new List<Transform>();
        readonly List<Transform> hitParts = new List<Transform>();
        readonly List<Renderer> rends = new List<Renderer>();
        readonly OwnMaterials own = new OwnMaterials();
        static readonly Dictionary<Species, Material> mats = new Dictionary<Species, Material>();
        static readonly Dictionary<(Species, int), Mesh> meshes = new Dictionary<(Species, int), Mesh>();

        static Material MaterialFor(Species s)
        {
            if (mats.TryGetValue(s, out var m) && m != null) return m;
            var spec = SpecOf(s);
            var skin = Resources.Load<Texture2D>(spec.skin);
            var bumps = Resources.Load<Texture2D>(spec.skin + "_Normal");
            var lit = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(lit) { name = spec.name + " Skin" };
            if (skin != null) { m.SetTexture("_BaseMap", skin); m.mainTexture = skin; }
            else m.color = new Color(0.7f, 0.6f, 0.5f);
            if (bumps != null && m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", bumps);
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            mats[s] = m;
            return m;
        }

        // the spider's eyes very reflective (2026-11-07 20:23, user: "Lets make the eyes very refective"): its skin on the Forgotten/Beast Eye
        // shader - glossy, a hard glint of every light, and eyeshine thrown straight back at a light near you (your torch), so they catch it
        // in the dark; its skin as it was if that shader isn't to be found
        static readonly Dictionary<Species, Material> eyeMats = new Dictionary<Species, Material>();
        static Material EyeMaterialFor(Species s, Material skin)
        {
            if (eyeMats.TryGetValue(s, out var m) && m != null) return m;
            var sh = Shader.Find("Forgotten/Beast Eye");
            if (sh == null) return skin;
            m = new Material(sh) { name = SpecOf(s).name + " Eyes" };
            if (skin != null && skin.mainTexture != null) { m.SetTexture("_BaseMap", skin.mainTexture); m.mainTexture = skin.mainTexture; }
            eyeMats[s] = m;
            return m;
        }

        // Its skin is laid on as the player's is (2026-10-28 21:08, user: "Lets look at the player model and make them fit"): each
        // box has its own unfolded faces on the sheet at the player's 60 px a block - top and bottom side by side, over
        // [+x][front][-x][back] - painted for where they are on the body (BeastModels, made by Claude's fit/gen.py).
        // Faces +x -x +y -y +z -z: the normal, the picture's right and its down, on a unit cube.
        static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly Vector3[] FaceU = { Vector3.forward, Vector3.back, Vector3.left, Vector3.left, Vector3.left, Vector3.right };
        static readonly Vector3[] FaceV = { Vector3.down, Vector3.down, Vector3.forward, Vector3.back, Vector3.down, Vector3.down };

        // a unit box (scaled to its size by its transform), its faces' pictures where BeastModels says on the sheet; vertex colours
        // black (the torch shader's fire glow and coals read them: none here)
        static Mesh BoxMesh(Species sp, int index)
        {
            if (meshes.TryGetValue((sp, index), out var m) && m != null) return m;
            var model = BeastModels.All[(int)sp];
            var b = model.boxes[index];
            float W = model.sheetW, H = model.sheetH;
            // each face's rectangle on the sheet (x, y from the top left; w, h)
            var rects = new[]
            {
                new RectInt(b.x, b.y + b.d, b.d, b.h), new RectInt(b.x + b.d + b.w, b.y + b.d, b.d, b.h),
                new RectInt(b.x + b.d, b.y, b.w, b.d), new RectInt(b.x + b.d + b.w, b.y, b.w, b.d),
                new RectInt(b.x + b.d, b.y + b.d, b.w, b.h), new RectInt(b.x + 2 * b.d + b.w, b.y + b.d, b.w, b.h),
            };
            const float Inset = 0.02f;   // (a fiftieth of a pixel in from each edge: no bleeding from the next face)
            var verts = new Vector3[24]; var uvs = new Vector2[24]; var cols = new Color[24]; var tris = new int[36];
            for (int f = 0; f < 6; f++)
            {
                Vector3 n = FaceN[f], u = FaceU[f], v = FaceV[f];
                var r = rects[f];
                for (int c = 0; c < 4; c++)
                {
                    float a = c == 1 || c == 2 ? 1f : 0f, e = c >= 2 ? 1f : 0f;   // (corners (0,0) (1,0) (1,1) (0,1) along right, down)
                    int i = f * 4 + c;
                    verts[i] = n * 0.5f + u * (a - 0.5f) + v * (e - 0.5f);
                    float px = r.x + a * r.width + (a > 0f ? -Inset : Inset), py = r.y + e * r.height + (e > 0f ? -Inset : Inset);
                    uvs[i] = new Vector2(px / W, 1f - py / H);
                    cols[i] = new Color(0f, 0f, 0f, 1f);
                }
                // wound to face out (Unity's front faces: the triangle's cross product along the face's normal)
                int o = f * 4;
                bool outward = Vector3.Dot(Vector3.Cross(verts[o + 1] - verts[o], verts[o + 2] - verts[o]), n) > 0f;
                if (outward) { tris[f * 6] = o; tris[f * 6 + 1] = o + 1; tris[f * 6 + 2] = o + 2; tris[f * 6 + 3] = o; tris[f * 6 + 4] = o + 2; tris[f * 6 + 5] = o + 3; }
                else { tris[f * 6] = o; tris[f * 6 + 1] = o + 2; tris[f * 6 + 2] = o + 1; tris[f * 6 + 3] = o; tris[f * 6 + 4] = o + 3; tris[f * 6 + 5] = o + 2; }
            }
            m = new Mesh { name = model.name + " " + b.name };
            m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            meshes[(sp, index)] = m;
            return m;
        }

        Transform Pivot(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        // Its feet at the root; +z forward; sizes in blocks, true to the player (a block ~1.2 m). Built from its model's pivots
        // and boxes (BeastModels): the body, hips and knees in leg order (left fore, right fore, left hind, right hind), the neck,
        // head (and nose), ears (left first), tail, a chicken's wings (left first), and a bear's jaw.
        void Build()
        {
            var mat = MaterialFor(species);
            var model = BeastModels.All[(int)species];
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root = Pivot(transform, model.name + " Body", Vector3.zero);
            var nodes = new Transform[model.nodes.Length];
            allNodes = nodes; nodeRoles = new BeastModels.Role[nodes.Length];
            for (int i = 0; i < nodes.Length; i++) nodeRoles[i] = model.nodes[i].role;
            for (int i = 0; i < nodes.Length; i++)
            {
                var n = model.nodes[i];
                var t = Pivot(n.parent < 0 ? root : nodes[n.parent], n.role.ToString(), n.at);
                t.localRotation = Quaternion.Euler(n.rot);
                nodes[i] = t;
                switch (n.role)
                {
                    case BeastModels.Role.Body: body = t; break;
                    case BeastModels.Role.Hip: hipList.Add(t); break;
                    case BeastModels.Role.Knee: kneeList.Add(t); break;
                    case BeastModels.Role.Ankle: ankleList.Add(t); break;   // (each foot's - 2026-11-05)
                    case BeastModels.Role.Shin: shinList.Add(t); break;   // (the spider's second bend - 2026-11-07)
                    case BeastModels.Role.Neck: neck = t; break;
                    case BeastModels.Role.Head: head = t; break;
                    case BeastModels.Role.Ear: ears.Add(t); break;
                    case BeastModels.Role.Tail: tail = t; break;
                    case BeastModels.Role.Wing: wings.Add(t); break;
                    case BeastModels.Role.Lid: lids.Add(t); break;
                    case BeastModels.Role.Jaw: jaw = t; jawRest = t.localRotation; break;   // (the bear's - 2026-10-31)
                }
            }
            for (int i = 0; i < model.boxes.Length; i++)
            {
                var b = model.boxes[i];
                var go = new GameObject(b.name);
                go.transform.SetParent(nodes[b.node], false);
                go.transform.localPosition = b.c;
                go.transform.localRotation = Quaternion.Euler(b.euler);
                go.transform.localScale = b.size;
                go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(species, i);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;   // (no eye shine any more - 2026-11-10, user: "lets get rid of the eyes shine"; EyeMaterialFor kept, unused)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                rends.Add(r);
                if (b.hit) { hitParts.Add(go.transform); if (S.spider && (b.name == "Femur" || b.name == "Tibia" || b.name == "Metatarsus")) legHitParts.Add(go.transform); }
                if (b.name == "Spinnerets") spinT = go.transform;   // (where its thread comes from)
            }
            own.Take(rends);
            own.Sky(sky);
            neckA = S.graze.x; headP = S.graze.y;   // (it begins grazing)
        }

        void UpdateSky(BlockWorld world)
        {
            if (Time.time < nextSky) return;
            nextSky = Time.time + 0.3f;
            Vector3 c = transform.position + Vector3.up * (S.bodyUp + 0.2f);
            sky = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            own.Sky(sky);
        }

        // hurt: dark red, fading over a second (HurtFlash)
        void UpdateHurtFlash()
        {
            float f = HurtFlash.Amount(hurtAt);
            if (f <= 0f && flashShown <= 0f) return;
            flashShown = f;
            own.Tint(f, HurtFlash.Tint);
        }

        // ---- poses: the neck's angle from upright (forward +), the head's pitch in the world (down +), its turn; the gait
        float blinkAt = -9f, nextBlink = 1f, animYaw = float.NaN, tip, neckA, headP, headYaw, gait, chewT, earAt, nextEar, glanceYaw, peckAt, nextPeck;

        void Animate(float dt)
        {
            var s = S;
            float t = Time.time;
            bool running = doing == Doing.Fleeing || doing == Doing.Charging;
            bool lying = Lying, asleep = doing == Doing.Sleeping;
            Vector2 want = lying ? (asleep ? LieKinds[(int)species].sleep : LieKinds[(int)species].rest) : doing == Doing.Grazing ? s.graze : doing == Doing.Watching ? s.watch : running ? s.fleePose : doing == Doing.Warning ? new Vector2(105f, 30f)
                : doing == Doing.Swiping ? new Vector2(70f, -5f) : s.walkPose;   // (the bear warning: head low; swiping: thrown up and forward)
            float k = 1f - Mathf.Exp(-(running || t - flinchAt < 0.4f ? 8f : lying || lieK > 0f ? 4f : 3f) * dt);
            neckA = Mathf.Lerp(neckA, want.x, k); headP = Mathf.Lerp(headP, want.y, k);

            // its face turned to you, watching (from where its head is, in its own frame) - or, walking off, a glance back now and then
            float wantYawHead = 0f;
            if ((doing == Doing.Watching || doing == Doing.Resting || doing == Doing.Wary || doing == Doing.Warning || doing == Doing.BackingOff) && YouAt(out var you, out _))
            {
                Vector3 to = Quaternion.Euler(0f, -yaw, 0f) * (you + Vector3.up * 1.2f - head.position);
                float a = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                if (doing == Doing.Watching || doing == Doing.Resting) wantYawHead = Mathf.Clamp(a, -80f, 80f);
                else if (doing == Doing.Warning) wantYawHead = Mathf.Clamp(a, -40f, 40f) + Mathf.Sin((t - warnedAt) * 2.4f) * 22f;   // (its head swung low from side to side)
                else
                {
                    if (t >= nextGlance) { nextGlance = t + R(1.2f, 3f); glanceYaw = Mathf.Clamp(a, -75f, 75f); }
                    wantYawHead = t < nextGlance - 0.6f ? glanceYaw * 0.3f : glanceYaw;
                }
            }
            headYaw = Mathf.Lerp(headYaw, wantYawHead, 1f - Mathf.Exp(-(S.biped ? 6f : 2f) * dt));   // (a bird's head quick)

            root.localPosition = Vector3.zero; root.localRotation = Quaternion.Euler(-(slope + hopTilt), 0f, 0f);   // (tipped walking down a step, or hopping up one)
            body.localPosition = new Vector3(0f, s.bodyUp, 0f); body.localRotation = Quaternion.identity;

            // legs: a four-legged walk is four beats (left hind, left fore, right hind, right fore), a run a bound; two legs take turns.
            // Turning on the spot it steps round too (2026-10-28 21:27, user: "Lets see them turn in place"): its turn counts as
            // ground its feet cover (round turnRadius), its forefeet stepping out toward the turn and its hind feet away - pivoting
            // about its middle; a chicken treads in place.
            float turnRate = float.IsNaN(animYaw) || dt <= 0f ? 0f : Mathf.DeltaAngle(animYaw, yaw) / dt;
            animYaw = yaw;
            float turnTravel = Mathf.Abs(turnRate) * Mathf.Deg2Rad * dt * s.turnRadius;
            float travel = moved + turnTravel;
            float speed = dt > 0f ? travel / dt : 0f;
            float sideFrac = travel > 1e-6f ? turnTravel / travel : 0f, turnDir = Mathf.Sign(turnRate);
            bool run = dt > 0f && moved / dt > 2.5f;
            if (run && dt > 0f) runLs = RunStride(travel / dt);
            gait += travel * (run ? (1f - RunSwing) / runLs : s.strideWalk);   // (running: its stride as long as its legs make it)
            float A = run ? s.swingRun : s.swingWalk, swing = run ? 0.45f : 0.35f;
            for (int i = 0; i < hipList.Count; i++)
            {
                if (speed < 0.05f)
                {
                    hipList[i].localRotation = Quaternion.Slerp(hipList[i].localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
                    kneeList[i].localRotation = Quaternion.Slerp(kneeList[i].localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
                    continue;
                }
                float off = s.biped ? i * 0.5f : run ? (i < 2 ? 0f : 0.5f) + (i % 2) * 0.08f : i == 0 ? 0.25f : i == 1 ? 0.75f : i == 2 ? 0f : 0.5f;
                float ph = Mathf.Repeat(gait + off, 1f), up, kn;
                if (ph < swing) { float u = ph / swing, e = u * u * (3f - 2f * u); up = Mathf.Lerp(A, -A, e); kn = Mathf.Sin(u * Mathf.PI) * (run ? s.kneeRun : s.kneeWalk); }
                else { float u = (ph - swing) / (1f - swing); up = Mathf.Lerp(-A, A, u); kn = 0f; }
                // (forward for going, sideways for turning: a forefoot swings toward the turn, a hind foot away from it)
                float sideways = s.biped ? 0f : (i < 2 ? 1f : -1f) * turnDir;
                hipList[i].localRotation = Quaternion.Euler(up * (1f - sideFrac * (s.biped ? 0.5f : 1f)), 0f, -up * 0.8f * sideFrac * sideways);
                kneeList[i].localRotation = Quaternion.Euler(i >= 2 || s.plantigrade || s.biped ? -kn : kn, 0f, 0f);   // (forelegs fold back, hind legs forward - a bear's all forward, a chicken's knees back)
            }
            if (speed >= 0.05f && !run)
            {
                var bp = body.localPosition;
                bp.y += Mathf.Abs(Mathf.Sin(gait * Mathf.PI * (s.biped ? 2f : 4f))) * 0.012f;
                body.localPosition = bp;
            }
            // running (2026-11-05, user: "work on that running animation"): a gallop with its feet planted - each foot down on the ground for
            // its stance, swept back under it at the speed it goes, then lifted and swung forward high; its legs reaching for those places
            // (two bones, as in the crouch), knees giving as it lands on them; its body low, bounding and rocking (GaitIK)
            runK = Mathf.MoveTowards(runK, run ? 1f : 0f, 6f * dt);
            walkK = Mathf.MoveTowards(walkK, speed >= 0.05f && !run && sideFrac < 0.5f ? 1f : 0f, 5f * dt);
            if (walkK > 0.001f) GaitIK(walkK * (1f - runK), false, (1f - WalkSwing) / s.strideWalk);
            if (runK > 0.001f) GaitIK(runK, true, runLs);
            PlaceFeet();   // (its feet flat first - then any still digging in)
            if (speed >= 0.05f && sideFrac < 0.3f && !airborne && !hopping) KeepFeetUp();
            // tipped on a step (slope): its legs kept upright under it, on their ground. In the air - hopping up a block, or falling - its
            // legs drawn up under it: forelegs folded back, hind legs forward (2026-11-04)
            if (Mathf.Abs(slope) > 0.01f) for (int i = 0; i < hipList.Count; i++) hipList[i].localRotation = Quaternion.Euler(slope, 0f, 0f) * hipList[i].localRotation;
            tuck = Mathf.MoveTowards(tuck, airborne && !hopping ? 1f : 0f, dt * (airborne ? 9f : 6f));
            float tk = Mathf.Max(tuck, hopTuck);
            if (tk > 0.001f)
                for (int i = 0; i < hipList.Count; i++)
                {
                    bool hind = s.biped || i >= 2;
                    var hq = Quaternion.Euler(hind ? 15f : s.plantigrade ? -30f : -40f, 0f, 0f);   // (hind legs - and a chicken's - folded up under it, knees back; a bear's forepaws reaching on ahead, elbows back)
                    var kq = Quaternion.Euler(hind ? -75f : s.plantigrade ? -70f : 70f, 0f, 0f);
                    hipList[i].localRotation = Quaternion.Slerp(hipList[i].localRotation, hq, tk);
                    kneeList[i].localRotation = Quaternion.Slerp(kneeList[i].localRotation, kq, tk);
                }

            // grazing it chews (a chicken pecks: quick jabs at the ground); now and then an ear flicks; the tail swishes
            chewT += dt;
            float chew = 0f;
            if (doing == Doing.Resting && !S.biped && species != Species.Bear) chew = Mathf.Sin(chewT * 5f) * 2.5f;   // (chewing the cud)
            if (doing == Doing.Grazing)
            {
                if (S.biped)   // (a chicken - a quail - pecks)
                {
                    if (t >= nextPeck) { nextPeck = t + R(0.3f, 1.2f); peckAt = t; }
                    float pk = t - peckAt;
                    chew = pk < 0.18f ? Mathf.Sin(pk / 0.18f * Mathf.PI) * 25f : -15f;   // (head up between jabs)
                }
                else chew = Mathf.Sin(chewT * (species == Species.Pig ? 6f : 9f)) * 3f;
            }
            // a chicken pecking tips forward over its feet: its body pitched down, its legs kept upright and on the ground
            tip = Mathf.Lerp(tip, doing == Doing.Grazing ? s.peckTilt : 0f, 1f - Mathf.Exp(-6f * dt));
            if (tip > 0.01f && hipList.Count > 0)
            {
                var tq = Quaternion.Euler(tip, 0f, 0f);
                Vector3 hp = hipList[0].localPosition, moved0 = tq * hp - hp;
                body.localRotation = body.localRotation * tq;
                body.localPosition -= new Vector3(0f, moved0.y, moved0.z);
                if (speed < 0.05f) for (int i = 0; i < hipList.Count; i++) hipList[i].localRotation = Quaternion.Euler(-tip, 0f, 0f);
            }
            if (species == Species.Bear) AnimateBear(t, dt);
            if (t >= nextEar) { nextEar = t + R(0.8f, 3.8f); earAt = t; }
            float ear = t - earAt < 0.25f ? Mathf.Sin((t - earAt) / 0.25f * Mathf.PI) * 25f : 0f;
            for (int i = 0; i < ears.Count; i++)
                ears[i].localRotation = Quaternion.Euler(i == 0 ? ear : 0f, 0f, (i == 0 ? 1f : -1f) * (species == Species.Pig ? 0f : 10f));
            // gathering itself to hop up a block (hopCrouch, hopLook - 2026-11-04, user: "lets do a little more of a build up for the jump"):
            // sunk down on bent legs, its weight back and its rear lowest; its head raised to the step, then dipped into the crouch. Its feet
            // stay planted where they stood and each leg is folded to reach its foot - two bones, hip to knee and knee to the ground - a hind
            // leg's hock bending back (and a chicken's knee), a foreleg's knee forward (a bear's elbows back). (Till "the back legs are messed up", the same day,
            // each leg was bent by a set mix of hip and knee, and the hind feet ended up flat on the ground behind it.) Springing out of it,
            // each leg straightens from how it was folded as the crouch lets go - pushing off
            if (hopCrouch > 0.001f && hipList.Count > 0)
            {
                float cr = hopCrouch;
                float legH = s.bodyUp + hipList[hipList.Count - 1].localPosition.y;   // (how high its hind hips stand)
                float pitch = (landing ? LandPitch : CrouchPitch) * cr;   // (landing: nose down, its weight thrown forward onto its forelegs)
                var bp = body.localPosition;
                float by0 = bp.y, bz0 = bp.z;   // (where its body was before - its feet's places worked out from it)
                bp.y -= legH * (landing ? LandDrop : CrouchDrop) * cr; bp.z -= legH * (landing ? LandBack : CrouchBack) * cr;
                body.localPosition = bp;
                body.localRotation = body.localRotation * Quaternion.Euler(-pitch, 0f, 0f);
                float c = Mathf.Cos(pitch * Mathf.Deg2Rad), sn = Mathf.Sin(pitch * Mathf.Deg2Rad);
                float ease = Smooth01(cr * 4f);   // (from however its legs were)
                EnsureLegBoxes();
                if (crouchHip == null || crouchHip.Length != hipList.Count) { crouchHip = new float[hipList.Count]; crouchKnee = new float[hipList.Count]; }
                for (int i = 0; i < hipList.Count; i++)
                {
                    Quaternion q0 = hipList[i].localRotation, k0 = kneeList[i].localRotation;
                    if (hopping)
                    {
                        hipList[i].localRotation = Quaternion.Slerp(q0, Quaternion.Euler(crouchHip[i], 0f, 0f), cr);
                        kneeList[i].localRotation = Quaternion.Slerp(k0, Quaternion.Euler(crouchKnee[i], 0f, 0f), cr);
                        continue;
                    }
                    bool jointBack = i >= 2 || s.plantigrade || s.biped;   // (a chicken's knees bend back too)
                    Vector3 hp = hipList[i].localPosition;
                    float l1 = -kneeList[i].localPosition.y, l2 = -ankleList[i].localPosition.y;   // (thigh, shin: hip to knee, knee to ankle)
                    // where its foot was before the crouch - on the ground standing, wherever its stride had it walking (it crouches as it goes)
                    float h0 = 2f * Mathf.Atan2(q0.x, q0.w), s0 = h0 + 2f * Mathf.Atan2(k0.x, k0.w);
                    float fy = by0 + hp.y - l1 * Mathf.Cos(h0) - l2 * Mathf.Cos(s0), fz = bz0 + hp.z - l1 * Mathf.Sin(h0) - l2 * Mathf.Sin(s0);
                    // its foot in the body's frame - the body lowered, moved back and tipped nose up by pitch. Its shin tipped, the front or back
                    // edge of its foot would dig in: the foot is reached for again that much higher
                    float lift = 0f;
                    for (int it = 0; it < 3; it++)
                    {
                        float wy = fy + lift - bp.y, wz = fz - bp.z, ty = wy * c - wz * sn, tz = wy * sn + wz * c;
                        LegReach(ty - hp.y, tz - hp.z, l1, l2, jointBack, out float h, out float kn);
                        hipList[i].localRotation = Quaternion.Slerp(q0, Quaternion.Euler(h, 0f, 0f), ease);
                        kneeList[i].localRotation = Quaternion.Slerp(k0, Quaternion.Euler(kn, 0f, 0f), ease);
                        crouchHip[i] = h; crouchKnee[i] = kn;   // (kept for the push-off)
                        PlaceFeet();
                        float dig = -LowestOf(legBoxes[i]);
                        if (dig <= 0.002f) break;
                        lift += dig;
                    }
                }
            }
            Lie(dt, t, lying, asleep);
            SmoothLegs(dt);
            PlaceFeet();
            if (!airborne && lieK <= 0.02f) KeepFeetUp();   // (eased, a foot left behind in the ground is lifted out of it)
            float nod = WalkNod * walkK * Mathf.Sin(4f * Mathf.PI * gait);   // (walking, its head nods with its steps)
            float nkA = neckA - 14f * hopLook + 10f * hopCrouch + nod, hdP = headP - 18f * hopLook + 6f * hopCrouch + nod * 0.5f;
            neck.localRotation = Quaternion.Euler(0f, headYaw * 0.45f, 0f) * Quaternion.Euler(nkA, 0f, 0f);
            head.localRotation = Quaternion.Euler(0f, headYaw * 0.55f, 0f) * Quaternion.Euler(hdP - nkA + chew, 0f, 0f);
            if (tail != null) tail.localRotation = Quaternion.Euler(species == Species.Cow ? 8f + Mathf.Sin(t * 2.1f) * 5f : running ? -30f : 0f, Mathf.Sin(t * (species == Species.Cow ? 1.6f : 4f)) * (species == Species.Pig ? 20f : 12f), 0f);
            // a chicken's wings: tucked, flapping as it runs or flutters down
            for (int i = 0; i < wings.Count; i++)
            {
                float flap = running || airborne ? (Mathf.Sin(t * 28f) * 0.5f + 0.5f) * 70f : 0f;
                wings[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * -flap);
            }
            // blinking (2026-10-30, user: "lets make shure they all have square eyes and can blink"): every 2 - 6 s (a chicken's more
            // often) both lids drop shut over its square eyes and lift again, in 0.16 s
            if (t >= nextBlink) { blinkAt = t; nextBlink = t + (S.biped ? R(0.8f, 3.2f) : R(2f, 6f)); }
            SetLids(Mathf.Max(BlinkShut(t - blinkAt), Mathf.Min(1f, sleepK * 1.4f - 0.4f)));   // (asleep: its eyes drift shut)
            if (LieKinds[(int)species].tuckNeck > 0f)   // (a chicken asleep draws its neck down into its shoulders)
            {
                if (float.IsNaN(neckY0)) neckY0 = neck.localPosition.y;
                var np = neck.localPosition; np.y = neckY0 - LieKinds[(int)species].tuckNeck * sleepK; neck.localPosition = np;
            }

            // struck: a jolt sideways and back, the head thrown up
            float since = t - flinchAt;
            if (since < 0.3f)
            {
                float j = Mathf.Sin(since / 0.3f * Mathf.PI) * s.flinch;
                root.localPosition = new Vector3(0.1f * j, 0f, -0.14f * j);
                body.localRotation = body.localRotation * Quaternion.Euler(0f, 0f, -6f * j);
                head.localRotation = head.localRotation * Quaternion.Euler(-25f * j, 0f, 0f);
            }
        }

        // the bear's own (2026-10-31): warning, it slaps a forepaw down now and then; swiping, it rears back on its hind legs (pitched
        // about its hind hips, its hind legs kept upright) and brings its right forepaw up and round and down; its jaw open as it
        // roars, growls, huffs and pops it - and a little as it sniffs about
        void AnimateBear(float t, float dt)
        {
            float rear = 0f;
            if (doing == Doing.Swiping)
            {
                float u = (t - swipeAt) / SwipeTime, k0 = SwipeStrike / SwipeTime;
                rear = u < k0 ? Mathf.Sin(Mathf.Clamp01(u / k0) * Mathf.PI * 0.5f) : u < 0.75f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.75f) / 0.25f);
                rear *= 24f;
                float paw, roll;
                if (u < k0 + 0.06f) { float e = Mathf.Clamp01(u / (k0 + 0.06f)); paw = -130f * e * e * (3f - 2f * e); roll = 0f; }
                else if (u < k0 + 0.24f) { float e = (u - k0 - 0.06f) / 0.18f; paw = Mathf.Lerp(-130f, -15f, e * e); roll = 25f * Mathf.Sin(e * Mathf.PI); }
                else { float e = Mathf.Clamp01((u - k0 - 0.24f) / 0.2f); paw = Mathf.Lerp(-15f, 0f, e); roll = 0f; }
                if (hipList.Count >= 4)
                {
                    hipList[1].localRotation = Quaternion.Euler(paw, 0f, -roll);
                    kneeList[1].localRotation = Quaternion.Euler(Mathf.Clamp(-paw * 0.25f, 0f, 30f), 0f, 0f);
                    hipList[0].localRotation = Quaternion.Euler(-30f * rear / 24f, 0f, 0f);
                    kneeList[0].localRotation = Quaternion.Euler(40f * rear / 24f, 0f, 0f);
                }
            }
            else if (doing == Doing.Warning && hipList.Count >= 4)
            {
                float ph = Mathf.Repeat(t - warnedAt + 0.6f, 1.4f);
                float lift = ph < 0.2f ? Mathf.Sin(ph / 0.2f * Mathf.PI * 0.5f) : ph < 0.28f ? 1f - (ph - 0.2f) / 0.08f : 0f;   // (up, and slapped down)
                hipList[0].localRotation = Quaternion.Euler(-40f * lift, 0f, 0f);
                kneeList[0].localRotation = Quaternion.Euler(45f * lift, 0f, 0f);
            }
            if (rear > 0.01f && hipList.Count >= 4)
            {
                var tq = Quaternion.Euler(-rear, 0f, 0f);
                Vector3 hp = hipList[2].localPosition, mv = tq * hp - hp;
                body.localRotation = body.localRotation * tq;
                body.localPosition -= new Vector3(0f, mv.y, mv.z);
                hipList[2].localRotation = hipList[3].localRotation = Quaternion.Euler(rear, 0f, 0f);
                kneeList[2].localRotation = kneeList[3].localRotation = Quaternion.identity;
            }
            if (jaw == null) return;
            float open = 0f;
            if (doing == Doing.Swiping) open = 34f * Mathf.Sin(Mathf.Clamp01((t - swipeAt) / SwipeTime) * Mathf.PI);
            else if (doing == Doing.Charging) open = t - roaredAt < 0.9f ? 32f : 12f;
            else if (doing == Doing.Warning) open = t - popAt < 0.1f ? 22f * Mathf.Sin((t - popAt) / 0.1f * Mathf.PI) : t - huffAt < 0.5f ? 7f : 2f;
            else if (doing == Doing.Grazing) open = 2f + 2f * Mathf.Sin(t * 7f);
            jawOpen = doing == Doing.Warning ? open : Mathf.Lerp(jawOpen, open, 1f - Mathf.Exp(-14f * dt));   // (a pop is quick: not smoothed away)
            jaw.localRotation = jawRest * Quaternion.Euler(jawOpen, 0f, 0f);
        }

        // how shut its lids are, s seconds into a blink: down in 0.05 s, shut 0.05 s, up in 0.06 s
        static float BlinkShut(float s) => s < 0f || s > 0.16f ? 0f : s < 0.05f ? s / 0.05f : s < 0.1f ? 1f : 1f - (s - 0.1f) / 0.06f;
        // its eyelids (pivoted at the eye's top edge) let down over its eyes this far: 0 open (a sliver at the top), 1 shut
        void SetLids(float shut)
        {
            for (int i = 0; i < lids.Count; i++) lids[i].localScale = new Vector3(1f, Mathf.Max(0.02f, shut), 1f);
        }

        // ---- dead (2026-11-04, user: "the dead animations dont look good so lets go in revers and make good dead pose first and slide
        // thim in to it", then "Lets have there legs and head rest instead"; it fell forward onto its chest from 2026-11-03, and rolled
        // onto its side before that): each beast has one dead pose (DeadPoses) - over on its side (away from the blow), gone limp: its
        // legs bent at the knee and let fall, each lying where it drops (the lower pair on the ground, the upper pair over them, one a
        // little ahead of the other so they don't lie in each other), its neck slack and its head resting on the ground, mouth slack,
        // ears flopped, tail limp, eyes shut. How far each leg and its neck fall is worked out from its model till it rests on the
        // ground (DeadDroop); its height is settled so it lies on the ground (DeadUp). When it dies it slides from however it stood into
        // that pose: its legs first, its body coming down and over a moment after, its front dipping as it goes - and lifted by however
        // far anything of it would go into the ground on the way. Then, lieFor later, it sinks into the ground and is gone.
        // Angles: x forward-down (a leg: + swings its foot back), y turn, z roll. Legs: (swing, knee) - the upper (on top) and lower
        // pair. neck: its angle from upright, as it lies; head: its turn against the neck. The preview pages' model.js has the same.
        sealed class DeadPose
        {
            public float roll, neck, head, tail, earY, wing;
            public Vector2 upperFore, lowerFore, upperHind, lowerHind;
        }
        static readonly DeadPose[] DeadPoses =
        {
            new DeadPose { roll = 86f, upperFore = new Vector2(-32f, 40f), lowerFore = new Vector2(-8f, 30f), upperHind = new Vector2(34f, -40f), lowerHind = new Vector2(12f, -30f), neck = 80f, head = -62f, tail = 50f, earY = 70f },   // a cow
            new DeadPose { roll = 86f, upperFore = new Vector2(-30f, 40f), lowerFore = new Vector2(-8f, 30f), upperHind = new Vector2(32f, -40f), lowerHind = new Vector2(12f, -30f), neck = 62f, head = -45f, tail = 30f, earY = 60f },   // a sheep
            new DeadPose { roll = 86f, upperFore = new Vector2(-28f, 35f), lowerFore = new Vector2(-6f, 25f), upperHind = new Vector2(30f, -35f), lowerHind = new Vector2(10f, -25f), neck = 4f, head = 10f, tail = 0f, earY = 0f },       // a pig
            new DeadPose { roll = 84f, upperFore = new Vector2(-20f, 40f), lowerFore = new Vector2(-45f, 40f), upperHind = new Vector2(25f, -60f), lowerHind = new Vector2(10f, -70f), neck = 50f, head = -35f, tail = 0f, earY = 0f, wing = 20f },   // a chicken
            new DeadPose { roll = 84f, upperFore = new Vector2(-30f, 35f), lowerFore = new Vector2(-8f, 25f), upperHind = new Vector2(32f, -35f), lowerHind = new Vector2(10f, -25f), neck = 92f, head = -75f, tail = 20f, earY = 50f },  // a bear
            new DeadPose { roll = 84f, upperFore = new Vector2(-20f, 40f), lowerFore = new Vector2(-45f, 40f), upperHind = new Vector2(25f, -60f), lowerHind = new Vector2(10f, -70f), neck = 30f, head = -25f, tail = 0f, earY = 0f, wing = 20f },   // a quail
            new DeadPose(),   // (the spider has its own - SpiderDead)
        };
        Transform[] allNodes; BeastModels.Role[] nodeRoles;
        sealed class Droop { public float[] legs, knees; public float neck; }

        // its pivots set to the dead pose (side: which way it goes over; droop: how far each leg and its neck have fallen); its root at its feet
        void SetDeadPose(float sd, Droop droop)
        {
            var P = DeadPoses[Mathf.Clamp((int)species, 0, DeadPoses.Length - 1)];
            var s = S;
            root.localPosition = Vector3.zero;
            root.localRotation = Quaternion.Euler(0f, 0f, -sd * P.roll);
            body.localRotation = Quaternion.identity; body.localPosition = new Vector3(0f, s.bodyUp, 0f);
            for (int i = 0; i < hipList.Count; i++)
            {
                bool fore = !s.biped && i < 2, left = i % 2 == 0, upper = left == (sd > 0f);   // (gone over onto its right, its left legs are on top)
                Vector2 q = fore ? (upper ? P.upperFore : P.lowerFore) : (upper ? P.upperHind : P.lowerHind);
                hipList[i].localRotation = Quaternion.Euler(q.x, 0f, sd * (droop != null ? droop.legs[i] : 0f));   // (fallen toward the ground)
                kneeList[i].localRotation = Quaternion.Euler(q.y * (droop != null ? droop.knees[i] : 1f), 0f, 0f);
                if (i < ankleList.Count) ankleList[i].localRotation = Quaternion.Euler(25f, 0f, 0f);   // (its feet hanging limp)
            }
            neck.localRotation = Quaternion.Euler(P.neck, sd * (droop != null ? droop.neck : 0f), 0f);
            head.localRotation = Quaternion.Euler(P.head, 0f, 0f);
            for (int i = 0; i < ears.Count; i++) ears[i].localRotation = Quaternion.Euler(0f, (i == 0 ? -1f : 1f) * P.earY, 0f);
            if (tail != null) tail.localRotation = Quaternion.Euler(P.tail, 0f, 0f);
            for (int i = 0; i < wings.Count; i++) { bool upper = (i == 0) == (sd > 0f); wings[i].localRotation = Quaternion.Euler(0f, 0f, upper ? (i == 0 ? -1f : 1f) * P.wing : 0f); }   // (the upper wing a little open)
            if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(14f, 0f, 0f);
            SetLids(1f);
        }

        // the lowest these boxes come, over the ground at its feet
        float LowestOf(List<Transform> boxes)
        {
            float lo = 9f;
            foreach (var bx in boxes)
            {
                if (bx == null) continue;
                for (int c = 0; c < 8; c++)
                {
                    float y = transform.InverseTransformPoint(bx.TransformPoint(new Vector3((c & 1) - 0.5f, ((c >> 1) & 1) - 0.5f, ((c >> 2) & 1) - 0.5f))).y;
                    if (y < lo) lo = y;
                }
            }
            return lo;
        }
        readonly List<Transform> allBoxes = new List<Transform>();
        // the lowest any of its boxes comes
        float LowestNow()
        {
            if (allBoxes.Count == 0) foreach (var r in rends) if (r != null) allBoxes.Add(r.transform);
            return LowestOf(allBoxes);
        }
        static List<Transform> BoxesUnder(Transform t)
        {
            var l = new List<Transform>();
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>(true)) l.Add(mf.transform);
            return l;
        }

        // how far two boxes (unit cubes under their transforms) sink into each other: the least overlap along the separating axes; 0
        // or less, apart
        static float SinkInto(Transform a, Transform b)
        {
            Vector3 ca = a.position, cb = b.position;
            Vector3[] ua = { a.TransformVector(Vector3.right), a.TransformVector(Vector3.up), a.TransformVector(Vector3.forward) };
            Vector3[] ub = { b.TransformVector(Vector3.right), b.TransformVector(Vector3.up), b.TransformVector(Vector3.forward) };
            Vector3 d = cb - ca;
            float min = float.MaxValue;
            bool Test(Vector3 n0)
            {
                float l = n0.magnitude; if (l < 1e-5f) return true;
                Vector3 n = n0 / l;
                float ra = 0f, rb = 0f;
                for (int i = 0; i < 3; i++) { ra += Mathf.Abs(Vector3.Dot(ua[i], n)) * 0.5f; rb += Mathf.Abs(Vector3.Dot(ub[i], n)) * 0.5f; }
                min = Mathf.Min(min, ra + rb - Mathf.Abs(Vector3.Dot(d, n)));
                return min > 0f;
            }
            for (int i = 0; i < 3; i++) { if (!Test(ua[i])) return min; if (!Test(ub[i])) return min; }
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (!Test(Vector3.Cross(ua[i], ub[j]))) return min;
            return min;
        }

        // how far each leg (and how much its knee stays bent), and its neck, fall, lying - till each rests as low as its body lies, no
        // lower, and without going into its body or into what was laid before it: its neck first, then the lower pair of legs, then the
        // upper pair over them (2026-11-04, user: "Ok let work on the leg clipping for pigs and sheep"). Once for each kind and side.
        static readonly Dictionary<(Species, int), Droop> droops = new Dictionary<(Species, int), Droop>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDroops() => droops.Clear();
        static readonly float[] KneeKeeps = { 1f, 0.6f, 0.3f, 0f };
        Droop DeadDroop(float sd)
        {
            var key = (species, sd < 0f ? -1 : 1);
            if (droops.TryGetValue(key, out var d)) return d;
            d = new Droop { legs = new float[hipList.Count], knees = new float[hipList.Count] };
            for (int i = 0; i < d.knees.Length; i++) d.knees[i] = 1f;
            SetDeadPose(sd, d);
            var bodyBoxes = new List<Transform>();
            for (int i = 0; i < body.childCount; i++) { var c = body.GetChild(i); if (c.GetComponent<MeshFilter>() != null) bodyBoxes.Add(c); }
            float bodyLow = LowestOf(bodyBoxes);
            float Rests(float lo) => lo < bodyLow - 0.003f ? 10f + (bodyLow - lo) : lo - bodyLow;
            // its neck: let fall till its head rests
            var neckBoxes = BoxesUnder(neck);
            float bn = 0f, bns = float.MaxValue;
            for (int x = -10; x <= 90; x += 2)
            {
                d.neck = x; SetDeadPose(sd, d);
                float sc = Rests(LowestOf(neckBoxes));
                if (sc < bns) { bns = sc; bn = x; }
            }
            d.neck = bn; SetDeadPose(sd, d);
            var laid = new List<Transform>(neckBoxes);
            // then its legs - the lower pair first - each kept out of its body, its neck and the legs laid before it (its top box, at the
            // hip, may sit in its body and by its neck: it's built so)
            var order = new List<int>();
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < hipList.Count; i++) { bool upper = (i % 2 == 0) == (sd > 0f); if (upper == (pass == 1)) order.Add(i); }
            foreach (int i in order)
            {
                var boxes = BoxesUnder(hipList[i]);
                float bestX = 0f, bestK = 1f, bs = float.MaxValue;
                foreach (float kn in KneeKeeps)
                    for (int x = -40; x <= 90; x += 2)
                    {
                        d.legs[i] = x; d.knees[i] = kn; SetDeadPose(sd, d);
                        float sink = 0f;
                        foreach (var m in boxes)
                        {
                            bool top = m.parent == hipList[i];
                            foreach (var o in bodyBoxes) { if (top) continue; float s0 = SinkInto(m, o); if (s0 > 0.01f) sink += s0 - 0.01f; }
                            foreach (var o in laid) { if (top && neckBoxes.Contains(o)) continue; float s0 = SinkInto(m, o); if (s0 > 0.01f) sink += s0 - 0.01f; }
                        }
                        float sc = Rests(LowestOf(boxes)) + 20f * sink + (1f - kn) * 0.01f;
                        if (sc < bs) { bs = sc; bestX = x; bestK = kn; }
                    }
                d.legs[i] = bestX; d.knees[i] = bestK; SetDeadPose(sd, d);
                laid.AddRange(boxes);
            }
            droops[key] = d;
            return d;
        }

        // how high its root sits in the dead pose so the lowest of it is on the ground (once for each kind and side)
        static readonly Dictionary<(Species, int), float> deadUps = new Dictionary<(Species, int), float>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetDeadUps() => deadUps.Clear();
        float DeadUp(float sd)
        {
            var key = (species, sd < 0f ? -1 : 1);
            if (deadUps.TryGetValue(key, out float up)) return up;
            SetDeadPose(sd, DeadDroop(sd));
            up = -LowestNow();
            deadUps[key] = up;
            return up;
        }

        // what it was doing as it died (to slide from), and its dead pose (to slide to)
        Quaternion[] deadFrom, deadTo;
        Quaternion rootFrom, rootTo;
        Vector3 bodyFrom, bodyTo;
        float upTo, lidsFrom;

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void AnimateDead()
        {
            var s = S;
            float since = Time.time - diedAt;
            // (side is -1 when the blow came from its left; the pose rolls by -sd, so sd is side turned round - it went over toward
            // whoever hit it, 2026-11-04)
            float sd = side < 0f ? 1f : -1f;
            // (what it gives no longer falls out by itself - it's butchered with a knife, 2026-10-29)
            if (deadFrom == null)
            {
                int n = allNodes != null ? allNodes.Length : 0;
                deadFrom = new Quaternion[n]; deadTo = new Quaternion[n];
                for (int i = 0; i < n; i++) deadFrom[i] = allNodes[i].localRotation;
                rootFrom = root.localRotation; bodyFrom = body.localPosition;
                lidsFrom = lids.Count > 0 ? lids[0].localScale.y : 0f;
                upTo = DeadUp(sd);
                SetDeadPose(sd, DeadDroop(sd));
                for (int i = 0; i < n; i++) deadTo[i] = allNodes[i].localRotation;
                rootTo = root.localRotation; bodyTo = body.localPosition;
            }
            // the slide: its legs go first (0 - 0.55 s), its body comes down and over a little after (0.08 - 0.75 s)
            float wl = Smooth(since / 0.55f), wb = Smooth((since - 0.08f) / 0.67f), wb2 = Smooth(wb);
            float dip = Mathf.Sin(Mathf.PI * Mathf.Clamp01(since / 0.7f)) * 14f;   // (its front dips first as it goes over)
            root.localRotation = Quaternion.Slerp(rootFrom, rootTo, wb) * Quaternion.Euler(dip, 0f, 0f);
            root.localPosition = new Vector3(0f, upTo * wb2, 0f);
            body.localPosition = Vector3.Lerp(bodyFrom, bodyTo, wb2);
            for (int i = 0; i < deadFrom.Length; i++)
            {
                var role = nodeRoles[i];
                if (role == BeastModels.Role.Lid) continue;   // (lids are scaled, not turned)
                allNodes[i].localRotation = Quaternion.Slerp(deadFrom[i], deadTo[i], role == BeastModels.Role.Hip || role == BeastModels.Role.Knee ? wl : wb);
            }
            SetLids(Mathf.Max(lidsFrom, Mathf.Min(1f, since / 0.3f)));   // (its eyes close as it falls)
            // (on the way over, nothing of it goes into the ground: lifted by however far anything would)
            if (since < 1.2f) { float lo = LowestNow(); if (lo < 0f) root.localPosition += Vector3.up * -lo; }
            // gone, in time: down into the ground over 2 s
            float sink = Mathf.Clamp01((since - lieFor) / 2f);
            if (sink > 0f) root.localPosition += Vector3.down * ((s.bodyUp + 0.3f) * sink);
            if (sink >= 1f) Destroy(gameObject);
        }
    }
}
