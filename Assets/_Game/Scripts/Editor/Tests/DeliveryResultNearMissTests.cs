using System;
using NUnit.Framework;

/// <summary>
/// EditMode tests for the near-miss bonus line of DeliveryResult.
/// </summary>
public class DeliveryResultNearMissTests
{
    [Test]
    public void NetEarnings_IncludesNearMissBonus()
    {
        var result = new DeliveryResult(15m, 5m, 2m, 1m, nearMissBonus: 1.63m, nearMissCount: 3);

        Assert.AreEqual(18.63m, result.NetEarnings);
        Assert.AreEqual(3, result.NearMissCount);
    }

    [Test]
    public void NetEarnings_NeverNegativeEvenWithBonus()
    {
        var result = new DeliveryResult(0m, 0m, 20m, 5m, nearMissBonus: 1m, nearMissCount: 1);

        Assert.AreEqual(0m, result.NetEarnings);
    }

    [Test]
    public void WithMissedTurnPenalty_PreservesEveryOtherLine()
    {
        var original = new DeliveryResult(15m, 5m, 2m, 0m, false, 42.5f, 40, 1.25m, 2);

        DeliveryResult copy = original.WithMissedTurnPenalty(3m);

        Assert.AreEqual(3m, copy.MissedTurnPenalty);
        Assert.AreEqual(15m, copy.BaseFee);
        Assert.AreEqual(5m, copy.TimeTip);
        Assert.AreEqual(2m, copy.DamagePenalty);
        Assert.AreEqual(42.5f, copy.ElapsedSeconds, 0.0001f);
        Assert.AreEqual(40, copy.DamageHp);
        Assert.AreEqual(1.25m, copy.NearMissBonus);
        Assert.AreEqual(2, copy.NearMissCount);
    }

    [Test]
    public void NegativeNearMissValues_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeliveryResult(15m, 0m, 0m, 0m, nearMissBonus: -1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeliveryResult(15m, 0m, 0m, 0m, nearMissCount: -1));
    }
}
