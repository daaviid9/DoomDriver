using System.Collections;
using System.Collections.Generic;
using DoomDriver.Traffic;
using UnityEngine;

namespace DoomDriver.Navigation
{
    /// <summary>
    /// Executes the physical world pivot turn transition around an intersection chunk.
    /// Rigidly pivots all active road chunks and nearby static obstacles together with the intersection
    /// (traffic cars follow the fork chunk on their own, see TrafficManager)
    /// and rotates the scene's directional light in lockstep so the road never tears under the car.
    /// </summary>
    public class WorldTurnExecutor : MonoBehaviour
    {
        [Header("Bezier Curve Tuning")]
        [Tooltip("Distance past intersection center along the Y-fork branch where the turn completes.")]
        [SerializeField, Min(6f)] private float forkExitDistancePastCenter = 26f;

        [Tooltip("Tangent handle length for Y-fork Cubic Bezier entry/exit smoothness.")]
        [SerializeField, Min(0.5f)] private float forkCurveHandleLength = 9.3f;

        [Tooltip("Distance past intersection center along a 90-degree branch where the turn completes.")]
        [SerializeField, Min(6f)] private float sharpExitDistancePastCenter = 20f;

        [Tooltip("Tangent handle length for 90-degree Cubic Bezier entry/exit smoothness.")]
        [SerializeField, Min(0.5f)] private float sharpCurveHandleLength = 2.5f;

        [Tooltip("Minimum effective forward speed (m/s) used to advance the turn curve if the player brakes mid-turn.")]
        [SerializeField, Min(2f)] private float minTurnSpeed = 5f;

        [Tooltip("Center-to-center distance between lanes, used to keep the player in the lane they turned from on Y-forks.")]
        [SerializeField, Min(1f)] private float laneDistance = 3f;

        [Header("Turn Traffic Assist")]
        [SerializeField] private TrafficManager trafficManager;
        [SerializeField, Min(1f)] private float turnAssistFollowGap = 10f;
        [SerializeField, Min(0.5f)] private float turnAssistSafeGap = 4f;
        [SerializeField, Min(1f)] private float turnAssistDeceleration = 12f;
        [SerializeField, Min(1f)] private float turnAssistMaxClosingSpeed = 10f;

        [Header("High-Speed Corner Feel")]
        [SerializeField, Min(8f)] private float highSpeedCornerThreshold = 17f;
        [SerializeField, Min(0f)] private float maxCornerShakeMagnitude = 0.04f;

        [Header("Atmosphere Sync")]
        [Tooltip("Directional light rotated with the world during turns so sun/moon disc and shadows turn seamlessly. Auto-resolved if empty.")]
        [SerializeField] private Light directionalLight;

        [SerializeField] private bool rotateDirectionalLightWithWorld = true;

        private struct TurnFollower
        {
            public Transform Transform;
            public WorldMover Mover;
            public bool WasMoverEnabled;
            public Vector3 LocalOffsetFromIntersection;
            public Quaternion LocalRotation;
        }

        private readonly List<TurnFollower> followers = new List<TurnFollower>(16);

        /// <summary>Slowest pace of a turn, even when the player brakes.</summary>
        public float MinTurnSpeed => minTurnSpeed;

        /// <summary>Lane index (0 = left, 1 = center, 2 = right) the active turn aims to exit into.</summary>
        public int ActiveTurnTargetLane { get; private set; } = 1;

        /// <summary>The scripted turn begins: (intersection, isLeft). The player has no control until it completes.</summary>
        public event System.Action<RoadChunk, bool> OnTurnStarted;

        /// <summary>The branch is straight ahead now: (intersection, isLeft). Not raised for an aborted turn.</summary>
        public event System.Action<RoadChunk, bool> OnTurnCompleted;

        private void Awake()
        {
            ResolveDirectionalLight();
            if (trafficManager == null) trafficManager = FindFirstObjectByType<TrafficManager>();
        }

        public void ExecuteTurn(
            RoadChunk intersectionChunk,
            DashboardNavigationSource.Maneuver direction,
            float defaultForkDuration = 0.95f,
            float defaultSharpDuration = 1.1f)
        {
            if (intersectionChunk == null) return;
            StartCoroutine(WorldTurnRoutine(intersectionChunk, direction, defaultForkDuration, defaultSharpDuration));
        }

