using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class CardUI : MonoBehaviour, ICardView
{
    [Header("UI References")]
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text suitText;
    [SerializeField] private GameObject cardBackOverlay;
    [SerializeField] private GameObject selectedBorder;
    [SerializeField] private Button cardButton;

    [Header("Visual Settings")]
    [SerializeField] private Color redSuitColor = new Color(0.85f, 0.12f, 0.15f, 1f);
    [SerializeField] private Color blackSuitColor = new Color(0.10f, 0.10f, 0.12f, 1f);
    [SerializeField] private Color inkedBgColor = new Color(0.10f, 0.08f, 0.14f, 1f);
    [SerializeField] private Color inkedTextColor = new Color(0.82f, 0.72f, 0.98f, 1f);
    [SerializeField] private Color lockedBgColor = new Color(0.92f, 0.84f, 1.0f, 1f);
    [SerializeField] private Color sealedBgColor = new Color(0.98f, 0.90f, 0.74f, 1f);
    [SerializeField] private Color wildcardBgColor = new Color(0.98f, 0.92f, 0.65f, 1f);
    [SerializeField] private Color tempCopyBgColor = new Color(0.86f, 0.96f, 1.0f, 1f);
    [SerializeField] private Color removedBgColor = new Color(0.22f, 0.22f, 0.25f, 0.55f);
    [SerializeField] private Color removedTextColor = new Color(0.70f, 0.70f, 0.74f, 0.85f);
    [SerializeField] private float selectedOffsetY = 20f;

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

    private RectTransform rectTransform;
    private Image cardBgImage;
    private Image backOverlayImage;
    private Image backInnerBorderImage;
    private Outline backInnerBorderOutline;
    private TMP_Text backEmblemText;
    private Color defaultCardBgColor = Color.white;
    private Color defaultBackOverlayColor = new Color(0.227f, 0.078f, 0.098f, 1f);
    private CardBackStyle appliedCardBackStyle = CardBackStyle.ClassicCrimson;
    private bool colorsCached;
    private bool isSelected;
    private float appliedOffsetY;

    private void Awake()
    {
        CacheComponents();

        if (cardButton != null)
        {
            cardButton.onClick.AddListener(HandleCardClicked);
        }

        if (selectedBorder != null)
        {
            selectedBorder.SetActive(false);
        }
    }

    private void OnEnable()
    {
        AchievementManager.OnCardBackChanged += ApplyCardBackStyle;
        ApplyCardBackStyle(AchievementManager.GetSelectedCardBack());
    }

    private void OnDisable()
    {
        AchievementManager.OnCardBackChanged -= ApplyCardBackStyle;
    }

    private void OnDestroy()
    {
        if (cardButton != null)
        {
            cardButton.onClick.RemoveListener(HandleCardClicked);
        }
    }

    /// <summary>
    /// 套用指定牌背主題（僅影響 cardBackOverlay 層，不破壞沾墨、封蠟與追視外框層級）。
    /// </summary>
    public void ApplyCardBackStyle(CardBackStyle style)
    {
        CacheComponents();
        appliedCardBackStyle = style;
        CardBackPalette palette = AchievementManager.GetCardBackVisualPalette(style);
        defaultBackOverlayColor = palette.BaseColor;

        if (backOverlayImage != null)
        {
            backOverlayImage.color = palette.BaseColor;
        }

        if (cardBackOverlay != null)
        {
            EnsureCardBackDecorations();

            if (backInnerBorderImage != null)
            {
                backInnerBorderImage.color = new Color(palette.BaseColor.r, palette.BaseColor.g, palette.BaseColor.b, 0.05f);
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
        }
    }

    private void EnsureCardBackDecorations()
    {
        if (cardBackOverlay == null) return;

        Transform borderTrans = cardBackOverlay.transform.Find("CardBack_InnerBorder");
        if (borderTrans == null)
        {
            GameObject borderObj = new GameObject("CardBack_InnerBorder", typeof(RectTransform));
            borderObj.layer = cardBackOverlay.layer;
            borderObj.transform.SetParent(cardBackOverlay.transform, false);

            RectTransform rt = borderObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(8f, 8f);
            rt.offsetMax = new Vector2(-8f, -8f);

            backInnerBorderImage = borderObj.AddComponent<Image>();
            backInnerBorderImage.raycastTarget = false;

            backInnerBorderOutline = borderObj.AddComponent<Outline>();
            backInnerBorderOutline.effectDistance = new Vector2(2f, -2f);
        }
        else
        {
            backInnerBorderImage = borderTrans.GetComponent<Image>();
            backInnerBorderOutline = borderTrans.GetComponent<Outline>();
        }

        Transform emblemTrans = cardBackOverlay.transform.Find("CardBack_Emblem");
        if (emblemTrans == null)
        {
            GameObject emblemObj = new GameObject("CardBack_Emblem", typeof(RectTransform));
            emblemObj.layer = cardBackOverlay.layer;
            emblemObj.transform.SetParent(cardBackOverlay.transform, false);

            RectTransform rt = emblemObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(10f, 10f);
            rt.offsetMax = new Vector2(-10f, -10f);

            TextMeshProUGUI tmp = emblemObj.AddComponent<TextMeshProUGUI>();
            if (rankText != null && rankText.font != null) tmp.font = rankText.font;
            tmp.fontSize = 44f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
            backEmblemText = tmp;
        }
        else
        {
            backEmblemText = emblemTrans.GetComponent<TMP_Text>();
        }
    }

    private void CacheComponents()
    {
        if (rectTransform == null)
        {
            rectTransform = GetComponent<RectTransform>();
        }

        if (colorsCached)
        {
            return;
        }

        cardBgImage = GetComponent<Image>();
        if (cardBgImage != null)
        {
            defaultCardBgColor = cardBgImage.color;
        }

        if (cardBackOverlay != null)
        {
            backOverlayImage = cardBackOverlay.GetComponent<Image>();
            if (backOverlayImage != null)
            {
                defaultBackOverlayColor = backOverlayImage.color;
            }
        }

        colorsCached = true;
    }

    /// <summary>
    /// 初始化卡片顯示資料，並重設墨汁、追視鎖定、臨時複製與剪除狀態。
    /// </summary>
    public void Setup(Card card, bool faceUp)
    {
        CacheComponents();

        CurrentCard = card;
        IsFaceUp = faceUp;
        IsInked = false;
        IsLocked = false;
        IsSealed = card != null && card.isSealed;
        Enchantment = card != null ? card.enchantment : CardEnchantment.None;
        IsTemporaryCopy = false;
        IsRemoved = false;

        SetSelected(false);
        ApplyCardBackStyle(AchievementManager.GetSelectedCardBack());
        RefreshVisuals();
    }

    /// <summary>
    /// 設定卡片為正面朝上或背面覆蓋。
    /// </summary>
    public void SetFaceUp(bool faceUp)
    {
        CacheComponents();
        IsFaceUp = faceUp;
        RefreshVisuals();
    }

    /// <summary>
    /// 播放翻牌動畫（2D 白盒階段直接翻面並結束，保留給階段二 3D 翻牌動畫使用）。
    /// </summary>
    public IEnumerator PlayFlipAnimation(bool faceUp)
    {
        SetFaceUp(faceUp);
        yield break;
    }

    /// <summary>
    /// 設定墨汁遮蓋狀態（隱藏真實點數花色，顯示墨汁白模提示；清墨時自動確保翻成正面顯露）。
    /// </summary>
    public void SetInked(bool inked)
    {
        CacheComponents();
        bool wasInked = IsInked;
        IsInked = inked;
        if (wasInked && !inked)
        {
            IsFaceUp = true;
        }
        RefreshVisuals();
    }

    /// <summary>
    /// 設定追視鎖定狀態（顯示鎖定提示且禁止道具修改）。
    /// </summary>
    public void SetLocked(bool locked)
    {
        CacheComponents();
        IsLocked = locked;
        RefreshVisuals();
    }

    /// <summary>
    /// 設定封蠟狀態（免疫敵方能力干擾與莊家的鈴重洗）。
    /// </summary>
    public void SetSealed(bool sealedState)
    {
        CacheComponents();
        IsSealed = sealedState;
        RefreshVisuals();
    }

    /// <summary>
    /// 設定牌面烙印徽章（血契／鍍金／重擊／暗眼）。
    /// </summary>
    public void SetEnchantment(CardEnchantment enchantment)
    {
        CacheComponents();
        Enchantment = enchantment;
        RefreshVisuals();
    }

    /// <summary>
    /// 標記是否為拓印紙產生的臨時複製牌。
    /// </summary>
    public void SetTemporaryCopy(bool isTemp)
    {
        CacheComponents();
        IsTemporaryCopy = isTemp;
        RefreshVisuals();
    }

    /// <summary>
    /// 標記是否已被碎牌剪移除（保留版面格位但顯示為已棄）。
    /// </summary>
    public void SetRemoved(bool removed)
    {
        CacheComponents();
        IsRemoved = removed;
        if (removed)
        {
            CurrentCard = null;
            IsInked = false;
            IsLocked = false;
            IsSealed = false;
            Enchantment = CardEnchantment.None;
            IsTemporaryCopy = false;
            SetSelected(false);
        }

        RefreshVisuals();
    }

    /// <summary>
    /// 設定卡片選取狀態：開關選取框並微幅向上位移（取消時復原）。
    /// </summary>
    public void SetSelected(bool selected)
    {
        if (selectedBorder != null)
        {
            selectedBorder.SetActive(selected);
        }

        if (isSelected == selected)
        {
            return;
        }

        isSelected = selected;
        CacheComponents();

        if (rectTransform == null)
        {
            return;
        }

        if (selected)
        {
            rectTransform.anchoredPosition += new Vector2(0f, selectedOffsetY);
            appliedOffsetY = selectedOffsetY;
        }
        else if (!Mathf.Approximately(appliedOffsetY, 0f))
        {
            rectTransform.anchoredPosition -= new Vector2(0f, appliedOffsetY);
            appliedOffsetY = 0f;
        }
    }

    /// <summary>
    /// 控制此卡片按鈕是否可點擊。
    /// </summary>
    public void SetInteractable(bool interactable)
    {
        if (cardButton != null)
        {
            cardButton.interactable = interactable;
        }
    }

    private void RefreshVisuals()
    {
        // 1. 已被碎牌剪移除
        if (IsRemoved)
        {
            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(false);
            }

            if (cardBgImage != null)
            {
                cardBgImage.color = removedBgColor;
            }

            if (rankText != null)
            {
                rankText.text = "剪";
                rankText.color = removedTextColor;
            }

            if (suitText != null)
            {
                suitText.text = "✕";
                suitText.color = removedTextColor;
            }

            return;
        }

        // 2. 墨汁遮蓋優先於蓋牌（支援「背面直接噴墨」0 幀不洩漏真實牌面）
        if (IsInked)
        {
            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(false);
            }

            if (cardBgImage != null)
            {
                cardBgImage.color = inkedBgColor;
            }

            if (rankText != null)
            {
                rankText.text = "墨";
                rankText.color = inkedTextColor;
            }

            if (suitText != null)
            {
                suitText.text = "?";
                suitText.color = inkedTextColor;
            }

            return;
        }

        // 3. 蓋牌（例如 Boss 未公開手牌或發牌階段背面朝上）
        if (!IsFaceUp)
        {
            if (cardBgImage != null)
            {
                cardBgImage.color = defaultCardBgColor;
            }

            if (backOverlayImage != null)
            {
                backOverlayImage.color = defaultBackOverlayColor;
            }

            if (cardBackOverlay != null)
            {
                cardBackOverlay.SetActive(true);
            }

            return;
        }

        // 4. 正常翻開（含追視鎖定／拓印臨時牌白模提示）
        if (cardBackOverlay != null)
        {
            cardBackOverlay.SetActive(false);
        }

        if (cardBgImage != null)
        {
            if (CurrentCard != null && CurrentCard.isCurseBlank)
            {
                cardBgImage.color = removedBgColor;
            }
            else if (CurrentCard != null && CurrentCard.isWildcard)
            {
                cardBgImage.color = wildcardBgColor;
            }
            else if (IsLocked)
            {
                cardBgImage.color = lockedBgColor;
            }
            else if (IsSealed)
            {
                cardBgImage.color = sealedBgColor;
            }
            else if (IsTemporaryCopy)
            {
                cardBgImage.color = tempCopyBgColor;
            }
            else
            {
                cardBgImage.color = defaultCardBgColor;
            }
        }

        if (CurrentCard != null)
        {
            Color textColor = CurrentCard.isWildcard
                ? new Color(0.55f, 0.14f, 0.65f, 1f)
                : (CurrentCard.IsRed ? redSuitColor : blackSuitColor);

            if (rankText != null)
            {
                string stateTag = string.Empty;
                if (IsLocked) stateTag += "鎖";
                if (IsSealed) stateTag += "封";
                if (IsTemporaryCopy) stateTag += "複";
                rankText.text = CurrentCard.GetRankString() + stateTag;
                rankText.color = textColor;
            }

            if (suitText != null)
            {
                string enchTag = Card.GetEnchantmentShortName(Enchantment);
                suitText.text = string.IsNullOrEmpty(enchTag)
                    ? CurrentCard.GetSuitSymbol()
                    : $"{CurrentCard.GetSuitSymbol()}\n<size=46%><b>{enchTag}</b></size>";
                suitText.color = textColor;
            }
        }
        else
        {
            if (rankText != null)
            {
                rankText.text = string.Empty;
            }

            if (suitText != null)
            {
                suitText.text = string.Empty;
            }
        }
    }

    private void HandleCardClicked()
    {
        OnCardClicked?.Invoke(this);
    }
}
