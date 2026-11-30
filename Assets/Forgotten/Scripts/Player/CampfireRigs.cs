using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Spit Roaster and the Smoker Stick (2026-11-02 19:20, user: "lets make a spit roster and a smoker stick to put on top of the
    /// campfire"; chose: the spit cooks, the smoker preserves; meat goes on them through places in the campfire's screen; made of sticks and
    /// rope fiber on the crafting grid; one at a time on a fire).
    ///   - Made: a Spit Roaster (since 20:30; its String since 20:33) of two sharpened medium sticks (fallen or crude), a large stick not
    ///     sharpened (fallen or crude) and a String - it was two medium sticks, a Crude Large Stick and a Rope Fiber; a Smoker Stick
    ///     (since 20:08) of two sharpened large sticks (fallen or crude), a Large Stick as it fell and a Long String - four things, one in
    ///     each place (Inventory.Made). The smoker was a Crude Large Stick, two Rope Fiber and a block of leaves till then.
    ///   - Put on: right-click a campfire holding one (BlockInteractor), or put it in the place beside the fire pit in its screen. One at a
    ///     time - the other comes off first. Taken off there (the meat on it first), or it falls with the fire when that's taken up or goes.
    ///   - Its three places (Places): one crude cut of meat on each. While the fire's lit the spit roasts them - raw to cooked to well done
    ///     to burnt, SpitStage seconds a step, so take them off in time - and the smoker smokes them: raw or cooked (not burnt) meat becomes
    ///     Smoked Meat after SmokeTime seconds (BeastItems.Smoked), which keeps four times as long before it goes off; left on, it becomes
    ///     Dried Meat after DryTime seconds more (BeastItems.Dried), which never goes off (2026-11-02 22:20, user: "ok lets add smoked meat and
    ///     dried meat"). It never burns there.
    ///   - Kept with the fire in the save's old cooking places (WorldSave.KeptFire.cook - empty since 2026-10-29 02:10): the rig as its item
    ///     first, then its three places. A save from before reads as no rig.
    /// </summary>
    public static class CampfireRigs
    {
        public const byte None = 0, Spit = 1, Smoker = 2;
        /// <summary>Meat places on a rig.</summary>
        public const int Places = 3;
        /// <summary>Seconds over the flames on the spit for each step of cooking (raw - cooked - well done - burnt).</summary>
        public const float SpitStage = 6f;
        /// <summary>Seconds in the smoke for a cut to be smoked.</summary>
        public const float SmokeTime = 45f;
        /// <summary>Seconds more in the smoke for Smoked Meat to dry (2026-11-02 22:20).</summary>
        public const float DryTime = 90f;

        public static bool Is(ItemKind k) => k == ItemKind.SpitRoaster || k == ItemKind.SmokerStick;
        public static byte RigOf(ItemKind k) => k == ItemKind.SpitRoaster ? Spit : k == ItemKind.SmokerStick ? Smoker : None;
        public static ItemKind KindOf(byte rig) => rig == Spit ? ItemKind.SpitRoaster : rig == Smoker ? ItemKind.SmokerStick : ItemKind.Empty;
        public static string Name(ItemKind k) => k == ItemKind.SpitRoaster ? "Spit Roaster" : k == ItemKind.SmokerStick ? "Smoker Stick" : null;
        public static string Name(byte rig) => Name(KindOf(rig));

        /// <summary>Can it go on a rig's place (a crude cut of meat, raw or cooked)?</summary>
        public static bool Hangs(ItemStack s) => !s.IsEmpty && BeastItems.IsMeatCut(s.kind);   // (smoked and dried too - 2026-11-02)

        /// <summary>What s becomes next on this rig, and after how long (empty: nothing more happens to it there).</summary>
        public static ItemStack Next(byte rig, ItemStack s, out float time)
        {
            time = 0f;
            if (!Hangs(s)) return default;
            if (rig == Spit)
            {
                if (!BeastItems.Cooks(s)) return default;   // (burnt: as far as it goes; smoked and dried don't cook on)
                time = SpitStage;
                var c = BeastItems.Cooked(s.With(1));
                return c;
            }
            if (rig == Smoker)
            {
                if (s.kind == ItemKind.DriedMeat || (s.kind == ItemKind.CookedMeat && !BeastItems.IsSmoked(s) && BeastItems.Doneness(s) >= 2)) return default;
                if (s.kind == ItemKind.SmokedMeat || BeastItems.IsSmoked(s)) { time = DryTime; return BeastItems.Dried(s.With(1)); }   // (left on, it dries)
                time = SmokeTime;
                return BeastItems.Smoked(s.With(1));
            }
            return default;
        }

        /// <summary>A lit fire's rig at work (Campfires' burn tick): each cut along on its way.</summary>
        public static void Work(Campfires.Fire f, float dt)
        {
            if (f.rig == None) return;
            for (int k = 0; k < Places; k++)
            {
                var nx = Next(f.rig, f.rack[k], out float t);
                if (nx.IsEmpty) { f.rackT[k] = 0f; continue; }
                f.rackT[k] += dt;
                if (f.rackT[k] < t) continue;
                f.rack[k] = nx;
                f.rackT[k] = 0f;
            }
        }
        /// <summary>How far along place k is to its next step (0 - 1; 0 if nothing's happening to it).</summary>
        public static float Progress(Campfires.Fire f, int k)
        {
            if (f == null || f.rig == None) return 0f;
            var nx = Next(f.rig, f.rack[k], out float t);
            return nx.IsEmpty || t <= 0f ? 0f : Mathf.Clamp01(f.rackT[k] / t);
        }

        /// <summary>Kept with the fire: the rig's item, then its places (nothing if it has none).</summary>
        public static List<WorldSave.KeptItem> Keep(Campfires.Fire f)
        {
            var l = new List<WorldSave.KeptItem>();
            if (f.rig == None) return l;
            var it = ItemStack.Of(KindOf(f.rig), 1); it.uses = f.rigSticks;   // (which sticks it's made of - 2026-11-02 20:36)
            l.Add(Inventory.KeptItemOf(it));
            for (int k = 0; k < Places; k++) l.Add(Inventory.KeptItemOf(f.rack[k]));
            return l;
        }
        /// <summary>Read back: true if the kept list was a rig (else it's the old cooking places of a save from 2026-10-29 00:59 - 02:10).</summary>
        public static bool Restore(Campfires.Fire f, List<WorldSave.KeptItem> kept)
        {
            if (kept == null || kept.Count == 0) return false;
            var first = Inventory.FromKeptItem(kept[0]);
            if (first.IsEmpty || !Is(first.kind)) return false;
            f.rig = RigOf(first.kind);
            f.rigSticks = (byte)(first.uses & 63);
            for (int k = 0; k < Places && k + 1 < kept.Count; k++) f.rack[k] = Inventory.FromKeptItem(kept[k + 1]);
            return true;
        }

        // ================================================================== the look ==================================================
        // Made of boxes of the crude wood (the cut log's sheet, as the campfire's crude sticks are), lashed with rope fiber; the
        // smoker of a fallen stick's bark, tied with string (since 20:10). On the fire, its middle over the fire's middle, along x:
        //   the spit (since 20:30): two sharpened medium sticks driven into the ground (12.5 standing since 21:37), a thinner large stick across their tops at
        //     10.2 up through the flames, lashed with string; the meat run onto it.
        //   the smoker: two sharpened large sticks driven into the ground (16.5 standing), a large stick of the same length across their tops at 16.2 over the
        //     flame's tips, lashed with string;
        //     the meat hung under the rod on short strings of fiber.
        // As an item (in the hand, dropped, its picture): its parts bundled lengthways, 14 long, its foot on y 0, centred, as the campfire's.
        const float S = 1f / 16f;
        // (the top stick resting on the posts' tops, not sunk into them - 22:09, user: "slide the top stick up so there is not texture flikeru=ing":
        // its underside on the posts' tops at 12.5 / 16.5, so no faces of the two lie in one plane; it was 12.2 / 16.2, through them)
        public const float SpitRodY = 12.95f * S, SmokerRodY = 18.2f * S, MeatSpread = 4.2f * S, StringDrop = 2.2f * S;
        /// <summary>The smoker's large sticks on the fire, each the same length (the two sharpened ones' points and all).</summary>
        const float LargeStickLength = 18f * S;
        /// <summary>The spit's sharpened medium sticks on the fire (2026-11-02 20:30): 1.5 in the ground, 12.5 standing (raised 2 at 21:37, user: "lets
        /// raise up the spit roast a bit and make the top sick thiner and turn the meat to there sides" - its stick across them at 12.2; it was 10.5 and 10.2).</summary>
        const float MediumStickLength = 14f * S;
        static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Texture2D> icons = new Dictionary<int, Texture2D>();
        static readonly HashSet<int> pending = new HashSet<int>(), failed = new HashSet<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { meshes.Clear(); icons.Clear(); pending.Clear(); failed.Clear(); }

        /// <summary>Its materials: the crude pine wood, the string, the bark of fallen sticks, the crude birch wood (2026-11-02 20:36: each
        /// stick in the wood it's made of, as the campfire's - StickKind).</summary>
        public static Material[] Mats()
        {
            var b = CampfireModel.BundleMats();   // (bark, crude, crude birch, string)
            return new[] { b[1], b[3], b[0], b[2], b[4] };   // (4: a fallen birch stick's bark - 2026-11-28)
        }

        // ---- which sticks it's made of (2026-11-02 20:36, user: "let make the other 2 reflect the sticks used and bake the icons for it"):
        // kept in the item's ItemStack.uses as the campfire's are, two bits a stick (CampfireModel.StickKind: 0 a fallen stick's bark, 1 a crude
        // pine one, 2 a crude birch one) - bits 0 - 1 the first sharpened stick, 2 - 3 the second, 4 - 5 the large stick - and so does the fire
        // it's set on (Campfires.Fire.rigSticks). Its model draws each in that wood; its pictures are baked for every mix (RigPictures).
        /// <summary>A stick's look in a rig's uses (k: 0, 1 the sharpened ones, 2 the large one).</summary>
        static List<int> birchBarkTris = new List<int>();   // (the mesh being built's birch bark boxes - 2026-11-28)
        public static int StickKind(byte sticks, int k) => (sticks >> (2 * k)) & 3;   // (3: a fallen birch stick's bark - 2026-11-28)
        /// <summary>A stick's kind, and 3 for a fallen birch stick (2026-11-28).</summary>
        public static int KindOfStick(ItemStack s) => Durability.BirchStick(s) ? 3 : KindOfStick(s.kind);
        /// <summary>A stick's look kind from what it is (a fallen stick 0, crude pine 1, crude birch 2).</summary>
        public static int KindOfStick(ItemKind k) => k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeStick || k == ItemKind.CrudeShortStick ? 1
            : k == ItemKind.CrudeBirchMediumStick || k == ItemKind.CrudeBirchStick || k == ItemKind.CrudeBirchShortStick ? 2 : 0;
        // a stick's box in its own wood: bark (a fallen stick's tile, 32 a block, a strip each - k) into the bark submesh; crude pine or birch
        // (the cut log's 64 sheet, split wood along it, end grain at its ends) into theirs
        static void StickBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> pine, List<int> bark, List<int> birch, int kind, int k, Vector3 foot, Quaternion rot, Vector3 size)
        {
            if (kind == 3) Box(v, n, uv, birchBarkTris, foot, rot, size, new Vector2(1f, 3f + k * 8f), new Vector2(26f, 2f + k * 6f), 32f);   // (a birch stick's bark - 2026-11-28)
            else if (kind == 0) Box(v, n, uv, bark, foot, rot, size, new Vector2(1f, 3f + k * 8f), new Vector2(26f, 2f + k * 6f), 32f);
            else Box(v, n, uv, kind == 2 ? birch : pine, foot, rot, size, new Vector2(2f + k * 2f, 28f), new Vector2(36f + k, 42f), 64f);
        }
        // a sharpened stick's point: its fresh-cut wood (a fallen stick's and a crude pine one's the pine's pale wood, a birch one's the birch's)
        static void PointBox(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> pine, List<int> birch, int kind, Vector3 foot, Quaternion rot, Vector3 size, Vector2 side0, Vector2 end0)
            => Box(v, n, uv, kind == 2 || kind == 3 ? birch : pine, foot, rot, size, side0, end0, 64f);   // (a birch stick's point is birch - 2026-11-28)

        /// <summary>Its mesh on the fire (onFire) or as an item, of these sticks (its uses): submeshes 0 crude pine, 1 the string, 2 bark, 3 crude
        /// birch (Mats).</summary>
        public static Mesh RigMesh(byte rig, bool onFire, byte sticks = 0)
        {
            int key = (sticks & 63) * 8 + rig * 2 + (onFire ? 1 : 0);
            if (meshes.TryGetValue(key, out var m) && m != null) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var wood = new List<int>(); var fib = new List<int>(); var bark = new List<int>(); var birch = new List<int>(); birchBarkTris = new List<int>();
            int kLarge = StickKind(sticks, 2);
            var alongX = Quaternion.FromToRotation(Vector3.up, Vector3.right);
            if (onFire)
            {
                bool spit = rig == Spit;
                float rodY = spit ? SpitRodY : SmokerRodY;
                // both of sharpened sticks, a stick across them and string (the smoker since 2026-11-02 20:10, user: "lets make the model reflect
                // this change"; the spit since 20:30, user: "ok lets make the spit rost 2 medium sharp stick and a long stick and some long string"):
                // the two sharpened sticks driven point-first into the ground either side of the fire, leaning in a touch, their bark on - the
                // smoker's large ones, the spit's medium ones; the stick across their tops (a large stick, the same length as the smoker's posts:
                // 2026-11-02 20:25, user: "since there all large sticks the should match in lengh on the model"), lashed to each post with turns of
                // string. The spit's meat is run onto its stick, through the flames; the smoker's hangs on the string's ends, in the smoke. (The
                // spit's forked crude posts and crank, and the smoker's roof of leaves, went with their old recipes.)
                float postLen = spit ? MediumStickLength : LargeStickLength;
                for (int side = -1; side <= 1; side += 2)
                {
                    // (out near the top stick's ends since 22:06, user: "move the 2 bottem sticks closer to the edge of the top stik"; standing
                    // straight up since 22:08, user: "make them sit straight" - square to the stick, no lean or twist, 8.2 either side, their outer
                    // faces about level with the stick's ends at 9. They leant in from 7.2, then 9.2)
                    float x = side * 8.2f * S, px = x;
                    var lean = Quaternion.identity;
                    // (a post in the ground: the spit's 1.5 in, standing 12.5 with its stick on top at 12.95; the smoker's 0.5 in, standing 17.5 with its
                    // stick on top at 18.2 - raised 1 at 22:15, user: "rasie the smoker out of the ground some"; it was 1.5 in, 16.5 standing)
                    float sink = spit ? 1.5f * S : 0.5f * S;
                    int kind = StickKind(sticks, side < 0 ? 0 : 1);
                    StickBox(v, n, uv, wood, bark, birch, kind, side + 1, new Vector3(x, -sink, 0f), lean, new Vector3(spit ? 1.3f * S : 1.6f * S, postLen, spit ? 1.3f * S : 1.6f * S));
                    // the point's fresh-cut wood just showing at the ground, where it went in
                    PointBox(v, n, uv, wood, birch, kind, new Vector3(x, -0.6f * S, 0f), lean, new Vector3(spit ? 0.9f * S : 1.1f * S, 0.9f * S, spit ? 0.9f * S : 1.1f * S), new Vector2(30f, 28f), new Vector2(38f, 44f));
                    // the lashing: two turns of string round the post and the stick where they cross, square (the smoker's 2026-11-02 22:03, user
                    // drew it: "lets make the string go this way on the smoker"; the spit's too since 22:11, user: "ok make the stip roaster look
                    // like the smoker" - it was crossed slantwise): a turn standing upright round the stick over the post's top, and a turn lying
                    // flat round the post just under the stick, a cross - the spit's a size smaller, its stick and posts being thinner
                    if (spit)
                    {
                        Box(v, n, uv, fib, new Vector3(px, rodY - 0.75f * S, 0f), Quaternion.identity, new Vector3(0.5f * S, 1.5f * S, 1.5f * S), new Vector2(0f, 0f), new Vector2(4f, 4f), 16f);
                        Box(v, n, uv, fib, new Vector3(px, rodY - 1.25f * S, 0f), Quaternion.identity, new Vector3(2.0f * S, 0.5f * S, 1.8f * S), new Vector2(2f, 3f), new Vector2(6f, 2f), 16f);
                    }
                    else
                    {
                        Box(v, n, uv, fib, new Vector3(px, rodY - 1.0f * S, 0f), Quaternion.identity, new Vector3(0.55f * S, 2.0f * S, 1.9f * S), new Vector2(0f, 0f), new Vector2(4f, 4f), 16f);
                        Box(v, n, uv, fib, new Vector3(px, rodY - 1.5f * S, 0f), Quaternion.identity, new Vector3(2.3f * S, 0.55f * S, 2.1f * S), new Vector2(2f, 3f), new Vector2(6f, 2f), 16f);
                    }
                }
                // the large stick across their tops
                // (the spit's thinner since 21:37 - 0.9 across, the meat run onto it; the smoker's 1.4)
                float rodT = spit ? 0.9f * S : 1.4f * S;
                // (flat on its face, not turned up onto a corner - 22:04, user: "ok rotate the top stick so it sits flat and not on a corrner")
                StickBox(v, n, uv, wood, bark, birch, kLarge, 2, new Vector3(-LargeStickLength / 2f, rodY, 0f), alongX, new Vector3(rodT, LargeStickLength, rodT));
                // the smoker: the string's ends hanging from the stick, a cut tied to each
                if (!spit)
                    for (int k = 0; k < Places; k++)
                    {
                        Box(v, n, uv, fib, new Vector3((k - 1) * MeatSpread, rodY - StringDrop, 0f), Quaternion.identity, new Vector3(0.35f * S, StringDrop, 0.35f * S), new Vector2(k * 3f, 0f), new Vector2(k * 3f, 4f), 16f);
                        // (looped over the stick: a turn standing upright round it, the hanging end coming down from it - 22:03)
                        Box(v, n, uv, fib, new Vector3((k - 1) * MeatSpread, rodY - 0.95f * S, 0f), Quaternion.identity, new Vector3(0.45f * S, 1.9f * S, 1.8f * S), new Vector2(k * 2f, 6f), new Vector2(k * 2f, 6f), 16f);
                    }
            }
            else
            {
                // as an item (the smoker 2026-11-02 20:10, the spit 20:30): the two sharpened sticks laid side by side, their points opposite ways -
                // the point stepped down in two lengths of fresh-cut wood - the large stick on top of them, the long string wound round all three
                // twice and a loose end of it hanging off one side. The smoker's sharpened sticks are large, as long as the one on top (20:25); the
                // spit's medium, shorter (9 to its 14)
                const float L = 14f * S;
                bool spit = rig == Spit;
                float T = spit ? 1.3f * S : 1.5f * S, M = spit ? 9f * S : L;
                for (int side = -1; side <= 1; side += 2)
                {
                    float z = side * 0.85f * S, dir = side;   // (one points along +x, the other along -x)
                    var along = Quaternion.FromToRotation(Vector3.up, Vector3.right * dir);
                    Vector3 butt = new Vector3(-dir * M / 2f, T / 2f, z);
                    int kind = StickKind(sticks, side < 0 ? 0 : 1);
                    StickBox(v, n, uv, wood, bark, birch, kind, side + 1, butt, along, new Vector3(T, M - 2.4f * S, T));
                    PointBox(v, n, uv, wood, birch, kind, butt + Vector3.right * dir * (M - 2.4f * S), along, new Vector3(T * 0.66f, 1.3f * S, T * 0.66f), new Vector2(30f, 28f), new Vector2(38f, 44f));
                    PointBox(v, n, uv, wood, birch, kind, butt + Vector3.right * dir * (M - 1.1f * S), along, new Vector3(T * 0.33f, 1.1f * S, T * 0.33f), new Vector2(32f, 30f), new Vector2(40f, 46f));
                }
                // the large stick on top (as long as the smoker's sharpened two, points and all - 20:25)
                StickBox(v, n, uv, wood, bark, birch, kLarge, 2, new Vector3(-L / 2f, T * 1.4f, 0f), alongX * Quaternion.Euler(0f, 30f, 0f), new Vector3(1.4f * S, L, 1.4f * S));
                // the string wound round them twice, a loose end hanging
                float band = spit ? M * 0.3f : L * 0.25f;
                foreach (float x in new[] { -band, band })
                    Box(v, n, uv, fib, new Vector3(x, -0.1f * S, 0f), Quaternion.identity, new Vector3(0.7f * S, 3.4f * S, 3.9f * S), new Vector2(0f, 0f), new Vector2(4f, 4f), 16f);
                Box(v, n, uv, fib, new Vector3(band + 0.3f * S, 0.4f * S, 1.9f * S), Quaternion.Euler(0f, 0f, 160f) * Quaternion.Euler(20f, 0f, 0f), new Vector3(0.35f * S, 2.6f * S, 0.35f * S), new Vector2(3f, 0f), new Vector2(3f, 4f), 16f);
            }
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;
            m = new Mesh { name = (rig == Spit ? "Spit Roaster" : "Smoker Stick") + (onFire ? " (On The Fire) " : " ") + (sticks & 63) };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.subMeshCount = 5;
            m.SetTriangles(wood, 0); m.SetTriangles(fib, 1); m.SetTriangles(bark, 2); m.SetTriangles(birch, 3); m.SetTriangles(birchBarkTris, 4);
            m.RecalculateBounds(); m.RecalculateTangents();
            meshes[key] = m;
            return m;
        }

        /// <summary>About where a cut on place k sits on the fire (from its floor's middle) - for the 3D view's places (RigView3D).</summary>
        public static Vector3 MeatAt(byte rig, int k) => rig == Smoker ? new Vector3((k - 1) * MeatSpread, SmokerRodY - StringDrop - 0.07f, 0f) : new Vector3((k - 1) * MeatSpread, SpitRodY, 0f);

        /// <summary>Puts a fire's rig and the meat on it under parent (named "Model", so CampfireModel.SetSky tells them the sky).</summary>
        public static void Show(Campfires.Fire f, Transform parent)
        {
            if (f.rig == None || parent == null) return;
            var rgo = new GameObject("Model");
            rgo.transform.SetParent(parent, false);
            rgo.AddComponent<MeshFilter>().sharedMesh = RigMesh(f.rig, true, f.rigSticks);
            var rr = rgo.AddComponent<MeshRenderer>();
            rr.sharedMaterials = Mats();
            rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float rodY = f.rig == Spit ? SpitRodY : SmokerRodY;
            for (int k = 0; k < Places; k++)
            {
                var s = f.rack[k];
                if (s.IsEmpty || !DroppedItems.LookFor(s, out var mesh, out var mats, out float scale, out _)) continue;
                float sc = scale * 0.85f;
                var b = mesh.bounds;
                // (on the spit stood up - 21:37 - its flat faces to the front and back, the rod through its middle, each a little tilted; its
                // longest way standing up and down, so the rod goes in through its long sides - 22:13, user: "ok flip the meats so the long side
                // is pierced"; it lay along the rod from 21:45. Then turned a quarter to the left, so its flat faces look along the rod and the
                // rod runs through them - 22:14, user: "turn them to the left one side". Hung square under the smoker)
                var rot = f.rig == Spit ? Quaternion.Euler(0f, -90f, 0f) * Quaternion.Euler(90f + (k - 1) * 12f, 0f, 0f) * (b.size.x > b.size.z ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.identity)
                                        : Quaternion.Euler(0f, 90f + k * 37f - 37f, 0f);
                // its middle on the rod (the spit), or its top just under the string's end (the smoker)
                Vector3 at = f.rig == Spit ? new Vector3((k - 1) * MeatSpread, rodY, 0f) : new Vector3((k - 1) * MeatSpread, rodY - StringDrop - b.extents.y * sc, 0f);
                var go = new GameObject("Model");
                go.transform.SetParent(parent, false);
                go.transform.localRotation = rot;
                go.transform.localScale = Vector3.one * sc;
                go.transform.localPosition = at - rot * (b.center * sc);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        /// <summary>A hash of what's on a fire's rig (for redrawing it when that changes).</summary>
        public static int Hash(Campfires.Fire f)
        {
            int h = f.rig * 97 + f.rigSticks;
            for (int k = 0; k < Places; k++) { var s = f.rack[k]; h = h * 31 + (s.IsEmpty ? 0 : System.HashCode.Combine(s.kind, s.uses, s.life & FoodState.StateMask)); }
            return h;
        }

        // a box standing up from foot along rot's up, size (x across, y long, z across): its long faces on the sheet from side0 (32 texels a
        // block along it), its ends from end0 (as CampfireModel's)
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 foot, Quaternion rot, Vector3 size, Vector2 side0, Vector2 end0, float sheet)
        {
            Vector3 h = size * 0.5f;
            Vector3 c = foot + rot * new Vector3(0f, h.y, 0f);
            for (int ax = 0; ax < 3; ax++)
                for (int s = 0; s < 2; s++)
                {
                    var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                    int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                    int b = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        var p = Vector3.zero;
                        p[ax] = s == 1 ? h[ax] : -h[ax];
                        p[a1] = (k == 1 || k == 2) ? h[a1] : -h[a1];
                        p[a2] = k >= 2 ? h[a2] : -h[a2];
                        v.Add(c + rot * p); n.Add(rot * nrm);
                        Vector2 t;
                        if (ax == 1) t = end0 + new Vector2((p.x + h.x) * 32f, (p.z + h.z) * 32f);
                        else { float across = ax == 0 ? p.z + h.z : p.x + h.x; t = side0 + new Vector2((p.y + h.y) * 32f, across * 32f); }
                        uv.Add(t / sheet);
                    }
                    var w0 = v[b + 1] - v[b]; var w1 = v[b + 2] - v[b];
                    bool flip = Vector3.Dot(Vector3.Cross(w0, w1), rot * nrm) < 0f;
                    if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                    else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                }
        }

        // ---- its picture (pack, hotbar): baked ahead for every mix of sticks (RigPictures, 2026-11-02 20:36, user: "bake the icons for it") -
        // one slot 64 across, over its 2 x 2 in the pack 128. Only if one's missing is the item's model photographed, as the campfire's was -
        // asked for while the GUI draws, that's put off to Campfires.Update (RenderPending), where a camera can render
        /// <summary>Its picture, of the sticks in its uses (laid: over its 2 x 2 in the pack), or null till it's made.</summary>
        public static Texture2D Icon(ItemKind k, byte uses = 0, bool laid = false)
        {
            byte rig = RigOf(k);
            if (rig == None) return null;
            var baked = RigPictures.Get(rig, laid, (byte)(uses & 63));
            if (baked != null) return baked;
            int key = (uses & 63) * 4 + rig;
            if (icons.TryGetValue(key, out var t) && t != null) return t;
            if (Event.current != null) { pending.Add(key); return null; }
            return Make(key);
        }
        /// <summary>Takes the pictures asked for while the GUI was drawing.</summary>
        public static void RenderPending()
        {
            if (pending.Count == 0) return;
            var keys = new List<int>(pending);
            pending.Clear();
            foreach (var k in keys) if (!icons.ContainsKey(k)) Make(k);
        }
        static Texture2D Make(int key)
        {
            if (failed.Contains(key)) return null;
            var t = Render((byte)(key & 3), (byte)(key >> 2), 128);
            if (t != null) icons[key] = t; else failed.Add(key);
            return t;
        }
        static Texture2D Render(byte rig, byte sticks, int size)
        {
            GameObject stage = null;
            RenderTexture rt = null;
            var before = RenderTexture.active;
            try
            {
                stage = new GameObject("Rig Icon Stage");
                stage.transform.position = new Vector3(0f, -5200f, 0f);
                var holder = new GameObject("Rig").transform;
                holder.SetParent(stage.transform, false);
                var go = new GameObject("Model");
                go.transform.SetParent(holder, false);
                go.transform.localRotation = Quaternion.Euler(0f, 0f, 38f) * Quaternion.Euler(0f, 20f, 0f);   // (tipped up corner to corner over its square)
                go.AddComponent<MeshFilter>().sharedMesh = RigMesh(rig, false, sticks);
                go.AddComponent<MeshRenderer>().sharedMaterials = Mats();
                CampfireModel.SetSky(holder, 1f);
                var light = new GameObject("Icon Light").AddComponent<Light>();
                light.transform.SetParent(stage.transform, false);
                light.transform.localPosition = new Vector3(-0.55f, 0.85f, -0.45f);
                light.type = LightType.Point; light.range = 3f; light.intensity = 2.2f;
                light.color = new Color(1f, 0.9f, 0.78f); light.shadows = LightShadows.None;
                var bounds = holder.GetComponentInChildren<MeshRenderer>().bounds;
                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = bounds.center + new Vector3(-1f, 0.62f, -1f);
                cam.transform.LookAt(bounds.center);
                float hx = 0f, hy = 0f;
                for (int k = 0; k < 8; k++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((k & 1) != 0 ? 1 : -1, (k & 2) != 0 ? 1 : -1, (k & 4) != 0 ? 1 : -1));
                    var lp = cam.transform.InverseTransformPoint(corner);
                    hx = Mathf.Max(hx, Mathf.Abs(lp.x)); hy = Mathf.Max(hy, Mathf.Abs(lp.y));
                }
                cam.orthographic = true; cam.aspect = 1f;
                cam.orthographicSize = Mathf.Max(hx, hy) * 1.06f;
                cam.nearClipPlane = 0.05f; cam.farClipPlane = 6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.allowHDR = false; cam.allowMSAA = false;
                rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var icon = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = Name(rig) + " Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                icon.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                icon.Apply();
                cam.targetTexture = null;
                return icon;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Couldn't render the {Name(rig)}'s picture ({e.Message}).");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (stage != null) { stage.SetActive(false); Object.Destroy(stage); }
            }
        }
    }
}
