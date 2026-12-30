using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rebuild.Core;
using Rebuild.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rebuild.PlayTests
{
    /// <summary>Plays the prototype from the first drag to the finished house, through the same input path as a finger.</summary>
    public sealed class PrototypeTests : IPrebuildSetup
    {
        /// <summary>The game is portrait only, so the editor plays it in the shape of a modern phone.</summary>
        public void Setup()
        {
#if UNITY_EDITOR
            UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 2340, "Phone portrait");
#endif
        }

        private string folder;
        private GameDirector game;

        [UnitySetUp]
        public IEnumerator Open()
        {
            folder = Path.Combine(Path.GetTempPath(), "rebuild-test-" + Guid.NewGuid());
            Directory.CreateDirectory(folder);
            GameDirector.SaveFolder = folder;
            yield return Reload();
        }

        [TearDown]
        public void Close()
        {
            GameDirector.SaveFolder = null;
            Directory.Delete(folder, true);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator WholeLoopRestoresTheHouse()
        {
            yield return Capture("01-start");
            foreach (SortContainer container in UnityEngine.Object.FindObjectsByType<SortContainer>())
                foreach (float side in new[] { -0.73f, 0.73f })
                    Assert.That(game.View.WorldToViewportPoint(container.Mouth + Vector3.right * side).x, Is.InRange(0f, 1f), $"{container.name} is cut off.");
            for (int mission = 0; mission < 3; mission++)
            {
                yield return Until(() => game.Current == GameDirector.Phase.Clearing);
                yield return new WaitForSeconds(0.8f);
                yield return Clear(mission);
                yield return Until(() => Find("Button") != null);
                yield return new WaitForSeconds(1.2f);
                yield return Capture($"{mission + 1}2-result");
                Tap("Button");
                yield return Until(() => game.Current == GameDirector.Phase.Yard);
                Tap("Action"); // Recycle
                yield return new WaitForSeconds(1.5f);
                yield return Capture($"{mission + 1}3-recycling");
                yield return Until(() => game.Current == GameDirector.Phase.Yard);
                yield return new WaitForSeconds(0.9f);
                yield return Capture($"{mission + 1}4-yard");
                Tap("Action"); // Repair
                yield return Until(() => Find("Button") != null);
                Assert.That((int)game.House.Stage, Is.EqualTo(mission + 1));
                yield return new WaitForSeconds(0.6f);
                yield return Capture($"{mission + 1}5-before-after");
                Tap("Button");
                yield return Until(() => game.Current == GameDirector.Phase.Yard);
                yield return new WaitForSeconds(0.9f);
                yield return Capture($"{mission + 1}6-restored");
                if (mission < 2) Tap("Action"); // Next mission
            }
            Assert.That(game.House.Stage, Is.EqualTo(BuildingStage.Modernized));

            yield return Reload();
            Assert.That(game.House.Stage, Is.EqualTo(BuildingStage.Modernized), "Progress must survive a restart.");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PieceLetGoElsewhereReturnsAndPinnedPieceStays()
        {
            yield return Until(() => game.Current == GameDirector.Phase.Clearing);
            yield return new WaitForSeconds(0.8f);
            DebrisPiece free = Piece("beam_a"), pinned = Piece("slab_a");
            Vector3 home = free.transform.position, pinnedHome = pinned.transform.position;
            int count = game.Session.RemainingCount;
            // Repeated, because a physics pose that lags behind only shows up now and then.
            for (int attempt = 0; attempt < 10; attempt++)
            {
                yield return Drag(home, new Vector3(3.5f, 1.5f, 4f));
                yield return new WaitForSeconds(0.5f);
                Assert.That(Vector3.Distance(free.transform.position, home), Is.LessThan(0.01f), $"Attempt {attempt}");
            }
            Assert.That(game.Session.CanLift("slab_a"), Is.False);
            Assert.That(Vector3.Distance(pinned.transform.position, pinnedHome), Is.LessThan(0.01f));
            Assert.That(game.Session.RemainingCount, Is.EqualTo(count));
        }

        private IEnumerator Clear(int mission)
        {
            bool pictured = false;
            MissionSession session = game.Session;
            while (!session.IsComplete)
            {
                DebrisDefinition next = session.Definition.Debris.First(d => session.CanLift(d.Id));
                SortContainer container = UnityEngine.Object.FindObjectsByType<SortContainer>().First(c => c.Kind == next.Kind);
                int before = session.RemainingCount;
                yield return Drag(Piece(next.Id).transform.position, container.Mouth, pictured ? null : $"{mission + 1}1-drag");
                pictured = true;
                Assert.That(session.RemainingCount, Is.EqualTo(before - 1), $"'{next.Id}' did not reach its container.");
                yield return new WaitForSeconds(0.2f);
            }
            Assert.That(session.Waste, Is.Zero);
        }

        private IEnumerator Drag(Vector3 from, Vector3 to, string picture = null)
        {
            Vector2 start = game.View.WorldToScreenPoint(from), end = game.View.WorldToScreenPoint(to);
            game.Input.enabled = false; // The real mouse must not interfere.
            for (int i = 0; i <= 20; i++)
            {
                game.Input.Step(true, Vector2.Lerp(start, end, i / 20f));
                if (i == 12 && picture != null) yield return Capture(picture);
                yield return new WaitForSeconds(0.02f);
            }
            game.Input.Step(false, end);
        }

        private IEnumerator Reload()
        {
            yield return SceneManager.LoadSceneAsync("Game");
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<GameDirector>();
            Assert.That(game, Is.Not.Null);
        }

        private static DebrisPiece Piece(string id) =>
            UnityEngine.Object.FindObjectsByType<DebrisPiece>().First(p => p.Definition.Id == id);

        private static Button Find(string name) =>
            UnityEngine.Object.FindObjectsByType<Button>().FirstOrDefault(b => b.name == name);

        private static void Tap(string name)
        {
            Button button = Find(name);
            Assert.That(button, Is.Not.Null, $"Button '{name}' is not on screen.");
            Assert.That(button.interactable, Is.True);
            button.onClick.Invoke();
        }

        private static IEnumerator Until(Func<bool> condition)
        {
            float limit = Time.realtimeSinceStartup + 40f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "Waited too long.");
                yield return null;
            }
        }

        /// <summary>Saves a picture when REBUILD_SHOTS names a folder.</summary>
        private static IEnumerator Capture(string name)
        {
            string target = Environment.GetEnvironmentVariable("REBUILD_SHOTS");
            if (string.IsNullOrEmpty(target)) yield break;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(target, name + ".png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
