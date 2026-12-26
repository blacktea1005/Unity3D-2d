using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 階段 6（步驟 20-B & 20-C）3D 戰鬥表現層控制器（100% 實作 IBattlePresenter，功能對齊 BattlePresenter2D）。
/// 1. 透過 Table3DLayoutRef 取得主鏡頭、牌堆錨點與燈光參照，零 GameObject.Find。
/// 2. 負責 3D 飛牌入場、平滑翻牌、能力震動、開牌懸念與共享結算橫幅（點畫面任意處關閉）。
/// 3. Update() 內建雙道防穿透射線（EventSystem.IsPointerOverGameObject ＋ 全覆蓋面板檢查），
///    懸停 3D 牌即時連動右側 BattleInspectorPanel（嚴守防洩漏規則），左鍵點擊觸發目標選取。
/// </summary>
public class BattlePresenter3D : MonoBehaviour, IBattlePresenter
{
    [Header("Core References")]
    [SerializeField] private UIManager uiManager;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private Table3DLayoutRef layoutRef;
    [SerializeField] private TableCandleSystem3D tableCandleSystem;
    [SerializeField] private BossInkPresence3D bossInkPresence;
    [SerializeField] private TableItemProps3D tableItemProps;
    [SerializeField] private Table3DCameraController cameraController;
    [SerializeField] private GameObject battlePanel;

    [Header("3D Cards (9 Slots, Matching GameManager)")]
    [SerializeField] private Card3D[] bossCards = new Card3D[2];
    [SerializeField] private Card3D[] communityCards = new Card3D[5];
    [SerializeField] private Card3D[] playerCards = new Card3D[2];

    [Header("Shared Overlay & Feedback References")]
    [SerializeField] private BossSubtitleBarController bossSubtitleBar;
    [SerializeField] private RectTransform playerHpFeedbackTarget;
    [SerializeField] private RectTransform bossHpFeedbackTarget;
    [SerializeField] private GameObject resolutionBannerOverlay;
    [SerializeField] private RectTransform resolutionBannerCard;
    [SerializeField] private Button resolutionFullScreenDismissButton;
    [SerializeField] private TMP_Text resolutionHeadlineText;
    [SerializeField] private TMP_Text resolutionDetailText;
    [SerializeField] private TMP_Text resolutionHintText;
    [SerializeField] private float resolutionAntiMisclickDelay = 0.25f;
    [SerializeField] private bool autoDismissResolution = false;
    [SerializeField] private float autoDismissDelay = 2.5f;
    [SerializeField] private Color winHeadlineColor = new Color(1.0f, 0.88f, 0.36f, 1f);
    [SerializeField] private Color loseHeadlineColor = new Color(0.95f, 0.32f, 0.34f, 1f);
    [SerializeField] private Color tieHeadlineColor = new Color(0.88f, 0.91f, 0.96f, 1f);

    [Header("Anti-Penetration Blocking Overlay Panels (Defense 2)")]
    [SerializeField] private GameObject[] blockingOverlayPanels = new GameObject[0];

    [Header("3D Timing Settings")]
    [SerializeField] [Min(0.1f)] private float speedMultiplier = 1f;
    [SerializeField] private float dealStepInterval = 0.055f;
    [SerializeField] private float flipStepInterval = 0.07f;
    [SerializeField] private float enemyAbilityDuration = 0.38f;
    [SerializeField] private float darkEyeRevealDuration = 0.35f;
    [SerializeField] private float itemUseDuration = 0.26f;
    [SerializeField] private float showdownRevealDuration = 0.35f;
    [SerializeField] private float resolutionDuration = 0.50f;
    [SerializeField] private float raycastMaxDistance = 20f;

    private bool isSequenceRunning;
    private bool resolutionDismissRequested;

    // 當前 3D 射線懸停快取（支援 3D 卡牌與 4 格桌前迷你道具擺件）
    private Card3D hoveredCard;
    private TableItemPropSlot3D hoveredPropSlot;
    private InspectTargetKind hoveredKind = InspectTargetKind.None;
    private int hoveredIndex = -1;
    private bool lastBattlePanelActive;
    private bool battleStateSyncedOnce;

