using UnityEngine;
using UnityEngine.UI;

namespace Rebuild.Game
{
    /// <summary>The main menu in front of the bakery at dusk.</summary>
    public sealed class MenuGame : MonoBehaviour
    {
        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private StreetCamera view = null;
        [SerializeField] private Atmosphere dusk = null;
        [SerializeField] private Light[] lamps = null;

        private Canvas canvas;
        private RectTransform page;
        private Vector3 focus;
        private float width;

        public Cards Cards { get; private set; }

        private void Awake()
        {
            Flow.Sound.ApplySettings();
            GameSettings.ApplyPicture();
            dusk.Blend(0f);
            Ui.Font = art.font;
            canvas = Ui.Screen(gameObject);
            Cards = gameObject.AddComponent<Cards>();
            Cards.SettingsChanged += Draw;
            Draw();
        }

        private void Start() => (focus, width) = (view.Focus, view.Width);

        private void Draw()
        {
            if (page != null) Destroy(page.gameObject);
            page = Ui.Fill("Page", canvas.transform);
            page.SetAsFirstSibling();
            RectTransform safe = Ui.SafeArea(canvas);
            safe.SetParent(page, false);

            Text title = Ui.Label(safe, "RE:BUILD", 170, Ui.Cream, Vector2.zero, 980);
            Put(title.rectTransform, 1f, -250f);
            Shade(title, 7f);
            Text line = Ui.Label(safe, Texts.Get("menu.line"), Ui.Heading - 4, Props.Hex(0xFFDFA6), Vector2.zero, 940);
            Put(line.rectTransform, 1f, -385f);
            Shade(line, 3f);

            bool saved = Progress.Exists;
            float y = saved ? 500f : 350f;
            void Add(string name, string text, Color colour, System.Action tapped, float x = 0f, float across = 640f)
            {
                Ui.Button(safe, name, text, new Vector2(0.5f, 0f), new Vector2(x, y), new Vector2(across, 132f), colour, () =>
                {
                    if (!Cards.IsOpen && !Flow.Busy) tapped();
                });
                if (x >= 0f) y -= 152f; // The left one of a pair leaves the line to its neighbour.
            }
            if (saved) Add("Continue", Texts.Get("button.continue"), Ui.Leaf, Resume);
            Add("New", Texts.Get("menu.new"), saved ? Ui.Wood : Ui.Leaf, () =>
            {
                if (saved) AskNew();
                else Begin();
            });
            Add("Settings", Texts.Get("settings"), Ui.Wood, () => Cards.Settings(), -165f, 310f);
            Add("Credits", Texts.Get("menu.credits"), Ui.Wood, Credits, 165f, 310f);
        }

        private static void Put(RectTransform rect, float edge, float y)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, edge);
            rect.anchoredPosition = new Vector2(0f, y);
        }

        private static void Shade(Text text, float depth)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.08f, 0.1f, 0.14f, 0.75f);
            shadow.effectDistance = new Vector2(0f, -depth);
        }

        private static void Resume() => Flow.Go(Progress.Current.Seen(OpeningGame.Seen) || Progress.Current.City.Progress > 0f ? Flow.City : Flow.Opening);

        private static void Begin() => Flow.Go(Flow.Opening);

        private void AskNew()
        {
            RectTransform card = Cards.Open(900, 800, Cards.Close);
            Ui.Label(card, Texts.Get("menu.new"), Ui.Title, Ui.Ink, new Vector2(0, 280), 800);
            Ui.Label(card, Texts.Get("menu.new.text"), Ui.Body, Ui.Soft, new Vector2(0, 110), 780, TextAnchor.MiddleCenter, 3);
            Cards.Button(card, "Keep", Texts.Get("menu.keep"), -110, Ui.Leaf, null, 620);
            Cards.Button(card, "Replace", Texts.Get("menu.replace"), -265, Ui.Alert, () =>
            {
                Progress.StartNew();
                Begin();
            }, 620);
        }

        private void Credits()
        {
            RectTransform card = Cards.Open(900, 900, Cards.Close);
            Ui.Label(card, Texts.Get("menu.credits"), Ui.Title, Ui.Ink, new Vector2(0, 340), 800);
            Ui.Label(card, Texts.Get("menu.credits.text"), Ui.Body, Ui.Ink, new Vector2(0, 60), 780, TextAnchor.MiddleCenter, 7);
            Ui.Label(card, Texts.Get("menu.version", Application.version), Ui.Small, Ui.Soft, new Vector2(0, -210), 780);
            Cards.Button(card, "Close", Texts.Get("button.continue"), -330, Ui.Leaf, null);
        }

        private void Update()
        {
            for (int i = 0; i < lamps.Length; i++) lamps[i].intensity = 9f * (0.9f + 0.1f * Mathf.PerlinNoise(Time.time * 2.5f, i * 9f));
            if (GameSettings.ReducedMotion || width <= 0f) return;
            view.Place(focus + view.transform.right * (0.35f * Mathf.Sin(Time.time * 0.14f)), width * (1f + 0.02f * Mathf.Sin(Time.time * 0.1f)));
        }
    }
}
