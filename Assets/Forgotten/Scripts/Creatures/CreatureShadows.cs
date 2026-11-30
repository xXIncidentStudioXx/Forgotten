using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.Rendering;

namespace Forgotten.Creatures
{
    /// <summary>
    /// Only the creatures nearest you cast shadows: the closest MaxShadowed (slime cubes, rats and
    /// dead rats lying about) within ShadowReach blocks; the rest are drawn without. Each creature's
    /// body is many small parts (a rat's about two dozen), and every part that casts a shadow is
    /// drawn again for the sun's shadow and for each torch's - so a tunnel full of rats far off,
    /// whose shadows you'd hardly see, cost as much as the ones at your feet.
    ///
    /// Four times a second it ranks them by distance and turns shadows on or off part by part -
    /// only the parts that cast one to begin with (eyes, flames and the like stay as they were),
    /// and only when a creature's turn changes. Made by itself when a scene loads.
    /// </summary>
    public class CreatureShadows : MonoBehaviour
    {
        /// <summary>How many creatures, nearest first, cast shadows.</summary>
        public static int MaxShadowed = 6;
        /// <summary>No shadow from anything farther than this (blocks).</summary>
        public static float ShadowReach = 24f;

        // each creature's parts that cast a shadow when it was first seen, and whether they do now
        class Entry { public Renderer[] casters; public bool on = true; public float dist; public Component who; }
        readonly Dictionary<Component, Entry> entries = new Dictionary<Component, Entry>();
        readonly List<Entry> ranked = new List<Entry>();
        readonly List<Component> gone = new List<Component>();
        static readonly System.Comparison<Entry> Nearer = (a, b) => a.dist.CompareTo(b.dist);
        float next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            Make();
        }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Make();
        static void Make()
        {
            if (FindAnyObjectByType<CreatureShadows>() != null) return;
            new GameObject("Creature Shadows").AddComponent<CreatureShadows>();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.25f;

            Vector3 eye = BlockWorld.Instance != null ? BlockWorld.Instance.ViewerPosition
                        : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            ranked.Clear();
            foreach (var s in PaleSlime.All) Rank(s, eye);
            foreach (var r in Rat.All) Rank(r, eye);
            foreach (var r in Rat.Corpses) Rank(r, eye);
            foreach (var g in Beast.All) Rank(g, eye);    // (farm animals, 2026-10-28)
            foreach (var g in Beast.Dead) Rank(g, eye);
            ranked.Sort(Nearer);

            float reach2 = ShadowReach * ShadowReach;
            for (int i = 0; i < ranked.Count; i++)
                Set(ranked[i], i < MaxShadowed && ranked[i].dist <= reach2);

            // the ones that are gone (killed, put away as tokens): forgotten
            if (entries.Count > ranked.Count)
            {
                gone.Clear();
                foreach (var kv in entries) if (kv.Key == null) gone.Add(kv.Key);
                foreach (var k in gone) entries.Remove(k);
            }
        }

        void Rank(Component c, Vector3 eye)
        {
            if (c == null || !c.gameObject.activeInHierarchy) return;
            if (!entries.TryGetValue(c, out var e) || (e.casters.Length == 0 && e.on))
            {
                // (not built yet - no parts - the first time: looked at again till it has some)
                // its parts that cast a shadow, as it was made (they're only ever turned off and back on here)
                var all = c.GetComponentsInChildren<Renderer>(true);
                var on = new List<Renderer>(all.Length);
                foreach (var r in all) if (r.shadowCastingMode == ShadowCastingMode.On) on.Add(r);
                e = new Entry { casters = on.ToArray(), who = c };
                entries[c] = e;
            }
            e.dist = (c.transform.position - eye).sqrMagnitude;
            ranked.Add(e);
        }

        static void Set(Entry e, bool on)
        {
            if (e.on == on) return;
            e.on = on;
            var mode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (var r in e.casters) if (r != null) r.shadowCastingMode = mode;
        }
    }
}
