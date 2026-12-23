using System.Collections.Generic;
using DoomDriver.Navigation;
using DoomDriver.Traffic;
using NUnit.Framework;
using UnityEngine;

namespace DoomDriver.Tests
{
    /// <summary>Whole simulated drives: moving traffic, random roadworks, forks and a steering player.</summary>
    public class TrafficSimulationTests
    {
        private const float Dt = 1f / 60f;
        private const float PlayerMinZ = -0.35f;
        private const float PlayerMaxZ = 2.52f;
        private const float CarHalfLength = 2.8f;
        private const float MinPlayerSpeed = 5f;

        private readonly struct Site
        {
            public readonly int Lane;
            public readonly float MinZ, MaxZ;
            public Site(int lane, float minZ, float maxZ) { Lane = lane; MinZ = minZ; MaxZ = maxZ; }
            public Site Moved(float dz) => new Site(Lane, MinZ + dz, MaxZ + dz);
        }

        /// <summary>Minimal stand-in for TrafficManager + ObstacleSpawner + the road.</summary>
        private sealed class Drive
        {
            public readonly TrafficSettings Settings = new TrafficSettings();
            public readonly TrafficSimulation Sim;
            public readonly List<Site> Sites = new List<Site>();
            public TrafficWorldState World;
            public int Spawned, Overtaken, SiteCount;
            public bool Roadworks = true;

            private readonly System.Random random;
            private float nextSiteIn = 30f;

            public Drive(int seed, float playerSpeed, float playerX = 0f)
            {
                random = new System.Random(seed);
                Sim = new TrafficSimulation(Settings, seed);
                World = new TrafficWorldState
                {
                    PlayerX = playerX,
                    PlayerHalfWidth = 0.77f,
                    PlayerMinZ = PlayerMinZ,
                    PlayerMaxZ = PlayerMaxZ,
                    PlayerSpeed = playerSpeed,
                    SecondsSinceTurn = float.PositiveInfinity,
                    FinishZ = float.PositiveInfinity
                };
                Sim.OnCarRemoved += car => { if (car.Z < 0f) Overtaken++; };

                Sim.BeginFrame(World);
                for (float z = Settings.InitialClearDistance; z <= Settings.SpawnDistance; z += Sim.RollSpacing()) TrySpawn(z, 0);
            }

            public void TrySpawn(float z, int branch)
            {
                // Same mix as the car prefabs: 5 small, 2 medium, 3 heavy (two of them 8.3 m long).
                int model = random.Next(10);
                float halfLength = model >= 8 ? 4.15f : CarHalfLength;
                var vehicleClass = model < 5 ? TrafficVehicleClass.Small : model < 7 ? TrafficVehicleClass.Medium : TrafficVehicleClass.Heavy;
                if (!Sim.TryPickSpawnLane(z, halfLength, branch, out int lane)) return;
                Sim.AddCar(new TrafficCar(), z, lane, halfLength, branch, vehicleClass);
                Spawned++;
            }

            public void Tick()
            {
                float moved = World.PlayerSpeed * Dt;
                Seconds += Dt;
                if (World.HasFork) World.ForkCenterZ -= moved;
                World.SecondsSinceTurn += Dt;

                Sim.BeginFrame(World);
                foreach (Site site in Sites) Sim.AddStatic(RoadLanes.CenterX(site.Lane, 3f), 1.07f, site.MinZ, site.MaxZ);
                Sim.Step(Dt);
                for (int i = Sites.Count - 1; i >= 0; i--)
                {
                    Sites[i] = Sites[i].Moved(-moved);
                    if (Sites[i].MaxZ < -15f) Sites.RemoveAt(i);
                }

                if (Sim.WantsCar(out float z)) TrySpawn(z, 0);
                if (Sim.TryBeginBranchSeeding())
                {
                    for (int i = 0; i < Settings.CarsPerBranch; i++)
                    {
                        TrySpawn(Sim.BranchCarZ(i), -1);
                        TrySpawn(Sim.BranchCarZ(i), 1);
                    }
                }
                TickRoadworks(moved);
            }

            private void TickRoadworks(float moved)
            {
                if (!Roadworks || World.IsTurning) return;
                nextSiteIn -= moved;
                if (nextSiteIn > 0f) return;

                float start = Settings.SpawnDistance, end = start + 12f + 8f * (float)random.NextDouble();
                float fork = World.HasFork ? World.ForkCenterZ : float.PositiveInfinity;
                int free = Sim.Lanes.FreeLaneMask(start - 45f, end + 10f);
                int blocked = Sim.GetBlockedLaneMask(start - 45f, end + 45f);
                int closed = RoadworkPlanner.IsSiteAllowed(end, fork, 55f, World.FinishZ, 60f)
                    ? RoadworkPlanner.PickClosedLane(free, blocked, (float)random.NextDouble())
                    : -1;
                if (closed < 0) { nextSiteIn = 5f; return; }

                Sites.Add(new Site(closed, start, end));
                SiteCount++;
                nextSiteIn = 95f + 45f * (float)random.NextDouble();
            }

            public float Seconds { get; private set; }

            // Messages are built only on failure: these checks run for every car on every frame.
            private string Where => $"at {Seconds:F2}s (player speed {World.PlayerSpeed}, x {World.PlayerX:F1})";

            public void AssertNothingOverlaps()
            {
                IReadOnlyList<TrafficCar> cars = Sim.Cars;
                for (int i = 0; i < cars.Count; i++)
                {
                    TrafficCar a = cars[i];
                    if (!a.IsOnForkPath)
                    {
                        foreach (Site site in Sites)
                        {
                            bool sameLane = System.Math.Abs(a.X - RoadLanes.CenterX(site.Lane, 3f)) < 1.12f + 1.07f;
                            if (sameLane && a.MaxZ > site.MinZ && a.MinZ < site.MaxZ) Assert.Fail($"car {a.Id} inside roadworks {Where}");
                        }
                    }

                    for (int j = i + 1; j < cars.Count; j++)
                    {
                        TrafficCar b = cars[j];
                        bool split = a.Branch != b.Branch && a.IsOnForkPath && b.IsOnForkPath && System.Math.Max(a.Z, b.Z) - World.ForkCenterZ > 12f;
                        if (split) continue;
                        if (System.Math.Abs(a.X - b.X) < 2.24f && a.MaxZ > b.MinZ && a.MinZ < b.MaxZ) Assert.Fail($"cars {a.Id} and {b.Id} overlap {Where}");
                    }
                }
            }
        }

