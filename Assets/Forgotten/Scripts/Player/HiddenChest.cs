using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The little jewellery box hidden inside the player's chest, where a heart would be (2026-10-25, user: "hide this in the player
    /// model so it needs to be smaller", then "make it look kind of like a jewellery box"). It's the preview's "Hidden Jewellery Box"
    /// page: plain dark-red wood with a dull brass edge round the top and bottom (00:11, user: "less fancy"), four little brass feet,
    /// a small brass clasp with a keyhole, a flat lid (00:34), and a black abyss inside. 24 x 17 x 16 pixels, each 0.0125 model units
    /// (0.3 x 0.24 x 0.2) - inside the torso box (0.48 x 0.3 x 0.25) with a little room all round. The body is one solid box, plain velvet on top under the
    /// lid (00:12, "simplify the interior"). Every face is painted the way the page paints it (the same seeded noise, the same order).
    /// </summary>
    // (2026-10-25 19:48, user: "make the player texture and the chest texture one sheet so players can customize both"): the box's faces
    // are read from the player's own skin (PlayerSkin, 128 x 128) - three more unfolded boxes in its empty corner at the bottom right:
    //   ChestBox    [44, 108, 15, 10, 10]  the closed box: top = the lid's top, bottom = the body's underside, and round the sides each
    //               face 10 tall - the lid's 3 rows over the body's 7 (front = the clasp side)
    //   ChestInside [84, 108, 15, 0, 10]   its insides: "top" = the body's top under the lid (the abyss, seen from above), "bottom" = the
    //               lid's underside (seen from below with the lid shut)
    //   ChestFoot   [124, 108, 1, 1, 1]    one foot, all four feet show it
    // unfolded as every part of the body is (PlayerModel.SkinLayout, which lists them too, for the made normal map). Its bumps come from
    // the skin's normal map the same way. A skin with nothing painted there (made before the box was on the sheet) keeps the box's own
    // painted look (PaintAll, below - also what the starter skin's box was baked from).
    public static class HiddenChest
    {
        public static readonly int[] SheetBox = { 44, 108, 15, 10, 10 }, SheetInside = { 84, 108, 15, 0, 10 }, SheetFoot = { 124, 108, 1, 1, 1 };
        public const float Px = 0.02f;   // one of its pixels, in model units (00:50, user: "have the pixel density of the chest match the player": the skin's pixels are 0.02)
        const int W = 15, D = 10, Feet = 1, BH = 7;   // (15 x 11 x 10 of the player's pixels: 0.3 x 0.22 x 0.2, about what it was)
        static readonly int[] LidH = { 3 }, LidW = { 15 }, LidD = { 10 };   // (00:34, user: "flatten that top part": one flat slab, no raised panel)

        static readonly Color32 Wood = C(58, 52, 46), WoodDark = C(34, 31, 28), WoodLight = C(80, 74, 66),   // (00:53, user: "make the chest go with the player": pulled to his skin's near-neutral grey-brown)
            Gold = C(128, 112, 78), GoldLight = C(152, 136, 96), GoldDark = C(82, 72, 50),   // (dulled 00:53)   // (a dull brass since 00:11, "less fancy")
            Gem = C(40, 70, 150), GemLight = C(150, 190, 240), GemDark = C(18, 30, 80), Hole = C(10, 6, 4),
            Knot = C(26, 24, 21), GoldShine = C(182, 166, 124), Black = C(0, 0, 0),
            Worn = C(104, 98, 88), Scratch = C(92, 86, 78), Patina = C(78, 86, 72);
        static Color32 C(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        // ---- painting (the page's face() / wood() / bands() / rim() / corners(), in the page's order so the noise matches)
        static int seed;
        static float Rnd() { seed = (int)((seed * 16807L) % 2147483647L); return seed / 2147483647f; }
        class Face
        {
            public readonly int w, h; public readonly Color32[] px;
            public Face(int w, int h) { this.w = w; this.h = h; px = new Color32[w * h]; }
            // (x, y from the top-left, as the page's canvas)
            public void Set(int x, int y, Color32 c, float n = 6f) { Set(x, y, c, 1f, n); }
            // (shaded by f before the noise, as the page's shade())
            public void Set(int x, int y, Color32 c, float f, float n)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) return;
                float j = (Rnd() - 0.5f) * 2f * n;
                px[y * w + x] = new Color32(B(c.r * f + j), B(c.g * f + j), B(c.b * f + j * 0.8f), 255);
            }
            static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);
            // (00:38, user: "do a normal map for it"): the face's bumps from its own paint, the way PlayerModel makes the skin's - darker
            // sinks, lighter stands out, and the face's outer ring drops a little so its edges read rounded (the page's normalOf())
            public Texture2D NormalTexture()
            {
                const float Depth = 2.2f, Edge = 0.35f, Steep = 1f;
                float Hgt(int ix, int iy)
                {
                    ix = Mathf.Clamp(ix, 0, w - 1); iy = Mathf.Clamp(iy, 0, h - 1);
                    var c = px[iy * w + ix];
                    float v = (0.299f * c.r + 0.587f * c.g + 0.114f * c.b) / 255f * Depth;
                    if (w > 2 && h > 2 && (ix == 0 || iy == 0 || ix == w - 1 || iy == h - 1)) v -= Edge;
                    return v;
                }
                var outPx = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float dx = (Hgt(x + 1, y) - Hgt(x - 1, y)) / (x > 0 && x < w - 1 ? 2f : 1f);
                    float dy = (Hgt(x, y - 1) - Hgt(x, y + 1)) / (y > 0 && y < h - 1 ? 2f : 1f);   // (+ up the picture)
                    if (w > 2 && (x == 0 || x == w - 1)) dx = (x == 0 ? Edge : -Edge) + dx * 0.5f;
                    if (h > 2 && (y == 0 || y == h - 1)) dy = (y == 0 ? -Edge : Edge) + dy * 0.5f;
                    var n = new Vector3(-dx * Steep, -dy * Steep, 1f).normalized;
                    outPx[(h - 1 - y) * w + x] = new Color32(B((n.x * 0.5f + 0.5f) * 255f), B((n.y * 0.5f + 0.5f) * 255f), B((n.z * 0.5f + 0.5f) * 255f), 255);   // (Unity's rows run bottom up)
                }
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Hidden Chest Face Normal" };
                t.SetPixels32(outPx); t.Apply(false, true);
                return t;
            }
            // these pixels taken as a normal map as they are (linear, rows bottom up) - a face cut from the skin's normal map
            public Texture2D AsNormal()
            {
                var outPx = new Color32[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) outPx[(h - 1 - y) * w + x] = px[y * w + x];
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Hidden Chest Face Normal" };
                t.SetPixels32(outPx); t.Apply(false, true);
                return t;
            }
            public Texture2D Texture()
            {
                var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Hidden Chest Face" };
                var flipped = new Color32[w * h];   // (Unity's rows run bottom up)
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) flipped[(h - 1 - y) * w + x] = px[y * w + x];
                t.SetPixels32(flipped); t.Apply(false, true);
                return t;
            }
        }
        // (00:23, user: "fix up this texture"): long grain streaks running along the board, a knot on the bigger faces, and each face
        // shaded at its edges - its top edge catching the light, the others darker where it turns the corner
        // (00:35, user: "make it look worn"): a fixed scatter (the same on the page), 0..1023 for a pixel of a given face
        static int Wear(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)salt * 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 1023u);
            }
        }
        static int woodN, brassN;
        static readonly int[] WaveRow = { 0, 0, 0, 1, 1, 1, 1, 1, 0, 0, 0, 0, -1, -1, -1, -1, -1, 0 };
        // worn brass: green patina spots, and chips where it's come away to the dark wood
        static Color32 BrassWear(Color32 col, int x, int y, int salt, out float sh)
        {
            int r = Wear(x, y, salt); sh = 1f;
            if (r < 110) return Patina;
            if (r < 170) { sh = 0.9f; return WoodDark; }
            return col;
        }
        static void PaintWood(Face f, bool vertical)
        {
            int salt = ++woodN; bool big = f.w >= 12 && f.h >= 8;
            bool knot = f.w >= 12 && f.h >= 8; int kx = Mathf.FloorToInt(f.w * 0.7f), ky = f.h / 2;
            for (int y = 0; y < f.h; y++) for (int x = 0; x < f.w; x++)
            {
                int u = vertical ? y : x, v = vertical ? x : y;
                // (00:38, user: "keep the colour but make the wood look different"): flowing grain - fine dark lines that wave along
                // the board, a pale band beside each one, and open pores scattered between
                int vv = v + WaveRow[(u + (v / 5) * 4 + salt * 7) % 18], pos = ((vv % 5) + 5) % 5;
                Color32 col = pos == 0 ? WoodDark : (pos == 1 ? WoodLight : Wood);
                if (pos > 1 && Wear(x, y, salt + 500) < 30) col = WoodDark;
                if (knot) { int r = Mathf.Abs(x - kx) + Mathf.Abs(y - ky); if (r == 0) col = Knot; else if (r == 1) col = WoodDark; else if (r == 2) col = WoodLight; }
                float sh = y == 0 ? 1.18f : ((y == f.h - 1 || x == 0 || x == f.w - 1) ? 0.72f : 1f);
                // worn: edges and corners rubbed back to pale wood, scratches across the big faces, grime just inside the edges
                int e = Mathf.Min(Mathf.Min(x, y), Mathf.Min(f.w - 1 - x, f.h - 1 - y)), w = Wear(x, y, salt);
                bool corner = (x == 0 || x == f.w - 1) && (y == 0 || y == f.h - 1);
                if (e == 0 && (corner || w < 300)) { col = Worn; sh = 1f; }
                else if (big && e > 1 && (x - y * 2 + salt * 5 + 64) % 17 == 0 && w < 560) { col = Scratch; sh = 1f; }
                else if (e == 1 && w < 150) { col = WoodDark; sh = 0.8f; }
                f.Set(x, y, col, sh, 10f);   // (mottled like his skin since 00:53: ±10, was ±4)
            }
        }
        // crimson velvet; with rolls (for rings) on the floor
        // (fixed up 00:23): inside the rim the walls fall away into the dark - the back wall, which you look at over the front edge,
        // fades slowly; the front wall (the texture's top rows), seen edge on, is gone almost at once. With a lit wood lip when rim.
        static readonly Color32[] Depth = { C(34, 31, 28), C(23, 21, 19), C(14, 13, 12), C(7, 6, 6), C(2, 2, 2), C(0, 0, 0) };   // (greyed with the wood, 00:37)
        static void PaintAbyss(Face f, bool rim)
        {
            int o = rim ? 1 : 0;
            for (int y = 0; y < f.h; y++) for (int x = 0; x < f.w; x++)
            {
                if (rim && (x == 0 || y == 0 || x == f.w - 1 || y == f.h - 1)) { f.Set(x, y, WoodLight, 3f); continue; }
                int e = Mathf.Min(Mathf.Min(x - o, (f.w - 1 - o) - x), Mathf.Min((y - o) * 2, (f.h - 1 - o) - y));
                f.Set(x, y, Depth[Mathf.Min(e, 5)], 0f);
            }
        }
        // a gold edge along the chosen sides (lit from the top left)
        static void Trim(Face f, bool t, bool b, bool l, bool r)
        {
            int salt = 1000 + (++brassN); float sh;
            if (t) for (int x = 0; x < f.w; x++) { var c = BrassWear(x % 7 == 3 ? Gold : GoldLight, x, 0, salt, out sh); f.Set(x, 0, c, sh, 8f); }   // (bright, a few tarnished spots)
            if (b) for (int x = 0; x < f.w; x++) { var c = BrassWear(x % 6 == 2 ? Gold : GoldDark, x, f.h - 1, salt, out sh); f.Set(x, f.h - 1, c, sh, 8f); }   // (in shadow, a few worn bright ones)
            if (l) for (int y = 0; y < f.h; y++) f.Set(0, y, GoldLight, 5f);
            if (r) for (int y = 0; y < f.h; y++) f.Set(f.w - 1, y, GoldDark, 5f);
        }
        static void PaintGold(Face f) { int salt = 1000 + (++brassN); for (int y = 0; y < f.h; y++) for (int x = 0; x < f.w; x++) f.Set(x, y, Wear(x, y, salt) < 250 ? Patina : ((x + y) % 4 == 0 ? GoldLight : Gold), 5f); }
        static void Plate(Face f, int x0, int y0, int w, int h)
        {
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            { Color32 col = Gold; if (x == 0 || y == 0) col = GoldLight; if (x == w - 1 || y == h - 1) col = GoldDark; if (x == 0 && y == 0) col = GoldShine; else if (Wear(x, y, 2000 + x0) < 160) col = Patina; f.Set(x0 + x, y0 + y, col, 8f); }
        }
        // (00:29, user: "put it back on, just not on the top part"): brass edges round the body; the lid has none
        // (00:33, user: a trim round "the part of the lid above the trim on the lower part of the box"): a brass band round the lid's bottom edge
        static Face PanelFace(int w, int h, bool trimmed, bool lidBand = false) { var f = new Face(w, h); PaintWood(f, false); if (trimmed) Trim(f, true, true, false, false); if (lidBand) Trim(f, false, true, false, false); return f; }
        static Face GoldFace(int w, int h) { var f = new Face(w, h); PaintGold(f); return f; }

        static Dictionary<string, Texture2D> faces;
        static Dictionary<string, Texture2D> normals;
        static Dictionary<string, Material> mats;
        static Shader shader;

        static void PaintAll()
        {
            seed = 9; woodN = 0; brassN = 0;
            var F = new Dictionary<string, Face>();
            var bf = new Face(W, BH); PaintWood(bf, false); Trim(bf, true, true, false, false);   // (back since 00:29: the body keeps its brass edges)
            Plate(bf, 6, 1, 3, 3); bf.Set(7, 2, Black, 0f);   // (the clasp: a brass plate with its keyhole)
            for (int x = 6; x < 9; x++) bf.Set(x, 4, Wood, 0.6f, 3f);   // (and its shadow on the wood below)
            F["bodyFront"] = bf;
            F["bodyBack"] = PanelFace(W, BH, true);
            F["bodySide"] = PanelFace(D, BH, true);
            var bo = new Face(W, D); PaintWood(bo, true); F["bodyBottom"] = bo;
            // (00:12, user: "simplify the interior"): no hollow inside - the body's a solid box, its top plain velvet framed by the wood
            // (00:14, "make it a dark abyss on the inside"): past the wood rim the opening falls away into black
            var top = new Face(W, D); PaintAbyss(top, true); F["bodyTop"] = top;
            // the lid: one flat slab
            var lf = new Face(W, 3); PaintWood(lf, false); Trim(lf, false, true, false, false); Plate(lf, 7, 1, 1, 2); F["lidFront0"] = lf;   // (the clasp's tongue)
            F["lidBack0"] = PanelFace(W, 3, false, true);
            var lt = new Face(W, D); PaintWood(lt, true); F["lidTop0"] = lt;
            F["lidSide0"] = PanelFace(D, 3, false, true);
            var lu = new Face(W, D); PaintAbyss(lu, false); F["lidUnder"] = lu;
            F["footSide"] = GoldFace(1, 1);
            F["footTop"] = GoldFace(1, 1);
            // (the box's faces, as the meshes name them: each side its own, each foot face its own)
            F["bodyRight"] = F["bodyLeft"] = F["bodySide"];
            F["lidRight0"] = F["lidLeft0"] = F["lidSide0"];
            F["footRight"] = F["footLeft"] = F["footFront"] = F["footBack"] = F["footSide"];
            F["footBottom"] = F["footTop"];
            Keep(F, null);
        }

        // ---- the faces from the player's skin (2026-10-25) ----
        // Each face as the meshes take it: its picture left to right as seen from outside, top up; a top face with the front edge at the
        // top. The skin's tops are seen from above with the front edge at the bottom (as every part of the body), so a top is turned half
        // round coming off the sheet (and its bumps' sideways and up directions with it).
        static Texture2D skinSeen, normalSeen;
        /// <summary>The skin (and its normal map, null if there's none - then each face makes its own bumps) changed: the box's faces
        /// are read again from it (PlayerModel.SetSkin calls this).</summary>
        public static void SetSkin(Texture2D skin, Texture2D normal)
        {
            skinSeen = skin; normalSeen = normal;
            if (!FromSkin(skin, normal)) PaintAll();
            Refresh();
        }
        static bool FromSkin(Texture2D skin, Texture2D normal)
        {
            if (skin == null || skin.width != PlayerSkin.Size || skin.height != PlayerSkin.Size) return false;
            Color32[] px, npx = null;
            try { px = skin.GetPixels32(); if (normal != null && normal.width == PlayerSkin.Size && normal.height == PlayerSkin.Size) npx = normal.GetPixels32(); }
            catch (System.Exception) { return false; }   // (not readable)
            int S = PlayerSkin.Size;
            // nothing painted on the box's part of the sheet (a skin from before it was there): not from this skin
            bool any = false;
            for (int y = SheetBox[1]; y < SheetBox[1] + SheetBox[4] + SheetBox[3] && !any; y++)
                for (int x = SheetBox[0]; x < SheetBox[0] + 2 * (SheetBox[2] + SheetBox[4]) && !any; x++)
                    if (px[(S - 1 - y) * S + x].a > 0) any = true;
            if (!any) return false;
            var F = new Dictionary<string, Face>(); var N = new Dictionary<string, Face>();
            void Take(string name, RectInt r, int row0, int h, bool turn)
            {
                var f = new Face(r.width, h); Face n = npx != null ? new Face(r.width, h) : null;
                for (int y = 0; y < h; y++) for (int x = 0; x < r.width; x++)
                {
                    int sx = turn ? r.width - 1 - x : x, sy = turn ? h - 1 - y : y;
                    int i = (S - 1 - (r.y + row0 + sy)) * S + r.x + sx;
                    f.px[y * r.width + x] = px[i];
                    if (n != null) { var c = npx[i]; if (turn) { c.r = (byte)(255 - c.r); c.g = (byte)(255 - c.g); } c.a = 255; n.px[y * r.width + x] = c; }
                }
                F[name] = f; if (n != null) N[name] = n;
            }
            var bx = Net(SheetBox); var ins = Net(SheetInside); var ft = Net(SheetFoot);
            int lid = LidH[0];
            Take("lidTop0", bx[4], 0, D, true);
            Take("bodyBottom", bx[5], 0, D, false);
            Take("lidRight0", bx[2], 0, lid, false); Take("bodyRight", bx[2], lid, BH, false);
            Take("lidFront0", bx[0], 0, lid, false); Take("bodyFront", bx[0], lid, BH, false);
            Take("lidLeft0", bx[3], 0, lid, false); Take("bodyLeft", bx[3], lid, BH, false);
            Take("lidBack0", bx[1], 0, lid, false); Take("bodyBack", bx[1], lid, BH, false);
            Take("bodyTop", ins[4], 0, D, true);
            Take("lidUnder", ins[5], 0, D, false);
            Take("footTop", ft[4], 0, 1, false); Take("footBottom", ft[5], 0, 1, false);
            Take("footRight", ft[2], 0, 1, false); Take("footFront", ft[0], 0, 1, false); Take("footLeft", ft[3], 0, 1, false); Take("footBack", ft[1], 0, 1, false);
            Keep(F, npx != null ? N : null);
            return true;
        }
        // an unfolded box's faces on the sheet (x, y from the top-left): front, back, right (+x), left (-x), top, bottom - as PlayerModel's parts
        static RectInt[] Net(int[] l)
        {
            int ox = l[0], oy = l[1], w = l[2], h = l[3], d = l[4];
            return new[] { new RectInt(ox + d, oy + d, w, h), new RectInt(ox + 2 * d + w, oy + d, w, h), new RectInt(ox, oy + d, d, h),
                           new RectInt(ox + d + w, oy + d, d, h), new RectInt(ox + d, oy, w, d), new RectInt(ox + d + w, oy, w, d) };
        }
        // the faces kept as textures (the old ones let go), with their bumps: from the sheet's normal map, or each made from its own picture
        static void Keep(Dictionary<string, Face> F, Dictionary<string, Face> N)
        {
            var old = new HashSet<Texture2D>();   // (faces can share a texture: each let go once)
            if (faces != null) foreach (var t in faces.Values) if (t != null) old.Add(t);
            if (normals != null) foreach (var t in normals.Values) if (t != null) old.Add(t);
            foreach (var t in old) Object.Destroy(t);
            faces = new Dictionary<string, Texture2D>();
            normals = new Dictionary<string, Texture2D>();
            var done = new Dictionary<Face, (Texture2D, Texture2D)>();
            foreach (var kv in F)
            {
                if (!done.TryGetValue(kv.Value, out var pair))
                {
                    var tex = kv.Value.Texture();
                    var nt = N != null && N.TryGetValue(kv.Key, out var nf) ? nf.AsNormal() : kv.Value.NormalTexture();
                    pair = (tex, nt); done[kv.Value] = pair;
                    faces[kv.Key] = tex; normals[kv.Key] = nt;
                }
                else { faces[kv.Key] = pair.Item1; normals[kv.Key] = pair.Item2; }
            }
        }

        // one material per face name; Refresh puts the current faces on them (the skin can change while you play)
        static Material MatFor(string name)
        {
            if (mats.TryGetValue(name, out var m)) return m;
            m = new Material(shader) { name = "Hidden Chest " + name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1f);   // (00:38: its own bumps, at full strength like the body's)
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            mats[name] = m;
            Dress(name, m);
            return m;
        }
        static void Dress(string name, Material m)
        {
            if (faces == null || !faces.TryGetValue(name, out var t)) return;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", t);
            m.mainTexture = t;
            if (normals.TryGetValue(name, out var nt) && m.HasProperty("_BumpMap")) { m.SetTexture("_BumpMap", nt); m.EnableKeyword("_NORMALMAP"); }
        }
        static void Refresh() { if (mats != null) foreach (var kv in mats) if (kv.Value != null) Dress(kv.Key, kv.Value); }

        // A box w x h x d pixels, its centre at c (pixels, in the chest's own space), each face its own texture: the page's order
        // +x, -x, +y, -y, +z (front), -z (back). Each face's texture runs left to right as seen from outside, its top up.
        static readonly List<Renderer> made = new List<Renderer>();
        static void Box(Transform parent, Vector3 c, int w, int h, int d, string[] f)
        {
            var go = new GameObject("Chest Part");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = c * Px;
            Vector3 e = new Vector3(w, h, d) * (Px * 0.5f);
            // each face: its normal, the way right runs and the way up runs, seen from outside
            var faceDirs = new (Vector3 n, Vector3 r, Vector3 u)[]
            {
                (Vector3.right, Vector3.forward, Vector3.up), (Vector3.left, Vector3.back, Vector3.up),
                (Vector3.up, Vector3.right, Vector3.forward), (Vector3.down, Vector3.right, Vector3.back),
                (Vector3.forward, Vector3.left, Vector3.up), (Vector3.back, Vector3.right, Vector3.up),
            };
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var norms = new List<Vector3>(); var tans = new List<Vector4>();
            var mesh = new Mesh { name = "Hidden Chest Part", subMeshCount = 6 };
            var tris = new List<int[]>();
            for (int i = 0; i < 6; i++)
            {
                var (n, r, u) = faceDirs[i];
                Vector3 ctr = Vector3.Scale(n, e), R = Vector3.Scale(r, e), U = Vector3.Scale(u, e);
                R = r * Mathf.Abs(Vector3.Dot(R, r)); U = u * Mathf.Abs(Vector3.Dot(U, u));
                int b = verts.Count;
                verts.Add(ctr - R - U); verts.Add(ctr + R - U); verts.Add(ctr + R + U); verts.Add(ctr - R + U);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) norms.Add(n);
                // (for the normal map: the tangent runs along the texture's right, the bitangent up it)
                float hand = Vector3.Dot(Vector3.Cross(n, r), u) >= 0f ? 1f : -1f;
                for (int k = 0; k < 4; k++) tans.Add(new Vector4(r.x, r.y, r.z, hand));
                tris.Add(new[] { b, b + 3, b + 2, b, b + 2, b + 1 });   // (clockwise seen from outside: Unity's front faces)
            }
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetNormals(norms); mesh.SetTangents(tans);
            for (int i = 0; i < 6; i++) mesh.SetTriangles(tris[i], i);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var ms = new Material[6]; for (int i = 0; i < 6; i++) ms[i] = MatFor(f[i]);
            mr.sharedMaterials = ms;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;   // (inside the body: it casts nothing)
            mr.receiveShadows = false;
            made.Add(mr);
        }

        /// <summary>Builds it under <paramref name="parent"/> (the chest bone), its middle at <paramref name="centre"/> (model units);
        /// the renderers made go into <paramref name="renderers"/> (to hide with the body). Returns the lid's hinge (turn it about x
        /// to open: negative lifts the front).</summary>
        public static Transform Build(Transform parent, Vector3 centre, Shader withShader, List<Renderer> renderers)
        {
            shader = withShader != null ? withShader : (Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit"));
            if (faces == null && !FromSkin(skinSeen != null ? skinSeen : PlayerSkin.Texture, skinSeen != null ? normalSeen : PlayerSkin.Normal)) PaintAll();
            if (mats == null) mats = new Dictionary<string, Material>();
            made.Clear();
            var root = new GameObject("Hidden Jewellery Box").transform;
            root.SetParent(parent, false);
            int lidTotal = 0; foreach (int h in LidH) lidTotal += h;
            root.localPosition = centre - new Vector3(0f, (Feet + BH + lidTotal) * 0.5f * Px, 0f);   // (its own origin at its feet)
            // four little gold feet at the corners
            foreach (var c in new[] { new[] { 1, 1 }, new[] { -1, 1 }, new[] { 1, -1 }, new[] { -1, -1 } })
                Box(root, new Vector3(c[0] * (W / 2f - 1f), Feet / 2f, c[1] * (D / 2f - 1f)), 1, Feet, 1, new[] { "footRight", "footLeft", "footTop", "footBottom", "footFront", "footBack" });
            // the body: one solid box (00:12, "simplify the interior") - lift the lid and it's velvet on top
            Box(root, new Vector3(0f, Feet + BH / 2f, 0f), W, BH, D, new[] { "bodyRight", "bodyLeft", "bodyTop", "bodyBottom", "bodyFront", "bodyBack" });
            // the lid on its hinge at the back top edge
            var hinge = new GameObject("Hidden Jewellery Box Lid").transform;
            hinge.SetParent(root, false);
            hinge.localPosition = new Vector3(0f, Feet + BH, -D / 2f) * Px;
            float y = 0f;
            for (int i = 0; i < LidH.Length; i++)
            {
                Box(hinge, new Vector3(0f, y + LidH[i] / 2f, D / 2f), LidW[i], LidH[i], LidD[i],
                    new[] { "lidRight" + i, "lidLeft" + i, "lidTop" + i, i == 0 ? "lidUnder" : "lidTop" + i, "lidFront" + i, "lidBack" + i });
                y += LidH[i];
            }
            if (renderers != null) renderers.AddRange(made);
            return hinge;
        }
    }
}
