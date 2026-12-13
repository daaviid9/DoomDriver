using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Lives on the player vehicle. Watches ObstacleSpawner's tracked obstacles and detects near-misses
    /// using NearMissRules: an obstacle must first become a real threat (on the player's line inside the
    /// reaction window), the player must leave that line late, and the obstacle must then pass with a
    /// tight, non-overlapping side gap at speed.
    /// Detection only: no scoring, money, UI or VFX. Adds no colliders to obstacles.
    /// </summary>
    public class NearMissDetector : MonoBehaviour
    {
        private const int NoGroup = 0;

        [SerializeField] private NearMissConfig config;

        [Tooltip("The player's hit collider. Defaults to the Collider on this GameObject.")]
        [SerializeField] private Collider bodyCollider;

        [Tooltip("Used to ignore scripted turn maneuvers. Defaults to the VehicleMovement on this GameObject.")]
        [SerializeField] private VehicleMovement movement;

        [Tooltip("Defaults to ObstacleSpawner.Instance.")]
        [SerializeField] private ObstacleSpawner obstacleSpawner;

        [Tooltip("Logs every evaluated threat with its side gap. Enable in a development build to tune NearMissConfig.")]
        [SerializeField] private bool logEvaluations;

        // Obstacle instance id -> Time.time of the last frame it was a threat.
        private readonly Dictionary<int, float> lastThreatTimes = new Dictionary<int, float>(16);
        private readonly List<int> staleThreatIds = new List<int>(8);
        private NearMissDetectionSettings settings;
        private int lastAwardedGroupId = NoGroup;

        /// <summary>Fired once per dodged threat (or obstacle group) that passed with a tight gap.</summary>
        public event Action<NearMissTier, ObstacleType> OnNearMissDetected;

        private void Awake()
        {
            if (bodyCollider == null) bodyCollider = GetComponent<Collider>();
            if (movement == null) movement = GetComponent<VehicleMovement>();

            if (config == null || bodyCollider == null)
            {
                Debug.LogError("[NearMissDetector] Missing NearMissConfig or body Collider. Near-miss detection disabled.", this);
                enabled = false;
                return;
            }

            settings = config.ToDetectionSettings();
        }

        private void Start()
        {
            if (obstacleSpawner == null) obstacleSpawner = ObstacleSpawner.Instance;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted += ResetState;
            }
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnDeliveryStarted -= ResetState;
            }
        }

        private void ResetState()
        {
            lastThreatTimes.Clear();
            lastAwardedGroupId = NoGroup;
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.DeliveryActive) return;
            if (obstacleSpawner == null) return;

            // Scripted turns move the car for the player; nothing during them is a skill dodge.
            if (movement != null && movement.IsTurnManeuverActive)
            {
                ResetState();
                return;
            }

            float speed = WorldSpeedController.Instance != null ? WorldSpeedController.Instance.CurrentSpeed : 0f;
            Bounds body = bodyCollider.bounds;
            IReadOnlyList<ObstacleData> obstacles = obstacleSpawner.ActiveObstacles;

            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleData obstacle = obstacles[i];
                if (obstacle == null || obstacle.obstacleType == ObstacleType.Edge) continue;

                TrackObstacle(obstacle, body, speed);
            }

            PruneStaleThreats();
        }

        private void TrackObstacle(ObstacleData obstacle, Bounds body, float speed)
        {
            Vector3 center = obstacle.ColliderCenter;
            float distanceAhead = center.z - body.center.z;
            float gap = NearMissRules.LateralGap(body.center.x, body.extents.x, center.x, obstacle.LateralHalfExtent);
            int id = obstacle.GetInstanceID();

            if (distanceAhead > 0f)
            {
                if (NearMissRules.IsThreat(distanceAhead, speed, settings.ThreatWindowSeconds, gap))
                {
                    lastThreatTimes[id] = Time.time;
                }
                return;
            }

            // Passed: only obstacles that were a threat are evaluated, and each only once.
            if (!lastThreatTimes.TryGetValue(id, out float lastThreatTime)) return;
            lastThreatTimes.Remove(id);

            EvaluatePass(obstacle, Time.time - lastThreatTime, gap, speed);
        }

        private void EvaluatePass(ObstacleData obstacle, float secondsSinceThreat, float gap, float speed)
        {
            NearMissTier tier = NearMissRules.EvaluatePass(settings, secondsSinceThreat, gap, speed);

            if (logEvaluations)
            {
                Debug.Log($"[NearMissDetector] Passed threat {obstacle.obstacleType} gap={gap:F2}m sinceThreat={secondsSinceThreat:F2}s speed={speed:F1}m/s -> {tier}", this);
            }

            if (tier == NearMissTier.None) return;

            // A barricade wall is one dodge, not one reward per barricade.
            if (obstacle.SpawnGroupId != NoGroup && obstacle.SpawnGroupId == lastAwardedGroupId) return;
            lastAwardedGroupId = obstacle.SpawnGroupId;

            OnNearMissDetected?.Invoke(tier, obstacle.obstacleType);
        }

        /// <summary>Drops threats whose obstacle was destroyed (hit or despawned) and never passed.</summary>
        private void PruneStaleThreats()
        {
            float staleBefore = Time.time - (settings.ThreatWindowSeconds + settings.LateDodgeSeconds) * 2f;
            foreach (KeyValuePair<int, float> entry in lastThreatTimes)
            {
                if (entry.Value < staleBefore) staleThreatIds.Add(entry.Key);
            }

            for (int i = 0; i < staleThreatIds.Count; i++)
            {
                lastThreatTimes.Remove(staleThreatIds[i]);
            }
            staleThreatIds.Clear();
        }
    }
}
