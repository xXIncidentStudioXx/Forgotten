using Forgotten.Blocks;

namespace Forgotten.Player
{
    /// <summary>
    /// Block tiers, 0 - 9 (2026-10-31 17:09, user: "lets devid the blocks and placibles in to tears 0-9 0 being able to be picked up by
    /// hand and every thing post needing tools"). Every block has a tier and the tools that work on it; every tool has a tier and a type.
    /// A tool breaks a block when it's one of the block's tools and its tier is at least the block's. Tier 0 comes up by hand: Right Mouse
    /// held on it with an empty hand, as rocks and sticks are (the user chose "Hold right-click"). The user chose "Deeper waits": the
    /// Scrap Metal Pickaxe (tier 2) breaks stone, and Old Stone (3) and Hollowstone (4) wait for better picks. Tiers 5 - 9 are open.
    ///
    ///   tier 0  by hand    tall grass, vines, rope grass (sprout, young; the full tuft is pulled for fiber), seedlings, saplings, young
    ///                      trees, slime corpses, leaves, crafting tables and the rope grass bulb (since 2026-11-01); and the loose things - rocks, flint, sticks, scrap metal, cones (BlockType.lying)
    ///   tier 1  first tools: the Flint Axe - logs, planks, crude planks and their halves and stairs, ladders; the Wooden Shovel - dirt, grass, sand, gravel, clay; the Flint Knife - tier 0's plants and leaves faster
    ///   tier 1  also the Scrap Metal Pickaxe - stone, stone slabs, cobblestone (tier 2 till 2026-11-01 00:32)
    ///   tier 3  Old Stone (a pick of tier 3, not made yet)
    ///   tier 4  Hollowstone (a pick of tier 4, not made yet)
    ///   tier 5  obsidian (a pick of tier 5, not made yet - 2026-11-12)
    ///           stalactites and stalagmites at their stone's tier: grey 1, Old Stone 3, Hollowstone 4 (2026-11-07)
    ///   never   unbreakable stone, water, lava (Tier -1)
    ///
    /// A block not in the table: a loose thing tier 0 by hand, a cross (a plant) tier 0 by hand and knife, anything else tier 2 for the pick
    /// - so a new block that's forgotten here still comes out, and shows up as needing a place.
    /// </summary>
    public static class BlockTiers
    {
        /// <summary>The tool types a block can want (a mask: a block can take more than one).</summary>
        [System.Flags]
        public enum Tool : byte { None = 0, Hand = 1, Axe = 2, Shovel = 4, Pick = 8, Knife = 16 }

        /// <summary>The highest tier.</summary>
        public const int MaxTier = 9;

        /// <summary>A block's tier, 0 - 9, and the tools that work on it; tier -1: never broken.</summary>
        public static int Tier(BlockType b) { Look(b, out int t, out _); return t; }