        [Test]
        public void LongDrives_WithRoadworks_NeverClipAnything_AndStayPassable(
            [Values(1, 2, 3, 4)] int seed, [Values(5f, 12f, 28f)] float playerSpeed)
        {
            var drive = new Drive(seed, playerSpeed);
            for (int frame = 0; frame < 60 * 120; frame++)
            {
                // A player who wanders over the whole road.
                drive.World.PlayerX = 4f * (float)System.Math.Sin(frame * Dt * 0.35f);
                drive.Tick();
                drive.AssertNothingOverlaps();

                foreach (TrafficCar car in drive.Sim.Cars)
                {
                    if (car.Z < 0f || car.Speed >= MinPlayerSpeed) continue;
                    // A slow car is allowed only in a lane that roadworks already close.
                    for (int lane = 0; lane < RoadLanes.Count; lane++)
                    {
                        if (!RoadLanes.Contains(car.LaneMask, lane)) continue;
                        // Signalling only reserves the next lane; the car is not in it yet.
                        if (car.Maneuver.Phase == LaneChangePhase.Signalling && lane == car.Maneuver.ToLane) continue;
                        // A stopped car pulling out of a closed lane briefly accelerates through low speed.
                        if (car.Maneuver.IsForced && car.Maneuver.Phase == LaneChangePhase.Merging && lane == car.Maneuver.ToLane) continue;
                        float block = drive.Sim.Lanes.DistanceToBlock(lane, car.MaxZ, 0, car.Id, 0.01f);
                        if (block > 90f) Assert.Fail($"car {car.Id} crawls at {car.Speed:F1} in open lane {lane} at {drive.Seconds:F2}s");
                    }
                }
            }

            if (playerSpeed > 10f)
            {
                Assert.GreaterOrEqual(drive.Overtaken, playerSpeed > 15f ? 11 : 1);
                Assert.Greater(drive.SiteCount, 5);
            }
        }

        [TestCase(16f, 3f, 10f)]
        [TestCase(28f, 0.7f, 1.8f)]
        public void Pace_PlayerMeetsCarsAtTheIntendedRate(float playerSpeed, float minSeconds, float maxSeconds)
        {
            int overtaken = 0;
            const float seconds = 300f;
            for (int seed = 0; seed < 4; seed++)
            {
                var drive = new Drive(seed, playerSpeed, playerX: 3f) { Roadworks = false };
                for (int frame = 0; frame < seconds * 60f; frame++) drive.Tick();
                overtaken += drive.Overtaken;
            }

            float secondsPerCar = 4f * seconds / overtaken;
            Assert.That(secondsPerCar, Is.InRange(minSeconds, maxSeconds));
        }

        [TestCase(12f, false, 0.05f)]
        [TestCase(12f, true, 0.05f)]
        [TestCase(20f, false, 0.3f)]
        [TestCase(20f, true, 0.3f)]
        public void WeavingPlayer_IsRarelyHeldUp(float wantedSpeed, bool usesHighBeams, float maxHeldUpShare)
        {
            float heldUp = 0f, total = 0f, longest = 0f;
            for (int seed = 0; seed < 8; seed++)
            {
                var drive = new Drive(seed, wantedSpeed);
                var player = new WeavingPlayer(wantedSpeed, usesHighBeams);
                float streak = 0f;
                for (int frame = 0; frame < 60 * 120; frame++)
                {
                    player.Drive(drive);
                    drive.Tick();
                    total += Dt;
                    bool isHeldUp = drive.World.PlayerSpeed < wantedSpeed * 0.75f;
                    if (isHeldUp) heldUp += Dt;
                    streak = isHeldUp ? streak + Dt : 0f;
                    longest = Mathf.Max(longest, streak);
                }
            }
            TestContext.WriteLine($"wanted {wantedSpeed} m/s, high beams {usesHighBeams}: held up {heldUp / total:P1} of the time, longest {longest:F1} s");
            Assert.Less(heldUp / total, maxHeldUpShare);
            if (usesHighBeams) Assert.Less(longest, 12f);
        }

        [Test]
        public void HighBeams_CarAheadSignalsAndLeavesThePlayersLane()
        {
            Drive drive = EmptyRoad(playerX: 0f, playerSpeed: 8f);
            TrafficCar car = AddCar(drive, z: 15f, lane: 1);
            Assert.IsTrue(drive.Sim.FlashHighBeams());

            bool signalled = false;
            for (int frame = 0; frame < 60 * 4; frame++)
            {
                drive.Tick();
                signalled |= car.Signal != TurnSignal.None;
            }

            Assert.IsTrue(signalled);
            Assert.AreNotEqual(1, car.Lane);
            Assert.IsFalse(car.Maneuver.IsActive);
            Assert.AreEqual(0f, car.YieldTimer);
        }

        [Test]
        public void HighBeams_BoxedInCar_SpeedsUpInstead()
        {
            Drive drive = EmptyRoad(playerX: 0f, playerSpeed: 12f);
            TrafficCar ahead = AddCar(drive, z: 14f, lane: 1);
            AddCar(drive, z: 14f, lane: 0);
            AddCar(drive, z: 14f, lane: 2);
            float before = ahead.Speed;
            drive.Sim.FlashHighBeams();

            for (int frame = 0; frame < 60; frame++) drive.Tick();

            Assert.AreEqual(1, ahead.Lane);
            Assert.Greater(ahead.Speed, before + 1f);
            drive.AssertNothingOverlaps();
        }

        [Test]
        public void HighBeams_IgnoreOtherLanesAndFarCars()
        {
            Drive drive = EmptyRoad(playerX: 0f, playerSpeed: 8f);
            AddCar(drive, z: 20f, lane: 0);
            AddCar(drive, z: 90f, lane: 1);
            Assert.IsFalse(drive.Sim.FlashHighBeams());
        }

