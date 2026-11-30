using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Sharpened sticks (2026-10-29 17:27, user: "Ok lets add shrapend sticks"; chose: every stick can be sharpened, on the crafting grid,
    /// and a sharpened one is a stabbing weapon, a cooking skewer, a stake to plant in the ground and a part for later recipes).
    ///
    /// Not new kinds of item: any of the nine sticks (the Small, Medium and Large Stick; the Crude Short, Medium and Large Stick of either
    /// wood) carries a mark - the top bit of ItemStack.uses, which sticks don't otherwise use - so a Sharpened Medium Stick is a Medium
    /// Stick with its point cut. It doesn't stack with plain ones (ItemStack.Same compares uses), it's kept in saves with uses, and it
    /// still counts as its stick in every recipe that takes one.
    ///
    /// Made on the grid: a stick with a Flint Knife (the knife kept, worn by 1) or a Large Flint (kept, worn by a use) - Inventory.Made.
    /// Its look: its own model with a pale, freshly whittled point on one end (PointMesh / WithPoint, CarvedMaterial) - on the ground, in
    /// the hand and planted as a stake - and its picture with the end cut to a point and lightened (Icon).
    /// </summary>
    public static class SharpStick
    {
        /// <summary>The mark in ItemStack.uses.</summary>
        public const byte Bit = 0x80;
        /// <summary>What Durability.LookOf gives a sharpened stick, so its look (dropped, held) is told apart from a plain one's.</summary>
        public const int LookId = 300;
        /// <summary>Added to LookId for a sharpened birch stick (Durability.BirchStick - 2026-11-28); IsLook knows both.</summary>
        public const int BirchLook = 32;
        public static bool IsLook(int id) => id == LookId || id == LookId + BirchLook;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { MadeCache.Clear(points); MadeCache.Clear(shafts); MadeCache.Clear(withPoints); MadeCache.Clear(carved); MadeCache.Clear(icons); if (carvedTex != null && Application.isPlaying) Object.Destroy(carvedTex); carvedTex = null; }

        /// <summary>Is this kind one of the nine sticks?</summary>
        public static bool IsStickKind(ItemKind k) =>
            k == ItemKind.SmallStick || k == ItemKind.Stick || k == ItemKind.LargeStick ||
            k == ItemKind.CrudeShortStick || k == ItemKind.CrudeBirchShortStick || k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeBirchMediumStick ||
            k == ItemKind.CrudeStick || k == ItemKind.CrudeBirchStick;
        /// <summary>Is it a sharpened stick?</summary>
        public static bool Is(ItemStack s) => !s.IsEmpty && IsStickKind(s.kind) && (s.uses & Bit) != 0;
        /// <summary>The same stick, sharpened.</summary>
        public static ItemStack Sharpened(ItemStack s) { s.uses |= Bit; return s; }
        /// <summary>
        /// How many uses its point lasts (2026-10-29 17:42, user: "Give sharpend stick durability"): a blow that lands, a blow stopped by a
        /// guard or a wall, and a piece of meat cooked on it each 1, its guard taking a blow 2 (as every weapon - Durability); planted as a
        /// stake, 1 each time it hurts something. A fallen stick's: small 25, medium 40, large 55; a crude one's, hewn and sounder: short 40,
        /// medium 60, long 80. Worn down it goes blunt - a plain stick again (Blunted), whittled again on the grid for a fresh point.
        /// </summary>
        public static int PointLife(ItemKind k)
        {
            bool crude = k != ItemKind.SmallStick && k != ItemKind.Stick && k != ItemKind.LargeStick;
            int size = Size(k);
            return crude ? (size == 0 ? 40 : size == 1 ? 60 : 80) : (size == 0 ? 25 : size == 1 ? 40 : 55);
        }
        /// <summary>It with its point worn away: the plain stick, fresh.</summary>
        public static ItemStack Blunted(ItemStack s) { s.uses = (byte)(s.uses & ~Bit); s.wear = 0; s.life = 0; return s; }
        /// <summary>Wears its point by n; true if that wore it blunt (then it's the plain stick).</summary>
        public static bool Wear(ref ItemStack s, int n)
        {
            if (!Is(s) || n <= 0) return false;
            if (s.life == 0) s.life = (ushort)PointLife(s.kind);
            s.wear = (ushort)Mathf.Min(s.life, s.wear + n);
            if (s.wear < s.life) return false;
            s = Blunted(s);
            return true;
        }

        /// <summary>Its size: 0 small or short, 1 medium, 2 large.</summary>
        public static int Size(ItemKind k) =>
            k == ItemKind.SmallStick || k == ItemKind.CrudeShortStick || k == ItemKind.CrudeBirchShortStick ? 0 :
            k == ItemKind.LargeStick || k == ItemKind.CrudeStick || k == ItemKind.CrudeBirchStick ? 2 : 1;

        // ------------------------------------------------------------ the point

        static readonly Dictionary<(Mesh, int, int), Mesh> points = new Dictionary<(Mesh, int, int), Mesh>();
        static readonly Dictionary<(Mesh, int, int), Mesh> shafts = new Dictionary<(Mesh, int, int), Mesh>();
        static readonly Dictionary<Mesh, Mesh> withPoints = new Dictionary<Mesh, Mesh>();

        /// <summary>The long axis of a stick's mesh (0 x, 1 y, 2 z): the way its bounds are longest.</summary>
        public static int LongAxis(Mesh m)
        {
            var s = m.bounds.size;
            return s.x >= s.y && s.x >= s.z ? 0 : s.y >= s.z ? 1 : 2;
        }

        // the stick's section at its far end (the corners within a few percent of its length of the end), that end, and how long its point is:
        // 2.4 times its thickness, but never more than a third of its length
        static bool Section(Mesh shaft, int axis, int sign, out float end, out float tipLen, out float lo1, out float hi1, out float lo2, out float hi2)
        {
            end = tipLen = lo1 = hi1 = lo2 = hi2 = 0f;
            var v = shaft.vertices;
            if (v == null || v.Length == 0) return false;
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            var b = shaft.bounds;
            float len = b.size[axis];
            end = sign > 0 ? b.max[axis] : b.min[axis];
            lo1 = float.MaxValue; hi1 = float.MinValue; lo2 = float.MaxValue; hi2 = float.MinValue;
            foreach (var p in v)
            {
                if (Mathf.Abs(p[axis] - end) > len * 0.04f) continue;
                lo1 = Mathf.Min(lo1, p[a1]); hi1 = Mathf.Max(hi1, p[a1]);
                lo2 = Mathf.Min(lo2, p[a2]); hi2 = Mathf.Max(hi2, p[a2]);
            }
            if (lo1 > hi1) { lo1 = b.min[a1]; hi1 = b.max[a1]; lo2 = b.min[a2]; hi2 = b.max[a2]; }
            tipLen = Mathf.Min(Mathf.Max(hi1 - lo1, hi2 - lo2) * 2.4f, len / 3f);
            return true;
        }

        // how many of its own texture's pixels the stick is across (2026-10-30 03:50): from a face along its side - how far its texture moves over the
        // stick's thickness there, times the texture's size (the stick's material's); 2 if it can't be told (a fallen stick's, a sixteenth thick)
        static int TexelsAcross(Mesh shaft, int axis, Material like, float thick)
        {
            var tex = like != null ? like.mainTexture : null;
            if (tex == null) return 2;
            var v = shaft.vertices; var uv = shaft.uv; var tris = shaft.triangles;
            if (uv == null || uv.Length != v.Length) return 2;
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            var b = shaft.bounds;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 p0 = v[tris[i]], p1 = v[tris[i + 1]], p2 = v[tris[i + 2]];
                Vector3 e1 = p1 - p0, e2 = p2 - p0, n = Vector3.Cross(e1, e2);
                if (n.sqrMagnitude < 1e-14f || Mathf.Abs(n.normalized[axis]) > 0.1f) continue;   // (a side face: square to the stick's length)
                int across = Mathf.Abs(n[a1]) > Mathf.Abs(n[a2]) ? a2 : a1;   // (the way across the stick that lies in this face)
                var d = Vector3.zero; d[across] = 1f;
                // (d in the face's two edges, and the texture's move along it)
                float d00 = Vector3.Dot(e1, e1), d01 = Vector3.Dot(e1, e2), d11 = Vector3.Dot(e2, e2), den = d00 * d11 - d01 * d01;
                if (Mathf.Abs(den) < 1e-14f) continue;
                float d20 = Vector3.Dot(d, e1), d21 = Vector3.Dot(d, e2);
                float ca = (d11 * d20 - d01 * d21) / den, cb = (d00 * d21 - d01 * d20) / den;
                Vector2 du = ca * (uv[tris[i + 1]] - uv[tris[i]]) + cb * (uv[tris[i + 2]] - uv[tris[i]]);
                float perUnit = new Vector2(du.x * tex.width, du.y * tex.height).magnitude;
                if (perUnit < 1e-4f) continue;
                return Mathf.Clamp(Mathf.RoundToInt(perUnit * thick), 1, 16);   // (over the stick's own thickness at its end, not its bounds - a twig made a medium stick 5 across, 2026-10-30 15:57)
            }
            return 2;
        }

        /// <summary>
        /// A point for this stick (blocky since 2026-10-30 03:33: three square steps narrowing to its end, see below): cut from the stick's end (its far end along axis, the +end for sign 1, the -end for -1)
        /// - its foot the stick's own section, set back from the end by the point's length (2.4 times the stick's thickness, at most a third of
        /// its length), its tip where the end was, a hair off the middle so it reads as cut by hand. So a sharpened stick is as long as the
        /// plain one (2026-10-30 03:18, user: "make the pointed sticks shorter to make sense next to regular stick" - the point used to stand
        /// out beyond the end); its shaft is cut back to the point's foot (Shaft). In the stick's own space; one submesh.
        /// </summary>
        public static Mesh PointMesh(Mesh shaft, int axis = -1, int sign = 1, Material like = null)
        {
            if (shaft == null) return null;
            if (axis < 0) axis = LongAxis(shaft);
            var key = (shaft, axis, sign);
            if (points.TryGetValue(key, out var have) && have != null) return have;
            if (!Section(shaft, axis, sign, out float end, out float tipLen, out float lo1, out float hi1, out float lo2, out float hi2)) return null;
            int texels = TexelsAcross(shaft, axis, like, Mathf.Max(hi1 - lo1, hi2 - lo2));   // (the stick's own pixels across - its point's pixels made the same size, 03:50)
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            float foot = end - sign * tipLen;
            Vector3 P(float along, float x1, float x2) { var p = Vector3.zero; p[axis] = along; p[a1] = x1; p[a2] = x2; return p; }
            // blocky (2026-10-30 03:33, user: "lets make the pint on the sharpened sticks blocky"; it was a smooth four-sided spike): square steps out
            // from its foot, narrowing to its end, on its middle line - the stick's cut end showing round the first as a shoulder.
            // In the stick's own pixels since 03:50 (user: "make shure the pixels match its to dens at the ends" - the whittled wood was laid 8 to
            // the stick's thickness): the whittled wood's texels the size of the stick's (texels across its thickness, TexelsAcross), and the steps'
            // widths and lengths whole numbers of them - a stick 4 across steps 3, 2, 1; 3 across, 2, 1; 2 across (a fallen small or medium
            // stick), one step of 1
            float m1 = (lo1 + hi1) * 0.5f, m2 = (lo2 + hi2) * 0.5f, w1 = hi1 - lo1, w2 = hi2 - lo2, thick = Mathf.Max(w1, w2, 1e-5f);
            float px = thick / texels;   // (one of the stick's pixels, in its mesh's units)
            const float Carved = 8f;     // (the whittled wood's texture: 8 texels, repeating)
            var verts = new List<Vector3>(); var nrms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 size)
            {
                int at = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) nrms.Add(nrm);
                // (a texel of the whittled wood to a pixel of the stick - u along a->d, v along a->b, measured from the corners themselves: three of
                // the five faces were given the sizes the other way round, their pixels stretched, 2026-10-30 16:06)
                float su = (d - a).magnitude / px / Carved, sv = (b - a).magnitude / px / Carved;
                uvs.Add(Vector2.zero); uvs.Add(new Vector2(0f, sv)); uvs.Add(new Vector2(su, sv)); uvs.Add(new Vector2(su, 0f));
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
            }
            Vector3 Dir(int a, float s) { var d = Vector3.zero; d[a] = s; return d; }
            // (every step whole pixels of the stick's - wide and long - so the point's pixels are the stick's own and none shows cut part-way:
            // 2026-10-30 16:06, user: "Ok lets make shure the pixels on the point match the size of the ones on the stick" - a thin stick's steps
            // were two thirds and a third of it, a pixel and a third and two thirds of one. The first step the whole end (16:04, "bigger to fit the
            // end of the sticks"), then two thirds and a third of it rounded to whole pixels, a width not repeated: a fallen stick, 2 across,
            // steps 2, 1; 3 across 3, 2, 1; 4 across 4, 3, 1)
            var wl = new List<int>();
            foreach (int wPx in new[] { texels, Mathf.RoundToInt(texels * 2f / 3f), Mathf.RoundToInt(texels / 3f) })
                if (wPx >= 1 && (wl.Count == 0 || wPx < wl[wl.Count - 1])) wl.Add(wPx);
            var widths = new float[wl.Count];
            for (int k = 0; k < wl.Count; k++) widths[k] = wl[k] * px;
            int steps = widths.Length, lenPx = Mathf.Max(steps, Mathf.RoundToInt(tipLen / px));   // (its length in whole pixels, at least one a step)
            float at0 = foot;
            for (int k = 0; k < steps; k++)
            {
                float stepLen = (lenPx / steps + (k < lenPx % steps ? 1 : 0)) * px;
                float f0 = at0, f1 = at0 + sign * stepLen; at0 = f1;
                float h1 = Mathf.Min(w1, widths[k]) * 0.5f, h2 = Mathf.Min(w2, widths[k]) * 0.5f, len = Mathf.Abs(f1 - f0);
                // (on its middle - not slid onto the stick's pixels, 2026-10-30 04:02, user: "the end point does not need to line up so move them back")
                float o1 = 0f;
                float x0 = m1 - h1 + o1, x1 = m1 + h1 + o1, y0 = m2 - h2 + o1, y1 = m2 + h2 + o1;
                Quad(P(f0, x0, y0), P(f1, x0, y0), P(f1, x0, y1), P(f0, x0, y1), Dir(a1, -1f), new Vector2(len, 2f * h2));
                Quad(P(f0, x1, y0), P(f0, x1, y1), P(f1, x1, y1), P(f1, x1, y0), Dir(a1, 1f), new Vector2(len, 2f * h2));
                Quad(P(f0, x0, y0), P(f0, x1, y0), P(f1, x1, y0), P(f1, x0, y0), Dir(a2, -1f), new Vector2(2f * h1, len));
                Quad(P(f0, x0, y1), P(f1, x0, y1), P(f1, x1, y1), P(f0, x1, y1), Dir(a2, 1f), new Vector2(len, 2f * h1));
                Quad(P(f1, x0, y0), P(f1, x0, y1), P(f1, x1, y1), P(f1, x1, y0), Dir(axis, sign), new Vector2(2f * h1, 2f * h2));
            }
            var m = new Mesh { name = shaft.name + " Point" };
            m.SetVertices(verts); m.SetNormals(nrms); m.SetUVs(0, uvs);
            var col = new Color[verts.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (no fire glow, as the sticks' own models)
            m.colors = col;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            MadeCache.Trim(points, k => k.Item1 == null);
            points[key] = m;
            return m;
        }

        /// <summary>
        /// The stick's own mesh made ready for its point (2026-10-30 03:18): cut back from its far end to where the point's foot is (PointMesh),
        /// every vertex past that drawn back to it - its texture coordinates worked out again from its face's own mapping, so the pixels left
        /// are where they were, not squeezed - and anything standing out from the stick's section taken off (the fallen medium stick's
        /// little twig: user, "get rid of the sharpened medium stick little branch on the side"). The same submeshes as the stick's.
        /// </summary>
        public static Mesh Shaft(Mesh shaft, int axis = -1, int sign = 1)
        {
            if (shaft == null) return null;
            if (axis < 0) axis = LongAxis(shaft);
            var key = (shaft, axis, sign);
            if (shafts.TryGetValue(key, out var have) && have != null) return have;
            if (!Section(shaft, axis, sign, out float end, out float tipLen, out float lo1, out float hi1, out float lo2, out float hi2)) return shaft;
            int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
            float cut = end - sign * tipLen, eps = Mathf.Max(hi1 - lo1, hi2 - lo2) * 0.02f + 1e-5f;
            var v = shaft.vertices; var nr = shaft.normals; var uv = shaft.uv; var tg = shaft.tangents; var cl = shaft.colors;
            bool hasN = nr != null && nr.Length == v.Length, hasUV = uv != null && uv.Length == v.Length, hasT = tg != null && tg.Length == v.Length, hasC = cl != null && cl.Length == v.Length;
            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ouv = new List<Vector2>(); var ot = new List<Vector4>(); var oc = new List<Color>();
            var subs = new List<List<int>>();
            bool Outside(Vector3 p) => p[a1] < lo1 - eps || p[a1] > hi1 + eps || p[a2] < lo2 - eps || p[a2] > hi2 + eps;
            bool Past(Vector3 p) => sign > 0 ? p[axis] > cut : p[axis] < cut;
            for (int sm = 0; sm < shaft.subMeshCount; sm++)
            {
                var tris = shaft.GetTriangles(sm); var outT = new List<int>();
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int i0 = tris[i], i1 = tris[i + 1], i2 = tris[i + 2];
                    Vector3 p0 = v[i0], p1 = v[i1], p2 = v[i2];
                    if (Outside(p0) || Outside(p1) || Outside(p2)) continue;   // (a twig off its side)
                    bool all = Past(p0) && Past(p1) && Past(p2);
                    // (the face's own mapping, for a vertex drawn back along it: its barycentric place in the face, carried on past the face if need be)
                    Vector3 e1 = p1 - p0, e2 = p2 - p0;
                    float d00 = Vector3.Dot(e1, e1), d01 = Vector3.Dot(e1, e2), d11 = Vector3.Dot(e2, e2), den = d00 * d11 - d01 * d01;
                    foreach (int idx in new[] { i0, i1, i2 })
                    {
                        var p = v[idx]; var q = hasUV ? uv[idx] : Vector2.zero;
                        if (Past(p))
                        {
                            var np = p; np[axis] = cut;
                            if (!all && hasUV && Mathf.Abs(den) > 1e-12f)
                            {
                                var e = np - p0;
                                float d20 = Vector3.Dot(e, e1), d21 = Vector3.Dot(e, e2);
                                float bv = (d11 * d20 - d01 * d21) / den, bw = (d00 * d21 - d01 * d20) / den;
                                q = uv[i0] + bv * (uv[i1] - uv[i0]) + bw * (uv[i2] - uv[i0]);
                            }
                            p = np;
                        }
                        outT.Add(ov.Count);
                        ov.Add(p); ouv.Add(q);
                        if (hasN) on.Add(nr[idx]);
                        if (hasT) ot.Add(tg[idx]);
                        if (hasC) oc.Add(cl[idx]);
                    }
                }
                subs.Add(outT);
            }
            var m = new Mesh { name = shaft.name + " (Cut For Its Point)" };
            if (ov.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(ov);
            if (hasN) m.SetNormals(on);
            if (hasUV) m.SetUVs(0, ouv);
            if (hasT) m.SetTangents(ot);
            if (hasC) m.SetColors(oc);
            m.subMeshCount = subs.Count;
            for (int sm = 0; sm < subs.Count; sm++) m.SetTriangles(subs[sm], sm);
            m.RecalculateBounds();
            MadeCache.Trim(shafts, k => k.Item1 == null);
            shafts[key] = m;
            return m;
        }

        /// <summary>The stick's mesh with its point added as one more submesh (for CarvedMaterial) - for a dropped one's look.</summary>
        public static Mesh WithPoint(Mesh shaft, Material like = null)
        {
            if (shaft == null) return null;
            if (withPoints.TryGetValue(shaft, out var have) && have != null) return have;
            var point = PointMesh(shaft, -1, 1, like);   // (its pixels the stick's own size - 03:50)
            if (point == null) return shaft;
            var combine = new List<CombineInstance>();
            var cutShaft = Shaft(shaft);   // (cut back for its point, its twig off - 2026-10-30 03:18)
            for (int s = 0; s < cutShaft.subMeshCount; s++) combine.Add(new CombineInstance { mesh = cutShaft, subMeshIndex = s, transform = Matrix4x4.identity });
            combine.Add(new CombineInstance { mesh = point, subMeshIndex = 0, transform = Matrix4x4.identity });
            var m = new Mesh { name = shaft.name + " (Sharpened)" };
            m.CombineMeshes(combine.ToArray(), false, true);
            m.RecalculateBounds();
            MadeCache.Trim(withPoints, MadeCache.Gone);
            withPoints[shaft] = m;
            return m;
        }

        // ------------------------------------------------------------ the whittled wood

        static readonly Dictionary<Material, Material> carved = new Dictionary<Material, Material>();
        static Texture2D carvedTex;

        // freshly cut wood: pale, a few darker lines of grain along it (8 x 8, point-sampled)
        static Texture2D CarvedTexture()
        {
            if (carvedTex != null) return carvedTex;
            const int N = 8;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float g = x == 2 || x == 5 ? 0.86f : 1f;
                    float n = ((x * 7 + y * 13) % 5) * 0.02f;
                    px[y * N + x] = new Color((0.86f - n) * g, (0.72f - n) * g, (0.5f - n) * g, 1f);
                }
            carvedTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Carved Wood", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            carvedTex.SetPixels(px); carvedTex.Apply();
            return carvedTex;
        }

        /// <summary>The point's material: the stick's own material (its shader and how it's lit) with the whittled wood's texture.</summary>
        public static Material CarvedMaterial(Material like)
        {
            if (like == null) return null;
            if (carved.TryGetValue(like, out var have) && have != null) return have;
            var m = new Material(like) { name = like.name + " (Whittled)" };
            var t = CarvedTexture();
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", t); m.SetTextureScale("_BaseMap", Vector2.one); m.SetTextureOffset("_BaseMap", Vector2.zero); }
            m.mainTexture = t;
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            MadeCache.Trim(carved, MadeCache.Gone);
            carved[like] = m;
            return m;
        }

        /// <summary>A stick's materials with the whittled wood's added after them (for WithPoint's last submesh).</summary>
        public static Material[] WithCarved(Material[] mats)
        {
            if (mats == null || mats.Length == 0) return mats;
            var all = new Material[mats.Length + 1];
            for (int i = 0; i < mats.Length; i++) all[i] = mats[i];
            all[mats.Length] = CarvedMaterial(mats[0]);
            return all;
        }

        /// <summary>Puts a point on a stick drawn by its own renderer (in the hand): a child beside it with the point, in the whittled wood.
        /// The renderer made, or null.</summary>
        public static MeshRenderer AddPoint(Transform stick, Mesh shaft, Material like, int axis, int sign, bool shown)
        {
            var pm = PointMesh(shaft, axis, sign, like);
            var mat = CarvedMaterial(like);
            if (stick == null || pm == null || mat == null) return null;
            var go = new GameObject("Point");
            go.transform.SetParent(stick, false);
            go.AddComponent<MeshFilter>().sharedMesh = pm;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            r.forceRenderingOff = !shown;
            return r;
        }

        // ------------------------------------------------------------ the picture

        static readonly Dictionary<Texture, Texture2D> icons = new Dictionary<Texture, Texture2D>();

        /// <summary>
        /// A stick's picture, sharpened: the stick found in it (its drawn pixels, and the line they run along), and its far end - the end
        /// up and to the right, as a spear is held - cut to a blocky point as long as the model's (03:52; it was over its last fifth): pixels outside a narrowing wedge taken away,
        /// those left lightened to fresh wood towards the tip. Null if the picture can't be read.
        /// </summary>
        public static Texture2D Icon(Texture baseIcon)
        {
            if (baseIcon == null) return null;
            if (icons.TryGetValue(baseIcon, out var have)) return have;
            Texture2D made = null;
            try { made = MakeIcon(baseIcon as Texture2D); }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't sharpen the stick's picture: {e.Message}"); }
            MadeCache.Trim(icons, MadeCache.Gone);
            icons[baseIcon] = made;
            return made;
        }

        static Texture2D MakeIcon(Texture2D src)
        {
            if (src == null || !src.isReadable) return null;
            int w = src.width, h = src.height;
            var px = src.GetPixels();
            // the stick's pixels: their middle, and the way they run (the longer axis of their spread)
            double sx = 0, sy = 0, n = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f) { sx += x + 0.5; sy += y + 0.5; n++; }
            if (n < 4) return null;
            float mx = (float)(sx / n), my = (float)(sy / n);
            double cxx = 0, cyy = 0, cxy = 0;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f) { float dx = x + 0.5f - mx, dy = y + 0.5f - my; cxx += dx * dx; cyy += dy * dy; cxy += dx * dy; }
            float ang = 0.5f * Mathf.Atan2((float)(2 * cxy), (float)(cxx - cyy));
            var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
            if (dir.x + dir.y < 0f) dir = -dir;   // (towards up and to the right - y is up in a texture)
            var across = new Vector2(-dir.y, dir.x);
            float tMax = float.MinValue, tMin = float.MaxValue;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f)
                    { float t = Vector2.Dot(new Vector2(x + 0.5f - mx, y + 0.5f - my), dir); tMax = Mathf.Max(tMax, t); tMin = Mathf.Min(tMin, t); }
            float len = tMax - tMin;
            // the stick's line, found so a twig doesn't throw it (2026-10-30 03:52): bands 2 pixels long down it, its usual width the bands' median,
            // its middle fitted through the bands no wider than half as much again (a twig's bands left out)
            int nb = Mathf.Max(1, Mathf.FloorToInt(len / 2f) + 1);
            var bLo = new float[nb]; var bHi = new float[nb];
            for (int b = 0; b < nb; b++) { bLo[b] = float.MaxValue; bHi[b] = float.MinValue; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) if (px[y * w + x].a > 0.3f)
                    {
                        var d = new Vector2(x + 0.5f - mx, y + 0.5f - my);
                        int b = Mathf.Clamp(Mathf.FloorToInt((Vector2.Dot(d, dir) - tMin) / 2f), 0, nb - 1);
                        float a = Vector2.Dot(d, across);
                        bLo[b] = Mathf.Min(bLo[b], a); bHi[b] = Mathf.Max(bHi[b], a);
                    }
            var widths = new List<float>();
            for (int b = 0; b < nb; b++) if (bHi[b] >= bLo[b]) widths.Add(bHi[b] - bLo[b]);
            widths.Sort();
            float ws = widths.Count > 0 ? Mathf.Max(1f, widths[widths.Count / 2]) : 1f;
            double st = 0, sc = 0, stt = 0, stc = 0; int ng = 0;
            for (int b = 0; b < nb; b++)
            {
                if (bHi[b] < bLo[b] || bHi[b] - bLo[b] > ws * 1.5f) continue;
                double tb = tMin + (b + 0.5) * 2.0, cb = (bLo[b] + bHi[b]) * 0.5;
                st += tb; sc += cb; stt += tb * tb; stc += tb * cb; ng++;
            }
            float beta = 0f, alpha = 0f;
            if (ng >= 2) { double den = ng * stt - st * st; if (System.Math.Abs(den) > 1e-9) { beta = (float)((ng * stc - st * sc) / den); alpha = (float)((sc - beta * st) / ng); } else alpha = (float)(sc / ng); }
            else if (ng == 1) alpha = (float)sc;
            float half = ws * 0.5f + 0.5f;
            // its point as long as the model's (2.4 times its thickness, at most a third of it), in three blocky steps as the model's (2026-10-30 03:52, user:
            // "also update the icons for them"; it was a smooth wedge over the last fifth)
            float from = tMax - Mathf.Min(half * 2f * 2.4f, len / 3f);
            var outPx = new Color[px.Length];
            var fresh = new Color(0.86f, 0.72f, 0.5f);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = px[y * w + x];
                    if (c.a > 0.01f)
                    {
                        var d = new Vector2(x + 0.5f - mx, y + 0.5f - my);
                        float t = Vector2.Dot(d, dir);
                        float a = Mathf.Abs(Vector2.Dot(d, across) - (alpha + beta * t));
                        if (a > ws * 0.5f + 1f) c = new Color(0f, 0f, 0f, 0f);   // (a twig off its side: gone, as on the model)
                        else if (t > from)
                        {
                            float k = (t - from) / Mathf.Max(1f, tMax - from);   // (0 where the point starts, 1 at the end)
                            int step = Mathf.Min(2, Mathf.FloorToInt(k * 3f));
                            float allowed = half * (step == 0 ? 1f : step == 1 ? 2f / 3f : 1f / 3f) + 0.35f;   // (the model's steps: the whole end, two thirds, a third - 16:04)
                            if (a > allowed) c = new Color(0f, 0f, 0f, 0f);
                            else
                            {
                                // the cut wood: lighter towards the tip, keeping the picture's own shading
                                float lum = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                                var cut = fresh * Mathf.Lerp(0.75f, 1.1f, Mathf.Clamp01(lum * 2.2f));
                                c = Color.Lerp(c, new Color(cut.r, cut.g, cut.b, c.a), Mathf.Lerp(0.45f, 0.85f, k));
                            }
                        }
                    }
                    outPx[y * w + x] = c;
                }
            var t2 = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + " (Sharpened)", filterMode = src.filterMode, wrapMode = TextureWrapMode.Clamp };
            t2.SetPixels(outPx); t2.Apply();
            return t2;
        }
    }
}