        static void Look(BlockType b, out int tier, out Tool tools)
        {
            tier = -1; tools = Tool.None;
            if (b == null) return;
            if (b.unbreakable || b.liquid) return;
            b = b.Upright;   // (a log laid on its side, a turned half or stair: as the block it was made as)
            string id = b.id ?? "";
            if (b.lying != LyingShape.None) { tier = 0; tools = Tool.Hand; return; }   // (rocks, flint, sticks, scrap, cones: picked up by hand)
            switch (id)
            {
                // ---- tier 0: by hand (the knife cuts the plants too)
                case "tall_grass": case "vines": case "rope_grass": case "rope_grass_sprout": case "rope_grass_young":
                    tier = 0; tools = Tool.Hand | Tool.Knife; return;
                case "pine_seedling": case "pine_sapling": case "pine_young": case "birch_seedling": case "birch_sapling": case "birch_young":
                case "slime_corpse": case "slime_corpse_full":
                    tier = 0; tools = Tool.Hand; return;
                // ---- tier 1: the first tools
                case "log": case "birch_log": case "planks": case "ladder":
                    tier = 1; tools = Tool.Axe; return;
                case "rope_grass_bulb":   // (tier 0 since 2026-11-01 00:31, user: "move rope grass bulb to tear 0 as well" - by hand, or the axe; tier 1 till then)
                    tier = 0; tools = Tool.Hand | Tool.Axe; return;
                case "leaves": case "birch_leaves":   // (tier 0 since 2026-11-01 00:28, user: "lets move leaves to tear 0" - by hand too; tier 1 till then)
                    tier = 0; tools = Tool.Hand | Tool.Axe | Tool.Knife; return;
                case "dirt": case "grass": case "sand": case "gravel": case "clay":
                case "clay_slab": case "clay_stairs":   // (clay's slab and stairs: as clay, for the shovel - 2026-11-16)
                case "iron_scrap_dirt":   // (iron scrap buried in dirt: as dirt, for the shovel - 2026-11-08 21:04)
                case "snow_grass":   // (snowy grass: as grass - 2026-11-05)
                    tier = 1; tools = Tool.Shovel; return;
                case "snow_sheet":   // (a sheet of snow: brushed away by hand, or the shovel - 2026-11-05)
                    tier = 0; tools = Tool.Hand | Tool.Shovel; return;
                // ---- stone, deeper and harder: stone tier 1 (2 till 2026-11-01 00:32 - the Scrap Metal Pickaxe went to tier 1, user: "lets make the
                // scrap metal pick tear 1", and stone with it so it still breaks it), Old Stone 3, Hollowstone 4
                case "stone": case "stone_slab": case "stone_slab_full":
                case "iron_scrap_ore":   // (iron scrap in stone: as stone, the Iron Scrap Pickaxe's - 2026-11-08 21:04)
                    tier = 1; tools = Tool.Pick; return;
                case "sandstone":   // (sand pressed into stone, under the sand: soft, for the first pick, as stone - 2026-11-27)
                    tier = 1; tools = Tool.Pick; return;
                case "old_stone":
                    tier = 3; tools = Tool.Pick; return;
                case "deep_stone":   // (Hollowstone)
                    tier = 4; tools = Tool.Pick; return;
                case "obsidian":   // (2026-11-12 17:09, user: "Lets make obsidian block"; chose "A better pick (not made yet)": tier 5, past every pick so far)
                    tier = 5; tools = Tool.Pick; return;
                // (stalactites and stalagmites - 2026-11-07: for the pick, at their stone's tier, so the deep stones' rocks still wait for better picks)
                case "stalactite": case "stalagmite":
                    tier = 1; tools = Tool.Pick; return;
                case "old_stalactite": case "old_stalagmite":
                    tier = 3; tools = Tool.Pick; return;
                case "hollow_stalactite": case "hollow_stalagmite":
                    tier = 4; tools = Tool.Pick; return;
                // (cobblestone of every stone: laid stones, loose enough for the first pick - 2026-10-31 22:59)
                case "cobblestone": case "old_cobblestone": case "hollow_cobblestone":
                case "cobblestone_slab": case "old_cobblestone_slab": case "hollow_cobblestone_slab":         // (their slabs and stairs - 2026-11-03)
                case "cobblestone_stairs": case "old_cobblestone_stairs": case "hollow_cobblestone_stairs":
                    tier = 1; tools = Tool.Pick; return;   // (1 with stone since 00:32)
            }
            // the crude planks, their halves and stairs, and the crafting tables: wood, for the axe
            // the crafting tables: tier 0, taken up whole by hand (2026-11-01 00:29, user: "move the crafting table to tear 0" - held right-click,
            // BlockInteractor.PickUpTable; tier 1 for the axe till then, though a left click on one always opened it)
            if (b.table) { tier = 0; tools = Tool.Hand; return; }
            if (id == BoxStore.Id || id == BoxStore.BirchId || id == BoxStore.MixedId) { tier = 0; tools = Tool.Hand | Tool.Axe; return; }   // (the Crude Box: broken by hand, or quicker with the axe - 2026-11-07)
            if (b.door) { tier = 0; tools = Tool.Hand | Tool.Axe; return; }   // (a crude door, either half: broken by hand, or quicker with the axe, as the box - 2026-11-27)
            if (FurnaceStore.IsFurnace(b)) { tier = 1; tools = Tool.Pick; return; }
            if (b.pane) { tier = 0; tools = Tool.Hand | Tool.Pick; return; }   // (a Glass Pane: taken out by hand, or with a pick - 2026-11-20)
            if (b.anvil) { tier = 1; tools = Tool.Pick; return; }   // (the Stone Anvil: hewn stone, for the pick - 2026-11-18)   // (the Crude Furnace: stones and clay, for the pick, as cobblestone - 2026-11-07)
            if (id.StartsWith("crude_planks") || id.StartsWith("crude_birch_planks")) { tier = 1; tools = Tool.Axe; return; }
            // not in the table
            if (b.cross) { tier = 0; tools = Tool.Hand | Tool.Knife; return; }
            tier = 2; tools = Tool.Pick;
        }

