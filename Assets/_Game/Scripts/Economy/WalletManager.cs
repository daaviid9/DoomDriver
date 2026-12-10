using UnityEngine;

/// <summary>
/// Manages the player's wallet, earnings, expenses, and persistence.
/// Follows Single Responsibility Principle (SRP) by isolating economy logic from game flow.
/// </summary>
public class WalletManager : MonoBehaviour
{
    public static WalletManager Instance { get; private set; }

    [Header("Starting Economy")]
    [Tooltip("Initial wallet balance given to new players")]
    [SerializeField] private float initialBalance = 50f;

    [Tooltip("Disable only in isolated test scenes: balance stays in memory and PlayerPrefs is untouched.")]
    [SerializeField] private bool persistBalance = true;
    public bool PersistsBalance => persistBalance;

    public float InitialBalance => initialBalance;
    private float currentBalance;
    public float Balance => currentBalance;
    public bool IsInDebt => currentBalance < 0f;

    /// <summary>
    /// Event fired whenever the player's balance changes.
    /// UI and other systems subscribe to this event to update without tight coupling.
    /// </summary>
    public static event System.Action<float> OnBalanceChanged;

    private const string BalancePrefKey = "PlayerBalance";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        LoadBalance();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LoadBalance()
    {
        currentBalance = persistBalance ? PlayerPrefs.GetFloat(BalancePrefKey, initialBalance) : initialBalance;
    }

    private void SaveBalance()
    {
        if (!persistBalance) return;
        PlayerPrefs.SetFloat(BalancePrefKey, currentBalance);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Adds earned money (base delivery payout, tip) to player wallet.
    /// </summary>
    public void AddFunds(float amount)
    {
        if (amount <= 0f) return;

        currentBalance += amount;
        SaveBalance();
        OnBalanceChanged?.Invoke(currentBalance);
        Debug.Log($"<color=green>[WALLET]</color> Added {amount:F1}€. Current Balance: {currentBalance:F1}€");
    }

    /// <summary>
    /// Deducts money for expenses (fuel, vehicle repair, rent).
    /// Returns false if player does not have sufficient funds.
    /// </summary>
    public bool DeductFunds(float amount)
    {
        if (amount <= 0f) return true;
        if (currentBalance < amount) return false;

        currentBalance -= amount;
        SaveBalance();
        OnBalanceChanged?.Invoke(currentBalance);
        Debug.Log($"<color=orange>[WALLET]</color> Deducted {amount:F1}€. Current Balance: {currentBalance:F1}€");
        return true;
    }

    /// <summary>
    /// Deducts money even if it pushes the player's balance below 0 EUR into debt
    /// (used for delivery crash/timeout penalties during an active shift).
    /// </summary>
    public void DeductFundsAllowDebt(float amount)
    {
        if (amount <= 0f) return;

        currentBalance -= amount;
        SaveBalance();
        OnBalanceChanged?.Invoke(currentBalance);
        string status = currentBalance < 0f ? " [IN DEBT]" : string.Empty;
        Debug.Log($"<color=red>[WALLET]</color> Deducted {amount:F2}€ (debt allowed). Current Balance: {currentBalance:F2}€{status}");
    }

    /// <summary>
    /// Resets the player's run wallet back to initialBalance (50 EUR) and persists to PlayerPrefs.
    /// Used on RunGameOver when starting a new run.
    /// </summary>
    public void ResetRunWallet()
    {
        currentBalance = initialBalance;
        SaveBalance();
        OnBalanceChanged?.Invoke(currentBalance);
        Debug.Log($"<color=cyan>[WALLET]</color> Run wallet reset to {currentBalance:F2}€.");
    }

    /// <summary>
    /// Checks whether the player can afford a specific amount without deducting.
    /// </summary>
    public bool CanAfford(float amount)
    {
        return currentBalance >= amount;
    }

    /// <summary>
    /// Pure formatting helper shared by HUD and Phone widgets.
    /// Formats negative balances clearly as debt (e.g. "-€12.50 (DEBT)") and positive balances as "€50.00".
    /// </summary>
    public static string FormatBalance(float amount, bool includeDebtTag = true)
    {
        if (amount < 0f)
        {
            string abs = Mathf.Abs(amount).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
            return includeDebtTag ? $"-€{abs} (DEBT)" : $"-€{abs}";
        }

        return $"€{amount.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}";
    }

    /// <summary>
    /// Returns true when the player's current wallet balance is insufficient to cover today's unpaid bills.
    /// </summary>
    public static bool IsAtBankruptcyRisk(float walletBalance, float dailyBills)
    {
        return dailyBills > 0f && walletBalance < dailyBills;
    }

    /// <summary>
    /// Returns how many more euros the player must earn to cover today's daily bills (0 if already solvent).
    /// </summary>
    public static float CalculateBankruptcyShortfall(float walletBalance, float dailyBills)
    {
        return Mathf.Max(0f, dailyBills - walletBalance);
    }
}
