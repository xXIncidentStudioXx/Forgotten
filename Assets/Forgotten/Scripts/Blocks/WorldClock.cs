using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// How fast the world's own business goes (2026-11-07 02:45, user: "lets make speeding up time also speed up things in the world ie
    /// great game and item decay"). Rate is how many seconds of the world pass for each real second: 1 as a rule; while creative's time is
    /// sped up (] held - TimeControl) it's as fast as the clock is running, so what goes by the second keeps pace with the sky:
    /// the Great Game (creature tokens wandering, banding, fighting, new ones seeded - CreatureKeeper), torches and campfires burning down
    /// (and what's cooking on them), a held torch burning. Food going off already goes by the world's clock itself (CarriedHeat).
    /// Now is a clock that runs at that rate, for timers kept against it.
    /// </summary>
    public static class WorldClock
    {
        /// <summary>World seconds a real second (1 as a rule).</summary>
        public static float Rate { get; set; } = 1f;
        /// <summary>This frame's seconds of the world.</summary>
        public static float Delta => Time.deltaTime * Rate;

        static double now;
        static int frame = -1;
        /// <summary>Seconds of the world since the game started, running at Rate.</summary>
        public static float Now
        {
            get
            {
                if (frame != Time.frameCount) { frame = Time.frameCount; now += Time.deltaTime * Rate; }
                return (float)now;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Rate = 1f; now = 0.0; frame = -1; }
    }
}
