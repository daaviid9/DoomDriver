using NUnit.Framework;
using DoomDriver.Phone;

/// <summary>
/// EditMode tests for ReelClipSelector (Window > General > Test Runner > EditMode).
/// </summary>
public class ReelClipSelectorTests
{
    [Test]
    public void PickNextIndex_EmptyClips_ReturnsMinusOne()
    {
        var selector = new ReelClipSelector();

        Assert.AreEqual(-1, selector.PickNextIndex(0, true));
        Assert.AreEqual(-1, selector.LastClipIndex);
    }

    [Test]
    public void PickNextIndex_SingleClip_AlwaysReturnsZero()
    {
        var selector = new ReelClipSelector();

        Assert.AreEqual(0, selector.PickNextIndex(1, true));
        Assert.AreEqual(0, selector.PickNextIndex(1, false));
    }

    [Test]
    public void PickNextIndex_Sequential_WrapsCleanly()
    {
        var selector = new ReelClipSelector();

        Assert.AreEqual(0, selector.PickNextIndex(3, false));
        Assert.AreEqual(1, selector.PickNextIndex(3, false));
        Assert.AreEqual(2, selector.PickNextIndex(3, false));
        Assert.AreEqual(0, selector.PickNextIndex(3, false));
    }

    [Test]
    public void PickNextIndex_Random_NeverRepeatsImmediatePreviousClip()
    {
        var selector = new ReelClipSelector();
        // Provider returns 0 every time; after first pick (0), fallback should avoid repeating 0.
        int first = selector.PickNextIndex(3, true, _ => 0);
        int second = selector.PickNextIndex(3, true, _ => 0);

        Assert.AreEqual(0, first);
        Assert.AreNotEqual(first, second);
    }
}
