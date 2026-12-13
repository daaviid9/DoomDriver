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
        Assert.IsTrue(NearMissRules.IsThreat(bumperGap: 10f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
    }

    [Test]
    public void IsThreat_OverlappingObstacleBeyondReactionWindow_ReturnsFalse()
    {
        // 12 m/s * 1.2 s = 14.4 m window.
        Assert.IsFalse(NearMissRules.IsThreat(bumperGap: 20f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
    }

    [Test]
    public void IsThreat_ObstacleInOtherLane_ReturnsFalse()
    {
        Assert.IsFalse(NearMissRules.IsThreat(bumperGap: 10f, forwardSpeed: 12f, ThreatWindow, lateralGap: 0.1f));
    }

    [Test]
    public void IsThreat_ObstacleBehindOrStopped_ReturnsFalse()
    {
        Assert.IsFalse(NearMissRules.IsThreat(bumperGap: -1f, forwardSpeed: 12f, ThreatWindow, lateralGap: -0.5f));
        Assert.IsFalse(NearMissRules.IsThreat(bumperGap: 5f, forwardSpeed: 0f, ThreatWindow, lateralGap: -0.5f));
    }

    [Test]
    public void BumperGap_IsObstacleRearMinusPlayerFront()
    {
        Assert.AreEqual(3f, NearMissRules.BumperGap(playerFrontZ: 2f, obstacleRearZ: 5f), 0.0001f);
        Assert.AreEqual(-1f, NearMissRules.BumperGap(playerFrontZ: 2f, obstacleRearZ: 1f), 0.0001f);
    }

    [Test]
    public void ContactFraction_InterpolatesWhereBumperGapCrossedZero()
    {
        Assert.AreEqual(0.25f, NearMissRules.ContactFraction(previousBumperGap: 0.1f, bumperGap: -0.3f), 0.0001f);
        Assert.AreEqual(0f, NearMissRules.ContactFraction(previousBumperGap: -0.2f, bumperGap: -0.5f), 0.0001f);
        Assert.AreEqual(1f, NearMissRules.ContactFraction(previousBumperGap: 0.4f, bumperGap: 0f), 0.0001f);
    }

    [Test]
    public void Interpolate_BlendsPreviousAndCurrentFrame()
    {
        Assert.AreEqual(0.35f, NearMissRules.Interpolate(0.2f, 0.8f, 0.25f), 0.0001f);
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
