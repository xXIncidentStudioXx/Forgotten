using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The clay molds (2026-11-16 21:21, user: "ok lets redo how molds for metel work lets use the clay slab and press things in to it then bake
    /// the mfor the molds"; then 21:38: "lets keep it symple lets do ingots plates and sticks"). A Clay Slab and a Crude Metal Bar, an iron scrap
    /// plate or a stick in two cells of the making grid: the thing is pressed into the clay and taken out again - an Unfired Ingot / Plate / Stick
    /// Mold, the thing kept (Inventory.Made). Fired in the furnace (FurnaceStore.Result) it is a Clay Ingot / Plate / Stick Mold. (From 21:21 to
    /// 21:38 anything could be pressed, leaving its own shape; till 21:21 the only mold was the ingot mold, six Clay Lumps shaped at a table.)
    /// Which mold it is is its life (ItemStack.Same keeps them apart): 1 ingot (0, from before, too), 2 plate, 3 stick, 4 chisel (a short sharpened
    /// stick pressed in - 2026-11-17 01:05, user: "ok lets make a chizel mold form a short sharp stick and a half clay block"). The kinds stay
    /// UnfiredIngotMold / IngotMold, so the crucible's setting down, holding and dropping work on every mold.
    /// Its model: voxels at 1/32 of a block, a pressed slab 16 x 16 across and 4 high, its top corners nicked, the hollow pressed into its top:
    /// an ingot's 6 by 12, three deep, straight down (the Wrought Iron Ingot's shape - 21:42, no trim since 22:42); a plate's 12 by 12, one deep; a stick's 2 by 14, two deep, its ends rounded.
    /// Unfired: the Clay block's own tan texture; fired: the same in the Fired Clay Brick's terracotta (both since 2026-11-17 18:53), the hollow sooted; cast (uses bit 0x80 - nothing makes it
    /// yet): dull grey metal in the hollow. Its picture is drawn from the voxels in code, a slab seen from above with its front edge below.
    /// </summary>
    public static class IngotMoldModel
    {
        const float Pixel = 1f / 32f;
        const int LY = 4, Seed = 823;
        // each mold its own size, in voxels across (x) and along (z) (2026-11-17 17:17, user: "lets make the ingot mold take up 1/4 of a block so 4
        // could be put down in 1 and the plate taking up 1 block and the stick taking up 1/2 a blok"): the ingot's and the chisel's a quarter of a
        // block (16 x 16, as they all were), the stick's half a block (16 x 32), the plate's a whole block (32 x 32)
        public static int SizeX(int shape) => shape == Plate || shape == Anvil ? 32 : 16;
        public static int SizeZ(int shape) => shape == Plate || shape == Anvil || shape == Stick || shape == PlateHalfLarge ? 32 : 16;   // (the pipe mold a quarter, standing on end - 2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end; half a block lying till then)   // (the medium and small stick molds a quarter, as the ingot's - 2026-11-18 17:32)
        /// <summary>How tall it is, in voxels: 4, but the pipe mold - standing on end, a column a block tall, 32 (2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end).</summary>
        public static int SizeY(int shape) => shape == Pipe ? 32 : shape == PipeMedium ? 16 : shape == PipeShort ? 8 : LY;   // (the medium half a block, the short a quarter - 2026-11-25 21:18)
        /// <summary>How many of a block's four quarter spots it takes, set down (Crucibles): an ingot or chisel mold 1, a stick mold 2, a plate mold 4.</summary>
        public static int Quarters(ItemStack s) => ShapeOf(s) == Plate || ShapeOf(s) == Anvil ? 4 : ShapeOf(s) == Stick || ShapeOf(s) == PlateHalfLarge ? 2 : 1;   // (the pipe mold 1, standing - 2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end)
        public static bool Is(ItemKind k) => k == ItemKind.UnfiredIngotMold || k == ItemKind.IngotMold;
        public const byte CastBit = 0x80;
        /// <summary>Metal cast in it, waiting to be knocked out (nothing makes it yet).</summary>
        public static bool Cast(ItemStack s) => s.kind == ItemKind.IngotMold && (s.uses & CastBit) != 0;
        /// <summary>Its life's bit over the shape: what's cast in it is glass, not metal (2026-11-20, the Glass Pane - Crucibles.Pour).</summary>
        public const int GlassBit = 0x100;
        /// <summary>Glass cast in it (a plate mold: a Glass Pane, when it's taken up).</summary>
        public static bool CastGlass(ItemStack s) => Cast(s) && (s.life & GlassBit) != 0;
        /// <summary>A fired mold part filled (2026-11-21 23:52, user: "...lets also have poring not be instantanius and take a little bit and able to pour
        /// varius amounts in to a mold till it is full"): the units poured into it so far, kept in its wear (Crucibles.PourSome) - 0 when empty, and
        /// once it's full (Cast: its CastBit set, its wear back to 0).</summary>
        public static int Filled(ItemStack s) => s.kind == ItemKind.IngotMold && !Cast(s) ? s.wear : 0;
        /// <summary>Glass in a part-filled mold (its GlassBit set by the first pour).</summary>
        public static bool FilledGlass(ItemStack s) => Filled(s) > 0 && (s.life & GlassBit) != 0;
        // how full it's shown, in eighths: 1 - 7 while part filled, 0 empty or full
        static int FillStep(ItemStack s) { int f = Filled(s); return f <= 0 ? 0 : Mathf.Clamp(Mathf.CeilToInt(f * 8f / Mathf.Max(1, Crucibles.Cost(s))), 1, 7); }
        public const int Ingot = 1, Plate = 2, Stick = 3, Chisel = 4;   // (Chisel - 2026-11-17 01:05)
        /// <summary>The medium and small stick molds (2026-11-18 17:32, user: "Lets make the ingot mold use a large rock and add small and medium stick
        /// molds"): a medium stick pressed in, a small one (not sharpened - sharpened it's the chisel's) - they cast a Medium and a Small Rot Iron Rod,
        /// half and a quarter of the Stick Mold's Large Rod; each takes a quarter of a block.</summary>
        public const int StickMedium = 5, StickSmall = 6;
        /// <summary>A mold for each size of rot iron plate (2026-11-18 18:42, user: "Lets look at there ingot value and give them each a mold"): pressed with
        /// that piece of plate (kept) - a Half Large (28 x 14, two quarters, as the stick's), a Medium (14 x 14), a Half Medium (14 x 7) and a Small (7 x 7)
        /// (a quarter each), one deep; the whole plate's mold is still pressed with a scrap plate, or a Rot Iron Plate.</summary>
        public const int PlateHalfLarge = 7, PlateMedium = 8, PlateHalfMedium = 9, PlateSmall = 10;
        /// <summary>The anvil mold (2026-11-19 02:41, user: "lets make a rot iron anvil" - chose: cast in a big clay mold): the Stone Anvil pressed into a
        /// Clay Slab (kept) - a whole block's mold, its hollow an anvil's outline from above, three deep - it casts the Rot Iron Anvil (Crucibles).</summary>
        public const int Anvil = 11;
        /// <summary>The pipe mold (2026-11-22 20:50, user: "Lets make a pipe" - chose: a rot iron pipe, an item, cast in a mold): since 2026-11-23 00:51, user: "lets make it just a large stick a large clay stick and a clay slab" a large stick (kept),
        /// a Large Clay Stick (the core) and a Clay Slab on the grid - an Unfired Pipe Mold, fired as the rest (Inventory.Made); from 2026-11-22 21:22 a fired Clay Stick Mold
        /// with a Large Clay Stick set into it as the core, on the grid (Inventory.Made; ClayStick) - a Large Rot Iron Rod pressed into a Clay Slab 20:50 - 21:22 - half a block, as the Stick Mold - its groove 4 wide and three deep round a ridge of clay left standing along its middle, the core the pipe's
        /// bore is cast round; it casts the Rot Iron Pipe (Crucibles).</summary>
        public const int Pipe = 12;
        /// <summary>The medium and short pipe molds (2026-11-25 21:18, user: "Ok let make medium and short pipe varints to go with the long pipe" - chose: both, their own molds and cut from the long one): two Medium or two Small Clay Sticks and a Clay Slab - standing on end as
        /// the long one, half and a quarter as tall; they cast the Medium and Short Rot Iron Pipes.</summary>
        public const int PipeMedium = 13, PipeShort = 14;
        /// <summary>A pipe mold of any length?</summary>
        public static bool IsPipe(int shape) => shape == Pipe || shape == PipeMedium || shape == PipeShort;
        /// <summary>Which mold it is: Ingot (0, from before, too), Plate or Stick.</summary>
        public static int ShapeOf(ItemStack s) => (s.life & 0xff) >= Plate && (s.life & 0xff) <= PipeShort ? s.life & 0xff : Ingot;   // (to the short pipe's since 2026-11-25 21:18)   // (the low byte: GlassBit over it - 2026-11-20)
        /// <summary>Is it an ingot mold?</summary>
        public static bool IsIngot(ItemStack s) => ShapeOf(s) == Ingot;
        // its look: 0 unfired, 1 fired, 2 fired with metal cast in it, 3 with glass (2026-11-20)
        static int Look(ItemStack s) => s.kind == ItemKind.UnfiredIngotMold ? 0 : CastGlass(s) ? 3 : Cast(s) ? 2 : 1;
        public static int LookId(ItemStack s) => 960 + Look(s) + 4 * OutlineKey(s) + 10000 * FillStep(s);   // (part filled: its eighths apart - 2026-11-21 23:52)
        /// <summary>Its height, in blocks - for a hit box round it set down (across, its quarters: Crucibles).</summary>
        public const float Height = LY * Pixel;
        /// <summary>This one's height, in blocks - the standing pipe mold a whole block (2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end).</summary>
        public static float HeightOf(ItemStack s) => SizeY(ShapeOf(s)) * Pixel;

        // ------------------------------------------------------------ pressing

        /// <summary>Which mold pressing this makes: a Crude Metal Bar an ingot's, an iron scrap plate (any size) a plate's, a stick (any - fallen,
        /// crude, sharpened) a stick's; 0 for anything else.</summary>
        public static int ShapeFor(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            // the ingot's pressed with a Large Rock since 2026-11-18 17:32 (user: "Lets make the ingot mold use a large rock"; a Crude Metal Bar till then)
            if (s.kind == ItemKind.Block && s.block != null && s.block.lying == LyingShape.Rocks && s.block.lyingSize >= 2) return Ingot;
            if (s.kind == ItemKind.Block && s.block != null && s.block.Upright.id == "stone_anvil") return Anvil;   // (the Stone Anvil: the anvil mold - 2026-11-19)
            // a rot iron plate of any size its own size's mold (18:42)
            switch (s.kind)
            {
                case ItemKind.RotIronPlate: return Plate;
                case ItemKind.RotIronPlateHalfLarge: return PlateHalfLarge;
                case ItemKind.RotIronPlateMedium: return PlateMedium;
                case ItemKind.RotIronPlateHalfMedium: return PlateHalfMedium;
                case ItemKind.RotIronPlateSmall: return PlateSmall;
            }
            // a stick by its size since 17:32: a large one the Stick Mold's (a Large Rod), a medium one the Medium Stick Mold's, a small one the Small's
            if (s.kind == ItemKind.Block && s.block != null) return s.block.lying == LyingShape.ScrapPlate ? Plate : s.block.lying == LyingShape.Stick ? StickBySize(s.block.lyingSize) : 0;
            // a short sharpened stick (a small stick, or a crude short one, pine or birch): a chisel's mold (2026-11-17 01:05, user: "ok lets make
            // a chizel mold form a short sharp stick and a half clay block")
            if (SharpStick.Is(s) && SharpStick.Size(s.kind) == 0) return Chisel;
            return SharpStick.IsStickKind(s.kind) ? StickBySize(SharpStick.Size(s.kind)) : 0;
        }
        static int StickBySize(int size) => size >= 2 ? Stick : size == 1 ? StickMedium : StickSmall;
        /// <summary>Can this be pressed into a clay slab?</summary>
        public static bool CanPress(ItemStack s) => ShapeFor(s) != 0;
        /// <summary>The Unfired Mold a thing pressed into a clay slab leaves.</summary>
        // (as many as a Clay Slab's top makes, by the block's quarters each takes set down - 2026-11-18 18:47, user: "Lets change the amouny of molds u get
        //  for each recipe to make sense on the amount of space they take up when placed": a plate's mold 1, a stick's or half large plate's 2, the rest 4)
        public static ItemStack PressedFrom(ItemStack thing) { var m = ItemStack.Of(ItemKind.UnfiredIngotMold, 1); m.life = (ushort)ShapeFor(thing); m.count = 4 / Quarters(m); return m; }
        /// <summary>It fired, the same mold.</summary>
        public static ItemStack Fired(ItemStack s) { var m = ItemStack.Of(ItemKind.IngotMold, 1); m.life = s.life; return m; }

        static string ShapeName(ItemStack s) => ShapeOf(s) == Pipe ? "Pipe" : ShapeOf(s) == PipeMedium ? "Medium Pipe" : ShapeOf(s) == PipeShort ? "Short Pipe" : ShapeOf(s) == Anvil ? "Anvil" : ShapeOf(s) == PlateHalfLarge ? "Half Large Plate" : ShapeOf(s) == PlateMedium ? "Medium Plate" : ShapeOf(s) == PlateHalfMedium ? "Half Medium Plate" : ShapeOf(s) == PlateSmall ? "Small Plate" : ShapeOf(s) == Plate ? "Plate" : ShapeOf(s) == Stick ? "Stick" : ShapeOf(s) == Chisel ? "Chisel" : ShapeOf(s) == StickMedium ? "Medium Stick" : ShapeOf(s) == StickSmall ? "Small Stick" : "Ingot";
        public static string Name(ItemStack s) => (s.kind == ItemKind.IngotMold ? "Clay " : "Unfired ") + ShapeName(s) + " Mold" + (CastGlass(s) ? " (cast glass)" : Cast(s) ? " (cast)" : Filled(s) > 0 ? " (part filled" + (FilledGlass(s) ? " with glass" : "") + ", " + Mathf.RoundToInt(100f * Filled(s) / Mathf.Max(1, Crucibles.Cost(s))) + "%)" : "");
        public static string Lore(ItemStack s)
        {
            string what = ShapeOf(s) == Pipe ? "a pipe round a core of clay" : ShapeOf(s) == PipeMedium ? "a short pipe round a core of clay" : ShapeOf(s) == PipeShort ? "a stub of pipe round a core of clay" : ShapeOf(s) == Anvil ? "an anvil" : ShapeOf(s) == PlateHalfLarge ? "half a plate" : ShapeOf(s) == PlateMedium ? "a quarter of a plate" : ShapeOf(s) == PlateHalfMedium ? "a strip of plate" : ShapeOf(s) == PlateSmall ? "a scrap of plate" : ShapeOf(s) == Plate ? "a plate" : ShapeOf(s) == Stick ? "a stick" : ShapeOf(s) == Chisel ? "a chisel" : ShapeOf(s) == StickMedium ? "a medium stick" : ShapeOf(s) == StickSmall ? "a small stick" : "a bar";
            return s.kind == ItemKind.IngotMold ? "A fired clay mold, the shape of " + what + " pressed into it. Set it down; molten metal poured in takes that shape."
                                                : "Wet clay with the shape of " + what + " pressed into it. Fire it before metal goes near it.";
        }

        // ------------------------------------------------------------ the hollow

        // in the hollow ([x, z], z 0 the near edge; y 3 the top layer, 2 and 1 under it): an ingot's 6 x 12 three deep, straight down (the Wrought Iron
        // Ingot's shape - 21:42; no trim since 22:42); a plate's 28 x 28, one deep (12 x 12 till the plate mold filled a block, 2026-11-17 17:17); a
        // stick's 2 x 28, two deep (2 x 14 till its mold was half a block long, 17:17)
        static bool Hollow(int shape, int x, int y, int z)
        {
            // the chisel's (2026-11-17 01:05): a short sharp stick's groove, 2 wide - its shank two deep (z 3-10), its sharpened end only one (z 11-13),
            // so what's cast there thins to an edge
            if (shape == Chisel) return x >= 7 && x <= 8 && (y == 3 ? z >= 3 && z <= 13 : y == 2 && z >= 3 && z <= 10);
            // the medium stick's groove (17:32): 2 wide, 14 long, two deep - half the Stick Mold's; the small stick's 7 long, a quarter
            // the plate pieces' hollows (18:42), one deep: half large 14 x 28, medium 14 x 14, half medium 14 x 7, small 7 x 7
            // the anvil's (2026-11-19): the Rot Iron Anvil's outline from above, three deep - its face and heel, its horn tapering (two deep, then one)
            if (shape == Anvil)
            {
                if (y < 1) return false;
                bool face = x >= 4 && x <= 26 && z >= 5 && z <= 26, heel = x >= 1 && x <= 3 && z >= 10 && z <= 21;
                bool horn = (x >= 27 && x <= 28 && z >= 11 && z <= 20 && y >= 2) || (x >= 29 && x <= 30 && z >= 13 && z <= 18 && y >= 2) || (x == 31 && z >= 15 && z <= 16 && y >= 3);   // (as the anvil scaled up, 02:56)
                return face || heel || horn;
            }
            // the pipe's (2026-11-22 20:50, user: "Lets make a pipe"): a groove 4 wide (x 6 - 9), three deep, the Stick Mold's length (z 2 - 29), round a ridge of clay 2 wide (x 7 - 8)
            // standing up its middle to the top - the core the bore is cast round
            // (walls a pixel wide each side of a core 4 wide - x 5 - 10 round x 6 - 9 - since 2026-11-23 00:38, user: "ok lets make it one pixel thick"; 6 - 9 round 7 - 8 till then)
            // (standing on end since 2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end: a column 16 x 16, a block tall, the pipe's hollow a square ring down it from the top - x and z
            //  5 - 10 round the core x and z 6 - 9 standing to the top - down to y 2, 30 deep (the pipe 0.9 of a block, 28.8 of these), poured into from above;
            //  lying, x 5 - 10 round 6 - 9, y 1 - 3, z 2 - 29, half a block, 00:38 - 00:42)
            if (IsPipe(shape)) return y >= 2 && x >= 5 && x <= 10 && z >= 5 && z <= 10 && !(x >= 6 && x <= 9 && z >= 6 && z <= 9);
            if (shape == PlateHalfLarge) return y == 3 && x >= 1 && x <= 14 && z >= 2 && z <= 29;
            if (shape == PlateMedium) return y == 3 && x >= 1 && x <= 14 && z >= 1 && z <= 14;
            if (shape == PlateHalfMedium) return y == 3 && x >= 1 && x <= 14 && z >= 4 && z <= 10;
            if (shape == PlateSmall) return y == 3 && x >= 4 && x <= 10 && z >= 4 && z <= 10;
            if (shape == StickMedium) return x >= 7 && x <= 8 && (y == 3 || y == 2) && z >= 1 && z <= 14;
            if (shape == StickSmall) return x >= 7 && x <= 8 && (y == 3 || y == 2) && z >= 4 && z <= 10;
            if (y == 3)
                return shape == Plate ? x >= 2 && x <= 29 && z >= 2 && z <= 29 : shape == Stick ? x >= 7 && x <= 8 && z >= 2 && z <= 29 : x >= 5 && x <= 10 && z >= 2 && z <= 13;
            if (y == 2)   // (the stick's straight down, 2 x 14 both layers - no trim on the stick, 2026-11-17 00:56: "get rid of the trim on the stick")
                return shape == Plate ? false : shape == Stick ? x >= 7 && x <= 8 && z >= 2 && z <= 29 : x >= 5 && x <= 10 && z >= 2 && z <= 13;
            if (y == 1)   // (the ingot's three deep since 21:42, to cast the Wrought Iron Ingot - straight down, 6 x 12, since 22:42; its bottom 4 x 10 till then)
                return shape == Ingot && x >= 5 && x <= 10 && z >= 2 && z <= 13;
            return false;
        }
        static int OutlineKey(ItemStack s) => ShapeOf(s);

        // ------------------------------------------------------------ the voxels

        static readonly Dictionary<int, int[,,]> grids = new Dictionary<int, int[,,]>();
        static readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Texture2D> texs = new Dictionary<int, Texture2D>(), icons = new Dictionary<int, Texture2D>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            if (Application.isPlaying)
            {
                foreach (var m in meshes.Values) if (m != null) Object.Destroy(m);
                foreach (var t in texs.Values) if (t != null) Object.Destroy(t);
                foreach (var t in icons.Values) if (t != null) Object.Destroy(t);
            }
            grids.Clear(); meshes.Clear(); texs.Clear(); icons.Clear(); tanPx = null; firedPx = null;
        }

        // the clay textures, as their pixels (bottom row first), read once
        // the molds a shade darker than the clay they're made of (2026-11-17 18:56, user: "lets make them darker")
        // (a shade darker since 2026-11-23 01:01, user: "lets redo the model and cricibal texters to fit the game more" - chose: "i like there curent color but a chade darker"; 0.78 and 0.6 till then)
        public const double Darker = 0.69, FiredDarker = 0.53;
        static Color[] tanPx, firedPx;
        /// <summary>The Clay block's own texture at a voxel, a texel a voxel (a 32nd of a block, the blocks' own density) - for the unfired crucible (2026-11-23 01:01, user: "lets redo the model and cricibal texters to fit the game more").</summary>
        public static Color ClayTexel32(int x, int y, int z) { var p = Pixels(false); return p[(((z + y * 7) % 32 + 32) % 32) * 32 + ((x + y * 13) % 32 + 32) % 32]; }
        static Color[] Pixels(bool fired)
        {
            var have = fired ? firedPx : tanPx;
            if (have != null) return have;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(System.Convert.FromBase64String(fired ? ClayFiredPng : ClayTanPng));
            var px = t.width == 32 && t.height == 32 ? t.GetPixels() : new Color[32 * 32];
            if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
            if (fired) firedPx = px; else tanPx = px;
            return px;
        }
        static Color Texel(int x, int y, int z, bool fired)
        {
            int u = (x / 2 + (y / 2) * 13) % 32, v = (z / 2 + (y / 2) * 7) % 32;
            return Pixels(fired)[v * 32 + u];
        }
        // (Textures/Blocks/Clay.png as it is, and recoloured to the Fired Clay Brick's terracotta - 32 x 32)
        const string ClayTanPng = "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";
        const string ClayFiredPng = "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";

        static double Hash(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(s * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535.0;
            }
        }

        // the Glass Pane's texture (Textures/Blocks/Glass_Pane.png, kept here to be read - 2026-11-22: cast glass in a mold drawn with it)
        static Texture2D glassTex;
        static Texture2D GlassTex() => glassTex != null ? glassTex : (glassTex = ModelKit.LoadPng("Glass Pane (in a mold)", GlassPng, TextureWrapMode.Repeat));
        const string GlassPng = "iVBORw0KGgoAAAANSUhEUgAAACAAAAAgCAYAAABzenr0AAAHNElEQVR4XnVXy47cRBStl122+zFMCJNI4QNYhsyAgAmfgfgGPg2JIGABDCRCQqxI2CNgAYgVCslMd/tVrgc6t6o8JoBn3O62q+77nHvN3/vg/fc554wxRh/1qtqOg2mncRpC8D4EFnB/eXDOeFnpptSqGtrxsFzAORfNut5yISRk8CR8eXgIds56563gUS994Nq3w64oldZ1uYKwxZnXMF3pRkqh+nbcQ+MLOsLQjQfv3FQ1ehVC8PkkxfEf9wJ0CJYtSIJwGXvT4braro6llEoIITlnMIbXq2oDCWM/tsk4GEbPkhOQ7cfB9Fijm3LtnXcOHls3OesmeF43eo07Knse/WccAYcsOzmDc3XUHOMRCbFuQoQYC0xIqZLRcCKcnp+dPv72+8chUEIC88wZMw3G2KFZV1uPw3mbI9odhitYKha5QWpjPONFcMHl0I1t3w77/jDscL379uvni+dYI/D/1YOL35e5gPDg8ed9u+ueD+24t5M1SA9+wyEWWBBFWVRlVdZCCkGb4EL0Yg4KWQQtQshvPnv0ixSC0pJPPLv16q0dVpH7IYTT+2dni+hyKDTjNCCKFKF0KKmEwoayKhrc6/b9VfIEec2JIQMkl/zkzi08L1DlUFg1ei2kkBCM4kWgkaavHlz8evP2TaoNigUPnAdkOOmGaM64GnvTzp4TDPV6Gu3okK/AZeBxAwLAREwTBURw0WzqI3iG9MAAnFAAKJ/cOUGOKZVUV4EjtDPaMvKWNQA7XbvrL4USqqr1KuUC28naVBcCUVtt62PUB6o9hxPKEQFEERyhq7LJRZVK/BrwcEoKCZ+i4MUJGFprp2ZdH0klCyQ1RS4A28Bvu+tRSJYKLRYOgShGiDFwBBBf1XpNj6E7H4ILOIj0KSG4ZIFDTlzDOBXQD989eWKnziCcpS7qDLnJTAPgGYstfSJUIXjSLjhBGTfAAzjhCJYgXVTJUhTWOjN2psVvghtVNP6EkF9/fPF7rubu0F+1V90zQKfdd8/vvnXvNfgMYWA7Z53Fl+RlzDm8gEVxjT3s2meokxCYd867oTcHO7kp6RNKKVlQWaXj5u1X/krZmnGZosy++PDzP2ZqBaX64BDzUhcVzkWWyQbYmkqfw1iEOjlMaVegVuJlzpg1dhz6scWGZYPK3ISovHz75afL9lRvqqPggrPWTYhlkufhMRNMoPozZVN9zNUYm4DqDv0ucUcodFGhk7X77oozIpWZ3CJDxgqDTCllWZW6RMWnVkbCQTa4rrbNMfLvvEeEiMVSjV4jgjGGXjCzkkmQWm2al7p9f5m05z4xH2VZVhADas7NbHEEKMQzRAMVD/qdERBDEI/A/sED8V4IHoXXbOqXVCF13kgAYYxXTbVBGChV/z6iM7Sas3GYehTbetscg/KXy8ERzabeEg1f25PRzkK77y+B00LzCgxH5S2FMoPpCIb/MajMR4QhoODtZMfD5EzVlKtaV9scVdwfduMBBhAB0CYgO2Kajm7fXeFJ5HgSRviPI8T/W0BPAkMjBDdQ6aA/pBJKdB7NVUAq8jRHIpFKgpjHT9dRB4sGRgMyLce01HoFTGMFcI7+ghECvSDZQjtSQ+JL0xXCDMEgIIQam6Ny7wjlMUWJ82ZKpaKWUmooR+XbbjzAuEIrjSI2I/JvY6oiMcVL5vWUeNHuu0tACUyH3NYrDV4gAkk879K3TCgUDKQFBHbYtc/NaHqKDrhkilOTKmQJGqeRJQ43sVUwxs/uv3GaoO/RKslDHJOZRhQf4KOULJcDJC1LTAKvYQXQkhrSP6gYChGVydgRfEB0f93s+MVHX/6WyI6rWH1UKTEoIQ4l8BCDI5TgLo0AQsh6XW3NMA3WYGynqqVnkstI5ekzQ5r4YF0dQQZaN9J8cufksijVhooQWud5e1HbYDGkIZMJ6eCcEcXmsEX9NG5kCM5z5QJZmAcxQwD7UOatt5CPjihm5amF3js/fTMKi221b8cDDaSH/qo/DPs8Mt575967eUyZ2XAB4QUh0XPqgl2UhSsmLqwRslCFKpXOe79+cPEzVT5nLLdozH/AUfIYvBEeffroR0oKFxJRatbVUbXSm7Iq6jykpF6SU5O67XXXxXOFasWG3BWPX7nxJxU0VS6ZER3Lk09imRsnN54WhdJlXTZ4BWsHc4nwY1qCIWaY6OXmupulVgSCogmRumQQZph6VGye/eGJLFSZJrV57j89P73/IpcrrTRCmqg5TkGD6QDpqtHUiNKemK3YTK9LNc/xc6fiXGCWA5nAk6XCh588/Cm35LqpqIIxUr3wahepkXOCKNZh+FjKyTMBvui6XM9TcXr5oMBjKMV0C1JKcAoIOZoRRvFpsiOiNr9DZfBFHGbMczJiVW0wKS2RhkEXc6KzzuR3w0Qy5ACKx0+jHZAegmF6gfU+0DsAVscBI2okDolDcaydhUF4B6wbvcGwgxRhA0YzzJcgsb8B+u6J8dGpfWMAAAAASUVORK5CYII=";

        // 0 air, 1 clay, 2 metal (cast), 3 glass (cast - 2026-11-20)
        static int[,,] Grid(ItemStack s)
        {
            int key = LookId(s);
            if (grids.TryGetValue(key, out var g) && g != null) return g;
            int o = ShapeOf(s); int look = Look(s);
            int LX = SizeX(o), LZ = SizeZ(o), LY = SizeY(o);   // (its own height - 2026-11-23 00:42, user: "ok lets make the standing up mold tall" - chose: the Pipe Mold stands on end)
            g = new int[LX, LY, LZ];
            for (int x = 0; x < LX; x++)
                for (int z = 0; z < LZ; z++)
                {
                    // (its top corners filled in since 2026-11-17 19:08, user: "lets fill in the cornners of the molds"; nicked till then)
                    for (int y = 0; y < LY; y++)
                        g[x, y, z] = Hollow(o, x, y, z) ? (look == 2 ? 2 : look == 3 ? 3 : 0) : 1;
                }
            int step = FillStep(s);
            if (step > 0)   // (part filled - 2026-11-21 23:52: as much of its hollow as it holds, settled from the bottom, spreading out from the middle)
            {
                var cells = new List<Vector3Int>();
                for (int x = 0; x < LX; x++) for (int y = 0; y < LY; y++) for (int z = 0; z < LZ; z++) if (g[x, y, z] == 0) cells.Add(new Vector3Int(x, y, z));
                float cx = (LX - 1) * 0.5f, cz = (LZ - 1) * 0.5f;
                cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : ((a.x - cx) * (a.x - cx) + (a.z - cz) * (a.z - cz)).CompareTo((b.x - cx) * (b.x - cx) + (b.z - cz) * (b.z - cz)));
                int fill = Mathf.RoundToInt(cells.Count * step / 8f), what = (s.life & GlassBit) != 0 ? 3 : 2;
                for (int i = 0; i < fill && i < cells.Count; i++) g[cells[i].x, cells[i].y, cells[i].z] = what;
            }
            return grids[key] = g;
        }
        // clay next to the hollow (above it, or beside it)
        static bool Inside(int o, int x, int y, int z)
        {
            for (int i = 0; i < 5; i++)
            {
                int xx = x + (i == 1 ? 1 : i == 2 ? -1 : 0), yy = y + (i == 0 ? 1 : 0), zz = z + (i == 3 ? 1 : i == 4 ? -1 : 0);
                if (Hollow(o, xx, yy, zz)) return true;
            }
            return false;
        }

        static Color Colour(int[,,] g, int o, int x, int y, int z, bool fired)
        {
            double r, gg, b;
            if (g[x, y, z] == 3)
            {
                // (cast glass: the Glass Pane's own texture, a texel a voxel, over the sooted clay under it as see-through as the glass is - since
                //  2026-11-22, user: "lets make the molds use the corect texters for the metel"; a flat grey-green till then)
                var gt = GlassTex();
                if (gt != null)
                {
                    var c = gt.GetPixel(((x % gt.width) + gt.width) % gt.width, ((z % gt.height) + gt.height) % gt.height);
                    float a = Mathf.Clamp01(c.a * 1.6f);   // (it's seen through once here, not twice as in a window - thicker)
                    var under = Texel(x, y, z, true); double k = FiredDarker * 0.55;
                    r = c.r * a + under.r * k * (1 - a); gg = c.g * a + under.g * k * (1 - a); b = c.b * a + under.b * k * (1 - a);
                }
                else { double f = 0.9 + 0.16 * Hash(x * 5 + z, y, Seed + 7); r = 0.36 * f; gg = 0.45 * f; b = 0.37 * f; }
            }
            else if (g[x, y, z] == 2)
            {
                // (cast metal in the rot iron's own rust - the Rot Iron Plate's sheet, the ingot's colouring, laid across it a texel a voxel: since
                //  2026-11-22, user: "lets make the molds use the corect texters for the metel"; a flat dark blue-grey till then)
                var sh = RotIronPiece.Sheet(ItemKind.RotIronPlate);
                if (sh != null && sh.isReadable)
                {
                    var c = sh.GetPixel(((x % sh.width) + sh.width) % sh.width, ((z % sh.height) + sh.height) % sh.height);
                    r = c.r; gg = c.g; b = c.b;
                }
                else { double f = 0.9 + 0.14 * Hash(x * 3 + z, y, Seed + 3); r = 0.30 * f; gg = 0.315 * f; b = 0.34 * f; }
            }
            else
            {
                // the clay's own texture (2026-11-17 18:53, user: "there texters stick out compare them and make them fit more"): unfired, the Clay
                // block's (Textures/Blocks/Clay.png, the earthy tan); fired, the same in the Fired Clay Brick's terracotta - a texel every two voxels,
                // a sixteenth of a block, as the blocks' own. (Till then my own colours, speckled, a texel a voxel - and fired a dark brown.)
                var c = Texel(x, y, z, fired);
                double dk = fired ? FiredDarker : Darker;   // (the fired darker again - 19:08, user: "make the fired clay molds darker")
                r = c.r * dk; gg = c.g * dk; b = c.b * dk;   // (darker - 2026-11-17 18:56, user: "lets make them darker")
                if (y == 0) { r *= 0.82; gg *= 0.82; b *= 0.82; }   // (its underside)
                if (Inside(o, x, y, z)) { double k = fired ? 0.55 : 0.86; r *= k; gg *= k; b *= k; }   // (the hollow: sooted fired, a little darker wet)
            }
            return new Color(Mathf.Clamp01((float)r), Mathf.Clamp01((float)gg), Mathf.Clamp01((float)b), 1f);
        }

        /// <summary>Its mesh as it is; shared - don't destroy it. Its foot at y 0, centred across.</summary>
        public static Mesh Build(ItemStack s)
        {
            int key = LookId(s);
            if (meshes.TryGetValue(key, out var have) && have != null) return have;
            var g = Grid(s);
            int LX = g.GetLength(0), LZ = g.GetLength(2), LY = g.GetLength(1);
            bool S(int x, int y, int z) => x >= 0 && y >= 0 && z >= 0 && x < LX && y < LY && z < LZ && g[x, y, z] != 0;
            float ox = LX * 0.5f, oz = LZ * 0.5f;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                    {
                        if (g[x, y, z] == 0) continue;
                        var t = new Vector2((x + 0.5f) / LX, (y * LZ + z + 0.5f) / (LY * LZ));
                        float X0 = (x - ox) * Pixel, X1 = (x + 1 - ox) * Pixel, Y0 = y * Pixel, Y1 = (y + 1) * Pixel, Z0 = (z - oz) * Pixel, Z1 = (z + 1 - oz) * Pixel;
                        if (!S(x, y + 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y1, Z0), new Vector3(X1, Y1, Z0), new Vector3(X1, Y1, Z1), new Vector3(X0, Y1, Z1), Vector3.up, t);
                        if (!S(x, y - 1, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y0, Z1), new Vector3(X1, Y0, Z1), new Vector3(X1, Y0, Z0), Vector3.down, t);
                        if (!S(x - 1, y, z)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X0, Y1, Z0), new Vector3(X0, Y1, Z1), new Vector3(X0, Y0, Z1), Vector3.left, t);
                        if (!S(x + 1, y, z)) Quad(v, n, uv, tris, new Vector3(X1, Y0, Z0), new Vector3(X1, Y0, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y1, Z0), Vector3.right, t);
                        if (!S(x, y, z - 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z0), new Vector3(X1, Y0, Z0), new Vector3(X1, Y1, Z0), new Vector3(X0, Y1, Z0), Vector3.back, t);
                        if (!S(x, y, z + 1)) Quad(v, n, uv, tris, new Vector3(X0, Y0, Z1), new Vector3(X0, Y1, Z1), new Vector3(X1, Y1, Z1), new Vector3(X1, Y0, Z1), Vector3.forward, t);
                    }
            var cols = new Color[v.Count];
            for (int k = 0; k < cols.Length; k++) cols[k] = Color.black;   // (no fire glow)
            var m = new Mesh { name = Name(s) };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.colors = cols;
            m.SetTriangles(tris, 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            return meshes[key] = m;
        }

        /// <summary>Its sheet, for the mesh (each voxel its own pixel: x across, y x LZ + z up); shared.</summary>
        public static Texture2D Texture(ItemStack s) => Texture(s, 0);
        /// <summary>Its sheet with what's cast in it glowing hot (heat 1 - 9, as RotOverlay.Hot - a mold set down, fresh poured: Crucibles; 2026-11-21);
        /// shared.</summary>
        public static Texture2D Texture(ItemStack s, int heat)   // (heat in eighths of a level, 0 - 72, since 2026-11-22 - smooth)
        {
            heat = Mathf.Clamp(heat, 0, 72);
            int key = LookId(s) + 1000000 * heat;
            if (texs.TryGetValue(key, out var have) && have != null) return have;
            var g = Grid(s); int o = ShapeOf(s); bool fired = Look(s) > 0;
            int LX = g.GetLength(0), LZ = g.GetLength(2), LY = g.GetLength(1);
            var px = new Color[LX * LY * LZ];
            for (int x = 0; x < LX; x++)
                for (int y = 0; y < LY; y++)
                    for (int z = 0; z < LZ; z++)
                        px[(y * LZ + z) * LX + x] = g[x, y, z] == 0 ? Color.clear
                            : heat > 0 && g[x, y, z] >= 2 ? RotOverlay.Hot(Colour(g, o, x, y, z, fired), x, z + y * 7, heat / 8f, 0)   // (cast metal or glass, glowing hot)
                            : Colour(g, o, x, y, z, fired);
            var t = new Texture2D(LX, LY * LZ, TextureFormat.RGBA32, false) { name = Name(s), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels(px); t.Apply();
            return texs[key] = t;
        }

        /// <summary>Its 64 x 64 picture, drawn from its voxels: the slab from above, 3 pixels a voxel (the far edge at the top), the light from the
        /// top left - each column its top voxel's colour, darker the deeper it lies and where a wall to the top or left shades it, lighter where it
        /// faces the light - and its front edge, its four layers, below.</summary>
        public static Texture2D Icon(ItemStack s)
        {
            int key = LookId(s);
            if (icons.TryGetValue(key, out var have) && have != null) return have;
            return icons[key] = Draw(s, 64, 64, false);
        }
        /// <summary>Its picture over its slots in the pack (2026-11-23 19:36, user set in the Items page: the plate mold 2 x 2, the stick, half large plate and pipe molds 1 x 2 - the
        /// same drawing as its icon, as big as fits a box that shape); null for the one-slot molds.</summary>
        public static Texture2D LaidIcon(ItemStack s)
        {
            int o = ShapeOf(s);
            int nw = o == Plate ? 128 : o == Stick || o == PlateHalfLarge || o == Pipe ? 64 : 0, nh = nw == 0 ? 0 : 128;
            if (nw == 0) return null;
            int key = LookId(s);
            if (laids.TryGetValue(key, out var have) && have != null) return have;
            return laids[key] = Draw(s, nw, nh, true);
        }
        static readonly Dictionary<int, Texture2D> laids = new Dictionary<int, Texture2D>();
        static Texture2D Draw(ItemStack s, int NW, int NH, bool fill)
        {
            var g = Grid(s); int o = ShapeOf(s); bool fired = Look(s) > 0;
            int LX = g.GetLength(0), LZ = g.GetLength(2), LY = g.GetLength(1);
            // (3 pixels a voxel where it fits - the ingot's and chisel's, as ever; the bigger stick and plate molds fewer, to fit: 2026-11-17 17:17;
            //  over its slots as big as fits, in the middle)
            float C = fill ? Mathf.Min((NW - 6f) / LX, (NH - 6f) / (LZ + LY)) : Mathf.Min(3f, 60f / Mathf.Max(LX, LZ + LY));
            int W = Mathf.RoundToInt(LX * C), HT = Mathf.RoundToInt(LZ * C), HF = Mathf.RoundToInt(LY * C);
            int X0 = (NW - W) / 2, Top = fill ? (NH - (HT + HF)) / 2 : Mathf.Min(4, NH - (HT + HF));
            var px = new Color32[NW * NH];
            int H(int x, int z) { if (x < 0 || z < 0 || x >= LX || z >= LZ) return 0; for (int y = LY - 1; y >= 0; y--) if (g[x, y, z] != 0) return y + 1; return 0; }
            void Put(int x, int yFromTop, Color c) { if (x < 0 || x >= NW || yFromTop < 0 || yFromTop >= NH) return; px[(NH - 1 - yFromTop) * NW + x] = c; }
            for (int i = 0; i < W; i++)
                for (int j = 0; j < HT; j++)
                {
                    int x = Mathf.Min(LX - 1, (int)(i / C)), z = LZ - 1 - Mathf.Min(LZ - 1, (int)(j / C));
                    int h = H(x, z);
                    if (h == 0) continue;
                    var c = Colour(g, o, x, h - 1, z, fired);
                    float k = 1f - (LY - h) * 0.12f;
                    if (H(x, z + 1) > h || H(x - 1, z) > h) k *= 0.72f;   // (shaded by a wall to the top or the left)
                    else if (H(x, z - 1) > h || H(x + 1, z) > h) k *= 1.1f;   // (a wall facing the light)
                    if (h == LY && (z == LZ - 1 || x == 0)) k *= 1.06f;   // (its far and left rims catch the light)
                    Put(X0 + i, Top + j, new Color(c.r * k, c.g * k, c.b * k, 1f));
                }
            for (int i = 0; i < W; i++)   // (the front edge: its layers, darker)
                for (int j = 0; j < HF; j++)
                {
                    int x = Mathf.Min(LX - 1, (int)(i / C)), y = LY - 1 - Mathf.Min(LY - 1, (int)(j / C));
                    if (g[x, y, 0] == 0) continue;
                    var c = Colour(g, o, x, y, 0, fired) * 0.7f; c.a = 1f;
                    Put(X0 + i, Top + HT + j, c);
                }
            var t = new Texture2D(NW, NH, TextureFormat.RGBA32, false) { name = Name(s) + (fill ? " Laid Icon" : " Icon"), filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply();
            return t;
        }

        static void Quad(List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> tris, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nrm, Vector2 t)
        {
            int at = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) { n.Add(nrm); uv.Add(t); }
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), nrm) >= 0f) { tris.Add(at); tris.Add(at + 1); tris.Add(at + 2); tris.Add(at); tris.Add(at + 2); tris.Add(at + 3); }
            else { tris.Add(at); tris.Add(at + 2); tris.Add(at + 1); tris.Add(at); tris.Add(at + 3); tris.Add(at + 2); }
        }
    }
}
