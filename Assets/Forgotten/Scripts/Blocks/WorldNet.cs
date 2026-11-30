using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// What the rest of the game needs to know about playing together, without knowing anything
    /// about Steam: whether this copy of the game runs the world (alone, or hosting) or follows
    /// someone else's, and the hooks the network layer (SteamLink) fills in.
    ///
    /// One copy runs the world's rules: the host, or you alone. It is the only one that lets grass
    /// spread, sand fall and liquids flow, and every change it makes to the world goes out to the
    /// others (BlockChanged). A joined player asks the host for each change it wants (RequestBlock,
    /// RequestTorch), shows it straight away, and takes whatever the host sends back as the truth.
    /// </summary>
    public static class WorldNet
    {
        /// <summary>Hosting a world others can join.</summary>
        public static bool IsHost;
        /// <summary>In someone else's world.</summary>
        public static bool IsClient;
        public static bool Online => IsHost || IsClient;
        /// <summary>True if this copy runs the world's rules (alone, or the host).</summary>
        public static bool Simulates => !IsClient;

        /// <summary>Host: told of every block that changes (set by the network layer).</summary>
        public static System.Action<Vector3Int, ushort> BlockChanged;
        /// <summary>Host: told of every torch put up, taken down, lit or put out.</summary>
        public static System.Action<TorchChange> TorchChanged;

        /// <summary>Joined: asks the host to place (id) or break (Air) a block.</summary>
        public static System.Action<Vector3Int, ushort> RequestBlock;
        /// <summary>Joined: asks the host to put up, take down, light or put out a torch.</summary>
        public static System.Action<TorchChange> RequestTorch;

        /// <summary>A line about the connection, for the menus (empty when there's nothing to say).</summary>
        public static string Status = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            IsHost = IsClient = false;
            BlockChanged = null; TorchChanged = null; RequestBlock = null; RequestTorch = null;
            Status = "";
        }
    }

    /// <summary>A change to one torch.</summary>
    public struct TorchChange
    {
        public const byte Removed = 0, Lit = 1, PutOut = 2, Fresh = 3, Burnt = 4;   // (Fresh: not lit yet, never burnt; Burnt: burnt down, left where it was - 2026-11-04 20:35, user: "Lets add placed burnt torches and make plants and food abide the grace peoriod")
        public Vector3Int cell;
        public Vector3Int normal;   // which way it faces out from the block it's on
        public byte kind;
    }
}
