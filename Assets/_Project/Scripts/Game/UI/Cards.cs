using System;
using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>Shows one card at a time over a dimmed screen, and holds the settings and pause cards every screen shares.</summary>
    public sealed class Cards : MonoBehaviour
    {
        private RectTransform overlay;

        /// <summary>The player changed a setting that a screen may have to redraw for.</summary>
        public event Action SettingsChanged;

        public bool IsOpen => overlay != null;

        /// <summary>The way back to the main menu, offered on the settings card where it is set.</summary>
        public Action Home { get; set; }

        /// <param name="tappedOutside">Called for a tap beside the card. Without it, only the card's own buttons close it.</param>
        public RectTransform Open(float width, float height, Action tappedOutside = null)
        {
            Close();
            overlay = Ui.Fill("Overlay", transform);
            overlay.gameObject.AddComponent<Image>().color = new Color(0.06f, 0.11f, 0.09f, 0.6f);
            if (tappedOutside != null)
            {
                var outside = overlay.gameObject.AddComponent<Button>();
                outside.transition = Selectable.Transition.None;
                outside.onClick.AddListener(() => tappedOutside());
            }
            RectTransform card = Ui.Box("Card", overlay, Vector2.one * 0.5f, Vector2.zero, new Vector2(width, height));
            Ui.Paper(card);
            StartCoroutine(Motion.Pop(card, Vector3.one, 0.25f));
            return card;
        }

        public void Close()
        {
            if (overlay == null) return;
            overlay.gameObject.SetActive(false); // Destroying waits for the end of the frame.
            Destroy(overlay.gameObject);
            overlay = null;
        }

        /// <summary>A button that closes the card and then acts.</summary>
        public void Button(RectTransform card, string name, string text, float y, Color color, Action tapped, float width = 540f) =>
            Ui.Button(card, name, text, Vector2.one * 0.5f, new Vector2(0, y), new Vector2(width, 124), color, () =>
            {
                Close();
                tapped?.Invoke();
            });

        public void Settings(Action closed = null)
        {
            RectTransform card = Open(900, 1500);
            Ui.Label(card, Texts.Get("settings"), Ui.Title, Ui.Ink, new Vector2(0, 660), 760);
            float y = 540f;
            float Next() => (y -= 108f) + 108f;
            void Changed()
            {
                Flow.Sound.ApplySettings();
                GameSettings.ApplyPicture();
                SettingsChanged?.Invoke();
            }
            // Words and sizes change on this card too, so it is built again.
            void Redraw()
            {
                Changed();
                Settings(closed);
            }
            string[] Names(string key) => new[] { Texts.Get(key + ".0"), Texts.Get(key + ".1"), Texts.Get(key + ".2") };

            Ui.Slide(card, Next(), Texts.Get("settings.music"), 0, 10, GameSettings.Music, v => { GameSettings.Music = v; Changed(); });
            Ui.Slide(card, Next(), Texts.Get("settings.effects"), 0, 10, GameSettings.Effects, v => { GameSettings.Effects = v; Changed(); });
            Ui.Switch(card, Next(), Texts.Get("settings.haptics"), GameSettings.Haptics, v => { GameSettings.Haptics = v; Changed(); });
            var languages = new string[Texts.Languages.Count];
            int spoken = 0;
            for (int i = 0; i < languages.Length; i++)
            {
                languages[i] = Texts.In(i, "language");
                if (Texts.Languages[i] == Texts.Language) spoken = i;
            }
            Ui.Choice(card, Next(), Texts.Get("settings.language"), languages, spoken, v => { GameSettings.SetLanguage(Texts.Languages[v]); Redraw(); });
            Ui.Choice(card, Next(), Texts.Get("settings.graphics"), Names("settings.graphics"), GameSettings.Graphics, v => { GameSettings.Graphics = v; Changed(); });
            Ui.Choice(card, Next(), Texts.Get("settings.frames"), new[] { "30", "60" }, GameSettings.FrameRate == 60 ? 1 : 0, v => { GameSettings.FrameRate = v == 1 ? 60 : 30; Changed(); });
            Ui.Slide(card, Next(), Texts.Get("settings.camera"), 5, 20, GameSettings.CameraSpeed, v => { GameSettings.CameraSpeed = v; Changed(); });
            Ui.Choice(card, Next(), Texts.Get("settings.text"), Names("settings.text"), GameSettings.TextSize, v => { GameSettings.TextSize = v; Redraw(); });
            Ui.Switch(card, Next(), Texts.Get("settings.left"), GameSettings.LeftHand, v => { GameSettings.LeftHand = v; Changed(); });
            Ui.Switch(card, Next(), Texts.Get("settings.calm"), GameSettings.ReducedMotion, v => { GameSettings.ReducedMotion = v; Changed(); });
            if (Home == null)
            {
                Button(card, "Close", Texts.Get("button.continue"), -650f, Ui.Leaf, closed);
                return;
            }
            Ui.Button(card, "Home", Texts.Get("button.menu"), Vector2.one * 0.5f, new Vector2(-205f, -650f), new Vector2(380f, 124f), Ui.Wood, () =>
            {
                Close();
                Home();
            });
            Ui.Button(card, "Close", Texts.Get("button.continue"), Vector2.one * 0.5f, new Vector2(205f, -650f), new Vector2(380f, 124f), Ui.Leaf, () =>
            {
                Close();
                closed?.Invoke();
            });
        }

        /// <summary>The pause card of a mission.</summary>
        public void Pause(Action leave)
        {
            RectTransform card = Open(760, 720);
            Ui.Label(card, Texts.Get("pause"), Ui.Title, Ui.Ink, new Vector2(0, 255), 640);
            Button(card, "Resume", Texts.Get("button.continue"), 95f, Ui.Leaf, null);
            Button(card, "Settings", Texts.Get("settings"), -55f, Ui.Wood, () => Settings(() => Pause(leave)));
            Button(card, "Leave", Texts.Get("button.city"), -205f, Ui.Wood, leave);
        }
    }
}
