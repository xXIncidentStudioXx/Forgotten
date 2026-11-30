using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// Bodies are solid (2026-10-25, user: "creatures and the player to not clip in/thru each other"): nothing
    /// stands inside anything else - you, rats, Dark Players and slime cubes.
    ///
    /// - You: PlayerController pushes you out of every rat and Dark Player you walk into (PushOutPlayer, sideways,
    ///   through its own block collision). Not out of a slime cube - walking into one, or it sliding onto you, is how
    ///   it gets you (PaleSlime.Engulf), and that's kept.
    /// - Each frame after everything has moved (LateUpdate), anything still overlapping something else is eased apart,
    ///   the lighter moving: a slime cube never (it's heavy, and slides on its own grid); a Dark Player out of you, a
    ///   slime or another Dark Player; a rat out of anything. A rat is only nudged inside the block it's standing in
    ///   (its walk runs block to block), and nothing is nudged into a block.
    /// - Rats also plan round each other: a block another rat, a slime or a Dark Player is in isn't on their way
    ///   (Rat.Search), so a horde queues up a tunnel and spreads round you instead of piling into one block.
    /// Made by itself when a scene loads.
    /// </summary>
    public class Bodies : MonoBehaviour
    {
        // the bodies as upright boxes, square across (half), feet to top
        const float RatHalf = 0.2f, RatHeight = 0.45f;
        const float DarkHalf = 0.3f, DarkHeight = 1.82f * PlayerModel.Scale;
        const float SlimeHalf = PaleSlime.Size * 0.5f, SlimeHeight = PaleSlime.Size;
        /// <summary>At most this much of an overlap is undone a frame (so a crowd eases apart, not jumps).</summary>
        const float MaxNudge = 0.12f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnLoaded;
            Make();
        }
        static void OnLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m) => Make();
        static void Make()
        {
            if (FindAnyObjectByType<Bodies>() != null) return;
            new GameObject("Bodies").AddComponent<Bodies>();
        }

        // ------------------------------------------------------------------ you

        /// <summary>How far (sideways) to move your body (feet at feet, a square 2·radius across, height high) so
        /// it's in no living rat or Dark Player. Not slime cubes: they're meant to take you in.</summary>
        public static Vector3 PushOutPlayer(Vector3 feet, float radius, float height)
        {
            Vector3 push = Rat.PushOut(feet, radius, height);
            push += Beast.PushOut(feet + push, radius, height);   // (and out of a farm animal's turned body, 2026-10-28)
            foreach (var d in DarkPlayer.All)
            {
                if (d == null || !d.Alive) continue;
                if (SquarePush(feet + push, radius, height, d.transform.position, DarkHalf, DarkHeight, out var out1)) push += out1;
            }
            push.y = 0f;
            return Vector3.ClampMagnitude(push, 0.5f);
        }

        // how far to move a (square, upright) out of b, sideways along the shorter way; false if they don't overlap
        static bool SquarePush(Vector3 a, float ah, float aHeight, Vector3 b, float bh, float bHeight, out Vector3 push)
        {
            push = Vector3.zero;
            if (a.y >= b.y + bHeight - 0.05f || a.y + aHeight <= b.y + 0.05f) return false;   // (one above the other)
            float dx = a.x - b.x, dz = a.z - b.z;
            float ox = ah + bh - Mathf.Abs(dx), oz = ah + bh - Mathf.Abs(dz);
            if (ox <= 0f || oz <= 0f) return false;
            if (ox < oz) push = new Vector3(dx >= 0f ? ox : -ox, 0f, 0f);
            else push = new Vector3(0f, 0f, dz >= 0f ? oz : -oz);
            if (Mathf.Abs(dx) < 1e-4f && Mathf.Abs(dz) < 1e-4f) push = new Vector3(ox, 0f, 0f);   // (exactly on top: some way)
            return true;
        }

        // ------------------------------------------------------------------ everything else, eased apart

        struct Body { public Component who; public Vector3 at; public float half, height; public int kind; }   // kind: 0 player, 1 rat, 2 dark, 3 slime, 4 farm animal, 5 chicken
        readonly List<Body> bodies = new List<Body>();

        void LateUpdate()
        {
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading || MainMenu.IsOpen) return;
            bodies.Clear();
            var pc = FindPlayer();
            if (pc != null && !PlayerStats.Dead && !PlayerController.Ghost) bodies.Add(new Body { who = pc, at = pc.transform.position, half = pc.radius, height = pc.BodyHeight, kind = 0 });
            foreach (var r in Rat.All) if (r != null && !r.IsDead && r.isActiveAndEnabled) bodies.Add(new Body { who = r, at = r.transform.position, half = RatHalf, height = RatHeight, kind = 1 });
            foreach (var d in DarkPlayer.All) if (d != null && d.Alive && d.isActiveAndEnabled) bodies.Add(new Body { who = d, at = d.transform.position, half = DarkHalf, height = DarkHeight, kind = 2 });
            foreach (var s in PaleSlime.All) if (s != null && !s.IsDying && !s.Squeezing && s.isActiveAndEnabled) bodies.Add(new Body { who = s, at = s.transform.position, half = SlimeHalf, height = SlimeHeight, kind = 3 });
            foreach (var g in Beast.All) if (g != null && !g.IsDead && g.isActiveAndEnabled) bodies.Add(new Body { who = g, at = g.transform.position, half = g.SquareHalf, height = g.SquareHeight, kind = g.species == Species.Chicken || g.species == Species.Quail ? 5 : 4 });   // (farm animals, 2026-10-28; a chicken light - a quail too)
            if (bodies.Count < 2) return;

            for (int i = 0; i < bodies.Count; i++)
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    var a = bodies[i]; var b = bodies[j];
                    if (a.kind == 3 && b.kind == 3) continue;   // (slimes keep apart on their own: PaleSlime.BumpsSlime)
                    if (a.kind == 2 && b.kind == 2) continue;   // (and Dark Players: DarkPlayer.Unstack)
                    if ((a.kind == 0 && b.kind >= 4) || (a.kind >= 4 && b.kind == 0)) continue;   // (you and a farm animal: PushOutPlayer, by its turned body)
                    if ((a.kind == 0 && b.kind == 3) || (a.kind == 3 && b.kind == 0)) continue;   // (a slime takes you in: that's its bite)
                    if (!SquarePush(a.at, a.half, a.height, b.at, b.half, b.height, out var push)) continue;
                    // who gives way: the lighter (you only to nothing here - PlayerController moves you itself)
                    float wa = Weight(a.kind), wb = Weight(b.kind);
                    bool aMoves = a.kind != 0 && a.kind != 3, bMoves = b.kind != 0 && b.kind != 3;
                    if (!aMoves && !bMoves) continue;
                    float shareA = !aMoves ? 0f : !bMoves ? 1f : wb / (wa + wb);
                    if (shareA > 0f) Nudge(world, ref a, push * shareA);
                    if (shareA < 1f) Nudge(world, ref b, -push * (1f - shareA));
                    bodies[i] = a; bodies[j] = b;
                }
        }

        static float Weight(int kind) => kind == 1 ? 1f : kind == 2 ? 4f : kind == 4 ? 6f : kind == 5 ? 1.5f : 1000f;

        // moves a body by up to MaxNudge of push, if it doesn't go into a block (a rat: and stays in its own block)
        static void Nudge(BlockWorld world, ref Body b, Vector3 push)
        {
            push = Vector3.ClampMagnitude(push, MaxNudge);
            Vector3 to = b.at + push;
            if (b.kind == 1)
            {
                var rat = (Rat)b.who;
                var n = rat.Node;
                to.x = Mathf.Clamp(to.x, n.x + 0.1f, n.x + 0.9f);
                to.z = Mathf.Clamp(to.z, n.z + 0.1f, n.z + 0.9f);
            }
            if ((to - b.at).sqrMagnitude < 1e-10f || !Clear(world, to, b.half, b.height)) return;
            b.who.transform.position = to;
            b.at = to;
        }

        // nothing solid in the cells a body this wide and tall would take, standing here
        static bool Clear(BlockWorld world, Vector3 feet, float half, float height)
        {
            int x0 = Mathf.FloorToInt(feet.x - half + 0.02f), x1 = Mathf.FloorToInt(feet.x + half - 0.02f);
            int z0 = Mathf.FloorToInt(feet.z - half + 0.02f), z1 = Mathf.FloorToInt(feet.z + half - 0.02f);
            int y0 = Mathf.FloorToInt(feet.y + 0.05f), y1 = Mathf.FloorToInt(feet.y + height - 0.05f);
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                    for (int y = y0; y <= y1; y++)
                    {
                        var c = new Vector3Int(x, y, z);
                        if (!world.IsSolid(c)) continue;
                        if (y == y0 && c.y + world.HeightOf(c) <= feet.y + 0.05f) continue;   // (a slab it's standing on)
                        return false;
                    }
            return true;
        }

        static PlayerController cached;
        static float nextLook;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFind() { cached = null; nextLook = 0f; }
        /// <summary>The player, for every creature (looked for at most twice a second while there's none - not a search of the
        /// scene by each creature each frame, 2026-10-30).</summary>
        public static PlayerController FindPlayer()
        {
            if (cached == null && Time.unscaledTime >= nextLook)
            {
                cached = FindAnyObjectByType<PlayerController>();
                if (cached == null) nextLook = Time.unscaledTime + 0.5f;
            }
            return cached;
        }

        // ------------------------------------------------------------------ for the rats' way-finding

        static readonly HashSet<Vector3Int> taken = new HashSet<Vector3Int>();
        /// <summary>The blocks other bodies are in, for a rat planning its way (not this rat's own): other rats'
        /// blocks, every block a slime cube fills, a Dark Player's feet and head.</summary>
        public static HashSet<Vector3Int> TakenFor(Rat me)
        {
            taken.Clear();
            foreach (var r in Rat.All)
                if (r != null && r != me && !r.IsDead && r.isActiveAndEnabled) taken.Add(r.Node);
            foreach (var s in PaleSlime.All)
            {
                if (s == null || s.IsDying || !s.isActiveAndEnabled) continue;
                Vector3 p = s.transform.position;
                int x0 = Mathf.FloorToInt(p.x - SlimeHalf + 0.05f), x1 = Mathf.FloorToInt(p.x + SlimeHalf - 0.05f);
                int z0 = Mathf.FloorToInt(p.z - SlimeHalf + 0.05f), z1 = Mathf.FloorToInt(p.z + SlimeHalf - 0.05f);
                int y0 = Mathf.FloorToInt(p.y + 0.05f), y1 = Mathf.FloorToInt(p.y + SlimeHeight - 0.05f);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++) for (int y = y0; y <= y1; y++) taken.Add(new Vector3Int(x, y, z));
            }
            foreach (var d in DarkPlayer.All)
            {
                if (d == null || !d.Alive) continue;
                var c = Vector3Int.FloorToInt(d.transform.position + Vector3.up * 0.05f);
                taken.Add(c); taken.Add(c + Vector3Int.up);
            }
            return taken;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cached = null; taken.Clear(); }
    }
}
