#if UNITY_EDITOR
using UnityEngine;

namespace Rebuild.PlayTests
{
    /// <summary>Runs without a window must not play the game's sounds through the computer's speakers.</summary>
    internal static class SilentRuns
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Mute()
        {
            if (Application.isBatchMode) AudioListener.volume = 0f;
        }
    }
}
#endif
