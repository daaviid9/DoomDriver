using System;
using NUnit.Framework;
using DoomDriver.NearMiss;

/// <summary>
/// EditMode tests for near-miss scoring: tiers, streaks, timeout and per-delivery cap.
/// </summary>
public class NearMissScoreKeeperTests
{
    private static NearMissScoringSettings DefaultSettings() => new NearMissScoringSettings(
        baseBonus: 0.50m,
        razorMultiplier: 2m,
        streakStepBonus: 0.25m,
        maxStreakSteps: 4,
        streakTimeoutSeconds: 6f);

    private static NearMissScoreKeeper CreateKeeper(decimal cap = 100m)
    {
        var keeper = new NearMissScoreKeeper(DefaultSettings());
        keeper.Reset(cap);
        return keeper;
    }

    [Test]
    public void FirstCloseNearMiss_PaysBaseBonus()
    {
        var keeper = CreateKeeper();

        NearMissAward award = keeper.Register(NearMissTier.Close, time: 1f);

        Assert.AreEqual(0.50m, award.Bonus);
        Assert.AreEqual(1, award.Streak);
        Assert.IsFalse(award.IsCapped);
        Assert.AreEqual(1, keeper.Count);
        Assert.AreEqual(0.50m, keeper.TotalBonus);
    }

    [Test]
    public void RazorNearMiss_AppliesTierMultiplier()
    {
        var keeper = CreateKeeper();

        NearMissAward award = keeper.Register(NearMissTier.Razor, time: 1f);

        Assert.AreEqual(1.00m, award.Bonus);
    }

    [Test]
    public void ConsecutiveNearMisses_EscalateAndClampAtMaxStreakSteps()
    {
        var keeper = CreateKeeper();

        Assert.AreEqual(0.50m, keeper.Register(NearMissTier.Close, 1f).Bonus);   // x1.00
        Assert.AreEqual(0.63m, keeper.Register(NearMissTier.Close, 2f).Bonus);   // x1.25 = 0.625 → 0.63
        Assert.AreEqual(0.75m, keeper.Register(NearMissTier.Close, 3f).Bonus);   // x1.50
        Assert.AreEqual(0.88m, keeper.Register(NearMissTier.Close, 4f).Bonus);   // x1.75
        Assert.AreEqual(1.00m, keeper.Register(NearMissTier.Close, 5f).Bonus);   // x2.00 (cap)
        NearMissAward sixth = keeper.Register(NearMissTier.Close, 6f);

        Assert.AreEqual(1.00m, sixth.Bonus);
        Assert.AreEqual(6, sixth.Streak);
    }

    [Test]
    public void GapLongerThanTimeout_RestartsStreak()
    {
        var keeper = CreateKeeper();
        keeper.Register(NearMissTier.Close, 1f);
        keeper.Register(NearMissTier.Close, 2f);

        NearMissAward award = keeper.Register(NearMissTier.Close, 9f);

        Assert.AreEqual(1, award.Streak);
        Assert.AreEqual(0.50m, award.Bonus);
        Assert.AreEqual(3, keeper.Count);
    }

    [Test]
    public void BreakStreak_ResetsMultiplierButKeepsEarnedBonus()
    {
        var keeper = CreateKeeper();
        keeper.Register(NearMissTier.Close, 1f);
        keeper.Register(NearMissTier.Close, 2f);

        Assert.IsTrue(keeper.BreakStreak());
        NearMissAward award = keeper.Register(NearMissTier.Close, 3f);

        Assert.AreEqual(1, award.Streak);
        Assert.AreEqual(0.50m, award.Bonus);
        Assert.AreEqual(1.63m, keeper.TotalBonus);
        Assert.IsFalse(new NearMissScoreKeeper(DefaultSettings()).BreakStreak());
    }

    [Test]
    public void BonusCap_LimitsTotalAndFlagsCappedAwards()
    {
        var keeper = CreateKeeper(cap: 1.20m);

        keeper.Register(NearMissTier.Razor, 1f);                       // 1.00
        NearMissAward partial = keeper.Register(NearMissTier.Close, 2f); // wants 0.63, gets 0.20
        NearMissAward empty = keeper.Register(NearMissTier.Close, 3f);   // wants 0.75, gets 0

        Assert.AreEqual(0.20m, partial.Bonus);
        Assert.IsTrue(partial.IsCapped);
        Assert.AreEqual(0m, empty.Bonus);
        Assert.IsTrue(empty.IsCapped);
        Assert.AreEqual(1.20m, keeper.TotalBonus);
        Assert.AreEqual(3, keeper.Count);
    }

