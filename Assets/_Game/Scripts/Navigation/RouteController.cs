using System;
using UnityEngine;
using DoomDriver.Economy;
using DoomDriver.Navigation;
using DoomDriver.Progression;

/// <summary>
/// Central backend controller for delivery navigation, turn evaluations, and GPS maneuver publishing.
/// Coordinates between EnvironmentSpawner, TurnTrigger, WorldTurnExecutor, and DashboardNavigationSource.
/// </summary>
public class RouteController : MonoBehaviour
{
    public static RouteController Instance { get; private set; }

    [Header("Penalty & Rerouting Settings")]
    [Tooltip("Fallback financial deduction per missed turn when no order is active.")]
    [SerializeField] private float penaltyPerMissedTurn = 3.5f;

    [Tooltip("Share of the order's BasePayout charged per missed turn (clamped between Min and Max).")]
    [SerializeField, Range(0f, 1f)] private float missedTurnBasePayoutFraction = 0.20f;
    [SerializeField, Min(0f)] private float minMissedTurnPenalty = 2.5f;
    [SerializeField, Min(0f)] private float maxMissedTurnPenalty = 7.0f;

    [Tooltip("Number of extra straight road segments injected when recalculating (e.g. 2 chunks ≈ 90–100m).")]
    [SerializeField] private int recalculationChunks = 2;

    [Tooltip("Duration in seconds the GPS displays the orange 'Recalculating...' status before resuming navigation cues.")]
    [SerializeField] private float recalculatingDuration = 2.5f;

    [Header("World Turn Animation")]
    [Tooltip("Default turn duration in seconds for Y-Fork (45-degree) turns.")]
    [SerializeField] private float forkTurnDuration = 0.95f;

    [Tooltip("Default turn duration in seconds for standard 90-degree intersection turns.")]
    [SerializeField] private float sharpTurnDuration = 1.1f;

    [SerializeField] private WorldTurnExecutor worldTurnExecutor;

    [Header("Route State")]
    [SerializeField] private int completedTurnsCount = 0;
    [SerializeField] private int missedTurnsCount = 0;
    [SerializeField] private string currentManeuverId = "";
    [SerializeField] private DashboardNavigationSource.Maneuver currentManeuverDirection = DashboardNavigationSource.Maneuver.Straight;

    private DashboardNavigationSource navigationSource;
    private float recalculatingTimer = 0f;

    public float ForkTurnDuration { get => forkTurnDuration; set => forkTurnDuration = Mathf.Max(0.05f, value); }
    public float SharpTurnDuration { get => sharpTurnDuration; set => sharpTurnDuration = Mathf.Max(0.05f, value); }
    public int CompletedTurnsCount => completedTurnsCount;
    public int MissedTurnsCount => missedTurnsCount;
    public static float CalculateMissedTurnPenalty(float basePayout, float fraction = 0.20f, float minPenalty = 2.5f, float maxPenalty = 7.0f)
    {
        float raw = Mathf.Clamp(basePayout * Mathf.Max(0f, fraction), Mathf.Max(0f, minPenalty), Mathf.Max(minPenalty, maxPenalty));
        return Mathf.Round(raw * 100f) / 100f;
    }

    public float EffectivePenaltyPerMissedTurn
    {
        get
        {
            float basePenalty = OrderManager.Instance != null && OrderManager.Instance.SelectedOrder != null
                ? CalculateMissedTurnPenalty(OrderManager.Instance.SelectedOrder.BasePayout, missedTurnBasePayoutFraction, minMissedTurnPenalty, maxMissedTurnPenalty)
                : penaltyPerMissedTurn;
            return RunPerkRules.GetEffectiveMissedTurnPenalty(
                basePenalty,
                RunProgressionManager.Instance != null && RunProgressionManager.Instance.HasPerk(RoguelikePerkType.NoPenaltyReroute));
        }
    }
    public decimal TotalMissedTurnPenalty => (decimal)(missedTurnsCount * EffectivePenaltyPerMissedTurn);
    public bool HasActiveManeuver => !string.IsNullOrEmpty(currentManeuverId);
    public DashboardNavigationSource.Maneuver CurrentManeuverDirection => currentManeuverDirection;

    public event Action<int> OnCorrectTurn;
    public event Action<int> OnMissedTurn;
    public event Action OnRecalculating;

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

