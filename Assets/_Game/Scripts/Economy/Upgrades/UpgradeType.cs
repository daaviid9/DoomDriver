namespace DoomDriver.Economy
{
    /// <summary>
    /// All permanent upgrades and cosmetics sold in the Doom Garage (KurierShop) phone app.
    /// Values are serialized as ints inside CourierUpgradeItem assets: append new entries at the end only.
    /// </summary>
    public enum UpgradeType
    {
        // Retired (migrated to run perks or removed in Sprint 03 meta-rebalance).
        // Kept to preserve serialized int values for CoconutFreshener (3) and RacingStripes (4).
        PhoneMount = 0,
        EnergyShot = 1,
        BumperArmor = 2,

        // Cosmetics
        CoconutFreshener = 3,
        RacingStripes = 4,

        // Permanent Tier 1–3 meta-upgrades (Sprint 03 Card 5.1)
        EngineTune = 5,
        SportSuspension = 6,
        ReinforcedChassis = 7,
        FocusTraining = 8
    }
}