    [Test]
    public void Reset_ClearsDeliveryStateAndAppliesNewCap()
    {
        var keeper = CreateKeeper();
        keeper.Register(NearMissTier.Razor, 1f);

        keeper.Reset(5m);

        Assert.AreEqual(0, keeper.Count);
        Assert.AreEqual(0, keeper.Streak);
        Assert.AreEqual(0m, keeper.TotalBonus);
        Assert.AreEqual(5m, keeper.BonusCap);
    }

    [Test]
    public void CalculateCap_IsPercentOfBasePayoutRoundedToCents()
    {
        Assert.AreEqual(3.00m, NearMissScoreKeeper.CalculateCap(15m, 0.2m));
        Assert.AreEqual(1.87m, NearMissScoreKeeper.CalculateCap(9.35m, 0.2m));
        Assert.AreEqual(0m, NearMissScoreKeeper.CalculateCap(-5m, 0.2m));
    }

    [Test]
    public void Register_WithNoneTier_Throws()
    {
        var keeper = CreateKeeper();

        Assert.Throws<ArgumentException>(() => keeper.Register(NearMissTier.None, 1f));
    }

    [Test]
    public void Settings_WithNegativeBonus_Throw()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new NearMissScoringSettings(-1m, 2m, 0.25m, 4, 6f));
    }
    [Test]
    public void StreakShield_SavesActiveStreakOncePerDelivery()
    {
        var keeper = CreateKeeper();
        keeper.SetStreakShields(1);
        keeper.Register(NearMissTier.Close, 1f);
        keeper.Register(NearMissTier.Close, 2f);

        Assert.IsTrue(keeper.TryConsumeStreakShield());
        Assert.AreEqual(2, keeper.Streak);
        Assert.IsFalse(keeper.TryConsumeStreakShield());
        Assert.IsTrue(keeper.BreakStreak());
        Assert.AreEqual(0, keeper.Streak);
    }

    [Test]
    public void StreakShield_IsNotSpentWithoutActiveStreak_AndRefillsOnReset()
    {
        var keeper = CreateKeeper();
        keeper.SetStreakShields(1);

        Assert.IsFalse(keeper.TryConsumeStreakShield());
        Assert.AreEqual(1, keeper.StreakShieldsRemaining);

        keeper.Register(NearMissTier.Close, 1f);
        keeper.TryConsumeStreakShield();
        Assert.AreEqual(0, keeper.StreakShieldsRemaining);

        keeper.Reset(100m);
        Assert.AreEqual(1, keeper.StreakShieldsRemaining);
    }

    [Test]
    public void ApplySettings_MidDelivery_KeepsStreakAndEarnedBonus()
    {
        var keeper = CreateKeeper();
        keeper.Register(NearMissTier.Close, 1f);

        keeper.ApplySettings(new NearMissScoringSettings(1.00m, 2m, 0.25m, 4, 6f));
        NearMissAward second = keeper.Register(NearMissTier.Close, 2f);

        Assert.AreEqual(1.25m, second.Bonus);   // new base 1.00 x streak 1.25
        Assert.AreEqual(2, second.Streak);
        Assert.AreEqual(1.75m, keeper.TotalBonus);
    }

    [Test]
    public void SetBonusCap_RaisesRemainingRoomWithoutResettingTotal()
    {
        var keeper = CreateKeeper(cap: 0.50m);
        keeper.Register(NearMissTier.Close, 1f);
        Assert.IsTrue(keeper.Register(NearMissTier.Close, 2f).IsCapped);

        keeper.SetBonusCap(1.00m);
        NearMissAward award = keeper.Register(NearMissTier.Close, 3f);

        Assert.AreEqual(0.50m, award.Bonus);    // 0.75 raw, only 0.50 room left
        Assert.AreEqual(1.00m, keeper.TotalBonus);
    }
}
