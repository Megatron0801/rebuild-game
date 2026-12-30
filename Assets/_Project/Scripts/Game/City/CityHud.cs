using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>The city's interface: progress on top, a sign above every place, and the card of a chosen place.</summary>
    public sealed class CityHud : MonoBehaviour
    {
        private sealed class Sign
        {
            public CityPlace place;
            public RectTransform body;
            public Image face, icon;
            public bool open;
        }

        private readonly List<Sign> signs = new List<Sign>();
        private Canvas canvas;
        private Cards cards;
        private RectTransform safe, signRoot, cityFill, levelFill, gear, lines;
        private Text title, percent, level, gold, hint;
        private float shown = -1f;

        public Cards Cards => cards;

        public void Initialise(ArtLibrary art, IEnumerable<CityPlace> places)
        {
            Ui.Font = art.font;
            canvas = Ui.Screen(gameObject);
            signRoot = Ui.Fill("Signs", transform);
            safe = Ui.SafeArea(canvas);
            cards = gameObject.AddComponent<Cards>();
            BuildTop();
            foreach (CityPlace place in places)
            {
                RectTransform body = Ui.Box("Sign " + place.Id, signRoot, Vector2.zero, Vector2.zero, Vector2.one * 128f);
                Image face = Ui.Face(body, Color.white, Icons.Pin);
                face.type = Image.Type.Simple;
                face.raycastTarget = false; // The city itself decides what was tapped.
                body.pivot = new Vector2(0.5f, 0f);
                Image icon = Ui.Picture(body, "Icon", null, Color.white, 62f);
                icon.rectTransform.anchoredPosition = new Vector2(0f, 14f);
                signs.Add(new Sign { place = place, body = body, face = face, icon = icon });
            }
        }

        private void BuildTop()
        {
            RectTransform bar = Ui.Rect("TopBar", safe, new Vector2(0, 1), Vector2.one, new Vector2(20, -226), new Vector2(-20, -20));
            Ui.Paper(bar);
            lines = Ui.Fill("Lines", bar);
            var corner = new Vector2(0, 1);
            title = Place(Ui.Label(lines, "", Ui.Heading, Ui.Ink, Vector2.zero, 420, TextAnchor.MiddleLeft), corner, new Vector2(255, -58));
            percent = Place(Ui.Label(lines, "", Ui.Body, Ui.Leaf, Vector2.zero, 330, TextAnchor.MiddleRight), corner, new Vector2(690, -58));
            cityFill = Ui.Bar(lines, "City", corner, new Vector2(450, -108), new Vector2(810, 26));
            level = Place(Ui.Label(lines, "", Ui.Small, Ui.Soft, Vector2.zero, 190, TextAnchor.MiddleLeft), corner, new Vector2(140, -160));
            levelFill = Ui.Bar(lines, "Level", corner, new Vector2(370, -160), new Vector2(230, 20));
            Place(Ui.Picture(lines, "Coin", Icons.Coin, Color.white, 50), corner, new Vector2(560, -160));
            gold = Place(Ui.Label(lines, "", Ui.Body, Ui.Ink, Vector2.zero, 230, TextAnchor.MiddleLeft), corner, new Vector2(710, -160));
            gear = Ui.IconButton(bar, "Settings", Icons.Gear, new Vector2(1, 1), new Vector2(-92, -103), 124, () =>
            {
                if (!cards.IsOpen) cards.Settings();
            });
            RectTransform plate = Ui.Rect("Hint", safe, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-440, 60), new Vector2(440, 156));
            Ui.Face(plate, Ui.Night).raycastTarget = false;
            hint = Ui.Label(plate, "", Ui.Body, Color.white, Vector2.zero, 830);
        }

        private static T Place<T>(T part, Vector2 anchor, Vector2 position) where T : Graphic
        {
            part.rectTransform.anchorMin = part.rectTransform.anchorMax = anchor;
            part.rectTransform.anchoredPosition = position;
            return part;
        }

        /// <summary>Writes all texts again, for example in another language.</summary>
        public void Refresh(Progress progress)
        {
            // The button lies on the side of the hand that holds the phone; the lines make room for it.
            bool left = GameSettings.LeftHand;
            gear.anchorMin = gear.anchorMax = new Vector2(left ? 0f : 1f, 1f);
            gear.anchoredPosition = new Vector2(left ? 92f : -92f, -103f);
            lines.anchoredPosition = new Vector2(left ? 145f : 0f, 0f);
            PlayerState player = progress.Player;
            title.text = Texts.Get("city.name");
            level.text = Texts.Get("level", player.Level);
            int from = PlayerState.ExperienceForLevel(player.Level), to = PlayerState.ExperienceForLevel(player.Level + 1);
            Ui.SetBar(levelFill, (player.Experience - from) / (float)(to - from));
            gold.text = player.Gold.ToString();
            hint.text = Texts.Get(progress.City.Progress >= 1f ? "city.done" : "city.hint");
            if (shown < 0f) shown = progress.City.Progress;
            ShowProgress(shown);
        }

        public void ShowProgress(float share)
        {
            shown = share;
            percent.text = Texts.Get("city.progress", Mathf.RoundToInt(share * 100f));
            Ui.SetBar(cityFill, share);
        }

        public void ShowSigns(City city)
        {
            foreach (Sign sign in signs)
            {
                bool open = city.IsOpen(sign.place.Id), wasOpen = sign.open;
                sign.open = open;
                sign.body.gameObject.SetActive(!city.IsRestored(sign.place.Id));
                sign.face.color = open ? Ui.Leaf : Props.Hex(0x7E837C);
                sign.icon.sprite = open ? Icons.For(city.Sites.First(s => s.Id == sign.place.Id).Work) : Icons.Lock;
                if (open && !wasOpen) StartCoroutine(Motion.Pop(sign.icon.transform, Vector3.one, 0.4f));
            }
        }

        public void HideSigns()
        {
            foreach (Sign sign in signs) sign.body.gameObject.SetActive(false);
        }

        /// <summary>The place whose sign is under the finger, or null.</summary>
        public CityPlace SignAt(Vector2 screen) =>
            signs.Where(s => s.body.gameObject.activeSelf && Vector2.Distance(screen, s.body.TransformPoint(s.body.rect.center)) < 72f * canvas.scaleFactor * s.body.localScale.x)
                .OrderBy(s => Vector2.Distance(screen, s.body.position)).Select(s => s.place).FirstOrDefault();

        public void MoveSigns(Camera view)
        {
            foreach (Sign sign in signs)
            {
                if (!sign.body.gameObject.activeSelf) continue;
                float bob = sign.open && !GameSettings.ReducedMotion ? 0.06f * Mathf.Sin(Time.time * 3f + sign.place.transform.position.x) : 0f;
                sign.body.position = (Vector2)view.WorldToScreenPoint(sign.place.Top + Vector3.up * bob);
                sign.body.localScale = Vector3.one * (sign.open ? 1f : 0.62f);
            }
        }

        /// <param name="before">Pictures of the place; the card frees them when it closes.</param>
        /// <param name="start">What the start button does.</param>
        public void ShowPlace(CitySite site, City city, Texture2D before, Texture2D after, bool playable, Action start)
        {
            bool open = city.IsOpen(site.Id), done = city.IsRestored(site.Id);
            RectTransform card = cards.Open(960, 1180, cards.Close);
            Ui.Label(card, Texts.Get("place." + site.Id), Ui.Title, Ui.Ink, new Vector2(0, 505), 860);
            RectTransform line = Ui.Box("Work", card, Vector2.one * 0.5f, new Vector2(0, 420), new Vector2(800, 70));
            var row = line.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = 18;
            row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childControlWidth = row.childControlHeight = true;
            Image badge = Ui.Picture(line, "Badge", done ? Icons.Check : Icons.For(site.Work), done ? Ui.Leaf : Ui.Wood, 60);
            var badgeSize = badge.gameObject.AddComponent<LayoutElement>();
            badgeSize.preferredWidth = badgeSize.preferredHeight = 60;
            Text kind = Ui.Label(line, Texts.Get(done ? "city.restored" : "work." + site.Work), Ui.Body, done ? Ui.Leaf : Ui.Wood, Vector2.zero, 600);
            kind.resizeTextForBestFit = false; // It takes the width that it needs.

            foreach ((Texture2D photo, string caption, float x) in new[] { (before, "before", -222f), (after, "after", 222f) })
            {
                RectTransform frame = Ui.Box("Photo", card, Vector2.one * 0.5f, new Vector2(x, 170), new Vector2(410, 410));
                Ui.Face(frame, Ui.Wood);
                RectTransform inside = Ui.Rect("Picture", frame, Vector2.zero, Vector2.one, Vector2.one * 9, Vector2.one * -9);
                inside.gameObject.AddComponent<RawImage>().texture = photo;
                inside.gameObject.AddComponent<OwnedTexture>().Texture = photo;
                RectTransform tag = Ui.Box("Tag", frame, new Vector2(0.5f, 0), new Vector2(0, 38), new Vector2(210, 54));
                Ui.Face(tag, new Color(0.11f, 0.18f, 0.15f, 0.8f));
                Ui.Label(tag, Texts.Get(caption), Ui.Small, Color.white, Vector2.zero, 190);
            }
            Ui.Label(card, Texts.Get($"place.{site.Id}.story"), Ui.Body, Ui.Ink, new Vector2(0, -125), 840, TextAnchor.MiddleCenter, 3);

            string note = null;
            if (!done && !open) note = Texts.Get("city.locked", Names(site.OpensAfter.Where(b => !city.IsRestored(b))));
            else if (open && !playable) note = Texts.Get("city.soon");
            else if (open)
            {
                string opens = Names(city.Sites.Where(s => s.OpensAfter.Contains(site.Id)).Select(s => s.Id));
                if (opens.Length > 0) note = Texts.Get("city.unlocks", opens);
            }
            if (note != null)
            {
                Image mark = Ui.Picture(card, "Mark", open ? Icons.Star : Icons.Lock, open ? Ui.Gold : Ui.Soft, 44);
                mark.rectTransform.anchoredPosition = new Vector2(-405, -290);
                Ui.Label(card, note, Ui.Small + 3, Ui.Soft, new Vector2(35, -290), 790, TextAnchor.MiddleLeft, 2);
            }
            if (open && playable) cards.Button(card, "Start", Texts.Get("button.next"), -455f, Ui.Leaf, start);
            else cards.Button(card, "Close", Texts.Get("button.continue"), -455f, Ui.Wood, null);
        }

        private static string Names(IEnumerable<string> places) => string.Join(", ", places.Select(p => Texts.Get("place." + p)));
    }
}
