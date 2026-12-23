using System.Collections.Generic;
using UnityEngine;
using DoomDriver.Environment;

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
/// Delegates route sequence planning to RoutePlanQueue and leaves GPS publishing to RouteController.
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

    [Tooltip("If enabled, switching maps also gives ObstacleSpawner the props of the map's Obstacles folder.")]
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

    [Tooltip("Number of straight preview chunks attached to each branch of an intersection so the road ahead never shows an empty void during turns.")]
    [SerializeField, Range(1, 5)] private int branchPreviewChunkCount = 3;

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

    [Header("Finish Line Clearance")]
    [Tooltip("Minimum distance (meters) required between the start of any spawned intersection chunk and the delivery finish line so the finish zone never lands on or right after a turn.")]
    [SerializeField, Min(60f)] private float minIntersectionToFinishDistance = 130f;

    [Tooltip("Safety buffer (meters) before an intersection chunk start where a finish line should also be pushed past the intersection.")]
    [SerializeField, Min(0f)] private float preIntersectionFinishBuffer = 20f;

    private readonly List<GameObject> activeChunks = new List<GameObject>();
    private readonly List<GameObject> detachedBranchBuffer = new List<GameObject>(4);
    private readonly RoutePlanQueue routePlan = new RoutePlanQueue();
    private bool isDeliveryRouteActive = false;
    private bool isInitializingDeliveryRoute = false;
    private float pendingDeliveryTargetDistance = 0f;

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

    public bool TryGetQueuedTurnDistance(float carZ, out float distanceMeters)
    {
        float nextSpawnZ = startZPosition;
        for (int i = activeChunks.Count - 1; i >= 0; i--)
        {
            if (activeChunks[i] == null) continue;
            float len = activeChunks[i].TryGetComponent<RoadChunk>(out var rc) ? rc.ChunkLength : defaultChunkLength;
            nextSpawnZ = activeChunks[i].transform.position.z + len;
            break;
        }

        return routePlan.TryGetQueuedTurnDistance(nextSpawnZ, carZ, defaultChunkLength, out distanceMeters);
    }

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
            ObstacleSpawner.Instance.SetObstaclePrefabs(map.obstaclePrefabs);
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

        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryFailed) return;

        if (activeChunks.Count > 0 && activeChunks[0] != null && activeChunks[0].transform.position.z < destroyZPosition)
        {
            DeleteOldestChunk();
            if (!isWorldTurnInProgress)
            {
                SpawnNextChunkInSequence();
            }
        }
    }

    public void InitializeRoad()
    {
        ClearActiveChunks();

        bool isParkedInLobby = GameManager.Instance != null &&
                               (GameManager.Instance.CurrentState == GameState.DayBriefing ||
                                GameManager.Instance.CurrentState == GameState.OrderSelection);

        float spawnZ = startZPosition;
        for (int i = 0; i < numberOfChunksOnScreen; i++)
        {
            RoadChunkType type = (i < 2 || isParkedInLobby) ? RoadChunkType.Straight : GetNextChunkTypeFromQueue(spawnZ);
            GameObject chunk = SpawnChunk(type, spawnZ);

            float length = defaultChunkLength;
            if (chunk != null && chunk.TryGetComponent<RoadChunk>(out var roadChunk))
            {
                length = roadChunk.ChunkLength;
                if (roadChunk.IsFork) break;
            }

            spawnZ += length;
        }
    }

    public void SetRoute(IEnumerable<RoadChunkType> routeSequence)
    {
        routePlan.SetRoute(routeSequence);
    }

    public void ConfigureRouteFromTurns(float totalDistance, int[] turnSequence)
    {
        float initialLeadDistance = Mathf.Max(0f, startZPosition + 2f * defaultChunkLength);
        routePlan.ConfigureFromTurns(totalDistance, turnSequence, defaultChunkLength, initialLeadDistance, minIntersectionToFinishDistance);
        Debug.Log($"[EnvironmentSpawner] Configured route for distance {totalDistance:F0}m with {turnSequence?.Length ?? 0} turns (Total chunks in queue: {routePlan.Count}).");
    }

    public void AddRecalculationChunks(int extraStraightChunks = 3)
    {
        routePlan.PrependRecalculationChunks(extraStraightChunks);
        Debug.Log($"[EnvironmentSpawner] Recalculating: Injected {extraStraightChunks} extra straight chunks.");
    }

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

    public void ResumeGenerationAfterTurn(RoadChunk intersectionChunk, DashboardNavigationSource.Maneuver direction = DashboardNavigationSource.Maneuver.Left)
    {
        isWorldTurnInProgress = false;
        if (intersectionChunk == null) return;

        float spawnZ;
        detachedBranchBuffer.Clear();
        intersectionChunk.DetachBranchChunks(direction, detachedBranchBuffer);

        if (detachedBranchBuffer.Count > 0)
        {
            spawnZ = intersectionChunk.GetBranchExitWorldPosition(direction).z + branchExitDistanceOffset;

            for (int i = 0; i < detachedBranchBuffer.Count; i++)
            {
                GameObject branchChunk = detachedBranchBuffer[i];
                if (branchChunk == null) continue;

                branchChunk.transform.SetParent(null, true);

                if (!branchChunk.TryGetComponent<WorldMover>(out var mover))
                {
                    mover = branchChunk.AddComponent<WorldMover>();
                }
                mover.enabled = true;

                if (!branchChunk.TryGetComponent<RoadChunk>(out var rc))
                {
                    rc = branchChunk.AddComponent<RoadChunk>();
                }

                activeChunks.Add(branchChunk);
                OnChunkSpawned?.Invoke(rc);

                if (i > 0)
                {
                    routePlan.TryConsumeLeadingStraight();
                }

                float chunkLength = (rc.ChunkLength > 0.1f) ? rc.ChunkLength : defaultChunkLength;
                spawnZ = branchChunk.transform.position.z + chunkLength;
            }

            Debug.Log($"[EnvironmentSpawner] Promoted {detachedBranchBuffer.Count} {direction} preview branch chunk(s) to active road. Next spawn at Z={spawnZ:F2}.");
            detachedBranchBuffer.Clear();
        }
        else
        {
            Vector3 worldBranchExit = intersectionChunk.GetBranchExitWorldPosition(direction);
            spawnZ = worldBranchExit.z + branchExitDistanceOffset;
        }

        while (activeChunks.Count < numberOfChunksOnScreen)
        {
            RoadChunkType nextType = GetNextChunkTypeFromQueue(spawnZ);
            GameObject newChunk = SpawnChunk(nextType, spawnZ);

            float length = defaultChunkLength;
            if (newChunk != null && newChunk.TryGetComponent<RoadChunk>(out var roadChunk))
            {
                length = roadChunk.ChunkLength;
                if (roadChunk.IsFork) break;
            }

            spawnZ += length;
        }
    }

    public bool HasActiveForkAhead() => TryGetForkAhead(out _);

    /// <summary>
    /// Finds the fork the player has not passed yet. The road ends there until the turn is made, so nothing may
    /// spawn beyond it. Not meant to be called every frame.
    /// </summary>
    public bool TryGetForkAhead(out RoadChunk fork)
    {
        for (int i = 0; i < activeChunks.Count; i++)
        {
            if (activeChunks[i] != null && activeChunks[i].TryGetComponent<RoadChunk>(out var rc))
            {
                if (rc.IsFork && rc.transform.position.z + rc.IntersectionCenterZ > -5f)
                {
                    fork = rc;
                    return true;
                }
            }
        }

        fork = null;
        return false;
    }

    private void SpawnNextChunkInSequence()
    {
        if (activeChunks.Count == 0)
        {
            SpawnChunk(GetNextChunkTypeFromQueue(startZPosition), startZPosition);
            return;
        }

        if (HasActiveForkAhead()) return;

        GameObject lastChunk = activeChunks[activeChunks.Count - 1];
        RoadChunk lastRoadChunk = null;
        if (lastChunk != null && lastChunk.TryGetComponent(out lastRoadChunk) && lastRoadChunk.IsFork)
        {
            return;
        }

        float lastChunkZ = (lastChunk != null) ? lastChunk.transform.position.z : 0f;
        float lastChunkLength = (lastRoadChunk != null) ? lastRoadChunk.ChunkLength : defaultChunkLength;

        float spawnZ = lastChunkZ + lastChunkLength;
        SpawnChunk(GetNextChunkTypeFromQueue(spawnZ), spawnZ);
    }

    private RoadChunkType GetNextChunkTypeFromQueue(float plannedSpawnZ)
    {
        bool isDeliveryActive = isDeliveryRouteActive || (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryActive);
        RoadChunkType next = routePlan.DequeueNext(useDebugSequence, debugStraightsBetweenTurns, debugTurnSequence, allowDebugFallback: !isDeliveryActive);

        if (isDeliveryActive && next != RoadChunkType.Straight)
        {
            float estimatedFinishZ = GetEstimatedFinishZ();
            if (!RoutePlanQueue.IsIntersectionSpawnSafe(plannedSpawnZ, estimatedFinishZ, minIntersectionToFinishDistance))
            {
                routePlan.StripPendingTurns();
                return RoadChunkType.Straight;
            }
        }

        return next;
    }

    private float GetEstimatedFinishZ()
    {
        float carZ = VehicleMovement.Instance != null ? VehicleMovement.Instance.transform.position.z : 0f;
        float remaining = (DeliveryProgressTracker.Instance != null && !isInitializingDeliveryRoute)
            ? DeliveryProgressTracker.Instance.RemainingDistance
            : pendingDeliveryTargetDistance;

        return carZ + Mathf.Max(0f, remaining);
    }

    /// <summary>
    /// Checks whether the projected finish line falls on or too close after any already-spawned intersection chunk
    /// ahead of the car, and returns the extra distance needed to push it onto clean straight road.
    /// </summary>
    public bool TryGetFinishLineClearanceAdjustment(float carZ, float remainingDistance, out float extraMetersNeeded)
    {
        extraMetersNeeded = 0f;
        float finishZ = carZ + Mathf.Max(0f, remainingDistance);

        for (int i = 0; i < activeChunks.Count; i++)
        {
            GameObject chunkObj = activeChunks[i];
            if (chunkObj == null || !chunkObj.TryGetComponent<RoadChunk>(out var rc) || !rc.IsIntersection)
                continue;

            float chunkStartZ = chunkObj.transform.position.z;
            if (chunkStartZ + rc.IntersectionCenterZ < carZ - rc.TurnTriggerWindow)
                continue;

            float adjustment = RoutePlanQueue.CalculateClearanceAdjustment(
                chunkStartZ,
                finishZ + extraMetersNeeded,
                preIntersectionFinishBuffer,
                minIntersectionToFinishDistance);

            if (adjustment > 0f)
            {
                extraMetersNeeded += adjustment;
            }
        }

        return extraMetersNeeded > 0.01f;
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

        GameObject newChunk = Instantiate(prefabToSpawn, new Vector3(0f, 0f, spawnZ), Quaternion.identity);

        if (!newChunk.TryGetComponent<RoadChunk>(out var roadChunk))
        {
            roadChunk = newChunk.AddComponent<RoadChunk>();
        }

        ConfigureChunkManeuver(roadChunk, type);

        if (roadChunk.IsIntersection && newChunk.GetComponent<TurnTrigger>() == null)
        {
            newChunk.AddComponent<TurnTrigger>();
        }

        if (newChunk.GetComponent<WorldMover>() == null)
        {
            newChunk.AddComponent<WorldMover>();
        }

        newChunk.tag = "Untagged";
        activeChunks.Add(newChunk);

        if (roadChunk.IsIntersection)
        {
            AttachSideBranchPreviews(roadChunk);
        }

        OnChunkSpawned?.Invoke(roadChunk);
        return newChunk;
    }

    private void ConfigureChunkManeuver(RoadChunk roadChunk, RoadChunkType type)
    {
        if (!roadChunk.IsFork && !roadChunk.IsIntersection) return;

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
            roadChunk.TargetManeuver = (routePlan.DebugTurnIndex % 2 == 0)
                ? DashboardNavigationSource.Maneuver.ForkLeft
                : DashboardNavigationSource.Maneuver.ForkRight;
        }
    }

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
        if (straightPrefabs == null || straightPrefabs.Length == 0) return;

        Vector3 localPos = intersectionChunk.GetBranchExitLocalPosition(direction);
        if (intersectionChunk.ChunkType != RoadChunkType.YFork)
        {
            localPos.x += (direction == DashboardNavigationSource.Maneuver.Left ? -branchExitDistanceOffset : branchExitDistanceOffset);
        }

        Quaternion localRot = intersectionChunk.GetBranchExitLocalRotation(direction);
        Vector3 localForward = localRot * Vector3.forward;
        float accumulatedLength = 0f;
        int previewCount = Mathf.Max(1, branchPreviewChunkCount);

        for (int i = 0; i < previewCount; i++)
        {
            GameObject prefab = PickRandomPrefab(straightPrefabs);
            if (prefab == null) continue;

            GameObject previewChunk = Instantiate(prefab, intersectionChunk.transform);
            previewChunk.name = $"{prefab.name}_Branch_{direction}_{i}";
            previewChunk.transform.localPosition = localPos + localForward * accumulatedLength;
            previewChunk.transform.localRotation = localRot;
            previewChunk.transform.localScale = Vector3.one;

            if (previewChunk.TryGetComponent<WorldMover>(out var mover))
            {
                mover.enabled = false;
            }

            previewChunk.tag = "Untagged";
            intersectionChunk.AddBranchChunk(direction, previewChunk);

            float segmentLength = previewChunk.TryGetComponent<RoadChunk>(out var previewRoad) && previewRoad.ChunkLength > 0.1f
                ? previewRoad.ChunkLength
                : defaultChunkLength;
            accumulatedLength += segmentLength;
        }
    }

    private GameObject PickPrefabForType(RoadChunkType type)
    {
        return type switch
        {
            RoadChunkType.Straight => PickRandomPrefab(straightPrefabs),
            RoadChunkType.TurnLeft or RoadChunkType.TurnRight or RoadChunkType.Crossroads or RoadChunkType.YFork => PickRandomPrefab(yForkPrefabs),
            _ => PickRandomPrefab(straightPrefabs)
        };
    }

    private GameObject PickRandomPrefab(GameObject[] array)
    {
        if (array == null || array.Length == 0) return null;
        return array[Random.Range(0, array.Length)];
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
        isDeliveryRouteActive = false;
        isInitializingDeliveryRoute = false;
        pendingDeliveryTargetDistance = 0f;
        routePlan.ResetAll();
        InitializeRoad();
    }

    private void HandleDeliveryStarted()
    {
        if (DoomDriver.Economy.OrderManager.Instance != null && DoomDriver.Economy.OrderManager.Instance.SelectedOrder != null)
        {
            var order = DoomDriver.Economy.OrderManager.Instance.SelectedOrder;
            isDeliveryRouteActive = true;
            isInitializingDeliveryRoute = true;
            pendingDeliveryTargetDistance = order.TotalDistance;
            try
            {
                ConfigureRouteFromTurns(order.TotalDistance, order.TurnSequence);
                InitializeRoad();
            }
            finally
            {
                isInitializingDeliveryRoute = false;
            }
            Debug.Log($"[EnvironmentSpawner] Loaded route from selected order '{order.RestaurantName}': {order.TotalDistance:F0}m, {order.TurnCount} turns.");
        }
    }
}
