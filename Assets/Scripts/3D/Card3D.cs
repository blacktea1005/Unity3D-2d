using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 階段 6（步驟 20-B）3D 實體雙面撲克牌表現元件（完整實作 ICardView）。
/// - 實體尺寸約 0.21m × 0.30m × 0.006m，低反光象牙紙白（#ECE6DA, Smoothness 0.08）。
/// - 正面（+Y 偏移 +0.004m）與背面（-Y 偏移 -0.004m）使用無 GraphicRaycaster 的 World Space Canvas，杜絕 Z-Fighting 與誤觸 EventSystem。
/// - 完整支援 4 款成就牌背（OnEnable 訂閱 AchievementManager.OnCardBackChanged），RoyalDecree 啟用真實金屬鎏金邊框反光。
/// - 由 BattlePresenter3D 的雙道防穿透射線統一呼叫 SetHovered / TriggerClick。
/// </summary>
public class Card3D : MonoBehaviour, ICardView
{
    [Header("3D Structure & Colliders")]
    [SerializeField] private Transform visualPivot;
    [SerializeField] private GameObject solidCardRoot;
    [SerializeField] private Collider cardCollider;
    [SerializeField] private Renderer cardBodyRenderer;
    [SerializeField] private Renderer[] backBorderRenderers = new Renderer[4];
    [SerializeField] private GameObject removedHoleVisual;

    [Header("Front Face (World Space Canvas, +0.004m)")]
    [SerializeField] private Image frontPaperBgImage;
    [SerializeField] private TMP_Text cornerRankText;
    [SerializeField] private TMP_Text cornerSuitText;
    [SerializeField] private TMP_Text bottomCornerRankText;
    [SerializeField] private TMP_Text bottomCornerSuitText;
    [SerializeField] private TMP_Text centerRankText;
    [SerializeField] private TMP_Text centerSuitText;
    [SerializeField] private GameObject enchantmentBadgeRoot;
    [SerializeField] private Image enchantmentBadgeBg;
    [SerializeField] private TMP_Text enchantmentBadgeText;
    [SerializeField] private TMP_Text stateTagText;
    [SerializeField] private GameObject frontInkOverlay;
    [SerializeField] private GameObject frontLockOverlay;
    [SerializeField] private GameObject frontSealBadge;
    [SerializeField] private GameObject frontTempCopyFrame;
    [SerializeField] private GameObject frontHighlightFrame;
    [SerializeField] private Image frontHighlightImage;

    [Header("Back Face (World Space Canvas, -0.004m)")]
    [SerializeField] private Image backBaseImage;
    [SerializeField] private Image backInnerBorderImage;
    [SerializeField] private Outline backInnerBorderOutline;
    [SerializeField] private TMP_Text backEmblemText;
    [SerializeField] private GameObject backInkOverlay;
    [SerializeField] private GameObject backHighlightFrame;
    [SerializeField] private Image backHighlightImage;

    [Header("Ink Mist & Wipe Dispel Particles (Step 21-B)")]
    [SerializeField] private ParticleSystem inkMistParticles;
    [SerializeField] private ParticleSystem inkDispelParticles;
    [SerializeField] private CanvasGroup frontInkCanvasGroup;
    [SerializeField] private CanvasGroup backInkCanvasGroup;
    [SerializeField] private float inkFadeOutDuration = 0.30f;
    [SerializeField] private Color trackingGazeFrameColor = new Color(0.68f, 0.32f, 0.98f, 0.92f);

    [Header("Colors (Projector-Friendly High Contrast)")]
    [SerializeField] private Color redSuitColor = new Color(0.74f, 0.10f, 0.14f, 1f);
    [SerializeField] private Color blackSuitColor = new Color(0.08f, 0.08f, 0.10f, 1f);
    [SerializeField] private Color ivoryPaperColor = new Color(0.925f, 0.902f, 0.855f, 1f); // #ECE6DA
    [SerializeField] private Color lockedPaperColor = new Color(0.89f, 0.83f, 0.95f, 1f);
    [SerializeField] private Color sealedPaperColor = new Color(0.95f, 0.89f, 0.76f, 1f);
    [SerializeField] private Color wildcardPaperColor = new Color(0.96f, 0.90f, 0.66f, 1f);
    [SerializeField] private Color curseBlankPaperColor = new Color(0.24f, 0.25f, 0.30f, 1f);
    [SerializeField] private Color tempCopyPaperColor = new Color(0.83f, 0.93f, 0.96f, 1f);
    [SerializeField] private Color hoverSelectedFrameColor = new Color(0.98f, 0.78f, 0.24f, 1f);
    [SerializeField] private Color interactableFrameColor = new Color(0.32f, 0.78f, 0.96f, 0.95f);

