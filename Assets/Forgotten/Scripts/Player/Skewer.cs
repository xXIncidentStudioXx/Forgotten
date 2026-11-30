using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The skewer (2026-10-30 00:47, user: "lets make it so the medium stick can be use as a scur for the raw meats so we can cook them over
    /// the fire"; chose "load it, then hold it over the fire"). A sharpened medium stick - a fallen Medium Stick, or a Crude Medium Stick of
    /// either wood, whittled to a point (SharpStick; 00:58, user: "make it a sharpend medium stick" - it was a plain one till then) - and a
    /// piece of raw meat on the making grid: the meat pushed onto its point. Cooking on it wears the point by 1, as every use of it does. Held to a lit campfire with Right
    /// Mouse held for CookSeconds, the meat cooks on it; right-clicked anywhere else, the meat slides off into your pack and the stick is a
    /// plain stick again.
    ///
    /// Not a new kind of item: it's the stick, with the meat kept in its ItemStack.inside (as a backpack keeps its page) - so it's saved as
    /// it is, the meat keeps its own species, cut and freshness (FoodState goes over what's inside, too - Inventory.VisitCarried), and a
    /// loaded one doesn't stack (ItemStack.Max, Same). Nothing is made from a loaded one on the grid (Inventory.Made), and it doesn't burn in
    /// a campfire's menu (Campfires.FuelOf).
    ///
    /// Its looks: dropped, the stick's look with the meat's slice run onto it near its far end (DroppedItems); held, the same slice on the
    /// held stick (AddMeat, PlayerModel); its picture the stick's with the meat's picture laid over its far end (Icon).
    ///
    /// One piece again since 19:16 (user: "Lets make it one meat on the stick" - MaxPieces 1); from 18:53 to 19:16, up to three pieces (2026-10-31 18:53, user: "Lets make squired meat on a stick"; chose: several pieces on one stick, bake its pictures,
    /// and the items page): a skewer with room and another piece of raw meat on the grid, the piece pushed on behind the others (MaxPieces);
    /// they're kept in inside[0..2], the first nearest the point. Held over the fire every piece that can cook goes a stage further; taken off,
    /// all of them slide off. Its models show every piece, a little apart, back from the point; its picture is the sharpened stick's with each
    /// piece's baked picture (SkewerArt - the meat's model turned as it sits on the stick, at that picture's angle and size) laid along it.
    /// </summary>
    public static class Skewer
    {
        /// <summary>How long it's held over a lit fire for the meat on it to cook (Right Mouse held - BlockInteractor.HoldPick).</summary>
        public const float CookSeconds = 4f;
        /// <summary>Durability.LookOf for a loaded one: 400 + (cooked 12) + species × 3 + cut - its dropped and held looks kept apart by it.</summary>
        public const int LookBase = 400;
        /// <summary>How many pieces of meat one stick takes: one (2026-10-31 19:16, user: "Lets make it one meat on the stick" - it was three from
        /// 18:53). The code still keeps the pieces as a list, so this is the one place to change it.</summary>
        public const int MaxPieces = 1;

        static readonly Dictionary<(Texture, int), Texture2D> icons = new Dictionary<(Texture, int), Texture2D>();
        static readonly Dictionary<(int, int, int), Texture2D> pieces = new Dictionary<(int, int, int), Texture2D>();
        static readonly Dictionary<(Mesh, int, float), (Mesh, Material[])> heldMeat = new Dictionary<(Mesh, int, float), (Mesh, Material[])>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { MadeCache.Clear(icons); MadeCache.Clear(pieces); foreach (var v in heldMeat.Values) if (v.Item1 != null) Object.Destroy(v.Item1); heldMeat.Clear(); }

        /// <summary>Is this kind a medium stick (the ones that make a skewer)?</summary>
        public static bool IsStickKind(ItemKind k) => k == ItemKind.Stick || k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeBirchMediumStick;
        /// <summary>Is it a medium stick with meat on it?</summary>
        public static bool Loaded(ItemStack s) => !s.IsEmpty && IsStickKind(s.kind) && s.inside != null && s.inside.Length > 0 && !s.inside[0].IsEmpty;
        /// <summary>How many pieces are on it (0 - MaxPieces).</summary>
        public static int Count(ItemStack s)
        {
            if (!Loaded(s)) return 0;
            int n = 0;
            for (int i = 0; i < s.inside.Length && i < MaxPieces; i++) if (!s.inside[i].IsEmpty) n++;
            return n;
        }
        /// <summary>The k-th piece on it, the first nearest the point (empty if there's none).</summary>
        public static ItemStack Piece(ItemStack s, int k) => k >= 0 && k < Count(s) ? s.inside[k] : default;
        /// <summary>Can this take a piece of meat (a sharpened medium stick with room on it - one with meat on it too, up to MaxPieces - 2026-10-31)?</summary>
        public static bool CanCarry(ItemStack s) => !s.IsEmpty && IsStickKind(s.kind) && SharpStick.Is(s) && Count(s) < MaxPieces;
        /// <summary>Can this go on a skewer (raw meat)?</summary>
        public static bool Takes(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.RawMeat;
        /// <summary>The meat on it - the first piece (empty if there's none).</summary>
        public static ItemStack Meat(ItemStack s) => Loaded(s) ? s.inside[0] : default;
        /// <summary>Is any of the meat on it still raw?</summary>
        public static bool Raw(ItemStack s) { for (int i = 0; i < Count(s); i++) if (s.inside[i].kind == ItemKind.RawMeat) return true; return false; }
        /// <summary>Can any of the meat on it cook further over a fire (raw, cooked or well done - not burnt; 2026-10-30 01:22)?</summary>
        public static bool CanRoast(ItemStack s) { for (int i = 0; i < Count(s); i++) if (BeastItems.Cooks(s.inside[i])) return true; return false; }
        /// <summary>One stick with one more piece of the meat on it, behind those already there (a new array: never one shared with another stack).</summary>
        public static ItemStack Load(ItemStack stick, ItemStack meat)
        {
            var k = stick.With(1);
            int n = Count(stick);
            var all = new ItemStack[n + 1];
            for (int i = 0; i < n; i++) all[i] = stick.inside[i];
            all[n] = meat.With(1);
            k.inside = all;
            return k;
        }
        /// <summary>The stick with nothing on it.</summary>
        public static ItemStack Plain(ItemStack s) { var p = s; p.inside = null; return p; }
        /// <summary>Every piece on it that can cook a stage further does (BeastItems.Cooked - raw to cooked, then well done, then burnt; its species,
        /// cut and freshness kept).</summary>
        public static void Roast(ref ItemStack s)
        {
            if (!CanRoast(s)) return;
            int n = Count(s);
            var all = new ItemStack[n];   // (a new array: never one shared with another stack)
            for (int i = 0; i < n; i++)
            {
                var m = s.inside[i];
                if (BeastItems.Cooks(m)) { m = BeastItems.Cooked(m); m.count = 1; }
                all[i] = m;
            }
            s.inside = all;
        }
        /// <summary>"Small Crude Cut of Raw Beef on a Sharpened Medium Stick"; two or three alike, "... x3 on a ..."; mixed, "3 Pieces of Meat on a ...".</summary>
        public static string NameOf(ItemStack s)
        {
            int n = Count(s);
            string first = Meat(s).Name;
            if (n <= 1) return first + " on a " + Plain(s).Name;
            bool alike = true;
            for (int i = 1; i < n; i++) if (s.inside[i].Name != first) alike = false;
            return (alike ? first + " x" + n : n + " Pieces of Meat") + " on a " + Plain(s).Name;
        }
        /// <summary>Its look's id (Durability.LookOf).</summary>
        public static int LookId(ItemStack s)
        {
            int n = Count(s);
            if (n <= 1) return PieceLook(Meat(s));
            unchecked
            {
                int h = 17;
                for (int i = 0; i < n; i++) h = h * 7919 + PieceLook(s.inside[i]);
                return 100000 + (h & 0x3FFFFFFF) % 1000000000;   // (several pieces: well clear of every other look's ids)
            }
        }
        static int PieceLook(ItemStack m)
        {
            if (m.kind == ItemKind.SpoiledMeat) return LookBase + 60;   // (meat gone to Spoiled Meat on the stick - 2026-10-30 03:22: its own look)
            int kind = BeastItems.LookOf(m);
            if (kind >= 4) return LookBase + 100 + BeastItems.MeatStage(m) * 6 + (kind - 4) * 3 + BeastItems.Cut(m) + FoodState.Stage(m) * 1000;   // (Spider and Monster Meat - their own ids, 2026-11-08 03:28)
            return LookBase + BeastItems.MeatStage(m) * 12 + kind * 3 + BeastItems.Cut(m) + FoodState.Stage(m) * 1000;   // (and stale or rotten - 2026-10-30 03:44)   // (its stage: raw, cooked, well done, burnt)
        }

        /// <summary>Where a piece sits on a stick's mesh, and how it's turned: along its longest way (axis, toward its +end), along (1.045: the held
        /// stick's) of the way along, back toward the handle by back (the second and third pieces - Gap), on the middle of its section; the
        /// slice's flat face across the stick, the stick through it.</summary>
        public static Matrix4x4 MeatOn(Bounds stick, int axis, float meatScale, Bounds meat, float along = 1.045f, float back = 0f)
        {
            var at = stick.center;
            at[axis] = stick.min[axis] + stick.size[axis] * along - back;   // (2026-10-30 01:31, user: "and put it on the tip" - 1.045 for the held stick, whose bounds stop at the stick's end: just past it, run onto the whittled point (SharpStick.PointMesh, its own child), the tip through it; 0.88 from 01:21, "put the meat closer to the end"; 0.72 before)
            var dir = Vector3.zero; dir[axis] = 1f;
            var turn = Quaternion.FromToRotation(Vector3.up, dir);
            return Matrix4x4.TRS(at - turn * (meat.center * meatScale), turn, Vector3.one * meatScale);
        }
        /// <summary>How far a small cut sits further toward the point than the others (in the stick mesh's units): a third of its own width
        /// across - so it rides up onto the point instead of leaving it bare (2026-10-31 19:43, user: "Lets slide the small cuts forward some").
        /// 0 for a medium or large cut, or Spoiled Meat.</summary>
        public static float Forward(ItemStack meat, Bounds bounds, float meatScale) =>
            (meat.kind == ItemKind.RawMeat || meat.kind == ItemKind.CookedMeat) && BeastItems.Cut(meat) == 0 ? Mathf.Max(bounds.size.x, bounds.size.z) * meatScale * SmallForward : 0f;
        /// <summary>A small cut's slide toward the point, of its own width (Forward); and in its picture, of its piece picture's size (Icon).</summary>
        public const float SmallForward = 0.17f, SmallForwardPic = 0.08f;   // (half of 19:43's 0.33 / 0.15 - 19:45, user: "Slide it back some")
        /// <summary>How far apart pieces sit on the stick (in the stick mesh's units): a third of a piece across - room to see each, as in its picture.</summary>
        public static float Gap(Bounds meat, float meatScale) => Mathf.Max(meat.size.x, meat.size.z) * meatScale * 0.36f;

        /// <summary>Puts the meat on a stick drawn by its own renderer (in the hand): a child beside it with every piece's slice (one mesh), in
        /// the meat's own dropped materials, run onto the stick's far end along axis 2 (the hand's forward), the first nearest the point.
        /// size: a slice's scale (the held meat's). The renderer made, or null.</summary>
        public static MeshRenderer AddMeat(Transform stick, Mesh shaft, ItemStack s, float size, bool shown)
        {
            if (stick == null || shaft == null || !Loaded(s)) return null;
            var key = (shaft, LookId(s), size);
            if (!heldMeat.TryGetValue(key, out var made) || made.Item1 == null)
            {
                var join = new List<CombineInstance>(); var mats = new List<Material>();
                float back = 0f;
                for (int i = 0; i < Count(s); i++)
                {
                    if (!DroppedItems.LookFor(s.inside[i], out Mesh meatMesh, out Material[] meatMats) || meatMesh == null || meatMats == null) continue;
                    var m = MeatOn(shaft.bounds, 2, size, meatMesh.bounds, 1.045f, back - Forward(s.inside[i], meatMesh.bounds, size));   // (a small cut further up the point - 19:43)
                    for (int k = 0; k < meatMesh.subMeshCount; k++) join.Add(new CombineInstance { mesh = meatMesh, subMeshIndex = k, transform = m });
                    for (int k = 0; k < meatMesh.subMeshCount; k++) mats.Add(meatMats[Mathf.Min(k, meatMats.Length - 1)]);
                    back += Gap(meatMesh.bounds, size);
                }
                if (join.Count == 0) return null;
                var mesh = new Mesh { name = "Skewered Meat" };
                mesh.CombineMeshes(join.ToArray(), false, true);
                mesh.RecalculateBounds();
                if (heldMeat.Count > 64) { foreach (var v in heldMeat.Values) if (v.Item1 != null) Object.Destroy(v.Item1); heldMeat.Clear(); }
                made = (mesh, mats.ToArray());
                heldMeat[key] = made;
            }
            var go = new GameObject("Skewered Meat");
            go.transform.SetParent(stick, false);
            go.AddComponent<MeshFilter>().sharedMesh = made.Item1;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = made.Item2;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.forceRenderingOff = !shown;
            return r;
        }

        /// <summary>
        /// Its picture: the stick's own (baseIcon - its sharpened pack or hotbar picture) with each piece's baked picture (SkewerArt: the
        /// meat's model as it sits on that picture's stick) laid along the stick's line - the first just back from the point, each next a third
        /// of a piece further back - back to front, the stick drawn again where it comes out of a piece's face toward the point. Stale or rotten
        /// meat has it worked into its piece (RotOverlay). Null if a picture can't be read.
        /// </summary>
        public static Texture2D Icon(Texture baseIcon, ItemStack s)
        {
            if (baseIcon == null || !Loaded(s)) return null;
            var key = (baseIcon, LookId(s));
            if (icons.TryGetValue(key, out var have)) return have;
            Texture2D made = null;
            try { made = MakeIcon(baseIcon as Texture2D, s); }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't draw the skewer's picture: {e.Message}"); }
            MadeCache.Trim(icons, k => k.Item1 == null);
            icons[key] = made;
            return made;
        }

        // which baked atlas suits this stick picture: the fallen stick's (0 one slot, 1 tall) or a crude one's (2, 3)
        static int WhichArt(Texture2D src, ItemKind k) => (k == ItemKind.Stick ? 0 : 2) + (src.height > src.width * 1.5f ? 1 : 0);

        // one piece's picture, cut from its atlas - stale or rotten worked into it
        static Texture2D PieceIcon(int which, ItemStack meat)
        {
            int cell = SkewerArt.CellOf(meat), stage = FoodState.Kept(meat) ? FoodState.Stage(meat) : 0;
            bool frozen = FoodState.Frozen(meat);   // (frosted over - 2026-11-06)
            var key = (which, cell, stage + (frozen ? 10 : 0));
            if (pieces.TryGetValue(key, out var have) && have != null) return have;
            var atlas = SkewerArt.Atlas(which);
            if (atlas == null) return null;
            int size = SkewerArt.Cell(which), cx = cell % 7, cy = cell / 7;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Skewer Piece " + which + "." + cell, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(atlas.GetPixels(cx * size, atlas.height - (cy + 1) * size, size, size));   // (the atlas's rows from its top)
            t.Apply();
            if (stage > 0 || frozen) t = RotOverlay.For(t, stage, frozen) ?? t;
            pieces[key] = t;
            return t;
        }

        static Texture2D MakeIcon(Texture2D src, ItemStack s)
        {
            if (src == null || !src.isReadable) return null;
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            // the stick's pixels: their middle, and the way they run (as SharpStick finds them)
            double sx = 0, sy = 0, n = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f) { sx += x + 0.5; sy += y + 0.5; n++; }
            if (n < 4) return null;
            float mx = (float)(sx / n), my = (float)(sy / n);
            double cxx = 0, cyy = 0, cxy = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f) { float dx = x + 0.5f - mx, dy = y + 0.5f - my; cxx += dx * dx; cyy += dy * dy; cxy += dx * dy; }
            float ang = 0.5f * Mathf.Atan2((float)(2 * cxy), (float)(cxx - cyy));
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            if (dir.x + dir.y < 0f) dir = -dir;   // (towards the point: up and to the right - y is up in a texture)
            float tMax = float.MinValue, tMin = float.MaxValue;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f)
                    { float t = Vector2.Dot(new Vector2(x + 0.5f - mx, y + 0.5f - my), dir); tMax = Mathf.Max(tMax, t); tMin = Mathf.Min(tMin, t); }
            float first = tMax - 0.85f * (tMax - tMin) / 3f * 0.75f;   // (the first piece: just back from the point - most of a point's length)
            int which = WhichArt(src, s.kind);
            var outPx = (Color[])px.Clone();
            for (int k = Count(s) - 1; k >= 0; k--)   // (the back one first)
            {
                var piece = PieceIcon(which, s.inside[k]);
                if (piece == null) continue;
                int size = piece.width;
                var pp = piece.GetPixels();
                float tc = first - 0.3f * size * k;
                var pm = s.inside[k];
                if ((pm.kind == ItemKind.RawMeat || pm.kind == ItemKind.CookedMeat) && BeastItems.Cut(pm) == 0) tc += SmallForwardPic * size;   // (a small cut further up the point - 19:43)
                var c = new Vector2(mx, my) + dir * tc;
                int x0 = Mathf.FloorToInt(c.x - size * 0.5f + 0.5f), y0 = Mathf.FloorToInt(c.y - size * 0.5f + 0.5f);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int tx = x0 + x, ty = y0 + y;
                        if (tx < 0 || ty < 0 || tx >= w || ty >= h) continue;
                        var col = pp[y * size + x];
                        if (col.a <= 0.01f) continue;
                        var under = outPx[ty * w + tx];
                        outPx[ty * w + tx] = new Color(Mathf.Lerp(under.r, col.r, col.a), Mathf.Lerp(under.g, col.g, col.a), Mathf.Lerp(under.b, col.b, col.a), Mathf.Max(under.a, col.a));
                    }
                // (the stick coming out of its front face, toward the point: over it again - the meat run onto it)
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        var o = px[y * w + x];
                        if (o.a <= 0.01f) continue;
                        float t = Vector2.Dot(new Vector2(x + 0.5f - mx, y + 0.5f - my), dir);
                        if (t > tc + 1.5f && t < tc + size) outPx[y * w + x] = o;
                    }
            }
            var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + " (Skewer)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t2.SetPixels(outPx); t2.Apply();
            return t2;
        }
    }
}
