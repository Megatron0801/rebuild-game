using System;
using System.Collections;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>The whole prototype interface. It only shows state and reports taps; the rules live elsewhere.</summary>
    public sealed class Hud : MonoBehaviour
    {
        private static readonly Color Ink = Props.Hex(0x24343D), Paper = Props.Hex(0xFFFBF2), Accent = Props.Hex(0x2E9E6B), Muted = Props.Hex(0x7C8A90);

        private Font font;
        private Canvas canvas;
        private RectTransform safe, overlay;
        private Text goal, level, gold, toast, actionLabel;
        private Image levelFill, toastBack, finger;
        private Button action;
        private RectTransform costRow;
        private readonly Text[] stock = new Text[MaterialKinds.Count];
        private readonly RectTransform[] stockIcons = new RectTransform[MaterialKinds.Count];
        private Action onAction;
        private Coroutine toastRoutine;
        private float shownGold;
        private int targetGold;

        public event Action SettingsChanged;

        public bool OverlayOpen => overlay != null;

        public void Initialise(ArtLibrary art)
        {
            font = art.font;
            canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f;
            gameObject.AddComponent<GraphicRaycaster>();
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

            safe = Rect("SafeArea", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Rect area = Screen.safeArea;
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            BuildTop();
            BuildBottom();

            finger = Picture(canvas.transform, "Finger", Icons.Disc, new Color(1f, 1f, 1f, 0.75f), 90f);
            finger.rectTransform.anchorMin = finger.rectTransform.anchorMax = Vector2.zero;
            finger.gameObject.SetActive(false);
        }

        public void SetGoal(string text) => goal.text = text;

        public void ShowPlayer(PlayerState player, bool instantly = false)
        {
            targetGold = player.Gold;
            if (instantly) shownGold = targetGold;
            level.text = Texts.Get("level", player.Level);
            int from = PlayerState.ExperienceForLevel(player.Level), to = PlayerState.ExperienceForLevel(player.Level + 1);
            levelFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(0.04f, 1f, (player.Experience - from) / (float)(to - from)), 1f);
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                var kind = (MaterialKind)i;
                stock[i].text = player.Scrap[kind] > 0 ? $"{player.Materials[kind]} <color=#7C8A90><size=26>+{player.Scrap[kind]}</size></color>" : player.Materials[kind].ToString();
            }
        }

        /// <summary>Where a material is counted, in screen pixels.</summary>
        public Vector2 StockPoint(MaterialKind kind) => stockIcons[(int)kind].position;

        /// <summary>The material's sign jumps when something arrives there.</summary>
        public void PulseStock(MaterialKind kind) =>
            StartCoroutine(Motion.Run(0.22f, t => stockIcons[(int)kind].localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(t * Mathf.PI))));

        public void SetAction(string label, bool enabled, Action tapped, Cost? cost = null, PlayerState player = null)
        {
            action.gameObject.SetActive(true);
            action.interactable = enabled;
            actionLabel.text = label;
            onAction = tapped;
            foreach (Transform child in costRow) Destroy(child.gameObject);
            costRow.gameObject.SetActive(cost.HasValue);
            if (!cost.HasValue) return;
            Chip(costRow, Icons.Coin, cost.Value.Gold.ToString(), player.Gold >= cost.Value.Gold);
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                var kind = (MaterialKind)i;
                int need = cost.Value[kind];
                if (need > 0) Chip(costRow, Icons.For(kind), $"{player.Materials[kind]}/{need}", player.Materials[kind] >= need);
            }
        }

        public void HideAction()
        {
            action.gameObject.SetActive(false);
            costRow.gameObject.SetActive(false);
        }

        public void Toast(string text)
        {
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toastRoutine = StartCoroutine(ShowToast(text));
        }

        /// <summary>Shows the drag gesture between two screen points; t runs from 0 to 1.</summary>
        public void ShowFinger(Vector2 from, Vector2 to, float t)
        {
            finger.gameObject.SetActive(true);
            finger.rectTransform.anchoredPosition = Vector2.Lerp(from, to, Motion.Smooth(t)) / canvas.scaleFactor;
        }

        public void HideFinger() => finger.gameObject.SetActive(false);

        public void ShowResult(MissionSession session, Action collected)
        {
            RectTransform card = OpenCard(900, 860);
            Label(card, Texts.Get("result.title"), 64, Ink, new Vector2(0, 300), 820);
            for (int i = 0; i < 3; i++)
            {
                Image star = Picture(card, "Star", Icons.Star, i < session.Stars ? Props.Hex(0xF7B733) : Props.Hex(0xDDD8CC), i == 1 ? 210 : 170);
                star.rectTransform.anchoredPosition = new Vector2((i - 1) * 215, i == 1 ? 130 : 105);
                StartCoroutine(PopLater(star.transform, 0.15f + i * 0.2f));
            }
            Label(card, Texts.Get("result.stars", Mathf.CeilToInt(session.ElapsedSeconds), (int)session.Definition.ParSeconds, session.Waste, session.Definition.MaxWaste), 32, Muted, new Vector2(0, -45), 840);
            Label(card, Texts.Get("result.reward", session.Definition.GoldReward, session.Definition.ExperienceReward), 44, Accent, new Vector2(0, -135), 840);
            CardButton(card, Texts.Get("button.collect"), new Vector2(0, -310), collected);
        }

        /// <summary>The before/after card. It owns both pictures and frees them when it closes.</summary>
        public void ShowBeforeAfter(Texture2D before, Texture2D after, Action closed)
        {
            float width = 440f, height = Mathf.Min(760f, width * before.height / before.width);
            RectTransform card = OpenCard(980, height + 460);
            float top = (height + 460) / 2f;
            Label(card, Texts.Get("restored"), 60, Ink, new Vector2(0, top - 90), 900);
            for (int i = 0; i < 2; i++)
            {
                RectTransform frame = Rect("Photo", card, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
                frame.sizeDelta = new Vector2(width, height);
                frame.anchoredPosition = new Vector2(i == 0 ? -230 : 230, top - 200 - height / 2f);
                var photo = frame.gameObject.AddComponent<RawImage>();
                photo.texture = i == 0 ? before : after;
                float shown = height / width * before.width / before.height;
                photo.uvRect = new Rect(0, (1f - shown) / 2f, 1, shown);
                Label(card, Texts.Get(i == 0 ? "before" : "after"), 34, i == 0 ? Muted : Accent, new Vector2(i == 0 ? -230 : 230, top - 170), width);
            }
            CardButton(card, Texts.Get("button.continue"), new Vector2(0, -top + 110), () =>
            {
                Destroy(before);
                Destroy(after);
                closed();
            });
        }

        private void ShowSettings()
        {
            if (overlay != null) return;
            RectTransform card = OpenCard(860, 960);
            Label(card, Texts.Get("settings"), 60, Ink, new Vector2(0, 390), 760);
            Toggle(card, 230, "settings.music", GameSettings.Music, on => GameSettings.Music = on);
            Toggle(card, 90, "settings.effects", GameSettings.Effects, on => GameSettings.Effects = on);
            Toggle(card, -50, "settings.haptics", GameSettings.Haptics, on => GameSettings.Haptics = on);
            Text language = null;
            language = MakeButton(card, "Language", Texts.Get("settings.language"), new Vector2(700, 110), Muted, () =>
            {
                GameSettings.SetLanguage(!Texts.Turkish);
                CloseOverlay();
                SettingsChanged?.Invoke();
                ShowSettings();
            }, new Vector2(0, -190));
            CardButton(card, Texts.Get("button.continue"), new Vector2(0, -370), () => { });
        }

        private void Toggle(RectTransform card, float y, string key, bool on, Action<bool> set)
        {
            Text label = null;
            string Caption() => $"{Texts.Get(key)}: {Texts.Get(on ? "on" : "off")}";
            label = MakeButton(card, key, Caption(), new Vector2(700, 110), on ? Accent : Muted, () =>
            {
                on = !on;
                set(on);
                label.text = Caption();
                label.transform.parent.GetComponent<Image>().color = on ? Accent : Muted;
                SettingsChanged?.Invoke();
            }, new Vector2(0, y));
        }

        private void BuildTop()
        {
            RectTransform bar = Panel(safe, "TopBar", Paper, new Vector2(0, 1), new Vector2(1, 1), new Vector2(24, -224), new Vector2(-24, -24));
            level = Label(bar, "", 36, Ink, Vector2.zero, 230, TextAnchor.MiddleLeft);
            Anchor(level.rectTransform, new Vector2(0, 1), new Vector2(145, -46));
            RectTransform track = Panel(bar, "Level", Props.Hex(0xE4DFD2), new Vector2(0, 1), new Vector2(0, 1), new Vector2(270, -60), new Vector2(560, -32));
            levelFill = Panel(track, "Fill", Accent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).GetComponent<Image>();
            Image coin = Picture(bar, "Coin", Icons.Coin, Color.white, 56);
            Anchor(coin.rectTransform, new Vector2(0, 1), new Vector2(630, -46));
            gold = Label(bar, "0", 40, Ink, Vector2.zero, 200, TextAnchor.MiddleLeft);
            Anchor(gold.rectTransform, new Vector2(0, 1), new Vector2(770, -46));
            Button gear = new GameObject("Settings", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
            gear.transform.SetParent(bar, false);
            gear.GetComponent<Image>().sprite = Icons.Gear;
            gear.GetComponent<Image>().color = Muted;
            ((RectTransform)gear.transform).sizeDelta = new Vector2(76, 76);
            Anchor((RectTransform)gear.transform, new Vector2(1, 1), new Vector2(-62, -50));
            gear.onClick.AddListener(ShowSettings);
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                Image icon = Picture(bar, "Icon", Icons.For((MaterialKind)i), Color.white, 62);
                stockIcons[i] = icon.rectTransform;
                Anchor(icon.rectTransform, new Vector2(0, 0), new Vector2(62 + i * 250, 54));
                stock[i] = Label(bar, "0", 38, Ink, Vector2.zero, 160, TextAnchor.MiddleLeft);
                Anchor(stock[i].rectTransform, new Vector2(0, 0), new Vector2(186 + i * 250, 54));
            }
            RectTransform goalPanel = Panel(safe, "Goal", Ink, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-430, -330), new Vector2(430, -244));
            goal = Label(goalPanel, "", 36, Color.white, Vector2.zero, 830);
            toastBack = Panel(safe, "Toast", new Color(0.14f, 0.2f, 0.24f, 0.92f), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-450, -440), new Vector2(450, -350)).GetComponent<Image>();
            toast = Label((RectTransform)toastBack.transform, "", 34, Props.Hex(0xFFE2A0), Vector2.zero, 860);
            toastBack.raycastTarget = false;
            toastBack.gameObject.SetActive(false);
        }

        private void BuildBottom()
        {
            Text label = MakeButton(safe, "Action", "", new Vector2(620, 140), Accent, () => onAction?.Invoke(), Vector2.zero);
            label.fontSize = 48;
            actionLabel = label;
            action = label.transform.parent.GetComponent<Button>();
            Anchor((RectTransform)action.transform, new Vector2(0.5f, 0), new Vector2(0, 120));
            costRow = Panel(safe, "Cost", Paper, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-480, 210), new Vector2(480, 310));
            var layout = costRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8;
            layout.childForceExpandWidth = false;
            HideAction();
        }

        private void Chip(RectTransform parent, Sprite icon, string text, bool enough)
        {
            RectTransform chip = Rect("Chip", parent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            var size = chip.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 178;
            size.preferredHeight = 80;
            Image image = Picture(chip, "Icon", icon, Color.white, 56);
            Anchor(image.rectTransform, new Vector2(0, 0.5f), new Vector2(40, 0));
            Text label = Label(chip, text, 36, enough ? Ink : Props.Hex(0xC9472F), Vector2.zero, 100, TextAnchor.MiddleLeft);
            Anchor(label.rectTransform, new Vector2(0, 0.5f), new Vector2(126, 0));
        }

        private RectTransform OpenCard(float width, float height)
        {
            CloseOverlay();
            overlay = Rect("Overlay", canvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlay.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.12f, 0.15f, 0.55f);
            RectTransform card = Panel(overlay, "Card", Paper, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(-width / 2, -height / 2), new Vector2(width / 2, height / 2));
            StartCoroutine(Motion.Pop(card, Vector3.one, 0.3f));
            return card;
        }

        private void CloseOverlay()
        {
            if (overlay != null) Destroy(overlay.gameObject);
            overlay = null;
        }

        private void CardButton(RectTransform card, string text, Vector2 position, Action tapped) =>
            MakeButton(card, "Button", text, new Vector2(520, 130), Accent, () =>
            {
                CloseOverlay();
                tapped();
            }, position).fontSize = 44;

        private Text MakeButton(RectTransform parent, string name, string text, Vector2 size, Color color, Action tapped, Vector2 position)
        {
            RectTransform rect = Panel(parent, name, color, Vector2.one * 0.5f, Vector2.one * 0.5f, position - size / 2, position + size / 2);
            var button = rect.gameObject.AddComponent<Button>();
            ColorBlock colors = button.colors;
            colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                Haptics.Light();
                tapped();
            });
            return Label(rect, text, 40, Color.white, Vector2.zero, size.x - 40);
        }

        private Text Label(RectTransform parent, string text, int size, Color color, Vector2 position, float width, TextAnchor align = TextAnchor.MiddleCenter)
        {
            RectTransform rect = Rect("Label", parent, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            rect.sizeDelta = new Vector2(width, size * 1.5f);
            rect.anchoredPosition = position;
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = align;
            label.text = text;
            label.raycastTarget = false;
            // Longer translations shrink instead of being cut off.
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 20;
            label.resizeTextMaxSize = size;
            return label;
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private static RectTransform Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            RectTransform rect = Rect(name, parent, min, max, offsetMin, offsetMax);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Icons.Panel;
            image.type = Image.Type.Sliced;
            image.color = color;
            return rect;
        }

        private static Image Picture(Transform parent, string name, Sprite sprite, Color color, float size)
        {
            RectTransform rect = Rect(name, parent, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
            rect.sizeDelta = Vector2.one * size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static void Anchor(RectTransform rect, Vector2 corner, Vector2 position)
        {
            rect.anchorMin = rect.anchorMax = corner;
            rect.anchoredPosition = position;
        }

        private static IEnumerator PopLater(Transform target, float delay)
        {
            target.localScale = Vector3.zero;
            yield return new WaitForSeconds(delay);
            yield return Motion.Pop(target, Vector3.one, 0.35f);
        }

        private IEnumerator ShowToast(string text)
        {
            toast.text = text;
            toastBack.gameObject.SetActive(true);
            yield return Motion.Pop(toastBack.transform, Vector3.one, 0.2f);
            yield return new WaitForSeconds(1.8f);
            toastBack.gameObject.SetActive(false);
        }

        private void Update()
        {
            shownGold = Mathf.MoveTowards(shownGold, targetGold, Mathf.Max(200f, Mathf.Abs(targetGold - shownGold) * 4f) * Time.deltaTime);
            gold.text = Mathf.RoundToInt(shownGold).ToString();
        }
    }
}
