using System;
using System.Collections;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// What every mission at a ruined place shares: the interface, the way back to the city, and the
    /// ending, in which the reward is paid and the restored building rises.
    /// </summary>
    public abstract class SiteGame : MonoBehaviour
    {
        private static readonly Vector3 Whole = new Vector3(0f, 3.7f, 0.5f);
        private const float WholeWidth = 16f;

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] protected StreetCamera streetCamera = null;

        protected Progress progress;
        protected Hud hud;
        protected Effects effects;
        private RestorableBuilding building;
        private string site;
        private Texture2D before;
        private bool rising;

        public PointerInput Input { get; private set; }
        public Camera View => streetCamera.View;
        public RestorableBuilding Building => building;
        /// <summary>True once the work is done and only the restored building is shown.</summary>
        protected bool Over { get; private set; }

        protected void Prepare(string place, RestorableBuilding ruin)
        {
            (site, building) = (place, ruin);
            progress = Progress.Current;
            Flow.Sound.ApplySettings();
            GameSettings.ApplyPicture();
            effects = Child<Effects>("Effects");
            effects.Initialise(art);
            hud = Child<Hud>("Hud");
            hud.Leave = () => Flow.Go(Flow.City);
            hud.Initialise(art);
            hud.ShowPlayer(progress.Player, true);
            hud.SettingsChanged += Refresh;
            Input = gameObject.AddComponent<PointerInput>();
        }

        protected T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        protected virtual void Start()
        {
            building.Show(0f);
            if (progress.City.IsRestored(site))
            {
                Rest();
                return;
            }
            Begin();
            before = Portrait();
        }

        protected virtual void OnDestroy()
        {
            if (before != null) Destroy(before);
        }

        /// <summary>Sets up the work. Also called to try again, which costs nothing.</summary>
        protected abstract void Begin();

        /// <summary>Writes the mission's own texts and numbers again.</summary>
        protected abstract void Describe();

        /// <summary>Takes away what the work needed, so that the building can rise.</summary>
        protected abstract IEnumerator Clear();

        /// <summary>The same at once, for a place that is already finished.</summary>
        protected abstract void Hide();

        /// <summary>The picture of the ruin for the card at the end.</summary>
        protected virtual Texture2D Portrait() => Photo.Take(View);

        private void Refresh()
        {
            hud.ShowPlayer(progress.Player);
            if (Over) ShowEnd();
            else if (rising) hud.SetGoal(Texts.Get("goal.site.busy", Texts.Get("place." + site)));
            else Describe();
        }

        protected IEnumerator Win(string mission, int stars, string title, string detail, int gold, int experience)
        {
            Flow.Sound.Fanfare();
            Haptics.Strong();
            bool collected = false;
            hud.ShowResult(stars, title, detail, gold, experience, () =>
            {
                // Paid and saved with the tap itself, so that nothing is lost if the game closes now.
                progress.KeepStars(mission, stars);
                progress.Player.AddGold(gold);
                progress.Player.AddExperience(experience);
                progress.City.Restore(site);
                Flow.JustRestored = site;
                progress.Save();
                collected = true;
            });
            while (!collected) yield return null;
            rising = true;
            Refresh();

            streetCamera.FlyTo(Whole, WholeWidth, 1.4f, StreetCamera.StreetAngle);
            yield return Clear();
            yield return building.Restore(1f, effects, Flow.Sound);
            Flow.Sound.Fanfare();
            effects.Confetti(new Vector3(-1f, 5f, 4.5f), 90);
            Haptics.Strong();
            yield return new WaitForSeconds(1.2f);
            Texture2D ruin = before;
            before = null; // The card frees it.
            hud.ShowBeforeAfter(ruin, Photo.Take(View), Rest);
        }

        private void Rest()
        {
            Over = true;
            Hide();
            building.Show(1f);
            streetCamera.transform.rotation = StreetCamera.StreetAngle;
            streetCamera.Place(Whole, WholeWidth);
            ShowEnd();
        }

        private void ShowEnd()
        {
            hud.SetGoal(Texts.Get("goal.site.done", Texts.Get("place." + site)));
            hud.SetAction(Texts.Get("button.city"), true, () => Flow.Go(Flow.City));
        }
    }
}
