using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DoomDriver.Economy;

namespace DoomDriver.Phone
{
    /// <summary>
    /// KurierShop app on the phone (lives on ShopScreenPanel, opened via PhoneOSController.ShopApp).
    /// Lists UpgradeManager.Catalog as ShopItemView rows and buys items through UpgradeManager,
    /// which deducts money via WalletManager. PhoneOSController collects the rows as IPhoneNavigable
    /// when the shop opens, so keyboard (WASD/Enter/ESC) and mouse both work.
    /// </summary>
    public class ShopAppUI : MonoBehaviour
    {
        private const float CONTAINER_TOP_OFFSET = 206f;
        private const float CONTAINER_SIDE_OFFSET = 20f; // same margin as Courier CardsContainer
        private const float CONTAINER_BOTTOM_OFFSET = 90f;
        private const float STATUS_HEIGHT = 44f;
        private const float STATUS_FONT_SIZE = 18f;
        private const float BUDGET_TOP_OFFSET = 160f;
        private const float BUDGET_HEIGHT = 30f;
        private const float BUDGET_FONT_SIZE = 15f;
        private const float ROW_SPACING = 14f;
        private const float STATUS_VISIBLE_SECONDS = 2.5f;

        private const string HEADER_SUBTITLE = "Permanent meta-upgrades";
        private const string HEADER_TITLE = "Doom Garage";

        [Tooltip("Parent for shop rows. If null, a 'ShopItemsContainer' is created under this panel.")]
        [SerializeField] private RectTransform itemsContainer;

        [Tooltip("Text for purchase feedback. If null, one is created at the bottom of the panel.")]
        [SerializeField] private TMP_Text statusText;

        [SerializeField] private float rowHeight = 98f;

        private readonly List<ShopItemView> rows = new List<ShopItemView>();
        private PhoneUIStyle.Assets style;
        private TMP_Text budgetPreviewText;
        private CourierUpgradeItem focusedItem;
        private float statusHideTime;

        private void Awake()
        {
            style = PhoneUIStyle.Resolve(this);
            PhoneUIStyle.SetPanelHeader(transform, HEADER_SUBTITLE, HEADER_TITLE);

            EnsureItemsContainer();
            EnsureStatusText();
            EnsureBudgetPreviewText();
        }

        private void OnEnable()
        {
            WalletManager.OnBalanceChanged += HandleBalanceChanged;
            UpgradeManager.OnUpgradesChanged += RefreshRows;

            BuildRowsIfNeeded();
            RefreshRows();
            SetStatus(string.Empty, PhoneUIStyle.TextPrimary);
        }

        private void OnDisable()
        {
            WalletManager.OnBalanceChanged -= HandleBalanceChanged;
            UpgradeManager.OnUpgradesChanged -= RefreshRows;
        }

        private void Update()
        {
            if (statusText != null && statusText.text.Length > 0 && Time.unscaledTime >= statusHideTime)
            {
                statusText.text = string.Empty;
            }
        }

        private void BuildRowsIfNeeded()
        {
            if (rows.Count > 0) return;

            var manager = UpgradeManager.Instance;
            if (manager == null)
            {
                Debug.LogWarning("<color=yellow>[ShopAppUI]</color> UpgradeManager.Instance is null. Shop is empty.");
                return;
            }

            foreach (var item in manager.Catalog)
            {
                var row = ShopItemView.Create(itemsContainer, item, style, rowHeight, HandlePurchaseRequested);
                row.OnHovered += HandleRowHovered;
                rows.Add(row);
            }
        }

        private void HandleRowHovered(IPhoneNavigable navigable)
        {
            if (navigable is ShopItemView row)
            {
                focusedItem = row.Item;
                RefreshBudgetPreview();
            }
        }

        private void RefreshRows()
        {
            var manager = UpgradeManager.Instance;
            var wallet = WalletManager.Instance;
            if (manager == null) return;

            foreach (var row in rows)
            {
                int tier = manager.GetTier(row.Item.UpgradeType);
                float nextPrice = row.Item.GetPriceForTier(tier + 1);
                bool canAfford = wallet != null && wallet.CanAfford(nextPrice);
                row.Refresh(tier, canAfford);
            }

            if (focusedItem == null && rows.Count > 0)
            {
                focusedItem = rows[0].Item;
            }

            RefreshBudgetPreview();
        }

