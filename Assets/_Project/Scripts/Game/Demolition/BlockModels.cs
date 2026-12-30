using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The models a building to be taken down is made of.</summary>
    public sealed class BlockModels : ScriptableObject
    {
        public Material material;
        public Mesh[] weak;
        public Mesh strong, cracked, kept;
        /// <summary>What is left of a broken block.</summary>
        public GameObject[] rubble;

        public Mesh For(BlockKind kind, bool isCracked, int variant)
        {
            switch (kind)
            {
                case BlockKind.Weak: return weak[variant % weak.Length];
                case BlockKind.Protected: return kept;
                default: return isCracked ? cracked : strong;
            }
        }
    }
}
