using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Ghost sight (2026-10-27, user: "lets make ghost mode let u see in the dark instead of doing cave out lines"):
    /// while creative's ghost (F4) is on, you can see in the dark. Sets the global _GhostSight (0..1), which the block
    /// shader (PixelLitBlock) and the bodies' and torches' shader (TorchWood) use as a least light: everything is lit at
    /// least a soft, flat 0.8 (a little darker on faces turned away from above), so caves, the Hollow and the night are
    /// plain to see. Where it's already brighter (daylight, torches) nothing changes. It eases in and out over FadeSeconds.
    /// </summary>
    public class GhostSight : MonoBehaviour
    {
        const float FadeSeconds = 0.35f;
        static readonly int SightId = Shader.PropertyToID("_GhostSight");
        float sight;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            Shader.SetGlobalFloat(SightId, 0f);
            if (FindAnyObjectByType<GhostSight>() != null) return;
            var go = new GameObject("Ghost Sight");
            DontDestroyOnLoad(go);
            go.AddComponent<GhostSight>();
        }

        void LateUpdate()
        {
            float want = PlayerController.Ghost && MainMenu.Creative ? 1f : 0f;
            float was = sight;
            sight = Mathf.MoveTowards(sight, want, Time.unscaledDeltaTime / FadeSeconds);
            if (sight != was || Time.frameCount % 60 == 0) Shader.SetGlobalFloat(SightId, sight);
        }

        void OnDestroy() => Shader.SetGlobalFloat(SightId, 0f);
    }
}
