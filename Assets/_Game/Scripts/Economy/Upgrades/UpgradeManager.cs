using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Owns the permanent Doom Garage upgrade catalog, tiered purchases (paid through WalletManager),
    /// PlayerPrefs persistence, and modest cross-run meta modifiers:
    /// - EngineTune: +5% top speed & acceleration per tier
    /// - SportSuspension: +8% steering responsiveness per tier
    /// - ReinforcedChassis: +10 Max HP per tier
    /// - FocusTraining: -8% FOMO drain per tier
    /// Plus permanent cosmetics (CoconutFreshener, RacingStripes).
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        public static UpgradeManager Instance { get; private set; }

        public const float ENGINE_TUNE_SPEED_PER_TIER = 0.05f;
        public const float SPORT_SUSPENSION_STEER_PER_TIER = 0.08f;
        public const int REINFORCED_CHASSIS_HP_PER_TIER = 10;
        public const float FOCUS_TRAINING_FOMO_REDUCTION_PER_TIER = 0.08f;

        private const string CATALOG_RESOURCES_PATH = "Upgrades";
        private const string OWNED_KEY_PREFIX = "Upgrade_Owned_";
        private const string TIER_KEY_PREFIX = "Upgrade_Tier_";

        [Tooltip("Items sold in the shop. If empty, all CourierUpgradeItem assets in Resources/Upgrades are loaded.")]
        [SerializeField] private List<CourierUpgradeItem> catalog = new List<CourierUpgradeItem>();

        /// <summary>
        /// Fired after a purchase or reset. Static (like WalletManager.OnBalanceChanged)
        /// so views can subscribe before the manager exists.
        /// </summary>
        public static event Action OnUpgradesChanged;

        private readonly UpgradeInventory inventory = new UpgradeInventory();

        public IReadOnlyList<CourierUpgradeItem> Catalog => catalog;

        public float EngineSpeedMultiplier => 1f + GetTier(UpgradeType.EngineTune) * ENGINE_TUNE_SPEED_PER_TIER;
        public float SteeringResponsivenessMultiplier => 1f + GetTier(UpgradeType.SportSuspension) * SPORT_SUSPENSION_STEER_PER_TIER;
        public int BonusMaxHealth => GetTier(UpgradeType.ReinforcedChassis) * REINFORCED_CHASSIS_HP_PER_TIER;
        public float FomoDrainMultiplier => Mathf.Max(0.2f, 1f - GetTier(UpgradeType.FocusTraining) * FOCUS_TRAINING_FOMO_REDUCTION_PER_TIER);

        // Isolated test scenes disable wallet persistence; upgrades follow the same switch.
        private bool ShouldPersist => WalletManager.Instance == null || WalletManager.Instance.PersistsBalance;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
            LoadCatalogIfEmpty();
            Load();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsOwned(UpgradeType type) => inventory.IsOwned(type);

        public int GetTier(UpgradeType type) => inventory.GetTier(type);

        public PurchaseResult TryPurchase(CourierUpgradeItem item)
        {
            if (item == null) return PurchaseResult.InvalidItem;
            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.DaySummary)
            {
                return PurchaseResult.ShopClosed;
            }
            if (WalletManager.Instance == null)
            {
                Debug.LogWarning("<color=yellow>[UpgradeManager]</color> Cannot purchase: WalletManager is missing.");
                return PurchaseResult.InvalidItem;
            }

            int nextTier = inventory.GetTier(item.UpgradeType) + 1;
            float price = item.GetPriceForTier(nextTier);

            PurchaseResult result = inventory.TryPurchaseTier(
                item.UpgradeType,
                item.MaxTier,
                price,
                WalletManager.Instance.DeductFunds);

            Debug.Log($"<color=lime>[UpgradeManager]</color> Purchase '{item.Name}' T{nextTier} ({price:F0}€): {result}");

            if (result == PurchaseResult.Success)
            {
                Save();
                OnUpgradesChanged?.Invoke();
            }

            return result;
        }

        private void LoadCatalogIfEmpty()
        {
            catalog.RemoveAll(item => item == null);
            if (catalog.Count > 0) return;

            catalog = Resources.LoadAll<CourierUpgradeItem>(CATALOG_RESOURCES_PATH)
                .OrderBy(item => item.UpgradeType)
                .ToList();

            if (catalog.Count == 0)
            {
                Debug.LogWarning($"<color=yellow>[UpgradeManager]</color> No CourierUpgradeItem assets found in Resources/{CATALOG_RESOURCES_PATH}. Shop will be empty.");
            }
        }

        private void Load()
        {
            if (!ShouldPersist) return;

            foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            {
                int tier = PlayerPrefs.GetInt(TIER_KEY_PREFIX + type, -1);
                if (tier < 0)
                {
                    // Migrate legacy single-tier ownership (e.g. CoconutFreshener, RacingStripes).
                    tier = PlayerPrefs.GetInt(OWNED_KEY_PREFIX + type, 0) == 1 ? 1 : 0;
                }

                inventory.RestoreTier(type, tier);
            }
        }

        private void Save()
        {
            if (!ShouldPersist) return;

            foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
            {
                int tier = inventory.GetTier(type);
                PlayerPrefs.SetInt(TIER_KEY_PREFIX + type, tier);
                PlayerPrefs.SetInt(OWNED_KEY_PREFIX + type, tier > 0 ? 1 : 0);
            }

            PlayerPrefs.Save();
        }

        /// <summary>
        /// Clears all owned upgrades, tiers, and their PlayerPrefs keys.
        /// </summary>
        [ContextMenu("Reset All Upgrades")]
        public void ResetUpgrades()
        {
            inventory.Clear();

            if (ShouldPersist)
            {
                foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
                {
                    PlayerPrefs.DeleteKey(TIER_KEY_PREFIX + type);
                    PlayerPrefs.DeleteKey(OWNED_KEY_PREFIX + type);
                }

                PlayerPrefs.Save();
            }

            Debug.Log("<color=#EF4444>[UpgradeManager]</color> All upgrades reset.");
            OnUpgradesChanged?.Invoke();
        }
    }
}
