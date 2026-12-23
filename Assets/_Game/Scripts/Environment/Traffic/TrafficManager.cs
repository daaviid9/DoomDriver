using System.Collections.Generic;
using DoomDriver.Navigation;
using DoomDriver.Player;
using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Connects the pure TrafficSimulation to the scene: samples the player, road and obstacles once per frame,
    /// steps the simulation, and applies the result to the pooled cars. Driving rules live in TrafficSimulation.
    /// Runs before WorldMover (default order), so cars and road move on the same world speed.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class TrafficManager : MonoBehaviour
    {
        [SerializeField] private TrafficConfig config;
        [SerializeField] private TrafficSpawner spawner;
        [SerializeField] private ObstacleSpawner obstacleSpawner;
        [SerializeField] private EnvironmentSpawner environment;
        [SerializeField] private WorldTurnExecutor turnExecutor;
        [Tooltip("The player's hit collider.")]
        [SerializeField] private Collider playerBody;
        [Tooltip("Optional: lets the player ask the car ahead to make way.")]
        [SerializeField] private HighBeamFlasher highBeams;

        private const float TurnSearchRange = 3f;

        private readonly List<TrafficVehicle> vehicles = new List<TrafficVehicle>(24);
        private readonly List<ObstacleData> activeHazards = new List<ObstacleData>(24);
        // Indexed by [lane, 0 = left branch / 1 = right branch].
        private readonly ForkTrafficPath[,] forkPaths = new ForkTrafficPath[RoadLanes.Count, 2];

        private TrafficSimulation simulation;
        private TrafficSettings settings;
        private TrafficWorldState world;
        private BodyBounds body;
        private RoadChunk fork;
        // The road generator can already place the next fork while the current turn is still finishing.
        private RoadChunk nextFork;
        private bool needsInitialCars;
        // How far the player is past the fork center, measured along the same path as the cars.
        private float turnTravelled;

        /// <summary>Live traffic cars for near-miss detection.</summary>
        public IReadOnlyList<ObstacleData> ActiveHazards => activeHazards;

        /// <summary>Lanes free of cars, the player and obstacles in a Z range (all lanes when traffic is off).</summary>
        public int GetFreeLaneMask(float minZ, float maxZ)
        {
            return simulation != null ? simulation.Lanes.FreeLaneMask(minZ, maxZ) : RoadLanes.AllMask;
        }

        private void Awake()
        {
            if (config == null || spawner == null || obstacleSpawner == null || environment == null || turnExecutor == null || playerBody == null)
            {
                Debug.LogError("[TrafficManager] Missing references. Run DoomDriver > Gameplay > Traffic > Set Up Moving Traffic. Traffic disabled.", this);
                enabled = false;
                return;
            }

            settings = config.Settings;
            simulation = new TrafficSimulation(settings, System.Environment.TickCount);
            simulation.OnCarRemoved += HandleCarRemoved;
            body = BodyBounds.Measure(playerBody);
            world.SecondsSinceTurn = float.PositiveInfinity;
            world.FinishZ = float.PositiveInfinity;
        }

        private void OnEnable()
        {
            if (simulation == null) return;
            environment.OnChunkSpawned += HandleChunkSpawned;
            environment.OnMapChanged += HandleMapChanged;
            turnExecutor.OnTurnStarted += HandleTurnStarted;
            turnExecutor.OnTurnCompleted += HandleTurnCompleted;
            if (highBeams != null) highBeams.OnFlashed += HandleHighBeams;
        }

        private void OnDisable()
        {
            if (simulation == null) return;
            environment.OnChunkSpawned -= HandleChunkSpawned;
            environment.OnMapChanged -= HandleMapChanged;
            turnExecutor.OnTurnStarted -= HandleTurnStarted;
            turnExecutor.OnTurnCompleted -= HandleTurnCompleted;
            if (highBeams != null) highBeams.OnFlashed -= HandleHighBeams;
        }

        private void Start()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
        }

        private void OnDestroy()
        {
            if (GameManager.Instance != null) GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
            if (simulation != null) simulation.OnCarRemoved -= HandleCarRemoved;
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            GameState state = GameManager.Instance.CurrentState;
            // After a completed delivery the cars ahead simply drive on; after a crash everything freezes.
            if (state != GameState.DeliveryActive && state != GameState.DeliveryCompleted) return;
            if (PauseController.Instance != null && PauseController.Instance.IsPaused) return;

            float dt = Time.deltaTime;
            SampleWorld(dt);
            simulation.BeginFrame(world);
            AddStaticObstacles();
            simulation.Step(dt);
            if (state == GameState.DeliveryActive) SpawnCars();

            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficVehicle vehicle = vehicles[i];
                if (!vehicle.Car.IsOnForkPath) vehicle.ApplyRoadPose();
                vehicle.ApplyState();
            }
        }

        /// <summary>Cars on a fork follow the chunk after WorldMover or the world turn has moved it this frame.</summary>
        private void LateUpdate()
        {
            if (fork == null) return;
            if (world.IsTurning) MeasureTurn();
            for (int i = 0; i < vehicles.Count; i++)
            {
                if (vehicles[i].Car.IsOnForkPath) ApplyForkPose(vehicles[i]);
            }
        }

        // ---------------------------------------------------------------- World sampling

        private void SampleWorld(float dt)
        {
            Vector3 player = playerBody.transform.position;
            float speed = WorldSpeedController.Instance != null ? WorldSpeedController.Instance.CurrentSpeed : 0f;
            if (world.IsTurning) speed = Mathf.Max(turnExecutor.MinTurnSpeed, speed);

            world.PlayerSpeed = speed;
            world.PlayerX = player.x + body.CenterOffset.x;
            world.PlayerHalfWidth = body.HalfWidth;
            world.PlayerZ = player.z;
            world.PlayerMinZ = player.z + body.CenterOffset.z - body.HalfLength;
            world.PlayerMaxZ = player.z + body.CenterOffset.z + body.HalfLength;
            world.SecondsSinceTurn += dt;
            world.FinishZ = DeliveryProgressTracker.Instance != null
                ? player.z + DeliveryProgressTracker.Instance.RemainingDistance
                : float.PositiveInfinity;

            world.HasFork = fork != null;
            if (!world.HasFork)
            {
                world.IsTurning = false;
                return;
            }

            if (world.IsTurning)
            {
                // Expected position after the world turn moves the road later this frame; LateUpdate measures the real one.
                world.ForkCenterZ = player.z - (turnTravelled + speed * dt);
            }
            else
            {
                // The chunk moves later this frame.
                world.ForkCenterZ = fork.GetDistanceToCenter() - speed * dt;
            }
        }

        /// <summary>
        /// The scripted turn runs on its own, tighter curve. Projecting the player onto the cars' path keeps the
        /// simulated gaps equal to the visible ones, so the player never ends up inside the car ahead.
        /// </summary>
        private void MeasureTurn()
        {
            Vector3 localPlayer = fork.transform.InverseTransformPoint(playerBody.transform.position);
            float range = TurnSearchRange + world.PlayerSpeed * Time.deltaTime;
            turnTravelled = forkPaths[1, world.TurnBranch < 0 ? 0 : 1].ClosestDistance(localPlayer, turnTravelled, range);
            world.ForkCenterZ = world.PlayerZ - turnTravelled;
        }

        private void AddStaticObstacles()
        {
            IReadOnlyList<ObstacleData> obstacles = obstacleSpawner.ActiveObstacles;
            for (int i = 0; i < obstacles.Count; i++)
            {
                ObstacleData obstacle = obstacles[i];
                if (obstacle == null) continue;
                Vector3 center = obstacle.ColliderCenter;
                simulation.AddStatic(
                    center.x,
                    obstacle.LateralHalfExtent,
                    center.z - obstacle.LongitudinalHalfExtent,
                    center.z + obstacle.LongitudinalHalfExtent);
            }
        }

        // ---------------------------------------------------------------- Cars

        private void SpawnCars()
        {
            if (!spawner.HasCars) return;

            if (needsInitialCars)
            {
                needsInitialCars = false;
                for (float z = settings.InitialClearDistance; z < settings.SpawnDistance; z += simulation.RollSpacing())
                {
                    if (simulation.IsSpawnAllowedAt(z)) TrySpawn(z, 0);
                }
            }

            if (simulation.WantsCar(out float spawnZ)) TrySpawn(spawnZ, 0);

            if (!simulation.TryBeginBranchSeeding()) return;
            for (int i = 0; i < settings.CarsPerBranch; i++)
            {
                TrySpawn(simulation.BranchCarZ(i), -1);
                TrySpawn(simulation.BranchCarZ(i), 1);
            }
        }

        private void TrySpawn(float z, int branch)
        {
            TrafficVehicle vehicle = spawner.Rent();
            if (vehicle == null) return;

            if (!simulation.TryPickSpawnLane(z, vehicle.HalfLength, branch, out int lane))
            {
                spawner.Release(vehicle);
                return;
            }

            simulation.AddCar(vehicle.Car, z, lane, vehicle.HalfLength, branch, vehicle.VehicleClass);
            if (branch == 0) vehicle.ApplyRoadPose();
            else ApplyForkPose(vehicle);

            vehicle.OnDespawnRequested += HandleVehicleHit;
            vehicles.Add(vehicle);
            activeHazards.Add(vehicle.Hazard);
            spawner.Activate(vehicle);
        }

        private void ApplyForkPose(TrafficVehicle vehicle)
        {
            TrafficCar car = vehicle.Car;
            vehicle.ApplyForkPose(fork.transform, forkPaths[car.Lane, car.Branch < 0 ? 0 : 1], car.Z - world.ForkCenterZ);
        }

        private void HandleVehicleHit(TrafficVehicle vehicle) => simulation.Remove(vehicle.Car);

        private void HandleCarRemoved(TrafficCar car)
        {
            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficVehicle vehicle = vehicles[i];
                if (vehicle.Car != car) continue;

                vehicle.OnDespawnRequested -= HandleVehicleHit;
                vehicles.RemoveAt(i);
                activeHazards.RemoveAt(i);
                spawner.Release(vehicle);
                return;
            }
        }

        // ---------------------------------------------------------------- Events

        private void HandleGameStateChanged(GameState state)
        {
            switch (state)
            {
                case GameState.DeliveryActive:
                    ResetTraffic();
                    needsInitialCars = true;
                    break;
                case GameState.DeliveryCompleted:
                    simulation.RemoveBehindPlayer();
                    break;
                case GameState.DeliveryFailed:
                    break;
                default:
                    ResetTraffic();
                    break;
            }
        }

        private void HandleHighBeams() => simulation.FlashHighBeams();

        private void HandleMapChanged(string mapName, int mapIndex)
        {
            ResetTraffic();
            needsInitialCars = true;
        }

        private void ResetTraffic()
        {
            simulation.Clear();
            world.IsTurning = false;
            world.SecondsSinceTurn = float.PositiveInfinity;
            if (nextFork != null) SetFork(nextFork);
        }

        private void HandleChunkSpawned(RoadChunk chunk)
        {
            if (chunk == null || !chunk.IsFork) return;
            if (world.IsTurning) nextFork = chunk;
            else SetFork(chunk);
        }

        private void SetFork(RoadChunk chunk)
        {
            fork = chunk;
            nextFork = null;
            if (chunk == null) return;

            var center = new Vector3(0f, 0f, chunk.IntersectionCenterZ);
            for (int lane = 0; lane < RoadLanes.Count; lane++)
            {
                float laneX = RoadLanes.CenterX(lane, settings.LaneDistance);
                forkPaths[lane, 0] = PathTo(DashboardNavigationSource.Maneuver.ForkLeft, laneX);
                forkPaths[lane, 1] = PathTo(DashboardNavigationSource.Maneuver.ForkRight, laneX);
            }

            ForkTrafficPath PathTo(DashboardNavigationSource.Maneuver side, float laneX)
            {
                return new ForkTrafficPath(center, chunk.GetBranchExitLocalPosition(side), laneX, settings.ForkExitDistance, settings.ForkCurveHandle);
            }
        }

        private void HandleTurnStarted(RoadChunk chunk, bool isLeft)
        {
            if (chunk != fork) return;
            world.IsTurning = true;
            world.TurnBranch = isLeft ? -1 : 1;
            // Continue from this frame's sample, so cars on the fork do not jump by one frame of travel.
            turnTravelled = world.PlayerZ - world.ForkCenterZ;
            simulation.BeginTurn(world.TurnBranch);
        }

        private void HandleTurnCompleted(RoadChunk chunk, bool isLeft)
        {
            if (chunk != fork || !world.IsTurning) return;

            MeasureTurn();
            simulation.CompleteTurn(world.TurnBranch);
            // The branch is straight ahead now, so each car's world Z is its road position.
            for (int i = 0; i < vehicles.Count; i++)
            {
                TrafficVehicle vehicle = vehicles[i];
                vehicle.ApplyForkPose(fork.transform, forkPaths[vehicle.Car.Lane, isLeft ? 0 : 1], vehicle.Car.Z - world.ForkCenterZ);
                simulation.SetRoadPosition(vehicle.Car, vehicle.transform.position.z);
                vehicle.ApplyRoadPose();
            }

            world.HasFork = false;
            world.IsTurning = false;
            world.SecondsSinceTurn = 0f;
            SetFork(nextFork);
        }
    }
}
