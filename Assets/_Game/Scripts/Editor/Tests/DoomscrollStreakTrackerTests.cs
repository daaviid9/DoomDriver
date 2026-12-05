using NUnit.Framework;
using DoomDriver.Phone;

/// <summary>
/// EditMode tests for DoomscrollStreakTracker (Window > General > Test Runner > EditMode).
/// </summary>
public class DoomscrollStreakTrackerTests
{
    [Test]
    public void InitialState_HasZeroStreakAndBaseMultiplier()
    {
        var tracker = new DoomscrollStreakTracker();

        Assert.AreEqual(0, tracker.CurrentStreakCount);
        Assert.AreEqual(1.0f, tracker.CurrentMultiplier, 0.0001f);
    }

    [Test]
    public void ConsecutiveUninterruptedReels_EscalateAndClampAtMaxTier()
    {
        var tracker = new DoomscrollStreakTracker();

        Assert.AreEqual(1.25f, tracker.RegisterReelCompleted(withoutInterruption: true), 0.0001f);
        Assert.AreEqual(1, tracker.CurrentStreakCount);

        Assert.AreEqual(1.5f, tracker.RegisterReelCompleted(withoutInterruption: true), 0.0001f);
        Assert.AreEqual(2, tracker.CurrentStreakCount);

        Assert.AreEqual(2.0f, tracker.RegisterReelCompleted(withoutInterruption: true), 0.0001f);
        Assert.AreEqual(3, tracker.CurrentStreakCount);

        Assert.AreEqual(2.0f, tracker.RegisterReelCompleted(withoutInterruption: true), 0.0001f);
        Assert.AreEqual(4, tracker.CurrentStreakCount);
    }

    [Test]
    public void InterruptedReel_ResetsStreakToBaseMultiplier()
    {
        var tracker = new DoomscrollStreakTracker();
        tracker.RegisterReelCompleted(true);
        tracker.RegisterReelCompleted(true);

        float multiplier = tracker.RegisterReelCompleted(withoutInterruption: false);

        Assert.AreEqual(0, tracker.CurrentStreakCount);
        Assert.AreEqual(1.0f, multiplier, 0.0001f);
    }

    [Test]
    public void Reset_ClearsActiveStreakAndReportsChange()
    {
        var tracker = new DoomscrollStreakTracker();
        Assert.IsFalse(tracker.Reset());

        tracker.RegisterReelCompleted(true);
        Assert.IsTrue(tracker.Reset());
        Assert.AreEqual(0, tracker.CurrentStreakCount);
        Assert.AreEqual(1.0f, tracker.CurrentMultiplier, 0.0001f);
        Assert.IsFalse(tracker.Reset());
    }

    [Test]
    public void CustomMultipliers_AreRespected()
    {
        var tracker = new DoomscrollStreakTracker(new[] { 1.0f, 1.5f, 3.0f });

        Assert.AreEqual(1.5f, tracker.RegisterReelCompleted(true), 0.0001f);
        Assert.AreEqual(3.0f, tracker.RegisterReelCompleted(true), 0.0001f);
        Assert.AreEqual(3.0f, tracker.RegisterReelCompleted(true), 0.0001f);
    }
}
