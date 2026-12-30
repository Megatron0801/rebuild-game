using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The first thing that runs: prepares what lives as long as the game, then opens the menu.</summary>
    public sealed class Boot : MonoBehaviour
    {
        private IEnumerator Start()
        {
            Flow.Sound.ApplySettings(); // Creates the sounds, which takes a moment.
            yield return null;
            Flow.Go(Flow.Menu);
        }
    }
}
