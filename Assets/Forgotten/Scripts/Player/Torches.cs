using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Test torches: small blocky torches stuck to block faces, each with a warm,
    /// flickering point light that casts hard shadows. Also provides the light carried
    /// in your hand while the torch tool is selected (shadowed too).
    /// Torch light on blocks follows the same pixel rule as the sun: the block shader
    /// lights, shadows and fades every light once per texel (32x32 per block face).
    /// Shadows are the expensive part (each shadowed torch redraws the world 6 times a
    /// frame), so only the torches nearest you cast them; the rest just light.
    /// </summary>
    public class Torches : MonoBehaviour
    {
        public Color lightColor = new Color(1f, 0.7f, 0.4f);
        public float placedRange = 10f;
        public float placedIntensity = 2.2f;
        public float heldRange = 8f;
        public float heldIntensity = 1.5f;
        [Tooltip("Only this many placed torches cast shadows: the nearest ones whose light reaches what you can see. Each one costs about 6 extra world redraws a frame.")]
        [Min(0)] public int shadowedTorches = 4;   // (12 until 2026-10-26, user: "see if it could be better" - and only ones lighting the view now)
        [Tooltip("Seconds a torch's shadow takes to fade in or out as it joins or leaves the nearest few.")]
        [Min(0.01f)] public float shadowFadeSeconds = 0.6f;

        class Torch
        {
            public GameObject go;
            public Light light;
            public Vector3Int support;  // the block it's stuck to
            public Vector3Int normal;   // which way it faces out from that block
            public bool lit;            // false: put out (no flame, no light)
            public bool fresh;          // not lit yet: never burnt (unlit, clean wrap)
            public float burnt;         // seconds it's been lit (BurnSeconds and it's burnt down - 2026-11-03 20:32)
            public int tomorrowDay = -1; // lit in the grace before midnight (its last three hours since 2026-11-04 20:40): the world day it's a torch of, not put out the midnight it starts (InGrace - 2026-11-04 01:06, user: "lets out a grace period right befor for 12 so they count as a tomorrow torch and wont be put out till that night")
            public bool onceOut;        // it's been put out before (OnceOut - 2026-11-04 00:58, user: "ok lets make it so a put out torch that has me relit turns in to a burnt out torch next time time it put out by the day cycle")
            public int handle;          // the stick it was made with (Durability.Handle: 0 a fallen stick, 1 crude, 2 crude birch, 3 a bone - 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to")
            public bool down;           // burnt down, left where it was: a stub that won't light again (2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod")
            public byte Kind => lit ? TorchChange.Lit : fresh ? TorchChange.Fresh : down ? TorchChange.Burnt : TorchChange.PutOut;
            public bool wantShadow;     // one of the nearest few
            public float shadow;        // how strong its shadow is now, 0..1 (fading towards wantShadow)
            public float sky = -1f;     // the sky its wood was last given (-1: not yet)
        }

        readonly Dictionary<Vector3Int, Torch> placed = new Dictionary<Vector3Int, Torch>();

        /// <summary>The torches of the world being played (there's one set).</summary>
        public static Torches Instance { get; private set; }
        void Awake() { Instance = this; Toll.Tolled += Midnight; }   // (at each toll every torch goes out, or burns down - Toll)
        void OnDestroy() { Toll.Tolled -= Midnight; if (Instance == this) Instance = null; }

        void Start()
        {
            // a kept world's torches go back up
            var kept = WorldSave.Pending;
            if (kept != null && kept.torches.Count > 0)
            {
                foreach (var t in kept.torches) Apply(t);
                kept.torches.Clear();
            }
        }

        // ---- the torch's hit box: what you aim at to take it down, light it or put it out. A box
        // round the stick and head (and the foot of the flame), in the torch's own space, so on a
        // wall it leans out with it.
        public static readonly Vector3 HitCenter = new Vector3(0f, 0.2f, 0f), HitHalf = new Vector3(0.065f, 0.2f, 0.065f);

        /// <summary>The nearest torch the ray hits within maxDist (its cell, and how far along the ray).</summary>
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out float dist)
        {
            cell = default; dist = maxDist;
            bool found = false;
            foreach (var kv in placed)
            {
                var tr = kv.Value.go.transform;
                Vector3 o = tr.InverseTransformPoint(origin), d = tr.InverseTransformDirection(dir);
                if (RayBox(o, d, HitCenter - HitHalf, HitCenter + HitHalf, out float t) && t < dist)
                {
                    dist = t; cell = kv.Key; found = true;
                }
            }
            return found;
        }

        /// <summary>Where a torch's hit box is (its middle, its turn), and which way it faces out.</summary>
        public bool TryGetTorch(Vector3Int cell, out Vector3 center, out Quaternion rotation, out Vector3Int normal)
        {
            center = default; rotation = Quaternion.identity; normal = default;
            if (!placed.TryGetValue(cell, out var t)) return false;
            var tr = t.go.transform;
            center = tr.TransformPoint(HitCenter); rotation = tr.rotation; normal = t.normal;
            return true;
        }

        /// <summary>Where a ray first enters a box (t along the ray, 0 if it starts inside); false if it misses.</summary>
        public static bool RayBox(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float t)
        {
            float t0 = 0f, t1 = float.PositiveInfinity;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(d[a]) < 1e-8f)
                {
                    if (o[a] < min[a] || o[a] > max[a]) { t = 0f; return false; }
                    continue;
                }
                float inv = 1f / d[a];
                float n = (min[a] - o[a]) * inv, f = (max[a] - o[a]) * inv;
                if (n > f) { var s = n; n = f; f = s; }
                t0 = Mathf.Max(t0, n); t1 = Mathf.Min(t1, f);
                if (t0 > t1) { t = 0f; return false; }
            }
            t = t0;
            return true;
        }

        /// <summary>Every torch, as changes that would put them all back up.</summary>
        public void Snapshot(List<TorchChange> into)
        {
            foreach (var kv in placed)
                into.Add(new TorchChange { cell = kv.Key, normal = kv.Value.normal, kind = (byte)(kv.Value.Kind | HandleBits(kv.Value.handle) | (kv.Value.onceOut ? OnceOut : 0) | (IsTomorrows(kv.Value) ? Tomorrow : 0)) });   // (and put out before, bit 6; lit in the grace, bit 7 - kept, it went out at the very next toll, 2026-11-04)   // (its stick in the kind's high bits - 2026-10-30 03:28)
        }

        /// <summary>Makes a torch match a change (from a kept world, or sent by the host).</summary>
        public void Apply(TorchChange c)
        {
            // (the kind's low bits what it is; bits 4 - 5 the stick it was made with - 2026-10-30 03:28; a kept world from before has 0, a fallen stick)
            byte kind = (byte)(c.kind & 0x07); int handle = HandleOfBits(c.kind); bool onceOut = (c.kind & OnceOut) != 0;   // (bit 6: put out before)
            bool tomorrows = (c.kind & Tomorrow) != 0;   // (bit 7: lit in the grace before the coming toll - it isn't put out by it)
            if (kind == TorchChange.Removed) { Remove(c.cell); return; }
            bool lit = kind == TorchChange.Lit, fresh = kind == TorchChange.Fresh, down = kind == TorchChange.Burnt;
            if (placed.TryGetValue(c.cell, out var t))
            {
                if (t.normal == c.normal && t.Kind == kind && t.handle == handle) { t.onceOut = onceOut; if (tomorrows) t.tomorrowDay = Toll.Day + 1; return; }
                Destroy(t.go); placed.Remove(c.cell);
            }
            Place(c.cell, c.normal, lit, fresh, handle, onceOut, down);
            if (tomorrows && placed.TryGetValue(c.cell, out var now)) now.tomorrowDay = Toll.Day + 1;
        }

        // hosting: tell everyone else
        static void Tell(Vector3Int cell, Vector3Int normal, byte kind) =>
            WorldNet.TorchChanged?.Invoke(new TorchChange { cell = cell, normal = normal, kind = kind });
        readonly List<Vector3Int> toRemove = new List<Vector3Int>();
        Light held;

        public bool Has(Vector3Int cell) => placed.ContainsKey(cell);
        /// <summary>The warmth of the lit torches round p (BodyHeat, 2026-10-29): up to 1 step each, out to 3 blocks (BodyHeat's 21 steps since 15:55; 5 degrees before).</summary>
        public float WarmthAt(Vector3 p)
        {
            float w = 0f;
            foreach (var kv in placed)
            {
                if (!kv.Value.lit) continue;
                Vector3 c = (Vector3)kv.Key + new Vector3(0.5f, 0.5f, 0.5f);
                if ((c - p).sqrMagnitude >= 9f) continue;
                w += 1f * BodyHeat.Falloff(Vector3.Distance(c, p), 3f);
            }
            return w;
        }
        /// <summary>Adds <paramref name="each"/> for every lit one to the chunk it's in (ChunkHeat: fires warm their chunk over time).</summary>
        public void AddLitByChunk(Dictionary<Vector3Int, float> into, float each)
        {
            foreach (var kv in placed)
            {
                if (!kv.Value.lit) continue;
                var cc = new Vector3Int(kv.Key.x >> Chunk.Shift, kv.Key.y >> Chunk.Shift, kv.Key.z >> Chunk.Shift);
                into.TryGetValue(cc, out float had);
                into[cc] = had + each;
            }
        }
        /// <summary>Is there a lit torch in this cell?</summary>
        public bool IsLit(Vector3Int cell) => placed.TryGetValue(cell, out var t) && t.lit;
        /// <summary>The torch in this cell, as a TorchChange kind (Removed if there's none).</summary>
        public byte KindAt(Vector3Int cell) => placed.TryGetValue(cell, out var t) ? t.Kind : TorchChange.Removed;
        /// <summary>The stick the torch in this cell was made with (Durability.Handle; 0 if there's none) - 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to".</summary>
        public int HandleAt(Vector3Int cell) => placed.TryGetValue(cell, out var t) ? t.handle : 0;
        /// <summary>
        /// A torch put out once - by the pack, by hand, by midnight - and lit again burns down the next midnight instead of going out
        /// (2026-11-04 00:58, user: "ok lets make it so a put out torch that has me relit turns in to a burnt out torch next time time it put out by the day cycle"): a lit torch item relit from put out carries this bit in its ItemStack.uses (over its stick's bits 4 - 5; a
        /// put-out one doesn't, so they stack as before); a placed one its onceOut (set once it's put out, kept lit again; the same bit in a
        /// TorchChange's kind, so it goes with it saved, sent, taken down and put back up).
        /// </summary>
        public const byte OnceOut = 0x40;
        /// <summary>
        /// The grace before midnight (2026-11-04 01:06, user: "lets out a grace period right befor for 12 so they count as a tomorrow torch and wont be put out till that night"): a torch lit - or put up lit - in the last hour of the day (GraceDays of it: under
        /// 4 minutes of a 90-minute day) is a torch of tomorrow, and the midnight that comes next passes it by; it goes out (or, relit, burns
        /// down) the midnight after. A carried one has this bit in its ItemStack.uses (over OnceOut and its stick's bits); a placed one keeps
        /// the day it's for (tomorrowDay).
        /// </summary>
        public const byte Tomorrow = 0x80;
        /// <summary>How much of the day the grace is: its last three hours (since 2026-11-04 20:40).</summary>
        public const float GraceDays = Toll.GraceDays;   // (the Toll's grace - 2026-11-04 17:39)
        /// <summary>Is it the grace before midnight now (with the day and night cycle on)?</summary>
        public static bool InGrace => Toll.InGrace;
        /// <summary>Is the torch in this cell a torch of tomorrow (lit in the grace before the midnight still to come)?</summary>
        static bool IsTomorrows(Torch t) { var w = BlockWorld.Instance; return w != null && t.lit && t.tomorrowDay == w.dayCount + 1; }
        public bool TomorrowAt(Vector3Int cell) { var w = BlockWorld.Instance; return w != null && placed.TryGetValue(cell, out var t) && t.lit && t.tomorrowDay == w.dayCount + 1; }
        /// <summary>Has the torch in this cell been put out before (OnceOut)?</summary>
        public bool OnceOutAt(Vector3Int cell) => placed.TryGetValue(cell, out var t) && t.onceOut;

        /// <summary>Lights or puts out the torch in this cell (rebuilding it). False if there's none, or it already is.</summary>
        public bool SetLit(Vector3Int cell, bool lit)
        {
            if (!placed.TryGetValue(cell, out var t) || t.lit == lit || t.down) return false;   // (putting out one not lit yet: nothing to do; a burnt-down one won't light)
            var normal = t.normal; int handle = t.handle; float burnt = t.burnt;
            bool onceOut = t.onceOut || (t.lit && !lit);   // (put out: marked - OnceOut)
            Destroy(t.go);
            placed.Remove(cell);
            bool ok = Place(cell, normal, lit, false, handle, onceOut);   // (its stick kept)
            if (ok && placed.TryGetValue(cell, out var nt)) nt.burnt = burnt;   // (and how long it's burnt - 2026-11-03)
            return ok;
        }

        // ---- torches burn down (2026-11-03 20:32, user: "lets make burnt short sticks"; chose: a torch burnt all the way down leaves one): a
        // torch lit for BurnSeconds in all - placed (counted by the host) or carried (Inventory, kept in its wear) - is burnt down: a placed one
        // is left where it was, burnt down (BurnDown, since 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod"; it fell as the item till then), a carried one becomes one (BurntLeft: on its own stick - 2026-11-04, user: "lets just make it a burnt down tourch"). How
        // long a placed one has burnt goes with it taken down and put back (BurntAt, SetBurnt), lit and put out; a kept world's start again.
        /// <summary>Seconds a torch burns, lit, before it's burnt down: a third of the day - 8 of its hours (30 minutes of a 90-minute day). It was 10
        /// minutes (under 3 of the day's hours) till 2026-11-27 23:53 (user: "ok when i speed up time torches go out befor midnight"): one lit at
        /// sunset burnt down by about 8:40, long before the midnight toll puts every torch out. Now one lit any time from 4 in the afternoon lasts to
        /// midnight, and one lit in the grace before it (tomorrow's - Toll) lasts into the morning. Kept with the day's length if that's changed.</summary>
        /// <summary>Do lit torches burn down on a timer (BurnSeconds)? No, since 2026-11-27 23:55 (user: "lets have midnight put them out not a timer"):
        /// a lit torch burns till the midnight toll puts it out - or, one relit, burns it down (Midnight) - however long that is. Set true to bring
        /// the timer back (placed: BurnPlaced; carried: Inventory.BurnLitPlanks).</summary>
        public static readonly bool BurnsDown = false;   // (readonly, not const: no unreachable-code warnings where it's read)
        public static int BurnSeconds
        {
            get
            {
                var w = BlockWorld.Instance;
                float day = w != null ? w.dayAndNightMinutes * 60f : 5400f;
                return Mathf.Clamp(Mathf.RoundToInt(day / 3f), 60, 60000);   // (a carried torch keeps its seconds lit in its wear, a ushort)
            }
        }
        /// <summary>What a torch burnt down leaves: a Burnt Down Torch, on the stick it was made with (Durability.Handle).</summary>
        public static ItemStack BurntLeft(int handle) { var b = ItemStack.Of(ItemKind.BurntTorch, 1); b.uses = (byte)Durability.HandleUses(handle); return b; }
        /// <summary>A placed torch's stick in its change's kind byte (2026-11-28): bits 4 - 5 its Handle, or bit 3 for a fallen birch stick's bark (handle
        /// look 4 - Durability.HandleLook); the low three bits what it is (TorchChange).</summary>
        public static int HandleBits(int handle) => handle == 4 ? 0x08 : (handle & 3) << 4;
        /// <summary>The stick back out of a change's kind byte (HandleBits).</summary>
        public static int HandleOfBits(int kind) => (kind & 0x08) != 0 ? 4 : (kind >> 4) & 3;
        /// <summary>The torch in this cell burns down where it is: a Burnt Down Torch left on its wall or floor (a placed one, taken down
        /// as the item) - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod"; it fell as the item till then. False if there's none.</summary>
        public bool BurnDown(Vector3Int cell)
        {
            if (!placed.TryGetValue(cell, out var t)) return false;
            var normal = t.normal; int handle = t.handle;
            Destroy(t.go);
            placed.Remove(cell);
            return Place(cell, normal, false, false, handle, true, true);
        }
        /// <summary>Seconds the torch in this cell has burnt (0 if there's none).</summary>
        public float BurntAt(Vector3Int cell) => placed.TryGetValue(cell, out var t) ? t.burnt : 0f;
        public void SetBurnt(Vector3Int cell, float seconds) { if (placed.TryGetValue(cell, out var t)) t.burnt = Mathf.Clamp(seconds, 0f, BurnSeconds); }
        float burnTick;
        readonly List<Vector3Int> burntDown = new List<Vector3Int>();
        void BurnPlaced()
        {
            burnTick += WorldClock.Delta;   // (faster with time sped up - 2026-11-07, WorldClock)
            if (burnTick < 1f) return;
            float secs = burnTick; burnTick = 0f;
            if (WorldNet.IsClient) return;   // (the host's: what it does is sent on)
            burntDown.Clear();
            if (!BurnsDown) return;   // (no timer: only midnight puts torches out - 2026-11-27 23:55)
            foreach (var kv in placed)
            {
                if (!kv.Value.lit) continue;
                kv.Value.burnt += secs;
                if (kv.Value.burnt >= BurnSeconds) burntDown.Add(kv.Key);
            }
            foreach (var c in burntDown) BurnDown(c);   // (left where it was, burnt down - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod")
        }

        /// <summary>Puts a torch in an air cell, stuck to the face of the block behind it (lit, or put out).</summary>
        /// fresh: (unlit) one that's never been lit - clean, not burnt.
        /// handle: the stick it was made with (Durability.Handle - 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to").
        /// onceOut: it's been put out before (OnceOut).
        /// down: burnt down (TorchModel's burnt torch, never lit again - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod").
        public bool Place(Vector3Int cell, Vector3Int faceNormal, bool lit = true, bool fresh = false, int handle = 0, bool onceOut = false, bool down = false)
        {
            if (placed.ContainsKey(cell) || faceNormal.y < 0) return false; // no torches on ceilings
            var support = cell - faceNormal;

            var go = new GameObject($"Torch {cell.x},{cell.y},{cell.z}");
            go.transform.SetParent(transform, false);
            if (faceNormal.y > 0)
            {
                // standing on top of a block
                go.transform.position = new Vector3(cell.x + 0.5f, cell.y, cell.z + 0.5f);
            }
            else
            {
                // leaning out from a wall
                Vector3 n = faceNormal;
                go.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.04f, cell.z + 0.5f) - n * 0.495f;   // (its foot set into the stone a little)
                go.transform.rotation = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, n));
            }

            // small, and all in the lower half of the block
            var world = BlockWorld.Instance;
            float sky = world != null ? Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f : 1f;
            if (down) { lit = false; fresh = false; }
            fresh = fresh && !lit;
            onceOut = !fresh && (onceOut || !lit);   // (one put out has been put out: lit again, relit)
            handle = Mathf.Clamp(handle, 0, 4);
            byte was = (byte)(onceOut ? OnceOut : 0);
            var flame = TorchModel.Build(go.transform, sky, lit, fresh, handle, down);
            if (!lit)
            {
                // put out (charred) or not lit yet (clean): no flame and no light
                placed[cell] = new Torch { go = go, light = null, support = support, normal = faceNormal, lit = false, fresh = fresh, handle = handle, onceOut = onceOut, down = down };
                Tell(cell, faceNormal, (byte)((fresh ? TorchChange.Fresh : down ? TorchChange.Burnt : TorchChange.PutOut) | HandleBits(handle) | was));
                return true;
            }

            var lgo = new GameObject("Light");
            lgo.transform.SetParent(go.transform, false);
            lgo.transform.localPosition = new Vector3(0, 0.42f, 0);
            var l = lgo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = lightColor;
            l.range = placedRange;
            l.intensity = placedIntensity;
            l.shadows = LightShadows.None;   // (fades in if it's one of the nearest: see Update)
            l.shadowStrength = 0f;
            l.shadowNearPlane = 0.1f;
            var f = lgo.AddComponent<TorchFlicker>();
            f.flame = flame;

            placed[cell] = new Torch { go = go, light = l, support = support, normal = faceNormal, lit = true, handle = handle, onceOut = onceOut, tomorrowDay = InGrace ? Toll.BelongsTo : -1 };   // (lit in the grace: tomorrow's)
            nextShadowPick = 0f; // re-pick which torches get shadows now
            Tell(cell, faceNormal, (byte)(TorchChange.Lit | HandleBits(handle) | was));
            return true;
        }

        public bool Remove(Vector3Int cell)
        {
            if (!placed.TryGetValue(cell, out var t)) return false;
            Destroy(t.go);
            placed.Remove(cell);
            Tell(cell, t.normal, TorchChange.Removed);
            return true;
        }

        /// <summary>Torches whose block is gone fall away (what each one was goes in fell, if given).</summary>
        public void RemoveUnsupported(BlockWorld world, List<byte> fell = null)
        {
            toRemove.Clear();
            foreach (var kv in placed)
                if (!world.HasBlock(kv.Value.support) || world.HasBlock(kv.Key))
                    toRemove.Add(kv.Key);
            foreach (var c in toRemove) { if (fell != null) fell.Add((byte)(KindAt(c) | HandleBits(HandleAt(c)) | (OnceOutAt(c) ? OnceOut : 0))); Remove(c); }   // (what it was, its stick in the high bits - 2026-10-30 03:28)
            // the blocks round them changed: how much sky each one sees may have too
            // (only the ones whose sky did change are painted again: 2026-10-26, it was every torch in the world on every break)
            foreach (var kv in placed)
            {
                float sky = Chunk.SkyAtWorld(world, kv.Key.x, kv.Key.y, kv.Key.z) / 255f;
                if (Mathf.Abs(sky - kv.Value.sky) < 0.002f || kv.Value.go == null) continue;
                kv.Value.sky = sky;
                TorchModel.SetSky(kv.Value.go.transform, sky);
            }
        }

        float nextShadowPick;
        readonly List<Torch> byDistance = new List<Torch>();
        readonly Plane[] viewPlanes = new Plane[6];

        // ---- every torch goes out at the Toll (midnight - 2026-11-03 20:28, user: "ok lets make it so all torches go out at the end of a day 12pm
        // night"; the Toll since 2026-11-04 17:39, which rings it: Toll.Tolled): every lit torch on the world is put out (by the host - the change
        // is sent on as any is) and every lit torch you carry - hotbar, pack, hands, worn, the cursor, packed inside things - becomes a put-out
        // one, its stick kept. The torch is the Toll's first: lit, put out at a toll, lit again, burnt down at the next.
        readonly List<Vector3Int> goingOut = new List<Vector3Int>();
        /// <summary>Puts out every lit torch - on the world (unless we're a guest: the host's are sent on) and carried. One put out before
        /// and lit again (OnceOut) burns down instead: a placed one is left burnt down where it is (BurnDown), a carried one becomes a Burnt Down Torch
        /// (2026-11-04 00:58, user: "ok lets make it so a put out torch that has me relit turns in to a burnt out torch next time time it put out by the day cycle").</summary>
        public void Midnight()
        {
            if (!WorldNet.IsClient)
            {
                goingOut.Clear();
                foreach (var kv in placed) if (kv.Value.lit && !Toll.PassesBy(kv.Value.tomorrowDay)) goingOut.Add(kv.Key);   // (not one lit in the grace before this toll: it belongs to today now - Toll)
                foreach (var c in goingOut)
                {
                    if (OnceOutAt(c))
                    {
                        BurnDown(c);   // (left burnt down where it was - 2026-11-04 20:35)
                    }
                    else SetLit(c, false);   // (marked put out once, by SetLit)
                }
            }
            var inv = Inventory.Instance;
            if (inv != null)
                inv.VisitCarried((ref ItemStack s) =>
                {
                    if (s.IsEmpty || s.kind != ItemKind.Torch) return;
                    if ((s.uses & Tomorrow) != 0) { s.uses = (byte)(s.uses & ~Tomorrow); return; }   // (lit in the grace: it's today's now - InGrace)
                    if ((s.uses & OnceOut) != 0) s = BurntLeft(Durability.HandleLook(s)).With(s.count);
                    else { s.kind = ItemKind.PutOutTorch; s.uses = (byte)(s.uses & ~(OnceOut | Tomorrow)); }   // (its stick kept; lit again, marked relit)
                });
            // (no word of it since 2026-11-29 00:10, user: "lets get rid of the message intirly")
        }

        void Update()
        {
            BurnPlaced();
            // which torches should cast shadows: the nearest few (picked a few times a second)
            var cam = Camera.main;
            if (Time.time >= nextShadowPick && cam != null)
            {
                nextShadowPick = Time.time + 0.25f;
                Vector3 p = cam.transform.position;
                byDistance.Clear();
                // (only lit ones have a shadow; and only one whose light reaches into the view - one behind you, or out past
                // the edge of the screen, lights nothing you can see, so its shadow would be drawn for nothing)
                GeometryUtility.CalculateFrustumPlanes(cam, viewPlanes);
                float reach = placedRange * 2f;
                foreach (var t in placed.Values)
                {
                    if (t.light == null) continue;
                    if (!GeometryUtility.TestPlanesAABB(viewPlanes, new Bounds(t.go.transform.position, new Vector3(reach, reach, reach)))) { t.wantShadow = false; continue; }
                    byDistance.Add(t);
                }
                byDistance.Sort((a, b) => (a.go.transform.position - p).sqrMagnitude.CompareTo((b.go.transform.position - p).sqrMagnitude));
                for (int i = 0; i < byDistance.Count; i++)
                    byDistance[i].wantShadow = i < shadowedTorches;
            }
            // and their shadows fade in and out rather than popping: the shadow's strength eases
            // towards on or off, and the shadow is only switched off once it has fully faded
            float step = Time.deltaTime / shadowFadeSeconds;
            foreach (var t in placed.Values)
            {
                if (t.light == null) continue;
                float target = t.wantShadow ? 1f : 0f;
                if (t.shadow == target && (t.shadow > 0f) == (t.light.shadows != LightShadows.None)) continue;
                t.shadow = Mathf.MoveTowards(t.shadow, target, step);
                if (t.shadow > 0f)
                {
                    if (t.light.shadows == LightShadows.None) t.light.shadows = LightShadows.Hard;
                    t.light.shadowStrength = Mathf.SmoothStep(0f, 1f, t.shadow);
                }
                else t.light.shadows = LightShadows.None;
            }
        }

        /// <summary>The carried torch's light (null until a torch is first held). It sits just below your
        /// eyes; the player's body (PlayerModel) moves it to the flame of the torch in its hand.</summary>
        public Light HeldLight => held;

        /// <summary>A light carried just in front of the camera while holding the torch.</summary>
        public void SetHeld(Camera cam, bool on)
        {
            if (on && held == null && cam != null)
            {
                var go = new GameObject("Held Torch Light");
                go.transform.SetParent(cam.transform, false);
                // Just below your eyes, inside your own body, so it can never poke into a wall.
                go.transform.localPosition = new Vector3(0f, -0.15f, 0f);
                held = go.AddComponent<Light>();
                held.type = LightType.Point;
                held.color = lightColor;
                held.range = heldRange;
                held.intensity = heldIntensity;
                // Shadows on, like placed torches: blocks stop the light (no glowing through walls),
                // and the block shader works the shadow out once per texel, 32 per block.
                held.shadows = LightShadows.Hard;
                held.shadowNearPlane = 0.1f;
                go.AddComponent<TorchFlicker>();
            }
            if (held != null) held.gameObject.SetActive(on);
        }

    }

    /// <summary>
    /// The look of a torch, made of little blocks like everything else and textured like the
    /// blocks are (photos brought down to 32 texels a block, point filtered, so a texel on the
    /// torch is the same size as a texel on the stone it's stuck to): a stick of wood, a head
    /// of one charred block with glowing coals on top, and a flame - an 8-frame pixel-art
    /// flip-book playing on four see-through planes round the head, each leaning in a little,
    /// like a flip note. The textures are in
    /// Resources/Torch. Used by placed torches and by the title screen's.
    /// </summary>
    public static class TorchModel
    {
        static Material wood, wrap, ember, flame, flameFallback;
        static Material deadWood, deadWrap;   // a put-out torch: no fire's glow, the head charred right through
        static Material freshWood, freshWrap; // one not lit yet: no glow, nothing burnt
        static Material burntWrap;            // a burnt down one's cap of charred wrap, darker than a put-out head (2026-11-04, user: "lets just make it a burnt down tourch")
        static readonly Dictionary<Vector4, Mesh> boxes = new Dictionary<Vector4, Mesh>();
        static int animatedFrame = -1;

        static Texture2D Tex(string name)
        {
            var t = Resources.Load<Texture2D>("Torch/" + name);
            if (t != null) { t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Repeat; }
            return t;
        }

        static Material Make(Shader s, string name, Texture2D tex, Color c, Texture2D normals = null)
        {
            var m = new Material(s) { name = name };
            m.SetColor("_BaseColor", c);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            // dull, like the blocks: no shine, no reflections (whichever lit shader it is)
            if (m.HasProperty("_SpecColor")) m.SetColor("_SpecColor", Color.black);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_SpecularHighlights")) m.SetFloat("_SpecularHighlights", 0f);
            if (m.HasProperty("_EnvironmentReflections")) m.SetFloat("_EnvironmentReflections", 0f);
            m.DisableKeyword("_SPECULAR_COLOR"); m.DisableKeyword("_SPECGLOSSMAP");
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (normals != null && m.HasProperty("_BumpMap"))
            {
                // bumps in the grain and the char, catching the light like the blocks' do
                m.SetTexture("_BumpMap", normals);
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        static void Materials()
        {
            if (wood != null) return;
            // lit like the blocks (grey sky light that dies away under cover, matte), or failing that URP's own
            var lit = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Texture2D woodTex = Tex("Torch_Wood"), wrapTex = Tex("Torch_Wrap"), coals = Tex("Torch_Ember"), book = Tex("Torch_Flame_Flipbook");
            // (without the textures the colours alone still make a torch)
            Texture2D woodBumps = Tex("Torch_Wood_Normal"), wrapBumps = Tex("Torch_Wrap_Normal");
            // the stick: its own little texture fitted to it too (two strips of wood up each side)
            var stickTex = Tex("Torch_Stick");
            // (a rough branch: bark from the game's own log, turned brown; bumps like the blocks')
            var stickBumps = Tex("Torch_Stick_Normal");
            if (stickBumps != null) stickBumps.wrapMode = TextureWrapMode.Clamp;
            if (stickTex != null) { stickTex.wrapMode = TextureWrapMode.Clamp; wood = Make(lit, "Torch Stick", stickTex, Color.white, stickBumps); }
            else wood = Make(lit, "Torch Wood", woodTex, woodTex != null ? Color.white : new Color(0.4f, 0.28f, 0.16f), woodBumps);
            // the head: its own little texture fitted to it (burnt wrapping: bands of cloth wound round, charred at the top)
            var headTex = Tex("Torch_Head");
            if (headTex != null) headTex.wrapMode = TextureWrapMode.Clamp;   // (fitted: no bleeding in from the far edge)
            var headBumps = Tex("Torch_Head_Normal");
            if (headBumps != null) headBumps.wrapMode = TextureWrapMode.Clamp;
            if (headTex != null) wrap = Make(lit, "Torch Head", headTex, Color.white, headBumps);
            else wrap = Make(lit, "Torch Wrap", wrapTex, wrapTex != null ? Color.white : new Color(0.13f, 0.1f, 0.08f), wrapBumps);
            // the wrap glows from the fire on top of it; the stick, only faintly near its top
            if (wrap.HasProperty("_Glow")) { wrap.SetFloat("_Glow", 0.5f); wood.SetFloat("_Glow", 0.12f); }
            if (wrap.HasProperty("_EmberMap") && coals != null) wrap.SetTexture("_EmberMap", coals);
            // put out: the same wood with no glow, the head's wrap burnt dark all over
            deadWood = new Material(wood) { name = wood.name + " (Put Out)" };
            deadWrap = new Material(wrap) { name = wrap.name + " (Put Out)" };
            if (deadWood.HasProperty("_Glow")) { deadWood.SetFloat("_Glow", 0f); deadWrap.SetFloat("_Glow", 0f); }
            deadWrap.SetColor("_BaseColor", new Color(0.42f, 0.4f, 0.39f));
            burntWrap = new Material(deadWrap) { name = wrap.name + " (Burnt Down)" };
            burntWrap.SetColor("_BaseColor", new Color(0.3f, 0.29f, 0.28f));
            // not lit yet: its own clean textures (the wrap whole to the top, no scorch on the stick)
            freshWood = new Material(deadWood) { name = wood.name + " (Not Lit Yet)" };
            freshWrap = new Material(deadWrap) { name = wrap.name + " (Not Lit Yet)" };
            freshWrap.SetColor("_BaseColor", Color.white);
            var fs = Tex("Torch_Stick_Fresh"); var fsn = Tex("Torch_Stick_Fresh_Normal");
            var fh = Tex("Torch_Head_Fresh"); var fhn = Tex("Torch_Head_Fresh_Normal");
            foreach (var tx in new[] { fs, fsn, fh, fhn }) if (tx != null) tx.wrapMode = TextureWrapMode.Clamp;
            if (fs != null) freshWood.SetTexture("_BaseMap", fs);
            if (fsn != null && freshWood.HasProperty("_BumpMap")) freshWood.SetTexture("_BumpMap", fsn);
            if (fh != null) freshWrap.SetTexture("_BaseMap", fh);
            if (fhn != null && freshWrap.HasProperty("_BumpMap")) freshWrap.SetTexture("_BumpMap", fhn);
            ember = Make(unlit, "Torch Ember", coals, coals != null ? Color.white : new Color(0.85f, 0.32f, 0.08f));
            // the flame: a flip-book on crossed planes (or, failing that, a plain glowing block)
            var flameShader = Shader.Find("Forgotten/Torch Flame");
            if (flameShader != null && book != null)
            {
                book.wrapMode = TextureWrapMode.Clamp;
                flame = new Material(flameShader) { name = "Torch Flame" };
                flame.SetTexture("_MainTex", book);
                flame.SetFloat("_Frames", FlameFrames);
                flame.SetFloat("_Fps", 12f);
                flame.SetFloat("_TipUp", 0.16f);   // (on a wall, how far its tops turn back up)
            }
            else flameFallback = Make(unlit, "Torch Flame", null, new Color(1f, 0.6f, 0.2f));
        }

        // the stick's material for a torch made with a crude stick, a crude birch one or a bone (2026-10-30 03:28): the fallen stick's own (wood, put out,
        // not lit yet) with that one's texture in its place (TorchIconArt.StickTexture) - its glow, bumps and lighting as they were
        static readonly Material[] handleWood = new Material[5], handleDead = new Material[5], handleFresh = new Material[5];   // (4: a fallen birch stick's bark - 2026-11-28)
        static Material StickMat(int handle, bool lit, bool fresh)
        {
            var own = lit ? wood : fresh ? freshWood : deadWood;
            if (handle < 1 || handle > 4) return own;
            var made = lit ? handleWood : fresh ? handleFresh : handleDead;
            if (made[handle] != null) return made[handle];
            var m = new Material(own) { name = own.name + " (" + (handle == 1 ? "Crude" : handle == 2 ? "Crude Birch" : handle == 4 ? "Birch Bark" : "Bone") + ")" };
            var t = TorchIconArt.StickTexture(handle, fresh && !lit);
            if (t != null) { if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t); m.mainTexture = t; }
            return made[handle] = m;
        }

        const int FlameFrames = 16;
        const float FlameWidth = 0.16f, FlameHeight = 0.37f;     // (a frame is 8 x 16 texels, at 64 a block)

        /// <summary>Shifts the coals on the rim now and then (once a frame, however many torches ask).</summary>
        public static void Animate()
        {
            if (animatedFrame == Time.frameCount || ember == null) return;
            animatedFrame = Time.frameCount;
            var coalsAt = new Vector2(Mathf.Floor(Time.unscaledTime * 3f) * 0.09375f, 0f);
            ember.SetTextureOffset("_BaseMap", coalsAt);
            if (wrap.HasProperty("_EmberOffset")) wrap.SetVector("_EmberOffset", coalsAt);   // (the spill over the edge moves with them)
        }

        /// <summary>Builds a torch standing up from parent's origin; returns its flame (for flickering).</summary>
        /// <summary>Builds a torch under parent. sky: how much open sky its cell sees (0 deep in a cave, 1 outside).</summary>
        /// handle: the stick it's made with (Durability.Handle: 0 a fallen stick, 1 crude, 2 crude birch, 3 a bone) - its stick in that one's wood
        /// or bone (StickMat; 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to").
        /// burnt: a torch burnt down (2026-11-04, user: "lets just make it a burnt down tourch"): the stick burnt down to about half (0.15 of 0.28), a thin cap
        /// of charred wrap where the head was, no fire (Claude's burnttorch/bake.py bakes its pictures from these same boxes: BurntTorchArt).
        public static Transform Build(Transform parent, float sky = 1f, bool lit = true, bool fresh = false, int handle = 0, bool burnt = false)
        {
            Materials();
            if (burnt) { lit = false; fresh = false; }
            Material stickMat = StickMat(handle, lit, fresh), headMat = lit ? wrap : fresh ? freshWrap : deadWrap;
            // (its faces square to the world, like the blocks)
            var model = new GameObject("Model").transform;
            model.SetParent(parent, false);
            model.localRotation = Quaternion.identity;
            parent = model;
            // the stick: two pieces of wood, cut across at the middle, each from its own part of the grain
            // (its lower half narrowing a little towards the foot)
            // (straight to its foot since 2026-10-30 03:33, user: "make the bottom of torch's back to no angle mid way down"; it narrowed to 0.8 there)
            if (burnt)
            {
                // (shorter again - 2026-11-04 00:56, user: "lets shorten it a bit more": 0.175 tall, was 0.235 - the lower piece 0.10, the upper 0.05)
                Box(parent, "Stick Low", new Vector3(0f, 0.05f, 0f), new Vector3(0.07f, 0.10f, 0.07f), stickMat, true, new Vector2(0.2f, 0.1f), false, 1f, 0f, 0f, new Vector2(0f, 0.36f));
                Box(parent, "Stick High", new Vector3(0f, 0.125f, 0f), new Vector3(0.07f, 0.05f, 0.07f), stickMat, true, new Vector2(0.55f, 0.48f), false, 1f, 0f, 0f, new Vector2(0.5f, 0.68f));
                Box(parent, "Burnt Head", new Vector3(0f, 0.1625f, 0f), new Vector3(0.076f, 0.025f, 0.076f), burntWrap, true, new Vector2(0.4f, 0.1f), false, 1f, 0f, 0f, new Vector2(0.6f, 1f));
                var none = new GameObject("Flame").transform;   // (no flame: an empty root where it would be, for callers that keep it)
                none.SetParent(parent, false);
                none.localPosition = new Vector3(0f, 0.175f, 0f);
                SetSky(parent, sky);
                return none;
            }
            Box(parent, "Stick Low", new Vector3(0f, 0.07f, 0f), new Vector3(0.07f, 0.14f, 0.07f), stickMat, true, new Vector2(0.2f, 0.1f), false, 1f, 0f, 0f, new Vector2(0f, 0.5f));
            Box(parent, "Stick High", new Vector3(0f, 0.21f, 0f), new Vector3(0.07f, 0.14f, 0.07f), stickMat, true, new Vector2(0.55f, 0.48f), false, 1f, 0f, 0.6f, new Vector2(0.5f, 1f));
            // the head: one block of charred wrap, all over (only a little wider than the stick)
            Box(parent, "Head", new Vector3(0f, 0.295f, 0f), new Vector3(0.08f, 0.09f, 0.08f),   // (reaching down over the stick's top)
                headMat, true, new Vector2(0.4f, 0.1f), false, 1f, 0.45f, 1f, new Vector2(0f, 1f));
            // the flame: four planes, one on each side of the head, each leaning in a little, the
            // flip-book playing on each
            var root = new GameObject("Flame").transform;
            root.SetParent(parent, false);
            root.localPosition = new Vector3(0f, 0.295f, 0f);   // (two head pixels below its top: the flame hangs down over its sides)
            // (a put-out torch has no flame at all)
            if (lit && flame != null)
            {
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    var plane = new GameObject("Flame Plane");
                    plane.transform.SetParent(root, false);
                    plane.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    plane.AddComponent<MeshFilter>().sharedMesh = FlamePlane();
                    var r = plane.AddComponent<MeshRenderer>();
                    r.sharedMaterial = flame;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }
            else if (lit) Box(root, "Flame", new Vector3(0f, 0.05f, 0f), new Vector3(0.08f, 0.1f, 0.08f), flameFallback, false, Vector2.zero);
            SetSky(parent, sky);
            return root;
        }

        /// <summary>Just a torch's flame (the four flip-book planes), at scale, standing up from at under parent - for things that burn
        /// but aren't torches (the Burning Plank in the hand, 2026-10-28). Returns its root.</summary>
        public static Transform BuildFlame(Transform parent, Vector3 at, float scale)
        {
            Materials();
            var root = new GameObject("Flame").transform;
            root.SetParent(parent, false);
            root.localPosition = at;
            root.localScale = Vector3.one * scale;
            if (flame != null)
                foreach (float yaw in new[] { 0f, 90f, 180f, 270f })
                {
                    var plane = new GameObject("Flame Plane");
                    plane.transform.SetParent(root, false);
                    plane.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    plane.AddComponent<MeshFilter>().sharedMesh = FlamePlane();
                    var r = plane.AddComponent<MeshRenderer>();
                    r.sharedMaterial = flame;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            else Box(root, "Flame", new Vector3(0f, 0.05f, 0f), new Vector3(0.08f, 0.1f, 0.08f), flameFallback, false, Vector2.zero);
            return root;
        }

        static MaterialPropertyBlock skyBlock;
        static readonly int SkyId = Shader.PropertyToID("_Sky"), OwnLightId = Shader.PropertyToID("_OwnLight");
        /// <summary>Where a torch's light sits, against the torch (the same for placed and menu torches).</summary>
        public static readonly Vector3 LightAt = new Vector3(0f, 0.42f, 0f);
        /// <summary>
        /// A small picture of the torch for the hotbar and the hands: the real model, rendered once
        /// from a little above and to the side, against nothing (see-through), lit by a light of its
        /// own and its own fire (no sky light, so it looks the same by day or night). Far below the
        /// world, so nothing else is in the shot. Returns null if it can't be made.
        /// </summary>
        public static Texture2D RenderIcon(int size = 64, bool lit = true, bool fresh = false, bool tall = false, int handle = 0)
        {
            GameObject stage = null;
            RenderTexture rt = null;
            var before = RenderTexture.active;
            try
            {
                stage = new GameObject("Torch Icon Stage");
                stage.transform.position = new Vector3(0f, -5000f, 0f);
                var holder = new GameObject("Torch").transform;
                holder.SetParent(stage.transform, false);
                Build(holder, 0f, lit, fresh, handle);
                Vector3 middle = stage.transform.TransformPoint(0f, tall ? 0.31f : 0.33f, 0f);

                // a soft warm light from up front and to the left
                var light = new GameObject("Icon Light").AddComponent<Light>();
                light.transform.SetParent(stage.transform, false);
                light.transform.localPosition = new Vector3(-0.55f, 0.75f, -0.25f);
                light.type = LightType.Point;
                light.range = 3f;
                light.intensity = 2.2f;
                light.color = new Color(1f, 0.9f, 0.78f);
                light.shadows = LightShadows.None;

                // looking at it from a little above, corner on, square to the picture
                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = middle + new Vector3(-1f, 0.42f, -1f);
                cam.transform.LookAt(middle);
                cam.orthographic = true;
                cam.orthographicSize = tall ? 0.335f : 0.37f;   // (tall: half as wide as high, the torch filling it - for two slots one above the other)
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.allowHDR = false;
                cam.allowMSAA = false;

                int w = tall ? size / 2 : size;
                rt = RenderTexture.GetTemporary(w, size, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                cam.targetTexture = rt;
                cam.Render();

                RenderTexture.active = rt;
                var icon = new Texture2D(w, size, TextureFormat.RGBA32, false)
                {
                    name = "Torch Icon",
                    filterMode = FilterMode.Point,     // crisp pixels, like the rest
                    wrapMode = TextureWrapMode.Clamp
                };
                icon.ReadPixels(new Rect(0, 0, w, size), 0, 0);
                icon.Apply();
                cam.targetTexture = null;
                return icon;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Couldn't render the torch icon ({e.Message}); using the drawn one.");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (stage != null) Object.Destroy(stage);
            }
        }

        /// <summary>Tells a torch's wood how much sky its cell sees (0..1), so it darkens under cover like the blocks.</summary>
        public static void SetSky(Transform torch, float sky)
        {
            if (skyBlock == null) skyBlock = new MaterialPropertyBlock();
            foreach (var r in RenderersOf(torch))
            {
                if (r == null) continue;
                if (r.sharedMaterial == flame || r.sharedMaterial == flameFallback) continue;
                r.GetPropertyBlock(skyBlock);
                skyBlock.SetFloat(SkyId, Mathf.Clamp01(sky));
                // its own light is left out of its lighting (the fire glow stands in for it)
                Vector3 own = torch.TransformPoint(LightAt);
                skyBlock.SetVector(OwnLightId, new Vector4(own.x, own.y, own.z, 1f));
                r.SetPropertyBlock(skyBlock);
            }
        }

        // each torch's renderers, found once (2026-10-26: the held torch's sky is set every frame, and each search made garbage);
        // looked for again if the torch's make-up changes (its count of child objects)
        static readonly Dictionary<Transform, (MeshRenderer[] rs, int count)> renderersOf = new Dictionary<Transform, (MeshRenderer[], int)>();
        static readonly List<Transform> goneTorches = new List<Transform>();
        static MeshRenderer[] RenderersOf(Transform torch)
        {
            int count = torch.hierarchyCount;
            if (renderersOf.TryGetValue(torch, out var e) && e.count == count) return e.rs;
            if (renderersOf.Count > 512)
            {
                goneTorches.Clear();
                foreach (var k in renderersOf.Keys) if (k == null) goneTorches.Add(k);
                foreach (var k in goneTorches) renderersOf.Remove(k);
            }
            var rs = torch.GetComponentsInChildren<MeshRenderer>(true);
            renderersOf[torch] = (rs, count);
            return rs;
        }

        // One side of the flame: a whole plane standing on one edge of the head (FlameInset out
        // from its middle), leaning in by FlameLean; uv 0..1 over it (the shader picks the frame).
        const float FlameInset = 0.0488f, FlameLean = 8f, FlameBow = 0.012f;   // (foot against the head, top where it was)
        static Mesh flamePlane;
        static Mesh FlamePlane()
        {
            if (flamePlane != null) return flamePlane;
            float w = FlameWidth * 0.5f, d = FlameInset, a = FlameLean * Mathf.Deg2Rad;
            float h = FlameHeight * Mathf.Cos(a), inward = FlameHeight * Mathf.Sin(a);
            // cut across into segments (the shader sways and bends each higher one more): thirds,
            // the bottom third cut in half again, its middle bowed out (a fuller foot to the flame)
            flamePlane = new Mesh { name = "Torch Flame Side" };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var norms = new List<Vector3>(); var tris = new List<int>();
            var n = new Vector3(0f, inward, -h).normalized;   // (facing out and a little up)
            float[] cuts = { 0f, 1f / 6f, 1f / 3f, 2f / 3f, 1f };
            float[] bow = { 0f, FlameBow, 0f, 0f, 0f };   // (how far out each cut sits)
            for (int seg = 0; seg < cuts.Length - 1; seg++)
            {
                float v0 = cuts[seg], v1 = cuts[seg + 1];
                float z0 = -d + inward * v0 - bow[seg], z1 = -d + inward * v1 - bow[seg + 1];
                int b = verts.Count;
                verts.Add(new Vector3(-w, h * v0, z0)); verts.Add(new Vector3(-w, h * v1, z1));
                verts.Add(new Vector3(w, h * v1, z1)); verts.Add(new Vector3(w, h * v0, z0));
                uvs.Add(new Vector2(0, v0)); uvs.Add(new Vector2(0, v1)); uvs.Add(new Vector2(1, v1)); uvs.Add(new Vector2(1, v0));
                for (int k = 0; k < 4; k++) norms.Add(n);
                tris.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            flamePlane.SetVertices(verts); flamePlane.SetUVs(0, uvs); flamePlane.SetNormals(norms);
            flamePlane.SetTriangles(tris, 0);
            flamePlane.RecalculateBounds();
            return flamePlane;
        }

        // glowBottom/glowTop: how near the fire its bottom and top are (warms them in the torch shader).
        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, bool shadows, Vector2 uv, bool topApart = false, float footWidth = 1f, float glowBottom = 0f, float glowTop = 0f, Vector2? fit = null, float topWidth = 1f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, uv, topApart, footWidth, glowBottom, glowTop, fit, topWidth);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadows;
            return go;
        }

        // A box of this size whose faces are mapped one texture to a block (32 texels a block,
        // like the blocks), starting from uv in the texture. Shared by every torch.
        // topApart: its top face is a second part of the mesh (for a second material).
        // footWidth: how wide its bottom is, against its top (below 1, it narrows downwards).
        // fit (v from, v to): each face shows its own part of a small texture,
        // stretched to fit (Torch_Head 20 x 6: 4 x 6 a side; Torch_Stick 20 x 9: 4 x 9 a side, over both halves): the four sides a fifth of its columns each, the ends
        // the last fifth; only the rows from fit.x to fit.y (the stick's halves each use half of them).
        static Mesh BoxMesh(Vector3 size, Vector2 uv, bool topApart = false, float footWidth = 1f, float glowBottom = 0f, float glowTop = 0f, Vector2? fit = null, float topWidth = 1f)
        {
            var key = new Vector4(size.x + topWidth * 10f, size.y, size.z, uv.x * 1000f + uv.y + (topApart ? 0.5f : 0f) + footWidth * 100000f + glowBottom * 3e6f + glowTop * 7e7f
                                  + (fit.HasValue ? 0.25f + fit.Value.x * 0.031f + fit.Value.y * 0.0017f : 0f));
            if (boxes.TryGetValue(key, out var m) && m != null) return m;
            var h = size * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<Vector2>();
            var sides = new List<int>(); var topTris = new List<int>();
            void Face(Vector3 normal, Vector3 right, Vector3 up, float rw, float uh)
            {
                var tri = topApart && normal == Vector3.up ? topTris : sides;
                // each face from its own part of the texture, so no two sides look the same
                int f = v.Count / 4;
                var at = uv + new Vector2(Mathf.Repeat(f * 0.37f, 1f), Mathf.Repeat(f * 0.61f, 1f));
                int b = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 r = right * (rw * 0.5f), u = up * (uh * 0.5f);
                v.Add(c - r - u); v.Add(c - r + u); v.Add(c + r + u); v.Add(c + r - u);
                for (int k = 0; k < 4; k++) n.Add(normal);
                if (fit.HasValue)
                {
                    // sides: two columns each, all their rows; the top end the upper half of the last
                    // two columns' rows, the bottom end the lower half
                    float v0 = fit.Value.x, dv = fit.Value.y - fit.Value.x;
                    Vector2 a0 = f < 4 ? new Vector2(f * 0.2f, v0) : f == 4 ? new Vector2(0.8f, v0 + dv * 0.5f) : new Vector2(0.8f, v0);
                    Vector2 sz = f < 4 ? new Vector2(0.2f, dv) : new Vector2(0.2f, dv * 0.5f);
                    t.Add(a0); t.Add(a0 + new Vector2(0f, sz.y)); t.Add(a0 + sz); t.Add(a0 + new Vector2(sz.x, 0f));
                }
                else { t.Add(at); t.Add(at + new Vector2(0f, uh)); t.Add(at + new Vector2(rw, uh)); t.Add(at + new Vector2(rw, 0f)); }
                tri.Add(b); tri.Add(b + 1); tri.Add(b + 2); tri.Add(b); tri.Add(b + 2); tri.Add(b + 3);
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.right, Vector3.back, size.x, size.z);
            if (footWidth != 1f)
                for (int i = 0; i < v.Count; i++)
                    if (v[i].y < 0f) v[i] = new Vector3(v[i].x * footWidth, v[i].y, v[i].z * footWidth);
            if (topWidth != 1f)   // (narrowing towards its top)
                for (int i = 0; i < v.Count; i++)
                    if (v[i].y > 0f) v[i] = new Vector3(v[i].x * topWidth, v[i].y, v[i].z * topWidth);
            m = new Mesh { name = "Torch Box" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, t);
            var glow = new List<Color>(v.Count);
            // r: how near the fire; g, b: for the head's sides, the height up the side and its
            // height in blocks (where the coals on top spill over the edge)
            for (int i = 0; i < v.Count; i++)
            {
                var p = v[i];
                float g = p.y > 0f ? glowTop : glowBottom;
                bool side = topApart && Mathf.Abs(n[i].y) < 0.5f;
                glow.Add(new Color(g, side && p.y > 0f ? 1f : 0f, side ? size.y : 0f, 1f));
            }
            m.SetColors(glow);
            m.subMeshCount = topApart ? 2 : 1;
            m.SetTriangles(sides, 0);
            if (topApart) m.SetTriangles(topTris, 1);
            if (footWidth != 1f || topWidth != 1f) m.RecalculateNormals();   // (the sides lean a little)
            m.RecalculateBounds(); m.RecalculateTangents();
            boxes[key] = m;
            return m;
        }
    }

    /// <summary>Makes a torch light (and its flame) waver.</summary>
    public class TorchFlicker : MonoBehaviour
    {
        /// <summary>Every flicker lit in the world now (GameSounds listens for them - not a search of the scene, 2026-10-30).</summary>
        public static readonly List<TorchFlicker> Active = new List<TorchFlicker>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetActive() => Active.Clear();
        void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        void OnDisable() => Active.Remove(this);
        bool? inCampfire;
        /// <summary>Is it a campfire's (not a torch's)? Looked up once.</summary>
        public bool InCampfire => inCampfire ??= GetComponentInParent<Campfires>() != null;

        public Transform flame;
        Light l;
        float baseIntensity, seed;
        Vector3 flameScale;

        void Start()
        {
            l = GetComponent<Light>();
            baseIntensity = l.intensity;
            seed = Random.value * 100f;
            if (flame != null) flameScale = flame.localScale;
        }

        void Update()
        {
            float t = Time.unscaledTime;   // (keeps flickering while paused)
            TorchModel.Animate();
            float n = Mathf.PerlinNoise(seed, t * 6f);
            l.intensity = baseIntensity * Mathf.Lerp(0.9f, 1.04f, n);   // (a gentle pulse)
            // (the flip-book does the flame's own movement; it just swells and shrinks a little with the light)
            if (flame != null)
                flame.localScale = new Vector3(flameScale.x * Mathf.Lerp(0.98f, 1.01f, n), flameScale.y * Mathf.Lerp(0.96f, 1.03f, n), flameScale.z * Mathf.Lerp(0.98f, 1.01f, n));
        }
    }
}