        if (worldTurnExecutor == null)
        {
            worldTurnExecutor = GetComponent<WorldTurnExecutor>() ?? gameObject.AddComponent<WorldTurnExecutor>();
        }
    }

    private void Start()
    {
        navigationSource = UnityEngine.Object.FindFirstObjectByType<DashboardNavigationSource>();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnOrderSelectionStarted += ResetRouteStats;
            GameManager.Instance.OnDeliveryStarted += ResetRouteStats;
        }
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnOrderSelectionStarted -= ResetRouteStats;
            GameManager.Instance.OnDeliveryStarted -= ResetRouteStats;
        }

        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DeliveryActive) return;

        UpdateUpcomingManeuverGPS();
    }

    /// <summary>
    /// Evaluates the outcome of a turn taken by the player at an intersection.
    /// </summary>
    public void ReportTurnOutcome(TurnTrigger trigger, DashboardNavigationSource.Maneuver actual, DashboardNavigationSource.Maneuver expected, bool isCorrect)
    {
        if (navigationSource != null)
        {
            navigationSource.ReportTurnTaken(currentManeuverId, actual);
        }

        if (isCorrect)
        {
            completedTurnsCount++;
            Debug.Log($"<color=green>[RouteController] Correct turn executed!</color> (Total completed: {completedTurnsCount})");
            OnCorrectTurn?.Invoke(completedTurnsCount);
            currentManeuverId = "";
        }
        else
        {
            missedTurnsCount++;
            recalculatingTimer = recalculatingDuration;
            Debug.LogWarning($"<color=orange>[RouteController] Missed turn! Activating Recalculating.</color> (Total misses: {missedTurnsCount}, Penalty: -{TotalMissedTurnPenalty}€)");
            OnMissedTurn?.Invoke(missedTurnsCount);
            OnRecalculating?.Invoke();

            if (EnvironmentSpawner.Instance != null)
            {
                EnvironmentSpawner.Instance.AddRecalculationChunks(recalculationChunks);
            }

            if (navigationSource != null)
            {
                navigationSource.SetRecalculating();
            }

            currentManeuverId = "";
        }
    }

    /// <summary>
    /// Delegates the smooth world pivot turn transition to WorldTurnExecutor.
    /// </summary>
    public void ExecuteWorldTurn(RoadChunk intersectionChunk, DashboardNavigationSource.Maneuver direction)
    {
        if (intersectionChunk == null || worldTurnExecutor == null) return;
        worldTurnExecutor.ExecuteTurn(intersectionChunk, direction, forkTurnDuration, sharpTurnDuration);
    }

    private void UpdateUpcomingManeuverGPS()
    {
        if (recalculatingTimer > 0f)
        {
            recalculatingTimer -= Time.deltaTime;
            return;
        }

        if (navigationSource == null)
        {
            navigationSource = UnityEngine.Object.FindFirstObjectByType<DashboardNavigationSource>();
            if (navigationSource == null) return;
        }

        if (EnvironmentSpawner.Instance == null) return;

        RoadChunk nearestIntersection = null;
        var activeChunks = EnvironmentSpawner.Instance.ActiveChunks;
        for (int i = 0; i < activeChunks.Count; i++)
        {
            if (activeChunks[i] != null && activeChunks[i].TryGetComponent<RoadChunk>(out var chunk))
            {
                if (chunk.IsIntersection && chunk.GetDistanceToCenter() >= -chunk.TurnTriggerWindow)
                {
                    if (chunk.TryGetComponent<TurnTrigger>(out var trigger) && trigger.HasTriggered)
                    {
                        continue;
                    }

                    nearestIntersection = chunk;
                    break;
                }
            }
        }

        bool hasGoalDistance = DeliveryProgressTracker.Instance != null;
        float remainingToGoal = hasGoalDistance
            ? Mathf.Max(0f, DeliveryProgressTracker.Instance.RemainingDistance)
            : float.PositiveInfinity;

        // Ignore intersections that lie past the delivery destination
        if (nearestIntersection != null)
        {
            float distToIntersection = Mathf.Max(0f, nearestIntersection.GetDistanceToCenter());
            if (hasGoalDistance && remainingToGoal <= distToIntersection)
            {
                nearestIntersection = null;
            }
        }

        if (nearestIntersection != null)
        {
            float remainingMeters = Mathf.Max(0f, nearestIntersection.GetDistanceToCenter());

            if (nearestIntersection.ChunkType == RoadChunkType.YFork)
            {
                bool targetRight = nearestIntersection.TargetManeuver == DashboardNavigationSource.Maneuver.Right ||
                                   nearestIntersection.TargetManeuver == DashboardNavigationSource.Maneuver.ForkRight;
                currentManeuverDirection = targetRight
                    ? DashboardNavigationSource.Maneuver.ForkRight
                    : DashboardNavigationSource.Maneuver.ForkLeft;
            }
            else
            {
                currentManeuverDirection = nearestIntersection.TargetManeuver != DashboardNavigationSource.Maneuver.Straight
                    ? nearestIntersection.TargetManeuver
                    : nearestIntersection.ChunkType switch
                    {
                        RoadChunkType.TurnLeft => DashboardNavigationSource.Maneuver.Left,
                        RoadChunkType.TurnRight => DashboardNavigationSource.Maneuver.Right,
                        _ => DashboardNavigationSource.Maneuver.Straight
                    };
            }

            currentManeuverId = $"delivery-turn-{nearestIntersection.GetInstanceID()}";
            navigationSource.Publish(currentManeuverId, currentManeuverDirection, remainingMeters);
        }
        else if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryActive)
        {
            float carZ = VehicleMovement.Instance != null ? VehicleMovement.Instance.transform.position.z : 0f;
            bool hasQueuedTurn = EnvironmentSpawner.Instance.TryGetQueuedTurnDistance(carZ, out float queuedTurnDist);

            if (hasQueuedTurn && (!hasGoalDistance || queuedTurnDist < remainingToGoal))
            {
                currentManeuverId = "delivery-straight-corridor";
                currentManeuverDirection = DashboardNavigationSource.Maneuver.Straight;
                navigationSource.Publish(currentManeuverId, currentManeuverDirection, queuedTurnDist);
            }
            else if (hasGoalDistance)
            {
                currentManeuverId = "delivery-destination";
                currentManeuverDirection = DashboardNavigationSource.Maneuver.Destination;
                navigationSource.Publish(currentManeuverId, currentManeuverDirection, remainingToGoal);
            }
            else
            {
                currentManeuverId = "delivery-straight-corridor";
                currentManeuverDirection = DashboardNavigationSource.Maneuver.Straight;
                navigationSource.Publish(currentManeuverId, currentManeuverDirection, 150f);
            }
        }
        else if (HasActiveManeuver)
        {
            currentManeuverId = "";
            navigationSource.ClearRoute();
        }
    }

    public void ResetRouteStats()
    {
        completedTurnsCount = 0;
        missedTurnsCount = 0;
        currentManeuverId = "";
        recalculatingTimer = 0f;

        if (navigationSource != null)
        {
            navigationSource.ClearRoute();
        }
    }
}
