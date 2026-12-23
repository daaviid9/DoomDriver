using System;
using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Designer tunables for moving traffic, edited through TrafficConfig.asset. Distances in meters,
    /// speeds in m/s, times in seconds. The defaults are the shipped values, so tests use them directly.
    /// </summary>
    [Serializable]
    public sealed class TrafficSettings
    {
        [Header("Road")]
        [SerializeField, Min(1f)] private float laneDistance = 3f;

        [Header("Cruise Speed (min / max per vehicle class, player cruises at 12)")]
        [Tooltip("Cars, taxi, police. Speeds below 5.5 are raised to it, or the player (minimum 5) could not avoid a car in an open lane.")]
        [SerializeField] private Vector2 smallSpeed = new Vector2(12f, 15f);
        [Tooltip("Pickup, ambulance.")]
        [SerializeField] private Vector2 mediumSpeed = new Vector2(10.5f, 12.5f);
        [Tooltip("Bus, truck, fire truck.")]
        [SerializeField] private Vector2 heavySpeed = new Vector2(9.5f, 11.5f);

        [Header("Density & Spawning")]
        [Tooltip("Average distance between cars, all lanes together. Smaller = denser traffic.")]
        [SerializeField, Min(8f)] private float metersPerCar = 22f;
        [SerializeField, Range(0f, 0.9f)] private float spacingJitter = 0.35f;
        [SerializeField, Min(1)] private int maxCars = 12;
        [SerializeField, Min(40f)] private float spawnDistance = 160f;
        [Tooltip("Clear road in front of the player when a delivery starts.")]
        [SerializeField, Min(15f)] private float initialClearDistance = 45f;
        [SerializeField, Min(5f)] private float despawnBehind = 15f;
        [SerializeField, Min(50f)] private float despawnAhead = 200f;

        [Header("Following")]
        [SerializeField, Min(1f)] private float minGap = 6f;
        [SerializeField, Min(0.1f)] private float headwaySeconds = 1.2f;
        [SerializeField, Min(0.1f)] private float gapCloseSeconds = 2f;
        [Tooltip("Cars never get closer than this, whatever happens.")]
        [SerializeField, Min(0.1f)] private float hardGap = 1f;
        [SerializeField, Min(0.1f)] private float acceleration = 2.5f;
        [SerializeField, Min(0.1f)] private float coastDeceleration = 1.5f;
        [SerializeField, Min(0.1f)] private float comfortableBraking = 3.5f;
        [SerializeField, Min(0.1f)] private float maxBraking = 9f;

        [Header("Lane Changes")]
        [Tooltip("How long the blinker runs before the car starts moving sideways.")]
        [SerializeField, Min(0.5f)] private float signalSeconds = 1.5f;
        [SerializeField, Min(0.5f)] private float mergeSeconds = 2.2f;
        [SerializeField, Min(1f)] private float mergeGap = 7f;
        [Tooltip("How far before roadworks a car starts looking for a gap in the next lane.")]
        [SerializeField, Min(20f)] private float roadworkLookAhead = 70f;
        [SerializeField, Min(1f)] private float voluntaryIntervalMin = 7f;
        [SerializeField, Min(1f)] private float voluntaryIntervalMax = 16f;
        [Tooltip("Slower cars stay in their lane, so nobody crawls into an open lane. Keep above the player's minimum speed (5).")]
        [SerializeField, Min(5f)] private float minMergeSpeed = 5.5f;
        [Tooltip("A car forced to merge keeps signalling this long while it waits for a gap.")]
        [SerializeField, Min(0f)] private float maxSignalWait = 4f;
        [SerializeField, Range(0f, 20f)] private float maxBodyYaw = 6f;

        [Header("Keeping The Road Passable")]
        [Tooltip("Three cars within this distance of each other, one per lane, count as a wall and spread out.")]
        [SerializeField, Min(8f)] private float wallWindow = 18f;
        [Tooltip("The front car of a wall drives this much faster until a gap opens.")]
        [SerializeField, Min(0f)] private float wallBreakBoost = 3f;

        [Header("High Beams (the player asks the car ahead to move)")]
        [SerializeField, Min(5f)] private float flashRange = 40f;
        [Tooltip("How long the flashed car tries to change lanes; it also speeds up meanwhile.")]
        [SerializeField, Min(0.5f)] private float yieldSeconds = 6f;
        [SerializeField, Min(0.1f)] private float yieldSignalSeconds = 0.6f;
        [SerializeField, Min(1f)] private float yieldMergeGap = 3f;
        [SerializeField, Min(6f)] private float yieldMaxSpeed = 20f;

        [Header("Fairness To The Player")]
        [Tooltip("Minimum gap left to the player once a merge into the player's lane is finished.")]
        [SerializeField, Min(5f)] private float playerMergeGap = 15f;
        [Tooltip("Minimum time to contact left once a merge into the player's lane is finished.")]
        [SerializeField, Min(0.5f)] private float playerMergeSeconds = 2.5f;
        [Tooltip("No car changes lanes while it is this close to being level with the player.")]
        [SerializeField, Min(0f)] private float playerSideClearance = 10f;

        [Header("Y-Forks (distances before the fork center)")]
        [SerializeField, Min(20f)] private float forkDecisionDistance = 70f;
        [SerializeField, Min(10f)] private float forkPathDistance = 50f;
        [SerializeField, Min(20f)] private float forkLaneChangeCutoff = 90f;
        [SerializeField, Min(20f)] private float forkSpawnMargin = 75f;
        [Tooltip("Distance before the fork center where cars begin braking to their cornering speed.")]
        [SerializeField, Min(10f)] private float forkSlowdownDistance = 22f;
        [SerializeField, Min(5.5f)] private float smallTurnSpeed = 13.5f;
        [SerializeField, Min(5.5f)] private float mediumTurnSpeed = 12.2f;
        [SerializeField, Min(5.5f)] private float heavyTurnSpeed = 11.2f;
        [Tooltip("Cars closer than this in front of the player speed up right after a turn.")]
        [SerializeField, Min(5f)] private float courtesyGap = 25f;
        [SerializeField, Min(10f)] private float courtesyDistance = 60f;
        [SerializeField, Min(0.1f)] private float courtesyAcceleration = 5f;
        [SerializeField, Min(0f)] private float courtesySecondsAfterTurn = 4f;
        [SerializeField, Min(6f)] private float forkExitDistance = 26f;
        [Tooltip("About a third of the exit distance keeps cars at an even speed through the curve.")]
        [SerializeField, Min(0.5f)] private float forkCurveHandle = 9.3f;
        [Tooltip("During the scripted turn the car ahead pulls away until the player has at least this much room.")]
        [SerializeField, Min(1f)] private float turnClearGap = 14f;
        [SerializeField, Min(0f)] private float turnClearBoost = 6f;
        [SerializeField, Min(0.1f)] private float turnClearAcceleration = 10f;

        [Header("Fork Branch Traffic")]
        [SerializeField, Min(0)] private int carsPerBranch = 3;
        [SerializeField, Min(30f)] private float branchSeedTriggerDistance = 110f;
        [SerializeField, Min(40f)] private float branchFirstCarDistance = 75f;
        [SerializeField, Min(15f)] private float branchCarSpacing = 30f;
        [Tooltip("Speed of cars waiting on the branches until the player commits to one.")]
        [SerializeField, Min(0f)] private float branchHoldSpeed = 1.5f;
        [Tooltip("Length of road that exists on a branch before the turn (preview chunks).")]
        [SerializeField, Min(60f)] private float branchRoadLength = 165f;

        [Header("Finish Line")]
        [SerializeField, Min(0f)] private float finishNoLaneChange = 40f;

        public float LaneDistance => laneDistance;
        public float MetersPerCar => metersPerCar;
        public float SpacingJitter => spacingJitter;
        public int MaxCars => maxCars;
        public float SpawnDistance => spawnDistance;
        public float InitialClearDistance => initialClearDistance;
        public float DespawnBehind => despawnBehind;
        public float DespawnAhead => Mathf.Max(spawnDistance + 10f, despawnAhead);
        public float MinGap => minGap;
        public float HeadwaySeconds => headwaySeconds;
        public float GapCloseSeconds => gapCloseSeconds;
        public float HardGap => hardGap;
        public float Acceleration => acceleration;
        public float CoastDeceleration => coastDeceleration;
        public float ComfortableBraking => comfortableBraking;
        public float MaxBraking => Mathf.Max(comfortableBraking, maxBraking);
        public float SignalSeconds => signalSeconds;
        public float MergeSeconds => mergeSeconds;
        public float MergeGap => mergeGap;
        public float RoadworkLookAhead => roadworkLookAhead;
        public float VoluntaryIntervalMin => voluntaryIntervalMin;
        public float VoluntaryIntervalMax => Mathf.Max(voluntaryIntervalMin, voluntaryIntervalMax);
        public float MinMergeSpeed => minMergeSpeed;
        public float MaxSignalWait => maxSignalWait;
        public float MaxBodyYaw => maxBodyYaw;
        public float WallWindow => wallWindow;
        public float WallBreakBoost => wallBreakBoost;
        public float FlashRange => flashRange;
        public float YieldSeconds => yieldSeconds;
        public float YieldSignalSeconds => yieldSignalSeconds;
        public float YieldMergeGap => yieldMergeGap;
        public float YieldMaxSpeed => yieldMaxSpeed;
        public float PlayerMergeGap => playerMergeGap;
        public float PlayerMergeSeconds => playerMergeSeconds;
        public float PlayerSideClearance => playerSideClearance;
        public float ForkDecisionDistance => forkDecisionDistance;
        public float ForkPathDistance => forkPathDistance;
        public float ForkLaneChangeCutoff => forkLaneChangeCutoff;
        public float ForkSpawnMargin => forkSpawnMargin;
        public float ForkSlowdownDistance => forkSlowdownDistance;
        public float CourtesyGap => courtesyGap;
        public float CourtesyDistance => courtesyDistance;
        public float CourtesyAcceleration => courtesyAcceleration;
        public float CourtesySecondsAfterTurn => courtesySecondsAfterTurn;
        public float ForkExitDistance => forkExitDistance;
        public float ForkCurveHandle => forkCurveHandle;
        public float TurnClearGap => turnClearGap;
        public float TurnClearBoost => turnClearBoost;
        public float TurnClearAcceleration => turnClearAcceleration;
        public int CarsPerBranch => carsPerBranch;
        public float BranchSeedTriggerDistance => branchSeedTriggerDistance;
        public float BranchFirstCarDistance => branchFirstCarDistance;
        public float BranchCarSpacing => branchCarSpacing;
        public float BranchHoldSpeed => branchHoldSpeed;
        public float BranchRoadLength => branchRoadLength;
        public float FinishNoLaneChange => finishNoLaneChange;

        /// <summary>Cruise speed of one car; roll is 0..1.</summary>
        public float CruiseSpeedFor(TrafficVehicleClass vehicleClass, float roll)
        {
            Vector2 range = vehicleClass == TrafficVehicleClass.Heavy ? heavySpeed
                : vehicleClass == TrafficVehicleClass.Medium ? mediumSpeed
                : smallSpeed;
            return Mathf.Max(CarFollowing.OpenLaneFloorSpeed, range.x + (range.y - range.x) * roll);
        }

        /// <summary>Realistic Y-fork cornering speed for one vehicle class.</summary>
        public float TurnSpeedFor(TrafficVehicleClass vehicleClass)
        {
            float speed = vehicleClass == TrafficVehicleClass.Heavy ? heavyTurnSpeed
                : vehicleClass == TrafficVehicleClass.Medium ? mediumTurnSpeed
                : smallTurnSpeed;
            return Mathf.Max(CarFollowing.OpenLaneFloorSpeed, speed);
        }
    }
}
