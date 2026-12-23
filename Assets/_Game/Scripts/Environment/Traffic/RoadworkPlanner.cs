namespace DoomDriver.Traffic
{
    /// <summary>Pure lane-closure rules for roadworks: one outer lane at a time, never the center one.</summary>
    public static class RoadworkPlanner
    {
        private const int OuterLanes = 0b101;

        /// <summary>
        /// Picks the left or right lane to close, -1 when both have traffic near the site.
        /// availableMask = lanes with no traffic near the site.
        /// </summary>
        public static int PickClosedLane(int availableMask, float roll) => RoadLanes.Pick(availableMask & OuterLanes, roll);

        /// <summary>
        /// Picks the left or right lane to close, or -1 if either outer lane is already blocked
        /// (preventing roadwork funnels opposite a stopped car or another barricade).
        /// </summary>
        public static int PickClosedLane(int availableMask, int blockedMask, float roll)
        {
            if ((blockedMask & OuterLanes) != 0) return -1;
            return PickClosedLane(availableMask, roll);
        }

        /// <summary>True when the site ends far enough before a fork center and the finish line (pass +Infinity when absent).</summary>
        public static bool IsSiteAllowed(float siteEndZ, float forkCenterZ, float forkClearance, float finishZ, float finishClearance)
        {
            return siteEndZ <= forkCenterZ - forkClearance && siteEndZ <= finishZ - finishClearance;
        }
    }
}
