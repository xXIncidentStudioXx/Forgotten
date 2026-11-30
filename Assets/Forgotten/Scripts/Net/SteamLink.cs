using System.Collections.Generic;
using Forgotten.Blocks;
using Forgotten.Player;
using UnityEngine;
#if FORGOTTEN_STEAM
using System;
using System.IO;
using System.Runtime.InteropServices;
using Steamworks;
#endif

namespace Forgotten.Net
{
    /// <summary>A friend on Steam whose world is open right now.</summary>
    public struct OpenWorld
    {
        public string owner;   // their Steam name
        public ulong lobby;
    }

    /// <summary>What a host tells someone joining, so they can grow the same world.</summary>
    public struct JoinInfo
    {
        public int seed, wallDistance, mode;
        public string name;
        /// <summary>How far down the host's world goes (-64 from a host on a copy from before the deep world).</summary>
        public int worldBottom;
        /// <summary>What kind of land the host's world has (0 normal from an older host).</summary>
        public int worldType;
    }

#if FORGOTTEN_STEAM
    /// <summary>
    /// Playing together over Steam (Steamworks.NET).
    ///
    /// Opening your world makes a friends-only Steam lobby: your friends see it on the stairs
    /// (JOIN A WORLD) or join from their Steam friends list. Everything after that goes person
    /// to person through Steam's own networking (SteamNetworkingMessages, relayed by Steam, so
    /// nobody needs to open ports).
    ///
    /// Joining: you tell the host hello; it answers with how to grow its world (seed, wall
    /// distance, mode, name); your game starts that world, says it's ready, and the host sends
    /// every change made so far (the same form as a kept world), then each change as it happens,
    /// the torches, and the time of day. What you do is asked of the host (WorldNet) and the
    /// host's answer is what sticks.
    ///
    /// Made once at start-up and kept across scene loads.
    /// </summary>
    public class SteamLink : MonoBehaviour
    {
        public static SteamLink Instance { get; private set; }
        /// <summary>Steam is running and signed in.</summary>
        public static bool Available => Instance != null && Instance.ready;
        /// <summary>Called on a joining player once the host has said how to grow its world.</summary>
        public static System.Action<JoinInfo> JoinWorld;
        /// <summary>Called when the connection to the host ends (the reason, to show).</summary>
        public static System.Action<string> Disconnected;

        public const int MaxPlayers = 8;
        const int Channel = 0;
        const int SnapshotPiece = 200 * 1024;   // (a reliable Steam message may be up to 512 KB)

        // message kinds
        const byte Hello = 1, Info = 2, Ready = 3, Snapshot = 4, Edits = 5, Torch = 6, Clock = 7, AskBlock = 8, AskTorch = 9, Bye = 10, Fix = 11;

        bool ready;
        CSteamID lobby = CSteamID.Nil, host = CSteamID.Nil;
        bool waitingForWorld;          // joined: the world is being grown from the host's info
        bool gotInfo; float nextHello; // joined: hello again now and then until the host answers
        BlockWorld readyFor;           // the world we last said ready for
        bool haveSnapshot;
        readonly List<byte[]> snapshotPieces = new List<byte[]>();
        int snapshotTotal;
        readonly List<byte[]> heldBack = new List<byte[]>();   // live changes that came during the snapshot

        // hosting
        readonly HashSet<ulong> live = new HashSet<ulong>();   // players who have had the snapshot
        readonly List<KeyValuePair<Vector3Int, ushort>> batch = new List<KeyValuePair<Vector3Int, ushort>>();
        float nextClock;

        Callback<GameLobbyJoinRequested_t> onJoinRequested;
        Callback<LobbyChatUpdate_t> onLobbyChange;
        Callback<SteamNetworkingMessagesSessionRequest_t> onSessionRequest;
        Callback<SteamNetworkingMessagesSessionFailed_t> onSessionFailed;
        CallResult<LobbyCreated_t> lobbyCreated;
        CallResult<LobbyEnter_t> lobbyEntered;
        readonly IntPtr[] incoming = new IntPtr[64];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Create()
        {
            if (Instance != null) return;
            var go = new GameObject("Steam Link");
            DontDestroyOnLoad(go);
            go.AddComponent<SteamLink>();
        }

