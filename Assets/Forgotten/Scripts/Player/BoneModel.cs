using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// A bone's model (2026-10-29 17:59: bones, from butchering a body). Made like the sticks since 20:53 (user: "Go back and make it like the
    /// sticks" - it was a pixel outline built up like the meat slices, 19:51 - 20:53): lying on the ground along x, a square-cut shaft as
    /// slim as a stick of its length, a knuckle at each end - two square blocks side by side, standing a little proud of the shaft - every
    /// face laid with whole square pixels, two a sixteenth, the way the sticks' bark is (never stretched): pale hard bone along its length, a faint grain
    /// running with it, a pit now and then; the knuckles' ends dark spongy marrow (20:58, user: "The textures are inverted" - the ends were
    /// the paler, a grid of hard bone, the length the darker). The large 20 sixteenths long (the Large
    /// Stick's length), at the crude sticks' scale (DroppedItems); the medium half of it, snapped (21:10); the small a piece of its shaft. The mesh in blocks, its underside on y = 0, centred.
    /// </summary>
    public static class BoneModel
    {
        // the large bone's (in sixteenths): its length, its shaft across, its knuckles' size and length; the medium is half of it, snapped
        // (MediumLen: one knuckled end, the shaft to the break), the small a piece of the shaft, broken both ends (SmallLen)
        const float Len = 20f, Shaft = 2f, KnuckleSize = 2.4f, KnuckleLen = 2.4f, MediumLen = 10f, SmallLen = 5f;
        // a break's splinters: how far each of the shaft's end's 4 x 4 pixels sticks out of it (sixteenths; rows bottom to top, -z to +z) -
        // ragged round the edge, the middle hollow (its marrow showing, on the shaft's own end)
        static readonly float[,] BreakA = { { 1.5f, 1f, 0.5f, 1f }, { 1f, 0f, 0f, 0.5f }, { 0.5f, 0f, 0f, 1f }, { 1f, 0.5f, 0f, 1.5f } };
        static readonly float[,] BreakB = { { 0.5f, 1.5f, 1f, 0f }, { 1f, 0f, 0f, 1f }, { 0f, 0f, 0f, 1.5f }, { 1f, 0.5f, 1f, 0.5f } };
        const float Px = 2f;   // (pixels a sixteenth)
        const int Tile = 32;   // (the bone's sheet: 0 - 31 its surface, 32 - 63 its ends)

        static readonly Mesh[] meshes = new Mesh[3];
        static Texture2D tex;
        static readonly Texture2D[] icons = new Texture2D[3];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { for (int i = 0; i < 3; i++) { meshes[i] = null; icons[i] = null; } tex = null; }

        /// <summary>Which size a bone kind is (0 small, 1 medium, 2 large; -1: not a bone).</summary>
        public static int SizeOf(ItemKind k) => k == ItemKind.SmallBone ? 0 : k == ItemKind.MediumBone ? 1 : k == ItemKind.LargeBone ? 2 : -1;

        /// <summary>Its mesh, in blocks. Large: the shaft and its knuckles, two each end. Medium (21:10, user: "lets have the mediu. Bone be a
        /// snaped in half large bome and the small bone a piece of the medium bone"): half of it - one end's knuckles, the shaft to a ragged
        /// break. Small: a piece of that shaft, broken both ends.</summary>
        public static Mesh Build(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (meshes[size] != null) return meshes[size];
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float t = Shaft, k = KnuckleSize, kl = KnuckleLen;
            float L = size == 2 ? Len : size == 1 ? MediumLen : SmallLen;
            float lo = -L * 0.5f, hi = L * 0.5f;   // (the shaft's ends, then: inside the knuckles' where there are some)
            int which = 1;
            float w = k * 0.75f;
            // the knuckles: two at an end, side by side, touching, a little proud of the shaft, one a touch lower; only the outermost end of
            // each shows its marrow (the large both ends, the medium its -x end)
            foreach (float ex in new[] { -1f, 1f })
            {
                if (size == 0 || (size == 1 && ex > 0)) continue;
                foreach (float side in new[] { -1f, 1f })
                {
                    float kk = side > 0 ? k : k * 0.9f;
                    Box(v, n, uv, tris, new Vector3(ex * (L * 0.5f - kl * 0.5f), kk * 0.5f, side * w * 0.5f), new Vector3(kl, kk, w), which++, (int)ex);
                }
                if (ex < 0) lo += kl; else hi -= kl;
            }
            // the shaft - meeting the knuckles, not going into them (21:00, user: "No i can see thru the model": faces in the same planes
            // fought, flickering through); a broken end shows its marrow (outward: +1 its +x end, 2 both)
            int brokenEnds = size == 2 ? 0 : size == 1 ? 1 : 2;
            Box(v, n, uv, tris, new Vector3((lo + hi) * 0.5f, t * 0.5f, 0f), new Vector3(hi - lo, t, t), 0, brokenEnds);
            // and its splinters, out of each break
            if (size <= 1) Break(v, n, uv, tris, hi, 1f, BreakA, ref which);
            if (size == 0) Break(v, n, uv, tris, lo, -1f, BreakB, ref which);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            var m = new Mesh { name = "Bone " + size };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            meshes[size] = m;
            return m;
        }

        // a break's splinters out of the shaft's end at x (going dir): a little column out of each of its pixels, as far as the pattern says,
        // pale bone at the tips
        static void Break(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, float x, float dir, float[,] pattern, ref int which)
        {
            float cell = Shaft / 4f;
            for (int row = 0; row < 4; row++)
                for (int col = 0; col < 4; col++)
                {
                    float h = pattern[row, col];
                    if (h <= 0f) continue;
                    Box(v, n, uv, tris, new Vector3(x + dir * h * 0.5f, (row + 0.5f) * cell, -Shaft * 0.5f + (col + 0.5f) * cell), new Vector3(h, cell, cell), which++, 0);
                }
        }

        // a box (centre c, size s, in sixteenths): each face laid with whole pixels, two a sixteenth, from its own spot on the sheet (which) - its
        // long faces' pixels along x with the grain; a knuckle's outer end (outward: -1, +1; 0 for the shaft) the marrow's square
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 c, Vector3 s, int which, int outward)
        {
            var h = s * 0.5f;
            for (int ax = 0; ax < 3; ax++)
                for (int sg = 0; sg < 2; sg++)
                {
                    var nrm = Vector3.zero; nrm[ax] = sg == 1 ? 1f : -1f;
                    // (u along x for the long faces - the grain; for the ends, along z)
                    int ua = ax == 0 ? 2 : 0, va = ax == 1 ? 2 : 1;
                    float nu = Mathf.Max(1f, Mathf.Round(s[ua] * Px)), nv = Mathf.Max(1f, Mathf.Round(s[va] * Px));
                    bool end = ax == 0 && (outward == 2 || (outward != 0 && (sg == 1) == (outward > 0)));   // (a knuckle's outer end only; a break's end - 2: both ends)
                    float u0 = end ? Tile + ((which * 7) % Mathf.Max(1, Tile + 1 - (int)nu)) : (which * 5 + ax * 9 + sg * 3) % Mathf.Max(1, Tile + 1 - (int)nu);
                    float v0 = ((which * 11 + ax * 5 + sg * 13) % Mathf.Max(1, Tile + 1 - (int)nv));
                    int b = v.Count;
                    for (int q = 0; q < 4; q++)
                    {
                        float ku = (q == 1 || q == 2) ? 1f : 0f, kv = q >= 2 ? 1f : 0f;
                        var p = Vector3.zero;
                        p[ax] = sg == 1 ? h[ax] : -h[ax];
                        p[ua] = (ku - 0.5f) * s[ua]; p[va] = (kv - 0.5f) * s[va];
                        v.Add((c + p) / 16f); n.Add(nrm);
                        uv.Add(new Vector2((u0 + ku * nu) / (2f * Tile), (v0 + kv * nv) / Tile));
                    }
                    bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                    if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                    else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                }
        }

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);

        // smooth value noise over a lattice `scale` across (its stains - 2026-10-30 01:53)
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        /// <summary>The bone's sheet, 64 x 32, point-sampled: its surface (0 - 31) - pale hard bone, a faint grain along it, a pit now and
        /// then - and its ends (32 - 63): dark spongy marrow, full of holes, a fleck of bone here and there.</summary>
        public static Texture2D Texture(int size = 0)
        {
            if (tex != null) return tex;
            const int W = 2 * Tile, H = Tile;
            var px = new Color[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float r = Hash(x, y, 7);
                    Color c;
                    if (x < Tile)
                    {
                        // (old yellowed bone, muted and grained as the other items since 2026-10-30 01:53, user: "lets make the bones fit better as
                        // well" - it was a bright clean ivory)
                        float g = 0.64f + 0.08f * Hash(x / 3, y, 9) - (y % 4 == 0 ? 0.035f : 0f);   // (a faint grain along it)
                        c = new Color(g * 0.98f, g * 0.9f, g * 0.74f) * (0.95f + 0.1f * Hash(x, y, 13));   // (each pixel a little lighter or darker)
                        if (Noise(x, y, 15, 5f) > 0.62f) c = Color.Lerp(c, new Color(0.42f, 0.36f, 0.27f), 0.3f);   // (a faint stain)
                        if (r > 0.975f) c = new Color(0.46f, 0.4f, 0.32f);                       // (a pit, now and then)
                        else if (r > 0.93f) c *= 0.93f;
                    }
                    else
                    {
                        float g = 0.38f + 0.1f * Hash(x / 2, y / 2, 11);                          // (spongy marrow, dark)
                        c = new Color(g * 0.95f, g * 0.8f, g * 0.62f);
                        if (r > 0.7f) c = new Color(0.22f, 0.17f, 0.13f);                        // (its holes)
                        else if (r < 0.12f) c = new Color(0.56f, 0.5f, 0.4f);                    // (a fleck of bone in it)
                    }
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { name = "Bone", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        /// <summary>Its one-slot picture (64 x 64), baked from this model and its sheet as every model item's is (21:13, user: "Ok lets
        /// bake icons from the model like every other item" - they were drawn by hand in BeastItems' pixel rows); null if it won't load.</summary>
        public static Texture2D Icon(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (icons[size] != null) return icons[size];
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = (size == 0 ? "Small" : size == 1 ? "Medium" : "Large") + " Bone Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng[size]))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return icons[size] = t;
            }
            catch { return null; }
        }

        // (Claude's bone2/bones.py small|medium|large <out> - the boxes and sheet above, lit as stick2/render.py's; small, medium, large; re-baked
        // 2026-10-30 01:53 for the aged, grained sheet)
        static readonly string[] IconPng =
        {
            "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"
        };
    }
}
