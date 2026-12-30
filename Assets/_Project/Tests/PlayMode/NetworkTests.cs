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
    /// <summary>The water and power missions, played by tapping tiles.</summary>
    public sealed class NetworkTests : IPrebuildSetup
    {
        public void Setup() => UnityEditor.PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");

        private string folder;
        private NetworkGame game;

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

        /// <summary>The model that is shown must be open where the rules say so: read from the mesh itself, for every shape and turn.</summary>
        [Test]
        public void ModelsAreOpenWhereTheRulesSaySo()
        {
            var models = UnityEditor.AssetDatabase.LoadAssetAtPath<NetworkModels>("Assets/_Project/Data/NetworkModels.asset");
            foreach (Mesh[] set in new[] { models.pipes, models.cables })
                for (int shape = 0; shape < NetworkModels.Shapes.Length; shape++)
                {
                    Vector3[] points = Points(set[shape]);
                    Assert.That(points, Is.Not.Empty);
                    float ground = set[shape].bounds.min.y;
                    Sides sides = NetworkModels.Shapes[shape];
                    for (int turns = 0; turns < 4; turns++, sides = NetworkPuzzle.Clockwise(sides))
                    {
                        // The connectors are the only parts that rise above the plate near its edges.
                        var open = Sides.None;
                        for (int side = 0; side < 4; side++)
                            if (points.Any(p => p.y - ground > 0.15f && Vector3.Dot(NetworkModels.Turned(turns) * p, NetworkModels.Direction(side)) > 0.44f)) open |= (Sides)(1 << side);
                        Assert.That(open, Is.EqualTo(sides), $"{set[shape].name} after {turns} turns");
                        (int fitShape, int fitTurns) = NetworkModels.Fit(sides);
                        Assert.That(fitShape, Is.EqualTo(shape));
                        Sides shown = NetworkModels.Shapes[fitShape];
                        for (int i = 0; i < fitTurns; i++) shown = NetworkPuzzle.Clockwise(shown);
                        Assert.That(shown, Is.EqualTo(sides));
                    }
                }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator TheLineReachesEveryHouseAndThePlaceIsRestored([Values("water_tower", "power_station", "clinic", "town_hall", "school", "homes")] string site)
        {
            City city = Progress.Current.City;
            for (int round = 0; round < 12 && !city.IsOpen(site); round++)
                foreach (CitySite other in city.Sites)
                    if (other.Id != site && city.IsOpen(other.Id)) city.Restore(other.Id);
            Flow.Site = site;
            yield return SceneManager.LoadSceneAsync(Flow.Network);
            yield return null;
            game = UnityEngine.Object.FindAnyObjectByType<NetworkGame>();
            game.Input.enabled = false;
            yield return new WaitForSeconds(0.7f);
            yield return Capture(site + "_1_start");

            NetworkPuzzle puzzle = game.Puzzle;
            for (int x = 0; x < puzzle.Width; x++)
                for (int y = 0; y < puzzle.Height; y++)
                {
                    if (!puzzle.IsLocked(x, y)) continue;
                    int turned = puzzle.Turns;
                    Tap(x, y);
                    yield return new WaitForSeconds(0.35f);
                    Assert.That(puzzle.Turns, Is.EqualTo(turned), "A rusted tile must not turn.");
                }
            Sides[,] goal = Solve(puzzle);
            bool half = false;
            for (int y = 0; y < puzzle.Height && !puzzle.IsSolved; y++)
                for (int x = 0; x < puzzle.Width && !puzzle.IsSolved; x++)
                {
                    while (puzzle[x, y] != goal[x, y] && !puzzle.IsSolved)
                    {
                        int turned = puzzle.Turns;
                        Tap(x, y);
                        Assert.That(puzzle.Turns, Is.EqualTo(turned + 1), $"Tile {x} {y} did not answer.");
                        yield return new WaitForSeconds(0.05f);
                    }
                    if (half || y < puzzle.Height / 2) continue;
                    half = true;
                    yield return new WaitForSeconds(0.8f);
                    yield return Capture(site + "_2_half");
                }
            Assert.That(puzzle.IsSolved, Is.True);
            yield return new WaitForSeconds(0.25f);
            for (int x = 0; x < puzzle.Width; x++)
                for (int y = 0; y < puzzle.Height; y++)
                    if (puzzle[x, y] != Sides.None) Assert.That(Shown(x, y), Is.EqualTo(puzzle[x, y]), $"Tile {x} {y} is shown another way than it lies.");
            yield return Until(() => !game.Board.Running);
            yield return new WaitForSeconds(0.5f);
            yield return Capture(site + "_3_solved");
            yield return Until(() => Find("Button") != null);
            int gold = Progress.Current.Player.Gold;
            Find("Button").onClick.Invoke();
            yield return Until(() => Progress.Current.City.IsRestored(site));
            Assert.That(Progress.Current.Player.Gold, Is.GreaterThan(gold));
            yield return Until(() => Find("Button") != null);
            Assert.That(game.Building.Restoration, Is.EqualTo(1f));
            yield return new WaitForSeconds(0.4f);
            yield return Capture(site + "_4_card");
            Find("Button").onClick.Invoke();
            yield return null;
            Assert.That(Find("Action"), Is.Not.Null);
        }

        /// <summary>Works for meshes that the game itself keeps on the graphics card only.</summary>
        private static Vector3[] Points(Mesh mesh)
        {
            using Mesh.MeshDataArray data = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var points = new Unity.Collections.NativeArray<Vector3>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
            data[0].GetVertices(points);
            return points.ToArray();
        }

        private Sides Shown(int x, int y)
        {
            (int shape, int _) = NetworkModels.Fit(game.Puzzle[x, y]);
            Sides sides = NetworkModels.Shapes[shape];
            int turns = Mathf.RoundToInt(game.Board.Rotation(x, y).eulerAngles.y / 90f) % 4;
            for (int i = 0; i < turns; i++) sides = NetworkPuzzle.Clockwise(sides);
            return sides;
        }

        private void Tap(int x, int y)
        {
            Vector3 at = game.View.WorldToScreenPoint(game.Board.At(x, y) + Vector3.up * 0.3f);
            Assert.That(at.x > 0f && at.x < game.View.pixelWidth && at.y > 0f && at.y < game.View.pixelHeight, Is.True, $"Tile {x} {y} is not in the picture.");
            game.Input.Step(true, at);
            game.Input.Step(false, at);
        }

        /// <summary>Lays the tiles so that every open end meets another one, as in the network the level was made from.</summary>
        private static Sides[,] Solve(NetworkPuzzle puzzle)
        {
            int width = puzzle.Width, height = puzzle.Height;
            var laid = new Sides[width, height];
            bool Connected()
            {
                var seen = new HashSet<(int, int)> { puzzle.Source };
                var open = new Queue<(int x, int y)>();
                open.Enqueue(puzzle.Source);
                while (open.Count > 0)
                {
                    (int x, int y) = open.Dequeue();
                    if ((laid[x, y] & Sides.Up) != 0 && seen.Add((x, y + 1))) open.Enqueue((x, y + 1));
                    if ((laid[x, y] & Sides.Right) != 0 && seen.Add((x + 1, y))) open.Enqueue((x + 1, y));
                    if ((laid[x, y] & Sides.Down) != 0 && seen.Add((x, y - 1))) open.Enqueue((x, y - 1));
                    if ((laid[x, y] & Sides.Left) != 0 && seen.Add((x - 1, y))) open.Enqueue((x - 1, y));
                }
                return puzzle.Targets.All(seen.Contains);
            }
            bool Lay(int index)
            {
                if (index == width * height) return Connected();
                int x = index % width, y = index / width;
                Sides tile = puzzle[x, y];
                for (int turns = 0; turns < 4; turns++, tile = NetworkPuzzle.Clockwise(tile))
                {
                    if (turns > 0 && (puzzle.IsLocked(x, y) || tile == puzzle[x, y])) break;
                    bool left = x > 0 && (laid[x - 1, y] & Sides.Right) != 0, below = y > 0 && (laid[x, y - 1] & Sides.Up) != 0;
                    if ((tile & Sides.Left) != 0 != left || (tile & Sides.Down) != 0 != below) continue;
                    if ((tile & Sides.Right) != 0 && x == width - 1 || (tile & Sides.Up) != 0 && y == height - 1) continue;
                    laid[x, y] = tile;
                    if (Lay(index + 1)) return true;
                }
                return false;
            }
            Assert.That(Lay(0), Is.True, "The level has no solution.");
            return laid;
        }

        private static Button Find(string name) => UnityEngine.Object.FindObjectsByType<Button>().FirstOrDefault(b => b.name == name);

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
            File.WriteAllBytes(Path.Combine(target, $"network_{name}.png"), picture.EncodeToPNG());
            UnityEngine.Object.Destroy(picture);
        }
    }
}
#endif
