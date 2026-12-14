using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Lives on the player vehicle. Watches ObstacleSpawner's tracked obstacles and feeds each one that
    /// gets onto the player's straight-ahead path into a pure NearMissApproach. A near-miss = the obstacle
    /// was on the path (min overlap), the player fully left the path without hitting it, and did so late:
    /// measured in seconds before bumper contact (player front reaches obstacle rear), interpolated between frames.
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

        [Tooltip("Logs every judged approach with its escape time and the reason it did / did not count. Enable in a development build to tune NearMissConfig.")]
        [SerializeField] private bool logEvaluations;

        private readonly Dictionary<int, NearMissApproach> approaches = new Dictionary<int, NearMissApproach>(16);
        private readonly List<int> staleApproachIds = new List<int>(8);
        private NearMissDetectionSettings settings;
        private int lastAwardedGroupId = NoGroup;

        // Player body measured from the collider's local size, so body roll / tilt never changes it.
        private Vector3 bodyCenterOffset;
        private float bodyHalfWidth;
        private float bodyHalfLength;

        /// <summary>Fired once per dodged threat (or obstacle group) that met the near-miss rules at contact.</summary>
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
            MeasureBody();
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

        private void MeasureBody()
        {
            Transform body = bodyCollider.transform;
            Vector3 scale = body.lossyScale;

            if (bodyCollider is BoxCollider box)
            {
                bodyCenterOffset = Vector3.Scale(box.center, scale);
                bodyHalfWidth = Mathf.Abs(box.size.x * scale.x) * 0.5f;
                bodyHalfLength = Mathf.Abs(box.size.z * scale.z) * 0.5f;
                return;
            }

            // shortcut: non-box bodies use their world bounds at Awake (car is upright then); switch to a BoxCollider for roll-proof widths.
            Bounds bounds = bodyCollider.bounds;
            bodyCenterOffset = bounds.center - body.position;
            bodyHalfWidth = bounds.extents.x;
            bodyHalfLength = bounds.extents.z;
        }

        private void ResetState()
        {
            approaches.Clear();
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
            Vector3 bodyPosition = bodyCollider.transform.position;
            float playerX = bodyPosition.x + bodyCenterOffset.x;
            float playerFrontZ = bodyPosition.z + bodyCenterOffset.z + bodyHalfLength;
            float now = Time.time;
            IReadOnlyList<ObstacleData> obstacles = obstacleSpawner.ActiveObstacles;

            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleData obstacle = obstacles[i];
                if (obstacle == null || obstacle.obstacleType == ObstacleType.Edge) continue;

                TrackObstacle(obstacle, playerX, playerFrontZ, speed, now);
            }

            PruneStaleApproaches(now);
        }

        private void TrackObstacle(ObstacleData obstacle, float playerX, float playerFrontZ, float speed, float now)
        {
            Vector3 center = obstacle.ColliderCenter;
            float bumperGap = NearMissRules.BumperGap(playerFrontZ, center.z - obstacle.LongitudinalHalfExtent);
            float lateralGap = NearMissRules.LateralGap(playerX, bodyHalfWidth, center.x, obstacle.LateralHalfExtent);
            int id = obstacle.GetInstanceID();

            if (!approaches.TryGetValue(id, out NearMissApproach approach))
            {
                // Only obstacles that get onto the player's path are worth tracking.
                if (!NearMissRules.IsOnPath(settings, bumperGap, speed, lateralGap)) return;
                approach = new NearMissApproach();
            }

            NearMissEvaluation result = approach.Sample(settings, now, bumperGap, lateralGap, speed);
            if (!result.IsResolved)
            {
                approaches[id] = approach;
                return;
            }

            approaches.Remove(id);
            HandleResolved(obstacle, result, speed);
        }

        private void HandleResolved(ObstacleData obstacle, NearMissEvaluation result, float speed)
        {
            if (logEvaluations)
            {
                Debug.Log($"[NearMissDetector] {obstacle.obstacleType}: left path {result.EscapeSecondsBeforeContact:F2}s before contact " +
                          $"(razor<={settings.RazorEscapeSeconds:F2}, close<={settings.CloseEscapeSeconds:F2}), gap at contact {result.ContactGap:F2}m, " +
                          $"speed {speed:F1}m/s (min {settings.MinSpeed:F1}) -> {result.Verdict} {result.Tier}", this);
            }

            if (result.Tier == NearMissTier.None) return;

            // A barricade wall is one dodge, not one reward per barricade.
            if (obstacle.SpawnGroupId != NoGroup && obstacle.SpawnGroupId == lastAwardedGroupId) return;
            lastAwardedGroupId = obstacle.SpawnGroupId;

            OnNearMissDetected?.Invoke(result.Tier, obstacle.obstacleType);
        }

        /// <summary>Drops approaches whose obstacle was destroyed (hit or despawned) before bumper contact.</summary>
        private void PruneStaleApproaches(float now)
        {
            float staleBefore = now - settings.ThreatWindowSeconds * 2f;
            foreach (KeyValuePair<int, NearMissApproach> entry in approaches)
            {
                if (entry.Value.LastSampleTime < staleBefore) staleApproachIds.Add(entry.Key);
            }

            for (int i = 0; i < staleApproachIds.Count; i++)
            {
                approaches.Remove(staleApproachIds[i]);
            }
            staleApproachIds.Clear();
        }
    }
}
