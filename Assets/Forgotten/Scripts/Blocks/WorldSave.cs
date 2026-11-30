using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// A world, kept: what it's called, how to grow it again (its seed, how far out its wall is,
    /// its mode) and every change made to it since (blocks placed and broken, grass spread,
    /// liquids flowed, torches), plus the time of day, where you were standing and what you carry.
    ///
    /// The land itself isn't stored: it grows the same from the seed every time, so only the
    /// changes are. The same form is what a host sends someone joining its world (without the
    /// player's own place).
    ///
    /// Saved worlds live in the game's own data folder, one file per slot (Saves/slot_000.fworld ...).
    /// Blocks are stored by name, so adding new kinds of block later doesn't scramble old worlds.
    /// </summary>
    public class WorldSave
    {
        public string name = "";
        public int seed;
        public int wallDistance;
        /// <summary>How far down the world goes (BlockWorld.worldBottom). Worlds kept before version 15 end at -64.</summary>
        public int worldBottom = -64;
        /// <summary>What kind of land it has (WorldType: 0 normal, 1 flat, 2 water). Normal for worlds kept before version 17.</summary>
        public int worldType;
        public int mode;
        public float timeOfDay = -1f;   // (-1: not kept)
        public int dayCount;
        public bool hasPlayer;
        public Vector3 playerPosition;
        public float playerYaw, playerPitch;
        public readonly List<KeyValuePair<Vector3Int, ushort>> edits = new List<KeyValuePair<Vector3Int, ushort>>();
        public readonly List<TorchChange> torches = new List<TorchChange>();

        /// <summary>One slot of the player's inventory, kept.</summary>
        public struct KeptItem { public ushort kind; public BlockType block; public int count; public List<KeptItem> inside; public ushort life, wear; public byte uses; public byte turn; }   // (kind: two bytes from version 33, one before; turn: its own byte from version 32 - before that it rode in kind's top two bits, which held kinds to 63)   // (life, wear: a tool's durability - version 23; uses: a head's times as a tool's head - 24)   // (inside: what's packed in it - a backpack's page)
        public bool hasInventory;
        public int selectedSlot;
        public readonly List<KeptItem> inventory = new List<KeptItem>();
        /// <summary>What's worn (head, chest, legs, feet, left hand, neck, ring, charm).</summary>
        public readonly List<KeptItem> gear = new List<KeptItem>();
        /// <summary>What's left on the inventory's making grid (version 13): it keeps things like the pack does.</summary>
        public readonly List<KeptItem> craft = new List<KeptItem>();
        /// <summary>Something lying loose in the world: where, and what (version 13).</summary>
        public struct KeptDrop { public Vector3 at; public KeptItem item; public float age; }   // (age: how long it had lain - version 32)
        /// <summary>Your body where you fell, and what it holds (version 18: see PlayerRemains).</summary>
        public class KeptBody { public Vector3 at; public float yaw; public byte pose; public readonly List<KeptItem> items = new List<KeptItem>(); }   // (pose: version 19)
        public readonly List<KeptBody> bodies = new List<KeptBody>();
        public readonly List<KeptDrop> drops = new List<KeptDrop>();
        /// <summary>The player's health, mana and hunger (version 5).</summary>
        public bool hasStats;
        public float health, mana, hunger;
        public int deaths;   // (counted in creative; version 6)
        /// <summary>How far your health mends to: Max, or an overcharge tier's top once you've reached it, till you die (version 34). 0: Max.</summary>
        public float healthCap;
        /// <summary>Your body's temperature and how wet you are (version 29: BodyHeat).</summary>
        public bool hasHeat;
        public float bodyHeat, wet;   // (bodyHeat: the body's step, -10 .. 10, since 15:55 - degrees before)
        /// <summary>Every creature in the world, loaded or not (version 7): they never despawn.</summary>
        public bool hasCreatures;
        public readonly List<Forgotten.Creatures.KeptCreature> creatures = new List<Forgotten.Creatures.KeptCreature>();
        /// <summary>The creatures in chunks that weren't loaded, as tokens: one for each, its kind and what it carries (version 8: counts; 9: one each, with what it carries).</summary>
        public readonly List<Forgotten.Creatures.CreatureToken> creatureTokens = new List<Forgotten.Creatures.CreatureToken>();
        /// <summary>The dead of token fights not yet laid down as corpses: where, and what kind (version 12).</summary>
        public readonly List<Forgotten.Creatures.CreatureToken> corpseTokens = new List<Forgotten.Creatures.CreatureToken>();
        /// <summary>The Great Game's rating of every chunk made so far (version 10): kept, so a kept world
        /// doesn't judge its chunks again - each keeps the rating it got when the world first made it.</summary>
        public bool hasSurveys;
        public readonly List<KeyValuePair<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey>> surveys = new List<KeyValuePair<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey>>();
        /// <summary>A rope grass bulb's days (version 20): the world day it last put up its sprouts, and the day it last
        /// made a new bulb (or appeared) - so its five days keep counting across a save.</summary>
        public struct KeptBulb { public Vector3Int at; public int sproutedDay, spreadDay; }
        public readonly List<KeptBulb> bulbs = new List<KeptBulb>();
        /// <summary>Each growing rope grass tuft (sprout or young) and when it reached its stage, in the world's days
        /// (version 21) - so its day goes on counting across a save.</summary>
        public readonly List<KeyValuePair<Vector3Int, float>> ropeStages = new List<KeyValuePair<Vector3Int, float>>();
        /// <summary>How many times each full rope grass tuft has been pulled at for fiber (version 22): it goes at the third.</summary>
        public readonly List<KeyValuePair<Vector3Int, int>> ropePulls = new List<KeyValuePair<Vector3Int, int>>();
        /// <summary>What's left on each crafting table (version 25: TableStore) - its nine places.</summary>
        public struct KeptTable { public Vector3Int at; public List<KeptItem> items; }
        public readonly List<KeptTable> tables = new List<KeptTable>();
        /// <summary>The campfires (version 26: Campfires) - where, lit or not, burnt before or not, and how much fuel is left (seconds).</summary>
        public struct KeptFire { public Vector3Int at; public bool lit, burnt; public float fuel; public byte sticks; public List<KeptItem> grid, cook; }   // (grid, cook: what's in its menu - version 28)   // (sticks: what it was made of - version 27)
        public readonly List<KeptFire> campfires = new List<KeptFire>();
        /// <summary>The stakes planted in the ground (version 30: Stakes) - where, which way, and which sharpened stick.</summary>
        public struct KeptStake { public Vector3Int at; public float yaw; public List<KeptItem> item; }
        public readonly List<KeptStake> stakes = new List<KeptStake>();
        /// <summary>Each chunk's temperature (version 31: ChunkHeat) - its air, the warmth its fires built up, how open and wet it is,
        /// its lava's pull, and when it was last brought up to date.</summary>
        public struct KeptChunkHeat { public Vector3Int chunk; public float open, held, openness, water, lava; public double days; }
        public readonly List<KeptChunkHeat> chunkHeat = new List<KeptChunkHeat>();
        /// <summary>Each column of chunks' grass day (version 35: BlockWorld's grass tokens) - the midnight its grass was last brought up to
        /// date, so the tokens it's stacked since go on counting across a save.</summary>
        public readonly List<KeyValuePair<Vector2Int, int>> grassDays = new List<KeyValuePair<Vector2Int, int>>();

        /// <summary>The kept world to open when the scene next starts (set by the menu before it reloads).</summary>
        public static WorldSave Pending;

        // a block's name in a kept world (its id, or the asset's name if it has none)
        static string Key(BlockType b) => b == null ? "" : !string.IsNullOrEmpty(b.id) ? b.id : b.name;

        /// <summary>A short fingerprint of the block list, in order: two games whose block numbers mean the same blocks
        /// share it (playing together, live changes are sent as numbers - 2026-10-30).</summary>
        public static int BlockSignature(BlockRegistry registry)
        {
            if (registry == null) return 0;
            unchecked
            {
                uint h = 2166136261;
                int n = Mathf.Min(registry.Listed, registry.blocks.Count);   // (only the list as built: not blocks this game added since)
                for (int i = 0; i < n; i++)
                {
                    var b = registry.blocks[i];
                    foreach (char ch in Key(b)) { h ^= ch; h *= 16777619; }
                    h ^= '\n'; h *= 16777619;
                }
                return (int)h;
            }
        }

        const string Magic = "FGWD";
        const int Version = 35;   // (35: each column of chunks' grass day - its grass tokens; 34: your health's overcharged cap; 33: item kinds in two bytes - up to 65535 of them; 32: an item's turn in its own byte, so item kinds can go past 63; and how long each thing lying loose had lain; 31: each chunk's temperature; 30: the stakes planted in the ground; 29: your temperature and how wet you are; 28: what's in each campfire's menu - its nine places to burn and its cooking places; 27: which sticks each campfire is made of; 26: the campfires; 25: what's left on the crafting tables; 24: a head's times as a tool's head; 23: tools' durability (each kept thing's life and wear); 22: rope grass pulled at for fiber; 21: growing rope grass's stage days; 20: rope grass bulbs' days; 19: which dead pose each body lies in; 18: your bodies where you fell; 17: the world's type; 16: ratings with blue (caves) - older ones are judged again; 15: how deep the world goes; 14: chunk ratings made the fixed way - older ones are judged again; 13: the making grid, and things lying loose; 2: the inventory; 3: what's worn; 4: what's packed inside things; 5: health, mana, hunger; 6: deaths; 7: creatures; 8: creature tokens; 9: what creatures carry; 10: chunk ratings; 11: tokens' hordes; 12: corpse tokens)
        public const int Slots = 100;

        // ---------------------------------------------------------------- taking a world's state

        /// <summary>Everything about the world as it is now (and, if asked, where the player is).</summary>
        public static WorldSave Capture(BlockWorld world, bool withPlayer)
        {
            BlockMover.FinishAll();   // (any gliding block put where it was going, so it's kept - 2026-11-07)
            var s = new WorldSave
            {
                seed = world.generator.seed,
                wallDistance = world.generator.wallDistance,
                worldBottom = world.worldBottom,
                worldType = (int)world.generator.worldType,
                timeOfDay = world.timeOfDay,
                dayCount = world.dayCount,
            };
            foreach (var kv in world.Edits) s.edits.Add(kv);
            var t = Forgotten.Player.Torches.Instance;
            if (t != null) t.Snapshot(s.torches);
            Forgotten.Player.Campfires.Keep(s);   // (the campfires, 2026-10-28)
            Forgotten.Player.Stakes.Keep(s);   // (the stakes, 2026-10-29)
            Forgotten.Player.ChunkHeat.Keep(s);   // (each chunk's temperature, 2026-10-29 23:33)
            Forgotten.Creatures.CreatureKeeper.KeepAll(s);   // (every creature, loaded or not)
            s.hasSurveys = true;
            world.KeepSurveys(s.surveys);   // (the Great Game's rating of every chunk made so far)
            world.KeepBulbDays(s.bulbs);    // (each rope grass bulb's days)
            world.KeepRopeStages(s.ropeStages);   // (and when each growing tuft reached its stage)
            world.KeepRopePulls(s.ropePulls);     // (and how often each tuft has been pulled at)
            world.KeepGrassDays(s.grassDays);     // (and each column of chunks' grass day - its tokens, 2026-11-29)
            if (withPlayer)
            {
                var p = Object.FindAnyObjectByType<Forgotten.Player.PlayerController>();
                if (p != null)
                {
                    s.hasPlayer = true;
                    s.playerPosition = p.transform.position;
                    s.playerYaw = p.transform.eulerAngles.y;
                    s.playerPitch = p.Pitch;
                }
                var inv = Forgotten.Player.Inventory.Instance;
                if (inv != null) inv.Keep(s);
                Forgotten.Player.DroppedItems.Keep(s);   // (what's lying loose: only the player's own world keeps it)
                var stats = Forgotten.Player.PlayerStats.Instance;
                if (stats != null) stats.Keep(s);
            }
            return s;
        }

        // ---------------------------------------------------------------- writing and reading

        public byte[] ToBytes(BlockRegistry registry) => ToBytes(KeysOf(registry));

        // the blocks' names, read on the main thread (a block's name is Unity's: it can't be read from a background save)
        static List<string> KeysOf(BlockRegistry registry)
        {
            var keys = new List<string>(registry.blocks.Count);
            foreach (var b in registry.blocks) keys.Add(Key(b));
            return keys;
        }

        // While a save is written in the background, each block's name looked up from this (made on the main thread)
        // instead of asked of Unity; a block not in it falls back to its id.
        [System.ThreadStatic] static Dictionary<object, string> keysNow;
        sealed class SameObject : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
        static Dictionary<object, string> KeyMap(BlockRegistry registry)
        {
            var map = new Dictionary<object, string>(new SameObject());
            foreach (var b in registry.blocks) if (b != null) map[b] = Key(b);
            return map;
        }
        static string KeyOf(BlockType b)
        {
            if ((object)b == null) return "";
            var map = keysNow;
            if (map == null) return Key(b);
            return map.TryGetValue(b, out var k) ? k : (b.id ?? "");
        }

        // (Fastest since 2026-10-26: Optimal took several times as long for a file only a little smaller)
        byte[] ToBytes(List<string> keys)
        {
            using var mem = new MemoryStream();
            using (var zip = new GZipStream(mem, System.IO.Compression.CompressionLevel.Fastest, true))
            using (var w = new BinaryWriter(zip))
            {
                w.Write(Magic); w.Write(Version);
                w.Write(name ?? ""); w.Write(seed); w.Write(wallDistance); w.Write(mode);
                w.Write(timeOfDay); w.Write(dayCount);
                w.Write(hasPlayer);
                w.Write(playerPosition.x); w.Write(playerPosition.y); w.Write(playerPosition.z);
                w.Write(playerYaw); w.Write(playerPitch);
                // the block names, so the numbers can be matched up again if the list changes
                w.Write(keys.Count);
                foreach (var k in keys) w.Write(k);
                w.Write(edits.Count);
                foreach (var e in edits) { w.Write(e.Key.x); w.Write(e.Key.y); w.Write(e.Key.z); w.Write(e.Value); }
                w.Write(torches.Count);
                foreach (var t in torches)
                {
                    w.Write(t.cell.x); w.Write(t.cell.y); w.Write(t.cell.z);
                    w.Write((sbyte)t.normal.x); w.Write((sbyte)t.normal.y); w.Write((sbyte)t.normal.z);
                    w.Write(t.kind);
                }
                w.Write(hasInventory);
                if (hasInventory)
                {
                    w.Write(selectedSlot);
                    w.Write(inventory.Count);
                    foreach (var it in inventory) WriteItem(w, it);
                    w.Write(gear.Count);
                    foreach (var it in gear) WriteItem(w, it);
                }
                w.Write(hasStats);
                if (hasStats) { w.Write(health); w.Write(mana); w.Write(hunger); w.Write(deaths); }
                w.Write(hasCreatures);
                if (hasCreatures)
                {
                    w.Write(creatures.Count);
                    foreach (var c in creatures)
                    {
                        w.Write(c.kind ?? ""); w.Write(c.at.x); w.Write(c.at.y); w.Write(c.at.z); w.Write(c.yaw);
                        WriteItems(w, c.items);
                    }
                    w.Write(creatureTokens.Count);
                    foreach (var t in creatureTokens)
                    {
                        w.Write(t.chunk.x); w.Write(t.chunk.y); w.Write(t.chunk.z); w.Write(t.kind ?? "");
                        WriteItems(w, t.items);
                        w.Write(t.group);   // (its horde, 0 if alone - version 11)
                    }
                    w.Write(corpseTokens.Count);   // (version 12)
                    foreach (var t in corpseTokens) { w.Write(t.chunk.x); w.Write(t.chunk.y); w.Write(t.chunk.z); w.Write(t.kind ?? ""); }
                }
                // the chunk ratings (version 10): where, the verdict, places to stand, and how much is air / water / lava / solid (in 255ths)
                w.Write(hasSurveys);
                if (hasSurveys)
                {
                    w.Write(surveys.Count);
                    foreach (var sv in surveys)
                    {
                        w.Write(sv.Key.x); w.Write(sv.Key.y); w.Write(sv.Key.z);
                        w.Write((byte)sv.Value.viability); w.Write(sv.Value.footholds);
                        w.Write(Part(sv.Value.air)); w.Write(Part(sv.Value.water)); w.Write(Part(sv.Value.lava)); w.Write(Part(sv.Value.solid));
                    }
                }
                // the making grid, and what's lying loose (version 13)
                WriteItems(w, craft);
                w.Write(drops.Count);
                foreach (var d in drops) { w.Write(d.at.x); w.Write(d.at.y); w.Write(d.at.z); WriteItem(w, d.item); w.Write(d.age); }   // (age: version 32)
                w.Write(worldBottom);   // (version 15)
                w.Write((byte)worldType);   // (version 17)
                w.Write(bodies.Count);   // (version 18: your bodies, where you fell)
                foreach (var b in bodies) { w.Write(b.at.x); w.Write(b.at.y); w.Write(b.at.z); w.Write(b.yaw); w.Write(b.pose); WriteItems(w, b.items); }   // (pose: version 19)
                w.Write(bulbs.Count);   // (version 20: the rope grass bulbs' days)
                foreach (var b in bulbs) { w.Write(b.at.x); w.Write(b.at.y); w.Write(b.at.z); w.Write(b.sproutedDay); w.Write(b.spreadDay); }
                w.Write(ropeStages.Count);   // (version 21: growing rope grass, and when each reached its stage)
                foreach (var g in ropeStages) { w.Write(g.Key.x); w.Write(g.Key.y); w.Write(g.Key.z); w.Write(g.Value); }
                w.Write(ropePulls.Count);   // (version 22: rope grass pulled at for fiber, how many times)
                foreach (var g in ropePulls) { w.Write(g.Key.x); w.Write(g.Key.y); w.Write(g.Key.z); w.Write((byte)g.Value); }
                w.Write(tables.Count);   // (version 25: what's left on the crafting tables)
                foreach (var t in tables) { w.Write(t.at.x); w.Write(t.at.y); w.Write(t.at.z); WriteItems(w, t.items); }
                w.Write(campfires.Count);   // (version 26: the campfires)
                foreach (var f in campfires) { w.Write(f.at.x); w.Write(f.at.y); w.Write(f.at.z); w.Write((byte)((f.lit ? 1 : 0) | (f.burnt ? 2 : 0))); w.Write(f.fuel); w.Write(f.sticks); WriteItems(w, f.grid); WriteItems(w, f.cook); }   // (version 27: its sticks)
                w.Write(hasHeat);   // (version 29: your temperature, and how wet)
                if (hasHeat) { w.Write(bodyHeat); w.Write(wet); }
                w.Write(stakes.Count);   // (version 30: the stakes)
                foreach (var st in stakes) { w.Write(st.at.x); w.Write(st.at.y); w.Write(st.at.z); w.Write(st.yaw); WriteItems(w, st.item); }
                w.Write(chunkHeat.Count);   // (version 31: each chunk's temperature)
                foreach (var ch in chunkHeat) { w.Write(ch.chunk.x); w.Write(ch.chunk.y); w.Write(ch.chunk.z); w.Write(ch.open); w.Write(ch.held); w.Write(ch.openness); w.Write(ch.water); w.Write(ch.lava); w.Write(ch.days); }
                w.Write(healthCap);   // (version 34: how far your health mends to)
                w.Write(grassDays.Count);   // (version 35: each column of chunks' grass day)
                foreach (var g in grassDays) { w.Write(g.Key.x); w.Write(g.Key.y); w.Write(g.Value); }
            }
            return mem.ToArray();
        }

        static byte Part(float f) => (byte)Mathf.RoundToInt(Mathf.Clamp01(f) * 255f);

        // what a creature carries (version 9)
        static void WriteItems(BinaryWriter w, List<KeptItem> items)
        {
            int n = items != null ? items.Count : 0;
            w.Write(n);
            for (int i = 0; i < n; i++) WriteItem(w, items[i]);
        }
        static List<KeptItem> ReadItems(BinaryReader r, int version, BlockRegistry registry, int depth = 0)
        {
            int n = CheckedCount(r.ReadInt32());
            var list = new List<KeptItem>(Mathf.Min(n, 256));
            for (int i = 0; i < n; i++) list.Add(ReadItem(r, version, registry, depth));
            return list;
        }

        // (the bytes may come from another player or a damaged file: don't trust their counts or how deep things nest)
        const int MaxCount = 1 << 20, MaxNesting = 8;
        static int CheckedCount(int n)
        {
            if (n < 0 || n > MaxCount) throw new InvalidDataException($"bad count {n}");
            return n;
        }

        // one kept thing: its kind, block, count, and (from version 4) what's packed inside it, the same way
        static void WriteItem(BinaryWriter w, KeptItem it)
        {
            w.Write(it.kind); w.Write(KeyOf(it.block)); w.Write(it.count);
            int n = it.inside != null ? it.inside.Count : 0;
            w.Write(n);
            for (int i = 0; i < n; i++) WriteItem(w, it.inside[i]);
            w.Write(it.life); w.Write(it.wear);   // (version 23)
            w.Write(it.uses);   // (version 24)
            w.Write(it.turn);   // (version 32)
        }
        static KeptItem ReadItem(BinaryReader r, int version, BlockRegistry registry, int depth = 0)
        {
            if (depth > MaxNesting) throw new InvalidDataException("things packed too deep");
            var it = new KeptItem { kind = version >= 33 ? r.ReadUInt16() : r.ReadByte() };   // (two bytes from version 33)
            string n = r.ReadString();
            it.count = r.ReadInt32();
            if (registry != null && n.Length > 0)
                foreach (var b in registry.blocks)
                    if (b != null && Key(b) == n) { it.block = b; break; }
            if (version >= 4)
            {
                int inside = CheckedCount(r.ReadInt32());
                if (inside > 0)
                {
                    it.inside = new List<KeptItem>(Mathf.Min(inside, 256));
                    for (int i = 0; i < inside; i++) it.inside.Add(ReadItem(r, version, registry, depth + 1));
                }
            }
            if (version >= 23) { it.life = r.ReadUInt16(); it.wear = r.ReadUInt16(); }   // (a tool's durability)
            if (version >= 24) it.uses = r.ReadByte();   // (a head's times)
            if (version >= 32) it.turn = r.ReadByte();
            else { it.turn = (byte)(it.kind >> 6); it.kind &= 0x3F; }   // (before 32 the turn rode in kind's top two bits)
            return it;
        }

        /// <summary>Reads a kept world back; null if the bytes aren't one.</summary>
        public static WorldSave FromBytes(byte[] bytes, BlockRegistry registry)
        {
            try
            {
                using var mem = new MemoryStream(bytes);
                using var zip = new GZipStream(mem, CompressionMode.Decompress);
                using var r = new BinaryReader(zip);
                if (r.ReadString() != Magic) return null;
                int version = r.ReadInt32();
                if (version > Version) return null;
                var s = new WorldSave
                {
                    name = r.ReadString(), seed = r.ReadInt32(), wallDistance = r.ReadInt32(), mode = r.ReadInt32(),
                    timeOfDay = r.ReadSingle(), dayCount = r.ReadInt32(), hasPlayer = r.ReadBoolean(),
                };
                s.playerPosition = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                s.playerYaw = r.ReadSingle(); s.playerPitch = r.ReadSingle();
                // match the stored block numbers to this game's
                int names = CheckedCount(r.ReadInt32());
                var map = new ushort[names + 1];
                for (int i = 0; i < names; i++)
                {
                    string n = r.ReadString();
                    map[i + 1] = BlockRegistry.Air;
                    if (registry == null) { map[i + 1] = (ushort)(i + 1); continue; }
                    for (int k = 0; k < registry.blocks.Count; k++)
                    {
                        var b = registry.blocks[k];
                        if (b != null && Key(b) == n) { map[i + 1] = (ushort)(k + 1); break; }
                    }
                }
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    var c = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                    ushort id = r.ReadUInt16();
                    s.edits.Add(new KeyValuePair<Vector3Int, ushort>(c, id < map.Length ? map[id] : BlockRegistry.Air));
                }
                int torchCount = r.ReadInt32();
                for (int i = 0; i < torchCount; i++)
                {
                    var t = new TorchChange { cell = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()) };
                    t.normal = new Vector3Int(r.ReadSByte(), r.ReadSByte(), r.ReadSByte());
                    t.kind = r.ReadByte();
                    s.torches.Add(t);
                }
                if (version >= 2 && r.ReadBoolean())
                {
                    s.hasInventory = true;
                    s.selectedSlot = r.ReadInt32();
                    int items = r.ReadInt32();
                    for (int i = 0; i < items; i++) s.inventory.Add(ReadItem(r, version, registry));
                    int worn = version >= 3 ? r.ReadInt32() : 0;
                    for (int i = 0; i < worn; i++) s.gear.Add(ReadItem(r, version, registry));
                }
                if (version >= 5 && r.ReadBoolean())
                {
                    s.hasStats = true;
                    s.health = r.ReadSingle(); s.mana = r.ReadSingle(); s.hunger = r.ReadSingle();
                    if (version >= 6) s.deaths = r.ReadInt32();
                }
                if (version >= 7 && r.ReadBoolean())
                {
                    s.hasCreatures = true;
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++)
                    {
                        var c = new Forgotten.Creatures.KeptCreature { kind = r.ReadString(), at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), yaw = r.ReadSingle() };
                        if (version >= 9) c.items = ReadItems(r, version, registry);
                        s.creatures.Add(c);
                    }
                    if (version >= 8)
                    {
                        int tn = r.ReadInt32();
                        for (int i = 0; i < tn; i++)
                        {
                            var chunk = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                            string kind = r.ReadString();
                            if (version >= 9)
                            {
                                var tok = new Forgotten.Creatures.CreatureToken { chunk = chunk, kind = kind, items = ReadItems(r, version, registry) };
                                if (version >= 11) tok.group = r.ReadInt32();
                                s.creatureTokens.Add(tok);
                            }
                            else { int many = r.ReadInt32(); for (int k = 0; k < many; k++) s.creatureTokens.Add(new Forgotten.Creatures.CreatureToken { chunk = chunk, kind = kind }); }   // (version 8: so many of a kind, carrying nothing)
                        }
                    }
                    if (version >= 12)
                    {
                        int cn = r.ReadInt32();
                        for (int i = 0; i < cn; i++)
                            s.corpseTokens.Add(new Forgotten.Creatures.CreatureToken { chunk = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), kind = r.ReadString() });
                    }
                }
                if (version >= 10 && r.ReadBoolean())
                {
                    s.hasSurveys = true;
                    int sc = r.ReadInt32();
                    for (int i = 0; i < sc; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        var sv = new Forgotten.TheGreatGame.ChunkSurvey { viability = (Forgotten.TheGreatGame.Viability)r.ReadByte(), footholds = r.ReadInt32() };
                        sv.air = r.ReadByte() / 255f; sv.water = r.ReadByte() / 255f; sv.lava = r.ReadByte() / 255f; sv.solid = r.ReadByte() / 255f;
                        s.surveys.Add(new KeyValuePair<Vector3Int, Forgotten.TheGreatGame.ChunkSurvey>(at, sv));
                    }
                }
                // (ratings kept before version 14 took solid rock along a chunk's top for ground: let them go, to be judged again)
                if (version < 16) { s.hasSurveys = false; s.surveys.Clear(); }   // (and before 16 there was no blue: caves were rated green)
                if (version >= 13)
                {
                    s.craft.AddRange(ReadItems(r, version, registry));
                    int dn = r.ReadInt32();
                    for (int i = 0; i < dn; i++)
                    {
                        var at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        s.drops.Add(new KeptDrop { at = at, item = ReadItem(r, version, registry), age = version >= 32 ? r.ReadSingle() : 0f });
                    }
                }
                if (version >= 15) s.worldBottom = r.ReadInt32();
                if (version >= 17) s.worldType = r.ReadByte();
                if (version >= 18)
                {
                    int bn = r.ReadInt32();
                    for (int i = 0; i < bn; i++)
                    {
                        var b = new KeptBody { at = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), yaw = r.ReadSingle() };
                        if (version >= 19) b.pose = r.ReadByte();
                        b.items.AddRange(ReadItems(r, version, registry));
                        s.bodies.Add(b);
                    }
                }
                if (version >= 20)
                {
                    int bn = r.ReadInt32();
                    for (int i = 0; i < bn; i++)
                        s.bulbs.Add(new KeptBulb { at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()), sproutedDay = r.ReadInt32(), spreadDay = r.ReadInt32() });
                }
                if (version >= 21)
                {
                    int gn = r.ReadInt32();
                    for (int i = 0; i < gn; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        s.ropeStages.Add(new KeyValuePair<Vector3Int, float>(at, r.ReadSingle()));
                    }
                }
                if (version >= 22)
                {
                    int pn = r.ReadInt32();
                    for (int i = 0; i < pn; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        s.ropePulls.Add(new KeyValuePair<Vector3Int, int>(at, r.ReadByte()));
                    }
                }
                if (version >= 25)
                {
                    int tn = r.ReadInt32();
                    for (int i = 0; i < tn; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        s.tables.Add(new KeptTable { at = at, items = ReadItems(r, version, registry) });
                    }
                }
                if (version >= 26)
                {
                    int fn = r.ReadInt32();
                    for (int i = 0; i < fn; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        byte fl = r.ReadByte();
                        s.campfires.Add(new KeptFire { at = at, lit = (fl & 1) != 0, burnt = (fl & 2) != 0, fuel = r.ReadSingle(), sticks = version >= 27 ? r.ReadByte() : (byte)0, grid = version >= 28 ? ReadItems(r, version, registry) : null, cook = version >= 28 ? ReadItems(r, version, registry) : null });
                    }
                }
                if (version >= 29)
                {
                    s.hasHeat = r.ReadBoolean();
                    if (s.hasHeat) { s.bodyHeat = r.ReadSingle(); s.wet = r.ReadSingle(); }
                }
                if (version >= 30)
                {
                    int sn = r.ReadInt32();
                    for (int i = 0; i < sn; i++)
                    {
                        var at = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
                        float yaw = r.ReadSingle();
                        s.stakes.Add(new KeptStake { at = at, yaw = yaw, item = ReadItems(r, version, registry) });
                    }
                }
                if (version >= 31)
                {
                    int hn = r.ReadInt32();
                    for (int i = 0; i < hn; i++)
                    {
                        var ch = new KeptChunkHeat { chunk = new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32()) };
                        ch.open = r.ReadSingle(); ch.held = r.ReadSingle(); ch.openness = r.ReadSingle(); ch.water = r.ReadSingle(); ch.lava = r.ReadSingle(); ch.days = r.ReadDouble();
                        s.chunkHeat.Add(ch);
                    }
                }
                if (version >= 34) s.healthCap = r.ReadSingle();
                if (version >= 35)
                {
                    int gn = r.ReadInt32();
                    for (int i = 0; i < gn; i++) { var at = new Vector2Int(r.ReadInt32(), r.ReadInt32()); s.grassDays.Add(new KeyValuePair<Vector2Int, int>(at, r.ReadInt32())); }
                }
                return s;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Couldn't read a kept world: {e.Message}");
                return null;
            }
        }

        // ---------------------------------------------------------------- the slots

        static string folder;
        static string Folder => folder ??= Path.Combine(Application.persistentDataPath, "Saves");   // (kept: a background save can't ask Unity for it)
        static string PathOf(int slot) => Path.Combine(Folder, $"slot_{slot:000}.fworld");

        // beside each slot's file while it's written: the new world (".new") and the one before (".bak")
        static string NewOf(int slot) => PathOf(slot) + ".new";
        static string BackupOf(int slot) => PathOf(slot) + ".bak";

        public static bool Exists(int slot)
        {
            if (slot < 0) return false;
            Finish();
            if (!recovered) RecoverAll();
            // (asked many times a frame by the title's slot list: the disk is looked at again at most once a second)
            float now = Time.unscaledTime;
            if (existsCache.TryGetValue(slot, out var e) && now - e.at < 1f && now >= e.at) return e.there;
            bool there = File.Exists(PathOf(slot));
            existsCache[slot] = (there, now);
            return there;
        }
        static readonly Dictionary<int, (bool there, float at)> existsCache = new Dictionary<int, (bool, float)>();

        // the autosave, being compressed and written off the main thread (null: none under way)
        static System.Threading.Tasks.Task writing;

        /// <summary>Waits for a save being written in the background, if there is one.</summary>
        public static void Finish()
        {
            var t = writing;
            if (t == null) return;
            writing = null;
            try { t.Wait(); }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't keep the world: {e.Message}"); }
        }

        /// <summary>As Write, but the compressing and writing happen off the main thread (for the autosave, so it never
        /// hitches the game). What's kept is taken (Capture) on the main thread first; anything that reads or writes a slot
        /// afterwards waits for it (Finish).</summary>
        public static void WriteInBackground(int slot, WorldSave save, BlockRegistry registry)
        {
            Finish();
            var keys = KeysOf(registry);
            var map = KeyMap(registry);
            _ = Folder;
            nameCache.Remove(slot); existsCache.Remove(slot);
            writing = System.Threading.Tasks.Task.Run(() =>
            {
                keysNow = map;
                try { WriteNow(slot, save, keys); }
                finally { keysNow = null; }
            });
        }

        /// <summary>Keeps a world in a slot. Written beside the old one first, then swapped in, the old
        /// one kept as a backup - so a crash, a full disk or a file held a moment by the antivirus or
        /// OneDrive never leaves the slot empty (and a world written but not swapped in is found again).</summary>
        public static void Write(int slot, WorldSave save, BlockRegistry registry)
        {
            Finish();
            var keys = KeysOf(registry);
            nameCache.Remove(slot); existsCache.Remove(slot);
            WriteNow(slot, save, keys);
        }

        // (main thread or not: nothing in here asks Unity for anything but a log line)
        static void WriteNow(int slot, WorldSave save, List<string> keys)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathOf(slot), temp = NewOf(slot), backup = BackupOf(slot);
                File.WriteAllBytes(temp, save.ToBytes(keys));
                if (File.Exists(path))
                {
                    // the new one in, the old one kept as the backup: one step (it never leaves the slot empty)
                    try { File.Replace(temp, path, backup, true); }
                    catch (System.Exception e)
                    {
                        // (some drives can't swap like that: a copy over the old file instead - the new one stays beside it till it's done)
                        Debug.LogWarning($"[Forgotten] Couldn't swap the kept world in ({e.Message}); copying it over instead.");
                        File.Copy(temp, path, true);
                        File.Delete(temp);
                    }
                }
                else File.Move(temp, path);
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't keep the world: {e.Message}"); }
        }

        /// <summary>A kept world, read back (null if there isn't one, or it can't be read - then the
        /// backup of it, if there's one that can).</summary>
        public static WorldSave Read(int slot, BlockRegistry registry)
        {
            Finish();
            if (!Exists(slot)) return null;
            var s = ReadFile(PathOf(slot), registry);
            if (s != null) return s;
            s = ReadFile(BackupOf(slot), registry);
            if (s != null) Debug.LogWarning($"[Forgotten] The world in slot {slot} couldn't be read: opening its backup instead.");
            return s;
        }

        static WorldSave ReadFile(string path, BlockRegistry registry)
        {
            if (!File.Exists(path)) return null;
            try { return FromBytes(File.ReadAllBytes(path), registry); }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't open a kept world: {e.Message}"); return null; }
        }

        public static void Delete(int slot)
        {
            Finish();
            existsCache.Remove(slot);
            foreach (var p in new[] { PathOf(slot), NewOf(slot), BackupOf(slot) })
                if (File.Exists(p)) File.Delete(p);
            nameCache.Remove(slot);
        }

        // Once, before the slots are first looked at: a slot whose file is missing but whose new or
        // backup copy is there (a save cut off between writing and swapping) gets that copy back -
        // the new one if it reads, else the backup.
        static bool recovered;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { recovered = false; nameCache.Clear(); existsCache.Clear(); Finish(); }
        static void RecoverAll()
        {
            recovered = true;
            existsCache.Clear();
            try
            {
                if (!Directory.Exists(Folder)) return;
                for (int slot = 0; slot < Slots; slot++)
                {
                    string path = PathOf(slot);
                    if (File.Exists(path)) continue;
                    foreach (var from in new[] { NewOf(slot), BackupOf(slot) })
                    {
                        if (!File.Exists(from) || ReadFile(from, null) == null) continue;
                        File.Move(from, path);
                        Debug.LogWarning($"[Forgotten] Slot {slot}'s world was found again (from {Path.GetFileName(from)}).");
                        break;
                    }
                }
            }
            catch (System.Exception e) { Debug.LogWarning($"[Forgotten] Couldn't look over the kept worlds: {e.Message}"); }
        }

        /// <summary>The first slot with nothing in it, or -1 if they're all taken.</summary>
        public static int FirstEmpty()
        {
            for (int i = 0; i < Slots; i++) if (!Exists(i)) return i;
            return -1;
        }

        // the names on the slots, read once each (just the start of the file)
        static readonly Dictionary<int, string> nameCache = new Dictionary<int, string>();
        /// <summary>The name of the world in a slot ("" for an empty slot, "?" if it can't be read).</summary>
        public static string NameIn(int slot)
        {
            if (!Exists(slot)) return "";
            if (nameCache.TryGetValue(slot, out var n)) return n;
            n = "?";
            try
            {
                using var f = File.OpenRead(PathOf(slot));
                using var zip = new GZipStream(f, CompressionMode.Decompress);
                using var r = new BinaryReader(zip);
                if (r.ReadString() == Magic) { r.ReadInt32(); n = r.ReadString(); if (n.Length == 0) n = "-"; }
            }
            catch { }
            nameCache[slot] = n;
            return n;
        }
    }
}
