using UnityEngine;
using System;
using DoomDriver.Progression;

/// <summary>
/// Manages the high-level working day and shift lifecycle.
/// Strictly adheres to Single Responsibility Principle (SRP) and Encapsulation:
/// - Tracks the current working day index (Day 1, Day 2, etc.).
/// - Tracks orders completed during the current shift and evaluates daily quota.
/// - Supports overtime deliveries or early shift completion.
/// - Persists career and day progression across game sessions using PlayerPrefs.
/// - Exposes decoupled C# events for UI, economy, and game systems.
/// </summary>
public class ShiftManager : MonoBehaviour
{
    public static ShiftManager Instance { get; private set; }

    // -------------------------------------------------------------------------
    // PlayerPrefs Storage Keys
    // -------------------------------------------------------------------------
    private const string KEY_CURRENT_DAY = "DoomDriver_CurrentDay";
    private const string KEY_DELIVERIES_TODAY = "DoomDriver_DeliveriesToday";
    private const string KEY_DAILY_QUOTA = "DoomDriver_DailyQuota";
    private const string KEY_CAREER_DELIVERIES = "DoomDriver_CareerDeliveries";
    private const string KEY_RUN_DELIVERIES = "DoomDriver_RunDeliveries";
    private const string KEY_BEST_DAY_REACHED = "DoomDriver_BestDayReached";
    private const string KEY_SHIFT_EARNINGS = "DoomDriver_ShiftEarnings";
    private const string KEY_IS_SHIFT_ACTIVE = "DoomDriver_IsShiftActive";
    private const string KEY_LAST_BILLS_PAID = "DoomDriver_LastBillsPaid";

    // -------------------------------------------------------------------------
    // Serialized Configuration & State
    // -------------------------------------------------------------------------
    [Header("Shift Progression")]
    [Tooltip("Current working day index (Day 1, Day 2, etc.)")]
    [SerializeField] private int currentDay = 1;

    [Tooltip("Base number of deliveries required to complete Day 1")]
    [SerializeField] private int baseDailyQuota = 3;

    [Tooltip("Additional deliveries added to the quota with each new day")]
    [SerializeField] private int quotaIncrementPerDay = 1;

    [Tooltip("Maximum quota cap to avoid unrealistic shift lengths")]
    [SerializeField] private int maxDailyQuota = 8;

    [Tooltip("Calculated target quota for the current day")]
    [SerializeField] private int dailyQuota = 3;

    [Tooltip("Deliveries successfully completed during the current shift")]
    [SerializeField] private int deliveriesCompletedToday = 0;

    [Tooltip("Total earnings accumulated during the active shift")]
    [SerializeField] private float shiftEarnings = 0f;

    [Tooltip("Career-wide count of all completed deliveries")]
    [SerializeField] private int careerTotalDeliveries = 0;

    [Tooltip("Total deliveries completed across all days of the current run")]
    [SerializeField] private int runTotalDeliveries = 0;

    [Tooltip("Highest day index reached across all runs (career highscore)")]
    [SerializeField] private int bestDayReached = 1;

    [Header("Shift Completion Behavior")]
    [Tooltip("If true, player can continue taking orders even after daily quota is met (overtime)")]
    [SerializeField] private bool allowOvertime = true;

    [Tooltip("Maximum extra overtime deliveries allowed beyond DailyQuota per day")]
    [SerializeField, Min(0)] private int maxOvertimeDeliveries = DoomDriver.Core.ShiftLifecycleRules.DefaultMaxOvertimeDeliveries;

    [Tooltip("If true, automatically advances to DaySummary immediately upon completing quota")]
    [SerializeField] private bool autoAdvanceOnQuotaMet = false;

    [Tooltip("Is a working shift currently active")]
    [SerializeField] private bool isShiftActive = false;

    [Header("Shift Economy")]
    [Tooltip("Fallback daily bills if BillsManager is absent (matches Day 1 base bills: €12 loan + €13 parking).")]
    [SerializeField] private float dailyBills = 25f;

    [Tooltip("Overtime tip bonus percentage unlocked once daily quota is met")]
    [SerializeField] private int overtimeBonusPercent = 25;

