using System.Collections.Generic;
using Forgotten.Creatures;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Spider Head's model (2026-11-07 22:03, user: "Ok now lets do a spiders head"; chose just an item for now, one from every spider
    /// butchered): the spider's own head - its carapace, the head raised on it, the sternum under, its six eyes, its two great jaws with their
    /// fangs, and its palps - the very boxes of its model (BeastModels' Spider, the ones named in Parts, each placed by its pivots and turned as
    /// on the spider), in its own skin laid on as Beast.BoxMesh lays it (each face its rectangle of the sheet, Resources/Creatures/Spider) - so
    /// it stays the spider's as the spider changes. One mesh, in blocks, its lowest point on y = 0 (it rests on its fangs), centred. Its icon
    /// baked from the same boxes (Claude's head/head.py).
    /// </summary>
    public static class SpiderHeadModel
    {
        static readonly HashSet<string> Parts = new HashSet<string> { "Carapace", "Head Rise", "Sternum", "Eye", "Jaw", "Fang", "Palp", "Palp Tip" };
        static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        static readonly Vector3[] FaceU = { Vector3.forward, Vector3.back, Vector3.left, Vector3.left, Vector3.left, Vector3.right };
        static readonly Vector3[] FaceV = { Vector3.down, Vector3.down, Vector3.forward, Vector3.back, Vector3.down, Vector3.down };
        static Mesh mesh; static Texture2D icon;

        /// <summary>Is this the spider's head?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.SpiderHead;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var o in new Object[] { mesh, icon }) if (o != null && Application.isPlaying) Object.Destroy(o);
            mesh = null; icon = null;
        }

        /// <summary>The spider's skin (its model's picture).</summary>
        public static Texture2D Skin() => Resources.Load<Texture2D>("Creatures/Spider");

        /// <summary>Its mesh; shared - don't destroy it.</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            int si = (int)Species.Spider;
            if (si >= BeastModels.All.Length) return null;
            var model = BeastModels.All[si];
            float W = model.sheetW, H = model.sheetH;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            foreach (var b in model.boxes)
            {
                if (!Parts.Contains(b.name)) continue;
                // (where its pivot sits on the body: its pivots' places added up - none of the spider's pivots is turned at rest)
                Vector3 at = Vector3.zero;
                for (int n = b.node; n >= 0; n = model.nodes[n].parent) if (model.nodes[n].parent >= 0) at += model.nodes[n].at;
                var rot = Quaternion.Euler(b.euler);
                var rects = new[]
                {
                    new RectInt(b.x, b.y + b.d, b.d, b.h), new RectInt(b.x + b.d + b.w, b.y + b.d, b.d, b.h),
                    new RectInt(b.x + b.d, b.y, b.w, b.d), new RectInt(b.x + b.d + b.w, b.y, b.w, b.d),
                    new RectInt(b.x + b.d, b.y + b.d, b.w, b.h), new RectInt(b.x + 2 * b.d + b.w, b.y + b.d, b.w, b.h),
                };
                for (int f = 0; f < 6; f++)
                {
                    Vector3 fn = FaceN[f], fu = FaceU[f], fv = FaceV[f];
                    var r = rects[f];
                    int o = v.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        float a = c == 1 || c == 2 ? 1f : 0f, e = c >= 2 ? 1f : 0f;
                        var p = fn * 0.5f + fu * (a - 0.5f) + fv * (e - 0.5f);
                        v.Add(at + b.c + rot * Vector3.Scale(p, b.size));
                        float px = r.x + a * r.width + (a > 0f ? -0.02f : 0.02f), py = r.y + e * r.height + (e > 0f ? -0.02f : 0.02f);
                        uv.Add(new Vector2(px / W, 1f - py / H));
                    }
                    var nrm = rot * fn;
                    bool outward = Vector3.Dot(Vector3.Cross(v[o + 1] - v[o], v[o + 2] - v[o]), nrm) > 0f;
                    if (outward) { tris.Add(o); tris.Add(o + 1); tris.Add(o + 2); tris.Add(o); tris.Add(o + 2); tris.Add(o + 3); }
                    else { tris.Add(o); tris.Add(o + 2); tris.Add(o + 1); tris.Add(o); tris.Add(o + 3); tris.Add(o + 2); }
                }
            }
            if (v.Count == 0) return null;
            // its lowest point on the ground, centred across and along
            var min = v[0]; var max = v[0];
            foreach (var p in v) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            var shift = new Vector3(-(min.x + max.x) * 0.5f, -min.y, -(min.z + max.z) * 0.5f);
            for (int i = 0; i < v.Count; i++) v[i] += shift;
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            var m = new Mesh { name = "Spider Head" };
            m.SetVertices(v); m.SetUVs(0, uv); m.colors = cols; m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return mesh = m;
        }

        /// <summary>Its 64 x 64 picture, baked from the same boxes (head/head.py); null if it won't load.</summary>
        public static Texture2D Icon()
        {
            if (icon != null) return icon;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Spider Head Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;
            return icon = t;
        }

        const string IconPng = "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";
    }
}
