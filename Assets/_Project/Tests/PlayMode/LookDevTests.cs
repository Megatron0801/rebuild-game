#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rebuild.Game;
using Unity.Profiling;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Rebuild.PlayTests
{
    /// <summary>Opens the bakery's look-dev scene in play mode and logs what each mood costs to draw.</summary>
    public sealed class LookDevTests
    {
        private static readonly string[] Counters =
        {
            "SetPass Calls Count", "Draw Calls Count", "Shadow Casters Count", "Triangles Count", "Vertices Count"
        };

        [UnityTest, Timeout(120000)]
        public IEnumerator BothMoodsDraw()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/LookDev_Bakery.unity", new LoadSceneParameters(LoadSceneMode.Single));
            var mood = UnityEngine.Object.FindAnyObjectByType<LookDevMood>();
            foreach (bool restored in new[] { false, true })
            {
                mood.Show(restored);
                yield return new WaitForSeconds(0.5f);
                Dictionary<string, ProfilerRecorder> recorders = Counters.ToDictionary(name => name, name => ProfilerRecorder.StartNew(ProfilerCategory.Render, name));
                for (int i = 0; i < 10; i++) yield return null;
                string numbers = string.Join(", ", recorders.Select(r => $"{r.Key} {(r.Value.Valid ? r.Value.LastValue.ToString() : "unavailable")}"));
                long triangles = recorders["Triangles Count"].LastValue;
                foreach (ProfilerRecorder recorder in recorders.Values) recorder.Dispose();
                Debug.Log($"LOOKDEV {(restored ? "restored" : "ruined")} play mode in the editor, {Screen.width}x{Screen.height}: {numbers}");
                // Without a window the editor does not fill these counters.
                if (!Application.isBatchMode) Assert.That(triangles, Is.GreaterThan(10000), "The building is not drawn.");
                Assert.That(UnityEngine.Object.FindObjectsByType<Light>().Length, Is.EqualTo(1), "Only one mood may light the scene.");
            }
        }
    }
}
#endif
