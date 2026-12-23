using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Pure presentation (View) controller for the 4-state Workday / Shift panel on the Phone OS Home Screen.
    /// Switches between Start Shift, Ongoing, Bonus (Overtime), and End Shift panels based on ShiftManager & GameManager state.
    /// Reuses shared text arrays so identical fields across multiple panels can be bound cleanly in Inspector.
    /// </summary>
    public class ShiftPanelUI : MonoBehaviour
    {
        [Header("4 Shift State Panels")]
        [SerializeField] private GameObject startShiftPanel;
        [SerializeField] private GameObject ongoingPanel;
        [SerializeField] private GameObject bonusPanel;
        [SerializeField] private GameObject endShiftPanel;

        [Header("Shared Elements (Reused Across Panels)")]
        [Tooltip("Day labels on any/all panels (formatted as 'DAY x')")]
        [SerializeField] private TMP_Text[] dayTexts;

        [Tooltip("Shift earnings on Ongoing, Bonus, and End Shift panels (formatted as '+ x.xx€')")]
        [SerializeField] private TMP_Text[] shiftEarningsTexts;

        [Tooltip("Orders progress on Ongoing and Bonus panels (formatted as 'x/x ORDERS')")]
        [SerializeField] private TMP_Text[] ordersProgressTexts;

        [Tooltip("Daily bills on Start Shift and End Shift panels (formatted as '- x.xx€')")]
        [SerializeField] private TMP_Text[] dailyBillsTexts;

        [Tooltip("Overtime bonus on Start Shift and Bonus panels (formatted as '+x%')")]
        [SerializeField] private TMP_Text[] overtimeBonusTexts;

        [Header("Start Shift Panel")]
        [Tooltip("Target deliveries label (formatted as 'X DELIVERIES')")]
        [SerializeField] private TMP_Text startShiftDeliveriesText;
        [SerializeField] private Button startShiftButton;

        [Header("Ongoing Panel")]
        [Tooltip("Progress slider on the Ongoing Shift panel (maxValue = dailyQuota, value = deliveriesCompletedToday)")]
        [SerializeField] private Slider ongoingProgressSlider;

        [Header("Ongoing & Bonus Panels")]
        [Tooltip("Buttons on Ongoing and Bonus (Next Order) panels that open the Courier App")]
        [SerializeField] private Button[] openCourierAppButtons;

        [Header("Bonus (Overtime) Panel")]
        [Tooltip("Clock-out / End Shift button on the Bonus (Overtime) panel")]
        [SerializeField] private Button clockOutButton;
        [Tooltip("Optional label displaying remaining Overtime delivery slots (e.g. 'OVERTIME: 1/2 LEFT')")]
        [SerializeField] private TMP_Text overtimeSlotsText;

        [Header("End Shift Panel")]
        [Tooltip("Completed vs quota orders (formatted as 'x/y')")]
        [SerializeField] private TMP_Text endShiftOrdersText;

        [Tooltip("Net income after daily bills (formatted as '+x.xx€ NET' or '-x.xx€ NET')")]
        [SerializeField] private TMP_Text netIncomeText;

        [SerializeField] private Button advanceDayButton;
        [SerializeField] private TMP_Text advanceDayButtonText;

        [Header("Bankruptcy & Debt Warning")]
        [Tooltip("Optional warning badge container shown when WalletBalance < DailyBills (auto-created with PhoneUIStyle if empty).")]
        [SerializeField] private GameObject bankruptcyWarningBadge;
        [Tooltip("Text inside the bankruptcy warning badge.")]
        [SerializeField] private TMP_Text bankruptcyWarningText;
        [SerializeField] private Color debtWarningColor = new Color(0.957f, 0.247f, 0.369f, 1f);
        [SerializeField] private Color positiveIncomeColor = new Color(0.196f, 0.796f, 0.576f, 1f);

        private void Awake()
        {
            BindButtons();
            EnsureBankruptcyWarningBadge();
        }

        private void OnEnable()
        {
            ShiftManager.OnShiftStarted += HandleShiftStateChanged;
            ShiftManager.OnDeliveryCountChanged += HandleDeliveryCountChanged;
            ShiftManager.OnShiftEarningsChanged += HandleShiftEarningsChanged;
            ShiftManager.OnDayAdvanced += HandleDayAdvanced;
            WalletManager.OnBalanceChanged += HandleWalletBalanceChanged;
            DoomDriver.Economy.BillsManager.OnBillsUpdated += Refresh;

            SubscribeToGameManager();
            Refresh();
        }

        private void OnDisable()
        {
            ShiftManager.OnShiftStarted -= HandleShiftStateChanged;
            ShiftManager.OnDeliveryCountChanged -= HandleDeliveryCountChanged;
            ShiftManager.OnShiftEarningsChanged -= HandleShiftEarningsChanged;
            ShiftManager.OnDayAdvanced -= HandleDayAdvanced;
            WalletManager.OnBalanceChanged -= HandleWalletBalanceChanged;
            DoomDriver.Economy.BillsManager.OnBillsUpdated -= Refresh;

            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnNewRunStarted -= HandleShiftStateChanged;
            }
        }

        private void Start()
        {
            SubscribeToGameManager();
            Refresh();
        }

        private void SubscribeToGameManager()
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.OnGameStateChanged -= HandleGameStateChanged;
                GameManager.Instance.OnGameStateChanged += HandleGameStateChanged;
                GameManager.Instance.OnNewRunStarted -= HandleShiftStateChanged;
                GameManager.Instance.OnNewRunStarted += HandleShiftStateChanged;
            }
        }

        private void HandleShiftStateChanged() => Refresh();
        private void HandleDeliveryCountChanged(int delivered, int quota) => Refresh();
        private void HandleShiftEarningsChanged(float earnings) => Refresh();
        private void HandleDayAdvanced(int newDay) => Refresh();
        private void HandleGameStateChanged(GameState state) => Refresh();
        private void HandleWalletBalanceChanged(float newBalance) => Refresh();

        private void BindButtons()
        {
            if (startShiftButton != null)
            {
                EnsureNavigable(startShiftButton);
                startShiftButton.onClick.RemoveListener(OnStartShiftClicked);
                startShiftButton.onClick.AddListener(OnStartShiftClicked);
            }

            if (openCourierAppButtons != null)
            {
                foreach (var btn in openCourierAppButtons)
                {
                    if (btn == null) continue;
                    EnsureNavigable(btn);
                    btn.onClick.RemoveListener(OnOpenCourierAppClicked);
                    btn.onClick.AddListener(OnOpenCourierAppClicked);
                }
            }

            if (clockOutButton != null)
            {
                EnsureNavigable(clockOutButton);
                clockOutButton.onClick.RemoveListener(OnClockOutClicked);
                clockOutButton.onClick.AddListener(OnClockOutClicked);
            }

            if (advanceDayButton != null)
            {
                EnsureNavigable(advanceDayButton);
                advanceDayButton.onClick.RemoveListener(OnAdvanceDayClicked);
                advanceDayButton.onClick.AddListener(OnAdvanceDayClicked);
            }
        }

        private static void EnsureNavigable(Button btn)
        {
            if (btn != null && btn.GetComponent<IPhoneNavigable>() == null)
            {
                btn.gameObject.AddComponent<PhoneNavigableButton>();
            }
        }

        private void OnStartShiftClicked()
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.StartShift();
            }
            Refresh();
        }

        private void OnOpenCourierAppClicked()
        {
            if (PhoneOSController.Instance != null)
            {
                PhoneOSController.Instance.OpenScreen(PhoneScreen.CourierApp);
            }
        }

        private void OnClockOutClicked()
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.EndShift();
            }
            Refresh();
        }

        private void OnAdvanceDayClicked()
        {
            if (ShiftManager.Instance != null)
            {
                ShiftManager.Instance.AdvanceToNextDay();
            }
            Refresh();
        }

        /// <summary>
        /// Refreshes active panel visibility and updates all shared & specific UI text fields.
        /// </summary>
        public void Refresh()
        {
            var shift = ShiftManager.Instance;
            int day = shift != null ? shift.CurrentDay : 1;
            int delivered = shift != null ? shift.DeliveriesCompletedToday : 0;
            int quota = shift != null ? shift.DailyQuota : 3;
            float earnings = shift != null ? shift.ShiftEarnings : 0f;
            GameState? state = GameManager.Instance != null ? GameManager.Instance.CurrentState : (GameState?)null;
            bool isSummary = state == GameState.DaySummary;
            float bills = shift != null
                ? (isSummary ? shift.LastBillsPaid : shift.EffectiveDailyBills)
                : (DoomDriver.Economy.BillsManager.Instance != null
                    ? DoomDriver.Economy.BillsManager.Instance.TotalUnpaidDebt
                    : 25f);
            int bonusPercent = shift != null ? shift.OvertimeBonusPercent : 25;
            bool isShiftActive = shift != null && shift.IsShiftActive;
            bool isQuotaMet = shift != null && shift.IsQuotaMet;
            bool isOvertimeCapReached = shift != null && shift.IsOvertimeCapReached;

            // 1. Toggle active panel (RunGameOverCanvas sits on top as a full-screen overlay, so keep shift panels ready underneath)
            bool panelChanged = false;
            panelChanged |= SetPanelActive(startShiftPanel, !isSummary && !isShiftActive);
            panelChanged |= SetPanelActive(ongoingPanel, !isSummary && isShiftActive && !isQuotaMet);
            panelChanged |= SetPanelActive(bonusPanel, !isSummary && isShiftActive && isQuotaMet);
            panelChanged |= SetPanelActive(endShiftPanel, isSummary);

            // 2. Update shared fields
            int remainingOt = shift != null ? shift.RemainingOvertimeDeliveries : 0;
            int maxOt = shift != null ? shift.MaxOvertimeDeliveries : 2;

            SetTexts(dayTexts, $"DAY {day}");
            SetTexts(shiftEarningsTexts, $"+ {earnings.ToString("F2", CultureInfo.InvariantCulture)}€");
            SetTexts(ordersProgressTexts, isQuotaMet
                ? $"{quota}/{quota} • OT: {remainingOt}/{maxOt}"
                : $"{delivered}/{quota} ORDERS");
            SetTexts(dailyBillsTexts, $"- {bills.ToString("F2", CultureInfo.InvariantCulture)}€");
            SetTexts(overtimeBonusTexts, $"+{bonusPercent}%");

            if (overtimeSlotsText != null)
            {
                overtimeSlotsText.text = isOvertimeCapReached
                    ? $"OT: 0/{maxOt} (LIMIT)"
                    : $"OT: {remainingOt}/{maxOt}";
            }

            // Update Bankruptcy Risk & Debt warning badge whenever WalletBalance < DailyBills
            UpdateBankruptcyWarning(bills, isSummary);

            // Hide "Next Order" button once overtime cap (quota + 2) is reached so only Clock Out remains
            if (openCourierAppButtons != null)
            {
                for (int i = 0; i < openCourierAppButtons.Length; i++)
                {
                    if (openCourierAppButtons[i] != null)
                    {
                        openCourierAppButtons[i].gameObject.SetActive(!isOvertimeCapReached);
                    }
                }
            }

            // 3. Update Start Shift & Ongoing specific fields
            if (startShiftDeliveriesText != null)
            {
                startShiftDeliveriesText.text = $"{quota} DELIVERIES";
            }

            if (ongoingProgressSlider != null)
            {
                int safeQuota = Mathf.Max(1, quota);
                ongoingProgressSlider.minValue = 0f;
                ongoingProgressSlider.maxValue = safeQuota;
                ongoingProgressSlider.value = Mathf.Clamp(delivered, 0, safeQuota);
            }

            // 4. Update End Shift specific fields
            if (endShiftOrdersText != null)
            {
                endShiftOrdersText.text = $"{delivered}/{quota}";
            }

            if (netIncomeText != null)
            {
                float net = shift != null
                    ? (isSummary ? shift.ShiftEarnings - shift.LastBillsPaid : shift.NetShiftIncome)
                    : -bills;
                float walletBalance = WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f;

                if (walletBalance < 0f)
                {
                    netIncomeText.text = WalletManager.FormatBalance(walletBalance, includeDebtTag: false);
                    netIncomeText.color = debtWarningColor;
                }
                else
                {
                    string sign = net >= 0f ? "+" : "-";
                    netIncomeText.text = $"{sign}€{Mathf.Abs(net).ToString("F2", CultureInfo.InvariantCulture)} NET";
                    netIncomeText.color = net < 0f ? debtWarningColor : positiveIncomeColor;
                }
            }

            if (advanceDayButtonText != null)
            {
                advanceDayButtonText.text = $"Advance to Day {day + 1}";
            }

            // Re-sync Home Screen keyboard navigation whenever the active shift panel changes
            if (panelChanged && PhoneOSController.Instance != null && PhoneOSController.Instance.CurrentScreen == PhoneScreen.Home)
            {
                PhoneOSController.Instance.RefreshHomeNavigation(0);
            }
        }

        private void UpdateBankruptcyWarning(float dailyBills, bool isSummary)
        {
            EnsureBankruptcyWarningBadge();
            if (bankruptcyWarningBadge == null) return;

            float walletBalance = WalletManager.Instance != null ? WalletManager.Instance.Balance : 0f;
            bool atRisk = !isSummary && WalletManager.IsAtBankruptcyRisk(walletBalance, dailyBills);

            if (bankruptcyWarningBadge.activeSelf != atRisk)
            {
                bankruptcyWarningBadge.SetActive(atRisk);
            }

            if (atRisk && bankruptcyWarningText != null)
            {
                float shortfall = WalletManager.CalculateBankruptcyShortfall(walletBalance, dailyBills);
                string shortfallStr = shortfall.ToString("F2", CultureInfo.InvariantCulture);
                int currentDay = ShiftManager.Instance != null ? ShiftManager.Instance.CurrentDay : 1;
                string rentSuffix = string.Empty;
                if (DoomDriver.Economy.BillsManager.Instance != null)
                {
                    int daysToRent = DoomDriver.Economy.BillsManager.Instance.GetDaysUntilNextRent(currentDay);
                    rentSuffix = daysToRent == 0 ? " (incl. Rent!)" : $" • Rent in {daysToRent}d";
                }

                bankruptcyWarningText.text = walletBalance < 0f
                    ? $"DEBT {WalletManager.FormatBalance(walletBalance, false)}! Earn €{shortfallStr}{rentSuffix}"
                    : $"Bankruptcy Risk! Earn €{shortfallStr}{rentSuffix}";
                bankruptcyWarningText.color = debtWarningColor;
            }
        }

        private void EnsureBankruptcyWarningBadge()
        {
            if (bankruptcyWarningBadge != null) return;

            var style = PhoneUIStyle.Resolve(this);
            Transform targetParent = ResolveShiftCardsParent();

            GameObject badgeObj = new GameObject("BankruptcyWarningBadge", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badgeObj.transform.SetParent(targetParent, false);

            // Place directly below the shift card panels (and above the "YOUR APPS" section)
            int insertIndex = GetIndexAfterShiftPanels(targetParent);
            if (insertIndex >= 0)
            {
                badgeObj.transform.SetSiblingIndex(insertIndex);
            }

            LayoutElement layoutElem = badgeObj.GetComponent<LayoutElement>();
            layoutElem.preferredWidth = 460f;
            layoutElem.minHeight = 36f;
            layoutElem.preferredHeight = 40f;

            RectTransform rt = badgeObj.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(460f, 40f);

            Image bg = badgeObj.GetComponent<Image>();
            bg.color = PhoneUIStyle.NegativeLight;
            if (style.SmallRadius != null)
            {
                bg.sprite = style.SmallRadius;
                bg.type = Image.Type.Sliced;
            }
            bg.raycastTarget = false;

            GameObject txtObj = new GameObject("WarningText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(badgeObj.transform, false);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12f, 4f);
            txtRt.offsetMax = new Vector2(-12f, -4f);

            var tmp = txtObj.GetComponent<TextMeshProUGUI>();
            if (style.Font != null) tmp.font = style.Font;
            tmp.fontSize = 18f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = debtWarningColor;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = 18f;
            tmp.raycastTarget = false;

            bankruptcyWarningBadge = badgeObj;
            bankruptcyWarningText = tmp;
            bankruptcyWarningBadge.SetActive(false);
        }

        private Transform ResolveShiftCardsParent()
        {
            if (ongoingPanel != null && ongoingPanel.transform.parent != null)
                return ongoingPanel.transform.parent;
            if (startShiftPanel != null && startShiftPanel.transform.parent != null)
                return startShiftPanel.transform.parent;
            if (bonusPanel != null && bonusPanel.transform.parent != null)
                return bonusPanel.transform.parent;
            if (endShiftPanel != null && endShiftPanel.transform.parent != null)
                return endShiftPanel.transform.parent;
            return transform;
        }

        private int GetIndexAfterShiftPanels(Transform parent)
        {
            int maxIndex = -1;
            UpdateMaxSiblingIndex(startShiftPanel, parent, ref maxIndex);
            UpdateMaxSiblingIndex(ongoingPanel, parent, ref maxIndex);
            UpdateMaxSiblingIndex(bonusPanel, parent, ref maxIndex);
            UpdateMaxSiblingIndex(endShiftPanel, parent, ref maxIndex);
            return maxIndex >= 0 ? maxIndex + 1 : -1;
        }

        private static void UpdateMaxSiblingIndex(GameObject panel, Transform expectedParent, ref int maxIndex)
        {
            if (panel != null && panel.transform.parent == expectedParent)
            {
                int idx = panel.transform.GetSiblingIndex();
                if (idx > maxIndex) maxIndex = idx;
            }
        }

        private static bool SetPanelActive(GameObject panel, bool active)
        {
            if (panel != null && panel.activeSelf != active)
            {
                panel.SetActive(active);
                return true;
            }
            return false;
        }

        private static void SetTexts(TMP_Text[] texts, string value)
        {
            if (texts == null) return;
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].text = value;
                }
            }
        }
    }
}
