using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>Shows one spoken line with the speaker's picture and name. A tap goes on at once.</summary>
    public sealed class Dialogue : MonoBehaviour
    {
        private Cast cast;
        private RectTransform plate, portrait;
        private RawImage picture;
        private Text speaker, line;
        private CanvasGroup group;
        private bool onward;

        public bool Showing => plate.gameObject.activeSelf;

        /// <param name="onTop">Below the goal, where the hand does not need the space; otherwise near the lower edge.</param>
        public void Initialise(Cast people, RectTransform safe, bool onTop)
        {
            cast = people;
            float edge = onTop ? 1f : 0f, bottom = onTop ? -590f : 150f;
            plate = Ui.Rect("Dialogue", safe, new Vector2(0.5f, edge), new Vector2(0.5f, edge), new Vector2(-500, bottom), new Vector2(500, bottom + 216));
            Ui.Paper(plate);
            group = plate.gameObject.AddComponent<CanvasGroup>();
            var tap = plate.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Skip);
            portrait = Ui.Box("Portrait", plate, new Vector2(0, 0.5f), new Vector2(112, 0), new Vector2(176, 176));
            Ui.Face(portrait, Ui.Wood).raycastTarget = false;
            RectTransform inside = Ui.Rect("Picture", portrait, Vector2.zero, Vector2.one, Vector2.one * 8, Vector2.one * -8);
            picture = inside.gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            speaker = Ui.Label(plate, "", Ui.Small + 3, Ui.Leaf, new Vector2(100, 62), 730, TextAnchor.MiddleLeft);
            line = Ui.Label(plate, "", Ui.Body, Ui.Ink, new Vector2(100, -24), 730, TextAnchor.MiddleLeft, 2);
            plate.gameObject.SetActive(false);
        }

        /// <summary>Goes on to what follows the line.</summary>
        public void Skip() => onward = true;

        public void Hide()
        {
            StopAllCoroutines();
            plate.gameObject.SetActive(false);
        }

        /// <summary>For a hint that stands by while the player already plays.</summary>
        public void Remark(string name, string text, float seconds)
        {
            StopAllCoroutines();
            StartCoroutine(Say(name, text, seconds));
        }

        /// <param name="name">Who speaks, as in the cast; null for the storyteller.</param>
        public IEnumerator Say(string name, string text, float seconds)
        {
            onward = false;
            plate.gameObject.SetActive(true);
            portrait.gameObject.SetActive(name != null);
            if (name != null) picture.texture = cast[name].portrait;
            speaker.text = name == null ? "" : Texts.Get("person." + name.ToLowerInvariant());
            line.text = text;
            line.alignment = name == null ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            line.rectTransform.anchoredPosition = name == null ? Vector2.zero : new Vector2(100, -24);
            yield return Motion.Run(0.18f, t => group.alpha = t);
            for (float time = 0f; time < seconds && !onward; time += Time.deltaTime) yield return null;
            yield return Motion.Run(0.15f, t => group.alpha = 1f - t);
            plate.gameObject.SetActive(false);
        }
    }
}
