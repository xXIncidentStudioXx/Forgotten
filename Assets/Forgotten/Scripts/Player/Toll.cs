using System;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Toll (2026-11-04 17:39, user: "Lets give a name to the torch decay michanic so we can use it for other things like food decay and
    /// plant groth" - named the Toll): the world's midnight, as the clock that moves things along a step at a time. Each time the world's day
    /// turns over, the Toll rings (Tolled) and whatever counts in tolls moves one step on its way - a torch goes out at its first toll, and
    /// burns down at the next if it was lit again (Torches.Midnight); food turns stale, rotten and spoiled at the toll (CarriedHeat.OnToll),
    /// and plants grow a stage at the toll (BlockWorld's rope grass and tree seeds, Ripe) - since 2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll".
    ///
    /// Before the toll: the last three hours of the day (GraceDays) are the grace. A thing begun in it - a torch lit, later a plant set or a meal made
    /// - belongs to tomorrow, and the toll that comes next passes it by (BelongsTo / PassesBy).
    ///
    /// It doesn't ring while a world is loading (a kept world's clock is set then), when time's turned back, or with the day and night
    /// cycle off. Each player's game rings its own toll for what it carries; what's on the world is the host's to move (and send on).
    /// It boots itself, with the first scene.
    /// </summary>
    public class Toll : MonoBehaviour
    {
        /// <summary>Rung once at each midnight the world passes.</summary>
        public static event Action Tolled;
        /// <summary>How much of the day the grace before the toll is: its last three hours, 9 p.m. to midnight (about 11 minutes of a
        /// 90-minute day) - 2026-11-04 20:40, user: "Lets make it 3 hours befor mid night for the grace pieriod" (it was the last hour).</summary>
        public const float GraceDays = 3f / 24f;

        /// <summary>The world's day now (how many tolls it has rung since it began); 0 with no world.</summary>
        public static int Day { get { var w = BlockWorld.Instance; return w != null ? w.dayCount : 0; } }
        /// <summary>Is the Toll keeping time now (a world, not loading, with its day and night cycle on)?</summary>
        public static bool Running { get { var w = BlockWorld.Instance; return w != null && !w.IsLoading && w.dayNightCycle; } }
        /// <summary>Is it the grace before the toll now: the day's last three hours?</summary>
        public static bool InGrace { get { var w = BlockWorld.Instance; return Running && w.timeOfDay >= 1f - GraceDays; } }
        /// <summary>The day a thing begun now belongs to: today - or, begun in the grace, tomorrow.</summary>
        public static int BelongsTo => InGrace ? Day + 1 : Day;
        /// <summary>Does the toll just rung pass by a thing that belongs to this day (begun in the grace before it)?</summary>
        public static bool PassesBy(int belongsTo) => belongsTo >= Day;
        /// <summary>The day a thing begun at this world time (dayCount + timeOfDay) belongs to: that day - or, begun in its grace, the next.</summary>
        public static int BelongsToAt(double worldDays)
        {
            int day = (int)System.Math.Floor(worldDays);
            return worldDays - day >= 1.0 - GraceDays ? day + 1 : day;
        }
        /// <summary>How many tolls have rung on a thing begun at this world time (not counting one whose grace it was begun in).</summary>
        public static int TollsSince(double worldDays) => Mathf.Max(0, Day - BelongsToAt(worldDays));
        /// <summary>
        /// Has a stage of this many tolls, begun at this world time, run its course (2026-11-04 17:44, user: "Lets move food decay and plant groth to the toll")? A stage
        /// of 1 turns at the next toll, of 2 at the one after; begun in the grace, the next toll passes it by. Plants grow by it.
        /// </summary>
        public static bool Ripe(double startedWorldDays, float tollsLong) => TollsSince(startedWorldDays) >= Mathf.Max(1, Mathf.RoundToInt(tollsLong));

        static Toll ringer;
        // the furthest day rung so far in this world (a high-water mark): a clock pulled back - a guest's by the host's, every 5 s - and
        // brought on again doesn't ring the same midnight twice (2026-11-04); turned back more than a day (on purpose) starts again there
        int highest = int.MinValue;
        /// <summary>At most this many tolls rung at once when days are skipped (TimeControl, a host's clock): food and torches catch up as
        /// plants do (TollsSince), but a long skip doesn't run them through forever.</summary>
        public const int MostAtOnce = 4;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (ringer != null) return;
            var go = new GameObject("The Toll") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            ringer = go.AddComponent<Toll>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Tolled = null; ringer = null; }

        void Update()
        {
            var w = BlockWorld.Instance;
            if (!Running) { highest = int.MinValue; return; }
            if (highest == int.MinValue) { highest = w.dayCount; return; }
            if (w.dayCount < highest - 1) { highest = w.dayCount; return; }   // (turned back on purpose: it rings again from here)
            if (w.dayCount <= highest) return;                                // (no further than it's been: rung already)
            int times = Mathf.Min(w.dayCount - highest, MostAtOnce);
            highest = w.dayCount;
            if (Tolled == null) return;
            var everyone = Tolled.GetInvocationList();
            for (int n = 0; n < times; n++)
                foreach (Action a in everyone)
                {
                    try { a(); }
                    catch (Exception e) { Debug.LogException(e); }   // (one thing's trouble doesn't stop the rest moving on)
                }
        }
    }
}
