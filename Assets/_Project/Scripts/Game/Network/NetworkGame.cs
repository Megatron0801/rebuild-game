using System;
using System.Collections;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>The flow of a water or power mission: turn the tiles until every house is reached, then see the place restored.</summary>
    public sealed class NetworkGame : SiteGame
    {
        [Serializable]
        public struct Job
        {
            public string site;
            public bool water;
            public int seed, width, height, targets, rusted, gold, experience;
            public RestorableBuilding building;

            public NetworkPuzzle Puzzle() => NetworkPuzzle.Generate(seed, width, height, targets, rusted);
        }

        /// <summary>Steep and straight, so that every tile is seen well; the building stands behind.</summary>
        public static readonly Quaternion BoardAngle = Quaternion.Euler(56f, 180f, 0f);
        private const float ViewWidth = 11.2f, Front = 6.2f;

        [SerializeField] private NetworkModels models = null;
        [SerializeField] private NetworkBoard board = null;
        [SerializeField] private Job[] jobs = null;

        private Job job;
        private bool playing, taught;

        public NetworkPuzzle Puzzle { get; private set; }
        public NetworkBoard Board => board;
        public bool Playing => playing;

        private void Awake()
        {
            job = Array.Find(jobs, j => j.site == Flow.Site);
            if (job.building == null) job = jobs[0];
            foreach (Job other in jobs) other.building.gameObject.SetActive(other.building == job.building);
            Prepare(job.site, job.building);
            Input.Pressed += Touch;
            board.Arrived += at =>
            {
                Flow.Sound.Chime();
                Haptics.Light();
                effects.Dust(at, Props.Hex(job.water ? 0x7CC8EA : 0xFFD56A), 8, 1.4f);
            };
        }

        protected override void Begin()
        {
            Puzzle = job.Puzzle();
            board.Build(Puzzle, models, job.water);
            streetCamera.transform.rotation = BoardAngle;
            // In front of the building, with its lower edge near the thumb.
            float far = Front + board.Depth;
            board.transform.position = new Vector3(0f, board.transform.position.y, Front + board.Depth / 2f);
            streetCamera.Place(new Vector3(0f, 0f, far - 10f), ViewWidth);
            Describe();
            playing = true;
            hud.Toast(Texts.Get(job.water ? "hint.water" : "hint.power"));
        }

        protected override Texture2D Portrait()
        {
            // From the street, like the picture it is compared with.
            Vector3 focus = streetCamera.Focus;
            float width = streetCamera.Width;
            board.gameObject.SetActive(false);
            streetCamera.transform.rotation = StreetCamera.StreetAngle;
            streetCamera.Place(new Vector3(0f, 3.7f, 0.5f), 16f);
            Texture2D picture = Photo.Take(View);
            streetCamera.transform.rotation = BoardAngle;
            streetCamera.Place(focus, width);
            board.gameObject.SetActive(true);
            return picture;
        }

        protected override void Describe() => hud.SetGoal(Texts.Get(job.water ? "goal.water" : "goal.power", Puzzle.Turns));

        private void Touch(Vector2 screen)
        {
            if (!playing || hud.OverlayOpen) return;
            (int x, int y)? chosen = board.TileAt(streetCamera.OnPlane(screen, board.transform.position.y + 0.3f));
            if (!chosen.HasValue) return;
            (int x, int y) = chosen.Value;
            if (Puzzle.IsLocked(x, y))
            {
                Flow.Sound.Wrong();
                if (!taught) hud.Toast(Texts.Get("hint.rusted"));
                taught = true;
                StartCoroutine(board.Rattle(x, y));
                return;
            }
            if (!Puzzle.Turn(x, y)) return;
            Flow.Sound.Impact(MaterialKind.Metal, 0.45f);
            Haptics.Light();
            StartCoroutine(board.Turn(x, y));
            Describe();
            if (Puzzle.IsSolved) StartCoroutine(Finish());
        }

        private IEnumerator Finish()
        {
            playing = false;
            yield return null;
            while (board.Running) yield return null;
            yield return new WaitForSeconds(0.8f);
            yield return Win("network_" + job.site, Puzzle.Stars, Texts.Get(job.water ? "network.water" : "network.power"), Texts.Get("network.stars", Puzzle.Turns, Puzzle.BestTurns), job.gold, job.experience);
        }

        protected override IEnumerator Clear()
        {
            Vector3 from = board.transform.position;
            yield return Motion.Run(1f, t => board.transform.position = from + new Vector3(0f, -4f, 3f) * (t * t));
            Hide();
        }

        protected override void Hide() => board.gameObject.SetActive(false);
    }
}
