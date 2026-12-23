using System;
using System.Collections.Generic;
using UnityEngine;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Central manager for mandatory daily living expenses, fines, and debts.
    /// Handles generation of daily bills, individual & bulk payments via WalletManager,
    /// persistence across sessions, debt accumulation, and warning notifications.
    /// </summary>
    public class BillsManager : MonoBehaviour
    {
        public static BillsManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null) return;
            var existing = FindFirstObjectByType<BillsManager>();
            if (existing != null)
            {
                Instance = existing;
                return;
            }
            var go = new GameObject("BillsManager");
            DontDestroyOnLoad(go);
            go.AddComponent<BillsManager>();
        }

        private const string PREF_BILLS_DATA = "DoomDriver_BillsData";
        private const string PREF_LAST_GENERATED_DAY = "DoomDriver_LastGeneratedDay";

        [System.Serializable]
        private class BillsSaveData
        {
            public List<BillItem> bills = new List<BillItem>();
        }

        [Header("Default Expenses Template")]
        [Tooltip("Weekly studio apartment rent (mandatory, first due on Day 7)")]
        [SerializeField] private float rentCost = 75f;

        [Tooltip("Daily illegal sidewalk parking ticket")]
        [SerializeField] private float parkingFineCost = 13f;

        [Tooltip("Daily clunker car payment / loan interest")]
        [SerializeField] private float carLoanCost = 12f;

        [Tooltip("Extra daily living / fuel / insurance cost added per day after Day 1")]
        [SerializeField] private float dailyCostRamp = 7f;

        [Tooltip("Late payment fee added when an unpaid bill rolls over and stacks with a new charge")]
        [SerializeField] private float latePaymentFee = 5f;

        [Tooltip("How many days between weekly bills (Rent due on Day 7, 14, 21...)")]
        [SerializeField] private int weeklyIntervalDays = 7;

        [Header("State")]
        [SerializeField] private List<BillItem> activeBills = new List<BillItem>();
        [SerializeField] private int lastGeneratedDay = 0;

        public IReadOnlyList<BillItem> ActiveBills => activeBills;
        public float RentCost => rentCost;
        public int WeeklyIntervalDays => weeklyIntervalDays;

        public float TotalUnpaidDebt
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < activeBills.Count; i++)
                {
                    if (!activeBills[i].IsPaid)
                    {
                        total += activeBills[i].Cost;
                    }
                }
                return total;
            }
        }

        public int UnpaidBillsCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < activeBills.Count; i++)
                {
                    if (!activeBills[i].IsPaid) count++;
                }
                return count;
            }
        }

        public bool HasUnpaidMandatoryRent
        {
            get
            {
                for (int i = 0; i < activeBills.Count; i++)
                {
                    if (!activeBills[i].IsPaid && activeBills[i].IsMandatory && activeBills[i].Category == BillCategory.Rent)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>
        /// Fired when bills list changes (e.g. daily generation, bill paid).
        /// </summary>
        public static event Action OnBillsUpdated;

        /// <summary>
        /// Fired when a bill is successfully paid (bill, remainingDebt).
        /// </summary>
        public static event Action<BillItem, float> OnBillPaid;

        /// <summary>
        /// Fired when player lacks funds to pay mandatory rent or bills (warningMessage).
        /// </summary>
        public static event Action<string> OnRentWarningTriggered;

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

            LoadBills();
        }

        private void OnEnable()
        {
            ShiftManager.OnDayAdvanced += HandleDayAdvanced;
            ShiftManager.OnShiftCompleted += HandleShiftCompleted;
        }

        private void OnDisable()
        {
            ShiftManager.OnDayAdvanced -= HandleDayAdvanced;
            ShiftManager.OnShiftCompleted -= HandleShiftCompleted;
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
            int currentDay = ShiftManager.Instance != null ? ShiftManager.Instance.CurrentDay : 1;

            // Generate Day 1 bills if not already generated
            if (lastGeneratedDay < currentDay || activeBills.Count == 0)
            {
                GenerateDailyBills(currentDay);
            }

            CheckRentAffordability();
        }

        private void HandleDayAdvanced(int newDay)
        {
            GenerateDailyBills(newDay);
            CheckRentAffordability();
        }

        private void HandleShiftCompleted()
        {
            // Bills auto-settle during ShiftManager.EndShift() (DoomBank app is hidden).
            if (TotalUnpaidDebt > 0f)
            {
                Debug.Log($"<color=#38BDF8>[BillsManager]</color> Quota reached. Tonight's pending bills (€{TotalUnpaidDebt:F2}) will auto-deduct at End of Shift.");
            }
        }

        /// <summary>
        /// Pure schedule helper: true when weekly rent is due on the given day (Day 7, 14, 21...).
        /// </summary>
        public static bool IsRentDueOnDay(int day, int intervalDays)
        {
            int safeDay = Mathf.Max(1, day);
            if (intervalDays <= 1) return true;
            return safeDay >= intervalDays && safeDay % intervalDays == 0;
        }

        /// <summary>
        /// Pure schedule helper: days remaining until the next rent day (0 if rent is due today).
        /// </summary>
        public static int CalculateDaysUntilNextRent(int day, int intervalDays)
        {
            int safeDay = Mathf.Max(1, day);
            if (intervalDays <= 1) return 0;
            int rem = safeDay % intervalDays;
            return rem == 0 ? 0 : intervalDays - rem;
        }

        /// <summary>
        /// Pure schedule helper: calculates the raw total bills generated for a specific working day.
        /// </summary>
        public static float CalculateBillsForDay(int day, float loanCost, float parkingCost, float rampPerDay, float rent, int intervalDays)
        {
            int safeDay = Mathf.Max(1, day);
            float ramp = Mathf.Max(0f, (safeDay - 1) * rampPerDay);
            float total = Mathf.Max(0f, loanCost) + Mathf.Max(0f, parkingCost) + ramp;
            if (IsRentDueOnDay(safeDay, intervalDays))
            {
                total += Mathf.Max(0f, rent);
            }
            return total;
        }

        public int GetDaysUntilNextRent(int day) => CalculateDaysUntilNextRent(day, weeklyIntervalDays);
        public bool IsRentDueToday(int day) => IsRentDueOnDay(day, weeklyIntervalDays);
        public float CalculateTotalForDay(int day) => CalculateBillsForDay(day, carLoanCost, parkingFineCost, dailyCostRamp, rentCost, weeklyIntervalDays);

        /// <summary>
        /// Generates the daily and weekly expenses for the specified working day.
        /// Already-paid bills from previous days are cleared, and unpaid bills stack
        /// with a disclosed late fee instead of creating duplicate entries.
        /// </summary>
        public void GenerateDailyBills(int day)
        {
            if (lastGeneratedDay >= day && activeBills.Count > 0)
            {
                return;
            }

            lastGeneratedDay = day;

            // Clear previously paid bills so only active/unpaid items remain
            activeBills.RemoveAll(b => b.IsPaid);

            bool isWeeklyDue = IsRentDueOnDay(day, weeklyIntervalDays);

            if (isWeeklyDue)
            {
                AddOrStackBill($"rent_d{day}", "Studio Apartment Rent", rentCost,
                    "Cardboard walls, radiator screams in D minor. Weekly rent due.", BillCategory.Rent, day, isMandatory: true);
            }

            AddOrStackBill($"parking_d{day}", "Sidewalk Parking Fine", parkingFineCost,
                "Parked on the curb outside 'Taco Apocalypse'. City extortion.", BillCategory.Fine, day);

            AddOrStackBill($"loan_d{day}", "Clunker Car Loan Interest", carLoanCost,
                "1998 Shitbox interest payment to Uncle Vlad. Don't be late.", BillCategory.Loan, day);

            float rampCost = Mathf.Max(0f, (Mathf.Max(1, day) - 1) * dailyCostRamp);
            if (rampCost > 0f)
            {
                AddOrStackBill($"living_d{day}", "Fuel & Living Upkeep", rampCost,
                    $"Daily city fuel, insurance and rising street costs (Day {day}).", BillCategory.Utility, day);
            }

            SaveBills();

            Debug.Log($"<color=#38BDF8>[BillsManager]</color> Processed bills for Day {day} (Rent due: {isWeeklyDue}). Total pending debt: \u20AC{TotalUnpaidDebt:F2}");

            OnBillsUpdated?.Invoke();
        }

        /// <summary>
        /// Marks all active bills as paid after ShiftManager.EndShift() automatically deducts
        /// the (possibly Tax Write-Off discounted) total from WalletManager.
        /// </summary>
        public void MarkAllBillsPaid()
        {
            bool changed = false;
            for (int i = 0; i < activeBills.Count; i++)
            {
                if (!activeBills[i].IsPaid)
                {
                    activeBills[i].MarkAsPaid();
                    changed = true;
                }
            }

            if (changed)
            {
                SaveBills();
                OnBillsUpdated?.Invoke();
            }
        }

        private void AddOrStackBill(string id, string title, float cost, string description, BillCategory category, int day, bool isMandatory = false)
        {
            for (int i = 0; i < activeBills.Count; i++)
            {
                if (!activeBills[i].IsPaid && activeBills[i].Title == title)
                {
                    activeBills[i].StackCharge(cost, latePaymentFee, day);
                    return;
                }
            }

            activeBills.Add(new BillItem(id, title, cost, description, category, day, isMandatory));
        }

        /// <summary>
        /// Pays an individual bill if player has sufficient funds in WalletManager.
        /// </summary>
        public bool PayBill(BillItem bill)
        {
            if (bill == null || bill.IsPaid) return false;

            if (WalletManager.Instance == null)
            {
                Debug.LogError("<color=red>[BillsManager]</color> WalletManager.Instance is null! Cannot pay bill.");
                return false;
            }

            if (!WalletManager.Instance.CanAfford(bill.Cost))
            {
                string msg = $"Insufficient funds to pay '{bill.Title}' (\u20AC{bill.Cost:F2})!";
                Debug.LogWarning($"<color=yellow>[BillsManager]</color> {msg}");
                OnRentWarningTriggered?.Invoke(msg);
                return false;
            }

            if (WalletManager.Instance.DeductFunds(bill.Cost))
            {
                bill.MarkAsPaid();
                SaveBills();
                Debug.Log($"<color=green>[BillsManager]</color> Paid bill '{bill.Title}' for \u20AC{bill.Cost:F2}. Remaining Debt: \u20AC{TotalUnpaidDebt:F2}");

                OnBillPaid?.Invoke(bill, TotalUnpaidDebt);
                OnBillsUpdated?.Invoke();
                return true;
            }

            return false;
        }

        /// <summary>
        /// Pays all currently pending unpaid bills in bulk.
        /// If player cannot afford all, pays as many as possible starting with mandatory rent.
        /// </summary>
        public bool PayAllBills()
        {
            if (WalletManager.Instance == null) return false;

            float debt = TotalUnpaidDebt;
            if (debt <= 0f) return true;

            // Sort so mandatory rent gets paid first
            var pending = new List<BillItem>();
            for (int i = 0; i < activeBills.Count; i++)
            {
                if (!activeBills[i].IsPaid) pending.Add(activeBills[i]);
            }

            pending.Sort((a, b) => b.IsMandatory.CompareTo(a.IsMandatory));

            bool anyPaid = false;
            for (int i = 0; i < pending.Count; i++)
            {
                var bill = pending[i];
                if (WalletManager.Instance.CanAfford(bill.Cost))
                {
                    if (WalletManager.Instance.DeductFunds(bill.Cost))
                    {
                        bill.MarkAsPaid();
                        anyPaid = true;
                    }
                }
            }

            if (anyPaid)
            {
                SaveBills();
                OnBillsUpdated?.Invoke();
            }

            if (TotalUnpaidDebt > 0f)
            {
                string msg = $"Not enough funds to clear all bills! Remaining debt: \u20AC{TotalUnpaidDebt:F2}";
                Debug.LogWarning($"<color=yellow>[BillsManager]</color> {msg}");
                OnRentWarningTriggered?.Invoke(msg);
                return false;
            }

            Debug.Log("<color=green>[BillsManager]</color> ðŸ’¸ Successfully paid all pending bills!");
            return true;
        }

        /// <summary>
        /// Checks whether the player has enough funds to pay their mandatory studio apartment rent.
        /// Triggers warning notification on the phone if lacking funds.
        /// </summary>
        public void CheckRentAffordability()
        {
            BillItem unpaidRent = null;
            for (int i = 0; i < activeBills.Count; i++)
            {
                if (!activeBills[i].IsPaid && activeBills[i].IsMandatory && activeBills[i].Category == BillCategory.Rent)
                {
                    unpaidRent = activeBills[i];
                    break;
                }
            }
            if (unpaidRent == null) return;

            float walletBalance = WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f;
            if (walletBalance < unpaidRent.Cost)
            {
                string warning = $"URGENT: Insufficient funds for Studio Apartment Rent (\u20AC{unpaidRent.Cost:F2})! Eviction notice pending!";
                Debug.LogWarning($"<color=#F87171>[BillsManager]</color> {warning}");
                OnRentWarningTriggered?.Invoke(warning);
            }
        }

        // -------------------------------------------------------------------------
        // Persistence
        // -------------------------------------------------------------------------
        public void SaveBills()
        {
            var data = new BillsSaveData { bills = activeBills };
            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(PREF_BILLS_DATA, json);
            PlayerPrefs.SetInt(PREF_LAST_GENERATED_DAY, lastGeneratedDay);
            PlayerPrefs.Save();
        }

        public void LoadBills()
        {
            lastGeneratedDay = PlayerPrefs.GetInt(PREF_LAST_GENERATED_DAY, 0);

            if (PlayerPrefs.HasKey(PREF_BILLS_DATA))
            {
                string json = PlayerPrefs.GetString(PREF_BILLS_DATA);
                try
                {
                    var data = JsonUtility.FromJson<BillsSaveData>(json);
                    if (data != null && data.bills != null)
                    {
                        activeBills = data.bills;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[BillsManager] Failed to parse saved bills: {ex.Message}");
                }
            }

            activeBills = new List<BillItem>();
        }

        [ContextMenu("Debug: Advance Day (Generate Next Day Bills)")]
        public void DebugAdvanceDay()
        {
            GenerateDailyBills(lastGeneratedDay + 1);
            CheckRentAffordability();
        }

        [ContextMenu("Reset Bills Data")]
        public void ResetBills()
        {
            PlayerPrefs.DeleteKey(PREF_BILLS_DATA);
            PlayerPrefs.DeleteKey(PREF_LAST_GENERATED_DAY);
            PlayerPrefs.Save();

            activeBills.Clear();
            lastGeneratedDay = 0;
            Debug.Log("<color=#EF4444>[BillsManager]</color> Reset bills data.");
            OnBillsUpdated?.Invoke();
        }
    }
}
