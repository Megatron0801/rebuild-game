using System.Collections;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The city map: look around, choose a ruined place, go to work, and see it rise when the work is done.</summary>
    public sealed class CityGame : MonoBehaviour
    {
        private const float WholeRadius = 60f, NearWidth = 5.5f, FarWidth = 16f, StartWidth = 9f, ShowWidth = 6.5f;
        /// <summary>A finger that moves less than this share of the screen's width has tapped.</summary>
        private const float TapSlack = 0.025f;
        // Where the middle of the picture may wander.
        private static readonly Vector3 LimitFrom = new Vector3(-6f, 0f, -7f), LimitTo = new Vector3(7f, 0f, 1f);
        /// <summary>Looks past a place into the city, so that the place itself lies near the thumb.</summary>
        private static readonly Vector3 LookAhead = new Vector3(1.9f, 0.6f, -3.3f);

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private StreetCamera cityCamera = null;
        [SerializeField] private Atmosphere atmosphere = null;
        [SerializeField] private CityGround ground = null;
        [SerializeField] private CityPlace[] places = null;
        [SerializeField] private Cast cast = null;

        private Progress progress;
        private Effects effects;
        private Vector3 grabbed;
        private Vector2 pressedAt;
        private bool panning, moved;
        private CityPeople people;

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
            Hud.Cards.Home = () => Flow.Go(Flow.Menu);
            people = new GameObject("People").AddComponent<CityPeople>();
            people.transform.SetParent(transform, false);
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
                ground.Heal(i, places[i].transform.position, done ? Reach(before) : 0f);
            }
            people.Initialise(cast, places, City, fresh);
            ground.Shine(0f);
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

        /// <summary>How far the green spreads around a finished place. The last place frees all of the land.</summary>
        private static float Reach(float share) => share >= 1f ? WholeRadius : 2.4f + 4f * share * share;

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
                Spread(Mathf.Lerp(before, Mathf.Min(after, 0.99f), s), index, s);
                ground.Shine(Mathf.Sin(t * Mathf.PI));
                atmosphere.Blend(Mathf.Lerp(Mood(before), Mood(after), s));
                Hud.ShowProgress(Mathf.Lerp(before, after, s));
            });
            Flow.Sound.Fanfare();
            Haptics.Strong();
            effects.Confetti(place.Top, 60);
            people.Celebrate(place, places.FirstOrDefault(p => City.IsOpen(p.Id)));
            if (after >= 1f)
            {
                cityCamera.FlyTo(new Vector3(0.5f, 0.5f, -1f), FarWidth, 3f);
                yield return Motion.Run(3.5f, t =>
                {
                    ground.Heal(index, place.transform.position, Mathf.Lerp(Reach(0.99f), WholeRadius, t * t));
                    ground.Shine(1f - t);
                });
            }
            yield return new WaitForSeconds(1.2f);
            CityPlace next = places.FirstOrDefault(p => City.IsOpen(p.Id));
            cityCamera.FlyTo(next != null ? Limit((next.transform.position + place.transform.position) / 2f + LookAhead) : new Vector3(0.5f, 0.5f, -1f), next != null ? StartWidth : FarWidth, 1.2f);
            Hud.ShowSigns(City);
            Hud.Refresh(progress);
            Celebrating = false;
        }

        /// <summary>All finished places reach a little further with every new one.</summary>
        private void Spread(float share, int newest, float grown)
        {
            for (int i = 0; i < places.Length; i++)
                if (City.IsRestored(places[i].Id)) ground.Heal(i, places[i].transform.position, Reach(share) * (i == newest ? grown : 1f));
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

        /// <summary>Small pictures of a place as a ruin and restored. The caller owns them.</summary>
        private (Texture2D before, Texture2D after) Portrait(CityPlace place)
        {
            const int size = 420;
            Vector3 focus = cityCamera.Focus;
            float width = cityCamera.Width, mood = Mood(City.Progress);
            int index = System.Array.IndexOf(places, place);
            bool done = City.IsRestored(place.Id);
            Texture2D Take(bool restored)
            {
                place.Show(restored);
                ground.Heal(index, place.transform.position, restored ? 5f : 0f);
                atmosphere.Blend(restored ? 1f : 0f);
                return Photo.Take(View, size, size, () => cityCamera.Frame(place.Middle, 3.7f));
            }
            Texture2D before = Take(false), after = Take(true);
            place.Show(done);
            for (int i = 0; i < places.Length; i++) ground.Heal(i, places[i].transform.position, City.IsRestored(places[i].Id) ? Reach(City.Progress) : 0f);
            atmosphere.Blend(mood);
            cityCamera.Place(focus, width);
            return (before, after);
        }

        // Going to work

        private void Choose(CityPlace place)
        {
            CitySite site = City.Sites.First(s => s.Id == place.Id);
            (Texture2D before, Texture2D after) = Portrait(place);
            Hud.ShowPlace(site, City, before, after, Flow.SceneFor(site.Work) != null, () =>
            {
                Flow.Site = site.Id;
                Flow.Go(Flow.SceneFor(site.Work));
            });
        }
    }
}
