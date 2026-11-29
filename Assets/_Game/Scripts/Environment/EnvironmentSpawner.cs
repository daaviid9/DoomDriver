using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Serializable map preset grouping straight road chunks, Y-fork chunks, and map-specific obstacles
/// loaded from a subfolder of Assets/_Game/Prefabs/Environments (e.g. City_01, Desert_01).
/// </summary>
[System.Serializable]
public class EnvironmentMapSet
{
    public string mapName;
    public GameObject[] straightPrefabs;
    public GameObject[] yForkPrefabs;
    public GameObject[] obstaclePrefabs;
}

/// <summary>
/// Procedural spawner for modular road chunks and intersections.
/// Controls the forward sequence of road segments based on active DeliveryOrder or debug sequences.
/// Publishes upcoming turn distance to DashboardNavigationSource (Dev 5 integration contract).
/// Adheres to AGENTS.md conventions: Single Responsibility, Decoupled Events, and Zero Update allocations.
/// </summary>
public class EnvironmentSpawner : MonoBehaviour
{
    public static EnvironmentSpawner Instance { get; private set; }

    [Header("Map Switcher")]
    [Tooltip("Root folder scanned by the Editor Inspector for map subfolders (each with Chunks/ and Obstacles/).")]
    [SerializeField] private string environmentsRootFolder = "Assets/_Game/Prefabs/Environments";

    [Tooltip("Available maps auto-loaded from the Environments folder.")]
    [SerializeField] private List<EnvironmentMapSet> availableMaps = new List<EnvironmentMapSet>();

    [Tooltip("Index of the currently active map in availableMaps.")]
    [SerializeField] private int activeMapIndex = 0;

    [Tooltip("If enabled, switching maps also updates ObstacleSpawner's edge and barricade prefabs with the map's Obstacles folder.")]
    [SerializeField] private bool overrideObstacleSpawner = true;

    [Header("World Ground (Auto-Switched by Map)")]
    [SerializeField] private MeshRenderer worldGroundRenderer;
    [SerializeField] private Material cityGroundMaterial;
    [SerializeField] private Material desertGroundMaterial;

    [Header("Road Segment Prefabs")]
    [Tooltip("Prefabs for straight road segments with scenery variations.")]
    [SerializeField] private GameObject[] straightPrefabs;

    [Tooltip("Prefabs for 45-degree Y-fork road segments.")]
    [SerializeField] private GameObject[] yForkPrefabs;

    [Header("Legacy / Fallback Prefabs")]
    [Tooltip("Retained for backwards compatibility with existing scene setups.")]
    public GameObject[] chunkPrefabs;

    [Header("Generation Settings")]
    [Tooltip("Default length along Z-axis for road chunks (44.75m standard for modular city roads).")]
    [SerializeField] private float defaultChunkLength = 44.75f;

    [Tooltip("Number of chunks visible simultaneously on screen.")]
    [SerializeField] private int numberOfChunksOnScreen = 5;

    [Tooltip("Starting Z position for the first spawned chunk (e.g. -50m behind player).")]
    [SerializeField] private float startZPosition = -50f;

    [Tooltip("Z position behind the player where chunks are safely recycled/destroyed.")]
    [SerializeField] private float destroyZPosition = -50f;

    [Header("Turn Attachment & Spacing")]
    [Tooltip("Default distance from the intersection center (Z=19) to where the next chunk attaches after a 90-degree turn (default 25.8m). Tune this to eliminate road gaps.")]
    [SerializeField] private float defaultBranchExitDistance = 25.8f;

    [Tooltip("Global fine-tuning offset in meters for adjusting distance between intersection and the newly spawned road after a turn. Positive moves road further away, negative brings it closer.")]
    [SerializeField] private float branchExitDistanceOffset = 0f;

    [Header("Procedural Route & Testing")]
    [Tooltip("If true, generates a repeating sequence of straights and turns when no delivery order is active.")]
    [SerializeField] private bool useDebugSequence = true;

    [Tooltip("Number of straight chunks placed between intersections in debug mode.")]
    [SerializeField] private int debugStraightsBetweenTurns = 3;

    [Tooltip("Sequence of turns generated sequentially in debug mode.")]
    [SerializeField] private RoadChunkType[] debugTurnSequence = new RoadChunkType[]
    {
        RoadChunkType.YFork
    };