    // -------------------------------------------------------------------------
    // Public Properties
    // -------------------------------------------------------------------------
    public int CurrentDay => currentDay;
    public int DailyQuota => dailyQuota;
    public int DeliveriesCompletedToday => deliveriesCompletedToday;
    public float ShiftEarnings => shiftEarnings;
    public float DailyBills => EffectiveDailyBills;
    public float RawDailyBills => DoomDriver.Economy.BillsManager.Instance != null
        ? DoomDriver.Economy.BillsManager.Instance.TotalUnpaidDebt
        : dailyBills;
    public float EffectiveDailyBills
    {
        get
        {
            float discountPercent = RunProgressionManager.Instance != null
                ? RunProgressionManager.Instance.GetPerkValue(RoguelikePerkType.TaxWriteOff)
                : 0f;
            return RunPerkRules.GetDiscountedDailyBills(RawDailyBills, discountPercent);
        }
    }
    public float NetShiftIncome => shiftEarnings - EffectiveDailyBills;
    public float LastBillsPaid => lastBillsPaid;
    public int OvertimeBonusPercent => overtimeBonusPercent;
    public int CareerTotalDeliveries => careerTotalDeliveries;
    public int RunTotalDeliveries => runTotalDeliveries;
    public int BestDayReached => bestDayReached;
    public bool AllowOvertime => allowOvertime;
    public int MaxOvertimeDeliveries => maxOvertimeDeliveries;
    public int MaxDailyDeliveries => DoomDriver.Core.ShiftLifecycleRules.GetMaxDailyDeliveries(dailyQuota, maxOvertimeDeliveries, allowOvertime);
    public int RemainingOvertimeDeliveries => DoomDriver.Core.ShiftLifecycleRules.GetRemainingOvertimeDeliveries(deliveriesCompletedToday, dailyQuota, maxOvertimeDeliveries, allowOvertime);
    public bool IsOvertimeCapReached => DoomDriver.Core.ShiftLifecycleRules.IsOvertimeCapReached(deliveriesCompletedToday, dailyQuota, maxOvertimeDeliveries, allowOvertime);
    public bool ShouldAutoEndShift => IsOvertimeCapReached || (IsQuotaMet && autoAdvanceOnQuotaMet);
    public float LastBalanceBeforeBills { get; private set; }
    public float LastBankruptcyShortfall { get; private set; }
    public bool AutoAdvanceOnQuotaMet
    {
        get => autoAdvanceOnQuotaMet;
        set => autoAdvanceOnQuotaMet = value;
    }
    public bool IsShiftActive => isShiftActive;
    public bool IsQuotaMet => deliveriesCompletedToday >= dailyQuota;
    public int RemainingQuota => Mathf.Max(0, dailyQuota - deliveriesCompletedToday);

    // -------------------------------------------------------------------------
    // Lifecycle Events
    // -------------------------------------------------------------------------
    public static event Action OnShiftStarted;
    public static event Action OnShiftCompleted;
    public static event Action<int> OnDayAdvanced;
    public static event Action<int, int> OnDeliveryCountChanged; // (completedToday, targetQuota)
    public static event Action<float> OnShiftEarningsChanged;

    private bool quotaCompletionEventFired = false;
    private float lastBillsPaid = 0f;

    // -------------------------------------------------------------------------
    // Unity Lifecycle
    // -------------------------------------------------------------------------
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

