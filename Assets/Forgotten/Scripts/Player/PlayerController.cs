using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// First-person movement: WASD to walk (sideways only at crouching speed while standing), Space to jump, mouse to look
    /// (Left Alt: free look - the view turns without turning you),
    /// hold Shift to crouch, Z to go prone (crawl). In creative, tap Space twice to fly: Space up,
    /// Shift down, twice again (or touching down) to stop; F6 turns flying off altogether (tapping
    /// Space twice then just jumps) and on again. Esc frees the cursor, click to recapture it.
    ///
    /// Collision is done directly against the block grid (like Minecraft): the
    /// player is a box that moves one axis at a time and stops flush against
    /// any solid block. No physics colliders are involved, so there are no
    /// seams or ledges to snag on, and low ceilings are handled exactly.
    /// The transform's pivot is at the centre of the player's feet.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [Header("References")]
        public Transform head;

        [Header("Body (1 unit = 1 block)")]
        [Tooltip("Total height. 1.5 blocks: fits through 2-block-high gaps.")]
        public float height = 1.5f;
        [Tooltip("Half the body's width. 0.25: a column 0.5 blocks across (0.3 till 2026-10-25, user: \"slim down his collision box\").")]
        public float radius = 0.25f;
        [Tooltip("Camera height above the feet.")]
        public float eyeHeight = 1.35f;

        [Header("Movement")]
        [Tooltip("Top speed on your feet (blocks per second). Crouching, lying down, sidestepping and swimming are fractions of it.")]
        public float walkSpeed = 3f;
        // (which tuning the saved walkSpeed is from: the scene still held 4.3 from before; 1 = 3 blocks a second, 2026-10-22)
        [SerializeField, HideInInspector] int speedTuning;
        [SerializeField, HideInInspector] int bodyTuning;   // (bumped when the body's default size changes, so a scene's old saved value gives way once)
        public float jumpHeight = 1.25f;   // just enough to clear one block
        public float gravity = -28f;
        public float maxFallSpeed = 40f;
        [Tooltip("How quickly you reach full speed / stop. Higher = snappier.")]
        public float acceleration = 14f;

        [Header("Flying (creative: tap Jump twice)")]
        [Tooltip("How fast you fly across (blocks per second).")]
        public float flySpeed = 10.5f;
        [Tooltip("How fast you fly up (Jump) and down (Crouch).")]
        public float flyUpSpeed = 7.5f;
        [Tooltip("Seconds between the two taps of Jump that start or stop flying.")]
        public float doubleTapTime = 0.3f;

        [Header("Crouch (hold Shift)")]
        [Tooltip("Body height while crouching.")]
        public float crouchHeight = 1.2f;
        public float crouchEyeHeight = 1.0f;
        [Range(0.05f, 1f)] public float crouchSpeedFactor = 0.4f;
        [Tooltip("Walking (or crouching, or crawling) backwards goes at this share of the forward speed. Not flying or swimming.")]
        [Range(0.05f, 1f)] public float backSpeedFactor = 0.5f;
        const float ReadySpeedFactor = 0.5f;
        // Side step (2026-10-24, user: "in ready stance when you press Space while walking in a direction you go back to full speed for a
        // second, then back to stance speed"): Jump, walking in the ready stance, is a quick step that way instead of a jump.
        // (23:37, user: "shorten the side step and put a cooldown on it": 1 s → 0.5 s, then SideStepCooldown before the next one)
        const float SideStepTime = 0.5f, SideStepEase = 0.15f, SideStepCooldown = 1f;   // (seconds at full speed, the last part easing back to stance speed; then the wait)
        /// <summary>A side step can be taken now (not mid-step, nor in the cooldown after one).</summary>
        public bool SideStepReady => Time.time - sideStepAt >= SideStepTime + SideStepCooldown;
        float sideStepAt = -10f;
        /// <summary>The movement keys held this frame (x: right +1 / left -1, y: forward +1 / back -1; zero with the cursor free).
        /// The ready stance's guards are picked from these, not from the way he's actually moving. (2026-10-24)</summary>
        public Vector2 MoveKeys { get; private set; }   // (in the ready stance: Combat.Ready)
        [Tooltip("While crouching on the ground you won't walk off an edge.")]
        public bool crouchStopsAtEdges = true;

        [Header("Prone (press Z)")]
        [Tooltip("Body height while prone: low enough to crawl through 1-block-high gaps.")]
        public float proneHeight = 0.45f;
        public float proneEyeHeight = 0.32f;
        [Range(0.05f, 1f)] public float proneSpeedFactor = 0.22f;
        [Tooltip("How quickly the camera moves between standing, crouching and prone heights (blocks per second).")]
        public float stanceChangeSpeed = 5f;
        [Tooltip("Getting up from lying down, or lying down from standing, goes through a crouch: how long you stay crouched on the way (seconds).")]
        public float stanceStepTime = 0.55f;   // (how long the crouch is held on the way between lying and standing)
        [Tooltip("Getting up off the floor: how long the body takes to get up onto its feet (PlayerModel.KneelFor) before the crouch is held - so getting up is lying down played backwards.")]
        [System.NonSerialized] public float getUpTime = 1.6f;
        // getting up off your back (sitting up, feet tucked, rocking forward into a crouch - PlayerModel.BackUpInto):
        // 0 .. 1 through it, -1 not; you end up about a block toward where your feet were (BackUpTravel), facing that way
        public float BackUp01 { get; private set; } = -1f;
        // rolling over onto your back or back onto your front (PlayerModel's roll takes RollTime): no moving or turning
        // on the floor till it's done (2026-10-23)
        public const float RollTime = 1.6f;
        const float BackCrawlFactor = 0.6f;   // crawling along on your back: this share of crawling's speed (2026-10-23)
        float rollingUntil = -1f;
        public bool Rolling => Time.time < rollingUntil;
        /// <summary>Which way the last roll onto the back went: +1 looking round over the right shoulder, -1 the left (PlayerModel mirrors the roll).</summary>
        public float RollSide { get; private set; } = 1f;
        const float BackUpTravel = 1.07f;
        Vector3 backUpFrom, backUpTo;   // (= PlayerModel's KneelFor; not in the Inspector so a saved 1.0 can't hold it back)

        [Header("Look")]
        public float lookSensitivity = 0.1f;
        public float minPitch = -89f, maxPitch = 89f;

        [Header("Safety")]
        [Tooltip("Respawn at the start point if you fall below this height (never above the bottom of the world).")]
        public float killY = -40f;

        const float Eps = 0.001f;

        Vector3 spawnPoint;
        bool waitedForWorld;
        Vector3 horizontalVelocity;
        float verticalVelocity;
        float pitch;

        public bool Grounded { get; private set; }
        /// <summary>How fast you can move, of your usual (something holding you back - a slime you're inside - sets it lower).</summary>
        [System.NonSerialized] public float slowFactor = 1f;
        /// <summary>Held and dragged by something (a spider's grab): while Time.time is before heldUntil you move at pullVelocity
        /// (sideways), whatever keys you press - kept up each frame by whatever holds you (Pull), so it lets go by itself if that stops.</summary>
        [System.NonSerialized] public Vector3 pullVelocity; [System.NonSerialized] public float heldUntil = -1f;
        public bool Held => Time.time < heldUntil;
        /// <summary>Drags you at velocity (sideways) for the next moment - call it every frame you're held.</summary>
        public void Pull(Vector3 velocity) { velocity.y = 0f; pullVelocity = velocity; heldUntil = Time.time + 0.15f; }
        /// <summary>In water deep enough to swim in (swimming, or sinking in it) - at least swimDepth blocks of it in your own column.</summary>
        public bool Swimming { get; private set; }
        /// <summary>Any part of the body in water, deep or not (2026-10-30: shallower than swimDepth you wade - Wading).</summary>
        public bool TouchingWater { get; private set; }
        /// <summary>In water too shallow to swim in: on your feet, slower (wadeSpeed).</summary>
        public bool Wading => TouchingWater && !Swimming;
        /// <summary>Flying (creative only).</summary>
        public bool Flying { get; private set; }
        float lastJumpTap = -10f;

        public enum Stance { Standing, Crouching, Prone }
        public Stance CurrentStance { get; private set; } = Stance.Standing;
        bool proneToggled;
        bool crouchToggled;   // (the crouch key toggles crouching, 2026-10-22)
        bool passingThrough;  // crouched only on the way between lying down and standing
        float crouchedAt;     // when the crouch began
        bool passFromProne;   // (that crouch is on the way up off the floor: held while the body gets up first)
        int getUpFrame = -1;  // the frame jump got you up off the floor (that press doesn't also jump)
        float currentEye = -1f;

        /// <summary>How tall the body is right now (depends on the stance).</summary>
        public float BodyHeight => CurrentStance == Stance.Prone ? proneHeight
                                 : CurrentStance == Stance.Crouching ? crouchHeight : height;
        float TargetEye => CurrentStance == Stance.Prone ? proneEyeHeight
                         : CurrentStance == Stance.Crouching ? crouchEyeHeight : eyeHeight;
        public bool CursorLocked => Cursor.lockState == CursorLockMode.Locked;

        /// <summary>Free look (Left Alt toggles it): the mouse turns only your view, not the way you face
        /// and walk; off again, the view swings back round to straight ahead.</summary>
        public bool FreeLooking { get; private set; }
        float freeYaw;   // how far the view is turned from the way you face (degrees)

        [Header("Leaning (Q / E held)")]
        [Tooltip("How far the view moves out to the side at a full lean (blocks).")]
        public float leanDistance = 0.25f;
        [Tooltip("How far the view drops at a full lean (blocks) - the body bends at the waist.")]
        public float leanDrop = 0.06f;
        [Tooltip("How far the view tilts at a full lean (degrees).")]
        public float leanRoll = 10f;
        [Tooltip("How quickly you lean over and back (full leans per second).")]
        public float leanSpeed = 4f;

        /// <summary>How far you're leaning right now: -1 fully left .. +1 fully right (already cut short
        /// where a wall is in the way). The body bends to match.</summary>
        public float Lean { get; private set; }
        float leanWant;   // the lean asked for, eased (-1 .. 1)

        [Header("Climbing (2026-10-22)")]
        [Tooltip("Highest ledge you can catch and pull yourself up onto while in the air or on a ladder (its top above your feet, blocks).")]
        public float mantleReach = 1.75f;
        [Tooltip("From the ground, jumping into it: the highest ledge you can catch (a two-block wall).")]
        public float mantleJumpReach = 2.05f;
        [Tooltip("Seconds a pull-up takes (a little longer the higher the ledge).")]
        public float mantleTime = 0.55f;

        /// <summary>On a ladder or vines (any of the body in a climbable block): climbing, or hanging there.</summary>
        public bool Climbing { get; private set; }
        /// <summary>Caught in a web (any of the body in a web block - 2026-11-07).</summary>
        public bool InWeb { get; private set; }
        // in a web: your pace (of what it would be), and how fast you sink through it falling (blocks a second)
        const float WebSpeed = 0.18f, WebFall = 0.7f;
        /// <summary>How far you've climbed, up less down (blocks) - the climbing animation runs on it.</summary>
        public float ClimbDistance { get; private set; }
        /// <summary>Pulling yourself up onto a ledge (input and movement are the pull-up's own till it's done).</summary>
        public bool Mantling { get; private set; }
        /// <summary>How far through the pull-up (0 .. 1): the pull till 0.3, the press up over the edge till 0.5, forward onto the ledge on the knees till 0.8, then standing.</summary>
        public float MantleProgress { get; private set; }
        /// <summary>How high the ledge was above your feet when you caught it (blocks).</summary>
        public float MantleRise { get; private set; }
        /// <summary>The ledge's top (world y).</summary>
        public float MantleLedgeY { get; private set; }
        Vector3 mantleFrom, mantleUp, mantleTo;
        float mantleDur;
        // climbing up out of a hang (ClimbOver): the pull, press, tipping over onto the top and crawling forward,
        // then left lying prone there; MantleEdge is the edge's top at the wall's face, where you are along it
        public bool ClimbingOver { get; private set; }
        public Vector3 MantleEdge { get; private set; }
        // hanging: pulled up to look over the edge (W held), 0 hanging at full length .. 1 eyes over it; the
        // pose is the climb's pull (ClimbOver at HangPeekPose), so climbing up from there carries straight on
        public float HangPeek { get; private set; }
        // in the air with W held, facing a wall whose top you could catch just ahead: 0 .. 1, eased - the
        // arms reach up for it (PlayerModel.Air)
        public float LedgeReach { get; private set; }
        public float HangPeekPose => Mathf.SmoothStep(0f, 1f, HangPeek) * ClimbOverPeek;
        const float ClimbOverPeek = 0.25f, HangPeekTime = 0.6f;
        float climbEye0, climbEndAlong = 9f;   // (how far in from the edge the climb up leaves you - less than ClimbOver's 0.83 on a ledge a block deep)
        bool mantleReverse;   // (lowering yourself over an edge into a hang: the pull-up run backwards)
        /// <summary>Where the pull-up's pose is (0 .. 1) - run backwards when lowering yourself into a hang.</summary>
        public float MantlePose => mantleReverse ? 1f - MantleProgress : MantleProgress;

        [Tooltip("How fast you shuffle sideways along a ledge you're hanging from (blocks a second).")]
        [System.NonSerialized] public float hangShimmySpeed = 0.55f;   // (blocks/s shuffling along a ledge; 1 until 23:30 - slowed down, and not in the Inspector so a saved 1 can't hold it)
        // one hand's move along a ledge (blocks; PlayerModel's shuffle: 0.25 model units) - let go of the key part
        // way through one and it's finished first, so you stop with both hands planted
        public const float HangShuffleStep = 0.25f * PlayerModel.Scale;
        float shuffleWorld;   // the way along the wall's axis the last shuffle went (+1 / -1; 0 none in hand)
        /// <summary>Hanging from a ledge by your hands: forward (held a moment) or jump pulls up, back or
        /// crouch lets go, left / right shuffle along it. Catching a high ledge from the air hangs you;
        /// crouched, backing off an edge lowers you into a hang.</summary>
        public bool Hanging { get; private set; }
        /// <summary>The way the wall you're on faces you (world yaw, degrees): the body turns to it.</summary>
        public float WallYaw { get; private set; }
        /// <summary>How far you've shuffled along the ledge, to your right less to your left (blocks) - for the animation.</summary>
        public float HangShimmy { get; private set; }
        // jumping up to a ledge from the ground: 0 .. 1 through the wind-up before your feet leave it (the
        // crouch and arm swing - PlayerModel poses it), 0 otherwise
        public float JumpWindup { get; private set; }
        const float JumpWindupTime = 0.65f;   // (0.55 until 22:52: the arms swung up too fast; 0.85 until 23:40, then evened out with the rise)
        // and the rise into the hang after it, timed and eased (PlayerModel's ReachFor matches)
        public const float JumpRiseTime = 0.55f;
        float windupT = -1f, riseT = -1f;
        bool peekArmed;
        Vector3 riseFrom;
        const float HangDrop = 1.53f;   // the ledge's top above your feet while hanging (arms up, hands on its top; the eyes just under it)
        float hangTop, hangCoord, hangTime, letGoAt = -10f;
        int hangAxis, hangSgn;   // the wall is along hangAxis, hangSgn the way to it
        /// <summary>Where the lean has moved the view, in the player's own space (x to the right).</summary>
        public Vector3 LeanShift => new Vector3(Lean * leanDistance, -Mathf.Abs(Lean) * leanDrop, 0f);
        Quaternion HeadRotation => Quaternion.Euler(pitch, freeYaw, -Lean * leanRoll);

        [Header("Prone body (lying down)")]
        [Tooltip("How far the body reaches back from your head along the floor when lying down (blocks). The whole body is solid, so your legs don't go through walls.")]
        public float proneLength = 1.42f;
        [Tooltip("Half the width of the body behind the head when lying down (blocks).")]
        public float proneBodyRadius = 0.25f;

        /// <summary>Which way the body lies while prone (world degrees). It doesn't turn with the camera
        /// while you're down, and the solid boxes behind your head lie along it.</summary>
        public float ProneYaw { get; private set; }

        [Tooltip("How fast the body turns round on the floor (degrees per second).")]
        public float proneTurnSpeed = 70f;
        /// <summary>Turning round on your back (Q / E): slower, the feet walking him round (2026-10-23 01:27; was proneTurnSpeed's 70).</summary>
        public const float BackTurnSpeed = 35f;
        /// <summary>Lying on your back (2026-10-22): lying face down, look round behind you (further than
        /// rollOnBackLook from the way your head points) and you flip over onto your back; try to move
        /// (any of W/A/S/D) and you flip onto your front again. On your back you don't move or turn -
        /// just look round.</summary>
        public bool OnBack { get; private set; }
        [Tooltip("Lying face down: look round further than this (degrees from the way your head points) and you flip onto your back.")]
        public float rollOnBackLook = 120f;
        bool waitLookAhead;   // flipped back onto the front while still looking behind: not again until you look ahead

        /// <summary>Turning round on the floor this frame: -1 to the left, +1 to the right, 0 not turning.</summary>
        public int ProneTurning { get; private set; }

        // The body is made of boxes standing on the ground. Standing or crouched, just the one round you
        // (radius x height). Lying down, that one at your head and three narrower ones back along the
        // body to your feet - the body is ~1.4 blocks long lying down, far longer than the box.
        const int ProneBoxes = 4;
        int BoxCount => CurrentStance == Stance.Prone ? ProneBoxes : 1;
        void BoxAt(int i, float yaw, out float dx, out float dz, out float r)
        {
            if (i == 0) { dx = 0f; dz = 0f; r = radius; return; }
            float far = Mathf.Max(0.5f, proneLength - proneBodyRadius);
            float back = Mathf.Lerp(Mathf.Min(0.45f, far), far, (i - 1) / (float)(ProneBoxes - 2));
            float a = yaw * Mathf.Deg2Rad;
            dx = -Mathf.Sin(a) * back;
            dz = -Mathf.Cos(a) * back;
            r = proneBodyRadius;
        }

        void Awake()
        {
            if (head == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) head = cam.transform;
            }
            // Older versions of the player used Unity's CharacterController; it's not needed now.
            var cc = GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;

            spawnPoint = transform.position;
            ApplyBody();
        }

