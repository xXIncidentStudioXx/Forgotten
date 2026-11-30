using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// A model baked outside the game and kept in its code (2026-11-17 19:10 - the Stone Hammer and Wooden Tongs, built of boxes at any angle:
    /// Claude's tools2/): its triangles' corners as little-endian 16-bit numbers in base64 - positions in blocks x 2048, uvs x 16384, three
    /// corners a triangle, each face its own (flat-shaded). Loaded as a Mesh with no fire glow (vertex colours black), as the other item models.
    /// </summary>
    public static class BakedMesh
    {
        public const float PosScale = 2048f, UvScale = 16384f;
        public static Mesh Load(string name, string pos, string uv)
        {
            var p = Shorts(pos); var t = Shorts(uv);
            int n = Mathf.Min(p.Length / 3, t.Length / 2);
            var v = new Vector3[n]; var u = new Vector2[n]; var tris = new int[n]; var cols = new Color[n];
            for (int i = 0; i < n; i++)
            {
                v[i] = new Vector3(p[i * 3] / PosScale, p[i * 3 + 1] / PosScale, p[i * 3 + 2] / PosScale);
                u[i] = new Vector2(t[i * 2] / UvScale, t[i * 2 + 1] / UvScale);
                tris[i] = i; cols[i] = Color.black;
            }
            var m = new Mesh { name = name };
            m.vertices = v; m.uv = u; m.colors = cols; m.triangles = tris;
            m.RecalculateNormals(); m.RecalculateBounds(); m.RecalculateTangents();
            return m;
        }
        static short[] Shorts(string b64)
        {
            var bytes = System.Convert.FromBase64String(b64);
            var s = new short[bytes.Length / 2];
            for (int i = 0; i < s.Length; i++) s[i] = (short)(bytes[i * 2] | (bytes[i * 2 + 1] << 8));
            return s;
        }
    }
}
