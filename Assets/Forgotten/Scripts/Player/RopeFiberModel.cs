using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Rope fiber's model (2026-10-26, user: "let's add a new item Rope Fiber" - "let's do a 3d model"): a bundle of straw
    /// strands lying along its length (no wrap round the middle since 03:47 - user: "get rid of the brown wrap"), the strands'
    /// ends uneven and splayed - the top ones lifting, the outer ones spreading sideways. Made of small boxes in sixteenths of
    /// the item's cube, like the sticks and rocks (LyingModels), resting on y = -0.5 and filling the cube end to end.
    ///
    /// Textured (03:52, user: "let's redo the texture as well for rope fiber"; darker and less streaky 04:00) from its own
    /// 32 x 32 fibre texture: dry straw with the grain running along the strands, in three bands of tone (light at the top, mid, dark at the bottom). Each
    /// strand takes its two rows (a sixteenth) from its tone's band, at its own spot along; a strand's three pieces share it,
    /// so the grain runs on unbroken. A block's pixel size: a sixteenth is two texels. Used dropped and held (DroppedItems).
    /// Its inventory pictures (Icon, TallIcon) are renders of the same boxes and texture, made outside the game (Claude's
    /// fiber/render.py) and kept here: if the boxes or texture change, they're made again.
    /// </summary>
    public static class RopeFiberModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels
        static readonly int[] Boxes =
        {
            -4, -8, -1, 3, -7, 0, 17, 17,
            -8, -8, -2, -3, -7, -1, 17, 17,
            2, -8, -2, 6, -7, -1, 17, 17,
            -4, -8, 0, 4, -7, 1, 30, 1,
            -7, -8, 0, -4, -7, 1, 30, 1,
            4, -8, 0, 8, -7, 1, 30, 1,
            -4, -8, 1, 3, -7, 2, 9, 19,
            -7, -8, 2, -3, -7, 3, 9, 19,
            2, -8, 2, 7, -7, 3, 9, 19,
            -3, -7, -1, 3, -6, 0, 12, 30,
            -7, -6, -1, -2, -5, 0, 12, 30,
            2, -6, -1, 7, -5, 0, 12, 30,
            -4, -7, 0, 4, -6, 1, 9, 19,
            -7, -6, 0, -3, -5, 1, 9, 19,
            3, -6, 0, 8, -5, 1, 9, 19,
            -5, -7, 1, 5, -6, 2, 19, 27,
            -8, -6, 1, -4, -5, 2, 19, 27,
            4, -6, 1, 8, -5, 2, 19, 27
        };
        const int Stride = 8, TexSize = 32;

        static Texture2D fibreTex, iconTex, tallTex;

        /// <summary>The fibre texture (32 x 32, point filtered, repeating along the grain).</summary>
        public static Texture2D Texture()
        {
            if (fibreTex != null) return fibreTex;
            fibreTex = Load("Rope Fiber", TexPng, TextureWrapMode.Repeat);
            return fibreTex;
        }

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
            var mesh = new Mesh { name = "Rope Fiber Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its inventory picture: the model three-quarters on, corner to corner (64 x 64). Null if it can't be read.</summary>
        public static Texture2D Icon() => iconTex != null ? iconTex : (iconTex = Load("Rope Fiber Icon", IconPng, TextureWrapMode.Clamp));

        /// <summary>Its picture over its two slots in the pack (one across, two down - 2026-10-26): the bundle laid level and
        /// turned a quarter so it stands up the slots (64 x 128). Null if it can't be read.</summary>
        public static Texture2D TallIcon() => tallTex != null ? tallTex : (tallTex = Load("Rope Fiber Tall Icon", TallPng, TextureWrapMode.Clamp));

        static Texture2D Load(string name, string png, TextureWrapMode wrap) => ModelKit.LoadPng(name, png, wrap);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { fibreTex = null; iconTex = null; tallTex = null; }

        // (recoloured 04:41 from the rope grass's own colours - user: "let's update the rope fibers to look similar to rope
        // grass in colour": each pixel takes the toned rope grass's colour at the same lightness rank, fiber/recolour)
        // the fibre texture (Claude's fiber/texture.py, seed 4127; redrawn 04:00 darker, in short pieces of grain with every
        // pixel its own shade - user: "make sure rope fiber texture pixels are not stretched and make it somewhat darker")
        const string TexPng = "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";
        // (render.py 64 0)
        const string IconPng = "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";
        // (rendered at yaw 35 so the bundle lies level, 128 x 128, the middle band of 128 x 64 kept and turned a quarter)
        const string TallPng = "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";
    }
}