#if UNITY_EDITOR
        // Deferred: Unity doesn't like component changes inside OnValidate itself.
        void OnValidate() => UnityEditor.EditorApplication.delayCall += () => { if (this != null) ApplyBody(); };
#endif

        /// <summary>Keeps the values sane and puts the camera at eye height.</summary>
        public void ApplyBody()
        {
            if (speedTuning < 1) { walkSpeed = 3f; speedTuning = 1; }   // (top speed brought down from 4.3)
            if (bodyTuning < 1) { radius = 0.25f; bodyTuning = 1; }   // (slimmer: 0.6 blocks across to 0.5, 2026-10-25 - the scene had 0.3 saved)
            radius = Mathf.Clamp(radius, 0.05f, 0.49f);
            height = Mathf.Max(height, 0.1f);
            eyeHeight = Mathf.Clamp(eyeHeight, 0.05f, height);
            if (head != null) head.localPosition = new Vector3(0f, eyeHeight, 0f);
        }

        /// <summary>How far the view is tipped up or down (degrees).</summary>
        public float Pitch => pitch;
        bool keepPlace;   // back in a kept world: stay where you were, not on top of the ground

        void Start()
        {
            if (!MainMenu.IsOpen) SetCursorLocked(true); // (the title screen needs the mouse free)
            var kept = WorldSave.Pending;
            if (kept != null && kept.hasPlayer)
            {
                // where you were when the world was kept
                transform.SetPositionAndRotation(kept.playerPosition, Quaternion.Euler(0f, kept.playerYaw, 0f));
                pitch = Mathf.Clamp(kept.playerPitch, minPitch, maxPitch);
                if (head != null) head.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                kept.hasPlayer = false;
                keepPlace = true;
                spawnPoint = transform.position;   // (falling out of the world brings you back here)
                horizontalVelocity = Vector3.zero;
                verticalVelocity = 0f;
            }
            else PlaceOnGround();
        }

        /// <summary>Stand on top of the highest block under the body's footprint.</summary>
        public void PlaceOnGround()
        {
            var world = BlockWorld.Instance;
            if (world == null) return;
            Vector3 p = transform.position;
            int top = int.MinValue;
            for (int x = Mathf.FloorToInt(p.x - radius); x <= Mathf.FloorToInt(p.x + radius); x++)
            for (int z = Mathf.FloorToInt(p.z - radius); z <= Mathf.FloorToInt(p.z + radius); z++)
                top = Mathf.Max(top, world.SurfaceY(x, z));
            transform.position = new Vector3(p.x, top + Eps, p.z);
            spawnPoint = transform.position;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
        }

        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (MainMenu.BlocksInput)
            {
                // a menu or the loading screen is up; if the world is still being built, stand
                // on the finished ground once it's done
                if (BlockWorld.Instance != null && BlockWorld.Instance.IsLoading) waitedForWorld = true;
                return;
            }

            // dead: nothing moves until you wake (PlayerStats does that)
            if (PlayerStats.Dead) { horizontalVelocity = Vector3.zero; verticalVelocity = 0f; StopLeaning(); Mantling = false; ClimbingOver = false; Climbing = false; Hanging = false; windupT = -1f; riseT = -1f; JumpWindup = 0f; HangPeek = 0f; BackUp01 = -1f; return; }

            // (the inventory's tablet frees the mouse itself, and takes the clicks)
            if (!Inventory.Busy)
            {
                if (kb.escapeKey.wasPressedThisFrame) SetCursorLocked(false);
                else if (!CursorLocked && mouse.leftButton.wasPressedThisFrame) SetCursorLocked(true);
            }

            if (CursorLocked && !Inventory.Busy && kb.leftAltKey.wasPressedThisFrame)
            {
                FreeLooking = !FreeLooking;
                var inv = Inventory.Instance;
                if (inv != null) inv.Say(FreeLooking ? "free look" : "free look off");
            }
            if (CursorLocked) Look(mouse.delta.ReadValue());
            // on a ledge the body faces the wall and can't turn: the view goes only as far round as the head can
            // (taken there smoothly if it was further round - catching a ledge from the side, say)
            if (Hanging || Mantling)
            {
                float d = Mathf.DeltaAngle(WallYaw, transform.eulerAngles.y + freeYaw), over = Mathf.Abs(d) - HeadTurnLimit;
                if (over > 0f)
                {
                    float back = Mathf.Sign(d) * Mathf.Min(over, Mathf.Max(240f, over * 8f) * Time.deltaTime);
                    if (FreeLooking) freeYaw -= back; else transform.Rotate(0f, -back, 0f);
                    if (head != null) head.localRotation = HeadRotation;
                }
            }
            // on your back: the view kept to what a head lying there can see (BackLookYaw / BackLookDown), taken there
            // smoothly - rolling over onto the back carries it up off the floor to the sky as he comes round
            if (BackLook)
            {
                float d = Mathf.DeltaAngle(ProneYaw + 180f, transform.eulerAngles.y + freeYaw), over = Mathf.Abs(d) - BackLookYaw;
                if (over > 0f)
                {
                    float back = Mathf.Sign(d) * Mathf.Min(over, Mathf.Max(90f, over * 4f) * Time.deltaTime);
                    if (FreeLooking) freeYaw -= back; else transform.Rotate(0f, -back, 0f);
                }
                if (pitch > BackLookDown) pitch = Mathf.MoveTowards(pitch, BackLookDown, Mathf.Max(60f, (pitch - BackLookDown) * 4f) * Time.deltaTime);
                if (head != null) head.localRotation = HeadRotation;
            }
            bool rollKey = CursorLocked && !Inventory.Busy && (GameKeys.Held(GameKeys.Action.Left) || GameKeys.Held(GameKeys.Action.Right));   // (A / D: down off the elbows first, then roll over)
            float liftWant = BackLook && !Rolling && !rollKey ? Mathf.Clamp01((pitch - BackLiftFrom) / (BackLiftFull - BackLiftFrom)) : 0f;
            BackLift = Mathf.MoveTowards(BackLift, liftWant, (liftWant < BackLift && rollKey ? 4f : 2f) * Time.deltaTime);
            if (!FreeLooking && freeYaw != 0f)
            {
                // back round to straight ahead, quickly but not in a snap
                freeYaw = Mathf.MoveTowards(freeYaw, 0f, Mathf.Max(90f, Mathf.Abs(freeYaw) * 6f) * Time.deltaTime);
                if (head != null) head.localRotation = HeadRotation;
            }

            var world = BlockWorld.Instance;
            // Wait behind the loading screen, then stand on the freshly built ground.
            if (world != null && world.IsLoading) { waitedForWorld = true; return; }
            if (waitedForWorld) { waitedForWorld = false; if (keepPlace) keepPlace = false; else PlaceOnGround(); }
            if (world != null)
            {
                if (Mantling) UpdateMantle();   // (pulling up onto a ledge: nothing else moves you till it's done)
                else if (Hanging) UpdateHang(world);
                else if (UpdateGhost(kb, world)) GhostMove(kb);   // (creative's ghost: through everything, unseen)
                else { UpdateFlying(); UpdateStance(world); Move(world); UpdateLean(world); UpdateLedgeReach(world); UpdateBackUp(); }
            }

            // Safety net: only below the world's unbreakable floor (you can dig all the way down).
            float limit = world != null ? Mathf.Min(killY, world.WorldFloorY - 8f) : killY;
            // (out of the bottom of the world: dead; lava: it burns)
            var stats = PlayerStats.Instance;
            if (transform.position.y < limit) { if (stats != null) stats.Kill(); else Respawn(); }
            else if (world != null && TouchingLava(world)) { if (stats != null) stats.InLava(); else Respawn(); }
        }

        // how far round from the body the view can go where the body can't follow - free looking, or on a
        // ledge (the body's neck turns 80°: PlayerModel); the view stops there rather than spinning on round
        // (2026-10-22 23:38; free look went to 150° until then)
        public const float HeadTurnLimit = 80f;
        // Lying on your back (2026-10-23 01:40, user: "limit head movement and camera movement"): the view stays within
        // BackLookYaw either side of the way your feet point and no lower than BackLookDown (pitch; - is up) - so never
        // more than 65° from straight up, the most the head turns from resting on the floor (PlayerModel.AimHeadOnBack),
        // and never back over the top of your head. Not while getting up off it.
        public const float BackLookYaw = 70f, BackLookDown = 20f;   // (-25 until 01:45, when looking down started lifting the chest)
        // Looking down along yourself on your back lifts you up on your elbows to see (2026-10-23 01:45, user: "looking down
        // lifts up the chest to give a better view"): BackLift (0 flat .. 1 up on the elbows; PlayerModel.BackLift) follows
        // where you look - from BackLiftFrom (pitch) to BackLiftFull - eased, and the view rises with the head
        // (BackLiftShift: up BackLiftUp, toward the feet BackLiftFeet, in blocks - the head's move, traced in the preview).
        public const float BackLiftFrom = -40f, BackLiftFull = 10f, BackLiftUp = 0.22f, BackLiftFeet = 0.075f;
        public float BackLift { get; private set; }
        Vector3 BackLiftShift => BackLift <= 0f ? Vector3.zero
            : transform.InverseTransformDirection(Quaternion.Euler(0f, ProneYaw + 180f, 0f) * Vector3.forward) * (BackLiftFeet * Mathf.SmoothStep(0f, 1f, BackLift))
              + Vector3.up * (BackLiftUp * Mathf.SmoothStep(0f, 1f, BackLift));
        bool BackLook => OnBack && BackUp01 < 0f && CurrentStance == Stance.Prone;
        // In first person the view can't swing round behind you ahead of the body (2026-10-27, user: "lets make it so in first
        // person u cant swing your camera behind u and have to wait for the body to move"): it goes no further than the head
        // turns (HeadTurnLimit) from where the body faces right now (PlayerModel.BodyYaw), and as the body comes round after it
        // (at its own pace - PlayerModel.MaxBodyTurn) it can go on round. Free look too. Not on a ledge or lying on the back
        // (their own limits), not lying face down (the body never turns with the view there; looking round rolls you over),
        // not getting up off the back, and not in third person.
        PlayerModel leashModel; bool leashLooked;
        bool BodyLeash
        {
            get
            {
                if (ThirdPersonView.Mode != 0 || Hanging || Mantling || BackLook || BackUp01 >= 0f || CurrentStance == Stance.Prone) return false;
                if (!leashLooked) { leashModel = GetComponent<PlayerModel>(); leashLooked = true; }
                return leashModel != null && leashModel.isActiveAndEnabled;
            }
        }
        void Look(Vector2 delta)
        {
            delta *= lookSensitivity;
            float yaw = delta.x;
            if (Hanging || Mantling)
            {
                float d = Mathf.DeltaAngle(WallYaw, transform.eulerAngles.y + freeYaw);
                if (Mathf.Abs(d) <= HeadTurnLimit) yaw = Mathf.Clamp(d + yaw, -HeadTurnLimit, HeadTurnLimit) - d;
                else yaw = Mathf.Sign(yaw) == Mathf.Sign(d) ? 0f : yaw;   // (already past it: only back toward the wall)
            }
            if (BackLook)
            {
                float d = Mathf.DeltaAngle(ProneYaw + 180f, transform.eulerAngles.y + freeYaw);
                if (Mathf.Abs(d) <= BackLookYaw) yaw = Mathf.Clamp(d + yaw, -BackLookYaw, BackLookYaw) - d;
                else yaw = Mathf.Sign(yaw) == Mathf.Sign(d) ? 0f : yaw;   // (past it: only back toward the feet)
            }
            if (BodyLeash)
            {
                float d = Mathf.DeltaAngle(leashModel.BodyYaw, transform.eulerAngles.y + freeYaw);
                if (Mathf.Abs(d) <= HeadTurnLimit) yaw = Mathf.Clamp(d + yaw, -HeadTurnLimit, HeadTurnLimit) - d;
                else yaw = Mathf.Sign(yaw) == Mathf.Sign(d) ? 0f : yaw;   // (already past it - just back from third person, say: only back toward the body, which is coming round anyway)
            }
            if (FreeLooking) freeYaw = Mathf.Clamp(freeYaw + yaw, -HeadTurnLimit, HeadTurnLimit);   // (free look: only the view turns)
            else transform.Rotate(0f, yaw, 0f);
            float np = Mathf.Clamp(pitch - delta.y, minPitch, maxPitch);
            if (BackLook && np > BackLookDown) np = Mathf.Min(np, Mathf.Max(pitch, BackLookDown));   // (on the back: no lower - only back up if it's still coming up)
            pitch = np;
            if (head != null) head.localRotation = HeadRotation;
        }

        // ---------------------------------------------------------------- leaning

        void StopLeaning()
        {
            if (Lean == 0f && leanWant == 0f) return;
            Lean = 0f; leanWant = 0f;
            if (head != null && currentEye >= 0f) { head.localPosition = new Vector3(0f, currentEye, 0f) + BackLiftShift; head.localRotation = HeadRotation; }
        }

        // Held lean keys bend you over to one side (standing or crouched, on your feet or in the air) -
        // to look round a corner. The view moves out to that side, drops a little and tilts, but never
        // into a block: it stops 0.15 short of the first one.
        void UpdateLean(BlockWorld world)
        {
            float want = 0f;
            bool can = CursorLocked && !Inventory.Busy && !Flying && !Swimming && CurrentStance != Stance.Prone;
            if (can)
            {
                if (GameKeys.Held(GameKeys.Action.LeanLeft)) want -= 1f;
                if (GameKeys.Held(GameKeys.Action.LeanRight)) want += 1f;
            }
            leanWant = Mathf.MoveTowards(leanWant, want, leanSpeed * Time.deltaTime);
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.Abs(leanWant));
            float side = Mathf.Sign(leanWant);
            // room out to that side, from where the eyes are without the lean
            float room = leanDistance;
            if (amount > 0f && leanDistance > 0f)
            {
                const float margin = 0.15f, step = 0.05f;
                Vector3 from = transform.TransformPoint(new Vector3(0f, currentEye, 0f));
                Vector3 dir = transform.right * side;
                for (float t = step; t <= leanDistance + margin + 0.001f; t += step)
                {
                    Vector3 p = from + dir * t + Vector3.down * (leanDrop * Mathf.Min(1f, t / leanDistance));
                    if (world.SolidAtPoint(p)) { room = Mathf.Max(0f, t - step - margin); break; }   // (a stalactite or stalagmite: only where it is - 2026-11-12)
                }
                room = Mathf.Min(room, leanDistance);
            }
            if (leanDistance <= 0f) { Lean = 0f; return; }
            // (eased, so coming out from a wall leans back out smoothly - but never further than the room)
            float target = side * Mathf.Min(amount * leanDistance, room) / leanDistance;
            float lean = Mathf.MoveTowards(Lean, target, 8f * Time.deltaTime);
            if (lean != 0f && Mathf.Sign(lean) == side) lean = side * Mathf.Min(Mathf.Abs(lean), room / leanDistance);
            Lean = lean;
            if (head != null)
            {
                head.localPosition = new Vector3(0f, currentEye, 0f) + LeanShift + BackLiftShift;
                head.localRotation = HeadRotation;
            }
        }

        // ---------------------------------------------------------------- flying

        /// <summary>Creative: can you fly at all (F6 turns it off and on; remembered between plays)?</summary>
        public static bool FlightAllowed
        {
            get { if (flightAllowed < 0) flightAllowed = PlayerPrefs.GetInt(FlightPref, 1); return flightAllowed != 0; }
            set { flightAllowed = value ? 1 : 0; PlayerPrefs.SetInt(FlightPref, flightAllowed); }
        }
        static int flightAllowed = -1;
        const string FlightPref = "forgotten.flight";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFlight() { flightAllowed = -1; }

        // creative: Jump twice quickly starts flying, and twice again stops it (you fall from there).
        // F6 turns flying off (and stops it, if you're flying: you fall) or back on.
        void UpdateFlying()
        {
            if (!Inventory.Endless) { Flying = false; return; }
            var kb = Keyboard.current;
            if (kb != null && kb.f6Key.wasPressedThisFrame && !MainMenu.IsOpen && !Inventory.Busy)
            {
                FlightAllowed = !FlightAllowed;
                if (!FlightAllowed) { Flying = false; lastJumpTap = -10f; }
                var note = Inventory.Instance;
                if (note != null) note.Say(FlightAllowed ? "flight on (F6)" : "flight off (F6)");
            }
            if (!FlightAllowed) { Flying = false; return; }
            if (!CursorLocked || !GameKeys.Pressed(GameKeys.Action.Jump)) return;
            // (walking in the ready stance, Jump is a side step - two of them quickly don't start flying)
            var cmbF = Combat.Instance;
            if (!Flying && Grounded && MoveKeys.sqrMagnitude > 0.01f && cmbF != null && cmbF.Ready && cmbF.gameObject == gameObject) { lastJumpTap = -10f; return; }
            if (Time.time - lastJumpTap <= doubleTapTime)
            {
                Flying = !Flying;
                lastJumpTap = -10f;
                if (Flying) { verticalVelocity = 0f; proneToggled = false; crouchToggled = false; }
                var inv = Inventory.Instance;
                if (inv != null) inv.Say(Flying ? "flying" : "not flying");
            }
            else lastJumpTap = Time.time;
        }

        /// <summary>Stops flying (put down on the ground, say).</summary>
        public void Land() { Flying = false; }

        // ---------------------------------------------------------------- stance

        // Shift (held) crouches, Z toggles prone. Getting up needs room above your head;
        // where there isn't any you stay low until there is.
        void UpdateStance(BlockWorld world)
        {
            bool locked = CursorLocked;
            if (locked && GameKeys.Pressed(GameKeys.Action.LieDown)) { proneToggled = !proneToggled; crouchToggled = false; }
            if (locked && proneToggled && GameKeys.Pressed(GameKeys.Action.Jump)) { proneToggled = false; getUpFrame = Time.frameCount; } // jump gets you up
            if (locked && crouchToggled && !Flying && GameKeys.Pressed(GameKeys.Action.Jump)) { crouchToggled = false; getUpFrame = Time.frameCount; }   // (crouched, jump stands you up rather than jumping: 2026-10-23)
            // the crouch key toggles crouching (lying down, it brings you up onto your haunches)
            if (locked && !Flying && GameKeys.Pressed(GameKeys.Action.Crouch))
            {
                if (proneToggled) { proneToggled = false; crouchToggled = true; }
                else crouchToggled = !crouchToggled;
            }
            if (Flying) { proneToggled = false; crouchToggled = false; }   // (flying: the crouch key takes you down, it doesn't crouch you)
            bool crouchHeld = !Flying && crouchToggled;

            Stance want = proneToggled ? Stance.Prone : crouchHeld ? Stance.Crouching : Stance.Standing;
            // lying down needs room for the whole body along the floor
            if (want == Stance.Prone && CurrentStance != Stance.Prone && !PickProneYaw(world))
            {
                proneToggled = false;
                want = CurrentStance;
                var inv = Inventory.Instance;
                if (inv != null) inv.Note("no room to lie down");
            }
            // rise only as far as there's room
            if (want == Stance.Standing && CurrentStance != Stance.Standing && !Fits(world, height))
                want = Fits(world, crouchHeight) ? Stance.Crouching : Stance.Prone;
            if (want == Stance.Crouching && CurrentStance == Stance.Prone && !Fits(world, crouchHeight))
                want = Stance.Prone;
            // (squeezed down onto the floor with no room to stand or crouch - a block put where you
            // are: lie whichever way fits best; there's nowhere better to be)
            if (want == Stance.Prone && CurrentStance != Stance.Prone && !PickProneYaw(world))
                ProneYaw = transform.eulerAngles.y;
            // getting up off the floor, or lying down from standing, goes through a crouch on the way
            // (prone -> crouch -> stand, stand -> crouch -> prone), held a moment (stanceStepTime)
            bool through = false;
            if (want != CurrentStance && Fits(world, crouchHeight) &&
                ((want == Stance.Standing && CurrentStance == Stance.Prone) || (want == Stance.Prone && CurrentStance == Stance.Standing)))
            {
                want = Stance.Crouching;
                through = true;
            }
            else if (want != Stance.Crouching && CurrentStance == Stance.Crouching && passingThrough && Time.time < crouchedAt + stanceStepTime + (passFromProne ? getUpTime : 0f))
                want = Stance.Crouching;   // (still on the way)
            if (want == Stance.Crouching && CurrentStance != Stance.Crouching) { crouchedAt = Time.time; passingThrough = through; passFromProne = CurrentStance == Stance.Prone; }
            // getting up while lying on your back: sit up and get up facing your feet - if there's room to crouch
            // there (else you roll over and get up through hands and knees as usual)
            if (CurrentStance == Stance.Prone && want != Stance.Prone && OnBack)
            {
                Vector3 toFeet = Quaternion.Euler(0f, ProneYaw + 180f, 0f) * Vector3.forward;
                Vector3 to = transform.position + toFeet * BackUpTravel, mid = transform.position + toFeet * (BackUpTravel * 0.5f);
                if (FitsShape(world, to, crouchHeight, 1, 0f) && FitsShape(world, mid, crouchHeight, 1, 0f))
                { BackUp01 = 0f; backUpFrom = transform.position; backUpTo = to; }
            }
            else if (want != Stance.Crouching) passingThrough = false;
            CurrentStance = want;

            // lying down: look round behind you to flip onto your back; try to move to flip onto your front
            if (CurrentStance == Stance.Prone && !Flying && head != null)
            {
                float behind = Mathf.Abs(Mathf.DeltaAngle(ProneYaw, head.eulerAngles.y));
                bool moveKey = locked && !Inventory.Busy && (GameKeys.Held(GameKeys.Action.Forward) || GameKeys.Held(GameKeys.Action.Back)
                               || GameKeys.Held(GameKeys.Action.Left) || GameKeys.Held(GameKeys.Action.Right));
                if (waitLookAhead && behind < rollOnBackLook - 30f) waitLookAhead = false;
                if (!OnBack && !waitLookAhead && !moveKey && behind > rollOnBackLook) { OnBack = true; rollingUntil = Time.time + RollTime; RollSide = Mathf.DeltaAngle(ProneYaw, head.eulerAngles.y) >= 0f ? 1f : -1f; }   // (rolling the way you look: round over the right +1, the left -1)   // (not while crawling)
                // (on your back, W crawls you along it head first and Q / E turn you round on it; A / D roll you over onto your front)
                bool sideKey = locked && !Inventory.Busy && (GameKeys.Held(GameKeys.Action.Left) || GameKeys.Held(GameKeys.Action.Right));
                if (OnBack && sideKey && !Rolling && BackLift <= 0.02f)
                {
                    // back over onto your front the way you press (2026-10-23 01:55): D over your right side, A over your left. On
                    // the back his right is the other way across his body from lying face down, so D is the roll that went
                    // onto the back over the left (-1) played backwards, and A the +1 one.
                    bool pressR = GameKeys.Held(GameKeys.Action.Right), pressL = GameKeys.Held(GameKeys.Action.Left);
                    if (pressR != pressL) RollSide = pressR ? -1f : 1f;
                    OnBack = false; waitLookAhead = behind > rollOnBackLook - 30f; rollingUntil = Time.time + RollTime;
                }
            }
            else { OnBack = false; waitLookAhead = false; }

            // camera eases to the new eye height
            if (currentEye < 0f) currentEye = TargetEye;
            currentEye = Mathf.MoveTowards(currentEye, TargetEye, stanceChangeSpeed * Time.deltaTime);
            if (head != null) head.localPosition = new Vector3(0f, currentEye, 0f) + BackLiftShift;
        }

        // Would the (upright, one-box) body fit here at this height - getting up, say?
        bool Fits(BlockWorld world, float h) => FitsShape(world, transform.position, h, 1, 0f);

        // Would the body, as it is now (its stance's boxes), fit with its feet here?
        bool FitsAt(BlockWorld world, Vector3 p, float h) => FitsShape(world, p, h, BoxCount, ProneYaw);

        // ---------------------------------------------------------------- creative's ghost mode
        // (2026-10-25, user: "a ghost mode to creative that makes me not seeable and able to clip through blocks"): F4
        // turns it on and off. While it's on you fly through anything - blocks don't stop you - at flying speed (Shift
        // for faster), Space up, the crouch key down; and nothing sees or hears you: rats, slime cubes and Dark Players
        // act as if you weren't there, and you make no noise. Turned off inside something, you're lifted up to the
        // first open space. Outside creative it's always off.

        /// <summary>Creative's ghost mode is on: you go through blocks, and creatures neither see nor hear you.</summary>
        public static bool Ghost { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGhost() { Ghost = false; }

        // F4 (creative only): on and off. True while it's on.
        bool UpdateGhost(Keyboard kb, BlockWorld world)
        {
            if (!MainMenu.Creative) { if (Ghost) LeaveGhost(world); return false; }
            if (kb != null && kb.f4Key.wasPressedThisFrame && !MainMenu.IsOpen && !Inventory.Busy && !PlayerStats.Dead)
            {
                if (Ghost) LeaveGhost(world);
                else
                {
                    Ghost = true;
                    Flying = true; Climbing = false; Grounded = false;
                    proneToggled = false; crouchToggled = false;
                    horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
                    StopLeaning();
                }
                var note = Inventory.Instance;
                if (note != null) note.Say(Ghost ? "ghost (F4): unseen, through everything" : "ghost off");
            }
            return Ghost;
        }

        // out of it: if you're inside something, up to the first place you fit (still flying - you can land)
        void LeaveGhost(BlockWorld world)
        {
            Ghost = false;
            if (world == null) return;
            Vector3 p = transform.position;
            for (int i = 0; i < 160 && !FitsAt(world, p, BodyHeight); i++) p.y = Mathf.Floor(p.y) + 1f;
            transform.position = p;
            horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
        }

        // flying, through everything: the way you face, Space up, the crouch key down
        void GhostMove(Keyboard kb)
        {
            Flying = true; Grounded = false; Climbing = false;
            float dt = Time.deltaTime;
            bool can = CursorLocked && !Inventory.Busy;
            Vector2 input = Vector2.zero;
            if (can)
            {
                if (GameKeys.Held(GameKeys.Action.Forward)) input.y += 1f;
                if (GameKeys.Held(GameKeys.Action.Back)) input.y -= 1f;
                if (GameKeys.Held(GameKeys.Action.Right)) input.x += 1f;
                if (GameKeys.Held(GameKeys.Action.Left)) input.x -= 1f;
            }
            if (input.sqrMagnitude > 1f) input.Normalize();
            float speed = flySpeed * (can && kb != null && kb.leftShiftKey.isPressed ? 2.5f : 1f);
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = transform.right; right.y = 0f; right.Normalize();
            Vector3 want = (fwd * input.y + right * input.x) * speed;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, want, 60f * dt);
            float ud = !can ? 0f : (GameKeys.Held(GameKeys.Action.Jump) ? 1f : 0f) - (GameKeys.Held(GameKeys.Action.Crouch) ? 1f : 0f);
            verticalVelocity = Mathf.MoveTowards(verticalVelocity, ud * flyUpSpeed * (speed / flySpeed), 40f * dt);
            transform.position += (horizontalVelocity + Vector3.up * verticalVelocity) * dt;
        }

        // is the block in cell c in the way of a footprint (x0..x1, z0..z1) with its feet at feetY: its top above the feet - and something
        // of it there at all (a half standing upright fills only half its cell: beside it, TopIn is 0 - 2026-10-26 22:27, user: "walking
        // up to 2 stacked standing upright half blocks bumps me up into the air": the upper one, at head height, counted as in the way
        // with its top at its own bottom, and the fall was stopped there - lifting you onto it)
        // (and not wholly above the head: a half at the top of its cell starts half way up it - BottomIn, 2026-11-03 02:12)
        static bool InTheWay(BlockWorld world, Vector3Int c, float x0, float x1, float z0, float z1, float feetY, float headY)
        {
            float h = world.TopIn(c, x0, x1, z0, z1);
            return h > 0f && c.y + h > feetY + Eps && c.y + world.BottomIn(c) < headY - Eps;
        }

        bool FitsShape(BlockWorld world, Vector3 p, float h, int boxes, float yaw)
        {
            for (int i = 0; i < boxes; i++)
            {
                BoxAt(i, yaw, out float dx, out float dz, out float r);
                float px = p.x + dx, pz = p.z + dz;
                Vector3Int cMin = Vector3Int.FloorToInt(new Vector3(px - r + Eps, p.y + Eps, pz - r + Eps));
                Vector3Int cMax = Vector3Int.FloorToInt(new Vector3(px + r - Eps, p.y + h - Eps, pz + r - Eps));
                for (int x = cMin.x; x <= cMax.x; x++)
                for (int y = cMin.y; y <= cMax.y; y++)
                for (int z = cMin.z; z <= cMax.z; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c) && InTheWay(world, c, px - r, px + r, pz - r, pz + r, p.y, p.y + h)) return false;   // (a slab below your feet isn't in the way; a stair's step neither - TopIn)
                }
                // a gliding block (BlockMover, 2026-11-07): out of the grid while it moves, but as solid as any
                if (BlockMover.Blocks(px - r, p.y, pz - r, px + r, p.y + h, pz + r)) return false;
                if (Crucibles.Blocks(px - r, p.y, pz - r, px + r, p.y + h, pz + r)) return false;   // (and molds and crucibles set down - Crucibles, 2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
            }
            return true;
        }

        /// <summary>Would you fit standing (as you are now) at p? (BlockMover: carrying you, shoving you aside.)</summary>
        public bool FitsHere(BlockWorld world, Vector3 p) => FitsAt(world, p, BodyHeight);

        // Which way to lie down: the way the body faces if it fits there, else the way you look, else
        // straight along the blocks nearest that (down a 1-wide tunnel), else any of the other three.
        // False if the body can't lie down here at all.
        bool PickProneYaw(BlockWorld world)
        {
            var model = GetComponent<PlayerModel>();
            float view = transform.eulerAngles.y;
            float snapped = Mathf.Round(view / 90f) * 90f;
            float[] tries = { model != null ? model.BodyYaw : view, view, snapped, snapped + 90f, snapped - 90f, snapped + 180f };
            foreach (float yaw in tries)
                if (FitsShape(world, transform.position, proneHeight, ProneBoxes, yaw)) { ProneYaw = yaw; return true; }
            return false;
        }

        [Tooltip("How high a step you walk straight up onto without jumping (a slab - a slime's corpse - is half a block).")]
        public float stepHeight = 0.5f;

        /// <summary>Could you stand with your feet at height y, where you are (nothing in the way)?</summary>
        public bool CanStandAt(BlockWorld world, float y) => FitsAt(world, new Vector3(transform.position.x, y, transform.position.z), BodyHeight);
        /// <summary>Lifts you to stand with your feet at height y, where you are (a slab stacked into a block under you).</summary>
        public void StandAt(float y) { var p = transform.position; if (y > p.y) { p.y = y; transform.position = p; } }

        // Walking into something no taller than stepHeight (a slab) while on the ground: up onto it, as
        // you go, if there's room - rather than stopping at it. True if it stepped up.
        bool StepUp(BlockWorld world, int axis, float amount)
        {
            if (amount == 0f || !Grounded || Flying || verticalVelocity > 0f) return false;
            Vector3 p = transform.position;
            p[axis] += amount;
            float h = BodyHeight, top = p.y;
            for (int i = 0; i < BoxCount; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                Vector3Int cMin = Vector3Int.FloorToInt(new Vector3(p.x + dx - r + Eps, p.y + Eps, p.z + dz - r + Eps));
                Vector3Int cMax = Vector3Int.FloorToInt(new Vector3(p.x + dx + r - Eps, p.y + h - Eps, p.z + dz + r - Eps));
                for (int x = cMin.x; x <= cMax.x; x++)
                for (int y = cMin.y; y <= cMax.y; y++)
                for (int z = cMin.z; z <= cMax.z; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    if (!world.IsSolid(c)) continue;
                    float ch = world.TopIn(c, p.x + dx - r, p.x + dx + r, p.z + dz - r, p.z + dz + r);   // (a stair: half high over its step - up one half at a time)
                    if (ch <= 0f) continue;   // (nothing of it under this footprint: a half standing upright beside you)
                    if (y + world.BottomIn(c) >= p.y + h - Eps) continue;   // (a half at the top of its cell, all of it over your head - 2026-11-03)
                    float t = y + ch;
                    if (t <= p.y + Eps) continue;
                    if (t - transform.position.y > stepHeight + Eps) return false;   // (too tall to step onto)
                    top = Mathf.Max(top, t);
                }
                if (Crucibles.HighestIn(p.x + dx - r, p.y, p.z + dz - r, p.x + dx + r, p.y + h, p.z + dz + r, Eps, out float mt))   // (and molds and crucibles set down - Crucibles, 2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
                {
                    if (mt - transform.position.y > stepHeight + Eps) return false;
                    top = Mathf.Max(top, mt);
                }
            }
            p.y = top + Eps;
            if (!FitsAt(world, p, h)) return false;
            transform.position = p;
            return true;
        }

        // ---------------------------------------------------------------- movement

        void Move(BlockWorld world)
        {
            float dt = Time.deltaTime;

            Vector2 input = Vector2.zero;
            if (CursorLocked)
            {
                if (GameKeys.Held(GameKeys.Action.Forward)) input.y += 1;
                if (GameKeys.Held(GameKeys.Action.Back)) input.y -= 1;
                if (GameKeys.Held(GameKeys.Action.Right)) input.x += 1;
                if (GameKeys.Held(GameKeys.Action.Left)) input.x -= 1;
            }
            MoveKeys = input;
            if (BackUp01 >= 0f || Rolling) input = Vector2.zero;   // (not getting up off your back, nor rolling over either way)
            else if (OnBack) input = new Vector2(0f, Mathf.Max(0f, input.y));   // (on your back: W crawls you along it head first - BackCrawl; only head first, 01:14)

            // Lying down, the lean keys (Q / E) turn you round on the floor instead - left / right,
            // about your head, the legs swinging round, and the view turning with you. Only as far as
            // the body fits.
            ProneTurning = 0;
            if (CurrentStance == Stance.Prone && !Flying && !Rolling && BackUp01 < 0f && CursorLocked && !Inventory.Busy)   // (on your back too, since 01:14)
            {
                int dirKey = (GameKeys.Held(GameKeys.Action.LeanRight) ? 1 : 0) - (GameKeys.Held(GameKeys.Action.LeanLeft) ? 1 : 0);
                if (dirKey != 0)
                {
                    float turn = dirKey * (OnBack ? BackTurnSpeed : proneTurnSpeed) * dt;
                    if (FitsShape(world, transform.position, proneHeight, ProneBoxes, ProneYaw + turn))
                    {
                        // (not round so your hands or feet go out over a drop they were clear of)
                        float was = ProneYaw;
                        bool held = !crouchStopsAtEdges || !Grounded || EdgeHolds(world);
                        ProneYaw = Mathf.Repeat(ProneYaw + turn, 360f);
                        if (held && crouchStopsAtEdges && Grounded && !EdgeHolds(world)) ProneYaw = was;
                        else { ProneTurning = dirKey; transform.Rotate(0f, turn, 0f); }
                    }
                }
            }

            // In water: slower, sinks gently, and holding jump swims up - only where it's deep enough (2026-10-30, user: "make it so u need
            // atlest 2 blocks deep to swim": swimDepth blocks of water in your own column, from its bottom up); shallower, you wade - on your
            // feet as on land, a little slower
            bool wet = InWater(world);
            bool swimming = wet && WaterDepth(world, swimDepth) >= swimDepth;
            TouchingWater = wet;
            Swimming = swimming;
            // On a ladder or vines: forward (or jump) climbs, back climbs down, nothing hangs on; you
            // move about more slowly on it
            float climbRate = Flying || swimming || CurrentStance == Stance.Prone ? 0f : ClimbableRate(world);
            bool climbing = climbRate > 0f;
            Climbing = climbing;
            // caught in a web (2026-11-07 22:54, user: "Lets make a web block"; chose: it slows and sticks you, found in caves and spun by spiders, crossed see-through pictures): any of the body in one, you crawl through it at WebSpeed of your pace, run into it you stop
            // dead, you can't jump in it, and falling into it it holds you - you sink through slowly
            bool webbed = !Flying && InWebBlock(world);
            InWeb = webbed;
            // standing on your feet (not flying or swimming), stepping sideways is only as quick as
            // crouching - a sidestep, not a run
            float sideways = CurrentStance == Stance.Standing && !Flying && !swimming ? crouchSpeedFactor : 1f;
            // and backing up is slower than going forward (2026-10-22)
            float back = input.y < 0f && !Flying && !swimming ? backSpeedFactor : 1f;
            Vector3 wish = transform.right * (input.x * sideways) + transform.forward * (input.y * back);
            // on your back: along the way you lie, head first (W) or feet first (S), slower than crawling
            if (OnBack) wish = Quaternion.Euler(0f, ProneYaw, 0f) * Vector3.forward * (input.y * back * BackCrawlFactor);
            wish.y = 0f;
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            float stanceSpeed = CurrentStance == Stance.Prone ? proneSpeedFactor
                              : CurrentStance == Stance.Crouching ? crouchSpeedFactor : 1f;
            float speed = (Flying ? flySpeed : walkSpeed * (swimming ? swimSpeedFactor : wet ? wadeSpeed : 1f) * stanceSpeed * Blights.SpeedScale) * Mathf.Clamp01(slowFactor);   // (Blights.SpeedScale: soaked clothes, 2026-10-31)
            if (climbing && !Grounded) speed *= 0.5f;
            if (webbed) speed *= WebSpeed;
            // (2026-10-24, user: "half player movement speed in ready stance") weapon up, he moves at half speed
            var cmb = Combat.Instance;
            bool ready = !Flying && cmb != null && cmb.Ready && cmb.gameObject == gameObject;
            // the side step: Jump while walking in the ready stance (on your feet, on the ground) - full speed a moment, no jump
            // (in the cooldown the press does nothing - it doesn't turn into a jump)
            bool sideStepPress = ready && Grounded && !swimming && !climbing && CurrentStance == Stance.Standing && CursorLocked
                                 && input.sqrMagnitude > 0.01f && GameKeys.Pressed(GameKeys.Action.Jump);
            if (sideStepPress && SideStepReady) sideStepAt = Time.time;
            if (ready)
            {
                float since = Time.time - sideStepAt;
                float full = since < SideStepTime - SideStepEase ? 1f : 1f - Mathf.Clamp01((since - (SideStepTime - SideStepEase)) / SideStepEase);
                speed *= Mathf.Lerp(ReadySpeedFactor, 1f, full);
            }
            if (cmb != null && cmb.gameObject == gameObject) speed *= cmb.GuardSpeed;   // (slower behind the large shield, blocking - 2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs)
            { var pinv = Inventory.Instance; if (pinv != null) speed *= pinv.PlateSpeed(); }   // (crude wooden plate armour slows you, the heavier the more - 2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - chose protection vs speed)
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wish * speed, acceleration * speed * dt);
            if (webbed) horizontalVelocity = Vector3.ClampMagnitude(horizontalVelocity, speed);   // (into a web at a run: stopped dead)
            // held (a spider has you in its legs, dragging you off - 2026-11-07, user: "Lets work on the attacks"): you go where it pulls
            // you (Pull), not where you'd walk; you can't jump away
            if (Held) horizontalVelocity = pullVelocity;

            if (Flying)
            {
                // no falling: Jump held rises, Crouch held sinks, neither hangs still
                int ud = 0;
                if (CursorLocked && GameKeys.Held(GameKeys.Action.Jump)) ud++;
                if (CursorLocked && GameKeys.Held(GameKeys.Action.Crouch)) ud--;
                verticalVelocity = Mathf.MoveTowards(verticalVelocity, ud * flyUpSpeed, 30f * dt);
            }
            else if (swimming)
            {
                bool up = CursorLocked && GameKeys.Held(GameKeys.Action.Jump);
                float target = up ? swimUpSpeed : -sinkSpeed;
                // no higher out of the water than your shoulders (2026-10-31 01:08, user: "lets make it swimming not let u go above your
                // shoulder"): swimming up stops with the surface at them (swimChest of your height - the chest since 2026-11-01) - holding jump there keeps you up,
                // treading water; above it (dropped in, or the water fell away) you settle back down to it. Out of deep water you climb
                // a bank (TryMantle) rather than jump.
                float swimTop = WaterSurface(world);
                if (!float.IsNaN(swimTop))
                {
                    float swimMaxFeet = swimTop - BodyHeight * swimChest, feetY = transform.position.y;
                    if (target > 0f && feetY >= swimMaxFeet - 0.04f) target = 0f;
                    if (feetY > swimMaxFeet + 0.02f) target = Mathf.Min(target, -0.5f * sinkSpeed);
                    verticalVelocity = Mathf.MoveTowards(verticalVelocity, target, 12f * dt);
                    if (verticalVelocity > 0f) verticalVelocity = Mathf.Min(verticalVelocity, Mathf.Max(0f, (swimMaxFeet - feetY) / Mathf.Max(dt, 0.0001f)));   // (never past it in a step)
                }
                else verticalVelocity = Mathf.MoveTowards(verticalVelocity, target, 12f * dt);
            }
            else if (climbing)
            {
                bool up = CursorLocked && !Inventory.Busy && (input.y > 0f || GameKeys.Held(GameKeys.Action.Jump));
                bool down = CursorLocked && !Inventory.Busy && input.y < 0f;
                float target = up ? climbRate : down ? -climbRate : 0f;
                verticalVelocity = Mathf.MoveTowards(verticalVelocity, target, 40f * dt);   // (a fall onto one is caught)
            }
            else
            {
                if (Grounded && CursorLocked && GameKeys.Pressed(GameKeys.Action.Jump) && !Held && !webbed && !sideStepPress && CurrentStance != Stance.Prone && CurrentStance != Stance.Crouching && !passingThrough && Time.frameCount != getUpFrame)   // (not crouched: that stands you up)
                    verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
                verticalVelocity = Mathf.Max(verticalVelocity + gravity * dt, -maxFallSpeed);
                if (webbed) verticalVelocity = Mathf.Clamp(verticalVelocity, -WebFall, 0f);   // (a web holds you: falling, you sink through it slowly)
            }

            // Move in small sub-steps so fast falls can't skip through a block.
            Vector3 delta = (horizontalVelocity + Vector3.up * verticalVelocity) * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.3f));
            Vector3 step = delta / steps;

            bool hitFloor = false, hitCeiling = false, hitX = false, hitZ = false;
            float yBefore = transform.position.y;
            // crouching on the ground: don't step off an edge (like sneaking in Minecraft)
            bool edgeSafe = crouchStopsAtEdges && Grounded && !swimming && !Flying && verticalVelocity <= 0f
                            && CurrentStance != Stance.Standing;
            for (int i = 0; i < steps; i++)
            {
                if (MoveAxis(world, 1, step.y)) { if (step.y < 0) hitFloor = true; else hitCeiling = true; step.y = 0; }
                // (an edge only stops a move that would take you over it: if you're already past one -
                // you lay down there, say - you can still move, and back off it)
                Vector3 before = transform.position;
                bool held = edgeSafe && EdgeHolds(world);
                if (MoveAxis(world, 0, step.x)) { if (!StepUp(world, 0, step.x)) { hitX = true; step.x = 0; } }
                if (held && !EdgeHolds(world)) { transform.position = before; hitX = true; step.x = 0; }
                before = transform.position;
                held = edgeSafe && EdgeHolds(world);
                if (MoveAxis(world, 2, step.z)) { if (!StepUp(world, 2, step.z)) { hitZ = true; step.z = 0; } }
                if (held && !EdgeHolds(world)) { transform.position = before; hitZ = true; step.z = 0; }
            }

            // rats and Dark Players are solid: out of any you've walked into (or that's run into you), sideways -
            // and no more speed on into it (not slime cubes: walking into one is how it gets you - see Bodies)
            var shove = Forgotten.Creatures.Bodies.PushOutPlayer(transform.position, radius, BodyHeight);
            if (shove.sqrMagnitude > 1e-8f)
            {
                Vector3 unshoved = transform.position;
                bool held = edgeSafe && EdgeHolds(world);
                MoveAxis(world, 0, shove.x);
                MoveAxis(world, 2, shove.z);
                if (held && !EdgeHolds(world)) transform.position = unshoved;   // (crouched at an edge: not shoved off it)
                Vector3 n = shove.normalized;
                float into = Vector3.Dot(horizontalVelocity, n);
                if (into < 0f) horizontalVelocity -= n * into;
            }

            if (hitFloor && verticalVelocity < 0f) verticalVelocity = 0f;
            if (hitCeiling && verticalVelocity > 0f) verticalVelocity = 0f;

            // (crouched, backing off an edge used to lower you over it into a hang - TryLowerToHang - taken out at
            // the user's request, 2026-10-22 23:17: the crouch just holds you at the edge)
            // Walking (or climbing, or jumping) into a wall whose top you can reach: you catch the ledge
            // and pull yourself up onto it - if there's room up there to stand
            // (swimming too, since 2026-10-31: with the water held at your shoulders, a bank is climbed out onto, not jumped)
            if (!Flying && CurrentStance != Stance.Prone && CursorLocked && !Inventory.Busy && input.y > 0.5f && (hitX || hitZ)
                && TryMantle(world, hitX, hitZ, climbing)) return;
            if (climbing)
            {
                // at the top of a ladder (nothing to pull up onto): you stop there, rather than climbing
                // off its top and dropping back on
                if (verticalVelocity > 0f && ClimbableRate(world) <= 0f)
                {
                    var stay = transform.position; stay.y = yBefore; transform.position = stay;
                    verticalVelocity = 0f;
                }
                ClimbDistance += transform.position.y - yBefore;
            }
            if (hitX) horizontalVelocity.x = 0f;
            if (hitZ) horizontalVelocity.z = 0f;

            // (flying down onto the ground: you land, and walk again)
            if (Flying && hitFloor) Flying = false;
            Grounded = !Flying && (hitFloor || (verticalVelocity <= 0f && SolidBelow(world)));
        }

        /// <summary>
        /// Moves along one axis (0=x, 1=y, 2=z). If that lands the body inside any
        /// solid block, it's pushed back flush against the nearest face. Returns true on contact.
        /// </summary>
        bool MoveAxis(BlockWorld world, int axis, float amount)
        {
            if (amount == 0f) return false;

            Vector3 p = transform.position;
            p[axis] += amount;

            float height = BodyHeight;
            bool hit = false;
            float resolved = p[axis];
            // (each of the body's boxes; lying down there are several, back along the body)
            for (int i = 0; i < BoxCount; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                float off = axis == 0 ? dx : axis == 2 ? dz : 0f;
                Vector3Int cMin = Vector3Int.FloorToInt(new Vector3(p.x + dx - r + Eps, p.y + Eps, p.z + dz - r + Eps));
                Vector3Int cMax = Vector3Int.FloorToInt(new Vector3(p.x + dx + r - Eps, p.y + height - Eps, p.z + dz + r - Eps));
                for (int x = cMin.x; x <= cMax.x; x++)
                for (int y = cMin.y; y <= cMax.y; y++)
                for (int z = cMin.z; z <= cMax.z; z++)
                {
                    var cell = new Vector3Int(x, y, z);
                    if (!world.IsSolid(cell)) continue;
                    // (a short block - a slab - fills only the bottom of its cell: clear of it if you're above its top)
                    float th = world.TopIn(cell, p.x + dx - r, p.x + dx + r, p.z + dz - r, p.z + dz + r);   // (a stair: whole over its back, half over its step)
                    if (th <= 0f) continue;   // (nothing of it under this footprint - a half standing upright in the other half of the cell)
                    float top = y + th;
                    if (top <= p.y + Eps) continue;
                    // (a half at the top of its cell starts half way up it: clear of it if your head's under that - you walk, crouch or crawl
                    // into its open lower half, and a jump stops at its underside - 2026-11-03 02:12)
                    float bottom = y + world.BottomIn(cell);
                    if (bottom >= p.y + height - Eps) continue;
                    hit = true;

                    float limit;
                    if (axis == 1)
                        limit = amount > 0 ? bottom - height - Eps : top + Eps;
                    else
                    {
                        // (against the near side of what's above your feet: the cell - or a stair's rise, stood on its step)
                        world.SpanAbove(cell, p.y + Eps, out float sx0, out float sx1, out float sz0, out float sz1);
                        float lo = axis == 0 ? sx0 : sz0, hi = axis == 0 ? sx1 : sz1;
                        limit = (amount > 0 ? lo - r - Eps : hi + r + Eps) - off;
                    }
                    resolved = amount > 0 ? Mathf.Min(resolved, limit) : Mathf.Max(resolved, limit);
                }
                // and gliding blocks (BlockMover, 2026-11-07): out of the grid while they move, but walked into, landed on and stood on as any
                if (BlockMover.Any && BlockMover.ClampMove(axis, amount, p.x + dx - r, p.y, p.z + dz - r, p.x + dx + r, p.y + height, p.z + dz + r, r, off, height, Eps, ref resolved))
                    hit = true;
                if (Crucibles.ClampMove(axis, amount, p.x + dx - r, p.y, p.z + dz - r, p.x + dx + r, p.y + height, p.z + dz + r, r, off, height, Eps, ref resolved))
                    hit = true;   // (and molds and crucibles set down - Crucibles, 2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
            }

            if (hit) p[axis] = resolved;
            transform.position = p;
            return hit;
        }

        // Kept from going over an edge (crouched or lying): crouched, the ground has to stay under some of
        // your footprint; lying down, it has to stay under your hands (just ahead of your head) - so
        // crawling up to a drop stops you with your hands at its lip - and under your feet (crawling
        // backwards off one).
        bool EdgeHolds(BlockWorld world)
        {
            if (CurrentStance != Stance.Prone) return SolidBelow(world);
            Vector3 p = transform.position;
            float a = ProneYaw * Mathf.Deg2Rad;
            const float handsAhead = 0.1f, handsHalf = 0.08f;   // (0.02 .. 0.18 ahead of your head: the hands, under your face, stop at the lip)
            BoxAt(ProneBoxes - 1, ProneYaw, out float fx, out float fz, out float fr);
            return SolidUnder(world, p.x + Mathf.Sin(a) * handsAhead, p.z + Mathf.Cos(a) * handsAhead, handsHalf, p.y)
                && SolidUnder(world, p.x + fx, p.z + fz, fr, p.y);
        }

        // ground right under a square (centre x, z, half-width r) at feet height y?
        static bool SolidUnder(BlockWorld world, float x, float z, float r, float y)
        {
            int cy = Mathf.FloorToInt(y - 0.01f);
            for (int cx = Mathf.FloorToInt(x - r + Eps); cx <= Mathf.FloorToInt(x + r - Eps); cx++)
            for (int cz = Mathf.FloorToInt(z - r + Eps); cz <= Mathf.FloorToInt(z + r - Eps); cz++)
            {
                var c = new Vector3Int(cx, cy, cz);
                if (world.IsSolid(c)) { float h = world.TopIn(c, x - r, x + r, z - r, z + r); if (h > 0f && cy + h >= y - 0.05f) return true; }
            }
            return BlockMover.TopUnder(x - r, x + r, z - r, z + r, y)   // (standing on a gliding block)
                || Crucibles.TopUnder(x - r, x + r, z - r, z + r, y);   // (and molds and crucibles set down - Crucibles, 2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
        }

        bool SolidBelow(BlockWorld world)
        {
            Vector3 p = transform.position;
            int y = Mathf.FloorToInt(p.y - 0.01f);
            for (int i = 0; i < BoxCount; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                int x0 = Mathf.FloorToInt(p.x + dx - r + Eps), x1 = Mathf.FloorToInt(p.x + dx + r - Eps);
                int z0 = Mathf.FloorToInt(p.z + dz - r + Eps), z1 = Mathf.FloorToInt(p.z + dz + r - Eps);
                for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c)) { float h = world.TopIn(c, p.x + dx - r, p.x + dx + r, p.z + dz - r, p.z + dz + r); if (h > 0f && y + h >= p.y - 0.05f) return true; }   // (its top right under your feet - a slab's is half way up its cell, a stair's step's too)
                }
                if (BlockMover.TopUnder(p.x + dx - r, p.x + dx + r, p.z + dz - r, p.z + dz + r, p.y)) return true;   // (standing on a gliding block - BlockMover)
                if (Crucibles.TopUnder(p.x + dx - r, p.x + dx + r, p.z + dz - r, p.z + dz + r, p.y)) return true;   // (and molds and crucibles set down - Crucibles, 2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
            }
            return false;
        }

        /// <summary>Would a block in this cell intersect the player's body (all of it, lying down)? Touching is fine.</summary>
        public bool Overlaps(Vector3Int c)
        {
            Vector3 p = transform.position;
            if (!(c.y + 1 > p.y + Eps && c.y < p.y + BodyHeight - Eps)) return false;
            for (int i = 0; i < BoxCount; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                if (c.x + 1 > p.x + dx - r + Eps && c.x < p.x + dx + r - Eps &&
                    c.z + 1 > p.z + dz - r + Eps && c.z < p.z + dz + r - Eps) return true;
            }
            return false;
        }

        [Header("Swimming")]
        [Tooltip("Walking speed in water, as a fraction of normal.")]
        [Range(0.1f, 1f)] public float swimSpeedFactor = 0.55f;
        [Tooltip("How fast holding jump swims you up (blocks per second).")]
        public float swimUpSpeed = 3.2f;
        [Tooltip("How fast you slowly sink when not swimming up.")]
        public float sinkSpeed = 1.6f;
        [Tooltip("How deep the water has to be to swim in (blocks of it in your own column, from its bottom up). Shallower, you wade.")]
        [Min(1)] public int swimDepth = 2;
        [Tooltip("Walking speed wading in water too shallow to swim in, as a fraction of normal.")]
        [Range(0.1f, 1f)] public float wadeSpeed = 0.6f;   // (2026-10-31 01:08, user: "walking in one block of water slow u down": 0.6 - it was wadeSpeedFactor 0.8, renamed so the scene's saved 0.8 doesn't stay)
        [Tooltip("Swimming, the water's surface is held at this share of your height - about your chest, your shoulders out of it.")]
        [Range(0.3f, 1f)] public float swimChest = 0.67f;   // (2026-11-01 21:02, user: "lets allow the shoilulders to go above the water": the surface held at your chest, 0.67 of your height, the shoulders out of it - it was swimShoulder 0.8; renamed so the scene's saved 0.8 doesn't stick)

        // The top of the water you're in (world y): in your own column, the water found from your feet up to most of your height, followed up
        // to its last block - the top of that block. NaN: none there.
        float WaterSurface(BlockWorld world)
        {
            Vector3 p = transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            bool Water(int y) { ushort id = world.GetBlockId(new Vector3Int(x, y, z)); return world.IsLiquidId(id) && !world.GlowsId(id); }
            int y0 = Mathf.FloorToInt(p.y + 0.05f), y1 = Mathf.FloorToInt(p.y + BodyHeight * 0.6f), at = y0 - 1;
            for (int y = y0; y <= y1; y++) if (Water(y)) { at = y; break; }
            if (at < y0) return float.NaN;
            int top = at;
            for (int k = 0; k < 64 && Water(top + 1); k++) top++;
            return top + 1f;
        }

        // How deep the water you're in is (blocks): in your own column (the block your feet's middle is over), the water found from your
        // feet up to most of your height, followed down to its bottom and up to its top - counted only as far as cap. 0: none there.
        int WaterDepth(BlockWorld world, int cap)
        {
            Vector3 p = transform.position;
            int x = Mathf.FloorToInt(p.x), z = Mathf.FloorToInt(p.z);
            bool Water(int y) { ushort id = world.GetBlockId(new Vector3Int(x, y, z)); return world.IsLiquidId(id) && !world.GlowsId(id); }
            int y0 = Mathf.FloorToInt(p.y + 0.05f), y1 = Mathf.FloorToInt(p.y + BodyHeight * 0.6f), at = y0 - 1;
            for (int y = y0; y <= y1; y++) if (Water(y)) { at = y; break; }
            if (at < y0) return 0;
            int bottom = at, top = at;
            while (top - bottom + 1 < cap && Water(bottom - 1)) bottom--;
            while (top - bottom + 1 < cap && Water(top + 1)) top++;
            return top - bottom + 1;
        }

        // Any part of the body in water (a liquid that doesn't glow)?
        bool InWater(BlockWorld world)
        {
            Vector3 p = transform.position;
            for (int x = Mathf.FloorToInt(p.x - radius); x <= Mathf.FloorToInt(p.x + radius); x++)
            for (int z = Mathf.FloorToInt(p.z - radius); z <= Mathf.FloorToInt(p.z + radius); z++)
            for (int y = Mathf.FloorToInt(p.y + 0.05f); y <= Mathf.FloorToInt(p.y + BodyHeight * 0.6f); y++)
            {
                ushort id = world.GetBlockId(new Vector3Int(x, y, z));
                if (world.IsLiquidId(id) && !world.GlowsId(id)) return true;
            }
            return false;
        }

        // (any part of the body: lying down, your legs too)
        bool TouchingLava(BlockWorld world)
        {
            Vector3 p = transform.position;
            for (int i = 0; i < BoxCount; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                for (int x = Mathf.FloorToInt(p.x + dx - r); x <= Mathf.FloorToInt(p.x + dx + r); x++)
                for (int z = Mathf.FloorToInt(p.z + dz - r); z <= Mathf.FloorToInt(p.z + dz + r); z++)
                for (int y = Mathf.FloorToInt(p.y + 0.05f); y <= Mathf.FloorToInt(p.y + BodyHeight - 0.05f); y++)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsLiquid(c) && world.GlowsId(world.GetBlockId(c))) return true;
                }
            }
            return false;
        }


        // Is any of the body in a web? (its column from the feet to the top of the head)
        bool InWebBlock(BlockWorld world)
        {
            Vector3 p = transform.position;
            float r = radius * 0.9f;
            for (int x = Mathf.FloorToInt(p.x - r); x <= Mathf.FloorToInt(p.x + r); x++)
            for (int z = Mathf.FloorToInt(p.z - r); z <= Mathf.FloorToInt(p.z + r); z++)
            for (int y = Mathf.FloorToInt(p.y + 0.05f); y <= Mathf.FloorToInt(p.y + BodyHeight * 0.95f); y++)
            {
                var t = world.GetBlockType(new Vector3Int(x, y, z));
                if (t != null && t.web) return true;
            }
            return false;
        }

        // How fast the climbable block you're in can be climbed (blocks a second; 0: you're not on one).
        // Any of the body's column from the feet up to most of its height counts.
        float ClimbableRate(BlockWorld world)
        {
            Vector3 p = transform.position;
            float r = radius * 0.9f, best = 0f;
            for (int x = Mathf.FloorToInt(p.x - r); x <= Mathf.FloorToInt(p.x + r); x++)
            for (int z = Mathf.FloorToInt(p.z - r); z <= Mathf.FloorToInt(p.z + r); z++)
            for (int y = Mathf.FloorToInt(p.y + 0.05f); y <= Mathf.FloorToInt(p.y + BodyHeight * 0.8f); y++)
            {
                var t = world.GetBlockType(new Vector3Int(x, y, z));
                if (t != null && t.climbable) best = Mathf.Max(best, Mathf.Max(0.5f, t.climbSpeed));
            }
            return best;
        }

        // Catching a ledge: the wall you walked into (the way you face, along the axis that stopped you)
        // has a top you can reach - from the ground only by jumping at one taller than a jump clears,
        // in the air not while a jump is still carrying you up past it - with room to stand above it.
        bool TryMantle(BlockWorld world, bool hitX, bool hitZ, bool climbing)
        {
            Vector3 f = transform.forward; f.y = 0f;
            int axis = hitX && (!hitZ || Mathf.Abs(f.x) >= Mathf.Abs(f.z)) ? 0 : 2;
            if (Mathf.Abs(f[axis]) < 0.5f) return false;   // (only a wall you face)
            int sgn = f[axis] > 0f ? 1 : -1;
            Vector3 p = transform.position;
            int other = axis == 0 ? 2 : 0;
            int wallC = Mathf.FloorToInt(p[axis] + sgn * (radius + 0.05f));
            int otherC = Mathf.FloorToInt(p[other]);
            // the ledge: up the column in front from your feet to the first gap
            int y = Mathf.FloorToInt(p.y + 0.05f);
            bool any = false, gap = false; float top = 0f;
            for (int k = 0; k < 4; k++, y++)
            {
                var c = axis == 0 ? new Vector3Int(wallC, y, otherC) : new Vector3Int(otherC, y, wallC);
                if (world.IsGround(c)) { any = true; top = y + world.HeightOf(c); }   // (a stalactite or stalagmite is no ledge - 2026-11-12)
                else if (any) { gap = true; break; }
            }
            if (!any || !gap) return false;
            float rise = top - p.y;
            if (rise <= stepHeight + 0.05f) return false;
            if (Grounded && !climbing)
            {
                if (rise <= 1.3f || rise > mantleJumpReach || !GameKeys.Held(GameKeys.Action.Jump)) return false;   // (a jump clears one block by itself)
            }
            else
            {
                if (rise > mantleReach + (climbing ? 0f : AirReachBonus)) return false;
                if (!climbing && (verticalVelocity > 3f || verticalVelocity < -CatchFallSpeed)) return false;   // (still rising past it; or falling too fast to catch it)
            }
            // room: up the wall, and on top of the ledge
            float h = BodyHeight;
            var lift = new Vector3(p.x, top + Eps, p.z);
            var dest = lift;
            dest[axis] = sgn > 0 ? wallC + radius + 0.02f : wallC + 1f - radius - 0.02f;
            // a high ledge caught from the air, jumped at from the ground, or reached climbing: you hang from it first
            float wallFace = sgn > 0 ? wallC : wallC + 1;
            WallYaw = axis == 0 ? (sgn > 0 ? 90f : 270f) : (sgn > 0 ? 0f : 180f);
            // (climbing a ladder up to a ledge too: you take hold of the top and hang a moment before pulling up)
            if (rise > 1.25f && Time.time > letGoAt + 0.4f)
            {
                var hangAt = p; hangAt[axis] = wallFace - sgn * (radius + 0.02f); hangAt.y = top - HangDrop;
                if (FitsAt(world, hangAt, height))
                {
                    StartHang(top, axis, sgn, wallFace);
                    if (Grounded && !climbing) { windupT = 0f; JumpWindup = 0f; }   // (from the ground: get ready to jump first)
                    return true;
                }
                // (no room to hang below it - a ledge only a little over head height from the ground: straight up)
            }
            if (!FitsAt(world, lift, h) || !FitsAt(world, dest, h) || !FitsAt(world, new Vector3(p.x, (p.y + top) * 0.5f, p.z), h)) return false;
            Mantling = true; Climbing = false; mantleReverse = false; ClimbingOver = false;
            MantleProgress = 0f; MantleRise = rise; MantleLedgeY = top;
            mantleFrom = p; mantleUp = lift; mantleTo = dest;
            mantleDur = mantleTime + 0.25f * rise;
            horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
            StopLeaning();
            return true;
        }

        // The pull-up: straight up the face of the wall to the ledge's top (eased), then over onto it.
        void UpdateMantle()
        {
            MantleProgress = Mathf.MoveTowards(MantleProgress, 1f, Time.deltaTime / Mathf.Max(0.1f, mantleDur));
            if (ClimbingOver) { UpdateClimbOver(); return; }
            float t = MantlePose;
            // in steps, as PlayerModel.Mantle poses it: the pull (till 0.3, up till the edge is at the waist),
            // the press up over it (till 0.5, the feet up to the top), forward onto it on the knees (till 0.8),
            // then standing up there
            float pulled = Mathf.Max(mantleFrom.y, mantleUp.y - 0.8f);
            Vector3 at;
            if (t < 0.3f) { at = mantleFrom; at.y = Mathf.Lerp(mantleFrom.y, pulled, Mathf.SmoothStep(0f, 1f, t / 0.3f)); }
            else if (t < 0.5f) { at = mantleFrom; at.y = Mathf.Lerp(pulled, mantleUp.y, Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.2f)); }
            else at = Vector3.Lerp(mantleUp, mantleTo, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.3f));
            transform.position = at;
            if (MantleProgress >= 1f)
            {
                Mantling = false; verticalVelocity = 0f; horizontalVelocity = Vector3.zero;
                if (mantleReverse) { Hanging = true; hangTime = 0f; Grounded = false; }   // (lowered over the edge: now hanging)
                else Grounded = true;
            }
            EaseEye();
        }

        // Climbing up out of a hang: the camera follows the body's eyes (ClimbOver.Eye) - your feet (this
        // transform) under them, out in front of the wall while you're below its top, on the top once you're
        // over it, the eye height whatever's left - eased in from the hang over the first moment. At the end
        // you're lying prone on the top, facing on, and stay so (lie-down toggled on) till you get up.
        void UpdateClimbOver()
        {
            float t = MantleProgress;
            ClimbOver.Eye(t, out float along, out float up);
            along = Mathf.Min(along, climbEndAlong);   // (no further in than you fit - a ledge a block deep)
            int sgn = hangSgn;
            Vector3 edge = MantleEdge;
            Vector3 eye = edge; eye[hangAxis] += sgn * along; eye.y += up;
            Vector3 at = eye;
            if (along <= 0f) at.y = eye.y - Mathf.Clamp(up, proneEyeHeight, eyeHeight);   // (out in front of the wall: anywhere)
            else at.y = Mathf.Max(edge.y + Eps, eye.y - eyeHeight);                        // (over the top: on it)
            float w = Mathf.SmoothStep(0f, 1f, t / 0.08f);
            Vector3 eye0 = mantleFrom + Vector3.up * climbEye0;
            Vector3 eyeNow = Vector3.Lerp(eye0, eye, w);
            at = Vector3.Lerp(mantleFrom, at, w);
            transform.position = at;
            currentEye = eyeNow.y - at.y;
            if (head != null) head.localPosition = new Vector3(0f, currentEye, 0f);
            if (MantleProgress >= 1f)
            {
                // flat on the top: and you stay lying there (facing on) - get up as from lying down anywhere
                // (user, 23:18: "lets just have him stay lying prone")
                Mantling = false; ClimbingOver = false; verticalVelocity = 0f; horizontalVelocity = Vector3.zero;
                Grounded = true;
                ProneYaw = WallYaw; CurrentStance = Stance.Prone;
                proneToggled = true; crouchToggled = false; passingThrough = false;
            }
        }

        void EaseEye()
        {
            if (currentEye < 0f) currentEye = TargetEye;
            currentEye = Mathf.MoveTowards(currentEye, TargetEye, stanceChangeSpeed * Time.deltaTime);
            if (head != null) head.localPosition = new Vector3(0f, currentEye, 0f);
        }

        // Takes hold of a ledge (its top at y, the wall's face at `face` along `axis`, `sgn` the way to it).
        void SetHang(float top, int axis, int sgn, float face)
        {
            hangTop = top; hangAxis = axis; hangSgn = sgn;
            hangCoord = face - sgn * (radius + 0.02f);
            hangTime = 0f;
            MantleLedgeY = top;
            WallYaw = axis == 0 ? (sgn > 0 ? 90f : 270f) : (sgn > 0 ? 0f : 180f);
            horizontalVelocity = Vector3.zero; verticalVelocity = 0f;
            Climbing = false; Grounded = false; HangPeek = 0f; peekArmed = false; shuffleWorld = 0f;
            proneToggled = false; crouchToggled = false; passingThrough = false;
            CurrentStance = Stance.Standing;   // (hanging at full length)
            StopLeaning();
        }

        void StartHang(float top, int axis, int sgn, float face)
        {
            SetHang(top, axis, sgn, face);
            Hanging = true;
        }

        // Hanging: settled in under the ledge; forward (held a moment) or jump pulls up, back or crouch
        // lets go, left / right shuffle along the ledge while it goes on.
        void UpdateHang(BlockWorld world)
        {
            float dt = Time.deltaTime;
            if (windupT >= 0f)
            {
                // still on the ground, getting ready to jump up to it: nothing moves you yet
                windupT += dt;
                JumpWindup = Mathf.Clamp01(windupT / JumpWindupTime);
                if (windupT < JumpWindupTime) return;
                windupT = -1f; JumpWindup = 0f;   // (and up)
                riseT = 0f; riseFrom = transform.position;
            }
            hangTime += dt;
            int other = hangAxis == 0 ? 2 : 0;
            int wallC = hangSgn > 0 ? Mathf.FloorToInt(hangCoord + radius + 0.05f) : Mathf.FloorToInt(hangCoord - radius - 0.05f);
            int ly = Mathf.FloorToInt(hangTop - 0.05f);
            Vector3Int Cell(int oc, int y) => hangAxis == 0 ? new Vector3Int(wallC, y, oc) : new Vector3Int(oc, y, wallC);
            Vector3 p = transform.position;
            // the ledge gone (dug away): you drop
            if (!world.IsGround(Cell(Mathf.FloorToInt(p[other]), ly))) { Hanging = false; return; }
            var at = p; at[hangAxis] = hangCoord; at.y = hangTop - HangDrop;
            if (riseT >= 0f)
            {
                // jumping up to it from the ground: up into the hang over JumpRiseTime, eased (not a dash at
                // 4 blocks/s: evened out with the wind-up, 23:40)
                riseT += dt;
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(riseT / JumpRiseTime));
                var to = at; to[other] = p[other];
                var from = riseFrom; from[other] = p[other];
                transform.position = Vector3.Lerp(from, to, u);
                if (riseT >= JumpRiseTime) riseT = -1f;
            }
            else transform.position = Vector3.MoveTowards(p, at, 4f * dt);   // (settling in under it)
            float face = hangCoord + hangSgn * (radius + 0.02f);
            { var edge = transform.position; edge[hangAxis] = face; edge.y = hangTop; MantleEdge = edge; }
            // pulled up to look over the edge while W is held (not while still settling in), back down when it's let go
            // (only once W has been let go since taking hold - you're holding it as you jump or fall at the wall)
            if (!GameKeys.Held(GameKeys.Action.Forward)) peekArmed = true;
            bool peekKey = peekArmed && riseT < 0f && CursorLocked && !Inventory.Busy && GameKeys.Held(GameKeys.Action.Forward) && hangTime > 0.2f;
            HangPeek = Mathf.MoveTowards(HangPeek, peekKey ? 1f : 0f, dt / HangPeekTime);
            EaseEye();
            if (HangPeek > 0f)
            {
                // (the eyes where the pulled-up body has them, blended in from the hanging eye height)
                ClimbOver.Eye(HangPeekPose, out _, out float up);
                float peekEye = MantleEdge.y + up - transform.position.y;
                currentEye = Mathf.Lerp(currentEye, peekEye, Mathf.SmoothStep(0f, 1f, HangPeek / 0.2f));
                if (head != null) head.localPosition = new Vector3(0f, currentEye, 0f);
            }
            if (!CursorLocked || Inventory.Busy) return;
            if (GameKeys.Held(GameKeys.Action.Back) || GameKeys.Pressed(GameKeys.Action.Crouch))
            {
                Hanging = false; letGoAt = Time.time; HangPeek = 0f; riseT = -1f;   // let go: you drop, pushed a little off the wall
                var away = Vector3.zero; away[hangAxis] = -hangSgn * 1f;
                horizontalVelocity = away; verticalVelocity = 0f;
                return;
            }
            // jump climbs up (W now pulls you up to look over the edge; until 23:25 holding it climbed)
            if (GameKeys.Pressed(GameKeys.Action.Jump))
            {
                var lift = transform.position; lift.y = hangTop + Eps;
                // (room on top to lie where the climb leaves you and to stand up there)
                ClimbOver.Eye(1f, out float endAlong, out _);
                // (a ledge only a block deep with the wall going on up behind it - 2026-11-23 20:19, user: "i should be able to climb this but cant": the
                //  climb's end, 0.83 in from the edge, put you a little into the wall behind, so it said no room; now you end as far in as you fit,
                //  standing room over you and lying room behind - climbEndAlong, the eyes held to it as you come over)
                float endAt = -1f;
                for (float a = endAlong; a >= radius + 0.02f - 0.001f; a -= 0.02f)
                {
                    var d = lift; d[hangAxis] = face + hangSgn * a;
                    if (FitsShape(world, d, height, 1, 0f) && FitsShape(world, d, proneHeight, ProneBoxes, WallYaw)) { endAt = a; break; }
                }
                var dest = lift; dest[hangAxis] = face + hangSgn * Mathf.Max(endAt, 0f);
                var mid = lift; mid[hangAxis] = face + hangSgn * radius;
                if (endAt > 0f && FitsAt(world, lift, crouchHeight) && FitsShape(world, mid, crouchHeight, 1, 0f))
                {
                    climbEndAlong = endAt;
                    Hanging = false; Mantling = true; mantleReverse = false; ClimbingOver = true;
                    MantleProgress = HangPeekPose; HangPeek = 0f;   // (already pulled up to look over: on from there)
                    MantleRise = HangDrop; MantleLedgeY = hangTop;
                    mantleFrom = transform.position; mantleUp = lift; mantleTo = dest;
                    climbEye0 = currentEye < 0f ? TargetEye : currentEye;
                    mantleDur = ClimbOver.Time;   // (slow and laboured: pull, press, over onto the top and forward)
                    return;
                }
                var inv = Inventory.Instance;
                if (inv != null) inv.Note("no room to climb up");
            }
            // shuffling along: only while the ledge goes on (and nothing's in the way)
            int side = (GameKeys.Held(GameKeys.Action.Right) ? 1 : 0) - (GameKeys.Held(GameKeys.Action.Left) ? 1 : 0);
            Vector3 axisO = other == 0 ? Vector3.right : Vector3.forward;
            // (HangShimmy counts along the body's own right - the body faces the wall whatever the camera does)
            Vector3 bodyRight = Quaternion.Euler(0f, WallYaw, 0f) * Vector3.right;
            bool Shuffle(float s, float dist)
            {
                var next = transform.position; next[other] += s * dist;
                int lead = Mathf.FloorToInt(next[other] + s * radius);
                bool ledgeOn = world.IsGround(Cell(lead, ly)) && !world.IsGround(Cell(lead, ly + 1));   // (a stalactite over the ledge doesn't end it: FitsAt says if you fit - 2026-11-12)
                if (!ledgeOn || !FitsAt(world, next, height)) return false;
                transform.position = next;
                HangShimmy += Mathf.Sign(Vector3.Dot(axisO * s, bodyRight)) * dist;
                return true;
            }
            if (side != 0 && HangPeek <= 0f)   // (not while pulled up looking over)
            {
                float s = Mathf.Sign(Vector3.Dot(transform.right * side, axisO));
                if (s == 0f) return;
                if (Shuffle(s, hangShimmySpeed * dt)) shuffleWorld = s; else shuffleWorld = 0f;
            }
            else if (shuffleWorld != 0f)
            {
                // let go part way through moving a hand on: that move is finished first
                float dB = Mathf.Sign(Vector3.Dot(axisO * shuffleWorld, bodyRight));
                float atS = HangShimmy / HangShuffleStep, toS = (dB > 0f ? Mathf.Ceil(atS - 0.002f) : Mathf.Floor(atS + 0.002f)) * HangShuffleStep;
                float rem = Mathf.Abs(toS - HangShimmy);
                if (rem < 1e-4f || !Shuffle(shuffleWorld, Mathf.Min(rem, hangShimmySpeed * dt))) shuffleWorld = 0f;
            }
        }

        // Getting up off your back: carried toward where your feet were as you sit up and rock forward onto them
        // (roughly where the body's eyes go - the model slides the rest), over getUpTime
        void UpdateBackUp()
        {
            if (BackUp01 < 0f) return;
            BackUp01 = Mathf.MoveTowards(BackUp01, 1f, Time.deltaTime / getUpTime);
            float p = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((BackUp01 - 0.1f) / 0.5f));
            var at = Vector3.Lerp(backUpFrom, backUpTo, p); at.y = transform.position.y;
            transform.position = at;
            if (BackUp01 >= 1f) BackUp01 = -1f;
        }

        // Falling or jumping at a wall with W held: is there a top just ahead you could catch? (The same
        // reach as catching it - TryMantle - looked for a little way out, so the arms are up before you get there.)
        // Catching a ledge from a fall or a jump was hard (2026-10-23): you had to be falling no faster than 6 blocks/s
        // - about two thirds of a block's drop - and actually bump the wall that frame. Now up to CatchFallSpeed (a
        // fall of about 4½ blocks), with the hands' reach (AirReachBonus over mantleReach), and close enough counts:
        // within CatchGap of the wall, W held, you take hold (UpdateLedgeReach).
        const float CatchFallSpeed = 16f, AirReachBonus = 0.25f, CatchGap = 0.15f;
        void UpdateLedgeReach(BlockWorld world)
        {
            bool want = false;
            if (!Grounded && !Climbing && !Flying && !Swimming && !Hanging && !Mantling && CursorLocked && !Inventory.Busy
                && GameKeys.Held(GameKeys.Action.Forward) && verticalVelocity > -CatchFallSpeed)
            {
                Vector3 f = transform.forward; f.y = 0f;
                int axis = Mathf.Abs(f.x) >= Mathf.Abs(f.z) ? 0 : 2;
                if (Mathf.Abs(f[axis]) >= 0.5f)
                {
                    int sgn = f[axis] > 0f ? 1 : -1, other = axis == 0 ? 2 : 0;
                    Vector3 p = transform.position;
                    int wallC = Mathf.FloorToInt(p[axis] + sgn * (radius + 0.6f)), oc = Mathf.FloorToInt(p[other]);
                    int y = Mathf.FloorToInt(p.y + 0.05f) - 1;
                    bool any = false; float top = 0f;
                    for (int k = 0; k < 5; k++, y++)
                    {
                        var c = axis == 0 ? new Vector3Int(wallC, y, oc) : new Vector3Int(oc, y, wallC);
                        if (world.IsGround(c)) { any = true; top = y + world.HeightOf(c); }   // (a stalactite or stalagmite is no ledge - 2026-11-12)
                        else if (any)
                        {
                            float rise = top - p.y;
                            want = rise > 1.0f && rise <= mantleReach + AirReachBonus + 0.4f;
                            break;
                        }
                    }
                    // close enough to the wall right ahead (it's solid at your body's height, within CatchGap of you)
                    // to take hold of its top, if it's in reach (TryMantle decides)
                    int nearC = Mathf.FloorToInt(p[axis] + sgn * (radius + CatchGap));
                    var bodyC = axis == 0 ? new Vector3Int(nearC, Mathf.FloorToInt(p.y + 0.8f), oc) : new Vector3Int(oc, Mathf.FloorToInt(p.y + 0.8f), nearC);
                    if (world.IsGround(bodyC) && Mathf.FloorToInt(p[axis] + sgn * radius) != nearC && TryMantle(world, axis == 0, axis == 2, false)) { LedgeReach = 0f; return; }
                }
            }
            LedgeReach = Mathf.MoveTowards(LedgeReach, want ? 1f : 0f, 6f * Time.deltaTime);
        }

        public void Respawn()
        {
            Flying = false;
            Mantling = false; ClimbingOver = false; Climbing = false; Hanging = false; windupT = -1f; riseT = -1f; JumpWindup = 0f; HangPeek = 0f; BackUp01 = -1f;
            proneToggled = false;   // (you wake on your feet: the body lying the old way may not fit here)
            crouchToggled = false;
            StopLeaning();
            transform.position = spawnPoint;
            horizontalVelocity = Vector3.zero;
            verticalVelocity = 0f;
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            float h = Application.isPlaying ? BodyHeight : height;
            int n = Application.isPlaying ? BoxCount : 1;
            for (int i = 0; i < n; i++)
            {
                BoxAt(i, ProneYaw, out float dx, out float dz, out float r);
                Gizmos.DrawWireCube(transform.position + new Vector3(dx, h * 0.5f, dz), new Vector3(r * 2f, h, r * 2f));
            }
        }
#endif
    }
}