        [Test]
        public void Spawning_DoesNotStall_WhenFasterCarPullsAwayPastHorizon()
        {
            var drive = new Drive(1, 12f) { Roadworks = false };
            drive.Sim.Clear();
            drive.Sim.BeginFrame(drive.World);

            TrafficCar fast = null;
            for (int i = 0; i < 20; i++)
            {
                var candidate = new TrafficCar();
                drive.Sim.AddCar(candidate, 158f, 0, CarHalfLength, 0, TrafficVehicleClass.Small);
                if (candidate.Speed > 12.5f)
                {
                    fast = candidate;
                    break;
                }
                drive.Sim.Clear();
                drive.Sim.BeginFrame(drive.World);
            }
            Assert.IsNotNull(fast);

            int before = drive.Spawned;
            for (int frame = 0; frame < 60 * 15; frame++)
            {
                drive.Tick();
                drive.AssertNothingOverlaps();
            }

            Assert.Greater(drive.Spawned, before);
        }

        [Test]
        public void SmallCarsCruiseFaster_AndNobodyBelowTheFloor()
        {
            var settings = new TrafficSettings();
            Assert.Greater(settings.CruiseSpeedFor(TrafficVehicleClass.Small, 0f), settings.CruiseSpeedFor(TrafficVehicleClass.Heavy, 1f));
            foreach (TrafficVehicleClass vehicleClass in System.Enum.GetValues(typeof(TrafficVehicleClass)))
            {
                Assert.GreaterOrEqual(settings.CruiseSpeedFor(vehicleClass, 0f), CarFollowing.OpenLaneFloorSpeed);
            }
        }

        private static Drive EmptyRoad(float playerX, float playerSpeed)
        {
            var drive = new Drive(1, playerSpeed, playerX) { Roadworks = false };
            drive.Sim.Clear();
            drive.Sim.BeginFrame(drive.World);
            return drive;
        }

        private static TrafficCar AddCar(Drive drive, float z, int lane)
        {
            var car = new TrafficCar();
            drive.Sim.AddCar(car, z, lane, CarHalfLength, 0, TrafficVehicleClass.Heavy);
            return car;
        }

        /// <summary>A decent driver: heads for the lane with the most room, brakes when there is none.</summary>
        private sealed class WeavingPlayer
        {
            private readonly float wantedSpeed;
            private int targetLane = 1;

            private readonly bool usesHighBeams;
            private float heldUpFor;

            public int Flashes { get; private set; }

            public WeavingPlayer(float wantedSpeed, bool usesHighBeams)
            {
                this.wantedSpeed = wantedSpeed;
                this.usesHighBeams = usesHighBeams;
            }

            public void Drive(Drive drive)
            {
                ref TrafficWorldState world = ref drive.World;
                float own = Room(drive, targetLane);
                int best = targetLane;
                for (int lane = 0; lane < 3; lane++)
                {
                    if (Room(drive, lane) > Mathf.Max(own + 8f, Room(drive, best))) best = lane;
                }

                bool waitsForGap = false;
                if (best != targetLane)
                {
                    int next = targetLane + System.Math.Sign(best - targetLane);
                    // Something is beside us: drop back a little and slip in behind it.
                    if (IsBesideClear(drive, next) && Room(drive, next) > 3f) targetLane = next;
                    else waitsForGap = true;
                }

                world.PlayerX = Mathf.MoveTowards(world.PlayerX, RoadLanes.CenterX(targetLane, 3f), 5f * Dt);
                int mask = RoadLanes.MaskFor(world.PlayerX, world.PlayerHalfWidth, 3f);
                float room = float.PositiveInfinity, leadSpeed = wantedSpeed;
                foreach (TrafficCar car in drive.Sim.Cars)
                {
                    float gap = car.MinZ - PlayerMaxZ;
                    if ((car.LaneMask & mask) == 0 || gap < -1f || gap >= room) continue;
                    room = gap;
                    leadSpeed = car.Speed;
                }
                foreach (Site site in drive.Sites)
                {
                    float gap = site.MinZ - PlayerMaxZ;
                    if (!RoadLanes.Contains(mask, site.Lane) || gap < -1f || gap >= room) continue;
                    room = gap;
                    leadSpeed = 0f;
                }

                float safeSpeed = leadSpeed + Mathf.Max(0f, room - 4f) * 0.8f;
                if (waitsForGap && room < 12f) safeSpeed -= 3f;
                world.PlayerSpeed = Mathf.Clamp(Mathf.MoveTowards(world.PlayerSpeed, Mathf.Min(wantedSpeed, safeSpeed), 12f * Dt), 5f, wantedSpeed);

                heldUpFor = world.PlayerSpeed < wantedSpeed * 0.75f ? heldUpFor + Dt : 0f;
                if (!usesHighBeams || heldUpFor < 1.5f) return;
                heldUpFor = 0f;
                if (drive.Sim.FlashHighBeams()) Flashes++;
            }

            private static float Room(Drive drive, int lane)
            {
                float room = 60f;
                foreach (TrafficCar car in drive.Sim.Cars)
                {
                    if (RoadLanes.Contains(car.LaneMask, lane) && car.MaxZ > PlayerMaxZ) room = Mathf.Min(room, car.MinZ - PlayerMaxZ);
                }
                foreach (Site site in drive.Sites)
                {
                    if (site.Lane == lane && site.MaxZ > PlayerMaxZ) room = Mathf.Min(room, site.MinZ - PlayerMaxZ);
                }
                return room;
            }

            private static bool IsBesideClear(Drive drive, int lane)
            {
                foreach (TrafficCar car in drive.Sim.Cars)
                {
                    if (RoadLanes.Contains(car.LaneMask, lane) && car.MaxZ > PlayerMinZ - 1f && car.MinZ < PlayerMaxZ + 1f) return false;
                }
                foreach (Site site in drive.Sites)
                {
                    if (site.Lane == lane && site.MaxZ > PlayerMinZ - 1f && site.MinZ < PlayerMaxZ + 1f) return false;
                }
                return true;
            }
        }

