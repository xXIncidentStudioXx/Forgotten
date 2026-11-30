using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// A body's own copies of its materials (2026-10-26, user: "lets look at how the game runs and see if it could be
    /// better"), so the sky it sees and its hurt flash can be set on the materials themselves instead of in a
    /// MaterialPropertyBlock. A renderer with a property block can't be batched by URP's SRP Batcher, so every box of
    /// the player (about 55), of each rat (about 23), of each Dark Player and of each body left lying was drawn on its
    /// own, in every pass (the view, the sun's shadow cascades, the torches' shadows). With plain materials the batcher
    /// draws them together.
    ///
    /// Take() swaps a renderer's materials for this body's copies (one copy per material it started with) and drops
    /// its property block. Sky() and Tint() then set _Sky and _BaseColor on every copy. Follow() picks up a change to
    /// a source material's textures (the player's skin being repainted). Dispose() destroys the copies.
    /// </summary>
    public sealed class OwnMaterials
    {
        static readonly int SkyId = Shader.PropertyToID("_Sky");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        static readonly int BumpMapId = Shader.PropertyToID("_BumpMap");

        struct Copy { public Material from, own; public Color baseColor; public bool hasSky, hasColor; }
        readonly List<Copy> copies = new List<Copy>();
        readonly Dictionary<Material, Material> ownOf = new Dictionary<Material, Material>();
        readonly HashSet<Material> mine = new HashSet<Material>();
        float sky = -1f;      // (as last set; -1: never)
        float tint;           // the hurt flash's strength (0: none)
        System.Func<Color, float, Color> tintBy;

        /// <summary>This renderer draws with this body's own copies of its materials from now on.</summary>
        public void Take(Renderer r)
        {
            if (r == null) return;
            var ms = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i];
                if (m == null || mine.Contains(m)) continue;
                if (!ownOf.TryGetValue(m, out var own))
                {
                    own = new Material(m) { name = m.name + " (own)" };
                    ownOf[m] = own; mine.Add(own);
                    var c = new Copy
                    {
                        from = m, own = own,
                        hasSky = own.HasProperty(SkyId), hasColor = own.HasProperty(BaseColorId),
                    };
                    c.baseColor = c.hasColor ? own.GetColor(BaseColorId) : Color.white;
                    copies.Add(c);
                    Apply(c);
                }
                ms[i] = own; changed = true;
            }
            if (changed) r.sharedMaterials = ms;
            if (r.HasPropertyBlock()) r.SetPropertyBlock(null);
        }

        public void Take(IEnumerable<Renderer> rs) { if (rs != null) foreach (var r in rs) Take(r); }

        /// <summary>The sky this body sees (0..1), on all its materials.</summary>
        public void Sky(float s)
        {
            if (Mathf.Abs(s - sky) < 0.001f) return;
            sky = s;
            foreach (var c in copies) if (c.hasSky && c.own != null) c.own.SetFloat(SkyId, s);
        }

        /// <summary>The hurt flash (amount 0..1; 0 puts the usual colours back): by(usual colour, amount).</summary>
        public void Tint(float amount, System.Func<Color, float, Color> by)
        {
            if (amount <= 0f && tint <= 0f) return;
            tint = Mathf.Max(0f, amount); tintBy = by;
            foreach (var c in copies)
                if (c.hasColor && c.own != null) c.own.SetColor(BaseColorId, tint > 0f && by != null ? by(c.baseColor, tint) : c.baseColor);
        }

        /// <summary>Takes up any new textures on the materials it copied (a repainted skin).</summary>
        public void Follow()
        {
            for (int i = 0; i < copies.Count; i++)
            {
                var c = copies[i];
                if (c.from == null || c.own == null) continue;
                if (Same(c.from, c.own, BaseMapId) && Same(c.from, c.own, BumpMapId)) continue;   // (not mainTexture: the Torch Wood shader has no _MainTex, and asking logs a warning)
                c.own.CopyPropertiesFromMaterial(c.from);
                c.baseColor = c.hasColor ? c.own.GetColor(BaseColorId) : Color.white;
                copies[i] = c;
                Apply(c);
            }
        }

        static bool Same(Material a, Material b, int id) => !a.HasProperty(id) || a.GetTexture(id) == b.GetTexture(id);

        // this body's sky and flash, on one copy
        void Apply(Copy c)
        {
            if (c.hasSky && sky >= 0f) c.own.SetFloat(SkyId, sky);
            if (c.hasColor) c.own.SetColor(BaseColorId, tint > 0f && tintBy != null ? tintBy(c.baseColor, tint) : c.baseColor);
        }

        public void Dispose()
        {
            foreach (var c in copies) if (c.own != null) Object.Destroy(c.own);
            copies.Clear(); ownOf.Clear(); mine.Clear();
        }
    }
    /// <summary>
    /// For the caches of things made from other things (a sharpened stick's mesh from a stick's, a rotten icon from a fresh
    /// one - 2026-10-30): what they made outlived what it was made from, one more set each world opened. Trim() lets go of
    /// the ones whose source is gone (not destroyed - something may still show one; let go, Unity frees it when nothing does);
    /// Clear() destroys them all (a new play: nothing's left using them).
    /// </summary>
    public static class MadeCache
    {
        public static void Trim<K, V>(Dictionary<K, V> cache, System.Func<K, bool> sourceGone, int over = 64) where V : Object
        {
            if (cache.Count <= over) return;
            List<K> gone = null;
            foreach (var kv in cache) if (sourceGone(kv.Key)) (gone ??= new List<K>()).Add(kv.Key);
            if (gone == null) return;
            foreach (var k in gone) cache.Remove(k);
        }
        public static void Clear<K, V>(Dictionary<K, V> cache) where V : Object
        {
            if (Application.isPlaying) foreach (var v in cache.Values) if (v != null) Object.Destroy(v);
            cache.Clear();
        }
        public static bool Gone(Object o) => o == null;
    }
}
