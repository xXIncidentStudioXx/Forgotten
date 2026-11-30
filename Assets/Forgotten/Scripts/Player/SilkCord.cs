using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Crude silk string and rope (2026-11-07 21:26, user: "Ok lets make crude silk rope and crude silk string from it all lengths as well"):
    /// the six cords - Short String, String, Long String, Short Rope, Rope, Long Rope - twisted from Spider Silk instead of rope fiber. Not new
    /// kinds: the same items with their silk kept in their uses (Bit), so they go wherever a cord of their length goes (a box's rope, a belt, a
    /// rig's string, a tool's lashing) - and, being silk, bring half again what fiber does to a tool made with them (Durability.Part). They
    /// don't stack with fiber ones (ItemStack.Same: uses), and look apart (Durability.LookOf: LookId).
    /// <list type="bullet">
    /// <item>Made as the fiber ones are (Inventory.Made): one Spider Silk twisted into a Short Crude Silk String, two into a Short Crude Silk
    /// Rope; four of a length (all silk) into the next; cut back down with a knife or a large flint; a short silk rope untwisted back into its two
    /// silk. Four of a length mixed silk and fiber make nothing.</item>
    /// <item>Named "Short Crude Silk String" ... "Long Crude Silk Rope" (Name).</item>
    /// <item>Their models and pictures the fiber ones' recoloured to the silk's grey-white (Silken, Mats): each pixel's brightness against the
    /// picture's own mean, laid on the silk's colour, so their twists and shading carry over.</item>
    /// </list>
    /// </summary>
    public static class SilkCord
    {
        /// <summary>The bit in a cord's uses that says it's silk.</summary>
        public const byte Bit = 1;
        /// <summary>What Durability.LookOf gives a silk cord, so its look (dropped, held) is its own.</summary>
        public const int LookId = 900;
        static readonly Color Silk = new Color(0.72f, 0.71f, 0.67f);

        static readonly Dictionary<Texture, Texture2D> silkened = new Dictionary<Texture, Texture2D>();
        static readonly Dictionary<Material, Material> mats = new Dictionary<Material, Material>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (Application.isPlaying)
            {
                foreach (var t in silkened.Values) if (t != null) Object.Destroy(t);
                foreach (var m in mats.Values) if (m != null) Object.Destroy(m);
            }
            silkened.Clear(); mats.Clear();
        }

        /// <summary>Is this one of the six cords (string or rope, any length) - or the fabric (since 2026-11-08 03:13, user: "and make crude silk
        /// fabric as well": Crude Silk Fabric is the Crude Fiber Fabric with the silk bit, so it goes wherever that does - a backpack's cloth)?</summary>
        public static bool IsCord(ItemKind k) => k == ItemKind.ShortString || k == ItemKind.String || k == ItemKind.LongString
                                                 || k == ItemKind.ShortRope || k == ItemKind.Rope || k == ItemKind.LongRope || k == ItemKind.WovenFabric;
        /// <summary>Is it a silk one?</summary>
        public static bool Is(ItemStack s) => !s.IsEmpty && IsCord(s.kind) && (s.uses & Bit) != 0;
        /// <summary>n of this cord, of silk.</summary>
        public static ItemStack Of(ItemKind k, int n) { var s = ItemStack.Of(k, n); s.uses = Bit; return s; }
        /// <summary>n of this cord, of what `from` is (silk if it's silk).</summary>
        public static ItemStack Like(ItemStack from, ItemKind k, int n) => Is(from) ? Of(k, n) : ItemStack.Of(k, n);
        /// <summary>The same cord, of fiber (to find its plain look, picture, part).</summary>
        public static ItemStack Plain(ItemStack s) { var p = s; p.uses = (byte)(p.uses & ~Bit); return p; }
        /// <summary>Are the first n places all silk, or all not? (four of a length mixed make nothing)</summary>
        public static bool AllAlike(ItemStack[] grid, int[] on, int n)
        {
            bool first = Is(grid[on[0]]);
            for (int k = 1; k < n; k++) if (Is(grid[on[k]]) != first) return false;
            return true;
        }

        public static string Name(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.ShortString: return "Short Crude Silk String";
                case ItemKind.String: return "Crude Silk String";
                case ItemKind.LongString: return "Long Crude Silk String";
                case ItemKind.ShortRope: return "Short Crude Silk Rope";
                case ItemKind.Rope: return "Crude Silk Rope";
                case ItemKind.LongRope: return "Long Crude Silk Rope";
                case ItemKind.WovenFabric: return "Crude Silk Fabric";   // (spider silk woven into Crude Silk Fabric - 2026-11-08 03:13, user: "and make crude silk fabric as well")
            }
            return "Crude Silk";
        }

        /// <summary>A line about it, for its lore (ItemLore).</summary>
        public static string Lore(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.ShortString: return "A single twist of spider silk. Finer than fiber, and it does not want to let go.";
                case ItemKind.String: return "Silk strings twisted together. Pale, thin, and stronger than it looks.";
                case ItemKind.LongString: return "A long hank of silk string. It is cold to the touch.";
                case ItemKind.ShortRope: return "Spider silk braided into a short rope.";
                case ItemKind.Rope: return "A coil of silk rope. It holds better than fiber ever could.";
                case ItemKind.LongRope: return "A long silk rope, coiled. Something made this to hang by.";
                case ItemKind.WovenFabric: return "Spider silk woven into a pale cloth. It clings to your fingers.";
            }
            return "";
        }

        /// <summary>A picture for it: the silk one's if it's silk, the picture as it is if not.</summary>
        public static Texture Over(ItemStack s, Texture tex) => tex != null && Is(s) ? Silken(tex) : tex;

        /// <summary>A fiber cord's picture recoloured to silk (cached by its picture).</summary>
        public static Texture2D Silken(Texture src)
        {
            if (src == null) return null;
            if (silkened.TryGetValue(src, out var done) && done != null) return done;
            int w = src.width, h = src.height;
            Color32[] px;
            var s2 = src as Texture2D;
            if (s2 != null && s2.isReadable) px = s2.GetPixels32();
            else
            {
                // (not readable: drawn onto a target and read back)
                var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(src, rt);
                var was = RenderTexture.active;
                RenderTexture.active = rt;
                var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0); tmp.Apply();
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                px = tmp.GetPixels32();
                Object.Destroy(tmp);
            }
            double sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i++) if (px[i].a > 8) { sum += Lum(px[i]); n++; }
            float mean = n > 0 ? Mathf.Max(0.05f, (float)(sum / n)) : 0.5f;
            var outPx = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var p = px[i];
                if (p.a == 0) { outPx[i] = p; continue; }
                float l = Mathf.Clamp(1f + (Lum(p) / mean - 1f) * 0.65f, 0.55f, 1.3f);   // (its shading, a little softened)
                var c = Silk * l;
                outPx[i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), p.a);
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = src.name + " (Silk)", filterMode = src.filterMode, wrapMode = src.wrapMode };
            t.SetPixels32(outPx); t.Apply();
            silkened[src] = t;
            return t;
        }
        static float Lum(Color32 p) => (0.299f * p.r + 0.587f * p.g + 0.114f * p.b) / 255f;

        /// <summary>A fiber cord's materials with their pictures recoloured to silk (cached by material).</summary>
        public static Material[] Mats(Material[] src)
        {
            if (src == null) return null;
            var o = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var m = src[i];
                if (m == null) continue;
                if (!mats.TryGetValue(m, out var sm) || sm == null)
                {
                    sm = new Material(m) { name = m.name + " (Silk)" };
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                    var st = Silken(tex);
                    if (st != null)
                    {
                        if (sm.HasProperty("_BaseMap")) sm.SetTexture("_BaseMap", st);
                        sm.mainTexture = st;
                    }
                    mats[m] = sm;
                }
                o[i] = sm;
            }
            return o;
        }
    }
}
