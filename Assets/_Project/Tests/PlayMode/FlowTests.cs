#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Rebuild.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Rebuild.PlayTests
{
    /// <summary>The way through the game's screens, from the first start to coming back the next day.</summary>
    public sealed class FlowTests : IPrebuildSetup
    {
        public void Setup() => UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");

        private string folder, language;

        [SetUp]
        public void Open()
        {
            folder = Path.Combine(Path.GetTempPath(), "rebuild-test-" + Guid.NewGuid());
            Progress.Folder = folder;
            Progress.Forget();
            Flow.Site = Flow.JustRestored = null;
            language = Texts.Language;
        }

        [TearDown]
        public void Close()
        {
            Progress.Folder = null;
            Progress.Forget();
            Flow.Site = Flow.JustRestored = null;
            Texts.Language = language;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator FromTheFirstStartToTheNextDay()
        {
            Texts.Language = "tr";
            yield return SceneManager.LoadSceneAsync("Boot");
            yield return Arrive(Flow.Menu);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Find("Continue"), Is.Null, "There is nothing to continue yet.");
            yield return Capture("menu_1_first");
            Press("Credits");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("menu_2_credits");
            Press("Close");
            yield return null;
            Press("New");

            yield return Arrive(Flow.Opening);
            var opening = UnityEngine.Object.FindAnyObjectByType<OpeningGame>();
            opening.Input.enabled = false;
            float began = Time.time;
            // The moment of every step that shows it best.
            float[] moments = { 2.6f, 3.6f, 2.8f, 2.6f, 1.8f, 3.2f };
            for (int step = 1; step <= 6; step++)
            {
                yield return Until(() => opening.Step == step);
                yield return new WaitForSeconds(moments[step - 1]);
                yield return Capture($"opening_{step}");
                if (step != 4) continue;
                yield return new WaitForSeconds(3.7f);
                yield return Capture("opening_4b_window");
            }
            yield return Arrive(Flow.Street);
            Assert.That(Time.time - began, Is.InRange(25f, 45f), "The opening should take about 35 seconds.");
            Assert.That(Progress.Current.Seen(OpeningGame.Seen), Is.True);
            Assert.That(Flow.Site, Is.EqualTo("bakery"));

            // Out of the mission by its pause card, and through the city back to the menu.
            yield return Until(() => Find("Pause") != null);
            Press("Pause");
            yield return Until(() => Find("Leave") != null);
            Press("Leave");
            yield return Arrive(Flow.City);
            yield return new WaitForSeconds(0.8f);
            yield return Capture("city_people");
            Press("Settings");
            yield return new WaitForSeconds(0.4f);
            yield return Capture("city_settings");
            Press("Home");
            yield return Arrive(Flow.Menu);

            // The next day: a new start of the game finds the save.
            Progress.Forget();
            yield return SceneManager.LoadSceneAsync("Boot");
            yield return Arrive(Flow.Menu);
            yield return new WaitForSeconds(0.6f);
            Assert.That(Find("Continue"), Is.Not.Null);
            yield return Capture("menu_3_saved");
            Press("New");
            yield return new WaitForSeconds(0.5f);
            yield return Capture("menu_4_ask");
            Press("Keep");
            yield return null;
            Assert.That(Progress.Exists, Is.True, "Keeping the game must keep it.");
            Press("Continue");
            yield return Arrive(Flow.City);
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator TheOpeningCanBeSkippedInEnglish()
        {
            Texts.Language = "en";
            yield return SceneManager.LoadSceneAsync(Flow.Opening);
            yield return new WaitForSeconds(2.2f);
            yield return Capture("opening_en");
            Press("Skip");
            yield return Arrive(Flow.Street);
            Assert.That(Progress.Current.Seen(OpeningGame.Seen), Is.True);
        }

        /// <summary>What is said has to fit its two lines in every language.</summary>
        [Test]
        public void SpokenLinesAreShort()
        {
            foreach (string key in Texts.Keys.Where(k => k.StartsWith("opening.") || k.StartsWith("say.")))
                for (int i = 0; i < Texts.Languages.Count; i++) Assert.That(Texts.In(i, key).Length, Is.LessThanOrEqualTo(80), $"{key} in {Texts.Languages[i]}");
        }

        private static IEnumerator Arrive(string scene)
        {
            yield return Until(() => SceneManager.GetActiveScene().name == scene && !Flow.Busy);
            yield return new WaitForSeconds(0.4f);
        }

        private static Button Find(string name) => UnityEngine.Object.FindObjectsByType<Button>().FirstOrDefault(b => b.name == name);

        private static void Press(string name)
        {
            Button button = Find(name);
            Assert.That(button, Is.Not.Null, $"Button '{name}' is not on screen.");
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

        private static IEnumerator Capture(string name)
        {
            string target = Environment.GetEnvironmentVariable("REBUILD_SHOTS");
            if (string.IsNullOrEmpty(target)) yield break;
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(target, $"flow_{name}.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
#endif
