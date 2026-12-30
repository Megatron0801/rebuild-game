using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The first half minute of the story, played with the game's own city: a dark and silent valley, a
    /// truck, and one warm window. It explains why the work starts at the bakery. Always skippable.
    /// </summary>
    public sealed class OpeningGame : MonoBehaviour
    {
        /// <summary>The name under which the save remembers that the opening was seen.</summary>
        public const string Seen = "opening";
        private static readonly int Picture = Shader.PropertyToID("_MainTex_ST"), Strength = Shader.PropertyToID("_Strength");
        private const float PersonScale = 0.29f, WalkSpeed = 0.42f, WheelRadius = 0.105f;

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private Cast cast = null;
        [SerializeField] private StreetCamera view = null;
        [SerializeField] private Atmosphere night = null;
        [SerializeField] private Transform truck = null;
        [SerializeField] private Transform[] wheels = null;
        [SerializeField] private Light[] headlights = null;
        /// <summary>The lit window. Its picture shows Rosa inside.</summary>
        [SerializeField] private MeshRenderer window = null;
        [SerializeField] private Light windowLight = null;
        [SerializeField] private Vector3 bakery = Vector3.zero;

        private Dialogue dialogue;
        private Figure theo, marta;
        private MaterialPropertyBlock block;
        private bool leaving;
        private float glow, beam;

        /// <summary>The step of the story that is showing, for tests.</summary>
        public int Step { get; private set; }
        public Camera View => view.View;

        private void Awake()
        {
            Flow.Sound.ApplySettings();
            GameSettings.ApplyPicture();
            Ui.Font = art.font;
            Canvas canvas = Ui.Screen(gameObject);
            RectTransform safe = Ui.SafeArea(canvas);
            Bars();
            dialogue = gameObject.AddComponent<Dialogue>();
            dialogue.Initialise(cast, safe, false);
            Ui.Button(safe, "Skip", Texts.Get("button.skip"), Vector2.one, new Vector2(-140, -90), new Vector2(230, 96), Ui.Wood, Leave);
            // A tap anywhere else only shortens the line that is being read.
            Input = gameObject.AddComponent<PointerInput>();
            Input.Pressed += _ => dialogue.Skip();
        }

        public PointerInput Input { get; private set; }

        /// <summary>Dark bands above and below, as in a film.</summary>
        private void Bars()
        {
            for (int i = 0; i < 2; i++)
            {
                RectTransform bar = Ui.Rect("Band", transform, new Vector2(0, i), new Vector2(1, i), new Vector2(0, i == 0 ? 0 : -190), new Vector2(0, i == 0 ? 120 : 0));
                bar.SetAsFirstSibling();
                bar.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0.02f, 0.035f, 0.05f);
            }
        }

        private void Start()
        {
            night.Blend(0f);
            beam = headlights[0].intensity;
            Light(0f);
            truck.position = new Vector3(9.4f, truck.position.y, truck.position.z);
            view.Place(new Vector3(0.6f, 0.4f, -1.2f), 14f);
            StartCoroutine(Play());
        }

        private void Light(float share)
        {
            glow = share;
            window.enabled = share > 0f;
            windowLight.intensity = 5f * share;
        }

        private IEnumerator Play()
        {
            while (Flow.Busy) yield return null;
            // 1. The dark city.
            Step = 1;
            view.FlyTo(new Vector3(2.4f, 0.4f, 0.6f), 10.5f, 8.5f);
            yield return new WaitForSeconds(0.8f);
            yield return dialogue.Say(null, Texts.Get("opening.1"), 3.4f);
            yield return dialogue.Say(null, Texts.Get("opening.2"), 2.8f);

            // 2. The truck.
            Step = 2;
            Vector3 stop = new Vector3(bakery.x - 0.75f, truck.position.y, truck.position.z), from = truck.position;
            Flow.Sound.SetMachine(true);
            view.FlyTo(new Vector3(from.x - 3.2f, 0.4f, from.z - 1f), 5.4f, 1.6f);
            yield return Motion.Run(6f, t =>
            {
                float share = 1f - (1f - t) * (1f - t);
                Vector3 to = Vector3.Lerp(from, stop, share);
                float rolled = Mathf.Abs(to.x - truck.position.x);
                truck.position = to;
                foreach (Transform wheel in wheels) wheel.Rotate(rolled / WheelRadius * Mathf.Rad2Deg, 0f, 0f, Space.Self);
                if (t > 0.27f) view.Place(Vector3.Lerp(new Vector3(from.x - 3.2f, 0.4f, from.z - 1f), new Vector3(bakery.x, 0.55f, bakery.z + 1f), Motion.Smooth((t - 0.27f) / 0.73f)), Mathf.Lerp(5.4f, 4.2f, t));
            });
            Flow.Sound.SetMachine(false);
            Flow.Sound.Impact(Rebuild.Core.MaterialKind.Metal, 0.25f);

            // 3. Theo and Marta get out.
            Step = 3;
            Vector3 door = stop + new Vector3(0.1f, 0f, -0.42f);
            door.y = 0.02f;
            marta = cast.Place("Marta", transform.parent, door, PersonScale);
            theo = cast.Place("Theo", transform.parent, door + Vector3.right * 0.5f, PersonScale);
            Coroutine walk = StartCoroutine(marta.WalkTo(new Vector3(bakery.x - 0.35f, door.y, door.z - 0.28f), WalkSpeed));
            StartCoroutine(theo.WalkTo(new Vector3(bakery.x + 0.3f, door.y, door.z - 0.2f), WalkSpeed));
            view.FlyTo(new Vector3(bakery.x + 0.1f, 0.55f, bakery.z + 1.1f), 3.3f, 1.6f);
            yield return walk;
            marta.Face(View.transform.position);
            marta.Talk(3f);
            yield return dialogue.Say("Marta", Texts.Get("opening.3"), 3.2f);

            // 4. A light goes on.
            Step = 4;
            yield return new WaitForSeconds(0.5f);
            Flow.Sound.Chime();
            Haptics.Light();
            yield return Motion.Run(1.1f, t => Light(Mathf.Clamp01(t) * (0.75f + 0.25f * Mathf.PerlinNoise(t * 14f, 0f))));
            theo.Face(window.transform.position);
            theo.Gesture = Gesture.Point;
            marta.Face(window.transform.position);
            theo.Talk(2.4f);
            yield return dialogue.Say("Theo", Texts.Get("opening.4"), 2.8f);
            theo.Gesture = Gesture.None;
            view.FlyTo(window.transform.position + new Vector3(0.05f, 0.1f, 0f), 1.9f, 1.6f);
            yield return new WaitForSeconds(3f);

            // 5. They begin where the light is.
            Step = 5;
            view.FlyTo(new Vector3(bakery.x + 0.1f, 0.55f, bakery.z + 1.1f), 3.3f, 1.2f);
            yield return new WaitForSeconds(0.7f);
            marta.Face(theo.transform.position);
            theo.Face(marta.transform.position);
            marta.Talk(2.6f);
            yield return dialogue.Say("Marta", Texts.Get("opening.5"), 3f);

            // 6. Dawn.
            Step = 6;
            StartCoroutine(marta.WalkTo(new Vector3(bakery.x - 0.1f, door.y, marta.transform.position.z - 0.3f), WalkSpeed));
            theo.Gesture = Gesture.Cheer;
            view.FlyTo(new Vector3(bakery.x + 0.3f, 0.7f, bakery.z), 5.6f, 4f);
            yield return Motion.Run(4f, t =>
            {
                night.Blend(Motion.Smooth(t));
                foreach (Light lamp in headlights) lamp.intensity = beam * (1f - t);
            });
            Leave();
        }

        private void Update()
        {
            if (glow <= 0f) return;
            windowLight.intensity = 5f * glow * (0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, 1f));
            // Whoever is inside does not stand quite still.
            block ??= new MaterialPropertyBlock();
            block.SetVector(Picture, new Vector4(0.94f, 0.94f, 0.03f + 0.025f * Mathf.Sin(Time.time * 0.8f), 0.02f + 0.008f * Mathf.Sin(Time.time * 1.7f)));
            block.SetFloat(Strength, glow);
            window.SetPropertyBlock(block);
        }

        /// <summary>On to the first mission.</summary>
        public void Leave()
        {
            if (leaving) return;
            leaving = true;
            Flow.Sound.SetMachine(false);
            Progress.Current.MarkSeen(Seen);
            Progress.Current.Save();
            Flow.Site = "bakery";
            Flow.Go(Flow.Street);
        }
    }
}
