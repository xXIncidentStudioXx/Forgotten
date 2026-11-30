// Made by Claude's fit/gen.py from fit/spec.py (2026-10-28) - the beasts' models at true size beside the player,
// and where each box's unfolded faces lie on its skin (60 px a block, the player's). Don't edit by hand: change spec.py
// and run gen.py again (it remakes the skins in Resources/Creatures too).
using UnityEngine;

namespace Forgotten.Creatures
{
    public static class BeastModels
    {
        public enum Role : byte { Body, Hip, Knee, Neck, Head, Nose, Ear, Tail, Wing, Lid, Jaw, Ankle, Shin }
        /// <summary>A pivot: its parent (-1: the animal's root), what it is, where it sits in its parent and how it's turned (Euler).</summary>
        public struct Node { public int parent; public Role role; public Vector3 at, rot; public Node(int p, Role r, Vector3 a, Vector3 e) { parent = p; role = r; at = a; rot = e; } }
        /// <summary>A box on a pivot: its name, its centre, size and turn there; whether a blow can hit it; and its unfolded
        /// faces' corner (x, y: pixels from the sheet's top left) and size in pixels (w across x, h up y, d along z).</summary>
        public struct Box
        {
            public int node; public string name; public Vector3 c, size, euler; public bool hit; public int x, y, w, h, d;
            public Box(int n, string nm, Vector3 cc, Vector3 s, Vector3 e, bool ht, int px, int py, int pw, int ph, int pd) { node = n; name = nm; c = cc; size = s; euler = e; hit = ht; x = px; y = py; w = pw; h = ph; d = pd; }
        }
        public sealed class Model { public string name; public float bodyUp, lift; public int sheetW, sheetH; public Node[] nodes; public Box[] boxes; }

