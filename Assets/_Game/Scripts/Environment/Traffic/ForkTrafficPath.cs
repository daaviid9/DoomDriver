using DoomDriver.Navigation;
using UnityEngine;

namespace DoomDriver.Traffic
{
    /// <summary>
    /// Pure path of one lane through a Y-fork, in the fork chunk's local space: straight up to the fork center,
    /// a Bezier onto the branch, then straight along the branch. Because it is local to the chunk, a car on it
    /// stays glued to the road while WorldTurnExecutor rotates the world.
    /// Distance 0 = fork center, negative = approach.
    /// </summary>
    public readonly struct ForkTrafficPath
    {
        private readonly TurnBezierCurve curve;
        private readonly Vector3 entry;
        private readonly Vector3 exit;
        private readonly Vector3 branchDirection;
        private readonly float branchYaw;

        public ForkTrafficPath(Vector3 centerLocal, Vector3 branchExitLocal, float laneX, float exitDistance, float curveHandle)
            : this(centerLocal, branchExitLocal, laneX, laneX, exitDistance, curveHandle)
        {
        }

        public ForkTrafficPath(Vector3 centerLocal, Vector3 branchExitLocal, float entryLaneX, float exitLaneX, float exitDistance, float curveHandle)
        {
            Vector3 direction = branchExitLocal - centerLocal;
            direction.y = 0f;
            branchDirection = direction.normalized;
            branchYaw = Mathf.Atan2(branchDirection.x, branchDirection.z) * Mathf.Rad2Deg;

            var branchRight = new Vector3(branchDirection.z, 0f, -branchDirection.x);
            entry = new Vector3(entryLaneX, 0f, centerLocal.z);
            exit = new Vector3(centerLocal.x, 0f, centerLocal.z) + branchDirection * exitDistance + branchRight * exitLaneX;
            curve = new TurnBezierCurve(
                entry,
                entry + Vector3.forward * curveHandle,
                exit - branchDirection * curveHandle,
                exit);
        }

        public void Evaluate(float distance, out Vector3 position, out float yaw)
        {
            if (distance <= 0f)
            {
                position = entry + Vector3.forward * distance;
                yaw = 0f;
                return;
            }

            if (distance >= curve.ArcLength)
            {
                position = exit + branchDirection * (distance - curve.ArcLength);
                yaw = branchYaw;
                return;
            }

            float t = distance / curve.ArcLength;
            Vector3 tangent = curve.EvaluateTangent(t);
            position = curve.EvaluatePosition(t);
            yaw = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Distance on this path that is closest to a point, searched within range of a previous result.
        /// Tells where the turning player is, measured the same way as the cars.
        /// </summary>
        public float ClosestDistance(Vector3 localPoint, float around, float range)
        {
            float low = around - range, high = around + range;
            for (int i = 0; i < 24; i++)
            {
                float third = (high - low) / 3f;
                if (SqrDistance(localPoint, low + third) < SqrDistance(localPoint, high - third)) high -= third;
                else low += third;
            }
            return (low + high) * 0.5f;
        }

        private float SqrDistance(Vector3 localPoint, float distance)
        {
            Evaluate(distance, out Vector3 position, out _);
            float x = position.x - localPoint.x, z = position.z - localPoint.z;
            return x * x + z * z;
        }
    }
}
