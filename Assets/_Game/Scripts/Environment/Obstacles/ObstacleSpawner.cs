using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class ObstacleSpawner : MonoBehaviour
{
    public static ObstacleSpawner Instance { get; private set; }

    [Header("Obstacles - Categories")]
    public GameObject[] carPrefabs;
    public GameObject[] edgeObstacles;
    public GameObject[] barricadePrefabs;

    [Header("Spawn Chances (Sum ideally 100%)")]
    [Range(0, 100)] public float carChance = 60f;
    [Range(0, 100)] public float edgeChance = 20f;
    [Range(0, 100)] public float barricadeChance = 20f;

    [Header("Spawn Settings")]
    [Tooltip("Distance in meters between generated obstacles (frequency). Smaller number means denser traffic.")]
    [FormerlySerializedAs("spawnDistance")]
    public float spawnInterval = 14.5f;

    [Tooltip("Distance in meters ahead where obstacles appear. Increase if they seem to pop up suddenly.")]
    [FormerlySerializedAs("spawnZ")]
    public float spawnDistanceForward = 160f;

    [Tooltip("Safe clear road distance in meters at the start of a delivery before pre-populated obstacles begin.")]
    [SerializeField, Min(15f)] private float initialSafeClearance = 65f;

    public float laneDistance = 3f;

    [Tooltip("Height (Y) at which obstacles appear. Change to negative if they float above the ground.")]
    public float spawnYOffset = 0f;

    private const float FallbackLateralHalfExtent = 1f;

    private readonly List<ObstacleData> activeObstacles = new List<ObstacleData>(32);
    private int nextSpawnGroupId = 1;
    private float distanceTraveled;
    private bool needsInitialPrepopulate;

    /// <summary>Tracked live obstacles (entries may be destroyed; null-check before use).</summary>
    public IReadOnlyList<ObstacleData> ActiveObstacles => activeObstacles;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
        }

        if (Instance == this) Instance = null;
    }

    private void HandleDeliveryStarted()
    {
        needsInitialPrepopulate = true;
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive) return;

        if (needsInitialPrepopulate)
        {
            needsInitialPrepopulate = false;
            PrepopulateInitialObstacles();
        }

        float currentSpeed = WorldSpeedController.Instance != null ? WorldSpeedController.Instance.CurrentSpeed : 0f;
        distanceTraveled += currentSpeed * Time.deltaTime;

        if (distanceTraveled >= spawnInterval)
        {
            if (!IsNearIntersection(spawnDistanceForward))
            {
                SpawnSophisticatedObstacle(spawnDistanceForward);
            }
            distanceTraveled = 0f;
        }
    }

    private void PrepopulateInitialObstacles()
    {
        if (spawnInterval <= 0.1f || initialSafeClearance >= spawnDistanceForward) return;

        float step = Mathf.Max(spawnInterval, 1f);
        for (float z = initialSafeClearance; z < spawnDistanceForward; z += step)
        {
            if (!IsNearIntersection(z))
            {
                SpawnSophisticatedObstacle(z);
            }
        }
    }

    /// <summary>
    /// Checks whether the target world Z position falls within or near any active intersection chunk.
    /// </summary>
    public static bool IsNearIntersection(float targetZ, float safetyMargin = 35f)
    {
        if (EnvironmentSpawner.Instance == null) return false;

        var chunks = EnvironmentSpawner.Instance.ActiveChunks;
        for (int i = 0; i < chunks.Count; i++)
        {
            var chunkObj = chunks[i];
            if (chunkObj == null) continue;

            if (chunkObj.TryGetComponent<RoadChunk>(out var roadChunk) && roadChunk.IsIntersection)
            {
                float chunkMinZ = chunkObj.transform.position.z - safetyMargin;
                float chunkMaxZ = chunkObj.transform.position.z + roadChunk.ChunkLength + safetyMargin;

                if (targetZ >= chunkMinZ && targetZ <= chunkMaxZ)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Clears tracked spawned obstacles in the specified world Z corridor.
    /// </summary>
    public static void ClearObstaclesInZRange(float minZ, float maxZ)
    {
        if (Instance == null) return;

        var obstacles = Instance.activeObstacles;
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            ObstacleData obs = obstacles[i];
            if (obs == null)
            {
                obstacles.RemoveAt(i);
                continue;
            }

            float z = obs.transform.position.z;
            if (z >= minZ && z <= maxZ)
            {
                obstacles.RemoveAt(i);
                Destroy(obs.gameObject);
            }
        }
    }

    /// <summary>
    /// Removes all active tracked obstacles in the scene and resets the spawn distance counter.
    /// </summary>
    public static void ClearAllObstacles()
    {
        if (Instance == null) return;

        var obstacles = Instance.activeObstacles;
        for (int i = obstacles.Count - 1; i >= 0; i--)
        {
            if (obstacles[i] != null)
            {
                Destroy(obstacles[i].gameObject);
            }
        }

        obstacles.Clear();
        Instance.distanceTraveled = 0f;
    }

    private void SpawnSophisticatedObstacle(float targetZ)
    {
        PruneNullObstacles();

        float roll = Random.Range(0f, 100f);
        int groupId = nextSpawnGroupId++;

        if (roll < carChance)
        {
            if (carPrefabs == null || carPrefabs.Length == 0) return;
            SpawnSingle(carPrefabs, Random.Range(0, 3), ObstacleType.Car, targetZ, groupId);
        }
        else if (roll < carChance + edgeChance)
        {
            if (edgeObstacles == null || edgeObstacles.Length == 0) return;
            int lane = Random.value > 0.5f ? 0 : 2;
            SpawnSingle(edgeObstacles, lane, ObstacleType.Edge, targetZ, groupId);
        }
        else
        {
            if (barricadePrefabs == null || barricadePrefabs.Length == 0) return;

            bool twoBarricades = Random.value < 0.4f;
            if (twoBarricades)
            {
                int safeLane = Random.Range(0, 3);
                for (int i = 0; i < 3; i++)
                {
                    if (i != safeLane)
                    {
                        SpawnSingle(barricadePrefabs, i, ObstacleType.Barricade, targetZ, groupId);
                    }
                }
            }
            else
            {
                SpawnSingle(barricadePrefabs, Random.Range(0, 3), ObstacleType.Barricade, targetZ, groupId);
            }
        }
    }

    private void SpawnSingle(GameObject[] array, int lane, ObstacleType type, float targetZ, int groupId)
    {
        GameObject prefabToSpawn = array[Random.Range(0, array.Length)];
        if (prefabToSpawn == null)
        {
            Debug.LogWarning("[ObstacleSpawner] Warning! Missing model in obstacle array (found 'None'). Skipping spawn.");
            return;
        }

        Vector3 spawnPos = new Vector3((lane - 1) * laneDistance, spawnYOffset, targetZ);
        GameObject obstacle = Instantiate(prefabToSpawn, spawnPos, Quaternion.identity);

        if (!obstacle.TryGetComponent<WorldMover>(out _))
        {
            obstacle.AddComponent<WorldMover>();
        }

        if (!obstacle.TryGetComponent<ObstacleData>(out var data))
        {
            data = obstacle.AddComponent<ObstacleData>();
        }

        data.obstacleType = type;
        data.damageAmount = GetDefaultDamage(type);
        Bounds hitBounds = MeasureHitBounds(obstacle);
        data.SetSpawnInfo(groupId, hitBounds.extents.x, hitBounds.center - obstacle.transform.position);

        ConfigureObstacleAudio(obstacle, data);

        obstacle.tag = "Obstacle";
        activeObstacles.Add(data);
    }

    /// <summary>
    /// World bounds of the root hit colliders, the same ones VehicleCollisionHandler reacts to.
    /// Measured once at spawn so per-frame systems (near-miss) never query components.
    /// </summary>
    private static Bounds MeasureHitBounds(GameObject obstacle)
    {
        Vector3 pivot = obstacle.transform.position;
        var fallback = new Bounds(pivot, new Vector3(FallbackLateralHalfExtent * 2f, 1f, 1f));

        Collider[] colliders = obstacle.GetComponents<Collider>();
        if (colliders.Length == 0) return fallback;

        Bounds bounds = colliders[0].bounds;
        for (int i = 1; i < colliders.Length; i++)
        {
            bounds.Encapsulate(colliders[i].bounds);
        }

        return bounds.extents.x > 0.01f ? bounds : fallback;
    }

    private static int GetDefaultDamage(ObstacleType type)
    {
        return type switch
        {
            ObstacleType.Car => 100,
            ObstacleType.Barricade => 50,
            ObstacleType.Edge => 30,
            _ => 30
        };
    }

    private static void ConfigureObstacleAudio(GameObject obstacle, ObstacleData data)
    {
        if (data.engineLoop == null) return;

        if (!obstacle.TryGetComponent<AudioSource>(out var source))
        {
            source = obstacle.AddComponent<AudioSource>();
        }

        source.clip = data.engineLoop;
        source.loop = true;
        source.playOnAwake = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 2f;
        source.maxDistance = 20f;
        source.volume = data.engineVolume;
        source.Play();
    }

    private void PruneNullObstacles()
    {
        for (int i = activeObstacles.Count - 1; i >= 0; i--)
        {
            if (activeObstacles[i] == null)
            {
                activeObstacles.RemoveAt(i);
            }
        }
    }
}
