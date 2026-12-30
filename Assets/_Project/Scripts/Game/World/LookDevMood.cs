using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Rebuild.Game
{
    /// <summary>
    /// Shows a building either ruined or restored, each with its own light and air. Change it in
    /// the inspector, or tap the screen while the scene plays.
    /// </summary>
    [ExecuteAlways]
    public sealed class LookDevMood : MonoBehaviour
    {
        [Serializable]
        public struct Mood
        {
            /// <summary>Holds the building, its sun and its post-processing volume.</summary>
            public GameObject root;
            public Color sky, equator, ground, background;
            public Cubemap reflections;
        }

        [SerializeField] private Mood ruined;
        [SerializeField] private Mood restored;
        [SerializeField] private Camera view;
        [SerializeField] private bool showRestored = true;

        public Camera View => view;

        public void Initialise(Camera camera, Mood ruinedMood, Mood restoredMood)
        {
            view = camera;
            ruined = ruinedMood;
            restored = restoredMood;
        }

        public void Show(bool asRestored)
        {
            showRestored = asRestored;
            Apply();
        }

        private void OnEnable() => Apply();

        private void Update()
        {
            if (Application.isPlaying)
            {
                Pointer pointer = Pointer.current;
                if (pointer != null && pointer.press.wasPressedThisFrame) Show(!showRestored);
            }
            else if (restored.root != null && restored.root.activeSelf != showRestored) Apply();
        }

        private void Apply()
        {
            if (view == null || ruined.root == null || restored.root == null) return;
            Mood mood = showRestored ? restored : ruined;
            ruined.root.SetActive(!showRestored);
            restored.root.SetActive(showRestored);
            view.backgroundColor = mood.background;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = mood.sky;
            RenderSettings.ambientEquatorColor = mood.equator;
            RenderSettings.ambientGroundColor = mood.ground;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = mood.reflections;
        }
    }
}