    /// <summary>
    /// 供 GameManager.CanPauseToLobby() 檢查目前是否有進行中的 3D 演出、結算橫幅或 Boss 字幕條。
    /// </summary>
    public bool IsBlockingInteraction =>
        isSequenceRunning ||
        (resolutionBannerOverlay != null && resolutionBannerOverlay.activeSelf) ||
        (bossSubtitleBar != null && bossSubtitleBar.gameObject.activeSelf);

    private void Awake()
    {
        if (resolutionFullScreenDismissButton != null)
        {
            resolutionFullScreenDismissButton.onClick.AddListener(OnResolutionDismissClicked);
        }

        if (resolutionBannerOverlay != null)
        {
            resolutionBannerOverlay.SetActive(false);
        }
    }

    private bool subscribedToGameManager;

    private void OnEnable()
    {
        SubscribeCandleEvents();
    }

    private void Start()
    {
        SubscribeCandleEvents();
        TableCandleSystem3D candles = GetCandleSystem();
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (candles != null && gm != null)
        {
            candles.SyncPlayerHealth(gm.PlayerHP, gm.MaxPlayerHP, animateTransition: false);
            candles.SetRaisedState(false);
        }
    }

    private void OnDisable()
    {
        UnsubscribeCandleEvents();
    }

    private void OnDestroy()
    {
        UnsubscribeCandleEvents();
        if (resolutionFullScreenDismissButton != null)
        {
            resolutionFullScreenDismissButton.onClick.RemoveListener(OnResolutionDismissClicked);
        }
    }

    private TableCandleSystem3D GetCandleSystem()
    {
        if (tableCandleSystem != null) return tableCandleSystem;
        return layoutRef != null ? layoutRef.TableCandleSystem : null;
    }

    private BossInkPresence3D GetBossPresence()
    {
        if (bossInkPresence != null) return bossInkPresence;
        return layoutRef != null ? layoutRef.BossInkPresence : null;
    }

    private TableItemProps3D GetTableItemProps()
    {
        if (tableItemProps != null) return tableItemProps;
        return layoutRef != null ? layoutRef.TableItemProps : null;
    }

    private Table3DCameraController GetCameraController()
    {
        if (cameraController != null) return cameraController;
        return layoutRef != null ? layoutRef.CameraController : null;
    }

    private void SubscribeCandleEvents()
    {
        if (subscribedToGameManager) return;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm == null) return;

