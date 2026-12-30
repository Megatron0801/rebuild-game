using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rebuild.Game
{
    /// <summary>Blends light, sky and picture grading between a ruined and a restored street.</summary>
    [ExecuteAlways]
    public sealed class Atmosphere : MonoBehaviour
    {
        [Serializable]
        public struct Look
        {
            public Color sun, sky, equator, ground;
            /// <summary>The picture's sky, and the street that goes on past the modelled plot.</summary>
            public Color skyTop, haze, lawn, paving, road;
            public float sunIntensity, shadow;
            public Cubemap reflections;
            /// <summary>How much of the sky's mirror light is missing: 0 by day, near 1 at night.</summary>
            public float dark;
        }

        [SerializeField] private Light sun = null;
        [SerializeField] private Volume restoredVolume = null;
        [SerializeField] private Look ruined, restored;

        public void Initialise(Light light, Volume volume, Look before, Look after)
        {
            sun = light;
            restoredVolume = volume;
            ruined = before;
            restored = after;
        }

        // Shader globals are not saved with a scene, so the editor needs them set as well.
        private void OnEnable() => BlendSurroundings(0f);

        private void BlendSurroundings(float t)
        {
            void Set(string name, Color from, Color to) => Shader.SetGlobalColor(name, Color.Lerp(from, to, t).linear);
            Set("_StreetSkyTop", ruined.skyTop, restored.skyTop);
            Set("_StreetSkyHaze", ruined.haze, restored.haze);
            Set("_StreetLawn", ruined.lawn, restored.lawn);
            Set("_StreetPaving", ruined.paving, restored.paving);
            Set("_StreetRoad", ruined.road, restored.road);
        }

        /// <param name="t">0 is ruined, 1 is restored.</param>
        public void Blend(float t)
        {
            sun.color = Color.Lerp(ruined.sun, restored.sun, t);
            sun.intensity = Mathf.Lerp(ruined.sunIntensity, restored.sunIntensity, t);
            sun.shadowStrength = Mathf.Lerp(ruined.shadow, restored.shadow, t);
            BlendSurroundings(t);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(ruined.sky, restored.sky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(ruined.equator, restored.equator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(ruined.ground, restored.ground, t);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 1f - Mathf.Lerp(ruined.dark, restored.dark, t);
            RenderSettings.customReflectionTexture = t < 0.5f ? ruined.reflections : restored.reflections;
            // The ruined volume always applies; this one covers it.
            restoredVolume.weight = t;
        }
    }
}
