using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Short Rope's model (2026-10-26, user: "let's make Short Rope out of 4 Rope Fiber"): a length of laid rope two sixteenths
    /// thick, lying along x, a few loose fibres frayed out at each end. Built and textured as RopeFiberModel is (boxes in
    /// sixteenths of the item's cube, resting on y = -0.5; the same UV rule, two texels to a sixteenth). Its texture is the
    /// rope fiber's (the rope grass's colours) with the rope's lay cut into it: a dark groove every 4 texels sloping across,
    /// the texel before it lit. Pictures baked from the same boxes and texture (Claude's rope/make.py and render.py).
    /// </summary>
    public static class ShortRopeModel
    {
        // x0, y0, z0, x1, y1, z1 in sixteenths (-8 .. 8, the bottom at -8), then u0, v0: where its strand starts in the
        // texture, in texels
        static readonly int[] Boxes =
        {
            -6, -8, -1, 6, -6, 1, 0, 8,
            -8, -8, -2, -6, -7, -1, 15, 8,
            -7, -8, 1, -6, -7, 2, 15, 6,
            -9, -7, -2, -6, -6, -1, 17, 2,
            -8, -6, 0, -6, -5, 1, 24, 7,
            6, -8, -2, 8, -7, -1, 5, 19,
            6, -8, 1, 8, -7, 2, 13, 9,
            6, -6, -1, 7, -5, 0, 28, 21,
            6, -6, 1, 9, -5, 2, 13, 25
        };
        const int Stride = 8, TexSize = 32;

        static Texture2D fibreTex, iconTex, tallTex;

        /// <summary>The rope texture (32 x 32, point filtered, repeating along the rope).</summary>
        public static Texture2D Texture()
        {
            if (fibreTex != null) return fibreTex;
            fibreTex = Load("Short Rope", TexPng, TextureWrapMode.Repeat);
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
            var mesh = new Mesh { name = "Short Rope Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Its inventory picture: the model three-quarters on, corner to corner (64 x 64). Null if it can't be read.</summary>
        public static Texture2D Icon() => iconTex != null ? iconTex : (iconTex = Load("Short Rope Icon", IconPng, TextureWrapMode.Clamp));

        /// <summary>Its picture over its two slots in the pack (one across, two down - 2026-10-26): the bundle laid level and
        /// turned a quarter so it stands up the slots (64 x 128). Null if it can't be read.</summary>
        public static Texture2D TallIcon() => tallTex != null ? tallTex : (tallTex = Load("Short Rope Tall Icon", TallPng, TextureWrapMode.Clamp));

        static Texture2D Load(string name, string png, TextureWrapMode wrap) => ModelKit.LoadPng(name, png, wrap);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { fibreTex = null; iconTex = null; tallTex = null; }

        const string TexPng = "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";
        // (render.py 64 0)
        const string IconPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAIl0lEQVR4nO2Z248bVx3HP+Oxvb6svV7b68uuN6HZNJVSoAXUtKuQRiUglYKKaAFRlRfoC0j8PzzxBA9IPCAh9Y6oCvSSKqVpmqZpLnt1vLu+jcf2zPg2c3g4s+NdNpeKZjcx8vdt5pz5nfP7nd/ve77nDIwxxhhjjDHGGGOMMcYY/2/4wfceFnfqoxzERA4av/31dwTA8vUtDh3K8Lvfv3VLP30HN639x5lTx8WZU8cFwKVP1rDMLgC/eempW2aC/4Dmtm946uRRAfDQsQIAjXKT6nqDTCJOaDrE51eKt/1+ZAPwyxcXBcDKSoXjDx0GwDAMQpNBri5VAXhwOgTA3FwauHpTOyMbgEuXbzAZC+MLqN67wY5ET8VCXLl8g4Wjs7e1M7IBAIjHwwR8Pip1jfVijYUjebpWl1Qs5PX5w5/euy3RjywJ5rJJlq9vec/HFgp0LUl6Dyzk+OvfLyrvnlu94y430tvgow/nRTQWBuDo4TyhqEzokBrg/KdLvP3u0h39G9kMADj/6YYC8JX5GeyBwND7bK7prCxLEvzVC9++oxAaWQ748TOPiVq9DsDaWplG0+SR4wskMtMMbJPUzO3JbxsjF4DTiw+K5HQCgH7PZnYuCUCjafLxpet88xvHAfj0yuoXsjcyHPDsM48KAF0zcGwbgMHAASA8OQlApVIhPhEmOhlBt1oAnP1w/bY+3tcBeP7pR8X6VtV7joYk4Q1sG8Xd/vOFGQD0rZbXzwbe/MelL+TbfVkCpxcf8MjLp0ieLsylAejbAwA0rU0mk8LuObQbOihQb3YA+OCjtT3On3xc2nzn7PKutvsqAC/8bNFz/MZ6mYo+XFUUWF+X2aC66q+0UWU2n0Zr9UhMxYEOqVR8l81nznzNs5lMRnjgUEb88c9nlR1m7y2e/a48szcNKWLM7sBr87lpXshLoms12wyUgGxD+tXUTQD6vT7Z3DQAr/7tovLz5x4XutaWNjsdz+Z8Ic3lqzc4d76owD0MwA/PfNVbmXJdB2AuL+tZqzbwTUjvp9MJANqa7OMTfkrVOpmMy/51mSW27RCKRAGIhVSm03G6nS4+Rw5Tb8kgtAwDwAvAgZfA6SeOiEIhC8DK6g0AAn6F/kCAKtC2pKONmoVQHbSGwZGjczSaJsmYTO+5fBqt3vZsKirMFWaoVUzvnaYbRCb89FFo6gaKT3LJvMsl587LY/KBBOA5dwsDqNWbWJ0+WzUN/AFEH/p2z+tbbZgE/XJaE4EA2dkUxdUNADZrDQDyObn6sakQDV2uaLOqE0BmTbtjMxkIY8tdknDQT70l+yUSYf7y8nkv8/c1AC/+dFF0DRMQOCgUy3WvrT/o4xeynlW/yqxb5wCpZJiWOQyK8BS7Qz6fpFSqk8nIbEinZd0bLmG+/cE15eSJBWG2LIhOAEO9f/bfawqs7ZrjvnDAk4sLAmC+kGFldRPfjlFm52SdL69vMhWJ0DKHBBUNBvEpMll8ATn5zYrGRFClP7DJZ6WzpVId1S/dymaTvPLGhT1+nDqxICLRCV5/6/Z64K4F4PnvPyJwJ1/RDOYLstZWVsukpqdo7NjSghMhd3CbZtMg75JfS29Tbch+uUxKvmu3sbp9AGKRIAC24qdjWnz4cfFLz/9Ll8BLvzgtABq1BgiFcr0JyAOKI3xsJ+DAdpidnfG+azfb7DyMFjerMJBbYC6fRK+4rB9UyeVlMLbT/J33rt61hbtlAJ4+fUwup5BdXvsvaXnm1IMesX12cR0AG8k6sy7TArQNHasrCahUqpCY3L6tUdioNshnUtJ5oGcL8ju4oG30EZ0uU8k4r76+N83vBvYY/cmPHhOAlJdAcaNBbErur5lsQnYS0lHVVSqb6w0ibnoaPSlowpOBoSOuRJ3Np+mZFhWtRc+l6HwmRaUsx+o7fTqmTPegKgN/8drmvmoVz/iTJ4+JQV8O3mwO91McQWo6CkIlkYkBUN3S6Q8kS0fDE15XlQBWv8tsPgNAuyUdq7lqzbEdFHfEXE6m9Vqpgl/4cRSbbHaapWubAFxZrh6ISNtVAv5AgGDQTyQaJhiQTdt11+p0UCoKfUceRVF8nhq7ulzybKTjUVQVdK0JClS1tnstDcViFUXZfQkVD4dpWzJDXnvz4oErUy8Aq6tbHD6cpVSqEg4FyWalcxtuek7GIli9/vBLRQqMC58XAR/puKzt+ULG/a5JIDj0p1isMz0VR2+1Sc9Mo2nmthk+unDjnknyXQMfLkyJaHSCZDJOuazJl44gnU3ic2yEDQNH4HPLu5BLoxsWCAejZQHQMWSG2DhkXcVWq8kgCuGQdVO/qZv86+zdY/P/FbtK4ND8DIZ7tQxSNgKYhknH6uGfCJFLxTA6FjPJKek8sLWlkc/LNO8YOuFwELM3tBMOy7Q3TYdX3vj4nju9E7sC0GpYdAc9LKNDJjFFjx7ClvNNJxMMhE0sNkksJq+g6qX6LmO61iQclrtBPpdGc0lQBf75/sp95fg29kxq8cQR0dBaHMqnqDcNt5fc7lS/7O7bETfDMkinEphteTrr9+X2ls3KALz7/vJ96fg2bjq5xRNHRDwUxOoPLye67kXFnFvXRkc+b5arpFMJltfl9pWcjHDuwpeXqAeFPRN94jF5d7Z98GhphtdWbshVVlWFTDpJtdokl43x2fUNwGFpqT4yjm/jllI4GAhQL9dRAN3q7WrLphJUqk3veWnpYETLfmBPAOp1g4mgrPlqyyIzkwCrR9Cn0lOGJZHOSHn88pufjKzzcJN/g9tn9yvX5XWVqbcJ+ob/4FVFpVSuAez6OzuquGkJBHwqc+6+3qg1aPWkVPUrsvvsbMrT7KOOPRlw+VrZS+lryyXM3jDtHcXGUaTSu7JcVQ7qwLKfuKMD3/p6QUTcE1/b6txT3X7PcOrxhTv+Zx9jjDHGGGOMMcYYY4wxRgr/AR7paPHQreivAAAAAElFTkSuQmCC";
        // (rendered at yaw 35 so the rope lies level, 128 x 128, the middle band of 128 x 64 kept and turned a quarter)
        const string TallPng = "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";
    }
}
