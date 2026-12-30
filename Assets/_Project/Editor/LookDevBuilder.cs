using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace Rebuild.EditorTools
{
    /// <summary>
    /// Builds the bakery's look-development scene from the exported models and takes its pictures.
    /// Safe to run again. Command line: -executeMethod Rebuild.EditorTools.LookDevBuilder.BuildAndCapture
    /// </summary>
    public static class LookDevBuilder
    {
        internal const string BakeryFolder = "Assets/_Project/Art/Buildings/Bakery";
        internal const string SharedFolder = "Assets/_Project/Art/Buildings/Shared";
        internal const string LookFolder = "Assets/_Project/Art/LookDev";
        private const string ScenePath = "Assets/_Project/Scenes/LookDev_Bakery.unity";
        private const string PipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        private const string RendererPath = "Assets/Settings/LookDev_Renderer.asset";
        private const int Width = 1080, Height = 1920;

        [MenuItem("RE:BUILD/Look dev/Build bakery scene and capture")]
        public static void BuildAndCapture()
        {
            Build();
            Capture();
        }

        [MenuItem("RE:BUILD/Look dev/Build bakery scene")]
        public static void Build()
        {
            foreach (string folder in new[] { SharedFolder, LookFolder }) Directory.CreateDirectory(folder);
            foreach (string state in new[] { "Ruined", "Restored" })
            {
                ImportTexture($"{BakeryFolder}/Bakery_{state}_Color.png", false);
                ImportTexture($"{BakeryFolder}/Bakery_{state}_Normal.png", true);
                ImportModel($"{BakeryFolder}/Bakery_{state}.fbx");
            }
            CreateScene(ConfigureRenderer());
            AssetDatabase.SaveAssets();
            Debug.Log("LOOKDEV scene built.");
        }

        // Import settings

        internal static void ImportTexture(string path, bool normal, int size = 2048)
        {
            var importer = Importer<TextureImporter>(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !normal;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.maxTextureSize = size;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
            {
                name = "Android", overridden = true, maxTextureSize = size, format = TextureImporterFormat.ASTC_6x6
            });
            importer.SaveAndReimport();
        }

        /// <summary>The models are built in metres, so they keep their size: a door is 2.4 m tall.</summary>
        internal static void ImportModel(string path)
        {
            var importer = Importer<ModelImporter>(path);
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = importer.importLights = importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.isReadable = false;
            importer.SaveAndReimport();
        }

        internal static T Importer<T>(string path) where T : AssetImporter =>
            AssetImporter.GetAtPath(path) as T ?? throw new BuildFailedException($"'{path}' is missing.");

        // Materials

        internal static Material Body(string state)
        {
            Material material = Lit($"{BakeryFolder}/Bakery_{state}_Body.mat", Color.white, 0f, 0.15f);
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BakeryFolder}/Bakery_{state}_Color.png"));
            material.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{BakeryFolder}/Bakery_{state}_Normal.png"));
            material.EnableKeyword("_NORMALMAP");
            // Leaves and grass blades are single faces, so both sides must be drawn.
            material.SetFloat("_Cull", (float)CullMode.Off);
            return material;
        }

        private static Material Glass(string name, Color colour, float smoothness)
        {
            Material material = Lit($"{SharedFolder}/{name}.mat", colour, 0f, smoothness);
            ProjectSetup.MakeTransparent(material);
            return material;
        }

        internal static Material Glowing(string name, Color colour, float metallic, float smoothness, Color emission)
        {
            Material material = Lit($"{SharedFolder}/{name}.mat", colour, metallic, smoothness);
            // URP keeps the emission keyword only on materials that are flagged as directly emissive.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            material.SetColor("_EmissionColor", emission);
            material.EnableKeyword("_EMISSION");
            return material;
        }

        internal static Material Lit(string path, Color colour, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material material = ProjectSetup.LoadOrCreate(path, () => new Material(shader));
            material.SetColor("_BaseColor", colour);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(material);
            return material;
        }

        // Rendering

        /// <summary>Gives look-dev its own renderer with ambient occlusion, so the prototype's stays as it is.</summary>
        internal static int ConfigureRenderer()
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null)
            {
                AssetDatabase.CopyAsset("Assets/Settings/Mobile_Renderer.asset", RendererPath);
                data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                var occlusion = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                occlusion.name = "ScreenSpaceAmbientOcclusion";
                AssetDatabase.AddObjectToAsset(occlusion, data);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(occlusion, out string _, out long id);
                var renderer = new SerializedObject(data);
                Append(renderer.FindProperty("m_RendererFeatures")).objectReferenceValue = occlusion;
                Append(renderer.FindProperty("m_RendererFeatureMap")).longValue = id;
                renderer.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(data);
            }

            var pipeline = new SerializedObject(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath));
            pipeline.FindProperty("m_SoftShadowsSupported").boolValue = true;
            pipeline.FindProperty("m_SupportsHDR").boolValue = true;
            pipeline.FindProperty("m_MSAA").intValue = 4;
            SerializedProperty list = pipeline.FindProperty("m_RendererDataList");
            int index = 0;
            while (index < list.arraySize && list.GetArrayElementAtIndex(index).objectReferenceValue != data) index++;
            if (index == list.arraySize) Append(list).objectReferenceValue = data;
            pipeline.ApplyModifiedPropertiesWithoutUndo();
            return index;
        }

        private static SerializedProperty Append(SerializedProperty list)
        {
            list.arraySize++;
            return list.GetArrayElementAtIndex(list.arraySize - 1);
        }

        private static VolumeProfile Profile(string name, float exposure, float contrast, float saturation, float bloom)
        {
            VolumeProfile profile = ProjectSetup.LoadOrCreate($"{LookFolder}/{name}.asset", ScriptableObject.CreateInstance<VolumeProfile>);
            foreach (VolumeComponent old in profile.components.Where(c => c != null)) Object.DestroyImmediate(old, true);
            profile.components.Clear();

            var tone = Add<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.Neutral);
            var glow = Add<Bloom>(profile);
            glow.threshold.Override(1.1f);
            glow.intensity.Override(bloom);
            glow.scatter.Override(0.6f);
            var colour = Add<ColorAdjustments>(profile);
            colour.postExposure.Override(exposure);
            colour.contrast.Override(contrast);
            colour.saturation.Override(saturation);
            var vignette = Add<Vignette>(profile);
            vignette.intensity.Override(0.14f);
            vignette.smoothness.Override(0.6f);

            // The cheap half-resolution path: this has to be affordable on a phone.
            var occlusion = new SerializedObject(Add<ScreenSpaceAmbientOcclusionVolumeOverride>(profile));
            Set(occlusion, "m_Mode", p => p.intValue = (int)ScreenSpaceAmbientOcclusionMode.SSAO);
            Set(occlusion, "m_Quality", p => p.intValue = (int)ScreenSpaceAmbientOcclusionQuality.Custom);
            Set(occlusion, "m_Intensity", p => p.floatValue = 1.1f);
            Set(occlusion, "m_Radius", p => p.floatValue = 0.35f);
            Set(occlusion, "m_DirectLightingStrength", p => p.floatValue = 0.2f);
            Set(occlusion, "m_SampleCount", p => p.intValue = (int)ScreenSpaceAmbientOcclusionSampleCount.Medium);
            Set(occlusion, "m_Downsample", p => p.boolValue = true);
            Set(occlusion, "m_BlurQuality", p => p.intValue = (int)ScreenSpaceAmbientOcclusionBlurQuality.High);
            Set(occlusion, "m_DepthSource", p => p.intValue = (int)ScreenSpaceAmbientOcclusionDepthSource.DepthNormals);
            occlusion.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Add<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void Set(SerializedObject component, string field, Action<SerializedProperty> write)
        {
            component.FindProperty(field + ".m_OverrideState").boolValue = true;
            write(component.FindProperty(field + ".m_Value"));
        }

        /// <summary>A soft sky for metal and glass to reflect. Without one they would mirror black.</summary>
        private static Cubemap Sky(string name, Color top, Color horizon, Color ground)
        {
            const int size = 32;
            var sky = new Cubemap(size, TextureFormat.RGBA32, true) { name = name };
            var pixels = new Color[size * size];
            foreach (CubemapFace face in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
            {
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = (x + 0.5f) / size * 2f - 1f, v = 1f - (y + 0.5f) / size * 2f;
                        float up = face == CubemapFace.PositiveY ? 1f : face == CubemapFace.NegativeY ? -1f : v;
                        float height = up / Mathf.Sqrt(1f + u * u + v * v);
                        pixels[y * size + x] = Color.Lerp(horizon, height > 0f ? top : ground, Mathf.SmoothStep(0f, 1f, Mathf.Abs(height) * 1.6f));
                    }
                sky.SetPixels(pixels, face);
            }
            sky.Apply(true);
            string path = $"{LookFolder}/{name}.asset";
            var found = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            if (found == null)
            {
                AssetDatabase.CreateAsset(sky, path);
                return sky;
            }
            EditorUtility.CopySerialized(sky, found);
            Object.DestroyImmediate(sky);
            return found;
        }

        // Scene

        private static void CreateScene(int rendererIndex)
        {
            Material clean = Glass("Glass", new Color(0.62f, 0.8f, 0.9f, 0.32f), 0.9f);
            Material dusty = Glass("GlassDusty", new Color(0.52f, 0.55f, 0.55f, 0.4f), 0.55f);
            Material gold = Glowing("Gold", Hex(0xE8981C), 0.9f, 0.75f, Hex(0xFFC24A).linear * 0.3f);
            // The sun's own highlight burns the gold to lemon yellow. The sky's reflection is enough.
            gold.SetFloat("_SpecularHighlights", 0f);
            gold.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            Material glow = Glowing("Glow", Color.black, 0f, 0.4f, Hex(0xFFD58A).linear * 1.7f);
            Dictionary<string, Material> Materials(string state) => new Dictionary<string, Material>
            {
                ["Body"] = Body(state), ["Glass"] = state == "Ruined" ? dusty : clean, ["Gold"] = gold, ["Glow"] = glow
            };

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            Quaternion angle = Quaternion.Euler(30f, 150f, 0f);
            camera.transform.SetPositionAndRotation(new Vector3(-0.1f, 3.1f, 0.4f) - angle * Vector3.forward * 20f, angle);
            camera.orthographic = true;
            camera.orthographicSize = 18.6f * 0.5f * Height / Width;
            // A tight range: the shadow map is spread over everything between these planes.
            camera.nearClipPlane = 4f;
            camera.farClipPlane = 36f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = camera.allowMSAA = true;
            var extra = camera.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = true;
            extra.dithering = true; // Hides the bands in the plain sky.
            extra.SetRenderer(rendererIndex);

            // Front faces towards +Z: the front catches the sun and the side falls into shade.
            Color cold = Hex(0xAEB3B4), warm = Hex(0xA9BBC6);
            var ruined = new LookDevMood.Mood
            {
                root = Root("Ruined", Materials("Ruined"), Hex(0xD5DEE8), 1.5f, 0.6f, SoftShadowQuality.Medium, Profile("Post_Ruined", 0.15f, 4f, -14f, 0.15f)),
                sky = cold, equator = Hex(0x8C9091), ground = Hex(0x5E5B57), background = cold,
                reflections = Sky("Sky_Ruined", cold, Hex(0xC9CCCC), Hex(0x55524E))
            };
            var restored = new LookDevMood.Mood
            {
                root = Root("Restored", Materials("Restored"), Hex(0xFFE2B8), 2f, 0.95f, SoftShadowQuality.Low, Profile("Post_Restored", 0.15f, 14f, 0f, 0.35f)),
                sky = warm, equator = Hex(0x9A9C96), ground = Hex(0x7A6B58), background = warm,
                reflections = Sky("Sky_Restored", Hex(0x9CC4DE), Hex(0xFFF0D8), Hex(0x86755F))
            };
            var mood = new GameObject("Mood").AddComponent<LookDevMood>();
            mood.Initialise(camera, ruined, restored);
            mood.Show(true);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static GameObject Root(string state, Dictionary<string, Material> materials, Color sunColour, float sunIntensity, float shadow, SoftShadowQuality softness, VolumeProfile profile)
        {
            var root = new GameObject(state);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{BakeryFolder}/Bakery_{state}.fbx"), root.transform);
            foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>())
            {
                string kind = part.GetComponent<MeshFilter>().sharedMesh.name.Split('_').Last();
                if (!materials.TryGetValue(kind, out Material material)) throw new BuildFailedException($"No material for '{kind}'.");
                part.sharedMaterial = material;
                if (kind == "Glass" || kind == "Glow") part.shadowCastingMode = ShadowCastingMode.Off;
                Debug.Log($"LOOKDEV {state} {kind}: bounds {part.bounds.size:F2} centre {part.bounds.center:F2}");
            }

            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.transform.SetParent(root.transform, false);
            sun.transform.rotation = Quaternion.Euler(40f, 208f, 0f);
            sun.type = LightType.Directional;
            sun.color = sunColour;
            sun.intensity = sunIntensity;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = shadow;
            var settings = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            settings.softShadowQuality = softness;
            // The pipeline's bias swallows the shadows of thin things such as the lamp post.
            settings.usePipelineSettings = false;
            sun.shadowBias = 0.5f;
            sun.shadowNormalBias = 0.25f;

            var volume = new GameObject("Post", typeof(Volume)).GetComponent<Volume>();
            volume.transform.SetParent(root.transform, false);
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return root;
        }

        internal static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        // Pictures and numbers

        /// <summary>Shows the bakery in the Game view. Pressing Play stays in this scene.</summary>
        [MenuItem("RE:BUILD/Look dev/Open bakery scene")]
        public static void Open() => EditorApplication.delayCall += () =>
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(Width, Height, "Look dev portrait");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            Debug.Log("LOOKDEV opened " + ScenePath);
        };

        [MenuItem("RE:BUILD/Look dev/Capture bakery")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene(ScenePath);
            ShaderUtil.allowAsyncCompilation = false; // Otherwise objects are missing until their shaders are ready.
            var mood = Object.FindAnyObjectByType<LookDevMood>();
            var target = new RenderTexture(Width, Height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            Directory.CreateDirectory("docs/screenshots");
            mood.View.targetTexture = target;
            foreach (bool restored in new[] { false, true })
            {
                mood.Show(restored);
                string state = restored ? "restored" : "ruined";
                // The first frames compile shaders and fill the volume stack.
                for (int i = 0; i < 4; i++) mood.View.Render();
                File.WriteAllBytes($"docs/screenshots/lookdev_{state}.png", Read(target, Width, Height).EncodeToPNG());
                ReportContent(state);
                ReportOcclusionCost(mood.View, target, state);
            }
            mood.View.targetTexture = null;
            target.Release();
        }

        private static Texture2D Read(RenderTexture source, int width, int height)
        {
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = source;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = before;
            return picture;
        }

        private static void ReportContent(string state)
        {
            long triangles = 0, textureBytes = 0;
            var textures = new HashSet<Texture>();
            foreach (MeshRenderer part in Object.FindObjectsByType<MeshRenderer>())
            {
                Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                long count = (long)mesh.GetIndexCount(0) / 3;
                triangles += count;
                Debug.Log($"LOOKDEV {state} {mesh.name}: {count} triangles, {mesh.vertexCount} vertices");
                foreach (string slot in new[] { "_BaseMap", "_BumpMap" })
                    if (part.sharedMaterial.GetTexture(slot) is Texture texture && textures.Add(texture)) textureBytes += Profiler.GetRuntimeMemorySizeLong(texture);
            }
            Debug.Log($"LOOKDEV {state} model: {triangles} triangles, {textures.Count} textures, {textureBytes / 1048576f:F1} MB in the editor");
        }

        private static void ReportOcclusionCost(Camera view, RenderTexture target, string state)
        {
            Object.FindAnyObjectByType<Volume>().sharedProfile.TryGet(out ScreenSpaceAmbientOcclusionVolumeOverride occlusion);
            var times = new double[2];
            for (int round = 0; round < 6; round++)
            {
                occlusion.active = round % 2 == 0;
                Finish(view, target, 5);
                var watch = Stopwatch.StartNew();
                Finish(view, target, 60);
                times[round % 2] += watch.Elapsed.TotalMilliseconds / 180.0;
            }
            occlusion.active = true;
            Debug.Log($"LOOKDEV {state} editor frame: {times[0]:F2} ms with SSAO, {times[1]:F2} ms without");
        }

        /// <summary>Renders, then reads a pixel back, which waits until the graphics card is done.</summary>
        private static void Finish(Camera view, RenderTexture target, int frames)
        {
            for (int i = 0; i < frames; i++) view.Render();
            Object.DestroyImmediate(Read(target, 1, 1));
        }
    }
}
