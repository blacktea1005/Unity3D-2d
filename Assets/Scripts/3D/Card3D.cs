using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// 3D 實體撲克牌表現元件（實作 ICardView）。
/// 支援平滑翻牌弧線抬升（不穿模）、滑鼠懸停／選取抬起傾斜以提升 3D 可讀性，
/// 並以獨立 3D 視覺層表現 5 種狀態：墨蝕黑墨、追視脈動瞳孔、拓印青框、碎牌剪殘缺位、可選藍框／選中金框。
/// 透過 MainCamera 的 PhysicsRaycaster 接入 EventSystem，2D UI 開啟時自動阻擋後方點擊。
/// </summary>
public class Card3D : MonoBehaviour, ICardView, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    [Header("3D Visual References")]
    [SerializeField] private Transform visualPivot;
    [SerializeField] private GameObject solidCardRoot;
    [SerializeField] private Renderer frontFaceRenderer;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text suitText;
    [SerializeField] private TMP_Text statusBadgeText;

    [Header("State Visual Overlays")]
    [SerializeField] private GameObject inkBlotVisual;
    [SerializeField] private GameObject lockEyeVisual;
    [SerializeField] private GameObject tempCopyFrameVisual;
    [SerializeField] private GameObject removedHoleVisual;
    [SerializeField] private GameObject interactableFrameVisual;
    [SerializeField] private GameObject selectedFrameVisual;
    [SerializeField] private Collider cardCollider;
    [SerializeField] private Table3DController tableController;

    [Header("Colors")]
    [SerializeField] private Color redSuitColor = new Color(0.84f, 0.14f, 0.16f, 1f);
    [SerializeField] private Color blackSuitColor = new Color(0.08f, 0.08f, 0.10f, 1f);
    [SerializeField] private Color defaultFrontColor = new Color(0.95f, 0.92f, 0.85f, 1f);
    [SerializeField] private Color lockedFrontColor = new Color(0.90f, 0.82f, 0.98f, 1f);
    [SerializeField] private Color tempCopyFrontColor = new Color(0.82f, 0.95f, 0.98f, 1f);
    [SerializeField] private Color inkedFrontColor = new Color(0.10f, 0.08f, 0.14f, 1f);

    [Header("Animation & Readability")]
    [SerializeField] private float restingTiltX = 0f;
    [SerializeField] private float hoverLiftY = 0.045f;
    [SerializeField] private float hoverTiltX = -14f;
    [SerializeField] private float selectedLiftY = 0.095f;
    [SerializeField] private float selectedTiltX = -24f;
    [SerializeField] private float flipDuration = 0.32f;
    [SerializeField] private float flipArcHeight = 0.22f;
    [SerializeField] private float poseSmoothSpeed = 12f;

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

    private static readonly int BaseColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");

    private MaterialPropertyBlock frontPropBlock;
    private bool isSelected;
    private bool isInteractable;
    private bool isHovered;

    // 0 = 蓋牌（背面朝上），1 = 翻開（正面朝上）
    private float currentFlip01;
    private float targetFlip01;
    private float currentLiftY;
    private float currentTiltX;

    private void Awake()
    {
        frontPropBlock = new MaterialPropertyBlock();
        currentTiltX = restingTiltX;
        ApplyVisualPoseImmediate();
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        // 平滑翻牌進度（附帶弧線抬升避免穿模）
        if (!Mathf.Approximately(currentFlip01, targetFlip01))
        {
            float step = flipDuration > 0.001f ? dt / flipDuration : 1f;
            currentFlip01 = Mathf.MoveTowards(currentFlip01, targetFlip01, step);
        }

        float desiredLift = 0f;
        float desiredTilt = restingTiltX;

        if (!IsRemoved)
        {
            if (isSelected)
            {
                desiredLift = selectedLiftY;
                desiredTilt = Mathf.Min(restingTiltX, selectedTiltX);
            }
            else if (isHovered && (IsFaceUp || isInteractable))
            {
                desiredLift = hoverLiftY;
                desiredTilt = Mathf.Min(restingTiltX, hoverTiltX);
            }
        }

        float smooth = 1f - Mathf.Exp(-poseSmoothSpeed * dt);
        currentLiftY = Mathf.Lerp(currentLiftY, desiredLift, smooth);
        currentTiltX = Mathf.Lerp(currentTiltX, desiredTilt, smooth);

        ApplyVisualPose();

        // 追視鎖定瞳孔脈動效果
        if (lockEyeVisual != null && lockEyeVisual.activeSelf)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.12f;
            lockEyeVisual.transform.localScale = new Vector3(pulse, pulse, pulse);
        }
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

        // 新發牌直接定位正反面，避免開局 9 張同時旋轉
        targetFlip01 = faceUp ? 1f : 0f;
        currentFlip01 = targetFlip01;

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
    /// 播放 3D 翻牌弧線動畫，等待翻轉完成後結束協程。
    /// </summary>
    public IEnumerator PlayFlipAnimation(bool faceUp)
    {
        SetFaceUp(faceUp);
        float target = faceUp ? 1f : 0f;
        while (!Mathf.Approximately(currentFlip01, target))
        {
            yield return null;
        }
    }

    public void SetInked(bool inked)
    {
        bool wasInked = IsInked;
        IsInked = inked;
        if (wasInked && !inked)
        {
            IsFaceUp = true;
            targetFlip01 = 1f;
        }
        RefreshVisuals();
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
            IsTemporaryCopy = false;
            isSelected = false;
            isHovered = false;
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

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (IsRemoved)
        {
            return;
        }

        isHovered = true;
        if (tableController != null)
        {
            tableController.SetHoveredCardTarget(transform);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
        if (tableController != null)
        {
            tableController.SetHoveredCardTarget(null);
        }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData != null && eventData.button != PointerEventData.InputButton.Left)
        {
            return;
        }

        if (!isInteractable || IsRemoved)
        {
            return;
        }

        OnCardClicked?.Invoke(this);
    }

    private void RefreshVisuals()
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
            SetOverlayActive(inkBlotVisual, false);
            SetOverlayActive(lockEyeVisual, false);
            SetOverlayActive(tempCopyFrameVisual, false);
            RefreshHighlightFrames();
            return;
        }

        SetOverlayActive(inkBlotVisual, IsInked);
        SetOverlayActive(lockEyeVisual, IsLocked && !IsInked);
        SetOverlayActive(tempCopyFrameVisual, IsTemporaryCopy && !IsInked);

        // 更新正面底色（使用 MaterialPropertyBlock 避免產生材質實例洩漏）
        Color frontColor = defaultFrontColor;
        if (IsInked)
        {
            frontColor = inkedFrontColor;
        }
        else if (IsLocked)
        {
            frontColor = lockedFrontColor;
        }
        else if (IsTemporaryCopy)
        {
            frontColor = tempCopyFrontColor;
        }

        ApplyFrontColor(frontColor);

        // 更新 3D TMP 文字
        if (IsInked)
        {
            if (rankText != null)
            {
                rankText.text = "墨";
                rankText.color = new Color(0.82f, 0.72f, 0.98f, 1f);
            }

            if (suitText != null)
            {
                suitText.text = "?";
                suitText.color = new Color(0.82f, 0.72f, 0.98f, 1f);
            }

            if (statusBadgeText != null)
            {
                statusBadgeText.text = string.Empty;
            }
        }
        else if (CurrentCard != null)
        {
            Color textColor = CurrentCard.IsRed ? redSuitColor : blackSuitColor;

            if (rankText != null)
            {
                rankText.text = CurrentCard.GetRankString();
                rankText.color = textColor;
            }

            if (suitText != null)
            {
                suitText.text = CurrentCard.GetSuitSymbol();
                suitText.color = textColor;
            }

            if (statusBadgeText != null)
            {
                string badge = string.Empty;
                if (IsLocked) badge += "鎖";
                if (IsSealed) badge += "封";
                if (IsTemporaryCopy) badge += "複";
                string ench = Card.GetEnchantmentShortName(Enchantment);
                if (!string.IsNullOrEmpty(ench)) badge = string.IsNullOrEmpty(badge) ? ench : $"{badge}/{ench}";

                statusBadgeText.text = badge;
                statusBadgeText.color = IsLocked
                    ? new Color(0.45f, 0.14f, 0.72f, 1f)
                    : new Color(0.08f, 0.50f, 0.64f, 1f);
            }
        }
        else
        {
            if (rankText != null) rankText.text = string.Empty;
            if (suitText != null) suitText.text = string.Empty;
            if (statusBadgeText != null) statusBadgeText.text = string.Empty;
        }

        RefreshHighlightFrames();
    }

    private void RefreshHighlightFrames()
    {
        bool showSelected = !IsRemoved && isSelected;
        bool showInteractable = !IsRemoved && isInteractable && !isSelected;

        SetOverlayActive(selectedFrameVisual, showSelected);
        SetOverlayActive(interactableFrameVisual, showInteractable);
    }

    private void ApplyFrontColor(Color color)
    {
        if (frontFaceRenderer == null)
        {
            return;
        }

        if (frontPropBlock == null)
        {
            frontPropBlock = new MaterialPropertyBlock();
        }

        frontFaceRenderer.GetPropertyBlock(frontPropBlock);
        frontPropBlock.SetColor(BaseColorPropId, color);
        frontPropBlock.SetColor(LegacyColorPropId, color);
        frontFaceRenderer.SetPropertyBlock(frontPropBlock);
    }

    private void ApplyVisualPoseImmediate()
    {
        currentLiftY = 0f;
        currentTiltX = restingTiltX;
        ApplyVisualPose();
    }

    private void ApplyVisualPose()
    {
        if (visualPivot == null)
        {
            return;
        }

        float arcLift = Mathf.Sin(currentFlip01 * Mathf.PI) * flipArcHeight;
        float flipRollZ = Mathf.Lerp(180f, 0f, currentFlip01);

        visualPivot.localPosition = new Vector3(0f, currentLiftY + arcLift, 0f);
        visualPivot.localRotation = Quaternion.Euler(currentTiltX, 0f, flipRollZ);
    }

    private static void SetOverlayActive(GameObject obj, bool active)
    {
        if (obj != null && obj.activeSelf != active)
        {
            obj.SetActive(active);
        }
    }
}
