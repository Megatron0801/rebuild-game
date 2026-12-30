using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Starts the game and moves it between clearing, recycling and repairing.</summary>
    public sealed class GameDirector : MonoBehaviour
    {
        public enum Phase { Clearing, Yard, Busy }

        private const float LiftHeight = 1.5f;

        [SerializeField] private ArtLibrary art = null;
        [SerializeField] private Light sun = null;
        [SerializeField] private Camera mainCamera = null;

        private readonly PlayerState player = new PlayerState();
        private readonly Dictionary<string, DebrisPiece> pieces = new Dictionary<string, DebrisPiece>();
        private readonly List<SortContainer> containers = new List<SortContainer>();
        private readonly Dictionary<string, int> bestStars = new Dictionary<string, int>();
        private Building house;
        private Recycler recycler;
        private List<MissionLayout> missions;
        private MissionSession session;
        private SaveStore store;

        private Props props;
        private Sound sound;
        private Effects effects;
        private Neighborhood neighborhood;
        private HouseView houseView;
        private RecyclerView recyclerView;
        private IsoCamera isoCamera;
        private Hud hud;
        private Transform debrisRoot;

        private DebrisPiece dragged;
        private Vector2 lastPointer;
        private bool panning, taught;

        /// <summary>Tests point this at a temporary folder, so they never touch real progress.</summary>
        public static string SaveFolder { get; set; }

        public PointerInput Input { get; private set; }
        public Phase Current { get; private set; } = Phase.Busy;
        public MissionSession Session => session;
        public Building House => house;
        public Camera View => mainCamera;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            GameSettings.LoadLanguage();
            store = new SaveStore(SaveFolder ?? Application.persistentDataPath);
            house = GameContent.CreateHouse();
            missions = GameContent.CreateMissions();
            recycler = new Recycler(player, GameContent.RecycleSecondsPerUnit);
            recycler.UnitProduced += OnUnitProduced;
            LoadProgress();

            props = new Props(art);
            sound = Child<Sound>("Sound");
            sound.Initialise();
            effects = Child<Effects>("Effects");
            effects.Initialise(art);
            neighborhood = Child<Neighborhood>("Neighborhood");
            neighborhood.Initialise(props, sun, mainCamera);
            neighborhood.SetLife(LifeFor(house.Stage));
            houseView = HouseView.Create(props, transform, Neighborhood.HousePosition);
            houseView.Show(house.Stage);
            recyclerView = RecyclerView.Create(props, effects, transform, Neighborhood.RecyclerPosition);
            for (int i = 0; i < MaterialKinds.Count; i++)
                containers.Add(SortContainer.Create(props, transform, (MaterialKind)i, new Vector3(-2.7f + i * 1.8f, 0, -3.7f)));
            isoCamera = mainCamera.gameObject.AddComponent<IsoCamera>();
            isoCamera.Initialise(mainCamera);
            isoCamera.Place(WorkFocus, isoCamera.SizeForWidth(FrameWidth));
            hud = Child<Hud>("Hud");
            hud.Initialise(art);
            hud.SettingsChanged += OnSettingsChanged;
            hud.ShowPlayer(player, true);
            Input = gameObject.AddComponent<PointerInput>();
            Input.Pressed += OnPressed;
            Input.Moved += OnMoved;
            Input.Released += OnReleased;
            Input.Cancelled += OnCancelled;
            Input.Pinched += (zoom, turn) => { if (Current != Phase.Busy) isoCamera.ZoomAndTurn(zoom, turn); };
        }

        private void Start()
        {
            // A returning player who holds material or can already pay lands in the yard, not in a mission.
            if (HasScrap() || house.IsMaxed || player.CanAfford(house.NextCost)) EnterYard();
            else StartMission();
        }

        // Both keep the house, the recycler and all four containers inside the frame of a narrow phone.
        private const float FrameWidth = 10f;
        private static Vector3 WorkFocus => new Vector3(0.55f, 0f, -0.05f);
        private static Vector3 YardFocus => new Vector3(1.4f, 0f, 1.87f);

        private static float LifeFor(BuildingStage stage) => (int)stage / 3f;

        private T Child<T>(string name) where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(transform, false);
            return child.AddComponent<T>();
        }

        // Clearing

        private void StartMission()
        {
            // The mission follows the house, so a player short of material can always earn more.
            MissionLayout layout = missions[Mathf.Min((int)house.Stage, missions.Count - 1)];
            session = new MissionSession(layout.Definition);
            taught = bestStars.Count > 0;
            pieces.Clear();
            debrisRoot = new GameObject("Debris").transform;
            debrisRoot.SetParent(transform, false);
            foreach (DebrisPlacement placement in layout.Pieces)
                pieces.Add(placement.Definition.Id, DebrisPiece.Create(props, sound, debrisRoot, placement));
            hud.HideAction();
            isoCamera.FlyTo(WorkFocus, isoCamera.SizeForWidth(FrameWidth), 0.6f);
            Current = Phase.Clearing;
            RefreshGoal();
            if (!taught) hud.Toast(Texts.Get("hint.drag"));
        }

        private void OnPressed(Vector2 screen)
        {
            lastPointer = screen;
            panning = false;
            if (Current == Phase.Busy) return;
            if (Current == Phase.Clearing &&
                Physics.Raycast(mainCamera.ScreenPointToRay(screen), out RaycastHit hit, 100f) &&
                hit.collider.TryGetComponent(out DebrisPiece piece))
            {
                if (session.CanLift(piece.Definition.Id))
                {
                    dragged = piece;
                    piece.Grab(isoCamera.OnPlane(screen, LiftHeight));
                    sound.Pick();
                    Haptics.Light();
                    return;
                }
                piece.Rattle();
                foreach (string above in piece.Definition.RestingUnder)
                    if (pieces.TryGetValue(above, out DebrisPiece blocker)) blocker.Rattle();
                sound.Wrong();
                hud.Toast(Texts.Get("hint.pinned"));
                return;
            }
            panning = true;
        }

        private void OnMoved(Vector2 screen)
        {
            if (dragged != null)
            {
                dragged.MoveTo(isoCamera.OnPlane(screen, LiftHeight));
                SortContainer under = ContainerUnder(screen);
                if (under != null) under.Hovered = true;
            }
            else if (panning && Current != Phase.Busy) isoCamera.Pan(lastPointer, screen);
            lastPointer = screen;
        }

        private void OnReleased(Vector2 screen)
        {
            panning = false;
            if (dragged == null) return;
            DebrisPiece piece = dragged;
            dragged = null;
            SortContainer container = ContainerUnder(screen);
            if (container == null) piece.ReturnHome();
            else StartCoroutine(Sort(piece, container));
        }

        private void OnCancelled()
        {
            panning = false;
            if (dragged != null) dragged.ReturnHome();
            dragged = null;
        }

        /// <summary>Accepts both where the finger points and where the lifted piece appears to be.</summary>
        private SortContainer ContainerUnder(Vector2 screen)
        {
            Vector3 low = isoCamera.OnPlane(screen, 0.5f), high = isoCamera.OnPlane(screen, LiftHeight);
            SortContainer best = containers.FirstOrDefault(c => c.Catches(low));
            return best != null ? best : containers.FirstOrDefault(c => c.Catches(high));
        }

        private IEnumerator Sort(DebrisPiece piece, SortContainer container)
        {
            DebrisDefinition debris = piece.Definition;
            SortOutcome outcome = session.Sort(debris.Id, container.Kind);
            pieces.Remove(debris.Id);
            taught = true;
            hud.HideFinger();
            bool finished = session.IsComplete;
            if (finished) Current = Phase.Busy;
            RefreshGoal();
            // Run here, because the piece stops its own coroutines.
            yield return piece.DropInto(container.Mouth);
            container.Bounce();
            sound.Impact(debris.Kind, 0.9f);
            effects.Dust(container.Mouth, Props.ColorOf(debris.Kind), 12);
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
            hud.ShowResult(session, CollectRewards);
        }

        private void CollectRewards()
        {
            if (!session.TryClaimRewards(player)) return;
            string id = session.Definition.Id;
            bestStars.TryGetValue(id, out int best);
            bestStars[id] = Mathf.Max(best, session.Stars);
            Destroy(debrisRoot.gameObject);
            session = null;
            SaveProgress();
            hud.ShowPlayer(player);
            EnterYard();
        }

        // Yard: recycling and repairing

        private void EnterYard()
        {
            Current = Phase.Yard;
            hud.ShowPlayer(player);
            if (HasScrap())
            {
                isoCamera.FlyTo(new Vector3(2.6f, 0, 1.2f), isoCamera.SizeForWidth(8.5f), 0.7f);
                hud.SetGoal(Texts.Get("goal.recycle"));
                hud.SetAction(Texts.Get("button.recycle"), true, StartRecycling);
                return;
            }
            isoCamera.FlyTo(YardFocus, isoCamera.SizeForWidth(FrameWidth), 0.7f);
            if (house.IsMaxed)
            {
                hud.SetGoal(Texts.Get("goal.done"));
                hud.SetAction(Texts.Get("button.next"), true, StartMission);
            }
            else if (player.CanAfford(house.NextCost))
            {
                hud.SetGoal(Texts.Get("goal.repair"));
                hud.SetAction(Texts.Get("button.repair"), true, () => StartCoroutine(Repair()), house.NextCost, player);
            }
            else
            {
                hud.SetGoal(Texts.Get("goal.next"));
                hud.SetAction(Texts.Get("button.next"), true, StartMission, house.NextCost, player);
            }
        }

        private bool HasScrap()
        {
            for (int i = 0; i < MaterialKinds.Count; i++)
                if (player.Scrap[(MaterialKind)i] >= Recycler.ScrapPerUnit) return true;
            return false;
        }

        private void StartRecycling()
        {
            if (Current != Phase.Yard) return;
            Current = Phase.Busy;
            hud.HideAction();
            StartCoroutine(RunRecycler());
        }

        private IEnumerator RunRecycler()
        {
            sound.SetMachine(true);
            recyclerView.Running = true;
            for (int i = 0; i < MaterialKinds.Count; i++)
            {
                if (!recycler.TryStart((MaterialKind)i)) continue;
                hud.ShowPlayer(player);
                while (recycler.IsRunning)
                {
                    recycler.Tick(Time.deltaTime);
                    yield return null;
                }
            }
            recyclerView.Running = false;
            sound.SetMachine(false);
            SaveProgress();
            yield return new WaitForSeconds(0.7f);
            EnterYard();
        }

        private void OnUnitProduced(MaterialKind kind)
        {
            recyclerView.Produce(kind);
            sound.Impact(kind, 0.35f);
            Haptics.Light();
            hud.ShowPlayer(player);
        }

        private IEnumerator Repair()
        {
            if (Current != Phase.Yard) yield break;
            Current = Phase.Busy;
            hud.HideAction();
            yield return isoCamera.FlyTo(new Vector3(0, 0, 2.6f), isoCamera.SizeForWidth(9f), 0.6f);
            Texture2D before = Photograph();
            if (!house.TryUpgrade(player))
            {
                Destroy(before);
                EnterYard();
                yield break;
            }
            SaveProgress();
            hud.ShowPlayer(player);
            yield return houseView.Rebuild(house.Stage, effects, sound);
            sound.Fanfare();
            effects.Confetti(Neighborhood.HousePosition + new Vector3(0, 3f, -1.5f), 90);
            Haptics.Strong();
            yield return neighborhood.Grow(LifeFor(house.Stage), 1.4f);
            yield return new WaitForSeconds(0.9f);
            hud.ShowBeforeAfter(before, Photograph(), EnterYard);
        }

        /// <summary>
        /// Taken by the camera itself, so it holds no interface and does not depend on the screen being
        /// drawn: waiting for the end of the frame can hang while the window is in the background.
        /// </summary>
        private Texture2D Photograph()
        {
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 4);
            RenderTexture screen = mainCamera.targetTexture, active = RenderTexture.active;
            mainCamera.targetTexture = target;
            mainCamera.Render();
            RenderTexture.active = target;
            var photo = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            photo.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            photo.Apply(false, true);
            mainCamera.targetTexture = screen;
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            return photo;
        }

        // Shared

        private void Update()
        {
            if (Current != Phase.Clearing) return;
            // Reading the settings should not cost the player a star.
            if (!hud.OverlayOpen) session.Tick(Time.deltaTime);
            if (taught || dragged != null || hud.OverlayOpen)
            {
                hud.HideFinger();
                return;
            }
            DebrisPiece first = pieces.Values.FirstOrDefault(p => session.CanLift(p.Definition.Id));
            if (first == null) return;
            SortContainer match = containers[(int)first.Definition.Kind];
            hud.ShowFinger(mainCamera.WorldToScreenPoint(first.transform.position), mainCamera.WorldToScreenPoint(match.Mouth),
                Mathf.Clamp01(Mathf.Repeat(Time.time * 0.6f, 1.25f)));
        }

        private void RefreshGoal() =>
            hud.SetGoal(Texts.Get("goal.clear", session.Definition.Debris.Count - session.RemainingCount, session.Definition.Debris.Count));

        private void OnSettingsChanged()
        {
            sound.ApplySettings();
            hud.ShowPlayer(player);
            if (Current == Phase.Clearing) RefreshGoal();
            else if (Current == Phase.Yard) EnterYard();
        }

        private void LoadProgress()
        {
            SaveData data = store.Load();
            if (data == null) return;
            data.Restore(player, new[] { house });
            if (data.missions == null) return;
            foreach (MissionSave mission in data.missions) bestStars[mission.id] = mission.bestStars;
        }

        private void SaveProgress() => store.TrySave(SaveData.Capture(player, recycler, new[] { house },
            bestStars.Select(entry => new MissionSave { id = entry.Key, bestStars = entry.Value })));

        private void OnApplicationPause(bool paused)
        {
            if (paused && store != null) SaveProgress();
        }
    }
}
