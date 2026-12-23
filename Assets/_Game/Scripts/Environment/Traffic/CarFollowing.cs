using System;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Pure longitudinal driving: eases toward the desired speed, keeps a speed-dependent gap to whatever is
    /// ahead, and guarantees that a car never closes the last HardGap meters.
    /// </summary>
    public static class CarFollowing
    {
        /// <summary>
        /// Slowest a car drives behind moving traffic; must stay above the player's minimum speed (5), so a car
        /// in an open lane is never an unavoidable obstacle.
        /// </summary>
        public const float OpenLaneFloorSpeed = 5.5f;

        public static float DesiredGap(float speed, TrafficSettings settings)
        {
            return settings.MinGap + settings.HeadwaySeconds * speed;
        }

        /// <summary>Next speed on an open road.</summary>
        public static float FreeSpeed(float speed, float desiredSpeed, float acceleration, TrafficSettings settings, float dt)
        {
            return speed < desiredSpeed
                ? Math.Min(desiredSpeed, speed + acceleration * dt)
                : Math.Max(desiredSpeed, speed - settings.CoastDeceleration * dt);
        }

        /// <summary>Next speed with something ahead (gap = its rear minus our front bumper).</summary>
        public static float FollowSpeed(
            float speed,
            float desiredSpeed,
            float gap,
            float leadSpeed,
            float acceleration,
            TrafficSettings settings,
            float dt)
        {
            float next = FreeSpeed(speed, desiredSpeed, acceleration, settings, dt);
            float room = Math.Max(0f, gap - settings.HardGap);

            float followSpeed = leadSpeed + (gap - DesiredGap(speed, settings)) / settings.GapCloseSeconds;
            // Opening up a gap that is too small (after a merge) must not turn into crawling.
            followSpeed = Math.Max(followSpeed, Math.Min(leadSpeed, OpenLaneFloorSpeed));
            if (followSpeed < next)
            {
                float closing = Math.Max(0f, speed - leadSpeed);
                float needed = room > 0.01f ? closing * closing / (2f * room) : settings.MaxBraking;
                float braking = Math.Min(settings.MaxBraking, Math.Max(settings.ComfortableBraking, needed * 1.25f));
                next = Math.Max(followSpeed, speed - braking * dt);
            }

            // Last resort (something cut in): never cover more than the room that is left.
            return dt > 0f ? Math.Min(next, Math.Max(0f, leadSpeed + room / dt)) : next;
        }
    }
}
