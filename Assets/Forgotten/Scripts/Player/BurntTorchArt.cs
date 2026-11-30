using UnityEngine;

namespace Forgotten.Player
{
    /// <summary>
    /// The Burnt Down Torch's pictures (2026-11-04, user: "lets just make it a burnt down tourch"): TorchModel.Build's burnt torch, baked by Claude's burnttorch/bake.py with the
    /// torch's own baker (torch/torch.py) - one for each stick it can be made with (Durability.Handle: 0 a fallen stick, 1 crude, 2 crude
    /// birch, 3 bone). Drawn at a whole torch's scale, so it shows shorter than a torch in its slot.
    /// </summary>
    public static class BurntTorchArt
    {
        static readonly Texture2D[] icons = new Texture2D[5];
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { for (int i = 0; i < icons.Length; i++) { if (icons[i] != null && Application.isPlaying) Object.Destroy(icons[i]); icons[i] = null; } }   // (destroyed, not just forgotten - 2026-11-04)

        /// <summary>Its one-slot picture (64 x 64) for this stick; null if it won't load.</summary>
        public static Texture2D For(int handle)
        {
            int h = Mathf.Clamp(handle, 0, 4);   // (4: a fallen birch stick's bark - 2026-11-28)
            if (icons[h] != null) return icons[h];
            try
            {
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Burnt Down Torch Icon " + h };
                if (!t.LoadImage(System.Convert.FromBase64String(Png[h]))) { Object.Destroy(t); return null; }
                t.filterMode = FilterMode.Point; t.wrapMode = TextureWrapMode.Clamp;
                return icons[h] = t;
            }
            catch { return null; }
        }

        static readonly string[] Png =
        {
            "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"
        };
    }
}
