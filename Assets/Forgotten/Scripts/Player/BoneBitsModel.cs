using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Bone Meal's and the Bone Needle's models (2026-10-30 01:41, user: "ok lets do a bone meal and bone needle model" - they had drawn
    /// pictures only, and lay on the ground as a slab of those). Each its icon baked from it (Claude's bonebits/meal.py and needle.py).
    /// - Bone Meal: a little heap of pale grit - built as the meat slices and fat are (MeatModel): an outline seen from above, two pixels a
    ///   sixteenth, every pixel a little column, 1 pixel high at its edge rising in lumps to 4 in its middle; its sides a row of pixels a level.
    /// - The Bone Needle: a thin sliver of bone a pixel thick, 10 sixteenths long, its eye a loop at one end (a hole a sixteenth long and a
    ///   pixel across) - boxes laid with the bone's own sheet (BoneModel.Texture), whole pixels two a sixteenth, as the bones are.
    /// The meshes in blocks, their undersides on y = 0, centred.
    /// </summary>
    public static class BoneBitsModel
    {
        const float Pixel = 1f / 32f, Px = 2f;
        const int MealD = 12, Levels = 4, Tile = 32;

        static Mesh needle, meal;
        static Texture2D mealTex, needleIcon, mealIcon;
        static int[,] mealMask;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { needle = meal = null; mealTex = needleIcon = mealIcon = null; mealMask = null; }

        /// <summary>Is this kind Bone Meal or a Bone Needle?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.BoneMeal || k == ItemKind.BoneNeedle;

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);
        static float Noise(float x, float y, int s, float scale) => ModelKit.Noise(x, y, s, scale);

        // ------------------------------------------------------------ the needle

        // its boxes (centre, size, in sixteenths; which: its spot on the sheet): the shaft, -3 to 5; the eye's two sides, its far end and its
        // near end round a hole a sixteenth long and a pixel across
        const float T = 0.5f;   // (its thickness: one pixel)
        static readonly Vector3[] NeedleAt = { new Vector3(1f, T / 2, 0f), new Vector3(-4f, T / 2, -0.5f), new Vector3(-4f, T / 2, 0.5f), new Vector3(-4.75f, T / 2, 0f), new Vector3(-3.25f, T / 2, 0f) };
        static readonly Vector3[] NeedleSize = { new Vector3(8f, T, T), new Vector3(2f, T, 0.5f), new Vector3(2f, T, 0.5f), new Vector3(0.5f, T, 0.5f), new Vector3(0.5f, T, 0.5f) };

        /// <summary>The Bone Needle's mesh, in blocks (lying along x), for BoneModel.Texture's sheet.</summary>
        public static Mesh BuildNeedle()
        {
            if (needle != null) return needle;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < NeedleAt.Length; i++) Box(v, n, uv, tris, NeedleAt[i], NeedleSize[i], i);
            needle = Finish("Bone Needle", v, n, uv, tris);
            return needle;
        }

        // a box (centre c, size s, in sixteenths): each face laid with whole pixels, two a sixteenth, from its own spot on the bone's sheet -
        // its long faces' pixels along x with the grain (as BoneModel's)
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 c, Vector3 s, int which)
        {
            var h = s * 0.5f;
            for (int ax = 0; ax < 3; ax++)
                for (int sg = 0; sg < 2; sg++)
                {
                    var nrm = Vector3.zero; nrm[ax] = sg == 1 ? 1f : -1f;
                    int ua = ax == 0 ? 2 : 0, va = ax == 1 ? 2 : 1;
                    float nu = Mathf.Max(1f, Mathf.Round(s[ua] * Px)), nv = Mathf.Max(1f, Mathf.Round(s[va] * Px));
                    float u0 = (which * 5 + ax * 9 + sg * 3) % Mathf.Max(1, Tile + 1 - (int)nu);
                    float v0 = (which * 11 + ax * 5 + sg * 13) % Mathf.Max(1, Tile + 1 - (int)nv);
                    var P = new Vector3[4]; var T2 = new Vector2[4];
                    for (int q = 0; q < 4; q++)
                    {
                        float ku = (q == 1 || q == 2) ? 1f : 0f, kv = q >= 2 ? 1f : 0f;
                        var p = Vector3.zero;
                        p[ax] = sg == 1 ? h[ax] : -h[ax];
                        p[ua] = (ku - 0.5f) * s[ua]; p[va] = (kv - 0.5f) * s[va];
                        P[q] = (c + p) / 16f;
                        T2[q] = new Vector2((u0 + ku * nu) / (2f * Tile), (v0 + kv * nv) / Tile);
                    }
                    Quad(v, n, uv, tris, P, T2, nrm);
                }
        }

        // ------------------------------------------------------------ the meal

        static bool MealInside(int x, int y, out float edge)
        {
            edge = 0f;
            float c = (MealD + 1) * 0.5f, dx = (x - c) / (MealD * 0.5f), dy = (y - c) / (MealD * 0.5f);
            float a = Mathf.Atan2(dy, dx);
            float rr = 1f - 0.15f * Noise(a * 3f + 1f, 0f, 301, 1f), dist = Mathf.Sqrt(dx * dx + dy * dy);
            if (dist > rr) return false;
            edge = rr - dist;
            return true;
        }

        // each pixel's height (0: not in it): 1 at its edge, rising in lumps to 4 in its middle
        static int[,] MealMask()
        {
            if (mealMask != null) return mealMask;
            int W = MealD + 2;
            var m = new int[W, W];
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                    if (MealInside(x, y, out float edge)) m[x, y] = Mathf.Clamp(1 + Mathf.FloorToInt(Mathf.Min(edge, 1f) * 3.2f + 0.8f * Noise(x, y, 303, 2.5f)), 1, 4);
            return mealMask = m;
        }

        /// <summary>Bone Meal's mesh, in blocks: each pixel of its heap a column - its top, and a side a pixel high for each level wherever the
        /// next is lower, each level its own row of the picture (MealTexture).</summary>
        public static Mesh BuildMeal()
        {
            if (meal != null) return meal;
            var mask = MealMask();
            int W = mask.GetLength(0), H = mask.GetLength(1);
            float ox = W * 0.5f, oz = H * 0.5f, rows = H * (1 + Levels);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            float Ht(int x, int y) => x >= 0 && y >= 0 && x < W && y < H ? mask[x, y] * Pixel : 0f;
            void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, int px, int py)
            {
                var t = new Vector2((px + 0.5f) / W, (py + 0.5f) / rows);
                Quad(v, n, uv, tris, new[] { a, b, c, d }, new[] { t, t, t, t }, nrm);
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (mask[x, y] <= 0) continue;
                    float th = mask[x, y] * Pixel;
                    float x0 = (x - ox) * Pixel, x1 = (x + 1 - ox) * Pixel, z0 = (y - oz) * Pixel, z1 = (y + 1 - oz) * Pixel;
                    Q(new Vector3(x0, th, z0), new Vector3(x1, th, z0), new Vector3(x1, th, z1), new Vector3(x0, th, z1), Vector3.up, x, y);
                    Q(new Vector3(x0, 0f, z0), new Vector3(x0, 0f, z1), new Vector3(x1, 0f, z1), new Vector3(x1, 0f, z0), Vector3.down, x, y);
                    float lH = Ht(x - 1, y), rH = Ht(x + 1, y), bH = Ht(x, y - 1), fH = Ht(x, y + 1);
                    for (int l = 0; l < mask[x, y] && l < Levels; l++)
                    {
                        float ya = l * Pixel, yb = (l + 1) * Pixel;
                        int row = H * (1 + l) + y;
                        if (lH <= ya) Q(new Vector3(x0, ya, z0), new Vector3(x0, yb, z0), new Vector3(x0, yb, z1), new Vector3(x0, ya, z1), Vector3.left, x, row);
                        if (rH <= ya) Q(new Vector3(x1, ya, z0), new Vector3(x1, ya, z1), new Vector3(x1, yb, z1), new Vector3(x1, yb, z0), Vector3.right, x, row);
                        if (bH <= ya) Q(new Vector3(x0, ya, z0), new Vector3(x1, ya, z0), new Vector3(x1, yb, z0), new Vector3(x0, yb, z0), Vector3.back, x, row);
                        if (fH <= ya) Q(new Vector3(x0, ya, z1), new Vector3(x0, yb, z1), new Vector3(x1, yb, z1), new Vector3(x1, ya, z1), Vector3.forward, x, row);
                    }
                }
            meal = Finish("Bone Meal", v, n, uv, tris);
            return meal;
        }

        /// <summary>Bone Meal's picture: on top, the heap seen from above - pale grit, clouded, a darker grain of grit here and there and now
        /// and then a bright flake, each pixel a little lighter or darker; above that, a row for each level up its sides, its top's colour shaded
        /// darker toward its foot and grained. Outside it, clear.</summary>
        public static Texture2D MealTexture()
        {
            if (mealTex != null) return mealTex;
            int W = MealD + 2, H = MealD + 2;
            var px = new Color[W * H * (1 + Levels)];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    if (!MealInside(x, y, out _)) continue;
                    float r = Hash(x, y, 307);
                    var c = Color.Lerp(new Color(0.68f, 0.64f, 0.54f), new Color(0.56f, 0.52f, 0.43f), Noise(x, y, 305, 2f));   // (muted, as the bones, since 01:53)
                    if (r > 0.88f) c = Color.Lerp(c, new Color(0.4f, 0.35f, 0.28f), 0.6f);        // (darker grit)
                    else if (r < 0.06f) c = Color.Lerp(c, new Color(0.8f, 0.76f, 0.66f), 0.5f);   // (a paler flake)
                    c *= 0.92f + 0.16f * Hash(x, y, 309);
                    c.a = 1f;
                    px[y * W + x] = c;
                    for (int l = 0; l < Levels; l++)
                    {
                        var sc = c * ((0.7f + 0.08f * l) * (0.9f + 0.2f * Hash(x, y, 311 + l * 7)));
                        sc.a = 1f;
                        px[(H * (1 + l) + y) * W + x] = sc;
                    }
                }
            mealTex = new Texture2D(W, H * (1 + Levels), TextureFormat.RGBA32, false) { name = "Bone Meal", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            mealTex.SetPixels(px); mealTex.Apply();
            return mealTex;
        }

        // ------------------------------------------------------------ shared

        // a quad wound to face out (its normal nrm)
        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3[] P, Vector2[] T2, Vector3 nrm)
        {
            int at = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(P[k]); n.Add(nrm); uv.Add(T2[k]); }
            if (Vector3.Dot(Vector3.Cross(P[1] - P[0], P[2] - P[0]), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        static Mesh Finish(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris)
        {
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------ the pictures

        /// <summary>Bone Meal's one-slot picture (64 x 64), baked from its model; null if it won't load.</summary>
        public static Texture2D MealIcon() => mealIcon != null ? mealIcon : mealIcon = Load(MealPng, "Bone Meal Icon");
        /// <summary>The Bone Needle's one-slot picture (64 x 64), baked from its model; null if it won't load.</summary>
        public static Texture2D NeedleIcon() => needleIcon != null ? needleIcon : needleIcon = Load(NeedlePng, "Bone Needle Icon");

        static Texture2D Load(string png, string name)
        {
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
                if (!t.LoadImage(System.Convert.FromBase64String(png))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return t;
            }
            catch { return null; }
        }

        // (Claude's bonebits/meal.py and bone2/bones.py needle <out> - the meshes and pictures above, ported, lit as stick2/render.py's; re-baked
        // 2026-10-30 01:53, muted as the bones)
        const string MealPng = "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";
        const string NeedlePng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAACiElEQVR4Xu3WvWsTYRwH8LtLzJtVk1YlUgQH9V9wdHBy0Do4iNYXnEp9XayGYAdRCqKIVUHoYgZBDCjSwRcQQScXJxeHiinqoF6SpjVpLsk98lxzv+e5eNekUMvFfj8Qer0muft+n+eep4oCAAAAAAAAAAAAAACrhboagj57cIXJOQdOjFLu4P9UwKvsTUfQUGgNxZspFF2jdn0BF04dYnv37KJw9Yb5V9Bq1VASfQnXAjTXs12KhzdN8eLB+Yt78+4DpXo7eYdmSlfOgOzEZWaaYrbLo65pmlWCTP+lKzu2JRUmfcbm60UwOzHKGBNB1Za7lUtI9CasoFw0GqaA5fK8o4z+/i30++6Bs6ovZsDrJ7dYMe9cpMxmcFVVFbsEfoqXMPXluxVibSxCYeRRr1SqVEIsFlHmDTEjfurO66xoAc8fXXeMKBcOh6yf8d640loCUxeWqHy+QEGLpTnXFerjp2ll5/at9LdGpUbHwUDA9TPcPyngaeYqS8TXOS7KR4WTR9Q2O1e2DnvW99C5mdJvz5uWnUnfsx6M9PlBxxbo5eBJ8T+AdT8dXcXDy8c3WDDobLc0K25cLoEXUKs3rG+q1er0jYGA2IiikYXZwMkF5PWCMnTxdtt7zdxNUQnHT4+1fX/HBWTGR1gyudmzK7kEXoDRDGgYYhpukEbXq4ADx9Id3fRyogu+f3Hfaq/S3DdtudxXOpZLyOW+0XmTiUWGr8Y2rwL2D6ZWPKgXaw1InTtMUycaDjlK2Lipjz479XmajhdbWGxHh6/5JuiiBXA/dLHSavKG27r5uhgaaf98+tWSdoHhS+O+H9GlokCTD8foMdh3xD/PKAAAAAAAAAAAAAAAwHL5A9R04bJpflT0AAAAAElFTkSuQmCC";
    }
}