        LoadProgress();
        Debug.Log($"<color=#38BDF8>[ShiftManager]</color> 🚀 Loaded Progress -> Day {currentDay} | Quota: {dailyQuota} | Delivered Today: {deliveriesCompletedToday} | Career Deliveries: {careerTotalDeliveries} | Shift Active: {isShiftActive} | Earnings: €{shiftEarnings:F2}");
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Start()
    {
        // Broadcast initial state to any listeners
        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);
        OnShiftEarningsChanged?.Invoke(shiftEarnings);
    }

    // -------------------------------------------------------------------------
    // Shift Control Methods
    // -------------------------------------------------------------------------

    /// <summary>
    /// Starts the working shift from the morning briefing.
    /// Transitions GameManager into OrderSelection.
    /// </summary>
    public void StartShift()
    {
        isShiftActive = true;
        lastBillsPaid = 0f;
        quotaCompletionEventFired = IsQuotaMet;
        SaveProgress();

        Debug.Log($"<color=#34D399>[ShiftManager]</color> ⏰ SHIFT STARTED for Day {currentDay}! Target Quota: {dailyQuota} deliveries. Clocked In.");
        OnShiftStarted?.Invoke();
        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);

        if (GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DayBriefing)
        {
            GameManager.Instance.TransitionFromBriefingToShift();
        }
    }

    /// <summary>
    /// Records an order successfully delivered today.
    /// Increments counters, accumulates earnings, saves progress, and checks quota completion.
    /// </summary>
    /// <param name="earnings">Net earnings paid for this delivery</param>
    public void RecordDeliveryCompleted(decimal earnings)
    {
        deliveriesCompletedToday++;
        runTotalDeliveries++;
        careerTotalDeliveries++;
        shiftEarnings += (float)earnings;

        string quotaStatus = IsQuotaMet
            ? $"🏆 <color=#FBBF24>QUOTA MET - OVERTIME ({RemainingOvertimeDeliveries}/{maxOvertimeDeliveries} LEFT)</color>"
            : $"({dailyQuota - deliveriesCompletedToday} more needed)";
        Debug.Log($"<color=#34D399>[ShiftManager]</color> 📦 DELIVERY COMPLETED! Today: {deliveriesCompletedToday}/{dailyQuota} {quotaStatus} | Payout: +€{(float)earnings:F2} | Shift Total: €{shiftEarnings:F2}");

        SaveProgress();

        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);
        OnShiftEarningsChanged?.Invoke(shiftEarnings);

        if (IsQuotaMet && !quotaCompletionEventFired)
        {
            quotaCompletionEventFired = true;
            Debug.Log($"<color=#FBBF24>[ShiftManager]</color> 🏆 DAILY QUOTA ACHIEVED ({deliveriesCompletedToday}/{dailyQuota})! Overtime unlocked (+{overtimeBonusPercent}% tip, up to +{maxOvertimeDeliveries} rides).");
            OnShiftCompleted?.Invoke();
        }
    }

    /// <summary>
    /// Records passive/perk shift earnings (e.g. Monetized Brainrot) without consuming a delivery slot.
    /// </summary>
    public void RecordBonusEarnings(float amount)
    {
        if (amount <= 0f) return;

        shiftEarnings += amount;
        SaveProgress();
        OnShiftEarningsChanged?.Invoke(shiftEarnings);
    }

    /// <summary>
    /// Records a failed delivery (crash or timeout) as a consumed daily shift order slot
    /// without incrementing successful career/run delivery totals or shift earnings.
    /// </summary>
    public void RecordDeliveryFailed()
    {
        deliveriesCompletedToday++;

        string status = IsOvertimeCapReached
            ? "🛑 <color=#EF4444>OVERTIME CAP REACHED</color>"
            : IsQuotaMet
                ? $"⚠️ <color=#FBBF24>QUOTA SLOTS USED ({RemainingOvertimeDeliveries}/{maxOvertimeDeliveries} OT LEFT)</color>"
                : $"({dailyQuota - deliveriesCompletedToday} more needed)";
        Debug.Log($"<color=#F87171>[ShiftManager]</color> 💥 DELIVERY FAILED (slot consumed)! Today: {deliveriesCompletedToday}/{dailyQuota} {status}");

        SaveProgress();

        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);

        if (IsQuotaMet && !quotaCompletionEventFired)
        {
            quotaCompletionEventFired = true;
            OnShiftCompleted?.Invoke();
        }
    }

    /// <summary>
    /// Ends the active shift, evaluates end-of-day solvency against daily bills,
    /// and transitions to DaySummary (solvent) or RunGameOver (bankruptcy).
    /// </summary>
    public void EndShift()
    {
        // Guard against duplicate settlement if already in DaySummary or RunGameOver
        if (GameManager.Instance != null &&
            (GameManager.Instance.CurrentState == GameState.DaySummary ||
             GameManager.Instance.CurrentState == GameState.RunGameOver))
        {
            return;
        }

        isShiftActive = false;
        bestDayReached = Mathf.Max(bestDayReached, currentDay);

        // Sync with BillsManager if present so solvency checks and auto-deduction evaluate actual unpaid bills
        bool hasBillsManager = DoomDriver.Economy.BillsManager.Instance != null;
        if (hasBillsManager)
        {
            dailyBills = DoomDriver.Economy.BillsManager.Instance.TotalUnpaidDebt;
        }

        float effectiveBills = EffectiveDailyBills;
        float walletBalance = WalletManager.Instance != null ? WalletManager.Instance.Balance : effectiveBills;
        LastBalanceBeforeBills = walletBalance;

        if (WalletManager.Instance != null && !DoomDriver.Core.ShiftLifecycleRules.CanCoverDailyBills(walletBalance, effectiveBills))
        {
            lastBillsPaid = 0f;
            LastBankruptcyShortfall = DoomDriver.Core.ShiftLifecycleRules.GetBankruptcyShortfall(walletBalance, effectiveBills);
            SaveProgress();

            Debug.Log($"<color=#EF4444>[ShiftManager]</color> 💸 BANKRUPTCY on Day {currentDay}! Balance €{walletBalance:F2} cannot cover €{effectiveBills:F2} daily bills (short by €{LastBankruptcyShortfall:F2}). Triggering RunGameOver.");

            if (GameManager.Instance != null)
            {
                GameManager.Instance.TriggerRunGameOver();
            }
            return;
        }

        Debug.Log($"<color=#F87171>[ShiftManager]</color> 🏁 SHIFT ENDED for Day {currentDay}. Finished {deliveriesCompletedToday} orders today with €{shiftEarnings:F2} earned.");

        // Automatically deduct daily bills (with Tax Write-Off applied via EffectiveDailyBills) and settle BillsManager
        lastBillsPaid = 0f;
        LastBankruptcyShortfall = 0f;
        if (effectiveBills > 0f && WalletManager.Instance != null)
        {
            if (WalletManager.Instance.DeductFunds(effectiveBills))
            {
                lastBillsPaid = effectiveBills;
                if (hasBillsManager)
                {
                    DoomDriver.Economy.BillsManager.Instance.MarkAllBillsPaid();
                }
                Debug.Log($"<color=#34D399>[ShiftManager]</color> Auto-deducted daily bills: -€{effectiveBills:F2} (raw €{dailyBills:F2}). Remaining wallet: €{WalletManager.Instance.Balance:F2}.");
            }
        }
        else if (hasBillsManager)
        {
            DoomDriver.Economy.BillsManager.Instance.MarkAllBillsPaid();
        }

        SaveProgress();

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OpenDaySummary();
        }
    }

    /// <summary>
    /// Advances to the next working day, resetting daily counters while preserving career stats.
    /// Transitions GameManager to DayBriefing for the new day.
    /// </summary>
    public void AdvanceToNextDay()
    {
        currentDay++;
        bestDayReached = Mathf.Max(bestDayReached, currentDay);
        deliveriesCompletedToday = 0;
        shiftEarnings = 0f;
        lastBillsPaid = 0f;
        isShiftActive = false;
        quotaCompletionEventFired = false;
        dailyQuota = CalculateDailyQuota(currentDay);

        SaveProgress();

        Debug.Log($"<color=#A78BFA>[ShiftManager]</color> ☀️ ADVANCED TO NEXT DAY: Day {currentDay}. New target quota: {dailyQuota} orders. Daily counters reset to 0.");

        OnDayAdvanced?.Invoke(currentDay);
        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);
        OnShiftEarningsChanged?.Invoke(shiftEarnings);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.StartNewDayBriefing();
        }
    }

    /// <summary>
    /// Dynamically calculates quota based on day number.
    /// </summary>
    public int CalculateDailyQuota(int dayIndex)
    {
        int scaled = baseDailyQuota + Mathf.Max(0, dayIndex - 1) * quotaIncrementPerDay;
        return Mathf.Clamp(scaled, baseDailyQuota, maxDailyQuota);
    }

    // -------------------------------------------------------------------------
    // PlayerPrefs Persistence
    // -------------------------------------------------------------------------

    /// <summary>
    /// Saves all shift and career metrics to PlayerPrefs.
    /// </summary>
    public void SaveProgress()
    {
        PlayerPrefs.SetInt(KEY_CURRENT_DAY, currentDay);
        PlayerPrefs.SetInt(KEY_DELIVERIES_TODAY, deliveriesCompletedToday);
        PlayerPrefs.SetInt(KEY_DAILY_QUOTA, dailyQuota);
        PlayerPrefs.SetInt(KEY_CAREER_DELIVERIES, careerTotalDeliveries);
        PlayerPrefs.SetInt(KEY_RUN_DELIVERIES, runTotalDeliveries);
        PlayerPrefs.SetInt(KEY_BEST_DAY_REACHED, bestDayReached);
        PlayerPrefs.SetFloat(KEY_SHIFT_EARNINGS, shiftEarnings);
        PlayerPrefs.SetInt(KEY_IS_SHIFT_ACTIVE, isShiftActive ? 1 : 0);
        PlayerPrefs.SetFloat(KEY_LAST_BILLS_PAID, lastBillsPaid);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Loads saved metrics from PlayerPrefs or initialises defaults.
    /// </summary>
    public void LoadProgress()
    {
        currentDay = PlayerPrefs.GetInt(KEY_CURRENT_DAY, 1);
        if (currentDay < 1) currentDay = 1;

        dailyQuota = PlayerPrefs.GetInt(KEY_DAILY_QUOTA, CalculateDailyQuota(currentDay));
        deliveriesCompletedToday = PlayerPrefs.GetInt(KEY_DELIVERIES_TODAY, 0);
        careerTotalDeliveries = PlayerPrefs.GetInt(KEY_CAREER_DELIVERIES, 0);
        runTotalDeliveries = PlayerPrefs.GetInt(KEY_RUN_DELIVERIES, 0);
        bestDayReached = Mathf.Max(currentDay, PlayerPrefs.GetInt(KEY_BEST_DAY_REACHED, currentDay));
        shiftEarnings = PlayerPrefs.GetFloat(KEY_SHIFT_EARNINGS, 0f);
        isShiftActive = PlayerPrefs.GetInt(KEY_IS_SHIFT_ACTIVE, 0) == 1;
        lastBillsPaid = PlayerPrefs.GetFloat(KEY_LAST_BILLS_PAID, 0f);

        quotaCompletionEventFired = IsQuotaMet;
    }

    /// <summary>
    /// Resets run-scoped progress (Day = 1, daily/run counters, shift state) while preserving
    /// career highscores (BestDayReached, CareerTotalDeliveries). Used on RunGameOver -> StartNewRun.
    /// </summary>
    public void ResetRun()
    {
        bestDayReached = Mathf.Max(bestDayReached, currentDay);
        currentDay = 1;
        dailyQuota = CalculateDailyQuota(1);
        deliveriesCompletedToday = 0;
        runTotalDeliveries = 0;
        shiftEarnings = 0f;
        isShiftActive = false;
        quotaCompletionEventFired = false;
        lastBillsPaid = 0f;
        LastBalanceBeforeBills = 0f;
        LastBankruptcyShortfall = 0f;

        SaveProgress();

        Debug.Log($"<color=#38BDF8>[ShiftManager]</color> 🔄 Run reset to Day 1 (Quota: {dailyQuota}). Career preserved: Best Day {bestDayReached}, Career Deliveries {careerTotalDeliveries}.");

        OnDayAdvanced?.Invoke(currentDay);
        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);
        OnShiftEarningsChanged?.Invoke(shiftEarnings);
    }

    /// <summary>
    /// Resets all career progress back to Day 1 defaults (useful for testing or New Game).
    /// </summary>
    [ContextMenu("Reset Career (Day 1, 0 Orders)")]
    public void ResetCareer()
    {
        PlayerPrefs.DeleteKey(KEY_CURRENT_DAY);
        PlayerPrefs.DeleteKey(KEY_DELIVERIES_TODAY);
        PlayerPrefs.DeleteKey(KEY_DAILY_QUOTA);
        PlayerPrefs.DeleteKey(KEY_CAREER_DELIVERIES);
        PlayerPrefs.DeleteKey(KEY_RUN_DELIVERIES);
        PlayerPrefs.DeleteKey(KEY_BEST_DAY_REACHED);
        PlayerPrefs.DeleteKey(KEY_SHIFT_EARNINGS);
        PlayerPrefs.DeleteKey(KEY_IS_SHIFT_ACTIVE);
        PlayerPrefs.DeleteKey(KEY_LAST_BILLS_PAID);
        PlayerPrefs.Save();

        if (DoomDriver.Economy.BillsManager.Instance != null)
        {
            DoomDriver.Economy.BillsManager.Instance.ResetBills();
        }
        currentDay = 1;
        dailyQuota = CalculateDailyQuota(1);
        deliveriesCompletedToday = 0;
        runTotalDeliveries = 0;
        careerTotalDeliveries = 0;
        bestDayReached = 1;
        shiftEarnings = 0f;
        isShiftActive = false;
        quotaCompletionEventFired = false;
        lastBillsPaid = 0f;
        LastBalanceBeforeBills = 0f;
        LastBankruptcyShortfall = 0f;

        Debug.Log("<color=#EF4444>[ShiftManager]</color> ⚠️ Career progress reset to Day 1 defaults (Quota: 3, 0 orders, €0.00).");

        OnDayAdvanced?.Invoke(currentDay);
        OnDeliveryCountChanged?.Invoke(deliveriesCompletedToday, dailyQuota);
        OnShiftEarningsChanged?.Invoke(shiftEarnings);
    }
}
