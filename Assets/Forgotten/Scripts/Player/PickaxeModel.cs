using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The test pickaxe as a little model: a wooden handle with a dark grip and an iron knob at its
    /// foot, and an iron head across its top - a collar round the handle and an arm out to either
    /// side, each in three steps that narrow and dip to a point, so the head curves down like a
    /// pick's. Plain boxes, like the torch. About 0.65 of a block across and 0.63 tall.
    ///
    /// Used for its pictures for now (the inventory and the hand); RenderIcon photographs it
    /// three-quarters on, at the same angle as the torch, leaning so the head is up and to the right.
    /// </summary>
    public static class PickaxeModel
    {
        // the parts: name, middle, size, and what they're made of (0 wood, 1 grip, 2 iron)
        static readonly (string name, Vector3 at, Vector3 size, int mat)[] Parts =
        {
            ("Handle", new Vector3(0f, 0.30f, 0f),     new Vector3(0.05f, 0.60f, 0.05f), 0),
            ("Grip",   new Vector3(0f, 0.10f, 0f),     new Vector3(0.062f, 0.13f, 0.062f), 1),
            ("Knob",   new Vector3(0f, 0.015f, 0f),    new Vector3(0.06f, 0.03f, 0.06f), 2),
            ("Collar", new Vector3(0f, 0.585f, 0f),    new Vector3(0.09f, 0.10f, 0.085f), 2),
            ("Arm R1", new Vector3(0.095f, 0.60f, 0f), new Vector3(0.10f, 0.064f, 0.06f), 2),
            ("Arm R2", new Vector3(0.18f, 0.585f, 0f), new Vector3(0.075f, 0.052f, 0.05f), 2),
            ("Arm R3", new Vector3(0.245f, 0.562f, 0f), new Vector3(0.06f, 0.042f, 0.04f), 2),
            ("Tip R",  new Vector3(0.295f, 0.535f, 0f), new Vector3(0.045f, 0.032f, 0.03f), 2),
            ("Arm L1", new Vector3(-0.095f, 0.60f, 0f), new Vector3(0.10f, 0.064f, 0.06f), 2),
            ("Arm L2", new Vector3(-0.18f, 0.585f, 0f), new Vector3(0.075f, 0.052f, 0.05f), 2),
            ("Arm L3", new Vector3(-0.245f, 0.562f, 0f), new Vector3(0.06f, 0.042f, 0.04f), 2),
            ("Tip L",  new Vector3(-0.295f, 0.535f, 0f), new Vector3(0.045f, 0.032f, 0.03f), 2),
        };

        static Material[] mats;
        static Mesh cube;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { mats = null; cube = null; }

        static Material[] Materials()
        {
            if (mats != null && mats[0] != null) return mats;
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) return null;
            var wood = Resources.Load<Texture2D>("Torch/Torch_Wood");
            Material Make(string name, Texture tex, Color tint, float smooth, float metal)
            {
                var m = new Material(shader) { name = "Pickaxe " + name, color = tint };
                if (tex != null) m.mainTexture = tex;
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
                return m;
            }
            mats = new[]
            {
                Make("Wood", wood, Color.white, 0.05f, 0f),
                Make("Grip", wood, new Color(0.42f, 0.32f, 0.26f), 0.1f, 0f),   // (the wood, dark with handling)
                Make("Iron", IronTexture(), Color.white, 0.35f, 0.2f),
            };
            return mats;
        }

        // worn grey iron: a little noise, darker towards the edges of each face
        static Texture2D IronTexture()
        {
            const int n = 16;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Pickaxe Iron", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var px = new Color32[n * n];
            var rng = new System.Random(1234);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int edge = Mathf.Min(Mathf.Min(x, n - 1 - x), Mathf.Min(y, n - 1 - y));
                float v = 0.5f + (float)rng.NextDouble() * 0.1f - (edge == 0 ? 0.1f : 0f);
                byte b = (byte)(Mathf.Clamp01(v) * 255f);
                px[y * n + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 6), 255);
            }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        static Mesh Cube()
        {
            if (cube != null) return cube;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube = go.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(go);
            return cube;
        }

        /// <summary>Builds the pickaxe under parent (its foot at the parent's origin, handle up its y).</summary>
        public static Transform Build(Transform parent)
        {
            var m = Materials();
            var model = new GameObject("Pickaxe").transform;
            model.SetParent(parent, false);
            if (m == null) return model;
            foreach (var p in Parts)
            {
                var go = new GameObject(p.name);
                go.transform.SetParent(model, false);
                go.transform.localPosition = p.at;
                go.transform.localScale = p.size;
                go.AddComponent<MeshFilter>().sharedMesh = Cube();
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m[p.mat];
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return model;
        }

        /// <summary>A picture of the pickaxe, three-quarters on, nothing behind it (null if it can't be made).
        /// upright: standing straight up as a T, filling the picture (for the inventory); otherwise leaning,
        /// the head up and to the right (for the hand).</summary>
        public static Texture2D RenderIcon(int size = 64, bool upright = false)
        {
            GameObject stage = null;
            RenderTexture rt = null;
            var before = RenderTexture.active;
            try
            {
                if (Materials() == null) return null;
                stage = new GameObject("Pickaxe Icon Stage");
                stage.transform.position = new Vector3(0f, -5200f, 0f);
                var holder = new GameObject("Holder").transform;
                holder.SetParent(stage.transform, false);
                // broadside to the camera, leaning so the head is up and to the right
                holder.localRotation = Quaternion.Euler(0f, 45f, 0f) * Quaternion.Euler(0f, 0f, upright ? 0f : -35f);
                Build(holder);
                Vector3 middle = holder.TransformPoint(0f, upright ? 0.315f : 0.33f, 0f);

                // the same warm light as the torch's picture, and a faint cool one from the other side
                AddLight(stage.transform, middle + new Vector3(-0.55f, 0.75f, -0.25f), 2.4f, new Color(1f, 0.9f, 0.78f));
                AddLight(stage.transform, middle + new Vector3(0.7f, 0.1f, -0.6f), 0.8f, new Color(0.75f, 0.8f, 0.9f));

                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = middle + new Vector3(-1f, 0.42f, -1f);
                cam.transform.LookAt(middle);
                cam.orthographic = true;
                cam.orthographicSize = upright ? 0.345f : 0.42f;   // (upright: the T from edge to edge)
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 4f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                cam.allowHDR = false;
                cam.allowMSAA = false;

                rt = RenderTexture.GetTemporary(size, size, 24, RenderTextureFormat.ARGB32);
                rt.filterMode = FilterMode.Point;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var icon = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    name = "Test Pickaxe Icon",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                icon.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                icon.Apply();
                cam.targetTexture = null;
                return icon;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Couldn't render the pickaxe icon ({e.Message}); using the drawn one.");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (stage != null) Object.Destroy(stage);
            }
        }

        static void AddLight(Transform parent, Vector3 at, float intensity, Color color)
        {
            var l = new GameObject("Icon Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = at;
            l.type = LightType.Point;
            l.range = 3f;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
        }
    }
}