    // Active spawned chunks tracked in world
    private readonly List<GameObject> activeChunks = new List<GameObject>();
    private readonly Queue<RoadChunkType> plannedRouteQueue = new Queue<RoadChunkType>();

    private int debugTurnIndex = 0;
    private int currentStraightCounter = 0;
    private DashboardNavigationSource navigationSource;

    // Events for decoupled observation (e.g. TurnTrigger, GPS UI)
    public event System.Action<RoadChunk> OnChunkSpawned;
    public event System.Action<RoadChunk> OnChunkDespawned;
    public event System.Action<string, int> OnMapChanged;

    private bool isWorldTurnInProgress = false;
    public bool IsWorldTurnInProgress { get => isWorldTurnInProgress; set => isWorldTurnInProgress = value; }
    public float BranchExitDistanceOffset { get => branchExitDistanceOffset; set => branchExitDistanceOffset = value; }

    public IReadOnlyList<GameObject> ActiveChunks => activeChunks;
    public IReadOnlyList<EnvironmentMapSet> AvailableMaps => availableMaps;
    public int ActiveMapIndex => activeMapIndex;
    public string EnvironmentsRootFolder => environmentsRootFolder;
    public string ActiveMapName => (availableMaps != null && activeMapIndex >= 0 && activeMapIndex < availableMaps.Count && availableMaps[activeMapIndex] != null)
        ? availableMaps[activeMapIndex].mapName
        : "Default";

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

        // Apply active map prefabs before any chunks are spawned
        if (availableMaps != null && availableMaps.Count > 0)
        {
            activeMapIndex = Mathf.Clamp(activeMapIndex, 0, availableMaps.Count - 1);
            ApplyMapPrefabsInternal(availableMaps[activeMapIndex], updateObstacles: false);
        }

