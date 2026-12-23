using UnityEngine;
using DoomDriver.Economy;

public class CameraShake : MonoBehaviour
{
    // Singleton - ensures other scripts can easily access the camera without searching
    public static CameraShake Instance { get; private set; }

    private Vector3 originalPos;
    private HandController phoneHand;
    private float impactRemaining;
    private float impactMagnitude;
    private bool wasShaking;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        originalPos = transform.localPosition;
        phoneHand = FindFirstObjectByType<HandController>();
    }

    public void Shake(float duration, float magnitude)
    {
        impactMagnitude = magnitude * GetPhoneMountStabilization();
        impactRemaining = Mathf.Max(0f, duration);
    }

    public void ShakeIfStronger(float duration, float magnitude)
    {
        float scaled = magnitude * GetPhoneMountStabilization();
        if (impactRemaining > 0f && impactMagnitude > scaled) return;
        impactMagnitude = scaled;
        impactRemaining = Mathf.Max(impactRemaining, Mathf.Max(0f, duration));
    }

    // Phone Mount upgrade damps the shake only while the player is looking at the phone.
    private float GetPhoneMountStabilization()
    {
        if (UpgradeManager.Instance == null) return 1f;
        if (phoneHand == null) phoneHand = FindFirstObjectByType<HandController>();
        return phoneHand != null && phoneHand.IsRaised ? UpgradeManager.Instance.PhoneShakeMultiplier : 1f;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        float activeImpact = 0f;
        if (impactRemaining > 0f)
        {
            activeImpact = impactMagnitude;
            impactRemaining -= Time.deltaTime;
            if (impactRemaining <= 0f)
            {
                impactRemaining = 0f;
                impactMagnitude = 0f;
            }
        }

        if (activeImpact > 0f)
        {
            float x = Random.Range(-1f, 1f) * activeImpact;
            float y = Random.Range(-1f, 1f) * activeImpact;
            transform.localPosition = new Vector3(originalPos.x + x, originalPos.y + y, originalPos.z);
            wasShaking = true;
        }
        else if (wasShaking)
        {
            transform.localPosition = originalPos;
            wasShaking = false;
        }
    }
}
