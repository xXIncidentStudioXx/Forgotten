using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    // ADD NEW ITEMS AT THE END ONLY, with the next number - never reorder, renumber or delete one. Saved worlds keep each item
    // as this number, so a kind moved or taken out turns every kept one after it into something else. (A kind no longer
    // used: leave it in, unused.) The numbers go to 65535 (ushort, save version 33 - 2026-10-30).
    /// <summary>What a slot can hold.</summary>
    // (gone - 2026-11-25 23:39, user: "lets look at the item code list and remove unused items": Pickaxe 2, Blade 10, DarkPlayer 12, TrainingDummy 21, EvilDummy 22, CrudeMetal 74 - their numbers not to be used again)
    public enum ItemKind : ushort { Empty = 0, Block = 1, Torch = 3, PutOutTorch = 4, UnlitTorch = 5, Backpack = 6, PaleSlime = 7, Rat = 8, Ring = 9, Stick = 11, SmallStick = 13, LargeStick = 14, RopeFiber = 15, ShortRope = 16, Rope = 17, LongRope = 18, FlintAxe = 19, WovenFabric = 20, CutLog = 23, CutBirchLog = 24, CrudePlank = 25, CrudeBirchPlank = 26, FlintKnife = 27, ShortString = 28, String = 29, LongString = 30, CrudeSquare = 31, CrudeBirchSquare = 32, CrudeStick = 33, CrudeBirchStick = 34, CrudeMediumStick = 35, CrudeBirchMediumStick = 36, CrudeShortStick = 37, CrudeBirchShortStick = 38, RopeBelt = 39, Shovel = 40, ClayLump = 41, BurningPlank = 42, PutOutPlank = 43, BurntPlank = 44, Campfire = 45, RawMeat = 46, CookedMeat = 47, Hide = 48, Animal = 49, Wool = 50, Feather = 51, Egg = 52, SmallBone = 53, MediumBone = 54, LargeBone = 55, BoneMeal = 56, BoneNeedle = 57, Fat = 58, SpoiledMeat = 59, PineSeed = 60, BirchSeed = 61, ScrapPickaxe = 62, BearHide = 63, BearClaw = 64, BearTooth = 65, SpitRoaster = 66, SmokerStick = 67, SmokedMeat = 68, DriedMeat = 69, BurntTorch = 70, SpiderSilk = 71, SpiderFang = 72, SpiderChitin = 73, FiredBrick = 75, SpiderHead = 76, Charcoal = 77, Ash = 78, UnfiredCrucible = 79, ClayCrucible = 80, UnfiredIngotMold = 81, IngotMold = 82, CrudeShield = 83, SmallCrudeShield = 84, LargeCrudeShield = 85, CrudeFiberHood = 86, CrudeFiberTunic = 87, CrudeFiberTrousers = 88, CrudeFiberFootWrap = 89, ScrapAxe = 90, ScrapShovel = 91, CrudeFiberGlove = 92,
        LightWoodHelmet = 93, LightWoodChestplate = 94, LightWoodLegPlates = 95, LightWoodBoot = 96, LightWoodPauldron = 97, LightWoodGauntlet = 98, MediumWoodHelmet = 99, MediumWoodChestplate = 100, MediumWoodLegPlates = 101, MediumWoodBoot = 102, MediumWoodPauldron = 103, MediumWoodGauntlet = 104, HeavyWoodHelmet = 105, HeavyWoodChestplate = 106, HeavyWoodLegPlates = 107, HeavyWoodBoot = 108, HeavyWoodPauldron = 109, HeavyWoodGauntlet = 110, WoodenNeedle = 111, Spool = 112, SewingKit = 113, WroughtIronIngot = 114, RotIronThird = 115, RotIronNugget = 116, RotIronPlate = 117, RotIronStick = 118, StoneHammer = 119, RotIronChisel = 120, WoodenTongs = 121, SmallClayLump = 122, MediumClayLump = 123, UnfiredBrick = 124, RotIronPlateMedium = 125, RotIronPlateSmall = 126, RotIronStickMedium = 127, RotIronStickSmall = 128, RotIronBall = 129, RotIronPlateHalfLarge = 130, RotIronPlateHalfMedium = 131, RotIronPipe = 132, UnfiredClayStick = 133, ClayStick = 134, UnfiredClayStickMedium = 135, ClayStickMedium = 136, UnfiredClayStickSmall = 137, ClayStickSmall = 138, RotIronPipeMedium = 139, RotIronPipeShort = 140, ScrapSword = 141 }   // (the medium and short pipes - 2026-11-25 21:18)   // (the medium and small clay sticks - 2026-11-25 12:53)   // (the Wrought Iron Ingot - 2026-11-16 21:42 - WroughtIronIngot)   // (the Crude Spool and the Sewing Kit - 2026-11-15 - Sewing)   // (the Wooden Needle, pine or birch by its uses - 2026-11-15, user: "ok lets make wooden sowing needles" - WoodenNeedle)   // (crude wooden plate armour, light, medium and heavy - 2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate)   // (the spider's - 2026-11-07)   // (Fat 2026-10-29 21:35: uses 1 Tallow - BeastItems)   // (Stick 2026-10-24: a weapon - the Medium Stick since 2026-10-25, with a Small Stick (stacks, not a weapon) and a Large Stick (a longer, heavier weapon))

    /// <summary>Some of one thing: a block, a tool, a kind of torch.</summary>
    public struct ItemStack
    {
        public ItemKind kind;
        public BlockType block;   // (for blocks)
        public int count;
        /// <summary>How many quarter turns (clockwise, 0 - 3) a big thing lies turned in the pack (2026-10-26, user: "make it so
        /// you can rotate items in the inventory"): its shape and picture both turn. Kept in the save's kind byte (its top two bits).</summary>
        public byte turn;
        /// <summary>A tool's or weapon's life in all (uses; 0 = its kind's usual - Durability.Usual) and how much of it is worn
        /// away (2026-10-26: durability - Durability). Kept in the save (version 23).</summary>
        public ushort life, wear;
        /// <summary>A head's times as a tool's head (a Large Flint), or a tool's head's times before it (2026-10-26 16:42 - see
        /// Durability.HeadTimes). Kept in the save (version 24). Heads with different counts don't stack together.</summary>
        public byte uses;
        /// <summary>What's kept inside it (a backpack taken off: its page, slot by slot); null when nothing.</summary>
        public ItemStack[] inside;

        public bool IsEmpty => kind == ItemKind.Empty || count <= 0 || (kind == ItemKind.Block && block == null);
        /// <summary>How many fit in one slot (tools don't stack).</summary>
        // (tools don't stack, and nor do lit torches - each burns on its own)
        // (anything used - worn, or a used flint head - one to a slot too: 2026-10-28 00:49, Durability.Used)
        public int Max => Durability.Used(this) || kind == ItemKind.SewingKit || kind == ItemKind.LargeBone || kind == ItemKind.Torch || kind == ItemKind.Backpack || kind == ItemKind.RopeBelt || kind == ItemKind.FlintAxe || kind == ItemKind.StoneHammer || kind == ItemKind.RotIronChisel || kind == ItemKind.WoodenTongs || kind == ItemKind.ScrapPickaxe || kind == ItemKind.ScrapAxe || kind == ItemKind.ScrapShovel || kind == ItemKind.ScrapSword || kind == ItemKind.FlintKnife || kind == ItemKind.Shovel || ShieldModel.Is(kind) || kind == ItemKind.BurningPlank || kind == ItemKind.PutOutPlank || Skewer.Loaded(this) || (kind == ItemKind.ClayCrucible && (uses > 0 || Crucibles.Holding(this))) || BoxStore.Full(this) || kind == ItemKind.CrudeFiberHood || kind == ItemKind.CrudeFiberTunic || kind == ItemKind.CrudeFiberTrousers || (CrudePlate.Is(kind) && !CrudePlate.Pair(kind)) ? 1 : kind == ItemKind.CrudeFiberFootWrap || kind == ItemKind.CrudeFiberGlove || CrudePlate.Pair(kind) ? 2 : Inventory.MaxStack;   // (the crude fiber cloth one to a slot, the foot wraps a pair - 2026-11-12)   // (every stick stacks - small, medium and large, 2026-10-26, user: "make all sticks able to be stacked"; a stack of big ones takes the one shape, as torches do)
        /// <summary>The same, put out if it was a lit torch (as it is when it goes into the pack).</summary>
        // (in creative a lit torch stays lit wherever it's put - the pack, the catalogue, anywhere)
        // (a Burning Plank too, 2026-10-28 00:28, user: "lets make them 2 separate versions lit and put out if a lit one is put in
        // invintory it goes out like a torch": put out, its wood and what's left of it kept)
        public ItemStack Doused
        {
            get
            {
                if (IsEmpty || Inventory.Endless) return this;
                if (kind == ItemKind.Torch) { var o = this; o.kind = ItemKind.PutOutTorch; o.uses = (byte)(o.uses & ~(Torches.OnceOut | Torches.Tomorrow)); return o; }   // (its stick kept - 2026-10-30 03:28)
                if (kind == ItemKind.BurningPlank) { var d = this; d.kind = ItemKind.PutOutPlank; return d; }
                return this;
            }
        }
        public bool Same(ItemStack o) => !IsEmpty && !o.IsEmpty && kind == o.kind && (kind != ItemKind.Block || block == o.block) && uses == o.uses && wear == o.wear && (!(Sewing.Is(kind) || IngotMoldModel.Is(kind)) || life == o.life) && FoodState.SameState(this, o) && !Durability.Used(this) && !Durability.Used(o) && !Skewer.Loaded(this) && !Skewer.Loaded(o) && !Crucibles.Holding(this) && !Crucibles.Holding(o) && !BoxStore.Full(this) && !BoxStore.Full(o);   // (nor a crate carried full - 2026-11-08 22:45)   // (nor a crucible with metal in it - 2026-11-08 20:30)   // (a head used before doesn't stack with fresh ones; nor a worn rock or flint)   // (nor food in another state - stale, rotten, frozen, soft: FoodState, 2026-10-29 23:33)

        public static ItemStack Of(ItemKind k, int n, BlockType b = null) =>
            new ItemStack { kind = k, block = k == ItemKind.Block ? b : null, count = n };
        public static ItemStack OfBlock(BlockType b, int n) => Of(ItemKind.Block, n, b);
        /// <summary>The same thing, n of it (and whatever's inside it, if it's the one).</summary>
        public ItemStack With(int n) { var c = this; c.count = n; return c; }

        /// <summary>The item a torch on the world becomes when it's taken down.</summary>
        public static ItemKind TorchItem(byte torchKind) =>
            torchKind == TorchChange.Lit ? ItemKind.Torch : torchKind == TorchChange.Fresh ? ItemKind.UnlitTorch : torchKind == TorchChange.Burnt ? ItemKind.BurntTorch : ItemKind.PutOutTorch;   // (a burnt-down one: the Burnt Down Torch - 2026-11-04 20:35)

        public string Name
        {
            get
            {
                // a skewer (2026-10-30 00:47): the meat on it, and the stick - Skewer
                if (Skewer.Loaded(this)) return Skewer.NameOf(this);
                // a sharpened stick (2026-10-29 17:27): its stick's name, sharpened - SharpStick
                if (SharpStick.Is(this)) { var plain = this; plain.uses = (byte)(plain.uses & ~SharpStick.Bit); return "Sharpened " + plain.Name; }
                if (SilkCord.Is(this)) return SilkCord.Name(kind);   // (a cord twisted from spider silk - 2026-11-07 21:26)
                if (CrudePlate.Is(kind)) return CrudePlate.Name(kind, (uses & 1) != 0);   // (crude wooden plate armour - 2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate)
                if (SilkLashing.Is(this)) return SilkLashing.Plain(this).Name + " (Silk Lashed)";   // (a tool lashed with silk - 2026-11-13, user: "Lets make it so silk rope able to be use for tools")
                if (SpiderLeg.Is(this)) return SpiderLeg.Name(kind);   // (a spider's leg, working as a stick - 2026-11-07 21:37)
                switch (kind)
                {
                    case ItemKind.Block: { string bn = block == null ? "" : !string.IsNullOrEmpty(block.displayName) ? block.displayName : block.name; int bc = BoxStore.Count(this); return bc > 0 ? bn + " (full: " + bc + (bc == 1 ? " thing)" : " things)") : bn; }   // (a crate carried full - 2026-11-08 22:45)
                    case ItemKind.Torch: return "Simple Torch";
                    case ItemKind.PutOutTorch: return "Simple Torch (Put Out)";
                    case ItemKind.UnlitTorch: return "Simple Torch (Unlit)";
                    case ItemKind.Backpack:
                    {
                        int n = 0;
                        if (inside != null) foreach (var it in inside) if (!it.IsEmpty) n++;
                        return n == 0 ? "Backpack" : "Backpack (" + n + (n == 1 ? " thing" : " things") + " inside)";   // (no longer the test one - made since 2026-10-26 22:47)
                    }
                    case ItemKind.PaleSlime: return "Slime Cube (Spawn)";
                    case ItemKind.Rat: return "Rat (Spawn)";
                    case ItemKind.RawMeat: case ItemKind.CookedMeat: case ItemKind.SmokedMeat: case ItemKind.DriedMeat: case ItemKind.Hide: case ItemKind.Animal: case ItemKind.Wool: case ItemKind.Feather: case ItemKind.Egg:
                    case ItemKind.SmallBone: case ItemKind.MediumBone: case ItemKind.LargeBone: case ItemKind.BoneMeal: case ItemKind.BoneNeedle: case ItemKind.Fat: case ItemKind.SpoiledMeat: case ItemKind.BearHide: case ItemKind.BearClaw: case ItemKind.BearTooth: case ItemKind.SpiderSilk: case ItemKind.SpiderFang: case ItemKind.SpiderChitin: case ItemKind.SpiderHead: return BeastItems.Name(this);   // (bones, 2026-10-29)   // (the farm animals, 2026-10-28: what they give, and their spawns - which kind of each is its uses)
                    case ItemKind.PineSeed: case ItemKind.BirchSeed: return TreeSeeds.Name(kind);   // (tree seeds, 2026-10-30)
                    case ItemKind.WoodenNeedle: return WoodenNeedle.Name(this);   // (2026-11-15)
                    case ItemKind.Spool: case ItemKind.SewingKit: return Sewing.Name(this);   // (how much string it holds - 2026-11-15)
                    case ItemKind.Ring: return "Tarnished Ring";
                    case ItemKind.Stick: return (uses & Durability.BirchBark) != 0 ? "Medium Birch Stick" : "Medium Stick";   // (birch sticks - 2026-11-28)
                    case ItemKind.SmallStick: return (uses & Durability.BirchBark) != 0 ? "Small Birch Stick" : "Small Stick";
                    case ItemKind.LargeStick: return (uses & Durability.BirchBark) != 0 ? "Large Birch Stick" : "Large Stick";
                    case ItemKind.RopeFiber: return "Rope Fiber";
                    case ItemKind.ShortString: return "Short Crude String";   // ("Crude" in all six fiber strings' and ropes' names since 2026-11-08 03:09, user: "lets alos rename the rope and string made from rope grass to Crude rope" - as the silk ones are)   // (2026-10-26 20:47: one rope fiber twisted)
                    case ItemKind.String: return "Crude String";   // (2026-10-26 20:54: four short strings)
                    case ItemKind.LongString: return "Long Crude String";   // (2026-10-26 20:57: four strings)
                    case ItemKind.RopeBelt:   // (2026-10-26 23:47: a rope tied with a string; worn, extra hotbar slots)
                    {
                        int n = 0;
                        if (inside != null) foreach (var it in inside) if (!it.IsEmpty) n++;
                        return n == 0 ? "Rope Belt" : "Rope Belt (" + n + (n == 1 ? " thing" : " things") + " on it)";
                    }
                    case ItemKind.ShortRope: return "Short Crude Rope";   // (2026-10-26: made from 4 Rope Fiber)
                    case ItemKind.Rope: return "Crude Rope";   // (2026-10-26: made from 4 Short Rope)
                    case ItemKind.WovenFabric: return "Crude Fiber Fabric";   // ("Woven Fiber Fabric" till 2026-11-08 03:12, user: "lets call woven fiber fabric to crude fiber fabric")
                    case ItemKind.CutLog: return "Cut Log";              // (2026-10-26: a log split in four with the flint axe)
                    case ItemKind.CutBirchLog: return "Cut Birch Log";   // (the birch pine log's)
                    case ItemKind.BurningPlank: return "Burning Plank";
                    case ItemKind.PutOutPlank: return "Burning Plank (Put Out)";
                    case ItemKind.BurntPlank: return "Burnt Plank";
                    case ItemKind.BurntTorch: return "Burnt Down Torch";   // (what a torch leaves burnt down - 2026-11-03 20:32; a burnt down torch since 2026-11-04, user: "lets just make it a burnt down tourch")
                    case ItemKind.SpitRoaster: return "Spit Roaster";   // (2026-11-02 19:20: put on a campfire, it roasts meat - CampfireRigs)
                    case ItemKind.SmokerStick: return "Smoker Stick";   // (and this smokes it, so it keeps)
                    case ItemKind.Campfire: return "Campfire";   // (2026-10-28 16:28: three sticks and a rope fiber - a String since 2026-11-02 20:33; placed, lit, burns down)   // (2026-10-28 01:08: what a Burning Plank leaves, burnt out)   // (2026-10-28 00:28: one put away in the pack)   // (2026-10-27 23:56: a stick, a Crude Plank and a Rope Fiber - lights torches)
                    case ItemKind.CrudePlank: return "Crude Plank";             // (2026-10-26: a cut log hewn with the flint axe)
                    case ItemKind.CrudeBirchPlank: return "Crude Birch Plank";
                    case ItemKind.CrudeSquare: return "Crude Plank Square";            // (2026-10-26 21:12: a plank cut in half with the axe)
                    case ItemKind.CrudeBirchSquare: return "Crude Birch Plank Square";
                    case ItemKind.CrudeStick: return "Crude Large Stick";              // (2026-10-26 21:22: a plank cut in three with the knife)
                    case ItemKind.CrudeBirchStick: return "Crude Birch Large Stick";
                    case ItemKind.CrudeMediumStick: return "Crude Medium Stick";       // (2026-10-26 21:30: a crude large stick cut in half with the axe)
                    case ItemKind.CrudeBirchMediumStick: return "Crude Birch Medium Stick";
                    case ItemKind.CrudeShortStick: return "Crude Short Stick";         // (2026-10-26 21:35: a crude medium stick cut in half with the axe)
                    case ItemKind.CrudeBirchShortStick: return "Crude Birch Short Stick";   // (2026-10-26 15:09: 4 Rope Fiber, one in each cell)
                    case ItemKind.FlintAxe: return "Flint Axe";
                    case ItemKind.StoneHammer: return StoneHammer.Name;   // (2026-11-17 00:58)
                    case ItemKind.WoodenTongs: return WoodenTongs.Name;   // (2026-11-17 01:12)
                    case ItemKind.ScrapAxe: return "Iron Scrap Axe";   // (2026-11-12 18:06, user: "Lets make a scrap metel axe and shovel" - a Medium Iron Scrap Plate, a medium stick and a Short Rope)
                    case ItemKind.ScrapShovel: return "Iron Scrap Shovel";   // (the same - a Small Iron Scrap Plate, a medium stick and a Short Rope)
                    case ItemKind.ScrapSword: return "Iron Scrap Sword";   // (2026-11-27 18:47, user: "Lets make a scrap blade sword") - a Large Iron Scrap Blade, a medium stick and a Short Rope
                    case ItemKind.ScrapPickaxe: return "Iron Scrap Pickaxe";   // (2026-10-31; "Scrap Metal Pickaxe" till 2026-11-08 21:00, user: "Lets rename the pickaxe" - with the scrap renamed Iron Scrap)
                    case ItemKind.ClayLump: return "Large Clay Lump";   // (2026-10-27: dug out of clay with the shovel, four a block; the Large since 2026-11-17 17:02)
                    case ItemKind.MediumClayLump: return "Medium Clay Lump";   // (2026-11-17 17:02 - ClayLumpModel)
                    case ItemKind.SmallClayLump: return "Small Clay Lump";
                    case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.UnfiredClayStickSmall: case ItemKind.ClayStickSmall: return ClayStick.Name(kind);   // (2026-11-22 21:22, user: "let make a clay stick")
                    case ItemKind.UnfiredBrick: return BrickModel.UnfiredName;   // (2026-11-17 18:56)
                    case ItemKind.FiredBrick: return FurnaceItems.Name(kind);   // (what the Crude Furnace makes - 2026-11-07)
                    case ItemKind.WroughtIronIngot: return WroughtIronIngot.Name;   // (2026-11-16)
                    case ItemKind.RotIronThird: case ItemKind.RotIronNugget: case ItemKind.RotIronPlate: case ItemKind.RotIronStick: case ItemKind.RotIronPlateHalfLarge: case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronPlateMedium: case ItemKind.RotIronPlateSmall: case ItemKind.RotIronStickMedium: case ItemKind.RotIronStickSmall: case ItemKind.RotIronBall: case ItemKind.RotIronChisel: case ItemKind.RotIronPipe: case ItemKind.RotIronPipeMedium: case ItemKind.RotIronPipeShort: return RotIronPiece.Name(kind);   // (2026-11-17 00:39)
                    case ItemKind.Charcoal: case ItemKind.Ash: return FurnaceItems.Name(this);   // (what fire leaves - 2026-11-08 15:02; charcoal by its size since 16:06)
                    case ItemKind.UnfiredIngotMold: case ItemKind.IngotMold: return IngotMoldModel.Name(this);   // (a mold of what was pressed into it - 2026-11-16; the ingot mold since 2026-11-11 01:49)
                    case ItemKind.UnfiredCrucible: return "Unfired Clay Crucible";   // (2026-11-08 18:43: shaped from clay, to be fired)
                    case ItemKind.ClayCrucible:
                        if (Crucibles.Mixed(this)) return "Clay Crucible (sand and metal - they won't melt together)";   // (glass - 2026-11-20)
                        if (Crucibles.IsGlass(this) && (Crucibles.Molten(this) || Crucibles.Stuck(this))) return "Clay Crucible (" + (Crucibles.Molten(this) ? "molten" : "set") + " glass, " + Crucibles.Panes(Crucibles.Units(this)) + ")";
                        if (Crucibles.IsGlass(this)) return "Clay Crucible (sand, " + Crucibles.Panes(Crucibles.Units(this)) + " of glass)";
                        if (Crucibles.Molten(this)) return "Clay Crucible (molten metal, " + Crucibles.Ingots(Crucibles.Units(this)) + ")";   // (22:26; in ingots since 23:58)
                        if (Crucibles.Stuck(this)) return "Clay Crucible (set metal, " + Crucibles.Ingots(Crucibles.Units(this)) + ")";   // (cooled, stuck in it till it's heated again - 2026-11-18 00:20)
                        { int pc = CrucibleModel.Pieces(this) + Crucibles.Count(this); return pc <= 0 ? "Clay Crucible" : "Clay Crucible (" + pc + (pc == 1 ? " piece" : " pieces") + " of metal)"; }
                    case ItemKind.CrudeFiberHood: case ItemKind.CrudeFiberTunic: case ItemKind.CrudeFiberTrousers: case ItemKind.CrudeFiberFootWrap: case ItemKind.CrudeFiberGlove: return CrudeCloth.Name(kind);   // (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth)
                    case ItemKind.SmallCrudeShield: return "Small Crude Shield";   // (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs): one Crude Plank Square and a Short Rope
                    case ItemKind.LargeCrudeShield: return "Large Crude Shield";   // (three Crude Plank Squares and a Short Rope)
                    case ItemKind.CrudeShield: return "Crude Shield";   // (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose a crude wooden shield: two Crude Plank Squares and a Short Rope)
                    case ItemKind.Shovel: return "Wooden Shovel";   // (2026-10-27: a Medium Stick, a Short Rope and a Crude Plank Square - digs soft ground, scooping it up, and fights)
                    case ItemKind.FlintKnife: return "Flint Knife";   // (2026-10-26: a Small Stick, a Medium Flint and a Rope Fiber)   // (2026-10-26: a Medium Stick, a Large Flint and a Short Rope - chops wood, and a weapon)
                    case ItemKind.LongRope: return "Long Crude Rope";   // (2026-10-26: made from 4 Rope)   // (2026-10-26: from breaking full-grown rope grass)
                    default: return "";
                }
            }
        }
    }

    /// <summary>
    /// What the player carries: nine slots on the hotbar and twenty-seven more in the pack, stacks
    /// of up to 72. Breaking a block (or knocking down a torch) puts it here, placing one uses
    /// it up; in creative nothing runs out and nothing is picked up.
    ///
    /// The inventory key (E) opens it: a tablet of carved stone, the pack's three rows cut into
    /// it as one dark hollow, a groove, and the hotbar's slots cut in one by one below it.
    ///   Left click         - pick up a stack / put it down / swap / add it to a stack of the same
    ///   Right click        - pick up half / put down one
    ///   Shift + left click - send a stack between the hotbar and the pack
    ///   1 - 9 over a slot  - swap it with that hotbar slot
    ///   the arrows either side of the pack (or the mouse wheel, or A / D, or the arrow keys)
    ///                      - turn to its next or last page: the pack has pages of 27 slots, and
    ///                        more can be added (AddPage) - the hotbar stays the same on every page
    /// Above the pack is what you wear: the void the player model will stand in, with
    /// places to either side of it - armour (head, left and right shoulder, chest, waist, pants, left and right
    /// hand, left and right foot) and three charms - and a row of ten rings along the bottom,
    /// one for each finger. Each takes only what fits it - for now, the left hand
    /// takes a torch or a stack of blocks (carried there with F); the others wait for things to wear.
    /// Closing it (E or Esc) puts back anything still on the cursor.
    /// </summary>
    public partial class Inventory : MonoBehaviour   // (partial since 2026-10-31: the blights' plate is in InventoryBlights.cs)
    {
        // (Size: the slots shown at once - the hotbar and one page of the pack)
        /// <summary>
        /// How many of the hotbar's places you can use: three (2026-11-03 01:50, user: "lets also limit the hotbar to 3 instead of 9 with it
        /// being able to be expanded with the rope belt and other gear later"). The hotbar row is still HotbarSize (9) places in the slots
        /// (the pack's width goes by it), but the last six are shut: never free, not drawn, not chosen - anything found there is put away
        /// in the pack (StowShutHotbar). Gear adds places past these: the rope belt its BeltSlots.
        /// </summary>
        public const int HandSlots = 3;
        bool ShutHotbar(int i) => i >= HandSlots && i < HotbarSize;
        public const int HotbarSize = 9, PackRows = 3, PackSize = HotbarSize * PackRows, Size = HotbarSize + PackSize, MaxStack = 72;
        [Tooltip("How many pages the pack starts with (more can be added in play with AddPage).")]
        public int startingPages = 1;
        /// <summary>How many torches a new survival (or passive) world starts with: one lit, the rest not lit yet.</summary>
        public const int StartingTorches = 8;

        public static Inventory Instance { get; private set; }
        /// <summary>True while the tablet is open.</summary>
        public static bool IsOpen { get; private set; }
        static int closedFrame = -10;
        /// <summary>Open, or only just closed (so the click or key that closed it does nothing else).</summary>
        public static bool Busy => IsOpen || Time.frameCount <= closedFrame + 1 || PlayerRemains.Busy;   // (and while your body's box is open)
        /// <summary>Creative: nothing is used up and nothing is picked up.</summary>
        public static bool Endless => MainMenu.Creative;
        /// <summary>Whether it was last filled (Setup) for creative - the title's world is filled before you pick a mode, so a
        /// new world begun in another mode is started afresh (MainMenu.Enter).</summary>
        public bool SetUpCreative { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; IsOpen = false; closedFrame = -10; craftSide = 2; }

        // 0 - 8 the hotbar, then the pack's pages one after another (each 27 slots, top row first)
        ItemStack[] slots = new ItemStack[Size];
        /// <summary>How many pages the pack has.</summary>
        public int Pages => (slots.Length - HotbarSize) / PageSize;
        // A page's rows: three in survival (all of it shows), more in creative - nine, so each kind of
        // thing has room to grow - and the three showing scroll down it.
        public const int CreativePageRows = 9;
        int pageRows = PackRows;
        int PageSize => pageRows * HotbarSize;
        // the pack's view: the row (of all its pages' rows, one page after another) showing at the top.
        // Turning a page goes to the next page's first row; in creative the rows scroll within a page.
        int viewRow;
        /// <summary>The page showing; set, it shows that page from its top.</summary>
        int page { get => viewRow / pageRows; set => viewRow = value * pageRows; }
        int PageTopRow => page * pageRows;                       // (the page showing's first row)
        int PageLastViewRow => PageTopRow + pageRows - PackRows;  // (scrolled to its foot)
        // r kept to a row that can be at the top of the view: on a page, scrolled no further than its foot
        int ClampRow(int r)
        {
            int pg = Mathf.Clamp(r / pageRows, 0, Mathf.Max(0, Pages - 1));
            return Mathf.Clamp(r, pg * pageRows, pg * pageRows + pageRows - PackRows);
        }
        int ViewStart => HotbarSize + viewRow * HotbarSize;   // (the first slot showing)

        /// <summary>What can be worn or held, and where.</summary>
        // (LeftHand: what's held in the left hand, beside the hotbar; LeftGlove and RightGlove: armour worn on the hands)
        public enum Gear { Head, RightShoulder, Chest, Waist, LeftHand, Pants, LeftFoot, RightFoot, LeftGlove, RightGlove, LeftShoulder, Charm,
                           Ring1, Ring2, Ring3, Ring4, Ring5, Ring6, Ring7, Ring8, Ring9, Ring10, Charm2, Charm3, Backpack,
                           // the cloth worn under the armour (2026-10-26, user: "an additional set of hands, feet, pants, chest and head" -
                           // clothing under armour): added at the end, so every place before keeps its number in saves
                           Hood, Tunic, Trousers, LeftHandWrap, RightHandWrap, LeftFootWrap, RightFootWrap,
                           // three crowns (2026-10-26 23:43, user: "lets add crown slots next to the shoulders and backpack"): outside the
                           // right shoulder, outside the left shoulder, beside the backpack
                           Crown1, Crown2, Crown3,
                           Crown4 }   // (beside the waist, 2026-10-26 23:51, user: "add a crown slot to the waist"; put back 2026-10-27)
        public const int GearCount = 36, FirstRing = (int)Gear.Ring1, Rings = 10;
        static bool IsRing(int g) => g >= FirstRing && g < FirstRing + Rings;
        // (2026-10-26, user: "lets do a left and right shoulder slot"): the one SHOULDERS place became the RIGHT SHOULDER (number 1,
        // where it was, left of the figure - it faces you), and the neck's old number (10, removed earlier the same night: nothing
        // was ever worn there) became the LEFT SHOULDER, in the neck's spot right of the figure - so saves keep every place's number
        // the three charms, left to right under the figure
        static readonly int[] Charms = { (int)Gear.Charm, (int)Gear.Charm2, (int)Gear.Charm3 };
        static readonly string[] GearNames = { "HEAD", "RIGHT SHOULDER", "CHEST", "WAIST", "LEFT HAND", "PANTS", "LEFT FOOT", "RIGHT FOOT",
            "LEFT HAND", "RIGHT HAND", "LEFT SHOULDER", "CHARM",
            "left little finger", "left ring finger", "left middle finger", "left forefinger", "left thumb",
            "right thumb", "right forefinger", "right middle finger", "right ring finger", "right little finger", "CHARM", "CHARM", "BACKPACK",
            "HOOD", "TUNIC", "TROUSERS", "LEFT HAND WRAP", "RIGHT HAND WRAP", "LEFT FOOT WRAP", "RIGHT FOOT WRAP",
            "CROWN", "CROWN", "CROWN", "CROWN" };
        ItemStack[] gear = new ItemStack[GearCount];

        // Every place worn has a little vent cut above it and another below: they glow when something's worn there
        // (2026-10-27), and can be lit brighter, or another colour, by SetVentLight (what's worn, its state, the world -
        // still to come). 0 = dark, 1 = full.
        readonly float[] ventLight = new float[GearCount];
        readonly Color[] ventColor = new Color[GearCount];
        // (2026-10-27, user: "when an armor slot has something in it have its vents turn on"): a place with something worn in it
        // lights its vents (WornVentLight, torchlight); ventShown eases toward that (or ventLight, if more), so they warm up and die away
        const float WornVentLight = 0.8f, VentEase = 3f;   // (how bright; how fast it changes, per second)
        readonly float[] ventShown = new float[GearCount];
        /// <summary>Lights the vents above and below a place (amount 0 - 1; color null: torchlight).</summary>
        public void SetVentLight(Gear g, float amount, Color? color = null)
        {
            ventLight[(int)g] = Mathf.Clamp01(amount);
            ventColor[(int)g] = color ?? new Color(1f, 0.62f, 0.28f, 1f);
        }
        public float VentLight(Gear g) => ventLight[(int)g];

        /// <summary>The picture of the player shown on the page of what you wear (null: the void stays empty).</summary>
        [System.NonSerialized] public Texture PlayerView;
        /// <summary>Where that picture goes on screen, as last drawn (GUI pixels) - for sizing a render of the model.</summary>
        public Rect PlayerViewRect { get; private set; }
        /// <summary>What's worn in one place.</summary>
        public ItemStack Worn(Gear g) => gear[(int)g];
        /// <summary>Does this go in that place? (The left hand takes a torch or blocks, the backpack place a backpack, the ten ring places a ring; the rest of the armour comes later.)</summary>
        public static bool Fits(Gear g, ItemStack s)
        {
            if (s.IsEmpty) return false;
            switch (g)
            {
                case Gear.LeftHand: return true;   // (anything at all - 2026-11-18 23:10, user: "let me put any item in the left hand slot"; till then a torch, blocks, a cut of meat, a shield or the Wooden Tongs)
                case Gear.Backpack: return s.kind == ItemKind.Backpack;
                case Gear.Waist: return s.kind == ItemKind.RopeBelt;   // (2026-10-26 23:47)
                case Gear.Head: case Gear.Chest: case Gear.Pants: case Gear.LeftFoot: case Gear.RightFoot: case Gear.LeftShoulder: case Gear.RightShoulder: case Gear.LeftGlove: case Gear.RightGlove: return CrudePlate.FitsIn(g, s.kind);   // (the crude wooden plate armour - 2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate)
                case Gear.Hood: case Gear.Tunic: case Gear.Trousers: case Gear.LeftFootWrap: case Gear.RightFootWrap: case Gear.LeftHandWrap: case Gear.RightHandWrap: return CrudeCloth.FitsIn(g, s.kind);   // (the hand wraps the gloves - 2026-11-13)   // (the crude fiber cloth - 2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth)
                default: return IsRing((int)g) && s.kind == ItemKind.Ring;   // (a ring on any finger or thumb)
            }
        }
        /// <summary>How many of this a place holds: one thing worn, but the left hand holds a whole stack of blocks (2026-10-25).</summary>
        static int GearMax(Gear g, ItemStack s) => g == Gear.LeftHand && !s.IsEmpty ? s.Max : 1;   // (a whole stack of anything since 2026-11-18 23:10; blocks only till then)
        /// <summary>The block in the left hand, if it's blocks it holds.</summary>
        /// <summary>What's in the left hand (2026-11-08 22:45: a crate carried full set down from it keeps what's in it).</summary>
        public ItemStack LeftItem => gear[(int)Gear.LeftHand];
        public BlockType LeftBlock { get { var l = gear[(int)Gear.LeftHand]; return !l.IsEmpty && l.kind == ItemKind.Block ? l.block : null; } }
        // where an item is kept: a slot (0 ...) or a place worn (GearBase + which)
        // or a place on the making page (CraftBase + 0 - 8 the grid's 3 x 3, + 9 what's made)
        const int GearBase = 1 << 20, GearView = 100;   // (GearView: hovered over a worn place)
        const int CraftBase = 1 << 21, CraftView = 200, CraftMax = 9, CraftOut = CraftMax;
        // the making grid's places are kept as a 3 x 3 (0 - 8, left to right, top to bottom; 9 what's made): away from a crafting
        // table only its top-left 2 x 2 is in use (0, 1, 3, 4) - at one, all nine (2026-10-27, user: "lets make a crafting table"; chose a 3 x 3 grid)
        static int craftSide = 2;
        static int CraftSide => craftSide;
        static int CraftCells => craftSide * craftSide;
        /// <summary>The i-th place in use (0 .. CraftCells - 1): where it's kept.</summary>
        static int CraftCell(int i) => craftSide == 3 ? i : (i % 2) + (i / 2) * 3;
        /// <summary>A place of the 3 x 3 that's only there at a table (not the 2 x 2's).</summary>
        static bool TableOnly(int k) => k % 3 == 2 || k / 3 == 2;   // (CraftView: hovered over the making grid)
        ref ItemStack Ref(int id)
        {
            if (id >= FurnBase) return ref (furn ?? furnNone)[Mathf.Clamp(id - FurnBase, 0, FurnaceStore.Places - 1)];
            if (id >= BoxBase) return ref Bx[id - BoxBase];   // (or a placed crucible's - 2026-11-08 20:30)
            if (id >= BeltBase) return ref Belt[id - BeltBase];
            if (id >= CraftBase) return ref craft[id - CraftBase];
            if (id >= GearBase) return ref gear[id - GearBase];
            return ref slots[id];
        }
        int IdOf(int v) => v >= FurnView ? FurnBase + (v - FurnView) : v >= BoxView ? BoxBase + BoxAnchor(v - BoxView) : v >= CatView ? CatSlot(v - CatView) : v >= BeltView ? BeltBase + (v - BeltView) : v >= CraftView ? CraftBase + (v - CraftView) : v >= GearView ? GearBase + (v - GearView) : SlotOf(v);

        // The pages above the pack: 0 what you wear, 1 making things (a 2 x 2 grid of places and what
        // they make, beside it - for the crafting table to come; nothing can be made yet).
        // (TopPages: 2, or 3 at a campfire - its rig's page, OVER THE FIRE - since 2026-11-02 19:35; see RigPage)
        int topPage = 1;   // (the making page the first time it's opened - 2026-10-27, user: "make the default when first opening the inventory the crafting table"; it was what you wear. After that it stays on whichever page you left it.)
        int hoverTopArrow;   // -1 / +1: the pointer's on the left / right arrow beside the top pages
        /// <summary>What's on the making grid (0 - 3, left to right, top to bottom; 4 is what they'd make).</summary>
        readonly ItemStack[] craft = new ItemStack[CraftMax + 1];
        readonly int[] onCells = new int[CraftMax];   // (Made: which places have something on them)
        // ---- the rope belt (2026-10-26 23:47, user: "let's make a rope belt"; chose: worn, extra hotbar slots): worn at the waist it
        // gives BeltSlots more slots at the end of the hotbar - picked with the wheel past the ninth, shown on their own piece of
        // stone to the right of the strip. What's in them is kept on the belt itself (its `inside`), so it goes with the belt when
        // it's taken off, dropped or saved, and comes back when it's put on again.
        public const int BeltSlots = 3;
        const int BeltBase = 1 << 22, BeltView = 300;   // (BeltView: hovered over a belt slot)
        // ---- creative's catalogue on a tablet of its own, to the right (2026-10-30, user: "lets change the creative inventory lets put a large
        // page to the right that has pages and the items"): the catalogue's pages are no longer turned through on the pack's tablet - the pack
        // shows only your own page (and a backpack's) - but on a big tablet beside the other two, a whole page (9 x 9) at a time, with a word for
        // each kind of thing along its top to go straight to it, and its own arrows (and the wheel over it) to turn its pages.
        const int CatView = 1000;
        // (BoxBase + k: the k-th place of the open Crude Box's 9 x 3; BoxView + k: hovered over it - 2026-11-07, BoxStore)
        const int BoxBase = 1 << 23, BoxView = 2000;   // (CatView + k: hovered over the catalogue tablet's k-th place, on the page showing)
        // (FurnBase + k: the open Crude Furnace's place k - FurnaceStore.In, Fuel, Out; FurnView + k: hovered over it - 2026-11-07)
        const int FurnBase = 1 << 24, FurnView = 3000;
        int catPage;                // (the catalogue's page showing, of its own pages: 0 its first)
        int hoverCatArrow, hoverCatTab = -1;
        // (a sheet of the catalogue: 9 x 9 places - three of the pack's pages, now that a page is three rows in creative too)
        const int CatSheet = CreativePageRows * HotbarSize;
        int CatPages => catFrom >= 0 && catTo > catFrom ? (catTo - catFrom) / CatSheet : 0;
        int CatSlot(int k) => catFrom + Mathf.Clamp(catPage, 0, Mathf.Max(0, CatPages - 1)) * CatSheet + k;
        bool IsCatPage(int p) => CatPages > 0 && InCatalog(HotbarSize + p * PageSize);
        /// <summary>The pack's next page that way that isn't the catalogue's (-1: none).</summary>
        int NextPackPage(int from, int dir)
        {
            for (int p = from + dir; p >= 0 && p < Pages; p += dir) if (!IsCatPage(p)) return p;
            return -1;
        }
        // the kinds of thing on the catalogue, in order: each one's name and the first of its pages (of the catalogue's own)
        readonly List<(string name, int first)> catKinds = new List<(string name, int first)>();
        void ListCatKinds()
        {
            catKinds.Clear();
            int first = catFrom >= 0 ? (catFrom - HotbarSize) / PageSize : 0;
            for (int p = 0; p < CatPages; p++)
            {
                string c = PageCategory(first + p * (CatSheet / PageSize)) ?? "MORE";   // (a sheet's first pack page: one kind to a sheet)
                if (catKinds.Count == 0 || catKinds[catKinds.Count - 1].name != c) catKinds.Add((c, p));
            }
        }
        // ---- creative's WORLD tablet, to the left of the other two (2026-10-30, user: "lets make a world controls page on the left that lets us
        // see a full year calendar and jump days and control world temp"): the year's four months as day grids (click a day: the world goes
        // to it, the same time of day), the year turned with its arrows, and the world's warmth (ChunkHeat.WorldShift) stepped up and down.
        int calYear = -1;          // (the year the calendar shows; -1: the world's own)
        // creative's side tablet (2026-11-07 02:21, user: "lets put the creative world weather/temp and item pages on the same side and a little
        // lip on the bottom to put arrows to change betwen the to"): the catalogue (0) and the WORLD tablet (1) share the place to the
        // left of the pack (moved there 02:25), one showing at a time; the lip under it has an arrow either side of the showing one's name
        int sidePage, hoverSideArrow;
        // the inspection plate (2026-11-07 02:28, user: "ok on the right side for both lets put a plate there for item inspection to hold
        // name and info and a blown up view of it"): what's carried or pointed at, set each frame by the pack tablet
        ItemStack inspectShow;
        static readonly string[] SideNames = { "ITEMS", "WORLD" };
        int hoverWorldDay = -1, hoverWorldBtn;   // (a day of the year shown, 0 - 119; 1 / 2 the year's arrows, 3 / 4 warmth down / up, 5 back to 0)
        int CalYear(BlockWorld w) => calYear > 0 ? calYear : Calendar.Year(w.dayCount);
        static string Signed(float v) { int n = Mathf.RoundToInt(v); return n > 0 ? "+" + n : n.ToString(); }

        int CatKindOf(int p)
        {
            int k = 0;
            for (int i = 0; i < catKinds.Count; i++) if (catKinds[i].first <= p) k = i;
            return k;
        }
        bool WearingBelt => !gear[(int)Gear.Waist].IsEmpty && gear[(int)Gear.Waist].kind == ItemKind.RopeBelt;
        /// <summary>The worn belt's slots (BeltSlots of them), or null when no belt is worn.</summary>
        ItemStack[] Belt
        {
            get
            {
                if (!WearingBelt) return null;
                ref var b = ref gear[(int)Gear.Waist];
                if (b.inside == null || b.inside.Length < BeltSlots) { var a = new ItemStack[BeltSlots]; if (b.inside != null) System.Array.Copy(b.inside, a, b.inside.Length); b.inside = a; }
                return b.inside;
            }
        }
        /// <summary>How many slots the wheel goes round: the hotbar's three (HandSlots), and the belt's while it's worn.</summary>
        int QuickSlots => HandSlots + (WearingBelt ? BeltSlots : 0);
        /// <summary>The slot the right hand holds from: a hotbar slot, or (past the ninth) one of the belt's.</summary>
        ref ItemStack SelectedSlot
        {
            get
            {
                if (Selected >= HandSlots && Selected < HandSlots + BeltSlots && WearingBelt) return ref Belt[Selected - HandSlots];
                return ref slots[Mathf.Min(Selected, HandSlots - 1)];
            }
        }

        // ---- the backpack: worn, it gives the pack BackpackPages more pages (its last), with whatever it was
        // carrying set out on them; taken off, everything on those pages is packed into it and the pages go
        // (two pages since 2026-10-26 22:56, user: "let's make it give you 2 inventory pages instead of one when put on")
        const int BackpackPages = 2;
        int BackpackSlots => BackpackPages * PageSize;
        bool backpackPage;   // the pack's last BackpackPages pages are the backpack's
        bool WearingBackpack => !gear[(int)Gear.Backpack].IsEmpty && gear[(int)Gear.Backpack].kind == ItemKind.Backpack;
        bool BackpackPagesEmpty()
        {
            for (int i = slots.Length - BackpackSlots; i < slots.Length; i++) if (!slots[i].IsEmpty || cover[i] >= 0) return false;
            return true;
        }
        void SyncBackpack()
        {
            if (WearingBackpack && !backpackPage)
            {
                // put on: its pages, with what it was carrying laid out as it was
                for (int k = 0; k < BackpackPages; k++) AddPage();
                backpackPage = true;
                var inside = gear[(int)Gear.Backpack].inside;
                gear[(int)Gear.Backpack].inside = null;
                if (inside != null)
                {
                    int s0 = slots.Length - BackpackSlots;
                    for (int k = 0; k < BackpackSlots && k < inside.Length; k++)
                    {
                        var it = inside[k];
                        if (it.IsEmpty) continue;
                        if (ShapeOf(it) != null ? FitsAt(it, s0 + k) : Free(s0 + k)) PutAt(s0 + k, it);
                        else if (StowHere(it) > 0) Note("something in the backpack wouldn't fit");
                    }
                }
            }
            else if (!WearingBackpack && backpackPage && Pages > BackpackPages && BackpackPagesEmpty()) DropBackpackPages();   // (shouldn't be needed: see PackUp)
        }

        void DropBackpackPages()
        {
            System.Array.Resize(ref slots, slots.Length - BackpackSlots);
            var old = cover; cover = NewCover(slots.Length); System.Array.Copy(old, cover, cover.Length);
            backpackPage = false;
            viewRow = ClampRow(viewRow);
            packTurn.from = -1; hovered = -1;
            if (carriedFrom >= slots.Length && carriedFrom < GearBase) carriedFrom = -1;
        }

        /// <summary>The worn backpack, taken off: everything on its pages packed into it, and the pages gone.</summary>
        ItemStack PackUp()
        {
            var bp = gear[(int)Gear.Backpack];
            gear[(int)Gear.Backpack] = default;
            if (!backpackPage || bp.kind != ItemKind.Backpack) return bp;
            int s0 = slots.Length - BackpackSlots;
            var inside = new ItemStack[BackpackSlots];
            bool any = false;
            for (int k = 0; k < BackpackSlots; k++)
            {
                inside[k] = slots[s0 + k];   // (big things are kept in their anchor slots; the rest of their slots are empty)
                any |= !inside[k].IsEmpty;
            }
            bp.inside = any ? inside : null;
            DropBackpackPages();
            return bp;
        }

        // the test backpack's picture: brown leather, a loop to carry it by, its flap buckled, straps and a pocket
        static Texture2D BackpackIcon()
        {
            string[] rows =
            {
                "................", "......ssss......", ".....s....s.....", "...dddddddddd...",
                "..dhhhhhhhhhhd..", "..dlllllllllld..", "..dddddbbddddd..", "..dllllbblllld..",
                "..dlsllllllsld..", "..dlsllllllsld..", "..dlsddddddsld..", "..dlsdhhhhdsld..",
                "..dlsdlllldsld..", "..dlsddddddsld..", "..dlllllllllld..", "...dddddddddd...",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Test Backpack Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'd' ? new Color32(52, 33, 20, 255) : c == 'l' ? new Color32(104, 68, 40, 255) : c == 'h' ? new Color32(138, 92, 54, 255)
                                : c == 's' ? new Color32(36, 24, 14, 255) : c == 'b' ? new Color32(176, 164, 128, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the pale slime's spawn: a little cube of dark, muted green jelly, paler on top, with a glint, and a drip
        static Texture2D SlimeIcon()
        {
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Slime Cube Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    bool box = x >= 2 && x <= 13 && y >= 3 && y <= 14;
                    bool edge = box && (x == 2 || x == 13 || y == 3 || y == 14);
                    var col = new Color32(0, 0, 0, 0);
                    if (edge) col = new Color32(42, 60, 34, 255);
                    else if (box) col = y <= 5 ? new Color32(118, 150, 94, 235) : y >= 12 ? new Color32(70, 98, 56, 225) : new Color32(92, 126, 74, 215);
                    if ((x == 4 && y >= 6 && y <= 8) || (y == 6 && x == 5)) col = new Color32(160, 188, 136, 255);   // (the glint)
                    if (x == 10 && y == 15) col = new Color32(76, 104, 60, 220);                                    // (a drip)
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the rusted blade (the first weapon, 2026-10-23): a short sword laid corner to corner, point up to the right -
        // a pitted grey-brown blade lit along one edge, a dark iron crossguard, a leather-wrapped grip, a heavy pommel
        // the stick (2026-10-24): a plain wooden stick laid corner to corner, lit along one edge, a knot partway along
        static Texture2D StickIcon()
        {
            string[] rows =
            {
                "................", "..............l.", ".............ld.", "............ld..",
                "...........ld...", "..........ld....", ".........kd.....", "........ld......",
                ".......ld.......", "......ld........", ".....ld.........", "....ld..........",
                "...ld...........", "..ld............", "..d.............", "................",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Stick Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'l' ? new Color32(150, 112, 74, 255) : c == 'd' ? new Color32(96, 66, 40, 255) : c == 'k' ? new Color32(62, 42, 26, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the small stick (2026-10-25): a short twig, half the length, a little side shoot near its top
        static Texture2D SmallStickIcon() => StickPicture("Small Stick Icon", new[]
        {
            "................", "................", "................", "................",
            "..........l.....", ".........ld.l...", "........ldld....", ".......ldd......",
            "......ld........", ".....ld.........", "....ld..........", "....d...........",
            "................", "................", "................", "................",
        });

        // the large stick (2026-10-25): a heavy branch, two pixels thick, corner to corner, with two knots
        static Texture2D LargeStickIcon() => StickPicture("Large Stick Icon", new[]
        {
            "..............ll", ".............lld", "............lldd", "...........lkdd.",
            "..........lldd..", ".........lldd...", "........lldd....", ".......lldd.....",
            "......lkdd......", ".....lldd.......", "....lldd........", "...lldd.........",
            "..lldd..........", ".lldd...........", ".ldd............", "..d.............",
        });

        // rope fiber (2026-10-26, user: "let's add a new item Rope Fiber"): a bundle of pale straw fibers laid corner to corner,
        // bound with a dark twist in the middle, frayed at both ends - the rope grass's colours
        static Texture2D RopeFiberIcon()
        {
            string[] rows =
            {
                "................", ".............l.l", "...........l.lm.", "..........lmlmd.",
                ".........lmmdm..", "........lmmdd...", ".......bbmdd....", "......lbbbd.....",
                ".....lmbbb......", "....lmmdd.......", "...lmmdd........", "..lmmdd.........",
                ".lmmdd..........", ".lmd.d..........", "l.m.d...........", "................",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Rope Fiber Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'l' ? new Color32(168, 156, 116, 255) : c == 'm' ? new Color32(132, 120, 84, 255)
                        : c == 'd' ? new Color32(92, 82, 56, 255) : c == 'b' ? new Color32(60, 50, 34, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        static Texture2D StickPicture(string name, string[] rows)
        {
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'l' ? new Color32(150, 112, 74, 255) : c == 'd' ? new Color32(96, 66, 40, 255) : c == 'k' ? new Color32(62, 42, 26, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        static Texture2D BladeIcon()
        {
            string[] rows =
            {
                "................", ".............ld.", "............ld..", "...........ld...",
                "..........ld....", ".........ld.....", "........ld......", ".......ld.......",
                "...g..ld........", "....gld.........", ".....g..........", "....w.g.........",
                "...w...g........", ".pp.............", ".pp.............", "................",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Rusted Blade Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'l' ? new Color32(150, 138, 120, 255) : c == 'd' ? new Color32(96, 78, 62, 255) : c == 'g' ? new Color32(44, 40, 38, 255)
                                : c == 'w' ? new Color32(84, 58, 36, 255) : c == 'p' ? new Color32(58, 52, 46, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the tarnished ring: a dull iron-bronze band seen a little from above, darker inside, a worn
        // highlight on its upper left
        static Texture2D RingIcon()
        {
            string[] rows =
            {
                "................", "................", "................", ".....dddddd.....",
                "....dhmmmmmmd...", "...dhd.....dmd..", "..dmd.......dmd.", "..dmd.......dmd.",
                "..dmd.......dmd.", "..dmd.......dmd.", "...dmd.....dmd..", "....dmmmmmmmd...",
                ".....dddddd.....", "................", "................", "................",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Tarnished Ring Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'd' ? new Color32(46, 38, 26, 255) : c == 'm' ? new Color32(92, 77, 54, 255) : c == 'h' ? new Color32(132, 114, 82, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the Dark Player's spawn: a figure all in shadow, face on, two red eyes, a stick in its hand
        static Texture2D DarkPlayerIcon()
        {
            string[] rows =
            {
                "......hhhh......",
                "......hhhh......",
                "......rhhr......",
                "......hhhh......",
                ".......nn.......",
                "....bbbbbbbb....",
                "...abbbbbbbba...",
                "...abbbbbbbba..s",
                "...abbbbbbbba.s.",
                "...a.bbbbbb.as..",
                "...a.bbbbbb.....",
                ".....ll..ll.....",
                ".....ll..ll.....",
                ".....ll..ll.....",
                ".....ll..ll.....",
                "....fff..fff....",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Dark Player Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'h' || c == 'n' ? new Color32(30, 30, 38, 255) : c == 'b' ? new Color32(22, 22, 28, 255) : c == 'a' ? new Color32(36, 36, 44, 255)
                                : c == 'l' ? new Color32(26, 26, 32, 255) : c == 'f' ? new Color32(16, 16, 20, 255) : c == 'r' ? new Color32(220, 24, 16, 255)
                                : c == 's' ? new Color32(70, 52, 38, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // the rat's spawn: a grey-brown rat side on, facing right - a pink ear, a dull red eye, its tail curling away behind
        static Texture2D RatIcon()
        {
            string[] rows =
            {
                "................",
                "................",
                "................",
                "................",
                "..........ee....",
                "..........eeh...",
                ".....bbbbbhhhh..",
                "...bbBBBBBbhhhh.",
                "..bBBBBBBBbhrhhn",
                "..bBBBBBBBBhhhh.",
                "t.bbBBBBBBbbhh..",
                ".t.bbbbbbbbb....",
                "..t..f..f..f....",
                "...tttt.........",
                "................",
                "................",
            };
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = "Rat Icon", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                {
                    char c = rows[y][x];
                    Color32 col = c == 'b' ? new Color32(58, 52, 46, 255) : c == 'B' ? new Color32(86, 78, 68, 255) : c == 'h' ? new Color32(98, 89, 78, 255)
                                : c == 'r' ? new Color32(160, 32, 22, 255) : c == 'n' ? new Color32(176, 114, 106, 255) : c == 't' ? new Color32(142, 98, 92, 255)
                                : c == 'e' || c == 'f' ? new Color32(150, 104, 98, 255) : new Color32(0, 0, 0, 0);
                    px[(15 - y) * 16 + x] = col;   // (textures count up from the bottom)
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        /// <summary>Gives the pack one more page (empty).</summary>
        public void AddPage()
        {
            System.Array.Resize(ref slots, slots.Length + PageSize);
            var old = cover; cover = NewCover(slots.Length); System.Array.Copy(old, cover, old.Length);
        }

        // ---- big things: some take more than one slot in the pack - the pickaxe a T of five (its head
        // across three, its handle down two from the middle one), a torch (or a stack of them) two, one
        // above the other. Each is kept in its anchor slot (the top middle of the T, the top of the
        // torch); the others it covers point back to that. On the hotbar they take one slot, like
        // anything else.
        int[] cover = NewCover(Size);   // for each slot: the anchor of the big thing over it, or -1
        static int[] NewCover(int n) { var c = new int[n]; for (int i = 0; i < n; i++) c[i] = -1; return c; }
        /// <summary>The slots something takes in the pack, as (across, down) from its anchor; null: just the one.</summary>
        static readonly Vector2Int[] TallShape = { new Vector2Int(0, 0), new Vector2Int(0, 1) };
        // the large stick (2026-10-26, user: "make large sticks four slots long"): four across, lying on its side (the pack
        // is only three rows deep, so not four down); its anchor the left end
        static readonly Vector2Int[] LongShape = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(3, 0) };
        // the test backpack: a square of four (its anchor the top left)
        static readonly Vector2Int[] SquareShape = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1) };
        // the medium flint (2026-10-26, user: "the medium flint a 2x1"): two across; the large flint takes the square of four
        static readonly Vector2Int[] WideShape = { new Vector2Int(0, 0), new Vector2Int(1, 0) };
        // one across, four down (the crude large sticks - 2026-10-26)
        static readonly Vector2Int[] TallFourShape = { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(0, 3) };
        // the large flint (2026-10-26, user: "make the large flint a 1x3" - it was the square of four): one across, three down
        static readonly Vector2Int[] TallThreeShape = { new Vector2Int(0, 0), new Vector2Int(0, 1), new Vector2Int(0, 2) };
        // the large rock (2026-10-26, user: "the large rock a 2x3"): two across, three down; the medium rock the square of four
        static readonly Vector2Int[] BigRockShape = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(0, 2), new Vector2Int(1, 2) };
        // the rot iron plate (2026-11-23, user: "lets make the rot iron plate 3x3"): three across, three down - the pack's whole depth
        static readonly Vector2Int[] NineShape = { new Vector2Int(0, 0), new Vector2Int(1, 0), new Vector2Int(2, 0), new Vector2Int(0, 1), new Vector2Int(1, 1), new Vector2Int(2, 1), new Vector2Int(0, 2), new Vector2Int(1, 2), new Vector2Int(2, 2) };
        internal static Vector2Int[] ShapeOf(ItemStack s)   // (internal since 2026-10-29: a campfire's 3 x 3 is laid out the pack's way - Campfires.Foot)
        {
            var b = BaseShapeOf(s);
            if (b == null || (s.turn & 3) == 0) return b;
            if (!turnedShapes.TryGetValue(b, out var turns)) turnedShapes[b] = turns = new Vector2Int[4][];
            int t = s.turn & 3;
            return turns[t] ?? (turns[t] = Turned(b, t));
        }
        static readonly Dictionary<Vector2Int[], Vector2Int[][]> turnedShapes = new Dictionary<Vector2Int[], Vector2Int[][]>();
        // a shape turned t quarter turns clockwise (as seen: x across, y down - (x, y) to (-y, x)), its anchor moved to the
        // topmost cell (the leftmost of those) so every cell is on its row or below, as the shapes are laid out
        static Vector2Int[] Turned(Vector2Int[] shape, int t)
        {
            var c = new Vector2Int[shape.Length];
            for (int k = 0; k < shape.Length; k++)
            {
                var o = shape[k];
                for (int q = 0; q < t; q++) o = new Vector2Int(-o.y, o.x);
                c[k] = o;
            }
            var a = c[0];
            foreach (var o in c) if (o.y < a.y || (o.y == a.y && o.x < a.x)) a = o;
            // (the anchor first, as in the unturned shapes)
            var outp = new Vector2Int[c.Length];
            int n = 1; outp[0] = Vector2Int.zero;
            foreach (var o in c) if (o != a) outp[n++] = o - a;
            return outp;
        }
        static Vector2Int[] BaseShapeOf(ItemStack s)
        {
            if (s.IsEmpty) return null;
            if (CrudePlate.Is(s.kind))   // (the crude wooden plate armour: the helmet and leg plates 2 x 2, the chestplate 2 x 3, the rest a cell - 2026-11-14 01:12)
            {
                var pp = CrudePlate.PieceOf(s.kind);
                if (pp == CrudePlate.Piece.Chestplate) return BigRockShape;
                if (pp == CrudePlate.Piece.Helmet || pp == CrudePlate.Piece.LegPlates) return SquareShape;
            }
            switch (s.kind)
            {
                case ItemKind.Torch: case ItemKind.PutOutTorch: case ItemKind.UnlitTorch: return TallShape;
                case ItemKind.Stick: return TallShape;
                case ItemKind.LargeStick: return LongShape;
                case ItemKind.RopeFiber: return TallShape;
                case ItemKind.ShortRope: return TallShape;   // (2026-10-26: one across, two down, like the fiber)
                case ItemKind.Rope: return SquareShape;   // (2026-10-26: a coil, two by two)
                case ItemKind.WovenFabric: return SquareShape;
                case ItemKind.CutLog: case ItemKind.CutBirchLog: return BigRockShape;   // (2 across, 3 down since 2026-10-26 21:41, user: "let's make logs planks all 2x3"; was 1 x 2)
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return TallShape;   // (2026-10-26: half the large one's 1 x 4)
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return TallFourShape;   // (2026-10-26 21:26, user: "let's make those new sticks 1x4" - one across, four down; was 1 x 2)
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: return SquareShape;   // (2026-10-26 21:48, user: "let's make the Crude Plank Square take up 2x2")
                case ItemKind.BurningPlank: case ItemKind.PutOutPlank: return BigRockShape;
                case ItemKind.BurntPlank: return WideShape;
                case ItemKind.SpitRoaster: case ItemKind.SmokerStick: return TallThreeShape;   // (1 across, 3 down since 2026-11-23 19:10, user: "lets make the roster and smoker 1X3"; 2 x 2 - 2026-11-02, CampfireRigs - till then)
                case ItemKind.Campfire: return TallThreeShape;   // (1 across, 3 down - 2026-10-28 17:25, user: "Ok lets make it 1x3 and make the model fit"; 1 x 4 at 17:21, 1 x 2 at 17:18, 2 x 2 before)   // (a third of the plank - 01:10, user: "have it be a 3rd of the size": 2 across, 1 down)   // (as the plank it is: 2 across, 3 down)
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: return BigRockShape;   // (2 across, 3 down since 2026-10-26 21:41, user: "let's make logs planks all 2x3"; was 1 x 2)   // (2026-10-26: one across, two down, as the cut logs)   // (2026-10-26: one across, two down - a long split piece)   // (2026-10-26: a folded square of cloth, two by two)
                case ItemKind.FlintAxe: return BigRockShape;
                // charcoal by its size, as the rocks (2026-11-23 19:06, user: "let make charcol take up more slots in the invintory"): small a cell,
                // medium two by two, large two across and three down (a cell each till then)
                case ItemKind.Charcoal: { int cs = PitWork.CharcoalSize(s); return cs >= 2 ? BigRockShape : cs == 1 ? SquareShape : null; }
                case ItemKind.WoodenTongs: return TallThreeShape;   // (1 across, 3 down - 2026-11-17 01:12)
                // (the rot iron plate and stick over their scrap's slots - 2026-11-18 16:22: a plate 2 x 3, a medium 2 x 2; a stick 4 across, a medium 2)
                case ItemKind.RotIronPlate: return NineShape;   // (3 x 3 since 2026-11-23, user: "lets make the rot iron plate 3x3")
                case ItemKind.RotIronPlateHalfLarge: return BigRockShape;   // (halved each time since 18:32: large 2 x 3, half large 2 x 2, medium 2 x 1, half medium and small a slot)
                case ItemKind.RotIronPlateMedium: return SquareShape;   // (2026-11-23 19:25, user set in the Items page: half large 2 x 3, medium 2 x 2, half medium 2 x 1, the chisel and the ingot 2 x 1)
                case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronChisel: case ItemKind.WroughtIronIngot: return WideShape;
                // (2026-11-23 19:36, user set in the Items page: the bricks 2 x 1, the crucible 2 x 2 - full or not; the plate mold 2 x 2, the stick, half large plate and pipe molds 1 x 2 -
                //  fired or not; the unfired crucible and the other molds a slot)
                case ItemKind.FiredBrick: case ItemKind.UnfiredBrick: return WideShape;
                case ItemKind.ClayCrucible: return SquareShape;
                case ItemKind.IngotMold: case ItemKind.UnfiredIngotMold: { int mo = IngotMoldModel.ShapeOf(s); return mo == IngotMoldModel.Plate ? SquareShape : mo == IngotMoldModel.Stick || mo == IngotMoldModel.PlateHalfLarge || mo == IngotMoldModel.Pipe ? TallShape : null; }
                case ItemKind.RotIronStick: case ItemKind.RotIronPipe: case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: return LongShape;   // (the clay sticks too - 2026-11-22 21:22, user: "let make a clay stick")   // (the pipe 4 across, as the Large Rod - 2026-11-22 20:50, user: "Lets make a pipe")
                case ItemKind.RotIronStickMedium: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.RotIronPipeMedium: return WideShape;   // (the medium pipe too - 2026-11-25 21:18)   // (the medium clay sticks as the medium rod - 2026-11-25 12:53, user: "Unfired/fired Large Clay Stick lets add medium and small versions")
                case ItemKind.StoneHammer: return BigRockShape;   // (2 across, 3 down, as the axe - 2026-11-17 00:58)
                case ItemKind.ScrapPickaxe: return BigRockShape;   // (2 across, 3 down, as the axe - 2026-10-31)
                case ItemKind.ScrapAxe: case ItemKind.ScrapShovel: return BigRockShape;   // (2 x 3, as the axe and shovel - 2026-11-12)
                case ItemKind.ScrapSword: return LongShape;   // (4 across, as the Large Iron Scrap Blade it's made from - 2026-11-27)
                case ItemKind.CrudeShield: return SquareShape;   // (2 x 2 - 2026-11-11)
                case ItemKind.LargeCrudeShield: return BigRockShape;   // (2 x 3; the small one a single cell - (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs))
                case ItemKind.Shovel: return BigRockShape;   // (2026-10-27: two across, three down - the blade across the top, the handle down)
                case ItemKind.FlintKnife: return TallShape;   // (2026-10-26: one across, two down)   // (2026-10-26: two across, three down - the head across the top two, the handle down)
                case ItemKind.LongRope: return BigRockShape;   // (2026-10-26, user: "it takes up 2x3": two across, three down)   // (2026-10-26, user: "let's make it take up 1x2": one across, two down)
                case ItemKind.Backpack: return SquareShape;
                case ItemKind.RopeBelt: return WideShape;   // (2026-10-26 23:47: two across)
                case ItemKind.CrudeFiberHood: case ItemKind.CrudeFiberTrousers: return SquareShape;   // (2 x 2, as the fabric; the tunic 2 x 3, the wraps a cell - 2026-11-12)
                case ItemKind.CrudeFiberTunic: return BigRockShape;
                case ItemKind.Block:   // (the medium and large flint, 2026-10-26: two across, and a square of four)
                    if (s.block != null && s.block.lying == LyingShape.Flint && s.block.lyingSize >= 1) return s.block.lyingSize >= 2 ? TallThreeShape : WideShape;
                    if (s.block != null && s.block.lying == LyingShape.Rocks && s.block.lyingSize >= 1) return s.block.lyingSize >= 2 ? BigRockShape : SquareShape;   // (the rocks too)
                    if (s.block != null && s.block.lying == LyingShape.Scrap && s.block.lyingSize >= 1) return s.block.lyingSize >= 2 ? TallThreeShape : WideShape;
                    // (the scrap plates - medium two by two, large two by three - and blades - medium two across, large four - 2026-11-08 18:02)
                    if (s.block != null && s.block.lying == LyingShape.ScrapPlate && s.block.lyingSize >= 1) return s.block.lyingSize >= 2 ? BigRockShape : SquareShape;
                    if (s.block != null && s.block.lying == LyingShape.ScrapBlade && s.block.lyingSize >= 1) return s.block.lyingSize >= 2 ? LongShape : WideShape;   // (scrap metal, 2026-10-28: medium 2 across; large 1 across, 3 down since 20:18, user: "Lets make it take up 1x3" - the pickaxe head; it was 2 x 2)
                    // building blocks (2026-10-27 23:03, user: "lets make blocks take up 2x2 in invintory"): a whole block two by
                    // two, a half block (a slab, half a plank block, a slime corpse) two across; not the things drawn as pictures
                    // (grass, rope grass, ladders, the loose rocks, flint and sticks), nor liquids
                    if (s.block != null && !s.block.cross && s.block.lying == LyingShape.None && !s.block.liquid)
                        return s.block.fullBlock != null || s.block.height < 0.99f ? WideShape : SquareShape;
                    return null;
                default: return null;
            }
        }
        bool InPack(int i) => i >= HotbarSize && i < slots.Length;

        // the cells a big thing spans from its anchor: across x0..x1, down 0..y1 (false: just the one cell)
        static bool ShapeBounds(ItemStack s, out int x0, out int x1, out int y1)
        {
            x0 = x1 = y1 = 0;
            var shape = ShapeOf(s);
            if (shape == null) return false;
            foreach (var o in shape) { x0 = Mathf.Min(x0, o.x); x1 = Mathf.Max(x1, o.x); y1 = Mathf.Max(y1, o.y); }
            return true;
        }

        // where the middle of the carried thing's anchor cell is, it being drawn centred on the pointer
        // (just the pointer, for anything one cell big)
        Vector2 CarriedAnchorPoint(Vector2 mp, Layout l)
        {
            if (carried.IsEmpty || !ShapeBounds(carried, out int x0, out int x1, out int y1)) return mp;
            return mp - new Vector2((x0 + x1) * 0.5f, y1 * 0.5f) * l.cell;
        }
        // Creative's catalogue: the pages after your own, with one of everything there is, sorted by
        // kind. Like Minecraft's: taking from it gives you a copy (a full stack; one with a right
        // click; shift-click puts the stack straight in your hotbar or your page; a number key puts it
        // on that hotbar slot), and whatever you put down on it is gone. It's never kept with the world:
        // it's laid out afresh each time.
        int catFrom = -1, catTo = -1;
        bool InCatalog(int i) => i >= catFrom && i < catTo;
        bool Free(int i) => slots[i].IsEmpty && cover[i] < 0 && !ShutHotbar(i);   // (the shut hotbar places never - 2026-11-03)
        int AnchorOf(int i) => i >= 0 && i < cover.Length && cover[i] >= 0 ? cover[i] : i;
        bool IsBigHere(int i) => InPack(i) && !InCatalog(i) && (cover[i] >= 0 || ShapeOf(slots[i]) != null);   // (not on the catalogue: there a big thing takes one place)

        // the slots s would take with its anchor at i, on i's page (null if it would run off the page)
        int[] Footprint(ItemStack s, int i)
        {
            var shape = ShapeOf(s);
            if (shape == null || !InPack(i)) return new[] { i };
            int p = i - HotbarSize, start = HotbarSize + (p / PageSize) * PageSize, col = (p % PageSize) % HotbarSize, row = (p % PageSize) / HotbarSize;
            var cells = new int[shape.Length];
            for (int k = 0; k < shape.Length; k++)
            {
                int c = col + shape[k].x, r = row + shape[k].y;
                if (c < 0 || c >= HotbarSize || r < 0 || r >= pageRows) return null;
                cells[k] = start + r * HotbarSize + c;
            }
            return cells;
        }
        // the slots s would take with its anchor at i that are on i's page (those running off it left out)
        List<int> CellsOnPage(ItemStack s, int i)
        {
            var list = new List<int>();
            var shape = ShapeOf(s);
            if (shape == null || !InPack(i)) { list.Add(i); return list; }
            int p = i - HotbarSize, start = HotbarSize + (p / PageSize) * PageSize, col = (p % PageSize) % HotbarSize, row = (p % PageSize) / HotbarSize;
            foreach (var o in shape)
            {
                int c = col + o.x, rr = row + o.y;
                if (c >= 0 && c < HotbarSize && rr >= 0 && rr < pageRows) list.Add(start + rr * HotbarSize + c);
            }
            return list;
        }
        bool FitsAt(ItemStack s, int i)
        {
            var fp = Footprint(s, i);
            if (fp == null) return false;
            foreach (int c in fp) if (!Free(c)) return false;
            return true;
        }
        // puts s with its anchor at i (spreading over its shape, in the pack)
        void PutAt(int i, ItemStack s)
        {
            if (InPack(i)) s = s.Doused;   // (a lit torch goes out in the pack)
            slots[i] = s;
            if (!InPack(i) || ShapeOf(s) == null) return;
            foreach (int c in Footprint(s, i)) if (c != i) cover[c] = i;
        }
        // turns the big thing over slot i a quarter round where it lies, about its anchor - or, if it won't fit that way
        // there, about any of its other cells; else it stays as it was
        void TurnInPlace(int i)
        {
            if (!InPack(i)) return;
            int a = AnchorOf(i);
            var was = slots[a];
            if (ShapeOf(was) == null) return;
            var cells = Footprint(was, a);
            var s = TakeAt(a);
            var turned = s; turned.turn = (byte)((s.turn + 1) & 3);
            if (FitsAt(turned, a)) { PutAt(a, turned); return; }
            if (cells != null) foreach (int c in cells) if (c != a && FitsAt(turned, c)) { PutAt(c, turned); return; }
            PutAt(a, s);
            Note("no room to turn it here");
        }
        // takes up whatever is at slot i (all of a big thing, from any slot it covers)
        ItemStack TakeAt(int i)
        {
            int a = AnchorOf(i);
            var s = slots[a];
            slots[a] = default;
            for (int c = 0; c < cover.Length; c++) if (cover[c] == a) cover[c] = -1;
            return s;
        }
        // the making grid as it was kept (version 13)
        void RestoreGrid(WorldSave kept)
        {
            for (int k = 0; k < CraftMax; k++) craft[k] = default;
            bool twoByTwo = kept.craft.Count <= 4;   // (kept before the crafting tables: the 2 x 2's four places, in its own order)
            for (int k = 0; k < kept.craft.Count && k < CraftMax; k++)
            {
                var it = FromKept(kept.craft[k], Mathf.Min(kept.craft[k].count, MaxStack));
                int at = twoByTwo ? (k % 2) + (k / 2) * 3 : k;
                if (!twoByTwo && TableOnly(at)) { if (!it.IsEmpty) strays.Add(it); continue; }   // (a table's own places: never kept open - let go at your feet)
                craft[at] = it.IsEmpty ? default : it;
            }
        }

        // after loading: spread the big things over their slots again (any that no longer fit are put away elsewhere)
        void RebuildCover()
        {
            cover = NewCover(slots.Length);
            var big = new List<(int at, ItemStack s)>();
            for (int i = HotbarSize; i < slots.Length; i++)
                if (!InCatalog(i) && ShapeOf(slots[i]) != null) { big.Add((i, slots[i])); slots[i] = default; }   // (the catalogue's take one place each)
            foreach (var b in big)
            {
                if (FitsAt(b.s, b.at)) { PutAt(b.at, b.s); continue; }
                int rest = StowHere(b.s);
                if (rest > 0) strays.Add(b.s.With(rest));   // (fits nowhere: let go at your feet, not lost)
            }
        }
        // the slot shown at place v on the tablet (0 - 8 the hotbar, 9 - 35 the page showing)
        int SlotOf(int v) => v < HotbarSize ? v : ViewStart + (v - HotbarSize);
        int hoverArrow;   // -1 / +1: the pointer's on the left / right arrow
        int hoverScroll;  // -1 / +1: on creative's up / down arrow
        public int Selected { get; private set; }
        public ItemStack Held => SelectedSlot;
        public ItemStack this[int i] => slots[i];

        ItemStack carried;        // on the cursor while the tablet is open
        int carriedFrom = -1;
        int hovered = -1;
        float openedAt;
        string note = ""; float noteUntil = -1f;

        Texture pickaxeIcon, torchIcon, putOutIcon, unlitIcon, backpackIcon, slimeIcon, ratIcon, ringIcon, bladeIcon, stickIcon, smallStickIcon, largeStickIcon, ropeFiberIcon, darkIcon, stone;
        Texture torchTall, putOutTall, unlitTall;   // (the torches drawn tall, for the two slots they take in the pack)

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) { Instance = null; IsOpen = false; } }

        // ------------------------------------------------------------ setting up

        /// <summary>
        /// Fills the inventory: as it was kept (a saved world), or as a world starts - in
        /// creative, every tool and block; otherwise the test pickaxe and a few lit torches.
        /// </summary>
        public void Setup(BlockWorld world, System.Collections.Generic.IList<BlockType> blocks, bool givePickaxe, bool giveTorches,
                          Texture pickaxe, Texture torch, Texture putOut, Texture unlit)
        {
            // (the pickaxe: its pixel art pushed out into a slab and pictured three-quarters on, like the torches)
            // (the pickaxe: the render of its model; or if that couldn't be made, its pixel art pushed out into a slab)
            // (in the inventory it stands upright as a T, filling its slot)
            pickaxeIcon = (Texture)ToolIconArt.PickaxeUpright() ?? PickaxeModel.RenderIcon(64, true) ?? (pickaxe != null && pickaxe.name == "Test Pickaxe Icon" ? pickaxe : ItemIcons.Slab(pickaxe as Texture2D, "Test Pickaxe") ?? pickaxe); torchIcon = torch; putOutIcon = putOut; unlitIcon = unlit;
            stone = TabletStone();   // (its own stone since 2026-11-07 15:56, not the stone block's - see TabletStone)
            torchTall = TorchIconArt.LitTall() ?? TorchModel.RenderIcon(128, true, false, true);   // (baked since 2026-10-26)
            putOutTall = TorchIconArt.PutOutTall() ?? TorchModel.RenderIcon(128, false, false, true);   // (baked since 2026-10-26: TorchIconArt)
            unlitTall = TorchIconArt.UnlitTall() ?? TorchModel.RenderIcon(128, false, true, true);
            BurningPlankPictures.TakeAll();   // (the Burning Plank's pictures: photographs of its model, lit and put out - 2026-10-28 00:31)
            CampfireModel.Icon(false); CampfireModel.Icon(true);   // (the campfire's pictures: photographs of its model, 2026-10-28)
            backpackIcon = BackpackIcon(); slimeIcon = SlimeIcon(); ratIcon = RatIcon(); ringIcon = RingIcon(); bladeIcon = BladeIcon(); stickIcon = StickIcon(); smallStickIcon = SmallStickIcon(); largeStickIcon = LargeStickIcon(); ropeFiberIcon = RopeFiberIcon(); darkIcon = DarkPlayerIcon();
            backpackPage = false;
            SetUpCreative = Endless;
            pageRows = PackRows;   // (creative's pack as survival's - three rows a page, turned with the arrows - since 2026-10-30, user: "make the creative inventory operate like the survival one"; it had nine rows that scrolled. The catalogue keeps its 9 x 9 sheets, CatSheet.)
            slots = new ItemStack[HotbarSize + PageSize * Mathf.Max(1, startingPages)];
            cover = NewCover(slots.Length);
            gear = new ItemStack[GearCount];
            page = 0;
            carried = default; carriedFrom = -1;
            for (int k = 0; k < craft.Length; k++) craft[k] = default;

            catFrom = catTo = -1;
            // (creative: everything there is, for the catalogue)
            var all = new List<ItemStack>();
            if (Endless)
            {
                // (no Test Pickaxe nor Rusted Blade any more - 2026-10-31 02:42, user: "git rid of the test pick and rusted blade": the scrap metal
                // pickaxe breaks stone now, and the made tools and sticks fight. Their kinds stay, unused, so old saves still read)
                all.Add(ItemStack.Of(ItemKind.FlintAxe, 1));   // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.StoneHammer, 1));   // (2026-11-17 00:58)
                all.Add(ItemStack.Of(ItemKind.WoodenTongs, 1));   // (2026-11-17 01:12)
                all.Add(ItemStack.Of(ItemKind.ScrapPickaxe, 1));   // (2026-10-31, user: "lets add a scrap metel pick axe")
                all.Add(ItemStack.Of(ItemKind.FlintKnife, 1)); // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.Shovel, 1));     // (2026-10-27)
                all.Add(ItemStack.Of(ItemKind.ScrapAxe, 1));    // (2026-11-12 18:06, user: "Lets make a scrap metel axe and shovel")
                all.Add(ItemStack.Of(ItemKind.ScrapShovel, 1));
                all.Add(ItemStack.Of(ItemKind.ScrapSword, 1));   // (2026-11-27 18:47, user: "Lets make a scrap blade sword")
                all.Add(ItemStack.Of(ItemKind.SmallCrudeShield, 1));   // (2026-11-12: the three sizes)
                all.Add(ItemStack.Of(ItemKind.CrudeShield, 1));     // (2026-11-11: blocks, strapped on the left arm)
                all.Add(ItemStack.Of(ItemKind.LargeCrudeShield, 1));
                all.Add(ItemStack.Of(ItemKind.ClayLump, 1));   // (2026-10-27)
                all.Add(ItemStack.Of(ItemKind.MediumClayLump, 1)); all.Add(ItemStack.Of(ItemKind.SmallClayLump, 1));   // (2026-11-17 17:02)
                all.Add(ItemStack.Of(ItemKind.UnfiredBrick, 1)); all.Add(ItemStack.Of(ItemKind.UnfiredClayStick, 1)); all.Add(ItemStack.Of(ItemKind.ClayStick, 1));
                all.Add(ItemStack.Of(ItemKind.UnfiredClayStickMedium, 1)); all.Add(ItemStack.Of(ItemKind.ClayStickMedium, 1)); all.Add(ItemStack.Of(ItemKind.UnfiredClayStickSmall, 1)); all.Add(ItemStack.Of(ItemKind.ClayStickSmall, 1));   // (2026-11-25 12:53, user: "Unfired/fired Large Clay Stick lets add medium and small versions")   // (the clay sticks - 2026-11-22 21:22, user: "let make a clay stick")   // (2026-11-17 18:56)
                all.Add(ItemStack.Of(ItemKind.FiredBrick, 1));   // (fired in the Crude Furnace, and the bar it melts from scrap - 2026-11-07)
                // (the Crude Metal Bar gone - 2026-11-23 19:43, user: "get rid of Crude Metal Bar"; nothing makes it since metal melts only in a crucible)
                all.Add(ItemStack.Of(ItemKind.WroughtIronIngot, 1));   // (2026-11-16)
                all.Add(ItemStack.Of(ItemKind.RotIronThird, 1)); all.Add(ItemStack.Of(ItemKind.RotIronNugget, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPlate, 1)); all.Add(ItemStack.Of(ItemKind.RotIronStick, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPlateHalfLarge, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPlateMedium, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPlateHalfMedium, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPlateSmall, 1)); all.Add(ItemStack.Of(ItemKind.RotIronStickMedium, 1)); all.Add(ItemStack.Of(ItemKind.RotIronStickSmall, 1)); all.Add(ItemStack.Of(ItemKind.RotIronBall, 1)); all.Add(ItemStack.Of(ItemKind.RotIronChisel, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPipe, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPipeMedium, 1)); all.Add(ItemStack.Of(ItemKind.RotIronPipeShort, 1));   /* (2026-11-25 21:18) */   // (the pipe - 2026-11-22 20:50, user: "Lets make a pipe")   // (the broken-down plates and sticks - 2026-11-18 16:22)   // (2026-11-17 00:39)
                for (int cz = 0; cz < 3; cz++) all.Add(PitWork.Charcoal(cz, 1));
                all.Add(ItemStack.Of(ItemKind.UnfiredCrucible, 1));   // (the clay crucible, unfired and fired - 2026-11-08 18:43)
                all.Add(ItemStack.Of(ItemKind.ClayCrucible, 1));
                // (the clay molds, unfired and fired - 2026-11-11 01:49; every shape since 2026-11-17 17:40, user: "there not in the creative menu" -
                //  only the ingot's was here: the plate's, stick's and chisel's too, each its shape in its life)
                foreach (var mk in new[] { ItemKind.UnfiredIngotMold, ItemKind.IngotMold })
                    foreach (int shape in new[] { IngotMoldModel.Ingot, IngotMoldModel.Plate, IngotMoldModel.Stick, IngotMoldModel.StickMedium, IngotMoldModel.StickSmall, IngotMoldModel.Chisel, IngotMoldModel.PlateHalfLarge, IngotMoldModel.PlateMedium, IngotMoldModel.PlateHalfMedium, IngotMoldModel.PlateSmall, IngotMoldModel.Anvil, IngotMoldModel.Pipe, IngotMoldModel.PipeMedium, IngotMoldModel.PipeShort })   // (the medium and small stick molds - 2026-11-18 17:32; the anvil mold - 2026-11-19)
                    { var md = ItemStack.Of(mk, 1); md.life = (ushort)shape; all.Add(md); }   // (wood charred in a fire pit's 2 x 2 - small, medium, large since 16:06 - and what burnt fuel leaves - 2026-11-08 15:02)
                all.Add(ItemStack.Of(ItemKind.Ash, 1));
                all.Add(ItemStack.Of(ItemKind.SmallStick, 1)); // (2026-10-25: three sizes)
                all.Add(ItemStack.Of(ItemKind.Stick, 1));      // (2026-10-24: the Medium Stick)
                all.Add(ItemStack.Of(ItemKind.LargeStick, 1));
                foreach (var bk in new[] { ItemKind.SmallStick, ItemKind.Stick, ItemKind.LargeStick }) { var bs = ItemStack.Of(bk, 1); bs.uses = (byte)Durability.BirchBark; all.Add(bs); }   // (the birch sticks - 2026-11-28)
                all.Add(SpiderLeg.Of(ItemKind.SmallStick, 1)); all.Add(SpiderLeg.Of(ItemKind.Stick, 1)); all.Add(SpiderLeg.Of(ItemKind.LargeStick, 1));   // (spider legs, the three sizes - 2026-11-07 21:37)
                all.Add(ItemStack.Of(ItemKind.RopeFiber, 1));  // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.ShortString, 1)); // (2026-10-26 20:47)
                all.Add(ItemStack.Of(ItemKind.String, 1));      // (2026-10-26 20:54)
                all.Add(ItemStack.Of(ItemKind.LongString, 1));  // (2026-10-26 20:57)
                all.Add(ItemStack.Of(ItemKind.ShortRope, 1));  // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.Rope, 1));       // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.LongRope, 1));   // (2026-10-26)
                // and twisted from spider silk, each length (2026-11-07 21:26 - SilkCord)
                foreach (var ck in new[] { ItemKind.ShortString, ItemKind.String, ItemKind.LongString, ItemKind.ShortRope, ItemKind.Rope, ItemKind.LongRope }) all.Add(SilkCord.Of(ck, 1));
                all.Add(ItemStack.Of(ItemKind.WovenFabric, 1)); // (2026-10-26)
                all.Add(SilkCord.Of(ItemKind.WovenFabric, 1));   // (Crude Silk Fabric - 2026-11-08 03:13)
                all.Add(ItemStack.Of(ItemKind.CutLog, 1));      // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.CutBirchLog, 1));
                all.Add(ItemStack.Of(ItemKind.CrudePlank, 1));      // (2026-10-26)
                all.Add(ItemStack.Of(ItemKind.CrudeBirchPlank, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeSquare, 1));     // (2026-10-26 21:12)
                all.Add(ItemStack.Of(ItemKind.CrudeBirchSquare, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeStick, 1));      // (2026-10-26 21:22)
                all.Add(ItemStack.Of(ItemKind.CrudeBirchStick, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeMediumStick, 1));      // (2026-10-26 21:30)
                all.Add(ItemStack.Of(ItemKind.CrudeBirchMediumStick, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeShortStick, 1));       // (2026-10-26 21:35)
                all.Add(ItemStack.Of(ItemKind.CrudeBirchShortStick, 1));
                // every stick sharpened (2026-10-29 17:27 - SharpStick)
                foreach (var sk in new[] { ItemKind.SmallStick, ItemKind.Stick, ItemKind.LargeStick, ItemKind.CrudeShortStick, ItemKind.CrudeBirchShortStick,
                                           ItemKind.CrudeMediumStick, ItemKind.CrudeBirchMediumStick, ItemKind.CrudeStick, ItemKind.CrudeBirchStick })
                    all.Add(SharpStick.Sharpened(ItemStack.Of(sk, 1)));
                if (giveTorches)
                {
                    all.Add(ItemStack.Of(ItemKind.Torch, 1));
                    all.Add(ItemStack.Of(ItemKind.PutOutTorch, 1));
                    all.Add(ItemStack.Of(ItemKind.UnlitTorch, 1));
                    for (int th = 1; th <= 4; th++) { var ht = ItemStack.Of(ItemKind.UnlitTorch, 1); ht.uses = (byte)Durability.HandleUses(th); all.Add(ht); }   // (made with a crude stick, a crude birch one, a bone - 2026-10-30 03:28)
                    for (int th = 1; th <= 4; th++) { var po = ItemStack.Of(ItemKind.PutOutTorch, 1); po.uses = (byte)Durability.HandleUses(th); all.Add(po); }   // (and put out, each with its stick - 2026-11-03 16:59, user: "make put out torch for all the other torch types")
                    for (int th = 0; th <= 4; th++) { var bt = ItemStack.Of(ItemKind.BurntTorch, 1); bt.uses = (byte)Durability.HandleUses(th); all.Add(bt); }   // (4: a birch stick's - 2026-11-28)   // (what a torch leaves burnt down, each with its stick - 2026-11-04, user: "lets just make it a burnt down tourch")
                    all.Add(ItemStack.Of(ItemKind.BurningPlank, 1));
                    all.Add(ItemStack.Of(ItemKind.PutOutPlank, 1));
                    all.Add(ItemStack.Of(ItemKind.BurntPlank, 1));
                    all.Add(ItemStack.Of(ItemKind.Campfire, 1));   // (2026-10-27 23:56)
                    all.Add(ItemStack.Of(ItemKind.SpitRoaster, 1));   // (2026-11-02 - CampfireRigs)
                    all.Add(ItemStack.Of(ItemKind.SmokerStick, 1));
                }
                // (the test backpack off the list for now - 2026-11-25 23:36, user: "yes lets take them out for now"; its kind stays, so one kept still reads)
                all.Add(ItemStack.Of(ItemKind.RopeBelt, 1));   // (2026-10-26 23:47)
                all.Add(ItemStack.Of(ItemKind.CrudeFiberHood, 1));   // (the crude fiber cloth - 2026-11-12)
                all.Add(ItemStack.Of(ItemKind.CrudeFiberTunic, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeFiberTrousers, 1));
                all.Add(ItemStack.Of(ItemKind.CrudeFiberFootWrap, 2));
                all.Add(ItemStack.Of(ItemKind.CrudeFiberGlove, 2));   // (2026-11-13)
                for (int pw = 0; pw < 3; pw++) for (int pp = 0; pp < 6; pp++) { var pk = CrudePlate.Kind((CrudePlate.Piece)pp, (CrudePlate.Weight)pw); all.Add(ItemStack.Of(pk, CrudePlate.Pair(pk) ? 2 : 1)); }   // (the crude wooden plate armour, light then medium then heavy - 2026-11-14 01:12)
                all.Add(ItemStack.Of(ItemKind.Ring, 1));       // (a ring: worn on a finger or thumb)
                // (the Pale Slime and Rat spawns off the list for now - 2026-11-25 23:36, user: "yes lets take them out for now"; their kinds stay)
                // the farm animals (2026-10-28): their spawns - right-click to put one down - and what they give: meat of each,
                // raw and cooked at a lit campfire; a cow's hide, a sheep's wool, a chicken's feathers and eggs
                for (int sp = 0; sp < 7; sp++) { var farmItem = ItemStack.Of(ItemKind.Animal, 1); farmItem.uses = (byte)sp; all.Add(farmItem); }
                // the meat in its crude cuts - small, medium, large - raw and cooked (2026-10-29 18:08)
                // (and cooked on: well done, burnt - 2026-10-30 01:22)
                for (int stage = 0; stage < 4; stage++)
                    for (int sp = 0; sp < MeatModel.Kinds; sp++)   // (Beef, Lamb, Pork, Chicken, Spider Meat, Monster Meat - 2026-11-08 03:28)
                        for (int cut = 0; cut < 3; cut++)
                        {
                            var cutItem = BeastItems.CutOfKind(sp, cut);
                            for (int cookStep = 0; cookStep < stage; cookStep++) cutItem = BeastItems.Cooked(cutItem);
                            all.Add(cutItem);
                        }
                // (smoked and dried - 2026-11-02 22:20, user: "ok lets add smoked meat and dried meat")
                foreach (bool driedCut in new[] { false, true })
                    for (int sp = 0; sp < MeatModel.Kinds; sp++)
                        for (int cut = 0; cut < 3; cut++)
                        {
                            var smokedCut = BeastItems.Smoked(BeastItems.CutOfKind(sp, cut));
                            all.Add(driedCut ? BeastItems.Dried(smokedCut) : smokedCut);
                        }
                all.Add(ItemStack.Of(ItemKind.Hide, 1));
                all.Add(ItemStack.Of(ItemKind.Wool, 1));
                all.Add(ItemStack.Of(ItemKind.Feather, 1));
                all.Add(ItemStack.Of(ItemKind.BearHide, 1));    // (a bear's hide, claws and teeth - 2026-10-31)
                all.Add(ItemStack.Of(ItemKind.BearClaw, 1));
                all.Add(ItemStack.Of(ItemKind.BearTooth, 1));
                all.Add(ItemStack.Of(ItemKind.SpiderSilk, 1));   // (the spider's silk, fangs and chitin - 2026-11-07)
                all.Add(ItemStack.Of(ItemKind.SpiderFang, 1));
                all.Add(ItemStack.Of(ItemKind.SpiderChitin, 1));
                all.Add(SpiderChitinModel.Of(1, 1)); all.Add(SpiderChitinModel.Of(2, 1));
                all.Add(ItemStack.Of(ItemKind.SpiderHead, 1));   // (its head - 2026-11-07 22:03)   // (its half and its square - 2026-11-07 22:00)
                // bones, butchered from a body (2026-10-29 17:59), and what's made of them
                all.Add(ItemStack.Of(ItemKind.SmallBone, 1));
                all.Add(ItemStack.Of(ItemKind.MediumBone, 1));
                all.Add(ItemStack.Of(ItemKind.LargeBone, 1));
                all.Add(ItemStack.Of(ItemKind.BoneMeal, 1));
                all.Add(ItemStack.Of(ItemKind.BoneNeedle, 1));
                all.Add(WoodenNeedle.Of(false, 1)); all.Add(WoodenNeedle.Of(true, 1));   // (the Wooden Needles, pine and birch - 2026-11-15)
                // (the spools, empty and full, and a full Sewing Kit of each needle - 2026-11-15)
                foreach (bool bs in new[] { false, true }) { var sp = Sewing.NewSpool(bs); all.Add(sp); all.Add(Sewing.Wound(Sewing.Wound(Sewing.Wound(sp, ItemKind.LongString), ItemKind.String), ItemKind.String)); }
                foreach (var nd in new[] { ItemStack.Of(ItemKind.BoneNeedle, 1), WoodenNeedle.Of(false, 1), WoodenNeedle.Of(true, 1) }) all.Add(Sewing.KitFrom(Sewing.Wound(Sewing.Wound(Sewing.Wound(Sewing.NewSpool(false), ItemKind.LongString), ItemKind.String), ItemKind.String), nd));
                // (fat, and tallow - 21:35; small, medium and large of each since 2026-10-30 01:48)
                foreach (bool tallowPiece in new[] { false, true }) for (int fatSize = 0; fatSize < 3; fatSize++) all.Add(BeastItems.FatPiece(fatSize, tallowPiece));
                all.Add(ItemStack.Of(ItemKind.SpoiledMeat, 1));   // (2026-10-30 03:22, user: "lets add a spoiled meat item")
                all.Add(ItemStack.Of(ItemKind.PineSeed, 1));    // (tree seeds, 2026-10-30, user: "Lets add tree seeds" - the cones are blocks, listed with them)
                all.Add(ItemStack.Of(ItemKind.BirchSeed, 1));
                all.Add(ItemStack.Of(ItemKind.Egg, 1));
                // (the Cooked Egg out of the game for now - 2026-11-03 16:47, user: "get riid of the cooked egg for now")
                // (2026-11-10: the training dummies and the Dark Player are off the creative pages with the ready combat system - kept in the "Old Combat" folder)
                if (blocks != null)
                    foreach (var b in blocks)
                        if (b != null) all.Add(ItemStack.OfBlock(b, 1));
            }

            var kept = WorldSave.Pending;
            if (kept != null && kept.hasInventory && Endless)
            {
                // creative, kept: the hotbar and your own page as they were (a world kept before the
                // catalogue came: just its hotbar), then the catalogue laid out afresh after them
                // (a world kept while creative's own page was nine rows - till 2026-10-30 - has 81 there: its first three rows are your
                //  page, the rest are put away once the catalogue's laid out, and what won't fit is let go at your feet)
                bool ownOnly = kept.inventory.Count <= HotbarSize + CreativePageRows * HotbarSize;
                var spill = new List<ItemStack>();
                for (int i = 0; i < kept.inventory.Count; i++)
                {
                    if (i >= HotbarSize && !ownOnly) break;
                    var k = kept.inventory[i];
                    var it = FromKept(k, Mathf.Min(k.count, MaxStack));
                    if (i >= HotbarSize + PageSize) { if (!it.IsEmpty) spill.Add(it); continue; }
                    slots[i] = it.IsEmpty ? default : it;
                }
                for (int g = 0; g < GearCount && g < kept.gear.Count; g++)
                {
                    var k = kept.gear[g];
                    var it = FromKept(k, 1);
                    if (Fits((Gear)g, it)) it = FromKept(k, Mathf.Clamp(k.count, 1, GearMax((Gear)g, it)));   // (the left hand's stack of blocks)
                    gear[g] = Fits((Gear)g, it) ? it : default;
                }
                RestoreGrid(kept);
                RebuildCover();
                BuildCatalog(all);
                SyncBackpack();   // (wearing the backpack: its page, after the catalogue, with what's in it)
                foreach (var it in spill) { int rest = StowHere(it); if (rest > 0) strays.Add(it.With(rest)); }
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!slots[i].IsEmpty && slots[i].kind == ItemKind.BurningPlank && InPack(i)) { slots[i] = slots[i].Doused; continue; }   // (and a Burning Plank, 00:28)
                    if (Durability.Used(slots[i]) && slots[i].count > 1) { var fresh = slots[i].With(slots[i].count - 1); fresh.wear = 0; if (Durability.IsHead(fresh)) fresh.uses = 0; slots[i].count = 1; StowOrStray(fresh); }   // (a used one alone, 00:49: the rest of an old stack fresh beside it)
                    if (slots[i].IsEmpty || slots[i].kind != ItemKind.Torch) continue;
                    if (InPack(i)) { slots[i] = slots[i].Doused; continue; }
                    if (slots[i].count > 1) { int extra = slots[i].count - 1; slots[i].count = 1; StowOrStray(slots[i].With(extra).Doused); }   // (the rest put out and put away, as in survival - they were thrown away, 2026-11-04)
                }
                Selected = Mathf.Clamp(kept.selectedSlot, 0, HandSlots - 1);
                kept.hasInventory = false;
                return;
            }
            if (kept != null && kept.hasInventory)
            {
                // (kept before the pack had its third row: the new row is the top one, so the old rows move down)
                int shift = kept.inventory.Count == HotbarSize * 3 ? HotbarSize : 0;
                int keptPages = Mathf.CeilToInt((kept.inventory.Count + shift - HotbarSize) / (float)PageSize);
                while (Pages < keptPages) AddPage();   // (as many pages as it had)
                for (int i = 0; i < kept.inventory.Count; i++)
                {
                    int to = i < HotbarSize ? i : i + shift;
                    if (to >= slots.Length) break;
                    var k = kept.inventory[i];
                    var s = FromKept(k, Mathf.Min(k.count, MaxStack));
                    slots[to] = s.IsEmpty ? default : s;
                }
                for (int g = 0; g < GearCount && g < kept.gear.Count; g++)
                {
                    var k = kept.gear[g];
                    var s = FromKept(k, 1);
                    if (Fits((Gear)g, s)) s = FromKept(k, Mathf.Clamp(k.count, 1, GearMax((Gear)g, s)));
                    gear[g] = Fits((Gear)g, s) ? s : default;
                }
                RestoreGrid(kept);
                RebuildCover();
                // (kept wearing the backpack: its pages are the last ones, if they were kept; otherwise they're added below. A world kept
                // when the backpack gave one page has just the one: the second is added to it, empty)
                int bpKept = Pages - Mathf.Max(1, startingPages);
                backpackPage = WearingBackpack && bpKept > 0;
                if (backpackPage) for (int k = bpKept; k < BackpackPages; k++) AddPage();
                SyncBackpack();
                // lit torches: out if they're in the pack; one to a slot on the hotbar (the rest put out and put away)
                for (int i = 0; i < slots.Length; i++)
                {
                    if (!slots[i].IsEmpty && slots[i].kind == ItemKind.BurningPlank && InPack(i)) { slots[i] = slots[i].Doused; continue; }   // (and a Burning Plank, 00:28)
                    if (Durability.Used(slots[i]) && slots[i].count > 1) { var fresh = slots[i].With(slots[i].count - 1); fresh.wear = 0; if (Durability.IsHead(fresh)) fresh.uses = 0; slots[i].count = 1; StowOrStray(fresh); }   // (a used one alone, 00:49: the rest of an old stack fresh beside it)
                    if (slots[i].IsEmpty || slots[i].kind != ItemKind.Torch) continue;
                    if (InPack(i)) { slots[i] = slots[i].Doused; continue; }
                    if (slots[i].count > 1) { int extra = slots[i].count - 1; slots[i].count = 1; StowOrStray(slots[i].With(extra).Doused); }   // (its stick kept - 2026-10-30 03:28)
                }
                Selected = Mathf.Clamp(kept.selectedSlot, 0, HandSlots - 1);
                kept.hasInventory = false;
                return;
            }

            int at = 0;
            if (Endless)
            {
                // creative: the hotbar starts with the pickaxe, a lit torch, then the first blocks (a
                // stack of each); your own page empty; then the catalogue
                foreach (var it in all)
                    if (at < HandSlots && (it.kind == ItemKind.Torch || it.kind == ItemKind.Block)) slots[at++] = it.With(it.Max);
                BuildCatalog(all);
            }
            else
            {
                // (survival starts with nothing - 2026-10-27 23:17, user: "lets make it so survivel mode starts with nothing": it
                //  used to give the pickaxe and the torches here; everything is found or made now)
                // (the test backpack was given here, to wear for another page, until 2026-10-26 22:47 - it's made now: 2 Woven Fiber
                // Fabric, a String and a Large Stick)
            }
            Selected = 0;
        }

        // ---- creative's pages: your own first, then the catalogue - everything sorted by what kind of thing it is
        // (twelve kinds, six to a row of tabs, since 2026-11-25 23:32, user: "lets look at the in game item list and clean up and orgonize the items in it": what was one EARTH & STONE heap split into CLAY, METAL, EARTH
        //  and CRAFT; WOOD & PLANTS into WOOD, PLANTS and CLOTH; the fire's things with the light as FIRE; MONSTERS in with BEASTS; the liquids with
        //  the earth. Till then: TOOLS, LIGHT, GEAR, BEASTS, MONSTERS, FOOD, EARTH & STONE, WOOD & PLANTS, LIQUIDS, BLOCKS)
        static readonly string[] CreativeOrder = { "TOOLS", "GEAR", "FIRE", "FOOD", "BEASTS", "WOOD", "PLANTS", "CLOTH", "CLAY", "METAL", "EARTH", "CRAFT" };

        // the catalogue's pages, after your own: one for each kind there's something of, one of each
        // thing on it (a lit torch too: in creative a torch stays lit in the pack)
        void BuildCatalog(List<ItemStack> all)
        {
            var kinds = new List<string>();
            foreach (var c in CreativeOrder) foreach (var it in all) if (CategoryOf(it) == c) { kinds.Add(c); break; }
            catFrom = HotbarSize + PageSize;
            catTo = catFrom;
            // (a kind runs on onto another page when its first is full - 2026-10-27 23:03: with blocks two by two, the
            //  earth and wood pages no longer hold everything, and what didn't fit used to be left out)
            void NextPage() { catTo += CatSheet; while (Pages < (catTo - HotbarSize) / PageSize) AddPage(); }   // (a whole sheet: three pack pages)
            bool PlaceOn(ItemStack item, int from, int to)
            {
                // (each thing takes one place, as on the hotbar - big things too, so a page holds more: 2026-10-30, user: "lets make them
                //  also only take up tool bar space so there's more room"; taken, a copy is its full size again)
                for (int j = from; j < to; j++)
                    if (Free(j)) { slots[j] = item.With(1); return true; }
                return false;
            }
            // (each kind's things in order - small to large, unfired before fired, a family together - where CatalogRank says, else as listed: 2026-11-25 23:32, user: "lets look at the in game item list and clean up and orgonize the items in it")
            var order = new List<int>(); for (int i = 0; i < all.Count; i++) order.Add(i);
            order.Sort((a, b) => { int ra = CatalogRank(all[a]), rb = CatalogRank(all[b]); return ra != rb ? ra.CompareTo(rb) : a.CompareTo(b); });
            var sorted = new List<ItemStack>(all.Count); foreach (int i in order) sorted.Add(all[i]);
            all = sorted;
            for (int p = 0; p < kinds.Count; p++)
            {
                int start = catTo;
                NextPage();
                foreach (var it in all)
                {
                    if (CategoryOf(it) != kinds[p]) continue;
                    if (PlaceOn(it, start, catTo)) continue;
                    NextPage();
                    PlaceOn(it, catTo - CatSheet, catTo);
                }
            }
            ListCatKinds();
            catPage = Mathf.Clamp(catPage, 0, Mathf.Max(0, CatPages - 1));
        }

        // a click on the catalogue (a slot of it, at): a copy taken, or what you're carrying gone
        void CatalogClick(Keyboard kb, Mouse mouse, int at)
        {
            int a = AnchorOf(at);
            bool lp = mouse.leftButton.wasPressedThisFrame, rp = mouse.rightButton.wasPressedThisFrame;
            if (carried.IsEmpty && !slots[a].IsEmpty)
                for (int n = 0; n < HandSlots; n++)
                    if (kb[Key.Digit1 + n].wasPressedThisFrame) { slots[n] = slots[a].With(slots[a].Max); return; }   // (a stack of it onto that hotbar slot)
            if (!lp && !rp) return;
            if (!carried.IsEmpty) { carried = default; carriedFrom = -1; return; }   // (put back: gone)
            if (slots[a].IsEmpty) return;
            var copy = slots[a].With(rp ? 1 : slots[a].Max);
            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (shift) { if (StowHere(copy) > 0) Note("your pack is full"); return; }
            carried = copy; carriedFrom = -1;
        }
        /// <summary>What kind of thing it is, for sorting creative's pages - one of CreativeOrder (2026-11-25 23:32, user: "lets look at the in game item list and clean up and orgonize the items in it").</summary>
        static string CategoryOf(ItemStack s)
        {
            if (s.IsEmpty) return null;
            if (SpiderLeg.Is(s)) return "BEASTS";   // (the spider's legs, with its other parts)
            switch (s.kind)
            {
                case ItemKind.RotIronChisel: case ItemKind.SewingKit: return "TOOLS";
                case ItemKind.Torch: case ItemKind.PutOutTorch: case ItemKind.UnlitTorch: case ItemKind.BurntTorch: case ItemKind.BurningPlank: case ItemKind.PutOutPlank:
                case ItemKind.BurntPlank: case ItemKind.Campfire: case ItemKind.SpitRoaster: case ItemKind.SmokerStick: case ItemKind.Charcoal: case ItemKind.Ash: return "FIRE";
                case ItemKind.PineSeed: case ItemKind.BirchSeed: return "PLANTS";
                case ItemKind.RopeFiber: case ItemKind.ShortString: case ItemKind.String: case ItemKind.LongString: case ItemKind.ShortRope: case ItemKind.Rope: case ItemKind.LongRope:
                case ItemKind.WovenFabric: case ItemKind.BoneNeedle: case ItemKind.WoodenNeedle: case ItemKind.Spool: return "CLOTH";
                case ItemKind.ClayLump: case ItemKind.MediumClayLump: case ItemKind.SmallClayLump: case ItemKind.UnfiredBrick: case ItemKind.FiredBrick:
                case ItemKind.UnfiredCrucible: case ItemKind.ClayCrucible: case ItemKind.UnfiredIngotMold: case ItemKind.IngotMold: return "CLAY";
                case ItemKind.WroughtIronIngot: return "METAL";
            }
            if (ClayStick.Is(s.kind)) return "CLAY";
            if (RotIronPiece.Is(s.kind)) return "METAL";
            if (s.kind == ItemKind.Block && s.block != null)
            {
                var b = s.block; string id = b.id ?? "";
                string n = (id + " " + b.name + " " + (b.displayName ?? "")).ToLowerInvariant();
                if (id.StartsWith("slime_corpse")) return "BEASTS";
                if (b.liquid) return "EARTH";
                if (LyingModels.IsScrap(b.lying)) return "METAL";
                if (b.lying == LyingShape.Rocks || b.lying == LyingShape.Flint) return "EARTH";
                if (id == "clay" || id.StartsWith("clay_")) return "CLAY";
                if (id.StartsWith("crude_table") || id.EndsWith("_table") || id.Contains("_box") || id == "crude_box" || id == "crude_furnace" || id.EndsWith("anvil")) return "CRAFT";
                if (n.Contains("stalact") || n.Contains("stalag") || id == "web") return "EARTH";   // (cross-drawn, but no plants)
                if (b.lying == LyingShape.Stick || n.Contains("log") || n.Contains("plank") || n.Contains("wood") || n.Contains("ladder") || b.door) return "WOOD";   // (the crude doors too - 2026-11-27)
                if (b.lying == LyingShape.Cone || b.cross || n.Contains("leaves") || n.Contains("tree") || n.Contains("bulb") || n.Contains("seedling") || n.Contains("sapling")
                    || n.Contains("young") || n.Contains("vine") || n.Contains("rope grass")) return "PLANTS";
                return "EARTH";
            }
            switch (OldCategoryOf(s))
            {
                case "TOOLS": return "TOOLS";
                case "GEAR": return "GEAR";
                case "LIGHT": return "FIRE";
                case "BEASTS": case "MONSTERS": return "BEASTS";
                case "FOOD": return "FOOD";
                case "WOOD & PLANTS": return "WOOD";
                case null: return null;
                default: return "EARTH";
            }
        }
        /// <summary>Where it comes within its kind's pages (lower first; equal: as listed) - small to large, unfired before fired.</summary>
        static int CatalogRank(ItemStack s)
        {
            switch (s.kind)
            {
                case ItemKind.SmallClayLump: return 0; case ItemKind.MediumClayLump: return 1; case ItemKind.ClayLump: return 2;
                case ItemKind.UnfiredBrick: return 10; case ItemKind.FiredBrick: return 11;
                case ItemKind.UnfiredClayStickSmall: return 20; case ItemKind.UnfiredClayStickMedium: return 21; case ItemKind.UnfiredClayStick: return 22;
                case ItemKind.ClayStickSmall: return 23; case ItemKind.ClayStickMedium: return 24; case ItemKind.ClayStick: return 25;
                case ItemKind.UnfiredCrucible: return 30; case ItemKind.ClayCrucible: return 31;
                case ItemKind.UnfiredIngotMold: return 40; case ItemKind.IngotMold: return 41;
                case ItemKind.WroughtIronIngot: return 0; case ItemKind.RotIronThird: return 1; case ItemKind.RotIronNugget: return 2; case ItemKind.RotIronBall: return 3;
                case ItemKind.RotIronStickSmall: return 10; case ItemKind.RotIronStickMedium: return 11; case ItemKind.RotIronStick: return 12;
                case ItemKind.RotIronPipeShort: return 15; case ItemKind.RotIronPipeMedium: return 16; case ItemKind.RotIronPipe: return 17;
                case ItemKind.RotIronPlateSmall: return 20; case ItemKind.RotIronPlateHalfMedium: return 21; case ItemKind.RotIronPlateMedium: return 22;
                case ItemKind.RotIronPlateHalfLarge: return 23; case ItemKind.RotIronPlate: return 24;
                case ItemKind.Block:
                    if (s.block != null && LyingModels.IsScrap(s.block.lying))
                        return 50 + (s.block.lying == LyingShape.Scrap ? 0 : s.block.lying == LyingShape.ScrapPlate ? 3 : 6) + s.block.lyingSize;   // (the scrap: lumps, plates, blades - each small to large)
                    if (s.block != null && (s.block.id == "clay" || (s.block.id ?? "").StartsWith("clay_"))) return 60;   // (the clay blocks after the clay things)
                    return 1000;
            }
            return 1000;
        }
        /// <summary>The kinds as they were sorted till 2026-11-25 23:32 - what CategoryOf falls back on for things it doesn't name.</summary>
        static string OldCategoryOf(ItemStack s)
        {
            if (CrudePlate.Is(s.kind)) return "GEAR";   // (crude wooden plate armour - 2026-11-14 01:12)
            switch (s.kind)
            {
                case ItemKind.FlintAxe: return "TOOLS";
                case ItemKind.StoneHammer: return "TOOLS";   // (2026-11-17 00:58)
                case ItemKind.WoodenTongs: return "TOOLS";   // (2026-11-17 01:12)
                case ItemKind.ScrapPickaxe: return "TOOLS";
                case ItemKind.ScrapAxe: case ItemKind.ScrapShovel: case ItemKind.ScrapSword: return "TOOLS";
                case ItemKind.FlintKnife: return "TOOLS";
                case ItemKind.Shovel: return "TOOLS";
                case ItemKind.CrudeShield: case ItemKind.SmallCrudeShield: case ItemKind.LargeCrudeShield: return "TOOLS";
                case ItemKind.ClayLump: case ItemKind.MediumClayLump: case ItemKind.SmallClayLump: return "EARTH & STONE";
                case ItemKind.FiredBrick: case ItemKind.UnfiredBrick: case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.UnfiredClayStickSmall: case ItemKind.ClayStickSmall: return "EARTH & STONE";   // (2026-11-07; the Unfired Brick 2026-11-17)
                case ItemKind.WroughtIronIngot: return "EARTH & STONE";   // (2026-11-16)
                case ItemKind.RotIronThird: case ItemKind.RotIronNugget: case ItemKind.RotIronPlate: case ItemKind.RotIronStick: case ItemKind.RotIronPlateHalfLarge: case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronPlateMedium: case ItemKind.RotIronPlateSmall: case ItemKind.RotIronStickMedium: case ItemKind.RotIronStickSmall: case ItemKind.RotIronBall: case ItemKind.RotIronPipe: case ItemKind.RotIronPipeMedium: case ItemKind.RotIronPipeShort: return "EARTH & STONE";
                case ItemKind.RotIronChisel: return "TOOLS";   // (2026-11-17 01:10)   // (2026-11-17 00:39)
                case ItemKind.Charcoal: return "WOOD & PLANTS";   // (2026-11-08 15:02)
                case ItemKind.UnfiredCrucible: case ItemKind.ClayCrucible: return "EARTH & STONE";
                case ItemKind.UnfiredIngotMold: case ItemKind.IngotMold: return "EARTH & STONE";   // (2026-11-11 01:49)   // (2026-11-08 18:43)
                case ItemKind.Ash: return "EARTH & STONE";
                case ItemKind.Stick: return "WOOD & PLANTS";        // (not weapons any more, 2026-10-25: materials, as the small stick)
                case ItemKind.LargeStick: return "WOOD & PLANTS";
                case ItemKind.SmallStick: return "WOOD & PLANTS";   // (a material, not a weapon)
                case ItemKind.RopeFiber: return "WOOD & PLANTS";
                case ItemKind.ShortString: return "WOOD & PLANTS";
                case ItemKind.String: return "WOOD & PLANTS";
                case ItemKind.LongString: return "WOOD & PLANTS";
                case ItemKind.ShortRope: return "WOOD & PLANTS";
                case ItemKind.Rope: return "WOOD & PLANTS";
                case ItemKind.LongRope: return "WOOD & PLANTS";
                case ItemKind.WovenFabric: return "WOOD & PLANTS";
                case ItemKind.CutLog: case ItemKind.CutBirchLog: return "WOOD & PLANTS";
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: case ItemKind.BurntPlank: return "WOOD & PLANTS";
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: return "WOOD & PLANTS";
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return "WOOD & PLANTS";
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return "WOOD & PLANTS";
                case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick: return "WOOD & PLANTS";
                case ItemKind.WoodenNeedle: case ItemKind.Spool: return "WOOD & PLANTS";   // (2026-11-15)
                case ItemKind.SewingKit: return "TOOLS";   // (2026-11-15)
                case ItemKind.PineSeed: case ItemKind.BirchSeed: return "WOOD & PLANTS";   // (tree seeds, 2026-10-30)
                case ItemKind.Torch: case ItemKind.PutOutTorch: case ItemKind.UnlitTorch: return "LIGHT";
                case ItemKind.BurningPlank: case ItemKind.PutOutPlank: case ItemKind.Campfire: case ItemKind.BurntTorch: return "LIGHT";   // (the Burnt Down Torch with the torches - 2026-11-03)
                case ItemKind.SpitRoaster: case ItemKind.SmokerStick: return "LIGHT";   // (with the campfire - 2026-11-02)
                case ItemKind.Backpack: return "GEAR";
                case ItemKind.RopeBelt: return "GEAR";
                case ItemKind.CrudeFiberHood: case ItemKind.CrudeFiberTunic: case ItemKind.CrudeFiberTrousers: case ItemKind.CrudeFiberFootWrap: case ItemKind.CrudeFiberGlove: return "GEAR";
                case ItemKind.Ring: return "GEAR";
                case ItemKind.PaleSlime: return "MONSTERS";   // (beasts and monsters where creatures were - 2026-10-31)
                case ItemKind.Rat: return "MONSTERS";
                case ItemKind.Animal: case ItemKind.Hide: case ItemKind.Wool: case ItemKind.Feather: return "BEASTS";
                case ItemKind.BearHide: case ItemKind.BearClaw: case ItemKind.BearTooth: return "BEASTS";   // (the bear's, 2026-10-31)
                case ItemKind.SpiderSilk: case ItemKind.SpiderFang: case ItemKind.SpiderChitin: case ItemKind.SpiderHead: return "BEASTS";   // (the spider's, 2026-11-07)
                case ItemKind.SmallBone: case ItemKind.MediumBone: case ItemKind.LargeBone: case ItemKind.BoneMeal: case ItemKind.BoneNeedle: return "BEASTS";   // (bones, 2026-10-29)
                case ItemKind.RawMeat: case ItemKind.CookedMeat: case ItemKind.SmokedMeat: case ItemKind.DriedMeat: case ItemKind.Egg: case ItemKind.Fat: case ItemKind.SpoiledMeat: return "FOOD";
                case ItemKind.Block:
                {
                    var b = s.block;
                    if (b == null) return "BLOCKS";
                    if (b.liquid) return "LIQUIDS";
                    if (b.id != null && b.id.StartsWith("slime_corpse")) return "MONSTERS";   // (what's left of a slime cube)
                    string n = ((b.id ?? "") + " " + b.name + " " + (b.displayName ?? "")).ToLowerInvariant();
                    if (b.lying == LyingShape.Rocks || b.lying == LyingShape.Flint || LyingModels.IsScrap(b.lying)) return "EARTH & STONE";   // (small rocks, flint; scrap metal)
                    if (b.cross || n.Contains("log") || n.Contains("plank") || n.Contains("leaves") || n.Contains("wood") || n.Contains("tree") || n.Contains("bulb")) return "WOOD & PLANTS";
                    return "EARTH & STONE";
                }
                default: return null;
            }
        }
        /// <summary>The kind of thing a page of the pack holds, if it's all one kind (null otherwise, or empty).</summary>
        string PageCategory(int pg)
        {
            string cat = null;
            int start = HotbarSize + pg * PageSize;
            for (int i = start; i < start + PageSize && i < slots.Length; i++)
            {
                if (slots[i].IsEmpty) continue;
                string c = CategoryOf(slots[i]);
                if (cat == null) cat = c; else if (c != cat) return null;
            }
            return cat;
        }

        // The tablets' stone, redone (2026-11-07 15:56, user: "Lets redo the plate texture"): its own 96 x 96 picture made here, not the stone
        // block's texture stretched over it. Dark worn slate: broad soft mottling, a faint grain of layers running across, a coarse pixel
        // grit, a few hairline cracks (dark, a sliver of light under each), pits, and the odd pale fleck - quantised to six tones (and a crack shade), a pixel
        // art look like the blocks'. Tiles seamlessly (all its noise wraps); one texel is one stone pixel (Layout.px) on screen.
        // Its colours are baked over StoneTint, so drawn tinted they come out as TabletShades.
        static Texture2D tabletStone;
        static readonly Color[] TabletShades =
        {
            // (a fifth darker at 16:21, user: "To light")
            new Color(0.084f, 0.078f, 0.074f), new Color(0.132f, 0.125f, 0.117f), new Color(0.157f, 0.15f, 0.14f), new Color(0.178f, 0.17f, 0.159f),
            new Color(0.2f, 0.193f, 0.18f), new Color(0.224f, 0.217f, 0.203f), new Color(0.254f, 0.247f, 0.23f),
        };
        static float StoneHash(int x, int y, int seed)
        {
            uint n = unchecked((uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 4150755663u);
            n = unchecked((n ^ (n >> 13)) * 1274126177u);
            n ^= n >> 16;
            return (n & 0xFFFFFF) / 16777216f;
        }
        static float StoneNoise(int x, int y, int per, int seed, int size)
        {
            float c = size / (float)per, fx = x / c, fy = y / c;
            int ix = Mathf.FloorToInt(fx), iy = Mathf.FloorToInt(fy);
            float tx = fx - ix, ty = fy - iy;
            tx = tx * tx * (3f - 2f * tx); ty = ty * ty * (3f - 2f * ty);
            float a = StoneHash(ix % per, iy % per, seed), b = StoneHash((ix + 1) % per, iy % per, seed);
            float c0 = StoneHash(ix % per, (iy + 1) % per, seed), d = StoneHash((ix + 1) % per, (iy + 1) % per, seed);
            float top = a + (b - a) * tx, bot = c0 + (d - c0) * tx;
            return top + (bot - top) * ty;
        }
        static Texture2D TabletStone()
        {
            if (tabletStone != null) return tabletStone;
            const int N = 96;
            var lv = new int[N, N];   // (the shade of each pixel: [x, y], y counting down from the top)
            // The dark patches aren't one flat colour (16:19, user: "The "darker" spots are too one color"): the grit is stronger where the
            // stone is darker, and the shades are dealt out by rank - a set share of the stone for each - so no one shade swallows the dark
            var vals = new float[N * N]; var at = new int[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float m = 0.45f * StoneNoise(x, y, 4, 1, N) + 0.35f * StoneNoise(x, y, 8, 2, N) + 0.2f * StoneNoise(x, y, 16, 3, N);   // (mottling)
                    float layers = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (y / (float)N * 2f + 0.25f * StoneNoise(x, y, 2, 4, N)));   // (the grain across)
                    float grit = StoneHash(x >> 1, y >> 1, 5) * 0.6f + StoneHash(x, y, 6) * 0.4f;
                    vals[y * N + x] = 0.46f * m + 0.1f * layers + grit * (0.3f + 0.16f * (1f - m));   // (the mottling down a little, the grit up: less patchy - 16:25)
                    at[y * N + x] = y * N + x;
                }
            System.Array.Sort(vals, at);
            float[] shareUpTo = { 0.12f, 0.32f, 0.56f, 0.78f, 0.92f, 1f };   // (of the stone at or under each shade, 1 to 6)
            for (int i = 0; i < at.Length; i++)
            {
                float q = i / (float)at.Length; int sh = 1;
                while (sh < 6 && q >= shareUpTo[sh - 1]) sh++;
                lv[at[i] % N, at[i] / N] = sh;
            }
            void Cut(int x, int y)   // (a dark pixel, and a sliver of light under it)
            {
                x = ((x % N) + N) % N; y = ((y % N) + N) % N;
                lv[x, y] = 0;
                int yb = (y + 1) % N;
                if (lv[x, yb] != 0) lv[x, yb] = Mathf.Min(6, lv[x, yb] + 1);
            }
            for (int k = 0; k < 3; k++)   // hairline cracks, wandering across
            {
                int x = (int)(StoneHash(k, 0, 11) * N), y = (int)(StoneHash(k, 1, 11) * N), dy = StoneHash(k, 2, 11) < 0.5f ? 1 : -1;
                int len = 10 + (int)(StoneHash(k, 3, 11) * 22);
                for (int i = 0; i < len; i++)
                {
                    Cut(x, y);
                    x++;
                    float r = StoneHash(k, i + 10, 12);
                    if (r < 0.28f) y += dy; else if (r < 0.36f) y -= dy;
                }
            }
            for (int k = 0; k < 14; k++) Cut((int)(StoneHash(k, 0, 21) * N), (int)(StoneHash(k, 1, 21) * N));   // pits
            for (int k = 0; k < 12; k++)   // pale flecks
            {
                int x = (int)(StoneHash(k, 0, 31) * N), y = (int)(StoneHash(k, 1, 31) * N);
                if (lv[x, y] != 0) lv[x, y] = 6;
            }
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var c = TabletShades[lv[x, y]];
                    px[(N - 1 - y) * N + x] = new Color(Mathf.Clamp01(c.r / StoneTint.r), Mathf.Clamp01(c.g / StoneTint.g), Mathf.Clamp01(c.b / StoneTint.b), 1f);
                }
            tabletStone = new Texture2D(N, N, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave, name = "Tablet Stone" };
            tabletStone.SetPixels32(px);
            tabletStone.Apply(false, false);
            return tabletStone;
        }

        // the stone block's own texture (what the tablets were cut from before 15:56; kept, unused)

        // ------------------------------------------------------------ taking and using

        /// <summary>Puts something in (onto stacks of the same first, then into empty slots,
        /// the hotbar before the pack). Returns how many didn't fit. In creative too (2026-11-02 22:33, user: "let make it so the
        /// creative invintory can pick things up" - it used to keep nothing).</summary>
        public int Add(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            int left = StowHere(s);
            if (left > 0) Note("your pack is full");
            return left;
        }


        /// <summary>One of what's in the hand is used (placed). In creative it isn't.</summary>
        /// <summary>Wears the tool or weapon in hand by n uses (2026-10-26: durability - see Durability for what wears it). Worn out,
        /// it falls apart: what's left of it (the axe's Large Flint - the stick broken, the binding lost) takes its place in the hand,
        /// with a crack and a note. Creative too (2026-10-26 16:18, user: "make tools wear in creative"); not things that don't wear.</summary>
        /// <summary>The left hand's thing worn by n (a shield's block - 2026-11-11): broken through, it's gone.</summary>
        // the crude fiber cloth worn (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth): what a creature's blow is cut by - each piece worn takes its share (CrudeCloth.Guard) and
        // wears 1 for being in it - and the warmth it all keeps in (BodyHeat)
        public float ClothCut(float amount)
        {
            if (amount <= 0f) return amount;
            float cut = 0f;
            foreach (var g in CrudeCloth.Places)
            {
                var s = gear[(int)g];
                if (s.IsEmpty || !CrudeCloth.Is(s.kind)) continue;
                cut += CrudeCloth.Guard(s.kind);
                WearWorn(g, 1);
            }
            return amount * (1f - Mathf.Clamp01(cut));
        }
        public float ClothWarmth()
        {
            float w = 0f;
            foreach (var g in CrudeCloth.Places) { var s = gear[(int)g]; if (!s.IsEmpty && CrudeCloth.Is(s.kind)) w += CrudeCloth.Warmth(s.kind); }
            return w;
        }
        // the crude wooden plate armour worn (2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate): what a creature's blow is cut by, after the cloth - each piece worn takes its
        // share (CrudePlate.Guard) and wears 1 for being in it - and how much of your pace it all leaves you (each piece's CrudePlate.Slow)
        public float PlateCut(float amount)
        {
            if (amount <= 0f) return amount;
            float cut = 0f;
            foreach (var g in CrudePlate.Places)
            {
                var s = gear[(int)g];
                if (s.IsEmpty || !CrudePlate.Is(s.kind)) continue;
                cut += CrudePlate.Guard(s.kind);
                WearWorn(g, 1);
            }
            return amount * (1f - Mathf.Clamp01(cut));
        }
        public float PlateSpeed()
        {
            float slow = 0f;
            foreach (var g in CrudePlate.Places) { var s = gear[(int)g]; if (!s.IsEmpty && CrudePlate.Is(s.kind)) slow += CrudePlate.Slow(s.kind); }
            return Mathf.Clamp(1f - slow, 0.5f, 1f);
        }
        /// <summary>Wear what's worn in a place by n uses (worn through: what's left, or nothing).</summary>
        public void WearWorn(Gear place, int n)
        {
            if (n <= 0) return;
            ref var s = ref gear[(int)place];
            if (s.IsEmpty || !Durability.WearsStack(s)) return;
            if (s.life == 0) s.life = (ushort)Durability.UsualOf(s);
            s.wear = (ushort)Mathf.Min(s.life, s.wear + n);
            if (s.wear < s.life) return;
            string was = s.Name;
            s = Durability.Remains(s);
            Note(s.IsEmpty ? "your " + was.ToLowerInvariant() + " wore through" : "your " + was.ToLowerInvariant() + " fell apart - the " + s.Name.ToLowerInvariant() + " is left");
            Durability.Snap(transform.position + Vector3.up * 1.2f);
        }
        public void WearLeft(int n)
        {
            if (n <= 0) return;
            ref var s = ref gear[(int)Gear.LeftHand];
            if (s.IsEmpty || !Durability.WearsStack(s)) return;
            if (s.life == 0) s.life = (ushort)Durability.UsualOf(s);
            s.wear = (ushort)Mathf.Min(s.life, s.wear + n);
            if (s.wear < s.life) return;
            string was = s.Name;
            s = Durability.Remains(s);
            Note(s.IsEmpty ? "your " + was.ToLowerInvariant() + " broke" : "your " + was.ToLowerInvariant() + " fell apart - the " + s.Name.ToLowerInvariant() + " is left");
            Durability.Snap(transform.position + Vector3.up * 1.2f);
        }
        /// <summary>The Rot Iron Chisel in the left hand worn by n (Durability.WearChisel) - worn through, it's gone (2026-11-18 21:26).</summary>
        public void WearLeftChisel(int n)
        {
            ref var s = ref gear[(int)Gear.LeftHand];
            if (s.IsEmpty || s.kind != ItemKind.RotIronChisel) return;
            s = Durability.WearChisel(s, n, out bool broke);
            if (broke) { Note("your rot iron chisel broke"); Durability.Snap(transform.position + Vector3.up * 1.2f); }
        }
        public void WearHeld(int n)
        {
            if (n <= 0) return;
            ref var s = ref SelectedSlot;
            if (s.IsEmpty || !Durability.WearsStack(s)) return;   // (a sharpened stick's point too, 2026-10-29)
            if (s.life == 0) s.life = (ushort)Durability.UsualOf(s);
            // only the one being used wears: the rest of a stack (sharpened sticks stack) goes beside it as it was - worn
            // as one, a whole stack went blunt together (2026-10-30)
            var unused = s.count > 1 ? s.With(s.count - 1) : default;
            if (!unused.IsEmpty) s.count = 1;
            s.wear = (ushort)Mathf.Min(s.life, s.wear + n);
            if (!unused.IsEmpty) { int rest = StowHere(unused); if (rest > 0) DroppedItems.Throw(unused.With(rest), Eye); }
            if (s.wear < s.life) return;
            string was = s.Name;
            bool wasSharp = SharpStick.Is(s);
            s = Durability.Remains(s);
            if (wasSharp) { Note("the point of your " + was.ToLowerInvariant() + " has worn blunt - it's a plain " + s.Name.ToLowerInvariant() + " again"); Durability.Snap(transform.position + Vector3.up * 1.2f); return; }
            Note(s.IsEmpty ? "your " + was.ToLowerInvariant() + (was == "Burning Plank" ? " burnt out" : " broke")
                : s.count > 1 ? "your " + was.ToLowerInvariant() + " fell apart - its head smashed into " + s.count + " " + s.Name.ToLowerInvariant() + "s"
                : "your " + was.ToLowerInvariant() + " fell apart - the " + s.Name.ToLowerInvariant() + " is left");
            Durability.Snap(transform.position + Vector3.up * 1.2f);
        }

        /// <summary>The unlit torch in hand is lit (held to lava - 2026-10-27 23:18): one of the stack becomes a lit torch in the
        /// hand, the rest of the stack goes into the pack (or, with no room, drops at your feet). False if it isn't one.</summary>
        /// <summary>The put-out Burning Plank in hand is lit again (2026-10-28 00:28) - at a lit torch, a lit torch in the other hand, or
        /// lava: what's left of it kept.</summary>
        public bool RelightHeldPlank()
        {
            ref var h = ref SelectedSlot;
            if (h.IsEmpty || h.kind != ItemKind.PutOutPlank) return false;
            h.kind = ItemKind.BurningPlank;
            return true;
        }

        /// <summary>Is the left hand holding a lit torch?</summary>
        public bool LeftTorchLit => !gear[(int)Gear.LeftHand].IsEmpty && gear[(int)Gear.LeftHand].kind == ItemKind.Torch;

        /// <summary>The unlit or put-out torch in hand is lit (held to a lit campfire - 2026-10-28): one of the stack lit in the hand,
        /// the rest put away. False if it isn't one.</summary>
        public bool LightHeldAnyTorch()
        {
            ref var h = ref SelectedSlot;
            if (h.IsEmpty || (h.kind != ItemKind.UnlitTorch && h.kind != ItemKind.PutOutTorch)) return false;
            var rest = h.count > 1 ? h.With(h.count - 1) : default;
            { var one = h.With(1); if (one.kind == ItemKind.PutOutTorch) one.uses |= Torches.OnceOut; if (Torches.InGrace) one.uses |= Torches.Tomorrow; one.kind = ItemKind.Torch; h = one; }   // (lit, its stick kept - 2026-10-30 03:28; a put-out one marked relit: it burns down next midnight - Torches.OnceOut, 2026-11-04)
            if (!rest.IsEmpty)   // (in creative too now - 2026-11-23: the rest of the stack is kept, not lost)
            {
                int left = StowHere(rest);
                if (left > 0) DroppedItems.Spawn(rest.With(left), transform.position + Vector3.up * 0.8f, Vector3.zero, 1.5f);
            }
            return true;
        }

        public bool LightHeldTorch()
        {
            ref var h = ref SelectedSlot;
            if (h.IsEmpty || h.kind != ItemKind.UnlitTorch) return false;
            var rest = h.count > 1 ? h.With(h.count - 1) : default;
            { var one = h.With(1); if (Torches.InGrace) one.uses |= Torches.Tomorrow; one.kind = ItemKind.Torch; h = one; }   // (lit in the grace before midnight: tomorrow's - Torches.Tomorrow, 2026-11-04)   // (lit, its stick kept - 2026-10-30 03:28)
            if (!rest.IsEmpty)   // (in creative too now - 2026-11-23: the rest of the stack is kept, not lost)
            {
                int left = StowHere(rest);
                if (left > 0) DroppedItems.Spawn(rest.With(left), transform.position + Vector3.up * 0.8f, Vector3.zero, 1.5f);
            }
            return true;
        }

        /// <summary>The unlit torch in the left hand is lit (from a Burning Plank in the other - 2026-10-27 23:56): one of the stack
        /// becomes a lit torch there, the rest goes into the pack (or, with no room, drops at your feet). False if it isn't one.</summary>
        public bool LightLeftTorch()
        {
            ref var l = ref gear[(int)Gear.LeftHand];
            if (l.IsEmpty || (l.kind != ItemKind.UnlitTorch && l.kind != ItemKind.PutOutTorch)) return false;
            var rest = l.count > 1 ? l.With(l.count - 1) : default;
            { var one = l.With(1); if (one.kind == ItemKind.PutOutTorch) one.uses |= Torches.OnceOut; if (Torches.InGrace) one.uses |= Torches.Tomorrow; one.kind = ItemKind.Torch; l = one; }   // (lit, its stick kept - 2026-10-30 03:28; a put-out one marked relit - Torches.OnceOut, 2026-11-04)
            if (!rest.IsEmpty)   // (in creative too now - 2026-11-23: the rest of the stack is kept, not lost)
            {
                int left = StowHere(rest);
                if (left > 0) DroppedItems.Spawn(rest.With(left), transform.position + Vector3.up * 0.8f, Vector3.zero, 1.5f);
            }
            return true;
        }

        // ---- the Burning Plank's pictures (2026-10-27 23:56): since 2026-10-28 00:31 (user: "stop making photo shops just take a pic of
        // the model") photographs of its real model, taken in the game (BurningPlankPictures)
        // (lit and put out, 00:28: the lit one with its flame on its end, the put-out one without)
        static Texture2D BurningPlankIcon(bool birch, bool laid, bool lit) => laid ? BurningPlankPictures.TallIcon(birch, lit) : BurningPlankPictures.Icon(birch, lit);

        /// <summary>What's in hand swapped for s (a skewer's meat cooked on it, or slid off it - 2026-10-30 00:47, Skewer).</summary>
        public void SetHeld(ItemStack s) { ref var h = ref SelectedSlot; h = s; }

        public void UseHeld()
        {
            ref var h = ref SelectedSlot;
            // used up in creative as in survival (2026-11-23 01:48, user: "lets have the creative tool bar also work like survival mode and
            // uses up the items and not an infinat amount") - take more from the catalogue
            if (h.IsEmpty) return;
            h.count--;
            if (h.count <= 0) h = default;
        }

        /// <summary>One of what's in the left hand is used (a block put down from it). In creative too, since 2026-11-23.</summary>
        public void UseLeft()
        {
            ref var l = ref gear[(int)Gear.LeftHand];
            if (l.IsEmpty) return;
            if (--l.count <= 0) l = default;
        }


        public bool Has(ItemKind kind)
        {
            for (int i = 0; i < slots.Length; i++) if (!slots[i].IsEmpty && slots[i].kind == kind) return true;
            for (int i = 0; i < GearCount; i++) if (!gear[i].IsEmpty && gear[i].kind == kind) return true;
            return !carried.IsEmpty && carried.kind == kind;
        }

        // puts s away in the hotbar or the pack (big things where their whole shape fits) - and, if
        // they're full, on the making grid, which keeps things too (grid: false - not there: what's
        // being put away came off it). Returns how many didn't fit anywhere.
        int StowHere(ItemStack s, bool grid = true)
        {
            if (s.IsEmpty) return 0;
            // a lit torch or Burning Plank stays lit if it goes to the hotbar - one to each free slot there - and only goes out if it
            // ends up in the pack (2026-10-28 01:03, user: "ok picking up a lit torch stays lit as its going to the tool bar not
            // invintory")
            if (!Endless && (s.kind == ItemKind.Torch || s.kind == ItemKind.BurningPlank))
                for (int i = 0; i < HotbarSize && s.count > 0; i++)
                    if (!InCatalog(i) && Free(i)) { slots[i] = s.With(1); s.count--; }
            if (s.count <= 0) return 0;
            s = s.Doused;   // (put away in the pack, a lit torch goes out)
            if (ShapeOf(s) != null)
            {
                // onto stacks of the same first (torches), then a free hotbar slot, then the first place its shape fits
                int rest = s.count;
                for (int i = 0; i < slots.Length && rest > 0; i++)
                    if (!InCatalog(i) && slots[i].Same(s) && slots[i].count < s.Max) { int n = Mathf.Min(rest, s.Max - slots[i].count); slots[i].count += n; rest -= n; }
                if (rest <= 0) return 0;
                var put = s.With(rest);
                for (int i = 0; i < HotbarSize; i++) if (Free(i)) { slots[i] = put; return 0; }
                for (int i = HotbarSize; i < slots.Length; i++) if (!InCatalog(i) && FitsAt(put, i)) { PutAt(i, put); return 0; }
                // (turned a quarter, if it doesn't fit as it is - the crude large stick, four down, only goes in the three-high pack
                // lying across: 2026-10-26)
                var turnedPut = put; turnedPut.turn = (byte)((put.turn + 1) & 3);
                for (int i = HotbarSize; i < slots.Length; i++) if (!InCatalog(i) && FitsAt(turnedPut, i)) { PutAt(i, turnedPut); return 0; }
                return grid ? StowSpare(put) : rest;
            }
            int left = s.count;
            for (int i = 0; i < slots.Length && left > 0; i++)
                if (!InCatalog(i) && slots[i].Same(s) && slots[i].count < s.Max)
                {
                    int n = Mathf.Min(left, s.Max - slots[i].count);
                    slots[i].count += n; left -= n;
                }
            for (int i = 0; i < slots.Length && left > 0; i++)
                if (!InCatalog(i) && Free(i))
                {
                    int n = Mathf.Min(left, s.Max);
                    slots[i] = s.With(n); left -= n;
                }
            if (left > 0 && grid) left = StowSpare(s.With(left));
            return left;
        }

        // onto the making grid's places (the first CraftCells of grid): stacks of the same, then empty places
        // the making grid that's yours: at a crafting table or a campfire the grid on screen is the table's or the fire's, so
        // what overflows goes to your own 2 x 2 put by for then (packGrid) - not onto the table, or into the fire to burn (2026-10-30)
        int StowSpare(ItemStack s)
        {
            if (!AtTable) return StowOnGrid(craft, s);
            if (s.IsEmpty) return 0;
            int left = s.count;
            for (int i = 0; i < packGrid.Length && left > 0; i++)
                if (packGrid[i].Same(s) && packGrid[i].count < s.Max) { int n = Mathf.Min(left, s.Max - packGrid[i].count); packGrid[i].count += n; left -= n; }
            for (int i = 0; i < packGrid.Length && left > 0; i++)
                if (packGrid[i].IsEmpty) { int n = Mathf.Min(left, s.Max); packGrid[i] = s.With(n); left -= n; }
            return left;
        }

        static int StowOnGrid(ItemStack[] grid, ItemStack s)
        {
            if (s.IsEmpty) return 0;
            int left = s.count;
            for (int i = 0; i < CraftCells && left > 0; i++)
            { int k = CraftCell(i); if (grid[k].Same(s) && grid[k].count < s.Max) { int n = Mathf.Min(left, s.Max - grid[k].count); grid[k].count += n; left -= n; } }
            for (int i = 0; i < CraftCells && left > 0; i++)
            { int k = CraftCell(i); if (grid[k].IsEmpty) { int n = Mathf.Min(left, s.Max); grid[k] = s.With(n); left -= n; } }
            return left;
        }

        // the same, into a copy of the slots (being kept): never into a place a big thing covers;
        // a big thing only into a free hotbar slot (its shape isn't laid out in a copy)
        int StowCopy(ItemStack[] into, ItemStack s)
        {
            if (s.IsEmpty) return 0;
            s = s.Doused;
            bool big = ShapeOf(s) != null;
            int left = s.count;
            for (int i = 0; i < into.Length && left > 0; i++)
                if (into[i].Same(s) && into[i].count < s.Max && (i >= cover.Length || cover[i] < 0))
                {
                    int n = Mathf.Min(left, s.Max - into[i].count);
                    into[i].count += n; left -= n;
                }
            for (int i = 0; i < into.Length && left > 0; i++)
                if (into[i].IsEmpty && (i >= cover.Length || cover[i] < 0) && (!big || i < HotbarSize))
                {
                    int n = Mathf.Min(left, s.Max);
                    into[i] = s.With(n); left -= n;
                }
            return left;
        }

        /// <summary>Takes in something picked up (no word about a full pack - it stays where it lies).
        /// Returns how many didn't fit. In creative too (2026-11-02 - it used to be taken and lost).</summary>
        public int TakeIn(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            return StowHere(s);
        }

        /// <summary>Is there room for at least some of this (in the pack, the hotbar or on the making grid)?</summary>
        public bool HasRoomFor(ItemStack s)
        {
            if (s.IsEmpty) return true;   // (creative too, 2026-11-02: a full pack leaves it lying)
            s = s.Doused;
            bool big = ShapeOf(s) != null;
            for (int i = 0; i < slots.Length; i++)
            {
                if (InCatalog(i)) continue;
                if (slots[i].Same(s) && slots[i].count < s.Max) return true;
                if (big ? (i < HotbarSize ? Free(i) : FitsAt(s.With(1), i)) : Free(i)) return true;
            }
            if (AtTable)   // (at a table or a campfire: your own grid, put by - not theirs)
            {
                foreach (var p in packGrid) if (p.IsEmpty || (p.Same(s) && p.count < s.Max)) return true;
                return false;
            }
            for (int i = 0; i < CraftCells; i++)
            { int k = CraftCell(i); if (craft[k].IsEmpty || (craft[k].Same(s) && craft[k].count < s.Max)) return true; }
            return false;
        }

        /// <summary>
        /// Dying (survival): everything you carry taken off you, for your body (PlayerRemains) - the hotbar, the pack's
        /// pages, the making grid, what's on the cursor and in your left hand. What you wear stays on.
        /// </summary>
        public List<ItemStack> TakeEverything() => Everything(true);
        /// <summary>Creative's counted deaths: a copy of everything you carry (as TakeEverything), yours left as it is.</summary>
        public List<ItemStack> CopyEverything() => Everything(false);
        List<ItemStack> Everything(bool take)
        {
            var all = new List<ItemStack>();
            if (!carried.IsEmpty) all.Add(carried);
            if (take) { carried = default; carriedFrom = -1; }
            for (int i = 0; i < slots.Length; i++)
            {
                if (InCatalog(i)) continue;
                if (!slots[i].IsEmpty) all.Add(slots[i]);
                if (take) slots[i] = default;
            }
            if (take) cover = NewCover(slots.Length);
            if (AtTable)   // (at a table: the pack's own 2 x 2, put by - what's on the table stays on it)
                for (int i = 0; i < 4; i++) { if (!packGrid[i].IsEmpty) all.Add(packGrid[i]); if (take) packGrid[i] = default; }
            else
                for (int k = 0; k < CraftMax; k++)
                {
                    if (!craft[k].IsEmpty) all.Add(craft[k]);
                    if (take) craft[k] = default;
                }
            ref var left = ref gear[(int)Gear.LeftHand];
            if (!left.IsEmpty) all.Add(left);
            if (take) left = default;
            return all;
        }

        /// <summary>Puts something taken out of your body's box into your things, creative too (TakeIn takes nothing there).
        /// Returns how many didn't fit.</summary>
        public int PutIn(ItemStack s) => s.IsEmpty ? 0 : StowHere(s);

        // (for your body's box - PlayerRemains - drawn the inventory's way)
        /// <summary>A slot with a thing in it, as the inventory draws one.</summary>
        public void DrawLooseSlot(Rect r, ItemStack s, bool hover, float u) => DrawSlot(r, s, false, hover, u);
        /// <summary>A plate of the inventory's stone, its ends drawn out to points.</summary>
        public void DrawPlate(Rect r, float u) => FancyPlate(r, u, Mathf.Max(1f, Mathf.Round(2f * u)));
        /// <summary>The HUD's size unit for this screen (and the HUD size setting).</summary>
        public static float HudUnit => new Hud(Screen.width, Screen.height).u;

        /// <summary>The picture of a thing, as the inventory draws it.</summary>
        public Texture IconFor(ItemStack s) => Icon(s);

        // where things are let go from: the eyes
        Transform eye;
        Transform Eye
        {
            get
            {
                if (eye != null) return eye;
                var c = GetComponentInChildren<Camera>();
                eye = c != null ? c.transform : transform;
                return eye;
            }
        }

        // things that couldn't be put back anywhere (on loading a world): let go at your feet once it's ready
        readonly List<ItemStack> strays = new List<ItemStack>();
        // put away - and what fits nowhere let go at your feet (strays), not lost (2026-11-04)
        void StowOrStray(ItemStack s) { int rest = StowHere(s); if (rest > 0) strays.Add(s.With(rest)); }

        /// <summary>The drop key: one of what's in the hand thrown out in front of you (with Ctrl: all of it).
        /// In creative too, since 2026-11-23 (it used to throw a copy and keep it).</summary>
        void DropHeld(bool all)
        {
            ref var h = ref SelectedSlot;
            if (h.IsEmpty) return;
            int n = all ? h.count : 1;
            var thrown = h.With(n);
            h.count -= n; if (h.count <= 0) h = default;
            DroppedItems.Throw(thrown, Eye);
        }

        // what's on the cursor thrown out of the inventory (a click outside its tablets): all of it, or one
        void ThrowCarried(bool one)
        {
            if (carried.IsEmpty) return;
            int n = one ? 1 : carried.count;
            DroppedItems.Throw(carried.With(n), Eye);
            carried.count -= n;
            if (carried.count <= 0) { carried = default; carriedFrom = -1; }
        }

        // the pointer's off the tablets, the hotbar and its bars (a click there throws what's carried)
        bool OutsideTablets(Layout l, Vector2 mp)
        {
            var hud = new Hud(Screen.width, Screen.height);
            float m = Mathf.Round(14f * l.u);
            bool In(Rect r) => new Rect(r.x - m, r.y - m, r.width + m * 2f, r.height + m * 2f).Contains(mp);
            if (In(l.tablet) || In(l.topTablet) || (Endless && (In(l.catTablet) || In(l.SideLip))) || In(l.inspect) || In(hud.strip) || In(hud.handPiece) || In(hud.trackers)) return false;
            if (Endless && PlayerStats.Instance != null && In(DeathResetRect(hud))) return false;
            return true;
        }

        /// <summary>A word at the bottom of the screen for a moment ("your pack is full" and so on) - only while hints are on: the game
        /// tells you nothing of what's going on (2026-11-07 01:26, user: "lets get ride of all the in game hints no invintory or world
        /// hints as to what going on keep day and weather tho"). The day and the weather (Calendar's line, and the WORLD tablet's) and
        /// the keys' own switches (Say) still speak.</summary>
        public void Note(string text) { if (ShowHints) Say(text); }
        /// <summary>The game's hints (Note, and the words for empty places in the tablets): off.</summary>
        public static bool ShowHints = false;
        /// <summary>A word at the bottom of the screen for a moment, hints or not: the day and weather set at the WORLD tablet, and the
        /// keys' switches (flight, ghost, the view, ores shown).</summary>
        public void Say(string text) { note = text; noteUntil = Time.unscaledTime + 2.5f; }

        /// <summary>What to keep in a saved world (with anything on the cursor put back).</summary>
        public void Keep(WorldSave save)
        {
            var copy = (ItemStack[])slots.Clone();
            var worn = (ItemStack[])gear.Clone();
            var grid = new ItemStack[CraftMax];
            if (AtTable) { for (int i = 0; i < 4; i++) grid[(i % 2) + (i / 2) * 3] = packGrid[i]; SyncStation(); }   // (at a table: the pack's own 2 x 2 - the table keeps its own, TableStore)
            else System.Array.Copy(craft, grid, CraftMax);
            ItemStack stray = default;   // (what's carried and fits nowhere: kept lying at your feet)
            if (catFrom >= 0)
            {
                // creative: the hotbar and your own page only (the catalogue's laid out afresh); the
                // backpack's page, if it's on, packed into it; anything carried put back on your side
                var mine = new ItemStack[catFrom];
                System.Array.Copy(slots, mine, catFrom);
                if (!carried.IsEmpty)
                {
                    if (carriedFrom >= CraftBase && !AtTable && carriedFrom - CraftBase < CraftMax && grid[carriedFrom - CraftBase].IsEmpty) grid[carriedFrom - CraftBase] = carried;
                    else if (carriedFrom >= GearBase && carriedFrom < CraftBase && worn[carriedFrom - GearBase].IsEmpty && carried.count == 1) worn[carriedFrom - GearBase] = carried;
                    else if (carriedFrom >= 0 && carriedFrom < catFrom && mine[carriedFrom].IsEmpty && cover[carriedFrom] < 0 && (ShapeOf(carried) == null || !InPack(carriedFrom) || FitsAt(carried, carriedFrom))) mine[carriedFrom] = carried;
                    else
                    {
                        int left = StowCopy(mine, carried);
                        if (left > 0) left = StowOnGrid(grid, carried.With(left));
                        if (left > 0) stray = carried.With(left);
                    }
                }
                if (backpackPage && WearingBackpack)
                {
                    var inside = new ItemStack[BackpackSlots];
                    System.Array.Copy(slots, slots.Length - BackpackSlots, inside, 0, BackpackSlots);
                    worn[(int)Gear.Backpack].inside = inside;
                }
                copy = mine;
            }
            else
            {
                if (!carried.IsEmpty)
                {
                    if (carriedFrom >= CraftBase && !AtTable && carriedFrom - CraftBase < CraftMax && grid[carriedFrom - CraftBase].IsEmpty) grid[carriedFrom - CraftBase] = carried;
                    else if (carriedFrom >= GearBase && carriedFrom < CraftBase && worn[carriedFrom - GearBase].IsEmpty && carried.count == 1) worn[carriedFrom - GearBase] = carried;
                    else if (carriedFrom >= 0 && carriedFrom < copy.Length && copy[carriedFrom].IsEmpty && cover[carriedFrom] < 0 && (ShapeOf(carried) == null || !InPack(carriedFrom) || FitsAt(carried, carriedFrom))) copy[carriedFrom] = carried;
                    else
                    {
                        int left = StowCopy(copy, carried);
                        if (left > 0) left = StowOnGrid(grid, carried.With(left));
                        if (left > 0) stray = carried.With(left);
                    }
                }
            }
            // (at a crafting table: what's on its own places put away in the pack kept, as walking off would - what fits nowhere kept
            // lying at your feet; the table's grid is never kept open)
            for (int k = 0; k < CraftMax; k++)
            {
                if (!TableOnly(k) || grid[k].IsEmpty) continue;
                int left = StowCopy(copy, grid[k]);
                if (left > 0) save.drops.Add(new WorldSave.KeptDrop { at = transform.position + Vector3.up * 0.5f, item = Kept(grid[k].With(left).Doused) });
                grid[k] = default;
            }
            // the making grid keeps what's on it, as the pack does
            save.craft.Clear();
            foreach (var g in grid) save.craft.Add(Kept(g));
            if (!stray.IsEmpty) save.drops.Add(new WorldSave.KeptDrop { at = transform.position + Vector3.up * 0.5f, item = Kept(stray.Doused) });
            save.hasInventory = true;
            save.selectedSlot = Selected;
            save.inventory.Clear();
            foreach (var s in copy) save.inventory.Add(Kept(s));
            save.gear.Clear();
            foreach (var w in worn) save.gear.Add(Kept(w));
        }

        /// <summary>A thing as a kept world holds it (and back again).</summary>
        public static WorldSave.KeptItem KeptItemOf(ItemStack s) => Kept(s);
        public static ItemStack FromKeptItem(WorldSave.KeptItem k) => FromKept(k, Mathf.Clamp(k.count, 0, MaxStack));

        static WorldSave.KeptItem Kept(ItemStack s)
        {
            var k = new WorldSave.KeptItem
            {
                kind = s.IsEmpty ? (ushort)0 : (ushort)s.kind,
                turn = s.IsEmpty ? (byte)0 : s.turn,   // (its own byte since save version 32 - kinds can go past 63 now)
                block = s.IsEmpty ? null : s.block,
                count = s.IsEmpty ? 0 : s.count,
                life = s.IsEmpty ? (ushort)0 : s.life,   // (a tool's durability, version 23)
                wear = s.IsEmpty ? (ushort)0 : s.wear,
                uses = s.IsEmpty ? (byte)0 : s.uses,   // (a head's times, version 24)
            };
            if (!s.IsEmpty && s.inside != null)   // (what's packed in it: a backpack)
            {
                k.inside = new List<WorldSave.KeptItem>(s.inside.Length);
                foreach (var it in s.inside) k.inside.Add(Kept(it));
            }
            return k;
        }

        // a kept thing back as a stack (with whatever was packed in it)
        static ItemStack FromKept(WorldSave.KeptItem k, int count)
        {
            // (a Test Pickaxe or Rusted Blade kept from before they went - 2026-10-31: gone, an empty slot)
            // (and the Dark Player, the training dummies and the Crude Metal Bar, their kinds gone - 2026-11-25 23:39, user: "lets look at the item code list and remove unused items")
            if (k.kind == 2 || k.kind == 10 || k.kind == 12 || k.kind == 21 || k.kind == 22 || k.kind == 74) return default;
            var s = ItemStack.Of((ItemKind)k.kind, count, k.block);
            s.turn = k.turn;
            s.life = k.life; s.wear = k.wear; s.uses = k.uses;   // (a tool's durability, version 23; a head's times, 24)
            if (k.inside != null && k.inside.Count > 0)
            {
                s.inside = new ItemStack[k.inside.Count];
                for (int i = 0; i < k.inside.Count; i++)
                {
                    var it = FromKept(k.inside[i], Mathf.Min(k.inside[i].count, MaxStack));
                    s.inside[i] = it.IsEmpty ? default : it;
                }
            }
            return s;
        }

        // ------------------------------------------------------------ the hotbar

        /// <summary>1 - 9 and the mouse wheel choose what's in the hand.</summary>
        public void HandleHotbar(Keyboard kb, Mouse mouse)
        {
            for (int i = 0; i < QuickSlots; i++)   // (1 - 3 the hotbar, 4 - 6 the belt's while it's worn)
                if (kb[Key.Digit1 + i].wasPressedThisFrame) Selected = i;
            float scroll = mouse.scroll.ReadValue().y;
            int s = Selected;
            if (scroll > 0f) s--;
            else if (scroll < 0f) s++;
            int q = QuickSlots;   // (round the belt's slots too, while it's worn - 2026-10-26)
            Selected = (s % q + q) % q;
        }

        // ------------------------------------------------------------ opening, and clicking

        // ---- a lit Burning Plank burns down while lit (2026-10-28 01:04, user: "lets have the burning plank loose durability over time
        // while lit and not from lighting things"): a second of its life (Durability.BurnSeconds) for each second lit - wherever it is
        // (the hotbar, the hand, the grid, on the cursor; in creative's pack too, not its catalogue). Burnt out, it's gone.
        float burnClock;
        void BurnLitPlanks()
        {
            burnClock += WorldClock.Delta * CarriedHeat.BurnRate;   // (WorldClock: faster with time sped up - 2026-11-07)   // (faster the colder and wetter you are, slower warm - 2026-10-29 23:33)
            if (burnClock < 1f) return;
            int n = Mathf.FloorToInt(burnClock); burnClock -= n;
            bool torchGone = false;
            bool Burn(ref ItemStack p)
            {
                // (a lit torch burns down too, Torches.BurnSeconds lit, and leaves a Burnt Down Torch on its own stick - 2026-11-03 20:32,
                // user: "lets make burnt short sticks"; its seconds lit kept in its wear, put out and lit again, placed and taken down)
                if (!p.IsEmpty && p.kind == ItemKind.Torch)
                {
                    if (!Torches.BurnsDown) return false;   // (no timer: only midnight puts torches out - 2026-11-27 23:55, user: "lets have midnight put them out not a timer")
                    p.wear = (ushort)Mathf.Min(Torches.BurnSeconds, p.wear + n);
                    if (p.wear < Torches.BurnSeconds) return false;
                    p = Torches.BurntLeft(Durability.HandleLook(p));
                    torchGone = true;
                    return false;
                }
                if (p.IsEmpty || p.kind != ItemKind.BurningPlank) return false;
                int full = Durability.BurnSeconds;
                if (p.life != full)   // (one made before it burnt by the second - its life in torches lit: the same share left)
                {
                    int was = p.life > 0 ? p.life : full;
                    p.wear = (ushort)Mathf.Min(full, p.wear * full / Mathf.Max(1, was));
                    p.life = (ushort)full;
                }
                p.wear = (ushort)Mathf.Min(full, p.wear + n);
                if (p.wear < full) return false;
                // (burnt out it leaves a Burnt Plank - 01:08, user: "lets have it so when the burning plank goes out on durability u get
                // a burt plank" - of its wood, where it was)
                var burnt = ItemStack.Of(ItemKind.BurntPlank, 1);
                burnt.uses = (byte)(p.uses & Durability.BirchBlade);
                p = burnt;
                return true;
            }
            bool gone = false;
            if (slots != null) for (int i = 0; i < slots.Length; i++) if (!InCatalog(i) && Burn(ref slots[i])) gone = true;
            if (craft != null) for (int i = 0; i < CraftMax; i++) if (Burn(ref craft[i])) gone = true;   // (not the made thing shown)
            if (Burn(ref carried)) gone = true;
            if (gear != null) for (int i = 0; i < GearCount; i++) if (Burn(ref gear[i])) gone = true;   // (a torch in the left hand - 2026-11-03)
            if (gone) { Note("your burning plank burnt out - a burnt plank is left"); Durability.Snap(transform.position + Vector3.up * 1.2f); }
            else if (torchGone) Note("your torch burnt down");
        }

        /// <summary>Something done to a carried stack, in place.</summary>
        public delegate void StackVisitor(ref ItemStack s);
        /// <summary>Goes over everything you carry (2026-10-29 23:33 - CarriedHeat: your temperature working on it): the hotbar and the
        /// pack (not creative's catalogue), your own making grid (put by while a table's or campfire's is open), what's in your hands and
        /// worn, what's on the cursor, and what's packed inside any of those.</summary>
        public void VisitCarried(StackVisitor visit)
        {
            if (visit == null || slots == null) return;
            void One(ref ItemStack s)
            {
                if (s.IsEmpty) return;
                visit(ref s);
                if (!s.IsEmpty && s.inside != null) for (int k = 0; k < s.inside.Length; k++) One(ref s.inside[k]);
            }
            for (int i = 0; i < slots.Length; i++) if (!InCatalog(i)) One(ref slots[i]);
            if (AtTable) for (int i = 0; i < 4; i++) One(ref packGrid[i]);
            else for (int i = 0; i < CraftMax; i++) One(ref craft[i]);   // (not the made thing shown)
            for (int i = 0; i < GearCount; i++) One(ref gear[i]);
            One(ref carried);
        }

        // anything in the shut hotbar places (kept from before they were shut, say) put away in the pack, or let go at your feet
        void StowShutHotbar()
        {
            for (int i = HandSlots; i < HotbarSize && i < slots.Length; i++)
            {
                if (slots[i].IsEmpty) continue;
                var it = slots[i]; slots[i] = default;
                int left = StowHere(it);
                if (left > 0) strays.Add(it.With(left));
            }
        }

        void Update()
        {
            KeepRelocked();
            if (slots != null) BurnLitPlanks();
            if (slots != null) SyncBackpack();
            hudSlots = QuickSlots;   // (the strip widens to hold the belt's places)
            if (Selected >= QuickSlots) Selected = HandSlots - 1;   // (the belt taken off with a belt slot chosen: back to the last of the hotbar)
            if (slots != null) StowShutHotbar();
            if (strays.Count > 0 && BlockWorld.Instance != null && !BlockWorld.Instance.IsLoading)
            {
                foreach (var st in strays) DroppedItems.Spawn(st, transform.position + Vector3.up * 0.6f, Vector3.zero, 1f);
                strays.Clear();
            }
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (IsOpen)
            {
                // a menu came up (the pause key) or the world's reloading: shut quietly
                if (MainMenu.IsOpen || LoadingScreen.Covering || PlayerStats.Dead) { Close(false); return; }
                if (AtTable && TableLost()) { Close(true); return; }   // (walked off from the crafting table, or it's gone)
                if (atBox && BoxLost()) { Close(true); return; }   // (walked off from the Crude Box, or it's gone)
                if (atFurnace && FurnaceLost()) { Close(true); return; }   // (or the Crude Furnace)
                if (GameKeys.Pressed(GameKeys.Action.Inventory) || kb.escapeKey.wasPressedThisFrame) { Close(true); return; }
                if (atFire) PullStation();   // (the campfire's places as it's left them - it burns what's on them)
                HandleClicks(kb, mouse);
                if (AtTable) SyncStation();   // (the table's places as they are now - shown on it; or the campfire's)
                if (atBox) { if (boxCru) Crucibles.Sync(boxCell, cru); else BoxStore.Sync(boxCell, box); }   // (the box's places as they are now - or a crucible's)
                return;
            }
            bool loading = BlockWorld.Instance != null && BlockWorld.Instance.IsLoading;
            if (!MainMenu.BlocksInput && !loading && !Busy && !PlayerStats.Dead && GameKeys.Pressed(GameKeys.Action.Inventory)) Open();
            else if (!MainMenu.BlocksInput && !loading && !Busy && !PlayerStats.Dead && GameKeys.Pressed(GameKeys.Action.Drop))
                DropHeld(kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
        }

        // ---- at a crafting table (2026-10-27, user: "lets make a crafting table"): right-clicking one (BlockInteractor) opens the pack on the making
        // page with the table's 3 x 3 grid; shut the pack, walk off (TableReach) or lose the table and it's the 2 x 2 again (what was
        // on the table's own places went into the pack till 02:18 - now it stays on the table)
        /// <summary>At a crafting table: the making grid is its 3 x 3.</summary>
        public bool AtTable => craftSide == 3;
        Vector3Int tableCell;
        const float TableReach = 6f;
        /// <summary>Right-clicked a crafting table: the pack opens on the making page, the grid the table's 3 x 3.</summary>
        // (02:18, user: "ok let make it have an inventory and hold the items also visually show those items on the grid"): each table keeps its own nine places (TableStore) - opening it puts the pack's own 2 x 2 by
        // (packGrid) and lays out the table's; while it's open the grid is the table's, copied to it each frame (so what's put on it
        // shows on the table at once); shutting it leaves them on the table and brings the pack's 2 x 2 back
        readonly ItemStack[] packGrid = new ItemStack[4];
        public void OpenTable(Vector3Int cell)
        {
            if (IsOpen || PlayerStats.Dead) return;
            tableCell = cell;
            for (int i = 0; i < 4; i++) { int k = (i % 2) + (i / 2) * 3; packGrid[i] = craft[k]; }
            var on = TableStore.Take(cell);
            for (int k = 0; k < CraftMax; k++) craft[k] = on[k];
            craftSide = 3;
            topPage = 1;
            atAnvil = BlockWorld.Instance != null && BlockWorld.Instance.GetBlockType(cell) is BlockType ab && ab.anvil;   // (the Stone Anvil: its own grid - 2026-11-18)
            Open();
            // its making page a wooden plate in the table's own colours, as a Crude Box's (2026-11-08 02:30, user: "lets giv this to the crafting table to")
            var tw = BlockWorld.Instance; var tb = tw != null ? tw.GetBlockType(cell) : null;
            string tid = tb != null && tb.id != null ? tb.id : "";
            boxWood = tid.Contains("mixed") ? 2 : tid.Contains("birch") ? 1 : 0;
            ReadBoxTextures(tb);
        }
        /// <summary>Open at the crafting table at this cell (TableStore leaves it be while it is).</summary>
        public bool AtTableCell(Vector3Int cell) => AtTable && !atFire && tableCell == cell;
        // at a Stone Anvil (2026-11-18 20:12, user: "Lets make the top flat and give it a crafting grid" - chose: its own recipes): its grid as a
        // table's - kept on it (TableStore), shown on its top - but only the anvil's recipes are made on it, and there are none yet
        bool atAnvil;
        /// <summary>Open at a Stone Anvil.</summary>
        public bool AtAnvil => AtTable && atAnvil;

        // ---- at a Crude Box (2026-11-07, user: "Lets make a box to put stuff in"; chose: crude planks and rope fiber, a full block, 9 x 3 like
        // the pack): right-clicking one (BlockInteractor) opens the pack with the box's 9 x 3 on the top tablet's second page, a void laid
        // out as the pack's (a big thing over its shape - BoxStore.Foot). Its places are copied to the box each frame (BoxStore.Sync) and left
        // in it when the pack shuts; shift-click moves things between the pack and the box. Walk off (TableReach) or lose the box and it shuts.
        bool atBox; int boxWood;   // (its plate's wood: 0 pine, 1 birch, 2 both - boards by turns)
        Vector3Int boxCell;
        readonly ItemStack[] box = new ItemStack[BoxStore.Places];
        /// <summary>Open at a Crude Box.</summary>
        public bool AtBox => atBox;
        /// <summary>Open at the Crude Box at this cell (BoxStore leaves it be while it is).</summary>
        public bool AtBoxCell(Vector3Int cell) => atBox && !boxCru && boxCell == cell;
        // ---- at a placed Clay Crucible (2026-11-08 20:30, user: "Lets have it so u can place them on the ground and give them a 3x3 invintory";
        // chose: metal only, opened and picked up like the crude box): the box's page, but a 3 x 3 of its own in the middle (Crucibles) - only
        // metal goes in; what's in it melting is for later ("I depends on the amount and type of metel and we will sort that out later")
        bool boxCru;
        readonly ItemStack[] cru = new ItemStack[Crucibles.Places];
        ItemStack[] Bx => boxCru ? cru : box;
        int BCols => boxCru ? Crucibles.Cols : BoxStore.Cols;
        int BRows => boxCru ? Crucibles.Rows : BoxStore.Rows;   // (a crate's 9 x 4 since 2026-11-11 19:20; a crucible's 3 x 3)
        int BPage => BCols * BRows;
        int BPages => boxCru ? 1 : BoxStore.Pages;
        /// <summary>Open at the placed crucible at this cell (Crucibles leaves it be while it is).</summary>
        public bool AtCrucibleCell(Vector3Int cell) => atBox && boxCru && boxCell == cell;
        /// <summary>Left-clicked a placed crucible: the pack opens with its 3 x 3 on the top tablet.</summary>
        public void OpenCrucible(Vector3Int cell)
        {
            if (IsOpen || PlayerStats.Dead || Crucibles.Instance == null || !Crucibles.Instance.Has(cell)) return;
            if (!Crucibles.Instance.AimedIsCrucible(cell)) { Note("a mold - pour molten metal into it from a crucible, held with tongs in your left hand"); return; }   // (22:26)
            if (Crucibles.Instance.AimedMolten(cell)) { Note("the metal in it is molten - take it up, tongs in your left hand, and pour it into a mold"); return; }
            if (Crucibles.Instance.AimedStuck(cell)) { Note("the metal has set in it - heat it again in the furnace"); return; }   // (00:20)
            if (Crucibles.Instance.IsUnfired(cell)) { Note("unfired clay - fire it before anything goes in it"); return; }   // (an unfired crucible set down - 2026-11-17 18:44)   // (a placed Clay Ingot Mold has no page - 2026-11-11 01:49)
            boxCell = cell;
            var on = Crucibles.Instance.Take(cell);
            for (int k = 0; k < Crucibles.Places; k++) cru[k] = on[k];
            boxCru = true;
            atBox = true;
            topPage = 1;
            Open();
        }
        /// <summary>Right-clicked a Crude Box: the pack opens with its 9 x 3 on the top tablet.</summary>
        public void OpenBox(Vector3Int cell)
        {
            if (IsOpen || PlayerStats.Dead) return;
            boxCell = cell;
            var bw = BlockWorld.Instance;
            var bt = bw != null ? bw.GetBlockType(cell) : null;
            boxWood = BoxStore.IsMixed(bt) ? 2 : BoxStore.IsBirch(bt) ? 1 : 0;   // (its plate in its own wood)
            var on = BoxStore.Take(cell);
            for (int k = 0; k < BoxStore.Places; k++) box[k] = on[k];
            atBox = true;
            topPage = 1;
            Open();
            BoxLidView.Open(cell, bt, transform.position);   // (its lid swung up on the far edge from you - 2026-11-08 02:11)
            ReadBoxTextures(bt);   // (its plate in its own colours - 2026-11-08 02:26)
        }
        bool BoxLost()
        {
            if (boxCru) return Crucibles.Instance == null || !Crucibles.Instance.Has(boxCell) || Vector3.Distance(transform.position, (Vector3)boxCell + Vector3.one * 0.5f) > TableReach;
            var w = BlockWorld.Instance;
            return w == null || !BoxStore.IsBox(w.GetBlockType(boxCell)) || Vector3.Distance(transform.position, (Vector3)boxCell + Vector3.one * 0.5f) > TableReach;
        }
        void CloseBox()
        {
            if (!atBox) return;
            if (boxCru)
            {
                // (what's in it stays in it - or, the crucible gone from under you, goes into a bag where it stood: Crucibles.Sync)
                Crucibles.Sync(boxCell, cru);
                atBox = false; boxCru = false;
                for (int k = 0; k < Crucibles.Places; k++) cru[k] = default;
                return;
            }
            BoxLidView.Close();   // (its lid swung back down)
            BoxStore.Sync(boxCell, box);   // (what's in it stays in it - or, the box gone from under you, goes into a bag where it stood)
            var w = BlockWorld.Instance;
            if (w == null || !BoxStore.IsBox(w.GetBlockType(boxCell))) BoxStore.Spill(boxCell);
            atBox = false;
            for (int k = 0; k < BoxStore.Places; k++) box[k] = default;
        }
        int BoxAnchor(int k) { if (k < 0 || k >= Bx.Length) return k; var cv = BoxStore.Cover(Bx, BCols); return cv[k] >= 0 ? cv[k] : k; }
        // the box's place k on the top tablet: its 9 x 3, as wide as the pack, in the middle of the page
        Rect BoxCell(Layout l, int k)
        {
            var area = l.Worn; float c = l.cell;
            float y0 = Mathf.Round(area.y + (area.height - BRows * c) * 0.5f);
            k %= BPage;   // (each page's places in the same spots)
            float x0 = area.x + (BoxStore.Cols - BCols) * c * 0.5f;   // (a crucible's 3 x 3 in the middle - 2026-11-08 20:30)
            return new Rect(Mathf.Round(x0 + (k % BCols) * c), Mathf.Round(y0 + (k / BCols) * c), Mathf.Round(c), Mathf.Round(c));
        }
        // a click on the box's 9 x 3 (k: the place under the pointer, or under the carried thing's anchor): as the pack - pick up all (half
        // with a right click) of what's there, put down all (one with a right click) where it fits, add to one like it, or change places
        // with what's there; shift-click puts what's there away in the pack
        void BoxClick(int k, Mouse mouse, bool shift)
        {
            bool lc = mouse.leftButton.wasPressedThisFrame, rc = mouse.rightButton.wasPressedThisFrame;
            if (!lc && !rc) return;
            var cv = BoxStore.Cover(Bx, BCols);
            int a = cv[k] >= 0 ? cv[k] : k;
            if (carried.IsEmpty)
            {
                if (Bx[a].IsEmpty) return;
                if (shift && lc)
                {
                    int rest = StowHere(Bx[a], false);
                    if (rest <= 0) Bx[a] = default; else { Bx[a].count = rest; Note("your pack is full"); }
                }
                else
                {
                    int take = rc ? (Bx[a].count + 1) / 2 : Bx[a].count;
                    carried = Bx[a].With(take); carriedFrom = BoxBase + a;
                    if ((Bx[a].count -= take) <= 0) Bx[a] = default;
                }
                return;
            }
            var c = carried.Doused;   // (a lit torch goes out in the box)
            if (boxCru && !Crucibles.Meltable(c)) { Note("only metal or sand goes in the crucible"); return; }   // (2026-11-08 20:30; sand too since 2026-11-20 - glass)
            if (boxCru && CruMixes(c)) { Note(Crucibles.IsSand(c) ? "there's metal in it - sand and metal won't melt together" : "there's sand in it - sand and metal won't melt together"); return; }
            if (BoxStore.Full(c)) { Note("a full crate won't go in there"); return; }   // (no crate full inside another - 2026-11-08 22:45)
            if (!Bx[a].IsEmpty)
            {
                if (Bx[a].Same(c) && boxCru) { Note("one piece to a place in the crucible"); return; }   // (no stacks in it - 2026-11-18 13:23, user: "lets make the crucibale not take stacks")
                if (Bx[a].Same(c))
                {
                    int n = Mathf.Min(rc ? 1 : c.count, Bx[a].Max - Bx[a].count);
                    Bx[a].count += n; c.count -= n;
                }
                else if (!rc)
                {
                    // change places, if what's carried fits where that was
                    var there = Bx[a]; Bx[a] = default;
                    if (BoxStore.Fits(Bx, BoxStore.Cover(Bx, BCols), c, a, BCols)) { Bx[a] = c; carried = there; carriedFrom = BoxBase + a; return; }
                    Bx[a] = there;
                    Note("it won't fit there");
                    return;
                }
            }
            else
            {
                if (!BoxStore.Fits(Bx, cv, c, k, BCols)) { Note("it won't fit there"); return; }
                int n = rc || boxCru ? 1 : c.count;   // (one piece to a place in a crucible - 13:23)
                Bx[k] = c.With(n); c.count -= n;
            }
            if (c.count <= 0) { carried = default; carriedFrom = -1; } else carried = c;
        }
        // would this, put in the open crucible's 3 x 3, mix sand with metal there? (2026-11-20 - they don't melt together)
        bool CruMixes(ItemStack c)
        {
            bool sand = Crucibles.IsSand(c);
            foreach (var it in Bx) if (!it.IsEmpty && (sand ? Crucibles.IsMetal(it) : Crucibles.IsSand(it))) return true;
            return false;
        }
        // shift-click in the hotbar or pack while a box is open: into the box
        void BoxIn(int i)
        {
            int a = AnchorOf(i);
            var s = slots[a];
            if (s.IsEmpty) return;
            if (boxCru && !Crucibles.Meltable(s)) { Note("only metal or sand goes in the crucible"); return; }   // (2026-11-08 20:30; sand too since 2026-11-20)
            if (boxCru && CruMixes(s)) { Note(Crucibles.IsSand(s) ? "there's metal in it - sand and metal won't melt together" : "there's sand in it - sand and metal won't melt together"); return; }
            if (BoxStore.Full(s)) { Note("a full crate won't go in there"); return; }   // (2026-11-08 22:45)
            int rest;
            if (boxCru)   // (one piece to each empty place in a crucible, as many as there are - 13:23)
            {
                rest = s.count;
                for (int k = 0; k < Bx.Length && rest > 0; k++) if (Bx[k].IsEmpty) { Bx[k] = s.With(1); rest--; }
            }
            else rest = BoxStore.Stow(Bx, s, BCols);
            if (rest >= s.count) { Note(boxCru ? "there's no room for it in the crucible" : "there's no room for it in the box"); return; }
            if (rest <= 0) TakeAt(a); else slots[a].count = rest;
        }
        // The box's page: its 9 x 3 void, the things in it (a big thing across its shape)
        void DrawBox(Layout l, float u, int page)
        {
            int k0 = Mathf.Clamp(page, 0, BPages - 1) * BPage, k1 = k0 + BPage;
            var first = BoxCell(l, 0); var last = BoxCell(l, BPage - 1);
            var all = new Rect(first.x, first.y, last.xMax - first.x, last.yMax - first.y);
            Void(all, u);
            float lw = Mathf.Max(1f, Mathf.Round(u));
            var faint = new Color(Pale.r, Pale.g, Pale.b, 0.06f);
            for (int i = 1; i < BCols; i++) Fill(new Rect(Mathf.Round(all.x + i * l.cell - lw * 0.5f), all.y, lw, all.height), faint);
            for (int i = 1; i < BRows; i++) Fill(new Rect(all.x, Mathf.Round(all.y + i * l.cell - lw * 0.5f), all.width, lw), faint);
            var cv = BoxStore.Cover(Bx, BCols);
            int hk = hovered >= BoxView + k0 && hovered < BoxView + k1 ? hovered - BoxView : -1;   // (only over this page)
            int hoverAnchor = hk >= 0 ? (cv[hk] >= 0 ? cv[hk] : hk) : -1;
            HashSet<int> lands = null;   // (a big thing carried over it lights every place it would take there)
            if (hk >= 0 && !carried.IsEmpty && ShapeOf(carried) != null) { var fp = BoxStore.Foot(carried, hk, BCols); if (fp != null) lands = new HashSet<int>(fp); }
            for (int k = k0; k < k1; k++)
            {
                bool big = cv[k] >= 0 || ShapeOf(Bx[k]) != null;
                bool hov = k == hk || (big && (cv[k] >= 0 ? cv[k] : k) == hoverAnchor) || (lands != null && lands.Contains(k));
                DrawSlot(BoxCell(l, k), big ? default : Bx[k], false, hov, u, true);
            }
            for (int k = k0; k < k1; k++)
            {
                if (Bx[k].IsEmpty || ShapeOf(Bx[k]) == null) continue;
                var fp = BoxStore.Foot(Bx[k], k, BCols) ?? new[] { k };
                Rect r0 = BoxCell(l, fp[0]);
                foreach (int c in fp) { var r = BoxCell(l, c); r0 = Rect.MinMaxRect(Mathf.Min(r0.xMin, r.xMin), Mathf.Min(r0.yMin, r.yMin), Mathf.Max(r0.xMax, r.xMax), Mathf.Max(r0.yMax, r.yMax)); }
                DrawItem(r0, Bx[k], u, k == hoverAnchor ? 1f : 0.95f, true);
            }
        }

        // ---- at a Crude Furnace (2026-11-07, user: "Lets make a furnace from clay stone and gravel"): right-clicking one (BlockInteractor) opens
        // the pack with the furnace's three places on the top tablet - what's to be worked above, a pit of its fire between, what it burns
        // below, an arrow cut across to what's come out. The page works on the furnace's own places (FurnaceStore.Furnace.slots), so it goes
        // on burning and working as you watch; only clay and scrap go in the top, only what burns in the bottom, and nothing is put into what's
        // come out. Shift-click from the pack sends each where it goes. Walk off (TableReach) or lose the furnace and it shuts.
        bool atFurnace;
        Vector3Int furnCell;
        ItemStack[] furn;
        FurnaceStore.Furnace furnF;
        static readonly ItemStack[] furnNone = new ItemStack[FurnaceStore.Places];
        /// <summary>Open at a Crude Furnace.</summary>
        public bool AtFurnace => atFurnace;
        /// <summary>Open at the Crude Furnace at this cell (FurnaceStore leaves it be while it is).</summary>
        public bool AtFurnaceCell(Vector3Int cell) => atFurnace && furnCell == cell;
        /// <summary>Right-clicked a Crude Furnace: the pack opens with its places on the top tablet.</summary>
        public void OpenFurnace(Vector3Int cell)
        {
            EarthTexture(2);   // (its plate's cobblestone read now, not in OnGUI - 2026-11-08 03:17)
            if (IsOpen || PlayerStats.Dead) return;
            furnCell = cell;
            furnF = FurnaceStore.At(cell);
            furn = furnF.slots;
            atFurnace = true;
            topPage = 1;
            shownFlame = -1f;   // (its pit's flame starts at this furnace's height)
            Open();
        }
        bool FurnaceLost()
        {
            var w = BlockWorld.Instance;
            return w == null || !FurnaceStore.IsFurnace(w.GetBlockType(furnCell)) || FurnaceStore.Find(furnCell) != furnF || Vector3.Distance(transform.position, (Vector3)furnCell + Vector3.one * 0.5f) > TableReach;
        }
        void CloseFurnace()
        {
            if (!atFurnace) return;
            atFurnace = false;
            furn = null; furnF = null;
        }
        // its places on the page: what's to be worked at the top left, its pit under it, what it burns under that, what's come out to the right
        // laid out as the campfire's page since 2026-11-08 03:42, user: "ok let make the funace ui like the campfrir one"; chose: the full campfire layout: its nine fuel places the campfire's 3 x 3, then the column of three -
        // In at the top, the spare place in the middle, Out at the foot - then its fire pit, as tall as the 3 x 3 (In over a little pit, its
        // one fuel place under it and Out across an arrow, till then)
        static Rect FurnSlot(Layout l, int k) =>
            FurnaceStore.IsFuel(k) ? FireCell(l, k - FurnaceStore.Fuel) : FurnaceStore.IsPit(k) ? FirePitCell(l, k - FurnaceStore.Pit) : k == FurnaceStore.In ? FireSideSlot(l, 0) : k == FurnaceStore.Out ? FireSideSlot(l, 1) : FireRigSlot(l);
        static Rect FurnPit(Layout l) => FirePit(l);
        // a click on one of its places: pick up all (half with a right click), put down all (one with a right click) - only what's worked in
        // the top, what burns in the bottom - add to one like it, or change places with what's there; what's come out is only taken (or added to
        // what's carried, if alike); shift-click puts what's there away in the pack
        void FurnClick(int k, Mouse mouse, bool shift)
        {
            bool lc = mouse.leftButton.wasPressedThisFrame, rc = mouse.rightButton.wasPressedThisFrame;
            if ((!lc && !rc) || furn == null || k < 0 || k >= FurnaceStore.Places) return;
            if (FurnaceStore.IsFuel(k)) { FurnFuelClick(k - FurnaceStore.Fuel, lc, rc, shift); return; }   // (its fuel 3 x 3, as the pack's - 17:05)
            var was = furn[k];
            if (carried.IsEmpty)
            {
                if (furn[k].IsEmpty) return;
                if (shift && lc)
                {
                    int rest = StowHere(furn[k], false);
                    if (rest <= 0) furn[k] = default; else { furn[k].count = rest; Note("your pack is full"); }
                }
                else
                {
                    int take = rc ? (furn[k].count + 1) / 2 : furn[k].count;
                    carried = furn[k].With(take); carriedFrom = FurnBase + k;
                    if ((furn[k].count -= take) <= 0) furn[k] = default;
                }
            }
            else if (FurnaceStore.IsPit(k)) { PitPlaceClick(ref furn[k], lc, rc, FurnBase + k); return; }   // (its fire pit's 2 x 2: anything - 2026-11-08 03:59; clay and scrap worked there since 17:05)
            else { Note("nothing goes there yet"); return; }   // (the middle column's three places are its attachments since 17:05 - none yet; what was in In or Out from before can still be taken)
        }
        // its fuel 3 x 3 (since 2026-11-08 17:05, user: "Ok the middle slots are attachments and the funace fuel side is not buring wood and should work like the players invintory"; chose: clay and scrap worked in the 2 x 2 in the fire, the attachment places take nothing yet, the fuel 3 x 3 shaped as the pack): as the pack's and the campfire's - each thing at its anchor place, a big one over its shape from
        // there; pick up all (half with a right click), put down all (one) where it fits, add to one like it, or change places; only what burns
        // goes in; shift-click puts what's there away in the pack. Worked on a copy of its nine places (furn[Fuel ...]), put back after
        readonly ItemStack[] furnFuel = new ItemStack[FurnaceStore.FuelCells];
        ItemStack[] FurnFuel() { for (int i = 0; i < FurnaceStore.FuelCells; i++) furnFuel[i] = furn[FurnaceStore.Fuel + i]; return furnFuel; }
        void PutFurnFuel() { for (int i = 0; i < FurnaceStore.FuelCells; i++) furn[FurnaceStore.Fuel + i] = furnFuel[i]; }
        void FurnFuelClick(int k, bool lc, bool rc, bool shift)
        {
            var g = FurnFuel();
            var cover = Campfires.Cover(g);
            int a = cover[k] >= 0 ? cover[k] : k;
            if (carried.IsEmpty)
            {
                if (g[a].IsEmpty) return;
                if (shift && lc)
                {
                    int rest = StowHere(g[a], false);
                    if (rest <= 0) g[a] = default; else { g[a].count = rest; Note("your pack is full"); }
                }
                else
                {
                    int take = rc ? (g[a].count + 1) / 2 : g[a].count;
                    carried = g[a].With(take); carriedFrom = FurnBase + FurnaceStore.Fuel + a;
                    if ((g[a].count -= take) <= 0) g[a] = default;
                }
                PutFurnFuel();
                return;
            }
            var c = carried.Doused;
            if (!FurnaceStore.Burns(c)) { Note("only things that burn go in its fire"); return; }
            if (!g[a].IsEmpty)
            {
                if (g[a].Same(c)) { int n = Mathf.Min(rc ? 1 : c.count, g[a].Max - g[a].count); g[a].count += n; c.count -= n; }
                else if (!rc)
                {
                    var there = g[a]; g[a] = default;
                    if (Campfires.Fits(g, Campfires.Cover(g), c, a)) { g[a] = c; carried = there; carriedFrom = FurnBase + FurnaceStore.Fuel + a; PutFurnFuel(); return; }
                    g[a] = there; Note("it won't fit there"); return;
                }
                else return;
            }
            else
            {
                if (!Campfires.Fits(g, cover, c, k)) { Note("it won't fit there"); return; }
                int n = rc ? 1 : c.count;
                g[k] = c.With(n); c.count -= n;
            }
            PutFurnFuel();
            if (c.count <= 0) { carried = default; carriedFrom = -1; } else carried = c;
        }
        // shift-click in the hotbar or pack while a furnace is open: clay and scrap into its top, what burns into its bottom
        void FurnIn(int i)
        {
            int a = AnchorOf(i);
            var s = slots[a];
            if (s.IsEmpty || furn == null) return;
            // (since 17:05: what burns into its fuel 3 x 3 where it fits, its shape and all - Campfires.Stow; clay and scrap into the 2 x 2 in its fire)
            if (FurnaceStore.Burns(s))
            {
                var g = FurnFuel();
                var put = s.With(Mathf.Min(s.count, s.Max));
                if (!Campfires.Stow(g, put)) { Note("the furnace's fire is full"); return; }
                PutFurnFuel();
                if (put.count >= s.count) TakeAt(a); else slots[a].count -= put.count;
                return;
            }
            int k = -1;
            if (FurnaceStore.Works(s) || (s.kind == ItemKind.ClayCrucible && Crucibles.Units(s) > 0))   // (a crucible with metal in it too - 2026-11-08 18:43; in its 3 x 3 too, or molten, 2026-11-17 22:26)
            {
                for (int q = FurnaceStore.Pit; q < FurnaceStore.Pit + FurnaceStore.PitCells && k < 0; q++) if (furn[q].Same(s) && furn[q].count < furn[q].Max) k = q;
                for (int q = FurnaceStore.Pit; q < FurnaceStore.Pit + FurnaceStore.PitCells && k < 0; q++) if (furn[q].IsEmpty) k = q;
                if (k < 0) { Note("there's no room in its fire"); return; }
            }
            if (k < 0) { QuickMove(i); return; }
            int n;
            if (furn[k].IsEmpty) { n = Mathf.Min(s.count, s.Max); furn[k] = s.With(n); }
            else if (furn[k].Same(s)) { n = Mathf.Min(s.count, furn[k].Max - furn[k].count); furn[k].count += n; }
            else { Note("there's something else in the furnace there"); return; }
            if (n <= 0) return;
            if (n >= s.count) TakeAt(a); else slots[a].count -= n;
        }
        // The furnace's page: its three places, the pit of its fire between the top two (as high as its fuel's left), and the arrow across to
        // what's come out, filling with the fire's glow as the thing in it is worked
        bool drawingFurnace;   // (drawing the furnace's page: what's in its fire isn't cooling - FoodState.GlowStep, 2026-11-22)
        void DrawFurnace(Layout l, float u)
        {
            drawingFurnace = true;
            try { DrawFurnaceBody(l, u); } finally { drawingFurnace = false; }
        }
        void DrawFurnaceBody(Layout l, float u)
        {
            // (as the campfire's page since 2026-11-08 03:42, user: "ok let make the funace ui like the campfrir one"; chose: the full campfire layout: its nine fuel places in a 3 x 3 void with faint lines between, the column of
            // In, the spare place and Out, each empty one with its sign, then its fire pit as tall as the 3 x 3; what's being worked has the fire's
            // glow creeping along the foot of In, as a thing cooking at the campfire has - the arrow across to Out went)
            var f = furnF;
            float c = l.cell;
            var first = FireCell(l, 0);
            var all = new Rect(first.x, first.y, FireCell(l, 8).xMax - first.x, FireCell(l, 8).yMax - first.y);
            Void(all, u);
            float lw = Mathf.Max(1f, Mathf.Round(u));
            var faint = new Color(Pale.r, Pale.g, Pale.b, 0.06f);
            for (int i = 1; i < 3; i++)
            {
                Fill(new Rect(Mathf.Round(all.x + i * c - lw * 0.5f), all.y, lw, all.height), faint);
                Fill(new Rect(all.x, Mathf.Round(all.y + i * c - lw * 0.5f), all.width, lw), faint);
            }
            // its fuel 3 x 3, shaped as the pack's (17:05): each big thing over its shape, the places it covers lit with it
            if (furn != null)
            {
                var g = FurnFuel();
                var cover = Campfires.Cover(g);
                int hk = hovered >= FurnView + FurnaceStore.Fuel && hovered < FurnView + FurnaceStore.Fuel + FurnaceStore.FuelCells ? hovered - FurnView - FurnaceStore.Fuel : -1;
                int hoverAnchor = hk >= 0 ? (cover[hk] >= 0 ? cover[hk] : hk) : -1;
                HashSet<int> lands = null;
                if (hk >= 0 && !carried.IsEmpty && ShapeOf(carried) != null) { var fp = Campfires.Foot(carried, hk); if (fp != null) lands = new HashSet<int>(fp); }
                for (int k = 0; k < FurnaceStore.FuelCells; k++)
                {
                    bool big = cover[k] >= 0 || ShapeOf(g[k]) != null;
                    bool hov = k == hk || (big && (cover[k] >= 0 ? cover[k] : k) == hoverAnchor) || (lands != null && lands.Contains(k));
                    DrawSlot(FireCell(l, k), big ? default : g[k], false, hov, u, true);
                }
                for (int k = 0; k < FurnaceStore.FuelCells; k++)
                {
                    if (g[k].IsEmpty || ShapeOf(g[k]) == null) continue;
                    var fp = Campfires.Foot(g[k], k) ?? new[] { k };
                    Rect box = FireCell(l, fp[0]);
                    foreach (int q in fp) { var r = FireCell(l, q); box = Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax)); }
                    DrawItem(box, g[k], u, k == hoverAnchor ? 1f : 0.95f, true);
                }
            }
            // the middle column: its three attachment places (17:05 - none yet; In, the spare place and Out till then), each with its sign
            // when empty - a crucible, tongs, a bellows' coals (what was left in In or Out from before still shows, to be taken)
            foreach (int k in new[] { FurnaceStore.In, FurnaceStore.Spare, FurnaceStore.Out })
            {
                var st = furn != null ? furn[k] : default;
                DrawSlot(FurnSlot(l, k), st, false, hovered == FurnView + k, u);
                if (st.IsEmpty) DrawSign(FurnSlot(l, k), k == FurnaceStore.In ? "pot" : k == FurnaceStore.Out ? "coals" : "tongs", false, u);
            }
            bool lit = f != null && f.Lit;
            DrawPit(FurnPit(l), lit, false, f != null && f.burnFor > 0f ? Mathf.Clamp01(f.burn / f.burnFor) : 0f, c, u);
            DrawHeatTier(l, f != null ? f.Tier : 0, u);   // (its heat tier over the fire - 2026-11-08 16:26)
            int ph = hovered >= FurnView + FurnaceStore.Pit && hovered < FurnView + FurnaceStore.Pit + FurnaceStore.PitCells ? hovered - FurnView - FurnaceStore.Pit : -1;
            DrawPitCells(l, i => furn != null ? furn[FurnaceStore.Pit + i] : default, ph, u,
                i => furn != null && f != null ? PitWork.Progress(furn[FurnaceStore.Pit + i], f.pitT[i], true) : 0f, lit);   // (the 2 x 2 in its flames - 2026-11-08 03:59; what's being worked or charred there with the fire's glow along its foot - 17:05)
            GUI.color = Color.white;
        }

        // ---- at a campfire (2026-10-29 00:59, user: "lets have a crafting menu for the campfire"): left-clicking one (BlockInteractor) opens
        // the pack on the making page as at a table, the making grid the fire's own 3 x 3 (Campfires.Fire.grid) - nothing is made on it. Since
        // 02:10 (user: "lets just make the campfire a 3x3 void inventory like the players and get rid of the side slots") it's a void like the
        // pack's: a big thing lies over its shape (Campfires.Foot), kept at its anchor place; what burns in it is fed in as it burns low, what
        // cooks in it is done where it lies (it had nine one-thing places and three cooking places beside them from 00:59). Its places are
        // the fire's: read from it before each frame's clicks and written back after (it takes from them itself), left with it when the pack
        // shuts.
        bool atFire;
        /// <summary>Open at a campfire: the making page is its menu.</summary>
        public bool AtFire => atFire;
        Campfires.Fire OpenFire => atFire && Campfires.Instance != null ? Campfires.Instance.At(tableCell) : null;
        public void OpenCampfire(Vector3Int cell)
        {
            EarthTexture(3);   // (its plate's dirt read now, not in OnGUI - 2026-11-08 03:17)
            if (IsOpen || PlayerStats.Dead || Campfires.Instance == null) return;
            var f = Campfires.Instance.At(cell);
            if (f == null) return;
            tableCell = cell;
            for (int i = 0; i < 4; i++) { int k = (i % 2) + (i / 2) * 3; packGrid[i] = craft[k]; }
            for (int k = 0; k < CraftMax; k++) craft[k] = f.grid[k];
            craftSide = 3;
            atFire = true;
            topPage = 1;
            shownFlame = -1f;   // (its fire pit's flame starts at this fire's height, not eased from the last one's)
            Open();
        }
        // the table's (or campfire's) places: from it, before the clicks (a campfire takes from them itself), and back to it after
        void PullStation()
        {
            var f = OpenFire;
            if (f != null) for (int k = 0; k < CraftMax; k++) craft[k] = f.grid[k];
        }
        void SyncStation()
        {
            if (atFire) { var f = OpenFire; if (f != null) for (int k = 0; k < CraftMax; k++) f.grid[k] = craft[k]; }
            else TableStore.Sync(tableCell, craft);
        }
        bool TableGone()
        {
            if (atFire) return OpenFire == null;
            var w = BlockWorld.Instance;
            var t = w != null ? w.GetBlockType(tableCell) : null;
            return t == null || !(t.table || t.anvil);
        }
        bool TableLost() => TableGone() || Vector3.Distance(transform.position, (Vector3)tableCell + Vector3.one * 0.5f) > TableReach;
        void CloseTable()
        {
            if (craftSide != 3) return;
            bool gone = TableGone();
            if (!gone) SyncStation();   // (what's on it stays on it)
            else if (!atFire) { TableStore.Sync(tableCell, craft); TableStore.Spill(tableCell); }   // (broken from under you: it falls where the table stood)
            // (a campfire gone from under you has already let fall what was in it - Campfires.Remove)
            atFire = false;
            atAnvil = false;
            craftSide = 2;
            for (int k = 0; k < CraftMax; k++) craft[k] = default;
            for (int i = 0; i < 4; i++) { craft[(i % 2) + (i / 2) * 3] = packGrid[i]; packGrid[i] = default; }
        }

        void Open()
        {
            IsOpen = true;
            openedAt = Time.unscaledTime;
            hovered = -1;
            packTurn.from = -1; topTurn.from = -1;
            PlayerController.SetCursorLocked(false);
        }

        void Close(bool relock)
        {
            if (!carried.IsEmpty)
            {
                bool back = false;
                if (carriedFrom >= FurnBase) { int fk = carriedFrom - FurnBase; if (atFurnace && furn != null && fk < FurnaceStore.Places && furn[fk].IsEmpty) { if (!FurnaceStore.IsFuel(fk)) { furn[fk] = carried; back = true; } else { var g = FurnFuel(); if (Campfires.Fits(g, Campfires.Cover(g), carried, fk - FurnaceStore.Fuel)) { furn[fk] = carried; back = true; } } } }   // (back into the furnace place it came from)
                else if (carriedFrom >= BoxBase) { int bk = carriedFrom - BoxBase; if (atBox && bk < Bx.Length && Bx[bk].IsEmpty && BoxStore.Fits(Bx, BoxStore.Cover(Bx, BCols), carried, bk, BCols)) { Bx[bk] = carried; back = true; } }   // (back into the box it came from)
                else if (carriedFrom >= BeltBase) { var belt = Belt; if (belt != null && carriedFrom - BeltBase < belt.Length && belt[carriedFrom - BeltBase].IsEmpty) { belt[carriedFrom - BeltBase] = carried; back = true; } }
                else if (carriedFrom >= CraftBase) { ref var c = ref craft[carriedFrom - CraftBase]; if (c.IsEmpty && (!atFire || Campfires.Fits(craft, Campfires.Cover(craft), carried, carriedFrom - CraftBase))) { c = carried; back = true; } }   // (a campfire's 3 x 3: only where it still fits)
                else if (carriedFrom >= GearBase) { ref var w = ref gear[carriedFrom - GearBase]; if (w.IsEmpty && carried.count <= GearMax((Gear)(carriedFrom - GearBase), carried)) { w = carried; back = true; } }
                else if (carriedFrom >= 0 && carriedFrom < slots.Length && (InPack(carriedFrom) && ShapeOf(carried) != null ? FitsAt(carried, carriedFrom) : Free(carriedFrom)))
                { PutAt(carriedFrom, carried); back = true; }
                if (!back)
                {
                    // put away (the making grid too, if the pack's full); what fits nowhere is let go in front of you
                    int rest = StowHere(carried);
                    if (rest > 0) { DroppedItems.Throw(carried.With(rest), Eye); Note("no room for it: it's dropped"); }
                }
            }
            carried = default; carriedFrom = -1;
            CloseTable();   // (away from the crafting table: its own places put away - 2026-10-27)
            CloseBox();     // (and from a Crude Box: what's in it stays in it - 2026-11-07)
            CloseFurnace(); // (and from a Crude Furnace - it goes on burning)
            // (what's on the making grid stays there: it keeps things, as the pack does)
            IsOpen = false;
            closedFrame = Time.frameCount;
            hovered = -1; hoverArrow = 0; hoverTopArrow = 0; hoverScroll = 0; hoverReset = false;
            if (relock) closedAt = Time.unscaledTime;   // (they slide away; shut for a menu, they just go)
            if (relock && !MainMenu.IsOpen) { PlayerController.SetCursorLocked(true); relockUntil = Time.frameCount + 10; }
        }
        // Shut with Esc, the mouse was left loose (2026-11-23 15:19, user: "when i hir esc to exit invintory and talbes ect the courser is
        // loose and its jaring"): Unity's editor frees the mouse itself on Esc, after the tablets had locked it again. So for a few frames
        // after they shut, if it's come loose, it's locked again (unless a menu has opened meanwhile).
        int relockUntil = -1;
        void KeepRelocked()
        {
            if (Time.frameCount > relockUntil || IsOpen || MainMenu.IsOpen || PlayerRemains.Busy) return;
            if (Cursor.lockState != CursorLockMode.Locked) PlayerController.SetCursorLocked(true);
        }

        /// <summary>F: what's in the right hand (the hotbar slot chosen) and the left-hand slot change places.
        /// The left hand holds only what fits it: one torch, or a whole stack of blocks (2026-10-25).</summary>
        public void SwapHands()
        {
            ref var left = ref gear[(int)Gear.LeftHand];
            ref var right = ref SelectedSlot;
            if (!right.IsEmpty && !Fits(Gear.LeftHand, right)) { Note("that can't be held in the left hand"); return; }
            if (right.IsEmpty) { right = left; left = default; return; }
            if (right.kind == ItemKind.Block)
            {
                // blocks: the whole stack goes over (the same blocks: as many as fit join the left hand's)
                if (right.Same(left)) { int n = Mathf.Min(right.count, left.Max - left.count); left.count += n; right.count -= n; if (right.count <= 0) right = default; return; }
                var t = right; right = left; left = t;
                return;
            }
            if (left.IsEmpty) { left = right.With(1); if (--right.count <= 0) right = default; return; }
            if (right.count == 1) { var t = right; right = left; left = t; return; }
            if (right.Same(left)) return;
            // a stack in the right hand: one of it into the left, the left's into the pack
            var was = left;
            if (StowHere(was) > 0) { Note("your pack is full"); return; }
            left = right.With(1);
            if (--right.count <= 0) right = default;
        }

        void TurnTop(int by)
        {
            int was = topPage;
            topPage = Mathf.Clamp(topPage + by, 0, TopPages - 1);
            if (topPage != was) topTurn.Start(was, topPage);
            hovered = -1;
        }

        // A page turning over like the side of a cube: the page that was rolls away to one side as
        // the next comes round from the other (only drawn so - what's there changes at once).
        struct PageTurn
        {
            public int from, to;   // (from: -1 when not turning)
            public float at;
            public const float Seconds = 0.35f;
            public void Start(int was, int now) { from = was; to = now; at = Time.unscaledTime; }
            /// <summary>How far round it's turned (0 - 1, eased), or -1 once it's done.</summary>
            public float Amount
            {
                get
                {
                    if (from < 0) return -1f;
                    float k = (Time.unscaledTime - at) / Seconds;
                    if (k >= 1f) { from = -1; return -1f; }
                    return k * k * (3f - 2f * k);
                }
            }
        }
        PageTurn packTurn, topTurn;

        // ---- making (2026-10-26, user: "crafting: let's make a large stick make 2 medium sticks and a medium stick make 2 small
        // sticks"): what the grid makes, worked out from what's on it - one thing alone on the grid, any of its places:
        //   a Large Stick -> 2 Medium Sticks;  a Medium Stick -> 2 Small Sticks;
        //   and two things: a Large Rock and a Large Flint -> 3 Medium Flints, a Large Rock and a Medium Flint -> 3 Small
        //   Flints (the rock kept, both times); two Large Rocks -> 4 Medium Rocks (one kept); a Large Rock and a Medium Rock
        //   -> 4 Small Rocks (the large one kept).
        // (from: the grid place it's made from - one is used up each time - or -1 when nothing's made)
        // (what's made from: a cell, or FromAll - one of each thing on the grid)
        const int FromAll = 1000;
        // (the grid place of a tool the last thing Made uses but keeps - the flint axe splitting a log - or -1: UseUp wears it)
        int madeTool = -1;
        // (the grid place of a Large Flint or Large Rock the last thing Made works with and keeps, or -1: UseUp wears it - 2026-10-26)
        int madeKept = -1;
        // (a second one kept and worn alongside it - the two large rocks grinding Bone Meal, 2026-10-30 03:06 - or -1)
        int madeKept2 = -1;
        // (the grid place of a Rot Iron Chisel the last thing Made cut with and keeps, or -1: UseUp wears it - Durability.WearChisel, 2026-11-18)
        int madeChisel = -1;
        // (the grid place of something the last thing Made keeps as it is, unworn - the stick spun for a Burning Plank - or -1, 2026-10-27 23:58)
        int madeSpare = -1;
        // (the grid place of a Sewing Kit the last thing Made sewed with, and how much Short String it draws off it - UseUp takes it - 2026-11-15, Sewing)
        int madeKit = -1, kitDraw = 0;
        static BlockType BlockById(string id)
        {
            var w = BlockWorld.Instance;
            return w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.id == id) : null;
        }

        // what the Stone Anvil's grid makes (2026-11-18 20:12): its own recipes, apart from a table's - none yet (metal work to come)
        ItemStack AnvilMade(out int from)
        {
            from = -1;
            return default;
        }

        ItemStack Made(out int from)
        {
            from = -1;
            madeTool = -1;
            madeKept = -1; madeKept2 = -1; madeChisel = -1;
            madeKit = -1; kitDraw = 0;
            if (atFire) { madeSpare = -1; return default; }   // (a campfire's menu makes nothing - its places are things to burn)
            if (atAnvil) { madeSpare = -1; return AnvilMade(out from); }   // (a Stone Anvil: only its own recipes - 2026-11-18)
            madeSpare = -1;
            int n = 0, first = -1, second = -1;
            for (int k = 0; k < CraftMax; k++)
                if (!craft[k].IsEmpty) { onCells[n] = k; n++; if (first < 0) first = k; else second = k; }   // (all nine: away from a table only the 2 x 2's can have anything)
            var on = onCells;
            for (int k = 0; k < n; k++) if (Skewer.Loaded(craft[on[k]]) && !(n == 2 && Skewer.CanCarry(craft[on[k]]) && Skewer.Takes(craft[on[1 - k]]))) return default;   // (nothing is made from a stick with meat on it - 2026-10-30 00:47, Skewer - but another piece pushed on behind, up to three: 2026-10-31)
            // the Stone Anvil (2026-11-18 21:14, user: "Lets change the recipe to a block of stone and a hammer and chisel" - seven cobblestone in
            // an I at a table till then): a block of Stone (cut out whole with the hammer and chisel since 21:26 - BlockInteractor; Cobblestone
            // did for it the 12 minutes before), the Stone Hammer and a Rot Iron Chisel, anywhere on any grid - the stone carved into the anvil,
            // the hammer and the chisel kept, each worn by 1
            if (n == 3)
            {
                int st = -1, hm = -1, ch = -1;
                for (int k = 0; k < n; k++)
                {
                    var s3 = craft[on[k]];
                    if (s3.kind == ItemKind.Block && s3.block != null && s3.block.Upright.id == "stone" && st < 0) st = on[k];
                    else if (s3.kind == ItemKind.StoneHammer && hm < 0) hm = on[k];
                    else if (s3.kind == ItemKind.RotIronChisel && ch < 0) ch = on[k];
                }
                if (st >= 0 && hm >= 0 && ch >= 0)
                {
                    var an = BlockById("stone_anvil");
                    if (an != null) { from = st; madeTool = hm; madeChisel = ch; return ItemStack.OfBlock(an, 1); }
                }
            }
            // a thing pressed into a Clay Slab, in two cells: an Unfired Mold of it - the slab used, the thing kept (IngotMoldModel - 2026-11-16 21:21, user: "ok lets redo how molds for metel work lets use the clay slab and press things in to it then bake the mfor the molds"; on the grid, the thing kept;
            // then 21:38, "lets keep it symple lets do ingots plates and sticks": a Crude Metal Bar, an iron scrap plate or a stick, nothing else)
            // the pipe mold (2026-11-23 00:56, user: "let just make it 2 large clay stick and a caly slab"): two Large Clay Sticks and a Clay Slab, in any three cells - one Unfired Pipe Mold, standing on end; all
            // three used (a large stick - kept - a Large Clay Stick and a Clay Slab 00:51 - 00:56; a fired Clay Stick Mold and a Large Clay Stick 2026-11-22 21:22 - 2026-11-23 00:51)
            if (n == 3)
            {
                int pslab = -1, pcores = 0;
                for (int k = 0; k < 3; k++)
                {
                    var c = craft[on[k]];
                    if (c.kind == ItemKind.Block && c.block != null && c.block.Upright.id == "clay_slab") pslab = on[k];
                    else if (c.kind == ItemKind.ClayStick) pcores++;
                }
                if (pslab >= 0 && pcores == 2) { from = FromAll; var pm = ItemStack.Of(ItemKind.UnfiredIngotMold, 1); pm.life = (ushort)IngotMoldModel.Pipe; return pm; }
                // (two Medium Clay Sticks and a slab a Medium Pipe Mold, two Small a Short one - 2026-11-25 21:18, user: "Ok let make medium and short pipe varints to go with the long pipe" - chose: both, their own molds and cut from the long one)
                int pmed = 0, psm = 0;
                for (int k = 0; k < 3; k++) { var c = craft[on[k]]; if (c.kind == ItemKind.ClayStickMedium) pmed++; else if (c.kind == ItemKind.ClayStickSmall) psm++; }
                if (pslab >= 0 && (pmed == 2 || psm == 2)) { from = FromAll; var pm = ItemStack.Of(ItemKind.UnfiredIngotMold, 1); pm.life = (ushort)(pmed == 2 ? IngotMoldModel.PipeMedium : IngotMoldModel.PipeShort); return pm; }
            }
            if (n == 2)
            {
                int pslab = -1, pthing = -1;
                for (int k = 0; k < 2; k++)
                {
                    var c = craft[on[k]];
                    if (c.kind == ItemKind.Block && c.block != null && c.block.Upright.id == "clay_slab") pslab = on[k]; else pthing = on[k];
                }
                if (pslab >= 0 && pthing >= 0 && IngotMoldModel.CanPress(craft[pthing])) { from = FromAll; madeSpare = pthing; return IngotMoldModel.PressedFrom(craft[pthing]); }
            }
            // the Crude Spool and the Sewing Kit (2026-11-15, user: "ok lets make a needle and spool to fill with string for crafting" - Sewing):
            // the spool a small stick and two Crude Plank Squares (00:56, user: "ok lets change the spool recipe to a small stick and 2 half planks";
            // till then cut from a Crude Short Stick with the Flint Knife and wound with a Short String), cut with the Flint Knife - kept, worn by 1
            // (17:44, user: "Ok lets add a knife to the spool recipe and have it be a empty spool made with a model"); a spool and a needle made a kit; a spool or kit wound with more string; the kit sewing the crude fiber cloth in place of the Short String - kept,
            // its string drawn off
            {
                int nKnife = 0, knife = -1, nSquare = 0, nBirchSquare = 0, nStick = 0, nStr = 0, nNeedle = 0, nSpool = 0, nKit = 0, nFab = 0, str = -1, needle = -1, spool = -1, kit = -1;
                for (int k = 0; k < n; k++)
                {
                    var c = craft[on[k]];
                    if (c.kind == ItemKind.FlintKnife) { nKnife++; knife = on[k]; }
                    else if (Sewing.SpoolSquare(c.kind)) { nSquare++; if (c.kind == ItemKind.CrudeBirchSquare) nBirchSquare++; }
                    else if (Sewing.SpoolStick(c)) nStick++;
                    else if (Sewing.StringOf(c.kind) > 0) { nStr++; str = on[k]; }
                    else if (Sewing.IsNeedle(c.kind)) { nNeedle++; needle = on[k]; }
                    else if (Sewing.IsSpool(c.kind)) { nSpool++; spool = on[k]; }
                    else if (Sewing.IsKit(c.kind)) { nKit++; kit = on[k]; }
                    else if (c.kind == ItemKind.WovenFabric) nFab++;
                }
                if (n == 4 && nKnife == 1 && nSquare == 2 && nStick == 1) { from = FromAll; madeSpare = knife; madeTool = knife; return Sewing.NewSpool(nBirchSquare == 2); }   // (two birch squares: a birch one; the knife kept, worn by 1)
                if (n == 2 && nSpool == 1 && nNeedle == 1) { from = FromAll; return Sewing.KitFrom(craft[spool], craft[needle]); }
                if (n == 2 && nSpool + nKit == 1 && nStr == 1)
                {
                    var wound = Sewing.Wound(craft[spool >= 0 ? spool : kit], craft[str].kind);
                    if (wound.IsEmpty) return default;   // (it won't hold that much)
                    from = FromAll; return wound;
                }
                // the crude fiber cloth: only the Sewing Kit and Crude Fiber Fabric, laid out on a crafting table's 3 x 3 (Sewing.Sews - 2026-11-16
                // 20:56, user: "ok lets redo the crude fiber armor to use the 3x3 crafting table and only the sewing kit and crude fiber fabrics";
                // till then any few fabric with the kit or a Short String, anywhere)
                if (nKit == 1 && nFab == n - 1 && AtTable)
                {
                    if (!Sewing.Sews(Sewing.Pattern(craft), out var sewn, out int draw) || Sewing.Held(craft[kit]) < draw) return default;
                    from = FromAll; madeSpare = kit; madeKit = kit; kitDraw = draw; return sewn;
                }
            }
            // (the Short Rope was four rope fiber here, one in each cell, till 2026-10-26 15:06 - now two, in the two-things case below)
            // a Crude Box (2026-11-07, user: "Lets make a box to put stuff in"; 16:41: "Lets make it need a crafting table to be made include sticks
            // as well"): at a crafting table only, all nine places - four Crude Planks (either wood) for its sides, four medium sticks (fallen or
            // crude, either wood) for its corner posts and a Rope to lash them - since 2026-11-08 03:08 laid out so: the Rope in the middle, the
            // sticks in the corners, the planks on the four sides between (16:43, user: "Lets make it rope instead of fiber" - a Rope Fiber till then)
            // - all used up. (Till 16:41: three planks and a fiber on any grid.)
            // a Crude Furnace (2026-11-07, user: "Lets make a furnace from clay stone and gravel"; chose: at a crafting table, of rocks): all nine
            // places - three Clay Lumps, five rocks (any size, any stone) and a Gravel block - all used up - since 2026-11-10 20:45 laid out so (the
            // user's edit in the Recipe Book): clay in the top corners and the middle, rocks in the other two top-row-and-sides places and the bottom
            // corners, the gravel bottom middle. (Till then four clay, four rocks and the gravel, where each lay didn't matter.)
            // the Clay Crucible (2026-11-08 18:43, user: "Lets make a crucibal out of clay"; chose: shaped then fired; small metal goes in it and it is put in the furnace to melt it; five clay in a U and one in the top middle): at a crafting table, six Clay
            // Lumps - one in each place of the 3 x 3's left and right sides' lower two and its bottom row (the U) and one in its top middle,
            // the rest empty - make an Unfired Clay Crucible, all used up; fired in a furnace's 2 x 2 it becomes a Clay Crucible (PitWork)
            // the Crude Fiber Tunic (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth): at a crafting table, four Crude Fiber Fabric and a Short String, anywhere - all used up
            if (n == 5 && AtTable)
            {
                int tcloth = 0, tstr = 0;
                for (int k = 0; k < 5; k++) { var kk = craft[on[k]].kind; if (kk == ItemKind.WovenFabric) tcloth++; else if (kk == ItemKind.ShortString) tstr++; }
                // (its fabric and Short String no longer make it: the Sewing Kit sews it - 2026-11-16 20:56)
            }
            // crude wooden plate armour (2026-11-14 01:12, user: "lets make Crude' wooden plate armor in light medium and heavy" - CrudePlate; chose crude planks and string): crude planks (either wood, mixed) and one string, anywhere - the
            // string the weight (a Short String light, a String medium, a Long String heavy), the planks the piece (1 two gauntlets, 2 two boots, 3 a helmet,
            // 4 two pauldrons, 5 leg plates, 6 a chestplate - four or more on a table's 3 x 3) - all used up
            if (n >= 2 && n <= 9)   // (to 8 since 02:51: the medium leg plates' five planks and three ropes; to 9 since 13:13, the heavy gauntlets' seven planks and two)
            {
                int wp = 0, wb = 0, ws = 0, wr = 0, wR = 0, wL = 0, wm = 0, wc = 0; bool wother = false; var wstr = ItemKind.Empty;   // (wL: Long Crude Rope - the medium chest's since 17:43; wm: Crude Plank Leg Plates, the heavy ones' base since 18:31)
                for (int k = 0; k < n; k++)
                {
                    var kk = craft[on[k]].kind;
                    if (kk == ItemKind.CrudePlank || kk == ItemKind.CrudeBirchPlank) { wp++; if (kk == ItemKind.CrudeBirchPlank) wb++; }
                    else if (CrudePlate.IsString(kk)) { ws++; wstr = kk; }
                    else if (kk == ItemKind.ShortRope) wr++;
                    else if (kk == ItemKind.Rope) wR++;
                    else if (kk == ItemKind.LongRope) wL++;
                    else if (kk == CrudePlate.Kind(CrudePlate.Piece.LegPlates, CrudePlate.Weight.Medium)) wm++;
                    else if (kk == CrudePlate.Kind(CrudePlate.Piece.Chestplate, CrudePlate.Weight.Medium)) wc++;   // (the heavy chest's base - 18:41)
                    else wother = true;
                }
                // the light helmet is a board mask (2026-11-14 01:48, user: "lets make a mask from a board and roape"): one crude plank and one Short Rope
                if (!wother && n == 2 && wp == 1 && wr == 1 && wR == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Helmet, CrudePlate.Weight.Light), 1, wb * 2 > wp); }
                // the light chest is two boards roped together (2026-11-14 01:56, user: "ok for the chest lets make a set of 2 planks roped together on the chest"): two crude planks and two Short Ropes
                // (three boards since 02:12, user: "add a third plank to the chest": three crude planks and two Short Ropes - on a table's 3 x 3)
                if (!wother && n == 6 && wp == 4 && wr == 2 && wR == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Chestplate, CrudePlate.Weight.Light), 1, wb * 2 > wp); }   // (four planks since 2026-11-14 16:17 - the back plank; three before)
                // the light shoulders are half boards roped on (2026-11-14 02:00, user: "for the lighs shoulders lets just have them ne half planks and rope on the shoulders"): one crude plank (cut in two) and two Short Ropes make the pair
                // the light gauntlets are half boards on the upper arm and forearm (2026-11-14 02:04, user: "for the light gauntlets lets make it 2 half planks and rope one on the upper arm and one on the lower arm"): two crude planks (four halves) and a Crude Rope make the pair
                // the light leg plates are half boards on the thighs and shins (2026-11-14 02:07, user: "lets do the same as the pants"): two crude planks and two Crude Ropes
                // the light boots are half board soles roped on (2026-11-14 02:15, user: "ok lets make the boots half plank and rope"): one crude plank (cut in two) and a Crude Rope make the pair
                // the medium helmet is three planks roped into a helmet (2026-11-14 02:36, user: "ok lets make a medium wood helmet out of 3 planks"): three crude planks and a Crude Rope
                // the medium chest is five planks edge to edge (2026-11-14 02:40, user: "ok for the chest lets have 5 planks tight together on the chest and lower section"): five crude planks and two Crude Ropes, on a table's 3 x 3
                // the medium gauntlets are two whole planks an arm (2026-11-14 02:45, user: "ok for the arms lets do 2 planks"): four crude planks and two Crude Ropes make the pair, on a table's 3 x 3
                // the medium pauldrons are two half planks a shoulder, on top and in front (2026-11-14 02:48, user: "ok for the shoulders lets have 2 half planks one on top and one on front"): two crude planks (four halves), a Crude Rope and a Short Rope make the pair (two planks and two Crude Ropes are the light leg plates)
                // the medium leg plates are five planks (2026-11-14 02:51, user: "lets make the legs out of 5 planks"): five crude planks and three Crude Ropes, on a table's 3 x 3
                // the medium boots are four planks a foot (2026-11-14 02:55, user: "ok lets make foot armor out of 4 plankes"): four crude planks, a Crude Rope and a Short Rope make the pair, on a table's 3 x 3 (four planks and two Crude Ropes are the medium gauntlets)
                if (!wother && n == 9 && wp == 7 && wR == 1 && wr == 1) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Boot, CrudePlate.Weight.Heavy), 2, wb * 2 > wp); }   // (the heavy boots: 7 planks, a Crude Rope and a Short Rope make two - the medium's and three half planks more each - 2026-11-14 18:23)
                if (!wother && n == 6 && wp == 4 && wR == 1 && wr == 1) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Boot, CrudePlate.Weight.Medium), 2, wb * 2 > wp); }
                // (the heavy leg plates, 2026-11-14 18:31, user: "Ok for heavh pants lets add planks around the lower leg": a pair of Crude Plank Leg Plates, six planks
                //  for round the shins and a Crude Rope - all of it would never fit the 3 x 3 from planks)
                // (the heavy chest, 2026-11-14 18:41, user: "Ok for the chest lest have add planks on top of the chest linking to ones on the back": a Crude Plank
                //  Chestplate and the two planks for over the top - the medium's eight and a Long Crude Rope fill the 3 x 3 already)
                if (!wother && n == 7 && wc == 1 && wp == 6 && wR == 0 && wr == 0 && wL == 0 && wm == 0) {   // (six planks since 18:48 - the plank across the back; five from 18:45 - the chin plank and the mid section's sides; two before)
                    from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Chestplate, CrudePlate.Weight.Heavy), 1, wb * 2 > wp); }
                if (!wother && n == 8 && wm == 1 && wp == 6 && wR == 1 && wr == 0 && wL == 0 && wc == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.LegPlates, CrudePlate.Weight.Heavy), 1, wb * 2 > wp); }
                if (!wother && n == 9 && wp == 7 && wL == 1 && wR == 1 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.LegPlates, CrudePlate.Weight.Medium), 1, wb * 2 > wp); }   // (seven planks, a Long Crude Rope and a Crude Rope since 2026-11-14 18:27 - the thigh side planks; eight planks and a Long Crude Rope is the medium chest's. Six planks and three Crude Rope from 17:34, five before)
                if (!wother && n == 4 && wp == 2 && wR == 1 && wr == 1) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Pauldron, CrudePlate.Weight.Medium), 2, wb * 2 > wp); }
                if (!wother && n == 6 && wp == 4 && wR == 2 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Gauntlet, CrudePlate.Weight.Medium), 2, wb * 2 > wp); }
                if (!wother && n == 9 && wp == 8 && wL == 1 && wR == 0 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Chestplate, CrudePlate.Weight.Medium), 1, wb * 2 > wp); }   // (eight planks and a Long Crude Rope since 2026-11-14 17:43 - the three back planks; five planks and two Crude Rope before, but eight and two would not fit the 3 x 3)
                // the heavy helmet is the medium helm and two planks more, a brow and a face (2026-11-14 12:51, user: "ok now lets work on heavy by adding to the medium helm with 2 more planks one on the front and one on the face"): five crude planks and a Crude Rope, on a table's 3 x 3
                if (!wother && n == 6 && wp == 5 && wR == 1 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Helmet, CrudePlate.Weight.Heavy), 1, wb * 2 > wp); }
                if (!wother && n == 9 && wp == 7 && wR == 2 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Gauntlet, CrudePlate.Weight.Heavy), 2, wb * 2 > wp); }   // (the heavy gauntlets: 7 planks and 2 Crude Rope make two - three planks and a half each - 2026-11-14 13:13)
                if (!wother && n == 5 && wp == 3 && wR == 2 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Pauldron, CrudePlate.Weight.Heavy), 2, wb * 2 > wp); }   // (the heavy pauldrons: 3 planks and 2 Crude Rope make two, three half planks each - 2026-11-14 13:07)
                if (!wother && n == 4 && wp == 3 && wR == 1 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Helmet, CrudePlate.Weight.Medium), 1, wb * 2 > wp); }
                if (!wother && n == 2 && wp == 1 && wR == 1 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Boot, CrudePlate.Weight.Light), 2, wb * 2 > wp); }
                if (!wother && n == 6 && wp == 3 && wR == 3 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.LegPlates, CrudePlate.Weight.Light), 1, wb * 2 > wp); }   // (three planks and three ropes since 2026-11-14 17:34 - the seat plank and the rope round the hips; two and two before)
                if (!wother && n == 3 && wp == 2 && wR == 1 && wr == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Gauntlet, CrudePlate.Weight.Light), 2, wb * 2 > wp); }
                if (!wother && n == 3 && wp == 1 && wr == 2 && wR == 0) { from = FromAll; return CrudePlate.Of(CrudePlate.Kind(CrudePlate.Piece.Pauldron, CrudePlate.Weight.Light), 2, wb * 2 > wp); }
                int wpiece = !wother && ws == 1 && wr == 0 && wR == 0 ? CrudePlate.PieceForPlanks(wp) : -1;
                if ((wpiece == (int)CrudePlate.Piece.Helmet || wpiece == (int)CrudePlate.Piece.Chestplate || wpiece == (int)CrudePlate.Piece.Pauldron || wpiece == (int)CrudePlate.Piece.Gauntlet || wpiece == (int)CrudePlate.Piece.LegPlates || wpiece == (int)CrudePlate.Piece.Boot) && CrudePlate.WeightForString(wstr) == CrudePlate.Weight.Light) wpiece = -1;   // (the mask, the light chest and shoulders not from planks and a short string any more)
                if (wpiece >= 0 && wp == n - 1)
                {
                    var wpc = (CrudePlate.Piece)wpiece;
                    if (CrudePlate.Boarded(CrudePlate.Kind(wpc, CrudePlate.WeightForString(wstr)))) wpiece = -1;   // (the boarded pieces have their own recipes)
                }
                if (wpiece >= 0 && wp == n - 1)
                {
                    var wpc = (CrudePlate.Piece)wpiece;
                    from = FromAll; return CrudePlate.Of(CrudePlate.Kind(wpc, CrudePlate.WeightForString(wstr)), CrudePlate.Makes(wpc), wb * 2 > wp);
                }
            }
            if (n == 6 && AtTable)
            {
                bool cup = true;
                foreach (int k in new[] { 1, 3, 5, 6, 7, 8 }) if (craft[k].kind != ItemKind.MediumClayLump) cup = false;   // (Medium Clay Lumps since 2026-11-18 15:22, user: "Lets update the crucible recipe"; chose: same shape, medium lumps - Large till then)
                if (cup) { from = FromAll; return ItemStack.Of(ItemKind.UnfiredCrucible, 1); }
                // the Clay Ingot Mold (2026-11-11 01:49, user: "lets make clay molds for ingots"; chose: shaped then fired, as the crucible; two bars at
                // a time): six Clay Lumps in a slab - the 3 x 3's middle and bottom rows, the top row empty - make an Unfired Ingot Mold, all used up;
                // fired in a furnace it becomes a Clay Ingot Mold (FurnaceStore.Result)
                bool slab = true;
                for (int k = 3; k < 9; k++) if (craft[k].kind != ItemKind.ClayLump) slab = false;
                // (no longer: molds are pressed into a Clay Slab since 2026-11-16 21:21 - see the top of Made)
            }
            // (...and small metal put in it on the grid, 18:43 - since 2026-11-08 20:30, user: "Lets have it so u can place them on the ground and
            // give them a 3x3 invintory", metal goes into a placed crucible's own 3 x 3 instead: Crucibles. Left off, not deleted.)
            if (false && n >= 2)
            {
                int cru = -1, smalls = 0; bool other = false;
                for (int k = 0; k < n; k++)
                {
                    var c9 = craft[on[k]];
                    if (c9.kind == ItemKind.ClayCrucible && cru < 0) cru = on[k];
                    else if (PitWork.IsSmallMetal(c9)) smalls++;
                    else other = true;
                }
                if (cru >= 0 && !other && smalls > 0 && CrucibleModel.Pieces(craft[cru]) + smalls <= CrucibleModel.Holds)
                {
                    var c = craft[cru].With(1); c.uses = (byte)(CrucibleModel.Pieces(craft[cru]) + smalls);
                    from = FromAll; return c;
                }
            }
            if (n == 9 && AtTable)
            {
                // clay rock clay / rock clay rock / rock gravel rock
                int cl = 0, rk = 0, gv = 0;
                for (int k = 0; k < 9; k++)
                {
                    var s9 = craft[k];
                    if (k == 0 || k == 2 || k == 4) { if (s9.kind == ItemKind.ClayLump) cl++; }
                    else if (k == 7) { if (s9.kind == ItemKind.Block && s9.block != null && s9.block.id == "gravel") gv++; }
                    else if (s9.kind == ItemKind.Block && s9.block != null && s9.block.lying == LyingShape.Rocks) rk++;
                }
                if (cl == 3 && rk == 5 && gv == 1)
                {
                    var fu = BlockById(FurnaceStore.Id);
                    if (fu != null) { from = FromAll; return ItemStack.OfBlock(fu, 1); }
                }
            }
            if (n == 9 && AtTable)
            {
                // laid out since 2026-11-08 03:08 (user: "lets change the chest crafting recipe rope middle stick corners and planke fill the rest" -
                // where each lay didn't matter till then): the Rope in the middle place, a medium stick in each corner, a plank on each side between
                int pl = 0, bpl = 0, st = 0, fb = 0;   // (the planks all of one wood: the box of that wood - 18:04)
                for (int k = 0; k < 9; k++)
                {
                    var kk = craft[k].kind;
                    bool corner = k == 0 || k == 2 || k == 6 || k == 8, middle = k == 4;
                    if (middle) { if (kk == ItemKind.Rope) fb++; }
                    else if (corner) { if (kk == ItemKind.Stick || kk == ItemKind.CrudeMediumStick || kk == ItemKind.CrudeBirchMediumStick) st++; }
                    else if (kk == ItemKind.CrudePlank) pl++;
                    else if (kk == ItemKind.CrudeBirchPlank) bpl++;
                }
                if (pl + bpl == 4 && st == 4 && fb == 1)   // (planks of both woods: the mixed box - 2026-11-07, user: "Lets do a mixed box and mixed crafting table")
                {
                    var bx = BlockById(pl == 4 ? BoxStore.Id : bpl == 4 ? BoxStore.BirchId : BoxStore.MixedId);
                    if (bx != null) { from = FromAll; return ItemStack.OfBlock(bx, 1); }
                }
                // a crude door (2026-11-27 21:05, user: "Lets make doors"; chose: Crude Planks at the table): six planks in the left and middle columns,
                // the right a medium stick, a Crude Rope, a medium stick - the hinges' lashing. All pine a Crude Door, all birch a Crude Birch Door, both
                // woods a Crude Mixed Door; all nine used up
                //   plank plank stick
                //   plank plank ROPE
                //   plank plank stick
                int dpl = 0, dbpl = 0, dst = 0, drp = 0;
                for (int k = 0; k < 9; k++)
                {
                    var kk = craft[k].kind;
                    if (k == 5) { if (kk == ItemKind.Rope) drp++; }
                    else if (k == 2 || k == 8) { if (kk == ItemKind.Stick || kk == ItemKind.CrudeMediumStick || kk == ItemKind.CrudeBirchMediumStick) dst++; }
                    else if (kk == ItemKind.CrudePlank) dpl++;
                    else if (kk == ItemKind.CrudeBirchPlank) dbpl++;
                }
                if (dpl + dbpl == 6 && dst == 2 && drp == 1)
                {
                    var dr = BlockById(dpl == 6 ? "crude_door" : dbpl == 6 ? "crude_birch_door" : "crude_mixed_door");
                    if (dr != null) { from = FromAll; return ItemStack.OfBlock(dr, 1); }
                }
            }
            if (n == 4)   // (four things, one in each of four places - anywhere on a table's 3 x 3)
            {
                // four Clay Lumps, in any four cells: a block of clay, as it was dug - all used up (2026-11-16, with its slab and stairs)
                {
                    bool lumps = true;
                    for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.ClayLump) lumps = false;
                    var clayBlock = lumps ? BlockById("clay") : null;
                    if (clayBlock != null) { from = FromAll; return ItemStack.OfBlock(clayBlock, 1); }
                }
                // three Crude Fiber Fabric and a Short String, anywhere: the Crude Fiber Trousers - all used up (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth)
                {
                    int rcloth = 0, rstr = 0;
                    for (int k = 0; k < 4; k++) { var kk = craft[on[k]].kind; if (kk == ItemKind.WovenFabric) rcloth++; else if (kk == ItemKind.ShortString) rstr++; }
                    // (no longer: the Sewing Kit sews them - 2026-11-16 20:56)
                }
                // three Crude Plank Squares (either wood) and a Short Rope, anywhere: a Large Crude Shield - all four used up, its life theirs added
                // up (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs; the Crude Shield, the medium, two squares)
                {
                    int lsq = 0, lrope = 0, llife = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = craft[on[k]];
                        if (c.kind == ItemKind.CrudeSquare || c.kind == ItemKind.CrudeBirchSquare) lsq++; else if (c.kind == ItemKind.ShortRope) lrope++;
                        llife += Durability.Part(c);
                    }
                    if (lsq == 3 && lrope == 1) { from = FromAll; var largeShield = ItemStack.Of(ItemKind.LargeCrudeShield, 1); largeShield.life = (ushort)Mathf.Max(1, llife); return largeShield; }
                }
                // the Spit Roaster and the Smoker Stick (2026-11-02 19:20 - CampfireRigs), four things, one in each of four places, all used up. The
                // Spit Roaster since 20:30 (user: "ok lets make the spit rost 2 medium sharp stick and a long stick and some long string"): two
                // sharpened medium sticks (a fallen Medium Stick or a Crude Medium Stick of either wood, sharpened), a large stick not sharpened (a
                // fallen Large Stick or a Crude Large Stick of either wood) and a Long String; it was two medium sticks, a Crude Large Stick and a
                // Rope Fiber. The Smoker Stick
                // since 2026-11-02 20:08 (user: "ok for the smoker lets make it 2 large sharp sticks and a large regular stick and a long string"):
                // two sharpened large sticks (a fallen Large Stick or a Crude Large Stick of either wood, sharpened - SharpStick), a Large Stick
                // as it fell (not sharpened) and a Long String; it was a Crude Large Stick, two Rope Fiber and a block of leaves
                {
                    // (the spit's string the medium one, String, since 2026-11-02 20:33 - user: "lets make it medium string for the spit fire and camp fire"; it
                    // was a Long String from 20:30)
                    int sharpMed = 0, anyLarge = 0, other = 0, sharpLarge = 0, plainLarge = 0, longString = 0, midString = 0, rest = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var c = craft[on[k]]; var kk = c.kind;
                        bool sharp = SharpStick.Is(c);
                        // (the spit's parts)
                        if (sharp && (kk == ItemKind.Stick || kk == ItemKind.CrudeMediumStick || kk == ItemKind.CrudeBirchMediumStick)) sharpMed++;
                        else if (!sharp && (kk == ItemKind.LargeStick || kk == ItemKind.CrudeStick || kk == ItemKind.CrudeBirchStick)) anyLarge++;
                        else if (kk == ItemKind.String) midString++;
                        else other++;
                        // (the smoker's)
                        if (sharp && (kk == ItemKind.LargeStick || kk == ItemKind.CrudeStick || kk == ItemKind.CrudeBirchStick)) sharpLarge++;
                        else if (!sharp && kk == ItemKind.LargeStick) plainLarge++;
                        else if (kk == ItemKind.LongString) longString++;
                        else rest++;
                    }
                    // (which sticks it's made of, kept in its uses for its model and picture - 2026-11-02 20:36, CampfireRigs.StickKind: the two
                    // sharpened ones in the order they lie on the grid, then the large one)
                    System.Func<ItemKind, byte> rigOf = rigKind =>
                    {
                        int bits = 0, sharpN = 0;
                        for (int k = 0; k < 4; k++)
                        {
                            var c = craft[on[k]]; bool sh = SharpStick.Is(c);
                            bool isLarge = c.kind == ItemKind.LargeStick || c.kind == ItemKind.CrudeStick || c.kind == ItemKind.CrudeBirchStick;
                            bool isMed = c.kind == ItemKind.Stick || c.kind == ItemKind.CrudeMediumStick || c.kind == ItemKind.CrudeBirchMediumStick;
                            if (sh && (rigKind == ItemKind.SpitRoaster ? isMed : isLarge) && sharpN < 2) { bits |= CampfireRigs.KindOfStick(c) << (2 * sharpN); sharpN++; }
                            else if (!sh && isLarge) bits |= CampfireRigs.KindOfStick(c) << 4;   // (a birch stick's bark too - 2026-11-28)
                        }
                        return (byte)bits;
                    };
                    if (other == 0 && sharpMed == 2 && anyLarge == 1 && midString == 1) { from = FromAll; var sp = ItemStack.Of(ItemKind.SpitRoaster, 1); sp.uses = rigOf(ItemKind.SpitRoaster); return sp; }
                    if (rest == 0 && sharpLarge == 2 && plainLarge == 1 && longString == 1) { from = FromAll; var sm = ItemStack.Of(ItemKind.SmokerStick, 1); sm.uses = rigOf(ItemKind.SmokerStick); return sm; }
                }
                // three medium sticks (a fallen Medium Stick, or a Crude Medium Stick of either wood) and a String (a Rope Fiber till 2026-11-02 20:33), one in each of four
                // places: a Campfire - all four used up (2026-10-28 16:28, user: "Lets make a camp fire"; chose sticks and fiber. Only
                // medium sticks since 18:39, user: "make it only craftable using medium sticks and fiber"). It's built of the sticks it was
                // made of: which they were is kept in its uses, two bits a stick (CampfireModel.StickKind), and its model shows them.
                {
                    int cs = 0, cf = 0, made = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var kk = craft[on[k]].kind;
                        if (kk == ItemKind.Stick || kk == ItemKind.CrudeMediumStick || kk == ItemKind.CrudeBirchMediumStick)
                        {
                            if (cs < 3) made |= CampfireModel.StickKind(craft[on[k]]) << (2 * cs);   // (a birch stick's bark too - 2026-11-28)
                            cs++;
                        }
                        else if (kk == ItemKind.String) cf++;   // (a String - the medium one - since 2026-11-02 20:33, user: "lets make it medium string for the spit fire and camp fire"; it was a Rope Fiber)
                    }
                    if (cs == 3 && cf == 1) { from = FromAll; var fire = ItemStack.Of(ItemKind.Campfire, 1); fire.uses = (byte)made; return fire; }
                }
                // four Medium Rocks of one stone, one in each of four places: set together into a block of that stone's cobblestone - all four used
                // up (2026-10-31 22:59, user: "Lets add coble stone for all the rocks made from 4 medium rocks"): the grey rocks Cobblestone, Old
                // Stone's Old Stone Cobblestone, Hollowstone's Hollowstone Cobblestone
                {
                    bool rocks = true; string fam = null;
                    for (int k = 0; k < 4 && rocks; k++)
                    {
                        var r = craft[on[k]];
                        if (!IsLying(r, LyingShape.Rocks, 1)) { rocks = false; break; }
                        string f = ItemIconArt.RockFamily(r.block);
                        if (fam == null) fam = f; else if (f != fam) rocks = false;
                    }
                    if (rocks)
                    {
                        var cb = BlockById(fam == "old" ? "old_cobblestone" : fam == "hollow" ? "hollow_cobblestone" : fam == "sand" ? "sandstone" : "cobblestone");   // (four sandstone rocks set back into Sandstone - 2026-11-29)
                        if (cb != null) { from = FromAll; return ItemStack.OfBlock(cb, 1); }
                    }
                }
                // two Crude Planks (of one wood) and two Crude Large Sticks (either wood), one in each of four places: a crude crafting
                // table of the planks' wood - all four used up (2026-10-27, user: "lets make a crafting table"; chose 2 crude planks and 2 large crude sticks)
                {
                    int pl = 0, bpl = 0, st = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        var kk = craft[on[k]].kind;
                        if (kk == ItemKind.CrudePlank) pl++;
                        else if (kk == ItemKind.CrudeBirchPlank) bpl++;
                        else if (kk == ItemKind.CrudeStick || kk == ItemKind.CrudeBirchStick) st++;
                    }
                    if (st == 2 && pl + bpl == 2)   // (a plank of each wood: the mixed table - 2026-11-07, user: "Lets do a mixed box and mixed crafting table")
                    {
                        var tb = BlockById(pl == 2 ? "crude_table" : bpl == 2 ? "crude_birch_table" : "crude_mixed_table");
                        if (tb != null) { from = FromAll; return ItemStack.OfBlock(tb, 1); }
                    }
                }
                // four crude planks, one in each cell, laid into a Crude Planks block (2026-10-26 18:58, user: "now let's make it so
                // four planks make one block"; chose a new block - and the birch planks their own); one plank from each used
                foreach (var (plank, blockId) in new[] { (ItemKind.CrudePlank, "crude_planks"), (ItemKind.CrudeBirchPlank, "crude_birch_planks") })
                {
                    bool allPlank = true;
                    for (int k = 0; k < 4; k++) if (craft[on[k]].kind != plank) allPlank = false;
                    if (!allPlank) continue;
                    var w = BlockWorld.Instance;
                    var pb = w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.id == blockId) : null;
                    if (pb != null) { from = FromAll; return ItemStack.OfBlock(pb, 1); }
                }
                // two Woven Fiber Fabric, a String and a Large Stick, one in each cell (anywhere): a Backpack - the cloth sewn into a bag,
                // the stick split for its frame, the string to tie it; all four used up (2026-10-26 22:47, user: "let's make a backpack out
                // of 2 fiber, string and a large stick"; chose 2 Woven Fiber Fabric, replacing the test backpack)
                {
                    int cloth = 0, str = 0, stick = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        if (craft[on[k]].kind == ItemKind.WovenFabric) cloth++;
                        else if (craft[on[k]].kind == ItemKind.String) str++;
                        else if (craft[on[k]].kind == ItemKind.LargeStick) stick++;
                    }
                    if (cloth == 2 && str == 1 && stick == 1) { from = FromAll; return ItemStack.Of(ItemKind.Backpack, 1); }
                }
                // four rope fiber, one in each cell, woven into a Woven Fiber Fabric - one fiber from each used (2026-10-26 15:09,
                // user: "lets do a new item a Woven Fiber Fabric"; chose 4 Rope Fiber, one in each cell - where the Short Rope's
                // recipe was, before it went to two fiber)
                bool allFiber = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.RopeFiber) allFiber = false;
                if (allFiber) { from = FromAll; return ItemStack.Of(ItemKind.WovenFabric, 1); }
                // and four Spider Silk so, Crude Silk Fabric (2026-11-08 03:13, user: "and make crude silk fabric as well" - SilkCord)
                bool allSilk = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.SpiderSilk) allSilk = false;
                if (allSilk) { from = FromAll; return SilkCord.Of(ItemKind.WovenFabric, 1); }
                // four short strings, one in each cell, a String - one from each used (2026-10-26 20:54, user: "now let's do string,
                // which is 4 Short String")
                bool allString = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.ShortString) allString = false;
                if (allString && SilkCord.AllAlike(craft, on, 4)) { from = FromAll; return SilkCord.Like(craft[on[0]], ItemKind.String, 1); }   // (silk ones into silk - mixed, nothing: 2026-11-07 21:26)
                // and four strings, one in each cell, a Long String (2026-10-26 20:57, user: "now let's make long string, which is 4 string")
                bool allStrings = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.String) allStrings = false;
                if (allStrings && SilkCord.AllAlike(craft, on, 4)) { from = FromAll; return SilkCord.Like(craft[on[0]], ItemKind.LongString, 1); }
                // and four short ropes, one in each cell, a Rope (2026-10-26, user: "now let's do rope, which is 4 Short Rope")
                bool allShort = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.ShortRope) allShort = false;
                if (allShort && SilkCord.AllAlike(craft, on, 4)) { from = FromAll; return SilkCord.Like(craft[on[0]], ItemKind.Rope, 1); }
                // and four ropes, one in each cell, a Long Rope (2026-10-26, user: "let's also do Long Rope, which is 4 Rope")
                bool allRope = true;
                for (int k = 0; k < 4; k++) if (craft[on[k]].kind != ItemKind.Rope) allRope = false;
                if (allRope && SilkCord.AllAlike(craft, on, 4)) { from = FromAll; return SilkCord.Like(craft[on[0]], ItemKind.LongRope, 1); }
            }
            // a Medium Stick, a Large Flint and a Short Rope, anywhere on the grid: the flint lashed onto the stick, a Flint Axe -
            // all three used up (2026-10-26, user: "ok let's make a flint axe")
            // three crude planks (of one wood), in any three cells: a stair of them - and two, a half block - one plank from each
            // used (2026-10-26, user: "let's have 2 and 3 crude planks make half and stair blocks respectively"; each wood its own)
            if (n == 2 || n == 3)
            {
                var pk = craft[first].kind;
                if (pk == ItemKind.CrudePlank || pk == ItemKind.CrudeBirchPlank)
                {
                    bool same = true;
                    for (int k = 0; k < CraftMax; k++) if (!craft[k].IsEmpty && craft[k].kind != pk) same = false;
                    if (same)
                    {
                        string wood = pk == ItemKind.CrudeBirchPlank ? "crude_birch_planks" : "crude_planks";
                        var made = BlockById(wood + (n == 2 ? "_half" : "_stairs"));
                        if (made != null) { from = FromAll; return ItemStack.OfBlock(made, 1); }
                    }
                }
                // two Medium Rocks of one stone, in any two cells: a slab of its cobblestone - three, its stairs (four make the block, above);
                // one from each cell used (2026-11-03 01:59, user: "lets add cobblestone stairs and slabs" - as the crude planks' halves and stairs)
                {
                    bool rocks = true; string fam = null;
                    for (int k = 0; k < CraftMax && rocks; k++)
                    {
                        if (craft[k].IsEmpty) continue;
                        if (!IsLying(craft[k], LyingShape.Rocks, 1)) { rocks = false; break; }
                        string f = ItemIconArt.RockFamily(craft[k].block);
                        if (fam == null) fam = f; else if (f != fam) rocks = false;
                    }
                    if (rocks && fam != null && fam != "sand")   // (no sandstone slabs or stairs yet - 2026-11-29)
                    {
                        string cob = fam == "old" ? "old_cobblestone" : fam == "hollow" ? "hollow_cobblestone" : "cobblestone";
                        var made = BlockById(cob + (n == 2 ? "_slab" : "_stairs"));
                        if (made != null) { from = FromAll; return ItemStack.OfBlock(made, 1); }
                    }
                }
                // two Clay Lumps, in any two cells: a Clay Slab - three, Clay Stairs (four the clay block, below); one from each cell used
                // (2026-11-16 21:12, user: "lets add clay slabs and stairs")
                {
                    bool lumps = true;
                    for (int k = 0; k < CraftMax && lumps; k++) if (!craft[k].IsEmpty && craft[k].kind != ItemKind.ClayLump) lumps = false;
                    if (lumps)
                    {
                        var made = BlockById(n == 2 ? "clay_slab" : "clay_stairs");
                        if (made != null) { from = FromAll; return ItemStack.OfBlock(made, 1); }
                    }
                }
            }
            if (n == 3)
            {
                // two Crude Fiber Fabric and a Short String, in any three cells: the Crude Fiber Hood - all used up (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth)
                {
                    int hcloth = 0, hstr = 0;
                    for (int k = 0; k < 3; k++) { var kk = craft[on[k]].kind; if (kk == ItemKind.WovenFabric) hcloth++; else if (kk == ItemKind.ShortString) hstr++; }
                    // (no longer, nor the gloves' fabric and two strings: the Sewing Kit sews them - 2026-11-16 20:56)   // (a fabric and two short strings: two Crude Fiber Gloves - 2026-11-13 18:40, user: "Lets make glovez too")
                }
                // three Small pieces of fat (or three of tallow), one in each of three cells: pressed together into a Medium - all used up; it
                // takes the state of the stalest (2026-10-30 03:15, user: "let make midium tallow and fat break in to 3 and need 3")
                {
                    int fc = 0, fstale = -1, fkey = -1; bool ftallow = false, fok = true;
                    for (int k = 0; k < CraftMax; k++)
                    {
                        if (craft[k].IsEmpty) continue;
                        if (craft[k].kind != ItemKind.Fat || BeastItems.FatSize(craft[k]) != 0) { fok = false; break; }
                        bool fIsT = BeastItems.IsTallow(craft[k]);
                        if (fc == 0) ftallow = fIsT; else if (fIsT != ftallow) { fok = false; break; }
                        int fThis = FoodState.Staleness(craft[k]);
                        if (fThis > fkey) { fkey = fThis; fstale = k; }
                        fc++;
                    }
                    if (fok && fc == 3) { from = FromAll; return BeastItems.FatResized(craft[fstale], 1, 1); }
                }
                // a bone ground between two large rocks into Bone Meal - a small bone 1, a medium 2, a large 4 (was 3 till 2026-10-30 03:03,
                // user: "a large bon should make 4 bone meal") - the bone used up, both rocks kept and each worn by a use (2026-10-29 17:59:
                // bones; under one rock till 03:06, user: "lets make bone meal take to large rocks")
                {
                    int r1 = -1, r2 = -1, boneAt = -1, others = 0;
                    for (int k = 0; k < CraftMax; k++)
                    {
                        if (craft[k].IsEmpty) continue;
                        if (IsLying(craft[k], LyingShape.Rocks, 2)) { if (r1 < 0) r1 = k; else r2 = k; }
                        else if (BoneModel.SizeOf(craft[k].kind) >= 0 && boneAt < 0) boneAt = k;
                        else others++;
                    }
                    if (r1 >= 0 && r2 >= 0 && boneAt >= 0 && others == 0)
                    {
                        int bs = BoneModel.SizeOf(craft[boneAt].kind);
                        from = boneAt; madeKept = r1; madeKept2 = r2;
                        return ItemStack.Of(ItemKind.BoneMeal, bs == 2 ? 4 : bs + 1);
                    }
                }
                // (a bone in the stick's place in the axe, the knife and the shovel - a Medium Bone for the axe's and shovel's handle, a
                // Small Bone for the knife's: Durability.HandleOf gives BoneHandle - 2026-10-30, user: "ok make it so we can us bones in tools as well")
                // (any crude silk cord - string or rope, any length - lashes a tool as a Short Rope does, and the tool keeps it: SilkLashing.Bit -
                // 2026-11-13, user: "Lets make it so silk rope able to be use for tools"; chose: show silk lashing on tools, and longer silk ropes too)
                int sticks = 0, flints = 0, ropes = 0, life = 0, headUses = 0, handle = 0, birchH = 0, scraps = 0, mplates = 0, splates = 0, plates = 0, silkLash = 0, legH = 0, bigRocks = 0, blades = 0, lblades = 0;   // (blades: Iron Scrap Blades, lblades the Large ones - the Iron Scrap Sword's, 2026-11-27)   // (legH: the handle a spider's leg - SpiderHandle, 2026-11-13 17:35, user: "Lets allow spider legs to be use as a stick for tools and show on model")
                for (int k = 0; k < CraftMax; k++)
                {
                    if (craft[k].IsEmpty) continue;
                    life += Durability.Part(craft[k]);   // (each part brings its own durability - 2026-10-26, user: "each item has different durability that is added up for the creation")
                    if (craft[k].kind == ItemKind.Stick || craft[k].kind == ItemKind.CrudeMediumStick || craft[k].kind == ItemKind.CrudeBirchMediumStick || craft[k].kind == ItemKind.MediumBone) { sticks++; handle = Durability.HandleOf(craft[k].kind); birchH = Durability.BirchOf(craft[k]); legH = SpiderLeg.Is(craft[k]) ? 1 : 0; }   // (a Crude Medium Stick too, for a longer life - 2026-10-27, user: "make it so the tools we have can be crafted with the new sticks as well for better durability")
                    else if (craft[k].kind == ItemKind.ShortRope || SilkLashing.Cord(craft[k])) { ropes++; if (SilkCord.Is(craft[k])) silkLash = SilkLashing.Bit; }
                    else if (IsLying(craft[k], LyingShape.Flint, 2)) { flints++; headUses = craft[k].uses; }
                    // (the Iron Scrap Axe's head a Large plate, the Shovel's a Medium, since 2026-11-24 00:57, user: "lets also change some recipes the Iron Scrap Axe uses a large and the shovel variant uses a medium"; a Medium and a Small from 2026-11-12 18:06 -
                    //  mplates counts the axe's, splates the shovel's)
                    else if (IsLying(craft[k], LyingShape.ScrapPlate, 2)) { mplates++; plates++; }   // (the Iron Scrap Axe's head)
                    else if (IsLying(craft[k], LyingShape.ScrapPlate, 1)) { splates++; plates++; }   // (the Iron Scrap Shovel's)
                    else if (IsLying(craft[k], LyingShape.ScrapPlate, 0)) plates++;
                    else if (IsLying(craft[k], LyingShape.Rocks, 2)) bigRocks++;   // (the Stone Hammer's head - 2026-11-17 00:58)
                    else if (IsLying(craft[k], LyingShape.ScrapBlade, 2)) { blades++; lblades++; }   // (the Iron Scrap Sword's blade - 2026-11-27)
                    else if (IsLying(craft[k], LyingShape.ScrapBlade, 1) || IsLying(craft[k], LyingShape.ScrapBlade, 0)) blades++;   // (kept out of the tools below)
                    else if (IsLying(craft[k], LyingShape.Scrap, 2)) scraps++;   // (the pickaxe's head - 2026-10-31)   // (the head's times before, kept on the axe)
                }
                // a Medium Stick (a crude one, or a Medium Bone), a Large Scrap Metal and a Short Rope, anywhere: a Scrap Metal Pickaxe - all three
                // used up, its life theirs added up, its handle kept as the axe's (2026-10-31, user: "lets add a scrap metel pick axe")
                // a medium stick (a crude one, or a Medium Bone), a Short Rope and a Medium Iron Scrap Plate: an Iron Scrap Axe; a Small Iron Scrap Plate in
                // its place: an Iron Scrap Shovel - all three used up, their life added up, the handle kept as the axe's (2026-11-12 18:06, user: "Lets make a scrap metel axe and shovel";
                // chose the medium plate for the axe, the small for the shovel - tier 2, faster, lasting longer)
                if (sticks == 1 && ropes == 1 && plates == 1 && flints == 0 && scraps == 0 && blades == 0 && (mplates == 1 || splates == 1))
                {
                    from = FromAll; var st = ItemStack.Of(mplates == 1 ? ItemKind.ScrapAxe : ItemKind.ScrapShovel, 1); st.life = (ushort)life; st.uses = (byte)(handle << 4 | birchH | silkLash | (legH != 0 ? SpiderHandle.BitOf(st.kind) : 0)); return st;
                }
                // a medium stick (a crude one, or a Medium Bone), a Large Rock and a Short Rope (or silk cord), anywhere on the grid: a Stone Hammer -
                // all three used up, its life theirs added up, its handle kept (2026-11-17 00:58, user: "ok lets make a stone hammer"; it does nothing yet)
                // two medium sticks (crude ones, or Medium Bones) and a Short Rope (or silk cord), anywhere on the grid: Wooden Tongs - all three used up,
                // their life added up (2026-11-17 01:12, user: "lets make wooden tongs"; chose: they let you hold hot things - CarriedHeat.HotHands)
                if (sticks == 2 && ropes == 1 && bigRocks == 0 && flints == 0 && scraps == 0 && plates == 0 && blades == 0) { from = FromAll; var tg = ItemStack.Of(ItemKind.WoodenTongs, 1); tg.life = (ushort)life; tg.uses = (byte)(handle << 4 | birchH | silkLash); return tg; }   // (their sticks' wood or bone and silk lashing kept, as the axe's - 21:02)
                if (sticks == 1 && bigRocks == 1 && ropes == 1 && flints == 0 && scraps == 0 && plates == 0 && blades == 0) { from = FromAll; var hm = ItemStack.Of(ItemKind.StoneHammer, 1); hm.life = (ushort)life; hm.uses = (byte)(handle << 4 | birchH | silkLash); return hm; }   // (silk lashing kept, as the axe's - 19:17)
                if (sticks == 1 && scraps == 1 && ropes == 1 && flints == 0 && plates == 0 && bigRocks == 0 && blades == 0) { from = FromAll; var pick = ItemStack.Of(ItemKind.ScrapPickaxe, 1); pick.life = (ushort)life; pick.uses = (byte)(handle << 4 | birchH | silkLash | (legH != 0 ? SpiderHandle.BitOf(ItemKind.ScrapPickaxe) : 0)); return pick; }
                // a medium stick (a crude one, or a Medium Bone), a Large Iron Scrap Blade and a Short Rope (or silk cord), anywhere on the grid: an Iron Scrap
                // Sword - all three used up, its life theirs added up, its handle kept as the axe's (2026-11-27 18:47, user: "Lets make a scrap blade sword";
                // chose: swung as the axe is). Not drawn lashed in silk nor on a spider's leg: those bits aren't kept for it
                if (sticks == 1 && ropes == 1 && blades == 1 && lblades == 1 && flints == 0 && scraps == 0 && plates == 0 && bigRocks == 0 && legH == 0) { from = FromAll; var sw = ItemStack.Of(ItemKind.ScrapSword, 1); sw.life = (ushort)life; sw.uses = (byte)(handle << 4 | birchH); return sw; }
                if (sticks == 1 && flints == 1 && ropes == 1 && scraps == 0 && plates == 0 && blades == 0) { from = FromAll; var axe = ItemStack.Of(ItemKind.FlintAxe, 1); axe.life = (ushort)life; axe.uses = (byte)((headUses & 0x03) | handle << 4 | birchH | silkLash | (legH != 0 ? SpiderHandle.BitOf(ItemKind.FlintAxe) : 0)); return axe; }   // (the handle's wood kept above the head's times - Durability.Handle, 2026-10-27)
                // a Small Stick, a Medium Flint and a Rope Fiber, anywhere: a Flint Knife - all three used up, its life theirs added up
                // and its flint's times as a head kept (2026-10-26 19:07, user: "let's make a flint knife")
                int small = 0, mflint = 0, fiber = 0, klife = 0, kuses = 0, khandle = 0, kleg = 0, kbirch = 0;   // (kleg: a Small Spider Leg for its handle - 2026-11-13)
                for (int k = 0; k < CraftMax; k++)
                {
                    if (craft[k].IsEmpty) continue;
                    klife += Durability.Part(craft[k]);
                    if (craft[k].kind == ItemKind.SmallStick || craft[k].kind == ItemKind.CrudeShortStick || craft[k].kind == ItemKind.CrudeBirchShortStick || craft[k].kind == ItemKind.SmallBone) { small++; khandle = Durability.HandleOf(craft[k].kind); kbirch = Durability.BirchOf(craft[k]); kleg = SpiderLeg.Is(craft[k]) ? SpiderHandle.BitOf(ItemKind.FlintKnife) : 0; }   // (or a Crude Short Stick, 2026-10-27)
                    else if (craft[k].kind == ItemKind.RopeFiber) fiber++;
                    else if (IsLying(craft[k], LyingShape.Flint, 1)) { mflint++; kuses = craft[k].uses; }
                }
                if (small == 1 && mflint == 1 && fiber == 1) { from = FromAll; var knife = ItemStack.Of(ItemKind.FlintKnife, 1); knife.life = (ushort)klife; knife.uses = (byte)((kuses & 0x03) | khandle << 4 | kbirch | kleg); return knife; }   // (the handle's wood kept above the head's times - Durability.Handle, 2026-10-27)
                // a Medium Stick (or a crude one), a Short Rope and a Crude Plank Square (either wood), anywhere: a Wooden Shovel - all three
                // used up, its life theirs added up; the handle's wood kept as the axe's is (Durability.Handle), and the blade's (bit 6),
                // for the square it leaves when it falls apart (2026-10-27, user: "lets make a one handed shovel out of a medium stick and short rope and a crude square plank")
                int ssticks = 0, sropes = 0, squares = 0, slife = 0, shandle = 0, ssilk = 0, sleg = 0, sbark = 0; bool sbirch = false;   // (ssilk: lashed with silk - 2026-11-13)
                for (int k = 0; k < CraftMax; k++)
                {
                    if (craft[k].IsEmpty) continue;
                    slife += Durability.Part(craft[k]);
                    if (craft[k].kind == ItemKind.Stick || craft[k].kind == ItemKind.CrudeMediumStick || craft[k].kind == ItemKind.CrudeBirchMediumStick || craft[k].kind == ItemKind.MediumBone) { ssticks++; shandle = Durability.HandleOf(craft[k].kind); sbark = Durability.BirchOf(craft[k]); sleg = SpiderLeg.Is(craft[k]) ? SpiderHandle.BitOf(ItemKind.Shovel) : 0; }   // (a Spider Leg's shows - 2026-11-13)
                    else if (craft[k].kind == ItemKind.ShortRope || SilkLashing.Cord(craft[k])) { sropes++; if (SilkCord.Is(craft[k])) ssilk = SilkLashing.Bit; }
                    else if (craft[k].kind == ItemKind.CrudeSquare || craft[k].kind == ItemKind.CrudeBirchSquare) { squares++; sbirch = craft[k].kind == ItemKind.CrudeBirchSquare; }
                }
                // a stick (any: small, medium, large or crude), a Crude Plank (either wood) and a Rope Fiber, anywhere: a Burning Plank -
                // the fiber for tinder, the stick spun against the plank till it catches; the plank and fiber used up, the stick kept on
                // the grid as it was (23:58, user: "u keep the stick" - madeSpare); the plank's wood kept in
                // BirchBlade for its picture (2026-10-27 23:56, user: "lets make burning plank" - a fire source to light torches,
                // made on the grid: "a stick and plank and rope fiber")
                {
                    int psticks = 0, pplanks = 0, pfiber = 0, pstickAt = -1, poutAt = -1; bool pbirch = false;
                    for (int k = 0; k < CraftMax; k++)
                    {
                        if (craft[k].IsEmpty) continue;
                        var pk2 = craft[k].kind;
                        if (pk2 == ItemKind.SmallStick || pk2 == ItemKind.Stick || pk2 == ItemKind.LargeStick || pk2 == ItemKind.CrudeShortStick || pk2 == ItemKind.CrudeBirchShortStick
                            || pk2 == ItemKind.CrudeMediumStick || pk2 == ItemKind.CrudeBirchMediumStick || pk2 == ItemKind.CrudeStick || pk2 == ItemKind.CrudeBirchStick) { psticks++; pstickAt = k; }
                        else if (pk2 == ItemKind.CrudePlank || pk2 == ItemKind.CrudeBirchPlank) { pplanks++; pbirch = pk2 == ItemKind.CrudeBirchPlank; }
                        else if (pk2 == ItemKind.RopeFiber) pfiber++;
                        else if (pk2 == ItemKind.PutOutPlank) { pplanks++; poutAt = k; }   // (relit the same way, 00:54)
                    }
                    // (a put-out Burning Plank in the plank's place is lit again - 2026-10-28 00:54, user: "lets make it so we can also re
                    // light the put out burning plank by using the same recipe used to make it": the fiber used, the stick kept and worn,
                    // the plank lit as it was - its wood and what's left of it kept)
                    if (psticks == 1 && pplanks == 1 && pfiber == 1 && poutAt >= 0) { from = FromAll; madeSpare = pstickAt; madeKept = pstickAt; var lit = craft[poutAt]; lit.count = 1; lit.kind = ItemKind.BurningPlank; return lit; }
                    if (psticks == 1 && pplanks == 1 && pfiber == 1) { from = FromAll; madeSpare = pstickAt; madeKept = pstickAt; var bp = ItemStack.Of(ItemKind.BurningPlank, 1); bp.uses = (byte)(pbirch ? Durability.BirchBlade : 0); return bp; }
                }
                // two Crude Plank Squares (either wood) and a Short Rope, anywhere: a Crude Shield - all three used up, its life theirs added up (2026-11-11, user: "Lets work on blocking via left click with apropiat iten ie tools shields and wepions" - chose a crude wooden shield)
                if (ssticks == 0 && sropes == 1 && squares == 2 && plates == 0) { from = FromAll; var shield = ItemStack.Of(ItemKind.CrudeShield, 1); shield.life = (ushort)Mathf.Max(1, slife); return shield; }
                if (ssticks == 1 && sropes == 1 && squares == 1 && plates == 0) { from = FromAll; var shovel = ItemStack.Of(ItemKind.Shovel, 1); shovel.life = (ushort)slife; shovel.uses = (byte)(shandle << 4 | sbark | (sbirch ? Durability.BirchBlade : 0) | ssilk | sleg); return shovel; }
                // (no longer: two Small Scrap or two Medium and a Large Rock beaten together into one Medium or Large - 2026-10-28 to
                // 2026-10-30 02:51, user: "scrap metel can only be smashed down not up"; beating one apart is the only way)
                return default;
            }
            if (n == 1)
            {
                switch (craft[first].kind)
                {
                    // a Rope Fiber alone (one, or a stack in one cell): twisted into a Short String (2026-10-26 20:47, user: "let's make
                    // short string from 1 rope fiber"; a new item - two fiber in two cells still make the Short Rope; the string can't
                    // be cut back)
                    case ItemKind.RopeFiber: from = first; return ItemStack.Of(ItemKind.ShortString, 1);
                    // a Spider Silk alone: twisted into a Short Crude Silk String, as the fiber (2026-11-07 21:26, user: "lets make crude silk rope
                    // and crude silk string from it all lengths as well" - SilkCord)
                    case ItemKind.SpiderSilk: from = first; return SilkCord.Of(ItemKind.ShortString, 1);
                    // a Short Rope alone: untwisted back into its 2 Rope Fiber by hand - no knife (2026-10-26 21:55, user: "take the knife
                    // out of the short rope to rope fiber recipe")
                    case ItemKind.ShortRope: from = first; return SilkCord.Is(craft[first]) ? ItemStack.Of(ItemKind.SpiderSilk, 2) : ItemStack.Of(ItemKind.RopeFiber, 2);   // (a silk one back into its two silk)
                    case ItemKind.LargeStick: from = first; return SpiderLeg.Like(craft[first], ItemKind.Stick, 2);   // (a spider leg broken into two legs - 2026-11-07 21:37)
                    case ItemKind.Stick: from = first; return SpiderLeg.Like(craft[first], ItemKind.SmallStick, 2);
                    // a clay lump alone (one, or a stack in one cell): pulled in two by hand, the next size down - a Large into 2 Medium, a Medium
                    // into 2 Small (2026-11-17 17:02, user: "ok lets make clay lumps in to small medium and large lumps")
                    case ItemKind.ClayLump: from = first; return ItemStack.Of(ItemKind.MediumClayLump, 2);
                    // (a Medium alone is pressed into an Unfired Brick since 2026-11-17 18:56, user: "lets also make unfired bricks and fired bricks"; chose
                    //  "1 medium lump in the grid" - it's cut into 2 Small with a knife now, below)
                    case ItemKind.MediumClayLump: from = first; return ItemStack.Of(ItemKind.UnfiredBrick, 1);
                    // a Small alone: rolled into an Unfired Small Clay Stick (2026-11-25 12:53, user: "Unfired/fired Large Clay Stick lets add medium and small versions")
                    case ItemKind.SmallClayLump: from = first; return ItemStack.Of(ItemKind.UnfiredClayStickSmall, 1);
                    // an unfired mold alone, worked back into clay (2026-11-18 18:45, user: "Lets also make it so unfired caly molds can be made back in to caly
                    // ballls"): the Clay Slab it was pressed from - 2 Large Clay Lumps (the thing pressed into it was kept when it was made)
                    // (by its share of the slab since 18:47, as many as one slab makes: a whole-block mold 2 Large, a two-quarter one 1 Large, a quarter one a Medium)
                    case ItemKind.UnfiredIngotMold: { from = first; int q = IngotMoldModel.Quarters(craft[first]); return q >= 4 ? ItemStack.Of(ItemKind.ClayLump, 2) : q == 2 ? ItemStack.Of(ItemKind.ClayLump, 1) : ItemStack.Of(ItemKind.MediumClayLump, 1); }
                }
                // a piece of fat or tallow alone (one, or a stack in one cell): broken in two by hand, the next size down - a Large into 2
                // Medium, a Medium into 2 Small - each keeping the piece's own state (fresh or going off, frozen, soft) (2026-10-30 03:02,
                // user: "lets have fat and tallow be able to be broken down and reassembled across the sizes")
                // (a Medium into 3 Small since 03:15, user: "let make midium tallow and fat break in to 3 and need 3")
                if (craft[first].kind == ItemKind.Fat && BeastItems.FatSize(craft[first]) >= 1)
                {
                    from = first;
                    int fsize = BeastItems.FatSize(craft[first]);
                    return BeastItems.FatResized(craft[first], fsize - 1, fsize == 1 ? 3 : 2);
                }
                // a cone alone (one, or a stack in one cell): shaken for its seeds by hand - a Pine Cone's 3 Pine Seeds, a Birch Pine Cone's 3
                // Birch Pine Seeds (2026-10-30, user: "Lets add tree seeds"; chose cones you shake on the grid among the ways to get them)
                if (IsLying(craft[first], LyingShape.Cone, 0) || IsLying(craft[first], LyingShape.Cone, 1))
                {
                    from = first;
                    return ItemStack.Of(TreeSeeds.Of(craft[first].block.lyingSize >= 1), TreeSeeds.ConeSeeds);
                }
                // two (or more) large rocks stacked in one place: as two in two places, below - one broken, one kept
                if (IsLying(craft[first], LyingShape.Rocks, 2) && craft[first].count >= 2)
                {
                    var mediumRock = LyingLike(LyingShape.Rocks, 1, craft[first].block);   // (of its own stone - 2026-10-31)
                    if (mediumRock != null) { from = first; madeKept = first; return ItemStack.OfBlock(mediumRock, 4); }
                }
                return default;
            }
            if (n == 2)
            {
                // (2026-11-22 21:22, user: "let make a clay stick" - chose: a core set inside a mold; "Two medium lumps make a large unfired stick"): two Medium Clay Lumps one above the other
                // roll into an Unfired Large Clay Stick (ClayStick) - side by side, or apart, they're still pressed into a Large Clay Lump (below)
                {
                    var ca = craft[first].kind; var cb = craft[second].kind;
                    if (ca == ItemKind.MediumClayLump && cb == ItemKind.MediumClayLump && Mathf.Abs(second - first) == 3) { from = FromAll; return ItemStack.Of(ItemKind.UnfiredClayStick, 1); }
                    // (two Small Clay Lumps one above the other: an Unfired Medium Clay Stick - side by side still a Medium Clay Lump, below; 2026-11-25 12:53, user: "Unfired/fired Large Clay Stick lets add medium and small versions")
                    if (ca == ItemKind.SmallClayLump && cb == ItemKind.SmallClayLump && Mathf.Abs(second - first) == 3) { from = FromAll; return ItemStack.Of(ItemKind.UnfiredClayStickMedium, 1); }
                    // (no longer a Clay Stick Mold and a Large Clay Stick: the pipe mold's two Large Clay Sticks and a Clay Slab since 2026-11-23 00:56 - above)
                }
                // a Crude Fiber Fabric and a Short String, in two cells: two Crude Fiber Foot Wraps - both used up (2026-11-12 18:03, user: "Lets make crude fiber fabric armor" - CrudeCloth)
                {
                    var fa = craft[first].kind; var fb = craft[second].kind;
                    // (no longer: the Sewing Kit sews them - 2026-11-16 20:56)
                }
                // two clay lumps of one size, in two cells: pressed together into one of the next size up - 2 Small into a Medium, 2 Medium into a
                // Large - both used up (2026-11-17 17:02; two Large in two cells are still a Clay Slab)
                {
                    var ca = craft[first].kind; var cb = craft[second].kind;
                    if (ca == cb && ca == ItemKind.SmallClayLump) { from = FromAll; return ItemStack.Of(ItemKind.MediumClayLump, 1); }
                    if (ca == cb && ca == ItemKind.MediumClayLump) { from = FromAll; return ItemStack.Of(ItemKind.ClayLump, 1); }
                }
                // two pieces of fat (or two of tallow) of one size, in two cells: pressed together into one of the next size up - 2 Small
                // into a Medium, 2 Medium into a Large - both used up; it takes the state of the staler of the two (2026-10-30 03:02, user:
                // "lets have fat and tallow be able to be broken down and reassembled across the sizes")
                if (craft[first].kind == ItemKind.Fat && craft[second].kind == ItemKind.Fat && BeastItems.IsTallow(craft[first]) == BeastItems.IsTallow(craft[second]))
                {
                    int fsz = BeastItems.FatSize(craft[first]);
                    if (fsz == 1 && BeastItems.FatSize(craft[second]) == fsz)   // (only 2 Medium into a Large: a Medium takes 3 Small since 03:15, the three-things case)
                    {
                        var fa = craft[first]; var fb = craft[second];
                        int ka = FoodState.Staleness(fa), kb = FoodState.Staleness(fb);
                        from = FromAll;
                        return BeastItems.FatResized(kb > ka ? fb : fa, fsz + 1, 1);
                    }
                }
                // a Crude Plank Square (either wood) and a Short Rope, in any two cells: a Small Crude Shield - both used up, its life theirs added up
                // (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs)
                {
                    var ka = craft[first].kind; var kb2 = craft[second].kind;
                    bool Sq(ItemKind k) => k == ItemKind.CrudeSquare || k == ItemKind.CrudeBirchSquare;
                    if ((Sq(ka) && kb2 == ItemKind.ShortRope) || (ka == ItemKind.ShortRope && Sq(kb2)))
                    { from = FromAll; var smallShield = ItemStack.Of(ItemKind.SmallCrudeShield, 1); smallShield.life = (ushort)Mathf.Max(1, Durability.Part(craft[first]) + Durability.Part(craft[second])); return smallShield; }
                }
                // a Rope and a Short String, in any two cells: tied into a Rope Belt - both used up (2026-10-26 23:47, user: "let's make
                // a rope belt"; chose a Rope and a Short String)
                {
                    var ka = craft[first].kind; var kb2 = craft[second].kind;
                    if ((ka == ItemKind.Rope && kb2 == ItemKind.ShortString) || (ka == ItemKind.ShortString && kb2 == ItemKind.Rope)) { from = FromAll; return ItemStack.Of(ItemKind.RopeBelt, 1); }
                }
                // (a skewer with room on it and another piece: pushed on behind the others, up to Skewer.MaxPieces - 2026-10-31 18:53, user chose
                //  "several pieces on one stick"; one again since 19:16, user: "Lets make it one meat on the stick" - MaxPieces 1, so only a bare stick takes meat)
                // a sharpened Medium Stick (fallen, or a crude one of either wood - sharpened since 00:58, user: "make it a sharpend medium stick")
                // and a piece of raw meat, in any two cells: the meat pushed
                // onto the stick, a skewer to hold over a lit campfire - one of each used, the meat kept on the stick (2026-10-30 00:47, user:
                // "lets make it so the medium stick can be use as a scur for the raw meats"; chose "load it, then hold it over the fire" - Skewer)
                {
                    int onStick = Skewer.CanCarry(craft[first]) && Skewer.Takes(craft[second]) ? first : Skewer.CanCarry(craft[second]) && Skewer.Takes(craft[first]) ? second : -1;
                    if (onStick >= 0) { from = FromAll; return Skewer.Load(craft[onStick], craft[onStick == first ? second : first]); }
                }
                // a Medium Stick (or a crude one, either wood) and a Rope Fiber, in any two cells: the fiber wrapped round the stick's
                // head, a Simple Torch - unlit (lit at lava, or from a lit torch) - both used up (2026-10-27 23:18, user: "lets make a
                // crafting recipe for the simple torch"; no preference for what goes in; chose unlit, lit at lava)
                {
                    var ka = craft[first].kind; var kb2 = craft[second].kind;
                    // (or a Medium Bone; the torch shows the stick it was made with, kept in its uses as a tool's handle is - Durability.Handle,
                    // 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to")
                    bool StickK(ItemKind k) => k == ItemKind.Stick || k == ItemKind.CrudeMediumStick || k == ItemKind.CrudeBirchMediumStick || k == ItemKind.MediumBone;
                    if ((StickK(ka) && kb2 == ItemKind.RopeFiber) || (ka == ItemKind.RopeFiber && StickK(kb2)))
                    {
                        from = FromAll;
                        var newTorch = ItemStack.Of(ItemKind.UnlitTorch, 1);
                        newTorch.uses = (byte)(Durability.HandleOf(StickK(ka) ? ka : kb2) << 4 | Durability.BirchOf(StickK(ka) ? craft[first] : craft[second]));   // (a birch stick's bark - 2026-11-28)
                        return newTorch;
                    }
                    // (no longer with Tallow in the fiber's place - 2026-10-29 21:35 to 2026-10-30 02:24, user: "get rid of the tallow torch recipe")
                }
                // the flint knife carving on the grid, kept and worn by 1 a time (madeTool) (2026-10-26 19:07, user chose "carve on the grid")
                int knifeCell = craft[first].kind == ItemKind.FlintKnife ? first : craft[second].kind == ItemKind.FlintKnife ? second : -1;
                if (knifeCell >= 0)
                {
                    int carved = knifeCell == first ? second : first;
                    // (a Short Rope here was cut back into 2 Rope Fiber until 2026-10-26 21:55 - user: "take the knife out of the short rope to
                    // rope fiber recipe": it's untwisted by hand now, on its own, in the one-thing case)
                    // a crude plank cut along into 3 Crude Large Sticks, the knife kept and worn by 1 (2026-10-26 21:22, user: "let's
                    // use a knife to cut a plank into 3 crude large sticks"; a new item, each wood its own)
                    // a Medium Clay Lump cut into 2 Small, the knife kept and worn by 1 (2026-11-17 18:56: a Medium alone is an Unfired Brick now)
                    if (craft[carved].kind == ItemKind.MediumClayLump) { from = carved; madeTool = knifeCell; return ItemStack.Of(ItemKind.SmallClayLump, 2); }
                    if (craft[carved].kind == ItemKind.CrudePlank || craft[carved].kind == ItemKind.CrudeBirchPlank)
                    {
                        from = carved; madeTool = knifeCell;
                        return ItemStack.Of(craft[carved].kind == ItemKind.CrudeBirchPlank ? ItemKind.CrudeBirchStick : ItemKind.CrudeStick, 3);
                    }
                    // and a Long Rope or a Rope cut back up into its parts, as the large flint does - 4 Ropes, or 4 Short Ropes - the knife
                    // kept, worn by 1 (2026-10-26 20:24, user: "let's have a knife able to cut rope like the large flint")
                    if (craft[carved].kind == ItemKind.LongRope) { from = carved; madeTool = knifeCell; return SilkCord.Like(craft[carved], ItemKind.Rope, 4); }
                    if (craft[carved].kind == ItemKind.Rope) { from = carved; madeTool = knifeCell; return SilkCord.Like(craft[carved], ItemKind.ShortRope, 4); }
                    // and the strings the same way: a Long String into 4 Strings, a String into 4 Short Strings (2026-10-26 21:58, user:
                    // "let's make a knife / large flint cut long string down to its parts and do the same with string as well")
                    if (craft[carved].kind == ItemKind.LongString) { from = carved; madeTool = knifeCell; return SilkCord.Like(craft[carved], ItemKind.String, 4); }
                    if (craft[carved].kind == ItemKind.String) { from = carved; madeTool = knifeCell; return SilkCord.Like(craft[carved], ItemKind.ShortString, 4); }
                    // a Small Bone whittled into 2 Bone Needles - the knife kept and worn by 1 (2026-10-29 17:59: bones; a part for sewing, later)
                    if (craft[carved].kind == ItemKind.SmallBone) { from = carved; madeTool = knifeCell; return ItemStack.Of(ItemKind.BoneNeedle, 2); }
                    // and a chitin plate cut in half, a half into squares, with the knife too (2026-11-07 22:00 - SpiderChitinModel)
                    if (craft[carved].kind == ItemKind.SpiderChitin && SpiderChitinModel.Stage(craft[carved]) < 2) { from = carved; madeTool = knifeCell; return SpiderChitinModel.Cut(craft[carved]); }
                    // any stick not yet sharpened: whittled to a point, one at a time - the knife kept and worn by 1 (2026-10-29 17:27, user:
                    // "Ok lets add shrapend sticks"; chose the crafting grid - SharpStick)
                    // a sharpened Crude Short Stick whittled down into 2 Wooden Needles of its wood - the knife kept and worn by 1 (2026-11-15, user:
                    // "ok lets make wooden sowing needles" - WoodenNeedle)
                    if (WoodenNeedle.Whittles(craft[carved])) { from = carved; madeTool = knifeCell; return WoodenNeedle.From(craft[carved]); }
                    if (SharpStick.IsStickKind(craft[carved].kind) && !SharpStick.Is(craft[carved])) { from = carved; madeTool = knifeCell; return SharpStick.Sharpened(craft[carved].With(1)); }
                }
                // a log and the flint axe: split into 4 Cut Logs - the log used up, the axe kept but worn by 1 a time (madeTool)
                // (2026-10-26 18:46, user: "let's add cut logs made by logs and an axe"; the birch pine log gives Cut Birch Logs)
                int axeCell = IsAxe(craft[first].kind) ? first : IsAxe(craft[second].kind) ? second : -1;   // (the Iron Scrap Axe too - 2026-11-12)
                if (axeCell >= 0)
                {
                    int logCell = axeCell == first ? second : first;
                    var lb = craft[logCell].kind == ItemKind.Block ? craft[logCell].block : null;
                    if (lb != null && (lb.id == "log" || lb.id == "birch_log"))
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(lb.id == "birch_log" ? ItemKind.CutBirchLog : ItemKind.CutLog, 4);
                    }
                    // and a cut log hewn into 4 Crude Planks, the axe again kept and worn by 1 (2026-10-26 18:55, user: "let's add
                    // crude planks made from cut logs and an axe"; each wood its own)
                    var other = craft[logCell].kind;
                    if (other == ItemKind.CutLog || other == ItemKind.CutBirchLog)
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(other == ItemKind.CutBirchLog ? ItemKind.CrudeBirchPlank : ItemKind.CrudePlank, 4);   // (4 - 18:56, user: "let's make it 4 planks you get"; was 2)
                    }
                    // and a crude plank cut in half across into 2 Crude Plank Squares, the axe kept and worn by 1 (2026-10-26 21:12, user:
                    // "let's cut those planks in half with an axe to make squares"; each wood its own)
                    if (other == ItemKind.CrudePlank || other == ItemKind.CrudeBirchPlank)
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(other == ItemKind.CrudeBirchPlank ? ItemKind.CrudeBirchSquare : ItemKind.CrudeSquare, 2);
                    }
                    // and a chitin plate cut in half across into 2 Half Chitin Plates, a half into 2 Chitin Squares, as a plank is - the axe kept and
                    // worn by 1 (2026-11-07 22:00, user: "Ok now lets make cut in half and squares parts" - SpiderChitinModel)
                    if (other == ItemKind.SpiderChitin && SpiderChitinModel.Stage(craft[logCell]) < 2) { from = logCell; madeTool = axeCell; return SpiderChitinModel.Cut(craft[logCell]); }
                    // and a crude large stick cut in half across into 2 Crude Medium Sticks, the axe kept and worn by 1 (2026-10-26 21:30,
                    // user: "let's cut those new sticks in half with an axe to make 2 medium crude sticks"; each wood its own)
                    if (other == ItemKind.CrudeStick || other == ItemKind.CrudeBirchStick)
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(other == ItemKind.CrudeBirchStick ? ItemKind.CrudeBirchMediumStick : ItemKind.CrudeMediumStick, 2);
                    }
                    // and a crude plank square cut along into 3 Crude Short Sticks, the axe kept and worn by 1 (2026-10-26 21:53, user:
                    // "let's cut up the crude square tiles into 3 small sticks with an axe" - the crude small sticks, each wood its own)
                    if (other == ItemKind.CrudeSquare || other == ItemKind.CrudeBirchSquare)
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(other == ItemKind.CrudeBirchSquare ? ItemKind.CrudeBirchShortStick : ItemKind.CrudeShortStick, 3);
                    }
                    // and a crude medium stick cut in half across into 2 Crude Short Sticks, the axe kept and worn by 1 (2026-10-26 21:35,
                    // user: "let's cut the crude medium stick in half to make short sticks"; each wood its own)
                    if (other == ItemKind.CrudeMediumStick || other == ItemKind.CrudeBirchMediumStick)
                    {
                        from = logCell; madeTool = axeCell;
                        return ItemStack.Of(other == ItemKind.CrudeBirchMediumStick ? ItemKind.CrudeBirchShortStick : ItemKind.CrudeShortStick, 2);
                    }
                }
                // two rope fiber, in any two cells, twisted into a Short Rope - one from each used (2026-10-26 15:06, user: "change
                // the short rope recipe to just 2 rope fiber"; it was four, one in each cell)
                if (craft[first].kind == ItemKind.RopeFiber && craft[second].kind == ItemKind.RopeFiber) { from = FromAll; return ItemStack.Of(ItemKind.ShortRope, 1); }
                // and two Spider Silk the same way, a Short Crude Silk Rope (2026-11-07 21:26 - SilkCord)
                if (craft[first].kind == ItemKind.SpiderSilk && craft[second].kind == ItemKind.SpiderSilk) { from = FromAll; return SilkCord.Of(ItemKind.ShortRope, 1); }
                // a Long Rope or a Rope with a Large Flint: cut back up into its parts - 4 Ropes, or 4 Short Ropes - the flint
                // kept (2026-10-26, user: "let's make it so you can cut Long Rope and Rope back up into their parts by using a
                // large flint, which you keep")
                int blade = IsLying(craft[first], LyingShape.Flint, 2) ? first : IsLying(craft[second], LyingShape.Flint, 2) ? second : -1;
                if (blade >= 0)
                {
                    int other = blade == first ? second : first;
                    if (craft[other].kind == ItemKind.LongRope) { from = other; madeKept = blade; return SilkCord.Like(craft[other], ItemKind.Rope, 4); }
                    if (craft[other].kind == ItemKind.Rope) { from = other; madeKept = blade; return SilkCord.Like(craft[other], ItemKind.ShortRope, 4); }
                    // and the strings the same way (2026-10-26 21:58): a Long String into 4 Strings, a String into 4 Short Strings - the flint
                    // kept, worn by a use
                    if (craft[other].kind == ItemKind.LongString) { from = other; madeKept = blade; return SilkCord.Like(craft[other], ItemKind.String, 4); }
                    if (craft[other].kind == ItemKind.String) { from = other; madeKept = blade; return SilkCord.Like(craft[other], ItemKind.ShortString, 4); }
                    // and a stick whittled to a point on its edge - the flint kept, worn by a use (2026-10-29 17:27 - SharpStick)
                    if (SharpStick.IsStickKind(craft[other].kind) && !SharpStick.Is(craft[other])) { from = other; madeKept = blade; return SharpStick.Sharpened(craft[other].With(1)); }
                    // and a Small Bone whittled into 2 Bone Needles on its edge, as with the knife - the flint kept, worn by a use (2026-10-30 03:09,
                    // user: "also let make it so u can make bone needles with a large flint as well")
                    if (craft[other].kind == ItemKind.SmallBone) { from = other; madeKept = blade; return ItemStack.Of(ItemKind.BoneNeedle, 2); }
                    // and a sharpened Crude Short Stick into 2 Wooden Needles the same way (2026-11-15 - WoodenNeedle)
                    if (WoodenNeedle.Whittles(craft[other])) { from = other; madeKept = blade; return WoodenNeedle.From(craft[other]); }
                }
                // a large rock and a large flint, anywhere on the grid: the flint knapped against the rock into 3 Medium
                // Flints - the flint is used up, the rock is kept (2026-10-26, user: "make a large rock and a large flint make
                // 3 medium flints and you keep the large rock")
                int rock = IsLying(craft[first], LyingShape.Rocks, 2) ? first : IsLying(craft[second], LyingShape.Rocks, 2) ? second : -1;
                // (a bone and one large rock no longer make Bone Meal: it takes two large rocks - the three-things case - 2026-10-30 03:06)
                // two large rocks: one struck against the other into 4 Medium Rocks, the other kept (2026-10-26, user: "2 large
                // rocks make 4 medium rocks and you keep one of the large rocks")
                if (IsLying(craft[first], LyingShape.Rocks, 2) && IsLying(craft[second], LyingShape.Rocks, 2))
                {
                    var mediumRock = LyingLike(LyingShape.Rocks, 1, craft[second].block);   // (of the broken one's stone)
                    if (mediumRock != null) { from = second; madeKept = first; return ItemStack.OfBlock(mediumRock, 4); }
                    return default;
                }
                // a large rock and a medium rock: 4 Small Rocks, the large rock kept (user: "a large rock and a medium rock make 4
                // small rocks and you keep the large rock")
                int mrock = IsLying(craft[first], LyingShape.Rocks, 1) ? first : IsLying(craft[second], LyingShape.Rocks, 1) ? second : -1;
                if (rock >= 0 && mrock >= 0 && rock != mrock)
                {
                    var smallRock = LyingLike(LyingShape.Rocks, 0, craft[mrock].block);   // (of the broken one's stone)
                    if (smallRock != null) { from = mrock; madeKept = rock; return ItemStack.OfBlock(smallRock, 4); }
                }
                // scrap metal beaten apart with a large rock (2026-10-28, user: "Lets make scrape metel pieces small medium and large";
                // chose "Break down / combine"): a Large Scrap into 2 Medium Scrap, a Medium Scrap into 2 Small Scrap - the rock kept
                // (worn as when knapping flint). Two of a size beaten back together with the rock make one of the next (below, n == 3).
                if (rock >= 0)
                {
                    int other = rock == first ? second : first;
                    for (int sz = 2; sz >= 1; sz--)
                        if (IsLying(craft[other], LyingShape.Scrap, sz))
                        {
                            var smaller = LyingBlock(LyingShape.Scrap, sz - 1);
                            if (smaller != null) { from = other; madeKept = rock; return ItemStack.OfBlock(smaller, 2); }
                        }
                    // a scrap plate the same (2026-11-08 20:27, user: "Ok lets have the large scrap plate breck in to 4 medium scrap plates and medium
                    // break in to 2 small scrap plates"): a Large Scrap Plate into 4 Medium, a Medium into 2 Small - the rock kept
                    for (int sz = 2; sz >= 1; sz--)
                        if (IsLying(craft[other], LyingShape.ScrapPlate, sz))
                        {
                            var smaller = LyingBlock(LyingShape.ScrapPlate, sz - 1);
                            if (smaller != null) { from = other; madeKept = rock; return ItemStack.OfBlock(smaller, 2); }   // (a Large into 2 Medium, so 4 Small in all, since (2026-11-24 00:53, user: "lets make the Large Iron Scrap Plate break in to 2 Medium Iron Scrap Plate and have it model reflect that and have it break down in to 4 Small Iron Scrap Plate"); into 4 Medium till then)
                        }
                    // a rot iron plate or stick too, as their scrap (2026-11-18 16:22): a plate into 4 medium, a medium into 2 small; a stick into 3 medium,
                    // a medium into 3 small - the rock kept
                    if (RotIronPiece.Smaller(craft[other].kind, out var rk, out int rn)) { from = other; madeKept = rock; return ItemStack.Of(rk, rn); }
                    // and a scrap blade (20:34, user: "Lets have the large scrap blade able to be broken down in to 3 medium pieces a midium piece in to
                    // 3 small pieces"): a Large Scrap Blade into 3 Medium, a Medium into 3 Small - the rock kept
                    for (int sz = 2; sz >= 1; sz--)
                        if (IsLying(craft[other], LyingShape.ScrapBlade, sz))
                        {
                            var smaller = LyingBlock(LyingShape.ScrapBlade, sz - 1);
                            if (smaller != null) { from = other; madeKept = rock; return ItemStack.OfBlock(smaller, 3); }
                        }
                }
                int flint = IsLying(craft[first], LyingShape.Flint, 2) ? first : IsLying(craft[second], LyingShape.Flint, 2) ? second : -1;
                if (rock >= 0 && flint >= 0 && rock != flint)
                {
                    var medium = LyingBlock(LyingShape.Flint, 1);
                    if (medium != null) { from = flint; madeKept = rock; return ItemStack.OfBlock(medium, 3); }
                }
                // and a large rock with a medium flint: 3 Small Flints, the rock again kept (2026-10-26, user: "make a large rock and
                // a medium flint make 3 small flints and you keep the large rock")
                int mid = IsLying(craft[first], LyingShape.Flint, 1) ? first : IsLying(craft[second], LyingShape.Flint, 1) ? second : -1;
                if (rock >= 0 && mid >= 0 && rock != mid)
                {
                    var small = LyingBlock(LyingShape.Flint, 0);
                    if (small != null) { from = mid; madeKept = rock; return ItemStack.OfBlock(small, 3); }
                }
            }
            return default;
        }
        /// <summary>An axe, for splitting and hewing on the grid: the Flint Axe or the Iron Scrap Axe (2026-11-12).</summary>
        static bool IsAxe(ItemKind k) => k == ItemKind.FlintAxe || k == ItemKind.ScrapAxe;
        static bool IsLying(ItemStack s, LyingShape shape, int size) =>
            !s.IsEmpty && s.kind == ItemKind.Block && s.block != null && s.block.lying == shape && s.block.lyingSize == size;
        // the block of a lying thing of this shape and size (a Medium Flint, say), from the world's blocks
        // the block of a lying thing of this shape and size of the same stuff as like - an Old Stone rock broken gives Old Stone rocks (2026-10-31); any of
        // that shape and size if there's none
        static BlockType LyingLike(LyingShape shape, int size, BlockType like)
        {
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return null;
            string f = ItemIconArt.RockFamily(like);
            return w.registry.blocks.Find(b => b != null && b.lying == shape && b.lyingSize == size && ItemIconArt.RockFamily(b) == f) ?? LyingBlock(shape, size);
        }
        static BlockType LyingBlock(LyingShape shape, int size)
        {
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return null;
            return w.registry.blocks.Find(b => b != null && b.lying == shape && b.lyingSize == size);
        }
        // a click on what's made: it's taken up onto the cursor (or onto the same already there, if there's room), one of what
        // it's made from used up. Shift-click: made over and over, straight into the hotbar and the pack, while they're
        // there to make it from and there's room for it
        void TakeMade(bool all)
        {
            var made = Made(out int from);
            if (made.IsEmpty || from < 0) return;
            if (all)
            {
                if (!carried.IsEmpty) return;
                for (int times = 0; times < 1000; times++)
                {
                    made = Made(out from);
                    if (made.IsEmpty || from < 0) break;
                    int rest = StowHere(made, false);
                    if (rest >= made.count) { Note("your pack is full"); break; }
                    UseUp(from);
                    if (rest > 0) { carried = made.With(rest); carriedFrom = -1; Note("your pack is full"); break; }   // (what didn't fit: on the cursor)
                }
                return;
            }
            if (carried.IsEmpty) { carried = made; carriedFrom = -1; }
            else if (carried.Same(made) && carried.count + made.count <= carried.Max) carried.count += made.count;
            else return;   // (something else, or no room, on the cursor)
            UseUp(from);
        }

        // one of what it was made from used up: that cell's, or (FromAll) one from every cell on the grid
        void UseUp(int from)
        {
            for (int k = 0; k < CraftMax; k++)
            {
                if (from != FromAll && k != from) continue;
                if (k == madeSpare) continue;   // (kept as it is)
                if (craft[k].IsEmpty) continue;
                craft[k].count--;
                if (craft[k].count <= 0) craft[k] = default;
            }
            // a tool used on the grid and kept (the axe splitting a log): worn by 1 each time - worn out, it falls apart there,
            // as in the hand (2026-10-26)
            // a Rot Iron Chisel cut with and kept: worn by 1 (2026-11-18)
            if (madeChisel >= 0 && madeChisel < CraftMax && !craft[madeChisel].IsEmpty)
            {
                craft[madeChisel] = Durability.WearChisel(craft[madeChisel], 1, out bool chBroke);
                if (chBroke) { Note("your rot iron chisel broke"); Durability.Snap(transform.position + Vector3.up * 1.2f); }
            }
            madeChisel = -1;
            if (madeTool >= 0 && madeTool < CraftMax && !craft[madeTool].IsEmpty && Durability.Wears(craft[madeTool].kind))
            {
                ref var t = ref craft[madeTool];
                if (t.life == 0) t.life = (ushort)Durability.Usual(t.kind);
                t.wear = (ushort)Mathf.Min(t.life, t.wear + 1);
                if (t.wear >= t.life)
                {
                    string was = t.Name;
                    t = Durability.Remains(t);
                    Note(t.IsEmpty ? "your " + was.ToLowerInvariant() + " broke"
                        : t.count > 1 ? "your " + was.ToLowerInvariant() + " fell apart - its head smashed into " + t.count + " " + t.Name.ToLowerInvariant() + "s"
                        : "your " + was.ToLowerInvariant() + " fell apart - the " + t.Name.ToLowerInvariant() + " is left");
                    Durability.Snap(transform.position + Vector3.up * 1.2f);
                }
            }
            madeTool = -1;
            madeSpare = -1;
            // a Sewing Kit sewn with: its string drawn off (2026-11-15 - Sewing)
            if (madeKit >= 0 && madeKit < CraftMax && !craft[madeKit].IsEmpty && Sewing.IsKit(craft[madeKit].kind))
            {
                craft[madeKit] = Sewing.Drawn(craft[madeKit], kitDraw);
                craft[madeKit] = Sewing.NeedleWorn(craft[madeKit], out bool needleBroke);   // (its needle worn by 1 - broken, it's a spool again: 2026-11-18 21:38)
                if (needleBroke) { Note("the needle broke - the string is still on the spool"); Durability.Snap(transform.position + Vector3.up * 1.2f); }
            }
            madeKit = -1; kitDraw = 0;
            // a Large Flint or Large Rock worked with and kept: worn by GridWear - worn out, one of it breaks (the flint into Small
            // Flints, the rock into Medium Rocks), left in its place if it was the last, else put in the pack (2026-10-26)
            foreach (int kept in new[] { madeKept, madeKept2 })
            if (kept >= 0 && kept < CraftMax && !craft[kept].IsEmpty && Durability.GridLife(craft[kept]) > 0)
            {
                ref var k = ref craft[kept];
                int life = Durability.GridLife(k);
                // (a used one doesn't stack - 00:49: the one worked with stays in its cell, worn, on its own; the rest, fresh, go to
                // the pack, or are thrown down if there's no room)
                var fresh = k.count > 1 ? k.With(k.count - 1) : default;
                if (!fresh.IsEmpty) { fresh.wear = 0; k.count = 1; }
                k.wear = (ushort)Mathf.Min(life, k.wear + Durability.GridWear);   // (worn first: the fresh ones then can't stack back onto it)
                if (!fresh.IsEmpty)
                {
                    int left = Add(fresh);   // (creative keeps them too since 2026-11-02)
                    if (left > 0) DroppedItems.Throw(fresh.With(left), Eye);
                }
                if (k.wear >= life)
                {
                    string was = k.Name.ToLowerInvariant();
                    var bits = Durability.GridBroken(k);
                    k.count--; k.wear = 0;
                    if (k.count <= 0) k = bits;
                    else if (!bits.IsEmpty)
                    {
                        int rest = Add(bits);
                        if (rest > 0) DroppedItems.Throw(bits.With(rest), Eye);
                    }
                    Note(bits.IsEmpty ? "your " + was + " broke" : "your " + was + " broke into " + bits.count + " " + bits.Name.ToLowerInvariant() + "s");
                    Durability.Snap(transform.position + Vector3.up * 1.2f);
                }
            }
            madeKept = -1; madeKept2 = -1;
        }

        // a click on a plain place that holds a stack (the making grid): pick up (all, or half with one),
        // put down (all, or just one with one), add to the same, or change places with something else
        void CellClick(ref ItemStack s, int id, bool one)
        {
            if (carried.IsEmpty)
            {
                if (s.IsEmpty) return;
                int take = one ? (s.count + 1) / 2 : s.count;
                carried = s.With(take); carriedFrom = id;
                s.count -= take;
                if (s.count <= 0) s = default;
                return;
            }
            carried = carried.Doused;   // (a lit torch goes out, set down among the rest)
            if (s.IsEmpty)
            {
                int n = one ? 1 : carried.count;
                s = carried.With(n); carried.count -= n;
            }
            else if (s.Same(carried))
            {
                int n = Mathf.Min(one ? 1 : carried.count, s.Max - s.count);
                s.count += n; carried.count -= n;
            }
            else if (!one) { var t = s; s = carried; carried = t; carriedFrom = id; return; }
            if (carried.count <= 0) { carried = default; carriedFrom = -1; }
        }

        void Turn(int by)
        {
            // to the next or the last page, at its top
            int was = viewRow;
            int np = NextPackPage(page, by > 0 ? 1 : -1);   // (the next or last page, from its top - not the catalogue's, which has its own tablet)
            if (np < 0) return;
            viewRow = np * pageRows;
            if (viewRow != was) packTurn.Start(was, viewRow);   // (turning from the rows showing to the rows coming)
            hovered = -1;
        }

        void HandleClicks(Keyboard kb, Mouse mouse)
        {
            if (SlidingIn) { hovered = -1; hoverArrow = 0; hoverTopArrow = 0; hoverScroll = 0; hoverReset = false; return; }   // (nothing's where it'll be yet)
            var l = new Layout(Screen.width, Screen.height);
            Vector2 mp = mouse.position.ReadValue();
            mp.y = Screen.height - mp.y;   // (the GUI counts down from the top)
            // turning the page: the arrows, the mouse wheel, A / D or the arrow keys
            // (an arrow is only there while there's a page that way)
            hoverArrow = NextPackPage(page, -1) >= 0 && l.LeftArrow.Contains(mp) ? -1 : NextPackPage(page, 1) >= 0 && l.RightArrow.Contains(mp) ? 1 : 0;
            // creative: the death count's reset button, under the tablets by the hotbar
            hoverReset = Endless && PlayerStats.Instance != null && DeathResetRect(new Hud(Screen.width, Screen.height)).Contains(mp);
            if (hoverReset && mouse.leftButton.wasPressedThisFrame) { PlayerStats.Instance.ResetDeaths(); return; }
            hoverScroll = !Endless ? 0 : viewRow > PageTopRow && l.UpArrow.Contains(mp) ? -1 : viewRow < PageLastViewRow && l.DownArrow.Contains(mp) ? 1 : 0;
            if (mouse.leftButton.wasPressedThisFrame && hoverScroll != 0)   // (creative: a row up or down the page)
            {
                viewRow = Mathf.Clamp(viewRow + hoverScroll, PageTopRow, PageLastViewRow);
                hovered = -1; packTurn.from = -1;
                return;
            }
            // the catalogue's tablet: its arrows, a kind's word (straight to its first page), the wheel over it
            // creative's side tablet: the lip's arrows turn between the catalogue and the WORLD tablet
            hoverSideArrow = !Endless ? 0 : l.SideLeft.Contains(mp) ? -1 : l.SideRight.Contains(mp) ? 1 : 0;
            if (hoverSideArrow != 0 && mouse.leftButton.wasPressedThisFrame)
            {
                sidePage = (sidePage + SideNames.Length + hoverSideArrow) % SideNames.Length;
                hovered = -1;
                return;
            }
            hoverWorldDay = -1; hoverWorldBtn = 0;
            if (Endless && sidePage == 1 && BlockWorld.Instance != null && l.worldTablet.Contains(mp))   // (the WORLD tablet: no slots on it)
            {
                var w = BlockWorld.Instance;
                int year = CalYear(w);
                for (int d = 0; d < Calendar.DaysPerYear && hoverWorldDay < 0; d++) if (l.WorldDay(d).Contains(mp)) hoverWorldDay = d;
                if (year > 1 && l.YearLeft.Contains(mp)) hoverWorldBtn = 1;
                else if (l.YearRight.Contains(mp)) hoverWorldBtn = 2;
                else if (ChunkHeat.WorldShift > -10f && l.WarmDown.Contains(mp)) hoverWorldBtn = 3;
                else if (ChunkHeat.WorldShift < 10f && l.WarmUp.Contains(mp)) hoverWorldBtn = 4;
                else if (ChunkHeat.WorldShift != 0f && l.WarmReset.Contains(mp)) hoverWorldBtn = 5;
                for (int i = 0; i <= Weather.Kinds.Length && hoverWorldBtn == 0; i++) if (l.WeatherBtn(i).Contains(mp)) hoverWorldBtn = 10 + i;   // (the weather)
                hovered = -1;
                float ww = mouse.scroll.ReadValue().y;
                if (ww != 0f) { calYear = Mathf.Max(1, year + (ww < 0f ? 1 : -1)); return; }   // (the wheel over it: the year)
                if (!mouse.leftButton.wasPressedThisFrame) return;
                if (hoverWorldDay >= 0)
                {
                    w.dayCount = (year - 1) * Calendar.DaysPerYear + hoverWorldDay;   // (the same time of day)
                    calYear = -1;
                    Say("the world is at " + Calendar.Date(w.dayCount) + ", " + Calendar.SeasonName(w.dayCount));
                }
                else if (hoverWorldBtn == 1) calYear = year - 1;
                else if (hoverWorldBtn == 2) calYear = year + 1;
                else if (hoverWorldBtn == 3) ChunkHeat.WorldShift = Mathf.Max(-10f, Mathf.Round(ChunkHeat.WorldShift) - 1f);
                else if (hoverWorldBtn == 4) ChunkHeat.WorldShift = Mathf.Min(10f, Mathf.Round(ChunkHeat.WorldShift) + 1f);
                else if (hoverWorldBtn == 5) ChunkHeat.WorldShift = 0f;
                else if (hoverWorldBtn >= 10)
                {
                    Weather.Forced = hoverWorldBtn == 10 ? null : Weather.Kinds[hoverWorldBtn - 11];
                    Say(Weather.Forced == null ? "the weather goes as the days have it: today " + Weather.Now.name.ToLowerInvariant() : "the weather is held: " + Weather.Forced.name.ToLowerInvariant());
                }
                return;
            }
            hoverCatArrow = 0; hoverCatTab = -1;
            if (Endless && sidePage == 0 && CatPages > 0)
            {
                catPage = Mathf.Clamp(catPage, 0, CatPages - 1);
                hoverCatArrow = catPage > 0 && l.CatLeftArrow.Contains(mp) ? -1 : catPage < CatPages - 1 && l.CatRightArrow.Contains(mp) ? 1 : 0;
                for (int i = 0; i < catKinds.Count; i++) if (l.CatTab(i, catKinds.Count).Contains(mp)) { hoverCatTab = i; break; }
                int catTurn = mouse.leftButton.wasPressedThisFrame ? hoverCatArrow : 0;
                float cw = mouse.scroll.ReadValue().y;
                bool overCat = l.catTablet.Contains(mp);
                if (overCat && cw != 0f) catTurn = cw < 0f ? 1 : -1;
                if (catTurn != 0) { catPage = Mathf.Clamp(catPage + catTurn, 0, CatPages - 1); hovered = -1; return; }
                if (overCat && cw != 0f) return;   // (at its end: the wheel does nothing else)
                if (mouse.leftButton.wasPressedThisFrame && hoverCatTab >= 0) { catPage = catKinds[hoverCatTab].first; hovered = -1; return; }
            }
            hoverTopArrow = topPage > 0 && l.TopLeftArrow.Contains(mp) ? -1 : topPage < TopPages - 1 && l.TopRightArrow.Contains(mp) ? 1 : 0;
            // the pages above the pack: their own arrows, or the wheel with the pointer over them
            int topTurn = 0;
            if (mouse.leftButton.wasPressedThisFrame && hoverTopArrow != 0) topTurn = hoverTopArrow;
            float wheel = mouse.scroll.ReadValue().y;
            if (l.Worn.Contains(mp)) { if (wheel < 0f) topTurn = 1; else if (wheel > 0f) topTurn = -1; wheel = 0f; }
            if (topTurn != 0) { TurnTop(topTurn); return; }
            int turn = 0;
            if (mouse.leftButton.wasPressedThisFrame && hoverArrow != 0) turn = hoverArrow;
            // in creative the wheel scrolls the page showing a row at a time
            if (pageRows > PackRows && wheel != 0f)   // (never now: creative's pages are three rows, as survival's - the wheel turns them)
            {
                int was = viewRow;
                viewRow = Mathf.Clamp(viewRow + (wheel < 0f ? 1 : -1), PageTopRow, PageLastViewRow);
                if (viewRow != was) { hovered = -1; packTurn.from = -1; }
                return;
            }
            if (wheel < 0f) turn = 1; else if (wheel > 0f) turn = -1;
            if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) turn = -1;
            if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) turn = 1;
            if (turn != 0) { Turn(turn); return; }

            int over = -1;
            for (int i = 0; i < HandSlots; i++) if (l.Slot(i).Contains(mp)) { over = i; break; }
            if (over < 0 && l.LeftHandSlot.Contains(mp)) over = GearView + (int)Gear.LeftHand;
            if (over < 0 && WearingBelt) { var hud = new Hud(Screen.width, Screen.height); for (int k = 0; k < BeltSlots; k++) if (hud.BeltSlot(k).Contains(mp)) { over = BeltView + k; break; } }
            if (over < 0)
            {
                // a big thing carried is held by its middle: where it goes in the pack is the slot its
                // anchor (top-left cell) is over, as it's drawn round the pointer (else the pointer's own)
                var ap = CarriedAnchorPoint(mp, l);
                for (int i = HotbarSize; i < Size; i++) if (l.Slot(i).Contains(ap)) { over = i; break; }
                if (over < 0 && ap != mp)
                    for (int i = HotbarSize; i < Size; i++) if (l.Slot(i).Contains(mp)) { over = i; break; }
            }
            if (over < 0 && Endless && sidePage == 0 && CatPages > 0)   // (the catalogue's tablet, while it's the one showing)
                for (int k = 0; k < CatSheet; k++) if (CatSlot(k) < catTo && l.CatSlot(k).Contains(mp)) { over = CatView + k; break; }
            if (over < 0 && topPage == 0)
                for (int g = 0; g < GearCount; g++) if (g != (int)Gear.LeftHand && l.GearSlot(g).Contains(mp)) { over = GearView + g; break; }
            if (over < 0 && topPage >= 1 && atBox)
            {
                // a Crude Box's 9 x 3 (the page showing - each top page after what you wear is one of its two): a big thing carried is held by
                // its middle, as over the pack
                var ap = CarriedAnchorPoint(mp, l);
                int k0 = Mathf.Min(topPage - 1, BPages - 1) * BPage;   // (a crucible's one 3 x 3 - 2026-11-08 20:30)
                for (int k = k0; k < k0 + BPage && over < 0; k++) if (BoxCell(l, k).Contains(ap)) over = BoxView + k;
                for (int k = k0; k < k0 + BPage && over < 0 && ap != mp; k++) if (BoxCell(l, k).Contains(mp)) over = BoxView + k;
            }
            if (over < 0 && topPage == 1 && atFurnace)   // (a Crude Furnace's three places - 2026-11-07)
            {
                // its fuel 3 x 3 as the pack's and the campfire's since 17:05: a big thing carried is held by its middle
                var ap = FireAnchorPoint(mp, l);
                for (int k = 0; k < FurnaceStore.FuelCells && over < 0; k++) if (FireCell(l, k).Contains(ap)) over = FurnView + FurnaceStore.Fuel + k;
                for (int k = 0; k < FurnaceStore.FuelCells && over < 0 && ap != mp; k++) if (FireCell(l, k).Contains(mp)) over = FurnView + FurnaceStore.Fuel + k;
                for (int k = 0; k < FurnaceStore.Places && over < 0; k++) if (!FurnaceStore.IsFuel(k) && FurnSlot(l, k).Contains(mp)) over = FurnView + k;
            }
            if (over < 0 && topPage == 1 && !atBox && !atFurnace)
            {
                if (atFire)
                {
                    // a campfire's 3 x 3 void: a big thing carried is held by its middle, as over the pack
                    var ap = FireAnchorPoint(mp, l);
                    for (int k = 0; k < CraftMax && over < 0; k++) if (FireCell(l, k).Contains(ap)) over = CraftView + k;
                    for (int k = 0; k < CraftMax && over < 0 && ap != mp; k++) if (FireCell(l, k).Contains(mp)) over = CraftView + k;
                }
                else
                {
                    for (int i = 0; i < CraftCells; i++) { int k = CraftCell(i); if (l.CraftSlot(k).Contains(mp)) { over = CraftView + k; break; } }
                    if (over < 0 && l.CraftOutput.Contains(mp)) over = CraftView + CraftOut;
                }
            }
            hovered = over;
            // the campfire's rig: its own place beside the fire pit, and (with one on) the meat places on it (2026-11-02 - CampfireRigs); kept
            // apart from hovered, whose numbers all lead somewhere in the pack
            rigHover = -1;
            if (over < 0 && atFire && topPage == 1 && OpenFire != null && FireRigSlot(l).Contains(mp)) rigHover = CampfireRigs.Places;   // (its own place, on the fire page)
            if (over < 0 && atFire && topPage == 1 && OpenFire != null) for (int i = 0; i < 2; i++) if (FireSideSlot(l, i).Contains(mp)) rigHover = SideSlotHover + i;   // (the places above and below it: nothing yet)
            if (over < 0 && atFire && topPage == 1 && OpenFire != null) for (int i = 0; i < Campfires.PitPlaces; i++) if (FirePitCell(l, i).Contains(mp)) rigHover = PitHover + i;   // (its fire pit's 2 x 2 - 2026-11-08 03:59)
            if (over < 0 && atFire && topPage == RigPage && OpenFire != null && OpenFire.rig != CampfireRigs.None)
                for (int j = CampfireRigs.Places - 1; j >= 0; j--)
                    if (RigRect(l, j).Contains(mp)) { rigHover = j; break; }
            // R turns a big thing a quarter round, clockwise: the one carried, or the one under the pointer in your pack
            // (2026-10-26, user: "make it so you can rotate items in the inventory")
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                if (!carried.IsEmpty) { if (ShapeOf(carried) != null) carried.turn = (byte)((carried.turn + 1) & 3); return; }
                if (over >= HotbarSize && over < Size) { int si = SlotOf(over); if (si < slots.Length && !InCatalog(si)) TurnInPlace(si); return; }
            }
            if (over < 0 && rigHover >= 0)
            {
                bool rShift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
                RigClick(rigHover, mouse.leftButton.wasPressedThisFrame, mouse.rightButton.wasPressedThisFrame, rShift);
                return;
            }
            if (over < 0)
            {
                // off the tablets: what's carried is thrown out (left click all of it, right click one)
                bool lClick = mouse.leftButton.wasPressedThisFrame, rClick = mouse.rightButton.wasPressedThisFrame;
                if (!carried.IsEmpty && (lClick || rClick) && OutsideTablets(l, mp)) ThrowCarried(rClick);
                return;
            }
            int at = IdOf(over);
            if (at < GearBase && InCatalog(at)) { CatalogClick(kb, mouse, at); return; }

            if (carried.IsEmpty && at < GearBase)
                for (int n = 0; n < HandSlots; n++)
                    if (kb[Key.Digit1 + n].wasPressedThisFrame)
                    {
                        if (IsBigHere(at) || (InPack(at) && ShapeOf(slots[n]) != null)) { Note("it won't fit that way - carry it there"); return; }
                        (slots[at], slots[n]) = (slots[n], slots[at]);
                        return;
                    }

            bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            if (at >= FurnBase) { FurnClick(at - FurnBase, mouse, shift); return; }   // (the open Crude Furnace's places - 2026-11-07)
            if (at >= BoxBase) { BoxClick(at - BoxBase, mouse, shift); return; }   // (the open Crude Box's 9 x 3 - 2026-11-07)
            if (at >= BeltBase)
            {
                // a belt slot: one place, anything goes in it (as a hotbar slot); shift-click puts it away in the pack
                var belt = Belt;
                if (belt == null) return;
                int k = at - BeltBase;
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (shift && carried.IsEmpty)
                    {
                        int rest = StowHere(belt[k], false);
                        if (rest <= 0) belt[k] = default; else { belt[k].count = rest; Note("your pack is full"); }
                    }
                    else CellClick(ref belt[k], at, false);
                }
                else if (mouse.rightButton.wasPressedThisFrame) CellClick(ref belt[k], at, true);
                return;
            }
            if (at >= CraftBase && atFire && at - CraftBase < CraftMax) { FireClick(at - CraftBase, mouse, shift); return; }   // (a campfire's 3 x 3)
            if (at >= CraftBase)
            {
                int k = at - CraftBase;
                if (k >= CraftMax)
                {
                    if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame) TakeMade(shift && mouse.leftButton.wasPressedThisFrame);
                    return;
                }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (shift && carried.IsEmpty)
                    {
                        // shift-click: back into the hotbar or the pack
                        int rest = StowHere(craft[k], false);
                        if (rest <= 0) craft[k] = default; else { craft[k].count = rest; Note("your pack is full"); }
                    }
                    else CellClick(ref craft[k], at, false);
                }
                else if (mouse.rightButton.wasPressedThisFrame) CellClick(ref craft[k], at, true);
                return;
            }
            if (at >= GearBase)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
                    if (shift && carried.IsEmpty) TakeOff(at - GearBase);
                    else WornClick(at - GearBase, mouse.rightButton.wasPressedThisFrame);
                }
                return;
            }
            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (shift && carried.IsEmpty) { if (atBox && at < GearBase) BoxIn(at); else if (atFurnace && at < GearBase) FurnIn(at); else QuickMove(at); }   // (a box open: into the box)
                else LeftClick(at);
            }
            else if (mouse.rightButton.wasPressedThisFrame) RightClick(at);
        }

        // a place worn holds one thing, and only what fits it (the left hand: a stack of blocks, handled like a slot)
        void WornClick(int g, bool one = false)
        {
            if (g == (int)Gear.LeftHand && (!carried.IsEmpty || !gear[g].IsEmpty))   // (the left hand handled like a slot for anything - 2026-11-18 23:10)
            {
                ref var h = ref gear[g];
                if (carried.IsEmpty)
                {
                    int take = one ? (h.count + 1) / 2 : h.count;   // (a right click: half)
                    carried = h.With(take); carriedFrom = GearBase + g;
                    if ((h.count -= take) <= 0) h = default;
                    return;
                }
                if (h.IsEmpty) { int n = one ? 1 : carried.count; h = carried.With(n); carried.count -= n; }
                else if (h.Same(carried)) { int n = Mathf.Min(one ? 1 : carried.count, h.Max - h.count); h.count += n; carried.count -= n; }
                else if (!one) { var t = h; h = carried; carried = t; carriedFrom = GearBase + g; return; }
                if (carried.count <= 0) carried = default;
                return;
            }
            ref var w = ref gear[g];
            if (carried.IsEmpty)
            {
                if (w.IsEmpty) return;
                if (g == (int)Gear.Backpack) { carried = PackUp(); carriedFrom = GearBase + g; return; }   // (taking what's on its page with it)
                carried = w; carriedFrom = GearBase + g; w = default;
                return;
            }
            if (!Fits((Gear)g, carried)) { Note("that isn't worn there"); return; }
            if (w.IsEmpty) { w = carried.With(1); if (--carried.count <= 0) carried = default; }
            else if (carried.count == 1 && !w.Same(carried)) { var t = w; w = carried; carried = t; carriedFrom = GearBase + g; }
        }

        // shift-click on something worn: back into the hotbar or the pack
        void TakeOff(int g)
        {
            if (gear[g].IsEmpty) return;
            if (g == (int)Gear.Backpack && backpackPage)
            {
                // packed up (what's on its page goes into it, and the page with it), then put away
                var bp = PackUp();
                if (StowHere(bp) > 0) { gear[g] = bp; SyncBackpack(); Note("your pack is full"); }
                return;
            }
            int rest = StowHere(gear[g]);   // (the left hand's blocks: as many as fit go)
            if (rest <= 0) gear[g] = default;
            else { gear[g].count = rest; Note("your pack is full"); }
        }

        // string put on a spool or a Sewing Kit (one alone in its slot): wound on, as much as it has room for (one: just one) - the rest of it
        // still carried (2026-11-15 18:11, user: "Ok lets make the spool able to hold up to 72 units of string by simply puttin them on top of it
        // in the invintory" - Sewing). True when it was string on a spool, wound or not.
        // And a needle (Bone or Wooden) put on a spool the same way: pushed through it, the spool a Sewing Kit - one needle off what you carry
        // (18:14, user: "Lets make it so u can add needles to it the same way").
        bool WindOnto(int i, bool one)
        {
            if (carried.IsEmpty) return false;
            bool needle = Sewing.IsNeedle(carried.kind);
            if (!needle && Sewing.StringOf(carried.kind) == 0) return false;
            int a = AnchorOf(i);
            if (a < 0 || a >= slots.Length || !Sewing.Is(slots[a].kind) || slots[a].IsEmpty) return false;
            if (needle)
            {
                if (Sewing.IsKit(slots[a].kind)) { Note("it has a needle already"); return true; }
                if (slots[a].count > 1) { Note("take one spool off the stack to put a needle to it"); return true; }
                slots[a] = Sewing.KitFrom(slots[a], carried);
                carried.count--;
                if (carried.count <= 0) { carried = default; carriedFrom = -1; }
                return true;
            }
            if (slots[a].count > 1) { Note("take one spool off the stack to wind it"); return true; }
            int n = Mathf.Min(one ? 1 : carried.count, Sewing.RoomFor(slots[a], carried.kind));
            if (n <= 0) { Note(Sewing.Held(slots[a]) >= Sewing.Holds ? "it's full" : "there isn't room on it for that much"); return true; }
            slots[a] = Sewing.WindOn(slots[a], carried.kind, n);
            carried.count -= n;
            if (carried.count <= 0) { carried = default; carriedFrom = -1; }
            return true;
        }

        void LeftClick(int i)
        {
            if (WindOnto(i, false)) return;   // (string or a needle on a spool - 2026-11-15)
            if (IsBigHere(i) || (InPack(i) && ShapeOf(carried) != null)) { BigClick(i, false); return; }
            ref var s = ref slots[i];
            if (carried.IsEmpty)
            {
                if (s.IsEmpty) return;
                carried = s; carriedFrom = i; s = default;
            }
            else if (s.IsEmpty) { s = carried; carried = default; }
            else if (s.Same(carried))
            {
                int n = Mathf.Min(carried.count, s.Max - s.count);
                s.count += n; carried.count -= n;
                if (carried.count <= 0) carried = default;
            }
            else { var t = s; s = carried; carried = t; carriedFrom = i; }
        }

        // a click in the pack where a big thing is, or is being put down (one: a right click - half
        // of a stack picked up, or one put down)
        void BigClick(int i, bool one)
        {
            if (carried.IsEmpty)
            {
                int a = AnchorOf(i);
                if (slots[a].IsEmpty) return;
                if (one && slots[a].count > 1)   // (half the stack; the rest stays where it is)
                {
                    int take = (slots[a].count + 1) / 2;
                    carried = slots[a].With(take); carriedFrom = a;
                    slots[a].count -= take;
                    return;
                }
                carriedFrom = a; carried = TakeAt(a);   // (all of it, from whichever slot it was clicked on)
                return;
            }
            if (InPack(i)) carried = carried.Doused;   // (a lit torch goes out in the pack)
            // onto a stack of the same: added to it
            int onto = AnchorOf(i);
            if (InPack(onto) && slots[onto].Same(carried))
            {
                int n = Mathf.Min(one ? 1 : carried.count, slots[onto].Max - slots[onto].count);
                slots[onto].count += n; carried.count -= n;
                if (carried.count <= 0) { carried = default; carriedFrom = -1; }
                return;
            }
            if (ShapeOf(carried) != null)
            {
                if (one && carried.count > 1)   // (just one put down, where it fits)
                {
                    var single = carried.With(1);
                    if (!FitsAt(single, i)) { Note("there's no room for it there"); return; }
                    PutAt(i, single);
                    carried.count--;
                    return;
                }
                // a big thing goes down with its top middle on the slot clicked: onto empty slots, or
                // in place of the one thing in its way (which is picked up instead)
                var fp = Footprint(carried, i);
                if (fp == null) { Note("there's no room for it there"); return; }
                int blocker = -1;
                foreach (int c in fp)
                {
                    if (Free(c)) continue;
                    int a = AnchorOf(c);
                    if (blocker >= 0 && blocker != a) { Note("there's no room for it there"); return; }
                    blocker = a;
                }
                var lifted = blocker >= 0 ? TakeAt(blocker) : default;
                PutAt(i, carried);
                carried = lifted; carriedFrom = lifted.IsEmpty ? -1 : blocker;
                return;
            }
            // something ordinary down on a big thing: they change places
            int at = AnchorOf(i);
            var big = TakeAt(at);
            slots[i] = carried;
            carried = big; carriedFrom = at;
        }

        void RightClick(int i)
        {
            if (WindOnto(i, true)) return;   // (one string, or a needle, on a spool - 2026-11-15)
            if (IsBigHere(i) || (InPack(i) && ShapeOf(carried) != null)) { BigClick(i, true); return; }
            ref var s = ref slots[i];
            if (carried.IsEmpty)
            {
                if (s.IsEmpty) return;
                int take = (s.count + 1) / 2;
                carried = s.With(take); carriedFrom = i;
                s.count -= take;
                if (s.count <= 0) s = default;
                return;
            }
            if (s.IsEmpty) { s = carried.With(1); carried.count--; }
            else if (s.Same(carried) && s.count < s.Max) { s.count++; carried.count--; }
            if (carried.count <= 0) carried = default;
        }

        // shift-click: on what you wear, one into the first empty place it fits; otherwise from the
        // hotbar into the page of the pack showing, or the pack down onto the hotbar
        void QuickMove(int i)
        {
            i = AnchorOf(i);
            var s = slots[i];
            if (s.IsEmpty) return;
            // something to wear goes straight on (the left hand is filled with F instead)
            for (int g = 0; g < GearCount; g++)
                if (g != (int)Gear.LeftHand && gear[g].IsEmpty && Fits((Gear)g, s))
                {
                    gear[g] = s.With(1);
                    if (ShapeOf(s) != null && InPack(i) && s.count <= 1) TakeAt(i);   // (a big thing: off all its slots)
                    else if (--slots[i].count <= 0) slots[i] = default;
                    return;
                }
            if (ShapeOf(s) != null)
            {
                // a big thing: onto stacks of the same over there first (torches), then the first free hotbar
                // slot, or into the first place on the page showing where its shape fits
                int start = InCatalog(ViewStart) ? HotbarSize + (viewRow % pageRows) * HotbarSize : ViewStart;   // (creative, on the catalogue: your own page)
                if (!InPack(i)) { slots[i] = slots[i].Doused; s = slots[i]; }   // (into the pack: a lit torch goes out)
                int f0 = InPack(i) ? 0 : start, f1 = InPack(i) ? HotbarSize : start + PackSize;
                for (int j = f0; j < f1 && slots[i].count > 0; j++)
                    if (j != i && slots[j].Same(s) && slots[j].count < s.Max)
                    {
                        int n = Mathf.Min(slots[i].count, s.Max - slots[j].count);
                        slots[j].count += n; slots[i].count -= n;
                    }
                if (slots[i].count <= 0) { TakeAt(i); return; }
                s = slots[i];
                if (InPack(i)) { for (int j = 0; j < HotbarSize; j++) if (Free(j)) { TakeAt(i); slots[j] = s; return; } }
                else
                {
                    for (int j = start; j < start + PackSize; j++) if (FitsAt(s, j)) { slots[i] = default; PutAt(j, s); return; }
                }
                Note("there's no room for it");
                return;
            }
            bool fromHotbar = i < HotbarSize;
            int pageStart = InCatalog(ViewStart) ? HotbarSize + (viewRow % pageRows) * HotbarSize : ViewStart;   // (creative, on the catalogue: your own page)
            int from = fromHotbar ? pageStart : 0, to = fromHotbar ? pageStart + PackSize : HotbarSize;
            for (int j = from; j < to && s.count > 0; j++)
                if (slots[j].Same(s) && slots[j].count < s.Max)
                {
                    int n = Mathf.Min(s.count, s.Max - slots[j].count);
                    slots[j].count += n; s.count -= n;
                }
            for (int j = from; j < to && s.count > 0; j++)
                if (Free(j)) { slots[j] = s; s.count = 0; }
            slots[i] = s.count > 0 ? s : default;
        }

        // ------------------------------------------------------------ where things go on screen

        /// <summary>How much smaller than they'd otherwise be the inventory's tablets are drawn (2026-11-08 02:53, user: "lets shrink and
        /// center all of the ui"). It scales everything on them together, so it all stays in proportion.</summary>
        const float TabletShrink = 0.8f;

        struct Layout
        {
            public float u, slot, gap, px, cell;
            public Rect tablet;      // the pack's tablet
            public Rect topTablet;   // what you wear (or making): a tablet of its own, above the pack's
            float left, wornTop, packTop;
            Hud hud;   // (the hotbar, along the bottom of the screen: not part of the tablet)
            public float titleY, wornGrooveY, nameY;
            public Rect LeftArrow, RightArrow;   // either side of the pack, for turning its pages
            public Rect TopLeftArrow, TopRightArrow;   // either side of the pages above it (what you wear, making)
            public Rect UpArrow, DownArrow;   // creative: above and below the pack's right arrow, scrolling it a row
            public Rect catTablet;   // creative: the catalogue's tablet, to the right of the other two, as tall as both
            public Rect CatGrid, CatLeftArrow, CatRightArrow;   // (its void, a whole page; its arrows either side)
            public float catCell, catTabsY;   // (a place in it; where the kinds' words start)
            public Rect worldTablet;   // creative: the WORLD tablet - in the same place as the catalogue's, the two taking turns (2026-11-07)
            public Rect SideLip, SideLeft, SideRight, SideLabel;
            public Rect inspect;   // the inspection plate, to the right of the pack (survival and creative - 2026-11-07)   // creative: the lip under that place, its arrows and the showing one's name
            float wLeft, wRowW, wTop, wDay, wMonthH, wGapY, wYearY, wWarmY, wWeatherY;   // (its calendar's left, width, first month's top, a day's size,
                                                                              //  a month's label, the gap between month rows, the year row, the warmth row)

            // Two tablets, top to bottom: what you wear (or making), and the pack with the name of what's
            // pointed at under it; each has its page marks along its top. They sit in the space above the
            // hotbar, which stays where it is along the bottom of the screen.
            public Layout(float w, float h)
            {
                // (the HUD size setting makes the tablets bigger or smaller too - but never so big that
                // they don't fit in the room above the hotbar: there they stop growing)
                hud = new Hud(w, h);
                float cell1 = (HotbarSize * 58f + (HotbarSize - 1) * 10f) / HotbarSize;
                float height1 = 34f * 0.7f + 26f + WornRows * cell1 + 34f * 0.6f + 16f + 34f * 0.7f + 26f + PackRows * cell1 + 48f + 34f * 0.3f + 12f;
                u = Mathf.Min(HudSize.ScreenUnit(h) * HudSize.Scale, Mathf.Max(0.3f, hud.Top / height1));
                u = Mathf.Min(u, Mathf.Max(0.3f, (w - 40f) / (Endless ? 1850f : 1150f)));   // (no gaps between them now)
                u *= TabletShrink;   // (all of it a size smaller - 2026-11-08 02:53)   // (room across: the inspection plate (~430 u) right of the pack (~710 u), and in creative the side tablet left of it)
                slot = Mathf.Round(58f * u);   // a hotbar slot, cut in on its own
                gap = Mathf.Round(10f * u);    // the stone between hotbar slots
                float row = HotbarSize * slot + (HotbarSize - 1) * gap;
                cell = row / HotbarSize;       // a slot in the pack's void: the pack is as wide as the hotbar row
                px = Mathf.Max(1f, Mathf.Round(3f * u));   // one pixel of the stone, on screen
                float margin = Mathf.Round(34f * u), title = Mathf.Round(26f * u), name = Mathf.Round(48f * u);
                float side = Mathf.Round(54f * u);   // (room at either side for a page arrow, trimmed close)
                float width = side * 2f + row;
                // two tablets, one above the other with a gap between: what you wear (its page marks at its
                // top), and the pack (its page marks at its top)
                float topHeight = margin * 0.7f + title + WornRows * cell + margin * 0.6f;
                float packHeight = margin * 0.7f + title + PackRows * cell + name + margin * 0.3f;
                float split = 0f;   // (the top tablet sits right on the pack's: no gap - 2026-11-07 02:58, user: "lets get rid of that space in the middle"; was 16 u)
                float height = topHeight + split + packHeight;
                float above = hud.Top - Mathf.Round(12f * u);   // (the room above the hotbar and its bars)
                // (centred in the room above the hotbar, then slid down some towards it)
                float catGap = 0f;   // (the gap between the tablets side by side: none - they sit edge to edge, 2026-11-07 02:56, user: "slide all the plates next to each other no space in betwen"; was 24 u)
                float plateW = Mathf.Round(width * 0.6f);   // (the inspection plate's width)
                float lipRoom = Endless ? Mathf.Round(44f * u) : 0f;   // (creative: room under the slab for the side tablet's lip, hanging below it - 03:00)
                float x0 = Mathf.Round((w - ((Endless ? width * 2f + catGap : width) + catGap + plateW)) * 0.5f + (Endless ? width + catGap : 0f)),   // (creative: the side tablet on the left - 2026-11-07 02:25)
                      // (centred on the screen - 2026-11-08 02:53, user: "lets shrink and center all of the ui"; it was centred in the room over the
                      //  hotbar and slid 70 u down towards it. Still never down over the hotbar and its bars.)
                      y0 = Mathf.Round(Mathf.Clamp((h - height - lipRoom) * 0.5f, 0f, Mathf.Max(0f, above - height - lipRoom)));
                topTablet = new Rect(x0, y0, Mathf.Round(width), Mathf.Round(topHeight));
                tablet = new Rect(x0, Mathf.Round(y0 + topHeight + split), Mathf.Round(width), Mathf.Round(packHeight));
                left = tablet.x + side;
                titleY = topTablet.y + margin * 0.7f;
                wornTop = titleY + title;
                packTop = tablet.y + margin * 0.7f + title;
                wornGrooveY = packTop - Mathf.Round(14f * u);   // (where the pack's page marks are)
                nameY = packTop + PackRows * cell + Mathf.Round(8f * u);
                float aw = Mathf.Round(36f * u), ah = aw;   // (square buttons)
                float ay = packTop + PackRows * cell * 0.5f - ah * 0.5f;
                LeftArrow = new Rect(left - Mathf.Round(3f * u) - aw, ay, aw, ah);
                RightArrow = new Rect(left + row + Mathf.Round(3f * u), ay, aw, ah);
                float stack = Mathf.Round(8f * u);
                UpArrow = new Rect(RightArrow.x, ay - ah - stack, aw, ah);
                DownArrow = new Rect(RightArrow.x, ay + ah + stack, aw, ah);
                float ty = wornTop + WornRows * cell * 0.5f - ah * 0.5f;
                TopLeftArrow = new Rect(LeftArrow.x, ty, aw, ah);
                TopRightArrow = new Rect(RightArrow.x, ty, aw, ah);
                // the catalogue's tablet (creative): the kinds' words in two rows along its top, then a whole page of places (as many
                // rows as a creative page has), its page count under it, an arrow either side
                // (its lip along the bottom, under the tablet: the two tablets' turns)
                float lipH = Mathf.Round(44f * u), lipW = Mathf.Round(width * 0.62f);
                catTablet = new Rect(tablet.x - catGap - Mathf.Round(width), topTablet.y, Mathf.Round(width), tablet.yMax - topTablet.y);   // (as tall as the rest, the lip hanging under it - 03:00)
                SideLip = new Rect(Mathf.Round(catTablet.center.x - lipW * 0.5f), catTablet.yMax - Mathf.Round(4f * u), lipW, lipH + Mathf.Round(4f * u));
                float la = Mathf.Round(30f * u), lpad = Mathf.Round(10f * u), lay = Mathf.Round(SideLip.y + (SideLip.height - la) * 0.5f + 2f * u);
                SideLeft = new Rect(SideLip.x + lpad, lay, la, la);
                SideRight = new Rect(SideLip.xMax - lpad - la, lay, la, la);
                SideLabel = new Rect(SideLeft.xMax, lay, SideRight.x - SideLeft.xMax, la);
                catTabsY = Mathf.Round(catTablet.y + margin * 0.7f);
                float tabs = Mathf.Round(22f * u) * 2f + Mathf.Round(6f * u);
                float gridTop = catTabsY + tabs + Mathf.Round(12f * u);
                float room = catTablet.yMax - margin * 0.7f - Mathf.Round(22f * u) - gridTop;
                catCell = Mathf.Floor(Mathf.Min(cell, room / CreativePageRows));
                float gw = HotbarSize * catCell;
                CatGrid = new Rect(Mathf.Round(catTablet.center.x - gw * 0.5f), Mathf.Round(gridTop), gw, catCell * CreativePageRows);
                float cay = Mathf.Round(CatGrid.center.y - ah * 0.5f);
                CatLeftArrow = new Rect(CatGrid.x - Mathf.Round(3f * u) - aw, cay, aw, ah);
                CatRightArrow = new Rect(CatGrid.xMax + Mathf.Round(3f * u), cay, aw, ah);
                // the WORLD tablet (creative): its title, the year with an arrow either side, the four months two by two (each a 6 x 5
                // grid of days under its name), and the world's warmth along its foot
                worldTablet = catTablet;   // (the same place: they take turns)
                inspect = new Rect(tablet.xMax + catGap, topTablet.y, plateW, tablet.yMax - topTablet.y);
                wLeft = worldTablet.x + side; wRowW = row;
                wYearY = Mathf.Round(worldTablet.y + margin * 0.7f + title);
                wMonthH = Mathf.Round(22f * u); wGapY = Mathf.Round(14f * u);
                wTop = wYearY + ah + Mathf.Round(10f * u);
                float warmRoom = ah + Mathf.Round(30f * u);   // (the warmth row and the sky's reading under it)
                float weatherRoom = Mathf.Round(22f * u) * 2f + Mathf.Round(6f * u) + Mathf.Round(14f * u);   // (the weather's words, two rows - 03:08)
                float daysRoom = worldTablet.yMax - margin * 0.7f - warmRoom - weatherRoom - Mathf.Round(10f * u) - wTop - 2f * wMonthH - wGapY;
                wDay = Mathf.Floor(Mathf.Min(row / 13f, daysRoom / 10f));
                wWeatherY = Mathf.Round(wTop + 2f * (wMonthH + 5f * wDay) + wGapY + Mathf.Round(14f * u));
                wWarmY = Mathf.Round(wWeatherY + weatherRoom);
            }

            /// <summary>Day d (0 - 119) of the year on the WORLD tablet's calendar: Thaw and Ember along the top, Rot and Frost under them.</summary>
            public Rect WorldDay(int d)
            {
                int m = d / Calendar.DaysPerMonth, k = d % Calendar.DaysPerMonth;
                float gapX = wRowW - 12f * wDay;
                float x = wLeft + (m % 2) * (6f * wDay + gapX) + (k % 6) * wDay;
                float y = wTop + (m / 2) * (wMonthH + 5f * wDay + wGapY) + wMonthH + (k / 6) * wDay;
                return new Rect(Mathf.Round(x), Mathf.Round(y), wDay - 1f, wDay - 1f);
            }
            /// <summary>Where month m's name goes, over its days.</summary>
            public Rect WorldMonth(int m) => new Rect(Mathf.Round(wLeft + (m % 2) * (wRowW - 6f * wDay)), Mathf.Round(wTop + (m / 2) * (wMonthH + 5f * wDay + wGapY)), 6f * wDay, wMonthH);
            float WAw => Mathf.Round(36f * u);
            public Rect YearLeft => new Rect(wLeft, wYearY, WAw, WAw);
            public Rect YearRight => new Rect(wLeft + wRowW - WAw, wYearY, WAw, WAw);
            public Rect YearLabel => new Rect(wLeft + WAw, wYearY, wRowW - 2f * WAw, WAw);
            /// <summary>Weather choice i (0: as the day has it; 1 - 8: Weather.Kinds) along the WORLD tablet, five to a row.</summary>
            public Rect WeatherBtn(int i)
            {
                float tw = wRowW / 5f, th = Mathf.Round(22f * u), gap = Mathf.Round(6f * u);
                return new Rect(Mathf.Round(wLeft + (i % 5) * tw + 1f), Mathf.Round(wWeatherY + (i / 5) * (th + gap)), Mathf.Round(tw - 2f), th);
            }
            public Rect WarmLabel => new Rect(wLeft, wWarmY, wRowW * 0.45f, WAw);
            public Rect WarmDown => new Rect(Mathf.Round(wLeft + wRowW * 0.47f), wWarmY, WAw, WAw);
            public Rect WarmValue => new Rect(Mathf.Round(wLeft + wRowW * 0.47f) + WAw, wWarmY, Mathf.Round(WAw * 1.6f), WAw);
            public Rect WarmUp => new Rect(Mathf.Round(wLeft + wRowW * 0.47f + WAw * 2.6f), wWarmY, WAw, WAw);
            public Rect WarmReset => new Rect(Mathf.Round(wLeft + wRowW - WAw), wWarmY, WAw, WAw);
            public Rect WarmNote => new Rect(wLeft, wWarmY + WAw + Mathf.Round(4f * u), wRowW, Mathf.Round(22f * u));

            /// <summary>The catalogue tablet's k-th place on the page showing (creative).</summary>
            public Rect CatSlot(int k) => new Rect(CatGrid.x + (k % HotbarSize) * catCell, CatGrid.y + (k / HotbarSize) * catCell, catCell, catCell);
            /// <summary>The word for kind i of n along the catalogue's top: two rows, as many across as it takes.</summary>
            public Rect CatTab(int i, int n)
            {
                int across = Mathf.Max(1, (n + 1) / 2);
                float tw = CatGrid.width / across, th = Mathf.Round(22f * u), gap = Mathf.Round(6f * u);
                return new Rect(Mathf.Round(CatGrid.x + (i % across) * tw + 1f), Mathf.Round(catTabsY + (i / across) * (th + gap)), Mathf.Round(tw - 2f), th);
            }

            // The making page: a 2 x 2 grid of carved places on the left, an arrow cut in, and the place
            // where what they make appears (bigger) on the right, all centred in the space above the pack.
            public const float CraftSize = 0.9f, CraftStep = 1.02f, CraftOutSize = 1.3f, CraftArrow = 1.5f;
            float CraftLeft => left + (HotbarSize * cell - ((CraftSide - 1) * CraftStep + CraftSize + CraftArrow + CraftOutSize) * cell) * 0.5f;
            float CraftTop => wornTop + (WornRows * cell - ((CraftSide - 1) * CraftStep + CraftSize) * cell) * 0.5f;
            public Rect CraftSlot(int k) => new Rect(Mathf.Round(CraftLeft + (k % 3) * CraftStep * cell), Mathf.Round(CraftTop + (k / 3) * CraftStep * cell),   // (k: the 3 x 3's place - the 2 x 2 its top-left corner)
                                                    
                                                     Mathf.Round(CraftSize * cell), Mathf.Round(CraftSize * cell));
            /// <summary>The engraved arrow between the grid and what it makes.</summary>
            public Rect CraftArrowRect => new Rect(CraftLeft + ((CraftSide - 1) * CraftStep + CraftSize) * cell, CraftTop, CraftArrow * cell, ((CraftSide - 1) * CraftStep + CraftSize) * cell);
            public Rect CraftOutput
            {
                get
                {
                    float x = CraftLeft + ((CraftSide - 1) * CraftStep + CraftSize + CraftArrow) * cell;
                    float y = CraftTop + (((CraftSide - 1) * CraftStep + CraftSize) * 0.5f - CraftOutSize * 0.5f) * cell;
                    return new Rect(Mathf.Round(x), Mathf.Round(y), Mathf.Round(CraftOutSize * cell), Mathf.Round(CraftOutSize * cell));
                }
            }
            /// <summary>Where the marks for the pages above the pack go (just over them, under the heading).</summary>
            public float TopMarksY => wornTop - Mathf.Round(14f * u);

            /// <summary>The pack's void (one page of it).</summary>
            public Rect Pack => new Rect(left, packTop, HotbarSize * cell, PackRows * cell);
            /// <summary>Where what you wear is, above the pack.</summary>
            public Rect Worn => new Rect(left, wornTop, HotbarSize * cell, WornRows * cell);

            // What you wear (WornRows cells tall, above the pack), on one grid (tidied 2026-10-26 23:46, user: "i like where everything
            // is but can we clean it up a bit"):
            // - three columns either side of the void the figure stands in (it faces you: its right is on your left), evenly spaced
            //   (SlotGap): beside the void the armour's shoulder, hand and foot; outside them a crown, the hand wrap and the foot wrap;
            //   outermost the cloth's hood, tunic and trousers on your left and the armour's head, chest and pants on your right;
            // - four rows, evenly spaced: the figure's shoulders, hands and feet, then a row under the void - the waist above the left
            //   hand's middle ring, the three charms in the middle, the backpack above the right hand's middle ring and a crown beside it;
            // - the ten rings along the bottom, a hand to each half, with LEFT and RIGHT under them.
            // the void the player model stands in: half its width, its top and its height (in cells)
            // (a bigger void since 2026-10-27, user: "make it look nicer": it was 0.95 / 0.14 / 2.66)
            public const float ViewHalfWidth = 1.03f, ViewTop = 0.12f, ViewHeight = 2.7f;
            /// <summary>(cells) the row under the void: the waist, the charms, the backpack and two crowns</summary>
            public const float UnderRowY = 3.2f;
            public const float WornRows = 5f, GearSize = 0.62f, RingRowY = 4.15f, RingSize = 0.6f;
            // (cells) a place's clearance from the void's border; between two places side by side; between the charms' middles
            const float Near = 0.52f, SlotGap = 0.3f, CharmStep = 0.82f;   // (Near 0.32 till 2026-10-27 01:31, user: "give the player void some more room in the middle")
            /// <summary>(cells) how far right of the tablet's middle the whole worn page sits - the void, every place and the rings.
            /// 0: centred on the page (2026-10-27 02:43, user: "make sure it's centred with the page"; 0.25 from 01:28, "move them all
            /// to the right some")</summary>
            public const float WornShift = 0f;
            public Rect GearSlot(int g)
            {
                if (IsRing(g))
                {
                    int k = g - FirstRing;
                    float rs = Mathf.Round(cell * RingSize), rg = cell * 0.16f, hands = cell * 0.5f;
                    float total = Rings * rs + (Rings - 1) * rg + hands;
                    float rx = left + WornShift * cell + (HotbarSize * cell - total) * 0.5f + k * (rs + rg) + (k >= Rings / 2 ? hands : 0f);
                    return new Rect(Mathf.Round(rx), Mathf.Round(wornTop + RingRowY * cell), rs, rs);
                }
                float size = Mathf.Round(cell * GearSize), mid = left + (HotbarSize * 0.5f + WornShift) * cell;
                float figTop = wornTop + ViewTop * cell;   // (the top of the void the player stands in)
                // the rows: 1 level with the figure's hands (0.534 of the way down the void), 2 with its feet, 0 (the shoulders) a
                // step above; 3 under the void (UnderRowY)
                float hand = figTop + 0.534f * ViewHeight * cell - size * 0.5f, step = figTop + ViewHeight * cell - size - hand;
                float under = wornTop + UnderRowY * cell;
                float RowY(int r) => r == 3 ? under : hand + (r - 1) * step;
                // the columns, outward from the void: 0 beside it, 1 outside that, 2 outermost; side -1 your left, +1 your right
                // (the local functions only use locals: in a struct they can't reach its fields)
                float near = (ViewHalfWidth + Near) * cell, across = size + SlotGap * cell;
                float ColX(int c, int side)
                {
                    float d = near + c * across;
                    return side < 0 ? mid - d - size : mid + d;
                }
                Rect At(float x, float y) => new Rect(Mathf.Round(x), Mathf.Round(y), size, size);
                switch ((Gear)g)
                {
                    // beside the void: the armour's shoulders, hands and feet
                    case Gear.RightShoulder: return At(ColX(0, -1), RowY(0));
                    case Gear.RightGlove: return At(ColX(0, -1), RowY(1));
                    case Gear.RightFoot: return At(ColX(0, -1), RowY(2));
                    case Gear.LeftShoulder: return At(ColX(0, 1), RowY(0));
                    case Gear.LeftGlove: return At(ColX(0, 1), RowY(1));
                    case Gear.LeftFoot: return At(ColX(0, 1), RowY(2));
                    // outside them: a crown over the cloth's hand and foot wraps
                    case Gear.Crown1: return At(ColX(1, -1), RowY(0));
                    case Gear.RightHandWrap: return At(ColX(1, -1), RowY(1));
                    case Gear.RightFootWrap: return At(ColX(1, -1), RowY(2));
                    case Gear.Crown2: return At(ColX(1, 1), RowY(0));
                    case Gear.LeftHandWrap: return At(ColX(1, 1), RowY(1));
                    case Gear.LeftFootWrap: return At(ColX(1, 1), RowY(2));
                    // outermost: the cloth on your left, the armour on your right
                    case Gear.Hood: return At(ColX(2, -1), RowY(0));
                    case Gear.Tunic: return At(ColX(2, -1), RowY(1));
                    case Gear.Trousers: return At(ColX(2, -1), RowY(2));
                    case Gear.Head: return At(ColX(2, 1), RowY(0));
                    case Gear.Chest: return At(ColX(2, 1), RowY(1));
                    case Gear.Pants: return At(ColX(2, 1), RowY(2));
                    // under them, on the same columns (2026-10-27: they were over the middle rings): the waist under the right foot, the
                    // backpack under the left foot, a crown under each foot wrap
                    case Gear.Waist: return At(ColX(0, -1), RowY(3));
                    case Gear.Backpack: return At(ColX(0, 1), RowY(3));
                    case Gear.Crown4: return At(ColX(1, -1), RowY(3));
                    case Gear.Crown3: return At(ColX(1, 1), RowY(3));
                }
                int charm = System.Array.IndexOf(Charms, g);
                if (charm >= 0) return At(mid + (charm - 1) * CharmStep * cell - size * 0.5f, RowY(3));   // (the three charms, centred)
                return At(mid - size * 0.5f, RowY(0));   // (the left hand isn't on this page: it's beside the hotbar)
            }

            /// <summary>The shallow panels cut behind the groups of places (2026-10-27): the block of three columns either side of
            /// the void (rows 0 - 3), and the rings.</summary>
            public void Panels(System.Collections.Generic.List<Rect> into)
            {
                into.Clear();
                float padX = 0.14f * cell, padY = 0.2f * cell;
                Rect a = GearSlot((int)Gear.Hood), b = GearSlot((int)Gear.RightShoulder), c = GearSlot((int)Gear.Crown4);
                float top = a.y - padY, bottom = c.yMax + padY - 0.03f * cell;
                into.Add(Rect.MinMaxRect(a.x - padX, top, b.xMax + padX, bottom));
                Rect d = GearSlot((int)Gear.LeftShoulder), e = GearSlot((int)Gear.Head);
                into.Add(Rect.MinMaxRect(d.x - padX, top, e.xMax + padX, bottom));
                Rect r0 = GearSlot(FirstRing), r9 = GearSlot(FirstRing + Rings - 1);
                into.Add(Rect.MinMaxRect(r0.x - padX, r0.y - padY + 0.04f * cell, r9.xMax + padX, r0.yMax + padY - 0.04f * cell));
            }

            /// <summary>The left hand: a slot of its own to the left of the hotbar (at the bottom of the screen).</summary>
            public Rect LeftHandSlot => hud.HandSlot;

            public Rect Slot(int i)
            {
                if (i < HotbarSize) return hud.Slot(i);   // (the hotbar, where it always is)
                int col = (i - HotbarSize) % HotbarSize, row = (i - HotbarSize) / HotbarSize;
                return new Rect(left + col * cell, packTop + row * cell, cell, cell);
            }
        }

        // ------------------------------------------------------------ drawing

        static readonly Color StoneTint = new Color(0.56f, 0.54f, 0.51f, 1f);
        static readonly Color Pale = new Color(0.87f, 0.83f, 0.75f, 1f);       // the pale of the wall writing
        static readonly Color Carved = new Color(0.07f, 0.06f, 0.05f, 0.92f);  // letters cut into the stone
        static readonly Color Warm = new Color(1f, 0.62f, 0.28f, 1f);          // torchlight
        GUIStyle textStyle;

        GUIStyle Text(int size, TextAnchor anchor)
        {
            if (textStyle == null) textStyle = new GUIStyle(GUI.skin.label) { font = ForgottenScript.MenuFont, wordWrap = false, clipping = TextClipping.Overflow };   // (IM Fell English SC, as the menus - 2026-11-10)
            textStyle.fontSize = Mathf.Max(8, size);
            textStyle.alignment = anchor;
            return textStyle;
        }

        static void Fill(Rect r, Color c) { GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); }

        // light from the top left: a pale edge there, a dark one bottom right (raised: out; cut in: the other way round)
        static void Bevel(Rect r, float t, Color light, Color dark)
        {
            Fill(new Rect(r.x, r.y, r.width, t), light);
            Fill(new Rect(r.x, r.y, t, r.height), light);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), dark);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), dark);
        }

        static void Outline(Rect r, float t, Color c)
        {
            Fill(new Rect(r.x - t, r.y - t, r.width + 2 * t, t), c);
            Fill(new Rect(r.x - t, r.yMax, r.width + 2 * t, t), c);
            Fill(new Rect(r.x - t, r.y, t, r.height), c);
            Fill(new Rect(r.xMax, r.y, t, r.height), c);
        }

        // stone for a piece standing on (or cut into) a tablet, its grain carrying on from the tablet's own - so it looks cut from the same
        // block, not laid on (2026-11-07 03:08, user: "make it texture fit")
        void StoneOn(Rect r, Rect tablet, float px)
        {
            if (stone == null) { Fill(r, new Color(0.3f, 0.29f, 0.28f, 1f)); return; }
            GUI.color = StoneTint;
            float tw = stone.width * px, th = stone.width * px;
            // (texture coordinates count up from the bottom: the tablet's foot is 0)
            GUI.DrawTextureWithTexCoords(r, stone, new Rect((r.x - tablet.x) / tw, (tablet.yMax - r.yMax) / th, r.width / tw, r.height / th));
        }

        // ---- a wooden plate (2026-11-07 16:55, user: "lets make its plat made of wood planks and 2 pages"): while woodFace is set, the
        // tablet's face is wood. Since 17:04 (user: "Lets give it a ruff edge and coloring like the planks item") it's the crude plank item's
        // own split wood (the cut log sheet's lower half - CutLogModel.Texture - its grain along the board): boards laid across, each about a
        // slot tall, joined end to end along each row, each board its own stretch of the sheet and its own shade, dark gaps between; and round
        // it a ragged edge - texels bitten out to nothing, the corners hacked off deeper (a band of bark round it till 17:42). One texel is six
        // of the tablet's pixels (four till 17:09). Made for the plate's size and kept (Claude's boxplate/plate.py draws the same). (16:55 - 17:04 it was the
        // Crude Planks block's texture tiled, square-edged.)
        bool woodFace;
        static Texture2D woodPlate;
        static int woodPlateWood = -1;
        static float H01(int x, int y, int s)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(s * 83492791);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffff) / 65535f;
            }
        }
        static Texture2D WoodPlate(int W, int Hh, int wood)
        {
            if (woodPlate != null && woodPlate.width == W && woodPlate.height == Hh && woodPlateWood == wood && woodPlateOf == boxTexOf) return woodPlate;
            if (woodPlate != null) Object.Destroy(woodPlate);
            woodPlateWood = wood; woodPlateOf = boxTexOf; boxWoodNow = wood;
            // (a birch box's plate the birch plank's own split wood - 18:04; a mixed box's boards pine and birch by turns - 2026-11-07)
            var pine = CutLogModel.Texture(false); var birchSheet = CutLogModel.Texture(true);
            Texture2D sheet = pine;
            Color Get(int x, int y) => sheet != null ? sheet.GetPixel(((x % 64) + 64) % 64, ((y % 64) + 64) % 64) : new Color(0.42f, 0.32f, 0.22f);
            // the box's colours (02:26): each part scaled to the box's matching part (none read - the cut log's own, unscaled)
            Color kTrim = Color.white, kSeam = Color.white, kA = Color.white, kB = Color.white;
            if (boxSideTex != null && boxTopTex != null)
            {
                Color sp = SheetMean(pine), sb = SheetMean(birchSheet);
                Color a = BoxMean(boxSideTex, 10, 16, 5, 27), bb = BoxMean(boxSideTex, 16, 22, 5, 27);
                Color fr = (BoxMean(boxTopTex, 0, 2, 2, 30) + BoxMean(boxTopTex, 30, 32, 2, 30) + BoxMean(boxTopTex, 2, 30, 0, 2) + BoxMean(boxTopTex, 2, 30, 30, 32)) / 4f;
                if (boxTexTable) TableColours(out a, out bb, out fr);
                kTrim = Ratio(fr, wood == 1 ? sb : sp); kSeam = Ratio(a, sp);
                kA = Ratio(a, wood == 1 ? sb : sp);   // (the pine rows - or every row, a pine or birch box)
                kB = Ratio(wood == 2 ? bb : a, wood == 0 ? sp : sb);   // (the mixed box's birch rows)
            }
            var px = new Color[W * Hh];
            const int bh = 16;   // (a board's height in texels: about a slot)
            for (int y = 0; y < Hh; y++)   // (y down from the top)
            {
                int b = y / bh, yy = y % bh;
                var rowSheet = wood == 1 || (wood == 2 && (b & 1) == 1) ? birchSheet : pine;
                Color kRow = wood == 2 && (b & 1) == 1 ? kB : kA;
                int off = (int)(H01(b, 0, 11) * 64f); float shade = 0.92f + 0.16f * H01(b, 1, 12);
                for (int x = 0; x < W; x++)
                {
                    Color c;
                    int dl = x, dr = W - 1 - x, dt = y, db = Hh - 1 - y, d = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dt, db));
                    int side = d == dl ? 0 : d == dr ? 1 : d == dt ? 2 : 3, along = side < 2 ? y : x;
                    // the edge trimmed flat (2026-11-08 02:18, user: "let make the border for the ui trim flat" - bitten ragged, its corners hacked
                    // off, till then): straight all round, a flat strip of trim TrimW texels wide framing it, its grain along each side, mitred at
                    // the corners, a dark seam inside it
                    const int TrimW = 2;
                    if (d < TrimW)
                    {
                        sheet = wood == 1 ? birchSheet : pine;
                        c = Get(along + side * 17, 20 + d * 5) * 0.86f * 1.15f;
                        int cx = Mathf.Min(dl, dr), cy = Mathf.Min(dt, db);
                        if (cx == cy) c *= 0.75f;   // (the mitre)
                        c *= kTrim;
                    }
                    else if (d == TrimW) { sheet = pine; c = Get(x, 10) * 0.38f * kSeam; }   // (the seam between the trim and the boards)
                    else
                    {
                        sheet = rowSheet;
                        // where one board ends and the next begins along the row (every 40 - 70 texels, each row its own)
                        int seg = 0, xs = (int)(H01(b, 2, 13) * 40f);
                        while (xs + 40 + (int)(H01(b, seg + 3, 14) * 30f) <= x) { xs += 40 + (int)(H01(b, seg + 3, 14) * 30f); seg++; }
                        if (x == xs && x > TrimW + 2 && x < W - TrimW - 3) c = Get(x, 10) * 0.4f * kRow;   // (not hard by the trim)
                        else
                        {
                            float sh = shade * (0.94f + 0.12f * H01(b, seg, 15));
                            c = Get(x + off + seg * 23, 2 + (yy * 2 + b * 5 + seg * 7) % 28) * sh;   // (split wood, the grain along the board)
                            if (yy == bh - 1) c *= 0.42f;        // (the gap between boards)
                            else if (yy == 0) c *= 1.08f;         // (each board's lit upper edge)
                            c *= 1.15f;
                            c *= kRow;
                        }
                    }
                    if (c.a > 0f) c.a = 1f;
                    px[(Hh - 1 - y) * W + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), c.a);
                }
            }
            woodPlate = new Texture2D(W, Hh, TextureFormat.RGBA32, false) { name = "Box Plate", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            woodPlate.SetPixels(px); woodPlate.Apply(false);
            return woodPlate;
        }
        // ---- the plate in the box's own colours (2026-11-08 02:26, user: "go back i liked the look of the original but just wanted the colors
        // changed" - 02:21 - 02:26 it was built of the box's textures outright): the box block's side and top textures are read when it opens
        // (not in OnGUI - a readable copy through a RenderTexture, as SilkCord's) and the plate above is drawn as ever, each part's colour then
        // scaled channel by channel so its mean is the mean of the box's matching part: the boards to the side texture's boards (on the mixed
        // box its 2nd board for the pine rows, its 3rd for the birch), the trim to the lid's frame on the top texture, the seam to the boards.
        // The grain, shading and gaps stay the cut log's. (Claude's boxplate/plate4.py draws the same.)
        static Color32[] boxSideTex, boxTopTex;   // (32 x 32, row 0 the bottom as Unity reads them)
        static BlockType boxTexOf;
        static bool boxTexTable;   // (read from a crafting table, not a box: its colours taken otherwise - 02:30)
        static BlockType woodPlateOf;
        static Color32[] ReadSquare(Texture t)
        {
            if (t == null) return null;
            var rt = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var was = RenderTexture.active;
            Graphics.Blit(t, rt);
            RenderTexture.active = rt;
            var tmp = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            tmp.ReadPixels(new Rect(0, 0, 32, 32), 0, 0); tmp.Apply(false);
            RenderTexture.active = was;
            RenderTexture.ReleaseTemporary(rt);
            var px = tmp.GetPixels32();
            Object.Destroy(tmp);
            return px;
        }
        static void ReadBoxTextures(BlockType bt)
        {
            if (bt == null || bt == boxTexOf) return;
            Material side = bt.MaterialForFace(0), top = bt.MaterialForFace(2);
            var s = ReadSquare(side != null ? side.mainTexture : null);
            var t = ReadSquare(top != null ? top.mainTexture : null);
            if (s == null || t == null) return;
            boxSideTex = s; boxTopTex = t; boxTexOf = bt; boxTexTable = bt.table;
        }
        static Color BoxTexel(Color32[] tex, int row, int col)   // (row down from the top, as the textures were drawn)
        {
            row = ((row % 32) + 32) % 32; col = ((col % 32) + 32) % 32;
            return tex[(31 - row) * 32 + col];
        }
        static Color BoxMean(Color32[] tex, int r0, int r1, int c0, int c1)   // (rows r0 - r1, columns c0 - c1, ends left out)
        {
            Color m = Color.black; int n = 0;
            for (int r = r0; r < r1; r++) for (int c = c0; c < c1; c++) { m += BoxTexel(tex, r, c); n++; }
            return n > 0 ? m / n : Color.gray;
        }
        static Color SheetMean(Texture2D sheet)   // (the cut log sheet's rows the plate draws from)
        {
            if (sheet == null) return new Color(0.42f, 0.32f, 0.22f);
            Color m = Color.black; int n = 0;
            for (int y = 2; y < 30; y++) for (int x = 0; x < 64; x++) { m += sheet.GetPixel(x, y); n++; }
            return m / n;
        }
        // a crafting table's (02:30): its boards the worktop's wood (the top texture, its dark grid left out - on the mixed table its darker
        // half of that for the pine rows, its lighter for the birch), its trim the worktop's edge (two texels round the top texture)
        static void TableColours(out Color pineRows, out Color birchRows, out Color trim)
        {
            var px = new List<Color>(); float sum = 0f;
            for (int r = 0; r < 32; r++) for (int c = 0; c < 32; c++) { Color k = BoxTexel(boxTopTex, r, c); px.Add(k); sum += k.grayscale; }
            float cut = sum / px.Count * 0.75f;   // (the grid's dark squares under this)
            var lit = new List<Color>(); foreach (var k in px) if (k.grayscale >= cut) lit.Add(k);
            lit.Sort((x, y) => x.grayscale.CompareTo(y.grayscale));
            Color all = Color.black, lo = Color.black, hi = Color.black; int h = lit.Count / 2;
            for (int i = 0; i < lit.Count; i++) { all += lit[i]; if (i < h) lo += lit[i]; else hi += lit[i]; }
            all = lit.Count > 0 ? all / lit.Count : Color.gray;
            pineRows = boxWoodNow == 2 && h > 0 ? lo / h : all;
            birchRows = boxWoodNow == 2 && lit.Count - h > 0 ? hi / (lit.Count - h) : all;
            trim = (BoxMean(boxTopTex, 0, 2, 0, 32) + BoxMean(boxTopTex, 30, 32, 0, 32) + BoxMean(boxTopTex, 2, 30, 0, 2) + BoxMean(boxTopTex, 2, 30, 30, 32)) / 4f;
        }
        static int boxWoodNow;
        static Color Ratio(Color to, Color from) => new Color(to.r / Mathf.Max(0.01f, from.r), to.g / Mathf.Max(0.01f, from.g), to.b / Mathf.Max(0.01f, from.b), 1f);
        void Wood(Rect r, float px)
        {
            float tp = Mathf.Max(1f, Mathf.Round(px * 2f));   // (two stone pixels to a texel - 2026-11-08 02:36, user: "the wood ui is sqaushed": at six (since 17:09; four till then) a texel was 18u, the boards three times the size the preview showed and the grain smeared; now as the Crude Box Screen page draws it, about 119 texels across the tablet)
            int W = Mathf.CeilToInt(r.width / tp), Hh = Mathf.CeilToInt(r.height / tp);
            var tex = WoodPlate(Mathf.Max(8, W), Mathf.Max(8, Hh), boxWood);
            GUI.color = Color.white;
            GUI.BeginGroup(r);
            GUI.DrawTexture(new Rect(0f, 0f, tex.width * tp, tex.height * tp), tex);
            GUI.EndGroup();
        }
        // ---- the furnace's cobblestone plate and the campfire's dirt plate (2026-11-08 03:17, user: "lets also look at the funace ui and make it a
        // coble plate and make a dirt ui for the camp fire"): while earthFace is set (2 cobblestone, 3 dirt), the tablet's face is that block's own
        // texture, read from its material (ReadSquare, the first time it's wanted), laid a texel to two stone pixels as the wooden plate is,
        // framed by a flat trim two texels wide of the same, darker, lit along its outer edge, mitred at its corners, a dark seam inside it.
        // Without the texture, stone as ever. (Claude's earthplate/earthplate.py draws the same.)
        int earthFace;
        static readonly Dictionary<int, Color32[]> earthTex = new Dictionary<int, Color32[]>();
        static Texture2D earthPlate;
        static int earthPlateKind = -1;
        static Color32[] EarthTexture(int kind)
        {
            if (earthTex.TryGetValue(kind, out var t) && t != null) return t;
            var bt = BlockById(kind == 2 ? "cobblestone" : "dirt");
            var m = bt != null ? bt.MaterialForFace(0) : null;
            t = ReadSquare(m != null ? m.mainTexture : null);
            if (t != null) earthTex[kind] = t;
            return t;
        }
        static Texture2D EarthPlate(int W, int Hh, int kind)
        {
            if (earthPlate != null && earthPlate.width == W && earthPlate.height == Hh && earthPlateKind == kind) return earthPlate;
            var T = EarthTexture(kind);
            if (T == null) return null;
            if (earthPlate != null) Object.Destroy(earthPlate);
            earthPlateKind = kind;
            var px = new Color[W * Hh];
            for (int y = 0; y < Hh; y++)   // (y down from the top)
            for (int x = 0; x < W; x++)
            {
                int dl = x, dr = W - 1 - x, dt = y, db = Hh - 1 - y;
                int d = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dt, db)), cx = Mathf.Min(dl, dr), cy = Mathf.Min(dt, db);
                Color c;
                if (d < 2)
                {
                    int along = cx <= cy ? y : x;
                    c = BoxTexel(T, along * 2 + d * 7, along + 11 * d) * (d == 0 ? 0.92f : 0.7f);   // (its grain along each side; the outer texel lit)
                    if (cx == cy) c *= 0.7f;                                                      // (the mitre)
                }
                else if (d == 2) c = BoxTexel(T, y + 5, x + 3) * 0.36f;                          // (the seam)
                else c = BoxTexel(T, y - 3, x - 3);
                px[(Hh - 1 - y) * W + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
            }
            earthPlate = new Texture2D(W, Hh, TextureFormat.RGBA32, false) { name = "Earth Plate", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            earthPlate.SetPixels(px); earthPlate.Apply(false);
            return earthPlate;
        }
        bool Earth(Rect r, float px)
        {
            float tp = Mathf.Max(1f, Mathf.Round(px * 2f));
            var tex = EarthPlate(Mathf.Max(8, Mathf.CeilToInt(r.width / tp)), Mathf.Max(8, Mathf.CeilToInt(r.height / tp)), earthFace);
            if (tex == null) return false;
            GUI.color = Color.white;
            GUI.BeginGroup(r);
            GUI.DrawTexture(new Rect(0f, 0f, tex.width * tp, tex.height * tp), tex);
            GUI.EndGroup();
            return true;
        }
        void Stone(Rect r, float px)
        {
            if (woodFace) { Wood(r, px); return; }
            if (earthFace != 0 && Earth(r, px)) return;
            if (stone != null)
            {
                GUI.color = StoneTint;
                float tw = stone.width * px, th = stone.width * px;   // (one tile: the first frame's square)
                // whole tiles from the tablet's corner, so the stone doesn't swim when it's resized
                GUI.DrawTextureWithTexCoords(r, stone, new Rect(0f, 0f, r.width / tw, r.height / th));
            }
            else Fill(r, new Color(0.3f, 0.29f, 0.28f, 1f));
        }

        // The tablets' writing in the menus' white, with a dark shadow under it, so it reads (2026-11-23 19:04, user: "ok get rid of yours
        // text in invintory and let make it white like the menus for the text for legability"; YOURS no longer written on your own page).
        // It was letters cut into the stone: dark, with a sliver of light under them.
        static readonly Color MenuWhite = new Color(0.9f, 0.88f, 0.84f, 1f);
        // the same, word-wrapped and in heavier letters (the inspection plate's - 2026-11-07 03:03, user: "make the inspect text bigger and title
        // bigger and more chunky text")
        void EngraveChunky(Rect r, string text, int size, TextAnchor anchor, float u)
        {
            var st = Text(size, anchor);
            st.wordWrap = true; st.fontStyle = FontStyle.Bold;
            float o = Mathf.Max(1f, Mathf.Round(2f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, st);
            GUI.color = new Color(0f, 0f, 0f, 0.4f);
            GUI.Label(new Rect(r.x - o * 0.5f, r.y, r.width, r.height), text, st);
            GUI.color = MenuWhite;
            GUI.Label(r, text, st);
            st.wordWrap = false; st.fontStyle = FontStyle.Normal;
        }
        float ChunkyHeight(string text, int size, float width)
        {
            var st = Text(size, TextAnchor.UpperCenter);
            st.wordWrap = true; st.fontStyle = FontStyle.Bold;
            float h = st.CalcHeight(new GUIContent(text), width);
            st.wordWrap = false; st.fontStyle = FontStyle.Normal;
            return h;
        }

        void Engrave(Rect r, string text, int size, TextAnchor anchor, float u)
        {
            var st = Text(size, anchor);
            float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, st);
            GUI.color = MenuWhite;
            GUI.Label(r, text, st);
        }

        // a slot cut into the stone
        void DrawSlot(Rect r, ItemStack s, bool selected, bool hover, float u, bool inVoid = false)
        {
            float t = Mathf.Max(2f, Mathf.Round(3f * u));
            if (!inVoid)
            {
                Fill(r, new Color(0.03f, 0.025f, 0.02f, 0.68f));
                // cut in: the top and left walls in shadow, the bottom and right ones catching the light
                Bevel(r, t, new Color(0f, 0f, 0f, 0.55f), new Color(Pale.r, Pale.g, Pale.b, 0.2f));
            }
            // (in the void the marks go just inside the slot, so they don't run over its neighbours)
            var mark = inVoid ? new Rect(r.x + t, r.y + t, r.width - 2f * t, r.height - 2f * t) : r;
            if (hover)
            {
                Fill(r, new Color(Warm.r, Warm.g, Warm.b, inVoid ? 0.07f : 0.1f));
                Outline(mark, Mathf.Max(1f, Mathf.Round(1.5f * u)), new Color(Warm.r, Warm.g, Warm.b, 0.45f));
            }
            if (selected) Outline(mark, t, new Color(Pale.r, Pale.g, Pale.b, 0.95f));
            DrawItem(r, s, u, selected || hover ? 1f : 0.95f);
        }

        static void Void(Rect r, float u)
        {
            float t = Mathf.Max(2f, Mathf.Round(4f * u));
            Fill(r, new Color(0.012f, 0.01f, 0.008f, 0.92f));
            Bevel(r, t, new Color(0f, 0f, 0f, 0.6f), new Color(Pale.r, Pale.g, Pale.b, 0.16f));
        }

        // laid: drawn over its whole footprint in the pack (or carried at full size) - a turned big thing's picture turns with it
        void DrawItem(Rect r, ItemStack s, float u, float bright, bool laid = false)
        {
            if (s.IsEmpty) return;
            var counted = r;   // (the count goes in the corner of the slots as they are, never turned)
            var before = GUI.matrix;
            int quarter = laid && ShapeOf(s) != null ? s.turn & 3 : 0;
            if (quarter != 0)
            {
                // drawn as it lies unturned, round the middle of where it lies: the picture turns with the shape
                var mid = r.center;
                if ((quarter & 1) == 1) r = new Rect(mid.x - r.height * 0.5f, mid.y - r.width * 0.5f, r.height, r.width);
                // (turned about its middle first, then whatever the GUI's own matrix is doing - the tablets sliding in and out,
                // a page turning - so it goes along with them. GUIUtility.RotateAroundPivot turns after that matrix, about the
                // unmoved spot: opening and closing, a turned stick swung off across the screen - 2026-10-26)
                GUI.matrix = Matrix4x4.identity;
                Vector2 at = GUIUtility.GUIToScreenPoint(mid);   // (the middle with any group's offset, before the matrix)
                Vector3 pv = new Vector3(at.x, at.y, 0f);
                GUI.matrix = before * Matrix4x4.Translate(pv) * Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, 90f * quarter)) * Matrix4x4.Translate(-pv);
            }
            float inset = Mathf.Round(Mathf.Min(r.width, r.height) * 0.14f);   // (by the short side: four slots across, the large stick, isn't squeezed thin)
            var ir = new Rect(r.x + inset, r.y + inset, r.width - inset * 2f, r.height - inset * 2f);
            var icon = Icon(s);
            // a medium or large stick in one square slot (the hotbar): its own small picture, the whole stick lying flat,
            // not the middle of its tall or long one (2026-10-26, user: "make smaller icons for the med stick and large stick for the toolbar")
            if ((s.kind == ItemKind.Stick || s.kind == ItemKind.LargeStick) && r.height < r.width * 1.3f && r.width < r.height * 1.3f)
                icon = (Texture)(SpiderLeg.Is(s) ? SpiderLeg.OneSlot(s.kind == ItemKind.Stick ? 1 : 2) : Durability.BirchStick(s) ? ItemIconArt.BirchStick(s.kind == ItemKind.Stick ? 1 : 2, true) : ItemIconArt.StickOneSlot(s.kind == ItemKind.Stick ? 1 : 2)) ?? icon;   // (a spider leg its own - 2026-11-07 21:37)
            // a medium or large flint or rock laid over its slots in the pack: its bigger picture (its one-slot one on the hotbar)
            if (laid && s.kind == ItemKind.Block && s.block != null && s.block.lying != LyingShape.None && s.block.lyingSize >= 1)
                icon = (Texture)ItemIconArt.LaidForBlock(s.block) ?? icon;   // (the deep stones' rocks their own - 2026-10-31)   // (and the medium and large rocks)
            // rope fiber laid over its two slots: its tall picture, the bundle standing up the slots (its square one on the hotbar)
            if (laid && s.kind == ItemKind.RopeFiber) icon = (Texture)RopeFiberModel.TallIcon() ?? icon;
            if (laid && s.kind == ItemKind.ShortRope) icon = SilkCord.Over(s, ShortRopeModel.TallIcon()) ?? icon;
            if (laid && s.kind == ItemKind.Rope) icon = SilkCord.Over(s, RopeModel.LaidIcon()) ?? icon;
            if (laid && s.kind == ItemKind.LongRope) icon = SilkCord.Over(s, LongRopeModel.LaidIcon()) ?? icon;
            if (laid && s.kind == ItemKind.Campfire) icon = (Texture)CampfireModel.Icon(true, (byte)(s.uses & 63)) ?? icon;
            if (laid && CampfireRigs.Is(s.kind)) icon = (Texture)CampfireRigs.Icon(s.kind, s.uses, true) ?? icon;   // (over its 2 x 2: its bigger baked picture - 2026-11-02 20:36)
            if (laid && s.kind == ItemKind.BurntPlank) icon = (Texture)BurningPlankPictures.BurntIcon((s.uses & Durability.BirchBlade) != 0, true) ?? icon;
            if (laid && (s.kind == ItemKind.BurningPlank || s.kind == ItemKind.PutOutPlank)) icon = (Texture)BurningPlankIcon((s.uses & Durability.BirchBlade) != 0, true, s.kind == ItemKind.BurningPlank) ?? icon;
            if (laid && (s.kind == ItemKind.CrudePlank || s.kind == ItemKind.CrudeBirchPlank)) icon = (Texture)CrudePlankModel.TallIcon(s.kind == ItemKind.CrudeBirchPlank) ?? icon;
            if (laid && (s.kind == ItemKind.CrudeStick || s.kind == ItemKind.CrudeBirchStick)) icon = (Texture)CrudeStickModel.TallIcon(s.kind == ItemKind.CrudeBirchStick) ?? icon;
            if (laid && (s.kind == ItemKind.CrudeMediumStick || s.kind == ItemKind.CrudeBirchMediumStick)) icon = (Texture)CrudeMediumStickModel.TallIcon(s.kind == ItemKind.CrudeBirchMediumStick) ?? icon;
            if (laid && (s.kind == ItemKind.CutLog || s.kind == ItemKind.CutBirchLog)) icon = (Texture)CutLogModel.TallIcon(s.kind == ItemKind.CutBirchLog) ?? icon;   // (stood on end over its two slots)
            if (laid && (s.kind == ItemKind.CrudeSquare || s.kind == ItemKind.CrudeBirchSquare)) icon = (Texture)CrudeSquareModel.LaidIcon(s.kind == ItemKind.CrudeBirchSquare) ?? icon;   // (over its four slots)
            if (laid && s.kind == ItemKind.Backpack) icon = (Texture)BackpackModel.LaidIcon() ?? icon;   // (over its four slots)
            if (laid && s.kind == ItemKind.RopeBelt) icon = (Texture)RopeBeltModel.LaidIcon() ?? icon;   // (over its two slots)
            if (laid && s.kind == ItemKind.WovenFabric) icon = SilkCord.Over(s, WovenFabricModel.LaidIcon()) ?? icon;   // (silk fabric in silk - 2026-11-08 03:13)   // (over its four slots)
            if (laid && s.kind == ItemKind.FlintKnife) icon = (Texture)FlintKnifeModel.TallIcon(Durability.HandleLook(s)) ?? icon;   // (stood up over its two slots)
            if (laid && s.kind == ItemKind.FlintAxe) icon = (Texture)FlintAxeModel.LaidIcon(Durability.HandleLook(s)) ?? icon;
            if (laid && RotIronPiece.Is(s.kind)) icon = (Texture)RotIronPiece.LaidIcon(s.kind) ?? icon;
            if (laid && s.kind == ItemKind.WroughtIronIngot) icon = (Texture)WroughtIronIngot.LaidIcon() ?? icon;   // (over its 2 x 1 - 2026-11-23 19:25)
            if (laid && (s.kind == ItemKind.FiredBrick || s.kind == ItemKind.UnfiredBrick)) icon = (Texture)BrickModel.LaidIcon(s.kind == ItemKind.FiredBrick) ?? icon;   // (over its 2 x 1 - 2026-11-23 19:36)
            if (laid && (s.kind == ItemKind.IngotMold || s.kind == ItemKind.UnfiredIngotMold)) icon = (Texture)IngotMoldModel.LaidIcon(s) ?? icon;   // (over its 2 x 2 or 1 x 2 - 2026-11-23 19:36)
            if (laid && ClayStick.Is(s.kind)) icon = (Texture)ClayStick.LaidIcon(s.kind) ?? icon;   // (the medium's over its 2 x 1 - 2026-11-25 12:53)   // (over its 4 x 1, as the Large Rod - 2026-11-22 21:22, user: "let make a clay stick")   // (a rot iron plate or stick over its slots - 2026-11-18 16:22)
            if (laid && s.kind == ItemKind.WoodenTongs) icon = (Texture)WoodenTongs.LaidIcon(Durability.HandleLook(s)) ?? icon;   // (stood up over their three slots - 2026-11-17 20:49)
            if (laid && s.kind == ItemKind.StoneHammer) icon = (Texture)StoneHammer.LaidIcon(Durability.HandleLook(s)) ?? icon;   // (stood up over its six slots, as the axe - 2026-11-17 19:17)
            if (laid && s.kind == ItemKind.ScrapPickaxe) icon = (Texture)ScrapPickaxeModel.LaidIcon(Durability.HandleLook(s)) ?? icon;   // (2026-10-31)
            if (laid && s.kind == ItemKind.ScrapAxe) icon = (Texture)ScrapAxeModel.LaidIcon(Durability.HandleLook(s)) ?? icon;   // (2026-11-12)
            if (laid && s.kind == ItemKind.ScrapShovel) icon = (Texture)ScrapShovelModel.LaidIcon(Durability.HandleLook(s)) ?? icon;
            if (laid && s.kind == ItemKind.ScrapSword) icon = (Texture)ScrapSwordModel.LaidIcon(Durability.HandleLook(s)) ?? icon;   // (laid across its four slots - 2026-11-27)
            if (laid && s.kind == ItemKind.Shovel) icon = (Texture)ShovelModel.LaidIcon(Durability.HandleLook(s), Durability.BirchBladed(s)) ?? icon;   // (stood up over its six slots, 2026-10-27)   // (stood up over its six slots)
            if (laid && SpiderHandle.Is(s)) icon = SpiderHandle.Icon(s, true) ?? icon;   // (on a spider's leg - 2026-11-13 17:35)
            if (laid && SilkLashing.Is(s)) icon = SilkLashing.Over(s, icon, true);   // (a tool lashed with silk: its rope in silk over its slots too - 2026-11-13)
            if (SharpStick.Is(s)) icon = (Texture)SharpStick.Icon(icon) ?? icon;   // (sharpened: its picture with the end cut to a point - 2026-10-29)
            if (Skewer.Loaded(s)) icon = (Texture)Skewer.Icon(icon, s) ?? icon;   // (a skewer: the meat's picture over the stick's end - 2026-10-30 00:47)
            if (FoodState.HeatLevel(s) > 0) icon = (Texture)RotOverlay.HotEighths(icon as Texture2D, FoodState.GlowStep(s, drawingFurnace)) ?? icon;   // (smooth between levels since 2026-11-22 - the lit furnace's own not cooling)   // (hot metal glowing, fading as it cools - 2026-11-21 21:52)
            if (FoodState.Kept(s) && (FoodState.Stage(s) > 0 || FoodState.Frozen(s))) icon = (Texture)RotOverlay.For(icon as Texture2D, FoodState.Stage(s), FoodState.Frozen(s)) ?? icon;   // (and frozen: frosted over - RotOverlay.Frost, 2026-11-06)   // (stale or rotten worked into its picture, not a tint - 2026-10-30 03:44, user: "lets bake spoiling/rotting in to a texture overlay for there models")
            float lift = 0f;
            // (over two slots one above the other: a torch's tall picture, if there is one)
            if (r.height > r.width * 1.5f)
            {
                var tall = s.kind == ItemKind.Torch ? torchTall : s.kind == ItemKind.PutOutTorch ? putOutTall : s.kind == ItemKind.UnlitTorch ? unlitTall : null;
                if (tall != null && Durability.HandleLook(s) > 0) tall = (Texture)TorchIconArt.For(Durability.HandleLook(s), s.kind == ItemKind.Torch, s.kind == ItemKind.UnlitTorch, true) ?? tall;   // (made with another stick - 2026-10-30 03:28)
                if (tall != null) { icon = tall; lift = Mathf.Round(r.height * 0.07f); }   // (and slid up a little in its slots)
            }
            if (icon != null)
            {
                // a glow round food's picture in the colour of the temperature you're in - pulsing as it nears freezing or cooking (CarriedHeat.Glow,
                // 2026-11-06 17:15, user: "Ok lets give food items a colored glow to there icons depending on temp")
                // (every item since 2026-11-23 02:58, user: "ok lets aplie the Its temperature - the glow round its pictures to all items even if it has no
                //  effect on them": food and hot metal by their own temperature, anything else by the temperature it's in - FoodState.Temp's round, yours)
                if (CarriedHeat.Glow(s, out var glow))   // (its own temperature since 2026-11-07 00:11)
                {
                    GUI.color = new Color(glow.r, glow.g, glow.b, glow.a * Mathf.Clamp01(bright));
                    float gx = r.width * 0.1f, gy = r.height * 0.1f;   // (inside the slot, not past it - smaller since 2026-11-06 17:26; it reached 12% out)
                    GUI.DrawTexture(new Rect(r.x + gx, r.y + gy, r.width - gx * 2f, r.height - gy * 2f), CarriedHeat.GlowTexture());
                }
                GUI.color = FoodState.Tint(s, bright);   // (tinted for food's state - frozen, soft, stale, rotten: 2026-10-29 23:33)
                if (s.kind == ItemKind.Block && ItemIcons.Block(s.block) == null)
                {
                    // animated textures (lava, water) are a tall strip of frames: show just the first
                    float frames = icon.height > icon.width ? icon.height / (float)icon.width : 1f;
                    GUI.DrawTextureWithTexCoords(ir, icon, new Rect(0f, 0f, 1f, 1f / frames));
                }
                else
                {
                    // the tools are drawn to the slot's edges; the blocks' cubes a little smaller, in from them
                    float edge = s.kind == ItemKind.Block ? inset * 1.15f : inset * 0.4f;
                    var dr = new Rect(r.x + edge, r.y + edge - lift, r.width - edge * 2f, r.height - edge * 2f);
                    // (a big thing over slots taller or wider than square: the middle of its picture, filling them)
                    var uv = new Rect(0f, 0f, 1f, 1f);
                    float iconAspect = icon.width / (float)icon.height, boxAspect = dr.width / dr.height;
                    if (laid && CampfireRigs.Is(s.kind) && dr.height > dr.width * 1.5f)
                    {
                        // a spit roaster or smoker over its one-by-three slots: its diagonal bundle turned upright to run the length of them
                        // (2026-11-23, user: "lets make the roster and smoker 1X3" - the bundle lies at about 147 degrees across its square picture,
                        //  so turned 57 degrees back it stands straight up; the square drawn a little shorter than the slots so its ends stay inside)
                        float side = Mathf.Min(dr.height * 0.88f, dr.width * 2.9f);
                        var sq = new Rect(dr.center.x - side * 0.5f, dr.center.y - side * 0.5f, side, side);
                        var was = GUI.matrix;
                        GUIUtility.RotateAroundPivot(-57f, dr.center);
                        GUI.DrawTexture(sq, icon);
                        GUI.matrix = was;
                        dr = new Rect(0f, 0f, 0f, 0f);
                    }
                    else if (laid)
                    {
                        // laid over its slots: the whole picture, fitted inside them (never cut off at the sides - 2026-10-26, user:
                        // "fix the large flint icon so it's not cut off": its one-by-three picture lost its edges to the slots' insets)
                        if (boxAspect < iconAspect) { float nh = dr.width / iconAspect; dr = new Rect(dr.x, dr.y + (dr.height - nh) * 0.5f, dr.width, nh); }
                        else if (boxAspect > iconAspect) { float nw = dr.height * iconAspect; dr = new Rect(dr.x + (dr.width - nw) * 0.5f, dr.y, nw, dr.height); }
                    }
                    else if (boxAspect < iconAspect * 0.95f) { float k = boxAspect / iconAspect; uv = new Rect((1f - k) * 0.5f, 0f, k, 1f); }
                    else if (boxAspect > iconAspect * 1.05f) { float k = iconAspect / boxAspect; uv = new Rect(0f, (1f - k) * 0.5f, 1f, k); }
                    GUI.DrawTextureWithTexCoords(dr, icon, uv);
                }
            }
            GUI.matrix = before;
            r = counted;
            // how worn a tool is (2026-10-26: durability): a thin bar along the bottom of its slots once it's been used - pale bone
            // when it's fresh, going to a dried-blood red as it's worn away
            if (Durability.ShowsBar(s))   // (and a head's times left as a head, 16:42)
            {
                float f = Durability.BarFraction(s);
                float bh = Mathf.Max(2f, Mathf.Round(3f * u)), bx = r.x + Mathf.Round(r.width * 0.16f), bw = Mathf.Round(r.width * 0.68f);
                var bar = new Rect(bx, r.yMax - Mathf.Round(6f * u) - bh, bw, bh);
                Fill(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), new Color(0.04f, 0.035f, 0.03f, 0.9f));
                Fill(new Rect(bar.x, bar.y, Mathf.Max(1f, Mathf.Round(bar.width * f)), bar.height), Color.Lerp(new Color(0.55f, 0.12f, 0.08f), new Color(0.78f, 0.74f, 0.62f), f));
                GUI.color = Color.white;
            }
            // food cooking or freezing as you carry it: the same thin bar, filling ember orange toward its next cooking step or icy blue
            // toward freezing (CarriedHeat.Progress - 2026-11-07 00:01, user: "when food is cooking in invintory give it a bar at the bottem of the icon same for when its goinf to freeze")
            else if (CarriedHeat.Progress(s, out float pf, out Color pc))
            {
                float bh = Mathf.Max(2f, Mathf.Round(3f * u)), bx = r.x + Mathf.Round(r.width * 0.16f), bw = Mathf.Round(r.width * 0.68f);
                var bar = new Rect(bx, r.yMax - Mathf.Round(6f * u) - bh, bw, bh);
                Fill(new Rect(bar.x - 1f, bar.y - 1f, bar.width + 2f, bar.height + 2f), new Color(0.04f, 0.035f, 0.03f, 0.9f));
                Fill(new Rect(bar.x, bar.y, Mathf.Max(1f, Mathf.Round(bar.width * pf)), bar.height), pc);
                GUI.color = Color.white;
            }
            // how many are in the stack, small in the corner - in creative too since 2026-10-26 (user: "have a little number on the
            // icons in the inventory and on the hotbar to show their stack amount"; it was hidden in creative, where using doesn't spend)
            if (s.count > 1)
            {
                var st = Text(Mathf.RoundToInt(17f * u), TextAnchor.LowerRight);
                var cr = new Rect(r.x, r.y, r.width - Mathf.Round(4f * u), r.height - Mathf.Round(1f * u));
                string n = "x" + s.count;   // (an x before it, 2026-10-26, user: "put an X next to the item stack counter")
                float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.Label(new Rect(cr.x + o, cr.y + o, cr.width, cr.height), n, st);
                GUI.color = Pale;
                GUI.Label(cr, n, st);
            }
            // how much string a spool or a Sewing Kit holds, small in the top-right corner in the string's own tan (the stack's count keeps the
            // bottom-right, its tier the top-left) - 2026-11-16 17:54, user: "lets have a number on the item icon to show the amount of string"
            if (Sewing.Is(s.kind))
            {
                var ss = Text(Mathf.RoundToInt(15f * u), TextAnchor.UpperRight);
                var sr = new Rect(r.x, r.y + Mathf.Round(2f * u), r.width - Mathf.Round(4f * u), r.height);
                string held = Sewing.Held(s).ToString();
                float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.Label(new Rect(sr.x + o, sr.y + o, sr.width, sr.height), held, ss);
                GUI.color = Sewing.Held(s) > 0 ? new Color(0.80f, 0.74f, 0.55f, 0.95f) : new Color(0.55f, 0.5f, 0.42f, 0.8f);   // (dimmer when it's empty)
                GUI.Label(sr, held, ss);
                GUI.color = Color.white;
            }
            // its tier - a tool's, a food's or a block's (BlockTiers.TierOf) - as the Forgotten script's sign for that number, small in the
            // top-left corner (2026-11-03 00:21, user: "lets use our symbloe numbers in the corner to represect tears"); the plain number
            // if the font hasn't the signs
            int tier = BlockTiers.TierOf(s);
            if (tier >= 0 && tier <= 9)
            {
                var ts = Text(Mathf.RoundToInt(15f * u), TextAnchor.UpperLeft);
                var tr = new Rect(r.x + Mathf.Round(4f * u), r.y + Mathf.Round(2f * u), r.width, r.height);
                string sign = ForgottenScript.Sealed(tier.ToString());
                float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
                GUI.color = new Color(0f, 0f, 0f, 0.9f);
                GUI.Label(new Rect(tr.x + o, tr.y + o, tr.width, tr.height), sign, ts);
                GUI.color = new Color(Pale.r * 0.92f, Pale.g * 0.82f, Pale.b * 0.62f, 0.95f);   // (a little warmer than the count)
                GUI.Label(tr, sign, ts);
                GUI.color = Color.white;
            }
        }

        /// <summary>A thing's picture, as the pack draws it (for a mold to take a thing's outline from - IngotMoldModel, 2026-11-16).</summary>
        public Texture IconOf(ItemStack s) => Icon(s);
        Texture Icon(ItemStack s)
        {
            if (SilkCord.Is(s)) return SilkCord.Silken(Icon(SilkCord.Plain(s)));   // (a silk cord: the fiber one's picture in silk - 2026-11-07 21:26)
            if (SilkLashing.Is(s)) return SilkLashing.Over(s, Icon(SilkLashing.Plain(s)), false);   // (a tool lashed with silk: its rope in silk - 2026-11-13)
            if (SpiderHandle.Is(s)) return SpiderHandle.Icon(s, false) ?? Icon(SpiderHandle.Plain(s));   // (a tool on a spider's leg: its own picture - 2026-11-13 17:35)
            if (SpiderLeg.Is(s)) return SpiderLeg.Icon(SpiderLeg.SizeOf(s.kind));   // (a spider leg: its own picture - 2026-11-07 21:37)
            if (CrudePlate.Is(s.kind)) return CrudePlate.Icon(s.kind, (s.uses & 1) != 0);   // (crude wooden plate armour - 2026-11-14 01:12)
            switch (s.kind)
            {
                case ItemKind.Block:
                    if (s.block == null) return null;
                    var drawn = ItemIcons.Block(s.block);   // (the cube, three-quarters on)
                    if (drawn != null) return drawn;
                    return s.block.material != null ? s.block.material.mainTexture : null;   // (standing grass: flat)
                // (a torch made with a crude stick, a crude birch one or a bone shows it - 2026-10-30 03:28: TorchIconArt)
                case ItemKind.Torch: return Durability.HandleLook(s) > 0 ? (Texture)TorchIconArt.For(Durability.HandleLook(s), true, false, false) ?? torchIcon : torchIcon;
                case ItemKind.PutOutTorch: return Durability.HandleLook(s) > 0 ? (Texture)TorchIconArt.For(Durability.HandleLook(s), false, false, false) ?? putOutIcon : putOutIcon;
                case ItemKind.UnlitTorch: return Durability.HandleLook(s) > 0 ? (Texture)TorchIconArt.For(Durability.HandleLook(s), false, true, false) ?? unlitIcon : unlitIcon;
                case ItemKind.Backpack: return (Texture)BackpackModel.Icon() ?? backpackIcon;   // (baked from its model since 2026-10-26 22:47; the old drawn one if that can't be read)
                case ItemKind.PaleSlime: return slimeIcon;
                case ItemKind.Rat: return ratIcon;
                case ItemKind.RawMeat: case ItemKind.CookedMeat: case ItemKind.SmokedMeat: case ItemKind.DriedMeat: case ItemKind.Hide: case ItemKind.Animal: case ItemKind.Wool: case ItemKind.Feather: case ItemKind.Egg:
                case ItemKind.SmallBone: case ItemKind.MediumBone: case ItemKind.LargeBone: case ItemKind.BoneMeal: case ItemKind.BoneNeedle: case ItemKind.Fat: case ItemKind.SpoiledMeat: case ItemKind.BearHide: case ItemKind.BearClaw: case ItemKind.BearTooth: case ItemKind.SpiderSilk: case ItemKind.SpiderFang: case ItemKind.SpiderChitin: case ItemKind.SpiderHead: return BeastItems.Icon(s);   // (bones, 2026-10-29)
                case ItemKind.WoodenNeedle: return WoodenNeedle.Icon(s);   // (baked from its model - 2026-11-15)
                case ItemKind.Spool: case ItemKind.SewingKit: return Sewing.Icon(s);   // (baked from their models - 2026-11-15)
                case ItemKind.PineSeed: case ItemKind.BirchSeed: return TreeSeeds.Icon(s.kind);   // (tree seeds, baked from their model - 2026-10-30)
                case ItemKind.Ring: return ringIcon;
                // (the sticks: the pictures made from their models on the Rocks, Flint and Sticks page, 2026-10-26 - ItemIconArt;
                // the hand-drawn pixel ones only if those can't be loaded)
                case ItemKind.Stick: return (Texture)(Durability.BirchStick(s) ? ItemIconArt.BirchStick(1) : ItemIconArt.Stick(1)) ?? stickIcon;   // (a birch stick its own - 2026-11-28)
                case ItemKind.SmallStick: return (Texture)(Durability.BirchStick(s) ? ItemIconArt.BirchStick(0) : ItemIconArt.Stick(0)) ?? smallStickIcon;
                case ItemKind.LargeStick: return (Texture)(Durability.BirchStick(s) ? ItemIconArt.BirchStick(2) : ItemIconArt.Stick(2)) ?? largeStickIcon;
                case ItemKind.RopeFiber: return (Texture)RopeFiberModel.Icon() ?? ropeFiberIcon;
                case ItemKind.ShortString: return ShortStringModel.Icon();   // (baked from its model, 2026-10-26)
                case ItemKind.String: return StringModel.Icon();             // (baked from its model, 2026-10-26)
                case ItemKind.LongString: return LongStringModel.Icon();     // (baked from its model, 2026-10-26)
                case ItemKind.CrudeFiberHood: case ItemKind.CrudeFiberTunic: case ItemKind.CrudeFiberTrousers: case ItemKind.CrudeFiberFootWrap: case ItemKind.CrudeFiberGlove: return CrudeCloth.Icon(s.kind);   // (2026-11-12)
                case ItemKind.RopeBelt: return RopeBeltModel.Icon();         // (baked from its model, 2026-10-26)
                case ItemKind.ShortRope: return ShortRopeModel.Icon();   // (baked from its model)
                case ItemKind.Rope: return RopeModel.Icon();             // (baked from its model)
                case ItemKind.WovenFabric: return WovenFabricModel.Icon();
                case ItemKind.CutLog: return CutLogModel.Icon(false);       // (baked from its model, 2026-10-26)
                case ItemKind.CutBirchLog: return CutLogModel.Icon(true);
                case ItemKind.SpitRoaster: case ItemKind.SmokerStick: return (Texture)CampfireRigs.Icon(s.kind, s.uses) ?? CrudeStickModel.Icon(false);   // (a photograph of its model - 2026-11-02)
                case ItemKind.Campfire: return (Texture)CampfireModel.Icon(false, (byte)(s.uses & 63)) ?? CrudePlankModel.Icon(false);   // (a photograph of its model, 2026-10-28)
                case ItemKind.BurntPlank: return (Texture)BurningPlankPictures.BurntIcon((s.uses & Durability.BirchBlade) != 0, false) ?? CrudePlankModel.Icon(false);   // (01:08)
                case ItemKind.BurntTorch: return BurntTorchArt.For(Durability.HandleLook(s));   // (baked from the torch's model, burnt down, its stick shown - 2026-11-04, user: "lets just make it a burnt down tourch")
                case ItemKind.BurningPlank: case ItemKind.PutOutPlank: return (Texture)BurningPlankIcon((s.uses & Durability.BirchBlade) != 0, false, s.kind == ItemKind.BurningPlank) ?? CrudePlankModel.Icon(false);   // (2026-10-27 23:56)
                case ItemKind.CrudePlank: return CrudePlankModel.Icon(false);   // (baked from its model, 2026-10-26)
                case ItemKind.CrudeBirchPlank: return CrudePlankModel.Icon(true);   // (baked from its model, 2026-10-26)
                case ItemKind.CrudeSquare: return CrudeSquareModel.Icon(false);     // (baked from its model, 2026-10-26)
                case ItemKind.CrudeBirchSquare: return CrudeSquareModel.Icon(true);
                case ItemKind.CrudeStick: return CrudeStickModel.Icon(false);       // (baked from its model, 2026-10-26)
                case ItemKind.CrudeBirchStick: return CrudeStickModel.Icon(true);
                case ItemKind.CrudeMediumStick: return CrudeMediumStickModel.Icon(false);   // (baked from its model, 2026-10-26)
                case ItemKind.CrudeBirchMediumStick: return CrudeMediumStickModel.Icon(true);
                case ItemKind.CrudeShortStick: return CrudeShortStickModel.Icon(false);      // (baked from its model, 2026-10-26)
                case ItemKind.CrudeBirchShortStick: return CrudeShortStickModel.Icon(true);
                case ItemKind.ClayLump: case ItemKind.MediumClayLump: case ItemKind.SmallClayLump: return ClayLumpModel.IconOf(s.kind);   // (baked from its model, 2026-10-27; by size 2026-11-17)
                case ItemKind.WroughtIronIngot: return WroughtIronIngot.Icon();   // (baked from its model - 2026-11-16)
                case ItemKind.RotIronThird: case ItemKind.RotIronNugget: case ItemKind.RotIronPlate: case ItemKind.RotIronStick: case ItemKind.RotIronPlateHalfLarge: case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronPlateMedium: case ItemKind.RotIronPlateSmall: case ItemKind.RotIronStickMedium: case ItemKind.RotIronStickSmall: case ItemKind.RotIronBall: case ItemKind.RotIronChisel: case ItemKind.RotIronPipe: case ItemKind.RotIronPipeMedium: case ItemKind.RotIronPipeShort: return RotIronPiece.Icon(s.kind);   // (2026-11-17 00:39)
                case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.UnfiredClayStickSmall: case ItemKind.ClayStickSmall: return ClayStick.Icon(s.kind);   // (2026-11-22 21:22, user: "let make a clay stick")
                case ItemKind.UnfiredBrick: return BrickModel.Icon(false);   // (baked from its model - 2026-11-17 18:56)
                case ItemKind.FiredBrick: case ItemKind.Charcoal: case ItemKind.Ash: return FurnaceItems.Icon(s);
                case ItemKind.UnfiredIngotMold: case ItemKind.IngotMold: return IngotMoldModel.Icon(s);   // (baked from its model - 2026-11-11 01:49)
                case ItemKind.UnfiredCrucible: case ItemKind.ClayCrucible: return CrucibleModel.Icon(s);   // (baked from its model, as it is - 2026-11-08 18:43)   // (the Crude Furnace's makings - 2026-11-07; charcoal and ash - 2026-11-08 15:02)
                case ItemKind.Shovel: return ShovelModel.Icon(Durability.HandleLook(s), Durability.BirchBladed(s));   // (2026-10-27)
                case ItemKind.CrudeShield: case ItemKind.SmallCrudeShield: case ItemKind.LargeCrudeShield: return ShieldModel.Icon(s.kind);   // (baked from its model - 2026-11-11; the three sizes, 2026-11-12)
                case ItemKind.ScrapAxe: return ScrapAxeModel.Icon(Durability.HandleLook(s));   // (baked from its model, 2026-11-12)
                case ItemKind.ScrapShovel: return ScrapShovelModel.Icon(Durability.HandleLook(s));
                case ItemKind.ScrapSword: return ScrapSwordModel.Icon(Durability.HandleLook(s));   // (2026-11-27)
                case ItemKind.ScrapPickaxe: return ScrapPickaxeModel.Icon(Durability.HandleLook(s));   // (baked from its model, 2026-10-31)
                case ItemKind.WoodenTongs: return WoodenTongs.Icon(Durability.HandleLook(s));   // (baked from its model - 2026-11-17 01:12)
                case ItemKind.StoneHammer: return StoneHammer.Icon(Durability.HandleLook(s));   // (its handle's wood, as the axe's - 2026-11-17 19:17)   // (baked from its model - 2026-11-17 00:58)
                case ItemKind.FlintAxe: return FlintAxeModel.Icon(Durability.HandleLook(s));   // (its handle's wood, 2026-10-27)
                case ItemKind.FlintKnife: return FlintKnifeModel.Icon(Durability.HandleLook(s));   // (baked from its model, 2026-10-26)     // (baked from its model, 2026-10-26)
                case ItemKind.LongRope: return LongRopeModel.Icon();     // (baked from its model)   // (a render of its model; the pixel one if that can't be read)
                default: return null;
            }
        }

        // Where the hotbar is along the bottom of the screen - the same whether the tablet's open or not
        // (it isn't part of the tablet: opening it leaves the hotbar where it is, and it's used there).
        // how many places the strip along the bottom holds: the hotbar's, and worn gear's (set each frame, from QuickSlots)
        static int hudSlots = HandSlots;
        struct Hud
        {
            public float u, slot, gap, pad, px;
            public Rect strip, handPiece;
            float x, y;
            public Hud(float w, float h)
            {
                u = HudSize.ScreenUnit(h, 0.7f) * HudSize.Scale;   // (times the HUD size setting)
                slot = Mathf.Round(54f * u); gap = Mathf.Round(8f * u); pad = Mathf.Round(9f * u);
                px = Mathf.Max(1f, Mathf.Round(2f * u));
                // (three places since 2026-11-03; worn gear's places - the belt's - join the same strip, one hotbar: 01:56, user: "lets make it
                // all one tool bar when expanded and lets keep it center")
                int n = Mathf.Max(1, hudSlots);
                float row = n * slot + (n - 1) * gap;
                // the strip centred along the bottom, the left hand's piece just to its left
                float piece = slot + pad * 2f, apart = Mathf.Round(14f * u);
                x = Mathf.Round((w - row) * 0.5f); y = h - slot - Mathf.Round(20f * u);
                strip = new Rect(x - pad, y - pad, row + pad * 2f, slot + pad * 2f);
                handPiece = new Rect(strip.x - apart - piece, strip.y, piece, strip.height);
                // health, mana and hunger: three carved bars in a row just above the strip
                float th = Mathf.Round(50f * u), lift = Mathf.Round(12f * u);   // (the plate they're on, this tall)
                trackers = new Rect(strip.x, strip.y - lift - th, strip.width, th);
                Top = trackers.y - Mathf.Round(6f * u);
            }
            public Rect trackers;
            /// <summary>The top of it all (the bars over the strip).</summary>
            public float Top;
            public Rect Slot(int i) => new Rect(x + i * (slot + gap), y, slot, slot);
            public Rect HandSlot => new Rect(handPiece.x + pad, y, slot, slot);
            /// <summary>The worn belt's piece of stone, to the right of the strip as the left hand's is to its left (2026-10-26).</summary>
            /// <summary>A worn belt's place: on the same strip, after the hotbar's own (2026-11-03 01:56).</summary>
            public Rect BeltSlot(int k) => Slot(HandSlots + k);
        }

        /// <summary>The hotbar along the bottom of the screen: a strip of the same stone. Returns its top.</summary>
        public float DrawHotbar() => DrawHotbar(-1);

        // (hover: the place the pointer's over, as on the tablet - a hotbar slot 0 - 8, or the left hand)
        float DrawHotbar(int hover)
        {
            var hud = new Hud(Screen.width, Screen.height);
            float u = hud.u, px = hud.px;
            var strip = hud.strip;
            Fill(new Rect(strip.x + 4f * u, strip.y + 4f * u, strip.width, strip.height), new Color(0f, 0f, 0f, 0.35f));
            Stone(strip, px);
            Bevel(strip, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.16f), new Color(0f, 0f, 0f, 0.45f));
            Outline(strip, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.8f));
            for (int i = 0; i < HandSlots; i++)
            {
                DrawSlot(hud.Slot(i), slots[i], i == Selected, hover == i, u);
            }
            // the left hand: its own small piece of stone to the left
            var lh = hud.handPiece;
            Fill(new Rect(lh.x + 4f * u, lh.y + 4f * u, lh.width, lh.height), new Color(0f, 0f, 0f, 0.35f));
            Stone(lh, px);
            Bevel(lh, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.16f), new Color(0f, 0f, 0f, 0.45f));
            Outline(lh, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.8f));
            DrawSlot(hud.HandSlot, gear[(int)Gear.LeftHand], false, hover == GearView + (int)Gear.LeftHand, u);
            // the rope belt, worn: its slots on the same strip, after the hotbar's (one toolbar since 2026-11-03 01:56)
            var belt = Belt;
            if (belt != null)
            {
                for (int k = 0; k < BeltSlots; k++) DrawSlot(hud.BeltSlot(k), belt[k], Selected == HandSlots + k, hover == BeltView + k, u);
            }

            float top = DrawTrackers(hud);
            if (Time.unscaledTime < noteUntil && note.Length > 0 && !IsOpen)   // (open, the tablet's just above)
            {
                var st = Text(Mathf.RoundToInt(17f * u), TextAnchor.MiddleCenter);
                GUI.color = new Color(Pale.r, Pale.g, Pale.b, Mathf.Clamp01((noteUntil - Time.unscaledTime) / 0.6f) * 0.9f);
                GUI.Label(new Rect(0f, top - 62f * u, Screen.width, 24f * u), note, st);
            }
            GUI.color = Color.white;
            return top;
        }

        // Health, mana and hunger: three runes over the hotbar, close together on one plate
        // of the same stone, each in a round socket - a bleeding heart, an open eye, a steaming bowl. Each glows
        // in its colour, brighter the fuller it is, and a ring of little marks round it lights up like a
        // clock face as it fills (one mark a point). Low, it pulses; hurt, the health one flares red.
        static readonly Color HealthColor = new Color(0.62f, 0.09f, 0.07f, 1f);
        static readonly Color ManaColor = new Color(0.36f, 0.40f, 0.86f, 1f);
        static readonly Color HungerColor = new Color(0.80f, 0.56f, 0.22f, 1f);
        static readonly Color OxygenColor = new Color(0.55f, 0.84f, 0.92f, 1f);
        /// <summary>How many runes the plate holds: health, mana, hunger (oxygen has its own, popping out when needed).</summary>
        const int RuneCount = 3;
        // the oxygen plate: how far out it is (0 tucked away - 1 out), and how long it's been full
        float oxygenOut, oxygenFullFor, oxygenLastT = -1f;
        /// <summary>Seconds the oxygen plate stays out after your breath is back to full.</summary>
        const float OxygenLinger = 1.2f;
        static Texture2D discTex, glowTex;
        float DrawTrackers(Hud hud)
        {
            var stats = PlayerStats.Instance;
            if (stats == null) return hud.strip.y;   // (shown in creative too)
            float u = hud.u;
            var row = hud.trackers;
            float hurt = Mathf.Clamp01(1f - (Time.time - stats.HurtAt) / 0.6f);
            // one plate of stone, centred on the screen above the hotbar, the three close together on it
            float pad = Mathf.Round(4f * u), size = row.height - pad * 2f, gap = Mathf.Round(2f * u);
            float w = size * RuneCount + gap * (RuneCount - 1) + pad * 2f;
            var plate = new Rect(Mathf.Round(Screen.width * 0.5f - w * 0.5f), row.y, w, row.height);   // (centred on the screen)
            FancyPlate(plate, u, hud.px);
            Rect At(int n) => new Rect(plate.x + pad + n * (size + gap), plate.y + pad, size, size);
            // between them: a line cut down
            float lw = Mathf.Max(1f, Mathf.Round(u));
            for (int m = 1; m < RuneCount; m++)
            {
                float lx = Mathf.Round(plate.x + pad + m * (size + gap) - gap * 0.5f - lw * 0.5f);
                Fill(new Rect(lx, plate.y + pad * 3f, lw, plate.height - pad * 6f), new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(lx + lw, plate.y + pad * 3f, lw, plate.height - pad * 6f), new Color(Pale.r, Pale.g, Pale.b, 0.1f));
            }
            TrackerRune(At(0), stats.Health / PlayerStats.Max, HealthColor, "health", u, hud.px, hurt, true, true);   // (these three can overcharge)
            TrackerRune(At(1), stats.Mana / PlayerStats.Max, ManaColor, "mana", u, hud.px, 0f, true, true);
            TrackerRune(At(2), stats.Hunger / PlayerStats.Max, HungerColor, "hunger", u, hud.px, 0f, true, true);
            DrawOxygen(stats, plate, size, pad, u, hud.px, hurt);
            DrawBlights(plate, size, pad, gap, u, hud.px);   // (blights - Wet the first - on their own plate, InventoryBlights.cs)
            if (Endless)
            {
                // (its own plate, the same as the runes', the count and its reset button side by side on it)
                var dp = DeathPlateRect(hud);
                FancyPlate(dp, u, hud.px);
                var reset = DeathResetRect(hud);
                float dl = Mathf.Max(1f, Mathf.Round(u)), dx = Mathf.Round(reset.x - Mathf.Round(5f * u));
                Fill(new Rect(dx, dp.y + Mathf.Round(12f * u), dl, dp.height - Mathf.Round(24f * u)), new Color(0f, 0f, 0f, 0.45f));
                Fill(new Rect(dx + dl, dp.y + Mathf.Round(12f * u), dl, dp.height - Mathf.Round(24f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.1f));
                DeathTab(DeathTabRect(hud), stats, u, hud.px);
                ResetButton(reset, hoverReset, u, hud.px);
            }
            GUI.color = Color.white;
            return hud.Top;
        }

        // Breath: its own small plate, one socket, that pops out from behind the right end of the runes'
        // plate when it's needed (your head under, or breath not yet back) and tucks itself away again
        // a little while after it's full. It pulses as it runs low, and flares as you drown.
        void DrawOxygen(PlayerStats stats, Rect plate, float size, float pad, float u, float px, float hurt)
        {
            if (Event.current.type == EventType.Repaint)
            {
                float now = Time.unscaledTime, dt = oxygenLastT < 0f ? 0f : Mathf.Min(now - oxygenLastT, 0.1f);
                oxygenLastT = now;
                bool full = stats.Oxygen >= PlayerStats.Max - 0.01f && !stats.HeadUnder;
                oxygenFullFor = full ? oxygenFullFor + dt : 0f;
                bool want = !full || oxygenFullFor < OxygenLinger;
                if (oxygenOut <= 0f && full) want = false;   // (never out to begin with: stays away)
                oxygenOut = Mathf.MoveTowards(oxygenOut, want ? 1f : 0f, dt / (want ? 0.22f : 0.3f));
            }
            if (oxygenOut <= 0.001f) return;
            float e = Mathf.Round(plate.height * 0.3f / px) * px;   // (each plate's point, as FancyPlate draws it)
            var op = new Rect(plate.xMax + e * 2f + Mathf.Round(10f * u), plate.y, size + pad * 2f, plate.height);
            // popping out: from behind the plate's end, growing with a little overshoot; going back, it just shrinks away
            float t = oxygenOut;
            float grow = t >= 1f ? 1f : 1f + 2.2f * Mathf.Pow(t - 1f, 3f) + 1.2f * Mathf.Pow(t - 1f, 2f);   // (ease out, past 1 a moment)
            var pivot = new Vector3(op.x - e, op.center.y, 0f);
            var before = GUI.matrix;
            GUI.matrix = before * Matrix4x4.Translate(pivot) * Matrix4x4.Scale(new Vector3(grow, grow, 1f)) * Matrix4x4.Translate(-pivot);
            FancyPlate(op, u, px);
            var r = new Rect(op.x + pad, op.y + pad, size, size);
            TrackerRune(r, stats.Oxygen / PlayerStats.Max, OxygenColor, "oxygen", u, px, stats.HeadUnder && stats.Oxygen <= 0f ? hurt : 0f);
            GUI.matrix = before;
        }

        // creative: where the death count's reset button goes - left of the plate, clear of its pointed
        // end - and the death count's stone, left of that (so the button's on its right)
        static Rect PlateRect(Hud hud)
        {
            var row = hud.trackers;
            float pad = Mathf.Round(4f * hud.u), size = row.height - pad * 2f, gap = Mathf.Round(2f * hud.u);
            float w = size * RuneCount + gap * (RuneCount - 1) + pad * 2f;
            return new Rect(Mathf.Round(Screen.width * 0.5f - w * 0.5f), row.y, w, row.height);
        }
        // the death count's own plate (its body - its points draw out either side), well left of the runes'
        static Rect DeathPlateRect(Hud hud)
        {
            var plate = PlateRect(hud);
            float e = Mathf.Round(plate.height * 0.3f / hud.px) * hud.px;   // (each plate's point, as FancyPlate draws it)
            float w = Mathf.Round(150f * hud.u);
            return new Rect(plate.x - e - Mathf.Round(40f * hud.u) - e - w, plate.y, w, plate.height);
        }
        // on it: the reset button at the right, the skull and count at the left
        static Rect DeathResetRect(Hud hud)
        {
            var dp = DeathPlateRect(hud);
            float bw = Mathf.Round(76f * hud.u), bh = Mathf.Round(26f * hud.u);   // (room for RESET with a margin either side)
            return new Rect(dp.xMax - Mathf.Round(8f * hud.u) - bw, Mathf.Round(dp.center.y - bh * 0.5f), bw, bh);
        }
        static Rect DeathTabRect(Hud hud)
        {
            var dp = DeathPlateRect(hud);
            var reset = DeathResetRect(hud);
            float x0 = dp.x + Mathf.Round(4f * hud.u);
            return new Rect(x0, dp.y, reset.x - Mathf.Round(10f * hud.u) - x0, dp.height);
        }
        bool hoverReset;   // (the pointer's on the reset button - it can only be pressed with the tablet open)

        // the reset button: a small stone button, RESET cut into it
        void ResetButton(Rect r, bool hover, float u, float px)
        {
            bool held = hover && Mouse.current != null && Mouse.current.leftButton.isPressed;
            Fill(new Rect(r.x + 2f * u, r.y + 3f * u, r.width, r.height), new Color(0f, 0f, 0f, held ? 0.15f : 0.4f));
            Stone(r, px);
            Fill(r, new Color(0f, 0f, 0f, 0.12f));
            if (hover) Fill(r, new Color(Warm.r, Warm.g, Warm.b, held ? 0.14f : 0.09f));
            var light = new Color(Pale.r, Pale.g, Pale.b, 0.26f);
            var dark = new Color(0f, 0f, 0f, 0.6f);
            Bevel(r, Mathf.Max(1f, Mathf.Round(2f * u)), held ? dark : light, held ? light : dark);
            Outline(r, Mathf.Max(1f, Mathf.Round(1.5f * u)), new Color(0f, 0f, 0f, 0.85f));
            var st = Text(Mathf.RoundToInt(13f * u), TextAnchor.MiddleCenter);
            float o = Mathf.Max(1f, Mathf.Round(1f * u)), dip = held ? o : 0f;
            var lr = new Rect(r.x + dip, r.y + dip, r.width, r.height);
            GUI.color = new Color(0f, 0f, 0f, 0.85f);
            GUI.Label(new Rect(lr.x + o, lr.y + o, lr.width, lr.height), "RESET", st);
            GUI.color = hover ? Warm : MenuWhite;   // (white like the menus - 19:04)
            GUI.Label(lr, "RESET", st);
            GUI.color = Color.white;
        }

        // The plate the runes are set in: a long stone plaque, its ends drawn out a little to points in
        // steps (like the stone's own pixels), and a groove cut along it inside.
        void FancyPlate(Rect body, float u, float p)
        {
            float e = Mathf.Round(body.height * 0.3f / p) * p;   // (how far each end draws out)
            var whole = new Rect(body.x - e, body.y - p * 4f, body.width + e * 2f, body.height + p * 4f);
            int crest = 0;   // (rows of a crest on top, each a step narrower: none, kept plain)
            // its outline, shadow, stone and edges, a column (or row) at a time
            void Shape(float ox, float oy, int pass)
            {
                // pass 0: shadow; 1: outline (grown by a pixel); 2: stone; 3: lit top / shaded foot of each step
                float grow = pass == 1 ? Mathf.Max(1f, Mathf.Round(1.5f * u)) : 0f;
                void Part(Rect r, bool topEdge, bool footEdge)
                {
                    r = new Rect(r.x + ox - grow, r.y + oy - (topEdge ? grow : 0f), r.width + grow * 2f, r.height + (topEdge ? grow : 0f) + (footEdge ? grow : 0f));
                    if (pass == 0) Fill(r, new Color(0f, 0f, 0f, 0.4f));
                    else if (pass == 1) Fill(r, new Color(0f, 0f, 0f, 0.85f));
                    else if (pass == 2) { StonePart(r, whole, p); Fill(r, new Color(0f, 0f, 0f, 0.1f)); }
                    else
                    {
                        if (topEdge) Fill(new Rect(r.x, r.y, r.width, p), new Color(Pale.r, Pale.g, Pale.b, 0.22f));
                        if (footEdge) Fill(new Rect(r.x, r.yMax - p, r.width, p), new Color(0f, 0f, 0f, 0.5f));
                    }
                }
                Part(body, true, true);
                for (float c = 0f; c < e; c += p)
                {
                    float h = Mathf.Round(body.height * (1f - (c + p) / (e + p)) / (p * 2f)) * p * 2f;
                    if (h <= 0f) break;
                    float y = Mathf.Round(body.center.y - h * 0.5f);
                    Part(new Rect(body.x - c - p, y, p, h), true, true);
                    Part(new Rect(body.xMax + c, y, p, h), true, true);
                }
                for (int k = 0; k < crest; k++)
                {
                    float cw = (crest * 2 + 3 - k * 2) * p;
                    Part(new Rect(Mathf.Round(body.center.x - cw * 0.5f), body.y - (k + 1) * p, cw, p), true, false);
                }
            }
            Shape(3f * u, 4f * u, 0);
            Shape(0f, 0f, 1);
            Shape(0f, 0f, 2);
            Shape(0f, 0f, 3);
            // the groove cut along inside, its ends drawn in towards the points
            float lw = Mathf.Max(1f, Mathf.Round(u)), inset = p * 2f;
            var dark = new Color(0f, 0f, 0f, 0.45f);
            var lip = new Color(Pale.r, Pale.g, Pale.b, 0.12f);
            Fill(new Rect(body.x, body.y + inset, body.width, lw), dark);
            Fill(new Rect(body.x, body.y + inset + lw, body.width, lw), lip);
            Fill(new Rect(body.x, body.yMax - inset - lw, body.width, lw), dark);
            Fill(new Rect(body.x, body.yMax - inset, body.width, lw), lip);
        }

        // a little diamond of pixels (size 1: three across; 2: five), brass with a glint, or (brass false) cut dark
        void Gem(Vector2 c, float p, int size, bool brass)
        {
            var body = brass ? new Color(0.55f, 0.43f, 0.26f, 1f) : new Color(0f, 0f, 0f, 0.5f);
            var edge = new Color(0f, 0f, 0f, brass ? 0.8f : 0f);
            for (int dy = -size; dy <= size; dy++)
            {
                int half = size - Mathf.Abs(dy);
                var r = new Rect(Mathf.Round(c.x - (half + 0.5f) * p), Mathf.Round(c.y + (dy - 0.5f) * p), (half * 2 + 1) * p, p);
                if (brass) Fill(new Rect(r.x - p, r.y, r.width + p * 2f, p), edge);
                Fill(r, body);
            }
            if (brass)
            {
                Fill(new Rect(Mathf.Round(c.x - 0.5f * p), Mathf.Round(c.y - (size + 0.5f) * p) - p, p, p), edge);
                Fill(new Rect(Mathf.Round(c.x - 0.5f * p), Mathf.Round(c.y + (size + 0.5f) * p), p, p), edge);
                Fill(new Rect(Mathf.Round(c.x - (size > 1 ? 1.5f : 0.5f) * p), Mathf.Round(c.y - (size > 1 ? 1.5f : 0.5f) * p), p, p), new Color(1f, 0.86f, 0.6f, 0.85f));   // (its glint)
            }
        }

        // a piece of the stone, its grain lined up with the whole it's part of
        void StonePart(Rect r, Rect whole, float px)
        {
            if (stone == null) { Fill(r, new Color(0.3f, 0.29f, 0.28f, 1f)); return; }
            GUI.color = StoneTint;
            float tw = stone.width * px, th = stone.width * px;
            GUI.DrawTextureWithTexCoords(r, stone, new Rect((r.x - whole.x) / tw, (whole.yMax - r.yMax) / th, r.width / tw, r.height / th));
        }

        // creative: on its plate, a skull cut in and under it how many times you've died
        void DeathTab(Rect r, PlayerStats stats, float u, float px)
        {
            float flare = Mathf.Clamp01(1f - (Time.time - stats.DeathCountedAt) / 1.2f);
            if (flare > 0f) Fill(new Rect(r.x, r.y + Mathf.Round(4f * u), r.width, r.height - Mathf.Round(8f * u)), new Color(0.8f, 0.1f, 0.06f, 0.3f * flare));
            var t = Sign("death");
            if (t != null)
            {
                float cellPx = Mathf.Max(2f, Mathf.Round(r.height * 0.4f / t.height));
                float sw = cellPx * t.width, sh = cellPx * t.height;
                var sr = new Rect(Mathf.Round(r.center.x - sw * 0.5f), Mathf.Round(r.y + r.height * 0.14f), sw, sh);
                float o = Mathf.Max(1f, Mathf.Round(u));
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(sr.x - o, sr.y - o, sw, sh), t);
                GUI.color = Color.Lerp(new Color(Pale.r, Pale.g, Pale.b, 0.6f), new Color(1f, 0.3f, 0.2f, 1f), flare);
                GUI.DrawTexture(sr, t);
            }
            Engrave(new Rect(r.x, r.yMax - Mathf.Round(22f * u), r.width, Mathf.Round(18f * u)), stats.Deaths.ToString(), Mathf.RoundToInt(15f * u), TextAnchor.MiddleCenter, u);
            GUI.color = Color.white;
        }

        // Overcharge tiers (2026-10-31; ten of them, 0 - 9, since 16:27 - PlayerStats.TierTops): each tier past 0 is another lap of the ring,
        // its marks lit in the tier's colour (paler each tier, nearly white at 9) over the full lap of the tier below; the glow grows bigger and
        // brighter each tier, and the tier's number is cut small beside the rune.
        static Color TierTint(Color col, int tier) => tier <= 0 ? col : Color.Lerp(col, Color.white, 0.12f + 0.73f * (tier - 1) / (PlayerStats.Tiers - 2f));

        void TrackerRune(Rect r, float k, Color col, string sign, float u, float px, float flash, bool lowPulses = true, bool canOver = false)
        {
            float value = k * PlayerStats.Max;
            int tier = canOver ? PlayerStats.TierOf(value) : 0;
            // (how overcharged, 0 .. 2, for the glow: a step for each tier, plus how far through it)
            float over = tier > 0 ? 2f * (tier - 1 + PlayerStats.TierFill(value)) / (PlayerStats.Tiers - 1f) : 0f;
            k = Mathf.Clamp01(k);
            if (discTex == null) discTex = RoundTexture(64, false);
            if (glowTex == null) glowTex = RoundTexture(64, true);
            // (low, it pulses - a warning; lowPulses false for a blight's rune, where little is nothing to worry about)
            float pulse = lowPulses && k <= 0.2f ? 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            if (flash > 0f) Fill(r, new Color(1f, 0.25f, 0.15f, 0.3f * flash));   // (its part of the plate)
            Vector2 c = r.center;
            // the ring of marks round the socket: one a point, lit up to how full it is
            float ringR = r.width * 0.39f, dot = Mathf.Max(2f, Mathf.Round(2.5f * u));
            const int marks = 20;
            // (overcharged: the lap being filled, over the full lap of the tier below)
            float lap = tier > 0 ? PlayerStats.TierFill(value) : k;
            int lit = Mathf.CeilToInt(lap * marks - 0.001f);
            Color litCol = TierTint(col, tier), underCol = TierTint(col, tier - 1);
            float shimmer = tier > 0 ? 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * (3f + tier * 0.6f)) : 1f;
            for (int n = 0; n < marks; n++)
            {
                float ang = (n + 0.5f) / marks * Mathf.PI * 2f;   // (from the top, round to the right)
                var d = new Rect(Mathf.Round(c.x + Mathf.Sin(ang) * ringR - dot * 0.5f), Mathf.Round(c.y - Mathf.Cos(ang) * ringR - dot * 0.5f), dot, dot);
                if (n < lit) { Fill(d, new Color(litCol.r, litCol.g, litCol.b, (tier > 0 ? shimmer : 0.95f) * pulse)); }
                else if (tier > 0) Fill(d, new Color(underCol.r, underCol.g, underCol.b, 0.8f));
                else Fill(d, new Color(0f, 0f, 0f, 0.55f));
            }
            // the round socket, cut in
            float sock = r.width * 0.6f;
            var sr = new Rect(c.x - sock * 0.5f, c.y - sock * 0.5f, sock, sock);
            GUI.color = new Color(Pale.r, Pale.g, Pale.b, 0.14f);
            GUI.DrawTexture(new Rect(sr.x + 1f * u, sr.y + 1f * u, sock, sock), discTex);   // (its far lip catching the light)
            GUI.color = new Color(0.02f, 0.015f, 0.01f, 0.9f);
            GUI.DrawTexture(sr, discTex);
            // its glow, and the rune: brighter the fuller
            float g = (0.15f + 0.85f * k) * pulse;
            GUI.color = new Color(col.r, col.g, col.b, Mathf.Min(1f, 0.7f * g));   // (brighter than it was - 0.55 - 2026-10-31)
            float gs = sock * 1.15f;
            GUI.DrawTexture(new Rect(c.x - gs * 0.5f, c.y - gs * 0.5f, gs, gs), glowTex);
            if (over > 0f)
            {
                // overcharged: a bigger, brighter halo on top, in the tier's colour, growing with every point past full
                var oc = TierTint(col, tier);
                float big = sock * (1.3f + 0.45f * over) * (0.97f + 0.03f * shimmer);
                GUI.color = new Color(oc.r, oc.g, oc.b, Mathf.Min(1f, 0.35f + 0.3f * over) * shimmer);
                GUI.DrawTexture(new Rect(c.x - big * 0.5f, c.y - big * 0.5f, big, big), glowTex);
                // and the socket lit from inside
                GUI.color = new Color(oc.r, oc.g, oc.b, Mathf.Min(0.9f, 0.3f + 0.3f * over) * shimmer);
                GUI.DrawTexture(new Rect(c.x - gs * 0.5f, c.y - gs * 0.5f, gs, gs), glowTex);
            }
            var t = Sign(sign);
            if (t != null)
            {
                float cellPx = Mathf.Max(2f, Mathf.Round(sock * 0.62f / t.height));
                float sw = cellPx * t.width, sh = cellPx * t.height;
                var rr = new Rect(Mathf.Round(c.x - sw * 0.5f), Mathf.Round(c.y - sh * 0.5f), sw, sh);
                GUI.color = new Color(0f, 0f, 0f, 0.7f);
                GUI.DrawTexture(new Rect(rr.x - Mathf.Max(1f, Mathf.Round(u)), rr.y - Mathf.Max(1f, Mathf.Round(u)), sw, sh), t);
                float lift = 0.35f + 0.65f * k + 0.3f * over;   // (dim and dark near empty; bright, almost pale, full; past it, paler still)
                GUI.color = new Color(Mathf.LerpUnclamped(col.r * 0.45f, Mathf.Min(1f, col.r * 1.35f + 0.15f), lift),
                                      Mathf.LerpUnclamped(col.g * 0.45f, Mathf.Min(1f, col.g * 1.35f + 0.15f), lift),
                                      Mathf.LerpUnclamped(col.b * 0.45f, Mathf.Min(1f, col.b * 1.35f + 0.15f), lift), (0.55f + 0.45f * k) * pulse);
                GUI.DrawTexture(rr, t);
            }
            if (tier > 0)
            {
                // the tier's number, small, at the rune's lower right
                var st = Text(Mathf.RoundToInt(12f * u), TextAnchor.LowerRight);
                var nr = new Rect(r.x, r.y, r.width + Mathf.Round(2f * u), r.height + Mathf.Round(2f * u));
                float o = Mathf.Max(1f, Mathf.Round(u));
                GUI.color = new Color(0f, 0f, 0f, 0.85f);
                string tierSign = ForgottenScript.Sealed(tier.ToString());   // (in the Forgotten script's own number signs - 2026-11-03 01:47)
                GUI.Label(new Rect(nr.x + o, nr.y + o, nr.width, nr.height), tierSign, st);
                GUI.color = Color.Lerp(litCol, Color.white, 0.3f);
                GUI.Label(nr, tierSign, st);
            }
            GUI.color = Color.white;
        }

        // a round shape, white: solid with a crisp edge, or (glow) fading from the middle to nothing
        static Texture2D RoundTexture(int n, bool glow)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = glow ? "Rune Glow" : "Rune Socket", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float h = (n - 1) * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - h) * (x - h) + (y - h) * (y - h)) / h;
                    float a = glow ? Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f) : Mathf.Clamp01((1f - d) * h * 0.9f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(px); t.Apply(false);
            return t;
        }

        // The signs cut into the empty places on the page of what you wear: drawn like the letters
        // of the Forgotten script, on its own 7 x 9 grid (# = cut) - a helmet, a pauldron for
        // each shoulder, a breastplate, a buckled belt, legs, an open hand, a boot, an
        // eye-in-a-diamond charm, a ring with a stone set on it, and a buckled backpack.
        static readonly Dictionary<string, string[]> SignArt = new Dictionary<string, string[]>
        {
            // (a helmet since 2026-10-26, user: "make the head symbol look more like a helmet" - it was a crowned head): a domed cap,
            // a brow band, the eyes either side of a nose guard, cheek guards down the sides
            ["head"] = new[] { "..###..", ".#...#.", "#.....#", "#.....#", "#######", "#..#..#", "#..#..#", "##.#.##", ".#...#." },
            ["shoulders"] = new[] { ".......", "...#...", "..###..", ".#...#.", "#.....#", "##...##", "#.#.#.#", ".......", "......." },
            ["chest"] = new[] { "#######", "#..#..#", ".#.#.#.", ".#.#.#.", "..###..", "..#.#..", "...#...", "...#...", "......." },
            ["waist"] = new[] { ".......", ".......", "..###..", "#######", "#.#.#.#", "#######", "..###..", ".......", "...#..." },
            ["pants"] = new[] { ".#####.", ".#...#.", ".#.#.#.", ".#.#.#.", ".#...#.", ".#...#.", ".#...#.", "##...##", "......." },
            ["hand"] = new[] { "#.#.#..", "#.#.#..", "#.#.#.#", "#####.#", "#....#.", "#...#..", ".###...", "..#....", "..#...." },
            ["foot"] = new[] { "..#....", "..#....", "..#....", "..#....", "..#....", "..##...", "..#.##.", ".#....#", "#######" },
            // a crown (2026-10-26 23:43): three points on a band, a jewel set in the middle one
            ["crown"] = new[] { ".......", ".......", "#..#..#", "##.#.##", "#.###.#", "#######", "#.....#", "#######", "......." },
            // the cloth under the armour (2026-10-26): a hood (a peaked cowl round a face), a tunic with its sleeves, cloth trousers
            // drawn in at the waist, a hand wound round with strips, a foot wound round with strips
            ["hood"] = new[] { "...#...", "..#.#..", ".#...#.", "#..#..#", "#.#.#.#", "#.#.#.#", "#..#..#", "#.....#", "##...##" },
            ["tunic"] = new[] { ".##.##.", "#..#..#", "#.....#", "##...##", ".#...#.", ".#.#.#.", ".#...#.", ".#...#.", ".#####." },
            ["trousers"] = new[] { ".#####.", ".#.#.#.", ".#...#.", ".#.#.#.", ".#.#.#.", ".#.#.#.", ".#.#.#.", ".#.#.#.", "##.#.##" },
            ["wrap"] = new[] { "#.#.#..", "#.#.#..", "#.#.#.#", "#####.#", "#.#.##.", "##.##..", ".###...", "..#....", "..#...." },
            ["footwrap"] = new[] { "..#....", "..#....", "..##...", "..#.#..", "..##...", "..#.#..", "..##.#.", ".#.#..#", "#######" },
            // one shoulder (redrawn 2026-10-27, user: "redo the shoulder symbol"): a pauldron seen from the front - a domed cap over the
            // shoulder, a ridge, and two lames of plate stepping down and out over the arm, strap ends below; drawn for the right
            // shoulder (its lames hang to your left, the outside) and turned round for the left
            ["shoulder"] = new[] { "...###.", "..#...#", ".#....#", "#######", "#....#.", "######.", "#...#..", "#####..", ".#.#..." },
            ["charm"] = new[] { "...#...", "..#.#..", ".#...#.", "#..#..#", ".#...#.", "..#.#..", "...#...", ".......", ".#.#.#." },
            // a ring (redrawn 2026-10-27, user: "lets redo the ring symbol"): a cut stone held up in two prongs, its facets showing,
            // sat in its setting on a round band
            ["ring"] = new[] { "..#.#..", ".#####.", ".#.#.#.", "..###..", ".#...#.", "#.....#", "#.....#", ".#...#.", "..###.." },
            // health, mana, hunger (the bars over the hotbar): a heart with a drop falling from it, an
            // eye open in its ring, a bowl with steam rising
            ["health"] = new[] { ".......", ".##.##.", "#..#..#", "#.....#", ".#...#.", "..#.#..", "...#...", ".......", "...#..." },
            // oxygen: bubbles rising, the biggest at the bottom
            ["oxygen"] = new[] { "....#..", "...#.#.", "....#..", ".#.....", "#.#....", ".#..##.", "...#..#", "...#..#", "....##." },
            // the Wet blight (2026-10-31): a fat drop, a glint on its side, and two drips falling from under it
            ["wet"] = new[] { "...#...", "..#.#..", ".#...#.", "#.....#", "##....#", "#.#...#", ".#...#.", "..###..", ".#...#." },
            // the temperature blights (2026-10-31 03:15): Cool - a breeze curling past; Warm - a small sun; Freezing - a snowflake;
            // Melting - a flame
            ["cool"] = new[] { ".......", ".###...", "....#..", "#####..", ".......", "######.", "......#", "....##.", "......." },
            ["warm"] = new[] { ".......", "...#...", ".#...#.", "..###..", "#.###.#", "..###..", ".#...#.", "...#...", "......." },
            ["freezing"] = new[] { ".......", "...#...", ".#.#.#.", "..###..", "#######", "..###..", ".#.#.#.", "...#...", "......." },
            ["melting"] = new[] { "...#...", "..#....", "..##.#.", ".#.###.", ".#####.", "##.#.##", "#..#..#", ".#...#.", "..###.." },
            ["mana"] = new[] { ".......", "..###..", ".#...#.", "#..#..#", "#.###.#", "#..#..#", ".#...#.", "..###..", "......." },
            // the death count's reset: an arrow turning round back on itself
            ["reset"] = new[] { "..###.#", ".#...##", "#...###", "#......", "#.....#", "#.....#", ".#...#.", "..###..", "......." },
            // creative's death count: a skull, its eyes hollow, its jaw set
            ["death"] = new[] { "..###..", ".#...#.", "#.....#", "#.#.#.#", "#.....#", ".#...#.", "..#.#..", "..#.#..", "......." },
            ["hunger"] = new[] { "..#.#..", ".#.#...", "..#.#..", ".......", "#######", "#.....#", ".#...#.", "..###..", "......." },
            // a pack: a loop to carry it by, its flap buckled shut, a pocket sewn on
            // the campfire's places (2026-11-08 03:37, user: "ok lets look at the camp fire ui  and put the slots between the fuel and fire and lets give a symble for each slot"): fuel in the 3 x 3 - a flame over logs; the rig's - a spit on its two posts with meat on
            // it; the two places by it, which take nothing yet - a pot above, coals below
            ["fuel"] = new[] { "...#...", "...##..", "..###..", ".#####.", ".##.##.", "##...##", "##.#.##", ".#####.", "#######" },
            ["spit"] = new[] { ".......", "#.....#", "#######", "#.###.#", "#.###.#", "#.....#", "#.....#", "#.....#", "##...##" },
            ["pot"] = new[] { ".......", ".#####.", "#.....#", "#######", "#.....#", "#.....#", "#.....#", ".#####.", ".#...#." },
            ["coals"] = new[] { ".......", ".......", ".......", "..#.#..", ".#.#.#.", ".......", "#.###.#", "#######", ".#####." },
            // the Crude Furnace's places (2026-11-08 03:42): In - a lump of ore; Out - a bar; the spare place - tongs
            ["ore"] = new[] { ".......", ".......", "..###..", ".#####.", "##.####", "#####.#", ".#####.", "..###..", "......." },
            ["ingot"] = new[] { ".......", ".......", ".......", "..####.", ".#...##", "#######", "#.....#", "#######", "......." },
            ["tongs"] = new[] { "#.....#", ".#...#.", "..#.#..", "...#...", "..#.#..", ".#...#.", ".#...#.", ".#...#.", "##...##" },
            ["back"] = new[] { "..###..", ".#...#.", "#######", "#.....#", "#..#..#", "#.....#", "#.###.#", "#.#.#.#", ".#####." },
        };

        // which sign each place shows (and whether it's turned round, for the other hand or foot)
        static readonly string[] GearSign = { "head", "shoulder", "chest", "waist", "hand", "pants", "foot", "foot", "hand", "hand", "shoulder", "charm",
            "ring", "ring", "ring", "ring", "ring", "ring", "ring", "ring", "ring", "ring", "charm", "charm", "back",
            "hood", "tunic", "trousers", "wrap", "wrap", "footwrap", "footwrap", "crown", "crown", "crown", "crown" };
        static bool SignMirrored(int g) => g == (int)Gear.LeftFoot || g == (int)Gear.RightGlove || g == (int)Gear.LeftFootWrap || g == (int)Gear.RightHandWrap || g == (int)Gear.LeftShoulder;
        readonly Dictionary<string, Texture2D> signs = new Dictionary<string, Texture2D>();
        Texture2D Sign(string name)
        {
            if (signs.TryGetValue(name, out var t)) return t;
            t = null;
            if (SignArt.TryGetValue(name, out var art))
            {
                int w = art[0].Length, h = art.Length;
                t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "Sign " + name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[(h - 1 - y) * w + x] = art[y][x] == '#' ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
                t.SetPixels32(px); t.Apply(false);
            }
            signs[name] = t;
            return t;
        }

        // a vent: one slit cut across the width of the place, glowing with its light (if it has any)
        // A vent (redrawn 2026-10-27, user: "make the inventory armor lights look better"; its two slat bars taken out again 02:39,
        // "get rid of the little bars"): a slit cut in the stone; lit, a hot pale
        // core fading to torch orange at its ends, a soft bloom of warm light on the stone round it, and a slow uneven flicker - each
        // place out of step with the rest
        void DrawVent(Rect r, int g, float u)
        {
            float k = ventShown[g];
            if (k > 0f) k *= 0.8f + 0.2f * Mathf.PerlinNoise(Time.unscaledTime * 0.65f + g * 4.33f, g * 0.618f);
            var col = ventColor[g].a > 0f ? ventColor[g] : Warm;
            var hot = Color.Lerp(col, new Color(1f, 0.86f, 0.62f, 1f), 0.6f);   // (the core: the same light, hotter)
            float inset = Mathf.Round(r.width * 0.1f), px = Mathf.Max(1f, Mathf.Round(1f * u));
            var sr = new Rect(r.x + inset, r.y, r.width - inset * 2f, r.height);
            if (k > 0f)   // the bloom: three soft layers, wider and fainter outward, so it's brightest round the slit
                for (int i = 3; i >= 1; i--)
                {
                    float ex = sr.width * 0.12f * i, ey = r.height * 0.55f * i;
                    Fill(new Rect(sr.x - ex, sr.y - ey, sr.width + ex * 2f, sr.height + ey * 2f), new Color(col.r, col.g, col.b, 0.055f * k * (4 - i)));
                }
            Fill(sr, new Color(0.02f, 0.015f, 0.01f, 0.88f));   // cut in
            if (k > 0f)
            {
                var inner = new Rect(sr.x + px, sr.y + px, sr.width - px * 2f, sr.height - px * 2f);
                Fill(inner, new Color(col.r, col.g, col.b, k));   // orange through
                Fill(new Rect(inner.x + inner.width * 0.2f, inner.y, inner.width * 0.6f, inner.height), new Color(hot.r, hot.g, hot.b, 0.5f * k));
                Fill(new Rect(inner.x + inner.width * 0.35f, inner.y, inner.width * 0.3f, inner.height), new Color(hot.r, hot.g, hot.b, 0.6f * k));   // hotter in the middle
            }
            Fill(new Rect(sr.x, sr.y, sr.width, px), new Color(0f, 0f, 0f, 0.6f));   // its upper edge in shadow
            Fill(new Rect(sr.x, sr.yMax, sr.width, px), new Color(Pale.r, Pale.g, Pale.b, 0.14f));   // its lower lip
        }

        // an empty place's sign: faint, cut into the bottom of the slot
        void DrawSign(Rect r, int g, float u) => DrawSign(r, GearSign[g], SignMirrored(g), u);
        // (any sign by name - the campfire's places' too, 2026-11-08 03:37)
        void DrawSign(Rect r, string name, bool mirrored, float u)
        {
            var t = Sign(name);
            if (t == null) return;
            // (the script's own shape, 7 wide to 9 tall, whole pixels so its strokes stay even)
            float cellPx = Mathf.Max(1f, Mathf.Floor(r.height * 0.62f / t.height));
            float sw = cellPx * t.width, sh = cellPx * t.height;
            var sr = new Rect(Mathf.Round(r.center.x - sw * 0.5f), Mathf.Round(r.center.y - sh * 0.5f), sw, sh);
            var uv = mirrored ? new Rect(1f, 0f, -1f, 1f) : new Rect(0f, 0f, 1f, 1f);
            float o = Mathf.Max(1f, Mathf.Round(1f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTextureWithTexCoords(new Rect(sr.x - o, sr.y - o, sr.width, sr.height), t, uv);
            // (2026-10-27: cut a little deeper - 0.42, it was 0.3 - with a faint warmth round it, as if lit from within)
            GUI.color = new Color(Warm.r, Warm.g, Warm.b, 0.07f);
            for (int dx = -1; dx <= 1; dx++) for (int dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0) GUI.DrawTextureWithTexCoords(new Rect(sr.x + dx * 2f * o, sr.y + dy * 2f * o, sr.width, sr.height), t, uv);
            GUI.color = new Color(Pale.r, Pale.g, Pale.b, 0.42f);
            GUI.DrawTextureWithTexCoords(sr, t, uv);
        }
        readonly System.Collections.Generic.List<Rect> wornPanels = new System.Collections.Generic.List<Rect>();

        // The making page: the 2 x 2 grid of places, an arrow cut into the stone, and where what they
        // make appears. Nothing can be made yet, so that place stays empty (the crafting table to come).
        // a campfire's 3 x 3 void (2026-10-29 02:10): full pack cells, in the middle of the space above the pack
        static Rect FireCell(Layout l, int k)
        {
            var area = l.Worn;
            // (on the left since 2026-11-02 19:04, user: "lets move the grid over to the left and on the right do a fire the goes up and down
            // depening on fuel time": the 3 x 3, a cell's gap, then the fire pit (FirePit) - the two together centred on the page)
            // (the Spit Roaster / Smoker Stick's place to its left since 2026-11-07 03:15, user: "lets put the spit/smoker slot on the first
            // page left of the item slots": FireRigSlot, a gap, the 3 x 3, a gap, the pit - all centred together)
            // (the three places - the rig's and the two by it - between the 3 x 3 and the pit since 2026-11-08 03:37, user: "ok lets look at the camp fire ui  and put the slots between the fuel and fire and lets give a symble for each slot": the 3 x 3, a gap, the
            // places, a gap, the pit)
            float c = l.cell, x0 = Mathf.Round(area.center.x - FireSpan * 0.5f * c), y0 = Mathf.Round(area.y + (area.height - 3f * c) * 0.5f + 0.15f * c);
            return new Rect(Mathf.Round(x0 + (k % 3) * c), Mathf.Round(y0 + (k / 3) * c), Mathf.Round(c), Mathf.Round(c));
        }
        // the 3 x 3, the gap and the pit across, in cells; the pit's width
        const float FireSpan = 1f + RigGap + 3f + FireGap + FirePitWidth, FireGap = 0.75f, FirePitWidth = 2.5f, RigGap = 0.6f;
        /// <summary>The two places above and below the rig's (2026-11-07 15:31, user: "lets put a slot above and below the spit and smoker
        /// slot" - chose: empty for now): level with the 3 x 3's top (0) and bottom (1) rows. They take nothing yet.</summary>
        static Rect FireSideSlot(Layout l, int i)
        {
            var m = FireCell(l, i == 0 ? 2 : 8);
            return new Rect(Mathf.Round(m.xMax + RigGap * l.cell), m.y, m.width, m.height);   // (right of the 3 x 3 since 2026-11-08 03:37 - left of it till then)
        }
        /// <summary>rigHover for the place above (+1) and below (+2) the rig's.</summary>
        const int SideSlotHover = CampfireRigs.Places + 1;
        /// <summary>The campfire's place for a Spit Roaster or a Smoker Stick: on the fire page, left of its 3 x 3, level with its middle
        /// row (2026-11-07; it was on the OVER THE FIRE page).</summary>
        static Rect FireRigSlot(Layout l)
        {
            var m = FireCell(l, 5);
            return new Rect(Mathf.Round(m.xMax + RigGap * l.cell), m.y, m.width, m.height);   // (right of the 3 x 3 since 2026-11-08 03:37)
        }
        /// <summary>The fire pit to the right of the campfire's 3 x 3: as tall as it, its fire as high as the fuel left.</summary>
        static Rect FirePit(Layout l)
        {
            var a = FireCell(l, 0); var b = FireRigSlot(l); var e = FireCell(l, 8);
            return new Rect(Mathf.Round(b.xMax + FireGap * l.cell), a.y, Mathf.Round(FirePitWidth * l.cell), e.yMax - a.y);   // (past the places' column since 2026-11-08 03:37)
        }
        /// <summary>A place of the 2 x 2 in the fire pit (2026-11-08 03:59, user: "lets put a 4x4 grid in the fire on the right side for both
        /// camp and furnace ui" - "i mean a 2x2", chose: real places): in the flames, centred in the pit both ways (since 04:07, user: "lets
        /// make shure there center" - lifted 0.3 cells off its floor till then); the campfire's and the furnace's alike. 0 1 over 2 3.</summary>
        static Rect FirePitCell(Layout l, int i)
        {
            var p = FirePit(l); float c = l.cell;
            float x0 = Mathf.Round(p.center.x - c), y0 = Mathf.Round(p.center.y - c);
            return new Rect(Mathf.Round(x0 + (i % 2) * c), Mathf.Round(y0 + (i / 2) * c), Mathf.Round(c), Mathf.Round(c));
        }
        /// <summary>A fire's heat tier, 0 - 9 (PitWork.Tier - 2026-11-08 16:26), right over its fire pit, the campfire's and the furnace's alike: in
        /// the Forgotten script's own number signs (ForgottenScript.Sealed) since 16:43 (user: "We have number symbols already use those in sread" -
        /// ten made-up marks, "heat0" ... "heat9", 16:26 - 16:43), cut into the plate as the slots' signs are - dark under, pale, warmer the hotter
        /// it burns (its outside steps, 3, 6, 9); the plain number if the font hasn't the signs.</summary>
        void DrawHeatTier(Layout l, int tier, float u)
        {
            tier = Mathf.Clamp(tier, 0, 9);
            var p = FirePit(l); float c = l.cell;
            var r = new Rect(Mathf.Round(p.center.x - c * 0.5f), Mathf.Round(p.y - c * 0.92f), Mathf.Round(c), Mathf.Round(c * 0.86f));
            var st = Text(Mathf.RoundToInt(c * 0.5f), TextAnchor.MiddleCenter);
            string sign = ForgottenScript.Sealed(tier.ToString());
            float o = Mathf.Max(1f, Mathf.Round(1.5f * u));
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(r.x - o, r.y - o, r.width, r.height), sign, st);
            float hot = PitWork.OutLevel(tier) / 3f;
            GUI.color = Color.Lerp(new Color(Pale.r, Pale.g, Pale.b, 0.5f), new Color(1f, 0.62f, 0.3f, 0.85f), hot);
            GUI.Label(r, sign, st);
            GUI.color = Color.white;
        }
        /// <summary>rigHover for the campfire's fire pit's 2 x 2 (+0 ... +3).</summary>
        const int PitHover = SideSlotHover + 2;
        /// <summary>The 2 x 2 over the fire's flames: a faint frame and faint lines between its places, then the places in the void, what's in them.</summary>
        void DrawPitCells(Layout l, System.Func<int, ItemStack> at, int hov, float u, System.Func<int, float> progress = null, bool lit = false)
        {
            var a = FirePitCell(l, 0); var d = FirePitCell(l, 3);
            var all = new Rect(a.x, a.y, d.xMax - a.x, d.yMax - a.y);
            float lw = Mathf.Max(1f, Mathf.Round(u));
            Outline(all, lw, new Color(Pale.r, Pale.g, Pale.b, 0.14f));
            var faint = new Color(Pale.r, Pale.g, Pale.b, 0.1f);
            Fill(new Rect(Mathf.Round(a.xMax - lw * 0.5f), all.y, lw, all.height), faint);
            Fill(new Rect(all.x, Mathf.Round(a.yMax - lw * 0.5f), all.width, lw), faint);
            for (int i = 0; i < 4; i++) DrawSlot(FirePitCell(l, i), at(i), false, hov == i, u, true);
            // (what's being charred or worked there: the fire's glow creeping along its foot, as a thing cooking has - 17:05)
            if (progress == null) return;
            for (int i = 0; i < 4; i++)
            {
                float p = Mathf.Clamp01(progress(i));
                if (p <= 0f) continue;
                var box = FirePitCell(l, i);
                float bh = Mathf.Max(2f, Mathf.Round(4f * u)), inset = Mathf.Round(6f * u);
                var track = new Rect(box.x + inset, box.yMax - inset - bh, box.width - inset * 2f, bh);
                Fill(track, new Color(0f, 0f, 0f, 0.6f));
                Fill(new Rect(track.x, track.y, Mathf.Round(track.width * p), bh), lit ? new Color(1f, 0.55f, 0.2f, 0.85f) : new Color(0.55f, 0.3f, 0.15f, 0.7f));
            }
        }
        /// <summary>A click on one place of a fire pit's 2 x 2, which takes anything: pick up all (half with a right click), put down all (one
        /// with a right click), add to one like it, or change places with what's there; shift-click puts what's there away in the pack.</summary>
        void PitPlaceClick(ref ItemStack place, bool lc, bool rc, int from)
        {
            if (!lc && !rc) return;
            var kb = Keyboard.current;
            bool shift = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
            if (carried.IsEmpty)
            {
                if (place.IsEmpty) return;
                if (shift && lc) { int rest = StowHere(place, false); if (rest <= 0) place = default; else { place.count = rest; Note("your pack is full"); } return; }
                int take = rc ? (place.count + 1) / 2 : place.count;
                carried = place.With(take); carriedFrom = from;
                if ((place.count -= take) <= 0) place = default;
                return;
            }
            var c = carried;
            if (!place.IsEmpty)
            {
                if (place.Same(c)) { int n = Mathf.Min(rc ? 1 : c.count, place.Max - place.count); place.count += n; c.count -= n; }
                else if (!rc) { var there = place; place = c; carried = there; carriedFrom = from; return; }
                else return;
            }
            else { int n = rc ? 1 : c.count; place = c.With(n); c.count -= n; }
            if (c.count <= 0) { carried = default; carriedFrom = -1; } else carried = c;
        }
        // where the carried thing's anchor place is over the campfire's void (held by its middle, as over the pack)
        Vector2 FireAnchorPoint(Vector2 mp, Layout l)
        {
            if (carried.IsEmpty || !ShapeBounds(carried, out int x0, out int x1, out int y1)) return mp;
            return mp - new Vector2((x0 + x1) * 0.5f, y1 * 0.5f) * l.cell;
        }

        // a click on the campfire's 3 x 3 (k: the place under the pointer, or under the carried thing's anchor): as the pack - pick up all
        // (half with a right click) of what's there, put down all (one with a right click) where it fits, add to one like it, or change
        // places with what's there; shift-click puts what's there away in the pack
        void FireClick(int k, Mouse mouse, bool shift)
        {
            bool lc = mouse.leftButton.wasPressedThisFrame, rc = mouse.rightButton.wasPressedThisFrame;
            if (!lc && !rc) return;
            var fire = OpenFire;
            var cover = Campfires.Cover(craft);
            int a = cover[k] >= 0 ? cover[k] : k;
            if (carried.IsEmpty)
            {
                if (craft[a].IsEmpty) return;
                if (shift && lc)
                {
                    int rest = StowHere(craft[a], false);
                    if (rest <= 0) craft[a] = default; else { craft[a].count = rest; Note("your pack is full"); }
                }
                else
                {
                    int take = rc ? (craft[a].count + 1) / 2 : craft[a].count;
                    carried = craft[a].With(take); carriedFrom = CraftBase + a;
                    if ((craft[a].count -= take) <= 0) craft[a] = default;
                }
                if (craft[a].IsEmpty && fire != null) fire.cookT[a] = 0f;
                return;
            }
            var c = carried.Doused;
            if (!craft[a].IsEmpty)
            {
                if (craft[a].Same(c))
                {
                    int n = Mathf.Min(rc ? 1 : c.count, craft[a].Max - craft[a].count);
                    craft[a].count += n; c.count -= n;
                }
                else if (!rc)
                {
                    // change places, if what's carried fits where that was
                    if (!Campfires.Burns(c)) { Note("only things that burn go in the fire - hold food or a torch to it instead"); return; }   // (fuel only - 2026-10-31)
                    var there = craft[a]; craft[a] = default;
                    if (Campfires.Fits(craft, Campfires.Cover(craft), c, a)) { craft[a] = c; carried = there; carriedFrom = CraftBase + a; if (fire != null) fire.cookT[a] = 0f; return; }
                    craft[a] = there;
                    Note("it won't fit there");
                    return;
                }
            }
            else
            {
                if (!Campfires.Burns(c)) { Note("only things that burn go in the fire - hold food or a torch to it instead"); return; }   // (fuel only - 2026-10-31)
                if (!Campfires.Fits(craft, cover, c, k)) { Note("it won't fit there"); return; }
                int n = rc ? 1 : c.count;
                craft[k] = c.With(n); c.count -= n;
                if (fire != null) fire.cookT[k] = 0f;
            }
            if (c.count <= 0) { carried = default; carriedFrom = -1; } else carried = c;
        }

        // The making page at a campfire: its 3 x 3 void of things to burn and to cook, with how much it has left to burn (a bar beside it),
        // under the fire's name. Each thing cooking has the fire's glow creeping along its foot as it's done
        void DrawFire(Layout l, float u)
        {
            var fire = OpenFire;
            var area = l.Worn;
            // (no heading since 2026-11-07 03:19, user: "git rid of the text at the top" - it read THE CAMPFIRE - BURNING / NOT LIT ...)
            var first = FireCell(l, 0);
            var all = new Rect(first.x, first.y, FireCell(l, 8).xMax - first.x, FireCell(l, 8).yMax - first.y);
            Void(all, u);
            float lw = Mathf.Max(1f, Mathf.Round(u));
            var faint = new Color(Pale.r, Pale.g, Pale.b, 0.06f);
            for (int i = 1; i < 3; i++)
            {
                Fill(new Rect(Mathf.Round(all.x + i * l.cell - lw * 0.5f), all.y, lw, all.height), faint);
                Fill(new Rect(all.x, Mathf.Round(all.y + i * l.cell - lw * 0.5f), all.width, lw), faint);
            }
            var cover = Campfires.Cover(craft);
            int hk = hovered >= CraftView && hovered < CraftView + CraftMax ? hovered - CraftView : -1;
            int hoverAnchor = hk >= 0 ? (cover[hk] >= 0 ? cover[hk] : hk) : -1;
            // (a big thing carried over it lights every place it would take there)
            HashSet<int> lands = null;
            if (hk >= 0 && !carried.IsEmpty && ShapeOf(carried) != null) { var fp = Campfires.Foot(carried, hk); if (fp != null) lands = new HashSet<int>(fp); }
            for (int k = 0; k < CraftMax; k++)
            {
                bool big = cover[k] >= 0 || ShapeOf(craft[k]) != null;
                bool hov = k == hk || (big && (cover[k] >= 0 ? cover[k] : k) == hoverAnchor) || (lands != null && lands.Contains(k));
                DrawSlot(FireCell(l, k), big ? default : craft[k], false, hov, u, true);
                // (no sign in the 3 x 3's empty places since 2026-11-08 03:40, user: "ok get rid of the invintory fire symbol" - a flame over logs 03:37 - 03:40)
            }
            var glow = new Color(1f, 0.55f, 0.2f, 0.85f);
            var ember = new Color(0.55f, 0.3f, 0.15f, 0.7f);
            for (int k = 0; k < CraftMax; k++)
            {
                if (craft[k].IsEmpty) continue;
                var fp = Campfires.Foot(craft[k], k) ?? new[] { k };
                Rect box = FireCell(l, fp[0]);
                foreach (int c in fp) { var r = FireCell(l, c); box = Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax)); }
                if (ShapeOf(craft[k]) != null) DrawItem(box, craft[k], u, k == hoverAnchor ? 1f : 0.95f, true);
                // (cooking: the glow creeping along its foot)
                if (fire != null && fire.cookT[k] > 0f && !Campfires.CookResult(craft[k]).IsEmpty)
                {
                    float bh = Mathf.Max(2f, Mathf.Round(4f * u)), inset = Mathf.Round(6f * u);
                    var track = new Rect(box.x + inset, box.yMax - inset - bh, box.width - inset * 2f, bh);
                    Fill(track, new Color(0f, 0f, 0f, 0.6f));
                    Fill(new Rect(track.x, track.y, Mathf.Round(track.width * Mathf.Clamp01(fire.cookT[k] / Campfires.CookTime)), bh), fire.lit ? glow : ember);
                }
            }
            // how much it has left to burn: the fire in the pit beside the 3 x 3, as high as the fuel left (it was a bar to the left of the
            // 3 x 3 till 2026-11-02 19:04)
            DrawFirePit(FirePit(l), fire, l.cell, u);
            DrawHeatTier(l, fire != null ? fire.Tier : 0, u);   // (its heat tier over the fire - 2026-11-08 16:26)
            DrawPitCells(l, i => fire != null ? fire.pit[i] : default, rigHover >= PitHover ? rigHover - PitHover : -1, u,
                i => fire != null ? PitWork.Progress(fire.pit[i], fire.pitT[i], false) : 0f, fire != null && fire.lit);   // (the 2 x 2 in its flames - 2026-11-08 03:59; charring with the glow along its foot - 17:05)
            DrawRigSlot(FireRigSlot(l), fire, l.cell, u);
            for (int i = 0; i < 2; i++)
            {
                DrawSlot(FireSideSlot(l, i), default, false, rigHover == SideSlotHover + i, u);   // (above and below it - empty for now)
                DrawSign(FireSideSlot(l, i), i == 0 ? "pot" : "coals", false, u);   // (their signs - 2026-11-08 03:37)
            }
        }

        // the rig's own place (on the fire page, left of the 3 x 3): the Spit Roaster or Smoker Stick on the fire, or a faint sign of a rod
        // on two posts; its name cut under it
        void DrawRigSlot(Rect rr, Campfires.Fire fire, float c, float u)
        {
            byte rig = fire != null ? fire.rig : CampfireRigs.None;
            var rs = rig != CampfireRigs.None ? ItemStack.Of(CampfireRigs.KindOf(rig), 1) : default;
            if (!rs.IsEmpty) rs.uses = fire.rigSticks;   // (its sticks - 2026-11-02 20:36)
            DrawSlot(rr, rs, false, rigHover == CampfireRigs.Places, u);
            if (rs.IsEmpty) DrawSign(rr, "spit", false, u);   // (its sign cut as the worn places' are since 2026-11-08 03:37 - a faint rod on two posts drawn in bars till then)
            // (its name under it - SPIT OR SMOKER / SPIT / SMOKER - went 2026-11-07 15:31, user: "get ride of the text")
        }

        // ---- the fire pit (2026-11-02 19:04): a hollow cut in the stone, a bed of coals at its foot, and over them the torch's flame
        // flip-book (Torch_Flame_Flipbook, 16 frames of 8 x 16) - a big flame and two smaller beside it, their height from the fuel left:
        // low at a few seconds, filling the pit at MaxFuel (15 minutes). It eases to a new height (fed, it climbs). Not lit: cold coals, no
        // flame; burnt out: grey ash. (The two crossed logs over the coals went at 19:14.)
        static Texture2D flameBook, softGlow;
        float shownFlame = -1f;
        const int FlameBookFrames = 16;
        static Texture2D FlameBook()
        {
            if (flameBook == null) { flameBook = Resources.Load<Texture2D>("Torch/Torch_Flame_Flipbook"); if (flameBook != null) { flameBook.filterMode = FilterMode.Point; flameBook.wrapMode = TextureWrapMode.Clamp; } }
            return flameBook;
        }
        static Texture2D SoftGlow()
        {
            if (softGlow != null) return softGlow;
            const int n = 32;
            softGlow = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f, d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * d * d));
            }
            softGlow.SetPixels32(px); softGlow.Apply(false, true);
            return softGlow;
        }
        void DrawFirePit(Rect pit, Campfires.Fire fire, float c, float u) =>
            DrawPit(pit, fire != null && fire.lit, fire != null && fire.burnt && !fire.lit, fire == null ? 0f : Mathf.Clamp01(fire.fuel / Campfires.MaxFuel), c, u);
        // (a pit of coals and flames, as high as frac, `tall` times the campfire's - the Crude Furnace's smaller one between its places, 2026-11-07)
        void DrawPit(Rect pit, bool lit, bool burnt, float frac, float c, float u, float tall = 1f)
        {
            Void(pit, u);
            // the flame's height (in cells, its whole 8 x 16 frame - the flame itself fills the lower two thirds): 1.1 at nothing left,
            // 3.7 full - eased toward it (bigger, and the logs gone, 2026-11-02 19:14, user: "lets make the fires bigger and get rid of the sticks")
            float want = lit ? (1.1f + 2.6f * frac) * tall : 0f;
            if (shownFlame < 0f) shownFlame = want;
            shownFlame = Mathf.MoveTowards(shownFlame, want, Time.unscaledDeltaTime * 3f);
            // drawn inside the pit only (a tall flame's sparks are cut off at its top)
            GUI.BeginGroup(pit);
            float w = pit.width, h = pit.height;
            float px = Mathf.Max(2f, Mathf.Round(c / 16f));   // (one pixel of the coals)
            float baseY = Mathf.Round(h - 0.22f * c), cx = Mathf.Round(w * 0.5f);
            float t = Time.unscaledTime;
            // the glow on the pit's walls, swelling a little
            if (lit && shownFlame > 0.01f)
            {
                float g = shownFlame * c * (1.1f + 0.05f * Mathf.Sin(t * 7.3f));
                GUI.color = new Color(1f, 0.55f, 0.2f, 0.26f + 0.12f * frac);
                GUI.DrawTexture(new Rect(cx - g * 0.6f, baseY - g * 0.8f, g * 1.2f, g * 1.2f), SoftGlow());
            }
            // the flames: two smaller at the back either side, the big one in front in the middle, each on its own frame
            var book = FlameBook();
            if (lit && book != null && shownFlame > 0.01f)
            {
                DrawFlame(book, cx - Mathf.Round(0.5f * c), baseY + 2f * px, shownFlame * c * 0.72f, 5, t);
                DrawFlame(book, cx + Mathf.Round(0.52f * c), baseY + 2f * px, shownFlame * c * 0.78f, 11, t);
                DrawFlame(book, cx, baseY + 2f * px, shownFlame * c, 0, t);
            }
            // the bed: coals (glowing, lit; cold, not; grey ash, burnt out) - a low mound of pixels across the pit's floor
            int half = Mathf.Max(6, Mathf.FloorToInt(w * 0.42f / px));
            for (int i = -half; i <= half; i++)
            {
                int hh = 3 - Mathf.Abs(i) * 3 / (half + 1); if (hh < 1) hh = 1;
                for (int j = 0; j < hh; j++)
                {
                    float n = Mathf.Abs(Mathf.Sin(i * 12.9898f + j * 78.233f) * 43758.5453f) % 1f;
                    Color col;
                    if (lit) { float f = 0.55f + 0.45f * Mathf.Sin(t * (2f + 3f * n) + n * 6.3f); col = Color.Lerp(new Color(0.35f, 0.08f, 0.03f), new Color(1f, 0.55f + 0.25f * n, 0.18f), f * (0.6f + 0.4f * frac)); }
                    else if (burnt) col = Color.Lerp(new Color(0.32f, 0.31f, 0.3f), new Color(0.5f, 0.49f, 0.47f), n);
                    else col = Color.Lerp(new Color(0.12f, 0.1f, 0.09f), new Color(0.22f, 0.19f, 0.16f), n);
                    Fill(new Rect(cx + i * px - px * 0.5f, baseY + (2 - j) * px, px, px), col);
                }
            }
            GUI.EndGroup();
            GUI.color = Color.white;
        }
        // ---- the campfire's rig in its screen (2026-11-02 19:20 - CampfireRigs), on a page of its own to the right of the fire's since 19:35
        // (user: "lets just make them add a new page to the right and have the ui go there"; it was drawn in the fire pit): at a campfire the top
        // tablet has a third page, OVER THE FIRE - a place for the rig itself on the left (put a Spit Roaster or Smoker Stick in it to set it
        // on the fire; take it out to take it off, the meat off it first), and with one on, its three meat places on it in a row, over a low
        // row of the fire's flames (as high as its fuel). The spit's rod runs through the cuts; the smoker's is over them under its roof of
        // leaves, the cuts hung on strings, smoke rising round them while it's lit. Each cut has a bar along its foot as it goes on toward
        // its next step (the spit's the fire's glow, the smoker's smoke grey).
        int rigHover = -1;
        /// <summary>The top tablet's pages: what you wear, making (at a campfire its 3 x 3) - and at a campfire, over the fire (its rig).</summary>
        int TopPages => atFurnace ? 2 : atBox ? 1 + BPages : atFire && OpenFire != null && OpenFire.rig != CampfireRigs.None ? 3 : 2;   // (a Crude Box: what you wear, then its two pages - 2026-11-07 16:55)   // (the OVER THE FIRE page only once a rig's on - since 2026-11-07, its place is on the fire page)
        const int RigPage = 2;
        // ---- (its 3D view - 2026-11-02 19:41, user: "ok lets make a 3d mode for the smoker and fire spit" - went 2026-11-03 00:30, user: "also
        // for smoker and spit roast get rid of the 3d view in the menu": the page is the flat drawing only. RigView3D is no longer added to
        // the campfires, and these two always say there's nothing to show.)
        /// <summary>The campfire whose rig the page shows in 3D (none since 2026-11-03).</summary>
        public Campfires.Fire RigViewFire => null;
        /// <summary>Where the 3D view would be drawn (none since 2026-11-03).</summary>
        public Rect RigViewRect => default;
        Rect RigRect(Layout l, int j)
        {
            var area = l.Worn; float c = l.cell, cx = area.center.x, cy = Mathf.Round(area.y + area.height * 0.5f);
            if (j >= CampfireRigs.Places) return new Rect(Mathf.Round(cx - 3.6f * c), Mathf.Round(cy - 0.5f * c), Mathf.Round(c), Mathf.Round(c));
            return new Rect(Mathf.Round(cx - 1.3f * c + j * 1.3f * c - 0.5f * c), Mathf.Round(cy - 0.5f * c), Mathf.Round(c), Mathf.Round(c));
        }
        void DrawRigPage(Layout l, float u)
        {
            var fire = OpenFire;
            var area = l.Worn;
            float c = l.cell, px = Mathf.Max(1f, Mathf.Round(u)), time = Time.unscaledTime;
            byte rig = fire != null ? fire.rig : CampfireRigs.None;
            bool lit = fire != null && fire.lit, smoker = rig == CampfireRigs.Smoker;
            // (no heading since 2026-11-07 03:19 - it read THE SPIT ROASTER - ROASTING and so on)
            // (the rig's own place moved to the fire page, left of the 3 x 3 - 2026-11-07: FireRigSlot)
            if (rig == CampfireRigs.None) return;
            var p0 = RigRect(l, 0); var p2 = RigRect(l, CampfireRigs.Places - 1);
            // the hollow it hangs in: a void round the three places, the fire's flames low along its foot
            var hollow = new Rect(p0.x - Mathf.Round(0.4f * c), p0.y - Mathf.Round((smoker ? 0.75f : 0.45f) * c), p2.xMax - p0.x + Mathf.Round(0.8f * c), p0.height + Mathf.Round((smoker ? 0.75f : 0.45f) * c) + Mathf.Round(1.1f * c));
            Void(hollow, u);
            GUI.BeginGroup(hollow);
            {
                float w = hollow.width, h = hollow.height, foot = h - Mathf.Round(0.12f * c);
                float frac = fire == null ? 0f : Mathf.Clamp01(fire.fuel / Campfires.MaxFuel);
                var book = FlameBook();
                if (lit)
                {
                    float g = 1.6f * c;
                    GUI.color = new Color(1f, 0.55f, 0.2f, 0.18f + 0.1f * frac);
                    GUI.DrawTexture(new Rect(w * 0.5f - g * 1.4f, foot - g * 0.9f, g * 2.8f, g * 1.4f), SoftGlow());
                    if (book != null)
                        for (int i = 0; i < 6; i++)
                        {
                            float fh = c * (0.55f + 0.55f * frac) * (i % 2 == 0 ? 1f : 0.8f);
                            DrawFlame(book, Mathf.Round(w * (0.1f + i * 0.16f)), foot + 2f * px, fh, i * 3 + 1, time);
                        }
                }
                // the coals along its foot
                for (float x = Mathf.Round(0.1f * c); x < w - 0.1f * c; x += 2f * px)
                {
                    float n = Mathf.Abs(Mathf.Sin(x * 12.9898f) * 43758.5453f) % 1f;
                    Color col = lit ? Color.Lerp(new Color(0.35f, 0.08f, 0.03f), new Color(1f, 0.55f + 0.25f * n, 0.18f), (0.55f + 0.45f * Mathf.Sin(time * (2f + 3f * n) + n * 6.3f)) * (0.6f + 0.4f * frac))
                        : fire != null && fire.burnt ? new Color(0.4f, 0.39f, 0.38f) : new Color(0.15f, 0.12f, 0.1f);
                    Fill(new Rect(x, foot - (n > 0.5f ? 2f : 1f) * px * 2f, 2f * px, (n > 0.5f ? 2f : 1f) * px * 2f), col);
                }
            }
            GUI.EndGroup();
            GUI.color = Color.white;
            float th = Mathf.Max(3f, Mathf.Round(0.08f * c));
            float rodY = Mathf.Round(smoker ? p0.y - 0.28f * c : p0.center.y);
            var wood = new Color(0.3f, 0.24f, 0.18f); var woodLit = new Color(0.42f, 0.35f, 0.27f);   // (sticks in their bark - the smoker's since 20:10, the spit's 20:30)
            // the posts at the hollow's ends, and the rod across them
            foreach (float x in new[] { hollow.x + Mathf.Round(0.12f * c), hollow.xMax - Mathf.Round(0.12f * c) - th })
            {
                Fill(new Rect(x, rodY - th, th, hollow.yMax - Mathf.Round(0.08f * c) - (rodY - th)), wood);
                Fill(new Rect(x, rodY - th, px, hollow.yMax - Mathf.Round(0.08f * c) - (rodY - th)), woodLit);
            }
            Fill(new Rect(hollow.x + Mathf.Round(0.08f * c), rodY - th * 0.5f, hollow.width - Mathf.Round(0.16f * c), th), wood);
            Fill(new Rect(hollow.x + Mathf.Round(0.08f * c), rodY - th * 0.5f, hollow.width - Mathf.Round(0.16f * c), px), woodLit);
            if (!smoker)   // (the spit's stick lashed to its posts with string too - 20:30)
                foreach (float x in new[] { hollow.x + Mathf.Round(0.12f * c), hollow.xMax - Mathf.Round(0.12f * c) - th })
                    for (int i = 0; i < 3; i++) Fill(new Rect(x - px, rodY - th + i * px * 2f, th + px * 2f, px), new Color(0.62f, 0.55f, 0.3f));
            if (smoker)
            {
                // (its roof of leaves went at 2026-11-02 20:10, with the old recipe: now a bark rod lashed to the two sharpened posts with string)
                // the string's lashings where the rod crosses each post, and smoke rising round the cuts while it's lit
                var roof = new Rect(hollow.x, rodY - th * 0.5f - Mathf.Round(0.2f * c), hollow.width, Mathf.Round(0.16f * c));
                foreach (float x in new[] { hollow.x + Mathf.Round(0.12f * c), hollow.xMax - Mathf.Round(0.12f * c) - th })
                    for (int i = 0; i < 3; i++) Fill(new Rect(x - px, rodY - th + i * px * 2f, th + px * 2f, px), new Color(0.62f, 0.55f, 0.3f));
                if (lit)
                    for (int i = 0; i < 16; i++)
                    {
                        float ph = (time * 0.3f + i * 0.0617f * 1.7f) % 1f, sx = Mathf.Sin(i * 2.3f + time * 0.8f) * 0.25f * c;
                        float y = Mathf.Lerp(hollow.yMax - 0.7f * c, roof.yMax, ph), sz = Mathf.Round((0.14f + 0.26f * ph) * c);
                        GUI.color = new Color(0.62f, 0.62f, 0.64f, 0.2f * Mathf.Sin(ph * Mathf.PI));
                        GUI.DrawTexture(new Rect(hollow.x + (0.1f + (i * 0.618f % 1f) * 0.8f) * hollow.width + sx - sz * 0.5f, y - sz * 0.5f, sz, sz), SoftGlow());
                    }
                GUI.color = Color.white;
            }
            for (int j = 0; j < CampfireRigs.Places; j++)
            {
                var r = RigRect(l, j); var s = fire.rack[j];
                bool hov = rigHover == j;
                if (smoker) Fill(new Rect(Mathf.Round(r.center.x - px), rodY, px * 2f, Mathf.Max(0f, r.y + Mathf.Round(0.12f * r.height) - rodY)), new Color(0.62f, 0.55f, 0.3f));   // (its string)
                if (hov) { Fill(r, new Color(Warm.r, Warm.g, Warm.b, 0.08f)); Outline(r, Mathf.Max(1f, Mathf.Round(1.5f * u)), new Color(Warm.r, Warm.g, Warm.b, 0.45f)); }
                else if (s.IsEmpty) Outline(r, px, new Color(Pale.r, Pale.g, Pale.b, 0.16f));
                if (!s.IsEmpty) DrawItem(r, s, u, hov ? 1f : 0.95f);
                float p = CampfireRigs.Progress(fire, j);
                if (p > 0f)
                {
                    float bh = Mathf.Max(2f, Mathf.Round(4f * u)), inset = Mathf.Round(6f * u);
                    var track = new Rect(r.x + inset, r.yMax - bh - Mathf.Round(2f * u), r.width - inset * 2f, bh);
                    Fill(track, new Color(0f, 0f, 0f, 0.6f));
                    Fill(new Rect(track.x, track.y, Mathf.Round(track.width * p), bh), smoker ? new Color(0.72f, 0.74f, 0.78f, 0.85f) : lit ? new Color(1f, 0.55f, 0.2f, 0.85f) : new Color(0.55f, 0.3f, 0.15f, 0.7f));
                }
            }
        }
        // a click on the rig's place (j == Places) or one of its meat places
        void RigClick(int j, bool lc, bool rc, bool shift)
        {
            var fire = OpenFire; var cf = Campfires.Instance;
            if (fire == null || cf == null || (!lc && !rc)) return;
            if (j >= PitHover && j < PitHover + Campfires.PitPlaces) { PitPlaceClick(ref fire.pit[j - PitHover], lc, rc, -1); return; }   // (its fire pit's 2 x 2: anything - 2026-11-08 03:59)
            if (j > CampfireRigs.Places) return;   // (the places above and below the rig's take nothing yet)
            if (j >= CampfireRigs.Places)
            {
                if (carried.IsEmpty)
                {
                    if (fire.rig == CampfireRigs.None) return;
                    if (!cf.TakeRig(tableCell, out byte rig, out byte rigSticks)) { Note("take the meat off it first"); return; }
                    var it = ItemStack.Of(CampfireRigs.KindOf(rig), 1); it.uses = rigSticks;
                    if (shift && lc && StowHere(it, false) <= 0) return;
                    carried = it; carriedFrom = -1;
                    return;
                }
                if (!CampfireRigs.Is(carried.kind)) { Note("a Spit Roaster or a Smoker Stick goes here"); return; }
                if (fire.rig != CampfireRigs.None) { Note("it has a " + CampfireRigs.Name(fire.rig) + " on it - take that off first"); return; }
                if (cf.SetRig(tableCell, CampfireRigs.RigOf(carried.kind), carried.uses) && --carried.count <= 0) { carried = default; carriedFrom = -1; }
                return;
            }
            if (fire.rig == CampfireRigs.None) return;
            if (carried.IsEmpty)
            {
                if (fire.rack[j].IsEmpty) return;
                if (shift && lc)
                {
                    int rest = StowHere(fire.rack[j], false);
                    if (rest <= 0) fire.rack[j] = default; else Note("your pack is full");
                }
                else { carried = fire.rack[j]; carriedFrom = -1; fire.rack[j] = default; }
                fire.rackT[j] = 0f;
                return;
            }
            if (!CampfireRigs.Hangs(carried)) { Note(fire.rig == CampfireRigs.Spit ? "only cuts of meat go on the spit" : "only cuts of meat hang in the smoke"); return; }
            if (!fire.rack[j].IsEmpty)
            {
                if (rc) return;
                if (carried.count == 1) { var was = fire.rack[j]; fire.rack[j] = carried; carried = was; carriedFrom = -1; fire.rackT[j] = 0f; }
                else Note("one cut on each place");
                return;
            }
            fire.rack[j] = carried.With(1); fire.rackT[j] = 0f;
            if (--carried.count <= 0) { carried = default; carriedFrom = -1; }
        }

        // one flame of the flip-book: standing on (x, foot), h tall (8 wide by 16 high), frames at 12 a second from `phase`
        static void DrawFlame(Texture2D book, float x, float foot, float h, int phase, float t)
        {
            float w = h * 0.5f;
            int f = (Mathf.FloorToInt(t * 12f) + phase) % FlameBookFrames;
            var uv = new Rect(0f, 1f - (f + 1f) / FlameBookFrames, 1f, 1f / FlameBookFrames);
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(Mathf.Round(x - w * 0.5f), Mathf.Round(foot - h), Mathf.Round(w), Mathf.Round(h)), book, uv);
        }

        void DrawCraft(Layout l, float u)
        {
            if (atFire) { DrawFire(l, u); return; }
            if (atFurnace) { DrawFurnace(l, u); return; }   // (a Crude Furnace's page - 2026-11-07)
            if (atBox) { DrawBox(l, u, Mathf.Max(0, topPage - 1)); return; }   // (a Crude Box's 9 x 3 - 2026-11-07)
            var area = l.Worn;
            // (no MAKING heading - 2026-11-07 03:01, user: "get rid of the making and inspect text")
            for (int i = 0; i < CraftCells; i++)
            { int k = CraftCell(i); DrawSlot(l.CraftSlot(k), craft[k], false, hovered == CraftView + k, u); }
            // the arrow: a cut shaft and head, its lower edges catching the light
            var a = l.CraftArrowRect;
            float th = Mathf.Max(3f, Mathf.Round(6f * u)), cy = Mathf.Round(a.center.y);
            float x0 = Mathf.Round(a.x + a.width * 0.2f), x1 = Mathf.Round(a.xMax - a.width * 0.2f), head = Mathf.Round(a.width * 0.22f);
            var cut = new Color(0f, 0f, 0f, 0.6f);
            var lit = new Color(Pale.r, Pale.g, Pale.b, 0.16f);
            Fill(new Rect(x0, cy - th * 0.5f, x1 - head * 0.6f - x0, th), cut);
            Fill(new Rect(x0, cy + th * 0.5f, x1 - head * 0.6f - x0, Mathf.Max(1f, Mathf.Round(u))), lit);
            for (float d = 0f; d < head; d += 1f)   // (the head, one column at a time, narrowing to the point)
            {
                float hh = Mathf.Round((head - d) * 0.9f);
                Fill(new Rect(x1 - head + d, cy - hh, 1f, hh * 2f), cut);
                Fill(new Rect(x1 - head + d, cy + hh, 1f, Mathf.Max(1f, Mathf.Round(u))), lit);
            }
            // what's made: a bigger place, edged like the tablet's border
            var o = l.CraftOutput;
            craft[CraftOut] = Made(out _);   // (what the grid makes now)
            DrawSlot(o, craft[CraftOut], false, hovered == CraftView + CraftOut, u);
            Outline(new Rect(o.x - Mathf.Round(4f * u), o.y - Mathf.Round(4f * u), o.width + Mathf.Round(8f * u), o.height + Mathf.Round(8f * u)),
                    Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.45f));
        }

        // The page of what you wear: a figure cut into the stone between the two columns of places.
        void DrawWorn(Layout l, float u)
        {
            var pack = l.Worn;
            float c = l.cell, cx = pack.center.x + Layout.WornShift * c;   // (the void with the places: a little right of the middle)

            // in the middle, where the player will stand: a black void, the player model drawn in it once
            // there is one (PlayerView - a render texture of it, say); empty till then
            var view = new Rect(Mathf.Round(cx - Layout.ViewHalfWidth * c), Mathf.Round(pack.y + Layout.ViewTop * c),
                                Mathf.Round(Layout.ViewHalfWidth * 2f * c), Mathf.Round(Layout.ViewHeight * c));
            // its border, cut like the tablet's own: a raised band of stone with a chiselled edge, a groove
            // round inside it, chipped corners - and the void sunk in the middle
            float band = Mathf.Round(13f * u), thin = Mathf.Max(1f, Mathf.Round(1f * u)), edge = Mathf.Max(1f, Mathf.Round(2f * u));
            var trim = new Rect(view.x - band, view.y - band, view.width + band * 2f, view.height + band * 2f);
            Fill(new Rect(trim.x + 5f * u, trim.y + 6f * u, trim.width, trim.height), new Color(0f, 0f, 0f, 0.4f));   // its shadow
            Stone(trim, l.px);
            Bevel(trim, Mathf.Max(2f, Mathf.Round(3f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.18f), new Color(0f, 0f, 0f, 0.5f));
            Outline(trim, edge, new Color(0f, 0f, 0f, 0.9f));
            float inset = Mathf.Round(5f * u);
            var groove = new Rect(trim.x + inset, trim.y + inset, trim.width - inset * 2f, trim.height - inset * 2f);
            Outline(groove, thin, new Color(0f, 0f, 0f, 0.45f));
            Outline(new Rect(groove.x + thin, groove.y + thin, groove.width, groove.height), thin * 0.5f, new Color(Pale.r, Pale.g, Pale.b, 0.12f));
            float chip = Mathf.Round(6f * u);
            var under = new Color(0f, 0f, 0f, 0.5f);
            Fill(new Rect(trim.x, trim.y, chip, chip * 0.6f), under);
            Fill(new Rect(trim.xMax - chip * 0.7f, trim.y, chip * 0.7f, chip), under);
            Fill(new Rect(trim.x, trim.yMax - chip * 0.8f, chip * 0.5f, chip * 0.8f), under);
            Fill(new Rect(trim.xMax - chip, trim.yMax - chip * 0.5f, chip, chip * 0.5f), under);
            Void(view, u);
            Outline(view, edge, new Color(0f, 0f, 0f, 0.85f));

            if (PlayerView != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(view, PlayerView, ScaleMode.ScaleToFit, true);
            }
            PlayerViewRect = view;

            // shallow panels cut behind each group of places (2026-10-27, user: "make it look nicer"; a groove across above the rings
            // till then)
            l.Panels(wornPanels);
            float pd = Mathf.Max(2f, Mathf.Round(3f * u));
            foreach (var pr in wornPanels)
            {
                var rr = new Rect(Mathf.Round(pr.x), Mathf.Round(pr.y), Mathf.Round(pr.width), Mathf.Round(pr.height));
                Fill(rr, new Color(0f, 0f, 0f, 0.22f));
                Bevel(rr, pd, new Color(0f, 0f, 0f, 0.45f), new Color(Pale.r, Pale.g, Pale.b, 0.13f));
                Outline(rr, Mathf.Max(1f, Mathf.Round(1f * u)), new Color(0f, 0f, 0f, 0.35f));
            }

            // the places, each with a sign cut in it while it's empty (the name shows under the pointer)
            for (int g = 0; g < GearCount; g++)
            {
                if (g == (int)Gear.LeftHand) continue;   // (it's beside the hotbar)
                var r = l.GearSlot(g);
                // a raised stone rim round it: a band of lit stone, its top-left catching the light, its bottom-right in shadow
                float rim = Mathf.Max(2f, Mathf.Round(2f * u));
                var rimR = new Rect(r.x - rim, r.y - rim, r.width + rim * 2f, r.height + rim * 2f);
                Fill(new Rect(rimR.x + rim, rimR.y + rim, rimR.width, rimR.height), new Color(0f, 0f, 0f, 0.7f));
                Fill(rimR, new Color(0.36f, 0.34f, 0.30f, 0.9f));
                Bevel(rimR, Mathf.Max(1f, Mathf.Round(1f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.22f), new Color(0f, 0f, 0f, 0.5f));
                DrawSlot(r, gear[g], false, hovered == GearView + g, u);
                if (gear[g].IsEmpty) DrawSign(r, g, u);
                if (Event.current.type == EventType.Repaint)   // (once a frame: worn things light their vents)
                {
                    float want = Mathf.Max(ventLight[g], gear[g].IsEmpty ? 0f : WornVentLight);
                    ventShown[g] = Mathf.MoveTowards(ventShown[g], want, Time.unscaledDeltaTime * VentEase);
                }
                DrawVent(new Rect(r.x, r.y - Mathf.Round(9f * u), r.width, Mathf.Round(5f * u)), g, u);   // above
                DrawVent(new Rect(r.x, r.yMax + Mathf.Round(4f * u), r.width, Mathf.Round(5f * u)), g, u);  // below
            }
        }

        // a page arrow: a square stone button standing out of the tablet, the arrow cut into it;
        // it catches the torchlight under the pointer, and sinks in (light from the other side) while held
        // (turn: degrees to turn the arrow cut into it - the up and down ones are the right one turned)
        void Arrow(Rect r, string sign, bool can, bool hover, float u, float turn = 0f)
        {
            if (!can) return;   // (no page that way: no arrow)
            bool held = can && hover && Mouse.current != null && Mouse.current.leftButton.isPressed;
            float t = Mathf.Max(2f, Mathf.Round(3f * u)), a = can ? 1f : 0.35f;
            Fill(new Rect(r.x + 3f * u, r.y + 4f * u, r.width, r.height), new Color(0f, 0f, 0f, held ? 0.15f : 0.4f * a));   // its shadow
            Stone(r, Mathf.Max(1f, Mathf.Round(2f * u)));
            Fill(r, new Color(0f, 0f, 0f, can ? 0.12f : 0.4f));
            if (hover && can) Fill(r, new Color(Warm.r, Warm.g, Warm.b, held ? 0.14f : 0.09f));
            var light = new Color(Pale.r, Pale.g, Pale.b, 0.26f * a);
            var dark = new Color(0f, 0f, 0f, 0.6f * a);
            Bevel(r, t, held ? dark : light, held ? light : dark);
            Outline(r, Mathf.Max(1f, Mathf.Round(1.5f * u)), new Color(0f, 0f, 0f, 0.85f * a));
            var st = Text(Mathf.RoundToInt(r.height * 0.62f), TextAnchor.MiddleCenter);
            float o = Mathf.Max(1f, Mathf.Round(1.5f * u)), dip = held ? o : 0f;
            var lr = new Rect(r.x + dip, r.y + dip - Mathf.Round(1f * u), r.width, r.height);
            var unturned = GUI.matrix;
            if (turn != 0f) GUIUtility.RotateAroundPivot(turn, r.center);
            GUI.color = new Color(Pale.r, Pale.g, Pale.b, (hover && can ? 0.5f : 0.28f) * a);
            GUI.Label(new Rect(lr.x + o, lr.y + o, lr.width, lr.height), sign, st);
            GUI.color = hover && can ? new Color(Warm.r * 0.5f, Warm.g * 0.36f, Warm.b * 0.18f, 1f) : new Color(Carved.r, Carved.g, Carved.b, Carved.a * a);
            GUI.Label(lr, sign, st);
            GUI.matrix = unturned;
        }

        // a tablet of carved stone: a shadow under it, a chiselled edge, a groove cut round inside, chipped corners
        // chips: which corners are chipped (1 top left, 2 top right, 4 bottom left, 8 bottom right); shadowRight / shadowBelow: the drop
        // shadow's two sides. The tablets fit together as one slab (2026-11-07 03:00, user: "ok lets make them fit together"): only the
        // slab's own outer corners are chipped, and no tablet's shadow falls across the one beside it
        void DrawTablet(Rect t, Layout l, int chips = 15, bool shadowRight = true, bool shadowBelow = true)
        {
            float u = l.u;
            float sx = Mathf.Round(8f * u), sy = Mathf.Round(10f * u);
            var shade = new Color(0f, 0f, 0f, 0.5f);
            if (shadowBelow) Fill(new Rect(t.x + sx, t.yMax, t.width - (shadowRight ? 0f : sx), sy), shade);
            if (shadowRight) Fill(new Rect(t.xMax, t.y + sy, sx, t.height - sy + (shadowBelow ? sy : 0f)), shade);
            if (woodFace) { Wood(t, l.px); return; }   // (a Crude Box's plate: its own ragged edge, no stone bevel, border or carving - 17:04)
            if (earthFace != 0 && Earth(t, l.px)) return;   // (the furnace's cobblestone, the campfire's dirt - 2026-11-08 03:17)
            Stone(t, l.px);
            Bevel(t, Mathf.Max(2f, Mathf.Round(4f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.18f), new Color(0f, 0f, 0f, 0.5f));
            Outline(t, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.9f));
            // (the groove round inside is cut with the carving now, as one border - CarveBand, 15:42)
            // chipped corners
            float chip = Mathf.Round(10f * u);
            var under = new Color(0f, 0f, 0f, 0.55f);
            if ((chips & 1) != 0) Fill(new Rect(t.x, t.y, chip, chip * 0.6f), under);
            if ((chips & 2) != 0) Fill(new Rect(t.xMax - chip * 0.7f, t.y, chip * 0.7f, chip), under);
            if ((chips & 4) != 0) Fill(new Rect(t.x, t.yMax - chip * 0.8f, chip * 0.5f, chip * 0.8f), under);
            if ((chips & 8) != 0) Fill(new Rect(t.xMax - chip, t.yMax - chip * 0.5f, chip, chip * 0.5f), under);
            CarveBand(t, u, l.px);   // (the carved border: its groove and its carving as one - 2026-11-07 15:42)
        }

        // the top tablet showing page shown: its stone, the page, its arrows (gone where there's no page
        // that way) and a mark for each page along its top, the one showing filled in
        void DrawTopTablet(Layout l, float u, int shown)
        {
            var t = l.topTablet;
            woodFace = (atBox && !boxCru && shown >= 1) || (AtTable && !atFire && !atBox && !atAnvil && shown == 1);   // (a Crude Box's pages: wood, not stone - 2026-11-07 16:55; a crafting table's making page too - 2026-11-08 02:30)
            earthFace = (atFurnace || atAnvil) && shown >= 1 ? 2 : atFire && shown >= 1 ? 3 : 0;   // (a Crude Furnace's page cobblestone, a campfire's dirt - 2026-11-08 03:17)
            DrawTablet(t, l, Endless ? 0 : 1, false, false);   // (the slab's top left corner only in survival, with nothing to its left)
            woodFace = false; earthFace = 0;
            DrawTopPage(l, u, shown);
            bool live = shown == topPage;   // (only the face that's there now lights up under the pointer)
            Arrow(l.TopLeftArrow, "<", shown > 0, live && hoverTopArrow == -1, u);
            Arrow(l.TopRightArrow, ">", shown < TopPages - 1, live && hoverTopArrow == 1, u);
            {
                float tm = Mathf.Round(6f * u), ts = Mathf.Round(14f * u);
                float tx0 = t.center.x - (TopPages - 1) * ts * 0.5f, ty0 = Mathf.Round(l.TopMarksY - tm * 0.5f);
                for (int p = 0; p < TopPages; p++)
                {
                    var mr = new Rect(Mathf.Round(tx0 + p * ts - tm * 0.5f), ty0, tm, tm);
                    Fill(mr, new Color(0f, 0f, 0f, 0.6f));
                    if (p == shown) Fill(new Rect(mr.x + 1f, mr.y + 1f, mr.width - 2f, mr.height - 2f), new Color(Pale.r, Pale.g, Pale.b, 0.85f));
                    else Fill(new Rect(mr.x, mr.yMax - 1f, mr.width, 1f), new Color(Pale.r, Pale.g, Pale.b, 0.2f));
                }
            }
        }

        // the pack's tablet with its rows from row0 showing: its stone, the rows, its arrows and page
        // marks, and the name of what's pointed at along its foot
        void DrawPackTablet(Layout l, float u, int row0, int hoverAt)
        {
            var t = l.tablet;
            DrawTablet(t, l, Endless ? 0 : 4, false, true);
            DrawPackView(l, u, row0, hoverAt);
            bool live = row0 == viewRow;
            int shown = row0 / pageRows;   // (the page its top row is on)
            Arrow(l.LeftArrow, "<", NextPackPage(shown, -1) >= 0, live && hoverArrow == -1, u);
            Arrow(l.RightArrow, ">", NextPackPage(shown, 1) >= 0, live && hoverArrow == 1, u);
            if (Endless)   // (creative: up and down a row, above and below the right arrow)
            {
                Arrow(l.UpArrow, ">", row0 > shown * pageRows, live && hoverScroll == -1, u, -90f);
                Arrow(l.DownArrow, ">", row0 < shown * pageRows + pageRows - PackRows, live && hoverScroll == 1, u, 90f);
            }
            // a mark for each of the pack's pages, along the top of its tablet
            float mark = Mathf.Round(7f * u), step = Mathf.Round(16f * u);
            int marks = 0;   // (not the catalogue's pages: they're on their own tablet)
            for (int p = 0; p < Pages; p++) if (!IsCatPage(p)) marks++;
            float mx0 = t.center.x - (marks - 1) * step * 0.5f, my0 = Mathf.Round(l.wornGrooveY - mark * 0.5f);
            for (int p = 0, mi = 0; p < Pages; p++)
            {
                if (IsCatPage(p)) continue;
                var mr = new Rect(Mathf.Round(mx0 + mi++ * step - mark * 0.5f), my0, mark, mark);
                Fill(mr, new Color(0f, 0f, 0f, 0.6f));   // cut in
                if (p == shown) Fill(new Rect(mr.x + 1f, mr.y + 1f, mr.width - 2f, mr.height - 2f), new Color(Pale.r, Pale.g, Pale.b, 0.85f));
                else Fill(new Rect(mr.x, mr.yMax - 1f, mr.width, 1f), new Color(Pale.r, Pale.g, Pale.b, 0.2f));
            }

            // in creative, the kind of thing the page holds, cut small at its top left
            if (Endless)
            {
                int first = HotbarSize + shown * PageSize;
                string cat = shown == 0 ? null : InCatalog(first) ? PageCategory(shown) : "BACKPACK";
                if (cat != null)
                    Engrave(new Rect(l.Pack.x, l.wornGrooveY - Mathf.Round(10f * u), Mathf.Round(300f * u), Mathf.Round(20f * u)), cat, Mathf.RoundToInt(13f * u), TextAnchor.MiddleLeft, u);
            }

            if (!live) return;
            // what the inspection plate shows: what's carried, or under the pointer
            {
                var ins = !carried.IsEmpty ? carried : hovered >= BoxView ? Ref(IdOf(hovered)) : hovered >= CatView ? slots[AnchorOf(IdOf(hovered))] : hovered >= GearView ? Ref(IdOf(hovered)) : hovered >= 0 ? slots[AnchorOf(IdOf(hovered))] : default;
                if (carried.IsEmpty && atFire && hovered >= CraftView && hovered < CraftView + CraftMax)
                { var ic = Campfires.Cover(craft); int ik = hovered - CraftView; ins = craft[ic[ik] >= 0 ? ic[ik] : ik]; }
                if (carried.IsEmpty && atFire && rigHover >= 0 && rigHover < CampfireRigs.Places && OpenFire != null) ins = OpenFire.rack[rigHover];
                if (carried.IsEmpty && atFire && rigHover >= PitHover && rigHover < PitHover + Campfires.PitPlaces && OpenFire != null) ins = OpenFire.pit[rigHover - PitHover];
                inspectShow = ins;
            }
            // a note just made (the pack's full, say) takes the name's place for a moment
            if (Time.unscaledTime < noteUntil && note.Length > 0)
            {
                Engrave(new Rect(t.x, l.nameY, t.width, Mathf.Round(30f * u)), note, Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
                return;
            }
            // the name of what's under the cursor (or on it)
            var show = !carried.IsEmpty ? carried : hovered >= BoxView ? Ref(IdOf(hovered)) : hovered >= CatView ? slots[AnchorOf(IdOf(hovered))] : hovered >= GearView ? Ref(IdOf(hovered)) : hovered >= 0 ? slots[AnchorOf(IdOf(hovered))] : default;
            if (carried.IsEmpty && atFire && hovered >= CraftView && hovered < CraftView + CraftMax)
            { var fc = Campfires.Cover(craft); int fk = hovered - CraftView; show = craft[fc[fk] >= 0 ? fc[fk] : fk]; }   // (a big thing in a campfire's 3 x 3: from any of its places)
            if (carried.IsEmpty && atFire && rigHover >= 0 && OpenFire != null)   // (the campfire's rig and the meat on it - 2026-11-02)
            {
                var rf = OpenFire;
                show = rigHover >= PitHover && rigHover < PitHover + Campfires.PitPlaces ? rf.pit[rigHover - PitHover] : rigHover > CampfireRigs.Places ? default : rigHover == CampfireRigs.Places ? (rf.rig != CampfireRigs.None ? ((System.Func<ItemStack>)(() => { var ri = ItemStack.Of(CampfireRigs.KindOf(rf.rig), 1); ri.uses = rf.rigSticks; return ri; }))() : default) : rf.rack[rigHover];
                if (show.IsEmpty && ShowHints)
                    Engrave(new Rect(t.x, l.nameY, t.width, Mathf.Round(30f * u)), rigHover >= CampfireRigs.Places ? "a place for a Spit Roaster or a Smoker Stick - put one here to set it over the fire"
                        : rf.rig == CampfireRigs.Spit ? "a place on the spit: a cut of meat roasts here while the fire burns - take it off before it burns"
                        : "a place in the smoke: a cut of meat hung here comes out smoked, and keeps four times as long", Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
            }
            if (!ShowHints) { }   // (no words for the empty places: what they're for is yours to find out)
            else if (show.IsEmpty && atFire && hovered >= CraftView && hovered < CraftView + CraftMax)
                Engrave(new Rect(t.x, l.nameY, t.width, Mathf.Round(30f * u)), "things to burn: sticks, planks, cut logs, fiber and tallow - only fuel goes in; hold food or a torch to the fire to cook or light it",
                        Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
            else if (show.IsEmpty && hovered >= CraftView && hovered < CatView)
                Engrave(new Rect(t.x, l.nameY, t.width, Mathf.Round(30f * u)), hovered - CraftView == CraftOut ? "what you make appears here - try a stick on its own, or a large rock with a large flint" : "a place for making: set things down here",
                        Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
            else if (show.IsEmpty && hovered >= GearView && hovered < CatView)
                Engrave(new Rect(t.x, l.nameY, t.width, Mathf.Round(30f * u)), hovered - GearView == (int)Gear.LeftHand ? "left hand: anything can be held here (F swaps hands)" : IsRing(hovered - GearView) ? "a ring for the " + GearNames[hovered - GearView] : GearNames[hovered - GearView].ToLowerInvariant() + ": nothing to wear here yet",
                        Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
            // (the name of what's shown has gone to the inspection plate - 2026-11-07, DrawInspectPlate)

        }

        // creative's catalogue, on its own tablet to the right: the kinds' words along its top (the one showing sunk and lit), a whole page
        // of it in one void, an arrow either side, the page count under it
        // the inspection plate: the name of what's carried or pointed at along its top, a big view of it in a hollow, and what's known of it
        // under that (how many, its tier, how worn, how fresh)
        void DrawInspectPlate(Layout l, float u)
        {
            var t = l.inspect;
            DrawTablet(t, l, 2 | 8, true, true);   // (the slab's right end)
            float margin = Mathf.Round(34f * u), pad = Mathf.Round(26f * u);
            // (no INSPECT heading - 03:01)
            var s = inspectShow;
            // its name, up to two lines
            // the name sits on a bump out (2026-11-07 03:07, user: "lets make the tilte text sit on a bump out"): a slab of stone standing
            // proud of the plate - lit along its top and left, a shadow under it to the right. It sits evenly in the top (03:08, user: "lets
            // make it sit evenly in the top and make it texture fit"): as wide as the view under it, as far from the top as from the sides,
            // its stone carrying on from the plate's
            // centred in its little area (03:24, user: "lets make the title plate inspection center in its little area"): halfway between the
            // carved band round the top (CarveBand's inset, plus its three pixels of motif) and the view under it, as it is from side to side
            float bumpH = Mathf.Round(78f * u);
            float viewTop = t.y + pad + bumpH + Mathf.Round(14f * u);   // (the view stays where it was)
            float areaTop = t.y + BandInner(u, l.px);   // (the carved border's inner edge - 15:42)
            var bump = new Rect(t.x + pad, Mathf.Round((areaTop + viewTop - bumpH) * 0.5f), t.width - pad * 2f, bumpH);
            var nameR = new Rect(bump.x + Mathf.Round(8f * u), bump.y + Mathf.Round(4f * u), bump.width - Mathf.Round(16f * u), bump.height - Mathf.Round(8f * u));
            {
                Fill(new Rect(bump.x + Mathf.Round(5f * u), bump.y + Mathf.Round(6f * u), bump.width, bump.height), new Color(0f, 0f, 0f, 0.45f));
                StoneOn(bump, t, l.px);
                Fill(bump, new Color(Pale.r, Pale.g, Pale.b, 0.05f));
                Bevel(bump, Mathf.Max(2f, Mathf.Round(4f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.22f), new Color(0f, 0f, 0f, 0.55f));
                Outline(bump, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.85f));
            }
            // the big view: a square hollow
            float side = Mathf.Min(t.width - pad * 2f, t.height * 0.42f);
            var view = new Rect(Mathf.Round(t.center.x - side * 0.5f), Mathf.Round(viewTop), Mathf.Round(side), Mathf.Round(side));   // (clear of the bump out's shadow)
            Void(view, u);
            // a small plate under it, for what's known of it (2026-11-07 02:34, user: "put a small plate under the blown up image on the
            // inspection plate"): sunk into the stone (02:37, user: "make that plate look sunken in and even in size for its sides") - as wide
            // as the view, and running down to the tablet's foot with the same margin there as at its sides
            float lh = Mathf.Round(26f * u), plPad = Mathf.Round(12f * u);
            float plTop = view.yMax + Mathf.Round(12f * u), sideGap = view.x - t.x;
            var plate = new Rect(view.x, plTop, view.width, Mathf.Max(lh * 2f + plPad * 2f, t.yMax - sideGap - plTop));
            Fill(plate, new Color(0f, 0f, 0f, 0.3f));   // (darker than the face round it)
            Bevel(plate, Mathf.Max(2f, Mathf.Round(4f * u)), new Color(0f, 0f, 0f, 0.55f), new Color(Pale.r, Pale.g, Pale.b, 0.16f));   // (shadow along its top and left, lit along its bottom and right: cut in)
            Outline(plate, Mathf.Max(1f, Mathf.Round(1f * u)), new Color(0f, 0f, 0f, 0.4f));
            CarveInspectPlate(t, bump, view, plate, u, l.px);   // (the carving all over it - 03:12)
            if (s.IsEmpty)
            {
                EngraveChunky(nameR, "-", Mathf.RoundToInt(28f * u), TextAnchor.MiddleCenter, u);
                return;
            }
            EngraveChunky(nameR, s.Name + BlockTiers.Suffix(s), Mathf.RoundToInt(s.Name.Length > 22 ? 22f * u : 28f * u), TextAnchor.MiddleCenter, u);   // (bigger, heavier; a long name a little smaller, over two lines)
            float inset = Mathf.Round(side * 0.12f);
            DrawItem(new Rect(view.x + inset, view.y + inset, view.width - inset * 2f, view.height - inset * 2f), s.With(1), u, 1f);
            // what's known of it, a line each
            var lines = new List<string>();
            if (s.count > 1) lines.Add(s.count + " of them");
            int life = Durability.Life(s);
            if (life > 0) lines.Add("worn " + s.wear + " of " + life + "  (" + Mathf.Max(0, life - s.wear) + " left)");
            if (FoodState.Kept(s))
            {
                int st = FoodState.Stage(s);
                lines.Add(st == FoodState.Rotten ? "rotten" : st == FoodState.Stale ? "gone stale" : FoodState.Spoils(s) ? "fresh" : "keeps");
                if (FoodState.Frozen(s)) lines.Add("frozen solid");
                else if (FoodState.Soft(s)) lines.Add("gone soft in the heat");
            }
            if (s.inside != null)
            {
                int n = 0; foreach (var it in s.inside) if (!it.IsEmpty) n++;
                if (n > 0) lines.Add(n + (n == 1 ? " thing" : " things") + " inside");
            }
            // (on the small plate, from its top: what's known of this one, then a few words on what it is - ItemLore, 2026-11-07 02:40;
            //  the words under the rest since 03:11, user: "lets flip the discription upside down" - chose: swap the order)
            float ly = plate.y + plPad;
            foreach (var line in lines)
            {
                if (ly + lh > plate.yMax - plPad * 0.5f) break;
                EngraveChunky(new Rect(plate.x + plPad, ly, plate.width - plPad * 2f, lh), line, Mathf.RoundToInt(17f * u), TextAnchor.MiddleCenter, u);
                ly += lh;
            }
            string lore = ItemLore.Of(s);
            if (lore.Length > 0)
            {
                if (lines.Count > 0)   // (a faint line between the rest and the words)
                {
                    ly += Mathf.Round(6f * u);
                    Fill(new Rect(Mathf.Round(plate.x + plate.width * 0.25f), Mathf.Round(ly), Mathf.Round(plate.width * 0.5f), Mathf.Max(1f, Mathf.Round(u))), new Color(0f, 0f, 0f, 0.35f));
                    ly += Mathf.Round(8f * u);
                }
                int lsz = Mathf.RoundToInt(17f * u);
                float lw = plate.width - plPad * 2f;
                float lht = Mathf.Min(ChunkyHeight(lore, lsz, lw), plate.yMax - plPad - ly);
                if (lht > 0f) EngraveChunky(new Rect(plate.x + plPad, ly, lw, lht), lore, lsz, TextAnchor.UpperCenter, u);
            }
        }

        // Carving cut all over the inspection plate (2026-11-07 03:12, user: "lets put elaborat carving all over it"): a band of small carved
        // motifs running round inside its groove - diamonds and pips along each side, an open eye at the middle of its top and its foot, a
        // knot in each corner - and a row of the old signs cut down either side of the view and along the bump's ends. Each motif is cut in
        // the stone's own pixels: a dark groove with a sliver of light along its lower right edge.
        static readonly string[] MotifDiamond = { ".#.", "#.#", ".#." };
        static readonly string[] MotifPip = { "...", ".#.", "..." };
        static readonly string[] MotifEye = { ".###.", "#.#.#", ".###." };
        static readonly string[] MotifKnot = { "#.#", ".#.", "#.#" };
        static readonly string[] MotifChevron = { "#..", ".#.", "#.." };
        static readonly string[] MotifChevronL = { "..#", ".#.", "..#" };


        // the band of carving round inside a tablet's groove - on every tablet since 03:16 (user: "put it on all the plates"). Cut once into a
        // picture the tablet's size (kept for that size), so each tablet's whole band is one draw, not hundreds
        static readonly Dictionary<long, Texture2D> bandCache = new Dictionary<long, Texture2D>();
        void CarveBand(Rect t, float u, float p)
        {
            int w = Mathf.Max(1, Mathf.RoundToInt(t.width)), h = Mathf.Max(1, Mathf.RoundToInt(t.height)), pi = Mathf.Max(1, Mathf.RoundToInt(p));
            int band = Mathf.RoundToInt(14f * u);   // (where the groove always was)
            long key = ((long)w << 40) | ((long)h << 20) | ((long)pi << 8) | (long)(band & 0xFF);
            if (!bandCache.TryGetValue(key, out var tex) || tex == null)
            {
                if (bandCache.Count > 24) { foreach (var old in bandCache.Values) if (old != null) Destroy(old); bandCache.Clear(); }
                tex = BuildBand(w, h, pi, band);
                bandCache[key] = tex;
            }
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(Mathf.Round(t.x), Mathf.Round(t.y), w, h), tex);
        }

        /// <summary>A plain stone plate as the inventory's tablets are - the same stone, bevel, outline, chipped corners, shadow and carved
        /// border - for other screens to set things on (the pause menu's, 2026-11-10 03:49). u is the screen's unit, as the tablets'.</summary>
        public static void StonePlate(Rect t, float u)
        {
            float px = Mathf.Max(1f, Mathf.Round(3f * u));
            float sx = Mathf.Round(8f * u), sy = Mathf.Round(10f * u);
            var shade = new Color(0f, 0f, 0f, 0.5f);
            Fill(new Rect(t.x + sx, t.yMax, t.width, sy), shade);
            Fill(new Rect(t.xMax, t.y + sy, sx, t.height - sy), shade);
            var tex = TabletStone();
            GUI.color = StoneTint;
            float tw = tex.width * px;
            GUI.DrawTextureWithTexCoords(t, tex, new Rect(0f, 0f, t.width / tw, t.height / tw));
            Bevel(t, Mathf.Max(2f, Mathf.Round(4f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.18f), new Color(0f, 0f, 0f, 0.5f));
            Outline(t, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.9f));
            float chip = Mathf.Round(10f * u);
            var under = new Color(0f, 0f, 0f, 0.55f);
            Fill(new Rect(t.x, t.y, chip, chip * 0.6f), under);
            Fill(new Rect(t.xMax - chip * 0.7f, t.y, chip * 0.7f, chip), under);
            Fill(new Rect(t.x, t.yMax - chip * 0.8f, chip * 0.5f, chip * 0.8f), under);
            Fill(new Rect(t.xMax - chip, t.yMax - chip * 0.5f, chip, chip * 0.5f), under);
            int w = Mathf.Max(1, Mathf.RoundToInt(t.width)), h = Mathf.Max(1, Mathf.RoundToInt(t.height)), pi = Mathf.Max(1, Mathf.RoundToInt(px));
            int band = Mathf.RoundToInt(14f * u);
            long key = ((long)w << 40) | ((long)h << 20) | ((long)pi << 8) | (long)(band & 0xFF);
            if (plateBand == null || plateBandKey != key)   // (one kept: the pause plate only changes size with the screen)
            {
                if (plateBand != null) Object.Destroy(plateBand);
                plateBand = BuildBand(w, h, pi, band); plateBandKey = key;
            }
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(Mathf.Round(t.x), Mathf.Round(t.y), w, h), plateBand);
        }
        static Texture2D plateBand; static long plateBandKey = -1;

        // The border and its carving as one thing (2026-11-07 15:42, user: "Ok lets make the border and carving one whole thing"): where there
        // was a thin groove round inside each tablet with the band of motifs loose inside it, there's now one carved channel - a groove along
        // its outer edge and another along its inner edge, the stone between them sunk a little, and the motifs cut along its floor between
        // the two. BandLine / BandGap / BandInner give its measures, so what sits inside a tablet can keep clear of it.
        static int BandLine(int p) => Mathf.Max(1, Mathf.RoundToInt(p * 0.67f));
        static int BandGap(int p) => Mathf.Max(1, Mathf.RoundToInt(p * 0.34f));
        /// how far in from a tablet's edge its carved border ends
        public static float BandInner(float u, float p)
        {
            int pi = Mathf.Max(1, Mathf.RoundToInt(p)), ln = BandLine(pi), gp = BandGap(pi);
            return Mathf.RoundToInt(14f * u) + ln + gp + 3 * pi + gp + ln;
        }
        static Texture2D BuildBand(int w, int h, int p, int band)
        {
            var px = new Color32[w * h];
            var groove = new Color32(0, 0, 0, 128);
            var light = new Color32((byte)(Pale.r * 255f), (byte)(Pale.g * 255f), (byte)(Pale.b * 255f), 41);
            int o = Mathf.Max(1, Mathf.RoundToInt(p * 0.34f));
            // laid over what's there (so the motifs, the grooves and the sunk floor build on each other)
            void Blend(int xx, int yy, Color32 c)
            {
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) return;
                int i = (h - 1 - yy) * w + xx; var d = px[i];
                float a = c.a / 255f, da = d.a / 255f, oa = a + da * (1f - a);
                if (oa <= 0f) return;
                byte Mix(byte cc, byte dc) => (byte)Mathf.Clamp(Mathf.RoundToInt((cc * a + dc * da * (1f - a)) / oa), 0, 255);
                px[i] = new Color32(Mix(c.r, d.r), Mix(c.g, d.g), Mix(c.b, d.b), (byte)Mathf.RoundToInt(oa * 255f));
            }
            void Box(int x, int y, int bw, int bh, Color32 c) { for (int yy = y; yy < y + bh; yy++) for (int xx = x; xx < x + bw; xx++) Blend(xx, yy, c); }
            void Ring(int x, int y, int rw, int rh, int th, Color32 c)
            {
                Box(x, y, rw, th, c); Box(x, y + rh - th, rw, th, c);
                Box(x, y + th, th, rh - th * 2, c); Box(x + rw - th, y + th, th, rh - th * 2, c);
            }
            void Put(int x, int y, Color32 c) => Box(x, y, p, p, c);
            void Cut(int x, int y, string[] rows)
            {
                for (int ry = 0; ry < rows.Length; ry++) for (int rx = 0; rx < rows[ry].Length; rx++) if (rows[ry][rx] == '#') Put(x + rx * p + o, y + ry * p + o, light);
                for (int ry = 0; ry < rows.Length; ry++) for (int rx = 0; rx < rows[ry].Length; rx++) if (rows[ry][rx] == '#') Put(x + rx * p, y + ry * p, groove);
            }
            // the channel: its floor sunk a little, a groove each side of it (each with a sliver of light along its lower right, as the old one had)
            int ln = BandLine(p), gp = BandGap(p), half = Mathf.Max(1, ln / 2);
            int ob = band, ib = band + ln + gp + 3 * p + gp;   // (outer groove at ob, inner groove at ib)
            var grooveLine = new Color32(0, 0, 0, 115);
            var lightLine = new Color32((byte)(Pale.r * 255f), (byte)(Pale.g * 255f), (byte)(Pale.b * 255f), 31);
            Ring(ob + ln, ob + ln, w - (ob + ln) * 2, h - (ob + ln) * 2, ib - ob - ln, new Color32(0, 0, 0, 36));   // (the sunk floor)
            foreach (int e in new[] { ob, ib })
            {
                Ring(e, e, w - e * 2, h - e * 2, ln, grooveLine);
                Ring(e + ln, e + ln, w - e * 2 - ln, h - e * 2 - ln, half, lightLine);
            }
            int x0 = band + ln + gp, y0 = x0, x1 = w - x0 - 3 * p, y1 = h - x0 - 3 * p, step = 4 * p;
            // corners: a knot
            Cut(x0, y0, MotifKnot); Cut(x1, y0, MotifKnot); Cut(x0, y1, MotifKnot); Cut(x1, y1, MotifKnot);
            // along the top and the foot: diamonds and pips, an eye at the middle
            int midX = Mathf.RoundToInt(w * 0.5f - 2.5f * p);
            for (int k = 1; ; k++)
            {
                int x = x0 + k * step;
                if (x > x1 - step * 3 / 4) break;
                if (x + 3 * p > midX - p && x < midX + 6 * p) continue;   // (room for the eye)
                var m = k % 2 == 0 ? MotifPip : MotifDiamond;
                Cut(x, y0, m); Cut(x, y1, m);
            }
            Cut(midX, y0, MotifEye); Cut(midX, y1, MotifEye);
            // down either side: chevrons pointing in, and pips
            for (int k = 1; ; k++)
            {
                int y = y0 + k * step;
                if (y > y1 - step * 3 / 4) break;
                bool pip = k % 3 == 0;
                Cut(x0, y, pip ? MotifPip : MotifChevron);
                Cut(x1, y, pip ? MotifPip : MotifChevronL);
            }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave, name = "Carved Band" };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        void CarveInspectPlate(Rect t, Rect bump, Rect view, Rect plate, float u, float p)
        {
            // (the band itself is cut by DrawTablet, on every tablet)
            // a faint row of the old signs cut along the gap between the bump and the view, and between the view and the small plate
            var st = Text(Mathf.RoundToInt(11f * u), TextAnchor.MiddleCenter);
            string signs = "";
            for (int i = 0; i < 9; i++) signs += (char)(0xE000 + (i * 7 + 3) % 36) + (i < 8 ? "  " : "");
            float gapTop = bump.yMax + Mathf.Round(5f * u), gapH = view.y - gapTop;
            if (gapH > 6f * u)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.35f);
                GUI.Label(new Rect(view.x, gapTop, view.width, gapH), signs, st);
            }
            float gap2 = plate.y - view.yMax;
            if (gap2 > 6f * u)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.35f);
                GUI.Label(new Rect(view.x, view.yMax, view.width, gap2), signs, st);
            }
        }

        // the lip under creative's side tablet: an arrow either side of the showing tablet's name
        void DrawSideLip(Layout l, float u)
        {
            if (!Endless) return;
            var t = l.SideLip;
            Fill(new Rect(t.x + 8f * u, t.y + 10f * u, t.width, t.height), new Color(0f, 0f, 0f, 0.5f));
            Stone(t, l.px);
            Bevel(t, Mathf.Max(2f, Mathf.Round(3f * u)), new Color(Pale.r, Pale.g, Pale.b, 0.16f), new Color(0f, 0f, 0f, 0.5f));
            Outline(t, Mathf.Max(1f, Mathf.Round(2f * u)), new Color(0f, 0f, 0f, 0.9f));
            Arrow(l.SideLeft, "<", true, hoverSideArrow == -1, u);
            Arrow(l.SideRight, ">", true, hoverSideArrow == 1, u);
            Engrave(l.SideLabel, SideNames[Mathf.Clamp(sidePage, 0, SideNames.Length - 1)], Mathf.RoundToInt(14f * u), TextAnchor.MiddleCenter, u);
        }

        void DrawCatTablet(Layout l, float u)
        {
            if (!Endless || CatPages <= 0) return;
            catPage = Mathf.Clamp(catPage, 0, CatPages - 1);
            var t = l.catTablet;
            DrawTablet(t, l, 1 | 4, false, true);   // (the slab's left end in creative)
            float line = Mathf.Max(1f, Mathf.Round(2f * u));
            int kind = CatKindOf(catPage);
            for (int i = 0; i < catKinds.Count; i++)
            {
                var r = l.CatTab(i, catKinds.Count);
                bool on = i == kind, hov = i == hoverCatTab;
                Fill(r, new Color(0f, 0f, 0f, on ? 0.5f : 0.2f));
                Bevel(r, line, new Color(0f, 0f, 0f, 0.55f), new Color(Pale.r, Pale.g, Pale.b, on ? 0.22f : 0.12f));
                if (hov && !on) Fill(r, new Color(Warm.r, Warm.g, Warm.b, 0.09f));
                if (on) Fill(new Rect(r.x + line * 2f, r.yMax - line * 2f, r.width - line * 4f, line), new Color(Warm.r, Warm.g, Warm.b, 0.55f));
                Engrave(r, catKinds[i].name, Mathf.RoundToInt(12f * u), TextAnchor.MiddleCenter, u);
            }
            var g = l.CatGrid;
            Void(g, u);
            {
                float lw = Mathf.Max(1f, Mathf.Round(u));
                var faint = new Color(Pale.r, Pale.g, Pale.b, 0.06f);
                for (int c = 1; c < HotbarSize; c++) Fill(new Rect(Mathf.Round(g.x + c * l.catCell - lw * 0.5f), g.y, lw, g.height), faint);
                for (int r = 1; r < CreativePageRows; r++) Fill(new Rect(g.x, Mathf.Round(g.y + r * l.catCell - lw * 0.5f), g.width, lw), faint);
            }
            int start = CatSlot(0), end = Mathf.Min(start + CatSheet, catTo);
            for (int si = start; si < end; si++)   // (every thing in one place, as on the hotbar - big things too)
                DrawSlot(l.CatSlot(si - start), slots[si], false, hovered == CatView + (si - start), u, true);
            Arrow(l.CatLeftArrow, "<", catPage > 0, hoverCatArrow == -1, u);
            Arrow(l.CatRightArrow, ">", catPage < CatPages - 1, hoverCatArrow == 1, u);
            Engrave(new Rect(g.x, g.yMax + Mathf.Round(4f * u), g.width, Mathf.Round(18f * u)), (catPage + 1) + " / " + CatPages, Mathf.RoundToInt(12f * u), TextAnchor.MiddleCenter, u);
        }

        // creative's WORLD tablet: the year's calendar (each day tinted by its season's warmth, today ringed, the one under the pointer lit;
        // click to go to it) and the world's warmth
        void DrawWorldTablet(Layout l, float u)
        {
            var w = BlockWorld.Instance;
            if (!Endless || w == null) return;
            var t = l.worldTablet;
            DrawTablet(t, l, 1 | 4, false, true);
            Engrave(new Rect(t.x, t.y + Mathf.Round(12f * u), t.width, Mathf.Round(26f * u)), "WORLD", Mathf.RoundToInt(16f * u), TextAnchor.MiddleCenter, u);
            int year = CalYear(w), now = w.dayCount, first = (year - 1) * Calendar.DaysPerYear;
            Arrow(l.YearLeft, "<", year > 1, hoverWorldBtn == 1, u);
            Arrow(l.YearRight, ">", true, hoverWorldBtn == 2, u);
            Engrave(l.YearLabel, "YEAR " + year + (year == Calendar.Year(now) ? "" : "   (now " + Calendar.Year(now) + ")"), Mathf.RoundToInt(15f * u), TextAnchor.MiddleCenter, u);
            for (int m = 0; m < Calendar.MonthsPerYear; m++)
                Engrave(l.WorldMonth(m), Calendar.MonthNames[m].ToUpperInvariant() + "  -  " + Calendar.SeasonNames[m].ToUpperInvariant(), Mathf.RoundToInt(11f * u), TextAnchor.MiddleLeft, u);
            float line = Mathf.Max(1f, Mathf.Round(2f * u));
            for (int d = 0; d < Calendar.DaysPerYear; d++)
            {
                var r = l.WorldDay(d);
                Fill(r, new Color(0.03f, 0.025f, 0.02f, 0.7f));
                // (coloured by the day's average out in the open - its tier's colour, as the Temperature Lab's calendar: TempColors, 2026-10-31
                // 02:01, user: "lets make the creative menus use the temp colors we use here as weel"; it was the season's pull, blue to torchlight)
                var tc = TempColors.OfSteps(TempColors.DayAverage(w, first + d));
                Fill(r, new Color(tc.r, tc.g, tc.b, 0.5f));
                Bevel(r, line, new Color(0f, 0f, 0f, 0.55f), new Color(Pale.r, Pale.g, Pale.b, 0.14f));
                if (d == hoverWorldDay) { Fill(r, new Color(Warm.r, Warm.g, Warm.b, 0.12f)); Outline(r, line, new Color(Warm.r, Warm.g, Warm.b, 0.6f)); }
                if (first + d == now) Outline(r, line, new Color(Pale.r, Pale.g, Pale.b, 0.95f));
                Engrave(r, (d % Calendar.DaysPerMonth + 1).ToString(), Mathf.RoundToInt(r.height * 0.36f), TextAnchor.MiddleCenter, u);
            }
            // the weather: as the day has it, or one held (each a word cut in; the one in force sunk and lit)
            for (int i = 0; i <= Weather.Kinds.Length; i++)
            {
                var r = l.WeatherBtn(i);
                bool on = i == 0 ? Weather.Forced == null : Weather.Forced == Weather.Kinds[i - 1];
                Fill(r, new Color(0f, 0f, 0f, on ? 0.5f : 0.2f));
                Bevel(r, line, new Color(0f, 0f, 0f, 0.55f), new Color(Pale.r, Pale.g, Pale.b, on ? 0.22f : 0.12f));
                if (hoverWorldBtn == 10 + i && !on) Fill(r, new Color(Warm.r, Warm.g, Warm.b, 0.09f));
                if (on) Fill(new Rect(r.x + line * 2f, r.yMax - line * 2f, r.width - line * 4f, line), new Color(Warm.r, Warm.g, Warm.b, 0.55f));
                Engrave(r, i == 0 ? "AS THE DAY" : Weather.Kinds[i - 1].name.ToUpperInvariant(), Mathf.RoundToInt(11f * u), TextAnchor.MiddleCenter, u);
            }
            // the world's warmth
            Engrave(l.WarmLabel, "WORLD WARMTH", Mathf.RoundToInt(14f * u), TextAnchor.MiddleLeft, u);
            Arrow(l.WarmDown, "-", ChunkHeat.WorldShift > -10f, hoverWorldBtn == 3, u);
            Engrave(l.WarmValue, Signed(ChunkHeat.WorldShift), Mathf.RoundToInt(18f * u), TextAnchor.MiddleCenter, u);
            Arrow(l.WarmUp, "+", ChunkHeat.WorldShift < 10f, hoverWorldBtn == 4, u);
            Arrow(l.WarmReset, "0", ChunkHeat.WorldShift != 0f, hoverWorldBtn == 5, u);
            var pc = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            Engrave(l.WarmNote, Calendar.Date(now) + "  -  " + Weather.Now.name.ToLowerInvariant() + "  -  the open sky here: " + Signed(ChunkHeat.SkyAt(w, pc.y)) + " steps", Mathf.RoundToInt(12f * u), TextAnchor.MiddleLeft, u);
        }

        void DrawTopPage(Layout l, float u, int p) { if (p == 0) DrawWorn(l, u); else if (atBox) DrawBox(l, u, p - 1); else if (p == RigPage && atFire) DrawRigPage(l, u); else DrawCraft(l, u); }   // (a campfire's rig on its own page - 2026-11-02 19:35)

        // three rows of the pack from row0: its dark hollow, its slots, and the big things across the
        // slots they take (cut off at the void's edge if they run on past the rows showing)
        void DrawPackView(Layout l, float u, int row0, int hoverAt)
        {
            Void(l.Pack, u);
            // faint lines across the void where its slots meet (only just there in the dark)
            {
                var pk = l.Pack;
                float lw = Mathf.Max(1f, Mathf.Round(u));
                var faint = new Color(Pale.r, Pale.g, Pale.b, 0.06f);
                for (int c = 1; c < HotbarSize; c++) Fill(new Rect(Mathf.Round(pk.x + c * l.cell - lw * 0.5f), pk.y, lw, pk.height), faint);
                for (int r = 1; r < PackRows; r++) Fill(new Rect(pk.x, Mathf.Round(pk.y + r * l.cell - lw * 0.5f), pk.width, lw), faint);
            }
            int viewStart = HotbarSize + row0 * HotbarSize, viewEnd = Mathf.Min(viewStart + PackSize, slots.Length);
            bool showing = row0 == viewRow;   // (only the rows showing light up under the pointer)
            // a big thing carried over the pack lights every slot it would take there, not just the one under its anchor
            // (2026-10-26, user: "make sure the larger items ... show the full set of orange boxes they take up")
            HashSet<int> lands = null;
            if (showing && !carried.IsEmpty && ShapeOf(carried) != null && hovered >= HotbarSize && hovered < Size)
            {
                int at = SlotOf(hovered);
                if (at < slots.Length && !InCatalog(at)) lands = new HashSet<int>(CellsOnPage(carried, at));
            }
            for (int k = 0; k < PackSize; k++)
            {
                int si = viewStart + k, v = HotbarSize + k;
                if (si >= slots.Length) break;
                bool big = IsBigHere(si);
                bool hov = showing && (v == hovered || (big && AnchorOf(si) == hoverAt) || (lands != null && lands.Contains(si)));   // (a big thing lights all its slots)
                DrawSlot(l.Slot(v), big ? default : slots[si], false, hov, u, true);
            }
            // the big things over any of the rows showing (their anchors may be on a row above them)
            for (int si = Mathf.Max(HotbarSize, viewStart - 3 * HotbarSize); si < viewEnd; si++)
            {
                if (ShapeOf(slots[si]) == null) continue;
                var fp = Footprint(slots[si], si);
                if (fp == null) continue;
                bool seen = false, whole = true;
                Rect box = CellRect(l, fp[0], row0);
                foreach (int c in fp)
                {
                    bool inView = c >= viewStart && c < viewEnd;
                    seen |= inView; whole &= inView;
                    var r = CellRect(l, c, row0);
                    box = Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax));
                }
                if (!seen) continue;
                float bright = showing && AnchorOf(si) == hoverAt ? 1f : 0.95f;
                if (whole) { DrawItem(box, slots[si], u, bright, true); continue; }
                // (part of it showing: drawn whole, cut to the void)
                var pk = l.Pack;
                GUI.BeginGroup(pk);
                DrawItem(new Rect(box.x - pk.x, box.y - pk.y, box.width, box.height), slots[si], u, bright, true);
                GUI.EndGroup();
            }
            // when a page has more rows than show (creative), a slim bar down the void's right edge: how far down it's scrolled
            if (pageRows > PackRows)
            {
                var pk = l.Pack;
                float bw = Mathf.Max(2f, Mathf.Round(3f * u)), inset = Mathf.Round(3f * u);
                var track = new Rect(pk.xMax - bw - inset, pk.y + inset, bw, pk.height - inset * 2f);
                Fill(track, new Color(Pale.r, Pale.g, Pale.b, 0.05f));
                int down = row0 % pageRows;
                Fill(new Rect(track.x, Mathf.Round(track.y + track.height * down / pageRows), bw, Mathf.Round(track.height * PackRows / pageRows)), new Color(Pale.r, Pale.g, Pale.b, 0.3f));
            }
        }

        // the rect of slot si in the pack's view from row0 (above or below the void if it's not in view)
        static Rect CellRect(Layout l, int si, int row0)
        {
            int rel = si - HotbarSize;
            int row = rel / HotbarSize - row0, col = rel % HotbarSize;
            return new Rect(l.Pack.x + col * l.cell, l.Pack.y + row * l.cell, l.cell, l.cell);
        }

        /// <summary>How far away (in tablet widths) the eye is for the turning cube's perspective: less is
        /// stronger (the near face growing more as it swings round), more is flatter.</summary>
        public static float TurnEyeDistance = 2.2f;

        // Two pages as two faces of a cube turning about its upright middle, seen in perspective: the
        // page that was swings away to one side - narrowing, and shrinking into the distance, darkening as
        // it turns from the light - as the next comes round from the other, growing as it swings towards
        // you. Turning on (to a later page), the new face comes from the right.
        // (2026-10-26: IMGUI takes no perspective in GUI.matrix - "Ignoring invalid matrix" - so each face is
        // its own flat (affine) squeeze and scale: across, to where its two edges are seen; up and down, by
        // how near its middle is. Its edges meet the other face's, and its height follows its depth.)
        void DrawCube(Rect area, int from, int to, float amount, Layout l, bool stoneFaces, System.Action<int> draw)
        {
            float angle = amount * Mathf.PI * 0.5f;
            float c = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            bool on = to > from;
            float cx = area.center.x, cy = area.center.y, hw = area.width * 0.5f;
            float eye = Mathf.Max(0.5f, TurnEyeDistance) * area.width;
            var before = GUI.matrix;
            // where the eye sees a point of the cube's top (x across from its middle, z away: the front face at z = -hw)
            float See(float x, float z) => cx + x * eye / (eye + z + hw);
            // the cube's three upright edges in view: the front face's two, and the far edge of the one coming round
            // (turned by the angle: on brings the right face to the front, back the left)
            float side = on ? 1f : -1f;
            // corners of the square seen from above, turned: front-left / front-right of the old face, and the new face's far corner
            Vector2 Turn(float x, float z) => new Vector2(x * c + side * z * sn, -side * x * sn + z * c);
            Vector2 oldL = Turn(-hw, -hw), oldR = Turn(hw, -hw);                       // (the old face's edges)
            Vector2 farC = on ? Turn(hw, hw) : Turn(-hw, hw);                          // (the new face's far edge)
            Vector2 shared = on ? oldR : oldL;                                         // (the edge the two share)
            float xOldL = See(oldL.x, oldL.y), xOldR = See(oldR.x, oldR.y), xFar = See(farC.x, farC.y);
            // each face's middle, for its height: nearer, taller
            Vector2 oldMid = (oldL + oldR) * 0.5f, newMid = (shared + farC) * 0.5f;
            float hOld = eye / (eye + oldMid.y + hw), hNew = eye / (eye + newMid.y + hw);
            // the whole shrunk a little (about the middle) if it would reach past the tablet's room
            float left = Mathf.Min(xOldL, Mathf.Min(xOldR, xFar)), right = Mathf.Max(xOldL, Mathf.Max(xOldR, xFar));
            float fit = Mathf.Min(1f, hw / Mathf.Max(0.01f, Mathf.Max(cx - left, right - cx)), 1f / Mathf.Max(hOld, hNew));
            var fitM = Matrix4x4.Translate(new Vector3(cx, cy, 0f)) * Matrix4x4.Scale(new Vector3(fit, fit, 1f)) * Matrix4x4.Translate(new Vector3(-cx, -cy, 0f));

            // a page squeezed between x0 and x1 (its left edge at x0), and its height scaled by h about the middle
            void Face(float x0, float x1, float h, int p, float dark)
            {
                float w = x1 - x0;
                if (w < 1f || dark >= 0.649f) return;   // (edge on, or turned away: nothing of it to see)
                var m = Matrix4x4.Translate(new Vector3(x0, cy, 0f)) * Matrix4x4.Scale(new Vector3(w / area.width, h, 1f)) * Matrix4x4.Translate(new Vector3(-area.x, -cy, 0f));
                GUI.matrix = before * fitM * m;
                if (stoneFaces) Stone(area, l.px);
                draw(p);
                Fill(area, new Color(0f, 0f, 0f, dark));   // (turned away from the light)
                Outline(area, Mathf.Max(1f, Mathf.Round(2f * l.u)), new Color(0f, 0f, 0f, 0.6f));   // its edges
                GUI.matrix = before;
            }
            Face(xOldL, xOldR, hOld, from, 0.65f * sn);
            if (on) Face(xOldR, xFar, hNew, to, 0.65f * c);
            else Face(xFar, xOldL, hNew, to, 0.65f * c);
            GUI.matrix = before;
            GUI.color = Color.white;
        }

        // opening: how far the tablets have slid in (0 - 1, easing to a stop), delay seconds after it opened
        const float SlideSeconds = 0.3f, SlideStagger = 0.06f;
        float SlideIn(float delay)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - openedAt - delay) / SlideSeconds);
            return 1f - (1f - k) * (1f - k) * (1f - k);
        }
        bool SlidingIn => Time.unscaledTime - openedAt < SlideSeconds + SlideStagger;
        // closing: how far they've slid away again (0 - 1, speeding up as they go), delay seconds after
        float closedAt = -10f;
        float SlideOut(float delay)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - closedAt - delay) / SlideSeconds);
            return k * k * k;
        }
        bool SlidingOut => !IsOpen && Time.unscaledTime - closedAt < SlideSeconds + SlideStagger;

        void OnGUI()
        {
            if (!IsOpen && !SlidingOut) return;
            bool closing = !IsOpen;   // (sliding away: just the tablets, the game's own hotbar is back)
            GUI.depth = -10;   // (over the rest of the game's drawing)
            var l = new Layout(Screen.width, Screen.height);
            float u = l.u;

            // the world dims behind it (darkening as the tablets come in)
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f * (closing ? 1f - SlideOut(0f) : SlideIn(0f))));

            // the two tablets, each a block of carved stone: what you wear (or making) above, the pack
            // below (one dark hollow cut into the stone, its slots unmarked in it). Turning a page, the
            // whole tablet rolls over like a cube to the next page on its next face.
            viewRow = ClampRow(viewRow);
            topPage = Mathf.Clamp(topPage, 0, TopPages - 1);
            int hoverAt = hovered >= 0 && hovered < Size ? AnchorOf(SlotOf(hovered)) : -1;
            // opening, they slide down together into place from above the screen, all as one - they're one slab now, so the top one no longer
            // trails the pack (2026-11-23 19:56, user: "the crafting/armor plate lags behinde the otherwhen invintory is pulled up")
            var still = GUI.matrix;
            float drop = l.tablet.yMax + Mathf.Round(30f * u);
            // (going away, back up the way they came, together too)
            GUI.matrix = still * Matrix4x4.Translate(new Vector3(0f, -drop * (closing ? SlideOut(0f) : 1f - SlideIn(0f)), 0f));
            float topAmount = topTurn.Amount;
            if (topAmount < 0f) DrawTopTablet(l, u, topPage);
            else DrawCube(l.topTablet, topTurn.from, topTurn.to, topAmount, l, false, which => DrawTopTablet(l, u, which));
            GUI.matrix = still * Matrix4x4.Translate(new Vector3(0f, -drop * (closing ? SlideOut(0f) : 1f - SlideIn(0f)), 0f));
            float packAmount = packTurn.Amount;
            if (packAmount < 0f) DrawPackTablet(l, u, viewRow, hoverAt);
            else DrawCube(l.tablet, packTurn.from, packTurn.to, packAmount, l, false, which => DrawPackTablet(l, u, which, hoverAt));
            DrawInspectPlate(l, u);   // (the inspection plate, right of the pack)
            DrawSideLip(l, u);   // (creative: the lip under the side tablet, drawn first so the tablet sits on it)
            if (sidePage == 0) DrawCatTablet(l, u);   // (creative: the catalogue's tablet, coming in with the pack)
            else DrawWorldTablet(l, u);   // (or the WORLD tablet in its place)
            GUI.matrix = still;
            if (closing) { GUI.color = Color.white; return; }
            // the hotbar and the left hand, along the bottom of the screen just as while playing (not dimmed)
            DrawHotbar(hovered >= 0 && hovered < HandSlots ? hovered : hovered == GearView + (int)Gear.LeftHand || (hovered >= BeltView && hovered < CatView) ? hovered : -1);

            // what's being carried, under the pointer
            if (!carried.IsEmpty)
            {
                var m = Mouse.current;
                Vector2 mp = m != null ? m.position.ReadValue() : Vector2.zero;
                mp.y = Screen.height - mp.y;
                var cr = new Rect(mp.x - l.slot * 0.5f, mp.y - l.slot * 0.5f, l.slot, l.slot);
                if (ShapeBounds(carried, out int x0, out int x1, out int y1))   // (a big thing at its full size, its middle under the pointer)
                {
                    float w = (x1 - x0 + 1) * l.cell, h = (y1 + 1) * l.cell;
                    cr = new Rect(mp.x - w * 0.5f, mp.y - h * 0.5f, w, h);
                }
                DrawItem(cr, carried, u, 1f, true);
            }
            GUI.color = Color.white;
        }
    }
}
