using NUnit.Framework;
using DoomDriver.NearMiss;

/// <summary>
/// EditMode tests for the near-miss perk math (Adrenaline Junkie, Razor's Edge, Daredevil, Clip Farming).
/// </summary>
public class NearMissPerkModifiersTests
{
    private static NearMissScoringSettings DefaultSettings() => new NearMissScoringSettings(
        baseBonus: 0.50m,
        razorMultiplier: 2m,
        streakStepBonus: 0.25m,
        maxStreakSteps: 4,
        streakTimeoutSeconds: 6f);

    private static NearMissPerkModifiers Perks(
        float bonusPercent = 0f,
        float razorBonus = 0f,
        float timeoutPercent = 0f,
        int shields = 0,
        float xp = 0f,
        float razorXp = 1f)
        => new NearMissPerkModifiers(bonusPercent, razorBonus, timeoutPercent, shields, xp, razorXp);

    [Test]
    public void None_LeavesSettingsUnchanged()
    {
        NearMissScoringSettings result = NearMissPerkModifiers.None.Apply(DefaultSettings());

        Assert.AreEqual(0.50m, result.BaseBonus);
        Assert.AreEqual(2m, result.RazorMultiplier);
        Assert.AreEqual(6f, result.StreakTimeoutSeconds);
        Assert.AreEqual(0.2m, NearMissPerkModifiers.None.ApplyToCapFraction(0.2m));
        Assert.AreEqual(0f, NearMissPerkModifiers.None.CalculateXp(NearMissTier.Razor));
    }

    [Test]
    public void AdrenalineJunkie_RaisesBonusAndCapBySamePercent()
    {
        NearMissPerkModifiers perks = Perks(bonusPercent: 50f);

        Assert.AreEqual(0.75m, perks.Apply(DefaultSettings()).BaseBonus);
        Assert.AreEqual(0.3m, perks.ApplyToCapFraction(0.2m));
    }

    [Test]
    public void AdrenalineJunkie_BoostedBonusFlowsThroughScoreKeeper()
    {
        var keeper = new NearMissScoreKeeper(Perks(bonusPercent: 25f).Apply(DefaultSettings()));
        keeper.Reset(100m);

        Assert.AreEqual(0.63m, keeper.Register(NearMissTier.Close, 1f).Bonus);   // 0.625 rounded
    }

    [Test]
    public void RazorsEdge_AddsToRazorMultiplier()
    {
        NearMissScoringSettings result = Perks(razorBonus: 2f).Apply(DefaultSettings());

        Assert.AreEqual(4m, result.RazorMultiplier);
        Assert.AreEqual(0.50m, result.BaseBonus);
    }

    [Test]
    public void Daredevil_ExtendsStreakTimeout()
    {
        NearMissScoringSettings result = Perks(timeoutPercent: 50f, shields: 1).Apply(DefaultSettings());

        Assert.AreEqual(9f, result.StreakTimeoutSeconds, 0.0001f);
    }

    [Test]
    public void ClipFarming_GrantsXpPerTier()
    {
        NearMissPerkModifiers perks = Perks(xp: 10f, razorXp: 2f);

        Assert.AreEqual(10f, perks.CalculateXp(NearMissTier.Close));
        Assert.AreEqual(20f, perks.CalculateXp(NearMissTier.Razor));
        Assert.AreEqual(0f, perks.CalculateXp(NearMissTier.None));
    }

    [Test]
    public void Constructor_ClampsInvalidValues()
    {
        NearMissPerkModifiers perks = Perks(bonusPercent: -50f, shields: -1, xp: 5f, razorXp: 0f);

        Assert.AreEqual(0f, perks.BonusPercent);
        Assert.AreEqual(0, perks.StreakShields);
        Assert.AreEqual(5f, perks.CalculateXp(NearMissTier.Razor));   // razor XP multiplier never below 1
    }
}
