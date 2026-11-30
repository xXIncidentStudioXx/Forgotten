using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;

namespace Forgotten.Creatures
{
    /// <summary>
    /// Training dummies (2026-10-26 17:28, user: "let's add a set of dummies - one that takes a regular amount of durability away and
    /// one that just breaks your weapon on hit, call it evil"). A straw-stuffed sack on a post - arms on a crossbar, a sack head with
    /// a face sewn on, standing on crossed feet - about as tall as you. Your weapon blows land on it as on anything (Combat.SweepWeapon,
    /// by its hit box): the plain Training Dummy wears the weapon as a landed blow does (1 use); the Evil Dummy - black-stained sack,
    /// charred wood, red X eyes and a stitched grin - breaks it outright, whatever it had left (Inventory.WearHeld, Durability). Neither
    /// is hurt or killed: each blow rocks it back on its post (a spring) with a thump. Creative only, as the Dark Player: put down from
    /// its spawn on the CREATURES page (right-click, facing you), gone outside creative, not saved with the world; a click with the test
    /// pickaxe takes one away. Not solid - you and creatures pass through it.
    /// Boxes in sixteenths (feet at 0, facing +z): rows x0, y0, z0, x1, y1, z1, tile (0 wood, 1 sack, 2 rope, 3 face), u0, v0, along;
    /// two 64 x 64 sheets of the same layout, plain and evil. Pictures baked from the same boxes and sheets (Claude's dummy/make.py
    /// and render.py).
    /// </summary>
    public class TrainingDummy : MonoBehaviour
    {
        public static readonly List<TrainingDummy> All = new List<TrainingDummy>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { All.Clear(); mesh = null; plainMat = evilMat = null; plainTex = evilTex = plainIcon = evilIcon = null; }

        /// <summary>The evil one: breaks the weapon that strikes it.</summary>
        public bool Evil { get; private set; }

        const float Scale = 0.9f;   // (sixteenths of a block x this: the head's top 1.86 high)
        // its hit box, in its own space (blocks): the sack body and head
        static readonly Vector3 HitCentreLocal = new Vector3(0f, 1.27f, 0f), HitHalfLocal = new Vector3(0.3f, 0.6f, 0.2f);

        /// <summary>Its hit box (the unit box under this matrix) - for weapon blows and F3.</summary>
        public Matrix4x4 HitMatrix => Matrix4x4.TRS(transform.position + transform.rotation * HitCentreLocal, transform.rotation, HitHalfLocal * 2f);

        public static TrainingDummy Spawn(Vector3 feet, float yaw, bool evil)
        {
            var go = new GameObject(evil ? "Evil Dummy" : "Training Dummy");
            go.transform.position = feet;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var d = go.AddComponent<TrainingDummy>();
            d.Evil = evil;
            d.Build();
            return d;
        }

        /// <summary>The nearest dummy along a ray, within max (and how far).</summary>
        public static TrainingDummy Pick(Vector3 origin, Vector3 dir, float max, out float dist)
        {
            TrainingDummy best = null; dist = max;
            foreach (var d in All)
            {
                if (d == null) continue;
                var inv = Quaternion.Inverse(d.transform.rotation);
                Vector3 o = inv * (origin - (d.transform.position + d.transform.rotation * HitCentreLocal)), dd = inv * dir;
                if (Torches.RayBox(o, dd, -HitHalfLocal, HitHalfLocal, out float t) && t >= 0f && t < dist) { dist = t; best = d; }
            }
            return best;
        }

        /// <summary>Does a weapon's box (the unit box under the matrix) meet it?</summary>
        public bool Touches(Matrix4x4 box) => BoxHit.Overlap(box, HitMatrix);

        /// <summary>Struck from <paramref name="from"/>: it rocks back on its post with a thump (the evil one a low groan). The weapon's
        /// wear is the striker's business (Combat).</summary>
        public void Hit(Vector3 from)
        {
            var away = transform.position - from; away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            away.Normalize();
            // (tilt about the axis across the blow, pushed away from you)
            tiltAxisVel += Vector3.Cross(Vector3.up, away) * 260f;
            var at = transform.position + Vector3.up * 1.2f;
            if (Evil) HurtSound.Play(at, 0.42f);
            else ChopSound.Play(at, 0.7f);
            Noise.Make(at, 6f, this);
        }

