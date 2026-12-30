using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The flow of a clearing job: clear, recycle, repair part by part. It only decides what comes next;
    /// dragging, debris, building and camera each live in their own component.
    /// </summary>
    public sealed class StreetGame : MonoBehaviour
    {
        public enum Phase { Clearing, Yard, Busy }

        /// <summary>A place that can be worked at in this scene.</summary>
        [System.Serializable]
        public struct Job
        {
            public StreetMission mission;
            public RestorableBuilding building;
            /// <summary>What belongs to this place only, such as its own ground.</summary>
            public GameObject root;
        }

        private const float RecycleSecondsPerUnit = 0.3f;
        // Framings: the focus point and the width in metres that must fit the screen.
        private static readonly Vector3 WorkFocus = new Vector3(1.25f, 1.6f, 1.9f), RecycleFocus = new Vector3(-1.4f, 1.1f, 6.8f), BoltFocus = new Vector3(-2.7f, 0.9f, 6.4f), WideFocus = new Vector3(-0.1f, 3.7f, 0.5f);
        private const float WorkWidth = 8.9f, RecycleWidth = 8.6f, BoltWidth = 6.4f, WideWidth = 16f;

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private Job[] jobs = null;
        [SerializeField] private StreetCamera streetCamera = null;
        [SerializeField] private Transform containerRow = null;
        [SerializeField] private Transform boltSpot = null;
        [SerializeField] private StreetProps tools = null;

        private readonly List<SortContainer> containers = new List<SortContainer>();
        private bool taught;
        private Progress progress;
        private PlayerState player;
        private Recycler recycler;
        private StreetMission mission;
        private RestorableBuilding building;
        private PartRepair repair;
        private MissionSession session;

        private Sound sound;
        private Effects effects;
        private Bolt bolt;
        private DebrisField field;
        private DragController drag;
        private Hud hud;

        public PointerInput Input { get; private set; }
        public Phase Current { get; private set; } = Phase.Busy;
        public MissionSession Session => session;
        public RestorableBuilding Building => building;
        public Bolt Bolt => bolt;
        public DragController Drag => drag;
        public IReadOnlyList<SortContainer> Containers => containers;
        public Camera View => streetCamera.View;
        public bool IsRestored => progress.City.IsRestored(mission.site);
        public PartRepair Repair => repair;

        private void Awake()
        {
            progress = Progress.Current;
            player = progress.Player;
            recycler = new Recycler(player, RecycleSecondsPerUnit);
            Job job = System.Array.Find(jobs, j => j.mission.site == Flow.Site);
            if (job.mission == null) job = jobs[0];
            mission = job.mission;
            building = job.building;
            foreach (Job other in jobs) other.root.SetActive(other.root == job.root);
            repair = mission.Repair();
            repair.Load(progress.Repaired(mission.site));
            sound = Flow.Sound;
            sound.ApplySettings();
            GameSettings.ApplyPicture();
            effects = Child<Effects>("Effects");
            effects.Initialise(art);
            for (int i = 0; i < MaterialKinds.Count; i++)
                containers.Add(SortContainer.Create(tools.containers[i], mission.library.rim, containerRow, (MaterialKind)i, new Vector3((1.5f - i) * 1.95f, 0f, 0f)));
            bolt = Instantiate(tools.bolt, boltSpot);
            bolt.Initialise(tools, effects);
            recycler.UnitProduced += OnUnitProduced;
            field = Child<DebrisField>("Debris");
            hud = Child<Hud>("Hud");
            hud.Leave = () =>
            {
                Save();
                Flow.Go(Flow.City);
            };
            hud.Initialise(art);
            hud.ShowPlayer(player, true);
            hud.SettingsChanged += OnSettingsChanged;
            Input = gameObject.AddComponent<PointerInput>();
            drag = Child<DragController>("Drag");
            drag.Initialise(Input, streetCamera, field, containers, sound, wallZ: 3.6f);
            drag.Dropped += (piece, container) => StartCoroutine(Sort(piece, container));
            drag.Pinned += () => hud.Toast(Texts.Get("hint.pinned"));
        }

        private void Start()
        {
            building.Show(IsRestored ? 1f : Standing);
            streetCamera.Place(IsRestored ? WideFocus : WorkFocus, IsRestored ? WideWidth : WorkWidth);
            if (progress.Stars(mission.id) > 0) EnterYard();
            else StartMission(mission);
        }

        /// <summary>How much of the building the finished parts make up.</summary>
        private float Standing => repair.RepairedCount == 0 ? 0f : mission.parts[repair.RepairedCount - 1].stands;

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        // Clearing

        private void StartMission(StreetMission work)
        {
            MissionDefinition definition = work.Define();
            session = new MissionSession(definition);
            taught = progress.Stars(mission.id) > 0;
            field.Spawn(work, definition, sound, building.Ground);
            field.MarkFree(session);
            drag.Begin(session);
            containerRow.gameObject.SetActive(true);
            hud.HideAction();
            streetCamera.FlyTo(WorkFocus, WorkWidth, 0.6f);
            Current = Phase.Clearing;
            ShowGoal();
            if (!taught) hud.Toast(Texts.Get("hint.drag"));
        }

        private IEnumerator Sort(DebrisPiece piece, SortContainer container)
        {
            DebrisDefinition debris = piece.Definition;
            SortOutcome outcome = session.Sort(debris.Id, container.Kind);
            field.Remove(piece);
            field.MarkFree(session);
            taught = true;
            bool finished = session.IsComplete;
            if (finished)
            {
                Current = Phase.Busy;
                drag.End();
            }
            ShowGoal();
            float weight = Mathf.InverseLerp(1f, 4f, piece.Mass);
            // Run here, because the piece stops its own coroutines.
            yield return piece.DropInto(container.Mouth);
            container.Bounce();
            streetCamera.Shake(weight * 0.09f);
            sound.Impact(debris.Kind, Mathf.Lerp(0.6f, 1f, weight));
            effects.Dust(container.Mouth, Props.ColorOf(debris.Kind), Mathf.RoundToInt(Mathf.Lerp(8, 18, weight)), 1.3f);
            Haptics.Strong();
            if (outcome == SortOutcome.Correct) sound.Chime();
            else
            {
                sound.Wrong();
                hud.Toast(Texts.Get("hint.mixed"));
            }
            if (!finished) yield break;
            yield return new WaitForSeconds(0.6f);
            sound.Fanfare();
            bolt.Celebrate();
            MissionDefinition work = session.Definition;
            hud.ShowResult(session.Stars, Texts.Get("result.title"), Texts.Get("result.stars", Mathf.CeilToInt(session.ElapsedSeconds), (int)work.ParSeconds, session.Waste, work.MaxWaste), work.GoldReward, work.ExperienceReward, CollectRewards);
        }

        private void CollectRewards()
        {
            if (!session.TryClaimRewards(player)) return;
            progress.KeepStars(session.Definition.Id, session.Stars);
            session = null;
            field.Clear();
            Save();
            EnterYard();
        }

        private void Update()
        {
            if (Current != Phase.Clearing) return;
            bolt.Watching = drag.Held != null ? drag.Held.transform : null;
            // Reading the settings should not cost the player a star.
            if (!hud.OverlayOpen) session.Tick(Time.deltaTime);
            DebrisPiece first = taught || drag.Held != null || hud.OverlayOpen ? null : field.FirstFree(session);
            if (first == null)
            {
                hud.HideFinger();
                return;
            }
            SortContainer match = containers[(int)first.Definition.Kind];
            hud.ShowFinger(View.WorldToScreenPoint(first.transform.position), View.WorldToScreenPoint(match.Mouth), Mathf.Clamp01(Mathf.Repeat(Time.time * 0.6f, 1.25f)));
        }

        private void ShowGoal() =>
            hud.SetGoal(Texts.Get("goal.clear", session.Definition.Debris.Count - session.RemainingCount, session.Definition.Debris.Count));

        // Recycling and restoring

        private void EnterYard()
        {
            Current = Phase.Yard;
            hud.ShowPlayer(player);
            containerRow.gameObject.SetActive(!IsRestored);
            if (IsRestored)
            {
                streetCamera.FlyTo(WideFocus, WideWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.site.done", Place));
                hud.SetAction(Texts.Get("button.city"), true, () => Flow.Go(Flow.City));
            }
            else if (HasScrap())
            {
                streetCamera.FlyTo(RecycleFocus, RecycleWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.recycle"));
                hud.SetAction(Texts.Get("button.recycle"), true, () => StartCoroutine(Recycle()));
            }
            else if (player.CanAfford(repair.Next.Cost))
            {
                streetCamera.FlyTo(WorkFocus, WorkWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.site.repair"));
                hud.SetAction(Texts.Get("button.repair"), true, () => StartCoroutine(Restore()), StillNeeded(), player);
            }
            else
            {
                streetCamera.FlyTo(WideFocus, WideWidth, 0.7f);
                hud.HideAction();
                hud.SetGoal(Texts.Get("goal.site.partly", Place));
                hud.ShowMissing(repair, player, () => StartMission(mission.Supply(repair, player, building.Ground)), hud.Leave);
            }
        }

        private string Place => Texts.Get("place." + mission.site);

        private Cost StillNeeded()
        {
            int gold = 0;
            var units = new int[MaterialKinds.Count];
            foreach (RepairPart part in repair.Parts.Where(p => !p.Repaired))
            {
                gold += part.Cost.Gold;
                for (int i = 0; i < units.Length; i++) units[i] += part.Cost[(MaterialKind)i];
            }
            return new Cost(gold, units[0], units[1], units[2], units[3]);
        }

        private bool HasScrap() =>
            Enumerable.Range(0, MaterialKinds.Count).Any(i => player.Scrap[(MaterialKind)i] >= Recycler.ScrapPerUnit);

        private IEnumerator Recycle()
        {
            if (Current != Phase.Yard) yield break;
            Current = Phase.Busy;
            hud.HideAction();
            // All bins first, then slowly closer to him while he works.
            streetCamera.FlyTo(BoltFocus, BoltWidth, 5f);
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                var kind = (MaterialKind)i;
                if (player.Scrap[kind] < Recycler.ScrapPerUnit) continue;
                yield return bolt.Feed(System.Array.Find(mission.library.entries, e => e.kind == kind).prefab, containers[i].Mouth);
                sound.Impact(kind, 0.5f);
                recycler.TryStart(kind);
                sound.SetMachine(true);
                bolt.Working = true;
                while (recycler.IsRunning)
                {
                    recycler.Tick(Time.deltaTime);
                    yield return null;
                }
                bolt.Working = false;
                sound.SetMachine(false);
            }
            bolt.Celebrate();
            Save();
            yield return new WaitForSeconds(1.5f);
            EnterYard();
        }

        private void OnUnitProduced(MaterialKind kind)
        {
            bolt.Produce((int)kind, Props.ColorOf(kind), () => View.ScreenPointToRay(hud.StockPoint(kind)).GetPoint(8f), () =>
            {
                hud.ShowPlayer(player);
                hud.PulseStock(kind);
            });
            sound.Impact(kind, 0.35f);
            Haptics.Light();
        }

        private IEnumerator Restore()
        {
            if (Current != Phase.Yard) yield break;
            Current = Phase.Busy;
            hud.HideAction();
            containerRow.gameObject.SetActive(false);
            hud.SetGoal(Texts.Get("goal.site.busy", Place));
            yield return streetCamera.FlyTo(WideFocus, WideWidth - 2.2f, 0.7f);
            // The picture of the ruin, also when a part already stands.
            building.Show(0f);
            Texture2D before = Photo.Take(View);
            building.Show(Standing);
            streetCamera.FlyTo(WideFocus, WideWidth, 5f);
            // As far as the material reaches, and no further.
            while (repair.TryRepairNext(player))
            {
                progress.KeepRepaired(mission.site, repair.RepairedCount);
                if (repair.IsComplete)
                {
                    progress.City.Restore(mission.site);
                    Flow.JustRestored = mission.site;
                }
                Save();
                hud.ShowPlayer(player);
                yield return building.Restore(Standing, effects, sound);
                sound.Chime();
            }
            if (!repair.IsComplete)
            {
                Destroy(before);
                yield return new WaitForSeconds(0.8f);
                EnterYard();
                yield break;
            }
            sound.Fanfare();
            bolt.Celebrate();
            effects.Confetti(new Vector3(-1f, 5f, 4.5f), 90);
            Haptics.Strong();
            yield return new WaitForSeconds(1.2f);
            hud.ShowBeforeAfter(before, Photo.Take(View), EnterYard);
        }

        // Shared

        private void OnSettingsChanged()
        {
            sound.ApplySettings();
            hud.ShowPlayer(player);
            if (Current == Phase.Clearing) ShowGoal();
            else if (Current == Phase.Yard) EnterYard();
        }

        private void Save() => progress.Save(recycler);

        private void OnApplicationPause(bool paused)
        {
            if (paused && progress != null) Save();
        }
    }
}
