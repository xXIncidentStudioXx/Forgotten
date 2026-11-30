using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Forgotten.Player
{
    /// <summary>
    /// The game's first sounds (2026-10-30, user: "lets put the sounds in"). Sound rule 1: every sound is
    /// made by something - your feet on what they stand on, a flame burning. Nothing plays from nowhere.
    ///
    /// The clips are in Resources/Sounds (CC0 recordings from NOX Sound's Essentials Series, trimmed and
    /// levelled - see claude/sound.md): Footsteps/step_&lt;surface&gt;_NN and Fire/fire_*_loop, fire_flare_N.
    /// Editor/SoundImport sets their import settings.
    ///
    /// Everything here is added at run time (GameSoundsBoot), so no shared script or scene was changed.
    /// </summary>
    static class SoundBank
    {
        static Dictionary<string, AudioClip[]> steps;
        static Dictionary<string, AudioClip> fire;
        static AudioClip[] flares;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { steps = null; fire = null; flares = null; }

        static void Load()
        {
            if (steps != null) return;
            var bySurface = new Dictionary<string, List<AudioClip>>();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds/Footsteps"))
            {
                // step_<surface>_<n>
                var parts = c.name.Split('_');
                if (parts.Length < 3 || parts[0] != "step") continue;
                if (!bySurface.TryGetValue(parts[1], out var list)) bySurface[parts[1]] = list = new List<AudioClip>();
                list.Add(c);
            }
            steps = new Dictionary<string, AudioClip[]>();
            foreach (var kv in bySurface) steps[kv.Key] = kv.Value.ToArray();
            fire = new Dictionary<string, AudioClip>();
            var fl = new List<AudioClip>();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds/Fire"))
            {
                if (c.name.StartsWith("fire_flare")) fl.Add(c);
                else fire[c.name] = c;
            }
            flares = fl.ToArray();
            if (steps.Count == 0) Debug.LogWarning("[Forgotten] No footstep sounds found in Resources/Sounds/Footsteps.");
        }

        /// <summary>The takes for a surface ("grass", "stone", ...), or null if there are none.</summary>
        public static AudioClip[] Steps(string surface)
        {
            Load();
            return surface != null && steps.TryGetValue(surface, out var a) && a.Length > 0 ? a : null;
        }

        /// <summary>A fire loop by name ("fire_torch_loop", "fire_campfire_loop", "fire_large_loop"), or null.</summary>
        public static AudioClip Fire(string name)
        {
            Load();
            return fire.TryGetValue(name, out var c) ? c : null;
        }

        public static AudioClip[] Flares { get { Load(); return flares; } }

        /// <summary>A random take, never the one played last time (last is updated).</summary>
        public static AudioClip Pick(AudioClip[] takes, ref int last)
        {
            if (takes == null || takes.Length == 0) return null;
            int i = Random.Range(0, takes.Length);
            if (takes.Length > 1 && i == last) i = (i + 1 + Random.Range(0, takes.Length - 1)) % takes.Length;
            last = i;
            return takes[i];
        }
    }

    /// <summary>Puts Footsteps on the player and one FireSounds in the world whenever a scene loads, and makes sure something is listening.</summary>
    static class GameSoundsBoot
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
                if (pc.GetComponent<Footsteps>() == null) pc.gameObject.AddComponent<Footsteps>();
            if (Object.FindAnyObjectByType<FireSounds>() == null) new GameObject("Fire Sounds").AddComponent<FireSounds>();
            if (Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null) Camera.main.gameObject.AddComponent<AudioListener>();
            if (Object.FindAnyObjectByType<CaveEcho>() == null) new GameObject("Cave Echo").AddComponent<CaveEcho>();
            if (Object.FindAnyObjectByType<WeatherSounds>() == null) new GameObject("Weather Sounds").AddComponent<WeatherSounds>();
            if (Object.FindAnyObjectByType<MenuSounds>() == null) new GameObject("Menu Sounds").AddComponent<MenuSounds>();
        }
    }

    /// <summary>
    /// Your footsteps: a step each stride (the same strides PlayerNoise uses for what creatures hear),
    /// softer crouching and softer still prone, a push off the ground when you jump and a heavier step when you
    /// land. The sound is the ground under your feet: grass, dirt, stone, gravel, sand, wood, leaves, wading in
    /// water - or snow, when snow lies on open ground (Snow.Cover, the same patches the block shader draws).
    /// Each step is a random take (never the same twice running), its pitch and loudness nudged a little.
    /// </summary>
    public class Footsteps : MonoBehaviour
    {
        [Tooltip("How loud steps are: standing, crouching, prone.")]
        public Vector3 stanceVolume = new Vector3(0.35f, 0.16f, 0.1f);   // (0.75 / 0.35 / 0.22 until 2026-10-30 23:54, user: "foot steps are loud")
        [Tooltip("How far you go between footsteps (blocks): standing, crouching, prone. Keep in step with PlayerNoise.stride.")]
        public Vector3 stride = new Vector3(0.8f, 0.6f, 0.5f);
        [Tooltip("How far you swim between strokes (blocks), and how loud a stroke is.")]
        public Vector2 swim = new Vector2(1.2f, 0.25f);   // (stroke 0.5 loud until 23:54)
        [Tooltip("Snow lying this deep (0..1) or more is what you hear underfoot on open ground.")]
        [Range(0f, 1f)] public float snowFrom = 0.35f;

        PlayerController player;
        PlayerModel model;          // (its walk says when a foot comes down - the steps follow it)
        int lastFootfalls;
        float footfallsQuietUntil;  // (just landed: the landing is the step)
        // (a few sources taken in turn: each step gets its own pitch without bending the tail of the one before)
        readonly AudioSource[] sources = new AudioSource[3];
        int nextSource;
        Vector3 lastPos;
        float walked, fallTop;
        bool wasGrounded = true, wasOnGround;
        int lastTake = -1;
        string lastSurface = "dirt";

        void Awake()
        {
            player = GetComponent<PlayerController>();
            var go = new GameObject("Footsteps");
            go.transform.SetParent(transform, false);
            for (int i = 0; i < sources.Length; i++)
            {
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                s.spatialBlend = 0f;   // (your own feet: right under you, not off to one side)
                s.dopplerLevel = 0f;
                sources[i] = s;
            }
            lastPos = transform.position; fallTop = lastPos.y;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            Vector3 p = transform.position;
            if (model == null) model = GetComponent<PlayerModel>();
            int falls = model != null ? model.Footfalls : 0;
            bool footDown = falls != lastFootfalls;
            lastFootfalls = falls;
            if (player == null || world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering || PlayerStats.Dead
                || PlayerController.Ghost || player.Flying)
            {
                lastPos = p; fallTop = p.y; wasGrounded = true; wasOnGround = false; walked = 0f;
                return;
            }
            Vector3 moved = p - lastPos; moved.y = 0f;
            float d = moved.magnitude;
            if (d > 5f) d = 0f;   // (a jump across the world isn't walking)
            lastPos = p;

            int stance = player.CurrentStance == PlayerController.Stance.Prone ? 2 : player.CurrentStance == PlayerController.Stance.Crouching ? 1 : 0;
            bool grounded = player.Grounded, swimming = player.Swimming;
            // (shallow water counts as Swimming in PlayerController - with your feet on the bottom it's wading: steps, below)
            if (swimming && !grounded)
            {
                walked += d;
                if (walked >= swim.x) { walked = 0f; Play("water", swim.y, 1f); }
                fallTop = p.y;
            }
            else if (grounded)
            {
                walked += d;
                if (!wasGrounded)
                {
                    float fell = fallTop - p.y;
                    if (fell > 0.6f) { Play(SurfaceUnder(world, p), Mathf.Min(1f, stanceVolume[stance] * (1.15f + 0.08f * fell)), 0.9f); walked = 0f; footfallsQuietUntil = Time.time + 0.2f; }
                }
                // walking or crouching: a step as each foot of the body comes down (PlayerModel's walk). Prone, wading, or with no
                // body to follow: one every stride.
                bool followFeet = model != null && model.isActiveAndEnabled && stance < 2 && !swimming;
                if (followFeet)
                {
                    if (footDown && Time.time >= footfallsQuietUntil) Play(SurfaceUnder(world, p), stanceVolume[stance], 1f);
                    walked = 0f;
                }
                else if (walked >= stride[stance]) { walked -= stride[stance]; Play(SurfaceUnder(world, p), stanceVolume[stance], 1f); }
                fallTop = p.y;
            }
            else
            {
                if (wasOnGround && stance == 0 && p.y > fallTop) Play(lastSurface, stanceVolume[0] * 0.6f, 1.03f);   // (pushing off the ground: a jump)
                fallTop = Mathf.Max(fallTop, p.y);
            }
            wasGrounded = grounded || swimming;
            wasOnGround = grounded;
        }

        void Play(string surface, float volume, float pitch)
        {
            if (surface == null) return;
            var takes = SoundBank.Steps(surface) ?? SoundBank.Steps("dirt");
            var clip = SoundBank.Pick(takes, ref lastTake);
            if (clip == null) return;
            var source = sources[nextSource];
            nextSource = (nextSource + 1) % sources.Length;
            source.Stop();
            source.pitch = pitch * Random.Range(0.93f, 1.07f);
            source.PlayOneShot(clip, volume * Random.Range(0.85f, 1f));
        }

        /// <summary>What your feet are on at p (the centre of your feet): what's round your ankles first (water, a slab, a
        /// stair's step), then the block under you. Null for nothing to stand on (lava, or the air at an edge - then the
        /// last surface).</summary>
        string SurfaceUnder(BlockWorld world, Vector3 p)
        {
            var feet = Vector3Int.FloorToInt(p + Vector3.up * 0.05f);
            var under = Vector3Int.FloorToInt(p - Vector3.up * 0.05f);
            string s = null;
            var ft = world.GetBlockType(feet);
            if (ft != null)
            {
                if (ft.liquid) { if (ft.liquidGroup != "water") return null; s = "water"; }   // (in lava: no footsteps)
                else if (ft.isSolid) s = SurfaceOf(ft);   // (a half block, stair or slab you're standing in)
            }
            if (s == null)
            {
                var ut = world.GetBlockType(under);
                if (ut != null && ut.liquid) { if (ut.liquidGroup != "water") return null; s = "water"; }
                else if (ut != null) s = SurfaceOf(ut);
            }
            if (s == null) return lastSurface;
            // snow lying on open ground (the shader whitens tops under the open sky, not under trees or roofs)
            if (s != "water" && s != "leaves" && Snow.Cover(world) >= snowFrom && Chunk.SkyAtWorld(world, feet.x, feet.y, feet.z) >= 217)
                s = "snow";
            lastSurface = s;
            return s;
        }

        /// <summary>The footstep sound for a block, by its id.</summary>
        public static string SurfaceOf(BlockType t)
        {
            if (t == null) return null;
            if (t.liquid) return t.liquidGroup == "water" ? "water" : null;
            string id = t.Upright.id ?? "";
            if (id.Contains("slime_corpse")) return "water";   // (it squelches)
            if (id.Contains("leaves")) return "leaves";
            if (id.Contains("log") || id.Contains("plank") || id.Contains("table") || id.Contains("ladder") || id == "rope_grass_bulb") return "wood";
            if (id.Contains("grass")) return "grass";
            if (id.Contains("gravel")) return "gravel";
            if (id.StartsWith("sandstone")) return "stone";   // (sandstone sounds as stone, not loose sand - 2026-11-27; and its rocks - 2026-11-29)
            if (id.Contains("sand")) return "sand";
            if (id.Contains("dirt") || id.Contains("clay")) return "dirt";
            if (id.Contains("stone") || id.Contains("rock") || id.Contains("slab")) return "stone";
            if (!t.isSolid) return null;   // (something you don't stand on: look further down)
            return "stone";
        }
    }

    /// <summary>
    /// Fires burning: every lit flame - a torch on a wall, the torch in your hand, a campfire - crackles where
    /// it is, quieter with distance (it's the flame's light, TorchFlicker, that marks one: found a few times a
    /// second). Only the nearest few within earshot have a voice. A fire catching (a campfire lit, or rebuilt
    /// when it's fed) flares up once.
    /// </summary>
    public class FireSounds : MonoBehaviour
    {
        [Tooltip("How far a torch and a campfire can be heard (blocks).")]
        public Vector2 hearing = new Vector2(6f, 26f);   // (torch 14 until 2026-10-31 00:53, user: "torches should have a shorter range to be heard from")
        [Tooltip("How loud a torch and a campfire are, close to.")]
        public Vector2 loudness = new Vector2(0.2f, 0.6f);   // (torch 0.55 until 30 Oct 02:21, user: "the torch is to loud"; campfire 0.9)
        [Tooltip("The torch in your hand, as a share of a torch's loudness (it's always right by your ear).")]
        [Range(0f, 1f)] public float heldShare = 0.5f;
        [Tooltip("At most this many fires are heard at once (the nearest).")]
        [Min(1)] public int voices = 10;
        [Tooltip("Seconds a fire's sound takes to fade in or out.")]
        public float fade = 0.6f;

        class Voice
        {
            public GameObject go;    // (its own object, following the flame: so it can fade out after the flame is gone)
            public AudioSource source;
            public bool campfire;
            public bool held;        // (the torch in your hand)
            public float level;      // 0..1 of its loudness, fading toward want
            public bool want;
        }

        readonly Dictionary<TorchFlicker, Voice> voicesOf = new Dictionary<TorchFlicker, Voice>();
        readonly HashSet<TorchFlicker> seen = new HashSet<TorchFlicker>();
        readonly List<TorchFlicker> sorted = new List<TorchFlicker>();
        readonly List<TorchFlicker> gone = new List<TorchFlicker>();
        float nextScan, startedAt;
        bool firstScan = true;
        int lastFlare = -1;

        void Start() => startedAt = Time.time;

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 ear = MenuSounds.Ear(cam.transform.position);   // (on the title screen: in the menu's tunnel, by its torches)

            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 0.25f;
                Scan(ear);
            }

            gone.Clear();
            foreach (var kv in voicesOf)
            {
                var v = kv.Value;
                if (v.source == null) { if (v.go != null) Destroy(v.go); gone.Add(kv.Key); continue; }
                bool burning = kv.Key != null && kv.Key.isActiveAndEnabled;   // (put out, burnt down, or the torch in your hand put away: it fades)
                if (burning) v.go.transform.position = kv.Key.transform.position;
                float target = v.want && burning ? 1f : 0f;
                if (target > 0f && !v.source.isPlaying) { v.source.time = Random.Range(0f, v.source.clip.length * 0.95f); v.source.Play(); }
                v.level = Mathf.MoveTowards(v.level, target, Time.deltaTime / Mathf.Max(0.01f, fade));
                v.source.volume = v.level * (v.campfire ? loudness.y : loudness.x * (v.held ? heldShare : 1f));
                if (v.level <= 0f && target == 0f) { Destroy(v.go); gone.Add(kv.Key); }
            }
            foreach (var g in gone) voicesOf.Remove(g);
        }

        void Scan(Vector3 ear)
        {
            var all = TorchFlicker.Active;
            sorted.Clear();
            foreach (var f in all)
            {
                if (f == null) continue;
                bool campfire = f.InCampfire;
                float reach = campfire ? hearing.y : hearing.x;
                float d2 = (f.transform.position - ear).sqrMagnitude;
                // a campfire newly burning near you (lit, or fed): it flares up as it catches
                if (campfire && !seen.Contains(f) && !firstScan && Time.time - startedAt > 2f && d2 < reach * reach) Flare(f.transform.position);
                seen.Add(f);
                if (d2 <= reach * reach) sorted.Add(f);
            }
            seen.RemoveWhere(x => x == null || !x.isActiveAndEnabled);   // (one put out and lit again flares again)
            firstScan = false;
            sorted.Sort((a, b) => (a.transform.position - ear).sqrMagnitude.CompareTo((b.transform.position - ear).sqrMagnitude));

            foreach (var kv in voicesOf) kv.Value.want = false;
            for (int i = 0; i < sorted.Count && i < voices; i++)
            {
                var f = sorted[i];
                if (!voicesOf.TryGetValue(f, out var v))
                {
                    bool campfire = f.GetComponentInParent<Campfires>() != null;
                    var clip = SoundBank.Fire(campfire ? "fire_campfire_loop" : "fire_torch_loop");
                    if (clip == null) continue;
                    var go = new GameObject("Fire Voice");
                    go.transform.SetParent(transform, false);
                    go.transform.position = f.transform.position;
                    var s = go.AddComponent<AudioSource>();
                    s.clip = clip;
                    s.loop = true;
                    s.playOnAwake = false;
                    s.spatialBlend = 1f;
                    s.dopplerLevel = 0f;
                    s.rolloffMode = AudioRolloffMode.Linear;
                    s.minDistance = 1f;
                    s.maxDistance = campfire ? hearing.y : hearing.x;
                    s.volume = 0f;
                    s.time = Random.Range(0f, clip.length * 0.95f);   // (so two fires never crackle in step)
                    s.Play();
                    var heldLight = Torches.Instance != null ? Torches.Instance.HeldLight : null;
                    bool held = heldLight != null && heldLight.gameObject == f.gameObject;
                    voicesOf[f] = v = new Voice { go = go, source = s, campfire = campfire, held = held };
                }
                v.want = true;
            }
        }

        void Flare(Vector3 at)
        {
            var clip = SoundBank.Pick(SoundBank.Flares, ref lastFlare);
            if (clip != null) AudioSource.PlayClipAtPoint(clip, at, 0.8f);
        }
    }

    /// <summary>
    /// Blocks being struck and giving way (2026-10-30, user: "can we get some block hitting and breaking sounds"): each blow
    /// that lands on a block (the axe, knife, shovel, pickaxe - and a tool knocking at what it can't break) and each block
    /// broken plays a recorded sound of its material - stone, wood, dirt, grass, gravel, sand, leaves - at the block.
    /// Resources/Sounds/Blocks: hit_&lt;material&gt;_NN (a short strike), break_&lt;material&gt;_NN (a heavy impact with a crumble after it).
    /// </summary>
    public static class BlockSounds
    {
        static Dictionary<string, AudioClip[]> hits, breaks;
        static int lastHit = -1, lastBreak = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hits = null; breaks = null; lastHit = -1; lastBreak = -1; }

        static void Load()
        {
            if (hits != null) return;
            var h = new Dictionary<string, List<AudioClip>>();
            var b = new Dictionary<string, List<AudioClip>>();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds/Blocks"))
            {
                var parts = c.name.Split('_');   // hit_<material>_<n> / break_<material>_<n>
                if (parts.Length < 3) continue;
                var into = parts[0] == "hit" ? h : parts[0] == "break" ? b : null;
                if (into == null) continue;
                if (!into.TryGetValue(parts[1], out var list)) into[parts[1]] = list = new List<AudioClip>();
                list.Add(c);
            }
            hits = new Dictionary<string, AudioClip[]>();
            foreach (var kv in h) hits[kv.Key] = kv.Value.ToArray();
            breaks = new Dictionary<string, AudioClip[]>();
            foreach (var kv in b) breaks[kv.Key] = kv.Value.ToArray();
        }

        /// <summary>What a block sounds like struck: the footstep surface it has, with the rest sorted in by what they're like.</summary>
        public static string MaterialOf(BlockType t)
        {
            if (t == null) return null;
            string s = Footsteps.SurfaceOf(t);
            if (s == "water") return "dirt";            // (a slime's corpse: a soft, wet thud)
            if (s != null) return s;
            string id = t.Upright.id ?? "";
            if (id.Contains("stick")) return "wood";
            if (t.cross || t.climbable || t.seeThrough) return "leaves";   // (vines, plants: a rustle)
            return "stone";
        }

        /// <summary>Is there a break sound for block t?</summary>
        public static bool CanBreak(BlockType t)
        {
            Load();
            var m = MaterialOf(t);
            return m != null && breaks.ContainsKey(m);
        }

        /// <summary>A blow landing on block t at at. False if there's no sound for it (so the caller can play its own).</summary>
        public static bool Hit(Vector3 at, BlockType t, float volume = 1f)
        {
            Load();
            var m = MaterialOf(t);
            if (m == null || !hits.TryGetValue(m, out var takes)) return false;
            Play(at, SoundBank.Pick(takes, ref lastHit), 0.9f * volume, "Block Hit");
            return true;
        }

        /// <summary>Block t giving way at at.</summary>
        public static bool Break(Vector3 at, BlockType t)
        {
            Load();
            var m = MaterialOf(t);
            if (m == null || !breaks.TryGetValue(m, out var takes)) return false;
            Play(at, SoundBank.Pick(takes, ref lastBreak), 1f, "Block Break");
            return true;
        }

        static void Play(Vector3 at, AudioClip clip, float volume, string name)
        {
            if (clip == null) return;
            var go = new GameObject(name);
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume * Random.Range(0.88f, 1f);
            src.pitch = Random.Range(0.94f, 1.06f);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = 24f;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }
    }

    /// <summary>
    /// Echo in caves (2026-10-30, user: "Lets do echoing in caves"). Every sound you hear rings off the rock round you: none in
    /// the open, a short tight ring in a tunnel or a hut, a long rolling echo in a great cavern or the Hollow.
    ///
    /// A few times a second, Rays sound rays go out from where you hear (the AudioListener) through the blocks, up to Reach
    /// blocks. The share that hit something solid says how shut in you are; how far they went before hitting says how big the
    /// space is. Those set an AudioReverbZone that follows the listener (Unity applies a zone by where the listener is, to
    /// every sound - your footsteps, fires, blocks breaking), eased so walking out of a cave mouth fades the echo away.
    /// Leaves and other see-through blocks don't reflect (a forest isn't a hall); water does.
    /// </summary>
    public class CaveEcho : MonoBehaviour
    {
        [Tooltip("How far a sound ray goes looking for a wall (blocks).")]
        public float reach = 40f;
        [Tooltip("Seconds between soundings of the space round you.")]
        public float every = 0.3f;
        [Tooltip("How fast the echo follows a change of space (per second).")]
        public float ease = 1.5f;
        [Tooltip("Shut in less than this (share of rays hitting) and there's no echo at all.")]
        [Range(0f, 1f)] public float from = 0.45f;

        AudioReverbZone zone;
        AudioListener listener;
        float nextSound, nextFind;
        float enclosed, size = 4f;          // eased: 0..1 shut in; mean distance to the walls (blocks)
        float wantEnclosed, wantSize = 4f;
        static Vector3[] rays;

        void Awake()
        {
            zone = gameObject.AddComponent<AudioReverbZone>();
            zone.minDistance = 1000f; zone.maxDistance = 1001f;   // (the listener is always well inside it: it follows the listener)
            zone.reverbPreset = AudioReverbPreset.User;
            Apply(0f, 4f);
            if (rays == null) rays = MakeRays();
        }

        // 26 directions: the faces, edges and corners of a cube, so up, down and the sides are all heard
        static Vector3[] MakeRays()
        {
            var list = new List<Vector3>();
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (x != 0 || y != 0 || z != 0) list.Add(new Vector3(x, y, z).normalized);
            return list.ToArray();
        }

        void Update()
        {
            if (listener == null || !listener.isActiveAndEnabled)
            {
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + 1f;
                listener = FindAnyObjectByType<AudioListener>();
                if (listener == null) return;
            }
            Vector3 ear = listener.transform.position;
            transform.position = ear;

            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading) { wantEnclosed = 0f; }
            else if (Time.unscaledTime >= nextSound)
            {
                nextSound = Time.unscaledTime + every;
                Sound(world, ear);
            }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * ease);
            enclosed = Mathf.Lerp(enclosed, wantEnclosed, k);
            size = Mathf.Lerp(size, wantSize, k);
            Apply(enclosed, size);
        }

        void Sound(BlockWorld world, Vector3 ear)
        {
            int hit = 0; float dist = 0f;
            foreach (var d in rays)
            {
                float h = Cast(world, ear, d, reach);
                if (h < reach) { hit++; dist += h; }
            }
            wantEnclosed = hit / (float)rays.Length;
            wantSize = hit > 0 ? dist / hit : reach;
        }

        // through the grid from o along d (a unit vector), cell by cell: how far to the first block that reflects sound, or max
        static float Cast(BlockWorld world, Vector3 o, Vector3 d, float max)
        {
            var cell = Vector3Int.FloorToInt(o);
            int sx = d.x > 0 ? 1 : d.x < 0 ? -1 : 0, sy = d.y > 0 ? 1 : d.y < 0 ? -1 : 0, sz = d.z > 0 ? 1 : d.z < 0 ? -1 : 0;
            float tdx = sx != 0 ? Mathf.Abs(1f / d.x) : float.PositiveInfinity;
            float tdy = sy != 0 ? Mathf.Abs(1f / d.y) : float.PositiveInfinity;
            float tdz = sz != 0 ? Mathf.Abs(1f / d.z) : float.PositiveInfinity;
            float tx = sx > 0 ? (cell.x + 1 - o.x) * tdx : sx < 0 ? (o.x - cell.x) * tdx : float.PositiveInfinity;
            float ty = sy > 0 ? (cell.y + 1 - o.y) * tdy : sy < 0 ? (o.y - cell.y) * tdy : float.PositiveInfinity;
            float tz = sz > 0 ? (cell.z + 1 - o.z) * tdz : sz < 0 ? (o.z - cell.z) * tdz : float.PositiveInfinity;
            float t = 0f;
            for (int i = 0; i < 200 && t < max; i++)
            {
                if (tx < ty && tx < tz) { cell.x += sx; t = tx; tx += tdx; }
                else if (ty < tz) { cell.y += sy; t = ty; ty += tdy; }
                else { cell.z += sz; t = tz; tz += tdz; }
                if (t >= max) break;
                var b = world.GetBlockType(cell);
                if (b != null && ((b.isSolid && !b.seeThrough) || b.liquid)) return t;
            }
            return max;
        }

        // shut in (0..1) and the walls' mean distance (blocks) -> the reverb. Units are the zone's: millibels and seconds.
        void Apply(float shut, float walls)
        {
            float w = Mathf.Clamp01((shut - from) / (1f - from));   // (only properly shut in counts: a cliff at your back isn't a cave)
            w = w * w * (3f - 2f * w);
            float big = Mathf.InverseLerp(3f, 30f, walls);
            zone.room = Mathf.RoundToInt(Mathf.Lerp(-10000f, -350f, w));
            zone.roomHF = Mathf.RoundToInt(Mathf.Lerp(-1500f, -500f, w));                       // (rock swallows a little of the top)
            zone.decayTime = Mathf.Lerp(0.6f, 5.5f, big);                                     // (a tunnel rings short; a cavern goes on)
            zone.decayHFRatio = Mathf.Lerp(0.8f, 0.55f, big);
            zone.reflections = Mathf.RoundToInt(Mathf.Lerp(-2500f, -300f, w));
            zone.reflectionsDelay = Mathf.Clamp(walls * 2f / 343f, 0.004f, 0.3f);               // (there and back off the walls, at sound's speed - a block is a metre)
            zone.reverb = Mathf.RoundToInt(Mathf.Lerp(-3000f, Mathf.Lerp(-200f, 400f, big), w));
            zone.reverbDelay = Mathf.Clamp(walls / 343f * 1.5f, 0.008f, 0.1f);
            zone.diffusion = Mathf.Lerp(100f, 55f, big);                                       // (a great cavern: the echo comes back as itself, less smeared)
            zone.density = 100f;
        }
    }

    /// <summary>
    /// The weather heard (2026-10-31, user: "look for weathe sounds" / "yes"): rain falling, wind, thunder - from
    /// "Weather Elements" by Helton Yan (CC BY 4.0: he must be credited - see Resources/Sounds/CREDITS.txt).
    ///
    /// Sound rule 1: the rain is heard where it falls. Out under the open sky you hear it round you; under a roof or in a cave
    /// mouth, with rain coming down a few blocks off, you hear it drumming on what's over you (the "inside" recordings); deep
    /// underground, nothing. That's worked out as the rain particles are (BlockWorld.ColumnTop: the highest block in a column -
    /// rain comes down to just above it), from the listener, a few times a second.
    ///   - Rain: Weather.RainAt, less what falls as snow (Snow.FallingAs) - light rain, crossing into heavy for a downpour.
    ///   - Wind: real wind in leaves, only when it rains or snows (more for snow), squalls in a downpour or a blizzard; none on
    ///     dry days or in fog (fog lies still). Heard outside, faintly when sheltered, not underground.
    ///   - Thunder: in a downpour (not snow), every thunderEvery seconds or so - mostly far rolling rumbles, now and then a
    ///     close clap - quieter under cover, none underground.
    /// All of it 2D stereo beds (it's all round you), faded in and out.
    /// </summary>
    public class WeatherSounds : MonoBehaviour
    {
        [Tooltip("Loudness of rain out in it, under cover, wind, and thunder.")]
        public Vector4 loudness = new Vector4(0.28f, 0.33f, 0.35f, 0.5f);   // (1 / 0.9 / 0.8 / 0.9 until 2026-10-31 03:32: the mix check found rain 10-16 dB over the footsteps, heavy wind and thunder far over everything)
        [Tooltip("Seconds the sound takes to settle as you go in or out, or the weather changes.")]
        public float settle = 1.2f;
        [Tooltip("Seconds between claps of thunder, least and most.")]
        public Vector2 thunderEvery = new Vector2(16f, 50f);
        [Tooltip("Rain this hard (0..1) or harder brings thunder: a Downpour.")]
        [Range(0f, 1f)] public float thunderFrom = 0.8f;
        [Tooltip("Share of thunder that's a close clap rather than a far rumble.")]
        [Range(0f, 1f)] public float closeShare = 0.25f;

        // beds: 0 light rain out, 1 heavy rain out, 2 light rain in, 3 heavy rain in, 4 light wind, 5 heavy wind
        static readonly string[] BedNames = { "weather_rain_light_out_loop", "weather_rain_heavy_out_loop", "weather_rain_light_in_loop",
                                              "weather_rain_heavy_in_loop", "weather_wind_light_loop", "weather_wind_heavy_loop" };
        readonly AudioSource[] beds = new AudioSource[6];
        readonly float[] want = new float[6];
        AudioSource thunderSrc;
        AudioClip[] close, far;
        int lastClose = -1, lastFar = -1;
        float outside, sheltered, wantOut, wantIn, nextLook, nextThunder = -1f;

        void Awake()
        {
            for (int i = 0; i < beds.Length; i++)
            {
                var clip = Resources.Load<AudioClip>("Sounds/Weather/" + BedNames[i]);
                var s = gameObject.AddComponent<AudioSource>();
                s.clip = clip; s.loop = true; s.playOnAwake = false;
                s.spatialBlend = 0f; s.dopplerLevel = 0f; s.volume = 0f;
                s.reverbZoneMix = 0f;   // (it's the sky's, not the cave's: the cave echo doesn't take it)
                beds[i] = s;
            }
            thunderSrc = gameObject.AddComponent<AudioSource>();
            thunderSrc.playOnAwake = false; thunderSrc.spatialBlend = 0f; thunderSrc.dopplerLevel = 0f;
            var c = new List<AudioClip>(); var f = new List<AudioClip>();
            foreach (var clip in Resources.LoadAll<AudioClip>("Sounds/Weather"))
            {
                if (clip.name.StartsWith("weather_thunder_close")) c.Add(clip);
                else if (clip.name.StartsWith("weather_thunder_far")) f.Add(clip);
            }
            close = c.ToArray(); far = f.ToArray();
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            var cam = Camera.main;
            bool quiet = world == null || cam == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering;   // (as the rain itself: none on the title screen or while loading)
            float rain = 0f, wet = 0f, flakes = 0f, fog = 0f;
            if (!quiet)
            {
                Vector3 ear = cam.transform.position;
                if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 0.25f; Look(world, ear); }
                rain = Weather.RainAt(world);
                float snow = Snow.FallingAs(world.dayCount + world.timeOfDay);
                wet = rain * (1f - snow); flakes = rain * snow;
                fog = Weather.FogAt(world);
            }
            else { wantOut = 0f; wantIn = 0f; }
            float k = Time.unscaledDeltaTime / Mathf.Max(0.05f, settle);
            outside = Mathf.MoveTowards(outside, wantOut, k);
            sheltered = Mathf.MoveTowards(sheltered, wantIn, k);

            // rain: light up to a Rain Day, heavy coming in toward a Downpour
            float heavy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.95f, wet));
            float light = Mathf.Clamp01(wet / 0.12f) * (1f - 0.7f * heavy);
            want[0] = light * outside * loudness.x;
            want[1] = heavy * outside * loudness.x;
            want[2] = light * sheltered * loudness.y;
            want[3] = heavy * sheltered * loudness.y;
            // wind: only in bad weather - rising with the rain or snow, squalls in a downpour or a blizzard; still in fog
            // (2026-10-31, user: "the wind sucks" - it was whistles, too loud, and blew on dry days too)
            float still = Mathf.Clamp01(fog * 1.5f);
            float gusts = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, rain));
            float breeze = Mathf.Clamp01((0.6f + 0.6f * flakes / Mathf.Max(0.01f, rain)) * rain * 1.5f * (1f - still)) * (1f - 0.5f * gusts);
            float windHeard = outside + 0.3f * sheltered;
            want[4] = breeze * windHeard * loudness.z;
            want[5] = gusts * windHeard * loudness.z;

            for (int i = 0; i < beds.Length; i++)
            {
                var s = beds[i];
                if (s.clip == null) continue;
                s.volume = Mathf.MoveTowards(s.volume, Mathf.Clamp01(want[i]), k);
                if (s.volume > 0.001f && !s.isPlaying) { s.time = Random.Range(0f, s.clip.length * 0.95f); s.Play(); }
                else if (s.volume <= 0.001f && s.isPlaying) s.Stop();
            }

            // thunder, in a downpour of rain
            if (!quiet && wet >= thunderFrom && (close.Length > 0 || far.Length > 0))
            {
                if (nextThunder < 0f) nextThunder = Time.time + Random.Range(thunderEvery.x * 0.3f, thunderEvery.x);
                else if (Time.time >= nextThunder)
                {
                    nextThunder = Time.time + Random.Range(thunderEvery.x, thunderEvery.y);
                    float heard = Mathf.Max(outside, 0.6f * sheltered);
                    if (heard > 0.03f)
                    {
                        bool near = close.Length > 0 && (far.Length == 0 || Random.value < closeShare);
                        var clip = near ? SoundBank.Pick(close, ref lastClose) : SoundBank.Pick(far, ref lastFar);
                        thunderSrc.pitch = Random.Range(0.92f, 1.05f);
                        thunderSrc.PlayOneShot(clip, loudness.w * heard * (near ? 1f : Random.Range(0.6f, 1f)));
                    }
                }
            }
            else nextThunder = -1f;
        }

        // out in it, or sheltered with rain falling near: from the column tops (where the rain comes down to)
        void Look(BlockWorld world, Vector3 ear)
        {
            int x = Mathf.FloorToInt(ear.x), z = Mathf.FloorToInt(ear.z);
            float y = ear.y;
            bool open = world.ColumnTop(x, z) + 1 <= y;
            int near = 0, n = 0;
            for (int r = 3; r <= 7; r += 4)
                for (int a = 0; a < 8; a++)
                {
                    float ang = a * Mathf.PI / 4f + (r == 7 ? Mathf.PI / 8f : 0f);
                    int sx = x + Mathf.RoundToInt(Mathf.Cos(ang) * r), sz = z + Mathf.RoundToInt(Mathf.Sin(ang) * r);
                    n++;
                    if (world.ColumnTop(sx, sz) + 1 <= y + 3f) near++;   // (rain comes down to about where you are, there)
                }
            float share = n > 0 ? near / (float)n : 0f;
            wantOut = open ? 1f : 0f;
            wantIn = open ? 0f : Mathf.Clamp01(share * 1.6f);
        }
    }

    /// <summary>
    /// The title menu's sounds (2026-11-02, user: "lets do sounds for the menu"). Sound rule 1 holds there too: the menu is
    /// written on the walls of a torch-lit tunnel and carved in a tree outside, so what you hear is made by things in it -
    ///   a line lighting under your hand: a fingertip brushing the carving (menu_touch_stone / _bark);
    ///   choosing it: a blade set to the cut and drawn along it (menu_choose_stone / _bark), BEGIN cut deep (menu_begin);
    ///   a letter of a name or seed scratched in (menu_letter), one rubbed out (menu_rub), a world forgotten (rubbed out,
    ///   and stone breaking away);
    ///   the air rushing past as the view moves between the walls, down the tunnel and out to the tree (menu_whoosh_loop:
    ///   silent when still, louder and brighter the faster it goes - 2 Nov, user: "a wosh instead of foot steps");
    ///   the tunnel's air (menu_cave_loop), giving way to the wind outside;
    ///   and the menu's torches, heard by FireSounds - while the menu's view is up, the AudioListener is moved onto the
    ///   menu camera (the tunnel is built far above the world), and Ear tells FireSounds where you are.
    /// The pause menu has none of this: in the game's fog there is nothing there to make a sound.
    /// MainMenu calls Watch every frame, and Choose, Letter, Rub and Forget as they happen. Clips: Resources/Sounds/Menu.
    /// </summary>
    public class MenuSounds : MonoBehaviour
    {
        [Tooltip("A line lighting as you point at it or step to it.")]
        public float touchVolume = 0.55f;
        [Tooltip("Choosing a line (and BEGIN).")]
        public float chooseVolume = 0.85f;
        [Tooltip("A letter scratched in or rubbed out.")]
        public float letterVolume = 0.6f;
        [Tooltip("The air rushing past as the view moves, at full speed.")]
        public float whooshVolume = 0.5f;
        [Tooltip("How fast the view moves (blocks a second) for the full whoosh.")]
        public float whooshSpeed = 4f;
        [Tooltip("The tunnel's air.")]
        public float caveVolume = 0.7f;
        [Tooltip("The wind out by the tree.")]
        public float windVolume = 0.45f;

        static MenuSounds me;
        static Transform earAt;
        /// <summary>True while the title menu's view is up and you hear from it.</summary>
        public static bool Hearing { get; private set; }
        /// <summary>Where you hear from: the menu camera on the title screen, otherwise the given point (the game camera).</summary>
        public static Vector3 Ear(Vector3 otherwise) => Hearing && earAt != null ? earAt.position : otherwise;

        AudioClip[] touchStone, touchBark, chooseStone, chooseBark, letters, rubs, crumbles;
        AudioClip begin, cave, wind;
        int lastTouch = -1, lastChoose = -1, lastLetter = -1, lastRub = -1, lastCrumble = -1;
        AudioSource hand, mark;                       // one-shots: the hand on the wall, letters
        AudioSource caveBed, windBed, whoosh;
        AudioLowPassFilter whooshTone;
        float caveLevel, windLevel, speed;

        MenuBackdrop backdrop;
        float nextLook;
        AudioListener menuEar;
        readonly List<AudioListener> quieted = new List<AudioListener>();
        Vector3 lastCam; bool hadCam;
        int seenPage = -99, seenSpot = -99, seenTreePage = -99, seenSelected = -99; bool seenView;
        float quietUntil, lastTouchAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { me = null; earAt = null; Hearing = false; }

        void Awake()
        {
            me = this;
            touchStone = Load("menu_touch_stone"); touchBark = Load("menu_touch_bark");
            chooseStone = Load("menu_choose_stone"); chooseBark = Load("menu_choose_bark");
            letters = Load("menu_letter"); rubs = Load("menu_rub");
            begin = Resources.Load<AudioClip>("Sounds/Menu/menu_begin");
            cave = Resources.Load<AudioClip>("Sounds/Menu/menu_cave_loop");
            wind = Resources.Load<AudioClip>("Sounds/Weather/weather_wind_light_loop");
            var cr = new List<AudioClip>();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds/Blocks")) if (c.name.StartsWith("break_stone")) cr.Add(c);
            crumbles = cr.ToArray();
            hand = Source(); mark = Source();
            // the whoosh on its own object, so its low-pass (opening as the view speeds up) touches nothing else
            var wgo = new GameObject("Menu Whoosh");
            wgo.transform.SetParent(transform, false);
            whoosh = wgo.AddComponent<AudioSource>();
            whoosh.playOnAwake = false; whoosh.spatialBlend = 0f; whoosh.reverbZoneMix = 0f; whoosh.ignoreListenerPause = true;
            whoosh.loop = true; whoosh.clip = Resources.Load<AudioClip>("Sounds/Menu/menu_whoosh_loop");
            whooshTone = wgo.AddComponent<AudioLowPassFilter>();
            caveBed = Source(); caveBed.loop = true; caveBed.clip = cave;
            windBed = Source(); windBed.loop = true; windBed.clip = wind;
            if (touchStone == null) Debug.LogWarning("[Forgotten] No menu sounds found in Resources/Sounds/Menu.");
        }

        void OnDestroy() { if (me == this) { me = null; GiveBackEar(); } }

        static AudioClip[] Load(string prefix)
        {
            var l = new List<AudioClip>();
            foreach (var c in Resources.LoadAll<AudioClip>("Sounds/Menu")) if (c.name.StartsWith(prefix + "_")) l.Add(c);
            l.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return l.Count > 0 ? l.ToArray() : null;
        }

        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0f;          // (your own hand and feet, the air all round you)
            s.reverbZoneMix = 0f;         // (the tunnel's echo is in the clips; the game's cave echo isn't up here)
            s.ignoreListenerPause = true;
            return s;
        }

        // ---------------------------------------------------------------- called by MainMenu

        /// <summary>Every frame from MainMenu: view = the title's tunnel or tree is showing; onTree = the settings at the tree.
        /// A line lighting (the choice moving, on the same wall) is touched.</summary>
        public static void Watch(bool view, int page, int spot, int treePage, int selected, bool onTree)
        {
            if (me == null) return;
            bool sameWall = view && me.seenView && page == me.seenPage && spot == me.seenSpot && treePage == me.seenTreePage;
            if (sameWall && selected != me.seenSelected && spot >= 0 && Time.unscaledTime >= me.quietUntil
                && Time.unscaledTime - me.lastTouchAt > 0.06f)
            {
                me.lastTouchAt = Time.unscaledTime;
                me.Play(me.hand, onTree ? me.touchBark : me.touchStone, ref me.lastTouch, me.touchVolume, 0.06f);
            }
            me.seenView = view; me.seenPage = page; me.seenSpot = spot; me.seenTreePage = treePage; me.seenSelected = selected;
        }

        /// <summary>A line used: the blade drawn along its cut (deep = BEGIN).</summary>
        public static void Choose(bool onTree, bool deep = false)
        {
            if (me == null || !Hearing) return;
            me.quietUntil = Time.unscaledTime + 0.2f;   // (the choice jumping as a result isn't a touch)
            if (deep && me.begin != null) { me.hand.pitch = 1f; me.hand.PlayOneShot(me.begin, me.chooseVolume); return; }
            me.Play(me.hand, onTree ? me.chooseBark : me.chooseStone, ref me.lastChoose, me.chooseVolume, 0.05f);
        }

        /// <summary>A letter of a name or seed scratched into the wall.</summary>
        public static void Letter() { if (me != null && Hearing) me.Play(me.mark, me.letters, ref me.lastLetter, me.letterVolume, 0.08f); }

        /// <summary>A letter rubbed out.</summary>
        public static void Rub() { if (me != null && Hearing) me.Play(me.mark, me.rubs, ref me.lastRub, me.letterVolume, 0.06f); }

        /// <summary>A kept world forgotten: its name rubbed out, and stone breaking away from the wall.</summary>
        public static void Forget()
        {
            if (me == null || !Hearing) return;
            me.quietUntil = Time.unscaledTime + 0.3f;
            me.Play(me.mark, me.rubs, ref me.lastRub, me.letterVolume, 0.05f);
            me.Play(me.hand, me.crumbles, ref me.lastCrumble, 0.5f, 0.04f);
        }

        void Play(AudioSource s, AudioClip[] takes, ref int last, float volume, float pitchSpread)
        {
            var c = SoundBank.Pick(takes, ref last);
            if (c == null || s == null) return;
            s.pitch = Random.Range(1f - pitchSpread, 1f + pitchSpread);
            s.PlayOneShot(c, volume * Random.Range(0.88f, 1f));
        }

        // ---------------------------------------------------------------- every frame

        void Update()
        {
            if (backdrop == null && Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + 0.25f;
                backdrop = FindAnyObjectByType<MenuBackdrop>();
            }
            var cam = backdrop != null && backdrop.Ready ? backdrop.Cam : null;
            bool up = MainMenu.IsOpen && cam != null && cam.isActiveAndEnabled;
            if (up) TakeEar(cam); else GiveBackEar();

            // the beds: the tunnel's air, and the wind once you're out by the tree (rising as the mouth's light grows)
            float outside = !up ? 0f : backdrop.InWorld ? 1f : Mathf.Clamp01(backdrop.Glare) * 0.6f;
            float dt = Time.unscaledDeltaTime;
            caveLevel = Mathf.MoveTowards(caveLevel, up ? 1f - outside : 0f, dt / 1.2f);
            windLevel = Mathf.MoveTowards(windLevel, up ? outside : 0f, dt / 1.2f);
            Bed(caveBed, caveLevel * caveVolume);
            Bed(windBed, windLevel * windVolume);

            // the air rushing past as the view moves: none when still, louder, higher and brighter the faster it goes
            float wantSpeed = 0f;
            if (up)
            {
                Vector3 p = cam.transform.position;
                if (hadCam && dt > 0f)
                {
                    float moved = (p - lastCam).magnitude;
                    if (moved < 1.5f) wantSpeed = moved / dt;   // (a jump of the view - in and out of the world - isn't movement)
                }
                lastCam = p; hadCam = true;
            }
            else hadCam = false;
            speed = Mathf.Lerp(speed, wantSpeed, 1f - Mathf.Exp(-dt * 6f));   // (eased, so it swells and dies away)
            float k = Mathf.Clamp01(speed / Mathf.Max(0.1f, whooshSpeed));
            if (whoosh != null && whoosh.clip != null)
            {
                float v = whooshVolume * k * k * (3f - 2f * k);
                if (v > 0.002f && !whoosh.isPlaying) { whoosh.time = Random.Range(0f, whoosh.clip.length * 0.9f); whoosh.Play(); }
                whoosh.volume = v;
                whoosh.pitch = 0.8f + 0.4f * k;
                whooshTone.cutoffFrequency = Mathf.Lerp(700f, 6000f, k);
                if (v <= 0.002f && whoosh.isPlaying && speed < 0.01f) whoosh.Stop();
            }
        }

        static void Bed(AudioSource s, float v)
        {
            if (s == null || s.clip == null) return;
            if (v > 0.001f && !s.isPlaying) { s.time = Random.Range(0f, s.clip.length * 0.9f); s.Play(); }
            s.volume = v;
            if (v <= 0.001f && s.isPlaying) s.Stop();
        }

        // While the menu's view is up you hear from its camera: its listener on, the game's off (only one may listen).
        void TakeEar(Camera cam)
        {
            if (menuEar == null || menuEar.gameObject != cam.gameObject)
            {
                menuEar = cam.GetComponent<AudioListener>();
                if (menuEar == null) menuEar = cam.gameObject.AddComponent<AudioListener>();
            }
            foreach (var l in FindObjectsByType<AudioListener>())
                if (l != menuEar && l.enabled) { l.enabled = false; quieted.Add(l); }
            menuEar.enabled = true;
            earAt = cam.transform;
            Hearing = true;
        }

        void GiveBackEar()
        {
            if (!Hearing && quieted.Count == 0) return;
            if (menuEar != null) Destroy(menuEar);
            menuEar = null;
            foreach (var l in quieted) if (l != null) l.enabled = true;
            quieted.Clear();
            earAt = null;
            Hearing = false;
        }
    }
}
