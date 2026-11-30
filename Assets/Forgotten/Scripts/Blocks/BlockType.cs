using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>Small things lying loose on the ground, drawn as little solid bits (see BlockType.lying).</summary>
    public enum LyingShape : byte { None = 0, Rocks = 1, Flint = 2, Stick = 3, Scrap = 4, Cone = 5, ScrapPlate = 6, ScrapBlade = 7 }   // (ScrapPlate, ScrapBlade: more scrap parts - a rusted plate, a rusted blade - in three sizes, 2026-11-08 18:02, user: 'Lets make more scrap parts plate blade'; chose: found lying around, parts for tools (and melted down), small / medium / large)   // (Scrap: scrap metal, 2026-10-28; Cone: a pine's or birch pine's cone, lyingSize 0 pine, 1 birch - 2026-10-30)

    /// <summary>
    /// Data for one kind of block (dirt, stone, ...). Create new ones via
    /// Assets > Create > Forgotten > Block Type.
    /// </summary>
    [CreateAssetMenu(fileName = "NewBlock", menuName = "Forgotten/Block Type")]
    public class BlockType : ScriptableObject
    {
        [Tooltip("Unique lowercase id, e.g. \"dirt\". Used for saving and lookups.")]
        public string id;

        public string displayName;

        [Tooltip("Material for the sides (and every face that has no override below). Also the hotbar icon.")]
        public Material material;
        [Tooltip("Optional: different material for the top face (e.g. grass).")]
        public Material topMaterial;
        [Tooltip("Optional: different material for the bottom face.")]
        public Material bottomMaterial;

        /// <summary>Material for a face (0 +x, 1 -x, 2 +y, 3 -y, 4 +z, 5 -z): the top and bottom materials on the faces the block's
        /// axis runs out of - up and down (2, 3) for a block standing upright, the ends (0, 1 or 4, 5) for one laid along x or z - and
        /// the side material on the rest.</summary>
        public Material MaterialForFace(int face)
        {
            if (frontMaterial != null && face == frontFace) return frontMaterial;   // (a block with a front - the Crude Furnace's mouth, 2026-11-07)
            int end = axis == 1 ? 0 : axis == 2 ? 4 : 2;
            if (face == end && topMaterial != null) return topMaterial;
            if (face == end + 1 && bottomMaterial != null) return bottomMaterial;
            return material;
        }

        [Header("Laid on its side")]
        [Tooltip("Which way the block's axis runs: 0 up (as made), 1 along x (east-west), 2 along z (north-south). Set on the laid " +
                 "variants (Log East-West ...), which are made by the block builder and never offered on their own.")]
        [Range(0, 2)] public int axis;
        [Tooltip("For a laid variant: the block it's a turned copy of (what breaking it gives back).")]
        public BlockType upright;
        [Tooltip("For a block that can be laid on its side: its copies laid along x and along z. Put down against the side of a block, " +
                 "it lies along the face clicked (2026-10-26, user: \"let's make it so you can rotate blocks before placing them\"; " +
                 "chose: up / north-south / east-west, from the face clicked).")]
        public BlockType alongX, alongZ;
        /// <summary>The block as it's made and carried: itself, or the upright block a laid variant was turned from.</summary>
        public BlockType Upright => upright != null ? upright : this;
        /// <summary>This block put down against a face whose normal is n: laid along x or z when it can be, else as it is.</summary>
        public BlockType LaidFor(Vector3Int n) => n.x != 0 && alongX != null ? alongX : n.z != 0 && alongZ != null ? alongZ : this;

        [Header("Stairs")]
        [Tooltip("For a stair (2026-10-26, user: \"let's have 2 and 3 crude planks make half and stair blocks respectively\"): its eight " +
                 "turned copies - [facing + 4 if upside down], facing 0 its high back toward +z, 1 +x, 2 -z, 3 -x. Set on the stair as " +
                 "made (which is copy 0 itself); the others point back at it through upright, and are never offered on their own.")]
        public BlockType[] stairTurns;
        [Tooltip("A stair: a half-block step across its cell and a half-block rise along its back (StairShape).")]
        public bool stair;
        [Tooltip("A crafting table: a worktop on four legs (TableShape); right-clicked, it opens a 3 x 3 making grid (2026-10-27).")]
        public bool table;
        [Tooltip("A crude box: drawn as BoxShape - a chest of boards on runners, posts lashed at its corners, a strapped lid; not a whole block " + "(2026-11-08 00:58, user: \"ok lets make the crude box not take up a full blockand mor detaled\")")]
        public bool box;
        [Tooltip("An anvil (the Stone Anvil): drawn as AnvilShape, turned by facing - a foot, a waist, a flat face, a horn and a heel (2026-11-18).")]
        public bool anvil;
        [Tooltip("The Rot Iron Anvil: an anvil drawn as IronAnvilShape - a proper smith's anvil, its horn tapering (2026-11-19).")]
        public bool ironAnvil;
        [Tooltip("A Glass Pane: drawn as a thin upright sheet (PaneShape) joined to the panes and solid blocks beside it; see-through (2026-11-20).")]
        public bool pane;
        [Tooltip("A crude door's half (2026-11-27, user: \"Lets make doors\"): drawn as DoorShape - a leaf of boards, turned by facing, shut across its " +
                 "cell's near side or swung open along its hinge side. Two cells tall: this half and the other (doorTop) change together (BlockWorld).")]
        public bool door;
        [Tooltip("A door standing open: swung a quarter turn on its hinge, not solid (walked through).")]
        public bool doorOpen;
        [Tooltip("A door's top half (the cell above its bottom half).")]
        public bool doorTop;
        [Tooltip("For a door: its sixteen halves - [facing + 4 if open + 8 if the top], facing 0 the way you looked putting it down was +z (0 +z, " +
                 "1 +x, 2 -z, 3 -x). Set on the door as made (its shut bottom half facing +z, copy 0 itself); the others point back at it through " +
                 "upright and are never offered on their own.")]
        public BlockType[] doorTurns;
        /// <summary>This door's half turned to face (0 +z, 1 +x, 2 -z, 3 -x - the way you looked), open or shut, the top or the bottom; null if it isn't a door.</summary>
        public BlockType DoorFor(int facing, bool open, bool top)
        {
            var s = Upright;
            if (s.doorTurns == null || s.doorTurns.Length < 16) return null;
            return s.doorTurns[(facing & 3) + (open ? 4 : 0) + (top ? 8 : 0)];
        }
        [Tooltip("A stair's facing: which way its high back is - 0 +z, 1 +x, 2 -z, 3 -x (the way you looked putting it down).")]
        [Range(0, 3)] public int stairFacing;
        [Tooltip("A stair hung upside down: its full half along the top of its cell, the step under it.")]
        public bool stairUpsideDown;
        /// <summary>This stair put down facing (0 +z, 1 +x, 2 -z, 3 -x), upside down or not; anything else as it is.</summary>
        public BlockType StairFor(int facing, bool upsideDown)
        {
            var s = Upright;
            if (s.stairTurns == null || s.stairTurns.Length < 8) return this;
            var t = s.stairTurns[(facing & 3) + (upsideDown ? 4 : 0)];
            return t != null ? t : this;
        }

        [Header("Half block ways")]
        [Tooltip("For a half block that can go other ways (2026-10-26, user: \"for half blocks let's hit R to flip them to stand upright " +
                 "and have the ability to place them on the upper and lower half of a block\"): its copy in each spot - [0] itself (the " +
                 "bottom), [1] the top, [2 - 5] standing upright in the +z, +x, -z, -x half (HalfShape). Set on the half as made; the " +
                 "others point back at it through upright and are never offered on their own.")]
        public BlockType[] halfTurns;
        [Tooltip("Which half of its cell a half block fills: 0 the bottom, 1 the top, 2 - 5 upright in the +z, +x, -z, -x half.")]
        [Range(0, 5)] public int halfSpot;
        /// <summary>This half block in a spot (HalfShape): its copy there, or null if it has none (the bottom is itself).</summary>
        public BlockType HalfFor(int spot)
        {
            var s = Upright;
            if (s.halfTurns == null || s.halfTurns.Length < 6) return spot == 0 ? s : null;
            return s.halfTurns[Mathf.Clamp(spot, 0, 5)];
        }

        [Header("Facing")]
        [Tooltip("A block with a front (the Crude Furnace, 2026-11-07, user: \"Lets make a furnace from clay stone and gravel\"): the material " +
                 "on its front face (frontFace: 0 +x, 1 -x, 4 +z, 5 -z); none for every other block.")]
        public Material frontMaterial;
        [Range(0, 5)] public int frontFace;
        [Tooltip("For a block with a front: its eight copies - [facing + 4 if lit], facing 0 the way you looked putting it down was +z (its " +
                 "front toward -z, at you), 1 +x, 2 -z, 3 -x. Set on the block as made (copy 0 itself); the others point back at it through " +
                 "upright and are never offered on their own.")]
        public BlockType[] facingTurns;
        [Range(0, 3)] public int facing;
        [Tooltip("A Crude Furnace: drawn as FurnaceShape, turned by facing - a hearth, walls round a hollow with an open mouth, a dome (2026-11-07 19:49).")]
        public bool furnace;
        [Tooltip("A lit copy (the furnace burning: its mouth aglow).")]
        public bool facingLit;
        /// <summary>This block turned to face (0 +z, 1 +x, 2 -z, 3 -x - the way you looked), lit or not; anything without turns as it is.</summary>
        public BlockType FacingFor(int facing, bool lit)
        {
            var s = Upright;
            if (s.facingTurns == null || s.facingTurns.Length < 8) return this;
            var t = s.facingTurns[(facing & 3) + (lit ? 4 : 0)];
            return t != null ? t : this;
        }

        [Tooltip("Turn each face's texture a random 0/90/180/270 degrees so repeats are less obvious. " +
                 "Sides stay upright on blocks with a separate top material (e.g. grass), so the grass edge stays on top.")]
        public bool randomRotation = true;

        [Tooltip("Seconds to break by hand. 0 = instant.")]
        [Min(0f)] public float hardness = 1f;

        [Tooltip("Whether the player and creatures collide with it.")]
        public bool isSolid = true;

        [Tooltip("Has see-through gaps (like leaves), so faces of blocks behind it are still drawn.")]
        public bool seeThrough;

        /// <summary>Number used inside chunks. Assigned by the BlockRegistry at runtime.</summary>
        [Tooltip("Can't be broken by anything, not even the test pickaxe.")]
        public bool unbreakable;

        [Tooltip("A liquid (lava): you can move through it, can't target or mine it, and can place blocks into it. It still blocks light and hides the faces of blocks next to it.")]
        public bool liquid;

        [Tooltip("Gives off its own glow and a warm light around it (lava).")]
        public bool glows;

        [Tooltip("Which liquid this is part of (\"lava\", \"water\"): a source and its flowing steps share it.")]
        public string liquidGroup;

        [Tooltip("For flowing liquids: 0 = a source block, 1+ = how far it has flowed from one.")]
        public int flowLevel;

        [Tooltip("Falls when there's nothing under it (sand, gravel).")]
        public bool falls;

        [Tooltip("Not offered on the hotbar (e.g. the flowing-lava steps).")]
        public bool hideFromHotbar;

        [Tooltip("Drawn as two crossed, see-through pictures instead of a cube (standing grass).")]
        public bool cross;

        [Tooltip("A web (2026-11-07): any of you in it, you're caught - you crawl through it slowly, can't jump, and sink through it slowly " +
                 "if you fall into it (PlayerController).")]
        public bool web;

        [Tooltip("How many blocks tall its crossed pictures stand (cross blocks only). Taller than 1 reaches up into the cell above. " +
                 "Each look in its texture is this many squares tall, so the pixels stay the size of a block's.")]
        [Range(1, 3)] public int crossHeight = 1;

        [Tooltip("Lies loose on the ground as a few small solid bits (rocks, a flint, a stick) instead of crossed pictures. " +
                 "Keep cross on too, so it's handled like a picture everywhere else (its icon, held, dropped). Picked up with a click. " +
                 "Its texture is its icon on a clear background; the bits take their colour from the middle of it.")]
        public LyingShape lying;

        [Tooltip("How big a thing lying on the ground is: 0 small, 1 medium, 2 large (rocks and flint - each size is its own block).")]
        [Range(0, 2)] public int lyingSize = 1;

        [Tooltip("A stalactite (hanging from the stone above it) or a stalagmite (standing on the stone below it): drawn as a tapered spike of " +
                 "small boxes (SpikeModels), the cells of one in a column tapering together. Bumped into only where it is (its own box); broken, it gives a rock of its stone.")]
        public SpikeShape spike;

        [Tooltip("Placing a block here, or a liquid or falling block reaching it, simply replaces it (standing grass).")]
        public bool replaceable;

        [Tooltip("Can be climbed (a ladder, vines): drawn flat against the walls beside it instead of crossed (keep cross on too, so it's handled like a picture everywhere else).")]
        public bool climbable;

        [Tooltip("How fast it's climbed, blocks a second (climbable blocks only).")]
        [Min(0.5f)] public float climbSpeed = 2.4f;

        [Tooltip("How tall it is, of a whole block (1 = a full cube). Shorter blocks sit on the bottom of their cell: " +
                 "their top is drawn lower and their sides are cut down (the texture cut, not squashed) - a slime's corpse is 0.5.")]
        [Range(0.05f, 1f)] public float height = 1f;

        [Tooltip("For a half block: the full block two of it make, stacked (place one on another). Faces between them aren't drawn: one mass.")]
        public BlockType fullBlock;
        [Tooltip("For a full block made of two halves: the half it's made of - breaking it gives two of them.")]
        public BlockType halfBlock;

        [System.NonSerialized] public ushort NumericId;

        [Header("Audio (optional)")]
        public AudioClip breakSound;
        public AudioClip placeSound;
    }
}
