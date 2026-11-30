using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The crude fiber cloth's item models - dropped, held and on the Items page - and the pictures baked from them: folded up flat, as they lie
    /// when not worn (2026-11-16 21:17, user: "ok lets make the crude fiber armor folded up and flat since there not being worn"; at 21:05 they
    /// were the worn pieces set on their own, at 20:56 boxes of their shapes, and till then a folded Crude Fiber Fabric).
    /// - The tunic: its body folded three deep, its front on top with the sleeves folded in and laid down its sides, the neck's opening dark at
    ///   the top, a running stitch at the hem.
    /// - The trousers: folded in half lengthwise, the top leg's two halves with a crease down between, the waistband and its drawstring.
    /// - The hood: the mantle folded flat, the hood laid on it and its crown folded over, the face's opening dark, a stitch along the mantle.
    /// - A glove: laid flat - cuff, hand, thumb, the fingers' short sleeves, a cross on the back of the hand.
    /// - A foot wrap: folded over on itself, its end folded back, two turns of binding cord round it.
    /// Boxes in the cloth's pixels (times CrudeCloth.ClothPixel into blocks), so the weave keeps its worn size; Frame moves each set's foot to
    /// y = 0 and its middle to x = z = 0 and scales it so its largest side is its fit in sixteenths. The plain weave (CrudeCloth.PlainWeave), the
    /// stitch cord (CrudeCloth.Cord), the dark. Made from Claude's clothitems/spec3.py (render3.py draws them, and baked the pictures, Icon).
    /// </summary>
    public static class ClothItemModel
    {
        // (centre, size - in blocks - and material: 0 the plain weave, 1 the stitch cord, 2 the dark)
        static readonly float[] Hood =   // (fit 6 sixteenths)
        {
            0f, 0.015f, 0f,  0.33f, 0.03f, 0.24f,  0,
            0f, 0.04125f, -0.015f,  0.24f, 0.0225f, 0.18f,  0,
            0f, 0.06f, -0.045f,  0.15f, 0.015f, 0.09f,  0,
            0f, 0.054f, 0.0375f,  0.12f, 0.003f, 0.045f,  2,
            -0.1125f, 0.033f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
            -0.0375f, 0.033f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
            0.0375f, 0.033f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
            0.1125f, 0.033f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
        };
        static readonly float[] Tunic =   // (fit 7 sixteenths)
        {
            0f, 0.0225f, 0f,  0.33f, 0.045f, 0.27f,  0,
            0f, 0.0525f, 0.015f,  0.21f, 0.015f, 0.24f,  0,
            0.135f, 0.0525f, -0.015f,  0.06f, 0.015f, 0.18f,  0,
            -0.135f, 0.0525f, -0.015f,  0.06f, 0.015f, 0.18f,  0,
            0f, 0.04875f, -0.12f,  0.09f, 0.0075f, 0.03f,  2,
            -0.0675f, 0.063f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
            0f, 0.063f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
            0.0675f, 0.063f, 0.1125f,  0.045f, 0.006f, 0.015f,  1,
        };
        static readonly float[] Trousers =   // (fit 7 sixteenths)
        {
            0f, 0.0225f, 0f,  0.24f, 0.045f, 0.36f,  0,
            0.05625f, 0.0525f, 0.0225f,  0.105f, 0.015f, 0.315f,  0,
            -0.05625f, 0.0525f, 0.0225f,  0.105f, 0.015f, 0.315f,  0,
            0f, 0.05625f, -0.1575f,  0.24f, 0.0225f, 0.045f,  0,
            0f, 0.069f, -0.1575f,  0.015f, 0.003f, 0.039f,  1,
            -0.075f, 0.06975f, -0.1725f,  0.0375f, 0.0045f, 0.012f,  1,
            0f, 0.06975f, -0.1725f,  0.0375f, 0.0045f, 0.012f,  1,
            0.075f, 0.06975f, -0.1725f,  0.0375f, 0.0045f, 0.012f,  1,
        };
        static readonly float[] Glove =   // (fit 5 sixteenths)
        {
            0f, 0.015f, 0.0675f,  0.135f, 0.03f, 0.105f,  0,
            0f, 0.01125f, -0.03f,  0.12f, 0.0225f, 0.09f,  0,
            0.0825f, 0.009f, -0.0225f,  0.045f, 0.018f, 0.06f,  0,
            -0.045f, 0.0075f, -0.09f,  0.024f, 0.015f, 0.03f,  0,
            -0.015f, 0.0075f, -0.09f,  0.024f, 0.015f, 0.03f,  0,
            0.015f, 0.0075f, -0.09f,  0.024f, 0.015f, 0.03f,  0,
            0.045f, 0.0075f, -0.09f,  0.024f, 0.015f, 0.03f,  0,
            0f, 0.024f, -0.03f,  0.06f, 0.003f, 0.012f,  1,
            0f, 0.02475f, -0.03f,  0.012f, 0.0045f, 0.06f,  1,
            -0.0375f, 0.03225f, 0.0975f,  0.03f, 0.0045f, 0.012f,  1,
            0.0375f, 0.03225f, 0.0975f,  0.03f, 0.0045f, 0.012f,  1,
        };
        static readonly float[] Wrap =   // (fit 5 sixteenths)
        {
            0f, 0.01875f, 0f,  0.15f, 0.0375f, 0.21f,  0,
            0f, 0.045f, -0.03f,  0.135f, 0.015f, 0.12f,  0,
            0f, 0.039f, 0.06f,  0.156f, 0.003f, 0.015f,  1,
            0f, 0.054f, -0.03f,  0.141f, 0.003f, 0.015f,  1,
        };

        static readonly Dictionary<ItemKind, Mesh> meshes = new Dictionary<ItemKind, Mesh>();
        static readonly Dictionary<ItemKind, Texture2D> icons = new Dictionary<ItemKind, Texture2D>();
        static Texture2D dark;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { meshes.Clear(); icons.Clear(); dark = null; }

        static float[] BoxesOf(ItemKind k) => k == ItemKind.CrudeFiberHood ? Hood : k == ItemKind.CrudeFiberTunic ? Tunic : k == ItemKind.CrudeFiberTrousers ? Trousers : k == ItemKind.CrudeFiberGlove ? Glove : Wrap;
        static float FitOf(ItemKind k) => k == ItemKind.CrudeFiberHood ? 6f : k == ItemKind.CrudeFiberTunic ? 7f : k == ItemKind.CrudeFiberTrousers ? 7f : 5f;

        // where its weave lies (the material-0 boxes): the middle of its foot, and the scale that makes its largest side its fit in sixteenths
        static void Frame(float[] b, float fit, out Vector3 origin, out float scale)
        {
            Vector3 lo = Vector3.one * 1e9f, hi = Vector3.one * -1e9f;
            for (int i = 0; i + 6 < b.Length; i += 7)
            {
                if ((int)b[i + 6] != 0) continue;
                var c = new Vector3(b[i], b[i + 1], b[i + 2]); var h = new Vector3(b[i + 3], b[i + 4], b[i + 5]) * 0.5f;
                lo = Vector3.Min(lo, c - h); hi = Vector3.Max(hi, c + h);
            }
            var d = hi - lo;
            scale = fit / 16f / Mathf.Max(d.x, Mathf.Max(d.y, d.z));
            origin = new Vector3((lo.x + hi.x) * 0.5f, lo.y, (lo.z + hi.z) * 0.5f);
        }

        /// <summary>Its mesh, in blocks: submesh 0 the weave, 1 the cord, 2 the dark.</summary>
        public static Mesh Build(ItemKind k)
        {
            if (meshes.TryGetValue(k, out var m) && m != null) return m;
            var b = BoxesOf(k);
            Frame(b, FitOf(k), out var origin, out float scale);
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            var tris = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i + 6 < b.Length; i += 7)
                Box(v, n, uv, tris[(int)b[i + 6]], new Vector3(b[i], b[i + 1], b[i + 2]), new Vector3(b[i + 3], b[i + 4], b[i + 5]), (int)b[i + 6], origin, scale);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            m = new Mesh { name = CrudeCloth.Name(k) + " (item)" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.subMeshCount = 3;
            for (int i = 0; i < 3; i++) m.SetTriangles(tris[i], i);
            m.RecalculateBounds(); m.RecalculateTangents();
            meshes[k] = m;
            return m;
        }

        // a box (as worn, in blocks), moved and scaled into the item; each face's UVs world-flat on its worn place - a texel the cloth's pixel,
        // the weave's 24 a tile and the cord's 4
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 c, Vector3 s, int mat, Vector3 origin, float scale)
        {
            var h = s * 0.5f;
            float per = mat == 0 ? 1f / (CrudeCloth.ClothPixel * 24f) : mat == 1 ? 1f / (CrudeCloth.ClothPixel * 4f) : 0f;
            for (int ax = 0; ax < 3; ax++)
                for (int sg = 0; sg < 2; sg++)
                {
                    var nrm = Vector3.zero; nrm[ax] = sg == 1 ? 1f : -1f;
                    int ua = ax == 0 ? 2 : 0, va = ax == 1 ? 2 : 1;
                    int at = v.Count; var P = new Vector3[4];
                    for (int q = 0; q < 4; q++)
                    {
                        float ku = (q == 1 || q == 2) ? 1f : 0f, kv = q >= 2 ? 1f : 0f;
                        var p = c; p[ax] += sg == 1 ? h[ax] : -h[ax]; p[ua] += (ku - 0.5f) * s[ua]; p[va] += (kv - 0.5f) * s[va];
                        P[q] = (p - origin) * scale;
                        v.Add(P[q]); n.Add(nrm); uv.Add(new Vector2(p[ua] * per, p[va] * per));
                    }
                    if (Vector3.Dot(Vector3.Cross(P[1] - P[0], P[2] - P[0]), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                    else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
                }
        }

        /// <summary>The dark of where the body goes: one colour, a little darker than the cord's groove.</summary>
        public static Texture2D Dark()
        {
            if (dark != null) return dark;
            dark = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Crude Fiber Dark", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var c = new Color32(34, 30, 22, 255);
            dark.SetPixels32(new[] { c, c, c, c }); dark.Apply(false, false);
            return dark;
        }
        /// <summary>Its sheets, for the submeshes: the plain weave, the cord, the dark.</summary>
        public static Texture2D[] Textures() => new[] { CrudeCloth.PlainWeave(), CrudeCloth.Cord(), Dark() };

        /// <summary>Its picture (64 x 64), baked from its model (render3.py: y:180, lit as the other made things' pictures).</summary>
        public static Texture2D Icon(ItemKind k)
        {
            if (icons.TryGetValue(k, out var t) && t != null) return t;
            string png = k == ItemKind.CrudeFiberHood ? HoodPng : k == ItemKind.CrudeFiberTunic ? TunicPng : k == ItemKind.CrudeFiberTrousers ? TrousersPng : k == ItemKind.CrudeFiberGlove ? GlovePng : WrapPng;
            t = ModelKit.LoadPng(CrudeCloth.Name(k) + " Icon", png);
            icons[k] = t;
            return t;
        }
        const string HoodPng = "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";
        const string TunicPng = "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";
        const string TrousersPng = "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";
        const string GlovePng = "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";
        const string WrapPng = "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";
    }
}
