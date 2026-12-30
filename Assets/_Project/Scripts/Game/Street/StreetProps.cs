using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The tools of a street. Lists are in the order of MaterialKind.</summary>
    public sealed class StreetProps : ScriptableObject
    {
        public GameObject[] containers, cubes;
        public Bolt bolt;
    }
}
