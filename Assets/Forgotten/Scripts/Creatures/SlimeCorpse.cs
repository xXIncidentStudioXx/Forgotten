using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// (A stand-in. A slime's corpse is now blocks - Slime Corpse, half a block high, saved with the
    /// world: see PaleSlime.LeaveCorpse. This object is only left if that block isn't in the
    /// registry yet, e.g. before Forgotten > Rebuild Block Assets has run.)
    ///
    /// What's left of a slime cube once it's burnt out (see PaleSlime.Collapse): a slab of dead jelly
    /// two blocks across and half a block high, lying where it sank down - charred dark and brown,
    /// cloudier than the living thing, with none of its faint glow. It does nothing: it doesn't move,
    /// hear or eat, and you walk straight through it. If what's under it is dug away it drops.
    ///
    /// It lies there a long while (lastFor), then slowly sinks away into the ground; and like the slimes
    /// it's forgotten once you're far off (forgetBeyond). Corpses aren't saved with the world.
    /// </summary>
    public class SlimeCorpse : MonoBehaviour
    {
        /// <summary>How high it lies (blocks): the slime sinks down to this before it's left dead.</summary>
        public const float High = 0.5f;
        const float Size = PaleSlime.Size;

        [Tooltip("Seconds it lies there before it starts to sink away.")]
        public float lastFor = 600f;
        [Tooltip("Seconds it takes to sink away into the ground, once it does.")]
        public float sinkFor = 6f;
        [Tooltip("How far from you (blocks) it's forgotten, as the slimes are.")]
        public float forgetBeyond = 96f;

        /// <summary>Every corpse there is.</summary>
        public static readonly List<SlimeCorpse> All = new List<SlimeCorpse>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); }

        /// <summary>Leaves a corpse with its foot at foot (the middle of its underside).</summary>
        public static SlimeCorpse Make(Vector3 foot)
        {
            var go = new GameObject("Slime Cube Corpse");
            go.transform.position = foot;
            return go.AddComponent<SlimeCorpse>();
        }

        // (dead: charred dark and brown, cloudier - the light gets through it less - and no glow)
        static readonly Color DeadColour = new Color(0.2f, 0.15f, 0.09f, 0.82f);

        Transform slab;
        MeshRenderer slabR;
        MaterialPropertyBlock look;
        PlayerController player;
        float born, fallSpeed, skyAt = 1f, nextSkyAt;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Start()
        {
            born = Time.time;
            var jelly = PaleSlime.Jelly();
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Dead jelly";
            Destroy(go.GetComponent<Collider>());   // (nothing to bump into: you walk through it)
            slab = go.transform;
            slab.SetParent(transform, false);
            slab.localScale = new Vector3(Size, High, Size);
            slab.localPosition = new Vector3(0f, High * 0.5f, 0f);
            slabR = go.GetComponent<MeshRenderer>();
            if (jelly != null) slabR.sharedMaterial = jelly;
            slabR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            look = new MaterialPropertyBlock();
        }

        void Update()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || slab == null) return;
            float dt = Time.deltaTime;
            Vector3 p = transform.position;

            // forgotten, far off
            if (player == null) player = Bodies.FindPlayer();
            if (player != null)
            {
                Vector3 d = player.transform.position - p; d.y = 0f;
                if (d.magnitude > forgetBeyond) { Destroy(gameObject); return; }
            }

            // nothing under it (dug away): it drops
            if (!Resting(world, p))
            {
                fallSpeed = Mathf.Min(fallSpeed + 20f * dt, 30f);
                float to = p.y - fallSpeed * dt;
                // (down onto whatever's below: the first whole block under its footprint)
                int below = Mathf.FloorToInt(to);
                if (AnySolid(world, p, below)) { to = below + 1f; fallSpeed = 0f; }
                if (to < world.WorldFloorY - 8f) { Destroy(gameObject); return; }   // (out of the world)
                p.y = to; transform.position = p;
            }
            else fallSpeed = 0f;

            // after a long while it sinks away into the ground
            float age = Time.time - born;
            if (age > lastFor)
            {
                float k = Mathf.Clamp01((age - lastFor) / Mathf.Max(0.1f, sinkFor));
                float high = High * (1f - k);
                slab.localScale = new Vector3(Size, Mathf.Max(0.001f, high), Size);
                slab.localPosition = new Vector3(0f, high * 0.5f, 0f);
                if (k >= 1f) { Destroy(gameObject); return; }
            }

            // lit as the slime is: as much sky as it sees
            if (Time.time >= nextSkyAt)
            {
                nextSkyAt = Time.time + 0.5f;
                Vector3 c = p + Vector3.up * 0.25f;
                skyAt = Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f;
            }
            look.SetColor("_BaseColor", DeadColour);
            look.SetColor("_Emission", Color.black);
            look.SetFloat("_Sky", skyAt);
            slabR.SetPropertyBlock(look);
        }

        // something solid right under its footprint (the blocks its underside lies on)
        static bool Resting(BlockWorld world, Vector3 p) => AnySolid(world, p, Mathf.FloorToInt(p.y - 0.05f));

        static bool AnySolid(BlockWorld world, Vector3 p, int y)
        {
            float half = Size * 0.5f - 0.002f;
            for (int x = Mathf.FloorToInt(p.x - half); x <= Mathf.FloorToInt(p.x + half); x++)
                for (int z = Mathf.FloorToInt(p.z - half); z <= Mathf.FloorToInt(p.z + half); z++)
                    if (world.IsSolid(new Vector3Int(x, y, z))) return true;
            return false;
        }
    }
}
