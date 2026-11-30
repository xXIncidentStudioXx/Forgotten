using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The noise you make moving about, for what can hear it (see Noise): footsteps as you walk -
    /// soft crouching, softer still crawling prone - splashing as you swim, a jump, and landing (the
    /// further you fell, the louder). Breaking and putting down blocks make their noise in
    /// BlockInteractor.
    /// </summary>
    public class PlayerNoise : MonoBehaviour
    {
        [Tooltip("How far a footstep carries (blocks): standing, crouching, prone.")]
        public Vector3 stepReach = new Vector3(9f, 2.5f, 1.2f);
        [Tooltip("How far you go between footsteps (blocks): standing, crouching, prone.")]
        public Vector3 stride = new Vector3(0.8f, 0.6f, 0.5f);
        [Tooltip("How far a stroke swimming carries, and how far you go between them.")]
        public Vector2 swim = new Vector2(5f, 1.2f);
        [Tooltip("How far a jump carries.")]
        public float jumpReach = 4f;
        [Tooltip("How far landing carries, and how much further for each block fallen.")]
        public Vector2 landReach = new Vector2(6f, 2.5f);

        PlayerController player;
        Vector3 lastPos;
        float walked, fallTop;
        bool wasGrounded = true;

        void Awake()
        {
            player = GetComponent<PlayerController>();
            lastPos = transform.position; fallTop = lastPos.y;
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            Vector3 p = transform.position;
            if (player == null || world == null || world.IsLoading || MainMenu.IsOpen || LoadingScreen.Covering || PlayerStats.Dead)
            {
                lastPos = p; fallTop = p.y; wasGrounded = true; walked = 0f;
                return;
            }
            Vector3 moved = p - lastPos; moved.y = 0f;
            float d = moved.magnitude;
            if (d > 5f) d = 0f;   // (a jump across the world isn't walking)
            lastPos = p;

            int stance = player.CurrentStance == PlayerController.Stance.Prone ? 2 : player.CurrentStance == PlayerController.Stance.Crouching ? 1 : 0;
            bool grounded = player.Grounded, swimming = player.Swimming;
            if (player.Flying) { fallTop = p.y; walked = 0f; wasGrounded = false; return; }   // (flying makes no noise)
            if (swimming)
            {
                walked += d;
                if (walked >= swim.y) { walked = 0f; Noise.Make(p, swim.x, this); }
                fallTop = p.y;
            }
            else if (grounded)
            {
                walked += d;
                if (walked >= stride[stance]) { walked -= stride[stance]; Noise.Make(p, stepReach[stance] * Blights.StepNoiseScale, this); }   // (blights: Cool is quieter - 2026-10-31)
                if (!wasGrounded)
                {
                    float fell = fallTop - p.y;
                    if (fell > 0.6f) Noise.Make(p, (landReach.x + landReach.y * fell) * (stance == 0 ? 1f : 0.5f), this);
                }
                fallTop = p.y;
            }
            else
            {
                if (wasGrounded && stance == 0) Noise.Make(p, jumpReach, this);   // (off the ground: a jump, or a step off something)
                fallTop = Mathf.Max(fallTop, p.y);
            }
            wasGrounded = grounded || swimming;
        }
    }
}
