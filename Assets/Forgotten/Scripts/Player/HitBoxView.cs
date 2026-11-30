using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Creatures;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Forgotten.Player
{
    /// <summary>
    /// Hit boxes shown (2026-10-24, user: "let's see the player hit box"): F3 toggles outlines of every hit box -
    /// the player's body zones as they're posed right now (PlayerModel's: head red, torso orange, arms yellow, legs blue),
    /// each Dark Player's body parts (magenta), each rat's box (green), and the weapons' hit boxes (bright red: yours and the
    /// Dark Players' sticks - only what these touch is hurt). Seen best from third person. F7 (the Great Game view)
    /// shows them too, while it's up (2026-10-25). A testing aid only: nothing is drawn while both are off.
    /// The block's hit box (2026-11-12 01:13, user: "lets just make it a hit box and adjust its sizes" - it was a cone, drawn as a fan,
    /// from 01:09): PlayerModel.GuardBox - pale blue on a shield (each size its own box), pale yellow on the hand guarding with a tool;
    /// faint while the guard's down, bright while it's up (Right Mouse held). A blow's blocked when its own box meets it.
    /// </summary>
    public class HitBoxView : MonoBehaviour
    {
        public static bool Showing { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<HitBoxView>() != null) return;
            var go = new GameObject("Hit Box View");
            DontDestroyOnLoad(go);
            go.AddComponent<HitBoxView>();
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Showing = false; lineMat = null; }

        static readonly Color Head = new Color(1f, 0.15f, 0.1f), Torso = new Color(1f, 0.55f, 0.1f), Arm = new Color(1f, 0.9f, 0.2f),
            Leg = new Color(0.3f, 0.75f, 1f), Dark = new Color(1f, 0.2f, 0.9f), RatCol = new Color(0.3f, 1f, 0.35f), Weapon = new Color(1f, 0f, 0f);
        const float Width = 0.012f, Out = 0.51f;
        static readonly Color GuardShieldCol = new Color(0.45f, 0.8f, 1f), GuardToolCol = new Color(1f, 0.95f, 0.55f);   // (line width in blocks; corners a hair outside the box so the lines aren't lost in its faces)
        // one strip that runs along all twelve edges of a box (a few run twice): corners as bits x, y, z
        static readonly int[] Strip = { 0, 1, 3, 2, 0, 4, 5, 1, 5, 7, 3, 7, 6, 2, 6, 4 };

        static Material lineMat;
        readonly List<LineRenderer> lines = new List<LineRenderer>();
        readonly Vector3[] pts = new Vector3[16];
        int used;
        PlayerController player;

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.f3Key.wasPressedThisFrame && !MainMenu.IsOpen) Showing = !Showing;
        }

        void LateUpdate()
        {
            used = 0;
            if (Showing || Forgotten.TheGreatGame.GreatGameView.Showing)
            {
                if (player == null) player = FindAnyObjectByType<PlayerController>();
                var model = PlayerModel.Of(player);
                if (model != null)
                    for (int i = 0; i < model.ZoneBoxCount; i++)
                    {
                        var t = model.ZoneBox(i, out var zone);
                        if (t == null || !t.gameObject.activeInHierarchy) continue;
                        Color c = zone == PlayerModel.HitZone.Head ? Head : zone == PlayerModel.HitZone.Torso ? Torso
                                : zone == PlayerModel.HitZone.LeftArm || zone == PlayerModel.HitZone.RightArm ? Arm : Leg;
                        Draw(t.localToWorldMatrix, c);
                    }
                if (model != null && model.WeaponHitBox(out var wb)) Draw(wb, Weapon);
                if (model != null && model.GuardBox(out var gBox, out bool gUp) && Combat.BlockerNow(out bool gShield, out _, out _))
                {
                    var cmb = Combat.Instance; bool up = gUp && cmb != null && cmb.Guarding;
                    var gc = gShield ? GuardShieldCol : GuardToolCol; if (!up) gc.a = 0.35f;
                    Draw(gBox, gc);
                }
                foreach (var r in Rat.All)
                    if (r != null) Draw(Matrix4x4.TRS(r.HitCentre, r.HitRotation, r.HitHalf * 2f), RatCol);
                foreach (var g in Beast.All)   // (farm animals, 2026-10-28: pale green - its body, neck and head)
                    if (g != null) g.DrawParts(this, new Color(0.55f, 0.85f, 0.5f));
                foreach (var dm in TrainingDummy.All)   // (training dummies, 2026-10-26: straw yellow, the evil one dark red)
                    if (dm != null) Draw(dm.HitMatrix, dm.Evil ? new Color(0.6f, 0.05f, 0.05f) : new Color(0.9f, 0.8f, 0.45f));
            }
            for (int i = used; i < lines.Count; i++) if (lines[i].enabled) lines[i].enabled = false;
        }

        // the box that's the unit cube (-0.5..0.5) under m
        public void Draw(Matrix4x4 m, Color c)
        {
            if (used == lines.Count) lines.Add(NewLine());
            var lr = lines[used++];
            for (int i = 0; i < 16; i++)
            {
                int b = Strip[i];
                pts[i] = m.MultiplyPoint3x4(new Vector3((b & 1) != 0 ? Out : -Out, (b & 2) != 0 ? Out : -Out, (b & 4) != 0 ? Out : -Out));
            }
            lr.SetPositions(pts);
            lr.startColor = lr.endColor = c;
            lr.enabled = true;
        }

        // a fan from centre: out along look turned -cone, round the arc to +cone, and back in (16 points, a line's worth)

        LineRenderer NewLine()
        {
            if (lineMat == null)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                lineMat = new Material(sh) { name = "Hit Box Lines" };
            }
            var go = new GameObject("Hit Box");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 16;
            lr.widthMultiplier = Width;
            lr.numCornerVertices = 0;
            lr.sharedMaterial = lineMat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.enabled = false;
            return lr;
        }
    }
}
