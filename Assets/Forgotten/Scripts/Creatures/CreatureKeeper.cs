using System;
using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>A creature kept just where it was (one that was loaded when the world was saved): what it is, where, which way it faced, what it carries.</summary>
    public struct KeptCreature
    {
        public string kind;
        public Vector3 at;
        public float yaw;
        public List<WorldSave.KeptItem> items;
    }

    /// <summary>A creature kept as a token in a chunk that isn't loaded (in a saved world): its kind and what it carries.</summary>
    public struct CreatureToken
    {
        public Vector3Int chunk;
        public string kind;
        public List<WorldSave.KeptItem> items;
        /// <summary>Its horde (0: alone) - version 11.</summary>
        public int group;
    }

    /// <summary>
    /// Creatures never despawn: they live, and they die. Each is either loaded - out in the world,
    /// doing what it does - or a token in its chunk. When a chunk unloads, every creature in it
    /// becomes a token of its kind there (two slime cubes: two slime-cube tokens), carrying what it
    /// carried (its CreatureInventory). Tokens don't pop out again as soon as their chunk loads: once
    /// a chunk has been loaded CollectAfter seconds (all told), its tokens come out as creatures in
    /// that same chunk (at their kind's spot - never right by you; if there's no room yet, they're
    /// tried again shortly). Tokens are kept with a saved world, and so are the creatures loaded
    /// when it's saved - those just where they were.
    ///
    /// New creatures come in as tokens (see Seed): every so often, while there's room under its
    /// limit round you (see Room), a token of a kind is put in a chunk of the awake box that's out
    /// past what's loaded (away from you), rated for the kind to live in (blue - caves - for the
    /// slime cubes and rats). From there it wanders, bands, fights - and comes out when you come near.
    /// Once a creature dies, there's room for another.
    ///
    /// To add a kind: give it an entry in Kinds (its id, its list of living ones, how to make one,
    /// where in a chunk one could be put down, and its limit).
    /// </summary>
    public class CreatureKeeper : MonoBehaviour
    {
        public static CreatureKeeper Instance { get; private set; }

        class Kind
        {
            public string id;
            public Func<IEnumerable<Transform>> living;
            public Func<int> livingCount;
            public Func<Vector3, float, GameObject> spawn;
            /// <summary>Somewhere in this chunk one could be put down (its foot) where free says there's
            /// nothing else in the way, or null.</summary>
            public Func<BlockWorld, Vector3Int, System.Random, Func<Vector3, bool>, Vector3?> spot;
            /// <summary>The room it takes (a box, its foot at the middle of the bottom): no two are put down overlapping.</summary>
            public Vector3 size;
            public int limit;
            /// <summary>Which chunks (by the Great Game's rating) one can be in: a token only wanders into these.</summary>
            public Func<Forgotten.TheGreatGame.ChunkSurvey, bool> livesIn;
            /// <summary>About how often (seconds) a token of it wanders into a neighbouring chunk.</summary>
            public float wanderEvery;
            /// <summary>How many can band into one horde, and how likely (each second) two sharing a chunk are to band.</summary>
            public int hordeMax; public float bandChance;
            /// <summary>The kinds it fights when they share a chunk as tokens, and how strong one of it is in a fight.</summary>
            public string[] hunts; public float strength = 1f;
            /// <summary>Leaves its corpse with its foot here (false if it couldn't); null: it leaves none.</summary>
            public Func<BlockWorld, Vector3, bool> corpse;
            /// <summary>About how often (seconds) a new one comes into the world as a token (0: never by itself),
            /// and at most how many come in together (as a horde).</summary>
            public float seedEvery; public int seedMax = 1;
            /// <summary>Only comes out under cover: below the land's surface (or inside the wall), never out in the open.</summary>
            public bool underground;
            /// <summary>A beast (an ordinary animal: Beast) or a monster (a strange thing).</summary>
            public Group group;
            public int waveMax;   // (at most this many new ones in a night's wave - 0: as many as its limit has room for)
        }

        /// <summary>Every creature is counted as one of two (2026-10-31, user: "Lets just count things as Beast and monsters"): a beast -
        /// an ordinary animal, the cows, sheep, pigs, chickens and the bear (Beast) - or a monster - the strange things: the slime cubes,
        /// the rats, the spider (and the Dark Player, kept by no keeper).</summary>
        public enum Group : byte { Beast, Monster }

        // every kind of creature there is
        static readonly Kind[] Kinds =
        {
            new Kind
            {
                id = "slime_cube", limit = 8,
                living = () => LivingOf(PaleSlime.All), livingCount = () => PaleSlime.All.Count,
                spawn = (at, yaw) => PaleSlime.Spawn(at, UnityEngine.Random.Range(1, 1 << 30)).gameObject,
                spot = SlimeSpot, size = new Vector3(2f, 2f, 2f),
                livesIn = s => s.viability == Forgotten.TheGreatGame.Viability.Blue   // (caves: underground, or in the wall)
                            || (s.viability == Forgotten.TheGreatGame.Viability.Green && IsNight),   // (and the open land, but only by night: they shun the sun)
                wanderEvery = 90f,   // (slow: they ooze)
                hordeMax = 4, bandChance = 0.02f,
                hunts = new[] { "rat" }, strength = 4f,   // (it swallows them whole)
                corpse = SlimeCorpseAt,   // (Slime Corpse blocks - which the rats come to gnaw)
                seedEvery = 25f,   // (one at a time)
                underground = true,   // (they keep to the dark: never out on the open ground)
                group = Group.Monster,
            },
            new Kind
            {
                id = "rat", limit = 30,
                living = () => LivingOf(Rat.All), livingCount = () => Rat.All.Count,
                spawn = (at, yaw) => { var r = Rat.Spawn(at, UnityEngine.Random.Range(1, 1 << 30)); if (r == null) return null; r.transform.rotation = Quaternion.Euler(0f, yaw, 0f); return r.gameObject; },
                spot = RatSpot, size = new Vector3(0.9f, 0.5f, 0.9f),
                livesIn = s => s.viability == Forgotten.TheGreatGame.Viability.Blue   // (caves: underground, or in the wall)
                            || (s.viability == Forgotten.TheGreatGame.Viability.Green && IsNight),   // (and the open land, but only by night: they shun the sun)
                wanderEvery = 30f,   // (they scurry)
                hordeMax = 10, bandChance = 0.04f,
                hunts = new[] { "slime_cube" }, strength = 1f,   // (alone, no match - but a swarm can pick one apart)
                seedEvery = 7f, seedMax = 3,   // (seldom alone)
                underground = true,   // (by day they keep to the dark; new ones begin in the caves)
                corpse = null,   // (swallowed whole: nothing's left of it)
                group = Group.Monster,
            },
            // the beasts (2026-10-28 as the farm animals, in place of the Eyeless Grazer): cows, sheep, pigs and chickens in small herds out on
            // the open land, day and night - what's left of one killed is its meat (and hide, wool or feathers), dropped where it fell
            BeastKind(Species.Cow, 6, new Vector3(2.2f, 2f, 2.2f), 5, 40f),   // (2 blocks tall and 2.1 long - 21:46)
            BeastKind(Species.Sheep, 6, new Vector3(1.8f, 2f, 1.8f), 6, 40f),   // (bigger - 2026-10-30)
            BeastKind(Species.Pig, 6, new Vector3(1.9f, 1f, 1.9f), 4, 40f),
            BeastKind(Species.Chicken, 8, new Vector3(1f, 1f, 1f), 6, 30f),
            BeastKind(Species.Quail, 8, new Vector3(0.7f, 1f, 0.7f), 6, 30f),   // (2026-11-06, user: "Ok lets make a Quails": small coveys, as the chickens)
            // the bear (2026-10-31, user: "Lets make a bear"; chose caves - it dens underground and comes out at night): alone, in the
            // caves, and out onto the open land only by night, as a rat is; few of them, and seldom a new one
            new Kind
            {
                id = Beast.KindOf(Species.Bear), limit = 3,
                living = () => Beast.LivingOf(Species.Bear), livingCount = () => Beast.Count(Species.Bear),
                spawn = (at, yaw) => { var a = Beast.Spawn(Species.Bear, at, yaw); return a != null ? a.gameObject : null; },
                spot = BearSpot, size = new Vector3(4.4f, 3f, 4.4f),   // (twice as big - 2026-11-05: three blocks tall, ~4.1 long)
                livesIn = s => s.viability == Forgotten.TheGreatGame.Viability.Blue   // (caves: underground, or in the wall)
                            || (s.viability == Forgotten.TheGreatGame.Viability.Green && IsNight),   // (and the open land, but only by night)
                wanderEvery = 120f,   // (it roams slowly)
                hordeMax = 1, bandChance = 0f,   // (always alone)
                seedEvery = 200f, seedMax = 1, waveMax = 1,   // (was 300 - retuned 2026-11-08: "Retune how common things are"; one a wave at most)
                underground = true,   // (by day it keeps to its den; new ones begin in the caves)
                corpse = null,
                group = Group.Beast,   // (no monster: an ordinary bear)
            },
            // the spider (2026-11-07, user: "Lets make a spider with the stance of a mosqito 4 by 4 blocks in size"; chose: a stalker that hunts
            // you, deep caves only): alone, deep in the caves (SpiderDeep blocks under the land at least) - never on the surface, never by
            // night either; very few of them, and seldom a new one. A Beast in its make (Beast.cs), but a monster
            new Kind
            {
                id = Beast.KindOf(Species.Spider), limit = 3,   // (was 2 - retuned 2026-11-08)
                living = () => Beast.LivingOf(Species.Spider), livingCount = () => Beast.Count(Species.Spider),
                spawn = (at, yaw) => { var a = Beast.Spawn(Species.Spider, at, yaw); return a != null ? a.gameObject : null; },
                spot = SpiderSpot, size = new Vector3(2.2f, 1.5f, 2.2f),   // (2 across its feet, its knees ~1.3 up - half since 2026-11-07 17:18)
                livesIn = s => s.viability == Forgotten.TheGreatGame.Viability.Blue,   // (the caves only)
                wanderEvery = 150f,   // (it keeps to its hunting ground)
                hordeMax = 1, bandChance = 0f,   // (always alone)
                seedEvery = 240f, seedMax = 1, waveMax = 1,   // (was 420 - retuned 2026-11-08; one a wave at most)
                underground = true,
                corpse = null,
                group = Group.Monster,
            },
        };

        // kinds since gone, as what took their place (a saved world's Eyeless Grazers come back as cows - 2026-10-28)
        static string Renamed(string kind) => kind == "grazer" ? Beast.KindOf(Species.Cow) : kind;

        static Kind BeastKind(Species sp, int limit, Vector3 size, int hordeMax, float seedEvery) => new Kind
        {
            id = Beast.KindOf(sp), limit = limit,
            living = () => Beast.LivingOf(sp), livingCount = () => Beast.Count(sp),
            spawn = (at, yaw) => { var a = Beast.Spawn(sp, at, yaw); return a != null ? a.gameObject : null; },
            spot = (world, cc, rng, free) => BeastSpot(world, sp, cc, rng, free), size = size,
            livesIn = s => s.viability == Forgotten.TheGreatGame.Viability.Green,   // (the open land - never the caves)
            wanderEvery = 60f,   // (they drift slowly, grazing)
            hordeMax = hordeMax, bandChance = 0.03f,   // (they keep to herds of their own kind)
            seedEvery = seedEvery, seedMax = 4,   // (seldom alone)
            underground = false,   // (out under the sky)
            corpse = null,
            group = Group.Beast,
        };

        static IEnumerable<Transform> LivingOf<T>(List<T> all) where T : Component
        {
            for (int i = all.Count - 1; i >= 0; i--) if (all[i] != null) yield return all[i].transform;
        }

        static Kind KindOf(string id) { foreach (var k in Kinds) if (k.id == id) return k; return null; }

        // Switched off for now (2026-11-08 19:00, user: "Lets disable bears chickins and pigs for now"): no new ones are seeded - not in a
        // new world's filling-in, not in the nightly wave. Any already about (alive, or tokens in a saved world) carry on as they were, and
        // the creative spawn item still makes them. Take a kind out of this list to have it back.
        static readonly string[] Off = { Beast.KindOf(Species.Bear), Beast.KindOf(Species.Chicken), Beast.KindOf(Species.Pig) };
        static bool IsOff(Kind k) { foreach (var id in Off) if (k.id == id) return true; return false; }

        // Not till a set day (2026-11-08 22:41, user: "Ok let make it so new creaturs can only spawn after a set number of days"): a kind
        // listed here is seeded (in a new world's filling-in or a nightly wave) only from that day of the world on - day 1 is the world's
        // first. Kinds not listed come from day 1. Its first wave is that day's nightfall. Ones already about, and the creative spawn
        // item, aren't held back. Change a day here to move a kind earlier or later.
        static readonly (string id, int day)[] FromDay =
        {
            ("slime_cube", 2), (Beast.KindOf(Species.Bear), 3), (Beast.KindOf(Species.Spider), 4),
        };
        /// <summary>The day of the world (1 = its first) a kind may first be seeded.</summary>
        public static int FirstDay(string kind) { foreach (var f in FromDay) if (f.id == kind) return f.day; return 1; }
        static int WorldDay => BlockWorld.Instance != null ? BlockWorld.Instance.dayCount + 1 : 1;
        static bool NotYet(Kind k) => WorldDay < FirstDay(k.id);
        static bool Held(Kind k) => IsOff(k) || NotYet(k);
        /// <summary>Kinds not seeded yet because their day hasn't come (for F7): "spider (day 4)", ...</summary>
        public static string Awaited()
        {
            var sb = new System.Text.StringBuilder();
            foreach (var k in Kinds) if (k.seedEvery > 0f && k.livesIn != null && !IsOff(k) && NotYet(k)) sb.Append(sb.Length > 0 ? ", " : "").Append(k.id.Replace('_', ' ')).Append(" (day ").Append(FirstDay(k.id)).Append(')');
            return sb.ToString();
        }

        // a token: a creature, put away - its kind, and what it carries
        class Token { public string kind; public List<ItemStack> items; public float nextWander; public int group; }   // (group: its horde, 0 if alone)
        // tokens: in each chunk that isn't loaded, the creatures in it
        static readonly Dictionary<Vector3Int, List<Token>> tokens = new Dictionary<Vector3Int, List<Token>>();
        // creatures from a saved world that were loaded when it was saved: back just where they were, as their chunk loads
        static readonly Dictionary<Vector3Int, List<(KeptCreature c, List<ItemStack> items)>> placed = new Dictionary<Vector3Int, List<(KeptCreature, List<ItemStack>)>>();
        static readonly Dictionary<string, int> waiting = new Dictionary<string, int>();   // (tokens and placed, by kind)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; lastWaveDay = int.MinValue; wasNight = true; LastWaveCount = 0; tokens.Clear(); placed.Clear(); waiting.Clear(); collected.Clear(); dwell.Clear(); killed.Clear(); fights = 0; corpses.Clear(); corpseRetry.Clear(); corpseTries.Clear(); nextSeed.Clear(); }

        /// <summary>How many of a kind there are in the whole world: creatures and tokens.</summary>
        public static int Count(string kind)
        {
            var k = KindOf(kind);
            int n = k != null ? k.livingCount() : 0;
            return n + (waiting.TryGetValue(kind, out var a) ? a : 0);
        }
        /// <summary>
        /// Is there room for another of this kind round you? Its limit counts the living, the tokens
        /// you've gathered up, and the tokens and kept creatures in the awake box round you - not
        /// the ones that have wandered off far away (they'd fill it for good, and nothing more would
        /// come near you). So the whole world doesn't fill without end, it holds at most WorldCap of each
        /// kind: past that, making room here lets go of the farthest token of the kind.
        /// </summary>
        public static bool Room(string kind)
        {
            var k = KindOf(kind);
            if (k == null) return false;
            if (NearCount(kind) >= k.limit) return false;
            MakeWorldRoom(kind, 1);
            return true;
        }

        /// <summary>The whole world holds at most this many of each kind, living and tokens (2026-11-08 22:38, user: "Lets make each
        /// creature have a max world limit of 72" - was 4 times its limit round you).</summary>
        public const int WorldCap = 72;
        // (room in the world for n more of a kind: its farthest tokens let go till there is - never the living)
        static void MakeWorldRoom(string kind, int n)
        {
            for (int guard = 0; guard < 256 && Count(kind) + n > WorldCap; guard++)
            {
                int before = Count(kind);
                ForgetFarthest(kind);
                if (Count(kind) >= before) break;   // (nothing left to let go)
            }
        }

        /// <summary>How many of a kind are round you: living, gathered up, and tokens or kept ones in the awake box.</summary>
        public static int NearCount(string kind)
        {
            var k = KindOf(kind);
            int n = k != null ? k.livingCount() : 0;
            foreach (var t in collected) if (t.kind == kind) n++;
            var world = BlockWorld.Instance;
            foreach (var kv in tokens)
                if (world == null || world.IsAwake(kv.Key) || world.IsChunkLoaded(kv.Key))
                    foreach (var t in kv.Value) if (t.kind == kind) n++;
            foreach (var kv in placed)
                if (world == null || world.IsAwake(kv.Key) || world.IsChunkLoaded(kv.Key))
                    foreach (var p in kv.Value) if (p.c.kind == kind) n++;
            return n;
        }

        // lets go of the token of this kind farthest from you (the world's full of them)
        static void ForgetFarthest(string kind)
        {
            var world = BlockWorld.Instance;
            var here = world != null ? ChunkAt(world.ViewerPosition) : Vector3Int.zero;
            Vector3Int best = default; int bestAt = -1; float far = -1f;
            foreach (var kv in tokens)
            {
                float d = (kv.Key - here).sqrMagnitude;
                if (d <= far) continue;
                int i = kv.Value.FindIndex(t => t.kind == kind);
                if (i < 0) continue;
                far = d; best = kv.Key; bestAt = i;
            }
            if (bestAt < 0) return;
            var list = tokens[best];
            list.RemoveAt(bestAt);
            if (list.Count == 0) { tokens.Remove(best); dwell.Remove(best); }
            Wait(kind, -1);
        }
        /// <summary>All the tokens there are, by kind, and in how many chunks.</summary>
        public static Dictionary<string, int> TokenTotals(out int chunks)
        {
            var totals = new Dictionary<string, int>();
            foreach (var list in tokens.Values) foreach (var t in list) totals[t.kind] = (totals.TryGetValue(t.kind, out var n) ? n : 0) + 1;
            chunks = tokens.Count;
            return totals;
        }

        float nextLook;
        static readonly System.Random rng = new System.Random();

        /// <summary>How long (seconds) you have to spend in a chunk before you gather up its tokens.</summary>
        public static float CollectAfter = 20f;

        // tokens you've gathered up (from the chunks you've spent long enough in): the creatures
        // the spawners bring in round you, before they'd make any new ones
        static readonly List<Token> collected = new List<Token>();
        // how long you've spent in each chunk that still has tokens
        static readonly Dictionary<Vector3Int, float> dwell = new Dictionary<Vector3Int, float>();
        float lastLook = -1f, nextWanderLook, nextCorpseLook;



        /// <summary>The tokens you've gathered up, by kind.</summary>
        public static Dictionary<string, int> CollectedTotals()
        {
            var n = new Dictionary<string, int>();
            foreach (var t in collected) n[t.kind] = (n.TryGetValue(t.kind, out var c) ? c : 0) + 1;
            return n;
        }

        /// <summary>The tokens in loaded chunks, still to be gathered: how many, in how many chunks, and how
        /// long till the next of those chunks is gathered (seconds).</summary>
        public static int LoadedWaiting(BlockWorld world, out int chunkCount, out float soonest)
        {
            int n = 0; chunkCount = 0; soonest = float.MaxValue;
            if (world != null)
                foreach (var kv in tokens)
                {
                    if (!world.IsChunkLoaded(kv.Key)) continue;
                    n += kv.Value.Count; chunkCount++;
                    soonest = Mathf.Min(soonest, Mathf.Max(0f, CollectAfter - DwellIn(kv.Key)));
                }
            return n;
        }

        /// <summary>How long this chunk has been loaded, all told (if it has tokens still to gather).</summary>
        public static float DwellIn(Vector3Int chunk) => dwell.TryGetValue(chunk, out var t) ? t : 0f;


        static Bounds BoxOf(Kind k, Vector3 foot) => new Bounds(foot + Vector3.up * k.size.y * 0.5f, k.size);

        // the room the creatures already about this chunk take (so tokens aren't put down on them)
        static List<Bounds> TakenAround(Vector3Int cc)
        {
            var taken = new List<Bounds>();
            var area = new Bounds(((Vector3)cc + Vector3.one * 0.5f) * Chunk.Size, Vector3.one * (Chunk.Size + 4f));
            foreach (var k in Kinds)
                foreach (var t in k.living())
                    if (area.Contains(t.position)) taken.Add(BoxOf(k, t.position));
            return taken;
        }

        void Awake()
        {
            Instance = this;
            tokens.Clear(); placed.Clear(); waiting.Clear(); collected.Clear(); dwell.Clear(); nextGroup = 1; killed.Clear(); fights = 0; corpses.Clear(); corpseRetry.Clear(); corpseTries.Clear(); nextSeed.Clear();
            var kept = WorldSave.Pending;
            populating = !(kept != null && kept.hasCreatures); populateUntil = -1f; lastWaveDay = int.MinValue; wasNight = true;   // (a new world: filled in round you at first - see Populate)
            if (kept != null && kept.hasCreatures)
            {
                foreach (var c in kept.creatures) { var kc = c; kc.kind = Renamed(kc.kind); Place(kc); }
                foreach (var t in kept.creatureTokens) AddToken(t.chunk, Renamed(t.kind), CreatureInventory.FromKept(t.items), t.group);
                foreach (var t in kept.corpseTokens) AddCorpse(t.chunk, t.kind);
                kept.hasCreatures = false;
            }
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        // a creature as good as dead (a slime burning, or burnt out and sinking down)
        static bool Dying(Transform t) => t.TryGetComponent<PaleSlime>(out var s) && s.IsDying;

        static Vector3Int ChunkAt(Vector3 p) => BlockWorld.ChunkOf(Vector3Int.FloorToInt(p + Vector3.up * 0.1f));
        static void Wait(string kind, int by)
        {
            if (kind != null && kind.StartsWith(Beast.CorpsePrefix)) return;   // (a body isn't one waiting to come out - and each kind is its own)
            waiting[kind] = Mathf.Max(0, (waiting.TryGetValue(kind, out var n) ? n : 0) + by);
        }

        static Token AddToken(Vector3Int cc, string kind, List<ItemStack> items, int group = 0)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            if (!tokens.TryGetValue(cc, out var list)) tokens[cc] = list = new List<Token>();
            var token = new Token { kind = kind, items = items ?? new List<ItemStack>(), nextWander = WanderAfter(KindOf(kind), group != 0), group = group };
            // (a horde's ones keep in step)
            if (group != 0) foreach (var o in list) if (o.group == group) { token.nextWander = o.nextWander; break; }
            list.Add(token);
            if (group >= nextGroup) nextGroup = group + 1;
            Wait(kind, 1);
            return token;
        }

        // when a token of this kind next wanders: about its wanderEvery from now (give or take half; a horde a little slower)
        static float WanderAfter(Kind k, bool horde = false) => WorldClock.Now +   // (the world's clock: faster with time sped up - 2026-11-07)
             (k != null && k.wanderEvery > 0f ? k.wanderEvery : 60f) * (horde ? 1.3f : 1f) * UnityEngine.Random.Range(0.5f, 1.5f);

        static readonly Vector3Int[] Neighbours =
        {
            Vector3Int.right, Vector3Int.left, new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1), Vector3Int.up, Vector3Int.down,
        };

        // Tokens in chunks that aren't loaded wander: every so often one moves into a neighbouring
        // chunk (sharing a face - across, or up or down) that its kind can live in, by the Great
        // Game's rating - anywhere in the world that's been rated (the awake box round you rates more
        // of it, so there's more room). Chunks never rated aren't gone into. Tokens in loaded chunks
        // stay put - they're near you, waiting to be gathered up - but a wandering one may come into one.
        //
        // Hordes: tokens of one kind that end up in the same chunk now and then band together (up to
        // their kind's hordeMax) and from then on wander as one - a little slower than one alone.
        // Now and then one strays off on its own again.
        static void Wander(BlockWorld world)
        {
            List<(Vector3Int from, List<Token> unit, Vector3Int to)> moves = null;
            List<Vector3Int> emptied = null;   // (chunks whose last token was killed)
            var options = new List<Vector3Int>(6);
            foreach (var kv in tokens)
            {
                if (world.IsChunkLoaded(kv.Key)) continue;   // (near you: waiting to be gathered up)
                var units = UnitsIn(kv.Value);
                Band(units);
                Fight(kv.Key, kv.Value, units);
                if (kv.Value.Count == 0) { (emptied ??= new List<Vector3Int>()).Add(kv.Key); continue; }
                foreach (var u in units)
                {
                    var lead = u[0];
                    if (WorldClock.Now < lead.nextWander) continue;
                    var k = KindOf(lead.kind);
                    // a horde now and then loses one: it strays off on its own, and stays here this time
                    if (u.Count > 1 && UnityEngine.Random.value < StrayChance)
                    {
                        var stray = u[UnityEngine.Random.Range(0, u.Count)];
                        stray.group = 0;
                        stray.nextWander = WanderAfter(k, false);
                        u.Remove(stray);
                        if (u.Count == 1) u[0].group = 0;
                        lead = u[0];
                    }
                    float next = WanderAfter(k, u.Count > 1);
                    foreach (var t in u) t.nextWander = next;
                    if (k == null || k.livesIn == null) continue;
                    options.Clear();
                    foreach (var d in Neighbours)
                        if (world.TryGetSurvey(kv.Key + d, out var sv) && k.livesIn(sv)) options.Add(kv.Key + d);
                    if (options.Count == 0) continue;   // (nowhere it could go: it stays)
                    (moves ??= new List<(Vector3Int, List<Token>, Vector3Int)>()).Add((kv.Key, u, options[UnityEngine.Random.Range(0, options.Count)]));
                }
            }
            if (emptied != null) foreach (var cc in emptied) { tokens.Remove(cc); dwell.Remove(cc); }
            if (moves == null) return;
            foreach (var (from, unit, to) in moves)
            {
                var list = tokens[from];
                foreach (var t in unit) list.Remove(t);
                if (list.Count == 0) { tokens.Remove(from); dwell.Remove(from); }   // (its time there goes too: tokens coming back start again)
                if (!tokens.TryGetValue(to, out var into)) tokens[to] = into = new List<Token>();
                into.AddRange(unit);
            }
        }

        /// <summary>How likely (each second) hostile ones sharing a chunk are to fight.</summary>
        public static float FightChance = 0.05f;
        // the ones killed in token fights while the world's been open, by kind (and how many fights)
        static readonly Dictionary<string, int> killed = new Dictionary<string, int>();
        static int fights;

        // Fights: tokens of kinds that hunt one another (either way round), sharing a chunk that isn't
        // loaded, now and then fight - one fight a chunk at most, looked at once a second. Each side's
        // strength is how many it is times its kind's strength; the stronger side is likelier to win
        // (strength / both). The losing side loses one - killed: gone for good, which frees room under
        // its kind's limit - and one of the winners takes what it carried (as much as it has room for).
        static void Fight(Vector3Int cc, List<Token> list, List<List<Token>> units)
        {
            for (int i = 0; i < units.Count; i++)
                for (int j = i + 1; j < units.Count; j++)
                {
                    var a = units[i]; var b = units[j];
                    var ka = KindOf(a[0].kind); var kb = KindOf(b[0].kind);
                    if (ka == null || kb == null || ka == kb || !(Hunts(ka, kb) || Hunts(kb, ka))) continue;
                    if (UnityEngine.Random.value >= FightChance) continue;
                    float pa = a.Count * ka.strength, pb = b.Count * kb.strength;
                    bool aWins = UnityEngine.Random.value < pa / Mathf.Max(0.001f, pa + pb);
                    var winners = aWins ? a : b; var losers = aWins ? b : a;
                    var dead = losers[UnityEngine.Random.Range(0, losers.Count)];
                    losers.Remove(dead);
                    list.Remove(dead);
                    Wait(dead.kind, -1);
                    if (KindOf(dead.kind)?.corpse != null) AddCorpse(cc, dead.kind);   // (it lies where it fell)
                    killed[dead.kind] = (killed.TryGetValue(dead.kind, out var n) ? n : 0) + 1;
                    fights++;
                    // the spoils: what it carried, to one of the winners (what doesn't fit is lost)
                    var taker = winners[UnityEngine.Random.Range(0, winners.Count)];
                    foreach (var it in dead.items) if (!it.IsEmpty && taker.items.Count < 9) taker.items.Add(it);
                    if (losers.Count == 1) losers[0].group = 0;   // (a horde of one is one alone)
                    if (losers.Count == 0) units.Remove(losers);
                    return;
                }
        }

        // ---- corpse tokens
        // The dead of token fights (of a kind that leaves a corpse) lie in their chunk as corpse
        // tokens. They don't move, fight or count toward any limit - they're dead. Once their chunk
        // (and the one under it) is loaded, each is laid down as its kind's corpse somewhere in the
        // chunk one of its kind could lie, not on a creature or another corpse laid down with it;
        // a slime cube's is Slime Corpse blocks, which then stay in the world like any block (and the
        // rats come to gnaw). One with nowhere to go yet is tried again a few seconds later.
        static readonly Dictionary<Vector3Int, List<string>> corpses = new Dictionary<Vector3Int, List<string>>();
        static readonly Dictionary<Vector3Int, float> corpseRetry = new Dictionary<Vector3Int, float>();

        static void AddCorpse(Vector3Int cc, string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            if (!corpses.TryGetValue(cc, out var list)) corpses[cc] = list = new List<string>();
            list.Add(kind);
        }

        /// <summary>The corpse tokens there are (the dead not yet laid down), by kind, and in how many chunks.</summary>
        /// <summary>Every token there is: its chunk, kind and horde (0 alone) - for the F7 view (GreatGameView).</summary>
        public static void ForEachToken(Action<Vector3Int, string, int> each)
        {
            foreach (var kv in tokens) foreach (var t in kv.Value) each(kv.Key, t.kind, t.group);
        }
        /// <summary>Every corpse token: its chunk and kind - for the F7 view.</summary>
        public static void ForEachCorpse(Action<Vector3Int, string> each)
        {
            foreach (var kv in corpses) foreach (var k in kv.Value) each(kv.Key, k);
        }

        public static Dictionary<string, int> CorpseTotals(out int chunks)
        {
            var n = new Dictionary<string, int>();
            foreach (var list in corpses.Values) foreach (var kind in list) n[kind] = (n.TryGetValue(kind, out var c) ? c : 0) + 1;
            chunks = corpses.Count;
            return n;
        }

        // how many times (5 seconds apart, the chunk loaded) laying a chunk's dead down is tried before they're let go
        const int CorpseTries = 6;
        static readonly Dictionary<Vector3Int, int> corpseTries = new Dictionary<Vector3Int, int>();

        static void LayCorpses(BlockWorld world)
        {
            List<Vector3Int> done = null;
            foreach (var kv in corpses)
            {
                if (!Loaded(world, kv.Key)) continue;
                if (corpseRetry.TryGetValue(kv.Key, out var retry) && Time.time < retry) continue;
                var taken = TakenAround(kv.Key);
                var left = new List<string>();
                foreach (var kind in kv.Value)
                {
                    var k = KindOf(kind);
                    if (k == null || k.corpse == null || k.spot == null) continue;   // (nothing it could leave)
                    bool Free(Vector3 foot)
                    {
                        var b = BoxOf(k, foot);
                        b.Expand(-0.02f);
                        foreach (var o in taken) if (o.Intersects(b)) return false;
                        return true;
                    }
                    var lieAt = k.spot(world, kv.Key, rng, Free);
                    if (lieAt == null || !k.corpse(world, lieAt.Value)) { left.Add(kind); continue; }
                    taken.Add(BoxOf(k, lieAt.Value));
                }
                if (left.Count > 0)
                {
                    // tried again in a while; after so many tries with the chunk loaded and no room
                    // anywhere in it (solid rock, say), they're let go - the dead aren't kept for ever
                    int tries = (corpseTries.TryGetValue(kv.Key, out var n) ? n : 0) + 1;
                    corpseTries[kv.Key] = tries;
                    if (tries >= CorpseTries) (done ??= new List<Vector3Int>()).Add(kv.Key);
                    else { kv.Value.Clear(); kv.Value.AddRange(left); corpseRetry[kv.Key] = Time.time + 5f; }
                }
                else (done ??= new List<Vector3Int>()).Add(kv.Key);
            }
            if (done != null) foreach (var cc in done) { corpses.Remove(cc); corpseRetry.Remove(cc); corpseTries.Remove(cc); }
        }

        // a slime cube's corpse, as it leaves one when it dies (see PaleSlime.LeaveCorpse): Slime Corpse
        // in each of the four cells round its foot (two by two, on the floor) that's free; if that block
        // isn't in the registry yet, the stand-in SlimeCorpse object
        static BlockType slimeCorpseType;
        static bool SlimeCorpseAt(BlockWorld world, Vector3 foot)
        {
            if (slimeCorpseType == null) slimeCorpseType = world.TypeById("slime_corpse");
            if (slimeCorpseType == null) { SlimeCorpse.Make(foot); return true; }
            ushort id = world.registry.IdOf(slimeCorpseType);
            int x0 = Mathf.RoundToInt(foot.x) - 1, z0 = Mathf.RoundToInt(foot.z) - 1, y = Mathf.FloorToInt(foot.y + 0.05f);
            if (y < world.WorldFloorY || y > world.WorldTopY) return false;
            bool any = false;
            for (int x = x0; x <= x0 + 1; x++)
                for (int z = z0; z <= z0 + 1; z++)
                {
                    var c = new Vector3Int(x, y, z);
                    if (!world.CanReplace(c)) continue;
                    world.SetBlockSoon(c, id);
                    if (WorldNet.IsClient) WorldNet.RequestBlock?.Invoke(c, id);   // (in someone else's world: ask the host to keep it too)
                    any = true;
                }
            return any;
        }

        static bool Hunts(Kind a, Kind b) => a.hunts != null && Array.IndexOf(a.hunts, b.id) >= 0;

        /// <summary>Token fights while the world's been open: how many, and how many of each kind were killed.</summary>
        public static Dictionary<string, int> TokenKills(out int fightCount) { fightCount = fights; return new Dictionary<string, int>(killed); }

        /// <summary>How likely (each time it moves) a horde is to lose one, straying off alone.</summary>
        public static float StrayChance = 0.08f;
        static int nextGroup = 1;

        // the tokens in a chunk as what moves together: each horde, and each one alone
        static List<List<Token>> UnitsIn(List<Token> list)
        {
            var units = new List<List<Token>>();
            Dictionary<int, List<Token>> byGroup = null;
            foreach (var t in list)
            {
                if (t.group == 0) { units.Add(new List<Token> { t }); continue; }
                byGroup ??= new Dictionary<int, List<Token>>();
                if (!byGroup.TryGetValue(t.group, out var u)) { byGroup[t.group] = u = new List<Token>(); units.Add(u); }
                u.Add(t);
            }
            return units;
        }

        // ones of the same kind sharing a chunk: now and then (looked at once a second) two of them -
        // alone or hordes already - band together, if there's room in a horde of that kind
        static void Band(List<List<Token>> units)
        {
            for (int i = 0; i < units.Count; i++)
                for (int j = units.Count - 1; j > i; j--)
                {
                    var a = units[i]; var b = units[j];
                    if (a[0].kind != b[0].kind) continue;
                    var k = KindOf(a[0].kind);
                    if (k == null || a.Count + b.Count > k.hordeMax) continue;
                    if (UnityEngine.Random.value >= k.bandChance) continue;
                    int id = a[0].group != 0 ? a[0].group : b[0].group != 0 ? b[0].group : nextGroup++;
                    float next = Mathf.Max(a[0].nextWander, b[0].nextWander);
                    foreach (var t in a) { t.group = id; t.nextWander = next; }
                    foreach (var t in b) { t.group = id; t.nextWander = next; }
                    a.AddRange(b);
                    units.RemoveAt(j);
                }
        }

        /// <summary>The hordes there are (tokens banded together, not yet gathered): each one's kind and size.</summary>
        public static List<(string kind, int size)> Hordes()
        {
            var sizes = new Dictionary<int, (string kind, int size)>();
            foreach (var list in tokens.Values)
                foreach (var t in list)
                    if (t.group != 0) sizes[t.group] = (t.kind, sizes.TryGetValue(t.group, out var h) ? h.size + 1 : 1);
            var all = new List<(string kind, int size)>(sizes.Values);
            all.Sort((x, y) => y.size.CompareTo(x.size));
            return all;
        }

        static void Place(KeptCreature c)
        {
            var cc = ChunkAt(c.at);
            if (!placed.TryGetValue(cc, out var list)) placed[cc] = list = new List<(KeptCreature, List<ItemStack>)>();
            list.Add((c, CreatureInventory.FromKept(c.items)));
            Wait(c.kind, 1);
        }

        // a creature made (from a token, or a saved world), with what it carries
        static void Make(Kind k, Vector3 at, float yaw, List<ItemStack> items)
        {
            var go = k.spawn(at, yaw);
            if (go != null) CreatureInventory.On(go).Set(items);
        }

        // chunks whose creatures are due to come out, or to come back from the save - brought out a few a frame, nearest first,
        // not all in the one frame (2026-11-08: walking into new land loaded a burst of chunks together, and every creature in them
        // was built in a single frame - the frame drops)
        readonly List<Vector3Int> dueOut = new List<Vector3Int>(), dueBack = new List<Vector3Int>();
        /// <summary>How many chunks' creatures come out (and how many come back from the save) in one frame.</summary>
        public static int ChunksPerFrame = 1;

        void BringOutDue(BlockWorld world)
        {
            var eye = world.ViewerPosition;
            for (int n = 0; n < ChunksPerFrame && dueOut.Count > 0; n++)
            {
                var cc = TakeNearest(dueOut, eye);
                if (tokens.ContainsKey(cc) && Loaded(world, cc)) ComeOut(world, cc);   // (still there, and still loaded)
            }
            for (int n = 0; n < ChunksPerFrame && dueBack.Count > 0; n++)
            {
                var cc = TakeNearest(dueBack, eye);
                if (!placed.TryGetValue(cc, out var list) || !Loaded(world, cc)) continue;
                foreach (var (c, items) in list)
                {
                    var k = KindOf(c.kind); Wait(c.kind, -1);
                    if (k != null) Make(k, c.at, c.yaw, items);
                    else if (c.kind == Rat.CorpseKind) Rat.SpawnCorpse(c.at, c.yaw);   // (a dead rat, lying where it was)
                    else Beast.SpawnCorpse(c.kind, c.at, c.yaw);   // (a dead farm animal, the same)
                }
                placed.Remove(cc);
            }
        }

        static Vector3Int TakeNearest(List<Vector3Int> list, Vector3 eye)
        {
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < list.Count; i++)
            {
                float d = ((Vector3)(list[i] * Chunk.Size) + Vector3.one * (Chunk.Size * 0.5f) - eye).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; }
            }
            var cc = list[best];
            list[best] = list[list.Count - 1]; list.RemoveAt(list.Count - 1);
            return cc;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading) { lastLook = -1f; return; }
            BringOutDue(world);
            if (Time.time < nextLook) return;
            nextLook = Time.time + 0.25f;
            float spent = lastLook < 0f ? 0f : Mathf.Min(Time.time - lastLook, 1f);
            lastLook = Time.time;

            // every chunk loaded round you: once it's been loaded long enough (CollectAfter, all told),
            // its tokens come out as creatures, there in their own chunk - not at once, as it loads
            List<Vector3Int> gathering = null;
            foreach (var cc in tokens.Keys)
            {
                if (!world.IsChunkLoaded(cc)) continue;
                float t = DwellIn(cc) + spent;
                dwell[cc] = t;
                if (t >= CollectAfter && Loaded(world, cc)) (gathering ??= new List<Vector3Int>()).Add(cc);
            }
            if (gathering != null) foreach (var cc in gathering) if (!dueOut.Contains(cc)) dueOut.Add(cc);   // (brought out a few a frame: BringOutDue)

            // a creature whose chunk has unloaded: a token of its kind in that chunk, carrying what it carried
            foreach (var k in Kinds)
            {
                List<Transform> going = null;
                foreach (var t in k.living())
                {
                    if (!t.TryGetComponent<CreatureInventory>(out _)) t.gameObject.AddComponent<CreatureInventory>();   // (every creature has one)
                    if (world.IsChunkLoaded(ChunkAt(t.position))) continue;
                    if (Dying(t))
                    {
                        // burning, or sinking down dead: it goes as its corpse, not as a slime that comes back whole
                        if (k.corpse != null) AddCorpse(ChunkAt(t.position), k.id);
                        t.gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(t.gameObject);
                        continue;
                    }
                    (going ??= new List<Transform>()).Add(t);
                }
                if (going == null) continue;
                // ones of a kind going into the same chunk at once go as a horde (as many as fit in one)
                var hordeOf = new Dictionary<Vector3Int, (int id, int size)>();
                foreach (var t in going)
                {
                    var cc = ChunkAt(t.position);
                    int group = 0;
                    int together = 0;
                    foreach (var o in going) if (ChunkAt(o.position) == cc) together++;
                    if (together > 1 && k.hordeMax > 1)
                    {
                        if (!hordeOf.TryGetValue(cc, out var h) || h.size >= k.hordeMax) h = (nextGroup++, 0);
                        hordeOf[cc] = (h.id, h.size + 1);
                        group = h.id;
                    }
                    AddToken(cc, k.id, CreatureInventory.On(t.gameObject).Snapshot(), group);
                    t.gameObject.SetActive(false);   // (off their lists at once - put away, not dead)
                    Destroy(t.gameObject);
                }
            }

            // a dead rat whose chunk has unloaded: kept just where it lies, for when the chunk loads again
            for (int i = Rat.Corpses.Count - 1; i >= 0; i--)
            {
                if (i >= Rat.Corpses.Count) continue;
                var r = Rat.Corpses[i];
                if (r == null || world.IsChunkLoaded(ChunkAt(r.transform.position))) continue;
                Place(new KeptCreature { kind = Rat.CorpseKind, at = r.transform.position, yaw = r.KeptYaw, items = new List<WorldSave.KeptItem>() });
                r.gameObject.SetActive(false);
                Destroy(r.gameObject);
            }
            // and a dead farm animal not yet butchered, the same (it was left running there, and lost on saving - 2026-10-30)
            for (int i = Beast.Dead.Count - 1; i >= 0; i--)
            {
                if (i >= Beast.Dead.Count) continue;
                var a = Beast.Dead[i];
                if (a == null || a.CorpseKind == null || world.IsChunkLoaded(ChunkAt(a.transform.position))) continue;
                Place(new KeptCreature { kind = a.CorpseKind, at = a.transform.position, yaw = a.Yaw, items = new List<WorldSave.KeptItem>() });
                a.gameObject.SetActive(false);
                Destroy(a.gameObject);
            }

            // corpse tokens in chunks now loaded: laid down as corpses (looked at once a second)
            if (Time.time >= nextCorpseLook) { nextCorpseLook = Time.time + 1f; LayCorpses(world); }

            // tokens wander to neighbouring chunks they could live in (looked at once a second)
            // (by the world's clock, 2026-11-07: with time sped up, as many seconds' worth as have gone by - up to 30 a frame)
            for (int n = 0; WorldClock.Now >= nextWanderLook && n < 30; n++) { nextWanderLook += 1f; Wander(world); Seed(world); }
            if (WorldClock.Now >= nextWanderLook) nextWanderLook = WorldClock.Now + 1f;

            // creatures from the saved world, back where they were
            foreach (var cc in placed.Keys) if (Loaded(world, cc) && !dueBack.Contains(cc)) dueBack.Add(cc);   // (brought back a few a frame: BringOutDue)
        }

        // (and the chunk under it - unless it's the world's bottom layer, which has none: nothing ever came out there, 2026-10-30)
        static bool Loaded(BlockWorld world, Vector3Int cc) => world.IsChunkLoaded(cc) && (cc.y * Chunk.Size <= world.WorldFloorY || world.IsChunkLoaded(cc + Vector3Int.down));

        /// <summary>No token comes out as a creature nearer you than this (blocks).</summary>
        public static float NotNearYou = 8f;
        /// <summary>A chunk whose tokens found no room to come out is tried again after this (seconds).</summary>
        public static float ComeOutRetry = 5f;

        // a chunk's tokens come out as creatures, each at a spot in that same chunk (its kind's spot,
        // not on another creature, not right by you), with what it carried - a horde together, as they're
        // all in the one chunk. Any with no room yet stay tokens, tried again in a little while.
        static void ComeOut(BlockWorld world, Vector3Int cc)
        {
            if (!tokens.TryGetValue(cc, out var list)) return;
            var taken = TakenAround(cc);
            var eye = world.ViewerPosition;
            var left = new List<Token>();
            // (out on the open land by night - a green chunk one wandered into after dark - it comes out where it is, under the sky)
            bool openByNight = IsNight && world.TryGetSurvey(cc, out var rated) && rated.viability == Forgotten.TheGreatGame.Viability.Green;
            foreach (var u in UnitsIn(list))
                foreach (var t in u)
                {
                    var k = KindOf(t.kind);
                    if (k == null || k.spot == null || k.spawn == null) { left.Add(t); continue; }
                    bool Free(Vector3 foot)
                    {
                        if ((foot - eye).sqrMagnitude < NotNearYou * NotNearYou) return false;
                        if (k.underground && !openByNight && !UnderCover(world, foot, k.size.y)) return false;
                        var b = BoxOf(k, foot);
                        b.Expand(-0.02f);
                        foreach (var o in taken) if (o.Intersects(b)) return false;
                        return true;
                    }
                    var at = k.spot(world, cc, rng, Free);
                    var go = at.HasValue ? k.spawn(at.Value, (float)rng.NextDouble() * 360f) : null;
                    if (go == null) { left.Add(t); continue; }
                    CreatureInventory.On(go).Set(t.items);
                    Wait(t.kind, -1);
                    taken.Add(BoxOf(k, at.Value));
                }
            if (left.Count == 0) { tokens.Remove(cc); dwell.Remove(cc); return; }
            list.Clear(); list.AddRange(left);
            dwell[cc] = CollectAfter - ComeOutRetry;
        }

        /// <summary>The sun's down (it's night, not dusk or dawn): slime cubes and rats go out onto the open land (green chunks) only now.</summary>
        public static bool IsNight => BlockWorld.Instance != null && BlockWorld.Instance.DayAmount < NightBelow;
        /// <summary>Night is when the day's light (BlockWorld.DayAmount, 0 - 1) is below this.</summary>
        public static float NightBelow = 0.5f;

        // under cover: all of something this tall standing here is below the land's surface as the world
        // grows it (or below the wall's top, in the wall) - in a cave or tunnel, not out in the open
        static bool UnderCover(BlockWorld world, Vector3 foot, float height)
        {
            var g = world.generator;
            if (g == null) return true;
            int x = Mathf.FloorToInt(foot.x), z = Mathf.FloorToInt(foot.z);
            int top = g.InWall(x, z) ? Mathf.Min(g.WallTopAt(x, z), g.WallPeakY) : g.HeightAt(x, z);
            return foot.y + height < top;
        }

        // ---- new creatures: as tokens, out in the awake box past what's loaded
        static readonly Dictionary<string, float> nextSeed = new Dictionary<string, float>();

        // every so often (each kind's seedEvery, give or take), while there's room under its limit
        // round you: a new token (a few together for some kinds, as a horde) in a chunk of the awake
        // box that isn't loaded - away from you - and that the kind can live in
        // A new world (2026-11-08, user: "work on the spawning for things overal" - chose "Populate new worlds"): not empty at first. For
        // its first PopulateFor seconds (or till every kind has its share), each kind short of its share round you (PopulateShare of its
        // limit - beasts PopulateBeasts, monsters PopulateMonsters, at least one) is seeded every PopulateEvery seconds instead of its
        // seedEvery - still as tokens away from you, in chunks rated for it (they're rated in the background as the world opens up, so it
        // fills in over the first minute or two), still under its limit. A saved world isn't populated again.
        static bool populating; static float populateUntil = -1f;
        public const float PopulateFor = 180f, PopulateEvery = 2f, PopulateBeasts = 0.75f, PopulateMonsters = 0.5f;
        static int PopulateShare(Kind k) => Mathf.Max(1, Mathf.CeilToInt(k.limit * (k.group == Group.Monster ? PopulateMonsters : PopulateBeasts)));
        /// <summary>Is a new world still being filled in round you?</summary>
        public static bool Populating => populating;

        // A wave a night (2026-11-08 18:42, user: "Ok lets limt spawns to a wave a day"): past a new world's filling-in, nothing new is
        // seeded as the day goes by. Once a day, as night falls (the day's light dropping below NightBelow), a wave comes: every kind
        // short of its limit round you gets new tokens up to it (no more than its waveMax: the bear and the spider one each), in its
        // usual hordes, all at once - still out of sight, in chunks rated for it, beginning in the caves for the underground kinds.
        // So the dark brings them; by day what's about is only what's left. lastWaveDay keeps it to one a day (not saved: a world
        // loaded by night waits for the next nightfall).
        static int lastWaveDay = int.MinValue; static bool wasNight = true;
        /// <summary>The day the last wave came (int.MinValue: none yet this session), and how many came in it.</summary>
        public static int LastWaveDay => lastWaveDay;
        public static int LastWaveCount { get; private set; }
        static void Wave(BlockWorld world)
        {
            bool night = IsNight, falling = night && !wasNight;
            wasNight = night;
            if (!falling || world.dayCount == lastWaveDay) return;
            lastWaveDay = world.dayCount;
            int made = 0;
            foreach (var k in Kinds)
            {
                if (k.livesIn == null || k.seedEvery <= 0f || Held(k)) continue;
                int room = k.limit - NearCount(k.id);
                if (k.waveMax > 0) room = Mathf.Min(room, k.waveMax);
                for (int tries = 0; room > 0 && tries < 24; tries++)
                {
                    var cc = SeedChunk(world, k);
                    if (!cc.HasValue) continue;
                    int n = k.seedMax > 1 && UnityEngine.Random.value < 0.35f ? UnityEngine.Random.Range(2, k.seedMax + 1) : 1;
                    n = Mathf.Min(n, room);
                    MakeWorldRoom(k.id, n);
                    int group = n > 1 ? nextGroup++ : 0;
                    for (int i = 0; i < n; i++) AddToken(cc.Value, k.id, null, group);
                    room -= n; made += n;
                }
            }
            LastWaveCount = made;
        }

        static void Seed(BlockWorld world)
        {
            if (MainMenu.IsOpen || LoadingScreen.Covering) return;   // (not behind the title)
            if (populating)
            {
                if (populateUntil < 0f) populateUntil = WorldClock.Now + PopulateFor;
                bool short8 = false;
                foreach (var k in Kinds) if (k.seedEvery > 0f && k.livesIn != null && !Held(k) && NearCount(k.id) < PopulateShare(k)) short8 = true;
                if (!short8 || WorldClock.Now >= populateUntil) populating = false;
            }
            Wave(world);
            if (!populating) return;   // (past a new world's filling-in, new ones come only in the night's wave)
            foreach (var k in Kinds)
            {
                if (k.seedEvery <= 0f || k.livesIn == null || Held(k)) continue;
                bool filling = populating && NearCount(k.id) < PopulateShare(k);
                if (!filling) continue;
                float every = filling ? PopulateEvery : k.seedEvery;
                if (!nextSeed.TryGetValue(k.id, out var when)) { nextSeed[k.id] = WorldClock.Now + every * 0.5f; continue; }
                if (filling && when > WorldClock.Now + PopulateEvery) when = nextSeed[k.id] = WorldClock.Now + PopulateEvery * UnityEngine.Random.Range(0.5f, 1.5f);
                if (WorldClock.Now < when) continue;
                nextSeed[k.id] = WorldClock.Now + every * UnityEngine.Random.Range(0.7f, 1.3f);
                if (!Room(k.id)) continue;
                var cc = SeedChunk(world, k);
                if (!cc.HasValue) continue;
                int n = k.seedMax > 1 && UnityEngine.Random.value < 0.35f ? UnityEngine.Random.Range(2, k.seedMax + 1) : 1;
                n = Mathf.Min(n, Mathf.Max(1, (filling ? PopulateShare(k) : k.limit) - NearCount(k.id)));
                int group = n > 1 ? nextGroup++ : 0;
                for (int i = 0; i < n; i++) AddToken(cc.Value, k.id, null, group);
            }
        }

        // a chunk for a new one of this kind: in the awake box, not loaded, rated for it to live in (or none)
        static Vector3Int? SeedChunk(BlockWorld world, Kind k)
        {
            int h = world.AwakeHalfSize, lo = world.AwakeMinLayer, hi = world.AwakeMaxLayer;
            var c = world.AwakeCenter;
            if (hi < lo) return null;
            for (int attempt = 0; attempt < 48; attempt++)
            {
                var cc = new Vector3Int(c.x + UnityEngine.Random.Range(-h, h + 1), UnityEngine.Random.Range(lo, hi + 1), c.y + UnityEngine.Random.Range(-h, h + 1));
                if (world.IsChunkLoaded(cc)) continue;   // (away from you: out past what's loaded)
                if (!world.TryGetSurvey(cc, out var s) || !k.livesIn(s)) continue;
                if (k.underground && s.viability != Forgotten.TheGreatGame.Viability.Blue) continue;   // (new ones begin in the caves, even by night)
                return cc;
            }
            return null;
        }

        // ---- where in a chunk one could be put down

        // a slime cube: on the ground, with room for all of it, not in liquid
        static Vector3? SlimeSpot(BlockWorld world, Vector3Int cc, System.Random rng, Func<Vector3, bool> free)
        {
            var o = cc * Chunk.Size;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                int x = o.x + 1 + rng.Next(Chunk.Size - 1), z = o.z + 1 + rng.Next(Chunk.Size - 1);   // (its foot: the corner its 2x2 sits round)
                for (int y = o.y + Chunk.Size - 1; y >= o.y; y--)
                {
                    var foot = new Vector3(x, y, z);
                    if (!PaleSlime.RoomAt(world, foot) || !free(foot)) continue;
                    bool ground = false, wet = false;
                    for (int dx = -1; dx <= 0; dx++)
                        for (int dz = -1; dz <= 0; dz++)
                        {
                            var c = new Vector3Int(x + dx, y, z + dz);
                            if (world.IsGround(c + Vector3Int.down) && !world.IsLiquid(c + Vector3Int.down)) ground = true;   // (not on a stalagmite - 2026-11-12)
                            if (world.IsLiquid(c)) wet = true;
                        }
                    if (ground && !wet) return foot;
                }
            }
            return null;
        }

        // a beast of the open land: - the top of the ground under the open sky, with room for it (two blocks for a cow
        // or a sheep), dry, not in the wall
        static Vector3? BeastSpot(BlockWorld world, Species sp, Vector3Int cc, System.Random rng, Func<Vector3, bool> free)
        {
            var o = cc * Chunk.Size;
            var g = world.generator;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                int x = o.x + 1 + rng.Next(Chunk.Size - 2), z = o.z + 1 + rng.Next(Chunk.Size - 2);
                if (g != null && g.InWall(x, z)) continue;
                for (int y = o.y + Chunk.Size - 1; y >= o.y; y--)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c) || world.IsLiquid(c)) continue;
                    if (!world.IsGround(c + Vector3Int.down)) continue;   // (not on a stalagmite - 2026-11-12)
                    var under = world.GetBlockType(c + Vector3Int.down);   // (not up in a tree: on through its leaves and trunk to the ground)
                    if (under != null && (under.seeThrough || (under.id != null && (under.id.Contains("log") || under.id.Contains("leaves"))))) continue;
                    if (!Beast.StandAt(world, sp, new Vector3(x + 0.5f, y, z + 0.5f), out var feet)) break;
                    if (BlockWorld.ChunkOf(Vector3Int.FloorToInt(feet + Vector3.up * 0.1f)) != cc) break;
                    if (Chunk.SkyAtWorld(world, x, y, z) < 200) break;   // (under cover: not for it)
                    if (!free(feet)) break;
                    return feet;
                }
            }
            return null;
        }

        // a bear: a dark place with room for it - two blocks high where it stands, and the blocks before and behind it (or to
        // each side) open too, for its length - the darkest of a few such (its den)
        static Vector3? BearSpot(BlockWorld world, Vector3Int cc, System.Random rng, Func<Vector3, bool> free)
        {
            var o = cc * Chunk.Size;
            Vector3? best = null; int bestSky = int.MaxValue;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                int x = o.x + 1 + rng.Next(Chunk.Size - 2), z = o.z + 1 + rng.Next(Chunk.Size - 2);
                for (int y = o.y + Chunk.Size - 1; y >= o.y; y--)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c) || world.IsLiquid(c) || !world.IsGround(c + Vector3Int.down)) continue;   // (not on a stalagmite - 2026-11-12)
                    if (!Beast.StandAt(world, Species.Bear, new Vector3(x + 0.5f, y, z + 0.5f), out var feet)) continue;
                    if (BlockWorld.ChunkOf(Vector3Int.FloorToInt(feet + Vector3.up * 0.1f)) != cc) continue;
                    var cf = Vector3Int.FloorToInt(feet + Vector3.up * 0.05f);
                    // (room for its length along one way or the other: two blocks out each side of it, three high - it's twice as big since
                    // 2026-11-05)
                    bool Open3(Vector3Int a) => !world.IsSolid(a) && !world.IsLiquid(a) && !world.IsSolid(a + Vector3Int.up) && !world.IsSolid(a + Vector3Int.up * 2);
                    bool Along(Vector3Int d) => Open3(cf + d) && Open3(cf - d) && Open3(cf + d * 2) && Open3(cf - d * 2);
                    if (!Along(Vector3Int.forward) && !Along(Vector3Int.right)) continue;
                    if (!free(feet)) continue;   // (not here - a cave lower down, maybe)
                    int sky = Chunk.SkyAtWorld(world, x, y, z);
                    if (sky < bestSky) { bestSky = sky; best = feet; }
                    break;
                }
            }
            return best;
        }

        // a spider: deep (SpiderDeep blocks under the land's surface at least), with room for it - two blocks high where it stands and one
        // out every way, for its legs (2 x 2 since 17:18) - the darkest of a few such places
        public static int SpiderDeep = 16;   // (was 20 - retuned 2026-11-08: met a little higher in the caves)
        static Vector3? SpiderSpot(BlockWorld world, Vector3Int cc, System.Random rng, Func<Vector3, bool> free)
        {
            var o = cc * Chunk.Size;
            var g = world.generator;
            Vector3? best = null; int bestSky = int.MaxValue;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                int x = o.x + 2 + rng.Next(Chunk.Size - 4), z = o.z + 2 + rng.Next(Chunk.Size - 4);
                int surface = g != null ? g.HeightAt(x, z) : int.MaxValue;
                for (int y = o.y + Chunk.Size - 1; y >= o.y; y--)
                {
                    if (y > surface - SpiderDeep) continue;   // (not deep enough yet)
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c) || world.IsLiquid(c) || !world.IsGround(c + Vector3Int.down)) continue;   // (not on a stalagmite - 2026-11-12)
                    if (!Beast.StandAt(world, Species.Spider, new Vector3(x + 0.5f, y, z + 0.5f), out var feet)) continue;
                    if (BlockWorld.ChunkOf(Vector3Int.FloorToInt(feet + Vector3.up * 0.1f)) != cc) continue;
                    var cf = Vector3Int.FloorToInt(feet + Vector3.up * 0.05f);
                    bool Open3(Vector3Int a) => !world.IsSolid(a) && !world.IsLiquid(a) && !world.IsSolid(a + Vector3Int.up);
                    bool roomy = true;
                    for (int dx = -1; dx <= 1 && roomy; dx++) for (int dz = -1; dz <= 1 && roomy; dz++) if (!Open3(cf + new Vector3Int(dx, 0, dz))) roomy = false;
                    if (!roomy) continue;
                    if (!free(feet)) continue;
                    int sky = Chunk.SkyAtWorld(world, x, y, z);
                    if (sky < bestSky) { bestSky = sky; best = feet; }
                    break;
                }
            }
            return best;
        }

        // a rat: anywhere it can stand - the darkest of a few such places (they keep to the tunnels)
        static Vector3? RatSpot(BlockWorld world, Vector3Int cc, System.Random rng, Func<Vector3, bool> free)
        {
            var o = cc * Chunk.Size;
            Vector3? best = null; int bestSky = int.MaxValue;
            for (int attempt = 0; attempt < 24; attempt++)
            {
                int x = o.x + rng.Next(Chunk.Size), z = o.z + rng.Next(Chunk.Size);
                for (int y = o.y + Chunk.Size - 1; y >= o.y; y--)
                {
                    var c = new Vector3Int(x, y, z);
                    if (world.IsSolid(c) || world.IsLiquid(c) || !world.IsGround(c + Vector3Int.down)) continue;   // (not on a stalagmite - 2026-11-12)
                    if (!Rat.StandAt(world, new Vector3(x + 0.5f, y, z + 0.5f), out var feet)) continue;
                    if (BlockWorld.ChunkOf(Vector3Int.FloorToInt(feet + Vector3.up * 0.1f)) != cc) continue;
                    if (!free(feet)) break;   // (another's there: try somewhere else)
                    int sky = Chunk.SkyAtWorld(world, x, y, z);
                    if (sky < bestSky) { bestSky = sky; best = feet; }
                    break;
                }
            }
            return best;
        }

        /// <summary>Every creature and token, kept with a saved world.</summary>
        public static void KeepAll(WorldSave save)
        {
            save.hasCreatures = true;
            save.creatures.Clear();
            save.creatureTokens.Clear();
            List<CreatureToken> dyingCorpses = null;
            foreach (var k in Kinds)
                foreach (var t in k.living())
                    if (t.gameObject.activeInHierarchy)
                    {
                        if (Dying(t))
                        {
                            // (burning, or sinking down dead: kept as its corpse, to be laid down when the world opens)
                            if (k.corpse != null) (dyingCorpses ??= new List<CreatureToken>()).Add(new CreatureToken { chunk = ChunkAt(t.position), kind = k.id });
                            continue;
                        }
                        var items = t.TryGetComponent<CreatureInventory>(out var inv) ? inv.Snapshot() : null;
                        save.creatures.Add(new KeptCreature { kind = k.id, at = t.position, yaw = t.TryGetComponent<Rat>(out var keptRat) ? keptRat.Yaw : t.TryGetComponent<Beast>(out var keptAnimal) ? keptAnimal.Yaw : t.eulerAngles.y, items = CreatureInventory.ToKept(items) });
                    }
            // dead rats lying about, just where they lie
            foreach (var r in Rat.Corpses)
                if (r != null && r.gameObject.activeInHierarchy)
                    save.creatures.Add(new KeptCreature { kind = Rat.CorpseKind, at = r.transform.position, yaw = r.KeptYaw, items = new List<WorldSave.KeptItem>() });
            foreach (var a in Beast.Dead)
                if (a != null && a.gameObject.activeInHierarchy && a.CorpseKind != null)
                    save.creatures.Add(new KeptCreature { kind = a.CorpseKind, at = a.transform.position, yaw = a.Yaw, items = new List<WorldSave.KeptItem>() });
            foreach (var list in placed.Values)
                foreach (var (c, items) in list) { var kc = c; kc.items = CreatureInventory.ToKept(items); save.creatures.Add(kc); }
            foreach (var kv in tokens)
                foreach (var t in kv.Value)
                    save.creatureTokens.Add(new CreatureToken { chunk = kv.Key, kind = t.kind, items = CreatureInventory.ToKept(t.items), group = t.group });
            // the dead lying in chunks that aren't loaded, waiting to be laid down as corpses
            save.corpseTokens.Clear();
            foreach (var kv in corpses)
                foreach (var kind in kv.Value)
                    save.corpseTokens.Add(new CreatureToken { chunk = kv.Key, kind = kind });
            if (dyingCorpses != null) save.corpseTokens.AddRange(dyingCorpses);
            // the ones you'd gathered up and not yet brought in: kept as tokens in the chunk you're in
            var world = BlockWorld.Instance;
            var here = world != null ? ChunkAt(world.ViewerPosition) : Vector3Int.zero;
            foreach (var t in collected)
                save.creatureTokens.Add(new CreatureToken { chunk = here, kind = t.kind, items = CreatureInventory.ToKept(t.items), group = t.group });
        }
    }
}
