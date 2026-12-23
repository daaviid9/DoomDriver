using System;
using UnityEngine;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Manages penalty calculations and wallet deduction when a delivery fails.
    /// Follows Single Responsibility Principle (SRP): UI scripts never touch money or configure game fees.
    /// </summary>
    public class DeliveryPenaltyManager : MonoBehaviour
    {
        private static DeliveryPenaltyManager _instance;
        public static DeliveryPenaltyManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<DeliveryPenaltyManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("DeliveryPenaltyManager");
                        _instance = go.AddComponent<DeliveryPenaltyManager>();
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Vehicle Crash Penalties — Medium Baseline (EUR)")]
        [Tooltip("Flatbed tow truck fee (Medium baseline; Easy ~0.67x, Hard ~1.5x)")]
        [SerializeField] private float crashTowFee = 6.00f;

        [Tooltip("Fleet insurance deductible for repair (Medium baseline)")]
        [SerializeField] private float crashRepairDeductible = 3.50f;

        [Tooltip("Penalty for cancelled food order (Medium baseline)")]
        [SerializeField] private float crashCancelledOrderFee = 2.50f;

        [Header("Timeout / Delay Penalties — Medium Baseline (EUR)")]
        [Tooltip("Penalty charged by platform for unfulfilled delivery order (Medium baseline)")]
        [SerializeField] private float timeoutUnfulfilledOrderFee = 4.00f;

        [Tooltip("Compensation refunded to customer for excessive delay (Medium baseline)")]
        [SerializeField] private float timeoutCustomerDelayFee = 2.50f;

        [Tooltip("Courier platform service cancellation fee (Medium baseline)")]
        [SerializeField] private float timeoutPlatformCancellationFee = 1.50f;

        /// <summary>
        /// Raised when penalties are settled and deducted from the wallet.
        /// Passes the immutable result DTO to UI or analytics.
        /// </summary>
        public event Action<DeliveryFailureResult> OnPenaltySettled;

        public DeliveryFailureResult LatestResult { get; private set; }

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
            else if (Instance != this)
            {
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        /// <summary>
        /// Single entry point to settle penalties for a failure reason. GameManager.FailDelivery calls it once
        /// before raising OnDeliveryFailed, so do not also subscribe to OnDeliveryFailedWithReason:
        /// that charged the wallet twice per failed delivery.
        /// </summary>
        public void ProcessFailure(FailureReason reason)
        {
            SettleFailure(reason);
        }

        /// <summary>
        /// Pure calculation helper scaling failure penalties fairly by order difficulty
        /// (Easy: €8 crash / €5 timeout, Medium: €12 / €8, Hard: €18 / €11 with defaults).
        /// </summary>
        public static DeliveryFailureResult CalculateFailureResult(FailureReason reason, DifficultyLevel difficulty)
        {
            switch (reason)
            {
                case FailureReason.VehicleCrash:
                    return difficulty switch
                    {
                        DifficultyLevel.Easy => new DeliveryFailureResult(reason, 4.00f, 2.50f, 1.50f),
                        DifficultyLevel.Hard => new DeliveryFailureResult(reason, 9.00f, 5.50f, 3.50f),
                        _ => new DeliveryFailureResult(reason, 6.00f, 3.50f, 2.50f)
                    };

                case FailureReason.TimeExpired:
                    return difficulty switch
                    {
                        DifficultyLevel.Easy => new DeliveryFailureResult(reason, 2.50f, 1.50f, 1.00f),
                        DifficultyLevel.Hard => new DeliveryFailureResult(reason, 5.50f, 3.50f, 2.00f),
                        _ => new DeliveryFailureResult(reason, 4.00f, 2.50f, 1.50f)
                    };

                default:
                    return new DeliveryFailureResult(reason, 0f, 0f, 0f);
            }
        }

        /// <summary>
        /// Calculates itemized penalties based on failure reason and active order difficulty,
        /// deducts total from WalletManager, and broadcasts the settled result.
        /// </summary>
        private void SettleFailure(FailureReason reason)
        {
            if (OrderManager.Instance != null && OrderManager.Instance.SelectedOrder != null)
            {
                LatestResult = CalculateFailureResult(reason, OrderManager.Instance.SelectedOrder.Difficulty);
            }
            else
            {
                float fee1 = 0f;
                float fee2 = 0f;
                float fee3 = 0f;

                switch (reason)
                {
                    case FailureReason.VehicleCrash:
                        fee1 = crashTowFee;
                        fee2 = crashRepairDeductible;
                        fee3 = crashCancelledOrderFee;
                        break;

                    case FailureReason.TimeExpired:
                        fee1 = timeoutUnfulfilledOrderFee;
                        fee2 = timeoutCustomerDelayFee;
                        fee3 = timeoutPlatformCancellationFee;
                        break;
                }

                LatestResult = new DeliveryFailureResult(reason, fee1, fee2, fee3);
            }

            if (WalletManager.Instance != null && LatestResult.TotalPenalty > 0f)
            {
                WalletManager.Instance.DeductFundsAllowDebt(LatestResult.TotalPenalty);
                Debug.Log($"<color=orange>[DeliveryPenaltyManager]</color> Deducted {reason} penalty of {LatestResult.TotalPenalty:F2}€ from wallet (balance: {WalletManager.Instance.Balance:F2}€).");
            }

            OnPenaltySettled?.Invoke(LatestResult);
        }
    }
}

