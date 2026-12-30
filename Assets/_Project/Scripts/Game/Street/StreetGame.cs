using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// The flow of the first street: clear, recycle, restore. It only decides what comes next;
    /// dragging, debris, building and camera each live in their own component.
    /// </summary>
    public sealed class StreetGame : MonoBehaviour
    {
        public enum Phase { Clearing, Yard, Busy }

        private const string BakeryId = "gv_bakery";
        private const float RecycleSecondsPerUnit = 0.3f;
        // Framings: the focus point and the width in metres that must fit the screen.
        private static readonly Vector3 WorkFocus = new Vector3(1.25f, 1.6f, 1.9f), RecycleFocus = new Vector3(-1.4f, 1.1f, 6.4f), BoltFocus = new Vector3(-2.7f, 0.9f, 6.4f), WideFocus = new Vector3(-0.1f, 3.7f, 0.5f);
        private const float WorkWidth = 8.9f, RecycleWidth = 8.6f, BoltWidth = 6.4f, WideWidth = 16f;
        // Affordable even if every piece went into the wrong bin, so nobody can get stuck.
        private static readonly Cost RepairCost = new Cost(200, wood: 4, metal: 3, glass: 2, concrete: 3);

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private StreetMission mission = null;
        [SerializeField] private StreetCamera streetCamera = null;
        [SerializeField] private RestorableBuilding building = null;
        [SerializeField] private Transform containerRow = null;
        [SerializeField] private Transform boltSpot = null;
        [SerializeField] private StreetProps tools = null;

        private readonly PlayerState player = new PlayerState();
        private readonly List<SortContainer> containers = new List<SortContainer>();
        private int bestStars;
        private bool taught;
        private Building bakery;
        private Recycler recycler;
        private SaveStore store;
        private MissionSession session;

        private Sound sound;
        private Effects effects;
        private Bolt bolt;
        private DebrisField field;
        private DragController drag;
        private Hud hud;

        /// <summary>Tests point this at a temporary folder, so they never touch real progress.</summary>
        public static string SaveFolder { get; set; }

        public PointerInput Input { get; private set; }
        public Phase Current { get; private set; } = Phase.Busy;
        public MissionSession Session => session;
        public RestorableBuilding Building => building;
        public Bolt Bolt => bolt;
        public DragController Drag => drag;
        public IReadOnlyList<SortContainer> Containers => containers;
        public Camera View => streetCamera.View;
        public bool IsRestored => bakery.IsMaxed;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            GameSettings.LoadLanguage();
            // Its own folder: the prototype keeps a different save.
            string folder = SaveFolder ?? System.IO.Path.Combine(Application.persistentDataPath, "street");
            System.IO.Directory.CreateDirectory(folder);
            store = new SaveStore(folder);
            bakery = new Building(BakeryId, new[] { RepairCost });
            recycler = new Recycler(player, RecycleSecondsPerUnit);
            Load();

            sound = Child<Sound>("Sound");
            sound.Initialise();
            effects = Child<Effects>("Effects");
            effects.Initialise(art);
            for (int i = 0; i < MaterialKinds.Count; i++)
                containers.Add(SortContainer.Create(tools.containers[i], mission.library.rim, containerRow, (MaterialKind)i, new Vector3((1.5f - i) * 1.95f, 0f, 0f)));
            bolt = Instantiate(tools.bolt, boltSpot);
            bolt.Initialise(tools, effects);
            recycler.UnitProduced += OnUnitProduced;
            field = Child<DebrisField>("Debris");
            hud = Child<Hud>("Hud");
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
            building.Show(bakery.IsMaxed);
            streetCamera.Place(bakery.IsMaxed ? WideFocus : WorkFocus, bakery.IsMaxed ? WideWidth : WorkWidth);
            if (bakery.IsMaxed || HasScrap() || player.CanAfford(RepairCost)) EnterYard();
            else StartMission();
        }

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        // Clearing

        private void StartMission()
        {
            MissionDefinition definition = mission.Define();
            session = new MissionSession(definition);
            taught = bestStars > 0;
            field.Spawn(mission, definition, sound, building.Ground);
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
            hud.ShowResult(session, CollectRewards);
        }

        private void CollectRewards()
        {
            if (!session.TryClaimRewards(player)) return;
            bestStars = Mathf.Max(bestStars, session.Stars);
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
            containerRow.gameObject.SetActive(!bakery.IsMaxed);
            if (bakery.IsMaxed)
            {
                streetCamera.FlyTo(WideFocus, WideWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.bakery.done"));
                hud.SetAction(Texts.Get("button.replay"), true, Replay);
            }
            else if (HasScrap())
            {
                streetCamera.FlyTo(RecycleFocus, RecycleWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.recycle"));
                hud.SetAction(Texts.Get("button.recycle"), true, () => StartCoroutine(Recycle()));
            }
            else if (player.CanAfford(RepairCost))
            {
                streetCamera.FlyTo(WorkFocus, WorkWidth, 0.7f);
                hud.SetGoal(Texts.Get("goal.bakery.repair"));
                hud.SetAction(Texts.Get("button.repair"), true, () => StartCoroutine(Restore()), RepairCost, player);
            }
            else StartMission();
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
            hud.SetGoal(Texts.Get("goal.bakery.busy"));
            yield return streetCamera.FlyTo(WideFocus, WideWidth - 2.2f, 0.7f);
            Texture2D before = Photo.Take(View);
            if (!bakery.TryUpgrade(player))
            {
                Destroy(before);
                EnterYard();
                yield break;
            }
            Save();
            hud.ShowPlayer(player);
            streetCamera.FlyTo(WideFocus, WideWidth, 5f);
            yield return building.Restore(effects, sound);
            sound.Fanfare();
            bolt.Celebrate();
            effects.Confetti(new Vector3(-1f, 5f, 4.5f), 90);
            Haptics.Strong();
            yield return new WaitForSeconds(1.2f);
            hud.ShowBeforeAfter(before, Photo.Take(View), EnterYard);
        }

        /// <summary>Starts the street again. The bakery is a ruin once more, but gold and level stay.</summary>
        private void Replay()
        {
            if (Current != Phase.Yard) return;
            bakery = new Building(BakeryId, new[] { RepairCost });
            building.Show(false);
            Save();
            StartMission();
        }

        // Shared

        private void OnSettingsChanged()
        {
            sound.ApplySettings();
            hud.ShowPlayer(player);
            if (Current == Phase.Clearing) ShowGoal();
            else if (Current == Phase.Yard) EnterYard();
        }

        private void Load()
        {
            SaveData data = store.Load();
            if (data == null) return;
            data.Restore(player, new[] { bakery });
            bestStars = data.missions?.Find(m => m.id == mission.id)?.bestStars ?? 0;
        }

        private void Save() => store.TrySave(SaveData.Capture(player, recycler, new[] { bakery }, new[] { new MissionSave { id = mission.id, bestStars = bestStars } }));

        private void OnApplicationPause(bool paused)
        {
            if (paused && store != null) Save();
        }
    }
}