    [Header("Animation & Lift Settings")]
    [SerializeField] private float hoverLiftY = 0.02f;
    [SerializeField] private float selectedLiftY = 0.04f;
    [SerializeField] private float flipDuration = 0.30f;
    [SerializeField] private float flipArcHeight = 0.13f;
    [SerializeField] private float dealDuration = 0.28f;
    [SerializeField] private float dealArcHeight = 0.16f;
    [SerializeField] private float liftSmoothSpeed = 14f;

    public event Action<ICardView> OnCardClicked;

    public Card CurrentCard { get; private set; }
    public bool IsFaceUp { get; private set; }
    public bool IsSelected => isSelected;
    public bool IsInked { get; private set; }
    public bool IsLocked { get; private set; }
    public bool IsSealed { get; private set; }
    public CardEnchantment Enchantment { get; private set; }
    public bool IsTemporaryCopy { get; private set; }
    public bool IsRemoved { get; private set; }
    public bool IsInteractable => isInteractable;
    public bool IsHovered => isHovered;
    public Transform VisualPivot => visualPivot != null ? visualPivot : transform;

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int MetallicPropId = Shader.PropertyToID("_Metallic");
    private static readonly int SmoothnessPropId = Shader.PropertyToID("_Smoothness");
    private static readonly int EmissionColorPropId = Shader.PropertyToID("_EmissionColor");

    private MaterialPropertyBlock borderPropBlock;
    private bool isSelected;
    private bool isInteractable;
    private bool isHovered;
    private Coroutine inkFadeRoutine;

    // 0 = 背面朝上（蓋牌），1 = 正面朝上（翻開）
    private float currentFlip01;
    private float targetFlip01;
    private float currentLiftY;
    private Vector3 shakeOffsetLocal;
    private Coroutine dealRoutine;
    private bool isDealing;
    private Vector3 homeWorldPos;
    private Quaternion homeWorldRot;
    private bool homePoseCaptured;

    private void Awake()
    {
        borderPropBlock = new MaterialPropertyBlock();
        CaptureHomePose();
        ApplyVisualPoseImmediate();
    }

    private void OnEnable()
    {
        AchievementManager.OnCardBackChanged += ApplyCardBackStyle;
        ApplyCardBackStyle(AchievementManager.GetSelectedCardBack());
    }

    private void OnDisable()
    {
        AchievementManager.OnCardBackChanged -= ApplyCardBackStyle;
        StopDealAnimationIfRunning();
        StopInkFadeIfRunning();
        SetInkMistPlaying(false);
    }

