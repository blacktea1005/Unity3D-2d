using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 階段 6/7 雙軌平滑交叉淡化音效管理單例（掛載於 SampleScene_3D 常駐物件）：
/// - 雙循環軌：
///   1) ambientSource（探索／選單 BGM 軌）：播放 BGM_DarkTable（預設音量倍率 0.40）。
///   2) battleAmbientSource（打牌純燭火軌）：優先播放獨立燭火音檔（Ambient_CandleFire），未指定時即時生成乾淨、無低頻 Drone 干擾的純燭火微燃＋清晰劈啪聲 AudioClip（預設基礎音量倍率 0.72）。
/// - 單一 sfxSource：負責全部核心 SFX PlayOneShot（連發短音效自動套用 ±0.05 隨機音高微調）。
/// - 支援主選單／地圖／商店／事件／結算 ⇄ 戰鬥雙軌平滑 Crossfade（1.0s），中途切換安全中斷不爆音不重疊。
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
    [SerializeField, Range(0f, 1.5f)] private float battleCandleBaseVolume = 0.18f;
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
            ? (battleCandleBaseVolume / ambientBaseVolume)
            : 0.45f;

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
            proceduralBattleFallbackClip = CreateProceduralPureCandleFireClip();
        }

        return proceduralBattleFallbackClip;
    }

    /// <summary>
    /// 即時生成 8 秒無縫循環的柔和遠處微弱燭火底噪（二階低通柔化、去除刺耳高頻嘶聲與低頻嗡鳴，僅偶發輕柔蠟油微響）。
    /// </summary>
    private static AudioClip CreateProceduralPureCandleFireClip()
    {
        const int sampleRate = 44100;
        const float durationSec = 8.0f;
        int totalSamples = Mathf.RoundToInt(sampleRate * durationSec);
        float[] samples = new float[totalSamples];

        System.Random rng = new System.Random(2026);

        // 二階低通濾波狀態（把白噪音柔化成溫暖遠處微火呼吸，徹底去掉刺耳高頻）
        float lp1 = 0f;
        float lp2 = 0f;
        float hpRemove = 0f;

        for (int i = 0; i < totalSamples; i++)
        {
            float t = (float)i / sampleRate;
            float loopPhase = t / durationSec;

            float white = (float)(rng.NextDouble() * 2.0 - 1.0);

            // 緩慢柔和的火苗微曳起伏
            float flicker =
                0.76f +
                0.14f * Mathf.Sin(2f * Mathf.PI * 2f * loopPhase + 0.5f) +
                0.07f * Mathf.Sin(2f * Mathf.PI * 5f * loopPhase + 1.8f) +
                0.03f * Mathf.Sin(2f * Mathf.PI * 9f * loopPhase + 0.9f);

            // 二階低通（截止約 450Hz）＋ 輕微去直流／低頻（約 110Hz），完全不像白噪音
            lp1 = Mathf.Lerp(lp1, white, 0.045f);
            lp2 = Mathf.Lerp(lp2, lp1, 0.055f);
            hpRemove = Mathf.Lerp(hpRemove, lp2, 0.015f);

            samples[i] = (lp2 - hpRemove) * 0.55f * flicker;
        }

        // 偶發輕柔遠距蠟油微響（8 秒僅 14 次，並經過低通平滑不尖銳）
        const int softPopCount = 14;
        for (int c = 0; c < softPopCount; c++)
        {
            int pos = rng.Next(sampleRate / 3, totalSamples - sampleRate / 3);
            float amp = 0.06f + (float)rng.NextDouble() * 0.07f;
            int burstLen = rng.Next(120, 260);
            float decayTau = 42f;

            float popLp = 0f;
            for (int k = 0; k < burstLen && pos + k < totalSamples; k++)
            {
                float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(k / 14f)) * Mathf.Exp(-k / decayTau);
                float n = (float)(rng.NextDouble() * 2.0 - 1.0);
                popLp = Mathf.Lerp(popLp, n, 0.14f);
                samples[pos + k] = Mathf.Clamp(samples[pos + k] + popLp * env * amp, -0.85f, 0.85f);
            }
        }

        // 全段額外做 2 次溫和滑動平均低通，消除所有殘留高頻毛刺
        for (int pass = 0; pass < 2; pass++)
        {
            float prev = samples[totalSamples - 1];
            for (int i = 0; i < totalSamples; i++)
            {
                float cur = samples[i];
                samples[i] = prev * 0.35f + cur * 0.65f;
                prev = cur;
            }
        }

        // 首尾 0.25s 無縫交疊平滑，保證循環 0 接縫爆音
        int fadeSamples = Mathf.RoundToInt(sampleRate * 0.25f);
        for (int i = 0; i < fadeSamples; i++)
        {
            float w = (float)i / fadeSamples;
            float tail = samples[totalSamples - fadeSamples + i];
            samples[i] = Mathf.Lerp(tail, samples[i], w);
        }

        AudioClip clip = AudioClip.Create("Procedural_PureCandleFire", totalSamples, 1, sampleRate, false);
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
