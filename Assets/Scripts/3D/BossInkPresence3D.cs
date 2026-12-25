using UnityEngine;

/// <summary>
/// 階段 6（步驟 21-B）第一區域 Boss「墨」與小怪／菁英的 3D 對面暗影輪廓與「追視」眼球系統。
/// - 零額外即時 Light：雙眼與菁英單眼以 MaterialPropertyBlock HDR Emission 發光（配合 Bloom）。
/// - 依敵人與遭遇階段（墨 1/2/3 戰、沾墨學徒、墨眼監場）動態切換體型比例、前傾壓迫度、觸鬚頻率、瞳色與終戰黑墨微粒。
/// - 支援 FocusOnCard(Transform) 讓雙眼平滑轉向死死盯住被【追視】鎖定的 3D 卡牌；解除後恢復游移盯視玩家。
/// </summary>
public class BossInkPresence3D : MonoBehaviour
{
    [Header("Root & Silhouette References")]
    [SerializeField] private GameObject presenceRoot;
    [SerializeField] private Transform bodyPivot;
    [SerializeField] private Transform[] tentacleRoots = new Transform[4];
    [SerializeField] private Transform[] tentacleTips = new Transform[4];

    [Header("Dual Eyes & Elite Single Eye (HDR Emission, No Light)")]
    [SerializeField] private GameObject dualEyesGroup;
    [SerializeField] private Transform leftEyePivot;
    [SerializeField] private Transform rightEyePivot;
    [SerializeField] private Renderer leftPupilRenderer;
    [SerializeField] private Renderer rightPupilRenderer;

    [SerializeField] private GameObject eliteSingleEyeGroup;
    [SerializeField] private Transform eliteEyePivot;
    [SerializeField] private Renderer elitePupilRenderer;

    [Header("Stage 3 Ink Aura Particles")]
    [SerializeField] private ParticleSystem stage3InkParticles;

    [Header("LookAt References")]
    [SerializeField] private Table3DLayoutRef layoutRef;
    [SerializeField] private Vector3 tableCenterLookPoint = new Vector3(0f, 0.82f, -0.04f);

    [Header("Eye HDR Colors")]
    [SerializeField] private Color stage1EyeColor = new Color(0.32f, 0.78f, 0.90f, 1f);    // 微亮冰青
    [SerializeField] private Color stage2EyeColor = new Color(0.68f, 0.34f, 1.0f, 1f);     // 銳利冷紫
    [SerializeField] private Color stage3EyeColor = new Color(0.84f, 0.28f, 1.0f, 1f);     // 熾烈冷紫青
    [SerializeField] private Color mobEyeColor = new Color(0.28f, 0.64f, 0.72f, 1f);
    [SerializeField] private Color eliteEyeColor = new Color(0.76f, 0.30f, 1.0f, 1f);

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock eyePropBlock;
    private Quaternion[] tentacleBaseRots;
    private Quaternion[] tentacleTipBaseRots;
    private bool baseCaptured;

    // 動態壓迫度目標參數
    private bool isVisibleInBattle;
    private Vector3 targetBodyScale = Vector3.one;
    private Vector3 targetBodyLocalPos = Vector3.zero;
    private float tentacleSwaySpeed = 0.4f;
    private float tentacleSwayAmp = 2.5f;
    private Color targetEyeColor = new Color(0.32f, 0.78f, 0.90f, 1f);
    private float targetEyeHdr = 1.45f;
    private bool eyesDowncast;
    private Transform focusedCardTarget;

    private void Awake()
    {
        eyePropBlock = new MaterialPropertyBlock();
        CaptureTentacleBaselines();
        if (presenceRoot != null)
        {
            presenceRoot.SetActive(false);
        }
    }

    private void CaptureTentacleBaselines()
    {
        if (baseCaptured) return;
        if (tentacleRoots != null)
        {
            tentacleBaseRots = new Quaternion[tentacleRoots.Length];
            for (int i = 0; i < tentacleRoots.Length; i++)
            {
                if (tentacleRoots[i] != null) tentacleBaseRots[i] = tentacleRoots[i].localRotation;
            }
        }
        if (tentacleTips != null)
        {
            tentacleTipBaseRots = new Quaternion[tentacleTips.Length];
            for (int i = 0; i < tentacleTips.Length; i++)
            {
                if (tentacleTips[i] != null) tentacleTipBaseRots[i] = tentacleTips[i].localRotation;
            }
        }
        baseCaptured = true;
    }

