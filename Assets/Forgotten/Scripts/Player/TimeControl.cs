using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// Test controls for the time of day:
    ///   T        jump between noon and midnight
    ///   ] (hold) fast-forward time (a whole day in about 20 seconds) - and the world's business with it (WorldClock)
    ///   [ (hold) rewind time
    /// Shows the time briefly in the corner whenever it's changed. Created by BlockWorld.
    /// Creative only: in survival (or passive) these keys do nothing.
    /// </summary>
    public class TimeControl : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;
        [Tooltip("Days per second while [ or ] is held.")]
        public float scrubSpeed = 0.05f;

        float shownUntil;
        GUIStyle style;

        void Update()
        {
            var kb = Keyboard.current;
            WorldClock.Rate = 1f;   // (the world's business at its own pace, unless time's sped up below)
            if (world == null || kb == null || !world.dayNightCycle || world.IsLoading || MainMenu.BlocksInput) return;
            if (!MainMenu.Creative) return;   // (creative only)

            if (kb.tKey.wasPressedThisFrame)
            {
                // daytime (sunrise to sunset) jumps to midnight, night jumps to noon
                bool isDay = world.timeOfDay > 0.25f && world.timeOfDay < 0.75f;
                Set(isDay ? 1f : 0.5f);
            }
            float scrub = (kb.rightBracketKey.isPressed ? 1f : 0f) - (kb.leftBracketKey.isPressed ? 1f : 0f);
            if (scrub != 0f) Set(world.timeOfDay + scrub * scrubSpeed * Time.unscaledDeltaTime);
            // sped up, the world's business keeps pace with the clock (2026-11-07, WorldClock): the Great Game, things burning, food going off
            if (scrub > 0f) WorldClock.Rate = 1f + scrubSpeed * world.dayAndNightMinutes * 60f;
        }

        void Set(float t)
        {
            while (t >= 1f) { t -= 1f; world.dayCount++; }
            while (t < 0f) { t += 1f; world.dayCount--; }
            world.timeOfDay = t;
            shownUntil = Time.unscaledTime + 2f;
        }

        void OnGUI()
        {
            if (world == null || Time.unscaledTime > shownUntil) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.UpperRight };
            float hours = world.timeOfDay * 24f;
            int h = Mathf.FloorToInt(hours) % 24, m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
            string label = h == 12 && m < 5 ? "Noon" : h == 0 && m < 5 ? "Midnight" : $"{(h % 12 == 0 ? 12 : h % 12)}:{m:00} {(h < 12 ? "am" : "pm")}";
            GUI.color = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(new Rect(Screen.width - 220, 12, 200, 30), "Time: " + label, style);
            GUI.color = Color.white;
        }
    }
}