        private void ResolveDirectionalLight()
        {
            if (directionalLight != null) return;

            if (RenderSettings.sun != null && RenderSettings.sun.type == LightType.Directional)
            {
                directionalLight = RenderSettings.sun;
                return;
            }

            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i].type == LightType.Directional)
                {
                    directionalLight = lights[i];
                    return;
                }
            }
        }

        private IEnumerator WorldTurnRoutine(
            RoadChunk intersectionChunk,
            DashboardNavigationSource.Maneuver direction,
            float defaultForkDuration,
            float defaultSharpDuration)
        {
            bool isFork = intersectionChunk.ChunkType == RoadChunkType.YFork;
            bool isLeft = direction == DashboardNavigationSource.Maneuver.Left ||
                          direction == DashboardNavigationSource.Maneuver.ForkLeft;

            if (EnvironmentSpawner.Instance != null)
            {
                EnvironmentSpawner.Instance.IsWorldTurnInProgress = true;
                EnvironmentSpawner.Instance.PruneChunksAheadOf(intersectionChunk.gameObject);
            }

            if (VehicleMovement.Instance != null)
            {
                VehicleMovement.Instance.BeginExternalTurnManeuver(isFork);
            }

            if (!isFork && CameraShake.Instance != null)
            {
                float fallbackDuration = isFork ? defaultForkDuration : defaultSharpDuration;
                float shakeDur = (intersectionChunk.TurnDuration > 0f ? intersectionChunk.TurnDuration : fallbackDuration) * 0.5f;
                CameraShake.Instance.Shake(shakeDur, 0.12f);
            }

            WorldMover worldMover = intersectionChunk.GetComponent<WorldMover>();
            if (worldMover != null)
            {
                worldMover.enabled = false;
            }

            Transform intersectionTr = intersectionChunk.transform;
            Vector3 chunkPos0 = intersectionTr.position;
            Quaternion initialRot = intersectionTr.rotation;
            Quaternion invInitialRot = Quaternion.Inverse(initialRot);

            float startCarX = VehicleMovement.Instance != null ? VehicleMovement.Instance.transform.position.x : 0f;
            Vector3 entryLocal = invInitialRot * (new Vector3(startCarX, 0f, 0f) - chunkPos0);
            entryLocal.y = 0f;

            Vector3 centerLocal = new Vector3(0f, 0f, intersectionChunk.IntersectionCenterZ);
            Vector3 branchExitLocal = intersectionChunk.GetBranchExitLocalPosition(direction);
            Vector3 branchDirLocal = branchExitLocal - centerLocal;
            branchDirLocal.y = 0f;

            float exitDist = isFork ? forkExitDistancePastCenter : sharpExitDistancePastCenter;
            float handleLen = isFork ? forkCurveHandleLength : sharpCurveHandleLength;
            float targetWorldAngle = isLeft ? intersectionChunk.TurnAngle : -intersectionChunk.TurnAngle;
            float targetExitX = isFork ? TurnBezierCurve.ChooseForkExitLaneX(startCarX, isLeft, laneDistance) : 0f;
            ActiveTurnTargetLane = Mathf.Clamp(Mathf.RoundToInt(targetExitX / laneDistance) + 1, 0, 2);
            TurnBezierCurve curve = TurnBezierCurve.BuildForIntersection(entryLocal, centerLocal, branchDirLocal, exitDist, handleLen, targetExitX);

            CollectFollowers(intersectionChunk.gameObject, chunkPos0, invInitialRot);
            OnTurnStarted?.Invoke(intersectionChunk, isLeft);

            float distanceTraveled = 0f;
            float previousAngle = 0f;

            while (distanceTraveled < curve.ArcLength)
            {
                if (intersectionChunk == null)
                {
                    ActiveTurnTargetLane = 1;
                    VehicleMovement.Instance?.EndTurnManeuver();
                    RestoreFollowers();
                    yield break;
                }

                if (PauseController.Instance != null && PauseController.Instance.IsPaused)
                {
                    yield return null;
                    continue;
                }

                float dt = Time.deltaTime;
                if (isFork && trafficManager != null && WorldSpeedController.Instance != null
                    && trafficManager.TryGetLeadCarInTurn(out float leadGap, out float leadSpeed)
                    && TrafficSimulation.ComputeTurnAssist(
                        WorldSpeedController.Instance.CurrentSpeed,
                        leadGap,
                        leadSpeed,
                        turnAssistFollowGap,
                        turnAssistSafeGap,
                        turnAssistDeceleration,
                        turnAssistMaxClosingSpeed,
                        out float assistTarget,
                        out float assistDecel))
                {
                    WorldSpeedController.Instance.MatchTurnLeadSpeed(assistTarget, assistDecel, dt);
                }

                float speed = WorldSpeedController.Instance != null
                    ? Mathf.Max(minTurnSpeed, WorldSpeedController.Instance.CurrentSpeed)
                    : minTurnSpeed;
                distanceTraveled = Mathf.Min(curve.ArcLength, distanceTraveled + speed * dt);

                float t = Mathf.Clamp01(distanceTraveled / curve.ArcLength);
                if (isFork && speed > highSpeedCornerThreshold && CameraShake.Instance != null)
                {
                    float apexWeight = Mathf.Sin(Mathf.Pow(t, 0.75f) * Mathf.PI);
                    float over = Mathf.Clamp01((speed - highSpeedCornerThreshold) / 11f);
                    if (apexWeight > 0.2f)
                    {
                        CameraShake.Instance.ShakeIfStronger(0.08f, maxCornerShakeMagnitude * over * apexWeight);
                    }
                }
                float carWorldX = Mathf.Lerp(startCarX, targetExitX, Mathf.SmoothStep(0f, 1f, t));
                float currentAngle = TurnBezierCurve.EvaluateMonotonicWorldAlignmentAngle(t, targetWorldAngle);
                float deltaAngle = currentAngle - previousAngle;
                previousAngle = currentAngle;

                ApplyCurvePose(intersectionChunk, chunkPos0.y, initialRot, curve, t, carWorldX, currentAngle);
                VehicleMovement.Instance?.UpdateExternalTurnManeuver(carWorldX, t, isLeft, isFork);
                RotateDirectionalLight(deltaAngle);

                yield return null;
            }

            float remainingLightAngle = targetWorldAngle - previousAngle;
            ApplyCurvePose(intersectionChunk, chunkPos0.y, initialRot, curve, 1f, targetExitX, targetWorldAngle);
            VehicleMovement.Instance?.UpdateExternalTurnManeuver(targetExitX, 1f, isLeft, isFork);
            RotateDirectionalLight(remainingLightAngle);

            if (worldMover != null && intersectionChunk != null)
            {
                worldMover.enabled = true;
            }
            RestoreFollowers();

            if (EnvironmentSpawner.Instance != null && intersectionChunk != null)
            {
                EnvironmentSpawner.Instance.ResumeGenerationAfterTurn(intersectionChunk, direction);
            }

            // Place traffic cars on their final road poses before re-enabling collisions.
            if (intersectionChunk != null) OnTurnCompleted?.Invoke(intersectionChunk, isLeft);
            VehicleMovement.Instance?.EndTurnManeuver(targetExitX);
            ActiveTurnTargetLane = 1;
        }

        private void CollectFollowers(GameObject intersectionObj, Vector3 chunkPos0, Quaternion invInitialRot)
        {
            followers.Clear();

            if (EnvironmentSpawner.Instance != null)
            {
                IReadOnlyList<GameObject> activeChunks = EnvironmentSpawner.Instance.ActiveChunks;
                for (int i = 0; i < activeChunks.Count; i++)
                {
                    GameObject chunkObj = activeChunks[i];
                    if (chunkObj == null || chunkObj == intersectionObj) continue;
                    RegisterFollower(chunkObj, chunkPos0, invInitialRot);
                }
            }

            if (ObstacleSpawner.Instance != null)
            {
                IReadOnlyList<ObstacleData> activeObstacles = ObstacleSpawner.Instance.ActiveObstacles;
                for (int i = 0; i < activeObstacles.Count; i++)
                {
                    ObstacleData obs = activeObstacles[i];
                    if (obs == null) continue;
                    RegisterFollower(obs.gameObject, chunkPos0, invInitialRot);
                }
            }
        }

        private void RegisterFollower(GameObject obj, Vector3 chunkPos0, Quaternion invInitialRot)
        {
            Transform tr = obj.transform;
            WorldMover mover = obj.GetComponent<WorldMover>();
            bool wasEnabled = mover != null && mover.enabled;
            if (mover != null)
            {
                mover.enabled = false;
            }

            followers.Add(new TurnFollower
            {
                Transform = tr,
                Mover = mover,
                WasMoverEnabled = wasEnabled,
                LocalOffsetFromIntersection = invInitialRot * (tr.position - chunkPos0),
                LocalRotation = invInitialRot * tr.rotation
            });
        }

        private void ApplyCurvePose(
            RoadChunk intersectionChunk,
            float baseY,
            Quaternion initialRot,
            in TurnBezierCurve curve,
            float t,
            float carWorldX,
            float alignmentAngle)
        {
            Quaternion rot = initialRot * Quaternion.Euler(0f, alignmentAngle, 0f);
            Vector3 pointLocal = curve.EvaluatePosition(t);
            Vector3 chunkPos = new Vector3(carWorldX, baseY, 0f) - (rot * pointLocal);

            if (intersectionChunk != null)
            {
                intersectionChunk.transform.rotation = rot;
                intersectionChunk.transform.position = chunkPos;
            }

            for (int i = 0; i < followers.Count; i++)
            {
                Transform tr = followers[i].Transform;
                if (tr == null) continue;

                tr.rotation = rot * followers[i].LocalRotation;
                tr.position = chunkPos + (rot * followers[i].LocalOffsetFromIntersection);
            }
        }

        private void RotateDirectionalLight(float deltaAngle)
        {
            if (!rotateDirectionalLightWithWorld || directionalLight == null) return;
            if (Mathf.Abs(deltaAngle) <= 0.0001f) return;

            directionalLight.transform.Rotate(Vector3.up, deltaAngle, Space.World);
        }

        private void RestoreFollowers()
        {
            for (int i = 0; i < followers.Count; i++)
            {
                WorldMover mover = followers[i].Mover;
                if (mover != null)
                {
                    mover.enabled = followers[i].WasMoverEnabled;
                }
            }
            followers.Clear();
        }
    }
}

