using System.Collections.Generic;
using DoomDriver.Traffic;
using UnityEngine;

/// <summary>
/// Spawns static obstacles only: roadworks that close the left or right lane, and small clutter at the curb.
/// Moving cars belong to TrafficManager; its lane occupancy keeps roadworks off cars. The center lane always stays open.
/// </summary>
public class ObstacleSpawner : MonoBehaviour
{
    private const float PrepopulateStep = 5f;
    private const float RetryDistance = 5f;
    private const float BarricadeCorridorMargin = 45f;
    private const float GutterRoadworkMargin = 15f;

    public static ObstacleSpawner Instance { get; private set; }

    [Header("Static Props")]
    [Tooltip("Props of the active map (EnvironmentSpawner replaces them on a map switch). Their ObstacleData.Placement decides how each one is used.")]
    [SerializeField] private GameObject[] obstaclePrefabs;

    [Tooltip("Used to keep roadworks away from moving cars. Without it, only the fork and finish rules apply.")]
    [SerializeField] private TrafficManager trafficManager;

    [Header("Roadworks (lane closures)")]
    [Tooltip("Min / max driving distance between the starts of two sites.")]
    [SerializeField] private Vector2 roadworkSpacing = new Vector2(95f, 140f);
    [Tooltip("Min / max length of a site.")]
    [SerializeField] private Vector2 roadworkLength = new Vector2(12f, 20f);
    [SerializeField, Min(1f)] private float markerSpacing = 3f;
    [Tooltip("No traffic car may be closer than this before a new site: it needs room to merge.")]
    [SerializeField, Min(10f)] private float trafficClearance = 45f;
    [SerializeField, Min(0f)] private float forkClearance = 55f;
    [SerializeField, Min(0f)] private float finishClearance = 60f;

    [Header("Curb Clutter")]
    [Tooltip("Min / max driving distance between two props at the curb.")]
    [SerializeField] private Vector2 gutterSpacing = new Vector2(28f, 50f);
    [Tooltip("Distance of the prop's inner edge from the road center. Outer lanes are centered on 3; traffic reaches 4.26.")]
    [SerializeField, Min(4.3f)] private float gutterInnerEdge = 4.35f;

    [Header("Spawn Settings")]
    [Tooltip("Distance in meters ahead where obstacles appear. Increase if they seem to pop up suddenly.")]
    [SerializeField] private float spawnDistanceForward = 160f;

    [Tooltip("Safe clear road distance in meters at the start of a delivery before pre-populated obstacles begin.")]
    [SerializeField, Min(15f)] private float initialSafeClearance = 65f;

    [SerializeField] private float laneDistance = 3f;

    [Tooltip("Height (Y) at which obstacles appear. Change to negative if they float above the ground.")]
    [SerializeField] private float spawnYOffset = 0f;

    private readonly List<ObstacleData> activeObstacles = new List<ObstacleData>(32);
    private readonly List<ObstacleData> gutterProps = new List<ObstacleData>(8);
    private readonly List<ObstacleData> laneBlockers = new List<ObstacleData>(8);
    private readonly List<ObstacleData> laneMarkers = new List<ObstacleData>(4);
    private readonly List<ObstacleData> warningSigns = new List<ObstacleData>(4);
    private int nextSpawnGroupId = 1;
    private float metersToRoadwork;
    private float metersToGutterProp;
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

        SetObstaclePrefabs(obstaclePrefabs);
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

    /// <summary>Replaces the props (map switch) and sorts them by their placement.</summary>
    public void SetObstaclePrefabs(GameObject[] prefabs)
    {
        obstaclePrefabs = prefabs;
        gutterProps.Clear();
        laneBlockers.Clear();
        laneMarkers.Clear();
        warningSigns.Clear();
        if (prefabs == null) return;

        for (int i = 0; i < prefabs.Length; i++)
        {
            GameObject prefab = prefabs[i];
            if (prefab == null) continue;

            if (!prefab.TryGetComponent(out ObstacleData data) || data.Placement == ObstaclePlacement.None || !prefab.TryGetComponent(out WorldMover _))
            {
                Debug.LogWarning($"[ObstacleSpawner] '{prefab.name}' has no placement or WorldMover and will not spawn. Run DoomDriver > Gameplay > Traffic > Set Up Moving Traffic.", prefab);
                continue;
            }

            if ((data.Placement & ObstaclePlacement.Gutter) != 0) gutterProps.Add(data);
            if ((data.Placement & ObstaclePlacement.LaneBlocker) != 0) laneBlockers.Add(data);
            if ((data.Placement & ObstaclePlacement.LaneMarker) != 0) laneMarkers.Add(data);
            if ((data.Placement & ObstaclePlacement.WarningSign) != 0) warningSigns.Add(data);
        }
    }

