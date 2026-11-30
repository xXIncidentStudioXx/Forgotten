using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Placed Clay Crucibles (2026-11-08 20:30, user: "Lets have it so u can place them on the ground and give them a 3x3 invintory"; chose:
    /// metal only, opened and picked up like the crude box). Right Mouse on the top of a block with a fired Clay Crucible in hand sets it
    /// down there (BlockInteractor); a click opens the pack with its 3 x 3 on the top tablet (Inventory.OpenCrucible) - only metal goes in:
    /// scrap of any shape and size, crude metal; a big thing over its shape, as in the box (BoxStore.Foot, three wide). Holding Right Mouse
    /// on it with an empty hand picks it up, what's in it still in it (the crucible's ItemStack.inside - so it doesn't stack, and its name
    /// counts the metal). It falls over - what's in it with it, in the crucible - if the block under it goes. What's in it melting is for
    /// later ("I depends on the amount and type of metel and we will sort that out later"). Kept with the world in WorldSave.tables as an
    /// entry of a single place, the crucible with what's in it (no new save version - TableStore.Begin hands them here, TableStore.Keep
    /// asks for them). Made by BlockInteractor, with the stakes.
    /// Clay Ingot Molds set down are kept here too (2026-11-11 01:49, user: "lets make clay molds for ingots"; chose: set down on the ground, ready
    /// for pouring when melting comes): set down, picked up and fallen over the same way, saved the same way - but with no page (IsMold), their
    /// hit box round their own low slab.
    /// Since 2026-11-17 17:17 (user: "lets make the ingot mold take up 1/4 of a block so 4 could be put down in 1 and the plate taking up 1 block and
    /// the stick taking up 1/2 a blok"; chose: mixed by quarters) molds are kept apart from the crucibles, by the quarters of a block's top they
    /// sit on: an ingot or chisel mold on one (the one aimed at, else the nearest free), a stick mold on two side by side, lying the way you face, a
    /// plate mold on all four - so up to four in one block, mixed. Each is aimed at, outlined and picked up by itself. Kept with the world as one
    /// table entry for the block, its molds (where each sits in its uses' low bits, cleared when it's picked up); an old one, a single mold with
    /// none, sits where its kind first fits.
    /// Since 2026-11-17 22:26 (user: "ok let make it so crucibals are placibale like the ingot mold so 4 to a block and make it so they can be heated
    /// up and melt the metel in it and can then be pord in to mold"; chose: heated inside the Crude Furnace, poured from one held with tongs in the
    /// left hand by right-clicking a mold) a crucible takes a quarter of a block too, kept in the same per-block list as the molds - up to four in a
    /// block, mixed with molds - each with its own 3 x 3 (its ItemStack.inside), aimed at and opened by itself. Its metal: Units (Crude Metal Bar 1,
    /// scrap by size - small 1, medium 2, large 3 - the small pieces loaded on the grid 1 each). Worked in the Crude Furnace's fire it melts (PitWork):
    /// Molten - life the units, as hot as can be (FoodState temperature in wear) - and while it stays Scorching it pours: right-click a fired empty
    /// mold with it in hand and Wooden Tongs in the left - the mold takes Cost units (its quarters: ingot and chisel 1, stick 2, plate 4) and is
    /// cast; cooled below Scorching first, the metal sets in it as Crude Metal Bars (Settle). A cast mold picked up gives up its casting - a Rot Iron
    /// Ingot, Plate, Stick or Chisel - hot as long since the pour as it's had to cool (a step every FoodState.TempStepEvery), the mold left empty.
    /// </summary>
    public class Crucibles : MonoBehaviour
    {
        // what can be set down: a crucible or a mold, fired or not (the unfired too since 2026-11-17 18:44, user: "lets make it so u can place the
        // un cooked versions to") - an unfired crucible has no page to open, as a mold hasn't
        public static bool IsMoldKind(ItemKind k) => k == ItemKind.IngotMold || k == ItemKind.UnfiredIngotMold;
        public static bool IsCrucibleKind(ItemKind k) => k == ItemKind.ClayCrucible || k == ItemKind.UnfiredCrucible;
        /// <summary>Can this be set down on a block?</summary>
        public static bool CanSetDown(ItemKind k) => IsMoldKind(k) || IsCrucibleKind(k);

        // ---- melting and pouring (2026-11-17 22:26)
        /// <summary>Units of metal an ingot is (2026-11-17 23:58, user: "Ok lets define how much scrap iron is worth to make a rot ingot"; chose:
        /// 1 large scrap = 1 ingot, a Crude Metal Bar a full ingot's worth): a large scrap's three - a medium two thirds of an ingot, a small one third.</summary>
        /// <summary>Metal is kept in eighths of a worth point (2026-11-18 18:09, user: "Lets allow for decimals"): so a piece can be worth 2.25 or 4.5 -
        /// a worth point Scale units, a full ingot (9) PerIngot.</summary>
        public const int Scale = 8;
        public const int PerIngot = 9 * Scale;   // (each piece's worth 1 - 9, 9 a full ingot - 2026-11-18 00:03, user: "Lets keep it symple and give each a worth 1-9 9 being a full ingot"; 3 a large scrap's from 23:58)
        /// <summary>Each scrap piece's worth, [shape: 0 the pickaxe-head pieces, 1 plates, 2 blades][size: small, medium, large] - adding up as they
        /// break apart with a rock (00:07, user: "They should add up so its not funky"): a pick head beaten into 2 halves, a half into 2 tips (2, 4, 8);
        /// a large plate into 4 medium, a medium into 2 small (1, 2, 8); a large blade into 3 medium, a medium into 3 small (1, 3, 9). Nine to an
        /// ingot. (00:03 - 00:07 by the metal in their models: 3 5 9, 4 9 9, 4 8 9.)</summary>
        // (in eighths since 18:09 - decimals: a pick head and a large plate a full 9 now, adding up as they break: the pick 2.25, 4.5, 9; the plate 1.125,
        //  2.25, 9; the blade 1, 3, 9 - 2 4 8, 1 2 8, 1 3 9 whole points till then)
        // (a large piece worth more than an ingot since 18:17, user: "Lets allow large pieces of scrap to be worth mir than 9" - by the metal in its model
        //  against the pick head's (Claude's count: plate 2.27, blade 2.08 of it): the large plate 20 (medium 5, small 2.5), the large blade 18 (medium 6,
        //  small 2); the pick head still 9 - each still adding up as it breaks)
        static readonly int[,] ScrapWorth = { { 18, 36, 72 }, { 20, 40, 80 }, { 16, 48, 144 } };   // (the large plate two medium ones' worth, 80, since (2026-11-24 00:53, user: "lets make the Large Iron Scrap Plate break in to 2 Medium Iron Scrap Plate and have it model reflect that and have it break down in to 4 Small Iron Scrap Plate"); 160 till then)
        /// <summary>A small piece loaded into a crucible on the grid (CrucibleModel.Pieces - which piece isn't kept): the least a small piece is.</summary>
        public const int LoadedPieceWorth = 1 * Scale;
        /// <summary>A scrap piece's worth, one of it (0 if it isn't scrap).</summary>
        public static int ScrapWorthOf(BlockType b)
        {
            if (b == null || !LyingModels.IsScrap(b.lying)) return 0;
            int shape = b.lying == LyingShape.ScrapPlate ? 1 : b.lying == LyingShape.ScrapBlade ? 2 : 0;
            return ScrapWorth[shape, Mathf.Clamp(b.lyingSize, 0, 2)];
        }
        /// <summary>Units of metal a piece is (a Crude Metal Bar a full ingot's worth, PerIngot; scrap by its own worth, ScrapWorthOf), 0 if it isn't metal.</summary>
        public static int UnitsOf(ItemStack s)
        {
            if (s.IsEmpty) return 0;
            if (IsSand(s)) return s.count * SandWorth;   // (sand, melted down into glass - 2026-11-20)
            if (s.kind == ItemKind.Block && s.block != null && LyingModels.IsScrap(s.block.lying)) return ScrapWorthOf(s.block) * s.count;
            return 0;
        }
        /// <summary>Its life's top bit: the metal melted in it has set there, cooled (2026-11-18 00:20, user: "Lets alow the crusibal to cool and be stuck
        /// with the metel in it till u reheat it") - the units below it.</summary>
        public const int SetBit = 0x8000;
        /// <summary>Its life's next bit: what's melted in it is glass, not metal (2026-11-20 22:41, user: "Lets make glass planes" - chose: sand melted
        /// in a crucible, cast in a plate mold) - the units under it, 0x3fff at most.</summary>
        public const int GlassBit = 0x4000;
        const int MeltMask = 0x3fff;
        static int Melt(ItemStack s) => s.life & MeltMask;
        /// <summary>A Glass Pane's worth of melted glass: a whole plate mold's (36 - 4 ingots' of metal).</summary>
        public const int PaneWorth = 36 * Scale;
        /// <summary>A block of sand's worth, melted into glass: six panes - 24 ingots' worth - since 2026-11-23 18:57, user: "lets make it 6 panes and mesure it by ingots" (two 18:44 - 18:57; one, a plate
        /// mold's, till then). It's 2 x 2 in the crucible's 3 x 3, so one goes in at a time.</summary>
        public const int SandWorth = 6 * PaneWorth;
        /// <summary>Is it a block of sand?</summary>
        public static bool IsSand(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.Block && s.block != null && s.block.id == "sand";
        static bool SandIn(ItemStack s) { if (s.inside != null) foreach (var it in s.inside) if (IsSand(it)) return true; return false; }
        static bool MetalPiecesIn(ItemStack s) { if (s.inside != null) foreach (var it in s.inside) if (IsMetal(it)) return true; return false; }
        /// <summary>Is what's in this crucible glass - melted glass (molten or set), or sand waiting to melt?</summary>
        public static bool IsGlass(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.ClayCrucible && ((Melt(s) > 0 && (s.life & GlassBit) != 0) || SandIn(s));
        /// <summary>Is there metal in it - melted, or pieces?</summary>
        public static bool HasMetal(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.ClayCrucible && ((Melt(s) > 0 && (s.life & GlassBit) == 0) || CrucibleModel.Pieces(s) > 0 || MetalPiecesIn(s));
        /// <summary>Sand and metal in one crucible: they won't melt together (FurnaceStore leaves it be).</summary>
        public static bool Mixed(ItemStack s) => IsGlass(s) && HasMetal(s);
        /// <summary>Glass units said in panes ("1 pane", "2.5 panes").</summary>
        public static string Panes(int units)
        {
            // (measured in ingots as metal is since 2026-11-23 18:57, user: "lets make it 6 panes and mesure it by ingots" - "24 ingots" for a block of sand, a pane's mold 4)
            return Ingots(units);   // (in panes - units over PaneWorth - 18:44 - 18:57)
        }
        /// <summary>Is its metal molten (life: the units, not set)?</summary>
        public static bool Molten(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.ClayCrucible && Melt(s) > 0 && (s.life & SetBit) == 0;
        /// <summary>Has melted metal set in it, stuck there till it's heated again?</summary>
        public static bool Stuck(ItemStack s) => !s.IsEmpty && s.kind == ItemKind.ClayCrucible && Melt(s) > 0 && (s.life & SetBit) != 0;
        /// <summary>The units of metal in a crucible: melted (molten or set), and the pieces in it - loaded on the grid (CrucibleModel.Pieces) and in its 3 x 3.</summary>
        public static int Units(ItemStack s)
        {
            if (s.IsEmpty || s.kind != ItemKind.ClayCrucible) return 0;
            int n = Melt(s) + CrucibleModel.Pieces(s) * LoadedPieceWorth;
            if (s.inside != null) foreach (var it in s.inside) n += UnitsOf(it);
            return n;
        }
        /// <summary>A crucible's metal melted in the furnace: the pieces gone into it, molten, as hot as can be.</summary>
        public static ItemStack Melted(ItemStack s)
        {
            var m = s.With(1);
            bool glass = IsGlass(s);   // (glass - sand melted, or glass set in it - 2026-11-20)
            m.life = (ushort)(Mathf.Clamp(Units(s), 0, MeltMask) | (glass ? GlassBit : 0));
            m.uses = 0; m.inside = null;
            FoodState.SetTemp(ref m, FoodState.TempMax);
            return m;
        }
        /// <summary>Molten metal cooled below Scorching: it sets in the crucible, stuck there till it's heated again (00:20) - its life's SetBit;
        /// back as hot as can be in a fire hot enough, it melts again (FurnaceStore's HeatCrucible). (22:26 - 00:20 it set into Crude Metal Bars
        /// and scrap in its 3 x 3.)</summary>
        public static void Settle(ref ItemStack s)
        {
            if (!Molten(s)) return;
            s.life = (ushort)(s.life | SetBit);
        }
        /// <summary>Units said in ingots ("1 4/9 ingots").</summary>
        public static string Ingots(int units)
        {
            // (in decimals since 18:09 - "1.5 ingots"; ninths till then)
            return (units / (float)PerIngot).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) + (units == PerIngot ? " ingot" : " ingots");
        }
        /// <summary>Units said as worth points, decimals and all ("4.5").</summary>
        public static string Worth(int units) => (units / (float)Scale).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        /// <summary>Hot enough to pour (Scorching or more)?</summary>
        public static bool Pourable(ItemStack s) => Molten(s) && FoodState.Temp(s, 0) >= FoodState.CookAt;
        /// <summary>Units a mold takes to fill: an ingot's worth a quarter it covers (an ingot or chisel one ingot, a stick two, a plate four - 23:58).</summary>
        public static int Cost(ItemStack mold) => IngotMoldModel.ShapeOf(mold) == IngotMoldModel.Anvil ? AnvilIngots * PerIngot : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.Pipe ? PipeIngots * PerIngot : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.PipeMedium ? PipeIngots / 2 * PerIngot : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.PipeShort ? PipeIngots / 4 * PerIngot :   /* (the medium 2 ingots, the short 1 - 2026-11-25 21:18) */ IngotMoldModel.ShapeOf(mold) == IngotMoldModel.StickMedium ? 9 * Scale : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.StickSmall || IngotMoldModel.ShapeOf(mold) == IngotMoldModel.Chisel ? 9 * Scale / 2   // (4.5 exactly since 18:09 - 5 till then; the chisel the same since 18:26, user: "Lets make the chisel cost as much as a small stick" - 9 till then)   // (half a Large Rod's 18, and a quarter's, rounded up - 2026-11-18 17:32)
            : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.PlateHalfMedium ? 9 * Scale / 2 : IngotMoldModel.ShapeOf(mold) == IngotMoldModel.PlateSmall ? 9 * Scale / 4   // (a sixteenth of a plate's 36: 2.25 - 18:42)
            : IngotMoldModel.Quarters(mold) * PerIngot;   // (the half large plate 18, the medium 9, by their quarters)
        /// <summary>How many ingots of metal the anvil mold takes - the Rot Iron Anvil (2026-11-19).</summary>
        public const int AnvilIngots = 8;
        /// <summary>How many ingots the pipe mold takes - the Rot Iron Pipe, twice the Large Rod's metal (2026-11-22 20:50, user: "Lets make a pipe").</summary>
        public const int PipeIngots = 4;
        /// <summary>What a mold casts in rot iron.</summary>
        public static ItemKind Casting(ItemStack mold)
        {
            switch (IngotMoldModel.ShapeOf(mold))
            {
                case IngotMoldModel.Plate: return ItemKind.RotIronPlate;
                case IngotMoldModel.Stick: return ItemKind.RotIronStick;
                case IngotMoldModel.PlateHalfLarge: return ItemKind.RotIronPlateHalfLarge;   // (18:42)
                case IngotMoldModel.PlateMedium: return ItemKind.RotIronPlateMedium;
                case IngotMoldModel.PlateHalfMedium: return ItemKind.RotIronPlateHalfMedium;
                case IngotMoldModel.PlateSmall: return ItemKind.RotIronPlateSmall;
                case IngotMoldModel.StickMedium: return ItemKind.RotIronStickMedium;   // (17:32)
                case IngotMoldModel.StickSmall: return ItemKind.RotIronStickSmall;
                case IngotMoldModel.Chisel: return ItemKind.RotIronChisel;
                case IngotMoldModel.Pipe: return ItemKind.RotIronPipe;
                case IngotMoldModel.PipeMedium: return ItemKind.RotIronPipeMedium;   // (2026-11-25 21:18, user: "Ok let make medium and short pipe varints to go with the long pipe" - chose: both, their own molds and cut from the long one)
                case IngotMoldModel.PipeShort: return ItemKind.RotIronPipeShort;   // (2026-11-22 20:50, user: "Lets make a pipe")
                default: return ItemKind.WroughtIronIngot;
            }
        }
        /// <summary>Pours a little (2026-11-21 23:52, user: "...lets also have poring not be instantanius and take a little bit and able to pour varius
        /// amounts in to a mold till it is full" - BlockInteractor pours while the right is held, PourRate units a second): up to units from the crucible
        /// (in hand) into the mold aimed at in this block, no more than it has nor than the mold has room for - its fill kept in the mold
        /// (IngotMoldModel.Filled), the mold cast once it's full. units 0 only checks it can. False, with why, if it can't (or it's full); full
        /// true once the mold is.</summary>
        public bool PourSome(Vector3Int cell, ref ItemStack crucible, int units, out string why, out bool full)
        {
            why = null; full = false;
            var m = Aimed(cell);
            if (m == null || !IsMoldKind(m.mold.kind)) { why = "pour it into a mold"; return false; }
            if (m.mold.kind != ItemKind.IngotMold) { why = "the mold isn't fired yet"; return false; }
            bool glass = (crucible.life & GlassBit) != 0;
            string what = glass ? "glass" : "metal";
            if (IngotMoldModel.Cast(m.mold)) { why = "that mold's full"; full = true; return false; }
            int filled = IngotMoldModel.Filled(m.mold);
            if (filled > 0 && IngotMoldModel.FilledGlass(m.mold) != glass) { why = glass ? "there's metal in that mold - glass won't go on it" : "there's glass in that mold - metal won't go on it"; return false; }
            if (Stuck(crucible)) { why = "the " + what + " has set in it - heat it again in the furnace"; return false; }
            if (!Molten(crucible)) { why = "there's nothing molten in it - melt it in the furnace first"; return false; }
            if (!Pourable(crucible)) { Settle(ref crucible); why = "it's cooled - the " + what + " has set in it; heat it again in the furnace"; return false; }
            if (glass && IngotMoldModel.ShapeOf(m.mold) != IngotMoldModel.Plate) { why = "glass only casts flat - pour it into a Plate Mold, for a Glass Pane"; return false; }
            if (units <= 0) return true;
            int cost = Cost(m.mold), have = Melt(crucible);
            int move = Mathf.Min(units, Mathf.Min(have, cost - filled));
            if (move <= 0) return true;
            int left = have - move;
            crucible.life = (ushort)(left == 0 ? 0 : (crucible.life & ~MeltMask) | left);   // (its set and glass bits kept, while any is left)
            if (left == 0) crucible.wear = 0;   // (emptied: nothing left to keep hot)
            int was = IngotMoldModel.LookId(m.mold);
            if (glass) m.mold.life = (ushort)(m.mold.life | IngotMoldModel.GlassBit);
            filled += move;
            if (filled >= cost) { m.mold.wear = 0; m.mold.uses = (byte)(m.mold.uses | IngotMoldModel.CastBit); full = true; }   // (full: cast)
            else m.mold.wear = (ushort)filled;
            m.castAt = Time.time;   // (fresh poured: it cools from now)
            if (full || IngotMoldModel.LookId(m.mold) != was || MoldGlow(m) != m.heatShown) BuildMold(cell, m);
            return true;
        }
        /// <summary>How fast a crucible pours: units a second (an ingot's worth - a plate mold takes four seconds, the anvil's eight).</summary>
        public const float PourRate = PerIngot;
        // how hot what's cast in a mold set down looks (2026-11-21 23:52): as hot as it gets when poured, a step cooler each FoodState.TempStepEvery,
        // gone at Warm (as the casting Remove gives) - 0 for an empty mold, or one whose pour was before this load
        // (in eighths of a level since 2026-11-22, smooth: from the time since the pour itself)
        static int MoldGlow(Mold m)
        {
            if (!IngotMoldModel.Cast(m.mold) && IngotMoldModel.Filled(m.mold) <= 0) return 0;
            float lv = (FoodState.TempMax - FoodState.OffFire) - (Time.time - m.castAt) / FoodState.TempStepEvery;
            return Mathf.Clamp(Mathf.RoundToInt(lv * 8f), 0, (FoodState.TempMax - FoodState.OffFire) * 8);
        }

        // the one aimed at in this block, else its last
        Mold Aimed(Vector3Int cell)
        {
            if (!molds.TryGetValue(cell, out var ms) || ms.Count == 0) return null;
            return cell == aimedCell && aimedMold >= 0 && aimedMold < ms.Count ? ms[aimedMold] : ms[ms.Count - 1];
        }
        /// <summary>Is the one aimed at here a crucible (with a page), not a mold?</summary>
        public bool AimedIsCrucible(Vector3Int cell) { var m = Aimed(cell); return m != null ? IsCrucibleKind(m.mold.kind) : placed.ContainsKey(cell); }
        /// <summary>Is the one aimed at here a fired mold?</summary>
        public bool AimedIsMold(Vector3Int cell) { var m = Aimed(cell); return m != null && IsMoldKind(m.mold.kind); }
        /// <summary>Is the crucible aimed at here molten?</summary>
        public bool AimedMolten(Vector3Int cell) { var m = Aimed(cell); return m != null && Molten(m.mold); }
        /// <summary>Has metal set in the crucible aimed at here (00:20)?</summary>
        public bool AimedStuck(Vector3Int cell) { var m = Aimed(cell); return m != null && Stuck(m.mold); }

        // crucibles set down cool as things lying out do (00:20): a step toward Comfortable every FoodState.TempStepEvery - molten metal setting
        // below Scorching (FoodState.Drift)
        float glowT; int coolSeen = -1;
        readonly List<(Vector3Int, Mold)> rebuild = new List<(Vector3Int, Mold)>();
        /// <summary>How far a crucible's lid slides aside while it's open, of its width (15:22), and how fast (of the way, a second).</summary>
        public const float LidSlide = 0.35f, LidSpeed = 4f;
        void Update()
        {
            // the open crucible's lid slid aside, the others' back on (15:22)
            var inv = Inventory.Instance;
            foreach (var kv in molds)
                foreach (var m in kv.Value)
                {
                    if (m.lid == null) continue;
                    bool open = m == opened && inv != null && inv.AtCrucibleCell(kv.Key);
                    m.lidOpen = Mathf.MoveTowards(m.lidOpen, open ? 1f : 0f, Time.deltaTime * LidSpeed);
                    var lm = m.lid.GetComponent<MeshFilter>().sharedMesh;
                    float w = lm != null ? lm.bounds.size.x : 0.3f;
                    float e = m.lidOpen * m.lidOpen * (3f - 2f * m.lidOpen);
                    m.lid.localPosition = new Vector3(w * LidSlide * e, 0f, 0f);
                }
            // hot crucibles and fresh casts set down drawn as hot as they are, fading as they cool (2026-11-21 23:52): looked over each second
            glowT += Time.deltaTime;
            if (glowT >= 1f)
            {
                glowT = 0f;
                rebuild.Clear();
                foreach (var kv in molds)
                    foreach (var m in kv.Value)
                    {
                        int h = IsCrucibleKind(m.mold.kind) ? FoodState.GlowStep(m.mold) : MoldGlow(m);
                        if (h != m.heatShown) rebuild.Add((kv.Key, m));
                    }
                foreach (var (c, m) in rebuild) BuildMold(c, m);
            }
            // (on the one clock hot metal cools by since 2026-11-22 - CarriedHeat.StepCount - so its glow fades smoothly toward each step; its own clock till then)
            int sc = CarriedHeat.StepCount, steps = coolSeen < 0 ? 0 : Mathf.Max(0, sc - coolSeen);
            coolSeen = sc;
            if (steps <= 0) return;
            foreach (var kv in molds)
                foreach (var m in kv.Value)
                    if (IsCrucibleKind(m.mold.kind) && FoodState.HasTemp(m.mold)) { var s = m.mold; FoodState.Drift(ref s, 0, steps); m.mold = s; }
        }
        /// <summary>Its 3 x 3.</summary>
        public const int Cols = 3, Rows = 3, Places = Cols * Rows;   // (its own three rows - the box's went to four 2026-11-11)
        /// <summary>Half its hit box across, and its height (blocks) - round its model, as set down (scale 1).</summary>
        const float HalfAcross = 0.17f, Height = 0.36f;   // (0.29 till 2026-11-21 23:03 - the crucible made bigger: 11 voxels tall with its lid, 0.34)

        class Placed { public ItemStack crucible; public ItemStack[] items; public float yaw; public GameObject go; }
        readonly Dictionary<Vector3Int, Placed> placed = new Dictionary<Vector3Int, Placed>();
        // a mold set down (17:17): which of its block's quarters it sits on (bit qx + 2 qz), and which way it's turned (0-3 quarter turns)
        class Mold { public ItemStack mold; public int quarters; public int turn; public GameObject go; public float castAt = -1e9f; public Transform lid; public float lidOpen; public int heatShown; public Material hotMat; }   // (heatShown, hotMat: how hot it's drawn - 2026-11-21 23:52)   // (lid: a crucible's, sliding aside while it's open - 2026-11-18 15:22)   // (castAt: when it was poured - 22:26; a crucible kept here too)
        readonly Dictionary<Vector3Int, List<Mold>> molds = new Dictionary<Vector3Int, List<Mold>>();
        // the mold last aimed at (Raycast): what Bounds outlines and Remove takes, in that block
        Vector3Int aimedCell; int aimedMold = -1;
        // the crucible whose 3 x 3 is open (Take - Sync), in its block (22:26)
        Mold opened; Vector3Int openedCell;
        /// <summary>What was cast in the mold Remove last took up (22:26) - its casting, given with it; empty if none.</summary>
        public static ItemStack LastCast;
        readonly List<Vector3Int> gone = new List<Vector3Int>();
        static readonly List<(Vector3Int at, ItemStack s)> pending = new List<(Vector3Int, ItemStack)>();

        public static Crucibles Instance { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; pending.Clear(); }
        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            foreach (var p in pending) if (CanSetDown(p.s.kind)) PutKeptMold(p.at, p.s);   // (crucibles on their quarters too - 22:26)
            pending.Clear();
        }

        // ---- what goes in it, and what's in one carried
        /// <summary>What goes in a crucible: metal, or sand (to melt into glass - 2026-11-20).</summary>
        public static bool Meltable(ItemStack s) => IsMetal(s) || IsSand(s);
        /// <summary>Metal: scrap lying about of any shape and size (LyingModels.IsScrap), or crude metal.</summary>
        public static bool IsMetal(ItemStack s)
        {
            if (s.IsEmpty) return false;
            // (the Crude Metal Bar no longer metal for a crucible - 2026-11-23 19:43, user: "get rid of Crude Metal Bar")
            return s.kind == ItemKind.Block && s.block != null && LyingModels.IsScrap(s.block.lying);
        }
        /// <summary>A crucible with something in it.</summary>
        public static bool Holding(ItemStack s)
        {
            if (s.kind != ItemKind.ClayCrucible || s.inside == null) return false;
            foreach (var it in s.inside) if (!it.IsEmpty) return true;
            return false;
        }
        /// <summary>How many pieces of metal are in it.</summary>
        public static int Count(ItemStack s)
        {
            if (s.kind != ItemKind.ClayCrucible || s.inside == null) return 0;
            int n = 0;
            foreach (var it in s.inside) if (!it.IsEmpty) n += it.count;
            return n;
        }

        // ---- kept with the world (through WorldSave.tables: TableStore)
        /// <summary>Is this kept table entry a placed crucible's?</summary>
        public static bool IsKept(List<WorldSave.KeptItem> items)
        {
            if (items == null || items.Count == 0) return false;
            foreach (var it in items) if (!CanSetDown(Inventory.FromKeptItem(it).kind)) return false;   // (a block's molds and crucibles, one or more - 17:17; crucibles too 22:26)
            return true;
        }
        /// <summary>A crucible as it was kept (from TableStore.Begin).</summary>
        public static void Load(Vector3Int at, List<WorldSave.KeptItem> items)
        {
            foreach (var it in items)
            {
                var s = Inventory.FromKeptItem(it);
                if (Instance == null) { pending.Add((at, s)); continue; }
                if (CanSetDown(s.kind)) Instance.PutKeptMold(at, s);   // (a crucible on its quarter too - 22:26)
            }
        }
        /// <summary>Every placed crucible, for keeping (from TableStore.Keep).</summary>
        public static void Keep(WorldSave s)
        {
            if (Instance != null)
            {
                foreach (var kv in Instance.placed)
                    s.tables.Add(new WorldSave.KeptTable { at = kv.Key, items = new List<WorldSave.KeptItem> { Inventory.KeptItemOf(Instance.Whole(kv.Value)) } });
                foreach (var kv in Instance.molds)   // (a block's molds, where each sits in its uses - 17:17)
                {
                    if (kv.Value.Count == 0) continue;
                    var list = new List<WorldSave.KeptItem>();
                    foreach (var m in kv.Value) list.Add(Inventory.KeptItemOf(Spot(m)));
                    s.tables.Add(new WorldSave.KeptTable { at = kv.Key, items = list });
                }
            }
            foreach (var p in pending) s.tables.Add(new WorldSave.KeptTable { at = p.at, items = new List<WorldSave.KeptItem> { Inventory.KeptItemOf(p.s) } });
        }

        // ---- where they are
        public bool Has(Vector3Int cell) => placed.ContainsKey(cell) || (molds.TryGetValue(cell, out var ms) && ms.Count > 0);
        /// <summary>Are there molds here (no page to open), not a crucible?</summary>
        public bool IsMold(Vector3Int cell) => molds.TryGetValue(cell, out var ms) && ms.Count > 0;   // (since 22:26: anything on its quarters - a crucible too; AimedIsCrucible tells them apart)
        /// <summary>Is the crucible here unfired (no page to open: it isn't fired yet)?</summary>
        public bool IsUnfired(Vector3Int cell) { var m = Aimed(cell); return m != null ? m.mold.kind == ItemKind.UnfiredCrucible : placed.TryGetValue(cell, out var p) && p.crucible.kind == ItemKind.UnfiredCrucible; }
        /// <summary>Its hit box (world): round the crucible on the ground in its cell.</summary>
        public bool Bounds(Vector3Int cell, out Vector3 center, out Vector3 half)
        {
            center = default; half = default;
            if (molds.TryGetValue(cell, out var ms) && ms.Count > 0)   // (the mold aimed at, round the quarters it sits on - 17:17)
            {
                int i = cell == aimedCell && aimedMold >= 0 && aimedMold < ms.Count ? aimedMold : 0;
                EntryBox(cell, ms[i], out center, out half);
                return true;
            }
            if (!placed.TryGetValue(cell, out var p)) return false;
            center = (Vector3)cell + new Vector3(0.5f, Height * 0.5f, 0.5f);
            half = new Vector3(HalfAcross, Height * 0.5f, HalfAcross);
            return true;
        }
        /// <summary>The nearest crucible the ray hits within maxDist.</summary>
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out float dist)
        {
            cell = default; dist = maxDist;
            bool found = false;
            foreach (var kv in placed)
            {
                Bounds(kv.Key, out var c, out var hb);
                if (Torches.RayBox(origin, dir, c - hb, c + hb, out float t) && t < dist) { dist = t; cell = kv.Key; found = true; }
            }
            int which = -1;
            foreach (var kv in molds)   // (each mold by itself - 17:17)
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    EntryBox(kv.Key, kv.Value[i], out var c, out var hb);
                    if (Torches.RayBox(origin, dir, c - hb, c + hb, out float t) && t < dist) { dist = t; cell = kv.Key; which = i; found = true; }
                }
            if (which >= 0) { aimedCell = cell; aimedMold = which; } else aimedMold = -1;
            return found;
        }

        /// <summary>Sets one fired crucible down in an air cell over a block - what's in it (its inside) going into its 3 x 3. False if there's
        /// one there already or it isn't a fired crucible.</summary>
        public bool Place(Vector3Int cell, ItemStack s, float yaw)
        {
            return CanSetDown(s.kind) && PlaceMold(cell, s, yaw, (Vector3)cell + new Vector3(0.5f, 0f, 0.5f));   // (a crucible on a quarter too - 22:26)
        }
        /// <summary>Sets a fired mold down on the quarters of the block's top it takes (17:17): an ingot or chisel mold on the quarter aimed at (at, a
        /// point in the world over the cell), else the nearest free one; a stick mold on the two side by side there, lying the way you face; a plate
        /// mold on all four. False if there isn't room for it.</summary>
        public bool PlaceMold(Vector3Int cell, ItemStack s, float yaw, Vector3 at) => PlaceMold(cell, s, TurnOf(yaw), at);
        /// <summary>The quarter turn a yaw (degrees) comes to.</summary>
        public static int TurnOf(float yaw) => ((Mathf.RoundToInt(yaw / 90f) % 4) + 4) % 4;
        /// <summary>The same, turned its own way (0-3 quarter turns: R turns it - 2026-11-17 17:40).</summary>
        public bool PlaceMold(Vector3Int cell, ItemStack s, int turn, Vector3 at)
        {
            if (!MoldSpot(cell, s, turn, at, out int want)) return false;
            AddMold(cell, s.With(1), want, turn & 3);
            return true;
        }
        /// <summary>The quarters a mold would sit on, set down there turned that way - false if there's no room (for the see-through one
        /// BlockInteractor shows where it'll go - 2026-11-17 17:40, user: "add ghost blocks for placement and the ablity to rotate them").</summary>
        public bool MoldSpot(Vector3Int cell, ItemStack s, int turn, Vector3 at, out int want)
        {
            want = 0;
            if (!CanSetDown(s.kind) || placed.ContainsKey(cell)) return false;   // (a crucible takes a quarter as an ingot mold does - 22:26)
            int used = Used(cell);
            float fx = Mathf.Clamp01(at.x - cell.x), fz = Mathf.Clamp01(at.z - cell.z);
            int qx = fx < 0.5f ? 0 : 1, qz = fz < 0.5f ? 0 : 1;
            turn &= 3;
            int n = IsCrucibleKind(s.kind) ? 1 : IngotMoldModel.Quarters(s);
            if (n >= 4) want = used == 0 ? 15 : 0;
            else if (n == 2)
            {
                bool alongX = turn == 1 || turn == 3;   // (its length the way you face)
                int a = alongX ? (qz == 0 ? 3 : 12) : (qx == 0 ? 5 : 10), b = alongX ? (qz == 0 ? 12 : 3) : (qx == 0 ? 10 : 5);
                want = (used & a) == 0 ? a : (used & b) == 0 ? b : 0;
            }
            else
            {
                want = 0; float best = float.MaxValue;
                for (int q = 0; q < 4; q++)
                {
                    if ((used & (1 << q)) != 0) continue;
                    float dx = (q & 1) * 0.5f + 0.25f - fx, dz = (q >> 1) * 0.5f + 0.25f - fz, d = dx * dx + dz * dz;
                    if (d < best) { best = d; want = 1 << q; }
                }
            }
            return want != 0;
        }
        // the quarters taken in a block
        int Used(Vector3Int cell)
        {
            int u = 0;
            if (molds.TryGetValue(cell, out var ms)) foreach (var m in ms) u |= m.quarters;
            return u;
        }
        // where a mold sits, in the world: the middle of its quarters, low over the block
        public static Vector3 MoldCentre(Vector3Int cell, int quarters)
        {
            float x = 0f, z = 0f; int n = 0;
            for (int q = 0; q < 4; q++) if ((quarters & (1 << q)) != 0) { x += (q & 1) * 0.5f + 0.25f; z += (q >> 1) * 0.5f + 0.25f; n++; }
            if (n == 0) { x = 0.5f; z = 0.5f; n = 1; }
            return (Vector3)cell + new Vector3(x / n, 0f, z / n);
        }
        // ------------------------------------------------------------ in the way (2026-11-23 00:58, user: "ok lets give the models a clolidtion box")
        // Every mold and crucible set down is solid to you: walked into, stepped up onto (if no taller than a step - the standing pipe mold a block
        // tall is a wall to walk round), landed and stood on - its box the one it's aimed at by (EntryBox). PlayerController asks, as it asks BlockMover.
        static readonly List<Bounds> near = new List<Bounds>();
        static int Gather(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            near.Clear();
            var me = Instance;
            if (me == null || me.molds.Count == 0) return 0;
            for (int cx = Mathf.FloorToInt(x0); cx <= Mathf.FloorToInt(x1); cx++)
                for (int cy = Mathf.FloorToInt(y0) - 1; cy <= Mathf.FloorToInt(y1); cy++)
                    for (int cz = Mathf.FloorToInt(z0); cz <= Mathf.FloorToInt(z1); cz++)
                    {
                        var cell = new Vector3Int(cx, cy, cz);
                        if (!me.molds.TryGetValue(cell, out var ms)) continue;
                        foreach (var m in ms) { EntryBox(cell, m, out var c, out var h); near.Add(new Bounds(c, h * 2f)); }
                    }
            return near.Count;
        }
        static bool Overlap(Bounds b, float x0, float y0, float z0, float x1, float y1, float z1, float eps)
            => b.max.y > y0 + eps && b.min.y < y1 - eps && x1 - eps > b.min.x && x0 + eps < b.max.x && z1 - eps > b.min.z && z0 + eps < b.max.z;
        /// <summary>Is a mold or crucible set down in the way of a body box x0..x1, y0..y1 (feet to head), z0..z1?</summary>
        public static bool Blocks(float x0, float y0, float z0, float x1, float y1, float z1)
        {
            if (Gather(x0, y0, z0, x1, y1, z1) == 0) return false;
            foreach (var b in near) if (Overlap(b, x0, y0, z0, x1, y1, z1, 0.001f)) return true;
            return false;
        }
        /// <summary>PlayerController.MoveAxis's clamp against molds and crucibles set down, as BlockMover.ClampMove: the body box already moved by
        /// amount along axis, pulled back flush with any it ran into - but not one it was already in before the move (one set down where you stood):
        /// you walk out of that. True if it touched one.</summary>
        public static bool ClampMove(int axis, float amount, float x0, float y0, float z0, float x1, float y1, float z1, float r, float off, float height, float eps, ref float resolved)
        {
            if (amount == 0f || Gather(Mathf.Min(x0, x0 - (axis == 0 ? amount : 0f)), Mathf.Min(y0, y0 - (axis == 1 ? amount : 0f)), Mathf.Min(z0, z0 - (axis == 2 ? amount : 0f)),
                                       Mathf.Max(x1, x1 - (axis == 0 ? amount : 0f)), Mathf.Max(y1, y1 - (axis == 1 ? amount : 0f)), Mathf.Max(z1, z1 - (axis == 2 ? amount : 0f))) == 0) return false;
            bool hit = false;
            float bx0 = x0 - (axis == 0 ? amount : 0f), bx1 = x1 - (axis == 0 ? amount : 0f), by0 = y0 - (axis == 1 ? amount : 0f), by1 = y1 - (axis == 1 ? amount : 0f), bz0 = z0 - (axis == 2 ? amount : 0f), bz1 = z1 - (axis == 2 ? amount : 0f);
            foreach (var b in near)
            {
                if (!Overlap(b, x0, y0, z0, x1, y1, z1, eps)) continue;
                if (Overlap(b, bx0, by0, bz0, bx1, by1, bz1, eps)) continue;   // (in it already: let out)
                hit = true;
                float limit;
                if (axis == 1) limit = amount > 0f ? b.min.y - height - eps : b.max.y + eps;
                else
                {
                    float lo = axis == 0 ? b.min.x : b.min.z, hi = axis == 0 ? b.max.x : b.max.z;
                    limit = (amount > 0f ? lo - r - eps : hi + r + eps) - off;
                }
                resolved = amount > 0f ? Mathf.Min(resolved, limit) : Mathf.Max(resolved, limit);
            }
            return hit;
        }
        /// <summary>Is a mold's or crucible's top right under feet at height y, across x0..x1, z0..z1 (standing on it)?</summary>
        public static bool TopUnder(float x0, float x1, float z0, float z1, float y)
        {
            if (Gather(x0, y - 0.1f, z0, x1, y + 0.1f, z1) == 0) return false;
            foreach (var b in near)
                if (b.max.y >= y - 0.05f && b.max.y <= y + 0.05f && x1 > b.min.x && x0 < b.max.x && z1 > b.min.z && z0 < b.max.z) return true;
            return false;
        }
        /// <summary>The highest top of any mold or crucible in a body box x0..x1, y0..y1, z0..z1 above its feet (for stepping up onto one) - false if none.</summary>
        public static bool HighestIn(float x0, float y0, float z0, float x1, float y1, float z1, float eps, out float top)
        {
            top = y0;
            if (Gather(x0, y0, z0, x1, y1, z1) == 0) return false;
            bool any = false;
            foreach (var b in near) if (Overlap(b, x0, y0, z0, x1, y1, z1, eps)) { any = true; top = Mathf.Max(top, b.max.y); }
            return any;
        }

        // a mold's box round its quarters; a crucible's round itself, standing in the middle of its quarter (22:26)
        static void EntryBox(Vector3Int cell, Mold m, out Vector3 center, out Vector3 half)
        {
            if (!IsCrucibleKind(m.mold.kind)) { MoldBox(cell, m.quarters, IngotMoldModel.HeightOf(m.mold), out center, out half); return; }   // (its own height - the standing pipe mold a block, 2026-11-23 00:42)
            center = MoldCentre(cell, m.quarters) + new Vector3(0f, Height * 0.5f, 0f);
            half = new Vector3(HalfAcross, Height * 0.5f, HalfAcross);
        }
        static void MoldBox(Vector3Int cell, int quarters, float h, out Vector3 center, out Vector3 half)
        {
            float x0 = 1f, x1 = 0f, z0 = 1f, z1 = 0f;
            for (int q = 0; q < 4; q++) if ((quarters & (1 << q)) != 0) { float qx = (q & 1) * 0.5f, qz = (q >> 1) * 0.5f; x0 = Mathf.Min(x0, qx); x1 = Mathf.Max(x1, qx + 0.5f); z0 = Mathf.Min(z0, qz); z1 = Mathf.Max(z1, qz + 0.5f); }
            if (x1 <= x0) { x0 = 0f; x1 = 1f; z0 = 0f; z1 = 1f; }
            center = (Vector3)cell + new Vector3((x0 + x1) * 0.5f, h * 0.5f, (z0 + z1) * 0.5f);
            half = new Vector3((x1 - x0) * 0.5f - 0.01f, h * 0.5f, (z1 - z0) * 0.5f - 0.01f);
        }
        // where it sits, kept in its uses' low bits (its quarters, and its turn above them) - for saving; the item picked up has none
        const int SpotMask = 0x7f;
        // (a crucible's in its turn byte instead - its uses are the pieces loaded in it: 0x80 | its quarter - 22:26)
        static ItemStack Spot(Mold m)
        {
            var s = m.mold;
            if (IsCrucibleKind(s.kind)) { s.turn = (byte)(0x80 | (m.quarters & 15)); return s; }
            s.uses = (byte)((s.uses & ~SpotMask) | (m.quarters & 15) | ((m.turn & 3) << 4)); return s;
        }
        static ItemStack Plain(ItemStack s)
        {
            if (IsCrucibleKind(s.kind)) { s.turn = 0; return s; }
            s.uses = (byte)(s.uses & ~SpotMask); return s;
        }
        void PutKeptMold(Vector3Int cell, ItemStack s)
        {
            bool cru = IsCrucibleKind(s.kind);
            int q = cru ? ((s.turn & 0x80) != 0 ? s.turn & 15 : 0) : s.uses & 15, turn = cru ? 0 : (s.uses >> 4) & 3;
            s = Plain(s);
            int used = Used(cell);
            if (q == 0 || (used & q) != 0)   // (an old one, with no place kept: where its kind first fits)
            {
                int n = cru ? 1 : IngotMoldModel.Quarters(s); q = 0;
                int[] tries = n >= 4 ? new[] { 15 } : n == 2 ? new[] { 5, 10, 3, 12 } : new[] { 1, 2, 4, 8 };
                foreach (int t in tries) if ((used & t) == 0) { q = t; break; }
                if (q == 0) { DroppedItems.Pop(s, cell); return; }
                if (n == 2) turn = (q == 3 || q == 12) ? 1 : 0;
            }
            AddMold(cell, s, q, turn);
        }
        void AddMold(Vector3Int cell, ItemStack s, int quarters, int turn)
        {
            if (!molds.TryGetValue(cell, out var ms)) molds[cell] = ms = new List<Mold>();
            var m = new Mold { mold = Plain(Copy(s.With(1))), quarters = quarters, turn = turn };   // (a crucible with what's in it inside it - 22:26)
            ms.Add(m);
            BuildMold(cell, m);
        }
        /// <summary>The casting out of a cast mold, the mold left empty (s cleared of it): glass a Glass Pane, the anvil mold the Rot Iron Anvil, else
        /// its casting, as hot as it still is (cast at castAt).</summary>
        static ItemStack CastOut(ref ItemStack s, float castAt)
        {
            bool glass = (s.life & IngotMoldModel.GlassBit) != 0;
            s.uses = (byte)(s.uses & ~IngotMoldModel.CastBit);
            s.life = (ushort)(s.life & ~IngotMoldModel.GlassBit);
            s.wear = 0;
            if (glass)   // (glass cast in a plate mold: a Glass Pane, a block - 2026-11-20)
            {
                var gb = BlockWorld.Instance != null ? BlockWorld.Instance.TypeById("glass_pane") : null;
                return gb != null ? ItemStack.OfBlock(gb, 1) : default;
            }
            if (IngotMoldModel.ShapeOf(s) == IngotMoldModel.Anvil)   // (the anvil mold: the Rot Iron Anvil, a block - 2026-11-19)
            {
                var ab = BlockWorld.Instance != null ? BlockWorld.Instance.TypeById("rot_iron_anvil") : null;
                return ab != null ? ItemStack.OfBlock(ab, 1) : default;
            }
            var c = ItemStack.Of(Casting(s), 1);
            int t = FoodState.TempMax - Mathf.FloorToInt((Time.time - castAt) / FoodState.TempStepEvery);
            if (t > FoodState.OffFire) FoodState.SetTemp(ref c, t);
            return c;
        }
        /// <summary>Is what's cast in the mold aimed at still too hot to take out bare-handed - as hot as CarriedHeat.TooHotToHold (FoodState.CookAt,
        /// Scorching) by the time since it was poured (2026-11-22 20:08, user: "Lets burn the player if they try to take it out when it to hot")?</summary>
        public bool CastTooHot(Vector3Int cell)
        {
            if (!molds.TryGetValue(cell, out var ms) || ms.Count == 0) return false;
            int i = cell == aimedCell && aimedMold >= 0 && aimedMold < ms.Count ? aimedMold : ms.Count - 1;
            var m = ms[i];
            if (!IngotMoldModel.Cast(m.mold)) return false;
            int t = FoodState.TempMax - Mathf.FloorToInt((Time.time - m.castAt) / FoodState.TempStepEvery);
            return t >= FoodState.CookAt;
        }
        /// <summary>Takes out what's cast in the mold aimed at, leaving the mold where it is, empty (2026-11-22 20:02, user: "Ok when picking up a
        /// mold that is full and cooled off inuf lets have it take the item in the mold first and the mold second not both at once"). False if it
        /// isn't a cast mold - then Remove takes it up.</summary>
        public bool TakeCast(Vector3Int cell, out ItemStack cast)
        {
            cast = default;
            if (!molds.TryGetValue(cell, out var ms) || ms.Count == 0) return false;
            int i = cell == aimedCell && aimedMold >= 0 && aimedMold < ms.Count ? aimedMold : ms.Count - 1;
            var m = ms[i];
            if (!IngotMoldModel.Cast(m.mold)) return false;
            cast = CastOut(ref m.mold, m.castAt);
            m.castAt = -1e9f;
            BuildMold(cell, m);
            return true;
        }
        /// <summary>Takes it up: the crucible with what's in it inside it.</summary>
        public bool Remove(Vector3Int cell, out ItemStack s)
        {
            s = default;
            if (molds.TryGetValue(cell, out var ms) && ms.Count > 0)   // (the mold aimed at, by itself - 17:17)
            {
                int i = cell == aimedCell && aimedMold >= 0 && aimedMold < ms.Count ? aimedMold : ms.Count - 1;
                var m = ms[i]; ms.RemoveAt(i);
                if (ms.Count == 0) molds.Remove(cell);
                if (m.go != null) Destroy(m.go);
                aimedMold = -1;
                if (m == opened) opened = null;
                s = Plain(m.mold);
                LastCast = default;
                if (IngotMoldModel.Cast(s)) LastCast = CastOut(ref s, m.castAt);   // (a cast mold: its casting with it, hot as it still is - 22:26; only when it goes by itself - fallen - since 2026-11-22, TakeCast)
                return true;
            }
            if (!placed.TryGetValue(cell, out var p)) return false;
            s = Whole(p);
            if (p.go != null) Destroy(p.go);
            placed.Remove(cell);
            return true;
        }
        /// <summary>Crucibles whose block has gone (or whose cell has filled) fall over where they stood - what's in them still in them.</summary>
        public void RemoveUnsupported(BlockWorld world)
        {
            gone.Clear();
            foreach (var kv in placed)
            {
                if (Inventory.Instance != null && Inventory.Instance.AtCrucibleCell(kv.Key)) continue;   // (the pack shuts first: BoxLost)
                if (!world.IsSolid(kv.Key - Vector3Int.up) || world.HasBlock(kv.Key)) gone.Add(kv.Key);
            }
            foreach (var c in gone) if (Remove(c, out var it)) DroppedItems.Pop(it, c);
            gone.Clear();
            foreach (var kv in molds)
            {
                if (Inventory.Instance != null && Inventory.Instance.AtCrucibleCell(kv.Key)) continue;   // (a crucible here open: the pack shuts first)
                if (!world.IsSolid(kv.Key - Vector3Int.up) || world.HasBlock(kv.Key)) gone.Add(kv.Key);   // (every mold on it - 17:17)
            }
            foreach (var c in gone)
                while (molds.ContainsKey(c) && Remove(c, out var it)) { DroppedItems.Pop(it, c); if (!LastCast.IsEmpty) DroppedItems.Pop(LastCast, c); LastCast = default; }
        }

        // ---- opened (Inventory.OpenCrucible)
        /// <summary>A copy of its 3 x 3.</summary>
        public ItemStack[] Take(Vector3Int cell)
        {
            var on = new ItemStack[Places];
            var m = Aimed(cell);   // (the crucible aimed at, on its quarter - 22:26)
            if (m != null && IsCrucibleKind(m.mold.kind))
            {
                opened = m; openedCell = cell;
                if (m.mold.inside != null) for (int k = 0; k < Places && k < m.mold.inside.Length; k++) on[k] = Copy(m.mold.inside[k]);
                return on;
            }
            if (placed.TryGetValue(cell, out var p)) for (int k = 0; k < Places; k++) on[k] = Copy(p.items[k]);
            return on;
        }
        /// <summary>Its 3 x 3 now (while it's open, or as it's left when the pack shuts). The crucible gone from under you: what was in
        /// the page goes into a bag where it stood.</summary>
        public static void Sync(Vector3Int cell, ItemStack[] grid)
        {
            if (Instance != null && Instance.opened != null && Instance.openedCell == cell && Instance.molds.TryGetValue(cell, out var ms) && ms.Contains(Instance.opened))
            {
                bool any = false; foreach (var it in grid) if (!it.IsEmpty) any = true;
                var o = Instance.opened.mold;
                if (any) { o.inside = new ItemStack[Places]; for (int k = 0; k < Places; k++) o.inside[k] = Copy(grid[k]); } else o.inside = null;
                Instance.opened.mold = o;
                return;
            }
            if (Instance == null || !Instance.placed.TryGetValue(cell, out var p))
            {
                var at = (Vector3)cell + new Vector3(0.5f, 0.02f, 0.5f);
                foreach (var it in grid) if (!it.IsEmpty) PlayerRemains.Bag(at, it);
                for (int k = 0; k < grid.Length; k++) grid[k] = default;
                return;
            }
            for (int k = 0; k < Places; k++) p.items[k] = Copy(grid[k]);
        }

        // ---- inside
        void Put(Vector3Int cell, ItemStack s, float yaw)
        {
            var p = new Placed { crucible = s.With(1), items = new ItemStack[Places], yaw = yaw };
            if (s.inside != null) for (int k = 0; k < Places && k < s.inside.Length; k++) p.items[k] = Copy(s.inside[k]);
            p.crucible.inside = null;
            placed[cell] = p;
            Build(cell, p);
        }
        // the crucible as an item, with what's in it inside it (none: no inside, so an empty one stacks with the others)
        ItemStack Whole(Placed p)
        {
            var s = p.crucible;
            s.inside = null;
            bool any = false;
            foreach (var it in p.items) if (!it.IsEmpty) any = true;
            if (any) { s.inside = new ItemStack[Places]; for (int k = 0; k < Places; k++) s.inside[k] = Copy(p.items[k]); }
            return s;
        }
        static ItemStack Copy(ItemStack s)
        {
            if (s.inside == null) return s;
            var c = s;
            c.inside = new ItemStack[s.inside.Length];
            for (int i = 0; i < s.inside.Length; i++) c.inside[i] = Copy(s.inside[i]);
            return c;
        }

        // a mold's look (17:17): its own model at its true size, in the middle of its quarters, turned its way
        void BuildMold(Vector3Int cell, Mold m)
        {
            if (m.go != null) Destroy(m.go);
            if (m.hotMat != null) { Destroy(m.hotMat); m.hotMat = null; }
            m.heatShown = IsCrucibleKind(m.mold.kind) ? FoodState.GlowStep(m.mold) : MoldGlow(m);   // (in eighths since 2026-11-22)   // (its look as hot as it is - 2026-11-21 23:52; the crucible's through DroppedItems' look)
            var go = new GameObject($"Mold {cell.x},{cell.y},{cell.z}");
            go.transform.SetParent(transform, false);
            go.transform.position = MoldCentre(cell, m.quarters);
            go.transform.rotation = Quaternion.Euler(0f, m.turn * 90f, 0f);
            m.go = go;
            if (IsCrucibleKind(m.mold.kind))   // (a crucible on its quarter: its own model, standing at its true size - 22:26)
            {
                if (!DroppedItems.LookFor(m.mold, out var cm, out var cmats, out _, out _) || cm == null) return;
                var cw = BlockWorld.Instance;
                float csky = cw != null ? Chunk.SkyAtWorld(cw, cell.x, cell.y, cell.z) / 255f : 1f;
                // its cup, and its lid apart on it (15:22) - the lid slides aside while its 3 x 3 is open (Update)
                var cmodel = new GameObject("Model");
                cmodel.transform.SetParent(go.transform, false);
                cmodel.transform.localPosition = Vector3.down * cm.bounds.min.y;
                for (int part = 0; part < 2; part++)
                {
                    var pm = CrucibleModel.BuildPart(m.mold, part == 1);
                    var pgo = part == 0 ? cmodel : new GameObject("Lid");
                    if (part == 1) { pgo.transform.SetParent(cmodel.transform, false); m.lid = pgo.transform; m.lidOpen = 0f; }
                    pgo.AddComponent<MeshFilter>().sharedMesh = pm;
                    var cr = pgo.AddComponent<MeshRenderer>();
                    cr.sharedMaterials = cmats;
                    cr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    var cb = new MaterialPropertyBlock();
                    cr.GetPropertyBlock(cb); cb.SetFloat("_Sky", csky); cr.SetPropertyBlock(cb);
                }
                return;
            }
            var mesh = IngotMoldModel.Build(m.mold);
            if (mesh == null) return;
            var mat = DroppedItems.LookFor(m.mold, out _, out var mats, out _, out _) && mats != null && mats.Length > 0 ? mats[0] : null;
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = Vector3.down * mesh.bounds.min.y;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = model.AddComponent<MeshRenderer>();
            if (mat != null && m.heatShown > 0)   // (what's cast in it glowing, fresh poured - 2026-11-21 23:52)
            {
                m.hotMat = new Material(mat) { name = mat.name + " (Hot " + m.heatShown + ")" };
                var ht = IngotMoldModel.Texture(m.mold, m.heatShown);
                if (m.hotMat.HasProperty("_BaseMap")) m.hotMat.SetTexture("_BaseMap", ht);
                m.hotMat.mainTexture = ht;
                mat = m.hotMat;
            }
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var world = BlockWorld.Instance;
            float sky = world != null ? Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f : 1f;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block); block.SetFloat("_Sky", sky); r.SetPropertyBlock(block);
        }

        // its look: the crucible's own model (CrucibleModel, through DroppedItems' look) standing on the ground at its true size, its lid on
        void Build(Vector3Int cell, Placed p)
        {
            if (p.go != null) Destroy(p.go);
            var go = new GameObject($"Crucible {cell.x},{cell.y},{cell.z}");
            go.transform.SetParent(transform, false);
            go.transform.position = (Vector3)cell + new Vector3(0.5f, 0f, 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, p.yaw, 0f);
            p.go = go;
            if (!DroppedItems.LookFor(p.crucible, out var mesh, out var mats, out _, out _) || mesh == null) return;
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.transform.localPosition = Vector3.down * mesh.bounds.min.y;   // (its foot on the ground)
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = model.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var world = BlockWorld.Instance;
            float sky = world != null ? Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f : 1f;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block); block.SetFloat("_Sky", sky); r.SetPropertyBlock(block);
        }
    }
}