        [Test]
        public void EveryLaneChange_IsSignalledFirst_AndLeavesThePlayerRoom([Values(12f, 28f)] float playerSpeed)
        {
            int merges = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var drive = new Drive(seed, playerSpeed);
                var signalledFor = new Dictionary<int, float>();
                var merging = new HashSet<int>();
                for (int frame = 0; frame < 60 * 90; frame++)
                {
                    drive.Tick();
                    foreach (TrafficCar car in drive.Sim.Cars)
                    {
                        if (car.Maneuver.Phase == LaneChangePhase.Signalling)
                        {
                            signalledFor[car.Id] = car.Maneuver.SignallingTime;
                            Assert.AreNotEqual(TurnSignal.None, car.Signal);
                            Assert.AreEqual(RoadLanes.CenterX(car.Lane, 3f), car.X, 0.001f, "moved before merging");
                            merging.Remove(car.Id);
                        }
                        else if (car.Maneuver.Phase == LaneChangePhase.Merging && merging.Add(car.Id))
                        {
                            merges++;
                            Assert.GreaterOrEqual(signalledFor[car.Id], drive.Settings.SignalSeconds - 2f * Dt);
                            if (car.Maneuver.ToLane == 1 && car.MinZ > PlayerMaxZ)
                            {
                                float gapAfter = car.MinZ - PlayerMaxZ - (playerSpeed - car.Speed) * drive.Settings.MergeSeconds;
                                Assert.Greater(gapAfter, drive.Settings.PlayerMergeGap - 1f, $"cut in front of the player (seed {seed})");
                            }
                        }
                        else if (!car.Maneuver.IsActive)
                        {
                            merging.Remove(car.Id);
                        }
                    }
                }
            }
            Assert.Greater(merges, 3);
        }

        [Test]
        public void CarBlockedByRoadworks_MergesWithBlinker_BeforeTheSite()
        {
            var drive = new Drive(1, 12f) { Roadworks = false };
            drive.Sim.Clear();
            drive.World.PlayerX = 3f;
            drive.Sim.BeginFrame(drive.World);
            var car = new TrafficCar();
            drive.Sim.AddCar(car, 50f, 0, CarHalfLength);
            drive.Sites.Add(new Site(0, 120f, 135f));

            bool sawLeftLane = false, sawBlinker = false;
            for (int frame = 0; frame < 60 * 9 && !sawLeftLane; frame++)
            {
                drive.Tick();
                sawBlinker |= car.Signal == TurnSignal.Right;
                sawLeftLane = car.Lane == 1;
            }

            Assert.IsTrue(sawBlinker);
            Assert.IsTrue(sawLeftLane, "never left the closed lane");
        }

        [Test]
        public void CarThatCannotMerge_StopsWithHazards_InsideTheClosedLane()
        {
            var drive = new Drive(1, 5f) { Roadworks = false };
            drive.Sim.Clear();
            drive.Sim.BeginFrame(drive.World);
            var car = new TrafficCar();
            drive.Sim.AddCar(car, 50f, 0, CarHalfLength);
            // All neighbors closed too: there is no way out for this car.
            for (int lane = 0; lane < 3; lane++) drive.Sites.Add(new Site(lane, 80f, 95f));

            for (int frame = 0; frame < 60 * 10; frame++) drive.Tick();

            Assert.Less(car.Speed, 0.5f);
            Assert.AreEqual(TurnSignal.Hazard, car.Signal);
            Assert.AreEqual(-3f, car.X, 0.001f);
            drive.AssertNothingOverlaps();
        }

        [Test]
        public void Fork_CenterCar_TurnsAwayFromSideBySideOuterCar()
        {
            var rightCase = EmptyRoad(playerX: -3f, playerSpeed: 12f);
            rightCase.World.HasFork = true;
            rightCase.World.ForkCenterZ = 100f;
            rightCase.Sim.BeginFrame(rightCase.World);
            var outerRight = new TrafficCar();
            var centerRight = new TrafficCar();
            rightCase.Sim.AddCar(outerRight, 35f, 2, CarHalfLength);
            rightCase.Sim.AddCar(centerRight, 35f, 1, CarHalfLength);
            rightCase.Tick();
            Assert.AreEqual(1, outerRight.Branch);
            Assert.AreEqual(-1, centerRight.Branch);

            var leftCase = EmptyRoad(playerX: 3f, playerSpeed: 12f);
            leftCase.World.HasFork = true;
            leftCase.World.ForkCenterZ = 100f;
            leftCase.Sim.BeginFrame(leftCase.World);
            var outerLeft = new TrafficCar();
            var centerLeft = new TrafficCar();
            leftCase.Sim.AddCar(outerLeft, 35f, 0, CarHalfLength);
            leftCase.Sim.AddCar(centerLeft, 35f, 1, CarHalfLength);
            leftCase.Tick();
            Assert.AreEqual(-1, outerLeft.Branch);
            Assert.AreEqual(1, centerLeft.Branch);
        }

        [Test]
        public void WallBreak_FrontCarSpeedsUp_WhenRoadworkAndTwoCarsFillAllLanes()
        {
            var drive = EmptyRoad(playerX: 3f, playerSpeed: 12f);
            var front = new TrafficCar();
            var rear = new TrafficCar();
            drive.Sim.AddCar(front, 62f, 1, CarHalfLength, 0, TrafficVehicleClass.Heavy);
            drive.Sim.AddCar(rear, 58f, 2, CarHalfLength, 0, TrafficVehicleClass.Heavy);
            drive.Sites.Add(new Site(0, 56f, 70f));
            float startSpeed = front.Speed;

            for (int frame = 0; frame < 60; frame++)
            {
                drive.Tick();
                drive.AssertNothingOverlaps();
            }

            Assert.Greater(front.Speed, startSpeed + 0.5f);
        }

        [Test]
        public void StoppedCarBehindRoadworks_PullsOutOnceNeighborClears()
        {
            var drive = EmptyRoad(playerX: 3f, playerSpeed: 5f);
            var car = new TrafficCar();
            drive.Sim.AddCar(car, 110f, 0, CarHalfLength);
            drive.Sites.Add(new Site(0, 140f, 155f));
            drive.Sites.Add(new Site(1, 140f, 155f));

            bool stopped = false;
            for (int frame = 0; frame < 60 * 12 && !stopped; frame++)
            {
                drive.Tick();
                stopped = car.Speed < 0.5f && car.Signal == TurnSignal.Hazard;
            }
            Assert.IsTrue(stopped, "car should stop with hazards while neighbor lane is also closed");

            drive.Sites.RemoveAt(1);
            for (int frame = 0; frame < 60 * 12 && car.Lane != 1; frame++)
            {
                drive.Tick();
                drive.AssertNothingOverlaps();
            }
            for (int frame = 0; frame < 60 * 2; frame++)
            {
                drive.Tick();
                drive.AssertNothingOverlaps();
            }

            Assert.AreEqual(1, car.Lane);
            Assert.GreaterOrEqual(car.Speed, MinPlayerSpeed);
        }

