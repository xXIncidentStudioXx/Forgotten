using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// Stakes (2026-10-29 17:27, user: "Ok lets add shrapend sticks"; chose "Stakes / traps" among their uses): a sharpened stick planted
    /// point-up in the top of a block (Right Mouse on the top of a block with one in hand - BlockInteractor), its foot sunk a little into
    /// the ground, at a slight lean. Whatever runs into one is hurt - you, a rat, a farm animal, a Dark Player - 2 points, again each
    /// second it stays on it; the bigger the stick, the taller the stake (small 0.4 of a block, medium 0.65, large 0.9). Holding Right Mouse
    /// on one with an empty hand pulls it up (the stick back, still sharp); a click knocks it over (it falls where it stood). It falls
    /// over too if the block under it goes. Kept with the world (WorldSave version 30). Made by BlockInteractor, with the campfires.
    /// </summary>
    public class Stakes : MonoBehaviour
    {
        /// <summary>How tall a stake of each size stands (blocks).</summary>
        static readonly float[] Heights = { 0.4f, 0.65f, 0.9f };
        /// <summary>How far its foot goes into the ground (blocks).</summary>
        const float Sink = 0.12f;
        /// <summary>What it does to what runs into it, and how often.</summary>
        const float Damage = 2f, Every = 1f;
        /// <summary>Half its hit box across (blocks).</summary>
        const float HalfAcross = 0.1f;

        class Stake { public ItemStack item; public float yaw; public GameObject go; }
        readonly Dictionary<Vector3Int, Stake> placed = new Dictionary<Vector3Int, Stake>();
        readonly Dictionary<Object, float> nextHurt = new Dictionary<Object, float>();
        readonly List<Vector3Int> blunt = new List<Vector3Int>();
        float tick;

        public static Stakes Instance { get; private set; }
        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            var kept = WorldSave.Pending;
            if (kept != null && kept.stakes.Count > 0)
            {
                foreach (var k in kept.stakes)
                {
                    var it = k.item != null && k.item.Count > 0 ? Inventory.FromKeptItem(k.item[0]) : default;
                    if (SharpStick.Is(it)) Put(k.at, it, k.yaw);
                }
                kept.stakes.Clear();
            }
        }

        /// <summary>Every stake, for keeping with the world.</summary>
        public static void Keep(WorldSave s)
        {
            if (Instance == null) return;
            foreach (var kv in Instance.placed)
                s.stakes.Add(new WorldSave.KeptStake { at = kv.Key, yaw = kv.Value.yaw, item = new List<WorldSave.KeptItem> { Inventory.KeptItemOf(kv.Value.item) } });
        }

        public bool Has(Vector3Int cell) => placed.ContainsKey(cell);
        static float HeightOf(ItemStack s) => Heights[Mathf.Clamp(SharpStick.Size(s.kind), 0, 2)];
        /// <summary>Its hit box (world): the stick standing in its cell.</summary>
        public bool Bounds(Vector3Int cell, out Vector3 center, out Vector3 half)
        {
            center = default; half = default;
            if (!placed.TryGetValue(cell, out var st)) return false;
            float h = HeightOf(st.item);
            center = (Vector3)cell + new Vector3(0.5f, h * 0.5f, 0.5f);
            half = new Vector3(HalfAcross, h * 0.5f, HalfAcross);
            return true;
        }

        /// <summary>The nearest stake the ray hits within maxDist.</summary>
        public bool Raycast(Vector3 origin, Vector3 dir, float maxDist, out Vector3Int cell, out float dist)
        {
            cell = default; dist = maxDist;
            bool found = false;
            foreach (var kv in placed)
            {
                Bounds(kv.Key, out var c, out var hb);
                if (Torches.RayBox(origin, dir, c - hb, c + hb, out float t) && t < dist) { dist = t; cell = kv.Key; found = true; }
            }
            return found;
        }

        /// <summary>Plants one sharpened stick in an air cell over a block. False if there's one there already or it isn't sharpened.</summary>
        public bool Place(Vector3Int cell, ItemStack stick, float yaw)
        {
            if (placed.ContainsKey(cell) || !SharpStick.Is(stick)) return false;
            Put(cell, stick.With(1), yaw);
            return true;
        }

        /// <summary>Takes it up; the stick it was (still sharp).</summary>
        public bool Remove(Vector3Int cell, out ItemStack stick)
        {
            stick = default;
            if (!placed.TryGetValue(cell, out var st)) return false;
            stick = st.item;
            if (st.go != null) Destroy(st.go);
            placed.Remove(cell);
            return true;
        }

        /// <summary>Stakes whose block has gone (or whose cell has filled) fall over where they stood.</summary>
        public void RemoveUnsupported(BlockWorld world)
        {
            gone.Clear();
            foreach (var kv in placed) if (!world.IsSolid(kv.Key - Vector3Int.up) || world.HasBlock(kv.Key)) gone.Add(kv.Key);
            foreach (var c in gone) if (Remove(c, out var it)) DroppedItems.Pop(it, c);
        }
        readonly List<Vector3Int> gone = new List<Vector3Int>();

        void Put(Vector3Int cell, ItemStack stick, float yaw)
        {
            var st = new Stake { item = stick, yaw = yaw };
            placed[cell] = st;
            Build(cell, st);
        }

        // its look: the sharpened stick's own model (DroppedItems' look of it - the point on its long axis' far end) stood point-up, sized to
        // its stake's height, leant a little, its foot sunk into the ground
        void Build(Vector3Int cell, Stake st)
        {
            if (st.go != null) Destroy(st.go);
            var go = new GameObject($"Stake {cell.x},{cell.y},{cell.z}");
            go.transform.SetParent(transform, false);
            go.transform.position = (Vector3)cell + new Vector3(0.5f, 0f, 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, st.yaw, 0f);
            st.go = go;
            if (!DroppedItems.LookFor(st.item, out var mesh, out var mats, out _, out _) || mesh == null) return;
            int axis = SharpStick.LongAxis(mesh);
            var along = Vector3.zero; along[axis] = 1f;
            var b = mesh.bounds;
            float len = b.size[axis];
            if (len <= 0.0001f) return;
            float k = (HeightOf(st.item) + Sink) / len;
            var stand = Quaternion.Euler(4f, 0f, 3f) * Quaternion.FromToRotation(along, Vector3.up);   // (its point up, a slight lean)
            var model = new GameObject("Model");
            model.transform.SetParent(go.transform, false);
            model.transform.localRotation = stand;
            model.transform.localScale = Vector3.one * k;
            // (its middle over the cell's middle, its foot Sink under the ground)
            var foot = b.center; foot[axis] = b.min[axis];
            model.transform.localPosition = -(stand * (foot * k)) + Vector3.down * Sink;
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = model.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var world = BlockWorld.Instance;
            float sky = world != null ? Chunk.SkyAtWorld(world, cell.x, cell.y, cell.z) / 255f : 1f;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block); block.SetFloat("_Sky", sky); r.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------ what runs into one

        void Update()
        {
            if (placed.Count == 0) return;
            tick -= Time.deltaTime;
            if (tick > 0f) return;
            tick = 0.15f;
            float now = Time.time;
            blunt.Clear();
            foreach (var kv in placed)
            {
                Bounds(kv.Key, out var c, out var hb);
                Vector3 top = c + Vector3.up * hb.y;
                // you (not in creative's flight, not dead)
                var stats = PlayerStats.Instance;
                int hits = 0;
                if (stats != null && !PlayerStats.Dead && On(stats.transform.position, kv.Key, hb.y * 2f, 0.32f) && Ready(stats, now))
                    { stats.Hurt(Damage, top); hits++; }
                foreach (var r in Rat.All) if (r != null && On(r.transform.position, kv.Key, hb.y * 2f, 0.2f) && Ready(r, now)) { r.Hit(top, Damage); hits++; }
                foreach (var a in Beast.All) if (a != null && On(a.transform.position, kv.Key, hb.y * 2f, 0.35f) && Ready(a, now)) { a.Hit(top, Damage); hits++; }
                foreach (var d in DarkPlayer.All) if (d != null && On(d.transform.position, kv.Key, hb.y * 2f, 0.32f) && Ready(d, now)) { d.Hit(top, Damage, false); hits++; }
                // each hurt wears its point (2026-10-29 17:42); worn blunt, it falls over where it stood - a plain stick
                if (hits > 0 && SharpStick.Wear(ref kv.Value.item, hits)) blunt.Add(kv.Key);
            }
            foreach (var c in blunt) if (Remove(c, out var dull)) DroppedItems.Pop(dull, c);
        }

        // standing on (or in) the stake's cell: its feet within the stake's height of the ground there, their body over the stick
        static bool On(Vector3 feet, Vector3Int cell, float height, float bodyHalf)
        {
            float dx = Mathf.Abs(feet.x - (cell.x + 0.5f)), dz = Mathf.Abs(feet.z - (cell.z + 0.5f));
            float r = HalfAcross + bodyHalf;
            return dx < r && dz < r && feet.y > cell.y - 0.25f && feet.y < cell.y + height;
        }
        bool Ready(Object who, float now)
        {
            if (nextHurt.TryGetValue(who, out float t) && now < t) return false;
            nextHurt[who] = now + Every;
            if (nextHurt.Count > 256) nextHurt.Clear();   // (the dead and gone forgotten now and then)
            return true;
        }
    }
}
