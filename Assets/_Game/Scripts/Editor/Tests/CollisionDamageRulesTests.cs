using NUnit.Framework;

/// <summary>EditMode tests for traffic crash damage (25 HP bump up to a 100 HP wreck).</summary>
public class CollisionDamageRulesTests
{
    [TestCase(-3f, 25)] // rear-ended or driving at the same speed
    [TestCase(0f, 25)]
    [TestCase(5f, 25)]
    [TestCase(10f, 63)] // 62.5 rounded
    [TestCase(15f, 100)]
    [TestCase(28f, 100)]
    public void CarDamage_GrowsWithClosingSpeed(float closingSpeed, int expected)
    {
        Assert.AreEqual(expected, CollisionDamageRules.ScaleByClosingSpeed(closingSpeed, 5f, 15f, 25, 100), 1);
    }

    [Test]
    public void EqualSpeedLimits_DoNotDivideByZero()
    {
        Assert.AreEqual(25, CollisionDamageRules.ScaleByClosingSpeed(4f, 5f, 5f, 25, 100));
        Assert.AreEqual(100, CollisionDamageRules.ScaleByClosingSpeed(6f, 5f, 5f, 25, 100));
    }

    [Test]
    public void ResolveBarricadeDamage_UsesReducedDamageOnlyForRepeatHitInSameGroup()
    {
        Assert.AreEqual(30, CollisionDamageRules.ResolveBarricadeDamage(spawnGroupId: 5, lastHitGroupId: 0, firstHitDamage: 30, repeatHitDamage: 10));
        Assert.AreEqual(10, CollisionDamageRules.ResolveBarricadeDamage(spawnGroupId: 5, lastHitGroupId: 5, firstHitDamage: 30, repeatHitDamage: 10));
        Assert.AreEqual(30, CollisionDamageRules.ResolveBarricadeDamage(spawnGroupId: 6, lastHitGroupId: 5, firstHitDamage: 30, repeatHitDamage: 10));
        Assert.AreEqual(30, CollisionDamageRules.ResolveBarricadeDamage(spawnGroupId: 0, lastHitGroupId: 0, firstHitDamage: 30, repeatHitDamage: 10));
    }
}
