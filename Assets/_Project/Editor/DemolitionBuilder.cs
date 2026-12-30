using System.Collections.Generic;
using System.Linq;
using Rebuild.Core;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rebuild.EditorTools
{
    /// <summary>
    /// Builds the scene of the crane missions. Safe to run again.
    /// Command line: -executeMethod Rebuild.EditorTools.DemolitionBuilder.Build
    /// </summary>
    public static class DemolitionBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Demolition.unity", MachineFolder = "Assets/_Project/Art/Machines", BlockFolder = "Assets/_Project/Art/Blocks", DataPath = "Assets/_Project/Data/BlockModels.asset";
        private const float CraneScale = 1.35f;
        // Where Blender put the boom's foot, in Unity's axes.
        private static readonly Vector3 BoomFoot = new Vector3(-0.3f, 1.6f, 0.7f);
        private const float BoomLength = 8.65f, BallRadius = 0.52f, BallHook = 0.78f;

        [MenuItem("RE:BUILD/Demolition/Build")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            StreetBuilder.ImportSet(MachineFolder, "Machines", 2048);
            StreetBuilder.ImportSet(BlockFolder, "Blocks", 2048);
            Dictionary<string, Mesh> meshes = Machines();

            int renderer = LookDevBuilder.ConfigureRenderer();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var models = ProjectSetup.LoadOrCreate(DataPath, ScriptableObject.CreateInstance<BlockModels>);
            var metal = StreetBuilder.Load<Material>($"{MachineFolder}/Machines.mat");
            Dictionary<string, Mesh> storeys = StreetBuilder.Load<GameObject>($"{BlockFolder}/Blocks.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name, m => m.sharedMesh);
            Mesh[] Pieces(params string[] names) => names.Select(n => storeys.TryGetValue(n, out Mesh mesh) ? mesh : throw new BuildFailedException($"Blocks.fbx has no '{n}'.")).ToArray();
            models.material = StreetBuilder.Load<Material>($"{BlockFolder}/Blocks.mat");
            models.weak = Pieces("Bay_Window", "Bay_Boarded", "Bay_Balcony");
            models.roofs = Pieces("Roof_Plain", "Roof_Broken", "Roof_Chimney");
            Mesh[] single = Pieces("Bay_Door", "Frame", "FrameCracked", "Mural");
            (models.door, models.strong, models.cracked, models.kept) = (single[0], single[1], single[2], single[3]);
            // All pieces share the origin at the middle of the front; the body lies behind it.
            foreach (Mesh piece in storeys.Values)
                if (piece.bounds.min.z > -BlockWall.BlockDepth / 2f || piece.bounds.max.z > 1f) throw new BuildFailedException($"'{piece.name}' does not reach back from its front: {piece.bounds}.");
            var library = StreetBuilder.Load<DebrisLibrary>("Assets/_Project/Data/DebrisLibrary.asset");
            models.rubble = new[] { "Concrete_Chunk", "Concrete_Bricks", "Concrete_Chunk", "Wood_PlankBroken", "Concrete_Block" }.Select(id => library.Find(id).prefab).ToArray();
            EditorUtility.SetDirty(models);

            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            Atmosphere atmosphere = StreetBuilder.CreateAtmosphere();
            StreetBuilder.CreateSurroundings(camera.transform);
            var jobs = new List<DemolitionGame.Job>();
            foreach ((string site, string plan, int gold) in new[] { ("apartments", "apartments", 500), ("theatre", "theatre", 600) })
            {
                RestorableBuilding building = StreetBuilder.CreateCityBuilding(site, atmosphere, true);
                building.gameObject.SetActive(false);
                int best = DemolitionSession.Solve(DemolitionPlans.All.First(p => p.Id == plan));
                if (best < 1) throw new BuildFailedException($"'{plan}' cannot be solved.");
                Debug.Log($"MACHINES plan {plan}: best {best}");
                jobs.Add(new DemolitionGame.Job { site = site, plan = plan, gold = gold, experience = 150, best = best, building = building });
            }
            // The rubble needs a floor in every job.
            var floor = new GameObject("Floor").AddComponent<BoxCollider>();
            floor.center = new Vector3(0f, StreetBuilder.PavementHeight - 0.5f, 0f);
            floor.size = new Vector3(60f, 1f, 60f);
            // Neighbours that wait for their own turn.
            foreach ((string id, float x, float z) in new[] { ("corner_house", 12.4f, -11.5f), ("homes", 1.9f, -13f) })
            {
                RestorableBuilding neighbour = StreetBuilder.CreateCityBuilding(id, atmosphere);
                neighbour.name = "Neighbour " + id;
                neighbour.transform.position = new Vector3(x, 0f, z);
                foreach (Transform part in neighbour.transform.Cast<Transform>().Where(t => t.name != "Ruined").ToArray()) Object.DestroyImmediate(part.gameObject);
                Object.DestroyImmediate(neighbour);
            }
            var foot = new GameObject("Foot").transform;
            foot.position = new Vector3(0f, StreetBuilder.PavementHeight, 1.5f); // The front of the building; its body reaches back to -1.5.

            var game = new GameObject("Game").AddComponent<DemolitionGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = StreetBuilder.CreateArt();
            fields.FindProperty("streetCamera").objectReferenceValue = camera;
            fields.FindProperty("crane").objectReferenceValue = CreateCrane(meshes, metal);
            fields.FindProperty("models").objectReferenceValue = models;
            fields.FindProperty("foot").objectReferenceValue = foot;
            SerializedProperty list = fields.FindProperty("jobs");
            list.arraySize = jobs.Count;
            for (int i = 0; i < jobs.Count; i++)
            {
                SerializedProperty job = list.GetArrayElementAtIndex(i);
                job.FindPropertyRelative("site").stringValue = jobs[i].site;
                job.FindPropertyRelative("plan").stringValue = jobs[i].plan;
                job.FindPropertyRelative("gold").intValue = jobs[i].gold;
                job.FindPropertyRelative("experience").intValue = jobs[i].experience;
                job.FindPropertyRelative("best").intValue = jobs[i].best;
                job.FindPropertyRelative("building").objectReferenceValue = jobs[i].building;
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            atmosphere.Blend(0f);
            camera.Place(new Vector3(0f, 2.6f, 1.6f), 12.8f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            StreetBuilder.Include(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("DEMOLITION scene built.");
        }

        internal static Dictionary<string, Mesh> Machines() =>
            StreetBuilder.Load<GameObject>($"{MachineFolder}/Machines.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name, m => m.sharedMesh);

        private static Crane CreateCrane(Dictionary<string, Mesh> meshes, Material material)
        {
            Dictionary<string, Vector3> places = StreetBuilder.Load<GameObject>($"{MachineFolder}/Machines.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name, m => m.transform.position);
            var crane = new GameObject("Crane").AddComponent<Crane>();
            crane.transform.position = new Vector3(1.4f, StreetBuilder.PavementHeight, 7.2f);
            Transform Empty(string name, Transform parent, Vector3 at)
            {
                var node = new GameObject(name).transform;
                node.SetParent(parent, false);
                node.localPosition = at;
                return node;
            }
            void Show(string name, Transform parent, Vector3 at)
            {
                Transform part = Empty(name, parent, at);
                part.localPosition += places[name]; // The meshes are centred; the model file keeps where they belong.
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = meshes[name];
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
            }
            Transform machine = Empty("Machine", crane.transform, Vector3.zero);
            machine.localScale = Vector3.one * CraneScale;
            Transform tracks = Empty("Tracks", machine, Vector3.zero);
            tracks.localRotation = Quaternion.Euler(0f, 90f, 0f); // It drives along the building.
            Show("Crane_Base", tracks, Vector3.zero);
            Transform cab = Empty("Cab", machine, Vector3.zero);
            Show("Crane_Cab", cab, Vector3.zero);
            Transform boom = Empty("Boom", cab, BoomFoot);
            Show("Crane_Boom", boom, -BoomFoot);
            Transform ball = Empty("Ball", crane.transform, Vector3.zero);
            ball.localScale = Vector3.one * CraneScale;
            Bounds round = meshes["Crane_Ball"].bounds;
            // The ball's middle becomes the turning point; the ring on top makes the model higher than the ball.
            Show("Crane_Ball", ball, new Vector3(0f, -round.min.y - BallRadius, 0f) - places["Crane_Ball"]);
            var cable = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cable.name = "Cable";
            Object.DestroyImmediate(cable.GetComponent<Collider>());
            cable.transform.SetParent(crane.transform, false);
            cable.GetComponent<MeshRenderer>().sharedMaterial = LookDevBuilder.Lit($"{MachineFolder}/Cable.mat", LookDevBuilder.Hex(0x3B3F42), 0.4f, 0.4f);
            crane.Initialise(cab, boom, ball, cable.transform, BoomLength * CraneScale, BallRadius * CraneScale, BallHook * CraneScale);
            return crane;
        }
    }
}
