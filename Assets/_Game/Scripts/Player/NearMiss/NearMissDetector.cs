using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.NearMiss
{
    /// <summary>
    /// Lives on the player vehicle. Watches ObstacleSpawner's tracked obstacles and detects near-misses
    /// with NearMissRules. Everything is judged at BUMPER CONTACT: the moment the front of the player's
    /// car reaches the rear of the obstacle (interpolated between frames). At that moment the obstacle
    /// must have been a threat, the dodge must have been late, the side gap tight and the speed high enough.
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

        [Tooltip("Logs every evaluated threat with its contact gap and the reason it did / did not count. Enable in a development build to tune NearMissConfig.")]
        [SerializeField] private bool logEvaluations;

        /// <summary>Per threatened obstacle: last threat moment and the previous frame's sample for interpolation.</summary>
        private struct ThreatState
        {
            public float LastThreatTime;
            public float PreviousBumperGap;
            public float PreviousLateralGap;
            public float PreviousTime;
        }

        private readonly Dictionary<int, ThreatState> threats = new Dictionary<int, ThreatState>(16);
        private readonly List<int> staleThreatIds = new List<int>(8);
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
            threats.Clear();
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

            PruneStaleThreats(now);
        }

        private void TrackObstacle(ObstacleData obstacle, float playerX, float playerFrontZ, float speed, float now)
        {
            Vector3 center = obstacle.ColliderCenter;
            float bumperGap = NearMissRules.BumperGap(playerFrontZ, center.z - obstacle.LongitudinalHalfExtent);
            float lateralGap = NearMissRules.LateralGap(playerX, bodyHalfWidth, center.x, obstacle.LateralHalfExtent);
            int id = obstacle.GetInstanceID();
            bool isTracked = threats.TryGetValue(id, out ThreatState state);

            if (bumperGap > 0f)
            {
                bool isThreat = NearMissRules.IsThreat(bumperGap, speed, settings.ThreatWindowSeconds, lateralGap);
                if (!isThreat && !isTracked) return;

                if (isThreat) state.LastThreatTime = now;
                state.PreviousBumperGap = bumperGap;
                state.PreviousLateralGap = lateralGap;
                state.PreviousTime = now;
                threats[id] = state;
                return;
            }

            // Bumper contact happened between the previous and this frame: judge it exactly once.
            if (!isTracked) return;
            threats.Remove(id);

            float t = NearMissRules.ContactFraction(state.PreviousBumperGap, bumperGap);
            float contactGap = NearMissRules.Interpolate(state.PreviousLateralGap, lateralGap, t);
            float contactTime = NearMissRules.Interpolate(state.PreviousTime, now, t);
            EvaluateContact(obstacle, contactTime - state.LastThreatTime, contactGap, speed);
        }

        private void EvaluateContact(ObstacleData obstacle, float secondsSinceThreat, float contactGap, float speed)
        {
            NearMissTier tier = NearMissRules.EvaluatePass(settings, secondsSinceThreat, contactGap, speed);

            if (logEvaluations)
            {
                Debug.Log($"[NearMissDetector] {obstacle.obstacleType} contact gap={contactGap:F2}m (close<={settings.CloseGap:F2}, razor<={settings.RazorGap:F2}) " +
                          $"dodge={secondsSinceThreat:F2}s before contact (max {settings.LateDodgeSeconds:F2}) speed={speed:F1}m/s (min {settings.MinSpeed:F1}) -> {tier}", this);
            }

            if (tier == NearMissTier.None) return;

            // A barricade wall is one dodge, not one reward per barricade.
            if (obstacle.SpawnGroupId != NoGroup && obstacle.SpawnGroupId == lastAwardedGroupId) return;
            lastAwardedGroupId = obstacle.SpawnGroupId;

            OnNearMissDetected?.Invoke(tier, obstacle.obstacleType);
        }

        /// <summary>Drops tracked threats whose obstacle was destroyed (hit or despawned) before contact.</summary>
        private void PruneStaleThreats(float now)
        {
            float staleBefore = now - (settings.ThreatWindowSeconds + settings.LateDodgeSeconds) * 2f;
            foreach (KeyValuePair<int, ThreatState> entry in threats)
            {
                if (entry.Value.PreviousTime < staleBefore) staleThreatIds.Add(entry.Key);
            }

            for (int i = 0; i < staleThreatIds.Count; i++)
            {
                threats.Remove(staleThreatIds[i]);
            }
            staleThreatIds.Clear();
        }
    }
}
