using DoomDriver.Navigation;
using NUnit.Framework;
using UnityEngine;

namespace DoomDriver.Tests
{
    public class TurnBezierCurveTests
    {
        [Test]
        public void YForkLeft_MatchesEntryAndExitPositionsAndAngles()
        {
            var entry = new Vector3(-2.5f, 0f, 18.37f);
            var center = new Vector3(0f, 0f, 18.37f);
            var branchDir = new Vector3(-27.086f, 0f, 27.086f).normalized;

            TurnBezierCurve curve = TurnBezierCurve.BuildForIntersection(entry, center, branchDir, exitDistancePastCenter: 22f, handleLength: 7.5f);

            Assert.That(Vector3.Distance(entry, curve.EvaluatePosition(0f)), Is.LessThan(0.001f));
            Assert.That(curve.EvaluateWorldAlignmentAngle(0f), Is.EqualTo(0f).Within(0.01f));

            Vector3 expectedEnd = center + branchDir * 22f;
            Assert.That(Vector3.Distance(expectedEnd, curve.EvaluatePosition(1f)), Is.LessThan(0.001f));
            Assert.That(curve.EvaluateWorldAlignmentAngle(1f), Is.EqualTo(45f).Within(0.01f));
        }

        [Test]
        public void YForkRight_ReachesMinus45DegreesSmoothly()
        {
            var entry = new Vector3(2.5f, 0f, 18.37f);
            var center = new Vector3(0f, 0f, 18.37f);
            var branchDir = new Vector3(27.086f, 0f, 27.086f).normalized;

            TurnBezierCurve curve = TurnBezierCurve.BuildForIntersection(entry, center, branchDir, exitDistancePastCenter: 22f, handleLength: 7.5f);

            Assert.That(curve.EvaluateWorldAlignmentAngle(0f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(curve.EvaluateWorldAlignmentAngle(1f), Is.EqualTo(-45f).Within(0.01f));

            float prevAngle = 0f;
            for (int i = 1; i <= 10; i++)
            {
                float angle = curve.EvaluateWorldAlignmentAngle(i / 10f);
                Assert.LessOrEqual(angle, prevAngle + 0.01f);
                prevAngle = angle;
            }
        }

        [Test]
        public void Sharp90Left_ReachesPlus90Degrees()
        {
            var entry = new Vector3(-1f, 0f, 19f);
            var center = new Vector3(0f, 0f, 19f);
            var branchDir = Vector3.left;

            TurnBezierCurve curve = TurnBezierCurve.BuildForIntersection(entry, center, branchDir, exitDistancePastCenter: 18f, handleLength: 3.5f);

            Assert.That(curve.EvaluateWorldAlignmentAngle(0f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(curve.EvaluateWorldAlignmentAngle(1f), Is.EqualTo(90f).Within(0.01f));
            Assert.Greater(curve.ArcLength, 18f);
        }

        [Test]
        public void MonotonicWorldAlignmentAngle_NeverOvershootsTargetAngle()
        {
            float prev = 0f;
            for (int i = 1; i <= 20; i++)
            {
                float angle = TurnBezierCurve.EvaluateMonotonicWorldAlignmentAngle(i / 20f, 45f);
                Assert.GreaterOrEqual(angle, prev);
                Assert.LessOrEqual(angle, 45f);
                prev = angle;
            }
            Assert.That(prev, Is.EqualTo(45f).Within(0.001f));
        }

        [Test]
        public void BuildForIntersection_WithExitLateralOffset_OffsetsExitIntoSameLane()
        {
            var entry = new Vector3(-3f, 0f, 18.37f);
            var center = new Vector3(0f, 0f, 18.37f);
            var branchDir = new Vector3(-27.086f, 0f, 27.086f).normalized;
            var branchRight = new Vector3(branchDir.z, 0f, -branchDir.x);

            TurnBezierCurve curve = TurnBezierCurve.BuildForIntersection(
                entry, center, branchDir, exitDistancePastCenter: 26f, handleLength: 2.5f, exitLateralOffset: -3f);

            Vector3 expectedEnd = center + branchDir * 26f + branchRight * -3f;
            Assert.That(Vector3.Distance(expectedEnd, curve.EvaluatePosition(1f)), Is.LessThan(0.001f));
            Assert.That(curve.EvaluateWorldAlignmentAngle(1f), Is.EqualTo(45f).Within(0.01f));
        }

        [Test]
        public void ChooseForkExitLaneX_AlwaysPlacesPlayerInCenterLane()
        {
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(-3f, isLeft: true));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(-1.6f, isLeft: true));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(0f, isLeft: true));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(3f, isLeft: true));

            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(3f, isLeft: false));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(1.8f, isLeft: false));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(0f, isLeft: false));
            Assert.AreEqual(0f, TurnBezierCurve.ChooseForkExitLaneX(-3f, isLeft: false));
        }
    }
}

