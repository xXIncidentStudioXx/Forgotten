using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Tree seeds (2026-10-30, user: "Lets add tree seeds"; chose: from leaves broken, from cones lying under the trees - shaken on the grid
    /// for their seeds - one seed for each tree, and planted it grows into a tree).
    /// - The Pine Seed and the Birch Seed (ItemKind 60, 61): a little winged seed - its dark seed and a papery wing - stacking, 72 to a slot.
    /// - From leaves: breaking pine needles (or a birch pine's) now and then lets its seed fall too (LeafChance - BlockInteractor.CollectBroken).
    /// - From cones: the Pine Cone and Birch Pine Cone lie under their trees (WorldGenerator, LyingShape.Cone); one alone on the making grid is
    ///   shaken for ConeSeeds seeds (Inventory.Made).
    /// - Planted: right-click the top of grass or dirt with one (BlockInteractor) and it comes up as a seedling, then a sapling, a young tree,
    ///   and a whole tree (BlockWorld's "Tree seeds growing up"). A seedling, sapling or young tree broken gives its seed back.
    /// Its model: boxes laid with its own little sheet (Texture), whole pixels, two a sixteenth; its picture baked from it (Claude's
    /// seeds/seedicons.py). The mesh in blocks, its underside on y = 0, centred.
    /// </summary>
    public static class TreeSeeds
    {
        /// <summary>The chance a broken block of needles lets its seed fall too.</summary>
        public const float LeafChance = 1f / 8f;
        /// <summary>How many seeds a cone shaken on the grid gives.</summary>
        public const int ConeSeeds = 3;

        static Mesh pineMesh, birchMesh;
        static Texture2D pineTex, birchTex, pineIcon, birchIcon;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pineMesh = birchMesh = null; pineTex = birchTex = pineIcon = birchIcon = null; }

        /// <summary>Is this kind a tree seed?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.PineSeed || k == ItemKind.BirchSeed;
        /// <summary>Is it the birch pine's?</summary>
        public static bool IsBirch(ItemKind k) => k == ItemKind.BirchSeed;
        /// <summary>The seed of a pine (or a birch pine).</summary>
        public static ItemKind Of(bool birch) => birch ? ItemKind.BirchSeed : ItemKind.PineSeed;
        public static string Name(ItemKind k) => k == ItemKind.BirchSeed ? "Birch Pine Seed" : "Pine Seed";

        static float Hash(int x, int y, int s) => ModelKit.Hash(x, y, s);

        // its boxes, in pixels (a thirty-second of a block): centre, size, and which part of the sheet (0 the seed, 1 the wing) - the seed,
        // its wing out from one end and narrowing (a pine's 3 x 2 x 4 seed and a 5- then 3-wide wing; a birch pine's smaller, darker)
        static readonly Vector3[] PineAt = { new Vector3(0f, 1f, -2f), new Vector3(0f, 0.5f, 2f), new Vector3(0f, 0.5f, 5.5f) };
        static readonly Vector3[] PineSize = { new Vector3(3f, 2f, 4f), new Vector3(5f, 1f, 4f), new Vector3(3f, 1f, 3f) };
        static readonly Vector3[] BirchAt = { new Vector3(0f, 1f, -1.5f), new Vector3(0f, 0.5f, 1.5f), new Vector3(0f, 0.5f, 4f) };
        static readonly Vector3[] BirchSize = { new Vector3(2f, 2f, 3f), new Vector3(4f, 1f, 3f), new Vector3(2f, 1f, 2f) };
        static readonly int[] Part = { 0, 1, 1 };

        /// <summary>The seed's mesh, in blocks (its wing along z), for its own sheet (Texture).</summary>
        public static Mesh Build(bool birch)
        {
            var have = birch ? birchMesh : pineMesh;
            if (have != null) return have;
            var at = birch ? BirchAt : PineAt; var size = birch ? BirchSize : PineSize;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i < at.Length; i++) Box(v, n, uv, tris, at[i], size[i], Part[i]);
            var cols = new Color[v.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.black;   // (no fire glow)
            var m = new Mesh { name = birch ? "Birch Pine Seed" : "Pine Seed" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            if (birch) birchMesh = m; else pineMesh = m;
            return m;
        }

        // a box (centre c, size s, in pixels): each face whole pixels of its part of the sheet (16 x 8: the seed's 8 x 8, then the wing's)
        static void Box(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 c, Vector3 s, int part)
        {
            var h = s * 0.5f;
            for (int ax = 0; ax < 3; ax++)
                for (int sg = 0; sg < 2; sg++)
                {
                    var nrm = Vector3.zero; nrm[ax] = sg == 1 ? 1f : -1f;
                    int ua = ax == 0 ? 2 : 0, va = ax == 1 ? 2 : 1;
                    int nu = Mathf.Max(1, Mathf.RoundToInt(s[ua])), nv = Mathf.Max(1, Mathf.RoundToInt(s[va]));
                    float u0 = part * 8 + (ax * 3 + sg * 2) % Mathf.Max(1, 9 - nu), v0 = (ax * 2 + sg) % Mathf.Max(1, 9 - nv);
                    var P = new Vector3[4]; var T = new Vector2[4];
                    for (int q = 0; q < 4; q++)
                    {
                        float ku = (q == 1 || q == 2) ? 1f : 0f, kv = q >= 2 ? 1f : 0f;
                        var p = Vector3.zero;
                        p[ax] = sg == 1 ? h[ax] : -h[ax];
                        p[ua] = (ku - 0.5f) * s[ua]; p[va] = (kv - 0.5f) * s[va];
                        P[q] = (c + p) / 32f;
                        T[q] = new Vector2((u0 + ku * nu) / 16f, (v0 + kv * nv) / 8f);
                    }
                    int a0 = v.Count;
                    for (int k = 0; k < 4; k++) { v.Add(P[k]); n.Add(nrm); uv.Add(T[k]); }
                    if (Vector3.Dot(Vector3.Cross(P[1] - P[0], P[2] - P[0]), nrm) >= 0f) { tris.Add(a0); tris.Add(a0 + 1); tris.Add(a0 + 2); tris.Add(a0); tris.Add(a0 + 2); tris.Add(a0 + 3); }
                    else { tris.Add(a0); tris.Add(a0 + 2); tris.Add(a0 + 1); tris.Add(a0); tris.Add(a0 + 3); tris.Add(a0 + 2); }
                }
        }

        /// <summary>The seed's sheet (16 x 8): its seed's colour on the left - a pine's dark brown, a birch pine's near black - and its wing's on the
        /// right, papery tan or pale grey, veined along it.</summary>
        public static Texture2D Texture(bool birch)
        {
            var have = birch ? birchTex : pineTex;
            if (have != null) return have;
            Color32[] lo = birch ? new[] { new Color32(40, 38, 34, 255), new Color32(132, 128, 116, 255) } : new[] { new Color32(58, 38, 22, 255), new Color32(140, 114, 78, 255) };
            Color32[] hi = birch ? new[] { new Color32(70, 66, 58, 255), new Color32(166, 162, 148, 255) } : new[] { new Color32(92, 62, 36, 255), new Color32(178, 152, 108, 255) };
            var px = new Color[16 * 8];
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 16; x++)
                {
                    int part = x < 8 ? 0 : 1;
                    float k = Hash(x, y, 61 + part) * 0.7f + (part == 1 && x % 3 == 1 ? 0.3f : 0f);   // (the wing's veins along it)
                    if (part == 1 && y % 4 == 0) k *= 0.6f;
                    px[y * 16 + x] = Color.Lerp(lo[part], hi[part], k);
                }
            var t = new Texture2D(16, 8, TextureFormat.RGBA32, false) { name = birch ? "Birch Pine Seed" : "Pine Seed", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            if (birch) birchTex = t; else pineTex = t;
            return t;
        }

        /// <summary>The seed's one-slot picture (64 x 64), baked from its model; null if it won't load.</summary>
        public static Texture2D Icon(ItemKind k)
        {
            bool birch = IsBirch(k);
            var have = birch ? birchIcon : pineIcon;
            if (have != null) return have;
            Texture2D t = null;
            try
            {
                t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = Name(k) + " Icon" };
                if (!t.LoadImage(System.Convert.FromBase64String(birch ? BirchPng : PinePng))) { Object.Destroy(t); t = null; }
                else { t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp; }
            }
            catch { t = null; }
            if (birch) birchIcon = t; else pineIcon = t;
            return t;
        }

        // (Claude's seeds/seedicons.py - the model and sheet above, ported, lit as every baked icon)
        const string PinePng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEq0lEQVR4Xu2Yz28TVxDHX0ziJI6dOKEQHEKQckEcygWOVS9IlYqoqh4QKqIIeqBVhSpV4kCCUNUK8QcAPdALokX8A61a9dAL6rFSVbUHECVqAiTOD+zE63jttb1Bs8vsznv7drNOArHEfKTI6/Xu2/f9zrx5sxGCYRiGYRiGYRiGYRiGebPoiCv3gyP719Rrf/pzOvb97UpsAToDBlJJT9fd+49ij9VOxJr00bdHnOinuru8uVPxyFxx1Tv+/Z/ZWGNvN+tOEsVTdvX3is4dicDcqQFIZyIhfvv76brP2S4iJ6YTD4ABKoslM3AOxKuYtbq4/2C+bQzpjHK+N+n/bFqNUPFVqykyPX49MKqWVnw7EmrA8cNjUtUHM9bWhDDMusj0+rUAxKuAGWgYBaKP/HLrgjT+sc9ubktWaB/63qG9a8muHdLkQbyObDopVk03OxCd+Fq9IWzbHeTSVycCQxUKK9650xM/vjYzQg2gMwQzdAaAeJWllWrgHIgHwICrV844x+WyXDOoAcjQ0IBz+CqzI7IGIFa9KbpJRkAgdeKXy1Zgd2g0bW3mpNN+IZ2ZyQeuQfEALpdCoSROT/ywpdkRKwMAagBQLNecz/3DGW/yYIAKRB9N+PbyJ4HfSyW/d0ASmt0DAANUNmuINgOSXQlh1fWRU5meN5xTDdsWOzPy9oipD5z9+KiYmpp1jsfHR5xPnXigv7/PewxeoxNfMv2iulFClwCY0CrPDXldp3vc3QLEU9AIEJokWy2QzfoZhWbYtu0tmZmZede8LRAPxKoBQK3ub3fqcoji80+PBQoejbL1sr8AyuVKwAAQTxkbG3a+mlVLPJ5eaDVGAbQ14PjhfYFNT10SFbKnC9HhLAEVyAAwgALVn6Y4AuJVxsf3BgxA8SqV1ar46MtbLRfIyBuoEdEGCK9wWQ0/Uy5+8WHQ8Q75kfBdJx5Ql0M2m3YirxOvEteMlhyDBgkfJGeAbwBy+eJJ59AgVV4Vj9RqrqgGMU8VD9BeITeyyzkHkdfRQ1pz4P3zN7RaWzKA8s6B3dIyoVsXilcpG8E0R/EUHCuV6vFO6xolIJNJOZ+JhN+5quKB/POSODdxJ6A3dhFU+ePhgjTYuwf3hDTLLhApdX83zWD06DWVij66CIoHbNtdeisrqyKXe0uaLogPY8MZEMbta2c8I0aGBz3xKmqUikV3kromiApFqlW3EaOAeB0dSbdl39IMiMPsfNG5DPv+0T1DobcNDvYLIfwkQjE68YuLy9I4GaUBozxbWBajo7tDn9t6t7MJnuYLzt+y8iLkIq+ggYE+MfVkUSwU3E4zCsMwRbPpNkv0HQPEI7roAxuuAZslv+S//tbrDbEvF54d1ATIpkyv/BaaSnVL0wET/iNNUpj4V2LAuUn5bY3WhCiezBW8n8GMv/79P/Ryw/R7geGdcuvcKlteBKO4MXnCyXOapgBkgMrSy8qdU+qG+n8Eday+7k4v+s1mU1z57tdIja/VABXMjjADJq//7M0Pr13PAGAu72YTvT+MbTWA8v03p6QqeP7re5FzC8smNCCOeKBtDNgMap2BDIhrAMMwDMMwDMMwDMMwDPOm8QLuUs/aFBgK/wAAAABJRU5ErkJggg==";
        const string BirchPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAD6ElEQVR4Xu2YzU8TQRiHp19a2gItQcCP4sELIVGMxMS/w4sHL0YToqmgB2IIIcSDNqBejBKN/4oHj5oYjGhCuJhUGhDwg1L6AZQW8w7MdnY6M7tLP6jmfZKmaXe6O79n3pnZLSEIgiAIgiAIgiAIgiAarlwe2PvfBLnsBlKF//BxzvY5mhFbndeNfGsoYOR6++69rfM1E5Ydtip7XoDIvyDEUsDA+T4671v8xysC6sKv/Vo3tZ/7umB5raNA2ykWXkZXZ0TZXzG8SDPJ8KpS6MJ3RNrJbrFk/NTrcdsevEKhYLttI5AK0IWXwcvY3t5R9lsM//pF3NhWbw+PH8kUkV508GK/ab/nA8Loq5CFz+bytDkffn7hm4sPL6NRQpRTgIeV+LFjPkfhgWCghb6nNuyXvtvtJm9mpoxBGIqN1a06bFUAQybA7/fTw7rST29mSKlUXjNGYreUIiG8is7ODnro6rWhmgmpWgCwkc7Q93B7W0XfITzABDycHDW1+fO7vF3qwgNMAE+1MmoqQIQPBALE8CKp1AYhiqcNWXjG7Kcv5PH0y0NVhXQN8PnKc71R2xYND/AxDmRYha8Gyw0cZLDXzo79hUzk6dSksp9GeBEXIWF6z1Gkr3pgaxfg4SXodgWe6fgE/RgMlB+cgGwupw4vgZfg9Xho6VeLYwEqGSpYeBkghC2O6fRmRZNwWH3PAQxeuqC8rl2kC4fqCVC1HuS3tqXX05U9sJnZ3yFk6HYEGH0dTnYG7copinAqYDh20+hnb/SMqc+68O1t5u1UbKsTkM9vVbi5fmNEmVMrQES8RWbIKoAPLxKJhLUjKArgSSQWSXf3CenvZeEZS8sr5MF4vCKvozVg9vO8cQKVDEAXvjUUIruFXVMAr6/cDavwwOrqT+P3TIYuvA5HAnh4GUB/3zm6a+vCq2BCMtmsUgCMvAwmIxgK0sMeya00jL6KQwsQgSc8+K5U2jPdy7nd5aqD0VcB4YHvi0mjydneqLI9DwsPFLlnDpChCw/UTICKUmnfRzab0wqQwWQUD/58cbsqlyw+vMh6Km0psO4CeJZ/rJo+nzrZTT+z0ZeRSCRJNHqaHuKLC2TowtuloQJEQEgwuH936JH8rQbhlZW1t0dWVtaMwz09Xaam6YMnVIZsB2jIFLALK3OGTIgOXkZAuOVWhQcc3Qc4Zeb5I2NBhDVABqsAkWRyyfiKTQER1Tl5AXfvT2gz1nUKxO6ZL/4kPq542tcD5+Fl1pK6VoAOJsOqAqaevZL2EYRYVYDV6Nd9CjhBHGGYAqrwImJlwRSwE75pARljo3cONV0QBEEQBEEQBEEQBEGs+Assc3tSjWs7IQAAAABJRU5ErkJggg==";
    }
}
