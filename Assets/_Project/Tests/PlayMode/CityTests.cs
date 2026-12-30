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
            foreach (string reason in new[] { "demolition.lost", "demolition.spent" }) Assert.That(keys, Does.Contain(reason).And.Contain(reason + ".text"));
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

        [UnityTest, Timeout(60000)]
        public IEnumerator RewardsReachTheCityHeader()
        {
            Progress.Current.Player.AddGold(400);
            Progress.Current.Player.AddExperience(120);
            int level = Progress.Current.Player.Level;
            Assert.That(level, Is.GreaterThan(1));
            Progress.Current.Save();
            Progress.Forget();
            yield return Enter();
            string[] shown = UnityEngine.Object.FindObjectsByType<Text>().Select(t => t.text).ToArray();
            Assert.That(shown, Does.Contain("400"));
            Assert.That(shown, Does.Contain(Texts.Get("level", level)));
        }

        /// <summary>Every line of the settings card is used as a player would, and must change the game and be saved.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator EverySettingWorksAndIsSaved()
        {
            // This computer's own settings come back at the end.
            var mine = (GameSettings.Music, GameSettings.Effects, GameSettings.Haptics, GameSettings.Graphics, GameSettings.FrameRate, GameSettings.CameraSpeed, GameSettings.TextSize, GameSettings.LeftHand, GameSettings.ReducedMotion, Texts.Language);
            try
            {
                (GameSettings.Music, GameSettings.Effects, GameSettings.Haptics, GameSettings.Graphics, GameSettings.FrameRate, GameSettings.CameraSpeed, GameSettings.TextSize, GameSettings.LeftHand, GameSettings.ReducedMotion) = (7, 8, true, 2, 60, 10, 0, false, false);
                GameSettings.SetLanguage("tr");
                yield return Enter();
                Press("Settings");
                yield return new WaitForSeconds(0.4f);
                yield return Capture("8_settings");

                AudioSource[] sources = Flow.Sound.GetComponentsInChildren<AudioSource>();
                float Loudness() => sources.Sum(s => s.volume);
                float loud = Loudness();
                Slide("settings.music", 0);
                Assert.That(GameSettings.Music, Is.Zero);
                Assert.That(Loudness(), Is.LessThan(loud), "Music must become quieter.");
                loud = Loudness();
                Slide("settings.effects", 0);
                Assert.That(GameSettings.Effects, Is.Zero);
                Assert.That(Loudness(), Is.LessThan(loud), "Effects must become quieter.");
                Press("Switch " + Texts.Get("settings.haptics"));
                Assert.That(GameSettings.Haptics, Is.False);

                Light sun = UnityEngine.Object.FindObjectsByType<Light>().First(l => l.type == LightType.Directional && l.shadows != LightShadows.None);
                Press("Choice " + Texts.Get("settings.graphics"));
                Assert.That(GameSettings.Graphics, Is.Zero);
                Assert.That(sun.shadows, Is.EqualTo(LightShadows.Hard));
                Assert.That(game.View.allowMSAA, Is.False);
                Press("Choice " + Texts.Get("settings.frames"));
                Assert.That(Application.targetFrameRate, Is.EqualTo(30));
                Slide("settings.camera", 20);
                Press("Switch " + Texts.Get("settings.calm"));
                Assert.That(Shader.GetGlobalFloat("_Calm"), Is.EqualTo(1f));
                float x = Find("Settings").transform.position.x;
                Press("Switch " + Texts.Get("settings.left"));
                Assert.That(Find("Settings").transform.position.x, Is.LessThan(x), "The button must move to the left hand.");

                int size = Label("settings.music").fontSize;
                Press("Choice " + Texts.Get("settings.text"));
                yield return null;
                Assert.That(Label("settings.music").fontSize, Is.GreaterThan(size));
                Press("Choice " + Texts.Get("settings.text"));
                yield return null;
                Press("Choice " + Texts.Get("settings.language"));
                yield return null;
                Assert.That(Texts.Language, Is.EqualTo("en"));
                Assert.That(Label("settings.music"), Is.Not.Null, "The card must be in the new language.");
                Assert.That(Label("city.name"), Is.Not.Null);
                yield return new WaitForSeconds(0.4f);
                yield return Capture("9_settings_large_english");
                Press("Close");
                Assert.That(PlayerPrefs.GetInt("camera"), Is.EqualTo(20));
                Assert.That(PlayerPrefs.GetString("language"), Is.EqualTo("en"));

                // Twice the speed: the map moves twice as far as the finger.
                yield return null;
                CityPlace bakery = Place("bakery");
                Vector2 before = game.View.WorldToScreenPoint(bakery.transform.position);
                for (int i = 0; i <= 10; i++)
                {
                    game.Input.Step(true, before + new Vector2(-10f, 3f) * i);
                    yield return null;
                }
                game.Input.Step(false, before);
                Assert.That(before.x - game.View.WorldToScreenPoint(bakery.transform.position).x, Is.InRange(170f, 230f));
            }
            finally
            {
                (GameSettings.Music, GameSettings.Effects, GameSettings.Haptics, GameSettings.Graphics, GameSettings.FrameRate, GameSettings.CameraSpeed, GameSettings.TextSize, GameSettings.LeftHand, GameSettings.ReducedMotion) = (mine.Item1, mine.Item2, mine.Item3, mine.Item4, mine.Item5, mine.Item6, mine.Item7, mine.Item8, mine.Item9);
                GameSettings.SetLanguage(mine.Item10);
                GameSettings.ApplyPicture();
                Flow.Sound.ApplySettings();
            }
        }

        private static void Slide(string key, int value) =>
            UnityEngine.Object.FindObjectsByType<Slider>().First(s => s.name == "Slider " + Texts.Get(key)).value = value;

        private static Text Label(string key) => UnityEngine.Object.FindObjectsByType<Text>().FirstOrDefault(t => t.text == Texts.Get(key));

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
