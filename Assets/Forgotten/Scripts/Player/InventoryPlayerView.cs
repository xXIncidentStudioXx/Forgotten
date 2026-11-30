using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Forgotten.Player
{
    /// <summary>
    /// The player as they are, standing in the void on the inventory's page of what you wear.
    ///
    /// While the inventory is open, a small camera of its own looks at the player's real body (the
    /// PlayerModel - its pose, skin, held torches and rings, live) from in front and draws it into a
    /// texture the inventory shows in the void (Inventory.PlayerView). Only the body is drawn: for
    /// that camera's draw alone its parts are moved onto a layer of their own (PreviewLayer), the
    /// head shown even in first person, and lit as if under the open sky so it isn't lost in the
    /// dark of a cave; straight after, everything is put back as it was. The camera stays straight in
    /// front of the body (it doesn't follow the mouse: followMouse 0).
    ///
    /// Added to every PlayerController when a scene loads (like the body itself); it doesn't touch
    /// PlayerModel's code.
    /// </summary>
    [DefaultExecutionOrder(1000)]   // (after the body is posed for the frame)
    public class InventoryPlayerView : MonoBehaviour
    {
        /// <summary>The layer the body is moved onto while the preview camera draws it (nothing else is on it).</summary>
        public const int PreviewLayer = 31;
        [Tooltip("How far (degrees) the view swings round the figure toward the mouse, at the void's edge. 0: it stays still, straight on.")]
        public float followMouse = 0f;
        [Tooltip("How much room is left round the figure in the void (a share of its size).")]
        public float margin = 0.12f;

        Camera cam;
        RenderTexture rt;
        Transform modelRoot;
        readonly List<Renderer> parts = new List<Renderer>();
        // what each part was before the preview's draw changed it, to put back straight after
        readonly List<int> savedLayer = new List<int>();
        readonly List<bool> savedOff = new List<bool>();
        readonly List<ShadowCastingMode> savedShadows = new List<ShadowCastingMode>();
        readonly List<float> savedSky = new List<float>();
        MaterialPropertyBlock block;
        bool swapped;
        float swing, tilt;   // (eased toward the mouse)
        static readonly int SkyId = Shader.PropertyToID("_Sky");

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
            if (cam != null) cam.enabled = false;
            var inv = Inventory.Instance;
            if (inv != null && inv.PlayerView == rt) inv.PlayerView = null;
        }

        void OnDestroy()
        {
            if (cam != null) Destroy(cam.gameObject);
            if (rt != null) { rt.Release(); Destroy(rt); }
        }

        void LateUpdate()
        {
            var inv = Inventory.Instance;
            bool want = inv != null && Inventory.IsOpen && !Forgotten.Blocks.MainMenu.IsOpen;
            if (!want)
            {
                if (cam != null) cam.enabled = false;
                if (inv != null && inv.PlayerView == rt && rt != null) inv.PlayerView = null;
                return;
            }
            if (modelRoot == null) modelRoot = transform.Find("Player Model");
            if (modelRoot == null) return;   // (no body yet)
            var view = inv.PlayerViewRect;
            if (view.width < 4f || view.height < 4f) return;   // (not drawn yet: next frame)

            // the texture, the size the void is on screen (made again if that changes)
            int w = Mathf.Clamp(Mathf.RoundToInt(view.width), 4, 2048), h = Mathf.Clamp(Mathf.RoundToInt(view.height), 4, 2048);
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "Inventory Player View", antiAliasing = 4, filterMode = FilterMode.Bilinear };
                rt.Create();
                if (cam != null) cam.targetTexture = rt;
            }
            if (cam == null) MakeCamera();

            // the body's parts (found again each time: held torches and rings come and go)
            parts.Clear();
            modelRoot.GetComponentsInChildren(true, parts);
            if (parts.Count == 0) { cam.enabled = false; return; }

            // how big the body is right now (standing, crouched, lying...)
            Bounds b = default; bool any = false;
            foreach (var r in parts)
            {
                if (r == null || !r.gameObject.activeInHierarchy) continue;
                if (r.forceRenderingOff && r.shadowCastingMode != ShadowCastingMode.ShadowsOnly) continue;   // (rings not worn, and the like)
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            if (!any) { cam.enabled = false; return; }

            // the view swings round toward the mouse (so the figure seems to turn to look at it)
            float sx = 0f, sy = 0f;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                float guiY = Screen.height - mp.y;   // (GUI rects run down from the top)
                sx = Mathf.Clamp((mp.x - view.center.x) / (view.width * 1.5f), -1f, 1f);
                sy = Mathf.Clamp((guiY - view.center.y) / (view.height * 1.5f), -1f, 1f);
            }
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f);
            swing = Mathf.Lerp(swing, sx * followMouse, k);
            tilt = Mathf.Lerp(tilt, sy * followMouse * 0.4f, k);

            // from in front of the body, looking at its middle; far enough off that its depth fits
            var model = PlayerModel.Of(GetComponent<PlayerController>());
            float yaw = model != null ? model.BodyYaw : transform.eulerAngles.y;
            Quaternion look = Quaternion.Euler(-tilt, yaw + 180f + swing, 0f);   // (the body faces +z: we look back at it)
            Vector3 centre = b.center;
            float reach = b.extents.magnitude + 1f;
            cam.transform.SetPositionAndRotation(centre - look * Vector3.forward * reach, look);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = reach * 2f + 1f;
            // sized so all of it fits (it's drawn flat-on: orthographic), with a little room round it
            float aspect = (float)w / h;
            float half = Mathf.Max(b.extents.y, b.extents.magnitude * 0.55f);
            float halfW = Mathf.Max(b.extents.x, b.extents.z);
            cam.orthographicSize = Mathf.Max(half, halfW / Mathf.Max(0.1f, aspect)) * (1f + margin);
            cam.enabled = true;
            inv.PlayerView = rt;
        }

        void MakeCamera()
        {
            var go = new GameObject("Inventory Player View Camera");
            go.hideFlags = HideFlags.DontSave;
            cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.orthographic = true;
            cam.cullingMask = 1 << PreviewLayer;           // (only the body, moved there for this draw)
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0f, 0f, 0f, 0f);   // (clear: the void shows behind it)
            cam.depth = -100f;                              // (drawn before the screen's own camera)
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.targetTexture = rt;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.renderShadows = false;
                data.renderPostProcessing = false;
                data.antialiasing = UnityEngine.Rendering.Universal.AntialiasingMode.None;
                data.requiresColorOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
                data.requiresDepthOption = UnityEngine.Rendering.Universal.CameraOverrideOption.Off;
            }
        }

        // just before the preview camera draws: the body onto its own layer, all of it shown (the
        // head too, which first person hides), lit as under the open sky
        void BeforeDraw(ScriptableRenderContext ctx, Camera c)
        {
            if (cam == null || c != cam) return;
            PutBack();   // (in case a draw's end was ever missed)
            if (block == null) block = new MaterialPropertyBlock();
            savedLayer.Clear(); savedOff.Clear(); savedShadows.Clear(); savedSky.Clear();
            foreach (var r in parts)
            {
                if (r == null) { savedLayer.Add(0); savedOff.Add(true); savedShadows.Add(ShadowCastingMode.Off); savedSky.Add(-1f); continue; }
                savedLayer.Add(r.gameObject.layer);
                savedOff.Add(r.forceRenderingOff);
                savedShadows.Add(r.shadowCastingMode);
                // (-2: it had no property block at all - the body's parts, lit by their own materials since 2026-10-26 - and is
                // given none back, so the SRP Batcher can still draw it with the rest)
                bool hadBlock = r.HasPropertyBlock();
                r.GetPropertyBlock(block);
                bool hasSky = block.HasFloat(SkyId);
                savedSky.Add(!hadBlock ? -2f : hasSky ? block.GetFloat(SkyId) : -1f);

                r.gameObject.layer = PreviewLayer;
                // first person keeps the head and neck as a shadow only: show them here
                if (r.shadowCastingMode == ShadowCastingMode.ShadowsOnly) { r.forceRenderingOff = false; r.shadowCastingMode = ShadowCastingMode.Off; }
                block.SetFloat(SkyId, 1f);
                r.SetPropertyBlock(block);
            }
            swapped = true;
        }

        void AfterDraw(ScriptableRenderContext ctx, Camera c)
        {
            if (c == cam) PutBack();
        }

        void PutBack()
        {
            if (!swapped) return;
            swapped = false;
            if (block == null) block = new MaterialPropertyBlock();
            for (int i = 0; i < parts.Count && i < savedLayer.Count; i++)
            {
                var r = parts[i];
                if (r == null) continue;
                r.gameObject.layer = savedLayer[i];
                r.forceRenderingOff = savedOff[i];
                r.shadowCastingMode = savedShadows[i];
                if (savedSky[i] == -2f) { r.SetPropertyBlock(null); continue; }
                r.GetPropertyBlock(block);
                if (savedSky[i] >= 0f) block.SetFloat(SkyId, savedSky[i]);
                r.SetPropertyBlock(block);
            }
        }
    }

    /// <summary>Puts an InventoryPlayerView on the player whenever a scene loads.</summary>
    static class InventoryPlayerViewBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= OnLoaded;   // (once, even when play mode doesn't reload scripts)
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            foreach (var pc in Object.FindObjectsByType<PlayerController>())
                if (pc.GetComponent<InventoryPlayerView>() == null) pc.gameObject.AddComponent<InventoryPlayerView>();
        }
    }
}
