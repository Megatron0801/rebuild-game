#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rebuild.Core;
using Rebuild.Game;
using Unity.Profiling;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rebuild.PlayTests
{
    /// <summary>Plays the bakery mission from the first drag to the open shop, through the same input path as a finger.</summary>
    public sealed class StreetTests : IPrebuildSetup
    {
        public void Setup() => UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");

        private string folder;
        private StreetGame game;

        [UnitySetUp]
        public IEnumerator Open()
        {
            folder = Path.Combine(Path.GetTempPath(), "rebuild-test-" + Guid.NewGuid());
            Progress.Folder = folder;
            yield return Reload();
        }

        [TearDown]
        public void Close()
        {
            Progress.Folder = null;
            Progress.Forget();
            Flow.Site = null;
            Flow.JustRestored = null;
            Directory.Delete(folder, true);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator WholeMissionRestoresTheBakery()
        {
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(1f);
            foreach (SortContainer container in game.Containers) AssertOnScreen(container.Mouth, container.name);
            foreach (DebrisPiece piece in UnityEngine.Object.FindObjectsByType<DebrisPiece>()) AssertInSight(piece);
            AssertOnScreen(game.Bolt.Mouth, "Bolt");
            yield return Capture("1_start");
            yield return Measure("start");

            MissionSession session = game.Session;
            int total = session.RemainingCount;
            Assert.That(total, Is.EqualTo(10));
            Assert.That(session.Definition.Debris.Count(d => !session.CanLift(d.Id)), Is.GreaterThanOrEqualTo(3), "The order must matter.");
            DebrisDefinition pinned = session.Definition.Debris.First(d => !session.CanLift(d.Id));
            Vector3 home = Piece(pinned.Id).transform.position;

            while (!session.IsComplete)
            {
                DebrisDefinition next = session.Definition.Debris.Last(d => session.CanLift(d.Id));
                int before = session.RemainingCount;
                yield return Drag(Piece(next.Id), game.Containers[(int)next.Kind].Mouth, before == total ? "2_dragging" : null);
                Assert.That(session.RemainingCount, Is.EqualTo(before - 1), $"'{next.Id}' did not reach its container.");
                yield return new WaitForSeconds(0.35f);
                if (before == total) Assert.That(Vector3.Distance(Piece(pinned.Id).transform.position, home), Is.LessThan(0.01f), "A pinned piece moved.");
                if (session.RemainingCount == total / 2) yield return Capture("3_half_cleared");
            }
            Assert.That(session.Waste, Is.Zero);

            yield return Until(() => Find("Button") != null);
            yield return new WaitForSeconds(1f);
            yield return Capture("4_result");
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            yield return new WaitForSeconds(0.8f);
            Tap("Action"); // Recycle
            yield return new WaitForSeconds(1.2f);
            yield return Capture("5_recycling");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            yield return new WaitForSeconds(0.9f);

            Tap("Action"); // Restore
            yield return Until(() => game.Building.Restoration > 0.02f);
            float started = Time.time;
            foreach (float moment in new[] { 0.3f, 0.5f, 0.75f })
            {
                yield return Until(() => game.Building.Restoration >= moment);
                yield return Capture($"6_transition_{moment * 100:0}");
            }
            yield return Until(() => Find("Button") != null);
            Assert.That(Time.time - started, Is.GreaterThan(4f), "The restoration must be seen, not skipped.");
            Assert.That(game.IsRestored, Is.True);
            yield return new WaitForSeconds(0.6f);
            yield return Capture("7_before_after");
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            yield return new WaitForSeconds(1.2f);
            yield return Capture("8_restored");
            yield return Measure("restored");

            yield return Reload();
            Assert.That(game.IsRestored, Is.True, "Progress must survive a restart.");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator LostMaterialLeavesTheBakeryHalfFinished()
        {
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(0.8f);
            MissionSession session = game.Session;
            while (!session.IsComplete)
            {
                DebrisDefinition next = session.Definition.Debris.Last(d => session.CanLift(d.Id));
                yield return Drag(Piece(next.Id), game.Containers[((int)next.Kind + 1) % MaterialKinds.Count].Mouth);
                yield return new WaitForSeconds(0.1f);
            }
            Assert.That(session.Waste, Is.GreaterThan(session.Definition.MaxWaste));
            yield return Until(() => Find("Button") != null);
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Recycle
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Repair, as far as the material reaches
            yield return Until(() => Find("Supply") != null);
            Assert.That(game.IsRestored, Is.False, "Lost material must not be made up.");
            Assert.That(game.Repair.RepairedCount, Is.EqualTo(1));
            Assert.That(game.Building.Restoration, Is.InRange(0.3f, 0.6f));
            yield return new WaitForSeconds(0.9f);
            yield return Capture("9_half_finished");

            // It is still so after a restart, and a short job brings exactly what is missing.
            yield return Reload();
            yield return Until(() => Find("Supply") != null);
            Assert.That(game.Building.Restoration, Is.InRange(0.3f, 0.6f));
            Tap("Supply");
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(1f);
            yield return Capture("10_supply");
            yield return SortAll();
            yield return Until(() => Find("Button") != null);
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Recycle
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Repair the rest
            yield return Until(() => game.IsRestored);
            yield return Until(() => Find("Button") != null);
        }

        /// <summary>The other clearing jobs use the same rules with their own buildings and piles.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator OtherPlacesCanBeClearedAndRebuilt([Values("repair_shop", "corner_house", "market")] string site)
        {
            Progress.Current.City.Load(new[] { "bakery", "water_tower", "corner_house", "repair_shop" }.Where(s => s != site));
            Flow.Site = site;
            yield return Reload(false);
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(0.9f);
            foreach (DebrisPiece piece in UnityEngine.Object.FindObjectsByType<DebrisPiece>()) AssertInSight(piece);
            yield return Capture("place_" + site + "_1");
            yield return SortAll();
            yield return Until(() => Find("Button") != null);
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Recycle
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            Tap("Action"); // Repair
            yield return Until(() => Find("Button") != null);
            Assert.That(game.IsRestored, Is.True);
            Tap("Button");
            yield return Until(() => game.Current == StreetGame.Phase.Yard);
            yield return new WaitForSeconds(1f);
            yield return Capture("place_" + site + "_2");
        }

        /// <summary>A piece must be in the picture and not behind a container, or it could not be grabbed.</summary>
        private void AssertInSight(DebrisPiece piece)
        {
            AssertOnScreen(piece.transform.position, piece.name);
            Vector3 middle = piece.GetComponentInChildren<Collider>().bounds.center;
            Ray ray = game.View.ScreenPointToRay(game.View.WorldToScreenPoint(middle));
            foreach (SortContainer container in game.Containers)
                foreach (MeshRenderer part in container.GetComponentsInChildren<MeshRenderer>())
                    Assert.That(part.bounds.IntersectRay(ray, out float near) && near < Vector3.Distance(ray.origin, middle), Is.False, $"'{piece.name}' hides behind the {container.Kind} container.");
        }
        private IEnumerator SortAll()
        {
            MissionSession session = game.Session;
            while (!session.IsComplete)
            {
                DebrisDefinition next = session.Definition.Debris.Last(d => session.CanLift(d.Id));
                int before = session.RemainingCount;
                yield return Drag(Piece(next.Id), game.Containers[(int)next.Kind].Mouth);
                Assert.That(session.RemainingCount, Is.EqualTo(before - 1), $"'{next.Id}' did not reach its container.");
                yield return new WaitForSeconds(0.1f);
            }
            Assert.That(session.Waste, Is.Zero);
        }

        /// <summary>What the player sees decides: the piece hangs under the finger, and the box under both of them lights up and receives it.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator HighlightedContainerReceivesThePiece()
        {
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(0.8f);
            game.Input.enabled = false;
            MissionSession session = game.Session;
            SortContainer received = null;
            game.Drag.Dropped += (_, container) => received = container;
            var spots = new Dictionary<string, Vector3>
            {
                ["front"] = new Vector3(0f, 0.3f, 0.6f), ["mouth"] = new Vector3(0f, 0.72f, 0f), ["back"] = new Vector3(0f, 0.72f, -0.5f),
                ["left"] = new Vector3(0.62f, 0.72f, 0f), ["right"] = new Vector3(-0.62f, 0.72f, 0f)
            };
            var faults = new List<string>();
            Vector2 street = game.View.WorldToScreenPoint(new Vector3(-1f, 0f, 9.5f));
            // A tap on a piece that is seen right behind a container must not throw it in.
            Vector2 tap = VisiblePoint(Piece(session.Definition.Debris.Last(d => session.CanLift(d.Id)).Id));
            game.Input.Step(true, tap);
            yield return new WaitForSeconds(0.2f);
            game.Input.Step(false, tap);
            Assert.That(received, Is.Null, "A tap sorted the piece.");
            yield return new WaitForSeconds(0.45f);
            int drops = 0;
            foreach (KeyValuePair<string, Vector3> spot in spots)
                foreach (SortContainer container in game.Containers)
                {
                    DebrisPiece piece = Piece(session.Definition.Debris.Last(d => session.CanLift(d.Id)).Id);
                    Vector2 start = VisiblePoint(piece), finger = game.View.WorldToScreenPoint(container.transform.position + spot.Value);
                    for (int i = 0; i <= 8; i++)
                    {
                        game.Input.Step(true, Vector2.Lerp(start, finger, i / 8f));
                        yield return null;
                    }
                    yield return new WaitForSeconds(0.4f);
                    game.Input.Step(true, finger);
                    string at = $"{container.Kind} {spot.Key}";
                    float apart = Vector2.Distance(game.View.WorldToScreenPoint(piece.transform.position), finger) / Screen.width;
                    if (apart > 0.04f) faults.Add($"{at}: the piece hangs {apart * 100f:F0}% of the screen away from the finger");
                    SortContainer lit = game.Drag.Over;
                    if (lit != container) faults.Add($"{at}: {(lit == null ? "nothing" : lit.Kind.ToString())} lights up");
                    received = null;
                    bool drop = session.RemainingCount > 1 && drops < 9;
                    if (drop) drops++;
                    else game.Input.Step(true, street);
                    game.Input.Step(false, drop ? finger : street);
                    if (drop && received != lit) faults.Add($"{at}: {(received == null ? "nothing" : received.Kind.ToString())} received it");
                    yield return new WaitForSeconds(0.45f);
                }
            Assert.That(faults, Is.Empty, string.Join("\n", faults));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PieceLetGoOnTheStreetReturns()
        {
            yield return Until(() => game.Current == StreetGame.Phase.Clearing);
            yield return new WaitForSeconds(0.8f);
            DebrisPiece free = Piece(game.Session.Definition.Debris.Last(d => game.Session.CanLift(d.Id)).Id);
            Vector3 home = free.transform.position;
            Quaternion turn = free.transform.rotation;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                yield return Drag(free, new Vector3(4.5f, 1.5f, 4.5f));
                yield return new WaitForSeconds(0.5f);
                Assert.That(Vector3.Distance(free.transform.position, home), Is.LessThan(0.01f), $"Attempt {attempt}");
                Assert.That(Quaternion.Angle(free.transform.rotation, turn), Is.LessThan(0.5f), $"Attempt {attempt}");
                Assert.That(free.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));
            }
        }

        private void AssertOnScreen(Vector3 point, string name)
        {
            Vector3 at = game.View.WorldToViewportPoint(point);
            Assert.That(at.x, Is.InRange(0.04f, 0.96f), $"{name} is cut off.");
            Assert.That(at.y, Is.InRange(0.1f, 0.85f), $"{name} is behind the interface.");
        }

        private IEnumerator Drag(DebrisPiece piece, Vector3 to, string picture = null)
        {
            // Aim at a spot where this piece is really the first thing under the finger.
            Vector2 start = VisiblePoint(piece), end = game.View.WorldToScreenPoint(to);
            game.Input.enabled = false; // The real mouse must not interfere.
            for (int i = 0; i <= 20; i++)
            {
                game.Input.Step(true, Vector2.Lerp(start, end, i / 20f));
                if (i == 11 && picture != null) yield return Capture(picture);
                yield return new WaitForSeconds(0.02f);
            }
            if (picture != null) Assert.That(Mathf.Abs(game.Bolt.HeadTurn), Is.GreaterThan(25f), "Bolt must watch the piece.");
            game.Input.Step(false, end);
        }

        private Vector2 VisiblePoint(DebrisPiece piece)
        {
            Bounds box = piece.GetComponent<Collider>().bounds;
            Vector2 centre = game.View.WorldToScreenPoint(box.center);
            for (int ring = 0; ring < 12; ring++)
                for (int step = 0; step < 12; step++)
                {
                    Vector2 point = centre + new Vector2(Mathf.Cos(step * Mathf.PI / 6f), Mathf.Sin(step * Mathf.PI / 6f)) * ring * 7f;
                    if (Physics.Raycast(game.View.ScreenPointToRay(point), out RaycastHit hit, 60f) && hit.collider.gameObject == piece.gameObject) return point;
                }
            Assert.Fail($"'{piece.name}' cannot be touched.");
            return default;
        }

        private IEnumerator Reload(bool restart = true)
        {
            if (restart) Progress.Forget();
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/BakeryStreet.unity", new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<StreetGame>();
            Assert.That(game, Is.Not.Null);
        }

        private static DebrisPiece Piece(string id) => UnityEngine.Object.FindObjectsByType<DebrisPiece>().First(p => p.Definition.Id == id);

        private static Button Find(string name) => UnityEngine.Object.FindObjectsByType<Button>().FirstOrDefault(b => b.name == name);

        private static void Tap(string name)
        {
            Button button = Find(name);
            Assert.That(button, Is.Not.Null, $"Button '{name}' is not on screen.");
            Assert.That(button.interactable, Is.True);
            button.onClick.Invoke();
        }

        private static IEnumerator Until(Func<bool> condition)
        {
            float limit = Time.realtimeSinceStartup + 30f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "Waited too long.");
                yield return null;
            }
        }

        /// <summary>Logs what a second of play costs in the editor. Without a window the counters stay empty.</summary>
        private static IEnumerator Measure(string moment)
        {
            if (Application.isBatchMode) yield break;
            Dictionary<string, ProfilerRecorder> recorders = new[] { "Draw Calls Count", "SetPass Calls Count", "Triangles Count" }
                .ToDictionary(name => name, name => ProfilerRecorder.StartNew(ProfilerCategory.Render, name));
            float from = Time.realtimeSinceStartup;
            int frames = 0;
            for (; frames < 60; frames++) yield return null;
            float milliseconds = (Time.realtimeSinceStartup - from) * 1000f / frames;
            Debug.Log($"STREET {moment}, editor only: {milliseconds:F1} ms per frame (capped at 60 fps), " + string.Join(", ", recorders.Select(r => $"{r.Key} {r.Value.LastValue}")));
            foreach (ProfilerRecorder recorder in recorders.Values) recorder.Dispose();
        }

        /// <summary>Saves a picture when REBUILD_SHOTS names a folder.</summary>
        private static IEnumerator Capture(string name)
        {
            string target = Environment.GetEnvironmentVariable("REBUILD_SHOTS");
            if (string.IsNullOrEmpty(target)) yield break;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(target, $"street_{name}.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
#endif
