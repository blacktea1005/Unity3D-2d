using UnityEngine;

public enum CandleVisualState
{
    Lit,
    Extinguished,
    RemovedMaxHp
}

/// <summary>
/// 階段 6（步驟 21-A）單根 3D 實體命火蠟燭／敵方暗火墨焰視覺組件。
/// 效能鐵則：完全不掛載即時 Point Light，僅使用 MaterialPropertyBlock 控制 HDR Emission（配合 Volume Bloom 1.40）
/// 與單發熄滅青煙／黑煙粒子（Looping 關閉），確保內顯穩定 60 FPS。
/// 完整區分三種視覺狀態：Lit（點燃）、Extinguished（熄滅保留完整燭身可重燃）、RemovedMaxHp（上限扣除壓扁為焦黑殘蠟）。
/// </summary>
public class LifeFlameCandle3D : MonoBehaviour
{
    [Header("Structure References")]
    [SerializeField] private Transform holderTransform;
    [SerializeField] private Transform waxTransform;
    [SerializeField] private Renderer waxRenderer;
    [SerializeField] private Transform wickTransform;
    [SerializeField] private Transform flameTransform;
    [SerializeField] private Renderer flameRenderer;
    [SerializeField] private ParticleSystem smokeParticles;

    [Header("Role & Cached Baseline Pose")]
    [SerializeField] private bool isEnemyInkFlame = false;
    [SerializeField] private Vector3 normalWaxLocalPos = new Vector3(0f, 0.045f, 0f);
    [SerializeField] private Vector3 normalWaxLocalScale = new Vector3(0.026f, 0.040f, 0.026f);
    [SerializeField] private Vector3 normalFlameLocalScale = new Vector3(0.018f, 0.036f, 0.018f);
    [SerializeField] private float phaseOffset = 0f;

    [Header("Wax Colors")]
    [SerializeField] private Color normalWaxColor = new Color(0.796f, 0.749f, 0.651f, 1f); // #CBBFA6 舊象牙蠟
    [SerializeField] private Color enemyWaxColor = new Color(0.11f, 0.09f, 0.16f, 1f);       // 暗黑墨蠟
    [SerializeField] private Color charredStumpColor = new Color(0.14f, 0.12f, 0.13f, 1f);   // 焦黑殘蠟

    [Header("Player Flame HDR Settings (Bloom Threshold = 1.40)")]
    [SerializeField] private Color normalFlameColor = new Color(1.0f, 0.62f, 0.18f, 1f);
    [SerializeField] private float normalHdrIntensity = 1.85f;
    [SerializeField] private Color raisedFlameColor = new Color(1.0f, 0.24f, 0.09f, 1f);
    [SerializeField] private float raisedHdrIntensity = 2.85f;
    [SerializeField] private Color criticalFlameColor = new Color(1.0f, 0.48f, 0.14f, 1f);
    [SerializeField] private float criticalHdrIntensity = 1.60f;
    [SerializeField] private Color desperationAllInFlameColor = new Color(1.0f, 0.13f, 0.05f, 1f);
    [SerializeField] private float desperationAllInHdrIntensity = 3.20f;
    [SerializeField] private float desperationAllInHeightMultiplier = 2.20f;

    [Header("Enemy Ink Flame HDR Settings")]
    [SerializeField] private Color enemyFlameColor = new Color(0.30f, 0.84f, 0.94f, 1f);
    [SerializeField] private float enemyHdrIntensity = 1.85f;
    [SerializeField] private Color enemyRaisedFlameColor = new Color(0.74f, 0.30f, 0.98f, 1f);
    [SerializeField] private float enemyRaisedHdrIntensity = 2.55f;

    [Header("Motion Settings")]
    [SerializeField] private float raisedHeightMultiplier = 1.78f;
    [SerializeField] private float criticalHeightMultiplier = 0.55f;
    [SerializeField] private float stateLerpSpeed = 7.5f;

    public CandleVisualState CurrentState { get; private set; } = CandleVisualState.Lit;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock waxPropBlock;
    private MaterialPropertyBlock flamePropBlock;

    private bool isRaised;
    private bool isCritical;
    private float currentHeightMult = 1f;
    private float currentReigniteScale = 1f;
    private float targetReigniteScale = 1f;
    private float currentHdrIntensity = 1.85f;
    private Color currentFlameBaseColor;
    private bool initialized;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (initialized) return;
        waxPropBlock = new MaterialPropertyBlock();
        flamePropBlock = new MaterialPropertyBlock();

        if (waxTransform != null && normalWaxLocalScale.sqrMagnitude < 0.00001f)
        {
            normalWaxLocalPos = waxTransform.localPosition;
            normalWaxLocalScale = waxTransform.localScale;
        }
        if (flameTransform != null && normalFlameLocalScale.sqrMagnitude < 0.00001f)
        {
            normalFlameLocalScale = flameTransform.localScale;
        }

