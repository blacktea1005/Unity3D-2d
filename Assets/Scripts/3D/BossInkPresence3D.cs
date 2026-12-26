using UnityEngine;

/// <summary>
/// 階段 6（步驟 21-B）第一區域 Boss「墨」與小怪／菁英的 3D 連帽斗篷實體模型與「追視」眼球系統。
/// - 支援外部 3D 連帽斗篷 FBX（Assets/Art/Models/Boss/Ink/），自動套用 URP Lit 消光暗黑布料覆寫（Smoothness 0.05~0.1、Metallic 0），消除亮面塑膠反光並保留古銅扣環輪廓。
/// - 零額外即時 Light：兜帽陰影內的雙眼／菁英單眼以 MaterialPropertyBlock HDR Emission 發光（配合 Bloom）。
/// - 依敵人與遭遇階段（墨 1/2/3 戰、沾墨學徒、墨眼監場）動態切換體型比例、前傾壓迫度、瞳色與暗影黑墨微粒；發動【追視】時雙眼平滑 LookAt 死盯目標 Card3D。
/// </summary>
public class BossInkPresence3D : MonoBehaviour
{
    [Header("Root & Silhouette References")]
    [SerializeField] private GameObject presenceRoot;
    [SerializeField] private Transform bodyPivot;
    [SerializeField] private GameObject cloakModelPrefab;
    [SerializeField] private Transform cloakModelMount;
    [SerializeField] private Vector3 cloakLocalEuler = new Vector3(90f, 0f, 0f);
    [SerializeField] private Vector3 cloakMountEuler = new Vector3(0f, 180f, 0f);
    [SerializeField] private Renderer[] cloakRenderers = new Renderer[0];
    [SerializeField] private Light rimLight;

    [Header("Matte Dark Cloth Material Overrides (URP Lit)")]
    [SerializeField] private bool applyMatteClothOverrides = true;
    [SerializeField] private Color cloakBaseColorTint = new Color(0.62f, 0.64f, 0.68f, 1f); // 保留原貼圖的自然深灰調（不死黑、不透明）
    [SerializeField, Range(0f, 0.25f)] private float cloakSmoothness = 0.10f;
    [SerializeField, Range(0f, 1f)] private float cloakMetallic = 0.0f;

    [Header("Hood Interior Eye Alignment")]
    [SerializeField] private Vector3 dualEyesCenterLocalPos = new Vector3(0f, 0.6786f, -0.148f);
    [SerializeField] private float dualEyeHalfSpacing = 0.048f;
    [SerializeField] private Vector3 eliteEyeLocalPos = new Vector3(0f, 0.6786f, -0.156f);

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
    [SerializeField] private Color stage1EyeColor = new Color(0.28f, 0.84f, 1.0f, 1f);     // 明亮冰藍青
    [SerializeField] private Color stage2EyeColor = new Color(0.66f, 0.36f, 1.0f, 1f);     // 銳利冷紫
    [SerializeField] private Color stage3EyeColor = new Color(0.84f, 0.30f, 1.0f, 1f);     // 熾烈冷紫青
    [SerializeField] private Color mobEyeColor = new Color(0.28f, 0.72f, 0.84f, 1f);
    [SerializeField] private Color eliteEyeColor = new Color(0.76f, 0.32f, 1.0f, 1f);

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");
    private static readonly int SmoothnessPropId = Shader.PropertyToID("_Smoothness");
    private static readonly int MetallicPropId = Shader.PropertyToID("_Metallic");

    public bool HasCloakModel => cloakModelPrefab != null;

    private MaterialPropertyBlock eyePropBlock;
    private MaterialPropertyBlock cloakPropBlock;

    // 動態壓迫度目標參數（嚴格等比例縮放，並朝 -Z 玩家方向微幅前傾 8°~12° 營造俯視壓迫感）
    private bool isVisibleInBattle;
    private Vector3 targetBodyScale = Vector3.one;
    private Vector3 targetBodyLocalPos = Vector3.zero;
    private float targetLeanForwardDeg = 10f;
    private Color targetEyeColor = new Color(0.28f, 0.84f, 1.0f, 1f);
    private float targetEyeHdr = 2.15f;
    private bool eyesDowncast;
    private Transform focusedCardTarget;

    private void Awake()
    {
        eyePropBlock = new MaterialPropertyBlock();
        cloakPropBlock = new MaterialPropertyBlock();
        SyncCloakVisibilityAndMatteMaterial();
        ApplyEyeLocalOffsets();
        if (presenceRoot != null)
        {
            presenceRoot.SetActive(false);
        }
        if (rimLight != null)
        {
            rimLight.enabled = false;
        }
    }

    private void OnValidate()
    {
        ApplyEyeLocalOffsets();
        if (Application.isPlaying)
        {
            SyncCloakVisibilityAndMatteMaterial();
        }
    }

