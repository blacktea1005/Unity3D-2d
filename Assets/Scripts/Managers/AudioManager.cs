using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 階段 6/7 雙軌平滑交叉淡化音效管理單例（掛載於 SampleScene_3D 常駐物件）：
/// - 雙循環軌：
///   1) ambientSource（探索／選單 BGM 軌）：播放 BGM_DarkTable（預設音量倍率 0.40）。
///   2) battleAmbientSource（打牌環境底噪軌）：播放 Ambient_BattleTable（若未指定則即時生成地窖共鳴＋燭火劈啪保底 AudioClip，預設音量倍率 0.35）。
/// - 單一 sfxSource：負責全部 10+1 核心 SFX PlayOneShot（連發短音效自動套用 ±0.05 隨機音高微調）。
/// - 支援主選單／地圖／商店／事件／結算 ⇄ 戰鬥雙軌平滑 Crossfade（1.1s），中途切換安全中斷不爆音不重疊。
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    public event Action OnAudioSettingsChanged;

    private const string PrefKeyMasterVolume = "BTS_Audio_MasterVolume";
    private const string PrefKeyBgmVolume = "BTS_Audio_BgmVolume";
    private const string PrefKeySfxVolume = "BTS_Audio_SfxVolume";
    private const string PrefKeyMuted = "BTS_Audio_Muted";

    public enum MusicTrackMode
    {
        None = 0,
        MenuBgm = 1,
        BattleAmbient = 2
    }

    [Header("Audio Sources")]
    [SerializeField] private AudioSource ambientSource;
    [SerializeField] private AudioSource battleAmbientSource;
    [SerializeField] private AudioSource sfxSource;

    [Header("Dual Loop Clips (Assets/Audio/)")]
    [SerializeField] private AudioClip ambDarkTable;
    [SerializeField] private AudioClip battleAmbientClip;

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

    [Header("Mix, Crossfade & Pitch Settings")]
    [SerializeField, Range(0f, 1f)] private float ambientBaseVolume = 0.40f;
    [SerializeField, Range(0f, 1f)] private float battleAmbientBaseVolume = 0.35f;
    [SerializeField, Range(0.2f, 3.0f)] private float crossfadeDuration = 1.0f;
    [SerializeField, Range(0f, 1f)] private float sfxBaseVolume = 0.85f;
    [SerializeField, Range(0f, 0.15f)] private float rapidSfxPitchJitter = 0.05f;

    public float MasterVolume { get; private set; } = 1f;
    public float BgmVolume { get; private set; } = 0.40f;
    public float SfxVolume { get; private set; } = 0.85f;
    public bool IsMuted { get; private set; }
    public bool HasAmbientClip => ambDarkTable != null;
    public float CrossfadeDuration => crossfadeDuration;
    public MusicTrackMode CurrentTrackMode { get; private set; } = MusicTrackMode.None;

    private Coroutine crossfadeRoutine;
    private float bgmFadeWeight = 1f;
    private float battleAmbientFadeWeight = 0f;
    private AudioClip proceduralBattleFallbackClip;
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

    public bool HasValidSources => ambientSource != null && battleAmbientSource != null && sfxSource != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyMasterVolume, 1f));
        BgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVolume, ambientBaseVolume));
        SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySfxVolume, sfxBaseVolume));
        IsMuted = PlayerPrefs.GetInt(PrefKeyMuted, 0) == 1;

        ConfigureSources();
    }

    private void Start()
    {
        // 開局預設平滑淡入探索／選單 BGM 軌
        if (CurrentTrackMode == MusicTrackMode.None)
        {
            CrossfadeToMenuBgm(0.8f);
        }
        OnAudioSettingsChanged?.Invoke();
    }

    private void OnDestroy()
    {
        if (proceduralBattleFallbackClip != null)
        {
            Destroy(proceduralBattleFallbackClip);
            proceduralBattleFallbackClip = null;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void ConfigureSources()
    {
        if (ambientSource != null)
        {
            if (ambDarkTable != null && ambientSource.clip != ambDarkTable)
            {
                ambientSource.clip = ambDarkTable;
            }
            ambientSource.loop = true;
            ambientSource.playOnAwake = true;
            ambientSource.spatialBlend = 0f;
            bgmFadeWeight = ambientSource.isPlaying ? 1f : 0f;
        }

        if (battleAmbientSource != null)
        {
            AudioClip battleClip = ResolveBattleAmbientClip();
            if (battleClip != null && battleAmbientSource.clip != battleClip)
            {
                battleAmbientSource.clip = battleClip;
            }
            battleAmbientSource.loop = true;
            battleAmbientSource.playOnAwake = false;
            battleAmbientSource.spatialBlend = 0f;
            battleAmbientSource.Stop();
            battleAmbientFadeWeight = 0f;
        }

        if (sfxSource != null)
        {
            sfxSource.loop = false;
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.volume = 1f;
        }

        ApplyCurrentAmbientVolume();
    }

    #region Volume & Mute (PlayerPrefs)

    public void SetMasterVolume(float volume)
    {
        MasterVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeyMasterVolume, MasterVolume);
        PlayerPrefs.Save();
        ApplyCurrentAmbientVolume();
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetBgmVolume(float volume)
    {
        BgmVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeyBgmVolume, BgmVolume);
        PlayerPrefs.Save();
        ApplyCurrentAmbientVolume();
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetSfxVolume(float volume)
    {
        SfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat(PrefKeySfxVolume, SfxVolume);
        PlayerPrefs.Save();
        OnAudioSettingsChanged?.Invoke();
    }

    public void SetMuted(bool muted)
    {
        IsMuted = muted;
        PlayerPrefs.SetInt(PrefKeyMuted, IsMuted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyCurrentAmbientVolume();
        OnAudioSettingsChanged?.Invoke();
    }

    public void ToggleMute()
    {
        SetMuted(!IsMuted);
    }

    private float EffectiveMaster => IsMuted ? 0f : MasterVolume;

    private void ApplyCurrentAmbientVolume()
    {
        float master = EffectiveMaster;
        float userBgmSlider = BgmVolume;
        float battleRatio = ambientBaseVolume > 0.001f
            ? (battleAmbientBaseVolume / ambientBaseVolume)
            : 0.875f;

        if (ambientSource != null)
        {
            ambientSource.volume = Mathf.Clamp01(bgmFadeWeight * userBgmSlider * master);
        }

        if (battleAmbientSource != null)
        {
            battleAmbientSource.volume = Mathf.Clamp01(battleAmbientFadeWeight * battleRatio * userBgmSlider * master);
        }
    }

    #endregion

    #region Dual-Track Crossfade (Menu/Map BGM <-> Battle Ambient)

    public void PlayAmbientTable(float fadeSeconds = 1.0f)
    {
        CrossfadeToBattleAmbient(fadeSeconds);
    }

    public void StopAmbientTable(float fadeSeconds = 0.6f)
    {
        StartCrossfade(0f, 0f, fadeSeconds, MusicTrackMode.None);
    }

    /// <summary>
    /// 平滑切回探索／選單 BGM 軌（主選單、地圖、商店、鐵匠、祭壇、綠洲、事件、結算）。
    /// </summary>
    public void CrossfadeToMenuBgm(float duration = -1f)
    {
        float dur = duration >= 0f ? duration : crossfadeDuration;
        if (CurrentTrackMode == MusicTrackMode.MenuBgm &&
            ambientSource != null && ambientSource.isPlaying &&
            bgmFadeWeight >= 0.99f && battleAmbientFadeWeight <= 0.01f)
        {
            return;
        }

        if (ambientSource != null && ambDarkTable != null)
        {
            if (ambientSource.clip != ambDarkTable)
            {
                ambientSource.clip = ambDarkTable;
            }
            if (!ambientSource.isPlaying)
            {
                ambientSource.volume = 0f;
                ambientSource.Play();
            }
        }

        StartCrossfade(targetBgm: 1f, targetBattleAmbient: 0f, duration: dur, targetMode: MusicTrackMode.MenuBgm);
    }

    /// <summary>
    /// 平滑切至打牌環境底噪軌（進入牌局戰鬥時淡出主旋律，保留地窖共鳴與清晰 SFX）。
    /// </summary>
    public void CrossfadeToBattleAmbient(float duration = -1f)
    {
        float dur = duration >= 0f ? duration : crossfadeDuration;
        if (CurrentTrackMode == MusicTrackMode.BattleAmbient &&
            battleAmbientSource != null && battleAmbientSource.isPlaying &&
            battleAmbientFadeWeight >= 0.99f && bgmFadeWeight <= 0.01f)
        {
            return;
        }

        if (battleAmbientSource != null)
        {
            AudioClip clip = ResolveBattleAmbientClip();
            if (clip != null)
            {
                if (battleAmbientSource.clip != clip)
                {
                    battleAmbientSource.clip = clip;
                }
                if (!battleAmbientSource.isPlaying)
                {
                    battleAmbientSource.volume = 0f;
                    battleAmbientSource.Play();
                }
            }
        }

        StartCrossfade(targetBgm: 0f, targetBattleAmbient: 1f, duration: dur, targetMode: MusicTrackMode.BattleAmbient);
    }

    private void StartCrossfade(float targetBgm, float targetBattleAmbient, float duration, MusicTrackMode targetMode)
    {
        CurrentTrackMode = targetMode;

        // 安全中斷舊的淡化協程，從當前精確音量位置平滑轉向（絕不爆音或重疊）
        if (crossfadeRoutine != null)
        {
            StopCoroutine(crossfadeRoutine);
            crossfadeRoutine = null;
        }

        if (!gameObject.activeInHierarchy || duration <= 0.01f)
        {
            bgmFadeWeight = targetBgm;
            battleAmbientFadeWeight = targetBattleAmbient;
            ApplyCurrentAmbientVolume();
            PauseSilentTracks(targetBgm, targetBattleAmbient);
            return;
        }

        crossfadeRoutine = StartCoroutine(CrossfadeCoroutine(targetBgm, targetBattleAmbient, duration));
    }

    private IEnumerator CrossfadeCoroutine(float targetBgm, float targetBattleAmbient, float duration)
    {
        float startBgm = bgmFadeWeight;
        float startBattle = battleAmbientFadeWeight;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);

            bgmFadeWeight = Mathf.Lerp(startBgm, targetBgm, eased);
            battleAmbientFadeWeight = Mathf.Lerp(startBattle, targetBattleAmbient, eased);
            ApplyCurrentAmbientVolume();
            yield return null;
        }

        bgmFadeWeight = targetBgm;
        battleAmbientFadeWeight = targetBattleAmbient;
        ApplyCurrentAmbientVolume();
        PauseSilentTracks(targetBgm, targetBattleAmbient);
        crossfadeRoutine = null;
    }

    private void PauseSilentTracks(float targetBgm, float targetBattleAmbient)
    {
        if (targetBgm <= 0.001f && ambientSource != null)
        {
            ambientSource.volume = 0f;
            if (ambientSource.isPlaying) ambientSource.Pause();
        }
        if (targetBattleAmbient <= 0.001f && battleAmbientSource != null)
        {
            battleAmbientSource.volume = 0f;
            if (battleAmbientSource.isPlaying) battleAmbientSource.Pause();
        }
    }

    private AudioClip ResolveBattleAmbientClip()
    {
        if (battleAmbientClip != null)
        {
            return battleAmbientClip;
        }

        if (proceduralBattleFallbackClip == null)
        {
            proceduralBattleFallbackClip = CreateProceduralDarkCellarAmbientClip();
        }

        return proceduralBattleFallbackClip;
    }

    /// <summary>
    /// 若尚未放入 Ambient_BattleTable 音檔時，即時生成一段無縫循環的極低沉地窖共鳴（Dark Drone）＋偶發細微燭火劈啪聲。
    /// </summary>
    private static AudioClip CreateProceduralDarkCellarAmbientClip()
    {
        const int sampleRate = 22050;
        const float durationSec = 6.0f;
        int totalSamples = Mathf.RoundToInt(sampleRate * durationSec);
        float[] samples = new float[totalSamples];

        System.Random rng = new System.Random(1005);
        float lpState = 0f;

        // 預先安排數個細微燭火劈啪脈衝點
        int crackleCount = 14;
        int[] cracklePositions = new int[crackleCount];
        float[] crackleAmps = new float[crackleCount];
        for (int c = 0; c < crackleCount; c++)
        {
            cracklePositions[c] = rng.Next(sampleRate / 4, totalSamples - sampleRate / 4);
            crackleAmps[c] = 0.08f + (float)rng.NextDouble() * 0.14f;
        }

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float loopPhase = t / durationSec; // 0..1 確保整數週期無縫循環

            // 極低沉地窖共鳴（基頻 55 Hz + 五度 82.5 Hz + 緩慢呼吸包絡）
            float breath = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 1f * loopPhase);
            float drone =
                0.22f * Mathf.Sin(2f * Mathf.PI * 55f * t) +
                0.11f * Mathf.Sin(2f * Mathf.PI * 82.5f * t + 0.6f) +
                0.05f * Mathf.Sin(2f * Mathf.PI * 110f * t + 1.3f);

            // 極柔和低通濾波室內空氣底噪
            float white = (float)(rng.NextDouble() * 2.0 - 1.0);
            lpState = Mathf.Lerp(lpState, white, 0.025f);
            float air = lpState * 0.18f;

            samples[i] = (drone * breath + air) * 0.65f;
        }

        // 疊加偶發細微燭火劈啪聲（極短衰減高頻脈衝）
        for (int c = 0; c < crackleCount; c++)
        {
            int pos = cracklePositions[c];
            float amp = crackleAmps[c];
            int len = 140;
            for (int k = 0; k < len && pos + k < totalSamples; k++)
            {
                float decay = Mathf.Exp(-k / 24f);
                float spark = (float)(rng.NextDouble() * 2.0 - 1.0) * decay * amp;
                samples[pos + k] = Mathf.Clamp(samples[pos + k] + spark, -0.95f, 0.95f);
            }
        }

        // 首尾 0.15s 微交疊平滑確保 0 接縫爆音
        int fadeSamples = Mathf.RoundToInt(sampleRate * 0.15f);
        for (int i = 0; i < fadeSamples; i++)
        {
            float w = (float)i / fadeSamples;
            float tail = samples[totalSamples - fadeSamples + i];
            samples[i] = Mathf.Lerp(tail, samples[i], w);
        }

        AudioClip clip = AudioClip.Create("Procedural_DarkCellarAmbient", totalSamples, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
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
            ? 1f + UnityEngine.Random.Range(-rapidSfxPitchJitter, rapidSfxPitchJitter)
            : 1f;
        sfxSource.PlayOneShot(clip, Mathf.Clamp01(SfxVolume * volumeScale * EffectiveMaster));
    }

    #endregion
}
