using System;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Every kind of debris the missions can use.</summary>
    public sealed class DebrisLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public MaterialKind kind;
            public int amount;
            /// <summary>In the units of <see cref="DebrisPiece"/>: 1 is light, 4 is heavy.</summary>
            public float mass;
            public GameObject prefab;
        }

        /// <summary>Drawn over pieces that can be lifted now.</summary>
        public Material rim;
        public Entry[] entries = Array.Empty<Entry>();

        public Entry Find(string id) =>
            Array.Find(entries, e => e.id == id) ?? throw new ArgumentException($"The debris library has no '{id}'.");
    }
}
