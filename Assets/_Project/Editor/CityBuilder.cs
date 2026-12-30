using System;
using System.Collections.Generic;
using System.IO;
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
    /// Builds the City scene from Data/city.json and the city models. Safe to run again.
    /// Command line: -executeMethod Rebuild.EditorTools.CityBuilder.Build
    /// </summary>
    public static class CityBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/City.unity";
        private const string CityFolder = "Assets/_Project/Art/City", PlanPath = "Assets/_Project/Resources/CityPlan.asset", LayoutPath = "Assets/_Project/Data/city.json";
        /// <summary>The city stands at a quarter of its size, so that the street's camera, light and shadows fit it.</summary>
        internal const float Scale = 0.25f;
        private static readonly string[] States = { "Ruined", "Restored" }, Grounds = { "CityGround", "CityOutskirts" };

        [Serializable]
        private sealed class Layout
        {
            [Serializable]
            public sealed class Place
            {
                public string id = null, work = null;
                public float x = 0f, z = 0f;
                public string[] opensAfter = null;
            }

            public Place[] places = null;
        }

        [MenuItem("RE:BUILD/City/Build")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            foreach (string state in States) AssetDatabase.ImportAsset($"{CityFolder}/City_{state}.fbx", ImportAssetOptions.ForceUpdate);
            foreach (string state in States) StreetBuilder.ImportSet(CityFolder, "City_" + state, 2048);
            foreach (string set in Grounds)
                foreach (string state in States) StreetBuilder.ImportSet(CityFolder, $"{set}_{state}", 2048);
            Layout layout = JsonUtility.FromJson<Layout>(File.ReadAllText(LayoutPath));
            var plan = ProjectSetup.LoadOrCreate(PlanPath, ScriptableObject.CreateInstance<CityPlan>);
            plan.places = layout.places.Select(p => new CityPlan.Place { id = p.id, work = (WorkKind)Enum.Parse(typeof(WorkKind), p.work), opensAfter = p.opensAfter }).ToArray();
            _ = new City(plan.Sites()); // Fails here when a place could never open.
            EditorUtility.SetDirty(plan);
            AssetDatabase.SaveAssets();
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("CITY scene built.");
        }

        [MenuItem("RE:BUILD/City/Open")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }

        private static void CreateScene()
        {
            int renderer = LookDevBuilder.ConfigureRenderer();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            Atmosphere atmosphere = StreetBuilder.CreateAtmosphere();
            var reach = new SerializedObject(camera);
            reach.FindProperty("distance").floatValue = 45f;
            reach.ApplyModifiedPropertiesWithoutUndo();
            StreetBuilder.CreateSky(camera.transform);

            List<CityPlace> places = CreateCity(out CityGround ground);
            var game = new GameObject("Game").AddComponent<CityGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = StreetBuilder.CreateArt();
            fields.FindProperty("cityCamera").objectReferenceValue = camera;
            fields.FindProperty("atmosphere").objectReferenceValue = atmosphere;
            fields.FindProperty("ground").objectReferenceValue = ground;
            fields.FindProperty("cast").objectReferenceValue = CastBuilder.Load();
            SerializedProperty list = fields.FindProperty("places");
            list.arraySize = places.Count;
            for (int i = 0; i < places.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = places[i];
            fields.ApplyModifiedPropertiesWithoutUndo();

            atmosphere.Blend(0f);
            camera.Place(places[0].transform.position, 9f);
            Transform bakery = places.First(p => p.Id == "bakery").transform, shop = places.First(p => p.Id == "repair_shop").transform;
            if (camera.View.WorldToViewportPoint(bakery.position).x > camera.View.WorldToViewportPoint(shop.position).x) throw new BuildFailedException("The city is mirrored: the bakery belongs left of the repair shop.");
            EditorSceneManager.SaveScene(scene, ScenePath);
            StreetBuilder.Include(ScenePath);
        }

        /// <summary>The ground and all places, ruined, with everything needed to restore them.</summary>
        internal static List<CityPlace> CreateCity(out CityGround ground)
        {
            var root = new GameObject("City").transform;
            root.localScale = Vector3.one * Scale;
            ground = new GameObject("Ground").AddComponent<CityGround>();
            ground.transform.SetParent(root, false);
            Dictionary<string, MeshFilter>[] models = States.Select(s => StreetBuilder.Load<GameObject>($"{CityFolder}/City_{s}.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name)).ToArray();
            var still = new Material[States.Length];
            var moving = new Material[States.Length];
            for (int i = 0; i < States.Length; i++)
            {
                foreach (string set in Grounds) CreateGround(ground.transform, set, States[i]);
                still[i] = StreetBuilder.Load<Material>($"{CityFolder}/City_{States[i]}.mat");
                moving[i] = StreetBuilder.Moving("City_" + States[i], still[i], i == 0);
            }

            var places = new List<CityPlace>();
            foreach (Layout.Place spot in JsonUtility.FromJson<Layout>(File.ReadAllText(LayoutPath)).places)
            {
                var place = new GameObject(spot.id).AddComponent<CityPlace>();
                place.transform.SetParent(root, false);
                // Blender's x and y become -x and -z here: fronts look to +z, towards the camera.
                place.transform.localPosition = new Vector3(-spot.x, 0f, -spot.z);
                var parts = new MeshRenderer[States.Length];
                for (int i = 0; i < States.Length; i++)
                {
                    string name = $"{spot.id}_{States[i]}";
                    if (!models[i].TryGetValue(name, out MeshFilter source)) throw new BuildFailedException($"City_{States[i]}.fbx has no '{name}'.");
                    Bounds box = source.sharedMesh.bounds;
                    if (new Vector2(box.center.x, box.center.z).magnitude > 3f || Mathf.Abs(box.min.y) > 0.6f) throw new BuildFailedException($"'{name}' does not stand on its own origin: {box}.");
                    var part = new GameObject(States[i], typeof(MeshFilter), typeof(MeshRenderer));
                    part.transform.SetParent(place.transform, false);
                    part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    parts[i] = part.GetComponent<MeshRenderer>();
                    parts[i].sharedMaterial = still[i];
                    if (i == 1)
                    {
                        // One box for the finger, whichever model stands there.
                        var touch = place.gameObject.AddComponent<BoxCollider>();
                        touch.center = box.center;
                        touch.size = box.size;
                    }
                }
                place.Initialise(spot.id, parts[0], parts[1], moving[0], moving[1]);
                place.Show(false);
                places.Add(place);
            }
            return places;
        }

        private static void CreateGround(Transform parent, string set, string state)
        {
            MeshFilter source = StreetBuilder.Load<GameObject>($"{CityFolder}/{set}_{state}.fbx").GetComponentInChildren<MeshFilter>();
            var part = new GameObject(set + state, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            Shader shader = StreetBuilder.Load<Shader>("Assets/_Project/Art/Shaders/CityGround.shader");
            Material material = StreetBuilder.Load<Material>($"{CityFolder}/{set}_{state}.mat");
            material.shader = shader;
            material.SetFloat("_After", state == "Restored" ? 1f : 0f);
            EditorUtility.SetDirty(material);
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            Debug.Log($"CITY {set} {state}: {source.sharedMesh.GetIndexCount(0) / 3} triangles, {source.sharedMesh.bounds}");
        }
    }
}
