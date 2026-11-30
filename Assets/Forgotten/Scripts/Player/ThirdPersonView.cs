using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Forgotten.Player
{
    /// <summary>
    /// F5 switches the view: first person, third person from behind, third person from the front
    /// (looking back at you), and round again. In every mode: survival, passive and creative.
    ///
    /// The camera itself never leaves your eyes as far as the game is concerned - aiming, reach,
    /// the carried torch's light and everything else still work from there. It's only moved back
    /// for the moment it draws the picture (just before rendering, put back straight after), and
    /// pulled in closer where a block is in the way.
    ///
    /// Taking a hit (2026-10-25, user: "make taking damage jerk the camera in the opposite direction of the hit") jolts the
    /// picture the same way - only the picture, never where you aim: snapped away from where the blow came from (hit from in
    /// front the view kicks up and back, from the right it swings and tips left, a fall jolts it down), harder for a harder
    /// hit, and back in about half a second with a little bounce. A hurt with no direction (lava, hunger, drowning) dips it.
    /// </summary>
    public class ThirdPersonView : MonoBehaviour
    {
        /// <summary>0 first person, 1 from behind, 2 from the front.</summary>
        public static int Mode { get; private set; }
        /// <summary>How far the camera is from your eyes right now (blocks; 0 in first person).</summary>
        public static float CameraDistance { get; private set; }

        [Tooltip("How far back the third-person camera sits (blocks).")]
        public float distance = 4f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Mode = 0; CameraDistance = 0f; }

        Camera cam;
        float curDist;
        bool moved;
        Vector3 savedPos;
        Quaternion savedRot;
        readonly System.Collections.Generic.List<Light> lights = new System.Collections.Generic.List<Light>();
        Vector3[] lightPos = new Vector3[0];
        Quaternion[] lightRot = new Quaternion[0];

        void Awake() => cam = GetComponentInChildren<Camera>();

        // ---- the hit's jolt ----
        const float JoltFor = 0.6f, JoltUp = 0.05f;
        float joltSeen = -10f, joltAt = -10f;
        Vector3 joltEuler;   // (degrees at the peak: + x looks down, + y turns right, + z tips left)
        void NoteHurt()
        {
            var stats = PlayerStats.Instance;
            if (stats == null || cam == null || stats.HurtAt <= joltSeen) return;
            joltSeen = stats.HurtAt;
            float k = Mathf.Clamp(3f + 1.5f * stats.HurtAmount, 4f, 12f);
            if (stats.HurtHasSource)
            {
                Vector3 push = cam.transform.position - stats.HurtFrom;   // (away from the blow)
                if (push.sqrMagnitude < 1e-6f) push = -cam.transform.forward;
                Vector3 p = Quaternion.Inverse(cam.transform.rotation) * push.normalized;
                joltEuler = new Vector3((p.z + 0.6f * p.y) * k, p.x * 0.7f * k, -p.x * 0.6f * k);
            }
            else joltEuler = new Vector3(0.5f * k, 0f, (Random.value < 0.5f ? -0.4f : 0.4f) * k);
            joltAt = Time.time;
        }
        Quaternion JoltRot()
        {
            float t = Time.time - joltAt;
            if (t < 0f || t > JoltFor) return Quaternion.identity;
            float f = t < JoltUp ? t / JoltUp : Mathf.Exp(-(t - JoltUp) * 8f) * Mathf.Cos((t - JoltUp) * 10f);   // (snapped there, then back with a small bounce)
            return Quaternion.Euler(joltEuler * f);
        }
        // first person: the jolt turned onto the picture (after FollowBody's bob)
        void ApplyJolt()
        {
            var q = JoltRot();
            if (q == Quaternion.identity) return;
            var t = cam.transform;
            if (!moved)
            {
                savedPos = t.position;
                savedRot = t.rotation;
                cam.GetComponentsInChildren(lights);
                if (lightPos.Length != lights.Count) { lightPos = new Vector3[lights.Count]; lightRot = new Quaternion[lights.Count]; }
                for (int i = 0; i < lights.Count; i++) { lightPos[i] = lights[i].transform.position; lightRot[i] = lights[i].transform.rotation; }
                moved = true;
            }
            t.rotation = t.rotation * q;
            for (int i = 0; i < lights.Count; i++)
                if (lights[i] != null) lights[i].transform.SetPositionAndRotation(lightPos[i], lightRot[i]);   // (a carried torch's light stays put)
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeforeDraw;
            RenderPipelineManager.endCameraRendering += AfterDraw;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeforeDraw;
            RenderPipelineManager.endCameraRendering -= AfterDraw;
            PutBack();
        }

        void Update()
        {
            NoteHurt();
            var kb = Keyboard.current;
            // (in every mode: survival, passive and creative)
            if (kb == null || MainMenu.BlocksInput || Inventory.Busy) return;
            if (kb.f5Key.wasPressedThisFrame)
            {
                Mode = (Mode + 1) % 3;
                curDist = 0.3f;   // (eases out from your head)
                var inv = Inventory.Instance;
                if (inv != null) inv.Say(Mode == 0 ? "first person" : Mode == 1 ? "third person" : "third person (front)");
            }
        }

        void BeforeDraw(ScriptableRenderContext ctx, Camera c)
        {
            if (cam == null || c != cam) return;
            PutBack();   // (in case a draw's end was ever missed)
            if (MainMenu.IsOpen) { CameraDistance = 0f; return; }
            if (Mode == 0) { CameraDistance = 0f; FollowBody(); ApplyJolt(); return; }
            var t = cam.transform;
            savedPos = t.position;
            savedRot = t.rotation;
            // lights carried on the camera (the held torch) stay at your eyes
            cam.GetComponentsInChildren(lights);
            if (lightPos.Length != lights.Count) { lightPos = new Vector3[lights.Count]; lightRot = new Quaternion[lights.Count]; }
            for (int i = 0; i < lights.Count; i++) { lightPos[i] = lights[i].transform.position; lightRot[i] = lights[i].transform.rotation; }
            moved = true;

            Vector3 eye = savedPos, fwd = savedRot * Vector3.forward;
            Vector3 dir = Mode == 1 ? -fwd : fwd;
            float want = Clear(eye, dir, distance);
            curDist = want < curDist ? want : Mathf.MoveTowards(curDist, want, 10f * Time.unscaledDeltaTime);
            Quaternion rot = (Mode == 1 ? savedRot : Quaternion.LookRotation(-fwd, savedRot * Vector3.up)) * JoltRot();   // (a hit's jolt, 2026-10-25)
            CameraDistance = curDist;
            t.SetPositionAndRotation(eye + dir * curDist, rot);
            for (int i = 0; i < lights.Count; i++)
                if (lights[i] != null) lights[i].transform.SetPositionAndRotation(lightPos[i], lightRot[i]);
        }

        // First person: the picture is drawn from the body's own eyes, so the view rises and falls
        // with each step, dips into a crouch and goes down and up through hands and knees with the
        // body. (Only the picture: aiming still works from the steady eye.) Not into a block.
        void FollowBody()
        {
            Vector3 off = PlayerModel.EyeOffset;
            if (off.sqrMagnitude < 1e-8f) return;
            var t = cam.transform;
            var world = BlockWorld.Instance;
            if (world != null && Blocked(world, t.position + off)) return;
            savedPos = t.position;
            savedRot = t.rotation;
            cam.GetComponentsInChildren(lights);
            if (lightPos.Length != lights.Count) { lightPos = new Vector3[lights.Count]; lightRot = new Quaternion[lights.Count]; }
            for (int i = 0; i < lights.Count; i++) { lightPos[i] = lights[i].transform.position; lightRot[i] = lights[i].transform.rotation; }
            moved = true;
            t.position = savedPos + off;
            for (int i = 0; i < lights.Count; i++)
                if (lights[i] != null) lights[i].transform.SetPositionAndRotation(lightPos[i], lightRot[i]);
        }

        void AfterDraw(ScriptableRenderContext ctx, Camera c)
        {
            if (c == cam) PutBack();
        }

        void PutBack()
        {
            if (!moved || cam == null) return;
            moved = false;
            cam.transform.SetPositionAndRotation(savedPos, savedRot);
            for (int i = 0; i < lights.Count; i++)
                if (lights[i] != null) lights[i].transform.SetPositionAndRotation(lightPos[i], lightRot[i]);
        }

        // how far the camera can go from the eye this way before a block is in the way
        static float Clear(Vector3 eye, Vector3 dir, float max)
        {
            var world = BlockWorld.Instance;
            if (world == null) return max;
            const float step = 0.05f, margin = 0.2f;
            for (float s = step; s <= max; s += step)
                if (Blocked(world, eye + dir * s)) return Mathf.Max(0.1f, s - margin);
            return max;
        }

        // a small box round the camera touching anything solid?
        static bool Blocked(BlockWorld world, Vector3 p)
        {
            const float r = 0.12f;
            for (int i = 0; i < 8; i++)
            {
                var q = p + new Vector3((i & 1) == 0 ? -r : r, (i & 2) == 0 ? -r : r, (i & 4) == 0 ? -r : r);
                if (world.IsSolid(Vector3Int.FloorToInt(q))) return true;
            }
            return false;
        }
    }
}
