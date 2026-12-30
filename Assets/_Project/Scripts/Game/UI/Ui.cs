using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>
    /// The interface kit: one set of colours, sizes and parts for every screen. Cream paper with a
    /// wooden edge, dark green ink, and gold only for rewards.
    /// </summary>
    public static class Ui
    {
        public static readonly Color Cream = Props.Hex(0xFFF8E7), Ink = Props.Hex(0x1F3B2F), Soft = Props.Hex(0x66776C), Leaf = Props.Hex(0x2E8B57),
            Wood = Props.Hex(0x9A6B40), Gold = Props.Hex(0xF2B233), Alert = Props.Hex(0xC9472F), Track = Props.Hex(0xE2D8C0), Night = Props.Hex(0x1B2F28);

        public const int Title = 60, Heading = 46, Body = 36, Small = 29;

        public static Font Font { get; set; }

        public static Canvas Screen(GameObject host)
        {
            var canvas = host.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = host.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f;
            host.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null) new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            return canvas;
        }

        /// <summary>The part of the screen that no notch or gesture bar covers.</summary>
        public static RectTransform SafeArea(Canvas canvas)
        {
            RectTransform safe = Fill("SafeArea", canvas.transform);
            Rect area = UnityEngine.Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / UnityEngine.Screen.width, area.yMin / UnityEngine.Screen.height);
            safe.anchorMax = new Vector2(area.xMax / UnityEngine.Screen.width, area.yMax / UnityEngine.Screen.height);
            return safe;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        public static RectTransform Fill(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        /// <summary>A box of a fixed size, centred on a point that is measured from an anchor.</summary>
        public static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size) =>
            Rect(name, parent, anchor, anchor, position - size / 2f, position + size / 2f);

        /// <summary>Gives a box a rounded face in one colour.</summary>
        public static Image Face(RectTransform rect, Color color, Sprite sprite = null)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite != null ? sprite : Icons.Panel;
            image.type = Image.Type.Sliced;
            image.color = color;
            return image;
        }

        /// <summary>Gives a box the look of a paper card in a wooden frame.</summary>
        public static Image Paper(RectTransform rect) => Face(rect, Color.white, Icons.Paper);

        public static Image Picture(Transform parent, string name, Sprite sprite, Color color, float size)
        {
            RectTransform rect = Box(name, parent, Vector2.one * 0.5f, Vector2.zero, Vector2.one * size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <param name="lines">Room for this many lines. Longer translations shrink instead of being cut off.</param>
        public static Text Label(Transform parent, string text, int size, Color color, Vector2 position, float width, TextAnchor align = TextAnchor.MiddleCenter, int lines = 1)
        {
            int scaled = Mathf.RoundToInt(size * GameSettings.TextScale);
            RectTransform rect = Box("Label", parent, Vector2.one * 0.5f, position, new Vector2(width, scaled * (lines == 1 ? 1.5f : 1.3f * lines)));
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.fontSize = scaled;
            label.color = color;
            label.alignment = align;
            label.text = text;
            label.raycastTarget = false;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = scaled;
            return label;
        }

        public static Text Button(Transform parent, string name, string text, Vector2 anchor, Vector2 position, Vector2 size, Color color, Action tapped)
        {
            RectTransform rect = Box(name, parent, anchor, position, size);
            Face(rect, color, Icons.Button);
            Press(rect, tapped);
            return Label(rect, text, 42, Color.white, new Vector2(0, 5), size.x - 50);
        }

        public static RectTransform IconButton(Transform parent, string name, Sprite icon, Vector2 anchor, Vector2 position, float size, Action tapped)
        {
            RectTransform rect = Box(name, parent, anchor, position, Vector2.one * size);
            Paper(rect);
            Press(rect, tapped);
            Picture(rect, "Icon", icon, Ink, size * 0.58f);
            return rect;
        }

        private static void Press(RectTransform rect, Action tapped)
        {
            var button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f);
            colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.75f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                Haptics.Light();
                Flow.Sound.Tap();
                tapped();
            });
        }

        /// <summary>A bar that fills from the left. Move the returned fill's right anchor.</summary>
        public static RectTransform Bar(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
        {
            RectTransform track = Box(name, parent, anchor, position, size);
            Face(track, Track).raycastTarget = false;
            RectTransform fill = Fill("Fill", track);
            Face(fill, Leaf).raycastTarget = false;
            return fill;
        }

        public static void SetBar(RectTransform fill, float share)
        {
            fill.gameObject.SetActive(share > 0f);
            fill.anchorMax = new Vector2(Mathf.Lerp(0.05f, 1f, share), 1f);
        }

        /// <summary>A line of a settings page that is switched on and off.</summary>
        public static void Switch(Transform page, float y, string text, bool on, Action<bool> changed)
        {
            Line(page, y, text);
            RectTransform rect = Box("Switch " + text, page, Vector2.one * 0.5f, new Vector2(270, y), new Vector2(150, 76));
            Image face = Face(rect, Color.white, Icons.Pill);
            Image knob = Picture(rect, "Knob", Icons.Disc, Color.white, 62);
            void Show()
            {
                face.color = on ? Leaf : Props.Hex(0xB9B4A2);
                knob.rectTransform.anchoredPosition = new Vector2(on ? 37 : -37, 0);
            }
            Press(rect, () =>
            {
                on = !on;
                Show();
                changed(on);
            });
            Show();
        }

        /// <summary>A line of a settings page with a slider in whole steps.</summary>
        public static void Slide(Transform page, float y, string text, int from, int to, int value, Action<int> changed)
        {
            Line(page, y, text);
            RectTransform rect = Box("Slider " + text, page, Vector2.one * 0.5f, new Vector2(165, y), new Vector2(360, 76));
            rect.gameObject.AddComponent<Image>().color = Color.clear; // Makes the whole height touchable.
            RectTransform track = Rect("Track", rect, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -11), new Vector2(0, 11));
            Face(track, Track, Icons.Pill);
            RectTransform room = Rect("Room", rect, Vector2.zero, Vector2.one, new Vector2(30, 0), new Vector2(-30, 0));
            RectTransform fill = Rect("Fill", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); // The slider stretches it over its parent's height.
            Face(fill, Leaf, Icons.Pill);
            Image knob = Picture(room, "Knob", Icons.Disc, Leaf, 64);
            knob.raycastTarget = true;
            var slider = rect.gameObject.AddComponent<Slider>();
            slider.targetGraphic = knob;
            slider.fillRect = fill;
            slider.handleRect = knob.rectTransform;
            slider.minValue = from;
            slider.maxValue = to;
            slider.wholeNumbers = true;
            slider.SetValueWithoutNotify(value);
            knob.rectTransform.sizeDelta = new Vector2(64, 0);
            knob.preserveAspect = true;
            slider.onValueChanged.AddListener(v => changed((int)v));
        }

        /// <summary>A line of a settings page that steps through a few named values.</summary>
        public static void Choice(Transform page, float y, string text, string[] names, int value, Action<int> changed)
        {
            Line(page, y, text);
            Text shown = null;
            shown = Button(page, "Choice " + text, names[value], Vector2.one * 0.5f, new Vector2(165, y), new Vector2(360, 82), Wood, () =>
            {
                value = (value + 1) % names.Length;
                shown.text = names[value];
                changed(value);
            });
        }

        private static void Line(Transform page, float y, string text) => Label(page, text, Body, Ink, new Vector2(-215, y), 350, TextAnchor.MiddleLeft);
    }
}
