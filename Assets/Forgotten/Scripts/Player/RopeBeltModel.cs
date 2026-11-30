using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Rope Belt's model (2026-10-26 23:47, user: "let's make a rope belt"; chose a Rope and a Short String to make it, extra
    /// hotbar slots while it's worn, 2 x 1 in the pack): a length of rope, 2 sixteenths thick, laid in a long flat loop (14 across,
    /// 8 deep) as a belt lying on the ground, its ends crossed and tied at the front, the two ends hanging out past the knot. Built
    /// as RopeModel is - each piece says which way it runs (the 9th number) so the lay follows it round - in the rope texture.
    /// Pictures baked from the same boxes and texture (Claude's belt/make.py, the coil's render.py with a height).
    /// </summary>
    public static class RopeBeltModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels, then along
        static readonly float[] Boxes =
        {
            -7f, -8f, 2f, 7f, -6f, 4f, 24f, 18f, 0f,
            -7f, -8f, -2f, -5f, -6f, 2f, 14f, 13f, 2f,
            5f, -8f, -2f, 7f, -6f, 2f, 24f, 17f, 2f,
            -7f, -8f, -4f, -1f, -6f, -2f, 17f, 20f, 0f,
            1f, -8f, -4f, 7f, -6f, -2f, 0f, 15f, 0f,
            -1f, -8f, -4f, 1f, -6f, -2f, 1f, 22f, 0f,
            -2f, -6f, -4.5f, 2f, -5f, -1.5f, 9f, 12f, 0f,
            -1.5f, -8f, -6.5f, -0.5f, -7f, -4f, 20f, 13f, 2f,
            0.5f, -8f, -7f, 1.5f, -7f, -4f, 16f, 9f, 2f
        };
        const int Stride = 9, TexSize = 32;   // (x0, y0, z0, x1, y1, z1, u0, v0, along)

        static Texture2D iconTex, laidTex;

        /// <summary>Its texture: the rope's.</summary>
        public static Texture2D Texture() => RopeModel.Texture();

        /// <summary>A new mesh of the bundle (the caller owns it).</summary>
        public static Mesh Build()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + Stride - 1 < Boxes.Length; i += Stride)
            {
                var lo = new Vector3(Boxes[i], Boxes[i + 1], Boxes[i + 2]);
                var hi = new Vector3(Boxes[i + 3], Boxes[i + 4], Boxes[i + 5]);
                float u0 = Boxes[i + 6], v0 = Boxes[i + 7]; int along = (int)Boxes[i + 8];
                for (int ax = 0; ax < 3; ax++)
                    for (int s = 0; s < 2; s++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                        int a1 = (ax + 1) % 3, a2 = (ax + 2) % 3;
                        int b = v.Count;
                        for (int k = 0; k < 4; k++)
                        {
                            var p = Vector3.zero;   // (in sixteenths)
                            p[ax] = s == 1 ? hi[ax] : lo[ax];
                            p[a1] = (k == 1 || k == 2) ? hi[a1] : lo[a1];
                            p[a2] = (k >= 2) ? hi[a2] : lo[a2];
                            // u along the piece (its `along` axis), v across it; on its ends u across (the level axis), v up
                            float tu, tv;
                            if (ax == along) { int lev = along == 0 ? 2 : 0; tu = u0 + (p[lev] - lo[lev]) * 2f; tv = v0 + (p.y - lo.y) * 2f; }
                            else { int across = 3 - ax - along; tu = u0 + (p[along] + 8f) * 2f; tv = v0 + (p[across] - lo[across]) * 2f; }
                            v.Add(p / 16f); n.Add(nrm); uv.Add(new Vector2(tu / TexSize, tv / TexSize));
                        }
                        // (wound so the face looks out along its normal)
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow, as the other item models)
            var mesh = new Mesh { name = "Rope Belt Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its picture (64 x 64), as it lies. Null if it can't be read.</summary>
        public static Texture2D Icon()
        {
            if (iconTex != null) return iconTex;
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Rope Belt Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return iconTex = t;
            }
            catch { return null; }
        }

        /// <summary>Its picture over its two slots in the pack (two across, one down): the same view, wider (128 x 64).</summary>
        public static Texture2D LaidIcon()
        {
            if (laidTex != null) return laidTex;
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Rope Belt Laid Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(LaidPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return laidTex = t;
            }
            catch { return null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { iconTex = null; laidTex = null; }

        // (render.py 64 0)
        const string IconPng = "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";
        // (render.py 128 0 laid.png 64)
        const string LaidPng = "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";
    }
}
