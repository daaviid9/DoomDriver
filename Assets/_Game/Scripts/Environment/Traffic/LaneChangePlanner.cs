using System;

namespace DoomDriver.Traffic
{
    /// <summary>Pure lane-change rules: gap acceptance between cars, fairness to the player and roadwork escape lanes.</summary>
    public static class LaneChangePlanner
    {
        public const int NoLane = -1;

        /// <summary>
        /// True when a body fits between the cars in the target lane and still does after the maneuver,
        /// given how fast the gaps are closing.
        /// </summary>
        public static bool HasGap(
            LaneReservationMap map,
            int targetLane,
            float minZ,
            float maxZ,
            float speed,
            int branch,
            int ownerId,
            float maneuverSeconds,
            float mergeGap)
        {
            float midZ = (minZ + maxZ) * 0.5f;
            if (map.TryFindAhead(targetLane, midZ, branch, ownerId, out LaneSpan ahead))
            {
                float closing = Math.Max(0f, speed - ahead.Speed);
                if (ahead.MinZ - maxZ < mergeGap + closing * maneuverSeconds) return false;
            }

            if (map.TryFindBehind(targetLane, midZ, branch, ownerId, out LaneSpan behind) && behind.Occupant != LaneOccupant.Player)
            {
                float closing = Math.Max(0f, behind.Speed - speed);
                if (minZ - behind.MaxZ < mergeGap + closing * maneuverSeconds) return false;
            }

            return true;
        }

        /// <summary>
        /// Never merge level with the player, and never into the player's lane unless a safe distance and
        /// time to contact remain once the merge is finished.
        /// </summary>
        public static bool IsFairToPlayer(
            int targetLane,
            float carMinZ,
            float carMaxZ,
            float carSpeed,
            int playerLaneMask,
            float playerMinZ,
            float playerMaxZ,
            float playerSpeed,
            float maneuverSeconds,
            TrafficSettings settings,
            bool playerAskedForIt = false)
        {
            // A flashed car right in front of the player may leave the player's lane at once.
            bool makesWay = playerAskedForIt && carMinZ > playerMaxZ && !RoadLanes.Contains(playerLaneMask, targetLane);
            if (makesWay) return true;

            float side = settings.PlayerSideClearance;
            if (carMaxZ > playerMinZ - side && carMinZ < playerMaxZ + side) return false;
            if (carMinZ < playerMaxZ || !RoadLanes.Contains(playerLaneMask, targetLane)) return true;

            float closing = Math.Max(0f, playerSpeed - carSpeed);
            float gapAfterMerge = carMinZ - playerMaxZ - closing * maneuverSeconds;
            return gapAfterMerge >= Math.Max(settings.PlayerMergeGap, closing * settings.PlayerMergeSeconds);
        }

        /// <summary>
        /// Next lane to take when the own lane is blocked: an open neighbor, or a neighbor that leads to an open
        /// lane while there is still room for a second change. NoLane when there is no way out.
        /// </summary>
        public static int ChooseEscapeLane(int lane, float ownBlock, float leftBlock, float centerBlock, float rightBlock, int avoidMask)
        {
            const float ClearlyFarther = 15f;
            const float RoomForSecondChange = 35f;

            if (lane != 1)
            {
                if (centerBlock > ownBlock + ClearlyFarther) return 1;
                float farBlock = lane == 0 ? rightBlock : leftBlock;
                return ownBlock > RoomForSecondChange && centerBlock > RoomForSecondChange && farBlock > ownBlock + ClearlyFarther ? 1 : NoLane;
            }

            bool leftOpen = leftBlock > ownBlock + ClearlyFarther;
            bool rightOpen = rightBlock > ownBlock + ClearlyFarther;
            if (leftOpen && rightOpen) return RoadLanes.Contains(avoidMask, 0) ? 2 : RoadLanes.Contains(avoidMask, 2) ? 0 : leftBlock > rightBlock ? 0 : 2;
            return leftOpen ? 0 : rightOpen ? 2 : NoLane;
        }
    }
}
