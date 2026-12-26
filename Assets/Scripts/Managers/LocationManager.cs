using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum LocationType
{
    Shop,        // 商店（買賣道具）
    Blacksmith,  // 鐵匠（強化／批量撕牌／同點數烙印）
    Altar,       // 祭壇（接受限制換取祝福＋花錢重抽）
    Oasis,       // 綠洲（免費回血＋付費調養）
    UnknownEvent // 未知事件（？格，8 則修訂版不重複事件）
}

public class LocationManager : MonoBehaviour
{
    private enum AltarCurse
    {
        ForbidHighCardWin,
        ReduceMaxHpByTwo,
        ForbidSpecificItem
    }

    private enum AltarBlessing
    {
        RefillItemsOnBattleStart,
        BlockBossAbility
    }

    [Header("Core References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private Table3DController table3DController;

    [Header("ShopPanel UI References (Shop & Blacksmith)")]
    [SerializeField] private TMP_Text shopTitleText;
    [SerializeField] private TMP_Text shopGoldText;
    [SerializeField] private TMP_Text[] slotNameTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] slotDescTexts = new TMP_Text[3];
    [SerializeField] private TMP_Text[] slotPriceTexts = new TMP_Text[3];
    [SerializeField] private Button[] slotButtons = new Button[3];
    [SerializeField] private Button healButton;
    [SerializeField] private Button pageNextButton;
    [SerializeField] private Button shopRefreshButton;
    [SerializeField] private Button leaveShopButton;

    [Header("Blacksmith 3-Service Controls")]
    [SerializeField] private GameObject blacksmithServiceRow;
    [SerializeField] private Button blacksmithUpgradeStatusButton;
    [SerializeField] private Button blacksmithTrimDeckButton;
    [SerializeField] private Button blacksmithEnchantCardButton;

    [Header("EventPanel UI References (Altar, Oasis & Unknown Events)")]
    [SerializeField] private TMP_Text eventTitleText;
    [SerializeField] private TMP_Text eventDescText;
    [SerializeField] private GameObject eventButtonsBar;
    [SerializeField] private Button optionAButton;
    [SerializeField] private TMP_Text optionAText;
    [SerializeField] private Button optionRerollButton;
    [SerializeField] private TMP_Text optionRerollText;
    [SerializeField] private Button optionBButton;
    [SerializeField] private TMP_Text optionBText;
    [SerializeField] private Button eventContinueButton;
    [SerializeField] private GameObject eventSmugglerPanel;
    [SerializeField] private Button[] smugglerItemButtons = new Button[5];
    [SerializeField] private TMP_Text[] smugglerItemTexts = new TMP_Text[5];
    [SerializeField] private Button smugglerCancelButton;

    [Header("Location Rules")]
    [SerializeField] private int blacksmithSubsequentUpgradeCost = 6; // 第 2 次起 6 金，每次 +2 金
    [SerializeField] private int blacksmithUpgradeCostStep = 2;
    [SerializeField] private int blacksmithTrimBaseCost = 5;          // 批量撕 3 張：5 金起，每次 +3 金
    [SerializeField] private int blacksmithTrimCostStep = 3;
    [SerializeField] private int blacksmithTrimBatchSize = 3;
    [SerializeField] private int blacksmithEnchantBaseCost = 8;       // 同點數批量烙印：8 金起，每次 +3 金
    [SerializeField] private int blacksmithEnchantCostStep = 3;
    [SerializeField] private int shopRefreshBaseCost = 2;             // 商店刷新首次 2 金，每次 +1 金
    [SerializeField] private int oasisHealAmount = 3;                 // 綠洲首次免費回 3 HP
    [SerializeField] private int oasisPaidHealAmount = 2;             // 綠洲付費續回 2 HP
    [SerializeField] private int oasisPaidHealBaseCost = 4;           // 4 金起，同趟每次 +2 金
    [SerializeField] private int oasisPaidHealCostStep = 2;
    [SerializeField] private int altarRerollBaseCost = 3;             // 祭壇重抽 3 金起，同趟每次 +2 金
    [SerializeField] private int altarRerollCostStep = 2;
    [SerializeField] private int altarMaxHpPenalty = 2;
    [SerializeField] private int altarMinMaxHp = 2;

    private LocationType currentLocation;

    // 商店狀態
    private readonly List<ItemType> shopStock = new List<ItemType>(3);
    private readonly bool[] shopSold = new bool[3];
    private bool isShopSellMode;
    private int sellPageIndex;
    private int shopRefreshCountThisVisit;

    // 鐵匠狀態（不限單次造訪次數，改依整局累計次數遞增計價；單趟次數供「黑市金主」成就判定）
    private readonly List<int> blacksmithSlotInventoryIndices = new List<int>(5);
    private int blacksmithPageIndex;
    private int blacksmithUpgradeUsesThisVisit;
    private int blacksmithTrimUsesThisVisit;
    private int blacksmithEnchantUsesThisVisit;

    // 綠洲／祭壇同趟續用狀態
    private bool oasisUsedFreeHeal;
    private int oasisPaidHealCount;
    private int altarRerollCount;
    private bool altarContractSigned;

    // 未知事件（？格）狀態（單局內不重複抽到同一則，8 則全抽完才重洗）
    private readonly HashSet<int> usedEventIds = new HashSet<int>();
    private int currentEventId = -1;
    private bool unknownEventResolved;
    private const int TotalUnknownEvents = 8;

    // 祭壇狀態
    private AltarCurse currentAltarCurse;
    private ItemType altarForbiddenItem;
    private AltarBlessing currentAltarBlessing;

    private TMP_Text healButtonLabel;
    private TMP_Text pageNextButtonLabel;
    private TMP_Text shopRefreshButtonLabel;
    private TMP_Text leaveShopButtonLabel;
    private TMP_Text blacksmithUpgradeStatusLabel;
    private TMP_Text blacksmithTrimLabel;
    private TMP_Text blacksmithEnchantLabel;
    private TMP_Text[] slotButtonLabels;

    private void Awake()
    {
        CacheButtonLabels();
        BindUIEvents();
    }

    private void OnDestroy()
    {
        UnbindUIEvents();
    }

    private void CacheButtonLabels()
    {
        if (healButton != null)
        {
            healButtonLabel = healButton.GetComponentInChildren<TMP_Text>();
        }

        if (pageNextButton != null)
        {
            pageNextButtonLabel = pageNextButton.GetComponentInChildren<TMP_Text>();
        }

        if (shopRefreshButton != null)
        {
            shopRefreshButtonLabel = shopRefreshButton.GetComponentInChildren<TMP_Text>();
        }

        if (leaveShopButton != null)
        {
            leaveShopButtonLabel = leaveShopButton.GetComponentInChildren<TMP_Text>();
        }

        if (blacksmithUpgradeStatusButton != null)
        {
            blacksmithUpgradeStatusLabel = blacksmithUpgradeStatusButton.GetComponentInChildren<TMP_Text>();
        }

        if (blacksmithTrimDeckButton != null)
        {
            blacksmithTrimLabel = blacksmithTrimDeckButton.GetComponentInChildren<TMP_Text>();
        }

        if (blacksmithEnchantCardButton != null)
        {
            blacksmithEnchantLabel = blacksmithEnchantCardButton.GetComponentInChildren<TMP_Text>();
        }

        if (slotButtons != null)
        {
            slotButtonLabels = new TMP_Text[slotButtons.Length];
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] != null)
                {
                    slotButtonLabels[i] = slotButtons[i].GetComponentInChildren<TMP_Text>();
                }
            }
        }
    }

    private void BindUIEvents()
    {
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                int slotIdx = i;
                if (slotButtons[i] != null)
                {
                    slotButtons[i].onClick.AddListener(() => OnShopOrBlacksmithSlotClicked(slotIdx));
                }
            }
        }

        if (healButton != null)
        {
            healButton.onClick.AddListener(OnShopModeToggleClicked);
        }

        if (pageNextButton != null)
        {
            pageNextButton.onClick.AddListener(OnPageNextClicked);
        }

        if (shopRefreshButton != null)
        {
            shopRefreshButton.onClick.AddListener(OnShopRefreshClicked);
        }

        if (blacksmithTrimDeckButton != null)
        {
            blacksmithTrimDeckButton.onClick.AddListener(OnBlacksmithTrimDeckClicked);
        }

        if (blacksmithEnchantCardButton != null)
        {
            blacksmithEnchantCardButton.onClick.AddListener(OnBlacksmithEnchantCardClicked);
        }

        if (leaveShopButton != null)
        {
            leaveShopButton.onClick.AddListener(LeaveCurrentLocation);
        }

        if (optionAButton != null)
        {
            optionAButton.onClick.AddListener(OnEventOptionAClicked);
        }

        if (optionRerollButton != null)
        {
            optionRerollButton.onClick.AddListener(OnAltarRerollClicked);
        }

        if (optionBButton != null)
        {
            optionBButton.onClick.AddListener(OnEventOptionBClicked);
        }

        if (eventContinueButton != null)
        {
            eventContinueButton.onClick.AddListener(LeaveCurrentLocation);
        }

        if (smugglerCancelButton != null)
        {
            smugglerCancelButton.onClick.AddListener(OnSmugglerCancelClicked);
        }

        if (smugglerItemButtons != null)
        {
            for (int i = 0; i < smugglerItemButtons.Length; i++)
            {
                int itemIdx = i;
                if (smugglerItemButtons[i] != null)
                {
                    smugglerItemButtons[i].onClick.AddListener(() => OnSmugglerItemPicked(itemIdx));
                }
            }
        }
    }

    private void UnbindUIEvents()
    {
        if (slotButtons != null)
        {
            for (int i = 0; i < slotButtons.Length; i++)
            {
                if (slotButtons[i] != null)
                {
                    slotButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        if (healButton != null)
        {
            healButton.onClick.RemoveListener(OnShopModeToggleClicked);
        }

        if (pageNextButton != null)
        {
            pageNextButton.onClick.RemoveListener(OnPageNextClicked);
        }

        if (shopRefreshButton != null)
        {
            shopRefreshButton.onClick.RemoveListener(OnShopRefreshClicked);
        }

        if (blacksmithTrimDeckButton != null)
        {
            blacksmithTrimDeckButton.onClick.RemoveListener(OnBlacksmithTrimDeckClicked);
        }

        if (blacksmithEnchantCardButton != null)
        {
            blacksmithEnchantCardButton.onClick.RemoveListener(OnBlacksmithEnchantCardClicked);
        }

        if (leaveShopButton != null)
        {
            leaveShopButton.onClick.RemoveListener(LeaveCurrentLocation);
        }

        if (optionAButton != null)
        {
            optionAButton.onClick.RemoveListener(OnEventOptionAClicked);
        }

        if (optionRerollButton != null)
        {
            optionRerollButton.onClick.RemoveListener(OnAltarRerollClicked);
        }

        if (optionBButton != null)
        {
            optionBButton.onClick.RemoveListener(OnEventOptionBClicked);
        }

        if (eventContinueButton != null)
        {
            eventContinueButton.onClick.RemoveListener(LeaveCurrentLocation);
        }

        if (smugglerCancelButton != null)
        {
            smugglerCancelButton.onClick.RemoveListener(OnSmugglerCancelClicked);
        }

        if (smugglerItemButtons != null)
        {
            for (int i = 0; i < smugglerItemButtons.Length; i++)
            {
                if (smugglerItemButtons[i] != null)
                {
                    smugglerItemButtons[i].onClick.RemoveAllListeners();
                }
            }
        }
    }

    private GameManager GetGameManager()
    {
        return gameManager != null ? gameManager : GameManager.Instance;
    }

    private UIManager GetUIManager()
    {
        if (uiManager != null) return uiManager;
        GameManager gm = GetGameManager();
        return gm != null ? gm.UIManager : null;
    }

    public void ResetRunEvents()
    {
        usedEventIds.Clear();
        currentEventId = -1;
        unknownEventResolved = false;
    }

    /// <summary>
    /// 進入指定地點（商店 / 鐵匠 / 祭壇 / 綠洲 / 未知事件），切換對應 Panel 並初始化內容。
    /// </summary>
    public void EnterLocation(LocationType type)
    {
        currentLocation = type;

        // 切換地點前關閉所有共用彈窗，避免跨地點殘留覆蓋畫面
        UIManager ui = GetUIManager();
        ui?.HideDeckPicker();
        ui?.HideOptionPicker();
        ui?.HideSuitPicker();

        Table3DController table3D = table3DController != null
            ? table3DController
            : GetGameManager()?.Table3DController;
        table3D?.SetRoomTheme(type);

        switch (type)
        {
            case LocationType.Shop:
                OpenShop();
                break;

            case LocationType.Blacksmith:
                OpenBlacksmith();
                break;

            case LocationType.Altar:
                OpenAltar();
                break;

            case LocationType.Oasis:
                OpenOasis();
                break;

            case LocationType.UnknownEvent:
                OpenUnknownEvent();
                break;
        }
    }

    #region Shop (買賣道具)

    private void OpenShop()
    {
        isShopSellMode = false;
        sellPageIndex = 0;
        shopRefreshCountThisVisit = 0;
        RollTieredShopStock();

        if (blacksmithServiceRow != null)
        {
            blacksmithServiceRow.SetActive(false);
        }

        GetUIManager()?.ShowShop();
        RefreshShopUI();
    }

    private void RollTieredShopStock()
    {
        shopStock.Clear();
        HashSet<ItemType> used = new HashSet<ItemType>();

        // 第 1 格：T1（4金）
        ItemType slot0 = ItemData.GetRandomItemByTier(ItemTier.T1_Common, used);
        used.Add(slot0);
        shopStock.Add(slot0);
        shopSold[0] = false;

        // 第 2 格：T2（6金）
        ItemType slot1 = ItemData.GetRandomItemByTier(ItemTier.T2_Rare, used);
        used.Add(slot1);
        shopStock.Add(slot1);
        shopSold[1] = false;

        // 第 3 格：70% T2 / 30% T3（6～8金，不重複）
        ItemTier slot2Tier = Random.value < 0.70f ? ItemTier.T2_Rare : ItemTier.T3_Epic;
        ItemType slot2 = ItemData.GetRandomItemByTier(slot2Tier, used);
        used.Add(slot2);
        shopStock.Add(slot2);
        shopSold[2] = false;
    }

    private void OnShopRefreshClicked()
    {
        if (currentLocation != LocationType.Shop || isShopSellMode)
        {
            return;
        }

        GameManager gm = GetGameManager();
        if (gm == null) return;

        int cost = shopRefreshBaseCost + shopRefreshCountThisVisit;
        if (!gm.CanAfford(cost))
        {
            return;
        }

        gm.ModifyGold(-cost);
        shopRefreshCountThisVisit++;
        if (shopRefreshCountThisVisit >= 3)
        {
            AchievementManager.Unlock("high_roller_shop");
        }
        RollTieredShopStock();
        RefreshShopUI();
    }

    private void RefreshShopUI()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        int pageSize = Mathf.Max(1, GetSlotCount());
        int totalSellPages = Mathf.Max(1, Mathf.CeilToInt((float)gm.Inventory.Count / pageSize));
        sellPageIndex = Mathf.Clamp(sellPageIndex, 0, totalSellPages - 1);

        if (blacksmithServiceRow != null)
        {
            blacksmithServiceRow.SetActive(false);
        }

        if (shopTitleText != null)
        {
            shopTitleText.text = isShopSellMode ? "黑市商店｜出售背包道具" : "黑市商店｜購買道具";
        }

        if (shopGoldText != null)
        {
            string modeTag = isShopSellMode ? "【出售模式】" : "【購買模式】";
            string pageTag = (isShopSellMode && totalSellPages > 1)
                ? $"（第 {sellPageIndex + 1}/{totalSellPages} 頁）"
                : string.Empty;
            shopGoldText.text = $"{modeTag}{pageTag} 持有金幣：{gm.Gold} 金｜背包：{gm.Inventory.Count} / {gm.MaxInventorySize}";
        }

        if (shopRefreshButton != null)
        {
            int refreshCost = shopRefreshBaseCost + shopRefreshCountThisVisit;
            bool showRefresh = !isShopSellMode;
            shopRefreshButton.gameObject.SetActive(showRefresh);
            shopRefreshButton.interactable = showRefresh && gm.CanAfford(refreshCost);
            if (shopRefreshButtonLabel != null)
            {
                shopRefreshButtonLabel.text = $"刷新貨架（{refreshCost} 金）";
            }
        }

        bool showPageBtn = isShopSellMode && totalSellPages > 1;
        if (pageNextButton != null)
        {
            pageNextButton.gameObject.SetActive(showPageBtn);
            pageNextButton.interactable = showPageBtn;
            if (pageNextButtonLabel != null)
            {
                pageNextButtonLabel.text = $"切換分頁 ({sellPageIndex + 1}/{totalSellPages})";
            }
        }

        if (healButton != null)
        {
            healButton.gameObject.SetActive(true);
            healButton.interactable = isShopSellMode || gm.Inventory.Count > 0;
            if (healButtonLabel != null)
            {
                if (isShopSellMode)
                {
                    bool useHealAsFallbackPager = pageNextButton == null && totalSellPages > 1 && sellPageIndex + 1 < totalSellPages;
                    healButtonLabel.text = useHealAsFallbackPager
                        ? $"下一頁背包 ({sellPageIndex + 1}/{totalSellPages})"
                        : "返回購買貨架";
                }
                else
                {
                    healButtonLabel.text = $"出售背包道具（{gm.Inventory.Count} 件）";
                }
            }
        }

        if (leaveShopButtonLabel != null)
        {
            leaveShopButtonLabel.text = "進入下一場對戰";
        }

        if (isShopSellMode)
        {
            RefreshShopSellSlots(gm);
        }
        else
        {
            RefreshShopBuySlots(gm);
        }
    }

    private void RefreshShopBuySlots(GameManager gm)
    {
        int count = GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            if (i >= shopStock.Count)
            {
                SetSlotEmpty(i, "無商品");
                continue;
            }

            ItemType itemType = shopStock[i];
            int price = ItemData.GetPrice(itemType);
            bool sold = shopSold[i];
            bool canBuy = !sold && gm.CanAfford(price) && !gm.IsInventoryFull;

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = $"[{ItemData.GetTierLabel(ItemData.GetTier(itemType))}] {ItemData.GetName(itemType)}";

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = ItemData.GetDescription(itemType, isUpgraded: false);

            if (slotPriceTexts[i] != null)
            {
                if (sold)
                    slotPriceTexts[i].text = "已售出";
                else if (gm.IsInventoryFull)
                    slotPriceTexts[i].text = $"{price} 金（背包已滿）";
                else
                    slotPriceTexts[i].text = $"{price} 金";
            }

            if (slotButtons[i] != null)
                slotButtons[i].interactable = canBuy;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = sold ? "已購買" : "購買";
        }
    }

    private void RefreshShopSellSlots(GameManager gm)
    {
        int count = GetSlotCount();
        int offset = sellPageIndex * count;

        for (int i = 0; i < count; i++)
        {
            int invIdx = offset + i;
            if (invIdx >= gm.Inventory.Count)
            {
                SetSlotEmpty(i, "空道具格");
                continue;
            }

            ItemInstance item = gm.Inventory[invIdx];
            int sellPrice = item.GetSellPrice();

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = item.GetDisplayName();

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = item.GetDescription();

            if (slotPriceTexts[i] != null)
                slotPriceTexts[i].text = $"可換得 +{sellPrice} 金";

            if (slotButtons[i] != null)
                slotButtons[i].interactable = true;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = "出售";
        }
    }

    private void OnShopModeToggleClicked()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (currentLocation == LocationType.Shop)
        {
            if (isShopSellMode && pageNextButton == null)
            {
                int pageSize = Mathf.Max(1, GetSlotCount());
                int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)gm.Inventory.Count / pageSize));
                if (sellPageIndex + 1 < totalPages)
                {
                    sellPageIndex++;
                    RefreshShopUI();
                    return;
                }
            }

            isShopSellMode = !isShopSellMode;
            sellPageIndex = 0;
            RefreshShopUI();
        }
        else if (currentLocation == LocationType.Blacksmith && pageNextButton == null)
        {
            OnPageNextClicked();
        }
    }

    private void OnPageNextClicked()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        int pageSize = Mathf.Max(1, GetSlotCount());

        if (currentLocation == LocationType.Shop && isShopSellMode)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)gm.Inventory.Count / pageSize));
            sellPageIndex = (sellPageIndex + 1) % totalPages;
            RefreshShopUI();
        }
        else if (currentLocation == LocationType.Blacksmith)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)blacksmithSlotInventoryIndices.Count / pageSize));
            blacksmithPageIndex = (blacksmithPageIndex + 1) % totalPages;
            RefreshBlacksmithUI();
        }
    }

    #endregion

    #region Blacksmith (三項服務不限次數，依整局次數遞增計價：強化道具 / 批量撕 3 張 / 同點數批量烙印)

    private int GetCurrentBlacksmithUpgradeCost(GameManager gm)
    {
        int count = gm != null ? gm.BlacksmithUpgradeCount : 0;
        return count == 0 ? 0 : blacksmithSubsequentUpgradeCost + (count - 1) * blacksmithUpgradeCostStep;
    }

    private int GetCurrentBlacksmithTrimCost(GameManager gm)
    {
        int count = gm != null ? gm.BlacksmithRemoveCount : 0;
        return blacksmithTrimBaseCost + count * blacksmithTrimCostStep;
    }

    private int GetCurrentBlacksmithEnchantCost(GameManager gm)
    {
        int count = gm != null ? gm.BlacksmithEnchantCount : 0;
        return blacksmithEnchantBaseCost + count * blacksmithEnchantCostStep;
    }

    private void OpenBlacksmith()
    {
        blacksmithPageIndex = 0;
        blacksmithUpgradeUsesThisVisit = 0;
        blacksmithTrimUsesThisVisit = 0;
        blacksmithEnchantUsesThisVisit = 0;
        GetUIManager()?.ShowShop();
        RefreshBlacksmithUI();
    }

    private void RefreshBlacksmithUI()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        int upgradeCost = GetCurrentBlacksmithUpgradeCost(gm);
        int trimCost = GetCurrentBlacksmithTrimCost(gm);
        int enchantCost = GetCurrentBlacksmithEnchantCost(gm);

        if (shopRefreshButton != null)
        {
            shopRefreshButton.gameObject.SetActive(false);
        }

        if (blacksmithServiceRow != null)
        {
            blacksmithServiceRow.SetActive(true);
        }

        // 蒐集全部背包道具（優先未強化擦拭布、其餘未強化、最後已強化）
        blacksmithSlotInventoryIndices.Clear();
        bool hasUpgradeableItem = false;
        for (int i = 0; i < gm.Inventory.Count; i++)
        {
            if (!gm.Inventory[i].IsUpgraded) hasUpgradeableItem = true;
            if (!gm.Inventory[i].IsUpgraded && gm.Inventory[i].Type == ItemType.InkCloth)
                blacksmithSlotInventoryIndices.Add(i);
        }

        for (int i = 0; i < gm.Inventory.Count; i++)
        {
            if (!gm.Inventory[i].IsUpgraded && !blacksmithSlotInventoryIndices.Contains(i))
                blacksmithSlotInventoryIndices.Add(i);
        }

        for (int i = 0; i < gm.Inventory.Count; i++)
        {
            if (gm.Inventory[i].IsUpgraded && !blacksmithSlotInventoryIndices.Contains(i))
                blacksmithSlotInventoryIndices.Add(i);
        }

        int count = Mathf.Max(1, GetSlotCount());
        int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)blacksmithSlotInventoryIndices.Count / count));
        blacksmithPageIndex = Mathf.Clamp(blacksmithPageIndex, 0, totalPages - 1);

        if (shopTitleText != null)
        {
            shopTitleText.text = "暗巷鐵匠｜強化道具・批量撕牌・同點數烙印";
        }

        if (shopGoldText != null)
        {
            string costText = upgradeCost <= 0 ? "首次強化免費" : $"強化：{upgradeCost} 金";
            string pageTag = totalPages > 1 ? $"（第 {blacksmithPageIndex + 1}/{totalPages} 頁）" : string.Empty;
            shopGoldText.text = $"【鐵匠鋪】{costText}{pageTag}｜持有金幣：{gm.Gold} 金｜專屬牌庫：{gm.MasterPlayerDeck.Count} 張";
        }

        // 更新三項服務按鈕狀態（不限單次造訪次數，價格依整局次數即時遞增）
        if (blacksmithUpgradeStatusButton != null)
        {
            blacksmithUpgradeStatusButton.interactable = false;
            if (blacksmithUpgradeStatusLabel != null)
            {
                if (!hasUpgradeableItem)
                    blacksmithUpgradeStatusLabel.text = "① 強化道具（全部滿級）";
                else
                    blacksmithUpgradeStatusLabel.text = upgradeCost <= 0
                        ? "① 強化道具（下方自選・免費）"
                        : $"① 強化道具（下方自選・{upgradeCost} 金）";
            }
        }

        if (blacksmithTrimDeckButton != null)
        {
            int removable = Mathf.Min(blacksmithTrimBatchSize, gm.MasterPlayerDeck.Count - GameManager.MinMasterDeckSize);
            bool atMinDeck = removable <= 0;
            bool canTrim = !atMinDeck && gm.CanAfford(trimCost);
            blacksmithTrimDeckButton.interactable = canTrim;
            if (blacksmithTrimLabel != null)
            {
                if (atMinDeck)
                    blacksmithTrimLabel.text = $"② 撕牌（已達下限 {GameManager.MinMasterDeckSize} 張）";
                else
                    blacksmithTrimLabel.text = $"② 批量撕 {removable} 張（{trimCost} 金）";
            }
        }

        if (blacksmithEnchantCardButton != null)
        {
            bool hasUnenchanted = false;
            for (int i = 0; i < gm.MasterPlayerDeck.Count; i++)
            {
                if (gm.MasterPlayerDeck[i].enchantment == CardEnchantment.None)
                {
                    hasUnenchanted = true;
                    break;
                }
            }

            bool canEnchant = hasUnenchanted && gm.CanAfford(enchantCost);
            blacksmithEnchantCardButton.interactable = canEnchant;
            if (blacksmithEnchantLabel != null)
            {
                if (!hasUnenchanted)
                    blacksmithEnchantLabel.text = "③ 牌面烙印（全部已烙印）";
                else
                    blacksmithEnchantLabel.text = $"③ 同點數烙印（{enchantCost} 金）";
            }
        }

        bool hasMultiplePages = totalPages > 1;
        if (pageNextButton != null)
        {
            pageNextButton.gameObject.SetActive(hasMultiplePages);
            pageNextButton.interactable = hasMultiplePages;
            if (pageNextButtonLabel != null)
            {
                pageNextButtonLabel.text = $"切換分頁 ({blacksmithPageIndex + 1}/{totalPages})";
            }
        }

        if (healButton != null)
        {
            bool fallbackPager = pageNextButton == null && hasMultiplePages;
            healButton.gameObject.SetActive(fallbackPager);
            healButton.interactable = fallbackPager;
            if (fallbackPager && healButtonLabel != null)
            {
                healButtonLabel.text = $"切換分頁 ({blacksmithPageIndex + 1}/{totalPages})";
            }
        }

        if (leaveShopButtonLabel != null)
        {
            leaveShopButtonLabel.text = "離開鐵匠鋪（進入下一戰）";
        }

        int offset = blacksmithPageIndex * count;
        for (int i = 0; i < count; i++)
        {
            int listIdx = offset + i;
            if (listIdx >= blacksmithSlotInventoryIndices.Count)
            {
                SetSlotEmpty(i, "無可強化道具");
                continue;
            }

            int invIdx = blacksmithSlotInventoryIndices[listIdx];
            ItemInstance item = gm.Inventory[invIdx];
            bool canUpgrade = !item.IsUpgraded && gm.CanAfford(upgradeCost);

            if (slotNameTexts[i] != null)
                slotNameTexts[i].text = item.IsUpgraded
                    ? item.GetDisplayName()
                    : $"{item.GetDisplayName()} → {ItemData.GetName(item.Type)}+";

            if (slotDescTexts[i] != null)
                slotDescTexts[i].text = item.IsUpgraded
                    ? $"已強化：{item.GetDescription()}"
                    : $"強化後：{ItemData.GetDescription(item.Type, isUpgraded: true)}";

            if (slotPriceTexts[i] != null)
            {
                if (item.IsUpgraded)
                    slotPriceTexts[i].text = "已強化";
                else
                    slotPriceTexts[i].text = upgradeCost <= 0 ? "免費強化" : $"{upgradeCost} 金";
            }

            if (slotButtons[i] != null)
                slotButtons[i].interactable = canUpgrade;

            if (slotButtonLabels != null && i < slotButtonLabels.Length && slotButtonLabels[i] != null)
                slotButtonLabels[i].text = item.IsUpgraded ? "已強化" : "強化";
        }
    }

    private void OnBlacksmithTrimDeckClicked()
    {
        if (currentLocation != LocationType.Blacksmith) return;

        GameManager gm = GetGameManager();
        UIManager ui = GetUIManager();
        if (gm == null || ui == null) return;

        int cost = GetCurrentBlacksmithTrimCost(gm);
        int targetTrimCount = Mathf.Min(blacksmithTrimBatchSize, gm.MasterPlayerDeck.Count - GameManager.MinMasterDeckSize);
        if (targetTrimCount <= 0 || !gm.CanAfford(cost))
        {
            return;
        }

        ui.ShowDeckPicker(
            $"【批量撕牌（{cost} 金）】請一次自選 {targetTrimCount} 張牌永久移出專屬手牌庫：",
            gm.MasterPlayerDeck,
            isSelectable: _ => true,
            onConfirmIndices: indices =>
            {
                if (indices != null && indices.Count == targetTrimCount && gm.TryRemoveCardsFromMasterDeck(indices) > 0)
                {
                    gm.ModifyGold(-cost);
                    blacksmithTrimUsesThisVisit++;
                    if (blacksmithTrimUsesThisVisit >= 3) AchievementManager.Unlock("high_roller_shop");
                    RefreshBlacksmithUI();
                }
            },
            onCancel: RefreshBlacksmithUI,
            maxSelectCount: targetTrimCount,
            requireExactSelect: true);
    }

    private void OnBlacksmithEnchantCardClicked()
    {
        if (currentLocation != LocationType.Blacksmith) return;

        GameManager gm = GetGameManager();
        UIManager ui = GetUIManager();
        if (gm == null || ui == null) return;

        int cost = GetCurrentBlacksmithEnchantCost(gm);
        if (!gm.CanAfford(cost))
        {
            return;
        }

        ui.ShowDeckPicker(
            $"【同點數批量烙印（{cost} 金）】請點選任 1 張未烙印牌，將對所有同點數未烙印牌貼上印記：",
            gm.MasterPlayerDeck,
            isSelectable: c => c != null && c.enchantment == CardEnchantment.None,
            onConfirmIndices: indices =>
            {
                if (indices == null || indices.Count == 0) return;
                Card pickedCard = gm.MasterPlayerDeck[indices[0]];
                Rank targetRank = pickedCard.Rank;
                int sameRankUnenchanted = CountUnenchantedRank(gm.MasterPlayerDeck, targetRank);

                List<CardEnchantment> pool = new List<CardEnchantment>
                {
                    CardEnchantment.BloodPact,
                    CardEnchantment.Gilded,
                    CardEnchantment.Heavy,
                    CardEnchantment.DarkEye
                };
                ShuffleList(pool);
                CardEnchantment optA = pool[0];
                CardEnchantment optB = pool[1];

                List<string> labels = new List<string>
                {
                    Card.GetEnchantmentDescription(optA),
                    Card.GetEnchantmentDescription(optB)
                };

                ui.ShowOptionPicker(
                    $"為所有【{pickedCard.GetRankString()}】（共 {sameRankUnenchanted} 張未烙印牌）選擇 1 種永久烙印（{cost} 金）：",
                    labels,
                    choiceIdx =>
                    {
                        CardEnchantment pickedEnch = choiceIdx == 0 ? optA : optB;
                        if (gm.TryEnchantRankInMasterDeck(targetRank, pickedEnch) > 0)
                        {
                            gm.ModifyGold(-cost);
                            blacksmithEnchantUsesThisVisit++;
                            if (blacksmithEnchantUsesThisVisit >= 3) AchievementManager.Unlock("high_roller_shop");
                            RefreshBlacksmithUI();
                        }
                    },
                    cancelLabel: "取消",
                    onCancel: RefreshBlacksmithUI);
            },
            onCancel: RefreshBlacksmithUI,
            maxSelectCount: 1,
            requireExactSelect: true,
            customSelectionHint: c =>
            {
                int countSame = CountUnenchantedRank(gm.MasterPlayerDeck, c.Rank);
                return $"將為牌庫中所有【{c.GetRankString()}】（共 {countSame} 張未烙印牌）貼上印記";
            });
    }

    private static int CountUnenchantedRank(IReadOnlyList<Card> deck, Rank rank)
    {
        int count = 0;
        for (int i = 0; i < deck.Count; i++)
        {
            if (deck[i] != null && deck[i].Rank == rank && deck[i].enchantment == CardEnchantment.None)
            {
                count++;
            }
        }
        return count;
    }

    #endregion

    private void OnShopOrBlacksmithSlotClicked(int slotIdx)
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (currentLocation == LocationType.Shop)
        {
            if (isShopSellMode)
            {
                int invIdx = sellPageIndex * Mathf.Max(1, GetSlotCount()) + slotIdx;
                if (invIdx < 0 || invIdx >= gm.Inventory.Count) return;

                int sellPrice = gm.Inventory[invIdx].GetSellPrice();
                if (gm.RemoveItemAt(invIdx))
                {
                    gm.ModifyGold(sellPrice);
                    if (gm.Inventory.Count == 0)
                    {
                        isShopSellMode = false;
                        sellPageIndex = 0;
                    }
                    RefreshShopUI();
                }
            }
            else
            {
                if (slotIdx < 0 || slotIdx >= shopStock.Count || shopSold[slotIdx]) return;

                ItemType itemType = shopStock[slotIdx];
                int price = ItemData.GetPrice(itemType);
                if (!gm.CanAfford(price) || gm.IsInventoryFull) return;

                if (gm.TryAddItem(itemType, isUpgraded: false))
                {
                    gm.ModifyGold(-price);
                    shopSold[slotIdx] = true;
                    RefreshShopUI();
                }
            }
        }
        else if (currentLocation == LocationType.Blacksmith)
        {
            int listIdx = blacksmithPageIndex * Mathf.Max(1, GetSlotCount()) + slotIdx;
            if (listIdx < 0 || listIdx >= blacksmithSlotInventoryIndices.Count)
            {
                return;
            }

            int invIdx = blacksmithSlotInventoryIndices[listIdx];
            int upgradeCost = GetCurrentBlacksmithUpgradeCost(gm);
            if (!gm.CanAfford(upgradeCost)) return;

            if (gm.TryUpgradeItem(invIdx))
            {
                if (upgradeCost > 0)
                {
                    gm.ModifyGold(-upgradeCost);
                }

                gm.IncrementBlacksmithUpgradeCount();
                blacksmithUpgradeUsesThisVisit++;
                if (blacksmithUpgradeUsesThisVisit >= 3) AchievementManager.Unlock("high_roller_shop");
                RefreshBlacksmithUI();
            }
        }
    }

    #region Altar (祭壇：代價換祝福＋花錢重抽) & Oasis (綠洲：免費回血＋付費續回)

    private void OpenAltar()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        altarRerollCount = 0;
        altarContractSigned = false;
        ResetEventPanelSubStates();
        RollAltarContract(gm, avoidPrevious: false);

        GetUIManager()?.ShowEvent();
        RefreshAltarUI(gm);
    }

    private void RollAltarContract(GameManager gm, bool avoidPrevious)
    {
        AltarCurse prevCurse = currentAltarCurse;
        AltarBlessing prevBlessing = currentAltarBlessing;

        List<AltarCurse> cursePool = new List<AltarCurse>();
        if (!gm.forbidHighCardWin) cursePool.Add(AltarCurse.ForbidHighCardWin);
        if (gm.MaxPlayerHP > altarMinMaxHp) cursePool.Add(AltarCurse.ReduceMaxHpByTwo);
        if (!gm.hasForbiddenItemType) cursePool.Add(AltarCurse.ForbidSpecificItem);
        if (cursePool.Count == 0) cursePool.Add(AltarCurse.ForbidHighCardWin);

        List<AltarBlessing> blessingPool = new List<AltarBlessing> { AltarBlessing.BlockBossAbility };
        if (!gm.refillItemsOnBattleStart) blessingPool.Add(AltarBlessing.RefillItemsOnBattleStart);

        for (int attempt = 0; attempt < 6; attempt++)
        {
            currentAltarCurse = cursePool[Random.Range(0, cursePool.Count)];
            altarForbiddenItem = ItemData.GetRandomCommonItem();
            currentAltarBlessing = blessingPool[Random.Range(0, blessingPool.Count)];
            if (!avoidPrevious || currentAltarCurse != prevCurse || currentAltarBlessing != prevBlessing)
            {
                break;
            }
        }
    }

    private void RefreshAltarUI(GameManager gm)
    {
        string curseDesc = GetAltarCurseDescription(currentAltarCurse, altarForbiddenItem);
        string blessingDesc = GetAltarBlessingDescription(currentAltarBlessing);
        int rerollCost = altarRerollBaseCost + altarRerollCount * altarRerollCostStep;

        if (eventTitleText != null)
            eventTitleText.text = "血墨祭壇";

        if (eventDescText != null)
            eventDescText.text =
                $"陰暗祭壇浮現一紙等價交換的契約（每趟限簽 1 份｜持有金幣：{gm.Gold} 金）：\n\n【限制】{curseDesc}\n【祝福】{blessingDesc}\n\n是否接受這份契約？";

        if (optionAText != null)
            optionAText.text = altarContractSigned ? "已簽訂契約" : "接受契約（獲得祝福並承擔限制）";

        if (optionBText != null)
            optionBText.text = "離開／下一戰";

        if (optionAButton != null)
            optionAButton.interactable = !altarContractSigned;

        if (optionBButton != null)
            optionBButton.interactable = true;

        if (optionRerollButton != null)
        {
            bool showReroll = !altarContractSigned;
            optionRerollButton.gameObject.SetActive(showReroll);
            optionRerollButton.interactable = showReroll && gm.CanAfford(rerollCost);
            if (optionRerollText != null)
            {
                optionRerollText.text = gm.CanAfford(rerollCost)
                    ? $"獻祭重抽契約（{rerollCost} 金）"
                    : $"重抽契約（{rerollCost} 金・金幣不足）";
            }
        }
    }

    private void OnAltarRerollClicked()
    {
        if (currentLocation != LocationType.Altar || altarContractSigned) return;

        GameManager gm = GetGameManager();
        if (gm == null) return;

        int cost = altarRerollBaseCost + altarRerollCount * altarRerollCostStep;
        if (!gm.CanAfford(cost)) return;

        gm.ModifyGold(-cost);
        altarRerollCount++;
        if (altarRerollCount >= 3) AchievementManager.Unlock("high_roller_shop");
        RollAltarContract(gm, avoidPrevious: true);
        RefreshAltarUI(gm);
    }

    private void OpenOasis()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        oasisUsedFreeHeal = false;
        oasisPaidHealCount = 0;
        ResetEventPanelSubStates();

        GetUIManager()?.ShowEvent();
        RefreshOasisUI(gm);
    }

    private void RefreshOasisUI(GameManager gm)
    {
        if (optionRerollButton != null)
        {
            optionRerollButton.gameObject.SetActive(false);
        }

        if (eventTitleText != null)
            eventTitleText.text = "幽暗綠洲";

        int paidCost = oasisPaidHealBaseCost + oasisPaidHealCount * oasisPaidHealCostStep;
        bool isFullHp = gm.PlayerHP >= gm.MaxPlayerHP;

        if (eventDescText != null)
        {
            string statusNote = !oasisUsedFreeHeal
                ? $"你可以在此免費喘息一次，回復 {oasisHealAmount} 點生命值（之後可付費續回）。"
                : $"免費休息已使用，可付費調養（{paidCost} 金回復 {oasisPaidHealAmount} 點生命值）。";
            eventDescText.text =
                $"霧氣散去，一張無人看守的舊牌桌靜靜佇立在微光之下。\n{statusNote}\n\n（目前生命：{gm.PlayerHP} / {gm.MaxPlayerHP}｜持有金幣：{gm.Gold} 金）";
        }

        if (optionAButton != null)
        {
            if (!oasisUsedFreeHeal)
            {
                optionAButton.interactable = !isFullHp;
                if (optionAText != null)
                {
                    optionAText.text = isFullHp
                        ? "免費休息（生命已滿）"
                        : $"免費休息回復 {oasisHealAmount} HP";
                }
            }
            else
            {
                bool canPay = !isFullHp && gm.CanAfford(paidCost);
                optionAButton.interactable = canPay;
                if (optionAText != null)
                {
                    if (isFullHp)
                        optionAText.text = "付費調養（生命已滿）";
                    else if (!gm.CanAfford(paidCost))
                        optionAText.text = $"付費調養（{paidCost} 金・金幣不足）";
                    else
                        optionAText.text = $"付費調養（{paidCost} 金 回 {oasisPaidHealAmount} HP）";
                }
            }
        }

        if (optionBText != null)
            optionBText.text = "離開／下一戰";

        if (optionBButton != null)
            optionBButton.interactable = true;
    }

    private void OnEventOptionAClicked()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (currentLocation == LocationType.Altar)
        {
            if (altarContractSigned) return;
            altarContractSigned = true;
            if (altarRerollCount >= 2) AchievementManager.Unlock("high_roller_shop");
            ApplyAltarContract(gm);
            if (optionRerollButton != null)
            {
                optionRerollButton.gameObject.SetActive(false);
            }
            LeaveCurrentLocation();
        }
        else if (currentLocation == LocationType.Oasis)
        {
            if (gm.PlayerHP >= gm.MaxPlayerHP) return;

            if (!oasisUsedFreeHeal)
            {
                oasisUsedFreeHeal = true;
                gm.ModifyPlayerHP(+oasisHealAmount);
                RefreshOasisUI(gm);
            }
            else
            {
                int paidCost = oasisPaidHealBaseCost + oasisPaidHealCount * oasisPaidHealCostStep;
                if (!gm.CanAfford(paidCost)) return;
                gm.ModifyGold(-paidCost);
                oasisPaidHealCount++;
                if (oasisPaidHealCount >= 2) AchievementManager.Unlock("high_roller_shop");
                gm.ModifyPlayerHP(+oasisPaidHealAmount);
                RefreshOasisUI(gm);
            }
        }
        else if (currentLocation == LocationType.UnknownEvent)
        {
            ExecuteUnknownEventOptionA(gm);
        }
    }

    private void OnEventOptionBClicked()
    {
        GameManager gm = GetGameManager();
        if (currentLocation == LocationType.UnknownEvent && gm != null)
        {
            ExecuteUnknownEventOptionB(gm);
            return;
        }

        LeaveCurrentLocation();
    }

    private void ResetEventPanelSubStates()
    {
        if (eventButtonsBar != null) eventButtonsBar.SetActive(true);
        if (optionAButton != null) optionAButton.gameObject.SetActive(true);
        if (optionBButton != null) optionBButton.gameObject.SetActive(true);
        if (eventContinueButton != null) eventContinueButton.gameObject.SetActive(false);
        if (eventSmugglerPanel != null) eventSmugglerPanel.SetActive(false);
    }

    #region 8 Revised Unknown Events (？格)

    private void OpenUnknownEvent()
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        if (usedEventIds.Count >= TotalUnknownEvents)
        {
            usedEventIds.Clear();
        }

        List<int> available = new List<int>(TotalUnknownEvents);
        for (int id = 1; id <= TotalUnknownEvents; id++)
        {
            if (!usedEventIds.Contains(id)) available.Add(id);
        }

        currentEventId = available[Random.Range(0, available.Count)];
        usedEventIds.Add(currentEventId);
        unknownEventResolved = false;

        ResetEventPanelSubStates();
        if (optionRerollButton != null) optionRerollButton.gameObject.SetActive(false);

        GetUIManager()?.ShowEvent();
        RefreshUnknownEventUI(gm);
    }

    private void RefreshUnknownEventUI(GameManager gm)
    {
        if (unknownEventResolved) return;

        int unenchantedCount = CountAllUnenchanted(gm.MasterPlayerDeck);
        int deckCount = gm.MasterPlayerDeck.Count;
        bool canTrimDeck = deckCount > GameManager.MinMasterDeckSize;

        switch (currentEventId)
        {
            case 1: // 斷指老千的殘局
                SetEventTexts(
                    "未知事件｜斷指老千的殘局",
                    $"昏暗角桌旁坐著一名缺了兩指的老千，他把一只上了蠟封的木盒推到你面前：「要真傢伙，就拿血來換；怕痛的話，付錢拿件次貨走吧。」\n（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}｜金幣：{gm.Gold} 金）",
                    gm.PlayerHP > 2 ? "【高風險】失去 2 HP → 獲得 1 件「已強化」隨機道具" : "【高風險】失去 2 HP（血量不足）",
                    gm.PlayerHP > 2,
                    gm.CanAfford(5) ? "【保守】花費 5 金 → 獲得 1 件未強化隨機道具" : "【保守】花費 5 金（金幣不足）",
                    gm.CanAfford(5));
                break;

            case 2: // 沸騰的血池洗牌
                SetEventTexts(
                    "未知事件｜沸騰的血池洗牌",
                    $"地磚裂縫湧出溫熱的黑紅血池，裡頭漂浮著微微發燙的印記刻印。「把牌浸進去——要以血立契，還是以金鍍面？」\n（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}｜金幣：{gm.Gold} 金｜未烙印牌：{unenchantedCount} 張）",
                    (gm.PlayerHP > 2 && unenchantedCount > 0)
                        ? $"【高風險】失去 2 HP → 自選最多 {Mathf.Min(2, unenchantedCount)} 張牌貼上【血契】"
                        : (unenchantedCount == 0 ? "【高風險】無未烙印牌可選" : "【高風險】失去 2 HP（血量不足）"),
                    gm.PlayerHP > 2 && unenchantedCount > 0,
                    (gm.CanAfford(6) && unenchantedCount > 0)
                        ? "【保守】花費 6 金 → 隨機替最多 2 張未烙印牌貼上【鍍金】"
                        : (unenchantedCount == 0 ? "【保守】無未烙印牌可選" : "【保守】花費 6 金（金幣不足）"),
                    gm.CanAfford(6) && unenchantedCount > 0);
                break;

            case 3: // 盲眼裁縫的剪刀（修訂版）
                SetEventTexts(
                    "未知事件｜盲眼裁縫的剪刀",
                    $"蒙著灰布的裁縫舉起生鏽長剪：「牌庫太厚，手氣就散。免費幫你剪——閉眼隨便剪 4 張，還是你自己挑 2 張？」\n（目前專屬牌庫：{deckCount} 張｜精簡下限：{GameManager.MinMasterDeckSize} 張）",
                    canTrimDeck
                        ? $"【高風險】免費隨機永久移除最多 {Mathf.Min(4, deckCount - GameManager.MinMasterDeckSize)} 張牌"
                        : $"【高風險】牌庫已達下限（{GameManager.MinMasterDeckSize} 張）",
                    canTrimDeck,
                    canTrimDeck
                        ? $"【保守】免費自選永久移除最多 {Mathf.Min(2, deckCount - GameManager.MinMasterDeckSize)} 張牌"
                        : $"【保守】牌庫已達下限（{GameManager.MinMasterDeckSize} 張）",
                    canTrimDeck);
                break;

            case 4: // 詭異的鏡面賭注
                SetEventTexts(
                    "未知事件｜詭異的鏡面賭注",
                    $"一面佈滿裂紋的銀鏡倒映著你的手牌。鏡中傳來低語：「削去一分壽命，我可以完整複製一張你的王牌；不然，拿錢順便帶走兩片碎鏡吧。」\n（目前最大生命上限：{gm.MaxPlayerHP}｜專屬牌庫：{deckCount} 張）",
                    gm.MaxPlayerHP > 2
                        ? "【高風險】生命上限 -1 → 自選 1 張牌深拷貝永久加入牌庫（保留印記）"
                        : "【高風險】生命上限已達最低值 2",
                    gm.MaxPlayerHP > 2,
                    "【保守】獲得 7 金幣，但下場戰鬥手牌庫暫時混入 2 張碎鏡廢牌",
                    true);
                break;

            case 5: // 走私客的暗格（修訂版）
                SetEventTexts(
                    "未知事件｜走私客的暗格",
                    $"桌底暗格被敲響，走私客遞出一袋沉甸甸的血金：「拿走 12 金，不過債主會盯上你；或者拿你包裡一件傢伙跟我換 6 金。」\n（目前金幣：{gm.Gold} 金｜背包：{gm.Inventory.Count}/{gm.MaxInventorySize}）",
                    "【高風險】獲得 12 金幣，但獲得【債主追殺】（之後敵方勝出傷害 +1 HP）",
                    true,
                    gm.Inventory.Count > 0
                        ? "【保守】交出背包中指定 1 件道具 → 換取 6 金幣"
                        : "【保守】背包為空，無道具可交出",
                    gm.Inventory.Count > 0);
                break;

            case 6: // 鴉片煙霧與幻覺
                SetEventTexts(
                    "未知事件｜鴉片煙霧與幻覺",
                    $"濃郁的紫灰煙霧漫過走廊，吸入後視線變得扭曲卻異常敏銳。\n（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}）",
                    "【高風險】吸入煙霧 → 獲得【靈視】（首手偷看敵 1 牌）與【致幻】（首手自己 1 牌沾墨）",
                    true,
                    "【保守】屏息穿過 → 回復 2 HP（不超過上限）",
                    true);
                break;

            case 7: // 鏽蝕的斷頭台（修訂版）
                SetEventTexts(
                    "未知事件｜鏽蝕的斷頭台",
                    $"走廊盡頭擺著一座迷你牌桌斷頭台，刀刃正懸在金袋之上：「從你的牌庫盲抽一張——J 以上帶走 10 金並免費強化一件道具；10 以下，留 3 滴血！」\n（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}｜牌庫：{deckCount} 張）",
                    "【高風險】盲抽 1 張牌（J/Q/K/A：+10 金＋免費強化；6～10：失去 3 HP）",
                    true,
                    "【保守】安全拿走桌邊零錢 → 獲得 3 金幣",
                    true);
                break;

            case 8: // 默哀的無名墓碑（修訂版）
                SetEventTexts(
                    "未知事件｜默哀的無名墓碑",
                    $"前廳暗角立著一座沒有刻名的石碑，碑前放著前任賭徒遺落的道具與乾涸酒杯。\n（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}｜背包：{gm.Inventory.Count}/{gm.MaxInventorySize}）",
                    "【高風險】免費拿走 1 件隨機通用道具，但下場戰鬥敵方血量 +2 HP",
                    true,
                    gm.PlayerHP < gm.MaxPlayerHP
                        ? "【保守】整理碑前供品 → 回復 2 HP"
                        : "【保守】整理碑前供品 → 生命已滿，改獲 4 金幣",
                    true);
                break;
        }
    }

    private void ExecuteUnknownEventOptionA(GameManager gm)
    {
        if (unknownEventResolved) return;
        UIManager ui = GetUIManager();

        switch (currentEventId)
        {
            case 1: // 斷指老千高風險：-2 HP -> 1 件已強化隨機道具
                if (gm.PlayerHP <= 2) return;
                gm.ModifyPlayerHP(-2);
                ItemInstance upgradedItem = new ItemInstance(ItemData.GetRandomCommonItem(), isUpgraded: true);
                SetEventButtonsInteractable(false);
                gm.GrantItemWithOverflowAsync(upgradedItem, () =>
                {
                    ShowUnknownEventResult($"你忍痛付出 2 HP，從蠟封木盒裡取出了強化道具【{upgradedItem.GetDisplayName()}】！");
                });
                break;

            case 2: // 血池高風險：-2 HP -> DeckPicker 多選最多 2 張未烙印牌貼血契
            {
                int unenchanted = CountAllUnenchanted(gm.MasterPlayerDeck);
                if (gm.PlayerHP <= 2 || unenchanted <= 0 || ui == null) return;
                int pickCount = Mathf.Min(2, unenchanted);
                ui.ShowDeckPicker(
                    $"【沸騰的血池】請選擇 {pickCount} 張未烙印牌貼上【血契】：",
                    gm.MasterPlayerDeck,
                    isSelectable: c => c != null && c.enchantment == CardEnchantment.None,
                    onConfirmIndices: indices =>
                    {
                        gm.ModifyPlayerHP(-2);
                        gm.EnchantMasterDeckCardsAtIndices(indices, CardEnchantment.BloodPact, out List<string> names);
                        ShowUnknownEventResult($"你以 2 HP 為代價，為 {string.Join("、", names)} 永久刻上了【血契】印記！");
                    },
                    onCancel: () => RefreshUnknownEventUI(gm),
                    maxSelectCount: pickCount,
                    requireExactSelect: true);
                break;
            }

            case 3: // 盲眼裁縫高風險：免費隨機移除最多 4 張
            {
                int removed = gm.RemoveRandomCardsFromMasterDeck(4, out List<string> removedNames);
                if (removed <= 0) return;
                ShowUnknownEventResult($"盲眼裁縫手起刀落，免費隨機剪除了 {removed} 張牌：{string.Join("、", removedNames)}（剩餘 {gm.MasterPlayerDeck.Count} 張）！");
                break;
            }

            case 4: // 詭異鏡面高風險：MaxHP -1 -> DeckPicker 單選 1 張深拷貝永久加入
                if (gm.MaxPlayerHP <= 2 || ui == null) return;
                ui.ShowDeckPicker(
                    "【詭異的鏡面賭注】請選擇 1 張牌深拷貝永久加入專屬牌庫（保留印記）：",
                    gm.MasterPlayerDeck,
                    isSelectable: _ => true,
                    onConfirmIndices: indices =>
                    {
                        if (indices == null || indices.Count == 0) return;
                        gm.SetMaxPlayerHP(Mathf.Max(2, gm.MaxPlayerHP - 1));
                        if (gm.DuplicateMasterDeckCard(indices[0], out Card cloned))
                        {
                            ShowUnknownEventResult($"你的最大生命上限降為 {gm.MaxPlayerHP}，銀鏡映出了永久複本 {cloned} 並加入你的專屬牌庫（目前 {gm.MasterPlayerDeck.Count} 張）！");
                        }
                    },
                    onCancel: () => RefreshUnknownEventUI(gm),
                    maxSelectCount: 1,
                    requireExactSelect: true);
                break;

            case 5: // 走私客高風險：+12 金 + 債主追殺
                gm.ModifyGold(+12);
                gm.hasDebtCollectorCurse = true;
                ShowUnknownEventResult("你收下了 12 金幣！但遠處傳來低沉腳步聲——獲得【債主追殺】（之後每戰敵方勝出傷害額外 +1 HP）！");
                break;

            case 6: // 鴉片煙霧高風險：靈視 + 致幻
                gm.hasSpiritSightBlessing = true;
                gm.hasHallucinationCurse = true;
                ShowUnknownEventResult("紫霧湧入雙眼！獲得【靈視】（每戰第 1 手自動偷看對手 1 張手牌）與【致幻】（每戰第 1 手自己 1 張手牌沾墨）！");
                break;

            case 7: // 鏽蝕斷頭台高風險：抽 1 張牌 >= 11 得 10 金+強化 / <= 10 扣 3 HP
            {
                Card drawn = gm.PeekRandomCardFromMasterDeck();
                if ((int)drawn.Rank >= (int)Rank.Jack)
                {
                    gm.ModifyGold(+10);
                    if (gm.TryUpgradeRandomInventoryItem(out string upName))
                    {
                        ShowUnknownEventResult($"你盲抽出了【{drawn}】（點數 ≥ J）！成功帶走 +10 金幣，並免費強化了【{upName}】！");
                    }
                    else
                    {
                        gm.ModifyGold(+4);
                        ShowUnknownEventResult($"你盲抽出了【{drawn}】（點數 ≥ J）！帶走 +10 金幣；因背包無可強化道具，額外折換 +4 金幣！");
                    }
                }
                else
                {
                    int nextHp = gm.PlayerHP - 3;
                    if (nextHp <= 0)
                    {
                        gm.ModifyPlayerHP(-3);
                        GetUIManager()?.ShowResult(false, gm.BuildDefeatDetailText("鏽蝕的斷頭台"));
                        return;
                    }

                    gm.ModifyPlayerHP(-3);
                    ShowUnknownEventResult($"刀刃落下！你抽出了【{drawn}】（點數 ≤ 10），慘失 3 HP（剩餘生命：{gm.PlayerHP}/{gm.MaxPlayerHP}）！");
                }
                break;
            }

            case 8: // 無名墓碑高風險：免費 1 件隨機道具 + 下場敵方 HP +2
            {
                ItemInstance graveItem = new ItemInstance(ItemData.GetRandomCommonItem(), isUpgraded: false);
                gm.nextBattleEnemyBonusHP += 2;
                SetEventButtonsInteractable(false);
                gm.GrantItemWithOverflowAsync(graveItem, () =>
                {
                    ShowUnknownEventResult($"你拾起了墓前的【{graveItem.GetDisplayName()}】，但陰寒氣息附著在前方牌桌——下場戰鬥敵方血量 +2 HP！");
                });
                break;
            }
        }
    }

    private void ExecuteUnknownEventOptionB(GameManager gm)
    {
        if (unknownEventResolved) return;
        UIManager ui = GetUIManager();

        switch (currentEventId)
        {
            case 1: // 斷指老千保守：-5 金 -> 1 件未強化隨機道具
                if (!gm.CanAfford(5)) return;
                gm.ModifyGold(-5);
                ItemInstance baseItem = new ItemInstance(ItemData.GetRandomCommonItem(), isUpgraded: false);
                SetEventButtonsInteractable(false);
                gm.GrantItemWithOverflowAsync(baseItem, () =>
                {
                    ShowUnknownEventResult($"你付了 5 金幣，換得【{baseItem.GetDisplayName()}】！");
                });
                break;

            case 2: // 血池保守：-6 金 -> 隨機最多 2 張未烙印牌貼鍍金
                if (!gm.CanAfford(6) || CountAllUnenchanted(gm.MasterPlayerDeck) <= 0) return;
                gm.ModifyGold(-6);
                gm.EnchantRandomUnenchantedCards(2, CardEnchantment.Gilded, out List<string> gildedNames);
                ShowUnknownEventResult($"你投入 6 金幣，血池替 {string.Join("、", gildedNames)} 鍍上了閃耀的【鍍金】印記！");
                break;

            case 3: // 盲眼裁縫保守：免費自選移除最多 2 張
            {
                int removable = Mathf.Min(2, gm.MasterPlayerDeck.Count - GameManager.MinMasterDeckSize);
                if (removable <= 0 || ui == null) return;
                ui.ShowDeckPicker(
                    $"【盲眼裁縫的剪刀】請免費自選最多 {removable} 張牌永久移出專屬牌庫：",
                    gm.MasterPlayerDeck,
                    isSelectable: _ => true,
                    onConfirmIndices: indices =>
                    {
                        if (indices == null || indices.Count == 0) return;
                        int removed = gm.TryRemoveCardsFromMasterDeck(indices, countAsBlacksmith: false);
                        ShowUnknownEventResult($"你親手剪除了 {removed} 張多餘的牌（目前專屬牌庫剩餘 {gm.MasterPlayerDeck.Count} 張）！");
                    },
                    onCancel: () => RefreshUnknownEventUI(gm),
                    maxSelectCount: removable,
                    requireExactSelect: false);
                break;
            }

            case 4: // 詭異鏡面保守：+7 金 + 下場混入 2 張碎鏡廢牌
                gm.ModifyGold(+7);
                gm.nextBattleTempBlankCards += 2;
                ShowUnknownEventResult("你收下 7 金幣並拾起兩片碎鏡——下場戰鬥的專屬手牌庫將暫時混入 2 張 0 點無花色碎鏡廢牌（該戰結束後消失）！");
                break;

            case 5: // 走私客保守：展開背包道具清單讓玩家挑選交出哪一件換 6 金
                if (gm.Inventory.Count == 0) return;
                ShowSmugglerItemList(gm);
                break;

            case 6: // 鴉片煙霧保守：回復 2 HP
                gm.ModifyPlayerHP(+2);
                ShowUnknownEventResult($"你屏住呼吸穿過煙霧並稍作調息，回復 2 HP（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}）！");
                break;

            case 7: // 鏽蝕斷頭台保守：安全拿 3 金
                gm.ModifyGold(+3);
                ShowUnknownEventResult("你不碰刀刃，只順手收起桌邊散落的 3 金幣便轉身離去。");
                break;

            case 8: // 無名墓碑保守：回復 2 HP（滿血改得 4 金）
                if (gm.PlayerHP < gm.MaxPlayerHP)
                {
                    gm.ModifyPlayerHP(+2);
                    ShowUnknownEventResult($"你靜靜整理碑前供品，心神安定，回復 2 HP（目前生命：{gm.PlayerHP}/{gm.MaxPlayerHP}）！");
                }
                else
                {
                    gm.ModifyGold(+4);
                    ShowUnknownEventResult("你靜靜整理碑前供品，因生命已滿，在石碑底座發現了 4 金幣！");
                }
                break;
        }
    }

    private void ShowSmugglerItemList(GameManager gm)
    {
        if (eventSmugglerPanel == null)
        {
            // 若未綁定清單面板的安全保底：賣出第 0 件
            OnSmugglerItemPicked(0);
            return;
        }

        if (eventButtonsBar != null) eventButtonsBar.SetActive(false);
        eventSmugglerPanel.SetActive(true);

        if (eventDescText != null)
        {
            eventDescText.text = "【走私客的暗格】請點選要交出換取 6 金幣的背包道具：";
        }

        if (smugglerItemButtons != null && smugglerItemTexts != null)
        {
            int max = Mathf.Min(smugglerItemButtons.Length, smugglerItemTexts.Length);
            for (int i = 0; i < max; i++)
            {
                bool has = i < gm.Inventory.Count;
                if (smugglerItemButtons[i] != null)
                {
                    smugglerItemButtons[i].gameObject.SetActive(has);
                    smugglerItemButtons[i].interactable = has;
                }

                if (has && smugglerItemTexts[i] != null)
                {
                    smugglerItemTexts[i].text = $"交出：{gm.Inventory[i].GetDisplayName()}（換 +6 金）";
                }
            }
        }
    }

    private void OnSmugglerItemPicked(int itemIdx)
    {
        GameManager gm = GetGameManager();
        if (gm == null || itemIdx < 0 || itemIdx >= gm.Inventory.Count) return;

        string givenName = gm.Inventory[itemIdx].GetDisplayName();
        if (gm.RemoveItemAt(itemIdx))
        {
            gm.ModifyGold(+6);
            if (eventSmugglerPanel != null) eventSmugglerPanel.SetActive(false);
            ShowUnknownEventResult($"你把【{givenName}】塞進暗格，走私客爽快地推回 6 金幣！");
        }
    }

    private void OnSmugglerCancelClicked()
    {
        if (eventSmugglerPanel != null) eventSmugglerPanel.SetActive(false);
        if (eventButtonsBar != null) eventButtonsBar.SetActive(true);
        GameManager gm = GetGameManager();
        if (gm != null) RefreshUnknownEventUI(gm);
    }

    private void ShowUnknownEventResult(string resultMessage)
    {
        unknownEventResolved = true;
        if (eventDescText != null) eventDescText.text = resultMessage;
        if (eventButtonsBar != null) eventButtonsBar.SetActive(false);
        if (eventSmugglerPanel != null) eventSmugglerPanel.SetActive(false);
        if (eventContinueButton != null)
        {
            eventContinueButton.gameObject.SetActive(true);
            eventContinueButton.interactable = true;
        }
    }

    private void SetEventTexts(string title, string desc, string optALabel, bool optAEnabled, string optBLabel, bool optBEnabled)
    {
        if (eventTitleText != null) eventTitleText.text = title;
        if (eventDescText != null) eventDescText.text = desc;
        if (optionAText != null) optionAText.text = optALabel;
        if (optionBText != null) optionBText.text = optBLabel;
        if (optionAButton != null) optionAButton.interactable = optAEnabled;
        if (optionBButton != null) optionBButton.interactable = optBEnabled;

        // 防卡關保底：若極端情況下 A / B 兩選項皆因資源不足無法點擊，顯示離開按鈕避免軟鎖
        if (!optAEnabled && !optBEnabled && eventContinueButton != null)
        {
            eventContinueButton.gameObject.SetActive(true);
            TMP_Text contTmp = eventContinueButton.GetComponentInChildren<TMP_Text>(true);
            if (contTmp != null) contTmp.text = "轉身離去";
        }
    }

    private void SetEventButtonsInteractable(bool interactable)
    {
        if (optionAButton != null) optionAButton.interactable = interactable;
        if (optionBButton != null) optionBButton.interactable = interactable;
    }

    private static int CountAllUnenchanted(IReadOnlyList<Card> deck)
    {
        int count = 0;
        for (int i = 0; i < deck.Count; i++)
        {
            if (deck[i] != null && deck[i].enchantment == CardEnchantment.None) count++;
        }
        return count;
    }

    #endregion

    private void ApplyAltarContract(GameManager gm)
    {
        switch (currentAltarCurse)
        {
            case AltarCurse.ForbidHighCardWin:
                gm.forbidHighCardWin = true;
                break;

            case AltarCurse.ReduceMaxHpByTwo:
                gm.SetMaxPlayerHP(Mathf.Max(altarMinMaxHp, gm.MaxPlayerHP - altarMaxHpPenalty));
                break;

            case AltarCurse.ForbidSpecificItem:
                gm.hasForbiddenItemType = true;
                gm.forbiddenItemType = altarForbiddenItem;
                break;
        }

        switch (currentAltarBlessing)
        {
            case AltarBlessing.RefillItemsOnBattleStart:
                gm.refillItemsOnBattleStart = true;
                break;

            case AltarBlessing.BlockBossAbility:
                gm.blockBossAbilityCount += 1;
                break;
        }

        gm.RefreshTopBar();
    }

    private static string GetAltarCurseDescription(AltarCurse curse, ItemType forbiddenItem)
    {
        return curse switch
        {
            AltarCurse.ForbidHighCardWin => "無法靠「高牌」或「一對」獲勝（須兩對以上，否則仍算落敗）",
            AltarCurse.ReduceMaxHpByTwo => "最大生命上限 -2（最低為 2）",
            AltarCurse.ForbidSpecificItem => $"本局剩餘時間無法再使用【{ItemData.GetName(forbiddenItem)}】",
            _ => string.Empty
        };
    }

    private static string GetAltarBlessingDescription(AltarBlessing blessing)
    {
        return blessing switch
        {
            AltarBlessing.RefillItemsOnBattleStart => "每場 Boss 戰開局時隨機獲得 1 件通用道具（背包有空位時）",
            AltarBlessing.BlockBossAbility => "每場戰鬥自動阻擋 1 次 Boss「墨」的能力（優先阻擋偽相＞追視＞墨蝕）",
            _ => string.Empty
        };
    }

    #endregion

    private void LeaveCurrentLocation()
    {
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.NotifyLocationCompleted();
        }
    }

    private int GetSlotCount()
    {
        int count = 3;
        if (slotNameTexts != null) count = Mathf.Min(count, slotNameTexts.Length);
        if (slotDescTexts != null) count = Mathf.Min(count, slotDescTexts.Length);
        if (slotPriceTexts != null) count = Mathf.Min(count, slotPriceTexts.Length);
        if (slotButtons != null) count = Mathf.Min(count, slotButtons.Length);
        return count;
    }

    private void SetSlotEmpty(int index, string emptyLabel)
    {
        if (slotNameTexts != null && index < slotNameTexts.Length && slotNameTexts[index] != null)
            slotNameTexts[index].text = emptyLabel;

        if (slotDescTexts != null && index < slotDescTexts.Length && slotDescTexts[index] != null)
            slotDescTexts[index].text = string.Empty;

        if (slotPriceTexts != null && index < slotPriceTexts.Length && slotPriceTexts[index] != null)
            slotPriceTexts[index].text = "—";

        if (slotButtons != null && index < slotButtons.Length && slotButtons[index] != null)
            slotButtons[index].interactable = false;

        if (slotButtonLabels != null && index < slotButtonLabels.Length && slotButtonLabels[index] != null)
            slotButtonLabels[index].text = "—";
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Editor F12 測試面板專用：直接開啟指定編號（1～8）的未知事件，供肉眼輪播驗收排版與選項。
    /// </summary>
    public void DebugOpenUnknownEventById(int eventId)
    {
        GameManager gm = GetGameManager();
        if (gm == null) return;

        currentLocation = LocationType.UnknownEvent;
        currentEventId = Mathf.Clamp(eventId, 1, TotalUnknownEvents);
        unknownEventResolved = false;

        ResetEventPanelSubStates();
        if (optionRerollButton != null) optionRerollButton.gameObject.SetActive(false);

        GetUIManager()?.ShowEvent();
        RefreshUnknownEventUI(gm);
    }
#endif
}
