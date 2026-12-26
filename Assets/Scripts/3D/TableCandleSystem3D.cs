using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 階段 6（步驟 21-A & 21-B）全桌命火、1 HP 瀕死心跳演出與敵方暗火控制器：
/// 1. 同步玩家 10 根實體蠟燭（Lit / Extinguished / RemovedMaxHp）；剩 1 HP 未加注時殘火危急、1 HP 加注時逆勢狂燃孤注一擲。
/// 2. 同步敵方遠側暗火墨焰（依該場敵人實際 maxHp 顯示對應根數，扣血由外側向內熄滅冒黑煙）。
/// 3. 1 HP 戰鬥演出：操作執行期複本 VolumeProfile 呈現暗紅心跳 Vignette（絕不汙染磁碟資產）、吊燈偶發輕微電流閃爍（0.88x~1.0x）與頂部 PlayerHP_Text 心跳微縮放。
/// </summary>
public class TableCandleSystem3D : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Table3DLayoutRef layoutRef;
    [SerializeField] private Volume postProcessVolume;
    [SerializeField] private RectTransform playerHpTextTarget;
    [SerializeField] private LifeFlameCandle3D[] playerCandles = new LifeFlameCandle3D[10];
    [SerializeField] private LifeFlameCandle3D[] enemyFlames = new LifeFlameCandle3D[10];

    [Header("Dynamic Lighting Coupling (No Extra Realtime Lights)")]
    [SerializeField] private float raisedSpotMultiplier = 0.78f;
    [SerializeField] private Color normalWarmFillColor = new Color(1.0f, 0.667f, 0.361f, 1f);       // #FFAA5C
    [SerializeField] private Color raisedWarmFillColor = new Color(1.0f, 0.294f, 0.169f, 1f);       // 熾熱血紅橘
    [SerializeField] private Color desperationPulseColor = new Color(1.0f, 0.12f, 0.08f, 1f);       // 1 HP 孤注一擲血紅脈衝
    [SerializeField] private float lightLerpSpeed = 5.0f;
    [SerializeField] private float extinguishStaggerSeconds = 0.08f;

    [Header("1 HP Dying Heartbeat FX (Runtime Profile Clone Only)")]
    [SerializeField] private Color dyingVignetteColor = new Color(0.227f, 0.031f, 0.047f, 1f);      // #3A080C 極暗血色
    [SerializeField] private float dyingVignetteMinIntensity = 0.32f;
    [SerializeField] private float dyingVignetteMaxIntensity = 0.44f;
    [SerializeField] private float heartbeatPeriod = 1.05f;
    [SerializeField] private float hpTextMaxScale = 1.08f;
    [SerializeField] private float spotFlickerMinInterval = 2.5f;
    [SerializeField] private float spotFlickerMaxInterval = 4.5f;
    [SerializeField] private float spotFlickerMinMult = 0.88f;

    private float baseSpotIntensity = 7.2f;
    private float baseWarmFillIntensity = 0.95f;
    private bool baselineCaptured;

    // 執行期 VolumeProfile 複本（絕不修改磁碟上的 Holdem3D_VolumeProfile.asset）
    private VolumeProfile originalSharedProfile;
    private VolumeProfile runtimeClonedProfile;
    private Vignette runtimeVignette;
    private Color defaultVignetteColor = new Color(0.027f, 0.035f, 0.055f, 1f);
    private float defaultVignetteIntensity = 0.26f;

    private int cachedPlayerHp = 10;
    private int cachedPlayerMaxHp = 10;
    private int cachedEnemyHp = -1;
    private int cachedEnemyMaxHp = 0;
    private float enemyKillSmokeProtectUntil = -1f;
    private bool isRaised;
    private bool inBattle;

    // 1 HP 電流閃爍與孤注一擲短暫血紅脈衝計時器
    private float nextSpotFlickerTime = 3.2f;
    private float spotFlickerRemaining;
    private float desperationLightPulseTimer;

    private Coroutine playerTransitionRoutine;
    private Coroutine enemyTransitionRoutine;

    private void Awake()
    {
        CaptureLightingBaseline();
        InitRuntimeVolumeProfile();
    }

    private void Start()
    {
        CaptureLightingBaseline();
        InitRuntimeVolumeProfile();
    }

    private void OnDisable()
    {
        ResetHpTextScaleImmediate();
        RestoreVignetteImmediate();
    }

    private void OnDestroy()
    {
        ResetHpTextScaleImmediate();
        ReleaseRuntimeVolumeProfile();
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        bool isDyingInBattle = inBattle && cachedPlayerHp == 1;
        float heartbeat01 = isDyingInBattle ? EvaluateLubDubHeartbeat01(Time.time) : 0f;

        UpdateTableLighting(dt, isDyingInBattle);
        UpdateDyingVignetteAndHpText(dt, isDyingInBattle, heartbeat01);
    }

    /// <summary>
    /// 同步目前是否處於戰鬥畫面（離開戰鬥時立刻平滑還原預設深色 Vignette 與 PlayerHP_Text 縮放）。
    /// </summary>
    public void SetInBattleState(bool activeBattle)
    {
        inBattle = activeBattle;
        if (!inBattle)
        {
            spotFlickerRemaining = 0f;
            desperationLightPulseTimer = 0f;
            ResetHpTextScaleImmediate();
        }
    }

    private void CaptureLightingBaseline()
    {
        if (baselineCaptured || layoutRef == null) return;

        if (layoutRef.OverheadSpotLight != null)
        {
            baseSpotIntensity = Mathf.Max(0.5f, layoutRef.OverheadSpotLight.intensity);
        }

        if (layoutRef.PlayerWarmFillLight != null)
        {
            baseWarmFillIntensity = Mathf.Max(0.1f, layoutRef.PlayerWarmFillLight.intensity);
        }

        baselineCaptured = true;
    }

    /// <summary>
    /// 同步玩家 10 根命火蠟燭三態（0..maxHp-1 有效，超出為 RemovedMaxHp 焦黑殘蠟；由外側往內側熄滅）。
    /// </summary>
    public void SyncPlayerHealth(int currentHp, int maxHp, bool animateTransition)
    {
        CaptureLightingBaseline();
        int totalSlots = playerCandles != null ? playerCandles.Length : 0;
        if (totalSlots == 0) return;

        int clampedMax = Mathf.Clamp(maxHp, 0, totalSlots);
        int clampedHp = Mathf.Clamp(currentHp, 0, clampedMax);
        cachedPlayerHp = clampedHp;
        cachedPlayerMaxHp = clampedMax;

        if (playerTransitionRoutine != null)
        {
            StopCoroutine(playerTransitionRoutine);
            playerTransitionRoutine = null;
        }

        if (!animateTransition || !gameObject.activeInHierarchy)
        {
            ApplyPlayerCandlesImmediate(clampedHp, clampedMax, animate: false);
            return;
        }

        playerTransitionRoutine = StartCoroutine(SyncPlayerCandlesStaggeredCoroutine(clampedHp, clampedMax));
    }

    private void ApplyPlayerCandlesImmediate(int clampedHp, int clampedMax, bool animate)
    {
        bool isCriticalLastFlame = clampedHp == 1;

        for (int i = 0; i < playerCandles.Length; i++)
        {
            LifeFlameCandle3D candle = playerCandles[i];
            if (candle == null) continue;

            CandleVisualState targetState = ResolvePlayerSlotState(i, clampedHp, clampedMax);
            candle.SetSlotVisible(true);
            candle.SetRaised(isRaised);
            candle.SetCritical(isCriticalLastFlame && i == 0);
            candle.SetVisualState(targetState, animateTransition: animate);
        }
    }

    private IEnumerator SyncPlayerCandlesStaggeredCoroutine(int clampedHp, int clampedMax)
    {
        bool isCriticalLastFlame = clampedHp == 1;

        // 由最外側（索引 9）往內側（索引 0）檢查熄滅或上限扣除，呈現逐根吹熄冒煙的節奏
        bool anyStaggeredDrop = false;
        for (int i = playerCandles.Length - 1; i >= 0; i--)
        {
            LifeFlameCandle3D candle = playerCandles[i];
            if (candle == null) continue;

            CandleVisualState targetState = ResolvePlayerSlotState(i, clampedHp, clampedMax);
            bool isDropping =
                (candle.CurrentState == CandleVisualState.Lit && targetState != CandleVisualState.Lit) ||
                (candle.CurrentState == CandleVisualState.Extinguished && targetState == CandleVisualState.RemovedMaxHp);

            if (isDropping)
            {
                if (anyStaggeredDrop && extinguishStaggerSeconds > 0.001f)
                {
                    yield return new WaitForSeconds(extinguishStaggerSeconds);
                }
                candle.SetCritical(false);
                candle.SetVisualState(targetState, animateTransition: true);
                anyStaggeredDrop = true;
            }
        }

        // 由內側往外側處理重燃與危急態更新（例如綠洲／F8 回血或上限恢復）
        for (int i = 0; i < playerCandles.Length; i++)
        {
            LifeFlameCandle3D candle = playerCandles[i];
            if (candle == null) continue;

            CandleVisualState targetState = ResolvePlayerSlotState(i, clampedHp, clampedMax);
            candle.SetSlotVisible(true);
            candle.SetRaised(isRaised);
            candle.SetCritical(isCriticalLastFlame && i == 0);
            if (candle.CurrentState != targetState)
            {
                candle.SetVisualState(targetState, animateTransition: true);
            }
        }

        playerTransitionRoutine = null;
    }

    private static CandleVisualState ResolvePlayerSlotState(int slotIndex, int clampedHp, int clampedMax)
    {
        if (slotIndex >= clampedMax) return CandleVisualState.RemovedMaxHp;
        if (slotIndex < clampedHp) return CandleVisualState.Lit;
        return CandleVisualState.Extinguished;
    }

    /// <summary>
    /// 同步遠側敵方暗火墨焰（僅顯示 0..enemyMaxHp-1 顆，記錄上一次 cachedEnemyHp，扣血由外側往內熄滅冒淡青灰煙；
    /// 敵方歸零擊殺時保留蠟燭物件顯示至少 1.6 秒讓最後一縷青煙完整飄散，絕不瞬間切斷粒子）。
    /// </summary>
    public void SyncEnemyHealth(int currentHp, int maxHp, bool animateTransition)
    {
        if (enemyFlames == null || enemyFlames.Length == 0) return;

        int clampedMax = Mathf.Clamp(maxHp, 0, enemyFlames.Length);
        int clampedHp = Mathf.Clamp(currentHp, 0, clampedMax);
        int prevHp = cachedEnemyHp;
        bool tookDamage = animateTransition && prevHp > clampedHp;
        bool isLethalHit = tookDamage && clampedHp == 0;

        cachedEnemyHp = clampedHp;
        cachedEnemyMaxHp = clampedMax;

        if (isLethalHit)
        {
            enemyKillSmokeProtectUntil = Time.unscaledTime + 1.6f;
        }

        if (enemyTransitionRoutine != null)
        {
            StopCoroutine(enemyTransitionRoutine);
            enemyTransitionRoutine = null;
        }

        if (!animateTransition || !gameObject.activeInHierarchy)
        {
            bool protectSmoke = Time.unscaledTime < enemyKillSmokeProtectUntil;
            for (int i = 0; i < enemyFlames.Length; i++)
            {
                LifeFlameCandle3D flame = enemyFlames[i];
                if (flame == null) continue;

                bool inMaxRange = i < clampedMax;
                if (!inMaxRange && protectSmoke && flame.gameObject.activeSelf)
                {
                    continue;
                }
                flame.SetSlotVisible(inMaxRange);
                if (!inMaxRange) continue;

                flame.SetRaised(isRaised);
                flame.SetVisualState(i < clampedHp ? CandleVisualState.Lit : CandleVisualState.Extinguished, animateTransition: false);
            }
            return;
        }

        enemyTransitionRoutine = StartCoroutine(SyncEnemyFlamesStaggeredCoroutine(clampedHp, clampedMax, prevHp));
    }

    private IEnumerator SyncEnemyFlamesStaggeredCoroutine(int clampedHp, int clampedMax, int prevHp)
    {
        bool protectSmoke = Time.unscaledTime < enemyKillSmokeProtectUntil;

        // 先切換槽位可見性（若正處於擊殺青煙保護期內，不提前 SetActive(false) 切斷粒子）
        for (int i = 0; i < enemyFlames.Length; i++)
        {
            if (enemyFlames[i] != null)
            {
                bool shouldShow = i < clampedMax;
                if (!shouldShow && protectSmoke && enemyFlames[i].gameObject.activeSelf)
                {
                    shouldShow = true;
                }
                enemyFlames[i].SetSlotVisible(shouldShow);
                enemyFlames[i].SetRaised(isRaised);
            }
        }

        // 由外側往內側熄滅所有新受創（index 在 [clampedHp, prevHp) 或原本 Lit）的敵方蠟燭並播放青煙
        int upperBound = prevHp >= 0 ? Mathf.Min(clampedMax, Mathf.Max(prevHp, clampedMax)) : clampedMax;
        bool anyDropped = false;
        for (int i = upperBound - 1; i >= 0; i--)
        {
            LifeFlameCandle3D flame = enemyFlames[i];
            if (flame == null) continue;

            CandleVisualState target = i < clampedHp ? CandleVisualState.Lit : CandleVisualState.Extinguished;
            bool newlyExtinguished = target == CandleVisualState.Extinguished &&
                (flame.CurrentState == CandleVisualState.Lit || (prevHp > clampedHp && i >= clampedHp && i < prevHp));

            if (newlyExtinguished)
            {
                if (anyDropped && extinguishStaggerSeconds > 0.001f)
                {
                    yield return new WaitForSeconds(extinguishStaggerSeconds);
                }
                flame.SetVisualState(CandleVisualState.Extinguished, animateTransition: true, forceSmoke: true);
                anyDropped = true;
            }
            else if (flame.CurrentState != target)
            {
                flame.SetVisualState(target, animateTransition: true);
            }
        }

        enemyTransitionRoutine = null;
    }

    /// <summary>
    /// 切換加注狂燃態：所有亮著的蠟燭與暗火同步竄火，並平滑聯動吊燈壓暗與玩家側暖橘光增亮變紅。
    /// 若在 1 HP 時按下加注，額外觸發孤注一擲血紅光脈衝。
    /// </summary>
    public void SetRaisedState(bool raised)
    {
        bool newlyRaisedAtOneHp = raised && !isRaised && cachedPlayerHp == 1;
        isRaised = raised;

        if (newlyRaisedAtOneHp)
        {
            desperationLightPulseTimer = 0.55f;
        }

        if (playerCandles != null)
        {
            for (int i = 0; i < playerCandles.Length; i++)
            {
                playerCandles[i]?.SetRaised(raised);
            }
        }

        if (enemyFlames != null)
        {
            for (int i = 0; i < enemyFlames.Length; i++)
            {
                enemyFlames[i]?.SetRaised(raised);
            }
        }
    }

    private void InitRuntimeVolumeProfile()
    {
        if (runtimeClonedProfile != null || !Application.isPlaying) return;

        Volume vol = postProcessVolume != null
            ? postProcessVolume
            : (layoutRef != null ? layoutRef.PostProcessVolume : null);
        if (vol == null || vol.sharedProfile == null) return;

        originalSharedProfile = vol.sharedProfile;
        runtimeClonedProfile = Instantiate(originalSharedProfile);
        vol.profile = runtimeClonedProfile;

        if (runtimeClonedProfile.TryGet(out Vignette vig))
        {
            runtimeVignette = vig;
            defaultVignetteColor = vig.color.value;
            defaultVignetteIntensity = vig.intensity.value;
        }
    }

    private void RestoreVignetteImmediate()
    {
        if (runtimeVignette == null) return;
        runtimeVignette.color.overrideState = true;
        runtimeVignette.color.value = defaultVignetteColor;
        runtimeVignette.intensity.overrideState = true;
        runtimeVignette.intensity.value = defaultVignetteIntensity;
    }

    private void ReleaseRuntimeVolumeProfile()
    {
        Volume vol = postProcessVolume != null
            ? postProcessVolume
            : (layoutRef != null ? layoutRef.PostProcessVolume : null);

        if (vol != null && originalSharedProfile != null)
        {
            vol.sharedProfile = originalSharedProfile;
        }

        if (runtimeClonedProfile != null)
        {
            Destroy(runtimeClonedProfile);
            runtimeClonedProfile = null;
        }
        runtimeVignette = null;
    }

    private void ResetHpTextScaleImmediate()
    {
        if (playerHpTextTarget != null)
        {
            playerHpTextTarget.localScale = Vector3.one;
        }
    }

    /// <summary>
    /// 雙拍「咚－咚」心跳節奏曲線（0..1）。
    /// </summary>
    private float EvaluateLubDubHeartbeat01(float time)
    {
        float period = Mathf.Max(0.45f, heartbeatPeriod);
        float phase = (time % period) / period;

        if (phase < 0.14f)
        {
            return Mathf.Sin((phase / 0.14f) * Mathf.PI);
        }
        if (phase >= 0.21f && phase < 0.35f)
        {
            return Mathf.Sin(((phase - 0.21f) / 0.14f) * Mathf.PI) * 0.72f;
        }
        return 0f;
    }

    private void UpdateDyingVignetteAndHpText(float dt, bool isDyingInBattle, float heartbeat01)
    {
        // 1. 暗紅邊緣心跳 Vignette（僅修改 runtimeClonedProfile，絕不汙染磁碟資產）
        if (runtimeVignette != null)
        {
            float smooth = 1f - Mathf.Exp(-8f * dt);
            Color targetColor = isDyingInBattle ? dyingVignetteColor : defaultVignetteColor;
            float targetIntensity = isDyingInBattle
                ? Mathf.Lerp(dyingVignetteMinIntensity, dyingVignetteMaxIntensity, heartbeat01)
                : defaultVignetteIntensity;

            runtimeVignette.color.overrideState = true;
            runtimeVignette.color.value = Color.Lerp(runtimeVignette.color.value, targetColor, smooth);
            runtimeVignette.intensity.overrideState = true;
            runtimeVignette.intensity.value = Mathf.Lerp(runtimeVignette.intensity.value, targetIntensity, smooth);
        }

        // 2. 頂部 PlayerHP_Text 微幅心跳縮放（1.0x ~ 1.08x），脫離 1 HP 或離開戰鬥立即復原為 Vector3.one
        if (playerHpTextTarget != null)
        {
            if (isDyingInBattle)
            {
                float s = Mathf.Lerp(1.0f, hpTextMaxScale, heartbeat01);
                playerHpTextTarget.localScale = new Vector3(s, s, 1f);
            }
            else if (playerHpTextTarget.localScale != Vector3.one)
            {
                playerHpTextTarget.localScale = Vector3.one;
            }
        }
    }

    private void UpdateTableLighting(float dt, bool isDyingInBattle)
    {
        if (layoutRef == null) return;
        CaptureLightingBaseline();

        float smooth = 1f - Mathf.Exp(-lightLerpSpeed * dt);
        float litRatio = playerCandles != null && playerCandles.Length > 0
            ? Mathf.Clamp01((float)cachedPlayerHp / playerCandles.Length)
            : 1f;

        // 1. Overhead Spot Light：加注時壓暗至 0.78x；1 HP 戰鬥中每隔 2.5~4.5 秒短促電流閃爍（限制在 0.88x~1.0x 絕不閃黑）
        if (layoutRef.OverheadSpotLight != null)
        {
            float flickerMult = 1.0f;
            if (isDyingInBattle)
            {
                if (spotFlickerRemaining > 0f)
                {
                    spotFlickerRemaining -= dt;
                    float wave = Mathf.Abs(Mathf.Sin(Time.time * 48f));
                    flickerMult = Mathf.Lerp(spotFlickerMinMult, 1.0f, wave);
                }
                else
                {
                    nextSpotFlickerTime -= dt;
                    if (nextSpotFlickerTime <= 0f)
                    {
                        spotFlickerRemaining = UnityEngine.Random.Range(0.11f, 0.18f);
                        nextSpotFlickerTime = UnityEngine.Random.Range(spotFlickerMinInterval, spotFlickerMaxInterval);
                    }
                }
            }
            else
            {
                spotFlickerRemaining = 0f;
            }

            float targetSpot = baseSpotIntensity * (isRaised ? raisedSpotMultiplier : 1.0f) * flickerMult;
            layoutRef.OverheadSpotLight.intensity = Mathf.Lerp(layoutRef.OverheadSpotLight.intensity, targetSpot, smooth);
        }

        // 2. PlayerEdge_WarmFillLight（無陰影）：依剩餘蠟燭比例與加注狀態動態調光與色溫，1 HP 加注時額外附帶血紅短脈衝
        if (layoutRef.PlayerWarmFillLight != null)
        {
            float baseRatioMult = isRaised
                ? Mathf.Lerp(0.45f, 1.95f, litRatio)
                : Mathf.Lerp(0.16f, 1.15f, litRatio);
            if (cachedPlayerHp <= 0) baseRatioMult = 0.05f;

            float pulseBoost = 1.0f;
            if (desperationLightPulseTimer > 0f)
            {
                desperationLightPulseTimer = Mathf.Max(0f, desperationLightPulseTimer - dt);
                float p = Mathf.Sin((desperationLightPulseTimer / 0.55f) * Mathf.PI);
                pulseBoost = 1.0f + p * 1.45f;
            }
            else if (isDyingInBattle && isRaised)
            {
                baseRatioMult = 1.55f; // 1 HP 孤注一擲持續血紅火光
            }

            float subtleFlicker = cachedPlayerHp > 0
                ? 1f + Mathf.Sin(Time.time * (isRaised ? 9.5f : 4.6f)) * (cachedPlayerHp == 1 ? 0.18f : 0.045f)
                : 1f;

            float targetWarmIntensity = baseWarmFillIntensity * baseRatioMult * pulseBoost * subtleFlicker;
            Color targetWarmColor = (desperationLightPulseTimer > 0f || (isDyingInBattle && isRaised))
                ? desperationPulseColor
                : (isRaised ? raisedWarmFillColor : normalWarmFillColor);

            layoutRef.PlayerWarmFillLight.intensity = Mathf.Lerp(layoutRef.PlayerWarmFillLight.intensity, targetWarmIntensity, smooth);
            layoutRef.PlayerWarmFillLight.color = Color.Lerp(layoutRef.PlayerWarmFillLight.color, targetWarmColor, smooth);
        }
    }
}
