using UnityEngine;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Static shop definition of one permanent Doom Garage upgrade or cosmetic.
    /// Supports single-purchase cosmetics (maxTier = 1) and tiered permanent stat upgrades (maxTier = 3).
    /// Runtime ownership/tier lives in UpgradeManager.
    /// Assets placed in a Resources/Upgrades folder are picked up automatically by UpgradeManager.
    /// </summary>
    [CreateAssetMenu(fileName = "CourierUpgradeItem", menuName = "DoomDriver/Courier Upgrade Item")]
    public class CourierUpgradeItem : ScriptableObject
    {
        [SerializeField] private string displayName = "New Upgrade";
        [SerializeField, TextArea(2, 4)] private string description;
        [SerializeField, Min(0f)] private float price = 10f;
        [SerializeField] private Sprite icon;
        [SerializeField] private UpgradeType upgradeType;

        [Header("Tiered Meta-Upgrade Settings")]
        [Tooltip("1 for cosmetics/single-purchase items; 3 for Tier 1–3 permanent stat upgrades.")]
        [SerializeField, Min(1)] private int maxTier = 1;

        [Tooltip("Optional explicit price per tier (index 0 = Tier 1, index 1 = Tier 2, index 2 = Tier 3). Falls back to Price if empty.")]
        [SerializeField] private float[] tierPrices = System.Array.Empty<float>();

        [Tooltip("Per-tier stat increment (e.g. +5% speed, +8% steering, +10 Max HP, -8% FOMO drain).")]
        [SerializeField] private float effectValuePerTier = 0f;

        [Tooltip("Legacy consumable flag retained for asset compatibility; Doom Garage items are permanent.")]
        [SerializeField] private bool isConsumable;

        public string Name => displayName;
        public string Description => description;
        public float Price => price;
        public Sprite Icon => icon;
        public UpgradeType UpgradeType => upgradeType;
        public int MaxTier => Mathf.Max(1, maxTier);
        public float EffectValuePerTier => effectValuePerTier;
        public bool IsConsumable => isConsumable;

        /// <summary>
        /// Returns the price to purchase <paramref name="nextTier"/> (1-based).
        /// </summary>
        public float GetPriceForTier(int nextTier)
        {
            if (tierPrices != null && tierPrices.Length > 0)
            {
                int index = Mathf.Clamp(nextTier - 1, 0, tierPrices.Length - 1);
                return Mathf.Max(0f, tierPrices[index]);
            }

            return Mathf.Max(0f, price);
        }

        /// <summary>
        /// True when the player owns at least Tier 1 of this upgrade.
        /// </summary>
        public bool IsPurchased => UpgradeManager.Instance != null && UpgradeManager.Instance.IsOwned(upgradeType);
    }
}
