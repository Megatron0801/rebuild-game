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
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace Rebuild.EditorTools
{
    /// <summary>
    /// Builds the first playable street: debris prefabs, the mission and the BakeryStreet scene.
    /// Safe to run again. Command line: -executeMethod Rebuild.EditorTools.StreetBuilder.Build
    /// </summary>
    public static class StreetBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/BakeryStreet.unity";
        private const string DebrisFolder = "Assets/_Project/Art/Debris", PrefabFolder = "Assets/_Project/Prefabs/Debris", PropsFolder = "Assets/_Project/Art/Props", ToolFolder = "Assets/_Project/Prefabs/Props", DataFolder = "Assets/_Project/Data", ShaderFolder = "Assets/_Project/Art/Shaders";

        /// <summary>Where the plain street lies that surrounds every plot.</summary>
        internal const float PavementHeight = -0.17f;

        /// <summary>The containers stand this far in front, so that no piece hides behind them.</summary>
        private const float RowZ = 7f;

        // Amount of scrap and felt weight (1 light, 4 heavy) of each model.
        private static readonly Dictionary<string, (int amount, float mass)> Weights = new Dictionary<string, (int, float)>
        {
            ["Wood_Plank"] = (4, 1.3f), ["Wood_PlankBroken"] = (4, 1.2f), ["Wood_Beam"] = (4, 2.6f), ["Wood_Shutter"] = (4, 1.4f), ["Wood_Crate"] = (4, 2f),
            ["Metal_Pipe"] = (6, 2f), ["Metal_Sheet"] = (6, 1.5f), ["Metal_Girder"] = (6, 4f), ["Metal_Barrel"] = (6, 2.8f), ["Metal_Gutter"] = (6, 1.4f),
            ["Concrete_Slab"] = (6, 3.8f), ["Concrete_Chunk"] = (6, 3.4f), ["Concrete_Block"] = (6, 2.8f), ["Concrete_Quoin"] = (6, 3.6f), ["Concrete_Bricks"] = (6, 3f),
            ["Glass_Shard"] = (4, 1f), ["Glass_Pieces"] = (4, 1f), ["Glass_Window"] = (4, 1.7f), ["Glass_Lantern"] = (4, 1.3f), ["Glass_Jars"] = (4, 1.5f)
        };

        // Dropped in this order in front of the door, so later pieces come to rest on earlier ones.
        private static readonly (string id, string debris, Vector2 at, Vector3 euler)[] BakeryPile =
        {
            ("slab", "Concrete_Slab", new Vector2(0.35f, 4.35f), new Vector3(0, 20, 0)),
            ("quoin", "Concrete_Quoin", new Vector2(-1.35f, 4.5f), new Vector3(0, -25, 0)),
            ("crate", "Wood_Crate", new Vector2(1.75f, 4.5f), new Vector3(0, 12, 0)),
            ("girder", "Metal_Girder", new Vector2(-0.55f, 4.45f), new Vector3(0, 8, 0)),
            ("beam", "Wood_Beam", new Vector2(0.1f, 4.3f), new Vector3(0, -38, 0)),
            ("window", "Glass_Window", new Vector2(1.7f, 4.5f), new Vector3(0, 25, 0)),
            ("pipe", "Metal_Pipe", new Vector2(-0.9f, 4.5f), new Vector3(0, 55, 0)),
            ("shutter", "Wood_Shutter", new Vector2(0.45f, 4.45f), new Vector3(0, -20, 0)),
            ("plank", "Wood_Plank", new Vector2(-0.35f, 4.5f), new Vector3(0, 80, 0)),
            ("lantern", "Glass_Lantern", new Vector2(2.95f, 4.2f), new Vector3(0, 0, 0))
        };

        // Beside the wrecked car, mostly metal, and the way in is narrow.
        private static readonly (string id, string debris, Vector2 at, Vector3 euler)[] ShopPile =
        {
            ("block", "Concrete_Block", new Vector2(-0.3f, 4.5f), new Vector3(0, 10, 0)),
            ("chunk", "Concrete_Chunk", new Vector2(-1.5f, 4.4f), new Vector3(0, 40, 0)),
            ("barrel", "Metal_Barrel", new Vector2(-2.6f, 4.6f), new Vector3(0, 0, 0)),
            ("girder", "Metal_Girder", new Vector2(-0.9f, 4.5f), new Vector3(0, -6, 0)),
            ("sheet", "Metal_Sheet", new Vector2(-0.4f, 4.5f), new Vector3(0, 30, 0)),
            ("crate", "Wood_Crate", new Vector2(-1.6f, 4.5f), new Vector3(0, 15, 0)),
            ("pipe", "Metal_Pipe", new Vector2(-0.6f, 4.6f), new Vector3(0, 75, 0)),
            ("jars", "Glass_Jars", new Vector2(-1.6f, 4.5f), new Vector3(0, 0, 0)),
            ("plank", "Wood_Plank", new Vector2(-0.9f, 4.4f), new Vector3(0, 60, 0)),
            ("window", "Glass_Window", new Vector2(0.4f, 4.2f), new Vector3(0, -15, 0)),
            ("beam", "Wood_Beam", new Vector2(-0.8f, 4.7f), new Vector3(0, 12, 0))
        };

        // Marta's old home: a lot of glass between the heavy things.
        private static readonly (string id, string debris, Vector2 at, Vector3 euler)[] HousePile =
        {
            ("slab", "Concrete_Slab", new Vector2(0.9f, 4.4f), new Vector3(0, -15, 0)),
            ("bricks", "Concrete_Bricks", new Vector2(-1.1f, 4.5f), new Vector3(0, 20, 0)),
            ("crate", "Wood_Crate", new Vector2(2.4f, 4.5f), new Vector3(0, -10, 0)),
            ("shutter", "Wood_Shutter", new Vector2(0.8f, 4.5f), new Vector3(0, 35, 0)),
            ("gutter", "Metal_Gutter", new Vector2(-0.4f, 4.5f), new Vector3(0, 15, 0)),
            ("jars_a", "Glass_Jars", new Vector2(1f, 4.4f), new Vector3(0, 0, 0)),
            ("window", "Glass_Window", new Vector2(-1.1f, 4.5f), new Vector3(0, 10, 0)),
            ("lantern", "Glass_Lantern", new Vector2(2.4f, 4.5f), new Vector3(0, 0, 0)),
            ("plank", "Wood_Plank", new Vector2(-0.3f, 4.6f), new Vector3(0, 50, 0)),
            ("sheet", "Metal_Sheet", new Vector2(0.2f, 4.3f), new Vector3(0, -40, 0)),
            ("beam", "Wood_Beam", new Vector2(-1.9f, 4.4f), new Vector3(0, 70, 0))
        };

        // Broken stalls: long timber lying across each other.
        private static readonly (string id, string debris, Vector2 at, Vector3 euler)[] MarketPile =
        {
            ("quoin", "Concrete_Quoin", new Vector2(1.9f, 4.4f), new Vector3(0, 25, 0)),
            ("crate_a", "Wood_Crate", new Vector2(0.5f, 4.5f), new Vector3(0, 8, 0)),
            ("crate_b", "Wood_Crate", new Vector2(-1f, 4.6f), new Vector3(0, -18, 0)),
            ("block", "Concrete_Block", new Vector2(-2.3f, 4.5f), new Vector3(0, 30, 0)),
            ("beam_a", "Wood_Beam", new Vector2(-0.2f, 4.5f), new Vector3(0, 4, 0)),
            ("pipe", "Metal_Pipe", new Vector2(1.8f, 4.5f), new Vector3(0, 40, 0)),
            ("jars", "Glass_Jars", new Vector2(0.5f, 4.5f), new Vector3(0, 0, 0)),
            ("plank_a", "Wood_Plank", new Vector2(-1f, 4.6f), new Vector3(0, 35, 0)),
            ("sheet", "Metal_Sheet", new Vector2(-2.2f, 4.5f), new Vector3(0, 20, 0)),
            ("pieces", "Glass_Pieces", new Vector2(3f, 4.6f), new Vector3(0, 0, 0)),
            ("plank_b", "Wood_PlankBroken", new Vector2(-0.2f, 4.4f), new Vector3(0, -45, 0)),
            ("barrel", "Metal_Barrel", new Vector2(3f, 4f), new Vector3(0, 0, 0))
        };

        [MenuItem("RE:BUILD/Bakery street/Build")]
        public static void Build()
        {
            foreach (string folder in new[] { PrefabFolder, ToolFolder, DataFolder }) Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            CreateDebris();
            CreateProps();
            CreateScene();
            AssetDatabase.SaveAssets();
            Debug.Log("STREET scene built.");
        }

        [MenuItem("RE:BUILD/Bakery street/Open")]
        public static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            PlayModeWindow.SetViewType(PlayModeWindow.PlayModeViewTypes.GameView);
            PlayModeWindow.SetCustomRenderingResolution(1080, 1920, "Look dev portrait");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            Debug.Log("STREET opened " + ScenePath);
        }

        // Debris

        private static void CreateDebris()
        {
            Material material = ImportSet(DebrisFolder, "Debris");

            var entries = new List<DebrisLibrary.Entry>();
            foreach (MeshFilter source in AssetDatabase.LoadAssetAtPath<GameObject>($"{DebrisFolder}/Debris.fbx").GetComponentsInChildren<MeshFilter>())
            {
                string id = source.sharedMesh.name;
                if (!Weights.TryGetValue(id, out var weight)) throw new BuildFailedException($"No weight is set for '{id}'.");
                if (source.transform.rotation != Quaternion.identity || (source.transform.lossyScale - Vector3.one).magnitude > 0.001f) throw new BuildFailedException($"'{id}' has a turned or scaled root.");
                var piece = new GameObject(id);
                piece.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                piece.AddComponent<MeshRenderer>().sharedMaterial = material;
                var hull = piece.AddComponent<MeshCollider>();
                hull.convex = true;
                hull.sharedMesh = source.sharedMesh;
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(piece, $"{PrefabFolder}/{id}.prefab");
                Object.DestroyImmediate(piece);
                entries.Add(new DebrisLibrary.Entry
                {
                    id = id, kind = (MaterialKind)Enum.Parse(typeof(MaterialKind), id.Split('_')[0]), amount = weight.amount, mass = weight.mass, prefab = prefab
                });
                Debug.Log($"STREET {id}: {source.sharedMesh.GetIndexCount(0) / 3} triangles, {source.sharedMesh.bounds.size:F2} m");
            }
            if (entries.Count != Weights.Count) throw new BuildFailedException($"Expected {Weights.Count} debris models, found {entries.Count}.");
            var library = ProjectSetup.LoadOrCreate($"{DataFolder}/DebrisLibrary.asset", ScriptableObject.CreateInstance<DebrisLibrary>);
            library.entries = entries.ToArray();
            // Movable pieces catch a little more, warmer light than the ruin's own rubble.
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeDirectEmission;
            material.SetTexture("_EmissionMap", material.GetTexture("_BaseMap"));
            material.SetColor("_EmissionColor", new Color(0.34f, 0.27f, 0.19f));
            material.EnableKeyword("_EMISSION");
            Shader rim = Load<Shader>($"{ShaderFolder}/Rim.shader");
            library.rim = ProjectSetup.LoadOrCreate($"{DebrisFolder}/Rim.mat", () => new Material(rim));
            EditorUtility.SetDirty(library);
        }

        /// <summary>Imports a model file with its two textures and returns the one material they share.</summary>
        internal static Material ImportSet(string folder, string name, int size = 1024)
        {
            LookDevBuilder.ImportTexture($"{folder}/{name}_Color.png", false, size);
            LookDevBuilder.ImportTexture($"{folder}/{name}_Normal.png", true, size);
            LookDevBuilder.ImportModel($"{folder}/{name}.fbx");
            Material material = LookDevBuilder.Lit($"{folder}/{name}.mat", Color.white, 0f, 0.25f);
            material.SetTexture("_BaseMap", Load<Texture2D>($"{folder}/{name}_Color.png"));
            material.SetTexture("_BumpMap", Load<Texture2D>($"{folder}/{name}_Normal.png"));
            material.EnableKeyword("_NORMALMAP");
            material.enableInstancing = true;
            return material;
        }

        // Containers, cubes and Bolt

        private static void CreateProps()
        {
            Material material = ImportSet(PropsFolder, "Props");
            Dictionary<string, MeshFilter> models = Load<GameObject>($"{PropsFolder}/Props.fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(m => m.sharedMesh.name);

            // A model whose origin is moved to the middle of its base, so that it can simply be put on the ground.
            GameObject Standing(string id)
            {
                if (!models.TryGetValue(id, out MeshFilter source)) throw new BuildFailedException($"Props.fbx has no '{id}'.");
                Bounds bounds = source.sharedMesh.bounds;
                var root = new GameObject(id);
                var model = new GameObject("Model");
                model.transform.SetParent(root.transform, false);
                model.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                model.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                model.AddComponent<MeshRenderer>().sharedMaterial = material;
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ToolFolder}/{id}.prefab");
                Object.DestroyImmediate(root);
                Debug.Log($"STREET {id}: {source.sharedMesh.GetIndexCount(0) / 3} triangles, {bounds.size:F2} m");
                return prefab;
            }

            string[] kinds = Enum.GetNames(typeof(MaterialKind));
            var tools = ProjectSetup.LoadOrCreate($"{DataFolder}/StreetProps.asset", ScriptableObject.CreateInstance<StreetProps>);
            tools.containers = kinds.Select(k => Standing("Container_" + k)).ToArray();
            tools.cubes = kinds.Select(k => Standing("Cube_" + k)).ToArray();
            Standing("Wheelbarrow");
            tools.bolt = CreateBolt(models["Bolt_Body"].transform.parent.gameObject, material);
            EditorUtility.SetDirty(tools);
        }

        /// <summary>Hangs Bolt's separate parts under joints, so that a script can move them.</summary>
        private static Bolt CreateBolt(GameObject source, Material material)
        {
            const float size = 0.8f;
            var root = new GameObject("Bolt");
            GameObject model = Object.Instantiate(source, root.transform);
            model.transform.SetLocalPositionAndRotation(Vector3.zero, source.transform.localRotation);
            Dictionary<string, MeshRenderer> parts = model.GetComponentsInChildren<MeshRenderer>().ToDictionary(p => p.GetComponent<MeshFilter>().sharedMesh.name);
            Material shining = LookDevBuilder.Glowing("BoltEyes", LookDevBuilder.Hex(0xFFE9A8), 0f, 0.6f, LookDevBuilder.Hex(0xFFC35A) * 1.6f);
            foreach (MeshRenderer part in parts.Values) part.sharedMaterial = part == parts["Bolt_Eyes"] ? shining : material;
            Bounds Of(string part) => parts[part].bounds;
            if (Of("Bolt_Eyes").center.z < Of("Bolt_Head").center.z) throw new BuildFailedException("Bolt does not face forwards.");
            Debug.Log($"STREET Bolt: {parts.Values.Sum(p => p.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0) / 3)} triangles, head {Of("Bolt_Head").min:F2} to {Of("Bolt_Head").max:F2}, tracks from {Of("Bolt_TrackLeft").min:F2}");

            Transform Joint(string name, Transform parent, Vector3 at, params string[] hanging)
            {
                var joint = new GameObject(name).transform;
                joint.SetParent(parent, false);
                joint.position = at;
                foreach (string part in hanging) parts[part].transform.SetParent(joint, true);
                return joint;
            }
            Bounds lidBox = Of("Bolt_Lid"), left = Of("Bolt_ArmLeft"), right = Of("Bolt_ArmRight");
            Transform body = Joint("Body", root.transform, new Vector3(0f, 0.3f, 0f), "Bolt_Body");
            Transform head = Joint("Head", body, new Vector3(0f, 1.02f, 0f), "Bolt_Head");
            Transform eyes = Joint("Eyes", head, Of("Bolt_Eyes").center, "Bolt_Eyes");
            Transform lid = Joint("Lid", head, new Vector3(lidBox.center.x, lidBox.min.y, lidBox.min.z), "Bolt_Lid");
            Transform armLeft = Joint("ArmLeft", body, new Vector3(left.center.x, 0.8f, 0f), "Bolt_ArmLeft");
            Transform armRight = Joint("ArmRight", body, new Vector3(right.center.x, 0.8f, 0f), "Bolt_ArmRight");
            Joint("Tracks", root.transform, Vector3.zero, "Bolt_TrackLeft", "Bolt_TrackRight");
            Object.DestroyImmediate(model);
            root.transform.localScale = Vector3.one * size;

            var fields = new SerializedObject(root.AddComponent<Bolt>());
            foreach ((string name, Transform joint) in new[] { ("body", body), ("head", head), ("eyes", eyes), ("lid", lid), ("armLeft", armLeft), ("armRight", armRight) })
                fields.FindProperty(name).objectReferenceValue = joint;
            fields.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ToolFolder}/Bolt.prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<Bolt>();
        }

        // Mission

        /// <summary>Lets the pile fall with real physics, so nothing floats, and records who lies on whom.</summary>
        private static StreetMission CreateMission(DebrisLibrary library, string file, string missionId, string site, int gold, (string id, string debris, Vector2 at, Vector3 euler)[] pile)
        {
            var mission = ProjectSetup.LoadOrCreate($"{DataFolder}/{file}.asset", ScriptableObject.CreateInstance<StreetMission>);
            mission.id = missionId;
            mission.site = site;
            mission.parts = Parts(library, pile.Select(p => library.Find(p.debris)));
            mission.parSeconds = 7.5f * pile.Length;
            mission.maxWaste = 4;
            mission.gold = gold;
            mission.experience = 120;
            mission.library = library;

            SimulationMode mode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            var lying = new List<(StreetMission.Piece data, Collider shape)>();
            try
            {
                foreach ((string id, string debris, Vector2 at, Vector3 euler) in pile)
                {
                    var body = (GameObject)Object.Instantiate(library.Find(debris).prefab);
                    var shape = body.GetComponent<Collider>();
                    body.transform.rotation = Quaternion.Euler(euler);
                    Physics.SyncTransforms();
                    // Starts just above whatever is already there.
                    float bottom = body.transform.position.y - shape.bounds.min.y;
                    float floor = Physics.BoxCastAll(new Vector3(at.x, 1.9f, at.y), new Vector3(shape.bounds.extents.x, 0.01f, shape.bounds.extents.z) * 0.8f, Vector3.down, Quaternion.identity, 3f)
                        .Where(h => h.collider != shape).Select(h => h.point.y).DefaultIfEmpty(0.2f).Max();
                    body.transform.position = new Vector3(at.x, floor + bottom + 0.05f, at.y);
                    var rigid = body.AddComponent<Rigidbody>();
                    rigid.mass = library.Find(debris).mass * 10f;
                    rigid.angularDamping = 1.5f;
                    for (int i = 0; i < 400; i++) Physics.Simulate(0.01f);
                    if (rigid.linearVelocity.magnitude > 0.02f) Debug.LogWarning($"STREET '{id}' has not come to rest.");
                    Object.DestroyImmediate(rigid);
                    Physics.SyncTransforms();

                    foreach ((StreetMission.Piece below, Collider other) in lying)
                        if (Touches(shape, other)) below.restingUnder = below.restingUnder.Append(id).ToArray();
                    lying.Add((new StreetMission.Piece { id = id, debris = debris, position = body.transform.position, rotation = body.transform.rotation, restingUnder = Array.Empty<string>() }, shape));
                }
                foreach ((StreetMission.Piece piece, Collider shape) in lying)
                    Debug.Log($"STREET pile {piece.id} at {piece.position:F2}, lowest {shape.bounds.min.y:F2}, under [{string.Join(", ", piece.restingUnder)}]");
            }
            finally
            {
                foreach ((StreetMission.Piece _, Collider shape) in lying) Object.DestroyImmediate(shape.gameObject);
                Physics.simulationMode = mode;
            }
            mission.pieces = lying.Select(l => l.data).ToArray();
            // Fails here, not on a player's phone, when the pile cannot be solved.
            _ = new MissionSession(mission.Define());
            EditorUtility.SetDirty(mission);
            return mission;
        }

        /// <summary>
        /// What the walls, windows and roof cost. Sorting well pays for all of them with a little left over;
        /// a careless player is short of something.
        /// </summary>
        private static StreetMission.Part[] Parts(DebrisLibrary library, IEnumerable<DebrisLibrary.Entry> pile)
        {
            int[] units = new int[MaterialKinds.Count];
            foreach (DebrisLibrary.Entry piece in pile) units[(int)piece.kind] += piece.amount;
            for (int i = 0; i < units.Length; i++) units[i] /= Recycler.ScrapPerUnit;
            int wood = units[(int)MaterialKind.Wood], metal = units[(int)MaterialKind.Metal], glass = units[(int)MaterialKind.Glass], concrete = units[(int)MaterialKind.Concrete];
            if (Mathf.Min(wood, metal, glass, concrete) < 3) throw new BuildFailedException("A pile needs all four materials.");
            return new[]
            {
                new StreetMission.Part { id = "walls", stands = 0.42f, gold = 60, wood = wood / 4, concrete = concrete / 2 },
                new StreetMission.Part { id = "windows", stands = 0.68f, gold = 60, glass = glass, metal = metal / 3 },
                new StreetMission.Part { id = "roof", stands = 1f, gold = 80, wood = wood * 5 / 8, metal = metal / 2, concrete = concrete / 3 }
            };
        }

        /// <summary>Whether the upper shape presses on the lower one: lowered a little, it would sink in and be pushed upwards.</summary>
        private static bool Touches(Collider upper, Collider lower)
        {
            Transform a = upper.transform, b = lower.transform;
            return Physics.ComputePenetration(upper, a.position + Vector3.down * 0.03f, a.rotation, lower, b.position, b.rotation, out Vector3 push, out float _) && push.y > 0.3f;
        }

        // Scene

        private static void CreateScene()
        {
            foreach (string state in new[] { "Ruined", "Restored" })
                AssetDatabase.ImportAsset($"{LookDevBuilder.BakeryFolder}/Bakery_{state}.fbx", ImportAssetOptions.ForceUpdate);
            int renderer = LookDevBuilder.ConfigureRenderer();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // Loaded only now: opening a scene unloads assets that nothing uses yet.
            var library = Load<DebrisLibrary>($"{DataFolder}/DebrisLibrary.asset");
            var tools = Load<StreetProps>($"{DataFolder}/StreetProps.asset");
            StreetCamera camera = CreateCamera(renderer);
            Atmosphere atmosphere = CreateAtmosphere();
            CreateSurroundings(camera.transform);

            var building = new GameObject("Bakery").AddComponent<RestorableBuilding>();
            RestorableBuilding.Model ruined = CreateModel("Ruined", building.transform), restored = CreateModel("Restored", building.transform);
            var ground = ruined.body.gameObject.AddComponent<MeshCollider>();
            ground.sharedMesh = ruined.body.GetComponent<MeshFilter>().sharedMesh;
            building.Initialise(ruined, restored, Moving("Gold", Material("Gold"), false), atmosphere, ground);

            restored.root.SetActive(false);
            Physics.SyncTransforms();
            var jobs = new List<StreetGame.Job>
            {
                new StreetGame.Job { mission = CreateMission(library, "Mission_BakeryDoor", "gv_bakery_door", "bakery", 400, BakeryPile), building = building, root = building.gameObject }
            };
            float road = Ground(new Vector3(0f, 0f, RowZ)), corner = Ground(new Vector3(-5.2f, 0f, 6.4f));
            var row = new GameObject("Containers").transform;
            row.SetPositionAndRotation(new Vector3(-0.55f, road, RowZ), Quaternion.identity);
            var spot = new GameObject("BoltSpot").transform;
            spot.SetPositionAndRotation(new Vector3(-5.2f, corner, 6.4f), Quaternion.Euler(0f, -12f, 0f));
            Debug.Log($"STREET road at {road:F2}, corner at {corner:F2}");

            building.gameObject.SetActive(false);
            foreach ((string site, int gold, (string, string, Vector2, Vector3)[] pile) in new[] { ("repair_shop", 420, ShopPile), ("corner_house", 440, HousePile), ("market", 460, MarketPile) })
            {
                RestorableBuilding other = CreateCityBuilding(site, atmosphere);
                Physics.SyncTransforms();
                jobs.Add(new StreetGame.Job { mission = CreateMission(library, "Mission_" + site, "gv_" + site, site, gold, pile), building = other, root = other.gameObject });
                other.gameObject.SetActive(false);
            }
            building.gameObject.SetActive(true);

            var game = new GameObject("Game").AddComponent<StreetGame>();
            var fields = new SerializedObject(game);
            fields.FindProperty("art").objectReferenceValue = CreateArt();
            SerializedProperty list = fields.FindProperty("jobs");
            list.arraySize = jobs.Count;
            for (int i = 0; i < jobs.Count; i++)
            {
                SerializedProperty job = list.GetArrayElementAtIndex(i);
                job.FindPropertyRelative("mission").objectReferenceValue = jobs[i].mission;
                job.FindPropertyRelative("building").objectReferenceValue = jobs[i].building;
                job.FindPropertyRelative("root").objectReferenceValue = jobs[i].root;
            }
            fields.FindProperty("streetCamera").objectReferenceValue = camera;
            fields.FindProperty("containerRow").objectReferenceValue = row;
            fields.FindProperty("boltSpot").objectReferenceValue = spot;
            fields.FindProperty("tools").objectReferenceValue = tools;
            fields.ApplyModifiedPropertiesWithoutUndo();

            restored.root.SetActive(false);
            atmosphere.Blend(0f);
            camera.Place(new Vector3(1.25f, 1.6f, 1.9f), 8.9f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Include(ScenePath);
        }

        /// <summary>Puts a scene into the build.</summary>
        internal static void Include(string scene)
        {
            if (EditorBuildSettings.scenes.All(s => s.path != scene))
                EditorBuildSettings.scenes = EditorBuildSettings.scenes.Append(new EditorBuildSettingsScene(scene, true)).ToArray();
        }

        /// <summary>A house from the city's own models, in full size on a plain pavement.</summary>
        internal static RestorableBuilding CreateCityBuilding(string site, Atmosphere atmosphere, bool ruinIsGone = false)
        {
            const string folder = "Assets/_Project/Art/City";
            var building = new GameObject(site).AddComponent<RestorableBuilding>();
            RestorableBuilding.Model Model(string state)
            {
                MeshFilter source = Load<GameObject>($"{folder}/City_{state}.fbx").GetComponentsInChildren<MeshFilter>().First(m => m.sharedMesh.name == $"{site}_{state}");
                var root = new GameObject(state, typeof(MeshFilter), typeof(MeshRenderer));
                root.transform.SetParent(building.transform, false);
                root.transform.localPosition = Vector3.up * PavementHeight;
                root.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                var body = root.GetComponent<MeshRenderer>();
                Material still = Load<Material>($"{folder}/City_{state}.mat");
                body.sharedMaterial = still;
                return new RestorableBuilding.Model { root = root, body = body, moving = Moving("City_" + state, still, state == "Ruined") };
            }
            RestorableBuilding.Model ruined = Model("Ruined"), restored = Model("Restored");
            restored.root.SetActive(false);
            var floor = new GameObject("Pavement").AddComponent<BoxCollider>();
            floor.transform.SetParent(building.transform, false);
            floor.center = new Vector3(0f, PavementHeight - 0.5f, 3f);
            floor.size = new Vector3(30f, 1f, 16f);
            building.Initialise(ruined, restored, null, atmosphere, floor, ruinIsGone);
            ruined.root.SetActive(!ruinIsGone);
            return building;
        }

        private static float Ground(Vector3 at)
        {
            if (!Physics.Raycast(new Vector3(at.x, 1.8f, at.z), Vector3.down, out RaycastHit hit, 5f)) throw new BuildFailedException($"There is no ground at {at}.");
            return hit.point.y;
        }

        internal static StreetCamera CreateCamera(int renderer)
        {
            var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
            camera.transform.rotation = Quaternion.Euler(30f, 150f, 0f);
            camera.orthographic = true;
            camera.nearClipPlane = 1f;
            camera.farClipPlane = 38f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowHDR = camera.allowMSAA = true;
            var extra = camera.GetUniversalAdditionalCameraData();
            extra.renderPostProcessing = extra.dithering = true;
            extra.SetRenderer(renderer);
            var street = camera.gameObject.AddComponent<StreetCamera>();
            var fields = new SerializedObject(street);
            fields.FindProperty("view").objectReferenceValue = camera;
            fields.ApplyModifiedPropertiesWithoutUndo();
            return street;
        }

        // The light of every hour that the game shows. Ruined has a clearer key and darker shade than the look-development scene.
        internal static Atmosphere.Look RuinedLook => new Atmosphere.Look
        {
            sun = LookDevBuilder.Hex(0xE3E8EE), sunIntensity = 2.5f, shadow = 0.85f, sky = LookDevBuilder.Hex(0x9AA6B2), equator = LookDevBuilder.Hex(0x79828A), ground = LookDevBuilder.Hex(0x4E4E50),
            skyTop = LookDevBuilder.Hex(0x7F8E9C), haze = LookDevBuilder.Hex(0xB4BCC1), lawn = LookDevBuilder.Hex(0x54543C), paving = LookDevBuilder.Hex(0x545452), road = LookDevBuilder.Hex(0x3A3F47), reflections = Load<Cubemap>($"{LookDevBuilder.LookFolder}/Sky_Ruined.asset")
        };

        internal static Atmosphere.Look RestoredLook => new Atmosphere.Look
        {
            sun = LookDevBuilder.Hex(0xFFE2B8), sunIntensity = 2f, shadow = 0.95f, sky = LookDevBuilder.Hex(0xA9BBC6), equator = LookDevBuilder.Hex(0x9A9C96), ground = LookDevBuilder.Hex(0x7A6B58),
            skyTop = LookDevBuilder.Hex(0x8DB4CF), haze = LookDevBuilder.Hex(0xD9DED8), lawn = LookDevBuilder.Hex(0x55793A), paving = LookDevBuilder.Hex(0xA79F8E), road = LookDevBuilder.Hex(0x55534F), reflections = Load<Cubemap>($"{LookDevBuilder.LookFolder}/Sky_Restored.asset")
        };

        internal static Atmosphere.Look NightLook => new Atmosphere.Look
        {
            sun = LookDevBuilder.Hex(0x7F9CD6), sunIntensity = 0.55f, shadow = 0.8f, sky = LookDevBuilder.Hex(0x26324C), equator = LookDevBuilder.Hex(0x1C2538), ground = LookDevBuilder.Hex(0x10141E),
            skyTop = LookDevBuilder.Hex(0x0B1322), haze = LookDevBuilder.Hex(0x1D2A40), lawn = LookDevBuilder.Hex(0x15191C), paving = LookDevBuilder.Hex(0x1B2029), road = LookDevBuilder.Hex(0x12161F), reflections = Load<Cubemap>($"{LookDevBuilder.LookFolder}/Sky_Ruined.asset"), dark = 0.85f
        };

        internal static Atmosphere.Look DawnLook => new Atmosphere.Look
        {
            sun = LookDevBuilder.Hex(0xFFC18A), sunIntensity = 2.1f, shadow = 0.8f, sky = LookDevBuilder.Hex(0x8C94B8), equator = LookDevBuilder.Hex(0x927F88), ground = LookDevBuilder.Hex(0x4C4650),
            skyTop = LookDevBuilder.Hex(0x7C95BE), haze = LookDevBuilder.Hex(0xF2C3A0), lawn = LookDevBuilder.Hex(0x5A553F), paving = LookDevBuilder.Hex(0x6B5F5C), road = LookDevBuilder.Hex(0x413E4A), reflections = Load<Cubemap>($"{LookDevBuilder.LookFolder}/Sky_Restored.asset"), dark = 0.3f
        };

        internal static Atmosphere.Look DuskLook => new Atmosphere.Look
        {
            sun = LookDevBuilder.Hex(0xFF9E63), sunIntensity = 1.5f, shadow = 0.85f, sky = LookDevBuilder.Hex(0x5C6488), equator = LookDevBuilder.Hex(0x6B5A6E), ground = LookDevBuilder.Hex(0x352F3D),
            skyTop = LookDevBuilder.Hex(0x3C4A78), haze = LookDevBuilder.Hex(0xE39A74), lawn = LookDevBuilder.Hex(0x3D3A35), paving = LookDevBuilder.Hex(0x4B4348), road = LookDevBuilder.Hex(0x2E2D3A), reflections = Load<Cubemap>($"{LookDevBuilder.LookFolder}/Sky_Ruined.asset"), dark = 0.5f
        };

        internal static Atmosphere CreateAtmosphere() => CreateAtmosphere(RuinedLook, RestoredLook, "Restored");

        /// <param name="laterPost">The picture grading of the second look; the first one always has the ruined grading.</param>
        internal static Atmosphere CreateAtmosphere(Atmosphere.Look first, Atmosphere.Look later, string laterPost)
        {
            var root = new GameObject("Atmosphere");
            var sun = new GameObject("Sun", typeof(Light)).GetComponent<Light>();
            sun.transform.SetParent(root.transform, false);
            sun.transform.rotation = Quaternion.Euler(40f, 208f, 0f);
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            var settings = sun.gameObject.AddComponent<UniversalAdditionalLightData>();
            settings.softShadowQuality = SoftShadowQuality.Medium;
            settings.usePipelineSettings = false;
            sun.shadowBias = 0.5f;
            sun.shadowNormalBias = 0.25f;

            Volume Post(string state, float priority)
            {
                var volume = new GameObject("Post " + state, typeof(Volume)).GetComponent<Volume>();
                volume.transform.SetParent(root.transform, false);
                volume.isGlobal = true;
                volume.priority = priority;
                volume.sharedProfile = Load<VolumeProfile>($"{LookDevBuilder.LookFolder}/Post_{state}.asset");
                return volume;
            }
            Post("Ruined", 0f);
            var atmosphere = root.AddComponent<Atmosphere>();
            atmosphere.Initialise(sun, Post(laterPost, 1f), first, later);
            return atmosphere;
        }

        /// <summary>The sky and the street beyond the plot. Neighbouring houses will stand on this later.</summary>
        internal static void CreateSurroundings(Transform camera)
        {
            CreateSky(camera);
            Transform street = Quad("Street beyond", "StreetGround");
            street.SetPositionAndRotation(new Vector3(0f, -0.17f, 4f), Quaternion.Euler(90f, 0f, 0f));
            street.localScale = new Vector3(44f, 42f, 1f);
        }

        internal static void CreateSky(Transform camera)
        {
            Transform sky = Quad("Backdrop", "Backdrop");
            sky.SetParent(camera, false);
            sky.localPosition = Vector3.forward * 20f;
        }

        private static Transform Quad(string name, string shaderFile)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            Shader shader = Load<Shader>($"{ShaderFolder}/{shaderFile}.shader");
            var skin = quad.GetComponent<MeshRenderer>();
            skin.sharedMaterial = ProjectSetup.LoadOrCreate($"{DataFolder}/{shaderFile}.mat", () => new Material(shader));
            skin.shadowCastingMode = ShadowCastingMode.Off;
            return quad.transform;
        }

        /// <summary>The ruined bakery as scenery.</summary>
        internal static GameObject CreateRuinedBakery(Transform parent) => CreateModel("Ruined", parent).root;

        private static RestorableBuilding.Model CreateModel(string state, Transform parent)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>($"{LookDevBuilder.BakeryFolder}/Bakery_{state}.fbx"), parent);
            root.name = state;
            Material body = LookDevBuilder.Body(state);
            var model = new RestorableBuilding.Model { root = root, moving = Moving("Bakery_" + state, body, state == "Ruined") };
            foreach (MeshRenderer part in root.GetComponentsInChildren<MeshRenderer>())
            {
                switch (part.GetComponent<MeshFilter>().sharedMesh.name.Split('_').Last())
                {
                    case "Body": (model.body = part).sharedMaterial = body; break;
                    case "Glass": (model.glass = part).sharedMaterial = Material(state == "Ruined" ? "GlassDusty" : "Glass"); break;
                    case "Gold": (model.gold = part).sharedMaterial = Material("Gold"); break;
                    case "Glow": (model.glow = part).sharedMaterial = Material("Glow"); break;
                    default: throw new BuildFailedException($"Unknown building part '{part.name}'.");
                }
            }
            foreach (MeshRenderer clear in new[] { model.glass, model.glow })
                if (clear != null) clear.shadowCastingMode = ShadowCastingMode.Off;
            return model;
        }

        /// <summary>The Assemble twin of a material: the same surface, but its parts can move.</summary>
        internal static Material Moving(string name, Material still, bool vanish)
        {
            Shader shader = Load<Shader>($"{ShaderFolder}/Assemble.shader");
            Material material = ProjectSetup.LoadOrCreate($"{LookDevBuilder.SharedFolder}/{name}_Moving.mat", () => new Material(shader));
            material.SetTexture("_BaseMap", still.GetTexture("_BaseMap"));
            material.SetTexture("_BumpMap", still.GetTexture("_BumpMap"));
            foreach (string colour in new[] { "_BaseColor", "_EmissionColor" }) material.SetColor(colour, still.GetColor(colour));
            foreach (string value in new[] { "_Metallic", "_Smoothness" }) material.SetFloat(value, still.GetFloat(value));
            material.SetFloat("_Vanish", vanish ? 1f : 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Material(string name) => Load<Material>($"{LookDevBuilder.SharedFolder}/{name}.mat");

        internal static T Load<T>(string path) where T : Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new BuildFailedException($"'{path}' is missing.");

        /// <summary>The prototype's base materials, but with soft round dust instead of squares.</summary>
        internal static ArtLibrary CreateArt()
        {
            string picture = $"{DebrisFolder}/Puff.png";
            if (!File.Exists(picture))
            {
                const int size = 64;
                var puff = new Texture2D(size, size, TextureFormat.RGBA32, false);
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float distance = new Vector2(x + 0.5f - size / 2f, y + 0.5f - size / 2f).magnitude / (size / 2f);
                        puff.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 0.85f, 1f - distance)));
                    }
                File.WriteAllBytes(picture, puff.EncodeToPNG());
                AssetDatabase.ImportAsset(picture);
                var importer = LookDevBuilder.Importer<TextureImporter>(picture);
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.SaveAndReimport();
            }
            Material dust = ProjectSetup.LoadOrCreate($"{DebrisFolder}/Puff.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
            dust.SetTexture("_BaseMap", Load<Texture2D>(picture));
            ProjectSetup.MakeTransparent(dust);
            EditorUtility.SetDirty(dust);

            var source = Load<ArtLibrary>("Assets/_Project/Art/ArtLibrary.asset");
            var art = ProjectSetup.LoadOrCreate($"{DataFolder}/StreetArt.asset", ScriptableObject.CreateInstance<ArtLibrary>);
            art.opaque = source.opaque;
            art.transparent = source.transparent;
            art.emissive = source.emissive;
            art.font = source.font;
            art.particle = dust;
            EditorUtility.SetDirty(art);
            return art;
        }
    }
}