        void Awake()
        {
            Instance = this;
            try
            {
                ready = SteamAPI.Init();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning($"[Forgotten] Steam couldn't start: {e.Message}");
                ready = false;
            }
            if (!ready)
            {
                WorldNet.Status = "Steam isn't running";
                Debug.LogWarning("[Forgotten] Steam isn't running (or steam_appid.txt is missing): playing together is off.");
                return;
            }
            SteamNetworkingUtils.InitRelayNetworkAccess();
            onJoinRequested = Callback<GameLobbyJoinRequested_t>.Create(r => Join(r.m_steamIDLobby.m_SteamID));
            onLobbyChange = Callback<LobbyChatUpdate_t>.Create(OnLobbyChange);
            onSessionRequest = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnSessionRequest);
            onSessionFailed = Callback<SteamNetworkingMessagesSessionFailed_t>.Create(OnSessionFailed);
            lobbyCreated = CallResult<LobbyCreated_t>.Create(OnLobbyCreated);
            lobbyEntered = CallResult<LobbyEnter_t>.Create(OnLobbyEntered);

            // started from a friend's invite ("+connect_lobby <id>")
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out var id)) Join(id);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Leave();
            // (Steamworks.NET keeps callbacks in a static list: with the editor's domain reload off they'd outlive this play)
            onJoinRequested?.Dispose(); onLobbyChange?.Dispose(); onSessionRequest?.Dispose(); onSessionFailed?.Dispose();
            lobbyCreated?.Dispose(); lobbyEntered?.Dispose();
            if (ready) SteamAPI.Shutdown();
            Instance = null;
        }

        void OnApplicationQuit() => Leave();

        // ---------------------------------------------------------------- hosting

        /// <summary>Opens the world being played to friends on Steam.</summary>
        public static void Host()
        {
            if (!Available || WorldNet.Online) return;
            WorldNet.Status = "opening your world...";
            Instance.lobbyCreated.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, MaxPlayers));
        }

        void OnLobbyCreated(LobbyCreated_t r, bool failed)
        {
            if (failed || r.m_eResult != EResult.k_EResultOK)
            {
                WorldNet.Status = "your world couldn't be opened";
                return;
            }
            lobby = new CSteamID(r.m_ulSteamIDLobby);
            host = SteamUser.GetSteamID();
            SteamMatchmaking.SetLobbyData(lobby, "game", "forgotten");
            SteamMatchmaking.SetLobbyData(lobby, "name", MainMenu.WorldName ?? "");
            // friends can join from their Steam friends list
            SteamFriends.SetRichPresence("connect", "+connect_lobby " + lobby.m_SteamID);
            SteamFriends.SetRichPresence("status", "in the walled land");
            WorldNet.IsHost = true;
            WorldNet.BlockChanged = (c, id) => batch.Add(new KeyValuePair<Vector3Int, ushort>(c, id));
            WorldNet.TorchChanged = SendTorch;
            WorldNet.Status = "your world is open to your friends";
        }

        // ---------------------------------------------------------------- joining

        /// <summary>Friends of yours on Steam with a world open right now.</summary>
        public static List<OpenWorld> FriendsHosting()
        {
            var list = new List<OpenWorld>();
            if (!Available) return list;
            int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            var app = SteamUtils.GetAppID();
            for (int i = 0; i < n; i++)
            {
                var f = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (!SteamFriends.GetFriendGamePlayed(f, out FriendGameInfo_t g)) continue;
                if (g.m_gameID.AppID() != app || !g.m_steamIDLobby.IsValid()) continue;
                list.Add(new OpenWorld { owner = SteamFriends.GetFriendPersonaName(f), lobby = g.m_steamIDLobby.m_SteamID });
            }
            return list;
        }

        /// <summary>Joins a friend's open world (a Steam lobby).</summary>
        public static void Join(ulong lobbyId)
        {
            if (!Available || WorldNet.Online) return;
            WorldNet.Status = "finding the way in...";
            Instance.lobbyEntered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobbyId)));
        }

        void OnLobbyEntered(LobbyEnter_t r, bool failed)
        {
            if (failed || r.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                WorldNet.Status = "the way in is closed";
                return;
            }
            lobby = new CSteamID(r.m_ulSteamIDLobby);
            host = SteamMatchmaking.GetLobbyOwner(lobby);
            if (host == SteamUser.GetSteamID()) return;   // (our own)
            if (SteamMatchmaking.GetLobbyData(lobby, "game") != "forgotten")
            {
                // (someone's lobby for another game on the same test app id)
                SteamMatchmaking.LeaveLobby(lobby);
                lobby = host = CSteamID.Nil;
                WorldNet.Status = "that isn't a world of the Forgotten";
                return;
            }
            WorldNet.IsClient = true;
            WorldNet.RequestBlock = (c, id) => { var w = Begin(AskBlock); WriteCell(w, c); w.Write(id); SendTo(host, w); };
            WorldNet.RequestTorch = t => { var w = Begin(AskTorch); WriteTorch(w, t); SendTo(host, w); };
            haveSnapshot = false; snapshotPieces.Clear(); heldBack.Clear(); readyFor = null;
            WorldNet.Status = "waiting for the host...";
            gotInfo = false;
            nextHello = Time.unscaledTime + 2f;
            SendTo(host, Begin(Hello));
        }

        /// <summary>Leaves: closes your open world, or steps out of someone else's.</summary>
        public static void Leave()
        {
            if (Instance == null || !Instance.ready) return;
            Instance.LeaveNow();
        }

        void LeaveNow()
        {
            bool said = false;
            if (WorldNet.IsHost)
                foreach (var id in live) { SendTo(new CSteamID(id), Begin(Bye)); said = true; }
            if (lobby.IsValid()) SteamMatchmaking.LeaveLobby(lobby);
            if (host.IsValid() && host != SteamUser.GetSteamID()) CloseWith(host);
            // (closing a session drops what's still waiting to go: the goodbye gets a second to leave first - 2026-10-30)
            foreach (var id in live) { if (said) closeLater.Add(new KeyValuePair<ulong, float>(id, Time.unscaledTime + 1f)); else CloseWith(new CSteamID(id)); }
            SteamFriends.ClearRichPresence();
            lobby = host = CSteamID.Nil;
            live.Clear(); batch.Clear();
            waitingForWorld = false; haveSnapshot = false; snapshotPieces.Clear(); heldBack.Clear();
            pendingSnapshot = null; readyFor = null;
            WorldNet.IsHost = WorldNet.IsClient = false;
            WorldNet.BlockChanged = null; WorldNet.TorchChanged = null;
            WorldNet.RequestBlock = null; WorldNet.RequestTorch = null;
            WorldNet.Status = "";
        }

        static void CloseWith(CSteamID who)
        {
            var id = new SteamNetworkingIdentity();
            id.SetSteamID(who);
            SteamNetworkingMessages.CloseSessionWithUser(ref id);
        }

        // ---------------------------------------------------------------- each frame

        readonly List<KeyValuePair<ulong, float>> closeLater = new List<KeyValuePair<ulong, float>>();

        void Update()
        {
            if (!ready) return;
            SteamAPI.RunCallbacks();
            Receive();
            for (int i = closeLater.Count - 1; i >= 0; i--)
                if (Time.unscaledTime >= closeLater[i].Value) { var id = closeLater[i].Key; closeLater.RemoveAt(i); if (!live.Contains(id) && !InLobby(new CSteamID(id))) CloseWith(new CSteamID(id)); }   // (not one who's come back in since)

            var world = BlockWorld.Instance;
            // joined: hello again until the host answers (its first may have come before it saw us join)
            if (WorldNet.IsClient && !gotInfo && Time.unscaledTime >= nextHello)
            {
                nextHello = Time.unscaledTime + 2f;
                SendTo(host, Begin(Hello));
            }
            // joined: once the host's world has been started here, say so (and get its changes)
            if (WorldNet.IsClient && waitingForWorld && world != null && world != readyFor)
            {
                readyFor = world;
                waitingForWorld = false;
                SendTo(host, Begin(Ready));
            }
            // joined: the snapshot's changes go in once the torches are there too
            if (WorldNet.IsClient && pendingSnapshot != null && world != null && Torches.Instance != null)
            {
                ApplySnapshot(pendingSnapshot, world);
                pendingSnapshot = null;
            }
        }

        void LateUpdate()
        {
            if (!ready || !WorldNet.IsHost) return;
            // hosting: this frame's changes, all together, to everyone in
            if (batch.Count > 0 && live.Count > 0) SendBatch();
            batch.Clear();
            // and the time of day now and then
            var world = BlockWorld.Instance;
            if (world != null && live.Count > 0 && Time.unscaledTime >= nextClock)
            {
                nextClock = Time.unscaledTime + 5f;
                var w = Begin(Clock); w.Write(world.timeOfDay); w.Write(world.dayCount);
                SendToAll(w);
            }
        }

        // ---------------------------------------------------------------- messages in

        void Receive()
        {
            int n;
            while ((n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, incoming, incoming.Length)) > 0)
            {
                for (int i = 0; i < n; i++)
                {
                    var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(incoming[i]);
                    var data = new byte[msg.m_cbSize];
                    Marshal.Copy(msg.m_pData, data, 0, msg.m_cbSize);
                    var from = msg.m_identityPeer.GetSteamID();
                    SteamNetworkingMessage_t.Release(incoming[i]);
                    try { Handle(from, data); }
                    catch (System.Exception e) { Debug.LogWarning($"[Forgotten] A message from {from} couldn't be read: {e.Message}"); }
                }
            }
        }

        WorldSave pendingSnapshot;

        void Handle(CSteamID from, byte[] data)
        {
            if (data.Length == 0) return;
            byte kind = data[0];
            var r = new BinaryReader(new MemoryStream(data, 1, data.Length - 1));
            var world = BlockWorld.Instance;

            if (WorldNet.IsHost)
            {
                if (!InLobby(from)) return;
                switch (kind)
                {
                    case Hello:
                        if (world == null) return;
                        var info = Begin(Info);
                        info.Write(world.generator.seed); info.Write(world.generator.wallDistance);
                        info.Write(MainMenu.Mode); info.Write(MainMenu.WorldName ?? "");
                        info.Write(world.worldBottom);   // (after the name: an older copy joining just doesn't read it)
                        info.Write((byte)world.generator.worldType);   // (and after that, the world's type)
                        info.Write(WorldSave.BlockSignature(world.registry));   // (and the block list's fingerprint - 2026-10-30)
                        SendTo(from, info);
                        break;
                    case Ready:
                        if (world == null) return;
                        if (live.Contains(from.m_SteamID)) return;   // (they've had it: a repeated ready doesn't make the whole world again)
                        // every change so far, in pieces, then live changes from here on
                        var snap = WorldSave.Capture(world, false).ToBytes(world.registry);
                        int total = Mathf.Max(1, (snap.Length + SnapshotPiece - 1) / SnapshotPiece);
                        for (int p = 0; p < total; p++)
                        {
                            int at = p * SnapshotPiece, len = Mathf.Min(SnapshotPiece, snap.Length - at);
                            var w = Begin(Snapshot); w.Write(p); w.Write(total); w.Write(len); w.Write(snap, at, len);
                            SendTo(from, w);
                        }
                        live.Add(from.m_SteamID);
                        break;
                    case AskBlock:
                    {
                        var c = ReadCell(r); ushort id = r.ReadUInt16();
                        if (world == null) return;
                        if (!world.InBounds(c)) return;   // (nothing outside the world)
                        bool ok = id == BlockRegistry.Air ? world.Break(c) : world.Place(world.registry.Get(id), c);
                        if (ok && Torches.Instance != null) Torches.Instance.RemoveUnsupported(world);
                        if (!ok) { var w = Begin(Fix); WriteCell(w, c); w.Write(world.GetBlockId(c)); SendTo(from, w); }   // (put them right)
                        break;
                    }
                    case AskTorch:
                    {
                        var t = ReadTorch(r);
                        var torches = Torches.Instance;
                        if (world == null || torches == null) return;
                        // (a torch faces straight out of one side of a block, never down)
                        if (Mathf.Abs(t.normal.x) + Mathf.Abs(t.normal.y) + Mathf.Abs(t.normal.z) != 1 || t.normal.y < 0) return;
                        bool ok;
                        // (what it is in the kind's low bits; its stick in bits 4 - 5 - 2026-10-30 03:28, torches made with other sticks)
                        byte tk = (byte)(t.kind & 0x07); int th = Torches.HandleOfBits(t.kind);   // (bit 3: a birch stick's bark - 2026-11-28)
                        if (tk == TorchChange.Removed) ok = torches.Remove(t.cell);
                        else if (torches.Has(t.cell))
                            ok = tk == TorchChange.Fresh ? torches.KindAt(t.cell) == TorchChange.Fresh   // (nothing turns back to not lit yet)
                               : torches.SetLit(t.cell, tk == TorchChange.Lit) || torches.IsLit(t.cell) == (tk == TorchChange.Lit);
                        else
                        {
                            ok = world.CanReplace(t.cell) && !world.IsLiquid(t.cell) && world.IsSolid(t.cell - t.normal);
                            if (ok)
                            {
                                if (world.HasBlock(t.cell)) world.SetBlock(t.cell, BlockRegistry.Air);   // (standing grass)
                                ok = torches.Place(t.cell, t.normal, tk == TorchChange.Lit, tk == TorchChange.Fresh, th, (t.kind & Torches.OnceOut) != 0, tk == TorchChange.Burnt);   // (and put out before - 2026-11-04)
                            }
                        }
                        if (!ok)
                        {
                            // put them right: the torch as it really is there
                            var fix = new TorchChange { cell = t.cell, normal = t.normal, kind = TorchChange.Removed };
                            if (torches.Has(t.cell)) fix.kind = torches.KindAt(t.cell);
                            var w = Begin(Torch); WriteTorch(w, fix); SendTo(from, w);
                        }
                        break;
                    }
                }
                return;
            }

            if (!WorldNet.IsClient || from != host) return;
            // live changes wait until the snapshot is in (they come after it)
            if (!haveSnapshot && (kind == Edits || kind == Torch || kind == Clock || kind == Fix)) { heldBack.Add(data); return; }
            switch (kind)
            {
                case Info:
                    if (gotInfo) break;   // (an answer to a repeated hello)
                    gotInfo = true;
                    var info = new JoinInfo { seed = r.ReadInt32(), wallDistance = r.ReadInt32(), mode = r.ReadInt32(), name = r.ReadString() };
                    info.worldBottom = r.BaseStream.Position + 4 <= r.BaseStream.Length ? r.ReadInt32() : -64;   // (an older host doesn't send it)
                    info.worldType = r.BaseStream.Position + 1 <= r.BaseStream.Length ? r.ReadByte() : 0;
                    if (r.BaseStream.Position + 4 <= r.BaseStream.Length)   // (an older host doesn't send the block list's fingerprint)
                    {
                        int theirs = r.ReadInt32();
                        var reg = world != null ? world.registry : null;
                        if (reg != null && theirs != WorldSave.BlockSignature(reg)) { Ended("the host's game is a different version"); return; }
                    }
                    waitingForWorld = true;
                    readyFor = BlockWorld.Instance;   // (the world showing now is the old one: wait for the new)
                    WorldNet.Status = "growing the host's world...";
                    JoinWorld?.Invoke(info);
                    break;
                case Snapshot:
                {
                    int p = r.ReadInt32(), total = r.ReadInt32(), len = r.ReadInt32();
                    // (only what really came: a piece no bigger than a piece, a world no bigger than 4000 of them)
                    if (len < 0 || len > SnapshotPiece || len > r.BaseStream.Length - r.BaseStream.Position || total < 1 || total > 4000 || p < 0 || p >= total) return;
                    var piece = r.ReadBytes(len);
                    if (p == 0) snapshotPieces.Clear();
                    snapshotPieces.Add(piece);
                    snapshotTotal = total;
                    if (snapshotPieces.Count >= snapshotTotal)
                    {
                        var all = new MemoryStream();
                        foreach (var s in snapshotPieces) all.Write(s, 0, s.Length);
                        snapshotPieces.Clear();
                        pendingSnapshot = WorldSave.FromBytes(all.ToArray(), world != null ? world.registry : null);
                        if (pendingSnapshot == null) pendingSnapshot = new WorldSave();
                    }
                    break;
                }
                case Edits:
                {
                    if (world == null) return;
                    int n = r.ReadInt32();
                    for (int i = 0; i < n; i++) { var c = ReadCell(r); world.ApplyRemoteEdit(c, r.ReadUInt16(), n > 64); }
                    if (Torches.Instance != null) Torches.Instance.RemoveUnsupported(world);
                    break;
                }
                case Fix:
                    if (world != null) { var c = ReadCell(r); world.ApplyRemoteEdit(c, r.ReadUInt16()); }
                    break;
                case Torch:
                    if (Torches.Instance != null) Torches.Instance.Apply(ReadTorch(r));
                    break;
                case Clock:
                    if (world != null) world.SetClock(r.ReadSingle(), r.ReadInt32());
                    break;
                case Bye:
                    Ended("the host closed their world");
                    break;
            }
        }

        void ApplySnapshot(WorldSave s, BlockWorld world)
        {
            foreach (var e in s.edits) world.ApplyRemoteEdit(e.Key, e.Value, true);
            foreach (var t in s.torches) Torches.Instance.Apply(t);
            if (s.timeOfDay >= 0f) world.SetClock(s.timeOfDay, s.dayCount);
            haveSnapshot = true;
            WorldNet.Status = "";
            // and what happened while it was on its way
            var held = new List<byte[]>(heldBack);
            heldBack.Clear();
            foreach (var d in held) Handle(host, d);
        }

        void Ended(string why)
        {
            LeaveNow();
            Disconnected?.Invoke(why);
        }

        bool InLobby(CSteamID who)
        {
            if (!lobby.IsValid()) return false;
            int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < n; i++) if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i) == who) return true;
            return false;
        }

        void OnSessionRequest(SteamNetworkingMessagesSessionRequest_t r)
        {
            var who = r.m_identityRemote.GetSteamID();
            // only people in our lobby (hosting), or our host (joined)
            if ((WorldNet.IsHost && InLobby(who)) || (WorldNet.IsClient && who == host) || (lobby.IsValid() && InLobby(who)))
                SteamNetworkingMessages.AcceptSessionWithUser(ref r.m_identityRemote);
        }

        void OnSessionFailed(SteamNetworkingMessagesSessionFailed_t r)
        {
            var who = r.m_info.m_identityRemote.GetSteamID();
            if (WorldNet.IsClient && who == host) Ended("the way to the host was lost");
            else live.Remove(who.m_SteamID);
        }

        void OnLobbyChange(LobbyChatUpdate_t r)
        {
            if (r.m_ulSteamIDLobby != lobby.m_SteamID) return;
            bool left = (r.m_rgfChatMemberStateChange & (uint)(EChatMemberStateChange.k_EChatMemberStateChangeLeft
                        | EChatMemberStateChange.k_EChatMemberStateChangeDisconnected
                        | EChatMemberStateChange.k_EChatMemberStateChangeKicked
                        | EChatMemberStateChange.k_EChatMemberStateChangeBanned)) != 0;
            if (!left) return;
            var who = new CSteamID(r.m_ulSteamIDUserChanged);
            if (WorldNet.IsClient && who == host) Ended("the host left");
            else if (WorldNet.IsHost) { live.Remove(who.m_SteamID); CloseWith(who); }
        }

        // ---------------------------------------------------------------- messages out

        static BinaryWriter Begin(byte kind)
        {
            var w = new BinaryWriter(new MemoryStream());
            w.Write(kind);
            return w;
        }

        static void SendTo(CSteamID to, BinaryWriter w)
        {
            var mem = (MemoryStream)w.BaseStream;
            var bytes = mem.GetBuffer();
            int len = (int)mem.Length;
            var id = new SteamNetworkingIdentity();
            id.SetSteamID(to);
            var pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            try
            {
                SteamNetworkingMessages.SendMessageToUser(ref id, pin.AddrOfPinnedObject(), (uint)len,
                    Constants.k_nSteamNetworkingSend_Reliable | Constants.k_nSteamNetworkingSend_AutoRestartBrokenSession, Channel);
            }
            finally { pin.Free(); }
        }

        void SendToAll(BinaryWriter w)
        {
            foreach (var id in live) SendTo(new CSteamID(id), w);
        }

        void SendTorch(TorchChange t)
        {
            if (live.Count == 0) return;
            LateUpdateFlush();   // (block changes before it go first, so they arrive in order)
            var w = Begin(Torch); WriteTorch(w, t);
            SendToAll(w);
        }

        void LateUpdateFlush()
        {
            if (batch.Count == 0) return;
            SendBatch();
            batch.Clear();
        }

        // this frame's changes, in messages of up to 4000 (a reliable message may be up to 512 KB)
        void SendBatch()
        {
            for (int start = 0; start < batch.Count; start += 4000)
            {
                var w = Begin(Edits);
                int n = Mathf.Min(4000, batch.Count - start);
                w.Write(n);
                for (int i = start; i < start + n; i++) { WriteCell(w, batch[i].Key); w.Write(batch[i].Value); }
                SendToAll(w);
            }
        }

        static void WriteCell(BinaryWriter w, Vector3Int c) { w.Write(c.x); w.Write(c.y); w.Write(c.z); }
        static Vector3Int ReadCell(BinaryReader r) => new Vector3Int(r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        static void WriteTorch(BinaryWriter w, TorchChange t)
        {
            WriteCell(w, t.cell);
            w.Write((sbyte)t.normal.x); w.Write((sbyte)t.normal.y); w.Write((sbyte)t.normal.z);
            w.Write(t.kind);
        }
        static TorchChange ReadTorch(BinaryReader r) => new TorchChange
        {
            cell = ReadCell(r),
            normal = new Vector3Int(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()),
            kind = r.ReadByte(),
        };
    }
#else
    /// <summary>
    /// Playing together over Steam - off: Steamworks.NET isn't in the project yet (the editor
    /// adds it, see Editor/SteamSetup.cs, and turns this on once it's in).
    /// </summary>
    public class SteamLink : MonoBehaviour
    {
        public static SteamLink Instance => null;
        public static bool Available => false;
        public static System.Action<JoinInfo> JoinWorld;
        public static System.Action<string> Disconnected;
        public const int MaxPlayers = 8;
        public static void Host() { WorldNet.Status = "Steam isn't set up in this copy of the game yet"; }
        public static List<OpenWorld> FriendsHosting() => new List<OpenWorld>();
        public static void Join(ulong lobbyId) { }
        public static void Leave() { }
    }
#endif
}
