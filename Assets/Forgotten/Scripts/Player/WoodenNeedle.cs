using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Wooden Needle (2026-11-15, user: "ok lets make wooden sowing needles"): a sharpened Crude Short Stick whittled down with a flint
    /// knife or a large flint into 2 needles - the blade kept and worn by a use, as the Bone Needle's. Each wood its own: its uses 1 for birch
    /// (pine 0), so the two don't stack together.
    /// - Its model: the Bone Needle's shape (BoneBitsModel - a sliver a pixel thick, 10 sixteenths long, its eye a loop at one end), laid with
    ///   the cut log's split wood (CutLogModel.Texture, the sheet's lower half), whole pixels two a sixteenth, the grain along it.
    /// - Its picture baked from the same boxes and sheets (Claude's woodneedle/needle.py).
    /// A part for sewing, as the Bone Needle is: nothing takes one yet.
    /// </summary>
    public static class WoodenNeedle
    {
        const float Px = 2f, T = 0.5f;   // (two pixels a sixteenth; its thickness one pixel)
        // its boxes (centre, size, in sixteenths): the shaft, -3 to 5; the eye's two sides, its far end and its near end
        static readonly Vector3[] At = { new Vector3(1f, T / 2, 0f), new Vector3(-4f, T / 2, -0.5f), new Vector3(-4f, T / 2, 0.5f), new Vector3(-4.75f, T / 2, 0f), new Vector3(-3.25f, T / 2, 0f) };
        static readonly Vector3[] Size = { new Vector3(8f, T, T), new Vector3(2f, T, 0.5f), new Vector3(2f, T, 0.5f), new Vector3(0.5f, T, 0.5f), new Vector3(0.5f, T, 0.5f) };

        static Mesh mesh;
        static Texture2D pineIcon, birchIcon;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; pineIcon = birchIcon = null; }

        /// <summary>Is it a Wooden Needle?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.WoodenNeedle;
        /// <summary>Is this one birch?</summary>
        public static bool Birch(ItemStack s) => (s.uses & 1) != 0;
        /// <summary>n Wooden Needles of the one wood.</summary>
        public static ItemStack Of(bool birch, int n) { var s = ItemStack.Of(ItemKind.WoodenNeedle, n); s.uses = (byte)(birch ? 1 : 0); return s; }
        /// <summary>Can this be whittled into needles: a sharpened Crude Short Stick, pine or birch?</summary>
        public static bool Whittles(ItemStack s) => !s.IsEmpty && (s.kind == ItemKind.CrudeShortStick || s.kind == ItemKind.CrudeBirchShortStick) && SharpStick.Is(s);
        /// <summary>What a sharpened Crude Short Stick whittles into: 2 needles of its wood.</summary>
        public static ItemStack From(ItemStack stick) => Of(stick.kind == ItemKind.CrudeBirchShortStick, 2);

        public static string Name(ItemStack s) => Birch(s) ? "Birch Wooden Needle" : "Wooden Needle";
        public static string Lore(ItemStack s) => "A needle whittled from a sharpened stick. Put it to a spool to sew with. Not as strong as bone - it wears out twice as fast - but it will sew.";

        /// <summary>The mesh, in blocks (lying along x), for CutLogModel.Texture's sheet (shared by both woods: the sheet decides which).</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < At.Length; i++) Box(v, n, uv, tris, At[i], Size[i], i);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            mesh = new Mesh { name = "Wooden Needle" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }

        // a box (centre c, size s, in sixteenths): each face laid with whole pixels, two a sixteenth, from its own spot on the split wood
        // (u 2.., v 2..28 of the 64 x 64 sheet) - its long faces' pixels along x, with the grain
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 c, Vector3 s, int which)
        {
            var h = s * 0.5f;
            for (int ax = 0; ax < 3; ax++)
                for (int sg = 0; sg < 2; sg++)
                {
                    var nrm = Vector3.zero; nrm[ax] = sg == 1 ? 1f : -1f;
                    int ua = ax == 0 ? 2 : 0, va = ax == 1 ? 2 : 1;
                    int nu = Mathf.Max(1, Mathf.RoundToInt(s[ua] * Px)), nv = Mathf.Max(1, Mathf.RoundToInt(s[va] * Px));
                    float u0 = 2 + (which * 9 + ax * 13 + sg * 5) % (60 - nu);
                    float v0 = 2 + (which * 7 + ax * 5 + sg * 11) % (27 - nv);
                    int at = v.Count;
                    var P = new Vector3[4];
                    for (int q = 0; q < 4; q++)
                    {
                        float ku = (q == 1 || q == 2) ? 1f : 0f, kv = q >= 2 ? 1f : 0f;
                        var p = Vector3.zero;
                        p[ax] = sg == 1 ? h[ax] : -h[ax];
                        p[ua] = (ku - 0.5f) * s[ua]; p[va] = (kv - 0.5f) * s[va];
                        P[q] = (c + p) / 16f;
                        v.Add(P[q]); n.Add(nrm); uv.Add(new Vector2((u0 + ku * nu) / 64f, (v0 + kv * nv) / 64f));
                    }
                    if (Vector3.Dot(Vector3.Cross(P[1] - P[0], P[2] - P[0]), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                    else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
                }
        }

        /// <summary>Its sheet: the cut log's (the log's or the birch pine log's).</summary>
        public static Texture2D Texture(ItemStack s) => CutLogModel.Texture(Birch(s));
        /// <summary>Its one-slot picture (64 x 64), baked from its model.</summary>
        public static Texture2D Icon(ItemStack s) => Birch(s) ? (birchIcon != null ? birchIcon : (birchIcon = ModelKit.LoadPng("Birch Wooden Needle Icon", BirchIconPng))) : (pineIcon != null ? pineIcon : (pineIcon = ModelKit.LoadPng("Wooden Needle Icon", PineIconPng)));

        // (woodneedle/needle.py <out> <sheet> y:200 - the boxes above over the cut logs' sheets, lit as the Bone Needle's picture)
        const string PineIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAACOUlEQVR42u3Xv2vUYBwG8OfNj7t6aCv1sGDtISgUFSOCiAURvNMuDh2tN4iDi/+Fg1qh3bsWbEXHrg7FSidxclFQl2IXtYiWyl2SN69LmuSNCV61cpf2+UyXn7zf533zTQ4gIiIiIiIiIiIiIqK9QuyFIu/dritte24pqtvaTYU+uHNNK7Tl+gAAGSiYRvZcFz6Ay84xdX1sNNr2ZfDbOe9Wv6A6UNmdASS9/7QOz5fR9s+2F/1e+7qB4eoBAMDdiQtqdvGVKGwAt8bPKT8ItMK32JaphQAAhhDYV7LwbaNVrCbYvHpW+Yli+kq2djwZQqVs48dmRoFC5G4/XXojemIF3LhyRqUHaoRNy7JMbIXQcj30lWwcCZdy8pqPa+uZ91ZKwQ/i3iiDoHs94GbDUbZpavvanh8NNB1C7fBAx/de/fwdQ4P7M4+ZhpF73X8JYLLuqLKtF+qGs+hJiXQIx4cHw+dR5M5UnqmFZQEAF0+NqE7OX1x5K3asBzQbjhKp96uU8TiSIbi+xNFqf7Ss42cyOZj8AB49efnHsU5cOqnyCv2nL8Fmw1Hlkr5Y2uFHBgAkQ5BSRUvXsuKl53lxM8sL4OH8sujap/Bk3VHpWQOgvVKSIRzqryS6c7zf1QrNDmD62UrPvH0sABg/f0LFTUlqIdSGDmZemPXFldaNGf2rAABgdKQa7dxsudu6yf3HLwr7p2pbb4FOGlEhA3j++oMYO12LHoOZHnpGiYiIiIiIiIiIiIiIdsovC62vb9M5+FsAAAAASUVORK5CYII=";
        const string BirchIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAACL0lEQVR42u3XvW/TQBgG8Mdnu3EtdgaQQOKfYKzEBAOwIDHQESJADBXQZqgQgpKGARUJoZSJAUYW/hAmRIZGgiCEqJAYShsTf3EMqS93TgwpH6Vunp+U4RI7uee91+cYICIiIiIiIiIiIiKiSWFNQshnK4tSH8/OLanczn4K+qJ51wi62Q0AAEmawrHtkeeUvgDnT5+Q507NqLGUw8e02h0cO3Jo5PliP3XA2w+f8P7junq12h202h0AwJu1d+q41foNWeoOeLB4VcZJYgTPfJcSwjK3Nq8yBa8yhfXPX8q1CTZqVRknqRr7XsX4XC+CbdvY+Lo1HDBXDFsMmv72w6fWnuiAezcvyvxEheiPXcdGVoSgF8L3Kiq4fs6o8P09QWJjs6vGiVa0Xb8Elheq0nXM3TiMYjXRfBEyrraDx7kAmVev13D08MFBcP18pzim869W1J/2jPd6YbQdIEW+CK7bn4awBu2ZpMlYv7WwvGoBwMmZ43Kc45vPX1p/bQ9o1KpSCPNGEseDietF6IUR0jQ1AufbuLAAEqjdf/LLuV6+cEYWBf2jf4KNWlUe8H3jva0g0K5XYRQgC+VoKx1tt/rPCjBfb+76pqxmUp+/JAFgOrfThlGkAutFKFrpxLLGbtu9wAGAK7NnVet864VDRVCr3g129OX/Y0V/uwP00HpQvV2LXF96XNqHqh3dBcbZiEr7OLxy65q6DObuPJqIx2QiIiIiIiIiIiIiIposPwDGwL8QGYdrtAAAAABJRU5ErkJggg==";
    }
}
