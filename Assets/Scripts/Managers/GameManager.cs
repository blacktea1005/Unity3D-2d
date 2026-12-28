using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    private enum ItemTargetMode
    {
        None,
        SleeveCard_SelectPlayerCard,
        CardShifterClip_SelectPlayerCard,
        CardShifterClip_SelectCommunityCard,
        RubbingPaper_SelectSourceCard,
        RubbingPaper_SelectTargetCommunity,
        Scissors_SelectCommunityCard,
        InkCloth_SelectInkedCard,
        InkCloth_SelectTargetCard,
        InkCloth_AdjustRank,
        LoadedDie_SelectTargetCard,
        LoadedDie_AdjustRank,
        WaxSeal_SelectCommunityCard,
        BloodChalk_SelectTargetCard,
        PhantomHand_SelectBossCard,
        PhantomHand_SelectPlayerCard,
        JokerWildcard_SelectPlayerCard
    }

    private enum TieBonusType
    {
        None,
        Heal2OrGold4,
        RandomItem,
        UpgradeItemOrGold4
    }

    private class CommunitySlot
    {
        public Card Card;
        public bool IsInked;
        public bool IsLocked;
        public bool IsSealed;
        public bool IsTemporaryCopy;
        public bool IsRemoved;
    }

    [Header("Core References")]
    [SerializeField] private UIManager uiManager;

    [Header("Presentation Layer (Step 19)")]
    [SerializeField] private MonoBehaviour battlePresenterSource;
    private IBattlePresenter BattlePresenter => battlePresenterSource as IBattlePresenter;

    [Header("Battle Card UIs (2D Mode)")]
    [SerializeField] private CardUI[] bossCardUIs = new CardUI[2];
    [SerializeField] private CardUI[] communityCardUIs = new CardUI[5];
    [SerializeField] private CardUI[] playerCardUIs = new CardUI[2];

    [Header("3D Table Mode (Optional - Scheme A)")]
    [SerializeField] private bool use3DCards = false;
    [SerializeField] private Card3D[] bossCard3Ds = new Card3D[2];
    [SerializeField] private Card3D[] communityCard3Ds = new Card3D[5];
    [SerializeField] private Card3D[] playerCard3Ds = new Card3D[2];
    [SerializeField] private Table3DController table3DController;

    [Header("Battle Action Controls")]
    [SerializeField] private Button showdownButton;
    [SerializeField] private Button raiseButton;
    [SerializeField] private Button foldButton;
    [SerializeField] private Button[] itemSlotButtons = new Button[4];
    [SerializeField] private TMP_Text[] itemSlotTexts = new TMP_Text[4];

    [Header("Tie Decision Panel (4 Buttons)")]
    [SerializeField] private GameObject tieDecisionPanel;
    [SerializeField] private TMP_Text tieDecisionTitleText;
    [SerializeField] private Button tieRaiseHealButton;
    [SerializeField] private Button tieRaiseItemButton;
    [SerializeField] private Button tieRaiseUpgradeButton;
    [SerializeField] private Button tieDeclineButton;

    [Header("Item Overflow Panel (4/4 Full)")]
    [SerializeField] private GameObject itemOverflowPanel;
    [SerializeField] private TMP_Text overflowNewItemText;
    [SerializeField] private Button overflowAbandonButton;
    [SerializeField] private Button[] overflowReplaceButtons = new Button[4];
    [SerializeField] private TMP_Text[] overflowReplaceTexts = new TMP_Text[4];

    [Header("Ink Cloth (+1 / -1) & Cancel Controls")]
    [SerializeField] private GameObject inkClothAdjustPanel;
    [SerializeField] private Button rankPlusButton;
    [SerializeField] private Button rankMinusButton;
    [SerializeField] private Button cancelItemButton;
    [SerializeField] private TMP_Text inkClothHintText;

    [Header("Area 1: 染墨前廳 Enemy Profiles")]
    [SerializeField] private EnemyProfile mobInkedApprentice = EnemyProfile.CreateInkedApprentice();
    [SerializeField] private EnemyProfile eliteInkEyeOverseer = EnemyProfile.CreateInkEyeOverseer();
    [SerializeField] private EnemyProfile bossInkEncounter1 = EnemyProfile.CreateInkBossEncounter(1);
    [SerializeField] private EnemyProfile bossInkEncounter2 = EnemyProfile.CreateInkBossEncounter(2);
    [SerializeField] private EnemyProfile bossInkEncounter3 = EnemyProfile.CreateInkBossEncounter(3);

    [Header("Rules & Timing")]
    [SerializeField] private int defaultMaxPlayerHP = 10;
    [SerializeField] private int bossMaxHP = 6;
    [SerializeField] private int[] bossMaxHPByEncounter = { 6, 8, 10 };
    [SerializeField] private int baseDamage = 2;
    [SerializeField] private int raisedDamage = 4;
    [SerializeField] private int foldDamage = 1;
    [SerializeField] private int bigHandBonusDamage = 1;
    [SerializeField] private int superHandDamageMultiplier = 2;
    [SerializeField] private int tieHealReward = 2;
    [SerializeField] private int fallbackGoldReward = 4;
    [SerializeField] private float bossRaiseChanceMin = 0.35f;
    [SerializeField] private float bossRaiseChanceMax = 0.50f;
    [SerializeField] private int maxInventorySize = 4;
    [SerializeField] private int startingRandomItemCount = 2;
    [SerializeField] private bool distinctStartingItems = true;
    [SerializeField] private int bossClearGoldReward = 8;
    [SerializeField] private float abilityResolveDelay = 1.1f;
    [SerializeField] private float showdownResultDelay = 2.2f;
    [SerializeField] private bool revealAllCardsOnFold = true;

    // 玩家局內狀態（含 36 張永久專屬手牌庫與鐵匠累計次數）
    public const int MinMasterDeckSize = 10;
    private int playerHP = 10;
    private int maxPlayerHP = 10;
    private int gold = 0;
    private readonly List<ItemInstance> inventory = new List<ItemInstance>();
    private readonly List<Card> masterPlayerDeck = new List<Card>(36);
    private int inkEncounterCount = 1; // 1 ~ 3（三次相遇）
    private bool hasDroppedInkCloth = false;
    private int blacksmithUpgradeCount = 0;
    private int blacksmithRemoveCount = 0;
    private int blacksmithEnchantCount = 0;

    // 祭壇詛咒／祝福狀態旗標（供祭壇系統直接串接）
    public bool forbidHighCardWin = false;
    public bool hasForbiddenItemType = false;
    public ItemType forbiddenItemType = ItemType.DealersBell;
    public int blockBossAbilityCount = 0;
    public bool refillItemsOnBattleStart = false;

    // 未知事件跨戰狀態旗標（開新局歸零）
    public bool hasDebtCollectorCurse = false;      // 【債主追殺】：敵方勝出時基礎傷害 +1 HP
    public bool hasSpiritSightBlessing = false;     // 【靈視】：每戰第 1 手發牌後自動偷看 1 張敵方手牌
    public bool hasHallucinationCurse = false;      // 【致幻】：每戰第 1 手隨機讓玩家 1 張手牌沾墨
    public int nextBattleTempBlankCards = 0;        // 下場戰鬥手牌庫暫時混入 N 張碎鏡廢牌
    public int nextBattleEnemyBonusHP = 0;          // 下場戰鬥敵方最大與當前 HP +N

    // 區域進度與當前對手狀態
    public const string Area1Name = "染墨前廳";
    private EnemyProfile currentEnemy;
    private int currentStepIndex = 1;
    private int totalStepsInArea = 10;
    private bool tookDamageThisBattle;
    private bool tookBattleDamageThisRun;
    private int itemsUsedThisBattle;
    private int consecutiveShowdownWinsThisBattle;
    private bool foldedThisBattle;
    private bool brokeMaxDamageRecordThisRun;
    private int activeBattleTempBlankCards;
    private readonly bool[] playerHandInked = new bool[2];

    // 戰鬥暫存狀態（不對稱雙牌堆：玩家專屬手牌堆 vs 莊家系統牌堆）
    private Deck currentHandPlayerDeck;
    private Deck dealerDeck;
    private readonly List<Card> bossHand = new List<Card>(2);
    private readonly List<Card> playerHand = new List<Card>(2);
    private readonly CommunitySlot[] communitySlots = new CommunitySlot[5];

    private int bossHP;
    private int remainingBossAbilityBlocks;
    private bool isPlayerTurn;
    private bool isResolvingShowdown;
    private bool isPresenting;
    private Coroutine battleRoutine;
    private Coroutine itemPresentationRoutine;

    // 側邊固定情報面板目前懸停目標
    private InspectTargetKind hoveredInspectKind = InspectTargetKind.None;
    private int hoveredInspectIndex = -1;

    // 方案 B：局內記憶體暫停／恢復狀態
    public bool HasActiveRun { get; private set; }
    public bool HasPausedRun { get; private set; }
    private readonly List<GameObject> pausedVisiblePanels = new List<GameObject>(6);
    public static event Action<string> OnCornerFeedbackRequested;

    public bool IsPresenting => isPresenting;

    // 本手博弈賭注、平手決策與背包溢出狀態
    private int currentStake;
    private bool isRaisedThisHand;
    private bool playerRaisedThisHand;
    private TieBonusType pendingNextHandTieBonus = TieBonusType.None;
    private TieBonusType activeTieBonusThisHand = TieBonusType.None;
    private bool isWaitingForTieDecision;
    private bool isWaitingForOverflowChoice;
    private ItemInstance pendingOverflowItem;
    private string currentBossTellText = string.Empty;

    // 本手道具增益狀態（每手開局重設）
    private bool mirrorUpgradedRaiseBonusActive;
    private bool waxSealUpgradedActive;
    private int soulPactBonusDamageThisHand;
    private bool blockPreShowdownEnemyAbilityThisHand;
    private bool hasWildcardThisHand;
    private bool jokerUpgradedHealActive;

    // 道具目標選取狀態
    private ItemTargetMode targetMode = ItemTargetMode.None;
    private int pendingItemSlotIndex = -1;
    private ItemInstance pendingItemInstance;
    private int selectedPlayerIdx = -1;
    private int selectedSourceCommunityIdx = -1;
    private int phantomSelectedBossIdx = -1;
    private int waxSealRemainingCount = 0;
    private bool waxSealConsumed = false;
    private readonly List<(bool isPlayer, int idx)> bloodChalkTargets = new List<(bool, int)>(2);
    private bool inkClothTargetIsPlayerCard;
    private int inkClothTargetIndex = -1;
    private int inkClothRemainingSteps;
    private bool inkClothConsumed;

    // 供地圖與五種地點（商店、祭壇、鐵匠、綠洲、未知事件）串接的事件
    public event Action OnRunStartedEvent;
    public event Action<int> OnBossDefeatedEvent;
    public event Action OnStepCompletedEvent;

    // 供 3D 命火蠟燭、Boss 暗影追視與桌前道具擺件無侵入訂閱（2D 版無訂閱者時完全為空操作，不影響 2D）
    public event Action<int, int, bool> OnPlayerHealthChanged;
    public event Action<int, int, bool> OnEnemyHealthChanged;
    public event Action<bool> OnHandRaisedStateChanged;
    public event Action<EnemyProfile, int> OnBattleEnemyEntered;
    public event Action<ICardView> OnTrackingGazeLockedChanged;
    public event Action<IReadOnlyList<ItemInstance>> OnInventoryChanged;
    public event Action<InspectTargetKind, int> OnInspectHoverChanged;
    public event Action<int> OnItemSlotConsumed;
    public event Action OnInkClothGranted;

    public int PlayerHP => playerHP;
    public int MaxPlayerHP => maxPlayerHP;
    public int Gold => gold;
    public int InkEncounterCount => inkEncounterCount;
    public EnemyProfile CurrentEnemy => currentEnemy;
    public int CurrentStepIndex => currentStepIndex;
    public int TotalStepsInArea => totalStepsInArea;
    public int MaxInventorySize => maxInventorySize;
    public IReadOnlyList<ItemInstance> Inventory => inventory;
    public IReadOnlyList<Card> MasterPlayerDeck => masterPlayerDeck;
    public int BlacksmithUpgradeCount => blacksmithUpgradeCount;
    public int BlacksmithRemoveCount => blacksmithRemoveCount;
    public int BlacksmithEnchantCount => blacksmithEnchantCount;
    public bool IsInventoryFull => inventory.Count >= maxInventorySize;
    public UIManager UIManager => uiManager;
    public Table3DController Table3DController => table3DController;
    public bool IsUsing3DCards => use3DCards && HasValid3DCardRefs();

    private const int TotalEncounters = 3;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        currentHandPlayerDeck = new Deck();
        dealerDeck = new Deck();
        InitializeMasterPlayerDeck();

        for (int i = 0; i < communitySlots.Length; i++)
        {
            communitySlots[i] = new CommunitySlot();
        }

        BindUIEvents();
    }

    private void Start()
    {
        SetInkClothControlsVisible(false);
        SetTieDecisionPanelVisible(false);
        SetItemOverflowPanelVisible(false);
        RefreshTopBar();
        RefreshItemBarUI();

        if (uiManager != null)
        {
            uiManager.ShowStartMenu();
        }
    }

    private void OnDestroy()
    {
        UnbindUIEvents();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void BindUIEvents()
    {
        if (showdownButton != null)
        {
            showdownButton.onClick.AddListener(OnShowdownButtonClicked);
        }

        if (raiseButton != null)
        {
            raiseButton.onClick.AddListener(OnRaiseButtonClicked);
        }

        if (foldButton != null)
        {
            foldButton.onClick.AddListener(OnFoldButtonClicked);
        }

        if (tieRaiseHealButton != null)
        {
            tieRaiseHealButton.onClick.AddListener(() => OnTieDecisionChosen(TieBonusType.Heal2OrGold4));
        }

        if (tieRaiseItemButton != null)
        {
            tieRaiseItemButton.onClick.AddListener(() => OnTieDecisionChosen(TieBonusType.RandomItem));
        }

        if (tieRaiseUpgradeButton != null)
        {
            tieRaiseUpgradeButton.onClick.AddListener(() => OnTieDecisionChosen(TieBonusType.UpgradeItemOrGold4));
        }

        if (tieDeclineButton != null)
        {
            tieDeclineButton.onClick.AddListener(() => OnTieDecisionChosen(TieBonusType.None));
        }

        if (overflowAbandonButton != null)
        {
            overflowAbandonButton.onClick.AddListener(OnOverflowAbandonClicked);
        }

        if (overflowReplaceButtons != null)
        {
            for (int i = 0; i < overflowReplaceButtons.Length; i++)
            {
                int slotIdx = i;
                if (overflowReplaceButtons[i] != null)
                {
                    overflowReplaceButtons[i].onClick.AddListener(() => OnOverflowReplaceClicked(slotIdx));
                }
            }
        }

        if (rankPlusButton != null)
        {
            rankPlusButton.onClick.AddListener(() => OnInkClothAdjustClicked(+1));
        }

        if (rankMinusButton != null)
        {
            rankMinusButton.onClick.AddListener(() => OnInkClothAdjustClicked(-1));
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.onClick.AddListener(CancelPendingItemAction);
        }

        if (itemSlotButtons != null)
        {
            for (int i = 0; i < itemSlotButtons.Length; i++)
            {
                int slotIdx = i;
                if (itemSlotButtons[i] != null)
                {
                    itemSlotButtons[i].onClick.AddListener(() => OnItemSlotClicked(slotIdx));
                }
            }
        }

        if (bossCardUIs != null)
        {
            for (int i = 0; i < bossCardUIs.Length; i++)
            {
                if (bossCardUIs[i] != null)
                {
                    bossCardUIs[i].OnCardClicked += OnBossCardClicked;
                }
            }
        }

        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                if (playerCardUIs[i] != null)
                {
                    playerCardUIs[i].OnCardClicked += OnPlayerCardClicked;
                }
            }
        }

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++)
            {
                if (communityCardUIs[i] != null)
                {
                    communityCardUIs[i].OnCardClicked += OnCommunityCardClicked;
                }
            }
        }

        if (bossCard3Ds != null)
        {
            for (int i = 0; i < bossCard3Ds.Length; i++)
            {
                if (bossCard3Ds[i] != null)
                {
                    bossCard3Ds[i].OnCardClicked += OnBossCardClicked;
                }
            }
        }

        if (playerCard3Ds != null)
        {
            for (int i = 0; i < playerCard3Ds.Length; i++)
            {
                if (playerCard3Ds[i] != null)
                {
                    playerCard3Ds[i].OnCardClicked += OnPlayerCardClicked;
                }
            }
        }

        if (communityCard3Ds != null)
        {
            for (int i = 0; i < communityCard3Ds.Length; i++)
            {
                if (communityCard3Ds[i] != null)
                {
                    communityCard3Ds[i].OnCardClicked += OnCommunityCardClicked;
                }
            }
        }
    }

    private void UnbindUIEvents()
    {
        if (showdownButton != null)
        {
            showdownButton.onClick.RemoveListener(OnShowdownButtonClicked);
        }

        if (raiseButton != null)
        {
            raiseButton.onClick.RemoveListener(OnRaiseButtonClicked);
        }

        if (foldButton != null)
        {
            foldButton.onClick.RemoveListener(OnFoldButtonClicked);
        }

        if (tieRaiseHealButton != null) tieRaiseHealButton.onClick.RemoveAllListeners();
        if (tieRaiseItemButton != null) tieRaiseItemButton.onClick.RemoveAllListeners();
        if (tieRaiseUpgradeButton != null) tieRaiseUpgradeButton.onClick.RemoveAllListeners();
        if (tieDeclineButton != null) tieDeclineButton.onClick.RemoveAllListeners();
        if (overflowAbandonButton != null) overflowAbandonButton.onClick.RemoveListener(OnOverflowAbandonClicked);

        if (overflowReplaceButtons != null)
        {
            for (int i = 0; i < overflowReplaceButtons.Length; i++)
            {
                if (overflowReplaceButtons[i] != null)
                {
                    overflowReplaceButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        if (rankPlusButton != null)
        {
            rankPlusButton.onClick.RemoveAllListeners();
        }

        if (rankMinusButton != null)
        {
            rankMinusButton.onClick.RemoveAllListeners();
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.onClick.RemoveListener(CancelPendingItemAction);
        }

        if (itemSlotButtons != null)
        {
            for (int i = 0; i < itemSlotButtons.Length; i++)
            {
                if (itemSlotButtons[i] != null)
                {
                    itemSlotButtons[i].onClick.RemoveAllListeners();
                }
            }
        }

        if (bossCardUIs != null)
        {
            for (int i = 0; i < bossCardUIs.Length; i++)
            {
                if (bossCardUIs[i] != null)
                {
                    bossCardUIs[i].OnCardClicked -= OnBossCardClicked;
                }
            }
        }

        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++)
            {
                if (playerCardUIs[i] != null)
                {
                    playerCardUIs[i].OnCardClicked -= OnPlayerCardClicked;
                }
            }
        }

        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++)
            {
                if (communityCardUIs[i] != null)
                {
                    communityCardUIs[i].OnCardClicked -= OnCommunityCardClicked;
                }
            }
        }

        if (bossCard3Ds != null)
        {
            for (int i = 0; i < bossCard3Ds.Length; i++)
            {
                if (bossCard3Ds[i] != null)
                {
                    bossCard3Ds[i].OnCardClicked -= OnBossCardClicked;
                }
            }
        }

        if (playerCard3Ds != null)
        {
            for (int i = 0; i < playerCard3Ds.Length; i++)
            {
                if (playerCard3Ds[i] != null)
                {
                    playerCard3Ds[i].OnCardClicked -= OnPlayerCardClicked;
                }
            }
        }

        if (communityCard3Ds != null)
        {
            for (int i = 0; i < communityCard3Ds.Length; i++)
            {
                if (communityCard3Ds[i] != null)
                {
                    communityCard3Ds[i].OnCardClicked -= OnCommunityCardClicked;
                }
            }
        }
    }

    #region Card View Abstraction (2D / 3D)

    private bool HasValid3DCardRefs()
    {
        return bossCard3Ds != null && bossCard3Ds.Length >= 2 && bossCard3Ds[0] != null &&
               communityCard3Ds != null && communityCard3Ds.Length >= 5 && communityCard3Ds[0] != null &&
               playerCard3Ds != null && playerCard3Ds.Length >= 2 && playerCard3Ds[0] != null;
    }

    private int GetBossCardViewCount() => IsUsing3DCards ? bossCard3Ds.Length : (bossCardUIs != null ? bossCardUIs.Length : 0);
    private int GetCommunityCardViewCount() => IsUsing3DCards ? communityCard3Ds.Length : (communityCardUIs != null ? communityCardUIs.Length : 0);
    private int GetPlayerCardViewCount() => IsUsing3DCards ? playerCard3Ds.Length : (playerCardUIs != null ? playerCardUIs.Length : 0);

    private ICardView GetBossCardView(int index)
    {
        if (IsUsing3DCards)
            return (bossCard3Ds != null && index >= 0 && index < bossCard3Ds.Length) ? bossCard3Ds[index] : null;
        return (bossCardUIs != null && index >= 0 && index < bossCardUIs.Length) ? bossCardUIs[index] : null;
    }

    private ICardView GetCommunityCardView(int index)
    {
        if (IsUsing3DCards)
            return (communityCard3Ds != null && index >= 0 && index < communityCard3Ds.Length) ? communityCard3Ds[index] : null;
        return (communityCardUIs != null && index >= 0 && index < communityCardUIs.Length) ? communityCardUIs[index] : null;
    }

    private ICardView GetPlayerCardView(int index)
    {
        if (IsUsing3DCards)
            return (playerCard3Ds != null && index >= 0 && index < playerCard3Ds.Length) ? playerCard3Ds[index] : null;
        return (playerCardUIs != null && index >= 0 && index < playerCardUIs.Length) ? playerCardUIs[index] : null;
    }

    private int IndexOfActiveBossCard(ICardView card)
    {
        int count = GetBossCardViewCount();
        for (int i = 0; i < count; i++)
        {
            if (ReferenceEquals(GetBossCardView(i), card))
                return i;
        }
        return -1;
    }

    private int IndexOfActivePlayerCard(ICardView card)
    {
        int count = GetPlayerCardViewCount();
        for (int i = 0; i < count; i++)
        {
            if (ReferenceEquals(GetPlayerCardView(i), card))
                return i;
        }
        return -1;
    }

    private int IndexOfActiveCommunityCard(ICardView card)
    {
        int count = GetCommunityCardViewCount();
        for (int i = 0; i < count; i++)
        {
            if (ReferenceEquals(GetCommunityCardView(i), card))
                return i;
        }
        return -1;
    }

    #endregion

    #region Public Run / Economy / Altar APIs

    /// <summary>
    /// 開始新一輪遊戲（重設血量、金幣、道具、祭壇狀態與遭遇次數）。
    /// </summary>
    public void StartNewRun()
    {
        StopBattleRoutineIfRunning();
        ClearPausedRunState();
        HasActiveRun = true;

        maxPlayerHP = defaultMaxPlayerHP;
        playerHP = maxPlayerHP;
        gold = 0;
        inkEncounterCount = 1;
        hasDroppedInkCloth = false;
        blacksmithUpgradeCount = 0;
        blacksmithRemoveCount = 0;
        blacksmithEnchantCount = 0;
        InitializeMasterPlayerDeck();

        // 重設祭壇詛咒與祝福
        forbidHighCardWin = false;
        hasForbiddenItemType = false;
        blockBossAbilityCount = 0;
        refillItemsOnBattleStart = false;

        // 重設未知事件跨戰狀態與區域進度
        hasDebtCollectorCurse = false;
        hasSpiritSightBlessing = false;
        hasHallucinationCurse = false;
        nextBattleTempBlankCards = 0;
        nextBattleEnemyBonusHP = 0;
        activeBattleTempBlankCards = 0;
        tookBattleDamageThisRun = false;
        brokeMaxDamageRecordThisRun = false;
        currentStepIndex = 1;
        totalStepsInArea = 10;
        EnsureDefaultEnemyProfiles();

        // 寫入生涯戰績：總場次 +1（起點步數待玩家於地圖實際踏入第 1 步後記錄，避免尚未開戰就誤記進度）
        CareerStats.RecordRunStart();

        // 開局配發 1 件 T1 + 1 件 T2 通用道具（不重複）
        inventory.Clear();
        AddRandomStartingItems();

        ResetItemTargetState();
        RefreshTopBar();
        RefreshItemBarUI();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        OnHandRaisedStateChanged?.Invoke(false);

        if (OnRunStartedEvent != null)
        {
            OnRunStartedEvent.Invoke();
        }
        else
        {
            StartInkBattle(1);
        }
    }

    private void InitializeMasterPlayerDeck()
    {
        masterPlayerDeck.Clear();
        foreach (Suit suit in Enum.GetValues(typeof(Suit)))
        {
            for (int r = (int)Deck.MinShortDeckRank; r <= (int)Rank.Ace; r++)
            {
                masterPlayerDeck.Add(new Card(suit, (Rank)r));
            }
        }
    }

    public int TryRemoveCardsFromMasterDeck(IReadOnlyList<int> indices, bool countAsBlacksmith = true)
    {
        if (indices == null || indices.Count == 0 || masterPlayerDeck.Count <= MinMasterDeckSize)
        {
            return 0;
        }

        List<int> sortedDesc = indices
            .Distinct()
            .Where(i => i >= 0 && i < masterPlayerDeck.Count)
            .OrderByDescending(i => i)
            .ToList();

        int maxRemovable = masterPlayerDeck.Count - MinMasterDeckSize;
        int removed = 0;
        for (int i = 0; i < sortedDesc.Count && removed < maxRemovable; i++)
        {
            masterPlayerDeck.RemoveAt(sortedDesc[i]);
            removed++;
        }

        if (removed > 0 && countAsBlacksmith)
        {
            blacksmithRemoveCount++;
        }

        return removed;
    }

    public int TryEnchantRankInMasterDeck(Rank targetRank, CardEnchantment enchantment)
    {
        if (enchantment == CardEnchantment.None)
        {
            return 0;
        }

        int enchantedCount = 0;
        for (int i = 0; i < masterPlayerDeck.Count; i++)
        {
            if (masterPlayerDeck[i].Rank == targetRank && masterPlayerDeck[i].enchantment == CardEnchantment.None)
            {
                masterPlayerDeck[i].enchantment = enchantment;
                enchantedCount++;
            }
        }

        if (enchantedCount > 0)
        {
            blacksmithEnchantCount++;
            CheckStampCollectorAchievement();
        }

        return enchantedCount;
    }

    public void CheckStampCollectorAchievement()
    {
        int stampedCount = 0;
        for (int i = 0; i < masterPlayerDeck.Count; i++)
        {
            if (masterPlayerDeck[i] != null && masterPlayerDeck[i].enchantment != CardEnchantment.None)
            {
                stampedCount++;
            }
        }

        if (stampedCount >= 8)
        {
            AchievementManager.Unlock("stamp_collector");
        }
    }

    public void IncrementBlacksmithUpgradeCount()
    {
        blacksmithUpgradeCount++;
    }

    public void AddCleanCardToMasterDeck(Card source)
    {
        if (source == null || source.isWildcard || source.isCurseBlank)
        {
            return;
        }

        masterPlayerDeck.Add(new Card(source.Suit, source.Rank, CardEnchantment.None));
    }

    public int RemoveRandomCardsFromMasterDeck(int maxCount, out List<string> removedNames)
    {
        removedNames = new List<string>();
        int removable = Mathf.Min(maxCount, masterPlayerDeck.Count - MinMasterDeckSize);
        for (int i = 0; i < removable; i++)
        {
            int pickIdx = UnityEngine.Random.Range(0, masterPlayerDeck.Count);
            removedNames.Add(masterPlayerDeck[pickIdx].ToString());
            masterPlayerDeck.RemoveAt(pickIdx);
        }
        return removedNames.Count;
    }

    public int EnchantMasterDeckCardsAtIndices(IReadOnlyList<int> indices, CardEnchantment enchantment, out List<string> cardNames)
    {
        cardNames = new List<string>();
        if (indices == null || enchantment == CardEnchantment.None) return 0;

        foreach (int idx in indices.Distinct())
        {
            if (idx >= 0 && idx < masterPlayerDeck.Count && masterPlayerDeck[idx].enchantment == CardEnchantment.None)
            {
                masterPlayerDeck[idx].enchantment = enchantment;
                cardNames.Add(masterPlayerDeck[idx].ToString());
            }
        }
        if (cardNames.Count > 0) CheckStampCollectorAchievement();
        return cardNames.Count;
    }

    public int EnchantRandomUnenchantedCards(int maxCount, CardEnchantment enchantment, out List<string> cardNames)
    {
        cardNames = new List<string>();
        if (enchantment == CardEnchantment.None || maxCount <= 0) return 0;

        List<int> candidates = new List<int>();
        for (int i = 0; i < masterPlayerDeck.Count; i++)
        {
            if (masterPlayerDeck[i].enchantment == CardEnchantment.None)
            {
                candidates.Add(i);
            }
        }

        ShuffleList(candidates);
        int count = Mathf.Min(maxCount, candidates.Count);
        for (int i = 0; i < count; i++)
        {
            int idx = candidates[i];
            masterPlayerDeck[idx].enchantment = enchantment;
            cardNames.Add(masterPlayerDeck[idx].ToString());
        }
        if (count > 0) CheckStampCollectorAchievement();
        return count;
    }

    public bool DuplicateMasterDeckCard(int index, out Card cloned)
    {
        cloned = null;
        if (index < 0 || index >= masterPlayerDeck.Count) return false;

        cloned = masterPlayerDeck[index].Clone();
        cloned.isWildcard = false;
        cloned.isSealed = false;
        masterPlayerDeck.Add(cloned);
        if (cloned.enchantment != CardEnchantment.None) CheckStampCollectorAchievement();
        return true;
    }

    public Card PeekRandomCardFromMasterDeck()
    {
        if (masterPlayerDeck.Count == 0) return new Card(Suit.Spades, Rank.Six);
        return masterPlayerDeck[UnityEngine.Random.Range(0, masterPlayerDeck.Count)].Clone();
    }

    public bool TryUpgradeRandomInventoryItem(out string upgradedDisplayName)
    {
        upgradedDisplayName = string.Empty;
        List<int> candidates = new List<int>();
        for (int i = 0; i < inventory.Count; i++)
        {
            if (!inventory[i].IsUpgraded) candidates.Add(i);
        }

        if (candidates.Count == 0) return false;
        int picked = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        inventory[picked].IsUpgraded = true;
        upgradedDisplayName = inventory[picked].GetDisplayName();
        RefreshItemBarUI();
        return true;
    }

    public void GrantItemWithOverflowAsync(ItemInstance newItem, Action onComplete)
    {
        StartCoroutine(GrantItemWithOverflowWrapper(newItem, onComplete));
    }

    private IEnumerator GrantItemWithOverflowWrapper(ItemInstance newItem, Action onComplete)
    {
        yield return StartCoroutine(GrantItemWithOverflowCheckCoroutine(newItem));
        onComplete?.Invoke();
    }

    public void SetMapProgress(int stepIndex, int totalSteps, bool recordCareerStep = true)
    {
        currentStepIndex = Mathf.Max(1, stepIndex);
        totalStepsInArea = Mathf.Max(1, totalSteps);
        if (recordCareerStep)
        {
            CareerStats.RecordStepReached(currentStepIndex);
        }
        RefreshTopBar();
    }

    public void NotifyLocationCompleted()
    {
        if (OnStepCompletedEvent != null)
        {
            OnStepCompletedEvent.Invoke();
        }
        else
        {
            ProceedToNextBossEncounter();
        }
    }

    private void EnsureDefaultEnemyProfiles()
    {
        if (mobInkedApprentice == null || string.IsNullOrEmpty(mobInkedApprentice.displayName))
            mobInkedApprentice = EnemyProfile.CreateInkedApprentice();
        if (eliteInkEyeOverseer == null || string.IsNullOrEmpty(eliteInkEyeOverseer.displayName))
            eliteInkEyeOverseer = EnemyProfile.CreateInkEyeOverseer();
        if (bossInkEncounter1 == null || string.IsNullOrEmpty(bossInkEncounter1.displayName))
            bossInkEncounter1 = EnemyProfile.CreateInkBossEncounter(1);
        if (bossInkEncounter2 == null || string.IsNullOrEmpty(bossInkEncounter2.displayName))
            bossInkEncounter2 = EnemyProfile.CreateInkBossEncounter(2);
        if (bossInkEncounter3 == null || string.IsNullOrEmpty(bossInkEncounter3.displayName))
            bossInkEncounter3 = EnemyProfile.CreateInkBossEncounter(3);

        // 清除舊版場景序列化殘留的「（第 X 次相遇）」括號字樣，保留純粹角色名稱
        SanitizeBossDisplayName(bossInkEncounter1);
        SanitizeBossDisplayName(bossInkEncounter2);
        SanitizeBossDisplayName(bossInkEncounter3);

        // 若場景原本已序列化舊版 Boss Profile，補齊定稿過場台詞與副標（不覆蓋已指定的立繪）
        EnemyProfile.PopulateDefaultBossIntroIfEmpty(bossInkEncounter1, 1);
        EnemyProfile.PopulateDefaultBossIntroIfEmpty(bossInkEncounter2, 2);
        EnemyProfile.PopulateDefaultBossIntroIfEmpty(bossInkEncounter3, 3);
    }

    private static void SanitizeBossDisplayName(EnemyProfile profile)
    {
        if (profile == null || string.IsNullOrEmpty(profile.displayName)) return;
        if (profile.displayName.Contains("相遇") || profile.displayName.Contains("遭遇"))
        {
            profile.displayName = "墨";
        }
    }

    public EnemyProfile GetEnemyProfile(EnemyCategory category, int bossEncounter = 1)
    {
        EnsureDefaultEnemyProfiles();
        return category switch
        {
            EnemyCategory.Mob => mobInkedApprentice,
            EnemyCategory.Elite => eliteInkEyeOverseer,
            _ => bossEncounter switch
            {
                1 => bossInkEncounter1,
                2 => bossInkEncounter2,
                _ => bossInkEncounter3
            }
        };
    }

    private void AddRandomStartingItems()
    {
        if (startingRandomItemCount <= 0 || maxInventorySize <= 0)
        {
            return;
        }

        HashSet<ItemType> picked = new HashSet<ItemType>();
        ItemType t1 = ItemData.GetRandomItemByTier(ItemTier.T1_Common, picked);
        picked.Add(t1);
        inventory.Add(new ItemInstance(t1));

        if (startingRandomItemCount >= 2 && inventory.Count < maxInventorySize)
        {
            ItemType t2 = ItemData.GetRandomItemByTier(ItemTier.T2_Rare, picked);
            picked.Add(t2);
            inventory.Add(new ItemInstance(t2));
        }

        while (inventory.Count < Mathf.Min(startingRandomItemCount, maxInventorySize))
        {
            ItemType extra = ItemData.GetRandomItemByTier(ItemTier.T1_Common, distinctStartingItems ? picked : null);
            picked.Add(extra);
            inventory.Add(new ItemInstance(extra));
        }
    }

    private int GetBossMaxHPForEncounter(int encounter)
    {
        if (bossMaxHPByEncounter != null && bossMaxHPByEncounter.Length > 0)
        {
            int idx = Mathf.Clamp(encounter - 1, 0, bossMaxHPByEncounter.Length - 1);
            if (bossMaxHPByEncounter[idx] > 0)
            {
                return bossMaxHPByEncounter[idx];
            }
        }

        return Mathf.Max(1, bossMaxHP);
    }

    /// <summary>
    /// 開始與 Boss「墨」的第 encounterNumber 次相遇戰鬥（1～3）。
    /// </summary>
    public void StartInkBattle(int encounterNumber)
    {
        inkEncounterCount = Mathf.Clamp(encounterNumber, 1, TotalEncounters);
        EnemyProfile bossProfile = GetEnemyProfile(EnemyCategory.Boss, inkEncounterCount);
        StartBattle(bossProfile, currentStepIndex, totalStepsInArea);
    }

    /// <summary>
    /// 通用開戰入口（支援第一區域普通賭徒 Mob、菁英 Elite、Boss「墨」1/2/3 戰）。
    /// </summary>
    public void StartBattle(EnemyProfile profile, int stepNumber, int totalSteps)
    {
        StopBattleRoutineIfRunning();
        EnsureDefaultEnemyProfiles();

        currentEnemy = profile ?? bossInkEncounter1;
        currentStepIndex = Mathf.Max(1, stepNumber);
        totalStepsInArea = Mathf.Max(1, totalSteps);
        if (currentEnemy.category == EnemyCategory.Boss)
        {
            if (currentEnemy == bossInkEncounter1) inkEncounterCount = 1;
            else if (currentEnemy == bossInkEncounter2) inkEncounterCount = 2;
            else if (currentEnemy == bossInkEncounter3) inkEncounterCount = 3;
        }

        // 清空上一場殘留彈窗與平手加倍狀態
        pendingNextHandTieBonus = TieBonusType.None;
        activeTieBonusThisHand = TieBonusType.None;
        isWaitingForTieDecision = false;
        isWaitingForOverflowChoice = false;
        SetTieDecisionPanelVisible(false);
        SetItemOverflowPanelVisible(false);

        // 套用跨戰事件「下場敵方額外血量」與「下場暫時混入碎鏡廢牌」
        bossMaxHP = Mathf.Max(1, currentEnemy.maxHP + nextBattleEnemyBonusHP);
        nextBattleEnemyBonusHP = 0;
        bossHP = bossMaxHP;

        activeBattleTempBlankCards = nextBattleTempBlankCards;
        nextBattleTempBlankCards = 0;
        tookDamageThisBattle = false;
        itemsUsedThisBattle = 0;
        consecutiveShowdownWinsThisBattle = 0;
        foldedThisBattle = false;
        remainingBossAbilityBlocks = blockBossAbilityCount;

        table3DController?.SetRoomTheme(Table3DController.RoomTheme.Battle);

        // 祭壇祝福：開戰時若背包有空位，隨機獲得 1 件通用道具
        if (refillItemsOnBattleStart && inventory.Count < maxInventorySize)
        {
            inventory.Add(new ItemInstance(ItemData.GetRandomCommonItem()));
        }

        if (uiManager != null)
        {
            uiManager.ShowBattle();
            uiManager.UpdateBossInfo(currentEnemy.displayName, bossHP, bossMaxHP);
            uiManager.UpdateIntentDesc(BuildIntentAndAltarSummary());
        }

        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        OnEnemyHealthChanged?.Invoke(bossHP, bossMaxHP, false);
        OnHandRaisedStateChanged?.Invoke(false);
        OnBattleEnemyEntered?.Invoke(currentEnemy, inkEncounterCount);
        OnTrackingGazeLockedChanged?.Invoke(null);
        OnInventoryChanged?.Invoke(inventory);

        bool shouldPlayBossIntro = currentEnemy != null &&
                                   currentEnemy.category == EnemyCategory.Boss &&
                                   currentEnemy.HasIntroDialogue;
        StartNewHand(isFirstHandOfBattle: true, playBossIntro: shouldPlayBossIntro);
    }

    /// <summary>
    /// 供地點結束後呼叫，進入下一場戰鬥（或由地圖接手）。
    /// </summary>
    public void ProceedToNextBossEncounter()
    {
        int nextEncounter = Mathf.Min(inkEncounterCount + 1, TotalEncounters);
        StartInkBattle(nextEncounter);
    }

    public void ModifyPlayerHP(int delta)
    {
        if (delta < 0)
        {
            tookDamageThisBattle = true;
            AudioManager.Instance?.PlayCandleOut();
        }

        playerHP = Mathf.Clamp(playerHP + delta, 0, maxPlayerHP);
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);

        if (!isResolvingShowdown && playerHP <= 0)
        {
            StopBattleRoutineIfRunning();
            MarkRunEnded();
            uiManager?.ShowResult(false, BuildDefeatDetailText());
        }
    }

    public string BuildDefeatDetailText(string overrideLocationName = null)
    {
        string foe = !string.IsNullOrEmpty(overrideLocationName)
            ? overrideLocationName
            : (currentEnemy != null ? currentEnemy.displayName : "未知敵人");
        return $"倒在{Area1Name} 第 {currentStepIndex} / {totalStepsInArea} 步（{foe}）{BuildCareerRecordNote()}";
    }

    private string BuildCareerRecordNote()
    {
        if (!brokeMaxDamageRecordThisRun)
        {
            return string.Empty;
        }

        return $"\n<color=#FFD54F>★ 刷新歷史單手最高傷害紀錄：{CareerStats.MaxSingleHandDamage} HP！</color>";
    }

    public void SetMaxPlayerHP(int newMaxHP)
    {
        maxPlayerHP = Mathf.Max(1, newMaxHP);
        playerHP = Mathf.Clamp(playerHP, 0, maxPlayerHP);
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
    }

    public void ModifyGold(int delta)
    {
        gold = Mathf.Max(0, gold + delta);
        RefreshTopBar();
        if (delta != 0)
        {
            AudioManager.Instance?.PlayChipClink();
        }
    }

    public bool CanAfford(int cost)
    {
        return gold >= cost;
    }

    public bool TryAddItem(ItemType type, bool isUpgraded = false)
    {
        return TryAddItem(new ItemInstance(type, isUpgraded));
    }

    public bool TryAddItem(ItemInstance item)
    {
        if (item == null || inventory.Count >= maxInventorySize)
        {
            return false;
        }

        inventory.Add(item);
        RefreshItemBarUI();
        return true;
    }

    public bool RemoveItemAt(int index)
    {
        if (index < 0 || index >= inventory.Count)
        {
            return false;
        }

        inventory.RemoveAt(index);
        RefreshItemBarUI();
        return true;
    }

    public bool TryUpgradeItem(int index)
    {
        if (index < 0 || index >= inventory.Count || inventory[index].IsUpgraded)
        {
            return false;
        }

        inventory[index].IsUpgraded = true;
        RefreshItemBarUI();
        return true;
    }

    public void RefreshTopBar()
    {
        uiManager?.UpdateTopBar(playerHP, maxPlayerHP, gold, currentStepIndex, totalStepsInArea);
    }

    #endregion

    #region Battle Hand Flow & Ink Opening Abilities

    private void StartNewHand(bool isFirstHandOfBattle, bool playBossIntro = false)
    {
        StopBattleRoutineIfRunning();
        battleRoutine = StartCoroutine(StartNewHandCoroutine(isFirstHandOfBattle, playBossIntro));
    }

    private IEnumerator StartNewHandCoroutine(bool isFirstHandOfBattle, bool playBossIntro)
    {
        // 階段 0：清空牌型文字與隱藏／蓋回場上舊牌，鎖定牌桌操作（避免 Boss 開場字幕與發牌前洩漏資訊）
        isPlayerTurn = false;
        isResolvingShowdown = false;
        OnTrackingGazeLockedChanged?.Invoke(null);
        ResetItemTargetState();
        SetTieDecisionPanelVisible(false);
        SetItemOverflowPanelVisible(false);
        isWaitingForTieDecision = false;
        isWaitingForOverflowChoice = false;
        uiManager?.UpdateHandRank(string.Empty);
        HideAllBoardCardsFaceDown();
        SetPresentingState(true);

        IBattlePresenter presenter = BattlePresenter;
        bool playedBossIntroOverlay = false;
        if (playBossIntro && presenter != null && currentEnemy != null && currentEnemy.category == EnemyCategory.Boss && currentEnemy.HasIntroDialogue)
        {
            playedBossIntroOverlay = true;
            yield return StartCoroutine(presenter.PlayBossIntroSequence(currentEnemy, playerHP, bossHP));
        }

        // 不對稱 36 張雙牌堆：先由玩家專屬牌庫發 2 張手牌，再由莊家牌堆排除玩家當前手牌後發放 Boss 手牌（2 張）與公牌（5 張）
        currentHandPlayerDeck.LoadFromClonedCards(masterPlayerDeck);
        if (activeBattleTempBlankCards > 0)
        {
            currentHandPlayerDeck.MixInCurseBlankCards(activeBattleTempBlankCards);
        }

        bossHand.Clear();
        playerHand.Clear();
        playerHandInked[0] = false;
        playerHandInked[1] = false;

        playerHand.AddRange(currentHandPlayerDeck.DrawCards(2));
        dealerDeck.RebuildExcluding(playerHand);
        for (int i = 0; i < 2; i++)
        {
            bossHand.Add(DrawCardFromDealerExcludingPlayerHand());
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            communitySlots[i].Card = DrawCardFromDealerExcludingPlayerHand();
            communitySlots[i].IsInked = false;
            communitySlots[i].IsLocked = false;
            communitySlots[i].IsSealed = false;
            communitySlots[i].IsTemporaryCopy = false;
            communitySlots[i].IsRemoved = false;
        }

        // 重設本手道具增益旗標
        mirrorUpgradedRaiseBonusActive = false;
        waxSealUpgradedActive = false;
        soulPactBonusDamageThisHand = 0;
        blockPreShowdownEnemyAbilityThisHand = false;
        hasWildcardThisHand = false;
        jokerUpgradedHealActive = false;
        playerRaisedThisHand = false;

        // 初始化本手賭注（若上一手平手選擇加倍，直接鎖定為 4 血並掛載獎勵）
        if (pendingNextHandTieBonus != TieBonusType.None)
        {
            activeTieBonusThisHand = pendingNextHandTieBonus;
            pendingNextHandTieBonus = TieBonusType.None;
            currentStake = raisedDamage;
            isRaisedThisHand = true;
        }
        else
        {
            activeTieBonusThisHand = TieBonusType.None;
            currentStake = baseDamage;
            isRaisedThisHand = false;
        }
        OnHandRaisedStateChanged?.Invoke(isRaisedThisHand);

        // 先在邏輯層決定本手「墨蝕／追視」與首手「致幻」目標（尚未套用到畫面，確保全程 0 幀洩漏）
        List<ICardView> affectedAbilityViews = new List<ICardView>(4);
        string openingAbilityMsg = ApplyInkOpeningAbilities(affectedAbilityViews);

        string hallucinationMsg = string.Empty;
        if (isFirstHandOfBattle && hasHallucinationCurse && playerHand.Count > 0)
        {
            int inkHandIdx = UnityEngine.Random.Range(0, playerHand.Count);
            playerHandInked[inkHandIdx] = true;
            ICardView inkedPlayerView = GetPlayerCardView(inkHandIdx);
            if (inkedPlayerView != null) affectedAbilityViews.Add(inkedPlayerView);
            hallucinationMsg = $"【致幻】發作！你的第 {inkHandIdx + 1} 張手牌沾上了黑墨（可用擦拭布／血粉筆+ 清除）！";
        }

        // 階段 1：將全部 9 張牌強制以背面朝上（faceUp = false）綁定，且尚未顯示墨汁
        List<ICardView> bossViews = new List<ICardView>(2);
        int bossViewCount = GetBossCardViewCount();
        for (int i = 0; i < bossViewCount && i < bossHand.Count; i++)
        {
            ICardView bossView = GetBossCardView(i);
            if (bossView != null)
            {
                bossView.Setup(bossHand[i], faceUp: false);
                bossView.SetInteractable(false);
                bossViews.Add(bossView);
            }
        }

        List<ICardView> playerViews = new List<ICardView>(2);
        int playerViewCount = GetPlayerCardViewCount();
        for (int i = 0; i < playerViewCount && i < playerHand.Count; i++)
        {
            ICardView playerView = GetPlayerCardView(i);
            if (playerView != null)
            {
                playerView.Setup(playerHand[i], faceUp: false);
                playerView.SetInteractable(false);
                playerViews.Add(playerView);
            }
        }

        List<ICardView> communityViews = new List<ICardView>(5);
        int commCount = GetCommunityCardViewCount();
        for (int i = 0; i < commCount && i < communitySlots.Length; i++)
        {
            ICardView cv = GetCommunityCardView(i);
            if (cv != null)
            {
                cv.Setup(communitySlots[i].Card, faceUp: false);
                cv.SetInteractable(false);
                communityViews.Add(cv);
            }
        }

        if (uiManager != null)
        {
            string enemyName = currentEnemy != null ? currentEnemy.displayName : "墨";
            uiManager.UpdateBossInfo(enemyName, bossHP, bossMaxHP);
            uiManager.UpdateBetStake(currentStake, isRaisedThisHand, BuildBetStakeBonusNote());
        }

        // 階段 1 演出：全背面依序發牌（絕不露出正面）
        if (presenter != null)
        {
            yield return StartCoroutine(presenter.PlayDealSequence(playerViews, communityViews, bossViews));
        }

        // 階段 2：直接對背面蓋牌噴墨（卡背 → 沾墨遮蔽，0 幀露出真實牌面）並套用追視鎖定
        for (int i = 0; i < communitySlots.Length; i++)
        {
            ICardView cv = GetCommunityCardView(i);
            if (cv == null) continue;
            if (communitySlots[i].IsInked) cv.SetInked(true);
            if (communitySlots[i].IsLocked) cv.SetLocked(true);
        }

        for (int i = 0; i < playerHandInked.Length && i < playerHand.Count; i++)
        {
            if (playerHandInked[i])
            {
                GetPlayerCardView(i)?.SetInked(true);
            }
        }

        List<string> inkAbilityParts = new List<string>(2);
        if (!string.IsNullOrEmpty(openingAbilityMsg)) inkAbilityParts.Add(openingAbilityMsg);
        if (!string.IsNullOrEmpty(hallucinationMsg)) inkAbilityParts.Add(hallucinationMsg);
        string combinedInkBanner = string.Join("\n", inkAbilityParts);

        if (presenter != null && !string.IsNullOrEmpty(combinedInkBanner))
        {
            yield return StartCoroutine(presenter.PlayEnemyAbilitySequence("開場能力", affectedAbilityViews, combinedInkBanner));
        }

        // 階段 3：只翻開沒沾墨的牌（未沾墨玩家手牌 + 未沾墨公開牌；沾墨牌維持沾墨遮蔽，敵方手牌維持背面）
        List<ICardView> viewsToFlip = new List<ICardView>(7);
        for (int i = 0; i < playerHand.Count; i++)
        {
            bool handInked = i < playerHandInked.Length && playerHandInked[i];
            if (!handInked)
            {
                ICardView pv = GetPlayerCardView(i);
                if (pv != null) viewsToFlip.Add(pv);
            }
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && !communitySlots[i].IsInked)
            {
                ICardView cv = GetCommunityCardView(i);
                if (cv != null) viewsToFlip.Add(cv);
            }
        }

        if (presenter != null)
        {
            yield return StartCoroutine(presenter.PlayFlipCardsSequence(viewsToFlip));
        }
        else
        {
            for (int i = 0; i < viewsToFlip.Count; i++)
            {
                viewsToFlip[i].SetFaceUp(true);
            }
        }

        // 階段 4：暗眼／靈視窺視敵方手牌、Boss 破綻與主動喊注，最後計算牌型並解除操作鎖定
        string spiritSightMsg = string.Empty;
        List<ICardView> revealedEnemyViews = new List<ICardView>(2);
        if (isFirstHandOfBattle && hasSpiritSightBlessing)
        {
            spiritSightMsg = TriggerRevealBossCards(1, "【靈視】發動！窺見對手手牌", revealedEnemyViews);
        }

        int darkEyeCount = playerHand.Count(c => c != null && c.enchantment == CardEnchantment.DarkEye);
        string darkEyeMsg = darkEyeCount > 0 ? TriggerRevealBossCards(darkEyeCount, "【暗眼】發動！看穿對手手牌", revealedEnemyViews) : string.Empty;

        if (presenter != null && revealedEnemyViews.Count > 0)
        {
            string revealBanner = !string.IsNullOrEmpty(darkEyeMsg) ? darkEyeMsg : spiritSightMsg;
            yield return StartCoroutine(presenter.PlayDarkEyeRevealSequence(revealedEnemyViews, revealBanner));
        }

        currentBossTellText = BuildBossTell();
        string bossRaiseMsg = TryTriggerBossProactiveRaise();

        if (presenter != null && !string.IsNullOrEmpty(bossRaiseMsg))
        {
            uiManager?.UpdateBetStake(currentStake, isRaisedThisHand, BuildBetStakeBonusNote());
            yield return StartCoroutine(presenter.PlayEnemyAbilitySequence("主動加注", bossViews, bossRaiseMsg));
        }

        UpdatePlayerHandRankPreview();

        if (uiManager != null)
        {
            string enemyName = currentEnemy != null ? currentEnemy.displayName : "墨";
            uiManager.UpdateBossInfo(enemyName, bossHP, bossMaxHP);
            uiManager.UpdateIntentDesc(BuildIntentAndAltarSummary());
            uiManager.UpdateBetStake(currentStake, isRaisedThisHand, BuildBetStakeBonusNote());

            // 移除常態待機操作指引：僅在平手加倍生效或未播過場的首戰開場時閃現 1.5 秒單行短提示，其餘保持牌面清爽
            if (activeTieBonusThisHand != TieBonusType.None)
            {
                uiManager.UpdatePhaseMsg($"【平手加倍生效】本手賭注 {currentStake} 血（{GetTieBonusShortLabel(activeTieBonusThisHand)}）");
            }
            else if (!playedBossIntroOverlay && isFirstHandOfBattle && currentEnemy != null && currentEnemy.enemyId == "boss_ink_1")
            {
                uiManager.UpdatePhaseMsg(BuildInkOpeningQuote());
            }
            else
            {
                uiManager.HidePhaseMsg();
            }
        }

        battleRoutine = null;
        isPlayerTurn = true;
        SetPresentingState(false);
    }

    private void HideAllBoardCardsFaceDown()
    {
        int bCount = GetBossCardViewCount();
        for (int i = 0; i < bCount; i++)
        {
            ICardView v = GetBossCardView(i);
            if (v == null) continue;
            v.SetInked(false);
            v.SetLocked(false);
            v.SetSealed(false);
            v.SetFaceUp(false);
            v.SetInteractable(false);
        }

        int pCount = GetPlayerCardViewCount();
        for (int i = 0; i < pCount; i++)
        {
            ICardView v = GetPlayerCardView(i);
            if (v == null) continue;
            v.SetInked(false);
            v.SetLocked(false);
            v.SetSealed(false);
            v.SetFaceUp(false);
            v.SetInteractable(false);
        }

        int cCount = GetCommunityCardViewCount();
        for (int i = 0; i < cCount; i++)
        {
            ICardView v = GetCommunityCardView(i);
            if (v == null) continue;
            v.SetInked(false);
            v.SetLocked(false);
            v.SetSealed(false);
            v.SetFaceUp(false);
            v.SetInteractable(false);
        }
    }

    private string TriggerDarkEyeReveal(int revealQuota)
    {
        return TriggerRevealBossCards(revealQuota, "【暗眼】發動！看穿對手手牌", null);
    }

    private string TriggerRevealBossCards(int revealQuota, string prefixLabel, List<ICardView> outRevealedViews = null)
    {
        if (revealQuota <= 0) return string.Empty;

        List<int> hiddenIndices = new List<int>(2);
        int bossViewCount = GetBossCardViewCount();
        for (int i = 0; i < bossViewCount && i < bossHand.Count; i++)
        {
            ICardView bv = GetBossCardView(i);
            if (bv != null && !bv.IsFaceUp) hiddenIndices.Add(i);
        }

        if (hiddenIndices.Count == 0) return string.Empty;

        ShuffleList(hiddenIndices);
        int count = Mathf.Min(revealQuota, hiddenIndices.Count);
        List<string> revealed = new List<string>(count);
        for (int i = 0; i < count; i++)
        {
            int idx = hiddenIndices[i];
            ICardView view = GetBossCardView(idx);
            if (view != null)
            {
                view.SetFaceUp(true);
                outRevealedViews?.Add(view);
            }
            revealed.Add(bossHand[idx].ToString());
        }

        return $"{prefixLabel}：{string.Join("、", revealed)}！";
    }

    private string BuildBossTell()
    {
        List<Card> board = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                board.Add(communitySlots[i].Card);
            }
        }

        if (bossHand.Count + board.Count < 5)
        {
            return string.Empty;
        }

        HandResult bossNow = HandEvaluator.EvaluateHoldEm(bossHand, board);
        return bossNow.Rank switch
        {
            // 高牌與三條以上共用同一句安靜台詞，保留詐唬與心理博弈空間
            HandRank.HighCard => "觀察線索：墨異常安靜，觸手完全沒有多餘動作⋯⋯",
            HandRank.OnePair => "觀察線索：墨的觸手偶爾輕點桌沿，神情不急不徐。",
            HandRank.TwoPair => "觀察線索：墨的瞳孔微微放大，觸手有節奏地敲擊桌面。",
            _ => "觀察線索：墨異常安靜，觸手完全沒有多餘動作⋯⋯"
        };
    }

    private string TryTriggerBossProactiveRaise()
    {
        if (isRaisedThisHand || bossHP <= 2)
        {
            return string.Empty;
        }

        List<Card> board = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                board.Add(communitySlots[i].Card);
            }
        }

        bool strongHand = bossHand.Count + board.Count >= 5 &&
            HandEvaluator.EvaluateHoldEm(bossHand, board).Rank >= HandRank.TwoPair;
        bool falseVisageTripsPotential = currentEnemy != null && currentEnemy.hasFalseVisage &&
            HasAnyInkedCommunityCard() &&
            CanDeckMakeTripsForBoss();

        if (!strongHand && !falseVisageTripsPotential)
        {
            return string.Empty;
        }

        float chance = UnityEngine.Random.Range(bossRaiseChanceMin, bossRaiseChanceMax);
        if (UnityEngine.Random.value >= chance)
        {
            return string.Empty;
        }

        isRaisedThisHand = true;
        currentStake = raisedDamage;
        OnHandRaisedStateChanged?.Invoke(true);
        AudioManager.Instance?.PlayRaiseFlame();
        table3DController?.TriggerBossAbilityPulse();
        string foeName = currentEnemy != null ? currentEnemy.displayName : "墨";
        return $"{foeName}把籌碼推向桌心：「這一手我加注到 {currentStake} 血——不敢跟，就棄牌吧。」";
    }

    private bool CanDeckMakeTripsForBoss()
    {
        if (dealerDeck == null || dealerDeck.RemainingCount <= 0)
        {
            return false;
        }

        Dictionary<Rank, int> counts = new Dictionary<Rank, int>();
        foreach (Card c in bossHand)
        {
            IncrementRankCount(counts, c.Rank);
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsInked && s.Card != null)
            {
                IncrementRankCount(counts, s.Card.Rank);
            }
        }

        foreach (KeyValuePair<Rank, int> kv in counts)
        {
            if (kv.Value >= 2 && dealerDeck.ContainsRank(kv.Key))
            {
                return true;
            }
        }

        return false;
    }

    private string BuildInkOpeningQuote()
    {
        return $"「你有 {maxPlayerHP} 條命，我有 {bossMaxHP} 條。你我各拿兩張，桌上翻五張。有什麼想動的手腳，就在開牌以前動。」";
    }

    private string ApplyInkOpeningAbilities(List<ICardView> outAffectedViews = null)
    {
        List<string> logs = new List<string>();
        bool triggeredAbility = false;
        EnemyProfile foe = currentEnemy ?? GetEnemyProfile(EnemyCategory.Boss, inkEncounterCount);
        string foeName = foe.displayName;

        // 墨蝕（依 EnemyProfile.inkErosionCount 蓋住 1～2 張公開牌）
        if (foe.hasInkErosion && foe.inkErosionCount > 0)
        {
            int reservedForHigherPriority = (foe.hasFalseVisage ? 1 : 0) + (foe.hasTrackingGaze ? 1 : 0);
            if (TryConsumeBossAbilityBlock(reservedForHigherPriority))
            {
                logs.Add($"【祭壇祝福】阻擋了 {foeName} 的【墨蝕】！");
            }
            else
            {
                List<int> indices = new List<int> { 0, 1, 2, 3, 4 };
                ShuffleList(indices);

                int inkCount = Mathf.Min(foe.inkErosionCount, indices.Count);
                for (int i = 0; i < inkCount; i++)
                {
                    communitySlots[indices[i]].IsInked = true;
                    ICardView cv = GetCommunityCardView(indices[i]);
                    if (cv != null) outAffectedViews?.Add(cv);
                }
                triggeredAbility = true;
                logs.Add($"{foeName}發動【墨蝕】，將 {inkCount} 張公開牌蓋上了墨汁。");
            }
        }

        // 追視（盯住 1 張可見未沾墨公開牌鎖定）
        if (foe.hasTrackingGaze)
        {
            int reservedForFalseVisage = foe.hasFalseVisage ? 1 : 0;
            if (TryConsumeBossAbilityBlock(reservedForFalseVisage))
            {
                logs.Add($"【祭壇祝福】阻擋了 {foeName} 的【追視】！");
            }
            else
            {
                List<int> visibleIndices = new List<int>();
                for (int i = 0; i < communitySlots.Length; i++)
                {
                    if (!communitySlots[i].IsRemoved && !communitySlots[i].IsInked && !communitySlots[i].IsSealed)
                    {
                        visibleIndices.Add(i);
                    }
                }

                if (visibleIndices.Count > 0)
                {
                    int lockIdx = visibleIndices[UnityEngine.Random.Range(0, visibleIndices.Count)];
                    communitySlots[lockIdx].IsLocked = true;
                    ICardView cv = GetCommunityCardView(lockIdx);
                    if (cv != null) outAffectedViews?.Add(cv);
                    OnTrackingGazeLockedChanged?.Invoke(cv);
                    triggeredAbility = true;
                    logs.Add($"{foeName}發動【追視】，鎖定了第 {lockIdx + 1} 張公開牌。");
                }
            }
        }

        if (triggeredAbility)
        {
            table3DController?.TriggerBossAbilityPulse();
        }

        return string.Join(" ", logs);
    }

    private bool TryConsumeBossAbilityBlock(int reservedForHigherPriority = 0)
    {
        if (remainingBossAbilityBlocks > reservedForHigherPriority)
        {
            remainingBossAbilityBlocks--;
            return true;
        }

        return false;
    }

    private void RefreshAllCommunityCardUIs()
    {
        int count = GetCommunityCardViewCount();
        for (int i = 0; i < count && i < communitySlots.Length; i++)
        {
            RefreshCommunityCardUI(i);
        }
    }

    private void RefreshCommunityCardUI(int index)
    {
        if (index < 0 || index >= communitySlots.Length)
        {
            return;
        }

        ICardView view = GetCommunityCardView(index);
        if (view == null)
        {
            Debug.LogWarning($"[GameManager] 第 {index + 1} 張公開牌的 ICardView 為 null（use3DCards={use3DCards}），請檢查 Inspector 綁定。");
            return;
        }

        CommunitySlot slot = communitySlots[index];

        if (slot.IsRemoved)
        {
            view.SetRemoved(true);
            return;
        }

        // 沾墨牌保持背面狀態避免任何瞬間洩漏；未沾墨牌一律翻為正面
        view.Setup(slot.Card, faceUp: !slot.IsInked);
        view.SetInked(slot.IsInked);
        view.SetLocked(slot.IsLocked);
        view.SetSealed(slot.IsSealed);
        view.SetEnchantment(slot.Card != null ? slot.Card.enchantment : CardEnchantment.None);
        view.SetTemporaryCopy(slot.IsTemporaryCopy);
    }

    private void UpdatePlayerHandRankPreview()
    {
        if (uiManager == null || playerHand.Count < 2)
        {
            return;
        }

        List<Card> visiblePlayer = new List<Card>(2);
        for (int i = 0; i < playerHand.Count; i++)
        {
            if (playerHand[i] != null && !playerHand[i].isCurseBlank && (i >= playerHandInked.Length || !playerHandInked[i]))
            {
                visiblePlayer.Add(playerHand[i]);
            }
        }

        List<Card> visibleCommunity = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot slot = communitySlots[i];
            if (!slot.IsRemoved && !slot.IsInked && slot.Card != null && !slot.Card.isCurseBlank)
            {
                visibleCommunity.Add(slot.Card);
            }
        }

        if (visiblePlayer.Count + visibleCommunity.Count < 5)
        {
            uiManager.UpdateHandRank("目前可見牌型：牌數不足（尚有墨汁／廢牌）");
            return;
        }

        HandResult preview = HandEvaluator.EvaluateHoldEm(visiblePlayer, visibleCommunity);
        uiManager.UpdateHandRank(preview);
    }

    private int GetActiveCommunityCount()
    {
        int count = 0;
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                count++;
            }
        }

        return count;
    }

    #endregion

    #region 7-Item Interactive Flow

    /// <summary>
    /// 供 3D 桌前迷你道具擺件點擊時直接觸發對應道具格（與點擊左下 2D 道具按鈕完全等價）。
    /// </summary>
    public void TriggerItemSlotFrom3D(int slotIndex)
    {
        OnItemSlotClicked(slotIndex);
    }

    private void OnItemSlotClicked(int slotIndex)
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting)
        {
            return;
        }

        if (slotIndex < 0 || slotIndex >= inventory.Count)
        {
            return;
        }

        // 若正在調整已消耗的擦拭布第 2 格，先忽略點其他道具
        if (targetMode == ItemTargetMode.InkCloth_AdjustRank && inkClothConsumed)
        {
            uiManager?.UpdatePhaseMsg("請先完成【墨的擦拭布】的點數調整，或按取消結束調整。");
            return;
        }

        // 再次點擊同一個尚未執行的道具格 -> 取消選取
        if (targetMode != ItemTargetMode.None && pendingItemSlotIndex == slotIndex)
        {
            CancelPendingItemAction();
            return;
        }

        ItemInstance item = inventory[slotIndex];

        // 祭壇詛咒：禁止使用特定類型道具
        if (hasForbiddenItemType && item.Type == forbiddenItemType)
        {
            uiManager?.UpdatePhaseMsg($"【祭壇詛咒】本輪禁止使用【{ItemData.GetName(forbiddenItemType)}】！");
            return;
        }

        // 切換道具前先清掉上一次未執行的選取狀態
        ResetItemTargetState();

        switch (item.Type)
        {
            // T1
            case ItemType.SleeveCard:
                if (playerHand.Count == 0)
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.SleeveCard_SelectPlayerCard,
                    $"【{item.GetDisplayName()}】請點選 1 張自己的手牌丟棄並從專屬牌庫重抽。");
                break;

            case ItemType.UnderTableMirror:
                ExecuteUnderTableMirror(slotIndex, item);
                break;

            case ItemType.LoadedDie:
                if (!HasValidTargetForVisibleUnlockedCard(allowInked: false))
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.LoadedDie_SelectTargetCard,
                    item.IsUpgraded
                        ? $"【{item.GetDisplayName()}】請點選 1 張可見且未鎖定的牌自選 +1/-1（必得 +2 金）。"
                        : $"【{item.GetDisplayName()}】請點選 1 張可見且未鎖定的牌擲骰隨機 +1/-1（+1 額外 +2 金）。");
                break;

            case ItemType.WaxSeal:
                if (!HasValidTargetForWaxSeal())
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                waxSealRemainingCount = item.IsUpgraded ? 2 : 1;
                waxSealConsumed = false;
                BeginTargetMode(slotIndex, item, ItemTargetMode.WaxSeal_SelectCommunityCard,
                    $"【{item.GetDisplayName()}】請點選 1 張可見未鎖定的公開牌蓋上封蠟（剩餘 {waxSealRemainingCount} 張）。");
                break;

            // T2
            case ItemType.DealersBell:
                ExecuteDealersBell(slotIndex, item);
                break;

            case ItemType.CardShifterClip:
                if (!HasValidTargetForCardShifterClip(item.IsUpgraded))
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.CardShifterClip_SelectPlayerCard,
                    $"【{item.GetDisplayName()}】步驟 1/2：請點選 1 張自己的手牌。");
                break;

            case ItemType.Scissors:
                if (!HasValidTargetForScissors(item.IsUpgraded))
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.Scissors_SelectCommunityCard,
                    $"【{item.GetDisplayName()}】請點選 1 張未鎖定的公開牌直接剪除。");
                break;

            case ItemType.BloodChalk:
                if (!HasValidTargetForVisibleUnlockedCard(allowInked: item.IsUpgraded))
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                bloodChalkTargets.Clear();
                BeginTargetMode(slotIndex, item, ItemTargetMode.BloodChalk_SelectTargetCard,
                    item.IsUpgraded
                        ? $"【{item.GetDisplayName()}】請依序點選最多 2 張未鎖定的牌（可指定沾墨牌），接著指定修改花色。"
                        : $"【{item.GetDisplayName()}】請點選 1 張可見且未鎖定的牌，指定修改花色。");
                break;

            // T3
            case ItemType.RubbingPaper:
                if (!HasValidTargetForRubbingPaper(item.IsUpgraded))
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.RubbingPaper_SelectSourceCard,
                    $"【{item.GetDisplayName()}】步驟 1/2：請點選來源牌（自己手牌或可見公開牌）。");
                break;

            case ItemType.PhantomHand:
                if (playerHand.Count == 0 || bossHand.Count == 0)
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                if (item.IsUpgraded)
                {
                    // 強化：先偷看對手全部 2 張手牌，再選要搶走的對手手牌
                    int bCount = GetBossCardViewCount();
                    for (int i = 0; i < bCount; i++)
                    {
                        GetBossCardView(i)?.SetFaceUp(true);
                    }
                    phantomSelectedBossIdx = -1;
                    BeginTargetMode(slotIndex, item, ItemTargetMode.PhantomHand_SelectBossCard,
                        $"【{item.GetDisplayName()}】已窺見墨的全部手牌！步驟 1/2：請點選要搶走的對手手牌。");
                }
                else
                {
                    phantomSelectedBossIdx = -1;
                    BeginTargetMode(slotIndex, item, ItemTargetMode.PhantomHand_SelectPlayerCard,
                        $"【{item.GetDisplayName()}】請點選自己 1 張手牌與對手手牌強制交換。");
                }
                break;

            case ItemType.SoulPactChip:
                ExecuteSoulPactChip(slotIndex, item);
                break;

            case ItemType.JokerWildcard:
                if (hasWildcardThisHand)
                {
                    uiManager?.UpdatePhaseMsg("本手已存在萬能牌，每手限用 1 次【畸形鬼牌】！");
                    return;
                }
                if (playerHand.Count == 0)
                {
                    uiManager?.UpdatePhaseMsg("目前場上無合法目標");
                    return;
                }
                BeginTargetMode(slotIndex, item, ItemTargetMode.JokerWildcard_SelectPlayerCard,
                    $"【{item.GetDisplayName()}】請點選自己 1 張手牌轉化為臨時萬能牌（結算後消失）。");
                break;

            // BossDrop
            case ItemType.InkCloth:
                HandleInkClothSelected(slotIndex, item);
                break;
        }
    }

    private bool HasValidTargetForVisibleUnlockedCard(bool allowInked)
    {
        for (int i = 0; i < playerHand.Count; i++)
        {
            bool handInked = i < playerHandInked.Length && playerHandInked[i];
            if (playerHand[i] != null && (!handInked || allowInked))
            {
                return true;
            }
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsLocked && s.Card != null && (!s.IsInked || allowInked))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasValidTargetForWaxSeal()
    {
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsLocked && !s.IsInked && !s.IsSealed && s.Card != null)
            {
                return true;
            }
        }

        return false;
    }

    private void ExecuteSoulPactChip(int slotIndex, ItemInstance item)
    {
        if (!item.IsUpgraded && playerHP <= 1)
        {
            uiManager?.UpdatePhaseMsg("生命值不足（需大於 1 HP），無法使用【噬魂籌碼】！");
            return;
        }

        if (!item.IsUpgraded)
        {
            playerHP = Mathf.Max(1, playerHP - 1);
            tookDamageThisBattle = true;
            AudioManager.Instance?.PlayCandleOut();
            table3DController?.TriggerPlayerDamagePulse();
            RefreshTopBar();
            OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
        }

        AudioManager.Instance?.PlayChipClink();
        soulPactBonusDamageThisHand += 2;
        blockPreShowdownEnemyAbilityThisHand = true;
        OnItemSlotConsumed?.Invoke(slotIndex);
        inventory.RemoveAt(slotIndex);
        itemsUsedThisBattle++;

        uiManager?.UpdateBetStake(currentStake, isRaisedThisHand, BuildBetStakeBonusNote());

        string costNote = item.IsUpgraded ? "（強化免扣血）" : "（消耗 1 HP）";
        uiManager?.UpdatePhaseMsg($"使用【{item.GetDisplayName()}】{costNote}！本手最終勝方傷害額外 +{soulPactBonusDamageThisHand} HP，且封鎖敵方開牌前能力！");
        UpdateInteractionStates();
    }

    private string BuildBetStakeBonusNote()
    {
        string tieNote = GetTieBonusShortLabel(activeTieBonusThisHand);
        string soulNote = soulPactBonusDamageThisHand > 0 ? $"噬魂+{soulPactBonusDamageThisHand}傷" : null;

        if (!string.IsNullOrEmpty(tieNote) && !string.IsNullOrEmpty(soulNote))
        {
            return $"{tieNote}・{soulNote}";
        }
        return !string.IsNullOrEmpty(soulNote) ? soulNote : tieNote;
    }

    private bool HasValidTargetForCardShifterClip(bool isUpgraded)
    {
        if (playerHand.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && s.Card != null && !s.IsLocked && (!s.IsInked || isUpgraded))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasValidTargetForRubbingPaper(bool isUpgraded)
    {
        bool hasPlayerSource = playerHand.Count > 0;

        for (int targetIdx = 0; targetIdx < communitySlots.Length; targetIdx++)
        {
            CommunitySlot target = communitySlots[targetIdx];
            bool isValidTarget = !target.IsRemoved && !target.IsLocked && (!target.IsInked || isUpgraded);
            if (!isValidTarget)
            {
                continue;
            }

            if (hasPlayerSource)
            {
                return true;
            }

            // 無手牌時，需存在另一張可見且未移除的公開牌作為來源
            for (int srcIdx = 0; srcIdx < communitySlots.Length; srcIdx++)
            {
                if (srcIdx == targetIdx) continue;
                CommunitySlot src = communitySlots[srcIdx];
                if (!src.IsRemoved && !src.IsInked && src.Card != null)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool HasValidTargetForScissors(bool isUpgraded)
    {
        int minCommunity = isUpgraded ? 3 : 4;
        if (GetActiveCommunityCount() <= minCommunity)
        {
            return false;
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && s.Card != null && !s.IsLocked && (!s.IsInked || isUpgraded))
            {
                return true;
            }
        }

        return false;
    }

    private bool HasValidTargetForInkClothFallback()
    {
        for (int i = 0; i < playerHand.Count; i++)
        {
            bool handInked = i < playerHandInked.Length && playerHandInked[i];
            if (playerHand[i] != null && !handInked)
            {
                return true;
            }
        }

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsLocked && !s.IsInked && s.Card != null)
            {
                return true;
            }
        }

        return false;
    }

    private void BeginTargetMode(int slotIndex, ItemInstance item, ItemTargetMode mode, string promptMessage)
    {
        pendingItemSlotIndex = slotIndex;
        pendingItemInstance = item;
        targetMode = mode;

        uiManager?.ShowPhasePrompt(promptMessage);
        UpdateInteractionStates();
    }

    private void HandleInkClothSelected(int slotIndex, ItemInstance item)
    {
        // 優先效果：場上公開牌或玩家手牌（致幻）有被墨汁蓋住時，執行擦除墨汁功能
        if (HasAnyInkedCardOnBoardOrHand())
        {
            if (item.IsUpgraded)
            {
                // 鐵匠升級效果：直接擦除場上所有公開牌與玩家手牌的墨汁，並確保翻成正面顯露
                int erasedCount = 0;
                List<ICardView> erasedViews = new List<ICardView>(7);
                for (int i = 0; i < communitySlots.Length; i++)
                {
                    if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
                    {
                        communitySlots[i].IsInked = false;
                        ICardView cv = GetCommunityCardView(i);
                        if (cv != null)
                        {
                            cv.SetInked(false);
                            cv.SetFaceUp(true);
                            erasedViews.Add(cv);
                        }
                        erasedCount++;
                    }
                }

                for (int i = 0; i < playerHandInked.Length && i < playerHand.Count; i++)
                {
                    if (playerHandInked[i])
                    {
                        playerHandInked[i] = false;
                        ICardView pv = GetPlayerCardView(i);
                        if (pv != null)
                        {
                            pv.SetInked(false);
                            pv.SetFaceUp(true);
                            erasedViews.Add(pv);
                        }
                        erasedCount++;
                    }
                }

                OnItemSlotConsumed?.Invoke(slotIndex);
                inventory.RemoveAt(slotIndex);
                itemsUsedThisBattle++;
                UpdatePlayerHandRankPreview();
                StartItemUsePresentation(item, erasedViews, $"使用【{item.GetDisplayName()}】！一次擦除了場上與手牌共 {erasedCount} 張牌的墨汁！");
                return;
            }

            BeginTargetMode(
                slotIndex,
                item,
                ItemTargetMode.InkCloth_SelectInkedCard,
                $"【{item.GetDisplayName()}】請點選 1 張沾有墨汁的牌（公開牌或致幻手牌），將墨汁擦除並顯示原牌面。");
            return;
        }

        // 備用效果：場上完全沒有墨汁牌時，改為調整 1 張可見未鎖定牌的點數（+1 / -1）
        // 若無合法目標或未綁定調整面板，安全中止且不消耗道具
        if (!HasValidTargetForInkClothFallback())
        {
            uiManager?.UpdatePhaseMsg("目前場上無合法目標");
            return;
        }

        if (inkClothAdjustPanel == null || rankPlusButton == null || rankMinusButton == null)
        {
            uiManager?.UpdatePhaseMsg("場上已無墨汁牌，且未綁定點數調整面板，已略過【墨的擦拭布】備用效果。");
            return;
        }

        BeginTargetMode(
            slotIndex,
            item,
            ItemTargetMode.InkCloth_SelectTargetCard,
            $"【{item.GetDisplayName()}（備用效果）】場上已無墨汁，請點選 1 張可見且未鎖定的牌調整點數（+1 / -1）。");
    }

    private void ExecuteDealersBell(int slotIndex, ItemInstance item)
    {
        AudioManager.Instance?.PlayBellChime();
        string beforeSummary = FormatCommunitySlotsForLog();

        // 若莊家牌堆剩餘張數不足 5 張，先將非場上（排除雙方手牌與保留中的鎖定／封蠟公牌）的短牌重洗回牌堆
        if (dealerDeck.RemainingCount < 5)
        {
            List<Card> onTable = new List<Card>(9);
            onTable.AddRange(playerHand);
            onTable.AddRange(bossHand);
            for (int i = 0; i < communitySlots.Length; i++)
            {
                if ((communitySlots[i].IsLocked || communitySlots[i].IsSealed) && !communitySlots[i].IsRemoved && communitySlots[i].Card != null)
                {
                    onTable.Add(communitySlots[i].Card);
                }
            }

            dealerDeck.RebuildExcluding(onTable);
            Debug.Log($"[DealersBell] 莊家牌堆不足 5 張，已重洗非場上的牌（剩餘 {dealerDeck.RemainingCount} 張）。");
        }

        // 統一規則：保留被【追視】鎖定與【封蠟】保護的公開牌不動；其餘所有公開牌位（含已剪除位）從 dealerDeck 重發並清除墨汁／臨時標記
        int keptProtectedCount = 0;
        List<int> redealtIndices = new List<int>(5);

        for (int i = 0; i < communitySlots.Length; i++)
        {
            if ((communitySlots[i].IsLocked || communitySlots[i].IsSealed) && !communitySlots[i].IsRemoved)
            {
                keptProtectedCount++;
                continue;
            }

            communitySlots[i].Card = DrawCardFromDealerExcludingPlayerHand();
            communitySlots[i].IsInked = false;
            communitySlots[i].IsLocked = false;
            communitySlots[i].IsSealed = false;
            communitySlots[i].IsTemporaryCopy = false;
            communitySlots[i].IsRemoved = false;
            redealtIndices.Add(i);
        }

        string extraLog = string.Empty;
        if (item.IsUpgraded && playerHand.Count > 0 && redealtIndices.Count > 0)
        {
            // 強化：重發時保底 2 張與玩家任一手牌同花色的牌
            HashSet<Suit> playerSuits = new HashSet<Suit>(playerHand.Select(c => c.Suit));
            int matchCount = redealtIndices.Count(idx => playerSuits.Contains(communitySlots[idx].Card.Suit));
            int targetMatches = Mathf.Min(2, redealtIndices.Count);

            for (int i = 0; i < redealtIndices.Count && matchCount < targetMatches; i++)
            {
                int slotIdx = redealtIndices[i];
                if (playerSuits.Contains(communitySlots[slotIdx].Card.Suit))
                {
                    continue;
                }

                Suit chosenSuit = playerHand[matchCount % playerHand.Count].Suit;
                communitySlots[slotIdx].Card = DrawMatchingSuitOrKeep(chosenSuit, communitySlots[slotIdx].Card);
                matchCount++;
            }

            extraLog = "（強化保底 2 張與手牌同花色！）";
        }

        // 明確刷新每一張被替換的公開牌表現層（2D CardUI / 3D Card3D）
        List<ICardView> redealtViews = new List<ICardView>(redealtIndices.Count);
        for (int i = 0; i < redealtIndices.Count; i++)
        {
            int idx = redealtIndices[i];
            ICardView view = GetCommunityCardView(idx);
            if (view != null)
            {
                view.Setup(communitySlots[idx].Card, faceUp: true);
                view.SetInked(false);
                view.SetLocked(false);
                view.SetSealed(false);
                view.SetTemporaryCopy(false);
                redealtViews.Add(view);
            }
            else
            {
                Debug.LogWarning($"[DealersBell] 第 {idx + 1} 張公開牌 ICardView 為 null，無法刷新畫面。");
            }
        }

        OnItemSlotConsumed?.Invoke(slotIndex);
        inventory.RemoveAt(slotIndex);
        itemsUsedThisBattle++;
        RefreshAllCommunityCardUIs();
        UpdatePlayerHandRankPreview();

        string afterSummary = FormatCommunitySlotsForLog();
        Debug.Log($"[DealersBell] 已搖響莊家的鈴（重發 {redealtIndices.Count} 張，保留鎖定/封蠟 {keptProtectedCount} 張，莊家牌堆剩 {dealerDeck.RemainingCount} 張）\n重發前：{beforeSummary}\n重發後：{afterSummary}");

        string lockedNote = keptProtectedCount > 0 ? "（鎖定與封蠟牌保留不動）" : string.Empty;
        StartItemUsePresentation(item, redealtViews, $"已搖響莊家的鈴，重新發放公開牌！{lockedNote}{extraLog}");
    }

    private string FormatCommunitySlotsForLog()
    {
        string[] parts = new string[communitySlots.Length];
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (s.IsRemoved || s.Card == null)
            {
                parts[i] = $"[{i + 1}:已剪除]";
                continue;
            }

            string flags = string.Empty;
            if (s.IsInked) flags += "墨";
            if (s.IsLocked) flags += "鎖";
            if (s.IsSealed) flags += "封";
            if (s.IsTemporaryCopy) flags += "複";
            parts[i] = string.IsNullOrEmpty(flags)
                ? $"[{i + 1}:{s.Card}]"
                : $"[{i + 1}:{s.Card}({flags})]";
        }

        return string.Join(" ", parts);
    }

    private Card DrawCardFromDealerExcludingPlayerHand()
    {
        return dealerDeck.DrawCardExcluding(playerHand);
    }

    private Card DrawMatchingSuitOrKeep(Suit targetSuit, Card fallback)
    {
        int attempts = Mathf.Min(12, dealerDeck.RemainingCount);
        for (int i = 0; i < attempts; i++)
        {
            Card candidate = DrawCardFromDealerExcludingPlayerHand();
            if (candidate.Suit == targetSuit)
            {
                return candidate;
            }
        }

        // 若牌堆暫時未抽到目標花色，直接將該牌花色轉化為保底花色（避免與玩家當前手牌同花色同點數）
        Rank candidateRank = fallback.Rank;
        if (IsDuplicateOfPlayerHand(targetSuit, candidateRank))
        {
            foreach (Rank r in Enum.GetValues(typeof(Rank)))
            {
                if (r >= Deck.MinShortDeckRank && !IsDuplicateOfPlayerHand(targetSuit, r))
                {
                    candidateRank = r;
                    break;
                }
            }
        }
        return new Card(targetSuit, candidateRank);
    }

    private bool IsDuplicateOfPlayerHand(Suit suit, Rank rank)
    {
        for (int i = 0; i < playerHand.Count; i++)
        {
            Card c = playerHand[i];
            if (c != null && !c.isCurseBlank && !c.isWildcard && c.Suit == suit && c.Rank == rank)
            {
                return true;
            }
        }
        return false;
    }

    private void ExecuteUnderTableMirror(int slotIndex, ItemInstance item)
    {
        List<int> hiddenIndices = new List<int>(2);
        int bossViewCount = GetBossCardViewCount();
        for (int i = 0; i < bossViewCount && i < bossHand.Count; i++)
        {
            ICardView bossView = GetBossCardView(i);
            if (bossView != null && !bossView.IsFaceUp)
            {
                hiddenIndices.Add(i);
            }
        }

        if (hiddenIndices.Count == 0 && !item.IsUpgraded)
        {
            uiManager?.UpdatePhaseMsg("墨的手牌已全數公開，無需使用【桌底鏡】！");
            return;
        }

        int revealCount = item.IsUpgraded ? Mathf.Min(2, hiddenIndices.Count) : 1;
        ShuffleList(hiddenIndices);

        List<string> revealedNames = new List<string>();
        for (int i = 0; i < revealCount; i++)
        {
            int idx = hiddenIndices[i];
            GetBossCardView(idx)?.SetFaceUp(true);
            revealedNames.Add(bossHand[idx].ToString());
        }

        string bonusNote = string.Empty;
        if (item.IsUpgraded)
        {
            mirrorUpgradedRaiseBonusActive = true;
            bonusNote = "（強化：本手你喊加注獲勝時額外 +1 傷！）";
        }

        OnItemSlotConsumed?.Invoke(slotIndex);
        inventory.RemoveAt(slotIndex);
        itemsUsedThisBattle++;
        string revealText = revealedNames.Count > 0 ? $"窺見墨的手牌：{string.Join("、", revealedNames)}" : "已鎖定對手底牌情報";
        uiManager?.UpdatePhaseMsg($"使用【{item.GetDisplayName()}】！{revealText}{bonusNote}");
        UpdateInteractionStates();
    }

    private void OnBossCardClicked(ICardView clickedCard)
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode != ItemTargetMode.PhantomHand_SelectBossCard)
        {
            return;
        }

        int bossIdx = IndexOfActiveBossCard(clickedCard);
        if (bossIdx < 0 || bossIdx >= bossHand.Count)
        {
            return;
        }

        ClearAllCardSelections();
        phantomSelectedBossIdx = bossIdx;
        GetBossCardView(bossIdx)?.SetSelected(true);
        targetMode = ItemTargetMode.PhantomHand_SelectPlayerCard;
        uiManager?.ShowPhasePrompt($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：已選中對手 {bossHand[bossIdx]}，請點選要交出的自己手牌。");
        UpdateInteractionStates();
    }

    private void OnPlayerCardClicked(ICardView clickedCard)
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode == ItemTargetMode.None)
        {
            return;
        }

        int idx = IndexOfActivePlayerCard(clickedCard);
        if (idx < 0 || idx >= playerHand.Count)
        {
            return;
        }

        switch (targetMode)
        {
            case ItemTargetMode.SleeveCard_SelectPlayerCard:
            {
                Card newCard = currentHandPlayerDeck.DrawCard();
                if (pendingItemInstance.IsUpgraded)
                {
                    Card secondDraw = currentHandPlayerDeck.DrawCard();
                    newCard = PickBetterUpgradedSleeveCard(idx, newCard, secondDraw);
                }

                string itemName = pendingItemInstance.GetDisplayName();
                playerHand[idx] = newCard;
                if (idx < playerHandInked.Length) playerHandInked[idx] = false;
                GetPlayerCardView(idx)?.Setup(newCard, faceUp: true);
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                string eyeMsg = newCard.enchantment == CardEnchantment.DarkEye ? TriggerDarkEyeReveal(1) : string.Empty;
                string extraEye = string.IsNullOrEmpty(eyeMsg) ? string.Empty : $"\n{eyeMsg}";
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已從專屬牌庫將第 {idx + 1} 張手牌替換為 {newCard}。{extraEye}");
                break;
            }

            case ItemTargetMode.CardShifterClip_SelectPlayerCard:
                ClearAllCardSelections();
                selectedPlayerIdx = idx;
                GetPlayerCardView(idx)?.SetSelected(true);
                targetMode = ItemTargetMode.CardShifterClip_SelectCommunityCard;
                uiManager?.ShowPhasePrompt($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選場上 1 張未鎖定的公開牌進行互換。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.RubbingPaper_SelectSourceCard:
                if (idx < playerHandInked.Length && playerHandInked[idx])
                {
                    uiManager?.UpdatePhaseMsg("沾有黑墨的手牌看不清點數花色，無法作為拓印來源！");
                    return;
                }
                ClearAllCardSelections();
                selectedPlayerIdx = idx;
                selectedSourceCommunityIdx = -1;
                GetPlayerCardView(idx)?.SetSelected(true);
                targetMode = ItemTargetMode.RubbingPaper_SelectTargetCommunity;
                uiManager?.ShowPhasePrompt($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選 1 張未鎖定的公開牌位覆蓋為 {playerHand[idx]}（臨時牌）。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.InkCloth_SelectInkedCard:
            {
                if (idx >= playerHandInked.Length || !playerHandInked[idx])
                {
                    uiManager?.UpdatePhaseMsg("這張手牌沒有沾墨汁，請點選顯示「墨」的牌來擦除！");
                    return;
                }

                playerHandInked[idx] = false;
                ICardView clearedPlayerView = GetPlayerCardView(idx);
                if (clearedPlayerView != null)
                {
                    clearedPlayerView.SetInked(false);
                    clearedPlayerView.SetFaceUp(true);
                }
                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已擦除第 {idx + 1} 張手牌的黑墨，顯露出 {playerHand[idx]}！");
                break;
            }

            case ItemTargetMode.InkCloth_SelectTargetCard:
                BeginInkClothAdjust(isPlayerCard: true, idx: idx);
                break;

            case ItemTargetMode.LoadedDie_SelectTargetCard:
                if (idx < playerHandInked.Length && playerHandInked[idx])
                {
                    uiManager?.UpdatePhaseMsg("沾有黑墨的手牌無法被【灌鉛骰】指定！");
                    return;
                }
                HandleLoadedDieTargetSelected(isPlayerCard: true, idx: idx);
                break;

            case ItemTargetMode.BloodChalk_SelectTargetCard:
                if (idx < playerHandInked.Length && playerHandInked[idx] && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有黑墨的手牌需使用強化版【血粉筆+】或【墨的擦拭布】才能清除！");
                    return;
                }
                HandleBloodChalkTargetSelected(isPlayerCard: true, idx: idx);
                break;

            case ItemTargetMode.PhantomHand_SelectPlayerCard:
                ExecutePhantomHandSwap(idx);
                break;

            case ItemTargetMode.JokerWildcard_SelectPlayerCard:
                ExecuteJokerWildcard(idx);
                break;
        }
    }

    private Card PickBetterUpgradedSleeveCard(int replaceIdx, Card first, Card second)
    {
        // 花色能湊同花優先，其次點數較高者
        bool firstFlush = CanCompleteFlushWithSuit(replaceIdx, first.Suit);
        bool secondFlush = CanCompleteFlushWithSuit(replaceIdx, second.Suit);
        if (secondFlush && !firstFlush) return second;
        if (firstFlush && !secondFlush) return first;
        return (int)second.Rank > (int)first.Rank ? second : first;
    }

    private bool CanCompleteFlushWithSuit(int ignorePlayerIdx, Suit suit)
    {
        int suitCount = 0;
        for (int i = 0; i < playerHand.Count; i++)
        {
            if (i != ignorePlayerIdx && playerHand[i] != null && playerHand[i].Suit == suit) suitCount++;
        }
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsInked && s.Card != null && s.Card.Suit == suit) suitCount++;
        }
        return suitCount >= 4;
    }

    private void HandleLoadedDieTargetSelected(bool isPlayerCard, int idx)
    {
        Card target = isPlayerCard ? playerHand[idx] : communitySlots[idx].Card;
        if (target == null) return;

        if (pendingItemInstance.IsUpgraded)
        {
            if (inkClothAdjustPanel == null || rankPlusButton == null || rankMinusButton == null)
            {
                // 若未綁定調整面板則安全走 +1/-1 邏輯並給 2 金
                ApplyRandomLoadedDie(isPlayerCard, idx, forceGold: true);
                return;
            }

            ClearAllCardSelections();
            inkClothTargetIsPlayerCard = isPlayerCard;
            inkClothTargetIndex = idx;
            inkClothRemainingSteps = 1;
            inkClothConsumed = false;
            targetMode = ItemTargetMode.LoadedDie_AdjustRank;

            if (isPlayerCard) GetPlayerCardView(idx)?.SetSelected(true);
            else GetCommunityCardView(idx)?.SetSelected(true);

            SetInkClothControlsVisible(true);
            UpdateInkClothAdjustHint($"【{pendingItemInstance.GetDisplayName()}】已選取 {target}，請自選 +1 或 -1（必得 +2 金）。");
            UpdateInteractionStates();
            return;
        }

        ApplyRandomLoadedDie(isPlayerCard, idx, forceGold: false);
    }

    private void ApplyRandomLoadedDie(bool isPlayerCard, int idx, bool forceGold)
    {
        Card target = isPlayerCard ? playerHand[idx] : communitySlots[idx].Card;
        if (target == null) return;

        int delta;
        if (target.Rank <= Deck.MinShortDeckRank) delta = +1;
        else if (target.Rank >= Rank.Ace) delta = -1;
        else delta = UnityEngine.Random.value < 0.5f ? +1 : -1;

        string oldText = target.ToString();
        target.Rank = (Rank)((int)target.Rank + delta);

        if (isPlayerCard) GetPlayerCardView(idx)?.Setup(target, faceUp: true);
        else RefreshCommunityCardUI(idx);

        bool earnGold = forceGold || delta > 0;
        if (earnGold) ModifyGold(+2);

        string itemName = pendingItemInstance.GetDisplayName();
        ConsumePendingItem();
        UpdatePlayerHandRankPreview();

        string deltaStr = delta > 0 ? "+1" : "-1";
        string goldStr = earnGold ? "，額外獲得 +2 金幣！" : "。";
        uiManager?.UpdatePhaseMsg($"【{itemName}】擲出 {deltaStr}！{oldText} 變為 {target}{goldStr}");
    }

    private void HandleBloodChalkTargetSelected(bool isPlayerCard, int idx)
    {
        var entry = (isPlayerCard, idx);
        if (bloodChalkTargets.Contains(entry))
        {
            uiManager?.UpdatePhaseMsg("已選過這張牌，請選其他牌或繼續指定花色。");
            return;
        }

        bloodChalkTargets.Add(entry);
        if (isPlayerCard) GetPlayerCardView(idx)?.SetSelected(true);
        else GetCommunityCardView(idx)?.SetSelected(true);

        int maxTargets = pendingItemInstance.IsUpgraded ? 2 : 1;
        bool hasAnotherTarget = bloodChalkTargets.Count < maxTargets && CountAvailableBloodChalkTargets(pendingItemInstance.IsUpgraded) > bloodChalkTargets.Count;
        if (hasAnotherTarget)
        {
            uiManager?.ShowPhasePrompt($"【{pendingItemInstance.GetDisplayName()}】已選第 1 張！請再點選第 2 張牌（或按取消）。");
            return;
        }

        if (uiManager == null)
        {
            CancelPendingItemAction();
            return;
        }

        string title = $"【{pendingItemInstance.GetDisplayName()}】請選擇要修改為哪一種花色：";
        uiManager.ShowSuitPicker(title, OnBloodChalkSuitChosen, CancelPendingItemAction);
    }

    private int CountAvailableBloodChalkTargets(bool allowInked)
    {
        int count = playerHand.Count;
        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot s = communitySlots[i];
            if (!s.IsRemoved && !s.IsLocked && s.Card != null && (!s.IsInked || allowInked)) count++;
        }
        return count;
    }

    private void OnBloodChalkSuitChosen(Suit newSuit)
    {
        if (pendingItemInstance == null || bloodChalkTargets.Count == 0)
        {
            ResetItemTargetState();
            UpdateInteractionStates();
            return;
        }

        List<string> changedNames = new List<string>();
        for (int i = 0; i < bloodChalkTargets.Count; i++)
        {
            var (isPlayer, idx) = bloodChalkTargets[i];
            if (isPlayer && idx >= 0 && idx < playerHand.Count)
            {
                playerHand[idx].Suit = newSuit;
                if (idx < playerHandInked.Length) playerHandInked[idx] = false;
                GetPlayerCardView(idx)?.Setup(playerHand[idx], faceUp: true);
                changedNames.Add(playerHand[idx].ToString());
            }
            else if (!isPlayer && idx >= 0 && idx < communitySlots.Length && communitySlots[idx].Card != null)
            {
                communitySlots[idx].Card.Suit = newSuit;
                communitySlots[idx].IsInked = false;
                RefreshCommunityCardUI(idx);
                changedNames.Add(communitySlots[idx].Card.ToString());
            }
        }

        string itemName = pendingItemInstance.GetDisplayName();
        ConsumePendingItem();
        UpdatePlayerHandRankPreview();
        uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將 {string.Join("、", changedNames)} 改寫為指定花色！");
    }

    private void ExecutePhantomHandSwap(int playerIdx)
    {
        int bossIdx = phantomSelectedBossIdx;
        if (bossIdx < 0 || bossIdx >= bossHand.Count)
        {
            // 非強化：優先從未公開手牌隨機挑 1 張，否則從全手牌隨機挑 1 張
            List<int> hidden = new List<int>();
            for (int i = 0; i < bossHand.Count; i++)
            {
                ICardView bv = GetBossCardView(i);
                if (bv != null && !bv.IsFaceUp) hidden.Add(i);
            }
            bossIdx = hidden.Count > 0
                ? hidden[UnityEngine.Random.Range(0, hidden.Count)]
                : UnityEngine.Random.Range(0, bossHand.Count);
        }

        Card givenCard = playerHand[playerIdx];
        Card stolenCard = bossHand[bossIdx];
        playerHand[playerIdx] = stolenCard;
        bossHand[bossIdx] = givenCard;
        if (playerIdx < playerHandInked.Length) playerHandInked[playerIdx] = false;

        GetPlayerCardView(playerIdx)?.Setup(stolenCard, faceUp: true);
        ICardView bossView = GetBossCardView(bossIdx);
        bool keepBossFaceUp = bossView != null && bossView.IsFaceUp;
        bossView?.Setup(givenCard, faceUp: keepBossFaceUp);

        string itemName = pendingItemInstance.GetDisplayName();
        ConsumePendingItem();
        UpdatePlayerHandRankPreview();
        string eyeMsg = stolenCard.enchantment == CardEnchantment.DarkEye ? TriggerDarkEyeReveal(1) : string.Empty;
        string extraEye = string.IsNullOrEmpty(eyeMsg) ? string.Empty : $"\n{eyeMsg}";
        uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將手牌 {givenCard} 與墨的 {stolenCard} 強制交換！{extraEye}");
    }

    private void ExecuteJokerWildcard(int playerIdx)
    {
        Card target = playerHand[playerIdx];
        target.isWildcard = true;
        hasWildcardThisHand = true;
        if (playerIdx < playerHandInked.Length) playerHandInked[playerIdx] = false;
        GetPlayerCardView(playerIdx)?.Setup(target, faceUp: true);

        bool upgraded = pendingItemInstance.IsUpgraded;
        string itemName = pendingItemInstance.GetDisplayName();
        ConsumePendingItem();
        UpdatePlayerHandRankPreview();

        if (!upgraded)
        {
            uiManager?.UpdatePhaseMsg($"【{itemName}】生效！第 {playerIdx + 1} 張手牌化為臨時萬能牌 ★鬼牌！");
            return;
        }

        jokerUpgradedHealActive = true;

        int otherIdx = playerHand.Count > 1 ? (playerIdx == 0 ? 1 : 0) : -1;
        if (otherIdx < 0 || uiManager == null)
        {
            uiManager?.UpdatePhaseMsg($"【{itemName}】生效！第 {playerIdx + 1} 張手牌化為臨時萬能牌（含萬能牌獲勝時回 1 HP）！");
            return;
        }

        Card candA = currentHandPlayerDeck.DrawCard();
        Card candB = currentHandPlayerDeck.DrawCard();
        Card originalOther = playerHand[otherIdx];

        List<string> labels = new List<string>
        {
            $"換成候選 1：{candA}",
            $"換成候選 2：{candB}"
        };

        uiManager.ShowOptionPicker(
            $"【{itemName}】看 2 選 1 替換另一張手牌（目前：{originalOther}）：",
            labels,
            chosenIdx =>
            {
                Card picked = chosenIdx == 0 ? candA : candB;
                playerHand[otherIdx] = picked;
                if (otherIdx < playerHandInked.Length) playerHandInked[otherIdx] = false;
                GetPlayerCardView(otherIdx)?.Setup(picked, faceUp: true);
                UpdatePlayerHandRankPreview();
                string eyeMsg = picked.enchantment == CardEnchantment.DarkEye ? TriggerDarkEyeReveal(1) : string.Empty;
                string extraEye = string.IsNullOrEmpty(eyeMsg) ? string.Empty : $"\n{eyeMsg}";
                uiManager?.UpdatePhaseMsg($"【{itemName}】已將另一張手牌替換為 {picked}（含萬能牌獲勝時回 1 HP）！{extraEye}");
            },
            cancelLabel: $"保留原牌（{originalOther}）",
            onCancel: () =>
            {
                uiManager?.UpdatePhaseMsg($"【{itemName}】保留原手牌 {originalOther}（含萬能牌獲勝時回 1 HP）！");
            });
    }

    private void OnCommunityCardClicked(ICardView clickedCard)
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode == ItemTargetMode.None)
        {
            return;
        }

        int idx = IndexOfActiveCommunityCard(clickedCard);
        if (idx < 0 || idx >= communitySlots.Length)
        {
            return;
        }

        CommunitySlot slot = communitySlots[idx];

        if (slot.IsRemoved)
        {
            uiManager?.UpdatePhaseMsg("該公開牌位已被剪除，無法互動！");
            return;
        }

        switch (targetMode)
        {
            case ItemTargetMode.CardShifterClip_SelectCommunityCard:
            {
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法移走！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【移牌夾】指定！");
                    return;
                }

                Card handCard = playerHand[selectedPlayerIdx];
                Card boardCard = slot.Card;

                bool upgradedClip = pendingItemInstance.IsUpgraded;
                if (upgradedClip && boardCard.Rank < Rank.Ace)
                {
                    boardCard.Rank = (Rank)((int)boardCard.Rank + 1);
                }

                playerHand[selectedPlayerIdx] = boardCard;
                if (selectedPlayerIdx < playerHandInked.Length) playerHandInked[selectedPlayerIdx] = false;
                slot.Card = handCard;
                slot.IsInked = false;
                slot.IsTemporaryCopy = false;

                GetPlayerCardView(selectedPlayerIdx)?.Setup(boardCard, faceUp: true);
                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                string plusNote = upgradedClip ? "（換回手牌點數 +1！）" : string.Empty;
                string eyeMsg = boardCard.enchantment == CardEnchantment.DarkEye ? TriggerDarkEyeReveal(1) : string.Empty;
                string extraEye = string.IsNullOrEmpty(eyeMsg) ? string.Empty : $"\n{eyeMsg}";
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將手牌 {handCard} 與場上 {boardCard} 互換{plusNote}。{extraEye}");
                break;
            }

            case ItemTargetMode.RubbingPaper_SelectSourceCard:
                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌看不清花色點數，無法作為拓印來源！");
                    return;
                }

                ClearAllCardSelections();
                selectedPlayerIdx = -1;
                selectedSourceCommunityIdx = idx;
                GetCommunityCardView(idx)?.SetSelected(true);
                targetMode = ItemTargetMode.RubbingPaper_SelectTargetCommunity;
                uiManager?.ShowPhasePrompt($"【{pendingItemInstance.GetDisplayName()}】步驟 2/2：請點選另 1 張未鎖定的公開牌位覆蓋為 {slot.Card}（臨時牌）。");
                UpdateInteractionStates();
                break;

            case ItemTargetMode.RubbingPaper_SelectTargetCommunity:
            {
                if (selectedSourceCommunityIdx == idx)
                {
                    uiManager?.UpdatePhaseMsg("請選擇與來源不同的公開牌位！");
                    return;
                }

                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法覆蓋！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法直接以【拓印紙】覆蓋！");
                    return;
                }

                Card sourceCard = selectedPlayerIdx >= 0
                    ? playerHand[selectedPlayerIdx]
                    : communitySlots[selectedSourceCommunityIdx].Card;

                bool upgradedRubbing = pendingItemInstance.IsUpgraded;
                slot.Card = new Card(sourceCard.Suit, sourceCard.Rank);
                slot.IsInked = false;
                slot.IsTemporaryCopy = true;

                if (upgradedRubbing)
                {
                    AddCleanCardToMasterDeck(sourceCard);
                }

                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                string permNote = upgradedRubbing ? $"，並將乾淨複本永久加入你的專屬牌庫（目前 {masterPlayerDeck.Count} 張）" : string.Empty;
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將第 {idx + 1} 張公開牌拓印為臨時牌 {slot.Card}{permNote}。");
                break;
            }

            case ItemTargetMode.Scissors_SelectCommunityCard:
            {
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法剪除！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【碎牌剪】指定！");
                    return;
                }

                slot.IsRemoved = true;
                slot.Card = null;
                slot.IsInked = false;
                slot.IsSealed = false;
                slot.IsTemporaryCopy = false;
                RefreshCommunityCardUI(idx);

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已剪除第 {idx + 1} 張公開牌，本手剩餘 {GetActiveCommunityCount()} 張公開牌比牌。");
                break;
            }

            case ItemTargetMode.InkCloth_SelectInkedCard:
            {
                if (!slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("這張公開牌沒有沾墨汁，請點選顯示「墨」的公開牌來擦除！");
                    return;
                }

                slot.IsInked = false;
                ICardView clearedCommView = GetCommunityCardView(idx);
                if (clearedCommView != null)
                {
                    clearedCommView.SetInked(false);
                    clearedCommView.SetFaceUp(true);
                }

                string itemName = pendingItemInstance.GetDisplayName();
                ConsumePendingItem();
                UpdatePlayerHandRankPreview();
                uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已擦除第 {idx + 1} 張公開牌的墨汁，顯露出 {slot.Card}！");
                break;
            }

            case ItemTargetMode.InkCloth_SelectTargetCard:
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法擦拭修改！");
                    return;
                }

                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法以【墨的擦拭布】調整點數！");
                    return;
                }

                BeginInkClothAdjust(isPlayerCard: false, idx: idx);
                break;

            case ItemTargetMode.LoadedDie_SelectTargetCard:
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法修改！");
                    return;
                }

                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【灌鉛骰】指定！");
                    return;
                }

                HandleLoadedDieTargetSelected(isPlayerCard: false, idx: idx);
                break;

            case ItemTargetMode.WaxSeal_SelectCommunityCard:
            {
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被【追視】鎖定，無法蓋上封蠟！");
                    return;
                }

                if (slot.IsInked)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法蓋上封蠟！");
                    return;
                }

                if (slot.IsSealed)
                {
                    uiManager?.UpdatePhaseMsg("這張公開牌已經蓋過封蠟了！");
                    return;
                }

                slot.IsSealed = true;
                if (slot.Card != null) slot.Card.isSealed = true;
                RefreshCommunityCardUI(idx);

                if (pendingItemInstance.IsUpgraded)
                {
                    waxSealUpgradedActive = true;
                }

                if (!waxSealConsumed && pendingItemSlotIndex >= 0 && pendingItemSlotIndex < inventory.Count)
                {
                    inventory.RemoveAt(pendingItemSlotIndex);
                    itemsUsedThisBattle++;
                    pendingItemSlotIndex = -1;
                    waxSealConsumed = true;
                }

                waxSealRemainingCount--;
                if (waxSealRemainingCount <= 0 || !HasValidTargetForWaxSeal())
                {
                    string itemName = pendingItemInstance.GetDisplayName();
                    ResetItemTargetState();
                    uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已為第 {idx + 1} 張公開牌蓋上封蠟，免疫敵方干擾與鈴鐺重洗！");
                    UpdateInteractionStates();
                }
                else
                {
                    uiManager?.UpdatePhaseMsg($"已封蠟第 {idx + 1} 張公開牌！強化效果還可再封蠟 {waxSealRemainingCount} 張（或按取消結束）。");
                    UpdateInteractionStates();
                }
                break;
            }

            case ItemTargetMode.BloodChalk_SelectTargetCard:
                if (slot.IsLocked)
                {
                    uiManager?.UpdatePhaseMsg("該公開牌已被墨的【追視】鎖定，無法修改花色！");
                    return;
                }

                if (slot.IsInked && !pendingItemInstance.IsUpgraded)
                {
                    uiManager?.UpdatePhaseMsg("沾有墨汁的公開牌無法被【血粉筆】指定！");
                    return;
                }

                HandleBloodChalkTargetSelected(isPlayerCard: false, idx: idx);
                break;
        }
    }

    private void BeginInkClothAdjust(bool isPlayerCard, int idx)
    {
        if (inkClothAdjustPanel == null || rankPlusButton == null || rankMinusButton == null)
        {
            ResetItemTargetState();
            uiManager?.UpdatePhaseMsg("未綁定點數調整面板，已略過【墨的擦拭布】備用調整。");
            UpdateInteractionStates();
            return;
        }

        ClearAllCardSelections();
        inkClothTargetIsPlayerCard = isPlayerCard;
        inkClothTargetIndex = idx;
        inkClothRemainingSteps = pendingItemInstance.IsUpgraded ? 2 : 1;
        inkClothConsumed = false;
        targetMode = ItemTargetMode.InkCloth_AdjustRank;

        if (isPlayerCard)
        {
            GetPlayerCardView(idx)?.SetSelected(true);
        }
        else
        {
            GetCommunityCardView(idx)?.SetSelected(true);
        }

        Card targetCard = GetInkClothTargetCard();
        SetInkClothControlsVisible(true);
        UpdateInkClothAdjustHint($"已選取 {targetCard}，請按「+1」或「-1」調整點數（剩餘可調 {inkClothRemainingSteps} 格）。");
        UpdateInteractionStates();
    }

    private void OnInkClothAdjustClicked(int delta)
    {
        if (!isPlayerTurn || isResolvingShowdown ||
            (targetMode != ItemTargetMode.InkCloth_AdjustRank && targetMode != ItemTargetMode.LoadedDie_AdjustRank))
        {
            return;
        }

        bool isLoadedDie = targetMode == ItemTargetMode.LoadedDie_AdjustRank;

        Card targetCard = GetInkClothTargetCard();
        if (targetCard == null)
        {
            ResetItemTargetState();
            UpdateInteractionStates();
            return;
        }

        int currentRankVal = (int)targetCard.Rank;
        int nextRankVal = currentRankVal + delta;

        if (nextRankVal < (int)Deck.MinShortDeckRank || nextRankVal > (int)Rank.Ace)
        {
            string boundMsg = delta > 0 ? "點數已達最大（A），無法再 +1！" : "點數已達最小（6），無法再 -1！";
            UpdateInkClothAdjustHint(boundMsg);
            return;
        }

        string oldText = targetCard.ToString();
        targetCard.Rank = (Rank)nextRankVal;

        if (inkClothTargetIsPlayerCard)
        {
            ICardView pView = GetPlayerCardView(inkClothTargetIndex);
            pView?.Setup(targetCard, faceUp: true);
            pView?.SetSelected(true);
        }
        else
        {
            RefreshCommunityCardUI(inkClothTargetIndex);
            GetCommunityCardView(inkClothTargetIndex)?.SetSelected(true);
        }

        // 首次點選 +1/-1 時即消耗該道具
        if (!inkClothConsumed && pendingItemSlotIndex >= 0 && pendingItemSlotIndex < inventory.Count)
        {
            OnItemSlotConsumed?.Invoke(pendingItemSlotIndex);
            inventory.RemoveAt(pendingItemSlotIndex);
            itemsUsedThisBattle++;
            pendingItemSlotIndex = -1;
            inkClothConsumed = true;
        }

        if (isLoadedDie)
        {
            ModifyGold(+2);
        }

        inkClothRemainingSteps--;
        UpdatePlayerHandRankPreview();

        if (inkClothRemainingSteps <= 0)
        {
            string itemName = pendingItemInstance != null ? pendingItemInstance.GetDisplayName() : (isLoadedDie ? "灌鉛骰+" : "墨的擦拭布");
            string extraGold = isLoadedDie ? "，獲得 +2 金幣！" : "。";
            ResetItemTargetState();
            uiManager?.UpdatePhaseMsg($"【{itemName}】生效！已將 {oldText} 改寫為 {targetCard}{extraGold}");
            UpdateInteractionStates();
        }
        else
        {
            UpdateInkClothAdjustHint($"已改寫為 {targetCard}！強化效果尚可再調 {inkClothRemainingSteps} 格（或按取消結束）。");
            UpdateInteractionStates();
        }
    }

    private Card GetInkClothTargetCard()
    {
        if (inkClothTargetIndex < 0)
        {
            return null;
        }

        if (inkClothTargetIsPlayerCard)
        {
            return inkClothTargetIndex < playerHand.Count ? playerHand[inkClothTargetIndex] : null;
        }

        return inkClothTargetIndex < communitySlots.Length ? communitySlots[inkClothTargetIndex].Card : null;
    }

    private void ConsumePendingItem()
    {
        if (pendingItemSlotIndex >= 0 && pendingItemSlotIndex < inventory.Count)
        {
            OnItemSlotConsumed?.Invoke(pendingItemSlotIndex);
            inventory.RemoveAt(pendingItemSlotIndex);
            itemsUsedThisBattle++;
        }

        ResetItemTargetState();
        UpdateInteractionStates();
    }

    public void CancelPendingItemAction()
    {
        if (isPresenting || targetMode == ItemTargetMode.None)
        {
            return;
        }

        ResetItemTargetState();
        uiManager?.HidePhaseMsg();
        UpdateInteractionStates();
    }

    private void ResetItemTargetState()
    {
        ClearAllCardSelections();
        targetMode = ItemTargetMode.None;
        pendingItemSlotIndex = -1;
        pendingItemInstance = null;
        selectedPlayerIdx = -1;
        selectedSourceCommunityIdx = -1;
        phantomSelectedBossIdx = -1;
        waxSealRemainingCount = 0;
        waxSealConsumed = false;
        bloodChalkTargets.Clear();
        inkClothTargetIndex = -1;
        inkClothRemainingSteps = 0;
        inkClothConsumed = false;
        SetInkClothControlsVisible(false);
        uiManager?.HideSuitPicker();
    }

    private void ClearAllCardSelections()
    {
        int bCount = GetBossCardViewCount();
        for (int i = 0; i < bCount; i++)
        {
            GetBossCardView(i)?.SetSelected(false);
        }

        int pCount = GetPlayerCardViewCount();
        for (int i = 0; i < pCount; i++)
        {
            GetPlayerCardView(i)?.SetSelected(false);
        }

        int cCount = GetCommunityCardViewCount();
        for (int i = 0; i < cCount; i++)
        {
            GetCommunityCardView(i)?.SetSelected(false);
        }
    }

    private void SetInkClothControlsVisible(bool visible)
    {
        if (inkClothAdjustPanel == null)
        {
            return;
        }

        inkClothAdjustPanel.SetActive(visible);

        if (inkClothHintText != null)
        {
            inkClothHintText.gameObject.SetActive(visible);
        }
    }

    private void UpdateInkClothAdjustHint(string message)
    {
        if (inkClothHintText != null)
        {
            inkClothHintText.text = message;
        }

        uiManager?.ShowPhasePrompt(message);
    }

    private void SetPresentingState(bool presenting)
    {
        isPresenting = presenting;
        UpdateInteractionStates();
    }

    private void StartItemUsePresentation(ItemInstance item, List<ICardView> targetViews, string message)
    {
        IBattlePresenter presenter = BattlePresenter;
        if (presenter == null)
        {
            uiManager?.UpdatePhaseMsg(message);
            UpdateInteractionStates();
            return;
        }

        if (itemPresentationRoutine != null)
        {
            StopCoroutine(itemPresentationRoutine);
        }
        itemPresentationRoutine = StartCoroutine(ItemUsePresentationCoroutine(item, targetViews, message));
    }

    private IEnumerator ItemUsePresentationCoroutine(ItemInstance item, List<ICardView> targetViews, string message)
    {
        SetPresentingState(true);
        IBattlePresenter presenter = BattlePresenter;
        if (presenter != null)
        {
            yield return StartCoroutine(presenter.PlayItemUseSequence(ItemData.FromInstance(item), targetViews, message));
        }
        else
        {
            uiManager?.UpdatePhaseMsg(message);
        }

        itemPresentationRoutine = null;
        SetPresentingState(false);
    }

    private void UpdateInteractionStates()
    {
        bool activeTurn = isPlayerTurn && !isResolvingShowdown && !isPresenting;
        bool inTargetMode = targetMode != ItemTargetMode.None;
        bool inAdjustMode = targetMode == ItemTargetMode.InkCloth_AdjustRank || targetMode == ItemTargetMode.LoadedDie_AdjustRank;

        if (showdownButton != null)
        {
            showdownButton.interactable = activeTurn && !inTargetMode;
        }

        if (raiseButton != null)
        {
            raiseButton.interactable = activeTurn && !inTargetMode && !isRaisedThisHand;
        }

        if (foldButton != null)
        {
            foldButton.interactable = activeTurn && !inTargetMode;
        }

        if (cancelItemButton != null)
        {
            cancelItemButton.gameObject.SetActive(activeTurn && inTargetMode);
            cancelItemButton.interactable = activeTurn && inTargetMode;
        }

        if (inAdjustMode)
        {
            Card targetCard = GetInkClothTargetCard();
            if (rankPlusButton != null)
            {
                rankPlusButton.interactable = activeTurn && targetCard != null && targetCard.Rank < Rank.Ace;
            }

            if (rankMinusButton != null)
            {
                rankMinusButton.interactable = activeTurn && targetCard != null && targetCard.Rank > Deck.MinShortDeckRank;
            }
        }

        bool allowBossCardClick = activeTurn && targetMode == ItemTargetMode.PhantomHand_SelectBossCard;
        int bCount = GetBossCardViewCount();
        for (int i = 0; i < bCount; i++)
        {
            GetBossCardView(i)?.SetInteractable(allowBossCardClick);
        }

        bool allowPlayerCardClick = activeTurn && (
            targetMode == ItemTargetMode.SleeveCard_SelectPlayerCard ||
            targetMode == ItemTargetMode.CardShifterClip_SelectPlayerCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectSourceCard ||
            targetMode == ItemTargetMode.InkCloth_SelectTargetCard ||
            (targetMode == ItemTargetMode.InkCloth_SelectInkedCard && HasAnyInkedPlayerHandCard()) ||
            targetMode == ItemTargetMode.LoadedDie_SelectTargetCard ||
            targetMode == ItemTargetMode.BloodChalk_SelectTargetCard ||
            targetMode == ItemTargetMode.PhantomHand_SelectPlayerCard ||
            targetMode == ItemTargetMode.JokerWildcard_SelectPlayerCard);

        int pCount = GetPlayerCardViewCount();
        for (int i = 0; i < pCount; i++)
        {
            GetPlayerCardView(i)?.SetInteractable(allowPlayerCardClick);
        }

        bool allowCommunityCardClick = activeTurn && (
            targetMode == ItemTargetMode.CardShifterClip_SelectCommunityCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectSourceCard ||
            targetMode == ItemTargetMode.RubbingPaper_SelectTargetCommunity ||
            targetMode == ItemTargetMode.Scissors_SelectCommunityCard ||
            targetMode == ItemTargetMode.InkCloth_SelectInkedCard ||
            targetMode == ItemTargetMode.InkCloth_SelectTargetCard ||
            targetMode == ItemTargetMode.LoadedDie_SelectTargetCard ||
            targetMode == ItemTargetMode.WaxSeal_SelectCommunityCard ||
            targetMode == ItemTargetMode.BloodChalk_SelectTargetCard);

        int cCount = GetCommunityCardViewCount();
        for (int i = 0; i < cCount && i < communitySlots.Length; i++)
        {
            bool clickable = allowCommunityCardClick && !communitySlots[i].IsRemoved;
            GetCommunityCardView(i)?.SetInteractable(clickable);
        }

        RefreshItemBarUI();
        RefreshBattleInspector();
    }

    private void RefreshItemBarUI()
    {
        OnInventoryChanged?.Invoke(inventory);

        if (itemSlotButtons == null || itemSlotTexts == null)
        {
            return;
        }

        bool canClickSlots = isPlayerTurn && !isResolvingShowdown && !isPresenting &&
            !(targetMode == ItemTargetMode.InkCloth_AdjustRank && inkClothConsumed);

        int count = Mathf.Min(itemSlotButtons.Length, itemSlotTexts.Length);
        for (int i = 0; i < count; i++)
        {
            bool hasItem = i < inventory.Count;

            if (itemSlotTexts[i] != null)
            {
                if (hasItem)
                {
                    bool isSelectedSlot = i == pendingItemSlotIndex && targetMode != ItemTargetMode.None;
                    itemSlotTexts[i].text = isSelectedSlot
                        ? $"[選中] {inventory[i].GetDisplayName()}"
                        : inventory[i].GetDisplayName();
                }
                else
                {
                    itemSlotTexts[i].text = "空";
                }
            }

            if (itemSlotButtons[i] != null)
            {
                itemSlotButtons[i].interactable = hasItem && canClickSlots;
            }
        }
    }

    #endregion

    #region Showdown, Raise/Fold, Tie Decision, Item Overflow & Settlement

    private void OnRaiseButtonClicked()
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode != ItemTargetMode.None || isRaisedThisHand)
        {
            return;
        }

        isRaisedThisHand = true;
        playerRaisedThisHand = true;
        currentStake = raisedDamage;
        OnHandRaisedStateChanged?.Invoke(true);
        AudioManager.Instance?.PlayRaiseFlame();
        uiManager?.UpdateBetStake(currentStake, isRaisedThisHand, BuildBetStakeBonusNote());
        uiManager?.UpdatePhaseMsg($"你主動加注！本手賭注升至 {currentStake} 血（單手雙方合計限加注一次）。");
        UpdateInteractionStates();
    }

    private void OnFoldButtonClicked()
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode != ItemTargetMode.None)
        {
            return;
        }

        uiManager?.HidePhaseMsg();
        battleRoutine = StartCoroutine(FoldCoroutine());
    }

    private IEnumerator FoldCoroutine()
    {
        isPlayerTurn = false;
        isResolvingShowdown = true;
        ResetItemTargetState();
        SetPresentingState(true);

        activeTieBonusThisHand = TieBonusType.None;
        foldedThisBattle = true;
        consecutiveShowdownWinsThisBattle = 0;

        int actualFoldDamage = Mathf.Max(0, foldDamage);
        playerHP = Mathf.Max(0, playerHP - actualFoldDamage);
        if (actualFoldDamage > 0)
        {
            tookDamageThisBattle = true;
            tookBattleDamageThisRun = true;
        }
        table3DController?.TriggerPlayerDamagePulse();
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
        OnHandRaisedStateChanged?.Invoke(false);
        OnTrackingGazeLockedChanged?.Invoke(null);

        if (playerHP <= 0)
        {
            ClearTemporaryCopyCards();
            isResolvingShowdown = false;
            SetPresentingState(false);
            battleRoutine = null;
            MarkRunEnded();
            uiManager?.ShowResult(false, BuildDefeatDetailText());
            yield break;
        }

        if (revealAllCardsOnFold)
        {
            // 1. 暫時清除場上與手牌沾墨遮罩並翻開所有未公開的公牌與玩家手牌（純檢視，絕不觸發開牌烙印／傷害／成就）
            int commViewCount = GetCommunityCardViewCount();
            for (int i = 0; i < commViewCount && i < communitySlots.Length; i++)
            {
                if (communitySlots[i].IsRemoved || communitySlots[i].Card == null) continue;
                ICardView view = GetCommunityCardView(i);
                if (view == null) continue;
                if (view.IsInked) view.SetInked(false);
                if (!view.IsFaceUp) view.SetFaceUp(true);
            }

            int playerViewCount = GetPlayerCardViewCount();
            for (int i = 0; i < playerViewCount && i < playerHand.Count; i++)
            {
                ICardView view = GetPlayerCardView(i);
                if (view == null) continue;
                if (view.IsInked) view.SetInked(false);
                if (!view.IsFaceUp) view.SetFaceUp(true);
            }

            // 2. 翻開敵方尚未公開的底牌
            List<ICardView> enemyViews = new List<ICardView>(2);
            int bossViewCount = GetBossCardViewCount();
            for (int i = 0; i < bossViewCount; i++)
            {
                ICardView v = GetBossCardView(i);
                if (v != null)
                {
                    if (v.IsInked) v.SetInked(false);
                    enemyViews.Add(v);
                }
            }

            if (BattlePresenter != null)
            {
                yield return StartCoroutine(BattlePresenter.PlayShowdownRevealSequence(enemyViews));
            }
            else
            {
                for (int i = 0; i < enemyViews.Count; i++)
                {
                    if (!enemyViews[i].IsFaceUp) enemyViews[i].SetFaceUp(true);
                }
            }

            // 3. 計算對手本手實際牌型並透過點擊任意處關閉的大字結算橫幅呈現
            List<Card> activeCommunity = new List<Card>(communitySlots.Length);
            for (int i = 0; i < communitySlots.Length; i++)
            {
                if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
                {
                    activeCommunity.Add(communitySlots[i].Card);
                }
            }
            HandResult enemyActualResult = HandEvaluator.EvaluateHoldEm(bossHand, activeCommunity);
            string enemyRankName = enemyActualResult.GetRankNameTW();

            string damageTag = actualFoldDamage > 0 ? $"-{actualFoldDamage} HP" : "免扣血";
            string foldHeadline = $"已棄牌止損（{damageTag}）";
            string foldDetail = $"對手實為：{enemyRankName}";

            if (BattlePresenter != null)
            {
                yield return StartCoroutine(BattlePresenter.PlayResolutionSequence(
                    isPlayerWin: false,
                    isTie: true,
                    finalDamage: 0,
                    critLabel: null,
                    enchantmentLogs: null,
                    playerHP: playerHP,
                    enemyHP: bossHP,
                    headlineOverride: foldHeadline,
                    detailOverride: foldDetail));
            }
            else
            {
                uiManager?.UpdatePhaseMsg($"{foldHeadline}｜{foldDetail}");
                yield return new WaitForSeconds(showdownResultDelay);
            }

            ClearTemporaryCopyCards();
        }
        else
        {
            ClearTemporaryCopyCards();
            uiManager?.UpdatePhaseMsg($"你選擇棄牌止損（生命 -{actualFoldDamage}），不翻開對手底牌，直接發下一手！");
            yield return new WaitForSeconds(abilityResolveDelay);
        }

        battleRoutine = null;
        StartNewHand(isFirstHandOfBattle: false);
    }

    private void OnShowdownButtonClicked()
    {
        if (!isPlayerTurn || isResolvingShowdown || isPresenting || targetMode != ItemTargetMode.None)
        {
            return;
        }

        uiManager?.HidePhaseMsg();
        battleRoutine = StartCoroutine(ShowdownCoroutine());
    }

    private IEnumerator ShowdownCoroutine()
    {
        isPlayerTurn = false;
        isResolvingShowdown = true;
        ResetItemTargetState();
        SetPresentingState(true);

        // 1. 翻開 Boss 2 張手牌（透過 IBattlePresenter 播放翻牌懸念節奏）
        List<ICardView> enemyViews = new List<ICardView>(2);
        int bossViewCount = GetBossCardViewCount();
        for (int i = 0; i < bossViewCount; i++)
        {
            ICardView bv = GetBossCardView(i);
            if (bv != null) enemyViews.Add(bv);
        }

        IBattlePresenter presenter = BattlePresenter;
        if (presenter != null)
        {
            yield return StartCoroutine(presenter.PlayShowdownRevealSequence(enemyViews));
        }
        else
        {
            for (int i = 0; i < enemyViews.Count; i++)
            {
                enemyViews[i].SetFaceUp(true);
            }
        }

        EnemyProfile foe = currentEnemy ?? GetEnemyProfile(EnemyCategory.Boss, inkEncounterCount);
        string foeName = foe.displayName;

        // 2. 開牌前能力：偽相（依 EnemyProfile.hasFalseVisage 觸發；噬魂籌碼可直接封鎖）
        if (foe.hasFalseVisage && HasAnyInkedCommunityCard())
        {
            if (blockPreShowdownEnemyAbilityThisHand)
            {
                string blockMsg = $"【噬魂籌碼】封鎖了 {foeName} 的開牌前能力【偽相】！";
                if (presenter != null)
                    yield return StartCoroutine(presenter.PlayEnemyAbilitySequence("偽相封鎖", null, blockMsg));
                else
                {
                    uiManager?.UpdatePhaseMsg(blockMsg);
                    yield return new WaitForSeconds(abilityResolveDelay);
                }
            }
            else if (TryConsumeBossAbilityBlock())
            {
                uiManager?.UpdateIntentDesc(BuildIntentAndAltarSummary());
                string altarMsg = $"【祭壇祝福】成功阻擋了 {foeName} 的【偽相】！";
                if (presenter != null)
                    yield return StartCoroutine(presenter.PlayEnemyAbilitySequence("祭壇阻擋", null, altarMsg));
                else
                {
                    uiManager?.UpdatePhaseMsg(altarMsg);
                    yield return new WaitForSeconds(abilityResolveDelay);
                }
            }
            else
            {
                table3DController?.TriggerBossAbilityPulse();
                List<ICardView> replacedViews = new List<ICardView>(5);
                int replacedCount = ExecuteInkFalseVisage(replacedViews);
                string visageMsg = replacedCount > 0
                    ? $"{foeName}發動【偽相】！{replacedCount} 張墨汁公開牌化作了對手最渴望的牌！"
                    : $"{foeName}試圖發動【偽相】，但牌堆中找不到可湊成三條或對子的牌，原墨汁牌維持不變！";
                if (presenter != null)
                {
                    yield return StartCoroutine(presenter.PlayEnemyAbilitySequence("偽相", replacedViews, visageMsg));
                }
                else
                {
                    uiManager?.UpdatePhaseMsg(visageMsg);
                    yield return new WaitForSeconds(abilityResolveDelay);
                }
            }
        }

        // 3. 統計結算當下仍未擦拭的沾墨張數（供「盲目豪賭」成就判定），再揭開所有沾墨牌翻回正面
        int inkedCardsAtShowdown = 0;
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
            {
                inkedCardsAtShowdown++;
                communitySlots[i].IsInked = false;
                RefreshCommunityCardUI(i);
                GetCommunityCardView(i)?.SetFaceUp(true);
            }
        }

        for (int i = 0; i < playerHandInked.Length && i < playerHand.Count; i++)
        {
            if (playerHandInked[i])
            {
                inkedCardsAtShowdown++;
                playerHandInked[i] = false;
                ICardView pv = GetPlayerCardView(i);
                if (pv != null)
                {
                    pv.SetInked(false);
                    pv.SetFaceUp(true);
                }
            }
        }

        // 4. 蒐集有效公開牌並呼叫 HandEvaluator.EvaluateHoldEm 判定牌型
        List<Card> activeCommunity = new List<Card>(5);
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].Card != null)
            {
                activeCommunity.Add(communitySlots[i].Card);
            }
        }

        HandResult playerResult = HandEvaluator.EvaluateHoldEm(playerHand, activeCommunity);
        HandResult bossResult = HandEvaluator.EvaluateHoldEm(bossHand, activeCommunity);
        uiManager?.UpdateHandRank(playerResult);
        CareerStats.RecordBestHandRank(playerResult.Rank);

        // 隱藏成就：皇家敕令（開牌對決湊出 10-J-Q-K-A 同花順，不限勝負）
        if (HandEvaluator.IsRoyalFlush(playerResult))
        {
            AchievementManager.Unlock("royal_flush");
        }

        int cmp = playerResult.CompareTo(bossResult);
        bool bossLostThisHand = false;

        // 5. 扣血規則（兩段式玩家暴擊、菁英弱牌減傷免疫、債主追殺 +1 敵傷、手牌烙印結算）
        bool isWeakHand = playerResult.Rank == HandRank.HighCard || playerResult.Rank == HandRank.OnePair;
        bool blockedByAltarWeakHand = cmp > 0 && forbidHighCardWin && isWeakHand;
        bool blockedByEliteImmunity = cmp > 0 && !blockedByAltarWeakHand && foe.immuneToHighCardAndOnePair && isWeakHand;

        int soulPactBonus = soulPactBonusDamageThisHand;
        int debtCollectorBonus = hasDebtCollectorCurse ? 1 : 0;

        bool resolvedPlayerWin = false;
        int resolvedDamage = 0;
        string resolvedCritLabel = string.Empty;
        string resolvedHeadline = string.Empty;
        string resolvedDetail = string.Empty;
        List<string> resolvedLogs = new List<string>();
        string handMatchup = $"你（{playerResult.GetRankNameTW()}） vs {foeName}（{bossResult.GetRankNameTW()}）";

        if (blockedByAltarWeakHand)
        {
            int bossDmg = currentStake + soulPactBonus + debtCollectorBonus;
            resolvedDamage = bossDmg;
            consecutiveShowdownWinsThisBattle = 0;
            playerHP = Mathf.Max(0, playerHP - bossDmg);
            if (bossDmg > 0)
            {
                tookDamageThisBattle = true;
                tookBattleDamageThisRun = true;
            }
            activeTieBonusThisHand = TieBonusType.None;
            table3DController?.TriggerPlayerDamagePulse();

            if (soulPactBonus > 0) resolvedLogs.Add($"噬魂+{soulPactBonus}傷");
            if (debtCollectorBonus > 0) resolvedLogs.Add("債主追殺+1傷");
            ResolveHoleCardShowdownEnchantments(playerWon: false, out _, resolvedLogs);
            RefreshTopBar();
            OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);

            string enchSuffix = resolvedLogs.Count > 0 ? $"｜{string.Join("、", resolvedLogs)}" : string.Empty;
            resolvedHeadline = $"你 -{bossDmg} HP（祭壇禁弱牌）";
            resolvedDetail = $"{handMatchup}{enchSuffix}";
            Debug.Log($"[Showdown] 勝方：{foeName}（祭壇禁弱牌）｜玩家：{playerResult.GetRankNameTW()} vs 對手：{bossResult.GetRankNameTW()}｜基礎賭注：{currentStake}｜最終扣血：{bossDmg}");
            uiManager?.UpdatePhaseMsg(
                $"【祭壇詛咒】須兩對以上才能獲勝！你（{playerResult.GetRankNameTW()}）判定落敗，生命 -{bossDmg}！");
        }
        else if (blockedByEliteImmunity)
        {
            // 菁英被動：高牌與一對對其造成 0 傷，但玩家不倒扣血
            consecutiveShowdownWinsThisBattle = 0;
            activeTieBonusThisHand = TieBonusType.None;
            ResolveHoleCardShowdownEnchantments(playerWon: false, out _, resolvedLogs);
            RefreshTopBar();
            string enchSuffix = resolvedLogs.Count > 0 ? $"｜{string.Join("、", resolvedLogs)}" : string.Empty;
            resolvedHeadline = $"{foeName} 免疫傷害！（0 HP）";
            resolvedDetail = $"{handMatchup}｜須兩對以上才有效{enchSuffix}";
            Debug.Log($"[Showdown] 勝方：玩家（被 {foeName} 被動免疫）｜玩家：{playerResult.GetRankNameTW()} vs 對手：{bossResult.GetRankNameTW()}｜最終扣血：0");
            uiManager?.UpdatePhaseMsg(
                $"【{foeName}】無視高牌與一對的傷害！須兩對以上才有效！（敵方未受傷害）");
        }
        else if (cmp > 0)
        {
            resolvedPlayerWin = true;
            int finalDamage = currentStake;
            string critTypeLog = "無";
            string critHeadline = string.Empty;
            string critShortTag = string.Empty;

            if (IsPlayerSuperHand(playerResult.Rank))
            {
                finalDamage = currentStake * superHandDamageMultiplier;
                critTypeLog = $"天胡暴擊（×{superHandDamageMultiplier}）";
                critHeadline = "天胡暴擊！賭注傷害翻倍！";
                critShortTag = $"{playerResult.GetRankNameTW()} ×{superHandDamageMultiplier} 暴擊";
            }
            else if (IsPlayerBigHand(playerResult.Rank))
            {
                finalDamage = currentStake + bigHandBonusDamage;
                critTypeLog = $"大牌暴擊（+{bigHandBonusDamage}）";
                critHeadline = $"大牌暴擊！額外 +{bigHandBonusDamage} 傷！";
                critShortTag = $"{playerResult.GetRankNameTW()} +{bigHandBonusDamage} 暴擊";
            }

            // 注意：道具與牌面印記的固定加傷一律累加在此步驟之後，不重複吃 ×2 倍率
            if (soulPactBonus > 0)
            {
                finalDamage += soulPactBonus;
                resolvedLogs.Add($"噬魂+{soulPactBonus}傷");
            }

            if (mirrorUpgradedRaiseBonusActive && playerRaisedThisHand)
            {
                finalDamage += 1;
                resolvedLogs.Add("桌底鏡+加注+1傷");
            }

            bool isWaxSealHand = playerResult.Rank == HandRank.Straight ||
                                 playerResult.Rank == HandRank.Flush ||
                                 playerResult.Rank == HandRank.StraightFlush ||
                                 playerResult.Rank == HandRank.RoyalFlush;
            if (waxSealUpgradedActive && isWaxSealHand && playerResult.bestFiveCards.Any(c => c != null && c.isSealed))
            {
                finalDamage += 1;
                resolvedLogs.Add("封蠟+1傷");
            }

            // 結算玩家手牌持有即生效的烙印（血契／鍍金／重擊；棄牌不觸發）
            ResolveHoleCardShowdownEnchantments(playerWon: true, out int heavyExtraDmg, resolvedLogs);
            if (heavyExtraDmg > 0)
            {
                finalDamage += heavyExtraDmg;
            }

            if (jokerUpgradedHealActive && playerResult.bestFiveCards.Any(c => c != null && c.isWildcard))
            {
                ModifyPlayerHP(+1);
                resolvedLogs.Add("鬼牌+回1血");
            }

            resolvedDamage = finalDamage;
            resolvedCritLabel = critHeadline;
            if (finalDamage > 0 && CareerStats.RecordSingleHandDamage(finalDamage))
            {
                brokeMaxDamageRecordThisRun = true;
            }

            // 單手勝出成就判定
            consecutiveShowdownWinsThisBattle++;
            if (consecutiveShowdownWinsThisBattle >= 3) AchievementManager.Unlock("win_streak_3");
            if (playerResult.Rank == HandRank.FourOfAKind ||
                playerResult.Rank == HandRank.StraightFlush ||
                playerResult.Rank == HandRank.RoyalFlush)
            {
                AchievementManager.Unlock("royal_quads");
            }
            if (playerResult.Rank == HandRank.HighCard) AchievementManager.Unlock("high_card_win");
            if (HandEvaluator.IsShortDeckWheel(playerResult)) AchievementManager.Unlock("short_wheel");
            if (finalDamage >= 6) AchievementManager.Unlock("heavy_hitter");
            if (inkedCardsAtShowdown >= 2) AchievementManager.Unlock("blind_gamble");

            bossHP = Mathf.Max(0, bossHP - finalDamage);
            bossLostThisHand = true;
            if (finalDamage > 0)
            {
                AudioManager.Instance?.PlayCandleOut();
            }
            table3DController?.TriggerBossDamagePulse();
            uiManager?.UpdateBossHP(bossHP, bossMaxHP);
            OnEnemyHealthChanged?.Invoke(bossHP, bossMaxHP, true);
            OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);

            resolvedHeadline = string.IsNullOrEmpty(critShortTag)
                ? $"{foeName} -{finalDamage} HP！"
                : $"{foeName} -{finalDamage} HP！（{critShortTag}）";
            string detailBonus = resolvedLogs.Count > 0 ? $"｜{string.Join("、", resolvedLogs)}" : string.Empty;
            resolvedDetail = $"{handMatchup}{detailBonus}";

            Debug.Log($"[Showdown] 勝方：玩家｜玩家：{playerResult.GetRankNameTW()} vs {foeName}：{bossResult.GetRankNameTW()}｜基礎賭注：{currentStake}｜暴擊類型：{critTypeLog}｜最終扣血：{finalDamage}");

            string critPrefix = string.IsNullOrEmpty(critHeadline) ? string.Empty : $"<color=#FF5555><b>{critHeadline}</b></color> ";
            string bonusSummary = resolvedLogs.Count > 0 ? $"（{string.Join("、", resolvedLogs)}）" : string.Empty;
            uiManager?.UpdatePhaseMsg(
                $"{critPrefix}你勝出！{handMatchup}，敵方生命 -{finalDamage}！{bonusSummary}");
        }
        else if (cmp < 0)
        {
            // 敵方／Boss 獲勝絕不觸發任何大牌加傷或傷害翻倍；僅累加噬魂與債主追殺
            int bossDmg = currentStake + soulPactBonus + debtCollectorBonus;
            resolvedDamage = bossDmg;
            consecutiveShowdownWinsThisBattle = 0;
            playerHP = Mathf.Max(0, playerHP - bossDmg);
            if (bossDmg > 0)
            {
                tookDamageThisBattle = true;
                tookBattleDamageThisRun = true;
            }
            activeTieBonusThisHand = TieBonusType.None;
            table3DController?.TriggerPlayerDamagePulse();

            if (soulPactBonus > 0) resolvedLogs.Add($"噬魂+{soulPactBonus}傷");
            if (debtCollectorBonus > 0) resolvedLogs.Add("債主追殺+1傷");
            ResolveHoleCardShowdownEnchantments(playerWon: false, out _, resolvedLogs);
            RefreshTopBar();
            OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);

            string detailBonus = resolvedLogs.Count > 0 ? $"｜{string.Join("、", resolvedLogs)}" : string.Empty;
            resolvedHeadline = $"你 -{bossDmg} HP";
            resolvedDetail = $"{handMatchup}{detailBonus}";

            string enchSuffix = resolvedLogs.Count > 0 ? $"（{string.Join("、", resolvedLogs)}）" : string.Empty;
            Debug.Log($"[Showdown] 勝方：{foeName}｜玩家：{playerResult.GetRankNameTW()} vs 對手：{bossResult.GetRankNameTW()}｜基礎賭注：{currentStake}｜暴擊類型：無（敵方不觸發）｜最終扣血：{bossDmg}");
            uiManager?.UpdatePhaseMsg(
                $"落敗！{handMatchup}，你的生命 -{bossDmg}！{enchSuffix}");
        }
        else
        {
            // 平手雙方不扣血，但仍屬開牌結算，手牌血契／鍍金照常觸發
            consecutiveShowdownWinsThisBattle = 0;
            activeTieBonusThisHand = TieBonusType.None;
            ResolveHoleCardShowdownEnchantments(playerWon: false, out _, resolvedLogs);
            OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
            string detailBonus = resolvedLogs.Count > 0 ? $"｜{string.Join("、", resolvedLogs)}" : string.Empty;
            resolvedHeadline = "雙方平手！不扣血";
            resolvedDetail = $"雙方皆為 {playerResult.GetRankNameTW()}{detailBonus}";

            Debug.Log($"[Showdown] 勝方：平手｜雙方牌型：{playerResult.GetRankNameTW()}｜基礎賭注：{currentStake}｜暴擊類型：無｜最終扣血：0");
            uiManager?.UpdatePhaseMsg(
                $"平手（雙方皆為 {playerResult.GetRankNameTW()}）！雙方不扣血，請選擇下一手的賭注方案！");

            if (presenter != null)
                yield return StartCoroutine(presenter.PlayResolutionSequence(false, true, 0, string.Empty, resolvedLogs, playerHP, bossHP, resolvedHeadline, resolvedDetail));
            else
                yield return new WaitForSeconds(abilityResolveDelay);

            ClearTemporaryCopyCards();
            SetPresentingState(false);
            yield return StartCoroutine(PromptTieDecisionCoroutine(playerResult.GetRankNameTW()));

            battleRoutine = null;
            StartNewHand(isFirstHandOfBattle: false);
            yield break;
        }

        if (presenter != null)
        {
            yield return StartCoroutine(presenter.PlayResolutionSequence(
                resolvedPlayerWin, false, resolvedDamage, resolvedCritLabel, resolvedLogs, playerHP, bossHP, resolvedHeadline, resolvedDetail));
        }
        else
        {
            yield return new WaitForSeconds(showdownResultDelay);
        }

        OnHandRaisedStateChanged?.Invoke(false);
        OnTrackingGazeLockedChanged?.Invoke(null);

        // 5-1. 若玩家贏下「平手加倍」局，立即結算對應獎勵（可能觸發背包溢出框）
        if (bossLostThisHand && activeTieBonusThisHand != TieBonusType.None)
        {
            TieBonusType rewardType = activeTieBonusThisHand;
            activeTieBonusThisHand = TieBonusType.None;
            yield return StartCoroutine(ResolveTieWinBonusCoroutine(rewardType));
        }

        // 6. 第 1 次相遇劇情掉落：墨首次輸掉一手時必掉「墨的擦拭布」（維持暫擴 5 格插索引 0 規則）
        bool shouldDropInkCloth = foe.dropStoryInkClothOnFirstLoss && !hasDroppedInkCloth &&
            (bossLostThisHand || (bossHP <= 0 && playerHP > 0));
        if (shouldDropInkCloth)
        {
            hasDroppedInkCloth = true;
            GrantStoryInkCloth();
            uiManager?.UpdatePhaseMsg(
                "墨擦拭觸手並將灰布推向你：「給你。你那邊也沾到了。」（獲得專屬道具【墨的擦拭布】！）");
            yield return new WaitForSeconds(showdownResultDelay);
        }

        // 7. 清理拓印紙產生的臨時複製牌
        ClearTemporaryCopyCards();

        // 8. 勝負判定
        if (playerHP <= 0)
        {
            activeBattleTempBlankCards = 0;
            isResolvingShowdown = false;
            SetPresentingState(false);
            battleRoutine = null;
            MarkRunEnded();
            uiManager?.ShowResult(false, BuildDefeatDetailText());
            yield break;
        }

        if (bossHP <= 0)
        {
            activeBattleTempBlankCards = 0;

            int baseGold = foe.goldReward > 0 ? foe.goldReward : bossClearGoldReward;
            int noDamageBonus = !tookDamageThisBattle ? 2 : 0;
            int raisedFinisherBonus = isRaisedThisHand ? 2 : 0;
            int totalGold = baseGold + noDamageBonus + raisedFinisherBonus;

            ModifyGold(totalGold);

            List<string> goldParts = new List<string> { $"基礎賞金 +{baseGold} 金" };
            if (noDamageBonus > 0) goldParts.Add($"無損血賞金 +{noDamageBonus} 金");
            if (raisedFinisherBonus > 0) goldParts.Add($"加注終結賞金 +{raisedFinisherBonus} 金");

            uiManager?.UpdatePhaseMsg($"擊敗【{foeName}】！共獲得 {totalGold} 金幣（{string.Join("｜", goldParts)}）");
            yield return new WaitForSeconds(1.8f);

            // 菁英掉落：隨機 1 件 T2 或 T3 通用道具（滿包觸發共用 ItemOverflowPanel，選完再切地圖）
            if (foe.dropRandomHighTierItemOnWin)
            {
                ItemTier dropTier = UnityEngine.Random.value < 0.5f ? ItemTier.T2_Rare : ItemTier.T3_Epic;
                ItemInstance eliteDrop = new ItemInstance(ItemData.GetRandomItemByTier(dropTier), isUpgraded: false);
                yield return StartCoroutine(GrantItemWithOverflowCheckCoroutine(eliteDrop));
            }

            isResolvingShowdown = false;
            SetPresentingState(false);
            battleRoutine = null;

            // 單場戰鬥獲勝成就判定
            if (playerHP == 1) AchievementManager.Unlock("one_hp_clutch");
            if (itemsUsedThisBattle >= 3) AchievementManager.Unlock("master_cheater");
            if (!tookDamageThisBattle) AchievementManager.Unlock("flawless_bout");
            if (foldedThisBattle) AchievementManager.Unlock("tactical_fold");
            if (masterPlayerDeck.Count <= 24) AchievementManager.Unlock("slim_deck");

            if (foe.category == EnemyCategory.Boss)
            {
                if (isRaisedThisHand) AchievementManager.Unlock("raise_finisher");
                if (itemsUsedThisBattle == 0) AchievementManager.Unlock("barehanded_ink");
            }

            if (foe.isFinalAreaBoss)
            {
                CareerStats.RecordClear();
                AchievementManager.Unlock("clear_area1");
                if (playerHP >= maxPlayerHP) AchievementManager.Unlock("full_hp_clear");
                if (inventory.Any(it => it != null && it.Type == ItemType.InkCloth)) AchievementManager.Unlock("keep_ink_cloth");
                if (!tookBattleDamageThisRun) AchievementManager.Unlock("untouchable_clear");

                MarkRunEnded();
                uiManager?.ShowResult(
                    true,
                    $"已突破第一區域：{Area1Name}！\n剩餘生命：{playerHP} / {maxPlayerHP}｜剩餘金幣：{gold}{BuildCareerRecordNote()}");
            }
            else if (OnStepCompletedEvent != null)
            {
                OnStepCompletedEvent.Invoke();
            }
            else if (OnBossDefeatedEvent != null)
            {
                OnBossDefeatedEvent.Invoke(inkEncounterCount);
            }
            else
            {
                uiManager?.ShowMap();
            }

            yield break;
        }

        battleRoutine = null;
        StartNewHand(isFirstHandOfBattle: false);
    }

    /// <summary>
    /// 開牌結算型烙印（玩家手牌持有即生效；棄牌絕不呼叫）：
    /// - 血契：手牌持有至少 1 張即回 1 HP、贏牌改回 2 HP（單手上限觸發 1 次）
    /// - 鍍金：手牌每張不論勝負 +2 金、贏牌改 +4 金
    /// - 重擊：僅贏牌時手牌每張額外 +2 HP 傷害（倍率後另計）
    /// </summary>
    private void ResolveHoleCardShowdownEnchantments(bool playerWon, out int extraHeavyDamage, List<string> logs)
    {
        extraHeavyDamage = 0;
        bool hasBloodPact = false;
        int gildedCount = 0;
        int heavyCount = 0;

        for (int i = 0; i < playerHand.Count; i++)
        {
            Card c = playerHand[i];
            if (c == null) continue;
            switch (c.enchantment)
            {
                case CardEnchantment.BloodPact: hasBloodPact = true; break;
                case CardEnchantment.Gilded: gildedCount++; break;
                case CardEnchantment.Heavy: heavyCount++; break;
            }
        }

        if (hasBloodPact)
        {
            int heal = playerWon ? 2 : 1;
            ModifyPlayerHP(+heal);
            logs?.Add($"血契回+{heal}血");
        }

        if (gildedCount > 0)
        {
            int goldGain = gildedCount * (playerWon ? 4 : 2);
            ModifyGold(+goldGain);
            logs?.Add($"鍍金+{goldGain}金");
        }

        if (playerWon && heavyCount > 0)
        {
            extraHeavyDamage = heavyCount * 2;
            logs?.Add($"重擊烙印+{extraHeavyDamage}傷");
        }
    }

    private static bool IsPlayerSuperHand(HandRank rank)
    {
        return rank == HandRank.FourOfAKind ||
               rank == HandRank.StraightFlush ||
               rank == HandRank.RoyalFlush;
    }

    private static bool IsPlayerBigHand(HandRank rank)
    {
        return rank == HandRank.FullHouse ||
               rank == HandRank.Flush;
    }

    private IEnumerator PromptTieDecisionCoroutine(string rankName)
    {
        if (tieDecisionPanel == null)
        {
            pendingNextHandTieBonus = TieBonusType.None;
            yield break;
        }

        if (tieDecisionTitleText != null)
        {
            tieDecisionTitleText.text = $"雙方平手（{rankName}）！不扣血——選擇下一手方案：";
        }

        isWaitingForTieDecision = true;
        SetTieDecisionPanelVisible(true);
        yield return new WaitUntil(() => !isWaitingForTieDecision);
        SetTieDecisionPanelVisible(false);
    }

    private void OnTieDecisionChosen(TieBonusType chosenBonus)
    {
        if (!isWaitingForTieDecision)
        {
            return;
        }

        pendingNextHandTieBonus = chosenBonus;
        isWaitingForTieDecision = false;
    }

    private void SetTieDecisionPanelVisible(bool visible)
    {
        if (tieDecisionPanel != null)
        {
            tieDecisionPanel.SetActive(visible);
        }
    }

    private IEnumerator ResolveTieWinBonusCoroutine(TieBonusType bonusType)
    {
        switch (bonusType)
        {
            case TieBonusType.Heal2OrGold4:
                if (playerHP < maxPlayerHP)
                {
                    ModifyPlayerHP(+tieHealReward);
                    uiManager?.UpdatePhaseMsg($"【平手加倍獎勵】贏下加倍局，回復 {tieHealReward} 點生命！");
                }
                else
                {
                    ModifyGold(+fallbackGoldReward);
                    uiManager?.UpdatePhaseMsg($"【平手加倍獎勵】生命已滿，改獲 +{fallbackGoldReward} 金幣！");
                }
                yield return new WaitForSeconds(abilityResolveDelay);
                break;

            case TieBonusType.RandomItem:
            {
                ItemInstance rewardItem = new ItemInstance(ItemData.GetRandomCommonItem(), isUpgraded: false);
                yield return StartCoroutine(GrantItemWithOverflowCheckCoroutine(rewardItem));
                break;
            }

            case TieBonusType.UpgradeItemOrGold4:
            {
                int targetIdx = FindBestUpgradeableInventoryIndex();
                if (targetIdx >= 0)
                {
                    string beforeName = inventory[targetIdx].GetDisplayName();
                    TryUpgradeItem(targetIdx);
                    uiManager?.UpdatePhaseMsg($"【平手加倍獎勵】將【{beforeName}】強化為【{inventory[targetIdx].GetDisplayName()}】！");
                }
                else
                {
                    ModifyGold(+fallbackGoldReward);
                    uiManager?.UpdatePhaseMsg($"【平手加倍獎勵】所有道具皆已滿級，改獲 +{fallbackGoldReward} 金幣！");
                }
                yield return new WaitForSeconds(abilityResolveDelay);
                break;
            }
        }
    }

    private int FindBestUpgradeableInventoryIndex()
    {
        for (int i = 0; i < inventory.Count; i++)
        {
            if (!inventory[i].IsUpgraded && inventory[i].Type == ItemType.InkCloth)
            {
                return i;
            }
        }

        for (int i = 0; i < inventory.Count; i++)
        {
            if (!inventory[i].IsUpgraded)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>
    /// 共用獲得道具協程（平手獎勵／未來事件與菁英掉落皆可呼叫）：
    /// 背包未滿時直接收下；已達 4/4 上限時彈出 ItemOverflowPanel 讓玩家選「放棄(+4金)」或「賣出舊道具並替換」。
    /// </summary>
    public IEnumerator GrantItemWithOverflowCheckCoroutine(ItemInstance newItem)
    {
        if (newItem == null)
        {
            yield break;
        }

        if (inventory.Count < maxInventorySize)
        {
            TryAddItem(newItem);
            uiManager?.UpdatePhaseMsg($"獲得新道具：【{newItem.GetDisplayName()}】！");
            yield return new WaitForSeconds(abilityResolveDelay);
            yield break;
        }

        if (itemOverflowPanel == null)
        {
            ModifyGold(+fallbackGoldReward);
            uiManager?.UpdatePhaseMsg($"背包已滿，【{newItem.GetDisplayName()}】自動折換為 +{fallbackGoldReward} 金幣！");
            yield return new WaitForSeconds(abilityResolveDelay);
            yield break;
        }

        pendingOverflowItem = newItem;
        if (overflowNewItemText != null)
        {
            overflowNewItemText.text =
                $"背包已滿（{inventory.Count}/{maxInventorySize}）！獲得新道具：【{newItem.GetDisplayName()}】\n" +
                $"{newItem.GetDescription()}\n請選擇「放棄新道具（+{fallbackGoldReward} 金）」，或點選現有道具賣出並替換：";
        }

        if (overflowReplaceButtons != null && overflowReplaceTexts != null)
        {
            int btnCount = Mathf.Min(overflowReplaceButtons.Length, overflowReplaceTexts.Length);
            for (int i = 0; i < btnCount; i++)
            {
                bool hasOld = i < inventory.Count;
                if (overflowReplaceButtons[i] != null)
                {
                    overflowReplaceButtons[i].gameObject.SetActive(hasOld);
                    overflowReplaceButtons[i].interactable = hasOld;
                }

                if (hasOld && overflowReplaceTexts[i] != null)
                {
                    ItemInstance oldItem = inventory[i];
                    overflowReplaceTexts[i].text = $"替換：{oldItem.GetDisplayName()}（賣出 +{oldItem.GetSellPrice()} 金）";
                }
            }
        }

        isWaitingForOverflowChoice = true;
        SetItemOverflowPanelVisible(true);
        yield return new WaitUntil(() => !isWaitingForOverflowChoice);
        SetItemOverflowPanelVisible(false);
        yield return new WaitForSeconds(abilityResolveDelay);
    }

    private void OnOverflowAbandonClicked()
    {
        if (!isWaitingForOverflowChoice)
        {
            return;
        }

        string skippedName = pendingOverflowItem != null ? pendingOverflowItem.GetDisplayName() : "新道具";
        pendingOverflowItem = null;
        ModifyGold(+fallbackGoldReward);
        uiManager?.UpdatePhaseMsg($"已放棄【{skippedName}】，獲得 +{fallbackGoldReward} 金幣！");
        isWaitingForOverflowChoice = false;
    }

    private void OnOverflowReplaceClicked(int slotIdx)
    {
        if (!isWaitingForOverflowChoice || pendingOverflowItem == null)
        {
            return;
        }

        if (slotIdx < 0 || slotIdx >= inventory.Count)
        {
            return;
        }

        ItemInstance oldItem = inventory[slotIdx];
        int sellGold = oldItem.GetSellPrice();
        string oldName = oldItem.GetDisplayName();
        string newName = pendingOverflowItem.GetDisplayName();

        inventory[slotIdx] = pendingOverflowItem;
        pendingOverflowItem = null;
        ModifyGold(+sellGold);
        RefreshItemBarUI();
        uiManager?.UpdatePhaseMsg($"賣出【{oldName}】（+{sellGold} 金），收下【{newName}】！");
        isWaitingForOverflowChoice = false;
    }

    private void SetItemOverflowPanelVisible(bool visible)
    {
        if (itemOverflowPanel != null)
        {
            itemOverflowPanel.SetActive(visible);
        }
    }

    private static string GetTieBonusShortLabel(TieBonusType bonus)
    {
        return bonus switch
        {
            TieBonusType.Heal2OrGold4 => "贏回 2 血（滿血 +4 金）",
            TieBonusType.RandomItem => "贏拿隨機道具",
            TieBonusType.UpgradeItemOrGold4 => "贏強化 1 件道具（滿級 +4 金）",
            _ => string.Empty
        };
    }

    private bool HasAnyInkedPlayerHandCard()
    {
        for (int i = 0; i < playerHandInked.Length && i < playerHand.Count; i++)
        {
            if (playerHandInked[i]) return true;
        }
        return false;
    }

    private bool HasAnyInkedCardOnBoardOrHand()
    {
        return HasAnyInkedCommunityCard() || HasAnyInkedPlayerHandCard();
    }

    private bool HasAnyInkedCommunityCard()
    {
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (!communitySlots[i].IsRemoved && communitySlots[i].IsInked)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 墨第 3 次相遇能力【偽相】：
    /// 從剩餘牌堆中為每個仍沾墨汁的公開牌尋找最能幫墨湊出三條、其次對子的牌。
    /// 保底規則：若牌堆已空或找不到能湊成三條／對子的牌，保留原沾墨牌不替換，不拋出例外。
    /// </summary>
    private int ExecuteInkFalseVisage(List<ICardView> outReplacedViews = null)
    {
        if (dealerDeck == null || dealerDeck.RemainingCount <= 0)
        {
            return 0;
        }

        List<Card> remainingPool = dealerDeck.DrawCards(dealerDeck.RemainingCount);
        int replacedCount = 0;

        for (int i = 0; i < communitySlots.Length; i++)
        {
            CommunitySlot slot = communitySlots[i];
            if (slot.IsRemoved || !slot.IsInked || slot.IsSealed)
            {
                continue;
            }

            if (remainingPool.Count == 0)
            {
                break;
            }

            // 統計目前墨手牌 + 其餘已知（非移除、非待替換墨汁）公開牌的各點數出現次數
            Dictionary<Rank, int> rankCounts = new Dictionary<Rank, int>();
            foreach (Card c in bossHand)
            {
                IncrementRankCount(rankCounts, c.Rank);
            }

            for (int j = 0; j < communitySlots.Length; j++)
            {
                if (j == i) continue;
                CommunitySlot other = communitySlots[j];
                if (!other.IsRemoved && !other.IsInked && other.Card != null)
                {
                    IncrementRankCount(rankCounts, other.Card.Rank);
                }
            }

            Card chosen = PickBestFalseVisageCard(remainingPool, rankCounts);
            if (chosen == null)
            {
                // 保底：找不到能湊三條／對子的牌，保留原沾墨牌不替換
                continue;
            }

            remainingPool.Remove(chosen);
            slot.Card = chosen;
            slot.IsInked = false;
            RefreshCommunityCardUI(i);
            ICardView cv = GetCommunityCardView(i);
            if (cv != null) outReplacedViews?.Add(cv);
            replacedCount++;
        }

        return replacedCount;
    }

    private Card PickBestFalseVisageCard(List<Card> pool, Dictionary<Rank, int> currentCounts)
    {
        if (pool == null || pool.Count == 0)
        {
            return null;
        }

        // 優先 1：能湊成三條（目前已有 2 張同點數）且點數最大
        Card bestTrips = pool
            .Where(c => currentCounts.TryGetValue(c.Rank, out int count) && count == 2)
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();

        if (bestTrips != null)
        {
            return bestTrips;
        }

        // 優先 2：與墨手牌湊成對子（優先匹配 Boss 手牌）且點數最大
        HashSet<Rank> bossHoleRanks = new HashSet<Rank>(bossHand.Select(c => c.Rank));
        Card bestHolePair = pool
            .Where(c => bossHoleRanks.Contains(c.Rank))
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();

        if (bestHolePair != null)
        {
            return bestHolePair;
        }

        // 優先 3：與場上其他公開牌湊成對子；若皆找不到則回傳 null 保留原牌
        return pool
            .Where(c => currentCounts.TryGetValue(c.Rank, out int count) && count >= 1)
            .OrderByDescending(c => (int)c.Rank)
            .FirstOrDefault();
    }

    private static void IncrementRankCount(Dictionary<Rank, int> counts, Rank rank)
    {
        if (counts.ContainsKey(rank))
        {
            counts[rank]++;
        }
        else
        {
            counts[rank] = 1;
        }
    }

    private void GrantStoryInkCloth()
    {
        ItemInstance inkCloth = new ItemInstance(ItemType.InkCloth, isUpgraded: false);

        // 劇情關鍵道具必給：若背包已達 4/4 上限，暫時允許溢出至 5 件並優先插在索引 0，
        // 確保 4 格戰鬥道具欄一定點得到擦拭布；用掉或賣掉後自動縮回上限 4。
        if (inventory.Count >= maxInventorySize)
        {
            inventory.Insert(0, inkCloth);
        }
        else
        {
            inventory.Add(inkCloth);
        }

        RefreshItemBarUI();
        OnInkClothGranted?.Invoke();
    }

    private void ClearTemporaryCopyCards()
    {
        for (int i = 0; i < communitySlots.Length; i++)
        {
            if (communitySlots[i].IsTemporaryCopy)
            {
                communitySlots[i].IsTemporaryCopy = false;
                communitySlots[i].IsRemoved = true;
                communitySlots[i].Card = null;
                RefreshCommunityCardUI(i);
            }
        }
    }

    private string BuildIntentAndAltarSummary()
    {
        EnemyProfile foe = currentEnemy ?? GetEnemyProfile(EnemyCategory.Boss, inkEncounterCount);
        List<string> lines = new List<string> { foe.GetAbilitySummary() };

        if (!string.IsNullOrEmpty(currentBossTellText))
        {
            lines.Add(currentBossTellText);
        }

        List<string> statusTags = new List<string>();

        if (forbidHighCardWin) statusTags.Add("須兩對以上獲勝");
        if (hasForbiddenItemType) statusTags.Add($"禁用[{ItemData.GetName(forbiddenItemType)}]");
        if (refillItemsOnBattleStart) statusTags.Add("開戰+1道具");
        if (remainingBossAbilityBlocks > 0) statusTags.Add($"阻擋能力剩 {remainingBossAbilityBlocks} 次");
        if (hasDebtCollectorCurse) statusTags.Add("債主追殺(敵傷+1)");
        if (hasSpiritSightBlessing) statusTags.Add("靈視(首手窺牌)");
        if (hasHallucinationCurse) statusTags.Add("致幻(首手沾墨)");
        if (activeBattleTempBlankCards > 0) statusTags.Add($"碎鏡廢牌×{activeBattleTempBlankCards}");

        if (statusTags.Count > 0)
        {
            lines.Add($"【狀態】{string.Join("｜", statusTags)}");
        }

        return string.Join("\n", lines);
    }

    private static string GetInkEncounterAbilitySummary(int encounter)
    {
        return encounter switch
        {
            1 => "墨的能力：【墨蝕】發牌時隨機蓋住 2 張公開牌。",
            2 => "墨的能力：【墨蝕】蓋住 2 張公開牌 ＋【追視】鎖定 1 張可見公開牌。",
            _ => "墨的能力：【墨蝕】＋【追視】＋【偽相】開牌前將墨汁牌替換為對墨有利的牌！"
        };
    }

    private static void ShuffleList<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private void StopBattleRoutineIfRunning()
    {
        if (battleRoutine != null)
        {
            StopCoroutine(battleRoutine);
            battleRoutine = null;
        }

        if (itemPresentationRoutine != null)
        {
            StopCoroutine(itemPresentationRoutine);
            itemPresentationRoutine = null;
        }

        isPresenting = false;
    }

    #region Presentation Demo Hotkey Helpers (F8 / F9)

    /// <summary>
    /// [F8] 戰鬥中演示補給／一擊斬殺：補滿玩家命火、+15 金、敵方血量壓至 1 HP（若已 <= 1 則維持 1）並即時刷新戰鬥 UI。
    /// </summary>
    public void ApplyDemoBattleCheat()
    {
        playerHP = maxPlayerHP;
        ModifyGold(15);

        if (bossHP > 1)
        {
            bossHP = 1;
        }
        else if (bossHP < 1)
        {
            bossHP = 1;
        }

        RefreshTopBar();
        uiManager?.UpdateBossHP(bossHP, bossMaxHP);
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
        OnEnemyHealthChanged?.Invoke(bossHP, bossMaxHP, true);
        RefreshBattleInspector();
        Debug.Log($"[DemoHotkey F8] 戰鬥演示補給：玩家 {playerHP}/{maxPlayerHP} HP、金幣 {gold}、敵方 {bossHP}/{bossMaxHP} HP。");
    }

    /// <summary>
    /// [F8] 非戰鬥（地圖／地點）演示補給：補滿玩家命火、+20 金並刷新頂部 HUD。
    /// </summary>
    public void ApplyDemoOutOfBattleSupply()
    {
        playerHP = maxPlayerHP;
        ModifyGold(20);
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
        Debug.Log($"[DemoHotkey F8] 地圖／地點演示補給：玩家 {playerHP}/{maxPlayerHP} HP、金幣 {gold}。");
    }

    /// <summary>
    /// [F9] 在 StartMenu 直接初始化新局資料（跳過序章與一般開局流程，專供一鍵跳轉第 10 步使用）。
    /// </summary>
    public void PrepareNewRunWithoutStartingMapForDemo()
    {
        AbortCurrentBattleAndClosePopupsForDemo();
        ClearPausedRunState();
        HasActiveRun = true;

        maxPlayerHP = defaultMaxPlayerHP;
        playerHP = maxPlayerHP;
        gold = 0;
        inkEncounterCount = 1;
        hasDroppedInkCloth = false;
        blacksmithUpgradeCount = 0;
        blacksmithRemoveCount = 0;
        blacksmithEnchantCount = 0;
        InitializeMasterPlayerDeck();

        forbidHighCardWin = false;
        hasForbiddenItemType = false;
        blockBossAbilityCount = 0;
        refillItemsOnBattleStart = false;

        hasDebtCollectorCurse = false;
        hasSpiritSightBlessing = false;
        hasHallucinationCurse = false;
        nextBattleTempBlankCards = 0;
        nextBattleEnemyBonusHP = 0;
        activeBattleTempBlankCards = 0;
        tookBattleDamageThisRun = false;
        brokeMaxDamageRecordThisRun = false;
        currentStepIndex = 1;
        totalStepsInArea = 10;
        EnsureDefaultEnemyProfiles();

        inventory.Clear();
        AddRandomStartingItems();
        ResetItemTargetState();
        RefreshTopBar();
        RefreshItemBarUI();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        OnHandRaisedStateChanged?.Invoke(false);
    }

    /// <summary>
    /// [F9] 安全收尾目前可能開啟中的戰鬥、演出協程、平手／溢出／選牌彈窗與序章，避免殘留與操作鎖死。
    /// </summary>
    public void AbortCurrentBattleAndClosePopupsForDemo()
    {
        StopBattleRoutineIfRunning();

        if (BattlePresenter != null)
        {
            BattlePresenter.AbortAllPresentationsForDemo();
        }
        else if (battlePresenterSource != null)
        {
            battlePresenterSource.StopAllCoroutines();
        }

        isResolvingShowdown = false;
        isPlayerTurn = false;
        isPresenting = false;
        isWaitingForTieDecision = false;
        isWaitingForOverflowChoice = false;
        pendingOverflowItem = null;
        pendingNextHandTieBonus = TieBonusType.None;
        activeTieBonusThisHand = TieBonusType.None;
        activeBattleTempBlankCards = 0;

        SetTieDecisionPanelVisible(false);
        SetItemOverflowPanelVisible(false);
        ResetItemTargetState();
        uiManager?.CloseAllOverlaysForDemoJump();
    }

    /// <summary>
    /// [F9] 整理第 10 步終戰「墨」演示狀態：安全收尾、補滿命火、+20 金，並透過既有安全機制補入「墨的擦拭布」。
    /// </summary>
    public void PrepareFinalBossDemoState()
    {
        AbortCurrentBattleAndClosePopupsForDemo();
        ClearPausedRunState();
        HasActiveRun = true;
        EnsureDefaultEnemyProfiles();

        playerHP = maxPlayerHP;
        ModifyGold(20);
        inkEncounterCount = TotalEncounters;

        bool hasInkCloth = false;
        for (int i = 0; i < inventory.Count; i++)
        {
            if (inventory[i] != null && inventory[i].Type == ItemType.InkCloth)
            {
                hasInkCloth = true;
                break;
            }
        }

        if (!hasInkCloth)
        {
            hasDroppedInkCloth = true;
            GrantStoryInkCloth();
        }

        RefreshTopBar();
        RefreshItemBarUI();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        OnHandRaisedStateChanged?.Invoke(false);
        Debug.Log($"[DemoHotkey F9] 已整備終戰狀態：玩家 {playerHP}/{maxPlayerHP} HP、金幣 {gold}、背包含墨的擦拭布。");
    }

    #endregion

    #region Lobby Return & In-Memory Pause / Resume (Scheme B)

    public void MarkRunEnded()
    {
        HasActiveRun = false;
        ClearPausedRunState();
    }

    public void ClearPausedRunState()
    {
        HasPausedRun = false;
        pausedVisiblePanels.Clear();
    }

    /// <summary>
    /// 勝利／失敗結算畫面按下「返回大廳」：徹底收尾協程、清除局內與暫停狀態、關閉所有浮層並切回主選單即時刷新戰績。
    /// </summary>
    public void ReturnToLobby()
    {
        AbortCurrentBattleAndClosePopupsForDemo();
        MarkRunEnded();
        uiManager?.ShowStartMenu();
    }

    /// <summary>
    /// 檢查目前是否允許暫停返回大廳（嚴格阻擋演出中、對話中、結算橫幅、選牌彈窗或滿包溢出期）。
    /// </summary>
    public bool CanPauseToLobby(out string blockReason)
    {
        blockReason = string.Empty;

        if (!HasActiveRun || uiManager == null)
        {
            return false;
        }

        if (uiManager.IsStartMenuActive || uiManager.IsResultActive || uiManager.IsPrologueActive)
        {
            return false;
        }

        bool presenterBusy = BattlePresenter != null && BattlePresenter.IsBlockingInteraction;
        if (isPresenting ||
            isResolvingShowdown ||
            battleRoutine != null ||
            itemPresentationRoutine != null ||
            presenterBusy ||
            isWaitingForTieDecision ||
            isWaitingForOverflowChoice ||
            targetMode != ItemTargetMode.None ||
            uiManager.HasBlockingPickerOpen)
        {
            blockReason = "演出或選擇進行中，請稍候再返回大廳";
            return false;
        }

        return true;
    }

    /// <summary>
    /// 方案 B：記憶體暫停目前牌局返回主選單（保留全部血量、雙牌堆、地圖、背包與牌面資料）。
    /// </summary>
    public bool PauseRunToLobby()
    {
        if (!CanPauseToLobby(out string blockReason))
        {
            if (!string.IsNullOrEmpty(blockReason))
            {
                OnCornerFeedbackRequested?.Invoke(blockReason);
            }
            return false;
        }

        uiManager.HideRulesPopup();
        uiManager.HideAchievementsPanel();
        uiManager.HideConfirmNewRunDialog();
        uiManager.SnapshotAndHideInRunPanels(pausedVisiblePanels);

        HasPausedRun = true;
        uiManager.ShowStartMenu();
        return true;
    }

    /// <summary>
    /// 從主選單恢復先前暫停的牌局：還原快照面板並即時同步牌背外觀與戰鬥 UI。
    /// </summary>
    public void ResumePausedRun()
    {
        if (!HasPausedRun || uiManager == null)
        {
            return;
        }

        uiManager.RestoreInRunPanelsFromSnapshot(pausedVisiblePanels);
        pausedVisiblePanels.Clear();
        HasPausedRun = false;

        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        if (uiManager.IsBattleActive)
        {
            SyncAllCardBackStyles();
            OnEnemyHealthChanged?.Invoke(bossHP, bossMaxHP, false);
            OnHandRaisedStateChanged?.Invoke(isRaisedThisHand);
            OnBattleEnemyEntered?.Invoke(currentEnemy, inkEncounterCount);
            OnInventoryChanged?.Invoke(inventory);
            UpdateInteractionStates();
            RefreshBattleInspector();
        }
    }

    private void SyncAllCardBackStyles()
    {
        CardBackStyle style = AchievementManager.GetSelectedCardBack();
        if (bossCardUIs != null)
        {
            for (int i = 0; i < bossCardUIs.Length; i++) bossCardUIs[i]?.ApplyCardBackStyle(style);
        }
        if (communityCardUIs != null)
        {
            for (int i = 0; i < communityCardUIs.Length; i++) communityCardUIs[i]?.ApplyCardBackStyle(style);
        }
        if (playerCardUIs != null)
        {
            for (int i = 0; i < playerCardUIs.Length; i++) playerCardUIs[i]?.ApplyCardBackStyle(style);
        }
        if (bossCard3Ds != null)
        {
            for (int i = 0; i < bossCard3Ds.Length; i++) bossCard3Ds[i]?.ApplyCardBackStyle(style);
        }
        if (communityCard3Ds != null)
        {
            for (int i = 0; i < communityCard3Ds.Length; i++) communityCard3Ds[i]?.ApplyCardBackStyle(style);
        }
        if (playerCard3Ds != null)
        {
            for (int i = 0; i < playerCard3Ds.Length; i++) playerCard3Ds[i]?.ApplyCardBackStyle(style);
        }
    }

    #endregion

    #region Battle Inspector Panel (Hover & Anti-Leak Logic)

    public void NotifyInspectHoverEnter(InspectTargetKind kind, int index)
    {
        hoveredInspectKind = kind;
        hoveredInspectIndex = index;
        OnInspectHoverChanged?.Invoke(kind, index);
        RefreshBattleInspector();
    }

    public void NotifyInspectHoverExit(InspectTargetKind kind, int index)
    {
        if (hoveredInspectKind == kind && hoveredInspectIndex == index)
        {
            hoveredInspectKind = InspectTargetKind.None;
            hoveredInspectIndex = -1;
            OnInspectHoverChanged?.Invoke(InspectTargetKind.None, -1);
            RefreshBattleInspector();
        }
    }

    public void RefreshBattleInspector()
    {
        BattleInspectorPanelController inspector = uiManager != null ? uiManager.BattleInspector : null;
        if (inspector == null)
        {
            return;
        }

        // 狀態 1：滑鼠懸停於背包道具格（呼叫純資料介面 ShowItemInfo）
        if (hoveredInspectKind == InspectTargetKind.InventorySlot &&
            hoveredInspectIndex >= 0 &&
            hoveredInspectIndex < inventory.Count)
        {
            ItemInstance item = inventory[hoveredInspectIndex];
            inspector.ShowItemInfo(ItemData.FromInstance(item), item.IsUpgraded, item.GetSellPrice());
            return;
        }

        // 狀態 2：滑鼠懸停於場上或手牌（呼叫純資料介面 ShowCardInfo；蓋牌／沾墨牌雙重防洩漏絕不傳入內部 Card）
        if (hoveredInspectKind == InspectTargetKind.BossCard ||
            hoveredInspectKind == InspectTargetKind.CommunityCard ||
            hoveredInspectKind == InspectTargetKind.PlayerCard)
        {
            ICardView view = GetCardViewByInspectTarget(hoveredInspectKind, hoveredInspectIndex);
            if (view != null)
            {
                bool safeToExpose = !view.IsRemoved && view.IsFaceUp && !view.IsInked;
                Card exposedCard = safeToExpose ? view.CurrentCard : null;
                inspector.ShowCardInfo(
                    card: exposedCard,
                    isFaceUp: view.IsRemoved ? true : view.IsFaceUp,
                    isInked: view.IsRemoved ? false : view.IsInked,
                    isLocked: view.IsLocked,
                    isSealed: view.IsSealed);
                return;
            }
        }

        // 狀態 3：未懸停任何物件（呼叫純資料介面 ShowDefaultOverview）
        EnemyProfile foe = currentEnemy ?? GetEnemyProfile(EnemyCategory.Boss, inkEncounterCount);
        List<string> activeStates = new List<string>();
        if (forbidHighCardWin) activeStates.Add("• 祭壇詛咒：須兩對以上獲勝");
        if (hasForbiddenItemType) activeStates.Add($"• 祭壇詛咒：禁用【{ItemData.GetName(forbiddenItemType)}】");
        if (refillItemsOnBattleStart) activeStates.Add("• 祭壇祝福：每戰開局 +1 道具");
        if (remainingBossAbilityBlocks > 0) activeStates.Add($"• 祭壇祝福：阻擋敵方能力（剩 {remainingBossAbilityBlocks} 次）");
        if (hasDebtCollectorCurse) activeStates.Add("• 【債主追殺】敵方勝出傷害 +1 HP");
        if (hasSpiritSightBlessing) activeStates.Add("• 【靈視】每戰首手自動偷看 1 敵牌");
        if (hasHallucinationCurse) activeStates.Add("• 【致幻】每戰首手己方 1 手牌沾墨");
        if (activeBattleTempBlankCards > 0) activeStates.Add($"• 碎鏡廢牌：本戰混入 {activeBattleTempBlankCards} 張");
        if (soulPactBonusDamageThisHand > 0) activeStates.Add($"• 【噬魂籌碼】本手勝方傷害 +{soulPactBonusDamageThisHand} HP，封鎖開牌前能力");

        string statusSummary = activeStates.Count > 0 ? string.Join("\n", activeStates) : "• 無特殊狀態";
        int remainingHandDeck = currentHandPlayerDeck != null ? currentHandPlayerDeck.RemainingCount : masterPlayerDeck.Count;
        inspector.ShowDefaultOverview(foe, statusSummary, masterPlayerDeck.Count, remainingHandDeck);
    }

    private ICardView GetCardViewByInspectTarget(InspectTargetKind kind, int index)
    {
        return kind switch
        {
            InspectTargetKind.BossCard => GetBossCardView(index),
            InspectTargetKind.CommunityCard => GetCommunityCardView(index),
            InspectTargetKind.PlayerCard => GetPlayerCardView(index),
            _ => null
        };
    }

#if UNITY_EDITOR
    #region Editor-Only F12 Quick Item Testing Helpers

    public void DebugGrantItemForTesting(ItemType type, bool isUpgraded)
    {
        ItemInstance item = new ItemInstance(type, isUpgraded);
        if (inventory.Count >= maxInventorySize)
        {
            inventory[inventory.Count - 1] = item;
        }
        else
        {
            inventory.Add(item);
        }

        UpdateInteractionStates();
        uiManager?.UpdatePhaseMsg($"[F12 測試] 已發放【{item.GetDisplayName()}】至道具欄！");
    }

    public void DebugClearInventoryForTesting()
    {
        ResetItemTargetState();
        inventory.Clear();
        UpdateInteractionStates();
        uiManager?.UpdatePhaseMsg("[F12 測試] 已清空道具欄。");
    }

    public void DebugFillPlayerHpForTesting()
    {
        playerHP = maxPlayerHP;
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, false);
        uiManager?.UpdatePhaseMsg($"[F12 測試] 已補滿生命至 {playerHP}/{maxPlayerHP} HP。");
    }

    public void DebugSetPlayerHpForTesting(int targetHp)
    {
        playerHP = Mathf.Clamp(targetHp, 1, maxPlayerHP);
        RefreshTopBar();
        OnPlayerHealthChanged?.Invoke(playerHP, maxPlayerHP, true);
        uiManager?.UpdatePhaseMsg($"[F12 測試] 已將生命設為 {playerHP}/{maxPlayerHP} HP。");
    }

    #endregion
#endif

    #endregion

    #endregion
}