        /// <summary>What a held thing is as a tool: its type (Tool.None if it isn't one) and its tier.</summary>
        public static Tool ToolOf(ItemKind k, out int tier)
        {
            switch (k)
            {
                case ItemKind.FlintAxe: tier = 1; return Tool.Axe;
                case ItemKind.FlintKnife: tier = 1; return Tool.Knife;
                case ItemKind.Shovel: tier = 1; return Tool.Shovel;
                case ItemKind.ScrapAxe: tier = 2; return Tool.Axe;      // (2026-11-12 18:06, user: "Lets make a scrap metel axe and shovel": tier 2)
                case ItemKind.ScrapShovel: tier = 2; return Tool.Shovel;
                case ItemKind.ScrapSword: tier = 2; return Tool.Knife;   // (the Iron Scrap Sword - 2026-11-27: it cuts what the knife cuts, leaves and plants, swung as the axe)
                case ItemKind.ScrapPickaxe: tier = 1; return Tool.Pick;   // (tier 1 since 2026-11-01 00:32, user: "lets make the scrap metal pick tear 1")
                case ItemKind.Empty: tier = 0; return Tool.Hand;
                default: tier = 0; return Tool.None;
            }
        }

        /// <summary>Does this tool (or an empty hand) work on this block - one of its tools, of its tier or higher?</summary>
        public static bool CanBreak(ItemKind k, BlockType b)
        {
            Look(b, out int need, out var tools);
            if (need < 0) return false;
            var t = ToolOf(k, out int has);
            return t != Tool.None && (tools & t) != 0 && has >= need;
        }

        /// <summary>The right kind of tool, but too low a tier for it (a note to say so).</summary>
        public static bool TooWeak(ItemKind k, BlockType b)
        {
            Look(b, out int need, out var tools);
            if (need < 0) return false;
            var t = ToolOf(k, out int has);
            return t != Tool.None && (tools & t) != 0 && has < need;
        }

        // ---- the tools' tiers (2026-10-31 17:31, user: "Lets tear the tools as well"): every tool and weapon has a tier too, 0 - 9, shown by
        // its name with the blocks' (Suffix). A digging tool's tier is how hard a block it takes (ToolOf); the simple ones - made or picked up
        // with no tool, and breaking no block - are tier 0:
        //   tier 0  a sharpened fallen stick (any size), the Large Bone swung as a club, the Large Rock and Large Flint worked with on the grid
        //   tier 1  a sharpened crude stick (any size, either wood - 2026-11-03 15:16; 0 till then), the Flint Axe, the Flint Knife, the Wooden Shovel, the Scrap Metal Pickaxe (tier 2 till 2026-11-01 00:32)
        //   tier 2 - 9  open (a tier 3 pick for Old Stone, a tier 4 for Hollowstone)

