using System;
using System.Collections;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>The interface of a mission. It only shows state and reports taps; the rules live elsewhere.</summary>
    public sealed class Hud : MonoBehaviour
    {
        private Canvas canvas;
        private Cards cards;
        private RectTransform safe, levelFill, pause;
        private Text goal, level, gold, toast, actionLabel;
        private Image toastBack, finger;
        private Button action;
        private RectTransform costRow;
        private readonly Text[] stock = new Text[MaterialKinds.Count];
        private readonly RectTransform[] stockIcons = new RectTransform[MaterialKinds.Count];
        private Action onAction;
        private Coroutine toastRoutine;
        private float shownGold;
        private int targetGold;

        public event Action SettingsChanged;

        /// <summary>Where the pause card's way out leads. Without it there is only the settings card. Set it before Initialise.</summary>
        public Action Leave { get; set; }

        public bool OverlayOpen => cards.IsOpen;

        /// <summary>The part of the screen that no notch covers, for what a mission adds of its own.</summary>
        public RectTransform Safe => safe;

        public void Initialise(ArtLibrary art)
        {
            Ui.Font = art.font;
            canvas = Ui.Screen(gameObject);
            cards = gameObject.AddComponent<Cards>();
            cards.SettingsChanged += () =>
            {
                PlaceForHand();
                SettingsChanged?.Invoke();
            };
            safe = Ui.SafeArea(canvas);
            BuildTop();
            BuildBottom();

            finger = Ui.Picture(canvas.transform, "Finger", Icons.Disc, new Color(1f, 1f, 1f, 0.75f), 90f);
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
            Ui.SetBar(levelFill, (player.Experience - from) / (float)(to - from));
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

        /// <param name="detail">How the stars came about.</param>
        public void ShowResult(int stars, string title, string detail, int gold, int experience, Action collected)
        {
            RectTransform card = cards.Open(900, 860);
            Ui.Label(card, title, 64, Ui.Ink, new Vector2(0, 300), 820);
            for (int i = 0; i < 3; i++)
            {
                Image star = Ui.Picture(card, "Star", Icons.Star, i < stars ? Ui.Gold : Props.Hex(0xDDD8CC), i == 1 ? 210 : 170);
                star.rectTransform.anchoredPosition = new Vector2((i - 1) * 215, i == 1 ? 130 : 105);
                StartCoroutine(PopLater(star.transform, 0.15f + i * 0.2f));
            }
            Ui.Label(card, detail, 32, Ui.Soft, new Vector2(0, -45), 840);
            Ui.Label(card, Texts.Get("result.reward", gold, experience), 44, Ui.Leaf, new Vector2(0, -135), 840);
            cards.Button(card, "Button", Texts.Get("button.collect"), -310, Ui.Leaf, collected);
        }

        /// <summary>It did not work out. Trying again is free, and the first thing on offer.</summary>
        public void ShowRetry(string title, string text, Action again)
        {
            RectTransform card = cards.Open(900, 800);
            Ui.Label(card, title, Ui.Title, Ui.Ink, new Vector2(0, 280), 800);
            Ui.Label(card, text, Ui.Body, Ui.Soft, new Vector2(0, 110), 780, TextAnchor.MiddleCenter, 3);
            cards.Button(card, "Retry", Texts.Get("button.retry"), -110, Ui.Leaf, again, 620);
            cards.Button(card, "Leave", Texts.Get("button.city"), -265, Ui.Wood, Leave, 620);
        }

        /// <summary>Says which parts stand, which material is missing, and how to get it.</summary>
        public void ShowMissing(PartRepair repair, PlayerState player, Action gather, Action leave)
        {
            RectTransform card = cards.Open(920, 1080);
            Ui.Label(card, Texts.Get("missing.title"), Ui.Title, Ui.Ink, new Vector2(0, 440), 820);
            for (int i = 0; i < repair.Parts.Count; i++)
            {
                RepairPart part = repair.Parts[i];
                float y = 325 - i * 82;
                Ui.Picture(card, "Mark", part.Repaired ? Icons.Check : Icons.Lock, part.Repaired ? Ui.Leaf : Ui.Soft, 50).rectTransform.anchoredPosition = new Vector2(-190, y);
                Ui.Label(card, Texts.Get("part." + part.Id), 40, part.Repaired ? Ui.Leaf : Ui.Soft, new Vector2(80, y), 420, TextAnchor.MiddleLeft);
            }
            Ui.Label(card, Texts.Get("missing.text"), Ui.Body, Ui.Ink, new Vector2(0, 45), 800, TextAnchor.MiddleCenter, 2);
            RectTransform row = Ui.Box("Missing", card, Vector2.one * 0.5f, new Vector2(0, -95), new Vector2(840, 110));
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childForceExpandWidth = false;
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                int lacking = repair.Missing((MaterialKind)i, player);
                if (lacking > 0) Chip(row, Icons.For((MaterialKind)i), lacking.ToString(), false);
            }
            cards.Button(card, "Supply", Texts.Get("button.supply"), -260, Ui.Leaf, gather, 620);
            cards.Button(card, "Leave", Texts.Get("button.city"), -410, Ui.Wood, leave, 620);
        }

        /// <summary>The before/after card. It owns both pictures and frees them when it closes.</summary>
        public void ShowBeforeAfter(Texture2D before, Texture2D after, Action closed)
        {
            float width = 440f, height = Mathf.Min(760f, width * before.height / before.width);
            RectTransform card = cards.Open(980, height + 460);
            float top = (height + 460) / 2f;
            Ui.Label(card, Texts.Get("restored"), 60, Ui.Ink, new Vector2(0, top - 90), 900);
            for (int i = 0; i < 2; i++)
            {
                RectTransform frame = Ui.Rect("Photo", card, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, Vector2.zero);
                frame.sizeDelta = new Vector2(width, height);
                frame.anchoredPosition = new Vector2(i == 0 ? -230 : 230, top - 200 - height / 2f);
                var photo = frame.gameObject.AddComponent<RawImage>();
                photo.texture = i == 0 ? before : after;
                float shown = height / width * before.width / before.height;
                photo.uvRect = new Rect(0, (1f - shown) / 2f, 1, shown);
                Ui.Label(card, Texts.Get(i == 0 ? "before" : "after"), 34, i == 0 ? Ui.Soft : Ui.Leaf, new Vector2(i == 0 ? -230 : 230, top - 170), width);
            }
            cards.Button(card, "Button", Texts.Get("button.continue"), -top + 110, Ui.Leaf, () =>
            {
                Destroy(before);
                Destroy(after);
                closed();
            });
        }

        private void BuildTop()
        {
            RectTransform bar = Ui.Rect("TopBar", safe, new Vector2(0, 1), Vector2.one, new Vector2(20, -226), new Vector2(-20, -20));
            Ui.Paper(bar);
            var corner = new Vector2(0, 1);
            level = Ui.Label(bar, "", Ui.Body, Ui.Ink, Vector2.zero, 230, TextAnchor.MiddleLeft);
            Anchor(level.rectTransform, corner, new Vector2(155, -54));
            levelFill = Ui.Bar(bar, "Level", corner, new Vector2(415, -54), new Vector2(270, 28));
            Anchor(Ui.Picture(bar, "Coin", Icons.Coin, Color.white, 56).rectTransform, corner, new Vector2(630, -54));
            gold = Ui.Label(bar, "0", 40, Ui.Ink, Vector2.zero, 200, TextAnchor.MiddleLeft);
            Anchor(gold.rectTransform, corner, new Vector2(770, -54));
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                Image icon = Ui.Picture(bar, "Icon", Icons.For((MaterialKind)i), Color.white, 62);
                stockIcons[i] = icon.rectTransform;
                Anchor(icon.rectTransform, Vector2.zero, new Vector2(66 + i * 215, 58));
                stock[i] = Ui.Label(bar, "0", 38, Ui.Ink, Vector2.zero, 140, TextAnchor.MiddleLeft);
                Anchor(stock[i].rectTransform, Vector2.zero, new Vector2(178 + i * 215, 58));
            }
            pause = Ui.IconButton(safe, "Pause", Leave == null ? Icons.Gear : Icons.Pause, Vector2.zero, Vector2.zero, 118, () =>
            {
                if (cards.IsOpen) return;
                if (Leave == null) cards.Settings();
                else cards.Pause(Leave);
            });
            RectTransform goalPanel = Ui.Rect("Goal", safe, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-390, -340), new Vector2(390, -250));
            Ui.Face(goalPanel, Ui.Night).raycastTarget = false;
            goal = Ui.Label(goalPanel, "", Ui.Body, Color.white, Vector2.zero, 740);
            RectTransform toastPanel = Ui.Rect("Toast", safe, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-450, -468), new Vector2(450, -378));
            toastBack = Ui.Face(toastPanel, new Color(0.11f, 0.18f, 0.15f, 0.92f));
            toastBack.raycastTarget = false;
            toast = Ui.Label(toastPanel, "", 34, Props.Hex(0xFFE9BC), Vector2.zero, 860);
            toastBack.gameObject.SetActive(false);
        }

        private void BuildBottom()
        {
            actionLabel = Ui.Button(safe, "Action", "", new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(620, 140), Ui.Leaf, () => onAction?.Invoke());
            action = actionLabel.transform.parent.GetComponent<Button>();
            costRow = Ui.Box("Cost", safe, new Vector2(0.5f, 0), new Vector2(0, 268), new Vector2(980, 108));
            Ui.Paper(costRow);
            var layout = costRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8;
            layout.childForceExpandWidth = false;
            HideAction();
            PlaceForHand();
        }

        /// <summary>Pause sits in the lower corner of the hand that plays, the main button leans towards it.</summary>
        private void PlaceForHand()
        {
            bool left = GameSettings.LeftHand;
            Anchor(pause, new Vector2(left ? 0 : 1, 1), new Vector2(left ? 85 : -85, -300));
            Anchor((RectTransform)action.transform, new Vector2(0.5f, 0), new Vector2(left ? -130 : 130, 120));
        }

        private void Chip(RectTransform parent, Sprite icon, string text, bool enough)
        {
            RectTransform chip = Ui.Rect("Chip", parent, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            var size = chip.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 178;
            size.preferredHeight = 80;
            Image image = Ui.Picture(chip, "Icon", icon, Color.white, 56);
            Anchor(image.rectTransform, new Vector2(0, 0.5f), new Vector2(40, 0));
            Text label = Ui.Label(chip, text, 36, enough ? Ui.Ink : Props.Hex(0xC9472F), Vector2.zero, 100, TextAnchor.MiddleLeft);
            Anchor(label.rectTransform, new Vector2(0, 0.5f), new Vector2(126, 0));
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