    private void HandleDeliveryStarted()
    {
        needsInitialPrepopulate = true;
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive) return;
        if (EnvironmentSpawner.Instance != null && EnvironmentSpawner.Instance.IsWorldTurnInProgress) return;

        if (needsInitialPrepopulate)
        {
            needsInitialPrepopulate = false;
            for (float z = initialSafeClearance; z < spawnDistanceForward; z += PrepopulateStep)
            {
                AdvanceSpawning(PrepopulateStep, z);
            }
        }

        float currentSpeed = WorldSpeedController.Instance != null ? WorldSpeedController.Instance.CurrentSpeed : 0f;
        AdvanceSpawning(currentSpeed * Time.deltaTime, spawnDistanceForward);
    }

    /// <summary>Counts down the driven meters and spawns whatever is due at targetZ.</summary>
    private void AdvanceSpawning(float meters, float targetZ)
    {
        metersToRoadwork -= meters;
        if (metersToRoadwork <= 0f)
        {
            metersToRoadwork = TrySpawnRoadwork(targetZ) ? Random.Range(roadworkSpacing.x, roadworkSpacing.y) : RetryDistance;
        }

        metersToGutterProp -= meters;
        if (metersToGutterProp <= 0f)
        {
            metersToGutterProp = TrySpawnGutterProp(targetZ) ? Random.Range(gutterSpacing.x, gutterSpacing.y) : RetryDistance;
        }
    }

    private bool TrySpawnRoadwork(float startZ)
    {
        if (laneBlockers.Count == 0) return false;

        float length = Random.Range(roadworkLength.x, roadworkLength.y);
        float endZ = startZ + length;
        if (!RoadworkPlanner.IsSiteAllowed(endZ, GetForkCenterZ(), forkClearance, GetFinishZ(), finishClearance)) return false;

        PruneNullObstacles();
        if (HasBarricadeInZRange(startZ - BarricadeCorridorMargin, endZ + BarricadeCorridorMargin)) return false;

        int freeLanes = trafficManager != null ? trafficManager.GetFreeLaneMask(startZ - trafficClearance, endZ + 10f) : RoadLanes.AllMask;
        int blockedLanes = trafficManager != null ? trafficManager.GetBlockedLaneMask(startZ - BarricadeCorridorMargin, endZ + BarricadeCorridorMargin) : 0;
        int closedLane = RoadworkPlanner.PickClosedLane(freeLanes, blockedLanes, Random.value);
        if (closedLane < 0) return false;

        ClearEdgeObstaclesInZRange(startZ - GutterRoadworkMargin, endZ + GutterRoadworkMargin);
        SpawnClosedLane(closedLane, startZ, length, nextSpawnGroupId++);
        return true;
    }

    /// <summary>Sign first, a blocker at both ends, cones in between (or more blockers on maps without cones).</summary>
    private void SpawnClosedLane(int lane, float startZ, float length, int groupId)
    {
        float laneX = RoadLanes.CenterX(lane, laneDistance);
        float firstBlockerZ = startZ;
        if (warningSigns.Count > 0)
        {
            Spawn(PickRandom(warningSigns), laneX, startZ, ObstacleType.Barricade, groupId);
            firstBlockerZ += 4f;
        }

        float lastZ = startZ + length;
        Spawn(PickRandom(laneBlockers), laneX, firstBlockerZ, ObstacleType.Barricade, groupId);
        Spawn(PickRandom(laneBlockers), laneX, lastZ, ObstacleType.Barricade, groupId);

        bool hasMarkers = laneMarkers.Count > 0;
        float step = hasMarkers ? markerSpacing : markerSpacing * 2f;
        float side = -1f;
        for (float z = firstBlockerZ + step; z < lastZ - step * 0.5f; z += step)
        {
            // Cones alternate between the lane's edges, still inside their own lane.
            float x = hasMarkers ? laneX + side : laneX;
            Spawn(PickRandom(hasMarkers ? laneMarkers : laneBlockers), x, z, ObstacleType.Barricade, groupId);
            side = -side;
        }
    }

    private bool TrySpawnGutterProp(float targetZ)
    {
        if (gutterProps.Count == 0) return false;
        // The curb bends away at a fork, and there is no road behind it.
        if (targetZ > GetForkCenterZ() - forkClearance * 0.5f || targetZ > GetFinishZ()) return false;

        PruneNullObstacles();
        if (HasBarricadeInZRange(targetZ - GutterRoadworkMargin, targetZ + GutterRoadworkMargin)) return false;
        float side = Random.value < 0.5f ? -1f : 1f;
        ObstacleData prop = Spawn(PickRandom(gutterProps), 0f, targetZ, ObstacleType.Edge, nextSpawnGroupId++);

        // Aligned by its inner edge, so every prop sticks out into the road by the same amount.
        prop.transform.position += Vector3.right * (side * (gutterInnerEdge + prop.LateralHalfExtent));
        return true;
    }

    private ObstacleData Spawn(ObstacleData prefab, float x, float z, ObstacleType type, int groupId)
    {
        ObstacleData obstacle = Instantiate(prefab, new Vector3(x, spawnYOffset, z), Quaternion.identity);
        obstacle.obstacleType = type;
        // Off on the prefab: road chunks use the same props as decoration, which must not move or hurt on its own.
        obstacle.gameObject.tag = "Obstacle";
        if (obstacle.TryGetComponent(out WorldMover mover)) mover.enabled = true;
        obstacle.MeasureColliders();
        // Model pivots are not always centered; a barrier has to sit in the middle of the lane it closes.
        obstacle.transform.position -= Vector3.right * obstacle.ColliderCenterOffset.x;
        obstacle.BeginSpawn(groupId);
        activeObstacles.Add(obstacle);
        return obstacle;
    }

    private static ObstacleData PickRandom(List<ObstacleData> prefabs) => prefabs[Random.Range(0, prefabs.Count)];

    private static float GetForkCenterZ()
    {
        return EnvironmentSpawner.Instance != null && EnvironmentSpawner.Instance.TryGetForkAhead(out RoadChunk fork)
            ? fork.GetDistanceToCenter()
            : float.PositiveInfinity;
    }

    private static float GetFinishZ()
    {
        if (DeliveryProgressTracker.Instance == null) return float.PositiveInfinity;
        float carZ = VehicleMovement.Instance != null ? VehicleMovement.Instance.transform.position.z : 0f;
        return carZ + DeliveryProgressTracker.Instance.RemainingDistance;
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
    /// Removes all active tracked obstacles in the scene and restarts the spawn schedule.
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
        Instance.metersToRoadwork = Random.Range(0f, Instance.roadworkSpacing.x);
        Instance.metersToGutterProp = Random.Range(0f, Instance.gutterSpacing.x);
    }

    private bool HasBarricadeInZRange(float minZ, float maxZ)
    {
        for (int i = 0; i < activeObstacles.Count; i++)
        {
            ObstacleData obs = activeObstacles[i];
            if (obs == null || obs.obstacleType != ObstacleType.Barricade) continue;
            float z = obs.transform.position.z;
            if (z >= minZ && z <= maxZ) return true;
        }
        return false;
    }

    private void ClearEdgeObstaclesInZRange(float minZ, float maxZ)
    {
        for (int i = activeObstacles.Count - 1; i >= 0; i--)
        {
            ObstacleData obs = activeObstacles[i];
            if (obs == null)
            {
                activeObstacles.RemoveAt(i);
                continue;
            }

            if (obs.obstacleType != ObstacleType.Edge) continue;
            float z = obs.transform.position.z;
            if (z >= minZ && z <= maxZ)
            {
                activeObstacles.RemoveAt(i);
                Destroy(obs.gameObject);
            }
        }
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
