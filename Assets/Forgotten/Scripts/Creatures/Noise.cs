using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// Sounds in the world, for whatever can hear them. Something that makes a noise calls Make with
    /// where it is and how far it carries (blocks); everything listening that's near enough hears it -
    /// faintly at the edge of that, clearly up close. (Nothing here plays a sound: this is what the
    /// creatures hear, not what you do.)
    ///
    /// What's loud, roughly: walking 9 blocks, crouching 2.5, crawling prone 1.2, swimming 5; a jump 4;
    /// landing 6 and more the further you fell; chipping at a block 10, breaking it 14, putting one
    /// down 7. A slime bumping into something 3.5. A rat gnawing 3 (rats don't mind each other's).
    /// </summary>
    public static class Noise
    {
        /// <summary>A noise at at, carrying reach blocks. source: what made it (so it doesn't hear itself).</summary>
        public static void Make(Vector3 at, float reach, Object source = null)
        {
            if (reach <= 0f) return;
            // (creative's ghost makes no sound: nothing it does is heard)
            if (Forgotten.Player.PlayerController.Ghost && source is Component c && c != null && c.GetComponentInParent<Forgotten.Player.PlayerController>() != null) return;
            for (int i = PaleSlime.All.Count - 1; i >= 0; i--)
            {
                var s = PaleSlime.All[i];
                if (s != null && s != source) s.Hear(at, reach);
            }
            for (int i = Rat.All.Count - 1; i >= 0; i--)
            {
                var r = Rat.All[i];
                if (r != null && r != source) r.Hear(at, reach, source);
            }
            for (int i = Beast.All.Count - 1; i >= 0; i--)   // (farm animals, 2026-10-28: a loud noise near one sends it running)
            {
                if (i >= Beast.All.Count) continue;
                var g = Beast.All[i];
                if (g != null && g != source) g.Hear(at, reach, source);
            }
        }
    }
}