        /// <summary>Taken away (the test pickaxe).</summary>
        public void Remove() { ChopSound.Play(transform.position + Vector3.up, 0.6f); Destroy(gameObject); }

        Transform body;
        MeshRenderer mr;
        MaterialPropertyBlock mpb;
        Vector3 tiltAxis, tiltAxisVel;   // (the lean: an axis-angle, degrees along the axis)
        float nextSky;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Build()
        {
            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            var mf = body.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = SharedMesh();
            mr = body.gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Evil ? EvilMat() : PlainMat();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mpb = new MaterialPropertyBlock();
        }

        void Update()
        {
            if (!MainMenu.Creative) { Destroy(gameObject); return; }   // (creative only)
            // the lean springs back upright (a little over and back)
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            tiltAxisVel += (-tiltAxis * 90f - tiltAxisVel * 9f) * dt;
            tiltAxis += tiltAxisVel * dt;
            if (tiltAxis.magnitude > 25f) tiltAxis = tiltAxis.normalized * 25f;
            if (body != null) body.rotation = (tiltAxis.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(tiltAxis.magnitude, tiltAxis.normalized) : Quaternion.identity) * transform.rotation;
            // the sky it stands under (darker under cover, as everything is)
            var world = BlockWorld.Instance;
            if (world != null && !world.IsLoading && Time.time >= nextSky && mr != null)
            {
                nextSky = Time.time + 0.3f;
                Vector3 c = transform.position + Vector3.up;
                mpb.SetFloat("_Sky", Chunk.SkyAtWorld(world, Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y), Mathf.FloorToInt(c.z)) / 255f);
                mr.SetPropertyBlock(mpb);
            }
        }

        // ---- the model

        static readonly float[] Boxes =
        {
            -7f, 0f, -1f, 7f, 2f, 1f, 0f, 4f, 0f, 0f,
            -1f, 0f, -7f, 1f, 2f, 7f, 0f, 2f, 4f, 2f,
            -1f, 2f, -1f, 1f, 12f, 1f, 0f, 9f, 4f, 1f,
            -5f, 12f, -3f, 5f, 26f, 3f, 1f, 0f, 4f, 1f,
            -5.5f, 15f, -3.5f, 5.5f, 16f, 3.5f, 2f, 5f, 6f, 0f,
            -11f, 22f, -1f, -5f, 24f, 1f, 0f, 13f, 0f, 0f,
            5f, 22f, -1f, 11f, 24f, 1f, 0f, 1f, 3f, 0f,
            -12f, 21.5f, -1.5f, -11f, 24.5f, 1.5f, 1f, 14f, 20f, 0f,
            11f, 21.5f, -1.5f, 12f, 24.5f, 1.5f, 1f, 7f, 25f, 0f,
            -2f, 26f, -2f, 2f, 27f, 2f, 2f, 11f, 2f, 0f,
            -3.5f, 27f, -3f, 3.5f, 33f, 3f, 1f, 15f, 10f, 1f,
            -3f, 27.5f, 3f, 3f, 32.5f, 3.25f, 3f, 0f, 0f, 2f
        };
        const int Stride = 10, TexSize = 64;
        static readonly Vector2[] Tile = { new Vector2(0f, 32f), new Vector2(32f, 32f), new Vector2(0f, 0f), new Vector2(32f, 0f) };
        const float Inset = 0.01f;
        static Mesh mesh;
        static Material plainMat, evilMat;
        static Texture2D plainTex, evilTex, plainIcon, evilIcon;

