using System.Linq;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Rebuild.EditorTools
{
    /// <summary>Builds the start of the game: the boot scene and the main menu in front of the bakery at dusk.</summary>
    public static class MenuBuilder
    {
        private const string BootPath = "Assets/_Project/Scenes/Boot.unity", MenuPath = "Assets/_Project/Scenes/Menu.unity";

        [MenuItem("RE:BUILD/Menu/Build")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            int renderer = LookDevBuilder.ConfigureRenderer();
            var boot = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var dark = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            dark.clearFlags = CameraClearFlags.SolidColor;
            dark.backgroundColor = new Color(0.07f, 0.1f, 0.09f);
            new GameObject("Boot").AddComponent<Boot>();
            EditorSceneManager.SaveScene(boot, BootPath);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            Atmosphere dusk = StreetBuilder.CreateAtmosphere(StreetBuilder.DuskLook, StreetBuilder.RestoredLook, "Restored");
            StreetBuilder.CreateSurroundings(camera.transform);
            GameObject bakery = StreetBuilder.CreateRuinedBakery(new GameObject("Bakery").transform);
            (Transform truck, Transform[] _, Light[] lamps) = TruckBuilder.Create(1f);
            truck.SetPositionAndRotation(new Vector3(-2.4f, StreetBuilder.PavementHeight, 8.9f), Quaternion.LookRotation(new Vector3(-1f, 0f, 0.05f)));
            Cast cast = CastBuilder.Load();
            foreach ((string name, Vector3 at, float turn) in new[] { ("Marta", new Vector3(1.9f, 0f, 6.3f), 200f), ("Theo", new Vector3(0.6f, 0f, 6.5f), 160f) })
            {
                var figure = (Figure)PrefabUtility.InstantiatePrefab(cast[name].figure);
                figure.transform.SetPositionAndRotation(new Vector3(at.x, StreetBuilder.PavementHeight + 0.02f, at.z), Quaternion.Euler(0f, turn, 0f));
                figure.transform.localScale = Vector3.one * 1.15f;
            }
            var warm = new GameObject("Bakery light").AddComponent<Light>();
            warm.type = LightType.Point;
            warm.color = LookDevBuilder.Hex(0xFFB45E);
            warm.range = 7f;
            warm.transform.position = new Vector3(1.6f, 1.7f, 4.6f);
            warm.shadows = LightShadows.None;

            var game = new GameObject("Game").AddComponent<MenuGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = StreetBuilder.CreateArt();
            fields.FindProperty("view").objectReferenceValue = camera;
            fields.FindProperty("dusk").objectReferenceValue = dusk;
            SerializedProperty list = fields.FindProperty("lamps");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = warm;
            fields.ApplyModifiedPropertiesWithoutUndo();
            dusk.Blend(0f);
            camera.Place(new Vector3(0.9f, 1.1f, 3.2f), 11.5f);
            EditorSceneManager.SaveScene(scene, MenuPath);
            StreetBuilder.Include(MenuPath);
            // The game starts with the first scene of this list.
            EditorBuildSettings.scenes = EditorBuildSettings.scenes.Where(s => s.path != BootPath).Prepend(new EditorBuildSettingsScene(BootPath, true)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("CITY menu built.");
        }

        [MenuItem("RE:BUILD/Play from the start")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(BootPath);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }
    }
}
