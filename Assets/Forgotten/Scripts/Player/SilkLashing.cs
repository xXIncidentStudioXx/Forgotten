using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Silk lashing (2026-11-13, user: "Lets make it so silk rope able to be use for tools"; chose: show silk lashing on tools, and longer silk
    /// ropes too). A tool lashed with silk - the Flint Axe, the Wooden Shovel, the Iron Scrap Pickaxe, Axe and Shovel made with any crude silk
    /// cord in the Short Rope's place (Inventory.Made) - keeps it in its uses (Bit, above the head's times, the handle and the shovel's birch
    /// blade), so it's saved as they are. Its lashing then shows grey-white, as the silk cords themselves do (SilkCord):
    /// <list type="bullet">
    /// <item>its model (dropped, held): the sheet's rope tile (the bottom-left 32 x 32 - tile 2) recoloured to silk (Sheet, Mats), each pixel's
    /// brightness against the tile's mean laid on the silk's colour as SilkCord.Silken does;</item>
    /// <item>its pictures (icon, laid): the pixels that show its rope (Mask - baked by Claude's silklash/bake.py and exact.py from each picture)
    /// recoloured the same way (Over).</item>
    /// </list>
    /// Its name gains "(Silk Lashed)" (Inventory: ItemStack.Name), and Durability.LookOf gives it its own look (+ 8).
    /// </summary>
    public static class SilkLashing
    {
        /// <summary>The bit in a tool's uses that says its lashing is silk.</summary>
        public const int Bit = 0x80;
        static readonly Color Silk = new Color(0.72f, 0.71f, 0.67f);

        /// <summary>The tools a rope lashes.</summary>
        public static bool Lashed(ItemKind k) => k == ItemKind.FlintAxe || k == ItemKind.StoneHammer || k == ItemKind.WoodenTongs || k == ItemKind.Shovel || k == ItemKind.ScrapPickaxe || k == ItemKind.ScrapAxe || k == ItemKind.ScrapShovel;
        /// <summary>Is it one of them, lashed with silk?</summary>
        public static bool Is(ItemStack s) => !s.IsEmpty && Lashed(s.kind) && (s.uses & Bit) != 0;
        /// <summary>The same tool lashed with fiber (to find its plain look and pictures).</summary>
        public static ItemStack Plain(ItemStack s) { var p = s; p.uses = (byte)(p.uses & ~Bit); return p; }
        /// <summary>Any crude silk cord - string or rope, any length: each lashes a tool as a Short Rope does (chose "longer silk ropes too").</summary>
        public static bool Cord(ItemStack s) => SilkCord.Is(s) && s.kind != ItemKind.WovenFabric;

        static readonly Dictionary<Texture, Texture2D> sheets = new Dictionary<Texture, Texture2D>(), pictures = new Dictionary<Texture, Texture2D>();
        static readonly Dictionary<Material, Material> mats = new Dictionary<Material, Material>();
        static readonly Dictionary<string, bool[]> masks = new Dictionary<string, bool[]>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (Application.isPlaying)
            {
                foreach (var t in sheets.Values) if (t != null) Object.Destroy(t);
                foreach (var t in pictures.Values) if (t != null) Object.Destroy(t);
                foreach (var m in mats.Values) if (m != null) Object.Destroy(m);
            }
            sheets.Clear(); pictures.Clear(); mats.Clear(); masks.Clear();
        }

        /// <summary>A tool's sheet with its rope tile in silk (cached by sheet).</summary>
        public static Texture2D Sheet(Texture src)
        {
            if (src == null) return null;
            if (sheets.TryGetValue(src, out var done) && done != null) return done;
            var px = Read(src);
            if (px == null) return src as Texture2D;
            int w = src.width, h = src.height, tw = w / 2, th = h / 2;
            var mark = new bool[px.Length];
            for (int y = 0; y < th; y++) for (int x = 0; x < tw; x++) mark[y * w + x] = true;   // (tile 2: UVs 0 - 32 both ways, the bottom-left quarter)
            var t = Recolour(px, mark, w, h, src);
            t.name = src.name + " (Silk Lashed)";
            sheets[src] = t;
            return t;
        }

        /// <summary>A tool's materials with their sheets' rope in silk (cached by material).</summary>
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
                    sm = new Material(m) { name = m.name + " (Silk Lashed)" };
                    var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.mainTexture;
                    var silk = Sheet(tex);
                    if (silk != null) { if (sm.HasProperty("_BaseMap")) sm.SetTexture("_BaseMap", silk); sm.mainTexture = silk; }
                    mats[m] = sm;
                }
                o[i] = sm;
            }
            return o;
        }

        /// <summary>Its picture (laid: the one over its slots) with its rope in silk, if it's silk lashed; else the picture as it is.</summary>
        public static Texture Over(ItemStack s, Texture pic, bool laid)
        {
            if (pic == null || !Is(s)) return pic;
            if (pictures.TryGetValue(pic, out var done) && done != null) return done;
            var mask = Mask(Key(s, laid), pic.width, pic.height);
            var px = mask != null ? Read(pic) : null;
            if (px == null) return pic;
            var t = Recolour(px, mask, pic.width, pic.height, pic);
            t.name = pic.name + " (Silk Lashed)";
            pictures[pic] = t;
            return t;
        }

        static string Key(ItemStack s, bool laid)
        {
            int h = Durability.Handle(s);
            string nm = s.kind == ItemKind.FlintAxe ? "axe" : s.kind == ItemKind.StoneHammer ? "hammer" : s.kind == ItemKind.WoodenTongs ? "tongs" : s.kind == ItemKind.ScrapPickaxe ? "pick" : s.kind == ItemKind.ScrapAxe ? "saxe" : s.kind == ItemKind.ScrapShovel ? "sshovel" : "shovel";
            int v = s.kind == ItemKind.Shovel ? (h == 3 ? 6 + (Durability.BirchBladed(s) ? 1 : 0) : Mathf.Clamp(h, 0, 2) + (Durability.BirchBladed(s) ? 3 : 0)) : h;   // (the shovel's looks: ShovelModel.Look)
            return nm + v + (laid ? "l" : "i");
        }

        static bool[] Mask(string key, int w, int h)
        {
            if (masks.TryGetValue(key, out var m)) return m != null && m.Length == w * h ? m : null;
            m = null;
            if (MaskPng.TryGetValue(key, out var png))
            {
                var t = ModelKit.LoadPng("Silk Lashing Mask " + key, png);
                if (t != null)
                {
                    if (t.width == w && t.height == h)
                    {
                        var p = t.GetPixels32(); m = new bool[p.Length];
                        for (int i = 0; i < p.Length; i++) m[i] = p[i].a > 127;
                    }
                    Object.Destroy(t);
                }
            }
            masks[key] = m;
            return m;
        }

        static Color32[] Read(Texture src)
        {
            int w = src.width, h = src.height;
            var s2 = src as Texture2D;
            if (s2 != null && s2.isReadable) return s2.GetPixels32();
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(src, rt);
            var was = RenderTexture.active;
            RenderTexture.active = rt;
            var tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, w, h), 0, 0); tmp.Apply();
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32();
            Object.Destroy(tmp);
            return px;
        }

        static Texture2D Recolour(Color32[] px, bool[] mark, int w, int h, Texture like)
        {
            double sum = 0; int n = 0;
            for (int i = 0; i < px.Length; i++) if (mark[i] && px[i].a > 8) { sum += Lum(px[i]); n++; }
            float mean = n > 0 ? Mathf.Max(0.05f, (float)(sum / n)) : 0.5f;
            var o = (Color32[])px.Clone();
            for (int i = 0; i < o.Length; i++)
            {
                if (!mark[i] || o[i].a == 0) continue;
                float l = Mathf.Clamp(1f + (Lum(o[i]) / mean - 1f) * 0.65f, 0.55f, 1.3f);   // (its shading, a little softened - as SilkCord.Silken)
                var c = Silk * l;
                o[i] = new Color32((byte)(Mathf.Clamp01(c.r) * 255f), (byte)(Mathf.Clamp01(c.g) * 255f), (byte)(Mathf.Clamp01(c.b) * 255f), o[i].a);
            }
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = like.filterMode, wrapMode = like.wrapMode };
            t.SetPixels32(o); t.Apply();
            return t;
        }
        static float Lum(Color32 p) => (0.299f * p.r + 0.587f * p.g + 0.114f * p.b) / 255f;

        // (which pixels of each stored picture are rope: "axe", "pick", "saxe", "sshovel" + the handle 0 - 3, "shovel" + its look 0 - 7; then
        // i the icon, l the laid picture - white where rope)
        static readonly Dictionary<string, string> MaskPng = new Dictionary<string, string>
        {
            // (the Wooden Tongs' - 2026-11-17 21:02: Claude's tongs3/make.py)
            { "tongs0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZElEQVR42u3XsQ3AIAwEwGBl/5WdMlIaIsr3XUdB8cZYcF0AAAAAAMyxwvL0J1vvslZI6D7dXGGnvzbr6AKMngF9mnl8B9T0Lq/QkL+HoSugAAqgAKPdHn25v0EAAAAAAADg9QBc1AscopJOFwAAAABJRU5ErkJggg==" },
            { "tongs0l", "iVBORw0KGgoAAAANSUhEUgAAAEAAAADACAYAAAC02WUGAAAA7ElEQVR42u3WQRaCMAwFwKav979y3LoTgQINM3upxN/4WwMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgNZayysPG5VfboteJAW7BxsHD4nJXzT+fG5UScBlV6w//E7n7M/0BRZbzjx/FI12bt0Hverf2x0J+J56vnEASyahT+oMJQfQDKBgCsYbNn2FHvArkbk3pWOhlzy9BK2yBKdW4Th5B8SD9khcnYBQhVVhVVgVVoVVYVVYFVaFVWFVWBVWhVVhVVgVrpqAUkOIxRde3P2AfOqLXXlQrnyFxqq/HAAAB30A5rwrXmPaAgAAAAAASUVORK5CYII=" },
            { "tongs1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZElEQVR42u3XsQ3AIAwEwGBl/5WdMlIaIsr3XUdB8cZYcF0AAAAAAMyxwvL0J1vvslZI6D7dXGGnvzbr6AKMngF9mnl8B9T0Lq/QkL+HoSugAAqgAKPdHn25v0EAAAAAAADg9QBc1AscopJOFwAAAABJRU5ErkJggg==" },
            { "tongs1l", "iVBORw0KGgoAAAANSUhEUgAAAEAAAADACAYAAAC02WUGAAAA7ElEQVR42u3WQRaCMAwFwKav979y3LoTgQINM3upxN/4WwMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgNZayysPG5VfboteJAW7BxsHD4nJXzT+fG5UScBlV6w//E7n7M/0BRZbzjx/FI12bt0Hverf2x0J+J56vnEASyahT+oMJQfQDKBgCsYbNn2FHvArkbk3pWOhlzy9BK2yBKdW4Th5B8SD9khcnYBQhVVhVVgVVoVVYVVYFVaFVWFVWBVWhVVhVVgVrpqAUkOIxRde3P2AfOqLXXlQrnyFxqq/HAAAB30A5rwrXmPaAgAAAAAASUVORK5CYII=" },
            { "tongs2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZElEQVR42u3XsQ3AIAwEwGBl/5WdMlIaIsr3XUdB8cZYcF0AAAAAAMyxwvL0J1vvslZI6D7dXGGnvzbr6AKMngF9mnl8B9T0Lq/QkL+HoSugAAqgAKPdHn25v0EAAAAAAADg9QBc1AscopJOFwAAAABJRU5ErkJggg==" },
            { "tongs2l", "iVBORw0KGgoAAAANSUhEUgAAAEAAAADACAYAAAC02WUGAAAA7ElEQVR42u3WQRaCMAwFwKav979y3LoTgQINM3upxN/4WwMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgNZayysPG5VfboteJAW7BxsHD4nJXzT+fG5UScBlV6w//E7n7M/0BRZbzjx/FI12bt0Hverf2x0J+J56vnEASyahT+oMJQfQDKBgCsYbNn2FHvArkbk3pWOhlzy9BK2yBKdW4Th5B8SD9khcnYBQhVVhVVgVVoVVYVVYFVaFVWFVWBVWhVVhVVgVrpqAUkOIxRde3P2AfOqLXXlQrnyFxqq/HAAAB30A5rwrXmPaAgAAAAAASUVORK5CYII=" },
            { "tongs3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZElEQVR42u3XsQ3AIAwEwGBl/5WdMlIaIsr3XUdB8cZYcF0AAAAAAMyxwvL0J1vvslZI6D7dXGGnvzbr6AKMngF9mnl8B9T0Lq/QkL+HoSugAAqgAKPdHn25v0EAAAAAAADg9QBc1AscopJOFwAAAABJRU5ErkJggg==" },
            { "tongs3l", "iVBORw0KGgoAAAANSUhEUgAAAEAAAADACAYAAAC02WUGAAAA7ElEQVR42u3WQRaCMAwFwKav979y3LoTgQINM3upxN/4WwMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAgNZayysPG5VfboteJAW7BxsHD4nJXzT+fG5UScBlV6w//E7n7M/0BRZbzjx/FI12bt0Hverf2x0J+J56vnEASyahT+oMJQfQDKBgCsYbNn2FHvArkbk3pWOhlzy9BK2yBKdW4Th5B8SD9khcnYBQhVVhVVgVVoVVYVVYFVaFVWFVWBVWhVVhVVgVrpqAUkOIxRde3P2AfOqLXXlQrnyFxqq/HAAAB30A5rwrXmPaAgAAAAAASUVORK5CYII=" },
            // (the Stone Hammer's - 2026-11-17 19:17: Claude's hammer3/make.py)
            { "hammer0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAd0lEQVR42u3WQQ6AIAwEQGv4/5frG1BEoTN3TViWpscBAAAAAEAdceObHPCP32gdBy3XgJzUqE+d1WdAq1j7NxuQnoAA1mrBOWCKx8q7QHTcYnTcfuywCG2x6c2eARYhAQhg/QCyegBPB1l4AuwlRQAAAAAAwB4uJ18KKWQFWV4AAAAASUVORK5CYII=" },
            { "hammer0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABEUlEQVR42u3cSw6DMAxAQRtx/yubDUKcIB9nRuq+kIdJF00EAAAAAH/1fhBBL9lgUUZdWzW6b5+72aKP/A4tIrhM9q1DFMDkBSoBiEAAh+/CSwCmQPkZuP5NzgELmAIwdtMrAAF4ygQgAgGIQAAiEIAIBIAATAEBnBFBCUAEJQAEgAAQAAJAAAgAASAABIAAEAACQAAIAAEgAASAABAAAkAACAABIAAEgAAQAAIgHBcf/p0sgHAgtFeAk0EEIAIB4MmZsh9IAZx5rLwJsHkE9goAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALCsB6M5Gmsd3pIcAAAAAElFTkSuQmCC" },
            { "hammer1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAd0lEQVR42u3WQQ6AIAwEQGv4/5frG1BEoTN3TViWpscBAAAAAEAdceObHPCP32gdBy3XgJzUqE+d1WdAq1j7NxuQnoAA1mrBOWCKx8q7QHTcYnTcfuywCG2x6c2eARYhAQhg/QCyegBPB1l4AuwlRQAAAAAAwB4uJ18KKWQFWV4AAAAASUVORK5CYII=" },
            { "hammer1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABEUlEQVR42u3cSw6DMAxAQRtx/yubDUKcIB9nRuq+kIdJF00EAAAAAH/1fhBBL9lgUUZdWzW6b5+72aKP/A4tIrhM9q1DFMDkBSoBiEAAh+/CSwCmQPkZuP5NzgELmAIwdtMrAAF4ygQgAgGIQAAiEIAIBIAATAEBnBFBCUAEJQAEgAAQAAJAAAgAASAABIAAEAACQAAIAAEgAASAABAAAkAACAABIAAEgAAQAAIgHBcf/p0sgHAgtFeAk0EEIAIB4MmZsh9IAZx5rLwJsHkE9goAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALCsB6M5Gmsd3pIcAAAAAElFTkSuQmCC" },
            { "hammer2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAd0lEQVR42u3WQQ6AIAwEQGv4/5frG1BEoTN3TViWpscBAAAAAEAdceObHPCP32gdBy3XgJzUqE+d1WdAq1j7NxuQnoAA1mrBOWCKx8q7QHTcYnTcfuywCG2x6c2eARYhAQhg/QCyegBPB1l4AuwlRQAAAAAAwB4uJ18KKWQFWV4AAAAASUVORK5CYII=" },
            { "hammer2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABEUlEQVR42u3cSw6DMAxAQRtx/yubDUKcIB9nRuq+kIdJF00EAAAAAH/1fhBBL9lgUUZdWzW6b5+72aKP/A4tIrhM9q1DFMDkBSoBiEAAh+/CSwCmQPkZuP5NzgELmAIwdtMrAAF4ygQgAgGIQAAiEIAIBIAATAEBnBFBCUAEJQAEgAAQAAJAAAgAASAABIAAEAACQAAIAAEgAASAABAAAkAACAABIAAEgAAQAAIgHBcf/p0sgHAgtFeAk0EEIAIB4MmZsh9IAZx5rLwJsHkE9goAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALCsB6M5Gmsd3pIcAAAAAElFTkSuQmCC" },
            { "hammer3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAeUlEQVR42u3YMQ7AIAgFUDC9/5Xt0qmTTXUQ30s8AD9C0AgAAAAAABjRn7O1a7DQsnJi4bljAG1yS2zfAqWv++obsGWALQ4ngAWTvFfbA74E1CssQvkqJM2AwsuQISgAAZz1+hsJ4O8gSy0QtX59hCACAAAAAABquAE8jA0lUKtpowAAAABJRU5ErkJggg==" },
            { "hammer3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABG0lEQVR42u3dQQ6EIAxAUWq4/5XrxhgvIGL7XjL7Eb6As3DGAAAAAOAprw8iqCUKTMqqa8tC43abxSZ95XcoEcFhZf91iAL4eIJSACIQwOan8BSZM4CVpsBjYL50rdn5sTrccb3H1BbgEGjrEoAIBCACAYhAACIQAAKwCghABKPHz8IVtwAROAMgAASAABAAAkAACAABIAAEgAAQAAJAAAJAAAgAASAABIAAEAACQAAIAAEgAARATdMQjNbvKZhe02oLcMcJQAQCEIFDIP1CC+/u772KRJM/cLA9AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADA9k7zeRlwKRo0/wAAAABJRU5ErkJggg==" },
            { "axe0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAhElEQVR42u3WOw6AIAwAUEq4/5Vxc9IoylJ4b4ekpR9KAQAAAICtxJdDvfd+XhARmRPQ3ga6XQWMBp+1Euqsi7JWSxsJIiJitbaoM185Y3JqKdbg8AteDbysq7E99Xj2PT/cAn8DzpawNq2Xdv8HLGWHLzAq4GYGKH9JAAAAAAAAABZ0AJZ0PAxSz+wzAAAAAElFTkSuQmCC" },
            { "axe0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABH0lEQVR42u3cSQ6DMAwFUBv1/leGDewKUgsJGd47QJHiDxnUOAIAAACgI+vOSPxuMQRzy5Jv5elDM7PUs57+7dF9ahW95nQgBJNPAdYDjQegRoGEoPEvgBAMFIB/t2EKZA1gPTDCNvDuIF+t2p8qoJ1BpXOAo2CZma29fULgJJAoeBDkLfMFQAAQANOBAAiBAAjBjLsA+31/CIk3TgzpIABXIVBcAAAAAAAAAAAAAAAAAIgm7wbGi5dO3T+Mvq6Ha/I4cAAUd5IAKHRoEYMmUWgShUWgsGkSpbiaRGkSBQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAfLEBC8RsJ4WvtLoAAAAASUVORK5CYII=" },
            { "axe1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAfElEQVR42u3WMQ6AIAwFUCDc/8p1cyAOYnSofW+XpPVD2xoAAAAAlNKffBQRcR7Qe8/cgHm30HIJ2C0+axLGWwdlTcusFvnPEpC1gaM1Y3D7D149eFlH41wLW5uQfc5vX4G/F7y1CNkDqqq4D1A1AUP8vQEAAAAAAABAAQfUCDQMFbjPBAAAAABJRU5ErkJggg==" },
            { "axe1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABG0lEQVR42u3cSQ7CMBAEwDbi/1+GC8cIKQFPvFQ9IJHsdryAJwEAAACYyOtDS5z30AR7az1H5eELW2s939Xj+St7VnR69XQgBANPARUhsR4YfA0gBBaBQrBSAK5uw3SQbWB8BRbYBv7ayN9W7f/qQDuDonOAkUecEDgJpHcAjDJfACEwBQiBNYAQCIAQCIAQZKOfg+33HQTlrhNDJghA9T+FAAAAAAAAAAAAAAAAACDuBmbmWoDuH2au6+GKPC4cAJ27SQB0dJSIQZEoFInCIlDYFInSuYpEKRIFAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAceAMu5GwpCbbETAAAAABJRU5ErkJggg==" },
            { "axe2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAfElEQVR42u3WMQ6AIAwFUCDc/8p1cyAOYnSofW+XpPVD2xoAAAAAlNKffBQRcR7Qe8/cgHm30HIJ2C0+axLGWwdlTcusFvnPEpC1gaM1Y3D7D149eFlH41wLW5uQfc5vX4G/F7y1CNkDqqq4D1A1AUP8vQEAAAAAAABAAQfUCDQMFbjPBAAAAABJRU5ErkJggg==" },
            { "axe2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABHElEQVR42u3cSQ7CMBAEwDbi/1+GC+KUSyLNyEvVA4jk6eBF8SQAAAAAC/n8GIn7XobgbKPyrbx84Bij8lkVv7+zd0fRu6cDIZh4CugIifXA5GsAIbAI/BeoslBC0LQGeDrQCmQbGFPBRruAWQtoZ9B4DjDzGycETgKpDoC3zD+AEJgChMAaQAgEQAgEQAjiIMh+/8QPQlJwSKSwiweg+0shAAAAAAAAAAAAAAAAAIi7gVm5lZz7h1nrergmjxsHQHEPCYBCR4sYNIlCkygsAoVNkyjF1SRKkyhsEwEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAuPAFcE1wJoJZzvcAAAAASUVORK5CYII=" },
            { "axe3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAhklEQVR42u3WMQ7EIAwEQIzy/y+TNk1OnKAI9kydIHnBhtYAAAAAgEpi5qMxxnhdICJSBvCr6ExB9F0L/RvYV1xZCtlyAlaLPzG83oq7liboY/Cd2joxc4xnJvzzv5NuhJ71elt6B5y6m4bg7gCy7366V50W2BFAtadw+RYAAAAAAAAAargBpBI0CWqqwFkAAAAASUVORK5CYII=" },
            { "axe3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABGElEQVR42u3cQQ7DIAwEQFP1/192Lr3mEKkQg2ce0Eh4YyhqHQEAAACwkfyxEs99LEFvY+ZbefvQMcasZ/37s3WAzdqxrcAWIATVA7CiQEJQvAMIQQ3fNxc6M9OhrfkZYPZbqgss6ADVC6jTLLwHqPzGCcGCLcAiOwPQPQC6gA4gBLYAIXAGEAIBEIJwEeS7fsMfhMSESyLF3TwAdyFQWAAAAAAAAAAAAAAAAADCOPno8u9ghT00AAp7cAAUt1EAFDuMiMGQKAyJIswImnseELSD7wEU15AoAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAADgaBe+q3QfH2pQ5gAAAABJRU5ErkJggg==" },
            { "pick0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAq0lEQVR42u3YQRLCIAwFUJL73xk3HVfVsSNUIu/tuoMPgdDW2FusPsDee38ONmL4eLPK5M++/z6AsxUfHUIuX6OTQ1g+gNkhRCvk1aS/ORxLBfDJ6l8NIysG8G6SV0uj5A4YWRZZPYA46GmP3TCjWeKXp/psuXsIuftOyN3LIVdsbO4MIVZf/dl3fOzw4CnZCt8VRFZ78Gz1R0ifv1DHCAAAAAAAAAAAAAU9AN4TWAxv7WCcAAAAAElFTkSuQmCC" },
            { "pick0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABgElEQVR42u3cUQrCMBAE0I14/yvrj0gFRYupmJ33DlCwM9Y2zVoFAAAAAAAAAAAAAAAAq7vcOBNKoARKoARKoARKoARK0LoEo1tY9w82xvj34yrA5HAePtjkoLqW4OTSPK90ChAUQJcSnKr63rwpQXABlEABpgX07hgrl6B9Ab4JaM+N5qolOFflLOh88viWtvI3Ei/tz4owI/gV1weW/QnYnuy9J34bdvp6//Bbf0wpXQFwExhzGV343cAoj3yRwbctwC9K0OltYMsCHFGCbvsA2hcg+dleASaUoHvwMQXYU4KU0OMK8K4EicHHFSBhgycAAAAAAABQ/keobAs3Gq4A6X8PowDBwStAePCVuiXsqNBX3V4WMRfwaThJwUeOhr0Ka2/wRsMabAFP/LYbDTMeZjRM6EbDBG80TPCR6wDPSmA8rCzyAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAALCcK4tvC71tmdSEAAAAAElFTkSuQmCC" },
            { "pick1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAs0lEQVR42u3YMRKDMAwEQKT//9lpmFSQCRMMUtjt6OzDNmeWhWeL6gMcY4z3YCNOH292mfzW898HsPXGzw4hy+/RySGUD2B2CLE0sjfpXw7HVgF88/aPhpEdA/g0yaNbo+UKOHNbZPcAYqXTrqthRllyF+ja81udAXct3az0ObsjhKz2Tb86hKxYbK4MIaqXmtmHYzzhwtOyCl8VRHa78Dzqj5CeX6QsAQAAAAAAAAAAQFMvcGhYGbRoRMIAAAAASUVORK5CYII=" },
            { "pick1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABjklEQVR42u3dUY6CQBAFwG7i/a+8/piNm2iiEVamX9UBTKQfM8xAQxUAAAAAAAAAAAAAAACs7ufGkRACIRACIRACIRACIRCC0SHoacX6/WPdffbfFYCdi/Pnj+1cqKkh2CYOzUcXaNKUsE066/+zQFNCsFXNvXgTguAACIEA7FagM0w5AvCFELyzB7BqCC5VORs6r6wO0nb+OnFofxSEPQq/4v7AslPAJwf7vtjp+/3tIu8coTQCBB10I8CwkWDlELYlX/bo09b92dNO2/zJvtZoO4DZF5ltGzh7ddHuBWQvKTvpXoDCBwcg4QFPAAAAAAAAoLxHqOJ6A7WGC4CiC4DCC4DCV/QjYUcVfdXHyyL6Al4tTlLhI1vDnhXr3cJrDRvwCHji2a41THuY1jBF1xqm8FrDFD5yH+BRCLSHhd2h8wmYyntVrDNeABAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACgDvh8POXj0QgAAgAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAX3YFEjkjtgOj96sAAAAASUVORK5CYII=" },
            { "pick2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAs0lEQVR42u3YMRKDMAwEQKT//9lpmFSQCRMMUtjt6OzDNmeWhWeL6gMcY4z3YCNOH292mfzW898HsPXGzw4hy+/RySGUD2B2CLE0sjfpXw7HVgF88/aPhpEdA/g0yaNbo+UKOHNbZPcAYqXTrqthRllyF+ja81udAXct3az0ObsjhKz2Tb86hKxYbK4MIaqXmtmHYzzhwtOyCl8VRHa78Dzqj5CeX6QsAQAAAAAAAAAAQFMvcGhYGbRoRMIAAAAASUVORK5CYII=" },
            { "pick2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABwUlEQVR42u3cy07DQBBFwW4r///LsEGRWDjCMBGevlVbJFCYEz8m7lQBAAAAAAAAAAAAAADA7j6++E+IQAQiEIEIRCACEYhgdAQ9bbGeL6y77/57BbB4cb69sMULNTWCY+Kh+d0LNOmUcEx617/6+epz+ZQIjqq5F28T/oYARCCA/16g35xyBDAggivXDbtG8CjGXuGPPQL85TbvbIFTt323PQWsiiB9v78dsu8RpSNA0D/dEWDYkWDnCNtVfPbRp93KZZ922v189rVG29TJvshsO3vZdxdtezf7lrLt8WfvJXTyhz02kQAAAAAAAIAa+z1CZgPD5wgFED48KoDwqWEBhI+LeyRq0aLv+nhZxFzATxcnaeEjR8POFuvqwhsNG/AIeOK73WiY8TCjYRbdaJiFNxpm4ctGkPGw2ADMBFbWV8VafAEgAAQAAEB5dBt3AQAAANgHsA+AABAAAgAAsA/gIhABIAAEAABgH8BFIAJAAAgAASAABIAAEAACQAAIAAEgAASAABAAAkAACAAAAMpgiLsABIAAEAACQAAIAAEgAAAAKJ8GAgAAAPYByqeBAAAAAAAAAAAAAAAAAAAA03wC7SxL3Nl1h8MAAAAASUVORK5CYII=" },
            { "pick3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAo0lEQVR42u3YQQrDMAwEwEr//7N76bE0BOw0G888IKC1ZOS8XtzfGGOs+nanFL8qhEo8+aqqLTpgZqGRHXDUDTMC6pQAvhU7416I6YBV90JcAEcnfzaITgzgV5FnxyKyA2aORKcHUB/25QvWZp54anW34q+e5969G/qpK27kHvCPcahdXn0xd8DVI1E7/w2KeAusHom26wMAAAAAAAAAAABP9QbpOVAZhA2TygAAAABJRU5ErkJggg==" },
            { "pick3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABaElEQVR42u3dUQrCMBAFwLzQ+185fgkiKChFTN/MBYrNNtlss3UMAAAAAAAAAAAAAACAC1hrrbbfPA17dxDEkL8OgCTuT3MgNC4JCAIEgQGrCYJcNXM/O4G7X+NqieH0tHdvEw979e7ZQCGofDaYksHuIJie0u4gSMugfrNef3qdHXOCab3uLv5MSVt31S+N6/vjVH3mgO+4BESSd+LNlAO46QKgNAh2DcTY83fPQFH46V56ovrXnW9E8ac70YwKYPcOIyqA3dvKKAN31xPS/i5AIWk4xQMAAAAAAADD62DG1b4reBjC7lfKAqD8LIEAKD9EIgDKTw5VHAv/JDn71ddHBMCfHf5s+BxMfWvY86C1Pe1VS8C7IDDwegN1CekN1CWkNUyXkNYwrWHDH0oAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAHu5Ae/tA8xELjeAAAAAAElFTkSuQmCC" },
            { "saxe0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAArElEQVR42u3XQRbCIAwFQML974wrXbX6nhoI7cyuO/IpIbTGvUXFRY0xxmuBEalr7JWLP/q+fABHO54ZQi95LieGUDKAmSFEK+6s6H81x/IBfNr5X4PYIoDMIPpOAbwr8tv+sFUAzxCyh6O227HIHpZgckefqa8svkIIffV1tjqEqHQMVlxvUbEXzAwi7vDg2eItkPng2eoxNPtv6GZ9AxMAAAAAAAAAAABc1QPqpVgM7AuC5AAAAABJRU5ErkJggg==" },
            { "saxe0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABmUlEQVR42u3dURKCIBQFUHDa/5bppw+nmpoI9OE7ZwHVeK+IWFQKAAAAAAAAAAAAAJyttdYchX7bVUqgCEkLUGutRoPkI4ASJC+AEmBOgBJ0jZwRbt32w/eM95n1+gow6J59ZkD791SEkyaBUYZjl4RXt2wHu7XWjASTR4DoZ5qRYFIBVpp5K8HASeCogzljaP722bJfDrbsZ2X2kaBGPIj/npW9nyfjaLBd6fps9S9IAUacSb8EKfggBagP70rQU4pPobYdMQZeCn5ej+8J7KhHvRnnANU9uEkg5gBkXRC6CT73SmDNuBbvaWCAApxRAsEHK8BRJRB84ALMKoHQFyrAyCIIfuECeJKnAD+VQOgXLcC3Egg+QQGO/AEJAAAAAAAAAFDsKlr8MsifTSiA0BVA8AogeAUQevGt4OWDz/qN4yp4+wMIXQEErwCCVwChK4DgFcD+AApgfwAFsD+AAtgfAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABYxB360xvwE/J6cwAAAABJRU5ErkJggg==" },
            { "saxe1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAs0lEQVR42u3XQRLCIAwFUML974wrnS5qnVGhSfverjv4lJC0xr1FxkWNMcZrgRFT19gzb37v+/IB7J34zBB6ynu5MISUAawMIVpy7zb9r+KYPoBPJ/9rECUCmBlErxTA0Sa/rQ+lAniGMLs5atWuxexmiSufWM9Y0S8dwLaAZQihn/2cnR1CZGpsznjeImN3tzKIuMPAU2IWmDnwlBqGVv8NXa9feAQGAAAAAAAAAAAADj0ATydcDutxG0kAAAAASUVORK5CYII=" },
            { "saxe1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABtUlEQVR42u3d3RKCIBAGUHB6/1emmy6cptJMcGPPeYBy2M8Ff6JSAAAAAAAAAAAAAOBqrbVmFI5bZgmBICQNQK216gbJO4AQJA+AEGBNgBAc6pwRLt3W7bvH9/T6fAE46Zq9Z4HW3ykIFy0CP7XjkUUxJQzsAHsGe0TxXx2HTtC5A+w90646I3WCTgE4svIWggmmgLMGs0dr3jq27NPBkv3JXvZOUCMO4q9n5dHjydgNlpme8bv7FyQAZ5xJ3xRS4YNMAc+FP6Mo78LUo+AZp4D6D4usUY96BSD5StsisOPAuv3qKiD0GZY1oDX7bdjsnalmfJ/fdBQgAFeEQOGDBWBUCBQ+cADc1BGAIXcO+YMAeJInAF+FQNEnDcBWCBQ+QQBG/oAEAAAAAAAAACh2FZ3IzZ9N5HZTdAFQeAFQeAFQ9OKt4MSFtz+AwusAii4ACi8ACi8Aii4ACi8A9gcQAPsDCID9AQTA/gB4IaPYKxgBQAAQAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACaA9GYrzFEAgAAoAAIAAAAAAAAAAAAAAAAAAAQHh3rFAv876OJ+IAAAAASUVORK5CYII=" },
            { "saxe2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAs0lEQVR42u3XQRLCIAwFUML974wrnS5qnVGhSfverjv4lJC0xr1FxkWNMcZrgRFT19gzb37v+/IB7J34zBB6ynu5MISUAawMIVpy7zb9r+KYPoBPJ/9rECUCmBlErxTA0Sa/rQ+lAniGMLs5atWuxexmiSufWM9Y0S8dwLaAZQihn/2cnR1CZGpsznjeImN3tzKIuMPAU2IWmDnwlBqGVv8NXa9feAQGAAAAAAAAAAAADj0ATydcDutxG0kAAAAASUVORK5CYII=" },
            { "saxe2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAACAElEQVR42u3dQXKDMAxAUSmT+1+Zbll00hSwLdB7607TiX4ccAKNAAAAAAAAAAAAAIDVtm3bPAvHvZ4SgRCaBpCZaTVovgKIoHkAIsAxASI4tHJWOHXbL98jHmfU7xfARefsIwe0f0whLDoI/LQczxyKt4SJK8A3T/aM4f/2d1gJBq8A377SPv3cyIM4K8GgAI4MbdUwRHBhAGdfratO2URQbCdQBPO9o+AGztmDtKNvQx0PDt/xoM/4LelF3gJmv5Js+xZZAfaDz8wcORQDv8lW8BWDmvVRb8djgHSk3TuA16wn1varfYDSr7CugWb3bdjuK1N2/D6/t6MCAayIwOCLBTArAoMvHMCoCAz9RgGM2jTiZgGcicDgHxLAfyIw9IcG8FcEBt8ggJkXkAAAAAAAAAAA4a6i4fJw/2xCAIYuAIMXgMELwNDDt4JvP3j3BzB4K4ChC8DgBWDwAjB0ARi8ANwfQADuDyAA9wcIW8Fu6igAQw/3CkYACAABIAAAAAiXazkLQAAAAAAAYScwbAQhAASAAAAAAMJOoNNABIAAEAAAAGEjCGcBCAABIAAEgAAQAAJAAAgAASAABIAAEAACQAAIAAEgAASAABAAAgAAIFwcirMABCAABIAAEAACQAAIAAEgAAAACN8HcBYAAAAAEDaCwkYQAgAAAAAAoKAf/ylgI9MUOV0AAAAASUVORK5CYII=" },
            { "saxe3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAsklEQVR42u3YQRKDIAwFUMn970w3nS4cp3WqQMD3du7IN0Jw23i2knFRtdb6WWApTdcYmYs/el4+gKM33jKESPlddgwh5R7wq/A794XIHkDrbkjfAWeKvtIRMUsA34q80hHTdMCZgv/phJgxgPJmju00LLkLzDrnp98DMrRujD7ORocQGc70kSGUlef8aQahfRA9QyhPufVNMQrfOeIu80+wdQhh1gcAAAAAAAAAAABW9QLgUlAfwJp1IwAAAABJRU5ErkJggg==" },
            { "saxe3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABsElEQVR42u3cQW7DIBAFUMbK/a9MN11UTSq5icED894BWsn/AzaxaQ0AAAAAAAAAAAAggd57dxXed+wQvhIULUBEhJmgcAGUgKclQQmUQAmUQAlOL6EVHg9/3ieQoAC/R+eogJQg2VPA7KnZE0KSAmRZk5Xg2aPaxe69d8vB4Bkg+0gzEwy4Cfz0os64EZz1P8vNAFeMqDtGpf2CZL8FXB3G2b9XuQTHjuvzOyO7agkeLfFN2n/WaDd2iWaA+DZjNrCOJ98KviKcV2UaEXrFp4JYZV2PiBg90isW4Ji9J2/zpuhTgE0XPwenHcmVyxmV9+LNSje/EXRXEQSf6JWwWSUQeuJ3AkeWQPCLvBR6dQkEv+BbwVnfKVCA5CUQ/GbfBZwtgeA3/zDkVRGE3nzmBQAAAAAAAAC0kieFNodJtmUPiHBKmAIIXgEErwBCVwDBewoYHrzzAYRuBhC8AgheAfYKXugLF8Bo93Ww4O0DCN0SIHjnAwi++b0eAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAOBvX85lK9Hkjqo6AAAAAElFTkSuQmCC" },
            { "shovel0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel4i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel4l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel5i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAY0lEQVR42u3WsQ2AMAwEwDz772waWmgQ2FLuJkg+1jtrAQAAAAAAAMBrVVWTz5c/L58k2wTw9PKTgkjnyE8I4ujuh+6OONbmtg8gE1ZgZxd8OgG5+A3dTMaEEgQAAAAAAPZxAo7eJ/1HErwKAAAAAElFTkSuQmCC" },
            { "shovel5l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA1UlEQVR42u3agQmAMAwEwFbcf+U4gIJFBCV/t0HN+8TiGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAvGx2OUhV1elwc04jDgjA1fCXH0B4SOIDkB6UTQlmEwABQAD4xZ7xhd1onwehw2KoAcJbQADsAAgAAsCIvA0UgPAw+AwMbwENEE4D3LzhXW8ANYAFsE8DrAzHTyMAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAANDBAR/9IDiWiw66AAAAAElFTkSuQmCC" },
            { "shovel6i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAXklEQVR42u3VMQ6AIBBFQb73v7M2FDYkJoaI7MwFYB8BWgMAAAAAAAAA3ji7lfeYWYMPF0yydYCnJ75KiHwx/EohjurvVPkAmfkDlL4C6cpfgXuIPwQBAAAAAAD2dQFGsRgZYmuJSgAAAABJRU5ErkJggg==" },
            { "shovel6l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA3ElEQVR42u3aQQqAMAwEwEb8/5fjxaMKlYKSzPygdl1q7BgAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACwWVRaSmXm5wIiwzcUDcLf5Uw+iaVAEoHlANiXYmwAIAALAL84ZX9ht7fsgVDgYaoDmLSAAzgAIAALAmJoGVpkMCkBzPgOb/xPQABqApze86gSwVAPESfU3vhE0Fk3z3CACAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAIA/OwD7kiA5ik3ZVQAAAABJRU5ErkJggg==" },
            { "shovel7i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAXklEQVR42u3VMQ6AIBBFQb73v7M2FDYkJoaI7MwFYB8BWgMAAAAAAAAA3ji7lfeYWYMPF0yydYCnJ75KiHwx/EohjurvVPkAmfkDlL4C6cpfgXuIPwQBAAAAAAD2dQFGsRgZYmuJSgAAAABJRU5ErkJggg==" },
            { "shovel7l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAAA3ElEQVR42u3aQQqAMAwEwEb8/5fjxaMKlYKSzPygdl1q7BgAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAACwWVRaSmXm5wIiwzcUDcLf5Uw+iaVAEoHlANiXYmwAIAALAL84ZX9ht7fsgVDgYaoDmLSAAzgAIAALAmJoGVpkMCkBzPgOb/xPQABqApze86gSwVAPESfU3vhE0Fk3z3CACAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAIA/OwD7kiA5ik3ZVQAAAABJRU5ErkJggg==" },
            { "sshovel0i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZklEQVR42u3WsQ3AMAgEQJP9dyaNFaVIkQ5k7hYwfr2R1wIAAAAAAIARouLQzMxngIgYE8D74p/DFIRxdapjbqOeQHUbShoQ29gl+KcVRzegywJstwQFIAABCKDD9xgAAAAAAOBIN9PbGB1mPZYcAAAAAElFTkSuQmCC" },
            { "sshovel0l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABDklEQVR42u3aQQoDIRAEQFvy/y+b00IOgZCEPWhXfWBhp3V0cAwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABOstZa/sL/phAIgJ2gOIBzaAc/fe/65u4heJx2JkgSq71sB7izUK+rXQCKQnB64Y9rAe8K+G07aLxVzGFWULPa6wLwKQTNhb+kpddf7eCOgt918xCATfr2zgHYvgXs/PMF4IAQ7B7AuP937zwxCOpuOfFeoPucEYOg7gNmvBzqvlnE87HuK2Xa3xC2zxHS+pDUAAkAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAKDWE/7ri9nysah5AAAAAElFTkSuQmCC" },
            { "sshovel1i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZklEQVR42u3WsQ3AMAgEQJP9dyaNFaVIkQ5k7hYwfr2R1wIAAAAAAIARouLQzMxngIgYE8D74p/DFIRxdapjbqOeQHUbShoQ29gl+KcVRzegywJstwQFIAABCKDD9xgAAAAAAOBIN9PbGB1mPZYcAAAAAElFTkSuQmCC" },
            { "sshovel1l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABDklEQVR42u3aQQoDIRAEQFvy/y+b00IOgZCEPWhXfWBhp3V0cAwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABOstZa/sL/phAIgJ2gOIBzaAc/fe/65u4heJx2JkgSq71sB7izUK+rXQCKQnB64Y9rAe8K+G07aLxVzGFWULPa6wLwKQTNhb+kpddf7eCOgt918xCATfr2zgHYvgXs/PMF4IAQ7B7AuP937zwxCOpuOfFeoPucEYOg7gNmvBzqvlnE87HuK2Xa3xC2zxHS+pDUAAkAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAKDWE/7ri9nysah5AAAAAElFTkSuQmCC" },
            { "sshovel2i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAZklEQVR42u3WsQ3AMAgEQJP9dyaNFaVIkQ5k7hYwfr2R1wIAAAAAAIARouLQzMxngIgYE8D74p/DFIRxdapjbqOeQHUbShoQ29gl+KcVRzegywJstwQFIAABCKDD9xgAAAAAAOBIN9PbGB1mPZYcAAAAAElFTkSuQmCC" },
            { "sshovel2l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABDklEQVR42u3aQQoDIRAEQFvy/y+b00IOgZCEPWhXfWBhp3V0cAwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAABOstZa/sL/phAIgJ2gOIBzaAc/fe/65u4heJx2JkgSq71sB7izUK+rXQCKQnB64Y9rAe8K+G07aLxVzGFWULPa6wLwKQTNhb+kpddf7eCOgt918xCATfr2zgHYvgXs/PMF4IAQ7B7AuP937zwxCOpuOfFeoPucEYOg7gNmvBzqvlnE87HuK2Xa3xC2zxHS+pDUAAkAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAKDWE/7ri9nysah5AAAAAElFTkSuQmCC" },
            { "sshovel3i", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAAbElEQVR42u3XQQ6AIAwAQcr//1xPGr1xslVmPlC6CQmMAQAAAAAAAFuItwdmZl7DI2KrAPflH4coDNEiQGWM+WrtheVWIn02wBmhw90vC9AtxKw+QHWIOTYngAACCNDrc9LojQAAAAAAAPzLAScvEDQcAXaoAAAAAElFTkSuQmCC" },
            { "sshovel3l", "iVBORw0KGgoAAAANSUhEUgAAAIAAAADACAYAAADMZmunAAABA0lEQVR42u3aQQ7CMAwEwGzF/78cLnBBcKh6ALwzH6hUO3ZsZS0AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAGCYvff2F647JIEEUAmKZUrgk6Th2yrAFyvBftACypJgYuCfblOng6tlueVucSxjYs1pr0qAs0nQFvixLeBdYD+1AyPkH1eAMz3+NdCtp33UHuCXTrE9gJ+vBUgCLaCuHUxIvJj/u6tN7AC620wsgrrvF/FyqPtSGc/HuqeJeEPYPUam9SGp3QEAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAB0ugNkJoPhaECNhAAAAABJRU5ErkJggg==" }
        };
    }
}
