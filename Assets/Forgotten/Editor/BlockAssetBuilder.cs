using System.IO;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Forgotten.EditorTools
{
    /// <summary>
    /// Sets up Forgotten's assets and game scene.
    ///  - Block materials, BlockType assets and the BlockRegistry (Forgotten > Rebuild Block Assets)
    ///  - Assets/Forgotten/Scenes/Forgotten.unity: chunk world, player, sun, fog — saved to
    ///    disk and set as the first scene in Build Settings (Forgotten > Rebuild Game Scene)
    /// Both run automatically when something is missing or out of date.
    /// </summary>
    [InitializeOnLoad]
    public static class BlockAssetBuilder
    {
        const string Root = "Assets/Forgotten";
        const string TexDir = Root + "/Textures/Blocks";
        const string MatDir = Root + "/Materials/Blocks";
        const string TypeDir = Root + "/Blocks";
        const string RegistryPath = TypeDir + "/BlockRegistry.asset";
        const string SceneDir = Root + "/Scenes";
        const string ScenePath = SceneDir + "/Forgotten.unity";

        // name, id, hardness (seconds by hand), smoothness
        // name, id, hardness (seconds by hand), smoothness, side / top / bottom texture
        // (textures live in Textures/Blocks; null top/bottom = same as the side).
        // Only add new blocks to the END: the registry keeps this order.
        // seeThrough = has gaps you can see through (leaves).
        static readonly (string name, string id, float hardness, float smoothness, string side, string top, string bottom, bool seeThrough)[] Blocks =
        {
            ("Dirt",   "dirt",   0.6f,  0.05f, "Dirt",       null,        null,      false),
            ("Stone",  "stone",  2.0f,  0.15f, "Stone",      null,        null,      false),
            ("Grass",  "grass",  0.7f,  0.05f, "Grass_Side", "Grass_Top", "Dirt",    false),
            ("Log",    "log",    1.5f,  0.05f, "Log_Side",   "Log_Top",   "Log_Top", false),
            ("Leaves", "leaves", 0.25f, 0.0f,  "Leaves",     null,        null,      true),
            // hardness below 0 = unbreakable
            ("Unbreakable Stone", "unbreakable_stone", -1f, 0.1f, "Unbreakable_Stone", null, null, false),
            // lava: a glowing liquid (see MakeBlock)
            ("Lava", "lava", 0f, 0.0f, "Lava", null, null, false),
            // lava that has flowed 1, 2, 3 blocks from a source (not on the hotbar)
            ("Flowing Lava 1", "lava_flow_1", 0f, 0.0f, "Lava", null, null, false),
            ("Flowing Lava 2", "lava_flow_2", 0f, 0.0f, "Lava", null, null, false),
            ("Flowing Lava 3", "lava_flow_3", 0f, 0.0f, "Lava", null, null, false),
            // water: a see-through liquid (see MakeBlock); spreads up to 5 blocks
            ("Water", "water", 0f, 0.3f, "Water", null, null, true),
            ("Flowing Water 1", "water_flow_1", 0f, 0.3f, "Water", null, null, true),
            ("Flowing Water 2", "water_flow_2", 0f, 0.3f, "Water", null, null, true),
            ("Flowing Water 3", "water_flow_3", 0f, 0.3f, "Water", null, null, true),
            ("Flowing Water 4", "water_flow_4", 0f, 0.3f, "Water", null, null, true),
            ("Flowing Water 5", "water_flow_5", 0f, 0.3f, "Water", null, null, true),
            // loose blocks that fall when nothing holds them up
            ("Sand",   "sand",   0.5f,  0.05f, "Sand",   null, null, false),
            ("Gravel", "gravel", 0.6f,  0.05f, "Gravel", null, null, false),
            // standing grass: crossed see-through pictures on top of grass, broken instantly
            ("Tall Grass", "tall_grass", 0f, 0f, "Tall_Grass", null, null, true),
            ("Wooden Planks", "planks", 1.0f, 0.05f, "Planks", null, null, false),
            // what's left of a slime cube: a half-high slab of charred, cloudy jelly (see MakeBlock)
            ("Slime Corpse", "slime_corpse", 0.3f, 0f, "Slime_Corpse", null, null, true),
            // two slime corpses stacked: a whole block of it (see MakeBlock, and LinkHalves)
            ("Slime Corpse Block", "slime_corpse_full", 0.6f, 0f, "Slime_Corpse", null, null, true),
            // half a block of stone; two stacked make the double slab (see MakeBlock, and LinkHalves)
            ("Stone Slab", "stone_slab", 1.0f, 0.15f, "Stone", null, null, false),
            ("Double Stone Slab", "stone_slab_full", 2.0f, 0.15f, "Stone", null, null, false),
            // climbable: drawn flat against the walls beside them (see MakeBlock, and ChunkMesher.AddWallHug)
            ("Wooden Ladder", "ladder", 0.4f, 0.05f, "Ladder", null, null, true),
            ("Hanging Vines", "vines", 0.2f, 0f, "Vines", null, null, true),
            // a web (2026-11-07 22:54, user: "Lets make a web block"; chose: it slows and sticks you, found in caves and spun by spiders, crossed see-through pictures): crossed see-through pictures of old silk (three looks) - walked into, it holds you (BlockType.web)
            ("Web", "web", 0.4f, 0f, "Web", null, null, true),
            // the birch pine: a pine with pale, scarred bark and thinner grey needles (grows in groves)
            ("Birch Pine Log", "birch_log", 1.5f, 0.05f, "Birch_Log_Side", "Birch_Log_Top", "Birch_Log_Top", false),
            ("Birch Pine Leaves", "birch_leaves", 0.25f, 0.0f, "Birch_Leaves", null, null, true),
            // rope grass: standing grass whose dry blades twist together like old rope (grows in meadows)
            ("Rope Grass", "rope_grass", 0f, 0f, "Rope_Grass", null, null, true),
            // a pale, papery bulb buried in dirt: rope grass grows on the dirt and grass around it
            // (see BlockWorld's "Rope grass bulbs"); found a few blocks under the rope grass meadows
            ("Rope Grass Bulb", "rope_grass_bulb", 0.6f, 0.05f, "Rope_Grass_Bulb", "Rope_Grass_Bulb_Top", "Rope_Grass_Bulb_Bottom", false),
            // little things lying loose on the ground, picked up with a click: drawn as little models
            // made of cubes (BlockType.lying, LyingModels); each texture is a solid tile of the stuff it's made of
            ("Small Rocks", "small_rocks", 0f, 0.1f, "Small_Rocks", null, null, true),
            ("Flint", "flint", 0f, 0.35f, "Flint", null, null, true),
            ("Fallen Stick", "fallen_stick", 0f, 0.05f, "Fallen_Stick", null, null, true),
            // rocks and flint in three sizes (each its own block: they can be put down again). "Small Rocks" is the
            // small rock and "Flint" the medium flint (kept under their first names, which their assets go by);
            // every size of each shares its texture
            ("Medium Rock", "medium_rock", 0f, 0.1f, "Small_Rocks", null, null, true),
            ("Large Rock", "large_rock", 0f, 0.1f, "Small_Rocks", null, null, true),
            ("Small Flint", "small_flint", 0f, 0.35f, "Flint", null, null, true),
            ("Large Flint", "large_flint", 0f, 0.35f, "Flint", null, null, true),
            // rope grass growing up (2026-10-26, user: "let's do stages for the rope grass"): a bulb's new tufts come up as
            // sprouts, grow into young tufts and then the full rope grass (BlockWorld's "Rope grass growing up"). One block tall:
            // three looks each, 32 x 32
            ("Rope Grass Sprout", "rope_grass_sprout", 0f, 0f, "Rope_Grass_Sprout", null, null, true),
            ("Young Rope Grass", "rope_grass_young", 0f, 0f, "Rope_Grass_Young", null, null, true),
            // crude plank blocks (2026-10-26, user: "now let's make it so four planks make one block"; a new block for them, and a
            // birch one): rough hewn boards laid level, from four Crude Planks (or Crude Birch Planks) on the making grid
            ("Crude Planks", "crude_planks", 1.0f, 0.05f, "Crude_Planks", null, null, false),
            ("Crude Birch Planks", "crude_birch_planks", 1.0f, 0.05f, "Crude_Birch_Planks", null, null, false),
            // their halves and stairs (2026-10-26, user: "let's have 2 and 3 crude planks make half and stair blocks respectively";
            // each wood its own): a half block - two stacked make the whole block (see LinkHalfInto) - and a stair, turned four ways
            // and hung upside down (see MakeStairs, StairShape)
            ("Crude Plank Half", "crude_planks_half", 0.6f, 0.05f, "Crude_Planks", null, null, false),
            ("Crude Birch Plank Half", "crude_birch_planks_half", 0.6f, 0.05f, "Crude_Birch_Planks", null, null, false),
            ("Crude Plank Stairs", "crude_planks_stairs", 0.8f, 0.05f, "Crude_Planks", null, null, false),
            ("Crude Birch Plank Stairs", "crude_birch_planks_stairs", 0.8f, 0.05f, "Crude_Birch_Planks", null, null, false),
            // crude crafting tables (2026-10-27, user: "lets make a crafting table"; 2 Crude Planks and 2 Crude Large Sticks): a worktop with a 3 x 3
            // grid carved in it on four legs (TableShape) - each wood its own, by its planks; right-clicked, a 3 x 3 making grid
            // (their own sides since 01:55, user: "lets clean the textures up on the legs as well": the worktop's edge a clean board, the
            // legs and bars laid on clean split wood below it - TableShape)
            // clay (2026-10-27, user: "lets make clay and clay lumps"; found by water and underground - WorldGenerator.ClayIn): dense grey-blue earth;
            // only the shovel digs it, and it comes up as four Clay Lumps (BlockInteractor)
            ("Clay", "clay", 0.8f, 0.02f, "Clay", null, null, false),
            // the deep stone layers (2026-10-30, user: "Lets make 2 new stone types for under ground so the bottem half of the world can be
            // made out off diffrent stone and the bottem half of that another material" - WorldGeneratorStrata.cs): Old Stone, darker,
            // colder and harder, in thin flat layers, through the bottom half of the world; Deep Stone, the unbreakable floor's dark
            // mottle a shade lighter (18:34, user: "Lets have it not scorched and just slightly lighter than unbrakable stone"), harder
            // still, through the bottom quarter, round the Hollow
            ("Old Stone", "old_stone", 2.6f, 0.15f, "Old_Stone", null, null, false),
            ("Deep Stone", "deep_stone", 3.2f, 0.1f, "Deep_Stone", null, null, false),
            ("Crude Crafting Table", "crude_table", 1.0f, 0.05f, "Crude_Table_Side", "Crude_Table_Top", "Crude_Planks", false),
            ("Crude Birch Crafting Table", "crude_birch_table", 1.0f, 0.05f, "Crude_Birch_Table_Side", "Crude_Birch_Table_Top", "Crude_Birch_Planks", false),
            // (and a mixed one - 2026-11-07, user: "Lets do a mixed box and mixed crafting table": one plank of each wood, its worktop banded pine and birch)
            ("Crude Mixed Crafting Table", "crude_mixed_table", 1.0f, 0.05f, "Crude_Mixed_Table_Side", "Crude_Mixed_Table_Top", "Crude_Planks", false),
            // scrap metal in three sizes (2026-10-28, user: "Lets make scrape metel pieces small medium and large"): torn pieces of
            // old rusted sheet metal lying loose (LyingShape.Scrap) - on the ground, on cave floors, and now and then dug out of
            // the earth (BlockInteractor); every size shares the one texture
            ("Small Scrap Metal", "small_scrap", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Medium Scrap Metal", "medium_scrap", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Large Scrap Metal", "large_scrap", 0f, 0.15f, "Scrap_Metal", null, null, true),
            // more scrap parts (2026-11-08 18:02, user: "Lets make more scrap parts plate blade"; chose: found lying around, parts for tools (and melted down), small / medium / large): a rusted plate and a rusted blade lying loose, three sizes of each
            // (LyingShape.ScrapPlate, ScrapBlade), in the scrap's texture
            ("Small Scrap Plate", "small_scrap_plate", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Medium Scrap Plate", "medium_scrap_plate", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Large Scrap Plate", "large_scrap_plate", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Small Scrap Blade", "small_scrap_blade", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Medium Scrap Blade", "medium_scrap_blade", 0f, 0.15f, "Scrap_Metal", null, null, true),
            ("Large Scrap Blade", "large_scrap_blade", 0f, 0.15f, "Scrap_Metal", null, null, true),
            // iron scrap ore (2026-11-08 21:04, user: "Ok let make Ieon scrap ore"; chose: in stone and dirt both, gives random iron scrap, the Iron Scrap
            // Pickaxe takes it): stone with rusted shards of iron scrap sunk in it, and dirt with them buried in it (WorldGenerator.ScrapOreIn) -
            // broken, a few pieces of iron scrap come out (BlockInteractor.ScrapOre)
            ("Iron Scrap Ore", "iron_scrap_ore", 2.2f, 0.15f, "Iron_Scrap_Ore", null, null, false),
            ("Iron Scrap Dirt", "iron_scrap_dirt", 0.7f, 0.05f, "Iron_Scrap_Dirt", null, null, false),
            // tree seeds (2026-10-30, user: "Lets add tree seeds"; chose: from leaves broken, from cones lying under the trees and shaken
            // on the grid, one seed for each tree, planted to grow into a tree): the cones lying loose (LyingShape.Cone - picked up whole,
            // they can be put down again), and the saplings a seed grows through - a seedling, a sapling and a young tree two blocks tall
            // (crossed pictures, three looks each; BlockWorld's "Rope grass growing up" grows them on, and the young tree into a whole tree)
            ("Pine Cone", "pine_cone", 0f, 0.05f, "Pine_Cone", null, null, true),
            ("Birch Pine Cone", "birch_cone", 0f, 0.05f, "Birch_Cone", null, null, true),
            ("Pine Seedling", "pine_seedling", 0f, 0f, "Pine_Seedling", null, null, true),
            ("Pine Sapling", "pine_sapling", 0f, 0f, "Pine_Sapling", null, null, true),
            ("Young Pine", "pine_young", 0f, 0f, "Pine_Young_Tree", null, null, true),
            ("Birch Pine Seedling", "birch_seedling", 0f, 0f, "Birch_Seedling", null, null, true),
            ("Birch Pine Sapling", "birch_sapling", 0f, 0f, "Birch_Sapling", null, null, true),
            ("Young Birch Pine", "birch_young", 0f, 0f, "Birch_Young_Tree", null, null, true),
            // rocks of the deep stones (2026-10-31 02:54, user: "lets also add small medium and large rocks for the new stone types"): the rocks'
            // shapes (LyingShape.Rocks, three sizes) in Old Stone's and Hollowstone's own stuff - lying on the cave floors of their layers
            // (WorldGenerator.ScatterDeepRocks); rocks in every recipe, as the grey ones are
            ("Small Old Stone Rock", "old_rock_small", 0f, 0.1f, "Old_Stone", null, null, true),
            ("Medium Old Stone Rock", "old_rock_medium", 0f, 0.1f, "Old_Stone", null, null, true),
            ("Large Old Stone Rock", "old_rock_large", 0f, 0.1f, "Old_Stone", null, null, true),
            ("Small Hollowstone Rock", "hollow_rock_small", 0f, 0.1f, "Deep_Stone", null, null, true),
            ("Medium Hollowstone Rock", "hollow_rock_medium", 0f, 0.1f, "Deep_Stone", null, null, true),
            ("Large Hollowstone Rock", "hollow_rock_large", 0f, 0.1f, "Deep_Stone", null, null, true),
            // sandstone's rocks (2026-11-29 18:13, user: "Lets make sand stone rock set"): the rocks' shapes in sandstone - what sandstone breaks into, and lying
            // here and there on the old land's sand; softer than the grey (Durability.RockTier -1)
            ("Small Sandstone Rock", "sandstone_rock_small", 0f, 0.1f, "Sandstone", null, null, true),
            ("Medium Sandstone Rock", "sandstone_rock_medium", 0f, 0.1f, "Sandstone", null, null, true),
            ("Large Sandstone Rock", "sandstone_rock_large", 0f, 0.1f, "Sandstone", null, null, true),
            // cobblestone (2026-10-31 22:59, user: "Lets add coble stone for all the rocks made from 4 medium rocks"): four Medium Rocks of a stone
            // set together into a block - rounded stones in dark mortar, made from each stone's own texture (claude/cobble/make.py)
            ("Cobblestone", "cobblestone", 2.0f, 0.15f, "Cobblestone", null, null, false),
            ("Old Stone Cobblestone", "old_cobblestone", 2.0f, 0.15f, "Old_Cobblestone", null, null, false),
            ("Hollowstone Cobblestone", "hollow_cobblestone", 2.0f, 0.15f, "Hollow_Cobblestone", null, null, false),
            // their slabs and stairs (2026-11-03 01:59, user: "lets add cobblestone stairs and slabs"): as the crude planks' halves and stairs -
            // two Medium Rocks of a stone make its slab, three its stairs (four its block); two slabs together make the block (LinkHalfInto);
            // the stairs turned four ways and hung upside down (MakeStairs), the slabs laid on the top of a cell or stood upright (MakeHalves)
            ("Cobblestone Slab", "cobblestone_slab", 1.2f, 0.15f, "Cobblestone", null, null, false),
            ("Old Stone Cobblestone Slab", "old_cobblestone_slab", 1.2f, 0.15f, "Old_Cobblestone", null, null, false),
            ("Hollowstone Cobblestone Slab", "hollow_cobblestone_slab", 1.2f, 0.15f, "Hollow_Cobblestone", null, null, false),
            ("Cobblestone Stairs", "cobblestone_stairs", 1.6f, 0.15f, "Cobblestone", null, null, false),
            ("Old Stone Cobblestone Stairs", "old_cobblestone_stairs", 1.6f, 0.15f, "Old_Cobblestone", null, null, false),
            ("Hollowstone Cobblestone Stairs", "hollow_cobblestone_stairs", 1.6f, 0.15f, "Hollow_Cobblestone", null, null, false),
            // snow (2026-11-05 23:37, user: "Ok lets make snow sheets blocks and snow coverd grass bocls"): a sheet of snow - a thin layer, two sixteenths
            // deep, lying on the block under it (falls if that's dug away; anything put there takes its place, as grass does) - and grass under
            // snow: the grass block with a white top and a band of snow over its sides (its own mask, dirt under, as the grass side's)
            ("Snow Sheet", "snow_sheet", 0.15f, 0.1f, "Snow", null, null, false),
            ("Snowy Grass", "snow_grass", 0.7f, 0.1f, "Snow_Grass_Side", "Snow", "Dirt", false),
            // the Crude Box (2026-11-07, user: "Lets make a box to put stuff in"; chose: crude planks and rope fiber, a full block, 9 x 3 like the
            // pack): boards of crude plank laid across between corner posts of split wood, lashed with rope fiber; its lid boards in a frame
            // with two lashings over it. Right-clicked, it opens (BoxStore, Inventory.OpenBox)
            ("Crude Box", "crude_box", 0.9f, 0.05f, "Crude_Box_Side", "Crude_Box_Top", "Crude_Planks", false),
            // (and the birch box - 18:04, user: "Ok lets make varents for the wood types": the birch planks and the birch table's split wood)
            ("Crude Birch Box", "crude_birch_box", 0.9f, 0.05f, "Crude_Birch_Box_Side", "Crude_Birch_Box_Top", "Crude_Birch_Planks", false),
            // (and the mixed box - 2026-11-07, user: "Lets do a mixed box and mixed crafting table": pine and birch boards by turns, a post of each)
            ("Crude Mixed Box", "crude_mixed_box", 0.9f, 0.05f, "Crude_Mixed_Box_Side", "Crude_Mixed_Box_Top", "Crude_Planks", false),
            // the Crude Furnace (2026-11-07, user: "Lets make a furnace from clay stone and gravel"; chose: melts scrap into metal and fires clay
            // into bricks, a stone-and-clay oven): fieldstones in clay over a band of gravel, its mouth on the front (MakeFurnace: turned four
            // ways, and lit), a clay cap round a smoke hole on top. Right-clicked, it opens (FurnaceStore, Inventory.OpenFurnace)
            ("Crude Furnace", "crude_furnace", 2.0f, 0.05f, "Crude_Furnace_Side", "Crude_Furnace_Top", "Crude_Furnace_Top", false),
            ("Stone Anvil", "stone_anvil", 3.0f, 0.15f, "Stone_Anvil_Side", "Stone_Anvil_Top", "Stone", false),
            ("Rot Iron Anvil", "rot_iron_anvil", 5.0f, 0.3f, "Rot_Iron_Anvil_Side", "Rot_Iron_Anvil_Top", "Rot_Iron_Anvil_Bottom", false),   // (a smith's anvil cast in rot iron - IronAnvilShape; its grid as the Stone Anvil's - 2026-11-19, user: "lets make a rot iron anvil")   // (a block of stone hewn to an anvil - AnvilShape, turned the way you look; no use yet - 2026-11-18, user: "Ok lets make an anvil")
            // stalactites and stalagmites (2026-11-07, user: "Lets make stalagmints and stalgtits"; chose tapered models of small cubes, rocks when
            // broken, just scenery): hanging from the caves' stone ceilings and standing on their floors, 1 - 4 blocks long (WorldGenerator
            // ScatterSpikes; drawn by SpikeModels), one of each for each stone, in its own texture (with the smoothness and seeThrough its
            // material was last given, as they share it). Bumped into (their own box, 2026-11-12); broken with a pick of the stone's tier, a rock of that stone (Spikes); not offered on their own
            ("Stalactite", "stalactite", 1.0f, 0.15f, "Stone", null, null, false),
            ("Stalagmite", "stalagmite", 1.0f, 0.15f, "Stone", null, null, false),
            // (the deep stones' textures are last set by their rocks - 0.1, seeThrough - so these match them and leave the material as it is)
            ("Old Stone Stalactite", "old_stalactite", 1.3f, 0.1f, "Old_Stone", null, null, true),
            ("Old Stone Stalagmite", "old_stalagmite", 1.3f, 0.1f, "Old_Stone", null, null, true),
            ("Hollowstone Stalactite", "hollow_stalactite", 1.6f, 0.1f, "Deep_Stone", null, null, true),
            ("Hollowstone Stalagmite", "hollow_stalagmite", 1.6f, 0.1f, "Deep_Stone", null, null, true),
            // obsidian (2026-11-12 17:09, user: "Lets make obsidian block"; chose: formed where water meets still lava, a pick better than any yet,
            // glassy black-purple): near-black volcanic glass broken into facets, a violet sheen in it, its broken edges catching the light
            // (claude/obsidian/make.py). Still lava (a source) touched by water hardens into it (BlockWorld - flowing lava still into stone);
            // a tier 5 pick's (BlockTiers - none made yet)
            ("Obsidian", "obsidian", 8f, 0.9f, "Obsidian", null, null, false),   // (0.9: shiny - 2026-11-12 17:50)
            // clay slabs and stairs (2026-11-16 21:12, user: "lets add clay slabs and stairs"): as the cobblestone's - two Clay Lumps make
            // a slab, three the stairs, four the clay block; two slabs together make the block (LinkHalfInto); for the shovel, and dug they
            // come up in lumps, as clay does (BlockInteractor.Scoop)
            ("Clay Slab", "clay_slab", 0.5f, 0.02f, "Clay", null, null, false),
            ("Clay Stairs", "clay_stairs", 0.65f, 0.02f, "Clay", null, null, false),
            // the Glass Pane (2026-11-20 22:41, user: "Lets make glass planes" - chose: sand melted in a crucible and cast in a plate mold, a thin
            // upright sheet joined to the panes and walls beside it, old cloudy green glass): drawn as PaneShape (StairShape.cs), blended see-through
            // (below); its texture a texel a cell, a dark rim of leading round it so joined panes read as a leaded window (Claude's glass/make.py)
            ("Glass Pane", "glass_pane", 0.3f, 0.6f, "Glass_Pane", null, null, true),
            // Sandstone (2026-11-27, user: "Lets make sand stone to go under sand"): sand pressed hard, under the old land's sand (the
            // beaches and the sea and lake beds, WorldGeneratorOldTerrain) so it doesn't all pour into the caves below; its sides laid in
            // beds, its top and bottom the beds seen from above (Claude's sandstone/make.py); for the pick, tier 1, as stone; drops itself
            ("Sandstone", "sandstone", 0.8f, 0.1f, "Sandstone", "Sandstone_Top", "Sandstone_Top", false),
            // crude doors (2026-11-27 21:05, user: "Lets make doors"; chose: Crude Planks at the table - pine, birch and mixed - swinging open on a hinge,
            // keeping creatures out): two cells tall, each half its own block - the bottom (the door as made, the one offered) and its top (hidden) -
            // each in its half of the door's front (Claude's door/make.py); a leaf of boards (DoorShape), turned and swung by their copies (MakeDoor)
            // (since 2026-11-28 17:06, user: "Lets fix its textering and have it be one on not swap for the door" - chose one texture, not two halves:
            //  both halves in the one 32 x 64 front, its two looks - DoorShape lifts the top half's v by 1)
            ("Crude Door", "crude_door", 0.9f, 0.05f, "Crude_Door", null, null, true),
            ("Crude Door Top", "crude_door_top", 0.9f, 0.05f, "Crude_Door", null, null, true),
            ("Crude Birch Door", "crude_birch_door", 0.9f, 0.05f, "Crude_Birch_Door", null, null, true),
            ("Crude Birch Door Top", "crude_birch_door_top", 0.9f, 0.05f, "Crude_Birch_Door", null, null, true),
            ("Crude Mixed Door", "crude_mixed_door", 0.9f, 0.05f, "Crude_Mixed_Door", null, null, true),
            ("Crude Mixed Door Top", "crude_mixed_door_top", 0.9f, 0.05f, "Crude_Mixed_Door", null, null, true),
            ("Birch Fallen Stick", "birch_fallen_stick", 0f, 0.05f, "Birch_Fallen_Stick", null, null, true),   // (a fallen stick under a birch pine, in its bark - 2026-11-28)
        };

        // Bump this whenever the asset settings change so existing projects rebuild.
        const int BuildVersion = 80;   // (80: sandstone rocks, small / medium / large - 2026-11-29 18:13)   // (79: the birch fallen stick - 2026-11-28 21:45)   // (78: the doors in one texture each, lit as other blocks - 2026-11-28 17:06; 77: leaves and grass sway in the wind - 2026-11-27 23:58; 76: crude doors - 2026-11-27 21:05; 75: Sandstone - 2026-11-27; 74: the Glass Pane - 2026-11-20; 73: the Rot Iron Anvil - 2026-11-19; 72: the Stone Anvil its own textures - 2026-11-18 20:45; 71: the Stone Anvil - 2026-11-18; 70: clay an earthy tan - 2026-11-17 17:11; 69: clay slabs and stairs - 2026-11-16 21:12; 68: obsidian darker and shiny, the _Shine highlight - 2026-11-12 17:50; 67: obsidian - 2026-11-12 17:09; 66: stalactites and stalagmites solid, with their own box; 65: Iron Scrap Ore and Iron Scrap Dirt - 2026-11-08 21:04; 64: the scrap renamed Iron Scrap - Small Iron Scrap Metal, Plate, Blade... - 2026-11-08 20:57, user: "Also lets renam all scrap metel in the game currently to Iron Srape metel etc"; 63: the scrap plates and blades - 2026-11-08 18:02; 62: the crafting tables rebuilt after the boxes - TableShape, new textures; 61: the crude boxes their own shape, BoxShape)
        const string VersionKey = "Forgotten.BlockBuildVersion";

        static BlockAssetBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;

                bool assetsMissing = !File.Exists(RegistryPath);
                // (a block whose asset isn't there yet - e.g. its texture hadn't been imported the last
                // time this ran - gets another go)
                foreach (var blk in Blocks) if (!File.Exists($"{TypeDir}/{blk.name}.asset")) assetsMissing = true;
                if (assetsMissing || EditorPrefs.GetInt(VersionKey, 0) < BuildVersion)
                {
                    Build();
                    EditorPrefs.SetInt(VersionKey, BuildVersion);
                }

                if (!File.Exists(ScenePath))
                    CreateGameScene(askToSave: true);

                CleanUpLeftovers();
            };
        }

        /// <summary>
        /// Camera set up for the sky. (The fog itself is the physical fog wall, made at runtime.)
        /// </summary>
        static void SetupAtmosphere()
        {
            RenderSettings.fog = false;

            var cam = Camera.main;
            if (cam != null)
            {
                Undo.RecordObject(cam, "Atmosphere");
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.farClipPlane = 300f;
            }
        }

        // ------------------------------------------------------------ leftovers
        // Files from earlier versions that nothing uses any more. Moved to the Recycle Bin
        // (not deleted outright), once.
        static readonly string[] Leftovers =
        {
            // (the doors' two half textures, before each door was one - 2026-11-28 17:06)
            TexDir + "/Crude_Door_Lower.png", TexDir + "/Crude_Door_Lower_Normal.png", MatDir + "/Crude_Door_Lower.mat",
            TexDir + "/Crude_Door_Upper.png", TexDir + "/Crude_Door_Upper_Normal.png", MatDir + "/Crude_Door_Upper.mat",
            TexDir + "/Crude_Birch_Door_Lower.png", TexDir + "/Crude_Birch_Door_Lower_Normal.png", MatDir + "/Crude_Birch_Door_Lower.mat",
            TexDir + "/Crude_Birch_Door_Upper.png", TexDir + "/Crude_Birch_Door_Upper_Normal.png", MatDir + "/Crude_Birch_Door_Upper.mat",
            TexDir + "/Crude_Mixed_Door_Lower.png", TexDir + "/Crude_Mixed_Door_Lower_Normal.png", MatDir + "/Crude_Mixed_Door_Lower.mat",
            TexDir + "/Crude_Mixed_Door_Upper.png", TexDir + "/Crude_Mixed_Door_Upper_Normal.png", MatDir + "/Crude_Mixed_Door_Upper.mat",
            Root + "/Scripts/Player/CrackOverlay.cs",
            Root + "/Scripts/Player/BreakDebris.cs",
            Root + "/Scripts/Blocks/Block.cs",
            TexDir + "/Dirt_Cracks.png",
            TexDir + "/Crude_Furnace_Front.png", TexDir + "/Crude_Furnace_Front_Normal.png",           // (the furnace's painted mouth, before it had a real one -
            TexDir + "/Crude_Furnace_Front_Lit.png", TexDir + "/Crude_Furnace_Front_Lit_Normal.png",   // 2026-11-07 19:49, FurnaceShape)
            MatDir + "/Crude_Furnace_Front.mat", MatDir + "/Crude_Furnace_Front_Lit.mat",
            TexDir + "/Stone_Cracks.png",
            TexDir + "/Scorched_Stone.png",          // (the deepest stone's first look, renamed Deep Stone the same day - 2026-10-30)
            TexDir + "/Scorched_Stone_Normal.png",
            MatDir + "/Scorched_Stone.mat",
            TexDir + "/Grass_Side_Cracks.png",
            TexDir + "/Grass_Top_Cracks.png",
            TexDir + "/Dirt_current.png",
            Root + "/Prefabs",
        };

        static void CleanUpLeftovers()
        {
            var found = new System.Collections.Generic.List<string>();
            foreach (var path in Leftovers)
                if (File.Exists(path) || AssetDatabase.IsValidFolder(path)) found.Add(path);
            if (found.Count == 0) return;
            var failed = new System.Collections.Generic.List<string>();
            AssetDatabase.MoveAssetsToTrash(found.ToArray(), failed);
            Debug.Log($"[Forgotten] Moved {found.Count - failed.Count} unused leftover files to the Recycle Bin: {string.Join(", ", found)}");
        }

        // ------------------------------------------------------------ game scene

        [MenuItem("Forgotten/Rebuild Game Scene")]
        static void RebuildGameSceneMenu()
        {
            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Rebuild Game Scene",
                    "This replaces Forgotten.unity with a fresh ground, player and sun. Anything you built in it will be lost.",
                    "Rebuild", "Cancel"))
                return;
            CreateGameScene(askToSave: true);
        }

        public static void CreateGameScene(bool askToSave)
        {
            if (askToSave && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(SceneDir);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Sun: hard shadows so shadow edges step cleanly on the 32x32 texel grid.
            var sun = Object.FindAnyObjectByType<Light>();
            if (sun != null)
            {
                sun.shadows = LightShadows.Hard;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            // Terrain is generated in chunks when you press Play.
            EnsureWorld();
            AddPlayerToScene();
            SetupAtmosphere();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // Make it the scene that a build starts in.
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == ScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();

            Debug.Log($"[Forgotten] Game scene saved to {ScenePath}. Press Play.");
        }

        static BlockWorld EnsureWorld()
        {
            var world = Object.FindAnyObjectByType<BlockWorld>();
            if (world == null)
            {
                var go = new GameObject("World");
                Undo.RegisterCreatedObjectUndo(go, "Add World");
                world = go.AddComponent<BlockWorld>();
            }
            Undo.RecordObject(world, "Set World Blocks");
            if (world.surfaceBlock == null) world.surfaceBlock = AssetDatabase.LoadAssetAtPath<BlockType>(TypeDir + "/Dirt.asset");
            if (world.fillBlock == null) world.fillBlock = AssetDatabase.LoadAssetAtPath<BlockType>(TypeDir + "/Stone.asset");
            if (world.registry == null) world.registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>(RegistryPath);
            EditorUtility.SetDirty(world);
            return world;
        }

        [MenuItem("Forgotten/Add Player To Current Scene")]
        public static void AddPlayerToScene()
        {
            EnsureWorld();
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());

            if (Object.FindAnyObjectByType<PlayerController>() != null)
            {
                Debug.Log("[Forgotten] Scene already has a player.");
                return;
            }

            var player = new GameObject("Player");
            Undo.RegisterCreatedObjectUndo(player, "Add Player");
            player.transform.position = new Vector3(0.5f, 0f, 0.5f); // lifted onto the terrain on Play

            // Reuse the scene's main camera as the player's eyes (keeps URP settings).
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            Undo.SetTransformParent(cam.transform, player.transform, "Add Player");
            cam.transform.localRotation = Quaternion.identity;
            cam.nearClipPlane = 0.03f;
            cam.fieldOfView = 75f;

            var pc = player.AddComponent<PlayerController>();
            pc.head = cam.transform;
            pc.ApplyBody(); // sets collider size and camera height

            var bi = player.AddComponent<BlockInteractor>();
            bi.cam = cam;
            bi.hotbar = new[]
            {
                AssetDatabase.LoadAssetAtPath<BlockType>(TypeDir + "/Dirt.asset"),
                AssetDatabase.LoadAssetAtPath<BlockType>(TypeDir + "/Stone.asset"),
            };

            Selection.activeGameObject = player;
            EditorSceneManager.MarkSceneDirty(player.scene);
        }

        // ------------------------------------------------------------ block assets

        [MenuItem("Forgotten/Rebuild Block Assets")]
        public static void Build()
        {
            EnsureFolder(MatDir);
            EnsureFolder(TypeDir);

            var types = new System.Collections.Generic.List<BlockType>();
            foreach (var b in Blocks)
            {
                var t = MakeBlock(b.name, b.id, b.hardness, b.smoothness, b.side, b.top, b.bottom, b.seeThrough);
                if (t != null) types.Add(t);
            }
            SetupGrassSideUnder();
            SetupGrassSideUnder("Snow_Grass_Side");   // (snowy grass's sides: dirt under its band of snow and grass - 2026-11-05)
            LinkHalves(types, "slime_corpse", "slime_corpse_full");
            LinkHalves(types, "stone_slab", "stone_slab_full");
            // logs laid on their side (2026-10-26, user: "let's make it so you can rotate blocks before placing them"; chose up /
            // north-south / east-west, picked from the face clicked): each log gets two turned copies, never offered on their own
            MakeLaid(types, "log", "Log East-West", "Log North-South");
            MakeLaid(types, "birch_log", "Birch Pine Log East-West", "Birch Pine Log North-South");
            // crude plank halves: two stacked make the plank block - but a plank block broken gives itself, not two halves
            LinkHalfInto(types, "crude_planks_half", "crude_planks");
            LinkHalfInto(types, "crude_birch_planks_half", "crude_birch_planks");
            // and their stairs, each with its seven other ways round
            MakeStairs(types, "crude_planks_stairs", "Crude Plank Stairs");
            MakeStairs(types, "crude_birch_planks_stairs", "Crude Birch Plank Stairs");
            // half blocks in their other spots - the top of the cell, and standing upright four ways (2026-10-26, user: "for half
            // blocks let's hit R to flip them to stand upright and have the ability to place them on the upper and lower half")
            MakeHalves(types, "crude_planks_half", "Crude Plank Half");
            MakeHalves(types, "crude_birch_planks_half", "Crude Birch Plank Half");
            MakeHalves(types, "stone_slab", "Stone Slab");
            // cobblestone slabs and stairs, of each stone (2026-11-03 01:59): two slabs together make the block, which breaks into itself
            foreach (var (cid, cname) in new[] { ("cobblestone", "Cobblestone"), ("old_cobblestone", "Old Stone Cobblestone"), ("hollow_cobblestone", "Hollowstone Cobblestone") })
            {
                LinkHalfInto(types, cid + "_slab", cid);
                MakeStairs(types, cid + "_stairs", cname + " Stairs");
                MakeHalves(types, cid + "_slab", cname + " Slab");
            }
            // clay's slab and stairs, the same way (2026-11-16 21:12, user: "lets add clay slabs and stairs")
            LinkHalfInto(types, "clay_slab", "clay");
            MakeStairs(types, "clay_stairs", "Clay Stairs");
            MakeHalves(types, "clay_slab", "Clay Slab");
            // the Crude Furnace's other three ways round, and all four lit (2026-11-07)
            MakeFurnace(types, "crude_furnace", "Crude Furnace", "Crude_Furnace_Front", "Crude_Furnace_Front_Lit");
            MakeAnvil(types, "stone_anvil", "Stone Anvil");   // (its four ways round - 2026-11-18)
            MakeAnvil(types, "rot_iron_anvil", "Rot Iron Anvil", true);   // (2026-11-19)
            MakeDoor(types, "crude_door", "crude_door_top", "Crude Door");   // (crude doors, turned and swung - 2026-11-27)
            MakeDoor(types, "crude_birch_door", "crude_birch_door_top", "Crude Birch Door");
            MakeDoor(types, "crude_mixed_door", "crude_mixed_door_top", "Crude Mixed Door");

            // Registry: keeps existing order and appends new blocks at the end.
            var registry = AssetDatabase.LoadAssetAtPath<BlockRegistry>(RegistryPath);
            if (registry == null)
            {
                registry = ScriptableObject.CreateInstance<BlockRegistry>();
                AssetDatabase.CreateAsset(registry, RegistryPath);
            }
            registry.blocks.RemoveAll(t => t == null);
            foreach (var t in types)
                if (!registry.blocks.Contains(t)) registry.blocks.Add(t);
            EditorUtility.SetDirty(registry);


            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Forgotten] Block assets built: " + string.Join(", ", System.Array.ConvertAll(Blocks, x => x.name)));
        }

        static BlockType MakeBlock(string name, string id, float hardness, float smoothness,
            string sideTex, string topTex, string bottomTex, bool seeThrough)
        {
            var side = MakeMaterial(sideTex, smoothness, seeThrough);
            if (side == null) return null;
            var top = topTex != null ? MakeMaterial(topTex, smoothness, seeThrough) : null;
            var bottom = bottomTex != null ? MakeMaterial(bottomTex, smoothness, seeThrough) : null;

            // BlockType data asset.
            string typePath = $"{TypeDir}/{name}.asset";
            var type = AssetDatabase.LoadAssetAtPath<BlockType>(typePath);
            if (type == null)
            {
                type = ScriptableObject.CreateInstance<BlockType>();
                AssetDatabase.CreateAsset(type, typePath);
            }
            type.id = id;
            type.displayName = name;
            type.material = side;
            type.topMaterial = top;
            type.bottomMaterial = bottom;
            type.hardness = Mathf.Max(hardness, 0f);
            type.unbreakable = hardness < 0f;
            bool lava = id == "lava" || id.StartsWith("lava_flow_");
            bool water = id == "water" || id.StartsWith("water_flow_");
            bool flowing = id.StartsWith("lava_flow_") || id.StartsWith("water_flow_");
            type.flowLevel = flowing ? int.Parse(id.Substring(id.LastIndexOf('_') + 1)) : 0;
            type.hideFromHotbar = flowing;
            type.liquidGroup = lava ? "lava" : water ? "water" : "";
            type.falls = id == "sand" || id == "gravel";
            type.liquid = lava || water;
            type.glows = lava;
            type.isSolid = !(lava || water);
            type.randomRotation = !(lava || water || id == "planks" || id == "crude_planks" || id == "crude_birch_planks" || id.StartsWith("crude_planks_") || id.StartsWith("crude_birch_planks_") || id == "crude_table" || id == "crude_birch_table" || id == "crude_mixed_table" || id == "crude_box" || id == "crude_birch_box" || id == "crude_mixed_box" || id == "crude_furnace" || id == "stone_anvil" || id == "rot_iron_anvil" || id == "glass_pane" || id == "rope_grass_bulb" || id.EndsWith("cobblestone_slab") || id.EndsWith("cobblestone_stairs") || id == "clay_slab" || id == "clay_stairs"); // liquids flow the same way across a whole pool; boards stay level; the bulb stays upright
            if (water)
            {
                // see-through: blended over what's behind it rather than cut out like leaves
                side.SetFloat("_AlphaClip", 0f);
                side.DisableKeyword("_ALPHATEST_ON");
                side.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.72f));
                side.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                side.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                side.SetFloat("_ZWriteMode", 0f);
                side.SetFloat("_FrameRate", 6f);
                side.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(side);
            }
            else if (side.HasProperty("_SrcBlend"))
            {
                side.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                side.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                side.SetFloat("_ZWriteMode", 1f);
            }
            if (lava)
            {
                side.SetFloat("_Emission", 1f);
                side.SetFloat("_FrameRate", 4f); // slow, sluggish simmer
                EditorUtility.SetDirty(side);
            }
            else if (side.HasProperty("_Emission")) side.SetFloat("_Emission", 0f);
            type.seeThrough = seeThrough;
            type.table = id == "crude_table" || id == "crude_birch_table" || id == "crude_mixed_table";
            type.pane = id == "glass_pane";   // (a Glass Pane: PaneShape - 2026-11-20)
            type.box = id == "crude_box" || id == "crude_birch_box" || id == "crude_mixed_box";   // (a crude box: BoxShape, not a whole block - 2026-11-08)   // (a crafting table: TableShape, a 3 x 3 making grid - 2026-10-27)
            bool tallGrass = id == "tall_grass" || id == "rope_grass" || id == "rope_grass_sprout" || id == "rope_grass_young";   // (standing grass of either kind, and rope grass growing up)
            bool deepRock = id.StartsWith("old_rock_") || id.StartsWith("hollow_rock_") || id.StartsWith("sandstone_rock_");   // (and sandstone's, 2026-11-29)   // (the deep stones' rocks, 2026-10-31)
            type.lying = id == "small_rocks" || id == "medium_rock" || id == "large_rock" || deepRock ? LyingShape.Rocks
                       : id == "flint" || id == "small_flint" || id == "large_flint" ? LyingShape.Flint
                       : id == "fallen_stick" || id == "birch_fallen_stick" ? LyingShape.Stick
                       : id == "small_scrap" || id == "medium_scrap" || id == "large_scrap" ? LyingShape.Scrap
                       : id.EndsWith("_scrap_plate") ? LyingShape.ScrapPlate : id.EndsWith("_scrap_blade") ? LyingShape.ScrapBlade   // (2026-11-08 18:02)
                       : id == "pine_cone" || id == "birch_cone" ? LyingShape.Cone : LyingShape.None;
            type.lyingSize = id == "small_rocks" || id == "small_flint" || id == "small_scrap" || id == "pine_cone" || id.EndsWith("_rock_small") || id.StartsWith("small_scrap_") ? 0 : id == "large_rock" || id == "large_flint" || id == "large_scrap" || id.EndsWith("_rock_large") || id.StartsWith("large_scrap_") ? 2 : 1;   // (a cone: 0 a pine's, 1 a birch pine's)
            bool sapling = id == "pine_seedling" || id == "pine_sapling" || id == "pine_young" || id == "birch_seedling" || id == "birch_sapling" || id == "birch_young";   // (tree seeds growing up, 2026-10-30)
            // (the first two keep their asset names; what they're called in the game says their size)
            if (id == "small_rocks") type.displayName = "Small Rock";
            if (id == "flint") type.displayName = "Medium Flint";
            if (id == "deep_stone") type.displayName = "Hollowstone";
            // (the scrap called Iron Scrap in the game - 2026-11-08 20:57, user: "Also lets renam all scrap metel in the game currently to Iron Srape metel etc":
            // its asset names kept, as Hollowstone's - a block's asset file is named after its name, so a new name in Blocks would make a second asset of the same id)
            if (type.lying == LyingShape.Scrap || type.lying == LyingShape.ScrapPlate || type.lying == LyingShape.ScrapBlade) type.displayName = name.Replace(" Scrap ", " Iron Scrap ");   // (2026-10-31 02:53, user: "lets rename deep stone" - chose Hollowstone, for the Hollow it lies round; its asset and id keep the old name, so saves and the registry are untouched)
            bool lyingBit = type.lying != LyingShape.None;
            bool climb = id == "ladder" || id == "vines";
            bool web = id == "web";   // (a web - 2026-11-07)
            type.web = web;
            type.cross = tallGrass || climb || lyingBit || sapling || web;   // (climbable ones and lying bits too: handled like a picture - icon, held, dropped - but drawn their own way)
            type.climbable = climb;
            type.climbSpeed = id == "vines" ? 1.5f : 2.4f;   // (vines: slower, hand over hand)
            type.replaceable = tallGrass || lyingBit;
            type.crossHeight = id == "rope_grass" || id == "pine_young" || id == "birch_young" ? 2 : 1;   // (the young trees too: two blocks tall)   // (rope grass: each look in its texture is 32 x 64)
            if (side.HasProperty("_CastShadows")) { side.SetFloat("_CastShadows", tallGrass || web ? 0f : 1f); EditorUtility.SetDirty(side); }
            // swaying in the wind (2026-11-27 23:58, user: "ok lets add wavy ness to grass and leafs like the wind is blowing them"): the leaves of
            // both trees a little, whole; standing grass and rope grass (every stage) bending from the foot (PixelLitBlock's WindOffset)
            // a crude door (2026-11-28 17:06): its one texture's two looks are its two halves, never flipped through as an animation; and lit as a solid
            // block - not the leaves' cut-out lighting, whose sunlight glowing through lit its shaded side too bright (the textures are solid; its slits
            // are real gaps)
            if (id.EndsWith("_door") || id.EndsWith("_door_top"))
            {
                if (side.HasProperty("_FrameRate")) side.SetFloat("_FrameRate", 0f);
                if (side.HasProperty("_LightThrough")) side.SetFloat("_LightThrough", 0f);
                side.SetFloat("_AlphaClip", 0f); side.DisableKeyword("_ALPHATEST_ON");
                side.renderQueue = -1;
                EditorUtility.SetDirty(side);
            }
            bool leafy = id == "leaves" || id == "birch_leaves";
            if (side.HasProperty("_Wind"))
            {
                side.SetFloat("_Wind", leafy ? 0.035f : tallGrass ? 0.12f : 0f);
                side.SetFloat("_WindBend", tallGrass ? 1f : 0f);
                EditorUtility.SetDirty(side);
            }
            if ((tallGrass || climb || lyingBit || sapling || web) && side.HasProperty("_FrameRate"))
            {
                side.SetFloat("_FrameRate", 0f); // its stacked pictures are different looks, not an animation
                EditorUtility.SetDirty(side);
            }
            if (climb)
            {
                type.isSolid = false;          // you climb inside its cell, against the wall
                type.randomRotation = false;
            }
            if (lyingBit)
            {
                type.isSolid = false;          // walked over, kicked through
                type.randomRotation = false;
                type.hideFromHotbar = id == "fallen_stick" || id == "birch_fallen_stick";   // (picking one up gives the Stick, not this)
            }
            // a stalactite or stalagmite (2026-11-07): its tapered model (SpikeModels) - not put in place of, not offered on its own; solid since
            // 2026-11-12 (user: "Lets give the a colider box"; walked through till then) - only its own box (BlockWorld.TopIn / SpanAbove), and
            // see-through, so it never hides the stone round it or its light (it shares the stone's material, set before this as that wants)
            bool spikeHang = id == "stalactite" || id == "old_stalactite" || id == "hollow_stalactite";
            bool spikeStand = id == "stalagmite" || id == "old_stalagmite" || id == "hollow_stalagmite";
            type.spike = spikeHang ? SpikeShape.Hanging : spikeStand ? SpikeShape.Standing : SpikeShape.None;
            if (spikeHang || spikeStand)
            {
                type.isSolid = true;
                type.seeThrough = true;
                type.randomRotation = false;
                type.hideFromHotbar = true;
                type.replaceable = false;
            }
            if (web)
            {
                // a web: walked into, not stood on - you're caught in it (PlayerController); not put in place of (a block put there
                // doesn't wipe it out); broken, it gives a Spider Silk, not itself (BlockInteractor.CollectBroken)
                type.isSolid = false;
                type.randomRotation = false;
                type.replaceable = false;
            }
            if (sapling)
            {
                // a seed growing up: walked through, not put in place of (a block put there doesn't wipe it out as it would grass), not
                // offered on its own - broken, it gives its seed back (BlockInteractor.CollectBroken)
                type.isSolid = false;
                type.randomRotation = false;
                type.hideFromHotbar = true;
                type.replaceable = false;
            }
            if (tallGrass)
            {
                type.isSolid = false;          // walk straight through it
                type.randomRotation = false;
                type.hideFromHotbar = true;
            }
            bool corpse = id == "slime_corpse", corpseFull = id == "slime_corpse_full";
            bool slab = id == "stone_slab", slabFull = id == "stone_slab_full";
            bool plankHalf = id == "crude_planks_half" || id == "crude_birch_planks_half";
            bool cobbleSlab = id == "cobblestone_slab" || id == "old_cobblestone_slab" || id == "hollow_cobblestone_slab" || id == "clay_slab";   // (2026-11-03; clay's 2026-11-16)
            type.height = corpse || slab || plankHalf || cobbleSlab ? 0.5f : 1f;
            if (id == "snow_sheet")
            {
                // a sheet of snow (2026-11-05 23:37, user: "Ok lets make snow sheets blocks and snow coverd grass bocls"): two sixteenths deep on the bottom of its
                // cell - stood on, stepped up onto; it falls if what's under it goes; a block put there takes its place (BlockType.replaceable)
                type.height = 2f / 16f;
                type.falls = true;
                type.replaceable = true;
            }
            // a stone slab: half a block of stone, sitting on the bottom of its cell; put one on
            // another and they make the double slab (breaking that gives the two slabs back)
            if (slabFull) type.hideFromHotbar = true;
            type.fullBlock = null; type.halfBlock = null;   // (set again by LinkHalves)
            if (corpse || corpseFull)
            {
                // a slime cube's corpse: half a block high; you walk through it, as you did the
                // slime; it drops if what's under it is dug away; its texture stays level.
                // Two stacked make a whole block of it - that you can stand on - not offered on its own.
                type.isSolid = true;   // (stood on - the half only half a block up: see BlockType.height)
                type.hideFromHotbar = corpseFull;
                type.falls = true;
                type.randomRotation = false;
                // cloudy see-through jelly: blended over what's behind it (like water, but murkier)
                side.SetFloat("_AlphaClip", 0f);
                side.DisableKeyword("_ALPHATEST_ON");
                side.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.86f));
                side.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                side.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                side.SetFloat("_ZWriteMode", 0f);
                if (side.HasProperty("_FrameRate")) side.SetFloat("_FrameRate", 0f);
                side.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(side);
            }
            if (id == "glass_pane")
            {
                // old cloudy glass (2026-11-20): blended over what's behind it, each texel as see-through as its own alpha (_TexAlpha: the leading
                // near solid, the glass thin - a pane is seen through twice, its front and back), not cut out like leaves; its tint's alpha just
                // under 1 so the shadow and depth passes leave it out, as water's and the slime corpse's (it casts no shadow, hides nothing behind)
                side.SetFloat("_AlphaClip", 0f);
                side.DisableKeyword("_ALPHATEST_ON");
                side.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0.98f));
                side.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                side.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                side.SetFloat("_ZWriteMode", 0f);
                if (side.HasProperty("_FrameRate")) side.SetFloat("_FrameRate", 0f);
                if (side.HasProperty("_TexAlpha")) side.SetFloat("_TexAlpha", 1f);
                side.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                EditorUtility.SetDirty(side);
            }
            else if (side.HasProperty("_TexAlpha")) side.SetFloat("_TexAlpha", 0f);
            EditorUtility.SetDirty(type);
            return type;
        }

        /// <summary>Imports Textures/Blocks/{texName}.png as 32x32 pixel art and makes Materials/Blocks/{texName}.mat.</summary>
        static Material MakeMaterial(string texName, float smoothness, bool seeThrough = false)
        {
            // Texture import settings: 32x32 pixel-art look — point filtered,
            // uncompressed (block compression smears tiny textures), tiling.
            string texPath = $"{TexDir}/{texName}.png";
            var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning($"[Forgotten] Missing texture {texPath}.");
                return null;
            }
            // A texture taller than it is wide is an animation: square frames stacked bottom to top.
            importer.GetSourceTextureWidthAndHeight(out int srcW, out int srcH);
            int frames = srcW > 0 && srcH > srcW ? srcH / srcW : 1;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Point;
            importer.anisoLevel = 0;
            importer.maxTextureSize = frames > 1 ? Mathf.NextPowerOfTwo(srcH) : 32;
            // (never rescaled to a power of two: rope grass's 32 x 192 and its stages' 32 x 96 were being stretched to
            // 256 / squashed to 64 or 128, smearing and breaking up their blades)
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = frames == 1; // keeps distant blocks from shimmering (animations: frames would blur together)
            importer.alphaIsTransparency = seeThrough;
            importer.SaveAndReimport();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);

            // Pixel Lit Block: lighting snapped to the 32x32 texel grid.
            string matPath = $"{MatDir}/{texName}.mat";
            var shader = Shader.Find("Forgotten/Pixel Lit Block") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_TexelDensity")) mat.SetFloat("_TexelDensity", 32f);
            mat.SetTexture("_BaseMap", tex);
            mat.mainTexture = tex;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", smoothness);
            // glassy blocks shine (obsidian, 2026-11-12 17:50): a smoothness of 0.5 and up turns on the shader's highlight
            if (mat.HasProperty("_Shine")) mat.SetFloat("_Shine", smoothness >= 0.5f ? smoothness : 0f);
            if (mat.HasProperty("_Frames")) mat.SetFloat("_Frames", frames);

            // See-through gaps (leaves): pixels with low alpha are cut out.
            mat.SetFloat("_AlphaClip", seeThrough ? 1f : 0f);
            mat.SetFloat("_Cutoff", 0.5f);
            if (seeThrough) mat.EnableKeyword("_ALPHATEST_ON"); else mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = seeThrough ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;

            // Optional normal map: Textures/Blocks/{texName}_Normal.png
            string nrmPath = $"{TexDir}/{texName}_Normal.png";
            var nrmImporter = AssetImporter.GetAtPath(nrmPath) as TextureImporter;
            if (nrmImporter != null)
            {
                nrmImporter.textureType = TextureImporterType.NormalMap;
                nrmImporter.wrapMode = TextureWrapMode.Repeat;
                nrmImporter.filterMode = FilterMode.Point;
                nrmImporter.anisoLevel = 0;
                nrmImporter.maxTextureSize = frames > 1 ? Mathf.NextPowerOfTwo(srcH) : 32;
                nrmImporter.npotScale = TextureImporterNPOTScale.None;
                nrmImporter.textureCompression = TextureImporterCompression.Uncompressed;
                nrmImporter.mipmapEnabled = frames == 1;
                nrmImporter.SaveAndReimport();
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath));
                if (mat.HasProperty("_BumpScale") && mat.GetFloat("_BumpScale") <= 0f) mat.SetFloat("_BumpScale", 1f);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// Grass sides: the dirt below the grass band is drawn from the Dirt texture, turned per
        /// block like all other dirt. Grass_Side_Mask (white = grass band) says where the band is.
        /// </summary>
        static void SetupGrassSideUnder(string side = "Grass_Side")   // (any side so made: snowy grass's too - its {side}_Mask, 2026-11-05)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{side}.mat");
            var dirt = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Dirt.png");
            string maskPath = $"{TexDir}/{side}_Mask.png";
            var maskImporter = AssetImporter.GetAtPath(maskPath) as TextureImporter;
            if (mat == null || dirt == null || maskImporter == null || !mat.HasProperty("_HasUnder")) return;
            maskImporter.sRGBTexture = false;
            maskImporter.wrapMode = TextureWrapMode.Repeat;
            maskImporter.filterMode = FilterMode.Point;
            maskImporter.anisoLevel = 0;
            maskImporter.maxTextureSize = 32;
            maskImporter.textureCompression = TextureImporterCompression.Uncompressed;
            maskImporter.mipmapEnabled = true;
            maskImporter.SaveAndReimport();
            mat.SetTexture("_UnderTex", dirt);
            var dirtNormal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/Dirt_Normal.png");
            if (dirtNormal != null) mat.SetTexture("_UnderBump", dirtNormal);
            mat.SetTexture("_UnderMask", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
            mat.SetFloat("_HasUnder", 1f);
            EditorUtility.SetDirty(mat);
        }

        // a half block and the full block two of it make: each told of the other
        // a block's two laid copies (along x, along z): the same block in every way, its axis turned, hidden from the hotbar, pointing
        // back at it (BlockType.upright) - and it at them (alongX, alongZ). Added to the types, so to the registry's end.
        static void MakeLaid(System.Collections.Generic.List<BlockType> types, string id, string nameX, string nameZ)
        {
            var up = types.Find(t => t.id == id);
            if (up == null) return;
            BlockType Laid(string name, int axis)
            {
                string path = $"{TypeDir}/{name}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(up, t);
                t.name = name;
                t.id = id + (axis == 1 ? "_x" : "_z");
                t.axis = axis;
                t.upright = up;
                t.alongX = null; t.alongZ = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                return t;
            }
            up.axis = 0; up.upright = null;
            up.alongX = Laid(nameX, 1);
            up.alongZ = Laid(nameZ, 2);
            EditorUtility.SetDirty(up);
        }

        // a half block whose two stacked make this full block - told only one way, so the full block (made on its own too, from
        // four planks) breaks into itself, not two halves
        static void LinkHalfInto(System.Collections.Generic.List<BlockType> types, string halfId, string fullId)
        {
            var half = types.Find(t => t.id == halfId);
            var full = types.Find(t => t.id == fullId);
            if (half == null || full == null) return;
            half.fullBlock = full;
            EditorUtility.SetDirty(half);
        }

        // a stair and its seven other ways round (StairShape): [facing + 4 if upside down], facing 0 (its back toward +z, upright)
        // being the stair as made; the others copies of it - turned, hidden from the hotbar, pointing back at it (upright), so
        // breaking one gives the stair. Added to the types, so to the registry's end.
        static void MakeStairs(System.Collections.Generic.List<BlockType> types, string id, string name)
        {
            var up = types.Find(t => t.id == id);
            if (up == null) return;
            up.stair = true; up.stairFacing = 0; up.stairUpsideDown = false; up.upright = null;
            up.alongX = null; up.alongZ = null; up.stairTurns = null;
            var turns = new BlockType[8];
            turns[0] = up;
            for (int v = 1; v < 8; v++)
            {
                string vname = $"{name} {v}";
                string path = $"{TypeDir}/{vname}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(up, t);
                t.name = vname;
                t.id = id + "_" + v;
                t.stairFacing = v & 3;
                t.stairUpsideDown = v >= 4;
                t.upright = up;
                t.stairTurns = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                turns[v] = t;
            }
            up.stairTurns = turns;
            EditorUtility.SetDirty(up);
        }

        // a block with a front's copies (the Crude Furnace, 2026-11-07): [facing + 4 if lit] - facing the way you looked putting it down (0 +z,
        // 1 +x, 2 -z, 3 -x), its front on the face toward you; the lit ones with the glowing mouth, and glowing (a lava glow's light round
        // them - Chunk.UpdateGlowLights). Copies of it - hidden from the hotbar, pointing back at it (upright), so breaking one gives the furnace.
        static void MakeFurnace(System.Collections.Generic.List<BlockType> types, string id, string name, string frontTex, string litTex)
        {
            var up = types.Find(t => t.id == id);
            if (up == null) return;
            // (its own shape since 19:49 - FurnaceShape: a real mouth into a hollow, so no painted front; frontTex and litTex unused)
            up.upright = null; up.alongX = null; up.alongZ = null; up.facingTurns = null;
            up.facing = 0; up.facingLit = false; up.frontMaterial = null; up.frontFace = FrontFace(0); up.glows = false; up.furnace = true;
            var turns = new BlockType[8];
            turns[0] = up;
            for (int v = 1; v < 8; v++)
            {
                string vname = $"{name} {v}";
                string path = $"{TypeDir}/{vname}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(up, t);
                t.name = vname;
                t.id = id + "_" + v;
                t.facing = v & 3;
                t.facingLit = v >= 4;
                t.frontMaterial = null;
                t.furnace = true;
                t.frontFace = FrontFace(v & 3);
                t.glows = t.facingLit;
                t.upright = up;
                t.facingTurns = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                turns[v] = t;
            }
            up.facingTurns = turns;
            EditorUtility.SetDirty(up);
        }
        // the Stone Anvil's copies (2026-11-18): turned the way you looked putting it down (AnvilShape) - facing 0 its length along x. Only
        // four ways (no lit ones): facingTurns is [facing + 4 if lit], so 4 - 7 are 0 - 3 again. Copies hidden from the hotbar, pointing back
        // at it (upright), so breaking one gives the anvil.
        static void MakeAnvil(System.Collections.Generic.List<BlockType> types, string id, string name, bool iron = false)
        {
            var up = types.Find(t => t.id == id);
            if (up == null) return;
            up.upright = null; up.alongX = null; up.alongZ = null; up.facingTurns = null;
            up.facing = 0; up.facingLit = false; up.anvil = true; up.ironAnvil = iron;   // (the Rot Iron Anvil's shape its own - 2026-11-19)
            var turns = new BlockType[8];
            turns[0] = up;
            for (int v = 1; v < 4; v++)
            {
                string vname = $"{name} {v}";
                string path = $"{TypeDir}/{vname}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(up, t);
                t.name = vname;
                t.id = id + "_" + v;
                t.facing = v;
                t.facingLit = false;
                t.anvil = true;
                t.upright = up;
                t.facingTurns = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                turns[v] = t;
            }
            for (int v = 4; v < 8; v++) turns[v] = turns[v - 4];
            up.facingTurns = turns;
            EditorUtility.SetDirty(up);
        }
        // a crude door's sixteen halves (2026-11-27, user: "Lets make doors"; DoorShape): [facing + 4 if open + 8 if the top] - facing the way you looked
        // putting it down (0 +z, 1 +x, 2 -z, 3 -x), shut across its cell's near side or swung open along its hinge side. Copy 0 is the door as made (the
        // shut bottom half, the one offered), copy 8 its top (its own block, in the top half's texture); the others copies of those - hidden, pointing
        // back at the door (upright), so breaking either half gives the door. Open, a half isn't solid. Added to the types, so to the registry's end.
        static void MakeDoor(System.Collections.Generic.List<BlockType> types, string id, string topId, string name)
        {
            var up = types.Find(t => t.id == id);
            var top = types.Find(t => t.id == topId);
            if (up == null || top == null) return;
            foreach (var b in new[] { up, top })
            {
                b.upright = null; b.alongX = null; b.alongZ = null; b.facingTurns = null; b.stairTurns = null; b.doorTurns = null;
                b.door = true; b.doorOpen = false; b.facing = 0; b.isSolid = true; b.randomRotation = false;
            }
            up.doorTop = false;
            top.doorTop = true; top.upright = up; top.hideFromHotbar = true;
            var turns = new BlockType[16];
            turns[0] = up; turns[8] = top;
            for (int v = 1; v < 16; v++)
            {
                if (v == 8) continue;
                bool isTop = v >= 8;
                string vname = $"{name} {v}";
                string path = $"{TypeDir}/{vname}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(isTop ? top : up, t);
                t.name = vname;
                t.id = id + "_" + v;
                t.door = true;
                t.facing = v & 3;
                t.doorOpen = (v & 4) != 0;
                t.doorTop = isTop;
                t.isSolid = !t.doorOpen;   // (open: walked through)
                t.randomRotation = false;
                t.upright = up;
                t.doorTurns = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                turns[v] = t;
            }
            up.doorTurns = turns;
            EditorUtility.SetDirty(up); EditorUtility.SetDirty(top);
        }
        // (the face toward you, looking the way `facing` says: 0 +z - its front -z (5); 1 +x - -x (1); 2 -z - +z (4); 3 -x - +x (0))
        static int FrontFace(int facing) => facing == 0 ? 5 : facing == 1 ? 1 : facing == 2 ? 4 : 0;

        // a half block's copies in its other spots (HalfShape): [1] the top, [2 - 5] upright in the +z, +x, -z, -x half; [0] being
        // the half as made (the bottom). Copies of it - hidden from the hotbar, pointing back at it (upright), so breaking one gives
        // the half. Added to the types, so to the registry's end.
        static void MakeHalves(System.Collections.Generic.List<BlockType> types, string id, string name)
        {
            var up = types.Find(t => t.id == id);
            if (up == null) return;
            up.halfSpot = 0; up.upright = null; up.halfTurns = null;
            string[] spotName = { null, "Top", "Upright North", "Upright East", "Upright South", "Upright West" };
            var turns = new BlockType[6];
            turns[0] = up;
            for (int v = 1; v < 6; v++)
            {
                string vname = $"{name} {spotName[v]}";
                string path = $"{TypeDir}/{vname}.asset";
                var t = AssetDatabase.LoadAssetAtPath<BlockType>(path);
                if (t == null) { t = ScriptableObject.CreateInstance<BlockType>(); AssetDatabase.CreateAsset(t, path); }
                EditorUtility.CopySerialized(up, t);
                t.name = vname;
                t.id = id + "_" + v;
                t.halfSpot = v;
                t.upright = up;
                t.halfTurns = null;
                t.hideFromHotbar = true;
                EditorUtility.SetDirty(t);
                types.Add(t);
                turns[v] = t;
            }
            up.halfTurns = turns;
            EditorUtility.SetDirty(up);
        }

        static void LinkHalves(System.Collections.Generic.List<BlockType> types, string halfId, string fullId)
        {
            var half = types.Find(t => t.id == halfId);
            var full = types.Find(t => t.id == fullId);
            if (half == null || full == null) return;
            half.fullBlock = full; full.halfBlock = half;
            EditorUtility.SetDirty(half); EditorUtility.SetDirty(full);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
