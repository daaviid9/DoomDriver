using System;
using NUnit.Framework;
using DoomDriver.NearMiss;

/// <summary>
/// EditMode tests for near-miss detection: path overlap, late escape timing and bumper contact,
/// including frame-by-frame simulated approaches (Window > General > Test Runner > EditMode).
/// </summary>
public class NearMissRulesTests
{
    private const float ThreatWindow = 1.2f;
    private const float MinOverlap = 0.2f;
    private const float CloseSeconds = 0.5f;
    private const float RazorSeconds = 0.25f;
    private const float MinSpeed = 10f;
    private const float Cruise = 12f;
    private const float StartBumperGap = 20f;
    private const float SwerveSpeed = 4f; // m/s sideways while dodging
    private const float StartOverlap = 1f; // m of overlap while on the path

    private static readonly NearMissDetectionSettings Settings =
        new NearMissDetectionSettings(ThreatWindow, MinOverlap, CloseSeconds, RazorSeconds, MinSpeed);

    private static float ContactTime(float speed) => StartBumperGap / speed;

    /// <summary>Feeds per-frame samples of an obstacle approaching at the given speed until bumper contact.</summary>
    private static NearMissEvaluation Simulate(float speed, Func<float, float> lateralGapAt, float dt = 1f / 60f)
    {
        var approach = new NearMissApproach();
        for (float time = 0f; time < 10f; time += dt)
        {
            float bumperGap = StartBumperGap - speed * time;
            NearMissEvaluation result = approach.Sample(Settings, time, bumperGap, lateralGapAt(time), speed);
            if (result.IsResolved) return result;
        }
        throw new InvalidOperationException("Approach never resolved.");
    }

    /// <summary>On the path with 1 m overlap, then a straight swerve starting at swerveStart.</summary>
    private static Func<float, float> SwerveAt(float swerveStart)
    {
        return t => t < swerveStart ? -StartOverlap : -StartOverlap + SwerveSpeed * (t - swerveStart);
    }

    // Clearing 1 m of overlap at 4 m/s sideways takes 0.25 s.
    private static float SwerveStartForEscapeBefore(float secondsBeforeContact, float speed = Cruise)
    {
        return ContactTime(speed) - secondsBeforeContact - StartOverlap / SwerveSpeed;
    }

    [Test]
    public void LateralGap_SameLaneOverlaps_AdjacentLaneClears()
    {
        Assert.AreEqual(-1.8f, NearMissRules.LateralGap(0f, 0.9f, 0f, 0.9f), 0.0001f);
        Assert.AreEqual(1.2f, NearMissRules.LateralGap(0f, 0.9f, 3f, 0.9f), 0.0001f);
    }

    [Test]
    public void BumperGap_IsObstacleRearMinusPlayerFront()
    {
        Assert.AreEqual(3f, NearMissRules.BumperGap(playerFrontZ: 2f, obstacleRearZ: 5f), 0.0001f);
        Assert.AreEqual(-1f, NearMissRules.BumperGap(playerFrontZ: 2f, obstacleRearZ: 1f), 0.0001f);
    }

