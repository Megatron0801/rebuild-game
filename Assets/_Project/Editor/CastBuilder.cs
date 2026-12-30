using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rebuild.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Rebuild.EditorTools
{
    /// <summary>Joins the parts of every person to a figure that can move, and takes their portraits.</summary>
    public static class CastBuilder
    {
        private const string Folder = "Assets/_Project/Art/Characters", DataPath = "Assets/_Project/Data/Cast.asset";
        private const int PortraitSize = 256;
        private static readonly string[] Names = { "Marta", "Theo", "Rosa", "Emil", "Nadia" };
        // The joints as the model file has them, in Unity's axes. The left hand is on the negative side.
        private static readonly Vector3 Neck = new Vector3(0f, 1.16f, 0f), Shoulder = new Vector3(0.27f, 1.06f, 0f), Hip = new Vector3(0.12f, 0.56f, 0f);

        internal static Cast Load() => StreetBuilder.Load<Cast>(DataPath);

        [MenuItem("RE:BUILD/People/Build")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            StreetBuilder.ImportSet(Folder, "Characters", 2048);
            int renderer = LookDevBuilder.ConfigureRenderer();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var material = StreetBuilder.Load<Material>($"{Folder}/Characters.mat");
            Dictionary<string, MeshFilter> parts = StreetBuilder.Load<GameObject>($"{Folder}/Characters.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name);
            StreetCamera camera = StreetBuilder.CreateCamera(renderer);
            StreetBuilder.CreateAtmosphere().Blend(1f);

            var members = new List<Cast.Member>();
            foreach (string name in Names)
            {
                Figure figure = Assemble(name, parts, material);
                Texture2D portrait = Portrait(name, camera.View);
                if (name == "Rosa") Inside(camera.View);
                Figure prefab = PrefabUtility.SaveAsPrefabAsset(figure.gameObject, $"{Folder}/{name}.prefab").GetComponent<Figure>();
                Object.DestroyImmediate(figure.gameObject);
                members.Add(new Cast.Member { name = name, figure = prefab, portrait = portrait });
            }
            var cast = ProjectSetup.LoadOrCreate(DataPath, ScriptableObject.CreateInstance<Cast>);
            cast.members = members.ToArray();
            EditorUtility.SetDirty(cast);
            AssetDatabase.SaveAssets();
            Debug.Log($"CITY cast of {members.Count} built.");
        }

        private static Figure Assemble(string name, Dictionary<string, MeshFilter> parts, Material material)
        {
            var root = new GameObject(name);
            Transform Joint(string joint, Transform parent, Vector3 at, string part)
            {
                var node = new GameObject(joint).transform;
                node.SetParent(parent, false);
                node.position = at;
                if (!parts.TryGetValue($"{name}_{part}", out MeshFilter source)) throw new BuildFailedException($"Characters.fbx has no '{name}_{part}'.");
                var skin = new GameObject(part, typeof(MeshFilter), typeof(MeshRenderer));
                skin.transform.SetParent(node, false);
                skin.transform.position = source.transform.position; // The model file keeps where each part belongs.
                skin.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                skin.GetComponent<MeshRenderer>().sharedMaterial = material;
                return node;
            }
            Vector3 Left(Vector3 right) => new Vector3(-right.x, right.y, right.z);
            Transform frame = Joint("Frame", root.transform, Vector3.zero, "Body");
            var figure = root.AddComponent<Figure>();
            figure.Initialise(frame, Joint("Neck", frame, Neck, "Head"), Joint("ShoulderLeft", frame, Left(Shoulder), "ArmLeft"), Joint("ShoulderRight", frame, Shoulder, "ArmRight"),
                Joint("HipLeft", root.transform, Left(Hip), "LegLeft"), Joint("HipRight", root.transform, Hip, "LegRight"));
            return figure;
        }

        private static Texture2D Portrait(string name, Camera camera)
        {
            camera.backgroundColor = LookDevBuilder.Hex(0xBFD8D2);
            return Take("Portrait_" + name, camera, new Vector3(0f, 1.37f, 0f), 0.42f);
        }

        /// <summary>Rosa in the light of her oven, for the window of the opening.</summary>
        private static void Inside(Camera camera)
        {
            camera.backgroundColor = LookDevBuilder.Hex(0xFFC063);
            Take("RosaInside", camera, new Vector3(0.18f, 1.05f, 0f), 0.8f);
        }

        internal static Material WindowMaterial()
        {
            Shader shader = StreetBuilder.Load<Shader>("Assets/_Project/Art/Shaders/LitWindow.shader");
            Material material = ProjectSetup.LoadOrCreate($"{Folder}/RosaInside.mat", () => new Material(shader));
            material.SetTexture("_MainTex", StreetBuilder.Load<Texture2D>($"{Folder}/RosaInside.png"));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D Take(string file, Camera camera, Vector3 middle, float size)
        {
            var way = new Vector3(-1.6f, -0.38f, -4.2f);
            camera.transform.SetPositionAndRotation(middle - way, Quaternion.LookRotation(way));
            camera.orthographicSize = size;
            camera.nearClipPlane = 0.5f;
            camera.farClipPlane = 12f;
            var target = new RenderTexture(PortraitSize, PortraitSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            var picture = new Texture2D(PortraitSize, PortraitSize, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, PortraitSize, PortraitSize), 0, 0);
            RenderTexture.active = camera.targetTexture = null;
            string path = $"{Folder}/{file}.png";
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
            AssetDatabase.ImportAsset(path);
            var importer = LookDevBuilder.Importer<TextureImporter>(path);
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = PortraitSize;
            importer.SaveAndReimport();
            return StreetBuilder.Load<Texture2D>(path);
        }
    }
}
