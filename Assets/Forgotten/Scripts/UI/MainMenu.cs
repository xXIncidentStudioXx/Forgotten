using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Forgotten.Net;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The title screen shown when the game starts, and the pause menu (the ` key) during play.
    /// The world quietly builds itself behind the title screen. Created by BlockWorld.
    ///
    /// Main menu: Enter, the world's seed (type one or roll a new one), Settings, Leave.
    /// Pause menu: Resume, Settings, Return to title, Leave.
    /// Settings (look sensitivity, field of view, frame cap, fullscreen) are remembered
    /// between runs.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        [HideInInspector] public BlockWorld world;

        enum Page { Title, Pause, Settings, Hidden }
        Page page = Page.Title, settingsFrom = Page.Title;

        /// <summary>True while any menu is up: the player, the blocks and time all wait.</summary>
        public static bool IsOpen { get; private set; }
        static int closedFrame = -10;
        /// <summary>True while a menu is up, and for a frame after it closes (so the click doesn't dig).</summary>
        public static bool BlocksInput => IsOpen || LoadingScreen.Covering || Time.frameCount <= closedFrame + 1;

        // carried across a scene reload (new seed, or back to the title)
        static int? pendingSeed;
        static bool skipTitleOnce;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { pendingSeed = null; skipTitleOnce = false; IsOpen = false; closedFrame = -10; lastSeedText = null; WorldName = ""; WorldSize = 2; largeWallDistance = -1; LandType = DefaultLandType; forcedLandType = -1;
            CurrentSlot = -1; forcedWallDistance = -1; forcedWorldBottom = int.MinValue; hostWhenPlaying = false; flatNote = ""; flatNoteUntil = -1f; WorldSave.Pending = null; Mode = 0; current = null;
            SteamLink.JoinWorld = OnJoinWorld; SteamLink.Disconnected = OnDisconnected; }

        // ---- kept worlds: the slot the world being played is kept in (-1: not kept), saved now
        // and then while playing, when the pause opens, and on the way back to the title or out
        /// <summary>The slot the world being played is kept in (-1: it isn't).</summary>
        public static int CurrentSlot { get; private set; } = -1;
        static int forcedWallDistance = -1;   // (a kept or joined world's own wall distance, for the next start)
        static int forcedWorldBottom = int.MinValue;   // (and its own depth: how far down it goes)
        static int forcedLandType = -1;                 // (and its own type: normal, flat, water)
        bool playing;                          // in the world (not just behind the title)
        float nextAutosave;
        const float AutosaveSeconds = 300f;   // (every 5 minutes since 2026-10-26, user: "lets do 5min" - it was every 60 s; pausing and quitting save too)

        // background: the autosave, compressed and written off the main thread (WorldSave.WriteInBackground)
        void SaveNow(bool background = false)
        {
            if (!playing || world == null || world.IsLoading || CurrentSlot < 0 || WorldNet.IsClient) return;
            var save = WorldSave.Capture(world, true);
            if (WorldName.Trim().Length == 0) WorldName = RandomWorldName("");   // (a world always has a name)
            save.name = WorldName; save.mode = Mode;
            if (background) WorldSave.WriteInBackground(CurrentSlot, save, world.registry);
            else WorldSave.Write(CurrentSlot, save, world.registry);
        }

        /// <summary>Opens a kept world (starting the scene again with it). known: already read (BEGIN reads it first).</summary>
        void OpenSlot(int slot, WorldSave known = null)
        {
            var save = known ?? (world != null ? WorldSave.Read(slot, world.registry) : null);
            if (save == null) { Note3("this place is empty"); return; }
            SteamLink.Leave();
            WorldSave.Pending = save;
            CurrentSlot = slot;
            pendingSeed = save.seed;
            forcedWallDistance = save.wallDistance;
            forcedWorldBottom = save.worldBottom;
            forcedLandType = save.worldType;
            Mode = save.mode;
            WorldName = (save.name ?? "").Trim().Length > 0 ? save.name : RandomWorldName("");   // (an old nameless one gets a name: kept with its next save)
            lastSeedText = null;
            skipTitleOnce = true;
            Reload();
        }

        // ---- playing together (Steam): open your world, or join a friend's
        static bool hostWhenPlaying;           // open the world to friends as soon as it's being played
        readonly List<OpenWorld> openWorlds = new List<OpenWorld>();
        int openPick;
        float nextFriendScan;
        static string flatNote = ""; static float flatNoteUntil = -1f;
        static void Note3(string text, float seconds = 3.5f) { flatNote = text; flatNoteUntil = Time.unscaledTime + seconds; }
        WorldSave beginSave;   // (the chosen kept world, read when BEGIN was chosen)
        bool beginSaysContinue;   // (BEGIN reads CONTINUE while a kept world is chosen)
        // BEGIN and CONTINUE turn into each other (2026-11-17 19:24, user: "lets make a transition between begin and continue so its not
        // just fliking back and forth"): the old word sinks back into the script from its end and is gone, then the new one comes out of
        // the script letter by letter
        string beginFrom = "BEGIN", beginTo = "BEGIN";
        float beginMorphAt = -99f;
        bool beginMorphing;
        const float BeginMorphSeconds = 0.7f;
        static string MorphWord(string from, string to, float p)
        {
            // first half: the old word shortens from its end, its last two letters in signs; second half: the new word grows the same way
            string word = p < 0.5f ? from : to;
            float k = p < 0.5f ? 1f - p * 2f : p * 2f - 1f;
            int n = Mathf.Clamp(Mathf.CeilToInt(word.Length * k), 0, word.Length);
            if (n == 0) return "";
            int signs = Mathf.Min(2, n);
            if (n == word.Length && p >= 0.5f && k >= 0.999f) signs = 0;
            return word.Substring(0, n - signs) + ForgottenScript.Show(word.Substring(n - signs, signs), -1f);
        }

        // joined: the host said how to grow its world - start it, straight into play
        static void OnJoinWorld(JoinInfo info)
        {
            if (current != null) current.SaveNow();   // (your own world, kept before going)
            WorldSave.Pending = null;
            CurrentSlot = -1;   // (someone else's world: not kept here)
            pendingSeed = info.seed;
            forcedWallDistance = info.wallDistance;
            forcedWorldBottom = info.worldBottom;
            forcedLandType = info.worldType;
            Mode = Mathf.Clamp(info.mode, 0, 2);
            WorldName = info.name ?? "";
            lastSeedText = null;
            skipTitleOnce = true;
            Reload();
        }

        // the way to the host closed: back to the title, saying why
        static void OnDisconnected(string why)
        {
            pendingSeed = null;
            skipTitleOnce = false;
            CurrentSlot = -1;
            Note3(why, 6f);
            Reload();
        }

        // ---- world size: how far out the big wall stands (nothing else changes). Large is the
        // world as set up in the scene; medium and small bring the wall in.
        static readonly string[] SizeNames = { "SMALL", "MEDIUM", "LARGE" };
        static readonly float[] SizeShares = { 0.4f, 0.7f, 1f };   // of the large world's wall distance
        /// <summary>0 small, 1 medium, 2 large (carried across a scene reload).</summary>
        public static int WorldSize { get; private set; } = 2;
        static int largeWallDistance = -1;
        static int WallDistanceFor(int size) => Mathf.Max(48, Mathf.RoundToInt(largeWallDistance * SizeShares[size]));
        /// <summary>Called by BlockWorld before it builds anything: sets the wall's distance for the chosen size.</summary>
        public static void ApplyWorldSize(Forgotten.Blocks.WorldGenerator generator)
        {
            if (largeWallDistance < 0) largeWallDistance = generator.wallDistance;   // (the scene's own: large)
            generator.wallDistance = forcedWallDistance > 0 ? forcedWallDistance : WallDistanceFor(WorldSize);
            forcedWallDistance = -1;
            // and its type: what kind of land it has (the world behind the title is always a normal one,
            // so its cave and tree aren't under a sea: the chosen type is for a world going straight into play)
            int type = forcedLandType >= 0 ? forcedLandType : skipTitleOnce ? LandType : 0;
            generator.worldType = (Forgotten.Blocks.WorldType)Mathf.Clamp(type, 0, TypeNames.Length - 1);
            forcedLandType = -1;
        }

        // ---- world type: what kind of land (see WorldGenerator.worldType)
        // Names by WorldType value. 2026-10-27 18:02, user: "i like the old world type lets rename it to Normal and us it as the defult
        // world type": the old land (WorldType.Old) is shown as NORMAL and is picked first; the rolling hills (WorldType.Normal, what
        // every world saved before then has) are now HILLS. The values in saves are unchanged.
        static readonly string[] TypeNames = { "HILLS", "FLAT", "WATER WORLD", "NORMAL" };
        // the order the choice steps through (by WorldType value): NORMAL first, then FLAT, WATER WORLD, HILLS
        static readonly int[] TypeOrder = { 3, 1, 2, 0 };
        const int DefaultLandType = 3;   // (WorldType.Old: "NORMAL")
        /// <summary>A WorldType value: 0 hills, 1 flat, 2 water world, 3 normal (the old land; the default) - carried across a scene reload.</summary>
        public static int LandType { get; private set; } = DefaultLandType;
        int typeChoice;

        /// <summary>
        /// Called by BlockWorld before it builds anything: a kept or joined world keeps the depth it
        /// was made with (worlds from before the deep world end at -64); a new one takes the scene's.
        /// </summary>
        public static void ApplyWorldDepth(Forgotten.Blocks.BlockWorld w)
        {
            if (forcedWorldBottom != int.MinValue && w != null) w.worldBottom = Mathf.Min(forcedWorldBottom, -32);
            forcedWorldBottom = int.MinValue;
        }
        int sizeChoice = 2;

        /// <summary>Called by BlockWorld before it builds anything: a seed chosen on the title screen.</summary>
        public static bool TakePendingSeed(out int seed)
        {
            seed = pendingSeed ?? 0;
            bool has = pendingSeed.HasValue;
            pendingSeed = null;
            return has;
        }

        string seedText;
        int modeChoice;                 // what the new world will be (see Modes)
        static readonly string[] Modes = { "SURVIVAL", "PASSIVE", "CREATIVE" };
        static readonly char[] ModeSigns = { ForgottenScript.SurvivalSign, ForgottenScript.PassiveSign, ForgottenScript.CreativeSign };
        /// <summary>How the world being played was begun: 0 survival, 1 passive, 2 creative.</summary>
        public static int Mode { get; private set; }
        public static bool Creative => Mode == 2;
        static string lastSeedText; // the seed as it was typed, kept across the scene reload
        /// <summary>The name typed for the new world (kept for when saving is built).</summary>
        public static string WorldName { get; private set; } = "";
        string nameText = "";
        const int NameMaxLength = 20;

        const int SeedMaxLength = 32;

        /// <summary>The number a typed seed stands for: a plain number is used as it is; anything
        /// with letters in it is turned into one (the same word always gives the same world,
        /// whatever its capitals).</summary>
        public static int SeedFromText(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return 0;
            if (int.TryParse(text, out int n)) return n;
            unchecked
            {
                uint h = 2166136261u;                       // FNV-1a
                foreach (char c in text.ToUpperInvariant()) { h ^= c; h *= 16777619u; }
                return (int)h;
            }
        }
        float shown = 1f;         // fades the title screen out when entering
        float flicker = 1f;
        string whisper;
        GUIStyle titleStyle, itemStyle, smallStyle, fieldStyle;
        int dragging = -1;

        // keyboard: W/S or arrows pick a line, Enter or Space uses it, A/D or arrows move a slider
        int selected, itemIndex, itemCount = 1, adjust;
        bool activate;
        Vector2 lastMouse;
        bool mouseMoved;

        static readonly string[] Whispers =
        {
            "you have been here before",
            "it remembers you",
            "the fog is patient",
            "no one came back",
            "the wall was always there",
            "do not count the days",
        };

        static readonly int[] FpsChoices = { 30, 60, 120, 144, 0 };

        static MainMenu current;

        void Start()
        {
            current = this;
            whisper = Whispers[Random.Range(0, Whispers.Length)];
            seedText = world != null ? world.generator.seed.ToString() : "0";
            // a seed typed as a word comes back as that word (not the number it turned into)
            if (lastSeedText != null && world != null && SeedFromText(lastSeedText) == world.generator.seed) seedText = lastSeedText;
            nameText = WorldName.Trim().Length > 0 ? WorldName : RandomWorldName("");   // (a world always has a name)
            modeChoice = Mode;
            sizeChoice = WorldSize;
            typeChoice = LandType;
            SteamLink.JoinWorld = OnJoinWorld; SteamLink.Disconnected = OnDisconnected;
            ApplySettings();
            if (skipTitleOnce) { skipTitleOnce = false; Close(); }
            else Open(Page.Title);
        }

        void OnDestroy()
        {
            if (current == this) current = null;
            IsOpen = false;
            Time.timeScale = 1f;
        }

        /// <summary>The start-up screen has lifted: the title's writing reads from the signs again, from now, so it isn't spent unseen.</summary>
        public static void StartupLifted()
        {
            if (current == null) return;
            current.pageShownAt = Time.unscaledTime;
            var b = FindAnyObjectByType<MenuBackdrop>();
            if (b != null) b.ReadAgain();
        }

        void Update()
        {
            if (StartupScreen.Covering) return;   // (nothing to click while the start-up screen is up - 2026-11-29)
            var kb = Keyboard.current;
            // ` opens and closes the pause menu; in a menu, ` or Esc steps back
            // (waiting for a new key for one of the controls: that key goes there, nothing else)
            if (CatchKey(kb)) kb = null;
            bool pauseKey = kb != null && GameKeys.Pressed(GameKeys.Action.Pause);
            bool backKey = pauseKey || (kb != null && kb.escapeKey.wasPressedThisFrame);
            // a kept world, fully back: done with it
            if (WorldSave.Pending != null && world != null && !world.IsLoading && Forgotten.Player.Torches.Instance != null) WorldSave.Pending = null;
            if (page == Page.Hidden)
            {
                if (pauseKey) { SaveNow(); Open(Page.Pause); }
                // kept now and then while playing
                if (playing && Time.unscaledTime >= nextAutosave) { nextAutosave = Time.unscaledTime + AutosaveSeconds; SaveNow(true); }
                // opened to friends from the stairs: once the world is up
                if (hostWhenPlaying && playing && world != null && !world.IsLoading) { hostWhenPlaying = false; SteamLink.Host(); }
            }
            else if (backKey)
            {
                if (page == Page.Settings) GoTo(settingsFrom);
                else if (page == Page.Pause) Close();
            }
            // the cursor must stay free while a menu is up
            if (IsOpen && Cursor.lockState != CursorLockMode.None) Forgotten.Player.PlayerController.SetCursorLocked(false);
            if (kb != null && IsOpen)
            {
                // (while typing a seed, letters are letters: only the arrows and Enter steer)
                bool typing = Typing;
                selectedBefore = selected;
                if (kb.upArrowKey.wasPressedThisFrame || (!typing && kb.wKey.wasPressedThisFrame)) selected = (selected - 1 + itemCount) % itemCount;
                if (kb.downArrowKey.wasPressedThisFrame || (!typing && kb.sKey.wasPressedThisFrame)) selected = (selected + 1) % itemCount;
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || (!typing && kb.spaceKey.wasPressedThisFrame)) activate = true;
                if (kb.leftArrowKey.wasPressedThisFrame || (!typing && kb.aKey.wasPressedThisFrame)) adjust = -1;
                if (kb.rightArrowKey.wasPressedThisFrame || (!typing && kb.dKey.wasPressedThisFrame)) adjust = 1;
                if (selected != selectedBefore || activate || adjust != 0) usingKeys = true;   // (the keys light the chosen line)
            }
            if (page == Page.Hidden && shown > 0f) shown = Mathf.Max(0f, shown - Time.unscaledDeltaTime * 1.6f);
            // the title breathes, now and then catching like a failing bulb
            float t = Time.unscaledTime;
            flicker = 0.82f + 0.18f * Mathf.PerlinNoise(t * 0.7f, 0.3f);
            if (Mathf.PerlinNoise(t * 6f, 4.1f) > 0.86f) flicker *= 0.55f;
            UpdateWallMenu(kb);
        }

        // the menu's sounds watch which line is lit: one lighting on the same wall is touched (MenuSounds, 2026-11-02)
        void LateUpdate()
        {
            bool view = backdrop != null && backdrop.Ready && (page == Page.Title || TreeSettings);
            Forgotten.Player.MenuSounds.Watch(view, (int)page, backdrop != null ? backdrop.Spot : -1, treePage, selected, page == Page.Settings);
        }

        // ------------------------------------------------------------------ the title on the walls
        // On the title screen the menu is written on the tunnel itself: the title on the wall
        // ahead between the torches, the choices along the walls to either side, seen at an angle.

        // at the junction
        MenuBackdrop.WallText wTitle, wWhisper, wEnter, wMulti, wSettings, wLeave;
        // round the corner to the left, at the edge of the shaft (single player)
        MenuBackdrop.WallText wSaves, wNewWorld, wMode, wSize, wType, wName, wNameReroll, wWorld, wReroll, wBegin, wBack, wUp, wDown, wDelete;
        MenuBackdrop.WallText[] wSlots;   // the save slots you can see under SAVED WORLDS (all empty: there's no saving yet)
        // (2026-11-02, user: "lets make the empty's smaller and put space under the for the game type, world gen and size as symbols so we can
        // tell what each world is and for under new world lets make the arrows not move")
        MenuBackdrop.WallText[] wSlotLines;  // the lines between the places
        MenuBackdrop.WallText[] wSlotInfo;   // under each kept world's name, small: its mode, size and land as signs
        Vector3[] slotAt;                     // where each slot's line sits (a kept world's name rides a little higher, over its signs)
        // the arrows either side of the mode, size and land, each written on its own so they stay put whatever's between them
        MenuBackdrop.WallText wModeL, wModeR, wSizeL, wSizeR, wTypeL, wTypeR;
        MenuBackdrop.WallText[] fixedArrows, wallExtras;
        const float SlotNameH = 0.16f,   // (smaller, 2026-11-03 00:40: was 0.2)
                    SlotEmptyH = 0.12f, SlotInfoH = 0.13f;   // (bigger, 2026-11-02 18:25: was 0.085)
        // the signs: size small, medium, large (a dot growing); land by WorldType value - hills, flat, water, normal (the old land)
        static readonly string[] SizeSigns = { "\u00B7", "\u2022", "\u25CF" };
        static readonly string[] TypeSigns = { "~", "\u2014", "\u2248", "\u25B2" };
        // each kept world's signs, read once (the whole world has to be read for its land, so one a frame)
        readonly Dictionary<int, string> slotInfo = new Dictionary<int, string>();
        int slotInfoReadFrame = -1;
        string SlotInfo(int slot)
        {
            if (slotInfo.TryGetValue(slot, out var known)) return known;
            if (slotInfoReadFrame == Time.frameCount || world == null) return "";
            slotInfoReadFrame = Time.frameCount;
            string info = "";
            var save = WorldSave.Read(slot, world.registry);
            if (save != null)
            {
                string mode = ModeSigns[Mathf.Clamp(save.mode, 0, ModeSigns.Length - 1)].ToString();
                string size = "";
                if (largeWallDistance > 0)
                {
                    int best = 0;
                    for (int k = 1; k < SizeNames.Length; k++)
                        if (Mathf.Abs(WallDistanceFor(k) - save.wallDistance) < Mathf.Abs(WallDistanceFor(best) - save.wallDistance)) best = k;
                    size = SizeSigns[best];
                }
                string land = TypeSigns[Mathf.Clamp(save.worldType, 0, TypeSigns.Length - 1)];
                info = mode + "    " + size + "    " + land;
            }
            slotInfo[slot] = info;
            return info;
        }
        const int SaveSlots = 100;
        const float SeedTopY = 3.0f, SeedLineH = 0.15f; // where the seed's column starts; a line's height

        // A new name for a world: two words picked from these (never the same name twice running).
        static readonly string[] NameFirst = { "HOLLOW", "ASHEN", "SUNKEN", "PALE", "QUIET", "LAST", "GREY", "DROWNED", "BURIED", "WEEPING", "COLD", "DIM", "NAMELESS", "HUSHED", "WANING", "LOST" };
        static readonly string[] NameSecond = { "MERE", "VALE", "HOLLOW", "REACH", "DEEP", "MOOR", "WOOD", "FEN", "BARROW", "HEARTH", "CAIRN", "MARCH", "WELL", "WASTE", "SHORE", "GATE" };
        static string RandomWorldName(string not)
        {
            string n;
            do
            {
                string a = NameFirst[Random.Range(0, NameFirst.Length)], b = NameSecond[Random.Range(0, NameSecond.Length)];
                n = a == b ? a : a + " " + b;
            } while (n == not || n.Length > NameMaxLength);
            return n;
        }

        // A new seed: eight letters and numbers, picked at random.
        static string RandomSeedText()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var sb = new System.Text.StringBuilder(8);
            for (int i = 0; i < 8; i++) sb.Append(chars[Random.Range(0, chars.Length)]);
            return sb.ToString();
        }        // how many there are in all
        const int SlotsShown = 8;         // how many fit on the wall at once; the arrows scroll the rest (8, further apart, with lines between - 2026-11-02 23:28; was 10)
        int slotTop;                      // the first slot showing
        int selectedBefore;               // the choice before this frame's keys moved it
        // the shaft's choosing order: NAME, SEED, reroll, BEGIN, BACK, the up arrow, the slots, the down arrow
        const int ItemMode = 0, ItemSize = 1, ItemType = 2, ItemName = 3, ItemNameReroll = 4, ItemSeed = 5, ItemReroll = 6, ItemBegin = 7, ItemBack = 8, ItemUp = 9, ItemFirstSlot = 10, ItemDown = ItemFirstSlot + SlotsShown, ItemDelete = ItemDown + 1;
        // What BEGIN starts: a kept world (its slot) chosen from the list, or -1 - a new world, as set
        // on the NEW WORLD side. Clicking a kept world only chooses it; BEGIN opens it.
        int chosenSlot = -1;
        // DELETE asks once more before it forgets the chosen world (till this time)
        float deleteAskUntil = -1f;
        bool DeleteAsking => Time.unscaledTime < deleteAskUntil;
        bool CanDelete => chosenSlot >= 0 && WorldSave.Exists(chosenSlot);
        void ChooseNewWorld() { chosenSlot = -1; deleteAskUntil = -1f; }
        // round the corner to the right, at the head of the stairs (multiplayer)
        MenuBackdrop.WallText wMultiTitle, wNoOne, wJoin, wHost, wMultiBack;
        MenuBackdrop.WallText[] junctionItems, stairItems, multiItems;   // each in choosing order
        MenuBackdrop.WallText[] headings;                                 // not chosen, just written there
        int lastSpot = 0;
        Vector2 lastWallMouse;
        // The writing lights up only near the mouse, fading back to dark as it moves away; while
        // steering with the keys instead, the chosen line is lit (until the mouse moves again).
        bool usingKeys;
        const float NearReach = 0.07f;   // how far from a line the mouse starts to light it (a share of the screen's height)
        static readonly Vector3[] corners = new Vector3[8];

        // How near the mouse is to a line on the wall: 1 over it, fading to 0 a little way off.
        float Nearness(MenuBackdrop.WallText w, Vector2 mp)
        {
            if (w == null || w.renderer == null || !w.renderer.gameObject.activeInHierarchy || backdrop == null || backdrop.Cam == null) return 0f;
            if (w.Hit(backdrop.Cam, mp)) return 1f;
            var b = w.renderer.bounds;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var sp = backdrop.Cam.WorldToScreenPoint(c);
                if (sp.z <= 0f) return 0f;   // (behind the view)
                x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x); y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y);
            }
            float dx = Mathf.Max(x0 - mp.x, 0f, mp.x - x1), dy = Mathf.Max(y0 - mp.y, 0f, mp.y - y1);
            float d = Mathf.Sqrt(dx * dx + dy * dy) / (Screen.height * NearReach);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(d));
        }
        readonly Dictionary<MenuBackdrop.WallText, float> shine = new Dictionary<MenuBackdrop.WallText, float>();
        // Eases each line's light towards how near the mouse is (or, steering by keys, to the chosen one).
        float Shine(MenuBackdrop.WallText w, Vector2 mp, bool chosen)
        {
            float target = usingKeys ? (chosen ? 1f : 0f) : Nearness(w, mp);
            shine.TryGetValue(w, out float now);
            now = Mathf.MoveTowards(now, target, Time.unscaledDeltaTime * (target > now ? 8f : 3f));   // (lights quickly, fades slowly)
            shine[w] = now;
            return now;
        }
        bool OnWalls => page == Page.Title && backdrop != null && backdrop.Ready;
        // typing goes into the name or the seed while that line is chosen in the shaft
        bool NameFocused => OnWalls && backdrop.Spot == 1 && selected == ItemName;
        bool SeedFocused => OnWalls && backdrop.Spot == 1 && selected == ItemSeed;
        bool Typing => NameFocused || SeedFocused;

        Keyboard typingOn;   // (the keyboard listened to - let go of the same one, even if another's current by then)
        void OnEnable() { typingOn = Keyboard.current; if (typingOn != null) typingOn.onTextInput += TypeSeed; }
        void OnDisable() { if (typingOn != null) typingOn.onTextInput -= TypeSeed; typingOn = null; }

        // Typing while "SEED" is chosen changes the seed: letters and numbers (and a minus in front).
        // While "NAME" is chosen it names the world: letters, numbers and spaces.
        void TypeSeed(char c)
        {
            int was = nameText.Length + seedText.Length;
            TypeSeedInto(c);
            if (nameText.Length + seedText.Length != was) Forgotten.Player.MenuSounds.Letter();   // (scratched into the wall)
        }

        void TypeSeedInto(char c)
        {
            if (Typing) ChooseNewWorld();   // (writing a name or a seed: it's a new world you're making)
            if (NameFocused)
            {
                if (nameText.Length >= NameMaxLength) return;
                if (char.IsLetterOrDigit(c)) nameText += char.ToUpperInvariant(c);
                else if (c == ' ' && nameText.Length > 0 && !nameText.EndsWith(" ")) nameText += " ";
                return;
            }
            if (!SeedFocused || seedText.Length >= SeedMaxLength) return;
            if (char.IsLetterOrDigit(c)) seedText += char.ToUpperInvariant(c);
            else if (c == '-' && seedText.Length == 0) seedText = "-";
        }

        // an arrow is only there when there's more that way
        bool CanScrollUp => slotTop > 0;
        bool CanScrollDown => slotTop < SaveSlots - SlotsShown;
        void ShowArrows() { wUp.Visible = CanScrollUp; wDown.Visible = CanScrollDown; if (wDelete != null) wDelete.Visible = CanDelete; }

        // the keys (or a scroll) left the choice on an arrow that isn't there: step past it
        void SkipHiddenArrows()
        {
            if (selected == ItemUp && !CanScrollUp)
                selected = selectedBefore == ItemBack ? ItemFirstSlot : selectedBefore > ItemUp ? ItemBack : ItemFirstSlot;
            if (selected == ItemDown && !CanScrollDown)
                selected = selectedBefore == ItemDown - 1 ? ItemDelete : ItemDown - 1;
            // (DELETE is only there with a kept world chosen)
            if (selected == ItemDelete && !CanDelete)
                selected = selectedBefore == ItemDown || selectedBefore == ItemDown - 1 ? 0 : CanScrollDown ? ItemDown : ItemDown - 1;
        }

        void ScrollSlots(int by) => slotTop = Mathf.Clamp(slotTop + by, 0, SaveSlots - SlotsShown);

        // the kept worlds' names on their slots (in signs, as names always are) - kept up to date
        // wherever the view is, so walking over from SINGLE PLAYER they're already written there
        void ShowSlotNames()
        {
            if (wSlots == null) return;
            for (int i = 0; i < wSlots.Length; i++)
            {
                int slot = slotTop + i;
                string n = WorldSave.NameIn(slot);
                bool chosen = slot == chosenSlot, empty = n.Length == 0;
                wSlots[i].Text = empty ? "- empty -" : (chosen ? ">  " : "") + ForgottenScript.Sealed(n) + (chosen ? "  <" : "");   // (no number in front since 2026-11-02 23:28)
                // an empty place written small; a kept world's name a little higher, its signs under it
                var tm = wSlots[i].mesh;
                tm.characterSize = (empty ? SlotEmptyH : SlotNameH) * 10f / tm.fontSize;
                if (slotAt != null) wSlots[i].renderer.transform.localPosition = slotAt[i] + Vector3.up * (empty ? 0f : 0.08f);
                if (empty) slotInfo.Remove(slot);
                if (wSlotInfo != null) wSlotInfo[i].Text = empty ? "" : SlotInfo(slot);
            }
        }

        void BuildWallMenu()
        {
            var b = backdrop;
            Vector3 left = Vector3.right, ahead = Vector3.back; // which way each wall faces
            float lx = MenuBackdrop.LeftWallX, fz = MenuBackdrop.FarWallZ;

            // --- the junction
            wTitle = b.Write("F O R G O T T E N", new Vector3(1f, 1.3f, fz), ahead, 0.3f, TextAnchor.MiddleCenter);
            wWhisper = b.Write(whisper, new Vector3(1f, 1.08f, fz), ahead, 0.1f, TextAnchor.MiddleCenter);
            // left wall, halfway along, level with MULTIPLAYER across the way
            wEnter = b.Write(ForgottenScript.SinglePlayerSign + "  SINGLE PLAYER", new Vector3(lx, 1.15f, (MenuBackdrop.NearZ + MenuBackdrop.JunctionZ) * 0.5f - 0.2f), left, 0.2f, TextAnchor.MiddleCenter);
            // right wall: read from the junction back towards you
            wMulti = b.Write(ForgottenScript.MultiplayerSign + "  MULTIPLAYER", new Vector3(MenuBackdrop.RightWallX, 1.15f, MenuBackdrop.JunctionZ - 0.35f), Vector3.left, 0.2f, TextAnchor.MiddleLeft);
            // under the title, on the wall ahead
            wSettings = b.Write("SETTINGS", new Vector3(1f, 0.45f, fz), ahead, 0.2f, TextAnchor.MiddleCenter);
            // on the floor in front of you
            wLeave = b.Write("LEAVE", new Vector3(1f, 0f, MenuBackdrop.JunctionZ - 0.7f), Vector3.up, 0.22f, TextAnchor.MiddleCenter, Vector3.forward);
            junctionItems = new[] { wEnter, wMulti, wSettings, wLeave };

            // --- the shaft (you stand at its edge facing -x, looking in and down)
            float shL = MenuBackdrop.ShaftLeftWallZ, shR = MenuBackdrop.ShaftRightWallZ, shF = MenuBackdrop.ShaftFarWallX;
            float mid = MenuBackdrop.JunctionZ + 1f;   // the middle of the side tunnel
            // the far wall, across the hole: the saved worlds on its left half (none yet: there's
            // no saving), a new world on its right half
            float lz = shL + 1.4f, rz = shR - 1.4f;
            wSaves = b.Write("SAVED WORLDS", new Vector3(shF, 3.6f, lz), Vector3.right, 0.2f, TextAnchor.MiddleCenter);
            // the slots for saved worlds below it, all empty for now: ten showing at a time out of
            // a hundred, with an arrow above and below to scroll them
            // (spread down the wall to about the level of BACK)
            const float SlotTopY = 3.02f, SlotGap = 0.4f;   // (was 0.32 for ten: the list still ends where it did)
            wUp = b.Write("\u25B2", new Vector3(shF, 3.27f, lz), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            wSlots = new MenuBackdrop.WallText[SlotsShown];
            wSlotInfo = new MenuBackdrop.WallText[SlotsShown];
            slotAt = new Vector3[SlotsShown];
            for (int i = 0; i < SlotsShown; i++)
            {
                wSlots[i] = b.Write("- empty -", new Vector3(shF, SlotTopY - i * SlotGap, lz), Vector3.right, 0.2f, TextAnchor.MiddleCenter);
                slotAt[i] = wSlots[i].renderer.transform.localPosition;
                wSlotInfo[i] = b.Write("", new Vector3(shF, SlotTopY - i * SlotGap - 0.085f, lz), Vector3.right, SlotInfoH, TextAnchor.MiddleCenter);
            }
            // a faint line cut between each place and the next (2026-11-02 23:28, user: "for the save slots let put lines between them")
            wSlotLines = new MenuBackdrop.WallText[SlotsShown - 1];
            for (int i = 0; i < SlotsShown - 1; i++)
            {
                // (a solid line now, not dashes - 2026-11-10 03:49, user: "lets make the lines that seperate the empty save slots solid lines";
                //  it was seven em dashes at 0.18, with gaps between them. The text is left empty, the line a thin strip on the stone, shown and
                //  hidden with it.)
                wSlotLines[i] = b.Write("", new Vector3(shF, SlotTopY - i * SlotGap - SlotGap * 0.5f, lz), Vector3.right, 0.18f, TextAnchor.MiddleCenter);
                b.SolidLine(wSlotLines[i], 1.1f, 0.014f, new Color(0.3f, 0.28f, 0.26f, 0.7f));
            }
            wDown = b.Write("\u25BC", new Vector3(shF, SlotTopY - SlotsShown * SlotGap, lz), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            // under the list, level with BACK: forgetting the chosen kept world (only there with one chosen)
            wDelete = b.Write("DELETE", new Vector3(shF, -0.5f, lz), Vector3.right, 0.16f, TextAnchor.MiddleCenter);
            // (centred over NAME and SEED, which sit at rz - 0.45 and rz + 0.25)
            wNewWorld = b.Write("NEW WORLD", new Vector3(shF, 3.6f, rz - 0.1f), Vector3.right, 0.2f, TextAnchor.MiddleCenter);
            // under it, survival or creative
            wMode = b.Write("", new Vector3(shF, 3.42f, rz - 0.1f), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            // and under that, how big the world is (how far out the wall stands)
            wSize = b.Write("", new Vector3(shF, 3.27f, rz - 0.1f), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            // and under that, what kind of land it has: normal, flat, a water world
            wType = b.Write("", new Vector3(shF, 3.12f, rz - 0.1f), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            // their arrows, each fixed in place a little way out either side (so they don't move as the words change)
            const float ArrowOut = 0.72f;   // (out past the widest: "\u2248  WATER WORLD")
            MenuBackdrop.WallText Arrow(string a, float y, float side) => b.Write(a, new Vector3(shF, y, rz - 0.1f + side * ArrowOut), Vector3.right, 0.13f, TextAnchor.MiddleCenter);
            wModeL = Arrow("<", 3.42f, -1f); wModeR = Arrow(">", 3.42f, 1f);
            wSizeL = Arrow("<", 3.27f, -1f); wSizeR = Arrow(">", 3.27f, 1f);
            wTypeL = Arrow("<", 3.12f, -1f); wTypeR = Arrow(">", 3.12f, 1f);
            fixedArrows = new[] { wModeL, wModeR, wSizeL, wSizeR, wTypeL, wTypeR };
            // NAME and SEED side by side under NEW WORLD, what's typed in each running down the
            // wall under it a letter (or sign) to a line; reroll just to the right of SEED
            wName = b.Write("NAME", new Vector3(shF, SeedTopY, rz - 0.45f), Vector3.right, SeedLineH, TextAnchor.UpperCenter);
            wWorld = b.Write("SEED", new Vector3(shF, SeedTopY, rz + 0.25f), Vector3.right, SeedLineH, TextAnchor.UpperCenter);
            wReroll = b.Write("reroll", new Vector3(shF, SeedTopY - SeedLineH * 0.55f, rz + 0.58f), Vector3.right, 0.12f, TextAnchor.MiddleLeft);
            // and one just to the left of NAME
            wNameReroll = b.Write("reroll", new Vector3(shF, SeedTopY - SeedLineH * 0.55f, rz - 0.78f), Vector3.right, 0.12f, TextAnchor.MiddleRight);
            // over the mouth of the crossing tunnel on the left wall
            wBegin = b.Write("BEGIN", new Vector3(MenuBackdrop.CrossShaftX + 1f, 2.45f, shL), Vector3.forward, 0.24f, TextAnchor.MiddleCenter);
            // low in the middle of the same wall: the way back
            wBack = b.Write("BACK", new Vector3(shF, -0.5f, (shL + shR) * 0.5f), Vector3.right, 0.18f, TextAnchor.MiddleCenter);
            // choosing order: the new world first, then BACK, then the slots with their arrows
            var shaftList = new System.Collections.Generic.List<MenuBackdrop.WallText> { wMode, wSize, wType, wName, wNameReroll, wWorld, wReroll, wBegin, wBack, wUp };
            shaftList.AddRange(wSlots);
            shaftList.Add(wDown);
            shaftList.Add(wDelete);
            stairItems = shaftList.ToArray();
            var extras = new System.Collections.Generic.List<MenuBackdrop.WallText>(fixedArrows);
            extras.AddRange(wSlotInfo);
            extras.AddRange(wSlotLines);
            wallExtras = extras.ToArray();

            // --- the stairs (you face down them, towards +x)
            float sNear = MenuBackdrop.SideNearWallZ, sFar = MenuBackdrop.SideFarWallZ;
            // left wall (the far side of the side tunnel), running away from you
            wMultiTitle = b.Write(ForgottenScript.MultiplayerSign + "  MULTIPLAYER", new Vector3(3.8f, 1.35f, sFar), Vector3.back, 0.2f, TextAnchor.MiddleLeft);
            wNoOne = b.Write("there is no one else down here", new Vector3(3.8f, 1.07f, sFar), Vector3.back, 0.11f, TextAnchor.MiddleLeft);
            // right wall, the lines ending near you
            wJoin = b.Write("JOIN A WORLD", new Vector3(3.8f, 1.3f, sNear), Vector3.forward, 0.17f, TextAnchor.MiddleRight);
            wHost = b.Write("OPEN YOUR WORLD", new Vector3(3.8f, 1.0f, sNear), Vector3.forward, 0.17f, TextAnchor.MiddleRight);
            // on the floor before the stairs: the way back
            wMultiBack = b.Write("BACK", new Vector3(4.6f, 0f, mid), Vector3.up, 0.2f, TextAnchor.MiddleCenter, Vector3.right);
            multiItems = new[] { wJoin, wHost, wMultiBack };

            headings = new[] { wTitle, wWhisper, wSaves, wNewWorld, wMultiTitle, wNoOne };
            // the small writing under the headings starts in the Forgotten script
            wWhisper.Scripted = wNoOne.Scripted = true;
            wWhisper.Decode(); wNoOne.Decode();
        }

        // ------------------------------------------------------------------ the settings on the tree
        // Out of the tunnel, by a tree in the real world: the settings are carved in its trunk.
        MenuBackdrop.WallText[] treeLines;   // SETTINGS, the four settings, BACK, then the time of day lower down
        float windHeld;                      // how long A / D has been held on the time (holding winds it)
        int treeVersion = -1;
        bool TreeSettings => page == Page.Settings && settingsFrom == Page.Title && backdrop != null && backdrop.Ready && backdrop.TreeReady;

        void UpdateTreeSettings()
        {
            if (treeLines != null && (backdrop.TreeVersion != treeVersion))
            {
                foreach (var w in treeLines) Destroy(w.renderer.gameObject);
                foreach (var b in treeBars) if (b != null) Destroy(b.root);
                Destroy(pageLeft.renderer.gameObject); Destroy(pageRight.renderer.gameObject);
                Destroy(scrollUp.renderer.gameObject); Destroy(scrollDown.renderer.gameObject);
                treeLines = null;
            }
            bool on = TreeSettings;
            if (treeLines == null)
            {
                if (!on) return;
                treeVersion = backdrop.TreeVersion;
                // up the trunk, above your eyes: SETTINGS, and under it the page you're on between
                // two arrows; that page's settings below (each slider with its bar under it); BACK
                // at the tree's foot, DEFAULT round on its right side
                treeLines = new MenuBackdrop.WallText[ChoiceCount + 1];
                treeBars = new MenuBackdrop.WallBar[ChoiceCount];
                treeLines[0] = backdrop.WriteOnTree("SETTINGS", 2.46f, 0.11f);
                pageLeft = backdrop.WriteOnTree("<", PagerY, 0.1f);
                pageRight = backdrop.WriteOnTree(">", PagerY, 0.1f);
                scrollUp = backdrop.WriteOnTree("\u25B2", FirstSettingY + 0.12f, 0.06f);
                scrollDown = backdrop.WriteOnTree("\u25BC", LowestSettingY - 0.03f, 0.06f);
                var lp = pageLeft.mesh.transform.localPosition; lp.x += 0.4f; pageLeft.mesh.transform.localPosition = lp;   // (+x is your left, looking at the trunk)
                var rp = pageRight.mesh.transform.localPosition; rp.x -= 0.4f; pageRight.mesh.transform.localPosition = rp;
                for (int i = 0; i < ChoiceCount; i++)
                {
                    if (i == ChoiceDefault) { treeLines[i + 1] = backdrop.WriteOnTreeSide("DEFAULT", 1.9f, 0.15f); continue; }
                    if (i == ChoiceBack) { treeLines[i + 1] = backdrop.WriteOnTree("BACK", 0.4f, 0.1f); continue; }
                    if (i == ChoicePage) { treeLines[i + 1] = backdrop.WriteOnTree("", PagerY, 0.08f); continue; }
                    // the page's settings are written at the foot and moved up into their places
                    bool isKey = i >= ChoiceKey0 && i < ChoiceKey0 + KeyCount;
                    treeLines[i + 1] = backdrop.WriteOnTree("", 0f, isKey ? 0.062f : 0.07f);
                    if (i == ChoiceSens || i == ChoiceFov || i == ChoiceFps || i == ChoiceRes || i == ChoiceTime || i == ChoiceAA || i == ChoiceHud)
                        treeBars[i] = backdrop.BarOnTree(-0.085f, 0.8f, 0.03f);
                }
                lineFoot = treeLines[1 + ChoiceSens].mesh.transform.localPosition.y;
            }
            // the page scrolls when it has more than fits between the arrows and the time: by the
            // mouse wheel, the little arrows at either end, or walking off its first or last line
            var here = PageChoices[treePage];
            if (on)
            {
                var kbd0 = Keyboard.current;
                bool up = kbd0 != null && (kbd0.upArrowKey.wasPressedThisFrame || kbd0.wKey.wasPressedThisFrame);
                bool down = kbd0 != null && (kbd0.downArrowKey.wasPressedThisFrame || kbd0.sKey.wasPressedThisFrame);
                if (rebinding < 0)
                {
                    if (down && selectedBefore == shownCount && shownFrom + shownCount < here.Length) { pageScroll++; selected = shownCount; }
                    if (up && selectedBefore == 1 && pageScroll > 0) { pageScroll--; selected = 1; }
                    var wheelMouse = Mouse.current;
                    if (wheelMouse != null)
                    {
                        float wheel = wheelMouse.scroll.ReadValue().y;
                        if (wheel < -0.1f) pageScroll++; else if (wheel > 0.1f) pageScroll--;
                        if (wheelMouse.leftButton.wasPressedThisFrame)
                        {
                            var mp0 = wheelMouse.position.ReadValue();
                            if (scrollUp.Hit(backdrop.Cam, mp0)) pageScroll--;
                            if (scrollDown.Hit(backdrop.Cam, mp0)) pageScroll++;
                        }
                    }
                }
            }
            // which of the page's settings fit, from the scroll on down
            pageScroll = Mathf.Clamp(pageScroll, 0, Mathf.Max(0, here.Length - 1));
            float room = FirstSettingY - LowestSettingY;
            int fits = 0; float used = 0f;
            for (int k = pageScroll; k < here.Length; k++)
            {
                float h = treeBars[here[k]] != null ? SettingStep : KeyStep;
                if (fits > 0 && used + h > room) break;
                used += h; fits++;
            }
            // (no scrolling past the point where the last ones fill the space)
            while (pageScroll > 0)
            {
                float h = treeBars[here[pageScroll - 1]] != null ? SettingStep : KeyStep;
                if (used + h > room) break;
                pageScroll--; used += h; fits++;
            }
            shownFrom = pageScroll; shownCount = fits;
            // which choices show: the pager, the page's settings that fit, the time, BACK and DEFAULT
            treeOrder.Clear();
            treeOrder.Add(ChoicePage);
            for (int k = 0; k < fits; k++) treeOrder.Add(here[shownFrom + k]);
            treeOrder.Add(ChoiceTime); treeOrder.Add(ChoiceBack); treeOrder.Add(ChoiceDefault);
            scrollUp.Visible = on && shownFrom > 0;
            scrollDown.Visible = on && shownFrom + fits < here.Length;
            for (int i = 0; i < ChoiceCount; i++)
            {
                bool shown = on && treeOrder.Contains(i);
                treeLines[i + 1].Visible = shown;
                if (treeBars[i] != null) treeBars[i].Visible = shown;
            }
            treeLines[0].Visible = pageLeft.Visible = pageRight.Visible = on;
            if (!on) return;
            // this page's settings in their places, top to bottom
            float y = FirstSettingY;
            for (int k = shownFrom; k < shownFrom + shownCount; k++)
            {
                var t = treeLines[here[k] + 1].mesh.transform;
                var p = t.localPosition; p.y = lineFoot + y; t.localPosition = p;
                if (treeBars[here[k]] != null) treeBars[here[k]].root.transform.localPosition = new Vector3(0f, y, 0f);
                y -= treeBars[here[k]] != null ? SettingStep : KeyStep;   // (a slider takes more room than a key)
            }
            // the time of day, on every page, low on the trunk just above BACK
            {
                var t = treeLines[ChoiceTime + 1].mesh.transform;
                var p = t.localPosition; p.y = lineFoot + TimeY; t.localPosition = p;
                treeBars[ChoiceTime].root.transform.localPosition = new Vector3(0f, TimeY, 0f);
            }

            int fps = MaxFps;
            int fpsAt = Mathf.Max(0, System.Array.IndexOf(FpsChoices, fps));
            treeLines[1 + ChoicePage].Text = PageNames[treePage];
            treeLines[1 + ChoiceSens].Text = "SENSITIVITY   " + (Sensitivity / 0.1f).ToString("0.00") + "x";
            treeLines[1 + ChoiceFov].Text = "FIELD OF VIEW   " + Mathf.RoundToInt(Fov) + "°";
            treeLines[1 + ChoiceFps].Text = "FRAME CAP   " + (fps > 0 ? fps.ToString() : "NONE");
            treeLines[1 + ChoiceFull].Text = "FULLSCREEN   " + (Screen.fullScreen ? "ON" : "OFF");
            treeLines[1 + ChoiceTime].Text = "TIME   " + ClockText();
            var sizes = Resolutions();
            int resAt = ResolutionIndex(sizes);
            treeLines[1 + ChoiceRes].Text = "RESOLUTION   " + (sizes.Count > 0 ? sizes[resAt].x + " x " + sizes[resAt].y : Screen.width + " x " + Screen.height);
            treeLines[1 + ChoiceVsync].Text = "VSYNC   " + (VSync ? "ON" : "OFF");
            treeLines[1 + ChoiceAA].Text = "ANTI-ALIASING   " + AaNames[AntiAliasing];
            treeLines[1 + ChoiceHud].Text = "HUD SIZE   " + Mathf.RoundToInt(HudSize.Scale * 100f) + "%";
            for (int a = 0; a < KeyCount; a++)
                treeLines[1 + ChoiceKey0 + a].Text = GameKeys.Names[a] + "   " + (rebinding == a ? "PRESS A KEY" : GameKeys.Label((GameKeys.Action)a));

            // choosing: W / S or the mouse; A / D steps a slider (or held, winds the time) or turns
            // the page; the bars can be clicked or dragged, the arrows clicked
            itemCount = treeOrder.Count;
            selected = Mathf.Clamp(selected, 0, itemCount - 1);
            int change = adjust;
            int turn = 0;   // pages to turn
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var mp = mouse.position.ReadValue();
                bool moved = (mp - lastWallMouse).sqrMagnitude > 1f;
                lastWallMouse = mp;
                if (moved) usingKeys = false;
                if (!mouse.leftButton.isPressed) treeDrag = -1;
                if (treeDrag >= 0 && treeBars[treeDrag] != null)
                {
                    treeBars[treeDrag].Hit(backdrop.Cam, mp, out float f);
                    SetChoice(treeDrag, f);
                }
                else
                    for (int k = 0; k < treeOrder.Count; k++)
                    {
                        int i = treeOrder[k];
                        float f = 0f;
                        bool onBar = treeBars[i] != null && treeBars[i].Hit(backdrop.Cam, mp, out f);
                        bool onLeft = i == ChoicePage && pageLeft.Hit(backdrop.Cam, mp);
                        bool onRight = i == ChoicePage && pageRight.Hit(backdrop.Cam, mp);
                        if (!onBar && !onLeft && !onRight && !treeLines[i + 1].Hit(backdrop.Cam, mp)) continue;
                        if (moved) selected = k;
                        if (mouse.leftButton.wasPressedThisFrame)
                        {
                            selected = k;
                            if (onBar) { treeDrag = i; SetChoice(i, f); Forgotten.Player.MenuSounds.Choose(true); }
                            else if (onLeft) turn = -1;
                            else if (onRight || i == ChoicePage) turn = 1;
                            else if (treeBars[i] == null) activate = true;
                        }
                        break;
                    }
            }
            int sel = treeOrder[selected];
            bool chose = activate;   // (Enter or a click, not A / D)
            if (chose || change != 0 || turn != 0) Forgotten.Player.MenuSounds.Choose(true);   // (the knife into the bark)
            if (activate && (sel == ChoiceFps || sel == ChoiceRes || sel == ChoiceFull || sel == ChoiceVsync || sel == ChoiceAA || sel == ChoiceBack || sel == ChoiceDefault || sel == ChoicePage)) change = 1;
            if (chose && sel >= ChoiceKey0 && sel < ChoiceKey0 + KeyCount && rebinding < 0) StartRebind(sel - ChoiceKey0);   // a control: wait for its new key
            // the time: a press steps an hour; held, it winds on (or back) quickly
            var kbd = Keyboard.current;
            if (sel == ChoiceTime && kbd != null && world != null)
            {
                float dir = (kbd.dKey.isPressed || kbd.rightArrowKey.isPressed ? 1f : 0f) - (kbd.aKey.isPressed || kbd.leftArrowKey.isPressed ? 1f : 0f);
                windHeld = dir != 0f ? windHeld + Time.unscaledDeltaTime : 0f;
                if (windHeld > 0.35f) SetTime(world.timeOfDay + dir * Time.unscaledDeltaTime / 8f); // (three hours a second)
            }
            else windHeld = 0f;
            if (change != 0)
                switch (sel)
                {
                    case ChoicePage: if (turn == 0) turn = change; break;
                    case ChoiceSens: Sensitivity = Mathf.Clamp(Sensitivity + change * 0.01f, 0.02f, 0.4f); ApplySettings(); break;
                    case ChoiceFov: Fov = Mathf.Clamp(Fov + change * 5f, 50f, 100f); ApplySettings(); break;
                    case ChoiceFps:
                        MaxFps = FpsChoices[(fpsAt + change + FpsChoices.Length) % FpsChoices.Length];
                        ApplySettings(); break;
                    case ChoiceFull: Screen.fullScreen = !Screen.fullScreen; break;
                    case ChoiceVsync: VSync = !VSync; ApplySettings(); break;
                    case ChoiceAA: AntiAliasing = (AntiAliasing + change + AaNames.Length) % AaNames.Length; ApplySettings(); break;
                    case ChoiceHud: HudSize.Scale = HudSize.Scale + change * 0.1f; break;
                    case ChoiceRes: if (sizes.Count > 0) SetResolution(sizes[(resAt + change + sizes.Count) % sizes.Count]); break;
                    case ChoiceTime: if (world != null) SetTime(world.timeOfDay + change / 24f); break;
                    case ChoiceBack: PlayerPrefs.Save(); GoTo(settingsFrom); break;
                    case ChoiceDefault: if (chose) DefaultPage(treePage); break;   // (just this page's settings)
                }
            if (turn != 0) { treePage = (treePage + turn + PageNames.Length) % PageNames.Length; pageScroll = 0; } // (the arrows stay chosen)
            activate = false; adjust = 0;
            if (page != Page.Settings) return; // (just gone back)

            // carved into the bark: dark, the chosen line pale; the bars a dark groove, filled pale
            var bark = new Color(0.2f, 0.15f, 0.11f, 1f);
            var pale = new Color(0.95f, 0.88f, 0.72f, 1f);
            treeLines[0].Color = new Color(0.16f, 0.12f, 0.09f, 1f);
            // each line lights as the mouse comes near and fades back to dark as it leaves (by keys:
            // the chosen one); the faint light on the bark goes to the brightest
            var mposT = mouse != null ? mouse.position.ReadValue() : new Vector2(-9999f, -9999f);
            MenuBackdrop.WallText brightestT = null; float bestT = 0.02f;
            for (int i = 0; i < ChoiceCount; i++)
            {
                var line = treeLines[i + 1];
                float k = line.renderer != null && line.renderer.gameObject.activeInHierarchy ? Shine(line, mposT, i == sel || treeDrag == i) : 0f;
                line.Color = Color.Lerp(bark, pale, k);
                if (k > bestT) { bestT = k; brightestT = line; }
            }
            if (brightestT != null) backdrop.Glow(brightestT, bestT);
            float pageShine = Mathf.Max(Shine(pageLeft, mposT, sel == ChoicePage), Shine(pageRight, mposT, sel == ChoicePage));
            pageLeft.Color = pageRight.Color = Color.Lerp(bark, pale, pageShine);
            scrollUp.Color = scrollDown.Color = bark;
            var fill = new float[ChoiceCount];
            fill[ChoiceSens] = Mathf.InverseLerp(0.02f, 0.4f, Sensitivity);
            fill[ChoiceFov] = Mathf.InverseLerp(50f, 100f, Fov);
            fill[ChoiceFps] = fpsAt / (float)(FpsChoices.Length - 1);
            fill[ChoiceRes] = sizes.Count > 1 ? resAt / (float)(sizes.Count - 1) : 1f;
            fill[ChoiceTime] = world != null ? world.timeOfDay : 0f;
            fill[ChoiceAA] = AntiAliasing / (float)(AaNames.Length - 1);
            fill[ChoiceHud] = Mathf.InverseLerp(HudSize.Min, HudSize.Max, HudSize.Scale);
            for (int i = 0; i < ChoiceCount; i++)
                if (treeBars[i] != null)
                    treeBars[i].Set(fill[i], new Color(0.09f, 0.07f, 0.05f, 1f), i == sel ? pale : new Color(0.55f, 0.47f, 0.36f, 1f));
        }

        // the choices on the tree
        // (then one for each control's key: ChoiceKey0 + the action)
        const int ChoiceSens = 0, ChoiceFov = 1, ChoiceFps = 2, ChoiceFull = 3, ChoiceRes = 4, ChoiceTime = 5, ChoiceBack = 6, ChoiceDefault = 7, ChoicePage = 8,
                  ChoiceKey0 = 9, KeyCount = 14, ChoiceVsync = ChoiceKey0 + KeyCount, ChoiceAA = ChoiceVsync + 1, ChoiceHud = ChoiceAA + 1, ChoiceCount = ChoiceHud + 1;
        static int KeyChoice(GameKeys.Action a) => ChoiceKey0 + (int)a;
        // its pages, and the settings on each
        static readonly string[] PageNames = { "CONTROLS", "DISPLAY" };
        static readonly int[][] PageChoices =
        {
            new[] { ChoiceSens, KeyChoice(GameKeys.Action.Forward), KeyChoice(GameKeys.Action.Back), KeyChoice(GameKeys.Action.Left),
                    KeyChoice(GameKeys.Action.Right), KeyChoice(GameKeys.Action.Jump), KeyChoice(GameKeys.Action.Crouch),
                    KeyChoice(GameKeys.Action.LieDown), KeyChoice(GameKeys.Action.Torch), KeyChoice(GameKeys.Action.Inventory), KeyChoice(GameKeys.Action.Drop), KeyChoice(GameKeys.Action.Ready),
                    KeyChoice(GameKeys.Action.LeanLeft), KeyChoice(GameKeys.Action.LeanRight), KeyChoice(GameKeys.Action.Pause) },
            new[] { ChoiceFov, ChoiceFps, ChoiceVsync, ChoiceFull, ChoiceRes, ChoiceAA, ChoiceHud },
        };
        // up from the tree's foot: the arrows, the page's settings (from FirstSettingY down to
        // LowestSettingY, scrolling if there are more), and the time
        const float PagerY = 2.24f, FirstSettingY = 1.98f, LowestSettingY = 0.92f, SettingStep = 0.24f, KeyStep = 0.15f, TimeY = 0.72f;
        int pageScroll, shownFrom, shownCount;
        MenuBackdrop.WallText scrollUp, scrollDown;

        // DEFAULT puts back just the settings on the page you're on.
        void DefaultPage(int p)
        {
            foreach (int c in PageChoices[p])
            {
                if (c == ChoiceSens) PlayerPrefs.DeleteKey(SensKey);
                else if (c == ChoiceFov) PlayerPrefs.DeleteKey(FovKey);
                else if (c == ChoiceFps) PlayerPrefs.DeleteKey(FpsKey);
                else if (c == ChoiceVsync) PlayerPrefs.DeleteKey(VSyncKey);
                else if (c == ChoiceAA) PlayerPrefs.DeleteKey(AaKey);
                else if (c == ChoiceHud) HudSize.Reset();
                else if (c >= ChoiceKey0 && c < ChoiceKey0 + KeyCount) GameKeys.Reset((GameKeys.Action)(c - ChoiceKey0));
            }
            PlayerPrefs.Save();
            ApplySettings();
        }
        int treePage;
        MenuBackdrop.WallText pageLeft, pageRight;
        float lineFoot;   // a setting line's height when written at the foot (they're moved up from there)
        readonly System.Collections.Generic.List<int> treeOrder = new System.Collections.Generic.List<int>();

        // The screen sizes this display offers (each once, smallest first).
        static System.Collections.Generic.List<Vector2Int> Resolutions()
        {
            var list = new System.Collections.Generic.List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (!list.Contains(v)) list.Add(v);
            }
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        // The one nearest the size the game is now.
        static int ResolutionIndex(System.Collections.Generic.List<Vector2Int> sizes)
        {
            int best = 0; long bestD = long.MaxValue;
            for (int i = 0; i < sizes.Count; i++)
            {
                long dx = sizes[i].x - Screen.width, dy = sizes[i].y - Screen.height, d = dx * dx + dy * dy;
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        // (Unity remembers the size itself for next time; in the editor it can't be changed.)
        static void SetResolution(Vector2Int v)
        {
            if (v.x != Screen.width || v.y != Screen.height) Screen.SetResolution(v.x, v.y, Screen.fullScreenMode);
        }
        MenuBackdrop.WallBar[] treeBars;
        int treeDrag = -1;                   // the bar being dragged

        // A slider's bar set from where along it you clicked or dragged (0..1).
        void SetChoice(int i, float f)
        {
            switch (i)
            {
                case ChoiceSens: Sensitivity = Mathf.Lerp(0.02f, 0.4f, f); ApplySettings(); break;
                case ChoiceFov: Fov = Mathf.Round(Mathf.Lerp(50f, 100f, f)); ApplySettings(); break;
                case ChoiceFps:
                    int k = Mathf.Clamp(Mathf.RoundToInt(f * (FpsChoices.Length - 1)), 0, FpsChoices.Length - 1);
                    if (MaxFps != FpsChoices[k]) { MaxFps = FpsChoices[k]; ApplySettings(); }
                    break;
                case ChoiceTime: if (world != null) world.timeOfDay = Mathf.Clamp(f, 0f, 0.9999f); break;
                case ChoiceHud: HudSize.Scale = Mathf.Lerp(HudSize.Min, HudSize.Max, f); break;
                case ChoiceAA:
                    int aa = Mathf.Clamp(Mathf.RoundToInt(f * (AaNames.Length - 1)), 0, AaNames.Length - 1);
                    if (aa != AntiAliasing) { AntiAliasing = aa; ApplySettings(); }
                    break;
                case ChoiceRes:
                    var sizes = Resolutions();
                    if (sizes.Count > 0) SetResolution(sizes[Mathf.Clamp(Mathf.RoundToInt(f * (sizes.Count - 1)), 0, sizes.Count - 1)]);
                    break;
            }
        }

        // Like the game's own time keys: past midnight is the next day (the moon's phase follows).
        void SetTime(float t)
        {
            while (t >= 1f) { t -= 1f; world.dayCount++; }
            while (t < 0f) { t += 1f; world.dayCount--; }
            world.timeOfDay = t;
        }

        string ClockText()
        {
            if (world == null) return "";
            float hours = world.timeOfDay * 24f;
            int h = Mathf.FloorToInt(hours) % 24, m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) * 60f);
            return h == 12 && m < 5 ? "NOON" : h == 0 && m < 5 ? "MIDNIGHT" : $"{(h % 12 == 0 ? 12 : h % 12)}:{m:00} {(h < 12 ? "AM" : "PM")}";
        }

        int lastSeenSpot = 0;
        System.Collections.Generic.IEnumerable<MenuBackdrop.WallText> WritingAt(int spot)
        {
            var items = spot == 0 ? junctionItems : spot == 1 ? stairItems : spot == 2 ? multiItems : null;
            if (items == null) yield break;
            foreach (var w in items) yield return w;
            if (spot == 0) { yield return wTitle; yield return wWhisper; }
            if (spot == 1) { yield return wSaves; yield return wNewWorld; }
            if (spot == 2) { yield return wMultiTitle; yield return wNoOne; }
        }

        // ---- the small flat writing (hints, notes, the lines under titles): in signs at first
        float pageShownAt, noteShownAt;
        string lastNote;
        string Sc(string s) => ForgottenScript.Show(s, Time.unscaledTime - pageShownAt);
        string Note(string s)
        {
            if (s != lastNote) { lastNote = s; noteShownAt = Time.unscaledTime; }
            return ForgottenScript.Show(s, Time.unscaledTime - noteShownAt);
        }


        // ---- changing a control's key
        int rebinding = -1;      // the action waiting for its new key (-1: none)
        int rebindFrame;

        void StartRebind(int action) { rebinding = action; rebindFrame = Time.frameCount; }

        // True while waiting for a key (this frame's keys are used up by it).
        bool CatchKey(Keyboard kb)
        {
            if (rebinding < 0) return false;
            if (kb == null || Time.frameCount <= rebindFrame) return true;   // (not the key that started it)
            if (kb.escapeKey.wasPressedThisFrame) { rebinding = -1; return true; }   // keep the old key
            foreach (var k in kb.allKeys)
                if (k != null && k.wasPressedThisFrame && k.keyCode != Key.None)
                {
                    GameKeys.Set((GameKeys.Action)rebinding, k.keyCode);
                    rebinding = -1;
                    break;
                }
            return true;
        }

        void UpdateWallMenu(Keyboard kb)
        {
            if (backdrop == null || !backdrop.Ready) { junctionItems = null; return; }
            // leaving: nothing more can be chosen; once the view is gone into the dark, close
            if (backdrop.LeaveProgress > 0f)
            {
                activate = false;
                if (backdrop.LeaveProgress >= 1f) Leave();
                return;
            }
            // beginning: down the tunnel into the light, then into the game
            if (backdrop.BeginProgress > 0f)
            {
                activate = false;
                if (backdrop.BeginProgress >= 1f) { if (chosenSlot >= 0 && beginSave != null) OpenSlot(chosenSlot, beginSave); else Enter(); }   // (the chosen kept world - read before setting off - or the new one)
                return;
            }
            if (junctionItems == null) BuildWallMenu();
            ShowSlotNames();   // (always - so they're there on the way over, not "- empty -")
            // out in the open: the settings are here
            if (backdrop.Spot == 3 && page == Page.Title) { settingsFrom = Page.Title; GoTo(Page.Settings); }
            UpdateTreeSettings();
            bool show = page == Page.Title && !backdrop.InWorld; // (down in the real world the writing deep in the tunnel mustn't show)
            foreach (var w in headings) w.Visible = show;
            foreach (var w in junctionItems) w.Visible = show;
            foreach (var w in stairItems) w.Visible = show;
            foreach (var w in multiItems) w.Visible = show;
            if (wallExtras != null) foreach (var w in wallExtras) w.Visible = show;
            // the writing where the view is going shows in signs on the way, and turns back into
            // letters once it's there
            int heading = backdrop.Spot < 0 ? -1 : backdrop.Spot;
            if (heading != lastSeenSpot)
            {
                if (heading < 0)
                {
                    // on the way back to the junction: a new line under the title
                    if (backdrop.Heading == 0 && Whispers.Length > 1)
                    {
                        string was = whisper;
                        while (whisper == was) whisper = Whispers[Random.Range(0, Whispers.Length)];
                        wWhisper.Text = whisper;
                    }
                    foreach (var w in WritingAt(backdrop.Heading)) w.Hold();
                }
                else foreach (var w in WritingAt(heading)) w.Decode();
                lastSeenSpot = heading;
            }
            if (!show) return;
            ShowArrows();

            // the colours, wherever the view is
            var dim = new Color(0.55f, 0.53f, 0.5f, 1f);
            var lit = new Color(0.98f, 0.9f, 0.74f, 1f);
            wTitle.Color = new Color(0.8f, 0.76f, 0.68f, flicker);
            wWhisper.Color = new Color(0.5f, 0.48f, 0.45f, 0.8f + 0.2f * flicker);
            wMultiTitle.Color = new Color(0.8f, 0.76f, 0.68f, 1f);
            wSaves.Color = wNewWorld.Color = new Color(0.72f, 0.69f, 0.63f, 1f);
            wNoOne.Color = new Color(0.42f, 0.4f, 0.38f, 0.8f + 0.2f * flicker);

            // on the way between the two: nothing can be chosen
            int spot = backdrop.Spot;
            if (spot != lastSpot) { selected = 0; lastSpot = spot; }
            var items = spot == 0 ? junctionItems : spot == 1 ? stairItems : spot == 2 ? multiItems : null;
            foreach (var w in junctionItems) w.Color = dim;
            foreach (var w in stairItems) w.Color = dim;
            foreach (var w in multiItems) w.Color = dim;
            if (items == null) { activate = false; return; }

            itemCount = items.Length;
            selected = Mathf.Clamp(selected, 0, itemCount - 1);

            // the mouse: pointing at a line chooses it, clicking uses it
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var mp = mouse.position.ReadValue();
                bool moved = (mp - lastWallMouse).sqrMagnitude > 1f;
                lastWallMouse = mp;
                if (moved) usingKeys = false;
                int hover = -1;
                for (int i = 0; i < items.Length; i++)
                    if (items[i].Hit(backdrop.Cam, mp)) { hover = i; if (moved) selected = i; break; }
                if (hover >= 0 && mouse.leftButton.wasPressedThisFrame) { selected = hover; activate = true; }
                // (the fixed arrows: pointing at one chooses its line, clicking steps it back or on)
                if (hover < 0 && spot == 1 && fixedArrows != null)
                    for (int a = 0; a < fixedArrows.Length; a++)
                    {
                        if (!fixedArrows[a].Hit(backdrop.Cam, mp)) continue;
                        int line = a / 2 == 0 ? ItemMode : a / 2 == 1 ? ItemSize : ItemType;
                        if (moved) selected = line;
                        if (mouse.leftButton.wasPressedThisFrame) { selected = line; adjust = a % 2 == 0 ? -1 : 1; }
                        break;
                    }
                // (clicking the NEW WORLD heading chooses a new world for BEGIN)
                if (hover < 0 && spot == 1 && mouse.leftButton.wasPressedThisFrame && wNewWorld != null && wNewWorld.Hit(backdrop.Cam, mp)) { ChooseNewWorld(); Forgotten.Player.MenuSounds.Choose(false); }
            }
            // a line used (or stepped with A / D): a blade drawn along its cut - BEGIN cut deep (MenuSounds)
            if (activate || (adjust != 0 && ((spot == 1 && (selected == ItemType || selected == ItemSize || selected == ItemMode)) || (spot == 2 && selected == 0))))
                Forgotten.Player.MenuSounds.Choose(false, activate && spot == 1 && selected == ItemBegin);
            if (kb != null && SeedFocused && kb.backspaceKey.wasPressedThisFrame && seedText.Length > 0)
            { seedText = seedText.Substring(0, seedText.Length - 1); Forgotten.Player.MenuSounds.Rub(); }
            if (kb != null && NameFocused && kb.backspaceKey.wasPressedThisFrame && nameText.Length > 0)
            { nameText = nameText.Substring(0, nameText.Length - 1); Forgotten.Player.MenuSounds.Rub(); }
            // the mouse wheel scrolls the saved worlds
            if (spot == 1 && mouse != null)
            {
                float wheel = mouse.scroll.ReadValue().y;
                if (wheel > 0.1f) ScrollSlots(-1); else if (wheel < -0.1f) ScrollSlots(1);
            }
            // walking off the top or bottom slot with the keys scrolls the list (until its end,
            // then on to the arrow)
            if (spot == 1 && kb != null)
            {
                bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
                bool down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
                if (up && selectedBefore == ItemFirstSlot && slotTop > 0) { ScrollSlots(-1); selected = ItemFirstSlot; }
                if (down && selectedBefore == ItemDown - 1 && slotTop < SaveSlots - SlotsShown) { ScrollSlots(1); selected = ItemDown - 1; }
            }
            // round a corner, ` or Esc goes back to the junction
            if (spot > 0 && kb != null && (GameKeys.Pressed(GameKeys.Action.Pause) || kb.escapeKey.wasPressedThisFrame)) { backdrop.GoToJunction(); activate = false; }

            bool blink = Mathf.Repeat(Time.unscaledTime, 1f) < 0.55f;
            // the seed is always in signs, running down the wall a sign to a line
            var sealedSeed = ForgottenScript.Sealed(seedText);
            var column = new System.Text.StringBuilder("SEED");
            foreach (char c in sealedSeed) column.Append('\n').Append(c);
            column.Append('\n').Append(SeedFocused && blink ? "_" : " ");
            wWorld.Text = column.ToString();
            // a world always has a name: left empty once you move off NAME, it gets one
            if (!NameFocused && nameText.Trim().Length == 0) nameText = RandomWorldName("");
            var nameColumn = new System.Text.StringBuilder("NAME");
            // (the name, like the seed, is always in signs)
            foreach (char c in nameText.Length > 0 || NameFocused ? ForgottenScript.Sealed(nameText) : "-") nameColumn.Append('\n').Append(c);
            nameColumn.Append('\n').Append(NameFocused && blink ? "_" : " ");
            wName.Text = nameColumn.ToString();
            wMode.Text = ModeSigns[modeChoice] + "  " + Modes[modeChoice];   // (its arrows are fixed either side: wModeL, wModeR)
            // the stairs: friends on Steam with a world open (looked for every couple of seconds)
            if (spot == 2)
            {
                if (Time.unscaledTime >= nextFriendScan)
                {
                    nextFriendScan = Time.unscaledTime + 2f;
                    openWorlds.Clear();
                    openWorlds.AddRange(SteamLink.FriendsHosting());
                    openPick = Mathf.Clamp(openPick, 0, Mathf.Max(0, openWorlds.Count - 1));
                }
                if (selected == 0 && adjust != 0 && openWorlds.Count > 1)
                {
                    openPick = (openPick + adjust + openWorlds.Count) % openWorlds.Count;
                    adjust = 0;
                }
                wJoin.Text = openWorlds.Count == 0 ? "JOIN A WORLD"
                           : (openWorlds.Count > 1 ? "<  " : "") + "JOIN " + openWorlds[openPick].owner.ToUpperInvariant() + (openWorlds.Count > 1 ? "  >" : "");
            }
            // (with their signs in front, as the mode has - the same ones the kept worlds show: 2026-11-02 18:30)
            wSize.Text = SizeSigns[sizeChoice] + "  " + SizeNames[sizeChoice];
            wType.Text = TypeSigns[Mathf.Clamp(typeChoice, 0, TypeSigns.Length - 1)] + "  " + TypeNames[typeChoice];
            // (the same for the type: normal, flat, water world)
            if (spot == 1 && selected == ItemType && (activate || adjust != 0))
            {
                int at = System.Array.IndexOf(TypeOrder, typeChoice); if (at < 0) at = 0;
                typeChoice = TypeOrder[(at + (adjust < 0 ? -1 : 1) + TypeOrder.Length) % TypeOrder.Length];
                activate = false; adjust = 0;
                ChooseNewWorld();   // (setting up a new world)
            }
            // (the same for the size: small, medium, large)
            if (spot == 1 && selected == ItemSize && (activate || adjust != 0))
            {
                sizeChoice = (sizeChoice + (adjust < 0 ? -1 : 1) + SizeNames.Length) % SizeNames.Length;
                activate = false; adjust = 0;
                ChooseNewWorld();   // (setting up a new world)
            }
            // (Enter, a click or D steps on through survival, passive, creative; A steps back)
            if (spot == 1 && selected == ItemMode && (activate || adjust != 0))
            {
                modeChoice = (modeChoice + (adjust < 0 ? -1 : 1) + Modes.Length) % Modes.Length;
                activate = false; adjust = 0;
                ChooseNewWorld();   // (setting up a new world)
            }
            if (chosenSlot >= 0 && !WorldSave.Exists(chosenSlot)) ChooseNewWorld();   // (gone: nothing chosen there)
            var slotDim = new Color(0.4f, 0.38f, 0.36f, 1f);
            var chosenLit = new Color(0.9f, 0.82f, 0.62f, 1f);   // (the chosen one stays lit)
            if (wSlots != null) for (int i = 0; i < wSlots.Length; i++) wSlots[i].Color = slotTop + i == chosenSlot ? chosenLit : slotDim;
            // the NEW WORLD heading is bright while a new world is what BEGIN will make
            wNewWorld.Color = chosenSlot < 0 ? new Color(0.95f, 0.88f, 0.7f, 1f) : new Color(0.45f, 0.43f, 0.4f, 1f);
            if (wDelete != null) wDelete.Text = DeleteAsking ? "FORGET IT?" : "DELETE";
            // BEGIN reads CONTINUE while a kept world is chosen (2026-11-11 01:55, user: "when u select a save the beginning become continue")
            bool goOn = chosenSlot >= 0;
            if (wBegin != null)
            {
                if (goOn != beginSaysContinue)
                {
                    beginSaysContinue = goOn;
                    // (changed again mid-way: carry on from the word it was going to)
                    beginFrom = beginTo; beginTo = goOn ? "CONTINUE" : "BEGIN";
                    beginMorphAt = Time.unscaledTime; beginMorphing = true;
                }
                if (beginMorphing)
                {
                    float mp = (Time.unscaledTime - beginMorphAt) / BeginMorphSeconds;
                    if (mp >= 1f) { beginMorphing = false; wBegin.Text = beginTo; }
                    else wBegin.Text = MorphWord(beginFrom, beginTo, mp);
                }
            }
            // an arrow fades when there's nothing more that way
            if (spot == 1) { ShowArrows(); SkipHiddenArrows(); }
            // each line lights as the mouse comes near it and fades back to dark as it leaves (or,
            // steering by keys, the chosen one is lit); the faint light on the stone goes to the
            // brightest
            var mpos = mouse != null ? mouse.position.ReadValue() : new Vector2(-9999f, -9999f);
            MenuBackdrop.WallText brightest = null; float best = 0.02f;
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i].renderer == null || !items[i].renderer.gameObject.activeInHierarchy) continue;
                float k = Shine(items[i], mpos, i == selected);
                if (k <= 0f) continue;
                int slotAt = wSlots != null ? System.Array.IndexOf(wSlots, items[i]) : -1;
                items[i].Color = Color.Lerp(slotAt >= 0 ? (slotTop + slotAt == chosenSlot ? chosenLit : slotDim) : dim, lit, k);
                if (k > best) { best = k; brightest = items[i]; }
            }
            if (brightest != null) backdrop.Glow(brightest, best);
            if (fixedArrows != null)
            {
                var lines = new[] { wMode, wSize, wType };
                for (int a = 0; a < fixedArrows.Length; a++) fixedArrows[a].mesh.color = lines[a / 2].mesh.color;
            }
            if (wSlotInfo != null)
                for (int i = 0; i < wSlotInfo.Length; i++) { var c = wSlots[i].mesh.color; wSlotInfo[i].mesh.color = new Color(c.r, c.g, c.b, c.a * 0.85f); }

            if (activate)
            {
                activate = false;
                if (spot == 0)
                    switch (selected)
                    {
                        case 0: backdrop.GoTo(1); break;                                        // round the corner to the shaft
                        case 1: backdrop.GoTo(2); break;                                        // round the other corner, to the stairs
                        case 2: backdrop.GoTo(3); break;                                        // turn round, down the tunnel to the light and out
                        case 3: backdrop.StartLeaving(); break;                                 // drift back into the dark, then go
                    }
                else if (spot == 2)
                    switch (selected)
                    {
                        case 0:   // join the friend's world showing on the wall
                            if (!SteamLink.Available) Note3("Steam isn't running");
                            else if (openWorlds.Count == 0) Note3("none of your friends has a world open");
                            else SteamLink.Join(openWorlds[Mathf.Clamp(openPick, 0, openWorlds.Count - 1)].lobby);
                            break;
                        case 1:   // a new world (as set on the new world wall), opened to friends
                            if (!SteamLink.Available) { Note3("Steam isn't running"); break; }
                            hostWhenPlaying = true;
                            Enter();
                            break;
                        case 2: backdrop.GoToJunction(); break;
                    }
                else
                    switch (selected)
                    {
                        case ItemMode: case ItemSize: case ItemType: case ItemName: case ItemSeed: ChooseNewWorld(); break;   // (changed above, or typed: a new world)
                        case ItemReroll: seedText = RandomSeedText(); ChooseNewWorld(); break;
                        case ItemNameReroll: nameText = RandomWorldName(nameText); ChooseNewWorld(); break;
                        case ItemBegin:
                            // a kept world is read before setting off: one that can't be (damaged, or kept by a
                            // newer version of the game) is said so here, rather than after the walk to the light
                            beginSave = null;
                            if (chosenSlot >= 0)
                            {
                                beginSave = world != null ? WorldSave.Read(chosenSlot, world.registry) : null;
                                if (beginSave == null) { Note3("that world can't be opened: it's damaged, or kept by a newer version of the game", 6f); break; }
                            }
                            backdrop.StartBegin();                                                  // down the tunnel to the light, then into the world
                            break;
                        case ItemBack: backdrop.GoToJunction(); break;
                        case ItemUp: ScrollSlots(-1); break;
                        case ItemDown: ScrollSlots(1); break;
                        case ItemDelete:
                            // once to ask, again (within a few seconds) to forget it for good
                            if (!CanDelete) break;
                            if (!DeleteAsking) { deleteAskUntil = Time.unscaledTime + 4f; break; }
                            string gone = WorldSave.NameIn(chosenSlot);
                            WorldSave.Delete(chosenSlot);
                            Forgotten.Player.MenuSounds.Forget();   // (its name rubbed out, stone breaking away)
                            Note3((gone.Length > 0 && gone != "-" && gone != "?" ? gone : "the world") + " is forgotten");
                            ChooseNewWorld();
                            selected = ItemBegin;
                            break;
                        default:
                            // a kept world: chosen for BEGIN (chosen again: back to a new world); an empty place: a new world
                            int slot = slotTop + selected - ItemFirstSlot;
                            if (!WorldSave.Exists(slot) || slot == chosenSlot) ChooseNewWorld();
                            else { chosenSlot = slot; deleteAskUntil = -1f; }
                            break;
                    }
            }
            adjust = 0;
        }

        void GoTo(Page p)
        {
            // leaving the settings outside: back into the tunnel and up it to the junction
            if (page == Page.Settings && p == Page.Title && backdrop != null && backdrop.Spot == 3) backdrop.GoToJunction();
            if (p != page) pageShownAt = Time.unscaledTime;
            page = p; selected = 0; activate = false; adjust = 0;
        }

        void Open(Page p)
        {
            GoTo(p);
            pageShownAt = Time.unscaledTime;   // (the writing starts in the Forgotten script)
            shown = 1f;
            IsOpen = true;
            // paused stops the world; behind the title it lives on (clouds drift, the day turns),
            // though nothing can move you until you begin
            // (while others are in the world it can't stop: it's theirs too)
            Time.timeScale = p == Page.Title || WorldNet.Online ? 1f : 0f;
            Forgotten.Player.PlayerController.SetCursorLocked(false);
            // the title screen looks down a torch-lit tunnel
            if (p == Page.Title && backdrop == null && world != null)
            {
                backdrop = new GameObject("Menu Backdrop").AddComponent<MenuBackdrop>();
                backdrop.world = world;
            }
        }

        MenuBackdrop backdrop;

        void Close()
        {
            page = Page.Hidden;
            IsOpen = false;
            if (!playing) { playing = true; nextAutosave = Time.unscaledTime + AutosaveSeconds; }
            if (backdrop != null) { Destroy(backdrop.gameObject); backdrop = null; }
            closedFrame = Time.frameCount;
            Time.timeScale = 1f;
            Forgotten.Player.PlayerController.SetCursorLocked(true);
        }

        // ------------------------------------------------------------------ actions

        void Enter()
        {
            if (backdrop != null) backdrop.Undecorate();   // (the menu's own tree, felled trees, grass and torch spot: put back as the world grew them)
            lastSeedText = seedText;
            if (nameText.Trim().Length == 0) nameText = RandomWorldName("");   // (a world always has a name)
            WorldName = nameText.Trim();
            Mode = modeChoice;
            WorldSize = sizeChoice;
            LandType = typeChoice;
            // a new world: kept in the first empty slot
            WorldSave.Pending = null;
            CurrentSlot = WorldSave.FirstEmpty();
            if (CurrentSlot < 0) Note3("every place is taken: this world won't be kept", 5f);
            int s = SeedFromText(seedText);
            // (and a different mode from the one the pack was filled for - the title's world fills it before a mode's picked: without
            // starting again a new creative world had a survival pack, no catalogue - 2026-10-26, user: "when loading in to a new
            // creative world for the first time i do not have akses to the full inventory")
            var inv = Forgotten.Player.Inventory.Instance;
            bool otherMode = inv != null && inv.SetUpCreative != Creative;
            if (world != null && (otherMode || s != world.generator.seed || world.generator.wallDistance != WallDistanceFor(sizeChoice) || (int)world.generator.worldType != typeChoice))
            {
                // a different world (seed, size, type or mode): start the scene again with it, straight into play
                pendingSeed = s;
                skipTitleOnce = true;
                Reload();
                return;
            }
            Close();
        }

        void ReturnToTitle()
        {
            SaveNow();
            SteamLink.Leave();
            CurrentSlot = -1;
            if (world != null) pendingSeed = world.generator.seed; // same world, fresh
            skipTitleOnce = false;
            Reload();
        }

        static void Reload()
        {
            Time.timeScale = 1f;
            var scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
#if UNITY_EDITOR
            else UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }

        void OnApplicationQuit() => SaveNow();

        void Leave()
        {
            SaveNow();
            SteamLink.Leave();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ------------------------------------------------------------------ settings

        const string SensKey = "forgotten.lookSensitivity", FovKey = "forgotten.fov",
                     FpsKey = "forgotten.maxFps";

        float Sensitivity { get => PlayerPrefs.GetFloat(SensKey, 0.1f); set => PlayerPrefs.SetFloat(SensKey, value); }
        float Fov { get => PlayerPrefs.GetFloat(FovKey, 70f); set => PlayerPrefs.SetFloat(FovKey, value); }
        int MaxFps { get => PlayerPrefs.GetInt(FpsKey, world != null ? world.maxFps : 60); set => PlayerPrefs.SetInt(FpsKey, value); }

        void ApplySettings()
        {
            var player = FindAnyObjectByType<Forgotten.Player.PlayerController>();
            if (player != null) player.lookSensitivity = Sensitivity;
            var cam = Camera.main;
            if (cam != null) cam.fieldOfView = Fov;
            Application.targetFrameRate = MaxFps > 0 ? MaxFps : -1;
            QualitySettings.vSyncCount = VSync ? 1 : 0;   // (with it on, the frame cap gives way to the screen's own rate)
            if (cam != null)
            {
                var data = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                if (data != null)
                {
                    int aa = AntiAliasing;
                    data.antialiasing = aa == 1 ? UnityEngine.Rendering.Universal.AntialiasingMode.FastApproximateAntialiasing
                                      : aa == 2 ? UnityEngine.Rendering.Universal.AntialiasingMode.SubpixelMorphologicalAntiAliasing
                                      : UnityEngine.Rendering.Universal.AntialiasingMode.None;
                    if (aa == 2) data.antialiasingQuality = UnityEngine.Rendering.Universal.AntialiasingQuality.High;
                }
            }
        }

        const string VSyncKey = "forgotten.vsync", AaKey = "forgotten.antiAliasing";
        static readonly string[] AaNames = { "OFF", "FXAA", "SMAA" };
        bool VSync { get => PlayerPrefs.GetInt(VSyncKey, 0) != 0; set => PlayerPrefs.SetInt(VSyncKey, value ? 1 : 0); }
        int AntiAliasing { get => Mathf.Clamp(PlayerPrefs.GetInt(AaKey, 0), 0, 2); set => PlayerPrefs.SetInt(AaKey, value); }

        // ------------------------------------------------------------------ drawing

        string lastStatus = ""; float statusShownAt = -10f;

        void OnGUI()
        {
            if (StartupScreen.Covering) return;   // (under the start-up screen: nothing drawn, nothing clicked)
            if (page == Page.Hidden && shown <= 0f)
            {
                // playing: a note now and then (your world opened, someone's connection...)
                if (WorldNet.Status != lastStatus) { lastStatus = WorldNet.Status; statusShownAt = Time.unscaledTime; }
                string line = Time.unscaledTime < flatNoteUntil ? flatNote
                            : lastStatus.Length > 0 && Time.unscaledTime - statusShownAt < 6f ? lastStatus : "";
                if (line.Length == 0) return;
                Styles();
                float uu = Screen.height / 1080f;
                GUI.color = new Color(0.78f, 0.75f, 0.68f, 0.9f);
                GUI.Label(new Rect(0, 24 * uu, Screen.width, 26 * uu), line, smallStyle);
                GUI.color = Color.white;
                return;
            }
            GUI.depth = -2000; // over the loading screen and the hotbar
            Styles();
            float w = Screen.width, h = Screen.height, u = h / 1080f;
            var white = Texture2D.whiteTexture;
            bool title = page == Page.Title || (page == Page.Settings && settingsFrom == Page.Title) || page == Page.Hidden;

            // no dimming behind any menu; only the black fade into the game after Enter
            if (page == Page.Hidden)
            {
                GUI.color = new Color(0.01f, 0.01f, 0.012f, shown);
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
            }
            if (page == Page.Hidden) { GUI.color = Color.white; return; }
            itemIndex = 0;
            if (Event.current.type == EventType.Repaint)
            {
                var mp = Event.current.mousePosition;
                mouseMoved = (mp - lastMouse).sqrMagnitude > 1f;
                lastMouse = mp;
            }

            titleStyle.fontSize = Mathf.RoundToInt(72 * u);
            itemStyle.fontSize = Mathf.RoundToInt(28 * u);
            smallStyle.fontSize = Mathf.RoundToInt(17 * u);
            fieldStyle.fontSize = itemStyle.fontSize;

            // coming out of the tunnel's mouth: a moment of white, as your eyes get used to the day
            if (backdrop != null && backdrop.Ready && backdrop.Glare > 0.001f)
            {
                GUI.color = new Color(1f, 1f, 1f, backdrop.Glare);
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
                GUI.color = Color.white;
            }
            if (backdrop != null && backdrop.Ready && backdrop.Dark > 0.001f)
            {
                GUI.color = new Color(0f, 0f, 0f, backdrop.Dark);
                GUI.DrawTexture(new Rect(0, 0, w, h), white);
                GUI.color = Color.white;
            }
            inkDark = page == Page.Settings && backdrop != null && backdrop.Ready && backdrop.OutsideBrightness > 0.45f;
            if (TreeSettings)
            {
                // (no list of controls; only while a key is being changed, what to do)
                if (rebinding >= 0)
                {
                    GUI.color = Ink(new Color(0.3f, 0.3f, 0.3f, 1f));
                    GUI.Label(new Rect(0, h - 70 * u, w, 26 * u), Sc("press the new key   ·   Esc to keep the old one"), smallStyle);
                    GUI.color = Color.white;
                }
                return;
            }

            if (OnWalls)
            {
                // beginning: the light swallows the screen as you reach it
                float into = backdrop.BeginProgress;
                if (into > 0f)
                {
                    GUI.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.93f, 1f, into)));
                    GUI.DrawTexture(new Rect(0, 0, w, h), white);
                    GUI.color = Color.white;
                    return;
                }
                // leaving: the screen sinks to black as the view slides away
                float gone = backdrop.LeaveProgress;
                if (gone > 0f)
                {
                    GUI.color = new Color(0f, 0f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, gone)));
                    GUI.DrawTexture(new Rect(0, 0, w, h), white);
                    GUI.color = Color.white;
                    return;
                }
                // the menu itself is on the tunnel walls (UpdateWallMenu); no list of controls, just
                // a note now and then (flat, near the top)
                GUI.color = new Color(0.42f, 0.41f, 0.39f, 1f);
                int spot = backdrop.Spot;
                string note = Time.unscaledTime < flatNoteUntil ? flatNote
                            : WorldNet.Status.Length > 0 && spot == 2 ? WorldNet.Status
                            : spot < 0 ? ""
                            : SeedFocused ? "type a seed: letters or numbers"
                            : NameFocused ? "name your world: letters, numbers and spaces"
                            : spot == 1 && selected == ItemDelete && DeleteAsking ? "choose DELETE again to forget this world for good"
                            : spot == 1 && selected == ItemDelete ? "forget the chosen world"
                            : spot == 1 && selected >= ItemUp ? "saved worlds " + (slotTop + 1) + " - " + (slotTop + SlotsShown) + " of " + SaveSlots + "  -  choose one, then CONTINUE"
                            : spot == 1 && selected == ItemBegin && !(world != null && world.IsLoading) ? (chosenSlot >= 0 ? "continue in " + WorldSave.NameIn(chosenSlot).ToLowerInvariant() : "begin a new world")
                            : spot == 1 && selected == ItemBegin && world != null && world.IsLoading ? "the world is still gathering itself..."
                            : "";
                if (note.Length > 0) GUI.Label(new Rect(0, 24 * u, w, 26 * u), Note(note), smallStyle);
                GUI.color = Color.white;
                return;
            }

            float top = h * 0.24f;
            // the pause menu sits on a stone plate, as the inventory's tablets are (2026-11-10 03:49, user: "lets give the in game pause menu a
            // plate to sit on"): from over P A U S E D down past its last choice
            // and the in-game settings too (03:58, user: "ok give the in game settings menu a plate as well"): its five rows 56 u apart,
            // then Back a row and a third further down
            if (page == Page.Pause || (page == Page.Settings && settingsFrom == Page.Pause))
            {
                int choices = WorldNet.IsClient ? 4 : 5;
                float lastBottom = page == Page.Settings ? 4f * 56f * u + 56f * 1.3f * u + 44f * u : (choices - 1) * 52f * u + 44f * u;
                float plateW = 680f * u, plateTop = top - 34f * u, plateBot = h * 0.47f + lastBottom + 40f * u;
                Forgotten.Player.Inventory.StonePlate(new Rect(Mathf.Round((w - plateW) * 0.5f), Mathf.Round(plateTop), Mathf.Round(plateW), Mathf.Round(plateBot - plateTop)), u);
            }
            GUI.color = Ink(new Color(0.66f, 0.66f, 0.63f, flicker));
            GUI.Label(new Rect(0, top, w, 90 * u), page == Page.Pause ? "P A U S E D" : page == Page.Settings ? "S E T T I N G S" : "F O R G O T T E N", titleStyle);
            GUI.color = Ink(new Color(0.38f, 0.38f, 0.37f, 0.8f + 0.2f * flicker));
            GUI.Label(new Rect(0, top + 92 * u, w, 30 * u), Sc(page == Page.Pause ? "the fog waits" : whisper), smallStyle);

            float y = h * 0.47f, step = 52 * u, iw = 520 * u, x = (w - iw) * 0.5f;
            switch (page)
            {
                case Page.Title:
                    if (Item(new Rect(x, y, iw, 44 * u), world != null && world.IsLoading ? "Enter  (the world is still gathering)" : "Enter")) Enter();
                    y += step;
                    SeedRow(new Rect(x, y, iw, 44 * u), u);
                    y += step;
                    if (Item(new Rect(x, y, iw, 44 * u), "Settings")) { settingsFrom = Page.Title; GoTo(Page.Settings); }
                    y += step;
                    if (Item(new Rect(x, y, iw, 44 * u), "Leave")) Leave();
                    break;

                case Page.Pause:
                    if (Item(new Rect(x, y, iw, 44 * u), "Resume")) Close();
                    y += step;
                    if (Item(new Rect(x, y, iw, 44 * u), "Settings")) { settingsFrom = Page.Pause; GoTo(Page.Settings); }
                    y += step;
                    // your world, open to friends on Steam (or closed again)
                    if (!WorldNet.IsClient)
                    {
                        if (Item(new Rect(x, y, iw, 44 * u), WorldNet.IsHost ? "Close to friends" : "Open to friends"))
                        {
                            if (WorldNet.IsHost) SteamLink.Leave();
                            else if (!SteamLink.Available) Note3("Steam isn't running");
                            else SteamLink.Host();
                        }
                        y += step;
                    }
                    if (Item(new Rect(x, y, iw, 44 * u), WorldNet.IsClient ? "Leave this world" : "Return to title")) ReturnToTitle();
                    y += step;
                    if (Item(new Rect(x, y, iw, 44 * u), "Leave")) Leave();
                    GUI.color = Ink(new Color(0.3f, 0.3f, 0.3f, 1f));
                    string pauseNote = Time.unscaledTime < flatNoteUntil ? flatNote
                                     : WorldNet.IsClient ? "this world is someone else's: nothing is kept here"
                                     : WorldNet.Status.Length > 0 ? WorldNet.Status
                                     : CurrentSlot >= 0 ? "your world is kept" : "this world isn't kept";
                    GUI.Label(new Rect(0, h - 70 * u, w, 26 * u), Sc(pauseNote), smallStyle);
                    // the day tracker: where the world is in its year
                    if (world != null) GUI.Label(new Rect(0, h - 100 * u, w, 26 * u), Sc(Calendar.Date(world.dayCount) + DayTracker.WeatherNote), smallStyle);
                    break;

                case Page.Settings:
                    DrawSettings(x, y, iw, u);
                    break;
            }
            if (Event.current.type == EventType.Repaint)
            {
                itemCount = Mathf.Max(1, itemIndex);
                selected = Mathf.Clamp(selected, 0, itemCount - 1);
                activate = false; adjust = 0; // (used up this frame, or nothing took them)
            }
            GUI.color = Color.white;
        }

        // Out in the open by day the air is pale, so the menu's light grey writing turns dark.
        bool inkDark;
        Color Ink(Color c) => inkDark ? new Color(1f - c.r * 0.95f, 1f - c.g * 0.95f, 1f - c.b * 0.95f, c.a) : c;

        void SeedRow(Rect r, float u)
        {
            GUI.color = Ink(new Color(0.45f, 0.45f, 0.44f, 1f));
            var label = new Rect(r.x, r.y, r.width * 0.36f, r.height);
            GUI.Label(label, "Seed", itemStyle);
            var field = new Rect(r.x + r.width * 0.36f, r.y + 4 * u, r.width * 0.36f, r.height - 8 * u);
            GUI.color = Ink(new Color(0.07f, 0.07f, 0.075f, 1f));
            GUI.DrawTexture(field, Texture2D.whiteTexture);
            GUI.color = Ink(new Color(0.7f, 0.7f, 0.67f, 1f));
            string typed = GUI.TextField(field, seedText, SeedMaxLength, fieldStyle);
            // digits only (and a leading minus)
            var clean = new System.Text.StringBuilder();
            for (int i = 0; i < typed.Length; i++)
                if (char.IsLetterOrDigit(typed[i]) || (i == 0 && typed[i] == '-')) clean.Append(char.ToUpperInvariant(typed[i]));
            seedText = clean.ToString();
            if (Item(new Rect(r.x + r.width * 0.74f, r.y, r.width * 0.26f, r.height), "reroll"))
                seedText = RandomSeedText();
        }

        void DrawSettings(float x, float y, float iw, float u)
        {
            float step = 56 * u, rowH = 44 * u;
            float sens = Sensitivity;
            float ns = Slider(0, new Rect(x, y, iw, rowH), "Look sensitivity", sens, 0.02f, 0.4f, (sens / 0.1f).ToString("0.00") + "x", u);
            if (!Mathf.Approximately(ns, sens)) { Sensitivity = ns; ApplySettings(); }
            y += step;
            float fov = Fov;
            float nf = Mathf.Round(Slider(1, new Rect(x, y, iw, rowH), "Field of view", fov, 50f, 100f, Mathf.RoundToInt(fov) + "°", u));
            if (!Mathf.Approximately(nf, fov)) { Fov = nf; ApplySettings(); }
            y += step;
            float hudK = HudSize.Scale;
            float nh = Slider(2, new Rect(x, y, iw, rowH), "HUD size", hudK, HudSize.Min, HudSize.Max, Mathf.RoundToInt(hudK * 100f) + "%", u);
            if (!Mathf.Approximately(nh, hudK)) HudSize.Scale = nh;
            y += step;
            int fps = MaxFps;
            if (Item(new Rect(x, y, iw, rowH), "Frame cap   " + (fps > 0 ? fps.ToString() : "none")))
            {
                int i = System.Array.IndexOf(FpsChoices, fps);
                MaxFps = FpsChoices[(i + 1) % FpsChoices.Length];
                ApplySettings();
            }
            y += step;
            if (Item(new Rect(x, y, iw, rowH), "Fullscreen   " + (Screen.fullScreen ? "on" : "off")))
                Screen.fullScreen = !Screen.fullScreen; // (the game remembers this by itself)
            y += step * 1.3f;
            if (Item(new Rect(x, y, iw, rowH), "Back")) { PlayerPrefs.Save(); GoTo(settingsFrom); }
        }

        // A menu line: dim text that brightens under the mouse, with a mark beside it.
        bool Item(Rect r, string text)
        {
            int idx = itemIndex++;
            bool hover = r.Contains(Event.current.mousePosition);
            if (hover && mouseMoved) selected = idx;           // the mouse picks too
            bool lit = hover || idx == selected;
            GUI.color = Ink(lit ? new Color(0.86f, 0.86f, 0.82f, 1f) : new Color(0.48f, 0.48f, 0.47f, 1f));
            GUI.Label(r, lit ? "—  " + text + "  —" : text, itemStyle);
            bool clicked = GUI.Button(r, GUIContent.none, GUIStyle.none);
            if (!clicked && activate && idx == selected && Event.current.type == EventType.Repaint) { activate = false; clicked = true; }
            return clicked;
        }

        // A thin slider drawn like the loading bar: label, bar, value.
        float Slider(int id, Rect r, string label, float value, float min, float max, string shownValue, float u)
        {
            var white = Texture2D.whiteTexture;
            GUI.color = Ink(new Color(0.48f, 0.48f, 0.47f, 1f));
            var lab = itemStyle.alignment;
            itemStyle.alignment = TextAnchor.MiddleLeft;
            GUI.Label(new Rect(r.x, r.y, r.width * 0.42f, r.height), label, itemStyle);
            itemStyle.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(r.x, r.y, r.width, r.height), shownValue, itemStyle);
            itemStyle.alignment = lab;

            int idx = itemIndex++;
            if (r.Contains(Event.current.mousePosition) && mouseMoved) selected = idx;
            if (idx == selected)
            {
                GUI.color = Ink(new Color(0.86f, 0.86f, 0.82f, 1f)); // lit label
                var keep = itemStyle.alignment;
                itemStyle.alignment = TextAnchor.MiddleLeft;
                GUI.Label(new Rect(r.x, r.y, r.width * 0.42f, r.height), label, itemStyle);
                itemStyle.alignment = keep;
                if (adjust != 0 && Event.current.type == EventType.Repaint)
                {
                    value = Mathf.Clamp(value + adjust * (max - min) * 0.05f, min, max);
                    adjust = 0;
                }
            }
            var bar = new Rect(r.x + r.width * 0.42f, r.y + r.height * 0.5f - 2 * u, r.width * 0.42f, 3 * u);
            var hit = new Rect(bar.x - 8 * u, r.y, bar.width + 16 * u, r.height);
            var e = Event.current;
            if (e.type == EventType.MouseDown && hit.Contains(e.mousePosition)) { dragging = id; e.Use(); }
            if (e.type == EventType.MouseUp && dragging == id) { dragging = -1; e.Use(); }
            if (dragging == id && (e.type == EventType.MouseDrag || e.type == EventType.MouseDown || e.type == EventType.Repaint))
                value = Mathf.Lerp(min, max, Mathf.Clamp01((e.mousePosition.x - bar.x) / bar.width));

            float f = Mathf.InverseLerp(min, max, value);
            GUI.color = Ink(new Color(0.15f, 0.15f, 0.15f, 1f));
            GUI.DrawTexture(bar, white);
            GUI.color = Ink(new Color(0.62f, 0.62f, 0.58f, 1f));
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * f, bar.height), white);
            GUI.DrawTexture(new Rect(bar.x + bar.width * f - 3 * u, bar.y - 6 * u, 6 * u, 15 * u), white);
            return value;
        }

        void Styles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal };
            itemStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            smallStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            fieldStyle = new GUIStyle(GUI.skin.textField) { alignment = TextAnchor.MiddleCenter };
            titleStyle.font = itemStyle.font = smallStyle.font = fieldStyle.font = ForgottenScript.MenuFont; // (letters and the script's signs)
            fieldStyle.normal.background = fieldStyle.focused.background = fieldStyle.hover.background = null;
            fieldStyle.normal.textColor = fieldStyle.focused.textColor = fieldStyle.hover.textColor = Color.white;
        }
    }
}
