using System;
using System.Collections.Generic;
using UnityEngine;

namespace Forgotten.Blocks
{
    /// <summary>
    /// The list of every block type in the game. Chunks store blocks as small
    /// numbers; this maps those numbers to BlockTypes. 0 is always air, and
    /// the first entry in the list is 1, the second 2, and so on.
    /// Only add new blocks to the END of the list, or saved worlds would shuffle.
    /// </summary>
    [CreateAssetMenu(fileName = "BlockRegistry", menuName = "Forgotten/Block Registry")]
    public class BlockRegistry : ScriptableObject
    {
        public const ushort Air = 0;

        public List<BlockType> blocks = new List<BlockType>();

        [NonSerialized] bool initialised;
        [NonSerialized] int listed = -1;
        /// <summary>How many blocks the list itself holds (not counting any added at runtime - IdOf).</summary>
        public int Listed { get { if (!initialised) Init(); return listed; } }

        public void Init()
        {
            if (listed < 0) listed = blocks.Count;   // (before anything's added at runtime; with the editor's domain reload off, kept from the first play)
            for (int i = 0; i < blocks.Count; i++)
                if (blocks[i] != null) blocks[i].NumericId = (ushort)(i + 1);
            initialised = true;
        }

        public BlockType Get(ushort id)
        {
            if (!initialised) Init();
            return id == Air || id > blocks.Count ? null : blocks[id - 1];
        }

        /// <summary>Numeric id for a type. Types missing from the list are added at runtime.</summary>
        public ushort IdOf(BlockType type)
        {
            if (type == null) return Air;
            if (!initialised) Init();
            int i = blocks.IndexOf(type);
            if (i < 0)
            {
                // (a fallback: every block should be in the list already. Added here, its number depends on when this game met
                // it - another player's game may have it under another number - so say so, to put it in the list)
                Debug.LogWarning($"[Forgotten] Block '{type.name}' isn't in the Block Registry: added at the end for now. Add it to the registry asset.");
                blocks.Add(type);
                i = blocks.Count - 1;
                type.NumericId = (ushort)(i + 1);
            }
            return (ushort)(i + 1);
        }
    }
}
