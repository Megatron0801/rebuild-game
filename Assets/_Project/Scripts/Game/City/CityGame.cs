using System.Collections;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The city map: look around, choose a ruined place, go to work, and see it rise when the work is done.</summary>
    public sealed class CityGame : MonoBehaviour
    {
        private const string Bakery = "bakery";
        private const float HealRadius = 2.5f, WholeRadius = 30f, NearWidth = 6.5f, FarWidth = 16f, StartWidth = 11f, ShowWidth = 7f;
        /// <summary>A finger that moves less than this share of the screen's width has tapped.</summary>
        private const float TapSlack = 0.025f;
        // Where the middle of the picture may wander.
        private static readonly Vector3 LimitFrom = new Vector3(-6f, 0f, -7f), LimitTo = new Vector3(7f, 0f, 1f);
        /// <summary>Looks past a place into the city, so that the place itself lies near the thumb.</summary>
        private static readonly Vector3 LookAhead = new Vector3(2.6f, 0.6f, -4.5f);

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private StreetCamera cityCamera = null;
        [SerializeField] private Atmosphere atmosphere = null;
        [SerializeField] private CityGround ground = null;
        [SerializeField] private CityPlace[] places = null;

        private Progress progress;
        private Effects effects;
        private Vector3 grabbed;
        private Vector2 pressedAt;
        private bool panning, moved;

        public PointerInput Input { get; private set; }
        public CityHud Hud { get; private set; }
        public Camera View => cityCamera.View;
        public CityPlace[] Places => places;
        /// <summary>True while a finished place rises.</summary>
        public bool Celebrating { get; private set; }

        private City City => progress.City;

        private void Awake()
        {
            progress = Progress.Current;
            Flow.Sound.ApplySettings();
            GameSettings.ApplyPicture();
            effects = new GameObject("Effects").AddComponent<Effects>();
            effects.transform.SetParent(transform, false);
            effects.Initialise(art);
            Hud = new GameObject("Hud").AddComponent<CityHud>();
            Hud.transform.SetParent(transform, false);
            Hud.Initialise(art, places);
            Hud.Cards.SettingsChanged += () => Hud.Refresh(progress);
            Input = gameObject.AddComponent<PointerInput>();
            Input.Pressed += OnPressed;
            Input.Moved += OnMoved;
            Input.Released += OnReleased;
            Input.Cancelled += () => panning = false;
            Input.Pinched += OnPinched;
        }

        private void Start()
        {
            string risen = Flow.JustRestored;
            Flow.JustRestored = null;
            CityPlace fresh = places.FirstOrDefault(p => p.Id == risen && City.IsRestored(p.Id));
            float before = fresh != null ? City.Progress - 1f / places.Length : City.Progress;
            for (int i = 0; i < places.Length; i++)
            {
                bool done = City.IsRestored(places[i].Id) && places[i] != fresh;
                places[i].Show(done);
                ground.Heal(i, places[i].transform.position, before >= 1f ? WholeRadius : done ? HealRadius : 0f);
            }
            atmosphere.Blend(Mood(before));
            Hud.ShowProgress(before);
            Hud.Refresh(progress);
            if (fresh != null)
            {
                cityCamera.Place(Around(fresh), StartWidth);
                StartCoroutine(Celebrate(fresh, before));
                return;
            }
            CityPlace next = places.FirstOrDefault(p => City.IsOpen(p.Id)) ?? places[0];
            cityCamera.Place(Around(next), StartWidth);
            Hud.ShowSigns(City);
        }

        /// <summary>The whole city warms up slowly, and only the last place brings the full light.</summary>
        private static float Mood(float share) => share >= 1f ? 1f : share * 0.75f;

        private static Vector3 Around(CityPlace place) => Limit(place.transform.position + LookAhead);

        private IEnumerator Celebrate(CityPlace place, float before)
        {
            Celebrating = true;
            Hud.HideSigns();
            while (Flow.Busy) yield return null;
            yield return new WaitForSeconds(0.4f);
            cityCamera.FlyTo(place.transform.position + Vector3.up * 0.8f, ShowWidth, 1f);
            yield return new WaitForSeconds(0.9f);
            int index = System.Array.IndexOf(places, place);
            float after = City.Progress;
            yield return place.Restore(effects, Flow.Sound, t =>
            {
                float s = Motion.Smooth(t);
                ground.Heal(index, place.transform.position, HealRadius * s);
                atmosphere.Blend(Mathf.Lerp(Mood(before), Mood(after), s));
                Hud.ShowProgress(Mathf.Lerp(before, after, s));
            });
            Flow.Sound.Fanfare();
            Haptics.Strong();
            effects.Confetti(place.Top, 60);
            if (after >= 1f) yield return Motion.Run(3f, t => ground.Heal(index, place.transform.position, Mathf.Lerp(HealRadius, WholeRadius, t * t)));
            yield return new WaitForSeconds(1.2f);
            CityPlace next = places.FirstOrDefault(p => City.IsOpen(p.Id));
            cityCamera.FlyTo(next != null ? Limit((next.transform.position + place.transform.position) / 2f + LookAhead) : new Vector3(0.5f, 0.5f, -1f), next != null ? StartWidth : FarWidth, 1.2f);
            Hud.ShowSigns(City);
            Hud.Refresh(progress);
            Celebrating = false;
        }

        private void LateUpdate() => Hud.MoveSigns(View);

        // Looking around

        private void OnPressed(Vector2 screen)
        {
            if (Celebrating || Hud.Cards.IsOpen) return;
            panning = true;
            moved = false;
            pressedAt = screen;
            grabbed = cityCamera.OnPlane(screen, 0f);
        }

        private void OnMoved(Vector2 screen)
        {
            if (!panning) return;
            if (!moved && Vector2.Distance(screen, pressedAt) < TapSlack * Screen.width) return;
            moved = true;
            Vector3 step = (grabbed - cityCamera.OnPlane(screen, 0f)) * (GameSettings.CameraSpeed / 10f);
            cityCamera.Place(Limit(cityCamera.Focus + step), cityCamera.Width);
            grabbed = cityCamera.OnPlane(screen, 0f);
        }

        private void OnReleased(Vector2 screen)
        {
            if (!panning) return;
            panning = false;
            if (moved) return;
            CityPlace chosen = Hud.SignAt(screen);
            if (chosen == null && Physics.Raycast(View.ScreenPointToRay(screen), out RaycastHit hit, 60f)) chosen = hit.collider.GetComponentInParent<CityPlace>();
            if (chosen != null) Choose(chosen);
        }

        private void OnPinched(float zoom, float turn)
        {
            if (Celebrating || Hud.Cards.IsOpen) return;
            cityCamera.Place(cityCamera.Focus, Mathf.Clamp(cityCamera.Width / zoom, NearWidth, FarWidth));
        }

        private static Vector3 Limit(Vector3 at) => new Vector3(Mathf.Clamp(at.x, LimitFrom.x, LimitTo.x), at.y, Mathf.Clamp(at.z, LimitFrom.z, LimitTo.z));

        // Going to work

        private void Choose(CityPlace place)
        {
            CitySite site = City.Sites.First(s => s.Id == place.Id);
            Hud.ShowPlace(site, City, site.Id == Bakery, () =>
            {
                Flow.Site = site.Id;
                Flow.Go(Flow.Street);
            });
        }
    }
}