    /// <summary>
    /// 依敵人 ID、遭遇階段與是否在戰鬥中動態切換暗影體型、前傾、觸鬚律動、瞳色與終戰黑墨粒子。
    /// </summary>
    public void SetEnemyPresentation(string enemyId, int encounterStage, bool inBattle)
    {
        CaptureTentacleBaselines();
        isVisibleInBattle = inBattle;

        if (presenceRoot != null && presenceRoot.activeSelf != inBattle)
        {
            presenceRoot.SetActive(inBattle);
        }

        if (!inBattle)
        {
            focusedCardTarget = null;
            SetStage3ParticlesActive(false);
            return;
        }

        string id = enemyId ?? string.Empty;
        bool isMob = id.Contains("mob") || id.Contains("apprentice");
        bool isElite = id.Contains("elite") || id.Contains("overseer");

        // 切換雙眼 vs 菁英單眼
        SetObjActive(dualEyesGroup, !isElite);
        SetObjActive(eliteSingleEyeGroup, isElite);

        // 切換 4 條觸鬚可見性（小怪僅露 2 條較短觸鬚）
        SetTentacleCountVisible(isMob ? 2 : 4);

        if (isMob)
        {
            targetBodyScale = new Vector3(0.78f, 0.78f, 0.78f);
            targetBodyLocalPos = new Vector3(0f, -0.02f, 0.04f);
            tentacleSwaySpeed = 0.75f;
            tentacleSwayAmp = 4.0f;
            targetEyeColor = mobEyeColor;
            targetEyeHdr = 1.35f;
            eyesDowncast = true;
            SetStage3ParticlesActive(false);
        }
        else if (isElite)
        {
            targetBodyScale = new Vector3(0.92f, 0.94f, 0.92f);
            targetBodyLocalPos = new Vector3(0f, 0.0f, 0.01f);
            tentacleSwaySpeed = 1.45f;
            tentacleSwayAmp = 7.0f;
            targetEyeColor = eliteEyeColor;
            targetEyeHdr = 2.35f;
            eyesDowncast = false;
            SetStage3ParticlesActive(false);
        }
        else if (encounterStage >= 3 || id.EndsWith("_3"))
        {
            // 墨・第 3 戰終局完全體：微微前傾擴大 1.12x、強觸鬚蠕動、熾烈紫青眼、啟用上升黑墨粒子
            targetBodyScale = new Vector3(1.12f, 1.12f, 1.12f);
            targetBodyLocalPos = new Vector3(0f, 0.02f, -0.045f);
            tentacleSwaySpeed = 2.35f;
            tentacleSwayAmp = 11.5f;
            targetEyeColor = stage3EyeColor;
            targetEyeHdr = 2.65f;
            eyesDowncast = false;
            SetStage3ParticlesActive(true);
        }
        else if (encounterStage == 2 || id.EndsWith("_2"))
        {
            // 墨・第 2 戰（追視）：雙眼轉銳利冷紫、觸鬚加快
            targetBodyScale = Vector3.one;
            targetBodyLocalPos = new Vector3(0f, 0.0f, -0.015f);
            tentacleSwaySpeed = 1.60f;
            tentacleSwayAmp = 8.5f;
            targetEyeColor = stage2EyeColor;
            targetEyeHdr = 2.15f;
            eyesDowncast = false;
            SetStage3ParticlesActive(false);
        }
        else
        {
            // 墨・第 1 戰（墨蝕）：靜坐陰影、觸鬚幾乎靜止、雙眼微亮低垂
            targetBodyScale = Vector3.one;
            targetBodyLocalPos = Vector3.zero;
            tentacleSwaySpeed = 0.35f;
            tentacleSwayAmp = 2.2f;
            targetEyeColor = stage1EyeColor;
            targetEyeHdr = 1.45f;
            eyesDowncast = true;
            SetStage3ParticlesActive(false);
        }

        ApplyEyeEmission(targetEyeColor, targetEyeHdr);
    }

    /// <summary>
    /// 【追視】鎖定某張 3D 卡牌時，雙眼平滑轉向死死盯住目標牌；傳 null 解除並恢復盯視玩家。
    /// </summary>
    public void FocusOnCard(Transform targetCardTransform)
    {
        focusedCardTarget = targetCardTransform;
    }

    private void Update()
    {
        if (!isVisibleInBattle || presenceRoot == null || !presenceRoot.activeInHierarchy)
        {
            return;
        }

        float dt = Time.deltaTime;
        float t = Time.time;
        float smooth = 1f - Mathf.Exp(-5.5f * dt);

        // 1. 暗影身軀低頻呼吸與階段前傾／縮放過渡
        if (bodyPivot != null)
        {
            float breatheY = Mathf.Sin(t * 1.15f) * 0.008f;
            bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, targetBodyScale, smooth);
            bodyPivot.localPosition = Vector3.Lerp(
                bodyPivot.localPosition,
                targetBodyLocalPos + new Vector3(0f, breatheY, 0f),
                smooth);
        }

        // 2. 4 條分段暗墨觸鬚正弦波緩慢蠕動
        UpdateTentacles(t);

