using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Small easing helpers for coroutines.</summary>
    public static class Motion
    {
        public static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Overshoots a little before it settles at 1.</summary>
        public static float Back(float t)
        {
            float u = t - 1f;
            return 1f + 2.4f * u * u * u + 1.4f * u * u;
        }

        public static IEnumerator Run(float seconds, Action<float> step)
        {
            for (float time = 0f; time < seconds; time += Time.deltaTime)
            {
                step(time / seconds);
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator Pop(Transform target, Vector3 fullScale, float seconds) =>
            Run(seconds, t => { if (target) target.localScale = fullScale * Mathf.Max(0.001f, Back(t)); });
    }
}