        [Test]
        public void Fork_CarSlowedBehindWaitingBranchCar_ResumesCruiseOnTurn()
        {
            var drive = EmptyRoad(playerX: 3f, playerSpeed: 12f);
            drive.World.HasFork = true;
            drive.World.ForkCenterZ = 100f;
            drive.Sim.BeginFrame(drive.World);
            var waiting = new TrafficCar();
            var follower = new TrafficCar();
            drive.Sim.AddCar(waiting, 120f, 2, CarHalfLength, branch: 1);
            drive.Sim.AddCar(follower, 95f, 2, CarHalfLength, branch: 0, TrafficVehicleClass.Small);

            bool slowed = false;
            for (int frame = 0; frame < 60 * 8 && !slowed; frame++)
            {
                drive.Tick();
                slowed = follower.IsOnForkPath && follower.Speed < follower.CruiseSpeed - 1f;
            }
            Assert.IsTrue(slowed, "follower should brake behind the waiting branch car");

            drive.Sim.BeginTurn(1);
            Assert.GreaterOrEqual(follower.Speed, System.Math.Min(follower.CruiseSpeed, follower.TurnSpeed) - 0.01f);
        }

        [Test]
        public void Fork_FullThrottleTurn_CarsAheadNeverOverlap()
        {
            var drive = EmptyRoad(playerX: 3f, playerSpeed: 28f);
            drive.World.HasFork = true;
            drive.World.ForkCenterZ = 0f;
            drive.Sim.BeginFrame(drive.World);
            var trailing = new TrafficCar();
            var leading = new TrafficCar();
            drive.Sim.AddCar(trailing, 40f, 2, CarHalfLength, branch: 1, TrafficVehicleClass.Heavy);
            drive.Sim.AddCar(leading, 51f, 2, CarHalfLength, branch: 1, TrafficVehicleClass.Heavy);

            var turn = new ScriptedTurn(drive, 1);
            while (turn.Step())
            {
                drive.AssertNothingOverlaps();
                turn.AssertNoCarTouchesPlayer();
            }
            drive.AssertNothingOverlaps();
            turn.AssertNoCarTouchesPlayer();
        }

        [Test]
        public void Turn_LeftFromLeftLane_WithCenterCarTurningLeft_StaysInSeparateLanes()
        {
            var left = EmptyRoad(playerX: -3f, playerSpeed: 12f);
            left.World.HasFork = true;
            left.World.ForkCenterZ = 0f;
            left.Sim.BeginFrame(left.World);
            var leftOuterCar = new TrafficCar();
            var centerCar = new TrafficCar();
            left.Sim.AddCar(leftOuterCar, 16f, 0, CarHalfLength, branch: -1, TrafficVehicleClass.Small);
            left.Sim.AddCar(centerCar, 12f, 1, CarHalfLength, branch: -1, TrafficVehicleClass.Small);

            var leftTurn = new ScriptedTurn(left, -1);
            while (leftTurn.Step())
            {
                left.AssertNothingOverlaps();
                leftTurn.AssertNoCarTouchesPlayer();
            }
            left.AssertNothingOverlaps();
            leftTurn.AssertNoCarTouchesPlayer();
            left.Sim.CompleteTurn(-1);
            Assert.AreEqual(0, leftOuterCar.Lane);
            Assert.AreEqual(-3f, leftOuterCar.X, 0.01f);
            Assert.AreEqual(0f, left.World.PlayerX, 0.01f);
            Assert.AreEqual(2, centerCar.Lane);
            Assert.AreEqual(3f, centerCar.X, 0.01f);

            var right = EmptyRoad(playerX: 3f, playerSpeed: 12f);
            right.World.HasFork = true;
            right.World.ForkCenterZ = 0f;
            right.Sim.BeginFrame(right.World);
            var rightCenterCar = new TrafficCar();
            var rightOuterCar = new TrafficCar();
            right.Sim.AddCar(rightCenterCar, 12f, 1, CarHalfLength, branch: 1, TrafficVehicleClass.Small);
            right.Sim.AddCar(rightOuterCar, 16f, 2, CarHalfLength, branch: 1, TrafficVehicleClass.Small);

            var rightTurn = new ScriptedTurn(right, 1);
            while (rightTurn.Step())
            {
                right.AssertNothingOverlaps();
                rightTurn.AssertNoCarTouchesPlayer();
            }
            right.AssertNothingOverlaps();
            rightTurn.AssertNoCarTouchesPlayer();
            right.Sim.CompleteTurn(1);
            Assert.AreEqual(0, rightCenterCar.Lane);
            Assert.AreEqual(-3f, rightCenterCar.X, 0.01f);
            Assert.AreEqual(0f, right.World.PlayerX, 0.01f);
            Assert.AreEqual(2, rightOuterCar.Lane);
            Assert.AreEqual(3f, rightOuterCar.X, 0.01f);
        }

