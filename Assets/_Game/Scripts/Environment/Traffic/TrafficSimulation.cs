using System;
using System.Collections.Generic;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Pure C# traffic brain: moves every car, decides lane changes, fork branches, spacing and spawning.
    /// Knows nothing about GameObjects, so whole drives can be simulated in EditMode tests.
    /// Frame order: BeginFrame, AddStatic for every static obstacle, Step, then spawning.
    /// </summary>
    public sealed class TrafficSimulation
    {
        /// <summary>Anything in a lane slower than this counts as blocking it (roadworks, cars stuck behind them).</summary>
        private const float StuckSpeed = 2f;
        private const float StandstillSpeed = 0.5f;
        /// <summary>Up to here both branches are still (almost) the same road, so a car can switch without a jump.</summary>
        private const float BranchFlipDistance = 5f;
        private const int MaxYieldingCars = 3;
        private const float YieldChainGap = 20f;
        /// <summary>Drivers stuck behind something slower look for a gap this much more often.</summary>
        private const float ImpatienceFactor = 5f;
        private const float BranchSplitDistance = 12f;
        private const float BrakeLightDeceleration = 1.8f;
        private const float MinHorizonClosingSpeed = 1f;
        private const float ForcedPullOutAcceleration = 3.5f;
        private const float ForcedPullOutClearance = 2.0f;
        private const float ForcedPullOutTargetClearance = 40f;

        private readonly TrafficSettings settings;
        private readonly Random random;
        private readonly List<TrafficCar> cars = new List<TrafficCar>(24);
        private readonly LaneReservationMap map = new LaneReservationMap();

        private TrafficWorldState world;
        private int playerLaneMask;
        private float nextSpacing;
        private int nextId = 1;
        private bool branchesSeeded;

        public IReadOnlyList<TrafficCar> Cars => cars;
        /// <summary>Lane occupancy of the last frame, shared with the static obstacle spawner.</summary>
        public LaneReservationMap Lanes => map;

        /// <summary>Lanes blocked by static obstacles or stuck/stopped cars inside the Z range.</summary>
        public int GetBlockedLaneMask(float minZ, float maxZ) => map.BlockedLaneMask(minZ, maxZ, StuckSpeed);

        /// <summary>Raised when a car left the road for good and its GameObject can be recycled.</summary>
        public event Action<TrafficCar> OnCarRemoved;

        public TrafficSimulation(TrafficSettings settings, int seed)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            random = new Random(seed);
            nextSpacing = RollSpacing();
        }

        // ---------------------------------------------------------------- Frame

        public void BeginFrame(in TrafficWorldState state)
        {
            world = state;
            playerLaneMask = RoadLanes.MaskFor(world.PlayerX, world.PlayerHalfWidth, settings.LaneDistance);
            if (!world.HasFork) branchesSeeded = false;
            map.Clear();
        }

        public void AddStatic(float centerX, float halfWidth, float minZ, float maxZ)
        {
            int mask = RoadLanes.MaskFor(centerX, halfWidth, settings.LaneDistance);
            map.Add(new LaneSpan(mask, minZ, maxZ, 0f, LaneReservationMap.NoOwner, LaneOccupant.Static));
        }

        public void Step(float dt)
        {
            if (dt <= 0f) return;

            map.Add(new LaneSpan(
                playerLaneMask,
                world.PlayerMinZ,
                world.PlayerMaxZ,
                world.PlayerSpeed,
                LaneReservationMap.NoOwner,
                LaneOccupant.Player,
                world.IsTurning ? world.TurnBranch : 0));

            for (int i = 0; i < cars.Count; i++) map.Add(SpanOf(cars[i]));

            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                UpdateForkChoice(car);
                UpdateLaneChange(car, dt);
                UpdateSpeed(car, dt);
                car.Z += (car.Speed - world.PlayerSpeed) * dt;
                car.Signal = SignalOf(car);
            }

            for (int i = cars.Count - 1; i >= 0; i--)
            {
                if (HasLeftTheRoad(cars[i])) RemoveAt(i);
            }
        }

        public void Clear()
        {
            for (int i = cars.Count - 1; i >= 0; i--) RemoveAt(i);
            map.Clear();
            branchesSeeded = false;
            nextSpacing = RollSpacing();
        }

        public void Remove(TrafficCar car)
        {
            int index = cars.IndexOf(car);
            if (index >= 0) RemoveAt(index);
        }

        /// <summary>Removes cars level with or behind the player (used once the delivery is over).</summary>
        public void RemoveBehindPlayer()
        {
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                if (cars[i].MinZ < world.PlayerMaxZ) RemoveAt(i);
            }
        }

        // ---------------------------------------------------------------- Spawning

        public float RollSpacing()
        {
            float jitter = settings.SpacingJitter * (float)(random.NextDouble() * 2.0 - 1.0);
            return settings.MetersPerCar * (1f + jitter);
        }

        /// <summary>True when the road far ahead is empty enough for one more car.</summary>
        public bool WantsCar(out float spawnZ)
        {
            spawnZ = settings.SpawnDistance;
            if (world.IsTurning || !IsSpawnAllowedAt(spawnZ)) return false;
            if (world.PlayerSpeed <= settings.CruiseSpeedFor(TrafficVehicleClass.Heavy, 0f)) return false;

            int count = 0;
            float farthest = 0f;
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                if (car.IsWaitingOnBranch) continue;
                count++;
                if (car.Z > spawnZ && car.Speed >= world.PlayerSpeed) continue;
                farthest = Math.Max(farthest, car.Z);
            }
            return count < settings.MaxCars && spawnZ - farthest >= nextSpacing;
        }

        /// <summary>Never past a fork (there is no road there) and never past the finish line.</summary>
        public bool IsSpawnAllowedAt(float z)
        {
            if (world.HasFork && z > world.ForkCenterZ - settings.ForkSpawnMargin) return false;
            return z < world.FinishZ - 5f;
        }

        /// <summary>
        /// Outer-lane NPCs stay in their outer lane (0->0 on left, 2->2 on right); center-lane NPCs peel out to the
        /// opposite outer lane (1->2 on left, 1->0 on right), keeping the center lane (1) open for the player.
        /// </summary>
        public static int NpcForkExitLane(int entryLane, int branch)
        {
            if (branch < 0) return entryLane == 0 ? 0 : 2;
            return entryLane == 2 ? 2 : 0;
        }

        /// <summary>Random lane with room for a car at Z that still leaves another lane free next to it.</summary>
        public bool TryPickSpawnLane(float z, float halfLength, int branch, out int lane)
        {
            float room = halfLength + settings.WallWindow;
            int free = map.FreeLaneMask(z - room, z + room, branch);
            lane = LaneChangePlanner.NoLane;
            if (branch != 0)
            {
                lane = RoadLanes.Pick(free & 0b101, (float)random.NextDouble());
                return lane >= 0;
            }
            if (RoadLanes.CountLanes(free) < 2) return false;

            int open = free & ~map.StaticLaneMask(z - room, z + room + settings.RoadworkLookAhead * 0.5f);
            lane = RoadLanes.Pick(open, (float)random.NextDouble());
            return lane >= 0;
        }

        public void AddCar(TrafficCar car, float z, int lane, float halfLength, int branch = 0, TrafficVehicleClass vehicleClass = TrafficVehicleClass.Small)
        {
            car.Id = nextId++;
            car.HalfLength = halfLength;
            car.Lane = lane;
            car.ForkEntryLane = lane;
            car.X = RoadLanes.CenterX(lane, settings.LaneDistance);
            car.Yaw = 0f;
            car.Z = z;
            float cruise = settings.CruiseSpeedFor(vehicleClass, (float)random.NextDouble());
            if (branch == 0 && z >= settings.SpawnDistance - 1f)
            {
                float minCruise = settings.CruiseSpeedFor(vehicleClass, 0f);
                cruise = Math.Min(cruise, Math.Max(minCruise, world.PlayerSpeed - MinHorizonClosingSpeed));
            }
            car.CruiseSpeed = cruise;
            car.VehicleClass = vehicleClass;
            car.TurnSpeed = settings.TurnSpeedFor(vehicleClass);
            car.Speed = branch == 0 ? car.CruiseSpeed : settings.BranchHoldSpeed;
            car.Maneuver = default;
            car.VoluntaryTimer = RollVoluntaryTimer();
            car.YieldTimer = 0f;
            car.Branch = branch;
            car.IsOnForkPath = branch != 0;
            car.IsWaitingOnBranch = branch != 0;
            car.Signal = TurnSignal.None;
            car.IsBraking = false;

            cars.Add(car);
            map.Add(SpanOf(car));
            if (branch == 0) nextSpacing = RollSpacing();
        }

        /// <summary>
        /// True once per fork, when the player is close enough that both branches need traffic. Both get it,
        /// so taking the wrong branch (recalculating) looks the same as taking the right one.
        /// </summary>
        public bool TryBeginBranchSeeding()
        {
            if (branchesSeeded || !world.HasFork || world.IsTurning) return false;
            if (world.PlayerZ - world.ForkCenterZ < -settings.BranchSeedTriggerDistance) return false;

            branchesSeeded = true;
            return true;
        }

        public float BranchCarZ(int index)
        {
            float jitter = (float)(random.NextDouble() - 0.5) * settings.BranchCarSpacing * 0.4f;
            return world.ForkCenterZ + settings.BranchFirstCarDistance + settings.BranchCarSpacing * index + jitter;
        }

        // ---------------------------------------------------------------- High beams

        /// <summary>
        /// The player flashed the high beams: the car ahead in the player's lane moves over if it can and speeds up
        /// meanwhile, and so do the cars it is stuck behind. Returns false when nobody is close enough.
        /// </summary>
        public bool FlashHighBeams()
        {
            float from = world.PlayerMaxZ;
            float range = settings.FlashRange;
            int lanes = playerLaneMask;
            bool anyone = false;
            for (int i = 0; i < MaxYieldingCars; i++)
            {
                TrafficCar next = FindNextCar(from, range, lanes);
                if (next == null) break;

                next.YieldTimer = settings.YieldSeconds;
                anyone = true;
                from = next.MaxZ;
                range = YieldChainGap;
                lanes = RoadLanes.Bit(next.Lane);
            }
            return anyone;
        }

        private TrafficCar FindNextCar(float fromZ, float range, int laneMask)
        {
            TrafficCar nearest = null;
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                if ((car.LaneMask & laneMask) == 0 || car.MinZ < fromZ - 0.5f || car.MinZ > fromZ + range) continue;
                if (nearest == null || car.MinZ < nearest.MinZ) nearest = car;
            }
            return nearest;
        }

        // ---------------------------------------------------------------- World turn

        /// <summary>The player committed to a branch and has no control until the turn completes.</summary>
        public void BeginTurn(int branch, int playerTargetLane = 1)
        {
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                TrafficCar car = cars[i];
                if (car.MaxZ < world.PlayerMinZ)
                {
                    RemoveAt(i);
                    continue;
                }

                // When the player exits into the center lane, a center car close ahead takes the other branch.
                // One that is already on the curve cannot; it pulls away instead (see UpdateSpeed).
                bool isLevel = car.MinZ < world.PlayerMaxZ + (playerTargetLane == 1 ? 4f : settings.HardGap);
                bool canStillSwitch = car.Z - world.ForkCenterZ < BranchFlipDistance;
                if (car.Lane == 1 && car.Branch == branch && isLevel && canStillSwitch)
                {
                    car.Branch = -branch;
                }
                if (car.Branch == branch)
                {
                    if (car.IsWaitingOnBranch)
                    {
                        car.IsWaitingOnBranch = false;
                        car.Speed = car.CruiseSpeed;
                    }
                    else if (car.IsOnForkPath)
                    {
                        float resumeTarget = IsInForkCorner(car) ? Math.Min(car.CruiseSpeed, car.TurnSpeed) : car.CruiseSpeed;
                        if (car.Speed < resumeTarget) car.Speed = resumeTarget;
                    }
                }
            }
        }

        /// <summary>Nearest active car ahead in the player's actual lateral corridor during a scripted Y-fork turn.</summary>
        public bool TryGetLeadCarInTurn(int branch, out float gap, out float leadSpeed)
        {
            TrafficCar nearest = null;
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                if (car.IsWaitingOnBranch || car.Branch != branch) continue;
                if (car.MaxZ < world.PlayerMinZ) continue;

                float lateralClearance = 1.12f + world.PlayerHalfWidth + (car.HalfLength > 3.2f ? 0.45f : 0.15f);
                float carX = ForkLateralXAt(car, car.Z);
                float gapToCar = car.MinZ - world.PlayerMaxZ;
                bool blocksCurrentX = Math.Abs(carX - world.PlayerX) < lateralClearance;
                bool blocksCenterEntry = gapToCar < 5.0f && Math.Abs(carX) < lateralClearance;
                if (!blocksCurrentX && !blocksCenterEntry) continue;

                if (gapToCar >= 3.5f)
                {
                    float closing = world.PlayerSpeed - car.Speed;
                    float lookAheadTime = closing > 0.5f ? Math.Min(1.2f, (gapToCar - 2f) / closing) : 0.8f;
                    float futureCarX = ForkLateralXAt(car, car.Z + car.Speed * lookAheadTime);
                    if (Math.Abs(futureCarX - world.PlayerX) >= lateralClearance
                        && Math.Abs(futureCarX) >= lateralClearance)
                    {
                        continue;
                    }
                }

                if (nearest == null || car.MinZ < nearest.MinZ) nearest = car;
            }

            if (nearest == null)
            {
                gap = float.PositiveInfinity;
                leadSpeed = 0f;
                return false;
            }

            gap = nearest.MinZ - world.PlayerMaxZ;
            leadSpeed = nearest.Speed;
            return true;
        }

        /// <summary>
        /// Nearest active car ahead in the player's lane corridor when approaching a Y-fork (before the scripted turn begins).
        /// </summary>
        public bool TryGetLeadCarOnForkApproach(float approachDistance, out float gap, out float leadSpeed)
        {
            if (!world.HasFork || world.IsTurning)
            {
                gap = float.PositiveInfinity;
                leadSpeed = 0f;
                return false;
            }

            float distToFork = world.ForkCenterZ - world.PlayerZ;
            if (distToFork < 0f || distToFork > approachDistance)
            {
                gap = float.PositiveInfinity;
                leadSpeed = 0f;
                return false;
            }

            TrafficCar nearest = null;
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                if (car.IsWaitingOnBranch) continue;
                if ((car.LaneMask & playerLaneMask) == 0 || car.MaxZ < world.PlayerMinZ) continue;
                if (nearest == null || car.MinZ < nearest.MinZ) nearest = car;
            }

            if (nearest == null)
            {
                gap = float.PositiveInfinity;
                leadSpeed = 0f;
                return false;
            }

            gap = nearest.MinZ - world.PlayerMaxZ;
            leadSpeed = nearest.Speed;
            return true;
        }

        /// <summary>Nearest active car ahead matching the given lane mask during a scripted Y-fork turn.</summary>
        public bool TryGetLeadCarInTurn(int branch, int laneMask, out float gap, out float leadSpeed)
        {
            TrafficCar nearest = null;
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar car = cars[i];
                if (car.IsWaitingOnBranch || car.Branch != branch) continue;
                if ((ForkLaneMaskOf(car) & laneMask) == 0 || car.MaxZ < world.PlayerMinZ) continue;
                if (nearest == null || car.MinZ < nearest.MinZ) nearest = car;
            }

            if (nearest == null)
            {
                gap = float.PositiveInfinity;
                leadSpeed = 0f;
                return false;
            }

            gap = nearest.MinZ - world.PlayerMaxZ;
            leadSpeed = nearest.Speed;
            return true;
        }

        /// <summary>
        /// Adaptive turn speed-matching (2A): keeps a generous safe gap behind slower trucks and backs off when
        /// closer than safeGap so the player never rides 4 cm off a bumper during a scripted turn.
        /// </summary>
        public static bool ComputeTurnAssist(
            float playerSpeed,
            float gap,
            float leadSpeed,
            float followGap,
            float safeGap,
            float baseDeceleration,
            float maxClosingSpeed,
            out float targetSpeed,
            out float deceleration)
        {
            if (gap > followGap)
            {
                targetSpeed = float.PositiveInfinity;
                deceleration = 0f;
                return false;
            }

            float closing = playerSpeed - leadSpeed;
            if (maxClosingSpeed > 0f && closing > maxClosingSpeed)
            {
                targetSpeed = float.PositiveInfinity;
                deceleration = 0f;
                return false;
            }

            const float maxAssistDeceleration = 28f;
            if (gap < safeGap)
            {
                float backOff = Math.Min(2.0f, (safeGap - gap) * 0.35f);
                targetSpeed = Math.Max(CarFollowing.OpenLaneFloorSpeed, leadSpeed - backOff);
                if (playerSpeed <= targetSpeed)
                {
                    targetSpeed = float.PositiveInfinity;
                    deceleration = 0f;
                    return false;
                }

                float stoppingRoom = gap - 2.0f;
                float needed = closing > 0f
                    ? (stoppingRoom > 0.4f ? (closing * closing) / (2f * stoppingRoom) * 1.25f : maxAssistDeceleration)
                    : baseDeceleration;
                deceleration = Math.Max(baseDeceleration, Math.Min(maxAssistDeceleration, needed));
                return true;
            }

            if (closing <= 0f)
            {
                targetSpeed = float.PositiveInfinity;
                deceleration = 0f;
                return false;
            }

            float t = followGap > safeGap
                ? Math.Max(0f, Math.Min(1f, (gap - safeGap) / (followGap - safeGap)))
                : 0f;
            targetSpeed = leadSpeed + closing * t;

            float room = gap - 2.0f;
            float decelNeeded = room > 0.4f ? (closing * closing) / (2f * room) * 1.25f : maxAssistDeceleration;
            deceleration = Math.Max(baseDeceleration, Math.Min(maxAssistDeceleration, decelNeeded));
            return true;
        }

        /// <summary>The chosen branch is the main road now. Call SetRoadPosition for the cars that are left.</summary>
        public void CompleteTurn(int branch)
        {
            for (int i = cars.Count - 1; i >= 0; i--)
            {
                TrafficCar car = cars[i];
                if (car.Branch != branch || !car.IsOnForkPath)
                {
                    RemoveAt(i);
                    continue;
                }

                int exitLane = NpcForkExitLane(car.ForkEntryLane, branch);
                car.Branch = 0;
                car.IsOnForkPath = false;
                car.IsWaitingOnBranch = false;
                car.Lane = exitLane;
                car.ForkEntryLane = exitLane;
                car.X = RoadLanes.CenterX(exitLane, settings.LaneDistance);
                car.Yaw = 0f;
                car.VoluntaryTimer = RollVoluntaryTimer();
            }
            branchesSeeded = false;
        }

        public void SetRoadPosition(TrafficCar car, float z) => car.Z = z;

        // ---------------------------------------------------------------- Driving

        private void UpdateForkChoice(TrafficCar car)
        {
            if (!world.HasFork || car.IsOnForkPath) return;

            float distance = car.Z - world.ForkCenterZ;
            if (distance < -settings.ForkDecisionDistance) return;

            bool isAtFork = distance > -5f;
            if (car.Maneuver.IsActive && !isAtFork) return;

            if (car.Maneuver.IsActive)
            {
                car.Lane = RoadLanes.Nearest(car.X, settings.LaneDistance);
                car.Maneuver = default;
            }

            // Outer lanes lead to their own side, the center lane avoids turning beside an outer-lane car.
            if (car.Branch == 0) car.Branch = car.Lane == 0 ? -1 : car.Lane == 2 ? 1 : ChooseCenterForkBranch(car);

            if (distance >= -settings.ForkPathDistance)
            {
                car.ForkEntryLane = car.Lane;
                car.IsOnForkPath = true;
                car.X = RoadLanes.CenterX(car.Lane, settings.LaneDistance);
                car.Yaw = 0f;
            }
        }

        private void UpdateLaneChange(TrafficCar car, float dt)
        {
            car.YieldTimer = Math.Max(0f, car.YieldTimer - dt);
            if (car.IsOnForkPath) return;

            switch (car.Maneuver.Phase)
            {
                case LaneChangePhase.Signalling:
                    UpdateSignalling(car, dt);
                    break;
                case LaneChangePhase.Merging:
                    UpdateMerging(car, dt);
                    break;
                default:
                    ConsiderLaneChange(car, dt);
                    break;
            }
        }

        private void UpdateSignalling(TrafficCar car, float dt)
        {
            car.Maneuver.TickSignal(dt);
            float signalled = car.Maneuver.SignallingTime;
            bool yielding = car.YieldTimer > 0f && !RoadLanes.Contains(playerLaneMask, car.Maneuver.ToLane);
            if (signalled < (yielding ? settings.YieldSignalSeconds : settings.SignalSeconds)) return;

            bool forced = car.Maneuver.IsForced;
            if (CanChangeTo(car, car.Maneuver.ToLane, forced, settings.MergeSeconds, yielding))
            {
                car.Maneuver.StartMerging();
            }
            else if (!forced || signalled > settings.SignalSeconds + settings.MaxSignalWait)
            {
                car.Maneuver.Cancel();
                car.VoluntaryTimer = RollVoluntaryTimer();
            }
        }

        private int ChooseCenterForkBranch(TrafficCar car)
        {
            float minZ = car.MinZ - settings.WallWindow;
            float maxZ = car.MaxZ + settings.WallWindow;
            bool leftBusy = false;
            bool rightBusy = false;

            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar other = cars[i];
                if (other == car || other.IsWaitingOnBranch) continue;
                if (other.MaxZ < minZ || other.MinZ > maxZ) continue;
                if (RoadLanes.Contains(other.LaneMask, 0)) leftBusy = true;
                if (RoadLanes.Contains(other.LaneMask, 2)) rightBusy = true;
            }

            if (rightBusy && !leftBusy) return -1;
            if (leftBusy && !rightBusy) return 1;
            return random.Next(2) == 0 ? -1 : 1;
        }

        private void UpdateMerging(TrafficCar car, float dt)
        {
            float previousX = car.X;
            float pace = car.Maneuver.IsForced || settings.MinMergeSpeed <= 0f ? 1f : Math.Min(1f, car.Speed / settings.MinMergeSpeed);
            bool finished = car.Maneuver.TickMerge(dt * pace, settings.MergeSeconds);

            float fromX = RoadLanes.CenterX(car.Maneuver.FromLane, settings.LaneDistance);
            float toX = RoadLanes.CenterX(car.Maneuver.ToLane, settings.LaneDistance);
            car.X = Lerp(fromX, toX, car.Maneuver.Progress);

            float heading = (float)(Math.Atan2(car.X - previousX, Math.Max(1f, car.Speed) * dt) * 180.0 / Math.PI);
            car.Yaw = Math.Max(-settings.MaxBodyYaw, Math.Min(settings.MaxBodyYaw, heading));

            if (!finished) return;
            car.Lane = car.Maneuver.ToLane;
            car.X = toX;
            car.Yaw = 0f;
            car.Branch = 0;
            car.Maneuver = default;
            car.VoluntaryTimer = RollVoluntaryTimer();
            if (!RoadLanes.Contains(playerLaneMask, car.Lane)) car.YieldTimer = 0f;
        }

        private void ConsiderLaneChange(TrafficCar car, float dt)
        {
            float totalSeconds = settings.SignalSeconds + settings.MergeSeconds;
            float ownBlock = BlockDistance(car, car.Lane);
            if (ownBlock < settings.RoadworkLookAhead)
            {
                int escape = LaneChangePlanner.ChooseEscapeLane(
                    car.Lane, ownBlock, BlockDistance(car, 0), BlockDistance(car, 1), BlockDistance(car, 2), playerLaneMask);
                if (escape != LaneChangePlanner.NoLane && CanChangeTo(car, escape, true, totalSeconds)) BeginChange(car, escape, true);
                return;
            }

            if (car.YieldTimer > 0f && TryMakeWay(car)) return;

            car.VoluntaryTimer -= IsStuckBehindSlowerCar(car) ? dt * ImpatienceFactor : dt;
            if (car.VoluntaryTimer > 0f) return;
            car.VoluntaryTimer = RollVoluntaryTimer();

            int target = car.Lane == 0 ? 1 : car.Lane == 2 ? 1 : random.Next(2) == 0 ? 0 : 2;
            if (CanChangeTo(car, target, false, totalSeconds)) BeginChange(car, target, false);
        }

        /// <summary>Moves a flashed car out of the player's lane, into the neighbor lane with a gap.</summary>
        private bool TryMakeWay(TrafficCar car)
        {
            if (!RoadLanes.Contains(playerLaneMask, car.Lane)) return false;

            float seconds = settings.YieldSignalSeconds + settings.MergeSeconds;
            int firstSide = random.Next(2) == 0 ? -1 : 1;
            for (int i = 0; i < 2; i++)
            {
                int lane = car.Lane + (i == 0 ? firstSide : -firstSide);
                if (!RoadLanes.IsValid(lane) || RoadLanes.Contains(playerLaneMask, lane)) continue;
                if (!CanChangeTo(car, lane, false, seconds, true)) continue;

                BeginChange(car, lane, false);
                return true;
            }
            return false;
        }

        private bool IsStuckBehindSlowerCar(TrafficCar car)
        {
            if (!map.TryFindAhead(car.Lane, car.Z, MapBranchOf(car), car.Id, out LaneSpan ahead)) return false;
            if (ahead.Occupant != LaneOccupant.Vehicle || ahead.Speed > car.CruiseSpeed - 0.7f) return false;
            return ahead.MinZ - car.MaxZ < CarFollowing.DesiredGap(car.Speed, settings) + settings.MinGap;
        }

        private void BeginChange(TrafficCar car, int toLane, bool forced)
        {
            car.Maneuver = LaneChangeManeuver.Begin(car.Lane, toLane, forced);
            // Reserve the lane right away so another car cannot pick it in the same frame.
            map.Add(SpanOf(car));
        }

        private bool CanChangeTo(TrafficCar car, int lane, bool forced, float seconds, bool yielding = false)
        {
            bool isLowSpeedPullOut = forced && car.Speed < settings.MinMergeSpeed;
            if (!isLowSpeedPullOut && car.Speed < settings.MinMergeSpeed) return false;

            float travel = car.Speed * seconds;
            if (world.HasFork)
            {
                float cutoff = forced || yielding ? settings.ForkPathDistance + travel : settings.ForkLaneChangeCutoff;
                if (car.Z > world.ForkCenterZ - cutoff) return false;
            }

            float targetBlock = BlockDistance(car, lane);
            if (forced)
            {
                if (isLowSpeedPullOut)
                {
                    if (BlockDistance(car, car.Lane) < car.Speed * 1.5f + ForcedPullOutClearance || targetBlock < ForcedPullOutTargetClearance) return false;
                }
                else
                {
                    // The merge must be finished before the closure: a car may never stop halfway into an open lane.
                    if (BlockDistance(car, car.Lane) < travel + 4f || targetBlock < travel + 10f) return false;
                }
            }
            else
            {
                if (targetBlock < settings.RoadworkLookAhead + travel) return false;
                if (car.MaxZ > world.FinishZ - settings.FinishNoLaneChange && car.MinZ < world.FinishZ) return false;

                // Never complete a wall. (A yielding car leaves the player's lane, which opens one.)
                int free = map.FreeLaneMask(car.MinZ - settings.WallWindow, car.MaxZ + settings.WallWindow, 0, car.Id);
                if (!yielding && (free & ~RoadLanes.Bit(lane)) == 0) return false;
            }

            float mergeGap = yielding ? settings.YieldMergeGap : settings.MergeGap;
            bool hasGap;
            if (isLowSpeedPullOut)
            {
                float pullOutGap = Math.Max(mergeGap, 18f);
                float pullOutSeconds = seconds + 2.5f;
                hasGap = LaneChangePlanner.HasGap(map, lane, car.MinZ, car.MaxZ, car.Speed, 0, car.Id, pullOutSeconds, pullOutGap)
                    && LaneChangePlanner.HasGap(map, lane, car.MinZ, car.MaxZ, settings.MinMergeSpeed, 0, car.Id, pullOutSeconds, pullOutGap);
            }
            else
            {
                hasGap = LaneChangePlanner.HasGap(map, lane, car.MinZ, car.MaxZ, car.Speed, 0, car.Id, seconds, mergeGap);
            }
            float playerCheckSeconds = isLowSpeedPullOut ? seconds + 1.5f : seconds;
            return hasGap
                && LaneChangePlanner.IsFairToPlayer(
                    lane, car.MinZ, car.MaxZ, car.Speed, playerLaneMask,
                    world.PlayerMinZ, world.PlayerMaxZ, world.PlayerSpeed, playerCheckSeconds, settings, yielding);
        }

        private void UpdateSpeed(TrafficCar car, float dt)
        {
            float before = car.Speed;
            float desired = car.IsWaitingOnBranch ? settings.BranchHoldSpeed : car.CruiseSpeed;
            float acceleration = settings.Acceleration;

            if (car.YieldTimer > 0f)
            {
                desired = Math.Max(desired, Math.Min(settings.YieldMaxSpeed, world.PlayerSpeed + 3f));
                acceleration = settings.CourtesyAcceleration;
            }

            if (ShouldClearTheWay(car))
            {
                desired = Math.Max(desired, Math.Min(car.CruiseSpeed + 2f, world.PlayerSpeed + 1f));
                acceleration = settings.CourtesyAcceleration;
            }
            else if (IsFrontOfWall(car))
            {
                desired += settings.WallBreakBoost;
            }

            bool inCorner = IsInForkCorner(car);
            if (inCorner)
            {
                desired = Math.Min(desired, car.TurnSpeed);
            }

            if (car.Maneuver.IsForced && car.Maneuver.Phase == LaneChangePhase.Merging && car.Speed < settings.MinMergeSpeed)
            {
                acceleration = Math.Max(acceleration, ForcedPullOutAcceleration);
            }

            int branch = MapBranchOf(car);
            float next = CarFollowing.FreeSpeed(before, desired, acceleration, settings, dt);
            if (inCorner && before > car.TurnSpeed)
            {
                next = Math.Min(next, Math.Max(car.TurnSpeed, before - settings.ComfortableBraking * dt));
            }
            int ownMask = ForkLaneMaskOf(car);
            for (int lane = 0; lane < RoadLanes.Count; lane++)
            {
                if (!RoadLanes.Contains(ownMask, lane)) continue;
                if (!map.TryFindAhead(lane, car.Z, branch, car.Id, out LaneSpan ahead)) continue;
                // A merging car ignores what it is steering around, as long as it is out of the lane before it gets there.
                if (car.Maneuver.Phase == LaneChangePhase.Merging && lane == car.Maneuver.FromLane
                    && (car.Maneuver.Progress >= 0.75f || ahead.MinZ - car.MaxZ > car.Speed * settings.MergeSeconds * (1f - car.Maneuver.Progress) + settings.HardGap)) continue;
                // A lane that is only reserved is not driven in yet.
                if (car.Maneuver.Phase == LaneChangePhase.Signalling && lane == car.Maneuver.ToLane) continue;

                next = Math.Min(next, CarFollowing.FollowSpeed(before, desired, ahead.MinZ - car.MaxZ, ahead.Speed, acceleration, settings, dt));
            }

            car.Speed = next;
            car.IsBraking = before - next > BrakeLightDeceleration * dt || next < StandstillSpeed;
        }

        private bool IsInForkCorner(TrafficCar car)
        {
            if (!world.HasFork || car.IsWaitingOnBranch) return false;
            float dist = car.Z - world.ForkCenterZ;
            return dist >= -settings.ForkSlowdownDistance && dist <= settings.ForkExitDistance;
        }

        /// <summary>
        /// Cars close in front of the player speed up right after a turn (once the player gets control back).
        /// </summary>
        private bool ShouldClearTheWay(TrafficCar car)
        {
            float gap = car.MinZ - world.PlayerMaxZ;
            if (gap < 0f || gap > settings.CourtesyGap) return false;
            return !world.IsTurning && world.SecondsSinceTurn < settings.CourtesySecondsAfterTurn;
        }

        /// <summary>
        /// True for the front car of three that fill all lanes. It speeds up, so the wall opens without anybody
        /// braking in front of the player.
        /// </summary>
        private bool IsFrontOfWall(TrafficCar car)
        {
            if (car.IsOnForkPath) return false;

            int covered = car.LaneMask | map.StaticLaneMask(car.MinZ - settings.WallWindow, car.MaxZ + settings.WallWindow);
            for (int i = 0; i < cars.Count; i++)
            {
                TrafficCar other = cars[i];
                if (other == car || other.IsOnForkPath) continue;

                float lag = car.Z - other.Z;
                bool isBehind = lag > 0f || (lag == 0f && other.Id < car.Id);
                if (isBehind && lag < settings.WallWindow) covered |= other.LaneMask;
            }
            return covered == RoadLanes.AllMask;
        }

        private bool HasLeftTheRoad(TrafficCar car)
        {
            if (car.MaxZ < world.PlayerZ - settings.DespawnBehind) return true;
            if (car.IsOnForkPath) return world.HasFork && car.Z - world.ForkCenterZ > settings.BranchRoadLength;
            return car.Z > settings.DespawnAhead;
        }

        private TurnSignal SignalOf(TrafficCar car)
        {
            if (car.Maneuver.IsActive) return TurnSignalPattern.Toward(car.Maneuver.FromLane, car.Maneuver.ToLane);

            if (world.HasFork && car.Branch != 0 && !car.IsWaitingOnBranch && car.Z - world.ForkCenterZ < settings.ForkExitDistance)
            {
                return car.Branch < 0 ? TurnSignal.Left : TurnSignal.Right;
            }

            return car.Speed < StuckSpeed ? TurnSignal.Hazard : TurnSignal.None;
        }

        // ---------------------------------------------------------------- Helpers

        private float BlockDistance(TrafficCar car, int lane)
        {
            return map.DistanceToBlock(lane, car.MaxZ, MapBranchOf(car), car.Id, StuckSpeed);
        }

        /// <summary>Until the branches have clearly split, cars heading to different sides still share the road.</summary>
        private int MapBranchOf(TrafficCar car)
        {
            return world.HasFork && car.IsOnForkPath && car.Z - world.ForkCenterZ > BranchSplitDistance ? car.Branch : 0;
        }

        private float ForkLateralXAt(TrafficCar car, float z)
        {
            if (!car.IsOnForkPath || car.Branch == 0) return car.X;

            int exitLane = NpcForkExitLane(car.ForkEntryLane, car.Branch);
            float exitX = RoadLanes.CenterX(exitLane, settings.LaneDistance);
            float dist = z - world.ForkCenterZ;
            if (car.IsWaitingOnBranch || dist >= settings.ForkExitDistance) return exitX;

            float entryX = RoadLanes.CenterX(car.ForkEntryLane, settings.LaneDistance);
            if (dist <= 0f) return entryX;

            float t = dist / settings.ForkExitDistance;
            float smooth = t * t * (3f - 2f * t);
            return Lerp(entryX, exitX, smooth);
        }

        private int ForkLaneMaskOf(TrafficCar car)
        {
            if (!car.IsOnForkPath || car.Branch == 0) return car.LaneMask;

            int exitLane = NpcForkExitLane(car.ForkEntryLane, car.Branch);
            float dist = car.Z - world.ForkCenterZ;
            if (car.IsWaitingOnBranch || dist >= settings.ForkExitDistance) return RoadLanes.Bit(exitLane);
            if (dist <= 0f) return car.LaneMask;

            float x = ForkLateralXAt(car, car.Z);
            return RoadLanes.MaskFor(x, 1.12f, settings.LaneDistance);
        }

        private LaneSpan SpanOf(TrafficCar car)
        {
            return new LaneSpan(ForkLaneMaskOf(car), car.MinZ, car.MaxZ, car.Speed, car.Id, LaneOccupant.Vehicle, MapBranchOf(car));
        }

        private void RemoveAt(int index)
        {
            TrafficCar car = cars[index];
            cars.RemoveAt(index);
            OnCarRemoved?.Invoke(car);
        }

        private float RollVoluntaryTimer()
        {
            return Lerp(settings.VoluntaryIntervalMin, settings.VoluntaryIntervalMax, (float)random.NextDouble());
        }

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    }
}
