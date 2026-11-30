using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// How long tools and weapons last (2026-10-26 15:44, user: "let's first start with durability - each part brings a third of
    /// the durability for the weapon/tool, and each item has different durability that is added up for the creation"). Every
    /// material has its own worth (Part); a tool made on the grid lasts the sum of what went into it - the Flint Axe a Medium Stick
    /// (40) + a Large Flint (50) + a Short Rope (30) = 120 - kept on the stack as its life (ItemStack.life, 0 = this kind's usual)
    /// and how much of it is worn away (ItemStack.wear). One total, one bar. Worn out it falls apart (Inventory.WearHeld): the
    /// stick breaks, the binding is lost, and the head is left - the axe's Large Flint (the user: "break the stick and lose the
    /// rope and keep the large flint/head object").
    /// What wears it (Claude's choice, the user had none): a chop on wood, 1; a blow that lands on something, 1; a blow stopped by
    /// a guard or a block of the world, 1; your guard taking a blow, 2. A miss costs nothing. Creative wears them too (16:18, user: "make tools wear in creative").
    /// </summary>
    public static class Durability
    {
        /// <summary>What a material brings to whatever's made from it (uses). 0: not a part.</summary>
        public static int Part(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            if (SilkCord.Is(s)) return Part(SilkCord.Plain(s)) * 3 / 2;   // (a cord of spider silk: half again what fiber brings - 2026-11-07 21:26)
            if (SpiderLeg.Is(s)) return Part(SpiderLeg.Plain(s)) * 3 / 2;   // (a spider's leg: chitin, half again a fallen stick - 2026-11-07 21:37)
            // (a stick worn on the grid brings its share less, as a worn rock or flint does - 00:51)
            int sg = StickGridUses(s.kind);
            if (sg > 0 && s.wear > 0) { var fresh = s; fresh.wear = 0; int p = Part(fresh); return Mathf.Max(0, p - p * s.wear / sg); }
            switch (s.kind)
            {
                case ItemKind.SmallStick: return 20;
                case ItemKind.Stick: return 40;
                case ItemKind.LargeStick: return 60;
                case ItemKind.RopeFiber: return 10;
                case ItemKind.ShortString: return 10;   // (2026-10-26: one fiber's worth)
                case ItemKind.String: return 40;        // (2026-10-26: four short strings)
                case ItemKind.LongString: return 60;    // (2026-10-26: four strings)
                case ItemKind.ShortRope: return 30;
                case ItemKind.Rope: return 50;
                case ItemKind.LongRope: return 70;
                case ItemKind.WovenFabric: return 40;
                case ItemKind.CutLog: case ItemKind.CutBirchLog: return 45;
                case ItemKind.CrudeSquare: case ItemKind.CrudeBirchSquare: return 15;   // (2026-10-26: half a plank)
                // (hewn from a board, sounder than a fallen stick: twice what the stick of their length brings, so a tool made with one
                // lasts longer - 2026-10-27, user: "make it so the tools we have can be crafted with the new sticks as well for better
                // durability"; were 10 / 5 / 3)
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return 120;
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return 80;   // (the axe: 80 + 50 + 30 = 160)
                case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick: return 40;     // (the knife: 40 + 35 + 10 = 85)
                // (a bone for a tool's handle, in a stick's place - 2026-10-30, user: "ok make it so we can us bones in tools as well":
                // "using bone for the stick for the flint axe knife shovel". Sounder than a fallen stick, not as sound as a hewn one:
                // the axe 60 + 50 + 30 = 140, the knife 30 + 35 + 10 = 75, the shovel 60 + 30 + 15 = 105)
                case ItemKind.SmallBone: return 30;
                case ItemKind.MediumBone: return 60;
                case ItemKind.CrudePlank: case ItemKind.CrudeBirchPlank: return 30;   // (2026-10-26: a hewn board)   // (2026-10-26: split wood, sounder than a stick)
                case ItemKind.Block:
                    if (s.block == null) return 0;
                    // (less what working on the grid has worn off it - a Large Flint or Large Rock used as a tool, 2026-10-26)
                    // (its share of GridUses worn off it - 20:30)
                    if (s.block.lying == LyingShape.Flint) { int b = s.block.lyingSize == 0 ? 20 : s.block.lyingSize == 1 ? 35 : 50; return Mathf.Max(0, b - b * s.wear / GridUses); }
                    // (a deeper stone's rock a little sounder: Old Stone 15% more, Hollowstone 30% - RockTier, 2026-10-31)
                    if (s.block.lying == LyingShape.Rocks) { int b = s.block.lyingSize == 0 ? 25 : s.block.lyingSize == 1 ? 45 : 70; b += b * RockTier(s.block) * 15 / 100; return Mathf.Max(0, b - b * s.wear / RockGridUses(s.block)); }
                    if (s.block.lying == LyingShape.Scrap) return s.block.lyingSize == 0 ? 20 : s.block.lyingSize == 1 ? 45 : 80;   // (old iron, the pickaxe's head - 2026-10-31: the pickaxe 80 + 40 + 30 = 150, 190 on a crude stick)
                    // (a plate of old iron, beaten flat - sounder than a lump of it: the Iron Scrap Axe 40 + 90 + 30 = 160 (the Flint Axe 120), the Iron
                    // Scrap Shovel 40 + 60 + 30 = 130 (the Wooden Shovel 85) - 2026-11-12 18:06)
                    if (s.block.lying == LyingShape.ScrapPlate) return s.block.lyingSize == 0 ? 60 : s.block.lyingSize == 1 ? 90 : 120;
                    // (a blade of old iron, still sharp along one edge - the Iron Scrap Sword's, a Large one: 40 + 130 + 30 = 200 on a fallen stick - 2026-11-27)
                    if (s.block.lying == LyingShape.ScrapBlade) return s.block.lyingSize == 0 ? 50 : s.block.lyingSize == 1 ? 90 : 130;
                    return 0;
                default: return 0;
            }
        }

        /// <summary>Does this kind wear (and so carry a life and a bar)?</summary>
        public static bool Wears(ItemKind k) => k == ItemKind.LargeBone || k == ItemKind.FlintAxe || k == ItemKind.StoneHammer || k == ItemKind.WoodenTongs || k == ItemKind.ScrapPickaxe || k == ItemKind.ScrapAxe || k == ItemKind.ScrapShovel || k == ItemKind.ScrapSword || k == ItemKind.FlintKnife || k == ItemKind.Shovel || ShieldModel.Is(k) || CrudeCloth.Is(k) || CrudePlate.Is(k) || k == ItemKind.BurningPlank || k == ItemKind.PutOutPlank;   // (the burning plank: 1 a torch lit, 2026-10-27 23:56)

        /// <summary>How long a Burning Plank burns, lit, in all - its life, in seconds of burning (2026-10-28 01:04, user: "lets have the
        /// burning plank loose durability over time while lit and not from lighting things"; Claude's choice of 3 minutes). Put out,
        /// it keeps what's left.</summary>
        public const int BurnSeconds = 180;

        // ---- the Rot Iron Chisel (2026-11-18 21:26, user: "Ok let give the chisel durability"): worn by each blow it takes from the Stone Hammer
        // cutting stone (BlockInteractor - the chisel in the left hand) and each anvil carved (Inventory). Its wear is counted in ItemStack.uses,
        // not wear - a rot iron piece's wear is its heat (CarriedHeat) - so it isn't one of Wears' tools; it shows its bar all the same.

        /// <summary>How many blows a Rot Iron Chisel takes before it breaks.</summary>
        public const int ChiselLife = 120;
        /// <summary>The chisel worn by n: what's left of it - nothing once it's worn through (broke true).</summary>
        public static ItemStack WearChisel(ItemStack s, int n, out bool broke)
        {
            broke = false;
            if (s.IsEmpty || s.kind != ItemKind.RotIronChisel || n <= 0) return s;
            int u = s.uses + n;
            if (u >= ChiselLife) { broke = true; return default; }
            s.uses = (byte)u;
            return s;
        }

        /// <summary>A kind's usual life, for one given without being made (creative's catalogue, an old save): the axe made of its
        /// usual parts; the Rusted Blade, found, 200.</summary>
        public static int Usual(ItemKind k) => CrudeCloth.Is(k) ? CrudeCloth.Usual(k) /* (the crude fiber cloth: blows taken - 2026-11-12) */ : CrudePlate.Is(k) ? CrudePlate.Usual(k) /* (the crude wooden plate armour: blows taken - 2026-11-14 01:12) */ : k == ItemKind.LargeBone ? BoneClubLife : k == ItemKind.WoodenTongs ? 40 + 40 + 30 /* (the Wooden Tongs: their two sticks and rope - 2026-11-17 22:16) */ : k == ItemKind.StoneHammer ? 40 + 70 + 30 /* (the Stone Hammer: its stick, Large Rock and rope - 2026-11-17 19:17) */ : k == ItemKind.FlintAxe ? 40 + 50 + 30 : k == ItemKind.ScrapPickaxe ? 80 + 40 + 30 : k == ItemKind.ScrapAxe ? 40 + 90 + 30 : k == ItemKind.ScrapShovel ? 40 + 60 + 30 : k == ItemKind.ScrapSword ? 40 + 130 + 30 /* (the Iron Scrap Sword - 2026-11-27) */ : k == ItemKind.FlintKnife ? 20 + 35 + 10 : k == ItemKind.Shovel ? 40 + 30 + 15 : k == ItemKind.CrudeShield ? 30 + 30 + 15 : k == ItemKind.SmallCrudeShield ? 30 + 15 : k == ItemKind.LargeCrudeShield ? 30 + 30 + 30 + 15 : k == ItemKind.BurningPlank || k == ItemKind.PutOutPlank ? BurnSeconds : 0;

        /// <summary>Does this one wear - its kind, or a sharpened stick's point (2026-10-29)?</summary>
        public static bool WearsStack(ItemStack s) => !s.IsEmpty && (Wears(s.kind) || SharpStick.Is(s));
        /// <summary>This one's usual life: its kind's, or a sharpened stick's point's (SharpStick.PointLife).</summary>
        public static int UsualOf(ItemStack s) => SharpStick.Is(s) ? SharpStick.PointLife(s.kind) : Usual(s.kind);
        /// <summary>A Large Bone swung as a club (2026-10-29 17:59: bones): its life in uses. Worn out it cracks - a Medium Bone is left.</summary>
        public const int BoneClubLife = 70;
        /// <summary>How long this one lasts in all.</summary>
        public static int Life(ItemStack s) => s.IsEmpty || !WearsStack(s) ? 0 : s.life > 0 ? s.life : UsualOf(s);
        /// <summary>How much it has left.</summary>
        public static int Left(ItemStack s) => Mathf.Max(0, Life(s) - s.wear);
        /// <summary>Left over life, 0..1 (1 for things that don't wear).</summary>
        public static float Fraction(ItemStack s) { int l = Life(s); return l <= 0 ? 1f : Mathf.Clamp01(Left(s) / (float)l); }

        // ---- heads (2026-10-26 16:42, user: "make large flints / all head items remember the amount of times they have been a tool
        // and do a durability bar for them"; chose: count the times used as a head, and used up "it just smashes into 3 small
        // flint"): a head carries how many tools it has been the head of (ItemStack.uses) - the flint across the grid into the tool
        // (the tool keeps its head's count), and back out, one more, when the tool falls apart. HeadTimes in all: the last time
        // the tool falls apart the head smashes into 3 Small Flints instead. Its bar shows the times it has left.

        /// <summary>How many tools a head can be the head of.</summary>
        public const int HeadTimes = 3;
        /// <summary>Is this a head - something a tool is made round (the Large Flint, the axe's)?</summary>
        public static bool IsHead(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.Block && s.block != null && s.block.lying == LyingShape.Flint && s.block.lyingSize >= 1;   // (the Large Flint - the axe's - and since 2026-10-26 19:07 the Medium Flint, the knife's)
        /// <summary>Does it show a bar: a tool once it's been used, a head once it's been in a tool, a Large Flint or Large Rock once
        /// it's been worked with on the grid.</summary>
        /// <summary>A head's (or a tool's head's) times as a tool's head: the low bits of ItemStack.uses.</summary>
        public static int Times(ItemStack s) => s.uses & 0x03;   // (0 - 3: HeadTimes is 3 - bit 2 is a birch-bark handle's, BirchBark, since 2026-11-28)
        /// <summary>What a made tool's handle is (2026-10-27, user: "lets represent that on the model as well so we can tell
        /// visualy"): 0 a stick, 1 a crude stick, 2 a crude birch stick, 3 a bone (2026-10-30: BoneHandle) - kept in ItemStack.uses above the head's times (bits 4 - 5),
        /// so it's saved as they are, with no new save version. Its pictures, dropped and held looks show it.</summary>
        public static int Handle(ItemStack s) => Handled(s.kind) ? (s.uses >> 4) & 3 : 0;
        /// <summary>The things a stick's wood shows on: the tools and the torches (Handle).</summary>
        public static bool Handled(ItemKind k) => (k == ItemKind.FlintAxe || k == ItemKind.StoneHammer || k == ItemKind.WoodenTongs || k == ItemKind.ScrapPickaxe || k == ItemKind.ScrapAxe || k == ItemKind.ScrapShovel || k == ItemKind.ScrapSword || k == ItemKind.FlintKnife || k == ItemKind.Shovel
            || k == ItemKind.Torch || k == ItemKind.PutOutTorch || k == ItemKind.UnlitTorch || k == ItemKind.BurntTorch);   // (and a torch's stick, the same bits - 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to")
        /// <summary>A Wooden Shovel's blade was a Crude Birch Plank Square (ItemStack.uses bit 6, 2026-10-27): what it leaves.</summary>
        public const int BirchBlade = 0x40;
        /// <summary>A Wooden Shovel whose blade is a birch square (BirchBlade) - it shows on the model (2026-10-27 01:09, user: "lets make
        /// it so it reflect witch wood type u used for the head").</summary>
        public static bool BirchBladed(ItemStack s) => s.kind == ItemKind.Shovel && (s.uses & BirchBlade) != 0;
        /// <summary>Which look a made tool has (its handle's wood, and a shovel's blade's): what its dropped and held looks are kept by.</summary>
        /// <summary>Its look's id: what tells its dropped and held looks apart - and hot metal's heat (FoodState.HeatLevel × 100000, 2026-11-21: it
        /// glows, fading as it cools - RotOverlay.Hot), so its look is made again as it cools.</summary>
        public static int LookOf(ItemStack s) => LookBase(s) + FoodState.GlowStep(s) * 100000;   // (in eighths of a level since 2026-11-22 - smooth)
        static int LookBase(ItemStack s) => SilkCord.Is(s) ? SilkCord.LookId : CrucibleModel.Is(s.kind) ? CrucibleModel.LookId(s) : IngotMoldModel.Is(s.kind) ? IngotMoldModel.LookId(s) :   /* (the ingot mold - 2026-11-11 01:49) */   /* (the crucible unfired, fired, with metal in it - 2026-11-08 18:43) */ s.kind == ItemKind.Charcoal ? 940 + PitWork.CharcoalSize(s) :   /* (charcoal's sizes looked apart - 2026-11-08 16:06) */ s.kind == ItemKind.SpiderChitin ? 930 + SpiderChitinModel.Stage(s) :   /* (a chitin plate, half or square - 2026-11-07 22:00) */ SpiderLeg.Is(s) ? SpiderLeg.LookBase + (Skewer.Loaded(s) ? Skewer.LookId(s) : SharpStick.Is(s) ? SharpStick.LookId : 0) : Skewer.Loaded(s) ? Skewer.LookId(s) + (BirchStick(s) ? 7 : 0) : SharpStick.Is(s) ? SharpStick.LookId + (BirchStick(s) ? SharpStick.BirchLook : 0) : s.kind == ItemKind.Campfire ? 100 + (s.uses & 63) : s.kind == ItemKind.SpitRoaster || s.kind == ItemKind.SmokerStick ? 300 + (s.uses & 63) :   /* (a rig: its sticks - 2026-11-02 20:36) */ BeastItems.IsMeatCut(s.kind) || s.kind == ItemKind.Animal || s.kind == ItemKind.Egg || s.kind == ItemKind.Fat ? 200 + s.uses + (FoodState.Kept(s) ? FoodState.Stage(s) * 1000 + (FoodState.Frozen(s) ? 5000 : 0) : 0) :   /* (stale and rotten looked apart - 2026-10-30 03:44, RotOverlay) */ Handle(s) + (BirchBladed(s) ? 4 : 0) + (SilkLashing.Is(s) ? 8 : 0) + (SpiderHandle.Is(s) ? 16 : 0) + ((s.uses & BirchBark) != 0 && (Handled(s.kind) || BirchStick(s)) ? 32 : 0);   /* (birch bark - a fallen birch stick, or a tool or torch made with one: 2026-11-28) */   /* (lashed with silk, looked apart - 2026-11-13) */   // (a Campfire: which sticks it's made of - 2026-10-28 18:39)
        /// <summary>A tool's handle that's a bone (Handle 3): a Medium Bone for the axe's and the shovel's, a Small Bone for the knife's
        /// (2026-10-30, user: "ok make it so we can us bones in tools as well").</summary>
        public const int BoneHandle = 3;
        /// <summary>The handle a stick (or a bone) makes (Handle): a crude stick 1, a crude birch stick 2, a bone 3, any other 0.</summary>
        /// <summary>Birch sticks (2026-11-28, user: "Lets ad a regular birtch stick set"; chose: found near birch pines, and what's made of them
        /// shows the birch bark): a fallen Small, Medium or Large Stick picked up under a birch pine has this bit in ItemStack.uses (spider legs use
        /// bit 0, the sharpened mark bit 7); a tool or torch made with one keeps it beside its Handle 0 (bits 4 - 5) - HandleLook 4.</summary>
        public const int BirchBark = 0x04;
        public static bool IsFallenStickKind(ItemKind k) => k == ItemKind.SmallStick || k == ItemKind.Stick || k == ItemKind.LargeStick;
        /// <summary>A fallen birch stick (not a spider's leg).</summary>
        public static bool BirchStick(ItemStack s) => !s.IsEmpty && IsFallenStickKind(s.kind) && (s.uses & BirchBark) != 0 && !SpiderLeg.Is(s);
        /// <summary>The bit a tool or torch made with this stick keeps (BirchBark for a birch stick, else 0).</summary>
        public static int BirchOf(ItemStack stick) => BirchStick(stick) ? BirchBark : 0;
        /// <summary>A stick of this kind with the birch bark of another (for its look).</summary>
        public static ItemStack BarkLike(ItemKind k, ItemStack from) { var s = ItemStack.Of(k, 1); s.uses = (byte)(from.uses & BirchBark); return s; }
        /// <summary>Which pictures and looks a tool or torch takes: its Handle, or 4 for a fallen birch stick's bark.</summary>
        public static int HandleLook(ItemStack s) { int h = Handle(s); return h == 0 && Handled(s.kind) && (s.uses & BirchBark) != 0 ? 4 : h; }
        /// <summary>The uses bits of a handle look (HandleLook): 4 the birch bark bit, else the handle in bits 4 - 5.</summary>
        public static int HandleUses(int look) => look == 4 ? BirchBark : (look & 3) << 4;
        public static int HandleOf(ItemKind stick) =>
            stick == ItemKind.CrudeMediumStick || stick == ItemKind.CrudeShortStick ? 1 : stick == ItemKind.CrudeBirchMediumStick || stick == ItemKind.CrudeBirchShortStick ? 2
            : stick == ItemKind.MediumBone || stick == ItemKind.SmallBone ? BoneHandle : 0;

        public static bool ShowsBar(ItemStack s) => !s.IsEmpty && (s.kind == ItemKind.RotIronChisel ? s.uses > 0 : Sewing.IsKit(s.kind) ? s.wear > 0 : Wears(s.kind) ? s.wear > 0 : (IsHead(s) && Times(s) > 0) || (GridLife(s) > 0 && s.wear > 0));
        /// <summary>The bar's fill, 0..1: a tool's life left; a head's times left; a grid tool's (a Large Flint, a Large Rock) life
        /// left - for the flint, whichever is less.</summary>
        public static float BarFraction(ItemStack s)
        {
            if (s.kind == ItemKind.RotIronChisel) return Mathf.Clamp01((ChiselLife - s.uses) / (float)ChiselLife);   // (the chisel: its own count - ChiselLife)
            if (Sewing.IsKit(s.kind)) return Mathf.Clamp01((Sewing.NeedleLife(s) - s.wear) / (float)Sewing.NeedleLife(s));   // (a Sewing Kit: its needle's wear - 2026-11-18 21:38)
            float f = 1f;
            if (IsHead(s)) f = Mathf.Clamp01((HeadTimes - Times(s)) / (float)HeadTimes);
            int g = GridLife(s);
            if (g > 0) f = Mathf.Min(f, Mathf.Clamp01((g - s.wear) / (float)g));
            return WearsStack(s) ? Fraction(s) : f;
        }

        // ---- the Large Flint and the Large Rock worked with on the making grid (2026-10-26 20:25, user: "let's make large flints and
        // large rocks take durability damage when used in crafting"): each time one is kept on the grid while something is made with
        // it - the rock knapping a flint or breaking a rock, the flint cutting rope - it's worn by one use (ItemStack.wear counts
        // them). Both last GridUses (20:30, user: "let's make them both last 16 times"; was 10 for the flint, 14 for the rock), and a
        // worn one brings that share less to a tool made from it (Part). Worn out it breaks: the flint into 3 Small Flints, the
        // rock into 2 Medium Rocks.

        /// <summary>How many uses on the grid a Large Flint or Large Rock lasts.</summary>
        public const int GridUses = 16;
        /// <summary>How deep a rock's stone is (2026-10-31 03:09, user: "there just like rocks only slightly better as they go down so give them
        /// the same crafting recipes"): 0 the grey rocks, 1 Old Stone's, 2 Hollowstone's. Every rock recipe takes any of them (Inventory:
        /// by shape and size), and what's broken from one is of its own stone (Inventory.LyingLike); the deeper ones last longer
        /// worked on the grid (RockGridUses) and bring a little more to what's made from them (Part).</summary>
        /// (Sandstone's rocks -1, softer than the grey: 12 uses, 15% less - 2026-11-29 18:13, user: "Lets make sand stone rock set"; chose softer than grey.)
        public static int RockTier(BlockType b) { string f = ItemIconArt.RockFamily(b); return f == "hollow" ? 2 : f == "old" ? 1 : f == "sand" ? -1 : 0; }
        /// <summary>A rock's uses on the grid: GridUses (16) for the grey, 4 more a stone deeper - Old Stone 20, Hollowstone 24; Sandstone 12.</summary>
        public static int RockGridUses(BlockType b) => GridUses + 4 * RockTier(b);
        /// <summary>How much one use on the grid wears it.</summary>
        public const int GridWear = 1;
        /// <summary>Its life as a tool on the grid, in uses: GridUses for a Large Flint or Large Rock; 0 for anything else.</summary>
        public static int GridLife(ItemStack s)
        {
            int st = StickGridUses(s.IsEmpty ? ItemKind.Empty : s.kind);
            if (st > 0) return st;
            if (s.IsEmpty || s.kind != ItemKind.Block || s.block == null || s.block.lyingSize != 2) return 0;
            return s.block.lying == LyingShape.Flint ? GridUses : s.block.lying == LyingShape.Rocks ? RockGridUses(s.block) : 0;
        }
        /// <summary>A stick spun against a plank to make a Burning Plank, and kept (2026-10-28 00:51, user: "the burning plank recipe uses a
        /// stick and gives it back so it should take durability damage"): worn by GridWear each time; worn out it breaks to nothing. A
        /// fallen stick lasts small 3, medium 4, large 5; a crude stick, hewn and sounder, twice that (short 6, medium 8, long 10). 0 for
        /// anything else.</summary>
        public static int StickGridUses(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.SmallStick: return 3;
                case ItemKind.Stick: return 4;
                case ItemKind.LargeStick: return 5;
                case ItemKind.CrudeShortStick: case ItemKind.CrudeBirchShortStick: return 6;
                case ItemKind.CrudeMediumStick: case ItemKind.CrudeBirchMediumStick: return 8;
                case ItemKind.CrudeStick: case ItemKind.CrudeBirchStick: return 10;
                default: return 0;
            }
        }

        /// <summary>What one worn out on the grid breaks into: the flint 3 Small Flints, the rock 2 Medium Rocks.</summary>
        public static ItemStack GridBroken(ItemStack s)
        {
            if (GridLife(s) <= 0 || s.kind != ItemKind.Block) return default;   // (a stick: nothing)
            bool flint = s.block.lying == LyingShape.Flint;
            var w = BlockWorld.Instance;
            string fam = ItemIconArt.RockFamily(s.block);   // (a deep stone's rock breaks into rocks of its own stone - 2026-10-31)
            var b = w != null && w.registry != null ? (w.registry.blocks.Find(x => x != null && x.lying == s.block.lying && x.lyingSize == (flint ? 0 : 1) && ItemIconArt.RockFamily(x) == fam)
                ?? w.registry.blocks.Find(x => x != null && x.lying == s.block.lying && x.lyingSize == (flint ? 0 : 1))) : null;
            return b != null ? ItemStack.OfBlock(b, flint ? 3 : 2) : default;
        }

        /// <summary>What's left of it when it falls apart: its head, one more time used - or, its last time, smashed: the axe's
        /// Large Flint to 3 Small Flints, the knife's Medium Flint to 2. The blade leaves nothing.</summary>
        /// <summary>Has it been used - worn at all (a tool, or a rock or flint worked on the grid), or a flint head off a broken tool? Such
        /// a thing doesn't stack: one to a slot, and never joined to another (2026-10-28 00:49, user: "lets make it so we cant stack items
        /// with durability used on them").</summary>
        public static bool Used(ItemStack s) => !s.IsEmpty && ((s.wear > 0 && !FoodState.Kept(s)) || (IsHead(s) && Times(s) > 0));   // (food's wear is its temperature, not use - FoodState.Temp, 2026-11-07)

        public static ItemStack Remains(ItemStack s)
        {
            if (s.IsEmpty) return default;
            // a sharpened stick (2026-10-29): its point worn down, it's a plain stick again - fresh, as it was before it was whittled
            if (SharpStick.Is(s)) return SharpStick.Blunted(s);
            if (s.kind == ItemKind.LargeBone) return ItemStack.Of(ItemKind.MediumBone, 1);   // (a bone club cracked: what's left of it)
            // the Wooden Shovel (2026-10-27): the stick breaks, the rope is lost, the blade - its crude plank square - is left
            if (s.kind == ItemKind.CrudeShield) return ItemStack.Of(ItemKind.CrudeSquare, 1);   // (the Crude Shield broken through: the rope gone, one of its squares left - 2026-11-11)
            if (s.kind == ItemKind.LargeCrudeShield) return ItemStack.Of(ItemKind.CrudeSquare, 2);   // (the large one: two of its three left; the small one, nothing - (2026-11-12, user: "Lets make 3 shield sizes current being madium" - chose trade-offs))
            if (s.kind == ItemKind.Shovel) return ItemStack.Of((s.uses & BirchBlade) != 0 ? ItemKind.CrudeBirchSquare : ItemKind.CrudeSquare, 1);
            // the Scrap Metal Pickaxe worn out (2026-10-31): the stick breaks, the rope frays away, and what's left of its head is a Medium Scrap Metal
            if (s.kind == ItemKind.ScrapPickaxe) { var w = BlockWorld.Instance; var ms = w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Scrap && b.lyingSize == 1) : null; return ms != null ? ItemStack.OfBlock(ms, 1) : default; }
            // the Iron Scrap Axe and Shovel worn out (2026-11-12): the stick breaks, the rope frays away, and what's left of the head is worn down a size -
            // the axe's medium plate a Small Iron Scrap Plate, the shovel's small plate a Small Iron Scrap Metal
            if (s.kind == ItemKind.ScrapAxe || s.kind == ItemKind.ScrapShovel)
            {
                var w = BlockWorld.Instance;
                // (worn down a size still since 2026-11-24 00:57, user: "lets also change some recipes the Iron Scrap Axe uses a large and the shovel variant uses a medium", its head bigger: the axe's Large plate a Medium Iron Scrap Plate, the shovel's Medium a Small one)
                var left = w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.ScrapPlate && b.lyingSize == (s.kind == ItemKind.ScrapAxe ? 1 : 0)) : null;
                return left != null ? ItemStack.OfBlock(left, 1) : default;
            }
            // the Iron Scrap Sword worn out (2026-11-27): the stick breaks, the rope frays away, and its blade is worn down to a Medium Iron Scrap Blade
            if (s.kind == ItemKind.ScrapSword)
            {
                var w = BlockWorld.Instance;
                var left = w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.ScrapBlade && b.lyingSize == 1) : null;
                return left != null ? ItemStack.OfBlock(left, 1) : default;
            }
            // the Stone Hammer worn out (2026-11-17 19:17): the stick breaks, the rope frays away, and its head - a Large Rock - is left
            // the Wooden Tongs worn out (2026-11-17 22:16): charred through, the rope burnt away - nothing left
            if (s.kind == ItemKind.WoodenTongs) return default;
            if (s.kind == ItemKind.StoneHammer)
            {
                var w = BlockWorld.Instance;
                var rock = w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Rocks && b.lyingSize == 2 && ItemIconArt.RockFamily(b) == "") : null;
                return rock != null ? ItemStack.OfBlock(rock, 1) : default;
            }
            if (s.kind == ItemKind.FlintAxe || s.kind == ItemKind.FlintKnife)
            {
                bool knife = s.kind == ItemKind.FlintKnife;
                int times = Times(s) + 1;   // (not the handle's bits)
                var flint = Flint(times >= HeadTimes ? 0 : knife ? 1 : 2);
                if (flint == null) return default;
                if (times >= HeadTimes) return ItemStack.OfBlock(flint, knife ? 2 : 3);   // (worn through: smashed)
                var head = ItemStack.OfBlock(flint, 1);
                head.uses = (byte)times;
                return head;
            }
            return default;
        }
        static BlockType Flint(int size)
        {
            var w = BlockWorld.Instance;
            return w != null && w.registry != null ? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Flint && b.lyingSize == size) : null;
        }

        /// <summary>A crack as it gives (the chop's knock, low).</summary>
        public static void Snap(Vector3 at) => ChopSound.Play(at, 0.55f);
    }
}
