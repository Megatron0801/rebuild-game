using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The flow of a demolition: aim, swing, watch it come down, and see the restored building rise in its place.</summary>
    public sealed class DemolitionGame : MonoBehaviour
    {
        /// <summary>A place whose ruin must come down first.</summary>
        [Serializable]
        public struct Job
        {
            public string site, plan;
            public int gold, experience;
            /// <summary>The fewest swings that do it; worked out when the scene is built.</summary>
            public int best;
            public RestorableBuilding building;
        }

        private const float CraneX = 1.4f, Clearance = 0.55f, HeadRoom = 1.1f;
        private static readonly Vector3 Aim = new Vector3(0f, 2.6f, 1.6f), Whole = new Vector3(0f, 3.7f, 0.5f);
        /// <summary>How much wider than the building the picture is: room for the ball on both sides.</summary>
        private const float Margin = 5.4f, WholeWidth = 16f;

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private StreetCamera streetCamera = null;
        [SerializeField] private Crane crane = null;
        [SerializeField] private BlockModels models = null;
        [SerializeField] private Transform foot = null;
        [SerializeField] private Job[] jobs = null;

        private Progress progress;
        private Job job;
        private DemolitionPlan plan;
        private BlockWall wall;
        private Hud hud;
        private CraneHud signs;
        private Effects effects;
        private Texture2D before;
        private bool fromLeft = true, aiming, taught;
        private int row;

        public DemolitionSession Session { get; private set; }
        public PointerInput Input { get; private set; }
        public BlockWall Wall => wall;
        public Crane Crane => crane;
        public Camera View => streetCamera.View;
        public RestorableBuilding Building => job.building;
        public int Row => row;
        /// <summary>True while the player may aim and swing.</summary>
        public bool Aiming => aiming;

        private void Awake()
        {
            progress = Progress.Current;
            job = Array.Find(jobs, j => j.site == Flow.Site);
            if (job.building == null) job = jobs[0];
            foreach (Job other in jobs) other.building.gameObject.SetActive(other.building == job.building);
            plan = DemolitionPlans.All.First(p => p.Id == job.plan);
            Flow.Sound.ApplySettings();
            GameSettings.ApplyPicture();
            effects = Child<Effects>("Effects");
            effects.Initialise(art);
            hud = Child<Hud>("Hud");
            hud.Leave = () => Flow.Go(Flow.City);
            hud.Initialise(art);
            hud.ShowPlayer(progress.Player, true);
            hud.SettingsChanged += Refresh;
            signs = Child<CraneHud>("Signs");
            signs.Initialise(hud.Safe, View);
            wall = Child<BlockWall>("Wall");
            wall.transform.position = foot.position;
            wall.Initialise(models, effects, Flow.Sound, streetCamera);
            Input = gameObject.AddComponent<PointerInput>();
            Input.Pressed += AimAt;
            Input.Moved += AimAt;
        }

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        private void Start()
        {
            job.building.Show(0f);
            if (progress.City.IsRestored(job.site))
            {
                Rest();
                return;
            }
            Begin();
            streetCamera.Place(Aim, wall.Width + Margin);
            before = Photo.Take(View);
            hud.Toast(Texts.Get("hint.crane"));
        }

        private void OnDestroy()
        {
            if (before != null) Destroy(before);
        }

        /// <summary>A fresh start. Trying again costs nothing.</summary>
        private void Begin()
        {
            Session = new DemolitionSession(plan);
            wall.Build(Session);
            signs.ShowKeepers(KeepSpots());
            row = plan.Height / 2;
            fromLeft = true;
            crane.transform.position = new Vector3(Side * CraneX, crane.transform.position.y, crane.transform.position.z);
            crane.Hold(Parked(), Head);
            Refresh();
            aiming = true;
        }

        private List<Vector3> KeepSpots()
        {
            var spots = new List<Vector3>();
            for (int x = 0; x < plan.Width; x++)
                for (int y = 0; y < plan.Height; y++)
                    if (Session[x, y] == BlockKind.Protected) spots.Add(wall.At(x, y) + Vector3.forward * 0.7f);
            return spots;
        }

        // The left of the screen lies on the positive side.
        private float Side => fromLeft ? 1f : -1f;
        private float Edge => Side * (wall.Width / 2f + crane.BallRadius + Clearance);
        private float Head => Edge + Side * HeadRoom;
        private Vector3 Parked() => new Vector3(Edge, wall.At(0, row).y, wall.transform.position.z);

        // Aiming

        private void AimAt(Vector2 screen)
        {
            if (!aiming || hud.OverlayOpen) return;
            Ray ray = View.ScreenPointToRay(screen);
            float z = wall.transform.position.z;
            float height = ray.GetPoint((z - ray.origin.z) / ray.direction.z).y - wall.transform.position.y;
            int chosen = Mathf.Clamp(Mathf.FloorToInt(height / BlockWall.BlockHeight), 0, plan.Height - 1);
            if (chosen == row) return;
            row = chosen;
            Haptics.Light();
        }

        private void Update()
        {
            if (Session == null) return;
            if (aiming)
            {
                Vector3 to = Parked();
                if (!GameSettings.ReducedMotion) to.x += 0.1f * Mathf.Sin(Time.time * 1.7f);
                crane.Hold(Vector3.Lerp(crane.Ball, to, 1f - Mathf.Exp(-12f * Time.deltaTime)), Head);
            }
            if (aiming && !hud.OverlayOpen) signs.MarkRow(wall.At(0, row) + new Vector3(0.8f, 0f, 0.6f), wall.At(plan.Width - 1, row) + new Vector3(-0.8f, 0f, 0.6f));
            else signs.MarkRow(null);
        }

        private void Refresh()
        {
            hud.ShowPlayer(progress.Player);
            if (Session == null)
            {
                Rest();
                return;
            }
            hud.SetGoal(Texts.Get("goal.demolish", Session.Remaining));
            signs.ShowSwings(plan.Swings - Session.SwingsUsed, plan.Swings);
            signs.Show(() => Strike(true), () => Strike(false));
        }

        // Swinging

        private void Strike(bool left)
        {
            if (!aiming || hud.OverlayOpen) return;
            int step = left ? 1 : -1, x = left ? 0 : plan.Width - 1;
            while (x >= 0 && x < plan.Width && Session[x, row] == BlockKind.Empty) x += step;
            if (x < 0 || x >= plan.Width)
            {
                hud.Toast(Texts.Get("hint.empty"));
                return;
            }
            StartCoroutine(Swing(left, x));
        }

        private IEnumerator Swing(bool left, int column)
        {
            aiming = false;
            if (left != fromLeft)
            {
                fromLeft = left;
                yield return crane.DriveTo(Side * CraneX, Parked(), Head);
            }
            crane.Hold(Parked(), Head);
            Vector3 surface = wall.At(column, row) + Vector3.right * (Side * BlockWall.BlockWidth / 2f);
            Coroutine collapse = null;
            SwingResult result = null;
            yield return crane.Swing(surface + Vector3.right * (Side * crane.BallRadius * 0.8f), () =>
            {
                result = Session.Swing(row, left);
                signs.ShowSwings(plan.Swings - Session.SwingsUsed, plan.Swings);
                hud.SetGoal(Texts.Get("goal.demolish", Session.Remaining));
                signs.ShowKeepers(KeepSpots());
                collapse = StartCoroutine(wall.Show(result, surface, Vector3.left * Side));
            });
            yield return collapse;
            if (result.Cracked && !taught)
            {
                taught = true;
                hud.Toast(Texts.Get("hint.cracked"));
            }
            if (Session.IsComplete) StartCoroutine(Finish());
            else if (Session.Failed) Fail("lost");
            else if (Session.OutOfSwings) Fail("spent");
            else aiming = true;
        }

        private void Fail(string reason)
        {
            Flow.Sound.Wrong();
            hud.ShowRetry(Texts.Get("demolition." + reason), Texts.Get($"demolition.{reason}.text"), Begin);
        }

        private IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.4f);
            Flow.Sound.Fanfare();
            Haptics.Strong();
            signs.Hide();
            int stars = Session.Stars(job.best);
            hud.ShowResult(stars, Texts.Get("demolition.done"), Texts.Get("demolition.stars", Session.SwingsUsed, plan.Swings, job.best), job.gold, job.experience, () =>
            {
                Progress.Current.KeepStars(plan.Id, stars);
                progress.Player.AddGold(job.gold);
                progress.Player.AddExperience(job.experience);
                progress.City.Restore(job.site);
                Flow.JustRestored = job.site;
                progress.Save();
                StartCoroutine(Raise());
            });
        }

        // Rebuilding

        private IEnumerator Raise()
        {
            Session = null;
            hud.ShowPlayer(progress.Player);
            hud.SetGoal(Texts.Get("goal.site.busy", Texts.Get("place." + job.site)));
            streetCamera.FlyTo(Whole, WholeWidth, 1.4f);
            StartCoroutine(Motion.Run(1.6f, t => crane.transform.position += Vector3.right * (Side * 14f * t * Time.deltaTime)));
            yield return wall.Clear();
            crane.gameObject.SetActive(false);
            yield return job.building.Restore(1f, effects, Flow.Sound);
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
            crane.gameObject.SetActive(false);
            job.building.Show(1f);
            streetCamera.Place(Whole, WholeWidth);
            signs.Hide();
            hud.SetGoal(Texts.Get("goal.site.done", Texts.Get("place." + job.site)));
            hud.SetAction(Texts.Get("button.city"), true, () => Flow.Go(Flow.City));
        }
    }
}
