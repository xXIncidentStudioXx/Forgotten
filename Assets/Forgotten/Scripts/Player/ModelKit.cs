using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The little helpers every made-in-code model shares (2026-11-07, user: "merge were needed"): they were copied word for word into
    /// each model's file - the picture loader into 20 of them, the noise into 7. Each file keeps its own short Load / Hash / Noise that
    /// just calls these, so nothing that uses them changed.
    /// </summary>
    public static class ModelKit
    {
        /// <summary>A picture kept in the code as a PNG in base64, point-sampled (pixels kept sharp); null if it won't load.</summary>
        public static Texture2D LoadPng(string name, string png, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name };
                if (!t.LoadImage(System.Convert.FromBase64String(png))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = wrap;
                return t;
            }
            catch { return null; }
        }

        /// <summary>A repeatable 0 - 1 value for a pixel and a seed (the same numbers as the bake scripts' Hsh).</summary>
        public static float Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(s * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }

        /// <summary>Smooth value noise over Hash, at this scale (in pixels).</summary>
        public static float Noise(float x, float y, int s, float scale)
        {
            float fx = x / scale, fy = y / scale;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = Hash(ix, iy, s), b = Hash(ix + 1, iy, s), c = Hash(ix, iy + 1, s), d = Hash(ix + 1, iy + 1, s);
            return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
        }
    }
}
