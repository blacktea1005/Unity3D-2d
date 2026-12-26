using System.Collections;
using UnityEngine;

/// <summary>
/// 階段 6/7 輕量音效管理單例（掛載於 SampleScene_3D 常駐物件）：
/// - 內含 2 個 AudioSource：ambientSource 負責循環環境音（amb_dark_table），sfxSource 負責全部 SFX PlayOneShot。
/// - 支援主音量與靜音切換（透過 PlayerPrefs 持久化），連發短音效（發牌、翻牌、籌碼）自動套用 ±0.05 隨機音高微調。
/// - 所有公開方法皆具完整空值與靜音保護，任何 AudioClip 或 AudioSource 留空時安全靜默不報錯。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    private const string PrefKeyMasterVolume = "BTS_Audio_MasterVolume";
    private const string PrefKeyMuted = "BTS_Audio_Muted";

    [Header("Audio Sources")]
    [SerializeField] private AudioSource ambientSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Ambient Clip (Assets/Audio/)")]
    [SerializeField] private AudioClip ambDarkTable;

    [Header("SFX Clips (Assets/Audio/)")]
    [SerializeField] private AudioClip sfxBellChime;
    [SerializeField] private AudioClip sfxCandleOut;
    [SerializeField] private AudioClip sfxCardDeal;
    [SerializeField] private AudioClip sfxCardFlip;
    [SerializeField] private AudioClip sfxChipClink;
    [SerializeField] private AudioClip sfxClothWipe;
    [SerializeField] private AudioClip sfxInkSplash;
    [SerializeField] private AudioClip sfxRaiseFlame;
    [SerializeField] private AudioClip sfxShowdownBoom1;
    [SerializeField] private AudioClip sfxShowdownBoom2;

    [Header("Mix & Pitch Settings")]
    [SerializeField, Range(0f, 1f)] private float ambientBaseVolume = 0.38f;
    [SerializeField, Range(0f, 1f)] private float sfxBaseVolume = 0.85f;
    [SerializeField, Range(0f, 0.15f)] private float rapidSfxPitchJitter = 0.05f;

    public float MasterVolume { get; private set; } = 1f;
    public bool IsMuted { get; private set; }

    private Coroutine ambientFadeRoutine;
    private float currentAmbientFactor;
    private float lastChipClinkTime = -10f;
    private float lastClothWipeTime = -10f;
    private float lastCandleOutTime = -10f;

    public bool HasAllClipsBound =>
        ambDarkTable != null &&
        sfxBellChime != null &&
        sfxCandleOut != null &&
        sfxCardDeal != null &&
        sfxCardFlip != null &&
        sfxChipClink != null &&
        sfxClothWipe != null &&
        sfxInkSplash != null &&
        sfxRaiseFlame != null &&
        sfxShowdownBoom1 != null &&
        sfxShowdownBoom2 != null;

    public bool HasValidSources => ambientSource != null && sfxSource != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyMasterVolume, 1f));
        IsMuted = PlayerPrefs.GetInt(PrefKeyMuted, 0) == 1;

        ConfigureSources();
    }

    private void Start()
    {
        PlayAmbientTable(1.2f);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void ConfigureSources()
    {
        if (ambientSource != null)
        {
            ambientSource.loop = true;
            ambientSource.playOnAwake = false;
            ambientSource.spatialBlend = 0f;
            ambientSource.volume = 0f;
        }

        if (sfxSource != null)
        {
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 1f;
        }
    }

    #region Volume & Mute (PlayerPrefs)

    public void SetMasterVolume(float volume)
    {
        MasterVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeyMasterVolume, MasterVolume);
        PlayerPrefs.Save();
        ApplyCurrentAmbientVolume();
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        PlayerPrefs.SetInt(PrefKeyMuted, IsMuted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyCurrentAmbientVolume();
    }

    public void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    private float EffectiveMaster => IsMuted ? 0f : MasterVolume;

    private void ApplyCurrentAmbientVolume()
    {
        if (ambientSource == null) return;
        ambientSource.volume = ambientBaseVolume * currentAmbientFactor * EffectiveMaster;
    }

    #endregion

    #region Ambient Loop

    public void PlayAmbientTable(float fadeSeconds = 1.2f)
    {
        if (ambientSource == null || ambDarkTable == null) return;

        if (ambientSource.clip != ambDarkTable)
        {
            ambientSource.clip = ambDarkTable;
        }

        if (!ambientSource.isPlaying)
        {
            currentAmbientFactor = 0f;
            ambientSource.volume = 0f;
            ambientSource.Play();
        }

        StartAmbientFade(1f, fadeSeconds);
    }

    public void StopAmbientTable(float fadeSeconds = 0.6f)
    {
        if (ambientSource == null) return;
        StartAmbientFade(0f, fadeSeconds, stopAtZero: true);
    }

    private void StartAmbientFade(float targetFactor, float duration, bool stopAtZero = false)
    {
        if (ambientFadeRoutine != null)
        {
            StopCoroutine(ambientFadeRoutine);
            ambientFadeRoutine = null;
        }

        if (!gameObject.activeInHierarchy || duration <= 0.01f)
        {
            currentAmbientFactor = targetFactor;
            ApplyCurrentAmbientVolume();
            if (stopAtZero && targetFactor <= 0.001f && ambientSource != null)
            {
                ambientSource.Stop();
            }
            return;
        }

        ambientFadeRoutine = StartCoroutine(FadeAmbientCoroutine(targetFactor, duration, stopAtZero));
    }

    private IEnumerator FadeAmbientCoroutine(float targetFactor, float duration, bool stopAtZero)
    {
        float startFactor = currentAmbientFactor;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            currentAmbientFactor = Mathf.Lerp(startFactor, targetFactor, t);
            ApplyCurrentAmbientVolume();
            yield return null;
        }

        currentAmbientFactor = targetFactor;
        ApplyCurrentAmbientVolume();
        if (stopAtZero && targetFactor <= 0.001f && ambientSource != null)
        {
            ambientSource.Stop();
        }
        ambientFadeRoutine = null;
    }

    #endregion

    #region Public SFX APIs

    public void PlayCardDeal()
    {
        PlaySfxInternal(sfxCardDeal, volumeScale: 0.90f, applyPitchJitter: true);
    }

    public void PlayCardFlip()
    {
        PlaySfxInternal(sfxCardFlip, volumeScale: 0.92f, applyPitchJitter: true);
    }

    public void PlayChipClink()
    {
        if (Time.unscaledTime - lastChipClinkTime < 0.06f) return;
        lastChipClinkTime = Time.unscaledTime;
        PlaySfxInternal(sfxChipClink, volumeScale: 0.88f, applyPitchJitter: true);
    }

    public void PlayBellChime()
    {
        PlaySfxInternal(sfxBellChime, volumeScale: 0.95f, applyPitchJitter: false);
    }

    public void PlayRaiseFlame()
    {
        PlaySfxInternal(sfxRaiseFlame, volumeScale: 1.0f, applyPitchJitter: false);
    }

    public void PlayCandleOut()
    {
        if (Time.unscaledTime - lastCandleOutTime < 0.08f) return;
        lastCandleOutTime = Time.unscaledTime;
        PlaySfxInternal(sfxCandleOut, volumeScale: 0.96f, applyPitchJitter: false);
    }

    public void PlayInkSplash()
    {
        PlaySfxInternal(sfxInkSplash, volumeScale: 0.95f, applyPitchJitter: false);
    }

    public void PlayClothWipe()
    {
        if (Time.unscaledTime - lastClothWipeTime < 0.08f) return;
        lastClothWipeTime = Time.unscaledTime;
        PlaySfxInternal(sfxClothWipe, volumeScale: 0.95f, applyPitchJitter: false);
    }

    public void PlayShowdownBoom(bool isHeavy)
    {
        AudioClip clip = isHeavy
            ? (sfxShowdownBoom2 != null ? sfxShowdownBoom2 : sfxShowdownBoom1)
            : (sfxShowdownBoom1 != null ? sfxShowdownBoom1 : sfxShowdownBoom2);
        PlaySfxInternal(clip, volumeScale: isHeavy ? 1.0f : 0.90f, applyPitchJitter: false);
    }

    private void PlaySfxInternal(AudioClip clip, float volumeScale, bool applyPitchJitter)
    {
        if (sfxSource == null || clip == null || IsMuted || MasterVolume <= 0.001f)
        {
            return;
        }

        sfxSource.pitch = applyPitchJitter
            ? 1f + Random.Range(-rapidSfxPitchJitter, rapidSfxPitchJitter)
            : 1f;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(sfxBaseVolume * volumeScale * EffectiveMaster));
    }

    #endregion
}
