using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// String's model (2026-10-26 20:54, user: "now let's do string, which is 4 Short String"): a little hank of the short string's
    /// thin cord - three square turns a sixteenth thick lying loosely on the ground (outside edges 5, 4 and 5 sixteenths from the
    /// middle, each a sixteenth up), the end trailing out along +x with a fibre turned out. Built as RopeModel is - each piece
    /// says which way it runs (the 9th number: 0 along x, 2 along z) so the lay follows it round - in the same rope texture.
    /// Its picture baked from the same boxes and texture (Claude's hank/make.py, coil's render.py 64 0).
    /// </summary>
    public static class StringModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels, then along
        static readonly int[] Boxes =
        {
            -5, -8, -5, 5, -7, -4, 13, 22, 0,
            -5, -8, 4, 5, -7, 5, 30, 19, 0,
            -5, -8, -4, -4, -7, 4, 29, 8, 2,
            4, -8, -4, 5, -7, 4, 2, 13, 2,
            -4, -7, -4, 4, -6, -3, 22, 12, 0,
            -4, -7, 3, 4, -6, 4, 16, 9, 0,
            -4, -7, -3, -3, -6, 3, 10, 9, 2,
            3, -7, -3, 4, -6, 3, 23, 15, 2,
            -5, -6, -5, 5, -5, -4, 28, 14, 0,
            -5, -6, 4, 5, -5, 5, 14, 12, 0,
            -5, -6, -4, -4, -5, 4, 8, 19, 2,
            4, -6, -4, 5, -5, 4, 20, 20, 2,
            5, -6, -1, 8, -5, 0, 3, 18, 0,
            8, -6, 0, 9, -5, 1, 17, 6, 0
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
            var mesh = new Mesh { name = "String Model" };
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
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "String Icon" };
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
