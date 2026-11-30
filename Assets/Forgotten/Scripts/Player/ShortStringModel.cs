using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Short String's model (2026-10-26 20:47, user: "let's make short string from 1 rope fiber"; chose a new item, the Short Rope
    /// staying at two fiber): a thin cord, one sixteenth thick, lying along x, a loose fibre turned out at each end. Built as the
    /// Short Rope is (boxes in sixteenths of the item's cube, resting on y = -0.5; the same UV rule, two texels to a sixteenth)
    /// and in the Short Rope's texture - the rope fiber's colours with the lay cut in. Its picture baked from the same boxes and
    /// texture (Claude's string/ folder: render.py 64 0).
    /// </summary>
    public static class ShortStringModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels
        static readonly int[] Boxes =
        {
            -6, -8, 0, 6, -7, 1, 0, 8,
            6, -8, 1, 8, -7, 2, 13, 9,
            6, -8, 0, 7, -7, 1, 28, 21,
            -8, -8, -1, -6, -7, 0, 15, 6,
            -7, -8, 0, -6, -7, 1, 24, 7
        };
        const int Stride = 8, TexSize = 32;

        static Texture2D iconTex;

        /// <summary>Its texture: the Short Rope's.</summary>
        public static Texture2D Texture() => ShortRopeModel.Texture();

        /// <summary>A new mesh of the bundle (the caller owns it).</summary>
        public static Mesh Build()
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + Stride - 1 < Boxes.Length; i += Stride)
            {
                var lo = new Vector3(Boxes[i], Boxes[i + 1], Boxes[i + 2]);
                var hi = new Vector3(Boxes[i + 3], Boxes[i + 4], Boxes[i + 5]);
                float u0 = Boxes[i + 6], v0 = Boxes[i + 7];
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
                            // the grain along x: on the sides, top and bottom u runs along the strand and v across it; on the
                            // ends, u across (z) and v up (y). Two texels to a sixteenth.
                            float tu, tv;
                            if (ax == 0) { tu = u0 + (p.z - lo.z) * 2f; tv = v0 + (p.y - lo.y) * 2f; }
                            else { int across = ax == 1 ? 2 : 1; tu = u0 + (p.x + 8f) * 2f; tv = v0 + (p[across] - lo[across]) * 2f; }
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
            var mesh = new Mesh { name = "Short String Model" };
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
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Short String Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(IconPng))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return iconTex = t;
            }
            catch { return null; }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { iconTex = null; }

        // (render.py 64 0)
        const string IconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAFZklEQVR42u1a23MTVRj/bTbZJk3SJM2tSWukFB3xQSlTWgoDXsYHBkcdHBke/N989d0Zx0Ge5CKXwQEZxQqloTRt0+ay2c3u5rLZHB++zQmZggqW0qz7e0nO2bPJ+X7f9Xy7gAsXLly4cOHChQsXLly4cC5Ozk+zZ80LThf86/ML7PHqNh9fu5UX/hcEnFogjedyKQDA49Uy4rEwAOC7i3cFRxKwcOQAN3NpREAiEQcAbJdkvqbVagEAbv9aEADA4yQCaroOAPB4BXSs/vzc+9NIJsNIJsM77vE4zfR7JABAKh1ELhsFALyZTaBQqCIWGUMsMsbXeJ0kfDY9jo2tKgKjQT7XtEwsLa0BAIJBEvfS5fvOiwEXzi9w/y9t6ZDQBQCMSBJfE0+G8M23VwdkHnoLOL14kAHAZqGEzFQSyrYMSQDASLSSamB6Ovbc+4eWgC/Ovsc1LssaUqk4rHaXX/eFJVRKBh+X1utQGvXhJuCrz48yAFhbK6O4WUMoGkZDNwbWVOsNpDPxPhHoorReH24LOH7swEAZG4340RF8AIBAcBQiLKhqHTWlnwHUsgIfRD7+8ep9YegI+PjUWwwAjKYJAGCiCE1WaOPMxFZJo3SXorSWSMS48D38dGv5bwP9viPg3GezTN7qCyDXSKsHD00CAEKxCBpaY+CeSpWISKfHSeib+X+d3fZNGjw2+wabmkrw8eqjEv/OxC4CfgmNFllCJk2aVjQqa5sGEfKLXd6+CF47ASfmZphptfm4oZv8u+T1QvIJ8Ejky42WiYlMHLpCQc0SyICvXX/40nK8FheYP5Zj5McUyESviGxmnF9/sLSByVwcSknlc4pqIHdggo8v38jvivL2lIALX87zaJ5fKyIY9KFuNAEAG5tVGAaZ9GSun8Y03QRrtvj4h4v3dtVq98QFTh+f4YJnsnFUKrr953Rkq1Ypl5td0/Zp+pREL48Bv/+5/Ur2+sos4OT8DOs1IABA8lNNbj11TN2WVXsTtI1sljS/slwEAPy2XHzlCtp1As59Osd6DYiKXAdj/fI0m03iyZMi0nYUh92n6ArWwG88yJf3LDjv2h8tzlELaiJNWlR0FSLI8nW9g2AgQPN1Del0DLJsQLBPbFqD4sCde+t7npX+kwV8cuId7tt6mwKVVxRRUUm1FgSoMgkXJPmRSJLwPVy5+ei1puKXIuCjExTULJgQ4UPDbMEjANkMNSBrFQPJZO8ISgRUa+Tv6QmykKs3H+6LIuyFNjF/NMdSKcrXulrHRoUKksQYdWCErgeGbQnJZAx1Q+NuYBgdqtbuFfZVE+YfN7MwSycxJvSDmaK3n1rRxXjIDxFU1BjtFjITCch1qudFMFy58Xjfdp6e6wJnTr/LAECuG3a15sHURL9Wryo0b2hav/9mkvA9/LxL1dqeEnDmg7fJZu3w5vEKgECDQrEMwyDtJ+JRAMCWTASMh0b5b3x/6e7Q9Bp3EGB0gFEvCRuO2N1VJqBhC95zmvza9sB9t7lvF4aqtfZMF3hSrMEDIOij6q2NNnwRCarSxpTdbvrj0SZVbSvVoe4s7yBgdXULc7MzFOzsmj0eDqNc0xAOjUBVdYyNBbGyUnZES907WM3lBnpvVpchGvGTz0dDWC9XbR9fcczzBE7AqcVDrGOSn7c7FjSZuiw1pQnT7MCpGHg26PVJSNgVnKJr8Ick+EP9JyvMEsAsZz1R5xZQrzUQjgawvLyBgN/HF9QqOsbCIwCAlmo6zgIG1Hnk8CQLhEfQajQxHo9AV6iOHwuP4OLlJUe+TLFDqMX5gyw4ShrXlSau38k7/jWancfcDw8zuHDhwoULFy5cuHDhwoUL5+IvAS73Bvw44f4AAAAASUVORK5CYII=";
    }
}
