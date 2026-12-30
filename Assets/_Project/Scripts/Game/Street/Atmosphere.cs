using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rebuild.Game
{
    /// <summary>Blends light, sky and picture grading between a ruined and a restored street.</summary>
    public sealed class Atmosphere : MonoBehaviour
    {
        [Serializable]
        public struct Look
        {
            public Color sun, sky, equator, ground, background;
            public float sunIntensity, shadow;
            public Cubemap reflections;
        }

        [SerializeField] private Light sun = null;
        [SerializeField] private Camera view = null;
        [SerializeField] private Volume restoredVolume = null;
        [SerializeField] private Look ruined, restored;

        public void Initialise(Light light, Camera camera, Volume volume, Look before, Look after)
        {
            sun = light;
            view = camera;
            restoredVolume = volume;
            ruined = before;
            restored = after;
        }

        /// <param name="t">0 is ruined, 1 is restored.</param>
        public void Blend(float t)
        {
            sun.color = Color.Lerp(ruined.sun, restored.sun, t);
            sun.intensity = Mathf.Lerp(ruined.sunIntensity, restored.sunIntensity, t);
            sun.shadowStrength = Mathf.Lerp(ruined.shadow, restored.shadow, t);
            view.backgroundColor = Color.Lerp(ruined.background, restored.background, t);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(ruined.sky, restored.sky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ruined.equator, restored.equator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ruined.ground, restored.ground, t);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = t < 0.5f ? ruined.reflections : restored.reflections;
            // The ruined volume always applies; this one covers it.
            restoredVolume.weight = t;
        }
    }
}