        /// <summary>A tool's (or weapon's) tier, 0 - 9; -1 if it isn't one.</summary>
        public static int ToolTier(ItemStack s)
        {
            if (s.IsEmpty) return -1;
            if (ToolOf(s.kind, out int t) != Tool.None && s.kind != ItemKind.Empty) return t;
            if (SharpStick.Is(s)) return IsCrudeStick(s.kind) ? 1 : 0;   // (a sharpened crude stick tier 1 - 2026-11-03 15:16, user: "lets move the crude sticks and crude sharp stick to tear 1")
            if (s.kind == ItemKind.LargeBone) return 0;
            if (s.kind == ItemKind.Block && s.block != null && s.block.lyingSize == 2 && (s.block.lying == LyingShape.Rocks || s.block.lying == LyingShape.Flint)) return 0;
            return -1;
        }

        // ---- every other item's tier, 0 - 9 (2026-11-03 01:48, user: "lets tear al the items in the gaem"): how hard it is to make, as the
        // food's - a thing made is a tier above the highest thing it's made of, and anything cut from wood with a flint tool is tier 2:
        //   tier 0  as it's found, picked, dug or butchered: the fallen sticks, rope fiber, the tree seeds, a clay lump, hide, wool, a feather,
        //           the small and medium bones, a bear's hide, claws and teeth, the Tarnished Ring
        //   tier 1  made by hand from those: Woven Fiber Fabric, Bone Meal, a Bone Needle, the torches; every rope and string - short, medium
        //           and long (2026-11-03 16:22, user: "lets make all rope and string tear 1"; String and Rope were 2, the long ones 3); and the
        //           crude sticks (15:16, user: "lets move the crude sticks and crude sharp stick to tear 1"; 2 till then)
        //           and wood cut with the Flint Axe - cut logs, crude planks, plank squares - and the Burnt Plank (16:51, user: "lets move cut
        //           logs crude planks crude plank square and burnt plank to tear 1"; 2, and 3, till then)
        //           and every light thing - the torches, the Burning Plank lit or put out, the Campfire, the Spit Roaster, the Smoker Stick
        //           (16:58, user: "move all light items to tear 1"; 3, the smoker 4, till then)
        //   tier 2  (none yet)
        //   tier 3  the Rope Belt, the Backpack
        //   tier 4 - 9  open
        // The spawns and the test things have none.
        /// <summary>A crude stick of either wood, any size (cut from a crude plank with the Flint Knife, or down from one with the axe).</summary>
        static bool IsCrudeStick(ItemKind k) => k == ItemKind.CrudeStick || k == ItemKind.CrudeBirchStick || k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeBirchMediumStick || k == ItemKind.CrudeShortStick || k == ItemKind.CrudeBirchShortStick;
        /// <summary>An item's tier by how hard it is to make (not a tool, food or block), 0 - 9; -1 if it has none.</summary>
        public static int ItemTier(ItemStack s)
        {
            if (s.IsEmpty) return -1;
            switch (s.kind)
            {
                case ItemKind.SmallStick: case ItemKind.Stick: case ItemKind.LargeStick: case ItemKind.RopeFiber: case ItemKind.PineSeed: case ItemKind.BirchSeed:
                case ItemKind.ClayLump: case ItemKind.MediumClayLump: case ItemKind.SmallClayLump: case ItemKind.Hide: case ItemKind.Wool: case ItemKind.Feather: case ItemKind.SmallBone: case ItemKind.MediumBone:
                case ItemKind.BearHide: case ItemKind.BearClaw: case ItemKind.BearTooth: case ItemKind.Ring:
                    return 0;
                case ItemKind.ShortString: case ItemKind.String: case ItemKind.LongString: case ItemKind.ShortRope: case ItemKind.Rope: case ItemKind.LongRope:   // (all rope and string 1 - 2026-11-03 16:22, user: "lets make all rope and string tear 1"; String and Rope were 2, the long ones 3)
                case ItemKind.CutLog: case ItemKind.CutBirchLog: case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: case ItemKind.BurntPlank:   // (cut wood and the burnt plank 1 - 2026-11-03 16:51, user: "lets move cut logs crude planks crude plank square and burnt plank to tear 1"; 2, and 3, till then)
                case ItemKind.WovenFabric: case ItemKind.BoneMeal: case ItemKind.BoneNeedle: case ItemKind.WoodenNeedle: case ItemKind.Spool: case ItemKind.SewingKit:   // (the Wooden Needle, the spool and the Sewing Kit 1 too - 2026-11-15)
                case ItemKind.Torch: case ItemKind.PutOutTorch: case ItemKind.UnlitTorch:
                case ItemKind.BurningPlank: case ItemKind.PutOutPlank: case ItemKind.Campfire: case ItemKind.SpitRoaster: case ItemKind.SmokerStick: case ItemKind.BurntTorch:   // (and the Burnt Down Torch - 2026-11-03 20:32)   // (every light thing 1 - 2026-11-03 16:58, user: "move all light items to tear 1"; 3, the smoker 4, till then)
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick:   // (the crude sticks 1 - 2026-11-03 15:16; 2 till then)
                    return 1;
                case ItemKind.StoneHammer: case ItemKind.WoodenTongs:   // (2026-11-17 22:16, user: "ok lets mark them as tear 1 nad give them durabilty")
                    return 1;
                case ItemKind.Charcoal: case ItemKind.Ash:   // (what fire leaves - 2026-11-08 15:02)
                    return 1;
                case ItemKind.FiredBrick: case ItemKind.UnfiredBrick: case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.UnfiredClayStickSmall: case ItemKind.ClayStickSmall:   // (what the Crude Furnace makes - 2026-11-07)
                case ItemKind.WroughtIronIngot:   // (cast in the ingot mold - 2026-11-16)
                case ItemKind.RotIronThird: case ItemKind.RotIronNugget: case ItemKind.RotIronPlate: case ItemKind.RotIronStick: case ItemKind.RotIronPlateHalfLarge: case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronPlateMedium: case ItemKind.RotIronPlateSmall: case ItemKind.RotIronStickMedium: case ItemKind.RotIronStickSmall: case ItemKind.RotIronBall: case ItemKind.RotIronChisel: case ItemKind.RotIronPipe: case ItemKind.RotIronPipeMedium: case ItemKind.RotIronPipeShort:   // (cut from it - 2026-11-17 00:39; plate and stick cast 00:53)
                case ItemKind.ClayCrucible:   // (fired in it - 2026-11-08 18:43)
                case ItemKind.IngotMold:   // (2026-11-11 01:49)
                    return 2;
                case ItemKind.UnfiredCrucible: return 1;
                case ItemKind.UnfiredIngotMold: return 1;
                case ItemKind.CrudeShield: case ItemKind.SmallCrudeShield: case ItemKind.LargeCrudeShield: return 1;   // (2026-11-11; the three sizes 2026-11-12)
                case ItemKind.RopeBelt: case ItemKind.Backpack:
                    return 3;
                default: return -1;
            }
        }

        /// <summary>Anything's tier: a tool's, a food's (BeastItems.FoodTier - 2026-11-03), any other item's (ItemTier - 01:48), else a block's
        /// (a block that can't be broken, or anything else, -1).</summary>
        public static int TierOf(ItemStack s)
        {
            int t = ToolTier(s);
            if (t >= 0) return t;
            t = BeastItems.FoodTier(s);
            if (t >= 0) return t;
            t = ItemTier(s);
            if (t >= 0) return t;
            return !s.IsEmpty && s.kind == ItemKind.Block && s.block != null ? Tier(s.block) : -1;
        }

        /// <summary>What goes after a thing's name where it's shown - "  (tier 2)" - or nothing.</summary>
        public static string Suffix(ItemStack s) { int t = TierOf(s); return t < 0 ? "" : "  (tier " + t + ")"; }

        /// <summary>A tier said in words, for notes and the pack ("tier 3").</summary>
        public static string Words(int tier) => tier < 0 ? "can't be broken" : tier == 0 ? "tier 0 - by hand" : "tier " + tier;
    }
}
