using Forgotten.Creatures;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// What the beasts give (2026-10-28 as the farm animals'; they replace the Eyeless Grazer, whose Raw Meat, Cooked Meat and Hide
    /// these carry on): Beast Meat and Monster Meat, raw and cooked; Hide (a cow's), Wool (a sheep's), Feathers and Eggs (a chicken's;
    /// uses 1: a Cooked Egg), a bear's Hide, Claws and Teeth, and the beasts' spawns (ItemKind.Animal, uses: its Species). Their names,
    /// how much eating each fills you (Food), which cook at a lit campfire and into what (Cooks, Cooked), and their 16 x 16 pixel
    /// pictures, kept here so Inventory only has to ask.
    /// </summary>
    public static class BeastItems
    {
        // ---- meat is Beast Meat or Monster Meat (2026-10-31, user: "Lets just count things as Beast and monsters"; it was Beef, Mutton,
        // Pork, Chicken - and Bear - till then): every beast's meat is the one Beast Meat, and stacks together; Monster Meat (MonsterBit,
        // ItemStack.uses bit 6) is a monster's. Bits 0 - 1 are only its look now (the old species' pictures and models, which read
        // uses & 3): Beast Meat a cow's - dark red - and Monster Meat a pig's - paler, greyer. Meat kept from before (Mutton, Pork,
        // Chicken) is Beast Meat by name, and takes the one look once it's cooked.
        public const int MonsterBit = 0x40;
        const int BeastLook = 0, MonsterLook = MeatModel.MonsterLook;
        // Spider Meat (2026-11-07 22:12, user: "Lets make it green and give it its own model"): the spider's, its own meat - MonsterBit with look 1 (MeatModel.SpiderLook: its own green strip of
        // leg meat). Meat kept from before with look 1 and no MonsterBit (old Mutton) is still Beast Meat, and drawn as it (LookOf).
        public const int SpiderLook = MeatModel.SpiderLook;
        // the meats again each beast's own (2026-11-08 03:28, user: "we now seem to be missing pork chiken and lamb meats now" - chose: bring them back as their own): a cow's Beef, a sheep's Lamb, a pig's Pork, a chicken's
        // (and a quail's) Chicken, kept as their looks 0 - 3 without MonsterBit (as before the merge of 2026-10-31 - so meat kept from then, Beast
        // Meat in the cow's look, is Beef); a bear's Beef too. Indexed by LookOf: 0 - 3 those, 4 Spider Meat, 5 Monster Meat.
        static readonly string[] MeatName = { "Beef", "Lamb", "Pork", "Chicken", "Spider Meat", "Monster Meat" };
        static readonly float[] RawFood = { 3f, 3f, 3f, 2.5f, 2f, 2f }, CookedFood = { 8f, 8f, 8f, 7f, 6f, 5f };
        /// <summary>Is it Monster Meat (raw or cooked)? (Else it's Beast Meat.)</summary>
        public static bool IsMonsterMeat(ItemStack s) => IsMeatCut(s.kind) && (s.uses & MonsterBit) != 0;
        /// <summary>Is it a crude cut of meat: raw, cooked, smoked or dried?</summary>
        public static bool IsMeatCut(ItemKind k) => k == ItemKind.RawMeat || k == ItemKind.CookedMeat || k == ItemKind.SmokedMeat || k == ItemKind.DriedMeat;
        /// <summary>Is it Spider Meat (raw, cooked, smoked or dried)?</summary>
        public static bool IsSpiderMeat(ItemStack s) => IsMonsterMeat(s) && (s.uses & 3) == SpiderLook;
        static int Meat(ItemStack s) => LookOf(s);
        /// <summary>A meat cut's look, for its pictures and models (0 beast, 1 spider, 2 monster - 3 old chicken).</summary>
        public static int LookOf(ItemStack s) => IsSpiderMeat(s) ? MeatModel.SpiderModel : IsMonsterMeat(s) ? MeatModel.MonsterModel : s.uses & 3;   // (its model: 0 beef, 1 lamb, 2 pork, 3 chicken, 4 spider, 5 monster - 2026-11-08 03:28)
        // the look a cut keeps cooked, smoked or dried: its meat's one look
        static int KeepLook(ItemStack s) => s.uses & 3;   // (each meat keeps its own look - 2026-11-08 03:28)
        // a spawn's species (its uses)
        static int Sp(ItemStack s) => Mathf.Clamp(s.uses, 0, (int)Species.Spider);   // (a quail's too - 2026-11-06; a spider's - 2026-11-07)

        // ---- crude cuts (2026-10-29 18:08, user: "Since we only have a flint knife lets make a set of small medium and large crude cuts"):
        // meat butchered with a flint knife comes away as rough cuts of three sizes - a small one, a medium one, a large one - kept in
        // ItemStack.uses above the species (bits 2 - 3: 0 medium, so meat kept before this is a medium cut; 1 small; 2 large). Cooked, a
        // cut stays its size. A small cut feeds half as much as a medium one, a large one 1.75 times (CutFood).
        static readonly string[] CutName = { "Small", "Medium", "Large" };
        static readonly float[] CutFood = { 0.5f, 1f, 1.75f };
        /// <summary>A cut's size: 0 small, 1 medium, 2 large.</summary>
        public static int Cut(ItemStack s) { int b = (s.uses >> 2) & 3; return b == 1 ? 0 : b == 2 ? 2 : 1; }
        /// <summary>A crude cut of raw Beast Meat (or Monster Meat) of this size (0 small, 1 medium, 2 large).</summary>
        public static ItemStack RawCut(bool monster, int cut)
        {
            var m = ItemStack.Of(ItemKind.RawMeat, 1);
            int bits = cut == 0 ? 1 : cut == 2 ? 2 : 0;
            m.uses = (byte)((monster ? MonsterBit | MonsterLook : BeastLook) | bits << 2);
            return m;
        }
        /// <summary>A crude cut of raw meat from this beast: Beast Meat, whichever it is.</summary>
        public static ItemStack RawCut(Species sp, int cut)
        {
            if (sp == Species.Spider) return SpiderCut(cut);   // (a spider's: Spider Meat - 2026-11-07 22:12)
            // each beast its own meat again (2026-11-08 03:28): a cow's Beef, a sheep's Lamb, a pig's Pork, a chicken's or quail's Chicken, a bear's Beef
            return BeastCut(sp == Species.Sheep ? 1 : sp == Species.Pig ? 2 : sp == Species.Chicken || sp == Species.Quail ? 3 : 0, cut);
        }
        /// <summary>A crude cut of a beast's raw meat: look 0 Beef, 1 Lamb, 2 Pork, 3 Chicken (2026-11-08 03:28).</summary>
        public static ItemStack BeastCut(int look, int cut)
        {
            var m = RawCut(false, cut);
            m.uses = (byte)((m.uses & ~3) | (look & 3));
            return m;
        }
        /// <summary>A crude cut of raw meat of this kind (LookOf's: 0 - 3 the beasts', 4 Spider Meat, 5 Monster Meat).</summary>
        public static ItemStack CutOfKind(int kind, int cut) => kind == MeatModel.SpiderModel ? SpiderCut(cut) : kind == MeatModel.MonsterModel ? RawCut(true, cut) : BeastCut(kind, cut);   // (a spider's: Spider Meat - 2026-11-07 22:12)
        /// <summary>A crude cut of raw Spider Meat of this size (0 small, 1 medium, 2 large).</summary>
        public static ItemStack SpiderCut(int cut)
        {
            var m = RawCut(true, cut);
            m.uses = (byte)((m.uses & ~3) | SpiderLook);
            return m;
        }

        // ---- well done and burnt (2026-10-30 01:22, user: "ok lets add burnt meat and well done meat"; chose: cooked longer goes on to well
        // done, then burnt - held to the fire again, left in its 3 x 3, or held over it on a skewer - and well done fills a little more than
        // cooked and keeps longer, burnt fills little and tastes of ash): kept in a Cooked Meat's ItemStack.uses above its cut (bits 4 - 5:
        // 0 cooked, so meat kept before this is just cooked; 1 well done; 2 burnt)
        static readonly string[] DoneName = { "Cooked", "Well-Done", "Burnt" };
        static readonly float[] DoneFood = { 1f, 1.15f, 0.3f };
        /// <summary>How far a Cooked Meat is cooked: 0 cooked, 1 well done, 2 burnt (0 for anything else).</summary>
        public static int Doneness(ItemStack s) => s.kind == ItemKind.CookedMeat ? Mathf.Min(2, (s.uses >> 4) & 3) : 0;
        // ---- smoked (2026-11-02 19:20, user: "lets make a spit roster and a smoker stick to put on top of the campfire"; chose: the smoker
        // preserves): a crude cut hung on a Smoker Stick over a lit campfire for CampfireRigs.SmokeTime comes off smoked - Cooked Meat (raw
        // meat is cooked by the smoke as it's smoked) with ItemStack.uses bit 7 set. It fills as cooked meat does and keeps four times as
        // long before it goes off (FoodState.DaysPerStage); cooked on at a fire it stays smoked.
        // ---- Smoked Meat and Dried Meat, items of their own since 2026-11-02 22:20 (user: "ok lets add smoked meat and dried meat"; chose: their
        // own items with their own look; dried made by leaving smoked meat on the smoker; dried never spoils, and fills less): a cut hung on a
        // Smoker Stick over a lit campfire comes off Smoked Meat after CampfireRigs.SmokeTime, and left on, Dried Meat after CampfireRigs.DryTime
        // more. Each keeps the cut's size and whether it's beast or monster meat, in uses as raw meat has them. Smoked Meat fills as cooked meat
        // does and keeps four times as long; Dried Meat fills 60% of that and never goes off (FoodState.Spoils). Neither cooks on at a fire.
        // (Before, from 19:20, smoked meat was Cooked Meat with uses bit 7 set - SmokedBit; any kept from then still reads as it did.)
        public const int SmokedBit = 0x80;
        /// <summary>Is it the old smoked Cooked Meat (19:20 - 22:20)?</summary>
        public static bool IsSmoked(ItemStack s) => s.kind == ItemKind.CookedMeat && (s.uses & SmokedBit) != 0;
        static readonly float SmokedFood = 1f, DriedFood = 0.6f;
        /// <summary>One of this cut as Smoked Meat: raw or cooked - as stale or rotten as it was.</summary>
        public static ItemStack Smoked(ItemStack s)
        {
            var c = ItemStack.Of(ItemKind.SmokedMeat, 1);
            c.uses = (byte)((s.uses & (0x0C | MonsterBit)) | KeepLook(s));
            c.life = FoodState.CookedLife(s, c);
            return c;
        }
        /// <summary>One of this cut as Dried Meat (it keeps: always fresh).</summary>
        public static ItemStack Dried(ItemStack s)
        {
            var c = ItemStack.Of(ItemKind.DriedMeat, 1);
            c.uses = (byte)((s.uses & (0x0C | MonsterBit)) | KeepLook(s));
            c.life = 0;
            return c;
        }

        /// <summary>Meat's stage, for its pictures and models: 0 raw, 1 cooked, 2 well done, 3 burnt, 4 smoked, 5 dried.</summary>
        public static int MeatStage(ItemStack s) => s.kind == ItemKind.CookedMeat ? 1 + Doneness(s) : s.kind == ItemKind.SmokedMeat ? 4 : s.kind == ItemKind.DriedMeat ? 5 : 0;

        // ---- fat and tallow in sizes (2026-10-30 01:48, user: "lets cut fat and tallow up into small medium and large"): kept in ItemStack.uses -
        // bit 0 tallow (rendered); bits 1 - 2 its size, as a crude cut's (0 medium, so fat kept before this is medium; 1 small; 2 large). A small
        // piece feeds and burns half what a medium one does, a large one 1.75 times (CutFood)
        static readonly string[] FatSizeName = { "Small", "Medium", "Large" };
        /// <summary>Is it tallow (rendered fat)?</summary>
        public static bool IsTallow(ItemStack s) => s.kind == ItemKind.Fat && (s.uses & 1) != 0;
        /// <summary>A piece of fat's or tallow's size: 0 small, 1 medium, 2 large.</summary>
        public static int FatSize(ItemStack s) { int b = (s.uses >> 1) & 3; return b == 1 ? 0 : b == 2 ? 2 : 1; }
        /// <summary>How much a piece of fat or tallow of its size gives, against a medium one (food, fuel).</summary>
        public static float FatScale(ItemStack s) => CutFood[FatSize(s)];
        /// <summary>A piece of raw fat (or tallow) of this size (0 small, 1 medium, 2 large).</summary>
        public static ItemStack FatPiece(int size, bool tallow = false)
        {
            var f = ItemStack.Of(ItemKind.Fat, 1);
            f.uses = (byte)((tallow ? 1 : 0) | (size == 0 ? 1 : size == 2 ? 2 : 0) << 1);
            return f;
        }

        /// <summary>This piece of fat or tallow at another size (0 small, 1 medium, 2 large), count of them - everything else about it (tallow
        /// or raw, its state: fresh or going off, frozen, soft) kept (2026-10-30 03:02: broken down and pressed together on the grid).</summary>
        public static ItemStack FatResized(ItemStack s, int size, int count)
        {
            var f = s;
            f.count = count;
            f.uses = (byte)((s.uses & ~6) | (size == 0 ? 1 : size == 2 ? 2 : 0) << 1);
            return f;
        }

        /// <summary>Is this kind ever something eaten (meat, an egg)?</summary>
        public static bool IsFoodKind(ItemKind k) => IsMeatCut(k) || k == ItemKind.Egg || k == ItemKind.Fat || k == ItemKind.SpoiledMeat;   // (spoiled meat: it can be eaten, and makes you sick - FoodState.AfterEating)

        /// <summary>Hunger a bite of it fills (0: not food) - less once it's stale or rotten (FoodState, 2026-10-29 23:33).</summary>
        public static float Food(ItemStack s) => FreshFood(s) * FoodState.FoodScale(s);
        static float FreshFood(ItemStack s)
        {
            switch (s.kind)
            {
                case ItemKind.RawMeat: return RawFood[Meat(s)] * CutFood[Cut(s)];
                case ItemKind.CookedMeat: return CookedFood[Meat(s)] * CutFood[Cut(s)] * DoneFood[Doneness(s)];   // (well done a little more, burnt little - 01:22)
                case ItemKind.SmokedMeat: return CookedFood[Meat(s)] * CutFood[Cut(s)] * SmokedFood;   // (as cooked - 2026-11-02)
                case ItemKind.DriedMeat: return CookedFood[Meat(s)] * CutFood[Cut(s)] * DriedFood;     // (60% of cooked - it keeps instead)
                case ItemKind.Egg: return s.uses == 1 ? 4f : 1f;
                case ItemKind.SpoiledMeat: return 0.5f;   // (it barely fills, and it comes back up - FoodState.AfterEating (2026-10-30 03:22, user: "lets add a spoiled meat item"))
                case ItemKind.Fat: return (IsTallow(s) ? 2f : 1f) * FatScale(s);   // (raw fat a little; tallow a little more - 21:35; by its size, 01:48)
                default: return 0f;
            }
        }
        public static bool IsFood(ItemStack s) => Food(s) > 0f;

        // ---- food tiers, 0 - 9 (2026-11-03 00:02, user: "ok letsput food in tears" / "0-9"; chose: how hard it is to make), shown by its name
        // as the blocks' and tools' are (BlockTiers.Suffix). It doesn't change how it feeds or keeps:
        //   tier 0  meat - raw, cooked, burnt, dried, spoiled (2026-11-03 14:48, user: "Lets move all meat to tear 0"; cooked meat was 1,
        //           smoked 2, dried 3 till then); a raw egg, raw fat
        //   tier 1  smoked and well-done meat (15:16, user: "Lets put all smoked and well done on tear 1"); a cooked egg, tallow
        //   tier 2 - 9  open
        /// <summary>A food's tier, 0 - 9; -1 if it isn't food.</summary>
        public static int FoodTier(ItemStack s)
        {
            if (s.IsEmpty || !IsFoodKind(s.kind)) return -1;
            switch (s.kind)
            {
                case ItemKind.RawMeat: case ItemKind.DriedMeat: case ItemKind.SpoiledMeat: return 0;   // (meat 0 - 14:48)
                case ItemKind.SmokedMeat: return 1;   // (smoked, and well done, 1 - 15:16)
                case ItemKind.CookedMeat: return IsSmoked(s) || Doneness(s) == 1 ? 1 : 0;
                case ItemKind.Egg: return s.uses == 1 ? 1 : 0;
                case ItemKind.Fat: return IsTallow(s) ? 1 : 0;
                default: return 0;
            }
        }

        /// <summary>Does it cook, held to a lit campfire (raw meat, a raw egg)?</summary>
        public static bool Cooks(ItemStack s) => s.kind == ItemKind.RawMeat || (s.kind == ItemKind.CookedMeat && Doneness(s) < 2) || (s.kind == ItemKind.Fat && !IsTallow(s));   // (an egg no longer cooks - the Cooked Egg out of the game for now, 2026-11-03 16:47, user: "get riid of the cooked egg for now")   // (raw fat renders to tallow - 21:35)
        /// <summary>One of it, cooked.</summary>
        public static ItemStack Cooked(ItemStack s)
        {
            bool once = s.kind == ItemKind.Egg || s.kind == ItemKind.Fat;   // (a cooked egg; tallow)
            var c = ItemStack.Of(once ? s.kind : ItemKind.CookedMeat, 1);
            c.uses = once ? (byte)1 : (byte)((s.uses & (0x0C | MonsterBit)) | KeepLook(s));   // (beast or monster, and its cut's size - in the one look)
            if (s.kind == ItemKind.Fat) c.uses = (byte)(1 | (s.uses & 6));   // (tallow of the fat's size - 01:48)
            if (s.kind == ItemKind.CookedMeat) c.uses = (byte)((s.uses & (0x0C | MonsterBit | SmokedBit)) | KeepLook(s) | Mathf.Min(2, Doneness(s) + 1) << 4);   // (smoked meat stays smoked - 2026-11-02)   // (cooked on: well done, then burnt - 01:22)
            c.life = FoodState.CookedLife(s, c);   // (as stale or rotten as it was - thawed by the fire; tallow keeps: 2026-10-29 23:33)
            FoodState.SetTemp(ref c, FoodState.OffFire);   // (fresh off the fire, Warm - its own temperature, 2026-11-07 00:11)
            return c;
        }

        /// <summary>Its name, or null if it isn't one of these - "Frozen", "Soft", "Stale", "Rotten" before it as it is (FoodState).</summary>
        public static string Name(ItemStack s) { var n = PlainName(s); return n == null ? null : FoodState.Prefix(s) + n; }
        static string PlainName(ItemStack s)
        {
            switch (s.kind)
            {
                case ItemKind.RawMeat: return CutName[Cut(s)] + " Crude Cut of Raw " + MeatName[Meat(s)];
                case ItemKind.CookedMeat: return CutName[Cut(s)] + " Crude Cut of " + (IsSmoked(s) ? (Doneness(s) == 0 ? "Smoked" : "Smoked " + DoneName[Doneness(s)]) : DoneName[Doneness(s)]) + " " + MeatName[Meat(s)];   // (the old smoked - 2026-11-02 19:20)
                case ItemKind.SmokedMeat: return CutName[Cut(s)] + " Crude Cut of Smoked " + MeatName[Meat(s)];   // (22:20)
                case ItemKind.DriedMeat: return CutName[Cut(s)] + " Strip of Dried " + MeatName[Meat(s)];
                case ItemKind.Hide: return "Hide";
                // a bear's (2026-10-31, user: "Lets make a bear"; chose its hide, claws and teeth)
                case ItemKind.BearHide: return "Bear Hide";
                case ItemKind.BearClaw: return "Bear Claw";
                case ItemKind.BearTooth: return "Bear Tooth";
                // a spider's (2026-11-07, user chose new spider parts)
                case ItemKind.SpiderSilk: return "Spider Silk";
                case ItemKind.SpiderFang: return "Spider Fang";
                case ItemKind.SpiderChitin: return SpiderChitinModel.Name(s);
                case ItemKind.SpiderHead: return "Spider Head";   // (2026-11-07 22:03)   // (whole, a half or a square - 2026-11-07 22:00)
                case ItemKind.Wool: return "Wool";
                case ItemKind.Feather: return "Feather";
                case ItemKind.Egg: return s.uses == 1 ? "Cooked Egg" : "Egg";
                case ItemKind.Animal: return Beast.NameOf((Species)Sp(s)) + " (Spawn)";
                // bones (2026-10-29 17:59 - butchered from a body with a flint knife) and what's made of them
                case ItemKind.SmallBone: return "Small Bone";
                case ItemKind.MediumBone: return "Medium Bone";
                case ItemKind.LargeBone: return "Large Bone";
                case ItemKind.BoneMeal: return "Bone Meal";
                case ItemKind.BoneNeedle: return "Bone Needle";
                // fat (21:35, user: "Lets add fat as an item") - butchered from any farm animal; rendered over a campfire, Tallow
                // spoiled meat (2026-10-30 03:22, user: "lets add a spoiled meat item"): rotten meat kept on past rotten (CarriedHeat) - one shapeless lump, whatever it was; it doesn't spoil further
                case ItemKind.SpoiledMeat: return "Spoiled Meat";
                case ItemKind.Fat: return FatSizeName[FatSize(s)] + (IsTallow(s) ? " Cake of Tallow" : " Lump of Fat");   // ("Fat" / "Tallow" till 01:48)
                default: return null;
            }
        }

        /// <summary>What you're told eating it.</summary>
        public static string EatNote(ItemStack s) => FoodState.EatNote(s, FreshEatNote(s));
        static string FreshEatNote(ItemStack s) =>
            s.kind == ItemKind.SpoiledMeat ? "it's spoiled - you gag it down, and it comes back up; you feel sick"
          : s.kind == ItemKind.RawMeat && IsSpiderMeat(s) ? "you eat the raw spider meat - cold and wet, and it tastes of moss and copper"
          : s.kind == ItemKind.RawMeat && IsMonsterMeat(s) ? "you eat the raw monster meat - grey and stringy, and it tastes of pennies"
          : s.kind == ItemKind.RawMeat ? "you eat the raw meat - cold, and it tastes of nothing"
          : s.kind == ItemKind.Egg && s.uses == 0 ? "you swallow the egg raw"
          : s.kind == ItemKind.Fat && !IsTallow(s) ? "you chew the raw fat - it coats your mouth"
          : s.kind == ItemKind.Fat ? "you eat the tallow - waxy, and it sits heavy"
          : s.kind == ItemKind.SmokedMeat ? "you eat the smoked " + MeatName[Meat(s)].ToLowerInvariant() + " - it tastes of woodsmoke"
          : s.kind == ItemKind.DriedMeat ? "you chew the dried " + MeatName[Meat(s)].ToLowerInvariant() + " - tough and dark, it takes a long while"
          : s.kind == ItemKind.CookedMeat && Doneness(s) == 2 ? "you chew the burnt " + MeatName[Meat(s)].ToLowerInvariant() + " - it crunches, and tastes of ash"
          : s.kind == ItemKind.CookedMeat && Doneness(s) == 1 ? "you eat the well-done " + MeatName[Meat(s)].ToLowerInvariant() + " - dry, but it fills you"
          : "you eat the " + (PlainName(s) ?? "food").ToLowerInvariant();

        // ------------------------------------------------------------------ pictures

        static readonly Texture2D[] raw = new Texture2D[18], cooked = new Texture2D[54], spawn = new Texture2D[7], smokedPic = new Texture2D[36];   // (six meats since 2026-11-08 03:28)   // (smokedPic: smoked, then dried - 2026-11-02)   // (raw: species x 3 cuts; cooked: and x 3 - cooked, well done, burnt - a bear's as a cow's)
        static Texture2D hide, wool, feather, egg, cookedEgg, boneMeal, boneNeedle, bearHide, bearClaw, bearTooth, spiderSilk, spiderFang, spiderChitin;
        static readonly Texture2D[] bone = new Texture2D[3];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            for (int i = 0; i < spawn.Length; i++) spawn[i] = null;
            for (int i = 0; i < raw.Length; i++) raw[i] = null;
            for (int i = 0; i < cooked.Length; i++) cooked[i] = null;
            for (int i = 0; i < smokedPic.Length; i++) smokedPic[i] = null;
            hide = wool = feather = egg = cookedEgg = boneMeal = boneNeedle = bearHide = bearClaw = bearTooth = null;
            for (int i = 0; i < 3; i++) bone[i] = null;
        }

        /// <summary>Its picture, or null if it isn't one of these.</summary>
        public static Texture Icon(ItemStack s)
        {
            int i = IsMeatCut(s.kind) ? LookOf(s) : Sp(s);   // (meat: its look - a spawn: its species)
            switch (s.kind)
            {
                case ItemKind.RawMeat: { int c = Cut(s), k = i * 3 + c; return raw[k] != null ? raw[k] : raw[k] = MeatModel.Icon(i, false, c) ?? Draw(CutName[c] + " Raw " + MeatName[Meat(s)] + " Icon", CutRows(Mathf.Min(i, 3), c), RawCol(Mathf.Min(i, 3))); }   // (baked from its model since 23:52; the drawn one if that won't load)
                case ItemKind.CookedMeat: { int c = Cut(s), dn = Doneness(s), k = (i * 3 + c) + 18 * dn; return cooked[k] != null ? cooked[k] : cooked[k] = MeatModel.Icon(i, 1 + dn, c) ?? Draw(CutName[c] + " Cooked " + MeatName[Meat(s)] + " Icon", CutRows(Mathf.Min(i, 3), c), CookedCol(Mathf.Min(i, 3))); }
                case ItemKind.SmokedMeat: case ItemKind.DriedMeat: { int c = Cut(s), dr = s.kind == ItemKind.DriedMeat ? 1 : 0, k = (i * 3 + c) * 2 + dr; return smokedPic[k] != null ? smokedPic[k] : smokedPic[k] = MeatModel.Icon(i, 4 + dr, c) ?? Draw(CutName[c] + (dr == 1 ? " Dried " : " Smoked ") + MeatName[Meat(s)] + " Icon", CutRows(Mathf.Min(i, 3), c), CookedCol(Mathf.Min(i, 3))); }   // (baked from their model - 2026-11-02)
                case ItemKind.Hide: return hide != null ? hide : hide = Draw("Hide Icon", HideRows, HideCol);
                case ItemKind.BearHide: return bearHide != null ? bearHide : bearHide = Draw("Bear Hide Icon", BearHideRows, BearHideCol);
                case ItemKind.BearClaw: return bearClaw != null ? bearClaw : bearClaw = Draw("Bear Claw Icon", BearClawRows, BearClawCol);
                case ItemKind.BearTooth: return bearTooth != null ? bearTooth : bearTooth = Draw("Bear Tooth Icon", BearToothRows, BearClawCol);
                case ItemKind.SpiderSilk: return spiderSilk != null ? spiderSilk : spiderSilk = SilkModel.Icon() ?? Draw("Spider Silk Icon", SpiderSilkRows, SpiderCol);   // (baked from its model since 21:18; the drawn one if that won't load)
                case ItemKind.SpiderFang: return spiderFang != null ? spiderFang : spiderFang = Draw("Spider Fang Icon", SpiderFangRows, SpiderCol);
                case ItemKind.SpiderHead: return SpiderHeadModel.Icon() ?? (spiderChitin != null ? spiderChitin : spiderChitin = Draw("Spider Chitin Icon", SpiderChitinRows, SpiderCol));   // (baked from its model - 2026-11-07 22:03)
                case ItemKind.SpiderChitin: return SpiderChitinModel.Stage(s) > 0 ? SpiderChitinModel.Icon(SpiderChitinModel.Stage(s)) : spiderChitin != null ? spiderChitin : spiderChitin = SpiderChitinModel.Icon() ?? Draw("Spider Chitin Icon", SpiderChitinRows, SpiderCol);   // (baked from its model since 21:52 - the spider's own colours; the drawn one if that won't load)
                case ItemKind.Wool: return wool != null ? wool : wool = Draw("Wool Icon", WoolRows, WoolCol);
                case ItemKind.Feather: return feather != null ? feather : feather = Draw("Feather Icon", FeatherRows, FeatherCol);
                case ItemKind.Egg:   // (baked from its model since 2026-11-03 16:29 - EggModel; the drawn ones if those won't load)
                    if (s.uses == 1) return cookedEgg != null ? cookedEgg : cookedEgg = EggModel.Icon(true) ?? Draw("Cooked Egg Icon", FriedRows, FriedCol);
                    return egg != null ? egg : egg = EggModel.Icon(false) ?? Draw("Egg Icon", EggRows, EggCol);
                case ItemKind.Animal: return spawn[i] != null ? spawn[i] : spawn[i] = ((Species)i == Species.Spider ? SpiderSpawnArt.Icon() : null) ?? Draw(Beast.NameOf((Species)i) + " Spawn Icon", SpawnRows[i], SpawnCol[i]);   // (the spider's: a close 3/4 shot of its model, baked - 2026-11-07 22:30; the drawn one if that won't load)
                case ItemKind.SmallBone: return bone[0] != null ? bone[0] : bone[0] = BoneModel.Icon(0) ?? Draw("Small Bone Icon", SmallBoneRows, BoneCol);   // (baked from its model since 21:13; the drawn one if that won't load)
                case ItemKind.MediumBone: return bone[1] != null ? bone[1] : bone[1] = BoneModel.Icon(1) ?? Draw("Medium Bone Icon", MediumBoneRows, BoneCol);
                case ItemKind.LargeBone: return bone[2] != null ? bone[2] : bone[2] = BoneModel.Icon(2) ?? Draw("Large Bone Icon", LargeBoneRows, BoneCol);
                case ItemKind.BoneMeal: return boneMeal != null ? boneMeal : boneMeal = BoneBitsModel.MealIcon() ?? Draw("Bone Meal Icon", BoneMealRows, BoneCol);   // (baked from its model since 2026-10-30 01:41; the drawn one if that won't load)
                case ItemKind.BoneNeedle: return boneNeedle != null ? boneNeedle : boneNeedle = BoneBitsModel.NeedleIcon() ?? Draw("Bone Needle Icon", NeedleRows, BoneCol);
                case ItemKind.SpoiledMeat: return SpoiledMeatModel.Icon();   // (baked from its model - 2026-10-30 03:22, user: "lets add a spoiled meat item")
                case ItemKind.Fat: return FatModel.Icon(IsTallow(s), FatSize(s));   // (baked from its model - 21:35; its size, 01:48)
                default: return null;
            }
        }

        static Color32 C(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        // ---- bones (2026-10-29): old ivory - W the bone, w its light side, d its shadowed edge and pits
        static Color32 BoneCol(char c) => c == 'W' ? C(212, 200, 168) : c == 'w' ? C(236, 228, 204) : c == 'd' ? C(150, 136, 106) : c == 'm' ? C(84, 66, 50) : None;   // (m the marrow in a break, 21:10)
        // a small bone (21:10): a piece of the shaft, broken both ends, splinters and marrow at each
        static readonly string[] SmallBoneRows =
        {
            "................",
            "................",
            "................",
            "................",
            "...........w....",
            "..........wW.w..",
            ".........wmmWd..",
            "........wWmdd...",
            ".......wWWd.....",
            "......wWWd......",
            ".....wWWd.......",
            "...wmmWd........",
            "..wWmmd.........",
            "...d.d..........",
            "................",
            "................",
        };
        // a medium bone (21:10): a large bone snapped in half - its doubled knuckle, the shaft to a ragged break
        static readonly string[] MediumBoneRows =
        {
            "................",
            "...........ww...",
            "..........wWWww.",
            "..........WWWWWd",
            "...........WWWdd",
            "..........wWWd..",
            ".........wWWd...",
            "........wWWd....",
            ".......wWWd.....",
            "......wWWd......",
            ".....wmmd.......",
            "....wmmd........",
            "...W.Wd.........",
            "....d...........",
            "................",
            "................",
        };
        // a large bone: long and stout, a thigh bone, its knuckles big and doubled
        static readonly string[] LargeBoneRows =
        {
            "...........ww...",
            "..........wWWww.",
            "..........WWWWWd",
            "...........WWWdd",
            "..........wWWd..",
            ".........wWWd...",
            "........wWWd....",
            ".......wWWd.....",
            "......wWWd......",
            ".....wWWd.......",
            "....wWWd........",
            ".ww.WWd.........",
            "wWWWWd..........",
            "wWWWWd..........",
            ".WWdd...........",
            "..dd............",
        };
        // bone meal: a little heap of pale grit
        static readonly string[] BoneMealRows =
        {
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            "................",
            ".......w........",
            "......wWw.......",
            ".....wWdWw......",
            "....wWWWWdw.....",
            "...wWdWWWWWw....",
            "..wWWWWdWWWdw...",
            ".dWWdWWWWWdWWd..",
            "..dddddddddddd..",
            "................",
        };
        // a bone needle: a thin sliver, its eye at the top
        static readonly string[] NeedleRows =
        {
            "................",
            "............ww..",
            "...........wdw..",
            "...........ww...",
            "..........wd....",
            ".........wd.....",
            "........wd......",
            ".......wd.......",
            "......wd........",
            ".....wd.........",
            "....wd..........",
            "...wd...........",
            "..wd............",
            "..d.............",
            "................",
            "................",
        };
        static readonly Color32 None = new Color32(0, 0, 0, 0);

        // a cut's picture: a small cut a rough strip of meat; a medium cut a joint; a large cut a big slab (a chicken's medium and large: the
        // meat of its leg) - no bones in them (18:19, user: "Take the bones out": bones are butchered out on their own)
        static string[] CutRows(int species, int cut) => cut == 0 ? SmallCutRows : species == 3 ? LegRows : cut == 2 ? LargeCutRows : JointRows;
        static readonly string[] SmallCutRows =
        {
            "................",
            "................",
            "................",
            "................",
            "................",
            "......mmm.......",
            "....mmMMMm......",
            "...mMMfMMMmm....",
            "..mMMMMMfMMMm...",
            "..mMfMMMMMMMm...",
            "...mmMMMfMMm....",
            ".....mmmMMm.....",
            "........mm......",
            "................",
            "................",
            "................",
        };
        static readonly string[] LargeCutRows =
        {
            "................",
            "................",
            "................",
            "....mmmmm.......",
            "..mmMMMMMmm.....",
            ".mMMfMMMMMMm....",
            ".mMMMMfMMMMMm...",
            "mMMfMMMMMMMMMm..",
            "mMMMMMMMMMfMMm..",
            "mMMfMMMMMMMMMm..",
            "mMMMMMMMMfMMMm..",
            ".mMMMMMMMMMMm...",
            ".mMMMMMMfMMm....",
            "..mmmmmmmmm.....",
            "................",
            "................",
        };
        // a joint of meat on its bone (beef, mutton, pork): the bone's knuckle at the top left, the meat swelling to the bottom right
        static readonly string[] JointRows =
        {
            "................",
            "................",
            "................",
            "................",
            "....mmmm........",
            "...mMMMMm.......",
            "..mMMMMMMm......",
            "..mMMfMMMMm.....",
            "..mMMMMMfMm.....",
            "..mMfMMMMMMm....",
            "...mMMMMfMMm....",
            "....mMMMMMMm....",
            ".....mmMMMm.....",
            ".......mmm......",
            "................",
            "................",
        };
        // a chicken's leg: the bone's end up at the top right, the drumstick below
        static readonly string[] LegRows =
        {
            "................",
            "................",
            "................",
            "................",
            "................",
            "........mmm.....",
            ".......mMMMm....",
            "......mMMMMm....",
            ".....mMMMMMm....",
            "....mMMfMMMm....",
            "...mMMMMMMm.....",
            "...mMfMMMMm.....",
            "...mMMMMMm......",
            "....mMMMm.......",
            ".....mmm........",
            "................",
        };
        // (meat, its dark edge, its fat) raw and cooked: beef, mutton, pork, chicken
        static readonly Color32[][] RawShades =
        {
            new[] { C(150, 44, 46), C(104, 26, 30), C(222, 196, 186) },
            new[] { C(170, 64, 66), C(120, 40, 44), C(238, 222, 208) },
            new[] { C(222, 140, 138), C(178, 96, 98), C(246, 222, 212) },
            new[] { C(236, 184, 168), C(198, 136, 122), C(248, 230, 218) },
        };
        static readonly Color32[][] CookedShades =
        {
            new[] { C(104, 58, 32), C(62, 34, 18), C(168, 120, 70) },
            new[] { C(128, 76, 42), C(80, 46, 24), C(188, 146, 92) },
            new[] { C(176, 112, 60), C(120, 70, 34), C(222, 180, 120) },
            new[] { C(196, 136, 64), C(140, 88, 36), C(230, 194, 128) },
        };
        static System.Func<char, Color32> RawCol(int i) => MeatCol(RawShades[i], C(214, 206, 190), C(236, 230, 216));
        static System.Func<char, Color32> CookedCol(int i) => MeatCol(CookedShades[i], C(204, 194, 176), C(226, 218, 202));
        static System.Func<char, Color32> MeatCol(Color32[] m, Color32 bone, Color32 boneLight) => c =>
            c == 'W' ? bone : c == 'w' ? boneLight : c == 'M' ? m[0] : c == 'm' ? m[1] : c == 'f' ? m[2] : None;

        // a hide: a brown and white cowhide, laid out flat, its legs' stubs at the corners
        static readonly string[] HideRows =
        {
            "................",
            "..hh........hh..",
            "..hHh......hHh..",
            "...hHHHHHHHHh...",
            "...HHwwHHHHHH...",
            "..hHwwwHHHHHHh..",
            "..HHHwHHHHwwHH..",
            "..HHHHHHHwwwHH..",
            "..HHHHHHHHwHHH..",
            "..hHHwwHHHHHHh..",
            "...HwwwwHHHHH...",
            "...hHwwHHHHHh...",
            "..hHh......hHh..",
            "..hh........hh..",
            "................",
            "................",
        };
        static Color32 HideCol(char c) => c == 'H' ? C(132, 90, 60) : c == 'h' ? C(92, 62, 40) : c == 'w' ? C(222, 212, 196) : None;

        // wool: a soft cream tuft
        static readonly string[] WoolRows =
        {
            "................",
            "................",
            "................",
            "......ww........",
            "....wwWWww.ww...",
            "...wWWWWWWwWWw..",
            "..wWWWcWWWWWWWw.",
            "..WWWWWWWcWWWWw.",
            ".wWWcWWWWWWWWWw.",
            ".wWWWWWWWWcWWW..",
            "..wWWWWcWWWWWw..",
            "...wWWWWWWWWw...",
            "....wwwWWwww....",
            "................",
            "................",
            "................",
        };
        static Color32 WoolCol(char c) => c == 'W' ? C(238, 230, 210) : c == 'w' ? C(204, 194, 170) : c == 'c' ? C(220, 210, 188) : None;

        // a feather: white, its quill down to the bottom left
        static readonly string[] FeatherRows =
        {
            "................",
            "............FF..",
            "..........FFFF..",
            ".........FFFFF..",
            "........FFFFf...",
            ".......FFFFf....",
            "......FFFFf.....",
            ".....FFFsf......",
            "....FFFsF.......",
            "...FFFsF........",
            "...FFsF.........",
            "....s...........",
            "...s............",
            "..s.............",
            "................",
            "................",
        };
        static Color32 FeatherCol(char c) => c == 'F' ? C(236, 234, 228) : c == 'f' ? C(196, 194, 186) : c == 's' ? C(160, 148, 124) : None;

        // an egg, and one cooked (fried: its white spread, the yolk up)
        static readonly string[] EggRows =
        {
            "................",
            "................",
            "......EEEE......",
            ".....EEEEEE.....",
            "....EEEhEEEE....",
            "....EEhEEEEE....",
            "...EEEEEEEEEE...",
            "...EEEEEEEEEE...",
            "...EEEEEEEEEe...",
            "...EEEEEEEEEe...",
            "....EEEEEEEe....",
            "....eEEEEEee....",
            ".....eeeeee.....",
            "................",
            "................",
            "................",
        };
        static Color32 EggCol(char c) => c == 'E' ? C(232, 218, 190) : c == 'h' ? C(250, 244, 230) : c == 'e' ? C(190, 172, 142) : None;
        static readonly string[] FriedRows =
        {
            "................",
            "................",
            "....WWWW........",
            "...WWWWWWW......",
            "..WWWWWWWWWW....",
            "..WWWWYYWWWWW...",
            ".WWWWYYYYWWWWW..",
            ".WWWWYYyYWWWWW..",
            "..WWWWYYWWWWWW..",
            "..WWWWWWWWWWw...",
            "...WWWWWWWWw....",
            "....wwWWWww.....",
            "................",
            "................",
            "................",
            "................",
        };
        static Color32 FriedCol(char c) => c == 'W' ? C(244, 240, 230) : c == 'w' ? C(206, 198, 180) : c == 'Y' ? C(236, 170, 40) : c == 'y' ? C(252, 210, 110) : None;

        // the animals themselves, side on, facing right: a cow, a sheep, a pig, a chicken
        static readonly string[][] SpawnRows =
        {
            new[]
            {
                "................",
                "................",
                "................",
                "...........HH...",
                "..........hFFF..",
                "..........FFeFn.",
                "..BBWWBBBBBFFFn.",
                ".BBWWWWBBBBB....",
                "tBBBWWBBBWWB....",
                ".BBBBBBBWWWB....",
                "..BBBBBBBBB.....",
                "..pL.L...L.L....",
                "...L.L...L.L....",
                "...L.L...L.L....",
                "...k.k...k.k....",
                "................",
            },
            new[]
            {
                "................",
                "................",
                "................",
                "................",
                "...wwwwwww......",
                "..wWWWWWWWwFF...",
                ".wWWWWWWWWWFeF..",
                ".wWWWWWWWWWFFFn.",
                ".wWWWWWWWWWw....",
                "..wWWWWWWWw.....",
                "...wwwwwww......",
                "...L.L..L.L.....",
                "...L.L..L.L.....",
                "...k.k..k.k.....",
                "................",
                "................",
            },
            new[]
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "...........rr...",
                "..PPPPPPPPPPPP..",
                ".PPPPPPPPPPPeSS.",
                "cPPPPPPPPPPPPSS.",
                ".PPPPPPPPPPPPP..",
                "..PPPPPPPPPPP...",
                "..pPP.....PPp...",
                "..PP......PP....",
                "..kk......kk....",
                "................",
                "................",
            },
            new[]
            {
                "................",
                "................",
                "................",
                "..........RR....",
                ".........WWWW...",
                ".........WeWWYY.",
                ".........WWWWY..",
                "..TT.....WWWr...",
                "..TTWWWWWWWW....",
                "...WWWWWWWWW....",
                "...WWWwwwWWW....",
                "....WWWWWWW.....",
                "......Y..Y......",
                "......Y..Y......",
                ".....YY.YY......",
                "................",
            },
            new[]   // a bear (2026-10-31): a heavy brown hump, its head low, round ears, a tan muzzle and black nose; short thick legs
            {
                "................",
                "................",
                "................",
                "...........L.L..",
                "....BBBBB..BBBB.",
                "..BBBBBBBBBBBeB.",
                ".BBBBBBBBBBBBBMM",
                ".BBBBBBBBBBBBBMn",
                "tBBBBBBBBBBBB...",
                ".BBBBBBBBBBBB...",
                ".BBBBBBBBBBBB...",
                "..LL.LL...LL.LL.",
                "..LL.LL...LL.LL.",
                "..cc.cc...cc.cc.",
                "................",
                "................",
            },
            new[]   // a quail (2026-11-06, user: "Ok lets make a Quails"): small and round, streaky brown, pale brow and throat, short legs
            {
                "................",
                "................",
                "................",
                "................",
                "................",
                "..........HbH...",
                ".........HbeHk..",
                ".........bbbb...",
                "...BBBBBBBBbb...",
                ".dBsBBsBBBBBB...",
                "ddBBBsBBsBBBB...",
                ".BBsBBBBBsBBB...",
                "..BBBBBBBBBB....",
                "...BBBBBBBB.....",
                ".....L..L.......",
                "....LL.LL.......",
            },
            new[]   // a spider (2026-11-07): a dark body held high on eight long legs, their knees up over it
            {
                "................",
                "...L........L...",
                "..L.L......L.L..",
                ".L...L....L...L.",
                ".L..L.L..L.L..L.",
                "L..L...LL...L..L",
                "L.L...BBBB...L.L",
                "..L..BAAAAB..L..",
                ".L..LBAAAABL..L.",
                ".L.L..BCCB..L.L.",
                "L..L..CeeC..L..L",
                "L.L...LCCL...L.L",
                "..L..L....L..L..",
                ".L..L......L..L.",
                ".L.L........L.L.",
                "L..L........L..L",
            },
        };
        static readonly System.Func<char, Color32>[] SpawnCol =
        {
            c => c == 'B' || c == 'L' || c == 't' || c == 'h' ? C(122, 80, 52) : c == 'W' || c == 'F' ? C(230, 224, 212) : c == 'H' ? C(214, 204, 176)
               : c == 'n' || c == 'p' ? C(214, 150, 150) : c == 'k' || c == 'e' ? C(40, 32, 28) : None,
            c => c == 'W' ? C(238, 230, 210) : c == 'w' ? C(204, 194, 170) : c == 'F' ? C(172, 152, 142) : c == 'n' ? C(214, 150, 150)
               : c == 'L' ? C(152, 134, 126) : c == 'k' || c == 'e' ? C(40, 32, 28) : None,
            c => c == 'P' ? C(230, 162, 158) : c == 'p' || c == 'c' || c == 'r' ? C(198, 124, 124) : c == 'S' ? C(212, 122, 126)
               : c == 'k' || c == 'e' ? C(40, 32, 28) : None,
            c => c == 'W' ? C(240, 238, 232) : c == 'w' || c == 'T' ? C(208, 206, 200) : c == 'R' || c == 'r' ? C(204, 42, 42)
               : c == 'Y' ? C(234, 178, 60) : c == 'e' ? C(30, 26, 24) : None,
            c => c == 'B' || c == 't' ? C(110, 78, 50) : c == 'L' ? C(76, 54, 36) : c == 'M' ? C(170, 136, 98) : c == 'n' || c == 'e' || c == 'k' ? C(30, 26, 24)
               : c == 'c' ? C(220, 210, 186) : None,
            c => c == 'B' ? C(112, 84, 56) : c == 's' ? C(168, 140, 96) : c == 'd' ? C(62, 46, 32) : c == 'H' ? C(70, 52, 34) : c == 'b' ? C(176, 150, 108)
               : c == 'k' ? C(52, 44, 38) : c == 'e' ? C(24, 20, 18) : c == 'L' ? C(176, 134, 108) : None,
            c => c == 'L' ? C(120, 80, 46) : c == 'B' ? C(104, 86, 66) : c == 'A' ? C(70, 56, 42) : c == 'C' ? C(88, 64, 44) : c == 'e' ? C(14, 12, 12) : None,
        };

        // ---- a bear's (2026-10-31, user: "Lets make a bear"; chose its hide, claws and teeth)
        // its hide: a shaggy dark brown pelt laid out flat, its four legs out to the corners and its head's stub at the top
        static readonly string[] BearHideRows =
        {
            "......hHHh......",
            ".h....HHHH....h.",
            ".hH..hHHHHh..Hh.",
            "..hHHHHGHHHHHh..",
            "...HHHGHHHGHH...",
            "...HHHHHHGHHH...",
            "..hHGHHHHHHHHh..",
            "..HHHHHGHHHHHH..",
            "..HHHHHHHHGHHH..",
            "..hHHGHHHHHHHh..",
            "...HHHHHHGHHH...",
            "...hHHGHHHHHh...",
            "..hHHh....hHHh..",
            ".hHh........hHh.",
            ".hh..........hh.",
            "................",
        };
        static Color32 BearHideCol(char c) => c == 'H' ? C(98, 70, 46) : c == 'h' ? C(64, 46, 32) : c == 'G' ? C(136, 108, 78) : None;
        // a claw: long, curved and pale, darker at its root
        static readonly string[] BearClawRows =
        {
            "................",
            "................",
            "................",
            "......dd........",
            ".....dWWw.......",
            ".....dWWWw......",
            "......dWWWw.....",
            ".......dWWWw....",
            "........dWWw....",
            ".........dWWw...",
            "..........dWw...",
            "..........dWw...",
            "...........dw...",
            "...........d....",
            "................",
            "................",
        };
        static Color32 BearClawCol(char c) => c == 'W' ? C(206, 196, 170) : c == 'w' ? C(234, 228, 210) : c == 'd' ? C(120, 104, 82) : c == 'r' ? C(150, 112, 92) : None;
        // a tooth: a long fang, its root darker and stained
        static readonly string[] BearToothRows =
        {
            "................",
            "................",
            "......rrrr......",
            "......rddr......",
            "......dWWd......",
            "......WWWw......",
            "......WWWw......",
            "......WWWw......",
            "......dWWw......",
            ".......WWw......",
            ".......WWw......",
            ".......dWw......",
            "........Ww......",
            "........w.......",
            "................",
            "................",
        };

        // the spider's (2026-11-07): a wad of grey silk, loose strands trailing; a great black fang, curved, its tip red; a plate of its shell,
        // brown with a pale stripe and dark hairs at its edge
        static readonly string[] SpiderSilkRows =
        {
            "................",
            "................",
            "......s.........",
            ".....s..ss......",
            "....sSSSSs.s....",
            "...sSWWSSWSs....",
            "..sSWSSWWSSSs...",
            "..SWSSWSSWWSs...",
            "..SSWWSSWSSWS...",
            "...SSWSWWSSSs...",
            "....sSSWSSSs....",
            ".....sSSSss.s...",
            "...s...ss....s..",
            "..s...s.........",
            "................",
            "................",
        };
        static readonly string[] SpiderFangRows =
        {
            "................",
            "................",
            ".....kkkk.......",
            "....kKKKKk......",
            "....kKgKKk......",
            ".....kKKKk......",
            "......kKKk......",
            "......kKKk......",
            ".......kKk......",
            ".......kKk......",
            "........kKk.....",
            "........kKk.....",
            ".........kR.....",
            "..........r.....",
            "................",
            "................",
        };
        static readonly string[] SpiderChitinRows =
        {
            "................",
            "................",
            "....hhhhhhh.....",
            "...hBBBpBBBh....",
            "..hBBBBpBBBBh...",
            "..hBbBBpBBbBh...",
            "..hBBBBpBBBBh...",
            "..hBbBBpBBbBh...",
            "..hBBBBpBBBBh...",
            "...hBBBpBBBh....",
            "....hBBpBBh.....",
            ".....hBpBh......",
            "......hhh.......",
            "................",
            "................",
            "................",
        };
        static Color32 SpiderCol(char c) => c == 'S' ? C(150, 146, 136) : c == 's' ? C(118, 114, 106) : c == 'W' ? C(196, 192, 182)
            : c == 'K' ? C(40, 32, 28) : c == 'k' ? C(22, 18, 16) : c == 'g' ? C(96, 86, 78) : c == 'R' ? C(120, 36, 30) : c == 'r' ? C(82, 26, 22)
            : c == 'B' ? C(96, 70, 46) : c == 'b' ? C(70, 50, 34) : c == 'p' ? C(150, 124, 92) : c == 'h' ? C(44, 32, 24) : None;

        static Texture2D Draw(string name, string[] rows, System.Func<char, Color32> col)
        {
            var t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[256];
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 16; x++)
                    px[(15 - y) * 16 + x] = col(rows[y][x]);   // (textures count up from the bottom)
            t.SetPixels32(px); t.Apply(false);
            return t;
        }
    }
}
