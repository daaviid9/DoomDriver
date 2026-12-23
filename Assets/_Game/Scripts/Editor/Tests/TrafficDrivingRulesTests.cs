using DoomDriver.Traffic;
using NUnit.Framework;
using UnityEngine;

namespace DoomDriver.Tests
{
    /// <summary>Car following, blinkers, lane-change rules and the Y-fork path.</summary>
    public class TrafficDrivingRulesTests
    {
        private const float Dt = 1f / 60f;
        private static readonly TrafficSettings Settings = new TrafficSettings();

        // Geometry of RoadChunk_YFork.prefab.
        private static readonly Vector3 ForkCenter = new Vector3(0f, 0f, 18.37f);
        private static readonly Vector3 LeftExit = new Vector3(-27.086f, 0f, 45.456f);
        private static readonly Vector3 RightExit = new Vector3(27.086f, 0f, 45.456f);

        [Test]
        public void Following_SettlesBehindASlowerCar_WithoutTouchingIt()
        {
            float speed = 8f, gap = 40f, smallestGap = gap;
            for (float t = 0f; t < 60f; t += Dt)
            {
                speed = CarFollowing.FollowSpeed(speed, 8f, gap, 6f, Settings.Acceleration, Settings, Dt);
                gap += (6f - speed) * Dt;
                smallestGap = Mathf.Min(smallestGap, gap);
            }

            Assert.AreEqual(6f, speed, 0.1f);
            Assert.AreEqual(CarFollowing.DesiredGap(6f, Settings), gap, 0.5f);
            Assert.Greater(smallestGap, Settings.HardGap);
        }

        [Test]
        public void Following_StopsBeforeRoadworks()
        {
            float speed = 8f, gap = 60f;
            for (float t = 0f; t < 60f; t += Dt)
            {
                speed = CarFollowing.FollowSpeed(speed, 8f, gap, 0f, Settings.Acceleration, Settings, Dt);
                gap -= speed * Dt;
            }

            Assert.AreEqual(0f, speed, 0.05f);
            Assert.AreEqual(Settings.MinGap, gap, 0.5f);
        }

        [Test]
        public void Following_PlayerCutsInAndBrakes_NeverOverlaps()
        {
            float speed = 8f, gap = 1.5f, lead = 8f;
            for (float t = 0f; t < 10f; t += Dt)
            {
                lead = Mathf.Max(5f, lead - 14f * Dt);
                speed = CarFollowing.FollowSpeed(speed, 8f, gap, lead, Settings.Acceleration, Settings, Dt);
                gap += (lead - speed) * Dt;
                Assert.Greater(gap, 0f);
            }
        }

        [Test]
        public void Blinker_LightsImmediately_AndFlashesAtTheGivenRate()
        {
            Assert.IsTrue(TurnSignalPattern.IsLit(0f, 1.5f));
            Assert.IsFalse(TurnSignalPattern.IsLit(0.5f, 1.5f));
            Assert.IsTrue(TurnSignalPattern.IsLit(0.7f, 1.5f));
            Assert.AreEqual(TurnSignal.Left, TurnSignalPattern.Toward(1, 0));
            Assert.AreEqual(TurnSignal.Right, TurnSignalPattern.Toward(1, 2));
        }

        [Test]
        public void Maneuver_CanOnlyBeCancelledBeforeMovingSideways()
        {
            var maneuver = LaneChangeManeuver.Begin(1, 2, false);
            Assert.AreEqual(0f, maneuver.Progress);
            maneuver.Cancel();
            Assert.IsFalse(maneuver.IsActive);

            maneuver = LaneChangeManeuver.Begin(1, 2, false);
            maneuver.StartMerging();
            maneuver.TickMerge(1.1f, 2.2f);
            maneuver.Cancel();
            Assert.IsTrue(maneuver.IsActive);
            Assert.AreEqual(0.5f, maneuver.Progress, 0.001f);
            Assert.IsTrue(maneuver.TickMerge(1.2f, 2.2f));
            Assert.AreEqual(1f, maneuver.Progress);
        }

        [Test]
        public void MergeIntoPlayersLane_NeedsMoreRoomTheFasterThePlayerDrives()
        {
            const float seconds = 3.7f;
            Assert.IsFalse(Fair(targetLane: 1, carMinZ: 30f, playerSpeed: 12f, seconds));
            Assert.IsTrue(Fair(targetLane: 1, carMinZ: 45f, playerSpeed: 12f, seconds));
            Assert.IsFalse(Fair(targetLane: 1, carMinZ: 100f, playerSpeed: 28f, seconds));
            Assert.IsTrue(Fair(targetLane: 1, carMinZ: 145f, playerSpeed: 28f, seconds));
            Assert.IsTrue(Fair(targetLane: 0, carMinZ: 30f, playerSpeed: 28f, seconds), "not the player's lane");
            Assert.IsFalse(Fair(targetLane: 0, carMinZ: 5f, playerSpeed: 12f, seconds), "level with the player");
        }

        private static bool Fair(int targetLane, float carMinZ, float playerSpeed, float seconds)
        {
            return LaneChangePlanner.IsFairToPlayer(targetLane, carMinZ, carMinZ + 5.6f, 7f, 0b010, -0.35f, 2.52f, playerSpeed, seconds, Settings);
        }

