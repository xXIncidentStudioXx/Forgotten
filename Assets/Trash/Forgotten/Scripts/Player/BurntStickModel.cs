using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Burnt Medium Stick's model (2026-11-03 20:32, user: "lets make burnt short sticks"; remade 2026-11-03, user: "ok lets make it a
    /// medium stick but burnt down"): the Medium Stick - a sixteenth thick, its twig at a right angle - burnt down from 12 sixteenths to 8,
    /// its twig to a 2-sixteenth stub. Two voxels a sixteenth: the stick 16 x 2 x 2 along x, the stub 2 x 2 x 4 off its +z side at x 10-11.
    /// Its bark the Fallen_Stick block's own pixels; its burnt end (4 voxels) charred black with grey ash and an ember's glow, the char running
    /// 3 voxels into the bark. Its picture (one pixel a voxel: x across, y x 6 + z down) and its icon baked by Claude's burntstick/bake.py
    /// (tex.png icon.png y:150). The mesh in blocks, its underside on y = 0, the stick centred.
    /// </summary>
    public static class BurntStickModel
    {
        const float Pixel = 1f / 32f;
        const int LX = 16, LY = 2, LZ = 6;
        static Mesh mesh; static Texture2D texture, icon;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; texture = null; icon = null; }

        // the stick (z 0-1, all along x) and its twig's stub (x 10-11, z 2-5)
        static bool Solid(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && (z < 2 || x == 10 || x == 11);

        /// <summary>Its mesh, in blocks.</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            float ox = LX * 0.5f, oz = 1f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
            {
                int at = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
                else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
            }
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (!Solid(x, y, z)) continue;
                        var t = new Vector2((x + 0.5f) / LX, 1f - (y * LZ + z + 0.5f) / (LY * LZ));   // (the voxel's own pixel; row 0 the picture's top)
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = y * Pixel, Y1 = (y + 1) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!Solid(x, y + 1, z)) Quad(new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!Solid(x, y - 1, z)) Quad(new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!Solid(x - 1, y, z)) Quad(new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!Solid(x + 1, y, z)) Quad(new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!Solid(x, y, z - 1)) Quad(new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!Solid(x, y, z + 1)) Quad(new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = "Burnt Medium Stick" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return mesh = m;
        }

        static Texture2D Load(string png, string name)
        {
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
                if (!t.LoadImage(System.Convert.FromBase64String(png))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return t;
            }
            catch { return null; }
        }

        /// <summary>Its picture: a pixel a voxel (16 x 12).</summary>
        public static Texture2D Texture() => texture != null ? texture : texture = Load(TexturePng, "Burnt Medium Stick");

        /// <summary>Its one-slot picture (64 x 64), baked from the model; null if it won't load.</summary>
        public static Texture2D Icon() => icon != null ? icon : icon = Load(IconPng, "Burnt Medium Stick Icon");

        // (Claude's burntstick/bake.py tex.png icon.png y:150 - the shape above, its bark from Fallen_Stick.png, lit as stick2/render.py's)
        const string TexturePng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAAMCAYAAABr5z2BAAABSElEQVR4Xp2Sy0sCcRSFvxlnxlc6pgOaJhg9cFX0gKBlULhwUe2CINq17M9r1aJVlEUrCYwe9CAmHHV8kDkzv9Blbgbv+pyPe8+5UiGfFUIIHNdFEh6appIxEiRiETKGTiqVpPZQJaonsJod5mfTmK0uYU1hWo8hD42rK8vIkszG+hpDmNVsc1+t0e606XVsdCNLJBhmxtB5/DBp1Os07S5TQRXfc3q4Kw5KW+K/QfZL6NkNPM8bk/sGuK6DHo+PARS/G9h9ib79OSaXTtYy4sKUcF0PTQ0wcByS8TCxaIij/R0s0+T88ori0uIouH7/h0arhaRoWJaNtFcujYK5rtwS0hR+Bw65dArz6518xmAuZxBLpgmoQdKpBM9vHzy9vNKqf7NQyPs9AM6Oy2J7szh5C3anh6IGJ29h+JHgTN7CTeUOWdHGAH+t6XlUeREXXwAAAABJRU5ErkJggg==";
        const string IconPng = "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";
    }
}
