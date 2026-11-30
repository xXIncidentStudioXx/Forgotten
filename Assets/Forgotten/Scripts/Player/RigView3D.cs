using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Forgotten.Player
{
    /// <summary>
    /// The 3D view on a campfire's OVER THE FIRE page (2026-11-02 19:41, user: "ok lets make a 3d mode for the smoker and fire spit"; chose a
    /// live 3D view on the page as well as a preview page): a copy of the open campfire - its teepee (or ash), its flame when it's lit, its
    /// Spit Roaster or Smoker Stick and the meat on it, built of the real models (CampfireModel, TorchModel, CampfireRigs.Show) - on a stage
    /// far below the world on a layer of its own (Layer), drawn by a camera of its own into a render texture that Inventory draws in the
    /// page's hollow (Inventory.RigViewFire / RigViewRect, as the player's view in what-you-wear's void). Rebuilt when what's on the fire
    /// changes. The camera stands in front of it and a little above, the rod running across the picture, and turns slowly to and fro so it
    /// reads as solid; the meat places' spots in the picture (Meat) are worked out each frame so the page can put its places over them.
    /// On the Campfires object (added in its Awake).
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public class RigView3D : MonoBehaviour
    {
        /// <summary>The stage's layer (the player's view uses 31).</summary>
        public const int Layer = 30;
        public static RigView3D Instance { get; private set; }
        /// <summary>The picture, while the page is showing it (else null).</summary>
        public Texture Texture => shown ? rt : null;
        /// <summary>Where each meat place's middle is in the picture (0 - 1 across, 0 - 1 down from its top), and how big a cut there looks
        /// (its share of the picture's height).</summary>
        public readonly Vector2[] Meat = new Vector2[CampfireRigs.Places];
        public float MeatSize { get; private set; }

        static readonly Vector3 StageAt = new Vector3(0f, -5300f, 0f);
        Camera cam;
        RenderTexture rt;
        Transform stage, built;
        Light glow, fill;
        int builtHash = int.MinValue;
        bool shown;

        void Awake() => Instance = this;
        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (cam != null) Destroy(cam.gameObject);
            if (stage != null) Destroy(stage.gameObject);
            if (rt != null) { rt.Release(); Destroy(rt); }
        }

        void LateUpdate()
        {
            var inv = Inventory.Instance;
            var f = inv != null ? inv.RigViewFire : null;
            var view = inv != null ? inv.RigViewRect : default;
            if (f == null || !Inventory.IsOpen || view.width < 8f || view.height < 8f)
            {
                if (cam != null) cam.enabled = false;
                if (stage != null && stage.gameObject.activeSelf) stage.gameObject.SetActive(false);
                shown = false;
                return;
            }
            int w = Mathf.Clamp(Mathf.RoundToInt(view.width), 8, 1024), h = Mathf.Clamp(Mathf.RoundToInt(view.height), 8, 1024);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Campfire Rig View", antiAliasing = 4, filterMode = FilterMode.Bilinear };
                rt.Create();
                if (cam != null) cam.targetTexture = rt;
            }
            if (stage == null) MakeStage();
            stage.gameObject.SetActive(true);
            int hash = Hash(f);
            if (hash != builtHash || built == null) Build(f, hash);
            glow.enabled = f.lit;
            if (f.lit) glow.intensity = 2.2f + 0.35f * Mathf.Sin(Time.unscaledTime * 9.1f) + 0.2f * Mathf.Sin(Time.unscaledTime * 23.7f);

            // the camera: in front, a little above, swinging slowly to and fro; framing the fire and its rig
            bool smoker = f.rig == CampfireRigs.Smoker;
            float top = f.rig == CampfireRigs.None ? 0.7f : smoker ? 1.25f : 0.85f;
            Vector3 centre = StageAt + new Vector3(0f, top * 0.5f, 0f);
            float yaw = Mathf.Sin(Time.unscaledTime * 0.35f) * 14f;
            var look = Quaternion.Euler(16f, yaw, 0f);
            cam.transform.SetPositionAndRotation(centre - look * Vector3.forward * 4f, look);
            float aspect = (float)w / h;
            cam.orthographicSize = Mathf.Max(top * 0.62f + 0.08f, 0.68f / Mathf.Max(0.1f, aspect));
            cam.enabled = true;
            shown = true;
            // where the meat places are in the picture
            for (int k = 0; k < CampfireRigs.Places; k++)
            {
                var vp = cam.WorldToViewportPoint(StageAt + CampfireRigs.MeatAt(f.rig, k));
                Meat[k] = new Vector2(vp.x, 1f - vp.y);
            }
            MeatSize = 0.22f / (cam.orthographicSize * 2f);
        }

        void MakeStage()
        {
            stage = new GameObject("Campfire Rig View Stage").transform;
            stage.gameObject.hideFlags = HideFlags.DontSave;
            stage.position = StageAt;
            // a patch of dark ground under it, so it doesn't hang in nothing
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(ground.GetComponent<Collider>());
            ground.name = "Ground";
            ground.transform.SetParent(stage, false);
            ground.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            ground.transform.localScale = new Vector3(1.5f, 0.1f, 1.1f);
            var gm = new Material(CampfireRigs.Mats()[0]) { name = "Rig View Ground" };
            if (gm.HasProperty("_BaseMap")) gm.SetTexture("_BaseMap", Texture2D.whiteTexture);
            gm.mainTexture = Texture2D.whiteTexture;
            var gc = new Color(0.13f, 0.11f, 0.09f);
            if (gm.HasProperty("_BaseColor")) gm.SetColor("_BaseColor", gc);
            if (gm.HasProperty("_Color")) gm.SetColor("_Color", gc);
            ground.GetComponent<MeshRenderer>().sharedMaterial = gm;
            ground.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ground.layer = Layer;
            // the fire's own warm light, and a dim cool fill so it can be seen unlit
            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(stage, false);
            glow.transform.localPosition = new Vector3(0f, 0.45f, -0.15f);
            glow.type = LightType.Point; glow.range = 4f; glow.color = new Color(1f, 0.62f, 0.3f); glow.shadows = LightShadows.None;
            glow.cullingMask = 1 << Layer;
            fill = new GameObject("Fill").AddComponent<Light>();
            fill.transform.SetParent(stage, false);
            fill.transform.localPosition = new Vector3(-0.8f, 1.4f, -1.2f);
            fill.type = LightType.Point; fill.range = 5f; fill.intensity = 1.1f; fill.color = new Color(0.75f, 0.8f, 0.95f); fill.shadows = LightShadows.None;
            fill.cullingMask = 1 << Layer;

            var go = new GameObject("Campfire Rig View Camera");
            go.hideFlags = HideFlags.DontSave;
            cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);   // (clear: the hollow's dark shows behind it)
            cam.depth = -100f;
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 10f;
            cam.allowHDR = false; cam.allowMSAA = true;
            cam.targetTexture = rt;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.requiresColorOption = CameraOverrideOption.Off;
                data.requiresDepthOption = CameraOverrideOption.Off;
            }
        }

        static int Hash(Campfires.Fire f) => System.HashCode.Combine(f.lit, f.burnt, f.sticks, CampfireRigs.Hash(f));

        void Build(Campfires.Fire f, int hash)
        {
            builtHash = hash;
            if (built != null) { built.gameObject.SetActive(false); Destroy(built.gameObject); }
            built = new GameObject("Fire").transform;
            built.SetParent(stage, false);
            CampfireModel.Build(built, f.lit, f.burnt, f.sticks);
            if (f.lit) TorchModel.BuildFlame(built, new Vector3(0f, 0.04f, 0f), CampfireModel.FlameScale);
            CampfireRigs.Show(f, built);
            foreach (var t in built.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            foreach (var l in built.GetComponentsInChildren<Light>(true)) l.cullingMask = 1 << Layer;
            CampfireModel.SetSky(built, 1f);
        }
    }
}