        [Test]
        public void EscapeLane_PrefersOpenNeighbor_AndCrossesTwoClosedLanes()
        {
            const float open = float.PositiveInfinity;
            Assert.AreEqual(1, LaneChangePlanner.ChooseEscapeLane(0, 60f, 60f, open, open, 0));
            Assert.AreEqual(2, LaneChangePlanner.ChooseEscapeLane(1, 60f, open, 60f, open, avoidMask: 0b001));
            Assert.AreEqual(0, LaneChangePlanner.ChooseEscapeLane(1, 60f, open, 60f, open, avoidMask: 0b100));
            Assert.AreEqual(1, LaneChangePlanner.ChooseEscapeLane(0, 60f, 60f, 62f, open, 0), "through the closed center lane");
            Assert.AreEqual(LaneChangePlanner.NoLane, LaneChangePlanner.ChooseEscapeLane(0, 25f, 25f, 27f, open, 0), "too late for two changes");
        }

        [TestCase(0, -1)]
        [TestCase(1, -1)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        public void ForkPath_IsContinuous_AndClearsTheCrashBarrier(int lane, int branch)
        {
            ForkTrafficPath path = PathFor(lane, branch);
            const float halfWidth = 1.27f, halfLength = 4.2f; // bus

            path.Evaluate(-40f, out Vector3 previous, out float previousYaw);
            for (float d = -40f + 0.1f; d < 90f; d += 0.1f)
            {
                path.Evaluate(d, out Vector3 position, out float yaw);
                Assert.Less(Vector3.Distance(previous, position), 0.2f, $"jump at {d}");
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)), 1.5f, $"yaw snap at {d}");
                previous = position;
                previousYaw = yaw;

                AssertBodyClearsBarrier(position, yaw, halfWidth, halfLength, d);
            }
        }

        [TestCase(0, -1)]
        [TestCase(1, 1)]
        [TestCase(2, 1)]
        public void ForkPath_EndsInTheSameLaneOfTheBranch(int lane, int branch)
        {
            ForkTrafficPath path = PathFor(lane, branch);
            path.Evaluate(80f, out Vector3 position, out float yaw);

            Assert.AreEqual(45f * branch, yaw, 0.01f);
            // What the world turn does: rotate the branch back onto +Z around the fork center.
            Vector3 straightened = Rotate(position - ForkCenter, -45f * branch);
            Assert.AreEqual(RoadLanes.CenterX(lane, 3f), straightened.x, 0.01f);
            Assert.Greater(straightened.z, 60f);
        }

        [TestCase(0, -1, 0)]
        [TestCase(1, -1, 2)]
        [TestCase(1, 1, 0)]
        [TestCase(2, 1, 2)]
        public void ForkPath_NpcExitToOppositeSide_IsContinuous_AndClearsTheCrashBarrier(int entryLane, int branch, int exitLane)
        {
            var path = new ForkTrafficPath(
                ForkCenter,
                branch < 0 ? LeftExit : RightExit,
                RoadLanes.CenterX(entryLane, 3f),
                RoadLanes.CenterX(exitLane, 3f),
                Settings.ForkExitDistance,
                Settings.ForkCurveHandle);
            const float halfWidth = 1.27f, halfLength = 4.2f; // bus

            path.Evaluate(-40f, out Vector3 previous, out float previousYaw);
            for (float d = -40f + 0.1f; d < 90f; d += 0.1f)
            {
                path.Evaluate(d, out Vector3 position, out float yaw);
                Assert.Less(Vector3.Distance(previous, position), 0.25f, $"jump at {d}");
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(previousYaw, yaw)), 2.5f, $"yaw snap at {d}");
                previous = position;
                previousYaw = yaw;

                AssertBodyClearsBarrier(position, yaw, halfWidth, halfLength, d);
            }

            path.Evaluate(80f, out Vector3 endPos, out float endYaw);
            Assert.AreEqual(45f * branch, endYaw, 0.01f);
            Vector3 straightened = Rotate(endPos - ForkCenter, -45f * branch);
            Assert.AreEqual(RoadLanes.CenterX(exitLane, 3f), straightened.x, 0.01f);
        }

        private static Vector3 Rotate(Vector3 v, float yaw)
        {
            float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
            return new Vector3(v.x * cos + v.z * sin, v.y, v.z * cos - v.x * sin);
        }

        private static ForkTrafficPath PathFor(int lane, int branch)
        {
            return new ForkTrafficPath(ForkCenter, branch < 0 ? LeftExit : RightExit, RoadLanes.CenterX(lane, 3f), Settings.ForkExitDistance, Settings.ForkCurveHandle);
        }

        private static void AssertBodyClearsBarrier(Vector3 position, float yaw, float halfWidth, float halfLength, float distance)
        {
            for (float along = -halfLength; along <= halfLength; along += halfLength / 8f)
            {
                for (int side = -1; side <= 1; side++)
                {
                    Vector3 p = position + Rotate(new Vector3(side * halfWidth, 0f, along), yaw);
                    // ForkCrashBarrier box: 3.5 x 2.5 m centered on (0.054, 30.53).
                    bool inside = Mathf.Abs(p.x - 0.054f) < 1.75f && Mathf.Abs(p.z - 30.53f) < 1.25f;
                    Assert.IsFalse(inside, $"hits the barrier at {distance}");
                }
            }
        }
    }
}
