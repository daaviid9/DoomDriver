using UnityEngine;
using DoomDriver.UI;

public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Menu Music")]
    public AudioSource menuMusicSource;
    [SerializeField, Range(0f, 1f)] private float baseMenuMusicVolume = 0.6f;

    [Header("UI SFX (Optional)")]
    [SerializeField] private AudioSource uiSfxSource;
    [SerializeField] private AudioClip hoverClip;
    [SerializeField] private AudioClip clickClip;

    private AudioClip proceduralHoverClip;
    private AudioClip proceduralClickClip;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            EnsureUiSfxSource();
            ApplySavedVolumes();
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void ApplySavedVolumes()
    {
        AudioListener.volume = MenuAudioAndSaveService.MasterVolume;
        if (menuMusicSource != null)
        {
            menuMusicSource.volume = baseMenuMusicVolume * MenuAudioAndSaveService.MusicVolume;
        }
    }

    public void SetMasterVolume(float volume)
    {
        MenuAudioAndSaveService.MasterVolume = volume;
        AudioListener.volume = MenuAudioAndSaveService.MasterVolume;
    }

    public void SetMusicVolume(float volume)
    {
        MenuAudioAndSaveService.MusicVolume = volume;
        if (menuMusicSource != null)
        {
            menuMusicSource.volume = baseMenuMusicVolume * MenuAudioAndSaveService.MusicVolume;
        }
    }

    public void SetReelsVolume(float volume)
    {
        MenuAudioAndSaveService.ReelsVolume = volume;
    }

    public void PlayMenuMusic(bool play)
    {
        if (menuMusicSource == null) return;

        menuMusicSource.volume = baseMenuMusicVolume * MenuAudioAndSaveService.MusicVolume;
        if (play && !menuMusicSource.isPlaying) menuMusicSource.Play();
        else if (!play && menuMusicSource.isPlaying) menuMusicSource.Stop();
    }

    public void PlayUiHover()
    {
        EnsureUiSfxSource();
        AudioClip clip = hoverClip != null ? hoverClip : GetOrCreateTone(ref proceduralHoverClip, 520f, 0.035f, 0.12f);
        if (uiSfxSource != null && clip != null) uiSfxSource.PlayOneShot(clip, 0.5f);
    }

    public void PlayUiClick()
    {
        EnsureUiSfxSource();
        AudioClip clip = clickClip != null ? clickClip : GetOrCreateTone(ref proceduralClickClip, 760f, 0.055f, 0.2f);
        if (uiSfxSource != null && clip != null) uiSfxSource.PlayOneShot(clip, 0.65f);
    }

    private void EnsureUiSfxSource()
    {
        if (uiSfxSource != null) return;
        uiSfxSource = gameObject.AddComponent<AudioSource>();
        uiSfxSource.playOnAwake = false;
        uiSfxSource.ignoreListenerPause = true;
    }

    private static AudioClip GetOrCreateTone(ref AudioClip cache, float freqHz, float durationSec, float peakAmp)
    {
        if (cache != null) return cache;
        const int sampleRate = 22050;
        int samples = Mathf.Max(64, Mathf.RoundToInt(sampleRate * durationSec));
        float[] data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = (float)i / samples;
            float env = 1f - t;
            data[i] = Mathf.Sin(2f * Mathf.PI * freqHz * ((float)i / sampleRate)) * peakAmp * env;
        }
        cache = AudioClip.Create($"UI_Tone_{freqHz}", samples, 1, sampleRate, false);
        cache.SetData(data, 0);
        return cache;
    }
}
