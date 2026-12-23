using System;
using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// The visible, collidable side of one traffic car. Applies the TrafficCar state to the transform, the
    /// blinkers and ObstacleData (so collisions and near-misses know its speed). Makes no driving decisions.
    /// </summary>
    [RequireComponent(typeof(ObstacleData))]
    public class TrafficVehicle : MonoBehaviour
    {
        [SerializeField] private ObstacleData hazard;
        [SerializeField] private VehicleSignalLights signalLights;
        [Tooltip("Decides the cruise speed range (TrafficConfig).")]
        [SerializeField] private TrafficVehicleClass vehicleClass = TrafficVehicleClass.Small;

        private float roadY;

        public TrafficCar Car { get; } = new TrafficCar();
        public ObstacleData Hazard => hazard;
        public TrafficVehicleClass VehicleClass => vehicleClass;
        /// <summary>Half of the car's length, measured from the transform pivot.</summary>
        public float HalfLength { get; private set; }
        /// <summary>Which pool this instance belongs to.</summary>
        public int PoolIndex { get; private set; }

        /// <summary>Raised when the car was hit and must leave the road.</summary>
        public event Action<TrafficVehicle> OnDespawnRequested;

        private void Awake()
        {
            if (hazard == null) hazard = GetComponent<ObstacleData>();
            if (signalLights == null) signalLights = GetComponent<VehicleSignalLights>();
            hazard.OnDespawnRequested += HandleDespawnRequested;
        }

        private void OnDestroy()
        {
            if (hazard != null) hazard.OnDespawnRequested -= HandleDespawnRequested;
        }

        /// <summary>Called once by the pool, while the instance is active and unrotated.</summary>
        public void Initialize(int poolIndex, float spawnY)
        {
            PoolIndex = poolIndex;
            roadY = spawnY;
            hazard.MeasureColliders();
            HalfLength = hazard.LongitudinalHalfExtent + Mathf.Abs(hazard.ColliderCenterOffset.z);
        }

        public void Activate(int spawnGroupId)
        {
            hazard.BeginSpawn(spawnGroupId);
            if (signalLights != null) signalLights.ResetLights();
            gameObject.SetActive(true);
        }

        public void ApplyRoadPose()
        {
            transform.SetPositionAndRotation(new Vector3(Car.X, roadY, Car.Z), Quaternion.Euler(0f, Car.Yaw, 0f));
        }

        public void ApplyForkPose(Transform fork, in ForkTrafficPath path, float distanceFromCenter)
        {
            path.Evaluate(distanceFromCenter, out Vector3 localPosition, out float localYaw);
            localPosition.y = roadY;
            transform.SetPositionAndRotation(fork.TransformPoint(localPosition), fork.rotation * Quaternion.Euler(0f, localYaw, 0f));
        }

        public void ApplyState()
        {
            hazard.ForwardSpeed = Car.Speed;
            if (signalLights == null) return;
            signalLights.SetSignal(Car.Signal);
            signalLights.SetBraking(Car.IsBraking);
        }

        private void HandleDespawnRequested(ObstacleData _) => OnDespawnRequested?.Invoke(this);
    }
}
