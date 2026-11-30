using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Pictures of things as you'd see them held up, three-quarters on, with nothing behind them:
    ///  - a block: the cube seen corner on from a little above - its top and two sides, the top
    ///    in full light and the sides a little darker, drawn pixel for pixel from its own textures
    ///    (a grass side with its dirt under the grass band, leaves with their gaps, the first frame
    ///    of lava and water);
    ///  - a flat thing (the test pickaxe): its pixel art pushed out into a little slab of blocks,
    ///    lit and photographed at the same angle as the torch's picture.
    /// Standing grass is a flat sprite even in the world, so it keeps its plain picture.
    /// Each picture is made once and kept.
    /// </summary>
    public static class ItemIcons
    {
        public const int Size = 64;

        static readonly Dictionary<BlockType, Texture2D> blocks = new Dictionary<BlockType, Texture2D>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { blocks.Clear(); pendingModels.Clear(); runner = null; }

        // Model icons are photographed with a camera, and a camera can't be rendered in the middle of drawing a frame
        // (from the inventory's OnGUI, URP throws "UniversalCameraData has already been created" and the inventory goes
        // undrawn - 2026-10-26, user: "creative mode doesn't load right, not letting me see the inventory"). So they're
        // put off: asked for while drawing, the block's queued and its flat picture shown meanwhile; at the start of the
        // next frame (Runner.Update, before anything's drawn) it's photographed and kept.
        static readonly HashSet<BlockType> pendingModels = new HashSet<BlockType>();
        static Runner runner;
        class Runner : MonoBehaviour
        {
            void Update()
            {
                if (pendingModels.Count == 0) return;
                var todo = new List<BlockType>(pendingModels);
                pendingModels.Clear();
                foreach (var b in todo) if (b != null && !blocks.ContainsKey(b)) blocks[b] = ModelIcon(b, Size);
            }
        }
        static void QueueModel(BlockType b)
        {
            pendingModels.Add(b);
            if (runner == null)
            {
                var go = new GameObject("Item Icon Camera Work") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }
        }

        // ------------------------------------------------------------ blocks

        /// <summary>The block's three-quarter picture (null for standing grass and the like, or if it can't be made).
        /// Rocks, flint and the like: their little model, photographed.</summary>
        public static Texture2D Block(BlockType b)
        {
            if (b == null) return null;
            if (blocks.TryGetValue(b, out var have)) return have;   // (null kept too: it isn't tried again)
            Texture2D icon = null;
            if (b.lying != LyingShape.None)
            {
                // rocks and flint: the pictures made ahead of time from their models (ItemIconArt, 2026-10-26, user: "I like
                // the icon in the artifact, let's use those") - nothing to photograph
                var art = ItemIconArt.ForBlock(b);   // (the deep stones' rocks their own pictures - 2026-10-31)
                if (art != null) { blocks[b] = art; return art; }
                // anything else lying about: its little model, photographed (the flat picture if it can't be) - next frame,
                // never now (see Runner); the flat picture till then
                QueueModel(b);
                return null;
            }
            else if (!b.cross)
            {
                // baked ahead of time (BlockIconArt, 2026-10-26, user: "let's bake all items' icons in the game, let's do that
                // always"); drawn here only for a block with no baked picture
                icon = BlockIconArt.For(b.id);
                if (icon != null) { blocks[b] = icon; return icon; }
                try { icon = Cube(b, Size); }
                catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't draw the icon for {b.name}: {e.Message}"); }
            }
            blocks[b] = icon;
            return icon;
        }

        // a face's pixels, as the shader would show them
        class Face
        {
            public Color[] px, under, mask;
            public int w, uw, mw;
            public Color tint = Color.white;
            public bool clip; public float cutoff = 0.5f;
            public float glow;

            public Color Sample(float u, float v)
            {
                Color c = At(px, w, u, v);
                if (under != null && mask != null && At(mask, mw, u, v).r < 0.5f) c = At(under, uw, u, v);
                c *= tint;
                if (clip) c.a = c.a < cutoff ? 0f : 1f;
                return c;
            }

            static Color At(Color[] p, int w, float u, float v)
            {
                int x = Mathf.Clamp((int)(u * w), 0, w - 1), y = Mathf.Clamp((int)(v * w), 0, w - 1);
                return p[y * w + x];
            }
        }

        static Face FaceOf(Material m)
        {
            if (m == null || m.mainTexture == null) return null;
            var f = new Face();
            f.px = ReadFirstFrame(m.mainTexture, out f.w);
            if (m.HasProperty("_BaseColor")) f.tint = m.GetColor("_BaseColor");
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f)
            {
                f.clip = true;
                if (m.HasProperty("_Cutoff")) f.cutoff = m.GetFloat("_Cutoff");
            }
            if (m.HasProperty("_Emission")) f.glow = m.GetFloat("_Emission");
            if (m.HasProperty("_HasUnder") && m.GetFloat("_HasUnder") > 0.5f)
            {
                var ut = m.HasProperty("_UnderTex") ? m.GetTexture("_UnderTex") : null;
                var mt = m.HasProperty("_UnderMask") ? m.GetTexture("_UnderMask") : null;
                if (ut != null && mt != null)
                {
                    f.under = ReadFirstFrame(ut, out f.uw);
                    f.mask = ReadFirstFrame(mt, out f.mw);
                }
            }
            return f;
        }

        // the bottom square of a texture (a single frame of an animated one), readable whatever its import settings
        static Color[] ReadFirstFrame(Texture t, out int w)
        {
            w = Mathf.Max(1, t.width);
            var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            var before = RenderTexture.active;
            Texture2D copy = null;
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(w, w, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, w, Mathf.Min(w, t.height)), 0, 0);
                copy.Apply(false);
                return copy.GetPixels();
            }
            finally
            {
                RenderTexture.active = before;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null) Object.Destroy(copy);
            }
        }

        // The cube corner on: a hexagon filling the picture, its top a diamond twice as wide as it
        // is tall over two side faces half the picture high.
        static Texture2D Cube(BlockType b, int n)
        {
            var top = FaceOf(b.MaterialForFace(2));
            var side = FaceOf(b.MaterialForFace(0));
            if (side == null) return null;
            if (top == null) top = side;

            float h = n * 0.25f, half = n * 0.5f;
            // a short block (a slab) is drawn as short as it is: its top lower, its sides cut down
            // (the bottom of their texture kept, as in the world)
            float tall = b.liquid || b.cross ? 1f : Mathf.Clamp(b.height, 0.05f, 1f), drop = half * (1f - tall);
            // each face: a corner, and the two edges from it (in pixels, down from the top)
            var faces = new[]
            {
                (f: top,  o: new Vector2(half, drop),       a: new Vector2(half, h),  b: new Vector2(-half, h),       shade: 1f,    upright: false),
                (f: side, o: new Vector2(0f, h + drop),     a: new Vector2(half, h),  b: new Vector2(0f, half * tall), shade: 0.88f, upright: true),
                (f: side, o: new Vector2(half, 2*h + drop), a: new Vector2(half, -h), b: new Vector2(0f, half * tall), shade: 0.76f, upright: true),
            };

            var pixels = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                Color c = Color.clear;
                foreach (var fc in faces)
                {
                    Vector2 d = p - fc.o;
                    float det = fc.a.x * fc.b.y - fc.a.y * fc.b.x;
                    float s = (d.x * fc.b.y - d.y * fc.b.x) / det;
                    float t = (fc.a.x * d.y - fc.a.y * d.x) / det;
                    if (s < 0f || s >= 1f || t < 0f || t >= 1f) continue;
                    // (sides are upright: the face's top edge is the texture's top)
                    Color tc = fc.upright ? fc.f.Sample(s, (1f - t) * tall) : fc.f.Sample(s, t);
                    if (tc.a <= 0.01f) continue;   // (a gap in leaves: look further in)
                    float shade = Mathf.Max(fc.shade, fc.f.glow);   // (lava glows the same all round)
                    // (lifted: the world's textures are dark, made to be lit - an icon has no light of its own)
                    c = new Color(Lift(tc.r) * shade, Lift(tc.g) * shade, Lift(tc.b) * shade, tc.a);
                    break;
                }
                pixels[(n - 1 - y) * n + x] = c;   // (texture rows run upwards)
            }
            var icon = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                name = b.name + " Icon",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            icon.SetPixels32(pixels);
            icon.Apply(false);
            return icon;
        }

        /// <summary>How much block icons are brightened (1: as the texture is; more: the darks lifted most).</summary>
        public static float IconLift = 1.45f;
        // the darks lifted most, the lights hardly at all (a gamma curve, then a little gain), so dark
        // stone reads in a dark slot without the bright blocks washing out
        static float Lift(float v) => Mathf.Clamp01(Mathf.Pow(Mathf.Clamp01(v), 1f / IconLift) * 1.05f);

        // ------------------------------------------------------------ flat things, pushed out

        /// <summary>
        /// Pixel art (readable) built into a slab of little blocks, one per pixel, and photographed
        /// three-quarters on like the torch. Null if it can't be (the caller keeps the flat picture).
        /// </summary>
        public static Texture2D Slab(Texture2D art, string name, int size = Size, float thickness = 1.5f)
        {
            if (art == null) return null;
            GameObject stage = null;
            RenderTexture rt = null;
            Mesh mesh = null;
            Material mat = null;
            var before = RenderTexture.active;
            try
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                if (shader == null) return null;
                mesh = SlabMesh(art, thickness);
                mat = new Material(shader) { mainTexture = art };
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

                stage = new GameObject(name + " Icon Stage");
                stage.transform.position = new Vector3(0f, -5100f, 0f);
                var model = new GameObject(name);
                model.transform.SetParent(stage.transform, false);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = model.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Vector3 middle = stage.transform.TransformPoint(0.5f, 0.5f, 0f);

                // the same warm light as the torch's picture, and a faint cool one from the other side
                Point(stage.transform, middle + new Vector3(-0.8f, 0.9f, -0.7f), 2.6f, new Color(1f, 0.9f, 0.78f));
                Point(stage.transform, middle + new Vector3(0.9f, 0.1f, -0.8f), 0.9f, new Color(0.75f, 0.8f, 0.9f));

                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = middle + new Vector3(-0.75f, 0.42f, -1f) * 2f;
                cam.transform.LookAt(middle);
                cam.orthographic = true;
                cam.orthographicSize = 0.52f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 8f;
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
                    name = name + " Icon",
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
                Debug.LogWarning($"[Forgotten] Couldn't render the {name} icon ({e.Message}); using the flat one.");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (stage != null) Object.Destroy(stage);
                if (mesh != null) Object.Destroy(mesh);
                if (mat != null) Object.Destroy(mat);
            }
        }

        // ------------------------------------------------------------ little models (rocks, flint)

        /// <summary>
        /// A thing lying on the ground (BlockType.lying): its model (LyingModels.ItemMesh), coloured
        /// from its own texture, photographed from above and to the side so its top and one side show,
        /// lit like the torch's picture. Null if it can't be (the caller keeps the flat picture).
        /// </summary>
        static Texture2D ModelIcon(BlockType b, int size)
        {
            var tex = b.material != null ? b.material.mainTexture : null;
            if (tex == null) return null;
            GameObject stage = null;
            RenderTexture rt = null;
            Mesh mesh = null;
            Material mat = null;
            var before = RenderTexture.active;
            try
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit");
                if (shader == null) return null;
                mesh = LyingModels.ItemMesh(b.lying, b.lyingSize, b.name);
                if (mesh == null) return null;
                mat = new Material(shader) { mainTexture = tex };
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0f);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

                stage = new GameObject(b.name + " Icon Stage");
                stage.transform.position = new Vector3(0f, -5200f, 0f);
                var model = new GameObject(b.name);
                model.transform.SetParent(stage.transform, false);
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = model.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                Vector3 middle = stage.transform.TransformPoint(mesh.bounds.center);

                // a warm light from above and to the left, a faint cool one from the other side
                Point(stage.transform, middle + new Vector3(-0.7f, 1.1f, -0.6f), 3.2f, new Color(1f, 0.9f, 0.78f));
                Point(stage.transform, middle + new Vector3(0.9f, 0.3f, -0.8f), 1.0f, new Color(0.75f, 0.8f, 0.9f));

                var cam = new GameObject("Icon Camera").AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetParent(stage.transform, false);
                cam.transform.position = middle + new Vector3(-0.7f, 0.95f, -1f) * 2f;   // (looking down on it at about 35 degrees)
                cam.transform.LookAt(middle);
                cam.orthographic = true;
                cam.orthographicSize = 0.6f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 8f;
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
                    name = b.name + " Icon",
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
                Debug.LogWarning($"[Forgotten] Couldn't render the {b.name} icon ({e.Message}); using the flat one.");
                return null;
            }
            finally
            {
                RenderTexture.active = before;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (stage != null) Object.Destroy(stage);
                if (mesh != null) Object.Destroy(mesh);
                if (mat != null) Object.Destroy(mat);
            }
        }

        static void Point(Transform parent, Vector3 at, float intensity, Color color)
        {
            var l = new GameObject("Icon Light").AddComponent<Light>();
            l.transform.SetParent(parent, false);
            l.transform.position = at;
            l.type = LightType.Point;
            l.range = 4f;
            l.intensity = intensity;
            l.color = color;
            l.shadows = LightShadows.None;
        }

        /// <summary>A readable copy of a picture (its first frame, if it's a strip of them), no bigger
        /// than max pixels across: point-sampled down if it is. Null if it can't be read.</summary>
        public static Texture2D Readable(Texture t, int max)
        {
            if (t == null) return null;
            var px = ReadFirstFrame(t, out int w);
            int step = Mathf.Max(1, Mathf.CeilToInt(w / (float)Mathf.Max(1, max)));
            int n = Mathf.Max(1, w / step);
            var out_ = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    out_[y * n + x] = px[(y * step) * w + x * step];
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = t.name + " Readable", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(out_);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Pixel art (readable) as a slab of little blocks, one per solid pixel, spanning 0 - 1
        /// across and up (each face coloured by its pixel).</summary>
        public static Mesh PixelSlab(Texture2D art, float thickness) => art == null ? null : SlabMesh(art, thickness);

        // one little block per solid pixel; faces between two solid pixels left out
        static Mesh SlabMesh(Texture2D art, float thickness)
        {
            int w = art.width, h = art.height;
            var px = art.GetPixels32();
            bool Solid(int x, int y) => x >= 0 && y >= 0 && x < w && y < h && px[y * w + x].a > 127;
            float sx = 1f / w, sy = 1f / h, dz = thickness / w * 0.5f;
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 uv)
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                for (int k = 0; k < 4; k++) { norms.Add(n); uvs.Add(uv); }
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
                tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
            }

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (!Solid(x, y)) continue;
                var uv = new Vector2((x + 0.5f) * sx, (y + 0.5f) * sy);   // (every face: the colour of its pixel)
                float x0 = x * sx, x1 = x0 + sx, y0 = y * sy, y1 = y0 + sy;
                // front (towards the camera, -z) and back; wound clockwise as seen from outside
                Quad(new Vector3(x0, y0, -dz), new Vector3(x0, y1, -dz), new Vector3(x1, y1, -dz), new Vector3(x1, y0, -dz), Vector3.back, uv);
                Quad(new Vector3(x1, y0, dz), new Vector3(x1, y1, dz), new Vector3(x0, y1, dz), new Vector3(x0, y0, dz), Vector3.forward, uv);
                if (!Solid(x - 1, y)) Quad(new Vector3(x0, y0, dz), new Vector3(x0, y1, dz), new Vector3(x0, y1, -dz), new Vector3(x0, y0, -dz), Vector3.left, uv);
                if (!Solid(x + 1, y)) Quad(new Vector3(x1, y0, -dz), new Vector3(x1, y1, -dz), new Vector3(x1, y1, dz), new Vector3(x1, y0, dz), Vector3.right, uv);
                if (!Solid(x, y + 1)) Quad(new Vector3(x0, y1, -dz), new Vector3(x0, y1, dz), new Vector3(x1, y1, dz), new Vector3(x1, y1, -dz), Vector3.up, uv);
                if (!Solid(x, y - 1)) Quad(new Vector3(x0, y0, dz), new Vector3(x0, y0, -dz), new Vector3(x1, y0, -dz), new Vector3(x1, y0, dz), Vector3.down, uv);
            }
            var mesh = new Mesh { name = art.name + " Slab" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