    [Test]
    public void IsOnPath_RequiresMinimumOverlapInsideReactionWindow()
    {
        Assert.IsTrue(NearMissRules.IsOnPath(Settings, bumperGap: 10f, closingSpeed: Cruise, lateralGap: -0.5f));
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: 10f, closingSpeed: Cruise, lateralGap: -0.1f), "graze below min overlap");
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: 10f, closingSpeed: Cruise, lateralGap: 0.3f), "other lane");
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: 20f, closingSpeed: Cruise, lateralGap: -0.5f), "beyond 1.2 s window");
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: -1f, closingSpeed: Cruise, lateralGap: -0.5f), "already alongside");
    }

    [Test]
    public void ZeroCrossingFraction_InterpolatesBetweenSamples()
    {
        Assert.AreEqual(0.25f, NearMissRules.ZeroCrossingFraction(0.1f, -0.3f), 0.0001f);
        Assert.AreEqual(0.5f, NearMissRules.ZeroCrossingFraction(-0.2f, 0.2f), 0.0001f);
        Assert.AreEqual(1f, NearMissRules.ZeroCrossingFraction(0.4f, 0.4f), 0.0001f);
    }

    [Test]
    public void LateEscape_WithinRazorTime_IsRazor()
    {
        NearMissEvaluation result = Simulate(Cruise, SwerveAt(SwerveStartForEscapeBefore(0.2f)));

        Assert.AreEqual(NearMissVerdict.Counted, result.Verdict);
        Assert.AreEqual(NearMissTier.Razor, result.Tier);
        Assert.AreEqual(0.2f, result.EscapeSecondsBeforeContact, 0.01f);
    }

    [Test]
    public void Escape_WithinCloseTime_IsClose()
    {
        NearMissEvaluation result = Simulate(Cruise, SwerveAt(SwerveStartForEscapeBefore(0.4f)));

        Assert.AreEqual(NearMissTier.Close, result.Tier);
        Assert.AreEqual(0.4f, result.EscapeSecondsBeforeContact, 0.01f);
    }

    [Test]
    public void EarlyEscape_IsNotANearMiss()
    {
        NearMissEvaluation result = Simulate(Cruise, SwerveAt(SwerveStartForEscapeBefore(0.8f)));

        Assert.AreEqual(NearMissVerdict.EscapedTooEarly, result.Verdict);
        Assert.AreEqual(NearMissTier.None, result.Tier);
    }

    [Test]
    public void StillOverlappingAtContact_IsACollision()
    {
        NearMissEvaluation result = Simulate(Cruise, SwerveAt(ContactTime(Cruise) - 0.1f));

        Assert.AreEqual(NearMissVerdict.Collision, result.Verdict);
        Assert.AreEqual(NearMissTier.None, result.Tier);
    }

    [Test]
    public void GrazeBelowMinimumOverlap_IsNeverOnPath()
    {
        NearMissEvaluation result = Simulate(Cruise, t => t < ContactTime(Cruise) - 0.3f ? -0.1f : 0.2f);

        Assert.AreEqual(NearMissVerdict.NeverOnPath, result.Verdict);
    }

    [Test]
    public void ObstacleInOtherLane_IsNeverOnPath()
    {
        NearMissEvaluation result = Simulate(Cruise, t => 0.4f);

        Assert.AreEqual(NearMissVerdict.NeverOnPath, result.Verdict);
    }

    [Test]
    public void LateEscapeBelowMinimumSpeed_IsTooSlow()
    {
        NearMissEvaluation result = Simulate(8f, SwerveAt(SwerveStartForEscapeBefore(0.2f, 8f)));

        Assert.AreEqual(NearMissVerdict.TooSlow, result.Verdict);
    }

    [Test]
    public void ReEnteringThePath_UsesTheLastEscape()
    {
        float contact = ContactTime(Cruise);
        // Out of the path early, back onto it, then out again 0.3 s before contact.
        Func<float, float> weave = t =>
            t < contact - 1.0f ? -StartOverlap :
            t < contact - 0.8f ? 0.3f :
            t < contact - 0.3f ? -StartOverlap :
            0.3f;

        NearMissEvaluation result = Simulate(Cruise, weave);

        Assert.AreEqual(NearMissTier.Close, result.Tier);
        Assert.AreEqual(0.3f, result.EscapeSecondsBeforeContact, 0.02f);
    }

    [Test]
    public void Result_IsFrameRateIndependent()
    {
        Func<float, float> swerve = SwerveAt(SwerveStartForEscapeBefore(0.3f));

        Assert.AreEqual(0.3f, Simulate(Cruise, swerve, 1f / 30f).EscapeSecondsBeforeContact, 0.01f);
        Assert.AreEqual(0.3f, Simulate(Cruise, swerve, 1f / 144f).EscapeSecondsBeforeContact, 0.01f);
    }

    [Test]
    public void Result_IsSpeedIndependentInTime()
    {
        NearMissEvaluation slow = Simulate(Cruise, SwerveAt(SwerveStartForEscapeBefore(0.3f, Cruise)));
        NearMissEvaluation fast = Simulate(28f, SwerveAt(SwerveStartForEscapeBefore(0.3f, 28f)));

        Assert.AreEqual(NearMissTier.Close, slow.Tier);
        Assert.AreEqual(NearMissTier.Close, fast.Tier);
        Assert.AreEqual(slow.EscapeSecondsBeforeContact, fast.EscapeSecondsBeforeContact, 0.01f);
    }

    [Test]
    public void MovingCar_ThreatWindowUsesClosingSpeed()
    {
        // 12 m behind a 7 m/s car: at 12 m/s contact is 2.4 s away, at 20 m/s it is under a second.
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: 12f, closingSpeed: 12f - 7f, lateralGap: -1f));
        Assert.IsTrue(NearMissRules.IsOnPath(Settings, bumperGap: 12f, closingSpeed: 20f - 7f, lateralGap: -1f));
        Assert.IsFalse(NearMissRules.IsOnPath(Settings, bumperGap: 3f, closingSpeed: 0f, lateralGap: -1f), "not catching up");
    }

    [Test]
    public void MovingCar_PlayerSteersAroundIt_Counts()
    {
        NearMissEvaluation result = SimulateMovingCar(playerMoves: true);
        Assert.AreEqual(NearMissVerdict.Counted, result.Verdict);
        Assert.AreEqual(NearMissTier.Close, result.Tier);
    }

    [Test]
    public void MovingCar_ThatMergesAwayByItself_DoesNotCount()
    {
        Assert.AreEqual(NearMissVerdict.ObstacleYielded, SimulateMovingCar(playerMoves: false).Verdict);
    }

    /// <summary>Catching a 7 m/s car at 20 m/s; the 1 m overlap opens 0.3 s before contact.</summary>
    private static NearMissEvaluation SimulateMovingCar(bool playerMoves)
    {
        const float speed = 20f, closing = 13f, dt = 1f / 60f;
        Func<float, float> gap = SwerveAt(SwerveStartForEscapeBefore(0.3f, closing));
        var approach = new NearMissApproach();
        for (float time = 0f; time < 10f; time += dt)
        {
            float lateralGap = gap(time);
            float playerX = playerMoves ? lateralGap : 0f;
            NearMissEvaluation result = approach.Sample(Settings, time, StartBumperGap - closing * time, lateralGap, speed, closing, playerX);
            if (result.IsResolved) return result;
        }
        throw new InvalidOperationException("Approach never resolved.");
    }

    [Test]
    public void DetectionSettings_RazorLongerThanClose_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NearMissDetectionSettings(ThreatWindow, MinOverlap, closeEscapeSeconds: 0.3f, razorEscapeSeconds: 0.5f, MinSpeed));
    }
}
