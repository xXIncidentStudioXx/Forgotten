using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Spider legs (2026-11-07 21:37, user: "Ok lets add spider legs as an item and model it works like sticks"; chose all three sizes, and as
    /// many from a spider as the butchering tool's tier allows): a Small Spider Leg, a Spider Leg and a Large Spider Leg - the three fallen
    /// sticks (Small, Medium, Large Stick) with the spider's mark in their uses (Bit), so they work wherever a stick of their size does: a
    /// tool's handle, a torch, a weapon, sharpened, a skewer, burnt. Being chitin they bring half again what a fallen stick does to a tool made
    /// with one (Durability.Part). They don't stack with sticks (ItemStack.Same: uses) and look apart (Durability.LookOf: LookBase).
    /// <list type="bullet">
    /// <item>Their models (Build): a long shaft along x with dark joints swelling at its bends, a dark knob where it tore from the body, a black
    /// claw hooked at its tip and bristles standing off its top - boxes in sixteenths laid on a 32 x 32 tile in bands (Texture: its grey-tan
    /// chitin speckled with hairs, its joints, its claw), two pixels a sixteenth, as the sticks' (LyingModels.ItemMesh: fitted a unit long, its
    /// underside at -0.5) - so the held stick (PlayerModel.HeldStickMesh) is made from it as from a stick's: its first box the shaft.</item>
    /// <item>Their pictures (Icon, OneSlot) baked from those (Claude's legs/legs.py): the small one on a slant, the medium stood up its two
    /// slots, the large along its four; the medium's and large's for one slot on a slant.</item>
    /// <item>A butchered spider gives 2 - 4 with a tier 1 tool (the flint knife), 4 - 6 with tier 2, 6 - 8 with tier 3 or better (Butchered):
    /// each a quarter small, half medium, a quarter large.</item>
    /// </list>
    /// </summary>
    public static class SpiderLeg
    {
        /// <summary>The spider's mark in a stick's uses (SharpStick has the top bit; sticks use no other).</summary>
        public const byte Bit = 0x01;
        /// <summary>What Durability.LookOf gives one: this, plus a sharpened or loaded one's own look id.</summary>
        public const int LookBase = 10000;
        // each size's boxes: x0, x1, y0, y1, half z (tenths of the spider's own units - BeastModels' leg: coxa, femur, knee, tibia, shin joint,
        // metatarsus, tarsus, claw, laid from the claw's tip and centred on one line), band (0 chitin, 1 joint, 2 claw) - the longest first.
        // Since 21:45 (user: "Make them match the spider"): the large the whole leg, the medium from the knee down, the small from the shin joint down;
        // every segment 1.7 times the spider's thickness since 21:49 (user: "Lets thicken them up a bit"), as long as before
        static readonly float[][,] Boxes =
        {
            new float[,] { { 2.51f, 10.01f, 0.255f, 1.343f, 0.544f, 0 }, { 0.0f, 0.51f, 0.3655f, 1.2325f, 0.4335f, 2 }, { 0.51f, 2.51f, 0.3655f, 1.2325f, 0.4335f, 0 }, { 10.01f, 10.95f, 0.0f, 1.598f, 0.799f, 1 } },
            new float[,] { { 10.95f, 18.95f, 0.3995f, 1.6235f, 0.612f, 0 }, { 0.0f, 0.51f, 0.578f, 1.445f, 0.4335f, 2 }, { 0.51f, 2.51f, 0.578f, 1.445f, 0.4335f, 0 }, { 2.51f, 10.01f, 0.4675f, 1.5555f, 0.544f, 0 }, { 10.01f, 10.95f, 0.2125f, 1.8105f, 0.799f, 1 }, { 18.95f, 20.14f, 0.0f, 2.023f, 1.0115f, 1 } },
            new float[,] { { 20.14f, 32.14f, 0.2635f, 1.9975f, 0.867f, 0 }, { 0.0f, 0.51f, 0.697f, 1.564f, 0.4335f, 2 }, { 0.51f, 2.51f, 0.697f, 1.564f, 0.4335f, 0 }, { 2.51f, 10.01f, 0.5865f, 1.6745f, 0.544f, 0 }, { 10.01f, 10.95f, 0.3315f, 1.9295f, 0.799f, 1 }, { 10.95f, 18.95f, 0.5185f, 1.7425f, 0.612f, 0 }, { 18.95f, 20.14f, 0.119f, 2.142f, 1.0115f, 1 }, { 32.14f, 33.91f, 0.0f, 2.261f, 1.1305f, 0 } },
        };
        static readonly float[] BandV = { 0f, 0.5f, 0.75f };
        const float UVK = 0.6f;   // (the tile across a spider unit: 0.6)

        static readonly Mesh[] meshes = new Mesh[3];
        static Texture2D tile;
        static readonly Texture2D[] icons = new Texture2D[3], oneSlot = new Texture2D[3];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (Application.isPlaying)
            {
                foreach (var m in meshes) if (m != null) Object.Destroy(m);
                foreach (var t in icons) if (t != null) Object.Destroy(t);
                foreach (var t in oneSlot) if (t != null) Object.Destroy(t);
                if (tile != null) Object.Destroy(tile);
            }
            for (int i = 0; i < 3; i++) { meshes[i] = null; icons[i] = null; oneSlot[i] = null; }
            tile = null;
        }

        /// <summary>Is this kind one a leg can be (the three fallen sticks)?</summary>
        public static bool IsLegKind(ItemKind k) => k == ItemKind.SmallStick || k == ItemKind.Stick || k == ItemKind.LargeStick;
        /// <summary>Is it a spider leg?</summary>
        public static bool Is(ItemStack s) => !s.IsEmpty && IsLegKind(s.kind) && (s.uses & Bit) != 0;
        /// <summary>Its size: 0 small, 1 medium, 2 large.</summary>
        public static int SizeOf(ItemKind k) => k == ItemKind.SmallStick ? 0 : k == ItemKind.LargeStick ? 2 : 1;
        /// <summary>n spider legs of this stick's size.</summary>
        public static ItemStack Of(ItemKind k, int n) { var s = ItemStack.Of(k, n); s.uses = Bit; return s; }
        /// <summary>n of this stick, a leg if `from` is one.</summary>
        public static ItemStack Like(ItemStack from, ItemKind k, int n) => Is(from) ? Of(k, n) : ItemStack.Of(k, n);
        /// <summary>The same thing as a plain stick (for its part).</summary>
        public static ItemStack Plain(ItemStack s) { var p = s; p.uses = (byte)(p.uses & ~Bit); return p; }

        public static string Name(ItemKind k) => k == ItemKind.SmallStick ? "Small Spider Leg" : k == ItemKind.LargeStick ? "Large Spider Leg" : "Spider Leg";
        public static string Lore(ItemKind k) =>
            k == ItemKind.SmallStick ? "The end of a spider's leg, its claw still hooked. Light, and hard as horn." :
            k == ItemKind.LargeStick ? "A whole leg from something that hunted in the dark. Long, jointed, still bristling." :
            "A spider's leg, jointed and bristled. It is harder than any stick, and it twitches when you are not looking.";

        /// <summary>What a butchered spider gives (Beast.Leave), by the tier of the tool that cut it up: 2 - 4 legs at tier 1 or less, 4 - 6
        /// at 2, 6 - 8 at 3 or more - each a quarter small, half medium, a quarter large.</summary>
        public static List<ItemStack> Butchered(int tier)
        {
            int n = tier <= 1 ? Random.Range(2, 5) : tier == 2 ? Random.Range(4, 7) : Random.Range(6, 9);
            var all = new List<ItemStack>();
            for (int i = 0; i < n; i++)
            {
                float r = Random.value;
                all.Add(Of(r < 0.25f ? ItemKind.SmallStick : r < 0.75f ? ItemKind.Stick : ItemKind.LargeStick, 1));
            }
            return all;
        }

        // ---- its look
        /// <summary>Its 32 x 32 tile, from the spider's own skin (21:45, legs.py): v 0 - 0.5 its leg's chitin (the femur's, its hair streaks
        /// along the leg), 0.5 - 0.75 its knee's darker joint, 0.75 - 1 its claws' near black.</summary>
        public static Texture2D Texture()
        {
            if (tile != null) return tile;
            var t = Load(TilePng, "Spider Leg");
            if (t != null) t.wrapMode = TextureWrapMode.Repeat;
            return tile = t;
        }

        /// <summary>Its model for a size (0 small, 1 medium, 2 large): as LyingModels.ItemMesh makes a stick's - fitted a unit long along x,
        /// its underside at -0.5, centred; every box its five showing faces (no bottom, the top first), 6 corners a face. Shared.</summary>
        public static Mesh Build(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (meshes[size] != null) return meshes[size];
            var b = Boxes[size];
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tan = new List<Vector4>();
            for (int i = 0; i < b.GetLength(0); i++)
            {
                float X0 = b[i, 0] / 10f, X1 = b[i, 1] / 10f, Y0 = b[i, 2] / 10f, Y1 = b[i, 3] / 10f, Z1 = b[i, 4] / 10f, Z0 = -Z1;
                float v0 = BandV[(int)b[i, 5]];
                float lx = (X1 - X0) * UVK, ly = (Y1 - Y0) * UVK, lz = (Z1 - Z0) * UVK;
                void Quad(Vector3 a, Vector3 bb, Vector3 c, Vector3 d, float du, float dv)
                {
                    var nrm = Vector3.Cross(bb - a, c - a).normalized;
                    var t1 = (d - a).normalized;
                    var ua = new Vector2(0f, v0); var ub = new Vector2(0f, v0 + dv); var uc = new Vector2(du, v0 + dv); var ud = new Vector2(du, v0);
                    void Add(Vector3 p, Vector2 q) { v.Add(p); uv.Add(q); n.Add(nrm); tan.Add(new Vector4(t1.x, t1.y, t1.z, 1f)); }
                    Add(a, ua); Add(bb, ub); Add(c, uc);
                    Add(a, ua); Add(c, uc); Add(d, ud);
                }
                Quad(new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), lx, lz);   // top
                Quad(new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y0, Z0), lx, ly);   // -z
                Quad(new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), lx, ly);   // +z
                Quad(new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X0, Y1, Z0), new Vector3(X0, Y0, Z0), lz, ly);   // -x
                Quad(new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), lz, ly);   // +x
            }
            // fitted as a stick's: a unit across its longest way, its underside at -0.5, centred
            var min = v[0]; var max = v[0];
            foreach (var p in v) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
            float k = 1f / Mathf.Max(max.x - min.x, max.z - min.z, 0.001f);
            var mid = new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f);
            for (int i = 0; i < v.Count; i++) v[i] = (v[i] - mid) * k + new Vector3(0f, -0.5f, 0f);
            var tris = new int[v.Count]; var col = new Color[v.Count];
            for (int i = 0; i < tris.Length; i++) { tris[i] = i; col[i] = Color.black; }   // (black: no fire glow)
            var mesh = new Mesh { name = Name(size == 0 ? ItemKind.SmallStick : size == 2 ? ItemKind.LargeStick : ItemKind.Stick) + " Model" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTangents(tan); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return meshes[size] = mesh;
        }

        /// <summary>Its picture: the small one 64 x 64 on a slant, the medium 64 x 128 stood up its two slots, the large 256 x 64 along its
        /// four (as the sticks' pictures are shaped).</summary>
        public static Texture2D Icon(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            return icons[size] != null ? icons[size] : icons[size] = Load(size == 0 ? SmallPng : size == 1 ? MediumPng : LargePng, Name(size == 0 ? ItemKind.SmallStick : size == 2 ? ItemKind.LargeStick : ItemKind.Stick) + " Icon");
        }
        /// <summary>Its picture for one square slot (the hotbar): the medium and large on a slant, whole; the small its usual one.</summary>
        public static Texture2D OneSlot(int size)
        {
            size = Mathf.Clamp(size, 0, 2);
            if (size == 0) return Icon(0);
            return oneSlot[size] != null ? oneSlot[size] : oneSlot[size] = Load(size == 1 ? MediumOnePng : LargeOnePng, Name(size == 2 ? ItemKind.LargeStick : ItemKind.Stick) + " One Slot");
        }
        static Texture2D Load(string png, string name)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            if (!t.LoadImage(System.Convert.FromBase64String(png))) { Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;
            return t;
        }

        const string TilePng = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAEf0lEQVR4Xs2XS3cbRRCFq3teesvPwIEAZhFY8LCTOEBYwpIfwIrfyyuBQH4GiW2NRtJonpzvjiRYwA5bjI+Oxl3d1VX33qpuuQ/O7rdt25r33pqm2X23Zuase8IwsLY1Y15d1/bF5YX98OyFbFEUWl03GsfH1g/rozCwdVHal08e2o/Pf7MGJ2YWeG9108i/+/D9d1rn2MxpkE34aBLvTWv88X8YBHLCwrKuNfbZo0/te4LZJOGcsyDwVpSV/CRxpE3LsrambSyJIvmo6triKDTvHVs7GVlAKGTBW+CdHMRR1AWnUesWh2Re28+/vpTdOa/Nmff4/GMFi29QBQW/8cUeZVUpCWzuwdn9lhd8EzkPcQB7WVZayCIcsjGb8I7TOI4UBBTgEcibprWAuRVrvVUVa0zrth82k61uzOOAbOCSQZx3gbRyCsyM40W8OSd4mbMuil2wrCsrgqmVGR/WPn1ysdMGD3Z8kECL5uBkyz1RPzr/SBAURaWJwA4KjImzzRhZdproqAMd77xFUSSIRWPb2k+//K550gaJiPDuHR+ebNiAIMIwtGcvXtrlw08sjsNOiFJ4o6xZzEZPLy861TunoHDOGFCLNuft88fnCg4fJFGU5QZB6zTg0Joz9+C9t9uuzJhUdYICKmDcVAM8hmEXPQ7/HjRzyRaH2xJjA9ZD7bb0tnbGYTeKAiUWfv3VUzs6nNp6XXRiMScHi+VKEN22LcwWS8FIgVFyi1VuYdBldBc2H4WhMuXJ80K8Dvo9qfRObGQ+HPS1KToYDvuqT0rkLmzqhNRzli3VC9Q4zGzQ7wuN27Z5ymY+X9p4NBDv9AKUC/93YXPffftNS2lR3zSMXi+RHghg2zxu0xbC/z+VGo3m38rwv7SF904OLZ1ndnp8aKt8vVE/9T+xfpJobDoZShvQk/Rim4yHXd8wjtvuDOFZ5bmNhwOdIet8bf1+ImFTUQfTkfpML4ltuURvkTUcRps7x94eT0ScAbk6oVMGcI4u0myxu6BwujEvTbNOoJt2ywnIWo5w9EMlJXEs++urmYTMHqvVWmcE85IktiSJzHmHz8COj6bWSxLByjHb2lh94eo6tTffOLaiKK2OCSAQ/DezuZ0cH9gszXT+Hx1MrG5qNbLuChcqYGjlEDo5OrCbdG4Hk7HlRSHo6b7xafw/oGBv5G8eD388wKprWFVJ8VDR7yW2XOaCE27hfnv73d4T6JbZcmWzdKErWsdrYPNsadPpSG2ebsr3PFtsek2syoDC/SNABohsNOxLhFTBaDiQkMhIV/Qg6BDadErGyYr/6RccXGfvvqU7BKrnuXd6JHS4eLAem/O+a+/ZUnN0xdu7BvYeAHDSSiW2trXX16mu5ECGCLFLLB44o46m0cBGg4FNJkN7dTWz0Whgf7y6EiW6IVf1X3fMOFaDYy3HPOKmybEXNO8fgX1TENKvUSlqXWS51VVtRVGIlny13qk3z9d2fTPf/RoGato1J+Asnaslj0dDK8vS0vlCamecigJ2+ga1z8V3+wN4tcr3T8GfjGDJKyHbURIAAAAASUVORK5CYII=";
        const string SmallPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAC90lEQVR4Xu2Wz0tUURTHz7vvxzhjP9RFUH9BQS0iiEgCE9q1auEmiFbRKmrRJmhjIf1AVEQNRYpw0ba/IFq1tBaCaY6abUpxdBzHN/PevBvn3rnPOz9880INB85nM47eeZ7vj/PeABAEQRAEQRAEQRAEQRAEQRAEQTQxk6Mv+N3bt3gcCVacQ81Af98T3tZ2Qoz66fOX2CM3vQHPnj4SSbuFAkx/mwF3pxBbPGL80+kjwthgrxC9tpYRE6WSSVhe+SV+zudd8YqGoLqpDx8jNR7ZBrwZ7OUGM6DgFmVShtRh2RaUSgGkl35CJpMNIzl+LFUZT8xoYx47HCZH+jhjTFzcLL/md1xA4YguHoUjZ06fgumvM/D7z/pu0gChARubW+L3AQ/CoaNacOgNeD/+qryjRSj5cijHkf8WxevCRdLMgITjwPzCMriu3Gd13vcDSC+uQBDsilN4fgmyW7nQTGYwcBy7YXIHasDE8HMhljETbNssJyQrrItH4alUEuZ/LMFWblsmponyvZI0yJTtqEZ+vgU2NrPAmAEB53LnNdrbT8L2dv5wDdDTxdKicESJN00LFpcWIJfLg11Ogwfy8dyScCqGQ1H1ktWxLCZa0AgUj7S2phqaEOsecOPaFTF1T8/NGpHJZBK+z6dhdXVdiFD4JZkicCm42gDdBEwQUQaoBiCqBfoa6GexBfj5lkRCni/fPyxLlnto9N3+ngLdnZc5CpcXN2F2Lh2KxIE9zwvv0PheN6EeuOOqBXth2WaFCfVQjenoaBd/zpVXSaeReGTPe8DF82dFLJnNLMzOLYrDmEJ1DW3brjChBnx8cQ5e0QtbUA0z5B5HrUGx6EP/8GRNmo8f3qv5yjsyPhWr2UjkQWVC9/XO0ABE7aGqrN6C/a7By4Hx2MMfBJFPAUymHqoFKjG9BVFroFowMPL2v4qMouEgly6cExXr6rpatwWvhybENR7cv8PVtzU05iiJ3BfKAIIgCIIgCIIgCIIgCIIgCIIgiGbnL3Q5PKegJJSKAAAAAElFTkSuQmCC";
        const string MediumPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAACACAYAAAC7gW9qAAAEBElEQVR4Xu2cW2vUQBTHJ2k2u9vWgtW1/Q6++NQXH/0YPvgieKEURHAF8bJesLVS8YYIfiDffPBJH6qgoFDsjdJtkt1EZprJZrNpi9D8z8GZH4S229KZ88//TCaTORHCYrFYLBaLqTjowN+uPEg2NrZVs1HUGzSf9qTz9BW0T7DGnj+5nehoJybGxfb2jvoxCMJMhJmZlvp+c2tLfW3ffVZ5/7yqHbBw9ZIK3PM84Tj78YRhlAXe6/fVZ63T0yIM98VABK6pXADN6rcfotdLLZ87r41GQ/3Jmda0mL/ZqfyMF3FHPiFi9ftPkpYrd8DU1GQW2Pr6JkmQh1G5AHm03cNoMPBNnRgIRAGbFKCicgcEQZDFNjnZFDs7XapYS6lcgOWXH7KRfflxOxHqotgUa382VIeiKCIVpHIBDqJ16uTQrx4uvYFfAiXQMSDS8wBGwB3gulDNj4RXbwiACpDEiRjzXHVwAZ4CGi4i8DkVREAd4LiOCLuDRRDfhzZPMxE6jDDMrQgRYVMAKXwcJyJOV4A07tgYsgsjQAUooygIGpsCSMX9mid6tdEmh5bHwbBwQK1EFBQsBKAEmgJyNcSxd4O8gKZAvebzil4+sUL3yE0fj3EB6gCOQAWQD0L3csvkHICngISTCFAHcAQqwO5uVziOqw4ukKSAhIsIfE4FEVAHqDXBdBuMxvdpJ0dQAcooCoLG+BSAClD362qnWPGgBCrAQejtcxSwEIAS6CAobwQ9j3YZvIjxDjBeAGgKyNXffj/bM80C4x0AFcBRu6R5OQCaAgP4iAB1AEegDoiTRNTTu7+gcFe49OhWZov/smDi+uWLidwjODvbEr9+r2VCaMabTXVrfGXhDnTHKNQBX76u7sdbUjHSWXwNDVxjxwDUwKSLJSR7wR6q2SOBCZAnv19YV4y8e9FRg+C1G/ehqUAiQBnowDVQtSX32vMjsyCqWgGJHQSPHCWOmXz+x3F8zP/934ELcNBgSIVNAbTyxTqBfo82DcgdQF04QS4ANfAU4FAjMDQQU58BaowXAJ4C1PUBRYx3gPECwFOAsjagDOMdABeAW70APAUknESAO4AbcAfk6wXkkyJq4AIMzcMZFE/YFEBbsFgr0KjX0V3gdTdIXTxhUwDtPy51AhrjHWC8APAUoK4PsAsiBWwKjHiiYihrA+yCSAnwFOBWLwBPAQknEeAO4AZcAFkvwKlmgCQFJFxEgDuAGwQOKK4DOmSbJCXwfYISvVcwTF+qvLjynqQf6opEaUm/VqNsXmHHAIpTwOnlysY7wHgBSFKAem9gHuMdYLwAJCnAabMkCwdcOD+XyIPikkwyBZ07d1YF66av1Pr46TNJP+xM0E6FLRaLxWKxmMxfFEfVw8bMOj0AAAAASUVORK5CYII=";
        const string LargePng = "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";
        const string MediumOnePng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADIklEQVR4Xu2WS0tUYRjH/+cyl844qUFifYGK7EabCAI37YJ2tok2QkVQJBJUVIuEFMIExUxRrMhNi75EtGmVigu76KjTFcFGZ8aZc3vjeY9nmHHOiIFZ2vPbODjvzLz/y/NwAIZhGIZhGIZhGIZhGIZhGIZhmP8EZTvr7HxwW9TU7MTrN2/xdORVoFZ9OxrQdrdFqKqKTDaD6Zm5NSWq282Atjstom73LiQ/f0Uy+U3Ks20H58+dFUFat2wD+rvbRD5nQlEU6CEdjuNiKjGLhVQKs8kv0HUN0WgE2WwO0UgEOTMfmPU/YcDQ4w7RfOVm2Yz2dd0X4bAOqrOmqsgu56Co3jESX19fh3ejE1BUr8j5vIlIJCwT13Udlu3AMKL4mVqqWPS/tgRpTulW33/M40jDPqiqJi8ZCmnI5U04tgsSX1UVw4ePCfmeaVkycdO0kFvOQ9VUecaruQvXdWXiubyXNjVgcSktzautrUYmk8Xgs5clmje1AT0P7wmq6/z8AozoDszMJaV4wzDksrItG+SKaZpeoqYF4XqjG42E4QohRRZjmnbBBM8kE6qqyLMkmIjHYxUbsOEGDPd1iOK6Fs8psXdPHcbGJ2VK8SoD4xPv5f8pWaq67TjeZYVAKBySlfdNIOiMb4LruLIFPv579NenpjpeeL06ffm7Fa1Zg6HeduFXlfDr6s9qLGZgbGISi6n02jVVgHjMKDGAkCYIL3kygQygBhDFLbAtR35/Z89QiY4b1y+KdDqzYpiC3oEXFXWuqwG+YFoyNKskXtN0TCc+BdZUXrSoqsU1JZOopr71tLToe/3PFNJTlIIJRPuj/t8Kq29wZF3nAw+dPnVCNDWdKYgdHZ+EtbKAgmoqGxuQEiUkaxuwrFRNA6VE80ojQ3Q/eb6uS28kZQ041rBfHD56EFMJ7wmKtutqdE0rzKplWrKmQeghrWBCe2dpglRTL3WB3oHNF+5T5vjxQwfkxRobT8rt6htAlbZte2WuypcVNaCrd3jTE/wjkAmtV5vFrdZLJY+P1y5fCHycZBiGYRiGYRiGYRiGYRiGYRiGYbYAvwCTZHwq2qGh7gAAAABJRU5ErkJggg==";
        const string LargeOnePng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAC1UlEQVR4Xu3WW0tUURQH8P85Z8+5maHZh+ihoAjpoaf6Gj0aRUEQSFBCvWQXFIkcKjSlMHztcwRBWCI5qVm9VDijhs7Muex9dqytM4y38GEws/WDgdFhDnv911pbAcYYY4wxxhhjjDHGGGOMMfZ/sA56mc/zvdrzXExOfUL/45Et9R7IAIYH72qVaRxuPQSdZZj48BGWbUEIBw8GhjbULP7VCcj339GWbUNrDWu9pI72NqhMIcs0pgtzoM9zwjHF72TfBTD69KHuunrTnHg436uVzOD7LhzbRjWOEfgegiCA6+ZM8e8mpmBZFpIkxfcfC6bj9NlmKsuQVOSW3+8czR4buNejCzNz6Dx9AoHvr3UvJ0yRs3NfoaEhUwkNIEkS0+UwDEwwqZQmAHq5roCUayFQGHGSIooieL4HCjPLMuSHxup1/7UABvtua+ocFfr5yzesrJRxtKMdnutCKQnHcSCEQLlSRUsYmC5TCKXSMqSUyJkCNXzPRaa1KUymCn7gmgDo51oY9J7CaSy8pukrMHC/R09OTePl+GtrbLhPR3FiumTbNuI4ge97KMzM4+dCyXQolQrVSgwpVf1QlWoExxGoRr9A60sF03cpBHoOLX2apCaEzRovuVvdl2lgMJAf3bHRTZkAupBETqBYXMJCsYQznScxMztfH1caw83dohGudahYWjRFKanQcaQNtm2tBxCZAIjruiYEmoxHT1405dxk1w+ibpbLkTl0TgjTpTD08X6yYLpCY1apROaJ5uZd75ZUam2XtxlX27HN86hrN65f0qurZfOnSjS5yD/ZNoDaPw+UeBiGePN2AtC6vnd0wdR2rlYE7d3i0rLZx9aWcEMA9N380Ktdh72XNhzq1PFj+vy5s/XRjOPYFEJFNQbQePHQKDfu2JWLF/SzkfF9Wex2thy0+1qXbrw96QKiEW/m3jHGGGOMMcYYY4wxxhhjjDG2934DmhCG5Q/DN0sAAAAASUVORK5CYII=";
    }
}
