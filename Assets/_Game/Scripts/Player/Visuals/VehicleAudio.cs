using UnityEngine;

/// <summary>
/// Manages vehicle engine pitch, crash sound effects, tire screech, and smoke hissing.
/// Listens to events from VehicleHealth and VehicleMovement.
/// Strictly decoupled from movement, collision physics, and particle systems.
/// </summary>
public class VehicleAudio : MonoBehaviour
{
    [Header("Audio Sources")]
    [SerializeField] private AudioSource engineSource;
    [SerializeField] private AudioSource hissingSource;
    [SerializeField] private AudioSource screechSource;
    [Tooltip("Dedicated non-looping AudioSource for one-shot crash/curb SFX so engine pitch doesn't distort impacts.")]
    [SerializeField] private AudioSource sfxSource;

    [Header("Crash Audio Clips")]
    [SerializeField] private AudioClip crashLightClip;
    [SerializeField, Range(0f, 1f)] private float crashLightVolume = 0.8f;
    [SerializeField] private AudioClip crashHeavyClip;
    [SerializeField, Range(0f, 1f)] private float crashHeavyVolume = 1.0f;
    [Tooltip("Minimum damage required to trigger crashHeavyClip instead of crashLightClip.")]
    [SerializeField, Min(1)] private int heavyCrashDamageThreshold = 50;

    [Header("Crash Impact Scaling")]
    [SerializeField] private bool scaleCrashVolumeBySpeed = true;
    [SerializeField, Range(0.3f, 1f)] private float minSpeedCrashVolumeScale = 0.7f;
    [SerializeField] private Vector2 crashPitchJitter = new Vector2(0.95f, 1.05f);

    [Header("Engine Pitch Settings")]
    [SerializeField] private float minPitch = 0.8f;
    [SerializeField] private float maxPitch = 2.2f;

    private VehicleMovement movement;
    private VehicleHealth health;

    private void Awake()
    {
        if (movement == null) movement = GetComponent<VehicleMovement>();
        if (health == null) health = GetComponent<VehicleHealth>();

        if (sfxSource == null)
            Debug.LogWarning("[VehicleAudio] 'sfxSource' is not assigned; falling back to 'engineSource' for crash SFX.", this);
    }

    private void Start()
    {
        ResetAudio();

        if (movement != null)
        {
            movement.OnManeuveringStateChanged += HandleManeuveringStateChanged;
            movement.OnCurbContact += HandleCurbContact;
        }

        if (health != null)
        {
            health.OnDamageTaken += HandleDamageTaken;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted += ResetAudio;
            GameManager.Instance.OnOrderSelectionStarted += ResetAudio;
        }
    }

    private void OnDestroy()
    {
        if (movement != null)
        {
            movement.OnManeuveringStateChanged -= HandleManeuveringStateChanged;
            movement.OnCurbContact -= HandleCurbContact;
        }

        if (health != null)
        {
            health.OnDamageTaken -= HandleDamageTaken;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnDeliveryStarted -= ResetAudio;
            GameManager.Instance.OnOrderSelectionStarted -= ResetAudio;
        }
    }

    private void Update()
    {
        UpdateEngineAudio();
    }

    private float GetSpeedRatio()
    {
        if (WorldSpeedController.Instance == null)
            return 0f;

        float topSpeed = Mathf.Max(1f, WorldSpeedController.Instance.TopSpeed);
        return Mathf.Clamp01(WorldSpeedController.Instance.CurrentSpeed / topSpeed);
    }

    private void UpdateEngineAudio()
    {
        if (engineSource == null) return;

        float speedRatio = GetSpeedRatio();
        engineSource.pitch = Mathf.Lerp(minPitch, maxPitch, speedRatio);
        engineSource.volume = Mathf.Lerp(0.6f, 1.0f, speedRatio);
    }

    private void HandleManeuveringStateChanged(bool isManeuvering)
    {
        if (screechSource == null) return;

        bool isDriving = GameManager.Instance != null && GameManager.Instance.CurrentState == GameState.DeliveryActive;
        if (isManeuvering && isDriving)
        {
            if (!screechSource.isPlaying) screechSource.Play();
        }
        else
        {
            if (screechSource.isPlaying) screechSource.Stop();
        }
    }

    private void HandleCurbContact()
    {
        PlayCrashSfx(crashLightClip, crashLightVolume);
    }

    private void HandleDamageTaken(int dmg)
    {
        if (dmg >= heavyCrashDamageThreshold && crashHeavyClip != null)
        {
            PlayCrashSfx(crashHeavyClip, crashHeavyVolume);
        }
        else
        {
            PlayCrashSfx(crashLightClip, crashLightVolume);
        }
    }

    private void PlayCrashSfx(AudioClip clip, float baseVolume)
    {
        if (clip == null) return;

        AudioSource targetSource = sfxSource != null ? sfxSource : engineSource;
        if (targetSource == null) return;

        if (sfxSource != null)
        {
            float minJitter = Mathf.Min(crashPitchJitter.x, crashPitchJitter.y);
            float maxJitter = Mathf.Max(crashPitchJitter.x, crashPitchJitter.y);
            sfxSource.pitch = Random.Range(minJitter, maxJitter);
        }

        float speedScale = scaleCrashVolumeBySpeed
            ? Mathf.Lerp(minSpeedCrashVolumeScale, 1f, GetSpeedRatio())
            : 1f;

        targetSource.PlayOneShot(clip, Mathf.Clamp01(baseVolume) * speedScale);
    }

    public void SetHissing(bool hissing)
    {
        if (hissingSource == null) return;

        if (hissing)
        {
            if (!hissingSource.isPlaying)
            {
                hissingSource.loop = true;
                hissingSource.Play();
            }
        }
        else
        {
            if (hissingSource.isPlaying)
            {
                hissingSource.Stop();
            }
        }
    }

    public void ResetAudio()
    {
        if (hissingSource != null && hissingSource.isPlaying) hissingSource.Stop();
        if (screechSource != null && screechSource.isPlaying) screechSource.Stop();

        if (engineSource != null && !engineSource.isPlaying)
        {
            engineSource.Play();
        }
    }
}
