using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Wrought Iron Ingot (2026-11-16 21:42, user: "lets make a Rot Iron Ingot model"): what the Clay Ingot Mold casts, knocked out and turned
    /// over - voxels at 1/32 of a block, as the mold's: a plain block 6 x 12 and 3 high, no trim on its top (2026-11-16 22:42, user: "lets make
    /// ingots no trim on the top"; till then its top layer was 4 x 10, bevelled). Wrought iron: a dark blue-grey, grained along its length with slag streaks that come and go, a few bright
    /// pits, a fleck or two of rust; its top faces a little lighter. Each voxel its own pixel of its sheet (x across, y x LZ + z up), and its
    /// picture baked from the same (Claude's ingot/make.py; metallic since 2026-11-17 - a broad highlight across its top, its sides bright at
    /// the top edge - and in the world the shader's metal shine, Metal). Nothing makes it yet - pouring into the mold is still to come.
    /// </summary>
    public static class WroughtIronIngot
    {
        const float Pixel = 1f / 32f;
        public const int LX = 6, LY = 3, LZ = 12;
        static Mesh mesh; static Texture2D sheet, icon;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mesh = null; sheet = null; icon = null; }

        public static bool Is(ItemKind k) => k == ItemKind.WroughtIronIngot;
        public const string Name = "Rot Iron Ingot";   // (2026-11-17, user: "lets Call this ingot a Rot Iron Ingot")
        public const string Lore = "A bar of rot iron, grey and grained with slag, blotched and crusted with rust. Heavy for its size.";
        /// <summary>How metallic it looks, dropped or held (the Torch Wood shader's _Metal - 2026-11-17, user: "ok lets make the igot metalic").</summary>
        public const float Metal = 0.6f;   // (0.85 until 2026-11-17 00:35 - less, now it's rusted)

        // a plain block (no trim on its top since 22:42; eaten by rot 00:35-00:38 on 2026-11-17, then back to the plain block - user: "lets keep its shape but i like the texture")
        static bool Solid(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ;

        /// <summary>Its mesh (in blocks, its foot on y 0, centred across); shared.</summary>
        public static Mesh Build()
        {
            if (mesh != null) return mesh;
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (!Solid(x, y, z)) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = y * Pixel, Y1 = (y + 1) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!Solid(x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!Solid(x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!Solid(x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!Solid(x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!Solid(x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!Solid(x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            mesh = new Mesh { name = Name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = cols;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            return mesh;
        }
        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        /// <summary>Its sheet, for the mesh; shared.</summary>
        public static Texture2D Sheet() => sheet != null ? sheet : (sheet = ModelKit.LoadPng("Wrought Iron Ingot", SheetPng));
        /// <summary>Its 64 x 64 picture, baked from the model.</summary>
        public static Texture2D Icon() => icon != null ? icon : (icon = ModelKit.LoadPng("Wrought Iron Ingot Icon", IconPng));
        // its picture over its 2 x 1 slots (2026-11-23 19:25, user set it in the Items page: "Rot Iron Ingot: 2x1 (was 1x1)")
        static Texture2D laid;
        public static Texture2D LaidIcon() => laid != null ? laid : (laid = ModelKit.LoadPng("Wrought Iron Ingot Laid Icon", LaidPng));
        const string LaidPng = "iVBORw0KGgoAAAANSUhEUgAAAIAAAABACAYAAADS1n9/AAAFuklEQVR4Xu2cy3IbRRSGe2RdLFm+xErAMZIxgtgxJEDhmE0qG9hAdiEPwAvwBKx5kWzYUamwIFVQJFQMKxIqFxcuuUwwMZFxYgnLju7yDNVK4USWZv4jTavVGvW3tFvq7nP+OX16+rQY0ww0xkDP3gNcOjNtHZ3G1ZU02a9+D9ig77h4eqrJaU1/sGHY7xM6Xy0AIl+cn6X6qImHmRKxF/l4XgCftnjaOJQYmYwNS/MIH0/HCnOBkgL46pNTLW1x5+88aaqlmklqJwsuJFWjgDABXP74gq2A5600tHUkKHZt09BwFMBnH52HUckw5DluMT5CjgJe49WFD+pTmiutw6ktJeasL6+vUVY5cRFA08ymf+rwj+fiO9BEj0bnYBvRCFsC3FKomEosA+fi0Yap3Ksedzs1oawNv0WKAlSkCCBlTJPyADcsJV44jhsJMbO/hpoMBFIEYMeq+UrDv8ZCE9DoS4k/YBsKPNyqJgI+HtnLQNsCaJX07fqw41arNYpfhMATJUoUkAlfSt4L4DxANo4CkJnha+ikgm8SGtOWOMetwjvJGev0G6/DzigRYKyK1T82jiMJZ76ClwFKBKAsAZQkcJw4bgq+Ibyttky4O69z5dp1uBVsewnwEhsRnCyOe2nCLVBKAHu5XRgFIrPvstQG9gqUfh9j+AxyFEBIEcD7lRWWib2NxlInnDhDaqcRAxRAdGwU9jSbXYFtYpnfySKQBV9vzQO1Do74eCh5wCE+d7EOCoDCzuQCO55dpTSVBk+UeKhUFZ9/yHZo/GFBcJuLQIgABoVjcx/aTrVSLZPMUNzE0VImjgIIBALsQWqdnZ3H2bJMeCJY2LhP6jIGIhMlNxlPLsK+goEQWQSy+PzSRevK1e8cw6CyESD/5z1HOxmE/TJyvkbwcXAGrEtm7QDaHDm+F+Qe3iFFAZnwnEtEHkCLAIQ3T8j5GnfcDTZvjyf2dt19qegIgFBx29Xt7enRXIW/7ELkjCm2F5BTh0CLAARU3HZ1uj3NZbNNM7YOfiVYAcPPOygikIUwAfSaZ3v7LYewPYoz+HD2ca+H3zMcBVAsFNgJ4xl7sGaxs3Pd2QrOFpqLHCkncPX1yx/omeH6BV6t/c2Py7ZbwY4igN1xLOUItpXDNd3BsvBrbrIAKGfwouCVM9QoIAvKSaUIFnxP6l+TMmmuoTjZCVovGsipMq7X/5+CDz+ZspAuAJWKMUeK28/tPOQnVS1HyriqSRT8NhWvpu42QgUgqxgzUfunbpf00GvQPpHClnK1jfwaHL8HoQJCBeDE9upvh/9+vso5k4zJqyIeZEgCME2LLa/vsOFQGNqqVHvh6G4zXX7M0iEcBbxOvtj57w84CiC1uWWwWNgKY79r2iRXrMJP5I0ibGNZtAphO0gRoBfw+/Qyf6CBAl+3KzVvLU3KCkAk+SJ+knIWfiI54YC6ZWad0BMB8KBFMeN+CTslb+L1zzAovQ0mwgVwcGCyMqHSluSSEfvCSY0Y2hJAvuyt9U/TRknYSmWSLQRbH7lq1ONpNUQaFIwAqUzRuBB9YmXYCdIXajrntpFs+DDlEmithvMkJ6AANJhb1Vnc6AiqJKYDK4CsOdLgkn99jU+fHVbV3YsX1eg7AWSiMw02fJrH+wldOWSPFAHEx5tLt8ZCuOvNUNxh6BoRYC+8RGIiSOqzRLgAolED/HskGk9DigDLf+0Z8zNRi2m99IThsP2efoLhl3NOB/QkAWja52TY+R5k1sRn7DK2iloALxEM4nsGkz58sthPeEIA8VHnreAuw69F3RZW9Cs9E0CqdgzarByMwDbxUXwcrLGnLQEUq/h+Pyc9hG+26u2HGmg/DDjkCJB6lDYWJ09660V4H3Pr5vf4HTgBsgA07rl242chThOJFgBg+acflHOaSDwrgG9v/uJpx4lCKQHcuH1fO00yrgXw9d2tFk7bkjwNjUbTEf8Ba1iW6ewGOuwAAAAASUVORK5CYII=";

        const string SheetPng = "iVBORw0KGgoAAAANSUhEUgAAAAYAAAAkCAYAAACqqEt1AAACQklEQVR42n2S0W4aVxRF1zlzhxmCjRhKQgBbxrFsVVUrWeof5KV/3W9IpShVS00TOYbYGXswxmGGuXNPH3hO99t+WltLW367eGWX4w5XrRMQ4XmzwczQqgnMkykiQn81I2/aiAgqwOR5TgiBIrugz4Yzu0VPsoQPdR+A6sWQw26Xdqy4L60RkQiiSmuz5Gz3iXfLb6iIkDdt+qsZIsI8mVI1AT2zW/psKLILQghMnucIoO1YOex2qV4MAfhQ9znJEpTvxG3rwFO1pqtKAH6KH/gjr9ArGfLAAVnxN6rKTecNBqiZMYi2PPTOMTPeVB9JIkWP/Bdyn+J9Q7eY8Vd0RN67QEvfEMzwvkaAMh3gnEO7iSNjQxy3eB+fIyKIKO46OSY1A9nPLIrVXvvim+KcI1v9w6gdaHzNL36GOuco0wECeF8TzCh9g4ooIsL7+Jw4bpGxoZs4nJlRFKs9QCBtt7mW4++7UhEhy3r7ZlButxxX16hZwMz4uZ5R1zsKDlhXHvXek5Y5BjgXoyKkLkJ/rK9Yr9eoCE+f/uSweeTrwRRdRC8ZN3ckTnl7OeHJ9dh1hqiKcNByKPD55h4RwUJAo8GUbd2wrjzLzimvR2PSMse1q3uuZYCslpxGc+aPj4z8HbrrDHlyPd5eTkicMm7uWEQvUQsBEeHzzT0Ke54ImpY5r0djlp1T1pVnWzdEg+n//KpMBzwsF/zKv7jEUQejyT+iooqZcTT5gQBsdp5ghraebzn0K35/d0PlA4voFePmK/8B/V0L7TsX+4kAAAAASUVORK5CYII=";
        const string IconPng = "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";
    }
}
