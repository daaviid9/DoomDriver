using System;
using System.Collections.Generic;

namespace DoomDriver.Economy
{
    public enum PurchaseResult
    {
        Success,
        AlreadyOwned,
        InsufficientFunds,
        InvalidItem,
        ShopClosed
    }

    /// <summary>
    /// Pure bookkeeping of owned permanent Doom Garage upgrades, tiers (1..maxTier), and cosmetics.
    /// Has no Unity dependencies so the purchase rules can be covered by EditMode unit tests.
    /// </summary>
    public sealed class UpgradeInventory
    {
        private readonly Dictionary<UpgradeType, int> tiers = new Dictionary<UpgradeType, int>();

        public int GetTier(UpgradeType type) => tiers.TryGetValue(type, out int tier) ? tier : 0;

        public bool HasPermanent(UpgradeType type) => GetTier(type) > 0;

        public bool IsOwned(UpgradeType type) => GetTier(type) > 0;

        /// <summary>
        /// Buys the next tier (1..maxTier) of a permanent upgrade or cosmetic.
        /// Payment runs only after validation passes, so a rejected purchase never takes money.
        /// </summary>
        public PurchaseResult TryPurchaseTier(UpgradeType type, int maxTier, float price, Func<float, bool> tryPay)
        {
            if (tryPay == null || price < 0f || maxTier < 1) return PurchaseResult.InvalidItem;

            int currentTier = GetTier(type);
            if (currentTier >= maxTier) return PurchaseResult.AlreadyOwned;
            if (!tryPay(price)) return PurchaseResult.InsufficientFunds;

            tiers[type] = currentTier + 1;
            return PurchaseResult.Success;
        }

        /// <summary>
        /// Convenience wrapper for single-tier permanent items (maxTier = 1).
        /// </summary>
        public PurchaseResult TryPurchase(UpgradeType type, float price, Func<float, bool> tryPay)
        {
            return TryPurchaseTier(type, 1, price, tryPay);
        }

        /// <summary>
        /// Restores saved tier for one upgrade type (used when loading PlayerPrefs).
        /// </summary>
        public void RestoreTier(UpgradeType type, int tier)
        {
            int clamped = Math.Max(0, tier);
            if (clamped > 0) tiers[type] = clamped;
            else tiers.Remove(type);
        }

        /// <summary>
        /// Clears all owned upgrades and tiers.
        /// </summary>
        public void Clear()
        {
            tiers.Clear();
        }
    }
}
