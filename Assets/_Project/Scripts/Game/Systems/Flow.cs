using System.Collections;
using Rebuild.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>Lives as long as the game: goes from scene to scene behind a soft fade, and keeps the music playing.</summary>
    public sealed class Flow : MonoBehaviour
    {
        public const string Menu = "Menu", Opening = "Opening", City = "City", Street = "BakeryStreet", Demolition = "Demolition", Network = "Network";
        private const float FadeSeconds = 0.35f;

        private static Flow instance;

        private Image veil;
        private Sound sound;

        public static bool Busy { get; private set; }

        /// <summary>The place the player went to work at.</summary>
        public static string Site { get; set; }

        /// <summary>A place that was finished in a mission and has yet to be celebrated in the city.</summary>
        public static string JustRestored { get; set; }

        /// <summary>The scene where a kind of work is done.</summary>
        public static string SceneFor(WorkKind work) => work == WorkKind.Clearing ? Street : work == WorkKind.Demolition ? Demolition : Network;

        public static Sound Sound => Instance.sound;

        private static Flow Instance
        {
            get
            {
                if (instance != null) return instance;
                var host = new GameObject("Flow");
                DontDestroyOnLoad(host);
                return host.AddComponent<Flow>();
            }
        }

        private void Awake()
        {
            instance = this;
            Busy = false;
            GameSettings.LoadLanguage();
            sound = gameObject.AddComponent<Sound>();
            sound.Initialise();
            Canvas canvas = new GameObject("Veil").AddComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 1000;
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            veil = new GameObject("Veil", typeof(RectTransform)).AddComponent<Image>();
            veil.transform.SetParent(canvas.transform, false);
            veil.rectTransform.anchorMin = Vector2.zero;
            veil.rectTransform.anchorMax = Vector2.one;
            veil.rectTransform.sizeDelta = Vector2.zero;
            Shade(0f);
        }

        public static void Go(string scene)
        {
            if (!Busy) Instance.StartCoroutine(Instance.Travel(scene));
        }

        private IEnumerator Travel(string scene)
        {
            Busy = true;
            yield return Motion.Run(FadeSeconds, Shade);
            yield return SceneManager.LoadSceneAsync(scene);
            // The first frames of a scene are its slowest; they stay hidden.
            yield return null;
            yield return null;
            Busy = false;
            yield return Motion.Run(FadeSeconds, t => Shade(1f - t));
        }

        private void Shade(float dark)
        {
            veil.color = new Color(0.07f, 0.1f, 0.09f, dark);
            veil.raycastTarget = dark > 0.5f;
        }
    }
}
