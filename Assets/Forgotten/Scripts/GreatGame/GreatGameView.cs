using System.Collections.Generic;
using Forgotten.Blocks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.TheGreatGame
{
    /// <summary>
    /// F7 shows the Great Game's survey of the chunks round you: each chunk outlined in its colour -
    /// green (ground to stand on), blue (caves: ground under cover), yellow (open air or water),
    /// red (not viable) - and, top left,
    /// what the chunk you're in is. F7 again hides it. (For working on the Great Game; nothing in
    /// play depends on it.)
    /// </summary>
    public class GreatGameView : MonoBehaviour
    {
        [Tooltip("How many chunks out from yours to outline, across and up/down.")]
        public int across = 3, upDown = 1;

        bool showing;
        /// <summary>Is the F7 view up? (HitBoxView shows the hit boxes with it too.)</summary>
        public static bool Showing { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetShowing() { Showing = false; }
        void OnDisable() { Showing = false; }
        Mesh wire;
        Material[] mats;
        Material awakeMat;
        GUIStyle style;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f7Key.wasPressedThisFrame) showing = !showing;
            Showing = showing;
            if (!showing) return;
            var world = BlockWorld.Instance;
            if (world == null || world.IsLoading) return;
            if (wire == null) wire = WireCube();
            if (mats == null)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                mats = new Material[4];
                for (int i = 0; i < mats.Length; i++) { var c = ChunkSurveyor.ColorOf((Viability)i); c.a = 0.9f; mats[i] = new Material(sh) { color = c, name = "Great Game " + (Viability)i }; }
            }
            var here = BlockWorld.ChunkOf(Vector3Int.FloorToInt(world.ViewerPosition));
            float S = Chunk.Size;
            // the awake box: the Great Game's working space round you (bigger than what's loaded)
            if (awakeMat == null) awakeMat = new Material(mats[0].shader) { color = new Color(0.85f, 0.85f, 0.95f, 0.9f), name = "Great Game Awake Box" };
            {
                int h = world.AwakeHalfSize;
                var c = world.AwakeCenter;
                float lo = world.AwakeMinLayer * S, hi = (world.AwakeMaxLayer + 1) * S;   // (only the layers near you are awake)
                var centre = new Vector3((c.x + 0.5f) * S, (lo + hi) * 0.5f, (c.y + 0.5f) * S);
                var size = new Vector3((2 * h + 1) * S, hi - lo, (2 * h + 1) * S);
                Graphics.DrawMesh(wire, Matrix4x4.TRS(centre, Quaternion.identity, size), awakeMat, 0, null, 0, null, false, false);
            }
            for (int x = -across; x <= across; x++)
                for (int z = -across; z <= across; z++)
                    for (int y = -upDown; y <= upDown; y++)
                    {
                        var cc = here + new Vector3Int(x, y, z);
                        if (!world.TryGetSurvey(cc, out var s)) continue;
                        // (a little inside its chunk, so neighbours' outlines don't sit on each other)
                        var m = Matrix4x4.TRS(((Vector3)cc + Vector3.one * 0.5f) * S, Quaternion.identity, Vector3.one * (S - 0.6f));
                        Graphics.DrawMesh(wire, m, mats[(int)s.viability], 0, null, 0, null, false, false);
                    }
            DrawTokens(here);
        }

        // ---- the tokens, seen (2026-10-25, user: "give tokens a visual representation in game for F7"): each creature
        // kept as a token a little cube floating in the middle of its chunk - pale a slime cube, brown a rat, grey a
        // corpse token (flat) - a horde in a row of its own with a pale box round it, the lone ones in rows of four.
        // Drawn through everything (the tokens are in the dark, in chunks you mostly can't see into), for the chunks
        // within TokenReach chunks across and TokenReachUp up or down of yours.
        const int TokenReach = 8, TokenReachUp = 3;
        const float TokenSize = 1f, TokenGap = 1.6f;
        Mesh cube;   // (Unity's own cube: not ours to destroy)
        Material slimeMat, ratMat, otherMat, corpseMat, hordeMat, bagMat;
        // each kind its own token colour (2026-11-08, user: "Ok lets put a token for the spider") - the spider's a dark body with its
        // eight legs splayed (SpiderToken), the rest plain cubes in their colours
        static readonly (string kind, Color c, string hex)[] KindColors =
        {
            ("cow", new Color(0.36f, 0.24f, 0.16f, 0.9f), "5C3D29"), ("sheep", new Color(0.93f, 0.91f, 0.84f, 0.9f), "EDE8D6"),
            ("pig", new Color(0.93f, 0.6f, 0.62f, 0.9f), "ED999E"), ("chicken", new Color(0.95f, 0.85f, 0.35f, 0.9f), "F2D959"),
            ("quail", new Color(0.66f, 0.55f, 0.38f, 0.9f), "A88C61"), ("bear", new Color(0.22f, 0.15f, 0.1f, 0.9f), "38261A"),
            ("spider", new Color(0.55f, 0.06f, 0.08f, 0.95f), "8C0F14"),
        };
        readonly Dictionary<string, Material> kindMats = new Dictionary<string, Material>();
        Material MatOf(string kind)
        {
            if (kind == "slime_cube") return slimeMat;
            if (kind == "rat") return ratMat;
            if (kindMats.TryGetValue(kind, out var m)) return m;
            foreach (var k in KindColors) if (k.kind == kind) return kindMats[kind] = OnTop(k.c, "Token: " + kind);
            return otherMat;
        }
        // the spider's token: a squat dark body, its eight legs out from it, bent down at the knee
        void SpiderToken(Vector3 at, Material mat)
        {
            float s = TokenSize;
            Graphics.DrawMesh(cube, Matrix4x4.TRS(at, Quaternion.identity, new Vector3(0.5f, 0.32f, 0.85f) * s), mat, 0, null, 0, null, false, false);
            float[] outs = { 35f, 70f, 110f, 145f };
            for (int sd = -1; sd <= 1; sd += 2)
                for (int i = 0; i < 4; i++)
                {
                    var q = Quaternion.Euler(0f, sd * outs[i], 0f);
                    Vector3 hip = at + q * Vector3.forward * (0.2f * s), knee = hip + q * (Vector3.forward * 0.45f + Vector3.up * 0.3f) * s, foot = knee + q * (Vector3.forward * 0.3f + Vector3.down * 0.65f) * s;
                    Leg(hip, knee); Leg(knee, foot);
                }
            void Leg(Vector3 a, Vector3 b)
            {
                var d = b - a;
                Graphics.DrawMesh(cube, Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d), new Vector3(0.08f * s, 0.08f * s, d.magnitude)), mat, 0, null, 0, null, false, false);
            }
        }

        // what it made for itself goes with it (2026-10-30)
        void OnDestroy()
        {
            if (wire != null) Destroy(wire);
            if (mats != null) foreach (var m in mats) if (m != null) Destroy(m);
            foreach (var m in new[] { awakeMat, slimeMat, ratMat, otherMat, corpseMat, hordeMat, bagMat }) if (m != null) Destroy(m);
            foreach (var m in kindMats.Values) if (m != null) Destroy(m);
            kindMats.Clear();
        }
        readonly Dictionary<Vector3Int, List<(string kind, int group)>> tokensAt = new Dictionary<Vector3Int, List<(string, int)>>();
        readonly Dictionary<Vector3Int, List<string>> corpsesAt = new Dictionary<Vector3Int, List<string>>();
        readonly Dictionary<Vector3Int, List<int>> bagsAt = new Dictionary<Vector3Int, List<int>>();
        readonly List<List<string>> rows = new List<List<string>>();
        readonly List<bool> rowIsHorde = new List<bool>();

        static Material OnTop(Color c, string name)
        {
            // (UI/Default draws over everything once its depth test is turned off; else the usual, behind things)
            var sh = Shader.Find("UI/Default");
            var m = new Material(sh != null ? sh : Shader.Find("Sprites/Default")) { color = c, name = name };
            if (sh != null) m.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            m.renderQueue = 4000;
            return m;
        }

        void DrawTokens(Vector3Int here)
        {
            if (cube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube = tmp.GetComponent<MeshFilter>().sharedMesh;
                Destroy(tmp);
            }
            if (slimeMat == null)
            {
                slimeMat = OnTop(new Color(0.86f, 0.95f, 0.86f, 0.85f), "Token: Slime Cube");
                ratMat = OnTop(new Color(0.62f, 0.42f, 0.27f, 0.9f), "Token: Rat");
                otherMat = OnTop(new Color(0.9f, 0.3f, 0.9f, 0.9f), "Token: Other");
                corpseMat = OnTop(new Color(0.42f, 0.41f, 0.4f, 0.85f), "Token: Corpse");
                hordeMat = OnTop(new Color(0.95f, 0.95f, 1f, 0.9f), "Token: Horde");
            }
            if (bagMat == null) bagMat = OnTop(new Color(0.78f, 0.66f, 0.38f, 0.9f), "Token: Bag");
            bool Near(Vector3Int cc) => Mathf.Abs(cc.x - here.x) <= TokenReach && Mathf.Abs(cc.z - here.z) <= TokenReach && Mathf.Abs(cc.y - here.y) <= TokenReachUp;
            tokensAt.Clear(); corpsesAt.Clear(); bagsAt.Clear();   // (the chunks themselves too - kept, they piled up as you travelled)
            Forgotten.Creatures.CreatureKeeper.ForEachToken((cc, kind, group) =>
            {
                if (!Near(cc)) return;
                if (!tokensAt.TryGetValue(cc, out var l)) tokensAt[cc] = l = new List<(string, int)>();
                l.Add((kind, group));
            });
            Forgotten.Creatures.CreatureKeeper.ForEachCorpse((cc, kind) =>
            {
                if (!Near(cc)) return;
                if (!corpsesAt.TryGetValue(cc, out var l)) corpsesAt[cc] = l = new List<string>();
                l.Add(kind);
            });
            Forgotten.Player.PlayerRemains.ForEachBagToken((cc, stacks) =>
            {
                if (!Near(cc)) return;
                if (!bagsAt.TryGetValue(cc, out var l)) bagsAt[cc] = l = new List<int>();
                l.Add(stacks);
            });
            float S = Chunk.Size;
            foreach (var kv in tokensAt)
            {
                if (kv.Value.Count == 0) continue;
                // the rows: each horde its own, the lone ones four to a row
                rows.Clear(); rowIsHorde.Clear();
                var hordes = new Dictionary<int, List<string>>();
                List<string> loose = null;
                foreach (var (kind, group) in kv.Value)
                {
                    if (group != 0)
                    {
                        if (!hordes.TryGetValue(group, out var h)) { hordes[group] = h = new List<string>(); rows.Add(h); rowIsHorde.Add(true); }
                        h.Add(kind);
                    }
                    else
                    {
                        if (loose == null || loose.Count >= 4) { loose = new List<string>(); rows.Add(loose); rowIsHorde.Add(false); }
                        loose.Add(kind);
                    }
                }
                Vector3 mid = ((Vector3)kv.Key + Vector3.one * 0.5f) * S;
                for (int r = 0; r < rows.Count; r++)
                {
                    var row = rows[r];
                    float z = (r - (rows.Count - 1) * 0.5f) * TokenGap;
                    for (int i = 0; i < row.Count; i++)
                    {
                        float x = (i - (row.Count - 1) * 0.5f) * TokenGap;
                        var mat = MatOf(row[i]);
                        if (row[i] == "spider") SpiderToken(mid + new Vector3(x, 0f, z), mat);
                        else Graphics.DrawMesh(cube, Matrix4x4.TRS(mid + new Vector3(x, 0f, z), Quaternion.identity, Vector3.one * TokenSize), mat, 0, null, 0, null, false, false);
                    }
                    if (rowIsHorde[r])
                    {
                        // (a pale box round the horde)
                        var size = new Vector3(row.Count * TokenGap, TokenGap, TokenGap) - Vector3.one * (TokenGap - TokenSize) * 0.4f;
                        Graphics.DrawMesh(wire, Matrix4x4.TRS(mid + new Vector3(0f, 0f, z), Quaternion.identity, size), hordeMat, 0, null, 0, null, false, false);
                    }
                }
            }
            // corpse tokens: flat grey slabs, a little below the middle
            foreach (var kv in corpsesAt)
            {
                Vector3 mid = ((Vector3)kv.Key + Vector3.one * 0.5f) * S + Vector3.down * 3f;
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    float x = (i - (kv.Value.Count - 1) * 0.5f) * TokenGap;
                    Graphics.DrawMesh(cube, Matrix4x4.TRS(mid + new Vector3(x, 0f, 0f), Quaternion.identity, new Vector3(TokenSize, TokenSize * 0.35f, TokenSize)), corpseMat, 0, null, 0, null, false, false);
                }
            }
            // bag tokens (2026-11-07): a little sack each - a squat block with its neck on top - a little above the middle, in rows
            // of four; a fuller bag a little bigger
            foreach (var kv in bagsAt)
            {
                Vector3 mid = ((Vector3)kv.Key + Vector3.one * 0.5f) * S + Vector3.up * 3f;
                int rowsN = (kv.Value.Count + 3) / 4;
                for (int i = 0; i < kv.Value.Count; i++)
                {
                    int r = i / 4, inRow = Mathf.Min(4, kv.Value.Count - r * 4);
                    float x = (i % 4 - (inRow - 1) * 0.5f) * TokenGap, z = (r - (rowsN - 1) * 0.5f) * TokenGap;
                    float k = TokenSize * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01((kv.Value[i] - 1) / 8f));
                    var at = mid + new Vector3(x, 0f, z);
                    Graphics.DrawMesh(cube, Matrix4x4.TRS(at, Quaternion.identity, new Vector3(k, k * 0.7f, k * 0.85f)), bagMat, 0, null, 0, null, false, false);
                    Graphics.DrawMesh(cube, Matrix4x4.TRS(at + Vector3.up * k * 0.5f, Quaternion.identity, new Vector3(k * 0.35f, k * 0.3f, k * 0.35f)), bagMat, 0, null, 0, null, false, false);
                }
            }
        }

        void OnGUI()
        {
            if (!showing) return;
            var world = BlockWorld.Instance;
            if (world == null) return;
            var here = BlockWorld.ChunkOf(Vector3Int.FloorToInt(world.ViewerPosition));
            if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true };
            string line;
            if (world.TryGetSurvey(here, out var s))
            {
                string name = ChunkSurveyor.NameOf(s.viability);
                string hex = ColorUtility.ToHtmlStringRGB(ChunkSurveyor.ColorOf(s.viability));
                line = $"THE GREAT GAME  (F7)\nchunk {here.x}, {here.y}, {here.z}: <color=#{hex}>{name}</color>\n" +
                       $"{s.footholds} places to stand   air {s.air:P0}  water {s.water:P0}  lava {s.lava:P0}  solid {s.solid:P0}";
            }
            else line = $"THE GREAT GAME  (F7)\nchunk {here.x}, {here.y}, {here.z}: not surveyed yet";
            // the creatures kept as tokens in chunks that aren't loaded
            var totals = Forgotten.Creatures.CreatureKeeper.TokenTotals(out int tokenChunks);
            if (totals.Count == 0) line += "\ntokens: none";
            else
            {
                var parts = new System.Collections.Generic.List<string>();
                foreach (var kv in totals) parts.Add($"{kv.Value} {kv.Key.Replace('_', ' ')}");
                line += $"\ntokens: {string.Join(", ", parts)}  (in {tokenChunks} chunks)";
            }
            // hordes: tokens banded together, wandering as one
            var hordes = Forgotten.Creatures.CreatureKeeper.Hordes();
            if (hordes.Count > 0)
            {
                var hp = new System.Collections.Generic.List<string>();
                foreach (var h in hordes) hp.Add($"{h.size} {h.kind.Replace('_', ' ')}");
                line += $"\nhordes: {string.Join(", ", hp)}";
            }
            // token fights: how many, and who died
            var kills = Forgotten.Creatures.CreatureKeeper.TokenKills(out int fightCount);
            if (fightCount > 0)
            {
                var kp = new System.Collections.Generic.List<string>();
                foreach (var kv in kills) kp.Add($"{kv.Value} {kv.Key.Replace('_', ' ')}");
                line += $"\nfights: {fightCount}  killed: {string.Join(", ", kp)}";
            }
            // corpse tokens: the dead lying in chunks not loaded, to be laid down as corpses when they are
            var dead = Forgotten.Creatures.CreatureKeeper.CorpseTotals(out int corpseChunks);
            if (dead.Count > 0)
            {
                var dp = new System.Collections.Generic.List<string>();
                foreach (var kv in dead) dp.Add($"{kv.Value} {kv.Key.Replace('_', ' ')}");
                line += $"\ncorpses waiting: {string.Join(", ", dp)}  (in {corpseChunks} chunks)";
            }
            // bag tokens: the bags of dropped things lying about, near or far
            int bags = Forgotten.Player.PlayerRemains.BagTokenTotals(out int bagStacks, out int bagChunks);
            if (bags > 0) line += $"\nbags lying: {bags} holding {bagStacks} stacks  (in {bagChunks} chunks)";
            line += $"\nawake box: {world.AwakeHalfSize * 2 + 1} x {world.AwakeHalfSize * 2 + 1} chunks (pale outline)";
            if (Forgotten.Creatures.CreatureKeeper.Populating) line += "\na new world: filling in its creatures round you";   // (2026-11-08)
            {   // (new ones come in a wave each nightfall - 2026-11-08 18:42)
                int wd = Forgotten.Creatures.CreatureKeeper.LastWaveDay;
                string waits = Forgotten.Creatures.CreatureKeeper.Awaited();   // (kinds whose day hasn't come - 2026-11-08 22:41)
                if (waits.Length > 0) line += "\nnot yet: " + waits;
                line += wd == int.MinValue ? "\nnew creatures: in a wave at nightfall (none yet this session)" : $"\nnew creatures: a wave each nightfall - the last on day {wd + 1}, {Forgotten.Creatures.CreatureKeeper.LastWaveCount} new";
            }
            line += "\ntokens shown: <color=#DBF2DB>slime cube</color>  <color=#9E6B45>rat</color>";
            foreach (var k in KindColors) line += $"  <color=#{k.hex}>{k.kind}</color>";
            line += "  <color=#6B6966>corpse</color>  <color=#C7A861>bag</color>  (a horde boxed; the spider with its legs)";
            // tokens in the loaded chunks round you, waiting to be gathered up
            int near = Forgotten.Creatures.CreatureKeeper.LoadedWaiting(world, out int nearChunks, out float soonest);
            if (near > 0)
                line += $"\nround you: {near} in {nearChunks} loaded chunks, next gathered in {soonest:0}s";
            // the ones you've gathered up, waiting for a spawner to bring them in round you
            var got = Forgotten.Creatures.CreatureKeeper.CollectedTotals();
            if (got.Count > 0)
            {
                var gp = new System.Collections.Generic.List<string>();
                foreach (var kv in got) gp.Add($"{kv.Value} {kv.Key.Replace('_', ' ')}");
                line += $"\ngathered (spawn first): {string.Join(", ", gp)}";
            }
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.Label(new Rect(13, 13, 900, 300), StripColor(line), style);
            GUI.color = Color.white;
            GUI.Label(new Rect(12, 12, 900, 300), line, style);
        }

        static string StripColor(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");

        // the twelve edges of a cube one across, as lines
        static Mesh WireCube()
        {
            var v = new Vector3[8];
            for (int i = 0; i < 8; i++) v[i] = new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f);
            var m = new Mesh { name = "Great Game Chunk Outline", vertices = v };
            m.SetIndices(new[] { 0,1, 2,3, 4,5, 6,7, 0,2, 1,3, 4,6, 5,7, 0,4, 1,5, 2,6, 3,7 }, MeshTopology.Lines, 0);
            m.bounds = new Bounds(Vector3.zero, Vector3.one);
            return m;
        }
    }
}
