using NUnit.Framework;
using DoomDriver.Economy;

/// <summary>
/// EditMode tests for the Doom Garage permanent & tiered upgrade purchase rules.
/// </summary>
public class UpgradeInventoryTests
{
    private float balance;

    private bool Pay(float amount)
    {
        if (balance < amount) return false;
        balance -= amount;
        return true;
    }

    [SetUp]
    public void SetUp()
    {
        balance = 500f;
    }

    [Test]
    public void TryPurchaseTier_PermanentMetaUpgrade_AdvancesTiersUpToMax()
    {
        var inventory = new UpgradeInventory();

        Assert.AreEqual(PurchaseResult.Success, inventory.TryPurchaseTier(UpgradeType.EngineTune, 3, 45f, Pay));
        Assert.AreEqual(1, inventory.GetTier(UpgradeType.EngineTune));
        Assert.IsTrue(inventory.IsOwned(UpgradeType.EngineTune));

        Assert.AreEqual(PurchaseResult.Success, inventory.TryPurchaseTier(UpgradeType.EngineTune, 3, 110f, Pay));
        Assert.AreEqual(2, inventory.GetTier(UpgradeType.EngineTune));

        Assert.AreEqual(PurchaseResult.Success, inventory.TryPurchaseTier(UpgradeType.EngineTune, 3, 220f, Pay));
        Assert.AreEqual(3, inventory.GetTier(UpgradeType.EngineTune));
        Assert.AreEqual(125f, balance, 0.001f);

        // Beyond maxTier rejects without charging
        Assert.AreEqual(PurchaseResult.AlreadyOwned, inventory.TryPurchaseTier(UpgradeType.EngineTune, 3, 220f, Pay));
        Assert.AreEqual(125f, balance, 0.001f);
    }

    [Test]
    public void TryPurchase_InsufficientFunds_DoesNotOwnOrCharge()
    {
        var inventory = new UpgradeInventory();
        balance = 30f;

        var result = inventory.TryPurchaseTier(UpgradeType.ReinforcedChassis, 3, 50f, Pay);

        Assert.AreEqual(PurchaseResult.InsufficientFunds, result);
        Assert.IsFalse(inventory.IsOwned(UpgradeType.ReinforcedChassis));
        Assert.AreEqual(0, inventory.GetTier(UpgradeType.ReinforcedChassis));
        Assert.AreEqual(30f, balance, 0.001f);
    }

    [Test]
    public void TryPurchase_CosmeticAlreadyOwned_RejectsWithoutCharging()
    {
        var inventory = new UpgradeInventory();
        inventory.TryPurchase(UpgradeType.CoconutFreshener, 10f, Pay);

        var result = inventory.TryPurchase(UpgradeType.CoconutFreshener, 10f, Pay);

        Assert.AreEqual(PurchaseResult.AlreadyOwned, result);
        Assert.AreEqual(490f, balance, 0.001f);
    }

    [Test]
    public void TryPurchase_NullPaymentNegativePriceOrZeroMaxTier_IsInvalid()
    {
        var inventory = new UpgradeInventory();

        Assert.AreEqual(PurchaseResult.InvalidItem, inventory.TryPurchaseTier(UpgradeType.SportSuspension, 3, 40f, null));
        Assert.AreEqual(PurchaseResult.InvalidItem, inventory.TryPurchaseTier(UpgradeType.SportSuspension, 3, -1f, Pay));
        Assert.AreEqual(PurchaseResult.InvalidItem, inventory.TryPurchaseTier(UpgradeType.SportSuspension, 0, 40f, Pay));
        Assert.AreEqual(500f, balance, 0.001f);
    }

    [Test]
    public void RestoreTier_SetsTierAndClampsNegativeToZero()
    {
        var inventory = new UpgradeInventory();

        inventory.RestoreTier(UpgradeType.FocusTraining, 2);
        inventory.RestoreTier(UpgradeType.EngineTune, -3);

        Assert.AreEqual(2, inventory.GetTier(UpgradeType.FocusTraining));
        Assert.IsTrue(inventory.HasPermanent(UpgradeType.FocusTraining));
        Assert.AreEqual(0, inventory.GetTier(UpgradeType.EngineTune));
        Assert.IsFalse(inventory.IsOwned(UpgradeType.EngineTune));
    }

    [Test]
    public void Clear_RemovesAllOwnedUpgradesAndTiers()
    {
        var inventory = new UpgradeInventory();
        inventory.TryPurchaseTier(UpgradeType.EngineTune, 3, 45f, Pay);
        inventory.TryPurchase(UpgradeType.RacingStripes, 25f, Pay);

        inventory.Clear();

        Assert.AreEqual(0, inventory.GetTier(UpgradeType.EngineTune));
        Assert.IsFalse(inventory.IsOwned(UpgradeType.RacingStripes));
    }
}