        // 3. 雙眼／單眼 LookAt（追視鎖定牌 vs 玩家鏡頭與桌心游移）
        UpdateEyeGaze(dt, t);
    }

    private void UpdateTentacles(float t)
    {
        if (tentacleRoots == null || tentacleBaseRots == null) return;

        for (int i = 0; i < tentacleRoots.Length; i++)
        {
            Transform root = tentacleRoots[i];
            if (root == null || !root.gameObject.activeSelf) continue;

            float phase = i * 1.45f;
            float sideSign = (i % 2 == 0) ? 1f : -1f;
            float swayZ = Mathf.Sin(t * tentacleSwaySpeed + phase) * tentacleSwayAmp * sideSign;
            float swayX = Mathf.Cos(t * tentacleSwaySpeed * 0.72f + phase) * (tentacleSwayAmp * 0.45f);
            root.localRotation = tentacleBaseRots[i] * Quaternion.Euler(swayX, 0f, swayZ);

            if (tentacleTips != null && i < tentacleTips.Length && tentacleTips[i] != null && tentacleTipBaseRots != null)
            {
                float tipZ = Mathf.Sin(t * tentacleSwaySpeed + phase - 0.85f) * (tentacleSwayAmp * 1.35f) * sideSign;
                tentacleTips[i].localRotation = tentacleTipBaseRots[i] * Quaternion.Euler(swayX * 0.8f, 0f, tipZ);
            }
        }
    }

    private void UpdateEyeGaze(float dt, float t)
    {
        Vector3 lookTarget;
        if (focusedCardTarget != null && focusedCardTarget.gameObject.activeInHierarchy)
        {
            lookTarget = focusedCardTarget.position;
        }
        else
        {
            Camera cam = (layoutRef != null && layoutRef.MainCamera != null) ? layoutRef.MainCamera : Camera.main;
            Vector3 playerPoint = cam != null ? cam.transform.position : new Vector3(0.24f, 1.84f, -1.68f);
            if (eyesDowncast)
            {
                // 第 1 戰低垂眼神：偏向牌桌中央游移
                float drift = 0.5f + 0.5f * Mathf.Sin(t * 0.42f);
                lookTarget = Vector3.Lerp(tableCenterLookPoint, playerPoint + Vector3.down * 0.45f, drift * 0.55f);
            }
            else
            {
                float drift = 0.5f + 0.5f * Mathf.Sin(t * 0.58f);
                lookTarget = Vector3.Lerp(tableCenterLookPoint, playerPoint, 0.45f + drift * 0.50f);
            }
        }

        float turnSpeed = focusedCardTarget != null ? 10f : 4.2f;
        float lerpT = 1f - Mathf.Exp(-turnSpeed * dt);

        RotateEyeToward(leftEyePivot, lookTarget, lerpT);
        RotateEyeToward(rightEyePivot, lookTarget, lerpT);
        RotateEyeToward(eliteEyePivot, lookTarget, lerpT);

        // 追視鎖定時瞳孔亮度略微聚焦增強
        float focusBoost = focusedCardTarget != null ? 1.25f : 1.0f;
        float subtlePulse = 1f + Mathf.Sin(t * 3.2f) * 0.06f;
        ApplyEyeEmission(targetEyeColor, targetEyeHdr * focusBoost * subtlePulse);
    }

    private static void RotateEyeToward(Transform eyePivot, Vector3 worldTarget, float lerpT)
    {
        if (eyePivot == null || !eyePivot.gameObject.activeInHierarchy) return;
        Vector3 dir = worldTarget - eyePivot.position;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion desired = Quaternion.LookRotation(dir.normalized, Vector3.up);
        eyePivot.rotation = Quaternion.Slerp(eyePivot.rotation, desired, lerpT);
    }

    private void ApplyEyeEmission(Color baseColor, float hdrIntensity)
    {
        if (eyePropBlock == null) eyePropBlock = new MaterialPropertyBlock();
        Color hdr = baseColor * Mathf.Max(0.2f, hdrIntensity);

        ApplySingleRendererEmission(leftPupilRenderer, baseColor, hdr);
        ApplySingleRendererEmission(rightPupilRenderer, baseColor, hdr);
        ApplySingleRendererEmission(elitePupilRenderer, baseColor, hdr);
    }

    private void ApplySingleRendererEmission(Renderer r, Color baseCol, Color hdrCol)
    {
        if (r == null) return;
        r.GetPropertyBlock(eyePropBlock);
        eyePropBlock.SetColor(BaseColorPropId, baseCol);
        eyePropBlock.SetColor(EmissionColorPropId, hdrCol);
        r.SetPropertyBlock(eyePropBlock);
    }

    private void SetTentacleCountVisible(int visibleCount)
    {
        if (tentacleRoots == null) return;
        for (int i = 0; i < tentacleRoots.Length; i++)
        {
            if (tentacleRoots[i] != null)
            {
                tentacleRoots[i].gameObject.SetActive(i < visibleCount);
            }
        }
    }

    private void SetStage3ParticlesActive(bool active)
    {
        if (stage3InkParticles == null) return;
        if (active)
        {
            if (!stage3InkParticles.isPlaying) stage3InkParticles.Play();
        }
        else
        {
            if (stage3InkParticles.isPlaying) stage3InkParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private static void SetObjActive(GameObject go, bool active)
    {
        if (go != null && go.activeSelf != active)
        {
            go.SetActive(active);
        }
    }
}
