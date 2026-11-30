using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// A Clay Lump's model (2026-10-27, user: "lets make clay and clay lumps"; chose: dug out of clay with the shovel only, four a
    /// block, nothing made from them yet): a soft lump of wet clay, a little wider than tall, a knob pushed out of one side - boxes in
    /// sixteenths resting on the ground (the floor at -8), each a little off the others so no two faces share a plane. Its texture
    /// the clay block's, a touch darker (wet) - an earthy tan since 2026-11-17 17:11, grey-blue till then, on a 64 x 64 sheet of four of it (laid as the axe's: two texels a sixteenth,
    /// u along each piece). Its picture baked from the same boxes and sheet (Claude's clay/ folder: make.py, the axe's render.py).
    /// </summary>
    /// Three sizes since 2026-11-17 17:02 (user: "ok lets make clay lumps in to small medium and large lumps"; chose: 2 small = a medium, 2 medium =
    /// a large, a clay block digs into 4 large, every clay recipe takes the large): this lump is the Large. Since 17:11 (user: "lets givethem each
    /// the own shape and change the color for clay to a earthy tan") each size has its own boxes - the Medium a rounded mound pinched up on top,
    /// the Small a little flattened pebble with a tail pulled out one side - and the clay is an earthy tan (the sheet recoloured: its own light and
    /// dark kept); the pictures baked from the boxes (Claude's claylumps/shapes.py), each the size it is against the Large.
    public static class ClayLumpModel
    {
        /// <summary>A clay lump of any size?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.ClayLump || k == ItemKind.MediumClayLump || k == ItemKind.SmallClayLump;
        static Texture2D mediumIcon, smallIcon;
        /// <summary>Its picture by size.</summary>
        public static Texture2D IconOf(ItemKind k) => k == ItemKind.SmallClayLump ? (smallIcon != null ? smallIcon : (smallIcon = Load("Small Clay Lump Icon", SmallIconPng, TextureWrapMode.Clamp)))
            : k == ItemKind.MediumClayLump ? (mediumIcon != null ? mediumIcon : (mediumIcon = Load("Medium Clay Lump Icon", MediumIconPng, TextureWrapMode.Clamp))) : Icon();
        // x0, y0, z0, x1, y1, z1 in sixteenths; tile (all the clay); u0, v0 where it starts in its tile; along: the axis it runs along
        static readonly float[] Boxes =
        {
            -2.5f, -8f, -2f, 2.5f, -5.5f, 2f, 0f, 3f, 4f, 0f,
            -2f, -7.75f, -2.5f, 2f, -6f, 2.5f, 0f, 12f, 2f, 2f,
            -3f, -7.5f, -1.5f, 3f, -6.5f, 1.5f, 0f, 6f, 17f, 0f,
            -1.5f, -5.5f, -1f, 1.5f, -5f, 1.5f, 0f, 18f, 20f, 0f,
            0.5f, -7.25f, -3f, 1.75f, -6.25f, -2.5f, 0f, 22f, 8f, 0f
        };
        // the Medium: a rounded mound, pinched up on top (17:11)
        static readonly float[] MediumBoxes =
        {
            -2f, -8f, -1.75f, 2f, -6.25f, 1.75f, 1f, 1f, 1f, 0f,
            -1.5f, -7.75f, -2.25f, 1.5f, -6.5f, 2.25f, 1f, 12f, 2f, 2f,
            -1.25f, -6.3f, -1f, 1f, -5.5f, 1.25f, 1f, 2f, 18f, 0f,
            -0.25f, -5.55f, -0.5f, 0.5f, -5f, 0.75f, 1f, 20f, 20f, 2f
        };
        // the Small: a little flattened pebble of clay, a tail pulled out one side (17:11)
        static readonly float[] SmallBoxes =
        {
            -1.25f, -8f, -1f, 1.25f, -6.75f, 1f, 2f, 1f, 1f, 0f,
            -1f, -7.85f, -1.4f, 0.9f, -7f, 1.3f, 2f, 8f, 1f, 2f,
            -0.75f, -6.8f, -0.6f, 0.6f, -6.3f, 0.7f, 2f, 1f, 12f, 0f,
            1.2f, -7.75f, -0.35f, 1.7f, -7.25f, 0.25f, 2f, 12f, 12f, 0f
        };
        const int Stride = 10, TexSize = 64;
        static readonly Vector2[] Tile = { new Vector2(0f, 32f), new Vector2(32f, 32f), new Vector2(0f, 0f), new Vector2(32f, 0f) };
        const float Inset = 0.01f;
        static Texture2D sheet, iconTex;

        /// <summary>Its texture sheet (64 x 64, point filtered).</summary>
        public static Texture2D Texture() => sheet != null ? sheet : (sheet = Load("Clay Lump", TexPng, TextureWrapMode.Clamp));

        /// <summary>Its inventory picture (64 x 64). Null if it can't be read.</summary>
        public static Texture2D Icon() => iconTex != null ? iconTex : (iconTex = Load("Clay Lump Icon", IconPng, TextureWrapMode.Clamp));

        /// <summary>A new mesh of the lump (the caller owns it).</summary>
        public static Mesh Build() => Build(ItemKind.ClayLump);
        /// <summary>A new mesh of a lump of its size (each size its own boxes - 17:11).</summary>
        public static Mesh Build(ItemKind kind)
        {
            var Boxes = kind == ItemKind.SmallClayLump ? SmallBoxes : kind == ItemKind.MediumClayLump ? MediumBoxes : ClayLumpModel.Boxes;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + Stride - 1 < Boxes.Length; i += Stride)
            {
                var lo = new Vector3(Boxes[i], Boxes[i + 1], Boxes[i + 2]);
                var hi = new Vector3(Boxes[i + 3], Boxes[i + 4], Boxes[i + 5]);
                var t0 = Tile[(int)Boxes[i + 6]] + new Vector2(Boxes[i + 7], Boxes[i + 8]);
                int along = (int)Boxes[i + 9];
                for (int ax = 0; ax < 3; ax++)
                    for (int s = 0; s < 2; s++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                        int a1 = ax == 0 ? 1 : 0, a2 = ax == 2 ? 1 : 2;   // (the other two axes, in order)
                        int b = v.Count;
                        var fuv = new Vector2[4];
                        for (int k = 0; k < 4; k++)
                        {
                            var p = Vector3.zero;   // (in sixteenths)
                            p[ax] = s == 1 ? hi[ax] : lo[ax];
                            p[a1] = (k == 1 || k == 2) ? hi[a1] : lo[a1];
                            p[a2] = (k >= 2) ? hi[a2] : lo[a2];
                            float tu, tv;
                            if (ax == along) { tu = (p[a1] - lo[a1]) * 2f; tv = (p[a2] - lo[a2]) * 2f; }
                            else { int a = a1 == along ? a2 : a1; tu = (p[along] - lo[along]) * 2f; tv = (p[a] - lo[a]) * 2f; }
                            fuv[k] = t0 + new Vector2(tu, tv);
                            v.Add(p / 16f); n.Add(nrm);
                        }
                        var mid = (fuv[0] + fuv[1] + fuv[2] + fuv[3]) * 0.25f;
                        for (int k = 0; k < 4; k++)
                        {
                            var q = fuv[k];
                            q.x += Mathf.Sign(mid.x - q.x) * Inset; q.y += Mathf.Sign(mid.y - q.y) * Inset;
                            uv.Add(q / TexSize);
                        }
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow, as the other item models)
            var mesh = new Mesh { name = "Clay Lump Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Texture2D Load(string name, string png, TextureWrapMode wrap) => ModelKit.LoadPng(name, png, wrap);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { sheet = null; iconTex = null; mediumIcon = null; smallIcon = null; }

        // (render.py 64 64 icon.png y:30 cam:-1.4,1.6,-2)
        // (its texture and pictures darker, the unfired molds' colour: x 0.775 on the 0.89 they were of the block - claycol/bake.py - 2026-11-25 21:52, user: "Lets make clay the same color as unfired clay molds")
        const string MediumIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEMElEQVR42u1aSWgUQRT9vUx3z2SbaBQJrlEPggE1KCIhRkEPXjwJoqAXT3oQEdSbNxFFBA8eBA+KCoKXHEWQCEFFQcQRPbjgGtzQSTrTe3V7mGTSk6qe1HT3dE+0HhSEmumq+i///3r/9wAwMDAwMDAwMDD8n+DS2PT0oR3ezLk/ql75+9LtEe6fIeDkgW1VxuqmDZ1tWahFgCKLAADQosjTpF25yzUtAdv7eryNa5fhH3j4lG7akFMkbF4S+elDceVj+b/nJwgA4Oy1+7GcXYyLSVnElyoZNjbXmpPBdb1Qe/hJOr5/kLjIhZvDXCIEHN3bXzlA4c0o9XOmhSDjM2QKluNWGVjL+HJ4iFAynGQ84NTB7RjbGYEPvWlHq0Kctx0XAAAQQgAAoBkWMVzihNjIxVuUcMsLggCGVQ6fH39Ks64lCCkQYCO3ygtI8R508JHn76F/XU9d+5UMBwSBi83w0AQUfdl4UVd76I1/FUsEUtF0sszKodY9cWDQO3edPhFSBfLTVx+hqOpVxvsx0LcaCm++1Me8wGPDdlBlOKg8Go1Yc8DCzpaaAicqOlqU2AngIQX0rupumlqAygNEnofl3Z2EfGD47vHo7tqeUwihAqBI4twIgXw7rvFRgOrjuNoJluiuPP6Q56UYAvm22WNyfj4XG8GGaaeXA1TNJA5J5GtK2PoIzRLnR3+NVwYNzhze5cUeAo8LH2Bz7/LAzwfWr4Sh4QLsHuwFAIAPX39Pu3YJd21nUvbSuHlNQRYx98SeXfyGNwK6YWGyOTECEMI9SzXMSAeY116dI8YmjLpqCoRQJBKoCdBmME9CW1YiVnrIdQm3QCrduHAEjJeMlLqHhH6Cjce8pdvp5YBG1+tNVQtM6OQwaM3WR4I6Yx2/xp+6ClHALUGLY/u2ehdvPeBiI6AtK8Oz159gw5qlgd9ZsXgBFCeTmG6SybIoDRNEvkKC4NMZYxM6QT/kGusBj15+5nZuWlW36EQEW/OtuNhxXTeQhKYrh+UM/ohLEOSylAHNsBOJ46KqhfaCuggQ+Mb8R3ieD/SCmtWjL3egkM0TagKiVl3V1yoex6QusyJnahqdSgiYNsGtbbKGL6oagUi3IV7kILf52uKzoburw/fCxKZSi0G64/tvtfEESBmeKGvLrpkjaHg5smYgSfI4xRd1Vrv39G0sYjhITM0JJZgUCu++AQDAkkX5AC+Y/XodKxnJEmARihQ14BCkW2D053ik/WkNjkSAaZHvWk23ifEemdSA/RBy0wsBjaL0nOodCAFvkDMi3sCY15Gb2zmApmEy58vhZgapRon9vcDIi4+p94VshCAnS9hIzAOkTP0NyJlvh1TNpFJ4SYRVbCFA6nE6yGM5IClcvvOQ+y8JOH9jmGuKX4oe2bPFow0BByG4OvSEAwYGBgYGBgYGBobU8BepToONUdDx2gAAAABJRU5ErkJggg==";
        const string SmallIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAB+UlEQVR42u2Yu0oDURCG52RvMYo3FMRCUGytLAQrL521nYVgaSuCYGWhTyBqIT6BWNqIYCEGGxHtTWEXwRg37sVN9lgYNTobFXST3eT/YCFMTs7u/JmZM7NEAAAAAAAAAAAAAAA0FaIeN12am5Bvn5OG8m5f3zsWDSPAcoWTb/gB6yoFqIcINROguzNFrldi66T/WRav5JOmJNi6td2jUJ5V/Y9NVhem2b/d1mLEogYkwtr49PKG2QxN4SGYSNRVALWWN0sldSrYJrcb+kdKSC8wVSItQKkkqzrcFCmQvsow28hwf3PXgGrkCw67Hkz7/brLW5R/ctjvVuanZIRTwKeC/czsuUcr8hGgUozYWJyRlYfGyuahaDgBOttaXrtGn/eNYZyY/yaAofGtLNf7VfOpqkq8U8DQa+vAg2lHLwLOrzM0NjL47ZrsvUlKQJ8fFNpekTdDQkS8CFquy2y24zXHKaBp36dBV3trQMFL8n2+1IPbbC4e4/Dk6JAc6OsmIqL+3g72vfNc/LMA2/tp0bB9gFM+MXKmFf9GKJvjE19Pe6qq0w1RA6QMpVUn6ccoAvRyIfR/EMMszw16QOH82lA5bjF+KRDUFZoBwxKGoV+yc5AWkX8fcHKREXFzPrTX4ouz41WLwNb+mSAAAAAAAAAAAAAAAEC9eAGDbqFHr+nDkwAAAABJRU5ErkJggg==";
        const string TexPng = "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";
        const string IconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEMElEQVR42u1aSWgUQRT9vUx3z2SbaBQJrlEPggE1KCIhRkEPXjwJoqAXT3oQEdSbNxFFBA8eBA+KCoKXHEWQCEFFQcQRPbjgGtzQSTrTe3V7mGTSk6qe1HT3dE+0HhSEmumq+i///3r/9wAwMDAwMDAwMDD8n+DS2PT0oR3ezLk/ql75+9LtEe6fIeDkgW1VxuqmDZ1tWahFgCKLAADQosjTpF25yzUtAdv7eryNa5fhH3j4lG7akFMkbF4S+elDceVj+b/nJwgA4Oy1+7GcXYyLSVnElyoZNjbXmpPBdb1Qe/hJOr5/kLjIhZvDXCIEHN3bXzlA4c0o9XOmhSDjM2QKluNWGVjL+HJ4iFAynGQ84NTB7RjbGYEPvWlHq0Kctx0XAAAQQgAAoBkWMVzihNjIxVuUcMsLggCGVQ6fH39Ks64lCCkQYCO3ygtI8R508JHn76F/XU9d+5UMBwSBi83w0AQUfdl4UVd76I1/FUsEUtF0sszKodY9cWDQO3edPhFSBfLTVx+hqOpVxvsx0LcaCm++1Me8wGPDdlBlOKg8Go1Yc8DCzpaaAicqOlqU2AngIQX0rupumlqAygNEnofl3Z2EfGD47vHo7tqeUwihAqBI4twIgXw7rvFRgOrjuNoJluiuPP6Q56UYAvm22WNyfj4XG8GGaaeXA1TNJA5J5GtK2PoIzRLnR3+NVwYNzhze5cUeAo8LH2Bz7/LAzwfWr4Sh4QLsHuwFAIAPX39Pu3YJd21nUvbSuHlNQRYx98SeXfyGNwK6YWGyOTECEMI9SzXMSAeY116dI8YmjLpqCoRQJBKoCdBmME9CW1YiVnrIdQm3QCrduHAEjJeMlLqHhH6Cjce8pdvp5YBG1+tNVQtM6OQwaM3WR4I6Yx2/xp+6ClHALUGLY/u2ehdvPeBiI6AtK8Oz159gw5qlgd9ZsXgBFCeTmG6SybIoDRNEvkKC4NMZYxM6QT/kGusBj15+5nZuWlW36EQEW/OtuNhxXTeQhKYrh+UM/ohLEOSylAHNsBOJ46KqhfaCuggQ+Mb8R3ieD/SCmtWjL3egkM0TagKiVl3V1yoex6QusyJnahqdSgiYNsGtbbKGL6oagUi3IV7kILf52uKzoburw/fCxKZSi0G64/tvtfEESBmeKGvLrpkjaHg5smYgSfI4xRd1Vrv39G0sYjhITM0JJZgUCu++AQDAkkX5AC+Y/XodKxnJEmARihQ14BCkW2D053ik/WkNjkSAaZHvWk23ifEemdSA/RBy0wsBjaL0nOodCAFvkDMi3sCY15Gb2zmApmEy58vhZgapRon9vcDIi4+p94VshCAnS9hIzAOkTP0NyJlvh1TNpFJ4SYRVbCFA6nE6yGM5IClcvvOQ+y8JOH9jmGuKX4oe2bPFow0BByG4OvSEAwYGBgYGBgYGBobU8BepToONUdDx2gAAAABJRU5ErkJggg==";
    }
}