        [Test]
        public void Fork_VehiclesSlowDownWithBrakeLights_ByVehicleClass()
        {
            var drive = EmptyRoad(playerX: 0f, playerSpeed: 12f);
            drive.World.HasFork = true;
            drive.World.ForkCenterZ = 100f;
            drive.Sim.BeginFrame(drive.World);

            TrafficCar small = null;
            for (int i = 0; i < 20; i++)
            {
                var candidate = new TrafficCar();
                drive.Sim.AddCar(candidate, 82f, 0, CarHalfLength, 0, TrafficVehicleClass.Small);
                if (candidate.CruiseSpeed > candidate.TurnSpeed + 0.5f)
                {
                    small = candidate;
                    break;
                }
                drive.Sim.Clear();
                drive.Sim.BeginFrame(drive.World);
            }
            Assert.IsNotNull(small);
            drive.Sim.TryBeginBranchSeeding();

            var medium = new TrafficCar();
            var heavy = new TrafficCar();
            drive.Sim.AddCar(medium, 82f, 1, CarHalfLength, 0, TrafficVehicleClass.Medium);
            drive.Sim.AddCar(heavy, 82f, 2, CarHalfLength, 0, TrafficVehicleClass.Heavy);

            bool sawBraking = false;
            for (int frame = 0; frame < 60; frame++)
            {
                drive.Tick();
                sawBraking |= small.IsBraking;
            }

            Assert.IsTrue(sawBraking, "fast small vehicle should illuminate brake lights entering the fork");
            Assert.LessOrEqual(heavy.Speed, heavy.TurnSpeed + 0.25f);
            Assert.LessOrEqual(medium.Speed, medium.TurnSpeed + 0.25f);
            Assert.LessOrEqual(small.Speed, small.TurnSpeed + 0.25f);
            Assert.Less(heavy.TurnSpeed, medium.TurnSpeed);
            Assert.Less(medium.TurnSpeed, small.TurnSpeed);

            for (int frame = 0; frame < 60 * 8 && small.Z - drive.World.ForkCenterZ <= drive.Settings.ForkExitDistance; frame++)
            {
                drive.Tick();
            }
            for (int frame = 0; frame < 60 * 2; frame++) drive.Tick();
            Assert.Greater(small.Speed, small.TurnSpeed + 0.3f);
        }

        [Test]
        public void AdaptiveTurnAssist_MatchesBusSpeed_WithoutClippingOrBlockingAdjacentLane()
        {
            Assert.IsTrue(TrafficSimulation.ComputeTurnAssist(
                playerSpeed: 11.2f,
                gap: 3f,
                leadSpeed: 11.2f,
                followGap: 20f,
                safeGap: 6f,
                baseDeceleration: 14f,
                maxClosingSpeed: 10f,
                out float backOffTarget,
                out float backOffDecel));
            Assert.Less(backOffTarget, 11.2f, "assist should open the gap instead of hugging the bumper");
            Assert.GreaterOrEqual(backOffTarget, 9.0f, "assist should dip gently instead of slamming to a crawl");
            Assert.GreaterOrEqual(backOffDecel, 14f);
            Assert.LessOrEqual(backOffDecel, 28f);

            Assert.IsFalse(TrafficSimulation.ComputeTurnAssist(
                playerSpeed: 28f,
                gap: 10f,
                leadSpeed: 11.2f,
                followGap: 20f,
                safeGap: 6f,
                baseDeceleration: 14f,
                maxClosingSpeed: 10f,
                out _,
                out _), "assist should not engage above leadSpeed + 10");

            foreach (float entrySpeed in new[] { 12f, 19f })
            {
                var drive = EmptyRoad(playerX: 0f, playerSpeed: entrySpeed);
                drive.World.HasFork = true;
                drive.World.ForkCenterZ = 10f;
                drive.Sim.BeginFrame(drive.World);
                var bus = new TrafficCar();
                drive.Sim.AddCar(bus, PlayerMaxZ + 5f + CarHalfLength, 1, CarHalfLength, branch: -1, TrafficVehicleClass.Heavy);

                var turn = new ScriptedTurn(drive, -1);
                while (turn.Step())
                {
                    turn.AssertNoCarTouchesPlayer();
                }
                turn.AssertNoCarTouchesPlayer();
                Assert.LessOrEqual(drive.World.PlayerSpeed, bus.TurnSpeed + 0.5f, $"entrySpeed {entrySpeed}");
            }

            var adjacent = EmptyRoad(playerX: 0f, playerSpeed: 12f);
            adjacent.World.HasFork = true;
            adjacent.World.ForkCenterZ = 0f;
            adjacent.Sim.BeginFrame(adjacent.World);
            var sideBus = new TrafficCar();
            adjacent.Sim.AddCar(sideBus, PlayerMaxZ + 4f + CarHalfLength, 0, CarHalfLength, branch: -1, TrafficVehicleClass.Heavy);

            var sideTurn = new ScriptedTurn(adjacent, -1);
            while (sideTurn.Step())
            {
                sideTurn.AssertNoCarTouchesPlayer();
            }
            sideTurn.AssertNoCarTouchesPlayer();
            Assert.GreaterOrEqual(adjacent.World.PlayerSpeed, 11.9f);
        }

        [Test]
        public void ForkApproachAssist_DetectsLeadCarWithinApproachZone_AndIgnoresOtherLanes()
        {
            var far = EmptyRoad(playerX: 0f, playerSpeed: 16f);
            far.World.HasFork = true;
            far.World.ForkCenterZ = 60f;
            far.Sim.BeginFrame(far.World);
            AddCar(far, z: 12f, lane: 1);
            Assert.IsFalse(far.Sim.TryGetLeadCarOnForkApproach(30f, out _, out _));

            var otherLane = EmptyRoad(playerX: 0f, playerSpeed: 16f);
            otherLane.World.HasFork = true;
            otherLane.World.ForkCenterZ = 25f;
            otherLane.Sim.BeginFrame(otherLane.World);
            AddCar(otherLane, z: 12f, lane: 0);
            Assert.IsFalse(otherLane.Sim.TryGetLeadCarOnForkApproach(30f, out _, out _));

            var sameLane = EmptyRoad(playerX: 0f, playerSpeed: 16f);
            sameLane.World.HasFork = true;
            sameLane.World.ForkCenterZ = 25f;
            sameLane.Sim.BeginFrame(sameLane.World);
            AddCar(sameLane, z: 12f, lane: 1);
            Assert.IsTrue(sameLane.Sim.TryGetLeadCarOnForkApproach(30f, out float gap, out float leadSpeed));
            Assert.IsTrue(TrafficSimulation.ComputeTurnAssist(16f, gap, leadSpeed, 20f, 6f, 14f, 10f, out float target, out float decel));
            Assert.Less(target, 16f);
            Assert.GreaterOrEqual(decel, 14f);
            Assert.IsFalse(TrafficSimulation.ComputeTurnAssist(28f, gap, leadSpeed, 20f, 6f, 14f, 10f, out _, out _));
        }

