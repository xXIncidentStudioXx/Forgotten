using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Long String's model (2026-10-26 20:57, user: "now let's make long string, which is 4 string"): a bigger hank of the thin
    /// cord - five square turns a sixteenth thick, loosely stacked (outside edges 7, 6, 7, 6, 7 sixteenths from the middle, each
    /// a sixteenth up), the end over the near side and down to the ground, trailing along it with a fibre turned out. Built as
    /// StringModel (and RopeModel) is, in the rope texture. Its picture baked from the same boxes and texture (Claude's
    /// longhank/make.py, the coil's render.py 64 0).
    /// </summary>
    public static class LongStringModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels, then along
        static readonly int[] Boxes =
        {
            -7, -8, -7, 7, -7, -6, 31, 13, 0,
            -7, -8, 6, 7, -7, 7, 13, 18, 0,
            -7, -8, -6, -6, -7, 6, 18, 18, 2,
            6, -8, -6, 7, -7, 6, 1, 23, 2,
            -6, -7, -6, 6, -6, -5, 22, 19, 0,
            -6, -7, 5, 6, -6, 6, 4, 20, 0,
            -6, -7, -5, -5, -6, 5, 29, 18, 2,
            5, -7, -5, 6, -6, 5, 10, 18, 2,
            -7, -6, -7, 7, -5, -6, 0, 10, 0,
            -7, -6, 6, 7, -5, 7, 11, 18, 0,
            -7, -6, -6, -6, -5, 6, 1, 21, 2,
            6, -6, -6, 7, -5, 6, 9, 12, 2,
            -6, -5, -6, 6, -4, -5, 25, 17, 0,
            -6, -5, 5, 6, -4, 6, 18, 18, 0,
            -6, -5, -5, -5, -4, 5, 28, 18, 2,
            5, -5, -5, 6, -4, 5, 23, 13, 2,
            -7, -4, -7, 7, -3, -6, 16, 21, 0,
            -7, -4, 6, 7, -3, 7, 26, 15, 0,
            -7, -4, -6, -6, -3, 6, 8, 13, 2,
            6, -4, -6, 7, -3, 6, 3, 19, 2,
            2, -4, -8, 3, -3, -7, 30, 8, 2,
            2, -8, -9, 3, -3, -8, 24, 10, 2,
            3, -8, -10, 5, -7, -9, 19, 8, 0,
            5, -8, -11, 6, -7, -10, 27, 7, 0
        };
        const int Stride = 9, TexSize = 32;   // (x0, y0, z0, x1, y1, z1, u0, v0, along)

        static Texture2D iconTex;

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
                float u0 = Boxes[i + 6], v0 = Boxes[i + 7]; int along = Boxes[i + 8];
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
            var mesh = new Mesh { name = "Long String Model" };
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
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Long String Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return iconTex = t;
            }
            catch { return null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { iconTex = null; }

        // (render.py 64 0)
        const string IconPng = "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";
    }
}
