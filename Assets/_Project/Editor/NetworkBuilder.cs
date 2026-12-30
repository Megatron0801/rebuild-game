using System.Collections.Generic;
using System.Linq;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rebuild.EditorTools
{
    /// <summary>
    /// Builds the scene of the water and power missions. Safe to run again.
    /// Command line: -executeMethod Rebuild.EditorTools.NetworkBuilder.Build
    /// </summary>
    public static class NetworkBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Network.unity", Folder = "Assets/_Project/Art/Network", DataFolder = "Assets/_Project/Data", Machine = "Assets/_Project/Art/Machines/Machines.mat";
        private static readonly string[] Shapes = { "End", "Straight", "Bend", "Tee", "Cross" };

        // From an easy first one to the largest. The seed given here is the number of turns wanted; the first
        // real seed with such a level takes its place, always the same one.
        private static readonly NetworkGame.Job[] Jobs =
        {
            new NetworkGame.Job { site = "water_tower", water = true, seed = 8, width = 4, height = 4, targets = 1, rusted = 0, gold = 420, experience = 130 },
            new NetworkGame.Job { site = "power_station", water = false, seed = 12, width = 4, height = 5, targets = 2, rusted = 0, gold = 450, experience = 130 },
            new NetworkGame.Job { site = "clinic", water = true, seed = 15, width = 5, height = 5, targets = 2, rusted = 1, gold = 480, experience = 140 },
            new NetworkGame.Job { site = "town_hall", water = false, seed = 18, width = 5, height = 5, targets = 3, rusted = 1, gold = 520, experience = 150 },
            new NetworkGame.Job { site = "school", water = true, seed = 21, width = 5, height = 6, targets = 3, rusted = 2, gold = 560, experience = 160 },
            new NetworkGame.Job { site = "homes", water = false, seed = 24, width = 6, height = 6, targets = 3, rusted = 2, gold = 600, experience = 160 }
        };

        [MenuItem("RE:BUILD/Network/Build")]
        public static void Build()
        {
            System.IO.Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            StreetBuilder.ImportSet("Assets/_Project/Art/Machines", "Machines", 2048);
            int renderer = LookDevBuilder.ConfigureRenderer();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            NetworkModels models = CreateModels();
            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            var reach = new SerializedObject(camera);
            reach.FindProperty("distance").floatValue = 30f;
            reach.ApplyModifiedPropertiesWithoutUndo();
            Atmosphere atmosphere = StreetBuilder.CreateAtmosphere();
            StreetBuilder.CreateSurroundings(camera.transform);
            var board = new GameObject("Board").AddComponent<NetworkBoard>();
            board.transform.position = Vector3.up * (StreetBuilder.PavementHeight + 0.3f);

            var game = new GameObject("Game").AddComponent<NetworkGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = StreetBuilder.CreateArt();
            fields.FindProperty("streetCamera").objectReferenceValue = camera;
            fields.FindProperty("models").objectReferenceValue = models;
            fields.FindProperty("board").objectReferenceValue = board;
            SerializedProperty list = fields.FindProperty("jobs");
            list.arraySize = Jobs.Length;
            for (int i = 0; i < Jobs.Length; i++)
            {
                NetworkGame.Job from = Jobs[i];
                int wanted = from.seed;
                for (from.seed = 1; from.Puzzle().BestTurns != wanted; from.seed++)
                    if (from.seed > 5000) throw new UnityEditor.Build.BuildFailedException($"No level with {wanted} turns for {from.site}.");
                Debug.Log($"CITY network {from.site}: seed {from.seed}, best {wanted} turns");
                RestorableBuilding building = StreetBuilder.CreateCityBuilding(from.site, atmosphere);
                building.gameObject.SetActive(false);
                SerializedProperty job = list.GetArrayElementAtIndex(i);
                job.FindPropertyRelative("site").stringValue = from.site;
                job.FindPropertyRelative("water").boolValue = from.water;
                foreach ((string name, int value) in new[] { ("seed", from.seed), ("width", from.width), ("height", from.height), ("targets", from.targets), ("rusted", from.rusted), ("gold", from.gold), ("experience", from.experience) })
                    job.FindPropertyRelative(name).intValue = value;
                job.FindPropertyRelative("building").objectReferenceValue = building;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            atmosphere.Blend(0f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            StreetBuilder.Include(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("NETWORK scene built.");
        }

        private static NetworkModels CreateModels()
        {
            Dictionary<string, Mesh> meshes = DemolitionBuilder.Machines();
            var models = ProjectSetup.LoadOrCreate($"{DataFolder}/NetworkModels.asset", ScriptableObject.CreateInstance<NetworkModels>);
            models.pipes = Shapes.Select(s => meshes["Pipe_" + s]).ToArray();
            models.cables = Shapes.Select(s => meshes["Cable_" + s]).ToArray();
            (models.pump, models.generator, models.house, models.window) = (meshes["Network_Pump"], meshes["Network_Generator"], meshes["Network_House"], meshes["Network_HouseWindow"]);
            models.strip = ProjectSetup.LoadOrCreate($"{DataFolder}/NetworkStrip.asset", () => new Mesh());
            models.strip.Clear();
            models.strip.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 0f, 1f), new Vector3(-0.5f, 0f, 1f) };
            models.strip.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            models.strip.normals = Enumerable.Repeat(Vector3.up, 4).ToArray();
            models.strip.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            models.strip.RecalculateBounds();
            EditorUtility.SetDirty(models.strip);

            models.material = StreetBuilder.Load<Material>(Machine);
            models.rusted = ProjectSetup.LoadOrCreate($"{Folder}/Rusted.mat", () => new Material(models.material));
            models.rusted.CopyPropertiesFromMaterial(models.material);
            models.rusted.SetColor("_BaseColor", LookDevBuilder.Hex(0xB5663C));
            Shader flow = StreetBuilder.Load<Shader>("Assets/_Project/Art/Shaders/NetworkFlow.shader");
            Material Flow(string name, Color colour, float speed)
            {
                Material material = ProjectSetup.LoadOrCreate($"{Folder}/{name}.mat", () => new Material(flow));
                material.SetColor("_Color", colour);
                material.SetFloat("_Speed", speed);
                EditorUtility.SetDirty(material);
                return material;
            }
            models.water = Flow("Water", LookDevBuilder.Hex(0x35B4F0).linear * 1.5f, 1.4f);
            models.power = Flow("Power", LookDevBuilder.Hex(0xFFC938).linear * 1.9f, 2.6f);
            models.dark = LookDevBuilder.Lit($"{Folder}/WindowDark.mat", LookDevBuilder.Hex(0x2E3742), 0f, 0.5f);
            models.lit = StreetBuilder.Load<Material>($"{LookDevBuilder.SharedFolder}/Glow.mat");
            models.board = LookDevBuilder.Lit($"{Folder}/Board.mat", LookDevBuilder.Hex(0x4C6157), 0f, 0.15f);
            models.frame = LookDevBuilder.Lit($"{Folder}/Frame.mat", LookDevBuilder.Hex(0x9A6A3F), 0f, 0.2f);
            foreach (Object changed in new Object[] { models, models.rusted }) EditorUtility.SetDirty(changed);
            return models;
        }
    }
}
