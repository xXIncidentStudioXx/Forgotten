using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// The spider's sounds (2026-11-07, user: "Lets make a spider with the stance of a mosqito"): made here in code, as the bear's are
    /// (BearSounds) - a hiss (a long dry breath through its jaws as it lunges), a chatter (its fangs clicking, quick and dry, as it
    /// bites or stands frozen close by) and a tap (one foot set down - quiet, so you hear it walking before you see it). Each is played
    /// from the spider (sound rule 1: every sound is made by something).
    /// </summary>
    public static class SpiderSounds
    {
        static AudioClip hiss, chatter;
        static AudioClip[] taps;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { hiss = chatter = null; taps = null; }

        public static void Hiss(Vector3 at) => Play(at, hiss != null ? hiss : hiss = MakeHiss(), 0.9f, 26f, 0.9f, 1.05f);
        public static void Chatter(Vector3 at) => Play(at, chatter != null ? chatter : chatter = MakeChatter(), 0.6f, 14f, 0.9f, 1.1f);
        public static void Tap(Vector3 at)
        {
            if (taps == null) { taps = new AudioClip[4]; for (int i = 0; i < taps.Length; i++) taps[i] = MakeTap(40 + i); }
            Play(at, taps[Random.Range(0, taps.Length)], 0.22f, 11f, 0.85f, 1.2f);
        }

        static void Play(Vector3 at, AudioClip clip, float volume, float reach, float pLo, float pHi)
        {
            var go = new GameObject("Spider Sound");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = Random.Range(pLo, pHi);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f; src.maxDistance = reach;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        const int Rate = 44100;

        static void Resonator(float f, float bw, out float a, out float b, out float c)
        {
            float r = Mathf.Exp(-Mathf.PI * bw / Rate);
            b = 2f * r * Mathf.Cos(2f * Mathf.PI * f / Rate); c = -r * r; a = 1f - r;
        }

        static AudioClip Finish(string name, float[] data, float level)
        {
            float peak = 0f;
            foreach (var v in data) peak = Mathf.Max(peak, Mathf.Abs(v));
            if (peak > 0f) for (int i = 0; i < data.Length; i++) data[i] = data[i] / peak * level;
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            return c;
        }

        // a hiss: dry noise through two high, wide resonances, swelling in and falling away, a little rough
        static AudioClip MakeHiss()
        {
            int n = (int)(Rate * 1.1f);
            var data = new float[n];
            var rng = new System.Random(71);
            Resonator(3200f, 1800f, out float a1, out float b1, out float c1);
            Resonator(6200f, 2600f, out float a2, out float b2, out float c2);
            float y1a = 0f, y1b = 0f, y2a = 0f, y2b = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.12f) * Mathf.Exp(-Mathf.Max(0f, t - 0.25f) * 3.2f);
                float rough = 0.75f + 0.25f * Mathf.Sin(t * 2f * Mathf.PI * 31f);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float hp = noise - prev; prev = noise;   // (thin it: no low rumble)
                float y1 = a1 * hp + b1 * y1a + c1 * y1b; y1b = y1a; y1a = y1;
                float y2 = a2 * hp + b2 * y2a + c2 * y2b; y2b = y2a; y2a = y2;
                data[i] = (y1 + y2 * 0.8f) * env * rough;
            }
            return Finish("Spider Hiss", data, 0.8f);
        }

        // a chatter: a burst of quick dry clicks, uneven, each a tiny knock
        static AudioClip MakeChatter()
        {
            int n = (int)(Rate * 0.55f);
            var data = new float[n];
            var rng = new System.Random(73);
            Resonator(2400f, 900f, out float a, out float b, out float c);
            float ya = 0f, yb = 0f, next = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float click = 0f;
                if (t >= next) { click = 1f; next = t + 0.028f + (float)rng.NextDouble() * 0.03f; }
                float y = a * click * 40f + b * ya + c * yb; yb = ya; ya = y;
                data[i] = y * Mathf.Exp(-t * 2.5f);
            }
            return Finish("Spider Chatter", data, 0.7f);
        }

        // a tap: one hard foot on stone - a click with a short hollow knock
        static AudioClip MakeTap(int seed)
        {
            int n = (int)(Rate * 0.09f);
            var data = new float[n];
            var rng = new System.Random(seed);
            Resonator(1400f + seed * 37f, 700f, out float a, out float b, out float c);
            float ya = 0f, yb = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float exc = (t < 0.003f ? 1f : 0f) * ((float)rng.NextDouble() * 2f - 1f);
                float y = a * exc * 30f + b * ya + c * yb; yb = ya; ya = y;
                data[i] = y * Mathf.Exp(-t * 60f);
            }
            return Finish("Spider Tap", data, 0.6f);
        }
    }
}
