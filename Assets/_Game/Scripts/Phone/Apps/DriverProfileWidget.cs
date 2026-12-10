using UnityEngine;
using TMPro;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Displays dynamic wallet cash balance for the driver profile on the Home Screen.
    /// Subscribes to WalletManager.OnBalanceChanged for real-time updates and formats
    /// negative debt balances cleanly in red (e.g. "-€12.50 (DEBT)").
    /// </summary>
    public class DriverProfileWidget : MonoBehaviour
    {
        [Header("UI Elements")]
        [Tooltip("Text displaying current wallet balance (e.g. '€50.00' or '-€12.50 (DEBT)')")]
        [SerializeField] private TMP_Text walletBalanceText;

        [Header("Debt Styling")]
        [SerializeField] private Color debtColor = new Color(0.957f, 0.247f, 0.369f, 1f); // PhoneUIStyle.Negative (#F43F5E)

        private Color normalTextColor = Color.white;
        private bool hasCapturedNormalColor;
        private int lastDisplayedCents = int.MinValue;

        private void Awake()
        {
            CaptureNormalColor();
        }

        private void OnEnable()
        {
            CaptureNormalColor();
            WalletManager.OnBalanceChanged += HandleBalanceChanged;
            Refresh();
        }

        private void OnDisable()
        {
            WalletManager.OnBalanceChanged -= HandleBalanceChanged;
        }

        private void Start()
        {
            Refresh();
        }

        /// <summary>
        /// Refreshes wallet display from WalletManager.
        /// </summary>
        public void Refresh()
        {
            float currentBalance = WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f;
            UpdateBalanceText(currentBalance);
        }

        private void HandleBalanceChanged(float newBalance)
        {
            UpdateBalanceText(newBalance);
        }

        private void CaptureNormalColor()
        {
            if (!hasCapturedNormalColor && walletBalanceText != null)
            {
                normalTextColor = walletBalanceText.color;
                hasCapturedNormalColor = true;
            }
        }

        private void UpdateBalanceText(float amount)
        {
            if (walletBalanceText == null) return;

            int cents = Mathf.RoundToInt(amount * 100f);
            if (cents == lastDisplayedCents) return;
            lastDisplayedCents = cents;

            walletBalanceText.text = WalletManager.FormatBalance(amount, includeDebtTag: false);
            walletBalanceText.color = amount < 0f ? debtColor : normalTextColor;
        }
    }
}
