using System.IO;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rebuild.EditorTools
{
    /// <summary>Creates the assets, scene and player settings the prototype needs. Safe to run again.</summary>
    public static class ProjectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        private const string ArtFolder = "Assets/_Project/Art";

        // A placeholder. The real id becomes permanent with the first Google Play upload.
        private const string ApplicationId = "com.rebuildgame.prototype";

        [MenuItem("RE:BUILD/Set up project")]
        public static void Run()
        {
            Directory.CreateDirectory(ArtFolder);
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            ConfigurePipeline();
            ArtLibrary art = CreateArt();
            CreateScene(art);
            ConfigurePlayer();
            AssetDatabase.SaveAssets();
            if (!art.emissive.IsKeywordEnabled("_EMISSION")) throw new BuildFailedException("The emissive material lost its emission.");
            Debug.Log("RE:BUILD project setup finished.");
        }

        private static void ConfigurePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Mobile_RPAsset.asset");
            var settings = new SerializedObject(pipeline);
            // The orthographic camera stands 40 units back, so shadows must reach past that.
            settings.FindProperty("m_ShadowDistance").floatValue = 70f;
            settings.FindProperty("m_MainLightShadowmapResolution").intValue = 2048;
            settings.FindProperty("m_ShadowCascadeCount").intValue = 1;
            settings.FindProperty("m_MSAA").intValue = 4;
            settings.FindProperty("m_RenderScale").floatValue = 1f;
            settings.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
        }

        private static ArtLibrary CreateArt()
        {
            var art = LoadOrCreate($"{ArtFolder}/ArtLibrary.asset", ScriptableObject.CreateInstance<ArtLibrary>);
            art.opaque = Surface("Opaque", "Universal Render Pipeline/Lit", 0.25f);
            art.transparent = Surface("Transparent", "Universal Render Pipeline/Lit", 0.9f);
            MakeTransparent(art.transparent);
            art.emissive = Surface("Emissive", "Universal Render Pipeline/Lit", 0.4f);
            // URP keeps the emission keyword only on materials that are flagged as directly emissive.
            art.emissive.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            art.emissive.SetColor("_EmissionColor", Color.white);
            art.emissive.EnableKeyword("_EMISSION");
            art.particle = Surface("Particle", "Universal Render Pipeline/Particles/Unlit", 0f);
            art.font = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Fonts/Inter-SemiBold.otf");
            if (art.font == null) throw new BuildFailedException("The interface font is missing.");
            EditorUtility.SetDirty(art);
            return art;
        }

        private static Material Surface(string name, string shaderName, float smoothness)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new BuildFailedException($"Shader '{shaderName}' is missing.");
            Material material = LoadOrCreate($"{ArtFolder}/{name}.mat", () => new Material(shader));
            material.shader = shader;
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static void MakeTransparent(Material material)
        {
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        internal static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
        {
            var found = AssetDatabase.LoadAssetAtPath<T>(path);
            if (found != null) return found;
            T made = create();
            AssetDatabase.CreateAsset(made, path);
            return made;
        }

        private static void CreateScene(ArtLibrary art)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
            var sun = new GameObject("Sun", typeof(Light));
            var light = sun.GetComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.shadowStrength = 0.75f;
            sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var director = new GameObject("Game", typeof(GameDirector));
            var fields = new SerializedObject(director.GetComponent<GameDirector>());
            fields.FindProperty("art").objectReferenceValue = art;
            fields.FindProperty("sun").objectReferenceValue = light;
            fields.FindProperty("mainCamera").objectReferenceValue = camera.GetComponent<Camera>();
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "REBUILD";
            PlayerSettings.productName = "RE:BUILD";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.Android.bundleVersionCode = 1;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            // Google Play requires API 36 for new apps since 31 August 2026.
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.colorSpace = ColorSpace.Linear;
        }
    }
}
