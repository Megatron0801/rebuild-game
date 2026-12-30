#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Rebuild.Core;
using Rebuild.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rebuild.PlayTests
{
    /// <summary>The city map: choosing places, going to work, and seeing the city come back.</summary>
    public sealed class CityTests : IPrebuildSetup
    {
        public void Setup() => UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");

        private string folder;
        private CityGame game;

        [SetUp]
        public void Open()
        {
            folder = Path.Combine(Path.GetTempPath(), "rebuild-test-" + Guid.NewGuid());
            Progress.Folder = folder;
            Progress.Forget();
            Flow.JustRestored = null;
        }

        [TearDown]
        public void Close()
        {
            Progress.Folder = null;
            Progress.Forget();
            Flow.JustRestored = null;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [Test]
        public void EveryTextExistsInEveryLanguage()
        {
            string[] keys = Texts.Keys.ToArray();
            foreach (string key in keys)
            {
                string[] holes = null;
                for (int i = 0; i < Texts.Languages.Count; i++)
                {
                    string text = Texts.In(i, key);
                    Assert.That(text, Is.Not.Empty, $"{key} in {Texts.Languages[i]}");
                    string[] found = Regex.Matches(text, @"\{\d\}").Cast<Match>().Select(m => m.Value).OrderBy(v => v).ToArray();
                    Assert.That(found, Is.EqualTo(holes ??= found), $"{key} in {Texts.Languages[i]} has other blanks.");
                }
            }
            foreach (string file in Directory.GetFiles("Assets/_Project/Scripts/Game", "*.cs", SearchOption.AllDirectories))
                foreach (Match used in Regex.Matches(File.ReadAllText(file), "Texts\\.Get\\(\"([^\"]+)\"[,)]"))
                    Assert.That(keys, Does.Contain(used.Groups[1].Value), Path.GetFileName(file));
            foreach (CitySite site in Progress.Current.City.Sites)
                foreach (string key in new[] { "place." + site.Id, $"place.{site.Id}.story", "work." + site.Work })
                    Assert.That(keys, Does.Contain(key));
        }

        [Test]
        public void ProgressSurvivesARestartAndANewGameSetsItAside()
        {
            Assert.That(Progress.Exists, Is.False);
            Progress progress = Progress.Current;
            progress.Player.AddGold(70);
            progress.City.Restore("bakery");
            progress.KeepRepaired("repair_shop", 2);
            progress.KeepStars("gv_bakery_door", 3);
            progress.MarkSeen("opening");
            progress.Save();
            Progress.Forget();
            Assert.That(Progress.Exists, Is.True);
            progress = Progress.Current;
            Assert.That(progress.Player.Gold, Is.EqualTo(70));
            Assert.That(progress.City.IsRestored("bakery"), Is.True);
            Assert.That(progress.Repaired("repair_shop"), Is.EqualTo(2));
            Assert.That(progress.Stars("gv_bakery_door"), Is.EqualTo(3));
            Assert.That(progress.Seen("opening"), Is.True);

            Progress.StartNew();
            Assert.That(Progress.Exists, Is.False);
            Assert.That(Progress.Current.City.RestoredCount, Is.Zero);
            Assert.That(File.Exists(Path.Combine(folder, "progress.json.old")), Is.True);
        }

        [Test]
        public void AFirstVersionSaveKeepsItsBakery()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "progress.json"), "{\"version\":1,\"gold\":200,\"experience\":120,\"scrap\":[0,0,0,0],\"materials\":[4,3,2,3],\"buildings\":[{\"id\":\"gv_bakery\",\"stage\":1}],\"missions\":[{\"id\":\"gv_bakery_door\",\"bestStars\":2}]}");
            Assert.That(Progress.Current.City.IsRestored("bakery"), Is.True);
            Assert.That(Progress.Current.Player.Gold, Is.EqualTo(200));
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator PlacesOpenCardsAndTheMapPans()
        {
            yield return Enter();
            yield return Capture("1_ruined");
            CityPlace bakery = Place("bakery");
            Vector2 at = game.View.WorldToScreenPoint(bakery.transform.position + Vector3.up * 0.5f);

            // A pull moves the map and opens nothing.
            Vector2 before = game.View.WorldToScreenPoint(bakery.transform.position);
            for (int i = 0; i <= 10; i++)
            {
                game.Input.Step(true, at + new Vector2(-20f, 6f) * i);
                yield return null;
            }
            game.Input.Step(false, at + new Vector2(-200f, 60f));
            Assert.That(game.Hud.Cards.IsOpen, Is.False);
            Assert.That(Vector2.Distance((Vector2)game.View.WorldToScreenPoint(bakery.transform.position) - before, new Vector2(-200f, 60f)), Is.LessThan(12f), "The map must follow the finger.");

            // However far it is pulled, the city stays in the picture.
            for (int pull = 0; pull < 6; pull++)
            {
                for (int i = 0; i <= 5; i++) game.Input.Step(true, new Vector2(900f, 400f) + new Vector2(-150f, 200f) * i);
                game.Input.Step(false, Vector2.zero);
                yield return null;
            }
            Assert.That(game.Places.Any(p => OnScreen(p.transform.position)), Is.True);

            yield return Enter();
            yield return Tap(Place("bakery"));
            Assert.That(Find("Start"), Is.Not.Null, "The bakery is where the player begins.");
            yield return new WaitForSeconds(0.4f);
            yield return Capture("2_card");
            Press("Overlay");
            yield return new WaitForSeconds(0.1f);
            Assert.That(game.Hud.Cards.IsOpen, Is.False);

            yield return Tap(Place("repair_shop"));
            Assert.That(Find("Start"), Is.Null, "A locked place cannot be started.");
            yield return new WaitForSeconds(0.4f);
            yield return Capture("3_locked");
            Press("Close");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator AFinishedPlaceRisesAndOpensOthers()
        {
            Progress.Current.City.Restore("bakery");
            Flow.JustRestored = "bakery";
            yield return Enter(false);
            Assert.That(game.Celebrating, Is.True);
            yield return new WaitForSeconds(3.2f);
            yield return Capture("4_rising");
            yield return Until(() => !game.Celebrating);
            yield return new WaitForSeconds(1.4f);
            yield return Capture("5_one_restored");
            yield return Tap(Place("water_tower"));
            Assert.That(game.Hud.Cards.IsOpen, Is.True);

            foreach (string id in new[] { "repair_shop", "water_tower", "corner_house", "power_station", "apartments" }) Assert.That(Progress.Current.City.Restore(id), Is.True, id);
            yield return Enter();
            yield return Capture("6_half");
            while (Progress.Current.City.Progress < 1f)
                foreach (CitySite site in Progress.Current.City.Sites) Progress.Current.City.Restore(site.Id);
            yield return Enter();
            yield return Capture("7_whole");
        }

        private IEnumerator Enter(bool settled = true)
        {
            yield return SceneManager.LoadSceneAsync("City");
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<CityGame>();
            game.Input.enabled = false; // The real mouse must not interfere.
            if (settled) yield return new WaitForSeconds(0.6f);
        }

        private CityPlace Place(string id) => game.Places.First(p => p.Id == id);

        private bool OnScreen(Vector3 point)
        {
            Vector3 at = game.View.WorldToViewportPoint(point);
            return at.x > 0f && at.x < 1f && at.y > 0f && at.y < 1f;
        }

        private IEnumerator Tap(CityPlace place)
        {
            Assert.That(OnScreen(place.Top), Is.True, $"{place.Id} is not in the picture.");
            Vector2 at = game.View.WorldToScreenPoint(place.transform.position + Vector3.up * 0.4f);
            game.Input.Step(true, at);
            yield return null;
            game.Input.Step(false, at);
            yield return null;
            Assert.That(game.Hud.Cards.IsOpen, Is.True, $"{place.Id} did not answer.");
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
            File.WriteAllBytes(Path.Combine(target, $"city_{name}.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
#endif
