using System.IO;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The player's skin: a 128 x 128 picture the player paints themselves, kept as
    /// <c>Skin/skin.png</c> in the game's own folder (Application.persistentDataPath - on Windows
    /// %USERPROFILE%\AppData\LocalLow\DefaultCompany\Forgotten\Skin). The first time the game
    /// runs it puts the starter skin there, with <c>template.png</c> (every part's faces
    /// colour-coded), <c>guide.png</c> (the same 8x bigger with every part and face named) and a
    /// readme beside it. Save over skin.png in any paint program and the body updates in a second,
    /// while you play. The starter files ship in Resources/Player as .bytes (PNG bytes kept exact,
    /// with no texture import in the way).
    ///
    /// Normal map (the skin's bumps under the light): <c>Skin/skin_normal.png</c> if the player
    /// has made one; otherwise the shipped one while skin.png is the untouched starter; otherwise
    /// none here (<see cref="Normal"/> is null) and PlayerModel makes one from the skin's own shading.
    ///
    /// The same sheet paints the jewellery box hidden in his chest (2026-10-25, HiddenChest): three more unfolded boxes in the empty
    /// corner at the bottom right. Not a layout change - nothing else moved, so the layout stays 8; a skin painted before has nothing
    /// there and the box keeps its own look till something is.
    /// </summary>
    public static class PlayerSkin
    {
        public const int Size = 128;
        /// <summary>Which arrangement of the parts on the skin this is. Raised whenever parts move (2: the
        /// wider waist, 2026-10-22; 3: a fitter build, 2026-10-22; 4: neck, waist and hips a pixel thicker,
        /// hips moved 2 px right, neck deeper and moved, feet wider, 2026-10-22; 5: neck 2 px taller, 2026-10-22; 6: thighs and shins a pixel taller, everything below the thighs a row down, 2026-10-22; 7: everything repacked, mid section 9 x 12 and hips 9 tall, 2026-10-22); a skin.png made for an older one is put aside and the starter
        /// written (an unpainted old starter is simply replaced).</summary>
        public const int LayoutVersion = 8;

        public static string Folder => Path.Combine(Application.persistentDataPath, "Skin");
        public static string SkinPath => Path.Combine(Folder, "skin.png");
        public static string NormalPath => Path.Combine(Folder, "skin_normal.png");

        // Pixel hash (see PixelHash) of the starter skin shipped now: while skin.png is exactly
        // this, the shipped normal map goes with it.
        const string StarterHash = "6e0f6201c93f92f0c2c2ce2e4cdf3703";   // the wanderer, layout 8, without the painted rope belt and the stray pixel on the back (2026-10-27)

        static Texture2D tex, normal;
        static System.DateTime stamp, normalStamp;
        static float nextCheck;
        static bool filesMade;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { tex = null; normal = null; stamp = default; normalStamp = default; nextCheck = 0f; filesMade = false; }

        /// <summary>The skin to draw the body with (the painted one, or the starter if that can't be read).</summary>
        public static Texture2D Texture
        {
            get
            {
                if (tex == null) Load(false);
                return tex;
            }
        }

        /// <summary>The skin's normal map (linear, point filtered), or null when there's none to go with
        /// this skin (then PlayerModel makes one from the skin itself). Read after <see cref="Texture"/>.</summary>
        public static Texture2D Normal
        {
            get
            {
                if (tex == null) Load(false);
                return normal;
            }
        }

        /// <summary>Checks once a second whether skin.png (or skin_normal.png) has been saved again; true when reloaded.</summary>
        public static bool Poll()
        {
            if (Time.unscaledTime < nextCheck) return false;
            nextCheck = Time.unscaledTime + 1f;
            try
            {
                bool skinChanged = File.Exists(SkinPath) && File.GetLastWriteTimeUtc(SkinPath) != stamp;
                bool hasNormal = File.Exists(NormalPath);
                bool normalChanged = hasNormal ? File.GetLastWriteTimeUtc(NormalPath) != normalStamp : normalStamp != default;
                if (!skinChanged && !normalChanged) return false;
                if (!skinChanged)
                {
                    // only the normal map changed (or was deleted): reload just that
                    normalStamp = hasNormal ? File.GetLastWriteTimeUtc(NormalPath) : default;
                    PickNormal();
                    Tell("skin normal map updated");
                    return true;
                }
            }
            catch (System.Exception) { return false; }
            return Load(true);
        }

        // Reads skin.png (making the starter files first if they aren't there). False if nothing changed.
        static bool Load(bool tell)
        {
            MakeFiles();
            Texture2D got = null;
            string problem = null;
            try
            {
                if (File.Exists(SkinPath))
                {
                    var when = File.GetLastWriteTimeUtc(SkinPath);
                    byte[] bytes = File.ReadAllBytes(SkinPath);
                    got = Decode(bytes);
                    if (got == null) problem = "skin.png couldn't be read as a picture";
                    else if (got.width != Size || got.height != Size)
                    {
                        problem = "skin.png must be " + Size + " x " + Size + " (it's " + got.width + " x " + got.height + ")";
                        Object.Destroy(got);
                        got = null;
                    }
                    stamp = when;   // (only once read: a file still being saved is tried again next time)
                }
            }
            catch (System.Exception) { got = null; }   // (still being written by the paint program: next check)
            if (got == null && tex != null && problem == null) return false;
            if (got == null) got = Starter();
            if (tex != null && tex != got) Object.Destroy(tex);
            tex = got;
            try { normalStamp = File.Exists(NormalPath) ? File.GetLastWriteTimeUtc(NormalPath) : default; }
            catch (System.Exception) { normalStamp = default; }
            PickNormal();
            if (tell) Tell(problem ?? "skin updated");
            if (problem != null) Debug.LogWarning("Forgotten: " + problem + " - " + SkinPath);
            return true;
        }

        static void Tell(string what)
        {
            var inv = Inventory.Instance;
            if (inv != null) inv.Say(what);
        }

        // skin_normal.png if there is one (and it can be read), else the shipped one if the skin is the
        // untouched starter, else none.
        static void PickNormal()
        {
            if (normal != null) Object.Destroy(normal);
            normal = null;
            try
            {
                if (File.Exists(NormalPath))
                {
                    var t = Decode(File.ReadAllBytes(NormalPath));
                    if (t != null && t.width == Size && t.height == Size) normal = AsNormal(t);
                    else Debug.LogWarning("Forgotten: skin_normal.png must be a " + Size + " x " + Size + " picture - " + NormalPath);
                    if (t != null) Object.Destroy(t);
                    if (normal != null) return;
                }
            }
            catch (System.Exception) { normal = null; }   // (still being saved: picked up next time)
            if (tex != null && PixelHash(tex) == StarterHash)
            {
                var t = Decode(Shipped("PlayerSkinNormal"));
                if (t != null) { normal = AsNormal(t); Object.Destroy(t); }
            }
        }

        /// <summary>A normal map texture holding exactly these pixels (linear: the colours are directions,
        /// not colours; point filtered like the skin; alpha forced to 255).</summary>
        public static Texture2D MakeNormalTexture(Color32[] px)
        {
            var n = new Texture2D(Size, Size, TextureFormat.RGBA32, false, true)
            {
                name = "Player Skin Normal", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            for (int i = 0; i < px.Length; i++) px[i].a = 255;   // (packed-normal decoding multiplies by alpha)
            n.SetPixels32(px);
            n.Apply(false, false);
            return n;
        }

        static Texture2D AsNormal(Texture2D decoded) => MakeNormalTexture(decoded.GetPixels32());

        static Texture2D Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Player Skin" };
            if (!t.LoadImage(bytes)) { Object.Destroy(t); return null; }
            t.filterMode = FilterMode.Point;          // crisp texels, like the blocks
            t.wrapMode = TextureWrapMode.Clamp;
            return t;
        }

        static byte[] Shipped(string name)
        {
            var ta = Resources.Load<TextAsset>("Player/" + name);
            return ta != null ? ta.bytes : null;
        }

        static Texture2D Starter()
        {
            var t = Decode(Shipped("PlayerSkin"));
            if (t != null) return t;
            // (nothing shipped: plain grey)
            t = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "Player Skin", filterMode = FilterMode.Point };
            var px = new Color32[Size * Size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(158, 153, 145, 255);
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        // The starter skin, template, guide and readme, written once into the skin folder
        // (skin.png is never overwritten once it's there: it's the player's).
        static void MakeFiles()
        {
            if (filesMade) return;
            filesMade = true;
            try
            {
                Directory.CreateDirectory(Folder);
                // a skin painted for an older layout would land on the wrong parts: kept, but put aside
                string versionFile = Path.Combine(Folder, "layout.txt");
                int had = 0;
                if (File.Exists(versionFile)) int.TryParse(File.ReadAllText(versionFile).Trim(), out had);
                // (an older starter skin nobody has painted over is just swapped for the current starter)
                if (File.Exists(SkinPath) && IsOldStarter(File.ReadAllBytes(SkinPath)))
                {
                    Write("skin.png", Shipped("PlayerSkin"), true);
                    Debug.Log("Forgotten: the starter skin was updated (yours was the unpainted old one)");
                }
                else if (had != LayoutVersion && File.Exists(SkinPath))
                {
                    string aside = Path.Combine(Folder, "skin (old layout " + had + ").png");
                    if (File.Exists(aside)) File.Delete(aside);
                    File.Move(SkinPath, aside);
                    Debug.Log("Forgotten: the skin layout changed; your old skin.png is kept as " + aside);
                }
                File.WriteAllText(versionFile, LayoutVersion.ToString());
                Write("skin.png", Shipped("PlayerSkin"), false);
                Write("template.png", Shipped("PlayerSkinTemplate"), true);
                Write("guide.png", Shipped("PlayerSkinGuide"), true);
                Write("starter_normal.png", Shipped("PlayerSkinNormal"), true);
                Write("readme.txt", System.Text.Encoding.UTF8.GetBytes(Readme), true);
                Debug.Log("Forgotten: your skin is " + SkinPath);
            }
            catch (System.Exception e) { Debug.LogWarning("Forgotten: couldn't make the skin folder (" + e.Message + ")"); }
        }

        // Pixel hashes (see PixelHash) of starter skins that have since been replaced.
        static readonly string[] OldStarters =
        {
            "aecbc5913ae0fcab5bd9f003d87e3383",   // layout 3, plain clothes (until 2026-10-22)
            "562b9f348c8578bca155d1b86c678de9",   // the wanderer with the thinner neck (2026-10-22)
            "631e88208efb5f1462c745d747ede085",   // the wanderer, layout 3 with the thicker neck (2026-10-22)
            "f08be454c28a957e111f01e25356343d",   // the wanderer, layout 4 drafts (2026-10-22)
            "77cd4d25631fda431c63ebfcf65386f9",   //   (shallower waist, with the satchel strap)
            "9984711bca11c8524da9a5a74b45afc4",   //   (no strap; thinner neck and feet)
            "2832dc03abfe777d7ee169552da9aa19",   //   (neck 6 wide)
            "37fca1aaa306b34bb4911cc36f14c5a9",   // the wanderer, layout 4 (until the taller neck, 2026-10-22)
            "7c959b61a84319dd6a319db6d7d444e0",   // the wanderer, layout 5 (until the taller legs, 2026-10-22)
            "500a5c1205972d3f7d3aa018d03a2bcd",   // the wanderer, layout 6 (before the thumb pixels, 2026-10-22)
            "041537812062b62968e681797916a464",   //   (before the redone rope belt)
            "7da6604ce85adcbdff8f36a130d9efc6",   //   (the redone rope belt, 3 rows)
            "0fd9d70216cc7ae3e69cb7f2f3008194",   //   (the thinner rope belt - last of layout 6)
            "f3018b104f8639c522d2c3eab38ba007",   // the wanderer, layout 7 (until the shorter mid section, 2026-10-22)
            "85e9dbabd7e4e5910a9d9292b00a7e7e",   // the wanderer, layout 8, before the jewellery box joined the sheet (until 2026-10-25)
            "bf84d04cfe328a345d6d26b6ae9aed3d",   //   (the hash this file named for it then)
            "ac926aec0c9a29552d3ead4344fb9eb8",   // the wanderer, layout 8, with the jewellery box, the rope belt still painted on (until 2026-10-27)
        };

        static bool IsOldStarter(byte[] bytes)
        {
            var t = Decode(bytes);
            if (t == null) return false;
            try { return System.Array.IndexOf(OldStarters, PixelHash(t)) >= 0; }
            finally { Object.Destroy(t); }
        }

        // MD5 of a skin's RGBA pixels as Unity reads them (bottom row first), fully clear pixels
        // counted as 0,0,0,0; "" if it isn't skin-sized.
        static string PixelHash(Texture2D t)
        {
            if (t == null || t.width != Size || t.height != Size) return "";
            Color32[] px = t.GetPixels32();
            var raw = new byte[px.Length * 4];
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (c.a == 0) continue;
                raw[i * 4] = c.r; raw[i * 4 + 1] = c.g; raw[i * 4 + 2] = c.b; raw[i * 4 + 3] = c.a;
            }
            using (var md5 = System.Security.Cryptography.MD5.Create())
                return System.BitConverter.ToString(md5.ComputeHash(raw)).Replace("-", "").ToLowerInvariant();
        }

        static void Write(string file, byte[] bytes, bool replace)
        {
            if (bytes == null) return;
            string path = Path.Combine(Folder, file);
            if (!replace && File.Exists(path)) return;
            File.WriteAllBytes(path, bytes);
        }

        const string Readme =
@"FORGOTTEN - YOUR SKIN

skin.png is what your body looks like. Paint it in any paint program and save it
(keep it 128 x 128 pixels, PNG). The game notices within a second, even while you
play - press F5 to see yourself.

template.png  every part's faces in their own colour, so you can see where each one is.
guide.png     the same, 8 times bigger, with every part and face named.

Each part is a box unfolded like a cardboard box: its TOP and BOTTOM side by side
along the top, and under them, left to right: its RIGHT side, FRONT, LEFT side, BACK.
(Right and left are the character's own.) The top is seen from above and the bottom
from below, both with the front edge at the bottom. The little white dot on each
template front marks its top.

Fingers and thumbs are too small for faces of their own: each finger segment is ONE
pixel of the little 4 x 4 square marked for that hand. Columns, left to right: index,
middle, ring, little finger. Rows, top to bottom: the segment by the knuckle, the
middle one, the tip. Bottom row: the thumb's base (1st pixel) and its tip (2nd).

BUMPS (normal map) - optional. The light catches the skin's folds, seams and edges.
  - With the starter skin untouched, its own bumps are used (starter_normal.png).
  - Paint your own skin and the game makes bumps from your painting's light and
    dark: darker lines sink in, lighter areas stand out.
  - Or make your own: save a normal map as skin_normal.png here, 128 x 128, laid out
    exactly like skin.png (OpenGL style: green points up the picture). It is used
    whatever skin.png looks like; delete it to go back. starter_normal.png shows
    the starter's, to start from.

THE JEWELLERY BOX (bottom right). The little box hidden in your chest is painted
here too, unfolded the same way:
  - Jewellery Box: the box shut. TOP is the lid's top, BTM the box's underside;
    round the sides each face is the lid's 3 rows above the box's 7. The front is
    the clasp side.
  - Box inside: INSIDE is the top of the box under the lid (seen from above), and
    LID under is the lid's underside (seen from below with the lid shut).
  - Box feet: one little foot - all four feet show it.
A skin with nothing painted there keeps the box's own look.

To start again, delete skin.png - the starter one comes back next time the game runs.

If a game update moves the parts around, a skin.png made for the old arrangement is
kept as ""skin (old layout N).png"" and a fresh starter skin is put in its place.
(layout.txt says which arrangement this folder is on - leave it be.)
";
    }
}
