using DoomDriver.Traffic;
using NUnit.Framework;

namespace DoomDriver.Tests
{
    /// <summary>Lane geometry, the shared occupancy model and roadwork lane-closure rules.</summary>
    public class TrafficLaneModelTests
    {
        private const float LaneDistance = 3f;

        private static LaneSpan Car(int lane, float minZ, float maxZ, float speed = 7f, int id = 1, int branch = 0)
        {
            return new LaneSpan(RoadLanes.Bit(lane), minZ, maxZ, speed, id, LaneOccupant.Vehicle, branch);
        }

        private static LaneSpan Block(int lane, float minZ, float maxZ)
        {
            return new LaneSpan(RoadLanes.Bit(lane), minZ, maxZ, 0f, LaneReservationMap.NoOwner, LaneOccupant.Static);
        }

        [Test]
        public void LaneCenters_MatchTheRoad()
        {
            Assert.AreEqual(-3f, RoadLanes.CenterX(0, LaneDistance));
            Assert.AreEqual(3f, RoadLanes.CenterX(2, LaneDistance));
            Assert.AreEqual(0, RoadLanes.Nearest(-4.5f, LaneDistance));
            Assert.AreEqual(1, RoadLanes.Nearest(1.2f, LaneDistance));
            Assert.AreEqual(2, RoadLanes.Nearest(99f, LaneDistance));
        }

        [Test]
        public void GutterProp_BlocksNoTrafficLane_BarrierBlocksExactlyOne()
        {
            Assert.AreEqual(0, RoadLanes.MaskFor(4.35f + 0.38f, 0.38f, LaneDistance), "trash at the curb");
            Assert.AreEqual(0b100, RoadLanes.MaskFor(3f, 1.07f, LaneDistance), "barrier centered in the right lane");
            Assert.AreEqual(0b110, RoadLanes.MaskFor(1.5f, 0.77f, LaneDistance), "player straddling a lane line");
        }

        [Test]
        public void Pick_ReturnsOnlyLanesOfTheMask()
        {
            Assert.AreEqual(0, RoadLanes.Pick(0b101, 0f));
            Assert.AreEqual(2, RoadLanes.Pick(0b101, 0.999f));
            Assert.AreEqual(2, RoadLanes.Pick(0b101, 1f));
            Assert.AreEqual(-1, RoadLanes.Pick(0, 0.5f));
        }

        [Test]
        public void FindAheadAndBehind_ReturnTheNearestInTheSameLane()
        {
            var map = new LaneReservationMap();
            map.Add(Car(1, 40f, 45f, id: 2));
            map.Add(Car(1, 20f, 25f, id: 3));
            map.Add(Car(1, -10f, -5f, id: 4));
            map.Add(Car(0, 10f, 15f, id: 5));

            Assert.IsTrue(map.TryFindAhead(1, 0f, 0, 1, out LaneSpan ahead));
            Assert.AreEqual(3, ahead.OwnerId);
            Assert.IsTrue(map.TryFindBehind(1, 0f, 0, 1, out LaneSpan behind));
            Assert.AreEqual(4, behind.OwnerId);
            Assert.IsFalse(map.TryFindAhead(2, 0f, 0, 1, out _));
        }

        [Test]
        public void ForkBranches_DoNotSeeEachOther_ButBothSeeTheSharedRoad()
        {
            var map = new LaneReservationMap();
            map.Add(Car(1, 20f, 25f, id: 2, branch: -1));
            map.Add(Car(1, 50f, 55f, id: 3, branch: 0));

            Assert.IsTrue(map.TryFindAhead(1, 0f, 1, 1, out LaneSpan fromRight));
            Assert.AreEqual(3, fromRight.OwnerId);
            Assert.IsTrue(map.TryFindAhead(1, 0f, -1, 1, out LaneSpan fromLeft));
            Assert.AreEqual(2, fromLeft.OwnerId);
        }

        [Test]
        public void DistanceToBlock_CountsStaticsAndStuckCars_NotMovingTraffic()
        {
            var map = new LaneReservationMap();
            map.Add(Car(1, 20f, 25f, speed: 7f, id: 2));
            Assert.AreEqual(float.PositiveInfinity, map.DistanceToBlock(1, 0f, 0, 1, 2f));

            map.Add(Block(1, 60f, 75f));
            Assert.AreEqual(60f, map.DistanceToBlock(1, 0f, 0, 1, 2f), 0.001f);

            map.Add(Car(1, 48f, 54f, speed: 0f, id: 3));
            Assert.AreEqual(48f, map.DistanceToBlock(1, 0f, 0, 1, 2f), 0.001f);
        }

        [Test]
        public void PickClosedLane_OnlyOuterLanes_AndNeverALaneWithTraffic()
        {
            for (int available = 0; available <= RoadLanes.AllMask; available++)
            {
                for (float roll = 0f; roll <= 1f; roll += 0.1f)
                {
                    int lane = RoadworkPlanner.PickClosedLane(available, roll);
                    Assert.AreNotEqual(1, lane, "the center lane stays open");
                    if (lane >= 0) Assert.IsTrue(RoadLanes.Contains(available, lane));
                    else Assert.AreEqual(0, available & 0b101);
                }
            }
        }

        [Test]
        public void RoadworkSite_KeepsClearOfForksAndTheFinish()
        {
            const float none = float.PositiveInfinity;
            Assert.IsTrue(RoadworkPlanner.IsSiteAllowed(180f, none, 55f, none, 60f));
            Assert.IsFalse(RoadworkPlanner.IsSiteAllowed(180f, 230f, 55f, none, 60f), "too close to the fork");
            Assert.IsFalse(RoadworkPlanner.IsSiteAllowed(180f, 90f, 55f, none, 60f), "beyond the fork");
            Assert.IsFalse(RoadworkPlanner.IsSiteAllowed(180f, none, 55f, 200f, 60f), "at the finish");
        }

        [Test]
        public void BlockedLaneMask_IncludesStaticsAndStuckCars_NotMovingTrafficOrPlayer()
        {
            var map = new LaneReservationMap();
            map.Add(Car(0, 10f, 15f, speed: 9f, id: 1));
            map.Add(new LaneSpan(RoadLanes.Bit(1), 10f, 15f, 0f, LaneReservationMap.NoOwner, LaneOccupant.Player));
            Assert.AreEqual(0, map.BlockedLaneMask(0f, 30f, stuckSpeed: 2f));

            map.Add(Car(2, 10f, 15f, speed: 0.5f, id: 2));
            Assert.AreEqual(0b100, map.BlockedLaneMask(0f, 30f, stuckSpeed: 2f));

            map.Add(Block(0, 20f, 25f));
            Assert.AreEqual(0b101, map.BlockedLaneMask(0f, 30f, stuckSpeed: 2f));
        }

        [Test]
        public void PickClosedLane_RejectsFunnel_WhenOppositeOuterLaneIsBlocked()
        {
            Assert.AreEqual(-1, RoadworkPlanner.PickClosedLane(0b011, blockedMask: 0b100, roll: 0.5f));
            Assert.AreEqual(-1, RoadworkPlanner.PickClosedLane(0b110, blockedMask: 0b001, roll: 0.5f));
            Assert.AreEqual(0, RoadworkPlanner.PickClosedLane(0b011, blockedMask: 0b010, roll: 0.5f), "center blocker does not funnel outer lanes");
            Assert.AreEqual(2, RoadworkPlanner.PickClosedLane(0b111, blockedMask: 0, roll: 0.9f));
        }
    }
}