        [Test]
        public void TurnAssist_ReleasesOnceLeadVanPeelsIntoOuterLane()
        {
            var drive = EmptyRoad(playerX: 0f, playerSpeed: 15f);
            drive.World.HasFork = true;
            drive.World.ForkCenterZ = 0f;
            drive.Sim.BeginFrame(drive.World);
            var van = new TrafficCar();
            drive.Sim.AddCar(van, 12f, 1, CarHalfLength, branch: -1, TrafficVehicleClass.Medium);

            var turn = new ScriptedTurn(drive, -1);
            Assert.IsFalse(drive.Sim.TryGetLeadCarInTurn(-1, out _, out _), "van peeling out to lane 2 should not brake the player in center lane");

            while (turn.Step())
            {
                turn.AssertNoCarTouchesPlayer();
            }
            turn.AssertNoCarTouchesPlayer();
            Assert.GreaterOrEqual(drive.World.PlayerSpeed, 14.9f);
        }

        [Test]
        public void Forks_CarsSplitWithBlinkers_AndNeverTouchTheTurningPlayer(
            [Values(1, 2, 3, 4, 5, 6)] int seed, [Values(5f, 12f)] float playerSpeed, [Values(-1, 1)] int playerBranch)
        {
            var drive = new Drive(seed, playerSpeed, playerX: playerBranch * 3f);

            for (int fork = 0; fork < 5; fork++)
            {
                drive.World.HasFork = true;
                drive.World.ForkCenterZ = 240f;
                bool sawFlow = false;

                while (drive.World.ForkCenterZ > 0f)
                {
                    drive.Tick();
                    drive.AssertNothingOverlaps();
                    foreach (TrafficCar car in drive.Sim.Cars)
                    {
                        float distance = car.Z - drive.World.ForkCenterZ;
                        if (distance > -40f && distance < 10f && !car.IsWaitingOnBranch)
                        {
                            sawFlow = true;
                            Assert.AreEqual(car.Branch < 0 ? TurnSignal.Left : TurnSignal.Right, car.Signal);
                            if (car.Lane != 1) Assert.AreEqual(car.Lane == 0 ? -1 : 1, car.Branch);
                        }
                    }
                }

                // Remove whatever the (non-steering) test player already ran into or is about to.
                RemoveOverlappingPlayer(drive);

                var turn = new ScriptedTurn(drive, playerBranch);
                while (turn.Step()) turn.AssertNoCarTouchesPlayer();
                turn.AssertNoCarTouchesPlayer();

                drive.Sim.CompleteTurn(playerBranch);
                drive.World.IsTurning = false;
                drive.World.HasFork = false;
                drive.World.SecondsSinceTurn = 0f;
                drive.World.PlayerSpeed = playerSpeed;
                // At walking pace every car is faster and long gone.
                if (playerSpeed > 6f) Assert.Greater(drive.Sim.Cars.Count, 0, "the road after the turn is empty");
                foreach (TrafficCar car in drive.Sim.Cars) Assert.AreEqual(0, car.Branch);

                drive.World.PlayerX = playerBranch * 3f;
                if (playerSpeed > 6f) Assert.IsTrue(sawFlow || fork == 0, "no traffic reached the fork");
            }
        }

        private static void RemoveOverlappingPlayer(Drive drive)
        {
            for (int i = drive.Sim.Cars.Count - 1; i >= 0; i--)
            {
                if (Touches(drive, drive.Sim.Cars[i])) drive.Sim.Remove(drive.Sim.Cars[i]);
            }
        }

        private static bool Touches(Drive drive, TrafficCar car)
        {
            return System.Math.Abs(car.X - drive.World.PlayerX) < 1.12f + 0.77f && car.MaxZ > PlayerMinZ && car.MinZ < PlayerMaxZ + 1f;
        }

