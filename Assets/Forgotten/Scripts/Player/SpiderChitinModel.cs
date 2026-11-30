using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Spider Chitin's model (2026-11-07 21:52, user: "Now lets do spider chitin"): a plate of the spider's shell, of voxels two pixels a
    /// sixteenth as every small thing's - since 21:57 (user: "Lets make it look more like a plate"; a chipped, broken shard till then) a
    /// smooth-edged rounded oblong 14 x 12, its corners cut, an even voxel thick, bowed gently across (its middle a voxel up, hollow under), a
    /// raised lip round its edge, two darker seams across it where the shell's segments meet - coloured from the spider's own carapace (its
    /// skin's grey-tan mottle, the faint pale stripe down its middle, its lip darker). Its voxels and their colours both come from one picture
    /// (VoxPng, Claude's chitin/chitin.py): one pixel a voxel (x across, y x LZ + z up), clear where there's none - the mesh built from where
    /// it isn't clear, each voxel its own pixel. The mesh in blocks, its underside on y = 0, centred. Its icon baked from it.
    /// </summary>
    public static class SpiderChitinModel
    {
        const float Pixel = 1f / 32f;
        const int LX = 16, LY = 4, LZ = 14;
        static readonly Mesh[] meshes = new Mesh[3]; static readonly Texture2D[] texes = new Texture2D[3], icons = new Texture2D[3];
        /// <summary>Is this the chitin (its model and picture are these)?</summary>
        public static bool Is(ItemKind k) => k == ItemKind.SpiderChitin;

        // ---- cut (2026-11-07 22:00, user: "Ok now lets make cut in half and squares parts"): a plate cut across with an axe or a flint knife
        // into 2 Half Chitin Plates, a half cut again into 2 Chitin Squares - which it is kept in its uses (0 the plate, 1 a half, 2 a square;
        // they don't stack together, ItemStack.Same compares uses). A cut edge has no lip and shows the shell's paler inside.
        /// <summary>Which piece it is: 0 the whole plate, 1 a half, 2 a square.</summary>
        public static int Stage(ItemStack s) => Mathf.Min(2, s.uses & 3);
        /// <summary>n chitin of this piece.</summary>
        public static ItemStack Of(int stage, int n) { var s = ItemStack.Of(ItemKind.SpiderChitin, n); s.uses = (byte)Mathf.Clamp(stage, 0, 2); return s; }
        /// <summary>What one cuts into: 2 of the next piece down (none past a square).</summary>
        public static ItemStack Cut(ItemStack s) => Stage(s) >= 2 ? default : Of(Stage(s) + 1, 2);
        public static string Name(ItemStack s) => Stage(s) == 1 ? "Half Chitin Plate" : Stage(s) == 2 ? "Chitin Square" : "Spider Chitin";
        public static string Lore(ItemStack s) =>
            Stage(s) == 1 ? "Half a plate of spider shell, cut across. Its inside is paler than you would think." :
            Stage(s) == 2 ? "A square of spider shell, cut clean. Small enough to sew onto something." :
            "A plate of a spider's shell. Light, and harder than bark.";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < 3; i++)
            {
                foreach (var o in new Object[] { meshes[i], texes[i], icons[i] }) if (o != null && Application.isPlaying) Object.Destroy(o);
                meshes[i] = null; texes[i] = null; icons[i] = null;
            }
        }

        /// <summary>Its picture for a piece, for the mesh: each voxel's colour, clear where there's no voxel. Shared.</summary>
        public static Texture2D Texture(int stage = 0)
        {
            stage = Mathf.Clamp(stage, 0, 2);
            if (texes[stage] != null) return texes[stage];
            var t = Load(stage == 1 ? HalfVoxPng : stage == 2 ? SquareVoxPng : VoxPng, stage == 1 ? "Half Chitin Plate" : stage == 2 ? "Chitin Square" : "Spider Chitin");
            if (t == null || t.width != LX || t.height != LY * LZ) return null;
            t.wrapMode = TextureWrapMode.Clamp;
            return texes[stage] = t;
        }

        /// <summary>Its mesh for a piece, built from where its picture isn't clear; shared - don't destroy it.</summary>
        public static Mesh Build(int stage = 0)
        {
            stage = Mathf.Clamp(stage, 0, 2);
            if (meshes[stage] != null) return meshes[stage];
            var t = Texture(stage);
            if (t == null) return null;
            var px = t.GetPixels32();
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && px[(y * LZ + z) * LX + x].a > 0;
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (!S(x, y, z)) continue;
                        var tc = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));   // (the voxel's own pixel)
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = y * Pixel, Y1 = (y + 1) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!S(x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, tc);
                        if (!S(x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, tc);
                        if (!S(x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, tc);
                        if (!S(x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, tc);
                        if (!S(x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, tc);
                        if (!S(x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, tc);
                    }
            if (v.Count == 0) return null;
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = t.name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return meshes[stage] = m;
        }

        /// <summary>Its 64 x 64 picture for a piece, baked from the model (chitin/chitin.py); null if it won't load.</summary>
        public static Texture2D Icon(int stage = 0)
        {
            stage = Mathf.Clamp(stage, 0, 2);
            return icons[stage] != null ? icons[stage] : icons[stage] = Load(stage == 1 ? HalfIconPng : stage == 2 ? SquareIconPng : IconPng, (stage == 1 ? "Half Chitin Plate" : stage == 2 ? "Chitin Square" : "Spider Chitin") + " Icon");
        }

        static Texture2D Load(string png, string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!t.LoadImage(System.Convert.FromBase64String(png))) { Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;
            return t;
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }

        const string VoxPng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAA4CAYAAAD0DHg6AAADJ0lEQVR4Xu1US08TURg9d9qZ6WNKS7FQASlIwGdcaIw/QaMmLlAgBCRRwUTBuPBnuFJkIeJKEgX2+ktQo2AVCOFR2iltp/M297adUpCUhYnE9Cxmce/9znyPcz6ghhpq+E9A9tbx+P4dOxCQANhoaoxAENyQ5R1sJbaRz+uYfDu3L6aGGv499sny0b3bts/nASEc6kMhCCKPrc0EdF0H4QieT7w7YlKuSGdspNdOpnYQCPhhGRYikTB4vuDG7ZQM07AQDEp49WbWieNKY3gy2m9PTM2SzvYWxFqP48L5LrQ0N+LMqQ7E2qLobG/FlUvnWPCzsUG7FMcI6A548fo9Y7VtGwHJx+5FQQDvdiOf1yAKPOR0hp3TRj592M9I3PRjWpajh51MDpnsCkSRB88LWIxbyGZzUHIKOJeTMHTdZDGMQOB5hyAg+dHUGAblbGmOIpWSsbG5DTmdRjgUdN7RXlAwSp9HdC4kvxfJZJqVsrq2zhoaORaC1+uBpuvOu3QmW85A1coXgsCzYI4jkCQ/OI5DIikjWOeHYRTSZii2kZWg5FXnfDG+glxWQX19EF6vFxwhSCRTMA2TjdRBcZDspC7gd86jkQb42jywQRAK1bGgwIYPLgIYZrnZgrvQN9aDTE5xCEzTQiqdgYsj4HkeXo+IUJ0E07QrStCKZTOCyek5Mj7Sy6qiPaABbp7OX2V/TaWzyKsqFLVQ6vhInz0xXVBjhZTHR/vsTCYHQggEQYDk9zMHynIahmHA5eLgEUW8nPpwxBzpYKDnqmOSgzDYe73ijSPugZ5rdltr9MDAEjramvFg6FalG4f7b9qXL55FQzhUlYA6tftkDMN9N8putCwLC1+W2AirIf5rjY20JCqmRCrX090dyO0S1EE40dLEdsPnb3H2hBFQuWqaxlRYDVRcVBsl/7AmEo4D3YWHKYGufEM3HAWyDFRVQ2I7hZySr5YAFr7+gNcjwC76ubiR3OjqjMGydvn9ANAx0kyXfq6W3UjroWs7r2pVM6B9optJUQrGYj2Ymf9EllfXkT3EFHjBje9Ly5iZ/7jfUEN7ZPon3C0K6K/hN/uGNyqOzUP7AAAAAElFTkSuQmCC";
        const string HalfVoxPng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAA4CAYAAAD0DHg6AAAB10lEQVR4Xu2TzUsbQRiHf7O7M9nNlxulUDwoUvxn6tGSHEqlCNFSzNWTFz158GaQggRaqKCpPdeLhZYerAfvgigiHqpVk5BkvzNlRpqYBg29eZjnsCyz7zsz++N9AIVCoVAoHhPk38u8nX7B43EThGjI2DZYjOL35RWCIADRCFaKH3t6FIqeodgsLXPX9ZBMJpBOpZBOJXB4dAKTUYRhiJezC109hsjwzetJ/u79Z/nhx94Bmg0HmcwALMuCRgiubiqIwgiUynLJXD7Li+tlIlfEKX95+mQI8RETHAS2nZZNqYs4dAKEUatdxwwq3zXxqDed9ocoaqFSq0PXCCilsMwY7HQSUcQRhlG7zveDzgZrpU+kkM9yscIYlQ0GNSCyEKdWag24ngfH82RTIZ/jxVJZ/nJXIIWZHK/XmyCEgDGGZCIhDaxWazJAXddgxmJYXd9SRiq6kAPxYW2JX1xeY2hwANOFxQeHRNSKMfb8AHPzy7cy7X77CWrosCyzb75fv+/DMlnbH7kBowbGn42i1erIch9jI8PSl+PT845MjuvhulKF6/l9byBs9YMAjnMrltR5Y3uHnJ3/QuOO1vdBmYGj4zNsbH/pzepV9rlU+iGmchN9a/6LPxJqpv/D6IoTAAAAAElFTkSuQmCC";
        const string SquareVoxPng = "iVBORw0KGgoAAAANSUhEUgAAABAAAAA4CAYAAAD0DHg6AAABG0lEQVR4XmNgGAWjYBSMglEwCgY1yEoK+V+SE/N/UDtyFAw6wIjuohVzO/7/+PGTgYeHmyEkvgRDHh0wgQQyEoLhKe/IiXMMh46eYbh7/zFRvmUBqeLj5YYrlhAVZuCS42CQEBcjygCwC758+w5X/PfvP4YPn74wMDODpQgCsAvY2FjhCkFsdjZWBhZWZoKaQQBsADMjE0NeesT/////M9y6+5CBkZGRQVxclCgDRsEoAAFwbls4ren/q9fvGISF+BmSchsJ5kBkAE6Jew+eZGBlYWbg5OQgOVgheYGVhUFVWZ7h37+/JBsAznLff/xkePfhI8OPn7/IM4CZmZmBmYmJ4StStiYWgL3AysrK8PLNO4ZfP38Tq496AADW70Ty5XmIRQAAAABJRU5ErkJggg==";
        const string HalfIconPng = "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";
        const string SquareIconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAFOElEQVR4Xu2a208cVRzHp7ssLMvKHRYhxQuXNihaE2v1QV988MkHE/8EiVFbog9NNG3VYNRoY1IBExOMifqikUefjPpijFVjS0ugXNtaUmFbyhZKqQvLrjlz9rs957fnzMxe2Jp4Pglh2Tkzc76fc+Y3ZyZYlsFgMBgMBoPBYDAYDIZSMjL0bor9lPKclF134uS60H2HjpS8PyU94acfD6T8Pr+j863ElvXya2+79mvw+LFU/+F3XNu5UfABvMCC03ZUBAtOUYlgwWm7QkTsqABVcEoymXR1yESoghdDxI4IGBJGKVAeUAacm//L/r62ttr+XV9Xo2yXSo/31eUVbRtGZWUws3/fQe+1pKgCxOAUiEBwAAEAIhAcMAG0DQ1O8SKiKAI+/+S91M2NW45Tee7CJStQVpbVhgpgsPB0RogCQFtrxPGcjNm5i9aHJ0a0ObN7lAMsOJpXhSrtj1QEC54PK7FVezfdpcFYWbnO29TXZp2CBfdCXgLE4BSIODMx7eX8rkCEE6IIr8FBTgJOfHDEHvG19ZtWdbhK2acZj+Z7H+iW9l+4vKQ8Xs+eDun78ckZZTtxRuSCJwEILsIkMCAi3+Bgd1uL/REiaHDQ28PFOYnIBcci+Nbrh1J1dfw2pWP+woJVJdyCwK14XNrl4d699t9+n8/xeBXlFfb2QMB5bMoD/PY6OT0nHe9aui6A5559xnri6efzL4Kx2Jp9LCqCBfcCgoPt9MKHikBwsLWVUIpAcNCzp1MpggUHv/44al+6KhGuM4CGXLnOq7OIagZ0d9/nxY8VCvK7hxsorm40Nja4NZFEeKoBuXBg/z6peWw1WxgjHApJ7ZJJ9VNxIrltt1tdX7d/14TDyu60pmsI2IxnP1swxsbPSfsXTQANDupq+BIXImhw4PPxyQgRCE6hImhwUF7BawRE0OBAK+Dn77+2h+SHn35xnADtxLyOjY1/7E06ASBUxS+JtRt8xHU0R5oct4OJqdlMPVGRVQMQnAIRqAG64J0d90q7Xl6MKk/c3FgvfR9U3ElUIro61LWlrEx+z3D6zGTm+Cio4KVXj2VySwJ04UVO/nbKk/nK9NLYjfbdrW5NbCLN3kZ8XLECdRIgXQLR6DI/WaQxq1O4v3Z13W9vm509r+z4U08ekL7/48+zynYb6Yenqel5e/tesuIDTQ28L8ltXiR9fvWNa+wsH3G/X//GSRx5IB1t9KthqRQzEXRhQYEIGpwCEQiuAyIQXAdEIDhQCXjhlTfyWwhNzfBRbiLXq8j+R/dZq2s3tB0FDz3IV4Infz/t2DaRcH9DxDg1NpG5c+hwCg483QbxLC6KqK2Rl8hL6cunhVw+8fim1L/HH3tEKaKTFLfF6BW73d2RZmn/sfHbxa2Q4DkJAExE9V1hK9KcXSMARNSlX3XpgIjla/yZXgdERK/w+uTEi/1HtVNdh3IH1ILYKn8OEGECAESoLoHN9MirCiojRFaClxb+VvZxcoo/7DQoXnpg8ZRPcOBobGT49hsfIAoAwSB/ghOBgIys9KVBg1MgAsGBSoCqqueKpykjilAJwPS8p70tc34qgMHWBi0uKzi2gFFNd1FAMYJ7mgEUJsJJAGAidAIAFSGu3HQCihk8LwHgmy8GpfWCqsP9hwd2ffvlkNROtTpcXLqaJZoe7+jAR55maj4UdGCIEDvMgtOOQESuAnYyeEEzgDJ4/M2UKjjlu9HPsh76VTOg76B+5VZsCpoB+SKKEAWUMvh/AiZiZPj9O/oPEgaDwWAwGAwGg8FgMPwP+RcL0fDJkSWMDAAAAABJRU5ErkJggg==";
        const string IconPng = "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";
    }
}
