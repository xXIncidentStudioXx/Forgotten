using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// Look at a block and:
    ///   hold Left Mouse  - break it (takes BlockType.hardness seconds; instant with the test pickaxe)
    ///   Right Mouse      - place the selected block against the face you're looking at
    ///   1-9 / scroll     - choose from the hotbar (the Inventory's bottom row)
    /// What can be placed comes from the Inventory: placing uses it up, breaking a block (or
    /// knocking down a torch) puts it there - except in creative, where nothing runs out.
    /// Aiming walks the block grid directly (no physics), so the targeted block
    /// and face are always exact. A see-through copy of what you're holding shows where it will go.
    /// </summary>
    public class BlockInteractor : MonoBehaviour
    {
        public Camera cam;
        public float reach = 5f;
        public BlockType[] hotbar;

        [Header("Placing")]
        [Tooltip("Wait after the first placement before holding starts repeating.")]
        public float firstRepeatDelay = 0.3f;
        [Tooltip("Delay between placements while Right Mouse stays held.")]
        public float repeatDelay = 0.18f;
        public bool showPlacementPreview = true;

        [Header("Test pickaxe")]
        [Tooltip("Starts you with a pickaxe that breaks any block instantly. For testing.")]
        public bool testPickaxe = true;
        [Tooltip("Seconds between breaks while Left Mouse is held with the pickaxe.")]
        public float pickaxeRepeat = 0.12f;

        [Header("Test torch")]
        [Tooltip("Starts you with simple torches (in creative: all three kinds). Right-click sticks a light on a block, left-click takes it off; holding it lights your way.")]
        public bool testTorch = true;

        Texture2D pickaxeIcon, torchIcon, deadTorchIcon, freshTorchIcon;
        Torches torches;
        Campfires campfires;   // (2026-10-28: the campfires, made with the torches)
        Stakes stakes;         // (2026-10-29: sharpened sticks planted in the ground, made with the campfires)
        Crucibles crucibles;   // (2026-11-08 20:30: Clay Crucibles set down on the ground, each with its 3 x 3 of metal)
        float nextPickTime, swingTime = -10f;
        // F: a lit torch carried in the left hand, so the right hand stays free for the pickaxe or a block
        // (the left hand: whatever's in the Inventory's left-hand slot, beside the hotbar; F swaps it with the right hand's)

        Inventory inventory;
        readonly System.Collections.Generic.List<byte> fellTorches = new System.Collections.Generic.List<byte>();

        ItemKind HeldKind => inventory != null && !inventory.Held.IsEmpty ? inventory.Held.kind : ItemKind.Empty;
        bool HoldingPickaxe => false;   // (the Test Pickaxe gone from the game - 2026-11-25 23:39, user: "lets look at the item code list and remove unused items"; what it did kept, unreached)
        bool HoldingFlintAxe => HeldKind == ItemKind.FlintAxe || HeldKind == ItemKind.ScrapAxe;   // (and the Iron Scrap Axe, swung as it is - 2026-11-12 18:06)
        bool HoldingSword => HeldKind == ItemKind.ScrapSword;   // (the Iron Scrap Sword, 2026-11-27 18:47, user: "Lets make a scrap blade sword"; chose: swung as the axe is - Chop's axe, cutting only what the knife cuts)
        bool HoldingScrapPick => HeldKind == ItemKind.ScrapPickaxe;   // (2026-10-31: breaks stone - Chop's pick)
        bool HoldingStoneHammer => HeldKind == ItemKind.StoneHammer;   // (2026-11-18 20:48: swung - Chop's hammer)
        bool HoldingFlintKnife => HeldKind == ItemKind.FlintKnife;   // (2026-10-26 19:07: cuts leaves and grass, pulls rope grass's fiber at a click; a weapon in the ready stance)   // (2026-10-26: chops wood; a weapon in the ready stance)
        bool HoldingShovel => HeldKind == ItemKind.Shovel || HeldKind == ItemKind.ScrapShovel;   // (2026-10-27: digs soft ground, scooping it into the pack; a weapon in the ready stance)   // (and the Iron Scrap Shovel, dug with as it is - 2026-11-12 18:06)
        bool HoldingTorch => HeldKind == ItemKind.Torch;
        bool HoldingDeadTorch => HeldKind == ItemKind.PutOutTorch;
        bool HoldingFreshTorch => HeldKind == ItemKind.UnlitTorch;
        bool HoldingBurntTorch => HeldKind == ItemKind.BurntTorch;   // (put up where it's aimed, as the others are - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod")
        bool HoldingAnyTorch => HoldingTorch || HoldingDeadTorch || HoldingFreshTorch || HoldingBurntTorch;
        // what a torch put up from the hand is
        byte HeldTorchKind => HoldingTorch ? TorchChange.Lit : HoldingFreshTorch ? TorchChange.Fresh : HoldingBurntTorch ? TorchChange.Burnt : TorchChange.PutOut;
        // the stick the torch in hand was made with (Durability.Handle - 2026-10-30 03:28, user: "lets make torches respect the stick you use and lets throw bones in there to")
        int HeldTorchHandle => Durability.HandleLook(inventory.Held);   // (4: a fallen birch stick's bark - 2026-11-28)
        BlockType SelectedBlock => HeldKind == ItemKind.Block ? inventory.Held.block : null;
        // the torch in the left hand (F) needs a lit one to carry
        ItemStack LeftHand => inventory != null ? inventory.Worn(Inventory.Gear.LeftHand) : default;
        bool CarryingLeftTorch => !LeftHand.IsEmpty && LeftHand.kind == ItemKind.Torch;   // (a lit one lights the way)
        // blocks carried in the left hand (2026-10-25) are put down with a right click when the right hand has nothing a right
        // click does - empty, or a pickaxe, a stick and the like (a block, a torch or a creature's spawn in the right hand goes first)
        // A click's blow on a rat or an animal (2026-11-10, with the ready combat system retired - see the "Old Combat" folder): what was a
        // tool's still is (a pickaxe, the flint axe, the shovel 2; the flint knife 1.5; a bare hand 1), and the old weapons strike as tools do
        // now - the Rusted Blade and a Large Bone 2, a sharpened stick 1.5
        float StrikeDamage => HoldingSword ? 3f : HoldingPickaxe || HoldingFlintAxe || HoldingShovel || HeldKind == ItemKind.LargeBone ? 2f
            : HoldingFlintKnife || (inventory != null && SharpStick.Is(inventory.Held)) ? 1.5f : 1f;
        bool RightHandFree => HeldKind != ItemKind.Block && HeldKind != ItemKind.PaleSlime && HeldKind != ItemKind.Rat && HeldKind != ItemKind.Animal && !BeastItems.IsFoodKind(HeldKind) && !HoldingAnyTorch;
        bool PlacingLeft => SelectedBlock == null && RightHandFree && inventory != null && inventory.LeftBlock != null;
        // the block a right click puts down: the right hand's, or else the left hand's
        BlockType PlacingBlock => SelectedBlock ?? (PlacingLeft ? inventory.LeftBlock : null);
        void UsePlaced(bool left) { if (left) inventory.UseLeft(); else inventory.UseHeld(); }

        BlockWorld world;
        PlayerController player;
        // the last thing put down - when, where (its middle, or the face a torch went on) and whether a torch - for the
        // body's reach to put it there (PlayerModel.PlaceArm; 2026-10-23 02:40)
        public float PlacedAt { get; private set; } = -9f;
        public Vector3 PlacedPoint { get; private set; }
        public bool PlacedTorch { get; private set; }
        // and for lighting something with the torch (PlayerModel.LightArm; 2026-10-26, user: "let's put ... lighting with torch animation
        // in the game"): when a lit torch last lit an unlit one or set a pale slime alight, and where (the torch's head, or where the slime
        // was struck)
        public float LitAt { get; private set; } = -9f;
        public Vector3 LitPoint { get; private set; }
        void NoteLit(Vector3 at) { LitAt = Time.time; LitPoint = at; LitLeft = false; LitWithLeft = false; }
        /// <summary>The last lighting was done with the lit torch or burning plank in his left hand (2026-11-27 00:01): PlayerModel.LightArm reaches with the left arm.</summary>
        public bool LitWithLeft { get; private set; }
        void NoteLitWithLeft(Vector3 at) { NoteLit(at); LitWithLeft = true; }
        // (2026-11-27 00:01, user: "lets alow for lighting thing with the left hand": a lit torch or a burning plank in the left hand lights what the right's would
        //  - a placed torch, a campfire, a pale slime, and the unlit torch or put-out plank in the right hand - when the right hand isn't a fire itself)
        bool LeftLights => !LeftHand.IsEmpty && (LeftHand.kind == ItemKind.Torch || LeftHand.kind == ItemKind.BurningPlank);
        bool RightLights => HeldKind == ItemKind.Torch || HeldKind == ItemKind.BurningPlank;
        /// <summary>The last lighting was of the torch in his own left hand (the burning plank, 2026-10-28): PlayerModel holds it up and brings the flame to it.</summary>
        public bool LitLeft { get; private set; }

        // Is there lava along the view, within reach, before anything solid? (where: the point it's met)
        bool LavaInReach(out Vector3 at)
        {
            at = default;
            if (cam == null || world == null) return false;
            Vector3 o = cam.transform.position, d = cam.transform.forward;
            for (float t = 0.2f; t <= reach; t += 0.1f)
            {
                var p = o + d * t;
                var c = Vector3Int.FloorToInt(p);
                var b = world.GetBlockType(c);
                if (b == null) continue;
                if (b.liquid)
                {
                    if (string.IsNullOrEmpty(b.liquidGroup) || b.liquidGroup == "lava") { at = p; return true; }
                    continue;   // (water: looked through)
                }
                if (b.isSolid && !b.cross) return false;
            }
            return false;
        }
        // a torch's head: up its stick from its middle (it leans out from a wall)
        // lighting with the fire in the left hand (2026-11-27 00:01): true if it lit something (else the click goes on as it would)
        bool TryLightWithLeft()
        {
            if (aimFire)
            {
                var fire = campfires.At(fireCell);
                var hk = HeldKind;
                if (fire == null || fire.lit || fire.burnt || Skewer.Loaded(inventory.Held) || CampfireRigs.Is(hk)) return false;
                Vector3 fireAt = (Vector3)fireCell + new Vector3(0.5f, 0.35f, 0.5f);
                if (!campfires.Kindle(fireCell)) return false;   // (nothing in it to burn: the click picks it up, or whatever it would)
                swingTime = Time.time; NoteLitWithLeft(fireAt); ChopSound.Play(fireAt, 0.5f);
                return true;
            }
            if (aimTorch)
            {
                if (torches.IsLit(torchCell)) return false;
                torches.TryGetTorch(torchCell, out _, out _, out var tn);
                if (!torches.SetLit(torchCell, true)) return false;
                swingTime = Time.time;
                NoteLitWithLeft(TorchHead(torchCell));
                AskTorch(torchCell, tn, (byte)(TorchChange.Lit | Torches.HandleBits(torches.HandleAt(torchCell))));
                ChopSound.Play(TorchHead(torchCell), 0.5f);   // (a low whump as it catches)
                return true;
            }
            if (cam != null)
            {
                var eye = cam.transform.position;
                var slime = Forgotten.Creatures.PaleSlime.Pick(eye, cam.transform.forward, reach, out float sd);
                if (slime != null && (!hasTarget || sd < Vector3.Distance(eye, (Vector3)targetCell + Vector3.one * 0.5f)))
                {
                    slime.Ignite();
                    swingTime = Time.time;
                    NoteLitWithLeft(eye + cam.transform.forward * sd);
                    return true;
                }
            }
            // the unlit or put-out torch, or the put-out plank, in the right hand - aimed at nothing it would be put on: lit from the left
            if (!hasTarget && (HoldingFreshTorch || HoldingDeadTorch || HeldKind == ItemKind.PutOutPlank))
            {
                bool lit = HeldKind == ItemKind.PutOutPlank ? inventory.RelightHeldPlank() : inventory.LightHeldAnyTorch();
                if (!lit) return false;
                swingTime = Time.time;
                NoteLitWithLeft(transform.position + Vector3.up * 1.2f + transform.forward * 0.35f);
                ChopSound.Play(transform.position + Vector3.up * 1.2f, 0.5f);
                return true;
            }
            return false;
        }

        Vector3 TorchHead(Vector3Int cell)
        {
            if (torches.TryGetTorch(cell, out var c, out var r, out _)) return c + r * Vector3.up * 0.18f;
            return (Vector3)cell + Vector3.one * 0.5f;
        }
        /// <summary>Whether the last thing put down went from the left hand (the body reaches with the left arm).</summary>
        public bool PlacedLeft { get; private set; }
        /// <summary>Whether the last thing put down went from the Wooden Tongs - a hot thing held in them (PlayerModel's tong place, 2026-11-23).</summary>
        public bool PlacedTongs { get; private set; }
        void NotePlaced(Vector3 point, bool torch, bool left = false) { PlacedAt = Time.time; PlacedPoint = point; PlacedTorch = torch; PlacedLeft = left;
            PlacedTongs = !torch && !left && inventory != null && WoodenTongs.Is(inventory.LeftItem.kind) && CarriedHeat.TooHotToHold(inventory.Held); }
        // and for punching (PlayerModel.Punch; 2026-10-23 02:50): when the last blow was struck (a left click), whether
        // you're breaking a block by hand right now (held down: he keeps punching at it), and where you're aiming - the
        // thing in front of you, or a little way out if there's nothing in reach
        public float PunchAt { get; private set; } = -9f;
        public bool HandBreaking { get; private set; }
        public Vector3 AimPoint { get; private set; }
        float aimDist = 1.5f;
        void NotePunch() { PunchAt = Time.time; }
        // (2026-11-11 01:46: and he swings whenever you click - at a block or the air too - and the tools' blows at blocks are held and let go the same: Chop)
        // Heavy swings (2026-11-11, user: "ok lets do a heavy swing done by holding down the the attack/tool use button"). A blow at a rat or an animal now comes as Left Mouse is let go, not
        // pressed. A tap is the usual blow. Held, he draws back (Heavy01 climbs from HeavyHold to HeavyFull; PlayerModel's wind-up) and, let
        // go once it's full, it's a heavy: HeavyDamage times the blow, HeavyWear uses off a tool, a louder noise (HeavyNoise). Let go
        // part way, it's an ordinary blow. It strikes whatever is aimed at when it's let go - turned away, it swings at the air.
        // (2026-11-12 15:39, user: "Ok heavy attaks a clunky to use" - blows felt late, the charge too slow and unclear): quicker - drawn back from HeavyHold 0.12 s (was 0.2), full at HeavyFull 0.45 s (was 0.7) - and, full, a creak of
        // the arm drawn tight (HeavyReadySound, once a hold) so you know it's ready
        public const float HeavyHold = 0.12f, HeavyFull = 0.45f, HeavyDamage = 2f;
        bool heavyRung;   // (the ready creak played this hold)
        // the swing's cool-down (2026-11-12 15:51, user: "Lets put a slight cool down on swinging so it cant just be spamed"): at creatures and the air, StrikeEvery between blows, HeavyRecover after a heavy;
        // at blocks the tools keep their own pace (every) and a heavy holds the next off HeavyRecoverTimes that
        const float StrikeEvery = 0.5f, HeavyRecover = 0.9f, HeavyRecoverTimes = 1.5f;
        float nextStrikeAt = -9f, strikeHeldFor = -1f, strikeLetGo;
        void RingWhenFull(float held) { if (!heavyRung && held >= HeavyFull) { heavyRung = true; HeavyReadySound.Play(); } }
        const int HeavyWear = 2; const float HeavyNoise = 9f;
        float heavyFrom = -9f;
        /// <summary>How far drawn back a held blow is, 0..1 (1: a heavy when let go).</summary>
        public float Heavy01 { get; private set; }
        /// <summary>When the last heavy swing was let go (PlayerModel swings it harder).</summary>
        public float HeavyAt { get; private set; } = -9f;
        /// <summary>How far drawn back the last blow let go was (0 a tap, 1 a heavy): its swing starts from there.</summary>
        public float LetGo01 { get; private set; }
        /// <summary>When a tool's blow was last let go (its own swing takes over from the drawn-back arm).</summary>
        public float ToolLetGoAt { get; private set; } = -9f;
        bool StrikeHeld(Mouse mouse)
        {
            if (heavyFrom < 0f) return false;
            float held = Time.time - heavyFrom;
            if (strikeHeldFor < 0f && mouse.leftButton.isPressed) { Heavy01 = Mathf.Clamp01((held - HeavyHold) / (HeavyFull - HeavyHold)); RingWhenFull(held); return true; }
            // a cool-down (2026-11-12 15:51, user: "Lets put a slight cool down on swinging so it cant just be spamed"): a blow can't come sooner than StrikeEvery after the last (HeavyRecover after a heavy); let go
            // sooner, it's kept and comes as soon as it can - one kept, the clicks meanwhile lost. How long it was held is taken as it's let go
            if (strikeHeldFor < 0f) { strikeHeldFor = held; strikeLetGo = Heavy01; }
            if (Time.time < nextStrikeAt) return true;
            bool heavy = strikeHeldFor >= HeavyFull;
            LetGo01 = heavy ? 1f : strikeLetGo;
            heavyFrom = -9f; Heavy01 = 0f; strikeHeldFor = -1f;
            nextStrikeAt = Time.time + (heavy ? HeavyRecover : StrikeEvery);
            swingTime = Time.time; NotePunch();
            if (heavy) HeavyAt = Time.time;
            float dmg = StrikeDamage * (heavy ? HeavyDamage : 1f);
            bool tool = HoldingFlintAxe || HoldingSword || HoldingScrapPick || HoldingFlintKnife || HoldingShovel || HoldingStoneHammer;   // (the hammer worn by a blow too - 2026-11-18 23:22)
            if (aimAnimal != null)
            {
                if (tool) inventory.WearHeld(heavy ? HeavyWear : 1);   // (a blow landed: 1 use, a heavy 2)
                var struckAt = aimAnimal.transform.position;
                if (aimAnimal.Hit(transform.position, dmg)) aimAnimal = null;
                Forgotten.Creatures.Noise.Make(struckAt, heavy ? HeavyNoise : 6f, this);   // (after the blow: the herd runs from you, not from it)
            }
            else if (aimRat != null)
            {
                if (tool) inventory.WearHeld(heavy ? HeavyWear : 1);
                if (aimRat.Hit(transform.position, dmg)) aimRat = null;   // (dead: nothing to aim at there now)
            }
            return true;   // (and nothing aimed at: a swing at the air)
        }
        /// <summary>When the flint axe last swung at something out of the ready stance (2026-10-27, user: "for the axe tool use ... just use
        /// the slash from the right for it for now"): PlayerModel swings it as the fighting's slash from the right, not the punch.</summary>
        public float ChopAt { get; private set; } = -9f;
        public float CutAt { get; private set; } = -9f;
        /// <summary>Each scoop of the wooden shovel (2026-10-31 - PlayerModel.Dig stabs and scoops for it; it was the punch).</summary>
        public float DigAt { get; private set; } = -9f;
        public float PourAt { get; private set; } = -9f;   // (a crucible poured into a mold - PlayerModel's pour, 2026-11-21)
        /// <summary>Pouring now - the right held on a mold with a molten crucible in the tongs (2026-11-21 23:52): PlayerModel holds the pour's reach
        /// while it lasts; PourStopAt when it ended.</summary>
        public bool Pouring { get; private set; }
        public float PourStopAt { get; private set; } = -9f;
        // the pour (23:52, user: "...lets also have poring not be instantanius and take a little bit and able to pour varius amounts in to a mold till
        // it is full"): nothing runs for PourDelay while it's tipped out over the mold, then Crucibles.PourRate units a second, for as long as the
        // right is held - let go to stop with the mold part filled; it stops itself when the mold's full or the crucible's empty
        const float PourDelay = 0.45f;
        Vector3Int pourCell; float pourAcc; int pourFrame;
        void StopPour(string note)
        {
            if (!Pouring) return;
            Pouring = false; PourStopAt = Time.time;
            if (note != null && inventory != null) inventory.Note(note);
        }
        /// <summary>Eating, Minecraft's way (2026-10-31 03:08, user: "lets have him eat the food so its gone like mincraft"): Right Mouse held
        /// with food in hand - how long it's been held (0 when not eating). PlayerModel.Eat holds it to his mouth and eats at it, bite after
        /// bite, while this is above 0; it was a single bite from a click (EatAt, 02:29-03:06).</summary>
        public float EatHeld => eatOn && eatSeen >= Time.frameCount - 1 ? Time.time - eatBegin : 0f;
        /// <summary>When the last piece was eaten (PlayerModel: the fingers curl a little on nothing, then rest).</summary>
        public float EatenAt { get; private set; } = -9f;
        public const float EatSeconds = 1.6f;   // (one piece: held this long - Minecraft's 1.6 s; now food other than meat - EatSecondsOf)
        // (2026-11-25 22:46, user: "make them take difrent amount of bits small 2 medium 4 and large 6": a cut of meat takes bites by its size - small 2,
        //  medium 4, large 6, Spoiled Meat 4 - at PlayerModel's 3.5 bites a second, after the 0.3 s raising it to his mouth on the first piece: small
        //  0.87 s, medium 1.44 s, large 2.01 s (every piece was 1.6 s); the Player Movement page's eatBitesOf)
        public const float EatRaise = 0.3f, EatBitesPerSecond = 3.5f;   // (PlayerModel's EatUp and EatBites)
        public static int EatBitesOf(ItemStack s) => BeastItems.IsMeatCut(s.kind) ? (BeastItems.Cut(s) == 0 ? 2 : BeastItems.Cut(s) == 2 ? 6 : 4) : s.kind == ItemKind.SpoiledMeat ? 4 : 0;
        public static float EatSecondsOf(ItemStack s, bool first) { int n = EatBitesOf(s); return n > 0 ? (first ? EatRaise : 0f) + n / EatBitesPerSecond : EatSeconds; }
        float eatLen = EatSeconds;   // (this piece's - EatSecondsOf)
        bool eatOn; int eatSeen = -9; float eatBegin, eatStart; ItemKind eatKind;   // (each cut of the flint knife - PlayerModel.Cut slides it across for it, 2026-10-27)
        // and for reaching out to grab (PlayerModel.Grab; 2026-10-25): when something lying on the ground was last picked up
        public float GrabAt { get; private set; } = -9f;
        /// <summary>The last grab came at the end of a held pickup: the arm is already out, so it starts at the closing of the hand.</summary>
        public bool GrabReached { get; private set; }
        /// <summary>Where what's being grabbed is (world): the aimed point on it, kept while Right Mouse is held on it and when it's
        /// taken - PlayerModel angles the reach down or up to it (2026-10-27, user: "lets make grab animation respect the height of
        /// the thing being picked up by angling down or up").</summary>
        public Vector3 GrabTarget { get; private set; }
        /// <summary>GrabTarget has been set (something has been reached for).</summary>
        public bool HasGrabTarget { get; private set; }
        /// <summary>Picking something up takes holding Right Mouse on it this long, with an empty hand (2026-10-26, user: "let's make
        /// picking up items with an empty hand take 3 seconds" - hold it; with something in hand you can't pick up at all).</summary>
        public const float PickHoldSeconds = 0.5f;   // (2026-10-26 15:06, user: "make grabbing take .5 seconds" - was 3)
        /// <summary>How long Right Mouse has been held on what's being picked up (0: nothing is). PlayerModel reaches out over it.</summary>
        public float PickHeld { get; private set; }
        bool picking, pickTouched;
        int pickWhat;   // (8 a tier 0 block taken up by hand - 2026-10-31; 0 something lying, 1 a torch, 2 rope grass pulled at for fiber, 3 a crafting table, 4 an unlit campfire - 3 and 4 since 2026-10-29)
        /// <summary>What Right Mouse is being held on to pick up / work (pickWhat - 7 a skewer of raw meat held over a lit campfire), or -1 if
        /// nothing is (2026-10-30: PlayerModel's roast reaches the stick out over the fire for 7 instead of the grab).</summary>
        public int PickWhat => picking ? pickWhat : -1;
        /// <summary>When a full crate was last lifted, both arms round it (PlayerModel.Lift) (2026-11-08 22:45, user: "Lets make it so u can pick up crates when full but needs both hands empty and we will do a special animation for it")</summary>
        public float LiftAt { get; private set; } = -9f;
        /// <summary>Setting a crate carried full down (2026-11-09, user: "ok only use the holding crude chest on the ones with things in them and empty ones us the regular one and do a new putting down block for the holding with two handed crude chest"): Right Mouse with it in his arms
        /// starts it (DownAt); he bends and lowers it in front of him over DownSeconds (PlayerModel.CrateDown), and then it's put in the world
        /// at DownPoint's cell (DownPlaced) - if it still can be; otherwise he lifts it back up, still carrying it.</summary>
        public float DownAt { get; private set; } = -9f;
        public float DownPlaced { get; private set; } = -9f;
        public Vector3 DownPoint { get; private set; }
        public const float DownSeconds = 0.55f;
        bool downPending, downLeft; Vector3Int downCell; BlockType downBlock;
        /// <summary>A block tossed off the shoulder into place (2026-11-24 16:40, user: "lets work on a differnt placing animation now" - chose "Toss it into
        /// place"; blocks ride on the shoulder since 16:20 - PlayerModel.OnShoulder): Right Mouse starts it (TossAt); the arm heaves it up and out, lets go at
        /// TossRelease and it flies to TossPoint (the cell's middle) as TossBlock (as it will stand), landing at TossLand - only then is it put in the world
        /// (and taken from the hand: FinishToss), if it still can be. PlayerModel.TossArm / TossFly; the Player Movement page's tossArmInto / tossFrame.</summary>
        public float TossAt { get; private set; } = -9f;
        public Vector3 TossPoint { get; private set; }
        public BlockType TossBlock { get; private set; }
        public bool TossLeft { get; private set; }
        public float TossLanded { get; private set; } = -9f;
        public const float TossRelease = 0.16f, TossLand = 0.44f;
        bool tossPending; Vector3Int tossCell; BlockType tossItem, tossOnto; ushort tossMerge;
        /// <summary>A clay mold tossed into place the same way (2026-11-24 18:40, user: "ok let do a placing animation like the blocks but for molds"): from
        /// under the arm (the Pipe Mold off the shoulder) onto its quarters of the block's top - TossPoint the middle of those quarters on the block's top
        /// (Crucibles.MoldCentre), TossMoldTurn its quarter turn; set down (Crucibles.PlaceMold) as it lands, if there's still room.</summary>
        public bool TossMold { get; private set; }
        public int TossMoldTurn { get; private set; }
        ItemStack tossMoldStack; Vector3 tossMoldAt;
        // (a Clay Crucible too, from the crook of the arm - 2026-11-24 20:20, user: "ok lets do a placeing down animantion for it like block and molds"; a molten one
        //  is in the tongs and keeps their set-down)
        bool TossesMold(ItemStack held) => Crucibles.CanSetDown(held.kind) && !(inventory != null && WoodenTongs.Is(inventory.LeftItem.kind) && CarriedHeat.TooHotToHold(held));
        bool StartMoldToss(Vector3Int cell, Vector3 at)
        {
            int turn = MoldTurnNow;
            if (!crucibles.MoldSpot(cell, inventory.Held, turn, at, out int want)) return false;
            tossPending = true; TossMold = true; TossThing = false; tossCell = cell; tossMoldStack = inventory.Held; tossMoldAt = at; TossMoldTurn = turn;
            TossBlock = null; TossLeft = false; TossAt = Time.time; TossPoint = Crucibles.MoldCentre(cell, want);
            return true;
        }
        // (2026-11-26 21:04, user: "i like the throwing things to place them lets do that for all placible items": every block now - the palm's, a pane, a plant,
        //  a web, spikes - not only the shoulder's; and a campfire, a torch stuck on a face, a tree seed planted (StartThingToss). Not a crate carried full (set
        //  down - FinishSetDown), nor anything held hot in the tongs (their own set-down))
        bool Tosses(ItemStack placing) => placing.kind == ItemKind.Block && placing.block != null && !placing.block.liquid && !BoxStore.Full(placing)
            && !(inventory != null && WoodenTongs.Is(inventory.LeftItem.kind) && CarriedHeat.TooHotToHold(inventory.Held));
        /// <summary>A thing that isn't a block tossed into place from the hand (2026-11-26 21:04): a campfire, a torch, a tree seed - TossStack its look, flown
        /// to TossPoint (on its foot there if TossFoot, else its middle); tossAct puts it in the world as it lands, if it still can (and it's still in hand).</summary>
        public bool TossThing { get; private set; }
        /// <summary>The thing tossed is a torch, to stand at TossTorchCell on the face TossTorchNormal (2026-11-27 22:27): PlayerModel flies the torch itself
        /// from the hand to just how Torches.Place stands it.</summary>
        public bool TossTorch { get; private set; }
        public Vector3Int TossTorchCell { get; private set; }
        public Vector3Int TossTorchNormal { get; private set; }
        public bool TossFoot { get; private set; }
        public ItemStack TossStack { get; private set; }
        System.Func<bool> tossAct; ItemKind tossThingKind;
        void StartThingToss(Vector3 point, bool foot, System.Func<bool> act, bool pressed)
        {
            tossPending = true; TossMold = false; TossThing = true; TossTorch = false; TossFoot = foot; TossStack = inventory.Held; tossThingKind = inventory.Held.kind; tossAct = act;
            TossBlock = null; TossLeft = false; TossAt = Time.time; TossPoint = point;
            nextPlaceTime = Time.time + Mathf.Max(pressed ? firstRepeatDelay : repeatDelay, TossLand + 0.05f);
        }
        void StartToss(Vector3Int cell, BlockType item, BlockType stands, bool left, ushort merge, bool pressed)
        {
            tossPending = true; TossMold = false; TossThing = false; tossCell = cell; tossItem = item; tossMerge = merge; tossOnto = merge != 0 ? world.GetBlockType(cell) : null;
            TossBlock = stands; TossLeft = left; TossAt = Time.time; TossPoint = (Vector3)cell + Vector3.one * 0.5f;
            nextPlaceTime = Time.time + Mathf.Max(pressed ? firstRepeatDelay : repeatDelay, TossLand + 0.05f);
        }
        void FinishToss()
        {
            if (!tossPending || Time.time - TossAt < TossLand) return;
            tossPending = false;
            if (TossThing)
            {
                // a campfire, torch or seed: put in the world as it lands, if it's still the thing in hand and it still can go there
                TossThing = false;
                var act = tossAct; tossAct = null;
                if (inventory.Held.IsEmpty || inventory.Held.kind != tossThingKind || act == null || !act()) return;
                swingTime = Time.time;
                TossLanded = Time.time;
                UpdateTarget();
                return;
            }
            if (TossMold)
            {
                // a mold: set down on its quarters as it lands - if it's still the one in hand and there's still room
                TossMold = false;
                var mh = inventory.Held;
                if (mh.kind != tossMoldStack.kind || IngotMoldModel.ShapeOf(mh) != IngotMoldModel.ShapeOf(tossMoldStack)) return;
                if (!crucibles.PlaceMold(tossCell, mh, TossMoldTurn, tossMoldAt)) { inventory.Note("there's no room for it there"); return; }
                inventory.UseHeld();
                swingTime = Time.time;
                TossLanded = Time.time;
                UpdateTarget();
                return;
            }
            var placing = TossLeft ? inventory.LeftItem : inventory.Held;
            if (placing.IsEmpty || placing.kind != ItemKind.Block || placing.block != tossItem) return;   // (swapped away while it flew: it's not put down)
            if (tossMerge != 0)
            {
                // a half onto the same half: the full block - as the instant merge did, lifting you onto it if you stand there
                if (world.GetBlockType(tossCell) != tossOnto) return;
                bool inWay = OverlapsBody(tossCell);
                bool onBottom = tossOnto != null && tossOnto.halfSpot == 0;
                if (inWay && (!onBottom || player == null || !player.CanStandAt(world, tossCell.y + 1f + 0.001f))) return;
                world.SetBlock(tossCell, tossMerge);
                AskBlock(tossCell, tossMerge);
                if (inWay) player.StandAt(tossCell.y + 1f + 0.001f);
            }
            else
            {
                if (OverlapsBody(tossCell) || (TossBlock != null && TossBlock.door && !DoorRoom(tossCell)) || !world.CanReplace(tossCell) || torches.Has(tossCell) || campfires.Has(tossCell) || stakes.Has(tossCell) || crucibles.Has(tossCell) || !world.Place(TossBlock, tossCell)) return;   // (walked into its spot, or it's taken)
                AskBlock(tossCell, world.registry.IdOf(TossBlock));
                if (TossBlock.door) AskBlock(tossCell + Vector3Int.up, world.GetBlockId(tossCell + Vector3Int.up));   // (a door's top half - 2026-11-27)
            }
            Forgotten.Creatures.Noise.Make((Vector3)tossCell + Vector3.one * 0.5f, placeNoise, this);
            UsePlaced(TossLeft);
            swingTime = Time.time;
            TossLanded = Time.time;
            UpdateTarget();
        }
        void FinishSetDown()
        {
            if (!downPending || Time.time - DownAt < DownSeconds) return;
            downPending = false;
            var placing = downLeft ? inventory.LeftItem : inventory.Held;
            if (!BoxStore.Full(placing) || !BoxStore.IsBox(placing.block) || OverlapsBody(downCell) || !world.CanReplace(downCell) || world.IsLiquid(downCell)) return;   // (swapped away, or the spot's taken: lifted back up)
            if (world.HasBlock(downCell)) world.SetBlock(downCell, BlockRegistry.Air);   // (standing grass)
            if (!world.Place(downBlock, downCell)) return;
            BoxStore.SetDown(downCell, placing);
            Forgotten.Creatures.Noise.Make((Vector3)downCell + Vector3.one * 0.5f, placeNoise, this);
            AskBlock(downCell, world.registry.IdOf(downBlock));
            UsePlaced(downLeft);
            swingTime = Time.time;
            DownPlaced = Time.time;
            UpdateTarget();
        }
        /// <summary>Lifting a full crate takes this long, Right Mouse held with both hands empty.</summary>
        public const float LiftSeconds = 1.0f;
        /// <summary>Where the meat's held while a skewer roasts (PickWhat 7): over the campfire's middle, RoastUp above its floor (world).</summary>
        public Vector3 RoastAt { get; private set; }
        /// <summary>How high over a campfire's floor the meat on a skewer is held to roast (in blocks: in the top of its flames, 0.89 tall).</summary>
        public const float RoastUp = 0.8f;
        Vector3Int pickCell;
        float pickStart;
        /// <summary>Aiming at rocks, a flint or a stick lying on the ground (not a rat or a torch in the way): a right click picks it up
        /// (2026-10-26, user: "make right click to pick up things" - it was a left click).</summary>
        /// <summary>How far off something lying on the ground can be picked up (2026-10-29 02:35, user: "shorten the rang for picking up items
        /// on the groumd" - it was the full reach, 5).</summary>
        public const float LyingReach = 2.8f;
        readonly System.Collections.Generic.List<Vector3> lyV = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector3> lyN = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<Vector2> lyUV = new System.Collections.Generic.List<Vector2>();
        readonly System.Collections.Generic.List<Vector4> lyT = new System.Collections.Generic.List<Vector4>();
        Vector3Int lyCell = new Vector3Int(int.MinValue, 0, 0); BlockType lyBlock; Vector3 lyCentre, lyHalf;
        // the box round what's lying in a cell, as it's drawn there (LyingModels.Build, the mesher's way) - a little proud of it
        bool LyingBounds(Vector3Int cell, out Vector3 centre, out Vector3 half)
        {
            var b = world.GetBlockType(cell);
            centre = default; half = default;
            if (b == null || b.lying == LyingShape.None) return false;
            if (cell != lyCell || b != lyBlock)
            {
                lyV.Clear(); lyN.Clear(); lyUV.Clear(); lyT.Clear();
                LyingModels.Build(b.lying, LyingModels.CellSeed(cell.x, cell.y, cell.z), true, b.lyingSize, lyV, lyN, lyUV, lyT);
                if (lyV.Count == 0) return false;
                Vector3 mn = lyV[0], mx = lyV[0];
                foreach (var p in lyV) { mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p); }
                const float pad = 0.03f;
                mn -= Vector3.one * pad; mx += Vector3.one * pad; mn.y = Mathf.Max(mn.y, 0f);
                lyCentre = (Vector3)cell + (mn + mx) * 0.5f; lyHalf = (mx - mn) * 0.5f;
                lyCell = cell; lyBlock = b;
            }
            centre = lyCentre; half = lyHalf;
            return true;
        }

        public bool AimingAtLying
        {
            get
            {
                if (aimRat != null || aimAnimal != null || aimBody != null || aimTorch || aimStake || aimCru || !hasTarget || world == null) return false;
                var bit = world.GetBlockType(targetCell);
                return bit != null && bit.lying != LyingShape.None;
            }
        }
        // for fighting (Combat, 2026-10-23): what's aimed at, and whether the interactor is taking input at all
        public bool CanAct => Active;
        Transform outline, preview;
        BreakWobble wobble;

        bool hasTarget;
        bool aimTorch;             // looking at a torch (nearer than any block): its cell
        Forgotten.Creatures.Rat aimRat;
        Forgotten.Creatures.Beast aimAnimal;   // (a farm animal aimed at, 2026-10-28: outlined; a click strikes it)
        Forgotten.Creatures.Beast aimBody;     // (a dead one lying there, 2026-10-29: held Right Mouse with a flint knife butchers it)
        /// <summary>Butchering a body takes this long, Right Mouse held with a flint knife (2026-10-29).</summary>
        public const float ButcherSeconds = 1.5f;
        /// <summary>Shearing a sheep takes this long, Right Mouse held on it with a flint knife (2026-11-05).</summary>
        public const float ShearSeconds = 1.2f;
        /// <summary>Aiming a flint knife at a living sheep with wool to shear (2026-11-05): Right Mouse is for shearing it, not a guard.</summary>
        public bool AimingAtShearable => aimAnimal != null && HoldingFlintKnife && aimAnimal.Shearable;
        /// <summary>Right Mouse wanted for something here (blocking - Combat.Guarding - waits): butchering, shearing or roasting held, a body to
        /// butcher with the knife, a skewer with meat on it, food to eat, a torch, a block to put down where you aim (2026-11-11).</summary>
        public bool RightClaimed => (PickHeld > 0f && (PickWhat == 6 || PickWhat == 7 || PickWhat == 9)) || AimingAtShearable || (aimBody != null && HoldingFlintKnife)
            || (inventory != null && (Skewer.Loaded(inventory.Held) || (BeastItems.IsFoodKind(HeldKind) && BeastItems.IsFood(inventory.Held)))) || HoldingAnyTorch || (hasTarget && PlacingBlock != null);
        Forgotten.Creatures.TrainingDummy aimDummy;   // (looking at a training dummy, nearer than anything else)   // looking at a rat (nearer than any block or torch): which
        Vector3Int torchCell;
        bool aimFire;              // looking at a campfire (nearer than any block or torch): its cell
        bool aimStake;             // looking at a stake (nearer than a block, torch or campfire - 2026-10-29)
        bool aimCru;               // looking at a placed crucible (nearer than all those - 2026-11-08 20:30)
        Vector3Int cruCell;
        Vector3 cruHit, blockHit;
        int moldTurn;              // the quarter turns R has given a mold, on top of the way you face (2026-11-17 17:40)
        int MoldTurnNow => (Crucibles.TurnOf(transform.eulerAngles.y) + moldTurn) & 3;  // where the ray met the placed mold, or the block - a mold set down goes on the quarter aimed at (2026-11-17 17:17)
        Vector3Int stakeCell;
        Vector3Int fireCell;
        Vector3Int targetCell, placeCell, placeNormal, hitNormal = Vector3Int.up;
        bool canPlace;
        float breakProgress;
        [Tooltip("How far (blocks) the noise of breaking a block and putting one down carries, for what can hear it.")]
        public float breakNoise = 14f, placeNoise = 7f;
        float nextPlaceTime;

        void Start()
        {
            if (cam == null) cam = GetComponentInChildren<Camera>();
            player = GetComponent<PlayerController>();
            world = BlockWorld.Instance != null ? BlockWorld.Instance : CreateWorld();
            AddMissingBlocksToHotbar();
            inventory = GetComponent<Inventory>();
            if (inventory == null) inventory = gameObject.AddComponent<Inventory>();
            if (GetComponent<PlayerStats>() == null) gameObject.AddComponent<PlayerStats>();   // (health, mana, hunger)
            if (GetComponent<Forgotten.Creatures.CreatureKeeper>() == null) gameObject.AddComponent<Forgotten.Creatures.CreatureKeeper>();   // (slimes and rats: their tokens, kept, never despawned)
            if (GetComponent<PlayerNoise>() == null) gameObject.AddComponent<PlayerNoise>();   // (the noise you make, for what can hear it)
            if (GetComponent<Forgotten.TheGreatGame.GreatGameView>() == null) gameObject.AddComponent<Forgotten.TheGreatGame.GreatGameView>();   // (F7: the Great Game's survey of the chunks round you)
            wobble = new BreakWobble();
            // the pickaxe: a little render of its model (or, failing that, the drawn one)
            // (baked since 2026-10-26 - ToolIconArt, TorchIconArt; photographed only if those can't be read)
            pickaxeIcon = ToolIconArt.PickaxeLeaning() ?? PickaxeModel.RenderIcon(128) ?? BuildIcon(PickaxeArt, "Test Pickaxe");
            // the torch: a little render of the real model (or, failing that, the drawn one)
            torchIcon = TorchIconArt.Lit() ?? TorchModel.RenderIcon() ?? BuildIcon(TorchArt, "Simple Torch");
            // (the put-out and unlit ones baked like the other items since 2026-10-26 - TorchIconArt; photographed only if those can't be read)
            deadTorchIcon = TorchIconArt.PutOut() ?? TorchModel.RenderIcon(64, false) ?? torchIcon;
            freshTorchIcon = TorchIconArt.Unlit() ?? TorchModel.RenderIcon(64, false, true) ?? torchIcon;
            torches = new GameObject("Torches").AddComponent<Torches>();
            campfires = new GameObject("Campfires").AddComponent<Campfires>();
            stakes = new GameObject("Stakes").AddComponent<Stakes>();   // (2026-10-29)
            crucibles = new GameObject("Crucibles").AddComponent<Crucibles>();   // (2026-11-08 20:30)
            inventory.Setup(world, hotbar, testPickaxe, testTorch, pickaxeIcon, torchIcon, deadTorchIcon, freshTorchIcon);
            DroppedItems.Begin(world);   // (and what was lying about when the world was kept)
            outline = BuildOutline("Block Outline", new Color(0f, 0f, 0f, 0.8f), 0.502f);
            preview = new GameObject("Place Preview").transform;   // (the see-through copies of what's held hang under it)
        }

        bool Active => (player == null || player.CursorLocked) && !Loading && !MainMenu.BlocksInput && !Inventory.Busy && !PlayerStats.Dead;
        static bool Loading => BlockWorld.Instance != null && BlockWorld.Instance.IsLoading;

        // Every block in the registry (new blocks show up automatically): creative starts with them all.
        void AddMissingBlocksToHotbar()
        {
            if (world == null || world.registry == null) return;
            var list = new System.Collections.Generic.List<BlockType>(hotbar ?? new BlockType[0]);
            foreach (var t in world.registry.blocks)
                if (t != null && !t.hideFromHotbar && !list.Contains(t)) list.Add(t);
            hotbar = list.ToArray();
        }

        // No world in the scene: make one, using the hotbar blocks for the ground.
        BlockWorld CreateWorld()
        {
            var go = new GameObject("World");
            go.SetActive(false); // so Awake runs after the fields are set
            var w = go.AddComponent<BlockWorld>();
            if (hotbar != null && hotbar.Length > 0)
            {
                w.surfaceBlock = hotbar[0];
                w.fillBlock = hotbar.Length > 1 ? hotbar[1] : hotbar[0];
            }
            go.SetActive(true);
            return w;
        }

        void Update()
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;
            if (Pouring && Time.frameCount - pourFrame > 1) StopPour(null);   // (a pour not carried on last frame - the pack opened, or anything else that skipped it: stopped - 2026-11-21 23:52)
            if (mouse == null || kb == null || cam == null) return;

            if (Active) inventory.HandleHotbar(kb, mouse);
            if (Active && GameKeys.Pressed(GameKeys.Action.Torch)) inventory.SwapHands();
            torches.SetHeld(cam, HoldingTorch || CarryingLeftTorch);
            UpdateTarget();

            if (!Active)
            {
                ResetBreak();
                heavyFrom = -9f; toolFrom = -9f; Heavy01 = 0f;   // (a blow held back is dropped when the pack or a menu opens)
                outline.gameObject.SetActive(false);
                HideGhosts();
                return;
            }
            if (HasHalfWays(PlacingBlock) && GameKeys.Pressed(GameKeys.Action.Ready))
            {
                halfUpright = !halfUpright;
                inventory.Note(halfUpright ? "standing upright" : "lying flat");
                UpdateGhosts();
            }
            // R with a fired mold in hand: it turns a quarter (2026-11-17 17:40, user: "add ghost blocks for placement and the ablity to rotate them") -
            // the see-through one shows which way it'll lie
            else if (Crucibles.IsMoldKind(HeldKind) && GameKeys.Pressed(GameKeys.Action.Ready))
            {
                moldTurn = (moldTurn + 1) & 3;
                inventory.Note("you turn the mold");
                UpdateGhosts();
            }
            FinishSetDown();   // (a full crate being set down: put in the world once it's lowered)
            FinishToss();   // (a block tossed off the shoulder: put in the world as it lands - 16:40)
            HandleBreaking(mouse);
            pickTouched = false;
            HandlePlacing(mouse);
            if (!pickTouched) CancelPick();   // (no longer aiming at what was being picked up, or something else took the click)
        }

        // Holding Right Mouse on something to pick it up (rocks, flint, a stick, a torch; or a full rope grass tuft to pull fiber
        // from): it comes up once it's been held PickHoldSeconds on the same thing. Letting go, or looking away, stops it.
        // (2026-11-11 01:32, user: "lets make left click with empty hand pick up"; chose: everything, held as before): what an empty hand picks
        // up - things lying, a torch, rope grass, a hand block, a table, a crate (and one lifted full), a furnace, a crucible, an unlit campfire,
        // a stake - is taken with Left Mouse held now, not Right; the knife's butchering and shearing and the skewer's roasting (6, 9, 7) stay
        // on the right. tap: what a quick click (let go before the hold is done) does instead - open it, or knock it over (DoTap); 0 nothing.
        void HoldPick(Mouse mouse, Vector3Int cell, int what, int tap = 0)
        {
            pickTouched = true;
            var button = what == 6 || what == 7 || what == 9 ? mouse.rightButton : mouse.leftButton;
            if (button.wasPressedThisFrame) { picking = true; pickCell = cell; pickWhat = what; pickStart = Time.time; roastSteps = 0; }
            if (!picking) return;
            if (cell != pickCell || what != pickWhat) { CancelPick(); return; }
            if (!button.isPressed) { CancelPick(); if (tap != 0) DoTap(tap, cell); return; }
            GrabTarget = AimPoint; HasGrabTarget = true;   // (the reach angles to it, 2026-10-27)
            if (what == 7) RoastAt = (Vector3)cell + new Vector3(0.5f, RoastUp, 0.5f);   // (the skewer held over the fire - PlayerModel.RoastArm)
            PickHeld = Mathf.Max(0.0001f, Time.time - pickStart);
            if (what == 7)
            {
                // a skewer cooks on as long as it's held over the flames (2026-10-30 01:22, user: "ok lets add burnt meat and well done meat"): a
                // stage each Skewer.CookSeconds - raw to cooked, then well done, then burnt - the hold going on till it's burnt or let go
                if (PickHeld >= (roastSteps + 1) * Skewer.CookSeconds) { roastSteps++; if (!RoastSkewer(cell)) CancelPick(); }
                return;
            }
            if (PickHeld < (what == 6 ? ButcherSeconds : what == 9 ? ShearSeconds : what == 7 ? Skewer.CookSeconds : what == 11 ? LiftSeconds : PickHoldSeconds)) return;
            picking = false; PickHeld = 0f;
            if (what == 1) PickUpTorch(); else if (what == 2) PullRopeGrass();
            else if (what == 3) { var tt = world.GetBlockType(cell); if (tt != null && (tt.table || tt.anvil || BoxStore.IsBox(tt) || FurnaceStore.IsFurnace(tt))) PickUpTable(tt); }   // (the Stone Anvil, 2026-11-18)   // (a Crude Box too - 2026-11-08; a Crude Furnace, 2026-11-09)
            else if (what == 4) PickUpFire(cell);
            else if (what == 5) PickUpStake(cell);
            else if (what == 6) ButcherBody();
            else if (what == 9) ShearSheep();
            else if (what == 8) PickUpByHand(cell);   // (a tier 0 block - 2026-10-31)
            else if (what == 10) PickUpCrucible(cell);   // (a placed Clay Crucible - 2026-11-08 20:30)
            else if (what == 11) { LiftFullBox(cell); return; }   // (a crate lifted full, both arms round it - 2026-11-08 22:45; not the one-armed grab)
            else PickUpLying();
            GrabReached = true;   // (the arm is out already: the grab goes on from closing the hand)
        }

        /// <summary>Aiming at a full-grown rope grass tuft (not a rat or a torch in the way): with an empty hand, holding Right
        /// Mouse pulls a rope fiber from it (2026-10-26).</summary>
        public bool AimingAtRopeGrass
        {
            get
            {
                if (aimRat != null || aimAnimal != null || aimTorch || !hasTarget || world == null) return false;
                var t = world.GetBlockType(targetCell);
                return t != null && t.id == "rope_grass";
            }
        }

        // Pulling at rope grass (2026-10-26, user: "instead of breaking rope grass you grab at it and you get the item, and you can
        // do it three times before it breaks"): a rope fiber each time, into the pack (what doesn't fit drops there); the tuft
        // goes at the last pull (BlockWorld.ropeGrassPulls, 3). In creative the tuft still wears out, but nothing is given.
        void PullRopeGrass()
        {
            var cell = targetCell;
            var t = world.GetBlockType(cell);
            if (t == null || t.id != "rope_grass") return;
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            // (in creative too since 2026-11-01: things drop in creative as in survival)
            {
                var got = ItemStack.Of(ItemKind.RopeFiber, 1);
                int left = inventory != null ? inventory.Add(got) : got.count;
                if (left > 0) DroppedItems.Pop(got.With(left), cell);
            }
            if (world.PullRopeGrass(cell) && world.Break(cell)) AskBlock(cell, BlockRegistry.Air);
            UpdateTarget();
        }

        /// <summary>Aiming at a tier 0 block that isn't loose on the ground nor a full rope grass tuft (tall grass, vines, a sapling, a slime
        /// corpse...): with an empty hand, Right Mouse held picks it up (2026-10-31 17:09, BlockTiers - tier 0 comes up by hand).</summary>
        public bool AimingAtHandBlock
        {
            get
            {
                if (aimRat != null || aimAnimal != null || aimBody != null || aimTorch || aimStake || aimCru || aimFire || !hasTarget || world == null) return false;
                var t = world.GetBlockType(targetCell);
                return t != null && t.lying == LyingShape.None && t.id != "rope_grass" && !t.table && BlockTiers.CanBreak(ItemKind.Empty, t);
            }
        }

        // a tier 0 block taken up by hand (2026-10-31 17:09): he reaches out and grabs it, and what breaking it gives goes into the pack (a
        // sapling its seed, a whole slime corpse its two halves, young rope grass nothing) - only what doesn't fit drops there
        void PickUpByHand(Vector3Int cell)
        {
            var t = world.GetBlockType(cell);
            if (t == null || !BlockTiers.CanBreak(ItemKind.Empty, t)) return;
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            if (world.Break(cell))
            {
                AskBlock(cell, BlockRegistry.Air);
                CollectBroken(t, cell, true);
                BlockSounds.Break((Vector3)cell + Vector3.one * 0.5f, t);
                DropUnsupportedTorches();
            }
            swingTime = Time.time;
            UpdateTarget();
        }

        // the Flint Knife through a full rope grass tuft (2026-11-01 23:27, user: "lets have rope craft be cut down in 1 go for the flint knife and have
        // it move too"): the whole tuft cut down at once - every fiber it had left in it (BlockWorld.ropeGrassPulls, less what's been pulled already)
        // dropped where it stood (on the floor since 23:30, as everything broken with a tool) - and the tuft gone. By hand it's still a fiber a pull
        // into the pack (PullRopeGrass)
        void CutRopeGrass()
        {
            var cell = targetCell;
            var t = world.GetBlockType(cell);
            if (t == null || t.id != "rope_grass") return;
            int fibers = 0;
            do fibers++; while (!world.PullRopeGrass(cell) && fibers < 32);   // (its count used up: one fiber for each pull it had left)
            DroppedItems.Pop(ItemStack.Of(ItemKind.RopeFiber, fibers), cell);   // (on the floor - 23:30)
            if (world.Break(cell)) { AskBlock(cell, BlockRegistry.Air); BlockSounds.Break((Vector3)cell + Vector3.one * 0.5f, t); }
            UpdateTarget();
        }

        void CancelPick() { picking = false; PickHeld = 0f; }

        // a quick left click on something an empty hand could have held to pick up (HoldPick's tap): what the click did before (2026-11-11)
        const int TapTable = 1, TapBox = 2, TapFurnace = 3, TapCrucible = 4, TapFire = 5, TapTorch = 6, TapStake = 7;
        void DoTap(int tap, Vector3Int cell)
        {
            if (inventory == null) return;
            switch (tap)
            {
                case TapTable: inventory.OpenTable(cell); break;
                case TapBox: inventory.OpenBox(cell); break;
                case TapFurnace: inventory.OpenFurnace(cell); break;
                case TapCrucible: inventory.OpenCrucible(cell); break;
                case TapFire: inventory.OpenCampfire(cell); break;
                case TapTorch: KnockTorch(cell); break;
                case TapStake: KnockStake(cell); break;
            }
        }
        // a click knocks a torch down: it drops as it was - lit (put out by the fall), put out or unlit
        void KnockTorch(Vector3Int cell)
        {
            swingTime = Time.time; NotePunch();
            torches.TryGetTorch(cell, out _, out _, out var tn);
            byte was = (byte)(torches.KindAt(cell) | Torches.HandleBits(torches.HandleAt(cell)));   // (and its stick - 2026-10-30 03:28)
            if (torches.Remove(cell))
            {
                AskTorch(cell, tn, TorchChange.Removed);
                DropTorch(was, cell);
            }
            UpdateTarget();
        }
        // a click knocks a stake over: the sharpened stick falls where it stood
        void KnockStake(Vector3Int cell)
        {
            if (!stakes.Remove(cell, out var knocked)) return;
            swingTime = Time.time; NotePunch();
            DroppedItems.Pop(knocked, cell);
            UpdateTarget();
        }

        // a piece eaten (2026-10-31 03:08: Right Mouse held EatSeconds with it - HoldEat): one of what's in hand gone, filling your hunger
        // (BeastItems.Food) - unless it's been put away or swapped meanwhile. True if it was eaten.
        bool FinishEating()
        {
            var eater = PlayerStats.Instance;
            if (eater == null || inventory == null) return false;
            var eaten = inventory.Held;
            if (eaten.IsEmpty || eaten.kind != eatKind || !BeastItems.IsFood(eaten) || FoodState.Frozen(eaten)) return false;
            // (and only if it can still fill you: swapped to a lower-tier one of the same kind, or hunger come up to its cap meanwhile, the
            // bite was used up for nothing - 2026-11-04)
            if (!eater.CanEat(BeastItems.FoodTier(eaten))) return false;   // (the same tier Eat is given)
            // (filling more eaten Warm, less Chilly or Cold - the food's own temperature: CarriedHeat.FillFactorOf, 2026-11-07 00:06 / 00:11)
            float fill = CarriedHeat.FillFactorOf(eaten);
            eater.Eat(BeastItems.Food(eaten) * fill, BeastItems.FoodTier(eaten));   // (no higher than its tier lets it - PlayerStats.FoodCap, 2026-11-04)
            inventory.UseHeld();
            ChopSound.Play(transform.position + Vector3.up * 1.3f, 1.8f);   // (the last bite)
            inventory.Note(BeastItems.EatNote(eaten) + (fill > 1f ? " - eaten warm, it fills you more" : fill < 0.8f ? " - eaten in the cold, it barely fills you" : fill < 1f ? " - eaten chilled, it fills you less" : ""));
            FoodState.AfterEating(eaten, eater);   // (rotten food costs health)
            EatenAt = Time.time;
            return true;
        }

        // eating with Right Mouse held (2026-10-31 03:08, user: "lets have him eat the food so its gone like mincraft"): pressed, he starts
        // (if he's hungry and it isn't frozen); held EatSeconds, one piece is eaten - and, still held, still hungry and still holding food,
        // he goes on to the next. Let go, or swapped to something else, and he stops - the piece he was on whole again.
        void HoldEat(Mouse mouse)
        {
            if (eatSeen < Time.frameCount - 1) eatOn = false;   // (the branch went unreached a while - put away, the ready stance, ...)
            eatSeen = Time.frameCount;
            var eater = PlayerStats.Instance;
            if (eater == null) { eatOn = false; return; }
            if (mouse.rightButton.wasPressedThisFrame)
            {
                eatOn = false;
                if (FoodState.Frozen(inventory.Held)) { inventory.Note("it's frozen solid - warm yourself up, or cook it, before you eat it"); return; }   // (2026-10-29 23:33 - CarriedHeat)
                // (a food fills you only to the top of hunger's tier of its own number - PlayerStats.FoodCap, 2026-11-04 01:13, user: "ok for food the tears signify unlocking the stat tears for hunger tear 0 fill up to tear 0 and tear 1 fills up to tear 1")
                int ft = Mathf.Max(0, BeastItems.FoodTier(inventory.Held));
                if (!eater.CanEat(ft))
                {
                    // (the top of the tier you're in: only food of the tier above takes you past it - 2026-11-04 01:21)
                    int need = Mathf.Min(PlayerStats.Tiers - 1, Mathf.Max(ft, eater.HungerTierIn) + 1);
                    if (eater.Hunger >= PlayerStats.OverMax - 0.01f) inventory.Note("you're as full as you can ever be");
                    else if (eater.HungerTierIn == 0 && ft == 0) inventory.Note("you aren't hungry - only tier 1 food fills you past " + Mathf.RoundToInt(PlayerStats.Max));
                    else inventory.Note("you're full - only tier " + need + " food fills you past " + Mathf.RoundToInt(eater.EatCap(ft)));
                    return;
                }
                eatOn = true; eatBegin = eatStart = Time.time; eatKind = inventory.Held.kind; eatLen = EatSecondsOf(inventory.Held, true);
                swingTime = Time.time;
            }
            if (!eatOn) return;
            if (!mouse.rightButton.isPressed || inventory.Held.kind != eatKind) { eatOn = false; return; }
            if (Time.time - eatStart < eatLen) return;
            if (!FinishEating()) { eatOn = false; return; }
            eatStart = Time.time;   // (on to the next)
            var next = inventory.Held;
            eatLen = EatSecondsOf(next, false);   // (the arm's up already: just its bites)
            if (next.IsEmpty || next.kind != eatKind || !BeastItems.IsFood(next) || FoodState.Frozen(next) || !eater.CanEat(Mathf.Max(0, BeastItems.FoodTier(next)))) eatOn = false;   // (full as its tier fills you - 2026-11-04)
        }

        // a skewer held over a lit campfire for Skewer.CookSeconds (2026-10-30 00:47 - Skewer): the meat on it cooked a stage further, still on
        // the stick (raw to cooked, then well done, then burnt - 01:22). True if it can cook on.
        int roastSteps;
        bool RoastSkewer(Vector3Int fire)
        {
            var held = inventory.Held;
            var f = campfires.At(fire);
            if (!Skewer.CanRoast(held) || f == null || !f.lit) return false;
            Skewer.Roast(ref held);
            inventory.SetHeld(held);
            inventory.WearHeld(1);   // (its point wears a little each time - a sharpened stick since 00:58)
            swingTime = Time.time;
            ChopSound.Play((Vector3)fire + new Vector3(0.5f, 0.35f, 0.5f), 1.4f);
            int dn = BeastItems.Doneness(Skewer.Meat(held));
            inventory.Note(dn == 2 ? "the meat on the stick blackens and smokes - burnt" : dn == 1 ? "the meat on the stick darkens and dries - well done" : "the meat on the stick spits and browns over the flames - cooked");
            return Skewer.CanRoast(inventory.Held);
        }

        // a skewer right-clicked away from a fire (2026-10-30 00:47 - Skewer): the meat slid off into your pack (or at your feet if there's
        // no room), the stick a plain stick again in your hand
        void TakeOffSkewer()
        {
            var held = inventory.Held;
            if (!Skewer.Loaded(held)) return;
            int pieces = Skewer.Count(held);
            var all = new ItemStack[pieces];
            for (int i = 0; i < pieces; i++) all[i] = Skewer.Piece(held, i);
            inventory.SetHeld(Skewer.Plain(held));
            foreach (var meat in all)   // (every piece on it - up to three since 2026-10-31)
            {
                int left = inventory.Add(meat);
                if (left > 0) DroppedItems.Pop(meat.With(left), Vector3Int.FloorToInt(transform.position + Vector3.up * 0.5f));
            }
            swingTime = Time.time;
            inventory.Note(pieces > 1 ? "you slide the meat off the stick - " + pieces + " pieces" : "you slide the meat off the stick");
        }

        // can't pick up with something in hand (2026-10-26): said once, on the click
        bool HandFullForPickup(Mouse mouse)
        {
            if (HeldKind == ItemKind.Empty) return false;
            if (mouse.leftButton.wasPressedThisFrame) inventory.Note("your hand must be empty to pick that up");   // (Left Mouse since 2026-11-11)
            return true;
        }

        // ---------- targeting ----------

        void UpdateTarget()
        {
            canPlace = false;
            bool hit = VoxelRaycast(cam.transform.position, cam.transform.forward, reach, out var cell, out var normal);

            if (hit != hasTarget || (hit && cell != targetCell))
                ResetBreak();
            hasTarget = hit;

            if (hit)
            {
                targetCell = cell;
                if (normal != Vector3Int.zero) hitNormal = normal;   // (the face aimed at, outward - a blow knocks the block away from it: BreakWobble.Knock, 2026-11-01)
                if (world.CanReplace(cell))
                {
                    // standing grass: placing goes right into its spot, replacing it
                    placeCell = cell;
                    placeNormal = Vector3Int.up;
                    canPlace = !OverlapsBody(placeCell) && !torches.Has(placeCell) && !campfires.Has(placeCell) && !stakes.Has(placeCell) && !crucibles.Has(placeCell);
                }
                else if (normal != Vector3Int.zero)
                {
                    placeCell = cell + normal;
                    canPlace = world.CanReplace(placeCell) && !OverlapsBody(placeCell) && !torches.Has(placeCell) && !campfires.Has(placeCell) && !stakes.Has(placeCell) && !crucibles.Has(placeCell);
                    placeNormal = normal;
                }
            }

            // a torch in front of the block (or with nothing behind it in reach): that's what's aimed at
            var eye = cam.transform.position; var look = cam.transform.forward;
            float blockDist = reach;
            if (hit) Torches.RayBox(eye, look, targetCell, targetCell + new Vector3(1f, world.HeightOf(targetCell), 1f), out blockDist);
            blockHit = eye + look * blockDist;
            bool wasTorch = aimTorch;
            aimTorch = torches.Raycast(eye, look, hit ? blockDist : reach, out var tc, out float torchDist);
            if (aimTorch != wasTorch || (aimTorch && tc != torchCell)) ResetBreak();
            torchCell = tc;
            // a campfire in front of them both (2026-10-28): that's what's aimed at
            bool wasFire = aimFire;
            aimFire = campfires.Raycast(eye, look, aimTorch ? torchDist : hit ? blockDist : reach, out var fc, out float fireDist);
            if (aimFire) { aimTorch = false; torchDist = fireDist; }
            if (aimFire != wasFire || (aimFire && fc != fireCell)) ResetBreak();
            fireCell = fc;
            // a stake in front of them all (2026-10-29): that's what's aimed at
            bool wasStake = aimStake;
            aimStake = stakes.Raycast(eye, look, aimTorch || aimFire ? torchDist : hit ? blockDist : reach, out var stc, out float stakeDist);
            if (aimStake) { aimTorch = false; aimFire = false; torchDist = stakeDist; }
            if (aimStake != wasStake || (aimStake && stc != stakeCell)) ResetBreak();
            stakeCell = stc;
            // a placed crucible in front of them all (2026-11-08 20:30): that's what's aimed at
            bool wasCru = aimCru;
            aimCru = crucibles.Raycast(eye, look, aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : reach, out var crc, out float cruDist);
            if (aimCru) { aimTorch = false; aimFire = false; aimStake = false; torchDist = cruDist; }
            if (aimCru != wasCru || (aimCru && crc != cruCell)) ResetBreak();
            cruCell = crc;
            if (aimCru) cruHit = eye + look * cruDist;
            // a rat in front of both: that's what's aimed at (outlined; a click hits it)
            var wasRat = aimRat;
            aimRat = Forgotten.Creatures.Rat.Pick(eye, look, aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : reach, out float ratDist);
            if (aimRat != null) aimTorch = false;
            // a farm animal in front of them all (2026-10-28): that's what's aimed at (outlined; a click strikes it)
            var wasAnimal = aimAnimal;
            aimAnimal = Forgotten.Creatures.Beast.Pick(eye, look, aimRat != null ? ratDist : aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : reach, out float animalDist);
            if (aimAnimal != null) { aimRat = null; aimTorch = false; aimFire = false; aimStake = false; aimCru = false; }
            if (aimAnimal != wasAnimal) ResetBreak();
            // a training dummy in front of it all (2026-10-26): the test pickaxe takes it away
            aimDummy = Forgotten.Creatures.TrainingDummy.Pick(eye, look, aimAnimal != null ? animalDist : aimRat != null ? ratDist : aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : reach, out _);
            if (aimRat != null) { aimFire = false; aimStake = false; aimCru = false; }
            // a dead farm animal lying in front of it all (2026-10-29): butchered with a flint knife
            float bodyDist = reach;
            aimBody = null;
            if (aimAnimal == null && aimRat == null) aimBody = Forgotten.Creatures.Beast.PickDead(eye, look, aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : reach, out bodyDist);
            if (aimBody != null) { aimTorch = false; aimFire = false; aimStake = false; aimCru = false; }
            aimDist = aimRat != null ? ratDist : aimTorch || aimFire || aimStake || aimCru ? torchDist : hit ? blockDist : 1.5f;
            if (aimAnimal != null) aimDist = animalDist;
            if (aimBody != null) aimDist = bodyDist;
            AimPoint = eye + look * Mathf.Min(aimDist, 1.6f);
            if (aimRat != wasRat) ResetBreak();

            if (aimBody != null && aimBody.DeadBounds(out var bodyC, out var bodyH))
            {
                // the outline round the dead one lying there (2026-10-29)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(bodyC, Quaternion.identity);
                outline.localScale = bodyH / 0.502f;
            }
            else if (aimAnimal != null)
            {
                // the outline round the animal's body (turned with it)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(aimAnimal.HitCentre, aimAnimal.HitRotation);
                outline.localScale = aimAnimal.HitHalf / 0.502f;
            }
            else if (aimRat != null)
            {
                // the outline round the rat's hit box (turned with it)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(aimRat.HitCentre, aimRat.HitRotation);
                outline.localScale = aimRat.HitHalf / 0.502f;
            }
            else if (aimTorch && torches.TryGetTorch(torchCell, out var tCenter, out var tRot, out _))
            {
                // the outline round the torch's own hit box (turned with it on a wall)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(tCenter, tRot);
                outline.localScale = Torches.HitHalf / 0.502f;
            }
            else if (aimCru && crucibles.Bounds(cruCell, out var cCen, out var cHalf))
            {
                // the outline round the placed crucible (2026-11-08 20:30)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(cCen, Quaternion.identity);
                outline.localScale = cHalf / 0.502f;
            }
            else if (aimStake && stakes.Bounds(stakeCell, out var sCen, out var sHalf))
            {
                // the outline round the stake (2026-10-29)
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation(sCen, Quaternion.identity);
                outline.localScale = sHalf / 0.502f;
            }
            else if (aimFire)
            {
                // the outline round the campfire's hit box
                outline.gameObject.SetActive(true);
                outline.SetPositionAndRotation((Vector3)fireCell + Campfires.HitCenter, Quaternion.identity);
                outline.localScale = Campfires.HitHalf / 0.502f;
            }
            else if (AimingAtLying)
            {
                // something lying on the ground (2026-10-29 02:35, user: "make this fit better and shorten the rang for picking up items on
                // the groumd"): the outline fitted round its own little model, not the whole block - and only within reach to pick it up
                Vector3 lc = default, lh = default;
                bool fits = aimDist <= LyingReach && LyingBounds(targetCell, out lc, out lh);
                outline.gameObject.SetActive(fits);
                if (fits)
                {
                    outline.SetPositionAndRotation(lc, Quaternion.identity);
                    outline.localScale = lh / 0.502f;
                }
            }
            else
            {
                outline.gameObject.SetActive(hasTarget);
                outline.rotation = Quaternion.identity;
                var ot = hasTarget ? world.GetBlockType(targetCell) : null;
                if (ot != null && ot.halfSpot > 0)
                {
                    // a half block at the top of its cell or standing upright: round just its half, where it is - not its whole cell (2026-11-03
                    // 02:09, user: "lets update the standing half block hit box to be accurate"; aiming already struck only its box - RayStair)
                    HalfShape.Box(ot.halfSpot, out var hlo, out var hhi);
                    outline.localScale = hhi - hlo;
                    outline.position = (Vector3)targetCell + (hlo + hhi) * 0.5f;
                }
                else
                {
                    // (round a short block - a slab - just the slab)
                    float oh = hasTarget ? world.HeightOf(targetCell) : 1f;
                    outline.localScale = new Vector3(1f, oh, 1f);
                    if (hasTarget) outline.position = BlockWorld.CenterOf(targetCell) + Vector3.up * (oh - 1f) * 0.5f;
                }
            }

            UpdateGhosts();
        }

        // ---------- what's held, see-through, where it would go ----------

        // A block: its own block shader, made see-through, on a little cube of its faces (lit by the
        // sky its cell sees, as a real one would be). A torch: its model, see-through, stood or leaning
        // as it would be. A pale slime: its jelly, faint, where it would come out.
        GameObject blockGhost, torchGhost, slimeGhost, fireGhost, moldGhost;
        MeshFilter moldGhostMF; MeshRenderer moldGhostMR;
        readonly System.Collections.Generic.Dictionary<Texture, Material> ghostByTex = new System.Collections.Generic.Dictionary<Texture, Material>();
        int fireGhostSticks = -1;
        MeshFilter blockGhostMF; MeshRenderer blockGhostMR; Mesh blockGhostMesh;
        BlockType ghostBlock; Vector3Int ghostCell = new Vector3Int(int.MinValue, 0, 0);
        int torchGhostKind = -1;
        readonly System.Collections.Generic.Dictionary<Material, Material> ghostMats = new System.Collections.Generic.Dictionary<Material, Material>();
        Shader ghostShader;
        const float GhostAlpha = 0.45f;

        void HideGhosts()
        {
            if (blockGhost != null) blockGhost.SetActive(false);
            if (torchGhost != null) torchGhost.SetActive(false);
            if (slimeGhost != null) slimeGhost.SetActive(false);
            if (fireGhost != null) fireGhost.SetActive(false);
            if (moldGhost != null) moldGhost.SetActive(false);
        }

        void UpdateGhosts()
        {
            HideGhosts();
            if (!showPlacementPreview || !hasTarget || aimTorch || aimRat != null || aimAnimal != null || AimingAtLying) return;   // (a right click there picks it up)
            var block = PlacingBlock;
            if (block != null && block.lying != LyingShape.None) block = null;   // (rocks and flint aren't put down: no preview)
            if (block != null)
            {
                // a half on a half: the half shown on top of it, where it'll make the full block
                if (MergeTarget(block, out _))
                {
                    // (the other half shown where it'll go: on top of a bottom one, under a top one, beside an upright one)
                    var there = world.GetBlockType(targetCell);
                    var other = there.Upright.HalfFor(HalfShape.Complement(there.halfSpot));
                    if (other != null && there.halfSpot != 0) ShowBlockGhost(other, targetCell, 0f);
                    else ShowBlockGhost(block, targetCell, Mathf.Clamp(block.height, 0.05f, 1f));
                }
                else if (canPlace) ShowBlockGhost(Oriented(block), placeCell, 0f);   // (laid along the face clicked, a stair turned, as it'll go down - 2026-10-26)
                return;
            }
            if (HoldingAnyTorch)
            {
                if (placeNormal.y >= 0 && world.CanReplace(placeCell) && !world.IsLiquid(placeCell) && !torches.Has(placeCell)) ShowTorchGhost();
                return;
            }
            if (HeldKind == ItemKind.Campfire)
            {
                // a campfire held: where it'll go down - on top of a block, into the space over it, as the right click puts it
                if (!aimFire && canPlace && placeNormal == Vector3Int.up && !world.IsLiquid(placeCell) && world.IsSolid(placeCell - Vector3Int.up) && !campfires.Has(placeCell))
                    ShowFireGhost((byte)(inventory.Held.uses & 63));
                return;
            }
            if (Crucibles.CanSetDown(HeldKind))
            {
                // a fired mold or crucible held: where it'll go down (2026-11-17 17:40, user: "add ghost blocks for placement") - a mold on the quarters
                // it'll take, turned its way (R), beside the molds aimed at or on the top of the block aimed at; a crucible in the middle of the block
                bool mold = Crucibles.CanSetDown(HeldKind);   // (a crucible on a quarter as a mold - 2026-11-17 22:26)
                if (mold && aimCru && crucibles.IsMold(cruCell)) { ShowSetDownGhost(cruCell, cruHit); return; }
                if (aimCru) return;
                bool moldHere = mold && crucibles.IsMold(placeCell);
                if ((canPlace || moldHere) && placeNormal == Vector3Int.up && !world.IsLiquid(placeCell) && world.IsSolid(placeCell - Vector3Int.up))
                    ShowSetDownGhost(placeCell, blockHit);
                return;
            }
            if (HeldKind == ItemKind.PaleSlime && SlimeSpot(out var foot)) ShowSlimeGhost(foot);
        }

        // a see-through mold or crucible where it'll be set down (2026-11-17 17:40): its own model at its true size, in its own texture, faint
        void ShowSetDownGhost(Vector3Int cell, Vector3 at)
        {
            var held = inventory.Held;
            Vector3 pos; Quaternion rot; Mesh mesh; Texture tex;
            if (Crucibles.CanSetDown(held.kind))   // (a crucible on its quarter too - 22:26)
            {
                int turn = MoldTurnNow;
                if (!crucibles.MoldSpot(cell, held, turn, at, out int quarters)) return;
                pos = Crucibles.MoldCentre(cell, quarters); rot = Quaternion.Euler(0f, turn * 90f, 0f);
                if (Crucibles.IsMoldKind(held.kind)) { mesh = IngotMoldModel.Build(held); tex = IngotMoldModel.Texture(held); }
                else
                {
                    if (!DroppedItems.LookFor(held, out mesh, out var cmats) || mesh == null) return;
                    tex = cmats != null && cmats.Length > 0 && cmats[0] != null ? (cmats[0].HasProperty("_BaseMap") ? cmats[0].GetTexture("_BaseMap") : cmats[0].mainTexture) : null;
                }
            }
            else
            {
                if (crucibles.Has(cell)) return;
                if (!DroppedItems.LookFor(held, out mesh, out var mats) || mesh == null) return;
                tex = mats != null && mats.Length > 0 && mats[0] != null ? (mats[0].HasProperty("_BaseMap") ? mats[0].GetTexture("_BaseMap") : mats[0].mainTexture) : null;
                pos = (Vector3)cell + new Vector3(0.5f, 0f, 0.5f); rot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            }
            if (mesh == null) return;
            if (moldGhost == null)
            {
                moldGhost = new GameObject("Set Down Ghost");
                moldGhost.transform.SetParent(preview, false);
                moldGhostMF = moldGhost.AddComponent<MeshFilter>();
                moldGhostMR = moldGhost.AddComponent<MeshRenderer>();
                moldGhostMR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                moldGhostMR.receiveShadows = false;
            }
            moldGhostMF.sharedMesh = mesh;
            if (tex != null)
            {
                if (!ghostByTex.TryGetValue(tex, out var gm) || gm == null) ghostByTex[tex] = gm = GhostOfTexture(null, tex, 0.55f);
                if (gm != null) moldGhostMR.sharedMaterial = gm;
            }
            moldGhost.transform.SetPositionAndRotation(pos + Vector3.down * mesh.bounds.min.y + Vector3.up * 0.002f, rot);
            moldGhost.SetActive(true);
        }

        // a see-through campfire (2026-10-29 02:22, user: "do a ghost block for placing the fire"): its teepee of the sticks it's made of,
        // unlit, where it'll stand
        void ShowFireGhost(byte sticks)
        {
            if (fireGhost == null || fireGhostSticks != sticks)
            {
                if (fireGhost != null) Destroy(fireGhost);
                fireGhost = new GameObject("Campfire Ghost");
                fireGhost.transform.SetParent(preview, false);
                CampfireModel.Build(fireGhost.transform, false, false, sticks);
                foreach (var r in fireGhost.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) { var g = GhostOfTexture(mats[i], null, 0.55f); if (g != null) mats[i] = g; }
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.SetPropertyBlock(null);
                }
                fireGhostSticks = sticks;
            }
            fireGhost.transform.position = new Vector3(placeCell.x + 0.5f, placeCell.y, placeCell.z + 0.5f);
            fireGhost.transform.rotation = Quaternion.identity;
            fireGhost.SetActive(true);
        }

        // a see-through copy of a block's material (the block shader blends instead of writing depth)
        Material GhostOfBlockMaterial(Material m)
        {
            if (m == null) return null;
            if (ghostMats.TryGetValue(m, out var g) && g != null) return g;
            g = new Material(m) { name = m.name + " (ghost)" };
            if (g.HasProperty("_SrcBlend")) g.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (g.HasProperty("_DstBlend")) g.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (g.HasProperty("_ZWriteMode")) g.SetFloat("_ZWriteMode", 0f);
            if (g.HasProperty("_CastShadows")) g.SetFloat("_CastShadows", 0f);
            var c = g.HasProperty("_BaseColor") ? g.GetColor("_BaseColor") : Color.white;
            c.a = GhostAlpha;
            if (g.HasProperty("_BaseColor")) g.SetColor("_BaseColor", c);
            g.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 20;
            ghostMats[m] = g;
            return g;
        }

        // a see-through stand-in in the ghost shader, with another material's texture
        Material GhostOfTexture(Material m, Texture tex, float alpha)
        {
            var key = m;
            if (key != null && ghostMats.TryGetValue(key, out var g) && g != null) return g;
            if (ghostShader == null) ghostShader = Shader.Find("Forgotten/Ghost");
            if (ghostShader == null) return null;
            g = new Material(ghostShader) { name = (m != null ? m.name : "Ghost") + " (ghost)" };
            if (m != null && m.HasProperty("_BaseMap")) { tex = tex ?? m.GetTexture("_BaseMap"); g.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap")); g.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap")); }
            else if (m != null && tex == null) tex = m.mainTexture;
            if (tex != null) g.SetTexture("_BaseMap", tex);
            g.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
            if (key != null) ghostMats[key] = g;
            return g;
        }

        // a half block held (a slab: a slime's corpse), aimed at the open side of the same half - the top of one on the bottom,
        // the underside of one at the top, the inner face of one standing upright (2026-10-26): put down, the two make the full
        // block, in that cell
        bool MergeTarget(BlockType block, out ushort fullId)
        {
            fullId = BlockRegistry.Air;
            if (block == null || !hasTarget) return false;
            var up = block.Upright;
            if (up.fullBlock == null) return false;
            var there = world.GetBlockType(targetCell);
            if (there == null || there.Upright != up || placeNormal != HalfShape.OpenDir(there.halfSpot)) return false;
            fullId = world.registry.IdOf(up.fullBlock);
            return fullId != BlockRegistry.Air;
        }

        // R with a half block in hand: it goes down standing upright, or lying flat again (2026-10-26, user: "for half blocks let's
        // hit R to flip them to stand upright")
        bool halfUpright;
        static bool HasHalfWays(BlockType b) => b != null && b.Upright.halfTurns != null && b.Upright.halfTurns.Length >= 6;

        static readonly Vector3[] FaceNormals = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };   // (as Chunk.Dirs)
        float ghostLift = -1f;
        void ShowBlockGhost(BlockType block, Vector3Int cell, float lift)
        {
            if (blockGhost == null)
            {
                blockGhost = new GameObject("Block Ghost");
                blockGhost.transform.SetParent(preview, false);
                blockGhostMF = blockGhost.AddComponent<MeshFilter>();
                blockGhostMR = blockGhost.AddComponent<MeshRenderer>();
                blockGhostMR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                blockGhostMR.receiveShadows = false;
                blockGhostMesh = new Mesh { name = "Block Ghost" };
                blockGhostMF.sharedMesh = blockGhostMesh;
            }
            if (block != ghostBlock || cell != ghostCell || lift != ghostLift)
            {
                ghostBlock = block; ghostCell = cell; ghostLift = lift;
                float sky = Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f;
                BuildBlockGhost(block, sky, cell);
            }
            // (a hair smaller than the block, so its faces never fight with the faces beside it)
            blockGhost.transform.position = (Vector3)cell + Vector3.up * lift + Vector3.one * 0.001f;
            blockGhost.transform.localScale = Vector3.one * 0.998f;
            blockGhost.SetActive(true);
        }

        // the cube (or the crossed pictures, for standing grass) of a block's faces, each with its own
        // material, lit as much as sky says
        void BuildBlockGhost(BlockType block, float sky, Vector3Int cell)
        {
            var verts = new System.Collections.Generic.List<Vector3>();
            var norms = new System.Collections.Generic.List<Vector3>();
            var tans = new System.Collections.Generic.List<Vector4>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var corner = new System.Collections.Generic.List<Vector4>();
            var cols = new System.Collections.Generic.List<Color>();
            var subs = new System.Collections.Generic.List<int[]>();
            var mats = new System.Collections.Generic.List<Material>();
            void Quad(Vector3 o, Vector3 u, Vector3 v, Vector3 n, Material m, bool turned = false)
            {
                int b = verts.Count;
                verts.Add(o); verts.Add(o + u); verts.Add(o + u + v); verts.Add(o + v);
                float vt = Mathf.Abs(n.y) < 0.5f ? v.magnitude : 1f;   // (a short block's sides: the texture cut, not squashed)
                // (turned: the texture a quarter round - its up along the quad's u - for a log laid on its side, so the grain runs along it)
                if (turned) { uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(vt, 1)); uvs.Add(new Vector2(vt, 0)); }
                else { uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(1, vt)); uvs.Add(new Vector2(0, vt)); }
                Vector3 tu = turned ? v : u, tv = turned ? u : v;   // (where the texture's u and v run)
                float w = Vector3.Dot(Vector3.Cross(n, tu), tv) >= 0f ? 1f : -1f;
                for (int k = 0; k < 4; k++) { norms.Add(n); tans.Add(new Vector4(tu.normalized.x, tu.normalized.y, tu.normalized.z, w)); corner.Add(Vector4.one * sky); cols.Add(new Color(sky, 0f, 0f, 1f)); }
                // (wound to face the way n points)
                bool front = Vector3.Dot(Vector3.Cross(u, v), n) > 0f;
                subs.Add(front ? new[] { b, b + 1, b + 2, b, b + 2, b + 3 } : new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
                mats.Add(GhostOfBlockMaterial(m));
            }
            if (block.lying != LyingShape.None)
            {
                // rocks, a flint: the very model that will lie in this cell (LyingModels, from the cell's seed)
                var lv = new System.Collections.Generic.List<Vector3>(); var ln = new System.Collections.Generic.List<Vector3>();
                var luv = new System.Collections.Generic.List<Vector2>(); var lt = new System.Collections.Generic.List<Vector4>();
                LyingModels.Build(block.lying, LyingModels.CellSeed(cell.x, cell.y, cell.z), true, block.lyingSize, lv, ln, luv, lt);
                int first = verts.Count;
                var tri = new int[lv.Count];
                for (int i = 0; i < lv.Count; i++)
                {
                    verts.Add(lv[i]); norms.Add(ln[i]); uvs.Add(luv[i]); tans.Add(lt[i]);
                    corner.Add(Vector4.one * sky); cols.Add(new Color(sky, 0f, 0f, 1f));
                    tri[i] = first + i;
                }
                subs.Add(tri);
                mats.Add(GhostOfBlockMaterial(block.MaterialForFace(0)));
            }
            else if (block.cross)
            {
                // two crossed pictures, each seen from both sides
                var m = block.MaterialForFace(0);
                Vector3 a = new Vector3(0.15f, 0f, 0.15f), b2 = new Vector3(0.85f, 0f, 0.85f), c = new Vector3(0.85f, 0f, 0.15f), d = new Vector3(0.15f, 0f, 0.85f);
                Vector3 up = Vector3.up * Mathf.Clamp(block.crossHeight, 1, 3);   // (a tall plant: its whole first look)
                Quad(a, b2 - a, up, Vector3.Cross(b2 - a, up).normalized, m);
                Quad(b2, a - b2, up, Vector3.Cross(a - b2, up).normalized, m);
                Quad(c, d - c, up, Vector3.Cross(d - c, up).normalized, m);
                Quad(d, c - d, up, Vector3.Cross(c - d, up).normalized, m);
            }
            else if (block.stair || block.halfSpot > 0 || block.table || block.box || block.furnace || block.anvil || block.pane || block.door)
            {
                // a stair (2026-10-26): its very quads, as the chunk will draw it, turned the way it'll go down - and so a half block
                // at the top of its cell or standing upright
                var m = GhostOfBlockMaterial(block.MaterialForFace(0));
                foreach (var q in block.door ? DoorShape.Whole(block.facing, false) : block.stair ? StairShape.QuadsFor(block.stairFacing, block.stairUpsideDown) : block.table ? TableShape.Quads : block.box ? BoxShape.Quads : block.furnace ? FurnaceShape.QuadsFor(block.facing) : block.anvil ? AnvilShapes.QuadsFor(block, block.facing) : block.pane ? PaneShape.QuadsFor(0) : HalfShape.QuadsFor(block.halfSpot))
                {
                    int b = verts.Count;
                    verts.Add(q.c0); verts.Add(q.c1); verts.Add(q.c2); verts.Add(q.c3);
                    uvs.Add(q.u0); uvs.Add(q.u1); uvs.Add(q.u2); uvs.Add(q.u3);
                    Vector3 n = FaceNormals[q.face];
                    Vector3 tu = (q.c3 - q.c0).normalized, tv = q.c1 - q.c0;
                    float w = Vector3.Dot(Vector3.Cross(n, tu), tv) >= 0f ? 1f : -1f;
                    for (int k = 0; k < 4; k++) { norms.Add(n); tans.Add(new Vector4(tu.x, tu.y, tu.z, w)); corner.Add(Vector4.one * sky); cols.Add(new Color(sky, 0f, 0f, 1f)); }
                    subs.Add(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });   // (wound as a block's faces are)
                    mats.Add(m);
                }
            }
            else
            {
                // (faces: 0 +x, 1 -x, 2 top, 3 bottom, 4 +z, 5 -z - sides with their texture upright;
                // a short block - a slab - only as tall as it is)
                float h = block.liquid ? 1f : Mathf.Clamp(block.height, 0.05f, 1f);
                Vector3 up = Vector3.up * h;
                // (a log laid along x or z - 2026-10-26: its ends take the end grain - MaterialForFace - and its long faces' texture is
                // turned so the grain runs along it, as the chunk mesher turns them: along x the +-z faces and the bottom (the top's
                // texture already runs along x here), along z the +-x faces and the top)
                bool ax = block.axis == 1, az = block.axis == 2;
                Quad(new Vector3(1, 0, 1), Vector3.back, up, Vector3.right, block.MaterialForFace(0), az);
                Quad(new Vector3(0, 0, 0), Vector3.forward, up, Vector3.left, block.MaterialForFace(1), az);
                Quad(new Vector3(0, h, 0), Vector3.forward, Vector3.right, Vector3.up, block.MaterialForFace(2), az);
                Quad(new Vector3(0, 0, 0), Vector3.right, Vector3.forward, Vector3.down, block.MaterialForFace(3), ax);
                Quad(new Vector3(0, 0, 1), Vector3.right, up, Vector3.forward, block.MaterialForFace(4), ax);
                Quad(new Vector3(1, 0, 0), Vector3.left, up, Vector3.back, block.MaterialForFace(5), ax);
            }
            blockGhostMesh.Clear();
            blockGhostMesh.SetVertices(verts);
            blockGhostMesh.SetNormals(norms);
            blockGhostMesh.SetTangents(tans);
            blockGhostMesh.SetUVs(0, uvs);
            blockGhostMesh.SetUVs(1, corner);
            blockGhostMesh.SetColors(cols);
            blockGhostMesh.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) blockGhostMesh.SetTriangles(subs[i], i);
            blockGhostMesh.RecalculateBounds();
            blockGhostMR.sharedMaterials = mats.ToArray();
        }

        void ShowTorchGhost()
        {
            int kind = (HoldingTorch ? 0 : HoldingFreshTorch ? 1 : HoldingBurntTorch ? 3 : 2) + 4 * HeldTorchHandle;   // (and its stick - 2026-10-30 03:28; burnt down 3 - 2026-11-04)
            if (torchGhost == null || torchGhostKind != kind)
            {
                if (torchGhost != null) Destroy(torchGhost);
                torchGhost = new GameObject("Torch Ghost");
                torchGhost.transform.SetParent(preview, false);
                TorchModel.Build(torchGhost.transform, 1f, kind % 4 == 0, kind % 4 == 1, kind / 4, kind % 4 == 3);
                foreach (var r in torchGhost.GetComponentsInChildren<MeshRenderer>(true))
                {
                    // (its flame left out; the wood and wrap see-through)
                    if (r.gameObject.name.StartsWith("Flame")) { r.enabled = false; continue; }
                    var g = GhostOfTexture(r.sharedMaterial, null, 0.55f);
                    if (g != null) r.sharedMaterial = g;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    r.SetPropertyBlock(null);
                }
                foreach (var l in torchGhost.GetComponentsInChildren<Light>(true)) Destroy(l);
                torchGhostKind = kind;
            }
            // stood on top of a block, or leaning out from a wall - as Torches.Place puts it
            var t = torchGhost.transform;
            if (placeNormal.y > 0) { t.position = new Vector3(placeCell.x + 0.5f, placeCell.y, placeCell.z + 0.5f); t.rotation = Quaternion.identity; }
            else
            {
                Vector3 n = placeNormal;
                t.position = new Vector3(placeCell.x + 0.5f, placeCell.y + 0.04f, placeCell.z + 0.5f) - n * 0.495f;
                t.rotation = Quaternion.AngleAxis(22f, Vector3.Cross(Vector3.up, n));
            }
            torchGhost.SetActive(true);
        }

        void ShowSlimeGhost(Vector3 foot)
        {
            if (slimeGhost == null)
            {
                slimeGhost = GameObject.CreatePrimitive(PrimitiveType.Cube);
                slimeGhost.name = "Pale Slime Ghost";
                Destroy(slimeGhost.GetComponent<Collider>());
                slimeGhost.transform.SetParent(preview, false);
                slimeGhost.transform.localScale = Vector3.one * Forgotten.Creatures.PaleSlime.Size;
                var r = slimeGhost.GetComponent<MeshRenderer>();
                var g = GhostOfTexture(null, Resources.Load<Texture2D>("Creatures/PaleSlime"), 0.35f);
                if (g != null) r.sharedMaterial = g;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            slimeGhost.transform.position = foot + Vector3.up * Forgotten.Creatures.PaleSlime.Size * 0.5f;
            slimeGhost.SetActive(true);
        }

        /// <summary>
        /// Steps through the grid cell by cell along the ray (Amanatides &amp; Woo).
        /// Returns the first occupied cell and the face normal it was entered through.
        /// </summary>
        bool VoxelRaycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out Vector3Int normal)
        {
            cell = Vector3Int.FloorToInt(origin);
            normal = Vector3Int.zero;
            dir.Normalize();

            int stepX = dir.x > 0 ? 1 : -1, stepY = dir.y > 0 ? 1 : -1, stepZ = dir.z > 0 ? 1 : -1;
            float tDeltaX = dir.x != 0 ? Mathf.Abs(1f / dir.x) : float.PositiveInfinity;
            float tDeltaY = dir.y != 0 ? Mathf.Abs(1f / dir.y) : float.PositiveInfinity;
            float tDeltaZ = dir.z != 0 ? Mathf.Abs(1f / dir.z) : float.PositiveInfinity;
            float tMaxX = dir.x != 0 ? (stepX > 0 ? cell.x + 1 - origin.x : origin.x - cell.x) * tDeltaX : float.PositiveInfinity;
            float tMaxY = dir.y != 0 ? (stepY > 0 ? cell.y + 1 - origin.y : origin.y - cell.y) * tDeltaY : float.PositiveInfinity;
            float tMaxZ = dir.z != 0 ? (stepZ > 0 ? cell.z + 1 - origin.z : origin.z - cell.z) * tDeltaZ : float.PositiveInfinity;

            float tIn = 0f;   // (how far along the ray it came into this cell)
            for (int i = 0; i < 256; i++)
            {
                if (world.HasBlock(cell) && !world.IsLiquid(cell)) // aim through lava
                {
                    // a stair (2026-10-26): aimed at only where its step and its rise are, the face struck its own
                    var stair = world.GetBlockType(cell);
                    if (stair != null && (stair.stair || stair.halfSpot > 0))   // (and a half at the top or upright - 2026-10-26)
                    {
                        if (RayStair(origin, dir, cell, stair, maxDist, out float st, out var sn))
                        {
                            if (sn != Vector3Int.zero) normal = sn;
                            rayHit = origin + dir * st;
                            return true;
                        }
                    }
                    else
                    {
                        rayHit = origin + dir * tIn;
                        // a short block (a slab: a slime's corpse) only fills the bottom of its cell: aim over it
                        float h = world.HeightOf(cell);
                        if (h >= 1f) return true;
                        if (Torches.RayBox(origin, dir, cell, cell + new Vector3(1f, h, 1f), out float th) && th <= maxDist)
                        {
                            if (normal == Vector3Int.zero || (normal.y == 0 && origin.y + dir.y * th >= cell.y + h - 0.001f)) normal = Vector3Int.up;   // (came down onto its top)
                            rayHit = origin + dir * th;
                            return true;
                        }
                    }
                }

                float t;
                if (tMaxX < tMaxY && tMaxX < tMaxZ)
                {
                    cell.x += stepX; t = tMaxX; tMaxX += tDeltaX; normal = new Vector3Int(-stepX, 0, 0);
                }
                else if (tMaxY < tMaxZ)
                {
                    cell.y += stepY; t = tMaxY; tMaxY += tDeltaY; normal = new Vector3Int(0, -stepY, 0);
                }
                else
                {
                    cell.z += stepZ; t = tMaxZ; tMaxZ += tDeltaZ; normal = new Vector3Int(0, 0, -stepZ);
                }
                if (t > maxDist) return false;
                tIn = t;
            }
            return false;
        }

        // where the last aim struck (VoxelRaycast) - a stair goes down upside down when it's the upper half of a side
        Vector3 rayHit;

        // a ray against a stair's step and rise (StairShape.Boxes): the nearer hit within reach, and the face it came in through
        static bool RayStair(Vector3 o, Vector3 d, Vector3Int cell, BlockType t, float maxDist, out float dist, out Vector3Int n)
        {
            Vector3 aLo, aHi, bLo, bHi;
            int boxes = 2;
            if (t.stair) StairShape.Boxes(t.stairFacing, t.stairUpsideDown, out aLo, out aHi, out bLo, out bHi);
            else { HalfShape.Box(t.halfSpot, out aLo, out aHi); bLo = aLo; bHi = aHi; boxes = 1; }   // (a half block: its one box)
            dist = float.PositiveInfinity; n = Vector3Int.zero;
            bool any = false;
            for (int k = 0; k < boxes; k++)
            {
                Vector3 lo = (Vector3)cell + (k == 0 ? aLo : bLo), hi = (Vector3)cell + (k == 0 ? aHi : bHi);
                if (!RayBoxFace(o, d, lo, hi, out float bt, out var bn) || bt > maxDist || bt >= dist) continue;
                dist = bt; n = bn; any = true;
            }
            return any;
        }

        // Torches.RayBox, also giving the face it entered by (zero if it starts inside)
        static bool RayBoxFace(Vector3 o, Vector3 d, Vector3 min, Vector3 max, out float t, out Vector3Int n)
        {
            float t0 = 0f, t1 = float.PositiveInfinity; int axis = -1; float sign = 0f;
            n = Vector3Int.zero; t = 0f;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(d[a]) < 1e-8f)
                {
                    if (o[a] < min[a] || o[a] > max[a]) return false;
                    continue;
                }
                float inv = 1f / d[a];
                float near = (min[a] - o[a]) * inv, far = (max[a] - o[a]) * inv;
                if (near > far) { var s = near; near = far; far = s; }
                if (near > t0) { t0 = near; axis = a; sign = d[a] > 0f ? -1f : 1f; }
                t1 = Mathf.Min(t1, far);
                if (t0 > t1) return false;
            }
            t = t0;
            if (axis >= 0) { n[axis] = (int)sign; }
            return true;
        }

        // a block as it'll go down: a log laid along the face clicked (2026-10-26); a stair turned with its high back the way you
        // look - the steps rising away from you - and hung upside down against an underside or the upper half of a side
        // (2026-10-26, user: "let's have 2 and 3 crude planks make half and stair blocks"; chose steps rising away from you)
        BlockType Oriented(BlockType block)
        {
            if (block == null) return null;
            var up = block.Upright;
            var f = cam.transform.forward;
            int facing = Mathf.Abs(f.x) > Mathf.Abs(f.z) ? (f.x > 0f ? 1 : 3) : (f.z > 0f ? 0 : 2);
            bool under = placeNormal.y < 0 || (placeNormal.y == 0 && rayHit.y - Mathf.Floor(rayHit.y) > 0.5f);
            if (up.stairTurns != null && up.stairTurns.Length >= 8) return up.StairFor(facing, under);
            if (up.door) return up.DoorFor(facing, false, false) ?? up;   // (a crude door: shut across the near side of its cell, its hinge on your left - 2026-11-27)
            if (up.facingTurns != null && up.facingTurns.Length >= 8) return up.FacingFor(facing, false);   // (the Crude Furnace: its mouth toward you - 2026-11-07)
            if (HasHalfWays(up))
            {
                // a half block (2026-10-26): lying flat, in the top of its cell against an underside or the upper half of a side, else
                // the bottom; standing upright (R), against the block whose side was clicked - or, put on a top or under a bottom, in
                // the far half, the way you look
                int spot;
                if (!halfUpright) spot = under ? 1 : 0;
                else if (placeNormal.y == 0) spot = HalfShape.UprightToward(placeNormal.x > 0 ? 3 : placeNormal.x < 0 ? 1 : placeNormal.z > 0 ? 2 : 0);
                else spot = HalfShape.UprightToward(facing);
                return up.HalfFor(spot) ?? up;
            }
            return block.LaidFor(placeNormal);
        }

        // a crude door (2026-11-27, user: "Lets make doors"; chose: swinging open on its hinge, creatures kept out): room for one with its bottom half
        // here - the cell above free as well, and neither in you or anything else put there
        bool DoorRoom(Vector3Int cell)
        {
            var above = cell + Vector3Int.up;
            return world.InBounds(above) && world.CanReplace(above) && !world.IsLiquid(above) && !OverlapsBody(above) && !OverlapsBody(cell)
                && !torches.Has(above) && !campfires.Has(above) && !stakes.Has(above) && !crucibles.Has(above);
        }
        // right-clicked: swung open, or shut. One half changed - BlockWorld swings the other with it - and its leaf seen turning on its hinge
        // (DoorSwingView). Not shut on you
        void ToggleDoor(Vector3Int cell, BlockType t)
        {
            var lower = t.doorTop ? cell + Vector3Int.down : cell;
            bool open = !t.doorOpen;
            if (!open && (OverlapsBody(lower) || OverlapsBody(lower + Vector3Int.up))) { if (inventory != null) inventory.Note("you're in the way of it"); return; }
            var want = t.Upright.DoorFor(t.facing, open, t.doorTop);
            if (want == null) return;
            var lt = world.GetBlockType(lower);
            if (lt != null && lt.door && !lt.doorTop && lt.Upright == t.Upright) DoorSwingView.Swing(lower, lt, open);
            ushort wid = world.registry.IdOf(want);
            world.SetBlock(cell, wid);
            AskBlock(cell, wid);
            var other = t.doorTop ? cell + Vector3Int.down : cell + Vector3Int.up;
            AskBlock(other, world.GetBlockId(other));
            swingTime = Time.time;
            Forgotten.Creatures.Noise.Make((Vector3)lower + new Vector3(0.5f, 1f, 0.5f), placeNoise * 0.5f, this);
            UpdateTarget();
        }

        // In someone else's world, every change is shown here at once and also asked of the host,
        // whose answer (sent back to everyone) is the one that sticks.
        static void AskBlock(Vector3Int cell, ushort id)
        {
            if (WorldNet.IsClient) WorldNet.RequestBlock?.Invoke(cell, id);
        }
        static void AskTorch(Vector3Int cell, Vector3Int normal, byte kind)
        {
            if (WorldNet.IsClient) WorldNet.RequestTorch?.Invoke(new TorchChange { cell = cell, normal = normal, kind = kind });
        }

        // Would a block in this cell intersect the player's body? (touching is fine)
        bool OverlapsBody(Vector3Int c) => player != null && player.Overlaps(c);

        // a fallen stick picked up: the size it lies there as (LyingModels.StickSize, from its spot) - a small stick
        // (a material, stacks), the medium stick or the large stick (weapons)
        static ItemStack StickFrom(Vector3Int cell, bool birch = false)
        {
            int size = LyingModels.StickSize(LyingModels.CellSeed(cell.x, cell.y, cell.z));
            var s = ItemStack.Of(size == 0 ? ItemKind.SmallStick : size == 1 ? ItemKind.Stick : ItemKind.LargeStick, 1);
            if (birch) s.uses = (byte)Durability.BirchBark;   // (one lying under a birch pine: a birch stick - 2026-11-28)
            return s;
        }

        // what breaking a block gives: the block - or, for a full block made of two halves (a whole
        // block of slime corpse, a double slab), the two halves - popped out of its cell, to be picked
        // up (drawn to you when you're near). In creative too (2026-11-01, user: "ok make blocks drop in creative" - nothing was left there).
        void CollectBroken(BlockType t, Vector3Int cell, bool toPack = false)
        {
            // (taken up by hand, what it gives goes into the pack - only what doesn't fit drops: 2026-10-31, PickUpByHand)
            void Give(ItemStack g) { if (g.IsEmpty) return; int left = toPack && inventory != null ? inventory.Add(g) : g.count; if (left > 0) DroppedItems.Pop(g.With(left), cell); }
            // a stalactite or stalagmite broken gives a rock of its stone; and whatever of one was held by this block falls with it, each
            // cell giving its rock (2026-11-07, Spikes) - its own rock worked out first, while what lies past it still says whether it's the tip
            var spikeRock = Spikes.RockFor(t, cell);
            Spikes.BreakLoose(cell, Give, c => AskBlock(c, BlockRegistry.Air));
            if (t != null && (t.Upright.table || t.Upright.anvil)) TableStore.Spill(cell);   // (a crafting table: what was on it falls - 2026-10-27)
            if (BoxStore.IsBox(t)) BoxStore.Spill(cell);   // (a Crude Box: what was in it goes into a bag where it stood - 2026-11-07)
            if (FurnaceStore.IsFurnace(t)) FurnaceStore.Spill(cell);   // (a Crude Furnace: what's in it too - 2026-11-07)
            if (t == null) return;
            t = t.Upright;   // (a log laid on its side gives back the log)
            if (Spikes.Is(t)) { Give(spikeRock); return; }   // (a spike: its rock, not itself)
            // rope grass broken (with the pickaxe) gives nothing: its fiber is had by pulling at it with an empty hand instead
            // (2026-10-26 - PullRopeGrass; it gave 1 - 2 fiber when broken for a few minutes before that)
            if (t.id == "rope_grass" || t.id == "rope_grass_sprout" || t.id == "rope_grass_young") return;
            // a web broken - torn away by hand, or cut with the knife: its silk, not itself (2026-11-07)
            if (t.web) { Give(ItemStack.Of(ItemKind.SpiderSilk, 1)); return; }
            // a seed growing up broken - seedling, sapling or young tree: its seed back (2026-10-30, tree seeds)
            var bw = BlockWorld.Instance;
            if (bw != null && bw.registry != null && bw.IsSapling(bw.registry.IdOf(t), out bool saplingBirch, out _))
            {
                Give(ItemStack.Of(TreeSeeds.Of(saplingBirch), 1));
                return;
            }
            // needles broken now and then let their tree's seed fall too (2026-10-30, user: "Lets add tree seeds")
            if ((t.id == "leaves" || t.id == "birch_leaves") && Random.value < TreeSeeds.LeafChance)
                Give(ItemStack.Of(TreeSeeds.Of(t.id == "birch_leaves"), 1));
            // stone broken comes up as rocks, not as itself (2026-10-31 22:56, user: "Lets make stone drop rocks 2-3large and maby some small amd
            // medium ones"): 2 - 3 Large Rocks and 0 - 2 smaller (small or medium) - Old Stone and Hollowstone their own rocks (StoneRocks)
            if (chiselled && t.id == "stone") { Give(ItemStack.OfBlock(t, 1)); return; }   // (cut out whole with the hammer and chisel: the block itself - 2026-11-18 21:26)
            if (ScrapOre(t, Give)) return;   // (iron scrap ore: its scrap, and the stone or earth it was in - 2026-11-08 21:04)
            if (StoneRocks(t, Give)) { var stoneScrap = DugScrap(t); if (!stoneScrap.IsEmpty) Give(stoneScrap); return; }
            if (t.halfBlock != null) Give(ItemStack.OfBlock(t.halfBlock, 2));
            else Give(ItemStack.OfBlock(t, 1));
            var scrap = DugScrap(t);
            if (!scrap.IsEmpty) Give(scrap);
        }

        /// <summary>How many Large Rocks a block of stone breaks into (at least, at most - inclusive), and how many smaller ones beside them
        /// (0 to SmallerRocksMax, each small or medium: small SmallRockChance of the time).</summary>
        public const int LargeRocksMin = 2, LargeRocksMax = 3, SmallerRocksMax = 2;
        public const float SmallRockChance = 0.6f;
        // stone, Old Stone or Hollowstone broken: its rocks given (each size stacked as one), true - or false if it isn't stone (or there are
        // no rock blocks to give). Stone's are the grey rocks; Old Stone's and Hollowstone's their own (ItemIconArt.RockFamily)
        static bool StoneRocks(BlockType t, System.Action<ItemStack> give)
        {
            if (t == null) return false;
            string fam = t.id == "stone" ? "" : t.id == "old_stone" ? "old" : t.id == "deep_stone" ? "hollow" : t.id == "sandstone" ? "sand" : null;   // (sandstone breaks into its own rocks - 2026-11-29 18:13, user: "Lets make sand stone rock set")
            if (fam == null) return false;
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return false;
            BlockType Rock(int size) => w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Rocks && b.lyingSize == size && ItemIconArt.RockFamily(b) == fam)
                ?? w.registry.blocks.Find(b => b != null && b.lying == LyingShape.Rocks && b.lyingSize == size);
            var large = Rock(2);
            if (large == null) return false;
            give(ItemStack.OfBlock(large, Random.Range(LargeRocksMin, LargeRocksMax + 1)));
            int small = 0, medium = 0, extra = Random.Range(0, SmallerRocksMax + 1);
            for (int i = 0; i < extra; i++) { if (Random.value < SmallRockChance) small++; else medium++; }
            var sr = small > 0 ? Rock(0) : null; if (sr != null) give(ItemStack.OfBlock(sr, small));
            var mr = medium > 0 ? Rock(1) : null; if (mr != null) give(ItemStack.OfBlock(mr, medium));
            return true;
        }

        // ---- scrap metal dug out of the ground (2026-10-28, user: "Lets make scrape metel pieces small medium and large"; found on the
        // ground, in caves and dug out of blocks): now and then a piece comes up with the earth or stone that's broken - stone 1 in
        // 40, gravel 1 in 30, dirt, grass and sand 1 in 80 - mostly small (small 70%, medium 25%, large 5%)
        static ItemStack DugScrap(BlockType t)
        {
            if (t == null) return default;
            float chance = t.id == "stone" || t.id == "old_stone" || t.id == "deep_stone" ? 1f / 40f : t.id == "gravel" ? 1f / 30f : t.id == "dirt" || t.id == "grass" || t.id == "snow_grass" || t.id == "sand" ? 1f / 80f : 0f;
            if (chance <= 0f || Random.value >= chance) return default;
            float r = Random.value;
            int size = r < 0.7f ? 0 : r < 0.95f ? 1 : 2;
            var w = BlockWorld.Instance;
            var b = w != null && w.registry != null ? w.registry.blocks.Find(x => x != null && x.lying == LyingShape.Scrap && x.lyingSize == size) : null;
            return b != null ? ItemStack.OfBlock(b, 1) : default;
        }

        // ---- iron scrap ore broken (2026-11-08 21:04, user: "Ok let make Ieon scrap ore"; chose: random iron scrap): Iron Scrap Ore gives
        // ScrapOreStone pieces of iron scrap and 1 - 2 Large Rocks of the stone round them; Iron Scrap Dirt ScrapOreEarth pieces and a block
        // of Dirt. Each piece iron scrap metal, a plate or a blade (55 / 25 / 20%), small, medium or large (60 / 30 / 10%). False if it isn't ore.
        public static readonly Vector2Int ScrapOreStone = new Vector2Int(2, 3), ScrapOreEarth = new Vector2Int(1, 2);
        static bool ScrapOre(BlockType t, System.Action<ItemStack> give)
        {
            if (t == null || (t.id != "iron_scrap_ore" && t.id != "iron_scrap_dirt")) return false;
            var w = BlockWorld.Instance;
            if (w == null || w.registry == null) return true;
            bool stone = t.id == "iron_scrap_ore";
            var range = stone ? ScrapOreStone : ScrapOreEarth;
            int n = Random.Range(range.x, range.y + 1);
            for (int i = 0; i < n; i++)
            {
                float k = Random.value, s = Random.value;
                var shape = k < 0.55f ? LyingShape.Scrap : k < 0.8f ? LyingShape.ScrapPlate : LyingShape.ScrapBlade;
                int size = s < 0.6f ? 0 : s < 0.9f ? 1 : 2;
                var b = w.registry.blocks.Find(x => x != null && x.lying == shape && x.lyingSize == size)
                     ?? w.registry.blocks.Find(x => x != null && x.lying == LyingShape.Scrap && x.lyingSize == size);
                if (b != null) give(ItemStack.OfBlock(b, 1));
            }
            if (stone)
            {
                var rock = w.registry.blocks.Find(x => x != null && x.lying == LyingShape.Rocks && x.lyingSize == 2 && ItemIconArt.RockFamily(x) == "");
                if (rock != null) give(ItemStack.OfBlock(rock, Random.Range(1, 3)));
            }
            else
            {
                var dirt = w.registry.blocks.Find(x => x != null && x.id == "dirt");
                if (dirt != null) give(ItemStack.OfBlock(dirt, 1));
            }
            return true;
        }

        /// <summary>How many Clay Lumps a block of clay comes up as (dug with the shovel - nothing else breaks it).</summary>
        public const int ClayLumps = 4;
        // what the shovel digs: dropped on the floor where it was, as everything broken with a tool (2026-11-01 23:30, user: "unless its the pick up
        // animation blocks broken should drop there stuff on the floor"; it went straight into the pack from 2026-10-27, "scoop up dug blocks")
        void Scoop(BlockType t, Vector3Int cell)
        {
            if (t == null) return;   // (creative too, 2026-11-01)
            t = t.Upright;
            if (ScrapOre(t, g => DroppedItems.Pop(g, cell))) return;   // (iron scrap dirt dug: its scrap and its earth - 2026-11-08 21:04)
            var got = t.halfBlock != null ? ItemStack.OfBlock(t.halfBlock, 2) : ItemStack.OfBlock(t, 1);
            if (t.id == "clay") got = ItemStack.Of(ItemKind.ClayLump, ClayLumps);   // (clay comes up in lumps - 2026-10-27, user: "lets make clay and clay lumps")
            else if (t.id == "clay_slab") got = ItemStack.Of(ItemKind.ClayLump, 2);   // (its slab and stairs too, as many as made them - 2026-11-16)
            else if (t.id == "clay_stairs") got = ItemStack.Of(ItemKind.ClayLump, 3);
            DroppedItems.Pop(got, cell);
            var scrap = DugScrap(t);   // (scrap metal, now and then - 2026-10-28)
            if (!scrap.IsEmpty) DroppedItems.Pop(scrap, cell);
        }

        // a torch knocked down (or fallen off): it drops where it was
        // (the kind's low bits what it was, bits 4 - 5 its stick - 2026-10-30 03:28)
        void DropTorch(byte torchKind, Vector3Int cell)
        {
            byte kind = (byte)(torchKind & 0x07);   // (bit 3 the birch bark's since 2026-11-28 - Torches.HandleBits)
            if (kind == TorchChange.Removed) return;   // (creative too, 2026-11-01)
            var dropped = ItemStack.Of(ItemStack.TorchItem(kind), 1);
            dropped.uses = (byte)(Durability.HandleUses(Torches.HandleOfBits(torchKind)) | (kind == TorchChange.Lit ? torchKind & Torches.OnceOut : 0));   // (the stick it was made with; lit, if it was relit - Torches.OnceOut, 2026-11-04)
            DroppedItems.Pop(dropped, cell);
        }

        // ---------- breaking ----------

        void HandleBreaking(Mouse mouse)
        {
            HandBreaking = false;
            if (Combat.Instance != null && Combat.Instance.Guarding) { ResetBreak(); heavyFrom = -9f; toolFrom = -9f; Heavy01 = 0f; return; }   // (guarding: no swinging - 2026-11-11)
            if (toolFrom >= 0f && !(HoldingFlintAxe || HoldingSword || HoldingScrapPick || HoldingFlintKnife || HoldingShovel || HoldingStoneHammer)) { toolFrom = -9f; Heavy01 = 0f; }   // (the tool put away mid-blow)   // (the Stone Hammer too - 2026-11-18 23:22, user: "hammer and chiseling rock desent work": left out, its press was dropped the next frame, so no blow ever landed)
            if (StrikeHeld(mouse)) { ResetBreak(); return; }   // (a blow held back - at a creature, a block or the air - or let go)
            // (rocks, flint and sticks lying on the ground are picked up with a right click now - HandlePlacing, PickUpLying -
            // and a left click leaves them be: not broken with a pickaxe either)
            if (AimingAtLying) { ResetBreak(); return; }
            // left-click on a crafting table: the pack opens on the making page with its 3 x 3 grid (2026-10-29 00:57, user: "lets ...
            // make it left mouse click to open the crafting table so we can pick it up with the right" - it was the right click till
            // then). A table isn't broken by mining any more: it's picked up whole with a right click (HandlePlacing, PickUpTable)
            // a placed Clay Crucible (2026-11-08 20:30, user: "...give them a 3x3 invintory"; chose: like the crude box): left-clicked, its 3 x 3
            // opens over the pack (Inventory.OpenCrucible); picked up whole with the right held, what's in it still in it
            if (aimCru && aimRat == null && aimAnimal == null && aimBody == null && aimDummy == null && inventory != null
                && (Combat.Instance == null || !Combat.Instance.Ready))
            {
                ResetBreak();
                if (HeldKind == ItemKind.Empty) return;   // (a tap opens it, a hold picks it up - HandlePlacing's HoldPick, 2026-11-11)
                if (mouse.leftButton.wasPressedThisFrame) { CancelPick(); inventory.OpenCrucible(cruCell); }
                return;
            }
            if (hasTarget && !aimTorch && !aimFire && !aimCru && aimRat == null && aimAnimal == null && aimBody == null && aimDummy == null && inventory != null
                && (Combat.Instance == null || !Combat.Instance.Ready))
            {
                var tt = world.GetBlockType(targetCell);
                if (tt != null && (tt.table || tt.anvil))   // (the Stone Anvil: its grid opened as a table's - 2026-11-18 20:12, user: "give it a crafting grid")
                {
                    ResetBreak();
                    if (HeldKind == ItemKind.Empty) return;   // (tapped it opens, held it's picked up - HoldPick, 2026-11-11)
                    if (mouse.leftButton.wasPressedThisFrame) { CancelPick(); inventory.OpenTable(targetCell); }
                    return;
                }
                // a Crude Box the same (2026-11-08 02:42, user: "lets make shure its left click for opening chest" - right-clicked till then, and
                // broken by mining with the left held): left-clicked it opens; picked up whole with the right held, as a table is
                if (BoxStore.IsBox(tt))
                {
                    ResetBreak();
                    if (BoxStore.HasItems(targetCell) ? HeldKind == ItemKind.Empty && inventory.LeftItem.IsEmpty : HeldKind == ItemKind.Empty) return;   // (tapped it opens, held it's picked up - lifted, full, with both hands empty - HoldPick, 2026-11-11)
                    if (mouse.leftButton.wasPressedThisFrame) { CancelPick(); inventory.OpenBox(targetCell); }
                    return;
                }
                // a Crude Furnace the same (2026-11-09 01:08, user: "make shure the the furnace is opend by left click" - right-clicked till then, and
                // broken by mining with a pick): left-clicked it opens; picked up with the right held, what's in it into a bag where it stood
                if (FurnaceStore.IsFurnace(tt))
                {
                    ResetBreak();
                    if (HeldKind == ItemKind.Empty) return;   // (tapped it opens, held it's picked up - HoldPick, 2026-11-11)
                    if (mouse.leftButton.wasPressedThisFrame) { CancelPick(); inventory.OpenFurnace(targetCell); }
                    return;
                }
            }
            if (Combat.OwnsLeft(this)) { ResetBreak(); return; }   // (fighting has Left Mouse: a blade, a rat, nothing in reach, or a blow under way)
            // (2026-10-25 02:01, user: "get rid of punch for breaking blocks" - both the punch and breaking by hand, for now: a bare
            // hand only strikes a rat or knocks a torch down, and only those get the punch)
            // Aiming at a farm animal (2026-10-28): a click (with anything) strikes it - it runs, and its herd with it; enough
            // blows kill it, and it leaves its meat (and a cow its hide, a sheep its wool, a chicken its feathers)
            // a dead one lying there (2026-10-29): a click does nothing to it - and nothing to the ground behind it (Right Mouse held, with a
            // flint knife, butchers it)
            if (aimBody != null) { ResetBreak(); return; }
            if (aimAnimal != null)
            {
                ResetBreak();
                if (mouse.leftButton.wasPressedThisFrame) { heavyFrom = Time.time; heavyRung = false; strikeHeldFor = -1f; }   // (the blow comes as the button is let go - StrikeHeld)
                return;
            }
            // Aiming at a rat: a click (with anything) strikes it - it bolts; a few blows kill it
            // (a pickaxe hits twice as hard as your hand)
            if (aimRat != null)
            {
                ResetBreak();
                if (mouse.leftButton.wasPressedThisFrame) { heavyFrom = Time.time; heavyRung = false; strikeHeldFor = -1f; }   // (the blow comes as the button is let go - StrikeHeld)
                return;
            }
            // Aiming at a campfire: a click (with anything) opens its menu - its nine places of things to burn and its cooking places
            // (2026-10-29 00:59, user: "lets have a crafting menu for the campfire"; Inventory.OpenCampfire). It used to knock it apart:
            // that's a right click with an empty hand now (HandlePlacing) - one never lit is picked up, one that has burnt scatters
            if (aimFire)
            {
                ResetBreak();
                var aimedFire = campfires.At(fireCell);
                if (aimedFire != null && !aimedFire.lit && HeldKind == ItemKind.Empty) return;   // (an unlit one: tapped it opens, held it's picked up - HoldPick, 2026-11-11)
                if (mouse.leftButton.wasPressedThisFrame && inventory != null) { CancelPick(); inventory.OpenCampfire(fireCell); }
                return;
            }
            // Aiming at a stake (2026-10-29): a click knocks it over - the sharpened stick falls where it stood
            if (aimStake)
            {
                ResetBreak();
                if (HeldKind == ItemKind.Empty) return;   // (tapped it's knocked over, held it's pulled up - HoldPick, 2026-11-11)
                if (mouse.leftButton.wasPressedThisFrame) KnockStake(stakeCell);
                return;
            }
            // Aiming at a torch: a click (with anything) knocks it down.
            if (aimTorch)
            {
                ResetBreak();
                if (HeldKind == ItemKind.Empty) return;   // (tapped it's knocked down, held it's taken into the pack - HoldPick, 2026-11-11)
                if (mouse.leftButton.wasPressedThisFrame) KnockTorch(torchCell);
                return;
            }
            if (HoldingAnyTorch)
            {
                // Torch in hand, a block aimed at: nothing to break with it.
                ResetBreak();
                if (mouse.leftButton.wasPressedThisFrame) { heavyFrom = Time.time; heavyRung = false; strikeHeldFor = -1f; }   // (swung - at the air or a block - as the button's let go: StrikeHeld, 2026-11-11)
                return;
            }

            if (HoldingPickaxe)
            {
                // Test pickaxe: every hit breaks the block straight away; holding keeps digging.
                ResetBreak();
                // (a training dummy aimed at: a click takes it away - 2026-10-26)
                if (aimDummy != null)
                {
                    if (mouse.leftButton.wasPressedThisFrame) { swingTime = Time.time; NotePunch(); aimDummy.Remove(); aimDummy = null; nextPickTime = Time.time + pickaxeRepeat; }
                    return;
                }
                // (the blow lands as the swing comes down - PlayerModel's PunchHit, PickaxeLand after the click - and the block breaks
                //  then, with its sound: 2026-10-31, user: breaking's "timing is off" - it went the instant you clicked, before the arm moved)
                if (pickaxeLandAt >= 0f)
                {
                    if (Time.time >= pickaxeLandAt) { bool pickaxeOnTime = Time.time - pickaxeLandAt < 0.5f; pickaxeLandAt = -1f; if (pickaxeOnTime) PickaxeLands(); }
                    else return;   // (mid-swing: nothing new starts)
                }
                bool hit = mouse.leftButton.wasPressedThisFrame || (mouse.leftButton.isPressed && Time.time >= nextPickTime);
                if (hit)
                {
                    swingTime = Time.time; NotePunch();
                    nextPickTime = Time.time + pickaxeRepeat;
                    if (hasTarget) { pickaxeLandAt = Time.time + PickaxeLand; pickaxeCell = targetCell; }
                }
                return;
            }

            if (HoldingFlintAxe || HoldingSword) { Chop(mouse, false); return; }   // (the sword swung as the axe - 2026-11-27)
            if (HoldingScrapPick) { Chop(mouse, false, false, true); return; }
            if (HoldingStoneHammer) { Chop(mouse, false, false, false, true); return; }
            if (HoldingFlintKnife) { Chop(mouse, true); return; }
            if (HoldingShovel) { Chop(mouse, false, true); return; }

            // A bare hand (or a block held) doesn't break blocks any more (02:01) - only the pickaxe does: no wobble, no chipping.
            // But he swings whenever you click (2026-11-11, user: "lets let the player swing when ever and let the use the heavy swing on blocks" - chose "hold charges, release hits"): at the block or the air, as the button's let go -
            // held, drawn back into a heavy (StrikeHeld). Not where an empty hand's hold picks a thing up (rope grass, a tier 0 block).
            ResetBreak();
            if (mouse.leftButton.wasPressedThisFrame && !(HeldKind == ItemKind.Empty && (AimingAtRopeGrass || AimingAtHandBlock))) { heavyFrom = Time.time; heavyRung = false; strikeHeldFor = -1f; }
        }

        // ---- chopping with the flint axe (2026-10-26, user: "ok let's make a flint axe" - it chops wood and it's a weapon):
        // out of the ready stance, Left Mouse held at wood (logs, planks, a ladder, leaves) swings the axe again and again,
        // ChopEvery apart; each blow lands ChopLand into its swing (as the punch's arm comes through) with a chop and a knock of
        // noise, and takes the block ChopEvery / (hardness x ChopSeconds) of the way - a log (1.5) in 4 blows, planks (1) in 3,
        // leaves in one. The block wobbles as it goes (as breaking by hand did). Let go, or look away, and it starts again.
        // Anything else is only swung at: a dull knock off it, nothing broken. (In the ready stance Left Mouse is fighting's.)
        const float ChopEvery = 0.8f, ChopLand = 0.35f, ChopSeconds = 2f, ChopNoise = 9f;
        float nextChopTime, chopLandAt = -1f;
        Vector3Int chopCell;
        // the flint knife (2026-10-26 19:07, user: "cut leaves and grass fast", "cut rope grass in one go"): the same, quicker - a
        // cut every KnifeEvery, landing KnifeLand in, leaves and grass in one cut; at full-grown rope grass a click takes a pull of
        // its fiber straight away (as holding Right Mouse on it with an empty hand does - the third pull takes the tuft), wearing
        // the knife by 1. Wood and anything else it only knocks at.
        // (2026-11-29 22:13, user: "Lets look at all the knife poke there way to fast": a poke every 0.55 landing 0.25 in - was 0.3 / 0.13 - PlayerModel's
        //  KnifePokeEvery / KnifePokeLand; what it cuts still takes KnifeMinSeconds, about two pokes now)
        const float KnifeEvery = 0.55f, KnifeLand = 0.25f, KnifeSeconds = 1f;
        // (2026-10-27 23:12, user: "lets make cutting with the knife take a second so the animation can play": nothing it cuts
        //  goes in under KnifeMinSeconds of cutting - leaves, grass, vines and a pull of rope grass's fiber each take about four
        //  cuts now, held down, instead of one at a click - and the knife wears by 1 for each thing cut, not each stroke)
        const float KnifeMinSeconds = 1f;
        // the wooden shovel (2026-10-27, user: "lets make a one handed shovel out of a medium stick and short rope and a crude square plank" - "dig soft ground fast", "scoop up dug blocks"): the same again at soft
        // ground - dirt, grass, sand, gravel - a scoop every ShovelEvery, landing ShovelLand in, ShovelSeconds a unit of hardness (dirt
        // and sand in 2, grass in 3), with a dull thud; what it digs goes straight into the pack (Scoop - only what doesn't fit drops).
        // Anything else it only knocks at.
        const float ShovelEvery = 0.6f,   /* (0.6 since 2026-11-01 23:46 - a slower flick, PlayerModel.DigEvery; the dig's speed is ShovelSeconds, unchanged) */ ShovelLand = 0.2f, ShovelSeconds = 1.5f;
        // the Scrap Metal Pickaxe (2026-10-31, user: "lets add a scrap metel pick axe"; chose "break stone faster"): swung as the axe is, at stone -
        // stone, its slabs, old stone and deep stone - a blow every ChopEvery, PickSeconds a unit of hardness: stone (2) in 3 blows, old stone
        // (2.6) in 4, deep stone (3.2) in 5. What it breaks it gives, as breaking does (scrap metal now and then from stone). Anything else it
        // only knocks at. Each blow wears it by 1
        const float PickSeconds = 1.2f;
        // the Iron Scrap Axe and Shovel (2026-11-12 18:06, user: "Lets make a scrap metel axe and shovel"; chose tier 2, faster, lasting longer): as the Flint Axe and the Wooden Shovel,
        // each unit of hardness taking ScrapToolSeconds of what theirs does - a log in 3 blows (4 with flint), dirt and sand in 2 scoops at most, quicker on grass
        const float ScrapToolSeconds = 0.65f;
        // the Stone Hammer (2026-11-18 20:48, user: "Lets do swinging for the hammer"): swung as the tools are - a press draws it back, letting go
        // swings it (held, a heavy) - a quicker blow than the axe's, a blow every HammerEvery landing HammerLand in (PlayerModel's HammerKeys);
        // what it can't work (BlockTiers) it only knocks at
        const float HammerEvery = 0.6f, HammerLand = 0.3f;
        void Chop(Mouse mouse, bool knife, bool shovel = false, bool pick = false, bool hammer = false)
        {
            // (2026-11-25 16:54, user: "Lets have the hammer just use the same set as the axe and pick axe": swung as the axe and the pickaxe now - ChopEvery /
            //  ChopLand, PlayerModel's axe chop - its own quicker blow only on the chisel, a Rot Iron Chisel in the left hand, PlayerModel's chisel taps)
            bool hammerTaps = hammer && inventory != null && inventory.LeftItem.kind == ItemKind.RotIronChisel;
            float every = hammerTaps ? HammerEvery : shovel ? ShovelEvery : knife ? KnifeEvery : ChopEvery, land = hammerTaps ? HammerLand : shovel ? ShovelLand : knife ? KnifeLand : ChopLand, seconds = shovel ? ShovelSeconds : knife ? KnifeSeconds : pick ? PickSeconds : ChopSeconds;
            if (HeldKind == ItemKind.ScrapAxe || HeldKind == ItemKind.ScrapShovel) seconds *= ScrapToolSeconds;   // (iron: quicker - 2026-11-12)
            var aimed = hasTarget ? world.GetBlockType(targetCell) : null;
            // the knife at full-grown rope grass: a click pulls its fiber at once
            if (knife && aimed != null && aimed.id == "rope_grass")
            {
                // (held down: cut at for KnifeMinSeconds, then a pull of its fiber - 23:12)
                if (!mouse.leftButton.isPressed) { ResetBreak(); chopLandAt = -1f; return; }
                if (targetCell != chopCell) { ResetBreak(); chopCell = targetCell; chopLandAt = -1f; }
                if (chopLandAt < 0f && Time.time >= nextChopTime)
                {
                    swingTime = Time.time; CutAt = Time.time;
                    chopLandAt = Time.time + land;
                    nextChopTime = Time.time + every;
                }
                if (chopLandAt >= 0f && Time.time >= chopLandAt)
                {
                    chopLandAt = -1f;
                    ChopSound.Play((Vector3)targetCell + Vector3.one * 0.5f, 2.1f);   // (a dry snick)
                    breakProgress += every / KnifeMinSeconds;
                    wobble?.Knock(hitNormal);   // (each cut bends it away from the blade, as other plants - 2026-11-01 23:27)
                    if (breakProgress >= 0.999f)
                    {
                        ResetBreak();
                        CutRopeGrass();   // (the whole tuft at once - 23:27, user: "lets have rope craft be cut down in 1 go for the flint knife"; a pull of fiber till then)
                        inventory.WearHeld(1);
                        return;
                    }
                }
                if (breakProgress > 0f) wobble?.Show(world, targetCell, breakProgress); else wobble?.Hide();
                return;
            }
            // (what each tool works on, and how hard a block it can take, by tier since 2026-10-31 17:09 - BlockTiers: the axe wood, the knife
            //  leaves and plants, the shovel soft ground, the pick stone - the Scrap Metal Pickaxe, tier 2, no longer Old Stone or Hollowstone)
            bool wood = aimed != null && BlockTiers.CanBreak(HeldKind, aimed);   // (or soft ground, for the shovel; stone, for the pickaxe)   // (or soft ground, for the shovel)
            // Click by click (2026-11-11, user: "lets let the player swing when ever and let the use the heavy swing on blocks" - chose "hold charges, release hits"): a press draws the tool back, letting go swings it - one blow, landing
            // `land` after. Held till it's full first (HeavyFull), it's a heavy: HeavyDamage times the blow's worth of breaking and HeavyWear uses
            // off the tool. A block keeps what it's taken while it's aimed at - each blow adds to it - and lets it go ToolForget after the last.
            // At anything it can't work it's only swung at: a knock off it as the blow lands (and a note if it's too low a tier).
            // (2026-11-12 15:39, user: "Ok heavy attaks a clunky to use" - blows felt late, the charge too slow and unclear): the last blow lands first, whatever's held now; a click while it's still swinging is kept, not dropped (it was
            // lost till the blow had landed); and how long it was held is taken as it's let go - waiting on the last swing doesn't make a tap a heavy
            if (chopLandAt >= 0f && Time.time >= chopLandAt) { chopLandAt = -1f; ToolBlowLands(knife, shovel, pick, every, seconds, hammer); }
            if (toolFrom < 0f && mouse.leftButton.wasPressedThisFrame) { toolFrom = Time.time; toolHeldFor = -1f; heavyRung = false; }
            if (toolFrom >= 0f)
            {
                if (toolHeldFor < 0f && mouse.leftButton.isPressed)
                {
                    float held = Time.time - toolFrom;
                    Heavy01 = Mathf.Clamp01((held - HeavyHold) / (HeavyFull - HeavyHold)); RingWhenFull(held);
                    if (breakProgress > 0f && hasTarget && targetCell == chopCell) wobble?.Show(world, targetCell, breakProgress); else wobble?.Hide();
                    return;
                }
                if (toolHeldFor < 0f) toolHeldFor = Time.time - toolFrom;   // (let go: how long it was held)
                if (Time.time < nextChopTime || chopLandAt >= 0f) return;   // (let go before the last swing's come round: this one goes as soon as it has)
                bool heavy = toolHeldFor >= HeavyFull;
                LetGo01 = heavy ? 1f : Heavy01;
                toolFrom = -9f; Heavy01 = 0f;
                if (heavy) HeavyAt = Time.time;
                ToolLetGoAt = Time.time;
                swingTime = Time.time; if (knife) CutAt = Time.time; else if (shovel) DigAt = Time.time; else ChopAt = Time.time;   // (the axe: its chop; the knife: a slide across; the shovel: a scoop)
                chopLandAt = Time.time + land; chopHeavy = heavy;
                nextChopTime = Time.time + every * (heavy ? HeavyRecoverTimes : 1f);   // (a heavy, longer to come round - 2026-11-12 15:51)
                return;
            }
            if (breakProgress > 0f && Time.time - lastToolBlow > ToolForget) ResetBreak();
            if (breakProgress > 0f && hasTarget && targetCell == chopCell) wobble?.Show(world, targetCell, breakProgress); else wobble?.Hide();
        }
        const float ToolForget = 4f;   // (seconds a block keeps what it's taken after the last blow)
        float toolFrom = -9f, lastToolBlow = -9f, toolHeldFor = -1f;
        bool chopHeavy;
        // a tool's blow landing (see Chop): on what's aimed at now
        // (the Stone Hammer with a Rot Iron Chisel in the left hand, at Stone - 2026-11-18 21:26, user: "make have a hammer in the right and a chisel
        //  in the left break stone and give u the regular block instead of rocks": it cuts the block out whole - ChiselSlow times the pick's
        //  time - each blow wearing the hammer and the chisel; broken so, it gives the Stone itself, not its rocks - CollectBroken, chiselled)
        const float ChiselSlow = 1.5f;
        bool chiselled;
        bool Chiselling(BlockType aimed) => HoldingStoneHammer && inventory != null && inventory.LeftItem.kind == ItemKind.RotIronChisel && aimed != null && aimed.Upright.id == "stone";
        void ToolBlowLands(bool knife, bool shovel, bool pick, float every, float seconds, bool hammer = false)
        {
            var aimed = hasTarget ? world.GetBlockType(targetCell) : null;
            bool chisel = hammer && Chiselling(aimed);
            if (chisel) seconds = PickSeconds * ChiselSlow;
            bool wood = aimed != null && (chisel || BlockTiers.CanBreak(HeldKind, aimed));
            bool heavy = chopHeavy; chopHeavy = false;
            if (!wood)
            {
                // (only swung at: a knock off whatever it is)
                if (hasTarget && BlockTiers.TooWeak(HeldKind, aimed)) inventory.Note("too hard for this - it needs a " + BlockTiers.Words(BlockTiers.Tier(aimed)) + " tool");   // (the right tool, too low a tier - 2026-10-31)
                if (hasTarget && aimed != null && aimed.isSolid && !aimed.liquid && !BlockSounds.Hit((Vector3)targetCell + Vector3.one * 0.5f, aimed, 0.7f)) ClashSound.Play((Vector3)targetCell + Vector3.one * 0.5f, ClashSound.Knock);
                return;
            }
            if (targetCell != chopCell) { ResetBreak(); chopCell = targetCell; }   // (another block: it starts from nothing)
            lastToolBlow = Time.time;
            var at = (Vector3)targetCell + Vector3.one * 0.5f;
            bool soft = aimed.seeThrough;   // (leaves: a rustling swish more than a thunk)
            Forgotten.Creatures.Noise.Make(at, heavy ? ChopNoise + 3f : ChopNoise, this);
            breakProgress += (heavy ? HeavyDamage : 1f) * every / Mathf.Max(knife ? KnifeMinSeconds : 0.05f, aimed.hardness * seconds);   // (the knife: never under KnifeMinSeconds - 23:12)
            wobble?.Knock(hitNormal);   // (the blow knocks it away from the face hit, and it springs back - 2026-11-01 00:10)
            if (!knife || breakProgress >= 0.999f) inventory.WearHeld(heavy ? HeavyWear : 1);
            if (chisel) inventory.WearLeftChisel(heavy ? HeavyWear : 1);   // (the chisel takes the blow too)   // (each chop wears the tool by 1, a heavy 2 - 2026-10-26, durability; worn out, it falls apart in the hand. The knife: for each thing cut, 23:12)
            bool stillHeld = hammer ? chisel && Chiselling(aimed) : shovel ? HoldingShovel : knife ? HoldingFlintKnife : pick ? HoldingScrapPick : HoldingFlintAxe || HoldingSword;
            // (the blow that breaks it sounds as the break alone - not a hit with the break on top: 2026-10-31)
            bool breaking = stillHeld && breakProgress >= 0.999f && BlockSounds.CanBreak(aimed);
            if (!breaking && !BlockSounds.Hit(at, aimed, knife ? 0.6f : 1f)) ChopSound.Play(at, shovel ? 0.7f : knife ? 1.9f : soft ? 1.7f : 1f);   // (recorded, by material - GameSounds; the made one if there's none)   // (the shovel: a dull, low thud)
            if (!stillHeld) { ResetBreak(); return; }   // (it just did: the chopping stops)
            if (breakProgress >= 0.999f)
            {
                ResetBreak();
                if (world.Break(targetCell)) { AskBlock(targetCell, BlockRegistry.Air); if (shovel) Scoop(aimed, targetCell); else { chiselled = chisel; CollectBroken(aimed, targetCell); chiselled = false; } Forgotten.Creatures.Noise.Make(at, breakNoise, this); BlockSounds.Break(at, aimed); }
                DropUnsupportedTorches();
                UpdateTarget();
            }
        }

        readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Vector3Int, byte>> fellFires = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<Vector3Int, byte>>();
        // torches on a block that's gone fall off - and drop there, with the block
        void DropUnsupportedTorches()
        {
            fellTorches.Clear();
            torches.RemoveUnsupported(world, fellTorches);
            foreach (var k in fellTorches) DropTorch(k, targetCell);
            // (and campfires on it fall apart: a never-lit one drops as a Campfire - 2026-10-28)
            fellFires.Clear();
            campfires.RemoveUnsupported(world, fellFires);
            foreach (var c in fellFires) { var cf = ItemStack.Of(ItemKind.Campfire, 1); cf.uses = c.Value; DroppedItems.Pop(cf, c.Key); }   // (of its own sticks - 18:39)
            stakes.RemoveUnsupported(world);   // (and stakes fall over where they stood - 2026-10-29)
            crucibles.RemoveUnsupported(world);   // (and crucibles, what's in them still in them - 2026-11-08 20:30)
        }

        // the test pickaxe's blow, landing (see HoldingPickaxe in the breaking code): the block it was swung at breaks, or knocks if it won't
        const float PickaxeLand = 0.22f;   // (= PlayerModel.PunchHit)
        float pickaxeLandAt = -1f;
        Vector3Int pickaxeCell;
        void PickaxeLands()
        {
            var broken = world.GetBlockType(pickaxeCell);
            if (broken == null) return;
            var at = (Vector3)pickaxeCell + Vector3.one * 0.5f;
            // (clay: only the shovel digs it - the pickaxe only knocks at it, 2026-10-27, user chose "shovel only")
            if (broken.id == "clay" || broken.Upright.id == "clay_slab" || broken.Upright.id == "clay_stairs") { if (!BlockSounds.Hit(at, broken)) ClashSound.Play(at, ClashSound.Knock); return; }
            if (world.Break(pickaxeCell)) { AskBlock(pickaxeCell, BlockRegistry.Air); CollectBroken(broken, pickaxeCell); Forgotten.Creatures.Noise.Make(at, breakNoise, this); BlockSounds.Break(at, broken); }
            else BlockSounds.Hit(at, broken);   // (it won't break: a blow off it)
            DropUnsupportedTorches();
            UpdateTarget();
        }

        void ResetBreak()
        {
            breakProgress = 0f;
            wobble?.Hide();
        }

        // ---------- placing ----------

        void SpawnSlime()
        {
            if (!SlimeSpot(out var best)) { inventory.Note("no room for it there"); return; }
            Forgotten.Creatures.PaleSlime.Spawn(best, Random.Range(1, 1 << 30));
            Forgotten.Creatures.Noise.Make(best + Vector3.up, 3f, this);   // (a wet plop)
            inventory.UseHeld();
            swingTime = Time.time;
        }

        // where a pale slime would come out, put down on the block aimed at (its foot), if anywhere
        bool SlimeSpot(out Vector3 best)
        {
            Vector3 you = transform.position;
            best = default; bool found = false, bestHasYou = true;
            // (each way its 2x2 footprint could sit over that block; the one not on top of you first)
            for (int ox = 0; ox < 2; ox++)
                for (int oz = 0; oz < 2; oz++)
                {
                    var foot = new Vector3(placeCell.x + ox, placeCell.y, placeCell.z + oz);
                    if (!Forgotten.Creatures.PaleSlime.RoomAt(world, foot)) continue;
                    bool hasYou = Mathf.Abs(you.x - foot.x) < 1.3f && Mathf.Abs(you.z - foot.z) < 1.3f && you.y > foot.y - 1.5f && you.y < foot.y + 2f;
                    if (!found || (bestHasYou && !hasYou)) { best = foot; found = true; bestHasYou = hasYou; }
                }
            return found;
        }

        // Picking up what's lying where you aim: it's just bent down for, not broken. A stick gives a stick of the size it lies as.
        // A crafting table taken up with a right click (2026-10-29 00:57): he reaches out and takes it, and it goes into your pack as the
        // table it is (each wood its own); what was left on its grid falls where it stood (TableStore.Spill), as when it's broken. Only
        // what doesn't fit (a full pack) drops there. In creative it's just gone.
        void PickUpTable(BlockType t)
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            var cell = targetCell;
            if (world.Break(cell))
            {
                AskBlock(cell, BlockRegistry.Air);
                if (BoxStore.IsBox(t)) BoxStore.Spill(cell); else if (FurnaceStore.IsFurnace(t)) FurnaceStore.Spill(cell); else TableStore.Spill(cell);   // (a furnace's fuel, work and out too - 2026-11-09)   // (a Crude Box: what was in it into a bag where it stood)
                // (creative too, 2026-11-01)
                {
                    var got = ItemStack.OfBlock(t.Upright, 1);
                    int left = inventory != null ? inventory.Add(got) : got.count;
                    if (left > 0) DroppedItems.Pop(got.With(left), cell);
                }
                swingTime = Time.time;
            }
            UpdateTarget();
        }

        // a crate lifted full (2026-11-08 22:45): the box block into the pack, what was in it inside it (BoxStore.Lift - nothing spills), or set
        // down where it stood if there's no room; both arms lift it to the chest (LiftAt - PlayerModel.Lift)
        void LiftFullBox(Vector3Int cell)
        {
            var t = world.GetBlockType(cell);
            if (t == null || !BoxStore.IsBox(t)) return;
            if (inventory.AtBoxCell(cell)) return;
            ResetBreak();
            var inside = BoxStore.Lift(cell);
            if (world.Break(cell))
            {
                AskBlock(cell, BlockRegistry.Air);
                var got = ItemStack.OfBlock(t.Upright, 1);
                got.inside = inside;
                int left = inventory != null ? inventory.Add(got) : got.count;
                if (left > 0) DroppedItems.Pop(got, cell);
                LiftAt = Time.time;
                swingTime = Time.time;
            }
            else if (inside != null) { var back = ItemStack.OfBlock(t.Upright, 1); back.inside = inside; BoxStore.SetDown(cell, back); }
            UpdateTarget();
        }

        // An unlit campfire taken up with an empty hand, once the hold is done (2026-10-29 02:29): one never lit comes back as a Campfire of
        // the same sticks, into the pack (dropped there if there's no room); one that has burnt is scattered. Either way, what was in its menu
        // falls there (Campfires.Remove)
        void PickUpFire(Vector3Int cell)
        {
            var fire = campfires.At(cell);
            if (fire == null || fire.lit) return;
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            if (campfires.Remove(cell, out bool fresh, out byte madeOf))
            {
                if (!fresh) inventory.Note("the campfire scattered");
                else   // (creative too, 2026-11-01)
                {
                    var cf = ItemStack.Of(ItemKind.Campfire, 1); cf.uses = madeOf;
                    if (inventory.Add(cf) > 0) DroppedItems.Pop(cf, cell);
                }
            }
            swingTime = Time.time;
            UpdateTarget();
        }

        // a sheep shorn (2026-11-05, user: "lets give the sheep wool stages"): its wool tossed out beside it, the knife worn by 1
        void ShearSheep()
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            var at = aimAnimal != null ? aimAnimal.transform.position : transform.position;
            if (aimAnimal != null && aimAnimal.Shear())
            {
                inventory.WearHeld(1);
                ChopSound.Play(at + Vector3.up * 0.5f, 1.3f);
                inventory.Note("you shear it - its wool will grow back");
            }
            swingTime = Time.time;
        }

        // a body butchered (2026-10-29): what it gives tossed out beside it, the knife worn by 1
        void ButcherBody()
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            var at = aimBody != null ? aimBody.transform.position : transform.position;
            if (aimBody != null && aimBody.Butcher(Mathf.Max(0, BlockTiers.ToolTier(inventory.Held))))   // (the knife's tier: how many legs a spider gives - 2026-11-07 21:37)
            {
                inventory.WearHeld(1);
                ChopSound.Play(at + Vector3.up * 0.3f, 0.8f);
                inventory.Note("you butcher it - meat, and bones");
            }
            aimBody = null;
            swingTime = Time.time;
        }

        // a placed crucible picked up (2026-11-08 20:30): into your pack whole, what's in it still in it - or set down by you if there's no room
        void PickUpCrucible(Vector3Int cell)
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            if (inventory.AtCrucibleCell(cell)) return;
            // too hot to take out bare-handed (2026-11-22 20:08, user: "Lets burn the player if they try to take it out when it to hot"): it burns
            // you and stays in its mold - unless Wooden Tongs in your left hand take it, wearing 1 for it
            if (crucibles.CastTooHot(cell))
            {
                if (!inventory.LeftItem.IsEmpty && WoodenTongs.Is(inventory.LeftItem.kind)) inventory.WearLeft(1);
                else
                {
                    var burnt = PlayerStats.Instance;
                    if (burnt != null && !PlayerStats.Dead) burnt.Hurt(2f);
                    inventory.Note("it's too hot to take out bare-handed - it burns you; let it cool, or take it with Wooden Tongs in your left hand");
                    swingTime = Time.time;
                    return;
                }
            }
            if (crucibles.TakeCast(cell, out var first))   // (a cast mold: what's cast in it first, the mold left there for the next - 2026-11-22 20:02)
            {
                if (!first.IsEmpty && inventory.Add(first) > 0) DroppedItems.Pop(first, cell);
                swingTime = Time.time;
                UpdateTarget();
                return;
            }
            if (crucibles.Remove(cell, out var cr) && inventory.Add(cr) > 0) DroppedItems.Pop(cr, cell);
            if (!Crucibles.LastCast.IsEmpty) { var cast = Crucibles.LastCast; Crucibles.LastCast = default; if (inventory.Add(cast) > 0) DroppedItems.Pop(cast, cell); }   // (a cast mold's casting with it - 22:26)
            swingTime = Time.time;
            UpdateTarget();
        }

        // a stake pulled up (2026-10-29): the sharpened stick into your pack (in creative it just goes), or by the hole if there's no room
        void PickUpStake(Vector3Int cell)
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            if (stakes.Remove(cell, out var stick) && inventory.Add(stick) > 0) DroppedItems.Pop(stick, cell);
            swingTime = Time.time;
            UpdateTarget();
        }

        void PickUpLying()
        {
            var bit = world.GetBlockType(targetCell);
            if (bit == null || bit.lying == LyingShape.None) return;
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;   // (he reaches out and grabs it - was a punch, 2026-10-25, user: "use the reach out and grab animation")
            if (world.Break(targetCell))
            {
                AskBlock(targetCell, BlockRegistry.Air);
                // (creative too, 2026-11-01)
                {
                    // straight into the pack (2026-10-26, user: "picking up flints, sticks and rocks gives you the corresponding
                    // item" - it used to pop out onto the ground to be walked over): the rock or flint of its size, or a stick
                    // of the size it lay as. Only what doesn't fit (a full pack) drops where it lay.
                    var got = bit.lying == LyingShape.Stick ? StickFrom(targetCell, bit.id == "birch_fallen_stick") : ItemStack.OfBlock(bit, 1);
                    int left = inventory != null ? inventory.Add(got) : got.count;
                    if (left > 0) DroppedItems.Pop(got.With(left), targetCell);
                }
            }
            UpdateTarget();
        }

        // Taking a torch down where you aim: he reaches out and grabs it, and it goes into your pack as it was - lit (it goes
        // out if it ends up in the pack rather than the hotbar, as any lit torch does), put out or unlit. Only what doesn't fit
        // (a full pack) drops where it was. In creative it's just gone, as everything taken is. (A left click still knocks it down.)
        void PickUpTorch()
        {
            ResetBreak();
            GrabAt = Time.time; GrabReached = false; GrabTarget = AimPoint; HasGrabTarget = true;
            torches.TryGetTorch(torchCell, out _, out _, out var tn);
            byte was = torches.KindAt(torchCell);
            int wasHandle = torches.HandleAt(torchCell);   // (its stick - 2026-10-30 03:28)
            float wasBurnt = torches.BurntAt(torchCell);
            bool wasOut = torches.OnceOutAt(torchCell), wasTomorrow = torches.TomorrowAt(torchCell);   // (lit in the grace - Torches.Tomorrow)   // (put out before - Torches.OnceOut, 2026-11-04)
            if (torches.Remove(torchCell))
            {
                AskTorch(torchCell, tn, TorchChange.Removed);
                if (was != TorchChange.Removed)   // (creative too, 2026-11-01)
                {
                    var got = ItemStack.Of(ItemStack.TorchItem(was), 1);
                    got.uses = (byte)(Durability.HandleUses(wasHandle) | (wasOut && was == TorchChange.Lit ? Torches.OnceOut : 0) | (wasTomorrow ? Torches.Tomorrow : 0));
                    got.wear = (ushort)Mathf.RoundToInt(wasBurnt);   // (how long it's burnt - 2026-11-03 20:32)
                    int left = inventory != null ? inventory.Add(got) : got.count;
                    if (left > 0) DroppedItems.Pop(got.With(left), torchCell);
                }
            }
            UpdateTarget();
        }

        void HandlePlacing(Mouse mouse)
        {
            if (Combat.Instance != null && Combat.Instance.Guarding) { CancelPick(); return; }   // (Right Mouse is the guard - 2026-11-11)
            // in the ready stance the mouse is fighting's alone (2026-10-26, user: "ready stance is its own thing so it's dominant
            // when it's on"): no opening boxes, picking up or putting down
            if (Combat.Instance != null && Combat.Instance.Ready) return;
            // creative's test pickaxe moves blocks (BlockMover, 2026-11-07, user: "Smooth block gliding ... for later contraptions"; chose a
            // creative test tool): right-click glides the block you aim at one cell away from you, along the way you look most (up and down
            // too), pushing the row in front of it; with Left Shift held it's pulled one toward you instead
            if (HoldingPickaxe && Inventory.Endless && hasTarget && !aimTorch && !aimFire && cam != null && mouse.rightButton.wasPressedThisFrame)
            {
                Vector3 f = cam.transform.forward;
                float ax = Mathf.Abs(f.x), ay = Mathf.Abs(f.y), az = Mathf.Abs(f.z);
                Vector3Int dir = ay >= ax && ay >= az ? new Vector3Int(0, f.y > 0f ? 1 : -1, 0)
                               : ax >= az ? new Vector3Int(f.x > 0f ? 1 : -1, 0, 0) : new Vector3Int(0, 0, f.z > 0f ? 1 : -1);
                var shiftKb = Keyboard.current;
                if (shiftKb != null && shiftKb.leftShiftKey.isPressed) dir = -dir;
                if (!BlockMover.TryMove(world, targetCell, dir, 1, out string why) && inventory != null && why != null) inventory.Note(why);
                return;
            }
            // right-click on your body where you fell: its box opens (PlayerRemains) - nothing else this click
            if (mouse.rightButton.wasPressedThisFrame && cam != null && PlayerRemains.TryOpen(cam.transform.position, cam.transform.forward)) return;
            // right-click on a crafting table: picked up whole, into your pack (2026-10-29 00:57, user: "...so we can pick it up with the
            // right"; it opened the table till then - a left click does that now, HandleBreaking) - nothing else this click
            // (held for a moment, the reach playing out, as rocks and sticks are - 2026-10-29 02:29, user: "lets have picking up thing default
            // always take a second for the animation to play out like it does with sticks and rock"; it came up at the click from 00:57)
            // a placed crucible (2026-11-08 20:30): the right held picks it up whole, what's in it still in it - with an empty hand
            // a pour stops when the right's let go, the crucible leaves the hand, or the aim leaves the mold (2026-11-21 23:52)
            if (Pouring && (!mouse.rightButton.isPressed || HeldKind != ItemKind.ClayCrucible || !aimCru || cruCell != pourCell || inventory == null))
                StopPour("poured some - pour again to fill it the rest of the way, or let it cool and take it up");
            if (aimCru && aimRat == null && aimAnimal == null && aimBody == null && inventory != null && !Combat.OwnsRight(this))
            {
                // a fired mold set down beside the molds aimed at, on a free quarter of their block (2026-11-17 17:17, user: "lets make the ingot mold
                // take up 1/4 of a block so 4 could be put down in 1"; Crucibles.PlaceMold)
                // poured (2026-11-17 22:26, user: "...melt the metel in it and can then be pord in to mold"; chose: held with tongs in the left hand,
                // right-click the mold): molten metal from the crucible in hand into the fired mold aimed at (Crucibles.Pour)
                // (held, not clicked, since 2026-11-21 23:52: it pours while the right is held - Crucibles.PourSome - a little at a time)
                if (HeldKind == ItemKind.ClayCrucible && crucibles.AimedIsMold(cruCell) && (Pouring || (Crucibles.Molten(inventory.Held) && mouse.rightButton.wasPressedThisFrame)))
                {
                    var cru = inventory.Held;
                    pourFrame = Time.frameCount;
                    if (!Pouring)
                    {
                        var lt = inventory.LeftItem;
                        if (lt.IsEmpty || !WoodenTongs.Is(lt.kind)) { inventory.Note("you'll need Wooden Tongs in your left hand to pour it"); return; }
                        if (!crucibles.PourSome(cruCell, ref cru, 0, out string why0, out _)) { inventory.SetHeld(cru); if (why0 != null) inventory.Note(why0); return; }
                        Pouring = true; pourCell = cruCell; pourAcc = 0f; swingTime = Time.time; PourAt = Time.time;
                        return;
                    }
                    if (Time.time - PourAt < PourDelay) return;   // (tipping it out over the mold)
                    pourAcc += Crucibles.PourRate * Time.deltaTime;
                    int u = Mathf.FloorToInt(pourAcc);
                    if (u <= 0) return;
                    pourAcc -= u;
                    bool ok = crucibles.PourSome(cruCell, ref cru, u, out string why, out bool full);
                    inventory.SetHeld(cru);
                    if (full) { StopPour("the mold's full - let it cool, then take the mold up"); UpdateTarget(); }
                    else if (!ok) StopPour(why);
                    else if (!Crucibles.Molten(cru)) { StopPour("the crucible's empty - the mold's part filled; pour more in to finish it"); UpdateTarget(); }
                    return;
                }
                if (Crucibles.CanSetDown(HeldKind) && crucibles.IsMold(cruCell) && mouse.rightButton.wasPressedThisFrame)   // (a crucible beside them too - 22:26)
                {
                    if (tossPending) return;   // (one in the air: wait for it to land)
                    if (TossesMold(inventory.Held)) { if (!StartMoldToss(cruCell, cruHit)) inventory.Note("there's no room for it there"); return; }   // (tossed into place - 18:40)
                    if (crucibles.PlaceMold(cruCell, inventory.Held, MoldTurnNow, cruHit))
                    {
                        swingTime = Time.time;
                        NotePlaced(cruHit, false);
                        inventory.UseHeld();
                        UpdateTarget();
                    }
                    else inventory.Note("there's no room for it there");
                    return;
                }
                if (HeldKind == ItemKind.Empty) HoldPick(mouse, cruCell, 10, TapCrucible);
                return;
            }
            if (hasTarget && !aimTorch && !aimFire && !aimCru && aimRat == null && aimAnimal == null && aimBody == null && inventory != null)
            {
                var tt = world.GetBlockType(targetCell);
                // a crude door: right-clicked, it swings open - or shut - whatever's in hand (2026-11-27, user: "Lets make doors")
                if (tt != null && tt.door) { if (mouse.rightButton.wasPressedThisFrame) ToggleDoor(targetCell, tt); return; }
                if (tt != null && (tt.table || tt.anvil)) { if (HeldKind == ItemKind.Empty) HoldPick(mouse, targetCell, 3, TapTable); return; }
                // a Crude Box: the right held picks it up whole, as a table, what was in it falling into a bag where it stood (it opens with the
                // left click since 2026-11-08 02:42 - right-clicked, and broken with the left held, till then)
                if (BoxStore.IsBox(tt))
                {
                    // a crate with things in it (2026-11-08 22:45, user: "Lets make it so u can pick up crates when full but needs both hands empty and we
                    // will do a special animation for it"): lifted whole, what's in it still in it - with both hands empty, held a little longer, both
                    // arms round it (PlayerModel.Lift). An empty one comes up as ever, in one hand
                    if (BoxStore.HasItems(targetCell))
                    {
                        bool bothEmpty = HeldKind == ItemKind.Empty && inventory.LeftItem.IsEmpty;
                        if (bothEmpty) HoldPick(mouse, targetCell, 11, TapBox);
                        return;   // (not both empty: a left click just opens it - HandleBreaking)
                    }
                    if (HeldKind == ItemKind.Empty) HoldPick(mouse, targetCell, 3, TapBox);
                    return;
                }
                // a Crude Furnace: the same - its three places over the pack (2026-11-07)
                if (FurnaceStore.IsFurnace(tt)) { if (HeldKind == ItemKind.Empty) HoldPick(mouse, targetCell, 3, TapFurnace); return; }   // (picked up with the right held, as a table - opened with the left since 2026-11-09 01:08)
            }
            // a skewer (2026-10-30 00:47): right-clicked anywhere but at a campfire, the meat slides off it into your pack - Skewer
            if (Skewer.Loaded(inventory.Held) && !aimFire && !Combat.OwnsRight(this))
            {
                CancelPick();
                if (mouse.rightButton.wasPressedThisFrame) TakeOffSkewer();
                return;
            }
            // eating (2026-10-28): right-click with meat or an egg in hand - one is eaten, filling your hunger (BeastItems.Food);
            // raw meat or a raw egg held to a campfire is cooked instead (below)
            if (BeastItems.IsFoodKind(HeldKind) && BeastItems.IsFood(inventory.Held) && !(aimFire && BeastItems.Cooks(inventory.Held)) && !Combat.OwnsRight(this))
            {
                CancelPick();
                HoldEat(mouse);   // (2026-10-31 03:08: held, Minecraft's way - it was one bite a click)
                return;
            }
            // aiming at rocks, a flint or a stick lying on the ground: holding Right Mouse on it for PickHoldSeconds (0.5) picks it up,
            // with an empty hand only (2026-10-26) - before putting a block or a torch down in its spot, or a blade's guard
            // (Combat.OwnsRight leaves it to us)
            // a living sheep with wool (2026-11-05): Right Mouse held on it with a flint knife for ShearSeconds shears it
            if (AimingAtShearable && !Combat.OwnsRight(this))
            {
                if (aimDist <= LyingReach + 1f) HoldPick(mouse, Vector3Int.FloorToInt(aimAnimal.transform.position), 9);
                return;
            }
            // a dead farm animal (2026-10-29 17:59, user chose "Butcher the body"): Right Mouse held on it with a flint knife for ButcherSeconds
            // cuts it up - its meat, its hide or wool or feathers, and its bones tossed out beside it, the body gone, the knife worn by 1
            if (aimBody != null && !Combat.OwnsRight(this))
            {
                if (HoldingFlintKnife) { if (aimDist <= LyingReach + 0.5f) HoldPick(mouse, Vector3Int.FloorToInt(aimBody.transform.position), 6); }
                else if (mouse.rightButton.wasPressedThisFrame) inventory.Note("you need a flint knife to butcher it");
                return;
            }
            // a stake (2026-10-29): with an empty hand, held for a moment, it's pulled up - the stick back into your pack, still sharp
            if (aimStake && !Combat.OwnsRight(this))
            {
                if (HeldKind == ItemKind.Empty) HoldPick(mouse, stakeCell, 5, TapStake);
                return;
            }
            if (AimingAtLying && !Combat.OwnsRight(this))   // (not while a guard or a blow is under way)
            {
                if (aimDist > LyingReach) return;   // (too far to reach down for it - 02:35; the hold lets go)
                if (!HandFullForPickup(mouse)) HoldPick(mouse, targetCell, 0);
                return;
            }
            // a campfire (2026-10-28 16:28, user: "Lets make a camp fire"): right-click it with a Burning Plank or a lit torch and it
            // catches (if it has fuel); lit, an unlit or put-out torch or a put-out Burning Plank held to it catches; a stick fed to it
            // adds to its fuel (one used)
            if (LeftLights && !RightLights && mouse.rightButton.wasPressedThisFrame && !Combat.OwnsRight(this) && TryLightWithLeft()) return;
            if (aimFire && !Combat.OwnsRight(this))
            {
                var fire = campfires.At(fireCell);
                if (fire == null) return;
                // an unlit one, with an empty hand: held for a moment (the reach playing out) and it's picked up - or, if it has burnt,
                // scattered (2026-10-29 02:29: as rocks and sticks are; it went at the click before) - PickUpFire
                if (!fire.lit && HeldKind == ItemKind.Empty) { HoldPick(mouse, fireCell, 4, TapFire); return; }
                // a skewer of raw meat held over the flames (2026-10-30 00:47 - Skewer): Right Mouse held for Skewer.CookSeconds and it cooks
                if (Skewer.Loaded(inventory.Held))
                {
                    if (fire.lit && Skewer.CanRoast(inventory.Held)) { HoldPick(mouse, fireCell, 7); return; }
                    if (mouse.rightButton.wasPressedThisFrame) inventory.Note(!fire.lit ? "light the fire first, then hold the meat over it" : "the meat on the stick is burnt black - right-click away from the fire to slide it off");
                    return;
                }
                if (!mouse.rightButton.wasPressedThisFrame) return;
                Vector3 fireAt = (Vector3)fireCell + new Vector3(0.5f, 0.35f, 0.5f);
                var hk = HeldKind;
                // a Spit Roaster or Smoker Stick held to it (2026-11-02 19:20 - CampfireRigs): set over it, one used - one at a time
                if (CampfireRigs.Is(hk))
                {
                    if (fire.rig != CampfireRigs.None) inventory.Note("it has a " + CampfireRigs.Name(fire.rig) + " on it - take that off in its screen first");
                    else if (campfires.SetRig(fireCell, CampfireRigs.RigOf(hk), inventory.Held.uses)) { swingTime = Time.time; inventory.UseHeld(); inventory.Note("the " + CampfireRigs.Name(hk) + " is over the fire - open it (left click) to hang meat on it"); }
                    return;
                }
                // (a stick held to it no longer feeds it - 2026-10-29 02:16, user: "lets take away feeding the fire from outside": what it
                // burns goes in its menu, a left click)
                if (!fire.lit && (hk == ItemKind.BurningPlank || hk == ItemKind.Torch))
                {
                    if (fire.burnt) inventory.Note("it has burnt down to ash - it won't light again");   // (2026-10-29 02:49)
                    else if (campfires.Kindle(fireCell)) { swingTime = Time.time; NoteLit(fireAt); ChopSound.Play(fireAt, 0.5f); }
                    else inventory.Note("it has nothing to burn - put something in it (left click)");
                }
                else if (fire.lit && (hk == ItemKind.UnlitTorch || hk == ItemKind.PutOutTorch))
                {
                    if (inventory.LightHeldAnyTorch()) { swingTime = Time.time; NoteLit(fireAt); ChopSound.Play(fireAt, 0.5f); }
                }
                else if (fire.lit && hk == ItemKind.PutOutPlank)
                {
                    if (inventory.RelightHeldPlank()) { swingTime = Time.time; NoteLit(fireAt); ChopSound.Play(fireAt, 0.5f); }
                }
                else if (fire.lit && SharpStick.Is(inventory.Held))
                {
                    // a sharpened stick with nothing on it, held to the flames (2026-10-30 00:58: it cooked a piece of raw meat from your pack at
                    // once from 2026-10-29 17:27 - now the meat goes onto a sharpened medium stick on the grid first, and is held over the fire - Skewer)
                    inventory.Note(Skewer.IsStickKind(HeldKind) ? "put a piece of raw meat on it first - the stick and the meat together on the making grid" : "only a sharpened medium stick makes a skewer");
                }
                else if (fire.lit && BeastItems.Cooks(inventory.Held))
                {
                    // raw meat (or a raw egg) held to the flames (2026-10-28): cooked, one at a time - into your pack, or dropped by the
                    // fire if there's no room
                    bool cookingEgg = hk == ItemKind.Egg, renderingFat = hk == ItemKind.Fat;
                    var cookedMeat = BeastItems.Cooked(inventory.Held);
                    inventory.UseHeld();
                    if (inventory.Add(cookedMeat) > 0) DroppedItems.Pop(cookedMeat, fireCell + Vector3Int.up);
                    swingTime = Time.time; ChopSound.Play(fireAt, 1.4f);
                    int dn = BeastItems.Doneness(cookedMeat);   // (cooked on: well done, then burnt - 2026-10-30 01:22)
                    inventory.Note(cookingEgg ? "the egg cracks and sizzles - cooked" : renderingFat ? "the fat spits and runs, and sets - tallow" : hk == ItemKind.CookedMeat ? (dn == 2 ? "the meat chars black in the flames - burnt" : "the meat darkens and dries - well done") : "the meat spits and sizzles - cooked");
                }
                else if (!fire.lit && fire.burnt) inventory.Note("it has burnt down to ash - it won't light again");
                else if (!fire.lit) inventory.Note(fire.fuel > 0f ? "light it with a burning plank or a lit torch" : "it has burnt out - put something to burn in it (left click)");
                return;
            }
            // a sharpened stick is no longer planted as a stake (2026-10-29 17:27 to 2026-10-30 03:22, user: "get rid of the ablity to place sharpened
            // sticks"): right-click does nothing with one here - stakes already standing in a world stay, and can still be pulled up or knocked over
            if (SharpStick.Is(inventory.Held) && !aimTorch && !Combat.OwnsRight(this)) return;
            // a tree seed planted (2026-10-30, user: "Lets add tree seeds"; chose: planted, it grows into a tree): right-click the top of grass
            // or dirt and it goes into the ground there - a seedling, which grows on (BlockWorld's "Tree seeds growing up")
            if (TreeSeeds.Is(HeldKind) && !Combat.OwnsRight(this))
            {
                if (!mouse.rightButton.wasPressedThisFrame || !hasTarget) return;
                var groundType = world.GetBlockType(placeCell - Vector3Int.up);
                bool earth = groundType != null && (groundType.id == "grass" || groundType.id == "snow_grass" || groundType.id == "dirt");   // (snowy grass too - 2026-11-05)
                if (!canPlace || placeNormal != Vector3Int.up || world.IsLiquid(placeCell) || !earth) { inventory.Note("plant it in the ground: on top of grass or dirt"); return; }
                ushort seedling = world.SaplingId(TreeSeeds.IsBirch(HeldKind), 0);
                if (seedling == BlockRegistry.Air) { inventory.Note("nothing grows from it here yet"); return; }
                if (world.HasBlock(placeCell))
                {
                    var there = world.GetBlockType(placeCell);
                    if (there == null || !there.replaceable || there.lying != LyingShape.None) { inventory.Note("there's something in the way"); return; }
                }
                // tossed onto the earth, planted as it lands (2026-11-26 21:04)
                if (tossPending) return;
                var seedCell = placeCell;
                StartThingToss((Vector3)seedCell + new Vector3(0.5f, 0f, 0.5f), true, () =>
                {
                    var g = world.GetBlockType(seedCell - Vector3Int.up);
                    if (g == null || !(g.id == "grass" || g.id == "snow_grass" || g.id == "dirt") || world.IsLiquid(seedCell)) return false;
                    if (world.HasBlock(seedCell)) { var th = world.GetBlockType(seedCell); if (th == null || !th.replaceable || th.lying != LyingShape.None) return false; }
                    world.SetBlock(seedCell, seedling);
                    AskBlock(seedCell, seedling);
                    inventory.UseHeld();
                    inventory.Note("you push the seed into the earth");
                    return true;
                }, true);
                return;
            }
            // a fired Clay Crucible set down (2026-11-08 20:30, user: "Lets have it so u can place them on the ground"): right-click the top of a
            // block, into the space over it - what's in it (carried in it) in its 3 x 3
            // (a fired Clay Ingot Mold the same - 2026-11-11 01:49, user: "lets make clay molds for ingots"; Crucibles keeps it, with no page)
            if (Crucibles.CanSetDown(HeldKind) && !Combat.OwnsRight(this))   // (unfired ones too - 2026-11-17 18:44)
            {
                if (!mouse.rightButton.wasPressedThisFrame || !hasTarget) return;
                // (a mold can go in a block with molds in it already, on its free quarters - 2026-11-17 17:17)
                bool moldHere = crucibles.IsMold(placeCell);   // (a crucible on a free quarter too - 22:26)
                if ((!canPlace && !moldHere) || placeNormal != Vector3Int.up || world.IsLiquid(placeCell) || !world.IsSolid(placeCell - Vector3Int.up)) { inventory.Note("set it on top of a block"); return; }
                if (tossPending) return;   // (one in the air: wait for it to land)
                if (TossesMold(inventory.Held))
                {
                    // tossed into place from under the arm - set down as it lands (FinishToss - 18:40)
                    if (!crucibles.MoldSpot(placeCell, inventory.Held, MoldTurnNow, blockHit, out _)) { inventory.Note("there's no room for it there"); return; }
                    if (!moldHere && world.HasBlock(placeCell)) world.SetBlock(placeCell, BlockRegistry.Air);   // (clear standing grass)
                    StartMoldToss(placeCell, blockHit);
                    return;
                }
                if (!moldHere && world.HasBlock(placeCell)) world.SetBlock(placeCell, BlockRegistry.Air);   // (clear standing grass)
                bool put = crucibles.PlaceMold(placeCell, inventory.Held, MoldTurnNow, blockHit);   // (on the quarter aimed at, turned as R turned it; a crucible too since 22:26)
                if (put)
                {
                    swingTime = Time.time;
                    NotePlaced((Vector3)placeCell + new Vector3(0.5f, 0.15f, 0.5f), false);
                    inventory.UseHeld();
                    UpdateTarget();
                }
                else inventory.Note("there's no room for it there");
                return;
            }
            // a campfire put down (2026-10-28): right-click the top of a block, into the space over it
            if (HeldKind == ItemKind.Campfire && !Combat.OwnsRight(this))
            {
                if (!mouse.rightButton.wasPressedThisFrame || !hasTarget) return;
                if (!canPlace || placeNormal != Vector3Int.up || world.IsLiquid(placeCell) || !world.IsSolid(placeCell - Vector3Int.up)) { inventory.Note("put it on top of a block"); return; }
                // tossed onto the block's top, built there as it lands (2026-11-26 21:04)
                if (tossPending) return;
                var fireCell = placeCell;
                StartThingToss((Vector3)fireCell + new Vector3(0.5f, 0f, 0.5f), true, () =>
                {
                    if (!world.IsSolid(fireCell - Vector3Int.up) || world.IsLiquid(fireCell) || OverlapsBody(fireCell) || !world.CanReplace(fireCell) || torches.Has(fireCell) || campfires.Has(fireCell) || stakes.Has(fireCell) || crucibles.Has(fireCell)) return false;
                    if (world.HasBlock(fireCell)) world.SetBlock(fireCell, BlockRegistry.Air);   // (clear standing grass)
                    if (!campfires.Place(fireCell, inventory.Held.uses)) return false;   // (built of the sticks it was made of - 2026-10-28 18:39)
                    inventory.UseHeld();
                    return true;
                }, true);
                return;
            }
            // the Burning Plank (2026-10-27 23:56, user: "lets make burning plank" - a fire source to light torches): right-click a
            // placed torch that isn't lit and it catches; or, aimed at no torch, the unlit (or put-out) torch in your left hand catches.
            // Each torch lit burns the plank down by 1 (it lasts 5)
            if (HeldKind == ItemKind.BurningPlank && !Combat.OwnsRight(this))
            {
                if (!mouse.rightButton.wasPressedThisFrame) return;
                if (aimTorch && !torches.IsLit(torchCell))
                {
                    torches.TryGetTorch(torchCell, out _, out _, out var ptn);
                    if (torches.SetLit(torchCell, true))
                    {
                        swingTime = Time.time;
                        NoteLit(TorchHead(torchCell));
                        AskTorch(torchCell, ptn, (byte)(TorchChange.Lit | Torches.HandleBits(torches.HandleAt(torchCell))));
                        ChopSound.Play(TorchHead(torchCell), 0.5f);   // (a low whump as it catches)
                        // (no wear for lighting it since 2026-10-28 01:04 - it burns down over time while lit: Inventory.BurnLitPlanks)
                    }
                }
                else if (!aimTorch && inventory.LightLeftTorch())
                {
                    swingTime = Time.time;
                    // (no animation for it: 01:31, user: "get rid of lighting torch in his left hand" - NoteLitLeft is no longer called; the torch just catches)
                    ChopSound.Play(transform.position + Vector3.up * 1.2f, 0.5f);
                }
                else if (!aimTorch) inventory.Note("hold it to a torch to light it");
                return;
            }
            // the Burning Plank put out (2026-10-28 00:28, user: "lets make them 2 separate versions lit and put out if a lit one is put in
            // invintory it goes out like a torch"): right-click a lit torch (placed, or in your left hand) or lava and it catches again
            if (HeldKind == ItemKind.PutOutPlank && !Combat.OwnsRight(this))
            {
                if (!mouse.rightButton.wasPressedThisFrame) return;
                Vector3 at;
                bool fire = aimTorch && torches.IsLit(torchCell);
                if (fire) at = TorchHead(torchCell);
                else if (inventory.LeftTorchLit) { fire = true; at = transform.position + Vector3.up * 1.2f; }
                else fire = LavaInReach(out at);
                if (fire && inventory.RelightHeldPlank())
                {
                    swingTime = Time.time;
                    ChopSound.Play(at, 0.5f);
                }
                else inventory.Note("light it at a lit torch or lava");
                return;
            }
            // aiming at a torch on the wall or the ground, with no torch in hand (a torch in hand lights or snuffs it, below):
            // holding Right Mouse takes it down into your pack (2026-10-26, user: "make it so you can pick up torches"), with an
            // empty hand, as above
            if (aimTorch && !HoldingAnyTorch && !Combat.OwnsRight(this))
            {
                if (HeldKind == ItemKind.Empty) HoldPick(mouse, torchCell, 1, TapTorch);   // (with something in hand a left click knocks it down - HandleBreaking)
                return;
            }
            // a full rope grass tuft, with an empty hand: holding Right Mouse pulls a fiber from it (with something in hand a click
            // still puts a block into its spot, as before)
            if (AimingAtRopeGrass && HeldKind == ItemKind.Empty && !Combat.OwnsRight(this))
            {
                HoldPick(mouse, targetCell, 2);
                return;
            }
            // a tier 0 block (tall grass, vines, a sapling, a slime corpse...), with an empty hand: held for a moment, it's picked up - BlockTiers
            // (2026-10-31 17:09, user: "0 being able to be picked up by hand")
            if (AimingAtHandBlock && HeldKind == ItemKind.Empty && !Combat.OwnsRight(this))
            {
                HoldPick(mouse, targetCell, 8);
                return;
            }
            if (Combat.OwnsRight(this)) return;   // (Right Mouse is the guard: a bare hand or a blade)
            // the pale slime's spawn: right-click puts one down where you're looking - its two by two
            // by two over the block you'd put a block in, wherever there's room for it
            if (HeldKind == ItemKind.PaleSlime)
            {
                if (mouse.rightButton.wasPressedThisFrame && hasTarget) SpawnSlime();
                return;
            }
            // the rat's spawn: right-click puts one down on the block aimed at
            if (HeldKind == ItemKind.Rat)
            {
                if (mouse.rightButton.wasPressedThisFrame && hasTarget)
                {
                    if (Forgotten.Creatures.Rat.StandAt(world, (Vector3)placeCell + new Vector3(0.5f, 0f, 0.5f), out var feet))
                    {
                        Forgotten.Creatures.Rat.Spawn(feet, Random.Range(1, 1 << 30));
                        inventory.UseHeld();
                        swingTime = Time.time;
                    }
                    else inventory.Note("no room for it there");
                }
                return;
            }
            // a farm animal's spawn (2026-10-28): right-click puts one down on the block aimed at, facing you (a cow or a sheep
            // needs two blocks of room)
            if (HeldKind == ItemKind.Animal)
            {
                if (mouse.rightButton.wasPressedThisFrame && hasTarget)
                {
                    var species = (Forgotten.Creatures.Species)Mathf.Clamp(inventory.Held.uses, 0, (int)Forgotten.Creatures.Species.Spider);   // (a bear's too - 2026-10-31; a quail's - 2026-11-06; a spider's - 2026-11-07)
                    if (Forgotten.Creatures.Beast.StandAt(world, species, (Vector3)placeCell + new Vector3(0.5f, 0f, 0.5f), out var animalFeet))
                    {
                        var animalTo = transform.position - animalFeet;
                        Forgotten.Creatures.Beast.Spawn(species, animalFeet, Mathf.Atan2(animalTo.x, animalTo.z) * Mathf.Rad2Deg);
                        inventory.UseHeld();
                        swingTime = Time.time;
                    }
                    else inventory.Note(Forgotten.Creatures.Beast.Room(species) >= 2 ? "no room for it there - it needs " + (Forgotten.Creatures.Beast.Room(species) == 3 ? "three" : "two") + " blocks" : "no room for it there");
                }
                return;
            }
            // a lit torch put to a pale slime: it catches fire
            if (HoldingTorch && mouse.rightButton.wasPressedThisFrame && cam != null)
            {
                var eye = cam.transform.position;
                var slime = Forgotten.Creatures.PaleSlime.Pick(eye, cam.transform.forward, reach, out float sd);
                if (slime != null && (!hasTarget || sd < Vector3.Distance(eye, (Vector3)targetCell + Vector3.one * 0.5f)))
                {
                    slime.Ignite();
                    swingTime = Time.time;
                    NoteLit(eye + cam.transform.forward * sd);   // (he holds the flame to it)
                    return;
                }
            }
            if (HoldingAnyTorch)
            {
                // an unlit torch held to lava (right-click it, within reach): lit (2026-10-27 23:18 - crafted torches come out
                // unlit, and survival starts with none lit)
                if (HoldingFreshTorch && mouse.rightButton.wasPressedThisFrame && LavaInReach(out var lavaAt))
                {
                    if (inventory.LightHeldTorch())
                    {
                        swingTime = Time.time;
                        NoteLit(lavaAt);   // (he holds the head to it)
                        ChopSound.Play(lavaAt, 0.5f);   // (a low whump as it catches)
                    }
                    return;
                }
                // Torch: right-click sticks a torch on the face you're looking at - lit, or put out.
                // Right-click a torch that's already there: the lit torch lights it, the put-out one
                // snuffs it.
                // aiming right at a torch: light it, or put it out
                if (mouse.rightButton.wasPressedThisFrame && aimTorch && !HoldingFreshTorch && !HoldingBurntTorch)
                {
                    torches.TryGetTorch(torchCell, out _, out _, out var tn);
                    if (torches.SetLit(torchCell, HoldingTorch))
                    {
                        swingTime = Time.time;
                        if (HoldingTorch) NoteLit(TorchHead(torchCell));   // (lit with it: he holds the flame to it)
                        AskTorch(torchCell, tn, (byte)((HoldingTorch ? TorchChange.Lit : TorchChange.PutOut) | Torches.HandleBits(torches.HandleAt(torchCell))));
                    }
                    return;
                }
                if (mouse.rightButton.wasPressedThisFrame && hasTarget)
                {
                    if (torches.Has(placeCell))
                    {
                        if (HoldingFreshTorch || HoldingBurntTorch) return;   // (one not lit yet - or burnt down - can't light or put out another)
                        if (torches.SetLit(placeCell, HoldingTorch))
                        {
                            swingTime = Time.time;
                            if (HoldingTorch) NoteLit(TorchHead(placeCell));
                            AskTorch(placeCell, placeNormal, (byte)((HoldingTorch ? TorchChange.Lit : TorchChange.PutOut) | Torches.HandleBits(torches.HandleAt(placeCell))));
                        }
                    }
                    else if (world.CanReplace(placeCell) && !world.IsLiquid(placeCell) && !campfires.Has(placeCell) && !stakes.Has(placeCell) && !crucibles.Has(placeCell))
                    {
                        // tossed at the face, stuck there as it lands (2026-11-26 21:04)
                        if (tossPending) return;
                        var tCell = placeCell; var tNormal = placeNormal;
                        StartThingToss((Vector3)tCell + Vector3.one * 0.5f - (Vector3)tNormal * 0.35f, false, () =>
                        {
                            if (torches.Has(tCell) || !world.CanReplace(tCell) || world.IsLiquid(tCell) || campfires.Has(tCell) || stakes.Has(tCell) || crucibles.Has(tCell)) return false;
                            if (world.HasBlock(tCell)) world.SetBlock(tCell, BlockRegistry.Air); // clear standing grass
                            bool heldOut = (inventory.Held.uses & Torches.OnceOut) != 0;   // (put out before - Torches.OnceOut, 2026-11-04)
                            if (!torches.Place(tCell, tNormal, HoldingTorch, HoldingFreshTorch, HeldTorchHandle, heldOut, HoldingBurntTorch)) return false;
                            torches.SetBurnt(tCell, inventory.Held.wear);   // (how long it's burnt goes with it - 2026-11-03 20:32)
                            AskTorch(tCell, tNormal, (byte)(HeldTorchKind | Torches.HandleBits(HeldTorchHandle) | (heldOut ? Torches.OnceOut : 0)));
                            inventory.UseHeld();
                            return true;
                        }, true); TossTorch = true; TossTorchCell = tCell; TossTorchNormal = tNormal;   // (it flies as itself, to how it'll stand - PlayerModel.TossAnyLook, 2026-11-27 22:27)
                    }
                }
                return;
            }

            bool fromLeft = PlacingLeft;
            var block = PlacingBlock;
            var placing = fromLeft ? inventory.LeftItem : inventory.Held;   // (a crate carried full keeps what's in it when set down - 2026-11-08 22:45)
            // (rocks and flint aren't put down - 2026-10-26, user: "make them not placeable"; nor are sticks, which were never blocks)
            if (block == null || block.lying != LyingShape.None) return;

            bool pressed = mouse.rightButton.wasPressedThisFrame;
            bool held = mouse.rightButton.isPressed;
            if (!held) return;
            if (!pressed && Time.time < nextPlaceTime) return;
            // a half put down on the top of the same half: the two make the full block (lifting you
            // up onto it if you're standing on it)
            if (tossPending) return;   // (one in the air: wait for it to land)
            if (MergeTarget(block, out var fullId))
            {
                if (Tosses(placing)) { StartToss(targetCell, placing.block, block, fromLeft, fullId, pressed); return; }   // (tossed onto the half - 16:40)
                bool inWay = OverlapsBody(targetCell);
                bool onBottom = world.GetBlockType(targetCell).halfSpot == 0;   // (only a bottom half lifts you onto the full block)
                if (inWay && (!onBottom || player == null || !player.CanStandAt(world, targetCell.y + 1f + 0.001f))) return;
                world.SetBlock(targetCell, fullId);
                AskBlock(targetCell, fullId);
                if (inWay) player.StandAt(targetCell.y + 1f + 0.001f);
                Forgotten.Creatures.Noise.Make((Vector3)targetCell + Vector3.one * 0.5f, placeNoise, this);
                UsePlaced(fromLeft);
                swingTime = Time.time;
                NotePlaced((Vector3)targetCell + Vector3.one * 0.5f, false, fromLeft);
                nextPlaceTime = Time.time + (pressed ? firstRepeatDelay : repeatDelay);
                UpdateTarget();
                return;
            }
            if (!canPlace) return;

            // a log put against the side of a block lies along the face clicked: east-west or north-south (2026-10-26, user: "let's make
            // it so you can rotate blocks before placing them"); against a top or a bottom it stands up as ever
            block = Oriented(block);   // (and a stair turned the way you look, upside down under things)
            if (BoxStore.Full(placing))
            {
                // a crate carried full isn't put straight in: he sets it down first (FinishSetDown, PlayerModel.CrateDown - 2026-11-09)
                if (downPending) return;
                downPending = true; downCell = placeCell; downBlock = block; downLeft = fromLeft;
                DownAt = Time.time; DownPoint = (Vector3)placeCell + new Vector3(0.5f, 0f, 0.5f);
                nextPlaceTime = Time.time + DownSeconds + 0.35f;
                return;
            }
            if (block.door && !DoorRoom(placeCell)) return;   // (a door needs the cell above it free too - 2026-11-27)
            if (Tosses(placing) && world.CanReplace(placeCell))
            {
                // off the shoulder: tossed into place, put in the world as it lands (FinishToss - 16:40)
                StartToss(placeCell, placing.block, block, fromLeft, 0, pressed);
                return;
            }
            if (world.Place(block, placeCell))
            {
                if (BoxStore.Full(placing)) BoxStore.SetDown(placeCell, placing);   // (a crate set down full - 2026-11-08 22:45)
                Forgotten.Creatures.Noise.Make((Vector3)placeCell + Vector3.one * 0.5f, placeNoise, this);
                AskBlock(placeCell, world.registry.IdOf(block));
                if (block.door) AskBlock(placeCell + Vector3Int.up, world.GetBlockId(placeCell + Vector3Int.up));   // (a door's top half - 2026-11-27)
                UsePlaced(fromLeft);
                swingTime = Time.time;
                NotePlaced((Vector3)placeCell + Vector3.one * 0.5f, false, fromLeft);
                nextPlaceTime = Time.time + (pressed ? firstRepeatDelay : repeatDelay);
                UpdateTarget(); // aim at the new block straight away
            }
        }

        // ---------- visuals ----------

        // 16x16 pixel-art pickaxe: k outline, h/H iron, w/W wood.
        static readonly string[] PickaxeArt =
        {
            "................",
            ".....kkkkkk.....",
            "...kkhhhhhhkk...",
            "..khHHHHHHHHhk..",
            ".khHkkkkkkwkHhk.",
            ".kHk....kwWk.kHk",
            "khk....kwWk...kk",
            "kk....kwWk......",
            "k....kwWk.......",
            "....kwWk........",
            "...kwWk.........",
            "..kwWk..........",
            ".kwWk...........",
            "kwWk............",
            "kWk.............",
            ".k..............",
        };

        // 16x16 torch: y/Y/O flame, k outline, w/W wood.
        static readonly string[] TorchArt =
        {
            "................",
            ".......y........",
            "......yYy.......",
            "......YOYy......",
            ".....yYOOY......",
            ".....YOOOY......",
            "......kOOk......",
            "......kwWk......",
            "......kwWk......",
            "......kwWk......",
            "......kwWk......",
            "......kwWk......",
            "......kwWk......",
            "......kwWk......",
            "......kkkk......",
            "................",
        };

        static Texture2D BuildIcon(string[] art, string name)
        {
            var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = name,
            };
            for (int row = 0; row < 16; row++)
            for (int x = 0; x < 16; x++)
            {
                Color32 c;
                switch (art[row][x])
                {
                    case 'k': c = new Color32(28, 24, 22, 255); break;
                    case 'h': c = new Color32(176, 178, 181, 255); break;
                    case 'H': c = new Color32(120, 123, 128, 255); break;
                    case 'w': c = new Color32(132, 92, 54, 255); break;
                    case 'W': c = new Color32(92, 62, 36, 255); break;
                    case 'y': c = new Color32(255, 232, 130, 255); break;
                    case 'Y': c = new Color32(246, 164, 52, 255); break;
                    case 'O': c = new Color32(214, 86, 30, 255); break;
                    default: c = new Color32(0, 0, 0, 0); break;
                }
                tex.SetPixel(x, 15 - row, c); // textures start at the bottom row
            }
            tex.Apply(false);
            return tex;
        }

        static Transform BuildOutline(string name, Color color, float h)
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++)
                v[i] = new Vector3((i & 1) == 0 ? -h : h, (i & 2) == 0 ? -h : h, (i & 4) == 0 ? -h : h);
            int[] edges = { 0,1, 2,3, 4,5, 6,7, 0,2, 1,3, 4,6, 5,7, 0,4, 1,5, 2,6, 3,7 };

            var mesh = new Mesh { name = name, vertices = v };
            mesh.SetIndices(edges, MeshTopology.Lines, 0);

            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            mr.sharedMaterial = new Material(shader) { color = color };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        // the crosshair: a hollow square turned 45 degrees - a diamond - in four pieces, one for each
        // side (top right, bottom right, bottom left, top left), drawn once into small textures
        // (smoothed edges). The cuts are at the corners - straight up, down and across from the middle,
        // which on an even width fall between pixels - so drawn in place the sides fit together
        // seamlessly: one diamond, nothing doubled, no gaps, its left and right halves mirrored.
        // It stays still (2026-11-01, user: "lets just make the crosshair just a diamond get rid of the moment" - its sides used to pop
        // out the way your view was moving). crosshairSpread pushes all four straight out from the middle.
        [Tooltip("How far (pixels) all four sides stand apart, each pushed straight out from the middle. 0: one whole diamond.")]
        public float crosshairSpread = 0f;
        const int DiaW = 20;            // (even: its middle, and the cuts through its corners, fall between pixels)
        const float DiaLine = 1.5f;     // (thickness, square to its sides: about two pixels across, as it shows)
        static Texture2D[] crosshairTex;
        // each side's way out from the middle, on screen (y down): top right, bottom right, bottom left, top left
        static readonly Vector2[] crosshairOut = { new Vector2(0.7071f, -0.7071f), new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f), new Vector2(-0.7071f, -0.7071f) };
        static Texture2D[] CrosshairTex()
        {
            if (crosshairTex != null && crosshairTex[0] != null) return crosshairTex;
            int w = DiaW;
            float c = w * 0.5f, reach = c - 0.5f;   // (its middle, and how far its corners reach from it)
            var px = new Color32[4][];
            for (int i = 0; i < 4; i++) px[i] = new Color32[w * w];
            for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;   // (y down, as it shows; never 0 - the middle's between pixels)
                    // how far inside the diamond's edge (square to it), and just its outline
                    float d = (reach - (Mathf.Abs(dx) + Mathf.Abs(dy))) * 0.70710678f;
                    float cover = Mathf.Clamp01(d + 0.5f) - Mathf.Clamp01(d - DiaLine + 0.5f);
                    if (cover <= 0f) continue;
                    // the side it's on: which quarter round the middle it lies in (cut at the corners)
                    int piece = dx > 0f ? (dy < 0f ? 0 : 1) : (dy > 0f ? 2 : 3);
                    px[piece][(w - 1 - y) * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));   // (textures run bottom up)
                }
            crosshairTex = new Texture2D[4];
            for (int i = 0; i < 4; i++)
            {
                var tex = new Texture2D(w, w, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "Crosshair " + i };
                tex.SetPixels32(px[i]);
                tex.Apply(false, true);
                crosshairTex[i] = tex;
            }
            return crosshairTex;
        }

        GUIStyle continueStyle, heldNameStyle;   // (made once: 2026-10-26, they were made new on every GUI event)
        void OnGUI()
        {
            if (Loading) return; // the loading screen covers everything
            if (MainMenu.BlocksInput) return; // a menu is up: no crosshair, hotbar or "click to continue" behind it
            if (Inventory.IsOpen || inventory == null) return; // the inventory's tablet is drawn instead
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            var white = Texture2D.whiteTexture;

            if (player != null && !player.CursorLocked && !Inventory.Busy)
            {
                GUI.color = new Color(0f, 0f, 0f, 0.5f);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
                GUI.color = Color.white;
                if (continueStyle == null) continueStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22 };
                GUI.Label(new Rect(0, cy - 20, Screen.width, 40), "Click to continue", continueStyle);
                return;
            }

            // Crosshair: a diamond (a square turned 45 degrees) in four sides cut at its corners, fitting
            // together seamlessly (see CrosshairTex), its middle on the middle of the screen; still
            var dia = CrosshairTex();
            GUI.color = new Color(1f, 1f, 1f, 0.8f);
            float hudK = HudSize.Scale;   // (the HUD size setting)
            float diaW = Mathf.Max(2f, Mathf.Round(DiaW * hudK / 2f) * 2f);   // (kept even, so it stays centred between pixels)
            for (int i = 0; i < 4; i++)
            {
                var off = crosshairOut[i] * crosshairSpread;
                GUI.DrawTexture(new Rect(Mathf.Round(cx - diaW * 0.5f + off.x * hudK), Mathf.Round(cy - diaW * 0.5f + off.y * hudK), diaW, diaW), dia[i]);
            }

            // (no pictures of what's in your hands in the screen's corners: the body holds them - see PlayerModel)

            // Hotbar (the inventory's bottom row), and the name of what's in the hand above it
            float top = inventory.DrawHotbar();
            var label = inventory.Held.IsEmpty ? "" : inventory.Held.Name + BlockTiers.Suffix(inventory.Held);   // (and its tier - 2026-10-31 17:31)
            GUI.color = Color.white;
            if (heldNameStyle == null) heldNameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            heldNameStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(16f * hudK));
            GUI.Label(new Rect(0, top - 30f * hudK, Screen.width, 24f * hudK), label, heldNameStyle);
        }
    }

    /// <summary>The flint axe biting into wood (2026-10-26), generated in code as the clash and hurt sounds are - no file: a short
    /// hard click (the edge going in) over a hollow woody thunk (a low knock dropping 260 -> 140 Hz and two body resonances,
    /// 380 and 900 Hz, rung by a burst of noise), 0.26 s. Pitch about 1 for wood; leaves play it higher and it reads as a swish.</summary>
    public static class ChopSound
    {
        static AudioClip clip;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { clip = null; }

        public const float Volume = 0.85f;

        public static void Play(Vector3 at, float pitch = 1f)
        {
            if (clip == null) clip = Make();
            var go = new GameObject("Chop");
            go.transform.position = at;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Volume;
            src.pitch = pitch * Random.Range(0.92f, 1.08f);
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 1f; src.maxDistance = 22f;
            src.dopplerLevel = 0f;
            src.Play();
            Object.Destroy(go, clip.length / src.pitch + 0.1f);
        }

        static AudioClip Make()
        {
            const int rate = 44100; const float len = 0.26f;
            int n = (int)(rate * len);
            var data = new float[n];
            var rng = new System.Random(23);
            float phase = 0f, peak = 0f;
            float r1a = 0f, r1b = 0f, r2a = 0f, r2b = 0f;
            Resonator(380f, 60f, rate, out float a1, out float b1, out float c1);
            Resonator(900f, 120f, rate, out float a2, out float b2, out float c2);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float f = Mathf.Lerp(260f, 140f, Mathf.Clamp01(t / 0.08f));
                phase += 2f * Mathf.PI * f / rate;
                float knock = Mathf.Sin(phase) * Mathf.Exp(-t * 30f) * Mathf.Min(1f, t / 0.001f);
                float noise = (float)rng.NextDouble() * 2f - 1f;
                float burst = noise * Mathf.Exp(-t * 90f);
                float y1 = a1 * burst + b1 * r1a + c1 * r1b; r1b = r1a; r1a = y1;
                float y2 = a2 * burst + b2 * r2a + c2 * r2b; r2b = r2a; r2a = y2;
                float click = noise * Mathf.Exp(-t * 900f);
                float v = knock * 0.9f + (y1 + 0.7f * y2) * 0.5f + click * 0.5f;
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            if (peak > 0f) for (int i = 0; i < n; i++) data[i] = data[i] / peak * 0.9f;
            var c = AudioClip.Create("Chop", n, 1, rate, false);
            c.SetData(data, 0);
            return c;
        }

        // a two-pole resonator at f Hz, bandwidth bw Hz: y = a*x + b*y1 + c*y2
        static void Resonator(float f, float bw, int rate, out float a, out float b, out float c)
        {
            float r = Mathf.Exp(-Mathf.PI * bw / rate);
            b = 2f * r * Mathf.Cos(2f * Mathf.PI * f / rate);
            c = -r * r;
            a = 1f - r;
        }
    }
}
