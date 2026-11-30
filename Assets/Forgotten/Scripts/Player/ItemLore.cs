using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// A line or two about each thing, for the inspection plate (2026-11-07 02:40, user: "lets give a simple discription for all items in
    /// game for the inspec"): what it is and what it's for, plainly. Things are told apart by their kind; blocks (and what lies on the
    /// ground - rocks, flint, scrap) by the words in their name.
    /// </summary>
    public static class ItemLore
    {
        public static string Of(ItemStack s)
        {
            if (s.IsEmpty) return "";
            if (Skewer.Loaded(s)) return "Meat pushed onto a stick. Hold it to a fire to cook it without burning your hands.";
            if (SharpStick.Is(s)) return "A stick whittled to a point. It can hold meat over a fire, or be pushed into the ground.";
            if (SilkCord.Is(s)) return SilkCord.Lore(s.kind);   // (a cord of spider silk - 2026-11-07 21:26)
            if (CrudePlate.Is(s.kind)) return CrudePlate.Lore(s.kind);   // (crude wooden plate armour - 2026-11-14 01:12)
            if (SpiderLeg.Is(s) && !SharpStick.Is(s)) return SpiderLeg.Lore(s.kind);   // (a spider's leg - 2026-11-07 21:37)
            if (BeastItems.IsSpiderMeat(s) && s.kind == ItemKind.RawMeat) return "Pale green meat drawn out of a spider's leg. It's still wet, and it smells of the dark.";   // (2026-11-07 22:12)
            switch (s.kind)
            {
                case ItemKind.Block: return OfBlock(s.Name);
                case ItemKind.ScrapAxe: return "A plate of old iron folded round a handle and beaten to an edge. It bites deeper than flint ever did.";
                case ItemKind.ScrapShovel: return "A scrap of iron plate rolled onto a handle. The earth gives to it easily.";
                case ItemKind.ScrapSword: return "An old blade lashed to a handle. It isn't for cutting wood, or digging, or anything else.";   // (2026-11-27)
                case ItemKind.ScrapPickaxe: return "An old pickaxe head, rust and all, lashed to a new handle. It bites into stone.";
                case ItemKind.Torch: return "A burning torch. It keeps the dark back, and it won't burn forever.";
                case ItemKind.PutOutTorch: return "A torch that has been put out. It can be lit again at a fire.";
                case ItemKind.UnlitTorch: return "A stick with rope fiber wound round its head, waiting for a flame.";   // (no fat in it - 2026-11-07 02:54)
                case ItemKind.BurntTorch: return "All that's left of a torch that burned down. It still smoulders well in a fire.";
                case ItemKind.Backpack: return "A pack to wear on your back. It gives you another page of room.";
                case ItemKind.RopeBelt: return "A rope tied round the waist. Worn, it holds three more things at hand.";
                case ItemKind.Ring: return "A dull, tarnished ring. Something was meant to be bound to it.";
                case ItemKind.SmallStick: return Durability.BirchStick(s) ? "A short birch twig, grey bark flecked with black. Kindling, or the start of something." : "A short twig. Kindling, or the start of something.";   // (birch sticks - 2026-11-28)
                case ItemKind.Stick: return Durability.BirchStick(s) ? "A stick from under the birch pines, its grey bark marked with black. Swing it, or build with it." : "A plain stick. Swing it, or build with it.";
                case ItemKind.LargeStick: return Durability.BirchStick(s) ? "A heavy birch branch, pale and black-scarred. A crude club, or a long handle." : "A heavy branch. A crude club, or a long handle.";
                case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick: return "A short strip hewn from a plank. Small, straight, useful.";
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return "A straight stick hewn from a plank. Good for handles and torches.";
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return "A long strip cut along a plank. Straighter than anything a tree drops.";
                case ItemKind.RopeFiber: return "Dry strands pulled from rope grass. Twist it into string, or burn it.";
                case ItemKind.ShortString: return "A single twist of fiber. Weak, but it binds.";
                case ItemKind.String: return "Short strings twisted together. Strong enough to lash things.";
                case ItemKind.LongString: return "A long hank of string. For bigger bindings.";
                case ItemKind.ShortRope: return "Fiber braided into a short rope.";
                case ItemKind.Rope: return "A coil of rope. It holds heavier things together.";
                case ItemKind.LongRope: return "A long rope, coiled. Enough to reach a long way down.";
                case ItemKind.WovenFabric: return "Fiber woven into a rough cloth.";
                case ItemKind.CutLog: case ItemKind.CutBirchLog: return "A log split down with an axe. Hew it into planks.";
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: return "A rough board hewn from a log. The start of most things made of wood.";
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: return "Half a plank, cut square. A shovel's blade, among other things.";
                case ItemKind.FlintAxe: return "A flint head lashed to a handle. It fells trees and splits logs.";
                case ItemKind.FlintKnife: return "A sharp flake of flint on a short handle. It cuts, carves and butchers.";
                case ItemKind.CrudeFiberHood: return "Rough fiber cloth stitched into a hood. It keeps the wind off your neck and takes a little of a blow.";   // (2026-11-12, user: "Lets make crude fiber fabric armor")
                case ItemKind.CrudeFiberTunic: return "Four lengths of crude fiber cloth, stitched with string. It won't stop teeth, but it slows them, and it holds some warmth in.";
                case ItemKind.CrudeFiberTrousers: return "Crude fiber cloth sewn into legs and tied at the waist with string. Warmer than skin; a little harder to bite through.";
                case ItemKind.CrudeFiberGlove: return "Crude fiber cloth bound round the palm and tied at the wrist, the fingers left bare to grip. Wear one on each hand.";   // (2026-11-13 18:40, user: "Lets make glovez too")
                case ItemKind.CrudeFiberFootWrap: return "A strip of crude fiber cloth wound round the foot and tied. Wear one on each.";
                case ItemKind.SmallCrudeShield: return "A board or two lashed to a batten, strapped to the forearm. Light; it turns a blow straight on, and little else. Click left behind it to shove.";   // (the bash - 2026-11-16)   // (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs)
                case ItemKind.LargeCrudeShield: return "A wall of planks strapped to the forearm. It takes nearly all of a blow from almost any side ahead, but you shuffle behind it. Click left behind it to drive a thing well back.";
                case ItemKind.CrudeShield: return "Planks lashed to battens, strapped to the forearm. Hold right to raise it; it takes most of a blow from the front. Click left while it's up to shove what's before you back.";   // (2026-11-11)
                case ItemKind.Shovel: return "A wooden shovel. It digs dirt, sand, gravel and clay.";
                case ItemKind.ClayLump: return "A soft lump of wet clay. Cold in the hand.";
                case ItemKind.MediumClayLump: return "Half a lump of wet clay. Press two together for a large one.";   // (2026-11-17 17:02)
                case ItemKind.SmallClayLump: return "A pinch of wet clay. Press two together for a medium one.";
                case ItemKind.BurningPlank: return "A plank set alight. Carry the fire where you need it, before it's gone.";
                case ItemKind.PutOutPlank: return "A half-burnt plank, put out. It will catch again.";
                case ItemKind.BurntPlank: return "A plank burnt through to charcoal. It burns long and low.";
                case ItemKind.UnfiredIngotMold: case ItemKind.IngotMold: return IngotMoldModel.Lore(s);   // (a mold of what was pressed into it - 2026-11-16)
                case ItemKind.WroughtIronIngot: return WroughtIronIngot.Lore;   // (2026-11-16)
                case ItemKind.UnfiredBrick: return BrickModel.UnfiredLore;   // (2026-11-17 18:56)
                case ItemKind.FiredBrick: return BrickModel.FiredLore;
                case ItemKind.UnfiredClayStick: case ItemKind.ClayStick: case ItemKind.UnfiredClayStickMedium: case ItemKind.ClayStickMedium: case ItemKind.UnfiredClayStickSmall: case ItemKind.ClayStickSmall: return ClayStick.Lore(s.kind);   // (2026-11-22 21:22, user: "let make a clay stick")
                case ItemKind.StoneHammer: return StoneHammer.Lore;   // (2026-11-17 00:58)
                case ItemKind.WoodenTongs: return WoodenTongs.Lore;   // (2026-11-17 01:12)
                case ItemKind.RotIronThird: case ItemKind.RotIronNugget: case ItemKind.RotIronPlate: case ItemKind.RotIronStick: case ItemKind.RotIronPlateHalfLarge: case ItemKind.RotIronPlateHalfMedium: case ItemKind.RotIronPlateMedium: case ItemKind.RotIronPlateSmall: case ItemKind.RotIronStickMedium: case ItemKind.RotIronStickSmall: case ItemKind.RotIronBall: case ItemKind.RotIronChisel: case ItemKind.RotIronPipe: case ItemKind.RotIronPipeMedium: case ItemKind.RotIronPipeShort: return RotIronPiece.Lore(s.kind);   // (2026-11-17 00:39)
                case ItemKind.UnfiredCrucible: return "A pot of wet clay, pinched to a lip. Fire it, or it will crack the first time it's heated.";   // (2026-11-08 18:43)
                case ItemKind.ClayCrucible: return "A fired clay pot to melt metal in. Set it down and fill it with metal.";   // (set down, a 3 x 3 of metal - 2026-11-08 20:30)
                case ItemKind.Charcoal: return "Wood charred black in the flames. It burns hotter and longer than the wood it was.";   // (2026-11-08 15:02)
                case ItemKind.Ash: return "Grey ash, all that's left of what burnt. Light as nothing; it clings to the fingers.";
                case ItemKind.Campfire: return "Sticks laid and tied, ready to be set down and lit. Warmth, light, and a place to cook.";
                case ItemKind.SpitRoaster: return "A spit to set over a campfire. Meat on it roasts slowly while the fire burns.";
                case ItemKind.SmokerStick: return "A rack to hang over a campfire. Meat left in its smoke keeps far longer.";
                case ItemKind.RawMeat: return "A raw cut of meat. Cook it before you eat it; it won't keep long.";
                case ItemKind.CookedMeat: return "Meat cooked at a fire. It fills you, and keeps a little longer.";
                case ItemKind.SmokedMeat: return "Meat that hung in the smoke. Dark, tough, and it keeps a long time.";
                case ItemKind.DriedMeat: return "Meat dried to a hard strip. It keeps longest of all.";
                case ItemKind.SpoiledMeat: return "Meat gone past rotten. Eating it will make you sick.";
                case ItemKind.Hide: return "A hide stripped from an animal. Rough, and still smells of it.";
                case ItemKind.BearHide: return "The heavy hide of a bear. Thick enough to keep out the cold.";
                case ItemKind.BearClaw: return "A bear's claw, long and curved.";
                case ItemKind.BearTooth: return "A bear's tooth. Yellowed, and sharp still.";
                case ItemKind.SpiderSilk: return "A wad of grey silk from something that lived in the deep. It clings to your fingers.";
                case ItemKind.SpiderFang: return "A great black fang, hollow, its tip still wet.";
                case ItemKind.SpiderChitin: return SpiderChitinModel.Lore(s);
                case ItemKind.SpiderHead: return "A spider's head, cut free. Its six eyes still catch the light, and its jaws have not quite stopped.";   // (2026-11-07 22:03)   // (whole, a half or a square - 22:00)
                case ItemKind.Wool: return "A tuft of wool from a sheep. Soft and warm.";
                case ItemKind.Feather: return "A feather from a chicken.";
                case ItemKind.Egg: return s.uses == 1 ? "An egg cooked at a fire. A small meal." : "An egg. Cook it, or it will go bad.";
                case ItemKind.SmallBone: return "A small bone. Ground to meal, or whittled into a needle.";
                case ItemKind.MediumBone: return "A bone from a leg. Strong enough for a handle.";
                case ItemKind.LargeBone: return "A great heavy bone. It makes a brutal club.";
                case ItemKind.BoneMeal: return "Bone ground to a pale powder.";
                case ItemKind.BoneNeedle: return "A needle whittled from bone. Put it to a spool to sew with; it lasts twice as long as a wooden one.";
                case ItemKind.WoodenNeedle: return WoodenNeedle.Lore(s);   // (2026-11-15)
                case ItemKind.Spool: case ItemKind.SewingKit: return Sewing.Lore(s);   // (2026-11-15)
                case ItemKind.Fat: return BeastItems.IsTallow(s) ? "Fat rendered down to tallow. It burns, and it keeps." : "A lump of raw fat. Render it at a fire into tallow.";
                case ItemKind.PineSeed: case ItemKind.BirchSeed: return "A seed shaken from a cone. Plant it, and wait.";
                case ItemKind.Animal: return "Spawns an animal where you set it. For creative.";
                case ItemKind.PaleSlime: return "Spawns a pale slime. For creative.";
                case ItemKind.Rat: return "Spawns a rat. For creative.";
                default: return "";
            }
        }

        // blocks, and the things that lie on the ground, by the words in their name
        static string OfBlock(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            bool Has(string w) => n.Contains(w);
            if (Has("iron anvil")) return "A smith's anvil cast in rot iron, rust over all of it but the worked face. Click it to work on its grid; what's left there stays on it.";   // (the Rot Iron Anvil - 2026-11-19)
            if (Has("anvil")) return "Heavy blocks of stone stacked and squared into the shape of an anvil, its top flat. Click it to work on its grid; what's left there stays on it.";   // (2026-11-18)
            if (n == "web") return "Old silk, strung across the dark. It holds whatever walks into it.";   // (2026-11-07)
            if (Has("rock")) return Has("large") ? "A big stone. Strike flint or rock against it; it stays whole." : "A stone that fits the hand. Break it down, or build with it.";
            if (Has("flint")) return "A piece of flint. Knapped, it gives an edge for knives and axes.";
            if (Has("scrap ore")) return "Stone with old iron caught in it. Something was buried here long before the stone.";   // (2026-11-08 21:04)
            if (Has("scrap dirt")) return "Earth full of rusted iron. Whatever it was, it was broken and covered over.";
            if (Has("scrap") && Has("plate")) return "A rusted plate, riveted. Part of something that was meant to stand between a body and harm.";   // (2026-11-08 18:02)
            if (Has("scrap") && Has("blade")) return "A rusted blade, still sharp along one edge. Whoever held it isn't coming back for it.";
            if (Has("scrap")) return "Rusted metal from something old. Nobody here made it.";
            if (Has("door")) return "Planks lashed upright on rope hinges. It swings open, and shut again. Nothing comes through a shut one, not that you've seen.";   // (the crude doors - 2026-11-27)
            if (Has("crafting table")) return "A table to work at. Gives you a bigger grid for making things.";
            if (Has("glass pane")) return "Sand melted down and poured flat, cooled green and cloudy. You can see through it, a little. So can whatever is outside.";   // (2026-11-20)
            if (Has("slab") || Has("half")) return "Half a block. A low step, or a flat floor.";
            if (Has("stairs")) return "A block cut into steps.";
            if (Has("cobblestone")) return "Rocks set together into a block. Rough, but it stands.";
            if (Has("planks")) return "Boards fitted into a block. Good for building.";
            if (Has("log")) return "A length of tree trunk. Split it with an axe.";
            if (Has("leaves")) return "A tangle of needles and twigs.";
            if (Has("unbreakable") || Has("bedrock")) return "Stone that will not break. The bottom of everything.";
            if (n == "obsidian") return "Black glass, where water caught the lava still. Its broken edges would cut, if anything could break it.";   // (2026-11-12 17:09)
            if (Has("hollowstone")) return "Near-black stone from deep down. It feels lighter than it should.";
            if (Has("old stone")) return "Old, cold, darker stone, from further down than the rest.";
            if (Has("snow")) return "Snow, packed and cold.";
            if (Has("grass") && Has("tall")) return "Tall grass, swaying.";
            if (Has("rope grass")) return "The bulb of rope grass. Its stalks give fiber.";
            if (Has("grass")) return "Earth with grass grown over it.";
            if (Has("dirt")) return "Plain earth. Dig it with a shovel.";
            if (n == "sandstone") return "Sand pressed into stone, layer on layer, under a weight that isn't there anymore. Break it with a pickaxe.";   // (2026-11-27)
            if (Has("sand")) return "Loose sand. Dig it with a shovel.";
            if (Has("gravel")) return "Loose stones and grit. Dig it with a shovel.";
            if (Has("clay")) return "Dense, cold earth. Only a shovel digs it, as lumps of clay.";
            if (Has("stone")) return "Grey stone. Break it with a pickaxe.";
            if (Has("water")) return "Water. Cold, and deeper than it looks.";
            if (Has("lava")) return "Molten rock. Don't.";
            if (Has("ladder")) return "A ladder to climb.";
            if (Has("vine")) return "Hanging vines. You can climb them.";
            if (Has("slime")) return "What's left of a pale slime.";
            return "A block of " + (name ?? "something") + ".";
        }
    }
}
