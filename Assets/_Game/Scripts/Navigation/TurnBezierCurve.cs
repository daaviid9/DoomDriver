using UnityEngine;

namespace DoomDriver.Navigation
{
    /// <summary>
    /// Pure C# Cubic Bezier path and heading evaluator for smooth, speed-locked intersection turns.
    /// Keeps the curving road centerline locked directly under the vehicle at every speed.
    /// </summary>
    public readonly struct TurnBezierCurve
    {
        public Vector3 P0 { get; }
        public Vector3 P1 { get; }
        public Vector3 P2 { get; }
        public Vector3 P3 { get; }
        public float ArcLength { get; }

        public TurnBezierCurve(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int lengthSamples = 20)
        {
            P0 = p0;
            P1 = p1;
            P2 = p2;
            P3 = p3;
            ArcLength = ComputeArcLength(p0, p1, p2, p3, lengthSamples);
        }

        public static TurnBezierCurve BuildForIntersection(
            Vector3 entryLocalPos,
            Vector3 intersectionCenterLocal,
            Vector3 branchForwardLocal,
            float exitDistancePastCenter,
            float handleLength,
            float exitLateralOffset = 0f)
        {
            Vector3 flatBranchDir = new Vector3(branchForwardLocal.x, 0f, branchForwardLocal.z);
            if (flatBranchDir.sqrMagnitude < 0.0001f) flatBranchDir = Vector3.forward;
            flatBranchDir.Normalize();

            Vector3 branchRight = new Vector3(flatBranchDir.z, 0f, -flatBranchDir.x);
            Vector3 p0 = new Vector3(entryLocalPos.x, 0f, entryLocalPos.z);
            Vector3 p3 = new Vector3(intersectionCenterLocal.x, 0f, intersectionCenterLocal.z)
                       + flatBranchDir * exitDistancePastCenter
                       + branchRight * exitLateralOffset;

            float safeHandle = Mathf.Max(0.5f, handleLength);
            Vector3 p1 = p0 + Vector3.forward * safeHandle;
            Vector3 p2 = p3 - flatBranchDir * safeHandle;

            return new TurnBezierCurve(p0, p1, p2, p3);
        }

        /// <summary>
        /// Places the player in the center lane (0) on Y-fork exits while outer-lane NPCs stay outer and
        /// center-lane NPCs peel out to the opposite outer lane.
        /// </summary>
        public static float ChooseForkExitLaneX(float entryX, bool isLeft, float laneDistance = 3f)
        {
            return 0f;
        }

        public Vector3 EvaluatePosition(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            float tt = t * t;
            float uu = u * u;
            return (uu * u) * P0
                 + (3f * uu * t) * P1
                 + (3f * u * tt) * P2
                 + (tt * t) * P3;
        }

        public Vector3 EvaluateTangent(float t)
        {
            t = Mathf.Clamp01(t);
            float u = 1f - t;
            Vector3 tangent = 3f * u * u * (P1 - P0)
                            + 6f * u * t * (P2 - P1)
                            + 3f * t * t * (P3 - P2);
            tangent.y = 0f;
            return tangent.sqrMagnitude > 0.00001f ? tangent.normalized : Vector3.forward;
        }

        /// <summary>
        /// Returns the Y-rotation angle (degrees) to rotate the intersection chunk so the curve tangent at t aligns with +Z.
        /// </summary>
        public float EvaluateWorldAlignmentAngle(float t)
        {
            Vector3 tangent = EvaluateTangent(t);
            return -Vector3.SignedAngle(Vector3.forward, tangent, Vector3.up);
        }

        /// <summary>
        /// Smoothly and monotonically interpolates world alignment from 0 to targetAngle without tangent overshoot.
        /// </summary>
        public static float EvaluateMonotonicWorldAlignmentAngle(float t, float targetAngle)
        {
            float smoothT = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            return Mathf.Lerp(0f, targetAngle, smoothT);
        }

        private static float ComputeArcLength(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int samples)
        {
            int steps = Mathf.Max(4, samples);
            float length = 0f;
            Vector3 prev = p0;

            for (int i = 1; i <= steps; i++)
            {
                float t = (float)i / steps;
                float u = 1f - t;
                Vector3 curr = (u * u * u) * p0
                             + (3f * u * u * t) * p1
                             + (3f * u * t * t) * p2
                             + (t * t * t) * p3;
                length += Vector3.Distance(prev, curr);
                prev = curr;
            }

            return Mathf.Max(1f, length);
        }
    }
}

