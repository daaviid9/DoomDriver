using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using DoomDriver.Phone;

namespace DoomDriver.Economy
{
    /// <summary>
    /// Displays an individual bill card in the Bills App list.
    /// Implements IPhoneNavigable so PhoneInputNavigator can highlight and pay it via keyboard / mouse.
    /// </summary>
    public class BillCardView : MonoBehaviour, IPhoneNavigable, IPointerEnterHandler, IPointerClickHandler
    {
        [Header("UI Elements")]
        [SerializeField] private TMP_Text titleText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text descriptionText;
        [SerializeField] private TMP_Text categoryText;
        [SerializeField] private TMP_Text statusBadgeText;
        [SerializeField] private Image statusBadgeImage;
        [SerializeField] private Button payButton;
        [SerializeField] private TMP_Text payButtonText;

        [Header("Status Colors")]
        [SerializeField] private Color unpaidColor = new Color(0.96f, 0.25f, 0.37f, 1f); // #F43F5E Coral red
        [SerializeField] private Color paidColor = new Color(0.20f, 0.83f, 0.60f, 1f);   // #34D399 Mint green
        [SerializeField] private Color mandatoryColor = new Color(0.96f, 0.62f, 0.04f, 1f); // #F59E0B Amber

        [Header("Focus Visual Settings")]
        [SerializeField] private float focusedScale = 1.03f;
        [SerializeField] private float scaleSpeed = 12f;
        [SerializeField] private Outline outline;
        [SerializeField] private Color focusedOutlineColor = new Color(1f, 1f, 1f, 0.9f);
        [SerializeField] private Color normalOutlineColor = new Color(0f, 0f, 0f, 0.35f);

        public event System.Action<IPhoneNavigable> OnHovered;
        public BillItem BoundBill => boundBill;

        private BillItem boundBill;
        private bool isFocused = false;
        private float currentScale = 1f;

        private void Awake()
        {
            AutoResolve();

            if (payButton != null)
            {
                payButton.onClick.RemoveListener(HandlePayClicked);
                payButton.onClick.AddListener(HandlePayClicked);
            }
        }

        private void AutoResolve()
        {
            if (outline == null) outline = GetComponent<Outline>() ?? GetComponentInChildren<Outline>();
            if (payButton == null) payButton = GetComponentInChildren<Button>();

            if (titleText == null)
            {
                var t = transform.Find("Title") ?? transform.Find("TitleText");
                if (t != null) titleText = t.GetComponent<TMP_Text>();
            }

            if (costText == null)
            {
                var t = transform.Find("Cost") ?? transform.Find("CostText") ?? transform.Find("Amount");
                if (t != null) costText = t.GetComponent<TMP_Text>();
            }

            if (descriptionText == null)
            {
                var t = transform.Find("Description") ?? transform.Find("DescText");
                if (t != null) descriptionText = t.GetComponent<TMP_Text>();
            }

            if (categoryText == null)
            {
                var t = transform.Find("Category") ?? transform.Find("CategoryText");
                if (t != null) categoryText = t.GetComponent<TMP_Text>();
            }

            if (payButtonText == null && payButton != null)
            {
                payButtonText = payButton.GetComponentInChildren<TMP_Text>();
            }
        }

        public void Setup(BillItem bill)
        {
            boundBill = bill;
            AutoResolve();

            if (boundBill == null) return;

            if (titleText != null)
            {
                string tag = boundBill.IsMandatory ? "[MANDATORY] " : "";
                titleText.text = $"{tag}{boundBill.Title}";
                if (boundBill.IsMandatory) titleText.color = mandatoryColor;
            }

            if (costText != null)
            {
                costText.text = $"-\u20AC{boundBill.Cost:F2}";
            }

            if (descriptionText != null)
            {
                descriptionText.text = boundBill.Description;
            }

            if (categoryText != null)
            {
                categoryText.text = boundBill.Category.ToString().ToUpper();
            }

            RefreshStatus();
        }

        public void RefreshStatus()
        {
            if (boundBill == null) return;

            bool paid = boundBill.IsPaid;

            if (payButton != null)
            {
                payButton.interactable = !paid;
            }

            if (payButtonText != null)
            {
                payButtonText.text = paid ? "PAID" : "PAY";
            }

            if (statusBadgeText != null)
            {
                statusBadgeText.text = paid ? "SETTLED" : (boundBill.IsMandatory ? "OVERDUE" : "UNPAID");
                statusBadgeText.color = paid ? paidColor : unpaidColor;
            }

            if (statusBadgeImage != null)
            {
                statusBadgeImage.color = paid ? paidColor : (boundBill.IsMandatory ? mandatoryColor : unpaidColor);
            }
        }

        private void Update()
        {
            float target = isFocused ? focusedScale : 1f;
            if (Mathf.Abs(currentScale - target) > 0.001f)
            {
                currentScale = Mathf.Lerp(currentScale, target, Time.unscaledDeltaTime * scaleSpeed);
                transform.localScale = Vector3.one * currentScale;
            }
        }

        public void SetFocused(bool focused)
        {
            isFocused = focused;
            if (outline != null)
            {
                outline.effectColor = focused ? focusedOutlineColor : normalOutlineColor;
            }
        }

        public void Select()
        {
            HandlePayClicked();
        }

        private void HandlePayClicked()
        {
            if (boundBill == null || boundBill.IsPaid) return;

            if (BillsManager.Instance != null)
            {
                bool success = BillsManager.Instance.PayBill(boundBill);
                if (success)
                {
                    RefreshStatus();
                }
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            OnHovered?.Invoke(this);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            Select();
        }
    }
}
