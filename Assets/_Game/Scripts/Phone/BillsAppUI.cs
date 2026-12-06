using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DoomDriver.Economy;

namespace DoomDriver.Phone
{
    /// <summary>
    /// UI controller for the "Doom Bank / Bills & Debts" app on the smartphone screen.
    /// Displays list of pending bills, total daily debt, allows paying individual bills
    /// or paying all via "Pay All" button, and shows warning notifications when funds are lacking.
    /// </summary>
    public class BillsAppUI : MonoBehaviour
    {
        [Header("UI References")]
        [Tooltip("Container Transform where BillCardView items are instantiated")]
        [SerializeField] private Transform billsContainer;

        [Tooltip("Prefab for an individual bill card")]
        [SerializeField] private GameObject billCardPrefab;

        [Tooltip("Text displaying total accumulated unpaid debt (e.g. 'â‚¬ 90.00')")]
        [SerializeField] private TMP_Text totalDebtText;

        [Tooltip("Text displaying count of pending bills (e.g. '4 UNPAID')")]
        [SerializeField] private TMP_Text unpaidCountText;

        [Header("Action Buttons")]
        [Tooltip("Button that pays all pending bills from wallet")]
        [SerializeField] private Button payAllButton;

        [Tooltip("Text on the Pay All button")]
        [SerializeField] private TMP_Text payAllButtonText;

        [Header("Notification / Warning Banner")]
        [Tooltip("Root GameObject of the rent warning banner")]
        [SerializeField] private GameObject warningBannerObject;

        [Tooltip("Text message inside the warning banner")]
        [SerializeField] private TMP_Text warningBannerText;

        [Header("Top Bar")]
        [Tooltip("Optional reference to AppTopBar for title and back navigation")]
        [SerializeField] private AppTopBar topBar;

        [Header("Navigation Integration")]
        [Tooltip("Reference to PhoneInputNavigator")]
        [SerializeField] private PhoneInputNavigator navigator;

        public IReadOnlyList<BillCardView> CardViews => cardViews;

        private readonly List<BillCardView> cardViews = new List<BillCardView>();

        private void Awake()
        {
            AutoResolve();

            if (payAllButton != null)
            {
                payAllButton.onClick.RemoveListener(HandlePayAllClicked);
                payAllButton.onClick.AddListener(HandlePayAllClicked);
            }
        }

        private void OnEnable()
        {
            BillsManager.OnBillsUpdated += RefreshBillsUI;
            BillsManager.OnRentWarningTriggered += ShowWarningBanner;
            WalletManager.OnBalanceChanged += HandleBalanceChanged;

            RefreshBillsUI();
        }

        private void OnDisable()
        {
            BillsManager.OnBillsUpdated -= RefreshBillsUI;
            BillsManager.OnRentWarningTriggered -= ShowWarningBanner;
            WalletManager.OnBalanceChanged -= HandleBalanceChanged;
        }

        private void Start()
        {
            RefreshBillsUI();
        }

        private void AutoResolve()
        {
            if (billsContainer == null)
            {
                var found = transform.Find("BillsContainer") ?? transform.Find("ScrollRect/BillsContainer") ?? transform.Find("Content");
                if (found != null) billsContainer = found;
                else billsContainer = transform;
            }

            if (navigator == null)
            {
                navigator = GetComponentInParent<PhoneInputNavigator>() ?? FindObjectOfType<PhoneInputNavigator>();
            }

            if (topBar == null)
            {
                topBar = GetComponentInChildren<AppTopBar>();
            }

            if (warningBannerObject == null)
            {
                var warn = transform.Find("WarningBanner") ?? transform.Find("EvictionWarning");
                if (warn != null)
                {
                    warningBannerObject = warn.gameObject;
                    if (warningBannerText == null) warningBannerText = warn.GetComponentInChildren<TMP_Text>();
                }
            }
        }

