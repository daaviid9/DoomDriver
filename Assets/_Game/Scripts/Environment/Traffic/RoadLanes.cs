using System;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Pure lane geometry for the three-lane road. Lanes are indexed 0 (left) to 2 (right), centered on
    /// X = -laneDistance, 0, +laneDistance. Lane sets are bit masks (bit i = lane i).
    /// </summary>
    public static class RoadLanes
    {
        public const int Count = 3;
        public const int AllMask = 0b111;

        /// <summary>Half-width a vehicle needs inside a lane (half of the widest car plus a small margin).</summary>
        public const float CorridorHalfWidth = 1.35f;

        public static int Bit(int lane) => 1 << lane;

        public static bool IsValid(int lane) => lane >= 0 && lane < Count;

        public static bool Contains(int mask, int lane) => (mask & Bit(lane)) != 0;

        public static float CenterX(int lane, float laneDistance) => (lane - 1) * laneDistance;

        public static int Nearest(float x, float laneDistance)
        {
            int lane = (int)Math.Round(x / laneDistance, MidpointRounding.AwayFromZero) + 1;
            return lane < 0 ? 0 : lane >= Count ? Count - 1 : lane;
        }

        /// <summary>Lanes whose driving corridor is touched by a body at the given X.</summary>
        public static int MaskFor(float centerX, float halfWidth, float laneDistance)
        {
            int mask = 0;
            for (int lane = 0; lane < Count; lane++)
            {
                if (Math.Abs(centerX - CenterX(lane, laneDistance)) < halfWidth + CorridorHalfWidth) mask |= Bit(lane);
            }
            return mask;
        }

        public static int CountLanes(int mask)
        {
            int count = 0;
            for (int lane = 0; lane < Count; lane++)
            {
                if (Contains(mask, lane)) count++;
            }
            return count;
        }

        /// <summary>Picks one lane of the mask from a 0..1 roll. Returns -1 for an empty mask.</summary>
        public static int Pick(int mask, float roll)
        {
            int count = CountLanes(mask);
            if (count == 0) return -1;

            int index = Math.Min(count - 1, (int)(roll * count));
            for (int lane = 0; lane < Count; lane++)
            {
                if (Contains(mask, lane) && index-- == 0) return lane;
            }
            return -1;
        }
    }
}
