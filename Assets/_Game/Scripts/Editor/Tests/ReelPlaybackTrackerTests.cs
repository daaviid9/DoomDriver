using NUnit.Framework;
using DoomDriver.Phone;

/// <summary>
/// EditMode tests for ReelPlaybackTracker (Window > General > Test Runner > EditMode).
/// </summary>
public class ReelPlaybackTrackerTests
{
    [Test]
    public void BeginOrResume_WhenNoActiveClip_StartsFreshAndRequestsNewClip()
    {
        var tracker = new ReelPlaybackTracker(5f);

        bool needsNewClip = tracker.BeginOrResume();

        Assert.IsTrue(needsNewClip);
        Assert.IsTrue(tracker.HasActiveClip);
        Assert.AreEqual(0f, tracker.ElapsedTime, 0.0001f);
        Assert.AreEqual(0f, tracker.NormalizedProgress, 0.0001f);
    }

    [Test]
    public void PauseAndResume_PreservesElapsedProgressAndDoesNotRequestNewClip()
    {
        var tracker = new ReelPlaybackTracker(5f);
        tracker.BeginOrResume();
        tracker.Tick(2.5f, out _);

        tracker.Pause();
        bool needsNewClipOnResume = tracker.BeginOrResume();

        Assert.IsFalse(needsNewClipOnResume);
        Assert.AreEqual(2.5f, tracker.ElapsedTime, 0.0001f);
        Assert.AreEqual(0.5f, tracker.NormalizedProgress, 0.0001f);
    }

    [Test]
    public void Tick_CompletingWithoutPause_ReportsWithoutInterruptionTrue()
    {
        var tracker = new ReelPlaybackTracker(4f);
        tracker.BeginOrResume();

        Assert.IsFalse(tracker.Tick(2f, out _));
        Assert.IsTrue(tracker.Tick(2f, out bool withoutInterruption));
        Assert.IsTrue(withoutInterruption);
        Assert.AreEqual(1f, tracker.NormalizedProgress, 0.0001f);
    }

    [Test]
    public void Tick_CompletingAfterPause_ReportsWithoutInterruptionFalse()
    {
        var tracker = new ReelPlaybackTracker(4f);
        tracker.BeginOrResume();
        tracker.Tick(1.5f, out _);
        tracker.Pause();
        tracker.BeginOrResume();

        bool completed = tracker.Tick(2.5f, out bool withoutInterruption);

        Assert.IsTrue(completed);
        Assert.IsFalse(withoutInterruption);
    }

    [Test]
    public void Tick_CalledAfterCompletionBeforeSwipeEnds_DoesNotFireTwice()
    {
        var tracker = new ReelPlaybackTracker(3f);
        tracker.BeginOrResume();

        Assert.IsTrue(tracker.Tick(3.2f, out _));
        Assert.IsFalse(tracker.Tick(0.5f, out _));
    }

    [Test]
    public void BeginNextReel_WhileActive_ClearsInterruptionForNextStreakReel()
    {
        var tracker = new ReelPlaybackTracker(3f);
        tracker.BeginOrResume();
        tracker.Tick(1f, out _);
        tracker.Pause();
        tracker.BeginOrResume();
        tracker.Tick(2f, out bool firstWithoutInterruption);
        Assert.IsFalse(firstWithoutInterruption);

        tracker.BeginNextReel();
        bool secondCompleted = tracker.Tick(3f, out bool secondWithoutInterruption);

        Assert.IsTrue(secondCompleted);
        Assert.IsTrue(secondWithoutInterruption);
    }

    [Test]
    public void BeginNextReel_WhenLoweredBetweenReels_DoesNotPoisonNextUninterruptedWatch()
    {
        var tracker = new ReelPlaybackTracker(3f);
        tracker.BeginOrResume();
        tracker.Tick(3f, out bool firstWithoutInterruption);
        Assert.IsTrue(firstWithoutInterruption);

        // Player lowers phone during swipe, then raises it again and watches full next reel
        tracker.BeginNextReel();
        tracker.Pause();
        bool needsNewClip = tracker.BeginOrResume();
        bool secondCompleted = tracker.Tick(3f, out bool secondWithoutInterruption);

        Assert.IsFalse(needsNewClip);
        Assert.IsTrue(secondCompleted);
        Assert.IsTrue(secondWithoutInterruption);
    }

    [Test]
    public void PauseWithinGraceThreshold_ResetsToZeroWithoutInterruptingNextWatch()
    {
        var tracker = new ReelPlaybackTracker(5f, interruptionGraceThreshold: 0.4f);
        tracker.BeginOrResume();
        tracker.Tick(0.25f, out _);

        tracker.Pause();
        bool needsNewClip = tracker.BeginOrResume();
        bool completed = tracker.Tick(5f, out bool withoutInterruption);

        Assert.IsFalse(needsNewClip);
        Assert.IsFalse(tracker.WasInterrupted);
        Assert.IsTrue(completed);
        Assert.IsTrue(withoutInterruption);
    }

    [Test]
    public void PausePastGraceThreshold_PreservesProgressAndMarksInterrupted()
    {
        var tracker = new ReelPlaybackTracker(5f, interruptionGraceThreshold: 0.4f);
        tracker.BeginOrResume();
        tracker.Tick(1.5f, out _);

        tracker.Pause();

        Assert.AreEqual(1.5f, tracker.ElapsedTime, 0.0001f);
        Assert.IsTrue(tracker.WasInterrupted);
    }

    [Test]
    public void ResetSession_ClearsProgressAndRequestsFreshClipNextTime()
    {
        var tracker = new ReelPlaybackTracker(5f);
        tracker.BeginOrResume();
        tracker.Tick(3f, out _);

        tracker.ResetSession();

        Assert.IsFalse(tracker.HasActiveClip);
        Assert.AreEqual(0f, tracker.ElapsedTime, 0.0001f);
        Assert.AreEqual(0f, tracker.NormalizedProgress, 0.0001f);
        Assert.IsTrue(tracker.BeginOrResume());
    }
}