        /// <summary>Cow, Sheep, Pig, Chicken, Bear, Quail (Species order).</summary>
        public static readonly Model[] All =
        {
            new Model
            {
                name = "Cow", bodyUp = 1.1587f, lift = 0.3503f, sheetW = 256, sheetH = 512,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 1.1587f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Hip, new Vector3(-0.1886f, -0.2156f, 0.4446f), new Vector3(0f, 0f, 0f)),   // 1: hip0
                    new Node(1, Role.Knee, new Vector3(0f, -0.4985f, 0f), new Vector3(0f, 0f, 0f)),   // 2: knee0
                    new Node(2, Role.Ankle, new Vector3(0f, -0.3638f, 0f), new Vector3(0f, 0f, 0f)),   // 3: ankle0
                    new Node(0, Role.Hip, new Vector3(0.1886f, -0.2156f, 0.4446f), new Vector3(0f, 0f, 0f)),   // 4: hip1
                    new Node(4, Role.Knee, new Vector3(0f, -0.4985f, 0f), new Vector3(0f, 0f, 0f)),   // 5: knee1
                    new Node(5, Role.Ankle, new Vector3(0f, -0.3638f, 0f), new Vector3(0f, 0f, 0f)),   // 6: ankle1
                    new Node(0, Role.Hip, new Vector3(-0.1886f, -0.1617f, -0.4581f), new Vector3(0f, 0f, 0f)),   // 7: hip2
                    new Node(7, Role.Knee, new Vector3(0f, -0.5524f, 0f), new Vector3(0f, 0f, 0f)),   // 8: knee2
                    new Node(8, Role.Ankle, new Vector3(0f, -0.3638f, 0f), new Vector3(0f, 0f, 0f)),   // 9: ankle2
                    new Node(0, Role.Hip, new Vector3(0.1886f, -0.1617f, -0.4581f), new Vector3(0f, 0f, 0f)),   // 10: hip3
                    new Node(10, Role.Knee, new Vector3(0f, -0.5524f, 0f), new Vector3(0f, 0f, 0f)),   // 11: knee3
                    new Node(11, Role.Ankle, new Vector3(0f, -0.3638f, 0f), new Vector3(0f, 0f, 0f)),   // 12: ankle3
                    new Node(0, Role.Neck, new Vector3(0f, -0.2425f, 0.5794f), new Vector3(0f, 0f, 0f)),   // 13: neck
                    new Node(13, Role.Head, new Vector3(0f, 0.5389f, 0.0674f), new Vector3(0f, 0f, 0f)),   // 14: head
                    new Node(14, Role.Nose, new Vector3(0f, 0.0539f, 0.2021f), new Vector3(8f, 0f, 0f)),   // 15: nose
                    new Node(14, Role.Ear, new Vector3(-0.1752f, 0.1078f, 0.0269f), new Vector3(0f, 0f, 0f)),   // 16: ear0
                    new Node(14, Role.Lid, new Vector3(-0.1832f, 0.1219f, 0.1617f), new Vector3(0f, 0f, 0f)),   // 17: lid0
                    new Node(14, Role.Ear, new Vector3(0.1752f, 0.1078f, 0.0269f), new Vector3(0f, 0f, 0f)),   // 18: ear1
                    new Node(14, Role.Lid, new Vector3(0.1832f, 0.1219f, 0.1617f), new Vector3(0f, 0f, 0f)),   // 19: lid1
                    new Node(0, Role.Tail, new Vector3(0f, 0.2695f, -0.6737f), new Vector3(0f, 0f, 0f)),   // 20: tail
                },
                boxes = new[]
                {
                    new Box(0, "Barrel", new Vector3(0f, 0f, -0.0269f), new Vector3(0.6737f, 0.6737f, 1.2395f), new Vector3(0f, 0f, 0f), true, 0, 0, 40, 40, 74),
                    new Box(0, "Chest", new Vector3(0f, -0.0269f, 0.4581f), new Vector3(0.7006f, 0.7006f, 0.3773f), new Vector3(0f, 0f, 0f), false, 0, 115, 42, 42, 23),
                    new Box(0, "Udder", new Vector3(0f, -0.3638f, -0.3234f), new Vector3(0.2425f, 0.1078f, 0.2156f), new Vector3(0f, 0f, 0f), false, 148, 269, 15, 6, 13),
                    new Box(1, "Leg Upper", new Vector3(0f, -0.2358f, 0f), new Vector3(0.2021f, 0.5255f, 0.2021f), new Vector3(0f, 0f, 0f), false, 118, 181, 12, 32, 12),
                    new Box(2, "Leg Lower", new Vector3(0f, -0.1752f, 0f), new Vector3(0.1347f, 0.3773f, 0.1347f), new Vector3(0f, 0f, 0f), false, 158, 232, 8, 23, 8),
                    new Box(3, "Leg Hoof", new Vector3(0f, -0.0404f, 0.0135f), new Vector3(0.1698f, 0.0808f, 0.1839f), new Vector3(0f, 0f, 0f), false, 205, 269, 10, 5, 11),
                    new Box(3, "Leg Hoof Top", new Vector3(0f, 0.0121f, 0.0054f), new Vector3(0.1549f, 0.0862f, 0.1549f), new Vector3(0f, 0f, 0f), false, 170, 301, 9, 5, 9),
                    new Box(4, "Leg Upper", new Vector3(0f, -0.2358f, 0f), new Vector3(0.2021f, 0.5255f, 0.2021f), new Vector3(0f, 0f, 0f), false, 167, 181, 12, 32, 12),
                    new Box(5, "Leg Lower", new Vector3(0f, -0.1752f, 0f), new Vector3(0.1347f, 0.3773f, 0.1347f), new Vector3(0f, 0f, 0f), false, 191, 232, 8, 23, 8),
                    new Box(6, "Leg Hoof", new Vector3(0f, -0.0404f, 0.0135f), new Vector3(0.1698f, 0.0808f, 0.1839f), new Vector3(0f, 0f, 0f), false, 0, 301, 10, 5, 11),
                    new Box(6, "Leg Hoof Top", new Vector3(0f, 0.0121f, 0.0054f), new Vector3(0.1549f, 0.0862f, 0.1549f), new Vector3(0f, 0f, 0f), false, 207, 301, 9, 5, 9),
                    new Box(7, "Leg Upper", new Vector3(0f, -0.2627f, 0f), new Vector3(0.229f, 0.5794f, 0.2425f), new Vector3(0f, 0f, 0f), false, 0, 181, 14, 35, 15),
                    new Box(8, "Leg Lower", new Vector3(0f, -0.1752f, 0f), new Vector3(0.1347f, 0.3773f, 0.1347f), new Vector3(0f, 0f, 0f), false, 0, 269, 8, 23, 8),
                    new Box(9, "Leg Hoof", new Vector3(0f, -0.0404f, 0.0135f), new Vector3(0.1698f, 0.0808f, 0.1839f), new Vector3(0f, 0f, 0f), false, 43, 301, 10, 5, 11),
                    new Box(9, "Leg Hoof Top", new Vector3(0f, 0.0121f, 0.0054f), new Vector3(0.1549f, 0.0862f, 0.1549f), new Vector3(0f, 0f, 0f), false, 0, 318, 9, 5, 9),
                    new Box(10, "Leg Upper", new Vector3(0f, -0.2627f, 0f), new Vector3(0.229f, 0.5794f, 0.2425f), new Vector3(0f, 0f, 0f), false, 59, 181, 14, 35, 15),
                    new Box(11, "Leg Lower", new Vector3(0f, -0.1752f, 0f), new Vector3(0.1347f, 0.3773f, 0.1347f), new Vector3(0f, 0f, 0f), false, 33, 269, 8, 23, 8),
                    new Box(12, "Leg Hoof", new Vector3(0f, -0.0404f, 0.0135f), new Vector3(0.1698f, 0.0808f, 0.1839f), new Vector3(0f, 0f, 0f), false, 86, 301, 10, 5, 11),
                    new Box(12, "Leg Hoof Top", new Vector3(0f, 0.0121f, 0.0054f), new Vector3(0.1549f, 0.0862f, 0.1549f), new Vector3(0f, 0f, 0f), false, 37, 318, 9, 5, 9),
                    new Box(13, "Neck", new Vector3(0f, 0.1886f, 0.0135f), new Vector3(0.4042f, 0.4311f, 0.4311f), new Vector3(0f, 0f, 0f), true, 131, 115, 24, 26, 26),
                    new Box(13, "Upper Neck", new Vector3(0f, 0.4177f, 0.0404f), new Vector3(0.3234f, 0.229f, 0.3368f), new Vector3(0f, 0f, 0f), false, 79, 232, 19, 14, 20),
                    new Box(13, "Dewlap", new Vector3(0f, 0.1078f, 0.1752f), new Vector3(0.1886f, 0.2964f, 0.1347f), new Vector3(0f, 0f, 0f), false, 66, 269, 11, 18, 8),
                    new Box(14, "Skull", new Vector3(0f, 0.0404f, 0.0943f), new Vector3(0.3503f, 0.2964f, 0.2964f), new Vector3(0f, 0f, 0f), true, 0, 232, 21, 18, 18),
                    new Box(14, "Poll", new Vector3(0f, 0.2021f, 0.0539f), new Vector3(0.2695f, 0.0539f, 0.1617f), new Vector3(0f, 0f, 0f), false, 99, 318, 16, 3, 10),
                    new Box(15, "Face", new Vector3(0f, -0.0674f, 0.0674f), new Vector3(0.2156f, 0.2021f, 0.1347f), new Vector3(0f, 0f, 0f), true, 105, 269, 13, 12, 8),
                    new Box(15, "Muzzle", new Vector3(0f, -0.1078f, 0.1617f), new Vector3(0.2695f, 0.1752f, 0.0674f), new Vector3(0f, 0f, 0f), true, 129, 301, 16, 11, 4),
                    new Box(14, "Horn", new Vector3(-0.1347f, 0.229f, 0.0539f), new Vector3(0.0539f, 0.1078f, 0.0539f), new Vector3(0f, 0f, 25f), false, 152, 318, 3, 6, 3),
                    new Box(14, "Horn Tip", new Vector3(-0.1819f, 0.2964f, 0.0539f), new Vector3(0.0404f, 0.0539f, 0.0404f), new Vector3(0f, 0f, 45f), false, 18, 333, 2, 3, 2),
                    new Box(16, "Ear", new Vector3(-0.0674f, 0f, 0f), new Vector3(0.1347f, 0.0539f, 0.0943f), new Vector3(0f, 0f, 0f), false, 165, 318, 8, 3, 6),
                    new Box(14, "Eye", new Vector3(-0.1805f, 0.0943f, 0.1617f), new Vector3(0.0108f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 236, 318, 1, 3, 3),
                    new Box(17, "Eyelid", new Vector3(0f, -0.0276f, 0f), new Vector3(0.0162f, 0.0552f, 0.0552f), new Vector3(0f, 0f, 0f), false, 245, 318, 1, 3, 3),
                    new Box(14, "Horn", new Vector3(0.1347f, 0.229f, 0.0539f), new Vector3(0.0539f, 0.1078f, 0.0539f), new Vector3(0f, 0f, -25f), false, 194, 318, 3, 6, 3),
                    new Box(14, "Horn Tip", new Vector3(0.1819f, 0.2964f, 0.0539f), new Vector3(0.0404f, 0.0539f, 0.0404f), new Vector3(0f, 0f, -45f), false, 27, 333, 2, 3, 2),
                    new Box(18, "Ear", new Vector3(0.0674f, 0f, 0f), new Vector3(0.1347f, 0.0539f, 0.0943f), new Vector3(0f, 0f, 0f), false, 207, 318, 8, 3, 6),
                    new Box(14, "Eye", new Vector3(0.1805f, 0.0943f, 0.1617f), new Vector3(0.0108f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 0, 333, 1, 3, 3),
                    new Box(19, "Eyelid", new Vector3(0f, -0.0276f, 0f), new Vector3(0.0162f, 0.0552f, 0.0552f), new Vector3(0f, 0f, 0f), false, 9, 333, 1, 3, 3),
                    new Box(20, "Tail", new Vector3(0f, -0.2829f, -0.0135f), new Vector3(0.0539f, 0.5928f, 0.0539f), new Vector3(0f, 0f, 0f), false, 216, 181, 3, 36, 3),
                    new Box(20, "Tuft", new Vector3(0f, -0.6063f, -0.0135f), new Vector3(0.0943f, 0.1347f, 0.0943f), new Vector3(0f, 0f, 0f), false, 74, 318, 6, 8, 6),
                },
            },
            new Model
            {
                name = "Sheep", bodyUp = 0.6332f, lift = 0.3099f, sheetW = 256, sheetH = 256,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 0.6332f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Hip, new Vector3(-0.1482f, -0.1752f, 0.2695f), new Vector3(0f, 0f, 0f)),   // 1: hip0
                    new Node(1, Role.Knee, new Vector3(0f, -0.2156f, 0f), new Vector3(0f, 0f, 0f)),   // 2: knee0
                    new Node(2, Role.Ankle, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 3: ankle0
                    new Node(0, Role.Hip, new Vector3(0.1482f, -0.1752f, 0.2695f), new Vector3(0f, 0f, 0f)),   // 4: hip1
                    new Node(4, Role.Knee, new Vector3(0f, -0.2156f, 0f), new Vector3(0f, 0f, 0f)),   // 5: knee1
                    new Node(5, Role.Ankle, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 6: ankle1
                    new Node(0, Role.Hip, new Vector3(-0.1482f, -0.1752f, -0.2695f), new Vector3(0f, 0f, 0f)),   // 7: hip2
                    new Node(7, Role.Knee, new Vector3(0f, -0.2156f, 0f), new Vector3(0f, 0f, 0f)),   // 8: knee2
                    new Node(8, Role.Ankle, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 9: ankle2
                    new Node(0, Role.Hip, new Vector3(0.1482f, -0.1752f, -0.2695f), new Vector3(0f, 0f, 0f)),   // 10: hip3
                    new Node(10, Role.Knee, new Vector3(0f, -0.2156f, 0f), new Vector3(0f, 0f, 0f)),   // 11: knee3
                    new Node(11, Role.Ankle, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 12: ankle3
                    new Node(0, Role.Neck, new Vector3(0f, -0.0674f, 0.3638f), new Vector3(0f, 0f, 0f)),   // 13: neck
                    new Node(13, Role.Head, new Vector3(0f, 0.3638f, 0.0674f), new Vector3(0f, 0f, 0f)),   // 14: head
                    new Node(14, Role.Nose, new Vector3(0f, 0f, 0.1482f), new Vector3(20f, 0f, 0f)),   // 15: nose
                    new Node(14, Role.Ear, new Vector3(-0.101f, 0.0404f, 0.0404f), new Vector3(0f, 0f, 0f)),   // 16: ear0
                    new Node(14, Role.Lid, new Vector3(-0.1091f, 0.0653f, 0.1213f), new Vector3(0f, 0f, 0f)),   // 17: lid0
                    new Node(14, Role.Ear, new Vector3(0.101f, 0.0404f, 0.0404f), new Vector3(0f, 0f, 0f)),   // 18: ear1
                    new Node(14, Role.Lid, new Vector3(0.1091f, 0.0653f, 0.1213f), new Vector3(0f, 0f, 0f)),   // 19: lid1
                    new Node(0, Role.Tail, new Vector3(0f, 0.1078f, -0.4446f), new Vector3(0f, 0f, 0f)),   // 20: tail
                },
                boxes = new[]
                {
                    new Box(0, "Fleece", new Vector3(0f, 0f, 0f), new Vector3(0.6198f, 0.512f, 0.8623f), new Vector3(0f, 0f, 0f), true, 0, 0, 37, 31, 52),
                    new Box(0, "Shorn Body", new Vector3(0f, -0.0135f, 0f), new Vector3(0.4446f, 0.3638f, 0.7006f), new Vector3(0f, 0f, 0f), false, 0, 84, 27, 22, 42),
                    new Box(1, "Leg Upper", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0943f, 0.2425f, 0.0943f), new Vector3(0f, 0f, 0f), false, 49, 149, 6, 15, 6),
                    new Box(2, "Leg Lower", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0741f, 0.2156f, 0.0741f), new Vector3(0f, 0f, 0f), false, 74, 174, 4, 13, 4),
                    new Box(3, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.092f, 0.0404f, 0.1061f), new Vector3(0f, 0f, 0f), false, 0, 194, 6, 2, 6),
                    new Box(3, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.0839f, 0.0499f, 0.0852f), new Vector3(0f, 0f, 0f), false, 25, 194, 5, 3, 5),
                    new Box(1, "Leg Wool", new Vector3(0f, -0.0404f, 0f), new Vector3(0.1482f, 0.1617f, 0.1482f), new Vector3(0f, 0f, 0f), false, 149, 149, 9, 10, 9),
                    new Box(4, "Leg Upper", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0943f, 0.2425f, 0.0943f), new Vector3(0f, 0f, 0f), false, 74, 149, 6, 15, 6),
                    new Box(5, "Leg Lower", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0741f, 0.2156f, 0.0741f), new Vector3(0f, 0f, 0f), false, 91, 174, 4, 13, 4),
                    new Box(6, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.092f, 0.0404f, 0.1061f), new Vector3(0f, 0f, 0f), false, 46, 194, 6, 2, 6),
                    new Box(6, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.0839f, 0.0499f, 0.0852f), new Vector3(0f, 0f, 0f), false, 71, 194, 5, 3, 5),
                    new Box(4, "Leg Wool", new Vector3(0f, -0.0404f, 0f), new Vector3(0.1482f, 0.1617f, 0.1482f), new Vector3(0f, 0f, 0f), false, 186, 149, 9, 10, 9),
                    new Box(7, "Leg Upper", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0943f, 0.2425f, 0.0943f), new Vector3(0f, 0f, 0f), false, 99, 149, 6, 15, 6),
                    new Box(8, "Leg Lower", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0741f, 0.2156f, 0.0741f), new Vector3(0f, 0f, 0f), false, 108, 174, 4, 13, 4),
                    new Box(9, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.092f, 0.0404f, 0.1061f), new Vector3(0f, 0f, 0f), false, 92, 194, 6, 2, 6),
                    new Box(9, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.0839f, 0.0499f, 0.0852f), new Vector3(0f, 0f, 0f), false, 117, 194, 5, 3, 5),
                    new Box(7, "Leg Wool", new Vector3(0f, -0.0404f, 0f), new Vector3(0.1482f, 0.1617f, 0.1482f), new Vector3(0f, 0f, 0f), false, 0, 174, 9, 10, 9),
                    new Box(10, "Leg Upper", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0943f, 0.2425f, 0.0943f), new Vector3(0f, 0f, 0f), false, 124, 149, 6, 15, 6),
                    new Box(11, "Leg Lower", new Vector3(0f, -0.0943f, 0f), new Vector3(0.0741f, 0.2156f, 0.0741f), new Vector3(0f, 0f, 0f), false, 125, 174, 4, 13, 4),
                    new Box(12, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.092f, 0.0404f, 0.1061f), new Vector3(0f, 0f, 0f), false, 138, 194, 6, 2, 6),
                    new Box(12, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.0839f, 0.0499f, 0.0852f), new Vector3(0f, 0f, 0f), false, 163, 194, 5, 3, 5),
                    new Box(10, "Leg Wool", new Vector3(0f, -0.0404f, 0f), new Vector3(0.1482f, 0.1617f, 0.1482f), new Vector3(0f, 0f, 0f), false, 37, 174, 9, 10, 9),
                    new Box(13, "Neck", new Vector3(0f, 0.1617f, 0.0269f), new Vector3(0.2695f, 0.3773f, 0.2695f), new Vector3(0f, 0f, 0f), true, 139, 84, 16, 23, 16),
                    new Box(13, "Shorn Neck", new Vector3(0f, 0.1617f, 0.0269f), new Vector3(0.1752f, 0.3368f, 0.1752f), new Vector3(0f, 0f, 0f), false, 204, 84, 11, 20, 11),
                    new Box(14, "Head", new Vector3(0f, 0.0135f, 0.0674f), new Vector3(0.2021f, 0.2021f, 0.2021f), new Vector3(0f, 0f, 0f), true, 0, 149, 12, 12, 12),
                    new Box(15, "Snout", new Vector3(0f, -0.0404f, 0.0674f), new Vector3(0.1482f, 0.1482f, 0.1347f), new Vector3(0f, 0f, 0f), true, 142, 174, 9, 9, 8),
                    new Box(14, "Wool Cap", new Vector3(0f, 0.1078f, 0.0404f), new Vector3(0.229f, 0.0808f, 0.1752f), new Vector3(0f, 0f, 0f), false, 177, 174, 14, 5, 11),
                    new Box(16, "Ear", new Vector3(-0.0472f, 0f, 0f), new Vector3(0.0943f, 0.0337f, 0.0606f), new Vector3(0f, 0f, 0f), false, 184, 194, 6, 2, 4),
                    new Box(14, "Eye", new Vector3(-0.1064f, 0.0404f, 0.1213f), new Vector3(0.0108f, 0.0445f, 0.0445f), new Vector3(0f, 0f, 0f), false, 205, 194, 1, 3, 3),
                    new Box(17, "Eyelid", new Vector3(0f, -0.0249f, 0f), new Vector3(0.0162f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 214, 194, 1, 3, 3),
                    new Box(18, "Ear", new Vector3(0.0472f, 0f, 0f), new Vector3(0.0943f, 0.0337f, 0.0606f), new Vector3(0f, 0f, 0f), false, 223, 194, 6, 2, 4),
                    new Box(14, "Eye", new Vector3(0.1064f, 0.0404f, 0.1213f), new Vector3(0.0108f, 0.0445f, 0.0445f), new Vector3(0f, 0f, 0f), false, 244, 194, 1, 3, 3),
                    new Box(19, "Eyelid", new Vector3(0f, -0.0249f, 0f), new Vector3(0.0162f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 0, 203, 1, 3, 3),
                    new Box(20, "Tail", new Vector3(0f, -0.0674f, -0.0269f), new Vector3(0.1078f, 0.1347f, 0.0808f), new Vector3(0f, 0f, 0f), false, 228, 174, 6, 8, 5),
                },
            },
            new Model
            {
                name = "Pig", bodyUp = 0.5659f, lift = 0.2964f, sheetW = 256, sheetH = 256,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 0.5659f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Hip, new Vector3(-0.1617f, -0.1886f, 0.3368f), new Vector3(0f, 0f, 0f)),   // 1: hip0
                    new Node(1, Role.Knee, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 2: knee0
                    new Node(2, Role.Ankle, new Vector3(0f, -0.1347f, 0f), new Vector3(0f, 0f, 0f)),   // 3: ankle0
                    new Node(0, Role.Hip, new Vector3(0.1617f, -0.1886f, 0.3368f), new Vector3(0f, 0f, 0f)),   // 4: hip1
                    new Node(4, Role.Knee, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 5: knee1
                    new Node(5, Role.Ankle, new Vector3(0f, -0.1347f, 0f), new Vector3(0f, 0f, 0f)),   // 6: ankle1
                    new Node(0, Role.Hip, new Vector3(-0.1617f, -0.1886f, -0.3368f), new Vector3(0f, 0f, 0f)),   // 7: hip2
                    new Node(7, Role.Knee, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 8: knee2
                    new Node(8, Role.Ankle, new Vector3(0f, -0.1347f, 0f), new Vector3(0f, 0f, 0f)),   // 9: ankle2
                    new Node(0, Role.Hip, new Vector3(0.1617f, -0.1886f, -0.3368f), new Vector3(0f, 0f, 0f)),   // 10: hip3
                    new Node(10, Role.Knee, new Vector3(0f, -0.2021f, 0f), new Vector3(0f, 0f, 0f)),   // 11: knee3
                    new Node(11, Role.Ankle, new Vector3(0f, -0.1347f, 0f), new Vector3(0f, 0f, 0f)),   // 12: ankle3
                    new Node(0, Role.Neck, new Vector3(0f, 0.1078f, 0.1752f), new Vector3(0f, 0f, 0f)),   // 13: neck
                    new Node(13, Role.Head, new Vector3(0f, -0.0337f, 0.4446f), new Vector3(0f, 0f, 0f)),   // 14: head
                    new Node(14, Role.Ear, new Vector3(-0.1684f, 0.1415f, 0.0472f), new Vector3(0f, 0f, 0f)),   // 15: ear0
                    new Node(14, Role.Lid, new Vector3(-0.1765f, 0.1058f, 0.1752f), new Vector3(0f, 0f, 0f)),   // 16: lid0
                    new Node(14, Role.Ear, new Vector3(0.1684f, 0.1415f, 0.0472f), new Vector3(0f, 0f, 0f)),   // 17: ear1
                    new Node(14, Role.Lid, new Vector3(0.1765f, 0.1058f, 0.1752f), new Vector3(0f, 0f, 0f)),   // 18: lid1
                    new Node(0, Role.Tail, new Vector3(0f, 0.1347f, -0.6063f), new Vector3(0f, 0f, 0f)),   // 19: tail
                },
                boxes = new[]
                {
                    new Box(0, "Body", new Vector3(0f, 0f, 0f), new Vector3(0.5928f, 0.5659f, 1.024f), new Vector3(0f, 0f, 0f), true, 0, 0, 36, 34, 61),
                    new Box(0, "Shoulders", new Vector3(0f, 0.0337f, 0.5524f), new Vector3(0.4581f, 0.3638f, 0.1078f), new Vector3(0f, 0f, 0f), false, 148, 96, 27, 22, 6),
                    new Box(0, "Rump", new Vector3(0f, 0f, -0.5524f), new Vector3(0.485f, 0.4311f, 0.1078f), new Vector3(0f, 0f, 0f), false, 77, 96, 29, 26, 6),
                    new Box(1, "Leg Upper", new Vector3(0f, -0.0876f, 0f), new Vector3(0.1482f, 0.229f, 0.1482f), new Vector3(0f, 0f, 0f), false, 215, 96, 9, 14, 9),
                    new Box(2, "Leg Lower", new Vector3(0f, -0.0606f, 0f), new Vector3(0.1213f, 0.1482f, 0.1213f), new Vector3(0f, 0f, 0f), false, 0, 154, 7, 9, 7),
                    new Box(3, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.1344f, 0.0404f, 0.1415f), new Vector3(0f, 0f, 0f), false, 70, 171, 8, 2, 8),
                    new Box(3, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.1425f, 0.0499f, 0.1334f), new Vector3(0f, 0f, 0f), false, 183, 154, 9, 3, 8),
                    new Box(4, "Leg Upper", new Vector3(0f, -0.0876f, 0f), new Vector3(0.1482f, 0.229f, 0.1482f), new Vector3(0f, 0f, 0f), false, 0, 130, 9, 14, 9),
                    new Box(5, "Leg Lower", new Vector3(0f, -0.0606f, 0f), new Vector3(0.1213f, 0.1482f, 0.1213f), new Vector3(0f, 0f, 0f), false, 29, 154, 7, 9, 7),
                    new Box(6, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.1344f, 0.0404f, 0.1415f), new Vector3(0f, 0f, 0f), false, 103, 171, 8, 2, 8),
                    new Box(6, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.1425f, 0.0499f, 0.1334f), new Vector3(0f, 0f, 0f), false, 218, 154, 9, 3, 8),
                    new Box(7, "Leg Upper", new Vector3(0f, -0.0876f, 0f), new Vector3(0.1482f, 0.229f, 0.1482f), new Vector3(0f, 0f, 0f), false, 37, 130, 9, 14, 9),
                    new Box(8, "Leg Lower", new Vector3(0f, -0.0606f, 0f), new Vector3(0.1213f, 0.1482f, 0.1213f), new Vector3(0f, 0f, 0f), false, 58, 154, 7, 9, 7),
                    new Box(9, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.1344f, 0.0404f, 0.1415f), new Vector3(0f, 0f, 0f), false, 136, 171, 8, 2, 8),
                    new Box(9, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.1425f, 0.0499f, 0.1334f), new Vector3(0f, 0f, 0f), false, 0, 171, 9, 3, 8),
                    new Box(10, "Leg Upper", new Vector3(0f, -0.0876f, 0f), new Vector3(0.1482f, 0.229f, 0.1482f), new Vector3(0f, 0f, 0f), false, 74, 130, 9, 14, 9),
                    new Box(11, "Leg Lower", new Vector3(0f, -0.0606f, 0f), new Vector3(0.1213f, 0.1482f, 0.1213f), new Vector3(0f, 0f, 0f), false, 87, 154, 7, 9, 7),
                    new Box(12, "Leg Hoof", new Vector3(0f, -0.0202f, 0.0108f), new Vector3(0.1344f, 0.0404f, 0.1415f), new Vector3(0f, 0f, 0f), false, 169, 171, 8, 2, 8),
                    new Box(12, "Leg Hoof Top", new Vector3(0f, 0.0061f, 0.0043f), new Vector3(0.1425f, 0.0499f, 0.1334f), new Vector3(0f, 0f, 0f), false, 35, 171, 9, 3, 8),
                    new Box(14, "Brow", new Vector3(0f, 0.0404f, 0.0707f), new Vector3(0.3368f, 0.256f, 0.3031f), new Vector3(0f, 0f, 0f), true, 0, 96, 20, 15, 18),
                    new Box(14, "Face", new Vector3(0f, -0.0269f, 0.2425f), new Vector3(0.2829f, 0.2156f, 0.1078f), new Vector3(0f, 0f, 0f), true, 184, 130, 17, 13, 6),
                    new Box(14, "Jowls", new Vector3(0f, -0.1213f, 0.0707f), new Vector3(0.2964f, 0.0808f, 0.3031f), new Vector3(0f, 0f, 0f), false, 111, 130, 18, 5, 18),
                    new Box(14, "Snout", new Vector3(0f, -0.0472f, 0.3301f), new Vector3(0.1617f, 0.128f, 0.0674f), new Vector3(0f, 0f, 0f), true, 154, 154, 10, 8, 4),
                    new Box(15, "Ear", new Vector3(-0.0162f, -0.0647f, 0.0269f), new Vector3(0.0269f, 0.1482f, 0.1213f), new Vector3(-20f, 0f, -30f), false, 116, 154, 2, 9, 7),
                    new Box(14, "Eye", new Vector3(-0.1738f, 0.0808f, 0.1752f), new Vector3(0.0108f, 0.0445f, 0.0445f), new Vector3(0f, 0f, 0f), false, 202, 171, 1, 3, 3),
                    new Box(16, "Eyelid", new Vector3(0f, -0.0249f, 0f), new Vector3(0.0162f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 211, 171, 1, 3, 3),
                    new Box(17, "Ear", new Vector3(0.0162f, -0.0647f, 0.0269f), new Vector3(0.0269f, 0.1482f, 0.1213f), new Vector3(-20f, 0f, 30f), false, 135, 154, 2, 9, 7),
                    new Box(14, "Eye", new Vector3(0.1738f, 0.0808f, 0.1752f), new Vector3(0.0108f, 0.0445f, 0.0445f), new Vector3(0f, 0f, 0f), false, 220, 171, 1, 3, 3),
                    new Box(18, "Eyelid", new Vector3(0f, -0.0249f, 0f), new Vector3(0.0162f, 0.0499f, 0.0499f), new Vector3(0f, 0f, 0f), false, 229, 171, 1, 3, 3),
                    new Box(19, "Tail", new Vector3(0f, 0f, -0.0337f), new Vector3(0.0404f, 0.0404f, 0.0674f), new Vector3(0f, 0f, 0f), false, 238, 171, 2, 2, 4),
                    new Box(19, "Curl", new Vector3(0f, 0.0404f, -0.0674f), new Vector3(0.0404f, 0.0674f, 0.0404f), new Vector3(0f, 0f, 0f), false, 0, 183, 2, 4, 2),
                },
            },
            new Model
            {
                name = "Chicken", bodyUp = 0.2695f, lift = 0.1253f, sheetW = 64, sheetH = 128,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 0.2695f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Wing, new Vector3(-0.101f, 0.0606f, 0.0135f), new Vector3(0f, 0f, 0f)),   // 1: wing0
                    new Node(0, Role.Wing, new Vector3(0.101f, 0.0606f, 0.0135f), new Vector3(0f, 0f, 0f)),   // 2: wing1
                    new Node(0, Role.Hip, new Vector3(-0.0472f, -0.0808f, 0f), new Vector3(0f, 0f, 0f)),   // 3: hip0
                    new Node(3, Role.Knee, new Vector3(0f, -0.1051f, 0f), new Vector3(0f, 0f, 0f)),   // 4: knee0
                    new Node(4, Role.Ankle, new Vector3(0f, -0.0674f, 0f), new Vector3(0f, 0f, 0f)),   // 5: ankle0
                    new Node(0, Role.Hip, new Vector3(0.0472f, -0.0808f, 0f), new Vector3(0f, 0f, 0f)),   // 6: hip1
                    new Node(6, Role.Knee, new Vector3(0f, -0.1051f, 0f), new Vector3(0f, 0f, 0f)),   // 7: knee1
                    new Node(7, Role.Ankle, new Vector3(0f, -0.0674f, 0f), new Vector3(0f, 0f, 0f)),   // 8: ankle1
                    new Node(0, Role.Neck, new Vector3(0f, 0.0674f, 0.101f), new Vector3(0f, 0f, 0f)),   // 9: neck
                    new Node(9, Role.Head, new Vector3(0f, 0.1145f, 0.0067f), new Vector3(0f, 0f, 0f)),   // 10: head
                    new Node(10, Role.Lid, new Vector3(-0.0485f, 0.0579f, 0.0337f), new Vector3(0f, 0f, 0f)),   // 11: lid0
                    new Node(10, Role.Lid, new Vector3(0.0485f, 0.0579f, 0.0337f), new Vector3(0f, 0f, 0f)),   // 12: lid1
                },
                boxes = new[]
                {
                    new Box(0, "Body", new Vector3(0f, 0f, -0.0135f), new Vector3(0.2021f, 0.1886f, 0.2695f), new Vector3(0f, 0f, 0f), true, 0, 0, 12, 11, 16),
                    new Box(0, "Breast", new Vector3(0f, -0.0337f, 0.101f), new Vector3(0.1752f, 0.1617f, 0.1213f), new Vector3(0f, 0f, 0f), false, 0, 28, 11, 10, 7),
                    new Box(0, "Saddle", new Vector3(0f, 0.0808f, -0.0943f), new Vector3(0.1617f, 0.0674f, 0.1482f), new Vector3(0f, 0f, 0f), false, 0, 64, 10, 4, 9),
                    new Box(0, "Tail Fan", new Vector3(0f, 0.1482f, -0.1617f), new Vector3(0.0808f, 0.1886f, 0.0674f), new Vector3(-25f, 0f, 0f), false, 25, 46, 5, 11, 4),
                    new Box(0, "Tail Tip", new Vector3(0f, 0.2425f, -0.2021f), new Vector3(0.0539f, 0.0808f, 0.0472f), new Vector3(-40f, 0f, 0f), false, 10, 90, 3, 5, 3),
                    new Box(1, "Wing", new Vector3(-0.0121f, -0.0404f, -0.0202f), new Vector3(0.0243f, 0.1078f, 0.1886f), new Vector3(0f, 0f, 0f), false, 37, 28, 1, 6, 11),
                    new Box(1, "Wing Tip", new Vector3(-0.0121f, -0.0472f, -0.1347f), new Vector3(0.0189f, 0.0674f, 0.0674f), new Vector3(0f, 0f, 0f), false, 23, 90, 1, 4, 4),
                    new Box(2, "Wing", new Vector3(0.0121f, -0.0404f, -0.0202f), new Vector3(0.0243f, 0.1078f, 0.1886f), new Vector3(0f, 0f, 0f), false, 0, 46, 1, 6, 11),
                    new Box(2, "Wing Tip", new Vector3(0.0121f, -0.0472f, -0.1347f), new Vector3(0.0189f, 0.0674f, 0.0674f), new Vector3(0f, 0f, 0f), false, 34, 90, 1, 4, 4),
                    new Box(3, "Leg Upper", new Vector3(0f, -0.0391f, 0f), new Vector3(0.0216f, 0.132f, 0.0216f), new Vector3(0f, 0f, 0f), false, 0, 90, 1, 8, 1),
                    new Box(4, "Leg Lower", new Vector3(0f, -0.0269f, 0f), new Vector3(0.0202f, 0.0808f, 0.0202f), new Vector3(0f, 0f, 0f), false, 45, 90, 1, 5, 1),
                    new Box(5, "Leg Hoof", new Vector3(0f, -0.0081f, 0.0269f), new Vector3(0.0198f, 0.0162f, 0.0707f), new Vector3(0f, 0f, 0f), false, 0, 100, 1, 1, 4),
                    new Box(5, "Leg Hoof Top", new Vector3(0f, 0.0024f, 0.0108f), new Vector3(0.0279f, 0.028f, 0.0232f), new Vector3(0f, 0f, 0f), false, 55, 106, 2, 2, 1),
                    new Box(3, "Thigh", new Vector3(0f, -0.0216f, 0.0054f), new Vector3(0.0674f, 0.0835f, 0.0808f), new Vector3(0f, 0f, 0f), false, 23, 78, 4, 5, 5),
                    new Box(4, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.0283f, 0.0269f, 0.0283f), new Vector3(0f, 0f, 0f), false, 33, 100, 2, 2, 2),
                    new Box(5, "Toe", new Vector3(-0.0162f, -0.0081f, 0.0216f), new Vector3(0.0135f, 0.0162f, 0.0539f), new Vector3(0f, -25f, 0f), false, 42, 100, 1, 1, 3),
                    new Box(5, "Toe", new Vector3(0.0162f, -0.0081f, 0.0216f), new Vector3(0.0135f, 0.0162f, 0.0539f), new Vector3(0f, 25f, 0f), false, 51, 100, 1, 1, 3),
                    new Box(5, "Back Toe", new Vector3(0f, -0.0081f, -0.0162f), new Vector3(0.0135f, 0.0135f, 0.0296f), new Vector3(0f, 0f, 0f), false, 0, 111, 1, 1, 2),
                    new Box(6, "Leg Upper", new Vector3(0f, -0.0391f, 0f), new Vector3(0.0216f, 0.132f, 0.0216f), new Vector3(0f, 0f, 0f), false, 5, 90, 1, 8, 1),
                    new Box(7, "Leg Lower", new Vector3(0f, -0.0269f, 0f), new Vector3(0.0202f, 0.0808f, 0.0202f), new Vector3(0f, 0f, 0f), false, 50, 90, 1, 5, 1),
                    new Box(8, "Leg Hoof", new Vector3(0f, -0.0081f, 0.0269f), new Vector3(0.0198f, 0.0162f, 0.0707f), new Vector3(0f, 0f, 0f), false, 11, 100, 1, 1, 4),
                    new Box(8, "Leg Hoof Top", new Vector3(0f, 0.0024f, 0.0108f), new Vector3(0.0279f, 0.028f, 0.0232f), new Vector3(0f, 0f, 0f), false, 7, 111, 2, 2, 1),
                    new Box(6, "Thigh", new Vector3(0f, -0.0216f, 0.0054f), new Vector3(0.0674f, 0.0835f, 0.0808f), new Vector3(0f, 0f, 0f), false, 42, 78, 4, 5, 5),
                    new Box(7, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.0283f, 0.0269f, 0.0283f), new Vector3(0f, 0f, 0f), false, 0, 106, 2, 2, 2),
                    new Box(8, "Toe", new Vector3(-0.0162f, -0.0081f, 0.0216f), new Vector3(0.0135f, 0.0162f, 0.0539f), new Vector3(0f, -25f, 0f), false, 9, 106, 1, 1, 3),
                    new Box(8, "Toe", new Vector3(0.0162f, -0.0081f, 0.0216f), new Vector3(0.0135f, 0.0162f, 0.0539f), new Vector3(0f, 25f, 0f), false, 18, 106, 1, 1, 3),
                    new Box(8, "Back Toe", new Vector3(0f, -0.0081f, -0.0162f), new Vector3(0.0135f, 0.0135f, 0.0296f), new Vector3(0f, 0f, 0f), false, 14, 111, 1, 1, 2),
                    new Box(9, "Neck", new Vector3(0f, 0.0539f, 0f), new Vector3(0.0876f, 0.1213f, 0.0876f), new Vector3(0f, 0f, 0f), false, 39, 64, 5, 7, 5),
                    new Box(10, "Head", new Vector3(0f, 0.0269f, 0.0135f), new Vector3(0.0808f, 0.0808f, 0.0943f), new Vector3(0f, 0f, 0f), true, 0, 78, 5, 5, 6),
                    new Box(10, "Beak", new Vector3(0f, 0.0202f, 0.0741f), new Vector3(0.035f, 0.0216f, 0.0404f), new Vector3(0f, 0f, 0f), false, 21, 111, 2, 1, 2),
                    new Box(10, "Beak Tip", new Vector3(0f, 0.0148f, 0.101f), new Vector3(0.0216f, 0.0135f, 0.0189f), new Vector3(0f, 0f, 0f), false, 55, 111, 1, 1, 1),
                    new Box(10, "Comb", new Vector3(0f, 0.0755f, 0.0162f), new Vector3(0.0162f, 0.0162f, 0.0741f), new Vector3(0f, 0f, 0f), false, 22, 100, 1, 1, 4),
                    new Box(10, "Comb Lobe", new Vector3(0f, 0.0943f, -0.0067f), new Vector3(0.0162f, 0.0296f, 0.0189f), new Vector3(0f, 0f, 0f), false, 30, 111, 1, 2, 1),
                    new Box(10, "Comb Lobe", new Vector3(0f, 0.101f, 0.0162f), new Vector3(0.0162f, 0.0296f, 0.0189f), new Vector3(0f, 0f, 0f), false, 35, 111, 1, 2, 1),
                    new Box(10, "Comb Lobe", new Vector3(0f, 0.093f, 0.0391f), new Vector3(0.0162f, 0.0296f, 0.0189f), new Vector3(0f, 0f, 0f), false, 40, 111, 1, 2, 1),
                    new Box(10, "Wattle", new Vector3(-0.0094f, -0.0162f, 0.0566f), new Vector3(0.0135f, 0.035f, 0.0162f), new Vector3(0f, 0f, 0f), false, 45, 111, 1, 2, 1),
                    new Box(10, "Eye", new Vector3(-0.0458f, 0.0404f, 0.0337f), new Vector3(0.0108f, 0.0296f, 0.0296f), new Vector3(0f, 0f, 0f), false, 27, 106, 1, 2, 2),
                    new Box(11, "Eyelid", new Vector3(0f, -0.0175f, 0f), new Vector3(0.0162f, 0.035f, 0.035f), new Vector3(0f, 0f, 0f), false, 34, 106, 1, 2, 2),
                    new Box(10, "Wattle", new Vector3(0.0094f, -0.0162f, 0.0566f), new Vector3(0.0135f, 0.035f, 0.0162f), new Vector3(0f, 0f, 0f), false, 50, 111, 1, 2, 1),
                    new Box(10, "Eye", new Vector3(0.0458f, 0.0404f, 0.0337f), new Vector3(0.0108f, 0.0296f, 0.0296f), new Vector3(0f, 0f, 0f), false, 41, 106, 1, 2, 2),
                    new Box(12, "Eyelid", new Vector3(0f, -0.0175f, 0f), new Vector3(0.0162f, 0.035f, 0.035f), new Vector3(0f, 0f, 0f), false, 48, 106, 1, 2, 2),
                },
            },
            new Model
            {
                name = "Bear", bodyUp = 1.6707f, lift = 0.7814f, sheetW = 512, sheetH = 2048,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 1.6707f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Hip, new Vector3(-0.4311f, -0.4311f, 0.8353f), new Vector3(0f, 0f, 0f)),   // 1: hip0
                    new Node(1, Role.Knee, new Vector3(0f, -0.485f, 0f), new Vector3(0f, 0f, 0f)),   // 2: knee0
                    new Node(2, Role.Ankle, new Vector3(0f, -0.5928f, 0f), new Vector3(0f, 0f, 0f)),   // 3: ankle0
                    new Node(0, Role.Hip, new Vector3(0.4311f, -0.4311f, 0.8353f), new Vector3(0f, 0f, 0f)),   // 4: hip1
                    new Node(4, Role.Knee, new Vector3(0f, -0.485f, 0f), new Vector3(0f, 0f, 0f)),   // 5: knee1
                    new Node(5, Role.Ankle, new Vector3(0f, -0.5928f, 0f), new Vector3(0f, 0f, 0f)),   // 6: ankle1
                    new Node(0, Role.Hip, new Vector3(-0.4311f, -0.4311f, -1.0779f), new Vector3(0f, 0f, 0f)),   // 7: hip2
                    new Node(7, Role.Knee, new Vector3(0f, -0.485f, 0f), new Vector3(0f, 0f, 0f)),   // 8: knee2
                    new Node(8, Role.Ankle, new Vector3(0f, -0.5928f, 0f), new Vector3(0f, 0f, 0f)),   // 9: ankle2
                    new Node(0, Role.Hip, new Vector3(0.4311f, -0.4311f, -1.0779f), new Vector3(0f, 0f, 0f)),   // 10: hip3
                    new Node(10, Role.Knee, new Vector3(0f, -0.485f, 0f), new Vector3(0f, 0f, 0f)),   // 11: knee3
                    new Node(11, Role.Ankle, new Vector3(0f, -0.5928f, 0f), new Vector3(0f, 0f, 0f)),   // 12: ankle3
                    new Node(0, Role.Neck, new Vector3(0f, 0.1617f, 1.1318f), new Vector3(0f, 0f, 0f)),   // 13: neck
                    new Node(13, Role.Head, new Vector3(0f, 0.6467f, 0f), new Vector3(0f, 0f, 0f)),   // 14: head
                    new Node(14, Role.Nose, new Vector3(0f, -0.0539f, 0.512f), new Vector3(6f, 0f, 0f)),   // 15: nose
                    new Node(14, Role.Jaw, new Vector3(0f, -0.229f, 0.512f), new Vector3(6f, 0f, 0f)),   // 16: jaw
                    new Node(14, Role.Ear, new Vector3(-0.3234f, 0.4042f, 0f), new Vector3(0f, 0f, 0f)),   // 17: ear0
                    new Node(14, Role.Lid, new Vector3(-0.4473f, 0.2075f, 0.4042f), new Vector3(0f, 0f, 0f)),   // 18: lid0
                    new Node(14, Role.Ear, new Vector3(0.3234f, 0.4042f, 0f), new Vector3(0f, 0f, 0f)),   // 19: ear1
                    new Node(14, Role.Lid, new Vector3(0.4473f, 0.2075f, 0.4042f), new Vector3(0f, 0f, 0f)),   // 20: lid1
                    new Node(0, Role.Tail, new Vector3(0f, 0.3234f, -1.536f), new Vector3(0f, 0f, 0f)),   // 21: tail
                },
                boxes = new[]
                {
                    new Box(0, "Barrel", new Vector3(0f, 0f, -0.1617f), new Vector3(1.4551f, 1.3473f, 2.4252f), new Vector3(0f, 0f, 0f), true, 0, 0, 87, 81, 146),
                    new Box(0, "Hump", new Vector3(0f, 0.1886f, 0.7276f), new Vector3(1.5629f, 1.4551f, 0.9701f), new Vector3(0f, 0f, 0f), true, 0, 228, 94, 87, 58),
                    new Box(0, "Rump", new Vector3(0f, -0.0269f, -1.1318f), new Vector3(1.4012f, 1.2934f, 0.8084f), new Vector3(0f, 0f, 0f), false, 0, 374, 84, 78, 49),
                    new Box(0, "Belly", new Vector3(0f, -0.7006f, -0.0539f), new Vector3(1.1856f, 0.1617f, 1.7785f), new Vector3(0f, 0f, 0f), false, 0, 502, 71, 10, 107),
                    new Box(1, "Leg Upper", new Vector3(0f, -0.2156f, 0f), new Vector3(0.5659f, 0.5389f, 0.5928f), new Vector3(0f, 0f, 0f), false, 306, 724, 34, 32, 36),
                    new Box(2, "Leg Lower", new Vector3(0f, -0.2829f, 0f), new Vector3(0.4581f, 0.6198f, 0.4581f), new Vector3(0f, 0f, 0f), false, 141, 797, 27, 37, 27),
                    new Box(3, "Leg Paw", new Vector3(0f, -0.0808f, 0.0674f), new Vector3(0.5376f, 0.1617f, 0.5659f), new Vector3(0f, 0f, 0f), false, 278, 866, 32, 10, 34),
                    new Box(3, "Leg Paw Top", new Vector3(0f, 0.0243f, 0.0269f), new Vector3(0.5214f, 0.1725f, 0.5268f), new Vector3(0f, 0f, 0f), false, 0, 976, 31, 10, 32),
                    new Box(3, "Claws", new Vector3(0f, -0.1024f, 0.3773f), new Vector3(0.4581f, 0.0674f, 0.1213f), new Vector3(0f, 0f, 0f), false, 0, 1062, 27, 4, 7),
                    new Box(4, "Leg Upper", new Vector3(0f, -0.2156f, 0f), new Vector3(0.5659f, 0.5389f, 0.5928f), new Vector3(0f, 0f, 0f), false, 0, 797, 34, 32, 36),
                    new Box(5, "Leg Lower", new Vector3(0f, -0.2829f, 0f), new Vector3(0.4581f, 0.6198f, 0.4581f), new Vector3(0f, 0f, 0f), false, 250, 797, 27, 37, 27),
                    new Box(6, "Leg Paw", new Vector3(0f, -0.0808f, 0.0674f), new Vector3(0.5376f, 0.1617f, 0.5659f), new Vector3(0f, 0f, 0f), false, 0, 931, 32, 10, 34),
                    new Box(6, "Leg Paw Top", new Vector3(0f, 0.0243f, 0.0269f), new Vector3(0.5214f, 0.1725f, 0.5268f), new Vector3(0f, 0f, 0f), false, 127, 976, 31, 10, 32),
                    new Box(6, "Claws", new Vector3(0f, -0.1024f, 0.3773f), new Vector3(0.4581f, 0.0674f, 0.1213f), new Vector3(0f, 0f, 0f), false, 69, 1062, 27, 4, 7),
                    new Box(7, "Leg Upper", new Vector3(0f, -0.2156f, 0f), new Vector3(0.5928f, 0.5389f, 0.6737f), new Vector3(0f, 0f, 0f), false, 0, 724, 36, 32, 40),
                    new Box(8, "Leg Lower", new Vector3(0f, -0.2829f, 0f), new Vector3(0.4581f, 0.6198f, 0.4581f), new Vector3(0f, 0f, 0f), false, 359, 797, 27, 37, 27),
                    new Box(9, "Leg Paw", new Vector3(0f, -0.0808f, 0.0674f), new Vector3(0.5376f, 0.1617f, 0.5659f), new Vector3(0f, 0f, 0f), false, 133, 931, 32, 10, 34),
                    new Box(9, "Leg Paw Top", new Vector3(0f, 0.0243f, 0.0269f), new Vector3(0.5214f, 0.1725f, 0.5268f), new Vector3(0f, 0f, 0f), false, 254, 976, 31, 10, 32),
                    new Box(9, "Claws", new Vector3(0f, -0.1024f, 0.3773f), new Vector3(0.4581f, 0.0674f, 0.1213f), new Vector3(0f, 0f, 0f), false, 138, 1062, 27, 4, 7),
                    new Box(10, "Leg Upper", new Vector3(0f, -0.2156f, 0f), new Vector3(0.5928f, 0.5389f, 0.6737f), new Vector3(0f, 0f, 0f), false, 153, 724, 36, 32, 40),
                    new Box(11, "Leg Lower", new Vector3(0f, -0.2829f, 0f), new Vector3(0.4581f, 0.6198f, 0.4581f), new Vector3(0f, 0f, 0f), false, 0, 866, 27, 37, 27),
                    new Box(12, "Leg Paw", new Vector3(0f, -0.0808f, 0.0674f), new Vector3(0.5376f, 0.1617f, 0.5659f), new Vector3(0f, 0f, 0f), false, 266, 931, 32, 10, 34),
                    new Box(12, "Leg Paw Top", new Vector3(0f, 0.0243f, 0.0269f), new Vector3(0.5214f, 0.1725f, 0.5268f), new Vector3(0f, 0f, 0f), false, 381, 976, 31, 10, 32),
                    new Box(12, "Claws", new Vector3(0f, -0.1024f, 0.3773f), new Vector3(0.4581f, 0.0674f, 0.1213f), new Vector3(0f, 0f, 0f), false, 207, 1062, 27, 4, 7),
                    new Box(13, "Neck", new Vector3(0f, 0.2964f, 0f), new Vector3(1.024f, 0.7006f, 1.024f), new Vector3(0f, 0f, 0f), true, 0, 620, 61, 42, 61),
                    new Box(14, "Skull", new Vector3(0f, 0.0539f, 0.1617f), new Vector3(0.8623f, 0.7006f, 0.7006f), new Vector3(0f, 0f, 0f), true, 245, 620, 52, 42, 42),
                    new Box(14, "Cheeks", new Vector3(0f, -0.1078f, 0.2695f), new Vector3(0.9701f, 0.3234f, 0.4311f), new Vector3(0f, 0f, 0f), false, 109, 866, 58, 19, 26),
                    new Box(15, "Muzzle", new Vector3(0f, -0.0269f, 0.1886f), new Vector3(0.4042f, 0.2964f, 0.4042f), new Vector3(0f, 0f, 0f), true, 0, 1019, 24, 18, 24),
                    new Box(15, "Nose", new Vector3(0f, 0.0808f, 0.3907f), new Vector3(0.2156f, 0.1347f, 0.0808f), new Vector3(0f, 0f, 0f), false, 449, 1019, 13, 8, 5),
                    new Box(15, "Palate", new Vector3(0f, -0.1778f, 0.1752f), new Vector3(0.2964f, 0.0081f, 0.2964f), new Vector3(0f, 0f, 0f), false, 182, 1019, 18, 1, 18),
                    new Box(15, "Fang", new Vector3(-0.1078f, -0.1886f, 0.3099f), new Vector3(0.0404f, 0.0808f, 0.0404f), new Vector3(0f, 0f, 0f), false, 332, 1062, 2, 5, 2),
                    new Box(15, "Fang", new Vector3(0.1078f, -0.1886f, 0.3099f), new Vector3(0.0404f, 0.0808f, 0.0404f), new Vector3(0f, 0f, 0f), false, 341, 1062, 2, 5, 2),
                    new Box(16, "Jaw", new Vector3(0f, -0.0539f, 0.1752f), new Vector3(0.3503f, 0.1078f, 0.3503f), new Vector3(0f, 0f, 0f), false, 97, 1019, 21, 6, 21),
                    new Box(16, "Mouth", new Vector3(0f, 0.004f, 0.1617f), new Vector3(0.2964f, 0.0081f, 0.2964f), new Vector3(0f, 0f, 0f), false, 255, 1019, 18, 1, 18),
                    new Box(16, "Lower Fang", new Vector3(-0.0943f, 0.0269f, 0.2964f), new Vector3(0.035f, 0.0674f, 0.035f), new Vector3(0f, 0f, 0f), false, 350, 1062, 2, 4, 2),
                    new Box(16, "Lower Fang", new Vector3(0.0943f, 0.0269f, 0.2964f), new Vector3(0.035f, 0.0674f, 0.035f), new Vector3(0f, 0f, 0f), false, 359, 1062, 2, 4, 2),
                    new Box(17, "Ear", new Vector3(-0.0269f, 0.0943f, 0f), new Vector3(0.2156f, 0.1886f, 0.0943f), new Vector3(0f, 0f, 0f), false, 371, 1019, 13, 11, 6),
                    new Box(14, "Eye", new Vector3(-0.4419f, 0.1617f, 0.4042f), new Vector3(0.0216f, 0.0808f, 0.0808f), new Vector3(0f, 0f, 0f), false, 276, 1062, 1, 5, 5),
                    new Box(18, "Eyelid", new Vector3(0f, -0.0458f, 0f), new Vector3(0.0323f, 0.0916f, 0.0916f), new Vector3(0f, 0f, 0f), false, 289, 1062, 2, 5, 5),
                    new Box(19, "Ear", new Vector3(0.0269f, 0.0943f, 0f), new Vector3(0.2156f, 0.1886f, 0.0943f), new Vector3(0f, 0f, 0f), false, 410, 1019, 13, 11, 6),
                    new Box(14, "Eye", new Vector3(0.4419f, 0.1617f, 0.4042f), new Vector3(0.0216f, 0.0808f, 0.0808f), new Vector3(0f, 0f, 0f), false, 304, 1062, 1, 5, 5),
                    new Box(20, "Eyelid", new Vector3(0f, -0.0458f, 0f), new Vector3(0.0323f, 0.0916f, 0.0916f), new Vector3(0f, 0f, 0f), false, 317, 1062, 2, 5, 5),
                    new Box(21, "Tail", new Vector3(0f, -0.0539f, -0.0539f), new Vector3(0.2156f, 0.1886f, 0.1347f), new Vector3(0f, 0f, 0f), false, 328, 1019, 13, 11, 8),
                },
            },
            new Model
            {
                name = "Quail", bodyUp = 0.256f, lift = 0.1805f, sheetW = 128, sheetH = 256,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 0.256f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Wing, new Vector3(-0.1482f, 0.0755f, 0f), new Vector3(0f, 0f, 0f)),   // 1: wing0
                    new Node(0, Role.Wing, new Vector3(0.1482f, 0.0755f, 0f), new Vector3(0f, 0f, 0f)),   // 2: wing1
                    new Node(0, Role.Hip, new Vector3(-0.0647f, -0.0943f, 0.0216f), new Vector3(0f, 0f, 0f)),   // 3: hip0
                    new Node(3, Role.Knee, new Vector3(0f, -0.062f, 0f), new Vector3(0f, 0f, 0f)),   // 4: knee0
                    new Node(4, Role.Ankle, new Vector3(0f, -0.0755f, 0f), new Vector3(0f, 0f, 0f)),   // 5: ankle0
                    new Node(0, Role.Hip, new Vector3(0.0647f, -0.0943f, 0.0216f), new Vector3(0f, 0f, 0f)),   // 6: hip1
                    new Node(6, Role.Knee, new Vector3(0f, -0.062f, 0f), new Vector3(0f, 0f, 0f)),   // 7: knee1
                    new Node(7, Role.Ankle, new Vector3(0f, -0.0755f, 0f), new Vector3(0f, 0f, 0f)),   // 8: ankle1
                    new Node(0, Role.Neck, new Vector3(0f, 0.0808f, 0.1671f), new Vector3(0f, 0f, 0f)),   // 9: neck
                    new Node(9, Role.Head, new Vector3(0f, 0.1213f, 0.0162f), new Vector3(0f, 0f, 0f)),   // 10: head
                    new Node(10, Role.Lid, new Vector3(-0.0768f, 0.0728f, 0.0539f), new Vector3(0f, 0f, 0f)),   // 11: lid0
                    new Node(10, Role.Lid, new Vector3(0.0768f, 0.0728f, 0.0539f), new Vector3(0f, 0f, 0f)),   // 12: lid1
                },
                boxes = new[]
                {
                    new Box(0, "Body", new Vector3(0f, 0f, -0.0135f), new Vector3(0.2964f, 0.2425f, 0.3773f), new Vector3(0f, 0f, 0f), true, 0, 0, 18, 15, 23),
                    new Box(0, "Back", new Vector3(0f, 0.1078f, -0.0404f), new Vector3(0.2425f, 0.0808f, 0.2964f), new Vector3(0f, 0f, 0f), false, 37, 65, 15, 5, 18),
                    new Box(0, "Breast", new Vector3(0f, -0.0269f, 0.1482f), new Vector3(0.2695f, 0.229f, 0.1886f), new Vector3(0f, 0f, 0f), false, 0, 39, 16, 14, 11),
                    new Box(0, "Tail", new Vector3(0f, 0.0323f, -0.229f), new Vector3(0.1347f, 0.0593f, 0.1078f), new Vector3(18f, 0f, 0f), false, 0, 107, 8, 4, 6),
                    new Box(1, "Wing", new Vector3(-0.0162f, -0.0593f, -0.0404f), new Vector3(0.0323f, 0.1563f, 0.2695f), new Vector3(0f, 0f, 0f), false, 55, 39, 2, 9, 16),
                    new Box(1, "Wing Tip", new Vector3(-0.0162f, -0.0701f, -0.1886f), new Vector3(0.0269f, 0.0916f, 0.0916f), new Vector3(0f, 0f, 0f), false, 29, 107, 2, 5, 5),
                    new Box(2, "Wing", new Vector3(0.0162f, -0.0593f, -0.0404f), new Vector3(0.0323f, 0.1563f, 0.2695f), new Vector3(0f, 0f, 0f), false, 0, 65, 2, 9, 16),
                    new Box(2, "Wing Tip", new Vector3(0.0162f, -0.0701f, -0.1886f), new Vector3(0.0269f, 0.0916f, 0.0916f), new Vector3(0f, 0f, 0f), false, 44, 107, 2, 5, 5),
                    new Box(3, "Leg Upper", new Vector3(0f, -0.004f, 0f), new Vector3(0.0323f, 0.1159f, 0.0323f), new Vector3(0f, 0f, 0f), false, 59, 107, 2, 7, 2),
                    new Box(4, "Leg Lower", new Vector3(0f, -0.0243f, 0f), new Vector3(0.0296f, 0.1024f, 0.0296f), new Vector3(0f, 0f, 0f), false, 77, 107, 2, 6, 2),
                    new Box(5, "Leg Hoof", new Vector3(0f, -0.0121f, 0.0377f), new Vector3(0.0311f, 0.0243f, 0.0962f), new Vector3(0f, 0f, 0f), false, 17, 118, 2, 1, 6),
                    new Box(5, "Leg Hoof Top", new Vector3(0f, 0.0036f, 0.0151f), new Vector3(0.0473f, 0.0488f, 0.0341f), new Vector3(0f, 0f, 0f), false, 35, 127, 3, 3, 2),
                    new Box(3, "Thigh", new Vector3(0f, -0.0269f, 0.0081f), new Vector3(0.0916f, 0.097f, 0.1078f), new Vector3(0f, 0f, 0f), false, 60, 91, 5, 6, 6),
                    new Box(4, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.0404f, 0.0377f, 0.0404f), new Vector3(0f, 0f, 0f), false, 68, 127, 2, 2, 2),
                    new Box(5, "Toe", new Vector3(-0.0216f, -0.0121f, 0.0296f), new Vector3(0.0189f, 0.0243f, 0.0755f), new Vector3(0f, -25f, 0f), false, 81, 118, 1, 1, 5),
                    new Box(5, "Toe", new Vector3(0.0216f, -0.0121f, 0.0296f), new Vector3(0.0189f, 0.0243f, 0.0755f), new Vector3(0f, 25f, 0f), false, 94, 118, 1, 1, 5),
                    new Box(5, "Back Toe", new Vector3(0f, -0.0121f, -0.0243f), new Vector3(0.0189f, 0.0189f, 0.0404f), new Vector3(0f, 0f, 0f), false, 100, 127, 1, 1, 2),
                    new Box(6, "Leg Upper", new Vector3(0f, -0.004f, 0f), new Vector3(0.0323f, 0.1159f, 0.0323f), new Vector3(0f, 0f, 0f), false, 68, 107, 2, 7, 2),
                    new Box(7, "Leg Lower", new Vector3(0f, -0.0243f, 0f), new Vector3(0.0296f, 0.1024f, 0.0296f), new Vector3(0f, 0f, 0f), false, 86, 107, 2, 6, 2),
                    new Box(8, "Leg Hoof", new Vector3(0f, -0.0121f, 0.0377f), new Vector3(0.0311f, 0.0243f, 0.0962f), new Vector3(0f, 0f, 0f), false, 34, 118, 2, 1, 6),
                    new Box(8, "Leg Hoof Top", new Vector3(0f, 0.0036f, 0.0151f), new Vector3(0.0473f, 0.0488f, 0.0341f), new Vector3(0f, 0f, 0f), false, 46, 127, 3, 3, 2),
                    new Box(6, "Thigh", new Vector3(0f, -0.0269f, 0.0081f), new Vector3(0.0916f, 0.097f, 0.1078f), new Vector3(0f, 0f, 0f), false, 83, 91, 5, 6, 6),
                    new Box(7, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.0404f, 0.0377f, 0.0404f), new Vector3(0f, 0f, 0f), false, 77, 127, 2, 2, 2),
                    new Box(8, "Toe", new Vector3(-0.0216f, -0.0121f, 0.0296f), new Vector3(0.0189f, 0.0243f, 0.0755f), new Vector3(0f, -25f, 0f), false, 107, 118, 1, 1, 5),
                    new Box(8, "Toe", new Vector3(0.0216f, -0.0121f, 0.0296f), new Vector3(0.0189f, 0.0243f, 0.0755f), new Vector3(0f, 25f, 0f), false, 0, 127, 1, 1, 5),
                    new Box(8, "Back Toe", new Vector3(0f, -0.0121f, -0.0243f), new Vector3(0.0189f, 0.0189f, 0.0404f), new Vector3(0f, 0f, 0f), false, 107, 127, 1, 1, 2),
                    new Box(9, "Neck", new Vector3(0f, 0.0485f, 0f), new Vector3(0.124f, 0.124f, 0.124f), new Vector3(0f, 0f, 0f), false, 31, 91, 7, 7, 7),
                    new Box(10, "Head", new Vector3(0f, 0.0404f, 0.0216f), new Vector3(0.1213f, 0.1132f, 0.1347f), new Vector3(0f, 0f, 0f), true, 0, 91, 7, 7, 8),
                    new Box(10, "Throat", new Vector3(0f, -0.0202f, 0.0512f), new Vector3(0.1051f, 0.0431f, 0.0808f), new Vector3(0f, 0f, 0f), false, 95, 107, 6, 3, 5),
                    new Box(10, "Crown Stripe", new Vector3(0f, 0.101f, 0.0216f), new Vector3(0.0243f, 0.0108f, 0.124f), new Vector3(0f, 0f, 0f), false, 0, 118, 1, 1, 7),
                    new Box(10, "Beak", new Vector3(0f, 0.0296f, 0.1051f), new Vector3(0.0377f, 0.0296f, 0.0431f), new Vector3(0f, 0f, 0f), false, 57, 127, 2, 2, 3),
                    new Box(10, "Beak Tip", new Vector3(0f, 0.0216f, 0.132f), new Vector3(0.0243f, 0.0189f, 0.0216f), new Vector3(0f, 0f, 0f), false, 114, 127, 1, 1, 1),
                    new Box(10, "Brow", new Vector3(-0.0641f, 0.0781f, 0.0162f), new Vector3(0.0081f, 0.0162f, 0.097f), new Vector3(0f, 0f, 0f), false, 51, 118, 1, 1, 6),
                    new Box(10, "Eye", new Vector3(-0.0714f, 0.0512f, 0.0539f), new Vector3(0.0216f, 0.0323f, 0.0323f), new Vector3(0f, 0f, 0f), false, 86, 127, 1, 2, 2),
                    new Box(11, "Eyelid", new Vector3(0f, -0.0216f, 0f), new Vector3(0.0323f, 0.0431f, 0.0431f), new Vector3(0f, 0f, 0f), false, 13, 127, 2, 3, 3),
                    new Box(10, "Brow", new Vector3(0.0641f, 0.0781f, 0.0162f), new Vector3(0.0081f, 0.0162f, 0.097f), new Vector3(0f, 0f, 0f), false, 66, 118, 1, 1, 6),
                    new Box(10, "Eye", new Vector3(0.0714f, 0.0512f, 0.0539f), new Vector3(0.0216f, 0.0323f, 0.0323f), new Vector3(0f, 0f, 0f), false, 93, 127, 1, 2, 2),
                    new Box(12, "Eyelid", new Vector3(0f, -0.0216f, 0f), new Vector3(0.0323f, 0.0431f, 0.0431f), new Vector3(0f, 0f, 0f), false, 24, 127, 2, 3, 3),
                },
            },
            new Model
            {
                name = "Spider", bodyUp = 0.95f, lift = 0.2625f, sheetW = 256, sheetH = 512,
                nodes = new[]
                {
                    new Node(-1, Role.Body, new Vector3(0f, 0.95f, 0f), new Vector3(0f, 0f, 0f)),   // 0: body
                    new Node(0, Role.Neck, new Vector3(0f, 0.015f, 0.525f), new Vector3(0f, 0f, 0f)),   // 1: neck
                    new Node(1, Role.Head, new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f)),   // 2: head
                    new Node(0, Role.Hip, new Vector3(-0.2475f, -0.045f, 0.45f), new Vector3(0f, 0f, 0f)),   // 3: hip0
                    new Node(3, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 4: knee0
                    new Node(4, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 5: shin0
                    new Node(5, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 6: ankle0
                    new Node(0, Role.Hip, new Vector3(0.2475f, -0.045f, 0.45f), new Vector3(0f, 0f, 0f)),   // 7: hip1
                    new Node(7, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 8: knee1
                    new Node(8, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 9: shin1
                    new Node(9, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 10: ankle1
                    new Node(0, Role.Hip, new Vector3(-0.2475f, -0.045f, 0.315f), new Vector3(0f, 0f, 0f)),   // 11: hip2
                    new Node(11, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 12: knee2
                    new Node(12, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 13: shin2
                    new Node(13, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 14: ankle2
                    new Node(0, Role.Hip, new Vector3(0.2475f, -0.045f, 0.315f), new Vector3(0f, 0f, 0f)),   // 15: hip3
                    new Node(15, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 16: knee3
                    new Node(16, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 17: shin3
                    new Node(17, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 18: ankle3
                    new Node(0, Role.Hip, new Vector3(-0.2475f, -0.045f, 0.18f), new Vector3(0f, 0f, 0f)),   // 19: hip4
                    new Node(19, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 20: knee4
                    new Node(20, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 21: shin4
                    new Node(21, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 22: ankle4
                    new Node(0, Role.Hip, new Vector3(0.2475f, -0.045f, 0.18f), new Vector3(0f, 0f, 0f)),   // 23: hip5
                    new Node(23, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 24: knee5
                    new Node(24, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 25: shin5
                    new Node(25, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 26: ankle5
                    new Node(0, Role.Hip, new Vector3(-0.2475f, -0.045f, 0.045f), new Vector3(0f, 0f, 0f)),   // 27: hip6
                    new Node(27, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 28: knee6
                    new Node(28, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 29: shin6
                    new Node(29, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 30: ankle6
                    new Node(0, Role.Hip, new Vector3(0.2475f, -0.045f, 0.045f), new Vector3(0f, 0f, 0f)),   // 31: hip7
                    new Node(31, Role.Knee, new Vector3(0f, -1.2f, 0f), new Vector3(0f, 0f, 0f)),   // 32: knee7
                    new Node(32, Role.Shin, new Vector3(0f, -0.8f, 0f), new Vector3(0f, 0f, 0f)),   // 33: shin7
                    new Node(33, Role.Ankle, new Vector3(0f, -0.75f, 0f), new Vector3(0f, 0f, 0f)),   // 34: ankle7
                },
                boxes = new[]
                {
                    new Box(0, "Carapace", new Vector3(0f, 0.045f, 0.24f), new Vector3(0.525f, 0.27f, 0.585f), new Vector3(0f, 0f, 0f), true, 0, 135, 32, 16, 35),
                    new Box(0, "Head Rise", new Vector3(0f, 0.15f, 0.375f), new Vector3(0.345f, 0.105f, 0.255f), new Vector3(0f, 0f, 0f), true, 0, 237, 21, 6, 15),
                    new Box(0, "Sternum", new Vector3(0f, -0.105f, 0.225f), new Vector3(0.375f, 0.045f, 0.45f), new Vector3(0f, 0f, 0f), false, 17, 187, 22, 3, 27),
                    new Box(0, "Pedicel", new Vector3(0f, 0f, -0.075f), new Vector3(0.165f, 0.135f, 0.15f), new Vector3(0f, 0f, 0f), false, 180, 259, 10, 8, 9),
                    new Box(0, "Abdomen", new Vector3(0f, 0.0086f, -0.3699f), new Vector3(0.4515f, 0.378f, 0.5355f), new Vector3(-26f, 0f, 0f), true, 0, 79, 27, 23, 32),
                    new Box(0, "Abdomen Rear", new Vector3(0f, -0.1024f, -0.6099f), new Vector3(0.315f, 0.2625f, 0.105f), new Vector3(-26f, 0f, 0f), true, 194, 187, 19, 16, 6),
                    new Box(0, "Spinnerets", new Vector3(0f, -0.1719f, -0.6535f), new Vector3(0.084f, 0.063f, 0.0525f), new Vector3(-26f, 0f, 0f), false, 151, 311, 5, 4, 3),
                    new Box(0, "Eye", new Vector3(-0.15f, 0.0975f, 0.54f), new Vector3(0.06f, 0.06f, 0.015f), new Vector3(0f, 0f, 0f), false, 39, 324, 4, 4, 1),
                    new Box(0, "Eye", new Vector3(0.15f, 0.0975f, 0.54f), new Vector3(0.06f, 0.06f, 0.015f), new Vector3(0f, 0f, 0f), false, 50, 324, 4, 4, 1),
                    new Box(0, "Eye", new Vector3(0f, 0.1275f, 0.5415f), new Vector3(0.0825f, 0.0825f, 0.018f), new Vector3(0f, 0f, 0f), false, 168, 311, 5, 5, 1),
                    new Box(0, "Eye", new Vector3(-0.0975f, 0.21f, 0.465f), new Vector3(0.0488f, 0.015f, 0.0488f), new Vector3(0f, 0f, 0f), false, 61, 324, 3, 1, 3),
                    new Box(0, "Eye", new Vector3(0f, 0.21f, 0.4125f), new Vector3(0.0488f, 0.015f, 0.0488f), new Vector3(0f, 0f, 0f), false, 74, 324, 3, 1, 3),
                    new Box(0, "Eye", new Vector3(0.0975f, 0.21f, 0.465f), new Vector3(0.0488f, 0.015f, 0.0488f), new Vector3(0f, 0f, 0f), false, 87, 324, 3, 1, 3),
                    new Box(2, "Jaw", new Vector3(-0.0938f, -0.1275f, 0.06f), new Vector3(0.168f, 0.312f, 0.156f), new Vector3(0f, 0f, 0f), true, 116, 187, 10, 19, 9),
                    new Box(2, "Fang", new Vector3(-0.0938f, -0.315f, 0.0975f), new Vector3(0.054f, 0.12f, 0.06f), new Vector3(-25f, 0f, 0f), false, 75, 311, 3, 7, 4),
                    new Box(2, "Palp", new Vector3(-0.2325f, -0.105f, 0.075f), new Vector3(0.0525f, 0.0525f, 0.21f), new Vector3(35f, 0f, 0f), false, 219, 259, 3, 3, 13),
                    new Box(2, "Palp Tip", new Vector3(-0.2325f, -0.195f, 0.18f), new Vector3(0.045f, 0.045f, 0.135f), new Vector3(70f, 0f, 0f), false, 90, 311, 3, 3, 8),
                    new Box(2, "Jaw", new Vector3(0.0938f, -0.1275f, 0.06f), new Vector3(0.168f, 0.312f, 0.156f), new Vector3(0f, 0f, 0f), true, 155, 187, 10, 19, 9),
                    new Box(2, "Fang", new Vector3(0.0938f, -0.315f, 0.0975f), new Vector3(0.054f, 0.12f, 0.06f), new Vector3(-25f, 0f, 0f), false, 113, 311, 3, 7, 4),
                    new Box(2, "Palp", new Vector3(0.2325f, -0.105f, 0.075f), new Vector3(0.0525f, 0.0525f, 0.21f), new Vector3(35f, 0f, 0f), false, 0, 279, 3, 3, 13),
                    new Box(2, "Palp Tip", new Vector3(0.2325f, -0.195f, 0.18f), new Vector3(0.045f, 0.045f, 0.135f), new Vector3(70f, 0f, 0f), false, 128, 311, 3, 3, 8),
                    new Box(3, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 73, 237, 11, 8, 11),
                    new Box(3, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 0, 0, 6, 72, 6),
                    new Box(4, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 137, 279, 7, 7, 7),
                    new Box(4, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 119, 79, 4, 48, 4),
                    new Box(5, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 116, 296, 6, 6, 6),
                    new Box(5, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 135, 135, 4, 45, 4),
                    new Box(6, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 33, 279, 3, 12, 3),
                    new Box(6, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 181, 311, 3, 3, 3),
                    new Box(7, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 118, 237, 11, 8, 11),
                    new Box(7, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 25, 0, 6, 72, 6),
                    new Box(8, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 166, 279, 7, 7, 7),
                    new Box(8, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 136, 79, 4, 48, 4),
                    new Box(9, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 141, 296, 6, 6, 6),
                    new Box(9, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 152, 135, 4, 45, 4),
                    new Box(10, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 46, 279, 3, 12, 3),
                    new Box(10, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 194, 311, 3, 3, 3),
                    new Box(11, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 163, 237, 11, 8, 11),
                    new Box(11, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 50, 0, 6, 72, 6),
                    new Box(12, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 195, 279, 7, 7, 7),
                    new Box(12, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 153, 79, 4, 48, 4),
                    new Box(13, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 166, 296, 6, 6, 6),
                    new Box(13, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 169, 135, 4, 45, 4),
                    new Box(14, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 59, 279, 3, 12, 3),
                    new Box(14, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 207, 311, 3, 3, 3),
                    new Box(15, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 208, 237, 11, 8, 11),
                    new Box(15, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 75, 0, 6, 72, 6),
                    new Box(16, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 224, 279, 7, 7, 7),
                    new Box(16, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 170, 79, 4, 48, 4),
                    new Box(17, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 191, 296, 6, 6, 6),
                    new Box(17, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 186, 135, 4, 45, 4),
                    new Box(18, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 72, 279, 3, 12, 3),
                    new Box(18, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 220, 311, 3, 3, 3),
                    new Box(19, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 0, 259, 11, 8, 11),
                    new Box(19, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 100, 0, 6, 72, 6),
                    new Box(20, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 0, 296, 7, 7, 7),
                    new Box(20, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 187, 79, 4, 48, 4),
                    new Box(21, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 216, 296, 6, 6, 6),
                    new Box(21, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 203, 135, 4, 45, 4),
                    new Box(22, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 85, 279, 3, 12, 3),
                    new Box(22, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 233, 311, 3, 3, 3),
                    new Box(23, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 45, 259, 11, 8, 11),
                    new Box(23, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 125, 0, 6, 72, 6),
                    new Box(24, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 29, 296, 7, 7, 7),
                    new Box(24, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 204, 79, 4, 48, 4),
                    new Box(25, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 0, 311, 6, 6, 6),
                    new Box(25, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 220, 135, 4, 45, 4),
                    new Box(26, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 98, 279, 3, 12, 3),
                    new Box(26, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 0, 324, 3, 3, 3),
                    new Box(27, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 90, 259, 11, 8, 11),
                    new Box(27, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 150, 0, 6, 72, 6),
                    new Box(28, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 58, 296, 7, 7, 7),
                    new Box(28, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 221, 79, 4, 48, 4),
                    new Box(29, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 25, 311, 6, 6, 6),
                    new Box(29, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 237, 135, 4, 45, 4),
                    new Box(30, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 111, 279, 3, 12, 3),
                    new Box(30, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 13, 324, 3, 3, 3),
                    new Box(31, "Coxa", new Vector3(0f, -0.02f, 0f), new Vector3(0.1768f, 0.1326f, 0.1768f), new Vector3(0f, 0f, 0f), false, 135, 259, 11, 8, 11),
                    new Box(31, "Femur", new Vector3(0f, -0.6f, 0f), new Vector3(0.102f, 1.2f, 0.102f), new Vector3(0f, 0f, 0f), true, 175, 0, 6, 72, 6),
                    new Box(32, "Knee", new Vector3(0f, 0f, 0f), new Vector3(0.119f, 0.119f, 0.119f), new Vector3(0f, 0f, 0f), false, 87, 296, 7, 7, 7),
                    new Box(32, "Tibia", new Vector3(0f, -0.4f, 0f), new Vector3(0.0722f, 0.8f, 0.0722f), new Vector3(0f, 0f, 0f), true, 238, 79, 4, 48, 4),
                    new Box(33, "Shin Joint", new Vector3(0f, 0f, 0f), new Vector3(0.0935f, 0.0935f, 0.0935f), new Vector3(0f, 0f, 0f), false, 50, 311, 6, 6, 6),
                    new Box(33, "Metatarsus", new Vector3(0f, -0.375f, 0f), new Vector3(0.0638f, 0.75f, 0.0638f), new Vector3(0f, 0f, 0f), true, 0, 187, 4, 45, 4),
                    new Box(34, "Tarsus", new Vector3(0f, -0.1f, 0f), new Vector3(0.051f, 0.2f, 0.051f), new Vector3(0f, 0f, 0f), false, 124, 279, 3, 12, 3),
                    new Box(34, "Claw", new Vector3(0f, -0.215f, 0f), new Vector3(0.0425f, 0.051f, 0.0425f), new Vector3(0f, 0f, 0f), false, 26, 324, 3, 3, 3),
                },
            },
        };
    }
}