        /// <summary>
        /// Populates the list of bills from BillsManager.
        /// </summary>
        public void RefreshBillsUI()
        {
            AutoResolve();

            var mgr = BillsManager.Instance;
            if (mgr == null) return;

            var bills = mgr.ActiveBills;

            // Update Debt Header Metrics
            float debt = mgr.TotalUnpaidDebt;
            int unpaidCount = mgr.UnpaidBillsCount;

            if (totalDebtText != null)
            {
                totalDebtText.text = $"\u20AC {debt:F2}";
                totalDebtText.color = debt > 0f ? new Color(0.96f, 0.25f, 0.37f, 1f) : new Color(0.20f, 0.83f, 0.60f, 1f);
            }

            if (unpaidCountText != null)
            {
                unpaidCountText.text = unpaidCount > 0 ? $"{unpaidCount} UNPAID" : "ALL SETTLED";
            }

            if (payAllButton != null)
            {
                payAllButton.interactable = unpaidCount > 0;
            }

            if (payAllButtonText != null)
            {
                payAllButtonText.text = unpaidCount > 0 ? $"PAY ALL (\u20AC{debt:F2})" : "ALL PAID";
            }

            // Populate cards
            if (billsContainer != null && billCardPrefab != null)
            {
                // Clear existing
                for (int i = billsContainer.childCount - 1; i >= 0; i--)
                {
                    Destroy(billsContainer.GetChild(i).gameObject);
                }
                cardViews.Clear();

                for (int i = 0; i < bills.Count; i++)
                {
                    var bill = bills[i];
                    GameObject obj = Instantiate(billCardPrefab, billsContainer);
                    obj.name = $"BillCard_{bill.Id}";

                    var view = obj.GetComponent<BillCardView>();
                    if (view == null) view = obj.AddComponent<BillCardView>();

                    view.Setup(bill);
                    cardViews.Add(view);
                }
            }
            else
            {
                // If cards exist directly in scene/prefab hierarchy, update existing
                var existingViews = GetComponentsInChildren<BillCardView>(true);
                for (int i = 0; i < existingViews.Length; i++)
                {
                    if (i < bills.Count)
                    {
                        existingViews[i].gameObject.SetActive(true);
                        existingViews[i].Setup(bills[i]);
                    }
                    else
                    {
                        existingViews[i].gameObject.SetActive(false);
                    }
                }
            }

            // Register with PhoneInputNavigator if BillsApp is the open screen
            if (navigator != null && PhoneOSController.Instance != null && PhoneOSController.Instance.CurrentScreen == PhoneScreen.BillsApp)
            {
                if (cardViews.Count > 0)
                {
                    navigator.SetNavigableItems(cardViews, 0);
                }
            }
        }

        private void HandlePayAllClicked()
        {
            if (BillsManager.Instance != null)
            {
                BillsManager.Instance.PayAllBills();
            }
        }

        private void HandleBalanceChanged(float newBalance)
        {
            // If player was lacking rent funds and just earned enough, hide warning banner
            if (BillsManager.Instance != null && !BillsManager.Instance.HasUnpaidMandatoryRent)
            {
                HideWarningBanner();
            }
        }

        private Coroutine hideWarningCoroutine;

        public void ShowWarningBanner(string message)
        {
            if (warningBannerObject != null)
            {
                warningBannerObject.SetActive(true);
            }

            if (warningBannerText != null)
            {
                warningBannerText.text = message;
            }

            // Play phone notification alert sound if available
            var notif = FindFirstObjectByType<NotificationManager>();
            if (notif != null && notif.audioSource != null && notif.notificationClips != null && notif.notificationClips.Length > 0)
            {
                notif.audioSource.PlayOneShot(notif.notificationClips[0]);
            }

            if (hideWarningCoroutine != null) StopCoroutine(hideWarningCoroutine);
            hideWarningCoroutine = StartCoroutine(HideWarningAfterDelay(2.5f));
        }

        private System.Collections.IEnumerator HideWarningAfterDelay(float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            HideWarningBanner();
            hideWarningCoroutine = null;
        }

        public void HideWarningBanner()
        {
            if (warningBannerObject != null)
            {
                warningBannerObject.SetActive(false);
            }
        }
    }
}
