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
        private RectTransform safe, signRoot, cityFill, levelFill, gear;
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
            var corner = new Vector2(0, 1);
            title = Place(Ui.Label(bar, "", Ui.Heading, Ui.Ink, Vector2.zero, 420, TextAnchor.MiddleLeft), corner, new Vector2(255, -58));
            percent = Place(Ui.Label(bar, "", Ui.Body, Ui.Leaf, Vector2.zero, 330, TextAnchor.MiddleRight), corner, new Vector2(690, -58));
            cityFill = Ui.Bar(bar, "City", corner, new Vector2(450, -108), new Vector2(810, 26));
            level = Place(Ui.Label(bar, "", Ui.Small, Ui.Soft, Vector2.zero, 190, TextAnchor.MiddleLeft), corner, new Vector2(140, -160));
            levelFill = Ui.Bar(bar, "Level", corner, new Vector2(370, -160), new Vector2(230, 20));
            Place(Ui.Picture(bar, "Coin", Icons.Coin, Color.white, 50), corner, new Vector2(560, -160));
            gold = Place(Ui.Label(bar, "", Ui.Body, Ui.Ink, Vector2.zero, 230, TextAnchor.MiddleLeft), corner, new Vector2(710, -160));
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

        /// <param name="start">Null when there is nothing to start.</param>
        public void ShowPlace(CitySite site, City city, bool playable, Action start)
        {
            bool open = city.IsOpen(site.Id), done = city.IsRestored(site.Id);
            RectTransform card = cards.Open(920, 800, cards.Close);
            Ui.Label(card, Texts.Get("place." + site.Id), Ui.Title, Ui.Ink, new Vector2(0, 300), 820);
            Image badge = Ui.Picture(card, "Badge", done ? Icons.Check : Icons.For(site.Work), done ? Ui.Leaf : Ui.Wood, 64);
            badge.rectTransform.anchoredPosition = new Vector2(-270, 200);
            Ui.Label(card, Texts.Get(done ? "city.restored" : "work." + site.Work), Ui.Body, done ? Ui.Leaf : Ui.Wood, new Vector2(60, 200), 560, TextAnchor.MiddleLeft);
            Ui.Label(card, Texts.Get($"place.{site.Id}.story"), 38, Ui.Ink, new Vector2(0, 45), 780, TextAnchor.MiddleCenter, 4);
            if (!done && !open)
            {
                string needed = string.Join(", ", site.OpensAfter.Where(b => !city.IsRestored(b)).Select(b => Texts.Get("place." + b)));
                Image shut = Ui.Picture(card, "Lock", Icons.Lock, Ui.Soft, 54);
                shut.rectTransform.anchoredPosition = new Vector2(0, -95);
                Ui.Label(card, Texts.Get("city.locked", needed), Ui.Body, Ui.Soft, new Vector2(0, -170), 800, TextAnchor.MiddleCenter, 2);
            }
            else if (open && !playable) Ui.Label(card, Texts.Get("city.soon"), Ui.Body, Ui.Soft, new Vector2(0, -150), 800);
            if (open && playable) cards.Button(card, "Start", Texts.Get("button.next"), -285f, Ui.Leaf, start);
            else cards.Button(card, "Close", Texts.Get("button.continue"), -285f, Ui.Wood, null);
        }
    }
}