        [Test]
        public void Turn_RightBehindACar_NeverEndsUpInsideIt(
            [Values(0.7f, 1.8f, 3f)] float playerX, [Values(1, 2)] int carLane, [Values(1.3f, 4f)] float gap, [Values(2.8f, 4.15f)] float halfLength)
        {
            int turnsTogether = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var drive = new Drive(seed, 6f, playerX) { Roadworks = false };
                drive.Sim.Clear();
                drive.World.HasFork = true;
                drive.World.ForkCenterZ = 100f;
                drive.Sim.BeginFrame(drive.World);
                var car = new TrafficCar();
                drive.Sim.AddCar(car, PlayerMaxZ + gap + halfLength, carLane, halfLength);

                while (drive.World.ForkCenterZ > 0f)
                {
                    // A player who tailgates the car all the way to the fork.
                    drive.World.PlayerSpeed = Mathf.Clamp(car.Speed + (car.MinZ - PlayerMaxZ - gap) * 2f, 5f, 28f);
                    drive.Tick();
                }

                if (car.Branch != 1) continue;
                turnsTogether++;
                var turn = new ScriptedTurn(drive, 1);
                while (turn.Step()) turn.AssertNoCarTouchesPlayer();
                turn.AssertNoCarTouchesPlayer();
            }
            Assert.Greater(turnsTogether, 0);
        }

        /// <summary>The turn exactly as WorldTurnExecutor drives it, seen from the fork chunk.</summary>
        private sealed class ScriptedTurn
        {
            private static readonly Vector3 Center = new Vector3(0f, 0f, 18.37f);
            private const float BodyOffsetX = 0.32f, BodyOffsetZ = 1.087f, BodyHalfWidth = 0.77f, BodyHalfLength = 1.437f;

            private readonly Drive drive;
            private readonly int branch;
            private float speed;
            private readonly TurnBezierCurve curve;
            private readonly ForkTrafficPath[,] paths = new ForkTrafficPath[3, 2];
            private readonly ForkTrafficPath playerPath;
            private readonly float startX;
            private readonly float targetExitX;
            private readonly int targetLane;
            private float travelled;
            private float distance;

            public ScriptedTurn(Drive drive, int branch)
            {
                this.drive = drive;
                this.branch = branch;
                startX = drive.World.PlayerX;
                targetExitX = TurnBezierCurve.ChooseForkExitLaneX(startX, branch < 0, 3f);
                targetLane = Mathf.Clamp(Mathf.RoundToInt(targetExitX / 3f) + 1, 0, 2);
                distance = -drive.World.ForkCenterZ;
                Vector3 left = new Vector3(-27.086f, 0f, 45.456f), right = new Vector3(27.086f, 0f, 45.456f);
                for (int lane = 0; lane < 3; lane++)
                {
                    float x = RoadLanes.CenterX(lane, 3f);
                    float leftNpcExitX = RoadLanes.CenterX(TrafficSimulation.NpcForkExitLane(lane, -1), 3f);
                    float rightNpcExitX = RoadLanes.CenterX(TrafficSimulation.NpcForkExitLane(lane, 1), 3f);
                    paths[lane, 0] = new ForkTrafficPath(Center, left, x, leftNpcExitX, drive.Settings.ForkExitDistance, drive.Settings.ForkCurveHandle);
                    paths[lane, 1] = new ForkTrafficPath(Center, right, x, rightNpcExitX, drive.Settings.ForkExitDistance, drive.Settings.ForkCurveHandle);
                }
                playerPath = new ForkTrafficPath(Center, branch < 0 ? left : right, 0f, drive.Settings.ForkExitDistance, drive.Settings.ForkCurveHandle);
                curve = TurnBezierCurve.BuildForIntersection(
                    new Vector3(drive.World.PlayerX, 0f, Center.z + distance), Center, (branch < 0 ? left : right) - Center, 26f, 9.3f, targetExitX);
                speed = Mathf.Max(5f, drive.World.PlayerSpeed);
                drive.World.IsTurning = true;
                drive.World.TurnBranch = branch;
                drive.World.PlayerSpeed = speed;
                drive.Sim.BeginFrame(drive.World);
                drive.Sim.BeginTurn(branch, targetLane);
            }

            public bool Step()
            {
                if (drive.Sim.TryGetLeadCarInTurn(branch, out float leadGap, out float leadSpeed)
                    && TrafficSimulation.ComputeTurnAssist(speed, leadGap, leadSpeed, 10f, 4f, 12f, 10f, out float assistTarget, out float assistDecel)
                    && speed > assistTarget)
                {
                    speed = Mathf.MoveTowards(speed, Mathf.Max(5f, assistTarget), assistDecel * Dt);
                    drive.World.PlayerSpeed = speed;
                }
                travelled += speed * Dt;
                float t = Mathf.Clamp01(travelled / curve.ArcLength);
                distance = playerPath.ClosestDistance(curve.EvaluatePosition(t), distance, 3f);
                // Tick moves the fork by one step of a straight road; the turn decides where it really is.
                drive.World.ForkCenterZ = -distance + speed * Dt;
                drive.World.PlayerX = Mathf.Lerp(startX, targetExitX, Mathf.SmoothStep(0f, 1f, t));
                drive.Tick();
                return travelled < curve.ArcLength;
            }

            public void AssertNoCarTouchesPlayer()
            {
                float t = Mathf.Clamp01(travelled / curve.ArcLength);
                float yaw = 45f * branch * Mathf.SmoothStep(0f, 1f, t);
                Vector3 body = curve.EvaluatePosition(t) + Rotate(new Vector3(BodyOffsetX, 0f, BodyOffsetZ), yaw);
                foreach (TrafficCar car in drive.Sim.Cars)
                {
                    paths[car.ForkEntryLane, car.Branch < 0 ? 0 : 1].Evaluate(car.Z - drive.World.ForkCenterZ, out Vector3 position, out float carYaw);
                    if (BoxesOverlap(body, yaw, BodyHalfWidth, BodyHalfLength, position, carYaw, 1.12f, car.HalfLength))
                    {
                        Assert.Fail($"player is inside car {car.Id} (lane {car.Lane}) at {t:P0} of the turn, speed {speed:F1}, gap {car.MinZ - PlayerMaxZ:F2}");
                    }
                }
            }

            private static bool BoxesOverlap(Vector3 a, float yawA, float halfWidthA, float halfLengthA, Vector3 b, float yawB, float halfWidthB, float halfLengthB)
            {
                Vector3 between = b - a;
                foreach (float yaw in new[] { yawA, yawA + 90f, yawB, yawB + 90f })
                {
                    Vector3 axis = Rotate(Vector3.forward, yaw);
                    float reach = Reach(axis, yawA, halfWidthA, halfLengthA) + Reach(axis, yawB, halfWidthB, halfLengthB);
                    if (Mathf.Abs(Vector3.Dot(between, axis)) >= reach) return false;
                }
                return true;
            }

            private static float Reach(Vector3 axis, float yaw, float halfWidth, float halfLength)
            {
                return halfWidth * Mathf.Abs(Vector3.Dot(axis, Rotate(Vector3.right, yaw))) + halfLength * Mathf.Abs(Vector3.Dot(axis, Rotate(Vector3.forward, yaw)));
            }

            private static Vector3 Rotate(Vector3 v, float yaw)
            {
                float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
                return new Vector3(v.x * cos + v.z * sin, v.y, v.z * cos - v.x * sin);
            }
        }

        [Test]
        public void NothingSpawnsPastAForkOrTheFinish()
        {
            var drive = new Drive(1, 12f);
            drive.World.HasFork = true;
            drive.World.ForkCenterZ = 200f;
            drive.World.FinishZ = 100f;
            drive.Sim.BeginFrame(drive.World);

            Assert.IsFalse(drive.Sim.IsSpawnAllowedAt(130f), "past the finish");
            Assert.IsTrue(drive.Sim.IsSpawnAllowedAt(90f));
            drive.World.FinishZ = float.PositiveInfinity;
            drive.Sim.BeginFrame(drive.World);
            Assert.IsFalse(drive.Sim.IsSpawnAllowedAt(130f), "too close to the fork");
            Assert.IsTrue(drive.Sim.IsSpawnAllowedAt(120f));
        }

        [Test]
        public void Step_DoesNotAllocate()
        {
            var drive = new Drive(3, 12f) { Roadworks = false };
            for (int i = 0; i < 600; i++) drive.Tick();

            drive.Sim.BeginFrame(drive.World);
            drive.Sim.Step(Dt);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                drive.Sim.BeginFrame(drive.World);
                drive.Sim.Step(Dt);
            }
            Assert.LessOrEqual(System.GC.GetAllocatedBytesForCurrentThread() - before, 0L);
        }
    }
}
