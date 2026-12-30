using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The flow of a demolition: aim, swing, watch it come down, and see the restored building rise in its place.</summary>
    public sealed class DemolitionGame : SiteGame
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
        /// <summary>Where the crane waits, so that it hides nothing while the player aims.</summary>
        private static readonly Vector3 Waiting = new Vector3(3.3f, 0f, 2f), WaitingBall = new Vector3(4.9f, 0f, 5.6f);
        private static readonly Vector3 Aim = new Vector3(0f, 2.6f, 1.6f);
        /// <summary>How much wider than the building the picture is: room for the ball on both sides.</summary>
        private const float Margin = 6.4f;

        [SerializeField] private Crane crane = null;
        [SerializeField] private BlockModels models = null;
        [SerializeField] private Transform foot = null;
        [SerializeField] private Job[] jobs = null;

        private Job job;
        private DemolitionPlan plan;
        private BlockWall wall;
        private CraneHud signs;
        private bool fromLeft = true, aiming, taught;
        private int row;
        private float lane;

        public DemolitionSession Session { get; private set; }
        public BlockWall Wall => wall;
        public Crane Crane => crane;
        public int Row => row;
        /// <summary>True while the player may aim and swing.</summary>
        public bool Aiming => aiming;

        private void Awake()
        {
            job = Array.Find(jobs, j => j.site == Flow.Site);
            if (job.building == null) job = jobs[0];
            foreach (Job other in jobs) other.building.gameObject.SetActive(other.building == job.building);
            plan = DemolitionPlans.All.First(p => p.Id == job.plan);
            Prepare(job.site, job.building);
            signs = Child<CraneHud>("Signs");
            signs.Initialise(hud.Safe, View);
            wall = Child<BlockWall>("Wall");
            wall.transform.position = foot.position;
            wall.Initialise(models, effects, Flow.Sound, streetCamera);
            lane = crane.transform.position.z;
            Input.Pressed += AimAt;
            Input.Moved += AimAt;
        }

        protected override void Begin()
        {
            Session = new DemolitionSession(plan);
            wall.Build(Session);
            signs.ShowKeepers(KeepSpots());
            row = plan.Height / 2;
            fromLeft = true;
            crane.transform.position = Lane + Waiting;
            crane.Hold(Idle(), WaitingBall.x);
            streetCamera.Place(Aim, wall.Width + Margin);
            Describe();
            aiming = true;
            hud.Toast(Texts.Get("hint.crane"));
        }

        private List<Vector3> KeepSpots()
        {
            var spots = new List<Vector3>();
            for (int x = 0; x < plan.Width; x++)
                for (int y = 0; y < plan.Height; y++)
                    if (Session[x, y] == BlockKind.Protected) spots.Add(wall.At(x, y) + Vector3.forward * 0.15f);
            return spots;
        }

        // The left of the screen lies on the positive side.
        private float Side => fromLeft ? 1f : -1f;
        private float Edge => Side * (wall.Width / 2f + crane.BallRadius + Clearance);
        private float Head => Edge + Side * HeadRoom;
        private Vector3 Parked() => new Vector3(Edge, wall.At(0, row).y, wall.transform.position.z - BlockWall.StrikeDepth);
        private Vector3 Idle() => new Vector3(WaitingBall.x, wall.At(0, row).y, WaitingBall.z);
        private Vector3 Lane => new Vector3(0f, crane.transform.position.y, lane);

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
                Vector3 to = Idle();
                if (!GameSettings.ReducedMotion) to.x += 0.1f * Mathf.Sin(Time.time * 1.7f);
                crane.Hold(Vector3.Lerp(crane.Ball, to, 1f - Mathf.Exp(-12f * Time.deltaTime)), WaitingBall.x);
            }
            if (aiming && !hud.OverlayOpen) signs.MarkRow(wall.At(0, row) + new Vector3(0.8f, 0f, 0.1f), wall.At(plan.Width - 1, row) + new Vector3(-0.8f, 0f, 0.1f));
            else signs.MarkRow(null);
        }

        protected override void Describe()
        {
            hud.SetGoal(Texts.Get("goal.demolish", Session.Remaining));
            if (Session.IsComplete) return;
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
            fromLeft = left;
            yield return crane.DriveTo(Lane + Vector3.right * (Side * CraneX), Parked(), Head);
            crane.Hold(Parked(), Head);
            Vector3 surface = wall.At(column, row) + Vector3.right * (Side * BlockWall.BlockWidth / 2f) + Vector3.back * BlockWall.StrikeDepth;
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
            else
            {
                yield return crane.DriveTo(Lane + Waiting, Idle(), WaitingBall.x);
                aiming = true;
            }
        }

        private void Fail(string reason)
        {
            Flow.Sound.Wrong();
            hud.ShowRetry(Texts.Get("demolition." + reason), Texts.Get($"demolition.{reason}.text"), Begin);
        }

        private IEnumerator Finish()
        {
            yield return new WaitForSeconds(0.4f);
            signs.Hide();
            yield return Win(plan.Id, Session.Stars(job.best), Texts.Get("demolition.done"), Texts.Get("demolition.stars", Session.SwingsUsed, plan.Swings, job.best), job.gold, job.experience);
        }

        protected override IEnumerator Clear()
        {
            StartCoroutine(Motion.Run(1.6f, t => crane.transform.position += Vector3.right * (Side * 14f * t * Time.deltaTime)));
            yield return wall.Clear();
            crane.gameObject.SetActive(false);
        }

        protected override void Hide()
        {
            crane.gameObject.SetActive(false);
            signs.Hide();
        }
    }
}
