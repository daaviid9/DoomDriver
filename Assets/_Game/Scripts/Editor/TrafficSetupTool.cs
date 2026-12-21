#if UNITY_EDITOR
using System.Collections.Generic;
using DoomDriver.Navigation;
using DoomDriver.NearMiss;
using DoomDriver.Player;
using DoomDriver.Traffic;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoomDriver.EditorTools
{
    /// <summary>
    /// One-click setup of moving traffic (DoomDriver menu): config asset, blinker material, car prefabs, static
    /// obstacle prefabs and scene wiring. Idempotent: a second run keeps tuned values and existing objects.
    /// </summary>
    public static class TrafficSetupTool
    {
        private const string GameScenePath = "Assets/_Game/Scenes/EnviromentScene.unity";
        private const string ConfigPath = "Assets/_Game/Data/Gameplay/TrafficConfig.asset";
        private const string BlinkerMaterialPath = "Assets/_Game/Materials/TurnSignalAmber.mat";
        private const string CarsFolder = "Assets/_Game/Prefabs/Cars";
        private const string EnvironmentsFolder = "Assets/_Game/Prefabs/Environments";
        private const string ObstacleTag = "Obstacle";

        private const float MaxGutterWidth = 0.9f;
        private const float MaxLaneBlockerWidth = 3f;
        private static readonly Vector3 BlinkerSize = new Vector3(0.3f, 0.18f, 0.1f);
        // HDR amber: bright enough for bloom, still readable as orange.
        private static readonly Color BlinkerColor = new Color(4f, 1.5f, 0.1f, 1f);

        [MenuItem("DoomDriver/Gameplay/Traffic/Set Up Moving Traffic")]
        public static void SetUp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[TrafficSetupTool] Leave Play Mode first.");
                return;
            }
            if (!EnsureGameSceneOpen()) return;

            TrafficConfig config = GetOrCreateConfig();
            Material blinkerMaterial = GetOrCreateBlinkerMaterial();
            if (config == null || blinkerMaterial == null) return;

            List<TrafficVehicle> cars = SetUpCarPrefabs(blinkerMaterial);
            int props = SetUpObstaclePrefabs();
            AssetDatabase.SaveAssets();

            if (cars.Count == 0)
            {
                Debug.LogError($"[TrafficSetupTool] No car prefabs with ObstacleData in {CarsFolder}. Scene NOT changed.");
                return;
            }

            if (WireScene(config, cars))
            {
                Debug.Log($"<color=green>[TrafficSetupTool]</color> Moving traffic ready: {cars.Count} cars, {props} static props. Scene saved.");
            }
        }

        // ---------------------------------------------------------------- Assets

        private static TrafficConfig GetOrCreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<TrafficConfig>(ConfigPath);
            if (config != null) return config;

            config = ScriptableObject.CreateInstance<TrafficConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            return config;
        }

        private static Material GetOrCreateBlinkerMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(BlinkerMaterialPath);
            if (material != null) return material;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                Debug.LogError("[TrafficSetupTool] Shader 'Universal Render Pipeline/Unlit' not found.");
                return null;
            }

            material = new Material(shader);
            material.SetColor("_BaseColor", BlinkerColor);
            AssetDatabase.CreateAsset(material, BlinkerMaterialPath);
            return material;
        }

        // ---------------------------------------------------------------- Cars

        private static List<TrafficVehicle> SetUpCarPrefabs(Material blinkerMaterial)
        {
            var cars = new List<TrafficVehicle>();
            foreach (string path in FindPrefabs(CarsFolder))
            {
                // Car_1_1 (the parked player model) and Back Light are not traffic: they have no ObstacleData.
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || !prefab.TryGetComponent(out ObstacleData _)) continue;

                EditPrefab(path, root => SetUpCar(root, blinkerMaterial));
                cars.Add(AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<TrafficVehicle>());
            }
            return cars;
        }

        private static void SetUpCar(GameObject root, Material blinkerMaterial)
        {
            root.tag = ObstacleTag;
            var hazard = root.GetComponent<ObstacleData>();
            hazard.obstacleType = ObstacleType.Car;
            SetUpEngineAudio(root, hazard);

            Light[] tailLights = root.GetComponentsInChildren<Light>(true);
            Renderer[,] blinkers = SetUpBlinkers(root, tailLights, blinkerMaterial);

            var signalLights = GetOrAdd<VehicleSignalLights>(root);
            var so = new SerializedObject(signalLights);
            SetArray(so.FindProperty("leftBlinkers"), new Object[] { blinkers[0, 0], blinkers[0, 1] });
            SetArray(so.FindProperty("rightBlinkers"), new Object[] { blinkers[1, 0], blinkers[1, 1] });
            SetArray(so.FindProperty("brakeLights"), tailLights);
            if (tailLights.Length > 0) so.FindProperty("tailLightIntensity").floatValue = tailLights[0].intensity;
            so.ApplyModifiedPropertiesWithoutUndo();

            bool isNewCar = !root.TryGetComponent(out TrafficVehicle _);
            var vehicle = GetOrAdd<TrafficVehicle>(root);
            if (isNewCar) SetVehicleClass(vehicle, root.GetComponent<MeshFilter>().sharedMesh.bounds.size);
            Assign(vehicle, "hazard", hazard);
            Assign(vehicle, "signalLights", signalLights);
        }

        /// <summary>First guess by size. Change it on the prefab if it is wrong; later runs keep it.</summary>
        private static void SetVehicleClass(TrafficVehicle vehicle, Vector3 size)
        {
            TrafficVehicleClass vehicleClass = size.z > 6.5f ? TrafficVehicleClass.Heavy
                : size.y > 2f ? TrafficVehicleClass.Medium
                : TrafficVehicleClass.Small;
            var so = new SerializedObject(vehicle);
            so.FindProperty("vehicleClass").intValue = (int)vehicleClass;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetUpEngineAudio(GameObject root, ObstacleData hazard)
        {
            if (hazard.engineLoop == null) return;

            var source = GetOrAdd<AudioSource>(root);
            source.clip = hazard.engineLoop;
            source.loop = true;
            source.playOnAwake = true;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 2f;
            source.maxDistance = 20f;
            source.volume = hazard.engineVolume;
        }

        /// <summary>One block per corner, at the height and width of the tail lights. [0 left / 1 right, 0 rear / 1 front]</summary>
        private static Renderer[,] SetUpBlinkers(GameObject root, Light[] tailLights, Material material)
        {
            Mesh mesh = root.GetComponent<MeshFilter>().sharedMesh;
            Bounds bounds = mesh.bounds;
            float height = bounds.center.y;
            float halfTrack = bounds.extents.x * 0.8f;
            if (tailLights.Length > 0)
            {
                Vector3 lamp = root.transform.InverseTransformPoint(tailLights[0].transform.position);
                height = lamp.y;
                halfTrack = Mathf.Abs(lamp.x - bounds.center.x);
            }

            var blinkers = new Renderer[2, 2];
            for (int side = 0; side < 2; side++)
            {
                for (int end = 0; end < 2; end++)
                {
                    string name = $"Blinker {(side == 0 ? "Left" : "Right")} {(end == 0 ? "Rear" : "Front")}";
                    Transform existing = root.transform.Find(name);
                    if (existing != null)
                    {
                        // Already placed (maybe adjusted by hand): leave it alone.
                        blinkers[side, end] = existing.GetComponent<Renderer>();
                        continue;
                    }

                    float direction = end == 0 ? -1f : 1f;
                    Vector3 position = FindSurfacePoint(mesh, side == 0 ? -halfTrack : halfTrack, height, direction);
                    blinkers[side, end] = CreateBlinker(root.transform, name, position, material);
                }
            }
            return blinkers;
        }

        private static Renderer CreateBlinker(Transform parent, string name, Vector3 localPosition, Material material)
        {
            GameObject blinker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(blinker.GetComponent<Collider>());
            blinker.name = name;
            blinker.transform.SetParent(parent, false);
            blinker.transform.localPosition = localPosition;
            blinker.transform.localScale = BlinkerSize;

            var renderer = blinker.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
            return renderer;
        }

        /// <summary>
        /// Outermost point of the body seen from the front (+1) or rear (-1) at the given x and height, so the
        /// blinker sits on the bodywork instead of floating at the bounding box. Moves inwards on rounded corners.
        /// </summary>
        private static Vector3 FindSurfacePoint(Mesh mesh, float offsetX, float y, float direction)
        {
            Bounds bounds = mesh.bounds;
            // Works on meshes imported without Read/Write.
            using Mesh.MeshDataArray meshes = MeshUtility.AcquireReadOnlyMeshData(mesh);
            Mesh.MeshData data = meshes[0];
            using var vertices = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            data.GetVertices(vertices);

            for (float inset = 1f; inset > 0.7f; inset -= 0.05f)
            {
                var point = new Vector2(bounds.center.x + offsetX * inset, y);
                float best = float.NegativeInfinity;
                for (int subMesh = 0; subMesh < data.subMeshCount; subMesh++)
                {
                    SubMeshDescriptor descriptor = data.GetSubMesh(subMesh);
                    if (descriptor.topology != MeshTopology.Triangles) continue;

                    using var indices = new NativeArray<int>(descriptor.indexCount, Allocator.Temp);
                    data.GetIndices(indices, subMesh);
                    for (int i = 0; i + 2 < indices.Length; i += 3)
                    {
                        if (TryGetDepth(vertices[indices[i]], vertices[indices[i + 1]], vertices[indices[i + 2]], point, out float z))
                        {
                            best = Mathf.Max(best, z * direction);
                        }
                    }
                }

                // A hit far from the end is the windshield or the cabin, not the bumper.
                float end = direction > 0f ? bounds.max.z : -bounds.min.z;
                if (best > end - 1f) return new Vector3(point.x, y, best * direction);
            }

            return new Vector3(bounds.center.x + offsetX * 0.9f, y, direction > 0f ? bounds.max.z : bounds.min.z);
        }

        /// <summary>Z of the triangle at an XY point (barycentric), false when the point is outside of it.</summary>
        private static bool TryGetDepth(Vector3 a, Vector3 b, Vector3 c, Vector2 p, out float z)
        {
            z = 0f;
            float area = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(area) < 1e-7f) return false;

            float u = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / area;
            float v = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / area;
            float w = 1f - u - v;
            if (u < 0f || v < 0f || w < 0f) return false;

            z = u * a.z + v * b.z + w * c.z;
            return true;
        }

        // ---------------------------------------------------------------- Static props

        private static int SetUpObstaclePrefabs()
        {
            int count = 0;
            foreach (string path in FindPrefabs(EnvironmentsFolder))
            {
                if (!path.Contains("/Obstacles/")) continue;
                EditPrefab(path, SetUpObstacle);
                count++;
            }
            return count;
        }

        /// <summary>
        /// The road chunks contain the same prefabs as decoration. The prefab therefore stays inert: ObstacleSpawner
        /// tags the instances it spawns and switches their WorldMover on.
        /// </summary>
        private static void SetUpObstacle(GameObject root)
        {
            if (!root.TryGetComponent(out Collider collider))
            {
                // The Desert props came without a hitbox: the player drove straight through them.
                Bounds mesh = root.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = root.AddComponent<BoxCollider>();
                box.center = mesh.center;
                box.size = mesh.size;
                collider = box;
            }
            collider.isTrigger = true;
            GetOrAdd<WorldMover>(root).enabled = false;

            var data = GetOrAdd<ObstacleData>(root);
            if (data.Placement != ObstaclePlacement.None) return;

            float width = root.GetComponent<Renderer>().bounds.size.x;
            ObstaclePlacement placement = ChoosePlacement(root.name, width);
            if (placement == ObstaclePlacement.None)
            {
                Debug.LogWarning($"[TrafficSetupTool] '{root.name}' is {width:F1} m wide and would block two lanes. Set its placement by hand to use it.");
            }

            data.obstacleType = (placement & ObstaclePlacement.Gutter) != 0 ? ObstacleType.Edge : ObstacleType.Barricade;
            var so = new SerializedObject(data);
            so.FindProperty("placement").intValue = (int)placement;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ObstaclePlacement ChoosePlacement(string name, float width)
        {
            if (name.Contains("Cone")) return ObstaclePlacement.Gutter | ObstaclePlacement.LaneMarker;
            if (name.Contains("Sign")) return ObstaclePlacement.WarningSign;
            if (width <= MaxGutterWidth) return ObstaclePlacement.Gutter;
            return width <= MaxLaneBlockerWidth ? ObstaclePlacement.LaneBlocker : ObstaclePlacement.None;
        }

        // ---------------------------------------------------------------- Scene

        private static bool WireScene(TrafficConfig config, List<TrafficVehicle> cars)
        {
            var obstacleSpawner = Object.FindFirstObjectByType<ObstacleSpawner>(FindObjectsInactive.Include);
            var environment = Object.FindFirstObjectByType<EnvironmentSpawner>(FindObjectsInactive.Include);
            var turnExecutor = Object.FindFirstObjectByType<WorldTurnExecutor>(FindObjectsInactive.Include);
            var collisionHandler = Object.FindFirstObjectByType<VehicleCollisionHandler>(FindObjectsInactive.Include);
            var detector = Object.FindFirstObjectByType<NearMissDetector>(FindObjectsInactive.Include);
            Collider playerBody = collisionHandler != null ? collisionHandler.GetComponent<Collider>() : null;
            if (obstacleSpawner == null || environment == null || turnExecutor == null || playerBody == null)
            {
                Debug.LogError("[TrafficSetupTool] Scene needs ObstacleSpawner, EnvironmentSpawner, WorldTurnExecutor and a player collider. Scene NOT saved.");
                return false;
            }

            // Lives next to the other world systems (Managers/World).
            GameObject world = obstacleSpawner.gameObject;
            var spawner = GetOrAdd<TrafficSpawner>(world);
            var manager = GetOrAdd<TrafficManager>(world);

            var spawnerObject = new SerializedObject(spawner);
            SetArray(spawnerObject.FindProperty("carPrefabs"), cars.ToArray());
            spawnerObject.ApplyModifiedPropertiesWithoutUndo();

            Assign(manager, "config", config);
            Assign(manager, "spawner", spawner);
            Assign(manager, "obstacleSpawner", obstacleSpawner);
            Assign(manager, "environment", environment);
            Assign(manager, "turnExecutor", turnExecutor);
            Assign(manager, "playerBody", playerBody);
            Assign(manager, "highBeams", SetUpHighBeams());
            Assign(obstacleSpawner, "trafficManager", manager);
            AssignActiveMapProps(environment, obstacleSpawner);

            if (detector != null) Assign(detector, "trafficManager", manager);
            else Debug.LogWarning("[TrafficSetupTool] No NearMissDetector in scene: dodging moving cars will not pay.");

            EditorUtility.SetDirty(world);
            EditorSceneManager.MarkSceneDirty(world.scene);
            return EditorSceneManager.SaveScene(world.scene);
        }

        /// <summary>Puts the flasher next to the input reader on the player car and hands it the headlights.</summary>
        private static HighBeamFlasher SetUpHighBeams()
        {
            var input = Object.FindFirstObjectByType<VehicleInputReader>(FindObjectsInactive.Include);
            if (input == null)
            {
                Debug.LogWarning("[TrafficSetupTool] No VehicleInputReader in scene: the high beams will not work.");
                return null;
            }

            var headlights = new List<Light>();
            foreach (Light light in input.transform.root.GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Spot && light.name.StartsWith("HeadLight")) headlights.Add(light);
            }
            if (headlights.Count == 0) Debug.LogWarning("[TrafficSetupTool] No 'HeadLight' spot lights on the player car: cars react to the high beams, but nothing flashes.");

            var flasher = GetOrAdd<HighBeamFlasher>(input.gameObject);
            Assign(flasher, "input", input);
            var so = new SerializedObject(flasher);
            SetArray(so.FindProperty("headlights"), headlights.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
            return flasher;
        }

        /// <summary>EnvironmentSpawner hands over the props of the active map at runtime; this is the same list.</summary>
        private static void AssignActiveMapProps(EnvironmentSpawner environment, ObstacleSpawner obstacleSpawner)
        {
            var source = new SerializedObject(environment);
            SerializedProperty maps = source.FindProperty("availableMaps");
            int active = source.FindProperty("activeMapIndex").intValue;
            if (active < 0 || active >= maps.arraySize) return;

            SerializedProperty props = maps.GetArrayElementAtIndex(active).FindPropertyRelative("obstaclePrefabs");
            var prefabs = new Object[props.arraySize];
            for (int i = 0; i < prefabs.Length; i++) prefabs[i] = props.GetArrayElementAtIndex(i).objectReferenceValue;

            var target = new SerializedObject(obstacleSpawner);
            SetArray(target.FindProperty("obstaclePrefabs"), prefabs);
            target.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- Helpers

        private static List<string> FindPrefabs(string folder)
        {
            var paths = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            paths.Sort(System.StringComparer.Ordinal);
            return paths;
        }

        private static void EditPrefab(string path, System.Action<GameObject> edit)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                edit(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static bool EnsureGameSceneOpen()
        {
            if (EditorSceneManager.GetActiveScene().path == GameScenePath) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

            EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
            return EditorSceneManager.GetActiveScene().path == GameScenePath;
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var component = go.GetComponent<T>();
            return component != null ? component : go.AddComponent<T>();
        }

        private static void SetArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void Assign(Object target, string property, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(property);
            if (prop == null)
            {
                Debug.LogError($"[TrafficSetupTool] Property '{property}' not found on {target.GetType().Name}.");
                return;
            }

            prop.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(target);
        }
    }
}
#endif
