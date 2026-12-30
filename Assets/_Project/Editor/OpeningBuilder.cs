using System.Linq;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rebuild.EditorTools
{
    /// <summary>Builds the opening: the ruined city at night, the truck, and the one window that is lit.</summary>
    public static class OpeningBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Opening.unity";
        // The pane left of the bakery's door, as the city model has it: full size, from the building's origin.
        // It lies just in front of the dark glass and behind the bars and planks.
        private static readonly Vector3 Window = new Vector3(2.625f, 1.1f, 2.897f);
        private static readonly Vector2 WindowSize = new Vector2(1.45f, 1.6f);

        [MenuItem("RE:BUILD/Opening/Build")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            int renderer = LookDevBuilder.ConfigureRenderer();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            var reach = new SerializedObject(camera);
            reach.FindProperty("distance").floatValue = 45f;
            reach.ApplyModifiedPropertiesWithoutUndo();
            Atmosphere night = StreetBuilder.CreateAtmosphere(StreetBuilder.NightLook, StreetBuilder.DawnLook, "Restored");
            StreetBuilder.CreateSky(camera.transform);
            CityPlace bakery = CityBuilder.CreateCity(out CityGround _).First(p => p.Id == "bakery");
            const float scale = CityBuilder.Scale;
            Vector3 home = bakery.transform.position;

            (Transform truck, Transform[] axles, Light[] lamps) = TruckBuilder.Create(scale);
            truck.SetPositionAndRotation(new Vector3(home.x, 0.01f, home.z + 8.2f * scale), Quaternion.LookRotation(Vector3.left));

            GameObject window = GameObject.CreatePrimitive(PrimitiveType.Quad);
            window.name = "Lit window";
            Object.DestroyImmediate(window.GetComponent<Collider>());
            window.transform.SetPositionAndRotation(home + Window * scale, Quaternion.Euler(0f, 180f, 0f));
            window.transform.localScale = new Vector3(WindowSize.x, WindowSize.y, 1f) * scale;
            var glass = window.GetComponent<MeshRenderer>();
            glass.sharedMaterial = CastBuilder.WindowMaterial();
            glass.shadowCastingMode = ShadowCastingMode.Off;
            var light = new GameObject("Window light").AddComponent<Light>();
            light.transform.position = window.transform.position + new Vector3(0f, 0.02f, 1.1f * scale);
            light.type = LightType.Point;
            light.color = LookDevBuilder.Hex(0xFFB45E);
            light.range = 7f * scale;
            light.shadows = LightShadows.None;

            var game = new GameObject("Game").AddComponent<OpeningGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = StreetBuilder.CreateArt();
            fields.FindProperty("cast").objectReferenceValue = CastBuilder.Load();
            fields.FindProperty("view").objectReferenceValue = camera;
            fields.FindProperty("night").objectReferenceValue = night;
            fields.FindProperty("truck").objectReferenceValue = truck;
            Fill(fields.FindProperty("wheels"), axles);
            Fill(fields.FindProperty("headlights"), lamps);
            fields.FindProperty("window").objectReferenceValue = glass;
            fields.FindProperty("windowLight").objectReferenceValue = light;
            fields.FindProperty("bakery").vector3Value = home;
            fields.ApplyModifiedPropertiesWithoutUndo();
            night.Blend(0f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            StreetBuilder.Include(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("CITY opening built.");
        }

        private static void Fill(SerializedProperty list, Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
