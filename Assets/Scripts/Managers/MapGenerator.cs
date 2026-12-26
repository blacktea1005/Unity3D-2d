using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MapGenerator : MonoBehaviour
{
    public enum MapNodeKind
    {
        Boss1,
        Boss2,
        Boss3,
        MobInkedApprentice,
        EliteInkEyeOverseer,
        Shop,
        Blacksmith,
        Altar,
        Oasis,
        UnknownEvent
    }

    private readonly struct StepDefinition
    {
        public readonly string ShortTag;
        public readonly string TitleHint;
        public readonly MapNodeKind[] Options;
        public readonly bool IsBossStep;
        public readonly bool IsEliteStep;

        public StepDefinition(string shortTag, string titleHint, MapNodeKind[] options, bool isBoss = false, bool isElite = false)
        {
            ShortTag = shortTag;
            TitleHint = titleHint;
            Options = options;
            IsBossStep = isBoss;
            IsEliteStep = isElite;
        }
    }

    [Header("Core References")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private LocationManager locationManager;
    [SerializeField] private UIManager uiManager;

    [Header("Ink-Scroll Connected Map References")]
    [SerializeField] private RectTransform mapNodesContainer;
    [SerializeField] private MapPathVisualController mapPathVisualController;
    [SerializeField] private GameObject mapNodeBtnPrefab;
    [SerializeField] private TMP_Text mapTitleText;
    [SerializeField] private TMP_Text mapHoverHintText;

    [Header("Legacy Fallback References (Hidden in Scroll Mode)")]
    [SerializeField] private Transform floorColumnsRow;
    [SerializeField] private GameObject mapProgressBarRoot;
    [SerializeField] private Image[] progressStepBgs = new Image[10];
    [SerializeField] private TMP_Text[] progressStepTexts = new TMP_Text[10];

    [Header("StartMenu & Result Buttons")]
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button[] additionalStartButtons;
    [SerializeField] private Button restartButton;

    [Header("Map Mode (Dev Toggle)")]
    [SerializeField] private bool useShortMvpMap = false;
    public bool UseShortMvpMap => useShortMvpMap;

    [Header("Connected Graph Visual Settings")]
    [SerializeField] private Vector2 graphNodeBaseSize = new Vector2(106f, 106f);
    [SerializeField] private float jitterX = 12f;
    [SerializeField] private float jitterY = 16f;
    [SerializeField] private Color shopIconColor = new Color(0.90f, 0.72f, 0.30f, 1f);
    [SerializeField] private Color blacksmithIconColor = new Color(0.87f, 0.48f, 0.23f, 1f);
    [SerializeField] private Color altarIconColor = new Color(0.72f, 0.27f, 0.53f, 1f);
    [SerializeField] private Color oasisIconColor = new Color(0.18f, 0.62f, 0.43f, 1f);
    [SerializeField] private Color eventIconColor = new Color(0.42f, 0.49f, 0.91f, 1f);
    [SerializeField] private Color mobIconColor = new Color(0.76f, 0.33f, 0.30f, 1f);
    [SerializeField] private Color eliteIconColor = new Color(0.61f, 0.35f, 0.84f, 1f);
    [SerializeField] private Color bossIconColor = new Color(0.72f, 0.20f, 0.33f, 1f);

    private const string DefaultHoverHint = "將游標移至任意節點預覽詳情，點擊金色高亮節點前進";

    // 正式版第一區域「染墨前廳」10 步路線（玩法規則完全維持不變）
    private static readonly StepDefinition[] FullArea1Route =
    {
        new StepDefinition("1 墨1",   "初入染墨前廳：迎戰墨（第 1 戰）", new[] { MapNodeKind.Boss1 }, isBoss: true),
        new StepDefinition("2 分岔",  "選擇路線（商店 / 未知事件）",     new[] { MapNodeKind.Shop, MapNodeKind.UnknownEvent }),
        new StepDefinition("3 學徒",  "前方強敵：迎戰【沾墨學徒】",       new[] { MapNodeKind.MobInkedApprentice }),
        new StepDefinition("4 分岔",  "選擇路線（鐵匠 / 祭壇 / 綠洲）",   new[] { MapNodeKind.Blacksmith, MapNodeKind.Altar, MapNodeKind.Oasis }),
        new StepDefinition("5 墨2",   "中繼決戰：迎戰【墨・第 2 戰】",    new[] { MapNodeKind.Boss2 }, isBoss: true),
        new StepDefinition("6 分岔",  "選擇路線（商店 / 鐵匠 / 未知事件）", new[] { MapNodeKind.Shop, MapNodeKind.Blacksmith, MapNodeKind.UnknownEvent }),
        new StepDefinition("7 監場",  "菁英攔路：迎戰【墨眼監場】",       new[] { MapNodeKind.EliteInkEyeOverseer }, isElite: true),
        new StepDefinition("8 分岔",  "選擇路線（祭壇 / 綠洲 / 未知事件）", new[] { MapNodeKind.Altar, MapNodeKind.Oasis, MapNodeKind.UnknownEvent }),
        new StepDefinition("9 前哨",  "戰前前哨站：最後整備",             new[] { MapNodeKind.Shop, MapNodeKind.Blacksmith, MapNodeKind.Oasis }),
        new StepDefinition("10 墨3",  "區域最終戰：迎戰【墨・第 3 戰】",  new[] { MapNodeKind.Boss3 }, isBoss: true)
    };

    // 開發測試用短版 5 步路線（Inspector 勾選 useShortMvpMap = true 時啟用）
    private static readonly StepDefinition[] ShortMvpRoute =
    {
        new StepDefinition("1 墨1",  "測試短版：墨・第 1 戰",       new[] { MapNodeKind.Boss1 }, isBoss: true),
        new StepDefinition("2 整備", "測試短版：選擇地點",          new[] { MapNodeKind.Shop, MapNodeKind.Blacksmith, MapNodeKind.UnknownEvent }),
        new StepDefinition("3 墨2",  "測試短版：墨・第 2 戰",       new[] { MapNodeKind.Boss2 }, isBoss: true),
        new StepDefinition("4 整備", "測試短版：選擇地點",          new[] { MapNodeKind.Altar, MapNodeKind.Oasis, MapNodeKind.UnknownEvent }),
        new StepDefinition("5 墨3",  "測試短版：墨・第 3 戰",       new[] { MapNodeKind.Boss3 }, isBoss: true)
    };

    private bool subscribedToGameManager;
    private int currentStepIndex = 1; // 1-based
    private int runLayoutSeed = 1005;

    // 紀錄本局每步實際選擇的節點索引（0-based，對應 route[step].Options[optionIdx]）
    private readonly List<int> visitedNodeHistory = new List<int>(10);

    private StepDefinition[] ActiveRoute => useShortMvpMap ? ShortMvpRoute : FullArea1Route;

    private void Awake()
    {
        BindMenuButtons();
    }

    private void Start()
    {
        SubscribeGameManagerEvents();
    }

    private void OnDestroy()
    {
        UnbindMenuButtons();

        GameManager gm = GetGameManager();
        if (subscribedToGameManager && gm != null)
        {
            gm.OnRunStartedEvent -= HandleRunStarted;
            gm.OnStepCompletedEvent -= HandleStepCompleted;
            gm.OnBossDefeatedEvent -= HandleLegacyBossDefeated;
            subscribedToGameManager = false;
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

    private void SubscribeGameManagerEvents()
    {
        GameManager gm = GetGameManager();
        if (gm != null && !subscribedToGameManager)
        {
            gm.OnRunStartedEvent += HandleRunStarted;
            gm.OnStepCompletedEvent += HandleStepCompleted;
            gm.OnBossDefeatedEvent += HandleLegacyBossDefeated;
            subscribedToGameManager = true;
        }
    }

    private void BindMenuButtons()
    {
        if (startGameButton != null)
        {
            startGameButton.onClick.AddListener(OnStartGameClicked);
        }

        if (additionalStartButtons != null)
        {
            for (int i = 0; i < additionalStartButtons.Length; i++)
            {
                if (additionalStartButtons[i] != null)
                {
                    additionalStartButtons[i].onClick.AddListener(OnStartGameClicked);
                }
            }
        }

        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }
    }

    private void UnbindMenuButtons()
    {
        if (startGameButton != null)
        {
            startGameButton.onClick.RemoveListener(OnStartGameClicked);
        }

        if (additionalStartButtons != null)
        {
            for (int i = 0; i < additionalStartButtons.Length; i++)
            {
                if (additionalStartButtons[i] != null)
                {
                    additionalStartButtons[i].onClick.RemoveListener(OnStartGameClicked);
                }
            }
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(OnRestartClicked);
        }
    }

    /// <summary>
    /// 主選單點擊「坐上牌桌 / 開啟新局」：若目前有暫停中的牌局則先跳出覆蓋確認視窗，否則直接開啟新局。
    /// </summary>
    public void OnStartGameClicked()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm == null)
        {
            return;
        }

        UIManager ui = GetUIManager();
        if (ui != null && ui.IsSitDownTransitioning)
        {
            return;
        }

        if (gm.HasPausedRun && ui != null)
        {
            ui.ShowConfirmNewRunDialog(() => ui.PlaySitDownTransition(() => gm.StartNewRun()));
            return;
        }

        if (ui != null)
        {
            ui.PlaySitDownTransition(() => gm.StartNewRun());
            return;
        }

        gm.StartNewRun();
    }

    /// <summary>
    /// 結算畫面點擊重新開始：直接開啟全新一輪「染墨前廳」。
    /// </summary>
    public void OnRestartClicked()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.StartNewRun();
        }
    }

    /// <summary>
    /// [F9] 報告演示專用：一鍵安全跳轉至第 10 步終戰「墨」，將第 1～9 步設為已通過並補齊合理金色連線軌跡。
    /// </summary>
    public void JumpToFinalBossStepForDemo()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm == null)
        {
            return;
        }

        UIManager ui = GetUIManager();
        if (ui != null && ui.IsStartMenuActive)
        {
            gm.PrepareNewRunWithoutStartingMapForDemo();
            locationManager?.ResetRunEvents();
            runLayoutSeed = UnityEngine.Random.Range(1, int.MaxValue);
        }

        // 若正停留在事件／商店／鐵匠等地點，先停止任何潛在協程並由 GameManager 統一收尾
        if (locationManager != null)
        {
            locationManager.StopAllCoroutines();
        }

        gm.PrepareFinalBossDemoState();

        StepDefinition[] route = ActiveRoute;
        int finalStep = route.Length;
        currentStepIndex = finalStep;

        // 填入第 1～(finalStep-1) 步的合法節點歷史，確保金色已走過實線與「下一步可前往」虛線皆正確繪製不越界
        int requiredHistoryCount = Mathf.Max(0, finalStep - 1);
        while (visitedNodeHistory.Count > requiredHistoryCount)
        {
            visitedNodeHistory.RemoveAt(visitedNodeHistory.Count - 1);
        }

        for (int s = 0; s < requiredHistoryCount; s++)
        {
            int optionCount = route[s].Options != null ? route[s].Options.Length : 1;
            int safeOptionIdx = s < visitedNodeHistory.Count
                ? Mathf.Clamp(visitedNodeHistory[s], 0, Mathf.Max(0, optionCount - 1))
                : 0;

            if (s < visitedNodeHistory.Count)
            {
                visitedNodeHistory[s] = safeOptionIdx;
            }
            else
            {
                visitedNodeHistory.Add(safeOptionIdx);
            }
        }

        gm.SetMapProgress(currentStepIndex, finalStep, recordCareerStep: false);
        ShowCurrentStepOnMap();
    }

    private void HandleRunStarted()
    {
        locationManager?.ResetRunEvents();
        currentStepIndex = 1;
        visitedNodeHistory.Clear();
        // 每局固定一次隨機種子，戰鬥後返回地圖保持同一組有機錯位不亂跳
        runLayoutSeed = UnityEngine.Random.Range(1, int.MaxValue);

        GameManager gm = GetGameManager();
        if (gm == null) return;

        StepDefinition[] route = ActiveRoute;
        // 先設定 TopBar 進度為第 1 步，但尚未開戰前不寫入 BestStepReached（待玩家手動點第 1 步才寫入）
        gm.SetMapProgress(1, route.Length, recordCareerStep: false);

        UIManager ui = GetUIManager();
        if (ui != null && ui.Prologue != null && ui.Prologue.ShouldPlayPrologue())
        {
            ui.HideAllMainPanels();
            ui.Prologue.PlayPrologue(ShowCurrentStepOnMap);
        }
        else
        {
            ShowCurrentStepOnMap();
        }
    }

    private void HandleStepCompleted()
    {
        StepDefinition[] route = ActiveRoute;
        currentStepIndex++;

        if (currentStepIndex > route.Length)
        {
            GetGameManager()?.MarkRunEnded();
            GetUIManager()?.ShowResult(true, $"已突破第一區域：{GameManager.Area1Name}！");
            return;
        }

        GetGameManager()?.SetMapProgress(currentStepIndex, route.Length);
        ShowCurrentStepOnMap();
    }

    private void HandleLegacyBossDefeated(int _)
    {
        // 由 OnStepCompletedEvent 統一驅動，不重複觸發
    }

    public void ShowCurrentStepOnMap()
    {
        StepDefinition[] route = ActiveRoute;
        int totalSteps = route.Length;
        int activeStepZeroBased = Mathf.Clamp(currentStepIndex - 1, 0, totalSteps - 1);

        UIManager ui = GetUIManager();
        ui?.ShowMap();

        if (mapTitleText != null)
        {
            mapTitleText.text = (currentStepIndex == 1 && visitedNodeHistory.Count == 0)
                ? $"{GameManager.Area1Name}｜{totalSteps} 步路線（起點：第 1 / {totalSteps} 步）"
                : $"{GameManager.Area1Name}｜{totalSteps} 步路線（進度：第 {currentStepIndex} / {totalSteps} 步）";
        }

        SetHoverHint(DefaultHoverHint);

        if (floorColumnsRow != null) floorColumnsRow.gameObject.SetActive(false);
        if (mapProgressBarRoot != null) mapProgressBarRoot.SetActive(false);

        if (mapNodesContainer == null || mapNodeBtnPrefab == null)
        {
            Debug.LogWarning("[MapGenerator] mapNodesContainer 或 mapNodeBtnPrefab 尚未於 Inspector 綁定！");
            return;
        }

        ClearExistingNodes();
        mapPathVisualController?.ClearLines();

        // 1. 計算全部步數的有機節點座標（固定 runLayoutSeed）
        Vector2[][] nodePositions = ComputeOrganicNodePositions(route);

        // 2. 先於底層繪製所有路徑連線（MapLines_Container 永遠在節點下方）
        if (mapPathVisualController != null)
        {
            int completedSteps = activeStepZeroBased; // 已完成的步數（0..completedSteps-1）
            for (int s = 0; s < totalSteps - 1; s++)
            {
                StepDefinition currDef = route[s];
                StepDefinition nextDef = route[s + 1];
                float startTrim = (currDef.IsBossStep ? graphNodeBaseSize.x * 1.22f : graphNodeBaseSize.x) * 0.5f + 5f;
                float endTrim = (nextDef.IsBossStep ? graphNodeBaseSize.x * 1.22f : graphNodeBaseSize.x) * 0.5f + 5f;

                int chosenCurr = s < visitedNodeHistory.Count ? visitedNodeHistory[s] : -1;
                int chosenNext = (s + 1) < visitedNodeHistory.Count ? visitedNodeHistory[s + 1] : -1;

                for (int i = 0; i < currDef.Options.Length; i++)
                {
                    for (int j = 0; j < nextDef.Options.Length; j++)
                    {
                        MapEdgeState edgeState;
                        if (s < completedSteps - 1)
                        {
                            edgeState = (i == chosenCurr && j == chosenNext)
                                ? MapEdgeState.Traversed
                                : MapEdgeState.Missed;
                        }
                        else if (s == completedSteps - 1)
                        {
                            edgeState = (i == chosenCurr)
                                ? MapEdgeState.NextAvailable
                                : MapEdgeState.Missed;
                        }
                        else
                        {
                            edgeState = MapEdgeState.Future;
                        }

                        mapPathVisualController.DrawEdge(nodePositions[s][i], nodePositions[s + 1][j], startTrim, endTrim, edgeState);
                    }
                }
            }
        }

        // 3. 生成所有步數節點並套用四態視覺與 Boss 1.28x 放大
        for (int s = 0; s < totalSteps; s++)
        {
            StepDefinition stepDef = route[s];
            int chosenAtStep = s < visitedNodeHistory.Count ? visitedNodeHistory[s] : -1;

            for (int optIdx = 0; optIdx < stepDef.Options.Length; optIdx++)
            {
                MapNodeKind kind = stepDef.Options[optIdx];
                MapNodeState nodeState;

                if (s < activeStepZeroBased)
                {
                    nodeState = (optIdx == chosenAtStep) ? MapNodeState.Cleared : MapNodeState.Missed;
                }
                else if (s == activeStepZeroBased)
                {
                    nodeState = MapNodeState.Available;
                }
                else
                {
                    nodeState = MapNodeState.Future;
                }

                SpawnGraphNode(s, optIdx, kind, stepDef.IsBossStep, nodeState, nodePositions[s][optIdx]);
            }
        }
    }

    private Vector2[][] ComputeOrganicNodePositions(StepDefinition[] route)
    {
        int totalSteps = route.Length;
        Vector2[][] positions = new Vector2[totalSteps][];

        float usableWidth = mapNodesContainer.rect.width > 200f ? mapNodesContainer.rect.width : 1640f;
        float usableHeight = mapNodesContainer.rect.height > 200f ? mapNodesContainer.rect.height : 590f;

        float marginX = Mathf.Max(84f, graphNodeBaseSize.x * 0.78f);
        float leftX = -usableWidth * 0.5f + marginX;
        float rightX = usableWidth * 0.5f - marginX;
        float stepX = totalSteps > 1 ? (rightX - leftX) / (totalSteps - 1) : 0f;

        float halfHeightUsable = Mathf.Max(140f, usableHeight * 0.5f - graphNodeBaseSize.y * 0.65f);
        System.Random rng = new System.Random(runLayoutSeed);

        for (int s = 0; s < totalSteps; s++)
        {
            int count = route[s].Options.Length;
            positions[s] = new Vector2[count];
            float baseX = totalSteps > 1 ? leftX + stepX * s : 0f;
            bool isEndpoint = (s == 0 || s == totalSteps - 1);

            for (int i = 0; i < count; i++)
            {
                float baseY;
                if (count == 1)
                {
                    baseY = 0f;
                }
                else if (count == 2)
                {
                    float offset = Mathf.Min(126f, halfHeightUsable * 0.62f);
                    baseY = i == 0 ? offset : -offset;
                }
                else
                {
                    float spread = Mathf.Min(190f, halfHeightUsable * 0.90f);
                    float t = count > 1 ? (float)i / (count - 1) : 0.5f; // 0 -> top, 1 -> bottom
                    baseY = Mathf.Lerp(spread, -spread, t);
                }

                float dx = isEndpoint ? 0f : (float)(rng.NextDouble() * 2.0 - 1.0) * jitterX;
                float dy = isEndpoint ? 0f : (float)(rng.NextDouble() * 2.0 - 1.0) * jitterY;

                positions[s][i] = new Vector2(baseX + dx, baseY + dy);
            }

            // 確保同層多節點具固定有機錯位且彼此絕不重疊
            if (count > 1)
            {
                float minSpacingY = graphNodeBaseSize.y + 18f;
                for (int i = 1; i < count; i++)
                {
                    float upperY = positions[s][i - 1].y;
                    float currentY = positions[s][i].y;
                    if (upperY - currentY < minSpacingY)
                    {
                        positions[s][i].y = upperY - minSpacingY;
                    }
                }
            }
        }

        return positions;
    }

    private void SpawnGraphNode(
        int stepZeroBased,
        int optionIndex,
        MapNodeKind kind,
        bool isBoss,
        MapNodeState state,
        Vector2 anchoredPos)
    {
        GameObject nodeObj = Instantiate(mapNodeBtnPrefab, mapNodesContainer);
        nodeObj.name = $"MapNode_S{stepZeroBased + 1}_{optionIndex}_{kind}";

        RectTransform rt = nodeObj.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
        }

        MapNodeVisual visual = nodeObj.GetComponent<MapNodeVisual>();
        if (visual == null)
        {
            visual = nodeObj.AddComponent<MapNodeVisual>();
        }

        int capturedOptionIdx = optionIndex;
        MapNodeKind capturedKind = kind;
        string stateTag = state switch
        {
            MapNodeState.Available => "【可前往】",
            MapNodeState.Cleared => "【已通關】",
            MapNodeState.Missed => "【已錯過】",
            _ => "【前方節點】"
        };

        visual.Initialize(
            state: state,
            isBoss: isBoss,
            typeAccentColor: GetNodeColor(kind),
            shortLabel: GetShortNodeLabel(kind, stepZeroBased + 1),
            previewDescription: $"{stateTag} 第 {stepZeroBased + 1} 步｜{GetNodePreviewText(kind)}",
            baseNodeSize: graphNodeBaseSize,
            hoverEnterCallback: SetHoverHint,
            hoverExitCallback: () => SetHoverHint(DefaultHoverHint),
            onClickCallback: () => OnAvailableNodeClicked(capturedOptionIdx, capturedKind),
            typeFillColor: GetNodeFillColor(kind),
            iconSymbol: GetNodeSymbol(kind));
    }

    private void OnAvailableNodeClicked(int optionIndex, MapNodeKind kind)
    {
        int stepZeroBased = currentStepIndex - 1;
        while (visitedNodeHistory.Count <= stepZeroBased)
        {
            visitedNodeHistory.Add(0);
        }
        visitedNodeHistory[stepZeroBased] = optionIndex;

        // 玩家實際踏入該步時紀錄最高進度（第 1 步起算）
        CareerStats.RecordStepReached(currentStepIndex);
        ExecuteMapNode(kind);
    }

    private void SetHoverHint(string text)
    {
        if (mapHoverHintText != null)
        {
            mapHoverHintText.text = string.IsNullOrEmpty(text) ? DefaultHoverHint : text;
        }
    }

    private void ClearExistingNodes()
    {
        if (mapNodesContainer == null) return;

        for (int i = mapNodesContainer.childCount - 1; i >= 0; i--)
        {
            Destroy(mapNodesContainer.GetChild(i).gameObject);
        }
    }

    private void ExecuteMapNode(MapNodeKind kind)
    {
        GameManager gm = GetGameManager();
        int total = ActiveRoute.Length;

        switch (kind)
        {
            case MapNodeKind.Boss1:
                gm?.StartBattle(gm.GetEnemyProfile(EnemyCategory.Boss, 1), currentStepIndex, total);
                break;

            case MapNodeKind.Boss2:
                gm?.StartBattle(gm.GetEnemyProfile(EnemyCategory.Boss, 2), currentStepIndex, total);
                break;

            case MapNodeKind.Boss3:
                gm?.StartBattle(gm.GetEnemyProfile(EnemyCategory.Boss, 3), currentStepIndex, total);
                break;

            case MapNodeKind.MobInkedApprentice:
                gm?.StartBattle(gm.GetEnemyProfile(EnemyCategory.Mob), currentStepIndex, total);
                break;

            case MapNodeKind.EliteInkEyeOverseer:
                gm?.StartBattle(gm.GetEnemyProfile(EnemyCategory.Elite), currentStepIndex, total);
                break;

            case MapNodeKind.Shop:
                locationManager?.EnterLocation(LocationType.Shop);
                break;

            case MapNodeKind.Blacksmith:
                locationManager?.EnterLocation(LocationType.Blacksmith);
                break;

            case MapNodeKind.Altar:
                locationManager?.EnterLocation(LocationType.Altar);
                break;

            case MapNodeKind.Oasis:
                locationManager?.EnterLocation(LocationType.Oasis);
                break;

            case MapNodeKind.UnknownEvent:
                locationManager?.EnterLocation(LocationType.UnknownEvent);
                break;
        }
    }

    private Color GetNodeColor(MapNodeKind kind)
    {
        return kind switch
        {
            MapNodeKind.Shop => shopIconColor,
            MapNodeKind.Blacksmith => blacksmithIconColor,
            MapNodeKind.Altar => altarIconColor,
            MapNodeKind.Oasis => oasisIconColor,
            MapNodeKind.UnknownEvent => eventIconColor,
            MapNodeKind.MobInkedApprentice => mobIconColor,
            MapNodeKind.EliteInkEyeOverseer => eliteIconColor,
            _ => bossIconColor
        };
    }

    private static Color GetNodeFillColor(MapNodeKind kind)
    {
        return kind switch
        {
            MapNodeKind.Shop => new Color(0.16f, 0.13f, 0.065f, 0.96f),
            MapNodeKind.Blacksmith => new Color(0.16f, 0.095f, 0.06f, 0.96f),
            MapNodeKind.Altar => new Color(0.145f, 0.065f, 0.12f, 0.96f),
            MapNodeKind.Oasis => new Color(0.06f, 0.135f, 0.105f, 0.96f),
            MapNodeKind.UnknownEvent => new Color(0.08f, 0.095f, 0.175f, 0.96f),
            MapNodeKind.MobInkedApprentice => new Color(0.15f, 0.075f, 0.085f, 0.96f),
            MapNodeKind.EliteInkEyeOverseer => new Color(0.125f, 0.07f, 0.175f, 0.96f),
            _ => new Color(0.165f, 0.055f, 0.105f, 0.97f)
        };
    }

    private static string GetNodeSymbol(MapNodeKind kind)
    {
        // 全部符號均已確認存在於 Assets/Art/NotoSansTC-Regular.ttf（絕不缺字變方框）
        return kind switch
        {
            MapNodeKind.Boss1 => "★",
            MapNodeKind.Boss2 => "★",
            MapNodeKind.Boss3 => "★",
            MapNodeKind.EliteInkEyeOverseer => "❖",
            MapNodeKind.MobInkedApprentice => "♠",
            MapNodeKind.Shop => "◎",
            MapNodeKind.Blacksmith => "‡",
            MapNodeKind.Altar => "※",
            MapNodeKind.UnknownEvent => "？",
            MapNodeKind.Oasis => "✚",
            _ => "◆"
        };
    }

    private static string GetShortNodeLabel(MapNodeKind kind, int stepNumber)
    {
        return kind switch
        {
            MapNodeKind.Boss1 => $"BOSS\n墨・一戰",
            MapNodeKind.Boss2 => $"BOSS\n墨・二戰",
            MapNodeKind.Boss3 => $"最終 BOSS\n墨・三戰",
            MapNodeKind.MobInkedApprentice => "賭局\n沾墨學徒",
            MapNodeKind.EliteInkEyeOverseer => "菁英\n墨眼監場",
            MapNodeKind.Shop => "商店",
            MapNodeKind.Blacksmith => "鐵匠鋪",
            MapNodeKind.Altar => "祭壇",
            MapNodeKind.Oasis => "綠洲",
            MapNodeKind.UnknownEvent => "未知事件\n（？）",
            _ => $"第 {stepNumber} 步"
        };
    }

    private static string GetNodePreviewText(MapNodeKind kind)
    {
        return kind switch
        {
            MapNodeKind.Boss1 => "墨・第 1 戰（6 HP｜墨蝕×2｜首敗必掉墨的擦拭布）",
            MapNodeKind.Boss2 => "墨・第 2 戰（8 HP｜墨蝕×2 ＋ 追視鎖定）",
            MapNodeKind.Boss3 => "墨・第 3 戰（10 HP｜墨蝕 ＋ 追視 ＋ 偽相｜擊敗通關染墨前廳）",
            MapNodeKind.MobInkedApprentice => "沾墨學徒（4 HP｜墨蝕×1｜賞金 6 金）",
            MapNodeKind.EliteInkEyeOverseer => "墨眼監場（6 HP｜追視＋高牌／一對無傷｜賞金 10 金＋必掉 T2/T3 道具）",
            MapNodeKind.Shop => "商店（T1/T2/T3 分級貨架、付費刷新、出售道具）",
            MapNodeKind.Blacksmith => "鐵匠鋪（強化道具、批量撕 3 張、同點數批量烙印）",
            MapNodeKind.Altar => "血墨祭壇（接受限制換取祝福、可花錢重抽契約）",
            MapNodeKind.Oasis => "幽暗綠洲（首次免費回 3 HP，之後可付費調養）",
            MapNodeKind.UnknownEvent => "未知事件（？）（8 則不重複高風險／保守抉擇奇遇）",
            _ => kind.ToString()
        };
    }
}
