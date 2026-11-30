using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// The pale slime: a cube of milky, sickly jelly two blocks across.
    ///
    /// It slides slowly over the ground, never turning, wandering about where
    /// it was first found. Coming up against the side of a block (up to two high) it stops flush against it,
    /// shuffles itself square onto the blocks (each of its edges on a block's edge, as if feeling for a
    /// better grip), then oozes slowly up it and carries on over the top - or, if there's a hole in it one
    /// or two blocks across and high (or an L of three), pushes itself into it (the rest of it shrinking slowly as it goes in),
    /// squeezes through thin and long, and comes out the far side the same way backwards - stopped against
    /// the far face, growing slowly as more of it comes through (waiting if there's no room). A hole just one block across
    /// and high it crawls into, however far it goes, along the tunnel (round corners, up and down shafts,
    /// a maze of them too: it backs out of dead ends to the last turning it hadn't tried) till there's room
    /// to be itself again; off an edge it falls. It's blind: it wanders at random, sliding
    /// one way till it bumps into something (squashing against it - a side, or another of them), now and
    /// then stopping a while; it doesn't know you're there, but if it slides into you, or you into it,
    /// it has you. It can hear, though (see Noise): footsteps, digging, a fall - it stops dead, shivers,
    /// and slides off faster towards where it thinks the sound was, feeling its way round what's in the way.
    /// Under a ceiling it can ooze up the wall and cling there upside down, sliding about under it - and
    /// drop on whatever it hears below. A hole in a ceiling over it (clinging under it, or sliding under a
    /// low one) it squeezes up through, in the hole's shape, and comes out on top. Inside it you're slowed - it's thick - and it keeps itself right on top of you, sliding after you as you try to get out, and
    /// slowly eaten (a point of health at a time). Walk hard enough and you can get out the far side.
    ///
    /// It has no blocks of its own; it's built from a few boxes when it's made (see Build).
    /// New slimes come into the world as tokens: see CreatureKeeper (Seed, ComeOut).
    /// </summary>
    public class PaleSlime : MonoBehaviour
    {
        public const float Size = 2f;   // (blocks across, deep and tall)

        [Tooltip("How fast it slides while it wanders (blocks a second).")]
        public float wanderSpeed = 0.22f;
        [Tooltip("Seconds it keeps going one way before it might change (it changes sooner if it bumps into something).")]
        public Vector2 headingFor = new Vector2(5f, 14f);
        [Tooltip("How often, when it would change its way, it stops a while instead (0 never, 1 always).")]
        public float restChance = 0.25f;
        [Tooltip("How long it stops for (seconds, least and most).")]
        public Vector2 restFor = new Vector2(2f, 6f);
        [Tooltip("How often it turns off a side it's bumped into rather than climbing it or going through it (0 never, 1 always).")]
        public float bounceChance = 0.3f;
        [Tooltip("How high above the floor a ceiling can be for it to climb the wall up to it and cling there (blocks).")]
        public int maxCeiling = 8;
        [Tooltip("How fast it slides along under a ceiling (blocks a second).")]
        public float ceilingSpeed = 0.15f;
        [Tooltip("How often, each time it would change its way on a ceiling, it lets go and drops (0 never, 1 always).")]
        public float dropChance = 0.12f;
        [Tooltip("How fast it slides towards something it's heard (blocks a second).")]
        public float hurrySpeed = 0.38f;
        [Tooltip("How long it goes on after something it heard, if it doesn't get there (seconds).")]
        public float listenFor = 15f;
        [Tooltip("How far out (blocks) it can be in guessing where a faint sound came from (a loud, near one it knows).")]
        public float guessOff = 4f;
        [Tooltip("The tallest side it will climb (blocks); anything taller turns it away.")]
        public float maxClimb = 2f;
        [Tooltip("How fast it oozes up a side it's stopped against (blocks a second).")]
        public float climbSpeed = 0.12f;
        [Tooltip("How fast it sidles to line itself up square on the blocks before climbing (blocks a second).")]
        public float alignSpeed = 0.18f;
        [Tooltip("How fast it eases itself through a hole, drawn thin (blocks a second).")]
        public float squeezeSpeed = 0.14f;
        [Tooltip("How deep a hole it will squeeze through (blocks).")]
        public int holeDepth = 4;
        [Tooltip("How far from where it was first found it wanders.")]
        public float wanderRange = 20f;
        [Tooltip("Health taken each time it eats at you.")]
        public float digestDamage = 1f;
        [Tooltip("Seconds between each bite while you're inside.")]
        public float digestEvery = 0.8f;
        [Tooltip("Seconds it burns, once it's caught fire, before it's gone.")]
        public float burnFor = 7f;
        [Tooltip("Seconds it takes, burnt out, to sink down flat - to half a block high - before it's left lying there dead.")]
        public float dieFor = 2.5f;
        [Tooltip("How fast it slides to stay right on top of you once it has you (a little slower than you can walk in it, so you can get out).")]
        public float clingSpeed = 0.5f;
        [Tooltip("How fast you can move inside it, of your usual.")]
        public float insideSlow = 0.4f;

        /// <summary>Every slime there is.</summary>
        public static readonly List<PaleSlime> All = new List<PaleSlime>();
        /// <summary>The slime you're inside, if you are.</summary>
        public static PaleSlime Engulfing { get; private set; }

        Vector3 home, wanderTo;
        float rethinkAt, fallSpeed, wobble, digestTimer, engulfedAt, climbTo, perchedUntil, settleAt;
        bool climbing, aligning, resting;
        Vector3 heading;                // (the way it's sliding: it can't see, so it goes on till it bumps into something)
        float joltAt = -10f; Vector3 joltAxis;   // (when it last bumped into something, and which way it squashed)
        bool hunting;                   // (after something it heard)
        bool scaling, onCeiling;        // (oozing up a wall to the ceiling; clinging under it)
        float scaleTo;                  // (its foot's height clinging under that ceiling)
        Vector3 heardAt;                // (where it thinks that came from)
        float heardStrength, huntUntil, stillUntil, detourUntil;
        Vector3 alignTo, climbDir;
        Transform body, tongue, tongue2, ahead;
        PlayerController player;
        int seed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); Engulfing = null; mats = null; cube = null; flameMats = null; corpseType = null; }

        /// <summary>True if there's room for a slime with its foot at foot (nothing solid where it would be).</summary>
        public static bool RoomAt(BlockWorld world, Vector3 foot) => world != null && BodyFree(world, foot, foot.y);

        /// <summary>Makes a slime with its foot at at (the middle of its underside).</summary>
        public static PaleSlime Spawn(Vector3 at, int seed)
        {
            var go = new GameObject("Slime Cube");
            go.transform.position = at;
            var s = go.AddComponent<PaleSlime>();
            s.home = at; s.wanderTo = at; s.seed = seed;
            return s;
        }

        void Start()
        {
            if (seed == 0) seed = Random.Range(1, 1 << 30);
            home = transform.position;
            Build();
        }

        void OnEnable() { All.Add(this); }
        void OnDisable()
        {
            All.Remove(this);
            if (Engulfing == this) Release();
        }

        // ------------------------------------------------------------ the look

        static Material[] mats;   // 0 the outer jelly, 1 the cloudier jelly inside it, 2 bone, 3 dark
        static Mesh cube;

        static Material Make(Shader shader, string name, Color c, bool see, float smooth, Color emit)
        {
            var m = new Material(shader) { name = "Slime Cube " + name, color = c };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            // (dull, not shiny: no glints of light, no reflections in it)
            if (m.HasProperty("_SpecularHighlights")) { m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); }
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            if (see)
            {
                // see-through: blended over what's behind (and inside) it
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            if (emit.maxColorComponent > 0f && m.HasProperty("_EmissionColor"))
            {
                // (a faint glow of its own, so it shows a little in the dark)
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emit);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            return m;
        }

        static Material[] Materials()
        {
            if (mats != null && mats[0] != null) return mats;
            // (Simple Lit: dull, no shine of its own - and kept in builds, see KeepShadersInBuild)
            var shader = Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) return null;
            // its skin: Resources/Creatures/PaleSlime.png, and PaleSlime_Normal.png for its bumps (the
            // bubbles in it, its lumpy surface) - each covering one of its faces, two blocks across
            var skin = Resources.Load<Texture2D>("Creatures/PaleSlime");
            var bumps = Resources.Load<Texture2D>("Creatures/PaleSlime_Normal");
            // (a dark, muted sickly green - the colour's in its skin - the faintest glow of its own, so it
            // sits in the world's light rather than shining out of it)
            // (its own shader, lit as the blocks and the torch are, see-through, drawn after the fog
            // wall - Shaders/SlimeJelly.shader; URP's Simple Lit if that isn't there)
            Material jelly;
            var own = Shader.Find("Forgotten/Slime Jelly");
            var tintCol = skin != null ? new Color(1f, 1f, 1f, 0.58f) : new Color(0.36f, 0.49f, 0.29f, 0.58f);
            jellyBase = tintCol;
            if (own != null)
            {
                jelly = new Material(own) { name = "Slime Cube Jelly" };
                jelly.SetColor("_BaseColor", tintCol);
                if (skin != null) jelly.SetTexture("_BaseMap", skin);
                if (bumps != null) jelly.SetTexture("_BumpMap", bumps);
                jelly.SetColor("_Emission", new Color(0.012f, 0.024f, 0.008f, 1f));
            }
            else
            {
                jelly = Make(shader, "Jelly", tintCol, true, 0.08f, new Color(0.012f, 0.024f, 0.008f));
                jelly.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;   // (after the fog wall)
                if (skin != null) jelly.mainTexture = skin;
                if (bumps != null && jelly.HasProperty("_BumpMap")) { jelly.SetTexture("_BumpMap", bumps); jelly.EnableKeyword("_NORMALMAP"); }
            }
            mats = new[]
            {
                jelly,
                Make(shader, "Murk", new Color(0.74f, 0.72f, 0.62f, 0.28f), true, 0.05f, Color.black),
                Make(shader, "Bone", new Color(0.46f, 0.43f, 0.36f, 1f), false, 0.1f, Color.black),
                Make(shader, "Dark", new Color(0.13f, 0.11f, 0.1f, 1f), false, 0.2f, Color.black),
            };
            return mats;
        }

        static Mesh Cube()
        {
            if (cube != null) return cube;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = go.GetComponent<MeshFilter>().sharedMesh;
            Destroy(go);
            return cube;
        }

        Transform Box(Transform parent, string name, Vector3 at, Vector3 size, int mat, Vector3 euler = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = Cube();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Materials()[mat];
            r.shadowCastingMode = mat >= 2 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        // The jelly: a cube, in the body's own units (so -0.5 to 0.5 across).
        void Build()
        {
            if (Materials() == null) return;
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.localPosition = new Vector3(0f, Size * 0.5f, 0f);
            body.localScale = Vector3.one * Size;

            // the jelly
            Box(body, "Jelly", Vector3.zero, Vector3.one, 0);
            // (and the thin part of it that goes into a hole first, while it's squeezing through one)
            tongue = Box(transform, "Into the hole", Vector3.zero, Vector3.one, 0);
            tongue.gameObject.SetActive(false);
            // (an L-shaped hole: the L's other arm)
            tongue2 = Box(transform, "Into the hole (its other arm)", Vector3.zero, Vector3.one, 0);
            tongue2.gameObject.SetActive(false);
            // (and the part of it already out the far side, while some of it is still behind)
            ahead = Box(transform, "Out of the hole", Vector3.zero, Vector3.one, 0);
            ahead.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------ moving

        // the ground under its footprint near height y, over all the columns it covers (so it rests on
        // the highest of them): in each, a step up from its foot - as high as it goes, up to up above
        // y - or, with nothing at its foot, the floor below. (Whatever's overhead - leaves two blocks up,
        // a ceiling - isn't ground: it can go under it, if there's room. See BodyFree.)
        float GroundAt(BlockWorld world, Vector3 at, float y, float up = 1.5f)
        {
            float half = Size * 0.5f - Skin;
            int x0 = Mathf.FloorToInt(at.x - half), x1 = Mathf.FloorToInt(at.x + half);
            int z0 = Mathf.FloorToInt(at.z - half), z1 = Mathf.FloorToInt(at.z + half);
            float top = float.MinValue;
            int foot = Mathf.FloorToInt(y + 0.05f), high = Mathf.FloorToInt(y + up), to = Mathf.FloorToInt(y - 12f);
            // (a short block - a slab, a slime's corpse - tops out part way up its cell)
            float TopOf(int x, int cy, int z) => cy + world.HeightOf(new Vector3Int(x, cy, z));
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    float t;
                    var footCell = new Vector3Int(x, foot, z);
                    if (world.IsSolid(footCell) && TopOf(x, foot, z) > y + 0.05f)
                    {
                        // a step up: as far as it rises (taller than it can see, it's a wall)
                        int c = foot;
                        while (c < high && world.IsSolid(new Vector3Int(x, c + 1, z))) c++;
                        t = TopOf(x, c, z);
                    }
                    else if (world.IsSolid(footCell))
                        t = TopOf(x, foot, z);   // (standing on a slab in this cell)
                    else
                    {
                        // the floor below
                        int c = foot - 1;
                        while (c >= to && !world.IsSolid(new Vector3Int(x, c, z))) c--;
                        if (c < to) continue;
                        t = TopOf(x, c, z);
                    }
                    if (t > top) top = t;
                }
            return top == float.MinValue ? y - 1f : top;
        }

        // a new way to go, any way at all - or, just off something it bumped into (hit: the way it was
        // going into it), any way back off it; and if it's wandered far from where it was first found,
        // back that way, roughly (it doesn't know it, but somehow it drifts back)
        void NewHeading(Vector3 p, Vector3 hit)
        {
            Vector3 h;
            Vector3 toHome = home - p; toHome.y = 0f;
            if (hit != Vector3.zero) h = Quaternion.Euler(0f, Random.Range(-75f, 75f), 0f) * -hit.normalized;
            else if (toHome.magnitude > wanderRange) h = Quaternion.Euler(0f, Random.Range(-50f, 50f), 0f) * toHome.normalized;
            else { float a = Random.value * Mathf.PI * 2f; h = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
            h.y = 0f;
            heading = h.normalized;
            resting = false;
            rethinkAt = Time.time + Random.Range(headingFor.x, headingFor.y);
        }

        // turns off something it bumped into; after something it heard, it feels its way along the
        // side of it a while - one way or the other - before heading for the noise again
        void Sidestep(Vector3 p, Vector3 hit)
        {
            if (!hunting) { NewHeading(p, hit); return; }
            Vector3 along = new Vector3(-hit.z, 0f, hit.x) * (Random.value < 0.5f ? 1f : -1f);
            heading = (along - hit * 0.25f).normalized;
            detourUntil = Time.time + Random.Range(1.5f, 3.5f);
        }

        // bumped into something: it squashes flat against it, and wobbles back (axis: the way it hit)
        public void Jolt(Vector3 axis)
        {
            if (Time.time - joltAt > 0.3f) Noise.Make(transform.position + Vector3.up * Size * 0.5f, 3.5f, this);   // (a soft, wet slap)
            joltAt = Time.time;
            Vector3 a = new Vector3(Mathf.Abs(axis.x), Mathf.Abs(axis.y), Mathf.Abs(axis.z));
            joltAxis = a.y > a.x && a.y > a.z ? Vector3.up : a.x >= a.z ? Vector3.right : Vector3.forward;   // (up: landing, or reaching a ceiling)
        }

        // another slime in the space it would slide into (axis: the way it would hit it)
        bool BumpsSlime(Vector3 next, out Vector3 axis)
        {
            axis = Vector3.zero;
            Vector3 p = transform.position;
            foreach (var o in All)
            {
                if (o == this || o.squeezing || o.crawling) continue;
                Vector3 q = o.transform.position;
                if (Mathf.Abs(q.y - p.y) >= Size) continue;
                float dx = q.x - next.x, dz = q.z - next.z;
                if (Mathf.Abs(dx) >= Size || Mathf.Abs(dz) >= Size) continue;
                // (only if it's coming closer, so two that ended up overlapping can slide apart)
                if (new Vector2(q.x - next.x, q.z - next.z).sqrMagnitude >= new Vector2(q.x - p.x, q.z - p.z).sqrMagnitude) continue;
                axis = Mathf.Abs(dx) >= Mathf.Abs(dz) ? new Vector3(Mathf.Sign(dx), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(dz));
                o.Jolt(axis);
                return true;
            }
            return false;
        }

        /// <summary>A noise at at, carrying reach blocks (see Noise). It can't see, but it can hear: it stops
        /// dead, shivers, and then slides off towards where it thinks it came from - sure of it if it was
        /// loud and near, only roughly if faint - faster than it wanders. A louder noise turns it; a fainter
        /// one than what it's after doesn't.</summary>
        public void Hear(Vector3 at, float reach)
        {
            if (burning) return;   // (burning, it hears nothing but itself)
            Vector3 mid = transform.position + Vector3.up * Size * 0.5f;
            float d = Vector3.Distance(at, mid);
            if (d > reach) return;
            float strength = 1f - d / reach;
            if (hunting && Time.time < huntUntil && strength < heardStrength * 0.6f) return;
            Vector2 off = Random.insideUnitCircle * guessOff * (1f - strength);
            heardAt = new Vector3(at.x + off.x, at.y, at.z + off.y);
            heardStrength = strength;
            if (!hunting || Time.time >= huntUntil) stillUntil = Time.time + Random.Range(0.4f, 1f);   // (it stops dead, and listens)
            hunting = true; resting = false;
            huntUntil = Time.time + listenFor;
            detourUntil = 0f;
        }

        // Before it squeezes through anything, it feels along the face for the biggest hole within reach:
        // where it is, a block to either side, and a block higher up (a hole up off the floor) - an L of
        // three blocks before two side by side or one above the other. A hole half in front of it might
        // only feel like one block; a block over, it's two. at: where to sidle to for it; dy: how high.
        bool FeelForHole(BlockWorld world, Vector3 p, Vector3 dir, out Vector3 at, out int dy)
        {
            at = p; dy = 0;
            int best = 0;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            float[] shifts = { 0f, -1f, 1f };
            foreach (float sh in shifts)
            {
                Vector3 q = p + side * sh;
                q.x = Mathf.Round(q.x); q.z = Mathf.Round(q.z);
                if (sh != 0f && (!BodyFree(world, q, p.y) || GroundAt(world, q, p.y, 0.5f) > p.y + 0.05f)) continue;   // (it can sidle there)
                for (int up = 0; up <= 1; up++)
                {
                    if (!FindHole(world, q, dir, up)) continue;
                    if (sqCells > best) { best = sqCells; at = sh == 0f ? p : q; dy = up; }
                }
            }
            return best >= 2;
        }

        // a way on its own full size, a block to one side or the other of where it's squared up (the
        // mouth of a tunnel two by two it's not quite in line with, say): where to sidle to, if so
        bool SidleTo(BlockWorld world, Vector3 p, Vector3 dir, out Vector3 to)
        {
            to = p;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            float first = Random.value < 0.5f ? 1f : -1f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 q = p + side * (k == 0 ? first : -first);
                q.x = Mathf.Round(q.x); q.z = Mathf.Round(q.z);
                if (!BodyFree(world, q, p.y) || !BodyFree(world, q + dir, p.y)) continue;   // (room there, and on from there)
                if (GroundAt(world, q + dir, p.y, 0.5f) > p.y + 0.05f) continue;            // (and no step up on from there)
                to = q;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ ceilings

        // Squared up against a wall too tall to climb over, with a ceiling not far above: it oozes up the
        // wall till it's against the ceiling, and clings under it - upside down, sagging a little - and
        // slides about under it as it does over the ground: blind, bumping into things. It holds on while
        // there's ceiling over it; at the edge of one it turns back, or lets go; now and then it lets go
        // anyway; and if it hears something right under it, it drops on it.

        // a ceiling over it, not too far up, that it can climb the wall to: hang is where its foot would be
        bool FindCeiling(BlockWorld world, Vector3 p, Vector3 dir, out float hang)
        {
            hang = 0f;
            float foot = p.y;
            int k = 0;
            while (k < maxCeiling && BodyFree(world, p, foot + 1f)) { foot += 1f; k++; }
            if (k < 1 || k >= maxCeiling) return false;              // (no room to go up, or nothing up there)
            if (!CeilingGrip(world, p, foot)) return false;
            // (the wall it's against goes up with it, to hold on to)
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            int s = (int)Mathf.Sign(alongX ? dir.x : dir.z), half = (int)(Size * 0.5f);
            float along = alongX ? p.x : p.z, lat = alongX ? p.z : p.x;
            int a0 = s > 0 ? Mathf.RoundToInt(along) + half : Mathf.RoundToInt(along) - half - 1, lat0 = Mathf.RoundToInt(lat) - half;
            for (int y = Mathf.FloorToInt(p.y + 0.05f); y < Mathf.FloorToInt(foot + Size - 0.05f) + 1; y++)
            {
                bool any = false;
                for (int i = 0; i < 2; i++) any |= world.IsSolid(alongX ? new Vector3Int(a0, y, lat0 + i) : new Vector3Int(lat0 + i, y, a0));
                if (!any) return false;
            }
            hang = foot;
            return true;
        }

        // ceiling enough right over its top, with its foot at foot, to cling to (three of its four blocks' worth)
        static bool CeilingGrip(BlockWorld world, Vector3 at, float foot)
        {
            float half = Size * 0.5f - 0.05f;
            int y = Mathf.FloorToInt(foot + Size + 0.05f), n = 0;
            for (int x = Mathf.FloorToInt(at.x - half); x <= Mathf.FloorToInt(at.x + half); x++)
                for (int z = Mathf.FloorToInt(at.z - half); z <= Mathf.FloorToInt(at.z + half); z++)
                    if (world.IsSolid(new Vector3Int(x, y, z))) n++;
            return n >= 3;
        }

        void Cling(BlockWorld world, float dt, bool still)
        {
            Vector3 p = transform.position;
            if (upAlign)
            {
                // (sidling square under a hole it's felt in the ceiling, to go up through it)
                Vector3 flat = Vector3.MoveTowards(new Vector3(p.x, 0f, p.z), new Vector3(upTo.x, 0f, upTo.z), alignSpeed * dt);
                p.x = flat.x; p.z = flat.z;
                transform.position = p;
                Wobble(dt, true);
                body.localPosition = new Vector3(0f, Size - body.localScale.y * 0.5f, 0f);
                body.localRotation = UpsideDown;   // (still hanging upside down)
                if (new Vector2(p.x - upTo.x, p.z - upTo.z).sqrMagnitude < 0.0001f)
                {
                    upAlign = false;
                    if (FindHoleUp(world, p)) StartSqueezeUp(p); else LetGo();
                }
                return;
            }
            if (!CeilingGrip(world, p, p.y))
            {
                // the ceiling's gone from over it: a hole it can go up through - or it drops
                if (FeelUp(world, p, heading, out var at)) { upAlign = true; upTo = at; return; }
                LetGo(); return;
            }
            bool moving = false;
            if (!resting && !still)
            {
                Vector3 next = p + heading * ceilingSpeed * dt;
                if (BumpsSlime(next, out var slimeAxis)) { Jolt(slimeAxis); NewHeading(p, slimeAxis); }
                else if (!BodyFree(world, next, p.y))
                {
                    // a wall: it squashes against it and goes along it, or off it
                    var hit = Mathf.Abs(heading.x) >= Mathf.Abs(heading.z) ? new Vector3(Mathf.Sign(heading.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(heading.z));
                    Jolt(hit); Sidestep(p, hit);
                }
                else if (!CeilingGrip(world, next, p.y))
                {
                    // the edge of the ceiling - or a hole in it, to go up through - it turns back, or lets go
                    if (FeelUp(world, p, heading, out var at)) { upAlign = true; upTo = at; return; }
                    if (Random.value < 0.4f) { LetGo(); return; }
                    NewHeading(p, heading);
                }
                else { p.x = next.x; p.z = next.z; moving = true; }
            }
            transform.position = p;
            Wobble(dt, moving);
            // (upside down: its top against the ceiling, sagging a little under its own weight)
            var sc = body.localScale;
            sc.y *= 1.07f; sc.x *= 0.98f; sc.z *= 0.98f;
            body.localScale = sc;
            body.localPosition = new Vector3(0f, Size - sc.y * 0.5f, 0f);
            // (turned right over, so its underside - skin, lumps and all - is the side against the ceiling.
            // A half turn about x: its squash and sag still go up and down, and being square it fills the
            // same space. Wobble puts it back upright the moment it lets go.)
            body.localRotation = UpsideDown;
            Engulf(dt);
        }

        static readonly Quaternion UpsideDown = Quaternion.Euler(180f, 0f, 0f);

        // ------------------------------------------------------------ up through holes overhead

        // Its top against a ceiling - clinging under it, or sliding along under a low one - it feels a
        // hole in it, and goes up through it: squared up under it, it pushes itself up into it (the
        // rest of it below shrinking as it goes, its top against the ceiling), up through it thin, and
        // out on top, growing as more of it comes through, till it's itself again up there. As through
        // a hole in a wall, in the shape of the hole - one block, two side by side, or an L of three -
        // and only with room enough on top.
        bool upSqueezing, upAlign, upAfter, suRoom;
        Vector3 upTo;
        int suX0, suZ0, suFace, suDepth, suCells;
        readonly bool[,] suUse = new bool[2, 2];
        float suIn, suLen, suLookAt;
        Vector3 suFrom;
        Vector3Int lastCell = new Vector3Int(int.MinValue, 0, 0);

        // a hole up through the ceiling right over its top, with its foot at foot (squared up on the
        // blocks), with room on top: sets what it'll go up through
        bool FindHoleUp(BlockWorld world, Vector3 foot)
        {
            int x0 = Mathf.RoundToInt(foot.x) - 1, z0 = Mathf.RoundToInt(foot.z) - 1, face = Mathf.RoundToInt(foot.y) + (int)Size;
            var through = new bool[2, 2] { { true, true }, { true, true } };
            int exit = -1;
            for (int k = 0; k <= holeDepth; k++)
            {
                int y = face + k, n = 0;
                bool any = false;
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        bool open = !world.IsSolid(new Vector3Int(x0 + i, y, z0 + j));
                        if (open) n++;
                        through[i, j] &= open;
                        any |= through[i, j];
                    }
                if (n == 4) { if (k == 0) return false; exit = k; break; }   // (no ceiling there at all - or the top)
                if (!any) return false;
            }
            if (exit < 0) return false;
            if (!BodyFree(world, new Vector3(x0 + 1, 0f, z0 + 1), face + exit)) return false;   // (room on top)
            // what it goes through: the open blocks - but of two at opposite corners, just one
            int cells = 0;
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { suUse[i, j] = through[i, j]; if (through[i, j]) cells++; }
            if (cells == 2 && suUse[0, 0] == suUse[1, 1]) { if (suUse[0, 0]) suUse[1, 1] = false; else suUse[1, 0] = false; cells = 1; }
            suX0 = x0; suZ0 = z0; suFace = face; suDepth = exit; suCells = cells;
            return cells > 0;
        }

        // feeling for a hole up through the ceiling where it is, a block on the way it's going, or a block
        // to either side: where to sidle to under it
        bool FeelUp(BlockWorld world, Vector3 p, Vector3 dir, out Vector3 at)
        {
            at = p;
            Vector3 fwd = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z) ? new Vector3(Mathf.Sign(dir.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(dir.z));
            Vector3 side = new Vector3(-fwd.z, 0f, fwd.x);
            Vector3 r = new Vector3(Mathf.Round(p.x), p.y, Mathf.Round(p.z));
            Vector3[] tries = { r, r + fwd, r + side, r - side };
            int best = 0;
            foreach (var c in tries)
            {
                if (!BodyFree(world, c, p.y) || !FindHoleUp(world, c)) continue;
                if (suCells > best) { best = suCells; at = c; }
            }
            return best > 0;
        }

        // sliding along under a low ceiling, each new block it comes to: a hole up through it, felt?
        void FeelOverhead(BlockWorld world, Vector3 p)
        {
            var cell = new Vector3Int(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), Mathf.RoundToInt(p.z));
            if (cell == lastCell) return;
            lastCell = cell;
            if (Mathf.Abs(p.y - Mathf.Round(p.y)) > 0.05f) return;   // (on the ground)
            var r = new Vector3(cell.x, p.y, cell.z);
            if (!BodyFree(world, r, p.y) || !FindHoleUp(world, r)) return;
            if (Random.value > 0.6f) return;   // (it doesn't always take it)
            aligning = true; upAfter = true; settleAt = -1f;
            alignTo = r; climbDir = heading;
        }

        void StartSqueezeUp(Vector3 p)
        {
            upSqueezing = true; suIn = 0f; suFrom = p; suLookAt = 0f; suRoom = true;
            onCeiling = false; scaling = false; climbing = false; aligning = false;
            suLen = Mathf.Clamp(Size * Size * Size / suCells * 0.55f, Size, 4f);
        }

        void SqueezeUp(BlockWorld world, float dt)
        {
            float L = suLen, depth = suDepth, top = suFace + depth;
            Vector3 finalFoot = new Vector3(suX0 + 1, top, suZ0 + 1);
            if (Time.time >= suLookAt) { suRoom = BodyFree(world, finalFoot, top); suLookAt = Time.time + 0.4f; }
            float q = suIn + squeezeSpeed * dt;
            wobble += dt * 3f;
            float sw = Mathf.Sin(wobble) * 0.012f;
            if (q > depth && !suRoom) { q = Mathf.Max(suIn, depth); sw += Mathf.Sin(Time.time * 1.7f) * 0.012f; }   // (no room on top: it waits)
            suIn = q;
            // the opening: its middle and its size across
            float mnx = 9f, mxx = -9f, mnz = 9f, mxz = -9f;
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) if (suUse[i, j]) { mnx = Mathf.Min(mnx, i); mxx = Mathf.Max(mxx, i + 1); mnz = Mathf.Min(mnz, j); mxz = Mathf.Max(mxz, j + 1); }
            Vector2 holeMid = new Vector2(suX0 + (mnx + mxx) * 0.5f, suZ0 + (mnz + mxz) * 0.5f);
            Vector2 holeSize = new Vector2((mxx - mnx) * Fill, (mxz - mnz) * Fill);
            Vector2 fromMid = new Vector2(suFrom.x, suFrom.z), toMid = new Vector2(finalFoot.x, finalFoot.z);
            float behind = Mathf.Max(0f, L - q), h0 = Mathf.Max(0f, q - L), h1 = Mathf.Min(q, depth), out_ = Mathf.Max(0f, q - depth);
            if (q >= L + depth)
            {
                // all through: itself again, on top
                BlobOff();
                tongue.gameObject.SetActive(false); tongue2.gameObject.SetActive(false); ahead.gameObject.SetActive(false); body.gameObject.SetActive(true);
                transform.position = finalFoot;
                body.localScale = Vector3.one * Size; body.localPosition = new Vector3(0f, Size * 0.5f, 0f); body.localRotation = Quaternion.identity;
                upSqueezing = false; rethinkAt = 0f; perchedUntil = Time.time + 0.4f; home = finalFoot; fallSpeed = 0f;
                return;
            }
            Vector3 bPos = default, bSize = default, aPos = default, aSize = default;
            if (behind > 0f)
            {
                // below: its top against the ceiling, shrinking up into the hole
                float k = 1f - behind / L;
                float lo = Mathf.Max(0.04f, Size * (1f - k));
                Vector2 mid = Vector2.Lerp(fromMid, holeMid, k), across = Vector2.Lerp(Vector2.one * Size, holeSize, k) * (1f - Mathf.Abs(sw) * 0.5f);
                bPos = new Vector3(mid.x, suFace - lo, mid.y); bSize = new Vector3(across.x, lo, across.y);
            }
            if (out_ > 0f)
            {
                // on top: its foot on the top of the hole, growing as it comes out
                float k = Mathf.Clamp01(out_ / L), e = k * k * (3f - 2f * k);
                float lo = Mathf.Max(0.04f, Size * e) * (1f - Mathf.Abs(sw));
                Vector2 mid = Vector2.Lerp(holeMid, toMid, e), across = Vector2.Lerp(holeSize, Vector2.one * Size, e) * (1f - Mathf.Abs(sw) * 0.5f);
                aPos = new Vector3(mid.x, top, mid.y); aSize = new Vector3(across.x, lo, across.y);
            }
            bool hasB = behind > 0f, hasA = out_ > 0f;
            tongue.gameObject.SetActive(false); tongue2.gameObject.SetActive(false);
            if (hasB || hasA)
            {
                Vector3 mSize = hasB ? bSize : aSize;
                transform.position = hasB ? bPos : aPos;
                body.gameObject.SetActive(true);
                body.localScale = mSize; body.localPosition = new Vector3(0f, mSize.y * 0.5f, 0f); body.localRotation = Quaternion.identity;
            }
            else
            {
                body.gameObject.SetActive(false);
                transform.position = new Vector3(holeMid.x, suFace + h1, holeMid.y);
            }
            if (hasB && hasA) { ahead.gameObject.SetActive(true); ahead.position = aPos + Vector3.up * aSize.y * 0.5f; ahead.localScale = aSize; }
            else ahead.gameObject.SetActive(false);
            // in the hole: a thin column for each open block, as high as it's got
            float hl = h1 - h0;
            if (hl > 0.01f)
                for (int i = 0; i < 2; i++)
                    for (int j = 0; j < 2; j++)
                    {
                        if (!suUse[i, j]) continue;
                        // (inset only where it meets the hole's sides, so the columns meet each other)
                        float xa = suX0 + i + ((i == 0 || !suUse[0, j]) ? Gap : 0f), xb = suX0 + i + 1f - ((i == 1 || !suUse[1, j]) ? Gap : 0f);
                        float za = suZ0 + j + ((j == 0 || !suUse[i, 0]) ? Gap : 0f), zb = suZ0 + j + 1f - ((j == 1 || !suUse[i, 1]) ? Gap : 0f);
                        BlobAdd(new Vector3((xa + xb) * 0.5f, suFace + (h0 + h1) * 0.5f, (za + zb) * 0.5f), new Vector3(xb - xa, hl, zb - za));
                    }
            BlobShow();
        }

        // lets go of the ceiling, and drops
        void LetGo()
        {
            if (!onCeiling && !scaling) return;
            onCeiling = false; scaling = false;
            fallSpeed = 0f; perchedUntil = 0f;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering || body == null) return;
            float dt = Time.deltaTime;
            if (player == null) player = Bodies.FindPlayer();
            Vector3 p = transform.position;
            if (Fire(world, dt)) return;   // (burnt away)
            ApplyLook(world);

            // It's blind: it doesn't know you're there, or anything else. It slides off whichever way,
            // on and on, till it bumps into something - a side it then feels its way up or through, or
            // turns off and goes another way - now and then stopping a while, or changing its way for
            // no reason at all. (If it slides into you, it has you all the same.)
            // But it can hear (see Hear): something heard, it goes to where it thinks that was - and
            // when it gets there, or it's been too long, it stops a while, feeling about, and wanders on.
            if (heading == Vector3.zero) NewHeading(p, Vector3.zero);
            if (hunting)
            {
                Vector3 toward = heardAt - p; toward.y = 0f;
                bool there = toward.magnitude < 1.2f;
                if (there && onCeiling && Time.time < stillUntil) { }   // (right over it: listening a moment first)
                else if (there || Time.time >= huntUntil)
                {
                    // (on the ceiling, right over where the sound was: it lets go, and drops on it)
                    if (onCeiling && there && heardAt.y < p.y) LetGo();
                    hunting = false;
                    resting = true; rethinkAt = Time.time + Random.Range(restFor.x, restFor.y);
                }
                else if (Time.time >= detourUntil && !climbing && !aligning && !scaling) heading = toward.normalized;
            }
            else if (Time.time > rethinkAt && !climbing && !aligning && !scaling)
            {
                if (onCeiling && Random.value < dropChance) LetGo();   // (now and then it just lets go)
                if (!resting && Random.value < restChance) { resting = true; rethinkAt = Time.time + Random.Range(restFor.x, restFor.y); }
                else { resting = false; NewHeading(p, Vector3.zero); }
            }
            // it has you: it knows where you are now - it can feel you in it - and keeps itself right on
            // top of you, sliding after you as you try to get out
            bool inside = Engulfing == this;
            Vector3 toYou = Vector3.zero;
            if (inside && player != null)
            {
                toYou = player.transform.position - p; toYou.y = 0f;
                if (toYou.magnitude > 0.05f) heading = toYou.normalized;
                resting = false; hunting = false;
            }
            float speed = inside ? clingSpeed : hunting ? hurrySpeed : wanderSpeed;   // (burning, it doesn't hurry: it goes on as it was)
            bool still = hunting && Time.time < stillUntil;   // (just heard something: stopped dead, listening)
            bool moving = false;
            // squeezing through a hole: nothing else till it's through
            if (squeezing) { if (Engulfing == this) Release(); Squeeze(world, dt); return; }
            if (upSqueezing) { if (Engulfing == this) Release(); SqueezeUp(world, dt); return; }
            if (crawling) { if (Engulfing == this) Release(); Crawl(world, dt, hunting ? heardAt : p); return; }
            // clinging under a ceiling, or oozing up a wall to one
            if (onCeiling) { Cling(world, dt, still); return; }
            if (scaling)
            {
                p.y = Mathf.MoveTowards(p.y, scaleTo, climbSpeed * dt);
                fallSpeed = 0f;
                if (p.y >= scaleTo - 0.001f) { p.y = scaleTo; scaling = false; onCeiling = true; Jolt(Vector3.up); }   // (up against it: it spreads itself on it)
                transform.position = p;
                Wobble(dt, true);
                Engulf(dt);
                return;
            }
            if ((!resting && !still) || climbing || aligning)
            {
                // (it doesn't turn: it slides straight off whichever way it's going, square to the world)
                Vector3 to = heading;
                Vector3 step = to * (inside ? Mathf.Min(speed * dt, toYou.magnitude) : speed * dt);   // (on you: no further than right over you)
                Vector3 next = p + step;
                if (climbing || aligning) moving = true;   // (busy with the side it stopped against)
                else if (BumpsSlime(next, out var slimeAxis))
                {
                    // into another of them: both shudder, and it goes off another way
                    Jolt(slimeAxis);
                    NewHeading(p, slimeAxis);
                    if (hunting) detourUntil = Time.time + Random.Range(1f, 2.5f);   // (round it, then on)
                }
                else
                {
                    float py = p.y;
                    bool Fits(Vector3 q) => GroundAt(world, q, py, maxClimb + 0.5f) - py <= 0.05f && BodyFree(world, q, py);
                    // (slanting into a wall - or along a tunnel just its size - it slides along it, the
                    // way that's free, rather than stopping at it)
                    bool slideX = !Fits(next) && Mathf.Abs(to.x) > 0.3f && Fits(new Vector3(p.x + step.x, p.y, p.z));
                    bool slideZ = !Fits(next) && !slideX && Mathf.Abs(to.z) > 0.3f && Fits(new Vector3(p.x, p.y, p.z + step.z));
                    if (Fits(next)) { p.x = next.x; p.z = next.z; moving = true; if (!inside && !burning) FeelOverhead(world, p); }
                    else if (slideX) { p.x += step.x; moving = true; }
                    else if (slideZ) { p.z += step.z; moving = true; }
                    else
                    {
                        // bumped flush into something: it squashes against it; then it shuffles itself square
                        // onto the blocks - each of its edges on a block's edge - as if feeling for a better
                        // grip; then it climbs it, or squeezes through a hole in it, or turns off it
                        climbDir = Mathf.Abs(to.x) >= Mathf.Abs(to.z) ? new Vector3(Mathf.Sign(to.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(to.z));
                        Jolt(climbDir);
                        if (Random.value < (hunting ? bounceChance * 0.3f : bounceChance)) Sidestep(p, climbDir);   // (or it just turns off it)
                        else
                        {
                            aligning = true; moving = true;
                            alignTo = new Vector3(Mathf.Round(p.x), p.y, Mathf.Round(p.z));
                            settleAt = -1f;
                        }
                    }
                }
            }
            transform.rotation = Quaternion.identity;

            // lining up: sidling square onto the blocks, then a moment still, then the climb (or not, if
            // squared up there turns out to be nothing to climb - or too much)
            if (aligning)
            {
                Vector3 flat = new Vector3(p.x, 0f, p.z), want = new Vector3(alignTo.x, 0f, alignTo.z);
                flat = Vector3.MoveTowards(flat, want, alignSpeed * dt);
                p.x = flat.x; p.z = flat.z;
                if ((flat - want).sqrMagnitude < 0.0001f)
                {
                    if (settleAt < 0f) settleAt = Time.time + 0.4f;
                    else if (Time.time >= settleAt && upAfter)
                    {
                        // (squared up under a hole in the low ceiling over it: up through it)
                        aligning = false; upAfter = false;
                        if (FindHoleUp(world, p)) { StartSqueezeUp(p); transform.position = p; return; }
                    }
                    else if (Time.time >= settleAt)
                    {
                        aligning = false;
                        Vector3 onward = p + climbDir * 0.1f;
                        float ground = GroundAt(world, onward, p.y, maxClimb + 0.5f);
                        float rise = ground - p.y;
                        if (rise <= 0.05f && BodyFree(world, onward, p.y)) { }   // (squared up, the way's clear after all)
                        else if (rise > 0.05f && rise <= maxClimb + 0.05f && BodyFree(world, onward, ground) && BodyFree(world, p, ground)) { climbing = true; climbTo = ground; }
                        else if (SidleTo(world, p, climbDir, out var over)) { aligning = true; alignTo = over; settleAt = -1f; }   // (a way through its own size just to one side: over it goes, whole)
                        else if (FeelForHole(world, p, climbDir, out var holeAt, out int holeDy))
                        {
                            // it's felt along the face for the biggest hole near: over to it first, if it's
                            // to one side - then in
                            if (new Vector2(holeAt.x - p.x, holeAt.z - p.z).sqrMagnitude > 0.01f) { aligning = true; alignTo = holeAt; settleAt = -1f; }
                            else if (FindHole(world, p, climbDir, holeDy)) StartSqueeze(p);
                        }
                        else if (FindTunnel(world, p, climbDir)) StartCrawl(p);
                        else if (FindCeiling(world, p, climbDir, out float hang)) { scaling = true; scaleTo = hang; }   // (up the wall to the ceiling)
                        else Sidestep(p, climbDir);   // (no way up and no way through: it turns off it)
                    }
                }
                transform.position = p;
                Wobble(dt, true);
                Engulf(dt);
                return;
            }
            // a block's side in the way: it stays against it and oozes slowly up it, then carries on over
            if (climbing)
            {
                p.y = Mathf.MoveTowards(p.y, climbTo, climbSpeed * dt);
                fallSpeed = 0f;
                if (p.y >= climbTo - 0.001f) { climbing = false; perchedUntil = Time.time + 0.75f; }   // (a moment on the lip before it's over)
                transform.position = p;
                Wobble(dt, true);
                Engulf(dt);
                return;
            }
            // down a drop it falls
            float floor = GroundAt(world, p, p.y);
            if (floor < p.y && Time.time < perchedUntil) floor = p.y;
            if (floor > p.y) { p.y = Mathf.MoveTowards(p.y, floor, climbSpeed * dt); fallSpeed = 0f; }
            else if (floor < p.y)
            {
                fallSpeed = Mathf.Min(fallSpeed + 20f * dt, 30f);
                p.y = Mathf.Max(floor, p.y - fallSpeed * dt);
                if (p.y <= floor && fallSpeed > 5f) Jolt(Vector3.up);   // (down hard: it splats, and wobbles back)
            }
            else fallSpeed = 0f;
            transform.position = p;

            Wobble(dt, moving);
            Engulf(dt);
        }

        // ------------------------------------------------------------ squeezing through

        // nothing solid in the space its body would take with its foot at (at.x, y, at.z)
        // (sideways it's all but its full width - Skin short - so it stops flush against what it bumps
        // into rather than sinking into it; lining up squares it onto the blocks to fit an opening its size)
        const float Skin = 0.002f;
        static bool BodyFree(BlockWorld world, Vector3 at, float y)
        {
            float half = Size * 0.5f - Skin;
            int x0 = Mathf.FloorToInt(at.x - half), x1 = Mathf.FloorToInt(at.x + half);
            int z0 = Mathf.FloorToInt(at.z - half), z1 = Mathf.FloorToInt(at.z + half);
            int y0 = Mathf.FloorToInt(y + 0.05f), y1 = Mathf.FloorToInt(y + Size - 0.05f);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int cy = y0; cy <= y1; cy++)
                    {
                        var c = new Vector3Int(x, cy, z);
                        if (world.IsSolid(c) && cy + world.HeightOf(c) > y + 0.05f) return false;   // (a slab under its foot isn't in the way)
                    }
            return true;
        }

        // A hole it could squeeze through, straight ahead of it (squared up on the blocks): a gap one or
        // two blocks across and one or two high in the face of what's in its way, running straight
        // through (up to holeDepth blocks), with room enough on the far side for it to swell back out.
        bool sqAlongX; int sqSign, sqW, sqH;
        float sqEnter, sqExit, sqLat, sqBottom, sqHomeLat, sqHomeY, sqLen, sqStart, sqAlong;
        bool squeezing;
        bool sqL; int sqMissI, sqMissJ, sqCells;   // (an L-shaped hole: which of the four blocks isn't open - across, up)
        // dy: how many blocks above its foot to look (a hole up off the floor); sets sqCells - how many
        // blocks of the face the hole it found is (2, or 3 for an L)
        bool FindHole(BlockWorld world, Vector3 p, Vector3 dir, int dy = 0)
        {
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            int s = (int)Mathf.Sign(alongX ? dir.x : dir.z);
            float along = alongX ? p.x : p.z, lat = alongX ? p.z : p.x;
            int half = (int)(Size * 0.5f);
            int a0 = s > 0 ? Mathf.RoundToInt(along) + half : Mathf.RoundToInt(along) - half - 1;   // (the first layer of blocks in front)
            int lat0 = Mathf.RoundToInt(lat) - half, y0 = Mathf.RoundToInt(p.y) + dy;
            bool Open(int k, int i, int j)
            {
                int a = a0 + s * k;
                var c = alongX ? new Vector3Int(a, y0 + j, lat0 + i) : new Vector3Int(lat0 + i, y0 + j, a);
                return !world.IsSolid(c);
            }
            bool AllOpen(int k) => Open(k, 0, 0) && Open(k, 1, 0) && Open(k, 0, 1) && Open(k, 1, 1);
            bool[,] through = { { true, true }, { true, true } };
            int exit = -1;
            for (int k = 0; k <= holeDepth; k++)
            {
                if (AllOpen(k)) { if (k == 0) return false; exit = k; break; }
                bool any = false;
                for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { through[i, j] &= Open(k, i, j); any |= through[i, j]; }
                if (!any) return false;
            }
            if (exit < 0) return false;
            for (int k = exit; k <= exit + 2; k++) if (!AllOpen(k)) return false;   // (room to come out)
            // three of the four blocks open all the way through: an L - it goes through in that shape
            sqL = false;
            int open3 = 0, mi = 0, mj = 0;
            for (int i = 0; i < 2; i++) for (int j = 0; j < 2; j++) { if (through[i, j]) open3++; else { mi = i; mj = j; } }
            if (open3 == 3)
            {
                sqAlongX = alongX; sqSign = s; sqW = 2; sqH = 2; sqL = true; sqMissI = mi; sqMissJ = mj; sqCells = 3;
                sqEnter = s > 0 ? a0 : a0 + 1;
                sqExit = s > 0 ? a0 + exit : a0 + 1 - exit;
                sqLat = lat0 + 1f;
                sqBottom = y0;
                sqHomeLat = lat; sqHomeY = p.y;
                return true;
            }
            // the biggest opening that runs all the way through: two across, two high, or one
            // (a hole just one block across and high it crawls into instead, however far it goes: see Crawl)
            (int i0, int j0, int w, int h)[] tries = { (0, 0, 2, 1), (0, 1, 2, 1), (0, 0, 1, 2), (1, 0, 1, 2) };
            foreach (var t in tries)
            {
                bool ok = true;
                for (int i = t.i0; i < t.i0 + t.w; i++) for (int j = t.j0; j < t.j0 + t.h; j++) ok &= through[i, j];
                if (!ok) continue;
                sqAlongX = alongX; sqSign = s; sqW = t.w; sqH = t.h; sqCells = t.w * t.h;
                sqEnter = s > 0 ? a0 : a0 + 1;
                sqExit = s > 0 ? a0 + exit : a0 + 1 - exit;
                sqLat = lat0 + t.i0 + t.w * 0.5f;
                sqBottom = y0 + t.j0;
                sqHomeLat = lat; sqHomeY = p.y;
                return true;
            }
            return false;
        }

        void StartSqueeze(Vector3 p)
        {
            squeezing = true; sqStart = Time.time; sqIn = 0f; sqLookAt = 0f; sqRoom = false;
            sqAlong = sqAlongX ? p.x : p.z;
            // squeezed thin it draws out long (about keeping its bulk), but no longer than four blocks
            sqLen = Mathf.Clamp(Size * Size * Size / (sqL ? 3f : sqW * sqH) * 0.55f, Size, 4f);
        }

        // three steps: it pushes itself into the hole - a thin length of it going in, the rest of it
        // outside shrinking slowly as it goes - then eases the whole of itself, thin and long, through,
        // then swells back out to its own shape on the far side
        float sqIn;   // (how far its front end has gone, from the near face of the hole)
        float sqToLat, sqToY, sqLookAt; bool sqRoom;   // (where it comes out to be itself again, and is there room)

        // where on the far side of a hole it can be its full size again, its back to the hole: where it
        // was before, if there's room, else a block to either side, or a block lower or higher
        bool RoomOut(BlockWorld world)
        {
            float a = sqExit + sqSign * (Size * 0.5f);
            float[] lats = { sqHomeLat, sqHomeLat - 1f, sqHomeLat + 1f };
            float[] ys = { sqHomeY, sqHomeY - 1f, sqHomeY + 1f };
            foreach (float y in ys)
                foreach (float l in lats)
                {
                    var at = sqAlongX ? new Vector3(a, 0f, l) : new Vector3(l, 0f, a);
                    if (!BodyFree(world, at, y)) continue;
                    sqToLat = l; sqToY = y;
                    return true;
                }
            return false;
        }

        // It flows through as it went in, and comes out as the same thing backwards. Its front end goes
        // on at an even pace; behind the hole, the rest of it shrinks against the near face as it goes in;
        // in the hole, a thin length of it; out the far side, it grows against the far face - stopped
        // there, its back to the hole, swelling slowly as more of it comes through - till all of it is
        // out and itself again. (With a hole shorter than it is long, it can be going in and coming out
        // at once.) It only comes out while there's room on the far side; with none, it waits in the hole.
        void Squeeze(BlockWorld world, float dt)
        {
            float wide = sqW * Fill, high = sqH * Fill, holeY = sqBottom + (sqH - high) * 0.5f;
            float depth = sqSign * (sqExit - sqEnter), L = sqLen;
            wobble += dt * 3f;
            float sw = Mathf.Sin(wobble) * 0.012f;
            if (Time.time >= sqLookAt) { sqRoom = RoomOut(world); sqLookAt = Time.time + 0.4f; }
            float q = sqIn + squeezeSpeed * dt;
            if (q > depth && !sqRoom) { q = Mathf.Max(sqIn, depth); sw += Mathf.Sin(Time.time * 1.7f) * 0.012f; }   // (no room: it waits, throbbing)
            sqIn = q;
            float behind = Mathf.Max(0f, L - q), inHole0 = Mathf.Max(0f, q - L), inHole1 = Mathf.Min(q, depth), out_ = Mathf.Max(0f, q - depth);
            if (q >= L + depth)
            {
                // all through: itself again, its back to the hole
                tongue.gameObject.SetActive(false); tongue2.gameObject.SetActive(false); ahead.gameObject.SetActive(false); body.gameObject.SetActive(true);
                BlobOff();
                float a = sqExit + sqSign * (Size * 0.5f);
                transform.position = sqAlongX ? new Vector3(a, sqToY, sqToLat) : new Vector3(sqToLat, sqToY, a);
                body.localScale = Vector3.one * Size; body.localPosition = new Vector3(0f, Size * 0.5f, 0f); body.localRotation = Quaternion.identity;
                squeezing = false; rethinkAt = 0f; perchedUntil = Time.time + 0.4f; home = transform.position;
                return;
            }
            // behind: against the near face, shrinking as it goes in
            Vector3 bPos = default, bSize = default;
            if (behind > 0f)
            {
                float k = 1f - behind / L;
                float lo = Mathf.Max(0.04f, Size * (1f - k)), co = Mathf.Lerp(Size, wide, k), ho = Mathf.Lerp(Size, high, k);
                float oLat = Mathf.Lerp(sqHomeLat, sqLat, k), oBottom = Mathf.Lerp(sqHomeY, holeY, k);
                float oAlong = sqEnter - sqSign * lo * 0.5f;
                bPos = sqAlongX ? new Vector3(oAlong, oBottom, oLat) : new Vector3(oLat, oBottom, oAlong);
                bSize = Shape(lo, co * (1f - Mathf.Abs(sw) * 0.5f), ho * (1f - Mathf.Abs(sw) * 0.5f));
            }
            // out the far side: against the far face, growing as it comes out
            Vector3 aPos = default, aSize = default;
            if (out_ > 0f)
            {
                float k = Mathf.Clamp01(out_ / L), e = k * k * (3f - 2f * k);
                float lo = Mathf.Max(0.04f, Size * e) * (1f - Mathf.Abs(sw)), co = Mathf.Lerp(wide, Size, e), ho = Mathf.Lerp(high, Size, e);
                float oLat = Mathf.Lerp(sqLat, sqToLat, e), oBottom = Mathf.Lerp(holeY, sqToY, e);
                float oAlong = sqExit + sqSign * (lo * 0.5f);   // (its back against the far face, however it sways)
                aPos = sqAlongX ? new Vector3(oAlong, oBottom, oLat) : new Vector3(oLat, oBottom, oAlong);
                aSize = Shape(lo, co * (1f - Mathf.Abs(sw) * 0.5f), ho * (1f - Mathf.Abs(sw) * 0.5f));
            }
            // the body is whichever of those there is (behind first); the other its own box
            bool hasB = behind > 0f, hasA = out_ > 0f;
            Vector3 mPos = hasB ? bPos : hasA ? aPos : Vector3.zero, mSize = hasB ? bSize : aSize;
            if (hasB || hasA)
            {
                transform.position = mPos;
                body.gameObject.SetActive(true);
                body.localScale = mSize; body.localPosition = new Vector3(0f, mSize.y * 0.5f, 0f); body.localRotation = Quaternion.identity;
            }
            else
            {
                body.gameObject.SetActive(false);
                float mid = sqEnter + sqSign * (inHole0 + inHole1) * 0.5f;
                transform.position = sqAlongX ? new Vector3(mid, holeY, sqLat) : new Vector3(sqLat, holeY, mid);
            }
            if (hasB && hasA)
            {
                ahead.gameObject.SetActive(true);
                ahead.position = aPos + Vector3.up * aSize.y * 0.5f;
                ahead.localScale = aSize;
            }
            else ahead.gameObject.SetActive(false);
            // in the hole: the thin length of it
            float li = inHole1 - inHole0;
            if (li > 0.01f)
            {
                float tAlong = sqEnter + sqSign * (inHole0 + inHole1) * 0.5f;
                tongue.gameObject.SetActive(true);
                if (sqL)
                {
                    // an L: a bar along the row that's open both across, and the arm in the other row -
                    // meeting at the line between the rows, so it's one shape
                    float line = sqBottom + 1f, lat0 = sqLat - 1f;
                    float barY0 = sqMissJ == 0 ? line : sqBottom + Gap, barY1 = sqMissJ == 0 ? sqBottom + 2f - Gap : line;
                    float armY0 = sqMissJ == 0 ? sqBottom + Gap : line, armY1 = sqMissJ == 0 ? line : sqBottom + 2f - Gap;
                    int armI = 1 - sqMissI;
                    float armLat0 = armI == 0 ? lat0 + Gap : lat0 + 1f, armLat1 = armI == 0 ? lat0 + 1f : lat0 + 2f - Gap;
                    tongue.position = sqAlongX ? new Vector3(tAlong, (barY0 + barY1) * 0.5f, sqLat) : new Vector3(sqLat, (barY0 + barY1) * 0.5f, tAlong);
                    tongue.localScale = Shape(li, 2f - Gap * 2f, barY1 - barY0);
                    float armLat = (armLat0 + armLat1) * 0.5f, armY = (armY0 + armY1) * 0.5f;
                    tongue2.gameObject.SetActive(true);
                    tongue2.position = sqAlongX ? new Vector3(tAlong, armY, armLat) : new Vector3(armLat, armY, tAlong);
                    tongue2.localScale = Shape(li, armLat1 - armLat0, armY1 - armY0);
                }
                else
                {
                    tongue.position = sqAlongX ? new Vector3(tAlong, holeY + high * 0.5f, sqLat) : new Vector3(sqLat, holeY + high * 0.5f, tAlong);
                    tongue.localScale = Shape(li, wide, high);
                    tongue2.gameObject.SetActive(false);
                }
            }
            else { tongue.gameObject.SetActive(false); tongue2.gameObject.SetActive(false); }
            BlobShow();
        }

        // a size given as along the hole, across it and up
        Vector3 Shape(float along, float across, float up) => sqAlongX ? new Vector3(along, up, across) : new Vector3(across, up, along);

        // ------------------------------------------------------------ crawling through tunnels

        // A tunnel one block across and high, in the face of what's in its way: it pushes itself in
        // (the rest of it outside shrinking as it goes, as through a hole), then crawls along it as a thin
        // length of jelly - round corners, up and down shafts, back out of a dead end the way it came -
        // until it comes to room enough to be itself again, pours out into it, and swells back into shape.
        bool crawling;
        readonly List<Vector3> trail = new List<Vector3>();    // (the way it has come: the middle of each block it's been through)
        readonly List<float> trailS = new List<float>();       // (how far along the way each of those is)
        float crHead, crExitS;
        bool crOut;                     // (it has found room ahead, and is pouring out into it)
        Vector3Int crCell, crDir;       // (the block its front end is in, and the way it's going)
        Vector3 crFace, crHomeFoot, crRoomMin;
        float crHomeLat, crHomeY;
        Vector3Int crEntry, deadTunnel; // (the tunnel's first block; one that came to a dead end)
        float deadUntil;                // (it won't try that one again till then)
        const float Thin = 0.98f;       // (how thick it is in a tunnel: all but filling it)
        const float Fill = 0.98f;       // (how much of a hole it fills, squeezing through)
        const float Gap = (1f - Fill) * 0.5f;   // (the hair of room it leaves at each side)

        static Vector3 Mid(Vector3Int c) => new Vector3(c.x + 0.5f, c.y + 0.5f, c.z + 0.5f);

        // squared up against what's in its way: a block-sized gap in the face that leads somewhere
        bool FindTunnel(BlockWorld world, Vector3 p, Vector3 dir)
        {
            bool alongX = Mathf.Abs(dir.x) > 0.5f;
            int s = (int)Mathf.Sign(alongX ? dir.x : dir.z);
            float along = alongX ? p.x : p.z, lat = alongX ? p.z : p.x;
            int half = (int)(Size * 0.5f);
            int a0 = s > 0 ? Mathf.RoundToInt(along) + half : Mathf.RoundToInt(along) - half - 1;
            int lat0 = Mathf.RoundToInt(lat) - half, y0 = Mathf.RoundToInt(p.y);
            var d = alongX ? new Vector3Int(s, 0, 0) : new Vector3Int(0, 0, s);
            (int i, int j)[] order = { (0, 0), (1, 0), (0, 1), (1, 1) };   // (low ones first)
            foreach (var o in order)
            {
                var c = alongX ? new Vector3Int(a0, y0 + o.j, lat0 + o.i) : new Vector3Int(lat0 + o.i, y0 + o.j, a0);
                if (world.IsSolid(c)) continue;
                if (c == deadTunnel && Time.time < deadUntil) continue;   // (it went nowhere last time)
                // (it has to lead somewhere: on, or round a corner)
                bool leads = false;
                foreach (var n in Ways) if (n != -d && !world.IsSolid(c + n)) { leads = true; break; }
                if (!leads) continue;
                crCell = c; crDir = d; crEntry = c;
                crFace = Mid(c) - (Vector3)d * 0.5f;
                crHomeLat = lat; crHomeY = p.y; crHomeFoot = p;
                return true;
            }
            return false;
        }
        static readonly Vector3Int[] Ways = { Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), Vector3Int.up, Vector3Int.down };

        void StartCrawl(Vector3 p)
        {
            crawling = true; crHead = 0f; crOut = false; crBacking = false;
            crSeen.Clear(); crSeen.Add(crCell); crOutside = crCell - crDir;
            sqLen = Mathf.Clamp(Size * Size * Size * 0.55f, Size, 4f);   // (as long as it gets, thin as a block)
            trail.Clear(); trailS.Clear();
            trail.Add(crFace); trailS.Add(0f);
            trail.Add(Mid(crCell)); trailS.Add(0.5f);
            sqAlongX = crDir.x != 0; sqSign = crDir.x + crDir.z;
            sqEnter = sqAlongX ? crFace.x : crFace.z;
            sqLat = sqAlongX ? crFace.z : crFace.x;
        }

        // room enough to be itself again just past c, the way d: two blocks on that way, two by two
        // across it, lined up on the tunnel; the lowest place there is (null if none)
        bool RoomPast(BlockWorld world, Vector3Int c, Vector3Int d, out Vector3 min)
        {
            min = default;
            // the two ways across d
            Vector3Int u, v;
            if (d.x != 0) { u = new Vector3Int(0, 1, 0); v = new Vector3Int(0, 0, 1); }
            else if (d.z != 0) { u = new Vector3Int(1, 0, 0); v = new Vector3Int(0, 1, 0); }
            else { u = new Vector3Int(1, 0, 0); v = new Vector3Int(0, 0, 1); }
            int[] offs = { 0, -1 };   // (the tunnel's own row and column first, then the ones below and behind)
            foreach (int ov in offs)
                foreach (int ou in offs)
                {
                    bool free = true;
                    var lo = new Vector3Int(int.MaxValue, int.MaxValue, int.MaxValue);
                    for (int k = 1; k <= 2 && free; k++)
                        for (int a = 0; a < 2 && free; a++)
                            for (int b = 0; b < 2 && free; b++)
                            {
                                var cell = c + d * k + u * (ou + a) + v * (ov + b);
                                if (world.IsSolid(cell)) free = false;
                                lo = Vector3Int.Min(lo, cell);
                            }
                    if (!free) continue;
                    min = new Vector3(lo.x, lo.y, lo.z);
                    return true;
                }
            return false;
        }

        // the next block for its front end, from c going d: straight on, or round a corner (towards
        // what it's after if it can), or - a dead end - none
        // (in a maze of tunnels: never back into a block it's already been through - of the ways it
        // hasn't tried, any one, as it feels them)
        bool NextCell(BlockWorld world, Vector3Int c, Vector3Int d, Vector3 after, out Vector3Int next)
        {
            next = c;
            float best = float.MaxValue; bool found = false;
            foreach (var n in Ways)
            {
                var cell = c + n;
                if (n == -d || world.IsSolid(cell) || crSeen.Contains(cell)) continue;
                float score = Random.value - (n == d ? 0.35f : 0f);   // (blind: any way it hasn't tried, straight on a little more often)
                if (hunting) score += (Mid(cell) - after).magnitude * 0.6f;   // (unless it's heard something: then mostly the way that sounded)
                if (score < best) { best = score; next = cell; found = true; }
            }
            if (found) crSeen.Add(next);
            return found;
        }
        // (somewhere from c it hasn't tried yet)
        bool Untried(BlockWorld world, Vector3Int c)
        {
            foreach (var n in Ways) { var cell = c + n; if (!world.IsSolid(cell) && !crSeen.Contains(cell) && cell != crOutside) return true; }
            return false;
        }
        readonly HashSet<Vector3Int> crSeen = new HashSet<Vector3Int>();   // (the blocks of the tunnels it's been through)
        Vector3Int crOutside;           // (the block just outside the mouth it came in by)
        bool crBacking;                 // (backing out of a dead end, to the last place it could have gone another way)

        void AddPoint(Vector3 pt)
        {
            trailS.Add(trailS[trailS.Count - 1] + (pt - trail[trail.Count - 1]).magnitude);
            trail.Add(pt);
        }

        // the point s along the way it has come
        Vector3 Along(float sAt)
        {
            if (sAt <= 0f) return trail[0];
            for (int i = 1; i < trail.Count; i++)
                if (sAt <= trailS[i]) return Vector3.Lerp(trail[i - 1], trail[i], (sAt - trailS[i - 1]) / Mathf.Max(0.0001f, trailS[i] - trailS[i - 1]));
            return trail[trail.Count - 1];
        }

        void Crawl(BlockWorld world, float dt, Vector3 after)
        {
            float thin = Thin;
            wobble += dt * 3f;
            float sw = Mathf.Sin(wobble) * 0.012f;
            // Its front end goes on at an even pace, as through a hole: behind the tunnel the rest of
            // it shrinks against the face as it goes in; in the tunnel, a thin length of it; and out the
            // far end - once there's room enough - it grows against the far face, stopped there, its
            // back to the tunnel, swelling slowly as more of it comes through, till it's all out (the
            // same as going in, backwards). With no room (something put in the way) it waits in the tunnel.
            float L = sqLen;
            if (crOut && Time.time >= crLookAt)
            {
                crLookAt = Time.time + 0.4f;
                crRoom = BodyFree(world, new Vector3(crRoomMin.x + Size * 0.5f, 0f, crRoomMin.z + Size * 0.5f), crRoomMin.y);
            }
            if (crBacking)
            {
                // a dead end: it backs out the way it came - its back end leading, the rest of it
                // following - till it's back at a place it could have gone another way, and goes that way
                crHead -= squeezeSpeed * dt;
                while (crBacking && trail.Count > 2 && crHead <= trailS[trailS.Count - 2])
                {
                    trail.RemoveAt(trail.Count - 1); trailS.RemoveAt(trailS.Count - 1);
                    var c = Vector3Int.FloorToInt(trail[trail.Count - 1]);
                    if (!Untried(world, c)) continue;
                    crCell = c;
                    var back = trail.Count > 2 ? Vector3Int.FloorToInt(trail[trail.Count - 2]) : crOutside;
                    crDir = c - back;
                    crHead = trailS[trailS.Count - 1];
                    crBacking = false;
                }
                if (crBacking && crHead <= 0f)
                {
                    // nowhere: every way tried. Back out of it, itself again where it was, and it
                    // leaves that tunnel be for a while
                    deadTunnel = crEntry; deadUntil = Time.time + 30f;
                    crawling = false; crBacking = false;
                    BlobOff();
                    ahead.gameObject.SetActive(false);
                    body.gameObject.SetActive(true);
                    transform.position = new Vector3(crHomeFoot.x, crHomeY, crHomeFoot.z);
                    body.localScale = Vector3.one * Size; body.localPosition = new Vector3(0f, Size * 0.5f, 0f); body.localRotation = Quaternion.identity;
                    rethinkAt = 0f; perchedUntil = Time.time + 0.4f; home = transform.position;
                    return;
                }
                crHead = Mathf.Max(0f, crHead);
            }
            else
            {
                float q = crHead + squeezeSpeed * dt;
                if (crOut && q > crExitS && !crRoom) { q = Mathf.Max(crHead, crExitS); sw += Mathf.Sin(Time.time * 1.7f) * 0.012f; }
                crHead = q;
            }
            // more of the way ahead, as its front end comes to the end of what's known
            while (!crOut && !crBacking && crHead > trailS[trailS.Count - 1] - 0.01f)
            {
                if (RoomPast(world, crCell, crDir, out var room))
                {
                    // room: the far end of the tunnel, where it comes out
                    crRoomMin = room;
                    crExitDir = crDir;
                    crExitFace = Mid(crCell) + (Vector3)crDir * 0.5f;
                    AddPoint(crExitFace);
                    crExitS = trailS[trailS.Count - 1];
                    crOut = true; crRoom = true; crLookAt = Time.time + 0.4f;
                    break;
                }
                if (NextCell(world, crCell, crDir, after, out var next))
                {
                    crDir = next - crCell; crCell = next;
                    AddPoint(Mid(next));
                }
                else
                {
                    // a dead end (or every way from here already tried): back it goes
                    crBacking = true;
                    crHead = trailS[trailS.Count - 1];
                    break;
                }
            }
            float E = crOut ? crExitS : float.MaxValue;
            float behind = Mathf.Max(0f, L - crHead), s0 = Mathf.Max(0f, crHead - L), s1 = Mathf.Min(crHead, E);
            float out_ = crOut ? Mathf.Max(0f, crHead - E) : 0f;
            if (crOut && crHead >= L + E)
            {
                // all out: itself again, its back to the tunnel
                BlobOff();
                ahead.gameObject.SetActive(false);
                body.gameObject.SetActive(true);
                transform.position = new Vector3(crRoomMin.x + Size * 0.5f, crRoomMin.y, crRoomMin.z + Size * 0.5f);
                body.localScale = Vector3.one * Size; body.localPosition = new Vector3(0f, Size * 0.5f, 0f); body.localRotation = Quaternion.identity;
                crawling = false; rethinkAt = 0f; perchedUntil = Time.time + 0.4f; home = transform.position;
                return;
            }
            // behind: still going in, against the face, shrinking as more goes in
            Vector3 bPos = default, bSize = default;
            if (behind > 0f)
            {
                float k = 1f - behind / L;
                float lo = Mathf.Max(0.04f, Size * (1f - k)), co = Mathf.Lerp(Size, thin, k), ho = Mathf.Lerp(Size, thin, k);
                Vector3 face = trail[0], d = (Vector3)StartDir();
                float oLat = Mathf.Lerp(crHomeLat, sqAlongX ? face.z : face.x, k);
                float oBottom = Mathf.Lerp(crHomeY, face.y - thin * 0.5f, k);
                Vector3 oMid = face - d * lo * 0.5f;
                bPos = sqAlongX ? new Vector3(oMid.x, oBottom, oLat) : new Vector3(oLat, oBottom, oMid.z);
                float c0 = co * (1f - Mathf.Abs(sw) * 0.5f), t0 = ho * (1f - Mathf.Abs(sw) * 0.5f);
                bSize = sqAlongX ? new Vector3(lo, t0, c0) : new Vector3(c0, t0, lo);
            }
            // out the far end: against the far face, growing as more comes out (whichever way the
            // tunnel comes out - up out of a shaft, too)
            Vector3 aPos = default, aSize = default;
            if (out_ > 0f)
            {
                float k = Mathf.Clamp01(out_ / L), e = k * k * (3f - 2f * k);
                Vector3 d = crExitDir, ad = Abs(d), toMid = crRoomMin + Vector3.one * Size * 0.5f;
                float lo = Mathf.Max(0.04f, Size * e) * (1f - Mathf.Abs(sw)), across = Mathf.Lerp(thin, Size, e) * (1f - Mathf.Abs(sw) * 0.5f);
                Vector3 c = Vector3.Lerp(crExitFace, toMid, e);
                c -= d * Vector3.Dot(c - crExitFace, d);          // (on the face...)
                c += d * (lo * 0.5f);                      // (...and out from it)
                aSize = ad * lo + (Vector3.one - ad) * across;
                aPos = c - Vector3.up * aSize.y * 0.5f;
            }
            // the body is whichever of those there is (behind first); the other its own box
            bool hasB = behind > 0f, hasA = out_ > 0f;
            if (hasB || hasA)
            {
                Vector3 mSize = hasB ? bSize : aSize;
                transform.position = hasB ? bPos : aPos;
                body.gameObject.SetActive(true);
                body.localScale = mSize; body.localPosition = new Vector3(0f, mSize.y * 0.5f, 0f); body.localRotation = Quaternion.identity;
            }
            else
            {
                body.gameObject.SetActive(false);
                transform.position = Along(s1);
            }
            if (hasB && hasA)
            {
                ahead.gameObject.SetActive(true);
                ahead.position = aPos + Vector3.up * aSize.y * 0.5f;
                ahead.localScale = aSize;
            }
            else ahead.gameObject.SetActive(false);
            ShowPieces(s0, s1, thin * (1f - Mathf.Abs(sw) * 0.4f));
            BlobShow();
        }
        Vector3 crExitFace; Vector3Int crExitDir;

        float crLookAt; bool crRoom;

        Vector3Int StartDir()
        {
            var d = trail[1] - trail[0];
            return new Vector3Int(Mathf.RoundToInt(d.x * 2f), Mathf.RoundToInt(d.y * 2f), Mathf.RoundToInt(d.z * 2f));
        }
        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // the thin length of it from s0 to s1 along the way, drawn as one box for each straight run of
        // it. The jelly is see-through, so where two boxes overlap it shows thicker - a darker little cube
        // - and nothing may overlap: a straight run is one box however many blocks long, at a corner only
        // the run coming in fills the corner (the run going out starts just past it), and the ends at the
        // tunnel's mouths stop flush with the face, where the rest of it outside takes over.
        void ShowPieces(float s0, float s1, float thick)
        {
            float h = thick * 0.5f;
            bool atExit = crOut && s1 >= crExitS - 0.001f, first = true;
            int i = 1;
            while (i < trail.Count && s1 > s0)
            {
                if (trailS[i] <= s0) { i++; continue; }
                if (trailS[i - 1] >= s1) break;
                Vector3 dir = (trail[i] - trail[i - 1]).normalized;
                int j = i;
                while (j + 1 < trail.Count && trailS[j] < s1 && Vector3.Dot((trail[j + 1] - trail[j]).normalized, dir) > 0.99f) j++;
                float a = Mathf.Max(s0, trailS[i - 1]), b = Mathf.Min(s1, trailS[j]);
                i = j + 1;
                if (b <= a) continue;
                bool isFront = b >= s1 - 0.0001f;
                float back = first ? (s0 > 0.001f ? h : 0f) : -h;          // (its tail end rounded; flush at the mouth; past a corner)
                float fwd = isFront ? (atExit ? 0f : h) : h;                  // (its front end; flush at the far mouth; into a corner)
                first = false;
                Vector3 pa = Along(a) - dir * back, pb = Along(b) + dir * fwd;
                float len = Vector3.Dot(pb - pa, dir);
                if (len <= 0.01f) continue;
                Vector3 ad = Abs(dir);
                BlobAdd((pa + pb) * 0.5f, ad * len + (Vector3.one - ad) * thick);
            }
        }

        void OnDestroy() { if (blobGo != null) Destroy(blobGo); if (blobMesh != null) Destroy(blobMesh); }

        // ------------------------------------------------------------ fire

        // It burns. Lava sets it alight, and a lit torch - one it slides over, one you're holding while
        // it has you, or one you put to it (right-click it holding one) - and so does another of them
        // burning, touching it. Alight, it can't hear for the roar of it - but it doesn't panic: it goes
        // on slowly as it was, writhing, hissing, flames streaming off it and a glow round it, darkening as it chars,
        // till it's burnt out and sinks down dead (see Collapse). It burns like thermite: white-hot, and
        // nothing puts it out - not water, not even under it.
        bool burning;
        float burnStart, nextHiss, charred;
        Light fireLight;
        readonly List<(Transform t, float born, float life, Vector3 at, float size)> flames = new List<(Transform, float, float, Vector3, float)>();
        static Material[] flameMats;
        MaterialPropertyBlock tint;
        /// <summary>Burning, or burnt out and sinking down dead: as good as dead (kept and put away as its corpse, not as a slime).</summary>
        public bool IsDying => burning || dieStart >= 0f;
        /// <summary>Squeezing through a hole or crawling down a tunnel (not its usual cube: see Bodies).</summary>
        public bool Squeezing => squeezing || upSqueezing || crawling;

        /// <summary>The nearest slime along a ray from o going d, within max (null if none); dist: how far.</summary>
        public static PaleSlime Pick(Vector3 o, Vector3 d, float max, out float dist)
        {
            PaleSlime best = null; dist = max;
            foreach (var s in All)
            {
                if (s == null) continue;
                Vector3 p = s.transform.position, h = new Vector3(Size * 0.5f, 0f, Size * 0.5f);
                if (Torches.RayBox(o, d, p - h, p + h + Vector3.up * Size, out float t) && t >= 0f && t < dist) { dist = t; best = s; }
            }
            return best;
        }

        /// <summary>Sets it alight (nothing, if it already is).</summary>
        public void Ignite()
        {
            if (burning || body == null) return;
            burning = true; burnStart = Time.time;
            hunting = false; resting = false;
            if (onCeiling || scaling) LetGo();   // (it lets go of the ceiling, and drops)
            if (fireLight == null)
            {
                var go = new GameObject("Burning");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, Size * 0.8f, 0f);
                fireLight = go.AddComponent<Light>();
                fireLight.type = LightType.Point;
                fireLight.color = new Color(1f, 0.86f, 0.62f);   // (white-hot, like thermite)
                fireLight.range = 10f;
                fireLight.shadows = LightShadows.None;
            }
            fireLight.enabled = true;
            Noise.Make(transform.position + Vector3.up, 8f, this);   // (a whoomph)
        }

        // something to set it alight, where it is: lava under or in it, a lit torch in it
        bool FireAt(BlockWorld world, Vector3 p)
        {
            var torches = Torches.Instance;
            float half = Size * 0.5f - 0.05f;
            int x0 = Mathf.FloorToInt(p.x - half), x1 = Mathf.FloorToInt(p.x + half);
            int z0 = Mathf.FloorToInt(p.z - half), z1 = Mathf.FloorToInt(p.z + half);
            int y0 = Mathf.FloorToInt(p.y - 0.05f), y1 = Mathf.FloorToInt(p.y + Size - 0.05f);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++)
                    {
                        var c = new Vector3Int(x, y, z);
                        if (world.IsLiquid(c) && world.GlowsId(world.GetBlockId(c))) return true;   // (lava)
                        if (y > y0 && torches != null && torches.IsLit(c)) return true;              // (a lit torch)
                    }
            return false;
        }

        // catching fire, burning and burning away; true once it's gone
        bool Fire(BlockWorld world, float dt)
        {
            if (dieStart >= 0f) { Collapse(world, dt); return true; }   // (dying: nothing brings it back)
            Vector3 p = transform.position;
            if (!burning)
            {
                bool lit = FireAt(world, p);
                // (it has you, and you've a lit torch in your hand)
                if (!lit && Engulfing == this)
                {
                    var inv = Inventory.Instance;
                    if (inv != null && ((!inv.Held.IsEmpty && inv.Held.kind == ItemKind.Torch) || (!inv.Worn(Inventory.Gear.LeftHand).IsEmpty && inv.Worn(Inventory.Gear.LeftHand).kind == ItemKind.Torch))) lit = true;
                }
                if (lit) Ignite();
                else { ShowFlames(dt); return false; }
            }
            // (once alight, it burns till it's burnt out: like thermite, water doesn't touch it)
            float k = Mathf.Clamp01((Time.time - burnStart) / Mathf.Max(0.1f, burnFor));
            charred = Mathf.Max(charred, k);
            // (it sets alight any of them it touches)
            foreach (var o in All)
            {
                if (o == this || o.burning) continue;
                Vector3 q = o.transform.position;
                if (Mathf.Abs(q.x - p.x) < Size + 0.1f && Mathf.Abs(q.z - p.z) < Size + 0.1f && Mathf.Abs(q.y - p.y) < Size + 0.1f) o.Ignite();
            }
            if (Time.time >= nextHiss) { nextHiss = Time.time + 0.5f; Noise.Make(p + Vector3.up, 6f, this); }   // (hissing, spitting)
            if (fireLight != null) fireLight.intensity = (3.4f + Mathf.Sin(Time.time * 17f) * 0.6f + Mathf.Sin(Time.time * 41f) * 0.4f) * (1f - k * 0.5f);
            ShowFlames(dt);
            if (k >= 1f)
            {
                if (Engulfing == this) Release();
                if (squeezing || upSqueezing || crawling)
                {
                    // (burnt out partway through a hole or a tunnel - no room to lie: it burns away to nothing)
                    Noise.Make(p + Vector3.up, 5f, this);
                    Destroy(gameObject);
                    return true;
                }
                // burnt out: it sinks down flat where it is, and is left lying there dead
                Collapse(world, dt);
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------ dying

        // Burnt out, it sinks straight down - only its height goes, from two blocks to half a block, its
        // bottom on the ground - easing square onto the blocks as it goes, the flames dying with it;
        // then it's gone, and its corpse lies where it was: four Slime Corpse blocks, two by two, half
        // a block high (they stay - they're saved with the world). If the corpse block isn't there
        // (block assets not rebuilt yet) it leaves a SlimeCorpse object instead.
        float dieStart = -1f;
        void Collapse(BlockWorld world, float dt)
        {
            Vector3 p = transform.position;
            if (dieStart < 0f)
            {
                dieStart = Time.time;
                hunting = false; resting = true; climbing = false; aligning = false;
                if (onCeiling || scaling) LetGo();
                Noise.Make(p + Vector3.up, 5f, this);   // (a wet, slumping hiss)
            }
            // (if it was in the air, it drops first - still sinking as it goes)
            float floor = GroundAt(world, p, p.y, 0.5f);
            if (floor < p.y - 0.001f) { fallSpeed = Mathf.Min(fallSpeed + 20f * dt, 30f); p.y = Mathf.Max(floor, p.y - fallSpeed * dt); transform.position = p; }
            else fallSpeed = 0f;
            float t = Mathf.Clamp01((Time.time - dieStart) / Mathf.Max(0.1f, dieFor));
            float e = t * t * (3f - 2f * t);
            // (easing square onto the blocks, so its corpse - whole blocks - lies just where it sank;
            // onto the nearest spot it fits, so it never sinks into a wall)
            // (worked out once it's down on the ground, not while it's still dropping)
            if (!dieSquareFound && floor >= p.y - 0.001f) { dieSquare = SquareSpot(world, p); dieSquareFound = true; }
            if (dieSquareFound)
            {
                Vector3 flat = Vector3.MoveTowards(new Vector3(p.x, 0f, p.z), new Vector3(dieSquare.x, 0f, dieSquare.z), 0.6f * dt);
                p.x = flat.x; p.z = flat.z; transform.position = p;
            }
            float high = Mathf.Lerp(Size, SlimeCorpse.High, e) * (1f - Mathf.Sin(Time.time * 19f) * 0.02f * (1f - t));   // (a last few twitches)
            body.localScale = new Vector3(Size, Mathf.Min(high, Size), Size);
            body.localPosition = new Vector3(0f, body.localScale.y * 0.5f, 0f);
            body.localRotation = Quaternion.identity;
            charred = 1f;
            ApplyLook(world);
            if (fireLight != null) fireLight.intensity = 1.3f * (1f - e);
            ShowFlames(dt);
            if (t >= 1f)
            {
                // (where it was squaring itself up to - even if a short dieFor left it short of there)
                Vector3 at = dieSquareFound ? new Vector3(dieSquare.x, transform.position.y, dieSquare.z) : transform.position;
                if (!LeaveCorpse(world, at)) SlimeCorpse.Make(at);
                Destroy(gameObject);
            }
        }

        // its corpse, as blocks: Slime Corpse in each of the four cells under it (two by two, on
        // the floor it sank onto) that's free - air, standing grass, liquid. False if there's no
        // such block to leave.
        Vector3 dieSquare; bool dieSquareFound;
        // the nearest spot squared up on the blocks (its middle on a block corner) where it fits
        // - or where it is, if there's none
        Vector3 SquareSpot(BlockWorld world, Vector3 p)
        {
            float[] xs = { Mathf.Round(p.x), Mathf.Round(p.x) + (p.x >= Mathf.Round(p.x) ? 1f : -1f) };
            float[] zs = { Mathf.Round(p.z), Mathf.Round(p.z) + (p.z >= Mathf.Round(p.z) ? 1f : -1f) };
            foreach (float x in xs)
                foreach (float z in zs)
                {
                    var q = new Vector3(x, p.y, z);
                    if (BodyFree(world, q, p.y)) return q;
                }
            return p;
        }

        static BlockType corpseType;
        bool LeaveCorpse(BlockWorld world, Vector3 foot)
        {
            if (corpseType == null) corpseType = world.TypeById("slime_corpse");
            if (corpseType == null) return false;
            ushort id = world.registry.IdOf(corpseType);
            int x0 = Mathf.RoundToInt(foot.x) - 1, z0 = Mathf.RoundToInt(foot.z) - 1, y = Mathf.FloorToInt(foot.y + 0.05f);
            if (y < world.WorldFloorY || y > world.WorldTopY) return true;   // (off the bottom or top of the world: nothing to leave)
            for (int x = x0; x <= x0 + 1; x++)
                for (int z = z0; z <= z0 + 1; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    ushort put = id;
                    if (world.GetBlockType(c) == corpseType && corpseType.fullBlock != null)
                    {
                        // (dying on another's corpse: the two make a whole block of it - unless you're standing there)
                        if (player != null && player.Overlaps(c)) continue;
                        put = world.registry.IdOf(corpseType.fullBlock);
                    }
                    else if (!world.CanReplace(c)) continue;
                    world.SetBlockSoon(c, put);   // (the chunks redone over the next frames, not four times now)
                    if (WorldNet.IsClient) WorldNet.RequestBlock?.Invoke(c, put);   // (in someone else's world: ask the host to keep it too)
                }
            return true;
        }

        /// <summary>The slime's jelly (for its corpse), or null if it can't be made.</summary>
        public static Material Jelly() { var m = Materials(); return m != null ? m[0] : null; }

        static Material[] FlameMats()
        {
            if (flameMats != null && flameMats[0] != null) return flameMats;
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh == null) return null;
            // (white-hot, like thermite: mostly white and pale yellow, a little orange)
            Color[] cs = { new Color(1f, 1f, 0.92f), new Color(1f, 0.93f, 0.62f), new Color(1f, 0.62f, 0.2f) };
            flameMats = new Material[cs.Length];
            for (int i = 0; i < cs.Length; i++) flameMats[i] = new Material(sh) { name = "Slime Cube Flame", color = cs[i] };
            return flameMats;
        }

        // the flames streaming off it (little bright blocks rising and dwindling), and how charred it looks
        void ShowFlames(float dt)
        {
            float now = Time.time;
            var mats = FlameMats();
            if (burning && mats != null)
            {
                float k = Mathf.Clamp01((now - burnStart) / Mathf.Max(0.1f, burnFor));
                int want = Mathf.RoundToInt(Mathf.Lerp(16f, 6f, k));
                int alive = 0;
                foreach (var f in flames) if (f.t != null && f.t.gameObject.activeSelf) alive++;
                Vector3 sz = body.localScale;
                for (int n = alive; n < want; n++)
                {
                    // (somewhere on its top, or high on a side)
                    Vector3 at = transform.position + new Vector3(Random.Range(-0.5f, 0.5f) * sz.x, sz.y * Random.Range(0.6f, 1f), Random.Range(-0.5f, 0.5f) * sz.z);
                    float size = Random.Range(0.12f, 0.32f) * Mathf.Lerp(1f, 0.6f, k);
                    int idx = flames.FindIndex(f => f.t != null && !f.t.gameObject.activeSelf);
                    Transform t;
                    if (idx < 0) { t = Box(transform, "Flame", Vector3.zero, Vector3.one, 0); t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; flames.Add((t, 0f, 0f, Vector3.zero, 0f)); idx = flames.Count - 1; }
                    t = flames[idx].t;
                    t.GetComponent<MeshRenderer>().sharedMaterial = mats[Random.Range(0, mats.Length)];
                    t.gameObject.SetActive(true);
                    flames[idx] = (t, now, Random.Range(0.35f, 0.7f), at, size);
                }
            }
            for (int i = 0; i < flames.Count; i++)
            {
                var f = flames[i];
                if (f.t == null || !f.t.gameObject.activeSelf) continue;
                float age = (now - f.born) / Mathf.Max(0.01f, f.life);
                if (age >= 1f) { f.t.gameObject.SetActive(false); continue; }
                f.t.position = f.at + new Vector3(Mathf.Sin(now * 9f + i) * 0.05f, age * 1.1f, Mathf.Cos(now * 7f + i) * 0.05f);
                f.t.localScale = Vector3.one * f.size * (1f - age * 0.8f);
            }
        }

        // how it looks where it is: as much sky as it sees (it darkens under cover, as the blocks do),
        // and how charred it is
        float skyAt = 1f, nextSkyAt;
        static Color jellyBase = new Color(1f, 1f, 1f, 0.58f);
        MeshRenderer jellyR;
        void ApplyLook(BlockWorld world)
        {
            if (Time.time >= nextSkyAt)
            {
                nextSkyAt = Time.time + 0.25f;
                Vector3 c = transform.position + Vector3.up * Size * 0.5f;
                skyAt = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            }
            if (tint == null) tint = new MaterialPropertyBlock();
            var col = Color.Lerp(jellyBase, new Color(0.22f, 0.16f, 0.1f, 0.75f), charred);   // (charring: darker, browner)
            tint.SetColor("_BaseColor", col);
            tint.SetFloat("_Sky", skyAt);
            if (jellyR == null) jellyR = body.GetComponentInChildren<MeshRenderer>();
            if (jellyR != null) jellyR.SetPropertyBlock(tint);
            if (blobGo != null) { var br = blobGo.GetComponent<MeshRenderer>(); if (br != null) br.SetPropertyBlock(tint); }
            if (tongue != null) { var tr = tongue.GetComponent<MeshRenderer>(); if (tr != null) tr.SetPropertyBlock(tint); }
            if (ahead != null) { var ar = ahead.GetComponent<MeshRenderer>(); if (ar != null) ar.SetPropertyBlock(tint); }
        }

        // ------------------------------------------------------------ one skin while it's going through

        // While it's going through a hole or a tunnel it's several boxes - the part behind, the thin
        // length (one box for each straight run of a tunnel) and the part already out. The jelly is
        // see-through, so drawn as boxes, every face where two of them meet would show inside it as a
        // flat plane. Instead they're drawn as one skin: only the outside of them all, with the faces
        // where they meet left out.
        GameObject blobGo; Mesh blobMesh; MeshRenderer bodyR, tongueR, tongue2R, aheadR;
        readonly List<Vector3> blMin = new List<Vector3>(), blMax = new List<Vector3>();
        readonly List<Vector3> blVerts = new List<Vector3>(), blNorms = new List<Vector3>();
        readonly List<Vector2> blUVs = new List<Vector2>();
        readonly List<Vector4> blTans = new List<Vector4>();
        readonly List<int> blTris = new List<int>();
        readonly List<Vector4> blRects = new List<Vector4>(), blNext = new List<Vector4>();

        void BlobAdd(Vector3 centre, Vector3 size)
        {
            if (size.x <= 0.001f || size.y <= 0.001f || size.z <= 0.001f) return;
            blMin.Add(centre - size * 0.5f); blMax.Add(centre + size * 0.5f);
        }

        // (the body, the thin part in a hole and the part out the far side, whichever are showing)
        void BlobAddParts()
        {
            if (body.gameObject.activeSelf) BlobAdd(transform.position + body.localPosition, body.localScale);
            if (tongue.gameObject.activeSelf) BlobAdd(tongue.position, tongue.localScale);
            if (tongue2.gameObject.activeSelf) BlobAdd(tongue2.position, tongue2.localScale);
            if (ahead.gameObject.activeSelf) BlobAdd(ahead.position, ahead.localScale);
        }

        // draws everything added this frame as one skin (and hides the boxes it's made of)
        void BlobShow()
        {
            BlobAddParts();
            if (blobGo == null)
            {
                blobGo = new GameObject("Slime Cube (going through)");
                blobMesh = new Mesh { name = "Slime Cube skin" };
                blobMesh.MarkDynamic();
                blobGo.AddComponent<MeshFilter>().sharedMesh = blobMesh;
                var r = blobGo.AddComponent<MeshRenderer>();
                r.sharedMaterial = Materials()[0];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bodyR = body.GetComponentInChildren<MeshRenderer>(true);
                tongueR = tongue.GetComponent<MeshRenderer>();
                tongue2R = tongue2.GetComponent<MeshRenderer>();
                aheadR = ahead.GetComponent<MeshRenderer>();
            }
            blVerts.Clear(); blNorms.Clear(); blTris.Clear(); blUVs.Clear(); blTans.Clear();
            const float near = 0.05f;   // (faces this close together count as meeting)
            for (int i = 0; i < blMin.Count; i++)
                for (int ax = 0; ax < 3; ax++)
                    for (int side = -1; side <= 1; side += 2)
                    {
                        int ua = (ax + 1) % 3, wa = (ax + 2) % 3;
                        float plane = side < 0 ? blMin[i][ax] : blMax[i][ax];
                        blRects.Clear();
                        blRects.Add(new Vector4(blMin[i][ua], blMax[i][ua], blMin[i][wa], blMax[i][wa]));
                        for (int j = 0; j < blMin.Count && blRects.Count > 0; j++)
                        {
                            if (j == i) continue;
                            float other = side < 0 ? blMax[j][ax] : blMin[j][ax];   // (its face looking back at this one)
                            if (Mathf.Abs(other - plane) > near) continue;
                            Cut(new Vector4(blMin[j][ua], blMax[j][ua], blMin[j][wa], blMax[j][wa]));
                        }
                        foreach (var rc in blRects) Quad(ax, ua, wa, side, plane, rc);
                    }
            blMin.Clear(); blMax.Clear();
            blobMesh.Clear();
            blobMesh.SetVertices(blVerts);
            blobMesh.SetNormals(blNorms);
            blobMesh.SetUVs(0, blUVs);
            blobMesh.SetTangents(blTans);
            blobMesh.SetTriangles(blTris, 0);
            blobMesh.RecalculateBounds();
            blobGo.SetActive(true);
            if (bodyR != null) bodyR.enabled = false;
            if (tongueR != null) tongueR.enabled = false;
            if (tongue2R != null) tongue2R.enabled = false;
            if (aheadR != null) aheadR.enabled = false;
        }

        // back to its own boxes
        void BlobOff()
        {
            blMin.Clear(); blMax.Clear();
            if (blobGo != null) blobGo.SetActive(false);
            if (bodyR != null) bodyR.enabled = true;
            if (tongueR != null) tongueR.enabled = true;
            if (tongue2R != null) tongue2R.enabled = true;
            if (aheadR != null) aheadR.enabled = true;
        }

        // takes rectangle b (u0, u1, w0, w1) out of each of the rectangles left of a face
        void Cut(Vector4 b)
        {
            blNext.Clear();
            foreach (var a in blRects)
            {
                if (b.x >= a.y || b.y <= a.x || b.z >= a.w || b.w <= a.z) { blNext.Add(a); continue; }
                if (b.x > a.x) blNext.Add(new Vector4(a.x, b.x, a.z, a.w));
                if (b.y < a.y) blNext.Add(new Vector4(b.y, a.y, a.z, a.w));
                float u0 = Mathf.Max(a.x, b.x), u1 = Mathf.Min(a.y, b.y);
                if (b.z > a.z) blNext.Add(new Vector4(u0, u1, a.z, b.z));
                if (b.w < a.w) blNext.Add(new Vector4(u0, u1, b.w, a.w));
            }
            blRects.Clear();
            foreach (var r in blNext) if (r.y - r.x > 0.0005f && r.w - r.z > 0.0005f) blRects.Add(r);
        }

        void Quad(int ax, int ua, int wa, int side, float plane, Vector4 r)
        {
            Vector3 P(float u, float w) { var v = Vector3.zero; v[ax] = plane; v[ua] = u; v[wa] = w; return v; }
            int n = blVerts.Count;
            blVerts.Add(P(r.x, r.z)); blVerts.Add(P(r.y, r.z)); blVerts.Add(P(r.y, r.w)); blVerts.Add(P(r.x, r.w));
            var normal = Vector3.zero; normal[ax] = side;
            for (int k = 0; k < 4; k++) blNorms.Add(normal);
            // (its skin laid on flat, a copy every two blocks - as it is on its faces when it's whole -
            // with the tangent along the skin's across, for its bumps)
            blUVs.Add(new Vector2(r.x, r.z) * (1f / Size)); blUVs.Add(new Vector2(r.y, r.z) * (1f / Size));
            blUVs.Add(new Vector2(r.y, r.w) * (1f / Size)); blUVs.Add(new Vector2(r.x, r.w) * (1f / Size));
            var tangent = Vector3.zero; tangent[ua] = 1f;
            for (int k = 0; k < 4; k++) blTans.Add(new Vector4(tangent.x, tangent.y, tangent.z, side));
            // (wound so the face looks out, the way its normal goes)
            if (side > 0) { blTris.Add(n); blTris.Add(n + 1); blTris.Add(n + 2); blTris.Add(n); blTris.Add(n + 2); blTris.Add(n + 3); }
            else { blTris.Add(n); blTris.Add(n + 2); blTris.Add(n + 1); blTris.Add(n); blTris.Add(n + 3); blTris.Add(n + 2); }
        }

        // the jelly sways as it slides (and settles still), and what's in it drifts slowly round
        void Wobble(float dt, bool moving)
        {
            wobble += dt * (moving ? 2.6f : 1.2f);
            float s = Mathf.Sin(wobble) * (moving ? 0.02f : 0.01f);   // (a slight, slow sway - barely there)
            var sc = new Vector3(Size * (1f + s * 0.5f), Size * (1f - s), Size * (1f + s * 0.5f));
            // (just after a bump: squashed flat the way it hit, bulging the other ways, and wobbling back)
            float since = Time.time - joltAt;
            if (since < 0.9f)
            {
                float j = Mathf.Exp(-since * 4.5f) * Mathf.Cos(since * 16f) * 0.16f;
                Vector3 other = Vector3.one - joltAxis;
                sc = Vector3.Scale(sc, Vector3.one - joltAxis * j + other * j * 0.5f);
            }
            if (hunting && Time.time < stillUntil)   // (listening: a fine shiver all over)
            {
                float q = Mathf.Sin(Time.time * 47f) * 0.01f;
                sc = new Vector3(sc.x * (1f + q), sc.y * (1f - q * 0.5f), sc.z * (1f - q));
            }
            if (burning)
            {
                // (burning: writhing - it keeps its size till it's burnt out, then sinks down flat: see Collapse)
                float w = Mathf.Sin(Time.time * 23f) * 0.04f;
                sc = new Vector3(sc.x * (1f + w), sc.y * (1f - w), sc.z * (1f - w * 0.5f));
            }
            // (it squashes and shrinks, but never swells past its own size - so it never pokes into the
            // blocks round it: in a tunnel two across, under a ceiling, against a wall)
            sc = Vector3.Min(sc, Vector3.one * Size);
            body.localScale = sc;
            body.localPosition = new Vector3(0f, sc.y * 0.5f, 0f);
            body.localRotation = Quaternion.identity;   // (it squashes and swells, but never turns or tips)
        }

        // you, inside: held, drawn to the middle, slowly eaten; out, let go
        void Engulf(float dt)
        {
            if (player == null) return;
            if (PlayerController.Ghost) { if (Engulfing == this) Release(); return; }   // (creative's ghost: it passes through you)
            Vector3 p = transform.position, you = player.transform.position;
            float half = Size * 0.5f;
            bool inside = !PlayerStats.Dead && Mathf.Abs(you.x - p.x) < half && Mathf.Abs(you.z - p.z) < half && you.y > p.y - 0.5f && you.y < p.y + Size - 0.3f;
            if (!inside) { if (Engulfing == this) Release(); return; }
            if (Engulfing != this)
            {
                if (Engulfing != null) return;   // (already in another)
                Engulfing = this; engulfedAt = Time.time; digestTimer = digestEvery;
            }
            player.slowFactor = insideSlow;   // (walking in it is slow going - it doesn't pull you, it's just thick)
            digestTimer -= dt;
            if (digestTimer <= 0f)
            {
                digestTimer = digestEvery;
                var stats = PlayerStats.Instance;
                if (stats != null) stats.Hurt(burning ? digestDamage * 2f : digestDamage);   // (burning, it burns you too)
            }
        }

        void Release()
        {
            bool had = Engulfing == this;
            if (had) Engulfing = null;
            if (player != null) player.slowFactor = 1f;
            // (you've got out of it: it felt where you went, and comes straight after - no stopping to listen)
            if (had && player != null && !PlayerStats.Dead && enabled && !squeezing && !crawling)
            {
                Vector3 you = player.transform.position;
                heardAt = you; heardStrength = 1f; hunting = true; resting = false;
                huntUntil = Time.time + 6f; stillUntil = 0f; detourUntil = 0f;
            }
        }

        // inside it: everything seen through milky jelly, darker at the edges, things drifting past
        void OnGUI()
        {
            if (Engulfing != this) return;
            GUI.depth = -5;
            float k = Mathf.Clamp01((Time.time - engulfedAt) / 0.6f);
            float u = Mathf.Clamp(Screen.height / 1080f, 0.6f, 2f);
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            GUI.color = new Color(0.34f, 0.47f, 0.27f, 0.45f * k);   // (seen through dark, muted green jelly)
            GUI.DrawTexture(all, Texture2D.whiteTexture);
            for (int i = 0; i < 5; i++)
            {
                float t = (i + 1) * Mathf.Round(30f * u);
                GUI.color = new Color(0.28f, 0.42f, 0.22f, 0.06f * k);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, Screen.height - t, Screen.width, t), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(0f, 0f, t, Screen.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(Screen.width - t, 0f, t, Screen.height), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }
    }
}