        private void RefreshBudgetPreview()
        {
            if (budgetPreviewText == null) return;

            float balance = WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f;
            float tomorrowBills = GetTomorrowBills();
            var manager = UpgradeManager.Instance;

            if (focusedItem != null && manager != null && manager.GetTier(focusedItem.UpgradeType) < focusedItem.MaxTier)
            {
                float price = focusedItem.GetPriceForTier(manager.GetTier(focusedItem.UpgradeType) + 1);
                float remaining = balance - price;
                bool risky = remaining < tomorrowBills;
                budgetPreviewText.text = $"After purchase: €{remaining:F2} • Tomorrow's bills: €{tomorrowBills:F2}";
                budgetPreviewText.color = risky ? PhoneUIStyle.Negative : PhoneUIStyle.Positive;
            }
            else
            {
                bool risky = balance < tomorrowBills;
                budgetPreviewText.text = $"Wallet: €{balance:F2} • Tomorrow's bills: €{tomorrowBills:F2}";
                budgetPreviewText.color = risky ? PhoneUIStyle.Negative : PhoneUIStyle.TextMuted;
            }
        }

        private static float GetTomorrowBills()
        {
            int nextDay = (ShiftManager.Instance != null ? ShiftManager.Instance.CurrentDay : 1) + 1;
            if (BillsManager.Instance != null)
            {
                return BillsManager.Instance.CalculateTotalForDay(nextDay);
            }

            return ShiftManager.Instance != null ? ShiftManager.Instance.DailyBills : 25f;
        }

        private void HandleBalanceChanged(float _) => RefreshRows();

        private void HandlePurchaseRequested(CourierUpgradeItem item)
        {
            var manager = UpgradeManager.Instance;
            if (manager == null) return;

            switch (manager.TryPurchase(item))
            {
                case PurchaseResult.Success:
                    SetStatus($"Bought {item.Name}!", PhoneUIStyle.Positive);
                    break;
                case PurchaseResult.AlreadyOwned:
                    SetStatus("Already maxed out.", PhoneUIStyle.Indigo);
                    break;
                case PurchaseResult.InsufficientFunds:
                    SetStatus("Not enough cash. Go deliver something.", PhoneUIStyle.Negative);
                    break;
                case PurchaseResult.ShopClosed:
                    SetStatus("Doom Garage is only open at the end of the day.", PhoneUIStyle.Negative);
                    break;
                default:
                    SetStatus("Shop is offline. Try again later.", PhoneUIStyle.Negative);
                    break;
            }
        }

        private void SetStatus(string message, Color color)
        {
            if (statusText == null) return;

            statusText.text = message;
            statusText.color = color;
            statusHideTime = Time.unscaledTime + STATUS_VISIBLE_SECONDS;
        }

        private void EnsureItemsContainer()
        {
            if (itemsContainer != null) return;

            itemsContainer = CreateStretchedChild("ShopItemsContainer");
            itemsContainer.offsetMin = new Vector2(CONTAINER_SIDE_OFFSET, CONTAINER_BOTTOM_OFFSET);
            itemsContainer.offsetMax = new Vector2(-CONTAINER_SIDE_OFFSET, -CONTAINER_TOP_OFFSET);

            var layout = itemsContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = ROW_SPACING;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
        }

        private void EnsureBudgetPreviewText()
        {
            if (budgetPreviewText != null) return;

            var rect = CreateStretchedChild("ShopBudgetPreviewText");
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.offsetMin = new Vector2(CONTAINER_SIDE_OFFSET, -(BUDGET_TOP_OFFSET + BUDGET_HEIGHT));
            rect.offsetMax = new Vector2(-CONTAINER_SIDE_OFFSET, -BUDGET_TOP_OFFSET);

            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (style.Font != null) text.font = style.Font;
            text.fontSize = BUDGET_FONT_SIZE;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 11f;
            text.fontSizeMax = BUDGET_FONT_SIZE;
            text.raycastTarget = false;
            text.text = string.Empty;
            budgetPreviewText = text;
        }

        private void EnsureStatusText()
        {
            if (statusText != null) return;

            var rect = CreateStretchedChild("ShopStatusText");
            rect.anchorMax = new Vector2(1f, 0f);
            rect.offsetMin = new Vector2(CONTAINER_SIDE_OFFSET, CONTAINER_BOTTOM_OFFSET - STATUS_HEIGHT);
            rect.offsetMax = new Vector2(-CONTAINER_SIDE_OFFSET, CONTAINER_BOTTOM_OFFSET);

            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (style.Font != null) text.font = style.Font;
            text.fontSize = STATUS_FONT_SIZE;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            text.text = string.Empty;
            statusText = text;
        }

        private RectTransform CreateStretchedChild(string childName)
        {
            var rect = new GameObject(childName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }
    }
}
