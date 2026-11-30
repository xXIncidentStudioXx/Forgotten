using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// You glow when a stat is full (2026-10-31 03:21, user: "lets make it so a max stat u glow slighty and it gets greater with each
    /// tear"). Health, mana and hunger each add a soft light round you while they're at the top of their tier - health at its kept cap
    /// (PlayerStats.HealthCap), mana and hunger at 20, 40 or 60 (PlayerStats.TierOf) - in the stat's colour, paler each tier:
    ///   tier I a faint glow, tier II brighter and further, tier III brighter still. The full stats' lights mix into one light at your chest.
    /// Since 03:25 only while all three are full at once, at the lowest of their tiers.
    /// Since 16:40 (user: "Lets make the glow come from the back of the head like a halo ring") it comes from a halo: a ring of little
    /// glowing blocks standing just behind the head (on the player model's head, so it follows every turn and nod), slowly turning, bigger
    /// each tier; the light sits in its middle.
    /// It eases in and out, and breathes a little. No shadows (it's faint, and close).
    /// </summary>
    public class StatGlow : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<StatGlow>() != null) return;
            var go = new GameObject("Stat Glow");
            DontDestroyOnLoad(go);
            go.AddComponent<StatGlow>();
        }

        // each stat's light (brighter than the runes' colours, so they read as light)
        static readonly Color HealthLight = new Color(1f, 0.32f, 0.26f);
        static readonly Color ManaLight = new Color(0.45f, 0.52f, 1f);
        static readonly Color HungerLight = new Color(1f, 0.74f, 0.36f);

        Light glow;
        float shownIntensity, shownRange = 3f;
        Color shownColor = Color.white;
        int shownTier;

        // the halo: behind the head, in the head's own space (its face looks down +z)
        const int HaloBlocks = 20;
        static readonly Vector3 HaloAt = new Vector3(0f, 0.15f, -0.2f);
        const float HaloRadius = 0.17f, HaloBlock = 0.035f;
        Transform halo, haloHead;
        Material haloMat;
        Mesh haloMesh;
        float haloSpin;

        void OnDestroy()
        {
            if (haloMesh != null) Destroy(haloMesh);
            if (haloMat != null) Destroy(haloMat);
        }

        // the head's pivot on the player model (a "Head" whose parent is the "Neck")
        static Transform FindHead(Transform t)
        {
            if (t.name == "Head" && t.parent != null && t.parent.name == "Neck") return t;
            for (int i = 0; i < t.childCount; i++) { var h = FindHead(t.GetChild(i)); if (h != null) return h; }
            return null;
        }

        // a ring of small blocks, standing up (in the x-y plane), each turned to follow the ring
        static Mesh BuildHalo()
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            for (int i = 0; i < HaloBlocks; i++)
            {
                float a = i / (float)HaloBlocks * 360f;
                var rot = Quaternion.Euler(0f, 0f, a);
                Vector3 mid = rot * new Vector3(0f, HaloRadius, 0f);
                Vector3 half = new Vector3(HaloRadius * Mathf.PI / HaloBlocks * 0.85f, HaloBlock * 0.5f, HaloBlock * 0.5f);
                int b = verts.Count;
                for (int c = 0; c < 8; c++)
                    verts.Add(mid + rot * new Vector3((c & 1) == 0 ? -half.x : half.x, (c & 2) == 0 ? -half.y : half.y, (c & 4) == 0 ? -half.z : half.z));
                int[] faces = { 0,2,3,1, 4,5,7,6, 0,1,5,4, 2,6,7,3, 0,4,6,2, 1,3,7,5 };
                for (int f = 0; f < 6; f++)
                {
                    int q0 = b + faces[f * 4], q1 = b + faces[f * 4 + 1], q2 = b + faces[f * 4 + 2], q3 = b + faces[f * 4 + 3];
                    tris.Add(q0); tris.Add(q1); tris.Add(q2); tris.Add(q0); tris.Add(q2); tris.Add(q3);
                }
            }
            var m = new Mesh { name = "Halo" };
            m.SetVertices(verts); m.SetTriangles(tris, 0); m.RecalculateBounds();
            return m;
        }

        void PlaceHalo(PlayerStats stats)
        {
            if (haloHead == null)
            {
                var model = stats.GetComponent<PlayerModel>();
                haloHead = FindHead(model != null ? model.transform : stats.transform);
                if (haloHead == null) return;
            }
            if (halo == null)
            {
                var sh = Shader.Find("Sprites/Default");
                if (sh == null) return;
                haloMat = new Material(sh) { name = "Halo", renderQueue = 3100 };
                haloMesh = BuildHalo();
                var go = new GameObject("Halo");
                halo = go.transform;
                go.AddComponent<MeshFilter>().sharedMesh = haloMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = haloMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            if (halo.parent != haloHead) { halo.SetParent(haloHead, false); halo.localPosition = HaloAt; }
        }

        void LateUpdate()
        {
            var stats = PlayerStats.Instance;
            if (stats == null || PlayerStats.Dead) { Fade(0f); return; }
            if (glow == null)
            {
                var go = new GameObject("Stat Glow Light");
                glow = go.AddComponent<Light>();
                glow.type = LightType.Point;
                glow.shadows = LightShadows.None;
                glow.intensity = 0f;
            }
            PlaceHalo(stats);
            // the light: in the halo's middle (at the chest till the model's head is found)
            var lightAt = halo != null ? halo : stats.transform;
            if (glow.transform.parent != lightAt)
            {
                glow.transform.SetParent(lightAt, false);
                glow.transform.localPosition = halo != null ? Vector3.zero : new Vector3(0f, 1.1f, 0f);
            }

            // only with all three full (03:25, user: "it only works when u have all three full"); the glow's tier is the lowest of theirs
            float sum = 0f, range = 0f;
            Vector3 rgb = Vector3.zero;
            int hTier = PlayerStats.TierOf(stats.HealthCap), mTier = PlayerStats.TierOf(stats.Mana), fTier = PlayerStats.TierOf(stats.Hunger);
            bool allFull = stats.Health >= stats.HealthCap - 0.01f
                        && stats.Mana > 0f && stats.Mana >= PlayerStats.TierTop(mTier) - 0.01f
                        && stats.Hunger >= PlayerStats.TierTop(fTier) - 0.01f;
            if (allFull)
            {
                int tier = Mathf.Min(hTier, Mathf.Min(mTier, fTier));
                shownTier = tier;
                Add(true, tier, HealthLight, ref sum, ref range, ref rgb);
                Add(true, tier, ManaLight, ref sum, ref range, ref rgb);
                Add(true, tier, HungerLight, ref sum, ref range, ref rgb);
            }

            float target = sum;
            if (sum > 0f) shownColor = Color.Lerp(shownColor, new Color(rgb.x / sum, rgb.y / sum, rgb.z / sum), Ease(3f));
            if (range > 0f) shownRange = Mathf.Lerp(shownRange, range, Ease(2f));
            Fade(target);
        }

        static void Add(bool full, int tier, Color c, ref float sum, ref float range, ref Vector3 rgb)
        {
            if (!full) return;
            int t = Mathf.Clamp(tier, 0, PlayerStats.Tiers - 1);   // (0 .. 9 since 16:27)
            float f = t / (PlayerStats.Tiers - 1f);
            // paler each tier, like the runes
            var col = Color.Lerp(c, Color.white, 0.6f * f);
            float w = Mathf.Lerp(0.12f, 1f, f);          // (all three together: 0.36 at tier 0 .. 3 at tier 9)
            sum += w;
            range = Mathf.Max(range, Mathf.Lerp(3f, 11f, f));
            rgb += new Vector3(col.r, col.g, col.b) * w;
        }

        static float Ease(float speed) => 1f - Mathf.Exp(-Time.deltaTime * speed);

        void Fade(float target)
        {
            shownIntensity = Mathf.Lerp(shownIntensity, target, Ease(2f));
            if (glow == null) return;
            float breathe = 1f + 0.08f * Mathf.Sin(Time.time * 1.7f);
            float i = shownIntensity * breathe;
            glow.enabled = i > 0.01f;
            glow.intensity = i;
            glow.range = shownRange;
            glow.color = shownColor;
            if (halo != null)
            {
                // the halo: as bright as the glow (a little there even at its faintest), bigger and faster each tier
                float f = shownTier / (PlayerStats.Tiers - 1f);
                float a = Mathf.Clamp01(shownIntensity / 0.36f) * Mathf.Lerp(0.7f, 1f, f);
                halo.gameObject.SetActive(a > 0.01f);
                haloSpin += Time.deltaTime * Mathf.Lerp(12f, 40f, f);
                halo.localRotation = Quaternion.Euler(0f, 0f, haloSpin);
                halo.localScale = Vector3.one * Mathf.Lerp(1f, 1.5f, f);
                var c = Color.Lerp(shownColor, Color.white, 0.35f);
                haloMat.color = new Color(c.r, c.g, c.b, a * breathe);
            }
        }
    }
}
