#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    /// <summary>The crane missions, played through the same buttons and gestures a player uses.</summary>
    public sealed class DemolitionTests : IPrebuildSetup
    {
        public void Setup() => UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");

        private string folder;
        private DemolitionGame game;

        [SetUp]
        public void Open()
        {
            folder = Path.Combine(Path.GetTempPath(), "rebuild-test-" + Guid.NewGuid());
            Progress.Folder = folder;
            Progress.Forget();
        }

        [TearDown]
        public void Close()
        {
            Progress.Folder = null;
            Progress.Forget();
            Flow.Site = Flow.JustRestored = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheBuildingComesDownAndTheNewOneRises([Values("apartments", "theatre")] string site)
        {
            MakeOpen(site);
            yield return Enter(site);
            yield return Capture(site + "_1_start");
            List<(int row, bool left)> way = Solution(game.Session.Plan);
            for (int i = 0; i < way.Count; i++)
            {
                yield return Aim(way[i].row);
                DemolitionSession session = game.Session;
                Press(way[i].left ? "Left" : "Right");
                int used = session.SwingsUsed;
                yield return Until(() => session.SwingsUsed > used);
                yield return new WaitForSeconds(0.35f);
                yield return Capture($"{site}_2_swing_{i + 1}");
                yield return Until(() => game.Aiming || Find("Button") != null);
                AssertShown(session);
            }
            Assert.That(game.Session.IsComplete, Is.True);
            yield return new WaitForSeconds(1f);
            yield return Capture(site + "_3_result");
            int gold = Progress.Current.Player.Gold;
            Press("Button");
            Assert.That(Progress.Current.Player.Gold, Is.GreaterThan(gold));
            Assert.That(Progress.Current.City.IsRestored(site), Is.True);
            yield return new WaitForSeconds(3.4f);
            yield return Capture(site + "_4_rising");
            yield return Until(() => Find("Button") != null);
            Assert.That(game.Building.Restoration, Is.EqualTo(1f));
            Press("Button");
            yield return new WaitForSeconds(0.6f);
            yield return Capture(site + "_5_done");
            Assert.That(Flow.JustRestored, Is.EqualTo(site));
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator LosingWhatMustStayOnlyMeansTryingAgain()
        {
            MakeOpen("theatre");
            yield return Enter("theatre");
            yield return Aim(0); // The old stage front stands here on the left.
            Press("Left");
            yield return Until(() => Find("Retry") != null);
            Assert.That(game.Session.Failed, Is.True);
            yield return new WaitForSeconds(0.4f);
            yield return Capture("theatre_6_lost");
            int gold = Progress.Current.Player.Gold;
            Press("Retry");
            yield return null;
            Assert.That(game.Aiming, Is.True);
            Assert.That(game.Session.SwingsUsed, Is.Zero);
            Assert.That(Progress.Current.Player.Gold, Is.EqualTo(gold), "Trying again costs nothing.");
            AssertShown(game.Session);
        }

        [UnityTest, Timeout(90000)]
        public IEnumerator SwingsRunOut()
        {
            MakeOpen("apartments");
            yield return Enter("apartments");
            // Always the top row: the slowest way there is.
            while (Find("Retry") == null)
            {
                DemolitionSession session = game.Session;
                int row = Enumerable.Range(0, session.Plan.Height).Last(y => Enumerable.Range(0, session.Plan.Width).Any(x => session[x, y] != BlockKind.Empty));
                yield return Aim(row);
                int used = session.SwingsUsed;
                Press("Left");
                yield return Until(() => session.SwingsUsed > used);
                yield return Until(() => game.Aiming || Find("Retry") != null);
            }
            Assert.That(game.Session.OutOfSwings, Is.True);
            Assert.That(Progress.Current.City.IsRestored("apartments"), Is.False);
        }

        /// <summary>What stands on the screen must be what stands in the rules.</summary>
        private void AssertShown(DemolitionSession session)
        {
            for (int x = 0; x < session.Plan.Width; x++)
                for (int y = 0; y < session.Plan.Height; y++)
                    Assert.That(game.Wall.Block(x, y) != null, Is.EqualTo(session[x, y] != BlockKind.Empty), $"Block {x} {y}");
        }

        private IEnumerator Aim(int row)
        {
            int width = game.Session.Plan.Width;
            Vector2 at = game.View.WorldToScreenPoint(game.Wall.At(width / 2, row));
            Vector2 start = game.View.WorldToScreenPoint(game.Wall.At(width / 2, game.Row));
            for (int i = 0; i <= 5; i++)
            {
                game.Input.Step(true, Vector2.Lerp(start, at, i / 5f));
                yield return null;
            }
            game.Input.Step(false, at);
            Assert.That(game.Row, Is.EqualTo(row), "The ball must follow the finger.");
            yield return new WaitForSeconds(0.3f);
        }

        private static List<(int, bool)> Solution(DemolitionPlan plan)
        {
            var queue = new Queue<List<(int row, bool left)>>();
            var seen = new HashSet<string>();
            queue.Enqueue(new List<(int, bool)>());
            while (queue.Count > 0)
            {
                List<(int row, bool left)> way = queue.Dequeue();
                for (int row = 0; row < plan.Height; row++)
                    foreach (bool left in new[] { true, false })
                    {
                        var next = new DemolitionSession(plan);
                        foreach ((int r, bool l) in way) next.Swing(r, l);
                        if (!next.Swing(row, left).Hit || next.Failed) continue;
                        var steps = new List<(int, bool)>(way) { (row, left) };
                        if (next.IsComplete) return steps;
                        string key = "";
                        for (int x = 0; x < plan.Width; x++)
                            for (int y = 0; y < plan.Height; y++) key += (int)next[x, y] + (next.IsCracked(x, y) ? "c" : "");
                        if (seen.Add(key)) queue.Enqueue(steps);
                    }
            }
            throw new InvalidOperationException(plan.Id + " cannot be solved.");
        }

        private static void MakeOpen(string site)
        {
            City city = Progress.Current.City;
            for (int round = 0; round < 12 && !city.IsOpen(site); round++)
                foreach (CitySite other in city.Sites)
                    if (other.Id != site && city.IsOpen(other.Id)) city.Restore(other.Id);
            Assert.That(city.IsOpen(site), Is.True);
        }

        private IEnumerator Enter(string site)
        {
            Flow.Site = site;
            yield return SceneManager.LoadSceneAsync(Flow.Demolition);
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<DemolitionGame>();
            game.Input.enabled = false;
            yield return new WaitForSeconds(0.6f);
        }

        private static Button Find(string name) => UnityEngine.Object.FindObjectsByType<Button>().FirstOrDefault(b => b.name == name);
        private static void Press(string name) => Find(name).onClick.Invoke();

        private static IEnumerator Until(Func<bool> condition)
        {
            float limit = Time.realtimeSinceStartup + 30f;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "Waited too long.");
                yield return null;
            }
        }

        private static IEnumerator Capture(string name)
        {
            string target = Environment.GetEnvironmentVariable("REBUILD_SHOTS");
            if (string.IsNullOrEmpty(target)) yield break;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(target, $"crane_{name}.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
#endif