    private void OnDestroy()
    {
        AchievementManager.OnCardBackChanged -= ApplyCardBackStyle;
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (!Mathf.Approximately(currentFlip01, targetFlip01))
        {
            float step = flipDuration > 0.001f ? dt / flipDuration : 1f;
            currentFlip01 = Mathf.MoveTowards(currentFlip01, targetFlip01, step);
        }

        float desiredLift = 0f;
        if (!IsRemoved && !isDealing)
        {
            if (isSelected)
                desiredLift = selectedLiftY;
            else if (isHovered)
                desiredLift = hoverLiftY;
        }

        float smooth = 1f - Mathf.Exp(-liftSmoothSpeed * dt);
        currentLiftY = Mathf.Lerp(currentLiftY, desiredLift, smooth);

        ApplyVisualPose();

        // 追視鎖定徽記微脈動
        if (frontLockOverlay != null && frontLockOverlay.activeSelf)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.08f;
            frontLockOverlay.transform.localScale = new Vector3(pulse, pulse, 1f);
        }
    }

    public void CaptureHomePose()
    {
        homeWorldPos = transform.position;
        homeWorldRot = transform.rotation;
        homePoseCaptured = true;
    }

    public void RestoreHomePoseImmediate()
    {
        StopDealAnimationIfRunning();
        if (homePoseCaptured)
        {
            transform.position = homeWorldPos;
            transform.rotation = homeWorldRot;
        }
        shakeOffsetLocal = Vector3.zero;
        ApplyVisualPose();
    }

    public void SetShakeOffset(Vector3 localOffset)
    {
        shakeOffsetLocal = localOffset;
        ApplyVisualPose();
    }

    /// <summary>
    /// 飛牌入場動畫：從牌堆位置以輕拋弧線飛至指定錨點。
    /// </summary>
    public Coroutine PlayDealFrom(Vector3 deckWorldPos, Vector3 targetPos, Quaternion targetRot, float delay)
    {
        StopDealAnimationIfRunning();
        homeWorldPos = targetPos;
        homeWorldRot = targetRot;
        homePoseCaptured = true;

        if (!gameObject.activeInHierarchy)
        {
            transform.position = targetPos;
            transform.rotation = targetRot;
            return null;
        }

        dealRoutine = StartCoroutine(DealFromCoroutine(deckWorldPos, targetPos, targetRot, delay));
        return dealRoutine;
    }

    private IEnumerator DealFromCoroutine(Vector3 deckWorldPos, Vector3 targetPos, Quaternion targetRot, float delay)
    {
        isDealing = true;
        transform.position = deckWorldPos;
        transform.rotation = Quaternion.Euler(0f, 8f, 0f);

        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        AudioManager.Instance?.PlayCardDeal();

        float dur = Mathf.Max(0.05f, dealDuration);
        float elapsed = 0f;
        Quaternion startRot = transform.rotation;

        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / dur);
            float eased = 1f - Mathf.Pow(1f - t, 3f); // EaseOutCubic
            Vector3 pos = Vector3.Lerp(deckWorldPos, targetPos, eased);
            pos.y += Mathf.Sin(t * Mathf.PI) * dealArcHeight;
            transform.position = pos;
            transform.rotation = Quaternion.Slerp(startRot, targetRot, eased);
            yield return null;
        }

        transform.position = targetPos;
        transform.rotation = targetRot;
        isDealing = false;
        dealRoutine = null;
    }

    public void StopDealAnimationIfRunning()
    {
        if (dealRoutine != null)
        {
            StopCoroutine(dealRoutine);
            dealRoutine = null;
        }
        isDealing = false;
    }

    public void Setup(Card card, bool faceUp)
    {
        CurrentCard = card;
        IsFaceUp = faceUp;
        IsInked = false;
        IsLocked = false;
        IsSealed = card != null && card.isSealed;
        Enchantment = card != null ? card.enchantment : CardEnchantment.None;
        IsTemporaryCopy = false;
        IsRemoved = false;
        isSelected = false;
        isHovered = false;

        targetFlip01 = faceUp ? 1f : 0f;
        currentFlip01 = targetFlip01;

        StopInkFadeIfRunning();
        ResetInkOverlayAlpha(1f);
        SetInkMistPlaying(false);

        ApplyCardBackStyle(AchievementManager.GetSelectedCardBack());
        RefreshVisuals();
        ApplyVisualPoseImmediate();
    }

    public void SetFaceUp(bool faceUp)
    {
        IsFaceUp = faceUp;
        targetFlip01 = faceUp ? 1f : 0f;
        RefreshVisuals();
    }

    /// <summary>
    /// 平滑翻牌動畫（沿牌軸旋轉 180° 搭配輕微拋起弧線，附逾時防呆絕不卡死協程）。
    /// </summary>
    public IEnumerator PlayFlipAnimation(bool faceUp)
    {
        SetFaceUp(faceUp);
        float target = faceUp ? 1f : 0f;

        if (!gameObject.activeInHierarchy || Mathf.Approximately(currentFlip01, target))
        {
            currentFlip01 = target;
            ApplyVisualPose();
            yield break;
        }

        AudioManager.Instance?.PlayCardFlip();

        float maxWait = Mathf.Max(0.45f, flipDuration * 2.5f);
        float elapsed = 0f;
        while (!Mathf.Approximately(currentFlip01, target) && elapsed < maxWait)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        currentFlip01 = target;
        ApplyVisualPose();
    }

    public void SetInked(bool inked)
    {
        bool wasInked = IsInked;
        IsInked = inked;

        if (inked)
        {
            StopInkFadeIfRunning();
            ResetInkOverlayAlpha(1f);
            SetInkMistPlaying(true);
            RefreshVisuals();
            return;
        }

        // 清墨防呆與驅散特效：從沾墨變為乾淨時自動翻回正面、停止黑霧並觸發橫向驅散爆發＋覆蓋層 0.3s 平滑淡出
        SetInkMistPlaying(false);
        if (wasInked)
        {
            IsFaceUp = true;
            targetFlip01 = 1f;
            PlayInkDispelBurst();
            AudioManager.Instance?.PlayClothWipe();
            RefreshVisuals(keepInkOverlaysForFadeOut: true);
            StartInkOverlayFadeOut();
            return;
        }

        StopInkFadeIfRunning();
        RefreshVisuals();
    }

    private void SetInkMistPlaying(bool play)
    {
        if (inkMistParticles == null) return;
        if (play && gameObject.activeInHierarchy)
        {
            if (!inkMistParticles.isPlaying) inkMistParticles.Play();
        }
        else
        {
            if (inkMistParticles.isPlaying) inkMistParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private void PlayInkDispelBurst()
    {
        if (inkDispelParticles == null || !gameObject.activeInHierarchy) return;
        inkDispelParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        inkDispelParticles.Play();
    }

    private void StartInkOverlayFadeOut()
    {
        StopInkFadeIfRunning();
        if (!gameObject.activeInHierarchy || (frontInkCanvasGroup == null && backInkCanvasGroup == null))
        {
            SetObjActive(frontInkOverlay, false);
            SetObjActive(backInkOverlay, false);
            return;
        }
        inkFadeRoutine = StartCoroutine(FadeOutInkOverlaysCoroutine());
    }

    private IEnumerator FadeOutInkOverlaysCoroutine()
    {
        SetObjActive(frontInkOverlay, true);
        SetObjActive(backInkOverlay, true);
        ResetInkOverlayAlpha(1f);

        float dur = Mathf.Max(0.08f, inkFadeOutDuration);
        float elapsed = 0f;
        while (elapsed < dur)
        {
            elapsed += Time.deltaTime;
            float alpha = 1f - Mathf.Clamp01(elapsed / dur);
            ResetInkOverlayAlpha(alpha);
            yield return null;
        }

        ResetInkOverlayAlpha(1f);
        SetObjActive(frontInkOverlay, false);
        SetObjActive(backInkOverlay, false);
        inkFadeRoutine = null;
    }

    private void StopInkFadeIfRunning()
    {
        if (inkFadeRoutine != null)
        {
            StopCoroutine(inkFadeRoutine);
            inkFadeRoutine = null;
        }
    }

    private void ResetInkOverlayAlpha(float alpha)
    {
        if (frontInkCanvasGroup != null) frontInkCanvasGroup.alpha = alpha;
        if (backInkCanvasGroup != null) backInkCanvasGroup.alpha = alpha;
    }

    public void SetLocked(bool locked)
    {
        IsLocked = locked;
        RefreshVisuals();
    }

    public void SetSealed(bool sealedState)
    {
        IsSealed = sealedState;
        RefreshVisuals();
    }

    public void SetEnchantment(CardEnchantment enchantment)
    {
        Enchantment = enchantment;
        RefreshVisuals();
    }

    public void SetTemporaryCopy(bool isTemp)
    {
        IsTemporaryCopy = isTemp;
        RefreshVisuals();
    }

    public void SetRemoved(bool removed)
    {
        IsRemoved = removed;
        if (removed)
        {
            CurrentCard = null;
            IsInked = false;
            IsLocked = false;
            IsSealed = false;
            Enchantment = CardEnchantment.None;
            IsTemporaryCopy = false;
            isSelected = false;
            isHovered = false;
            StopInkFadeIfRunning();
            SetInkMistPlaying(false);
        }

        RefreshVisuals();
    }

    public void SetSelected(bool selected)
    {
        isSelected = selected;
        RefreshHighlightFrames();
    }

    public void SetInteractable(bool interactable)
    {
        isInteractable = interactable;
        RefreshHighlightFrames();
    }

    /// <summary>
    /// 由 BattlePresenter3D 射線統一控制懸停抬升與高亮框（禁止直接掛 PhysicsRaycaster 衝突）。
    /// </summary>
    public void SetHovered(bool hovered)
    {
        bool next = hovered && !IsRemoved;
        if (isHovered == next) return;
        isHovered = next;
        RefreshHighlightFrames();
    }

    /// <summary>
    /// 由 BattlePresenter3D 通過雙道防穿透檢查後觸發左鍵點擊事件。
    /// </summary>
    public void TriggerClick()
    {
        if (!isInteractable || IsRemoved)
        {
            return;
        }

        OnCardClicked?.Invoke(this);
    }

    /// <summary>
    /// 套用 4 款成就牌背主題（RoyalDecree 額外拉高金屬度與光滑度，翻牌經吊燈下呈現真實鎏金反光）。
    /// </summary>
    public void ApplyCardBackStyle(CardBackStyle style)
    {
        CardBackPalette palette = AchievementManager.GetCardBackVisualPalette(style);

        if (backBaseImage != null)
        {
            backBaseImage.color = palette.BaseColor;
        }

        if (backInnerBorderImage != null)
        {
            backInnerBorderImage.color = new Color(palette.BaseColor.r, palette.BaseColor.g, palette.BaseColor.b, 0.06f);
        }

        if (backInnerBorderOutline != null)
        {
            backInnerBorderOutline.effectColor = palette.BorderColor;
        }

        if (backEmblemText != null)
        {
            bool hasEmblem = !string.IsNullOrEmpty(palette.EmblemText);
            backEmblemText.gameObject.SetActive(hasEmblem);
            if (hasEmblem)
            {
                backEmblemText.text = palette.EmblemText;
                backEmblemText.color = palette.AccentColor;
            }
        }

        // 3D 實體牌背金屬框條材質（RoyalDecree 皇家敕令黑金啟用高 Metallic / Smoothness 鎏金反光）
        bool isRoyal = style == CardBackStyle.RoyalDecree;
        if (backBorderRenderers != null && backBorderRenderers.Length > 0)
        {
            if (borderPropBlock == null) borderPropBlock = new MaterialPropertyBlock();
            Color borderColor = palette.BorderColor;
            float metallic = isRoyal ? 0.92f : (style == CardBackStyle.SilverVeil ? 0.65f : 0.28f);
            float smoothness = isRoyal ? 0.88f : (style == CardBackStyle.SilverVeil ? 0.62f : 0.36f);
            Color emission = isRoyal ? borderColor * 0.28f : Color.black;

            for (int i = 0; i < backBorderRenderers.Length; i++)
            {
                Renderer r = backBorderRenderers[i];
                if (r == null) continue;
                r.GetPropertyBlock(borderPropBlock);
                borderPropBlock.SetColor(BaseColorPropId, borderColor);
                borderPropBlock.SetFloat(MetallicPropId, metallic);
                borderPropBlock.SetFloat(SmoothnessPropId, smoothness);
                borderPropBlock.SetColor(EmissionColorPropId, emission);
                r.SetPropertyBlock(borderPropBlock);
            }
        }
    }

    private void RefreshVisuals(bool keepInkOverlaysForFadeOut = false)
    {
        if (cardCollider != null)
        {
            cardCollider.enabled = !IsRemoved;
        }

        if (solidCardRoot != null)
        {
            solidCardRoot.SetActive(!IsRemoved);
        }

        if (removedHoleVisual != null)
        {
            removedHoleVisual.SetActive(IsRemoved);
        }

        if (IsRemoved)
        {
            SetObjActive(frontInkOverlay, false);
            SetObjActive(backInkOverlay, false);
            SetObjActive(frontLockOverlay, false);
            SetObjActive(frontSealBadge, false);
            SetObjActive(frontTempCopyFrame, false);
            SetObjActive(enchantmentBadgeRoot, false);
            RefreshHighlightFrames();
            return;
        }

        // 正反兩面皆同步墨蝕覆蓋層，確保 0 幀洩漏（若正播 0.3s 驅散淡出則暫留由協程關閉）
        if (!keepInkOverlaysForFadeOut)
        {
            SetObjActive(frontInkOverlay, IsInked);
            SetObjActive(backInkOverlay, IsInked);
        }
        SetObjActive(frontLockOverlay, IsLocked && !IsInked);
        SetObjActive(frontSealBadge, IsSealed && !IsInked);
        SetObjActive(frontTempCopyFrame, IsTemporaryCopy && !IsInked);

        // 正面紙底色
        Color paperColor = ivoryPaperColor;
        if (CurrentCard != null && CurrentCard.isCurseBlank)
            paperColor = curseBlankPaperColor;
        else if (CurrentCard != null && CurrentCard.isWildcard)
            paperColor = wildcardPaperColor;
        else if (IsLocked)
            paperColor = lockedPaperColor;
        else if (IsSealed)
            paperColor = sealedPaperColor;
        else if (IsTemporaryCopy)
            paperColor = tempCopyPaperColor;

        if (frontPaperBgImage != null)
        {
            frontPaperBgImage.color = paperColor;
        }

        // 正面點數、花色與狀態文字（沾墨時清空正面底字，避免任何邊緣透漏）
        if (IsInked || CurrentCard == null)
        {
            SetText(cornerRankText, string.Empty, blackSuitColor);
            SetText(cornerSuitText, string.Empty, blackSuitColor);
            SetText(bottomCornerRankText, string.Empty, blackSuitColor);
            SetText(bottomCornerSuitText, string.Empty, blackSuitColor);
            SetText(centerRankText, string.Empty, blackSuitColor);
            SetText(centerSuitText, string.Empty, blackSuitColor);
            SetText(stateTagText, string.Empty, blackSuitColor);
            SetObjActive(enchantmentBadgeRoot, false);
        }
        else if (CurrentCard.isCurseBlank)
        {
            Color blankCol = new Color(0.84f, 0.86f, 0.92f, 1f);
            SetText(cornerRankText, "✕", blankCol);
            SetText(cornerSuitText, string.Empty, blankCol);
            SetText(bottomCornerRankText, "✕", blankCol);
            SetText(bottomCornerSuitText, string.Empty, blankCol);
            SetCenterLayoutForSpecialCard(isSpecial: true);
            SetText(centerRankText, "碎鏡", blankCol);
            SetText(centerSuitText, "廢牌", new Color(0.70f, 0.72f, 0.78f, 1f));
            SetText(stateTagText, "[忽略]", blankCol);
            SetObjActive(enchantmentBadgeRoot, false);
        }
        else if (CurrentCard.isWildcard)
        {
            Color wildCol = new Color(0.58f, 0.32f, 0.04f, 1f);
            SetText(cornerRankText, "★", wildCol);
            SetText(cornerSuitText, string.Empty, wildCol);
            SetText(bottomCornerRankText, "★", wildCol);
            SetText(bottomCornerSuitText, string.Empty, wildCol);
            SetCenterLayoutForSpecialCard(isSpecial: true);
            SetText(centerRankText, "萬能", wildCol);
            SetText(centerSuitText, "★", new Color(0.76f, 0.44f, 0.04f, 1f));
            SetText(stateTagText, "[臨時]", wildCol);
            SetObjActive(enchantmentBadgeRoot, false);
        }
        else
        {
            Color suitColor = CurrentCard.IsRed ? redSuitColor : blackSuitColor;
            string rankStr = CurrentCard.GetRankString();
            string suitStr = CurrentCard.GetSuitSymbol();

            // 標準撲克牌版面：左上與右下（倒置 180°）顯示點數＋小花色，正中央僅保留單一放大版花色符號
            SetText(cornerRankText, rankStr, suitColor);
            SetText(cornerSuitText, suitStr, suitColor);
            SetText(bottomCornerRankText, rankStr, suitColor);
            SetText(bottomCornerSuitText, suitStr, suitColor);
            SetCenterLayoutForSpecialCard(isSpecial: false);
            SetText(centerRankText, string.Empty, suitColor);
            SetText(centerSuitText, suitStr, suitColor);

            // 狀態短標（封蠟／追視／拓印複製）
            List<string> tags = new List<string>(3);
            if (IsLocked) tags.Add("追視");
            if (IsSealed) tags.Add("封蠟");
            if (IsTemporaryCopy) tags.Add("複製");
            SetText(stateTagText, tags.Count > 0 ? string.Join("·", tags) : string.Empty,
                IsLocked ? new Color(0.42f, 0.14f, 0.66f, 1f) : new Color(0.45f, 0.28f, 0.08f, 1f));

            // 4 種烙印徽章（血契／鍍金／重擊／暗眼）
            string enchName = Card.GetEnchantmentShortName(Enchantment);
            bool hasEnch = !string.IsNullOrEmpty(enchName);
            SetObjActive(enchantmentBadgeRoot, hasEnch);
            if (hasEnch)
            {
                if (enchantmentBadgeText != null)
                {
                    enchantmentBadgeText.text = enchName;
                    enchantmentBadgeText.color = Color.white;
                }
                if (enchantmentBadgeBg != null)
                {
                    enchantmentBadgeBg.color = GetEnchantmentBadgeColor(Enchantment);
                }
            }
        }

        RefreshHighlightFrames();
    }

    private void SetCenterLayoutForSpecialCard(bool isSpecial)
    {
        if (centerRankText != null)
        {
            centerRankText.gameObject.SetActive(isSpecial);
            if (isSpecial)
            {
                centerRankText.rectTransform.anchoredPosition = new Vector2(0f, 32f);
            }
        }

        if (centerSuitText != null)
        {
            centerSuitText.rectTransform.anchoredPosition = isSpecial ? new Vector2(0f, -46f) : new Vector2(0f, 4f);
            centerSuitText.fontSize = isSpecial ? 78f : 118f;
        }
    }

    private void RefreshHighlightFrames()
    {
        bool showGold = !IsRemoved && (isSelected || isHovered);
        bool showTarget = !IsRemoved && isInteractable && !showGold;
        bool showGaze = !IsRemoved && IsLocked && !IsInked && !showGold && !showTarget;
        bool visible = showGold || showTarget || showGaze;
        Color frameColor = showGold
            ? hoverSelectedFrameColor
            : (showTarget ? interactableFrameColor : trackingGazeFrameColor);

        SetObjActive(frontHighlightFrame, visible);
        SetObjActive(backHighlightFrame, visible);

        if (visible)
        {
            ApplyFrameTint(frontHighlightFrame, frontHighlightImage, frameColor);
            ApplyFrameTint(backHighlightFrame, backHighlightImage, frameColor);
        }
    }

    private static void ApplyFrameTint(GameObject frameRoot, Image primaryImg, Color frameColor)
    {
        if (primaryImg != null) primaryImg.color = frameColor;
        if (frameRoot == null) return;

        Image[] imgs = frameRoot.GetComponentsInChildren<Image>(true);
        for (int i = 0; i < imgs.Length; i++)
        {
            imgs[i].color = imgs[i].gameObject == frameRoot
                ? new Color(frameColor.r, frameColor.g, frameColor.b, 0.08f)
                : frameColor;
        }

        Outline outline = frameRoot.GetComponent<Outline>();
        if (outline != null)
        {
            outline.effectColor = frameColor;
        }
    }

    private void ApplyVisualPoseImmediate()
    {
        currentLiftY = 0f;
        shakeOffsetLocal = Vector3.zero;
        ApplyVisualPose();
    }

    private void ApplyVisualPose()
    {
        if (visualPivot == null) return;

        float arcLift = Mathf.Sin(currentFlip01 * Mathf.PI) * flipArcHeight;
        float flipRollZ = Mathf.Lerp(180f, 0f, currentFlip01);

        visualPivot.localPosition = new Vector3(0f, currentLiftY + arcLift, 0f) + shakeOffsetLocal;
        visualPivot.localRotation = Quaternion.Euler(0f, 0f, flipRollZ);
    }

    private static Color GetEnchantmentBadgeColor(CardEnchantment enchantment)
    {
        return enchantment switch
        {
            CardEnchantment.BloodPact => new Color(0.68f, 0.14f, 0.20f, 0.95f),
            CardEnchantment.Gilded => new Color(0.76f, 0.56f, 0.12f, 0.95f),
            CardEnchantment.Heavy => new Color(0.74f, 0.28f, 0.12f, 0.95f),
            CardEnchantment.DarkEye => new Color(0.32f, 0.20f, 0.58f, 0.95f),
            _ => new Color(0.24f, 0.26f, 0.32f, 0.90f)
        };
    }

    private static void SetText(TMP_Text tmp, string value, Color color)
    {
        if (tmp == null) return;
        tmp.text = value;
        tmp.color = color;
    }

    private static void SetObjActive(GameObject obj, bool active)
    {
        if (obj != null && obj.activeSelf != active)
        {
            obj.SetActive(active);
        }
    }
}