    public void SyncCloakVisibilityAndMatteMaterial()
    {
        if (cloakModelMount != null)
        {
            // 父節點控制繞 Y 軸 180° 轉正（不與 FBX 自身 X=90 軸向打架）
            cloakModelMount.localEulerAngles = cloakMountEuler;
            if (cloakModelMount.childCount > 0)
            {
                cloakModelMount.GetChild(0).localEulerAngles = cloakLocalEuler;
            }
        }

        if (!applyMatteClothOverrides || cloakRenderers == null || cloakRenderers.Length == 0)
        {
            return;
        }

        if (cloakPropBlock == null) cloakPropBlock = new MaterialPropertyBlock();
        float clampedSmoothness = Mathf.Clamp(cloakSmoothness, 0.05f, 0.18f);
        float clampedMetallic = Mathf.Clamp01(cloakMetallic);
        Color opaqueTint = new Color(cloakBaseColorTint.r, cloakBaseColorTint.g, cloakBaseColorTint.b, 1f);

        for (int i = 0; i < cloakRenderers.Length; i++)
        {
            Renderer r = cloakRenderers[i];
            if (r == null) continue;
            r.GetPropertyBlock(cloakPropBlock);
            cloakPropBlock.SetColor(BaseColorPropId, opaqueTint);
            cloakPropBlock.SetFloat(SmoothnessPropId, clampedSmoothness);
            cloakPropBlock.SetFloat(MetallicPropId, clampedMetallic);
            r.SetPropertyBlock(cloakPropBlock);
        }
    }

    public void ApplyEyeLocalOffsets()
    {
        if (leftEyePivot != null)
        {
            leftEyePivot.localPosition = dualEyesCenterLocalPos + new Vector3(-dualEyeHalfSpacing, 0f, 0f);
        }
        if (rightEyePivot != null)
        {
            rightEyePivot.localPosition = dualEyesCenterLocalPos + new Vector3(dualEyeHalfSpacing, 0f, 0f);
        }
        if (eliteEyePivot != null)
        {
            eliteEyePivot.localPosition = eliteEyeLocalPos;
        }
    }

    /// <summary>
    /// 依敵人 ID、遭遇階段與是否在戰鬥中動態切換斗篷等比縮放、前傾壓迫度、瞳色與終戰黑墨粒子。
    /// </summary>
    public void SetEnemyPresentation(string enemyId, int encounterStage, bool inBattle)
    {
        isVisibleInBattle = inBattle;

        if (presenceRoot != null && presenceRoot.activeSelf != inBattle)
        {
            presenceRoot.SetActive(inBattle);
        }

        if (rimLight != null)
        {
            rimLight.enabled = inBattle;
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

        if (isMob)
        {
            targetBodyScale = Vector3.one * 0.80f;
            targetBodyLocalPos = new Vector3(0f, -0.02f, 0.04f);
            targetLeanForwardDeg = 6f;
            targetEyeColor = mobEyeColor;
            targetEyeHdr = 1.75f;
            eyesDowncast = true;
            SetStage3ParticlesActive(false);
        }
        else if (isElite)
        {
            targetBodyScale = Vector3.one * 0.94f;
            targetBodyLocalPos = new Vector3(0f, 0.0f, 0.01f);
            targetLeanForwardDeg = 9f;
            targetEyeColor = eliteEyeColor;
            targetEyeHdr = 2.75f;
            eyesDowncast = false;
            SetStage3ParticlesActive(true);
        }
        else if (encounterStage >= 3 || id.EndsWith("_3"))
        {
            // 墨・第 3 戰終局完全體：等比放大 1.08x、前傾 12°、熾烈紫青眼、背後黑紫暗影霧氣全開
            targetBodyScale = Vector3.one * 1.08f;
            targetBodyLocalPos = new Vector3(0f, 0.01f, -0.04f);
            targetLeanForwardDeg = 12f;
            targetEyeColor = stage3EyeColor;
            targetEyeHdr = 3.10f;
            eyesDowncast = false;
            SetStage3ParticlesActive(true);
        }
        else if (encounterStage == 2 || id.EndsWith("_2"))
        {
            // 墨・第 2 戰（追視）：前傾 10°、雙眼轉銳利冷紫、背後黑紫霧氣湧動
            targetBodyScale = Vector3.one;
            targetBodyLocalPos = new Vector3(0f, 0.0f, -0.015f);
            targetLeanForwardDeg = 10f;
            targetEyeColor = stage2EyeColor;
            targetEyeHdr = 2.65f;
            eyesDowncast = false;
            SetStage3ParticlesActive(true);
        }
        else
        {
            // 墨・第 1 戰（墨蝕）：前傾 8° 俯視牌桌、明亮藍青雙眼、背後低調黑紫霧氣
            targetBodyScale = Vector3.one;
            targetBodyLocalPos = Vector3.zero;
            targetLeanForwardDeg = 8.5f;
            targetEyeColor = stage1EyeColor;
            targetEyeHdr = 2.15f;
            eyesDowncast = true;
            SetStage3ParticlesActive(true);
        }

        ApplyEyeEmission(targetEyeColor, targetEyeHdr);
        SyncCloakVisibilityAndMatteMaterial();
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

        // 1. 暗影身軀低頻呼吸、朝 -Z 玩家方向微幅前傾（8°~12°）與等比縮放過渡
        if (bodyPivot != null)
        {
            float breatheY = Mathf.Sin(t * 1.15f) * 0.008f;
            bodyPivot.localScale = Vector3.Lerp(bodyPivot.localScale, targetBodyScale, smooth);
            bodyPivot.localPosition = Vector3.Lerp(
                bodyPivot.localPosition,
                targetBodyLocalPos + new Vector3(0f, breatheY, 0f),
                smooth);
            Quaternion desiredLean = Quaternion.Euler(-targetLeanForwardDeg, 0f, 0f);
            bodyPivot.localRotation = Quaternion.Slerp(bodyPivot.localRotation, desiredLean, smooth);
        }

        // 2. 雙眼／單眼 LookAt（追視鎖定牌 vs 玩家鏡頭與桌心游移）
        UpdateEyeGaze(dt, t);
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
