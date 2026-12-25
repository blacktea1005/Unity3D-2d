using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Main Panels")]
    [SerializeField] private GameObject startMenuPanel;
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private GameObject battlePanel;
    [SerializeField] private GameObject shopPanel;
    [SerializeField] private GameObject eventPanel;
    [SerializeField] private GameObject resultPanel;
    [SerializeField] private GameObject topBarHUD;

    [Header("TopBar HUD Texts")]
    [SerializeField] private TMP_Text playerHpText;
    [SerializeField] private TMP_Text goldText;
    [SerializeField] private TMP_Text floorText;

    [Header("Battle Info Texts")]
    [SerializeField] private TMP_Text bossNameText;
    [SerializeField] private TMP_Text bossHpText;
    [SerializeField] private TMP_Text intentDescText;
    [SerializeField] private TMP_Text betStakeText;
    [SerializeField] private TMP_Text phaseMsgText;
    [SerializeField] private GameObject phaseMsgContainer;
    [SerializeField] private Button phaseMsgDismissButton;
    [SerializeField] private bool appendDismissHint = false;
    [SerializeField] private float defaultPhaseToastDuration = 1.5f;
    [SerializeField] private TMP_Text handRankText;

    [Header("Battle Inspector Panel (Pure Data, 3D-Ready)")]
    [SerializeField] private BattleInspectorPanelController battleInspectorPanel;
    public BattleInspectorPanelController BattleInspector => battleInspectorPanel;

    [Header("StartMenu Secondary Buttons")]
    [SerializeField] private Button menuRulesButton;
    [SerializeField] private Button menuItemsButton;
    [SerializeField] private TMP_Text careerStatsBodyText;

    [Header("Rules & Catalog Popup (Dual Tab)")]
    [SerializeField] private Button rulesButton;
    [SerializeField] private GameObject rulesPopupPanel;
    [SerializeField] private Button rulesCloseButton;
    [SerializeField] private Button tabRulesButton;
    [SerializeField] private Button tabItemsButton;
    [SerializeField] private GameObject rulesTabContent;
    [SerializeField] private GameObject itemsTabContent;
    [SerializeField] private TMP_Text rulesContentText;
    [SerializeField] private TMP_Text itemsCatalogText;
    [SerializeField] private ScrollRect itemsCatalogScrollRect;
    [SerializeField] private Color activeTabColor = new Color(0.76f, 0.48f, 0.16f, 1f);
    [SerializeField] private Color inactiveTabColor = new Color(0.20f, 0.23f, 0.30f, 1f);

    [Header("Shared Picker Panels (Wave 2)")]
    [SerializeField] private GameObject suitPickerPanel;
    [SerializeField] private TMP_Text suitPickerTitleText;
    [SerializeField] private Button suitSpadesButton;
    [SerializeField] private Button suitHeartsButton;
    [SerializeField] private Button suitDiamondsButton;
    [SerializeField] private Button suitClubsButton;
    [SerializeField] private Button suitCancelButton;

    [SerializeField] private GameObject cardOptionPickerPanel;
    [SerializeField] private TMP_Text cardOptionTitleText;
    [SerializeField] private Button[] cardOptionButtons = new Button[3];
    [SerializeField] private TMP_Text[] cardOptionTexts = new TMP_Text[3];
    [SerializeField] private Button cardOptionCancelButton;

    [SerializeField] private GameObject deckPickerPanel;
    [SerializeField] private TMP_Text deckPickerTitleText;
    [SerializeField] private TMP_Text deckPickerCountText;
    [SerializeField] private Transform deckPickerGridContent;
    [SerializeField] private Button deckPickerCardTemplate;
    [SerializeField] private Button deckPickerConfirmButton;
    [SerializeField] private Button deckPickerCancelButton;

    [Header("Result Panel Text")]
    [SerializeField] private TMP_Text resultTitleText;
    [SerializeField] private Color winTitleColor = new Color(1.0f, 0.82f, 0.40f, 1f);
    [SerializeField] private Color loseTitleColor = new Color(1.0f, 0.42f, 0.42f, 1f);
    [SerializeField] private Color winBgColor = new Color(0.10f, 0.16f, 0.14f, 0.96f);
    [SerializeField] private Color loseBgColor = new Color(0.18f, 0.08f, 0.10f, 0.96f);

    public const string ShortDeckRulesText =
        "<size=115%><b>【暗黑短牌規則】</b></size>\n" +
        "• 全場僅發 <b>6～A（共 36 張）</b>，無 2～5；<b>A-6-7-8-9</b> 視為最小順子。\n" +
        "• <color=#FF5555><b>特殊排名：同花 ＞ 葫蘆</b></color>\n" +
        "• 完整大小：同花順 ＞ 四條 ＞ <color=#FF5555><b>同花</b></color> ＞ 葫蘆 ＞ 順子 ＞ 三條 ＞ 兩對 ＞ 一對 ＞ 高牌。\n\n" +
        "<size=115%><b>【十命博弈與暴擊】</b></size>\n" +
        "• 基礎勝負扣 <b>2 HP</b>；任一方喊<b>加注</b>則升為 <b>4 HP</b>（單手限加注一次）。\n" +
        "• 操作期隨時可按<b>棄牌</b>止損（僅扣 <b>1 HP</b>，直接進下一手）。\n" +
        "• <color=#FF5555><b>大牌暴擊（僅玩家觸發）</b></color>：以<b>葫蘆／同花</b>獲勝額外 <b>+1 傷</b>；以<b>四條／同花順</b>獲勝<b>賭注傷害翻倍（×2）</b>。\n\n" +
        "<size=115%><b>【平手決策】</b></size>\n" +
        "• 牌型平手時雙方皆不扣血，由玩家 4 選 1 決定下一手是否直接加倍至 <b>4 HP</b>，贏下即可獲得回血、隨機道具或免費強化獎勵。";

    // 共用彈窗回呼狀態
    private Action<Suit> onSuitPickedCallback;
    private Action onSuitCancelCallback;
    private Action<int> onOptionPickedCallback;
    private Action onOptionCancelCallback;
    private Action<List<int>> onDeckConfirmCallback;
    private Action onDeckCancelCallback;
    private Func<Card, string> deckCustomSelectionHint;
    private IReadOnlyList<Card> deckPickerCurrentCards;
    private readonly List<int> deckSelectedIndices = new List<int>();
    private readonly List<Button> spawnedDeckCardButtons = new List<Button>();
    private int deckMaxSelectCount = 1;
    private bool deckRequireExactSelect = false;
    private Coroutine phaseMsgAutoHideRoutine;

    private void Awake()
    {
        if (phaseMsgDismissButton != null)
        {
            phaseMsgDismissButton.onClick.AddListener(HidePhaseMsg);
        }

        if (menuRulesButton != null)
        {
            menuRulesButton.onClick.AddListener(() => OpenRulesPopup(tabIndex: 0));
        }

        if (menuItemsButton != null)
        {
            menuItemsButton.onClick.AddListener(() => OpenRulesPopup(tabIndex: 1));
        }

        if (rulesButton != null)
        {
            rulesButton.onClick.AddListener(ToggleRulesPopup);
        }

        if (rulesCloseButton != null)
        {
            rulesCloseButton.onClick.AddListener(HideRulesPopup);
        }

        if (tabRulesButton != null)
        {
            tabRulesButton.onClick.AddListener(() => SwitchRulesTab(0));
        }

        if (tabItemsButton != null)
        {
            tabItemsButton.onClick.AddListener(() => SwitchRulesTab(1));
        }

        if (suitSpadesButton != null) suitSpadesButton.onClick.AddListener(() => HandleSuitPicked(Suit.Spades));
        if (suitHeartsButton != null) suitHeartsButton.onClick.AddListener(() => HandleSuitPicked(Suit.Hearts));
        if (suitDiamondsButton != null) suitDiamondsButton.onClick.AddListener(() => HandleSuitPicked(Suit.Diamonds));
        if (suitClubsButton != null) suitClubsButton.onClick.AddListener(() => HandleSuitPicked(Suit.Clubs));
        if (suitCancelButton != null) suitCancelButton.onClick.AddListener(HandleSuitCancelled);

        if (cardOptionButtons != null)
        {
            for (int i = 0; i < cardOptionButtons.Length; i++)
            {
                int idx = i;
                if (cardOptionButtons[i] != null)
                {
                    cardOptionButtons[i].onClick.AddListener(() => HandleOptionPicked(idx));
                }
            }
        }
        if (cardOptionCancelButton != null) cardOptionCancelButton.onClick.AddListener(HandleOptionCancelled);

        if (deckPickerConfirmButton != null) deckPickerConfirmButton.onClick.AddListener(HandleDeckConfirmed);
        if (deckPickerCancelButton != null) deckPickerCancelButton.onClick.AddListener(HandleDeckCancelled);

        if (rulesContentText != null)
        {
            rulesContentText.text = ShortDeckRulesText;
        }

        HideRulesPopup();
        HideSuitPicker();
        HideOptionPicker();
        HideDeckPicker();
    }

    private void Start()
    {
        RefreshCareerStatsUI();
    }

    private void OnDestroy()
    {
        if (phaseMsgDismissButton != null)
        {
            phaseMsgDismissButton.onClick.RemoveListener(HidePhaseMsg);
        }

        if (menuRulesButton != null) menuRulesButton.onClick.RemoveAllListeners();
        if (menuItemsButton != null) menuItemsButton.onClick.RemoveAllListeners();
        if (rulesButton != null) rulesButton.onClick.RemoveListener(ToggleRulesPopup);
        if (rulesCloseButton != null) rulesCloseButton.onClick.RemoveListener(HideRulesPopup);
        if (tabRulesButton != null) tabRulesButton.onClick.RemoveAllListeners();
        if (tabItemsButton != null) tabItemsButton.onClick.RemoveAllListeners();

        if (suitSpadesButton != null) suitSpadesButton.onClick.RemoveAllListeners();
        if (suitHeartsButton != null) suitHeartsButton.onClick.RemoveAllListeners();
        if (suitDiamondsButton != null) suitDiamondsButton.onClick.RemoveAllListeners();
        if (suitClubsButton != null) suitClubsButton.onClick.RemoveAllListeners();
        if (suitCancelButton != null) suitCancelButton.onClick.RemoveListener(HandleSuitCancelled);

        if (cardOptionButtons != null)
        {
            for (int i = 0; i < cardOptionButtons.Length; i++)
            {
                if (cardOptionButtons[i] != null) cardOptionButtons[i].onClick.RemoveAllListeners();
            }
        }
        if (cardOptionCancelButton != null) cardOptionCancelButton.onClick.RemoveListener(HandleOptionCancelled);
        if (deckPickerConfirmButton != null) deckPickerConfirmButton.onClick.RemoveListener(HandleDeckConfirmed);
        if (deckPickerCancelButton != null) deckPickerCancelButton.onClick.RemoveListener(HandleDeckCancelled);
    }

    #region Panel Switching

    public void ShowStartMenu()
    {
        HideRulesPopup();
        SetActivePanel(startMenuPanel, showTopBar: false);
        RefreshCareerStatsUI();
    }

    public void RefreshCareerStatsUI()
    {
        if (careerStatsBodyText == null)
        {
            return;
        }

        string bestProgress = CareerStats.TotalClears > 0
            ? "第 10 / 10 步（已通關）"
            : (CareerStats.BestStepReached > 0 ? $"第 {CareerStats.BestStepReached} / 10 步" : "—");

        careerStatsBodyText.text =
            $"通關 / 場次：{CareerStats.TotalClears} / {CareerStats.TotalRuns}\n" +
            $"最高進度：{bestProgress}\n" +
            $"單手最高傷害：{CareerStats.MaxSingleHandDamage} HP\n" +
            $"歷史最強成牌：{CareerStats.GetBestHandRankNameTW()}";
    }

    public void ShowMap()
    {
        SetActivePanel(mapPanel, showTopBar: true);
    }

    public void ShowBattle()
    {
        SetActivePanel(battlePanel, showTopBar: true);
        HidePhaseMsg();
    }

    public void ShowShop()
    {
        SetActivePanel(shopPanel, showTopBar: true);
    }

    public void ShowEvent()
    {
        SetActivePanel(eventPanel, showTopBar: true);
    }

    public void ShowResult(bool isWin, string detailSubtitle = null)
    {
        HideRulesPopup();
        SetActivePanel(resultPanel, showTopBar: false);

        if (resultPanel != null)
        {
            Image bg = resultPanel.GetComponent<Image>();
            if (bg != null)
            {
                bg.color = isWin ? winBgColor : loseBgColor;
            }
        }

        if (resultTitleText != null)
        {
            string headline = isWin ? "勝利！通關成功" : "落敗⋯⋯命運終結";
            resultTitleText.text = string.IsNullOrWhiteSpace(detailSubtitle)
                ? headline
                : $"{headline}\n<size=60%>{detailSubtitle}</size>";
            resultTitleText.color = isWin ? winTitleColor : loseTitleColor;
        }
    }

    private void SetActivePanel(GameObject targetPanel, bool showTopBar)
    {
        SetPanelActive(startMenuPanel, startMenuPanel == targetPanel);
        SetPanelActive(mapPanel, mapPanel == targetPanel);
        SetPanelActive(battlePanel, battlePanel == targetPanel);
        SetPanelActive(shopPanel, shopPanel == targetPanel);
        SetPanelActive(eventPanel, eventPanel == targetPanel);
        SetPanelActive(resultPanel, resultPanel == targetPanel);
        SetPanelActive(topBarHUD, showTopBar);
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null)
        {
            panel.SetActive(active);
        }
    }

    #endregion

    #region TopBar HUD Updates

    public void UpdateTopBar(int currentHp, int maxHp, int gold, int currentFloor, int totalFloors)
    {
        UpdatePlayerHP(currentHp, maxHp);
        UpdateGold(gold);
        UpdateFloor(currentFloor, totalFloors);
    }

    public void UpdatePlayerHP(int currentHp, int maxHp)
    {
        if (playerHpText != null)
        {
            playerHpText.text = $"生命：{currentHp} / {maxHp}";
        }
    }

    public void UpdateGold(int gold)
    {
        if (goldText != null)
        {
            goldText.text = $"金幣：{gold}";
        }
    }

    public void UpdateFloor(int currentFloor, int totalFloors)
    {
        if (floorText != null)
        {
            floorText.text = $"{GameManager.Area1Name}｜第 {currentFloor} / {totalFloors} 步";
        }
    }

    #endregion

    #region Battle Info Updates

    public void UpdateBossInfo(string bossName, int currentHp, int maxHp)
    {
        UpdateBossName(bossName);
        UpdateBossHP(currentHp, maxHp);
    }

    public void UpdateBossName(string bossName)
    {
        if (bossNameText != null)
        {
            bossNameText.text = bossName;
        }
    }

    public void UpdateBossHP(int currentHp, int maxHp)
    {
        if (bossHpText != null)
        {
            bossHpText.text = $"HP：{currentHp} / {maxHp}";
        }
    }

    public void ToggleRulesPopup()
    {
        if (rulesPopupPanel == null)
        {
            return;
        }

        if (rulesPopupPanel.activeSelf)
        {
            HideRulesPopup();
        }
        else
        {
            OpenRulesPopup(tabIndex: 0);
        }
    }

    /// <summary>
    /// 開啟共用雙分頁彈窗（tabIndex: 0 = 牌桌規則，1 = 道具圖鑑）。
    /// </summary>
    public void OpenRulesPopup(int tabIndex = 0)
    {
        if (rulesPopupPanel == null)
        {
            return;
        }

        rulesPopupPanel.SetActive(true);
        SwitchRulesTab(tabIndex);
    }

    public void SwitchRulesTab(int tabIndex)
    {
        bool showItems = tabIndex == 1;

        if (rulesTabContent != null)
        {
            rulesTabContent.SetActive(!showItems);
        }

        if (itemsTabContent != null)
        {
            itemsTabContent.SetActive(showItems);
        }

        if (tabRulesButton != null && tabRulesButton.targetGraphic != null)
        {
            tabRulesButton.targetGraphic.color = showItems ? inactiveTabColor : activeTabColor;
        }

        if (tabItemsButton != null && tabItemsButton.targetGraphic != null)
        {
            tabItemsButton.targetGraphic.color = showItems ? activeTabColor : inactiveTabColor;
        }

        if (showItems)
        {
            RefreshItemsCatalogText();
        }
        else if (rulesContentText != null)
        {
            rulesContentText.text = ShortDeckRulesText;
        }
    }

    private void RefreshItemsCatalogText()
    {
        if (itemsCatalogText == null)
        {
            return;
        }

        List<ItemDefinition> allItems = ItemData.GetAllDefinitions();
        StringBuilder sb = new StringBuilder();
        ItemTier? lastTier = null;

        for (int i = 0; i < allItems.Count; i++)
        {
            ItemDefinition def = allItems[i];
            if (!lastTier.HasValue || lastTier.Value != def.Tier)
            {
                if (lastTier.HasValue) sb.Append("\n");
                sb.Append($"<size=118%><b>━━ {ItemData.GetTierLabel(def.Tier)} ━━</b></size>\n");
                lastTier = def.Tier;
            }

            string tierAndPrice = def.IsCommonShopItem
                ? $"{ItemData.GetTierLabel(def.Tier)}｜商店售價：{def.price} 金"
                : $"{ItemData.GetTierLabel(def.Tier)}｜不可上架（出售 {Mathf.Max(1, def.price / 2)} 金）";

            sb.Append($"<size=108%><b>【{def.Name}】</b></size>  <color=#FFD26A>{tierAndPrice}</color>\n");
            sb.Append($"• 基礎效果：{def.Description}\n");
            sb.Append($"• <color=#7CC8FF>鐵匠強化</color>：{def.UpgradedDescription}\n\n");
        }

        sb.Append("<size=118%><b>━━ 四種牌面烙印（同點數批量烙印・手牌持有即生效・棄牌不觸發）━━</b></size>\n");
        sb.Append($"• {Card.GetEnchantmentDescription(CardEnchantment.BloodPact)}\n");
        sb.Append($"• {Card.GetEnchantmentDescription(CardEnchantment.Gilded)}\n");
        sb.Append($"• {Card.GetEnchantmentDescription(CardEnchantment.Heavy)}\n");
        sb.Append($"• {Card.GetEnchantmentDescription(CardEnchantment.DarkEye)}");

        itemsCatalogText.text = sb.ToString();

        if (itemsCatalogScrollRect != null && itemsCatalogScrollRect.content != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemsCatalogScrollRect.content);
            itemsCatalogScrollRect.verticalNormalizedPosition = 1f;
        }
    }

    public void HideRulesPopup()
    {
        if (rulesPopupPanel != null)
        {
            rulesPopupPanel.SetActive(false);
        }
    }

    #region Shared Picker Panels (Suit / Option / Deck)

    public void ShowSuitPicker(string title, Action<Suit> onSuitChosen, Action onCancel = null)
    {
        if (suitPickerPanel == null)
        {
            onCancel?.Invoke();
            return;
        }

        onSuitPickedCallback = onSuitChosen;
        onSuitCancelCallback = onCancel;
        if (suitPickerTitleText != null) suitPickerTitleText.text = title;
        suitPickerPanel.SetActive(true);
    }

    public void HideSuitPicker()
    {
        if (suitPickerPanel != null) suitPickerPanel.SetActive(false);
        onSuitPickedCallback = null;
        onSuitCancelCallback = null;
    }

    private void HandleSuitPicked(Suit suit)
    {
        Action<Suit> cb = onSuitPickedCallback;
        HideSuitPicker();
        cb?.Invoke(suit);
    }

    private void HandleSuitCancelled()
    {
        Action cb = onSuitCancelCallback;
        HideSuitPicker();
        cb?.Invoke();
    }

    public void ShowOptionPicker(
        string title,
        IReadOnlyList<string> optionLabels,
        Action<int> onOptionSelected,
        string cancelLabel = null,
        Action onCancel = null)
    {
        if (cardOptionPickerPanel == null || optionLabels == null || optionLabels.Count == 0)
        {
            onCancel?.Invoke();
            return;
        }

        onOptionPickedCallback = onOptionSelected;
        onOptionCancelCallback = onCancel;

        if (cardOptionTitleText != null) cardOptionTitleText.text = title;

        int maxBtns = cardOptionButtons != null ? cardOptionButtons.Length : 0;
        for (int i = 0; i < maxBtns; i++)
        {
            bool active = i < optionLabels.Count;
            if (cardOptionButtons[i] != null)
            {
                cardOptionButtons[i].gameObject.SetActive(active);
                cardOptionButtons[i].interactable = active;
            }

            if (active && cardOptionTexts != null && i < cardOptionTexts.Length && cardOptionTexts[i] != null)
            {
                cardOptionTexts[i].text = optionLabels[i];
            }
        }

        if (cardOptionCancelButton != null)
        {
            bool showCancel = !string.IsNullOrEmpty(cancelLabel) || onCancel != null;
            cardOptionCancelButton.gameObject.SetActive(showCancel);
            TMP_Text cancelTmp = cardOptionCancelButton.GetComponentInChildren<TMP_Text>(true);
            if (cancelTmp != null && !string.IsNullOrEmpty(cancelLabel))
            {
                cancelTmp.text = cancelLabel;
            }
        }

        cardOptionPickerPanel.SetActive(true);
    }

    public void HideOptionPicker()
    {
        if (cardOptionPickerPanel != null) cardOptionPickerPanel.SetActive(false);
        onOptionPickedCallback = null;
        onOptionCancelCallback = null;
    }

    private void HandleOptionPicked(int index)
    {
        Action<int> cb = onOptionPickedCallback;
        HideOptionPicker();
        cb?.Invoke(index);
    }

    private void HandleOptionCancelled()
    {
        Action cb = onOptionCancelCallback;
        HideOptionPicker();
        cb?.Invoke();
    }

    public void ShowDeckPicker(
        string title,
        IReadOnlyList<Card> cards,
        Func<Card, bool> isSelectable,
        Action<List<int>> onConfirmIndices,
        Action onCancel = null,
        int maxSelectCount = 1,
        bool requireExactSelect = false,
        Func<Card, string> customSelectionHint = null)
    {
        if (deckPickerPanel == null || deckPickerGridContent == null || deckPickerCardTemplate == null || cards == null)
        {
            onCancel?.Invoke();
            return;
        }

        ClearSpawnedDeckCards();
        deckSelectedIndices.Clear();
        deckPickerCurrentCards = cards;
        deckMaxSelectCount = Mathf.Max(1, maxSelectCount);
        deckRequireExactSelect = requireExactSelect;
        deckCustomSelectionHint = customSelectionHint;
        onDeckConfirmCallback = onConfirmIndices;
        onDeckCancelCallback = onCancel;

        if (deckPickerTitleText != null) deckPickerTitleText.text = title;
        if (deckPickerCountText != null)
        {
            deckPickerCountText.text = $"牌庫總張數：{cards.Count} 張（已選 0 / {deckMaxSelectCount} 張）";
        }

        deckPickerCardTemplate.gameObject.SetActive(false);

        for (int i = 0; i < cards.Count; i++)
        {
            int cardIdx = i;
            Card c = cards[i];
            bool selectable = isSelectable == null || isSelectable(c);

            Button btn = Instantiate(deckPickerCardTemplate, deckPickerGridContent);
            btn.gameObject.SetActive(true);
            btn.interactable = selectable;

            TMP_Text label = btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                string enchTag = Card.GetEnchantmentShortName(c.enchantment);
                label.text = string.IsNullOrEmpty(enchTag)
                    ? $"{c.GetSuitSymbol()}{c.GetRankString()}"
                    : $"{c.GetSuitSymbol()}{c.GetRankString()}\n<size=72%>[{enchTag}]</size>";
                label.color = c.IsRed ? new Color(1.0f, 0.42f, 0.42f, 1f) : Color.white;
            }

            if (btn.targetGraphic != null)
            {
                btn.targetGraphic.color = selectable ? inactiveTabColor : new Color(0.14f, 0.14f, 0.16f, 0.55f);
            }

            btn.onClick.AddListener(() => ToggleDeckCardSelection(cardIdx, cards.Count));
            spawnedDeckCardButtons.Add(btn);
        }

        if (deckPickerConfirmButton != null)
        {
            deckPickerConfirmButton.interactable = false;
        }

        deckPickerPanel.SetActive(true);
        if (deckPickerGridContent is RectTransform gridRect)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(gridRect);
        }
    }

    private void ToggleDeckCardSelection(int cardIdx, int totalCards)
    {
        if (deckSelectedIndices.Contains(cardIdx))
        {
            deckSelectedIndices.Remove(cardIdx);
        }
        else
        {
            if (deckMaxSelectCount == 1)
            {
                deckSelectedIndices.Clear();
            }
            else if (deckSelectedIndices.Count >= deckMaxSelectCount)
            {
                return;
            }

            deckSelectedIndices.Add(cardIdx);
        }

        for (int i = 0; i < spawnedDeckCardButtons.Count; i++)
        {
            Button btn = spawnedDeckCardButtons[i];
            if (btn != null && btn.interactable && btn.targetGraphic != null)
            {
                btn.targetGraphic.color = deckSelectedIndices.Contains(i) ? activeTabColor : inactiveTabColor;
            }
        }

        if (deckPickerCountText != null)
        {
            if (deckCustomSelectionHint != null && deckSelectedIndices.Count > 0 && deckPickerCurrentCards != null)
            {
                int firstIdx = deckSelectedIndices[0];
                if (firstIdx >= 0 && firstIdx < deckPickerCurrentCards.Count)
                {
                    deckPickerCountText.text = deckCustomSelectionHint(deckPickerCurrentCards[firstIdx]);
                }
            }
            else
            {
                deckPickerCountText.text = $"牌庫總張數：{totalCards} 張（已選 {deckSelectedIndices.Count} / {deckMaxSelectCount} 張）";
            }
        }

        if (deckPickerConfirmButton != null)
        {
            deckPickerConfirmButton.interactable = deckRequireExactSelect
                ? deckSelectedIndices.Count == deckMaxSelectCount
                : deckSelectedIndices.Count > 0;
        }
    }

    private void HandleDeckConfirmed()
    {
        if (deckSelectedIndices.Count == 0) return;
        if (deckRequireExactSelect && deckSelectedIndices.Count != deckMaxSelectCount) return;
        List<int> result = new List<int>(deckSelectedIndices);
        Action<List<int>> cb = onDeckConfirmCallback;
        HideDeckPicker();
        cb?.Invoke(result);
    }

    private void HandleDeckCancelled()
    {
        Action cb = onDeckCancelCallback;
        HideDeckPicker();
        cb?.Invoke();
    }

    public void HideDeckPicker()
    {
        ClearSpawnedDeckCards();
        deckSelectedIndices.Clear();
        deckPickerCurrentCards = null;
        deckCustomSelectionHint = null;
        deckRequireExactSelect = false;
        if (deckPickerPanel != null) deckPickerPanel.SetActive(false);
        onDeckConfirmCallback = null;
        onDeckCancelCallback = null;
    }

    private void ClearSpawnedDeckCards()
    {
        for (int i = 0; i < spawnedDeckCardButtons.Count; i++)
        {
            if (spawnedDeckCardButtons[i] != null)
            {
                Destroy(spawnedDeckCardButtons[i].gameObject);
            }
        }
        spawnedDeckCardButtons.Clear();
    }

    #endregion

    public void UpdateBetStake(int stake, bool isRaised, string bonusNote = null)
    {
        if (betStakeText == null)
        {
            return;
        }

        string stakeLabel = isRaised
            ? $"<color=#FF6B6B><size=72%>本手賭注（已加注！）</size>\n<size=140%><b>{stake} 血</b></size></color>"
            : $"<size=72%>本手賭注</size>\n<size=135%><b>{stake} 血</b></size>";

        betStakeText.text = string.IsNullOrWhiteSpace(bonusNote)
            ? stakeLabel
            : $"{stakeLabel}\n<size=60%><color=#FFE082>{bonusNote}</color></size>";

        // 若外層有 BetStake_Box 底板，加注時切換為醒目暗紅底
        Transform parent = betStakeText.transform.parent;
        if (parent != null && parent.name == "BetStake_Box")
        {
            Image boxBg = parent.GetComponent<Image>();
            if (boxBg != null)
            {
                boxBg.color = isRaised
                    ? new Color(0.38f, 0.08f, 0.11f, 0.96f)
                    : new Color(0.14f, 0.11f, 0.16f, 0.94f);
            }
        }
    }

    public void UpdateIntentDesc(string intentDesc)
    {
        if (intentDescText != null)
        {
            intentDescText.text = intentDesc;
        }
    }

    /// <summary>
    /// 顯示道具選目標用的常駐單行提示（不自動消失，直到選完目標或按取消呼叫 HidePhaseMsg）。
    /// </summary>
    public void ShowPhasePrompt(string message)
    {
        UpdatePhaseMsg(message, autoHideSeconds: 0f);
    }

    /// <summary>
    /// 顯示單行事件／能力短提示；預設 1.5 秒後自動隱藏（autoHideSeconds <= 0 則常駐）。
    /// </summary>
    public void UpdatePhaseMsg(string message, float autoHideSeconds = -1f)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            HidePhaseMsg();
            return;
        }

        if (phaseMsgAutoHideRoutine != null)
        {
            StopCoroutine(phaseMsgAutoHideRoutine);
            phaseMsgAutoHideRoutine = null;
        }

        GameObject targetBox = phaseMsgContainer != null
            ? phaseMsgContainer
            : (phaseMsgText != null ? phaseMsgText.gameObject : null);

        if (targetBox != null)
        {
            targetBox.SetActive(true);
        }

        if (phaseMsgText != null)
        {
            string singleLine = message.Replace("\r\n", "｜").Replace("\n", "｜");
            phaseMsgText.text = singleLine;
        }

        float duration = autoHideSeconds < 0f ? defaultPhaseToastDuration : autoHideSeconds;
        if (duration > 0f && gameObject.activeInHierarchy)
        {
            phaseMsgAutoHideRoutine = StartCoroutine(PhaseMsgAutoHideCoroutine(duration));
        }
    }

    private IEnumerator PhaseMsgAutoHideCoroutine(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);
        phaseMsgAutoHideRoutine = null;
        HidePhaseMsg();
    }

    public void HidePhaseMsg()
    {
        if (phaseMsgAutoHideRoutine != null)
        {
            StopCoroutine(phaseMsgAutoHideRoutine);
            phaseMsgAutoHideRoutine = null;
        }

        GameObject targetBox = phaseMsgContainer != null
            ? phaseMsgContainer
            : (phaseMsgText != null ? phaseMsgText.gameObject : null);

        if (targetBox != null)
        {
            targetBox.SetActive(false);
        }
    }

    public void UpdateHandRank(string rankText)
    {
        if (handRankText != null)
        {
            handRankText.text = rankText;
        }
    }

    public void UpdateHandRank(HandResult handResult)
    {
        if (handRankText != null)
        {
            handRankText.text = handResult != null
                ? $"目前牌型：{handResult.GetRankNameTW()}"
                : "目前牌型：—";
        }
    }

    #endregion
}
