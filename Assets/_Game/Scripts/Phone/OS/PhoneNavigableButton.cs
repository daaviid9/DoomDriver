using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoomDriver.Phone
{
    /// <summary>
    /// Lightweight adapter that makes any Unity UI Button on the phone screen
    /// navigable via PhoneInputNavigator (WASD / Arrow keys / Enter / Space)
    /// and synchronized with mouse hover.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class PhoneNavigableButton : MonoBehaviour, IPhoneNavigable, IPointerEnterHandler
    {
        [SerializeField] private float focusedScale = PhoneUIStyle.FOCUSED_SCALE;
        [SerializeField] private float scaleSpeed = PhoneUIStyle.SCALE_SPEED;

        public event Action<IPhoneNavigable> OnHovered;

        private Button button;
        private Outline outline;
        private Vector3 baseScale = Vector3.one;
        private Vector3 targetScale = Vector3.one;
        private bool isFocused;
        private bool initialized;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void OnDisable()
        {
            isFocused = false;
            if (initialized)
            {
                transform.localScale = baseScale;
                targetScale = baseScale;
            }
        }

        private void Update()
        {
            if (!initialized) return;

            if ((transform.localScale - targetScale).sqrMagnitude > 0.00001f)
            {
                transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * scaleSpeed);
            }
        }

        public void SetFocused(bool focused)
        {
            InitializeIfNeeded();
            isFocused = focused;
            targetScale = isFocused ? baseScale * focusedScale : baseScale;

            if (outline != null)
            {
                outline.effectDistance = isFocused ? PhoneUIStyle.ButtonOutlineFocused : PhoneUIStyle.ButtonOutlineNormal;
                outline.effectColor = isFocused ? PhoneUIStyle.Indigo : PhoneUIStyle.ButtonOutline;
            }
        }

        public void Select()
        {
            InitializeIfNeeded();
            if (button != null && button.interactable && isActiveAndEnabled)
            {
                button.onClick.Invoke();
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (isActiveAndEnabled && button != null && button.interactable)
            {
                OnHovered?.Invoke(this);
            }
        }

        private void InitializeIfNeeded()
        {
            if (initialized) return;

            button = GetComponent<Button>();
            outline = GetComponent<Outline>();
            baseScale = transform.localScale;
            if (baseScale == Vector3.zero) baseScale = Vector3.one;
            targetScale = baseScale;
            initialized = true;
        }
    }
}