        /// <summary>Its mesh (shared; blocks of the item scaled to its height, feet at the origin).</summary>
        public static Mesh SharedMesh()
        {
            if (mesh != null) return mesh;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tris = new List<int>();
            for (int i = 0; i + Stride - 1 < Boxes.Length; i += Stride)
            {
                var lo = new Vector3(Boxes[i], Boxes[i + 1], Boxes[i + 2]);
                var hi = new Vector3(Boxes[i + 3], Boxes[i + 4], Boxes[i + 5]);
                var t0 = Tile[(int)Boxes[i + 6]] + new Vector2(Boxes[i + 7], Boxes[i + 8]);
                int along = (int)Boxes[i + 9];
                for (int ax = 0; ax < 3; ax++)
                    for (int s = 0; s < 2; s++)
                    {
                        var nrm = Vector3.zero; nrm[ax] = s == 1 ? 1f : -1f;
                        int a1 = ax == 0 ? 1 : 0, a2 = ax == 2 ? 1 : 2;
                        int b = v.Count;
                        var fuv = new Vector2[4];
                        for (int k = 0; k < 4; k++)
                        {
                            var p = Vector3.zero;
                            p[ax] = s == 1 ? hi[ax] : lo[ax];
                            p[a1] = (k == 1 || k == 2) ? hi[a1] : lo[a1];
                            p[a2] = (k >= 2) ? hi[a2] : lo[a2];
                            float tu, tv;
                            if (ax == along) { tu = (p[a1] - lo[a1]) * 2f; tv = (p[a2] - lo[a2]) * 2f; }
                            else { int a = a1 == along ? a2 : a1; tu = (p[along] - lo[along]) * 2f; tv = (p[a] - lo[a]) * 2f; }
                            fuv[k] = t0 + new Vector2(tu, tv);
                            v.Add(p / 16f * Scale); n.Add(nrm);
                        }
                        var mid = (fuv[0] + fuv[1] + fuv[2] + fuv[3]) * 0.25f;
                        for (int k = 0; k < 4; k++)
                        {
                            var q = fuv[k];
                            q.x += Mathf.Sign(mid.x - q.x) * Inset; q.y += Mathf.Sign(mid.y - q.y) * Inset;
                            uv.Add(q / TexSize);
                        }
                        bool flip = Vector3.Dot(Vector3.Cross(v[b + 1] - v[b], v[b + 2] - v[b]), nrm) < 0f;
                        if (!flip) { tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); tris.Add(b); tris.Add(b + 2); tris.Add(b + 3); }
                        else { tris.Add(b); tris.Add(b + 2); tris.Add(b + 1); tris.Add(b); tris.Add(b + 3); tris.Add(b + 2); }
                    }
            }
            var col = new Color[v.Count];
            for (int i = 0; i < col.Length; i++) col[i] = Color.black;   // (black: no fire glow)
            mesh = new Mesh { name = "Training Dummy" };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.colors = col;
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Material PlainMat() => plainMat != null ? plainMat : (plainMat = MakeMat(Texture(false), "Training Dummy"));
        static Material EvilMat() => evilMat != null ? evilMat : (evilMat = MakeMat(Texture(true), "Evil Dummy"));
        static Material MakeMat(Texture2D tex, string name)
        {
            var sh = Shader.Find("Forgotten/Torch Wood") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
            var m = new Material(sh) { name = name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            if (m.HasProperty("_Glow")) m.SetFloat("_Glow", 0f);
            if (m.HasProperty("_Sky")) m.SetFloat("_Sky", 1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0f);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            return m;
        }

        /// <summary>Its texture sheet (64 x 64): plain or evil.</summary>
        public static Texture2D Texture(bool evil) => evil ? (evilTex != null ? evilTex : (evilTex = Load("Evil Dummy", EvilPng))) : (plainTex != null ? plainTex : (plainTex = Load("Training Dummy", PlainPng)));
        /// <summary>Its spawn's inventory picture (64 x 64), baked from the model: plain or evil.</summary>
        public static Texture2D Icon(bool evil) => evil ? (evilIcon != null ? evilIcon : (evilIcon = Load("Evil Dummy Icon", EvilIconPng))) : (plainIcon != null ? plainIcon : (plainIcon = Load("Training Dummy Icon", PlainIconPng)));

        static Texture2D Load(string name, string png) => Forgotten.Player.ModelKit.LoadPng(name, png);

        const string PlainPng = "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";
        const string EvilPng = "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAIAAAAlC+aJAAAbm0lEQVR4nLXaSa8tSZIQYPMhBo/pTHd8Q758mVljg5CAFQvYsIB/Agsklo3Ej2CBEP8LIRrRVV3ZWZVZb7j3niEi3N0GNxanqpFg2bxYxSJ0dCzc3dzcvjC/+vaRSEop1kAXwmaaLstynuc3r16vy+ycO53P3leZ0Lmq8s5XFSGKQh9abzSlXDW1MwaJPj2d3ry6n+eZpFzmuakrY+Crx7eXZVVVJH68PbycLwYgE93stufL4pw9L+v9fpcQiTkjHbbTvEYpRYvuN9O8RmJeYrrZbVhEiybEx5v9HFNGWlPyQ9efzpdE9Prxceq7lGNbV2Ycf/rwwVu732/btp3G8X/+5rdNXfuqsgm9s845o8paPh2P1pq2bomIhX/3wx/GPmiRIbQ3hz0ALGuMCWPOLNI29RozMhFLXVVLTMTMIploiSmmTMxjH5A4ZSTmuqrWlNaUWeQaBhIz89CFeY1rysxi/tU//6fn+fLXv/mbqu3/4hffgioSnc8XAfj44WPX90wMRrXoMA7baTqdL0PfA8CyzJf5giTM0nVd17U558r7vm3evH51vswvx9M3X7/7X7/5gVgO22mJyQAkxLvDblljJkaix5v9vKaMqPqn962gSHzYTmvMSETM+824xHwN6WY7EYuUQsz7zbTE6L///R+IuA2dqvy3//5Xm8142G68d5UxD/e3XQha9DzPGbGuKlAtRVRljclX1d3dPWHOOYsUQaysmYZhM/bGWmvt56fnnz583m72LOKsNQBrysTsjJVSEAmZ9XoBZOKYMRNlJAAwYIyBlJFFvPMAyVpjrfXeJ6RrMCLCUszdtu277vbmsC6LlDKvqzUWidu2yRmncSgi93eHD5+eal+lnKu6moYhtM3Ty6mu/LwsRDxtpvP5xEi//tUvK+8T5pfjCRG990XcmvL1X+6mYT5dHCgR30/DnFEASGG3384xEotIudlt5jUysxTdjP0SU5GCRNtpXGJ01mai/WZaY7q+Bb8Z+4f7u1J0v9syy267kVJEyrIuzpqY8mbsRMp+uyHC3W5a1lRUpZTDYffp4+fKGbC1NWpt1Q3t7374w2EzqAKxxISbqY6JWASJVXVfe8csIkWEY0op51LUGA0Nkaw5i0jGgEQZiUW6tmGWmDKLjCKqMK+JRWQQkXJ93nz39hZAv3r1MK9rzqgK1tq6qY0xRPj0cnm4OyzLGjNV3h62m6qq2rZ9Op6+/+Gn3WYg5tDUP//23fkyE9Jf/fZv95sRcyq2utltvLNrFCS+2U7xdLbMjPQYmmPKJAJg3myGZ2Q0JgJsbg7neQEAJLo77C7LisTX9bCs8Trvb3fbJaZSCjJf14x/9XB32O9TigXsEp+4SJwzC3dtICIk/uHHD9PQ1Q7qutntdxlJAZCYhaz3U9dV3v3+j59rZ8FaIkaRbtiklJ6P58N2Os0LswRnMSbMKMx7C2vKWAqWMjo7i6xFo2rV1OnP+adt6iXm67tvah8TJkQWCU0TM2ZEFmmqak3Jf//Dj7c3By4ac445O2utAS2KRH3XVYSV99PQP9zfLetqrfOuNHVjDBgDhHjYDGPfz/NyXhbnqtC1RLJAauoKkX76+Ond66/mNULOHvSrzTCvUYgHA7dt/cLiSwnGvNkMT1ISsTHm7ePdvESR4qx5dXeIKUsp1to397fzGlXVGvP24W5e4zU3+ALwm+9/aKraQJnnpWmaaehDy8yFMIGWm/1NF0JRravqfLmMfZcxWQBQ4yu/LCsRhbp+vNlHJKIpM49976z5TDyOY+W9c5ZZipTOmmLtBYlFDrUXA5+R2Nre2UXhTLRwmfrOWcsiUkpomkyEzKUUa4xz9ro2Qltf81VGMr/85vF0nr9688pZ83I8bcbh49OzNXYzjafzCTP++le/rJyNKT8dj5d53e12p/P57eP9Dz/95MB475qmNaDCVFfVyxxZ5Ga/W86n/X4Xc45Jifhd167zAkSXmL5pqgUxEkcw3439CwBau4LZbKdPogoaE15zkZTCzLtpjDmzFCK63W+vWQSJ9tO4pOy9Na8f7nLOwkRI3//+x6aprXdLjEilH4bf/+FHKcVZG0LYbcbT6dh13adPH6fQioL3lQFhovO87LebGCMAxJhO5/n5eFbQrt8xS6x9FiFiURBjGAwbS6pigEQvwhfRmpgU5jWKSMaulLLGxCKbYUDkhHhNj0XLGjMxl3EopZh//S/+CeXMwk3TxozH80WLpowKZhpCF8LTy0tVNcSUEY/Hue/b3WasnG+aSlgEbFt7IjIGREQBLmuyxjCR895Zd3+4XdZoU7aEB+fmNdZaROSb0Pwhk3XuVPR+Mz5JIe/PCvc3u9NlKUUT4mEalnmxqki877tIVABQym63mVO+5ij/6flcRHab4Xhejudz3VRN27jKnY4zSfn49HJ8Ob57+3pe5nVNRZWIKWetwFYVgFGVGBEU2tB2Te2qiohFVdW3bWiq6jwva8w5JiCyXbuKEDNxsd4fpUQSVHVIJymnNZFCU9drSjFlIW6KxJRTJhZpVM8pr0RctDKwslwysoj5l//sH13mZVmjdf7ldIwp103dNc28xK5tDrtN2zbLvIC1APrHT8/e+drb7dTX3sVMzrm6qhMRiRprK2u8M6VoH1qSMg793/7+MzI9HPb5fAEiRno/dqeYUSSKvN2ML8QZrvvAfl7TtW7dNhVnREQiuuvC8xotGBR5nMYzkQDkorvddCb2mHPfVkPXGmMrZ5A4I1prd9MwDv3tzQ0SfXx6vsyriI5Dh5hE4TinyvvQ1qwqJGB9ZZRLYSlSAIx5Os+1NcK0pCQip3mhUiiTME1SouoJmUoZi16KzsxR1ccUc04ZC/MAfYxxSZlFejBMPCNRKVPlV+IohUHrykdmzyzGVsv5IkWXmImwD13KiRC/++Y9M6UUCbFtPIARzojofDVUtYic57id+pSZhbVo0dLUlfdOuKgWKlAAHm/213q4FL17uI3zcimFjHk4bOeMZ9Vk7O39HpmZxYD56v5mPV0YSaW8HfolZyRypfxs7GaSjASqX0/9kZiQLICNmOd5gSK7TV+KPNzdDUMoWh4f7v74xx/XFJ+fn5q6ihF3Q7cb+8r72vu2qm52034KoXKFU23VW91vp7b2hOidoZyaxg99CG3TVJUBYBFrramqbF12XsexhJCtJwDvnKquKcWcgdiUIsJQSjDgil4Lz6oUrwWZkdmU4gG0FGb2T88v3vs+tJ+fzyAyL0td15tp4lLWiOBwiUQsmz58fjlZY7TozX776fMTF1HVZPH25kaLMJPxzpuCCE1lowVn4OPHT5vNLTF/9Xh/WaOWoqrvXz+cl/WaFl/fHZaUzsvqnP3F129fzrOmpKV8s50uS1wRS5HvuvaCJMRQ9KumPpZyTtk49347PRF7KoCJmxbayu8PO1VVMF3XMdF2MxLRdjulTAbUFa3reqrrr968MkKHw+F//PXfWGsz8W47GXDLvAKoFDMM08en04JKap+OZxZp6nqJMWZkkb4Lyxqv9fPQhSWmlDOxVN6vMdG6YsqDNWvOc8rIPALMSEdiBPjOWSplKbqW3Db1TOIJWUqhnB2A8711RqWkmACK92HsgvX+w6cnsA6M6ULrXfW7339omg5Fh1B/Os13oZ3nJeVsjPGV77seSay1fVs/PT/94v3ry7ImzKrw9uH2ssSMqABv7u/WmESKc/b9m8fjeb6WaG/2u/lyKaU4Y94N3ZzySsxFf9FUz6orSwH4duyfWVZkAfWPd/uPT0cFA6C1KSll66qm8on0ssSLtbUzoW0NQDPW1vnQ1OfLJeU8x7RmMcZGklA7X/nKOlW9nC/pch4aT0S7zfh0PBPzsiYFbZpqjVlESKT2fkmJiDORd+56Jo4Z61IKUkqZmbHyRByJqZTO2ZOUlYXBBKSLlFkKA5i3D7umMkvEvmud801dGwBjrXXVdee2BkABAIwBUAl1U1W+qSsFOy/L0+lSV27s+6ryzgCyGGNt4Zjz82W+zOnd67cx46vbw3lepBQkfnV7OM0LMaeMr+9ulphUNSHd7KYl5rKukvFVaFNMHy6zKeV1U89Iqhq1fDv0v4lZjMkA+6HXyvumsjknVQWF2vt5We8PuzmluMaiap2rvHfWllJY2DsrYAoSEjFRROlCq8aiaMLVGkNStKizIITO2s3Yfnw+sog1JiMlRL7O9ZSWmJilrqrzskqMItLE9ZIxs2QpIBJTXohFxFuzMmcppGpTXkuJpaBCwzxn9Ns+cFOd5rXyrqkr78A7MMKh9QAmhF44x5Sdd0Sy205rTtbYdV2ncYx5Pp/WNgT80wgVBQDVNWdrIGVqmurd4/1lXUtRa83b+9vr+bjy/ts3r46XGQA2Br6+3V3WyMwF9GeH7eeYEhjv/Td9eF6iAogpr4Z2ZlFrHZhvttOZBQGcc37oAgs3dX28XJ6ec1FNifa7bVW5FFfvbWGwznprrCkvx5fPpwUAhGVeEbSwmnlZh74nypjxOs8ADKh2oTls+su6Xie3SKmrKiEisYgAQMpYcjLEM5RLTCsxq+a6IuKZJJXirEmqkYiljABR9SUTqzbEi5SFmRTMP/zu0RmzrPH1/SEhHk+X85r7LvTD0Nb16TI7a+u6nqbh6fPTjx8+Nk3b1tXru33MGYxrQneel+20IcLddvrxjx/aNszLnDPlnFVo2twyy34zzmsqpcScb3ebeU1ggFne9228XDwzIn3VVKeiaO0MZjP0H1GECYnHyq9Izpgs8jAOF6JiTC6620xnIu+q9vXd/nw5k6i1vmqasqSqqjCtp+PRO+vq+nzJbV1ZY3/+7TdD8M/HyzCNy4e4IoF1zPz55WVd18u8snBVNefzYp0Joc0JLksUkbapkWhN+bqOrzW9SFmcSciFqDCj0RfRi0IE49s2lhKRhKVragJYRVhKAkiqKxIWrYQTon91f+e8a9oOALTwvK5gTCIeQrtru7qutJQeYD0ftUgfDsf5smb89HzqhulhGBJSKcU6P19Oxqh39unlGYx23SBF7+4fGlfNayxFAeDV7R6ZrbHeucN2AgXFTKo/n/olpmcWMOZXm/4FzAoA3t3f3azLmqWwtQ/bzZIxAoh1r1/dXGJSVWed/3w8MVMp0Icm5jRneri/B9XQNKrFGYii1pq664zw5w8/xuJC6JAYSvnw6Xm32YgUFtzv9l0IoFpVPuXc1PVlXohZsGSkmDJLGbpAxMSCzPtqXHNeU4aiF4VozLloVt2BObGci0SFrm3ZmMgiANFa/POZOBGzyLWXau52XdO2Ma7e+aHvQAUUQtcXNcaoNUZLAQOMGTirb27vHpZ1/cOPf+xb53yNiEgSQkPEfddhzl+9efXTh49rJhGe1/z16zdIfLObruOAxNuxn2Ny1iDx/WHHL0fHTESv+/CcEcEsCvVuG1PKyMbAYTPNMYoUYr4/7C5rLKUg8d1+N6+rd9aEttkMfUb03qv6mFI+X5qqAi0iAsZo4aIAqo2Fz58+OGvfvXk0xjoLKSfnfIwxAixr2m/HNcbXjw+//f4HcK5y5tr/yBiI5Nqj3m8Ga8y8JmbJSIt1wlm4dMZewF6YE5gHAAAg5mtPdo0JmYm4res151KUmJcYY8p+f7MhElNpXPLUOm8NuHC5zHXnmK23fl7Tbj8ZBWa9rOsQgnF2zsu8JGutt9Z5s6xptxk7A8bB73760PctqyqUbuzevbq/LGspxVrz3VevX84XZjEGvn79cL4sqsoi948PCfHInGu4v7uZ15gQDZh3j/dXHzDGvL67ufpAU8rf+UBR9euajIHL09r3Ia4ZwKSchzHEiAU0JxqGsMzZGF1SnsaukCwrrjmPU1DRImW55HHsnp7PRcGATptOWLiItaZt6i/uA7/+7tU5rtuxF1VVvVzW3WZImbyz53mdxh5Uqrp5fjlXdYWZjBowOo7BOcso85r2u5GJ27Z5Ol5CW4kIGLsscRw7IQnV8GV9YM5pv9vU3qZEL+fLbjOCNX1fPz/Pu+1YeQfFf3o5bbdjIa29m5e02XS+qivnzpeX7bZn4rbrPj+97HdjTMlbe1nyfjuGuskV5ZW/rA/87NsHZnbOrmvaTgMSlaIx5s3UM7H19nha+j5Y0AImxhxCTYmLVRUdh66AMJdlyX3fVpUTgXWNm6kzoCgwX9ZXh/sv6wOVMXXtT0s67DbOOQVzvsz73VhKsZW9XOJhP51Ocbfvzuf1sJ8AAB0va9zuRtCibDHnw2EKbasqP/703PdhnuM0hbykw27M9IV94Ofv75cUx6Fv2+p0WmLGqe+sNVVVPR3P26lnYiGJiJvtoKJSyrzEaeiQyYBNKW+3owMTCWOiaQyumIg5JuqHVlm7ZvyyPrDEOAxdylmYU6bN2BORN+7p5Xj1JV9Xy5rHsUNEKZAjDn2w3vR1eHo6bzZdjNmoJqSuD3FFY2zKNPSBWRTMl/YB8/OfPRQsxppljdvtAAoxpZjpsJ9EGBQuc9pshnXNAJoT1m2Vs3hVBh3HwMSV8+cljkOwxoqWdc3TEJjIe39e0/uHt/Mabc4l51dtM6/RlcIit5V/Yam9XwEOQ/8kJVm7GnOz28xLLKUQ8zT0Vx+gP9Wz0RqDxH9aJyLEbNu6DqFKmPf7Te19U3tE2W2HUDWh6S5z2u82tXOboSPiNtSMZT91tnK3N5u+DV3XJqT7+52rbFW5nHG/G7u+G8ZhSTQN3dUHhEWkdNZ01iILshwMTAZmJGTpnW2tRaJlTYjkrL0yXGga66yU8nc+gMxXH6gqL1IyktluWuds3zVSijcuIk59IC5SOCUKoQEwACUj910gJiiAzGPfkTAUReIQWiE0xmWi0DWI4gEyc98HJh7D5ov6gG1qv536ImrBJsTN1BtjvDNEMk09lGJBEXnoAyGBwrWxw8Qg16haYgJjE+LQBSLyBhLR0LeFWFVjyiljZM4i8//lAwBigIpeiI8JIzGJHC/LmlJGuvrAmnIpishrTAnpzz6QYspFtZRivnt/R8xGISENfcssqpCR+r6lTPZ6NugDEhswCXHsA6FYqzHT0AdiVoHMNPbh+jsRaewDkVijMdOv33/3ZX1gnqMKGA9DH5gJwGSkYWiFinMmZh76gEjG2pxxHFomstZe1rydOmICNcjUNhUymwKJrpEUYyBm6ofwxX3g/nYEgKaprmfxjDgOnYiaUtaM4xBSRDWWCPs+PL/Mzpqqcn0fKFPM2VrTdV0m8sbEhG1bp8QhuJy56wKhTGH8sj4AoH3XLktsmjpn7rsWE1rrVsxDFyiztTYTdV3ATNMYcsa+DzllAGut7YeQE1pj1phD26pCVbuceehDQgLQL+0D5tv3t4WkqEmEYx8EWY1JiEMfiMUUjYRj313vE1HXNUJFjWbkoQ/zElW0aOn7dlmyggLAdjNkQltsJnr/+OZaDzPLYTvFebGlENG+C3NGcDaJ7vbbqw9kpNvtuJ4uBQkRD0295MwspZS70MwkqIqq92N/JCYwCGAFuQAkwmkMKSOprDl3oSUUKRIRh9DFlEvhiNh3LeWioBlp7ENKuXHOOrPZ9MZA23gD0IWWMnm1iajvmi/tA+brt/uUaehbRHEAkahpqmXNFqx1MPQtsYBCRhr6kFI2xiHjOAQi0QKI1A8toljQRNx3rZAoABL1fWCm++09Ij3eHq4+sMT05v726gMp4+PNfklpjdk5++r28HKeTUpxWd/24bJERIyIr+rqguQB1qJTXR1LYWOMc/dXH1gTDl0QVucgJqoqv650tfKmamJCX7mcaRhDXggsZMK2qS/npKpgYehCTtlan5D6rs2ZAICZ+77FlMD6L+0D5rv3d4QMFlKioW+5FFAl5HHsckIwcK3MhFnhT/eYyRhFkm4Iy7y2db3E1HVtztw0dc65v+4nAJjpV19/e1lWYmYut/vNZYnGALHspnGNyRhDwnf77fE8X7+Ze9138+VSlUJIW2fnlIkYWV57+6yq1mWAV2P/zILGRlC/LlGMLcxd365LLqpFpe/Dy/OioNbBOITLvAJAUe27cFkilFIUuq49n1bnzBrz0IeUSFXjmrq+WZdUwGiRvgtf3Afu78YipetaIiIqABpCQ0gWLBUJoU0pt3WVibquvcyrAXvNORjRWMNS+r6Z59R1Tc7U9W2KrIWJpe8DZnx9+/hlfUC1DENAZGOMsdB34fm4AGhb+b4PGbP3Jv4p91PtPbEMQ3t6Wa01YHScekSs6iom7LsWY7ZgUXUcg4rWbfWlfcCG0GJihUIk09hRlj7UTeVD18aUACxxqasqZ9JSiLnrGorctM55O409IWpRZq68Px7nZUVk7kKbEyNJjPju8f5uv/23T5+sNX+Z1/vDTlX/3fH52zev/qPkqw/849vdL6e+Ze5B/8Fh+27s1Frv/Tf7zaELap0Y+2roDqFVa51z3+y3rzZjMcY5Z9693WkBJG7bel1zaOpMNPTtp8+X3aZLSM5aKcWqJaHQtYRcVz4htW2zrgnUgClVXRdhAyCltKFholKMqvZ9O7XTdXL/ZV7/683d3/nAf8D4n8bt1Qe+GcL5zz7w9XZ6Jj6RpFIObbNmvPrAYx9m4iSFVR+n4e98wBKVhNS2bU5cWTvH5J3//Dx3fbNmDG1bijrrWLkfOgtQ1y4ThVAR5tp7Y7Wuq2VNFgyX0nVBkC3YoqXrmrwiEqvCX+b1v+xv/83nj0R8t9v8B4z/eXf495fjt/vtY9cQohP5i1B/3daICKpfbcftMCBAsfZm6KfQJgUx5u1uczP2GUCMebw5bLeTubsZQmhTRgDVUrquTZlTzHXtQ2gwZTWmlBJCgyQWDDG1bUPI5f88j9YaJgldmxI5a5il70ImVFFvWxG52W1SxqsP3O+3CXFNWaS8H0Ja1qsPfFe7H//sA4/77WcuMSVhuRu6OWUqhaW82k4XxJUYi94ctmvK5vFhuyzZgVaNC6E5nlYDxjqYhi6jiBAAXCPUAgAauiYnZFFrIIQ2ZzRquHAXmjXmyjkSCaFJmRwYKvzLd9/Ma/zr3/7w6vFuO/ZXH0CiqvKg0GGe5+XnXbPElFiSwpupfwGzWvcMZurCuqwqJSLeT+OSEazJLDeH3dUHkNhLkb71JKUNTU4UmppFQmiWNRljVKHrmrik0Nc5cxdCTtkZKyBdaNaIzgIXHscOiUJoYkx9F3ImC8BFhj6sMV+bbWvKP/708d3bx+9/+Onmdv/5b58B4PVh+/f1gdf3Wyoc2ppQREULhNBcc05R7bqWkcEYJOq7VrWoMTnTtQWLmUuR65hY46hwCC1mVGNVpO8byryfDkj8+z/8Ef6f6+2bh/8PPoBCXWhjRGetFu1Cw0gOLKqErsWMMbF1EJomxVxUAUzom/McPaio9n3ImZyxrGUz9nGJDoCEQ9fmxEbh2v/41c/frzF//8OP+8P2+en4zddvfvu7318H5+/pA/8bhZPXvHUIiR0AAAAASUVORK5CYII=";
        // (render.py 64 64 icon_dummy.png dummy_tex.png y:200; and evil_tex.png)
        const string PlainIconPng = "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";
        const string EvilIconPng = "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";
    }
}
