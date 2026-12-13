using NUnit.Framework;
using DoomDriver.NearMiss;

/// <summary>
/// EditMode tests for the pure near-miss geometry rules (Window > General > Test Runner > EditMode).
/// </summary>
public class NearMissRulesTests
{
    private const float PlayerHalfWidth = 0.9f;
    private const float CarHalfWidth = 0.9f;
    private const float ThreatWindow = 1.2f;
    private const float LateDodge = 0.7f;
    private const float MinSpeed = 10f;
    private const float CloseGap = 0.6f;
    private const float RazorGap = 0.25f;

    [Test]
    public void LateralGap_SameLane_IsNegativeOverlap()
    {
        float gap = NearMissRules.LateralGap(0f, PlayerHalfWidth, 0f, CarHalfWidth);

        Assert.AreEqual(-1.8f, gap, 0.0001f);
    }

    [Test]
    public void LateralGap_AdjacentLaneCenters_IsComfortableClearance()
    {
        float gap = NearMissRules.LateralGap(0f, PlayerHalfWidth, 3f, CarHalfWidth);

        Assert.AreEqual(1.2f, gap, 0.0001f);
    }

    [Test]
    public void IsThreat_OverlappingObstacleInsideReactionWindow_ReturnsTrue()
    {
        Assert.IsTrue(NearMissRules.IsThreat(distanceAhead: 10f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
    }

    [Test]
    public void IsThreat_OverlappingObstacleBeyondReactionWindow_ReturnsFalse()
    {
        // 12 m/s * 1.2 s = 14.4 m window.
        Assert.IsFalse(NearMissRules.IsThreat(distanceAhead: 20f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
    }

    [Test]
    public void IsThreat_ObstacleInOtherLane_ReturnsFalse()
    {
        Assert.IsFalse(NearMissRules.IsThreat(distanceAhead: 10f, forwardSpeed: 12f, ThreatWindow, lateralGap: 0.1f));
    }

    [Test]
    public void IsThreat_ObstacleBehindOrStopped_ReturnsFalse()
    {
        Assert.IsFalse(NearMissRules.IsThreat(distanceAhead: -1f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
        Assert.IsFalse(NearMissRules.IsThreat(distanceAhead: 5f, forwardSpeed: 0f, ThreatWindow, lateralGap: -0.5f));
    }

    private static readonly NearMissDetectionSettings Settings =
        new NearMissDetectionSettings(ThreatWindow, LateDodge, CloseGap, RazorGap, MinSpeed);

    [Test]
    public void EvaluatePass_ThreatDodgedLateWithTightGap_ReturnsClose()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 0.3f, lateralGap: 0.5f, forwardSpeed: 20f);

        Assert.AreEqual(NearMissTier.Close, tier);
    }

    [Test]
    public void EvaluatePass_ThreatDodgedLateWithRazorGap_ReturnsRazor()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 0.3f, lateralGap: 0.2f, forwardSpeed: 20f);

        Assert.AreEqual(NearMissTier.Razor, tier);
    }

    [Test]
    public void EvaluatePass_EarlyLaneChange_IsNotANearMissEvenWithTightGap()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 1.0f, lateralGap: 0.2f, forwardSpeed: 20f);

        Assert.AreEqual(NearMissTier.None, tier);
    }

    [Test]
    public void EvaluatePass_ThreatDodgedWithWideMargin_IsNotANearMiss()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 0.3f, lateralGap: 1.2f, forwardSpeed: 20f);

        Assert.AreEqual(NearMissTier.None, tier);
    }

    [Test]
    public void EvaluatePass_BelowMinimumSpeed_IsNotANearMiss()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 0.3f, lateralGap: 0.1f, forwardSpeed: 6f);

        Assert.AreEqual(NearMissTier.None, tier);
    }

    [Test]
    public void EvaluatePass_StillOverlapping_IsACollisionNotANearMiss()
    {
        var tier = NearMissRules.EvaluatePass(Settings, secondsSinceLastThreat: 0f, lateralGap: -0.1f, forwardSpeed: 20f);

        Assert.AreEqual(NearMissTier.None, tier);
    }

    [Test]
    public void DetectionSettings_RazorWiderThanClose_Throws()
    {
        Assert.Throws<System.ArgumentOutOfRangeException>(() =>
            new NearMissDetectionSettings(ThreatWindow, LateDodge, closeGap: 0.3f, razorGap: 0.5f, MinSpeed));
    }
}