        gm.OnPlayerHealthChanged += HandlePlayerHealthChanged;
        gm.OnEnemyHealthChanged += HandleEnemyHealthChanged;
        gm.OnHandRaisedStateChanged += HandleHandRaisedStateChanged;
        gm.OnBattleEnemyEntered += HandleBattleEnemyEntered;
        gm.OnTrackingGazeLockedChanged += HandleTrackingGazeLockedChanged;
        gm.OnInventoryChanged += HandleInventoryChanged;
        gm.OnInspectHoverChanged += HandleInspectHoverChanged;
        gm.OnItemSlotConsumed += HandleItemSlotConsumed;
        subscribedToGameManager = true;
    }

    private void UnsubscribeCandleEvents()
    {
        if (!subscribedToGameManager) return;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        if (gm != null)
        {
            gm.OnPlayerHealthChanged -= HandlePlayerHealthChanged;
            gm.OnEnemyHealthChanged -= HandleEnemyHealthChanged;
            gm.OnHandRaisedStateChanged -= HandleHandRaisedStateChanged;
            gm.OnBattleEnemyEntered -= HandleBattleEnemyEntered;
            gm.OnTrackingGazeLockedChanged -= HandleTrackingGazeLockedChanged;
            gm.OnInventoryChanged -= HandleInventoryChanged;
            gm.OnInspectHoverChanged -= HandleInspectHoverChanged;
            gm.OnItemSlotConsumed -= HandleItemSlotConsumed;
        }
        subscribedToGameManager = false;
    }

    private void HandlePlayerHealthChanged(int currentHp, int maxHp, bool animateTransition)
    {
        GetCandleSystem()?.SyncPlayerHealth(currentHp, maxHp, animateTransition);
    }

    private void HandleEnemyHealthChanged(int currentHp, int maxHp, bool animateTransition)
    {
        GetCandleSystem()?.SyncEnemyHealth(currentHp, maxHp, animateTransition);
    }

    private void HandleHandRaisedStateChanged(bool isRaised)
    {
        GetCandleSystem()?.SetRaisedState(isRaised);
        if (isRaised && battlePanel != null && battlePanel.activeInHierarchy)
        {
            GetCameraController()?.PlayRaisePulse();
        }
    }

    private void HandleBattleEnemyEntered(EnemyProfile profile, int encounterStage)
    {
        bool inBattle = battlePanel != null && battlePanel.activeInHierarchy;
        GetBossPresence()?.SetEnemyPresentation(profile != null ? profile.enemyId : string.Empty, encounterStage, inBattle);
        GetCandleSystem()?.SetInBattleState(inBattle);
        SyncItemPropsNow(inBattle);
        if (inBattle)
        {
            AudioManager.Instance?.CrossfadeToBattleAmbient();
        }
    }

    private void SyncItemPropsNow(bool inBattle)
    {
        TableItemProps3D props = GetTableItemProps();
        if (props == null) return;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
        props.SyncInventory(gm != null ? gm.Inventory : null, inBattle);
    }

    private void HandleTrackingGazeLockedChanged(ICardView lockedView)
    {
        Transform target = lockedView is Component comp ? comp.transform : null;
        GetBossPresence()?.FocusOnCard(target);
    }

    private void HandleInventoryChanged(IReadOnlyList<ItemInstance> inventory)
    {
        bool inBattle = battlePanel != null && battlePanel.activeInHierarchy;
        GetTableItemProps()?.SyncInventory(inventory, inBattle);
    }

    private void HandleInspectHoverChanged(InspectTargetKind kind, int index)
    {
        // 2D → 3D 聯動：僅當不是來自 3D 擺件自身時，轉發左下 2D 道具按鈕懸停至對應 3D 擺件
        if (hoveredPropSlot != null) return;
        TableItemProps3D props = GetTableItemProps();
        if (props == null) return;

        if (kind == InspectTargetKind.InventorySlot && index >= 0)
            props.Set2DHoveredSlot(index);
        else
            props.Set2DHoveredSlot(-1);
    }

    private void HandleItemSlotConsumed(int slotIndex)
    {
        GetTableItemProps()?.PlayConsumeAnimation(slotIndex);
    }

    private void SyncBattleVisibilityStates()
    {
        bool active = battlePanel != null && battlePanel.activeInHierarchy;
        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;

        if (!battleStateSyncedOnce || active != lastBattlePanelActive)
        {
            battleStateSyncedOnce = true;
            lastBattlePanelActive = active;

            GetCandleSystem()?.SetInBattleState(active);

            EnemyProfile foe = gm != null ? gm.CurrentEnemy : null;
            int stage = gm != null ? gm.InkEncounterCount : 1;
            GetBossPresence()?.SetEnemyPresentation(foe != null ? foe.enemyId : string.Empty, stage, active);
            GetTableItemProps()?.SyncInventory(gm != null ? gm.Inventory : null, active);
            return;
        }

        // 自癒同步防呆：戰鬥期間若 3D 擺件顯示數與背包實際持有數不一致（且非消耗動畫期間），立即強制同步
        if (active && gm != null)
        {
            TableItemProps3D props = GetTableItemProps();
            if (props != null && !props.IsAnySlotConsuming)
            {
                int slotCapacity = props.PropSlots != null ? props.PropSlots.Length : 4;
                int expected = gm.Inventory != null ? Mathf.Min(gm.Inventory.Count, slotCapacity) : 0;
                if (props.ActivePropCount != expected)
                {
                    props.SyncInventory(gm.Inventory, true);
                }
            }
        }
    }

    private void Update()
    {
        SyncBattleVisibilityStates();
        Update3DCardRaycast();
    }

    private void OnResolutionDismissClicked()
    {
        resolutionDismissRequested = true;
    }

    public void AbortAllPresentationsForDemo()
    {
        StopAllCoroutines();
        isSequenceRunning = false;
        resolutionDismissRequested = false;
        ClearHoveredCard();

        RestoreAllCardsToHomePose();

        if (resolutionBannerOverlay != null)
        {
            resolutionBannerOverlay.SetActive(false);
        }

        if (bossSubtitleBar != null)
        {
            bossSubtitleBar.StopAllCoroutines();
            bossSubtitleBar.gameObject.SetActive(false);
        }

        GetCandleSystem()?.SetRaisedState(false);
        GetBossPresence()?.FocusOnCard(null);
        GetCameraController()?.ResetOffsetsImmediate();
    }

    #region Two-Layer Anti-Penetration 3D Raycast

    private void Update3DCardRaycast()
    {
        // 第一道防線：滑鼠位於任何可阻擋射線的 2D UI 元件上 -> 立刻清除 3D 懸停並結束
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            ClearHoveredCard();
            return;
        }

        // 第二道防線：僅在 BattlePanel 啟用、非結算橫幅／字幕阻擋、且所有覆蓋型面板皆關閉時才允許 3D 射線
        if (!CanPerform3DCardRaycast())
        {
            ClearHoveredCard();
            return;
        }

        Camera cam = GetActive3DCamera();
        if (cam == null)
        {
            ClearHoveredCard();
            return;
        }

        if (!TryGetPointerScreenPosition(out Vector2 screenPos))
        {
            ClearHoveredCard();
            return;
        }

        Ray ray = cam.ScreenPointToRay(screenPos);
        Card3D hitCard = null;
        TableItemPropSlot3D hitProp = null;

        if (Physics.Raycast(ray, out RaycastHit hit, raycastMaxDistance) && hit.collider != null)
        {
            hitCard = hit.collider.GetComponentInParent<Card3D>();
            if (hitCard == null)
            {
                hitProp = hit.collider.GetComponentInParent<TableItemPropSlot3D>();
            }
        }

        if (hitCard != null && hitCard.IsRemoved)
        {
            hitCard = null;
        }

        if (hitProp != null && !hitProp.HasItem)
        {
            hitProp = null;
        }

        if (hitCard != hoveredCard || hitProp != hoveredPropSlot)
        {
            SetHoveredTarget(hitCard, hitProp);
        }

        if (WasLeftMouseClickedThisFrame())
        {
            if (hoveredCard != null)
            {
                hoveredCard.TriggerClick();
            }
            else if (hoveredPropSlot != null && hoveredPropSlot.HasItem)
            {
                GameManager gm = gameManager != null ? gameManager : GameManager.Instance;
                gm?.TriggerItemSlotFrom3D(hoveredPropSlot.SlotIndex);
            }
        }
    }

    private bool CanPerform3DCardRaycast()
    {
        if (battlePanel == null || !battlePanel.activeInHierarchy)
        {
            return false;
        }

        if (IsBlockingInteraction)
        {
            return false;
        }

        // 防誤觸保護：玩家按住右鍵 / W 抬頭環顧時暫停 3D 卡牌與道具射線
        Table3DCameraController camCtrl = GetCameraController();
        if (camCtrl != null && camCtrl.IsLookingUp)
        {
            return false;
        }

        if (blockingOverlayPanels != null)
        {
            for (int i = 0; i < blockingOverlayPanels.Length; i++)
            {
                GameObject overlay = blockingOverlayPanels[i];
                if (overlay != null && overlay.activeInHierarchy)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private void SetHoveredTarget(Card3D newCard, TableItemPropSlot3D newProp)
    {
        if (hoveredCard != null && hoveredCard != newCard)
        {
            hoveredCard.SetHovered(false);
        }

        if (hoveredPropSlot != null && hoveredPropSlot != newProp)
        {
            hoveredPropSlot.SetHovered(false);
        }

        InspectTargetKind prevKind = hoveredKind;
        int prevIndex = hoveredIndex;

        hoveredCard = newCard;
        hoveredPropSlot = newProp;
        hoveredKind = InspectTargetKind.None;
        hoveredIndex = -1;

        GameManager gm = gameManager != null ? gameManager : GameManager.Instance;

        if (hoveredCard == null && hoveredPropSlot == null)
        {
            GetTableItemProps()?.Set3DHoveredSlot(-1);
            if (prevKind != InspectTargetKind.None && gm != null)
            {
                gm.NotifyInspectHoverExit(prevKind, prevIndex);
            }
            return;
        }

        if (hoveredPropSlot != null)
        {
            hoveredKind = InspectTargetKind.InventorySlot;
            hoveredIndex = hoveredPropSlot.SlotIndex;
            GetTableItemProps()?.Set3DHoveredSlot(hoveredPropSlot.SlotIndex);
            gm?.NotifyInspectHoverEnter(hoveredKind, hoveredIndex);
            return;
        }

        GetTableItemProps()?.Set3DHoveredSlot(-1);
        hoveredCard.SetHovered(true);
        ResolveCardInspectTarget(hoveredCard, out hoveredKind, out hoveredIndex);

        if (hoveredKind != InspectTargetKind.None && gm != null)
        {
            gm.NotifyInspectHoverEnter(hoveredKind, hoveredIndex);
        }
        else if (uiManager != null && uiManager.BattleInspector != null)
        {
            // 防洩漏回退保護：未公開或沾墨牌絕不傳入內部 Card
            bool safeToExpose = !hoveredCard.IsRemoved && hoveredCard.IsFaceUp && !hoveredCard.IsInked;
            uiManager.BattleInspector.ShowCardInfo(
                card: safeToExpose ? hoveredCard.CurrentCard : null,
                isFaceUp: hoveredCard.IsRemoved ? true : hoveredCard.IsFaceUp,
                isInked: hoveredCard.IsRemoved ? false : hoveredCard.IsInked,
                isLocked: hoveredCard.IsLocked,
                isSealed: hoveredCard.IsSealed);
        }
    }

    private void ClearHoveredCard()
    {
        if (hoveredCard != null || hoveredPropSlot != null || hoveredKind != InspectTargetKind.None)
        {
            SetHoveredTarget(null, null);
        }
    }

    private void ResolveCardInspectTarget(Card3D card, out InspectTargetKind kind, out int index)
    {
        if (bossCards != null)
        {
            for (int i = 0; i < bossCards.Length; i++)
            {
                if (bossCards[i] == card) { kind = InspectTargetKind.BossCard; index = i; return; }
            }
        }

        if (communityCards != null)
        {
            for (int i = 0; i < communityCards.Length; i++)
            {
                if (communityCards[i] == card) { kind = InspectTargetKind.CommunityCard; index = i; return; }
            }
        }

        if (playerCards != null)
        {
            for (int i = 0; i < playerCards.Length; i++)
            {
                if (playerCards[i] == card) { kind = InspectTargetKind.PlayerCard; index = i; return; }
            }
        }

        kind = InspectTargetKind.None;
        index = -1;
    }

    private Camera GetActive3DCamera()
    {
        if (layoutRef != null && layoutRef.MainCamera != null)
        {
            return layoutRef.MainCamera;
        }
        return Camera.main;
    }

    #endregion

    #region IBattlePresenter Implementation

    private float Scaled(float baseSeconds)
    {
        return baseSeconds / Mathf.Max(0.1f, speedMultiplier);
    }

    private IEnumerator AcquirePresentationSlot()
    {
        while (isSequenceRunning)
        {
            yield return null;
        }
        isSequenceRunning = true;
    }

    public IEnumerator PlayBossIntroSequence(EnemyProfile profile, int playerHP, int bossHP)
    {
        if (bossSubtitleBar == null || profile == null || !profile.HasIntroDialogue)
        {
            yield break;
        }

        ClearHoveredCard();
        yield return AcquirePresentationSlot();
        try
        {
            yield return StartCoroutine(bossSubtitleBar.PlaySubtitleSequence(profile, playerHP, bossHP));
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayDealSequence(List<ICardView> playerViews, List<ICardView> communityViews, List<ICardView> enemyViews)
    {
        ClearHoveredCard();
        GetCameraController()?.SetShowdownPushActive(false);
        SyncItemPropsNow(battlePanel != null && battlePanel.activeInHierarchy);
        yield return AcquirePresentationSlot();
        try
        {
            List<ICardView> ordered = new List<ICardView>(9);
            if (playerViews != null) ordered.AddRange(playerViews);
            if (communityViews != null) ordered.AddRange(communityViews);
            if (enemyViews != null) ordered.AddRange(enemyViews);

            Vector3 deckPos = (layoutRef != null && layoutRef.DeckAnchor != null)
                ? layoutRef.DeckAnchor.position + Vector3.up * 0.045f
                : new Vector3(0.80f, 0.83f, 0.44f);

            float stepDelay = Scaled(dealStepInterval);
            float maxWait = 0f;

            for (int i = 0; i < ordered.Count; i++)
            {
                if (ordered[i] is Card3D card3D)
                {
                    Transform anchor = ResolveAnchorForCard(card3D);
                    Vector3 targetPos = anchor != null ? anchor.position : card3D.transform.position;
                    Quaternion targetRot = anchor != null ? anchor.rotation : card3D.transform.rotation;

                    float delay = i * stepDelay;
                    card3D.PlayDealFrom(deckPos, targetPos, targetRot, delay);
                    maxWait = Mathf.Max(maxWait, delay + 0.30f);
                }
            }

            if (maxWait > 0f)
            {
                yield return new WaitForSeconds(maxWait);
            }
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayFlipCardsSequence(List<ICardView> viewsToFlip)
    {
        if (viewsToFlip == null || viewsToFlip.Count == 0)
        {
            yield break;
        }

        yield return AcquirePresentationSlot();
        try
        {
            float step = Scaled(flipStepInterval);
            Coroutine lastFlip = null;

            for (int i = 0; i < viewsToFlip.Count; i++)
            {
                ICardView view = viewsToFlip[i];
                if (view == null || view.IsInked || view.IsRemoved) continue;

                lastFlip = StartCoroutine(view.PlayFlipAnimation(true));
                yield return new WaitForSeconds(step);
            }

            if (lastFlip != null)
            {
                yield return lastFlip;
            }
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayEnemyAbilitySequence(string abilityName, List<ICardView> affectedViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            // Boss 發動能力時鏡頭極短暫微抬頭（約 5°、0.35s）並播放潑墨音效
            GetCameraController()?.PlayBossGlance();
            AudioManager.Instance?.PlayInkSplash();

            float duration = Scaled(enemyAbilityDuration);
            if (affectedViews != null)
            {
                for (int i = 0; i < affectedViews.Count; i++)
                {
                    if (affectedViews[i] is Card3D c3d)
                    {
                        StartCoroutine(ShakeCard3DCoroutine(c3d, 0.016f, duration * 0.85f));
                    }
                }
            }

            yield return new WaitForSeconds(duration);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayDarkEyeRevealSequence(List<ICardView> revealedEnemyViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            float duration = Scaled(darkEyeRevealDuration);
            if (revealedEnemyViews != null)
            {
                for (int i = 0; i < revealedEnemyViews.Count; i++)
                {
                    ICardView view = revealedEnemyViews[i];
                    if (view == null) continue;
                    yield return StartCoroutine(view.PlayFlipAnimation(true));
                }
            }

            yield return new WaitForSeconds(duration * 0.55f);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayItemUseSequence(ItemData item, List<ICardView> targetViews, string message)
    {
        yield return AcquirePresentationSlot();
        try
        {
            if (!string.IsNullOrEmpty(message))
            {
                uiManager?.UpdatePhaseMsg(message);
            }

            float duration = Scaled(itemUseDuration);
            if (targetViews != null)
            {
                for (int i = 0; i < targetViews.Count; i++)
                {
                    if (targetViews[i] is Card3D c3d)
                    {
                        StartCoroutine(HopCard3DCoroutine(c3d, 0.045f, duration * 0.85f));
                    }
                }
            }

            yield return new WaitForSeconds(duration);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayShowdownRevealSequence(List<ICardView> enemyViews)
    {
        ClearHoveredCard();
        GetCameraController()?.SetShowdownPushActive(true);
        yield return AcquirePresentationSlot();
        try
        {
            float duration = Scaled(showdownRevealDuration);
            yield return new WaitForSeconds(duration * 0.30f);

            if (enemyViews != null)
            {
                for (int i = 0; i < enemyViews.Count; i++)
                {
                    ICardView view = enemyViews[i];
                    if (view == null) continue;
                    if (!view.IsFaceUp)
                    {
                        yield return StartCoroutine(view.PlayFlipAnimation(true));
                    }
                }
            }

            yield return new WaitForSeconds(duration * 0.55f);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    public IEnumerator PlayResolutionSequence(
        bool isPlayerWin,
        bool isTie,
        int finalDamage,
        string critLabel,
        List<string> enchantmentLogs,
        int playerHP,
        int enemyHP,
        string headlineOverride = null,
        string detailOverride = null)
    {
        ClearHoveredCard();
        yield return AcquirePresentationSlot();
        try
        {
            float duration = Scaled(resolutionDuration);

            // 1. 血量條回饋、開牌重音與 3D 電影微運鏡（開牌推鏡／暴擊微震／受傷震鏡）
            Table3DCameraController camCtrl = GetCameraController();
            if (!isTie && finalDamage > 0)
            {
                bool isCrit = isPlayerWin && !string.IsNullOrEmpty(critLabel);
                if (string.IsNullOrWhiteSpace(headlineOverride))
                {
                    bool isHeavyShowdown = isCrit || finalDamage >= 4;
                    AudioManager.Instance?.PlayShowdownBoom(isHeavyShowdown);
                }
                if (isPlayerWin)
                {
                    bool isHeavyHit = isCrit || finalDamage >= 4;
                    if (isHeavyHit)
                    {
                        camCtrl?.PlayShowdownFocus(isCrit);
                        camCtrl?.PlayShake(isCrit ? 1.20f : 0.85f, isCrit ? 0.25f : 0.20f);
                    }
                    else
                    {
                        camCtrl?.PlayShake(0.50f, 0.16f);
                    }
                }
                else
                {
                    float hitIntensity = Mathf.Clamp(0.45f + finalDamage * 0.14f, 0.45f, 1.15f);
                    camCtrl?.PlayShake(hitIntensity, finalDamage >= 4 ? 0.22f : 0.17f);
                }

                RectTransform hitTarget = isPlayerWin ? bossHpFeedbackTarget : playerHpFeedbackTarget;
                if (hitTarget != null)
                {
                    float strength = !string.IsNullOrEmpty(critLabel) ? 14f : 9f;
                    StartCoroutine(ShakeRectCoroutine(hitTarget, strength, duration * 0.7f));
                }
            }

            if (resolutionBannerOverlay == null)
            {
                yield return new WaitForSeconds(duration);
                yield break;
            }

            // 2. 填入大字主標與副標明細
            if (resolutionHeadlineText != null)
            {
                string headline = !string.IsNullOrWhiteSpace(headlineOverride)
                    ? headlineOverride
                    : (isTie
                        ? "雙方平手！不扣血"
                        : (isPlayerWin
                            ? (string.IsNullOrEmpty(critLabel) ? $"對手 -{finalDamage} HP！" : $"對手 -{finalDamage} HP！（{critLabel}）")
                            : $"你 -{finalDamage} HP"));
                resolutionHeadlineText.text = headline;
                resolutionHeadlineText.color = isTie ? tieHeadlineColor : (isPlayerWin ? winHeadlineColor : loseHeadlineColor);
            }

            if (resolutionDetailText != null)
            {
                if (!string.IsNullOrWhiteSpace(detailOverride))
                {
                    resolutionDetailText.text = detailOverride;
                }
                else
                {
                    string logStr = (enchantmentLogs != null && enchantmentLogs.Count > 0)
                        ? string.Join("｜", enchantmentLogs)
                        : $"目前血量：你 {playerHP} HP ／ 對手 {enemyHP} HP";
                    resolutionDetailText.text = logStr;
                }
            }

            if (resolutionHintText != null)
            {
                resolutionHintText.text = "點擊畫面任意處或按空白鍵繼續";
            }

            // 3. 顯示全螢幕結算橫幅並播放彈性放大動畫
            resolutionDismissRequested = false;
            resolutionBannerOverlay.SetActive(true);
            resolutionBannerOverlay.transform.SetAsLastSibling();

            if (resolutionBannerCard != null)
            {
                StartCoroutine(ElasticPopCoroutine(resolutionBannerCard, 0.85f, 1.05f, 0.15f));
            }

            // 4. 防誤觸保護（0.25s）
            float guardTime = Mathf.Max(0f, resolutionAntiMisclickDelay);
            float guardElapsed = 0f;
            while (guardElapsed < guardTime)
            {
                guardElapsed += Time.deltaTime;
                resolutionDismissRequested = false;
                yield return null;
            }

            // 5. 等待玩家點擊畫面任意處或按空白鍵／Enter 關閉
            resolutionDismissRequested = false;
            float waitElapsed = 0f;
            while (!resolutionDismissRequested && !IsDismissKeyPressedThisFrame())
            {
                if (autoDismissResolution)
                {
                    waitElapsed += Time.deltaTime;
                    if (waitElapsed >= autoDismissDelay)
                    {
                        break;
                    }
                }
                yield return null;
            }

            resolutionDismissRequested = false;
            resolutionBannerOverlay.SetActive(false);
        }
        finally
        {
            isSequenceRunning = false;
        }
    }

    #endregion

    #region 3D Helpers & Dual Input System Wrappers

    private Transform ResolveAnchorForCard(Card3D card)
    {
        if (layoutRef == null || card == null) return null;

        if (bossCards != null && layoutRef.BossCardAnchors != null)
        {
            for (int i = 0; i < bossCards.Length && i < layoutRef.BossCardAnchors.Length; i++)
                if (bossCards[i] == card) return layoutRef.BossCardAnchors[i];
        }

        if (communityCards != null && layoutRef.CommunityCardAnchors != null)
        {
            for (int i = 0; i < communityCards.Length && i < layoutRef.CommunityCardAnchors.Length; i++)
                if (communityCards[i] == card) return layoutRef.CommunityCardAnchors[i];
        }

        if (playerCards != null && layoutRef.PlayerCardAnchors != null)
        {
            for (int i = 0; i < playerCards.Length && i < layoutRef.PlayerCardAnchors.Length; i++)
                if (playerCards[i] == card) return layoutRef.PlayerCardAnchors[i];
        }

        return null;
    }

    private void RestoreAllCardsToHomePose()
    {
        RestoreGroup(bossCards);
        RestoreGroup(communityCards);
        RestoreGroup(playerCards);
    }

    private static void RestoreGroup(Card3D[] group)
    {
        if (group == null) return;
        for (int i = 0; i < group.Length; i++)
        {
            group[i]?.RestoreHomePoseImmediate();
        }
    }

    private static IEnumerator ShakeCard3DCoroutine(Card3D card, float amplitude, float duration)
    {
        if (card == null || duration <= 0.001f) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (card == null) yield break;
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float offsetX = Mathf.Sin(elapsed * 58f) * amplitude * damper;
            card.SetShakeOffset(new Vector3(offsetX, 0f, 0f));
            yield return null;
        }

        if (card != null)
        {
            card.SetShakeOffset(Vector3.zero);
        }
    }

    private static IEnumerator HopCard3DCoroutine(Card3D card, float height, float duration)
    {
        if (card == null || duration <= 0.001f) yield break;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (card == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float lift = Mathf.Sin(t * Mathf.PI) * height;
            card.SetShakeOffset(new Vector3(0f, lift, 0f));
            yield return null;
        }

        if (card != null)
        {
            card.SetShakeOffset(Vector3.zero);
        }
    }

    private static IEnumerator ElasticPopCoroutine(RectTransform target, float startScale, float overshootScale, float duration)
    {
        if (target == null || duration <= 0.001f) yield break;

        Vector3 baseScale = Vector3.one;
        float part1 = duration * 0.6f;
        float part2 = duration * 0.4f;
        float elapsed = 0f;

        while (elapsed < part1)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / part1);
            target.localScale = baseScale * Mathf.Lerp(startScale, overshootScale, t);
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < part2)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / part2);
            target.localScale = baseScale * Mathf.Lerp(overshootScale, 1f, t);
            yield return null;
        }

        if (target != null) target.localScale = baseScale;
    }

    private static IEnumerator ShakeRectCoroutine(RectTransform target, float amplitudePx, float duration)
    {
        if (target == null || duration <= 0.001f) yield break;

        Vector2 orig = target.anchoredPosition;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            if (target == null) yield break;
            elapsed += Time.deltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float offsetX = Mathf.Sin(elapsed * 55f) * amplitudePx * damper;
            target.anchoredPosition = orig + new Vector2(offsetX, 0f);
            yield return null;
        }

        if (target != null) target.anchoredPosition = orig;
    }

    private static bool TryGetPointerScreenPosition(out Vector2 screenPos)
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            screenPos = mouse.position.ReadValue();
            return true;
        }
        screenPos = Vector2.zero;
        return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
        screenPos = Input.mousePosition;
        return true;
#else
        screenPos = Vector2.zero;
        return false;
#endif
    }

    private static bool WasLeftMouseClickedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private static bool IsDismissKeyPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            return kb.spaceKey.wasPressedThisFrame ||
                   kb.enterKey.wasPressedThisFrame ||
                   kb.numpadEnterKey.wasPressedThisFrame;
        }
        return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space) ||
               Input.GetKeyDown(KeyCode.Return) ||
               Input.GetKeyDown(KeyCode.KeypadEnter);
#else
        return false;
#endif
    }

    #endregion
}
