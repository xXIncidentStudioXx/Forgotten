using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Forgotten.Player
{
    /// <summary>
    /// Climbing up out of a hang (redone 2026-10-22 23:10, at the user's request - "pull, press, roll over"):
    /// the pull (till 0.25: hauled up till the chest is at the edge, toes scrabbling at the wall), the press
    /// (till 0.45: up on straight arms, the hips at the edge, leaning in over it), tipping over (till 0.62: the
    /// body falls forward onto the top across the hips, the legs still hanging down the wall, the hands
    /// stepping forward onto the top), the crawl (till 0.85: dragged forward on the arms, the legs coming up
    /// over the edge behind as the hips go past it) and settling flat on the stomach (till 1). Then the
    /// controller leaves you lying prone there (get up as from lying down anywhere).
    /// Shared by PlayerController (where the camera goes) and PlayerModel (the pose). The preview page's
    /// CLIMB_KEYS / climbInto are the same: keep them so.
    /// </summary>
    public static class ClimbOver
    {
        public const float Time = 2.6f;   // (how long, before getting up)
        // t, the hips from the edge (model units: along the top / up), body tilt, spine, chest, neck, head
        static readonly float[,] Keys =
        {
            { 0f,    -0.24f, -0.90f, -0.1f,        0.02f, 0f,     0f,    -0.3f },
            { 0.25f, -0.26f, -0.55f,  0f,          0.06f, 0.03f,  0f,    -0.1f },
            { 0.45f, -0.10f,  0.08f,  0.35f,       0.12f, 0.06f, -0.1f,   0.1f },
            { 0.62f, -0.09f,  0.11f,  1.40f,      -0.1f, -0.05f, -0.5f,  -0.4f },
            { 0.85f,  0.25f,  0.12f,  Mathf.PI/2f,-0.2f, -0.15f, -0.6f,  -0.5f },
            { 1f,     0.25f,  0.12f,  Mathf.PI/2f,-0.25f,-0.2f,  -0.6f,  -0.5f },
        };
        public static void Pose(float t, out float hipAlong, out float hipUp, out float tilt, out float spine, out float chest, out float neck, out float head)
        {
            int n = Keys.GetLength(0), i = 0;
            while (i < n - 2 && t > Keys[i + 1, 0]) i++;
            float w = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Keys[i, 0]) / (Keys[i + 1, 0] - Keys[i, 0])));
            float L(int c) => Mathf.Lerp(Keys[i, c], Keys[i + 1, c], w);
            hipAlong = L(1); hipUp = L(2); tilt = L(3); spine = L(4); chest = L(5); neck = L(6); head = L(7);
        }
        // where the eyes are at t, from the edge (blocks: along the top / up) - for the camera
        public static void Eye(float t, out float along, out float up)
        {
            Pose(t, out float ha, out float hu, out float th, out _, out _, out _, out _);
            along = (ha + 0.75f * Mathf.Sin(th)) * PlayerModel.Scale;
            up = (hu + 0.75f * Mathf.Cos(th)) * PlayerModel.Scale;
        }
        // the hands' place along the top from the edge (model units): on the edge, a step forward as he
        // tips over, another as he drags himself up
        static readonly float[,] Hands = { { 0f, 0.02f }, { 0.2f, 0.05f }, { 0.45f, 0.05f }, { 0.6f, 0.6f }, { 0.66f, 0.6f }, { 0.8f, 1.05f }, { 0.85f, 1.05f } };   // (the second step slower since 23:22: the elbows were whipping forward)
        public static void Hand(float t, float lag, out float along, out float lift)
        {
            int n = Hands.GetLength(0), j = 0;
            while (j < n - 2 && t > Hands[j + 1, 0]) j++;
            float a0 = Hands[j, 1], a1 = Hands[j + 1, 1];
            bool moving = a1 != a0;
            float span = Hands[j + 1, 0] - Hands[j, 0] - (moving ? 0.04f : 0f);
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - Hands[j, 0] - (moving ? lag : 0f)) / span));
            along = Mathf.Lerp(a0, a1, u);
            lift = Mathf.Min(0.1f, 0.25f * Mathf.Abs(a1 - a0)) * Mathf.Sin(Mathf.PI * u);   // (lifted on the way, more for a longer step)
        }
    }

    /// <summary>
    /// The player's body: a plain grey humanoid made of boxes on pivots (like the rat), hung off
    /// the player's feet and animated from how the player is actually moving - walking in any
    /// direction, crouching, lying prone and crawling, flying, swimming, jumping. Built and
    /// animated in code; the numbers come from the "Forgotten Player Model" preview page.
    ///
    /// All the sizes and angles below are in the model's own units (it was designed 1.81 tall);
    /// it's drawn Scale times that so it stands the player's 1.5 blocks. Each foot planted on
    /// the ground is carried back at exactly the speed you move, so feet and hands never slide.
    ///
    /// Shown only in third person (ThirdPersonView, F5). It casts no shadows: the torch you carry
    /// is a shadowed light just below your eyes, inside the body, and would be blocked by it.
    /// </summary>
    public class PlayerModel : MonoBehaviour
    {
        public const float Scale = 1.5f / 1.81f;

        // ------------------------------------------------------------------ joints
        class Arm
        {
            public Transform shoulder, elbow, wrist, thumbBase, thumb2;
            public readonly Transform[][] fingers = new Transform[4][];
            public float side;                        // +1 the "right" arm (at -x), -1 the other
            public readonly List<Renderer> subtree = new List<Renderer>();   // forearm and hand
            public Renderer forearm, upper;
            public Vector3 shoulderBase;            // the shoulder joint where it was built (it can drop from there: DropShoulders)
            public float drop;                      // how far it's dropped right now
            public float restSx; public bool resting;   // lying still: the shoulder's angle, eased toward resting the forearm
            public Vector3 q = new Vector3(-1.3f, -1.2f, 0f);   // crawl solve: shoulder x, elbow, shoulder z
            // a torch held in this hand (the hotbar's for the right hand, the left-hand slot's for the left)
            public ItemKind heldKind = ItemKind.Empty;
            public BlockType heldBlock;   // (a block carried in this hand: which - HoldIn)
            public bool heldFull;         // (a crude box with things in it: carried in both arms - 2026-11-09)
            public int heldHandle;        // (a flint tool in this hand: its handle's wood - Durability.Handle, 2026-10-27)
            public float fist;            // (0 .. 1: the hand clenched - punching)
            public Transform held;                  // the torch model, in the grip
            public readonly List<Renderer> heldParts = new List<Renderer>();
            public float grip;                      // 0 the hand as the pose has it .. 1 closed round the torch
            public float stickHold;                 // 0 .. 1: the grip (fingers and thumb) round a small or medium stick instead of a torch's (2026-10-26)
            public float pinch;                     // 0 .. 1: a flat slice pinched - the fingers nearly straight, the thumb across it (a cut of meat, 2026-10-31)
            public float ropeArm;                   // 0 .. 1: palm up under the long rope, the fingers curled half way up to it (2026-11-23 22:50)
            public float slide, slideTgt;           // the shoulder rolled forward (and a little in) reaching across - model units, eased (2026-10-24)
            public Vector3 meatFix;                // a held cut of meat slid clear of the hand (MeatFix - 2026-11-25 22:16)
            public float gripLie; public int gripLieF = -1;
            public float rockBack = 0.14f;   // (where a rock in the arm's back was set against his chest - RockArmAt: 2026-11-29 19:25)   // (the fist's hold eased between standing and lying on his front - 2026-11-27 00:08)
            public float restE0, restEW = 1f;       // (the elbow eased onto the floor lying on his front - where it started, how far there: 2026-11-26 14:01)
            public float slideIn, slideInTgt;       // the shoulder slid straight in toward the chest, no forward (a key's 8th value) - model units, eased
        }
        class Leg
        {
            public Transform hip, knee, ankle;
            public Renderer thigh, shin, foot;
            public float side;
        }

        PlayerController pc;
        Transform root, body, pelvis, spine, chest, neck, head;
        Arm R, L;
        Arm[] arms = System.Array.Empty<Arm>();   // (R and L, kept - not a new array every frame, 2026-11-04)
        Leg RL, LL;
        Leg[] legs = System.Array.Empty<Leg>();   // (RL and LL, the same)
        Renderer hipsBox, waistBox, neckBox, headBox;
        readonly List<Renderer> all = new List<Renderer>();
        readonly List<Renderer> hiddenChestParts = new List<Renderer>();   // the little jewellery box hidden in his chest (HiddenChest) - hidden with the body
        Transform hiddenChestLid;
        readonly List<Renderer> crawlCheck = new List<Renderer>();   // all but forearms, hands and legs
        static Material mat;
        static Material ringMat;   // the rings on the fingers: dull, tarnished old iron-bronze
        MaterialPropertyBlock mpb;   // (only for what's held: those keep the world's own shared materials)
        // the body's own copies of its materials, its sky and hurt flash set on them (no property block: the SRP Batcher draws
        // the ~55 boxes together - 2026-10-26, see OwnMaterials)
        readonly OwnMaterials own = new OwnMaterials();
        float nextSky, lastSky = 1f;
        bool shown = true, headShown = true;
        float bodyYaw;            // which way the body faces (world degrees); the head turns the rest of the way to where you look
        /// <summary>Which way the body faces (world degrees). The head turns the rest of the way to where you look.</summary>
        public float BodyYaw => bodyYaw;
        float lookYaw;            // view minus body (degrees), taken up by the head and chest
        // standing still, each foot is pinned to the ground where it is (Anchor); turning on the spot
        // steps them round one at a time instead of swivelling them over the floor
        class Anchor { public bool set, stepping; public Vector3 pos, from; public float yaw, fromYaw, t; }
        readonly Anchor[] feet = { new Anchor(), new Anchor() };   // the side +1 leg, then the other
        float unpinnedAt = -10f;   // (just started walking: the legs ease into the stride rather than jump)
        float kneelUntil = -1f;   // getting up from lying, or down onto it: through hands and knees until then

        // ------------------------------------------------------------------ pose
        public enum P   // (public since 2026-10-24: the Dark Player reads the fall poses by these)
        {
            BodyY, BodyZ, BodyRx, PelvisH, PelvisX, PelvisY, PelvisZ, Spine, SpineZ, Chest, ChestY, Neck, HeadX, HeadY,
            RSx, RSy, RSz, RE, RWx, RWy, LSx, LSy, LSz, LE, LWx, LWy,
            RH, RHy, RHz, RK, RA, RAz, LH, LHy, LHz, LK, LA, LAz,
            Curl, Thumb, Count
        }
        readonly float[] tgt = new float[(int)P.Count], cur = new float[(int)P.Count];
        static readonly HashSet<int> LegKeys = new HashSet<int>
        {
            (int)P.BodyY, (int)P.PelvisH, (int)P.PelvisY, (int)P.PelvisZ,
            (int)P.RH, (int)P.RHy, (int)P.RHz, (int)P.RK, (int)P.RA, (int)P.RAz,
            (int)P.LH, (int)P.LHy, (int)P.LHz, (int)P.LK, (int)P.LA, (int)P.LAz,
        };

        enum Mode { Walk, Crouch, Lying, Air, Hover, Climb, Mantle, Hang }
        Mode mode = Mode.Walk;
        float modeTime;
        Vector3 lastPos, smoothVel;
        Vector2 lastDir = new Vector2(0f, 1f);
        float walkCycle, crawlPhase, moveAmt, crawlLift;
        bool wasRPlanted, wasLPlanted;
        /// <summary>How many times a foot has come down walking or crouching (counts up): Footsteps plays a step each time
        /// it changes, so the sound lands with the foot (2026-10-30, user: "walking sound dont sink up with walking").</summary>
        public int Footfalls { get; private set; }
        bool started;

        // leg: thigh 0.45, shin 0.42; the knee never goes straighter than 0.2 rad (no locking)
        const float Thigh = 0.45f, Shin = 0.42f, FootH = 0.08f;
        const float ShoulderX = 0.3f, HipX = 0.1f;   // how far out the shoulders and hips sit from the middle
        static readonly float LegReach = Mathf.Sqrt(Thigh * Thigh + Shin * Shin + 2f * Thigh * Shin * Mathf.Cos(0.2f));
        // crawling: each hand plants ahead of its shoulder and is pulled back past it
        const float CrawlReach = 0.18f, CrawlStroke = 0.18f, ArmReach = 0.47f;   // (the longest pull the arms reach: fewer, longer strokes)
        // relaxed fingers (index, middle, ring, little) and how the curl spreads over the 3 joints
        static readonly float[] Relaxed = { 0.18f, 0.22f, 0.26f, 0.3f };
        static readonly float[] JointBend = { 1.45f, 1.65f, 1.2f };

        // ================================================================== hit zones

        /// <summary>Which part of the body something hit.</summary>
        public enum HitZone { None, Head, Torso, LeftArm, RightArm, LeftLeg, RightLeg }

        /// <summary>Where a ray met the body.</summary>
        public struct BodyHit
        {
            public HitZone zone;
            public float distance;
            public Vector3 point;
        }

        // every part that counts as a zone (head and neck, chest/waist/hips, each arm with its hand, each
        // leg with its foot - fingers are too small to bother with), as the box's own transform: its
        // local space is the unit box (-0.5..0.5), so tests are done there, whatever the pose
        readonly List<Transform> zoneBoxes = new List<Transform>();
        readonly List<HitZone> zoneOf = new List<HitZone>();

        /// <summary>How much harder (or softer) a hit lands on each zone: a suggestion for whatever
        /// deals damage (a hit to the head counts for more, a limb for less).</summary>
        public static float DamageScale(HitZone zone) =>
            zone == HitZone.Head ? 1.5f : zone == HitZone.Torso ? 1f : zone == HitZone.None ? 0f : 0.75f;

        /// <summary>The zone boxes, for showing them (HitBoxView): each one's transform (its local space the unit box) and zone.</summary>
        public int ZoneBoxCount => zoneBoxes.Count;
        public Transform ZoneBox(int i, out HitZone zone) { zone = zoneOf[i]; return zoneBoxes[i]; }

        /// <summary>The weapon in the right hand's hit box (2026-10-24, user: "weapons only do damage if their red box collides with
        /// the model"): the unit box under this matrix - the stick's whole length (0.07 thick, as the preview's red box), or the
        /// blade from the crossguard to the point. False with no weapon in hand.</summary>
        public bool WeaponHitBox(out Matrix4x4 box)
        {
            box = Matrix4x4.identity;
            if (L == null || L.held == null || !LWeapon) return false;
            // a sharpened stick (2026-10-29): its own length and thickness in the hand, and its point, out along the wrist's forward axis
            if (SharpStick.IsLook(L.heldHandle) || L.heldKind == ItemKind.LargeBone)   // (and a bone club, 2026-10-29: its own bounds, no point)
            {
                var mf = L.held.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return false;
                var bb = mf.sharedMesh.bounds;
                float tip = L.heldKind == ItemKind.LargeBone ? 0f : Mathf.Max(bb.size.x, bb.size.y) * 2.4f;
                box = L.held.localToWorldMatrix * BoxM(bb.center + new Vector3(0f, 0f, tip * 0.5f), bb.size + new Vector3(0.04f, 0.04f, tip));
                return true;
            }
            box = L.held.localToWorldMatrix * (L.heldKind == ItemKind.Stick ? StickBox : L.heldKind == ItemKind.LargeStick ? LargeStickBox : (L.heldKind == ItemKind.FlintAxe || L.heldKind == ItemKind.ScrapPickaxe || L.heldKind == ItemKind.ScrapAxe || L.heldKind == ItemKind.ScrapSword || L.heldKind == ItemKind.StoneHammer || L.heldKind == ItemKind.WoodenTongs) ? AxeBox : L.heldKind == ItemKind.FlintKnife ? KnifeBox : (L.heldKind == ItemKind.Shovel || L.heldKind == ItemKind.ScrapShovel) ? ShovelBox : BladeBox);
            return true;
        }
        static readonly Matrix4x4 StickBox = BoxM(new Vector3(0f, 0.25f, 0f), new Vector3(0.07f, 0.78f, 0.07f));
        static readonly Matrix4x4 BladeBox = BoxM(new Vector3(0f, 0.38f, 0f), new Vector3(0.07f, 0.6f, 0.05f));
        // the flint axe (2026-10-26): from just above the fist to the top of the head, wide enough to take in the head's edge
        // the wooden shovel (2026-10-27): from the fist to the end of the blade, the blade's width
        static readonly Matrix4x4 ShovelBox = BoxM(new Vector3(0f, 0.24f, 0f), new Vector3(0.17f, 0.48f, 0.07f));
        static readonly Matrix4x4 AxeBox = BoxM(new Vector3(0.1f, 0.29f, 0f), new Vector3(0.28f, 0.5f, 0.07f));   // (on the holder's +x again: the tool hand's axe is no longer flipped, 2026-10-27 18:00)
        // the flint knife (2026-10-26): its blade, from the binding to the point (short - its reach)
        static readonly Matrix4x4 KnifeBox = BoxM(new Vector3(0.01f, 0.21f, 0f), new Vector3(0.1f, 0.27f, 0.05f));   // (back on +x: the tool hand's knife is no longer flipped, 2026-10-27 18:00)
        // the large stick (2026-10-25): 1.0 long and 0.05 thick, held a sixth of the way up as the medium one is
        static readonly Matrix4x4 LargeStickBox = BoxM(new Vector3(0f, 0.333f, 0f), new Vector3(0.09f, 1.03f, 0.09f));
        static Matrix4x4 BoxM(Vector3 c, Vector3 s)   // (placed and sized, not turned - plain arithmetic, safe in a static initialiser)
        {
            var m = Matrix4x4.zero;
            m.m00 = s.x; m.m11 = s.y; m.m22 = s.z; m.m33 = 1f;
            m.m03 = c.x; m.m13 = c.y; m.m23 = c.z;
            return m;
        }
        /// <summary>Does this box (an attacking weapon's, the unit box under the matrix) meet what your guard blocks with
        /// (2026-10-24, user: "block direction should matter - the weapons need to connect for it to work"): the weapon in hand's
        /// hit box; bare-handed, the guarding arm's own boxes (the character's right forearm and hand).</summary>
        public bool GuardTouches(Matrix4x4 attack)
        {
            if (WeaponHitBox(out var wb)) return BoxHit.Overlap(attack, wb);
            for (int i = 0; i < zoneBoxes.Count; i++)
                if (zoneOf[i] == HitZone.RightArm && zoneBoxes[i] != null && BoxHit.Overlap(attack, zoneBoxes[i].localToWorldMatrix)) return true;
            return false;
        }

        /// <summary>The body this player has (null if it hasn't one).</summary>
        public static PlayerModel Of(PlayerController player) => player != null ? player.GetComponent<PlayerModel>() : null;

        /// <summary>The first body part along the ray (within maxDistance), posed as the body is right
        /// now - crouched, lying, mid-stride. False if it misses.</summary>
        public bool Raycast(Ray ray, float maxDistance, out BodyHit hit)
        {
            hit = default;
            float best = maxDistance;
            for (int i = 0; i < zoneBoxes.Count; i++)
            {
                var t = zoneBoxes[i];
                if (t == null) continue;
                Vector3 o = t.InverseTransformPoint(ray.origin);
                Vector3 d = t.InverseTransformVector(ray.direction);   // (with the scale: distances stay the world's)
                float tMin = 0f, tMax = best;
                bool through = true;
                for (int a = 0; a < 3 && through; a++)
                {
                    if (Mathf.Abs(d[a]) < 1e-8f) { if (o[a] < -0.5f || o[a] > 0.5f) through = false; continue; }
                    float t1 = (-0.5f - o[a]) / d[a], t2 = (0.5f - o[a]) / d[a];
                    if (t1 > t2) { float sw = t1; t1 = t2; t2 = sw; }
                    tMin = Mathf.Max(tMin, t1);
                    tMax = Mathf.Min(tMax, t2);
                    if (tMin > tMax) through = false;
                }
                if (!through || tMin >= best) continue;
                best = tMin;
                hit.zone = zoneOf[i];
                hit.distance = tMin;
            }
            if (hit.zone == HitZone.None) return false;
            hit.point = ray.origin + ray.direction * hit.distance;   // (a Ray's direction is always unit length)
            return true;
        }

        void Awake()
        {
            pc = GetComponent<PlayerController>();
            Build();
            own.Take(all);
            own.Sky(lastSky);
            Rest(cur);
            lastPos = transform.position;
        }

        void OnDestroy() => own.Dispose();

        // ================================================================== building

        // how strongly the skin's normal map (bumps) shows on the body (1 = full)
        const float BumpStrength = 1f;   // (0.6 for a while to look duller; back to full, 2026-10-22)

        static void MakeShared()
        {
            if (mat == null)
            {
                // lit as the torches and rats are: the sky's light, dying away under cover; coloured by
                // the player's own skin (PlayerSkin: Skin/skin.png, which they can paint)
                var sh = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
                mat = new Material(sh) { name = "Player Model" };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Glow")) mat.SetFloat("_Glow", 0f);
                // dull, never shiny (2026-10-22): the Torch Wood shader is diffuse only already (no
                // highlights, no reflections); should it ever be missing and a URP Lit/Simple Lit stand
                // in, every shine and reflection is turned off on that too
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_SpecColor")) mat.SetColor("_SpecColor", Color.black);
                if (mat.HasProperty("_SpecularHighlights")) mat.SetFloat("_SpecularHighlights", 0f);
                if (mat.HasProperty("_EnvironmentReflections")) mat.SetFloat("_EnvironmentReflections", 0f);
                mat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                mat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                mat.DisableKeyword("_SPECULAR_COLOR");
                mat.DisableKeyword("_SPECGLOSSMAP");
                // softer bumps, so the cloth reads as dull cloth rather than catching the light in
                // bright ridges
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", BumpStrength);
                SetSkin(PlayerSkin.Texture);
            }
            if (ringMat == null)
            {
                // a ring on every finger (2026-10-22): the same diffuse shader, a plain white texture
                // tinted a dark, tarnished metal - never shiny, no bumps
                ringMat = new Material(mat.shader) { name = "Player Rings" };
                if (ringMat.HasProperty("_BaseMap")) ringMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
                ringMat.mainTexture = Texture2D.whiteTexture;
                if (ringMat.HasProperty("_BaseColor")) ringMat.SetColor("_BaseColor", RingColour);
                if (ringMat.HasProperty("_Glow")) ringMat.SetFloat("_Glow", 0f);
                if (ringMat.HasProperty("_Smoothness")) ringMat.SetFloat("_Smoothness", 0f);
                if (ringMat.HasProperty("_Glossiness")) ringMat.SetFloat("_Glossiness", 0f);
                if (ringMat.HasProperty("_Metallic")) ringMat.SetFloat("_Metallic", 0f);
                if (ringMat.HasProperty("_SpecColor")) ringMat.SetColor("_SpecColor", Color.black);
                if (ringMat.HasProperty("_EnvironmentReflections")) ringMat.SetFloat("_EnvironmentReflections", 0f);
                ringMat.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                ringMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                if (ringMat.HasProperty("_BumpScale")) ringMat.SetFloat("_BumpScale", 0f);
            }
        }
        static readonly Color RingColour = new Color(0.36f, 0.30f, 0.21f);

        static void SetSkin(Texture2D t)
        {
            if (mat == null || t == null) return;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", t);
            mat.mainTexture = t;
            // the skin's bumps: the player's own skin_normal.png, the starter's own, or made from this skin
            if (madeNormal != null) { Object.Destroy(madeNormal); madeNormal = null; }
            Texture2D n = PlayerSkin.Normal;
            if (n == null) n = madeNormal = NormalFromSkin(t);
            if (mat.HasProperty("_BumpMap")) mat.SetTexture("_BumpMap", n);
            HiddenChest.SetSkin(t, n);   // (the box in his chest is painted on the same sheet, 2026-10-25)
        }
        static Texture2D madeNormal;

        // A normal map made from a painted skin's own shading, face by face (never across into the next
        // face on the sheet): darker paint sinks in, lighter stands out, and each face's outer ring
        // drops a little so the boxes read slightly rounded. (The starter's own was made the same way,
        // with heights from what each pixel is - see the skin generator.)
        static Texture2D NormalFromSkin(Texture2D skin)
        {
            const int S = PlayerSkin.Size;
            const float Depth = 2.2f;      // height (texels) between black and white
            const float Edge = 0.35f;      // how far a face's outer ring drops
            const float Steep = 1.0f;      // (= the generator's STRENGTH / 2)
            Color32[] src;
            try { src = skin.GetPixels32(); } catch (System.Exception) { return null; }
            if (src.Length != S * S) return null;
            var outPx = new Color32[S * S];
            for (int i = 0; i < outPx.Length; i++) outPx[i] = new Color32(128, 128, 255, 255);
            var rects = new List<RectInt>();
            foreach (var kv in SkinLayout)
            {
                int[] l = kv.Value;
                if (l[4] == 0) continue;   // (the fingers squares stay flat: each pixel is a whole finger segment)
                int ox = l[0], oy = l[1], w = l[2], h = l[3], d = l[4];
                rects.Add(new RectInt(ox + d, oy + d, w, h));
                rects.Add(new RectInt(ox + 2 * d + w, oy + d, w, h));
                rects.Add(new RectInt(ox, oy + d, d, h));
                rects.Add(new RectInt(ox + d + w, oy + d, d, h));
                rects.Add(new RectInt(ox + d, oy, w, d));
                rects.Add(new RectInt(ox + d + w, oy, w, d));
            }
            foreach (var r in rects)
            {
                int w = r.width, h = r.height;
                // (x, y from the face's top-left, y down the picture; the texture's rows run bottom-up)
                float Height(int ix, int iy)
                {
                    ix = Mathf.Clamp(ix, 0, w - 1); iy = Mathf.Clamp(iy, 0, h - 1);
                    var c = src[(S - 1 - (r.y + iy)) * S + r.x + ix];
                    float v = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f * Depth;
                    if (w > 2 && h > 2 && (ix == 0 || iy == 0 || ix == w - 1 || iy == h - 1)) v -= Edge;
                    return v;
                }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float dx = (Height(x + 1, y) - Height(x - 1, y)) / (x > 0 && x < w - 1 ? 2f : 1f);
                        float dy = (Height(x, y - 1) - Height(x, y + 1)) / (y > 0 && y < h - 1 ? 2f : 1f);   // + up the picture
                        if (w > 2 && (x == 0 || x == w - 1)) dx = (x == 0 ? Edge : -Edge) + dx * 0.5f;
                        if (h > 2 && (y == 0 || y == h - 1)) dy = (y == 0 ? -Edge : Edge) + dy * 0.5f;
                        var n = new Vector3(-dx * Steep, -dy * Steep, 1f).normalized;
                        outPx[(S - 1 - (r.y + y)) * S + r.x + x] = new Color32(
                            (byte)Mathf.Clamp(Mathf.RoundToInt((n.x * 0.5f + 0.5f) * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt((n.y * 0.5f + 0.5f) * 255f), 0, 255),
                            (byte)Mathf.Clamp(Mathf.RoundToInt((n.z * 0.5f + 0.5f) * 255f), 0, 255), 255);
                    }
            }
            return PlayerSkin.MakeNormalTexture(outPx);
        }

        // Where each part's faces are on the skin (pixels from its top-left corner, PlayerSkin.Size
        // square; 50 px per model unit): x, y of the part's unfolded box, then its width, height and depth in pixels. The
        // box unfolds as: top and bottom side by side over [its right side][front][its left side][back].
        // "L" / "R" are the character's own left and right. Fingers: x, y, w, h, 0 - one swatch every
        // face of every finger and the thumb shows. (Made with the skin template; keep them in step.)
        static readonly Dictionary<string, int[]> SkinLayout = new Dictionary<string, int[]>
        {
            { "Head", new[] { 72, 28, 10, 12, 11 } },
            { "Chest", new[] { 0, 31, 24, 15, 12 } },
            { "Hips", new[] { 64, 72, 19, 9, 11 } },
            { "Waist", new[] { 0, 58, 20, 7, 12 } },   // (7 tall since 23:10, a pixel off its bottom - the row under it on the skin goes unused)
            { "ThighL", new[] { 0, 0, 8, 23, 8 } },
            { "ThighR", new[] { 32, 0, 8, 23, 8 } },
            { "ShinL", new[] { 64, 0, 6, 22, 6 } },
            { "ShinR", new[] { 88, 0, 6, 22, 6 } },
            { "FootL", new[] { 48, 92, 7, 4, 12 } },
            { "FootR", new[] { 86, 92, 7, 4, 12 } },
            { "UpperArmL", new[] { 72, 51, 6, 15, 6 } },
            { "UpperArmR", new[] { 96, 51, 6, 15, 6 } },
            { "ForearmL", new[] { 0, 79, 6, 13, 6 } },
            { "ForearmR", new[] { 24, 79, 6, 13, 6 } },
            { "HandL", new[] { 30, 98, 2, 4, 5 } },
            { "HandR", new[] { 30, 107, 2, 4, 5 } },
            { "Neck", new[] { 0, 98, 7, 6, 8 } },
            { "FingersL", new[] { 124, 0, 4, 4, 0 } },
            { "FingersR", new[] { 124, 4, 4, 4, 0 } },
            // the jewellery box hidden in his chest (HiddenChest; 2026-10-25, user: "make the player texture and the chest texture one sheet"):
            // the closed box (sides: the lid's 3 rows over the body's 7), its insides (top: under the lid; bottom: the lid's underside), one foot
            { "ChestBox", HiddenChest.SheetBox },
            { "ChestInside", HiddenChest.SheetInside },
            { "ChestFoot", HiddenChest.SheetFoot },
        };
        static readonly Dictionary<string, Mesh> partMeshes = new Dictionary<string, Mesh>();

        // a unit box (centred, 1 across) whose faces show this part's regions of the skin
        static Mesh PartMesh(string key)
        {
            if (partMeshes.TryGetValue(key, out var m) && m != null) return m;
            // "FingersL@c,r": one finger segment - every face shows the single pixel at column c, row r
            // of that hand's 4 x 4 fingers square (columns index..little, rows knuckle..tip, row 3 the
            // thumb), so fingers are as coarse as the rest of the body (a segment is about a pixel across)
            int cell = key.IndexOf('@');
            int[] l = SkinLayout[cell < 0 ? key : key.Substring(0, cell)];
            int ox = l[0], oy = l[1];
            RectInt[] r = new RectInt[6];   // front, back, right (+x), left (-x), top, bottom
            if (cell >= 0)
            {
                string[] cr = key.Substring(cell + 1).Split(',');
                var px = new RectInt(ox + int.Parse(cr[0]), oy + int.Parse(cr[1]), 1, 1);
                for (int i = 0; i < 6; i++) r[i] = px;
            }
            else if (l[4] == 0) { for (int i = 0; i < 6; i++) r[i] = new RectInt(ox, oy, l[2], l[3]); }
            else
            {
                int w = l[2], h = l[3], d = l[4];
                r[0] = new RectInt(ox + d, oy + d, w, h);
                r[1] = new RectInt(ox + 2 * d + w, oy + d, w, h);
                r[2] = new RectInt(ox, oy + d, d, h);
                r[3] = new RectInt(ox + d + w, oy + d, d, h);
                r[4] = new RectInt(ox + d, oy, w, d);
                r[5] = new RectInt(ox + d + w, oy, w, d);
            }
            // each face's corners bottom-left, bottom-right, top-right, top-left, as seen from outside
            // with its picture upright (top: seen from above, front edge at the bottom; bottom: seen
            // from below, front edge at the bottom)
            Vector3[][] corners =
            {
                new[] { new Vector3( .5f, -.5f,  .5f), new Vector3(-.5f, -.5f,  .5f), new Vector3(-.5f,  .5f,  .5f), new Vector3( .5f,  .5f,  .5f) },
                new[] { new Vector3(-.5f, -.5f, -.5f), new Vector3( .5f, -.5f, -.5f), new Vector3( .5f,  .5f, -.5f), new Vector3(-.5f,  .5f, -.5f) },
                new[] { new Vector3( .5f, -.5f, -.5f), new Vector3( .5f, -.5f,  .5f), new Vector3( .5f,  .5f,  .5f), new Vector3( .5f,  .5f, -.5f) },
                new[] { new Vector3(-.5f, -.5f,  .5f), new Vector3(-.5f, -.5f, -.5f), new Vector3(-.5f,  .5f, -.5f), new Vector3(-.5f,  .5f,  .5f) },
                new[] { new Vector3( .5f,  .5f,  .5f), new Vector3(-.5f,  .5f,  .5f), new Vector3(-.5f,  .5f, -.5f), new Vector3( .5f,  .5f, -.5f) },
                new[] { new Vector3(-.5f, -.5f,  .5f), new Vector3( .5f, -.5f,  .5f), new Vector3( .5f, -.5f, -.5f), new Vector3(-.5f, -.5f, -.5f) },
            };
            Vector3[] normals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
            var verts = new Vector3[24]; var nrm = new Vector3[24]; var uv = new Vector2[24]; var cols = new Color[24]; var tris = new int[36];
            float S = PlayerSkin.Size, inset = 0.02f;   // (a hair inside each texel edge: no bleeding from the next face)
            for (int f = 0; f < 6; f++)
            {
                float u0 = (r[f].x + inset) / S, u1 = (r[f].x + r[f].width - inset) / S;
                float vTop = 1f - (r[f].y + inset) / S, vBot = 1f - (r[f].y + r[f].height - inset) / S;
                Vector2[] fuv = { new Vector2(u0, vBot), new Vector2(u1, vBot), new Vector2(u1, vTop), new Vector2(u0, vTop) };
                for (int c = 0; c < 4; c++)
                {
                    verts[f * 4 + c] = corners[f][c];
                    nrm[f * 4 + c] = normals[f];
                    uv[f * 4 + c] = fuv[c];
                    cols[f * 4 + c] = new Color(0f, 0f, 0f, 1f);   // black: the torch shader's fire glow reads these (none here)
                }
                int b = f * 4, t = f * 6;
                tris[t] = b; tris[t + 1] = b + 3; tris[t + 2] = b + 2;   // (clockwise seen from outside)
                tris[t + 3] = b; tris[t + 4] = b + 2; tris[t + 5] = b + 1;
            }
            m = new Mesh { name = "Player " + key, vertices = verts, normals = nrm, uv = uv, colors = cols, triangles = tris };
            m.RecalculateTangents();
            m.RecalculateBounds();
            partMeshes[key] = m;
            return m;
        }

        static Transform Pivot(Transform parent, string name, Vector3 at)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        Renderer Box(Transform pivot, string name, Vector3 centre, Vector3 size, string skin, HitZone zone = HitZone.None)
        {
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = centre;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = PartMesh(skin);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // (ApplyVisibility sets it from here on)
            r.receiveShadows = true;
            all.Add(r);
            if (zone != HitZone.None) { zoneBoxes.Add(go.transform); zoneOf.Add(zone); }
            return r;
        }

        void Build()
        {
            MakeShared();
            mpb = new MaterialPropertyBlock();
            root = Pivot(transform, "Player Model", Vector3.zero);
            root.localScale = Vector3.one * Scale;
            body = Pivot(root, "Body", Vector3.zero);
            pelvis = Pivot(body, "Pelvis", new Vector3(0f, 0.95f, 0f));
            hipsBox = Box(pelvis, "Hips", new Vector3(0f, 0.03f, 0f), new Vector3(0.38f, 0.18f, 0.22f), "Hips", HitZone.Torso);   // (a pixel taller up into the mid section, 2026-10-22: the two overlap 0.04; 9 px on the skin)
            spine = Pivot(pelvis, "Spine", new Vector3(0f, 0.1f, 0f));
            waistBox = Box(spine, "Waist", new Vector3(0f, 0.095f, 0f), new Vector3(0.40f, 0.15f, 0.24f), "Waist", HitZone.Torso);   // (a pixel shorter, 23:10 - user: "let's shorten his waist by one pixel without moving anything": the pixel that sat hidden inside the hips taken off its bottom, so its bottom is on the hips' top and its top still meets the chest; 7 px on the skin, was 0.17 tall from the spine; front and back bumped out to 0.24, a pixel taller, slid a pixel up, then a pixel shorter at the top (05:00) - its top meets the chest's bottom, its bottom on the hips' top, 2026-10-22: 8 x 12 px on the skin)
            chest = Pivot(spine, "Chest", new Vector3(0f, 0.17f, 0f));   // (everything from the waist up raised half a skin pixel, 2026-10-22; the waist grew to meet it)
            Box(chest, "Chest", new Vector3(0f, 0.15f, 0f), new Vector3(0.48f, 0.3f, 0.25f), "Chest", HitZone.Torso);   // (a fit build: broad shoulders, thicker limbs)
            // (2026-10-25, user: "hide this in the player model", "make it look kind of like a jewellery box"): a little jewellery box, inside his chest where a heart would be
            hiddenChestLid = HiddenChest.Build(chest, new Vector3(0f, 0.15f, 0f), mat != null ? mat.shader : null, hiddenChestParts);
            neck = Pivot(chest, "Neck", new Vector3(0f, 0.28f, 0f));   // (sunk 1 px (0.02) into the chest, 2026-10-22)
            neckBox = Box(neck, "Neck", new Vector3(0f, 0.05f, 0f), new Vector3(0.14f, 0.11f, 0.16f), "Neck", HitZone.Head);   // (thicker, deeper front to back, then 0.04 (2 px) taller, 2026-10-22)
            head = Pivot(neck, "Head", new Vector3(0f, 0.08f, 0f));   // (the neck grew 0.04, then the head slid 1 px (0.02) down over it, 2026-10-22)
            headBox = Box(head, "Head", new Vector3(0f, 0.12f, 0.005f), new Vector3(0.19f, 0.24f, 0.22f), "Head", HitZone.Head);
            // eyelids (Blink): one over each 2 x 2 eye hollow on the face - columns 2-3 and 6-7, rows 4-5 of its 10 x 12
            // (+x, the picture's left, is his right) - hung from the top of the eye, in the cheek's colour just under it
            for (int i = 0; i < 2; i++)
            {
                lids[i] = Pivot(head, "Eyelid", new Vector3(i == 0 ? 0.038f : -0.038f, 0.16f, 0.1165f));
                lidBoxes[i] = Box(lids[i], "Eyelid", new Vector3(0f, -0.02f, 0f), new Vector3(0.038f, 0.04f, 0.004f), i == 0 ? "Head@14,17" : "Head@17,17", HitZone.Head);
                lids[i].localScale = new Vector3(1f, 0.001f, 1f);
            }
            R = MakeArm(1f); L = MakeArm(-1f);
            RL = MakeLeg(1f); LL = MakeLeg(-1f);
            arms = new[] { R, L }; legs = new[] { RL, LL };
            // what can lift the body off the floor while crawling: not the forearms and hands
            // (they're meant to be on it) nor the legs (they're laid down on their own)
            var skip = new HashSet<Renderer>(R.subtree);
            skip.UnionWith(L.subtree);
            foreach (var lg in legs) { skip.Add(lg.thigh); skip.Add(lg.shin); skip.Add(lg.foot); }
            foreach (var r in all) if (!skip.Contains(r)) crawlCheck.Add(r);
        }

        Arm MakeArm(float s)
        {
            var a = new Arm { side = s };
            string lr = s > 0f ? "L" : "R";   // (side +1 sits at -x: the character's own left)
            var zone = s > 0f ? HitZone.LeftArm : HitZone.RightArm;
            a.shoulder = Pivot(chest, "Shoulder", new Vector3(-ShoulderX * s, 0.25f, 0f));   // (lowered a pixel from 0.27, 2026-10-22)
            a.shoulderBase = a.shoulder.localPosition;
            a.upper = Box(a.shoulder, "Upper Arm", new Vector3(0f, -0.14f, 0f), new Vector3(0.13f, 0.3f, 0.13f), "UpperArm" + lr, zone);
            a.elbow = Pivot(a.shoulder, "Elbow", new Vector3(0f, -0.27f, 0f));   // (2026-10-22: the forearm slid a pixel up into the upper arm, which still ends at -0.29 - they overlap 0.02)
            int from = all.Count;
            a.forearm = Box(a.elbow, "Forearm", new Vector3(0f, -0.13f, 0f), new Vector3(0.11f, 0.26f, 0.11f), "Forearm" + lr, zone);
            a.wrist = Pivot(a.elbow, "Wrist", new Vector3(0f, -0.26f, 0f));
            Box(a.wrist, "Palm", new Vector3(0f, -0.045f, 0f), new Vector3(0.035f, 0.09f, 0.095f), "Hand" + lr, zone);
            float[] fz = { 0.036f, 0.012f, -0.012f, -0.036f };   // (spread across the palm, 2026-10-22, then slid a hair back in: the outer fingers flush with the palm's sides flickered; was +-0.031 / +-0.0105, then +-0.0385 / +-0.0128)
            float[] len = { 0.07f, 0.078f, 0.072f, 0.056f };
            for (int f = 0; f < 4; f++)
            {
                a.fingers[f] = new Transform[3];
                float[] seg = { len[f] * 0.45f, len[f] * 0.3f, len[f] * 0.25f };
                Transform parent = a.wrist;
                float y = -0.09f;
                for (int k = 0; k < 3; k++)
                {
                    var j = Pivot(parent, "Finger", new Vector3(0f, y, k == 0 ? fz[f] : 0f));
                    // (each joint a little thinner than the one before, so neighbouring segments' sides never
                    // lie in the same plane and flicker against each other when the finger is straight)
                    float thin = k == 0 ? 1f : k == 1 ? 0.9f : 0.8f;
                    Box(j, "Finger", new Vector3(0f, -seg[k] / 2f, 0f), new Vector3(0.019f * thin, seg[k], 0.018f * thin), "Fingers" + lr + "@" + f + "," + k);
                    if (k == 0)
                    {
                        // a ring round the base of the finger: a thin band a little wider than the finger, so
                        // no side of it lies in the finger's own planes
                        // (only drawn while a ring is worn on that finger - see ringParts)
                        var ring = Box(j, "Ring", new Vector3(0f, -seg[0] * 0.55f, 0f), new Vector3(0.0235f, 0.008f, 0.0225f), "Fingers" + lr + "@" + f + ",0");
                        ring.sharedMaterial = ringMat; ring.forceRenderingOff = true;
                        ringParts[s > 0f ? 3 - f : 6 + f] = ring;
                    }
                    a.fingers[f][k] = j;
                    parent = j;
                    y = -seg[k];
                }
            }
            a.thumbBase = Pivot(a.wrist, "Thumb", new Vector3(0.012f * s, -0.03f, 0.043f));
            Box(a.thumbBase, "Thumb", new Vector3(0f, -0.019f, 0f), new Vector3(0.02f, 0.038f, 0.02f), "Fingers" + lr + "@0,3");
            var thumbRing = Box(a.thumbBase, "Ring", new Vector3(0f, -0.038f * 0.55f, 0f), new Vector3(0.0245f, 0.008f, 0.0245f), "Fingers" + lr + "@0,3");   // (a ring on the thumb too)
            thumbRing.sharedMaterial = ringMat; thumbRing.forceRenderingOff = true;
            ringParts[s > 0f ? 4 : 5] = thumbRing;
            a.thumb2 = Pivot(a.thumbBase, "Thumb Tip", new Vector3(0f, -0.038f, 0f));
            Box(a.thumb2, "Thumb Tip", new Vector3(0f, -0.015f, 0f), new Vector3(0.017f, 0.03f, 0.017f), "Fingers" + lr + "@1,3");   // (thinner than the thumb's base: no flicker)
            for (int i = from; i < all.Count; i++) a.subtree.Add(all[i]);
            return a;
        }

        Leg MakeLeg(float s)
        {
            var l = new Leg { side = s };
            string lr = s > 0f ? "L" : "R";
            var zone = s > 0f ? HitZone.LeftLeg : HitZone.RightLeg;
            l.hip = Pivot(pelvis, "Hip", new Vector3(-HipX * s, 0f, 0f));
            l.thigh = Box(l.hip, "Thigh", new Vector3(0f, -0.235f, 0f), new Vector3(0.16f, 0.47f, 0.17f), "Thigh" + lr, zone);   // (a pixel longer at the bottom, 2026-10-22: it reaches 0.02 past the knee, over the shin)
            l.knee = Pivot(l.hip, "Knee", new Vector3(0f, -Thigh, 0f));
            l.shin = Box(l.knee, "Shin", new Vector3(0f, -0.215f, 0f), new Vector3(0.13f, 0.47f, 0.13f), "Shin" + lr, zone);   // (runs 0.03 past the ankle into the boot, so no gap opens when the foot tips; and since 2026-10-22 a pixel up past the knee, inside the thigh - the two overlap there, the joints didn't move)
            l.ankle = Pivot(l.knee, "Ankle", new Vector3(0f, -Shin, 0f));
            l.foot = Box(l.ankle, "Foot", new Vector3(0f, -0.04f, 0.05f), new Vector3(0.14f, 0.08f, 0.24f), "Foot" + lr, zone);   // (top right at the ankle, sole on the floor)
            return l;
        }

        // ================================================================== maths

        // rotations as the preview page builds them (three.js: x, then y, then z, about the
        // pivot's own axes - and "ZXY" for the hips)
        const float WaistFollow = 0.5f;
        static Quaternion XYZ(float x, float y, float z) =>
            Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up) * Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward);
        static Quaternion ZXY(float x, float y, float z) =>
            Quaternion.AngleAxis(z * Mathf.Rad2Deg, Vector3.forward) * Quaternion.AngleAxis(x * Mathf.Rad2Deg, Vector3.right) * Quaternion.AngleAxis(y * Mathf.Rad2Deg, Vector3.up);

        // a hip: its own swing (h), twist (hy) and tilt out to the side, with the pelvis's twist (py)
        // undone outermost - so the foot lands where the leg was aimed, not turned with the hips
        static Quaternion HipRot(float h, float py, float hy, float tilt) =>
            Quaternion.AngleAxis(-py * Mathf.Rad2Deg, Vector3.up) * ZXY(h, hy, tilt);

        // where a leg's phase is: 0..1 swinging forward, 1..2 planted
        static float U(float ph)
        {
            float u = (ph + Mathf.PI * 0.5f) % (2f * Mathf.PI);
            if (u < 0f) u += 2f * Mathf.PI;
            return u / Mathf.PI;
        }

        // a foot (or hand) along its step: planted, carried back from +S to -S at one steady
        // speed; swinging, brought forward and set down already moving back at that speed
        static float Path(float u, float S)
        {
            if (u >= 1f) return S - 2f * S * (u - 1f);
            float t2 = u * u, t3 = t2 * u, m = -2f * S;
            return (2f * t3 - 3f * t2 + 1f) * (-S) + (t3 - 2f * t2 + u) * m + (-2f * t3 + 3f * t2) * S + (t3 - t2) * m;
        }

        static float Sin2(float x) { float s = Mathf.Sin(x); return s * s; }

        // two-bone leg: hip and knee angles that put the ankle at (z, y) from the hip
        // (soft: how much of the end of the reach is eased - past LegReach - soft the leg gives out less and less, so the
        // knee glides into and out of straight instead of snapping and locking; 0 a hard stop. The walk's, 2026-10-23 02:25.)
        static void LegIK(float z, float y, out float h, out float k, float soft = 0f)
        {
            float d = Mathf.Sqrt(z * z + y * y);
            if (soft > 0f && d > LegReach - soft) d = LegReach - soft + soft * (1f - Mathf.Exp(-(d - (LegReach - soft)) / soft));
            d = Mathf.Min(LegReach, d);
            k = Mathf.Acos(Mathf.Clamp((d * d - Thigh * Thigh - Shin * Shin) / (2f * Thigh * Shin), -1f, 1f));
            h = Mathf.Atan2(-z, -y) - Mathf.Atan2(Shin * Mathf.Sin(k), Thigh + Shin * Mathf.Cos(k));
        }

        // a leg to an ankle at (x, y, z) from its hip: tipped out to the side, then bent
        static void Leg3(float x, float y, float z, out float h, out float k, out float tilt, float soft = 0f)
        {
            tilt = Mathf.Atan2(x, -y);
            LegIK(z, -Mathf.Sqrt(x * x + y * y), out h, out k, soft);
        }

        // the foot's angle to the floor through a step (positive = toe down): flat while planted,
        // heel lifting and toe pushing off at the back, toe still down through the swing, then
        // level again to land flat. Keys are on the preview's clock (its 0.5 = this foot landing).
        static readonly float[,] FootKeys = { { 0f, 0.5f }, { 0.25f, 0.42f }, { 0.5f, 0f }, { 1.2f, 0f }, { 1.5f, 0.6f }, { 1.75f, 0.55f } };
        static float FootPitch(float uLeg)
        {
            float u = uLeg - 0.5f;
            u = ((u % 2f) + 2f) % 2f;
            int n = FootKeys.GetLength(0);
            for (int i = 0; i < n; i++)
            {
                float a0 = FootKeys[i, 0], a1 = FootKeys[i, 1];
                int j = (i + 1) % n;
                float b0 = i + 1 < n ? FootKeys[j, 0] : 2f, b1 = FootKeys[j, 1];
                if (u >= a0 && u < b0)
                {
                    float t = (u - a0) / (b0 - a0), e = (1f - Mathf.Cos(t * Mathf.PI)) / 2f;
                    return a1 + (b1 - a1) * e;
                }
            }
            return 0f;
        }

        // lowest point of a foot at pitch th, its ankle ankleY above the floor
        static float FootLow(float ankleY, float th) =>
            ankleY - FootH * Mathf.Cos(th) - Mathf.Max(0.17f * Mathf.Sin(th), -0.07f * Mathf.Sin(th));

        // ================================================================== animating


        // ---------------------------------------------------------------- falling over
        // (2026-10-24, user: "a set of animations for the player falling over on back and face" - from the preview's Combat page, FALLS):
        // from where he is, a stagger, the fall gathering speed (eased in, as gravity), the landing, a settle - FallFor in all - then
        // lying there until StopFalling. His lowest point is kept on the floor throughout. Only the animation: nothing calls it yet.
        // (Its creative test keys, F8 onto the back and F9 onto the face, were taken out 2026-10-27: F9 shows the ores now.)
        public const float FallFor = 1.0f;
        float fallAt = -10f;
        bool fallOnBack, falling;
        readonly float[] fallFrom = new float[(int)P.Count];
        /// <summary>Falls over: onto the back, or onto the face. Lies there until StopFalling.</summary>
        public void FallOver(bool onBack) { falling = true; fallOnBack = onBack; fallAt = Time.time; System.Array.Copy(cur, fallFrom, cur.Length); }
        /// <summary>Back to the live pose (eased).</summary>
        public void StopFalling() { falling = false; }
        /// <summary>Fallen over (or falling): 0..1 through the fall, 1 lying.</summary>
        public bool Fallen => falling;
        public float Fall01 => falling ? Mathf.Clamp01((Time.time - fallAt) / FallFor) : 0f;
        // (21:03, user: "end them looking how lying on the ground looks": onto the back ends in the lying-on-the-back pose (OnBack's), onto the
        // face in the prone pose with its arms as lying fits them; 21:18 "more flat during the fall": he goes over nearly straight, like a
        // plank tipping, feet staying put - only a little give at the hips and knees)
        static readonly (float t, (P p, float v)[] k)[] FallBackKeys =
        {
            (0.22f, new (P, float)[] { (P.BodyRx, -0.22f), (P.BodyZ, 0.04f), (P.Spine, 0.15f), (P.Neck, 0.15f), (P.HeadX, 0.25f), (P.RH, -0.12f), (P.LH, -0.06f), (P.RK, 0.15f), (P.LK, 0.1f), (P.RSx, -0.9f), (P.LSx, -0.7f), (P.RSz, -0.35f), (P.LSz, 0.35f), (P.RE, -0.5f), (P.LE, -0.5f) }),
            (0.5f, new (P, float)[] { (P.BodyRx, -0.78f), (P.BodyZ, 0.08f), (P.Spine, 0.18f), (P.Neck, 0.3f), (P.HeadX, 0.3f), (P.RH, -0.18f), (P.LH, -0.12f), (P.RK, 0.22f), (P.LK, 0.16f), (P.RA, -0.1f), (P.LA, -0.1f), (P.RSx, 0.3f), (P.LSx, 0.3f), (P.RSz, -0.6f), (P.LSz, 0.6f), (P.RE, -0.3f), (P.LE, -0.3f) }),
            (0.78f, new (P, float)[] { (P.BodyRx, -1.45f), (P.BodyZ, 0.1f), (P.Spine, 0.08f), (P.Neck, 0.25f), (P.HeadX, 0.35f), (P.RH, -0.12f), (P.LH, -0.08f), (P.RK, 0.12f), (P.LK, 0.1f), (P.RA, 0.1f), (P.LA, 0.1f), (P.RSx, -0.2f), (P.LSx, -0.2f), (P.RSz, -1.1f), (P.LSz, 1.1f), (P.RE, -0.2f), (P.LE, -0.2f) }),
            (1f, new (P, float)[] { (P.BodyRx, -1.57f), (P.BodyZ, 0.1f), (P.RSx, 0.08f), (P.LSx, 0.08f), (P.RSz, -0.14f), (P.LSz, 0.14f), (P.RE, -0.2f), (P.LE, -0.2f), (P.RHz, -0.05f), (P.LHz, 0.05f), (P.RK, 0.06f), (P.LK, 0.06f), (P.RA, 0.3f), (P.LA, 0.3f) }),
        };
        static readonly (float t, (P p, float v)[] k)[] FallFaceKeys =
        {
            (0.2f, new (P, float)[] { (P.BodyRx, 0.25f), (P.BodyZ, -0.03f), (P.Spine, 0.05f), (P.HeadX, -0.25f), (P.RH, 0.05f), (P.RK, 0.1f), (P.LH, -0.03f), (P.LK, 0.05f), (P.RSx, -0.6f), (P.LSx, -0.6f), (P.RE, -0.4f), (P.LE, -0.4f) }),
            (0.48f, new (P, float)[] { (P.BodyRx, 0.8f), (P.BodyZ, -0.05f), (P.Spine, 0.08f), (P.Neck, -0.25f), (P.HeadX, -0.4f), (P.RH, -0.12f), (P.LH, -0.12f), (P.RK, 0.2f), (P.LK, 0.2f), (P.RA, 0.3f), (P.LA, 0.3f), (P.RSx, -1.5f), (P.LSx, -1.5f), (P.RSz, -0.25f), (P.LSz, 0.25f), (P.RE, -0.3f), (P.LE, -0.3f) }),
            (0.75f, new (P, float)[] { (P.BodyRx, 1.45f), (P.BodyZ, -0.05f), (P.Neck, -0.45f), (P.HeadX, -0.35f), (P.RH, -0.05f), (P.LH, -0.05f), (P.RK, 0.12f), (P.LK, 0.12f), (P.RA, 1.0f), (P.LA, 1.0f), (P.RSx, -1.2f), (P.LSx, -1.2f), (P.RSz, -0.35f), (P.LSz, 0.35f), (P.RSy, 0.4f), (P.LSy, -0.4f), (P.RE, -1.2f), (P.LE, -1.2f), (P.RWy, 1.16f), (P.LWy, -1.16f) }),
            (1f, new (P, float)[] { (P.BodyRx, 1.5708f), (P.BodyZ, -0.05f), (P.Spine, -0.25f), (P.Chest, -0.2f), (P.Neck, -0.6f), (P.HeadX, -0.5f), (P.RSx, -1.7f), (P.LSx, -1.7f), (P.RSz, -0.35f), (P.LSz, 0.35f), (P.RSy, 0.4f), (P.LSy, -0.4f), (P.RE, -0.99f), (P.LE, -0.99f), (P.RWy, 1.16f), (P.LWy, -1.16f), (P.RHz, -0.07f), (P.LHz, 0.07f), (P.RA, 1.35f), (P.LA, 1.35f) }),
        };
        void FallPose(float[] p) => SampleFall(fallOnBack, Fall01, fallFrom, p);
        /// <summary>The fall's pose (2026-10-24): onto the back or the face, prog 0..1 through it (FallFor long), starting from the pose
        /// <paramref name="from"/> (null: standing at rest), into <paramref name="dst"/> (P.Count long, by P). Shared with the Dark Player.</summary>
        public static void SampleFall(bool onBack, float prog, float[] from, float[] dst)
        {
            var K = onBack ? FallBackKeys : FallFaceKeys;
            float pr = Mathf.Clamp01(prog);
            // the fall itself (from the first key to the landing) gathering speed
            float a = K[0].t, b = K[K.Length - 2].t;
            if (pr > a && pr < b) { float q = (pr - a) / (b - a); q = 0.4f * q + 0.6f * q * q; pr = a + q * (b - a); }
            // the keys: where he was, then each listed one (over the resting pose)
            int n = K.Length + 1, j = 0;
            float T(int i) => i == 0 ? 0f : K[i - 1].t;
            while (j < n - 2 && pr > T(j + 1)) j++;
            float u = Mathf.Clamp01((pr - T(j)) / Mathf.Max(1e-4f, T(j + 1) - T(j)));
            u = j == 0 ? Mathf.SmoothStep(0f, 1f, u) : j == n - 2 ? 1f - (1f - u) * (1f - u) : u;   // (the stagger eased both ways; the settle eased out)
            var A = new float[(int)P.Count]; var B = new float[(int)P.Count];
            FallKey(K, from, A, j); FallKey(K, from, B, j + 1);
            for (int i = 0; i < dst.Length && i < A.Length; i++) dst[i] = Mathf.Lerp(A[i], B[i], u);
        }
        static void FallKey((float t, (P p, float v)[] k)[] K, float[] from, float[] into, int i)
        {
            if (i == 0 && from != null) { System.Array.Copy(from, into, into.Length); return; }
            Rest(into);
            into[(int)P.Curl] = 0f; into[(int)P.Thumb] = 0f;   // (open hands)
            if (i == 0) return;
            foreach (var kv in K[i - 1].k) into[(int)kv.p] = kv.v;
        }
        static void Rest(float[] p)
        {
            for (int i = 0; i < p.Length; i++) p[i] = 0f;
            p[(int)P.PelvisH] = 0.95f;
            p[(int)P.Curl] = 1f;
            p[(int)P.Thumb] = 0.2f;
        }

        void LateUpdate()
        {
            if (pc == null || root == null || R == null) return;   // (R: lost if scripts were recompiled while playing)
            if (PlayerSkin.Poll()) SetSkin(PlayerSkin.Texture);   // (skin.png changed on disk: painted)
            float dt = Time.deltaTime;
            Vector3 now = transform.position;
            if (!started) { started = true; lastPos = now; }
            if (dt <= 0f) return;
            Vector3 moved = now - lastPos;
            lastPos = now;
            if (moved.magnitude > 3f) moved = Vector3.zero;   // (put somewhere else: not a step)
            TurnBody(dt);
            // how you're moving, as the body faces
            Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, bodyYaw, 0f)) * (moved / dt);
            smoothVel = Vector3.Lerp(smoothVel, local, 1f - Mathf.Exp(-dt * 12f));
            Vector3 movedLocal = transform.InverseTransformDirection(moved);
            float dist = new Vector2(movedLocal.x, movedLocal.z).magnitude / Scale;   // model units this frame

            // Seen in first person too - all but the head and neck, which the camera is inside (also
            // hidden when the third-person camera is pulled right in against a wall).
            bool show = !MainMenu.IsOpen;
            bool showHead = show && ThirdPersonView.Mode != 0 && ThirdPersonView.CameraDistance > 0.45f;
            bool ringsChanged = PollRings();
            ringsChanged |= PollPack();   // (the backpack on his back, 22:58)
            ringsChanged |= PollBelt();   // (the rope belt round his waist, 23:54)
            ringsChanged |= PollCloth();   // (the crude fiber cloth: hood, tunic, trousers, foot wraps - 2026-11-12)
            ringsChanged |= PollPlate();   // (the crude wooden plate armour over it - 2026-11-14 01:12)
            PlacePack();   // (the backpack against what's backmost on his back - 2026-11-14 19:32)
            if (show != shown || showHead != headShown || ringsChanged)
            {
                shown = show; headShown = showHead;
                ApplyVisibility();
            }

            // which kind of moving
            Mode m;
            if (pc.Mantling) m = Mode.Mantle;
            else if (pc.Hanging) m = Mode.Hang;
            else if (pc.Flying || pc.Swimming) m = Mode.Hover;
            else if (pc.CurrentStance == PlayerController.Stance.Prone) m = Mode.Lying;
            else if (pc.Climbing && !pc.Grounded) m = Mode.Climb;
            else if (!pc.Grounded) m = Mode.Air;
            else if (pc.CurrentStance == PlayerController.Stance.Crouching) m = Mode.Crouch;
            else m = Mode.Walk;
            if (m != mode)
            {
                // getting up off the floor (or down onto it) goes through hands and knees
                bool up = mode == Mode.Lying && (m == Mode.Crouch || m == Mode.Walk);
                bool down = m == Mode.Lying && (mode == Mode.Crouch || mode == Mode.Walk);
                if (up && pc.BackUp01 >= 0f) { up = false; bodyYaw = pc.ProneYaw + 180f; backAmt = 0f; }   // (getting up off the back: BackUpInto - facing his feet, the same as rolled over)
                if (up || down) { kneelUntil = Time.time + KneelFor; kneelDown = down; System.Array.Copy(cur, kneelFrom, cur.Length); kneelHip0 = root.InverseTransformPoint(pelvis.position).y; kneelCap = down ? kneelHip0 : (hipOf.TryGetValue(m, out float hipWas) ? hipWas : float.MaxValue); }
                if (m == Mode.Air) { StartAir(moved.y / dt); airLowVy = 0f; }
                if (mode == Mode.Air && m == Mode.Hang && pc.JumpWindup <= 0f) catchT = 0f;   // (caught a ledge from a fall or a jump: the jolt and the legs' swing)
                else if (m != Mode.Hang) catchT = -1f;
                // landing: the knees give a little, more the harder you came down
                if (mode == Mode.Air && (m == Mode.Walk || m == Mode.Crouch)) { stepDip = Mathf.Clamp(-airLowVy * 0.022f, 0.04f, 0.22f); }
                mode = m; modeTime = 0f;
            }
            bool kneeling = Time.time < kneelUntil;
            modeTime += dt;
            // (the step-up animation onto a slab - hips held low, the leading knee lifting - was taken out at the
            // user's request, 2026-10-22 23:17; stepDip is just the landing's knee-give now)
            stepDip *= Mathf.Exp(-dt * 9f);
            if (m == Mode.Air) airLowVy = Mathf.Min(airLowVy, smoothVel.y);

            float speed = new Vector2(smoothVel.x, smoothVel.z).magnitude / Scale;   // model units per second
            if (speed > 0.05f) lastDir = new Vector2(smoothVel.x, smoothVel.z).normalized;
            moveAmt = Mathf.MoveTowards(moveAmt, speed > 0.15f ? 1f : 0f, dt * 5f);

            // turning round on the floor (looking aside and pushing that way): the crawl plays as a sideways
            // shuffle, matched to how far the legs swing round (about the head, ~0.6 of the body out on
            // average) - the hands walking round and the legs pushing them over
            if (m == Mode.Lying && !kneeling)
            {
                float swing = Mathf.Abs(proneTurned) * Mathf.Deg2Rad * 0.6f;
                if (swing > 0.002f && speed < 0.05f)   // (crawling forward as you turn, the crawl just carries on)
                {
                    dist += swing;
                    speed = Mathf.Max(speed, 0.3f);
                    lastDir = new Vector2(proneTurned < 0f ? 1f : -1f, 0f);   // (turning left the legs go off to the right)
                }
            }

            Rest(tgt);
            switch (m)
            {
                case Mode.Walk: Walk(false, dist); break;
                case Mode.Crouch: Walk(true, dist); break;
                case Mode.Lying: if (backAmt > 0.001f || pc.OnBack) { Lying(0f, 0f); if (rollSide < 0f) { MirrorPose(tgt); RollInto(backAmt); MirrorPose(tgt); } else RollInto(backAmt); if (backCrawlAmt > 0f) BackCrawl(backCrawlS, backCrawlAmt * (1f - backTurnAmt)); if (backTurnAmt > 0f) BackTurn(backTurnYaw, backTurning, backTurnAmt); if (pc.BackLift > 0f && backAmt >= 0.999f) BackLift(Mathf.SmoothStep(0f, 1f, pc.BackLift)); } else Lying(dist, speed); break;   // (rolling over, or on the back: RollInto - at 1 the OnBack pose)
                case Mode.Air: Air(smoothVel.y, dt); break;
                case Mode.Climb: Climb(); break;
                case Mode.Mantle: Mantle(); break;
                case Mode.Hang: Hang(); break;
                case Mode.Hover: Hover(); break;
            }
            if (pc.BackUp01 >= 0f && (m == Mode.Crouch || m == Mode.Walk)) BackUpInto(pc.BackUp01);
            UpdateHeld(dt);
            R.slideTgt = 0f; L.slideTgt = 0f; R.slideInTgt = 0f; L.slideInTgt = 0f;   // (set again by a pose that reaches across this frame)
            HoldPose(R, kneeling); HoldPose(L, kneeling);
            HeldCrawlSway(m, speed, dt);
            CrumbStep(dt);   // (eating's crumbs fall whatever he's doing - Eat)
            if (!kneeling && m != Mode.Climb && m != Mode.Mantle && m != Mode.Hang) { PlaceArm(); TossArm(); CrateDown(m != Mode.Lying); LightArm(); Grab(m != Mode.Lying); Punch(dt, m != Mode.Lying); toolProne = m == Mode.Lying; Chop(dt, true); Poke(dt, true); GuardPose(dt, m != Mode.Lying); Eat(dt, m != Mode.Lying); CombatPose(dt, m != Mode.Lying); }
            else { punchW = 0f; chopW = 0f; chopEnv = 0f; cutW = 0f; cutEnv = 0f; digW = 0f; digEnv = 0f; eatW = 0f; cutStroke = 0; cutOffNow = 0f; combatW = 0f; grabW = 0f; grabFist = false; L.fist = Mathf.MoveTowards(L.fist, 0f, dt * 8f); }
            TossFly();   // (a block tossed off the shoulder, flying to its spot - 16:40)
            if (m == Mode.Climb) Climb();          // (both hands on the ladder or the ledge, even holding something)
            else if (m == Mode.Mantle) Mantle();
            else if (m == Mode.Hang) Hang();
            bool still = (m == Mode.Walk || m == Mode.Crouch) && !kneeling && moveAmt < 0.02f && speed < 0.1f && pc.BackUp01 < 0f;
            if (still) PinFeet(dt);
            else if (feet[0].set || feet[1].set)
            {
                feet[0].set = feet[1].set = feet[0].stepping = feet[1].stepping = false;
                unpinnedAt = Time.time;
            }

            // the head looks where you look
            float pitch = Mathf.Clamp(pc.Pitch, -70f, 70f) * Mathf.Deg2Rad;
            if (m == Mode.Lying) pitch = Mathf.Clamp(pitch, -0.3f, 0.6f);
            if (!(m == Mode.Lying && pc.OnBack))   // (on your back the head is aimed after posing - AimHeadOnBack)
            {
                tgt[(int)P.HeadX] += pitch * 0.65f;
                tgt[(int)P.Neck] += pitch * 0.25f;
            }
            // rolling over onto the back (and back onto the front): 0 face down .. 1 face up
            if (backAmt <= 0.001f || (backAmt >= 0.999f && !pc.OnBack)) rollSide = pc.RollSide;   // (and, rolling back over from lying flat on the back, the way you pressed - at 1 either side is the same pose)   // (which way the roll goes - set as it starts, kept till he's back on his front)
            backAmt = Mathf.MoveTowards(backAmt, m == Mode.Lying && pc.OnBack ? 1f : 0f, dt * (m == Mode.Lying ? RollSpeed : 6f));
            // crawling along on the back: how far, along the body (+ head first), and how much under way
            if (m == Mode.Lying && pc.OnBack && backAmt >= 0.999f)
            {
                float along = Vector3.Dot(moved, Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward) / Scale;
                backCrawlS += Mathf.Max(0f, along);
                backCrawlAmt = Mathf.MoveTowards(backCrawlAmt, along > 0.0005f ? 1f : 0f, dt * 3f);
                // turning round on it (Q / E): how far round, which way, how much under way (BackTurn)
                backTurnYaw += proneTurned * Mathf.Deg2Rad;
                if (Mathf.Abs(proneTurned) > 0.01f) backTurning = Mathf.Sign(proneTurned);
                backTurnAmt = Mathf.MoveTowards(backTurnAmt, Mathf.Abs(proneTurned) > 0.01f ? 1f : 0f, dt * 3f);
            }
            else { backCrawlAmt = 0f; backTurnAmt = 0f; }
            if (kneeling) GetDownUp(1f - (kneelUntil - Time.time) / KneelFor);
            if (kneeling && (HeldForced || HeldForcedR)) { if (HeldForcedR) { tgt[(int)P.RSx] = 0f; HoldPose(R, false); } if (HeldForced) { tgt[(int)P.LSx] = 0f; HoldPose(L, false); } }   // (2026-11-26 01:59, user: "lets force it thru getting up and down as well": holding something, the tool arm keeps its own hold all the way down onto the floor and up off it)
            if (falling) FallPose(tgt);   // (falling over: the whole pose, timed)

            // ease toward it (the legs follow exactly once a gait is under way: any lag would slide the feet)
            float ease = kneeling || (m == Mode.Mantle && pc.ClimbingOver) ? 1f : 1f - Mathf.Exp(-dt * 10f);
            if (m == Mode.Hang && pc.HangPeek > 0f) ease = Mathf.Lerp(ease, 1f, Mathf.SmoothStep(0f, 1f, pc.HangPeek / 0.3f));   // (pulled up to look over: exact once under way - eased, the hands lagged into the block)   // (climbing over too: timed curves, placed from the edge - eased, the tilt lagged the hips' path)
            // winding up to jump up to a ledge: followed exactly once under way (a timed curve already - eased, the
            // arms were still low as he left the ground), but eased in from whatever he was doing at first
            if (m == Mode.Hang && pc.JumpWindup > 0f) ease = Mathf.Lerp(ease, 1f, Mathf.SmoothStep(0f, 1f, pc.JumpWindup / 0.3f));
            if (m == Mode.Hang && shimmyAmt > 0f) ease = Mathf.Lerp(ease, 1f, shimmyAmt);
            // (rolling over: followed exactly - but eased in over the first and last 15% of the roll: 2026-11-26 14:01, user: "look for any of the flip over on the back
            //  animations and look for jolts up and fix them" - from its first frame the arms jumped from wherever they were lying on his front (resting on the floor,
            //  the held arm lifted clear) to the roll's pose, and the same coming back)
            if (m == Mode.Lying && backAmt > 0.001f && backAmt < 0.999f) ease = Mathf.Lerp(ease, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, Mathf.Min(backAmt, 1f - backAmt) / 0.15f)));
            if (pc.BackUp01 >= 0f) ease = 1f;   // (getting up off the back: a timed sequence)
            if (falling) ease = 1f;   // (falling over: a timed sequence)
            if (backCrawlAmt > 0f || backTurnAmt > 0f) ease = Mathf.Lerp(ease, 1f, Mathf.Max(backCrawlAmt, backTurnAmt));
            if (placeW > 0f) ease = Mathf.Lerp(ease, 1f, placeW);
            if (grabW > 0f) ease = Mathf.Lerp(ease, 1f, grabW);   // (reaching out to grab: timed - followed exactly)
            if (punchW > 0f) ease = Mathf.Lerp(ease, 1f, punchW);   // (a punch: quick and timed - followed exactly once under way)
            if (chopW > 0f) ease = Mathf.Lerp(ease, 1f, chopW);   // (chopping with the axe: timed - followed exactly)
            if (cutW > 0f) ease = Mathf.Lerp(ease, 1f, cutW);   // (cutting with the knife: the same)
            if (digW > 0f) ease = Mathf.Lerp(ease, 1f, digW);   // (digging with the shovel: the same)
            if (eatW > 0f) ease = Mathf.Lerp(ease, 1f, eatW);   // (eating: the same)
            if (combatW > 0f) ease = Mathf.Lerp(ease, 1f, combatW);   // (fighting: every blow and guard timed - followed exactly)   // (putting something down: a quick, timed reach - followed exactly once under way)   // (crawling or turning on the back: the planted foot followed exactly)   // (rolling over: a timed sequence, followed exactly)   // (shuffling: followed exactly - eased, the planted hands slid)
            if (catchT >= 0f && Time.frameCount != catchFrame) { catchFrame = Time.frameCount; catchT += dt; if (catchT > 1.3f) catchT = -1f; }
            // and the reach for the edge in the air, until it's up (eased, the arms lagged out through the wall)
            if (m == Mode.Hang && pc.JumpWindup <= 0f && reachT >= 0f)
            {
                if (Time.frameCount != reachFrame) { reachFrame = Time.frameCount; reachT += dt; }
                ease = 1f;   // (the whole reach and wrap: crisp)
                if (reachT >= ReachFor) reachT = -1f;
            }
            else if (m != Mode.Hang) reachT = -1f;   // (getting down or up: the sequence is smooth already, and easing each joint on its own put the legs out of step with the body's turn)
            bool snap = modeTime > 0.35f && Time.time > kneelUntil + 0.35f && Time.time > unpinnedAt + 0.25f && (m == Mode.Walk || m == Mode.Crouch);
            for (int i = 0; i < cur.Length; i++)
                cur[i] = snap && LegKeys.Contains(i) ? tgt[i] : cur[i] + (tgt[i] - cur[i]) * ease;

            Apply();
            Blink();
            if (!show) { crawlLift = 0f; EyeOffset = Vector3.zero; PlaceHeldLight(false); return; }   // (nothing to fit while it can't be seen)
            if (falling || m != Mode.Lying || kneeling) { lieValid = false; lieOff = 0f; }
            if (falling)
            {
                // falling over: his lowest point on the floor all the way
                crawlLift = 0f;
                SetBodyY(cur[(int)P.BodyY]);
                SetBodyY(cur[(int)P.BodyY] - LowestOnFloor());
                FadeHeldLift(); FadeHeldLiftR();   // (the lift off the floor lying on his front eased away as he rolls, not dropped at once - 12:26)
            }
            else if (m == Mode.Lying && !kneeling && backAmt > 0.001f)
            {
                // on the back, or rolling over: the body rests on the floor, whatever touches it first
                crawlLift = 0f;
                SetBodyY(cur[(int)P.BodyY]);
                SetBodyY(cur[(int)P.BodyY] - LowestOnFloor());
                FadeHeldLift(); FadeHeldLiftR();   // (the lift off the floor lying on his front eased away as he rolls, not dropped at once - 12:26)
                LieSmooth(false);
                AimHeadOnBack();
            }
            else if (m == Mode.Lying && !kneeling && cur[(int)P.BodyRx] > 1.45f) { FitLying(speed > 0.05f); LieSmooth(true); }
            else
            {
                crawlLift = 0f;
                if (kneeling)
                {
                    // getting down or up: his lowest point on the floor - all but a leg part way through its step
                    SetBodyY(cur[(int)P.BodyY]);
                    float lowest = float.MaxValue;
                    foreach (var r in all) if ((kneelStep == null || (r != kneelStep.thigh && r != kneelStep.shin && r != kneelStep.foot)) && !(HeldForced && (L.subtree.Contains(r) || r == L.upper)) && !(HeldForcedR && (R.subtree.Contains(r) || r == R.upper))) lowest = Mathf.Min(lowest, Low(r));   // (and not the tool arm holding its hold - 01:59)
                    SetBodyY(cur[(int)P.BodyY] - lowest);
                    // and the hips only ever go one way: never higher than where they started (going down) or
                    // than standing again (getting up) - a leg part way between two poses reaches further than either
                    float hipNow = root.InverseTransformPoint(pelvis.position).y;
                    if (hipNow > kneelCap) SetBodyY(body.localPosition.y - (hipNow - kneelCap));
                    // any leg now in the floor folds up at the knee just far enough to clear it (so a leg never lifts him: the hop)
                    foreach (var lg in legs) FoldClear(lg);
                    DropShoulders(2, dt);   // (a hand nearly down reaches the floor)
                    cur[(int)P.BodyY] = body.localPosition.y;   // (kept in the pose, so when it ends it carries on from there)
                }
                else if (pc.BackUp01 >= 0f && (m == Mode.Crouch || m == Mode.Walk))
                {
                    // getting up off the back: the hips at their own height till crouched, then his lowest point on the
                    // floor - the arms left out (pressing on it, not holding him off it) - never into it
                    SetBodyY(cur[(int)P.BodyY]);
                    if (backHipY >= 0f) SetBodyY(backHipY - cur[(int)P.PelvisH] * Mathf.Cos(cur[(int)P.BodyRx]));
                    if (noArms.Count == 0) foreach (var r in all) if (!R.subtree.Contains(r) && !L.subtree.Contains(r) && r != R.upper && r != L.upper) noArms.Add(r);
                    float lowB = Lowest(noArms);
                    if (backHipY < 0f || lowB < 0f) SetBodyY(body.localPosition.y - lowB);
                    cur[(int)P.BodyY] = body.localPosition.y;
                }
                else if (cur[(int)P.BodyRx] > 0.02f && m != Mode.Hang && !(m == Mode.Mantle && (pc.MantlePose < 0.5f || pc.ClimbingOver))) SetBodyY(cur[(int)P.BodyY] - Mathf.Min(0f, Lowest(all)));   // (kept out of the floor)
            }
            if (!(m == Mode.Lying && !kneeling && cur[(int)P.BodyRx] > 1.45f && backAmt <= 0.001f && speed <= 0.05f)) { R.resting = false; L.resting = false; }
            if (!shDone) DropShoulders(0, dt);   // (nothing to reach: the shoulders ease back up)
            shDone = false;
            // getting down or up (and a moment after): the body's height eased rather than snapped, so the
            // switch between fitting it (lowest point out of the floor while kneeling, then the waist on it
            // lying) doesn't make it hop
            if (!kneeling && Time.time > kneelUntil + 0.6f && modeTime > 0.6f && speed < 0.05f && (m == Mode.Walk || m == Mode.Crouch))
                hipOf[m] = root.InverseTransformPoint(pelvis.position).y;   // (how high the hips sit standing and crouching, for getting up)
            float fittedY = body.localPosition.y;
            if (Time.time >= kneelUntil && Time.time < kneelUntil + 0.5f) { fitY = Mathf.Lerp(fitY, fittedY, 1f - Mathf.Exp(-dt * 12f)); SetBodyY(fitY); }   // (only after: during it the hips are set exactly)
            else fitY = fittedY;
            KeepEyesAtCamera();
            UpdateSky();
            UpdateHurtFlash();
            OrientHeld(R); OrientHeld(L); KeepFlameUp(R); KeepFlameUp(L);
            CrucibleInTongs();
            PlaceHeldLight(true);
        }

        // Standing still: each foot stays exactly where it's planted on the ground (and pointing the way
        // it was), the leg reaching it by IK, however the body turns above it. Once a foot is more than
        // a little out of place under its hip (0.05 off, or turned 18°), it steps back under it -
        // lifted, carried round and set down in 0.22 s - one foot at a time, the furthest out first.
        // So turning on the spot is a little shuffle of steps rather than a slide.
        const float StepTime = 0.22f;
        void PinFeet(float dt)
        {
            float hipY = tgt[(int)P.BodyY] + tgt[(int)P.PelvisH], hipZ = tgt[(int)P.BodyZ];
            Vector3[] rest = new Vector3[2];
            float[] err = new float[2];
            for (int i = 0; i < 2; i++)
            {
                Leg lg = i == 0 ? RL : LL;
                float hipX = -HipX * lg.side;
                rest[i] = root.TransformPoint(new Vector3(hipX, 0f, hipZ));   // under the hip, on the ground
                var a = feet[i];
                if (!a.set)
                {
                    a.set = true; a.stepping = false;
                    a.pos = lg.ankle.position; a.pos.y = rest[i].y;
                    a.yaw = bodyYaw;
                }
                Vector3 off = a.pos - rest[i]; off.y = 0f;
                float dist = off.magnitude / Scale, turn = Mathf.Abs(Mathf.DeltaAngle(a.yaw, bodyYaw));
                err[i] = a.stepping ? 0f : Mathf.Max(dist / 0.05f, turn / 18f);
            }
            // one foot at a time
            if (!feet[0].stepping && !feet[1].stepping)
            {
                int i = err[0] >= err[1] ? 0 : 1;
                if (err[i] > 1f) { var a = feet[i]; a.stepping = true; a.t = 0f; a.from = a.pos; a.fromYaw = a.yaw; }
            }
            for (int i = 0; i < 2; i++)
            {
                Leg lg = i == 0 ? RL : LL;
                var a = feet[i];
                float lift = 0f;
                if (a.stepping)
                {
                    a.t = Mathf.Min(1f, a.t + dt / StepTime);
                    float e = a.t * a.t * (3f - 2f * a.t);
                    a.pos = Vector3.Lerp(a.from, rest[i], e);          // (towards where under the hip is now)
                    a.yaw = Mathf.LerpAngle(a.fromYaw, bodyYaw, e);
                    lift = 0.06f * Mathf.Sin(Mathf.PI * a.t);
                    if (a.t >= 1f) a.stepping = false;
                }
                // the leg reaches the foot: the ankle's place relative to the hip, in the body's own space
                Vector3 ankleWorld = new Vector3(a.pos.x, root.position.y + (FootH + lift) * Scale, a.pos.z);
                Vector3 rel = root.InverseTransformPoint(ankleWorld) - new Vector3(-HipX * lg.side, hipY, hipZ);
                Leg3(rel.x, rel.y, rel.z, out float h, out float k, out float tilt);
                int H = i == 0 ? (int)P.RH : (int)P.LH;
                tgt[H] = h;
                tgt[H + 1] = Mathf.DeltaAngle(bodyYaw, a.yaw) * Mathf.Deg2Rad;   // the foot keeps pointing its own way
                tgt[H + 2] = tilt;
                tgt[H + 3] = k;
                tgt[H + 4] = -(h + k);
                tgt[H + 5] = -tilt;
            }
        }

        // The head looks where you look; the body only follows when it has to. Standing still you can
        // look round up to 55° either side before the body is pulled round after you (lying down,
        // 35°). Moving (walking, crawling, flying, swimming) the body turns to face your way.
        void TurnBody(float dt)
        {
            float view = transform.eulerAngles.y;
            if (!bodyInit) { bodyInit = true; bodyYaw = view; }
            bool lying = mode == Mode.Lying || Time.time < kneelUntil;   // (and getting down or up)
            bool onLedge = pc.Hanging || pc.Mantling;
            if (pc.BackUp01 >= 0f) { root.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(view, bodyYaw), 0f); lookYaw = Mathf.DeltaAngle(bodyYaw, pc.head != null ? pc.head.eulerAngles.y : view); proneTurned = 0f; return; }   // (getting up off the back: facing his feet till up)
            // (2026-10-24, user: "during the swing you can look around but it doesn't rotate the body till the swing is done")
            bool swingLock = pc.GetComponent<Combat>() is Combat cb && cb.Swinging;
            if (swingLock && !lying && !onLedge) bodyTurnVel = 0f;   // (held where it faced; afterwards it turns after the view as usual)
            else if (!lying && !onLedge)   // (on a ledge the body doesn't follow the camera at all: below)
            {
                float before = bodyYaw;
                bool moving = moveAmt > 0.1f || mode == Mode.Hover || mode == Mode.Air;
                if (moving) bodyYaw = Mathf.LerpAngle(bodyYaw, view, 1f - Mathf.Exp(-dt * 6f));
                // the head turns up to 55° before the body follows (and after lying down, where the body
                // may have been left well off to one side, it swings round to that rather than snapping)
                float diff = Mathf.DeltaAngle(bodyYaw, view), over = Mathf.Abs(diff) - 55f;
                if (over > 0f)
                {
                    float toward = view - Mathf.Sign(diff) * 55f;
                    bodyYaw = over > 5f ? Mathf.LerpAngle(bodyYaw, toward, 1f - Mathf.Exp(-dt * 10f)) : toward;
                }
                // ...but never faster than a body really turns, picking up and losing speed smoothly - whipping the
                // camera round used to spin the body with it (the head turns further in the meantime, to its 80°)
                // (2026-10-23 01:05)
                float want = Mathf.Clamp(Mathf.DeltaAngle(before, bodyYaw) / Mathf.Max(dt, 1e-4f), -MaxBodyTurn, MaxBodyTurn);
                float stop = Mathf.Sqrt(2f * BodyTurnAccel * Mathf.Abs(Mathf.DeltaAngle(before, bodyYaw)));   // (slowing in time to arrive, not overshoot)
                want = Mathf.Clamp(want, -stop, stop);
                bodyTurnVel = Mathf.MoveTowards(bodyTurnVel, want, BodyTurnAccel * dt);
                float step = bodyTurnVel * dt, left = Mathf.DeltaAngle(before, bodyYaw);
                if (Mathf.Abs(step) > Mathf.Abs(left) || Mathf.Sign(step) != Mathf.Sign(left)) { step = Mathf.Sign(left) * Mathf.Min(Mathf.Abs(step), Mathf.Abs(left)); if (left == 0f) bodyTurnVel = 0f; }
                bodyYaw = before + step;
            }
            else bodyTurnVel = 0f;
            // Lying down the body never turns with the camera: you look round over your shoulder (the
            // head only goes so far) and crawling goes whichever way you push, relative to the body.
            // It lies the way the controller laid its solid boxes (ProneYaw: the way it faced, unless that
            // didn't fit - then it settles round to the way that did).
            float wasYaw = bodyYaw;
            // on a ledge (hanging, looking over, climbing up): the body faces the wall and never turns with
            // the camera (user, 23:25) - only the head looks round
            if (onLedge)
                bodyYaw = Mathf.LerpAngle(bodyYaw, pc.WallYaw, 1f - Mathf.Exp(-dt * 12f));
            else if (pc.CurrentStance == PlayerController.Stance.Prone)
                bodyYaw = Mathf.LerpAngle(bodyYaw, pc.ProneYaw, 1f - Mathf.Exp(-dt * 12f));
            proneTurned = lying ? Mathf.DeltaAngle(wasYaw, bodyYaw) : 0f;
            // the body is turned relative to the way you face; the head looks where the camera looks
            // (the same way, unless you're free looking)
            root.localRotation = Quaternion.Euler(0f, Mathf.DeltaAngle(view, bodyYaw), 0f);
            float camYaw = pc.head != null ? pc.head.eulerAngles.y : view;
            lookYaw = Mathf.DeltaAngle(bodyYaw, camYaw);
        }
        bool bodyInit;
        const float MaxBodyTurn = 320f, BodyTurnAccel = 1400f;   // how fast the body can turn to follow the view (°/s), and pick that up (°/s²)
        float bodyTurnVel;
        // Leaning: each of the waist (spine) and chest bends this far at a full lean (rad) - together
        // that carries the eyes out ~0.3 model units (the controller's 0.25 blocks) and down ~0.07;
        // the head tilts back by this share of one bend, leaving it ~10° over like the view.
        const float LeanBend = 0.29f, LeanHeadBack = 1.25f;
        // ...and each arm swings out by this share of the body's whole tilt: the low one past hanging
        // straight down, the high one about half way to it
        const float LeanArmOut = 1.15f, LeanArmOutHigh = 0.5f;
        float leanAmt;
        float proneTurned;   // how far the body turned round on the floor this frame (degrees, + to the right)
        float lieHold;       // 0 the held torch along the hand (standing) .. 1 standing straight up out of the fist (lying down)

        // The body is slid across (never up or down: the feet stay on the floor) so its eyes are
        // where the camera is - so in first person you look out from its face and see your own
        // arms and legs below, whether standing, crouched or lying.
        void KeepEyesAtCamera()
        {
            if (pc.head == null) return;
            Vector3 eye = head.TransformPoint(new Vector3(0f, 0.12f, 0.02f));   // (near the head's middle: turning it doesn't slide the body)
            // (slid to where the camera would be without a lean, with the body not yet bent - so leaning
            // never slides the body, or moves the legs: it only bends it over, just below)
            Vector3 unleaned = pc.head.position - pc.transform.TransformVector(pc.LeanShift);
            Vector3 d = transform.InverseTransformVector(unleaned - eye);
            d.y = 0f;
            Vector3 p = root.localPosition + d;
            p.y = 0f;
            // hanging from a ledge: not slid by the eyes - the feet are placed (HangIn toward the wall from
            // the controller's spot, which keeps its collision a body's radius off it) and the body tilts in
            // toward the ledge from there; the first-person view follows the body's eyes (EyeOffset)
            hangIn = Mathf.MoveTowards(hangIn, (mode == Mode.Hang && pc.JumpWindup <= 0f) || (mode == Mode.Mantle && pc.MantlePose < 0.5f) ? 1f : 0f, 4f * Time.deltaTime);   // (not while still on the ground getting ready to jump up)   // (and while hauling up from a hang: let go of once over the top)
            if (hangIn > 0f)
            {
                Vector3 at = transform.InverseTransformDirection(Quaternion.Euler(0f, pc.WallYaw, 0f) * Vector3.forward) * HangIn;
                at.y = 0f;
                p = Vector3.Lerp(p, at, hangIn);
            }
            root.localPosition = Vector3.ClampMagnitude(p, 1.2f);
            // climbing up out of a hang: the feet placed from the edge (ClimbOverPose), whatever the eyes
            if ((mode == Mode.Mantle && pc.ClimbingOver) || (mode == Mode.Hang && pc.HangPeek > 0f))
            {
                Vector3 feet = pc.MantleEdge + Quaternion.Euler(0f, pc.WallYaw, 0f) * Vector3.forward * (climbRootAlong * Scale);
                Vector3 q = transform.InverseTransformPoint(feet); q.y = 0f;
                root.localPosition = Vector3.ClampMagnitude(q, 2.5f);
            }
            // leaning (the controller's lean keys): bent over at the waist and the chest, the head tilted
            // back part way so it stays nearer level (+lean is to the right; +z tips the top to the left).
            // Added on top of the posed joints after the slide above, so the hips and legs stay put.
            float leanTo = mode == Mode.Lying || mode == Mode.Hover ? 0f : pc.Lean;
            leanAmt = Mathf.MoveTowards(leanAmt, leanTo, 10f * Time.deltaTime);
            if (leanAmt != 0f)
            {
                float bend = -leanAmt * LeanBend * Mathf.Rad2Deg;
                spine.localRotation *= Quaternion.AngleAxis(bend, Vector3.forward);
                chest.localRotation *= Quaternion.AngleAxis(bend, Vector3.forward);
                head.localRotation *= Quaternion.AngleAxis(-bend * LeanHeadBack, Vector3.forward);
                // the arms swing out from the body so they don't sink into it: the arm on the side
                // you lean to (side -1 is the character's right) back past hanging straight down, clear
                // of the hips; the other one about half way back toward hanging down
                float tilt = Mathf.Abs(leanAmt) * 2f * LeanBend * Mathf.Rad2Deg;
                foreach (var a in arms)
                {
                    bool downhill = a.side == -Mathf.Sign(leanAmt);
                    float outward = tilt * (downhill ? LeanArmOut : LeanArmOutHigh);
                    a.shoulder.localRotation *= Quaternion.AngleAxis(-a.side * outward, Vector3.forward);
                }
            }
            // what's left over - mostly up and down: the bob of each step, the dip of a crouch, getting
            // down and up through hands and knees - is how far the body's eyes are from the camera;
            // the first-person view is drawn from there (ThirdPersonView), so it moves with the body
            Vector3 off = head.TransformPoint(new Vector3(0f, 0.12f, 0.02f)) - pc.head.position;
            EyeOffset = Vector3.Lerp(EyeOffset, Vector3.ClampMagnitude(off, 0.6f), 1f - Mathf.Exp(-Time.deltaTime * 20f));
        }

        /// <summary>From the camera to the body's eyes right now (world), for the first-person view to follow.</summary>
        public static Vector3 EyeOffset { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetEyeOffset() => EyeOffset = Vector3.zero;

        // On hands and knees, half way between lying and crouching: thighs straight down to the knees,
        // shins along the floor, arms straight down to the floor, head up looking ahead.
        const float KneelFor = 1.6f;   // (getting down onto the floor, or up off it: 0.4 s straight through hands and knees until 2026-10-22 21:25, then 1.0 until 21:55 - it read as sped up)
        bool kneelDown;
        float fitY;   // the body's height as drawn, eased while getting down or up
        readonly float[] kneelFrom = new float[(int)P.Count], kHalf = new float[(int)P.Count], kHands = new float[(int)P.Count], kLow = new float[(int)P.Count];

        // Getting down onto the floor (or up off it, the same backwards), through four poses in turn:
        // from where you were (the crouch), down onto one knee - the other foot planted, a hand reaching
        // for the floor - then onto hands and knees, then lowering on bending arms with the legs
        // sliding back, then lying as the floor fits you. prog 0 .. 1 over KneelFor.
        void GetDownUp(float prog)
        {
            HalfKneel(kHalf); Kneel(kHands); Lowering(kLow);
            // down: from, half kneel, hands and knees, lowering, the lying pose; up: the other way, ending in the crouch
            float[][] keys = kneelDown ? new[] { kneelFrom, kHalf, kHands, kLow, tgt } : new[] { kneelFrom, kLow, kHands, kHalf, tgt };
            float[] at = kneelDown ? new[] { 0f, 0.28f, 0.5f, 0.75f, 1f } : new[] { 0f, 0.25f, 0.5f, 0.72f, 1f };
            prog = Mathf.Clamp01(prog);
            int k = 0;
            while (k < 3 && prog > at[k + 1]) k++;
            float raw = (prog - at[k]) / (at[k + 1] - at[k]);
            float w = Mathf.SmoothStep(0f, 1f, raw);
            float endHip = kneelDown ? ProneHip : Mathf.Max(0.3f, tgt[(int)P.BodyY] + tgt[(int)P.PelvisH] * Mathf.Cos(tgt[(int)P.BodyRx]));
            float[] A = keys[k], B = keys[k + 1];
            for (int i = 0; i < tgt.Length; i++) tgt[i] = Mathf.Lerp(A[i], B[i], w);
            // the legs lead the body as it rises (and so follow it going down - the same backwards), by where
            // the thigh and foot point in the world (the body's own turn is behind them), folded up while they
            // move: a leg coming forward to plant its foot lifts before the body turns upright over it,
            // rather than swinging down under it on the way
            float wl = Mathf.SmoothStep(0f, 1f, raw);
            float rx = tgt[(int)P.BodyRx];
            kneelStep = null;
            foreach (int h in new[] { (int)P.RH, (int)P.LH })
            {
                int kn = h + 3, an = h + 4, hz = h + 2;   // (RK / RA / RHz follow RH in P; the same for the left)
                float hwA = A[(int)P.BodyRx] + A[h], hwB = B[(int)P.BodyRx] + B[h];
                float hw = Mathf.Lerp(hwA, hwB, wl), kk = Mathf.Lerp(A[kn], B[kn], wl);
                float aw = Mathf.Lerp(hwA + A[kn] + A[an], hwB + B[kn] + B[an], wl);
                // (only the leg that moves the most folds - the other stays down)
                int o = h == (int)P.RH ? (int)P.LH : (int)P.RH;
                bool stepping = Mathf.Abs(hwB - hwA) > Mathf.Abs(B[(int)P.BodyRx] + B[o] - A[(int)P.BodyRx] - A[o]) + 0.3f;   // (a leg clearly stepping on its own, not both moving together)
                float fold = stepping ? 0.9f * Mathf.Sin(Mathf.PI * wl) * Mathf.Min(1f, Mathf.Abs(hwB - hwA)) : 0f;
                if (stepping && wl > 0f && wl < 1f) kneelStep = h == (int)P.RH ? RL : LL;
                tgt[h] = hw - rx; tgt[kn] = kk + fold; tgt[an] = aw - (hw + kk + fold); tgt[hz] = Mathf.Lerp(A[hz], B[hz], wl);
            }
            // and the hips' height blended between the poses' own heights, so they only ever go one way
            // (fitting the body's lowest point to the floor instead let a leg part way through lift it: a hop)
            float[] hips = kneelDown ? new[] { kneelHip0, HalfHip, KneelHip, LowHip, endHip } : new[] { kneelHip0, LowHip, KneelHip, HalfHip, endHip };
            kneelHip = Mathf.Lerp(hips[k], hips[k + 1], w);
        }
        float kneelHip0, kneelHip, kneelCap = float.MaxValue;
        Leg kneelStep;   // the leg part way through its step, getting down or up (null: none)
        readonly Dictionary<Mode, float> hipOf = new Dictionary<Mode, float>();   // hips' height standing / crouching, last seen

        // a leg in the floor bends further at the knee (the foot keeping its angle) just enough to clear it
        void FoldClear(Leg lg)
        {
            int K = lg == RL ? (int)P.RK : (int)P.LK;
            float k0 = cur[K], a0 = cur[K + 1];
            float Set(float v) { lg.knee.localRotation = XYZ(k0 + v, 0f, 0f); lg.ankle.localRotation = XYZ(a0 - v, 0f, cur[K + 2]); return Lowest(lg.thigh, lg.shin, lg.foot); }
            if (Set(0f) >= -0.015f) { Set(0f); return; }
            float lo = 0f, hi = 1.6f;
            if (Set(hi) < 0f) return;
            for (int i = 0; i < 14; i++) { float mid = (lo + hi) / 2f; if (Set(mid) < 0f) lo = mid; else hi = mid; }
            Set(hi);
        }
        const float HalfHip = 0.55f, KneelHip = 0.51f, LowHip = 0.24f, ProneHip = 0.13f;   // (each pose's hips above the floor)

        // Down on one knee: the right knee on the floor, its shin back along it; the left foot planted
        // ahead, thigh level; leaning in a little, the right hand reaching down for the floor, the left on
        // the knee; looking ahead.
        void HalfKneel(float[] p)
        {
            Rest(p);
            const float tip = 0.2f;
            p[(int)P.BodyRx] = tip;
            p[(int)P.PelvisH] = 0.55f / Mathf.Cos(tip);               // hips a thigh's length (and a knee) up
            p[(int)P.RH] = -0.1f; p[(int)P.RK] = 1.5f; p[(int)P.RA] = 1.35f;           // (the side +1 leg) knee down, shin back
            p[(int)P.LH] = -1.7f; p[(int)P.LK] = 1.8f; p[(int)P.LA] = -(tip - 1.7f + 1.8f);   // foot planted ahead, flat - knee up, shin tipped back, so the foot sits only ~0.36 ahead of the hips (0.68 before 21:58), on the floor at the down knee's hip height
            p[(int)P.RHz] = -0.06f; p[(int)P.LHz] = 0.04f;
            p[(int)P.Spine] = 0.25f; p[(int)P.Chest] = 0.1f; p[(int)P.Neck] = -0.3f; p[(int)P.HeadX] = -0.3f;
            p[(int)P.RSx] = -0.9f; p[(int)P.RE] = -0.3f; p[(int)P.RSz] = -0.1f; p[(int)P.RWx] = -0.6f;   // reaching for the floor
            p[(int)P.LSx] = -0.6f; p[(int)P.LE] = -0.9f; p[(int)P.LSz] = 0.12f;                          // on the knee
            p[(int)P.Curl] = 0.6f;
        }

        // Lowering from hands and knees: the arms bending as the chest goes down, the knees straightening
        // as the legs slide back, the head still up.
        void Lowering(float[] p)
        {
            Rest(p);
            p[(int)P.BodyRx] = 1.47f; p[(int)P.BodyY] = 0.14f; p[(int)P.BodyZ] = -0.9f;
            p[(int)P.RH] = -0.8f; p[(int)P.LH] = -0.8f; p[(int)P.RK] = 0.9f; p[(int)P.LK] = 0.9f;
            p[(int)P.RA] = 1.35f; p[(int)P.LA] = 1.35f; p[(int)P.RHz] = -0.08f; p[(int)P.LHz] = 0.08f;
            p[(int)P.Spine] = -0.15f; p[(int)P.Chest] = -0.1f; p[(int)P.Neck] = -0.55f; p[(int)P.HeadX] = -0.5f;
            p[(int)P.RSx] = -1.15f; p[(int)P.LSx] = -1.15f; p[(int)P.RE] = -1.15f; p[(int)P.LE] = -1.15f;
            p[(int)P.RSz] = -0.28f; p[(int)P.LSz] = 0.28f; p[(int)P.RSy] = 0.25f; p[(int)P.LSy] = -0.25f;
            p[(int)P.RWy] = 0.9f; p[(int)P.LWy] = -0.9f; p[(int)P.RWx] = -0.5f; p[(int)P.LWx] = -0.5f;
            p[(int)P.Curl] = 0.3f;
        }
        void Kneel(float[] p)
        {
            Rest(p);
            const float tip = 1.35f;                 // the body tipped forward, the chest a little up
            p[(int)P.BodyRx] = tip;
            p[(int)P.BodyY] = 0.3f;                  // hips a thigh's length up (knees on the floor)
            p[(int)P.BodyZ] = -0.95f;                // over where you are
            p[(int)P.RH] = -tip; p[(int)P.LH] = -tip;               // thighs straight down
            p[(int)P.RK] = Mathf.PI / 2f; p[(int)P.LK] = Mathf.PI / 2f;   // shins back along the floor
            p[(int)P.RA] = 1.35f; p[(int)P.LA] = 1.35f;             // tops of the feet on the floor
            p[(int)P.RHz] = -0.08f; p[(int)P.LHz] = 0.08f;
            p[(int)P.RSx] = -tip; p[(int)P.LSx] = -tip;             // arms straight down
            p[(int)P.RSz] = -0.12f; p[(int)P.LSz] = 0.12f;
            p[(int)P.RE] = -0.05f; p[(int)P.LE] = -0.05f;
            p[(int)P.RWx] = -1.4f; p[(int)P.LWx] = -1.4f;           // hands turned forward along the floor
            p[(int)P.Curl] = 2f;                                     // (knuckled under)
            p[(int)P.Neck] = -0.5f; p[(int)P.HeadX] = -0.45f;
        }

        // ---------------------------------------------------------------- walking / crouching

        // Walking, and running when you go fast. The stride is chosen from your speed the way a person
        // would: a steady number of steps a second (more the faster you go) and each foot on the ground
        // for part of its cycle - half while walking, under a third while running, with a moment
        // in the air between steps. The foot on the ground is carried back at exactly your speed;
        // a long stride is limited by the legs' reach, and only then do the steps quicken.
        // Soft knee (2026-10-23 02:25, user: "I don't like the snap on the knee but I like the rest"): reaching for a foot
        // further than the leg goes, the knee used to straighten at up to 24 rad/s and lock dead straight - a snap at each
        // heel strike and again at toe-off. Now the last WalkSoft of the reach is eased (LegIK's soft), so it glides into
        // and out of nearly straight (traced in the preview: no lock, the fastest left is the swing itself, ~13 rad/s, smooth).
        const float WalkSoft = 0.1f;
        void Walk(bool crouch, float dist)
        {
            Vector2 d = lastDir;
            float speed = new Vector2(smoothVel.x, smoothVel.z).magnitude / Scale;   // model units per second
            float lat = Mathf.Abs(d.x);
            float run = crouch ? 0f : Mathf.SmoothStep(0f, 1f, (speed - 2.2f) / 1.8f) * (1f - 0.6f * lat);
            float beta = Mathf.Lerp(0.5f, 0.3f, run);                                  // share of a leg's cycle on the ground
            float cadence = crouch ? Mathf.Clamp(1.3f + 0.3f * speed, 1.4f, 2.4f) : Mathf.Clamp(1.5f + 0.3f * speed, 1.6f, 3.2f);   // steps a second
            float S = speed * beta / cadence;                                          // half the foot's sweep along the ground
            S = Mathf.Min(S, crouch ? 0.42f : 0.45f) * (1f - 0.45f * lat);            // (sideways: shorter, and feet set wider)
            float Se = S * moveAmt;
            float outward = lat * Mathf.Max(0f, Se - 0.02f);
            // a whole cycle (a step with each foot) carries the planted foot back 2·S in beta of it
            walkCycle = Mathf.Repeat(walkCycle + dist * beta / (2f * Mathf.Max(Se, 0.06f)), 1f);
            float cR = walkCycle, cL = Mathf.Repeat(walkCycle + 0.5f, 1f);
            float uR = Warp(cR, beta), uL = Warp(cL, beta);   // 0..1 swinging, 1..2 on the ground
            bool rPlanted = uR >= 1f, lPlanted = uL >= 1f;
            if (moveAmt > 0.2f && ((rPlanted && !wasRPlanted) || (lPlanted && !wasLPlanted))) Footfalls++;   // (a foot coming down - GameSounds' Footsteps)
            wasRPlanted = rPlanted; wasLPlanted = lPlanted;
            float stanceS = rPlanted ? uR - 1f : lPlanted ? uL - 1f : 0f;
            bool flying = !rPlanted && !lPlanted;
            float flightS = flying ? Mathf.Repeat(walkCycle, 0.5f) / Mathf.Max(0.01f, 0.5f - beta) : 0f;
            float stanceArc = (flying ? 0f : Mathf.Sin(Mathf.PI * stanceS)) * moveAmt;

            // hip height: walking, a smooth rise over the planted foot with no dip at landing (no stomp);
            // running, it sinks a little as the foot takes the weight and lifts in the air between steps
            float Hh;
            if (crouch) Hh = 0.5f + 0.025f * moveAmt * Sin2(Mathf.PI * stanceS);
            else
            {
                float Hc = Mathf.Sqrt(0.862f * 0.862f - Se * Se);
                float walkH = flying ? Hc : Hc + Mathf.Min(0.07f, 0.865f - Hc) * Sin2(Mathf.PI * stanceS);
                float runH = flying ? Hc + 0.04f * Mathf.Sin(Mathf.PI * flightS) : Hc - 0.05f * Mathf.Sin(Mathf.PI * stanceS);
                Hh = Mathf.Lerp(walkH, runH, run);
            }
            Hh -= stepDip;   // (just stepped up, or landed: the knees taking it)
            float clearAmt = (crouch ? 0.06f : Mathf.Lerp(0.1f, 0.22f, run)) * moveAmt;
            tgt[(int)P.PelvisH] = Hh + FootH;

            for (int i = 0; i < 2; i++)
            {
                bool right = i == 0;
                float u = right ? uR : uL, s = right ? 1f : -1f;
                float lift = u < 1f ? clearAmt * Sin2(Mathf.PI * Mathf.Pow(u, 0.8f)) : 0f;
                float along = PathB(u, Se, beta);
                float x = along * d.x - s * outward;
                float z = along * d.y;
                float y = -Hh + lift;
                Leg3(x, y, z, out float h, out float k, out float tilt, WalkSoft);
                // feet flat, but pushing off on the toes when going forward (never into the floor)
                float pitchF = crouch ? 0f : FootPitch(u) * moveAmt * Mathf.Max(0f, d.y) * (1f + 0.3f * run);
                float ankleY = FootH + lift;
                if (FootLow(ankleY, pitchF) < 0f)
                {
                    float lo = 0f, hi = pitchF;
                    for (int it = 0; it < 12; it++) { float mid = (lo + hi) / 2f; if (FootLow(ankleY, mid) < 0f) hi = mid; else lo = mid; }
                    pitchF = lo;
                }
                int H = right ? (int)P.RH : (int)P.LH;
                tgt[H] = h;                                        // RH / LH
                tgt[H + 2] = tilt;                                 // RHz / LHz
                tgt[H + 3] = k;                                    // RK / LK
                tgt[H + 4] = pitchF - (h + k);                     // RA / LA
                tgt[H + 5] = -tilt;                                // RAz / LAz
            }

            // the body around the legs (ph: 90° as the right foot lands, so the arms swing against the legs)
            float ph = 2f * Mathf.PI * (walkCycle - (1f - beta)) + Mathf.PI * 0.5f;
            float w = Mathf.Sin(ph), fwd = d.y * moveAmt;
            float ap = ph - 0.35f, sw = Mathf.Sin(ap) * fwd;
            if (crouch)
            {
                tgt[(int)P.BodyZ] = -0.08f;   // hips back
                tgt[(int)P.Spine] = 0.32f + 0.02f * stanceArc;
                tgt[(int)P.Chest] = 0.12f;
                tgt[(int)P.Neck] = -0.2f;
                tgt[(int)P.HeadX] = -0.18f;
                tgt[(int)P.PelvisY] = 0.04f * w * fwd;
                tgt[(int)P.ChestY] = -0.07f * w * fwd;
                tgt[(int)P.RSx] = -0.35f + 0.12f * sw; tgt[(int)P.LSx] = -0.35f - 0.12f * sw;
                tgt[(int)P.RE] = -0.6f - 0.1f * Mathf.Max(0f, -sw); tgt[(int)P.LE] = -0.6f - 0.1f * Mathf.Max(0f, sw);
                tgt[(int)P.RSz] = -0.06f; tgt[(int)P.LSz] = 0.06f;
            }
            else
            {
                float swing = Mathf.Lerp(0.22f, 0.5f, run);              // running: arms pump further, elbows bent
                tgt[(int)P.PelvisY] = Mathf.Lerp(0.07f, 0.1f, run) * w * fwd;     // hips twist with the stride
                tgt[(int)P.ChestY] = -Mathf.Lerp(0.13f, 0.16f, run) * w * fwd;    // shoulders against them
                tgt[(int)P.RSx] = swing * sw; tgt[(int)P.LSx] = -swing * sw;
                float walkRE = -0.16f * moveAmt - 0.2f * Mathf.Max(0f, -sw), walkLE = -0.16f * moveAmt - 0.2f * Mathf.Max(0f, sw);
                float runRE = -1.3f - 0.2f * Mathf.Max(0f, -sw), runLE = -1.3f - 0.2f * Mathf.Max(0f, sw);
                tgt[(int)P.RE] = Mathf.Lerp(walkRE, runRE, run);
                tgt[(int)P.LE] = Mathf.Lerp(walkLE, runLE, run);
                tgt[(int)P.RSz] = -0.045f * moveAmt; tgt[(int)P.LSz] = 0.045f * moveAmt;
                tgt[(int)P.RWx] = 0.08f * Mathf.Sin(ap - 0.5f) * fwd * (1f - run); tgt[(int)P.LWx] = -0.08f * Mathf.Sin(ap - 0.5f) * fwd * (1f - run);
                tgt[(int)P.Spine] = moveAmt * (d.y >= 0f ? 0.07f : 0.03f) + 0.02f * stanceArc + 0.13f * run * Mathf.Max(0f, d.y);   // (leaning in to a run)
                tgt[(int)P.Chest] = 0.01f * moveAmt + 0.015f * Mathf.Sin(Time.time * 1.6f) * (1f - moveAmt);   // (breathing when still)
                tgt[(int)P.HeadX] = 0.02f * moveAmt - 0.03f * stanceArc - 0.12f * run;                          // (still looking ahead)
            }
            // head stays facing ahead while the body twists under it
            tgt[(int)P.HeadY] = -(tgt[(int)P.PelvisY] + tgt[(int)P.ChestY]) * 0.9f;
        }

        // where a leg is in its step, from its place in the cycle (0..1): 0..1 swinging (the first
        // 1 - beta of the cycle), 1..2 on the ground (the last beta of it)
        static float Warp(float c, float beta) => c < 1f - beta ? c / (1f - beta) : 1f + (c - (1f - beta)) / beta;

        // the foot along its step when the time on the ground (beta of the cycle) and in the air
        // differ: planted, carried back from +S to -S at one steady speed; swinging, brought forward
        // and set down already moving back at that same speed (so it reaches forward a little and
        // paws back as it lands when running)
        static float PathB(float u, float S, float beta)
        {
            if (u >= 1f) return S - 2f * S * (u - 1f);
            float t2 = u * u, t3 = t2 * u, m = -2f * S * (1f - beta) / beta;
            return (2f * t3 - 3f * t2 + 1f) * (-S) + (t3 - 2f * t2 + u) * m + (-2f * t3 + 3f * t2) * S + (t3 - t2) * m;
        }

        // ---------------------------------------------------------------- in the air

        // A jump is one of a few, picked as you leave the ground (never the same one twice running; a
        // running jump is more often a leap); stepping off an edge drops straight into reaching for the
        // ground. Rising, the jump's pose; coming down, the legs reach for the ground and the arms go out
        // for balance; a long fall (still dropping after ~0.45 s) turns into flailing - arms windmilling,
        // legs pedalling at nothing.
        //                                   Spine  Chest  HeadX  RSx    RSz    RE     LSx    LSz    LE     RH     RK     Rfoot  LH     LK     Lfoot
        static readonly int[] AirCh = { (int)P.Spine, (int)P.Chest, (int)P.HeadX, (int)P.RSx, (int)P.RSz, (int)P.RE, (int)P.LSx, (int)P.LSz, (int)P.LE,
                                        (int)P.RH, (int)P.RK, (int)P.RA, (int)P.LH, (int)P.LK, (int)P.LA };   // (the RA / LA slots hold the foot's pitch, toe down +)
        static readonly float[][] JumpPoses =
        {
            new[] { 0.05f, 0f,    0f,    -0.15f, -0.28f, -0.4f,  0.1f,  0.28f, -0.35f, -0.35f, 0.55f, 0.1f,  0.08f, 0.3f,  0.18f },   // right knee up (the old one)
            new[] { 0.05f, 0f,    0f,    0.1f,  -0.28f, -0.35f, -0.15f, 0.28f, -0.4f,  0.08f, 0.3f,  0.18f, -0.35f, 0.55f, 0.1f  },   // left knee up
            new[] { 0.12f, 0.05f, 0.05f, -2.0f, -0.2f,  -0.5f,  -2.0f, 0.2f,  -0.5f,  -0.7f, 1.1f,  0.3f,  -0.7f, 1.1f,  0.3f  },   // tucked, arms flung up
            new[] { 0.15f, 0.03f, 0f,    0.5f,  -0.12f, -0.3f,  -0.6f, 0.12f, -0.5f,  -0.6f, 0.25f, 0f,    0.45f, 0.7f,  0.9f  },   // a leap: right leg reaching ahead, left trailing
            new[] { -0.02f, 0f,   -0.05f, 0.35f, -0.1f, -0.1f,  0.35f, 0.1f,  -0.1f,  -0.1f, 0.25f, 0.5f,  -0.1f, 0.25f, 0.5f  },   // straight up, arms pushed down and back
            new[] { 0.15f, 0.03f, 0f,    -0.6f, -0.12f, -0.5f,  0.5f,  0.12f, -0.3f,  0.45f, 0.7f,  0.9f,  -0.6f, 0.25f, 0f    },   // a leap off the other foot
        };
        static readonly int[] RunJumps = { 0, 1, 3, 5, 3, 5 };
        static readonly float[] LandPose = { 0.08f, 0f, 0.12f, -0.3f, -0.45f, -0.3f, -0.3f, 0.45f, -0.3f, -0.2f, 0.3f, 0f, -0.15f, 0.25f, 0f };   // coming down: reaching for the ground
        static readonly float[] FlailPose = { -0.1f, -0.05f, 0.3f, -2.2f, -0.7f, -0.5f, -2.2f, 0.7f, -0.5f, -0.4f, 0.7f, 0.4f, -0.1f, 0.5f, 0.4f };   // falling: arms up, legs loose
        // The standing jump, redone (2026-10-23, as the preview's stillJumpInto): one arc through the air rather than
        // one pose held - pushing off (legs straight, toes pointed, arms swept up), the knees coming up as you rise to
        // the top (each jump a different way: StillTops), then the legs reaching down for the ground and the arms out
        // for balance as you drop. r: up speed / take-off speed (1 leaving the ground .. 0 at the top .. negative).
        static readonly float[] StillTake = { 0.05f, 0f, 0.05f, -1.4f, -0.15f, -0.25f, -1.4f, 0.15f, -0.25f, 0.05f, 0.05f, 0.5f, 0.05f, 0.05f, 0.5f };
        static readonly float[][] StillTops =
        {
            new[] { 0.15f, 0.05f, 0.1f,  -2.2f, -0.3f,  -0.6f,  -2.2f, 0.3f,  -0.6f,  -0.95f, 1.35f, 0.4f, -0.95f, 1.35f, 0.4f },   // tucked
            new[] { 0.08f, 0.02f, 0.05f, -1.9f, -0.25f, -0.5f,  -1.0f, 0.35f, -0.7f,  -1.05f, 1.25f, 0.3f,  0.15f, 0.45f, 0.5f },   // the side +1 knee up
            new[] { 0.08f, 0.02f, 0.05f, -1.0f, -0.35f, -0.7f,  -1.9f, 0.25f, -0.5f,   0.15f, 0.45f, 0.5f, -1.05f, 1.25f, 0.3f },   // the other knee up
            new[] { 0f,    0f,   -0.05f, -2.7f, -0.2f,  -0.15f, -2.7f, 0.2f,  -0.15f, -0.1f,  0.15f, 0.6f, -0.05f, 0.1f,  0.6f },   // straight up, arms high
        };
        static readonly float[] StillReach = { 0.1f, 0.03f, 0.12f, -0.6f, -0.6f, -0.35f, -0.6f, 0.6f, -0.35f, -0.35f, 0.45f, 0f, -0.25f, 0.35f, 0f };
        int stillTop = -1, lastStillTop = -1;   // which standing jump (-1: not a standing jump)
        int airPose = -1, lastAirPose = -1;   // which jump (-1: stepped off an edge)
        float fallTime;                       // how long you've been dropping
        readonly float[] airTmp = new float[15];

        void StartAir(float vy)
        {
            fallTime = 0f;
            stillTop = -1;
            if (vy < 1f) { airPose = -1; return; }   // (walked off: no jump)
            if (moveAmt <= 0.5f)
            {
                int top;
                do top = Random.Range(0, StillTops.Length); while (top == lastStillTop);
                stillTop = lastStillTop = top; airPose = -1;
                return;
            }
            var pool = RunJumps;
            int pick;
            do pick = pool[Random.Range(0, pool.Length)]; while (pick == lastAirPose);
            airPose = lastAirPose = pick;
        }

        void Air(float vy, float dt)
        {
            fallTime = vy < -0.5f ? fallTime + dt : 0f;
            var jump = airPose >= 0 ? JumpPoses[airPose] : LandPose;
            float down = Mathf.Clamp01(-vy / 6f);                              // 0 rising .. 1 dropping fast
            float flail = Mathf.SmoothStep(0f, 1f, (fallTime - 0.45f) / 0.5f); // long falls only
            float t = Time.time * 7f;
            float v0 = Mathf.Sqrt(2f * pc.jumpHeight * -pc.gravity), rr = vy / Mathf.Max(0.1f, v0);
            float tuck = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((0.85f - rr) / 0.6f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-rr - 0.05f) / 0.45f)));
            float reach = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((-rr - 0.15f) / 0.5f));
            for (int c = 0; c < AirCh.Length; c++)
            {
                float v;
                if (stillTop >= 0) { v = Mathf.Lerp(StillTake[c], StillTops[stillTop][c], tuck); v = Mathf.Lerp(v, StillReach[c], reach); }   // (a standing jump: its arc)
                else v = Mathf.Lerp(jump[c], LandPose[c], down * 0.75f);
                airTmp[c] = Mathf.Lerp(v, FlailPose[c], flail);
            }
            if (flail > 0f)
            {
                // windmilling arms, pedalling legs
                airTmp[3] += 0.6f * flail * Mathf.Sin(t);               airTmp[6] += 0.6f * flail * Mathf.Sin(t + Mathf.PI);
                airTmp[4] -= 0.25f * flail * Mathf.Sin(t * 1.3f);       airTmp[7] += 0.25f * flail * Mathf.Sin(t * 1.3f + 1f);
                airTmp[9] += 0.35f * flail * Mathf.Sin(t * 1.2f);       airTmp[10] += 0.35f * flail * Mathf.Cos(t * 1.2f);
                airTmp[12] += 0.35f * flail * Mathf.Sin(t * 1.2f + Mathf.PI); airTmp[13] += 0.35f * flail * Mathf.Cos(t * 1.2f + Mathf.PI);
                airTmp[0] -= 0.05f * flail * Mathf.Sin(t * 0.6f);
            }
            for (int c = 0; c < AirCh.Length; c++) tgt[AirCh[c]] = airTmp[c];
            // the feet: their pitch, made relative to the shin
            tgt[(int)P.RA] = airTmp[11] - (airTmp[9] + airTmp[10]);
            tgt[(int)P.LA] = airTmp[14] - (airTmp[12] + airTmp[13]);
            // a ledge just ahead you could catch: the arms reach up for it
            float r = pc.LedgeReach;
            if (r > 0f)
            {
                void To(P k, float v) => tgt[(int)k] = Mathf.Lerp(tgt[(int)k], v, r);
                To(P.RSx, -2.9f); To(P.LSx, -2.9f); To(P.RE, -0.25f); To(P.LE, -0.25f); To(P.RSz, -0.15f); To(P.LSz, 0.15f);
                To(P.RWx, 0f); To(P.LWx, 0f); To(P.HeadX, -0.35f);
            }
        }

        // ---------------------------------------------------------------- climbing

        float stepDip;              // how far the hips are held down just now (model units): a step up or a landing
        float airLowVy;             // the fastest you were coming down, this time in the air

        // An arm reaching for a point (forward z, up y from its shoulder, model units): the shoulder's
        // pitch and the elbow's bend that put the hand there, elbow bent down and back; out of reach,
        // straight at it.
        void ArmTo(int sx, int e, float z, float y, float B = 0.3f)   // (B: elbow to the middle of the palm; 0.26 to the wrist)
        {
            const float A = 0.27f;   // (shoulder to elbow)
            float d = Mathf.Clamp(Mathf.Sqrt(z * z + y * y), 0.12f, A + B - 0.002f);
            float k = Mathf.PI - Mathf.Acos(Mathf.Clamp((A * A + B * B - d * d) / (2f * A * B), -1f, 1f));
            float phi = Mathf.Atan2(z, -y);   // (0 straight down, π/2 straight ahead, π straight up)
            float alpha = Mathf.Atan2(B * Mathf.Sin(k), A + B * Mathf.Cos(k));
            tgt[sx] = -(phi - alpha);
            tgt[e] = -k;
        }

        // A leg putting its foot at (forward z, up y) from the hip, the foot flat.
        void LegTo(int h, float z, float y)
        {
            LegIK(z, y, out float hh, out float kk);
            tgt[h] = hh; tgt[h + 3] = kk; tgt[h + 4] = -(hh + kk);
        }

        float ShoulderUp => cur[(int)P.PelvisH] + 0.52f;   // (shoulders above the feet: hips, spine, chest, shoulder pivots)

        // On a ladder or vines: close in against it, hands and feet working up it by turns - right hand
        // with left foot - one cycle every 1.2 blocks climbed (held where it is while you hang on).
        void Climb()
        {
            float ph = pc.ClimbDistance / 1.2f * 2f * Mathf.PI;
            float sn = Mathf.Sin(ph);
            const float Rung = 0.29f;   // (the ladder: a little in front of the body, model units)
            tgt[(int)P.Spine] = 0.06f; tgt[(int)P.Chest] = 0.04f; tgt[(int)P.HeadX] = -0.12f;
            ArmTo((int)P.RSx, (int)P.RE, Rung, 0.33f + 0.2f * sn);
            ArmTo((int)P.LSx, (int)P.LE, Rung, 0.33f - 0.2f * sn);
            tgt[(int)P.RSz] = -0.12f; tgt[(int)P.LSz] = 0.12f;
            float rUp = 0.5f - 0.5f * sn, lUp = 0.5f + 0.5f * sn;   // (each foot up as the other hand reaches)
            LegTo((int)P.RH, 0.17f + 0.06f * rUp, -0.82f + 0.26f * rUp);
            LegTo((int)P.LH, 0.17f + 0.06f * lUp, -0.82f + 0.26f * lUp);
            tgt[(int)P.RHz] = -0.05f; tgt[(int)P.LHz] = 0.05f;
            tgt[(int)P.Curl] = 0.75f;   // (gripping)
        }

        // Climbing up onto a ledge (pc.MantlePose 0 .. 1), picking up exactly where hanging leaves off
        // (the controller moves the body in the same steps):
        //   pull   (0 - 0.3)   hands planted, hauled up till the edge is at the waist; legs scrabbling;
        //                      the body coming upright off its lean back
        //   press  (0.3 - 0.5) leaning in over the edge on straight arms, pushed up till the feet are level
        //                      with the top; both knees drawing up
        //   knees  (0.5 - 0.72) moving forward onto it: the right knee up onto the top, then the left -
        //                      kneeling on it, thighs straight down, shins back along it, hands still on it
        //   kneel  (0.72 - 0.8) kneeling up, the hands coming off the edge
        //   stand  (0.8 - 1)   the right foot forward onto the top, then up onto the feet
        // (Lowering into a hang runs it backwards, so that ends in the hang too.)
        void Mantle()
        {
            if (pc.ClimbingOver) { ClimbOverPose(); return; }
            float t = pc.MantlePose;
            float ledge = (pc.MantleLedgeY - transform.position.y) / Scale;   // the ledge's top above the feet now (model units)
            float feetIn = HangIn * hangIn;
            float fwd = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.3f);           // how far forward over the top (as the controller)
            float wall = (0.32f - 0.68f * fwd - feetIn) / Scale;              // the edge ahead of the feet (behind them once over)
            MantlePose(t, Time.time, out float tilt, out float spine, out float chest, out float head, out float pelvis, out float armsOn,
                       out float rh, out float rk, out float ra, out float lh, out float lk, out float la);
            tgt[(int)P.BodyRx] = tilt; tgt[(int)P.Spine] = spine; tgt[(int)P.Chest] = chest; tgt[(int)P.HeadX] = head;
            tgt[(int)P.PelvisH] = pelvis;
            HandsOnEdge(wall, ledge, tilt, 0f, 0f);
            if (armsOn < 1f)
            {
                foreach (int k in new[] { (int)P.RSx, (int)P.RE, (int)P.RWx, (int)P.RWy, (int)P.LSx, (int)P.LE, (int)P.LWx, (int)P.LWy })
                    tgt[k] *= armsOn;
                tgt[(int)P.Curl] = 1f - armsOn;   // (relaxing again)
            }
            tgt[(int)P.RH] = rh; tgt[(int)P.RK] = rk; tgt[(int)P.RA] = ra;
            tgt[(int)P.LH] = lh; tgt[(int)P.LK] = lk; tgt[(int)P.LA] = la;
        }

        // Climbing up out of a hang (ClimbOver): the body placed from the edge (pc.MantleEdge) - its feet put
        // there in KeepEyesAtCamera (climbRootAlong) and BodyY here - the hands planted on the edge and then the
        // top by IK, the legs hanging down the wall with each thigh lifted back over the edge only as far as
        // the hips have gone past it (so it rests on the corner, never in it)
        float climbRootAlong;
        void ClimbOverPose() => ClimbOverPose(pc.MantlePose, 1f);
        void ClimbOverPose(float t, float kickAmt)   // (kickAmt: how hard the feet scrabble at the wall - less just holding yourself up to look)
        {
            ClimbOver.Pose(t, out float hz, out float hy, out float th, out float sp, out float ch, out float nk, out float hd);
            float rootAlong = hz - 0.95f * Mathf.Sin(th), rootUp = hy - 0.95f * Mathf.Cos(th);
            climbRootAlong = rootAlong;
            tgt[(int)P.BodyY] = (pc.MantleEdge.y + rootUp * Scale - transform.position.y) / Scale; tgt[(int)P.BodyZ] = 0f;
            tgt[(int)P.BodyRx] = th; tgt[(int)P.Spine] = sp; tgt[(int)P.Chest] = ch; tgt[(int)P.Neck] = nk; tgt[(int)P.HeadX] = hd;
            // legs: the least angle (from straight down toward straight back) at which the thigh clears the corner
            float cz = -hz, cy = -hy, legW = Mathf.PI / 2f;
            for (float w = 0.05f; w <= Mathf.PI / 2f; w += 0.02f)
                if (-cz * Mathf.Sin(w) - cy * Mathf.Cos(w) > 0.95f || cz * Mathf.Cos(w) - cy * Mathf.Sin(w) >= 0.1f) { legW = w; break; }
            float kick = t < 0.45f ? kickAmt * Mathf.Sin(UnityEngine.Time.time * 9f) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t / 0.45f)) : 0f;
            float flat = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, (t - 0.62f) / 0.23f));
            for (int i = 0; i < 2; i++)
            {
                float sd = i == 0 ? 1f : -1f;
                int H = i == 0 ? (int)P.RH : (int)P.LH;
                float w0 = legW + 0.06f * sd * kick, kn = (0.3f + 0.25f * sd * kick) * (1f - flat) + 0.05f * flat;
                tgt[H] = w0 - th; tgt[H + 3] = kn; tgt[H + 4] = (0.35f - (w0 - th + kn)) * (1f - flat) + 1.35f * flat; tgt[H + 2] = -0.06f * sd;
            }
            // hands: wrists on the edge, then the top (half a palm up), bent flat, palms down
            for (int i = 0; i < 2; i++)
            {
                ClimbOver.Hand(t, i == 0 ? 0f : 0.04f, out float along, out float lift);
                HandAt(i == 0, along + 0.01f - rootAlong, 0.02f + lift - rootUp, th);
            }
            tgt[(int)P.RSz] = -0.12f; tgt[(int)P.LSz] = 0.12f;
            tgt[(int)P.Curl] = 0f; tgt[(int)P.Thumb] = 0f;
            // settling: the arms into the lying pose's (Lying)
            float sf = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, (t - 0.85f) / 0.15f));
            if (sf > 0f)
            {
                void To(P k, float v) => tgt[(int)k] = Mathf.Lerp(tgt[(int)k], v, sf);
                To(P.RSx, -1.12f); To(P.LSx, -1.12f); To(P.RSz, -0.35f); To(P.LSz, 0.35f); To(P.RSy, 0.4f); To(P.LSy, -0.4f);
                To(P.RE, -1.57f); To(P.LE, -1.57f); To(P.RWx, 0f); To(P.LWx, 0f); To(P.RWy, 1.16f); To(P.LWy, -1.16f);
            }
        }
        // one wrist to (z forward, y up) from the feet of a body tipped by bodyTilt - the shoulder found up the
        // bent back (hips, spine, chest) - the hand bent flat, palm down
        void HandAt(bool right, float z, float y, float bodyTilt)
        {
            float sp = tgt[(int)P.Spine], ch = tgt[(int)P.Chest], tilt = bodyTilt + sp + ch, a1 = bodyTilt + sp;
            float pel = tgt[(int)P.PelvisH] + 0.1f;
            float shZ = pel * Mathf.Sin(bodyTilt) + 0.17f * Mathf.Sin(a1) + 0.25f * Mathf.Sin(tilt);
            float shY = pel * Mathf.Cos(bodyTilt) + 0.17f * Mathf.Cos(a1) + 0.25f * Mathf.Cos(tilt);
            float vz = z - shZ, vy = y - shY, dist = Mathf.Sqrt(vz * vz + vy * vy), phi = Mathf.Atan2(vz, -vy) + tilt;
            int sx = right ? (int)P.RSx : (int)P.LSx, e = right ? (int)P.RE : (int)P.LE;
            ArmTo(sx, e, dist * Mathf.Sin(phi), -dist * Mathf.Cos(phi), 0.26f);
            tgt[right ? (int)P.RWy : (int)P.LWy] = right ? 1.57f : -1.57f;
            tgt[right ? (int)P.RWx : (int)P.LWx] = -Mathf.PI / 2f - (tilt + tgt[sx] + tgt[e]);
        }

        // The climb-up's body and legs at t (hips, knees, ankles as joint angles; pelvis = hip height
        // along the tipped body). (The preview page has a copy of this: keep them the same.)
        static void MantlePose(float t, float time, out float tilt, out float spine, out float chest, out float head, out float pelvis, out float armsOn,
                               out float rh, out float rk, out float ra, out float lh, out float lk, out float la)
        {
            const float KneelTilt = 0.25f, Kneel = 0.53f;   // kneeling on the top: leaning in a little; the hips a thigh (and a knee) up
            const float FootDown = 1.35f;                   // (the tops of the feet along the top, as kneeling on the floor)
            pelvis = 0.95f; armsOn = 1f;
            float kick = Mathf.Sin(time * 9f);
            if (t < 0.3f)
            {
                float a = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                tilt = Mathf.Lerp(HangTilt, 0.05f, a); spine = Mathf.Lerp(0.02f, 0.06f, a); chest = 0.03f * a; head = Mathf.Lerp(-0.3f, -0.1f, a);
                rh = Mathf.Lerp(-0.04f, -0.25f, a) + 0.12f * a * kick; rk = Mathf.Lerp(0.15f, 0.7f, a) + 0.15f * a * kick;   // (scrabbling at the wall)
                lh = Mathf.Lerp(-0.06f, -0.15f, a) - 0.12f * a * kick; lk = Mathf.Lerp(0.2f, 0.55f, a) - 0.15f * a * kick;
                ra = 0.45f - (rh + rk); la = 0.45f - (lh + lk);
            }
            else if (t < 0.5f)
            {
                float b = Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.2f);
                tilt = Mathf.Lerp(0.05f, 0.45f, b); spine = Mathf.Lerp(0.06f, 0.15f, b); chest = Mathf.Lerp(0.03f, 0.06f, b); head = Mathf.Lerp(-0.1f, 0.2f, b);
                rh = Mathf.Lerp(-0.25f, -0.9f, b); rk = Mathf.Lerp(0.7f, 1.4f, b);
                lh = Mathf.Lerp(-0.15f, -0.6f, b); lk = Mathf.Lerp(0.55f, 1.1f, b);
                ra = 0.4f - (rh + rk); la = 0.4f - (lh + lk);
            }
            else if (t < 0.72f)
            {
                float c = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.22f);
                float cr = Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.12f), cl = Mathf.SmoothStep(0f, 1f, (t - 0.6f) / 0.12f);   // (right knee, then left)
                tilt = Mathf.Lerp(0.45f, KneelTilt, c); spine = Mathf.Lerp(0.15f, 0.08f, c); chest = Mathf.Lerp(0.06f, 0.03f, c); head = Mathf.Lerp(0.2f, 0f, c);
                pelvis = Mathf.Lerp(0.95f, Kneel / Mathf.Cos(KneelTilt), c);
                rh = Mathf.Lerp(-0.9f, -tilt, cr); rk = Mathf.Lerp(1.4f, Mathf.PI / 2f, cr);
                lh = Mathf.Lerp(-0.6f, -tilt, cl); lk = Mathf.Lerp(1.1f, Mathf.PI / 2f, cl);
                ra = Mathf.Lerp(0.4f - (-0.9f + 1.4f), FootDown, cr); la = Mathf.Lerp(0.4f - (-0.6f + 1.1f), FootDown, cl);
            }
            else if (t < 0.8f)
            {
                float k = Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.08f);
                tilt = Mathf.Lerp(KneelTilt, 0.1f, k); spine = Mathf.Lerp(0.08f, 0.04f, k); chest = 0.03f * (1f - k); head = 0f;
                pelvis = Kneel / Mathf.Cos(tilt);
                rh = -tilt; rk = Mathf.PI / 2f; lh = -tilt; lk = Mathf.PI / 2f; ra = FootDown; la = FootDown;
                armsOn = 1f - k;
            }
            else
            {
                // the right foot forward onto the top (a lunge), then up
                float e = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.1f), f = Mathf.SmoothStep(0f, 1f, (t - 0.9f) / 0.1f);
                tilt = Mathf.Lerp(0.1f, 0f, f); spine = Mathf.Lerp(0.04f, 0.12f, e) * (1f - f) + 0.04f * f; chest = 0f; head = 0f;
                float kneelP = Kneel / Mathf.Cos(0.1f);
                pelvis = Mathf.Lerp(Mathf.Lerp(kneelP, 0.56f, e), 0.95f, f);
                rh = Mathf.Lerp(Mathf.Lerp(-0.1f, -1.45f, e), 0f, f); rk = Mathf.Lerp(Mathf.Lerp(Mathf.PI / 2f, 1.45f, e), 0f, f);
                ra = Mathf.Lerp(Mathf.Lerp(FootDown, -(rh + rk), e), 0f, f);
                lh = Mathf.Lerp(-0.1f, 0f, f); lk = Mathf.Lerp(Mathf.PI / 2f, 0f, f); la = Mathf.Lerp(FootDown, 0f, f);
                armsOn = 0f;
            }
        }

        // Both hands planted flat on a ledge's edge: the wrists just past the edge and just above its top
        // (half the palm's thickness, so the palms sit on it), turned palm-forward and bent just so far
        // that the hands lie level; the arms reach them by IK from the shoulders of a body tipped by
        // bodyTilt about its feet. wall / ledge: the edge ahead of / above the feet (model units).
        // liftR / liftL raise a hand off it (shuffling along).
        // flat: 1 the hands planted flat on the top; toward 0 (just catching it) they come up straight
        // along the arms, a little off the wall's face and below its top, so they don't go into the block.
        void HandsOnEdge(float wall, float ledge, float bodyTilt, float liftR, float liftL, float flat = 1f)
        {
            float tilt = bodyTilt + tgt[(int)P.Spine] + tgt[(int)P.Chest];
            float shZ = ShoulderUp * Mathf.Sin(bodyTilt), shY = ShoulderUp * Mathf.Cos(bodyTilt);
            for (int i = 0; i < 2; i++)
            {
                float vz = wall + Mathf.Lerp(-0.08f, 0.01f, flat) - shZ, vy = ledge + Mathf.Lerp(-0.14f, 0.02f, flat) + (i == 0 ? liftR : liftL) - shY;
                float dist = Mathf.Sqrt(vz * vz + vy * vy), phi = Mathf.Atan2(vz, -vy) + tilt;   // (into the tipped chest's frame)
                if (i == 0) ArmTo((int)P.RSx, (int)P.RE, dist * Mathf.Sin(phi), -dist * Mathf.Cos(phi), 0.26f);
                else ArmTo((int)P.LSx, (int)P.LE, dist * Mathf.Sin(phi), -dist * Mathf.Cos(phi), 0.26f);
            }
            tgt[(int)P.RSz] = -0.1f; tgt[(int)P.LSz] = 0.1f;
            tgt[(int)P.RWy] = 1.57f * flat; tgt[(int)P.LWy] = -1.57f * flat;
            tgt[(int)P.RWx] = flat * (-Mathf.PI * 0.5f - (tilt + tgt[(int)P.RSx] + tgt[(int)P.RE]));
            tgt[(int)P.LWx] = flat * (-Mathf.PI * 0.5f - (tilt + tgt[(int)P.LSx] + tgt[(int)P.LE]));
            tgt[(int)P.Curl] = 0f; tgt[(int)P.Thumb] = 0f;
        }

        // Hanging from a ledge by the hands: arms up, almost straight, hands on its top; the body close
        // in to the wall, legs dangling and swaying a little, toes down. Shuffling along it, the hands
        // take turns (lifting and reaching out that way) and the legs swing.
        const float HangIn = 0.18f;   // (blocks: how far in from the controller's spot the feet hang - toes at the wall)
        const float HangTilt = -0.1f; // (the whole body tipped about the feet, rad: negative leans the top back off the wall, so the feet are in and the chest out)
        float hangIn;
        // Getting ready to jump up to a ledge (pc.JumpWindup 0 .. 1, before the feet leave the ground): down
        // into a dip with the arms curling up - elbows bent and out to the sides, hands drawn up by the
        // shoulders, clear of the wall he's close to - ready to reach up for the edge once he's in the air
        // (JumpReach, in Hang). (Until 22:55 the arms swung back and then up over the head before take-off.)
        void Windup(float u)
        {
            float dip = 0.22f * Mathf.Sin(Mathf.PI * u);
            float c = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.1f) / 0.7f)), up = Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, (u - 0.5f) / 0.5f));
            float a = Mathf.Acos(Mathf.Clamp(1f - dip / (Thigh + Shin), -1f, 1f));   // (knees bent just enough to lower the hips by dip)
            tgt[(int)P.BodyY] = -dip;
            tgt[(int)P.RH] = -a; tgt[(int)P.RK] = 2f * a; tgt[(int)P.RA] = -a;
            tgt[(int)P.LH] = -a; tgt[(int)P.LK] = 2f * a; tgt[(int)P.LA] = -a;
            tgt[(int)P.Spine] = 0.15f * Mathf.Sin(Mathf.PI * u); tgt[(int)P.HeadX] = -0.35f - 0.2f * up;
            CurlArms(tgt, c);
        }
        static void CurlArms(float[] p, float c)
        {
            p[(int)P.RSx] = p[(int)P.LSx] = 0.05f * c; p[(int)P.RE] = p[(int)P.LE] = -2.35f * c;
            p[(int)P.RSz] = -0.3f * c; p[(int)P.LSz] = 0.3f * c; p[(int)P.RWx] = p[(int)P.LWx] = -0.3f * c;
            p[(int)P.Curl] = 0.3f + 0.4f * c;
        }
        static readonly int[] ArmChannels = { (int)P.RSx, (int)P.RSy, (int)P.RSz, (int)P.RE, (int)P.RWx, (int)P.RWy, (int)P.LSx, (int)P.LSy, (int)P.LSz, (int)P.LE, (int)P.LWx, (int)P.LWy, (int)P.Curl };
        readonly float[] curled = new float[(int)P.Count], reachUp = new float[(int)P.Count];
        int reachFrame = -1;
        float reachT = -1f;   // since leaving the ground jumping up to a ledge (-1: not)
        const float ReachFor = PlayerController.JumpRiseTime;   // (how long the rise into the hang takes; 0.37 until 23:40, when the controller moved you at 4 blocks/s)

        // jumping up to a ledge, in the air: the curled arms reach up along the wall first, then over onto the
        // top into the hang's hold
        void JumpReach()
        {
            if (reachT < 0f) return;
            float r = reachT / ReachFor;
            if (r >= 1f) return;
            Rest(curled); CurlArms(curled, 1f);
            System.Array.Copy(curled, reachUp, curled.Length);
            reachUp[(int)P.RSx] = reachUp[(int)P.LSx] = -2.95f; reachUp[(int)P.RE] = reachUp[(int)P.LE] = -0.3f;
            reachUp[(int)P.RSz] = -0.15f; reachUp[(int)P.LSz] = 0.15f; reachUp[(int)P.RWx] = reachUp[(int)P.LWx] = 0f;
            float w1 = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, r / 0.75f)), w2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((r - 0.75f) / 0.2f));   // (the arms up slowly through most of the rise, then the hands over and wrapping onto the edge quickly at the top - 23:02)
            float out_ = 0.5f * Mathf.Sin(Mathf.PI * w1);   // (elbows swinging out on the way up, so the hands rise by his sides, not through the wall)
            foreach (int k in ArmChannels)
            {
                float a = Mathf.Lerp(curled[k], reachUp[k], w1);
                if (k == (int)P.RSz) a -= out_; else if (k == (int)P.LSz) a += out_;
                tgt[k] = Mathf.Lerp(a, tgt[k], w2);
            }
        }

        void Hang()
        {
            if (pc.JumpWindup > 0f) { Windup(pc.JumpWindup); reachT = 0f; return; }
            if (pc.HangPeek > 0f) { ClimbOverPose(pc.HangPeekPose, 0f); HangLegs(0f, 0f); return; }   // (legs and feet as hanging: user, 23:13)   // (no scrabbling feet looking over: user, 23:25)   // (pulled up to look over the edge: the climb's pull)
            float ledge = (pc.MantleLedgeY - transform.position.y) / Scale;
            float wall = (0.32f - HangIn * hangIn) / Scale;   // the wall's face ahead of the feet (model units; the feet ease in as you settle)
            float t = Time.time;
            if (Time.frameCount != shimmyFrame)   // (posed twice a frame - before and after the held things: count it once)
            {
                shimmyFrame = Time.frameCount;
                bool shuffling = Mathf.Abs(pc.HangShimmy - lastShimmy) > 1e-5f;
                lastShimmy = pc.HangShimmy;
                shimmyAmt = Mathf.Clamp01(shimmyAmt + (shuffling ? 3f : -1.5f) * Time.deltaTime);
            }
            // caught from a fall or a jump (catchT s ago): the hands slap flat onto the top at once, the body jolts
            // down a little on the arms, the legs swing out from the wall and back (stopping at it) with the knees
            // giving, settling over about a second (the preview's catchAdds)
            float cTilt = 0f, cDrop = 0f, cHead = 0f, cFlat = 0f;
            if (catchT >= 0f)
            {
                CatchAdds(catchT, out cTilt, out _, out _, out cDrop, out cHead, out cFlat);
                ledge -= cDrop;
            }
            float hangTilt = HangTilt + cTilt;
            tgt[(int)P.BodyRx] = hangTilt;   // (feet in at the wall, chest leaning back out from it)
            tgt[(int)P.BodyY] = cDrop;
            tgt[(int)P.Spine] = 0.02f; tgt[(int)P.Chest] = 0f; tgt[(int)P.HeadX] = -0.3f + cHead;
            // (just caught it - still settling in under it - the hands come over the top last)
            HandsOnEdge(wall, ledge, hangTilt, 0f, 0f, Mathf.Max(cFlat, Mathf.SmoothStep(0f, 1f, (hangIn - 0.4f) / 0.6f)));
            tgt[(int)P.RSz] = -0.1f; tgt[(int)P.LSz] = 0.1f;
            // still: breathing, slow and heavy, the head turning a little now and then
            tgt[(int)P.Chest] += 0.012f * Mathf.Sin(t * 1.3f); tgt[(int)P.HeadY] = 0.12f * Mathf.Sin(t * 0.31f) * (1f - shimmyAmt);
            tgt[(int)P.HeadX] += 0.04f * Mathf.Sin(t * 0.23f);
            // shuffling along: hand over hand (the model's x is mirrored against the preview's, hence the minus)
            float ph = ShuffleHands(-pc.HangShimmy / Scale, shimmyAmt);
            HangLegs(shimmyAmt, ph);
            if (catchT >= 0f)
                for (int i = 0; i < 2; i++)
                {
                    int H = i == 0 ? (int)P.RH : (int)P.LH;
                    CatchAdds(Mathf.Max(0f, catchT - (i == 0 ? 0f : 0.08f)), out _, out float leg, out float knee, out _, out _, out _);
                    tgt[H] += leg; tgt[H + 3] += knee; tgt[H + 4] -= leg + knee;
                }
            tgt[(int)P.Curl] = 0f; tgt[(int)P.Thumb] = 0f;   // (hands flat on the ledge)
            JumpReach();
        }
        // the hang's legs (along the body, swaying a little, toes to the wall), kept at the same angle in the world
        // whatever the body's tilt - so looking over the ledge has the same legs as hanging
        // (slow, heavy: a gentle pendulum, each leg on its own rhythm; shuffling (amt), they swing along after the
        // body, a beat behind the hands - ph is the shuffle's phase, 0..1 per pair of hand moves)
        void HangLegs(float amt, float ph)
        {
            float t = Time.time, k = HangTilt - tgt[(int)P.BodyRx];   // (the hang's thigh angles were relative to its tilt)
            tgt[(int)P.RH] = -0.04f + 0.025f * Mathf.Sin(t * 0.9f) + k; tgt[(int)P.RK] = 0.15f + 0.025f * Mathf.Sin(t * 0.8f);   // (legs along the body, toes to the wall)
            tgt[(int)P.LH] = -0.06f + 0.025f * Mathf.Sin(t * 0.9f + 0.9f) + k; tgt[(int)P.LK] = 0.2f + 0.025f * Mathf.Sin(t * 0.8f + 1.4f);
            float w = 2f * Mathf.PI * ph, swing = amt * Mathf.Sin(w - 1.2f);
            tgt[(int)P.RK] += 0.08f * amt * Mathf.Max(0f, Mathf.Sin(w)); tgt[(int)P.LK] += 0.08f * amt * Mathf.Max(0f, -Mathf.Sin(w));
            tgt[(int)P.RA] = 0.45f - (tgt[(int)P.RH] - k + tgt[(int)P.RK]);
            tgt[(int)P.LA] = 0.45f - (tgt[(int)P.LH] - k + tgt[(int)P.LK]);
            tgt[(int)P.RHz] = -0.04f + 0.1f * swing + 0.015f * Mathf.Sin(t * 0.6f); tgt[(int)P.LHz] = 0.04f + 0.1f * swing + 0.015f * Mathf.Sin(t * 0.6f);
        }
        // Shuffling along a ledge, hand over hand (s: how far along, model units; amt: 0 still .. 1 shuffling): a
        // hand is planted (still in the world while the body slides under it) for half of each pair of moves and
        // moves on ahead - lifted a little, then set down - for the other half, the two taking turns (the
        // preview's shuffleHands). Returns the phase, for the legs.
        const float ShuffleStep = 0.25f;
        float ShuffleHands(float s, float amt)
        {
            float P2 = 2f * ShuffleStep, h = P2 / 4f, ph = Mathf.Repeat(s / P2, 1f);
            for (int i = 0; i < 2; i++)
            {
                float q = Mathf.Repeat(ph + (i == 0 ? 0f : 0.5f), 1f), o, lift;
                if (q < 0.5f) { float u = Mathf.SmoothStep(0f, 1f, q / 0.5f); o = h - 2f * h * u; lift = 0.06f * Mathf.Sin(Mathf.PI * q / 0.5f); }   // (moving on ahead)
                else { o = -h + 2f * h * (q - 0.5f) / 0.5f; lift = 0f; }                                                                          // (planted)
                int sx = i == 0 ? (int)P.RSx : (int)P.LSx;
                tgt[sx + 2] += amt * o / 0.47f;   // RSz / LSz: the shoulder swinging the arm along the ledge (0.47 of a unit to the radian)
                tgt[sx] -= amt * lift * 1.1f; tgt[sx + 4] += amt * lift * 2.5f;   // (lifted: the arm up a touch, the hand tipped off the top - Sx, Wx)
            }
            float lean = Mathf.Sin(2f * Mathf.PI * ph);   // (leaning a little toward the hand that's reaching on)
            tgt[(int)P.SpineZ] = 0.04f * amt * lean;
            return ph;
        }
        float catchT = -1f;   // since catching a ledge from a fall or a jump (-1: not)
        int catchFrame = -1;
        static void CatchAdds(float c, out float tilt, out float leg, out float knee, out float drop, out float head, out float flat)
        {
            float sw = Mathf.Exp(-3.5f * c) * Mathf.Sin(2f * Mathf.PI * 1.4f * c), give = Mathf.Exp(-4f * c);
            tilt = 0.15f * Mathf.Max(sw, 0f); leg = 0.45f * Mathf.Max(sw, 0f);   // (out from the wall only: swinging back in, the feet meet the wall and stop there)
            knee = 0.35f * give * Mathf.Min(1f, c / 0.06f) + 0.1f * Mathf.Abs(sw);
            drop = -0.08f * Mathf.Exp(-5f * c) * Mathf.Sin(Mathf.PI * Mathf.Min(1f, c / 0.25f));
            head = 0.15f * give; flat = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, c / 0.12f));
        }
        float lastShimmy, shimmyAmt;
        int shimmyFrame = -1;

        // ---------------------------------------------------------------- flying / swimming

        // Swimming (2026-10-23 05:57, user: "let's just do a swimming animation for now"; the preview's swimInto is the same).
        // How hard you're swimming (f: 0 treading water .. 1 flat out - your speed in the body's frame against swimming's
        // top speed) and up or down (vy) set it. The body pitches forward as you swim (to SwimPitch; more diving, less
        // coming up), turning about the head so it stays at standing head height - where the camera is - with the hips
        // floating up and the legs trailing out behind. Treading water: upright, the forearms out in front sculling in and
        // out, the legs bicycling. Swimming: breaststroke - from the glide (arms out ahead, legs straight, toes pointed) the
        // hands sweep out and back to the chest, the head lifting to breathe, tuck together under the chin and shoot
        // forward again; the legs draw up and out as the hands tuck, then kick round and together and glide.
        const float SwimPitch = 1.15f, SwimHead = 0.78f, SwimHip = 0.95f;
        // (01:26, user: "he is above water going forward": lying out flat the head comes down SwimDrop, to the surface - his eyes just
        // above it, his back just under; upright, treading, it stays at standing head height, his shoulders at the surface)
        // (01:27, user: "lets try to keep the hand under and head up": lowered only 0.25 - his eyes about 15 cm out, his back at the surface;
        // the arms through the whole breaststroke SwimArmDown lower - the hands at least 14 cm under - and the head tipped back SwimHeadUp
        // more to look ahead)
        const float SwimDrop = 0.25f, SwimArmDown = 0.6f, SwimHeadUp = 0.25f;   // (SwimArmDown 0.6 since 2026-11-01 21:02 - the water at his chest now (PlayerController.swimChest), the stroke reaching out near the surface; was 0.8)
        float swimF, swimPhase, swimTread, swimAng;
        static readonly Vector3 ArmGlide = new Vector3(-2.9f, -0.12f, -0.1f), ArmPull = new Vector3(-2.0f, 0.9f, -0.9f), ArmTuck = new Vector3(-1.5f, -0.05f, -2.1f);   // (shoulder x, shoulder z out, elbow)
        static readonly Vector4 LegStraight = new Vector4(0f, 0.1f, 0.9f, 0f), LegDrawn = new Vector4(-0.75f, 1.8f, -0.2f, 0.35f);   // (hip, knee, ankle, hip out)
        static Vector3 SwimArm(float p)
        {
            if (p < 0.35f) return Vector3.Lerp(ArmGlide, ArmPull, Mathf.SmoothStep(0f, 1f, p / 0.35f));
            if (p < 0.5f) return Vector3.Lerp(ArmPull, ArmTuck, Mathf.SmoothStep(0f, 1f, (p - 0.35f) / 0.15f));
            if (p < 0.7f) return Vector3.Lerp(ArmTuck, ArmGlide, Mathf.SmoothStep(0f, 1f, (p - 0.5f) / 0.2f));
            return ArmGlide;
        }
        static Vector4 SwimLeg(float p)
        {
            if (p < 0.4f) return LegStraight;
            if (p < 0.6f) return Vector4.Lerp(LegStraight, LegDrawn, Mathf.SmoothStep(0f, 1f, (p - 0.4f) / 0.2f));
            if (p < 0.75f) return Vector4.Lerp(LegDrawn, LegStraight, Mathf.SmoothStep(0f, 1f, (p - 0.6f) / 0.15f));
            return LegStraight;
        }
        // Every way (2026-10-31 01:20, user: "lets make swiming animation look better make all derctions"; the preview's swimInto): each way he
        // moves through the water (in the body's own frame: ahead, behind, to either side, and between) has its own stroke, blended by how
        // much of his going is that way:
        //  - ahead: the breaststroke above, with more life - the body rising at the breath and dipping into the kick, the palms turned out
        //    to pull, the feet flexed to kick and pointed in the glide;
        //  - behind: leaning back a little, both hands pushing the water away forward and out from the chest (palms forward) and drawing
        //    back in, the legs paddling back in a small bicycle;
        //  - to his side: more upright, rolled a little into it - the arm on that side reaching out and sweeping down to his hip, the
        //    other pushing out from his chest the other way - the legs scissoring sideways, out and snapped together;
        //  - coming up, the arms pressing down. SwimWays: each stroke's cycles a second flat out, and its pitch.
        // The strokes are written as the preview's (its right arm - the character's right - first; out to each arm's own side +), and
        // laid onto this rig mirrored (SwimTo: the preview's right is this L, sideways joints turned).
        static readonly Vector2 SwimFwd = new Vector2(0.85f, SwimPitch), SwimBack = new Vector2(0.95f, -0.18f), SwimSide = new Vector2(0.9f, 0.32f);
        float swimBackPh, swimSidePh;
        // the preview's joint order: rSx lSx rSz lSz rSy lSy rE lE rWx lWx rWy lWy rH lH rK lK rA lA rHz lHz spine chest neck headX spineZ chestY
        static readonly P[] SwimTo = { P.LSx, P.RSx, P.LSz, P.RSz, P.LSy, P.RSy, P.LE, P.RE, P.LWx, P.RWx, P.LWy, P.RWy, P.LH, P.RH, P.LK, P.RK, P.LA, P.RA, P.LHz, P.RHz, P.Spine, P.Chest, P.Neck, P.HeadX, P.SpineZ, P.ChestY };
        static readonly bool[] SwimFlip = { false, false, true, true, true, true, false, false, false, false, true, true, false, false, false, false, false, false, true, true, false, false, false, false, true, true };
        readonly float[] swT = new float[26], swF = new float[26], swB = new float[26], swS = new float[26];
        static float Sm(float u) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u));
        static void Put(float[] o, params float[] v) { for (int i = 0; i < o.Length && i < v.Length; i++) o[i] = v[i]; }
        static float SwimFwdPose(float ph, float th, float[] o)
        {
            Vector3 a = SwimArm(ph); Vector4 g = SwimLeg(ph);
            float breath = ph > 0.15f && ph < 0.5f ? Mathf.Sin(Mathf.PI * (ph - 0.15f) / 0.35f) : 0f, kick = ph > 0.6f && ph < 0.78f ? Mathf.Sin(Mathf.PI * (ph - 0.6f) / 0.18f) : 0f;
            float pull = ph < 0.35f ? Mathf.Sin(Mathf.PI * ph / 0.35f) : 0f;
            Put(o, a.x + SwimArmDown, a.x + SwimArmDown, -a.y, a.y, 0f, 0f, a.z, a.z, -0.2f * pull, -0.2f * pull, 0.6f * pull, -0.6f * pull,
                g.x, g.x, g.y, g.y, g.z - 0.7f * kick, g.z - 0.7f * kick, -0.06f - g.w, 0.06f + g.w,
                -0.05f - 0.14f * breath + 0.1f * kick, -0.05f - 0.16f * breath, -0.35f * th - SwimHeadUp * 0.4f, -0.5f * th - 0.3f * breath - SwimHeadUp * 0.6f, 0f, 0f);
            return -0.12f * breath + 0.08f * kick;
        }
        static float SwimBackPose(float ph, float[] o)
        {
            float outA = ph < 0.45f ? Sm(ph / 0.45f) : 1f - Sm((ph - 0.45f) / 0.55f);
            float sx = Mathf.Lerp(-0.4f, -1.25f, Sm(outA)), sz = Mathf.Lerp(0.35f, 0.9f, Sm(outA)), e = Mathf.Lerp(-1.9f, -0.15f, Sm(outA)), wx = Mathf.Lerp(-0.6f, -0.9f, Sm(outA));
            float tt = ph * 2f * Mathf.PI * 2f;
            Put(o, sx, sx, -sz, sz, 0.2f * outA, -0.2f * outA, e, e, wx, wx, 0f, 0f,
                -0.45f + 0.3f * Mathf.Sin(tt), -0.45f + 0.3f * Mathf.Sin(tt + Mathf.PI), 0.8f - 0.45f * Mathf.Sin(tt - 0.9f), 0.8f - 0.45f * Mathf.Sin(tt + Mathf.PI - 0.9f), 0.5f, 0.5f, -0.1f, 0.1f,
                -0.08f + 0.06f * outA, -0.04f, 0.05f, 0.12f, 0f, 0f);
            return 0.06f * outA;
        }
        static float SwimSidePose(float ph, float sg, float[] o)
        {
            float sweep = ph < 0.45f ? ph / 0.45f : 1f - (ph - 0.45f) / 0.55f;
            float leadSx = Mathf.Lerp(-0.4f, -0.15f, Sm(sweep)), leadSz = Mathf.Lerp(1.55f, 0.25f, Sm(sweep)), leadE = Mathf.Lerp(-0.25f, -0.5f, Sm(sweep)) - (ph > 0.45f ? 1.3f * Mathf.Sin(Mathf.PI * (ph - 0.45f) / 0.55f) : 0f);
            float trSx = Mathf.Lerp(-1.3f, -1.1f, Sm(sweep)), trSz = Mathf.Lerp(-0.05f, 0.95f, Sm(sweep)), trE = Mathf.Lerp(-2.0f, -0.25f, Sm(sweep));
            float open = ph < 0.45f ? 0f : ph < 0.7f ? Sm((ph - 0.45f) / 0.25f) : ph < 0.85f ? 1f - Sm((ph - 0.7f) / 0.15f) : 0f;
            bool right = sg > 0f;
            float rSx = right ? leadSx : trSx, rSz = right ? leadSz : trSz, rE = right ? leadE : trE;
            float lSx = right ? trSx : leadSx, lSz = right ? trSz : leadSz, lE = right ? trE : leadE;
            float legOut = 0.75f * open, legFwd = 0.4f * open;
            Put(o, rSx, lSx, -rSz, lSz, 0f, 0f, rE, lE, 0f, 0f, 0.4f * sg, 0.4f * sg,
                -0.25f - legFwd * (right ? 1f : -0.6f), -0.25f - legFwd * (right ? -0.6f : 1f), 0.35f + 0.6f * open, 0.35f + 0.6f * open, 0.6f, 0.6f,
                -0.08f - (right ? legOut : 0.1f * open), 0.08f + (right ? 0.1f * open : legOut),
                0.02f, 0f, -0.1f, -0.1f, -0.14f * sg, -0.12f * sg);
            return 0f;
        }
        void Swim()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float top = Mathf.Max(1f, pc.walkSpeed * pc.swimSpeedFactor);
            Vector3 v = Quaternion.Euler(0f, -bodyYaw, 0f) * smoothVel;
            float want = Mathf.Clamp01(new Vector2(v.x, v.z).magnitude / top), vy = Mathf.Clamp(v.y / top, -1f, 1f);
            swimF = Mathf.MoveTowards(swimF, want, dt * 1.5f);
            float f = Mathf.SmoothStep(0f, 1f, swimF);
            // the way he's going in his own frame (0 ahead, PI behind, +PI/2 to his right - this rig's +x); kept while he slows to a stop
            if (new Vector2(v.x, v.z).sqrMagnitude > 0.04f) swimAng = Mathf.Atan2(v.x, v.z);
            float fw = Mathf.Max(0f, Mathf.Cos(swimAng)), bk = Mathf.Max(0f, -Mathf.Cos(swimAng)), sd = Mathf.Abs(Mathf.Sin(swimAng)), sum = Mathf.Max(0.0001f, fw + bk + sd), sg = Mathf.Sin(swimAng) >= 0f ? 1f : -1f;
            float wF = fw / sum, wB = bk / sum, wS = sd / sum;
            swimPhase = Mathf.Repeat(swimPhase + dt * (0.25f + (SwimFwd.x - 0.25f) * f), 1f);
            swimBackPh = Mathf.Repeat(swimBackPh + dt * (0.3f + (SwimBack.x - 0.3f) * f), 1f);
            swimSidePh = Mathf.Repeat(swimSidePh + dt * (0.3f + (SwimSide.x - 0.3f) * f), 1f);
            swimTread += dt * 1.4f * 2f * Mathf.PI;
            float pitch0 = wF * SwimFwd.y + wB * SwimBack.y + wS * SwimSide.y;
            float th = 0.12f + (pitch0 - 0.12f) * f - 0.35f * Mathf.Max(0f, vy) + 0.35f * Mathf.Max(0f, -vy);
            float pF = SwimFwdPose(swimPhase, Mathf.Max(0.05f, th), swF), pB = SwimBackPose(swimBackPh, swB), pS = SwimSidePose(swimSidePh, sg, swS);
            th = Mathf.Clamp(th + f * (wF * pF + wB * pB + wS * pS), -0.3f, 1.5f);
            // turned about the head: the head at standing head height, over where the feet would stand - brought down to the surface as
            // he lies out flat (SwimDrop)
            float headY = SwimHip + SwimHead - SwimDrop * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(th / SwimPitch)), hipY = headY - SwimHead * Mathf.Cos(th), hipZ = -SwimHead * Mathf.Sin(th);
            tgt[(int)P.BodyRx] = th;
            tgt[(int)P.PelvisH] = SwimHip;
            tgt[(int)P.BodyY] = hipY - SwimHip * Mathf.Cos(th);
            tgt[(int)P.BodyZ] = hipZ - SwimHip * Mathf.Sin(th);
            float tt = swimTread;
            // treading water (as the preview's, its right arm first)
            Put(swT, -0.55f, -0.55f, -0.45f - 0.3f * Mathf.Sin(tt), 0.45f + 0.3f * Mathf.Sin(tt), 0.3f * Mathf.Cos(tt), -0.3f * Mathf.Cos(tt), -1.0f, -1.0f, 0f, 0f, 0f, 0f,
                -0.55f + 0.35f * Mathf.Sin(tt), -0.55f + 0.35f * Mathf.Sin(tt + Mathf.PI), 0.9f - 0.5f * Mathf.Sin(tt + 0.8f), 0.9f - 0.5f * Mathf.Sin(tt + Mathf.PI + 0.8f), 0.6f, 0.6f, -0.12f, 0.12f,
                0.05f, 0f, 0f, -0.05f, 0f, 0f);
            for (int i = 0; i < 26; i++)
            {
                float sw = wF * swF[i] + wB * swB[i] + wS * swS[i], val = Mathf.Lerp(swT[i], sw, f);
                if (i == 22) val -= 0.35f * Mathf.Max(0f, th) * (1f - f);   // (the neck and head looking ahead, treading)
                if (i == 23) val -= 0.15f * Mathf.Max(0f, th) * (1f - f);
                swT[i] = val;
            }
            if (vy > 0f) { float u = Mathf.Min(1f, vy); swT[2] -= 0.2f * u; swT[3] += 0.2f * u; swT[6] = Mathf.Min(swT[6], -0.6f * u); swT[7] = Mathf.Min(swT[7], -0.6f * u); }   // (coming up: the arms pressing down)
            for (int i = 0; i < 26; i++) tgt[(int)SwimTo[i]] = SwimFlip[i] ? -swT[i] : swT[i];
        }

        void Hover()
        {
            if (pc.Swimming) { Swim(); return; }   // (05:57: swimming has its own animation)
            float t = Time.time;
            // held in the air, drifting: everything on its own slow rhythm so it never looks mechanical
            tgt[(int)P.BodyY] = 0.05f * Mathf.Sin(t * 2.1f);
            tgt[(int)P.Spine] = 0.06f + 0.02f * Mathf.Sin(t * 2.1f + 0.6f);
            tgt[(int)P.Chest] = 0.015f * Mathf.Sin(t * 1.6f);
            tgt[(int)P.HeadX] = -0.02f + 0.02f * Mathf.Sin(t * 2.1f + 1.2f);
            tgt[(int)P.HeadY] = 0.05f * Mathf.Sin(t * 0.37f);
            tgt[(int)P.RH] = -0.12f + 0.05f * Mathf.Sin(t * 1.1f); tgt[(int)P.LH] = 0.08f + 0.05f * Mathf.Sin(t * 1.1f + 2f);
            tgt[(int)P.RK] = 0.32f + 0.06f * Mathf.Sin(t * 1.3f + 0.5f); tgt[(int)P.LK] = 0.22f + 0.06f * Mathf.Sin(t * 1.3f + 2.4f);
            tgt[(int)P.RA] = 0.4f; tgt[(int)P.LA] = 0.45f;
            tgt[(int)P.RHz] = -0.04f; tgt[(int)P.LHz] = 0.04f;
            tgt[(int)P.RSx] = -0.08f + 0.05f * Mathf.Sin(t * 1.25f); tgt[(int)P.LSx] = -0.08f + 0.05f * Mathf.Sin(t * 1.25f + 1.7f);
            tgt[(int)P.RSz] = -0.16f - 0.03f * Mathf.Sin(t * 2.1f); tgt[(int)P.LSz] = 0.16f + 0.03f * Mathf.Sin(t * 2.1f);
            tgt[(int)P.RE] = -0.35f; tgt[(int)P.LE] = -0.35f;
            tgt[(int)P.RWx] = 0.1f * Mathf.Sin(t * 1.25f - 0.6f); tgt[(int)P.LWx] = 0.1f * Mathf.Sin(t * 1.25f + 1.1f);

            // leaning into the way you're going, the legs trailing behind
            float top = Mathf.Max(1f, pc.Flying ? pc.flySpeed : pc.walkSpeed * pc.swimSpeedFactor);
            float vf = Mathf.Clamp(smoothVel.z / top, -1f, 1f), vs = Mathf.Clamp(smoothVel.x / top, -1f, 1f);
            tgt[(int)P.PelvisX] = 0.5f * vf;
            tgt[(int)P.PelvisZ] = -0.3f * vs;
            tgt[(int)P.HeadX] -= 0.4f * Mathf.Max(0f, vf);   // (looking ahead, not at the ground)
            tgt[(int)P.RH] += 0.3f * Mathf.Max(0f, vf); tgt[(int)P.LH] += 0.3f * Mathf.Max(0f, vf);

            if (pc.Swimming)
            {
                // kicking and sculling to stay up
                tgt[(int)P.RH] += 0.3f * Mathf.Sin(t * 5f); tgt[(int)P.LH] -= 0.3f * Mathf.Sin(t * 5f);
                tgt[(int)P.RSz] = -0.55f + 0.2f * Mathf.Sin(t * 3f); tgt[(int)P.LSz] = 0.55f - 0.2f * Mathf.Sin(t * 3f);
                tgt[(int)P.RSx] = -0.3f; tgt[(int)P.LSx] = -0.3f;
            }
        }

        // ---------------------------------------------------------------- prone and crawling

        // Lying on the back (PlayerController.OnBack - look up while lying down): still tipped over like
        // prone, but rolled half a turn about the body's length (backAmt, in Apply) so it faces up.
        // Laid out flat: legs straight, toes up, arms down at the sides, the back of the head on the
        // floor; the head then turns to look where you look (AimHeadOnBack).
        const float RollSpeed = 1f / PlayerController.RollTime;   // (the controller holds you still for as long)   // rolls per second: a roll over takes 1.6 s (0.45 until 2026-10-23 00:00 - slowed for more detail; RollInto)
        float backAmt;

        // Rolling over from lying on the front onto the back (u: 0 front .. 1 back; and back again the same way
        // reversed): getting ready (till 0.28 - the arm on the side he rolls onto reaching out ahead along the
        // floor to roll over, the other hand planted by the chest to push, that knee drawn up out to the side),
        // the roll (0.28 - 0.85: the body turning about its length - RollAngle - the chest leading the hips, the
        // top leg swinging over, the pushing arm coming across; the arm he rolled over brought down from half way)
        // and settling flat on the back (0.8 - 1: arms down by the sides, legs straight - the OnBack pose).
        // The preview page's rollInto is the same.
        // (smoothed 00:05: softer-edged phases that overlap - Soft01, smootherstep - an even turn through the middle,
        // and a lower arc for the arm coming over)
        // Getting up off the back into a crouch (u: 0 lying on the back .. 1 crouched; pc.BackUp01): sitting up,
        // leaning back on the hands with the knees drawn up (till 0.3), the feet tucked in under him and the weight
        // rocked forward over them, the hands pushing off and coming forward (till 0.6), up into the crouch (to 1).
        // He faces the way his feet pointed (bodyYaw turned half round at the start: the same as rolled over). Till
        // the crouch the legs are by IK from the hips to the feet (the heels sliding in, then planted) and the hips at
        // a height of their own (backHipY); the hands planted beside the hips by IK, then lifted; then every joint
        // into the live crouch pose (already in tgt) by the limbs' world angles. The preview's backUpInto is the same.
        // Keys: u, body tilt, spine, chest, head x, upper arm's world angle, elbow, arm out, hips forward, hips up, feet ahead of the hips
        static readonly float[,] BackKeys =
        {
            { 0f,   -Mathf.PI / 2f, 0f,    0f,    0f,     -Mathf.PI / 2f + 0.08f, -0.2f,  0.14f, 0f,   0.12f, 0.95f },
            { 0.3f, -0.6f,          0.12f, 0.05f, -0.15f,  0.55f,                 -0.15f, 0.25f, 0f,   0.15f, 0.45f },
            { 0.6f,  0.15f,         0.3f,  0.1f,  -0.3f,  -0.3f,                  -0.5f,  0.2f,  0.3f, 0.36f, 0.15f },
        };
        float backHipY = -1f;
        readonly List<Renderer> noArms = new List<Renderer>();
        readonly float[] liveTgt = new float[(int)P.Count];
        void BackUpInto(float u)
        {
            System.Array.Copy(tgt, liveTgt, tgt.Length);
            int i = u <= 0.3f ? 0 : 1;
            float w = u <= 0.6f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - BackKeys[i, 0]) / (BackKeys[i + 1, 0] - BackKeys[i, 0]))) : 1f;
            float K(int c) => Mathf.Lerp(BackKeys[i, c], BackKeys[i + 1, c], w);
            float rx = K(1), sp = K(2), ch = K(3), ar = K(5), hy = K(9), fr = K(10);
            tgt[(int)P.BodyRx] = rx; tgt[(int)P.Spine] = sp; tgt[(int)P.Chest] = ch; tgt[(int)P.HeadX] = K(4); tgt[(int)P.Neck] = 0f; tgt[(int)P.HeadY] = 0f;
            // legs: both feet flat on the floor fr ahead of the hips, the hips hy up
            float v = FootH - hy, zb = fr * Mathf.Cos(rx) - v * Mathf.Sin(rx), yb = fr * Mathf.Sin(rx) + v * Mathf.Cos(rx);
            LegTo((int)P.RH, zb, yb); LegTo((int)P.LH, zb, yb);
            tgt[(int)P.RA] -= rx; tgt[(int)P.LA] -= rx; tgt[(int)P.RHz] = -0.06f; tgt[(int)P.LHz] = 0.06f;
            // arms: the hands planted beside the hips (sliding back behind them as he sits up) by IK, from lying with the
            // arms down by his sides; then lifted off and brought forward
            float T = rx + sp + ch;
            float shF = 0.1f * Mathf.Sin(rx) + 0.17f * Mathf.Sin(rx + sp) + 0.25f * Mathf.Sin(T), shU = 0.1f * Mathf.Cos(rx) + 0.17f * Mathf.Cos(rx + sp) + 0.25f * Mathf.Cos(T);
            float handF = -0.22f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.3f)), vz = handF - shF, vy = (0.05f - hy) - shU;
            float dist = Mathf.Sqrt(vz * vz + vy * vy), ph = Mathf.Atan2(vz, -vy) + T, free = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.35f) / 0.25f));
            float fromLying = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.15f));
            for (int s = 0; s < 2; s++)
            {
                int sx = s == 0 ? (int)P.RSx : (int)P.LSx, e = s == 0 ? (int)P.RE : (int)P.LE;
                ArmTo(sx, e, dist * Mathf.Sin(ph), -dist * Mathf.Cos(ph));
                tgt[sx] += (0.08f - tgt[sx]) * fromLying; tgt[e] += (-0.2f - tgt[e]) * fromLying;
                tgt[sx] += ((ar - T) - tgt[sx]) * free; tgt[e] += (K(6) - tgt[e]) * free;
                tgt[sx + 2] = (s == 0 ? -1f : 1f) * K(7); tgt[sx + 4] = 0f; tgt[sx + 5] = 0f; tgt[sx + 1] = 0f;   // Sz, Wx, Wy, Sy
            }
            float d = K(8);
            if (u > 0.6f)
            {
                // into the crouch: every joint toward the live crouch pose, the legs by where they point in the world
                float wc = Mathf.SmoothStep(0f, 1f, (u - 0.6f) / 0.4f), rxB = liveTgt[(int)P.BodyRx], rxN = Mathf.Lerp(rx, rxB, wc);
                foreach (P k in new[] { P.Spine, P.Chest, P.HeadX, P.RSx, P.LSx, P.RE, P.LE, P.RSz, P.LSz })
                    tgt[(int)k] = Mathf.Lerp(tgt[(int)k], liveTgt[(int)k], wc);
                foreach (int h in new[] { (int)P.RH, (int)P.LH })
                {
                    float thA = rx + tgt[h], thB = rxB + liveTgt[h], shA = thA + tgt[h + 3], shB = thB + liveTgt[h + 3], ftA = shA + tgt[h + 4], ftB = shB + liveTgt[h + 4];
                    float th = Mathf.Lerp(thA, thB, wc), shn = Mathf.Lerp(shA, shB, wc), ft = Mathf.Lerp(ftA, ftB, wc);
                    tgt[h] = th - rxN; tgt[h + 3] = shn - th; tgt[h + 4] = ft - shn;
                }
                tgt[(int)P.BodyRx] = rxN; tgt[(int)P.BodyY] = liveTgt[(int)P.BodyY];
                d = 0.3f + 0.15f * wc;
            }
            backHipY = u <= 0.6f ? hy : -1f;
            // the hips: on the floor where he lay, then forward over the feet (in the turned-round body's own frame)
            tgt[(int)P.BodyZ] = d - 0.10f - 0.95f * Mathf.Sin(tgt[(int)P.BodyRx]);
        }

        static float Soft01(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (6f * x - 15f) + 10f); }
        static float RollAngle(float u) => 180f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.15f) / 0.77f));
        static float RollSettle(float u) => Soft01((u - 0.7f) / 0.3f);
        // Crawling along on the back head first, or turning round on it (the controller's W / Q / E on your back; s: how far along, model units, + head first;
        // amt: 0 still .. 1): the legs take turns - one foot planted flat on the floor, the knee up, pushing as the body
        // slides away from it (the leg straightening), the other drawn back up, lifted a little, to plant again - and
        // the elbows press down by the sides in time with the opposite leg. The preview's backCrawlInto is the same.
        const float BackStep = 0.35f, BackFootPitch = 1.6f;
        float backCrawlS, backCrawlAmt;
        void BackCrawl(float s, float amt)
        {
            float ph = Mathf.Repeat(s / (2f * BackStep), 1f);
            const float hipUp = 0.12f;
            for (int i = 0; i < 2; i++)
            {
                float q = Mathf.Repeat(ph + (i == 0 ? 0f : 0.5f), 1f), d, lift;
                if (q < 0.5f) { d = 0.5f + BackStep * (q / 0.5f); lift = 0f; }   // (planted: the body sliding away from the foot)
                else { float w = Mathf.SmoothStep(0f, 1f, (q - 0.5f) / 0.5f); d = 0.5f + BackStep * (1f - w); lift = 0.05f * Mathf.Sin(Mathf.PI * w); }   // (drawn back up)
                int H = i == 0 ? (int)P.RH : (int)P.LH;
                // (in the body's own frame: rolled over, its front is up and its up is toward the head)
                LegIK(FootH + lift - hipUp, -d, out float hh, out float kk);
                float a = -(hh + kk) + BackFootPitch;   // (the sole flat on the floor, not along the body)
                tgt[H] = Mathf.Lerp(tgt[H], hh, amt); tgt[H + 3] = Mathf.Lerp(tgt[H + 3], kk, amt); tgt[H + 4] = Mathf.Lerp(tgt[H + 4], a, amt);
                // the elbow on the other side pressing as this foot pushes
                int oS = i == 0 ? (int)P.LSx : (int)P.RSx, oE = i == 0 ? (int)P.LE : (int)P.RE;
                float press = q < 0.5f ? Mathf.Sin(Mathf.PI * q / 0.5f) : 0f;
                tgt[oE] = Mathf.Lerp(tgt[oE], -0.2f - 0.45f * press, amt); tgt[oS] = Mathf.Lerp(tgt[oS], 0.08f + 0.25f * press, amt);
            }
            tgt[(int)P.SpineZ] += 0.05f * amt * Mathf.Sin(2f * Mathf.PI * ph);   // (a little sway from side to side)
        }

        // Turning round on the back (Q / E; yaw: how far round, radians; turning: +1 / -1; amt): knees up, the feet walking
        // him round - each planted flat in turn, staying where it is on the floor while the body swings round over the
        // head (so in the body's own frame it slides across, the leg swinging out at the hip), then lifted and set down
        // further round; the elbow on the side he turns toward pushing, the body bending that way. (2026-10-23 01:20;
        // the preview's backTurnInto is the same.)
        const float BackTurnStep = 0.22f, BackTurnFoot = 1.25f, BackTurnOut = 0.25f;   // (radians of turn per foot's step; how far the feet are from the head; the legs set apart at the hip so they never cross - 2026-10-23 01:32)
        float backTurnYaw, backTurning, backTurnAmt;
        void BackTurn(float yaw, float turning, float amt)
        {
            float ph = Mathf.Repeat(yaw / (2f * BackTurnStep), 1f), w = BackTurnFoot * BackTurnStep / 2f;
            for (int i = 0; i < 2; i++)
            {
                float q = Mathf.Repeat(ph + (i == 0 ? 0f : 0.5f), 1f), x, lift;
                if (q < 0.5f) { x = w - 2f * w * (q / 0.5f); lift = 0f; }   // (planted: staying put as he turns)
                else { float u = Mathf.SmoothStep(0f, 1f, (q - 0.5f) / 0.5f); x = -w + 2f * w * u; lift = 0.06f * Mathf.Sin(Mathf.PI * u); }   // (lifted, set down further round)
                int H = i == 0 ? (int)P.RH : (int)P.LH;
                LegIK(FootH + lift - 0.12f, -0.62f, out float hh, out float kk);
                tgt[H] = Mathf.Lerp(tgt[H], hh, amt); tgt[H + 3] = Mathf.Lerp(tgt[H + 3], kk, amt);
                tgt[H + 4] = Mathf.Lerp(tgt[H + 4], -(hh + kk) + BackFootPitch, amt);
                tgt[H + 2] = Mathf.Lerp(tgt[H + 2], (i == 0 ? -1f : 1f) * (0.06f + BackTurnOut) + x / 0.42f, amt);   // (Hz: the leg swung out at the hip to keep the foot where it is)
            }
            // (the arms left lying by his sides - no pushing, 2026-10-23 01:32)
            tgt[(int)P.SpineZ] += 0.08f * amt * turning;
        }

        // The roll goes the way you look (2026-10-23 01:25): round over the right shoulder (pc.RollSide +1) RollInto as
        // written, the chest turning toward the body's +x; over the left (-1) the mirror image - the whole pose mirrored
        // across the body's middle around RollInto (arms and legs swapped; turns about up and forward negated), and the
        // roll itself the other way round (Apply). The preview's mirrorPose is the same.
        float rollSide = 1f;
        static readonly P[] MirrorNeg = { P.PelvisY, P.PelvisZ, P.SpineZ, P.ChestY, P.HeadY };
        static void MirrorPose(float[] t)
        {
            foreach (P k in MirrorNeg) t[(int)k] = -t[(int)k];
            for (int i = 0; i < 6; i++)   // (arms: Sx Sy Sz E Wx Wy - Sy, Sz, Wy negated)
            {
                int r = (int)P.RSx + i, l = (int)P.LSx + i; float n = i == 1 || i == 2 || i == 5 ? -1f : 1f, tr = t[r];
                t[r] = n * t[l]; t[l] = n * tr;
            }
            for (int i = 0; i < 6; i++)   // (legs: H Hy Hz K A Az - Hy, Hz, Az negated)
            {
                int r = (int)P.RH + i, l = (int)P.LH + i; float n = i == 1 || i == 2 || i == 5 ? -1f : 1f, tr = t[r];
                t[r] = n * t[l]; t[l] = n * tr;
            }
        }

        // Up on the elbows (on the back, looking down along himself - pc.BackLift; amt 0 flat .. 1): the chest raised
        // BackLiftAngle off the floor (bending forward at the waist and the chest), chin down; the upper arms reaching down
        // from the shoulders to the floor toward his feet - at whatever angle puts the elbow on it for how high the
        // shoulders are (sin of the angle below level = BackArmK x sin of the lift), so they never hold him off it or sink
        // in (traced in the preview: the hips stay down, the forearms within 0.04 of the floor) - the elbows a little out,
        // the forearms flat along the floor toward the feet. (2026-10-23 01:45; the preview's backLiftInto is the same.)
        const float BackLiftAngle = 0.6f, BackArmK = 1.633f;
        void BackLift(float amt)
        {
            float T = BackLiftAngle * amt, a = Mathf.Asin(Mathf.Min(1f, BackArmK * Mathf.Sin(T))), w = Mathf.Min(1f, amt * 4f);
            void LB(P k, float v, float ww) => tgt[(int)k] += (v - tgt[(int)k]) * ww;
            tgt[(int)P.Spine] += 0.5f * T; tgt[(int)P.Chest] += 0.5f * T; tgt[(int)P.Neck] += 0.35f * amt; tgt[(int)P.HeadX] += 0.2f * amt;
            LB(P.RSx, a - T, w); LB(P.LSx, a - T, w); LB(P.RE, -a, w); LB(P.LE, -a, w);
            LB(P.RSz, -0.25f, amt); LB(P.LSz, 0.25f, amt);
            LB(P.RSy, 0f, w); LB(P.LSy, 0f, w); LB(P.RWx, 0f, w); LB(P.LWx, 0f, w); LB(P.RWy, 0f, w); LB(P.LWy, 0f, w);
        }

        void RollInto(float u)
        {
            float prep = Soft01(u / 0.35f), roll = Soft01((u - 0.15f) / 0.77f);
            float settle = RollSettle(u), mid = Mathf.Sin(Mathf.PI * roll), held = prep * (1f - settle);
            void L(P k, float v, float w) => tgt[(int)k] += (v - tgt[(int)k]) * w;
            // the body: front to back as it turns
            L(P.Spine, 0f, roll); L(P.Chest, 0f, roll); L(P.Neck, 0f, roll); L(P.HeadX, 0f, roll);
            L(P.RSy, 0f, roll); L(P.LSy, 0f, roll); L(P.RWy, 0f, roll); L(P.LWy, 0f, roll);
            L(P.RH, 0f, roll); L(P.LH, 0f, roll); L(P.RHz, -0.05f, roll); L(P.LHz, 0.05f, roll);
            L(P.RK, 0.06f, roll); L(P.LK, 0.06f, roll); L(P.RA, 0.3f, roll); L(P.LA, 0.3f, roll);
            // the arm he rolls over (side +1) out ahead along the floor, then brought down by his side
            float downR = Soft01((u - 0.5f) / 0.5f), heldR = prep * (1f - downR);
            L(P.RSx, -2.5f, heldR); L(P.RE, -0.25f, heldR); L(P.RSz, -0.3f, heldR); L(P.RSy, 0f, heldR); L(P.RWy, 0f, heldR);
            L(P.RSx, 0.08f, downR); L(P.RSz, -0.14f, downR); L(P.RE, -0.2f, downR); L(P.RWx, 0f, downR); L(P.RWy, 0f, downR); L(P.RSy, 0f, downR);
            // the other pushes off by the chest, then comes over the top, then down by the side
            L(P.LSx, -0.55f + (-1.25f + 0.55f) * mid, held); L(P.LE, -1.7f + 1.0f * mid, held); L(P.LSz, 0.55f - 0.3f * mid, held);
            L(P.LSy, 0f, held); L(P.LWy, -1.16f * (1f - roll), held);
            L(P.LSx, 0.08f, settle); L(P.LSz, 0.14f, settle); L(P.LE, -0.2f, settle); L(P.LWx, 0f, settle); L(P.LWy, 0f, settle);
            // the top leg: drawn up out to the side, swinging over as he turns, then straight
            L(P.LHz, 0.55f, prep * (1f - roll)); L(P.LHy, 1.2f * (1f - roll), prep * (1f - settle)); L(P.LK, 1.3f * (1f - roll) + 0.7f * mid, prep * (1f - settle));
            L(P.LH, -0.7f * mid, mid); L(P.LA, 0.6f, prep * (1f - roll));
            L(P.RK, 0.25f, mid);   // (the under leg giving a little)
            // the chest leading the turn, the head lifting a little through it
            tgt[(int)P.ChestY] += 0.35f * mid; tgt[(int)P.HeadX] += -0.25f * mid;
            // on the back: the OnBack pose's hands
            tgt[(int)P.Curl] = Mathf.Lerp(tgt[(int)P.Curl], 0.4f, settle); tgt[(int)P.Thumb] = Mathf.Lerp(tgt[(int)P.Thumb], 0.2f, settle);
        }
        void OnBack()
        {
            tgt[(int)P.BodyRx] = Mathf.PI / 2f;
            tgt[(int)P.BodyZ] = -0.85f;
            tgt[(int)P.RSx] = 0.08f; tgt[(int)P.LSx] = 0.08f;          // arms down along the sides, a little out
            tgt[(int)P.RSz] = -0.14f; tgt[(int)P.LSz] = 0.14f;
            tgt[(int)P.RE] = -0.2f; tgt[(int)P.LE] = -0.2f;
            tgt[(int)P.Curl] = 0.4f; tgt[(int)P.Thumb] = 0.2f;
            tgt[(int)P.RHz] = -0.05f; tgt[(int)P.LHz] = 0.05f;         // legs straight, a little apart, toes up
            tgt[(int)P.RK] = 0.06f; tgt[(int)P.LK] = 0.06f;
            tgt[(int)P.RA] = 0.3f; tgt[(int)P.LA] = 0.3f;
        }

        // On the back the head turns to look where the camera looks - up at the sky, off to the sides,
        // or down along the body - up to 75° from resting straight on the neck.
        void AimHeadOnBack()
        {
            if (pc.head == null || backAmt <= 0f) return;
            Quaternion rest = neck.rotation;
            Vector3 face = rest * Vector3.forward;
            Quaternion want = Quaternion.FromToRotation(face, pc.head.forward) * rest;
            Quaternion aimed = Quaternion.RotateTowards(rest, want, 65f);   // (65°: the view on the back is kept within it too - PlayerController.BackLookDown; 75 until 2026-10-23 01:40)
            head.rotation = Quaternion.Slerp(head.rotation, aimed, RollSettle(backAmt));   // (once he's come onto his back)
        }

        void Lying(float dist, float speed)
        {
            bool crawl = speed > 0.05f;
            lyingCrawl = crawl;
            tgt[(int)P.BodyRx] = Mathf.PI / 2f;     // the whole body tipped forward onto its front
            tgt[(int)P.BodyZ] = -0.85f;             // centred over where you are
            tgt[(int)P.Spine] = crawl ? -0.1f : -0.25f;
            tgt[(int)P.Chest] = crawl ? -0.05f : -0.2f;
            tgt[(int)P.Neck] = crawl ? -0.75f : -0.6f;
            tgt[(int)P.HeadX] = crawl ? -0.6f : -0.5f;
            // arms spread, turned in, palms down; forearms on the floor (FitLying)
            tgt[(int)P.RSx] = -1.12f; tgt[(int)P.LSx] = -1.12f;
            tgt[(int)P.RSz] = crawl ? -0.5f : -0.35f; tgt[(int)P.LSz] = crawl ? 0.5f : 0.35f;
            tgt[(int)P.RSy] = crawl ? 0f : 0.4f; tgt[(int)P.LSy] = crawl ? 0f : -0.4f;
            tgt[(int)P.RE] = -1.57f; tgt[(int)P.LE] = -1.57f;
            tgt[(int)P.RWy] = 1.16f; tgt[(int)P.LWy] = -1.16f;
            tgt[(int)P.Curl] = 0f; tgt[(int)P.Thumb] = 0f;
            tgt[(int)P.RA] = 1.35f; tgt[(int)P.LA] = 1.35f;
            tgt[(int)P.RHz] = -0.07f; tgt[(int)P.LHz] = 0.07f;
            if (!crawl) return;

            // each hand pulls back 2·stroke per half turn: matched to how far you went
            crawlPhase += dist * Mathf.PI / (2f * CrawlStroke);
            crawlPhase %= 4f * Mathf.PI;
            float uR = U(crawlPhase), uL = U(crawlPhase + Mathf.PI);
            // legs turned out (no twisting as they move), spread; as an arm reaches, the knee on
            // that side bends - the calf curling in along the floor - and the toes dig in, then
            // the leg straightens, pushing off
            float dR = (1f + Mathf.Cos(Mathf.PI * (uR - 0.5f))) / 2f, dL = (1f + Mathf.Cos(Mathf.PI * (uL - 0.5f))) / 2f;
            tgt[(int)P.RHz] = -0.35f - 0.3f * dR; tgt[(int)P.RHy] = -1.45f; tgt[(int)P.RK] = 0.3f + 1.1f * dR; tgt[(int)P.RA] = 1.35f - 0.9f * dR;
            tgt[(int)P.LHz] = 0.35f + 0.3f * dL; tgt[(int)P.LHy] = 1.45f; tgt[(int)P.LK] = 0.3f + 1.1f * dL; tgt[(int)P.LA] = 1.35f - 0.9f * dL;
            tgt[(int)P.PelvisZ] = 0.07f * (dL - dR);
        }

        // Lying down: the waist rests on the floor (lifting off it only when something else would go
        // through), the forearms (prone) or the crawling hands are solved onto it, and the legs are
        // laid onto it. Everything here is in the model's own space: the floor is y = 0.
        // (2026-11-27 20:28, user: "for on front crawl when holding things the arm stays completly still lets have it move slightly": a hand holding something
        //  lying on his front doesn't crawl, but as he crawls it sways a little with the stroke - the shoulder rocking forward and back and a touch in and out,
        //  the elbow giving - in time with his other arm's pulls (each hand half a turn from the other, as the crawling hands are), eased in as he starts
        //  crawling and out as he stops; gone rolling onto his back. The lift off the floor (LiftHeldOffFloor) comes after, so it can't sway into the ground)
        const float CrawlSwaySx = 0.12f, CrawlSwaySz = 0.05f, CrawlSwayE = 0.1f;
        float heldCrawlW;
        // which held things' arms sway as he crawls (2026-11-28 19:42: none, every arm held still; then, asked which to let back, the user chose all four:
        //  "Torches, Gripped in the fist, Tools, On the palm" - so everything held in the hand sways; only what's carried against him (the chest's child:
        //  under the arm, on the shoulder, in the crook of the arm - the doors among them) is held still. A torch's arm isn't held up lying down: it crawls)
        static bool CrawlSways(Arm a) => a.held != null && a.held.parent != null;
        void HeldCrawlSway(Mode m, float speed, float dt)
        {
            bool crawling = m == Mode.Lying && Time.time >= kneelUntil && speed > 0.05f && backAmt < 0.5f;
            heldCrawlW = Mathf.MoveTowards(heldCrawlW, crawling ? 1f : 0f, dt * 3f);
            if (heldCrawlW <= 0f || m != Mode.Lying) return;
            float w = Mathf.SmoothStep(0f, 1f, heldCrawlW) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.5f, backAmt)));
            if (w <= 0f) return;
            void Sway(Arm a, float off, P sx, P sz, P e)
            {
                float ph = crawlPhase + off;
                // (2026-11-28 17:45, user: "some dont mainly under arm over the shoulder and held to chest": a thing carried against him - under the arm, on the
                //  shoulder, in the crook of the arm, to the chest (the chest's child, not the hand's) - swayed the arm off it. Tried a small wiggle; 17:49, user:
                //  "Go back lets just not move them": that arm is held still)
                if (a.held != null && a.held.parent == chest) return;
                // (2026-11-28 19:42, user: "lets aplie that to all the crawling animations and work back wards on what should move as many shouldent": every held
                //  thing's arm held still crawling, as the door's; those that should sway are let back in one by one (CrawlSways - none yet))
                if (!CrawlSways(a)) return;
                tgt[(int)sx] += w * CrawlSwaySx * Mathf.Sin(ph);
                tgt[(int)sz] += w * CrawlSwaySz * Mathf.Cos(ph) * a.side;
                tgt[(int)e] += w * CrawlSwayE * (Mathf.Sin(ph) - 1f) * 0.5f;
            }
            if (TwoHanded) { Sway(L, Mathf.PI, P.LSx, P.LSz, P.LE); Sway(R, Mathf.PI, P.RSx, P.RSz, P.RE); return; }   // (the tongs: both hands together)
            if (ProneHeldUp && !ToolArmBusy) Sway(L, Mathf.PI, P.LSx, P.LSz, P.LE);
            if (ProneHeldUpR) Sway(R, 0f, P.RSx, P.RSz, P.RE);
        }

        void FitLying(bool crawl)
        {
            float baseY = cur[(int)P.BodyY];
            SetBodyY(baseY);
            SetBodyY(baseY - Lowest(hipsBox, waistBox));
            if (crawl)
            {
                float uR = U(crawlPhase), uL = U(crawlPhase + Mathf.PI);
                Vector2 d = lastDir;
                body.localPosition += Vector3.up * crawlLift;
                DropShoulders(1, Time.deltaTime);
                if (!RArmUp) CrawlArm(R, uR, d); if (!LArmUp) CrawlArm(L, uL, d);
                float low = Lowest(crawlCheck);
                if (low < 0f)
                {
                    crawlLift -= low;
                    body.localPosition -= Vector3.up * low;
                    if (!RArmUp) CrawlArm(R, uR, d); if (!LArmUp) CrawlArm(L, uL, d);
                }
                else if (crawlLift > 0f) crawlLift = Mathf.Max(0f, crawlLift - Mathf.Min(low, 0.25f * Time.deltaTime));
                foreach (var lg in legs) LayCrawlLeg(lg);
            }
            else
            {
                crawlLift = 0f;
                // (the forearms laid on the floor, the shoulders lowered onto it, then the forearms again)
                if (LArmUp) L.resting = false;   // (so it eases back down to the floor from wherever the stroke left it)
                if (RArmUp) R.resting = false;
                if (!RArmUp) RestForearm(R); if (!LArmUp) RestForearm(L);   // (chopping or digging lying down: the tool arm's out ahead, not resting - 2026-10-31)
                DropShoulders(1, Time.deltaTime);
                // the arms swing to where the forearms rest - eased from where they were (the end of lying
                // down), not snapped there: it popped the arms forward at the end of the transition
                foreach (var a in RArmUp ? (LArmUp ? new Arm[0] : new[] { L }) : LArmUp ? new[] { R } : new[] { R, L })   // (both hands on the tongs: neither laid on the floor - 19:46)
                {
                    float want = RestForearm(a);
                    if (!a.resting) { a.restSx = cur[a.side > 0f ? (int)P.RSx : (int)P.LSx]; a.restE0 = cur[a.side > 0f ? (int)P.RE : (int)P.LE]; a.restEW = 0f; a.resting = true; }
                    a.restSx += (want - a.restSx) * Mathf.Min(1f, Time.deltaTime * 8f);
                    ProneArmAt(a, a.restSx);
                    // (the elbow eased onto the floor too, not snapped from where it was - coming back onto his front from his back it jumped: 14:01)
                    a.restEW = Mathf.Min(1f, a.restEW + Time.deltaTime * 4f);
                    float restE = Mathf.Lerp(a.restE0, ProneForearm - a.restSx, Mathf.SmoothStep(0f, 1f, a.restEW));
                    a.elbow.localRotation = XYZ(restE, 0f, 0f);
                    cur[a.side > 0f ? (int)P.RSx : (int)P.LSx] = a.restSx;
                    cur[a.side > 0f ? (int)P.RE : (int)P.LE] = restE;
                }
                RestLeg(RL); RestLeg(LL);
            }
            // what was fitted becomes the pose, so getting up eases from here rather than jumping
            cur[(int)P.BodyY] = body.localPosition.y - crawlLift;
            LiftHeldOffFloor();   // (holding something: the arm turned at the shoulder till it and the thing are clear of the floor - 02:52)
        }

        bool ToolArmBusy => chopW > 0f || digW > 0f;   // (the tool arm (L) swinging the axe or the shovel - not laid on the floor when lying)
        // Lying down with something in hand (2026-11-26 01:56, user: "go back to before we did the new prone animations and just force the hold over the
        // prone mixing them together"): the tool arm keeps the item's own hold (HoldPose's standing branches) over the lying body - not laid on the floor
        // lying still, not crawled with crawling (FitLying) - and the carried things stay where they're carried. A torch keeps its own lying hold (the
        // hand turned thumb up on the floor). (An earlier try that night - propped on the elbow, carried things set on the floor ahead, a chop from the
        // elbow - was undone.) The Player Movement page's '...Prone' poses.
        bool lyingCrawl;
        bool ProneHeldUp => mode == Mode.Lying && (HoldsForced(L) || TwoHanded);   // (on the back and rolling over onto it too - 02:03, user: "lets do the same for on back and rolling over to back": HoldPose after RollInto / BackCrawl)
        bool LArmUp => ToolArmBusy || ProneHeldUp;
        bool HeldForced => HoldsForced(L) || TwoHanded;
        // (2026-11-26, user: "let mirror all hel animations for left hand held items" - chose "Holds only": the other hand (R, his own left) the same as the
        //  tool hand - holding something (not a torch) it keeps the item's own hold lying down, crawling, getting down and up, on the back and rolling over,
        //  lifted clear of the floor on its own, and doesn't hold him up; till then only the tool hand did, and the left hand was laid on the floor and crawled
        //  with its item. The page's '...Prone' poses for the left hand)
        bool HoldsForced(Arm a) => a.heldKind != ItemKind.Empty && !IsTorch(a.heldKind) && a.held != null;
        bool ProneHeldUpR => mode == Mode.Lying && (HoldsForced(R) || TwoHanded);
        bool HeldForcedR => HoldsForced(R) || TwoHanded;
        bool RArmUp => ProneHeldUpR;
        // (2026-11-26 19:46, user: "fix lying down with tongs and hot item it messed up": the tongs are in the other hand (R) with the tool hand (L) joining them -
        //  lying down only L's hold was kept, R was laid on the floor and the tongs went with it, pulled apart from L. Now both hands keep the two-handed tongs hold,
        //  lying, crawling, getting down and up, and on the back; both lifted together clear of the floor; neither holds him up)
        bool TwoHanded => TongsTwo();
        // (2026-11-26 02:52, user: "lets go thu and look for all the ones the clip in to the ground and adjust them the ones held to the chest are fine": lying
        //  on his front with a hold laid over it, the arm and the thing in the hand (a stick, a tool, rope, meat, the tongs...) went down into the floor - so the arm
        //  is turned at the shoulder (its swing forward / back) the least it must be for the arm, the hand and the thing to be clear of the floor, worked out each
        //  frame from the pose and eased in (the pose itself, cur, left as it is); not the things carried against the chest, nor a swing. The page's liftHeldOffFloor.)
        float heldLift;
        float LowArmHeld() { float m = LowArm(L); if (TwoHanded) m = Mathf.Min(m, LowArm(R)); return m; }
        float LowArm(Arm a)
        {
            float m = Low(a.upper);
            foreach (var r in a.subtree) if (r != null) m = Mathf.Min(m, Low(r));
            foreach (var r in a.heldParts) if (r != null) m = Mathf.Min(m, Low(r));
            return m;
        }
        // (14:01: coming back over onto his front - or leaving it - the front's floor fit (FitLying) and the roll's (LowestOnFloor) put him at different heights,
        //  and he dropped or jumped between them in a frame; the difference now eased out over a moment. The page's lieOff)
        bool lieValid, lieFront; float lieOff, lieYPrev;
        void LieSmooth(bool front)
        {
            float y = body.localPosition.y;
            if (lieValid && front != lieFront) lieOff += lieYPrev - y;
            lieFront = front; lieOff *= Mathf.Exp(-Time.deltaTime * 10f);
            if (Mathf.Abs(lieOff) < 0.0005f) lieOff = 0f;
            if (lieOff != 0f) SetBodyY(y + lieOff);
            lieYPrev = body.localPosition.y; lieValid = true;
        }
        // (14:01: the reach's swing at the shoulder for a spot - wrapped so a spot straight up from the chest (ahead of him lying down, on his front or his back)
        //  reads as overhead every frame: it flicked between overhead and down behind him, the arm jumping from one to the other each frame. The page's aimSx)
        static float AimSx(Vector3 d) { float a = Mathf.Atan2(-d.z, -d.y); if (a > 1.6f) a -= 2f * Mathf.PI; return Mathf.Clamp(a, -2.9f, 0.3f); }
        // (lying on his front, ahead along the floor is past AimSx's clamp - taken round the front instead: the prone poke, 2026-11-29 21:38)
        static float AimSxProne(Vector3 d) { float a = Mathf.Atan2(-d.z, -d.y); if (a > 0f) a -= 2f * Mathf.PI; return Mathf.Clamp(a, -4f, -1.8f); }
        void FadeHeldLift()
        {
            if (Mathf.Abs(heldLift) < 0.0005f) { heldLift = 0f; return; }
            heldLift += -heldLift * Mathf.Min(1f, Time.deltaTime * 6f);
            if (HeldForced) L.shoulder.localRotation = XYZ(cur[(int)P.LSx] + heldLift, cur[(int)P.LSy], cur[(int)P.LSz]);
            if (TwoHanded) R.shoulder.localRotation = XYZ(cur[(int)P.RSx] + heldLift, cur[(int)P.RSy], cur[(int)P.RSz]);
        }
        // the left hand's own lift (2026-11-26 - mirrored: its own thing turned clear on its own; the two-handed tongs are lifted together, below)
        float heldLiftR;
        void FadeHeldLiftR()
        {
            if (Mathf.Abs(heldLiftR) < 0.0005f) { heldLiftR = 0f; return; }
            heldLiftR += -heldLiftR * Mathf.Min(1f, Time.deltaTime * 6f);
            if (HoldsForced(R) && !TwoHanded) R.shoulder.localRotation = XYZ(cur[(int)P.RSx] + heldLiftR, cur[(int)P.RSy], cur[(int)P.RSz]);
        }
        static bool LiesOwnArm(ItemKind k) => k == ItemKind.Shovel || k == ItemKind.ScrapShovel || k == ItemKind.FlintKnife;
        void LiftHeldOffFloorR()
        {
            if (TwoHanded || !HoldsForced(R) || backAmt > 0.01f || (R.held != null && R.held.parent == chest)) { heldLiftR = 0f; return; }
            if (placeW > 0f || LiesOwnArm(R.heldKind)) { FadeHeldLiftR(); return; }
            float b = cur[(int)P.RSx], y = cur[(int)P.RSy], z = cur[(int)P.RSz];
            float F(float d) { R.shoulder.localRotation = XYZ(b + d, y, z); return LowArm(R); }
            const float Clear = 0.005f;
            float want = 0f;
            if (F(0f) < Clear)
            {
                float found = float.NaN;
                for (float st = 0.1f; st <= 2.61f && float.IsNaN(found); st += 0.1f)
                {
                    if (F(st) >= Clear) found = st;
                    else if (F(-st) >= Clear) found = -st;
                }
                if (!float.IsNaN(found))
                {
                    float lo = found - 0.1f * Mathf.Sign(found), hi = found;
                    for (int i = 0; i < 10; i++) { float mid = (lo + hi) / 2f; if (F(mid) >= Clear) hi = mid; else lo = mid; }
                    want = hi;
                }
            }
            heldLiftR += (want - heldLiftR) * Mathf.Min(1f, Time.deltaTime * 8f);
            R.shoulder.localRotation = XYZ(b + heldLiftR, y, z);
        }
        void LiftHeldOffFloor()
        {
            LiftHeldOffFloorR();
            if (!HeldForced || ToolArmBusy || backAmt > 0.01f || (L.held != null && L.held.parent == chest)) { heldLift = 0f; return; }
            if (placeW > 0f) { FadeHeldLift(); return; }
            if (LiesOwnArm(L.heldKind)) { FadeHeldLift(); return; }   // (their own lying arm keeps them clear - out ahead on the floor (ShovelProneArm); the lift fought it, the arm twitching: 19:07)   // (putting something down or tossing it: the reach is aimed, not lifted - it flicked from one side to the other each frame: 14:01)
            float b = cur[(int)P.LSx], y = cur[(int)P.LSy], z = cur[(int)P.LSz];
            float bR = cur[(int)P.RSx], yR = cur[(int)P.RSy], zR = cur[(int)P.RSz]; bool two = TwoHanded;
            float F(float d) { L.shoulder.localRotation = XYZ(b + d, y, z); if (two) R.shoulder.localRotation = XYZ(bR + d, yR, zR); return LowArmHeld(); }   // (both hands on the tongs: both turned together)
            const float Clear = 0.005f;
            float want = 0f;
            if (F(0f) < Clear)
            {
                float found = float.NaN;
                for (float st = 0.1f; st <= 2.61f && float.IsNaN(found); st += 0.1f)
                {
                    if (F(st) >= Clear) found = st;
                    else if (F(-st) >= Clear) found = -st;
                }
                if (!float.IsNaN(found))
                {
                    float lo = found - 0.1f * Mathf.Sign(found), hi = found;
                    for (int i = 0; i < 10; i++) { float mid = (lo + hi) / 2f; if (F(mid) >= Clear) hi = mid; else lo = mid; }
                    want = hi;
                }
            }
            heldLift += (want - heldLift) * Mathf.Min(1f, Time.deltaTime * 8f);
            L.shoulder.localRotation = XYZ(b + heldLift, y, z);
            if (two) R.shoulder.localRotation = XYZ(bR + heldLift, yR, zR);
        }
        static readonly float[] ShovelProneArm = { -2.127f, 0.316f, -0.138f, -0.799f, 0.27f, 1.217f };   // (19:38, user: "lets lay the shovel and knike tip pointing towrds the othe r hand": the fist palm down, the tool across in front of him toward his other hand; it was blade forward { -1.533, 1.254, -0.824, -0.54, 1.822, -0.35 })   // (the shovel lying down: out ahead on the floor, blade forward - found by search on the page's rig, 16:36)
        const float GripLieTime = 0.7f;   // (seconds to ease the fist's hold all the way between standing and lying on his front - 2026-11-27 00:08)
        static readonly float[] ProneGripArm = { -2.127f, 0.316f, -0.138f, -0.799f, 0.27f, 1.217f };   // (2026-11-27 00:05, user: "have the palm down like the other one but dont change lieing on back": out ahead along the floor, the fist palm down, as ShovelProneArm - it was propped on the elbow as the torch; on the back it's still the standing grip)   // (a thing gripped in the fist, lying on his front: propped on the elbow as the torch - 2026-11-26 22:29)
        static readonly float[] PronePalmArm = { -2.099f, 0.256f, -0.109f, -0.778f, 0.17f, -1.844f };   // (a thing on the palm lying on his front: the elbow on the floor ahead of the shoulder, the wrist 5 cm up and 25 cm on, palm up, the hand pointing ahead - found by search on the page's rig, 02:07)
        // his lowest point for resting on the floor on the back or rolling over - all of him but the tool arm holding its hold (it doesn't hold him up - 02:03)
        float LowestOnFloor()
        {
            if (!HeldForced && !HeldForcedR) return Lowest(all);
            float m = float.MaxValue;
            foreach (var r in all) if (!(HeldForced && (L.subtree.Contains(r) || r == L.upper)) && !(HeldForcedR && (R.subtree.Contains(r) || r == R.upper))) m = Mathf.Min(m, Low(r));
            return m;
        }   // (holding something the hold is forced for - lying, and getting down and up (01:59))
        void SetBodyY(float y) { var p = body.localPosition; p.y = y; body.localPosition = p; }

        // how far the lowest of these is above the floor (model units; the root is at your feet)
        float Low(Renderer r) => (r.bounds.min.y - root.position.y) / Scale;
        float Lowest(params Renderer[] rs) { float m = float.MaxValue; foreach (var r in rs) m = Mathf.Min(m, Low(r)); return m; }
        float Lowest(List<Renderer> rs) { float m = float.MaxValue; foreach (var r in rs) m = Mathf.Min(m, Low(r)); return m; }

        // the angle between from (still above the floor) and to (below it) where low() reaches 0
        static void SolveDown(System.Action<float> set, System.Func<float> low, float from, float to)
        {
            set(from); if (low() <= 0f) return;
            set(to); if (low() > 0f) return;
            float a = from, b = to;
            for (int i = 0; i < 16; i++) { float m = (a + b) / 2f; set(m); if (low() > 0f) a = m; else b = m; }
            set(a);
        }

        float SY(Arm a) => a.side > 0f ? cur[(int)P.RSy] : cur[(int)P.LSy];
        float SZ(Arm a) => a.side > 0f ? cur[(int)P.RSz] : cur[(int)P.LSz];

        // Shoulders can drop (2026-10-22 22:10): a little way straight down toward the floor, at most
        // ShoulderDrop, eased - lying down until the top of the upper arm rests on the floor (mode 1), getting
        // down or up so a hand that's nearly down reaches it (mode 2); otherwise back up (mode 0).
        const float ShoulderDrop = 0.07f;
        bool shDone;
        void DropShoulders(int mode, float dt)
        {
            shDone = true;
            Vector3 down = chest.InverseTransformDirection(Vector3.down).normalized;   // (straight down, in the chest's own space)
            foreach (var a in arms)
            {
                float want = 0f;
                if (mode == 1)   // (0.065: half the upper arm's thickness; and the upper arm no more than a little into the floor)
                    want = a.drop + Mathf.Min(Mathf.Min((a.shoulder.position.y - root.position.y) / Scale - 0.065f, Low(a.upper) + 0.025f), Low(a.forearm) + 0.01f);   // (nor the forearm)
                else if (mode == 2)
                {
                    float gap = Lowest(a.subtree);
                    bool below = a.wrist.position.y < a.shoulder.position.y - 0.2f * Scale;
                    if (below && gap < a.drop + 0.12f) want = a.drop + gap;
                }
                want = Mathf.Clamp(want, 0f, ShoulderDrop);
                a.drop += (want - a.drop) * Mathf.Min(1f, dt * 8f);
                a.slide += (a.slideTgt - a.slide) * Mathf.Min(1f, dt * 10f);
                a.slideIn += (a.slideInTgt - a.slideIn) * Mathf.Min(1f, dt * 10f);
                // (the shoulder rolled forward and a little in toward the chest when the arm reaches across - the preview's rShF)
                Vector3 slideOff = new Vector3(-Mathf.Sign(a.shoulderBase.x) * (0.35f * a.slide + a.slideIn), 0f, a.slide);
                a.shoulder.localPosition = a.shoulderBase + down * a.drop + slideOff;
            }
        }

        // prone arm: the shoulder swings until the forearm, kept level along the floor, rests on it
        const float ProneArmDown = -1.12f, ProneForearm = -2.69f;
        // (returns the shoulder angle that rests the forearm on the floor; leaves the arm there)
        float RestForearm(Arm a)
        {
            if (ProneArmAt(a, ProneArmDown) >= 0f) return ProneArmDown;   // (straight down can't reach: leave it)
            float lo = -1.7f, hi = ProneArmDown;   // (lo: forward - no further, so lowering the shoulders doesn't throw the arms out ahead; -1.95 until 22:40)
            if (ProneArmAt(a, lo) < 0f) return lo;
            for (int i = 0; i < 16; i++) { float m = (lo + hi) / 2f; if (ProneArmAt(a, m) < 0f) hi = m; else lo = m; }
            ProneArmAt(a, lo);
            return lo;
        }
        float ProneArmAt(Arm a, float v)
        {
            a.shoulder.localRotation = XYZ(v, SY(a), SZ(a));
            a.elbow.localRotation = XYZ(ProneForearm - v, 0f, 0f);
            return Low(a.forearm);
        }

        // prone leg: hip tips the thigh onto the floor, the knee lays the shin on it, the ankle lays
        // the foot flat (top down, toes back)
        void RestLeg(Leg l)
        {
            bool r = l.side > 0f;
            float hy = r ? cur[(int)P.RHy] : cur[(int)P.LHy];
            float hz = r ? cur[(int)P.RHz] : cur[(int)P.LHz];
            float py = cur[(int)P.PelvisY];
            int H = r ? (int)P.RH : (int)P.LH;
            SolveDown(v => { l.hip.localRotation = HipRot(v, py, hy, hz); cur[H] = v; }, () => Low(l.thigh), 0f, -0.5f);
            SolveDown(v => { l.knee.localRotation = XYZ(v, 0f, 0f); cur[H + 3] = v; }, () => Low(l.shin), 0.8f, 0f);
            SolveDown(v => { l.ankle.localRotation = XYZ(v, 0f, 0f); cur[H + 4] = v; cur[H + 5] = 0f; }, () => Low(l.foot), 1.75f, 1f);
        }

        // crawling leg: tipped at the hip until it rests on the floor, then the foot turned (the
        // nearest way from its pose) until it sits on the floor too
        void LayCrawlLeg(Leg l)
        {
            bool r = l.side > 0f;
            int H = r ? (int)P.RH : (int)P.LH;
            float h0 = tgt[H];   // (from the pose itself, not last frame's fitted angle)
            float hy = r ? cur[(int)P.RHy] : cur[(int)P.LHy];
            float hz = r ? cur[(int)P.RHz] : cur[(int)P.LHz];
            float py = cur[(int)P.PelvisY];
            SolveDown(v => { l.hip.localRotation = HipRot(h0 + v, py, hy, hz); cur[H] = h0 + v; }, () => Mathf.Min(Low(l.thigh), Mathf.Min(Low(l.shin), Low(l.foot))), 0.4f, -0.9f);
            float a0 = tgt[H + 4], az = cur[H + 5];
            float best = a0, bestScore = float.MaxValue;
            System.Func<float, float> score = v =>
            {
                l.ankle.localRotation = XYZ(v, 0f, az);
                return Mathf.Abs(Low(l.foot)) + 0.03f * Mathf.Abs(v - a0);
            };
            for (int i = 0; i <= 24; i++) { float v = a0 - 1.2f + 2.4f * i / 24f, sc = score(v); if (sc < bestScore) { bestScore = sc; best = v; } }
            for (float step = 0.04f; step > 0.002f; step /= 2f)
                foreach (float v in new[] { best - step, best + step }) { float sc = score(v); if (sc < bestScore) { bestScore = sc; best = v; } }
            score(best);
            cur[H + 4] = best;
        }

        // crawling arm: the wrist follows its reach-and-pull path ahead of the shoulder, in the way
        // you're crawling. Shoulder swing forward/back, swing out/in and the elbow are solved
        // together (damped least squares, a few steps from last frame's answer).
        void CrawlArm(Arm a, float u, Vector2 d)
        {
            Vector3 sh = root.InverseTransformPoint(a.shoulder.position);
            float lift = u < 1f ? 0.06f * Sin2(Mathf.PI * u) : 0f;
            float p = Path(u, CrawlStroke);
            Vector3 target = new Vector3(sh.x + p * d.x, 0.045f + lift, sh.z + CrawlReach + p * d.y);
            // never further than the arm reaches: in toward the shoulder instead of straining
            float dy = target.y - sh.y;
            Vector2 hz = new Vector2(target.x - sh.x, target.z - sh.z);
            float maxH = Mathf.Sqrt(Mathf.Max(0f, ArmReach * ArmReach - dy * dy));
            if (hz.magnitude > maxH) { hz = hz.normalized * maxH; target.x = sh.x + hz.x; target.z = sh.z + hz.y; }

            float sy = SY(a);
            Vector3 q = a.q;
            System.Func<Vector3, Vector3> err = v =>
            {
                a.shoulder.localRotation = XYZ(v.x, sy, v.z);
                a.elbow.localRotation = XYZ(v.y, 0f, 0f);
                return root.InverseTransformPoint(a.wrist.position) - target;
            };
            for (int it = 0; it < 6; it++)
            {
                Vector3 f = err(q);
                const float h = 1e-3f;
                Vector3 j0 = (err(q + new Vector3(h, 0f, 0f)) - f) / h;
                Vector3 j1 = (err(q + new Vector3(0f, h, 0f)) - f) / h;
                Vector3 j2 = (err(q + new Vector3(0f, 0f, h)) - f) / h;
                // (JᵀJ + λI) δ = -Jᵀf
                const float lam = 0.002f;
                float a00 = Vector3.Dot(j0, j0) + lam, a01 = Vector3.Dot(j0, j1), a02 = Vector3.Dot(j0, j2);
                float a11 = Vector3.Dot(j1, j1) + lam, a12 = Vector3.Dot(j1, j2), a22 = Vector3.Dot(j2, j2) + lam;
                float r0 = -Vector3.Dot(j0, f), r1 = -Vector3.Dot(j1, f), r2 = -Vector3.Dot(j2, f);
                float det = a00 * (a11 * a22 - a12 * a12) - a01 * (a01 * a22 - a12 * a02) + a02 * (a01 * a12 - a11 * a02);
                if (Mathf.Abs(det) < 1e-12f) break;
                float d0 = (r0 * (a11 * a22 - a12 * a12) - a01 * (r1 * a22 - a12 * r2) + a02 * (r1 * a12 - a11 * r2)) / det;
                float d1 = (a00 * (r1 * a22 - a12 * r2) - r0 * (a01 * a22 - a12 * a02) + a02 * (a01 * r2 - r1 * a02)) / det;
                float d2 = (a00 * (a11 * r2 - r1 * a12) - a01 * (a01 * r2 - r1 * a02) + r0 * (a01 * a12 - a11 * a02)) / det;
                Vector3 step = new Vector3(d0, d1, d2);
                float mx = Mathf.Max(Mathf.Abs(d0), Mathf.Max(Mathf.Abs(d1), Mathf.Abs(d2)));
                if (mx > 0.2f) step *= 0.2f / mx;
                q += step;
                q.y = Mathf.Clamp(q.y, -2.6f, -0.15f);   // (the elbow only bends forward)
                q.z = Mathf.Clamp(q.z, -1.2f, 1.2f);
            }
            err(q);
            a.q = q;
            cur[a.side > 0f ? (int)P.RSx : (int)P.LSx] = q.x;
            cur[a.side > 0f ? (int)P.RE : (int)P.LE] = q.y;
            cur[a.side > 0f ? (int)P.RSz : (int)P.LSz] = q.z;
        }

        // ---------------------------------------------------------------- putting it on the joints

        // Blinking (2026-10-23 02:30, user: "make him blink"): every 2.5 - 6 s (now and then twice in a row) the lids
        // drop over the eyes in 0.06 s, stay shut 0.04 s and lift in 0.08 s; otherwise they're scaled to nothing. (The
        // preview's lids and blinkShut are the same.) In first person they're hidden with the head.
        readonly Transform[] lids = new Transform[2];
        readonly Renderer[] lidBoxes = new Renderer[2];
        const float BlinkClose = 0.06f, BlinkHold = 0.04f, BlinkOpen = 0.08f;
        float blinkNext = 1.5f, blinkAt = -9f;
        bool blinkTwice;
        void Blink()
        {
            float t = Time.time;
            if (t >= blinkNext)
            {
                blinkAt = t;
                bool again = !blinkTwice && Random.value < 0.15f;
                blinkTwice = again;
                blinkNext = t + (again ? 0.3f : Random.Range(2.5f, 6f));
            }
            float e = t - blinkAt, shut;
            if (e < 0f || e > BlinkClose + BlinkHold + BlinkOpen) shut = 0f;
            else if (e < BlinkClose) shut = Mathf.SmoothStep(0f, 1f, e / BlinkClose);
            else if (e < BlinkClose + BlinkHold) shut = 1f;
            else shut = 1f - Mathf.SmoothStep(0f, 1f, (e - BlinkClose - BlinkHold) / BlinkOpen);
            foreach (var l in lids) if (l != null) l.localScale = new Vector3(1f, Mathf.Max(0.001f, shut), 1f);
        }

        void Apply()
        {
            body.localPosition = new Vector3(0f, cur[(int)P.BodyY], cur[(int)P.BodyZ]);
            body.localRotation = XYZ(cur[(int)P.BodyRx], 0f, 0f) * Quaternion.AngleAxis(rollSide * RollAngle(backAmt), Vector3.up);   // (rolled over onto the back about the body's length)
            pelvis.localPosition = new Vector3(0f, cur[(int)P.PelvisH], 0f);
            pelvis.localRotation = XYZ(cur[(int)P.PelvisX], cur[(int)P.PelvisY], cur[(int)P.PelvisZ]);
            // (2026-10-24, from the preview: the waist takes WaistFollow of the chest's turn and the chest the rest - the chest ends up
            // turned just as far, the twist spread down through the middle)
            spine.localRotation = XYZ(cur[(int)P.Spine], cur[(int)P.ChestY] * WaistFollow, cur[(int)P.SpineZ]);
            // looking off to the side: the chest turns a quarter of it and the head the rest
            float look = Mathf.Clamp(lookYaw, mode == Mode.Lying ? -50f : -80f, mode == Mode.Lying ? 50f : 80f) * (1f - backAmt);   // (a neck only turns so far; on the back the head is aimed instead)
            float chestShare = pc.Hanging || pc.Mantling ? 0f : 0.25f;   // (on a ledge the chest stays square to the wall: the head alone turns, all of it - the view stops at the head's 80°)
            chest.localRotation = Quaternion.AngleAxis(look * chestShare, Vector3.up) * XYZ(cur[(int)P.Chest], cur[(int)P.ChestY] * (1f - WaistFollow), 0f);
            neck.localRotation = XYZ(cur[(int)P.Neck], 0f, 0f);
            head.localRotation = Quaternion.AngleAxis(look * (1f - chestShare), Vector3.up) * XYZ(cur[(int)P.HeadX], cur[(int)P.HeadY], 0f);

            R.shoulder.localRotation = XYZ(cur[(int)P.RSx], cur[(int)P.RSy], cur[(int)P.RSz]);
            R.elbow.localRotation = XYZ(cur[(int)P.RE], 0f, 0f);
            R.wrist.localRotation = XYZ(cur[(int)P.RWx], cur[(int)P.RWy], 0f);
            L.shoulder.localRotation = XYZ(cur[(int)P.LSx], cur[(int)P.LSy], cur[(int)P.LSz]);
            L.elbow.localRotation = XYZ(cur[(int)P.LE], 0f, 0f);
            L.wrist.localRotation = XYZ(cur[(int)P.LWx], cur[(int)P.LWy], 0f);
            Hand(R); Hand(L);

            // the legs undo the hips' twist, so the feet keep pointing the way they were
            float py = cur[(int)P.PelvisY];
            RL.hip.localRotation = HipRot(cur[(int)P.RH], py, cur[(int)P.RHy], cur[(int)P.RHz]);
            RL.knee.localRotation = XYZ(cur[(int)P.RK], 0f, 0f);
            RL.ankle.localRotation = XYZ(cur[(int)P.RA], 0f, cur[(int)P.RAz]);
            LL.hip.localRotation = HipRot(cur[(int)P.LH], py, cur[(int)P.LHy], cur[(int)P.LHz]);
            LL.knee.localRotation = XYZ(cur[(int)P.LK], 0f, 0f);
            LL.ankle.localRotation = XYZ(cur[(int)P.LA], 0f, cur[(int)P.LAz]);
        }

        void Hand(Arm a)
        {
            float s = a.side, c = cur[(int)P.Curl], t = Mathf.Lerp(Mathf.Lerp(cur[(int)P.Thumb], 1f, a.fist), TorchThumb, a.grip);
            for (int f = 0; f < 4; f++)
                for (int k = 0; k < 3; k++)
                {
                    float held = Mathf.Lerp(TorchGrip[f, k], StickFingers[f, k], a.stickHold);   // (a small or medium stick: the stick grip)
                    a.fingers[f][k].localRotation = XYZ(0f, 0f, s * Mathf.Lerp(Mathf.Lerp(Relaxed[f] * c, 1f, a.fist) * JointBend[k], held, a.grip));   // (fist: every joint curled right in)
                }
            a.thumbBase.localRotation = XYZ(-0.55f + 0.35f * t, 0f, s * (0.25f + 0.85f * t));
            a.thumb2.localRotation = XYZ(0f, 0f, s * 0.9f * t);
            if (a.stickHold > 0f)
            {
                // round a small or medium stick the thumb is set by where its joint and tip go (the preview's stick grip), not curled
                StickThumb(s, out var q1, out var q2);
                float w = a.stickHold * a.grip;
                a.thumbBase.localRotation = Quaternion.Slerp(a.thumbBase.localRotation, q1, w);
                a.thumb2.localRotation = Quaternion.Slerp(a.thumb2.localRotation, q2, w);
            }
            if (a.pinch > 0f)
            {
                // a slice of meat pinched (02:49, user: "ok fix the grip on the meat" - the stick grip's fingers curled through it): the fingers
                // nearly straight along its inner face (PinchCurl of each joint's bend), the thumb laid across its outer face (PinchThumb)
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        a.fingers[f][k].localRotation = Quaternion.Slerp(a.fingers[f][k].localRotation, XYZ(0f, 0f, s * PinchCurl[f] * JointBend[k]), a.pinch);
                ThumbTo(s, PinchThumbKnuckle, PinchThumbTip, out var p1, out var p2);
                a.thumbBase.localRotation = Quaternion.Slerp(a.thumbBase.localRotation, p1, a.pinch);
                a.thumb2.localRotation = Quaternion.Slerp(a.thumb2.localRotation, p2, a.pinch);
            }
            if (a.ropeArm > 0f)
            {
                // palm up under the long rope (2026-11-23 22:50, user: "lets slide it up some and curl the fingers to meet it"): every finger curled
                // LongRopeCurl of each joint's bend, their tips up to the coil's inner turns lying over the hand; the thumb at LongRopeThumb - the Player
                // Movement page's HANDS.ropeArm
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        a.fingers[f][k].localRotation = Quaternion.Slerp(a.fingers[f][k].localRotation, XYZ(0f, 0f, s * LongRopeCurl * JointBend[k]), a.ropeArm);
                a.thumbBase.localRotation = Quaternion.Slerp(a.thumbBase.localRotation, XYZ(-0.55f + 0.35f * LongRopeThumb, 0f, s * (0.25f + 0.85f * LongRopeThumb)), a.ropeArm);
                a.thumb2.localRotation = Quaternion.Slerp(a.thumb2.localRotation, XYZ(0f, 0f, s * 0.9f * LongRopeThumb), a.ropeArm);
            }
            if (HeldScrap(a, LyingShape.ScrapBlade) && a.heldBlock.lyingSize == 1 && a.grip > 0f)   // (the medium only: the large blade in the plain torch grip by its tang since 01:38, the small by its back end since 01:43)
            {
                // a scrap blade held flat in the hand (2026-11-24 01:21, user: "lets straten the fingers out some for these and center them on the
                // hand"): the torch grip's joints at BladeCurl of their bend (the large blade's BladeCurlLarge - its width fills the hand), the thumb
                // over the blade's top edge along its outer face (BladeThumb*) - the Player Movement page's HANDS.bladeGrip / bladeGripL
                bool big = a.heldBlock.lyingSize >= 2;
                float bc = big ? BladeCurlLarge : BladeCurl;
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        a.fingers[f][k].localRotation = Quaternion.Slerp(a.fingers[f][k].localRotation, XYZ(0f, 0f, s * TorchGrip[f, k] * bc), a.grip);
                int bs = Mathf.Clamp(a.heldBlock.lyingSize, 0, 2);
                ThumbTo(s, BladeThumbKnuckle[bs], BladeThumbTip[bs], out var b1, out var b2);
                a.thumbBase.localRotation = Quaternion.Slerp(a.thumbBase.localRotation, b1, a.grip);
                a.thumb2.localRotation = Quaternion.Slerp(a.thumb2.localRotation, b2, a.grip);
            }
            if (HeldCrucibleInArm(a))
            {
                // palm up under the crucible (20:08): flat, a little curled, as under a block
                // the rocks' hand: the fingers folded in (2026-11-29, user: "Lets fold the fingers in" - the page's 'cradleFold' hand)
                bool rockHand = a.held != null && (a.held.name == "Carried Rock" || a.held.name == "Carried Medium Rock");
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        a.fingers[f][k].localRotation = XYZ(0f, 0f, s * (rockHand ? RockFingers : CrucibleFingers[f]) * JointBend[k]);
                float ct = rockHand ? RockThumb : CrucibleThumb;
                a.thumbBase.localRotation = XYZ(-0.55f + 0.35f * ct, 0f, s * (0.25f + 0.85f * ct));
                a.thumb2.localRotation = XYZ(0f, 0f, s * 0.9f * ct);
            }
            if (RotIronPiece.IsPipe(a.heldKind) && a.grip > 0f)   // (any length - 2026-11-25 21:18)
            {
                // the pipe's grip opened round its 0.075 (15:08 - see PipeCurl)
                for (int f = 0; f < 4; f++)
                    for (int k = 0; k < 3; k++)
                        a.fingers[f][k].localRotation = Quaternion.Slerp(a.fingers[f][k].localRotation, XYZ(0f, 0f, s * TorchGrip[f, k] * PipeCurl), a.grip);
                ThumbTo(s, PipeThumbKnuckle, PipeThumbTip, out var pp1, out var pp2);
                a.thumbBase.localRotation = Quaternion.Slerp(a.thumbBase.localRotation, pp1, a.grip);
                a.thumb2.localRotation = Quaternion.Slerp(a.thumb2.localRotation, pp2, a.grip);
            }
        }
        const float BladeCurl = 0.55f, BladeCurlLarge = 0.25f;
        // (round the Rot Iron Pipe - 2026-11-24 15:08, user: "fix the grip on the pipe": 0.075 thick since 15:05, the torch grip's fingers, fitted to 0.05,
        //  sank into it: the torch grip's joints at PipeCurl of their bend, the thumb laid along the pipe's top face (PipeThumb*), the pipe's middle PipeGripOut
        //  further out from the palm - the Player Movement page's HANDS.pipeGrip / PIPE_GRIP_OUT)
        const float PipeCurl = 0.75f, PipeGripOut = 0.0125f;
        static readonly Vector3 PipeThumbKnuckle = new Vector3(0.040f, -0.052f, 0.050f), PipeThumbTip = new Vector3(0.079f, -0.057f, 0.046f);
        // (the thumb on the blade's thick back, its top edge since the flip at 01:33, reaching forward along it - by size, small / medium / large)
        static readonly Vector3[] BladeThumbKnuckle = { new Vector3(0.035f, -0.0427f, 0.065f), new Vector3(0.035f, -0.0365f, 0.065f), new Vector3(0.035f, -0.029f, 0.065f) },
            BladeThumbTip = { new Vector3(0.045f, -0.0555f, 0.075f), new Vector3(0.045f, -0.043f, 0.075f), new Vector3(0.045f, -0.028f, 0.075f) };
        // the slice pinched (the preview's HANDS.pinch): each finger's curl, the thumb's joint and tip (x times the arm's side)
        static readonly float[] PinchCurl = { 0.04f, 0.05f, 0.07f, 0.1f };
        static readonly Vector3 PinchThumbKnuckle = new Vector3(0.05f, -0.05f, 0.055f), PinchThumbTip = new Vector3(0.058f, -0.085f, 0.05f);
        static void ThumbTo(float s, Vector3 knuckle, Vector3 tipAt, out Quaternion q1, out Quaternion q2)
        {
            var bas = new Vector3(0.012f * s, -0.03f, 0.043f);
            var kn = new Vector3(knuckle.x * s, knuckle.y, knuckle.z);
            var tip = new Vector3(tipAt.x * s, tipAt.y, tipAt.z);
            var d1 = (kn - bas).normalized;
            q1 = Quaternion.FromToRotation(Vector3.down, d1);
            var mid = bas + d1 * 0.038f;
            var d2 = Quaternion.Inverse(q1) * (tip - mid).normalized;
            q2 = Quaternion.FromToRotation(Vector3.down, d2);
        }
        // the plank square on the palm: its size (model units for its cube), and how far its bottom sits out from the palm - 6 mm more than a
        // block's, so the block hand's curled fingertips stay clear under it (the Player Movement page's check)
        const float HeldSquareSize = 0.34f, SquareOnPalm = 0.036f;

        // The stick grip (2026-10-26, from the Player Movement page's Hold stick, user: "let's make sure the game uses these for holding
        // the items"): the fingers' joints fitted round a stick 0.03 - 0.035 thick at StickGripAt, and the thumb's joint and tip placed over
        // its outer top edge, clear of it (refitted 01:41 to the thinner sticks: "make the thumb not clip on both small and medium"). The
        // large stick, 0.05 thick like a torch's, takes the torch grip instead.
        static readonly float[,] StickFingers = {   // (StickGrip is the Dark Player's stick's spot in the fist, below)
            { 0.45f, 0.9f, 0.7f }, { 0.45f, 1.1f, 0.65f }, { 0.45f, 0.95f, 0.7f }, { 0.4f, 0.65f, 0.5f } };
        static readonly Vector3 StickThumbKnuckle = new Vector3(0.0439f, -0.0497f, 0.0495f), StickThumbTip = new Vector3(0.0615f, -0.0733f, 0.0441f);   // (x times the arm's side)
        static readonly Vector2 StickGripAt = new Vector2(0.031f, -0.096f);   // (x times the arm's side)
        // the thumb's two turns that put its joint and tip on those points (the thumb hangs straight down from its base: 0.038, then 0.03)
        static void StickThumb(float s, out Quaternion q1, out Quaternion q2)
        {
            var bas = new Vector3(0.012f * s, -0.03f, 0.043f);
            var kn = new Vector3(StickThumbKnuckle.x * s, StickThumbKnuckle.y, StickThumbKnuckle.z);
            var tip = new Vector3(StickThumbTip.x * s, StickThumbTip.y, StickThumbTip.z);
            var d1 = (kn - bas).normalized;
            q1 = Quaternion.FromToRotation(Vector3.down, d1);
            var mid = bas + d1 * 0.038f;
            var d2 = Quaternion.Inverse(q1) * (tip - mid).normalized;
            q2 = Quaternion.FromToRotation(Vector3.down, d2);
        }

        // The held sticks' sizes (model units): small, medium, large - their length, thickness and how far their middle sits up the hand's
        // forward axis from the grip (01:27 "a bit large for what they are", 01:28 "held from the middle", 01:41 the medium "up some")
        static readonly float[] HeldStickLen = { 0.3f, 0.55f, 0.8f }, HeldStickThick = { 0.03f, 0.035f, 0.05f }, HeldStickMid = { 0f, 0.08f, 0f };
        const float CrudeStickThick = 0.05f;   // (every crude stick, and the rods and the pipe matched to them, as thick as the large - in the torch grip - 2026-11-23 22:25)
        static readonly Dictionary<(int, float), Mesh> heldStickMeshes = new Dictionary<(int, float), Mesh>();

        // A stick's item model (LyingModels.ItemMesh, as DroppedItems has it: every three corners a triangle, each box five faces of two
        // triangles, the stick itself the first box, a twig after it) made into the one in the hand, in the wrist's own space:
        //  - its length (the model's x) along the wrist's forward axis (z) at HeldStickLen, thinned across to HeldStickThick - a twig keeps
        //    its place along the stick but is only thinned, so it's square in section like the stick;
        //  - an underside on every box (the lying models have none - they rest on the ground - so turned in the hand you saw into the
        //    hollow stick: 01:33, "the stick texture is messed up");
        //  - each face's bark laid afresh in square pixels of one size - two across a sixteenth of its thickness, as on the ground - a whole
        //    number along each edge, starting on a whole pixel, the grain the way the model has it (01:46-01:50, "update the textures on
        //    the stick to match the models", "make the textures pixel - not stretched - and fit the sides"). A face longer than the tile
        //    (32 pixels: the large stick's sides) is cut in pieces along it, so the bark runs on instead of stretching.
        // The arm with side -1 gets it mirrored (and its triangles turned back round).
        static Mesh HeldStickMesh(Mesh item, int size, float side, bool leg = false)
        {
            if (heldStickMeshes.TryGetValue((size + (leg ? 3 : 0), side), out var have) && have != null) return have;   // (a spider leg's apart - 2026-11-07 21:37)
            var v = item.vertices; var uv = item.uv;
            if (v == null || uv == null || v.Length < 30 || uv.Length != v.Length) return null;
            int nb = v.Length / 30;
            var min = v[0]; var max = v[0];
            foreach (var p in v) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            float zLo = float.MaxValue, zHi = float.MinValue;
            for (int i = 0; i < 30; i++) { zLo = Mathf.Min(zLo, v[i].z); zHi = Mathf.Max(zHi, v[i].z); }
            float bodyZ = (zLo + zHi) * 0.5f, cx = (min.x + max.x) * 0.5f, cy = (min.y + max.y) * 0.5f;
            float kx = HeldStickLen[size] / Mathf.Max(0.0001f, max.x - min.x), ky = HeldStickThick[size] / Mathf.Max(0.0001f, max.y - min.y);
            var boxMid = new float[nb];
            for (int bx = 0; bx < nb; bx++)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (int i = bx * 30; i < bx * 30 + 30; i++) { lo = Mathf.Min(lo, v[i].x); hi = Mathf.Max(hi, v[i].x); }
                boxMid[bx] = (lo + hi) * 0.5f;
            }
            var grip = size == 2 ? TorchGripAt : StickGripAt;
            var origin = new Vector3(grip.x * side, grip.y, HeldStickMid[size]);
            Vector3 Place(Vector3 p, int bx)
            {
                float along = bx == 0 || leg ? (p.x - cx) * kx : (boxMid[bx] - cx) * kx + (p.x - boxMid[bx]) * ky;   // (a spider leg: every segment along its length - 2026-11-07 21:45)
                return origin + new Vector3(-(p.z - bodyZ) * ky * side, (p.y - cy) * ky, along);
            }
            // the faces as quads (a, b, c, d - a quad's corners come a, b, c, a, c, d), with the texture spot each started on
            var quads = new List<(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvB, Vector2 uvD)>();
            for (int bx = 0; bx < nb; bx++)
            {
                int q0 = bx * 30;
                for (int f = 0; f < 5; f++)
                {
                    int q = q0 + f * 6;
                    quads.Add((Place(v[q], bx), Place(v[q + 1], bx), Place(v[q + 2], bx), Place(v[q + 5], bx), uv[q], uv[q + 1], uv[q + 5]));
                }
                // its underside: the top's corners (the box's first face) dropped to its bottom, wound the other way
                float y0 = float.MaxValue;
                for (int i = q0; i < q0 + 30; i++) y0 = Mathf.Min(y0, v[i].y);
                Vector3 Down(Vector3 p) => new Vector3(p.x, y0, p.z);
                quads.Add((Place(Down(v[q0]), bx), Place(Down(v[q0 + 5]), bx), Place(Down(v[q0 + 2]), bx), Place(Down(v[q0 + 1]), bx), uv[q0], uv[q0 + 5], uv[q0 + 1]));
            }
            int th = size == 2 ? 2 : 1;
            float px = HeldStickThick[size] / (2f * th);   // (one bark pixel, in model units)
            const float Tile = 32f;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var nrms = new List<Vector3>(); var tans = new List<Vector4>(); var tris = new List<int>();
            foreach (var (qa, qb, qc, qd, uvA, uvB, uvD) in quads)
            {
                // which edge the texture's u runs along (the grain - the model's choice): a->d or a->b
                bool uAlongD = Mathf.Abs(uvD.x - uvA.x) >= Mathf.Abs(uvB.x - uvA.x);
                Vector3 eU = uAlongD ? qd - qa : qb - qa, eV = uAlongD ? qb - qa : qd - qa;
                int nU = Mathf.Max(1, Mathf.RoundToInt(eU.magnitude / px)), nV = Mathf.Max(1, Mathf.RoundToInt(eV.magnitude / px));
                float v0 = Mathf.Floor(uvA.y * Tile + 0.001f) / Tile;
                v0 = Mathf.Min(v0, 1f - nV / Tile);
                int pieces = Mathf.CeilToInt(nU / Tile);
                var nrm = Vector3.Cross(qb - qa, qc - qa).normalized;
                if (side < 0f) nrm = -nrm;
                var t1 = eU.normalized; var t2 = eV.normalized;
                float tw = Vector3.Dot(Vector3.Cross(nrm, t1), t2) >= 0f ? 1f : -1f;
                int done = 0;
                for (int k = 0; k < pieces; k++)
                {
                    int n = Mathf.Min((int)Tile, nU - done);
                    float f0 = done / (float)nU, f1 = (done + n) / (float)nU;
                    float u0 = pieces > 1 ? 0f : Mathf.Min(Mathf.Floor(uvA.x * Tile + 0.001f) / Tile, 1f - n / Tile);
                    // the piece's corners: p00 at (f0, 0), p10 at (f1, 0), p11 at (f1, 1), p01 at (f0, 1) along (eU, eV)
                    Vector3 p00 = qa + eU * f0, p10 = qa + eU * f1, p11 = p10 + eV, p01 = p00 + eV;
                    Vector2 w00 = new Vector2(u0, v0), w10 = new Vector2(u0 + n / Tile, v0), w11 = new Vector2(u0 + n / Tile, v0 + nV / Tile), w01 = new Vector2(u0, v0 + nV / Tile);
                    // wound as the face was (its normal out), turned round for the mirrored hand
                    bool flip = Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), nrm) < 0f;
                    int at = verts.Count;
                    verts.Add(p00); verts.Add(p10); verts.Add(p11); verts.Add(p01);
                    uvs.Add(w00); uvs.Add(w10); uvs.Add(w11); uvs.Add(w01);
                    for (int i = 0; i < 4; i++) { nrms.Add(nrm); tans.Add(new Vector4(t1.x, t1.y, t1.z, tw)); }
                    if (!flip) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                    else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
                    done += n;
                }
            }
            var mesh = new Mesh { name = "Held Stick " + size };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetNormals(nrms); mesh.SetTangents(tans);
            var col = new Color[verts.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow, as the dropped model)
            mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            heldStickMeshes[(size + (leg ? 3 : 0), side)] = mesh;
            return mesh;
        }

        // The crude sticks (2026-10-26, user: "I've added new types of sticks so let's slide them in to use the same as the others"): the
        // Crude Short, Medium and Large Stick (and their birch woods) held as the Small, Medium and Large Stick are - 0, 1, 2; -1 for anything else.
        static int CrudeStickSize(ItemKind k) =>
            k == ItemKind.CrudeShortStick || k == ItemKind.CrudeBirchShortStick ? 0 :
            k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeBirchMediumStick ? 1 :
            k == ItemKind.CrudeStick || k == ItemKind.CrudeBirchStick ? 2 : -1;

        static readonly Dictionary<(int, float), Mesh> heldCrudeStickMeshes = new Dictionary<(int, float), Mesh>();

        // A crude stick in the hand, in the wrist's own space, made the way HeldStickMesh makes the others: HeldStickLen long along the
        // wrist's forward axis, its middle on the grip (the stick grip's spot for short and medium, the torch grip's for the large),
        // HeldStickThick square across. It's a plain square-cut strip, so it's built as one box here rather than from its item model
        // (whose 2 x 2 x 16 proportions would make it twice as thick as the others in the hand). It's painted from the cut logs' sheet
        // in square pixels, as the crude sticks' own models are (CrudeStickModel's layout: 64 x 64, four pixels across a face):
        // split wood along its four long faces (top from v 6, bottom from 20, edges from 28, u from 2 - 28 pixels long, so a longer
        // face is laid in pieces), end grain on its ends (u 40, v 42).
        static Mesh HeldCrudeStickMesh(int size, float side)
        {
            if (heldCrudeStickMeshes.TryGetValue((size, side), out var have) && have != null) return have;
            // (all three CrudeStickThick, in the torch grip - 2026-11-23 22:25, user: "lets make the crude sticks all the same thickness" (chose: 0.05,
            //  the large's); the short and medium were HeldStickThick 0.03 / 0.035 in the stick grip)
            float L = HeldStickLen[size], T = CrudeStickThick, h = T * 0.5f;
            var grip = TorchGripAt;
            var c = new Vector3(grip.x * side, grip.y, 0f);
            const float Sheet = 64f, Strip = 28f, Inset = 0.01f;
            float px = T / 4f;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var nrms = new List<Vector3>(); var tans = new List<Vector4>(); var tris = new List<int>();
            void Quad(Vector3 p00, Vector3 p10, Vector3 p11, Vector3 p01, Vector3 n, float u0, float v0, float du, float dv)
            {
                int at = verts.Count;
                verts.Add(p00); verts.Add(p10); verts.Add(p11); verts.Add(p01);
                uvs.Add(new Vector2((u0 + Inset) / Sheet, (v0 + Inset) / Sheet)); uvs.Add(new Vector2((u0 + du - Inset) / Sheet, (v0 + Inset) / Sheet));
                uvs.Add(new Vector2((u0 + du - Inset) / Sheet, (v0 + dv - Inset) / Sheet)); uvs.Add(new Vector2((u0 + Inset) / Sheet, (v0 + dv - Inset) / Sheet));
                var t = (p10 - p00).normalized;
                float tw = Vector3.Dot(Vector3.Cross(n, t), (p01 - p00).normalized) >= 0f ? 1f : -1f;
                for (int i = 0; i < 4; i++) { nrms.Add(n); tans.Add(new Vector4(t.x, t.y, t.z, tw)); }
                // wound so the face looks out along n (as the crude sticks' models wind theirs)
                if (Vector3.Dot(Vector3.Cross(p10 - p00, p11 - p00), n) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
            }
            // the four long faces: each an "across" direction a (its normal) and b (the face's width), run along z in pieces
            int nU = Mathf.Max(1, Mathf.RoundToInt(L / px));
            var faces = new (Vector3 n, Vector3 b, float v)[] { (Vector3.up, Vector3.right, 6f), (Vector3.down, Vector3.right, 20f), (Vector3.right, Vector3.up, 28f), (Vector3.left, Vector3.up, 28f) };
            foreach (var (n, b, v0) in faces)
            {
                int done = 0;
                while (done < nU)
                {
                    int k = Mathf.Min((int)Strip, nU - done);
                    float z0 = -L * 0.5f + L * done / nU, z1 = -L * 0.5f + L * (done + k) / nU;
                    Vector3 o = c + n * h - b * h;
                    Quad(o + Vector3.forward * z0, o + Vector3.forward * z1, o + Vector3.forward * z1 + b * T, o + Vector3.forward * z0 + b * T, n, 2f, v0, k, 4f);
                    done += k;
                }
            }
            // the two ends: end grain
            foreach (float e in new[] { -1f, 1f })
            {
                var n = Vector3.forward * e; var o = c + n * (L * 0.5f) - Vector3.right * h - Vector3.up * h;
                Quad(o, o + Vector3.right * T, o + Vector3.right * T + Vector3.up * T, o + Vector3.up * T, n, 40f, 42f, 4f, 4f);
            }
            var mesh = new Mesh { name = "Held Crude Stick " + size };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetNormals(nrms); mesh.SetTangents(tans);
            var col = new Color[verts.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow, as the dropped model)
            mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            heldCrudeStickMeshes[(size, side)] = mesh;
            return mesh;
        }

        // ================================================================== holding a torch

        // The torch grip: each finger's three joints fitted round the held torch's stick (0.05 thick,
        // its middle at TorchGripAt in the wrist's space - just past the palm, on its inside), and the
        // thumb over the front of it. (Fitted numerically, the same way as the preview's stick grip.)
        static readonly float[,] TorchGrip = { { 0.4f, 0.4f, 0.7f }, { 0.4f, 0.55f, 0.75f }, { 0.4f, 0.45f, 0.7f }, { 0.4f, 0.15f, 0.6f } };
        const float TorchThumb = 0.6f;
        static readonly Vector2 TorchGripAt = new Vector2(0.042f, -0.1f);   // (x times the arm's side)
        // the held torch is the placed torch's own model at this size (its stick 0.07 blocks thick
        // becomes 0.041 - 0.05 of the body's units - to fit the hand), held a third of the way up the stick
        const float TorchSize = 0.59f, TorchGripUp = 0.07f;

        static ItemKind TorchIn(ItemStack s) =>
            !s.IsEmpty && (s.kind == ItemKind.Torch || s.kind == ItemKind.PutOutTorch || s.kind == ItemKind.UnlitTorch || s.kind == ItemKind.BurntTorch) ? s.kind : ItemKind.Empty;   // (a burnt down one too - 2026-11-04, user: "lets just make it a burnt down tourch")
        const float BurntTorchSlide = 0.022f;   // (how far a burnt down torch sits further up out of the fist than a whole one - 2026-11-23 22:11, 0.05; since 22:14, user: "lets have the msit even in the grip" (chose: centred in the fist) its middle on the fist's - the stub as long as the fist is wide, its ends flush with the fingers, measured on the Player Movement page)
        const float HeldSeedBack = 0.035f;   // (a seed slid back from the fingers to the palm's middle - 2026-11-23 23:37: the palm runs 0 .. -0.09 along the wrist, the seed was at -0.08)
        const float HeldSeedDown = 0.012f;   // (a seed lowered onto the palm - 2026-11-23 23:04 0.02, which sank it into the palm; 23:07, user: "no now they sit in the hand not on it": the palm's face under it is 0.0175 out, so its foot just on it)
        const float HeldConeScale = 0.26f, HeldConeOut = 0.035f;   // (a pine cone in the fist - 2026-11-23 22:59)
        // the scrap metal in the hand (2026-11-24 00:08, user: "ok lets make better held animations for all scrap metel"; chose: the lumps gripped in
        // the fist, the plates pinched by an edge hanging at his side, the blades held as the knife): the Player Movement page's SCRAP_* holds
        const float HeldScrapLumpScale = 0.16f, HeldScrapLumpShow = 0.0965f, HeldScrapPlateScale = 0.32f, HeldScrapPlateIn = 0.02f, HeldScrapBladeScale = 0.32f, HeldScrapBladeGrip = 2.5f / 16f;   // (the blade 0.05 thick, the torch grip's; its back end at the back of the fist)
        static bool HeldScrap(Arm a, LyingShape sh) => a.heldKind == ItemKind.Block && a.heldBlock != null && a.heldBlock.lying == sh && !(sh == LyingShape.ScrapPlate && a.heldBlock.lyingSize >= 1);   // (the medium and large plates under the arm - 2026-11-24 00:41)
        // the Large Iron Scrap Plate under the arm, bigger (2026-11-24 00:16, user: "ok lets make the Large Iron Scrap Plate held under the arm and bigger"):
        // as the crude plank lies there (PlankArm) - its length forward, its thin side across against the ribs, its width up - at HeldScrapPlateUnder,
        // its inner face where the plank's is (chest x -0.247), its top where the plank's is (y 0.10, under the armpit), its middle z 0.1; the Player
        // Movement page's SCRAP_PLATE_UNDER
        // (2026-11-24 00:41, user: "ok fix the hand clipping by placing the fingers on the front also do one like this for medium scrap plat as well and one
        // for the small like the plank square": its front edge set back to PlateUnderFront, just behind where the relaxed hand's fingers lie, so they rest
        // across its front edge instead of sinking into it (its middle was at z 0.1, its front 0.311, the fingertips at 0.28-0.31); the Medium plate
        // carried the same way at the same scale, its front edge and top where the large one's are; the Small plate flat on the palm as the plank
        // square (HeldScrapPlateOnPalm) - the Player Movement page's SCRAP_PLATE_UNDER.front / platePalm)
        const float RotPlateBackMedium = 0.08f;   // (the Medium and Half Medium Rot Iron Plates slid this much further back, under the arm - 2026-11-24 03:17, user: "lets slide the Half Medium Rot Iron Plate and Medium Rot Iron Plate under the arm more")
        const float HeldRotPlateSide = 0.58f;   // (the Rot Iron Plate under the arm, this across - 2026-11-24 02:56; 0.36 till 03:01, user: "make it bigger"; 0.46 till 03:03, "bigger")
        const float HeldScrapPlateUnder = 0.45f, PlateUnderInner = -0.247f, PlateUnderTop = 0.10f, PlateUnderFront = 0.262f, PlateUnderBackM = 0.04f;   // (PlateUnderBackM: the medium plate slid that much further back - 2026-11-24 01:10, user: "can we slide it back soem")
        // a lying model closed underneath (2026-11-24 00:34, user, of the Large Iron Scrap Plate under the arm: "the faces are wrong it should be
        // a flat face nor weird divits inward"): LyingModels' boxes leave out the face on the ground, so held up on edge the plate's underside was
        // open and showed the inside of every row. Each upward face is copied down to the model's lowest y, facing down (its winding turned),
        // with the same texture placement - one flat back. Made once per mesh.
        // where a scrap blade sits in the hand (2026-11-24 01:16; centred 01:21): its middle along its length, its underside (lowest y), and centred across
        // on its width at its middle - the faces spanning the middle two grips either way (a row's box has corners only at its ends). Made once per mesh
        const float HeldBladePalm = 0.0195f, HeldBladeAcross = -0.09f, HeldBladeAcrossLarge = -0.1f;   // (the palm's face 0.0175, 2 mm off it; the knuckles' line; the large a centimetre lower, its top edge clear of the thumb's root)
        static readonly Dictionary<Mesh, Vector3> bladeGrips = new Dictionary<Mesh, Vector3>(), tangGrips = new Dictionary<Mesh, Vector3>();
        // a blade held by its back end (01:38 the large's tang, 01:43 the small): centreCells in from its back end (cells of 1.25/16 - the lying models'
        // scale), centred on the faces within its first handleCells - the large 2.5 of its five-cell tang, the small 2 of its first four
        static Vector3 TangGripPoint(Mesh m, float centreCells, float handleCells)
        {
            if (tangGrips.TryGetValue(m, out var g)) return g;
            var bb = m.bounds; const float u = 1.25f / 16f;
            g = new Vector3(bb.min.x + centreCells * u, bb.center.y, bb.center.z);
            if (m.isReadable)
            {
                var v = new List<Vector3>(); m.GetVertices(v);
                float xa = bb.min.x, xb = bb.min.x + handleCells * u, y0 = float.MaxValue, y1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var t = new List<int>(); m.GetTriangles(t, sm);
                    for (int i = 0; i + 2 < t.Count; i += 3)
                    {
                        Vector3 p0 = v[t[i]], p1 = v[t[i + 1]], p2 = v[t[i + 2]];
                        if (Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) < xa || Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) > xb) continue;
                        y0 = Mathf.Min(y0, Mathf.Min(p0.y, Mathf.Min(p1.y, p2.y))); y1 = Mathf.Max(y1, Mathf.Max(p0.y, Mathf.Max(p1.y, p2.y)));
                        z0 = Mathf.Min(z0, Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z))); z1 = Mathf.Max(z1, Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z)));
                    }
                }
                if (z0 <= z1) g = new Vector3(bb.min.x + centreCells * u, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f);
            }
            tangGrips[m] = g;
            return g;
        }
        static Vector3 BladeGripPoint(Mesh m)
        {
            if (bladeGrips.TryGetValue(m, out var g)) return g;
            var bb = m.bounds;
            g = new Vector3(bb.center.x, bb.min.y, bb.center.z);
            if (m.isReadable)
            {
                var v = new List<Vector3>(); m.GetVertices(v);
                float h = 2f * HeldScrapBladeGrip + 1e-4f, cx = bb.center.x, z0 = float.MaxValue, z1 = float.MinValue;
                for (int sm = 0; sm < m.subMeshCount; sm++)
                {
                    var t = new List<int>(); m.GetTriangles(t, sm);
                    for (int i = 0; i + 2 < t.Count; i += 3)
                    {
                        Vector3 p0 = v[t[i]], p1 = v[t[i + 1]], p2 = v[t[i + 2]];
                        if (Mathf.Max(p0.x, Mathf.Max(p1.x, p2.x)) < cx - h || Mathf.Min(p0.x, Mathf.Min(p1.x, p2.x)) > cx + h) continue;
                        z0 = Mathf.Min(z0, Mathf.Min(p0.z, Mathf.Min(p1.z, p2.z))); z1 = Mathf.Max(z1, Mathf.Max(p0.z, Mathf.Max(p1.z, p2.z)));
                    }
                }
                if (z0 <= z1) g = new Vector3(cx, bb.min.y, (z0 + z1) * 0.5f);
            }
            bladeGrips[m] = g;
            return g;
        }
        static readonly Dictionary<Mesh, Mesh> closedUndersides = new Dictionary<Mesh, Mesh>();
        static Mesh ClosedUnderside(Mesh src)
        {
            if (src == null) return null;
            if (closedUndersides.TryGetValue(src, out var done) && done != null) return done;
            if (!src.isReadable) return src;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tan = new List<Vector4>(); var col = new List<Color>();
            src.GetVertices(v); src.GetNormals(n); src.GetUVs(0, uv); src.GetTangents(tan); src.GetColors(col);
            int vc = v.Count; if (vc == 0 || n.Count != vc) return src;
            float y0 = float.MaxValue; foreach (var p in v) y0 = Mathf.Min(y0, p.y);
            var subs = new List<int>[src.subMeshCount];
            for (int sm = 0; sm < src.subMeshCount; sm++)
            {
                var t = new List<int>(); src.GetTriangles(t, sm);
                int count = t.Count;
                for (int i = 0; i + 2 < count; i += 3)
                {
                    int i0 = t[i], i1 = t[i + 1], i2 = t[i + 2];
                    if (n[i0].y < 0.9f || n[i1].y < 0.9f || n[i2].y < 0.9f) continue;
                    foreach (int k in new[] { i0, i2, i1 })
                    {
                        t.Add(v.Count);
                        v.Add(new Vector3(v[k].x, y0, v[k].z)); n.Add(Vector3.down);
                        if (uv.Count >= vc) uv.Add(uv[k]);
                        if (tan.Count >= vc) tan.Add(tan[k]);
                        if (col.Count >= vc) col.Add(col[k]);
                    }
                }
                subs[sm] = t;
            }
            var m = new Mesh { name = src.name + " (closed)" };
            if (v.Count > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n);
            if (uv.Count == v.Count) m.SetUVs(0, uv);
            if (tan.Count == v.Count) m.SetTangents(tan);
            if (col.Count == v.Count) m.SetColors(col);
            m.subMeshCount = subs.Length;
            for (int sm = 0; sm < subs.Length; sm++) m.SetTriangles(subs[sm], sm);
            m.RecalculateBounds();
            closedUndersides[src] = m;
            return m;
        }
        static bool HeldPane(Arm a) => a.heldKind == ItemKind.Block && a.heldBlock != null && a.heldBlock.pane;
        // the whole crude door as one mesh - both halves shut, facing +z, the top half up a block, each v halved into the front's whole texture (0 - 1; the
        // block shader's two looks, v 0 - 2, made one picture), for the dropped things' material - the door carried under the arm (2026-11-28 20:26)
        static Mesh wholeDoorMesh;
        static Mesh WholeDoorMesh()
        {
            if (wholeDoorMesh != null) return wholeDoorMesh;
            var vs = new List<Vector3>(); var ns = new List<Vector3>(); var us = new List<Vector2>(); var tris = new List<int>();
            Vector3[] fn = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            for (int half = 0; half < 2; half++)
                foreach (var q in DoorShape.QuadsFor(0, false, half == 1))
                {
                    int b = vs.Count; var up = Vector3.up * half;
                    vs.Add(q.c0 + up); vs.Add(q.c1 + up); vs.Add(q.c2 + up); vs.Add(q.c3 + up);
                    us.Add(new Vector2(q.u0.x, q.u0.y * 0.5f)); us.Add(new Vector2(q.u1.x, q.u1.y * 0.5f)); us.Add(new Vector2(q.u2.x, q.u2.y * 0.5f)); us.Add(new Vector2(q.u3.x, q.u3.y * 0.5f));
                    var n = fn[q.face]; ns.Add(n); ns.Add(n); ns.Add(n); ns.Add(n);
                    tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
                }
            var m = new Mesh { name = "Whole Crude Door" };
            m.SetVertices(vs); m.SetNormals(ns); m.SetUVs(0, us); m.SetTriangles(tris, 0); m.RecalculateBounds();
            if (vs.Count > 0) { var cols = new Color[vs.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.black; m.colors = cols; }   // (as DroppedItems.StairMesh)
            m.RecalculateTangents();
            return wholeDoorMesh = m;
        }
        static bool HeldDoor(Arm a) => a.heldKind == ItemKind.Block && a.heldBlock != null && a.heldBlock.door;   // (a crude door, under the arm - 2026-11-28 19:36)   // (a Glass Pane, under the arm - 2026-11-24 05:31)
        static bool HeldBigPlate(Arm a) => a.heldKind == ItemKind.Block && a.heldBlock != null && a.heldBlock.lying == LyingShape.ScrapPlate && a.heldBlock.lyingSize >= 1;   // (medium too - 00:41)
        static bool HeldCone(Arm a) => a.heldKind == ItemKind.Block && a.heldBlock != null && a.heldBlock.lying == LyingShape.Cone;
        static bool IsTorch(ItemKind k) => k == ItemKind.Torch || k == ItemKind.PutOutTorch || k == ItemKind.UnlitTorch || k == ItemKind.BurntTorch;
        // what shows in a hand: a torch, or a block (a little cube resting on the palm, turned up - 2026-10-23 02:45)
        static ItemKind ShownIn(ItemStack s) =>
            TorchIn(s) != ItemKind.Empty ? TorchIn(s) : !s.IsEmpty && ShieldModel.Is(s.kind) ? s.kind : !s.IsEmpty && IsGripped(s.kind) ? s.kind
            : !s.IsEmpty && s.kind == ItemKind.Block && s.block != null && (!s.block.cross || s.block.lying != LyingShape.None) ? ItemKind.Block   // (rocks, flint: their little model)
            : !s.IsEmpty && s.kind == ItemKind.RopeFiber ? ItemKind.RopeFiber   // (rope fiber: its bundle, gripped in the fist - 2026-10-26)
            : !s.IsEmpty && (BeastItems.IsMeatCut(s.kind) || s.kind == ItemKind.Fat || s.kind == ItemKind.Egg || s.kind == ItemKind.SpoiledMeat || (BoneBitsModel.Is(s.kind) || TreeSeeds.Is(s.kind) || SilkModel.Is(s.kind) || CharcoalAshModel.Is(s.kind) || (CrucibleModel.Is(s.kind) || IngotMoldModel.Is(s.kind) || PalmedNew(s.kind)) || SpiderChitinModel.Is(s.kind) || SpiderHeadModel.Is(s.kind))) ? s.kind   // (a crude cut of meat, on the palm - 2026-10-29; fat and tallow too, 21:35; bone meal and a bone needle, 2026-10-30)
            : !s.IsEmpty && (IsRope(s.kind) || s.kind == ItemKind.WovenFabric || IsUnderArm(s.kind) || IsSquare(s.kind) || PalmedOther(s.kind)) ? s.kind : ItemKind.Empty;   // (and the planks and cut logs, under the arm - 2026-10-26)   // (the ropes: the short one gripped, the coils carried hanging from the hand - 2026-10-26; the woven fabric hanging from its folded edge)
        // a crude plank square, carried flat on the palm (22:34, user: "let's just do a different hold for the square plank" - chose "flat on the
        // palm"; it was pinched by its edge, hanging at his side, 22:07-22:34)
        static bool IsSquare(ItemKind k) => k == ItemKind.CrudeSquare || k == ItemKind.CrudeBirchSquare;
        static bool IsUnderArm(ItemKind k) => k == ItemKind.CrudePlank || k == ItemKind.CrudeBirchPlank || k == ItemKind.CutLog || k == ItemKind.CutBirchLog || k == ItemKind.Campfire || CampfireRigs.Is(k) || k == ItemKind.RotIronPlate || k == ItemKind.RotIronPlateHalfLarge || k == ItemKind.RotIronPlateMedium || k == ItemKind.RotIronPlateHalfMedium || IngotMoldModel.Is(k);   // (and every clay mold, fired or not - 03:38)   // (the Rot Iron Plate too - 2026-11-24 02:56; the Half Large 03:09; the Medium 03:11; the Half Medium 03:14)   // (the campfire's bundle too, 2026-10-29)
        static bool IsRope(ItemKind k) => k == ItemKind.ShortRope || k == ItemKind.Rope || k == ItemKind.LongRope || k == ItemKind.ShortString || k == ItemKind.String || k == ItemKind.LongString;   // (the string set too, 22:38: "let's do a hold for the string set as well")
        static bool HangsFromHand(ItemKind k) => k == ItemKind.Rope || k == ItemKind.String || k == ItemKind.LongString;   // (and the two string hanks, 22:38)   // (carried at his side, hanging below the fist - the long rope goes over the forearm and the fabric on the palm since 20:41)
        // the held block: HeldBlockSize across (model units - about a fifth of a block), its middle out from the palm's
        // inside (which the turned-up wrist points up) and along it toward the fingers (traced in the preview: resting on it)
        // rope fiber gripped: its length in the hand (model units), and its core's middle in the model's own units (z across 1/32, y up -7/16)
        const float HeldAxeScale = 0.42f, HeldAxeGrip = 5f;
        const float HeldKnifeGrip = 3.5f;   // (the flint knife: held by the middle of its 7-long handle)   // (the flint axe in the fist: its size, and where it's held - sixteenths up its handle)
        // the ropes held: each model's size in the hand (model units for its cube), the coils' grip (how far the fist closes round the
        // turns - not all the way: they're thicker than a torch), and where on each coil the fist goes - the middle of the turns stacked
        // on its +z side (y, z in sixteenths, from the models' boxes)
        const float LongRopeRoll = -90f;   // (degrees round the forearm, on the +1 side - 2026-11-23 22:37)
        const float HeldShortRopeSize = 0.3f /* (the rope coil's - 2026-11-23 22:36, user: "ok the short rope looks bige copamerd to the other leangths": was 0.4, its cord the torch's 0.05; now 0.0375, in the stick grip) */, HeldRopeSize = 0.3f, HeldLongRopeSize = 0.28f, CoilGrip = 0.55f, LogRestGrip = 0.35f;   // (the log hand eased from the half grip, user: "lets rest that hand a little")
        static readonly Vector2 RopeGripAt = new Vector2(-6f, 5.5f), LongRopeGripAt = new Vector2(-4f, 6.5f), StringGripAt = new Vector2(-6.5f, 4f), LongStringGripAt = new Vector2(-5.5f, 6f);
        const float HeldShortStringSize = 0.32f;   // (the short string in the stick grip: 0.32 long, its cord 0.02 thick - made smaller 22:44, user: "make the short string smaller"; was 0.48)
        // the woven fabric held: its size in the hand (its three layers, 3 sixteenths, the torch grip's 0.05) and its folded edge's middle (y, z)
        const float HeldFabricSize = 0.27f;   // (unused since 20:41: the fabric is on the palm)
        // the long rope over the forearm: how far along it (from the elbow) the turns rest; the fabric on the palm: its size
        const float LongRopeOnForearm = -0.30f /* (slid up to the hand - 2026-11-23 22:42 -0.235, 22:46 -0.27, 22:50 -0.30 (its turns over the heel of the hand to the knuckles); was -0.2, the wrist at -0.26) */, LongRopeCurl = 0.5f, LongRopeThumb = 0.3f /* (the fingers curled up to it - 22:50) */, LongRopeDrop = 0.0325f /* (lowered 0.03 at 22:42; centred 22:46; since 22:48, user: "ok now lets lower it down so it rest on the arm/palm": its inner turns' top - 5 sixteenths of its size above its middle, 0.0875 - on the forearm's top, 0.055) */, LongRopePalmUp = -1.57f /* (the wrist's twist, palm up, on the +1 side - 22:42) */, HeldFabricOnPalm = 0.16f;
        // a plank or a cut log under the arm: its size (model units for its cube) and its middle in the chest's space (x times the arm's side:
        // out at the side, against the ribs)
        const float CarriedPlankSize = 0.42f, CarriedLogSize = 0.32f;   // (made bigger, user: "can we make the log larger": about 0.28 long and 0.14 square; was 0.26)
        static readonly Vector3 CarriedPlankAt = new Vector3(-0.272f, 0.02f, 0.1f), CarriedLogAt = new Vector3(-0.316f, 0.02f, 0.135f);
        // the arm round it (the preview's search): shoulder x, y, z, elbow, wrist x, wrist y (y and z, and the wrist's y, times the arm's side)
        // the campfire carried under the arm (2026-10-29 00:25, user: "lets make a campfire holding animation" - chose "under the arm"): its
        // bundle (CampfireModel.BuildBundle - three sticks bound by two bands of fiber) at the medium sticks' size, lying as the log does, its
        // length forward; the arm fitted round it in the preview (the arm 0 into it standing and walking, the open hand's fingertips 0.8 cm on
        // its front, the palm 3.3 cm off its outer side by the front)
        const float CarriedBundleSize = 0.55f;
        static readonly Vector3 CarriedBundleAt = new Vector3(-0.31f, 0.02f, 0.135f);
        static readonly float[] BundleArm = { 0.054f, 0.251f, -0.796f, -1.388f, -0.791f, -0.391f };
        // (the medium scrap plate under the arm - 2026-11-24 01:13, user: "can we line the hand back on to it": the plank's arm refitted with the hand
        // PlateUnderBackM further back, its fingers across the slid-back plate's front edge again - the Player Movement page's plateUnderM)
        static readonly float[] MedPlateArm = { 0.337f, 0.184f, -0.6f, -1.808f, -0.92f, -0.147f };
        // (the Pipe Mold's hold fixed - 2026-11-24 05:15, user: "Ok lets fix the pipe mold hold animation" - chose "under the arm, arm around it": at 0.33 thick the
        // arm went through it; carried lower, its top at PipeMoldTop (about the waist), the upper arm hanging down past its inner side, the forearm laid out across
        // its top and the hand down over its outer side, the palm on it near its front - found by search on the Player Movement page's rig, no part of the arm
        // inside it: its moldUnderPipe)
        // (up on the shoulder since 05:25 - "Lets put it up on the shoulder": the arm raised beside it, the hand on its outer side near its front, steadying it -
        // found by search again, no part of the arm inside it; the page's moldUnderPipe. Under the arm, the arm over it, 05:15 - 05:25: -0.131, -0.634, -0.58,
        // -1.4, 1.4, 0.652, its top at -0.05)
        // (since 14:58 - "lets alpe this to the pipe molds to": the Player Movement page's test cube on the shoulder carried over - the mold closer to the head,
        // its underside on the chest's top, its middle a little forward; the upper arm raised level under it, flush with its underside, its shoulder slid
        // PipeMoldSlideIn in so the upper arm meets the chest (no gap under the mold from behind), the forearm up its outer side and the wrist bending the
        // hand onto it. 05:25 - 14:58: -1.164, -0.184, -1.154, -1.886, 0.049, -1.073; inner -0.13, underside 0.32, middle z 0)
        static readonly float[] PipeMoldArm = { -1.205f, -0.025f, -1.516f, -1.783f, 0.174f, -1.437f };
        const float PipeMoldShoulderInner = -0.105f, PipeMoldShoulderBottom = 0.307f, PipeMoldShoulderZ = 0.02f, PipeMoldSlideIn = 0.05f;
        // every block and table up on the shoulder (2026-11-24 16:20, user: "lets do on the shoulder for all the blocks and tables in game"; they sat small on the
        // palm): the Player Movement page's test cube made the hold - the block upright as it stands in the world, ShoulderBlockSize across (its biggest side),
        // its inner side ShoulderBlockInner (just clear of the head), its underside on the chest's top (ShoulderBlockBottom), its middle at ShoulderBlockZ; the
        // upper arm raised level under it with the shoulder slid in ShoulderBlockSlideIn, the forearm up its outer side, the hand on it (ShoulderBlockArm).
        // Whole blocks, halves, stairs, tables, furnaces, anvils, empty boxes - not the lying bits (rocks, flint, scrap, cones), the Glass Pane (under the arm),
        // plants and ladders (cross), webs, spikes or liquids, nor a box with things in it (carried in both arms)
        // the Clay Crucible tucked in the arm (2026-11-24 19:55, user: "ok lets do a cool crucibale holding animation" - chose "Tucked in one arm"; on the palm till
        // then - a molten one still goes in the tongs, CrucibleInTongs): upright, facing forward, at the molds' scale (its 32nds x HeldRotPlateSide / 28 x 32), its
        // back against the front of his chest by his side, sat on the forearm in the crook of the elbow - the upper arm down his side a little forward, the forearm
        // across under it, the hand cupped under its far side (CrucibleArm, found by search on the Player Movement page's rig). Its middle across CrucibleArmX
        // (x side), forward CrucibleArmZ, its foot at CrucibleArmBase, in the chest's space. The page's CRU_ARM / cradleCrucible
        // (20:08, user: "lets face the palm up": the forearm turned so the palm faces up under its front (wrist y 0.59 till then), the hand flat as under a
        //  block, a little curled (CrucibleFingers / CrucibleThumb - the page's 'block' hand), the crucible lifted 2 cm onto the forearm (its foot 0.03 till then))
        // (20:12, user: "lets slide it back to the chest and fold the hand up": slid back 6 cm so its back is on the chest's front (CrucibleArmZ 0.27 till
        //  then), the arm refound so the wrist comes just past its front, and the hand bent up at the wrist, flat against its front, palm to it, the fingers
        //  near straight - the forearm still under it (refound by search, the hand's bend and twist by scanning, clear of it))
        static readonly float[] CrucibleArm = { -0.315f, 0.55f, -0.006f, -1.288f, -1.35f, -1.3f };
        // (20:29, user: "lets slide both over to the right some more closer to the head": 5 cm in toward his middle - CrucibleArmX -0.19 till then; the hand still
        //  flat on its front, its outer half, clear of it)
        // (20:33, user: "over to the left some": 2.5 cm back out, -0.14 till then)
        const float CrucibleArmX = -0.165f, CrucibleArmBase = 0.05f, CrucibleArmZ = 0.21f;
        static readonly float[] CrucibleFingers = { 0.05f, 0.05f, 0.05f, 0.05f };
        const float CrucibleThumb = 0.15f;
        // the large and medium rocks' hand: fingers curled in as a fist, the thumb half in (2026-11-29 - the page's 'cradleFold': f 1, t 0.6)
        const float RockFingers = 1f;
        const float RockThumb = 0.6f;
        static bool HeldCrucibleInArm(Arm a) => a.held != null && (a.held.name == "Carried Crucible" || a.held.name == "Carried Rock" || a.held.name == "Carried Medium Rock");   // (a large rock the same - 20:36)
        // a large rock carried the same way (2026-11-24 20:36, user: "ok lets us this hold animation for large rocks to"; on the palm till then): the Large Rock,
        // Large Old Stone Rock and Large Hollowstone Rock (lying Rocks, lyingSize 2), lying as on the ground, fitted into the crucible's place - no wider than its
        // CrucibleHeldW, no deeper than its CrucibleHeldD (the rock's as wide as it's long: so its 0.166 across), its middle and foot where the crucible's are
        static bool LargeRock(BlockType b) => b != null && b.lying == LyingShape.Rocks && b.lyingSize >= 2;
        // (a medium rock tucked in the arm too - 2026-11-24 20:50, user: "ok lets do one for the medium rock": stood up and turned out as the large is, at the same
        //  scale (RockHeldScale: the large one's, so about 0.1 x 0.13 x 0.166), on the crucible's arm - its depth is the crucible's - its front where the
        //  crucible's is (CrucibleHeldD / 2 in front of its middle), its foot the crucible's; "Carried Medium Rock")
        static bool MediumRock(BlockType b) => b != null && b.lying == LyingShape.Rocks && b.lyingSize == 1;
        const float RockHeldScale = 0.2306f;
        // (20:55, user: "lets make the medium larger": MedRockScale (RockHeldScale till then, on the crucible's arm with its 0.166 between chest and hand) - now on
        //  the large one's arm (RockArm), front and foot as the large one's (RockUpFront, RockUpBase), about 0.126 x 0.167 x 0.212)
        const float MedRockScale = 0.29f;
        const float CrucibleHeldW = 10f / 32f * (HeldRotPlateSide / 28f * 32f), CrucibleHeldD = 8f / 32f * (HeldRotPlateSide / 28f * 32f);
        // (20:39, user: "lets make them bigger and upright": stood up on its end - turned a quarter about x, its length up, its top forward to the folded hand,
        //  its open underside to his chest - and made up to RockUpW across, RockUpD deep, RockUpH tall (it's about 0.23 x 0.2 x 0.166 - 0.166 across lying till
        //  then); its front RockUpFront in front of the crucible's middle, where the crucible's front is; its middle across and its foot as the crucible's. The
        //  Player Movement page's ROCK_UP)
        // (20:43, user: "lets flip them to the left" - chose "Turn it to face left": spun a quarter about the up as well, so its top faces out to his side (the left
        //  seen from in front) and its length runs front to back - its underside, now toward his middle, closed (ClosedUnderside); to keep it as big its own arm,
        //  RockArm, reaches the forearm further forward under it (found by search, the hand's bend by scanning, clear of it), RockUpD 0.166 -> 0.232, its front
        //  RockUpFront 0.146 in front of the crucible's middle, its foot RockUpBase on that forearm. The page's ROCK_UP / cradleRock)
        // (21:46, user: "lets make the large rocks slighty bigger": about 10% - RockUpW / D / H 0.26 / 0.232 / 0.3 -> 0.29 / 0.255 / 0.33, about 0.18 x 0.22 x 0.255;
        //  RockArm refound 2 cm further forward ({ -0.578, 0.559, 0.034, -0.993 } till then), RockUpFront 0.146 -> 0.166, the large one's foot 0.045 -> 0.07 on
        //  that forearm, the medium's its own MedRockBase 0.04)
        // (2026-11-29 19:08, user: "Theres a gap on both and adust the arm so the hand stay pressed on the rock": the rocks pressed to his chest (RockUpBack 0.14) and
        //  each arm refound - a search keeping the wrist's turn against the chest - so the hand sits on its rock's front as before they were pressed back: the large
        //  one's 1.7 cm back ({ -0.67, 0.578, 0.047, -0.867, -1.3, -1.3 } till then), the medium its own (RockArmM) 6.9 cm back)
        static readonly float[] RockArm = { -0.587f, 0.59f, 0.015f, -0.984f, -1.253f, -1.283f };
        static readonly float[] RockArmM = { -0.362f, 0.626f, -0.071f, -1.272f, -1.149f, -1.224f };
        // (2026-11-29 19:25, user: "Still a gap": the rock was set 0.14 out, the tunic's front - bare-chested (0.125) or in armour (its boards out to 0.157, a
        //  band to 0.187) it stood off or sank in. Now set against whatever's on his chest in front of it (ChestFrontAt), and the arm found for that, between
        //  three fits (back 0.125 / 0.14 / 0.187 - each a search keeping the wrist's turn, the hand on the rock's front))
        static readonly float[] RockArm0 = { -0.518f, 0.6f, -0.011f, -1.077f, -1.217f, -1.267f }, RockArm2 = { -0.842f, 0.552f, 0.116f, -0.609f, -1.411f, -1.327f };
        static readonly float[] RockArmM0 = { -0.3f, 0.637f, -0.095f, -1.343f, -1.127f, -1.204f }, RockArmM2 = { -0.563f, 0.594f, 0.006f, -1.017f, -1.241f, -1.278f };
        static readonly float[] rockArmTmp = new float[6];
        static float[] RockArmAt(bool med, float back)
        {
            float[] a0 = med ? RockArmM0 : RockArm0, a1 = med ? RockArmM : RockArm, a2 = med ? RockArmM2 : RockArm2;
            for (int i = 0; i < 6; i++)
                rockArmTmp[i] = back <= 0.14f ? Mathf.LerpUnclamped(a0[i], a1[i], (back - 0.125f) / 0.015f) : Mathf.LerpUnclamped(a1[i], a2[i], (back - 0.14f) / 0.047f);
            return rockArmTmp;
        }
        // how far out his chest - with what he wears on it - comes in front of a box across x0..x1, y0..y1 (the chest's frame): the bare chest's front 0.125, or the
        // front of the tunic, the mantle, an armour's boards (anything shown on the chest itself, not what he's carrying)
        float ChestFrontAt(float x0, float x1, float y0, float y1)
        {
            float f = 0.125f;
            for (int i = 0; i < chest.childCount; i++)
            {
                var c = chest.GetChild(i);
                if (!c.gameObject.activeSelf || c.name.StartsWith("Carried") || c.name == "Shoulder Block") continue;
                var mf = c.GetComponent<MeshFilter>(); var mr = c.GetComponent<MeshRenderer>();
                if (mf == null || mf.sharedMesh == null || mr == null || !mr.enabled) continue;
                var b = mf.sharedMesh.bounds;
                Vector3 lo = Vector3.one * float.MaxValue, hi = -lo;
                for (int k = 0; k < 8; k++)
                {
                    var p = c.localPosition + c.localRotation * Vector3.Scale(c.localScale, new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z));
                    lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
                }
                if (hi.x <= x0 || lo.x >= x1 || hi.y <= y0 || lo.y >= y1 || lo.z > 0.2f || hi.z > 0.25f) continue;   // (beside it, or not his chest's own front)
                f = Mathf.Max(f, hi.z);
            }
            return f;
        }
        const float RockUpW = 0.29f, RockUpD = 0.255f, RockUpH = 0.33f, RockUpFront = 0.166f, RockUpBase = 0.07f, MedRockBase = 0.04f;
        const float RockUpBack = 0.14f;   // (0.15 at 19:05; 19:08 "Theres a gap on both": 0.14, just into the tunic)   // (a rock in the arm pressed to his chest: its back face here, just into the tunic's front (0.142) and the chest boards' (0.157) - 2026-11-29 19:05)
        static readonly float[] ShoulderBlockArm = { -1.205f, -0.025f, -1.516f, -1.783f, 0.174f, -1.437f };
        const float ShoulderBlockSize = 0.33f, ShoulderBlockInner = -0.105f, ShoulderBlockBottom = 0.307f, ShoulderBlockZ = 0.02f, ShoulderBlockSlideIn = 0.05f;
        public static bool OnShoulder(BlockType b) => b != null && b.lying == LyingShape.None && !b.pane && !b.door && !b.cross && !b.web && !b.liquid && (int)b.spike == 0;   // (not a door: under the arm - 2026-11-28 19:36)
        static bool HeldOnShoulder(Arm a) => a.held != null && a.held.name == "Shoulder Block";
        // (the Medium and Half Medium Rot Iron Plates under the arm - 2026-11-24 03:18, user: "lets also make the hand floow them": the plank's arm refitted
        // with the hand RotPlateBackMedium (8 cm) further back, its fingers across the slid-back plate's front edge - the Player Movement page's plateUnderRotM)
        static readonly float[] RotPlateMedArm = { 0.479f, 0.135f, -0.59f, -1.91f, -0.967f, -0.095f };
        static readonly float[] PlankArm = { 0.2f, 0.242f, -0.604f, -1.683f, -0.9f, -0.193f }, LogArm = { 0.291f, 0.174f, -0.819f, -1.497f, -0.843f, -1.084f };   // (refitted again, user: "on the front of the log": the curled fingertips on the log's front end face, within 1.3 cm, the palm in front of it)
        static readonly Vector2 FabricGripAt = new Vector2(-6.5f, 5.5f);
        /// <summary>A crude cut on the palm: its model (in blocks) this many times (a joint about 0.07 long in the hand - 2026-10-29; 0.16 till
        /// 18:48, user: "Lets make them smaller").</summary>
        const float HeldMeatSize = 0.105f;
        // the new tools in the fist (2026-11-17): the hammer's 4-voxel handle and the tongs' bound arms about the torch grip's 0.05 thick, the
        // iron rods' 2 voxels the small stick's 0.03; gripped (in 32nds) 8 up the hammer's handle, 7 up the tongs, the chisel 2 back of its middle
        const float HeldHammerScale = 0.42f, HeldTongsScale = 0.38f, HeldRodScale = 0.5f, HeldRodMediumScale = 0.35f, HeldHammerGrip = 8f, HeldTongsGrip = 7f, HeldChiselBack = 2f, HeldChiselOn = -1f;
        /// <summary>The meat on a skewer in the hand (Skewer.AddMeat): bigger than a slice held on the palm (2026-10-30 01:31, user: "make the meat
        /// larger" - it was HeldMeatSize, 0.105, about 5 cm across; now 0.2, about 10 cm).</summary>
        const float SkewerMeatSize = 0.2f;
        const float HeldFiberLength = 0.27f, HeldFiberCoreZ = 0.5f / 16f, HeldFiberCoreY = -7f / 16f;
        const float HeldBlockSize = 0.09f, HeldBlockOut = 0.03f, HeldBlockAlong = -0.08f, HeldFlintBack = 0.03f, HeldLargeFlintForward = 0.025f, HeldMediumFlintForward = 0.015f, HeldFlintScale = 1.4f, HeldRockBack = 0.025f, HeldFiberScale = 1.3f;   // (HeldFlintBack: a held flint sits this much further back toward the wrist)   // (Along: slid forward toward the fingers, 02:48 - was -0.045, the palm's middle)   // (0.24 / 0.04 / -0.06 until 02:47 - shrunk to sit on the palm, which is 0.09 x 0.095: over its middle)

        // a crude box carried in both arms (2026-11-09, user: "lets do a holding a crude chest with 2 hands animation"; the Player Movement page's
        // holdCrate / walkCrate): the box's own model (DroppedItems' look, BoxShape) at CarriedBoxSize of its placed size, square to him in front of
        // the chest and riding with it (its middle at CarriedBoxAt, chest space); both arms forward round it, the open hands flat on its two sides,
        // palms in, fingers forward (BoxArm: shoulder x, y, z, elbow, wrist x, wrist y - y and z, and the wrist's y, times the arm's side; fitted in
        // the preview: the palms within 3 mm of its sides, at its middle). Held still, walking or not. The other hand's thing is put away meanwhile.
        const float CarriedBoxSize = 0.6f;
        static readonly Vector3 CarriedBoxAt = new Vector3(0f, -0.03f, 0.4f);
        static readonly float[] BoxArm = { -0.224f, 0.215f, -0.167f, -1.301f, 0.005f, -0.216f };
        // (only a full one, 2026-11-09 - user: "ok only use the holding crude chest on the ones with things in them and empty ones us the regular one and do a new putting down block for the holding with two handed crude chest": an empty box sits on the palm as any block)
        static bool IsBoxStack(ItemStack s) => BoxStore.Full(s);
        bool CarryingBox => L.heldKind == ItemKind.Block && L.heldFull && BoxStore.IsBox(L.heldBlock);
        Vector3 carryMid;   // (the carried box's mesh's middle - CrateDown moves it)
        float carryHalf = 0.18f;   // (half the carried box's width - its sides, for CrateHands)

        // What each hand holds: the right hand the hotbar's chosen slot, the left hand the left-hand
        // slot (F swaps them).
        void UpdateHeld(float dt)
        {
            var inv = Inventory.Instance;
            ItemStack rs = inv != null ? inv.Held : default, ls = inv != null ? inv.Worn(Inventory.Gear.LeftHand) : default;
            ItemKind right = ShownIn(rs), left = ShownIn(ls);
            if (IsBoxStack(rs)) left = ItemKind.Empty;   // (a crude box takes both arms: the left hand's thing is put away while it's carried)
            // Wooden Tongs in the left hand take a hot thing from the right (2026-11-17 22:19, user: "when a tong is in the left hand the item is held buy it"):
            // the right hand lets it go, and it's shown gripped at the tongs' tips - TongLoad (CarriedHeat.HotHands: they keep it from burning you)
            bool tongHold = !IsBoxStack(rs) && WoodenTongs.Is(left) && (CarriedHeat.TooHotToHold(rs) || (CrucibleModel.Is(right) && Pour01() > 0f));   // (a crucible kept in the tongs through its pour, even poured empty - 2026-11-21)
            if (tongHold) right = ItemKind.Empty;
            HoldIn(L, right, BeastItems.IsMeatCut(right) || right == ItemKind.Fat || right == ItemKind.Egg || right == ItemKind.SpoiledMeat || (BoneBitsModel.Is(right) || TreeSeeds.Is(right) || SilkModel.Is(right) || CharcoalAshModel.Is(right) || (CrucibleModel.Is(right) || IngotMoldModel.Is(right) || PalmedNew(right)) || SpiderChitinModel.Is(right) || SpiderHeadModel.Is(right)) || SharpStick.IsStickKind(right) || right == ItemKind.Block || (right == ItemKind.FlintAxe || right == ItemKind.ScrapPickaxe || right == ItemKind.ScrapAxe || right == ItemKind.ScrapSword || right == ItemKind.StoneHammer || right == ItemKind.WoodenTongs) || right == ItemKind.FlintKnife || (right == ItemKind.Shovel || right == ItemKind.ScrapShovel) || right == ItemKind.BurningPlank || right == ItemKind.PutOutPlank || right == ItemKind.BurntPlank || right == ItemKind.Campfire || IsTorch(right) || IsRope(right) || right == ItemKind.WovenFabric || PalmedOther(right) ? rs : default);   // (a tool: the stack too, for its handle's wood, 2026-10-27)   // (the arm with side -1 is the character's own right)
            HoldIn(R, left, BeastItems.IsMeatCut(left) || left == ItemKind.Fat || left == ItemKind.Egg || left == ItemKind.SpoiledMeat || (BoneBitsModel.Is(left) || TreeSeeds.Is(left) || SilkModel.Is(left) || CharcoalAshModel.Is(left) || (CrucibleModel.Is(left) || IngotMoldModel.Is(left) || PalmedNew(left)) || SpiderChitinModel.Is(left) || SpiderHeadModel.Is(left)) || SharpStick.IsStickKind(left) || left == ItemKind.Block || (left == ItemKind.FlintAxe || left == ItemKind.ScrapPickaxe || left == ItemKind.ScrapAxe || left == ItemKind.ScrapSword || left == ItemKind.StoneHammer || left == ItemKind.WoodenTongs) || left == ItemKind.FlintKnife || (left == ItemKind.Shovel || left == ItemKind.ScrapShovel) || IsTorch(left) || IsRope(left) || left == ItemKind.WovenFabric || PalmedOther(left) ? ls : default);   // (the fabric too: silk or fiber - 2026-11-08 03:13)
            TongLoad(tongHold ? rs : default);
            if (tongLoad != null && tongLoadOn != null)   // (how far it hangs below the tips - for setting it down onto a block's top, 2026-11-23 17:17)
            {
                var lr = tongLoad.GetComponentInChildren<MeshRenderer>();
                if (lr != null) tongLoadDrop = Mathf.Max(0f, tongLoadOn.TransformPoint(new Vector3(TongPinchX / 16f, -6f / 16f, 0f)).y - lr.bounds.min.y);
            }
            TongArms(dt);
            HammerGrip(dt);
            R.grip = Mathf.MoveTowards(R.grip, HeldCone(R) || HeldScrap(R, LyingShape.Scrap) || HeldScrap(R, LyingShape.ScrapBlade) || IsTorch(R.heldKind) || ShieldModel.Is(R.heldKind) || IsGripped(R.heldKind) || R.heldKind == ItemKind.RopeFiber || R.heldKind == ItemKind.ShortRope || R.heldKind == ItemKind.ShortString ? 1f : HangsFromHand(R.heldKind) ? CoilGrip : R.heldKind == ItemKind.CutLog || R.heldKind == ItemKind.CutBirchLog ? LogRestGrip : 0f, dt * 6f);   // (rope fiber: gripped, the torch's grip)   // (a block rests on the open hand; a blade's grip is a torch's)
            L.grip = Mathf.MoveTowards(L.grip, TongsTwo() || HeldCone(L) || HeldScrap(L, LyingShape.Scrap) || HeldScrap(L, LyingShape.ScrapBlade) || IsTorch(L.heldKind) || ShieldModel.Is(L.heldKind) || IsGripped(L.heldKind) || L.heldKind == ItemKind.RopeFiber || L.heldKind == ItemKind.ShortRope || L.heldKind == ItemKind.ShortString ? 1f : HangsFromHand(L.heldKind) ? CoilGrip : L.heldKind == ItemKind.CutLog || L.heldKind == ItemKind.CutBirchLog ? LogRestGrip : 0f, dt * 6f);
            R.pinch = Mathf.MoveTowards(R.pinch, IsHeldMeat(R.heldKind) ? 1f : 0f, dt * 6f);
            R.ropeArm = Mathf.MoveTowards(R.ropeArm, R.heldKind == ItemKind.LongRope ? 1f : 0f, dt * 6f);
            R.stickHold = Mathf.MoveTowards(R.stickHold, R.heldKind == ItemKind.RotIronChisel || R.heldKind == ItemKind.ShortString || R.heldKind == ItemKind.ShortRope || R.heldKind == ItemKind.SmallStick || R.heldKind == ItemKind.Stick ? 1f : 0f, dt * 6f);
            L.pinch = Mathf.MoveTowards(L.pinch, IsHeldMeat(L.heldKind) ? 1f : 0f, dt * 6f);
            L.ropeArm = Mathf.MoveTowards(L.ropeArm, L.heldKind == ItemKind.LongRope ? 1f : 0f, dt * 6f);
            L.stickHold = Mathf.MoveTowards(L.stickHold, L.heldKind == ItemKind.RotIronChisel || L.heldKind == ItemKind.ShortString || L.heldKind == ItemKind.ShortRope || L.heldKind == ItemKind.SmallStick || L.heldKind == ItemKind.Stick ? 1f : 0f, dt * 6f);
            // (how far into lying down the held torches are: OrientHeld stands them up straight)
            lieHold = Mathf.MoveTowards(lieHold, mode == Mode.Lying && Time.time >= kneelUntil ? 1f : 0f, dt * 4f);
            if (R.heldKind == ItemKind.Torch || L.heldKind == ItemKind.Torch) TorchModel.Animate();   // (the coals shift)
        }

        // the hot thing the left hand's Wooden Tongs hold (2026-11-17 22:19): its dropped look, sized to 0.35 of a block in the tongs' own
        // sixteenths and centred just past their turned-in tips, on the tongs' model in the hand (the axe's hold - "Axe" under R.held)
        Transform tongLoad; ItemKind tongLoadKind; BlockType tongLoadBlock; Transform tongLoadOn; int tongLoadHeat; float tongLoadAt; Bounds tongLoadBounds;
        void TongLoad(ItemStack s)
        {
            Transform on = R.held != null ? R.held.Find("Axe") : null;
            if (s.IsEmpty || on == null || !WoodenTongs.Is(R.heldKind))
            {
                if (tongLoad != null) Destroy(tongLoad.gameObject);
                tongLoad = null; tongLoadKind = ItemKind.Empty; tongLoadBlock = null; tongLoadOn = null;
                return;
            }
            if (tongLoad != null && tongLoadOn == on && tongLoadKind == s.kind && tongLoadBlock == s.block)
            {
                // (its look as it is now - hot metal fades as it cools, its glow a look of its own: DroppedItems.Heated, 2026-11-21)
                int heat = FoodState.GlowStep(s);   // (in eighths - smooth, 2026-11-22)
                Material[] now = null;
                bool relook = heat != tongLoadHeat && DroppedItems.LookFor(s.With(1), out Mesh _, out now);
                foreach (var r in tongLoad.GetComponentsInChildren<MeshRenderer>())
                {
                    r.forceRenderingOff = !shown;
                    if (relook) r.sharedMaterials = now;
                }
                tongLoadHeat = heat;
                return;
            }
            if (tongLoad != null) Destroy(tongLoad.gameObject);
            tongLoad = null;
            if (!DroppedItems.LookFor(s.With(1), out Mesh m, out Material[] mats) || m == null) return;
            var go = new GameObject("Held In Tongs");
            go.transform.SetParent(on, false);
            var bd = m.bounds;
            float big = Mathf.Max(bd.size.x, Mathf.Max(bd.size.y, bd.size.z));
            float k = big > 0.0001f ? 0.35f / big : 1f;
            // pinched between the jaws (16:30, user: "open pinching the hot object when in use"): turned so its longest side runs along the
            // tongs and its thinnest across the jaws, centred on the turned-in tips (TongPinchX) - not past them - and the jaws opened just
            // its thinnest side apart (tongPinch: the share of TongOpenAngle that turns the tips' inner faces, 20.5 sixteenths out from the
            // pivot, out to its sides)
            var sz3 = bd.size; int ib = 0, isml = 0;
            for (int i = 1; i < 3; i++) { if (sz3[i] > sz3[ib]) ib = i; if (sz3[i] < sz3[isml]) isml = i; }
            if (ib == isml) isml = (ib + 2) % 3;
            int imid = 3 - ib - isml;
            Vector3 eS = Vector3.zero, eM = Vector3.zero; eS[isml] = 1f; eM[imid] = 1f;
            var lr = Quaternion.Inverse(Quaternion.LookRotation(eS, eM));
            go.transform.localRotation = lr;
            go.transform.localScale = Vector3.one * k;
            go.transform.localPosition = new Vector3(TongPinchX / 16f, -6f / 16f, 0f) - lr * (bd.center * k);
            float half = sz3[isml] * k * 0.5f * 16f;
            tongPinch = Mathf.Asin(Mathf.Clamp(half / 20.5f, 0f, 0.3f)) / TongOpenAngle;
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.forceRenderingOff = !shown;
            R.heldParts.Add(mr);
            tongLoad = go.transform; tongLoadOn = on; tongLoadKind = s.kind; tongLoadBlock = s.block; tongLoadHeat = FoodState.GlowStep(s); tongLoadBounds = bd;
            tongLoadAt = Time.time; pourLocked = false;   // (its angle to the tongs taken afresh once it settles - CrucibleInTongs, 2026-11-22)
        }

        // the Clay Crucible held in the tongs and poured (2026-11-21, user: "Lets make a holding and poring animation for the crucibal"):
        // held, it hangs upright and level from the tongs' tips, gripped by its near wall just under its rim (PourGripY, PourGripZ - since 19:46), whatever
        // way the arms turn the tongs; poured (BlockInteractor.PourAt - right-click a fired mold with a molten one), both arms reach out toward the
        // mold over PourIn and he leans over it (HoldPose's tong branch, Pour01), the crucible tipped forward about its grip to PourTilt degrees -
        // its lip down over the mold - held, then levelled and brought back by PourTime. The reach follows how far above or below the mold is
        // from where it hangs (pourDp, the pitch from his shoulder)
        const float PourTime = 1.4f, PourIn = 0.3f, PourOut = 0.4f, PourTilt = 75f;
        // (19:46, user: "Looks a bit fincky" - chose "Crucible hangs oddly" and "Pour looks off": it was TongLoad's 0.35 of the tongs' sixteenths,
        //  a fifth of its size, and pinched through its middle with the jaws past its width. Now its own size in the world (PourSize of it, as it
        //  sits on the ground) and gripped as tongs grip a crucible: the jaws on its near wall (PourGripZ of its depth in from its back) just
        //  under the rim (PourGripY up it), opened the wall's thickness (PourWall of its depth); it tips about that grip)
        // (20:33, user: "Lets make the crucible it original size and slide it in some": back to TongLoad's size (its 0.35 of the tongs' sixteenths,
        //  PourSize of it) and the jaws further in over it - PourGripZ 0.4 of its depth in from its back, not 0.1)
        // (20:43, user: "Ok lets open the tongs some more and slide the crucibal back more": PourGripZ 0.6, further back toward his hands, and the
        //  jaws open as for PourWall 0.9 of its depth, not 0.12)
        const float PourSize = 1f, PourGripY = 0.62f, PourGripZ = 0.6f, PourWall = 0.9f;
        // (23:24, user: "ok when going to por lets keep his hand on the tongs and keep it straight": both arms eased to PourArm (by side) - found by
        //  search on the Player Movement page's rig: the tongs 0.52 out, 1.08 up, still 15 degrees up, mirrored so both fists stay on them - he
        //  leaning PourLean. Was shoulders -PourReach 0.3, elbows +PourStraight 0.3: the elbows' turn slid the right hand off and tipped them)
        // (23:34, user: "alow it to tip the tong down ward to help anglethe crucibal for the por": the tongs 0.45 out, 1.10 up, tipped 25 degrees
        //  down - 40 from the hold - so the crucible, kept at its angle to them from the pour's start, tips forward with them; was 0.52, 1.08, 15 up)
        static readonly float[] PourArm = { -1.06f, 0.153f, 0.416f, -0.438f, 1.643f, -0.442f };
        const float PourLean = 0.25f, PourNod = 0.18f, PourAimMax = 0.9f;
        float pourDp; Vector3 crucibleRest; Quaternion pourLock = Quaternion.identity; bool pourLocked;
        // (its time along the pour; held at the reach out, tipped, while the pour lasts - the right held, 2026-11-21 23:52 BlockInteractor.Pouring -
        //  then carried on from there once it stops, back in over PourOut)
        const float PourHold = 0.95f;
        float PourT()
        {
            if (placer == null) return 99f;
            float t = Time.time - placer.PourAt;
            if (placer.Pouring) return Mathf.Min(t, PourHold);
            if (placer.PourStopAt >= placer.PourAt) return Mathf.Min(placer.PourStopAt - placer.PourAt, PourHold) + (Time.time - placer.PourStopAt);
            return t;
        }
        float Pour01()
        {
            float t = PourT();
            if (t < 0f || t > PourTime) return 0f;
            if (t < PourIn) return Mathf.SmoothStep(0f, 1f, t / PourIn);
            if (t > PourTime - PourOut) return Mathf.SmoothStep(0f, 1f, (PourTime - t) / PourOut);
            return 1f;
        }
        void CrucibleInTongs()
        {
            if (tongLoad == null || tongLoadOn == null || !CrucibleModel.Is(tongLoadKind)) return;
            Vector3 tip = tongLoadOn.TransformPoint(new Vector3(TongPinchX / 16f, -6f / 16f, 0f));
            // facing the way the tongs point, levelled (2026-11-23 18:59, user: "it still turns in game" - with two pictures, the crucible turned across
            // the tongs): not his body's front - in first person the body lags the view till the turn leash pulls it round, so looking off to a side
            // when it came into the tongs, it faced the body's way while the tongs pointed the view's, and was locked so. The tongs run along their
            // model's x, rope to tips; his body's front only if they point straight up or down
            Vector3 fwd = Vector3.ProjectOnPlane(tongLoadOn.TransformDirection(Vector3.right), Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(root.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            // (23:17, user: "go back i mean when go o poor lets not rotate it": levelled in the world again, facing his front (the 23:12 lock to
            //  the tongs undone), and no tip when pouring - the arms' reach alone; PourTilt / PourTilt01 kept, unused)
            Quaternion rot = Quaternion.LookRotation(fwd, Vector3.up);
            // (23:20, user: "ok have to maintani its angle to the tong at the start": once the pour starts it keeps the angle to the tongs it had
            //  then, turning with them as the arms reach out and down, till the pour is over)
            // (2026-11-22 02:58, user: "the crucible does not sit one to one with the tongs" - chose: it doesn't turn with them: fixed to the tongs as one
            //  piece from then on - its angle to them taken once it's settled in them, half a second after it's taken up (level, facing his front, then),
            //  kept from there, holding and pouring alike; till then levelled in the world while held, locked only from the pour's start)
            // (since 2026-11-23 15:59, user: "ok the tong sit open on the shoulder when they to ne closed also the crucibale becomes turned left to right in the tongs when scrolled over looking in the corospinndind direction": taken only once the tongs have settled in his two hands - their turn to his body still for a moment, and
            //  two-handed - not at a fixed half second, which caught them mid-swing from whatever was held before, so the crucible locked turned
            //  one way or the other by which way the arms came round; two seconds at the most)
            var relNow = Quaternion.Inverse(root.rotation) * tongLoadOn.rotation;
            bool settled = tongTwo >= 0.999f && Quaternion.Angle(relNow, tongRelWas) < 0.25f;
            tongRelWas = relNow;
            if (!pourLocked && Time.time - tongLoadAt > 0.5f && (settled || Time.time - tongLoadAt > 2f)) { pourLock = Quaternion.Inverse(tongLoadOn.rotation) * rot; pourLocked = true; }
            if (pourLocked) rot = tongLoadOn.rotation * pourLock;
            var b = tongLoadBounds;
            float big = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)), ks = (big > 0.0001f ? 0.35f / big : 1f) * PourSize;   // (TongLoad's size)
            tongLoad.localScale = Vector3.one * ks;
            tongPinch = Mathf.Asin(Mathf.Clamp(b.size.z * PourWall * ks * 0.5f * 16f / 20.5f, 0f, 0.3f)) / TongOpenAngle;
            Vector3 grip = new Vector3(b.center.x, b.min.y + b.size.y * PourGripY, b.min.z + b.size.z * PourGripZ);
            tongLoad.rotation = rot;
            tongLoad.position = tip - rot * Vector3.Scale(grip, tongLoad.lossyScale);
            // how far the mold is above or below where the crucible hangs, seen from his shoulder (for the reach)
            if (Pour01() <= 0f) crucibleRest = root.InverseTransformPoint(tip);
            else if (placer != null)
            {
                Vector3 sh = root.InverseTransformPoint(L.shoulder.position), at = root.InverseTransformPoint(placer.AimPoint) - sh, rest = crucibleRest - sh;
                float Pitch(Vector3 v) => Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude);
                pourDp = Mathf.Clamp(Pitch(at) - Pitch(rest), -PourAimMax, PourAimMax);
            }
        }

        // the Wooden Tongs in the hand opening and closing, and held two-handed on a hot thing (2026-11-18 16:13, user: "The tong go in the
        // left hand when being used also the can be opened and closed and should use both hands"): open when idle, closed on a hot thing
        // (TongLoad); two-handed the holder not spun in the fist and the model slid so the fist is round one arm (TongArmZ) - eased
        Transform tongPivA, tongPivB, tongModel, tongHolder; Vector3 tongBase; float tongSide = 1f, tongOpen = 0f, tongTwo, tongPinch;
        Quaternion tongRelWas = Quaternion.identity;
        // Setting a hot thing down from the tongs (rebuilt 2026-11-23 17:17, user: "yes led add those back in" from tongs-set-down-animation.md and tongs-grip-on-rope.md - the other chat's 2026-11-23 01:11 - 01:57 work, lost when PlayerModel was overwritten at 02:04): something put down while it's in the tongs (BlockInteractor.PlacedTongs - the left hand's Wooden
        // Tongs, it too hot to hold) - both hands stay on them (TongsTwo), both arms ease to the pour's reach (PourArm), out with the tongs tipped
        // down, both shoulders turned by tongPlaceDp - the spot's pitch from his right shoulder less where the tips come to at that reach unaimed
        // (TongPlaceTipPitch) - he leans in (TongPlaceLean) and nods (PourNod): reached in by TongPlaceReach, let go at TongPlaceSet, held to
        // TongPlaceHold, drawn back by TongPlaceBack. The spot is the top of the block it went on, raised by how far the thing hung below the tips
        // (tongLoadDrop), so it comes down onto the block, not into it. PlaceArm's one-arm reach doesn't play for it
        const float TongPlaceReach = 0.3f, TongPlaceSet = 0.34f, TongPlaceHold = 0.5f, TongPlaceBack = 0.9f, TongPlaceLean = 0.2f, TongPlaceTipPitch = -0.502f;
        const float TongGripSlide = 3f;
        float tongLoadDrop = 0.15f, tongPlaceDp;
        float TongPlaceT()   // (time since a hot thing was set down from the tongs; -1 if none)
        {
            if (placer == null || !placer.PlacedTongs) return -1f;
            float t = Time.time - placer.PlacedAt;
            return t >= 0f && t <= TongPlaceBack ? t : -1f;
        }
        float TongPlace01()
        {
            float t = TongPlaceT();
            if (t < 0f) return 0f;
            if (t < TongPlaceReach) return Mathf.SmoothStep(0f, 1f, t / TongPlaceReach);
            if (t < TongPlaceHold) return 1f;
            return 1f - Mathf.SmoothStep(0f, 1f, (t - TongPlaceHold) / (TongPlaceBack - TongPlaceHold));
        }
        bool TongsTwo() => tongLoad != null || (WoodenTongs.Is(R.heldKind) && TongPlaceT() >= 0f);   // (two-handed on them: a load in them, or setting one down)   // (the tongs' turn to his body last frame - for when the crucible's settled in them, 2026-11-23 15:59)
        void TongArms(float dt)
        {
            if (tongModel == null || tongHolder == null) { tongPivA = tongPivB = tongModel = tongHolder = null; return; }
            bool two = TongsTwo();
            // (shut with nothing in them - on the shoulder, carried one-handed - since 2026-11-23 15:59, user: "ok the tong sit open on the shoulder when they to ne closed also the crucibale becomes turned left to right in the tongs when scrolled over looking in the corospinndind direction": open, 1, till then)
            // setting a hot thing down from them (rebuilt 2026-11-23 17:17, user: "yes led add those back in" from tongs-set-down-animation.md and tongs-grip-on-rope.md - the other chat's 2026-11-23 01:11 - 01:57 work, lost when PlayerModel was overwritten at 02:04): shut on it at the last pinch till the let-go (TongPlaceSet), then opened to let it go at
            // twice the speed, shut again once drawn back
            float tp = TongPlaceT();
            if (tp >= 0f && tp < TongPlaceBack) tongOpen = Mathf.MoveTowards(tongOpen, tp < TongPlaceSet ? tongPinch : 1f, dt * (tp < TongPlaceSet ? 4f : 8f));
            else tongOpen = Mathf.MoveTowards(tongOpen, two ? tongPinch : 0f, dt * 4f);   // (on a hot thing open just enough to pinch it - 16:30)
            tongTwo = Mathf.MoveTowards(tongTwo, two ? 1f : 0f, dt * 5f);
            if (tongPivA != null) tongPivA.localRotation = Quaternion.Euler(0f, -TongOpenAngle * tongOpen * Mathf.Rad2Deg, 0f);
            if (tongPivB != null) tongPivB.localRotation = Quaternion.Euler(0f, TongOpenAngle * tongOpen * Mathf.Rad2Deg, 0f);
            tongHolder.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, BladeSpin * tongSide * (1f - tongTwo) * Mathf.Rad2Deg, 0f);
            // slid TongGripSlide sixteenths up through the fists, so they grip the back half of the rope (x -10, not its front edge, -7) - one-handed or
            // two (rebuilt 2026-11-23 17:17, user: "yes led add those back in" from tongs-set-down-animation.md and tongs-grip-on-rope.md - the other chat's 2026-11-23 01:11 - 01:57 work, lost when PlayerModel was overwritten at 02:04)
            tongModel.localPosition = tongBase - tongModel.localRotation * new Vector3(-TongGripSlide / 16f, 0f, TongArmZ / 16f * tongTwo) * HeldAxeScale;
        }
        static Mesh[] SplitTongs(Mesh m)
        {
            // each triangle by its middle (in sixteenths): the rope's rings (x -11..-7, out past the arms) fixed, the rest by the side of z
            // it's on (the tips' inner faces, at z 0, by their normals)
            var v = m.vertices; var n = m.normals; var uv = m.uv; var col = m.colors; var t = m.triangles;
            var lists = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                var c = (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) * (16f / 3f);
                // (a rope ring's: any corner of it out past the arms - 2026-11-23 22:03, user: "the mesh tears on the rope for the tongs": by the
                //  triangle's middle alone, the two halves of each ring's end faces went one to each arm and split apart as the tongs opened)
                bool rope = false;
                for (int k = 0; k < 3; k++) { var q = v[t[i + k]] * 16f; if (Mathf.Abs(q.z) > 2.25f || q.y < -7.25f || q.y > -4.75f) rope = true; }
                int w;
                if (c.x > -11.01f && c.x < -6.99f && (rope || Mathf.Abs(c.z) < 0.01f)) w = 0;
                else if (Mathf.Abs(c.z) < 0.01f) w = n.Length > t[i] && n[t[i]].z < 0f ? 1 : 2;
                else w = c.z > 0f ? 1 : 2;
                lists[w].Add(t[i]); lists[w].Add(t[i + 1]); lists[w].Add(t[i + 2]);
            }
            var outM = new Mesh[3];
            for (int k = 0; k < 3; k++)
            {
                var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pu = new List<Vector2>(); var pc = new List<Color>(); var pt = new List<int>();
                foreach (int i in lists[k])
                {
                    pt.Add(pv.Count); pv.Add(v[i]);
                    if (n.Length > i) pn.Add(n[i]);
                    if (uv.Length > i) pu.Add(uv[i]);
                    if (col.Length > i) pc.Add(col[i]);
                }
                var mk = new Mesh { name = "Wooden Tongs Part " + k };
                mk.SetVertices(pv); if (pn.Count == pv.Count) mk.SetNormals(pn); else mk.RecalculateNormals();
                if (pu.Count == pv.Count) mk.SetUVs(0, pu);
                if (pc.Count == pv.Count) mk.SetColors(pc);
                mk.SetTriangles(pt, 0); mk.RecalculateBounds();
                outM[k] = mk;
            }
            return outM;
        }
        Transform TongPart(Transform model, Mesh mesh, Material[] mats, Arm a, string pivotName)
        {
            Transform parent = model, piv = null;
            if (pivotName != null)
            {
                piv = new GameObject(pivotName).transform;
                piv.SetParent(model, false);
                piv.localPosition = new Vector3(TongPivot / 16f, 0f, 0f);
                parent = piv;
            }
            var go = new GameObject("Tongs Part");
            go.transform.SetParent(parent, false);
            if (piv != null) go.transform.localPosition = new Vector3(-TongPivot / 16f, 0f, 0f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.forceRenderingOff = !shown;
            a.heldParts.Add(mr);
            return piv;
        }

        void HoldIn(Arm a, ItemKind kind, ItemStack stack = default)
        {
            BlockType b = kind == ItemKind.Block ? stack.block : null;
            int hh = Durability.LookOf(stack);   // (and a shovel's blade's wood, 01:09)   // (an axe or knife made with a crude stick shows it in the hand, 2026-10-27)
            bool full = b != null && BoxStore.Full(stack);
            if (kind == a.heldKind && b == a.heldBlock && hh == a.heldHandle && full == a.heldFull) return;
            a.heldKind = kind;
            a.heldBlock = b;
            a.heldFull = full;
            a.heldHandle = hh;
            a.heldParts.Clear();
            if (a.held != null) { Destroy(a.held.gameObject); a.held = null; }
            if (kind == ItemKind.Empty) return;
            if (ShieldModel.Is(kind))   // (any of the three sizes - 2026-11-12)
            {
                // the Crude Shield (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose Right Mouse held, a crude wooden shield): strapped on the forearm - its loops on the arm's outer side
                // (ShieldOnArm across the forearm's out, down along it from the elbow), its face out from it, its top toward the elbow; the
                // hand closed on the grip (the Player Movement page's SHIELD - mirrored, as this world is)
                if (!DroppedItems.LookFor(ItemStack.Of(kind, 1), out Mesh shMesh, out Material[] shMats) || shMesh == null) { a.heldKind = ItemKind.Empty; return; }
                var hsh = new GameObject("Held Shield");
                hsh.transform.SetParent(a.elbow, false);
                hsh.transform.localRotation = ShieldMountOn(a);   // (a quarter turn right on the forearm - 2026-11-12)
                hsh.transform.localPosition = new Vector3(-a.side * ShieldOnArm.x, ShieldOnArm.y, ShieldOnArm.z);
                hsh.transform.localScale = Vector3.one * ShieldSize;
                hsh.AddComponent<MeshFilter>().sharedMesh = shMesh;
                var shr = hsh.AddComponent<MeshRenderer>();
                shr.sharedMaterials = shMats;
                shr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                shr.forceRenderingOff = !shown;
                a.heldParts.Add(shr);
                a.held = hsh.transform;
                return;
            }
            if (CrudeStickSize(kind) >= 0)
            {
                // a crude stick (2026-10-26, "slide them in to use the same as the others"): held as the regular stick of its size,
                // HeldCrudeStickMesh in its own wood's sheet (DroppedItems' look for it gives the sheet)
                if (Forgotten.Player.DroppedItems.LookFor(ItemStack.Of(kind, 1), out var cMesh, out var cMats) && cMats != null)
                {
                    var cs = new GameObject("Held Crude Stick");
                    cs.transform.SetParent(a.wrist, false);
                    cs.AddComponent<MeshFilter>().sharedMesh = HeldCrudeStickMesh(CrudeStickSize(kind), a.side);
                    var cmr = cs.AddComponent<MeshRenderer>();
                    cmr.sharedMaterials = cMats;
                    cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    cmr.forceRenderingOff = !shown;
                    a.heldParts.Add(cmr);
                    a.held = cs.transform;
                    // sharpened (2026-10-29): its whittled point on the end out in front of the fist - SharpStick
                    if (SharpStick.Is(stack)) { var cmf = cs.GetComponent<MeshFilter>(); var whole = cmf.sharedMesh; var pr = SharpStick.AddPoint(cs.transform, whole, cMats[0], 2, 1, shown); cmf.sharedMesh = SharpStick.Shaft(whole, 2, 1); if (pr != null) a.heldParts.Add(pr); }   // (its shaft cut back for the point, so it's as long as a plain one - 2026-10-30 03:18)
                    // a skewer (2026-10-30 00:47): the meat's slice run onto its far end - Skewer
                    if (Skewer.Loaded(stack)) { var sk = Skewer.AddMeat(cs.transform, cs.GetComponent<MeshFilter>().sharedMesh, stack, SkewerMeatSize, shown); if (sk != null) a.heldParts.Add(sk); }
                    return;
                }
            }
            if (ToolGripped(kind))
            {
                // the new tools (2026-11-17, user: "bunch of new items lets make holding animations for them"): gripped as the bone is - their
                // length along the wrist's forward axis (the knuckles' line, up out of the fist), their own model (DroppedItems' look) at one
                // scale. The Stone Hammer by its handle a quarter of the way up, its head up top and across the palm's way as the axe's blade;
                // the Wooden Tongs just past their bound end, the rope below the fist and the arms side by side across the fist so it squeezes
                // them; the Rot Iron Stick by its middle and the Rot Iron Chisel back from its edge, at the small stick's grip
                if (DroppedItems.LookFor(ItemStack.Of(kind, 1), out Mesh tMesh, out Material[] tMats) && tMesh != null)
                {
                    // (the rods as thick as the crude sticks since 2026-11-18 16:57 - user: "Lets make the rods the same thickness as crude sticks": the
                    // Large Rot Iron Rod at the torch grip, 0.05 thick as the crude large stick; the Medium at the small stick's grip, 0.035 as the crude
                    // medium; RotIronPiece draws their two voxels across a twentieth each)
                    bool big = StoneHammer.Is(kind) || WoodenTongs.Is(kind) || kind == ItemKind.RotIronStick || kind == ItemKind.RotIronStickMedium || kind == ItemKind.RotIronStickSmall || RotIronPiece.IsPipe(kind) || ClayStick.Is(kind);   // (the medium and small rods too, as thick as the crude sticks - 22:25)   // (the clay sticks too - 2026-11-22 21:22, user: "let make a clay stick")   // (the pipe as the Large Rod - 2026-11-22 20:50, user: "Lets make a pipe")
                    var tgrip = big ? TorchGripAt : StickGripAt;
                    // (the chisel held point down as a chisel is since 21:32 - its edge out of the bottom of the fist, its butt up out of the top for
                    // the hammer: turned half over, gripped HeldChiselOn 32nds toward its edge from its middle (-1: 1/32 toward its butt, pushed down in the grip 23:23); it was edge up, 2/32 back of its middle)
                    var trot = StoneHammer.Is(kind) ? Quaternion.FromToRotation(Vector3.up, Vector3.forward) : kind == ItemKind.RotIronChisel ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity;
                    float tk = StoneHammer.Is(kind) ? HeldHammerScale : WoodenTongs.Is(kind) ? HeldTongsScale : kind == ItemKind.RotIronStickMedium || kind == ItemKind.RotIronStickSmall ? HeldRodMediumScale : HeldRodScale;   // (the small rod as thick as the medium - 22:16)
                    var tb = tMesh.bounds;
                    var tat = StoneHammer.Is(kind) ? new Vector3(tb.center.x, tb.min.y + HeldHammerGrip / 32f, tb.center.z)
                            : WoodenTongs.Is(kind) ? new Vector3(tb.center.x, tb.center.y, tb.min.z + HeldTongsGrip / 32f)
                            : kind == ItemKind.RotIronChisel ? new Vector3(tb.center.x, tb.center.y, tb.center.z + HeldChiselOn / 32f) : tb.center;
                    // (the rods and the pipe the size of their stick - 2026-11-23 22:20, user: "lets make shure they match there stick counter arts in size":
                    //  HeldStickLen long along the wrist's forward axis (the model's z), HeldStickThick square across, their middle on the grip as the crude
                    //  sticks' - the small rod as the small stick, the medium as the medium, the large and the pipe as the large; the Player Movement page's setTool)
                    int rsz = kind == ItemKind.RotIronStickSmall || kind == ItemKind.RotIronPipeShort ? 0 : kind == ItemKind.RotIronStickMedium || kind == ItemKind.RotIronPipeMedium ? 1 : kind == ItemKind.RotIronStick || kind == ItemKind.RotIronPipe ? 2 : -1;   // (the medium and short pipes as the medium and small rods - 2026-11-25 21:18)
                    // (built at that size since 2026-11-24 02:51, user: "the texters on the pipe and rod are streched": squeezed across more than along, their
                    // texels came out long and thin; RotIronPiece.BuildHeld makes them square, drawn at scale 1 - the Player Movement page's heldRodMesh)
                    // (the pipe at the rods' voxel since 2026-11-24 15:05, user: "the scale is off from the rot iron pipe a rod should be able to fit in it": a voxel
                    // CrudeStickThick / 4 for all of them, so the pipe's 6 across are 1.5 x CrudeStickThick (0.075) and its 4-voxel bore exactly a held rod's 0.05;
                    // it was squeezed to CrudeStickThick across)
                    if (rsz >= 0) { tMesh = RotIronPiece.BuildHeld(kind, RotIronPiece.IsPipe(kind) ? CrudeStickThick * 1.5f : CrudeStickThick, HeldStickLen[rsz]); tb = tMesh.bounds; tat = tb.center; }
                    var tsc = rsz < 0 ? Vector3.one * tk : Vector3.one;
                    var ht = new GameObject("Held Tool");
                    ht.transform.SetParent(a.wrist, false);
                    ht.transform.localRotation = trot;
                    ht.transform.localScale = tsc;
                    ht.transform.localPosition = new Vector3((tgrip.x + (RotIronPiece.IsPipe(kind) ? PipeGripOut : 0f)) * a.side, tgrip.y, 0f) - trot * Vector3.Scale(tat, tsc);   // (the pipe's middle a little out from the palm - 15:08)
                    ht.AddComponent<MeshFilter>().sharedMesh = tMesh;
                    var tmr = ht.AddComponent<MeshRenderer>();
                    tmr.sharedMaterials = tMats;
                    tmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    tmr.forceRenderingOff = !shown;
                    tmr.SetPropertyBlock(mpb);
                    a.heldParts.Add(tmr);
                    a.held = ht.transform;
                    return;
                }
                a.heldKind = ItemKind.Empty; a.heldBlock = null; return;
            }
            if (BoneModel.SizeOf(kind) >= 0)
            {
                // a bone (2026-10-29 17:59): held as a stick of its size is - its length along the wrist's forward axis, its middle on the
                // grip (the torch grip's for the large one, swung as a club), at one scale: large about 0.56 long, medium (half of it) 0.32, small 0.22
                if (DroppedItems.LookFor(ItemStack.Of(kind, 1), out Mesh boneMesh, out Material[] boneMats) && boneMesh != null)
                {
                    // (2026-11-22 03:28, user: "ok lets look at hell bones and fix clipping in the hand": their 2-sixteenth shaft at 0.45 was 0.056 thick, the small
                    //  and medium in the stick grip fitted to 0.035 - most of the fingers were up to 9 mm inside it. All at 0.4 now, 0.05 thick, all in the torch
                    //  grip, which is fitted to 0.05 - checked on the Player Movement page's rig: no finger inside any of them)
                    var bgrip = TorchGripAt;
                    var brot = Quaternion.FromToRotation(Vector3.right, Vector3.forward);
                    var hbn = new GameObject("Held Bone");
                    hbn.transform.SetParent(a.wrist, false);
                    hbn.transform.localRotation = brot;
                    const float bk = 0.4f;   // (all at one scale since 21:10 - the medium half the large, the small a piece of it: the large about 0.56 long, the medium 0.32, the small 0.22)
                    hbn.transform.localScale = Vector3.one * bk;
                    hbn.transform.localPosition = new Vector3(bgrip.x * a.side, bgrip.y, 0f) - brot * (boneMesh.bounds.center * bk);
                    hbn.AddComponent<MeshFilter>().sharedMesh = boneMesh;
                    var bmr = hbn.AddComponent<MeshRenderer>();
                    bmr.sharedMaterials = boneMats;
                    bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    bmr.forceRenderingOff = !shown;
                    a.heldParts.Add(bmr);
                    a.held = hbn.transform;
                    return;
                }
                a.heldKind = ItemKind.Empty; a.heldBlock = null; return;
            }
            if (kind == ItemKind.Stick || kind == ItemKind.LargeStick || kind == ItemKind.SmallStick)
            {
                bool large = kind == ItemKind.LargeStick;   // (2026-10-25: a third longer and half again as thick, held the same way)
                // its own model (2026-10-26, user: "let's work on the held stick model"): the stick as it lies and drops
                // (LyingModels via DroppedItems.LookFor - square, in the fallen stick's bark, the medium one's twig and all),
                // its length along the knuckles' line as before: small 0.4, medium 0.75, large 1.0 long (model units), held a
                // third of the way up (the small one nearer its end). Uniformly scaled, so it's as thick as the stick really is.
                // The plain brown rod below only if the model can't be had.
                bool leg = SpiderLeg.Is(stack);   // (a spider leg: its own model, held as the stick - 2026-11-07 21:37)
                if (Forgotten.Player.DroppedItems.LookFor(leg ? SpiderLeg.Of(kind, 1) : Durability.BarkLike(kind, stack), out var stickMesh, out var stickMats) && stickMesh != null)   // (a birch stick in its bark - 2026-11-28)
                {
                    // held as the Player Movement page holds it (2026-10-26, user: "let's make sure the game uses these for holding the
                    // items"): the stick's own model made into a held one by HeldStickMesh - shorter and thinner ("the sticks are a bit
                    // large for what they are"), held by its middle ("slide them down so they're held from the middle"; the medium one
                    // 0.08 further up, "slide the medium stick up some", which takes its twig out of his fingers), closed underneath, its
                    // bark in whole square pixels. Its length runs along the hand's forward axis, from where the grip closes: the stick
                    // grip's spot for the small and medium, the torch grip's for the large ("move those fingers out so they don't clip").
                    int size = kind == ItemKind.SmallStick ? 0 : large ? 2 : 1;
                    var heldMesh = HeldStickMesh(stickMesh, size, a.side, leg);
                    if (heldMesh != null)
                    {
                        var hs = new GameObject("Held Stick");
                        hs.transform.SetParent(a.wrist, false);
                        hs.AddComponent<MeshFilter>().sharedMesh = heldMesh;
                        var mmr = hs.AddComponent<MeshRenderer>();
                        mmr.sharedMaterials = stickMats;
                        mmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                        mmr.forceRenderingOff = !shown;
                        a.heldParts.Add(mmr);
                        a.held = hs.transform;
                        // sharpened (2026-10-29): its whittled point on the end out in front of the fist - SharpStick
                        if (SharpStick.Is(stack) && stickMats != null && stickMats.Length > 0) { var pr = SharpStick.AddPoint(hs.transform, heldMesh, stickMats[0], 2, 1, shown); hs.GetComponent<MeshFilter>().sharedMesh = SharpStick.Shaft(heldMesh, 2, 1); if (pr != null) a.heldParts.Add(pr); }   // (its shaft cut back for the point and its twig off - 2026-10-30 03:18)
                        // a skewer (2026-10-30 00:47): the meat's slice run onto its far end - Skewer
                        if (Skewer.Loaded(stack)) { var sk = Skewer.AddMeat(hs.transform, heldMesh, stack, SkewerMeatSize, shown); if (sk != null) a.heldParts.Add(sk); }
                        return;
                    }
                }
                // the stick (2026-10-24, from the preview's Combat page): a plain wooden stick 0.75 long and 0.034 thick, held a third
                // of the way up in the fist, its length along the knuckles' line - set in the fist as the blade is
                var st = new GameObject("Held Stick").transform;
                st.SetParent(a.wrist, false);
                st.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, BladeSpin * a.side * Mathf.Rad2Deg, 0f);
                st.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f);
                var sp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sp.name = "Stick";
                var spc = sp.GetComponent<Collider>(); if (spc != null) Destroy(spc);
                sp.transform.SetParent(st, false);
                sp.transform.localPosition = new Vector3(0f, large ? 0.333f : 0.25f, 0f);
                sp.transform.localScale = large ? new Vector3(0.05f, 1.0f, 0.05f) : new Vector3(0.034f, 0.75f, 0.034f);
                var smr = sp.GetComponent<MeshRenderer>();
                smr.sharedMaterial = BladeMat(new Color(0.42f, 0.29f, 0.17f));
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr.forceRenderingOff = !shown;
                a.heldParts.Add(smr);
                a.held = st;
                return;
            }
            if (kind == ItemKind.BurningPlank || kind == ItemKind.PutOutPlank || kind == ItemKind.BurntPlank)
            {
                // the Burning Plank (2026-10-27 23:56): a crude plank gripped by its foot like a torch, standing up out of the fist,
                // burning at its top end, with an orange light at its flames (model units)
                var bk = new GameObject("Held Burning Plank").transform;
                bk.SetParent(a.wrist, false);
                bk.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, BladeSpin * a.side * Mathf.Rad2Deg, 0f);
                bk.localPosition = new Vector3((TorchGripAt.x + (kind == ItemKind.BurntPlank ? 0f : PlankShift)) * a.side, TorchGripAt.y, 0f);
                void PlankPart(string n, Vector3 at, Vector3 size, Color c)
                {
                    var bp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bp.name = n;
                    var bc = bp.GetComponent<Collider>(); if (bc != null) Destroy(bc);
                    bp.transform.SetParent(bk, false);
                    bp.transform.localPosition = at;
                    bp.transform.localScale = size;
                    var bmr = bp.GetComponent<MeshRenderer>();
                    bmr.sharedMaterial = BladeMat(c);
                    bmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    bmr.forceRenderingOff = !shown;
                    a.heldParts.Add(bmr);
                }
                // the plank itself: the crude plank's own model, just as it is (00:06, user: "keep the plank the same"), stood up out of the
                // fist - its length (x, -7..7 sixteenths) up, its thin y across the fist, its width along z; scaled to 0.42 long
                bool birchPlank = (stack.uses & Durability.BirchBlade) != 0;
                Vector3 flameAt = new Vector3(0f, 0.37f + PlankOut, 0f);   // (moved to the groove's spot when the board's model is there - below)
                if (DroppedItems.LookFor(ItemStack.Of(birchPlank ? ItemKind.CrudeBirchPlank : ItemKind.CrudePlank, 1), out Mesh pmesh, out Material[] pmats))
                {
                    const float ps = 0.42f / (14f / 16f);
                    var pm = new GameObject("Plank");
                    pm.transform.SetParent(bk, false);
                    pm.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // (x up, y across)
                    pm.transform.localScale = Vector3.one * ps;
                    pm.transform.localPosition = new Vector3(0f, 0.17f + PlankOut, 0f) - pm.transform.localRotation * (new Vector3(0f, -7f / 16f, 0f) * ps);   // (its middle: y -7 sixteenths)
                    // (01:23 "the in game model is the wrong one": the flame where the item's own model has it - standing in the groove by the
                    // burning end, at (5.5, -6.75, 0) sixteenths of the board - not on the end itself)
                    flameAt = pm.transform.localPosition + pm.transform.localRotation * (new Vector3(5.5f, -6.75f, 0f) / 16f * ps);
                    pm.AddComponent<MeshFilter>().sharedMesh = kind == ItemKind.BurntPlank ? BurntShortMesh(pmesh) : BurntPlankMesh(pmesh);
                    var pmr = pm.AddComponent<MeshRenderer>();
                    pmr.sharedMaterials = kind == ItemKind.BurntPlank ? BurntShortMats(pmats, birchPlank) : BurntPlankMats(pmats, birchPlank);   // (the Burnt Plank too: just its end dark - 01:12, user: "make the end just dark" - its burnt end reading the blackened end grain, no charring all over)
                    pmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    pmr.forceRenderingOff = !shown;
                    a.heldParts.Add(pmr);
                }
                else PlankPart("Plank", new Vector3(0f, 0.17f + PlankOut, 0f), new Vector3(0.11f, 0.42f, 0.035f), birchPlank ? new Color(0.62f, 0.52f, 0.38f) : new Color(0.45f, 0.33f, 0.21f));
                // the fire on its end: the torch's own flame, smaller (2026-10-28 00:04, user: "lets put a smaller verson of the torch fire
                // on the end of it")
                // (scorched round it - 00:08, user: "make the fire slightly bigger and make it look burnt around it": the plank's top end
                // blackened, a band of browned wood below it, thin skins just over its faces)
                // (00:10, user: "no just a little bit of black around the flame": only a thin black rim at the very end, round the flame's foot)
                // (00:11, user: "only on the top part were the flame is": just on its end face, under the flame - not round its sides)
                // (00:12, user: "edit the texture": no black skin over it now - the plank's own sheet blackened on its burning end, BurntPlankMats)
                if (pmesh == null) PlankPart("Char", new Vector3(0f, 0.3815f + PlankOut, 0f), new Vector3(0.05f, 0.004f, 0.16f), new Color(0.07f, 0.055f, 0.045f));
                // (put out - 2026-10-28 00:28: put away in the pack - no flame, no light: just the charred, grooved board)
                if (kind == ItemKind.BurningPlank)
                {
                    var fire = TorchModel.BuildFlame(bk, kind == ItemKind.BurningPlank ? flameAt : new Vector3(0f, 0.37f + PlankOut, 0f), TorchSize / Scale * 0.85f);   // (0.85 of a held torch's: 0.7 till 00:08)
                    fire.name = "Plank Flame";   // (kept burning straight up whichever way the plank's held - KeepFlameUp)
                    foreach (var fr in fire.GetComponentsInChildren<Renderer>()) { fr.forceRenderingOff = !shown; a.heldParts.Add(fr); }
                    var lg = new GameObject("Plank Fire").AddComponent<Light>();
                    lg.transform.SetParent(bk, false);
                    lg.transform.localPosition = new Vector3(0f, 0.52f + PlankOut, 0f);
                    lg.type = LightType.Point; lg.color = new Color(1f, 0.6f, 0.28f); lg.range = 7f; lg.intensity = 1.4f; lg.shadows = LightShadows.None;
                }
                a.held = bk;
                return;
            }
            if (kind == ItemKind.FlintKnife)
            {
                // the flint knife (2026-10-26 19:07): its own model (FlintKnifeModel) held as the axe is - the handle along the knuckles'
                // line at the axe's size (the handle 0.0525 thick, the torch grip's 0.05), gripped by the middle of the handle, the blade
                // up and its edge along the holder's x
                if (!DroppedItems.LookFor(stack.IsEmpty ? ItemStack.Of(ItemKind.FlintKnife, 1) : stack, out Mesh kmesh, out Material[] kmats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var kn = new GameObject("Held Flint Knife").transform;
                kn.SetParent(a.wrist, false);
                kn.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, BladeSpin * a.side * Mathf.Rad2Deg, 0f);
                kn.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f);
                var km = new GameObject("Knife");
                km.transform.SetParent(kn, false);
                km.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward) * (a.side > 0 ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity);   // (18:00 "in game the tools are backwards": the flip was right for the preview's hand, which is the mirror of the game's tool hand (L, side -1) - so the tool hand keeps the unflipped turn and only the other hand flips)   // (flipped half a turn about its handle, 2026-10-27 01:23 - user: "flip both tools around": the edge to the other side)
                km.transform.localScale = Vector3.one * HeldAxeScale;
                float kx = FlintKnifeModel.HandleFrom + HeldKnifeGrip;
                km.transform.localPosition = -(km.transform.localRotation * (new Vector3(kx, FlintKnifeModel.HandleMid.x, FlintKnifeModel.HandleMid.y) / 16f)) * HeldAxeScale;
                km.AddComponent<MeshFilter>().sharedMesh = kmesh;
                var kmr = km.AddComponent<MeshRenderer>();
                kmr.sharedMaterials = kmats;
                kmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                kmr.forceRenderingOff = !shown;
                a.heldParts.Add(kmr);
                a.held = kn;
                return;
            }
            if ((kind == ItemKind.Shovel || kind == ItemKind.ScrapShovel))
            {
                // the wooden shovel (2026-10-27): its own model (ShovelModel, via DroppedItems.LookFor) held as the axe is - the handle
                // along the knuckles' line at the axe's size, gripped HeldAxeGrip sixteenths up from its foot, the blade up top, its
                // broad faces to the front and back
                if (!DroppedItems.LookFor(stack.IsEmpty ? ItemStack.Of(ItemKind.Shovel, 1) : stack, out Mesh smesh, out Material[] smats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var sv = new GameObject("Held Wooden Shovel").transform;
                sv.SetParent(a.wrist, false);
                // (turned ShovelTurn about its handle - 2026-11-01 23:44, user: "shovel", their editor save anims/shovel: the blade turned -70 degrees in the fist, mirrored by side as BladeSpin is)
                sv.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, (BladeSpin * Mathf.Rad2Deg + ShovelTurn) * a.side, 0f);
                sv.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f);
                var sm = new GameObject("Shovel");
                sm.transform.SetParent(sv, false);
                sm.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward);
                sm.transform.localScale = Vector3.one * HeldAxeScale;
                float sgx = ShovelModel.HandleFrom + HeldAxeGrip;
                sm.transform.localPosition = -(sm.transform.localRotation * (new Vector3(sgx, ShovelModel.HandleMid.x, ShovelModel.HandleMid.y) / 16f)) * HeldAxeScale;
                sm.AddComponent<MeshFilter>().sharedMesh = smesh;
                var smr = sm.AddComponent<MeshRenderer>();
                smr.sharedMaterials = smats;
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr.forceRenderingOff = !shown;
                a.heldParts.Add(smr);
                a.held = sv;
                return;
            }
            if ((kind == ItemKind.FlintAxe || kind == ItemKind.ScrapPickaxe || kind == ItemKind.ScrapAxe || kind == ItemKind.ScrapSword || kind == ItemKind.StoneHammer || kind == ItemKind.WoodenTongs))
            {
                // the flint axe (2026-10-26, user: "ok let's make a flint axe" - it chops wood and it's a weapon): its own model
                // (FlintAxeModel, via DroppedItems.LookFor - in its own lit material) held as the blade is, its handle along the
                // knuckles' line, gripped HeldAxeGrip sixteenths up from the handle's foot so a little of it shows below the fist,
                // the head up top and its edge out along the holder's x (the side the blade's edge faces). HeldAxeScale makes the
                // 2-sixteenths handle 0.0525 thick - the torch grip's 0.05.
                if (!DroppedItems.LookFor(stack.IsEmpty ? ItemStack.Of(kind, 1) : stack, out Mesh amesh, out Material[] amats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var ax = new GameObject("Held Flint Axe").transform;
                ax.SetParent(a.wrist, false);
                ax.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, BladeSpin * a.side * Mathf.Rad2Deg, 0f);
                ax.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f);
                var am = new GameObject("Axe");
                am.transform.SetParent(ax, false);
                // (the model's x - its handle - up the holder's y; its z - toward the edge - along the holder's x; its y across)
                am.transform.localRotation = Quaternion.LookRotation(Vector3.right, Vector3.forward) * (a.side > 0 ? Quaternion.Euler(180f, 0f, 0f) : Quaternion.identity);   // (18:00 "in game the tools are backwards": the flip was right for the preview's hand, which is the mirror of the game's tool hand (L, side -1) - so the tool hand keeps the unflipped turn and only the other hand flips)   // (flipped half a turn about its handle, 01:23 "flip both tools around": the edge along the holder's -x)
                am.transform.localScale = Vector3.one * HeldAxeScale;
                float gx = FlintAxeModel.HandleFrom + HeldAxeGrip;
                // (2026-11-19 01:03, user: "its clipping thru the hand" - the Stone Hammer held as the axe: its handle is a sixteenth higher than the
                // axe's (y -6..-4, lifted with its rope 2026-11-17 19:34), so on the axe's HandleMid it sat a sixteenth off the fist's middle, through
                // the fingers - gripped on its own handle's middle now, HammerHandleMid)
                var hmid = StoneHammer.Is(kind) ? HammerHandleMid : FlintAxeModel.HandleMid;
                am.transform.localPosition = -(am.transform.localRotation * (new Vector3(gx, hmid.x, hmid.y) / 16f)) * HeldAxeScale;
                if (StoneHammer.Is(kind) && a == L) { hamModel = am.transform; hamBase = am.transform.localPosition; hamChoke = 0f; }   // (choked up over the chisel - HammerGrip, 21:32)
                if (WoodenTongs.Is(kind))
                {
                    // the tongs cut in three so they open (2026-11-18 16:13 - TongArms): the rope fixed on the model, each arm on a pivot at
                    // the rope's front
                    var parts = SplitTongs(amesh);
                    TongPart(am.transform, parts[0], amats, a, null);
                    tongPivA = TongPart(am.transform, parts[1], amats, a, "Tongs Arm +");
                    tongPivB = TongPart(am.transform, parts[2], amats, a, "Tongs Arm -");
                    tongModel = am.transform; tongHolder = ax; tongBase = am.transform.localPosition; tongSide = a.side;
                    a.held = ax;
                    return;
                }
                am.AddComponent<MeshFilter>().sharedMesh = amesh;
                var amr = am.AddComponent<MeshRenderer>();
                amr.sharedMaterials = amats;
                amr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                amr.forceRenderingOff = !shown;
                a.heldParts.Add(amr);
                a.held = ax;
                return;
            }
            if (IsSquare(kind))
            {
                // a crude plank square flat on the turned-up palm (22:34), as the woven fabric: its own model (CrudeSquareModel - x -3.5..3.5,
                // y -8..-6, z -3..3, the bark along +z) turned so its up is the palm's out (the wrist's x times the side) - its length across
                // the fingers, its width along the wrist's z - its bottom (y -8) SquareOnPalm out from the palm
                if (!DroppedItems.LookFor(ItemStack.Of(kind, 1), out Mesh qmesh, out Material[] qmats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var hq = new GameObject("Held Plank Square");
                hq.transform.SetParent(a.wrist, false);
                float qL = HeldSquareSize;
                hq.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);
                hq.transform.localScale = Vector3.one * qL;
                hq.transform.localPosition = new Vector3(a.side * (SquareOnPalm + qL / 2f), HeldBlockAlong, 0f);   // (its bottom, half its cube down, on the spot)
                hq.AddComponent<MeshFilter>().sharedMesh = qmesh;
                var qr = hq.AddComponent<MeshRenderer>();
                qr.sharedMaterials = qmats;
                qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                qr.forceRenderingOff = !shown;
                a.heldParts.Add(qr);
                a.held = hq.transform;
                return;
            }
            if (IsUnderArm(kind))
            {
                if (IngotMoldModel.Is(kind))
                {
                    // a clay mold under the arm (2026-11-24 03:38, user: "lets hold all the clay molds under the arm"; it sat small on the palm): every mold, fired or
                    // not, filled or cast, its own look (DroppedItems), carried as the rot iron plates are - at their scale (a mold's voxels are a 32nd, as theirs:
                    // HeldRotPlateSide / 28 a voxel), its longer side forward, its other side down, its open top out to his side (the cavity facing out), its inner
                    // face, top and front edge where the plates' are; the plank's arm (HoldPose). The Pipe Mold (a column 16 x 32 x 16) lies along his side, its
                    // length forward, its open end out - the arm goes through it (asked: "Under the arm anyway"). The Player Movement page's MoldUnderArm
                    if (!DroppedItems.LookFor(stack, out Mesh moMesh, out Material[] moMats) || moMesh == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                    var mob = moMesh.bounds;
                    float mos = HeldRotPlateSide / 28f * 32f;
                    bool moPipe = IngotMoldModel.ShapeOf(stack) == IngotMoldModel.Pipe, moXLong = mob.size.x > mob.size.z;
                    var mor = moPipe ? Quaternion.LookRotation(Vector3.left, Vector3.forward) : moXLong ? Quaternion.LookRotation(Vector3.down, Vector3.left) : Quaternion.LookRotation(Vector3.forward, Vector3.left);
                    var mosc = moPipe ? new Vector3(mos, mos, mos * a.side) : new Vector3(mos, mos * a.side, mos);
                    float moOut = (moPipe ? mob.size.z : mob.size.y) * mos, moTall = (moPipe || !moXLong ? mob.size.x : mob.size.z) * mos, moLen = (moPipe ? mob.size.y : moXLong ? mob.size.x : mob.size.z) * mos;
                    var hmo = new GameObject(moPipe ? "Carried Pipe Mold" : "Carried Mold").transform;   // (the pipe mold named apart: its own arm - HoldPose)
                    hmo.SetParent(chest, false);
                    hmo.localRotation = mor;
                    hmo.localScale = mosc;
                    hmo.localPosition = (moPipe
                        // (the Pipe Mold up on the shoulder - 2026-11-24 05:25, user: "Lets put it up on the shoulder": lying along the shoulder's top, its length
                        // forward, its open end out, its inner side PipeMoldShoulderInner (clear of the head), its underside on the shoulder, its middle at
                        // PipeMoldShoulderZ; the arm up beside it, the hand on its outer side near the front - PipeMoldArm)
                        ? new Vector3((PipeMoldShoulderInner - moOut * 0.5f) * a.side, PipeMoldShoulderBottom + moTall * 0.5f, PipeMoldShoulderZ)
                        : new Vector3((PlateUnderInner - moOut * 0.5f) * a.side, PlateUnderTop - moTall * 0.5f, PlateUnderFront - moLen * 0.5f)) - mor * Vector3.Scale(mob.center, mosc);
                    hmo.gameObject.AddComponent<MeshFilter>().sharedMesh = moMesh;
                    var momr = hmo.gameObject.AddComponent<MeshRenderer>();
                    momr.sharedMaterials = moMats;
                    momr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    momr.forceRenderingOff = !shown;
                    momr.SetPropertyBlock(mpb);
                    a.heldParts.Add(momr);
                    a.held = hmo;
                    return;
                }
                if (kind == ItemKind.RotIronPlate || kind == ItemKind.RotIronPlateHalfLarge || kind == ItemKind.RotIronPlateMedium || kind == ItemKind.RotIronPlateHalfMedium)   // (the Medium too, 03:11, and the Half Medium, 03:14, at the same scale: its 14 x 14 at half HeldRotPlateSide - RotPlateLen)   // (and the Half Large the same way - 03:09, user: "ok now lets do the Half Large Rot Iron Plate the same way": its 28 long the full plate's, so the same scale - HeldRotPlateSide by half that)
                {
                    // the Rot Iron Plate under the arm (2026-11-24 02:56, user: "ok now lets do the Rot Iron Plate under the arm"; it was on the palm): as the
                    // large scrap plate is carried - its 28 x 28 face along his side, its length forward, its thin side against the ribs - HeldRotPlateSide
                    // across (it's nearly a block across at its own size, far too big), its inner face, top and front edge where the scrap plates' are
                    // (PlateUnderInner / Top / Front), the fingers across its front edge; the plank's arm. RotIronPiece draws every face, so no closing
                    // needed. The Player Movement page's ROT_PLATE_UNDER
                    if (!DroppedItems.LookFor(ItemStack.Of(kind, 1), out Mesh rpMesh, out Material[] rpMats) || rpMesh == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                    var rpb = rpMesh.bounds;
                    float rps = HeldRotPlateSide * (kind == ItemKind.RotIronPlateMedium || kind == ItemKind.RotIronPlateHalfMedium ? 0.5f : 1f) / Mathf.Max(0.0001f, rpb.size.x);   // (the same scale for each: the full and half large 28 long, the medium 14)
                    var rpr = Quaternion.LookRotation(Vector3.down, Vector3.left);   // (its x forward, its y out to his side, its z down - the large scrap plate's)
                    var rpsc = new Vector3(rps, rps * a.side, rps);
                    float rpth = rpb.size.y * rps, rptall = rpb.size.z * rps, rplen = rpb.size.x * rps;
                    var hrp = new GameObject("Carried Rot Iron Plate").transform;
                    hrp.SetParent(chest, false);
                    hrp.localRotation = rpr;
                    hrp.localScale = rpsc;
                    hrp.localPosition = new Vector3((PlateUnderInner - rpth * 0.5f) * a.side, PlateUnderTop - rptall * 0.5f, PlateUnderFront - (kind == ItemKind.RotIronPlateMedium || kind == ItemKind.RotIronPlateHalfMedium ? RotPlateBackMedium : 0f) - rplen * 0.5f) - rpr * Vector3.Scale(rpb.center, rpsc);
                    hrp.gameObject.AddComponent<MeshFilter>().sharedMesh = rpMesh;
                    var rpmr = hrp.gameObject.AddComponent<MeshRenderer>();
                    rpmr.sharedMaterials = rpMats;
                    rpmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    rpmr.forceRenderingOff = !shown;
                    rpmr.SetPropertyBlock(mpb);
                    a.heldParts.Add(rpmr);
                    a.held = hrp;
                    return;
                }
                // a crude plank or a cut log carried under the arm (2026-10-26, user: "let's do holding a plank and a log" - both "under the arm";
                // the Player Movement page's Plank / Log under the arm): its own model (DroppedItems' look), tucked against his side at mid-chest,
                // pointing forward - on the chest, not the hand, so it stays put while the arm (HoldPose) clamps it against the ribs and the
                // hand holds its front end. The log lies bark up and out (its x forward, its z out to the side); the plank stands on edge (its x
                // forward, its thin y across, its bark edge up). Mirrored to the other side by its own scale. (Fitted in the preview by search:
                // the arm clear of it, the palm on its outer face by the front - 3.3 cm off for the plank, 6.2 for the log.)
                if (kind == ItemKind.Campfire || CampfireRigs.Is(kind))   // (and the spit roaster and smoker stick, bundled as it is - 2026-11-02)
                {
                    // (the campfire's bundle of its own sticks - its length along x, its foot on y 0, centred - lying with its length forward)
                    var hc = new GameObject("Carried Campfire");
                    hc.transform.SetParent(chest, false);
                    hc.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // (its x forward, its z out to the side)
                    hc.transform.localScale = new Vector3(CarriedBundleSize, CarriedBundleSize, CarriedBundleSize * a.side);
                    hc.transform.localPosition = new Vector3(CarriedBundleAt.x * a.side, CarriedBundleAt.y - 1.5f / 16f * CarriedBundleSize, CarriedBundleAt.z);   // (its middle: y 1.5 sixteenths)
                    bool rigItem = CampfireRigs.Is(kind);
                    hc.AddComponent<MeshFilter>().sharedMesh = rigItem ? CampfireRigs.RigMesh(CampfireRigs.RigOf(kind), false, (byte)(stack.uses & 63)) : CampfireModel.BuildBundle((byte)(stack.uses & 63));
                    var cr = hc.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = rigItem ? CampfireRigs.Mats() : CampfireModel.BundleMats();
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    cr.forceRenderingOff = !shown;
                    a.heldParts.Add(cr);
                    a.held = hc.transform;
                    return;
                }
                if (!DroppedItems.LookFor(stack.IsEmpty ? ItemStack.Of(kind, 1) : stack, out Mesh wmesh, out Material[] wmats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var hw = new GameObject("Carried " + kind);
                hw.transform.SetParent(chest, false);
                bool plank = kind == ItemKind.CrudePlank || kind == ItemKind.CrudeBirchPlank;
                float ws = plank ? CarriedPlankSize : CarriedLogSize;
                Vector3 at = plank ? CarriedPlankAt : CarriedLogAt;
                if (plank)
                {
                    hw.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);   // (its x forward, its y across, its z up)
                    hw.transform.localScale = new Vector3(ws, ws * a.side, ws);
                    hw.transform.localPosition = new Vector3(at.x * a.side + 7f / 16f * ws * a.side, at.y, at.z);   // (its middle: y -7 sixteenths)
                }
                else
                {
                    hw.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // (its x forward, its z out to the side)
                    hw.transform.localScale = new Vector3(ws, ws, ws * a.side);
                    hw.transform.localPosition = new Vector3(at.x * a.side, at.y + 4.5f / 16f * ws, at.z);   // (its middle: y -4.5 sixteenths)
                }
                hw.AddComponent<MeshFilter>().sharedMesh = wmesh;
                var wr = hw.AddComponent<MeshRenderer>();
                wr.sharedMaterials = wmats;
                wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                wr.forceRenderingOff = !shown;
                a.heldParts.Add(wr);
                a.held = hw.transform;
                return;
            }
            if (IsRope(kind) || kind == ItemKind.WovenFabric)
            {
                // (the woven fiber fabric, 2026-10-26, user: "let's do one for woven fiber fabric": carried as the coils are, hanging from the
                // fist by its folded edge on its +z side - its three layers the torch grip's 0.05 thick at HeldFabricSize - stood on edge along
                // the way he faces)
                // the ropes in the hand (2026-10-26, user: "we need a holding animation for all ropes in game"), each its own model (as dropped):
                //  - the short rope gripped by its middle like the rope fiber - its length along the hand's forward axis, its core (2 x 2
                //    sixteenths) where the torch grip closes, at a size that makes it the torch's 0.05 thick;
                //  - the rope and the long rope carried as you carry a coil: the hand through its top, closed round the turns stacked on one
                //    side, the coil hanging below the fist, stood on its edge along the way he faces (its x along the hand's forward axis, its
                //    height across the palm, its depth hanging down). Mirrored for the other hand by its own scale.
                if (!DroppedItems.LookFor(SilkCord.Is(stack) ? stack.With(1) : ItemStack.Of(kind, 1), out Mesh rmesh, out Material[] rmats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }   // (a silk cord in silk - 2026-11-07 21:26)
                var hr = new GameObject("Held " + kind);
                hr.transform.SetParent(a.wrist, false);
                if (kind == ItemKind.ShortRope)
                {
                    hr.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // (its x onto the wrist's z, its z onto the wrist's -x)
                    hr.transform.localScale = new Vector3(HeldShortRopeSize, HeldShortRopeSize, HeldShortRopeSize * a.side);
                    hr.transform.localPosition = new Vector3(StickGripAt.x * a.side, StickGripAt.y - (-7f / 16f) * HeldShortRopeSize, 0f);   // (its core's middle: y -7, z 0 sixteenths - on the stick grip's spot since 22:36, thinner)
                }
                else if (kind == ItemKind.ShortString)
                {
                    // the short string (22:38) gripped as the short rope, but in the stick grip - its 1-thick cord, at HeldShortStringSize a small
                    // stick's 0.03 - its core's middle (y -7.5, z 0.5 sixteenths) on the stick grip's spot
                    float ss = HeldShortStringSize;
                    hr.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // (its x onto the wrist's z, its z onto the wrist's -x)
                    hr.transform.localScale = new Vector3(ss, ss, ss * a.side);
                    hr.transform.localPosition = new Vector3(StickGripAt.x * a.side + 0.5f / 16f * ss * a.side, StickGripAt.y + 7.5f / 16f * ss, 0f);
                }
                else if (kind == ItemKind.LongRope)
                {
                    // over the forearm (20:41, user: "let's work on woven fabric and long rope grip" - "over the forearm"; its four turns were three
                    // times too thick for a fist): under the elbow, so the forearm - brought up level in front (HoldPose) - runs through the coil, its
                    // top turns resting on the forearm's top toward the wrist (clear of the chest) and the rest hanging below. Turned half round about
                    // its z (its x across the forearm, its trailing end out to his side; the turns along it; its depth up), mirrored by its own x scale.
                    // (Traced in the preview: the forearm through the middle of the hole, the turns 4 mm above its top.)
                    hr.transform.SetParent(a.elbow, false);
                    float size = HeldLongRopeSize;
                    // (spun a quarter turn to the right round the forearm - 2026-11-23 22:37, user: "lets rotate thr long rope to thr tight once" (chose: spin it
                    //  round the forearm): about the forearm's line (the elbow's y), its top over to the outside - LongRopeRoll, mirrored by side; the Player
                    //  Movement page's LONG_ROPE_ROLL)
                    var roll = Quaternion.AngleAxis(LongRopeRoll * a.side, Vector3.up);
                    hr.transform.localRotation = roll * Quaternion.Euler(0f, 0f, 180f);
                    hr.transform.localScale = new Vector3(size * a.side, size, size);
                    hr.transform.localPosition = roll * new Vector3(0f, LongRopeOnForearm + LongRopeGripAt.x / 16f * size, 0f) - new Vector3(0f, 0f, LongRopeDrop);   // (its hole centred on the forearm's line - its model's x 0, z 0 on the arm - 2026-11-23 22:46, user: "lets slide it up some more and center it"; its top turns rested on the forearm's top till then)
                }
                else if (kind == ItemKind.WovenFabric)
                {
                    // folded on the turned-up palm, as a block or a rock (20:41, "folded on the palm" - hanging from the fist it passed through his
                    // fingers): its bottom on the palm, its up the palm's out, HeldFabricOnPalm across (a little more than the palm)
                    float hs = HeldFabricOnPalm;
                    hr.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);
                    hr.transform.localScale = Vector3.one * hs;
                    hr.transform.localPosition = new Vector3(a.side * (HeldBlockOut + hs / 2f), HeldBlockAlong, 0f);
                }
                else
                {
                    bool longOne = kind == ItemKind.LongRope, cloth = kind == ItemKind.WovenFabric;
                    float size = cloth ? HeldFabricSize : longOne ? HeldLongRopeSize : HeldRopeSize;   // (the string hanks at the rope coil's size too)
                    // the bundle's middle (y, z in sixteenths): the turns on its +z side - the string's three (z 3..5), the long string's five (z 5..7)
                    Vector2 grip = cloth ? FabricGripAt : longOne ? LongRopeGripAt : kind == ItemKind.String ? StringGripAt : kind == ItemKind.LongString ? LongStringGripAt : RopeGripAt;
                    // its x onto the wrist's z (along), its y onto the wrist's x (across the palm), its z onto the wrist's y (hanging down)
                    hr.transform.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.right);
                    hr.transform.localScale = new Vector3(size, size * a.side, size);
                    hr.transform.localPosition = new Vector3(TorchGripAt.x * a.side - grip.x / 16f * size * a.side, TorchGripAt.y - grip.y / 16f * size, 0f);
                }
                hr.AddComponent<MeshFilter>().sharedMesh = rmesh;
                var rr = hr.AddComponent<MeshRenderer>();
                rr.sharedMaterials = rmats;
                rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                rr.forceRenderingOff = !shown;
                a.heldParts.Add(rr);
                a.held = hr.transform;
                return;
            }
            if (kind == ItemKind.RopeFiber)
            {
                // rope fiber gripped in the fist (2026-10-26, user: "let's do a gripping rope fiber in hand animation", then "let's put
                // gripping rope fiber ... in the game" - the Player Movement page's Gripping rope fiber): its own bundle model, its length
                // along the hand's forward axis, held by the middle of its core (3 strands across, 2 high) where the torch grip closes -
                // HeldFiberLength long, so the core is the torch's 0.05 thick. Turned (its x onto the wrist's z), and mirrored for the other
                // hand by scaling its own z (Unity turns the triangles round itself)
                if (!DroppedItems.LookFor(ItemStack.Of(ItemKind.RopeFiber, 1), out Mesh fmesh, out Material[] fmats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var hf = new GameObject("Held Rope Fiber");
                hf.transform.SetParent(a.wrist, false);
                hf.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                hf.transform.localScale = new Vector3(HeldFiberLength, HeldFiberLength, HeldFiberLength * a.side);
                hf.transform.localPosition = new Vector3(TorchGripAt.x * a.side + HeldFiberCoreZ * HeldFiberLength * a.side, TorchGripAt.y - HeldFiberCoreY * HeldFiberLength, 0f);
                hf.AddComponent<MeshFilter>().sharedMesh = fmesh;
                var fr = hf.AddComponent<MeshRenderer>();
                fr.sharedMaterials = fmats;
                fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                fr.forceRenderingOff = !shown;
                a.heldParts.Add(fr);
                a.held = hf.transform;
                return;
            }
            if (IsHeldMeat(kind))
            {
                // a cut of meat gripped in the fist (2026-10-31 02:29, user: "ok let do holding meat and eating animatons" - chose "gripped in
                // the fist"; it lay flat on the palm till then): its slice (MeatModel, via DroppedItems.LookFor - its species, size and
                // doneness) held by its edge where the stick grip closes, standing up out of the fist along the hand's forward axis - its long
                // side along it, its flat faces across the fist - MeatGripIn of it in the hand, at MeatGripSize (the medium cut about 9.5 cm
                // long). Held up as a small stick is (HoldPose); eaten with Eat.
                // (02:49, "ok fix the grip on the meat": pinched now - its flat face against the palm and the straightened fingers, the thumb
                // across its other face (Hand: pinch), its long side out along the knuckles' line past the index finger (MeatGripIn of it in
                // the hand), its width down the fingers - the preview's MEAT_GRIP)
                if (!DroppedItems.LookFor(stack, out Mesh mmesh, out Material[] mmats) || mmesh == null || mmats == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var hm = new GameObject("Held Meat");
                hm.transform.SetParent(a.wrist, false);
                var mrot = Quaternion.LookRotation(Vector3.up, Vector3.right);   // (its x along the hand's forward axis, its y across the fist, its z up)
                float mlen = mmesh.bounds.size.x * MeatGripSize;
                hm.transform.localRotation = mrot;
                hm.transform.localScale = Vector3.one * MeatGripSize;
                float mth = mmesh.bounds.size.y * MeatGripSize;
                hm.transform.localPosition = new Vector3((MeatPalm + mth / 2f + 0.002f) * a.side, MeatDown, MeatEdge - Mathf.Min(mlen * MeatGripIn, MeatInHand) + mlen / 2f) - mrot * (mmesh.bounds.center * MeatGripSize);
                a.meatFix = MeatFixOf(stack);
                hm.transform.localPosition += new Vector3(a.meatFix.x * a.side, a.meatFix.y, a.meatFix.z);   // (slid clear of the palm, fingers and thumb - 22:16)
                hm.AddComponent<MeshFilter>().sharedMesh = mmesh;
                var mr = hm.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mmats;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                mr.forceRenderingOff = !shown;
                mr.SetPropertyBlock(mpb);   // (the sky it sees, as the body)
                a.heldParts.Add(mr);
                a.held = hm.transform;
                return;
            }
            if (b != null && (b.lying == LyingShape.Scrap || b.lying == LyingShape.ScrapPlate || b.lying == LyingShape.ScrapBlade) && DroppedItems.LookFor(stack, out Mesh scMesh, out Material[] scMats) && scMesh != null)
            {
                // scrap metal (2026-11-24 00:08 - see HeldScrapLumpScale): its own model (DroppedItems' look), by kind
                var sb = scMesh.bounds;
                if (b.lying == LyingShape.ScrapPlate && b.lyingSize >= 1)
                {
                    var hu = new GameObject("Carried Scrap Plate").transform;
                    hu.SetParent(chest, false);
                    // (its x forward, its y across, its z down: its top - the rusty face it lies with - turned out to his side, its underside in
                    // against his ribs - 2026-11-24 00:29, user: "the texter for it is broken"; it had been the plank's LookRotation(up, right),
                    // its underside out)
                    // (the medium plate - half a large since 01:00, 6 across x 8 rows - turned a quarter so its rows, its longer side, run forward and its
                    // straight cut edge is up under the armpit: its z forward, its x up - 2026-11-24 01:06, user: "Medium Iron Scrap Plate look wierd now":
                    // held as the large is it stood taller than long)
                    bool lenZ = b.lyingSize == 1;
                    var ur = lenZ ? Quaternion.LookRotation(Vector3.forward, Vector3.left) : Quaternion.LookRotation(Vector3.down, Vector3.left);
                    scMesh = ClosedUnderside(scMesh);   // (and closed underneath - 00:34, see ClosedUnderside)
                    var usc = new Vector3(HeldScrapPlateUnder, HeldScrapPlateUnder * a.side, HeldScrapPlateUnder);
                    float th = sb.size.y * HeldScrapPlateUnder, tall = (lenZ ? sb.size.x : sb.size.z) * HeldScrapPlateUnder, plen = (lenZ ? sb.size.z : sb.size.x) * HeldScrapPlateUnder;
                    hu.localRotation = ur;
                    hu.localScale = usc;
                    hu.localPosition = new Vector3((PlateUnderInner - th * 0.5f) * a.side, PlateUnderTop - tall * 0.5f, PlateUnderFront - (lenZ ? PlateUnderBackM : 0f) - plen * 0.5f) - ur * Vector3.Scale(sb.center, usc);
                    hu.gameObject.AddComponent<MeshFilter>().sharedMesh = scMesh;
                    var umr = hu.gameObject.AddComponent<MeshRenderer>();
                    umr.sharedMaterials = scMats;
                    umr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    umr.forceRenderingOff = !shown;
                    umr.SetPropertyBlock(mpb);
                    a.heldParts.Add(umr);
                    a.held = hu;
                    return;
                }
                var hs2 = new GameObject("Held Scrap").transform;
                hs2.SetParent(a.wrist, false);
                if (b.lying == LyingShape.Scrap)
                {
                    // a lump gripped in the fist, at the torch grip: its longer flat side along the wrist's forward axis, its thin side (its y)
                    // across the palm (the wrist's x) for the fingers to close on; slid up so its far end shows a little past the top of the fist
                    bool xLong = sb.size.x >= sb.size.z;
                    var lr = xLong ? Quaternion.LookRotation(Vector3.up, Vector3.right) : Quaternion.LookRotation(Vector3.forward, Vector3.right);
                    float len = (xLong ? sb.size.x : sb.size.z) * HeldScrapLumpScale;
                    hs2.localRotation = lr;
                    hs2.localScale = Vector3.one * HeldScrapLumpScale;
                    hs2.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, HeldScrapLumpShow - len * 0.5f) - lr * (sb.center * HeldScrapLumpScale);
                }
                else if (b.lying == LyingShape.ScrapPlate)
                {
                    // the small plate flat on the turned-up palm, as the plank square (2026-11-24 00:41; it was pinched by an edge at his side): its
                    // length across the fingers (the wrist's -y), its top up off the palm (the wrist's x times the side), its width along the wrist's
                    // z; its underside SquareOnPalm out from the palm, its middle at HeldBlockAlong, centred across
                    var scPr = Quaternion.LookRotation(Vector3.forward, Vector3.right * a.side);   // (y -> x * side, z -> z, x -> -y * side)
                    hs2.localRotation = scPr;
                    hs2.localScale = Vector3.one * HeldScrapPlateScale;
                    hs2.localPosition = new Vector3(a.side * SquareOnPalm, HeldBlockAlong, 0f) - scPr * (new Vector3(sb.center.x, sb.min.y, sb.center.z) * HeldScrapPlateScale);
                }
                else
                {
                    // a blade held as a stick (2026-11-24 01:16, user: "ok lets do stick holding animations for the iron blade scrap set"; it was held as
                    // the flint knife): at the torch grip, as the rods are (its 0.05 back the large stick's thickness) - its length up out of the fist
                    // along the wrist's forward axis (its x on the wrist's z), its thin side across the palm (its y on the wrist's x), its width down the
                    // fingers (its z on the wrist's y) - gripped HeldScrapBladeGrip from its back end, centred on what's in the fist there (the large's
                    // tang, the others' back rows: BladeGripPoint); closed underneath (ClosedUnderside), as its underside shows held up. The Player
                    // Movement page's setBladeStick
                    scMesh = ClosedUnderside(scMesh);
                    var bladeRot = Quaternion.LookRotation(Vector3.up, Vector3.right * a.side);   // (its underside to the palm's side of either hand)
                    hs2.localRotation = bladeRot;
                    // (flipped - 2026-11-24 01:33, user: "lets flip them so it sharp side pointong out": mirrored across its width (its z scaled -1), so
                    // its sharp edge is toward the fingertips and its thick back up under the thumb; its point still forward, its underside on the palm)
                    var bladeSc = new Vector3(HeldScrapBladeScale * a.side, HeldScrapBladeScale, -HeldScrapBladeScale);   // (x times the side: the left hand's turn reverses its length, put back - its point forward in either hand)
                    hs2.localScale = bladeSc;
                    // (01:21: centred - its middle at the middle of the fist, as the sticks', not gripped by its back end; its underside flat on the
                    // palm, HeldBladePalm out from the wrist's middle; its width centred HeldBladeAcross down the hand (the large's HeldBladeAcrossLarge) -
                    // the straightened fingers along it, curled round under its edge (Hand))
                    // (and the small blade the same way since 01:43, user: "lets fix the grip on the small one now": its back end - both its rows, 0.05 by
                    // 0.05, a large stick's thickness - in the torch grip, the fist round its first four sixteenths' middle; it lay flat in the hand 01:21-01:43)
                    hs2.localPosition = b.lyingSize != 1
                        // (the large blade gripped by its tang - 2026-11-24 01:38, user: "lets fix the large blade scrape grip and slide it forward some": its
                        // handle, the narrow two-thick row its first five sixteenths, in the torch grip as a large stick is, the fist round the tang's middle -
                        // the blade forward of the fist, clear of the fingers; it lay flat across the open hand 01:21-01:38)
                        ? new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f) - bladeRot * Vector3.Scale(TangGripPoint(scMesh, b.lyingSize >= 2 ? 2.5f : 2f, b.lyingSize >= 2 ? 4.9f : 3.9f), bladeSc)
                        : new Vector3(HeldBladePalm * a.side, HeldBladeAcross, 0f) - bladeRot * Vector3.Scale(BladeGripPoint(scMesh), bladeSc);
                }
                hs2.gameObject.AddComponent<MeshFilter>().sharedMesh = scMesh;
                var smr2 = hs2.gameObject.AddComponent<MeshRenderer>();
                smr2.sharedMaterials = scMats;
                smr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                smr2.forceRenderingOff = !shown;
                smr2.SetPropertyBlock(mpb);
                a.heldParts.Add(smr2);
                a.held = hs2;
                return;
            }
            if (b != null && b.lying == LyingShape.Cone && DroppedItems.LookFor(stack, out Mesh coneMesh, out Material[] coneMats) && coneMesh != null)
            {
                // a pine cone gripped in the fist, bigger (2026-11-23 22:59, user: "lets make the pine cones bigger and griped in the hand"; was on the
                // palm as a rock, 0.05 long): held as the bone is - its length (the model's x) along the wrist's forward axis, at the torch grip - at
                // HeldConeScale (the pine cone 0.12 long, 0.065 thick), gripped nearer its foot: its middle HeldConeOut up out of the fist. The Player
                // Movement page's HELD_CONE / HELD_CONE_OUT
                // (turned end for end - 2026-11-23 23:02, user: "lets flip em upside down": half a turn about the wrist's x, its middle kept where it was)
                var crot = Quaternion.AngleAxis(180f, Vector3.right) * Quaternion.FromToRotation(Vector3.right, Vector3.forward);
                var hc = new GameObject("Held Cone");
                hc.transform.SetParent(a.wrist, false);
                hc.transform.localRotation = crot;
                hc.transform.localScale = Vector3.one * HeldConeScale;
                hc.transform.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, HeldConeOut) - crot * (coneMesh.bounds.center * HeldConeScale);
                hc.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                var cmr2 = hc.AddComponent<MeshRenderer>();
                cmr2.sharedMaterials = coneMats;
                cmr2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                cmr2.forceRenderingOff = !shown;
                cmr2.SetPropertyBlock(mpb);
                a.heldParts.Add(cmr2);
                a.held = hc.transform;
                return;
            }
            if (kind == ItemKind.Block && stack.block != null && stack.block.door && DroppedItems.LookFor(stack, out Mesh _, out Material[] drMats) && drMats != null)
            {
                // (2026-11-28 20:26, user: "The held door looks dump rotate it to its side and have it be a scailed down version of it": the whole door now - both
                //  halves, its front's whole texture (WholeDoorMesh), not the dropped look's one squeezed block - small, and laid on its side under the arm: its
                //  height running forward, its width up, its thickness out against his side - its 2 blocks along the pane's 0.66 (a third of a block a block);
                //  its inner face, top and front edge where the pane's are. The plank's arm, held still (HoldPose: HeldDoor))
                var dm = WholeDoorMesh(); var drb = dm.bounds;
                float drs = HeldRotPlateSide / 28f * 32f / Mathf.Max(0.0001f, drb.size.y);
                var drr = Quaternion.LookRotation(Vector3.right, Vector3.forward);   // (its z out to the +x side, its y forward, its x up)
                var drsc = new Vector3(drs, drs, -drs * a.side);   // (out to his own side: mirrored for the other arm)
                float drOut = drb.size.z * drs, drTall = drb.size.x * drs, drLen = drb.size.y * drs;
                var hdr = new GameObject("Carried Door").transform;
                hdr.SetParent(chest, false);
                hdr.localRotation = drr;
                hdr.localScale = drsc;
                hdr.localPosition = new Vector3((PlateUnderInner - drOut * 0.5f) * a.side, PlateUnderTop - drTall * 0.5f, PlateUnderFront - drLen * 0.5f) - drr * Vector3.Scale(drb.center, drsc);
                hdr.gameObject.AddComponent<MeshFilter>().sharedMesh = dm;
                var drmr = hdr.gameObject.AddComponent<MeshRenderer>();
                drmr.sharedMaterials = new[] { drMats[0] };
                drmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                drmr.forceRenderingOff = !shown;
                drmr.SetPropertyBlock(mpb);
                a.heldParts.Add(drmr);
                a.held = hdr;
                return;
            }
            if (kind == ItemKind.Block && stack.block != null && stack.block.pane && DroppedItems.LookFor(stack, out Mesh gpMesh, out Material[] gpMats) && gpMesh != null)
            {
                // a Glass Pane under the arm (2026-11-24 05:31, user: "Lets also make the glass plane held under the arm as well"; it lay flat on the palm since 03:38):
                // carried as the rot iron plates are - its face along his side, its edge forward and up, its thin side against the ribs - at their scale (its 32 x 32
                // at a 32nd, as theirs: HeldRotPlateSide / 28 a voxel, so 0.66 square, about 4 cm thick), its inner face, top and front edge where theirs are; the
                // plank's arm (HoldPose: HeldPane). The Player Movement page's PaneUnderArm
                var gpb = gpMesh.bounds;
                float gps = HeldRotPlateSide / 28f * 32f / Mathf.Max(0.0001f, Mathf.Max(gpb.size.x, gpb.size.y));
                var gpr = Quaternion.LookRotation(Vector3.left, Vector3.up);   // (its x forward, its y up, its thin z out to his side)
                var gpsc = new Vector3(gps, gps, gps * a.side);
                float gpOut = gpb.size.z * gps, gpTall = gpb.size.y * gps, gpLen = gpb.size.x * gps;
                var hgp = new GameObject("Carried Glass Pane").transform;
                hgp.SetParent(chest, false);
                hgp.localRotation = gpr;
                hgp.localScale = gpsc;
                hgp.localPosition = new Vector3((PlateUnderInner - gpOut * 0.5f) * a.side, PlateUnderTop - gpTall * 0.5f, PlateUnderFront - gpLen * 0.5f) - gpr * Vector3.Scale(gpb.center, gpsc);
                hgp.gameObject.AddComponent<MeshFilter>().sharedMesh = gpMesh;
                var gpmr = hgp.gameObject.AddComponent<MeshRenderer>();
                gpmr.sharedMaterials = gpMats;
                gpmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                gpmr.forceRenderingOff = !shown;
                gpmr.SetPropertyBlock(mpb);
                a.heldParts.Add(gpmr);
                a.held = hgp;
                return;
            }
            if (kind == ItemKind.Block || kind == ItemKind.RopeFiber || kind == ItemKind.Campfire || BeastItems.IsMeatCut(kind) || kind == ItemKind.Fat || kind == ItemKind.Egg || kind == ItemKind.SpoiledMeat || (BoneBitsModel.Is(kind) || TreeSeeds.Is(kind) || SilkModel.Is(kind) || CharcoalAshModel.Is(kind) || (CrucibleModel.Is(kind) || IngotMoldModel.Is(kind) || PalmedNew(kind)) || SpiderChitinModel.Is(kind) || SpiderHeadModel.Is(kind)))   // (a campfire carried on the palm as a block is - 2026-10-28; a crude cut of meat too, 2026-10-29)
            {
                // a block: a little cube of its own faces (as it looks dropped), resting on the turned-up palm. Rope fiber
                // (2026-10-26): its bundle model, laid flat on the palm like a rock, a little bigger than a block's cube
                if (full && BoxStore.IsBox(b))
                {
                    // a crude box with things in it: carried in both arms, on the chest (CarriedBoxAt) - not on the palm
                    if (!DroppedItems.LookFor(stack, out Mesh xmesh, out Material[] xmats) || xmesh == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                    var hx = new GameObject("Carried Box");
                    hx.transform.SetParent(chest, false);
                    hx.transform.localRotation = Quaternion.identity;
                    hx.transform.localScale = Vector3.one * CarriedBoxSize;
                    carryMid = xmesh.bounds.center;
                    carryHalf = xmesh.bounds.extents.x * CarriedBoxSize;   // (half its width, chest space: where the palms go on its sides)
                    hx.transform.localPosition = CarriedBoxAt - carryMid * CarriedBoxSize;   // (its middle there)
                    hx.AddComponent<MeshFilter>().sharedMesh = xmesh;
                    var xr = hx.AddComponent<MeshRenderer>();
                    xr.sharedMaterials = xmats;
                    xr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    xr.forceRenderingOff = !shown;
                    xr.SetPropertyBlock(mpb);
                    a.heldParts.Add(xr);
                    a.held = hx.transform;
                    return;
                }
                if (CrucibleModel.Is(kind) || (kind == ItemKind.Block && (LargeRock(b) || MediumRock(b))))
                {
                    // the crucible tucked in the arm (19:55 - see CrucibleArm): on the chest, upright, on the forearm in the crook of the elbow
                    if (!DroppedItems.LookFor(stack, out Mesh cMesh, out Material[] cMats) || cMesh == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                    if (!CrucibleModel.Is(kind)) cMesh = ClosedUnderside(cMesh);   // (a large rock's underside shows, stood up - 20:43)
                    var cb = cMesh.bounds;
                    bool rockC = !CrucibleModel.Is(kind);
                    // (a large rock stood up on its end - 20:39, see RockUpW)
                    // (stood up and turned to face out - 20:43: its turned bounds, from its corners)
                    var rq0 = Quaternion.Euler(0f, -90f * a.side, 0f) * Quaternion.Euler(90f, 0f, 0f);
                    // (2026-11-29 18:51, user: "For large and medium rocks id like the face currently pointing forward to be the one pointing up ward": tipped a
                    //  quarter more, back about his side-to-side, so the face that looked forward looks up - sized as before (its fit from the old turn), set by
                    //  its new bounds)
                    var rq = Quaternion.Euler(-90f, 0f, 0f) * rq0;
                    Vector3 rmin = Vector3.one * float.MaxValue, rmax = -Vector3.one * float.MaxValue, r0min = rmin, r0max = rmax;
                    for (int ci = 0; ci < 8; ci++) { var cc = new Vector3((ci & 1) == 0 ? cb.min.x : cb.max.x, (ci & 2) == 0 ? cb.min.y : cb.max.y, (ci & 4) == 0 ? cb.min.z : cb.max.z); var cp = rq * cc; rmin = Vector3.Min(rmin, cp); rmax = Vector3.Max(rmax, cp); var c0 = rq0 * cc; r0min = Vector3.Min(r0min, c0); r0max = Vector3.Max(r0max, c0); }
                    var rkSz = r0max - r0min;
                    bool medRock = rockC && MediumRock(b);
                    float cs = medRock ? MedRockScale : rockC ? Mathf.Min(RockUpW / Mathf.Max(0.0001f, rkSz.x), Mathf.Min(RockUpD / Mathf.Max(0.0001f, rkSz.z), RockUpH / Mathf.Max(0.0001f, rkSz.y))) : CrucibleHeldW / Mathf.Max(0.0001f, cb.size.x);   // (the crucible made 10 voxels across, as the page's: 2026-11-26, user: "the in game crucibale animations are messed up" - it was HeldRotPlateSide / 28 x 32, which takes its model as 10 32nds across, but it's 8 (its body, x 1 - 8), so it stood a fifth smaller than the arm (CrucibleArm) was fitted round on the page, off the forearm and short of the hand)
                    var hc = new GameObject(medRock ? "Carried Medium Rock" : rockC ? "Carried Rock" : "Carried Crucible").transform;   // (named: its own arm - HoldPose)
                    hc.SetParent(chest, false);
                    hc.localRotation = Quaternion.identity;
                    hc.localScale = Vector3.one * cs;
                    hc.localPosition = new Vector3(CrucibleArmX * a.side - cb.center.x * cs, CrucibleArmBase - cb.min.y * cs, CrucibleArmZ - cb.center.z * cs);
                    if (rockC)
                    {
                        // stood up (a quarter about x: its length up) and turned to face out to his side (a quarter about the up)
                        hc.localRotation = rq;
                        hc.localPosition = new Vector3(CrucibleArmX * a.side - (rmin.x + rmax.x) * 0.5f * cs, (medRock ? MedRockBase : RockUpBase) - rmin.y * cs, 0f);
                        float rx0 = CrucibleArmX * a.side - (rmax.x - rmin.x) * 0.5f * cs, rx1 = CrucibleArmX * a.side + (rmax.x - rmin.x) * 0.5f * cs, ry0 = medRock ? MedRockBase : RockUpBase;
                        a.rockBack = ChestFrontAt(rx0, rx1, ry0, ry0 + (rmax.y - rmin.y) * cs) - 0.002f;   // (pressed to his chest, whatever's on it - 19:25)
                        var lp = hc.localPosition; lp.z = a.rockBack - rmin.z * cs; hc.localPosition = lp;   // (2026-11-29 19:05, user: "Lets make shure there press up to the chest": set by its back against the chest (RockUpBack), not its front at the hand - the medium sat 5 cm off)   // (the medium too since 20:55)
                    }
                    hc.gameObject.AddComponent<MeshFilter>().sharedMesh = cMesh;
                    var cr = hc.gameObject.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = cMats;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    cr.forceRenderingOff = !shown;
                    cr.SetPropertyBlock(mpb);
                    a.heldParts.Add(cr);
                    a.held = hc;
                    return;
                }
                if (kind == ItemKind.Block && !full && OnShoulder(b))
                {
                    // a block up on the shoulder (16:20 - see ShoulderBlockArm): on the chest, upright, its inner side, underside and middle where the test cube's are
                    if (!DroppedItems.LookFor(stack, out Mesh sbMesh, out Material[] sbMats) || sbMesh == null) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                    var sbb = sbMesh.bounds;
                    float sbs = ShoulderBlockSize;   // (a block's ShoulderBlockSize across - so a table, a furnace, an anvil (14/16 of a block) or a half are their own size against a whole block, as in the world, and grow evenly to it as they're tossed; 17:45 - their biggest side was made ShoulderBlockSize, so a table rode, and flew, a seventh too big)
                    var hsb = new GameObject("Shoulder Block").transform;   // (named: its own arm - HoldPose)
                    hsb.SetParent(chest, false);
                    hsb.localRotation = Quaternion.identity;
                    hsb.localScale = Vector3.one * sbs;
                    hsb.localPosition = new Vector3((ShoulderBlockInner - sbb.size.x * sbs * 0.5f) * a.side, ShoulderBlockBottom + sbb.size.y * sbs * 0.5f, ShoulderBlockZ) - sbb.center * sbs;
                    hsb.gameObject.AddComponent<MeshFilter>().sharedMesh = sbMesh;
                    var sbr = hsb.gameObject.AddComponent<MeshRenderer>();
                    sbr.sharedMaterials = sbMats;
                    sbr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    sbr.forceRenderingOff = !shown;
                    sbr.SetPropertyBlock(mpb);
                    a.heldParts.Add(sbr);
                    a.held = hsb;
                    return;
                }
                bool fiber = kind == ItemKind.RopeFiber;
                if (!DroppedItems.LookFor(fiber ? ItemStack.Of(ItemKind.RopeFiber, 1) : stack, out Mesh mesh, out Material[] mats)) { a.heldKind = ItemKind.Empty; a.heldBlock = null; return; }
                var hb = new GameObject(fiber ? "Held Rope Fiber" : "Held Block");
                hb.transform.SetParent(a.wrist, false);
                bool meatCut = BeastItems.IsMeatCut(kind);
                float hs = fiber ? HeldBlockSize * HeldFiberScale : meatCut ? HeldMeatSize * MeatModel.SizeOf(stack.uses & 3, BeastItems.Cut(stack)) : kind == ItemKind.Fat || kind == ItemKind.Egg || kind == ItemKind.SpoiledMeat || (BoneBitsModel.Is(kind) || TreeSeeds.Is(kind) || SilkModel.Is(kind) || CharcoalAshModel.Is(kind) || (CrucibleModel.Is(kind) || IngotMoldModel.Is(kind) || PalmedNew(kind)) || SpiderChitinModel.Is(kind) || SpiderHeadModel.Is(kind)) ? (Sewing.Is(kind) || CrudeCloth.Is(kind) ? HeldBlockSize * HeldNeedleKitScale : HeldMeatSize) : HeldBlockSize;   // (fat on the palm as a cut of meat is - 21:35)
                // (the Small Rot Iron Plate at the other rot iron plates' scale - 2026-11-24 03:22, user: "lets make the Small Rot Iron Plate match the size scale of
                // the othe ones": its 7 voxels at HeldRotPlateSide / 28 each, so 0.145 square and about 2 cm thick; it was at HeldMeatSize, about 2.3 cm across)
                if (kind == ItemKind.RotIronPlateSmall) hs = HeldRotPlateSide * 0.25f / Mathf.Max(0.0001f, mesh.bounds.size.x);
                // (the Rot Iron Ingot flat on the palm, bigger - 2026-11-24 03:24, user: "ok lets make the ingot hold" - chose "flat on the palm, bigger": at the rot
                // iron plates' scale, HeldRotPlateSide / 28 a voxel (its 6 x 3 x 12 at a 32nd as theirs), so 0.124 wide, 0.062 high, 0.249 long - lying as the
                // plank square does (the PalmedNew turn below: its top up off the palm, its length across the hand along the wrist's z, its width down the
                // fingers), its foot SquareOnPalm off the palm, clear of the curled fingertips; it was at HeldMeatSize, about 3 cm long. The page's setPalm)
                // (and the Rot Iron Third and Rot Iron Nugget at the same scale - 03:30, user: "ok now make the Rot Iron Third and Rot Iron Nugget match its scale":
                // all three at a 32nd a voxel, so HeldRotPlateSide / 28 x 32 - the third 0.124 x 0.062 x 0.083, the nugget 0.041 x 0.062 x 0.083)
                // (and the Rot Iron Ball at the held sticks' scale - 03:32, user: "Rot Iron Ball match the sticks scale to": its 4 across as the held rods' 4, so
                // CrudeStickThick across - a 0.05 cube)
                // (and the bricks, fired and unfired - 2026-11-24 21:50, user: "lets make the brick use the ingot hold animation": their 6 x 4 x 12 at the ingot's scale,
                //  0.124 x 0.083 x 0.249, lying as the ingot, its foot SquareOnPalm off the palm - they sat as everything else at HeldOtherSize, 0.1 long; now in PalmedNew)
                bool ingot = WroughtIronIngot.Is(kind) || kind == ItemKind.RotIronThird || kind == ItemKind.RotIronNugget || kind == ItemKind.RotIronBall || BrickModel.Is(kind);
                if (ingot) hs = kind == ItemKind.RotIronBall ? CrudeStickThick / Mathf.Max(0.0001f, mesh.bounds.size.x) : HeldRotPlateSide / 28f * 32f;
                // (a small rock bigger on the palm - 2026-11-24 20:50, user: "make the small rock bigger in the players hand": at the large and medium rocks' scale in
                //  the arm, RockHeldScale, so about 0.1 across and 0.066 high - HeldBlockSize till then, under 4 cm; its bottom still on the palm, as hs moves it out)
                if (stack.block != null && stack.block.lying == LyingShape.Rocks && stack.block.lyingSize == 0) hs = RockHeldScale;
                hb.transform.localPosition = new Vector3(a.side * (HeldBlockOut + hs / 2f), HeldBlockAlong, 0f);
                hb.transform.localScale = Vector3.one * hs;
                if (PalmedNew(kind)) hb.transform.localPosition -= new Vector3(a.side * (mesh.bounds.min.y + 0.5f) * hs, 0f, 0f);
                if (ingot) hb.transform.localPosition += new Vector3(a.side * (SquareOnPalm - HeldBlockOut), 0f, 0f);
                // (a seed down onto the palm - 2026-11-23 23:04, user: "lets slide the seeds down some so they sit on the hand": a block's place is up on
                //  the curled fingers' tips; under a seed the palm's face is 1.25 cm lower - found by rays on the Player Movement page, its HELD_SEED_DOWN)
                if (TreeSeeds.Is(kind)) hb.transform.localPosition -= new Vector3(a.side * HeldSeedDown, -HeldSeedBack, mesh.bounds.center.z * hs);   // (and centred in the palm - 2026-11-23 23:37, user: "lets center the seeds in the palm": HeldSeedBack toward the wrist to the palm's middle, its model's own middle across on the palm's)   // (the new items' models stand on y 0, not -0.5: their foot down on the palm - 2026-11-17)
                if (fiber) hb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);   // (its bottom on the palm)
                // rocks and flint: their model rests on its own bottom (y = -0.5), so it's turned to lie flat on the palm - its
                // up the palm's out (the wrist's x, by side), its bottom just on the palm, where a cube's bottom face sits
                // (2026-10-26, user: "make sure when the rocks and flints are held they sit flat in the hand" - they were on their side)
                if (stack.block != null && stack.block.lying != LyingShape.None)
                {
                    var flat = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);
                    if (stack.block.lying == LyingShape.Flint)
                    {
                        // a flint: turned end for end on the palm (its point the other way) and slid back toward the wrist
                        // (2026-10-26, user: "flip the flints around and slide the back some")
                        flat = Quaternion.AngleAxis(180f, Vector3.right * a.side) * flat;
                        // (the large one less far back - slid forward toward the fingers again, 2026-10-26, user: "slide the large flint forward some")
                        // (the medium one a little forward too - 2026-10-26, user: "slide the medium flint forward some")
                        int fs = stack.block.lyingSize;
                        // bigger in the hand (2026-10-26, user: "make the flints bigger as well"): scaled up about its middle,
                        // then lifted by half what it grew so its bottom still rests on the palm
                        hb.transform.localScale = Vector3.one * (HeldBlockSize * HeldFlintScale);
                        hb.transform.localPosition += new Vector3(a.side * HeldBlockSize * (HeldFlintScale - 1f) * 0.5f, 0f, 0f);
                        hb.transform.localPosition += new Vector3(0f, fs >= 2 ? HeldFlintBack - HeldLargeFlintForward : fs == 1 ? HeldFlintBack - HeldMediumFlintForward : HeldFlintBack, 0f);
                    }
                    // small and medium rocks slid back toward the wrist (2026-10-26, user: "slide the small and medium rock back some")
                    if (stack.block.lying == LyingShape.Rocks && stack.block.lyingSize <= 1) hb.transform.localPosition += new Vector3(0f, HeldRockBack, 0f);
                    hb.transform.localRotation = flat;
                }
                // a half block or a stair: its look stands on its own bottom (y = -0.5) too, so it's turned the same way - its bottom on
                // the palm, its top up off it - rather than held up on its side (2026-10-26 22:12, user: "let's make sure stairs and half
                // blocks sit flat in the hand")
                // and every whole block too (2026-10-29 02:24, user: "blocks sit on there side in the held in palm animation when they should be
                // up right" - a whole cube was left unturned, its top along the wrist; a log's rings, grass's top, a table's worktop showed side-on):
                // its top up off the palm, as it stands in the world
                // a Glass Pane lying flat on the palm (2026-11-24 03:35, user: "lets have the glace plain sit flat in the hand"; it stood up on its edge): its thin
                // side (its z) turned up off the palm (the wrist's x, by side), its face along the hand; its underside just on the palm, where a cube's bottom
                // face sits (it's a sixteenth thick, centred on its block) - the Player Movement page's setPalm
                else if (stack.block != null && stack.block.pane)
                {
                    hb.transform.localRotation = Quaternion.FromToRotation(Vector3.forward, Vector3.right * a.side);
                    hb.transform.localPosition = new Vector3(a.side * (SquareOnPalm + hs / 32f), HeldBlockAlong, 0f);   // (its underside SquareOnPalm off the palm, as the square's, clear of the curled fingertips)
                }
                else if (stack.block != null && !stack.block.liquid && !stack.block.cross)
                    hb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);
                // a crude cut of meat (2026-10-29): its underside on the palm, as a block's
                else if (meatCut || kind == ItemKind.Fat || kind == ItemKind.Egg || kind == ItemKind.SpoiledMeat || (BoneBitsModel.Is(kind) || TreeSeeds.Is(kind) || SilkModel.Is(kind) || CharcoalAshModel.Is(kind) || (CrucibleModel.Is(kind) || IngotMoldModel.Is(kind) || PalmedNew(kind)) || SpiderChitinModel.Is(kind) || SpiderHeadModel.Is(kind))) hb.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);   // (fat too, 21:35)
                hb.AddComponent<MeshFilter>().sharedMesh = mesh;
                var br = hb.AddComponent<MeshRenderer>();
                br.sharedMaterials = mats;
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                br.forceRenderingOff = !shown;
                br.SetPropertyBlock(mpb);   // (the sky it sees, as the body)
                a.heldParts.Add(br);
                a.held = hb.transform;
                return;
            }
            if (PalmedOther(kind))
            {
                // anything else (2026-11-22): its dropped look on the turned-up palm, as a block - biggest side HeldOtherSize, the middle of its foot
                // where a block's bottom sits (HeldBlockOut out from the palm, HeldBlockAlong toward the fingers), its up the palm's out
                if (!DroppedItems.LookFor(stack.IsEmpty ? ItemStack.Of(kind, 1) : stack, out Mesh om, out Material[] omats) || om == null) { a.heldKind = ItemKind.Empty; return; }
                var ob = om.bounds; float ohs = HeldOtherSize / Mathf.Max(0.0001f, Mathf.Max(ob.size.x, Mathf.Max(ob.size.y, ob.size.z)));
                var orot = Quaternion.FromToRotation(Vector3.up, Vector3.right * a.side);
                var ho = new GameObject("Held Item");
                ho.transform.SetParent(a.wrist, false);
                ho.transform.localRotation = orot;
                ho.transform.localScale = Vector3.one * ohs;
                ho.transform.localPosition = new Vector3(a.side * HeldBlockOut, HeldBlockAlong, 0f) - orot * (new Vector3(ob.center.x, ob.min.y, ob.center.z) * ohs);
                ho.AddComponent<MeshFilter>().sharedMesh = om;
                var omr = ho.AddComponent<MeshRenderer>();
                omr.sharedMaterials = omats;
                omr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                omr.forceRenderingOff = !shown;
                omr.SetPropertyBlock(mpb);   // (the sky it sees, as the body)
                a.heldParts.Add(omr);
                a.held = ho.transform;
                return;
            }
            var holder = new GameObject("Held Torch").transform;
            holder.SetParent(a.wrist, false);
            // the torch's length runs along the wrist's z (the knuckles' line): upright with the forearm held out
            holder.localRotation = Quaternion.Euler(90f, 0f, 0f);
            holder.localScale = Vector3.one * (TorchSize / Scale);   // (the body is drawn at Scale; the torch at TorchSize of a placed one)
            // (a burnt down one slid BurntTorchSlide up out of the fist - 2026-11-23 22:11, user: "lets slide up the burnt our torch some": only
            //  its stub showed above the fingers; the Player Movement page's BURNT_SLIDE)
            holder.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, -TorchGripUp + (kind == ItemKind.BurntTorch ? BurntTorchSlide : 0f));
            TorchModel.Build(holder, lastSky, kind == ItemKind.Torch, kind == ItemKind.UnlitTorch, Durability.HandleLook(stack), kind == ItemKind.BurntTorch);   // (its stick - 2026-10-30 03:28)
            foreach (var r in holder.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // (the held light is just behind it)
                r.forceRenderingOff = !shown;
                a.heldParts.Add(r);
            }
            a.held = holder;
        }

        // What's drawn, and what casts shadows. The body casts shadows - from the sun, from torches on
        // the walls, from the torch in your hand (its light is at the flame, out in front) - except
        // while that carried light is inside it (pulled back against a wall, or below the eyes), when it
        // would black everything out. In first person the head and neck aren't drawn (the camera is
        // inside them) but still cast their shadow, so it isn't a headless one on the ground. Hidden
        // parts are kept rendering-off rather than disabled: their bounds are needed for floor fitting.
        void ApplyVisibility()
        {
            var on = UnityEngine.Rendering.ShadowCastingMode.On;
            var off = UnityEngine.Rendering.ShadowCastingMode.Off;
            var only = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            foreach (var r in all)
            {
                if (r == null) continue;
                bool headPart = r == headBox || r == neckBox || r == lidBoxes[0] || r == lidBoxes[1];
                if (!shown) { r.forceRenderingOff = true; continue; }
                if (headPart && !headShown) { r.forceRenderingOff = !bodyShadows; r.shadowCastingMode = only; continue; }
                r.forceRenderingOff = false;
                r.shadowCastingMode = bodyShadows ? on : off;
            }
            foreach (var r in R.heldParts) if (r != null) r.forceRenderingOff = !shown;
            foreach (var r in hiddenChestParts) if (r != null) r.forceRenderingOff = !shown;   // (the hidden chest: only while the body is drawn)
            foreach (var r in L.heldParts) if (r != null) r.forceRenderingOff = !shown;
            if (packPart != null) { packPart.forceRenderingOff = !shown || !packWorn; packPart.shadowCastingMode = bodyShadows ? on : off; }   // (the backpack: only while one's worn)
            if (beltPart != null) { beltPart.forceRenderingOff = !shown || !beltWorn; beltPart.shadowCastingMode = bodyShadows ? on : off; }   // (the rope belt, the same)
            for (int i = 0; i < clothParts.Length; i++)   // (the crude fiber cloth, while worn; the hood not in first person, as the head)
                foreach (var r in clothParts[i]) { if (r == null) continue; r.forceRenderingOff = !shown || !clothWorn[i] || (i == 0 && !headShown) || (i == 0 && plateWorn[1] && r.name.StartsWith("Hood Mantle")); r.shadowCastingMode = bodyShadows ? on : off; }   // (the hood's mantle under a chestplate - 2026-11-14 01:12)
            for (int i = 0; i < plateParts.Length; i++)   // (the crude wooden plate armour, while worn; the helmet not in first person, as the head - 2026-11-14 01:12)
                foreach (var r in plateParts[i]) { if (r == null) continue; r.forceRenderingOff = !shown || !plateWorn[i] || (i == 0 && !headShown); r.shadowCastingMode = bodyShadows ? on : off; }
            // a ring is only there while one is worn on that finger
            for (int i = 0; i < ringParts.Length; i++)
                if (ringParts[i] != null && !ringWorn[i]) { ringParts[i].forceRenderingOff = true; ringParts[i].shadowCastingMode = off; }
        }

        // Rings are armour (2026-10-22): worn in the inventory's ten ring places, one per finger and
        // thumb, in Inventory.Gear's order - left little, ring, middle, forefinger, thumb, then right
        // thumb, forefinger, middle, ring, little. Each finger's band is built with the hand but drawn
        // only while that place holds a ring.
        readonly Renderer[] ringParts = new Renderer[Inventory.Rings];
        readonly bool[] ringWorn = new bool[Inventory.Rings];
        // The backpack worn (2026-10-26 22:58, user: "let's put the new backpack on him" - the Player Movement page's Armour card, On his back):
        // the Backpack's own model (BackpackModel, via DroppedItems' look - its bag x -5..5, y -7.5..6.5, its frame at z 3..4.5 behind it) on
        // the chest, not turned: its frame (+z) toward him, against his back, its front with the strap out behind him; PackWornSize (about
        // 0.36 wide, 0.45 tall, 0.23 deep), the frame's top at PackWornTop (the shoulders' top), its foot down past the waist. Raised and held
        // off his back so the waist and hips, which bend and twist under the chest, keep out of it (the page's check: standing, walking,
        // crouching, crawling, climbing and hanging clear; prone, a punch or a blade swing brush 1 - 1.5 cm of its frame's foot). Made the
        // first time one's worn; drawn only while one is.
        const float PackWornSize = 0.48f, PackWornTop = 0.29f, PackWornGap = 0f;   // (flush against his back since 23:14 - user: "slide the backpack to the body so there's no space between them"; was 2 cm off. Bent poses - prone, a punch, a blade swing - now push 1 - 3 cm of the frame's foot into the hips)
        Renderer packPart;
        bool packWorn;
        // (against whatever's backmost on his back, not inside it - the tunic's back, the hood's mantle (hidden under a chest plate), a chest plate's
        //  back planks: the light's and medium's a pixel past the cloth's back, the heavy's cross plank three - 2026-11-14 19:32, user: "The back pack
        //  texture does not match and sticks out"; it sat on the bare chest's back, the tunic a pixel into its frame and the planks through it)
        void PlacePack()
        {
            if (packPart == null) return;
            bool tunic = clothWorn[1], plate = plateWorn[1];
            float F = tunic ? 0.1425f : 0.125f, d = F;
            if (clothWorn[0] && !plate) d = Mathf.Max(d, 0.1575f);
            if (plate) d = Mathf.Max(d, F + (CrudePlate.WeightOf(plateBuilt[1]) == CrudePlate.Weight.Heavy ? 0.045f : 0.015f));
            float k = PackWornSize / 16f;
            var p = new Vector3(0f, PackWornTop - 7f * k, -d - PackWornGap - 4.5f * k);
            if (packPart.transform.localPosition != p) packPart.transform.localPosition = p;
        }
        bool PollPack()
        {
            var inv = Inventory.Instance;
            var g = inv != null ? inv.Worn(Inventory.Gear.Backpack) : default;
            bool w = !g.IsEmpty && g.kind == ItemKind.Backpack;
            if (w && packPart == null && chest != null && DroppedItems.LookFor(ItemStack.Of(ItemKind.Backpack, 1), out Mesh pmesh, out Material[] pmats) && pmesh != null)
            {
                var pk = new GameObject("Worn Backpack");
                pk.transform.SetParent(chest, false);
                float k = PackWornSize / 16f;
                pk.transform.localScale = Vector3.one * PackWornSize;
                pk.transform.localPosition = new Vector3(0f, PackWornTop - 7f * k, -0.125f - PackWornGap - 4.5f * k);   // (the frame's top, y 7, at PackWornTop; its back, z 4.5, off the chest's back)
                pk.AddComponent<MeshFilter>().sharedMesh = pmesh;
                var pr = pk.AddComponent<MeshRenderer>();
                // (to go with the cloth, 2026-11-14 00:19: its sheet's fabric tiles - 1 and 3, x 32..63 - in the weave's tone, its string tile - 2, x 0..31, y 0..31 -
                // in the cord's; the bark tile - 0, the frame's sticks - left as it was)
                pr.sharedMaterials = GoWithCloth(pmats, new GearPart(CrudeCloth.PlainWeave(), new RectInt(32, 0, 32, 32), new RectInt(32, 32, 32, 32)), new GearPart(CrudeCloth.CordTone, new RectInt(0, 0, 32, 32)));   // (the fabric tiles the body cloth's plain weave itself since 20:16 - each tile from its own corner)
                pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                pr.forceRenderingOff = true;
                if (mpb != null) pr.SetPropertyBlock(mpb);
                packPart = pr;
                packWorn = false;   // (so the change below shows it)
            }
            if (w == packWorn) return false;
            packWorn = w;
            return true;
        }

        // The rope belt worn (2026-10-26 23:54, user: "we have a belt, let's put it on our guy" - the Player Movement page's Worn gear, Rope belt):
        // the dropped Rope Belt is a long flat loop too shallow to go round him, so it's built here for the body (WornBeltMesh) - the same
        // rope, 2 thick, in the rope's texture laid as RopeModel lays it - on the pelvis at a pixel a sixteenth (BeltUnit 0.02, the
        // skin's pixel): round the top of the hips (since 00:01; it was on the waist's foot), the two ends coming to a knot at the front, two
        // short tails down its front. Made the first time one's worn in the Waist place; drawn only while one is. (The page's check: standing, crawling, climbing
        // and hanging clear; walking, crouching or lying the waist's front edge, wider than the hips and bending over them, dips 0.6 - 1.4 cm
        // into its top; crouch-walking a thigh brushes 0.7 cm of a tail; a punch brings the forearm across into the knot.)
        // (on a pixel grid since 2026-11-14 00:29 - user: "for the belt lets make shure the belts pixel sit evenly on each face": its boxes in pixels of
        //  BeltUnit 0.015, the worn backpack's texel, a texel to each (BeltTexels 1), so every face is a whole number of pixels from a pixel's edge;
        //  the rope 3 pixels thick (0.045; it was 0.04, 2 2/3 of these), round outside the trousers' top (0.41 x 0.25 since 23:51 - it had sunk
        //  into them): inside 0.42 x 0.27, outside 0.51 x 0.36, pelvis y 0.06 .. 0.105; the knot a pixel taller and a pixel out, the tails a pixel wide)
        const float BeltUnit = 0.015f;
        static readonly float[] WornBeltBoxes =
        {
            // (pulled tight - 2026-11-14 03:16, user: "also tighten the rope belt around the waist": 2 pixels thick, not 3, a pixel into the tunic's waist and
            //  half one into the trousers' top - inside 0.39 x 0.24, outside 0.45 x 0.30, a pixel out from the tunic; it was inside 0.42 x 0.27, outside 0.51 x 0.36)
            -15f, 4f, -10f, 15f, 7f, -8f, 24f, 18f, 0f,     // round the back
            -15f, 4f, -8f, -13f, 7f, 8f, 14f, 13f, 2f,      // his right side (-x)
            13f, 4f, -8f, 15f, 7f, 8f, 24f, 17f, 2f,        // his left side
            -15f, 4f, 8f, -3f, 7f, 10f, 17f, 20f, 0f,       // the front, to the knot
            3f, 4f, 8f, 15f, 7f, 10f, 0f, 15f, 0f,
            -3f, 4f, 8f, 3f, 8f, 11f, 9f, 12f, 0f,          // the knot
            -2f, 2f, 11f, -1f, 6f, 12f, 20f, 13f, 1f,       // its two tails, down the knot's front
            1f, 1f, 11f, 2f, 6f, 12f, 16f, 9f, 1f
        };
        Renderer beltPart;
        // The crude fiber cloth worn (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth): shells of the weave a little bigger than the body's boxes, riding on
        // the same joints - the hood round the top, back and sides of the head and the neck (the face left open); the tunic over the chest,
        // waist and hips and short sleeves on the upper arms; the trousers over the hips, thighs and shins; a wrap over each foot and its ankle.
        // Built the first time each is worn, kept rendering-off while it isn't.
        readonly List<Renderer>[] clothParts = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        readonly bool[] clothWorn = new bool[7];   // (CrudeCloth.Places: hood, tunic, trousers, the foot wraps, the gloves - 2026-11-13)
        Material clothMat, clothPlainMat;   // (the plain weave, no stitch, for the hood - 2026-11-13)
        Material clothStitchMat;   // (the raised stitches: a twisted cord of string, CrudeCloth.Cord - 2026-11-13 21:55)
        bool PollCloth()
        {
            var inv = Inventory.Instance;
            bool changed = false;
            for (int i = 0; i < clothWorn.Length; i++)
            {
                var g = inv != null ? inv.Worn(CrudeCloth.Places[i]) : default;
                bool w = !g.IsEmpty && CrudeCloth.Is(g.kind);
                if (w && clothParts[i].Count == 0) BuildCloth(i);
                if (w != clothWorn[i]) { clothWorn[i] = w; changed = true; }
            }
            return changed;
        }
        void BuildCloth(int i)
        {
            if (clothMat == null)
            {
                clothMat = mat != null ? new Material(mat) : new Material(Shader.Find("Sprites/Default"));
                clothMat.name = "Crude Fiber Cloth";
                var t = CrudeCloth.Weave();
                if (clothMat.HasProperty("_BaseMap")) { clothMat.SetTexture("_BaseMap", t); clothMat.SetTextureScale("_BaseMap", Vector2.one); clothMat.SetTextureOffset("_BaseMap", Vector2.zero); }
                clothMat.mainTexture = t;
                clothPlainMat = new Material(clothMat) { name = "Crude Fiber Cloth (plain)" };
                var tp = CrudeCloth.PlainWeave();
                if (tp != null) { if (clothPlainMat.HasProperty("_BaseMap")) clothPlainMat.SetTexture("_BaseMap", tp); clothPlainMat.mainTexture = tp; }
                clothStitchMat = new Material(clothMat) { name = "Crude Fiber Stitches" };
                var tc = CrudeCloth.Cord();
                if (clothStitchMat.HasProperty("_BaseMap")) clothStitchMat.SetTexture("_BaseMap", tc); clothStitchMat.mainTexture = tc;
            }
            var list = clothParts[i];
            // (every cloth box a whole number of cloth pixels (CrudeCloth.ClothPixel 0.015) on each side, the stitches on that grid - 2026-11-14 01:06, user: "lets make shure the pixels sit even on the faces")
            switch (i)
            {
                case 0:   // the hood: over the top, back and sides of the head, and round the neck
                    // (fitted flush - 2026-11-13 20:33, user: "The top of the head looks wierd": the top had stood 0.02 past the face like a brim, the
                    //  sides past the top, and their faces overlapped and fought. Now the top caps the whole hood, the sides run front to back under
                    //  it, the back sits between the sides; outside, every face is flush and none overlap)
                    // (all of it the plain weave, no stitch (2026-11-13 20:48, user: "Back of the top of the head has stichis that shouldent be there"))
                    // (a pixel thick, not two - 2026-11-14 02:59, user: "the Crude Fiber Cloth looks to thick let thin it out some": its insides where they were,
                    //  its outsides a pixel in - the sides x 0.0975 .. 0.1125, the top y 0.24 .. 0.255, the back z -0.12 .. -0.105; the cowl a pixel slimmer)
                    list.Add(ClothBox(head, "Hood Top", new Vector3(0f, 0.2475f, 0f), new Vector3(0.225f, 0.015f, 0.24f), clothPlainMat));
                    list.Add(ClothBox(head, "Hood Back", new Vector3(0f, 0.1125f, -0.1125f), new Vector3(0.195f, 0.255f, 0.015f), clothPlainMat));
                    list.Add(ClothBox(head, "Hood Side", new Vector3(0.105f, 0.1125f, 0f), new Vector3(0.015f, 0.255f, 0.24f), clothPlainMat));
                    list.Add(ClothBox(head, "Hood Side", new Vector3(-0.105f, 0.1125f, 0f), new Vector3(0.015f, 0.255f, 0.24f), clothPlainMat));
                    list.Add(ClothBox(neck, "Hood Cowl", new Vector3(0f, 0.05f, 0f), new Vector3(0.15f, 0.12f, 0.18f), clothPlainMat));
                    // a mantle - the hood's short cape over the shoulders and down the chest and back (2026-11-13 22:50, user: "Lets give the hood a somthing
                    // thaf goes down on the chest and shoulderz"): a yoke over the top of the chest out past the shoulders, a panel down the front and
                    // one down the back (outside the tunic), and a drape over each shoulder, on the arm so it moves with it. The yoke ends where the
                    // drapes begin (x +-0.215) and their tops are flush (0.33 up the chest at rest)
                    list.Add(ClothBox(chest, "Hood Mantle", new Vector3(0f, 0.285f, 0f), new Vector3(0.435f, 0.075f, 0.315f), clothPlainMat));   // (a pixel over the tunic's top, its front and back a pixel proud - 02:59; was 0.0225 over, 0.03 proud)
                    // (a little less, 22:53 - user: "Make it a little less": the panels 0.13 -> 0.08 down, the drapes 0.14 -> 0.10 down and 0.2 -> 0.18 deep)
                    list.Add(ClothBox(chest, "Hood Mantle Front", new Vector3(0f, 0.21f, 0.15f), new Vector3(0.435f, 0.075f, 0.015f), clothPlainMat));
                    list.Add(ClothBox(chest, "Hood Mantle Back", new Vector3(0f, 0.21f, -0.15f), new Vector3(0.435f, 0.075f, 0.015f), clothPlainMat));
                    // (no drapes over the shoulders since 22:55 - user: "Lets take it of the shoulders")
                    // a hem stitched round the face (2026-11-13 21:00, user: "Lets give the hood some stiches"): raised string down each side's
                    // front edge and across the top's - none at the back
                    list.Add(StitchObj(head, "Hood Stitches", HoodStitchMesh()));
                    break;
                case 1:   // the tunic: chest, waist, hips, and short sleeves
                    list.Add(ClothBox(chest, "Tunic Chest", new Vector3(0f, 0.15f, 0f), new Vector3(0.495f, 0.315f, 0.285f)));
                    // (the waist and the hem overlap since 23:47 - user: "The tunic has a cut in it near the botttem": a 0.045 gap showed between them all
                    //  round; the waist now reaches 0.03 below the spine (was 0.01 above), the hem up to 0.125 on the pelvis (was 0.065))
                    list.Add(ClothBox(spine, "Tunic Waist", new Vector3(0f, 0.075f, 0f), new Vector3(0.42f, 0.21f, 0.27f)));
                    // (no hem over the hips since 23:49 - user: "Lets get rid of the bottem block of the tunic"; it was on the pelvis, centre y 0.03, 0.41 x 0.19 x 0.25)
                    foreach (var a in new[] { R, L }) if (a != null) list.Add(ClothBox(a.shoulder, "Tunic Sleeve", new Vector3(0f, -0.1425f, 0f), new Vector3(0.15f, 0.33f, 0.15f)));   /* (a pixel longer since 2026-11-14 03:03, user: "there is texter flikering on the bottem of the arms": its foot 0.0025 under the upper arm's flickered from far off) */   // (the whole upper arm, to the elbow (2026-11-13 18:56, user: "Lets have the chest sleve and the glove met in the middle of the arm": the sleeve down to the elbow, the glove's cuff up to it))
                    // seams of raised stitches (2026-11-13 21:32, user: "Lets have stiches run down the back of the arm and sides of the chest"): down each
                    // side of the tunic - chest, waist and hem in line - and down the back of each sleeve
                    foreach (float sx in new[] { 1f, -1f })
                    {
                        list.Add(StitchObj(chest, "Tunic Seam", SeamMesh(new Vector3(sx * 0.2475f, 0.3075f, 0f), 0.315f, Vector3.right * sx)));
                        list.Add(StitchObj(spine, "Tunic Seam", SeamMesh(new Vector3(sx * 0.21f, 0.18f, 0.0075f), 0.21f, Vector3.right * sx)));
                    }
                    foreach (var a in new[] { R, L }) if (a != null) list.Add(StitchObj(a.shoulder, "Sleeve Seam", SeamMesh(new Vector3(0.0075f, 0.0225f, -0.075f), 0.33f, Vector3.back)));
                    break;
                case 2:   // the trousers: hips, thighs, shins
                    list.Add(ClothBox(pelvis, "Trousers Hips", new Vector3(0f, 0.03f, 0f), new Vector3(0.405f, 0.21f, 0.255f)));   /* (a pixel lower at the foot since 03:03 - it lay on the hips' foot, both facing down) */   // (0.405 x 0.195 x 0.255 on the pixel grid since 2026-11-14 01:06, a pixel inside the tunic's waist (0.42 x 0.27) and outside the body's waist (0.40 x 0.24), the tunic's chest 0.285 deep so no two meet flush)   // (0.41 x 0.25 since 23:51 - user: "For the trousers there textures flikering at the top": at 0.40 x 0.24 its sides were flush with the body's waist (0.40 x 0.24) where they overlap, 0.01 at the top, and fought; still inside the tunic's waist, 0.42 x 0.26)
                    foreach (var l in new[] { RL, LL }) if (l != null)
                    {
                        list.Add(ClothBox(l.hip, "Trousers Thigh", new Vector3(0f, -0.235f, 0f), new Vector3(0.18f, 0.495f, 0.195f)));
                        list.Add(ClothBox(l.knee, "Trousers Shin", new Vector3(0f, -0.185f, 0f), new Vector3(0.15f, 0.435f, 0.15f)));   /* (up to 0.0325 since 2026-11-14 03:08, user: "when walking i can see the tops of his lower leg come thru and its is uncovered by the fabric": the shin's top (0.02) stood over it, bare once the knee bent out of the thigh's cloth) */
                        // seams down the back of each leg (2026-11-14 02:31, user: "also for the trousers lets put stiches going down the back of the legs"):
                        // the thigh's from under the hips (-0.06) to its foot, the shin's from under the thigh's foot (-0.0325) to its own - a pixel off the middle, on the grid
                        list.Add(StitchObj(l.hip, "Trousers Seam", SeamMesh(new Vector3(0.0075f, -0.075f, -0.0975f), 0.4075f, Vector3.back)));
                        list.Add(StitchObj(l.knee, "Trousers Seam", SeamMesh(new Vector3(0.0075f, -0.0325f, -0.075f), 0.37f, Vector3.back)));
                    }
                    break;
                case 5: case 6:   // a glove (2026-11-13, user: "Lets make glovez too"): over the palm and the back of the hand, the fingers bare to grip, and a cuff over the
                                  // forearm's end at the wrist - the left place on his left hand
                    {
                        var a = (i == 5) == (R != null && R.side > 0f) ? R : L;
                        if (a == null) break;
                        list.Add(ClothBox(a.wrist, "Glove", new Vector3(0f, -0.045f, 0f), new Vector3(0.045f, 0.105f, 0.105f)));
                        list.Add(ClothBox(a.elbow, "Glove Cuff", new Vector3(0f, -0.125f, 0f), new Vector3(0.12f, 0.285f, 0.12f)));   /* (up to 0.0175 since 03:08 - the forearm's top (0) stood over it, bare once the elbow bent out of the sleeve) */   /* (half a pixel lower since 03:03, user: "there is texter flikering on the bottem of the arms": its foot lay on the forearm's, both facing down) */   // (the whole forearm, from the elbow (2026-11-13 18:56, user: "Lets have the chest sleve and the glove met in the middle of the arm": the sleeve down to the elbow, the glove's cuff up to it))
                        // an X stitched on the back of the hand (2026-11-13 21:05, user: "Ok lets put an X stich on the back of the hands and feet"): the back is
                        // the side away from the thumb, -side x (the fingers curl toward +side x)
                        list.Add(StitchObj(a.elbow, "Glove Seam", SeamMesh(new Vector3(0.0075f, 0.0175f, -0.06f), 0.285f, Vector3.back)));   // (down the back of the cuff, on from the sleeve's seam (21:32))
                        list.Add(StitchObj(a.wrist, "Glove X", XStitchMesh(new Vector3(-a.side * 0.0225f, -0.045f, 0f), Vector3.up, Vector3.forward, Vector3.right * -a.side, GloveXLen, GloveXWide)));
                    }
                    break;
                default:   // a foot wrap: over the foot (its sole left bare, on the floor) and a cuff round the ankle - the left place on his left foot
                    {
                        var l = (i == 3) == (RL != null && RL.side > 0f) ? RL : LL;
                        if (l == null) break;
                        list.Add(ClothBox(l.ankle, "Foot Wrap", new Vector3(0f, -0.0275f, 0.05f), new Vector3(0.15f, 0.09f, 0.255f)));   /* (a pixel higher at the top since 03:03 - 0.0025 over the foot's it flickered from far off) */
                        list.Add(ClothBox(l.ankle, "Foot Wrap Cuff", new Vector3(0f, 0.03f, 0f), new Vector3(0.165f, 0.075f, 0.165f)));
                        // an X stitched on the top of the foot, in front of the cuff (2026-11-13 21:05, user: "Ok lets put an X stich on the back of the hands and feet")
                        list.Add(StitchObj(l.ankle, "Foot Wrap X", XStitchMesh(new Vector3(0f, 0.0175f, FootXZ), Vector3.right, Vector3.forward, Vector3.up, FootXLen, FootXWide)));
                    }
                    break;
            }
            foreach (var r in list) if (r != null && mpb != null) r.SetPropertyBlock(mpb);
            ApplyVisibility();
        }
        // a box of the weave: its own mesh, the weave's texels the skin's size whatever its size (CrudeCloth.WeavePerUnit)
        // The crude wooden plate armour worn (2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate): plates of planks lashed with string (CrudePlate.Wood) over the crude fiber
        // cloth's boxes, on its pixel grid (CrudeCloth.ClothPixel), standing off it CrudePlate.Px pixels - light 1, medium 2, heavy 4 - on the sides
        // that face out: never toward the other leg, and on the arms and sides only a pixel, so the arms hang clear. Built when a piece is first worn
        // and again when it's another weight; kept rendering-off while none is.
        // - helmet (head): the hood's top, back and sides grown out, the face open; a nose guard on the medium and heavy;
        // - chestplate (chest, spine): the tunic's chest grown out at front and back, a pixel at the sides and top, and a band over its waist from
        //   above the rope belt; the hood's mantle is hidden under it;
        // - leg plates (hips, knees): the trousers' thighs and shins grown out at front and back and a pixel at the outside, their inside a pixel in;
        // - boot (ankle): over the foot wrap - a pixel at the sides and back, out at the front and top, the sole left on the floor - and its cuff;
        // - pauldron (shoulder): a cap over the top of the upper arm;
        // - gauntlet (elbow, wrist): a guard down the lower forearm and a plate on the back of the hand.
        readonly List<Renderer>[] plateParts = { new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>(), new List<Renderer>() };
        readonly bool[] plateWorn = new bool[9];   // (CrudePlate.Places: head, chest, pants, the feet, the shoulders, the hands)
        readonly ItemKind[] plateBuilt = new ItemKind[9];
        Material plateMat;
        bool PollPlate()
        {
            var inv = Inventory.Instance;
            bool changed = false;
            for (int i = 0; i < plateWorn.Length; i++)
            {
                var g = inv != null ? inv.Worn(CrudePlate.Places[i]) : default;
                bool w = !g.IsEmpty && CrudePlate.Is(g.kind);
                int underNow = i <= 2 ? (clothWorn[i] ? 1 : 0) : i == 3 || i == 4 ? (clothWorn[i] ? 1 : 0) | (clothWorn[2] ? 2 : 0) : i == 5 || i == 6 ? (clothWorn[1] ? 1 : 0) : i >= 7 ? (clothWorn[1] ? 1 : 0) | (clothWorn[i - 2] ? 2 : 0) : 0;   // (the light pieces' ropes round the cloth under them or bare skin: the mask the hood, the chest and shoulders the tunic, the arms' boards the tunic's sleeve and the glove's cuff)
                if (w && (g.uses & 1) != 0) underNow |= 4;   // (built from birch planks - the boards in birch: 2026-11-14 02:18)
                if (w && (plateBuilt[i] != g.kind || plateUnder[i] != underNow))
                {
                    plateUnder[i] = underNow;
                    foreach (var r in plateParts[i]) if (r != null) Destroy(r.gameObject);
                    plateParts[i].Clear();
                    BuildPlate(i, g.kind);
                    plateBuilt[i] = g.kind;
                    changed = true;
                }
                if (w != plateWorn[i]) { plateWorn[i] = w; changed = true; }
            }
            return changed;
        }
        readonly int[] plateUnder = new int[9];
        // The light chest (2026-11-14 01:56, user: "ok for the chest lets make a set of 2 planks roped together on the chest"): two boards 6 cloth pixels
        // wide and 2 thick up the front of the chest, a pixel apart, one a pixel higher than the other; two ropes 2 pixels tall round the body across
        // them - over the boards, down their outer edges, round the sides and back - each knotted over the gap between the boards
        static readonly float[] ChestRopeY = { 0.0675f, 0.2175f };
        void BuildChestBoards(List<Renderer> list, bool tunic)
        {
            if (chest == null) return;
            BoardMats();
            float W = tunic ? 0.2475f : 0.24f, F = tunic ? 0.1425f : 0.125f, B = -F, r = 0.015f;
            float z0 = F - 0.015f, z1 = z0 + 0.03f;   // (the boards half into the cloth - a pixel in, a pixel out: 2026-11-14 03:10, user: "for the wooden armor let it clip some in to the fabric to help it look les bulky"; half a pixel in before)
            // (three since 02:12, user: "add a third plank to the chest", a pixel apart, the middle one highest; 8, 9 and 8 pixels wide and 17 - 18 tall
            //  since 02:26, user: "lets make the chest and mask planks bigger" - they were 6, 7, 6 and 17)
            list.Add(PlatePiece(chest, "Chest Board", new Vector3(-0.2025f, 0.0075f, z0), new Vector3(-0.0825f, 0.2775f, z1), plateBoardMat, true));
            list.Add(PlatePiece(chest, "Chest Board", new Vector3(-0.0675f, 0.0225f, z0), new Vector3(0.0675f, 0.2925f, z1), plateBoardMat, true));
            list.Add(PlatePiece(chest, "Chest Board", new Vector3(0.0825f, 0.0075f, z0), new Vector3(0.2025f, 0.2625f, z1), plateBoardMat, true));
            // (a plank on the back, as the middle one in front - 9 pixels wide, 18 tall, a pixel into the cloth - the back rope stopping at it: 2026-11-14 16:17,
            //  user: "Ok for the light chest piece lets put a plank on the back")
            list.Add(PlatePiece(chest, "Chest Board", new Vector3(-0.0675f, 0.0225f, -z1), new Vector3(0.0675f, 0.2925f, -z0), plateBoardMat, true));
            void Rope(Vector3 a, Vector3 b) => list.Add(PlatePiece(chest, "Chest Rope", a, b, plateRopeMat, false));
            for (int k = 0; k < ChestRopeY.Length; k++)
            {
                float y0 = ChestRopeY[k], y1 = y0 + 0.03f, kx = k == 0 ? 0.075f : -0.075f;   // (the knot over a gap - the low rope's on the right gap, the high one's on the left)
                Rope(new Vector3(0.2025f, y0, F), new Vector3(W + r, y1, F + r));   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
                Rope(new Vector3(-(W + r), y0, F), new Vector3(-0.2025f, y1, F + r));
                Rope(new Vector3(W, y0, B), new Vector3(W + r, y1, F));   // (the sides)
                Rope(new Vector3(-(W + r), y0, B), new Vector3(-W, y1, F));
                Rope(new Vector3(0.0675f, y0, B - r), new Vector3(W + r, y1, B));   // (the back, either side of the back plank)
                Rope(new Vector3(-(W + r), y0, B - r), new Vector3(-0.0675f, y1, B));
            }
        }
        // The light shoulders (2026-11-14 02:00, user: "for the lighs shoulders lets just have them ne half planks and rope on the shoulders"): a half
        // board 2 pixels thick across the top of the upper arm, a pixel over front and back, its top just under the tunic chest's; a rope over it,
        // down the arm's outside to a ring round the arm, knotted on the outside. u runs out from the body (o), W the arm's half width, T its top
        // (medium since 2026-11-14 02:48, user: "ok for the shoulders lets have 2 half planks one on top and one on front": the top half plank reaching
        //  out over the front one, a half plank down the front of the upper arm under it; the strap over the top and down the outside to a ring round
        //  the arm, the ring over the front plank, knotted outside)
        void BuildShoulderBoard(List<Renderer> list, Arm a, bool tunic, bool medium = false, bool heavy = false)
        {
            if (a == null || a.shoulder == null) return;
            BoardMats();
            float o = Mathf.Sign(a.shoulder.localPosition.x); if (o == 0f) o = -a.side;
            float W = tunic ? 0.075f : 0.065f, T = tunic ? 0.0225f : 0.01f, r = 0.015f, bt = 0.03f;
            void Piece(string name, float u0, float y0, float z0, float u1, float y1, float z1, Material m, bool wood)
            {
                float x0 = o > 0f ? u0 : -u1, x1 = o > 0f ? u1 : -u0;
                list.Add(PlatePiece(a.shoulder, name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), m, wood));
            }
            if (medium)
            {
                float Ts = T - 0.0075f, Ws = W - 0.0075f;   // (half a pixel into the sleeve - 03:10)
                Piece("Shoulder Board", -Ws, Ts, -(W + r), Ws, Ts + bt, Ws + bt, plateBoardMat, true);   // (the top, out over the front one - half a pixel in at each side since 03:10, off the sleeve's sides)
                Piece("Shoulder Board", -Ws, T - 0.12f, Ws, Ws, Ts, Ws + bt, plateBoardMat, true);   // (the front)
                float my0 = T - 0.0825f, my1 = T - 0.0525f;
                if (heavy)
                {
                    // (heavy: a third half plank down the outside, over the top's and front's ends, from the back rope's back to the front plank's face -
                    //  2026-11-14 13:07, user: "ok for the heavy shoulders lets add half planks on the side of the medium armor to make it heavy"; its foot half a
                    //  pixel above the medium arm plank's top. The ring stops at it, the knot moved round to the back)
                    Piece("Shoulder Board", Ws, T - 0.1125f, -(W + r), Ws + bt, Ts + bt, Ws + bt, plateBoardMat, true);
                    Piece("Shoulder Rope", -(W + r), my0, -W, -W, my1, Ws, plateRopeMat, false);   // (the inside, to the front plank)
                    Piece("Shoulder Rope", -(W + r), my0, -(W + r), Ws, my1, -W, plateRopeMat, false);   // (the back, to the side plank)
                    Piece("Shoulder Rope", -r, my0 - r, -(W + 2f * r), r, my1 + r, -(W + r), plateRopeMat, false);   // (the knot, on the back)
                    return;
                }
                Piece("Shoulder Rope", W, my1, -r, W + r, Ts, r, plateRopeMat, false);   // (up the outside to the top plank)   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
                Piece("Shoulder Rope", W, my0, -W, W + r, my1, Ws, plateRopeMat, false);   // (the ring: the outside and inside to the front plank, the back)
                Piece("Shoulder Rope", -(W + r), my0, -W, -W, my1, Ws, plateRopeMat, false);
                Piece("Shoulder Rope", -(W + r), my0, -(W + r), W + r, my1, -W, plateRopeMat, false);
                Piece("Shoulder Rope", W + r, my0 - r, -r, W + 2f * r, my1 + r, r, plateRopeMat, false);   // (the knot)
                return;
            }
            float Tl = T - 0.0075f;   // (half a pixel into the sleeve - 03:10)
            Piece("Shoulder Board", -(W - 0.0075f), Tl, -(W + r), W - 0.0075f, Tl + bt, W + r, plateBoardMat, true);   // (half a pixel in at each side - off the sleeve's sides, 03:10)
            Piece("Shoulder Rope", W, T - 0.0825f, -r, W + r, Tl, r, plateRopeMat, false);   // (up the outside to the board)   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
            float ry0 = T - 0.1125f, ry1 = T - 0.0825f;   // (the ring round the arm)
            Piece("Shoulder Rope", -(W + r), ry0, W, W + r, ry1, W + r, plateRopeMat, false);
            Piece("Shoulder Rope", -(W + r), ry0, -(W + r), W + r, ry1, -W, plateRopeMat, false);
            Piece("Shoulder Rope", W, ry0, -W, W + r, ry1, W, plateRopeMat, false);
            Piece("Shoulder Rope", -(W + r), ry0, -W, -W, ry1, W, plateRopeMat, false);
            Piece("Shoulder Rope", W + r, T - 0.1275f, -r, W + 2f * r, T - 0.0675f, r, plateRopeMat, false);   // (the knot)
        }
        // The light gauntlets (2026-11-14 02:04, user: "for the light gauntlets lets make it 2 half planks and rope one on the upper arm and one on the
        // lower arm"): a half board 2 pixels thick down the outside of the upper arm (under the shoulder's knot) and one down the outside of the forearm,
        // each as wide as the arm, held by a rope ring round the arm and over the board, knotted on the outside
        // (medium since 2026-11-14 02:45, user: "ok for the arms lets do 2 planks": a whole plank down the outside of the upper arm (from under the
        //  shoulder's plate to the elbow) and one down the forearm (from the elbow to the wrist), each tied on with two rope rings)
        void BuildArmBoards(List<Renderer> list, Arm a, bool sleeve, bool cuff, bool medium = false, bool heavy = false)
        {
            if (a == null || a.shoulder == null) return;
            BoardMats();
            float o = Mathf.Sign(a.shoulder.localPosition.x); if (o == 0f) o = -a.side;
            float r = 0.015f, bt = 0.03f;
            bool backOn = false;   // (heavy: a plank down the back of the forearm - the ring's back stops at it)
            void Piece(Transform pv, string name, float u0, float y0, float z0, float u1, float y1, float z1, Material m, bool wood)
            {
                float x0 = o > 0f ? u0 : -u1, x1 = o > 0f ? u1 : -u0;
                list.Add(PlatePiece(pv, name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), m, wood));
            }
            // (du: the forearm's board sunk half a pixel into the arm, so none of its outward faces lie in a plane of the upper arm's when the elbow bends - they're a pixel apart in width)
            void Bound(Transform pv, float W, float du, float by0, float by1, float ry0, float ry1, float ry2 = 0f, float ry3 = 0f)
            {
                if (pv == null) return;
                float V = W + du;
                Piece(pv, "Arm Board", V, by0, -(W - du), V + bt, by1, W - du, plateBoardMat, true);   // (a sunk board half a pixel wider front and back too, off the cuff's faces)
                if (backOn) Piece(pv, "Arm Board", -(W - 0.0075f), by0, -(W + bt - 0.0075f), V, by1, -(W - 0.0075f), plateBoardMat, true);   // (heavy: the back plank, half a pixel into the cuff, across to the outside plank's inner face)
                Ring(pv, W, V, ry0, ry1);
                if (ry3 > ry2) Ring(pv, W, V, ry2, ry3);
            }
            void Ring(Transform pv, float W, float V, float ry0, float ry1)
            {
                float Ui = W + r + (W - V);   // (the forearm's ring half a pixel thicker on the inside too - off the sleeve's side as the elbow bends, 03:03)
                Piece(pv, "Arm Rope", -Ui, ry0, W, V, ry1, W + r, plateRopeMat, false);   // (the ring: front, back and inside, each to the board)   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
                Piece(pv, "Arm Rope", -Ui, ry0, -(W + r), backOn ? -(W - 0.0075f) : V, ry1, -W, plateRopeMat, false);   // (heavy: the back only to the back plank)
                Piece(pv, "Arm Rope", -Ui, ry0, -W, -W, ry1, W, plateRopeMat, false);
            }
            if (medium)
            {
                Bound(a.shoulder, sleeve ? 0.075f : 0.065f, 0f, -0.2775f, -0.0975f, -0.24f, -0.21f, -0.165f, -0.135f);
                backOn = heavy;
                Bound(a.elbow, cuff ? 0.06f : 0.055f, -0.0075f, -0.245f, -0.02f, -0.215f, -0.185f, -0.11f, -0.08f);
                if (heavy && a.wrist != null)
                {
                    // (heavy, 2026-11-14 13:13, user: "ok for the heavy gloves lets add a half plat to the back of the hands and a plate to the back of the arms":
                    //  the medium's planks, a plank down the back of the forearm (above), and a half plank over the back of the hand - the outside, away from the
                    //  thumb - tied by a ring round the hand at the wrist, above the thumb, that stops at it. 5 pixels tall, under the cuff's foot)
                    float Wg = cuff ? 0.0225f : 0.0175f, Wz = cuff ? 0.0525f : 0.0475f, hu = Wg - 0.0075f, hy0 = -0.0225f, hy1 = -0.0075f;
                    Piece(a.wrist, "Arm Board", hu, -0.0825f, -(Wz + r), hu + bt, -0.0075f, Wz + r, plateBoardMat, true);
                    Piece(a.wrist, "Arm Rope", -(Wg + r), hy0, Wz, hu, hy1, Wz + r, plateRopeMat, false);   // (the front, to the plank)
                    Piece(a.wrist, "Arm Rope", -(Wg + r), hy0, -(Wz + r), hu, hy1, -Wz, plateRopeMat, false);   // (the back)
                    Piece(a.wrist, "Arm Rope", -(Wg + r), hy0, -Wz, -Wg, hy1, Wz, plateRopeMat, false);   // (across the palm)
                }
                return;
            }
            Bound(a.shoulder, sleeve ? 0.075f : 0.065f, 0f, -0.2625f, -0.1275f, -0.21f, -0.18f);
            Bound(a.elbow, cuff ? 0.06f : 0.055f, -0.0075f, -0.23f, -0.08f, -0.17f, -0.14f);
        }
        // The light leg plates (2026-11-14 02:07, user: "lets do the same as the pants" - as the light gauntlets): a half board 2 pixels thick down
        // the outside of each thigh and of each shin, as wide as the leg front to back, held by a rope ring knotted on the outside; the rings stop at
        // the leg's inside face (they'd meet the other leg's between the knees)
        // (medium since 2026-11-14 02:51, user: "lets make the legs out of 5 planks": a whole plank down the front of each thigh and each shin, each tied
        //  twice, and the fifth across the front of the hips under the belt, roped round them, knotted over its left end)
        const float LegSink = 0.0075f;
        void BuildLegBoards(List<Renderer> list, bool trousers, bool medium = false, bool heavy = false)
        {
            BoardMats();
            float r = 0.015f, bt = 0.03f;
            if (pelvis != null)   // (the light ones too since 2026-11-14 17:34 - the seat plank and the rope round the hips that holds it)
            {
                float W = trousers ? 0.2025f : 0.19f, F = trousers ? 0.1275f : 0.11f, B = -F, P = 0.18f, z0 = 0.1275f,   /* (trimmed to 24 x 10 since 12:48, user: "lets trim it donw some in size" - the belt's ends come out from behind it at the sides) */ z1 = z0 + bt,   /* (raised over the belt's front since 12:46, user: "lets raise it up": its back on the trousers' front, the belt's front inside it, the knot and tails out in front; 31 wide - off the belt's sides at 0.225) */   /* (half into the cloth - 03:10) */ y0 = -0.0225f, y1 = 0.0075f;   // (bigger since 2026-11-14 12:44, user: "on the medium pants lets make the waist bigger": 30 x 10 pixels, past the hips' and the tunic waist's sides,' sides and down over the tops of the thighs; 25 x 6 before - its rope a little lower with it)
                void HipRope(Vector3 a, Vector3 b) => list.Add(PlatePiece(pelvis, "Leg Rope", a, b, plateRopeMat, false));
                // (a plank on the seat, for all of them: 18 pixels wide, 8 tall, over the low half of the hips' back, a pixel into the cloth as the chest's -
                //  2026-11-14 17:34, user: "Ok on the legs for all of them lets add a plank on the but"; the rope round the hips holds it, its back stopping
                //  at the plank's sides)
                float Sx = 0.135f, sz0 = -(F + 0.015f);
                list.Add(PlatePiece(pelvis, "Leg Board", new Vector3(-Sx, -0.0675f, sz0), new Vector3(Sx, 0.0525f, sz0 + bt), plateBoardMat, true));
                if (!medium)
                {
                    HipRope(new Vector3(-(W + r), y0, F), new Vector3(W + r, y1, F + r));   // (light: the rope straight across the front, under the belt)
                    HipRope(new Vector3(W + r, y0 - r, -r), new Vector3(W + 2f * r, y1 + r, r));   // (knotted on his left side)
                }
                else list.Add(PlatePiece(pelvis, "Leg Board", new Vector3(-P, -0.0375f, z0), new Vector3(P, 0.1125f, z1), plateBoardMat, true));
                if (heavy)
                {
                    // (heavy: a plank on each side of the waist, on the trousers' sides, as tall as the seat plank, from the rope's back to its front - the
                    //  rope's sides gone under them, its front and back running to them: 2026-11-14 18:37, user: "lets add side planks to the waist")
                    list.Add(PlatePiece(pelvis, "Leg Board", new Vector3(W, -0.0675f, -(F + r)), new Vector3(W + bt, 0.0525f, F + r), plateBoardMat, true));
                    list.Add(PlatePiece(pelvis, "Leg Board", new Vector3(-(W + bt), -0.0675f, -(F + r)), new Vector3(-W, 0.0525f, F + r), plateBoardMat, true));
                    HipRope(new Vector3(P, y0, F), new Vector3(W, y1, F + r));
                    HipRope(new Vector3(-W, y0, F), new Vector3(-P, y1, F + r));
                    HipRope(new Vector3(Sx, y0, B - r), new Vector3(W, y1, B));
                    HipRope(new Vector3(-W, y0, B - r), new Vector3(-Sx, y1, B));
                }
                else
                {
                if (medium && P < W + r)   // (round the front from its ends - the bare hips narrower than it, the sides meet it there; the sides, the back)
                {
                    HipRope(new Vector3(P, y0, F), new Vector3(W + r, y1, F + r));
                    HipRope(new Vector3(-(W + r), y0, F), new Vector3(-P, y1, F + r));
                }
                HipRope(new Vector3(W, y0, B), new Vector3(W + r, y1, F));
                HipRope(new Vector3(-(W + r), y0, B), new Vector3(-W, y1, F));
                HipRope(new Vector3(Sx, y0, B - r), new Vector3(W + r, y1, B));   // (the back, either side of the seat plank)
                HipRope(new Vector3(-(W + r), y0, B - r), new Vector3(-Sx, y1, B));
                }
            }
            foreach (var l in new[] { RL, LL })
            {
                if (l == null || l.hip == null) continue;
                float o = Mathf.Sign(l.hip.localPosition.x); if (o == 0f) o = l.side > 0f ? -1f : 1f;
                bool sideOn = false;   // (medium's thigh: a plank down the outside - the ring's outside gone under it, the back to it, the knot behind)
                bool roundOn = false;   // (heavy's shin: planks all round it - outside, back and a thin one inside - no ring: nothing of it would show)
                void Piece(Transform pv, string name, float u0, float y0, float z0, float u1, float y1, float z1, Material m, bool wood)
                {
                    float x0 = o > 0f ? u0 : -u1, x1 = o > 0f ? u1 : -u0;
                    list.Add(PlatePiece(pv, name, new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), m, wood));
                }
                // (on the front since 02:12, user: "lets move them to the front of the legs": the board across the leg's front, the ring over it, round the
                //  outside and across the back, knotted outside; du: the shin's outside rope and knot sunk half a pixel into the leg, so none of their
                //  outward faces lie in a plane of the thigh's when the knee bends - the two are a pixel apart in width)
                void Bound(Transform pv, float Wx, float Wz, float du, float by0, float by1, float ry0, float ry1, float ry2 = 0f, float ry3 = 0f)
                {
                    if (pv == null) return;
                    float V = Wx + du;
                    float sk = du != 0f ? LegSink : 0f;   // (the shin's half a pixel into the trousers - 03:10; not the thigh's, as wide as the trousers, its sides would lie in theirs)
                    Piece(pv, "Leg Board", -(Wx + du), by0, Wz - sk, Wx + du, by1, Wz + bt - sk, plateBoardMat, true);   // (the shin's half a pixel in at each side too - off the foot wrap's sides as the foot tips, 02:51)
                    // (medium: a plank down the outside of the thigh, on the trousers' side (not sunk: half a pixel in, its inside lay in the shin knot's
                    //  plane as the knee bent), from the back rope's back to the front plank's face,
                    //  as long as the front one - 2026-11-14 18:27, user: "For medium legs let add side planks to the upper leg"; none inside, the thighs
                    //  nearly touch)
                    if (sideOn) Piece(pv, "Leg Board", Wx, by0, -(Wz + r), Wx + bt, by1, Wz + bt, plateBoardMat, true);
                    if (roundOn)
                    {
                        // (heavy, 2026-11-14 18:31, user: "Ok for heavh pants lets add planks around the lower leg": the front plank's, and a plank down the back
                        //  (as the front, half a pixel into the trousers), one down the outside over both their edges and half a pixel past - as long as the
                        //  front one)
                        float zb = Wz - sk, ze = zb + bt + 0.0075f;
                        Piece(pv, "Leg Board", -V, by0, -(zb + bt), V, by1, -zb, plateBoardMat, true);   // (the back)
                        Piece(pv, "Leg Board", V, by0, -ze, V + bt, by1, ze, plateBoardMat, true);   // (the outside)
                        // (no plank inside since 18:37, user: "Get rid of the inner plank between the shins")
                        return;
                    }
                    Ring(pv, Wx, Wz, V, ry0, ry1, sk);
                    if (ry3 > ry2) Ring(pv, Wx, Wz, V, ry2, ry3, sk);
                }
                void Ring(Transform pv, float Wx, float Wz, float V, float ry0, float ry1, float sk)
                {
                    if (sideOn)
                    {
                        Piece(pv, "Leg Rope", -Wx, ry0, -(Wz + r), Wx, ry1, -Wz, plateRopeMat, false);   // (the back, to the side plank)
                        Piece(pv, "Leg Rope", -r, ry0 - r, -(Wz + 2f * r), r, ry1 + r, -(Wz + r), plateRopeMat, false);   // (the knot, behind)
                        return;
                    }
                    Piece(pv, "Leg Rope", V, ry0, -(Wz + r), V + r, ry1, Wz - sk, plateRopeMat, false);   // (the ring: the outside to the board, the back)   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
                    Piece(pv, "Leg Rope", -Wx, ry0, -(Wz + r), V, ry1, -Wz, plateRopeMat, false);
                    Piece(pv, "Leg Rope", V + r, ry0 - r, -r, V + 2f * r, ry1 + r, r, plateRopeMat, false);   // (the knot)
                }
                if (medium)
                {
                    sideOn = true;
                    Bound(l.hip, trousers ? 0.09f : 0.08f, trousers ? 0.0975f : 0.085f, 0f, -0.4075f, -0.1225f, -0.1975f, -0.1675f, -0.3475f, -0.3175f);
                    sideOn = false; roundOn = heavy;
                    Bound(l.knee, trousers ? 0.075f : 0.065f, trousers ? 0.075f : 0.065f, -0.0075f, -0.2625f, -0.0525f, -0.1275f, -0.0975f, -0.2175f, -0.1875f);   // (its foot and low tie clear of the foot wrap as the foot tips)
                    continue;
                }
                Bound(l.hip, trousers ? 0.09f : 0.08f, trousers ? 0.0975f : 0.085f, 0f, -0.3625f, -0.1825f, -0.2875f, -0.2575f);
                Bound(l.knee, trousers ? 0.075f : 0.065f, trousers ? 0.075f : 0.065f, -0.0075f, -0.2525f, -0.1025f, -0.2075f, -0.1775f);   // (the shin board's foot clear of the boot's cuff as the foot tips)
            }
        }
        // The light boots (2026-11-14 02:15, user: "ok lets make the boots half plank and rope"): a half board 2 pixels thick under the foot for a sole
        // (a pixel past it all round, its top a pixel up into the foot), a rope across the toes down to it, and a rope ring round the ankle knotted
        // outside - over the foot wrap and its cuff, or the bare foot (the ring round the trousers' or the bare shin)
        // (medium since 2026-11-14 02:55, user: "ok lets make foot armor out of 4 plankes": four planks a foot - a sole as wide as the rest, a plank
        //  down each side of the foot standing on it, one over the top of the foot from the ankle to past the toes resting on the sides - a rope over
        //  them across the toes down to the sole, and the ring round the ankle knotted outside)
        void BuildBootBoard(List<Renderer> list, Leg l, bool wrap, bool trousers, bool medium = false, bool heavy = false)
        {
            if (l == null || l.ankle == null) return;
            BoardMats();
            float o = l.hip != null ? Mathf.Sign(l.hip.localPosition.x) : 0f; if (o == 0f) o = l.side > 0f ? -1f : 1f;
            float r = 0.015f, sy0 = -0.0875f, sy1 = -0.0575f;
            float W = wrap ? 0.075f : 0.07f, top = wrap ? 0.0175f : 0f, front = wrap ? 0.1775f : 0.17f, C = wrap ? 0.0825f : trousers ? 0.075f : 0.065f;
            void Rope(float x0, float y0, float z0, float x1, float y1, float z1) => list.Add(PlatePiece(l.ankle, "Boot Rope", new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), plateRopeMat, false));
            if (medium)
            {
                // (u out from the body; the inner side plank a pixel thick, its rope ending there - the feet stand 0.2 apart, and the two boots' insides
                //  met between them)
                float bt = 0.03f, S = W + bt, Si = W + r, z0 = -0.0925f, z1 = 0.1925f;
                void Box(string name, float u0, float y0, float zz0, float u1, float y1, float zz1, Material m, bool wood)
                {
                    float x0 = o > 0f ? u0 : -u1, x1 = o > 0f ? u1 : -u0;
                    list.Add(PlatePiece(l.ankle, name, new Vector3(x0, y0, zz0), new Vector3(x1, y1, zz1), m, wood));
                }
                Box("Boot Board", -Si, sy0, z0, S, sy1, z1, plateBoardMat, true);   // (the sole)
                Box("Boot Board", W, sy1, z0, S, top, z1, plateBoardMat, true);   // (the sides)
                Box("Boot Board", -Si, sy1, z0, -W, top, z1, plateBoardMat, true);
                Box("Boot Board", -Si, top, C, S, top + bt, z1, plateBoardMat, true);   // (the top, from the ankle on)
                // (no rope across the toes since 12:32 - it went all over the planks; the ankle ring holds it)
                float my0 = 0.0525f, my1 = 0.0825f;   // (the ring round the ankle, just above the top plank: front, back, sides; the knot outside)
                if (heavy)
                {
                    // (heavy, 2026-11-14 18:23, user: "For the heavy boots lets add plates to the front and up the sides": the medium's four, a plank standing
                    //  across the front of the foot over the sole's, sides' and top's ends, and a plank up each side of the ankle from the boot's sides - 11
                    //  pixels, the outside 2 thick off the cuff, the inside 1 (the feet stand close) where the ring's inside was. The ring's front and back
                    //  stop at them, its knot moved to the front. The outside one's foot half a pixel down into the boot's side, its faces off the side's)
                    float hy0 = top - 0.0075f, hy1 = top + 0.1575f;
                    Box("Boot Board", -Si, sy0, z1, S, top + bt, z1 + bt, plateBoardMat, true);   // (the front)
                    Box("Boot Board", C, hy0, -(C + r), C + bt, hy1, C + r, plateBoardMat, true);   // (up the outside)
                    Box("Boot Board", -(C + r), hy0, -(C + r), -C, hy1, C + r, plateBoardMat, true);   // (up the inside)
                    Box("Boot Rope", -C, my0, C, C, my1, C + r, plateRopeMat, false);
                    Box("Boot Rope", -C, my0, -(C + r), C, my1, -C, plateRopeMat, false);
                    Box("Boot Rope", -r, my0 - r, C + r, r, my1 + r, C + 2f * r, plateRopeMat, false);   // (the knot, in front)
                    return;
                }
                Box("Boot Rope", -(C + r), my0, C, C + r, my1, C + r, plateRopeMat, false);
                Box("Boot Rope", -(C + r), my0, -(C + r), C + r, my1, -C, plateRopeMat, false);
                Box("Boot Rope", C, my0, -C, C + r, my1, C, plateRopeMat, false);
                Box("Boot Rope", -(C + r), my0, -C, -C, my1, C, plateRopeMat, false);
                Box("Boot Rope", C + r, my0 - r, -r, C + 2f * r, my1 + r, r, plateRopeMat, false);
                return;
            }
            list.Add(PlatePiece(l.ankle, "Boot Board", new Vector3(-0.09f, sy0, -0.0925f), new Vector3(0.09f, sy1, 0.1925f), plateBoardMat, true));
            float bz0 = front - 0.03f;   // (across the toes: over the top, down each side to the sole)
            Rope(-(W + r), top, bz0, W + r, top + r, front);
            Rope(W, sy1, bz0, W + r, top, front);
            Rope(-(W + r), sy1, bz0, -W, top, front);
            float ry0 = 0.0225f, ry1 = 0.0525f;   // (the ring round the ankle: front, back, sides)
            Rope(-(C + r), ry0, C, C + r, ry1, C + r);
            Rope(-(C + r), ry0, -(C + r), C + r, ry1, -C);
            Rope(C, ry0, -C, C + r, ry1, C);
            Rope(-(C + r), ry0, -C, -C, ry1, C);
            float k0 = C + r, k1 = C + 2f * r;   // (the knot, on the outside)
            Rope(o > 0f ? k0 : -k1, ry0 - r, -r, o > 0f ? k1 : -k0, ry1 + r, r);
        }
        // The medium helmet (2026-11-14 02:36, user: "ok lets make a medium wood helmet out of 3 planks"): three boards 2 pixels thick - one over the
        // crown reaching past the other two, one down each side of the head from the crown to the jaw - the face left open; a rope band round them
        // across the brow and the back, a strap over the crown and down each side to it, knotted on the right side. Round the hood (W its sides'
        // outside, T its top) or the bare head
        // (heavy since 2026-11-14 12:51, user: "ok now lets work on heavy by adding to the medium helm with 2 more planks one on the front and one on the
        //  face": the medium helm with a plank across the brow in front, from the crown's front edge down, as wide as the side planks' outsides, and a
        //  plank over the face under it, two eye slits cut in it - the front band and its knot gone, the back band kept)
        const float HelmFoot = -0.0225f;   // (the side planks and the face plank down to the jaw - 2026-11-14 13:03, user: "treim 2  pixels of the bottem"; -0.045 at 13:01, 0.03 before; half a pixel below the hood side's bottom at -0.015, which it flickered against)
        void BuildPlankHelmet(List<Renderer> list, bool hood, bool heavy = false)
        {
            if (head == null) return;
            BoardMats();
            float W = hood ? 0.1125f : 0.095f, T = hood ? 0.255f : 0.24f, F = hood ? 0.1275f : 0.12f, Bk = hood ? -0.1275f : -0.1125f, bt = 0.03f, r = 0.015f;   // (the hood a pixel thinner since 02:59)
            W -= 0.0075f; T -= 0.0075f;   // (the planks half a pixel into the hood - 03:10)
            float S = W + bt, Tt = T + bt, by0 = 0.2025f, by1 = 0.2325f;   // (a half pixel up since 13:01 - its top was the hood hem stitch's)
            void Board(Vector3 a, Vector3 b) => list.Add(PlatePiece(head, "Helm Board", a, b, plateBoardMat, true));
            void Rope(Vector3 a, Vector3 b) => list.Add(PlatePiece(head, "Helm Rope", a, b, plateRopeMat, false));
            Board(new Vector3(-S, T, Bk), new Vector3(S, Tt, F));   // (the crown)
            Board(new Vector3(W, HelmFoot, Bk), new Vector3(S, T, F));   // (the sides)
            Board(new Vector3(-S, HelmFoot, Bk), new Vector3(-W, T, F));
            if (heavy)
            {
                float fy = 0.18f;
                Board(new Vector3(-S, fy, F), new Vector3(S, Tt, F + bt));   // (the brow)
                var fMin = new Vector3(-S, HelmFoot, F); var fMax = new Vector3(S, fy, F + bt);   // (the face: one plank, in pieces round its eye slits)
                void Face(float x0, float y0, float x1, float y1) => list.Add(PlatePiece(head, "Helm Board", new Vector3(x0, y0, F), new Vector3(x1, y1, F + bt), plateBoardMat, true, fMin, fMax));
                Face(-S, HelmFoot, S, EyeY0); Face(-S, EyeY1, S, fy);
                Face(-S, EyeY0, -EyeOut, EyeY1); Face(-EyeIn, EyeY0, EyeIn, EyeY1); Face(EyeOut, EyeY0, S, EyeY1);
                Rope(new Vector3(-W, by0, Bk), new Vector3(W, by1, Bk + r));   // (the band across the back)
                return;
            }
            Rope(new Vector3(-W, by0, F - r), new Vector3(W, by1, F));   // (a band across the brow and one across the back, each from side plank to side plank)   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
            Rope(new Vector3(-W, by0, Bk), new Vector3(W, by1, Bk + r));
            Rope(new Vector3(-0.0225f, by0 - r, F), new Vector3(0.0225f, by1 + r, F + r));   // (the knot, on the brow)
        }
        // The medium chest (2026-11-14 02:40, user: "ok for the chest lets have 5 planks tight together on the chest and lower section"; redone 12:41,
        // user: "for medium lets make the chest plates 3 on upper with on across and on on mid section"): three planks 2 pixels thick standing side
        // by side with no gap over the chest (10, 11 and 10 pixels wide, the middle one highest), half into the tunic; a fourth laid across them in
        // front (the whole chest's width, 6 pixels tall); the fifth across the waist (on the spine, so it bends with him) above the belt. The two
        // chest ropes and one round the waist run from the planks' edges round the sides and back (12:32: not over the planks)
        static readonly float[] ChestPlankX = { -0.2325f, -0.0825f, 0.0825f, 0.2325f };
        static readonly float[] ChestPlankTop = { 0.2775f, 0.2925f, 0.2775f };
        const float ChestPlankFoot = 0.0225f, ChestCrossY0 = 0.12f, ChestCrossY1 = 0.21f, WaistPlankX = 0.195f,   /* (off the trousers' hips' sides at 0.2025 as he bends) */ WaistPlankY0 = 0.0375f, WaistPlankY1 = 0.1575f, WaistRopeY = 0.0825f;
        void BuildChestPlanks(List<Renderer> list, bool tunic, bool heavy = false)
        {
            if (chest == null || spine == null) return;
            BoardMats();
            float W = tunic ? 0.2475f : 0.24f, F = tunic ? 0.1425f : 0.125f, B = -F, r = 0.015f, z0 = F - 0.015f, z1 = z0 + 0.03f;   // (half into the cloth - 03:10)
            float X = ChestPlankX[3];
            for (int k = 0; k < 3; k++)
                list.Add(PlatePiece(chest, "Chest Plank", new Vector3(ChestPlankX[k], ChestPlankFoot, z0), new Vector3(ChestPlankX[k + 1], ChestPlankTop[k], z1), plateBoardMat, true));
            list.Add(PlatePiece(chest, "Chest Plank", new Vector3(-W, ChestCrossY0, z1), new Vector3(W, ChestCrossY1, z1 + 0.03f), plateBoardMat, true));   // (across them, in front)
            // (two planks standing side by side on the upper back, 11 pixels wide each, as tall as the outer front ones, half into the tunic; the chest
            //  ropes' backs stop at them - 2026-11-14 17:43, user: "For the medium chest lets put 2 planks on upper back and 1 on the lower")
            const float BackX = 0.165f;
            list.Add(PlatePiece(chest, "Chest Plank", new Vector3(-BackX, ChestPlankFoot, -z1), new Vector3(0f, ChestPlankTop[0], -z0), plateBoardMat, true));
            list.Add(PlatePiece(chest, "Chest Plank", new Vector3(0f, ChestPlankFoot, -z1), new Vector3(BackX, ChestPlankTop[0], -z0), plateBoardMat, true));
            if (heavy)
            {
                // (heavy: two planks laid over the top of the chest either side of the neck, 7 pixels wide, from the back planks' backs to the front
                //  planks' faces, linking them, half a pixel into the tunic's top (or the bare chest's) - 2026-11-14 18:41, user: "Ok for the chest lest
                //  have add planks on top of the chest linking to ones on the back"; the hood's mantle is hidden under any chest plate)
                float ty = (tunic ? 0.3075f : 0.3f) - 0.0075f;
                list.Add(PlatePiece(chest, "Chest Plank", new Vector3(0.0825f, ty, -z1), new Vector3(0.1875f, ty + 0.03f, z1), plateBoardMat, true));
                list.Add(PlatePiece(chest, "Chest Plank", new Vector3(-0.1875f, ty, -z1), new Vector3(-0.0825f, ty + 0.03f, z1), plateBoardMat, true));
                // (and a plank standing up the middle of the upper chest in front, on the cross plank, from it up past the chest's top to just under the
                //  chin, 10 pixels wide - 18:45, user: "one on the upper front chest that goes up over to the chin")
                list.Add(PlatePiece(chest, "Chest Plank", new Vector3(-0.075f, ChestCrossY1, z1), new Vector3(0.075f, 0.3525f, z1 + 0.03f), plateBoardMat, true));
                // (and a plank laid across the top of the back ones, behind them, the chest's width, 6 pixels tall, level with their tops - 18:48, user:
                //  "Lets add a plank that goes arcross the top of the back ones"; the high rope's back runs under it)
                list.Add(PlatePiece(chest, "Chest Plank", new Vector3(-W, ChestPlankTop[0] - 0.09f, -(z1 + 0.03f)), new Vector3(W, ChestPlankTop[0], -z1), plateBoardMat, true));
            }
            void Rope(Vector3 a, Vector3 b) => list.Add(PlatePiece(chest, "Chest Rope", a, b, plateRopeMat, false));
            for (int k = 0; k < ChestRopeY.Length; k++)
            {
                float y0 = ChestRopeY[k], y1 = y0 + 0.03f;
                Rope(new Vector3(X, y0, F), new Vector3(W + r, y1, F + r));   // (the rope stops where it meets the planks, not over them - 2026-11-14 12:32, user: "lets make the rope cut off when it meets the planks instead of going overthem")
                Rope(new Vector3(-(W + r), y0, F), new Vector3(-X, y1, F + r));
                Rope(new Vector3(W, y0, B), new Vector3(W + r, y1, F));
                Rope(new Vector3(-(W + r), y0, B), new Vector3(-W, y1, F));
                Rope(new Vector3(BackX, y0, B - r), new Vector3(W + r, y1, B));   // (the back, either side of the back planks)
                Rope(new Vector3(-(W + r), y0, B - r), new Vector3(-BackX, y1, B));
            }
            // the waist's: on the tunic's waist (0.42 x 0.27) or the bare one (0.40 x 0.24)
            float Ww = tunic ? 0.21f : 0.2f, Fw = tunic ? 0.135f : 0.12f, Bw = -Fw, w0 = Fw - 0.015f, wy0 = WaistRopeY, wy1 = wy0 + 0.03f, P = WaistPlankX;
            list.Add(PlatePiece(spine, "Chest Plank", new Vector3(-P, WaistPlankY0, w0), new Vector3(P, WaistPlankY1, w0 + 0.03f), plateBoardMat, true));
            list.Add(PlatePiece(spine, "Chest Plank", new Vector3(-P, WaistPlankY0, -(w0 + 0.03f)), new Vector3(P, WaistPlankY1, -w0), plateBoardMat, true));   // (and one across the low back, as the belly's - 17:43)
            void WaistRope(Vector3 a, Vector3 b) => list.Add(PlatePiece(spine, "Chest Rope", a, b, plateRopeMat, false));
            if (heavy)
            {
                // (heavy: a plank on each side of the mid section, half a pixel into the waist, as tall as the belly plank, over its and the low back
                //  plank's ends - the rope's sides gone under them, its front and back running to them: 18:45, user: "Lets also add planks on to the mid
                //  section sides")
                float Wi = Ww - 0.0075f, Ze = Fw + 0.0225f;   // (half a pixel past the belly and low back planks' faces - over the bare waist they reach into it)
                list.Add(PlatePiece(spine, "Chest Plank", new Vector3(Wi, WaistPlankY0, -Ze), new Vector3(Wi + 0.03f, WaistPlankY1, Ze), plateBoardMat, true));
                list.Add(PlatePiece(spine, "Chest Plank", new Vector3(-(Wi + 0.03f), WaistPlankY0, -Ze), new Vector3(-Wi, WaistPlankY1, Ze), plateBoardMat, true));
                if (P < Wi)   // (the bare waist's narrower than the belly plank: no rope shows there)
                {
                    WaistRope(new Vector3(P, wy0, Fw), new Vector3(Wi, wy1, Fw + r));
                    WaistRope(new Vector3(-Wi, wy0, Fw), new Vector3(-P, wy1, Fw + r));
                    WaistRope(new Vector3(P, wy0, Bw - r), new Vector3(Wi, wy1, Bw));
                    WaistRope(new Vector3(-Wi, wy0, Bw - r), new Vector3(-P, wy1, Bw));
                }
                return;
            }
            WaistRope(new Vector3(P, wy0, Fw), new Vector3(Ww + r, wy1, Fw + r));   // (from its ends round the front, the sides, the back)
            WaistRope(new Vector3(-(Ww + r), wy0, Fw), new Vector3(-P, wy1, Fw + r));
            WaistRope(new Vector3(Ww, wy0, Bw), new Vector3(Ww + r, wy1, Fw));
            WaistRope(new Vector3(-(Ww + r), wy0, Bw), new Vector3(-Ww, wy1, Fw));
            WaistRope(new Vector3(P, wy0, Bw - r), new Vector3(Ww + r, wy1, Bw));   // (the back from the low back plank's ends)
            WaistRope(new Vector3(-(Ww + r), wy0, Bw - r), new Vector3(-P, wy1, Bw));
        }
        void BoardMats()
        {
            if (plateRopeMat == null)
            {
                plateRopeMat = mat != null ? new Material(mat) : new Material(Shader.Find("Sprites/Default"));
                plateRopeMat.name = "Crude Plate Rope";
                var tc = CrudeCloth.Cord();
                if (plateRopeMat.HasProperty("_BaseMap")) { plateRopeMat.SetTexture("_BaseMap", tc); plateRopeMat.SetTextureScale("_BaseMap", Vector2.one); plateRopeMat.SetTextureOffset("_BaseMap", Vector2.zero); }
                plateRopeMat.mainTexture = tc;
            }
            // the boards in the Crude Plank's own sheet - the cut log's, pine or birch, as the planks they were made from (2026-11-14 02:18, user:
            // "lets make the planks match the items there made from")
            Material Wood(bool birch)
            {
                var m = mat != null ? new Material(mat) : new Material(Shader.Find("Sprites/Default"));
                m.name = birch ? "Crude Birch Board" : "Crude Board";
                var tb = CrudePlankModel.Texture(birch);
                if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tb); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); }
                m.mainTexture = tb;
                return m;
            }
            if (plateBoardPine == null) plateBoardPine = Wood(false);
            if (plateBoardBirch == null) plateBoardBirch = Wood(true);
            plateBoardMat = plateBirchNow ? plateBoardBirch : plateBoardPine;
        }
        Material plateRopeMat, plateBoardMat, plateBoardPine, plateBoardBirch; bool plateBirchNow;
        // The light mask (2026-11-14 01:48, user: "ok these look teribale lets start with light lets make a mask from a board and roape and go down
        // from there"): a board 12 x 13 cloth pixels and 2 thick over the face, two eye slits 2 pixels wide and 1 tall cut in it, tied on with a
        // rope 2 pixels tall and 1 thick just above the eyes - round the hood (or the bare head), knotted at the back with two ends hanging
        const float MaskX = 0.12f, MaskY0 = 0.03f, MaskY1 = 0.27f,   /* (a pixel up since 03:10 - its top off the thinner hood top's) */   /* (16 x 16 pixels, over the hood's front edges - 2026-11-14 02:26, user: "lets make the chest and mask planks bigger"; 12 x 13 before) */ MaskZ0 = 0.105f, MaskZ1 = 0.135f /* (a pixel back into the hood's front - 03:10; 0.12 .. 0.15 before) */, EyeY0 = 0.135f, EyeY1 = 0.15f, EyeIn = 0.03f, EyeOut = 0.06f,
            MaskRopeY0 = 0.15f, MaskRopeY1 = 0.18f, MaskRope = 0.015f;
        void BuildMask(List<Renderer> list, bool hood)
        {
            if (head == null) return;
            BoardMats();
            // the board (its own grain - CrudePlate.Board, no plank seams or lashing), in pieces round the eye slits, the grain running on from piece to piece (laid by where it is on the head)
            void Board(string name, float x0, float y0, float x1, float y1) => list.Add(PlatePiece(head, name, new Vector3(x0, y0, MaskZ0), new Vector3(x1, y1, MaskZ1), plateBoardMat, true,
                new Vector3(-MaskX, MaskY0, MaskZ0), new Vector3(MaskX, MaskY1, MaskZ1)));   // (one board: its pieces laid as parts of it)
            Board("Mask Board", -MaskX, MaskY0, MaskX, EyeY0);
            Board("Mask Board", -MaskX, EyeY1, MaskX, MaskY1);
            Board("Mask Board", -MaskX, EyeY0, -EyeOut, EyeY1);
            Board("Mask Board", -EyeIn, EyeY0, EyeIn, EyeY1);
            Board("Mask Board", EyeOut, EyeY0, MaskX, EyeY1);
            // the rope: from each edge of the board out past the head's side, back along it, across the back; no two pieces overlapping
            float W = hood ? 0.1125f : 0.095f, B = hood ? -0.12f : -0.105f, r = MaskRope,   /* (the hood a pixel thinner since 02:59) */ y0 = MaskRopeY0, y1 = MaskRopeY1;
            float zf0 = MaskZ0 + 0.0075f, zf1 = zf0 + r;   // (in the middle of the board's edge)
            void Rope(Vector3 a, Vector3 b) => list.Add(PlatePiece(head, "Mask Rope", a, b, plateRopeMat, false));
            bool reach = MaskX < W + r;   // (the board wider than the bare head: its rope runs straight back from the board's back, no bit out from its edge)
            foreach (float sx in new[] { 1f, -1f })
            {
                // (the sides end at the board's back - the hood narrower than the board since 02:59; the bit out past its edge runs from its back forward)
                if (reach) Rope(new Vector3(sx > 0f ? MaskX : -(W + r), y0, MaskZ0), new Vector3(sx > 0f ? W + r : -MaskX, y1, zf1));
                Rope(new Vector3(sx > 0f ? W : -(W + r), y0, B), new Vector3(sx > 0f ? W + r : -W, y1, W < MaskX ? MaskZ0 : zf0));
            }
            Rope(new Vector3(-(W + r), y0, B - r), new Vector3(W + r, y1, B));
            Rope(new Vector3(-0.015f, 0.135f, B - 2f * r), new Vector3(0.015f, 0.195f, B - r));   // (the knot)
            Rope(new Vector3(-0.015f, 0.075f, B - r), new Vector3(0f, 0.135f, B));   // (its two ends, one longer)
            Rope(new Vector3(0f, 0.09f, B - r), new Vector3(0.015f, 0.135f, B));
        }
        // a plain box from min to max on pivot: wood laid by where it is (so the board's pieces run on), or the rope's cord from each face's corner
        Renderer PlatePiece(Transform pivot, string name, Vector3 min, Vector3 max, Material m, bool wood) => PlatePiece(pivot, name, min, max, m, wood, min, max);
        // a board (bMin..bMax - the piece may be only part of it, as the mask's round its eye slits) laid with the Crude Plank's sheet as the plank
        // lays it (CrudePlankModel.UV), a texel to the cloth's pixel: its two broad faces split wood (the front from v 2, the back from v 16), the
        // grain along its longest side; its far long edge bark (u 2.., v 34..), the other split wood (v 28..); its ends end grain (u 36.., v 42..)
        Renderer PlatePiece(Transform pivot, string name, Vector3 min, Vector3 max, Material m, bool wood, Vector3 bMin, Vector3 bMax) => PlatePiece(pivot, name, min, max, m, wood, bMin, bMax, Vector3.zero);
        // (off: added to the piece's points to put them in the board's frame - a plank in two pieces on two pivots, as the medium chest's over the chest and the waist)
        Renderer PlatePiece(Transform pivot, string name, Vector3 min, Vector3 max, Material m, bool wood, Vector3 bMin, Vector3 bMax, Vector3 off)
        {
            Vector3 s = max - min, c = (min + max) * 0.5f;
            var mesh = ClothCube(s, false);
            var vs = mesh.vertices; var ns = mesh.normals; var uv = new Vector2[vs.Length];
            Vector3 B = bMax - bMin;
            int thin = B.x <= B.y && B.x <= B.z ? 0 : B.y <= B.z ? 1 : 2;
            int a1 = thin == 0 ? 1 : 0, a2 = thin == 2 ? 1 : 2;
            int grain = thin != 1 && B.y >= 0.75f * Mathf.Max(B[a1], B[a2]) ? 1 : B[a1] >= B[a2] ? a1 : a2, wid = 3 - thin - grain;   // (up the board when it stands near as tall as it's wide - the arms' and legs' run up the limb)
            float tx = 1f / CrudeCloth.ClothPixel;
            // each board its own cut of the sheet (2026-11-14 02:24, user: "lets make the plank look better on the body": they were all cut from its
            // corner, every board the same) - where in the split wood, the bark and the end grain it starts, from where the board is
            int L = Mathf.RoundToInt(B[grain] * tx), Wd = Mathf.RoundToInt(B[wid] * tx), Th = Mathf.RoundToInt(B[thin] * tx);
            int hs = ((Mathf.RoundToInt(bMin.x * 1000f) * 31 + Mathf.RoundToInt(bMin.y * 1000f) * 17 + Mathf.RoundToInt(bMin.z * 1000f) * 7) % 9973 + 9973) % 9973;
            float fu = hs % Mathf.Max(1, 65 - L), fv = (hs / 7) % Mathf.Max(1, 33 - Wd), bv = (hs / 13) % Mathf.Max(1, 33 - Wd);
            float kv = 34 + (hs / 3) % Mathf.Max(1, 29 - L), eu = 34 + (hs / 5) % Mathf.Max(1, 29 - Wd), ev = 34 + (hs / 11) % Mathf.Max(1, 29 - Th);
            for (int q = 0; q < vs.Length; q++)
            {
                Vector3 p = vs[q] + c + off, nn = ns[q];
                if (!wood)
                {
                    Vector3 pc = vs[q] + s * 0.5f;
                    uv[q] = (Mathf.Abs(nn.x) > 0.5f ? new Vector2(pc.z, pc.y) : Mathf.Abs(nn.y) > 0.5f ? new Vector2(pc.x, pc.z) : new Vector2(pc.x, pc.y)) * CrudeCloth.CordPerUnit;
                    continue;
                }
                int f = Mathf.Abs(nn.x) > 0.5f ? 0 : Mathf.Abs(nn.y) > 0.5f ? 1 : 2;
                float along = (p[grain] - bMin[grain]) * tx, across = (p[wid] - bMin[wid]) * tx, th = (p[thin] - bMin[thin]) * tx;
                Vector2 t;
                if (f == thin) t = new Vector2(fu + along, (nn[f] > 0f ? fv : bv) + across);
                else if (f == wid) t = nn[f] > 0f && Mathf.Abs(p[wid] - bMax[wid]) < 0.0001f ? new Vector2(2f + th, kv + along) : new Vector2(fu + along, 30f - Th + th);
                else t = new Vector2(eu + across, ev + th);
                uv[q] = t / 64f;
            }
            mesh.uv = uv;
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = c;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.receiveShadows = true;
            r.forceRenderingOff = true;
            return r;
        }
        void BuildPlate(int i, ItemKind kind)
        {
            if (plateMat == null)
            {
                plateMat = mat != null ? new Material(mat) : new Material(Shader.Find("Sprites/Default"));
                plateMat.name = "Crude Wooden Plate";
                var t = CrudePlate.Wood();
                if (plateMat.HasProperty("_BaseMap")) { plateMat.SetTexture("_BaseMap", t); plateMat.SetTextureScale("_BaseMap", Vector2.one); plateMat.SetTextureOffset("_BaseMap", Vector2.zero); }
                plateMat.mainTexture = t;
            }
            var list = plateParts[i];
            var wgt = CrudePlate.WeightOf(kind);
            plateBirchNow = (plateUnder[i] & 4) != 0;
            float px = CrudeCloth.ClothPixel, t2 = CrudePlate.Px(wgt) * px;
            // a box grown from a cloth box: by these on each side (-x, +x, -y, +y, -z, +z)
            void Plate(Transform pivot, string name, Vector3 c, Vector3 s, float nx, float xx, float ny, float xy, float nz, float xz)
            {
                if (pivot == null) return;
                var size = new Vector3(s.x + nx + xx, s.y + ny + xy, s.z + nz + xz);
                var centre = new Vector3(c.x + (xx - nx) * 0.5f, c.y + (xy - ny) * 0.5f, c.z + (xz - nz) * 0.5f);
                list.Add(PlateBox(pivot, name, centre, size));
            }
            switch (i)
            {
                case 0:   // the helmet: light, a board mask tied on with rope; medium and heavy, the hood's top, back and sides grown out
                    if (wgt == CrudePlate.Weight.Light) { BuildMask(list, (plateUnder[0] & 1) != 0); break; }
                    if (wgt == CrudePlate.Weight.Medium) { BuildPlankHelmet(list, (plateUnder[0] & 1) != 0); break; }   // (three planks - 02:36)
                    if (wgt == CrudePlate.Weight.Heavy) { BuildPlankHelmet(list, (plateUnder[0] & 1) != 0, true); break; }   // (five: and the brow and the face - 12:51)
                    Plate(head, "Plate Helmet Top", new Vector3(0f, 0.2625f, -0.0075f), new Vector3(0.255f, 0.015f, 0.255f), t2, t2, 0f, t2, t2, t2);   // (from the hood top's top up - 02:59, the hood a pixel thinner)   // (its underside a pixel up, off the hood top's)
                    // (the back and sides a pixel below the hood's, their insides a pixel into the hood's back and sides - so no face lies on one of the hood's)
                    Plate(head, "Plate Helmet Back", new Vector3(0f, 0.1125f, -0.1275f), new Vector3(0.225f, 0.285f, px), 0f, 0f, 0f, 0f, t2, 0f);
                    Plate(head, "Plate Helmet Side", new Vector3(0.12f, 0.1125f, -0.0075f), new Vector3(px, 0.285f, 0.255f), 0f, t2, 0f, 0f, t2, t2);
                    Plate(head, "Plate Helmet Side", new Vector3(-0.12f, 0.1125f, -0.0075f), new Vector3(px, 0.285f, 0.255f), t2, 0f, 0f, 0f, t2, t2);
                    if (wgt != CrudePlate.Weight.Light)   // (a nose guard: a pixel wide, 5 down from the brim, in front of the face)
                        Plate(head, "Plate Helmet Nose", new Vector3(0f, 0.2025f, 0.12f + t2 * 0.5f), new Vector3(px, 0.075f, t2), 0f, 0f, 0f, 0f, 0f, 0f);
                    break;
                case 1:   // the chestplate: light, two boards roped on; medium and heavy, the tunic's chest and a band over its waist, above the belt
                    if (wgt == CrudePlate.Weight.Light) { BuildChestBoards(list, (plateUnder[1] & 1) != 0); break; }
                    if (wgt == CrudePlate.Weight.Medium) { BuildChestPlanks(list, (plateUnder[1] & 1) != 0); break; }   // (five planks - 02:40)
                    if (wgt == CrudePlate.Weight.Heavy) { BuildChestPlanks(list, (plateUnder[1] & 1) != 0, true); break; }   // (heavy: the medium's, and two planks over the top - 18:41)
                    Plate(chest, "Plate Chest", new Vector3(0f, 0.15f, 0f), new Vector3(0.495f, 0.315f, 0.285f), px, px, px, px, t2, t2);
                    Plate(spine, "Plate Chest Waist", new Vector3(0f, 0.0975f, 0f), new Vector3(0.42f, 0.165f, 0.27f), 2f * px, 2f * px, 0f, px, t2, t2);   // (two pixels at the sides, clear of the hanging forearms' guards)
                    break;
                case 2:   // the leg plates: light, half boards roped on; medium and heavy, the thighs and shins, out at front, back and the outside, their inside a pixel in
                    if (wgt == CrudePlate.Weight.Light) { BuildLegBoards(list, (plateUnder[2] & 1) != 0); break; }
                    if (wgt == CrudePlate.Weight.Medium) { BuildLegBoards(list, (plateUnder[2] & 1) != 0, true); break; }   // (five planks - 02:51)
                    if (wgt == CrudePlate.Weight.Heavy) { BuildLegBoards(list, (plateUnder[2] & 1) != 0, true, true); break; }   // (heavy: the medium's, and planks round the shins - 18:31)
                    foreach (var l in new[] { RL, LL })
                    {
                        if (l == null) continue;
                        float o = Mathf.Sign(l.hip.localPosition.x); if (o == 0f) o = l.side > 0f ? -1f : 1f;
                        // (the inside two pixels in, hidden in the leg; the outside out three pixels on the thigh, two on the shin; the thigh's from under the
                        //  trousers' hips to a pixel past the knee, the shin's from the thigh cloth's foot down - so no face lies on the cloth's or another plate's)
                        float ix = -2f * px, ox3 = 3f * px, ox2 = 2f * px;
                        Plate(l.hip, "Plate Thigh", new Vector3(0f, -0.235f, 0f), new Vector3(0.18f, 0.495f, 0.195f), o > 0f ? ix : ox3, o > 0f ? ox3 : ix, px, -0.075f, t2, t2);
                        Plate(l.knee, "Plate Shin", new Vector3(0f, -0.2f, 0f), new Vector3(0.15f, 0.405f, 0.15f), o > 0f ? ix : ox2, o > 0f ? ox2 : ix, -px, -px, t2, t2);
                    }
                    break;
                case 3: case 4:   // a boot: over the foot wrap and its cuff - the left place on his left foot
                    {
                        var l = (i == 3) == (RL != null && RL.side > 0f) ? RL : LL;
                        if (l == null) break;
                        if (wgt == CrudePlate.Weight.Light) { BuildBootBoard(list, l, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0); break; }   // (light: a half board sole roped on)
                        if (wgt == CrudePlate.Weight.Medium) { BuildBootBoard(list, l, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0, true); break; }   // (medium: four planks a foot - 02:55)
                        if (wgt == CrudePlate.Weight.Heavy) { BuildBootBoard(list, l, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0, true, true); break; }   // (heavy: the medium's, a plank across the front, one up each side - 18:23)
                        Plate(l.ankle, "Plate Boot", new Vector3(0f, -0.0275f, 0.05f), new Vector3(0.15f, 0.09f, 0.255f), px, px, px, t2, px, t2);   // (its sole a pixel under the wrap's)
                        Plate(l.ankle, "Plate Boot Cuff", new Vector3(0f, 0.03f, 0f), new Vector3(0.165f, 0.075f, 0.165f), px, px, -px, px, px, px);
                    }
                    break;
                case 5: case 6:   // a pauldron: a cap over the top of the upper arm - the left place on his left
                    {
                        var a = (i == 5) == (R != null && R.side > 0f) ? R : L;
                        if (a == null) break;
                        if (wgt == CrudePlate.Weight.Light) { BuildShoulderBoard(list, a, (plateUnder[i] & 1) != 0); break; }   // (light: a half board roped on)
                        if (wgt == CrudePlate.Weight.Medium) { BuildShoulderBoard(list, a, (plateUnder[i] & 1) != 0, true); break; }   // (medium: half planks on top and in front - 02:48)
                        if (wgt == CrudePlate.Weight.Heavy) { BuildShoulderBoard(list, a, (plateUnder[i] & 1) != 0, true, true); break; }   // (heavy: the medium's, and a third half plank down the outside - 13:07)
                        Plate(a.shoulder, "Plate Pauldron", new Vector3(0f, -0.03f, 0f), new Vector3(0.15f, 0.105f, 0.15f), t2, t2, 0f, t2, t2, t2);
                    }
                    break;
                default:   // a gauntlet: a guard down the lower forearm, and a plate on the back of the hand (away from the thumb, -side x)
                    {
                        var a = (i == 7) == (R != null && R.side > 0f) ? R : L;
                        if (a == null) break;
                        if (wgt == CrudePlate.Weight.Light) { BuildArmBoards(list, a, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0); break; }   // (light: two half boards roped on)
                        if (wgt == CrudePlate.Weight.Medium) { BuildArmBoards(list, a, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0, true); break; }   // (medium: two whole planks, two ties each - 02:45)
                        if (wgt == CrudePlate.Weight.Heavy) { BuildArmBoards(list, a, (plateUnder[i] & 1) != 0, (plateUnder[i] & 2) != 0, true, true); break; }   // (heavy: the medium's, a plank behind the forearm, a half plank on the back of the hand - 13:13)
                        Plate(a.elbow, "Plate Gauntlet", new Vector3(0f, -0.165f, 0f), new Vector3(0.12f, 0.18f, 0.12f), 3f * px, 3f * px, 0f, 0f, t2, t2);   // (three pixels out, clear of the sleeve's sides and the tunic's side seams)
                        float bx = -a.side;
                        Plate(a.wrist, "Plate Gauntlet Hand", new Vector3(bx * (0.0225f + (t2 - px) * 0.5f), -0.045f, 0f), new Vector3(t2 + px, 0.135f, 0.135f), 0f, 0f, 0f, 0f, 0f, 0f);
                    }
                    break;
            }
            foreach (var r in list) if (r != null && mpb != null) r.SetPropertyBlock(mpb);
            ApplyVisibility();
        }
        Renderer PlateBox(Transform pivot, string name, Vector3 centre, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = centre;
            go.AddComponent<MeshFilter>().sharedMesh = ClothCube(size, false);   // (a plain box, its faces' texels the cloth's pixel from each corner)
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = plateMat;
            r.receiveShadows = true;
            r.forceRenderingOff = true;
            return r;
        }
        Renderer ClothBox(Transform pivot, string name, Vector3 centre, Vector3 size, Material use = null)
        {
            if (pivot == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.transform.localPosition = centre;
            var mesh = ClothCube(size, use == null);   // (the stitched weave's raised stitches; the plain, none)
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (mesh.subMeshCount > 1) r.sharedMaterials = new[] { clothMat, clothStitchMat };   // (the raised stitches in the cord - 21:55)
            else r.sharedMaterial = use != null ? use : clothMat;
            r.receiveShadows = true;
            r.forceRenderingOff = true;
            return r;
        }
        // The stitches stand out (2026-11-13 20:54, user: "Lets have the stichets bump out a bit"): on each side face of a stitched box, a little
        // box of string over every dash of the weave's running stitch - its band StitchV0..V1 up each 24-texel tile, dashes 3 texels on, 3 off,
        // from the face's own corner as its UVs run - raised StitchBump off the face, coloured by the stitch's own texel. Not on the tops and
        // bottoms (nor the hood's plain weave).
        const float StitchBump = 0.006f, StitchV0 = 12f / 24f, StitchV1 = 13f / 24f;
        static readonly Vector2 StitchTexel = new Vector2(1.5f / 24f, 12.5f / 24f);
        static Mesh ClothCube(Vector3 s, bool stitched = true)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = s * 0.5f; float k = CrudeCloth.WeavePerUnit;
            var ts = new List<int>();   // (the raised stitches: their own submesh, in the cord - 21:55)
            void Quad(Vector3 a, Vector3 b, Vector3 c2, Vector3 d, Vector3 nrm, Vector2 at0)
            {
                int at = v.Count;
                v.Add(a); v.Add(b); v.Add(c2); v.Add(d);
                CordUVs(uv, a, b, d);
                for (int q = 0; q < 4; q++) n.Add(nrm);
                if (Vector3.Dot(Vector3.Cross(b - a, c2 - a), nrm) >= 0f) { ts.Add(at); ts.Add(at + 1); ts.Add(at + 2); ts.Add(at); ts.Add(at + 2); ts.Add(at + 3); }
                else { ts.Add(at); ts.Add(at + 2); ts.Add(at + 1); ts.Add(at); ts.Add(at + 3); ts.Add(at + 2); }
            }
            void Dash(Vector3 centre, Vector3 a, float la, Vector3 b, float lb, Vector3 nrm, float ln)   // (a raised stitch: its top and four sides)
            {
                Vector3 A = a * la * 0.5f, B = b * lb * 0.5f, N = nrm * ln * 0.5f, o = centre;
                Quad(o + N - A - B, o + N + A - B, o + N + A + B, o + N - A + B, nrm, StitchTexel);
                Quad(o - N + A - B, o + N + A - B, o + N + A + B, o - N + A + B, a, StitchTexel);
                Quad(o - N - A - B, o + N - A - B, o + N - A + B, o - N - A + B, -a, StitchTexel);
                Quad(o - N - A + B, o + N - A + B, o + N + A + B, o - N + A + B, b, StitchTexel);
                Quad(o - N - A - B, o + N - A - B, o + N + A - B, o - N + A - B, -b, StitchTexel);
            }
            void Face(Vector3 nrm, Vector3 u, Vector3 w, float du, float dw)
            {
                if (stitched && nrm.y == 0f)
                {
                    Vector3 corner = Vector3.Scale(nrm, h) - u * du * 0.5f - w * dw * 0.5f;
                    float um = du * k, vm = dw * k;
                    for (float tv = 0f; tv + StitchV1 <= vm; tv += 1f)
                        for (float tu = 0f; tu < um; tu += 1f)
                            for (int j = 0; j < 4; j++)
                            {
                                float u0 = tu + j * 6f / 24f, u1 = Mathf.Min(um, u0 + 3f / 24f);
                                if (u0 >= um - 0.5f / 24f) continue;
                                float uc = (u0 + u1) * 0.5f / k, vc = (tv + (StitchV0 + StitchV1) * 0.5f) / k;
                                Dash(corner + u * uc + w * vc + nrm * StitchBump * 0.5f, u, (u1 - u0) / k, w, (StitchV1 - StitchV0) / k, nrm, StitchBump);
                            }
                }
                int at = v.Count;
                Vector3 c = Vector3.Scale(nrm, h);
                v.Add(c - u * du * 0.5f - w * dw * 0.5f); v.Add(c + u * du * 0.5f - w * dw * 0.5f); v.Add(c + u * du * 0.5f + w * dw * 0.5f); v.Add(c - u * du * 0.5f + w * dw * 0.5f);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(du * k, 0f)); uv.Add(new Vector2(du * k, dw * k)); uv.Add(new Vector2(0f, dw * k));
                for (int q = 0; q < 4; q++) n.Add(nrm);
                if (Vector3.Dot(Vector3.Cross(u, w), nrm) >= 0f) { t.Add(at); t.Add(at + 1); t.Add(at + 2);   // (wound so it faces out - as ShieldModel.Quad)
                    t.Add(at); t.Add(at + 2); t.Add(at + 3); }
                else { t.Add(at); t.Add(at + 2); t.Add(at + 1); t.Add(at); t.Add(at + 3); t.Add(at + 2); }
            }
            Face(Vector3.forward, Vector3.right, Vector3.up, s.x, s.y); Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y); Face(Vector3.left, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z); Face(Vector3.down, Vector3.right, Vector3.forward, s.x, s.z);
            var m = new Mesh { name = "Crude Fiber Cloth" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            if (ts.Count > 0) { m.subMeshCount = 2; m.SetTriangles(t, 0); m.SetTriangles(ts, 1); }
            else m.SetTriangles(t, 0);
            var cols = new Color[v.Count]; for (int q = 0; q < cols.Length; q++) cols[q] = Color.black; m.colors = cols;   // (no fire glow, as the dropped things)
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
        // The hood's hem: dashes of string HoodHemOn long, HoodHemOn apart, HoodHemWide across, raised StitchBump - on the hood's front faces round
        // the face (2026-11-13 21:28, user: "Lets put the hoods stiches on the little space there in on the front face"): down the front edge of each
        // side (x = +-0.109, 0.025 across, y 0 .. 0.24) and along the top's (y = 0.2575, 0.035 tall, x -0.12 .. 0.12), all at z = HoodFront facing forward.
        // (they were on the outer faces, HoodHemIn 0.025 back from the edge, 21:00 - 21:28)
        const float HoodHemOn = 0.045f, HoodHemWide = 0.015f, HoodFront = 0.12f;   /* (a pixel wide since 02:59 - the hood a pixel thick) */   // (3 cloth pixels long, 2 wide - the whole front edge - on the pixel grid, 2026-11-14 01:06, user: "lets make shure the pixels sit even on the faces"; 0.03 x 0.015 at 00:54, 0.04 x 0.02 before)
        static Mesh HoodStitchMesh()
        {
            var d = new List<StitchDash>();
            foreach (float sx in new[] { 1f, -1f })
                for (float y = 0.0225f; y < 0.24f; y += HoodHemOn * 2f)
                    d.Add(new StitchDash(new Vector3(sx * 0.105f, y, HoodFront), Vector3.up, HoodHemOn, Vector3.right, HoodHemWide, Vector3.forward, StitchBump));
            for (float x = -0.09f; x <= 0.091f; x += HoodHemOn * 2f)   // (-0.09, 0, 0.09 since 01:06)
                d.Add(new StitchDash(new Vector3(x, 0.2475f, HoodFront), Vector3.right, HoodHemOn, Vector3.up, HoodHemWide, Vector3.forward, StitchBump));
            return StitchMesh(d, "Crude Fiber Hood Hem");
        }
        // A seam (2026-11-13 21:32): a running stitch straight down a face from top (the middle of the face's top edge) for len, facing nrm -
        // dashes SeamOn long, SeamOn apart, SeamWide across, the first SeamFirst below the top, none closer than SeamEnd to the bottom
        const float SeamOn = 0.03f, SeamWide = 0.015f, SeamFirst = 0.03f, SeamEnd = 0.01f;   // (2 cloth pixels long, 1 wide, the first a pixel below the top - 2026-11-14 00:54, user: "lets make the armor pixels match the belt and back pack pixels sizes"; was 0.04 x 0.02, first at 0.04)
        static Mesh SeamMesh(Vector3 top, float len, Vector3 nrm)
        {
            var d = new List<StitchDash>();
            Vector3 across = Vector3.Cross(Vector3.up, nrm).normalized;
            for (float y = SeamFirst; y + SeamOn * 0.5f <= len - SeamEnd + 0.0001f; y += SeamOn * 2f)
                d.Add(new StitchDash(top + Vector3.down * y, Vector3.up, SeamOn, across, SeamWide, nrm, StitchBump));
            return StitchMesh(d, "Crude Fiber Seam");
        }
        // An X stitch (2026-11-13 21:05): two bars of string crossing at c on a face (u, w along it, nrm out of it), each len long and wide
        // across, along the face's diagonals; the second stands a little higher so it lies over the first where they cross
        const float GloveXLen = 0.075f, GloveXWide = 0.015f, FootXLen = 0.075f, FootXWide = 0.015f,   /* (bars 5 cloth pixels long, 1 wide - 2026-11-14 00:54, user: "lets make the armor pixels match the belt and back pack pixels sizes"; 0.08 x 0.02 from 22:00 - before that 0.012 / 0.016 wide, the foot's 0.085 long) */ FootXZ = 0.13f, XStitchOver = 0.002f;   // (stitches half as raised - 2026-11-13 21:07, user: "Lets make all of the stiches less bumped out": StitchBump 0.012 -> 0.006, this 0.004 -> 0.002)
        static Mesh XStitchMesh(Vector3 c, Vector3 u, Vector3 w, Vector3 nrm, float len, float wide)
        {
            Vector3 a1 = (u + w).normalized, a2 = (u - w).normalized;
            return StitchMesh(new List<StitchDash> {
                new StitchDash(c, a1, len, a2, wide, nrm, StitchBump),
                new StitchDash(c, a2, len, a1, wide, nrm, StitchBump + XStitchOver) }, "Crude Fiber X Stitch");
        }
        // a raised stitch: centred at o on a face, la along a, lb along b, standing bump out along nrm
        struct StitchDash
        {
            public Vector3 o, a, b, nrm; public float la, lb, bump;
            public StitchDash(Vector3 o, Vector3 a, float la, Vector3 b, float lb, Vector3 nrm, float bump) { this.o = o; this.a = a; this.la = la; this.b = b; this.lb = lb; this.nrm = nrm; this.bump = bump; }
        }
        // a piece of stitching on its own (coloured by the stitched weave's string texel)
        Renderer StitchObj(Transform pivot, string name, Mesh m)
        {
            if (pivot == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(pivot, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = clothStitchMat;   // (the cord - 21:55)
            r.receiveShadows = true;
            r.forceRenderingOff = true;
            return r;
        }
        // the cord's UVs on a stitch's face a-b-c-d (a rectangle): its texels CordPerUnit to a unit along a->b and a->d, so the twists keep their
        // size on every stitch (2026-11-13 21:55)
        static void CordUVs(List<Vector2> uv, Vector3 a, Vector3 b, Vector3 d)
        {
            float k = CrudeCloth.CordPerUnit, lu = (b - a).magnitude * k, lv = (d - a).magnitude * k;
            uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(lu, 0f)); uv.Add(new Vector2(lu, lv)); uv.Add(new Vector2(0f, lv));
        }
        static Mesh StitchMesh(List<StitchDash> dashes, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c2, Vector3 d, Vector3 nrm)
            {
                int at = v.Count;
                v.Add(a); v.Add(b); v.Add(c2); v.Add(d);
                CordUVs(uv, a, b, d);
                for (int q = 0; q < 4; q++) n.Add(nrm);
                if (Vector3.Dot(Vector3.Cross(b - a, c2 - a), nrm) >= 0f) { t.Add(at); t.Add(at + 1); t.Add(at + 2); t.Add(at); t.Add(at + 2); t.Add(at + 3); }
                else { t.Add(at); t.Add(at + 2); t.Add(at + 1); t.Add(at); t.Add(at + 3); t.Add(at + 2); }
            }
            void Dash(Vector3 o, Vector3 a, float la, Vector3 b, float lb, Vector3 nrm, float bump)
            {
                Vector3 A = a * la * 0.5f, B = b * lb * 0.5f, N = nrm * bump * 0.5f;
                o += N;
                Quad(o + N - A - B, o + N + A - B, o + N + A + B, o + N - A + B, nrm);
                Quad(o - N + A - B, o + N + A - B, o + N + A + B, o - N + A + B, a);
                Quad(o - N - A - B, o + N - A - B, o + N - A + B, o - N - A + B, -a);
                Quad(o - N - A + B, o + N - A + B, o + N + A + B, o - N + A + B, b);
                Quad(o - N - A - B, o + N - A - B, o + N + A - B, o - N + A - B, -b);
            }
            foreach (var s in dashes) Dash(s.o, s.a, s.la, s.b, s.lb, s.nrm, s.bump);
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            var cols = new Color[v.Count]; for (int q = 0; q < cols.Length; q++) cols[q] = Color.black; m.colors = cols;
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
        bool beltWorn;
        // the belt's boxes as a mesh (x0, y0, z0, x1, y1, z1 in BeltUnits, u0, v0 in the rope's 32 texels, the way it runs), laid as the
        // Player Movement page's ropeGeometry lays the ropes: u along each piece, v across it; on its ends u across, v up (up and down
        // pieces: u along x, v along z) - two texels to a unit
        // the rope's texels to a belt unit: 4/3, so a texel is BeltUnit 0.02 x 3/4 = 0.015 - the worn backpack's (PackWornSize 0.48 / 16 / 2)
        // (2026-11-14 00:21, user: "lets make the rope belt pixles the same sizes as the back packs pixesl"; it was 2, a texel 0.01)
        const float BeltTexels = 1f;   // (a texel to a pixel of the grid above, since 00:29; 4/3 at 00:21, of 0.02 units)
        static Mesh WornBeltMesh()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + 8 < WornBeltBoxes.Length; i += 9)
            {
                var lo = new Vector3(WornBeltBoxes[i], WornBeltBoxes[i + 1], WornBeltBoxes[i + 2]);
                var hi = new Vector3(WornBeltBoxes[i + 3], WornBeltBoxes[i + 4], WornBeltBoxes[i + 5]);
                float u0 = WornBeltBoxes[i + 6], v0 = WornBeltBoxes[i + 7]; int along = (int)WornBeltBoxes[i + 8];
                for (int ax = 0; ax < 3; ax++)
                    for (int sd = 0; sd < 2; sd++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = sd == 1 ? 1f : -1f;
                        int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                        int b = v.Count;
                        for (int c = 0; c < 4; c++)
                        {
                            var p = Vector3.zero;
                            p[ax] = sd == 1 ? hi[ax] : lo[ax];
                            p[a1] = (c == 1 || c == 2) ? hi[a1] : lo[a1];
                            p[a2] = c >= 2 ? hi[a2] : lo[a2];
                            float tu, tv;
                            if (ax == along && along == 1) { tu = u0 + (p.x - lo.x) * BeltTexels; tv = v0 + (p.z - lo.z) * BeltTexels; }
                            else if (ax == along) { int lev = along == 0 ? 2 : 0; tu = u0 + (p[lev] - lo[lev]) * BeltTexels; tv = v0 + (p.y - lo.y) * BeltTexels; }
                            else { int across = 3 - ax - along; tu = u0 + (p[along] + 8f) * BeltTexels; tv = v0 + (p[across] - lo[across]) * BeltTexels; }
                            v.Add(p * BeltUnit); n.Add(nrm); uv.Add(new Vector2(tu / 32f, tv / 32f));
                        }
                        // (wound so the face looks out along its normal)
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow, as the item models)
            var mesh = new Mesh { name = "Worn Rope Belt" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
        // Worn gear made to go with the crude fiber cloth (2026-11-14 00:19, user: "lets try to make them go together teaxter wise"; it had been muted
        // the cloth's way at 00:03, "ok let make the rope belt and back pack match it"): copies of its materials whose textures are recoloured part by
        // part - each part's texels take a tone of the cloth's (CrudeCloth.WeaveTone or CordTone) scaled by how light they are against the part's
        // mean, their light varying as much as the weave's does (CrudeCloth.WeaveVariation) - so each keeps its own pattern in the cloth's colours.
        // Texels in no part are left as they are (the backpack frame's bark, 00:06 - "leave the sticks the way they were"). The dropped things keep
        // their own materials; textures that can't be read are left as they are.
        struct GearPart { public RectInt[] rects; public Color32 tone; public Texture2D pattern; public GearPart(Color32 tone, params RectInt[] rects) { this.tone = tone; this.rects = rects; pattern = null; } public GearPart(Texture2D pattern, params RectInt[] rects) { tone = default; this.rects = rects; this.pattern = pattern; } }   // (pattern: its texels laid over the part instead, tiled from each rect's corner a texel for a texel - 2026-11-14 20:16)
        static readonly Dictionary<Texture, Texture2D> gearTex = new Dictionary<Texture, Texture2D>();
        static Material[] GoWithCloth(Material[] src, params GearPart[] parts)
        {
            if (src == null) return null;
            var o = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var s = src[i];
                if (s == null) continue;
                var m = new Material(s) { name = s.name + " (worn, with the cloth)" };
                Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                if (t == null) t = m.mainTexture;
                var mt = GearTexture(t, parts);
                if (mt != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mt); m.mainTexture = mt; }
                o[i] = m;
            }
            return o;
        }
        // (a part with no rects is the whole texture; rects in Unity's texel rows, bottom up)
        static Texture2D GearTexture(Texture t, GearPart[] parts)
        {
            var t2 = t as Texture2D;
            if (t2 == null || parts == null || parts.Length == 0) return null;
            if (gearTex.TryGetValue(t, out var have)) return have;
            Texture2D outTex = null;
            try
            {
                var px = t2.GetPixels32();
                int w = t2.width;
                var copy = (Color32[])px.Clone();
                foreach (var part in parts)
                {
                    if (part.pattern != null)
                    {
                        // (the body cloth's own weave over the part, texel for texel - the worn backpack's texel is the cloth's pixel: 2026-11-14 20:16, user:
                        //  "The fabric should look the same as the body"; the backpack's own fabric had been recoloured, its coarser pattern kept)
                        Color32[] pp; try { pp = part.pattern.GetPixels32(); } catch { continue; }
                        int pw = part.pattern.width, ph = part.pattern.height;
                        for (int i = 0; i < px.Length; i++)
                        {
                            if (px[i].a == 0) continue;
                            int x = i % w, y = i / w;
                            foreach (var r in part.rects)
                                if (r.Contains(new Vector2Int(x, y))) { copy[i] = pp[((y - r.y) % ph) * pw + (x - r.x) % pw]; break; }
                        }
                        continue;
                    }
                    bool In(int i)
                    {
                        if (part.rects == null || part.rects.Length == 0) return true;
                        var q = new Vector2Int(i % w, i / w);
                        foreach (var r in part.rects) if (r.Contains(q)) return true;
                        return false;
                    }
                    double sl = 0, sl2 = 0; int n = 0;
                    for (int i = 0; i < px.Length; i++) { var c = px[i]; if (c.a == 0 || !In(i)) continue; double l = 0.3 * c.r + 0.59 * c.g + 0.11 * c.b; sl += l; sl2 += l * l; n++; }
                    if (n == 0) continue;
                    double ml = sl / n, sd = System.Math.Sqrt(System.Math.Max(0.0, sl2 / n - ml * ml));
                    float k = ml > 0 && sd > 0 ? Mathf.Min(1f, CrudeCloth.WeaveVariation / (float)(sd / ml)) : 0f;
                    for (int i = 0; i < px.Length; i++)
                    {
                        var c = px[i];
                        if (c.a == 0 || !In(i)) continue;
                        float l = 0.3f * c.r + 0.59f * c.g + 0.11f * c.b, f = ml > 0 ? 1f + ((float)(l / ml) - 1f) * k : 1f;
                        copy[i] = new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(part.tone.r * f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(part.tone.g * f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(part.tone.b * f), 0, 255), c.a);
                    }
                }
                outTex = new Texture2D(t2.width, t2.height, TextureFormat.RGBA32, false) { name = t2.name + " (with the cloth)", filterMode = t2.filterMode, wrapMode = t2.wrapMode };
                outTex.SetPixels32(copy); outTex.Apply(false, false);
            }
            catch (UnityException) { outTex = null; }   // (not readable)
            gearTex[t] = outTex;
            return outTex;
        }
        bool PollBelt()
        {
            var inv = Inventory.Instance;
            var g = inv != null ? inv.Worn(Inventory.Gear.Waist) : default;
            bool w = !g.IsEmpty && g.kind == ItemKind.RopeBelt;
            if (w && beltPart == null && pelvis != null && DroppedItems.LookFor(ItemStack.Of(ItemKind.RopeBelt, 1), out Mesh _, out Material[] bmats))
            {
                var bt = new GameObject("Worn Rope Belt");
                bt.transform.SetParent(pelvis, false);   // (on the hips, riding with them)
                bt.AddComponent<MeshFilter>().sharedMesh = WornBeltMesh();
                var br = bt.AddComponent<MeshRenderer>();
                br.sharedMaterials = GoWithCloth(bmats, new GearPart(CrudeCloth.CordTone));   // (the dropped belt's - the rope's texture - in the cloth's stitch cord tone, 2026-11-14 00:19)
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                br.forceRenderingOff = true;
                if (mpb != null) br.SetPropertyBlock(mpb);
                beltPart = br;
                beltWorn = false;   // (so the change below shows it)
            }
            if (w == beltWorn) return false;
            beltWorn = w;
            return true;
        }

        bool PollRings()
        {
            var inv = Inventory.Instance;
            bool changed = false;
            for (int i = 0; i < ringWorn.Length; i++)
            {
                bool w = inv != null && inv.Worn((Inventory.Gear)(Inventory.FirstRing + i)).kind == ItemKind.Ring && !inv.Worn((Inventory.Gear)(Inventory.FirstRing + i)).IsEmpty;
                if (w != ringWorn[i]) { ringWorn[i] = w; changed = true; }
            }
            return changed;
        }
        bool bodyShadows = true;
        void SetBodyShadows(bool cast)
        {
            if (cast == bodyShadows) return;
            bodyShadows = cast;
            ApplyVisibility();
        }

        // After posing: each held torch's angle. Standing it's upright in the fist (along the wrist's z,
        // which is up with the forearm held out); lying down it stands straight up in the world out of
        // the fist (the fist on its edge), held lower on its stick so its foot stays off the floor.
        // the burning plank's flame burns straight up (2026-10-28 01:17, user: "fix the flame"): held flat, the flame built along the plank
        // stuck out sideways with it - so each frame it's turned upright in the world (facing his way), still at the plank's burning end,
        // and the plank's light kept just above it
        void KeepFlameUp(Arm a)
        {
            if (a.held == null || a.heldKind != ItemKind.BurningPlank) return;
            var fl = a.held.Find("Plank Flame");
            if (fl == null) return;
            fl.rotation = Quaternion.Euler(0f, bodyYaw, 0f);
            var lg = a.held.Find("Plank Fire");
            if (lg != null) lg.position = fl.position + Vector3.up * (0.15f * Scale);
        }

        void OrientHeld(Arm a)
        {
            if (a.held == null || a.heldKind == ItemKind.Block || a.heldKind == ItemKind.RopeFiber || IsRope(a.heldKind) || a.heldKind == ItemKind.WovenFabric || IsUnderArm(a.heldKind) || IsSquare(a.heldKind) || IsGripped(a.heldKind) || ShieldModel.Is(a.heldKind) || HeldCrucibleInArm(a)) return;   // (2026-11-26 20:53, user: "its still messed up" - the crucible tucked in the arm: not a block, so this turned it to the wrist and set it at the torch's grip every frame - in the chest's space, as that's its parent - low at his side and askew; a rock carried the same way is a block and was left alone)   // (a block just rests on the palm; the blade is fixed in the fist)   // (the shield's on its straps on the forearm - ShieldOnArm, ShieldMount - 2026-11-11: this was turning and moving it like a torch)
            Quaternion inHand = a.wrist.rotation * Quaternion.Euler(90f, 0f, 0f);
            Quaternion upright = Quaternion.LookRotation(Quaternion.Euler(0f, bodyYaw, 0f) * Vector3.forward, Vector3.up);
            Quaternion rot = Quaternion.Slerp(inHand, upright, lieHold);
            a.held.rotation = rot;
            // the grip stays round the stick: the holder (the torch's foot) sits back down its own length from it
            Vector3 along = a.wrist.InverseTransformDirection(rot * Vector3.up);
            float up = Mathf.Lerp(TorchGripUp, TorchGripUpLying, lieHold);
            a.held.localPosition = new Vector3(TorchGripAt.x * a.side, TorchGripAt.y, 0f) - along * up;
        }
        const float TorchGripUpLying = 0.03f;

        // The carried torch's light goes where the flame of the lit torch in hand is (the right hand's
        // if both are lit), so its light and shadows come from the torch - but never into a block: if
        // one is between your eyes and the flame (holding it against a wall), it's pulled back toward
        // your eyes to just short of it. With no lit torch shown, it goes back below your eyes.
        void PlaceHeldLight(bool show)
        {
            var torches = Torches.Instance;
            var light = torches != null ? torches.HeldLight : null;
            if (light == null || !light.gameObject.activeInHierarchy) { SetBodyShadows(true); return; }
            Transform from = !show ? null
                : L.heldKind == ItemKind.Torch && L.held != null ? L.held
                : R.heldKind == ItemKind.Torch && R.held != null ? R.held : null;
            if (from == null || pc.head == null) { light.transform.localPosition = new Vector3(0f, -0.15f, 0f); SetBodyShadows(false); return; }
            Vector3 eye = pc.head.position, at = from.TransformPoint(TorchModel.LightAt);
            var world = BlockWorld.Instance;
            if (world != null)
            {
                Vector3 d = at - eye;
                float len = d.magnitude;
                if (len > 1e-4f)
                {
                    d /= len;
                    for (float step = 0.05f; step < len + 0.05f; step += 0.05f)
                    {
                        float along = Mathf.Min(step, len);
                        if (world.IsSolid(Vector3Int.FloorToInt(eye + d * along))) { at = eye + d * Mathf.Max(0f, along - 0.12f); break; }
                    }
                }
            }
            light.transform.position = at;
            SetBodyShadows((at - eye).sqrMagnitude > 0.3f * 0.3f);   // (pulled right back into the head: no body shadows)
            TorchModel.SetSky(from, lastSky);   // (its own light - now right here - left out of its own lighting)
        }

        // The arm holding a torch holds it up in front, forearm out level, the torch standing up in
        // the fist - keeping a little of the walk's swing. (Lying down the crawl has the arms.)
        // Putting a block or a torch down (2026-10-23 02:40, user: "make a block placing and torch placing animation"):
        // the right arm (L - side -1 is his right) reaches out toward where it went - aimed from the shoulder at it
        // (BlockInteractor.PlacedPoint; the shoulder turned back half the elbow's bend so the hand still points at it) -
        // presses it in (the elbow straightening a little: the push) and comes back. A block is quick (0.4 s); a torch is
        // set more carefully (0.6 s), reached for with the elbow softer and held there a moment. The chest turns a little
        // toward it and he leans in if it's low. Followed exactly while it plays (a quick, timed reach). Traced in the
        // preview (placeArmInto, the same): the hand points within 0.4° of the spot at the press.
        struct PlaceTiming { public float reach, set, hold, back, elbow, press; }
        static readonly PlaceTiming PlaceBlockT = new PlaceTiming { reach = 0.12f, set = 0.14f, hold = 0.2f, back = 0.4f, elbow = -0.3f, press = -0.08f };
        static readonly PlaceTiming PlaceTorchT = new PlaceTiming { reach = 0.22f, set = 0.26f, hold = 0.36f, back = 0.6f, elbow = -0.55f, press = -0.3f };
        BlockInteractor placer;
        bool placerLooked;
        float placeW;   // (how far into the reach this frame: LateUpdate follows it exactly)
        static float PlaceWeight(float t, PlaceTiming T) =>
            t < 0f || t > T.back ? 0f : t < T.reach ? Mathf.SmoothStep(0f, 1f, t / T.reach) : t < T.hold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - T.hold) / (T.back - T.hold));
        void PlaceArm()
        {
            placeW = 0f;
            if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; }
            if (placer == null) return;
            // (set down from the tongs: no one-arm reach - both arms on the tongs (HoldPose, TongPlace01), followed exactly - 2026-11-23 17:17)
            if (placer.PlacedTongs) { placeW = TongPlace01(); return; }
            var T = placer.PlacedTorch ? PlaceTorchT : PlaceBlockT;
            float t = Time.time - placer.PlacedAt, w = PlaceWeight(t, T);
            if (w <= 0f) return;
            placeW = w;
            // (a block put down from the left hand - 2026-10-25 - is reached with the left arm, R: the same aim, both shoulders turning
            // the same way; only the wrist's turn palm up is the other way round)
            bool lh = placer.PlacedLeft && !placer.PlacedTorch;
            Arm pa = lh ? R : L;
            Vector3 d = (chest.InverseTransformPoint(placer.PlacedPoint) - pa.shoulder.localPosition).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d);
            float pressed = t >= T.set && t < T.hold ? Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, (t - T.set) / 0.04f)) : t >= T.hold ? 1f - Mathf.SmoothStep(0f, 1f, (t - T.hold) / (T.back - T.hold)) : 0f;
            float e = Mathf.Lerp(T.elbow, T.press, pressed);
            void LP(P k, float v) => tgt[(int)k] += (v - tgt[(int)k]) * w;
            LP(lh ? P.RSx : P.LSx, sx - 0.5f * e); LP(lh ? P.RSz : P.LSz, sz); LP(lh ? P.RSy : P.LSy, 0f); LP(lh ? P.RE : P.LE, e); bool onPalm = pa.heldKind == ItemKind.Block;   // (a block carried on the palm stays on it, palm up, as it's pushed in)
            LP(lh ? P.RWx : P.LWx, placer.PlacedTorch ? 0.2f : onPalm ? 0f : -0.25f); LP(lh ? P.RWy : P.LWy, onPalm ? -1.57f * pa.side : 0f);
            tgt[(int)P.ChestY] += 0.18f * w * Mathf.Clamp(d.x * 2f, -1f, 1f);
            tgt[(int)P.Spine] += 0.12f * w * Mathf.Max(0f, -d.y);
        }

        // Tossing a block off the shoulder into place (2026-11-24 16:40, user: "lets work on a differnt placing animation now" - chose "Toss it into place";
        // blocks ride on the shoulder since 16:20 and the palm's reach left the block up there - BlockInteractor's toss): the arm under it heaves it up and out
        // toward the spot (aimed TossUp of the way's length above it, the elbow straightening from the carry's to TossElbow by the release), the chest turning
        // to it; it's let go at BlockInteractor.TossRelease and the arm settles back by TossBack. Followed exactly while it plays. TossFly flies the block: carried
        // with the hand till it's let go, then on an arc (TossArc of the way high), growing to a whole block and turning square to the world, landing at
        // BlockInteractor.TossLand, when it's put in the world. The Player Movement page's TOSS / tossArmInto / tossFrame
        const float TossLet = 0.08f, TossBack = 0.75f, TossElbow = -0.25f, TossUp = 0.45f, TossArc = 0.3f, TossWx = 0.3f;
        float TossWeight(float t) => t < 0f || t > TossBack ? 0f : t < BlockInteractor.TossRelease ? Mathf.SmoothStep(0f, 1f, t / BlockInteractor.TossRelease)
            : t < BlockInteractor.TossRelease + TossLet ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - BlockInteractor.TossRelease - TossLet) / (TossBack - BlockInteractor.TossRelease - TossLet));
        void TossArm()
        {
            if (placer == null) return;   // (PlaceArm finds it)
            float t = Time.time - placer.TossAt, w = TossWeight(t);
            if (w <= 0f) return;
            placeW = Mathf.Max(placeW, w);
            bool lh = placer.TossLeft;
            Arm pa = lh ? R : L;
            Vector3 d = chest.InverseTransformPoint(placer.TossPoint) - pa.shoulder.localPosition;
            d.y += TossUp * d.magnitude;
            d.Normalize();
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d);
            int ek = (int)(lh ? P.RE : P.LE);
            float e = Mathf.Lerp(tgt[ek], TossElbow, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / BlockInteractor.TossRelease)));
            void LP(P k, float v) => tgt[(int)k] += (v - tgt[(int)k]) * w;
            LP(lh ? P.RSx : P.LSx, sx - 0.5f * e); LP(lh ? P.RSz : P.LSz, sz); LP(lh ? P.RSy : P.LSy, 0f); LP(lh ? P.RE : P.LE, e);
            LP(lh ? P.RWx : P.LWx, TossWx); LP(lh ? P.RWy : P.LWy, 0f);
            pa.slideInTgt *= 1f - w;   // (the shoulder back out as the arm comes off the block)
            tgt[(int)P.ChestY] += 0.18f * w * Mathf.Clamp(d.x * 2f, -1f, 1f);
            tgt[(int)P.Spine] += 0.1f * w;
        }
        GameObject tossGo;
        MeshRenderer tossMr;
        float tossSeen = -9f, tossS0;
        bool tossLet, tossHid;
        Arm tossArm;
        Vector3 tossW0, tossP0, tossRelP, tossC;
        Quaternion tossQ0, tossRelQ, tossEndQ = Quaternion.identity;
        Vector3 tossEndO;
        float tossEndS = 0.995f;
        void TossFly()
        {
            if (placer == null) return;
            float t = Time.time - placer.TossAt;
            if (placer.TossAt > tossSeen)
            {
                // just thrown: the flying block from the one on his shoulder (as the block will stand - a stair turned, a log laid)
                tossSeen = placer.TossAt; tossLet = false; tossArm = placer.TossLeft ? R : L;
                var held = tossArm.held;
                bool moldToss = placer.TossMold && held != null && (held.name == "Carried Mold" || held.name == "Carried Pipe Mold" || held.name == "Carried Crucible");   // (the crucible from the crook of the arm too, landing as Crucibles.BuildMold stands it - 20:20)   // (a clay mold from under the arm, or the Pipe Mold off the shoulder - 18:40)
                var hmf = held != null && (held.name == "Shoulder Block" || moldToss) ? held.GetComponent<MeshFilter>() : null;
                Mesh hm = hmf != null ? hmf.sharedMesh : null;
                if (hm != null)
                {
                    // (2026-11-24 17:45, user: "are the tables scaling to there right size when placed": they were - a table's look is a whole block - but anything
                    //  shorter than a block (a half, the snow sheet) landed with its middle at the cell's, floating; it now lands by its own origin, the cell's
                    //  middle as in the world. A stair flies as it'll stand (its turned look); the rest as held - the dropped look of a furnace or an anvil
                    //  faces 0, so it's turned to its facing as it flies, a quarter turn a step, +z round to +x as FurnaceShape.Turn)
                    var tb = placer.TossBlock;
                    Mesh fm = null; Material[] fmats = null;
                    if (tb == null || !tb.stair || !DroppedItems.LookFor(ItemStack.OfBlock(tb, 1), out fm, out fmats) || fm == null) { fm = hm; fmats = held.GetComponent<MeshRenderer>().sharedMaterials; }
                    tossEndQ = tb != null && (tb.furnace || tb.anvil) ? Quaternion.Euler(0f, 90f * (tb.facing & 3), 0f) : Quaternion.identity;
                    tossEndO = placer.TossPoint;
                    if (moldToss)
                    {
                        // (a mold lands as Crucibles.BuildMold sets it: at its true size, turned its quarter turns, its foot on the block's top in the middle of its
                        //  quarters - the Pipe Mold stood up on end as it's set down; it flies as held)
                        fm = hm; fmats = held.GetComponent<MeshRenderer>().sharedMaterials;
                        tossEndQ = Quaternion.Euler(0f, 90f * (placer.TossMoldTurn & 3), 0f);
                        tossEndO = placer.TossPoint + Vector3.up * (-hm.bounds.min.y * 0.995f);
                    }
                    if (tossGo == null) { tossGo = new GameObject("Tossed Block"); tossGo.AddComponent<MeshFilter>(); tossMr = tossGo.AddComponent<MeshRenderer>(); tossMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
                    if (tossTorchModel != null) { Destroy(tossTorchModel); tossTorchModel = null; }
                    tossGo.GetComponent<MeshFilter>().sharedMesh = fm;
                    tossMr.sharedMaterials = fmats;
                    tossC = fm.bounds.center;
                    tossP0 = held.TransformPoint(hm.bounds.center); tossQ0 = held.rotation; tossS0 = Mathf.Abs(held.lossyScale.x) * Mathf.Max(hm.bounds.size.x, Mathf.Max(hm.bounds.size.y, hm.bounds.size.z)) / Mathf.Max(0.0001f, Mathf.Max(fm.bounds.size.x, Mathf.Max(fm.bounds.size.y, fm.bounds.size.z)));
                    tossW0 = tossArm.wrist.position;
                    tossEndS = 0.995f;
                }
                else if (held != null && !placer.TossMold && TossAnyLook(held)) hm = tossGo.GetComponent<MeshFilter>().sharedMesh ?? (tossTorchModel != null ? Mesh0 : null);
                else if (tossGo != null) tossGo.SetActive(false);
                if (hm == null) { tossArm = null; return; }
            }
            if (tossArm == null || tossGo == null) return;
            bool flying = t >= 0f && t < BlockInteractor.TossLand + 0.1f && shown;
            if (!flying)
            {
                if (tossGo.activeSelf) tossGo.SetActive(false);
                if (tossHid) { tossHid = false; foreach (var r in tossArm.heldParts) if (r != null) r.forceRenderingOff = !shown; }
                return;
            }
            if (!tossGo.activeSelf) tossGo.SetActive(true);
            // the one on his shoulder is the one thrown: hidden till it's landed (then the next, if there's more)
            bool hide = t < BlockInteractor.TossLand;
            if (hide != tossHid) { tossHid = hide; foreach (var r in tossArm.heldParts) if (r != null) r.forceRenderingOff = hide || !shown; }
            Vector3 at; Quaternion q; float sc;
            if (t < BlockInteractor.TossRelease) { at = tossP0 + (tossArm.wrist.position - tossW0); q = tossQ0; sc = tossS0; }   // (carried up with the hand)
            else
            {
                if (!tossLet) { tossLet = true; tossRelP = tossP0 + (tossArm.wrist.position - tossW0); tossRelQ = tossQ0; }
                float u = Mathf.Clamp01((t - BlockInteractor.TossRelease) / (BlockInteractor.TossLand - BlockInteractor.TossRelease)), su = Mathf.SmoothStep(0f, 1f, u);
                var endC = tossEndO + tossEndQ * (tossC * tossEndS);   // (where its middle is once it's down: its origin on the cell's middle)
                at = Vector3.Lerp(tossRelP, endC, u) + Vector3.up * (TossArc * Vector3.Distance(tossRelP, endC) * 4f * u * (1f - u));
                q = Quaternion.Slerp(tossRelQ, tossEndQ, su);
                sc = Mathf.Lerp(tossS0, tossEndS, su);   // (a whole block - a hair under, so it doesn't flicker against the placed one for the frames it waits)
            }
            tossGo.transform.SetPositionAndRotation(at - q * (tossC * sc), q);
            tossGo.transform.localScale = Vector3.one * sc;
            tossMr.SetPropertyBlock(mpb);
        }

        // (2026-11-26 21:04, user: "i like the throwing things to place them lets do that for all placible items": anything else put in the world - a block
        //  held on the palm, a pane, a plant, a web, spikes, a campfire, a torch, a tree seed - tossed the same way from the hand it's in. It flies as its
        //  world look - a block's whole-block look, landing on the cell's middle; a thing's dropped look at its dropped size, on its foot (placer.TossFoot)
        //  or its middle - from where the thing in the hand is, at its size there (the hand's own copy of that look, if it is one, followed exactly; else
        //  from the middle of all that's in the hand), turning to stand square to the world as it flies)
        bool TossAnyLook(Transform held)
        {
            var tb = placer.TossBlock;
            if (tossTorchModel != null) { Destroy(tossTorchModel); tossTorchModel = null; }
            if (tb == null && placer.TossThing && placer.TossTorch && TossTorchLook(held)) return true;
            Mesh fm; Material[] fmats; float dropS = 1f;
            if (tb != null) { if (!DroppedItems.LookFor(ItemStack.OfBlock(tb, 1), out fm, out fmats) || fm == null) return false; }
            else if (!placer.TossThing || !DroppedItems.LookFor(placer.TossStack, out fm, out fmats, out dropS, out _) || fm == null) return false;
            if (tossGo == null) { tossGo = new GameObject("Tossed Block"); tossGo.AddComponent<MeshFilter>(); tossMr = tossGo.AddComponent<MeshRenderer>(); tossMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            tossGo.GetComponent<MeshFilter>().sharedMesh = fm;
            tossMr.sharedMaterials = fmats;
            tossC = fm.bounds.center;
            float fBig = Mathf.Max(0.0001f, Mathf.Max(fm.bounds.size.x, Mathf.Max(fm.bounds.size.y, fm.bounds.size.z)));
            var hmf = held.GetComponent<MeshFilter>();
            if (hmf != null && hmf.sharedMesh == fm)
            {
                tossP0 = held.TransformPoint(fm.bounds.center); tossQ0 = held.rotation; tossS0 = Mathf.Abs(held.lossyScale.x);
            }
            else
            {
                bool any = false; Bounds wb = new Bounds(held.position, Vector3.zero);
                foreach (var r in tossArm.heldParts) if (r != null) { if (!any) { wb = r.bounds; any = true; } else wb.Encapsulate(r.bounds); }
                tossP0 = wb.center; tossQ0 = held.rotation;
                tossS0 = (any ? Mathf.Max(wb.size.x, Mathf.Max(wb.size.y, wb.size.z)) : 0.1f) / fBig;
            }
            tossEndQ = tb != null && (tb.furnace || tb.anvil) ? Quaternion.Euler(0f, 90f * (tb.facing & 3), 0f) : Quaternion.Euler(0f, tb != null ? 0f : bodyYaw, 0f);
            tossEndS = tb != null ? 0.995f : dropS;
            tossEndO = placer.TossPoint + (tb == null && placer.TossFoot ? Vector3.up * (-fm.bounds.min.y * tossEndS) : Vector3.zero);
            tossW0 = tossArm.wrist.position;
            return true;
        }

        // (2026-11-27 22:27, user: "Torches look funky when thrown to place": a torch flew as its dropped look - lying, at a dropped thing's size, turned to
        //  his facing - and popped into the torch on the wall as it landed. Now it flies as the torch itself (TorchModel, lit or not, its handle, as the one in
        //  his fist), from just where it is in the hand at its held size, turning and growing to just how Torches.Place stands it: upright on a block's top, or
        //  leaning 22 degrees out from a wall with its foot set into the stone - so the placed one appears exactly where it lands)
        GameObject tossTorchModel;
        static Mesh mesh0; static Mesh Mesh0 => mesh0 != null ? mesh0 : (mesh0 = new Mesh { name = "none" });   // (a stand-in so the toss goes on with the torch flying as tossGo's child)
        bool TossTorchLook(Transform held)
        {
            var st = placer.TossStack;
            if (st.IsEmpty || !(st.kind == ItemKind.Torch || st.kind == ItemKind.UnlitTorch || st.kind == ItemKind.BurntTorch)) return false;
            if (tossGo == null) { tossGo = new GameObject("Tossed Block"); tossGo.AddComponent<MeshFilter>(); tossMr = tossGo.AddComponent<MeshRenderer>(); tossMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            tossGo.GetComponent<MeshFilter>().sharedMesh = null;   // (nothing of its own: the torch is its child)
            tossGo.transform.localScale = Vector3.one;
            tossTorchModel = new GameObject("Tossed Torch");
            tossTorchModel.transform.SetParent(tossGo.transform, false);
            TorchModel.Build(tossTorchModel.transform, lastSky, st.kind == ItemKind.Torch, st.kind == ItemKind.UnlitTorch, Durability.HandleLook(st), st.kind == ItemKind.BurntTorch);
            tossC = Vector3.zero;   // (flown by its foot, as the held one's holder and the placed one's object both are)
            tossP0 = held.position; tossQ0 = held.rotation; tossS0 = Mathf.Abs(held.lossyScale.x);
            var c = placer.TossTorchCell; Vector3 n = placer.TossTorchNormal;
            if (placer.TossTorchNormal.y > 0) { tossEndO = new Vector3(c.x + 0.5f, c.y, c.z + 0.5f); tossEndQ = Quaternion.identity; }
            else { tossEndO = new Vector3(c.x + 0.5f, c.y + 0.04f, c.z + 0.5f) - n * 0.495f; tossEndQ = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, n)); }
            tossEndS = 1f;
            tossW0 = tossArm.wrist.position;
            return true;
        }

        // Lighting something with the torch (2026-10-26, user: "let's do a lighting something with a torch animation" - the Player Movement
        // page's Lighting a torch - then "let's put ... lighting with torch animation in the game"): a lit torch right-clicked at an unlit
        // torch or a pale slime (BlockInteractor.LitAt / LitPoint). The right arm (L) reaches the torch out to it - slower and softer than
        // putting one down - holds the flame to it, working it round in small circles, and draws back; the chest turns toward it, he leans in
        // if it's low and tips his head down to watch. Aimed below the spot and in by where the torch stands up out of the fist, so the flame
        // itself meets it (traced in the preview: within 4 cm, the flame over the torch's head). Followed exactly while it plays.
        const float LightReach = 0.4f, LightHold = 1.5f, LightBack = 2.0f, LightElbow = -0.5f, LightWx = 0.4f;
        static readonly Vector3 LightAimOff = new Vector3(-0.043f, -0.28f, -0.035f);   // (in the chest's space; x times the arm's side)
        static readonly float[] LightPlank = { 0.6f, 0.1f, 0.03f, -1.8f, 1.0f }, LightPlankLeft = { 0.27f, 0.4f, 0.26f, -0.86f, -0.08f };   // (drop, back, across, elbow, wrist x)
        static readonly float[] LightLeftArm = { -1.4f, 0.65f, -0.4f, 1.12f };   // (the torch in his left hand held up in front of him: shoulder x, z (times side), elbow, wrist x)
        void LightArm()
        {
            if (placer == null) return;   // (PlaceArm finds it)
            float t = Time.time - placer.LitAt;
            float w = t < 0f || t > LightBack ? 0f : t < LightReach ? Mathf.SmoothStep(0f, 1f, t / LightReach) : t < LightHold ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - LightHold) / (LightBack - LightHold));
            if (w <= 0f) return;
            placeW = Mathf.Max(placeW, w);
            // (2026-11-27 00:01, user: "lets alow for lighting thing with the left hand": lit with the fire in his left hand (BlockInteractor.LitWithLeft), the left
            //  arm (R) reaches it out the same way, mirrored - the aim's x times its side)
            bool withLeft = placer.LitWithLeft && R.held != null;
            Arm pa = withLeft ? R : L;
            P kSx = withLeft ? P.RSx : P.LSx, kSy = withLeft ? P.RSy : P.LSy, kSz = withLeft ? P.RSz : P.LSz, kE = withLeft ? P.RE : P.LE, kWx = withLeft ? P.RWx : P.LWx, kWy = withLeft ? P.RWy : P.LWy;
            // with the burning plank (2026-10-28 01:09, user: "do a lighting things with the burning plank" - the preview's lightPlank /
            // lightPlankLeft): its flame stands much further out of the fist than a torch's, so the arm's drawn in, the plank tipped, and the
            // aim set off the head - a placed torch (LightPlank), or the torch in his own left hand (LightPlankLeft), which he holds up in
            // front of him (LightLeftArm on the other arm) while the flame's brought to its head. Found by tracing in the preview: within 0.3
            // cm and 2 cm mid-hold. (x along the chest times the side; drop below the head; back toward him)
            bool plank = pa.heldKind == ItemKind.BurningPlank, left = !withLeft && plank && placer.LitLeft && R.held != null;
            float[] pq = left ? LightPlankLeft : LightPlank;   // drop, back, across, elbow, wrist x
            Vector3 litAt = left ? R.held.TransformPoint(new Vector3(0f, 0.3f, 0f)) : placer.LitPoint;   // (the left torch's head, where it is now)
            Vector3 aimOff = plank ? new Vector3((LightAimOff.x + pq[2]) * pa.side, -pq[0], LightAimOff.z - pq[1]) : new Vector3(LightAimOff.x * pa.side, LightAimOff.y, LightAimOff.z);
            Vector3 at = chest.InverseTransformPoint(litAt) + aimOff;
            Vector3 d = (at - pa.shoulder.localPosition).normalized;
            // coaxing it: small circles while it's held (eased in and out over the hold)
            float held = t > LightReach && t < LightHold ? Mathf.Sin(Mathf.PI * (t - LightReach) / (LightHold - LightReach)) : 0f, ph = (t - LightReach) * 9f;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)) + 0.035f * held * Mathf.Cos(ph);
            float sx = AimSx(d) + 0.035f * held * Mathf.Sin(ph);
            float e = plank ? pq[3] : LightElbow;
            void LP(P k, float v) => tgt[(int)k] += (v - tgt[(int)k]) * w;
            LP(kSx, sx - 0.5f * e); LP(kSz, sz); LP(kSy, 0f); LP(kE, e); LP(kWx, plank ? pq[4] : LightWx); LP(kWy, 0f);
            if (left) { LP(P.RSx, LightLeftArm[0]); LP(P.RSz, LightLeftArm[1] * R.side); LP(P.RSy, 0f); LP(P.RE, LightLeftArm[2]); LP(P.RWx, LightLeftArm[3]); LP(P.RWy, 0f); }
            tgt[(int)P.ChestY] += 0.18f * w * Mathf.Clamp(d.x * 2f, -1f, 1f);
            tgt[(int)P.Spine] += 0.12f * w * Mathf.Max(0f, -d.y);
            tgt[(int)P.HeadX] += 0.12f * w;   // (watching the flame)
        }

        // Reaching out to grab (2026-10-25 02:09 in the preview - the Player Movement page's "Reach out and grab", grabAt/grabInto -
        // and in the game 20:05, user: "for picking up rocks, sticks and flints let's use the reach out and grab animation"): picking
        // something up (BlockInteractor.GrabAt) stretches the right arm (L) straight out ahead at chest height with the hand open
        // (GrabReach), closes it (GrabClose), draws it back in, in line with the shoulder (GrabPull), holds it a moment (GrabHold) and
        // lets go back to rest (GrabBack). He leans into the reach - the right shoulder brought forward, a little bend, the head down
        // a touch and turned to the hand. Aimed from the shoulder as PlaceArm. The preview's points are mirrored across x (the
        // preview is right-handed, so his right is -x there; here it's +x). Not lying down, climbing or hanging.
        const float GrabReach = 0.45f, GrabClose = 0.6f, GrabPull = 1.05f, GrabHold = 1.3f, GrabBack = 1.7f;
        static readonly Vector3 GrabAtPt = new Vector3(0.26f, 1.3f, 0.66f), GrabPullPt = new Vector3(0.3f, 1.2f, 0.36f);   // (model units from his feet)
        float grabStart = -9f, grabSeen = -9f, grabW, pickU; bool grabFist;
        // the reach angled to what's grabbed (2026-10-27, user: "lets make grab animation respect the height of the thing being
        // picked up by angling down or up"): the straight arm swung about the shoulder, in the plane of its usual reach, to point at
        // BlockInteractor.GrabTarget's height - down to GrabPitchDown below level, up to GrabPitchUp above. Reaching down he bends
        // over into it (GrabBendDown on the spine) and looks down at it; reaching up, he looks up.
        const float GrabPitchDown = 1.2f, GrabPitchUp = 1.0f, GrabBendDown = 0.45f, GrabLookDown = 0.4f, GrabLookUp = 0.3f;
        void Grab(bool can)
        {
            grabW = 0f; grabFist = false;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            if (placer == null) return;
            if (RoastArm(can)) { pickU = 0f; return; }   // (a skewer held over the fire: the roast, not the grab)
            if (Lift(can)) { pickU = 0f; return; }   // (a full crate lifted in both arms, not the one-armed grab - 2026-11-08 22:45)
            // (a new grab starts it again - unless it's still reaching for the last. One that ends a held pickup starts at the
            // closing of the hand: the arm is out already)
            if (placer.GrabAt > grabSeen && Time.time - placer.GrabAt < 0.1f && Time.time - grabStart > GrabClose)
            { grabSeen = placer.GrabAt; grabStart = placer.GrabAt - (placer.GrabReached ? GrabReach : 0f); }
            float t = Time.time - grabStart;
            // holding Right Mouse to pick something up (2026-10-26: 3 s, BlockInteractor.PickHoldSeconds): the arm reaches out
            // over the whole hold, the hand open; let go early and it eases back
            float held = placer.PickHeld;
            pickU = held > 0f ? Mathf.Clamp01(held / BlockInteractor.PickHoldSeconds) : Mathf.MoveTowards(pickU, 0f, Time.deltaTime / 0.35f);
            bool timed = t >= 0f && t <= GrabBack;
            if (!can || (!timed && pickU <= 0f)) return;
            Vector3 reach = GrabAtPt; float down = 0f, up = 0f;
            if (placer.HasGrabTarget)
            {
                Vector3 S = root.InverseTransformPoint(L.shoulder.position), T = root.InverseTransformPoint(placer.GrabTarget), A = GrabAtPt - S;
                float ah = new Vector2(A.x, A.z).magnitude, th = new Vector2(T.x - S.x, T.z - S.z).magnitude;
                float pitch0 = Mathf.Atan2(A.y, ah);   // (the usual reach's own pitch: a touch below level)
                float pitch = Mathf.Clamp(Mathf.Atan2(T.y - S.y, Mathf.Max(th, 0.05f)), -GrabPitchDown, GrabPitchUp);
                Vector3 hz = new Vector3(A.x, 0f, A.z) / Mathf.Max(ah, 0.0001f);
                reach = S + (hz * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * A.magnitude;
                down = Mathf.Clamp01((pitch0 - pitch) / (GrabPitchDown + pitch0));
                up = Mathf.Clamp01((pitch - pitch0) / (GrabPitchUp - pitch0));
            }
            Vector3 pt; float e, w, lean;
            if (!timed) { float u = Mathf.SmoothStep(0f, 1f, pickU); pt = reach; e = -1.3f + 1.18f * u; w = u; lean = u; }
            else if (t < GrabReach) { float u = Mathf.SmoothStep(0f, 1f, t / GrabReach); pt = reach; e = -1.3f + 1.18f * u; w = u; lean = u; }
            else if (t < GrabClose) { pt = reach; e = -0.12f; w = 1f; lean = 1f; grabFist = true; }
            else if (t < GrabPull) { float u = Mathf.SmoothStep(0f, 1f, (t - GrabClose) / (GrabPull - GrabClose)); pt = Vector3.Lerp(reach, GrabPullPt, u); e = -0.12f - 1.68f * u; w = 1f; lean = 1f - u; grabFist = true; }
            else if (t < GrabHold) { pt = GrabPullPt; e = -1.8f; w = 1f; lean = 0f; grabFist = true; }
            else { float u = Mathf.SmoothStep(0f, 1f, (t - GrabHold) / (GrabBack - GrabHold)); pt = GrabPullPt; e = -1.8f; w = 1f - u; lean = 0f; }
            if (w <= 0f) return;
            grabW = w;
            Vector3 sh = L.shoulder.localPosition, d = (chest.InverseTransformPoint(root.TransformPoint(pt)) - sh).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d);
            float side = sh.x >= 0f ? 1f : -1f;
            void LP(P c, float v) => tgt[(int)c] += (v - tgt[(int)c]) * w;
            LP(P.LSx, sx - 0.5f * e); LP(P.LSz, sz); LP(P.LSy, 0f); LP(P.LE, e); LP(P.LWx, 0f); LP(P.LWy, -1.5f);   // (the hand on its edge, thumb up, to close round it)
            tgt[(int)P.ChestY] -= w * 0.18f * lean * side;
            tgt[(int)P.Spine] += w * (0.08f + GrabBendDown * down) * lean;   // (bent over into a low reach)
            tgt[(int)P.HeadX] += w * (0.12f + (GrabLookDown * down - GrabLookUp * up) * lean);   // (looking down at it, or up)
            tgt[(int)P.HeadY] += w * 0.15f * lean * side;
        }

        // Lifting a full crate (2026-11-08 22:45, user: "Lets make it so u can pick up crates when full but needs both hands empty and we will do a
        // special animation for it"): Right Mouse held on a crate with things in it, both hands empty (BlockInteractor.HoldPick what 11, for
        // BlockInteractor.LiftSeconds). Over the hold he bends down over it and both arms reach to its sides, hands on edge, palms in (LiftLow);
        // when it comes up (BlockInteractor.LiftAt) he straightens and both arms draw it up to his chest, elbows bent (LiftUp), hold it there a
        // moment (LiftHold), and let it go back to rest (LiftBack). The two arms mirror each other across him. Not lying down, climbing or hanging.
        // (2026-11-09: the reach is CrateHands at DownLow, and the box comes up into his arms in CrateDown - LiftLow / LiftChest gone)
        const float LiftBack = 0.45f;
        float liftU, liftSeen = -9f, liftStart = -9f;

        // Setting a carried full crate down, and taking it up into the arms (crude-box-carry.md; 2026-11-09 01:25, user: "the box growing
        // and shrinking is weird lets just pick it up and set it down and dont bend down to much"). The box stays the one size; its middle goes
        // between where it's carried (CarriedBoxAt, on the chest) and DownLow - in front of him below the waist - and both hands stay on its
        // sides (CrateHands), palms in, with a little bend of the back (DownBend). (2026-11-09: these weren't in the file - written back.)
        //  - set down (BlockInteractor.DownAt): lowered over DownSeconds, then put in the world (DownPlaced); the hands let go and ease back
        //    over DownBack. If it couldn't go down, it's lifted back up over UpSeconds.
        //  - taken up (BlockInteractor.LiftAt, and in his hands): raised from DownLow into the carry over UpSeconds.
        const float DownBack = 0.45f, DownBend = 0.35f, DownEIn = -1.3f, DownEOut = -0.35f, UpSeconds = 0.55f;
        static readonly Vector3 DownLow = new Vector3(0f, 0.9f, 0.45f);   // (the box's middle set down from: model units from his feet)

        // both hands on the sides of a box whose middle is at mid (model units from his feet), elbows at e; bend 0..1 of DownBend
        void CrateHands(Vector3 mid, float e, float w, float bend)
        {
            if (w <= 0f) return;
            foreach (var a in arms)
            {
                var pt = mid + new Vector3(-a.side * (carryHalf + 0.02f), 0f, 0f);   // (side +1 is at -x)
                if (a.side > 0f) LiftArm(a, pt, e, w, P.RSx, P.RSz, P.RSy, P.RE, P.RWx, P.RWy, 1.5f * a.side);
                else LiftArm(a, pt, e, w, P.LSx, P.LSz, P.LSy, P.LE, P.LWx, P.LWy, 1.5f * a.side);   // (hands on edge, palms in)
            }
            tgt[(int)P.Spine] += w * DownBend * bend;
            tgt[(int)P.HeadX] += w * 0.15f * bend;   // (looking down at it)
        }

        void CrateDown(bool can)
        {
            float now = Time.time;
            if (CarryingBox)
            {
                float tD = now - placer.DownAt, tL = now - placer.LiftAt, u = 0f;
                if (tD >= 0f && tD < BlockInteractor.DownSeconds) u = Mathf.SmoothStep(0f, 1f, tD / BlockInteractor.DownSeconds);   // (lowering it)
                else if (tD >= BlockInteractor.DownSeconds && tD < BlockInteractor.DownSeconds + UpSeconds && placer.DownPlaced < placer.DownAt)
                    u = 1f - Mathf.SmoothStep(0f, 1f, (tD - BlockInteractor.DownSeconds) / UpSeconds);                               // (it couldn't go down: back up)
                else if (tL >= 0f && tL < UpSeconds) u = 1f - Mathf.SmoothStep(0f, 1f, tL / UpSeconds);                              // (just taken up: into his arms)
                if (!can) u = 0f;
                var carry = root.InverseTransformPoint(chest.TransformPoint(CarriedBoxAt));
                var mid = Vector3.Lerp(carry, DownLow, u);
                if (L.held != null) L.held.localPosition = chest.InverseTransformPoint(root.TransformPoint(mid)) - carryMid * CarriedBoxSize;   // (its middle there)
                if (u > 0f) CrateHands(mid, Mathf.Lerp(DownEIn, DownEOut, u), u, u);
                return;
            }
            // put down: he lets go, and his hands ease back from its sides
            float tP = now - placer.DownPlaced;
            if (can && tP >= 0f && tP < DownBack)
            {
                float w = 1f - Mathf.SmoothStep(0f, 1f, tP / DownBack);
                CrateHands(DownLow, DownEOut, w, w);
            }
        }
        bool Lift(bool can)
        {
            // (2026-11-09 01:25: reaches down to the box's sides where it's set down from (DownLow), with the same little bend - not right
            // down to the floor; once it's up, CrateDown lifts it into his arms - or, if it didn't land in his hands, the arms just ease back)
            bool holding = placer.PickWhat == 11 && placer.PickHeld > 0f;
            liftU = holding ? Mathf.Clamp01(placer.PickHeld / BlockInteractor.LiftSeconds) : Mathf.MoveTowards(liftU, 0f, Time.deltaTime / 0.3f);
            if (placer.LiftAt > liftSeen) { liftSeen = placer.LiftAt; liftStart = placer.LiftAt; }
            float t = Time.time - liftStart;
            bool after = t >= 0f && t < LiftBack;
            if (!can) return false;
            if (after && CarryingBox) return true;   // (CrateDown has it)
            float w = after ? 1f - Mathf.SmoothStep(0f, 1f, t / LiftBack) : Mathf.SmoothStep(0f, 1f, liftU);
            if (w <= 0f) return false;
            CrateHands(DownLow, DownEOut, w, 1f);
            return true;
        }
        // one arm aimed at a point (model units from his feet), as Grab aims the right
        void LiftArm(Arm a, Vector3 pt, float e, float w, P sxk, P szk, P syk, P ek, P wxk, P wyk, float wy)
        {
            Vector3 sh = a.shoulder.localPosition, d = (chest.InverseTransformPoint(root.TransformPoint(pt)) - sh).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d);
            void LP(P c, float v) => tgt[(int)c] += (v - tgt[(int)c]) * w;
            LP(sxk, sx - 0.5f * e); LP(szk, sz); LP(syk, 0f); LP(ek, e); LP(wxk, 0f); LP(wyk, wy);
        }

        // Roasting the skewer (2026-10-30, user: "lets do a player holding meat and a sharp stick animation" - chose "the loaded skewer"; the
        // Player Movement page's "Roasting over the fire", roastArmInto): Right Mouse held on a lit campfire with raw meat on the stick
        // (BlockInteractor.HoldPick what 7, for Skewer.CookSeconds). The right arm (L) reaches the stick out over the flames as the hold starts
        // (RoastReach), the stick sliding forward in the fist so he holds it by its back end (RoastSlide), and he bends forward over the fire
        // (lean) and holds the meat there till it's cooked or he lets go, then draws it back (RoastBack). (01:20, user: "dont rotate the
        // stick": it was turned about its own length while held - no more.) Aimed at BlockInteractor.RoastAt (over the fire's middle, RoastUp above
        // its floor) brought RoastNear of a block in toward him, then moved by Roast's offsets so the meat itself lands there - found by
        // tracing the meat onto it in the preview (within 2 cm: the fire's cell in front of him, him close up to it). Further off, the arm
        // just points the stick at it.
        const float RoastReach = 0.5f, RoastBack = 0.45f, RoastNear = 0.15f, RoastSlide = 0.06f;   // (slide 0.06 since 01:31: the meat on the tip reaches further; was 0.15)
        static readonly float[] Roast = { 0.34f, -0.34f, 0.12f, -0.3f, 1.32f, 0.31f };   // (refitted 01:31 for the meat on the tip - within 1 cm)   // drop, back, across (blocks; across times the side), elbow, wrist x, lean
        float roastU; Vector3 roastGoal; Transform roastHeld;
        bool RoastArm(bool can)
        {
            bool on = can && placer.PickWhat == 7 && placer.PickHeld > 0f;
            roastU = on ? Mathf.MoveTowards(roastU, 1f, Time.deltaTime / RoastReach) : Mathf.MoveTowards(roastU, 0f, Time.deltaTime / RoastBack);
            if (roastU <= 0f)
            {
                if (roastHeld != null) { roastHeld.localPosition = Vector3.zero; roastHeld = null; }
                return false;
            }
            float w = Mathf.SmoothStep(0f, 1f, roastU);
            Arm pa = L;
            // the stick slid forward in the fist, along its length (the hand's forward axis)
            if (pa.held != null && pa.held.name == "Held Stick")
            {
                pa.held.localPosition = Vector3.forward * (RoastSlide * w);
                if (roastHeld != null && roastHeld != pa.held) roastHeld.localPosition = Vector3.zero;
                roastHeld = pa.held;
            }
            if (on) roastGoal = placer.RoastAt;   // (drawing back, the last spot)
            Vector3 goal = roastGoal, toward = new Vector3(root.position.x - goal.x, 0f, root.position.z - goal.z);
            if (toward.sqrMagnitude > 0.0001f) goal += toward.normalized * RoastNear;
            float blk = 1f / Mathf.Max(0.01f, root.lossyScale.y);   // (a block in the model's own units)
            Vector3 at = root.InverseTransformPoint(goal) + new Vector3(Roast[2] * pa.side, -Roast[0], -Roast[1]) * blk;
            Vector3 d = (chest.InverseTransformPoint(root.TransformPoint(at)) - pa.shoulder.localPosition).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d), e = Roast[3];
            void LP(P k, float v) => tgt[(int)k] += (v - tgt[(int)k]) * w;
            LP(P.LSx, sx - 0.5f * e); LP(P.LSz, sz); LP(P.LSy, 0f); LP(P.LE, e); LP(P.LWx, Roast[4]); LP(P.LWy, 0f);
            tgt[(int)P.ChestY] += 0.18f * w * Mathf.Clamp(d.x * 2f, -1f, 1f);
            tgt[(int)P.Spine] += 0.12f * w * Mathf.Max(0f, -d.y) + Roast[5] * w;   // (bent forward over the fire, reaching)
            tgt[(int)P.HeadX] += 0.18f * w;   // (watching the meat in the flames)
            return true;
        }

        // Punching (2026-10-23 02:50, user: "lets add punching"; 02:52 "make it more of a swing"): a left click
        // (BlockInteractor.PunchAt) - or holding it down to break a block by hand (HandBreaking: a blow every PunchFor) -
        // swings the right arm (L) overhand: raised up, back and out to the side with the elbow bent and the chest turned
        // away (to PunchWind), swept down through what's aimed at in an arc (BlockInteractor.AimPoint; aimed from the
        // shoulder as PlaceArm), the arm straightening as it passes it (PunchHit), carrying on down and across in front of
        // the body (PunchFollow) with the chest turned into it, and back (PunchFor). An empty hand clenches into a fist. A
        // blow within PunchMinGap of the last is let go (the test pickaxe digs faster). Not lying down, climbing, pulling
        // up or hanging. Traced in the preview (punchInto, the same): the hand passes within 2 deg of the spot at the hit.
        const float PunchWind = 0.12f, PunchHit = 0.22f, PunchFollow = 0.3f, PunchFor = 0.48f, PunchMinGap = 0.25f;
        // the swing's keys, relative to the aim: shoulder x, shoulder z (x the shoulder's side: + out, - across), elbow
        const float HeavyReadyPull = 0.12f, HeavyReadyShake = 0.06f;   // (a heavy ready: the arm drawn this much further, shaking this hard - 2026-11-12)
        // a heavy swing's wind-up (2026-11-11, user: "ok lets do a heavy swing done by holding down the the attack/tool use button"; BlockInteractor.Heavy01 / HeavyAt): the shoulder further up and back, further out, the elbow folded more; the
        // chest's turn HeavyTwist times as far
        static readonly Vector3 HeavyWind = new Vector3(-1.6f, 0.6f, -1.5f);
        const float HeavyTwist = 1.6f, ToolLetGoFade = 0.15f;
        static readonly Vector3 SwingWind = new Vector3(-1.15f, 0.4f, -1.1f), SwingHit = new Vector3(0f, 0f, -0.2f), SwingFollow = new Vector3(0.65f, -0.45f, -0.5f);
        float punchStart = -9f, punchW, punchDrawn; bool punchPoke;
        void Punch(float dt, bool can)
        {
            punchW = 0f;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            if (placer != null && can)
            {
                if (placer.LetGo01 > 0f && Time.time - placer.PunchAt < 0.1f && placer.PunchAt > punchStart) { punchStart = placer.PunchAt; punchDrawn = placer.LetGo01; punchPoke = L.heldKind == ItemKind.ScrapSword; if (punchPoke) swordPokeAt = placer.PunchAt; }   // (let go drawn back: always swung, from there - the sword's jabbed instead, Poke: 2026-11-27 20:12)
                else if (placer.PunchAt > punchStart + PunchMinGap && Time.time - placer.PunchAt < 0.1f) { punchStart = placer.PunchAt; punchDrawn = 0f; punchPoke = false; }
                else if (placer.HandBreaking && Time.time - punchStart > PunchFor) { punchStart = Time.time; punchDrawn = 0f; }   // (breaking by hand: blow after blow)
            }
            float t = Time.time - punchStart, rise = PunchWind * 0.6f;
            if (punchPoke && L.heldKind != ItemKind.ScrapSword) punchPoke = false;
            if (punchPoke) t = -1f;   // (the sword's heavy at something living: Poke jabs it, not this swing)
            float drawn = punchDrawn;   // (let go drawn back - 1 a heavy: the swing from the drawn-back wind-up, the chest turned further)
            float w = !can || t < 0f || t > PunchFor ? 0f : t < rise && drawn <= 0f ? Mathf.SmoothStep(0f, 1f, t / rise) : t < PunchFollow ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (t - PunchFollow) / (PunchFor - PunchFollow));
            // a blow held back (heavy swings (2026-11-11, user: "ok lets do a heavy swing done by holding down the the attack/tool use button"; BlockInteractor.Heavy01 / HeavyAt)): the arm drawn up and back past the swing's wind-up
            // (HeavyWind) as the button is held, the chest turned further away, a little shake once it's full - let go, the swing comes from there
            float draw = placer != null && can && !PokeTool && !Chiselling && (w <= 0f || t > PunchFollow) ? Mathf.SmoothStep(0f, 1f, placer.Heavy01) : 0f;   // (the knife and shovel draw back their own way - Poke)
            if (draw > 0f) { w = Mathf.SmoothStep(0f, 1f, placer.Heavy01 * 3f); t = 0f; drawn = draw; }   // (up into the wind-up over the first third, then drawn further)
            else if (placer != null && can && !PokeTool && !Chiselling && (w <= 0f || t > PunchFollow) && Time.time - placer.ToolLetGoAt < ToolLetGoFade && placer.LetGo01 > 0f)
            {   // (a tool's blow let go: the drawn-back arm handed over to the tool's own swing - Chop, Dig, Cut - over ToolLetGoFade)
                draw = Mathf.SmoothStep(0f, 1f, placer.LetGo01); drawn = draw; t = 0f;
                w = Mathf.SmoothStep(0f, 1f, placer.LetGo01 * 3f) * (1f - (Time.time - placer.ToolLetGoAt) / ToolLetGoFade);
            }
            if (combatW <= 0f) L.fist = Mathf.MoveTowards(L.fist, (w > 0f && L.heldKind == ItemKind.Empty) || grabFist ? 1f : 0f, dt * 12f);   // (or closed on what's grabbed)   // (fighting clenches it itself)
            if (w <= 0f || placer == null) return;
            punchW = w;
            // where in the swing: wound up -> the hit (quickening) -> followed through (slowing)
            Vector3 k; float o;
            Vector3 wind = Vector3.Lerp(SwingWind, HeavyWind, drawn);
            if (draw > 0f) { k = Vector3.Lerp(SwingWind, HeavyWind, draw); if (placer.Heavy01 >= 1f) k.x += -HeavyReadyPull + HeavyReadyShake * Mathf.Sin(Time.time * 40f); o = 0f; }   // (full: straining)   // (full, plainer since 2026-11-12 15:39, user: "Ok heavy attaks a clunky to use": drawn a little further back and shaking harder - HeavyReadyPull, HeavyReadyShake; was a 0.03 shake)
            else if (t < PunchWind) { k = wind; o = 0f; }
            else if (t < PunchHit) { float u = Mathf.SmoothStep(0f, 1f, (t - PunchWind) / (PunchHit - PunchWind)); k = Vector3.Lerp(wind, SwingHit, u); o = 0.6f * u; }
            else if (t < PunchFollow) { float u = (t - PunchHit) / (PunchFollow - PunchHit), ez = 1f - (1f - u) * (1f - u); k = Vector3.Lerp(SwingHit, SwingFollow, ez); o = 0.6f + 0.4f * u; }
            else { k = SwingFollow; o = 1f; }
            Vector3 sh = L.shoulder.localPosition, d = (chest.InverseTransformPoint(placer.AimPoint) - sh).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = AimSx(d);
            float side = sh.x >= 0f ? 1f : -1f;   // (which side of the chest the shoulder is on)
            float e = k.z;
            void LP(P c, float v) => tgt[(int)c] += (v - tgt[(int)c]) * w;
            LP(P.LSx, sx - 0.5f * e + k.x); LP(P.LSz, sz + k.y * side); LP(P.LSy, 0f); LP(P.LE, e); LP(P.LWx, -0.15f); LP(P.LWy, 0f);
            float hv = Mathf.Lerp(1f, HeavyTwist, drawn);
            tgt[(int)P.ChestY] += w * (0.2f - 0.55f * o) * side * hv;   // (turned away winding up, into it on the follow-through - further, a heavy)
            tgt[(int)P.Spine] += w * 0.1f * o;
            L.slideTgt += (PunchSlide * o - L.slideTgt) * w;   // (the shoulder rolled forward through the swing - 03:21)
            tgt[(int)P.HeadX] += w * -0.05f * o;
        }

        // Blocking (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose Right Mouse held, a crude wooden shield; Combat.Guarding): Right Mouse held raises the guard, eased in over GuardIn and
        // down over GuardOut, held still walking or not. With the Crude Shield the arm it's strapped to comes up across in front, the shield's
        // face forward a little tilted up (ShieldGuard - the Player Movement page's SHIELD_GUARD, fitted there: its middle 0.2 to its side, at
        // the bottom of the chest, 0.21 out; its face 24 degrees up from forward) - with a tool or weapon in the right hand the tool's held
        // level across his front at the chest (ToolGuard - the page's TOOL_GUARD: the fist at the middle of the chest, 0.4 out, the tool
        // pointing across). Each blow taken (Combat.GuardHitAt) jolts the guard back a moment (GuardJolt). Keys as the holds: shoulder x, y,
        // z, elbow, wrist x, wrist y - ToolGuard as the page's right arm (y, z and the wrist's y times the arm's side), ShieldGuard as its left.
        static readonly float[] ShieldGuard = { -0.454f, -1.298f, 0.164f, -1.312f, 0.142f, 0.293f }   /* (raised 0.11 and out 0.06 - its middle 0.04 above the bottom of the chest, 0.29 out; the face 34 degrees up - 2026-11-11 21:11, user: "For blocking lets raise the arm up some and push it out alittle") */, ToolGuard = { -0.349f, 1.583f, -0.923f, -1.313f, 1.135f, -0.203f };
        static readonly Vector3 ShieldOnArm = new Vector3(0.065f, -0.2f, 0f);   // (lowered 0.06 down the forearm, toward the wrist - 2026-11-11 21:09, user: "Ok lets lower the shield on the arm some")
        const float ShieldSize = 1f, GuardIn = 0.12f, GuardOut = 0.2f, GuardJolt = 0.25f;
        float guardW; bool guardWithShield;
        // The guard's hit box (2026-11-12 01:13, user: "lets just make it a hit box and adjust its sizes"): a blow is blocked when the attack's own box (the paw's, the jaws', the rat's - Combat.ParryWith) meets
        // it while the guard's up (Combat.GuardCut) - no cone now. A shield's box rides on the shield, in its space (its middle across and up, from
        // GuardBoxBack behind its back to the rest in front, so the arm behind it's inside): each size its own, a little bigger than the shield.
        // A tool's rides on the guarding hand, square to the body, wide along the tool held across. Sizes in the model's units (the Player
        // Movement page's GUARD_BOX - the same numbers).
        public static readonly Vector3 SmallGuardBox = new Vector3(0.45f, 0.5f, 0.4f), MediumGuardBox = new Vector3(0.6f, 0.65f, 0.4f),
            LargeGuardBox = new Vector3(0.8f, 0.95f, 0.4f), ToolGuardBox = new Vector3(0.75f, 0.3f, 0.3f);
        const float GuardBoxBack = 0.12f;
        public static Vector3 GuardBoxSize(ItemKind shield) => shield == ItemKind.SmallCrudeShield ? SmallGuardBox : shield == ItemKind.LargeCrudeShield ? LargeGuardBox : MediumGuardBox;
        /// <summary>The guard's hit box (the unit cube under it), and whether the guard's up: a shield's whenever one's held, a tool's only
        /// while guarding with it; false with neither.</summary>
        public bool GuardBox(out Matrix4x4 box, out bool up)
        {
            box = default; up = guardW >= 0.5f;
            Arm s = ShieldModel.Is(R.heldKind) && R.held != null ? R : ShieldModel.Is(L.heldKind) && L.held != null ? L : null;
            if (s != null && (guardWithShield || guardW <= 0f))
            {
                var size = GuardBoxSize(s.heldKind);
                box = s.held.localToWorldMatrix * Matrix4x4.TRS(new Vector3(0f, 0f, size.z * 0.5f - GuardBoxBack), Quaternion.identity, size);
                return true;
            }
            if (guardW > 0f && !guardWithShield && L.wrist != null)
            {
                box = Matrix4x4.TRS(L.wrist.position, Quaternion.Euler(0f, bodyYaw, 0f), ToolGuardBox * Scale);
                return true;
            }
            return false;
        }
        void GuardPose(float dt, bool can)
        {
            var c = Combat.Instance;
            bool on = can && c != null && c.Guarding;
            if (on) guardWithShield = c.GuardShield;
            guardW = Mathf.MoveTowards(guardW, on ? 1f : 0f, dt / (on ? GuardIn : GuardOut));
            if (guardW <= 0f) { ShieldMount(R, 0f); ShieldMount(L, 0f); return; }
            float w = Mathf.SmoothStep(0f, 1f, guardW);
            float jt = c != null ? Mathf.Clamp01(1f - (Time.time - c.GuardHitAt) / GuardJolt) : 0f; jt *= jt;
            Arm a; float[] k; float m;   // (m: the page's left arm's keys mirrored onto the right's)
            if (guardWithShield) { a = ShieldModel.Is(R.heldKind) || !ShieldModel.Is(L.heldKind) ? R : L; k = ShieldGuard; m = -1f; }
            else { a = L; k = ToolGuard; m = 1f; }
            // (the bash - Combat.BashAt, left click while guarding: the guard shoved straight out - BashShield / BashTool added to the arm's keys,
            //  the chest leaning in, the shield slid out on its straps - 2026-11-16 17:36, user: "lets make a bash/push from blocking"; the page's BASH)
            bashB = c != null ? BashAmt(Time.time - c.BashAt) : 0f;
            if (bashB > 0f) { var d = guardWithShield ? BashShield : BashTool; var kk = new float[6]; for (int i = 0; i < 6; i++) kk[i] = k[i] + (i < 4 ? d[i] * bashB : 0f); k = kk; }
            bool r = a == R;
            void LP(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LP(r ? P.RSx : P.LSx, k[0] + 0.18f * jt);   // (jolted back by a blow)
            LP(r ? P.RSy : P.LSy, m * k[1] * a.side);
            LP(r ? P.RSz : P.LSz, m * k[2] * a.side);
            LP(r ? P.RE : P.LE, k[3]);
            LP(r ? P.RWx : P.LWx, k[4]);
            LP(r ? P.RWy : P.LWy, m * k[5] * a.side);
            a.slideTgt += (BashReach * bashB - a.slideTgt) * w;   // (the shoulder driven out with the bash - 03:21)
            a.slideInTgt += (0f - a.slideInTgt) * w;
            tgt[(int)P.Spine] -= 0.06f * jt * w;
            tgt[(int)P.Spine] += BashSpine * bashB * w;
            ShieldMount(R, guardWithShield && a == R ? w : 0f); ShieldMount(L, guardWithShield && a == L ? w : 0f);
        }
        // the bash's shove (the page's BASH): out over BashOut, held BashHold, back over BashBack; added to the guard's shoulder x, y, z and elbow -
        // the shield's fitted (the page's bashfit.js) to keep its face square as it goes out, the raised arm can't drive it far, so it's slid out
        // BashSlide on its straps besides; the chest leaning in BashSpine
        // (2026-11-19 02:27, user: "ok lets make the shove harder" - chose: looks harder, the shove's distance as it was: snapped out quicker
        // (BashOut 0.06, was 0.09), fastest at the start - eased out, a cube - and past full stretch by BashOver, settling back over the hold
        // (BashHold 0.1 - still out at Combat.BashLands 0.09); the chest thrown in twice as far (BashSpine 0.24, was 0.12), the tool driven 20%
        // further, the shield slid out further on its straps (BashSlide 0.12, was 0.08))
        const float BashOut = 0.06f, BashHold = 0.1f, BashBack = 0.28f, BashSpine = 0.24f, BashSlide = 0.12f, BashOver = 0.12f;
        static readonly float[] BashShield = { -0.3f, 0f, -0.2f, 0.2f }, BashTool = { -0.5f, 0f, 0f, 0.5f };
        float bashB;
        // (2026-11-19 03:21, user: "ok lets use that more to make the animations look better and apply that were needed" - the shoulder slide,
        // forward and a little in, as the combat blows and blocks have: the punch through its swing (PunchSlide), the poke's jab (PokeSlide),
        // the bash going out (BashReach), the axe's chop and the hammer's blow as he bends into them (BlowSlide, by how far into its bend
        // most - KeysBlow, KBend01), the shovel's scoop the same (DigSlide). Not the hammer and chisel or the tongs - a shoulder slid there would carry
        // the hammer off the butt or the jaws off what they hold)
        const float PunchSlide = 0.1f, PokeSlide = 0.12f, BashReach = 0.1f, BlowSlide = 0.1f, DigSlide = 0.08f;
        // (how far into its bend a key set is at spine v: 0 at its first key's, 1 at its most)
        static float KBend01(float[][] K, float v) { float b = K[0][5], m = b + 0.001f; foreach (var k in K) if (k.Length > 5 && k[5] > m) m = k[5]; return Mathf.Clamp01((v - b) / (m - b)); }
        static float BashAmt(float t)
        {
            if (t < 0f) return 0f;
            if (t < BashOut) { float u = 1f - t / BashOut; return (1f + BashOver) * (1f - u * u * u); }
            t -= BashOut; if (t < BashHold) return 1f + BashOver * (1f - Mathf.SmoothStep(0f, 1f, t / BashHold));
            t -= BashHold; if (t < BashBack) return 1f - Mathf.SmoothStep(0f, 1f, t / BashBack);
            return 0f;
        }
        // Guarding, the shield turns on its straps to face flat forward, square to his chest (2026-11-11 21:15, user: "Lets try to keep it
        // flat facing forward") - fixed to the forearm, the raised arm would tip its face up. ShieldGuardMount is its turn in the forearm's
        // space with ShieldGuard's arm (the page's SHIELD_GUARD_Q, for its left arm - this R arm's; the L arm's is it mirrored back).
        static readonly Quaternion ShieldGuardMount = new Quaternion(0.6449f, -0.5749f, -0.1912f, 0.4659f);
        // ...and slid straight back toward him (in the chest's space), down onto the forearm - turned flat it stood off the arm at the elbow end
        // (2026-11-11 22:56, user: "Go back i meant just the shield so its closer to the arm" - the arm's tuck from 21:41 undone); the forearm
        // and fist stay inside the planks (the page's SHIELD_GUARD_BACK)
        const float ShieldGuardBack = 0.06f;
        void ShieldMount(Arm a, float w)
        {
            if (a.held == null || !ShieldModel.Is(a.heldKind)) return;
            // (one way on the forearm, blocking or not - 2026-11-12 00:59, user: "lets make sure shields sit one way and dont rotate between block
            //  and not", "lets just rotate it to the right once on the on the left arm animation": a quarter turn right, its planks across the
            //  arm - the turn onto the front while blocking, ShieldGuardMount and ShieldGuardBack, no longer used; w ignored)
            // (blocking as it was again - turned flat to the front and slid onto the arm, from the new resting angle - 2026-11-12 01:01, user:
            //  "ok only go back on the blocking animation i like that one")
            var rest = ShieldMountOn(a);
            var up = a.side > 0f ? ShieldGuardMount : new Quaternion(ShieldGuardMount.x, -ShieldGuardMount.y, -ShieldGuardMount.z, ShieldGuardMount.w);
            a.held.localRotation = w <= 0f ? rest : Quaternion.Slerp(rest, up, w);
            var at = new Vector3(-a.side * ShieldOnArm.x, ShieldOnArm.y, ShieldOnArm.z);
            a.held.localPosition = w <= 0f ? at : at + up * new Vector3(0f, 0f, (-ShieldGuardBack + BashSlide * bashB) * w);   // (slid out with the bash)
        }
        // the page's SHIELD_MOUNT_Q (its left arm - this R arm's, mirrored; the L arm's it mirrored back): the face out from the arm's outer side,
        // a quarter turn right from its top toward the elbow
        static readonly Quaternion ShieldMountR = new Quaternion(0.5f, -0.5f, -0.5f, 0.5f);   // (the other quarter turn since 2026-11-12 01:25, user: "when i use the sheild block it does a full spin and looks wierd": (-0.5, -0.5, 0.5, 0.5) was 168 degrees from the blocking turn, this is 40 - its top toward the front)
        static Quaternion ShieldMountOn(Arm a) => a.side > 0f ? ShieldMountR : new Quaternion(ShieldMountR.x, -ShieldMountR.y, -ShieldMountR.z, ShieldMountR.w);

        // Two kinds of swing (2026-11-11, user: "Ok lets simplafy the swings in to catagorys 2 for now over head axe pick and poke knife shover"): the overhead - the axe and the scrap pick (Chop, the chopchop blow),
        // a bare hand or anything else (Punch) - and the poke, for the flint knife and the shovel (Poke, here; it takes over from Cut and Dig,
        // kept below unused). Each blow BlockInteractor swings (CutAt / DigAt) the arm is drawn back - the hand down by his hip, the elbow
        // folded, the chest turned away (PokeWind) - and jabbed straight out at what he's aiming at (BlockInteractor.AimPoint, aimed from the
        // shoulder as the punch is), the arm straightening as it gets there at the tool's landing (knife 0.13 s, shovel 0.2), the tool laid
        // forward along the forearm (PokeWx), the chest turned into it and leaning in a little; held a moment (PokeHold) and drawn back to the
        // hold by the tool's next (knife 0.3, shovel 0.6). Held for a heavy (BlockInteractor.Heavy01) the hand is drawn further back
        // (HeavyPokeWind) and the chest turned further, straining once it's full; let go, the jab comes from there.
        static readonly Vector3 PokeWind = new Vector3(0.6f, 0.15f, -1.9f), PokeHit = new Vector3(0f, 0f, -0.1f), HeavyPokeWind = new Vector3(0.95f, 0.3f, -2.2f);
        const float PokeDraw = 0.06f, PokeHold = 0.06f, PokeWx = 1.5f, PokeTwist = 0.3f, PokeLean = 0.12f;
        // (2026-11-29 22:13, user: "Lets look at all the knife poke there way to fast": the knife's own, slower - drawn back over KnifePokeDraw (was PokeDraw),
        //  the jab landing at BlockInteractor's KnifeLand 0.25 (was 0.13), held KnifePokeHold, a poke every KnifeEvery 0.55 (was 0.3); standing, heavy and lying down alike)
        const float KnifePokeDraw = 0.12f, KnifePokeHold = 0.1f, KnifePokeLand = 0.25f, KnifePokeEvery = 0.55f;
        // (22:20, user: "The shoulder moves to much": the knife's shoulder kept nearer still - slid out with the jab KnifePokeSlide (was PokeSlide 0.12), the
        //  chest turned KnifePokeTwist each way (was PokeTwist 0.3); the page's POKE_TOOL.knife slide / twist)
        const float KnifePokeSlide = 0.04f, KnifePokeTwist = 0.1f;
        // (2026-11-29 21:38, user: "Ok now lets do knife swing when prone": lying on his front the poke is drawn back as he'd push up off the floor - the
        //  elbow out to his side on the floor, the fist on the floor just ahead of the shoulder, the knife pointing ahead and a touch in (PokeWindProne,
        //  from the aim as PokeWind is; the upper arm turned PokeProneSy, near the lying hold's) - and jabbed straight out ahead along the floor at
        //  what he's aiming at; no chest turn or lean. Held for a heavy, the elbow drawn further out and back (HeavyPokeWindProne). The page's
        //  POKE_WIND_PRONE / HEAVY_POKE_WIND_PRONE / POKE_PRONE_SY. The knife, the shovel and the sword's heavy poke alike.)
        // (22:36, user: "Ok lets redo the prone heavy poke" - "Like the reguler poke just a little charge up": the heavy drawn only a touch past the tap's wind -
        //  the fist 2.4 cm further back, the elbow folded a little more - and the ready strain halved lying down (PokeProneStrain). Both refitted with the
        //  shoulder where it sits drawing back (the first fit had it slid down, which left the knife's tip under the floor). Was tap (1.13, 1.4, -1.95),
        //  heavy (1.35, 1.5, -2.3).)
        static readonly Vector3 PokeWindProne = new Vector3(0.69f, 1.66f, -1.886f), HeavyPokeWindProne = new Vector3(0.41f, 1.66f, -2.159f);
        const float PokeProneStrain = 0.5f;
        const float PokeProneSy = -0.25f;
        // (2026-11-27 20:12, user: "Ok lets make its heavy a poke": the Iron Scrap Sword's heavy - held back as the knife's is (drawn down by his hip, the chest
        //  turned away, straining when full) and let go as a jab straight out at what he's aiming at, the blade laid forward along the forearm. Its tap is still
        //  the axe's chop (Chop); a blow let go drawn back (BlockInteractor.LetGo01, from the ChopAt it strikes at) is the poke (swordPoke / swordPokeAt))
        bool PokeTool => L.heldKind == ItemKind.FlintKnife || (L.heldKind == ItemKind.Shovel || L.heldKind == ItemKind.ScrapShovel) || L.heldKind == ItemKind.ScrapSword;
        const float SwordPokeLand = 0.16f, SwordPokeEvery = 0.55f;
        bool swordPoke; float swordPokeAt = -9f;
        float pokeStart = -9f, pokeDrawn;
        void Poke(float dt, bool can)
        {
            digW = 0f; cutW = 0f;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            if (placer == null || !PokeTool) return;
            bool knife = L.heldKind == ItemKind.FlintKnife, sword = L.heldKind == ItemKind.ScrapSword;
            float at = sword ? swordPokeAt : knife ? placer.CutAt : placer.DigAt, land = sword ? SwordPokeLand : knife ? KnifePokeLand : 0.2f, every = sword ? SwordPokeEvery : knife ? KnifePokeEvery : 0.6f;
            float pHold = knife ? KnifePokeHold : PokeHold, pDraw = knife ? KnifePokeDraw : PokeDraw;
            if (can && at > pokeStart + 0.05f && Time.time - at < 0.1f) { pokeStart = at; pokeDrawn = sword || Time.time - placer.ToolLetGoAt < 0.1f ? placer.LetGo01 : 0f; }
            float t = Time.time - pokeStart, w; Vector3 k; float o;   // (o: 0 drawn back .. 1 jabbed in)
            float held = can ? placer.Heavy01 : 0f;
            if (held > 0f && (t < 0f || t > land + pHold))
            {
                // held back for a heavy: drawn further back as it's held, straining once it's full
                float c = Mathf.SmoothStep(0f, 1f, held);
                w = Mathf.SmoothStep(0f, 1f, held * 3f);
                k = Vector3.Lerp(toolProne ? PokeWindProne : PokeWind, toolProne ? HeavyPokeWindProne : HeavyPokeWind, c); if (held >= 1f) k.x += (HeavyReadyPull * 0.5f + HeavyReadyShake * Mathf.Sin(Time.time * 40f)) * (toolProne ? PokeProneStrain : 1f);
                o = 0f; pokeDrawn = c; t = -1f;
            }
            else
            {
                if (!can || t < 0f || t > every) return;
                Vector3 wind = Vector3.Lerp(toolProne ? PokeWindProne : PokeWind, toolProne ? HeavyPokeWindProne : HeavyPokeWind, pokeDrawn);
                float dr = pokeDrawn > 0f ? 0f : pDraw;   // (from a drawn-back hold: straight into the jab)
                if (t < dr) { float u = Mathf.SmoothStep(0f, 1f, t / dr); k = wind; o = 0f; w = u; }
                else if (t < land) { float u = (t - dr) / Mathf.Max(0.01f, land - dr); u = u * u * (3f - 2f * u); u = Mathf.Lerp(u, u * u, 0.4f); k = Vector3.Lerp(wind, PokeHit, u); o = u; w = 1f; }   // (quickening in)
                else if (t < land + pHold) { k = PokeHit; o = 1f; w = 1f; }
                else if (toolProne)
                {   // (lying: drawn straight back along the floor to the wind, the knife still pointing ahead, before it's laid back across in the hold - 22:44,
                    //  user: "The end looks a bit wierd": it swung round across his face going straight from the jab to the hold)
                    float r = (t - land - pHold) / Mathf.Max(0.01f, every - land - pHold), u = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, r / 0.7f));
                    k = Vector3.Lerp(PokeHit, wind, u); o = 1f - u; w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, (r - 0.7f) / 0.3f));
                }
                else { float u = Mathf.SmoothStep(0f, 1f, (t - land - pHold) / Mathf.Max(0.01f, every - land - pHold)); k = PokeHit; o = 1f - u; w = 1f - u; }
            }
            if (w <= 0f) return;
            digW = w;   // (the arm busy with the tool: eased, not laid on the floor lying down)
            Vector3 sh = L.shoulder.localPosition, d = (chest.InverseTransformPoint(placer.AimPoint) - sh).normalized;
            float sz = Mathf.Asin(Mathf.Clamp(d.x, -1f, 1f)), sx = toolProne ? AimSxProne(d) : AimSx(d);
            float side = sh.x >= 0f ? 1f : -1f;
            float e = k.z;
            void LP(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LP(P.LSx, sx - 0.5f * e + k.x); LP(P.LSz, sz + k.y * side); LP(P.LSy, toolProne ? -PokeProneSy * side : 0f); LP(P.LE, e); LP(P.LWx, PokeWx); LP(P.LWy, 0f);
            L.slideTgt += ((knife ? KnifePokeSlide : PokeSlide) * o - L.slideTgt) * w;   // (the shoulder following the jab out - 03:21)
            L.slideInTgt += (0f - L.slideInTgt) * w;
            if (toolProne) { tgt[(int)P.HeadX] -= w * 0.06f; return; }   // (lying: just the arm, the head up a touch to watch)
            float hv = 1f + (HeavyTwist - 1f) * pokeDrawn;
            float tw = knife ? KnifePokeTwist : PokeTwist;
            tgt[(int)P.ChestY] += w * (tw - 2f * tw * o) * side * hv;   // (turned away drawn back, into it jabbing)
            tgt[(int)P.Spine] += w * PokeLean * o;
            tgt[(int)P.HeadX] += w * 0.05f * o;
        }

        // Fighting (2026-10-23, user: "a fighting system like Chivalry"): Combat's blows, guard and flinch drawn on the right arm (L) -
        // with a weapon, ArmedCombatPose (BlowPaths, BlockKeys). The bare-fist set (BlowKeys, Arc, GuardKey and the blade wrist
        // angles it used) and the feint are gone (2026-10-25, user: "get rid of the fist set, and we're not going to feint").
        // Bigger, heavier swings with the whole body in them (03:20, user: "work on the swings" - "bigger, heavier arcs"
        // and "whole body into it", looked at in third person): the arm's wind-up and follow-through keys reach BlowArc
        // times further out from the aim (the fist set's; gone); the follow-through is held a quarter
        // of the recovery before easing back; and the body turns with every blow - BlowBody: (chest turn, hips turn, bend
        // forward, bend sideways) at the wind-up and at the follow-through, turns and side bends x the arm's side (+ away
        // from the blow). The hips turn (the legs undo it, so the feet stay put), the chest further; he arches back
        // winding up an overhead and folds over it coming down, leans into the high and low corners; the head turns back
        // against it all so he keeps looking at what he's hitting. (The preview's BLOW_BODY / BLOW_ARC are the same.)
        static readonly Vector4[,] BlowBody =
        {   // wound up, followed through (2026-10-24: as the preview's BLOW_BODY after the swings were reworked)
            { new Vector4(0.55f, 0.3f, -0.05f, 0.05f), new Vector4(-0.95f, -0.55f, 0.1f, -0.08f) },   // slashRight
            { new Vector4(-0.95f, -0.5f, 0f, -0.05f), new Vector4(0.55f, 0.3f, 0.1f, 0.08f) },   // slashLeft
            { new Vector4(0.25f, 0.15f, -0.2f, 0f), new Vector4(-0.3f, -0.2f, 0.35f, 0f) },   // overhead
            { new Vector4(0.7f, 0.4f, -0.08f, 0f), new Vector4(-0.5f, -0.3f, 0.06f, 0f) },   // stab
            { new Vector4(0.5f, 0.25f, -0.12f, 0.12f), new Vector4(-0.6f, -0.35f, 0.25f, -0.15f) },   // upRight
            { new Vector4(-0.5f, -0.25f, -0.12f, -0.12f), new Vector4(0f, 0f, 0.45f, -0.2f) },   // upLeft
            { new Vector4(0.2f, 0.1f, 0.08f, 0.04f), new Vector4(-0.45f, -0.22f, -0.1f, -0.1f) },   // downRight (loads toward the low side, turns and rises through it)
            { new Vector4(-0.2f, -0.1f, 0.08f, -0.04f), new Vector4(0.5f, 0.25f, -0.12f, 0.12f) },   // downLeft
            { new Vector4(0.1f, 0.05f, 0.25f, 0f), new Vector4(-0.1f, -0.05f, -0.2f, 0f) },   // rising (2026-10-24: bent over it low, rising and arching back with it)
            { new Vector4(0.15f, 0.08f, -0.05f, 0f), new Vector4(-0.1f, -0.05f, 0.12f, 0f) },   // push (drawn back a touch, then leaning in behind the shove)
        };
        // the blade sits tipped BladeTilt forward in the fist, and held still the wrist (BladeHoldWx) points it straight out ahead (03:28,
        // user: "rotate the sword so it sits right, blade pointing forward"); the swing's wrist angles are less that tilt, so the
        // blade's angles through a blow are as they were
        const float BladeTilt = 0f, BladeHoldWx = 0.9f, BladeSpin = 1.1f;   // (05:31: tilt back to 0 - tipped in the fist the grip cut through his fingers; the wrist tips it instead. Spin 05:42: the guard faces the chest)
        float readyAmt;
        // the tools held at ease (2026-10-27, the Player Movement page's Tools, found by search with the torso counted): shoulder x, y, z,
        // elbow, wrist x, y (the page's right hand - y and z turns and the wrist's y times the arm's side), and how much of the walk's swing
        // they keep. The axe "resting on his shoulder" - 01:26 "have the head rest on the shoulder", 01:29 "rotate the whole thing to the
        // left some", 01:31 "too much clipping with the arm in the body": its head on top of his right shoulder, the handle down in front to
        // the fist at his middle; the knife "low, point forward": the grip low at his side, the blade straight ahead, edge down.
        const float ShovelTurn = -70f;   // (degrees about the shovel's handle in the fist - 2026-11-01 23:44, the user's editor save "shovel")
        // holding a hot thing in the tongs with both hands (2026-11-18 16:13): the tongs' arm and the other (Sx, Sy, Sz, E, Wx, Wy - Sy, Sz, Wy
        // times the side), found by search on the Player Movement page's rig: each fist round one of the tongs' arms, 3/16 of HeldAxeScale apart.
        // (16:30, user: "Lets have them be held at lower chest hight": the hands at the lower chest - 1.25 up, the chest's joint at 1.22 - and
        // the tongs pointing forward and 6 degrees down; were at his middle, 15 degrees down)
        // (17:35, user: "Lets push the arms out some on the tongs holding hot item": the hands 0.46 out in front, the elbows nearly straight - were 0.37)
        // (2026-11-21 20:01, user: "Ok first lets fix how the tongs are held to handed" - chose "One hand per handle": the tongs square in front of
        //  his middle, their two arms side by side across him (0.36 out, 1.13 up, 6 degrees down), the left fist round their left arm and the right
        //  fist round their right arm - mirror images, so both hands take the same numbers (by side); found by search on the Player Movement page's
        //  rig. Was the right hand reaching across to beside the left, both fists on the tongs' left arm)
        // (22:53, user: "Lets hold the tongs up more": the hands up to 1.22, 0.42 out, the tongs angled 15 degrees up - were 1.13, 0.36, 6 down)
        static readonly float[] TongHotArm = { -0.915f, 0.476f, 0.332f, -0.926f, 1.489f, -0.573f }, TongOtherArm = TongHotArm;
        // the tongs opening (16:13): each arm turned out TongOpenAngle (radians) about the rope's front (TongPivot sixteenths) - open when idle,
        // closed on a hot thing; held two-handed the fist round the arm at z TongArmZ (not between the two), and not spun in the fist
        const float TongOpenAngle = 0.12f, TongPivot = -9f, TongArmZ = 1.5f, TongPinchX = 11.5f;
        static readonly float[] AxeHold = { -0.083f, 0f, -0.4f, -1.845f, -0.672f, -0.226f, 0.08f }, KnifeHold = { 0.153f, 0f, -0.143f, -1.323f, 1.144f, 0.007f, 0.25f };
        // the burning plank (and the put-out one) held up as the torch is (2026-10-28 01:04, user: "we have a burning plank and need a holding
        // animation for it" - the preview's holdPlank: the torch's arm, the plank standing up out of the fist, its flame by his head, a quarter of the walk's swing)
        // (01:07, user: "have him hold it flat": pointing straight ahead at his waist on his right, its broad faces up and down - found by
        // search in the preview; it was held up as the torch is, { -0.45, 0, 0.1, -1.15, 0, 0 })
        // (01:29 "burn planke" - the user's own hold, made in the preview's animation editor, db anims/burn-plank: the arm in closer across
        // him, and the plank slid PlankShift along the wrist's x in the fist; it was { -0.6, 0, 0.25, -0.8, 1.4, -0.1 })
        static readonly float[] PlankHold = { -0.68f, 0f, -0.07f, -0.86f, 1.31f, 0.04f, 0.25f };
        const float PlankShift = 0.025f;   // (along the wrist's x, times the side, as TorchGripAt.x)
        // (00:34 2026-10-29, user: "lets make him hold the burning plank from the back end oposit from the flame": the board slid PlankOut further
        // out of the fist along its length, so its back end sits inside the fist rather than poking out below it - was 0; the burnt plank too)
        const float PlankOut = 0.04f;
        const float SwordLagK = 60f, SwordLagC = 8.5f;
        Vector2 swordLag, swordLagV;
        static void SwordLagStep(ref float x, ref float v, float target, float dt) { v += (SwordLagK * (target - x) - SwordLagC * v) * dt; x += v * dt; }
        Combat combat;
        bool combatLooked;
        float combatW;
        // ---- The weapon's swings, blocks and walking guards (2026-10-24, user: "add the stick with the animation to the game"):
        // ported from the preview's Combat page. Each blow is a path of poses for the sword arm, every key [upper-arm yaw (0 ahead,
        // + across to the left), pitch (+ up), elbow, wrist tilt (+ to the little finger), hand turn, -, shoulder slide, and optionally shoulder in (slid straight in, no forward)] as the
        // preview stores them for the right hand. The upper arm is only ever swung from hanging to point that way - no twist about its
        // length (the preview's armEulerFromDir; here FromToRotation, the same) - and the keys are blended along a Catmull-Rom curve
        // eased only at its ends (smootherstep), so a swing doesn't ease into the hit and jerk off again. The wrist's tilt is held to
        // a real wrist's reach (-20..35 degrees); its turn is unlimited (the user's choice). Checked: these give the mirrored
        // preview's shoulder rotation exactly (the game's arm is the preview's mirror).
        /// <summary>Is the tool hand holding something to fight with - a weapon, or a sharpened stick (2026-10-29)?</summary>
        bool LWeapon => L != null && (IsWeapon(L.heldKind) || SharpStick.IsLook(L.heldHandle) || L.heldKind == ItemKind.LargeBone);   // (a large bone: a club, 2026-10-29)
        static bool IsWeapon(ItemKind k) => k == ItemKind.FlintAxe || k == ItemKind.StoneHammer || k == ItemKind.ScrapAxe || k == ItemKind.ScrapSword || k == ItemKind.FlintKnife || (k == ItemKind.Shovel || k == ItemKind.ScrapShovel);   // (the wooden shovel, 2026-10-27)   // (the flint axe too, 2026-10-26)   // (sticks aren't weapons (2026-10-25, user: "make the medium stick and large stick not weapons"))
        // what's gripped in the fist and fixed there: the blade, and the medium and large sticks (still held, just not fought with)
        static bool IsStick(ItemKind k) => k == ItemKind.SmallStick || k == ItemKind.Stick || k == ItemKind.LargeStick || CrudeStickSize(k) >= 0;
        // The Burning Plank's charred end (2026-10-28 00:12, user: "edit the texture"): the crude plank's own sheet, copied twice side by side
        // (128 x 64) - the left copy with its end grain blackened (CrudePlankModel's ends: texels u 36..47, v 42..45), the right copy
        // as it was - and a copy of its mesh reading the left one, but for its foot's end (its first face, x -7) reading the right: both
        // ends share the end grain on the sheet, so only the burning top end goes black.
        static Mesh burntPlankMesh;
        static readonly Texture2D[] burntPlankTex = new Texture2D[2];
        static readonly Material[][] burntPlankMats = new Material[2][];

        // the plank with a real groove cut down its broad top face (y -6) to the burning end (00:18, user: "make it a real groove in the
        // model"): 2 wide (z -1..1), 0.75 deep, from x -3 open out through the end at x 7 - four boxes (the slab under it, the
        // full-thickness foot past its start, the two lips either side). Laid on the sheet as CrudePlankModel lays the plank, but the
        // groove's floor where the top face's is (texels u 10..29, v 6..9 - whole texels, so the lips' tops keep theirs), its walls
        // squeezed onto the floor's edge rows and its end wall onto its first column - all at half u, reading the sheet's left (burnt) copy; the foot's end (x -7) the right (plain) one.
        static readonly float[] GroovedPlank =
        {
            -7f, -8f, -3f, 7f, -6.75f, 3f,
            -7f, -6.75f, -3f, -3f, -6f, 3f,
            -3f, -6.75f, -3f, 7f, -6f, -1f,
            -3f, -6.75f, 1f, 7f, -6f, 3f,
        };
        const float GrooveX = -3f, GrooveZ = 1f, GrooveFloor = -6.75f;

        static Vector2 GroovedUV(int ax, int s, Vector3 p, Vector3 lo, Vector3 hi)
        {
            if (ax == 1 && s == 1 && Mathf.Approximately(hi.y, GrooveFloor) && p.x >= GrooveX - 0.01f && Mathf.Abs(p.z) <= GrooveZ + 0.01f)
                return new Vector2(2f + (p.x + 7f) * 2f, 2f + (p.z + 3f) * 2f);   // (its floor)
            if (ax == 2 && s == 1 && Mathf.Approximately(hi.z, -GrooveZ))        // (its -z wall, on the floor's first row)
                return new Vector2(2f + (p.x + 7f) * 2f, 2f + (3f - GrooveZ) * 2f + (p.y - GrooveFloor));
            if (ax == 2 && s == 0 && Mathf.Approximately(lo.z, GrooveZ))         // (its +z wall, on its last)
                return new Vector2(2f + (p.x + 7f) * 2f, 2f + (3f + GrooveZ) * 2f - (p.y - GrooveFloor));
            if (ax == 0 && s == 1 && Mathf.Approximately(hi.x, GrooveX))         // (its end wall, on its first column)
                return new Vector2(2f + (GrooveX + 7f) * 2f + (p.y - GrooveFloor), 2f + (p.z + 3f) * 2f);
            if (ax == 0) return new Vector2(36f + (p.z + 3f) * 2f, 42f + (p.y + 8f) * 2f);
            if (ax == 1) return new Vector2(2f + (p.x + 7f) * 2f, (s == 0 ? 16f : 2f) + (p.z + 3f) * 2f);
            if (s == 1) return new Vector2(2f + (p.y + 8f) * 2f, 34f + (p.x + 7f) * 2f);
            return new Vector2(2f + (p.x + 7f) * 2f, 28f + (p.y + 8f) * 2f);
        }

        // the Burnt Plank's board (2026-10-28 01:10, user: "have it be a 3rd of the size"): the grooved board burnt down to a third of
        // its length from the burning end (x -7 to -7 + 14/3), the groove's last stub left
        const float BurntEnd = -7f + 14f / 3f;
        static readonly float[] BurntShortPlank =
        {
            -7f, -8f, -3f, BurntEnd, -6.75f, 3f,
            -7f, -6.75f, -3f, -3f, -6f, 3f,
            -3f, -6.75f, -3f, BurntEnd, -6f, -1f,
            -3f, -6.75f, 1f, BurntEnd, -6f, 3f,
        };
        static Mesh burntShortMesh;
        internal static Mesh BurntShortMesh(Mesh plank)
        {
            if (plank == null) return null;
            if (burntShortMesh != null) return burntShortMesh;
            return burntShortMesh = BuildGrooved(BurntShortPlank, "Burnt Plank Model");
        }

        internal static Mesh BurntPlankMesh(Mesh plank)
        {
            if (plank == null) return null;
            if (burntPlankMesh != null) return burntPlankMesh;
            return burntPlankMesh = BuildGrooved(GroovedPlank, "Burning Plank Model");
        }

        static Mesh BuildGrooved(float[] GroovedPlank, string name)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + 5 < GroovedPlank.Length; i += 6)
            {
                var lo = new Vector3(GroovedPlank[i], GroovedPlank[i + 1], GroovedPlank[i + 2]);
                var hi = new Vector3(GroovedPlank[i + 3], GroovedPlank[i + 4], GroovedPlank[i + 5]);
                for (int ax = 0; ax < 3; ax++)
                    for (int s = 0; s < 2; s++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                        int a1 = ax == 0 ? 1 : 0, a2 = ax == 2 ? 1 : 2;
                        int b = v.Count;
                        var fuv = new Vector2[4];
                        for (int k = 0; k < 4; k++)
                        {
                            var p = Vector3.zero;
                            p[ax] = s == 1 ? hi[ax] : lo[ax];
                            p[a1] = (k == 1 || k == 2) ? hi[a1] : lo[a1];
                            p[a2] = (k >= 2) ? hi[a2] : lo[a2];
                            fuv[k] = GroovedUV(ax, s, p, lo, hi);
                            v.Add(p / 16f); n.Add(nrm);
                        }
                        bool foot = ax == 0 && s == 0 && lo.x <= -6.99f;
                        var mid = (fuv[0] + fuv[1] + fuv[2] + fuv[3]) * 0.25f;
                        for (int k = 0; k < 4; k++)
                        {
                            var q = fuv[k];
                            q.x += Mathf.Sign(mid.x - q.x) * 0.01f; q.y += Mathf.Sign(mid.y - q.y) * 0.01f;
                            uv.Add(new Vector2(q.x / 128f + (foot ? 0.5f : 0f), q.y / 64f));
                        }
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (as the plank's: no fire glow)
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = col;
            m.SetTriangles(tris, 0);
            m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        internal static Material[] BurntPlankMats(Material[] mats, bool birch)
        {
            int w = birch ? 1 : 0;
            if (burntPlankMats[w] != null && burntPlankMats[w].Length > 0 && burntPlankMats[w][0] != null) return burntPlankMats[w];
            var made = MakeBurntMats(mats, birch, false);
            return made != mats ? burntPlankMats[w] = made : mats;
        }

        // the Burnt Plank's (2026-10-28 01:13, user: "have it wrap around the top bottem and sides as well"): the same sheet, its burnt
        // end's black wrapped round its long faces too - the last three texel columns along it before its end (x -3.5 to -2.33)
        static readonly Material[][] burntShortMats = new Material[2][];
        internal static Material[] BurntShortMats(Material[] mats, bool birch)
        {
            int w = birch ? 1 : 0;
            if (burntShortMats[w] != null && burntShortMats[w].Length > 0 && burntShortMats[w][0] != null) return burntShortMats[w];
            var made = MakeBurntMats(mats, birch, true);
            return made != mats ? burntShortMats[w] = made : mats;
        }

        static Material[] MakeBurntMats(Material[] mats, bool birch, bool band)
        {
            int w = birch ? 1 : 0;
            if (mats == null || mats.Length == 0 || mats[0] == null) return mats;
            var src = mats[0].HasProperty("_BaseMap") ? mats[0].GetTexture("_BaseMap") as Texture2D : mats[0].mainTexture as Texture2D;
            if (src == null || !src.isReadable) return mats;
            int sw = src.width, sh = src.height;
            var from = src.GetPixels32();
            var px = new Color32[sw * 2 * sh];
            for (int y = 0; y < sh; y++)
                for (int x = 0; x < sw; x++) { var c = from[y * sw + x]; px[y * sw * 2 + x] = c; px[y * sw * 2 + sw + x] = c; }
            // the end grain, burnt: black in the middle under the flame, a little less so round its rim (in the sheet's texels, scaled)
            float k = sw / 64f;
            int u0 = Mathf.RoundToInt(36 * k), u1 = Mathf.RoundToInt(48 * k), v0 = Mathf.RoundToInt(42 * k), v1 = Mathf.RoundToInt(46 * k);
            // (2026-10-28 01:23, user: "the in game model is the wrong one" - the held Burning Plank now wears the item's own model's sheet, the
            // Items page's BURNT_PLANK_MAT that its pictures are taken from: no blackened end grain, its top face scorched round the flame's
            // foot instead, and its groove browning sooner. The Burnt Plank (band) keeps the blackened end, as its own model does.)
            if (!band)
            {
                for (int v = 3; v < 13; v++)
                    for (int u = 23; u < 31; u++)
                    {
                        float du = (u + 0.5f - 27f) / 2.4f, dv = (v + 0.5f - 8f) / 3.6f, r = Mathf.Sqrt(du * du + dv * dv);
                        if (r > 1.15f) continue;
                        float f = (r < 0.75f ? 0.14f : 0.42f) + ((u * 7 + v * 13) % 5) * 0.015f;
                        for (int yy = Mathf.RoundToInt(v * k); yy < Mathf.RoundToInt((v + 1) * k); yy++)
                            for (int xx = Mathf.RoundToInt(u * k); xx < Mathf.RoundToInt((u + 1) * k); xx++)
                            {
                                var c = px[yy * sw * 2 + xx];
                                px[yy * sw * 2 + xx] = new Color32((byte)(c.r * f), (byte)(c.g * f * 0.95f), (byte)(c.b * f * 0.9f), c.a);
                            }
                    }
                v1 = v0;   // (so no end grain is blackened, below)
            }
            for (int y = v0; y < v1; y++)
                for (int x = u0; x < u1; x++)
                {
                    bool rim = x == u0 || x == u1 - 1;
                    uint hsh = (uint)(x * 73856093) ^ (uint)(y * 19349663);
                    float f = (rim ? 0.42f : 0.16f) + (hsh % 7) * 0.012f;
                    var c = px[y * sw * 2 + x];
                    px[y * sw * 2 + x] = new Color32((byte)(c.r * f), (byte)(c.g * f * 0.95f), (byte)(c.b * f * 0.9f), c.a);
                }
            // the groove's wood (00:16, user: "lets put a gruve going to the flame"; cut into the model at 00:18 - BurntPlankMesh): its floor
            // and walls, over the top face's texels u 10..29, v 6..9, a little darker (worn, sooty), browning to scorch over its
            // last few texels at the burning end
            int gu0 = Mathf.RoundToInt(10 * k), gu1 = Mathf.RoundToInt(30 * k), gv0 = Mathf.RoundToInt(6 * k), gv1 = Mathf.RoundToInt(10 * k);
            for (int x = gu0; x < gu1; x++)
            {
                float burn = band ? Mathf.Clamp01((x - (gu1 - 6 * k)) / (6f * k)) : Mathf.Clamp01((x / k - 22f) / 5f);   // (0 along it, 1 at the burning end - the Burning Plank's as its item model's, from u 22 over 5)
                float f = Mathf.Lerp(0.72f, 0.3f, burn);
                for (int y = gv0; y < gv1; y++)
                {
                    var c = px[y * sw * 2 + x];
                    px[y * sw * 2 + x] = new Color32((byte)(c.r * f), (byte)(c.g * f * (burn > 0f ? 0.95f : 1f)), (byte)(c.b * f * (burn > 0f ? 0.9f : 1f)), c.a);
                }
            }
            if (band)
            {
                // (the Burnt Plank's end wrapped round: texel columns 11, 10, 9 - the split-wood faces' rows (top v 2..13, bottom
                // 16..27, the -z edge 28..31) - and the bark edge's matching rows (v 32 + the column, u 2..5), blacker toward the end)
                void Dark(int x, int y, float f)
                {
                    for (int yy = Mathf.RoundToInt(y * k); yy < Mathf.RoundToInt((y + 1) * k); yy++)
                        for (int xx = Mathf.RoundToInt(x * k); xx < Mathf.RoundToInt((x + 1) * k); xx++)
                        {
                            var c = px[yy * sw * 2 + xx];
                            px[yy * sw * 2 + xx] = new Color32((byte)(c.r * f), (byte)(c.g * f * 0.95f), (byte)(c.b * f * 0.9f), c.a);
                        }
                }
                foreach (var (col, f) in new[] { (11, 0.16f), (10, 0.3f), (9, 0.55f) })
                {
                    for (int v = 2; v < 32; v++) if (v < 14 || v >= 16) Dark(col, v, f);
                    for (int u = 2; u < 6; u++) Dark(u, 32 + col, f);
                }
            }
            var t = new Texture2D(sw * 2, sh, TextureFormat.RGBA32, false) { name = src.name + (band ? " Burnt Short" : " Burnt"), filterMode = src.filterMode, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(false, true);
            if (!band) burntPlankTex[w] = t;
            var outMats = new Material[mats.Length];
            for (int i = 0; i < mats.Length; i++)
            {
                var m = new Material(mats[i]) { name = mats[i].name + " Burnt" };
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
                m.mainTexture = t;
                outMats[i] = m;
            }
            return outMats;
        }

        // a cut of meat, gripped in the fist since 2026-10-31 02:29 (fat stays on the palm)
        static bool IsHeldMeat(ItemKind k) => BeastItems.IsMeatCut(k) || k == ItemKind.SpoiledMeat;
        // (2026-11-25 22:16, user: "some of the meats have bad clipping lets look at all of them and slide the around to fix it": every cut measured on the
        //  Player Movement page against the pinching hand - palm, fingers, thumb and forearm sampled every 3 mm, and the cut's real shape - and slid (x out from
        //  the palm, y down the hand, z along the knuckles' line) to the nearest spot clear of them; the thick cuts sank up to 1.6 cm into the thumb.
        //  [look: 0 beef, 1 mutton, 2 pork, 3 chicken, 4 spider, 5 monster][cut][shape: 0 raw/cooked/well done/smoked, 1 burnt, 2 dried] - the page's MEAT_FIX)
        static readonly float[] MeatFixTable = {
            0,0,0, 0,0,0, 0,0,0,   -0.002f,-0.006f,0.02f, 0,-0.012f,0, 0,0,0,   0.001f,-0.022f,0.008f, 0,-0.014f,0.012f, 0,0,0,
            0,0,0, 0,0,0, 0,0,0,   -0.002f,-0.006f,0.02f, 0,-0.012f,0, 0,0,0,   0.003f,-0.022f,0, -0.002f,-0.006f,0.006f, 0,0,0,
            0,0,0, 0,0,0, 0,0,0,   -0.002f,-0.006f,0.022f, 0,-0.012f,0, 0,0,0,   0,-0.016f,0.036f, -0.002f,-0.002f,0.014f, 0,0,0,
            0,0,0, 0,0,0, 0,0,0,   -0.002f,-0.006f,0, 0,-0.006f,0, 0,0,0,   -0.002f,-0.012f,0.012f, -0.002f,-0.006f,0, 0,0,0,
            0,0,0, 0,0,0, 0,0,0,   0,-0.006f,0, 0,0,0, 0,0,0,   0,0,0.006f, 0,0,0, 0,0,0,
            0,0,0, 0,0,0, 0,0,0,   0.003f,-0.022f,-0.02f, -0.002f,-0.002f,0, 0,0,0,   0.003f,-0.036f,-0.026f, 0.003f,-0.016f,-0.01f, 0.003f,0,0 };
        static readonly Vector3 MeatFixSpoiled = new Vector3(0f, -0.03f, 0f);
        static Vector3 MeatFixOf(ItemStack s)
        {
            if (s.kind == ItemKind.SpoiledMeat) return MeatFixSpoiled;
            if (!BeastItems.IsMeatCut(s.kind)) return Vector3.zero;
            int look = Mathf.Clamp(BeastItems.LookOf(s), 0, 5), cut = Mathf.Clamp(BeastItems.Cut(s), 0, 2), stage = BeastItems.MeatStage(s);
            int shape = stage == 3 ? 1 : stage == 5 ? 2 : 0;   // (burnt shrunk, dried a thin strip - MeatModel.ShapeOf)
            int i = ((look * 3 + cut) * 3 + shape) * 3;
            return new Vector3(MeatFixTable[i], MeatFixTable[i + 1], MeatFixTable[i + 2]);
        }
        const float MeatGripSize = 0.34f, MeatGripIn = 0.5f, MeatInHand = 0.5625f * MeatGripSize * MeatGripIn;   // (MeatInHand, 03:22, user: "slide the large pieces forward slightly": no more of a cut in the hand than the medium's (18 of 1/32 long) - the large one's end at the pinky too, 3 cm further out)
           // (03:20, user: "lets make the bigger": 0.34 - the medium cut about 19 cm, was 0.26; 0.5 in the hand keeps its end at the pinky, was 0.65)   // (03:18, user: "slide the meat down some ... down to his pinky at least": 0.65 - its in-hand end across the palm to the pinky's edge; was 0.3)
        const float MeatPalm = 0.0175f, MeatEdge = 0.0475f, MeatDown = -0.1f;   // (the palm's face, the hand's index side, how far down the hand the slice's middle is - 02:49)   // (02:45, user: "lets make the meat bigger and less arm clipping": 0.26 - the medium cut about 15 cm long; was 0.17)
        // the new items (2026-11-17, user: "bunch of new items lets make holding animations for them"): on the palm as the crucible and the
        // mold are - the Wrought Iron Ingot and the Rot Iron Third, Nugget and Plate at the mold's size (their dropped scale is the mold's), the
        // Wooden Needle as the Bone Needle, the Crude Spool, the Sewing Kit and the crude fiber cloth a quarter over a block's (their dropped
        // scale is a quarter over a block's)
        static bool PalmedNew(ItemKind k) => WroughtIronIngot.Is(k) || (RotIronPiece.Is(k) && k != ItemKind.RotIronStick && k != ItemKind.RotIronStickMedium && k != ItemKind.RotIronStickSmall && k != ItemKind.RotIronChisel && !RotIronPiece.IsPipe(k) && k != ItemKind.RotIronPlate && k != ItemKind.RotIronPlateHalfLarge && k != ItemKind.RotIronPlateMedium && k != ItemKind.RotIronPlateHalfMedium) || Sewing.Is(k) || WoodenNeedle.Is(k) || CrudeCloth.Is(k) || BrickModel.Is(k);   // (the bricks too - 2026-11-24 21:50, with the ingot's hold)
        // everything else on the palm (2026-11-22 03:14, user: "lets make sure all items in the game have reguler held animations"): any item with
        // no hold of its own - the clay lumps, bricks, hides, wool, feathers, claws, teeth and fangs, crude metal, the wooden plate armour, the
        // backpack and rope belt, the spawners - showed nothing in the hand. Now its dropped look (DroppedItems) sits on the turned-up palm as a
        // block does, its biggest side HeldOtherSize, its foot on the palm; the arm the block's (HoldPose). New items fall in here till they get their own
        static bool PalmedOther(ItemKind k) => k != ItemKind.Empty && k != ItemKind.Block && !IsTorch(k) && !ShieldModel.Is(k) && !IsGripped(k) && !IsRope(k)
            && k != ItemKind.WovenFabric && !IsUnderArm(k) && !IsSquare(k) && k != ItemKind.RopeFiber && k != ItemKind.Campfire && !BeastItems.IsMeatCut(k) && k != ItemKind.Fat
            && k != ItemKind.Egg && k != ItemKind.SpoiledMeat && !BoneBitsModel.Is(k) && !TreeSeeds.Is(k) && !SilkModel.Is(k) && !CharcoalAshModel.Is(k) && !CrucibleModel.Is(k)
            && !IngotMoldModel.Is(k) && !PalmedNew(k) && !SpiderChitinModel.Is(k) && !SpiderHeadModel.Is(k);
        const float HeldOtherSize = 0.1f;
        const float HeldNeedleKitScale = 1.25f;
        // and gripped in the fist as the stick and the bone are (ToolHoldIn): the Stone Hammer and the Wooden Tongs at the torch's grip, the Rot
        // Iron Stick and the Rot Iron Chisel at the small stick's
        static bool ToolGripped(ItemKind k) =>   /* (the Stone Hammer held as the axe since 2026-11-17 19:17, the Wooden Tongs since 20:49) */ k == ItemKind.RotIronStick || k == ItemKind.RotIronStickMedium || k == ItemKind.RotIronStickSmall || k == ItemKind.RotIronChisel || RotIronPiece.IsPipe(k) || ClayStick.Is(k);   // (the small rod too, as the small stick - 2026-11-23 22:16, user: "ok lets make the pike and rods use the held stick animations")
        static bool IsGripped(ItemKind k) => ToolGripped(k) || IsHeldMeat(k) || BoneModel.SizeOf(k) >= 0 || CrudeStickSize(k) >= 0 || k == ItemKind.BurningPlank || k == ItemKind.PutOutPlank || k == ItemKind.BurntPlank || (k == ItemKind.FlintAxe || k == ItemKind.ScrapPickaxe || k == ItemKind.ScrapAxe || k == ItemKind.ScrapSword || k == ItemKind.StoneHammer || k == ItemKind.WoodenTongs) || k == ItemKind.FlintKnife || (k == ItemKind.Shovel || k == ItemKind.ScrapShovel) || k == ItemKind.Stick || k == ItemKind.LargeStick || k == ItemKind.SmallStick;   // (the small stick too, 2026-10-26: drawn in the hand now)
        const float WristTiltMin = -20f * Mathf.Deg2Rad, WristTiltMax = 35f * Mathf.Deg2Rad;
        static readonly float[][][] BlowPaths =   // (2026-10-24 01:05, user: "make sure all swing paths follow a straight line across their direction": the inner keys re-found so the stick, seen from in front, runs straight from start to end - the preview's paths, v88)
        {   // in Combat.Blow's order
            new[] { new[] { 0.36f, -0.52f, -0.1f, -0.35f, 1.48f, 0f }, new[] { 0.36f, -0.48f, -0.1f, -0.35f, 1.48f, 0f }, new[] { 0.06f, -0.43f, -0.1f, -0.35f, 1.23f, 0f }, new[] { -0.18f, -0.4f, -0.1f, 0.12f, 0.83f, 0f }, new[] { -0.18f, -0.37f, -0.1f, 0.38f, 0.64f, 0f }, new[] { -0.195f, -0.36f, -0.1f, 0.55f, 0.46f, 0f }, new[] { -0.31f, -0.37f, -0.1f, 0.51f, 0.46f, 0f } },   // (slash from the right)
            new[] { new[] { 0.8f, -0.66f, -0.8f, 0.61f, -0.41f, 0f }, new[] { 1.11f, -0.44f, -0.8f, 0.61f, -0.22f, 0f }, new[] { 1.22f, -0.48f, -0.8f, 0.61f, 0f, 0f }, new[] { 1.445f, -0.47f, -0.8f, 0.61f, 0.28f, 0f }, new[] { 1.73f, -0.455f, -0.8f, 0.61f, 0.57f, 0f }, new[] { 1.885f, -0.54f, -0.8f, 0.61f, 0.76f, 0f }, new[] { 1.92f, -0.6f, -0.8f, 0.61f, 0.73f, 0f } },   // (slash from the left)
            new[] { new[] { -0.72f, 0.56f, -0.05f, 0.15f, -0.97f, 0f }, new[] { -0.78f, 0.58f, -0.05f, 0.47f, -0.78f, 0f }, new[] { -0.375f, 0.47f, -0.05f, 0.61f, -0.29f, 0f }, new[] { -0.075f, -0.115f, -0.05f, 0.61f, 0.05f, 0f }, new[] { 0f, -0.555f, -0.05f, 0.61f, 0.35f, 0f }, new[] { 0.075f, -0.92f, -0.05f, 0.61f, 0.49f, 0f }, new[] { -0.03f, -1.17f, -0.05f, 0.61f, 0.64f, 0f } },   // (overhead)
            new[] { new[] { 0.08f, -1.78f, -1.26f, 0.61f, -0.87f, 0f }, new[] { 0.06f, -1.72f, -1.16f, 0.61f, -0.5f, 0f }, new[] { -0.1f, -0.98f, -0.42f, 0.61f, -0.09f, 0f }, new[] { 0.17f, -0.63f, -0.05f, 0.61f, 0.46f, 0f }, new[] { 0.63f, -0.58f, -0.05f, 0.61f, 0.81f, 0f } },   // (stab)
            new[] { new[] { -0.03f, -0.11f, -0.58f, 0.04f, 1.05f, 0f }, new[] { 0.04f, -0.34f, -0.79f, 0.55f, 0.82f, 0f }, new[] { 0.01f, -0.19f, -0.31f, 0.61f, 0.69f, 0f }, new[] { -0.145f, -0.41f, -0.05f, 0.61f, 0.55f, 0f }, new[] { -0.13f, -0.66f, -0.05f, 0.61f, 0.54f, 0f }, new[] { 0.135f, -0.84f, -0.05f, 0.61f, 0.41f, 0f }, new[] { -0.04f, -1.08f, -0.05f, 0.61f, 0.41f, 0f } },   // (from up-right)
            new[] { new[] { -0.39f, -0.01f, -0.05f, 0.61f, -1.21f, 0f }, new[] { -0.405f, -0.05f, -0.05f, 0.61f, -0.77f, 0f }, new[] { -0.405f, -0.065f, -0.05f, 0.61f, -0.31f, 0f }, new[] { -0.265f, -0.12f, -0.05f, 0.61f, -0.06f, 0f }, new[] { -0.035f, -0.36f, -0.05f, 0.55f, 0.24f, 0f }, new[] { 0.09f, -0.725f, -0.05f, 0.45f, 0.56f, 0f }, new[] { -0.03f, -0.88f, -0.05f, 0.51f, 0.86f, 0f } },   // (from up-left)
            new[] { new[] { 0.458f, -1.153f, -0.05f, 0.61f, 0.786f, 0f, 0.08f }, new[] { 0.61f, -0.98f, -0.3f, 0.61f, 0.49f, 0f, 0.1f }, new[] { 0.36f, -0.58f, -0.45f, 0.61f, 0.25f, 0f, 0.13f }, new[] { 0.27f, -0.14f, -0.35f, 0.61f, 0f, 0f, 0.12f }, new[] { -0.115f, 0.16f, -0.18f, 0.61f, -0.05f, 0f, 0.08f }, new[] { -0.24f, 0.32f, -0.08f, 0.61f, -0.15f, 0f, 0.03f }, new[] { -0.554f, 0.383f, -0.05f, 0.61f, -0.35f, 0f, 0f } },   // (rising from down-right)
            new[] { new[] { -0.493f, -1.129f, -0.796f, -0.349f, -2.356f, 0f, 0.08f }, new[] { -0.525f, -0.74f, -0.98f, -0.349f, -3.08f, 0f, 0.1f }, new[] { -0.33f, -0.54f, -0.86f, -0.349f, -3f, 0f, 0.13f }, new[] { -0.03f, -0.04f, -0.5f, -0.349f, -2.78f, 0f, 0.12f }, new[] { 0.18f, 0.335f, -0.22f, -0.349f, -2.32f, 0f, 0.08f }, new[] { 0.455f, 0.62f, -0.12f, -0.349f, -1.86f, 0f, 0.03f }, new[] { 0.8f, 0.7f, -0.15f, -0.349f, -1.134f, 0f, 0f } },   // (rising from down-left)
            new[] { new[] { -0.03f, -1.17f, -0.05f, 0.61f, 0.64f, 0f }, new[] { 0.075f, -0.92f, -0.05f, 0.61f, 0.49f, 0f }, new[] { 0f, -0.555f, -0.05f, 0.61f, 0.35f, 0f }, new[] { -0.075f, -0.115f, -0.05f, 0.61f, 0.05f, 0f }, new[] { -0.375f, 0.47f, -0.05f, 0.61f, -0.29f, 0f }, new[] { -0.78f, 0.58f, -0.05f, 0.47f, -0.78f, 0f }, new[] { -0.72f, 0.56f, -0.05f, 0.15f, -0.97f, 0f } },   // rising (2026-10-24, user: "for the low block, an attack from it - an upward swing"): the overhead's poses backwards - from low ahead, up through level at the strike and straight up, to up over his head
            new[] { new[] { 1.55f, -1.33f, -1.75f, 0.61f, -1.179f, 0f, 0.02f }, new[] { 0.9f, -1.0f, -1.0f, 0.2f, -1.26f, 0f, 0.09f }, new[] { 0.3f, -0.664f, -0.448f, -0.157f, -1.338f, 0f, 0.13f }, new[] { 0.3f, -0.664f, -0.448f, -0.157f, -1.338f, 0f, 0.13f }, new[] { 0.6f, -0.85f, -0.75f, 0f, -1.3f, 0f, 0.11f } },   // push (2026-10-24, user: "for middle block a push instead of a stab"): the stick level across in front, drawn in a little, shoved straight out at belly height, held, eased back (the preview's PU_PATH)
        };
        // the blocks, by the way he's walking as he guards (Combat.Covering): the stick across the path of a blow at that spot - high
        // level above his head, low hanging straight down in front, left / right upright on that side, the high corners angled up to
        // that side, the low ones hanging down to it, standing still upright in front of his middle (the preview's BLOCKS)
        static readonly float[][] BlockKeys =
        {   // in Combat.Cover's order
            new[] { 1.513f, -1.321f, -1.561f, 0.61f, -1.179f, 0f, 0.05f },   // mid (2026-10-24, user: "middle block - lay flat at midsection height": the elbow down by his side, the forearm forward, the stick level straight across his front at the waist)
            new[] { -0.107f, -0.146f, -2.018f, 0.336f, -2.014f, 0f, 0.08f },   // high (2026-10-24, user: "lower the high block to head level", then "raise it up a little": the stick level across at his brow, the forearm up)
            new[] { 0.646f, -1.232f, -0.545f, 0.286f, -1.202f, 0f, 0f },   // low (2026-10-24, user: "make low the same as middle": the stick level across his front as the middle block, lower - at the top of the thighs)
            new[] { -0.793f, -0.567f, -0.087f, -0.349f, -0.82f, 0f, 0.13f },   // left (2026-10-24: the arm across his chest, the stick upright out at his left; after the block test nudged out so it meets the slash from the right 2 frames before it reaches him)
            new[] { 2.113f, -0.598f, -1.264f, -0.349f, 1.004f, 0f, 0f },   // right (2026-10-24: the stick upright out at his right; after the block test - the slash from the left got through up close - moved further out to his right, so it now meets it 3 frames early)
            new[] { -0.473f, 0.394f, -0.136f, -0.048f, -3.015f, 0f, 0.006f },   // highL (2026-10-24, user: "now the top two angled blocks", then "invert their angles": the hand high across by his head, the stick hanging down and out to his left)
            new[] { 1.718f, 0.012f, -1.158f, -0.349f, 0.827f, 0f, 0f, 0.05f },   // highR (2026-10-24: held from the outer end, the arm out to his right at shoulder height, the tip up and in toward his head; user: "slide it back more - and it's disconnected again": no forward slide, the shoulder slid straight in 0.05 instead (the 8th value) so the raised upper arm meets the chest)
            new[] { -0.1f, -0.967f, -0.18f, -0.006f, -1.371f, 0f, 0.13f },   // lowL (2026-10-24: inverted tip-up, lowered, moved left; after the block test a flatter, lower angle out in front, so it meets the rising blow from the right 2 frames before it reaches him instead of tying)
            new[] { 2.572f, -0.816f, -1.468f, -0.073f, 1.399f, 0f, 0.13f },   // lowR (2026-10-24: inverted, lowered - the stick angled up and out to his right; after the block test held a little further out, so it beats the rising blow from the left by a frame instead of tying)
        };
        // walking in the ready stance (the preview's walkReady): straight forward the weapon comes up into a high guard; on the
        // diagonals it shifts to a guard - forward-right low on the left, back-left high on the right, forward-left low on the
        // right, back-right high on the left (the four the diagonal blows start from)
        static readonly float[] GuardLowLeft = new[] { -0.493f, -1.129f, -0.796f, -0.349f, -2.356f, 0.08f }, GuardHighRight = new[] { 0.27f, 0.07f, -1.2f, 0.61f, 0.77f },
            GuardLowRight = new[] { 0.458f, -1.153f, -0.05f, 0.61f, 0.786f, 0.08f }, GuardHighLeft = new[] { -0.554f, 0.383f, -0.05f, 0.61f, -1.305f, 0f };
        const float ReadyRaiseSx = -1.7f, ReadyRaiseSz = 0.3f, ReadyRaiseE = -1.2f, ReadyRaiseWx = 0.5f, GuardRate = 4f, GuardSwingOut = 0.9f;
        float readyRaise, gLowL, gHighR, gLowR, gHighL;
        struct ArmKey { public float sx, sy, sz, e, wx, wy, slide, slideIn; }
        static float KAt(float[] k, int i) => i < k.Length ? k[i] : 0f;
        // the shoulder angles (this XYZ order) that swing the upper arm from hanging straight to point along d, with no twist
        static ArmKey ArmToward(Vector3 d)
        {
            var M = Matrix4x4.Rotate(Quaternion.FromToRotation(Vector3.down, d.normalized));
            float y = Mathf.Asin(Mathf.Clamp(M.m02, -1f, 1f)), x, z;
            if (Mathf.Abs(M.m02) < 0.9999999f) { x = Mathf.Atan2(-M.m12, M.m22); z = Mathf.Atan2(-M.m01, M.m00); }
            else { x = Mathf.Atan2(M.m21, M.m11); z = 0f; }
            return new ArmKey { sx = x, sy = y, sz = z };
        }
        static Vector3 KeyDir(float[] k, float side) { float yaw = -side * k[0], p = k[1]; return new Vector3(Mathf.Sin(yaw) * Mathf.Cos(p), Mathf.Sin(p), Mathf.Cos(yaw) * Mathf.Cos(p)); }
        // a key (the preview's, for the right hand) as this arm's joint angles (side -1 the character's right hand, as the preview's)
        static ArmKey KeyToArm(float[] k, float side)
        {
            var a = ArmToward(KeyDir(k, side));
            a.e = KAt(k, 2); a.wx = Mathf.Clamp(KAt(k, 3), WristTiltMin, WristTiltMax); a.wy = -side * KAt(k, 4); a.slide = KAt(k, 6); a.slideIn = KAt(k, 7);
            return a;
        }
        static float[] Catmull(float[] p0, float[] p1, float[] p2, float[] p3, float t)
        {
            var r = new float[8];
            for (int i = 0; i < 8; i++)
            {
                float a = KAt(p0, i), b = KAt(p1, i), c2 = KAt(p2, i), d = KAt(p3, i);
                r[i] = 0.5f * (2f * b + (c2 - a) * t + (2f * a - 5f * b + 4f * c2 - d) * t * t + (3f * b - a - 3f * c2 + d) * t * t * t);
            }
            return r;
        }
        static float[] PathAt(float[][] p, float s)
        {
            int n = p.Length - 1; float x = Mathf.Min(n - 1e-6f, Mathf.Max(0f, s) * n); int i = (int)x;
            return Catmull(p[Mathf.Max(0, i - 1)], p[i], p[i + 1], p[Mathf.Min(n, i + 2)], x - i);
        }
        static float[] LerpKey(float[] a, float[] b, float t) { var r = new float[8]; for (int i = 0; i < 8; i++) r[i] = Mathf.Lerp(KAt(a, i), KAt(b, i), t); return r; }

        // the block held (2026-10-24): when its direction changes, the arm moves over to the new block (quickly) rather than jumping
        float[] guardNow;
        int guardFrame = -9;
        float[] GuardKeyEased(float[] want, float dt)
        {
            if (guardNow == null || guardFrame < Time.frameCount - 1) guardNow = (float[])want.Clone();   // (coming up fresh: straight to it)
            else guardNow = LerpKey(guardNow, want, 1f - Mathf.Exp(-dt * 14f));
            guardFrame = Time.frameCount;
            return guardNow;
        }

        // a heavy blow's body (2026-10-24): wound up HeavyWindBody further round (and bent a little more over it), carried through
        // HeavyFollowBody further - eased in by amt as the heavy takes hold
        const float HeavyWindBody = 1.5f, HeavyFollowBody = 1.25f, HeavyBend = 0.06f;
        static Vector4 HeavyBody(Vector4 bb, Combat.Phase ph, float amt, float o)
        {
            float k = ph == Combat.Phase.Windup ? HeavyWindBody : Mathf.Lerp(HeavyWindBody, HeavyFollowBody, o);
            Vector4 h = bb * Mathf.Lerp(1f, k, amt);
            h.z += HeavyBend * amt;
            return h;
        }

        // a blocked blow rebounding (Combat.Bounce): the first BounceTurn of it runs the swing back BounceBack along its path from
        // where it was stopped (quick at first, as knocked back), the rest eases from there back to the ready stance
        const float BounceBack = 0.35f, BounceTurn = 0.55f;
        static float[] BounceKey(float[][] path, float from, float u, out float w, out float o)
        {
            float x = Mathf.Clamp01(u / BounceTurn), e = 1f - (1f - x) * (1f - x);
            float s = Mathf.Max(0f, from - BounceBack * e);
            w = u < BounceTurn ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (u - BounceTurn) / (1f - BounceTurn));
            o = s;
            return PathAt(path, s);
        }

        // how far a combo's wind-up has carried the arm from the last blow's end to this one's start (the stab steadily over all of it)
        static float ChainEase(Combat.Blow blow, float u) => blow == Combat.Blow.Stab ? Mathf.SmoothStep(0f, 1f, u) : Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u / 0.7f));
        /// <summary>A joint's rotation from its three angles, in this model's order (x, then y, then z).</summary>
        public static Quaternion Joint(float x, float y, float z) => XYZ(x, y, z);

        // the armed blow, guard or feint on the sword arm (L): the path's key for now, eased in by w; the body into it (BlowBody)
        void ArmedCombatPose(Combat.Phase ph, int b, float u, float dt)
        {
            var path = BlowPaths[b];
            float[] kk; float w, o = 0f, chainE = -1f, guardE = -1f; bool guard = false;
            switch (ph)
            {
                case Combat.Phase.Windup:   // (the stab drawn back steadily over the whole wind-up, straight into the thrust - no hold)
                    if (combat.FromGuard) { guardE = ChainEase(combat.Current, u); kk = LerpKey(BlockKeys[(int)combat.GuardFrom], path[0], guardE); w = 1f; break; }   // (out of a held block: straight from the block into the wind-up)
                    if (combat.ChainedIn) { chainE = ChainEase(combat.Current, u); var pp = BlowPaths[(int)combat.PrevBlow]; kk = LerpKey(pp[pp.Length - 1], path[0], chainE); w = 1f; break; }   // (a combo: straight from the last blow's end, not back through the ready stance)
                    kk = path[0]; w = combat.Current == Combat.Blow.Stab || combat.Current == Combat.Blow.Push ? Mathf.SmoothStep(0f, 1f, u) : Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u / 0.45f)); break;
                case Combat.Phase.Release:
                {
                    float s = u * u * u * (u * (u * 6f - 15f) + 10f);
                    kk = PathAt(path, s); w = 1f; o = s; break;
                }
                case Combat.Phase.Recover: kk = path[path.Length - 1]; w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Max(0f, (u - 0.25f) / 0.75f)); o = 1f; break;
                case Combat.Phase.Parry: kk = GuardKeyEased(BlockKeys[(int)combat.Covering], dt); w = Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, u / 0.25f)); guard = true; break;
                case Combat.Phase.ParryRecover: kk = GuardKeyEased(BlockKeys[(int)combat.Covering], dt); w = 1f - Mathf.SmoothStep(0f, 1f, u); guard = true; break;
                case Combat.Phase.Bounce: kk = BounceKey(path, combat.BounceFrom, u, out w, out o); break;   // (blocked: rebounding)
                default: return;
            }
            if (w <= 0f) return;
            combatW = w;
            L.fist = Mathf.MoveTowards(L.fist, 0f, dt * 12f);
            var ak = KeyToArm(kk, L.side);
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LC(P.LSx, ak.sx); LC(P.LSy, ak.sy); LC(P.LSz, ak.sz); LC(P.LE, ak.e); LC(P.LWx, ak.wx); LC(P.LWy, ak.wy);
            L.slideTgt += (ak.slide - L.slideTgt) * w;
            L.slideInTgt += (ak.slideIn - L.slideInTgt) * w;
            float side = L.shoulder.localPosition.x >= 0f ? 1f : -1f;
            Vector4 bb = guard ? new Vector4(-0.1f, -0.05f, 0.02f, 0f) : ph == Combat.Phase.Windup ? (guardE >= 0f ? Vector4.Lerp(new Vector4(-0.1f, -0.05f, 0.02f, 0f), BlowBody[b, 0], guardE) : chainE >= 0f ? Vector4.Lerp(BlowBody[(int)combat.PrevBlow, 1], BlowBody[b, 0], chainE) : BlowBody[b, 0]) : Vector4.Lerp(BlowBody[b, 0], BlowBody[b, 1], o);
            if (!guard && combat.Heavy) bb = HeavyBody(bb, ph, combat.HeavyAmt, o);   // (a heavy blow: drawn further round, carried further through)
            tgt[(int)P.ChestY] += w * bb.x * side;
            tgt[(int)P.PelvisY] += w * bb.y * side;
            tgt[(int)P.Spine] += w * bb.z;
            tgt[(int)P.SpineZ] += w * bb.w * side;
            tgt[(int)P.HeadY] -= w * (bb.x + bb.y) * side * 0.85f;
            tgt[(int)P.HeadX] += w * (guard ? 0.05f : -0.04f * o - 0.5f * bb.z);
        }

        // Chopping with the flint axe (2026-10-27 02:03, user: "for the axe tool use ... just use the slash from the right for it for now"):
        // each blow BlockInteractor swings (ChopAt) is the fighting's slash from the right (BlowPaths / BlowBody, Combat.Blow.SlashRight),
        // timed to the chopping - held drawn back at the path's start through ChopWind, swept through the path to ChopRecover (passing the
        // middle - the hit - about ChopLand 0.35 in), and carried back to the start by ChopCycle (ChopEvery 0.8), so blow runs into blow
        // while he keeps chopping. Eased in from the hold over ChopIn and back to it over ChopOut once the blows stop.
        // 02:15 "ok cut the swing in half": only the middle half of the slash is swept - ChopFrom to ChopTo along the path, the hit in the middle.
        // 02:23 "can we do a pick axe like motion": the overhead blow (Combat.Blow.Overhead) instead - raised above his head and brought
        // down in front - its first three quarters, ChopFrom 0 to ChopTo 0.75, so it stops striking out in front at about his waist.
        const float ChopCycle = 0.8f, ChopIn = 0.12f, ChopOut = 0.3f, ChopTurn = 32f;   // (01:39, user: "axefix" - their editor save turns the axe 32 degrees on its haft while chopping; it was 0 after "chopchop" (01:29), 31 before)
        // (wx 1.6 / 1.5 - 02:33 "rotate the axe in the hand so it sits strate with the arm": the haft in line with the forearm all the way)
        static readonly float[] ChopTop = { -2.4f, 0f, -0.45f, -1.3f, 1.6f, 0f }, ChopEnd = { -0.8f, 0f, -0.1f, -0.4f, 1.5f, 0f };
        float chopStart = -9f, chopEnv, chopW;
        void Chop(float dt, bool can)
        {
            chopW = 0f;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            bool axe = (L.heldKind == ItemKind.FlintAxe || L.heldKind == ItemKind.ScrapPickaxe || L.heldKind == ItemKind.ScrapAxe || L.heldKind == ItemKind.ScrapSword || L.heldKind == ItemKind.StoneHammer);
            if (placer != null && can && axe && placer.ChopAt > chopStart + 0.05f && Time.time - placer.ChopAt < 0.1f)
            {
                chopStart = placer.ChopAt; chopHeavyBlow = placer.LetGo01 >= 1f;
                // the sword let go drawn back: not chopped - jabbed (Poke, 2026-11-27 20:12)
                swordPoke = L.heldKind == ItemKind.ScrapSword && placer.LetGo01 > 0f && Time.time - placer.ToolLetGoAt < 0.15f;
                if (swordPoke) swordPokeAt = placer.ChopAt;
            }
            if (L.heldKind != ItemKind.ScrapSword) swordPoke = false;   // (a heavy let go - the chisel's own heavy hit, 23:36)
            float t = Time.time - chopStart;
            bool hammer = L.heldKind == ItemKind.StoneHammer;   // (its own quicker blow - HammerKeys, 2026-11-18 20:48)
            bool chiselHeavy = hammer && Chiselling && chopHeavyBlow;
            // (2026-11-25 16:54, user: "Lets have the hammer just use the same set as the axe and pick axe": the hammer swung with the axe's chop - its cycle, its
            //  ChopTurn, its aim - as the Flint Axe and the Scrap Pickaxe are; its own HammerTurn / HammerAimAt are gone (2026-11-27 cleanup). Only on the chisel (Chiselling)
            //  does it keep its own taps, at the chisel's 0.6 s - BlockInteractor's HammerEvery there, ChopEvery otherwise)
            float cycle = chiselHeavy ? ChiselHeavyKeys[ChiselHeavyKeys.Length - 1][0] : hammer && Chiselling ? HammerKeys[HammerKeys.Length - 1][0] : ChopCycle;
            bool on = can && axe && !swordPoke && t >= 0f && t <= cycle + 0.05f;
            chopEnv = Mathf.MoveTowards(chopEnv, on ? 1f : 0f, dt / (on ? ChopIn : ChopOut));
            // 03:14 "axe chop fix" (made by the user in the preview's animation editor): the axe turned ChopTurn degrees about its handle
            // while he chops, eased in and out with the swing - the holder's own spin about its length, mirrored by side as BladeSpin is
            if (axe && L.held != null) L.held.localRotation = Quaternion.Euler(90f + BladeTilt * Mathf.Rad2Deg, 0f, 0f) * Quaternion.Euler(0f, (BladeSpin * Mathf.Rad2Deg + (hammer && Chiselling ? 0f : ChopTurn) * Mathf.SmoothStep(0f, 1f, chopEnv)) * L.side, 0f);   // (the hammer turned HammerTurn on its haft - 2026-11-25; it wasn't, its face square to the blow - still not on the chisel, its face square on the butt)
            // the chisel's heavy hit drawn back (23:36, user: "lets also make a heavy hit for it"): held, the hammer drawn up and back off the
            // chisel's butt (ChiselDraw) as BlockInteractor.Heavy01 climbs and held there; let go, ChiselHeavyKeys take it from there
            // (23:42, user: "ok the heavy hit looks bag lets juts have him hold it back and let it go instead": no straining shake, no rearing back)
            if (hammer && Chiselling && !toolProne && placer != null && can && placer.Heavy01 > 0f && !on)
            {
                float hd = placer.Heavy01, wd = Mathf.SmoothStep(0f, 1f, hd * 3f), kd = Mathf.SmoothStep(0f, 1f, hd);
                chopEnv = Mathf.Max(chopEnv, wd);   // (so the blow let go carries on from here, not eased in again from the hold)
                float[] gd = new float[9]; var M0 = ChiselKeys[0];
                for (int ii = 1; ii <= 6; ii++) gd[ii] = M0[ii] + (ChiselDraw[ii - 1] - M0[ii]) * kd;
                gd[7] = M0[7] + (ChiselKeys[1][7] - M0[7]) * kd;
                ChiselSet(gd, wd); chopW = wd; return;
            }
            if (chopEnv <= 0f || !axe) return;
            float w = Mathf.SmoothStep(0f, 1f, chopEnv); chopW = w;
            t = Mathf.Clamp(t, 0f, cycle);
            if (hammer && Chiselling && !toolProne) { ChiselByKeys(chiselHeavy ? ChiselHeavyKeys : ChiselKeys, t, w); return; }   // (tapping the chisel - 21:32)
            // 2026-10-31 00:44 (user: "lets make better tool use for axe and shovel" - chose "keep overhead, heavier"; the Player Movement page's
            // chopInto): the same overhead blow with its weight in it. Each blow the axe is hauled up past the top (ChopOver: the shoulder
            // further back, the elbow folded more) as he rears back and turns away (ChopRear), held up there a beat, then brought down hard -
            // quickening all the way (a cube) - into the wood at ChopHit (BlockInteractor.ChopLand, 0.35 s), the body following it down
            // (ChopImpact: bent over it, turned into it, the head down); it jars there - bouncing back up ChopRecoil of the stroke and
            // shaking, settling - and is heaved back up to the top for the next. The arm goes straight from ChopTop to ChopEnd along the
            // stroke, no roll, the haft in line with the forearm (sy, sz and wy turned by side as the holds are).
            float sweep, over, lean;
            if (t < ChopRaised) { float u = Mathf.SmoothStep(0f, 1f, t / ChopRaised); sweep = 0f; over = u; lean = -u; }
            else if (t < ChopHold) { sweep = 0f; over = 1f; lean = -1f; }
            else if (t < ChopHit) { float u = (t - ChopHold) / (ChopHit - ChopHold), q = u * u * u; sweep = q; over = 1f - u; lean = -1f + 2f * q; }
            else if (t < ChopSettle) { float u = (t - ChopHit) / (ChopSettle - ChopHit); sweep = 1f - ChopRecoil * Mathf.Sin(Mathf.PI * u) * (1f - u * 0.3f) + ChopShake * Mathf.Sin(u * Mathf.PI * 5f) * (1f - u); over = 0f; lean = 1f; }
            else { float u = Mathf.SmoothStep(0f, 1f, (t - ChopSettle) / (ChopCycle - ChopSettle)); sweep = (1f - ChopRecoil * 0.3f) * (1f - u); over = 0f; lean = 1f - u; }
            // aimed (00:55, "lets make sure these can be angled for the players view and use when prone" - ToolAim): the whole stroke turned
            // about the shoulder to what he's aiming at; lying on his front, the arm's out ahead along the floor (ChopProneTop / End)
            bool prone = toolProne;
            ToolAim(prone, ChopAimAt, out float dp, out float dy, ToolAimProneChop);
            if (prone) dp = Mathf.Max(0f, dp);   // (lying: aimed up only - a low spot would drive the fist into the floor - 20:58)
            if (!prone) { ChopByKeys(t, w, dp, dy); return; }   // (standing: the user's own blow - ChopKeys)
            float[] top = prone ? ChopProneTop : ChopTop, end = prone ? ChopProneEnd : ChopEnd;
            float CL(int i) => top[i] + (end[i] - top[i]) * sweep + (prone ? ChopProneOver : ChopOver)[i] * over;
            ArmKey ak; ak.sx = CL(0) - dp; ak.sy = CL(1) * L.side; ak.sz = CL(2) * L.side + dy; ak.e = CL(3); ak.wx = CL(4); ak.wy = CL(5) * L.side; ak.slide = 0f; ak.slideIn = 0f;
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LC(P.LSx, ak.sx); LC(P.LSy, ak.sy); LC(P.LSz, ak.sz); LC(P.LE, ak.e); LC(P.LWx, ak.wx); LC(P.LWy, ak.wy);
            L.slideTgt += (ak.slide - L.slideTgt) * w;
            L.slideInTgt += (ak.slideIn - L.slideInTgt) * w;
            if (prone) { tgt[(int)P.HeadX] -= w * 0.1f * Mathf.Max(0f, lean); return; }   // (lying: just the arm, the head up a touch to watch it)
            float side = L.shoulder.localPosition.x >= 0f ? 1f : -1f;
            float[] bd = lean < 0f ? ChopRear : ChopImpact; float k = Mathf.Abs(lean) * w * (lean > 0f ? Mathf.Clamp(1f - dp / 1.2f, 0f, 1.3f) : 1f);   // (spine, chest turn, pelvis turn, head down, spine side-bend - bent over less into a high blow, more into a low one)
            tgt[(int)P.Spine] += k * bd[0];
            tgt[(int)P.ChestY] += k * bd[1] * side;
            tgt[(int)P.PelvisY] += k * bd[2] * side;
            tgt[(int)P.HeadX] += k * bd[3];
            tgt[(int)P.SpineZ] += k * bd[4] * side;
            tgt[(int)P.HeadY] -= k * bd[1] * side * 0.85f;
        }
        // (the heavier blow's timing, from the click - the hit at ChopLand - and its weight: ChopOver added to the arm at the top, ChopRear /
        // ChopImpact the body reared back / bent over (spine, chest turn, pelvis turn, head down, spine side-bend), the jar's bounce and shake)
        // 2026-11-01 01:29 (user: "yes theres a saved chopchop animation modafication in the artifact"): the blow the user made in the Player
        // Movement page's animation editor ("chopchop", edited from the heavy overhead chop above), played as it is when standing - the same haul
        // up past the top, a beat, the slam (landing at 0.333 s) and the heave back up, but the wrist kept straight all the way (about 0; it was
        // bent 1.6 to lay the haft along the forearm) so the axe stands out from the fist as it's swung, and unturned on its haft (ChopTurn 0).
        // Keys: t, the arm (sx, sz, e, wx - sz turned by side as the holds are), then the body as offsets from the hold (spine, chest turn, hips
        // turn, head nod, head turn, side-bend - the turns by the side), eased between keys as the editor plays them. Aimed as before (ToolAim,
        // ChopAimAt re-measured where this blow strikes of itself); lying down keeps ChopProneTop / End.
        static readonly float[][] ChopKeys = { new[] { 0f, -2.41f, -0.454f, -1.308f, 0.06f, 0f, 0f, 0f, 0f, 0f, 0f }, new[] { 0.183f, -2.701f, -0.531f, -1.55f, 0f, -0.136f, 0.213f, 0.058f, -0.097f, -0.185f, 0f }, new[] { 0.25f, -2.428f, -0.465f, -1.36f, 0.06f, -0.111f, 0.174f, 0.047f, -0.079f, -0.153f, 0f }, new[] { 0.283f, -2.029f, -0.374f, -1.118f, -0.09f, -0.053f, 0.083f, 0.023f, -0.038f, -0.076f, 0f }, new[] { 0.317f, -1.314f, -0.215f, -0.698f, 0f, 0.14f, -0.071f, -0.022f, 0.091f, 0.055f, 0.016f }, new[] { 0.333f, -0.804f, -0.102f, -0.402f, -0.24f, 0.342f, -0.166f, -0.052f, 0.222f, 0.135f, 0.04f }, new[] { 0.433f, -0.85f, -0.112f, -0.427f, 0.03f, 0.344f, -0.167f, -0.052f, 0.223f, 0.134f, 0.04f }, new[] { 0.533f, -1.07f, -0.16f, -0.551f, -0.06f, 0.293f, -0.143f, -0.045f, 0.19f, 0.113f, 0.034f }, new[] { 0.667f, -1.954f, -0.354f, -1.048f, 0.09f, 0.101f, -0.053f, -0.016f, 0.066f, 0.034f, 0.011f }, new[] { 0.767f, -2.39f, -0.449f, -1.293f, 0.06f, 0.007f, -0.008f, -0.002f, 0.005f, -0.005f, 0f }, new[] { 0.8f, -2.41f, -0.454f, -1.308f, 0f, 0f, 0f, 0f, 0f, 0f, 0f } };
        // swinging the Stone Hammer (2026-11-18 20:48, user: "Lets do swinging for the hammer"; BlockInteractor's HammerEvery 0.6 / HammerLand 0.3):
        // a quicker, tighter blow than the axe's - not hauled up behind his head but cocked up beside it, the elbow up and the head dropped back
        // over his shoulder (0.12 s), a beat, then brought down from the elbow with the wrist snapping through (landing 0.3 s) - the handle about
        // level and the stone's face down at the strike, out in front at his waist (not turned on its haft as the axe is); it rebounds a little
        // off what it hit and comes back up to the top for the next. Same keys as ChopKeys (t,
        // sx, sz, e, wx, then spine, chest turn, hips turn, head nod, head turn, side-bend - offsets from the hold), aimed by ToolAim at
        // HammerAimAt (where it strikes of itself, measured on the Player Movement page's rig); lying down it uses the axe's prone chop
        static readonly float[][] HammerKeys = {
            new[] { 0f, -1.1f, -0.15f, -1.5f, 0.4f, 0f, 0f, 0f, 0f, 0f, 0f },
            new[] { 0.12f, -1.25f, -0.22f, -1.8f, -0.1f, -0.06f, 0.1f, 0.03f, -0.05f, -0.08f, 0f },
            new[] { 0.18f, -1.25f, -0.22f, -1.8f, -0.1f, -0.06f, 0.1f, 0.03f, -0.05f, -0.08f, 0f },
            new[] { 0.25f, -0.85f, -0.02f, -1.2f, 0.6f, 0.03f, 0.02f, 0f, 0.03f, 0f, 0f },
            new[] { 0.3f, -0.45f, 0.2f, -0.65f, 1.3f, 0.14f, -0.08f, -0.02f, 0.14f, 0.05f, 0.01f },
            new[] { 0.36f, -0.5f, 0.17f, -0.72f, 1.22f, 0.12f, -0.06f, -0.01f, 0.12f, 0.04f, 0f },
            new[] { 0.45f, -0.85f, -0.05f, -1.2f, 0.7f, 0.06f, 0f, 0f, 0.06f, 0f, 0f },
            new[] { 0.6f, -1.1f, -0.15f, -1.5f, 0.4f, 0f, 0f, 0f, 0f, 0f, 0f } };
        // the hammer and chisel (2026-11-18 21:32, user: "Lets do a hammer and chisel animation"; BlockInteractor's Chiselling): the Stone
        // Hammer in the right hand (L) and the Rot Iron Chisel in the left (R). The chisel arm held (ChiselArm: Sx, Sy, Sz, E, Wx, Wy - Sy, Sz,
        // Wy by the side), the chisel point down (ToolGripped holds it so) onto what's in front of him at his middle; the hammer choked up its
        // handle HammerChoke sixteenths (its model slid back along its length in the fist) so its head reaches the chisel's butt, tapping it:
        // ChiselKeys (t, Sx, Sy, Sz, E, Wx, Wy, head nod) - ready, a short lift from the elbow (0.15 s), a beat, down onto the butt as the blow
        // lands (0.3 s), a little rebound, ready again (0.6 s, HammerEvery). Found by search on the Player Movement page's rig (each fist where
        // it must be to within about 0.03)
        // (21:57, user: "Ok lets have him turn his chest so it can look better and have less clipping": the chest turned ChiselChest so his left
        // side leads - the chisel arm out ahead, the hammer arm back and across with the hammer's handle across in front of him - the head turned
        // back to the work, and the arms found again with that turn, kept out of his body and each other)
        // (22:36, user: "Lets work on that clipping": what was left - the right elbow tucked into his side, the hammer's head brushing the left
        // forearm - kept clear of in a new search: the right elbow out from his side, the chisel a little flatter, about 25 degrees down)
        // (22:44, user: "Can we turn the hammer upright": the handle stands straight up and its face swings level into the chisel's butt; the chisel
        // held flatter to meet it, about 12 degrees down)
        // (22:51, user: "Can we lift the arms up to help give thim some roo[m]": the work raised about 0.14 and out 0.04 so both arms come up
        // clear of his body; the chisel now near level, the hammer still upright)
        // (23:03, user: "Can we push out the arms some": the work pushed out about 0.09 more in front of him, the arms reaching out)
        // (23:10, user: "Lets tilt the hammer some": the handle leaned about 19 degrees forward at the top, face angled down; the chisel dips
        // to meet it, about 19 degrees down; the lift kept short so the handle's foot stays out of his belly)
        // (23:23, user: "Lets push the chisel down in the grip and have the hammer acualty meet the end of the chissel": the chisel slid 1/32
        // down in the fist (HeldChiselOn -1); the hammer's face now lands on the butt, the chisel hand drawn in about 0.04 so it reaches)
        // (02:53, user: "can we push the arms forward some": the chisel arm reaching further out, the elbow straighter - its edge 0.063 further
        // out in front of him, a little flatter, about 14 degrees down)
        static readonly float[] ChiselArm = { -0.762f, 0.633f, -0.301f, -0.75f, -0.916f, 0.409f };
        const float ChiselChest = 0.6f;   // (22:30, user: "Lets rotate hom more to fix the clipping": 0.6, was 0.35 - the arms found again with it, their clipping about a third)
        // (22:10, user: "Lets try to line them up better": the hammer's face - its stone's +z face, centred at (8, -5) in its sixteenths; it had been
        // taken at (11, -5), 3/16 too far along - set square on the chisel's butt at the strike (to within about 0.015), lifted 0.13 straight up the
        // chisel's line and brought down along it, a key part way down (0.27 s) on the line too)
        // (00:47, user: "yhe hammer clips thru the hand": choked up 9/16 the fist sat against the hammer's rope collar and head - now HammerChoke 6,
        // the fist 3.6/16 down the handle clear of them, and these keys found again with it so its face still lands on the butt; the lift
        // 0.034 off it, kept a little short so the longer reach of the hammer's head stays out of his face)
        // (01:13, user: "lets re aline the chisel with the end of the hammer": the hammer set on its own handle (HammerHandleMid) put its face
        // 0.025 to the side of the butt - these keys found again so the face's middle lands on the butt's)
        // (02:40, user: "can we angle the hammer handle to the right some to let the arms lower in angle when chiseling": the handle tilted
        // about 30 degrees, its foot out to his right (the head toward the chisel), so turning the arms down no longer swings the foot into his
        // belly - these keys found again with it, the face still on the butt (about 13 degrees off square), the lift kept short for his head)
        // (02:53, user: "can we push the arms forward some": found again with the chisel's edge about 0.063 further out - the face on the
        // butt within 9 degrees of square, clear of his body and his head everywhere)
        static readonly float[][] ChiselKeys = {
            new[] { 0f, -0.239f, 1.304f, -0.534f, -1.356f, 0.471f, -0.353f, 0.13f },
            new[] { 0.15f, -0.18f, 1.237f, -0.528f, -1.474f, 0.542f, -0.275f, 0.11f },
            new[] { 0.2f, -0.18f, 1.237f, -0.528f, -1.474f, 0.542f, -0.275f, 0.11f },
            new[] { 0.27f, -0.239f, 1.304f, -0.534f, -1.356f, 0.471f, -0.353f, 0.14f },
            new[] { 0.3f, -0.442f, 1.398f, -0.428f, -1.204f, 0.436f, -0.456f, 0.17f },
            new[] { 0.36f, -0.32f, 1.342f, -0.492f, -1.295f, 0.457f, -0.394f, 0.15f },
            new[] { 0.6f, -0.239f, 1.304f, -0.534f, -1.356f, 0.471f, -0.353f, 0.13f } };
        static readonly Vector2 HammerHandleMid = new Vector2(-5f, 0f);   // (the Stone Hammer's handle's middle, y and z in its sixteenths - 01:03)
        const float HammerChoke = 6f;   // (00:47: was 9 - the fist was up against the hammer's rope and head)
        bool Chiselling => L.heldKind == ItemKind.StoneHammer && R.heldKind == ItemKind.RotIronChisel;
        Transform hamModel; Vector3 hamBase; float hamChoke;
        void HammerGrip(float dt)
        {
            if (hamModel == null) return;
            hamChoke = Mathf.MoveTowards(hamChoke, Chiselling ? 1f : 0f, dt * 5f);
            hamModel.localPosition = hamBase - hamModel.localRotation * new Vector3(HammerChoke / 16f * hamChoke, 0f, 0f) * HeldAxeScale;
        }
        void ChiselByKeys(float[][] K, float t, float w)
        {
            t = Mathf.Clamp(t, 0f, K[K.Length - 1][0]);
            int j = 0; while (j < K.Length - 2 && t > K[j + 1][0]) j++;
            float u = Mathf.SmoothStep(0f, 1f, (t - K[j][0]) / (K[j + 1][0] - K[j][0]));
            float[] g = new float[9];
            for (int i = 1; i < K[j].Length && i < 9; i++) g[i] = K[j][i] + (K[j + 1][i] - K[j][i]) * u;
            ChiselSet(g, w);
        }
        // (one moment of the hammer and chisel: g = _, Sx, Sy, Sz, E, Wx, Wy of the hammer arm, head nod, spine - then aimed)
        void ChiselSet(float[] g, float w)
        {
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LC(P.LSx, g[1]); LC(P.LSy, g[2] * L.side); LC(P.LSz, g[3] * L.side); LC(P.LE, g[4]); LC(P.LWx, g[5]); LC(P.LWy, g[6] * L.side);
            L.slideTgt += (0f - L.slideTgt) * w;
            L.slideInTgt += (0f - L.slideInTgt) * w;
            tgt[(int)P.HeadX] += (g[7] - tgt[(int)P.HeadX]) * w;
            tgt[(int)P.Spine] += g[8] * w;   // (a heavy: reared back drawing it, bent into the blow)
            ToolAim(false, ChiselAimAt, out float dp, out float dy);
            float lean = Mathf.Min(ChiselLeanMax, Mathf.Max(0f, -dp) * ChiselLean), d = Mathf.Min(ChiselDown, -dp - lean);   // (a low one: the arms turned down, at most ChiselDown - 02:40)
            tgt[(int)P.LSx] += d * w; tgt[(int)P.RSx] += d * w;
            tgt[(int)P.Spine] += lean * w; tgt[(int)P.HeadX] += d * 0.7f * w;
        }
        static readonly Vector3 ChiselAimAt = new Vector3(0.115f, 1.307f, 0.657f);   // (where the chisel's edge is of itself - moved out with the arms 02:53)
        // the chisel's heavy hit (23:36, user: "lets also make a heavy hit for it"; BlockInteractor's heavy - held to HeavyFull, let go: twice the
        // breaking, 2 uses off the hammer; the hammer's blow still lands HammerLand 0.3 after): held, drawn back to ChiselDraw; let go,
        // ChiselHeavyKeys (t, the hammer arm, head nod, spine). (Tried and dropped since: a big wind-up with a strain and the body thrown in,
        // drawn up and back - into his face - out to the side, turned to look at the chisel, and raised up beside his head.)
        static readonly float[] ChiselDraw = { -0.18f, 1.237f, -0.528f, -1.474f, 0.542f, -0.275f };   // (the light tap's own lift - 00:21; refitted 00:47, 01:13, 02:40, 02:53)
        // (00:21, user: "let keep it the same as the light hit just held back longer": the light tap itself - its lift (ChiselKeys' 0.15 s
        // key) held while the button is, and let go the rest of the tap as it is: still lifted to 0.2 s, ready at 0.27 s, onto the butt at 0.3 s,
        // its rebound, ready - the light tap's own keys from its lift on)
        static readonly float[][] ChiselHeavyKeys = {
            new[] { 0f, -0.18f, 1.237f, -0.528f, -1.474f, 0.542f, -0.275f, 0.11f, 0f },
            new[] { 0.2f, -0.18f, 1.237f, -0.528f, -1.474f, 0.542f, -0.275f, 0.11f, 0f },
            new[] { 0.27f, -0.239f, 1.304f, -0.534f, -1.356f, 0.471f, -0.353f, 0.14f, 0f },
            new[] { 0.3f, -0.442f, 1.398f, -0.428f, -1.204f, 0.436f, -0.456f, 0.17f, 0f },
            new[] { 0.36f, -0.32f, 1.342f, -0.492f, -1.295f, 0.457f, -0.394f, 0.15f, 0f },
            new[] { 0.6f, -0.239f, 1.304f, -0.534f, -1.356f, 0.471f, -0.353f, 0.13f, 0f } };
        bool chopHeavyBlow;
        // (2026-11-19 02:35, user: "lets get rid of the bending when using the hammer and chisel": ChiselLeanMax 0 - no bending over into a low
        // block any more; the arms still never turn down (the hammer's foot would swing into his belly), so a low one is cut at his own height)
        const float ChiselLean = 1f, ChiselLeanMax = 0f;
        // (02:40: with the handle tilted its foot clears his belly, so a low block turns both arms down - together, the hammer still on the
        // butt - by up to ChiselDown; clean on the page's rig to 0.25, the foot grazing him past about 0.3)
        const float ChiselDown = 0.25f;
        void ChopByKeys(float t, float w, float dp, float dy) => KeysBlow(ChopKeys, t, w, dp, dy);
        void KeysBlow(float[][] K, float t, float w, float dp, float dy)
        {
            t = Mathf.Clamp(t, 0f, K[K.Length - 1][0]);
            int j = 0; while (j < K.Length - 2 && t > K[j + 1][0]) j++;
            float u = Mathf.SmoothStep(0f, 1f, (t - K[j][0]) / (K[j + 1][0] - K[j][0]));
            float G(int i) => K[j][i] + (K[j + 1][i] - K[j][i]) * u;
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            LC(P.LSx, G(1) - dp); LC(P.LSy, 0f); LC(P.LSz, G(2) * L.side + dy); LC(P.LE, G(3)); LC(P.LWx, G(4)); LC(P.LWy, 0f);
            L.slideTgt += (BlowSlide * KBend01(K, G(5)) - L.slideTgt) * w;   // (the shoulder rolled forward into the blow as he bends into it - 03:21)
            L.slideInTgt += (0f - L.slideInTgt) * w;
            float side = L.shoulder.localPosition.x >= 0f ? 1f : -1f, f = w * (G(5) > 0f ? Mathf.Clamp(1f - dp / 1.2f, 0f, 1.3f) : 1f);   // (bent over less into a high blow, more into a low one)
            tgt[(int)P.Spine] += f * G(5);
            tgt[(int)P.ChestY] += f * G(6) * side;
            tgt[(int)P.PelvisY] += f * G(7) * side;
            tgt[(int)P.HeadX] += f * G(8);
            tgt[(int)P.HeadY] += f * G(9) * side;
            tgt[(int)P.SpineZ] += f * G(10) * side;
        }
        const float ChopRaised = 0.16f, ChopHold = 0.2f, ChopHit = 0.35f, ChopSettle = 0.47f, ChopRecoil = 0.08f, ChopShake = 0f;   // (01:05, user: "lets make them less twitchy": a gentler jar - the bounce 0.08 of the stroke, no shake; were 0.14 and 0.05)
        static readonly float[] ChopOver = { -0.3f, 0f, -0.08f, -0.25f, 0.1f, 0f }, ChopRear = { -0.14f, 0.22f, 0.06f, -0.1f, 0f }, ChopImpact = { 0.34f, -0.16f, -0.05f, 0.22f, 0.04f };
        // lying on his front (00:55, "use when prone"): the arm swung out ahead past his head (Sx round past -PI) - raised up off the floor at
        // the top, down to the floor ahead at the end (the preview's CHOP_PRONE)
        // lying on his front: short hacks from the elbow (2026-11-29 20:10, user: "lets work on a prone axe swing" - chose "Short hacks from the elbow").
        //  The upper arm still, out ahead and down, the elbow on the floor; only the forearm chops - folded up at the top, the haft up and a touch back,
        //  then hacked down, the wrist snapped forward, the axe's edge on the floor 0.93 ahead of the shoulder. The haul at the top (ChopProneOver) only
        //  folds the elbow more and cocks the wrist back - no shoulder. The page's CHOP_PRONE. (Was top { -3.6, 0, -0.2, -1.25, 1.5, 0 },
        //  end { -2.38, 0, -0.12, -0.25, 1.45, 0 }, with half of ChopOver.)
        // (20:27, user: "Lets keep the wrist straight" - chose "Fixed wrist, no flick": a truly straight wrist stands the haft up out of the fist and
        //  can't reach the floor lying flat, so the wrist is held at one angle all through (wx 1.8, the haft about along the forearm) and only the
        //  elbow moves; refitted - the elbow on the floor, the edge on the floor ahead. Was top wx 1.55, end wx 2.051, wy -0.04, the haul cocking the wrist.)
        // (20:47, user: "No i mean keep the wrist straight with the arm": the haft exactly in line with the forearm all through - wx pi/2, wy 0;
        //  refitted: the elbow on the floor, the edge on the floor just under a metre-block ahead. Was wx 1.8)
        // (20:58, user: "Keep the wrist like this" - a picture of the hand hanging straight on from the forearm: the wrist straight, wx 0, wy 0, all
        //  through. The haft then stands crosswise out of the fist and can't reach the floor lying flat, so the blow lands on the near face of the
        //  block ahead, 0.47 up and 0.92 ahead of the shoulder, edge forward (ToolAimProneChop). Top: the forearm folded up, the haft back over him;
        //  hit: the forearm out ahead along the floor, the haft up. Aimed only upward from there - never down into the floor. Was wx 1.571.)
        static readonly float[] ChopProneTop = { -2.473f, 0f, -0.12f, -1.6f, 0f, 0f }, ChopProneEnd = { -2.473f, 0f, -0.12f, -0.089f, 0f, 0f };
        static readonly float[] ChopProneOver = { 0f, 0f, 0f, -0.2f, 0f, 0f };

        // Aiming the tools' strokes (2026-10-31 00:55, user: "lets make sure these can be angled for the players view and use when prone"; the
        // preview's toolAim): each blow - the axe's chop, the shovel's scoop - is swung at what he's looking at (BlockInteractor.AimPoint):
        // dp, how far that is above or below where the stroke strikes of itself (in pitch from the shoulder: the whole stroke turned that much
        // on the shoulder's swing, Sx), and dy, how far to his side or across (in the chest's own across, as the punch aims: added to the
        // shoulder's out/in, Sz). Where each strikes of itself was measured in the preview, in the model's units from his feet in the body's
        // own frame (x toward the arm's side): the axe's head (ChopAimAt), the shovel blade's tip (DigAimAt); lying on his front, from the
        // shoulder ahead (ToolAimProne: across, height, ahead of the shoulder). Each held within ToolAimMax.
        static readonly Vector3 ChopAimAt = new Vector3(0.13f, 1.34f, 0.8f),   /* (the chopchop blow's own strike, out from a straight wrist - 2026-11-01; was 0.18, 0.69, 0.78) */ DigAimAt = new Vector3(0.26f, 0.26f, 0.53f), ToolAimProne = new Vector3(0.33f, 0f, 0.93f), ToolAimProneChop = new Vector3(0.33f, 0.47f, 0.915f);   // (the prone chop's own strike - 2026-11-29 20:58)
        static readonly Vector2 ToolAimMax = new Vector2(1.1f, 0.9f);
        bool toolProne;
        // (01:05, "lets make them less twitchy": the aim followed smoothly - eased toward where he's looking over about ToolAimEase seconds, so
        // the stroke doesn't jerk with every small turn of the view; picked up from where it is when a tool starts swinging)
        const float ToolAimEase = 0.18f;
        Vector2 toolAimSm; float toolAimAt = -9f;
        void ToolAim(bool prone, Vector3 def, out float dp, out float dy, Vector3? proneAt = null)
        {
            ToolAimRaw(prone, def, out float rp, out float ry, proneAt);
            if (Time.time - toolAimAt > 0.25f) toolAimSm = new Vector2(rp, ry);   // (a fresh start: straight there)
            else if (Time.time != toolAimAt) toolAimSm = Vector2.Lerp(toolAimSm, new Vector2(rp, ry), 1f - Mathf.Exp(-(Time.time - toolAimAt) / ToolAimEase));
            toolAimAt = Time.time;
            dp = toolAimSm.x; dy = toolAimSm.y;
        }
        void ToolAimRaw(bool prone, Vector3 def, out float dp, out float dy, Vector3? proneAt = null)
        {
            dp = dy = 0f;
            if (placer == null) return;
            Vector3 sh = root.InverseTransformPoint(L.shoulder.position), at = root.InverseTransformPoint(placer.AimPoint);
            float sideX = sh.x >= 0f ? 1f : -1f;   // (toward the arm's side)
            Vector3 pa = proneAt ?? ToolAimProne;   // (the prone chop has its own - ToolAimProneChop)
            Vector3 d0 = prone ? new Vector3(pa.x * sideX, pa.y, sh.z + pa.z) : new Vector3(def.x * sideX, def.y, def.z);
            float Pitch(Vector3 v) { var d = v - sh; return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude); }
            float Across(Vector3 v) { var c = (chest.InverseTransformPoint(root.TransformPoint(v)) - L.shoulder.localPosition).normalized; return Mathf.Asin(Mathf.Clamp(c.x, -1f, 1f)); }
            dp = Mathf.Clamp(Pitch(at) - Pitch(d0), -ToolAimMax.x, ToolAimMax.x);
            dy = Mathf.Clamp(Across(at) - Across(d0), -ToolAimMax.y, ToolAimMax.y);
        }

        // Digging with the wooden shovel (2026-10-31 00:44, user: "lets make better tool use for axe and shovel" - chose "stab and scoop"; it
        // used the punch; the Player Movement page's digInto): one-handed, each scoop BlockInteractor makes (DigAt, one every ShovelEvery
        // 0.45) the blade is jabbed down into the ground ahead - landing at ShovelLand, 0.2 s - levered up out of it and flicked back toward
        // him, then drawn back up for the next. DigKeys: time, then the arm (sx, sz, e, wx - sy and wy 0; sz turned by side as the holds
        // are) and the body (spine bent over, chest turned, head down, and squat: each thigh forward that much, the shin back twice it, the
        // foot kept flat, the hips dropped so the feet stay under them - thigh 0.45, shin 0.42). Eased in over DigIn, out over DigOut.
        // The jab's arm, bend and knees were found by search in the preview: the blade's tip as low ahead as he reaches.
        const float DigEvery = 0.6f, DigIn = 0.15f, DigOut = 0.3f;   // (0.6 since 2026-11-01 23:46, user: "also make the flick slower": the flick up toward him now 0.22 s (0.28 - 0.5), was 0.09; back to ready by 0.6 - BlockInteractor.ShovelEvery with it; was 0.45)
        static readonly float[][] DigKeys =
        {
            // (01:05, "lets make them less twitchy": he stays bent over it while he digs - the body barely bobbing, the arm doing the work;
            // it straightened and dipped every scoop, 0.45 s)
            new[] { 0f, -0.45f, -0.1f, -0.5f, 1.4f, 0.55f, 0.02f, 0.27f, 0.5f },     // (ready: the hand low ahead of his hip, the blade down ahead)
            new[] { 0.2f, -0.75f, -0.05f, -0.13f, 1.23f, 0.65f, -0.04f, 0.3f, 0.6f },  // (jabbed in)
            new[] { 0.28f, -0.7f, -0.05f, -0.25f, 0.7f, 0.63f, -0.03f, 0.3f, 0.58f },  // (levered: the handle down, the blade up out of it)
            new[] { 0.5f, -1.15f, -0.18f, -1f, 0.4f, 0.55f, 0.05f, 0.26f, 0.5f },     // (flicked back up toward him, the earth off)
            new[] { 0.6f, -0.45f, -0.1f, -0.5f, 1.4f, 0.55f, 0.02f, 0.27f, 0.5f },
        };
        // lying on his front (00:55): the same scoop with the arm out ahead along the floor - time, sx, sz, e, wx (the rest unused) - the
        // preview's DIG_PRONE
        static readonly float[][] DigProneKeys =
        {
            new[] { 0f, -2.6f, -0.12f, -0.65f, 1.4f, 0f, 0f, 0f, 0f },
            new[] { 0.2f, -2.38f, -0.06f, -0.1f, 1.3f, 0f, 0f, 0f, 0f },
            new[] { 0.28f, -2.42f, -0.06f, -0.25f, 0.75f, 0f, 0f, 0f, 0f },
            new[] { 0.5f, -3f, -0.18f, -1f, 0.4f, 0f, 0f, 0f, 0f },
            new[] { 0.6f, -2.6f, -0.12f, -0.65f, 1.4f, 0f, 0f, 0f, 0f },
        };
        float digStart = -9f, digEnv, digW;

        // Eating (2026-10-31 02:29, user: "ok let do holding meat and eating animatons" - chose "bite and chew"; the Player Movement page's
        // eatInto; 03:04, just the bite; 03:06, slower). 03:08, user: "lets have him eat the food so its gone like mincraft": Right Mouse
        // held with food in hand (BlockInteractor.EatHeld) - he raises it to his mouth (EatMouth, over EatUp) and eats at it, bite after bite
        // (EatBites a second: the head working, the hand nudging it in, crumbs falling), the piece shrinking a third at a time
        // (BlockInteractor.EatProgress) till, held EatSeconds, it's gone; still held, he goes straight on to the next. Let go, or the last
        // one eaten, and the arm goes back down (EatDown). The right arm (L) and the head; the mouth key found by search in the preview:
        // sx, sy, sz, e, wx, wy (sy, sz and wy turned by side as the holds are), head.
        const float EatUp = 0.3f, EatDown = 0.35f, EatBites = 3.5f;
        static readonly float[] EatMouth = { -1.17f, 0.5f, 0.37f, -1.65f, -0.45f, 0.85f, 0.1f };
        float eatEnv, eatW; int eatBite = -1;
        readonly float[] eatBase = new float[7], eatK = new float[7];
        void Eat(float dt, bool can)
        {
            eatW = 0f;
            if (placer == null) return;   // (Grab finds it)
            float held = can ? placer.EatHeld : 0f;
            bool on = held > 0f;
            eatEnv = on ? Mathf.Clamp01(held / EatUp) : Mathf.MoveTowards(eatEnv, 0f, dt / EatDown);
            MeatShrink(1f);   // (2026-11-25 22:44, user: "instead of shrinking it when eating lets just have it go away": whole till eaten, then gone with the stack - it was MeatLeft of it each third of the way through)
            if (!on) eatBite = -1;
            if (eatEnv <= 0f) return;
            eatW = 1f;
            float sd = L.side;
            eatBase[0] = tgt[(int)P.LSx]; eatBase[1] = tgt[(int)P.LSy] * sd; eatBase[2] = tgt[(int)P.LSz] * sd; eatBase[3] = tgt[(int)P.LE]; eatBase[4] = tgt[(int)P.LWx]; eatBase[5] = tgt[(int)P.LWy] * sd; eatBase[6] = tgt[(int)P.HeadX];
            float u = Mathf.SmoothStep(0f, 1f, eatEnv);
            for (int i = 0; i < 7; i++) eatK[i] = eatBase[i] + (EatMouth[i] - eatBase[i]) * u;
            float bob = on && held > EatUp ? Mathf.Sin((held - EatUp) * 2f * Mathf.PI * EatBites) : 0f, push = Mathf.Max(0f, bob);
            tgt[(int)P.LSx] = eatK[0] - 0.05f * push; tgt[(int)P.LSy] = eatK[1] * sd; tgt[(int)P.LSz] = eatK[2] * sd; tgt[(int)P.LE] = eatK[3] - 0.06f * push; tgt[(int)P.LWx] = eatK[4]; tgt[(int)P.LWy] = eatK[5] * sd;
            tgt[(int)P.HeadX] = eatK[6] + 0.06f * bob;
            if (on && held > EatUp)
            {
                int nb = (int)((held - EatUp) * EatBites);
                if (nb != eatBite) { eatBite = nb; if (shown) Crumbs(head.TransformPoint(new Vector3(0f, 0.03f, 0.14f)), L.heldKind); }
            }
        }

        // the held piece shrinking as it's eaten (left: of its whole size), its end in the hand staying put - HoldIn's "Held Meat" placing
        Transform shrunkOf; float shrunkLeft = 1f;
        void MeatShrink(float left)
        {
            var t = L.held;
            if (t == null || t.name != "Held Meat") { shrunkOf = null; return; }
            if (t == shrunkOf && Mathf.Approximately(left, shrunkLeft)) return;
            var mf = t.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            shrunkOf = t; shrunkLeft = left;
            var b = mf.sharedMesh.bounds;
            float size = MeatGripSize * left, full = b.size.x * MeatGripSize, len = b.size.x * size, th = b.size.y * size;
            t.localScale = Vector3.one * size;
            t.localPosition = new Vector3((MeatPalm + th / 2f + 0.002f) * L.side, MeatDown, MeatEdge - Mathf.Min(full * MeatGripIn, MeatInHand) + len / 2f) - t.localRotation * (b.center * size);
            t.localPosition += new Vector3(L.meatFix.x * L.side, L.meatFix.y, L.meatFix.z);   // (MeatFix, as HoldIn placed it)
        }

        // crumbs of it falling from his mouth as he eats - a few each bite, tumbling down and gone in under a second (the page's crumbBurst)
        struct Crumb { public Transform t; public Vector3 v; public float life; }
        readonly List<Crumb> crumbs = new List<Crumb>();
        static Material crumbRaw, crumbCooked, crumbSpoiled, crumbPlain;
        // (2026-11-26 00:30, user: "lets make shur the particals match the item": each crumb a colour picked from the eaten piece's own picture -
        //  its texture sampled at the middle of its faces, times its material's colour - so a burnt monster cut drops black-brown bits, a dried one
        //  dark red, spoiled meat green-grey; it was one of three colours (raw, cooked, spoiled) for everything. Worked out once per held piece;
        //  the old three colours if the piece has no readable picture. The Player Movement page's itemColours.)
        readonly List<Color> crumbCols = new List<Color>(); Transform crumbColsOf; MaterialPropertyBlock crumbBlock;
        void CrumbColours()
        {
            var t = L.held;
            if (t == crumbColsOf) return;
            crumbColsOf = t; crumbCols.Clear();
            if (t == null) return;
            var mf = t.GetComponentInChildren<MeshFilter>();
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mf.sharedMesh == null) return;
            var mesh = mf.sharedMesh; var mats = mr.sharedMaterials;
            if (mats == null || mats.Length == 0 || !mesh.isReadable) return;
            var uvs = new List<Vector2>(); mesh.GetUVs(0, uvs);
            if (uvs.Count == 0) return;
            int total = 0;
            for (int sub = 0; sub < mesh.subMeshCount; sub++) total += (int)mesh.GetIndexCount(sub) / 3;
            int step = Mathf.Max(1, total / 48);
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var mat = mats[Mathf.Min(sub, mats.Length - 1)];
                if (mat == null) continue;
                var tex = mat.mainTexture as Texture2D;
                if (tex == null || !tex.isReadable) continue;
                Color tint = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.HasProperty("_Color") ? mat.color : Color.white;
                var tris = mesh.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3 * step)
                {
                    Vector2 uv = (uvs[tris[i]] + uvs[tris[i + 1]] + uvs[tris[i + 2]]) / 3f;
                    var c = tex.GetPixel(Mathf.Clamp((int)(uv.x * tex.width), 0, tex.width - 1), Mathf.Clamp((int)(uv.y * tex.height), 0, tex.height - 1));
                    if (c.a < 0.5f) continue;
                    c *= tint; c.a = 1f;
                    crumbCols.Add(c);
                }
            }
        }
        void Crumbs(Vector3 at, ItemKind kind)
        {
            CrumbColours();
            if (crumbCols.Count > 0)
            {
                if (crumbPlain == null)
                {
                    var psh = Shader.Find("Universal Render Pipeline/Simple Lit");
                    if (psh == null) psh = Shader.Find("Universal Render Pipeline/Lit");
                    if (psh == null) psh = Shader.Find("Standard");
                    crumbPlain = new Material(psh) { name = "Crumbs", color = Color.white };
                }
                if (crumbBlock == null) crumbBlock = new MaterialPropertyBlock();
                var prot = transform.rotation;
                for (int i = 0; i < 4; i++)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    g.name = "Crumb";
                    var col = g.GetComponent<Collider>(); if (col != null) Destroy(col);
                    var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = crumbPlain; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    var cc = crumbCols[Random.Range(0, crumbCols.Count)];
                    crumbBlock.Clear(); crumbBlock.SetColor("_BaseColor", cc); crumbBlock.SetColor("_Color", cc); r.SetPropertyBlock(crumbBlock);
                    g.transform.position = at; g.transform.localScale = Vector3.one * 0.015f;
                    crumbs.Add(new Crumb { t = g.transform, v = prot * new Vector3((Random.value - 0.5f) * 0.5f, 0.25f + Random.value * 0.4f, 0.15f + Random.value * 0.4f), life = 0.8f });
                }
                return;
            }
            ref Material m = ref crumbCooked;
            Color c = new Color(0.42f, 0.23f, 0.12f);
            if (kind == ItemKind.RawMeat) { m = ref crumbRaw; c = new Color(0.54f, 0.18f, 0.16f); }
            else if (kind == ItemKind.SpoiledMeat) { m = ref crumbSpoiled; c = new Color(0.36f, 0.38f, 0.2f); }
            if (m == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Simple Lit");
                if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
                if (sh == null) sh = Shader.Find("Standard");
                m = new Material(sh) { name = "Crumbs", color = c };
            }
            var rot = transform.rotation;
            for (int i = 0; i < 4; i++)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "Crumb";
                var col = g.GetComponent<Collider>(); if (col != null) Destroy(col);
                var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                g.transform.position = at; g.transform.localScale = Vector3.one * 0.015f;
                crumbs.Add(new Crumb { t = g.transform, v = rot * new Vector3((Random.value - 0.5f) * 0.5f, 0.25f + Random.value * 0.4f, 0.15f + Random.value * 0.4f), life = 0.8f });
            }
        }
        void CrumbStep(float dt)
        {
            for (int i = crumbs.Count - 1; i >= 0; i--)
            {
                var c = crumbs[i];
                c.life -= dt; c.v.y -= 5f * dt;
                if (c.t == null || c.life <= 0f) { if (c.t != null) Destroy(c.t.gameObject); crumbs.RemoveAt(i); continue; }
                c.t.position += c.v * dt; c.t.Rotate(dt * 400f, 0f, dt * 290f);
                crumbs[i] = c;
            }
        }
        void Dig(float dt, bool can)
        {
            digW = 0f;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            bool shovel = (L.heldKind == ItemKind.Shovel || L.heldKind == ItemKind.ScrapShovel);
            if (placer != null && can && shovel && placer.DigAt > digStart + 0.05f && Time.time - placer.DigAt < 0.1f) digStart = placer.DigAt;
            float t = Time.time - digStart;
            bool on = can && shovel && t >= 0f && t <= DigEvery + 0.05f;
            digEnv = Mathf.MoveTowards(digEnv, on ? 1f : 0f, dt / (on ? DigIn : DigOut));
            if (digEnv <= 0f || !shovel) return;
            float w = Mathf.SmoothStep(0f, 1f, digEnv); digW = w;
            t = Mathf.Clamp(t, 0f, DigEvery);
            int j = 0; while (j < DigKeys.Length - 2 && t > DigKeys[j + 1][0]) j++;
            bool prone = toolProne;
            float[][] keys = prone ? DigProneKeys : DigKeys;
            float[] A = keys[j], B = keys[j + 1];
            float u = Mathf.SmoothStep(0f, 1f, (t - A[0]) / (B[0] - A[0]));
            float K(int i) => A[i] + (B[i] - A[i]) * u;
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            ToolAim(prone, DigAimAt, out float dp, out float dy);   // (aimed: the whole scoop turned to what he's looking at - ToolAim)
            LC(P.LSx, K(1) - dp); LC(P.LSy, 0f); LC(P.LSz, K(2) * L.side + dy); LC(P.LE, K(3)); LC(P.LWx, K(4)); LC(P.LWy, 0f);
            L.slideTgt += ((prone ? 0f : DigSlide * KBend01(keys, K(5))) - L.slideTgt) * w;   // (the shoulder forward into the scoop - 03:21)
            L.slideInTgt += (0f - L.slideInTgt) * w;
            if (prone) { tgt[(int)P.HeadX] -= w * 0.08f; return; }   // (lying: just the arm)
            float low = Mathf.Clamp01(1f - dp / 0.9f);   // (aimed higher - at a block's face ahead - less bending over, and no knees)
            float side = L.shoulder.localPosition.x >= 0f ? 1f : -1f;
            tgt[(int)P.Spine] += w * K(5) * (0.35f + 0.65f * low);
            tgt[(int)P.ChestY] += w * K(6) * side;
            tgt[(int)P.HeadX] += w * K(7);
            float sq = K(8) * low, q = sq * w;
            tgt[(int)P.BodyY] -= 0.87f * (1f - Mathf.Cos(sq)) * w;
            tgt[(int)P.RH] -= q; tgt[(int)P.LH] -= q; tgt[(int)P.RK] += 2f * q; tgt[(int)P.LK] += 2f * q; tgt[(int)P.RA] -= q; tgt[(int)P.LA] -= q;
        }

        // Cutting with the flint knife (2026-10-27 14:55, user: "lets do a tool us for the kinfe first do a middle block the slide it to the
        // right and left a little"): the hand comes to the middle - straight in front of his chest, the knife pointing ahead (CutMid: sx, sy,
        // sz, e, wx, wy, the preview's numbers; sy, sz and wy turned by side as the holds are) - and each cut BlockInteractor makes (CutAt,
        // one every KnifeEvery 0.3) slides it across over CutEvery: to his right, then his left, and so on (CutSlide on the shoulder's
        // out/in, about 8 cm each way), each stroke from wherever the last one left it - the first from the middle. Eased in over CutIn and
        // back to the knife's hold over CutOut once the cutting stops.
        // (14:59 "ok go bake and for tool use just have it hold it as a middle block": no slide - while he cuts the knife is just held at
        // CutMid, the middle; CutSlide 0 - it was 0.2)
        // (15:13 "Kinfe tool use" - the user's own edit in the preview's animation editor, db anims/knife-tool-use: the swing in smaller,
        // CutInOut 0.17 (was 0.25), and the wrist turned CutTwist 0.33 along with it - in and turned, then back out to the block)
        const float CutEvery = 0.3f, CutIn = 0.12f, CutOut = 0.25f, CutSlide = 0f, CutInOut = 0.17f, CutTwist = 0.33f;
        float cutStart = -9f, cutEnv, cutW, cutFrom, cutTo, cutOffNow;
        int cutStroke;
        void Cut(float dt, bool can)
        {
            cutW = 0f;
            if (placer == null) { if (!placerLooked) { placer = GetComponent<BlockInteractor>(); if (placer == null) placer = pc.GetComponent<BlockInteractor>(); placerLooked = true; } }
            bool knife = L.heldKind == ItemKind.FlintKnife;
            if (placer != null && can && knife && placer.CutAt > cutStart + 0.05f && Time.time - placer.CutAt < 0.1f)
            {
                cutFrom = cutEnv > 0f ? cutOffNow : 0f;
                cutTo = cutStroke % 2 == 0 ? 1f : 0f;   // (in, then back out to the block, and so on)
                cutStroke++;
                cutStart = placer.CutAt;
            }
            float t = Time.time - cutStart;
            bool on = can && knife && t >= 0f && t <= CutEvery + 0.1f;
            cutEnv = Mathf.MoveTowards(cutEnv, on ? 1f : 0f, dt / (on ? CutIn : CutOut));
            if (cutEnv <= 0f) { cutStroke = 0; cutOffNow = 0f; }
            if (cutEnv <= 0f || !knife) return;
            float w = Mathf.SmoothStep(0f, 1f, cutEnv); cutW = w;
            cutOffNow = Mathf.Lerp(cutFrom, cutTo, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / CutEvery)));
            // (15:01 "i mean like the combat animation for middle block": held as the fighting's middle block - BlockKeys[Cover.Middle], the
            // elbow down by his side, the forearm forward, the knife level across his front at the waist - in place of CutMid)
            var ak = KeyToArm(BlockKeys[(int)Combat.Cover.Middle], L.side);
            void LC(P c2, float v) => tgt[(int)c2] += (v - tgt[(int)c2]) * w;
            // (15:06 "ok now move the shoulder in and out": each cut swings the shoulder in across him by CutInOut, the next back out to the
            // block, and so on - the shoulder's out/in angle, as the editor's "Shoulder out/in" slider)
            // (2026-11-02 05:29, user: "have the knife too use follow the block hieght" - the preview's cutInto): aimed at what he's cutting
            // (ToolAim, CutAimAt - where the knife's tip is of itself, at his middle): turned up at the shoulder for a high one, and a low one
            // - a tuft of rope grass, a body on the ground - reached by bending down to it, by how far below his middle it is (CutLow)
            ToolAim(false, CutAimAt, out float dp, out float dy);
            float lowAt = placer != null ? (CutLowMid - root.InverseTransformPoint(placer.AimPoint).y) / (CutLowMid - CutLowFloor) : 0f;
            CutLowAt(lowAt, out float bend, out float squat, out float csx, out float ce, out float cwx);
            LC(P.LSx, ak.sx - Mathf.Max(0f, dp) + csx); LC(P.LSy, ak.sy); LC(P.LSz, ak.sz + CutInOut * cutOffNow * L.side + dy); LC(P.LE, ak.e + ce); LC(P.LWx, ak.wx + cwx); LC(P.LWy, ak.wy + CutTwist * cutOffNow * L.side);
            L.slideTgt += (ak.slide - L.slideTgt) * w;
            L.slideInTgt += (ak.slideIn - L.slideInTgt) * w;
            tgt[(int)P.Spine] += w * bend; tgt[(int)P.HeadX] += w * bend * 0.5f;
            float q = squat * w;
            tgt[(int)P.BodyY] -= 0.87f * (1f - Mathf.Cos(squat)) * w;
            tgt[(int)P.RH] -= q; tgt[(int)P.LH] -= q; tgt[(int)P.RK] += 2f * q; tgt[(int)P.LK] += 2f * q; tgt[(int)P.RA] -= q; tgt[(int)P.LA] -= q;
        }
        // the knife aimed (2026-11-02): where its tip is of itself at the block (model units from his feet, x toward the arm's side), his middle's
        // height and the floor's (lowAt 0 .. 1 between them), and at each lowness the body and arm fitted in the preview - the tip on a spot half
        // a block ahead at that height, pointing down into it: lowAt, then spine bent over, squat (each thigh forward that much, the shin back twice
        // it, the hips dropped), and the arm's offsets from the block - shoulder, elbow, wrist (the preview's CUT_LOW)
        static readonly Vector3 CutAimAt = new Vector3(0.05f, 1.14f, 0.39f);
        const float CutLowMid = 1f, CutLowFloor = 0.18f;
        static readonly float[][] CutLowKeys = { new[] { 0f, 0f, 0f, 0f, 0f, 0f }, new[] { 0.5f, 0f, 0f, -0.42f, 1.1f, 0.28f }, new[] { 1f, 0f, 0f, -0.53f, 1.5f, 0.16f } };   /* (11:47, user: "lets just have it no bend over eather": no bend either - just the arm, straighter at the elbow, the knife pointed down; it reaches about 0.83, the top of his thighs. 11:38 bent at the waist 1.3 / 1.45) */   // (2026-11-03 11:38, user: "for knife tool use lest have him not crouch for it": no squat - bent over at the waist only, the arm reaching down; the lowest he reaches is about his knees. Were squat 1.09 / 1.19)
        static void CutLowAt(float l, out float bend, out float squat, out float sx, out float e, out float wx)
        {
            l = Mathf.Clamp01(l); var K = CutLowKeys; int j = 0; while (j < K.Length - 2 && l > K[j + 1][0]) j++;
            float u = (l - K[j][0]) / (K[j + 1][0] - K[j][0]);
            float G(int i) => K[j][i] + (K[j + 1][i] - K[j][i]) * u;
            bend = G(1); squat = G(2); sx = G(3); e = G(4); wx = G(5);
        }

        void CombatPose(float dt, bool can)
        {
            combatW = 0f;
            if (!combatLooked) { combat = GetComponent<Combat>(); if (combat == null) combat = pc.GetComponent<Combat>(); combatLooked = true; }
            if (combat == null || !can) return;
            var ph = combat.Now;
            if (ph == Combat.Phase.Idle || ph == Combat.Phase.Aim) return;
            int b = (int)combat.Current;
            float u = combat.PhaseT;
            if (ph != Combat.Phase.Flinch) { if (LWeapon) ArmedCombatPose(ph, b, u, dt); return; }   // (a weapon: the paths above; bare hands don't fight - the fist set is gone, 2026-10-25)
            // a flinch (with or without a weapon): the head and chest knocked back, the arm dropping a little
            float f = 1f - Mathf.SmoothStep(0f, 1f, u);
            tgt[(int)P.Spine] -= 0.15f * f; tgt[(int)P.HeadX] -= 0.25f * f;
            tgt[(int)P.LSx] += (0.1f - tgt[(int)P.LSx]) * 0.5f * f;
        }
        static readonly Dictionary<Color, Material> bladeMats = new Dictionary<Color, Material>();
        static Material BladeMat(Color c)
        {
            if (bladeMats.TryGetValue(c, out var m) && m != null) return m;
            var sh = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh) { name = "Rusted Blade", color = c };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            bladeMats[c] = m;
            return m;
        }

        void HoldPose(Arm a, bool kneeling)
        {
            if ((a.heldKind == ItemKind.Empty && !CarryingBox && !(TongsTwo() && a == L)) || kneeling) return;   // (the empty other arm goes round a carried box too - and onto the tongs holding a hot thing)
            bool r = a.side > 0f;
            int sx = r ? (int)P.RSx : (int)P.LSx, sy = r ? (int)P.RSy : (int)P.LSy, sz = r ? (int)P.RSz : (int)P.LSz;
            int e = r ? (int)P.RE : (int)P.LE, wx = r ? (int)P.RWx : (int)P.LWx, wy = r ? (int)P.RWy : (int)P.LWy;
            if (mode == Mode.Lying && !(a == L ? ProneHeldUp : ProneHeldUpR))
            {
                // lying down the arm crawls as usual, but the hand is turned up on its edge - thumb up
                // rather than palm down (worked out from the prone arm: ~0.35 still, ~0.5 crawling) - so
                // the torch stands up out of the fist instead of lying across the floor
                tgt[wy] = -0.45f * a.side;
                return;
            }
            // (lying down holding something: on to its own hold below, laid over the lying body - 01:56)
            if (mode == Mode.Lying && LiesOwnArm(a.heldKind) && !TwoHanded)   // (and the knife the same, 19:07 - user: "lets fix teh knife nest")
            {
                // the shovel lying down (2026-11-26 16:36, user: "lets work on the shovel prone" - holding it "looks unnatural": the arm swung up behind him to
                // keep it off the floor): the arm reaches out ahead, the forearm low along the floor, the fist palm down, the shovel lying on the floor ahead of
                // him blade forward - eased from his roll's arm over the middle of a roll onto his back (as the palm holds). The page's SHOVEL_PRONE.
                float sw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, backAmt));
                if (sw > 0f)
                {
                    tgt[sx] = Mathf.Lerp(tgt[sx], ShovelProneArm[0], sw); tgt[sy] = Mathf.Lerp(tgt[sy], ShovelProneArm[1] * a.side, sw); tgt[sz] = Mathf.Lerp(tgt[sz], ShovelProneArm[2] * a.side, sw);
                    tgt[e] = Mathf.Lerp(tgt[e], ShovelProneArm[3], sw); tgt[wx] = Mathf.Lerp(tgt[wx], ShovelProneArm[4], sw); tgt[wy] = Mathf.Lerp(tgt[wy], ShovelProneArm[5] * a.side, sw);
                    return;
                }
            }
            if (Chiselling)
            {
                // the hammer and chisel (2026-11-18 21:32, user: "Lets do a hammer and chisel animation"): the chisel in his left hand point down
                // onto what's in front of him at his middle (ChiselArm), the hammer in his right choked up its handle over it (ChiselKeys' first,
                // ready; Chop taps it down onto the chisel's butt) - found by search on the Player Movement page's rig. No walk swing
                float[] ca = a == R ? ChiselArm : ChiselKeys[0];
                int o = a == R ? 0 : 1;
                tgt[sx] = ca[o]; tgt[sy] = ca[o + 1] * a.side; tgt[sz] = ca[o + 2] * a.side; tgt[e] = ca[o + 3]; tgt[wx] = ca[o + 4]; tgt[wy] = ca[o + 5] * a.side;
                if (a == R) { tgt[(int)P.ChestY] += ChiselChest * a.side; tgt[(int)P.HeadY] -= ChiselChest * a.side * 0.85f; }   // (the chest turned, his left side leading; the head back to the work - 21:57)
                return;
            }
            if (CarryingBox)
            {
                // both arms round a carried crude box, hands flat on its sides (BoxArm) - no swing
                tgt[sx] = BoxArm[0];
                tgt[sy] = BoxArm[1] * a.side;
                tgt[sz] = BoxArm[2] * a.side;
                tgt[e] = BoxArm[3];
                tgt[wx] = BoxArm[4];
                tgt[wy] = BoxArm[5] * a.side;
                return;
            }
            // (the small scrap plate: on the palm below, as the plank square - 2026-11-24 00:41; it was carried by an edge, the rope coil's arm)
            // (a scrap blade: the stick's arm below, as the rods - 2026-11-24 01:16; it was the flint knife's at ease, KnifeHold)
            if (HeldCrucibleInArm(a))
            {
                // the crucible tucked in the arm (19:55): the upper arm down his side, the forearm across under it - a little of the walk's swing, forward only
                float walkingC = Mathf.Clamp01(new Vector2(smoothVel.x, smoothVel.z).magnitude / 1.5f);
                var ck = a.held.name == "Carried Rock" ? RockArmAt(false, a.rockBack) : a.held.name == "Carried Medium Rock" ? RockArmAt(true, a.rockBack) : CrucibleArm;   // (the arm for where the rock was pressed - 19:25)   // (the medium its own since 2026-11-29 19:08)   // (a large rock its own arm - 20:43; the medium too, 20:55)
                tgt[sx] = ck[0] + 0.15f * Mathf.Min(0f, tgt[sx]);
                tgt[sy] = ck[1] * a.side;
                tgt[sz] = (ck[2] - 0.03f * walkingC) * a.side;
                tgt[e] = ck[3];
                tgt[wx] = ck[4];
                tgt[wy] = ck[5] * a.side;
                return;
            }
            if (a.heldKind == ItemKind.Block && HeldOnShoulder(a))
            {
                // a block up on the shoulder (16:20): the arm raised beside it, as the Pipe Mold's - a little of the walk's swing forward only
                float walkingS = Mathf.Clamp01(new Vector2(smoothVel.x, smoothVel.z).magnitude / 1.5f);
                tgt[sx] = ShoulderBlockArm[0] + 0.15f * Mathf.Min(0f, tgt[sx]);
                tgt[sy] = ShoulderBlockArm[1] * a.side;
                tgt[sz] = (ShoulderBlockArm[2] - 0.05f * walkingS) * a.side;
                tgt[e] = ShoulderBlockArm[3];
                tgt[wx] = ShoulderBlockArm[4];
                tgt[wy] = ShoulderBlockArm[5] * a.side;
                a.slideInTgt = ShoulderBlockSlideIn;
                return;
            }
            if ((a.heldKind == ItemKind.Block && !HeldCone(a) && !HeldScrap(a, LyingShape.Scrap) && !HeldBigPlate(a) && !HeldPane(a) && !HeldDoor(a)) || a.heldKind == ItemKind.WovenFabric || IsSquare(a.heldKind) || PalmedOther(a.heldKind))   // (not a pine cone: gripped since 2026-11-23 22:59)   // (anything else on the palm too - 2026-11-22)   // (the woven fabric folded on the palm too, 20:41; the plank square flat on it, 22:34)
            {
                // a block carried on the palm: forearm out level in front, the hand turned palm up under it (the
                // preview's holdBlock / walkBlock)
                if (mode == Mode.Lying)
                {
                    // (lying on his front - 2026-11-26 02:07, user: "for the held out in palm animations we should adjust them as is they just go in to the floor": the
                    //  forearm out level in front pointed it down into the floor; lying, the arm reaches out ahead instead - the elbow on the floor, the forearm low
                    //  along it, the hand out before his head palm up, the thing sitting on it. The page's PRONE_PALM)
                    // (12:26, user: "when turning on back it jolts up on the in plam animations": it switched to the standing palm hold all at once half way over;
                    //  now eased from the one to the other as he rolls - all front at a fifth of the way over, all the standing hold at four fifths)
                    float pw = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, backAmt));
                    tgt[sx] = Mathf.Lerp(-0.5f, PronePalmArm[0], pw); tgt[sy] = Mathf.Lerp(0f, PronePalmArm[1], pw) * a.side; tgt[sz] = Mathf.Lerp(0.12f, PronePalmArm[2], pw) * a.side;
                    tgt[e] = Mathf.Lerp(-1.1f, PronePalmArm[3], pw); tgt[wx] = Mathf.Lerp(0f, PronePalmArm[4], pw); tgt[wy] = Mathf.Lerp(-1.57f, PronePalmArm[5], pw) * a.side;
                    return;
                }
                tgt[sx] = -0.5f + 0.25f * tgt[sx];
                tgt[sy] = 0f;
                tgt[sz] = 0.12f * a.side;
                tgt[e] = -1.1f;
                tgt[wx] = 0f;
                tgt[wy] = -1.57f * a.side;
                return;
            }
            if (HeldDoor(a))
            {
                // a crude door under the arm (2026-11-28 19:36): the plank's arm, and it doesn't move at all - no walk's swing, nothing eased out
                tgt[sx] = PlankArm[0]; tgt[sy] = PlankArm[1] * a.side; tgt[sz] = PlankArm[2] * a.side;
                tgt[e] = PlankArm[3]; tgt[wx] = PlankArm[4]; tgt[wy] = PlankArm[5] * a.side;
                return;
            }
            if (IsUnderArm(a.heldKind) || HeldBigPlate(a) || HeldPane(a))   // (and the large scrap plate, as the plank - 2026-11-24 00:16)
            {
                // a plank or a cut log under the arm: the upper arm out and a little back, clamping it against the ribs, the forearm forward and
                // the hand on the outer side of its front end - only a little of the walk's swing (it's held tight)
                bool logHeld = a.heldKind == ItemKind.CutLog || a.heldKind == ItemKind.CutBirchLog;
                var k = a.heldKind == ItemKind.Campfire || CampfireRigs.Is(a.heldKind) ? BundleArm : logHeld ? LogArm : a.held != null && a.held.name == "Carried Pipe Mold" ? PipeMoldArm : HeldBigPlate(a) && a.heldBlock.lyingSize == 1 ? MedPlateArm : a.heldKind == ItemKind.RotIronPlateMedium || a.heldKind == ItemKind.RotIronPlateHalfMedium ? RotPlateMedArm : PlankArm;
                // walking: a little of the swing, forward only (back would push the hand into the wood), and the arm eased out a touch (the walk's
                // own motion brought the forearm about a centimetre into the log - traced in the preview: 0.3 cm with this)
                float walking = Mathf.Clamp01(new Vector2(smoothVel.x, smoothVel.z).magnitude / 1.5f);
                tgt[sx] = k[0] + 0.15f * Mathf.Min(0f, tgt[sx]);
                tgt[sy] = k[1] * a.side;
                tgt[sz] = (k[2] - 0.05f * walking) * a.side;
                // (the fingers curled in round the log's front edge - 21:18, user: "curl those fingers in and it's good": the half grip, UpdateHeld)
                tgt[e] = k[3];
                tgt[wx] = k[4];
                tgt[wy] = k[5] * a.side;
                if (k == PipeMoldArm) a.slideInTgt = PipeMoldSlideIn;   // (the shoulder slid in so the raised upper arm meets the chest - 14:58)
                return;
            }
            if (a.heldKind == ItemKind.LongRope)
            {
                // the long rope over the forearm (20:41): the upper arm a little forward, the forearm brought up level in front, a touch out,
                // the wrist straight - keeping a little of the walk's swing
                tgt[sx] = -0.25f + 0.2f * tgt[sx];
                tgt[sy] = 0f;
                tgt[sz] = -0.1f * a.side;
                tgt[e] = -1.35f;
                tgt[wx] = 0f;
                tgt[wy] = LongRopePalmUp * a.side;   // (the hand turned palm up - 2026-11-23 22:42, user: "lets turn the hand palm up for long rope and slide the rope up to it and lower it down some")
                return;
            }
            if (HangsFromHand(a.heldKind))   // (the rope coil)
            {
                // a coil of rope carried at his side (2026-10-26): the arm hanging relaxed, a little out from the leg so the coil clears it,
                // the elbow just soft, the wrist straight - keeping half the walk's swing
                tgt[sx] = -0.05f + 0.5f * tgt[sx];
                tgt[sy] = 0f;
                tgt[sz] = -0.2f * a.side;
                tgt[e] = -0.15f;
                tgt[wx] = 0f;
                tgt[wy] = 0f;
                return;
            }
            if (HeldCone(a) || HeldScrap(a, LyingShape.Scrap) || HeldScrap(a, LyingShape.ScrapBlade) || ToolGripped(a.heldKind) || IsHeldMeat(a.heldKind) || BoneModel.SizeOf(a.heldKind) >= 0 || a.heldKind == ItemKind.SmallStick || a.heldKind == ItemKind.Stick || a.heldKind == ItemKind.LargeStick || CrudeStickSize(a.heldKind) >= 0 || a.heldKind == ItemKind.ShortString || a.heldKind == ItemKind.RopeFiber || a.heldKind == ItemKind.ShortRope)   // (the short rope too)   // (rope fiber gripped the same way, 2026-10-26)
            {
                // a stick (2026-10-26, user: "under hold there's a stick animation, I like that position" - the Player Movement page's
                // Hold stick, then "let's make sure the game uses these for holding the items"): the arm hanging a little forward, out a
                // touch to his side ("move them over to the right some"), the forearm brought up so the stick in the fist points
                // forward and up - keeping a quarter of the walk's swing, as the torch and the block do
                // (2026-11-26 22:29, user: "lets fix Gripped in the fist, Gripped, and Holding it linge down animations": lying on his front this hold laid the
                //  arm down along him into the floor, the thing in the fist gone into the ground; now out ahead (ProneGripArm - the page's GRIP_PRONE), eased to the
                //  standing grip as he rolls onto his back, as the palm's is. 2026-11-27 00:08, user: "the transitions a bit jharsh": it went over at once as
                //  he got down, got up or rolled - now eased there and back over GripLieTime (a.gripLie, smoothstepped), the walk's swing faded out as it goes)
                float gwT = mode == Mode.Lying ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.8f, backAmt)) : 0f;
                if (a.gripLieF != Time.frameCount) { a.gripLieF = Time.frameCount; a.gripLie = Mathf.MoveTowards(a.gripLie, gwT, Time.deltaTime / GripLieTime); }
                if (a.gripLie > 0.0005f)
                {
                    float gw = Mathf.SmoothStep(0f, 1f, a.gripLie);
                    float sx0 = -0.22f + (mode == Mode.Lying ? 0f : 0.25f * tgt[sx]);
                    tgt[sx] = Mathf.Lerp(sx0, ProneGripArm[0], gw); tgt[sy] = Mathf.Lerp(0f, ProneGripArm[1], gw) * a.side; tgt[sz] = Mathf.Lerp(-0.05f, ProneGripArm[2], gw) * a.side;
                    tgt[e] = Mathf.Lerp(-0.62f, ProneGripArm[3], gw); tgt[wx] = Mathf.Lerp(0f, ProneGripArm[4], gw); tgt[wy] = Mathf.Lerp(0f, ProneGripArm[5], gw) * a.side;
                    return;
                }
                tgt[sx] = -0.22f + 0.25f * tgt[sx];
                tgt[sy] = 0f;
                tgt[sz] = -0.05f * a.side;
                tgt[e] = -0.62f;
                tgt[wx] = 0f;
                tgt[wy] = 0f;
                return;
            }
            if (TongsTwo() && (WoodenTongs.Is(a.heldKind) || (a == L && (a.heldKind == ItemKind.Empty || TongPlaceT() >= 0f))))
            {
                // holding a hot thing in the tongs (2026-11-18 15:34, user: "Lets do a holding a hot item with the tongs animation"): not on
                // the shoulder as the axe's hold would put it, by his head. With both hands since 16:13 (user: "The tong go in the left hand
                // when being used also the can be opened and closed and should use both hands"): the left hand round one of their arms
                // (TongHotArm), the right hand's fist round the other beside it (TongOtherArm) - found by search on the Player Movement page's
                // rig - the tongs out in front of his middle, pointing forward and 15 degrees down, the hot thing at their tips well away from
                // him. No walk swing: both hands are on them
                float[] ta = WoodenTongs.Is(a.heldKind) ? TongHotArm : TongOtherArm;
                tgt[sx] = ta[0];
                tgt[sy] = ta[1] * a.side;
                tgt[sz] = ta[2] * a.side;
                tgt[e] = ta[3];
                tgt[wx] = ta[4];
                tgt[wy] = ta[5] * a.side;
                float pour = CrucibleModel.Is(tongLoadKind) ? Pour01() : 0f;   // (pouring the crucible: both arms out toward the mold, he leans over it - 2026-11-21)
                if (pour > 0f)
                {
                    tgt[sx] += (PourArm[0] - tgt[sx]) * pour;
                    tgt[sy] += (PourArm[1] * a.side - tgt[sy]) * pour;
                    tgt[sz] += (PourArm[2] * a.side - tgt[sz]) * pour;
                    tgt[e] += (PourArm[3] - tgt[e]) * pour;
                    tgt[wx] += (PourArm[4] - tgt[wx]) * pour;
                    tgt[wy] += (PourArm[5] * a.side - tgt[wy]) * pour;
                    tgt[sx] -= pourDp * pour;   // (aimed at the mold: both shoulders alone, which keeps the hands on the tongs)
                    if (a == L) { tgt[(int)P.Spine] += PourLean * pour; tgt[(int)P.HeadX] += PourNod * pour; }
                }
                float place = TongPlace01();   // (setting it down: both arms out to the pour's reach, aimed at the spot - 2026-11-23 17:17)
                if (place > 0f)
                {
                    if (a == L && placer != null)
                    {
                        var pp = placer.PlacedPoint;
                        Vector3 spot = new Vector3(pp.x, Mathf.Floor(pp.y) + tongLoadDrop, pp.z);
                        Vector3 at = root.InverseTransformPoint(spot) - root.InverseTransformPoint(L.shoulder.position);
                        tongPlaceDp = Mathf.Clamp(Mathf.Atan2(at.y, new Vector2(at.x, at.z).magnitude) - TongPlaceTipPitch, -PourAimMax, PourAimMax);
                    }
                    tgt[sx] += (PourArm[0] - tgt[sx]) * place;
                    tgt[sy] += (PourArm[1] * a.side - tgt[sy]) * place;
                    tgt[sz] += (PourArm[2] * a.side - tgt[sz]) * place;
                    tgt[e] += (PourArm[3] - tgt[e]) * place;
                    tgt[wx] += (PourArm[4] - tgt[wx]) * place;
                    tgt[wy] += (PourArm[5] * a.side - tgt[wy]) * place;
                    tgt[sx] -= tongPlaceDp * place;
                    if (a == L) { tgt[(int)P.Spine] += TongPlaceLean * place; tgt[(int)P.HeadX] += PourNod * place; }
                }
                return;
            }
            if (IsGripped(a.heldKind))   // (the blade: never a stick now - they have their own hold, above)
            {
                // the ready stance (2026-10-23 05:27, user: "a ready stance for the sword - he holds it one-handed in front
                // of him, slightly tilted forward"): the sword hand in front of the middle of his chest, the blade up and
                // leaning forward ~30 degrees, the sword shoulder turned a little forward, a slight lean in, the head turned
                // back to look ahead (05:44 "held in the centre of the player's view", 05:46 "lower the arm to the height of the mid section": the
                // sword hand on his middle line at the mid section's height - found by search in the preview: hand (-0.02, 1.12, 0.46),
                // blade (-0.04, 0.79, 0.61))
                // ...and the unready stance (05:47, user: "an unready stance - he holds it at his side"): the arm hanging
                // relaxed at his side, the blade pointing down and forward (found by search: blade (-0.06, -0.49, 0.87)).
                // He's at ease unless he's readied it (2026-10-24: R toggles Combat.Ready) - or a blow or guard is under way - when
                // he raises it to the ready stance (eased both ways, readyAmt). (Was: up for ReadyHold seconds after any blow.)
                if (!combatLooked) { combat = GetComponent<Combat>(); if (combat == null) combat = pc.GetComponent<Combat>(); combatLooked = true; }
                bool wantReady = combat != null && (combat.Ready || combat.Now != Combat.Phase.Idle);
                readyAmt = Mathf.MoveTowards(readyAmt, wantReady ? 1f : 0f, Time.deltaTime * 3f);
                float up01 = Mathf.SmoothStep(0f, 1f, readyAmt), swing = tgt[sx];
                // the flint axe and knife at ease have their own holds (2026-10-27, user: "let's do a holding animation for each of the
                // tools first" - the Player Movement page's Tools): ToolHold's numbers in place of the blade's arm at his side
                float[] th = (a.heldKind == ItemKind.FlintAxe || a.heldKind == ItemKind.ScrapPickaxe || a.heldKind == ItemKind.ScrapAxe || a.heldKind == ItemKind.ScrapSword || a.heldKind == ItemKind.StoneHammer || a.heldKind == ItemKind.WoodenTongs) ? AxeHold : a.heldKind == ItemKind.FlintKnife ? KnifeHold : a.heldKind == ItemKind.BurningPlank || a.heldKind == ItemKind.PutOutPlank || a.heldKind == ItemKind.BurntPlank ? PlankHold : null;   // (the burnt one too, 01:08)
                float hsx = th != null ? th[0] + th[6] * swing : -0.2f + 0.6f * swing, hsy = th != null ? th[1] : 0f, hsz = th != null ? th[2] : -0.1f;
                float he = th != null ? th[3] : -0.1f, hwx = th != null ? th[4] : 0.8f, hwy = th != null ? th[5] : 0f;
                tgt[sx] = Mathf.Lerp(hsx, -0.5f + 0.15f * swing, up01);
                tgt[sy] = Mathf.Lerp(hsy, 0f, up01) * a.side;
                tgt[sz] = Mathf.Lerp(hsz, 0.3f, up01) * a.side;
                tgt[e] = Mathf.Lerp(he, -0.8f, up01);
                tgt[wx] = Mathf.Lerp(hwx, 0.3f, up01);
                tgt[wy] = Mathf.Lerp(hwy, 0f, up01) * a.side;
                tgt[(int)P.ChestY] += 0.12f * a.side * up01;
                tgt[(int)P.PelvisY] += 0.06f * a.side * up01;
                tgt[(int)P.Spine] += 0.04f * up01;
                tgt[(int)P.HeadY] -= 0.15f * a.side * up01;
                // the sword lagging behind the way he goes (05:51, user: "in his ready stance have him walk side to side with
                // it lagging behind depending on the direction"): a springy lag (stiffness SwordLagK, damping SwordLagC - a
                // little sway as he stops) toward the opposite of his motion in the body's own frame (3 blocks/s = full):
                // the hand drifts back across (Sz), the tip trails further (the wrist turned, Wy), and walking forward or
                // back the tip tips back or forward (Wx). World-relative, so the same numbers whichever hand (the preview's
                // swordLag is the same)
                Vector3 mv = smoothVel;   // (already in the body's own frame - 2026-10-24: was turned by -bodyYaw a second time)
                float dtl = Mathf.Min(Time.deltaTime, 0.05f);
                // the guards walking in the ready stance (the preview's walkReady, 2026-10-24): straight forward the weapon comes up into
                // a high guard (eased, GuardRate a second); on a diagonal it shifts to that diagonal's guard - the arm's direction blended
                // (swung out forward on the way, clear of the chest), not its joint angles
                // picked purely from the movement keys held (2026-10-24 00:55, user: "make it pick the stance purely off key input") - not
                // the way he's actually moving, so it's the same against a wall, starting off or slowing down: W the high raise, W+D / W+A the
                // low guards, S+A / S+D the high ones (anything else, the plain ready stance)
                Vector2 keys = pc.MoveKeys;
                int kx = keys.x > 0f ? 1 : keys.x < 0f ? -1 : 0, kz = keys.y > 0f ? 1 : keys.y < 0f ? -1 : 0;
                const float go = 1f;
                bool fwd = kz > 0 && kx == 0, fr = kz > 0 && kx > 0, fl = kz > 0 && kx < 0, bl = kz < 0 && kx < 0, br = kz < 0 && kx > 0;
                float gr = Mathf.Min(1f, dtl * GuardRate);
                readyRaise += ((fwd ? go : 0f) - readyRaise) * gr;
                gLowL += ((fr ? go : 0f) - gLowL) * gr; gHighR += ((bl ? go : 0f) - gHighR) * gr;
                gLowR += ((fl ? go : 0f) - gLowR) * gr; gHighL += ((br ? go : 0f) - gHighL) * gr;
                float rr = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(readyRaise)) * up01;
                tgt[sx] += (ReadyRaiseSx - tgt[sx]) * rr; tgt[sz] += (ReadyRaiseSz * a.side - tgt[sz]) * rr; tgt[e] += (ReadyRaiseE - tgt[e]) * rr; tgt[wx] += (ReadyRaiseWx - tgt[wx]) * rr;
                float gMax = 0f;
                foreach (var (K, amt) in new[] { (GuardLowLeft, gLowL), (GuardHighRight, gHighR), (GuardLowRight, gLowR), (GuardHighLeft, gHighL) })
                {
                    float ga = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amt)) * up01;
                    gMax = Mathf.Max(gMax, ga);
                    if (ga <= 0f) continue;
                    Vector3 d0 = XYZ(tgt[sx], tgt[sy], tgt[sz]) * Vector3.down, d1 = KeyDir(K, a.side);
                    Vector3 dm = Vector3.Lerp(d0, d1, ga) + new Vector3(0f, 0f, GuardSwingOut * Mathf.Sin(Mathf.PI * ga));
                    var gk = ArmToward(dm);
                    float ea = Mathf.Min(1f, ga * 3f);
                    tgt[sx] += (gk.sx - tgt[sx]) * ea; tgt[sy] += (gk.sy - tgt[sy]) * ea; tgt[sz] += (gk.sz - tgt[sz]) * ea;
                    tgt[e] += (KAt(K, 2) - tgt[e]) * ga; tgt[wx] += (KAt(K, 3) - tgt[wx]) * ga; tgt[wy] += (-a.side * KAt(K, 4) - tgt[wy]) * ga;
                    a.slideTgt += (KAt(K, 5) - a.slideTgt) * ga;
                }
                SwordLagStep(ref swordLag.x, ref swordLagV.x, -Mathf.Clamp(mv.x / 3f, -1f, 1f), dtl);
                SwordLagStep(ref swordLag.y, ref swordLagV.y, -Mathf.Clamp(mv.z / 3f, -1f, 1f), dtl);
                float lagK = up01 * (1f - 0.75f * gMax);   // (holding a guard the lag is damped, so the guard keeps its shape)
                tgt[sz] += 0.25f * swordLag.x * lagK;
                tgt[wy] += 0.5f * swordLag.x * lagK;
                tgt[wx] += 0.35f * swordLag.y * lagK;
                tgt[wx] = Mathf.Clamp(tgt[wx], WristTiltMin, WristTiltMax);   // (held to the wrist's reach)
                return;
            }
            tgt[sx] = -0.45f + 0.25f * tgt[sx];
            tgt[sy] = 0f;
            tgt[sz] = 0.1f * a.side;   // (a little in, across the front)
            tgt[e] = -1.15f;
            tgt[wx] = 0f;
            tgt[wy] = 0f;
        }

        // hurt: the body flashes dark red and fades over a second (HurtFlash; 2026-10-24). The body's tint goes on its own materials
        // (OwnMaterials); what's held has it in the same property block as the sky light, cleared back to just the sky once faded
        void UpdateHurtFlash()
        {
            if (mpb == null) return;
            var stats = PlayerStats.Instance;
            float f = stats != null ? HurtFlash.Amount(stats.HurtAt) : 0f;
            if (f <= 0f && flashShown <= 0f) return;
            flashShown = f;
            own.Tint(f, HurtFlash.Tint);   // (each part's own colour toward red: the rings stay their metal under it)
            if (f > 0f) mpb.SetColor("_BaseColor", HurtFlash.Tint(Color.white, f));
            else { mpb.Clear(); mpb.SetFloat("_Sky", lastSky); }
            foreach (var a in arms) if (a.held != null && (a.heldKind == ItemKind.Block || IsStick(a.heldKind) || a.heldKind == ItemKind.RopeFiber || IsRope(a.heldKind) || a.heldKind == ItemKind.WovenFabric || IsUnderArm(a.heldKind) || IsSquare(a.heldKind) || (a.heldKind == ItemKind.FlintAxe || a.heldKind == ItemKind.ScrapPickaxe || a.heldKind == ItemKind.ScrapAxe || a.heldKind == ItemKind.ScrapSword || a.heldKind == ItemKind.StoneHammer || a.heldKind == ItemKind.WoodenTongs) || a.heldKind == ItemKind.FlintKnife || (a.heldKind == ItemKind.Shovel || a.heldKind == ItemKind.ScrapShovel) || PalmedOther(a.heldKind))) foreach (var r in a.heldParts) if (r != null) r.SetPropertyBlock(mpb);
            if (packPart != null) packPart.SetPropertyBlock(mpb);   // (the worn backpack: the sky it sees and the hurt tint, as the body)
            if (beltPart != null) beltPart.SetPropertyBlock(mpb);   // (the worn rope belt, the same)
            foreach (var cl in clothParts) foreach (var r in cl) if (r != null) r.SetPropertyBlock(mpb);   // (the crude fiber cloth, the same)
            foreach (var pl in plateParts) foreach (var r in pl) if (r != null) r.SetPropertyBlock(mpb);   // (the crude wooden plate armour, the same)
        }
        float flashShown;

        // the sky it sees (darker under cover, as the blocks are)
        void UpdateSky()
        {
            if (Time.time < nextSky) return;
            nextSky = Time.time + 0.3f;
            own.Follow();   // (a repainted skin)
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading) return;
            Vector3 c = transform.position + Vector3.up * 1f;
            float sky = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            lastSky = sky;
            own.Sky(sky);
            mpb.SetFloat("_Sky", sky);
            foreach (var a in arms) if (a.held != null) { if (a.heldKind == ItemKind.Block || IsStick(a.heldKind) || a.heldKind == ItemKind.RopeFiber || IsRope(a.heldKind) || a.heldKind == ItemKind.WovenFabric || IsUnderArm(a.heldKind) || IsSquare(a.heldKind) || (a.heldKind == ItemKind.FlintAxe || a.heldKind == ItemKind.ScrapPickaxe || a.heldKind == ItemKind.ScrapAxe || a.heldKind == ItemKind.ScrapSword || a.heldKind == ItemKind.StoneHammer || a.heldKind == ItemKind.WoodenTongs) || a.heldKind == ItemKind.FlintKnife || (a.heldKind == ItemKind.Shovel || a.heldKind == ItemKind.ScrapShovel) || PalmedOther(a.heldKind)) { foreach (var r in a.heldParts) if (r != null) r.SetPropertyBlock(mpb); } else if (IsTorch(a.heldKind)) TorchModel.SetSky(a.held, sky); }   // (a stick too, 2026-10-26: in the bark's own lit material, darker under cover as the blocks are)
            if (packPart != null) packPart.SetPropertyBlock(mpb);   // (the worn backpack: the sky it sees and the hurt tint, as the body)
            if (beltPart != null) beltPart.SetPropertyBlock(mpb);   // (the worn rope belt, the same)
            foreach (var cl in clothParts) foreach (var r in cl) if (r != null) r.SetPropertyBlock(mpb);   // (the crude fiber cloth, the same)
            foreach (var pl in plateParts) foreach (var r in pl) if (r != null) r.SetPropertyBlock(mpb);   // (the crude wooden plate armour, the same)
        }
    }

    /// <summary>Puts a PlayerModel and a ThirdPersonView on the player whenever a scene loads.</summary>
    static class PlayerModelBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;   // (once, even when play mode doesn't reload scripts)
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            foreach (var pc in Object.FindObjectsByType<PlayerController>())
            {
                if (pc.GetComponent<PlayerModel>() == null) pc.gameObject.AddComponent<PlayerModel>();
                if (pc.GetComponent<ThirdPersonView>() == null) pc.gameObject.AddComponent<ThirdPersonView>();
            }
        }
    }
}