        // Migrate legacy chunkPrefabs if straightPrefabs array is empty
        if ((straightPrefabs == null || straightPrefabs.Length == 0) && chunkPrefabs != null && chunkPrefabs.Length > 0)
        {
            straightPrefabs = chunkPrefabs;
        }
    }

    private void Start()
    {
        navigationSource = Object.FindFirstObjectByType<DashboardNavigationSource>();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnOrderSelectionStarted += HandleOrderSelectionReset;
            GameManager.Instance.OnDeliveryStarted += HandleDeliveryStarted;
        }

        // Sync map-specific obstacles once ObstacleSpawner has initialized
        if (availableMaps != null && availableMaps.Count > 0 && activeMapIndex >= 0 && activeMapIndex < availableMaps.Count)
        {
            ApplyMapPrefabsInternal(availableMaps[activeMapIndex], updateObstacles: true);
        }

        InitializeRoad();
    }

    /// <summary>
    /// Switches the active environment map by index (e.g. 0 = City_01, 1 = Desert_01).
    /// </summary>
    public void SelectMap(int index, bool rebuildRoad = true)
    {
        if (availableMaps == null || availableMaps.Count == 0)
        {
            Debug.LogWarning("[EnvironmentSpawner] No maps loaded in availableMaps. Click 'Reload Maps from Environments Folder' in the Inspector.");
            return;
        }

        activeMapIndex = Mathf.Clamp(index, 0, availableMaps.Count - 1);
        EnvironmentMapSet map = availableMaps[activeMapIndex];
        ApplyMapPrefabsInternal(map, updateObstacles: true);

        if (rebuildRoad && Application.isPlaying)
        {
            ObstacleSpawner.ClearAllObstacles();
            InitializeRoad();
        }

        Debug.Log($"[EnvironmentSpawner] Switched active map to: {ActiveMapName} (index {activeMapIndex})");
        OnMapChanged?.Invoke(ActiveMapName, activeMapIndex);
    }

    /// <summary>
    /// Switches the active environment map by folder/map name (case-insensitive, e.g. "Desert_01").
    /// </summary>
    public bool SelectMap(string mapName, bool rebuildRoad = true)
    {
        if (availableMaps == null || string.IsNullOrWhiteSpace(mapName)) return false;

        for (int i = 0; i < availableMaps.Count; i++)
        {
            if (availableMaps[i] != null && string.Equals(availableMaps[i].mapName, mapName, System.StringComparison.OrdinalIgnoreCase))
            {
                SelectMap(i, rebuildRoad);
                return true;
            }
        }

        Debug.LogWarning($"[EnvironmentSpawner] Map '{mapName}' not found in availableMaps.");
        return false;
    }

    /// <summary>
    /// Cycles to the next available map in the Environments folder.
    /// </summary>
    public void CycleMap(bool rebuildRoad = true)
    {
        if (availableMaps == null || availableMaps.Count <= 1) return;
        int next = (activeMapIndex + 1) % availableMaps.Count;
        SelectMap(next, rebuildRoad);
    }

    private void ApplyMapPrefabsInternal(EnvironmentMapSet map, bool updateObstacles)
    {
        if (map == null) return;

        if (map.straightPrefabs != null && map.straightPrefabs.Length > 0)
        {
            straightPrefabs = map.straightPrefabs;
        }

        if (map.yForkPrefabs != null && map.yForkPrefabs.Length > 0)
        {
            yForkPrefabs = map.yForkPrefabs;
        }

        if (updateObstacles && overrideObstacleSpawner && ObstacleSpawner.Instance != null &&
            map.obstaclePrefabs != null && map.obstaclePrefabs.Length > 0)
        {
            ObstacleSpawner.Instance.edgeObstacles = map.obstaclePrefabs;
            ObstacleSpawner.Instance.barricadePrefabs = map.obstaclePrefabs;
        }

        UpdateWorldGroundMaterial(map.mapName);
    }

    private void UpdateWorldGroundMaterial(string mapName)
    {
        if (worldGroundRenderer == null)
        {
            GameObject groundObj = GameObject.Find("WorldGround");
            if (groundObj != null) worldGroundRenderer = groundObj.GetComponent<MeshRenderer>();
        }

        if (worldGroundRenderer == null) return;

        bool isDesert = !string.IsNullOrEmpty(mapName) &&
                        mapName.IndexOf("Desert", System.StringComparison.OrdinalIgnoreCase) >= 0;

        Material targetMat = isDesert ? desertGroundMaterial : cityGroundMaterial;
        if (targetMat != null)
        {
            worldGroundRenderer.sharedMaterial = targetMat;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnOrderSelectionStarted -= HandleOrderSelectionReset;
            GameManager.Instance.OnDeliveryStarted -= HandleDeliveryStarted;
        }
    }

    private void Update()
    {
        // Don't spawn new chunks if delivery is failed
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryFailed) return;

        // Check if the oldest chunk has moved past destroy threshold
        if (activeChunks.Count > 0 && activeChunks[0] != null && activeChunks[0].transform.position.z < destroyZPosition)
        {
            DeleteOldestChunk();
            if (!isWorldTurnInProgress)
            {
                SpawnNextChunkInSequence();
            }
        }

        UpdateNavigationSource();
    }

    /// <summary>
    /// Clears and instantiates initial road segments at scene start or reset.
    /// </summary>
    public void InitializeRoad()
    {
        ClearActiveChunks();

        float spawnZ = startZPosition;
        for (int i = 0; i < numberOfChunksOnScreen; i++)
        {
            // Initial chunks in front of the vehicle are always straight for a smooth start
            RoadChunkType type = (i < 2) ? RoadChunkType.Straight : GetNextChunkTypeFromQueue();
            GameObject chunk = SpawnChunk(type, spawnZ);

            float length = defaultChunkLength;
            if (chunk != null && chunk.TryGetComponent<RoadChunk>(out var roadChunk))
            {
                length = roadChunk.ChunkLength;

                // When a Y-fork is spawned, stop generating further forward chunks.
                // The road splits into left and right branches only; no straight road continues ahead.
                if (roadChunk.IsFork)
                {
                    break;
                }
            }

            spawnZ += length;
        }
    }

    /// <summary>
    /// Loads a pre-planned route sequence from a DeliveryOrder.
    /// </summary>
    public void SetRoute(IEnumerable<RoadChunkType> routeSequence)
    {
        plannedRouteQueue.Clear();
        if (routeSequence != null)
        {
            foreach (var chunkType in routeSequence)
            {
                plannedRouteQueue.Enqueue(chunkType);
            }
        }
    }

    /// <summary>
    /// Configures the route queue based on total route distance and sequence of turns.
    /// Turn sequence integer values match OrderManager: 0 = Straight, 1 = Left, 2 = Right.
    /// </summary>
    public void ConfigureRouteFromTurns(float totalDistance, int[] turnSequence)
    {
        plannedRouteQueue.Clear();

        if (turnSequence == null || turnSequence.Length == 0)
        {
            int chunkCount = Mathf.Max(3, Mathf.RoundToInt(totalDistance / defaultChunkLength));
            for (int i = 0; i < chunkCount; i++)
            {
                plannedRouteQueue.Enqueue(RoadChunkType.Straight);
            }
            return;
        }

        int totalChunks = Mathf.Max(turnSequence.Length * 3, Mathf.RoundToInt(totalDistance / defaultChunkLength));
        int chunksPerTurn = Mathf.Max(2, totalChunks / (turnSequence.Length + 1));

        for (int t = 0; t < turnSequence.Length; t++)
        {
            for (int s = 0; s < chunksPerTurn; s++)
            {
                plannedRouteQueue.Enqueue(RoadChunkType.Straight);
            }

            RoadChunkType turnType = turnSequence[t] switch
            {
                1 => RoadChunkType.TurnLeft,
                2 => RoadChunkType.TurnRight,
                _ => RoadChunkType.Straight
            };
            plannedRouteQueue.Enqueue(turnType);
        }

        for (int s = 0; s < chunksPerTurn; s++)
        {
            plannedRouteQueue.Enqueue(RoadChunkType.Straight);
        }

        Debug.Log($"[EnvironmentSpawner] Configured route for distance {totalDistance:F0}m with {turnSequence.Length} turns (Total chunks in queue: {plannedRouteQueue.Count}).");
    }

    /// <summary>
    /// Called when the player misses a turn ('Recalculating').
    /// Dynamically injects extra straight road chunks into the front of the route to extend the trip.
    /// </summary>
    /// <param name="extraStraightChunks">Number of extra straight segments to add (e.g. 3 chunks = ~134m).</param>
    public void AddRecalculationChunks(int extraStraightChunks = 3)
    {
        List<RoadChunkType> existingList = new List<RoadChunkType>(plannedRouteQueue);
        plannedRouteQueue.Clear();

        // Prepend extra straight chunks
        for (int i = 0; i < extraStraightChunks; i++)
        {
            plannedRouteQueue.Enqueue(RoadChunkType.Straight);
        }

        // Re-enqueue remaining route
        for (int i = 0; i < existingList.Count; i++)
        {
            plannedRouteQueue.Enqueue(existingList[i]);
        }

        if (navigationSource != null)
        {
            navigationSource.SetRecalculating();
        }

        Debug.Log($"[EnvironmentSpawner] Recalculating: Injected {extraStraightChunks} extra straight chunks.");
    }

    private void UpdateNavigationSource()
    {
        // If RouteController is present in the scene, let it own GPS publishing (SoC)
        if (RouteController.Instance != null) return;
        if (navigationSource == null) return;

        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive)
        {
            return;
        }

        // Find nearest active intersection ahead of vehicle
        RoadChunk nearestTurnChunk = null;
        for (int i = 0; i < activeChunks.Count; i++)
        {
            if (activeChunks[i] != null && activeChunks[i].TryGetComponent<RoadChunk>(out var rc))
            {
                if (rc.IsIntersection && rc.GetDistanceToCenter() >= -rc.TurnTriggerWindow)
                {
                    nearestTurnChunk = rc;
                    break;
                }
            }
        }

        if (nearestTurnChunk != null)
        {
            float dist = Mathf.Max(0f, nearestTurnChunk.GetDistanceToCenter());
            DashboardNavigationSource.Maneuver dir = nearestTurnChunk.ChunkType switch
            {
                RoadChunkType.TurnLeft => DashboardNavigationSource.Maneuver.Left,
                RoadChunkType.TurnRight => DashboardNavigationSource.Maneuver.Right,
                RoadChunkType.YFork => DashboardNavigationSource.Maneuver.ForkLeft,
                _ => DashboardNavigationSource.Maneuver.Straight
            };

            string id = $"turn-{nearestTurnChunk.GetInstanceID()}";
            navigationSource.Publish(id, dir, dist);
        }
    }

    /// <summary>
    /// Destroys all chunks in activeChunks located ahead of the specified intersection chunk.
    /// Called when the player turns so the old straight road doesn't overlap the new street.
    /// </summary>
    public void PruneChunksAheadOf(GameObject intersectionChunk)
    {
        if (intersectionChunk == null) return;
        int index = activeChunks.IndexOf(intersectionChunk);
        if (index < 0) return;

        for (int i = activeChunks.Count - 1; i > index; i--)
        {
            GameObject chunkToPrune = activeChunks[i];
            activeChunks.RemoveAt(i);
            if (chunkToPrune != null)
            {
                if (chunkToPrune.TryGetComponent<RoadChunk>(out var rc))
                {
                    OnChunkDespawned?.Invoke(rc);
                }
                Destroy(chunkToPrune);
            }
        }
    }

    /// <summary>
    /// Resumes procedural chunk generation forward along +Z after a 90-degree world turn.
    /// If a preview branch chunk was already visible during the turn, promotes it to the active road;
    /// otherwise spawns new road segments starting from the rotated intersection branch exit.
    /// </summary>
    public void ResumeGenerationAfterTurn(RoadChunk intersectionChunk, DashboardNavigationSource.Maneuver direction = DashboardNavigationSource.Maneuver.Left)
    {
        isWorldTurnInProgress = false;

        if (intersectionChunk == null) return;

        float spawnZ;

        // 1. Check if a branch preview chunk was attached to this intersection
        GameObject branchChunk = intersectionChunk.DetachBranchChunk(direction);

        if (branchChunk != null)
        {
            // Detach from parent and maintain exact world position and rotation
            branchChunk.transform.SetParent(null, true);

            // Re-enable WorldMover so it continues moving down -Z with the world
            if (!branchChunk.TryGetComponent<WorldMover>(out var mover))
            {
                mover = branchChunk.AddComponent<WorldMover>();
            }
            mover.enabled = true;

            // Ensure RoadChunk component exists
            if (!branchChunk.TryGetComponent<RoadChunk>(out var rc))
            {
                rc = branchChunk.AddComponent<RoadChunk>();
            }

            // Add to activeChunks as the immediate successor to intersectionChunk
            activeChunks.Add(branchChunk);
            OnChunkSpawned?.Invoke(rc);

            float chunkLength = (rc.ChunkLength > 0.1f) ? rc.ChunkLength : defaultChunkLength;
            spawnZ = branchChunk.transform.position.z + chunkLength;

            Debug.Log($"[EnvironmentSpawner] Promoted {direction} preview branch chunk to active road at Z={branchChunk.transform.position.z:F2}. Next spawn at Z={spawnZ:F2}.");
        }
        else
        {
            // Fallback if no preview chunk was attached: calculate branch exit in world space
            Vector3 worldBranchExit = intersectionChunk.GetBranchExitWorldPosition(direction);
            spawnZ = worldBranchExit.z + branchExitDistanceOffset;
        }

        // 2. Fill activeChunks back up to numberOfChunksOnScreen
        while (activeChunks.Count < numberOfChunksOnScreen)
        {
            RoadChunkType nextType = GetNextChunkTypeFromQueue();
            GameObject newChunk = SpawnChunk(nextType, spawnZ);

            float length = defaultChunkLength;
            if (newChunk != null && newChunk.TryGetComponent<RoadChunk>(out var roadChunk))
            {
                length = roadChunk.ChunkLength;
                if (roadChunk.IsFork)
                {
                    break;
                }
            }

            spawnZ += length;
        }
    }

    /// <summary>
    /// Checks if there is currently an active Y-fork ahead of the vehicle in activeChunks
    /// that has not yet been navigated or completed.
    /// </summary>
    public bool HasActiveForkAhead()
    {
        for (int i = 0; i < activeChunks.Count; i++)
        {
            if (activeChunks[i] != null && activeChunks[i].TryGetComponent<RoadChunk>(out var rc))
            {
                if (rc.IsFork)
                {
                    // Fork center is ahead of the car (Z > -5m)
                    if (rc.transform.position.z + rc.IntersectionCenterZ > -5f)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private void SpawnNextChunkInSequence()
    {
        if (activeChunks.Count == 0)
        {
            SpawnChunk(GetNextChunkTypeFromQueue(), startZPosition);
            return;
        }

        // If an active Y-fork is currently ahead of the vehicle, DO NOT spawn any straight chunk behind it.
        // The road splits into left and right branches only.
        if (HasActiveForkAhead())
        {
            return;
        }

        GameObject lastChunk = activeChunks[activeChunks.Count - 1];
        RoadChunk lastRoadChunk = null;
        if (lastChunk != null && lastChunk.TryGetComponent<RoadChunk>(out lastRoadChunk))
        {
            if (lastRoadChunk.IsFork)
            {
                return;
            }
        }

        float lastChunkZ = (lastChunk != null) ? lastChunk.transform.position.z : 0f;
        float lastChunkLength = (lastRoadChunk != null) ? lastRoadChunk.ChunkLength : defaultChunkLength;

        float spawnZ = lastChunkZ + lastChunkLength;
        RoadChunkType nextType = GetNextChunkTypeFromQueue();
        SpawnChunk(nextType, spawnZ);
    }

    private RoadChunkType GetNextChunkTypeFromQueue()
    {
        if (plannedRouteQueue.Count > 0)
        {
            return plannedRouteQueue.Dequeue();
        }

        // Debug fallback generation
        if (useDebugSequence)
        {
            if (currentStraightCounter < debugStraightsBetweenTurns)
            {
                currentStraightCounter++;
                return RoadChunkType.Straight;
            }

            // Time for an intersection
            currentStraightCounter = 0;
            if (debugTurnSequence != null && debugTurnSequence.Length > 0)
            {
                RoadChunkType turn = debugTurnSequence[debugTurnIndex % debugTurnSequence.Length];
                debugTurnIndex++;
                return turn;
            }
        }

        return RoadChunkType.Straight;
    }

    private GameObject SpawnChunk(RoadChunkType type, float spawnZ)
    {
        GameObject prefabToSpawn = PickPrefabForType(type);

        if (prefabToSpawn == null)
        {
            Debug.LogWarning($"[EnvironmentSpawner] No prefab configured for type {type}. Falling back to straight chunk.");
            prefabToSpawn = PickRandomPrefab(straightPrefabs);
        }

        if (prefabToSpawn == null)
        {
            Debug.LogError("[EnvironmentSpawner] No road prefabs assigned! Cannot spawn road segment.");
            return null;
        }

        Vector3 spawnPosition = new Vector3(0f, 0f, spawnZ);
        GameObject newChunk = Instantiate(prefabToSpawn, spawnPosition, Quaternion.identity);

        // Ensure RoadChunk component exists
        if (!newChunk.TryGetComponent<RoadChunk>(out var roadChunk))
        {
            roadChunk = newChunk.AddComponent<RoadChunk>();
        }

        // Configure target maneuver for intersection/fork chunks
        if (roadChunk.IsFork || roadChunk.IsIntersection)
        {
            if (type == RoadChunkType.TurnLeft)
            {
                roadChunk.TargetManeuver = DashboardNavigationSource.Maneuver.Left;
            }
            else if (type == RoadChunkType.TurnRight)
            {
                roadChunk.TargetManeuver = DashboardNavigationSource.Maneuver.Right;
            }
            else if (type == RoadChunkType.YFork)
            {
                // In debug or neutral fork sequence, alternate between ForkLeft and ForkRight
                roadChunk.TargetManeuver = (debugTurnIndex % 2 == 0)
                    ? DashboardNavigationSource.Maneuver.ForkLeft
                    : DashboardNavigationSource.Maneuver.ForkRight;
            }
        }

        // Ensure TurnTrigger component exists on intersection chunks for turn detection
        if (roadChunk.IsIntersection && newChunk.GetComponent<TurnTrigger>() == null)
        {
            newChunk.AddComponent<TurnTrigger>();
        }

        // Ensure WorldMover component exists
        if (newChunk.GetComponent<WorldMover>() == null)
        {
            newChunk.AddComponent<WorldMover>();
        }

        newChunk.tag = "Untagged";
        activeChunks.Add(newChunk);

        // Pre-attach preview straight chunks to side branches so the player sees real streets down the side roads
        if (roadChunk.IsIntersection)
        {
            AttachSideBranchPreviews(roadChunk);
        }

        OnChunkSpawned?.Invoke(roadChunk);
        return newChunk;
    }

    /// <summary>
    /// Spawns straight road chunks attached to the side branches of an intersection.
    /// These chunks are immediately visible to the player when approaching and during the turn maneuver,
    /// eliminating any visual gap or empty void.
    /// </summary>
    private void AttachSideBranchPreviews(RoadChunk roadChunk)
    {
        if (roadChunk == null || straightPrefabs == null || straightPrefabs.Length == 0) return;

        if (roadChunk.ChunkType == RoadChunkType.TurnLeft || roadChunk.ChunkType == RoadChunkType.Crossroads || roadChunk.ChunkType == RoadChunkType.YFork)
        {
            AttachBranchPreview(roadChunk, DashboardNavigationSource.Maneuver.Left);
        }

        if (roadChunk.ChunkType == RoadChunkType.TurnRight || roadChunk.ChunkType == RoadChunkType.Crossroads || roadChunk.ChunkType == RoadChunkType.YFork)
        {
            AttachBranchPreview(roadChunk, DashboardNavigationSource.Maneuver.Right);
        }
    }

    private void AttachBranchPreview(RoadChunk intersectionChunk, DashboardNavigationSource.Maneuver direction)
    {
        GameObject prefab = PickRandomPrefab(straightPrefabs);
        if (prefab == null) return;

        Vector3 localPos = intersectionChunk.GetBranchExitLocalPosition(direction);
        if (intersectionChunk.ChunkType != RoadChunkType.YFork)
        {
            localPos.x += (direction == DashboardNavigationSource.Maneuver.Left ? -branchExitDistanceOffset : branchExitDistanceOffset);
        }

        Quaternion localRot = intersectionChunk.GetBranchExitLocalRotation(direction);

        GameObject previewChunk = Instantiate(prefab, intersectionChunk.transform);
        previewChunk.name = $"{prefab.name}_Branch_{direction}";
        previewChunk.transform.localPosition = localPos;
        previewChunk.transform.localRotation = localRot;
        previewChunk.transform.localScale = Vector3.one;

        // Ensure WorldMover is disabled while attached to the parent intersection chunk so it does not double-translate
        if (previewChunk.TryGetComponent<WorldMover>(out var mover))
        {
            mover.enabled = false;
        }

        // Tag as Untagged
        previewChunk.tag = "Untagged";

        // Store reference on the intersection RoadChunk
        intersectionChunk.SetBranchChunk(direction, previewChunk);
    }

    private GameObject PickPrefabForType(RoadChunkType type)
    {
        switch (type)
        {
            case RoadChunkType.Straight:
                return PickRandomPrefab(straightPrefabs);

            case RoadChunkType.TurnLeft:
            case RoadChunkType.TurnRight:
            case RoadChunkType.Crossroads:
            case RoadChunkType.YFork:
                return PickRandomPrefab(yForkPrefabs);

            default:
                return PickRandomPrefab(straightPrefabs);
        }
    }

    private GameObject PickRandomPrefab(GameObject[] array)
    {
        if (array == null || array.Length == 0) return null;
        int index = Random.Range(0, array.Length);
        return array[index];
    }

    private void DeleteOldestChunk()
    {
        if (activeChunks.Count == 0) return;

        GameObject oldestChunk = activeChunks[0];
        activeChunks.RemoveAt(0);

        if (oldestChunk != null)
        {
            if (oldestChunk.TryGetComponent<RoadChunk>(out var roadChunk))
            {
                OnChunkDespawned?.Invoke(roadChunk);
            }
            Destroy(oldestChunk);
        }
    }

    private void ClearActiveChunks()
    {
        isWorldTurnInProgress = false;
        for (int i = 0; i < activeChunks.Count; i++)
        {
            if (activeChunks[i] != null)
            {
                Destroy(activeChunks[i]);
            }
        }
        activeChunks.Clear();
    }

    private void HandleOrderSelectionReset()
    {
        plannedRouteQueue.Clear();
        currentStraightCounter = 0;
        debugTurnIndex = 0;
        InitializeRoad();

        if (navigationSource != null)
        {
            navigationSource.ClearRoute();
        }
    }

    private void HandleDeliveryStarted()
    {
        if (DoomDriver.Economy.OrderManager.Instance != null && DoomDriver.Economy.OrderManager.Instance.SelectedOrder != null)
        {
            var order = DoomDriver.Economy.OrderManager.Instance.SelectedOrder;
            ConfigureRouteFromTurns(order.TotalDistance, order.TurnSequence);
            Debug.Log($"[EnvironmentSpawner] Loaded route from selected order '{order.RestaurantName}': {order.TotalDistance:F0}m, {order.TurnCount} turns.");
        }
    }
}
