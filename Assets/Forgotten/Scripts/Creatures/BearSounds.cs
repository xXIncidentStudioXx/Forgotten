using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// The bear's voice (2026-10-31, user: "Lets make a bear"): made here in code, as the hurt grunt is (HurtSound) - a huff
    /// (a hard breath out through its nose, warning you), a jaw pop (its teeth clacked together), a growl (a low rumble as it
    /// comes for you) and a roar (the charge). Each is played from the bear (sound rule 1: every sound is made by something).
    /// </summary>
    public static class BearSounds
    {
        static AudioClip huff, pop, growl, roar;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { huff = pop = growl = roar = null; }

        public static void Huff(Vector3 at) => Play(at, huff != null ? huff : huff = MakeHuff(), 0.8f, 18f);
        public static void JawPop(Vector3 at) => Play(at, pop != null ? pop : pop = MakePop(), 0.7f, 14f);
        public static void Growl(Vector3 at) => Play(at, growl != null ? growl : growl = MakeGrowl(1.1f, 0.55f, "Bear Growl"), 0.85f, 22f);
        public static void Roar(Vector3 at) => Play(at, roar != null ? roar : roar = MakeGrowl(1.0f, 1f, "Bear Roar"), 1f, 32f);

        static void Play(Vector3 at, AudioClip clip, float volume, float reach)
        {
            var go = new GameObject("Bear Sound");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.pitch = Random.Range(0.92f, 1.06f);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1.5f; src.maxDistance = reach;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        const int Rate = 44100;

        // a two-pole resonator's coefficients (centre f, bandwidth bw - Hz)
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

        // a huff: two quick hard breaths out, breathy noise through a low nasal resonance
        static AudioClip MakeHuff()
        {
            int n = (int)(Rate * 0.6f);
            var data = new float[n];
            var rng = new System.Random(31);
            Resonator(380f, 260f, out float a1, out float b1, out float c1);
            Resonator(900f, 500f, out float a2, out float b2, out float c2);
            float y1a = 0f, y1b = 0f, y2a = 0f, y2b = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float e1 = t < 0.22f ? Mathf.Min(1f, t / 0.015f) * Mathf.Exp(-t * 11f) : 0f;
                float t2 = t - 0.27f;
                float e2 = t2 >= 0f ? Mathf.Min(1f, t2 / 0.015f) * Mathf.Exp(-t2 * 9f) * 0.8f : 0f;
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float y1 = a1 * noise + b1 * y1a + c1 * y1b; y1b = y1a; y1a = y1;
                float y2 = a2 * noise + b2 * y2a + c2 * y2b; y2b = y2a; y2a = y2;
                data[i] = (y1 * 1.4f + y2 * 0.6f + noise * 0.05f) * (e1 + e2);
            }
            return Finish("Bear Huff", data, 0.85f);
        }

        // a jaw pop: teeth clacked together - a sharp click with a hollow knock under it
        static AudioClip MakePop()
        {
            int n = (int)(Rate * 0.12f);
            var data = new float[n];
            var rng = new System.Random(7);
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                ph += 2f * Mathf.PI * Mathf.Lerp(420f, 260f, t / 0.12f) / Rate;
                float click = ((float)rng.NextDouble() * 2f - 1f) * Mathf.Exp(-t * 400f);
                float knock = Mathf.Sin(ph) * Mathf.Exp(-t * 45f);
                data[i] = click * 0.9f + knock * 0.6f;
            }
            return Finish("Bear Jaw Pop", data, 0.8f);
        }

        // a growl (or, rough = 1, a roar): a low buzzing voice - a rasping pulse train at 50 - 90 Hz through an open "aw"
        // throat - swelling and dying away; the roar louder, rougher and higher in its middle
        static AudioClip MakeGrowl(float len, float rough, string name)
        {
            int n = (int)(Rate * len);
            var data = new float[n];
            var rng = new System.Random(name.Length * 97);
            Resonator(520f, 180f, out float a1, out float b1, out float c1);
            Resonator(950f, 260f, out float a2, out float b2, out float c2);
            Resonator(2400f, 600f, out float a3, out float b3, out float c3);
            float y1a = 0f, y1b = 0f, y2a = 0f, y2b = 0f, y3a = 0f, y3b = 0f, ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / len;
                float f0 = Mathf.Lerp(55f, 55f + 40f * rough, Mathf.Sin(u * Mathf.PI)) * (1f + 0.04f * Mathf.Sin(t * 37f));
                ph += f0 / Rate;
                if (ph >= 1f) ph -= 1f;
                float pulse = Mathf.Exp(-ph * 9f) - 0.15f;                                   // (glottal-ish pulses)
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float src = pulse * (1f + 0.6f * rough * noise) + noise * 0.25f * rough;     // (the rasp)
                float y1 = a1 * src + b1 * y1a + c1 * y1b; y1b = y1a; y1a = y1;
                float y2 = a2 * src + b2 * y2a + c2 * y2b; y2b = y2a; y2a = y2;
                float y3 = a3 * src + b3 * y3a + c3 * y3b; y3b = y3a; y3a = y3;
                float env = Mathf.Min(1f, u / 0.12f) * Mathf.Min(1f, (1f - u) / 0.3f);
                data[i] = (y1 + 0.7f * y2 + 0.25f * rough * y3 + pulse * 0.02f) * env;
            }
            return Finish(name, data, 0.9f);
        }
    }
}