        currentFlameBaseColor = isEnemyInkFlame ? enemyFlameColor : normalFlameColor;
        currentHdrIntensity = isEnemyInkFlame ? enemyHdrIntensity : normalHdrIntensity;
        initialized = true;
    }

    private void Update()
    {
        if (CurrentState != CandleVisualState.Lit || flameTransform == null || !flameTransform.gameObject.activeSelf)
        {
            return;
        }

        float dt = Time.deltaTime;
        float t = Time.time + phaseOffset;

        // 1. 計算目標火勢倍數、顏色與 HDR 發光強度
        float targetHeightMult;
        Color targetColor;
        float targetHdr;

        if (isEnemyInkFlame)
        {
            targetHeightMult = isRaised ? 1.50f : 1.0f;
            targetColor = isRaised ? enemyRaisedFlameColor : enemyFlameColor;
            targetHdr = isRaised ? enemyRaisedHdrIntensity : enemyHdrIntensity;
        }
        else if (isCritical && isRaised)
        {
            // 「1 命還敢加注」孤注一擲反差：最後一根孤火逆勢竄升為狂暴血紅高焰（2.2x、HDR 3.2）
            float wildJitter = Mathf.Sin(t * 21f) * 0.18f + Mathf.Sin(t * 31.7f) * 0.12f;
            targetHeightMult = desperationAllInHeightMultiplier + wildJitter;
            targetColor = desperationAllInFlameColor;
            targetHdr = desperationAllInHdrIntensity + Mathf.Abs(wildJitter) * 1.1f;
        }
        else if (isCritical)
        {
            // 1 HP 未加注殘火危急態：縮小至 0.55x 並劇烈不穩定閃爍
            float errJitter = Mathf.Sin(t * 23f) * 0.14f + Mathf.Sin(t * 37.3f) * 0.10f;
            targetHeightMult = Mathf.Max(0.28f, criticalHeightMultiplier + errJitter);
            targetColor = criticalFlameColor;
            targetHdr = Mathf.Max(1.05f, criticalHdrIntensity + errJitter * 2.2f);
        }
        else if (isRaised)
        {
            targetHeightMult = raisedHeightMultiplier;
            targetColor = raisedFlameColor;
            targetHdr = raisedHdrIntensity;
        }
        else
        {
            targetHeightMult = 1.0f;
            targetColor = normalFlameColor;
            targetHdr = normalHdrIntensity;
        }

        float smooth = 1f - Mathf.Exp(-stateLerpSpeed * dt);
        currentHeightMult = Mathf.Lerp(currentHeightMult, targetHeightMult, smooth);
        currentReigniteScale = Mathf.Lerp(currentReigniteScale, targetReigniteScale, 1f - Mathf.Exp(-9f * dt));
        currentFlameBaseColor = Color.Lerp(currentFlameBaseColor, targetColor, smooth);
        currentHdrIntensity = Mathf.Lerp(currentHdrIntensity, targetHdr, smooth);

        // 2. 自然火苗搖曳與高度呼吸（各蠟燭具獨立相位差）
        float swayFreq = isCritical ? 14.5f : (isRaised ? 8.8f : 4.2f);
        float swayAmp = isCritical ? 9.5f : (isRaised ? 6.5f : 3.2f);
        float breathFreq = isCritical ? 17.0f : (isRaised ? 7.4f : 3.6f);
        float breathAmp = isCritical ? 0.16f : (isRaised ? 0.11f : 0.06f);

        float swayX = Mathf.Sin(t * swayFreq) * swayAmp;
        float swayZ = Mathf.Cos(t * swayFreq * 0.83f) * swayAmp;
        float breathY = 1f + Mathf.Sin(t * breathFreq) * breathAmp;
        float widthPulse = 1f - Mathf.Sin(t * breathFreq) * (breathAmp * 0.45f);

        float totalHeight = currentHeightMult * breathY * currentReigniteScale;
        float totalWidth = Mathf.Lerp(1f, 1.18f, isRaised ? 1f : 0f) * widthPulse * currentReigniteScale;

        flameTransform.localScale = new Vector3(
            normalFlameLocalScale.x * totalWidth,
            normalFlameLocalScale.y * totalHeight,
            normalFlameLocalScale.z * totalWidth);
        flameTransform.localRotation = Quaternion.Euler(swayX, 0f, swayZ);

        // 3. 透過 MaterialPropertyBlock 更新 HDR Emission（零材質實例洩漏、不破壞合批）
        ApplyFlameEmission(currentFlameBaseColor, currentHdrIntensity * currentReigniteScale);
    }

    public void SetSlotVisible(bool visible)
    {
        if (gameObject.activeSelf != visible)
        {
            gameObject.SetActive(visible);
        }
    }

    /// <summary>
    /// 切換蠟燭三態：Lit（正常點燃）、Extinguished（熄滅但保留完整燭身可重燃）、RemovedMaxHp（上限扣除壓扁為焦黑殘蠟）。
    /// </summary>
    public void SetVisualState(CandleVisualState newState, bool animateTransition, bool forceSmoke = false)
    {
        EnsureInitialized();
        CandleVisualState prevState = CurrentState;
        CurrentState = newState;

        bool triggerSmoke = forceSmoke || (animateTransition &&
            ((prevState == CandleVisualState.Lit && newState != CandleVisualState.Lit) ||
             (prevState == CandleVisualState.Extinguished && newState == CandleVisualState.RemovedMaxHp)));

        switch (newState)
        {
            case CandleVisualState.Lit:
                ApplyWaxGeometry(isRemovedStump: false);
                SetObjActive(wickTransform, true);
                SetObjActive(flameTransform, true);

                if (animateTransition && prevState != CandleVisualState.Lit)
                {
                    // 平滑重燃（由小火苗亮回正常火勢）
                    currentReigniteScale = 0.08f;
                    targetReigniteScale = 1.0f;
                }
                else
                {
                    currentReigniteScale = 1.0f;
                    targetReigniteScale = 1.0f;
                }

                ApplyFlameEmission(currentFlameBaseColor, currentHdrIntensity * currentReigniteScale);
                break;

            case CandleVisualState.Extinguished:
                // 保持完整象牙燭身與燭芯，僅隱藏火苗，明確表達可於綠洲重燃
                ApplyWaxGeometry(isRemovedStump: false);
                SetObjActive(wickTransform, true);
                SetObjActive(flameTransform, false);
                break;

            case CandleVisualState.RemovedMaxHp:
                // 保留底部金屬燭台，將燭身壓扁成極矮焦黑殘蠟並隱藏燭芯與火苗，清楚表達上限已永久失去
                ApplyWaxGeometry(isRemovedStump: true);
                SetObjActive(wickTransform, false);
                SetObjActive(flameTransform, false);
                break;
        }

        if (triggerSmoke)
        {
            PlaySmokeBurst();
        }
    }

    public void SetRaised(bool raised)
    {
        isRaised = raised;
    }

    public void SetCritical(bool critical)
    {
        isCritical = critical && !isEnemyInkFlame;
    }

    private void ApplyWaxGeometry(bool isRemovedStump)
    {
        if (waxTransform != null)
        {
            waxTransform.gameObject.SetActive(true);
            if (isRemovedStump)
            {
                // 燭台頂部基準 y（由正常燭身底緣算出）
                float baseBottomY = normalWaxLocalPos.y - normalWaxLocalScale.y;
                float stumpHalfH = Mathf.Max(0.0045f, normalWaxLocalScale.y * 0.14f);
                waxTransform.localScale = new Vector3(
                    normalWaxLocalScale.x * 1.12f,
                    stumpHalfH,
                    normalWaxLocalScale.z * 1.12f);
                waxTransform.localPosition = new Vector3(
                    normalWaxLocalPos.x,
                    baseBottomY + stumpHalfH,
                    normalWaxLocalPos.z);
            }
            else
            {
                waxTransform.localPosition = normalWaxLocalPos;
                waxTransform.localScale = normalWaxLocalScale;
            }
        }

        if (waxRenderer != null)
        {
            if (waxPropBlock == null) waxPropBlock = new MaterialPropertyBlock();
            Color col = isRemovedStump
                ? charredStumpColor
                : (isEnemyInkFlame ? enemyWaxColor : normalWaxColor);
            waxRenderer.GetPropertyBlock(waxPropBlock);
            waxPropBlock.SetColor(BaseColorPropId, col);
            waxRenderer.SetPropertyBlock(waxPropBlock);
        }
    }

    private void ApplyFlameEmission(Color baseCol, float hdrIntensity)
    {
        if (flameRenderer == null) return;
        if (flamePropBlock == null) flamePropBlock = new MaterialPropertyBlock();

        Color hdrCol = baseCol * Mathf.Max(0.05f, hdrIntensity);
        flameRenderer.GetPropertyBlock(flamePropBlock);
        flamePropBlock.SetColor(BaseColorPropId, baseCol);
        flamePropBlock.SetColor(EmissionColorPropId, hdrCol);
        flameRenderer.SetPropertyBlock(flamePropBlock);
    }

    private void PlaySmokeBurst()
    {
        if (smokeParticles == null || !gameObject.activeInHierarchy) return;
        smokeParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        smokeParticles.Play();
    }

    private static void SetObjActive(Transform target, bool active)
    {
        if (target != null && target.gameObject.activeSelf != active)
        {
            target.gameObject.SetActive(active);
        }
    }
}
