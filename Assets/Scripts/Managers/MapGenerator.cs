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

    [Header("MapPanel References")]
    [SerializeField] private Transform floorColumnsRow;
    [SerializeField] private GameObject mapNodeBtnPrefab;
    [SerializeField] private TMP_Text mapTitleText;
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

    [Header("Node Visual Settings")]
    [SerializeField] private Vector2 nodeSize = new Vector2(280f, 260f);
    [SerializeField] private float nodeSpacing = 52f;
    [SerializeField] private Color shopIconColor = new Color(0.95f, 0.76f, 0.28f, 1f);
    [SerializeField] private Color blacksmithIconColor = new Color(0.90f, 0.45f, 0.22f, 1f);
    [SerializeField] private Color altarIconColor = new Color(0.75f, 0.24f, 0.56f, 1f);
    [SerializeField] private Color oasisIconColor = new Color(0.24f, 0.78f, 0.58f, 1f);
    [SerializeField] private Color eventIconColor = new Color(0.46f, 0.54f, 0.92f, 1f);
    [SerializeField] private Color mobIconColor = new Color(0.74f, 0.34f, 0.30f, 1f);
    [SerializeField] private Color eliteIconColor = new Color(0.68f, 0.22f, 0.76f, 1f);
    [SerializeField] private Color bossIconColor = new Color(0.84f, 0.14f, 0.20f, 1f);

    [Header("Progress Bar Colors")]
    [SerializeField] private Color stepCompletedColor = new Color(0.18f, 0.44f, 0.32f, 0.95f);
    [SerializeField] private Color stepCurrentColor = new Color(0.86f, 0.62f, 0.16f, 1f);
    [SerializeField] private Color stepFutureBossColor = new Color(0.54f, 0.14f, 0.20f, 0.92f);
    [SerializeField] private Color stepFutureEliteColor = new Color(0.38f, 0.16f, 0.48f, 0.92f);
    [SerializeField] private Color stepFutureNormalColor = new Color(0.16f, 0.18f, 0.24f, 0.90f);

    // 正式版第一區域「染墨前廳」10 步路線
    private static readonly StepDefinition[] FullArea1Route =
    {
        new StepDefinition("1 墨1",   "初入染墨前廳：迎戰墨（第 1 戰）", new[] { MapNodeKind.Boss1 }, isBoss: true),
        new StepDefinition("2 分岔",  "選擇路線（商店 / 未知事件）",     new[] { MapNodeKind.Shop, MapNodeKind.UnknownEvent }),
        new StepDefinition("3 學徒",  "前方強敵：點擊迎戰【沾墨學徒】",   new[] { MapNodeKind.MobInkedApprentice }),
        new StepDefinition("4 分岔",  "選擇路線（鐵匠 / 祭壇 / 綠洲）",   new[] { MapNodeKind.Blacksmith, MapNodeKind.Altar, MapNodeKind.Oasis }),
        new StepDefinition("5 墨2",   "中繼決戰：點擊迎戰【墨・第 2 戰】", new[] { MapNodeKind.Boss2 }, isBoss: true),
        new StepDefinition("6 分岔",  "選擇路線（商店 / 鐵匠 / 未知事件）", new[] { MapNodeKind.Shop, MapNodeKind.Blacksmith, MapNodeKind.UnknownEvent }),
        new StepDefinition("7 監場",  "菁英攔路：點擊迎戰【墨眼監場】",   new[] { MapNodeKind.EliteInkEyeOverseer }, isElite: true),
        new StepDefinition("8 分岔",  "選擇路線（祭壇 / 綠洲 / 未知事件）", new[] { MapNodeKind.Altar, MapNodeKind.Oasis, MapNodeKind.UnknownEvent }),
        new StepDefinition("9 前哨",  "戰前前哨站：最後整備",             new[] { MapNodeKind.Shop, MapNodeKind.Blacksmith, MapNodeKind.Oasis }),
        new StepDefinition("10 墨3",  "區域最終戰：點擊迎戰【墨・第 3 戰】", new[] { MapNodeKind.Boss3 }, isBoss: true)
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
    /// 主選單點擊「坐上牌桌」：重設本局狀態並直接進入第 1 步（墨・第 1 戰）。
    /// </summary>
    public void OnStartGameClicked()
    {
        SubscribeGameManagerEvents();
        GameManager gm = GetGameManager();
        if (gm != null)
        {
            gm.StartNewRun();
        }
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

    private void HandleRunStarted()
    {
        locationManager?.ResetRunEvents();
        currentStepIndex = 1;

        GameManager gm = GetGameManager();
        if (gm == null) return;

        StepDefinition[] route = ActiveRoute;
        gm.SetMapProgress(1, route.Length);

        // 第 1 步直接進入墨・第 1 戰
        ExecuteMapNode(route[0].Options[0]);
    }

    private void HandleStepCompleted()
    {
        StepDefinition[] route = ActiveRoute;
        currentStepIndex++;

        if (currentStepIndex > route.Length)
        {
            GetUIManager()?.ShowResult(true, $"已突破第一區域：{GameManager.Area1Name}！");
            return;
        }

        GetGameManager()?.SetMapProgress(currentStepIndex, route.Length);
        ShowCurrentStepOnMap();
    }

    private void HandleLegacyBossDefeated(int _)
    {
        // 若由新事件 OnStepCompletedEvent 驅動則不重複觸發
    }

    public void ShowCurrentStepOnMap()
    {
        StepDefinition[] route = ActiveRoute;
        int idx = Mathf.Clamp(currentStepIndex - 1, 0, route.Length - 1);
        StepDefinition step = route[idx];

        UIManager ui = GetUIManager();
        ui?.ShowMap();

        if (mapTitleText != null)
        {
            mapTitleText.text = $"{GameManager.Area1Name}｜第 {currentStepIndex} / {route.Length} 步：{step.TitleHint}";
        }

        RefreshProgressBar(route);

        if (floorColumnsRow == null || mapNodeBtnPrefab == null)
        {
            Debug.LogWarning("[MapGenerator] floorColumnsRow 或 mapNodeBtnPrefab 尚未於 Inspector 綁定！");
            return;
        }

        ClearExistingNodes();
        ConfigureRowLayout();

        for (int i = 0; i < step.Options.Length; i++)
        {
            CreateMapNodeButton(step.Options[i]);
        }

        if (floorColumnsRow is RectTransform rowRect)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(rowRect);
        }
    }

    private void RefreshProgressBar(StepDefinition[] route)
    {
        if (mapProgressBarRoot != null)
        {
            mapProgressBarRoot.SetActive(true);
        }

        if (progressStepBgs == null || progressStepTexts == null)
        {
            return;
        }

        int count = Mathf.Min(progressStepBgs.Length, progressStepTexts.Length);
        for (int i = 0; i < count; i++)
        {
            bool active = i < route.Length;
            if (progressStepBgs[i] != null)
            {
                progressStepBgs[i].gameObject.SetActive(active);
            }

            if (!active) continue;

            int stepNum = i + 1;
            StepDefinition def = route[i];

            if (progressStepTexts[i] != null)
            {
                string marker = stepNum < currentStepIndex ? "✓" : (stepNum == currentStepIndex ? "▶" : "");
                progressStepTexts[i].text = $"{marker}{def.ShortTag}";
            }

            if (progressStepBgs[i] != null)
            {
                if (stepNum < currentStepIndex)
                    progressStepBgs[i].color = stepCompletedColor;
                else if (stepNum == currentStepIndex)
                    progressStepBgs[i].color = stepCurrentColor;
                else if (def.IsBossStep)
                    progressStepBgs[i].color = stepFutureBossColor;
                else if (def.IsEliteStep)
                    progressStepBgs[i].color = stepFutureEliteColor;
                else
                    progressStepBgs[i].color = stepFutureNormalColor;
            }
        }
    }

    private void ClearExistingNodes()
    {
        for (int i = floorColumnsRow.childCount - 1; i >= 0; i--)
        {
            Destroy(floorColumnsRow.GetChild(i).gameObject);
        }
    }

    private void ConfigureRowLayout()
    {
        HorizontalLayoutGroup layout = floorColumnsRow.GetComponent<HorizontalLayoutGroup>();
        if (layout != null)
        {
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = nodeSpacing;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
        }
    }

    private void CreateMapNodeButton(MapNodeKind kind)
    {
        GameObject nodeObj = Instantiate(mapNodeBtnPrefab, floorColumnsRow);
        nodeObj.name = $"MapNode_{kind}";

        RectTransform rect = nodeObj.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.sizeDelta = nodeSize;
        }

        Transform clearedMask = nodeObj.transform.Find("Cleared_Mask");
        if (clearedMask != null)
        {
            clearedMask.gameObject.SetActive(false);
        }

        Transform iconTransform = nodeObj.transform.Find("NodeIcon");
        if (iconTransform != null)
        {
            Image iconImg = iconTransform.GetComponent<Image>();
            if (iconImg != null)
            {
                iconImg.color = GetNodeColor(kind);
            }
        }

        TMP_Text label = nodeObj.GetComponentInChildren<TMP_Text>();
        if (label != null)
        {
            label.text = GetNodeLabel(kind);
            label.enableAutoSizing = true;
            label.fontSizeMin = 18f;
            label.fontSizeMax = 28f;
        }

        Button btn = nodeObj.GetComponent<Button>();
        if (btn != null)
        {
            MapNodeKind captured = kind;
            btn.onClick.AddListener(() => ExecuteMapNode(captured));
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

    private static string GetNodeLabel(MapNodeKind kind)
    {
        return kind switch
        {
            MapNodeKind.Boss1 => "【Boss】\n墨・第 1 戰\n（點擊迎戰）",
            MapNodeKind.Boss2 => "【Boss】\n墨・第 2 戰\n（點擊迎戰）",
            MapNodeKind.Boss3 => "【最終 Boss】\n墨・第 3 戰\n（點擊迎戰）",
            MapNodeKind.MobInkedApprentice => "【普通賭徒】\n沾墨學徒\n（點擊迎戰）",
            MapNodeKind.EliteInkEyeOverseer => "【菁英監場】\n墨眼監場\n（掉高階道具）",
            MapNodeKind.Shop => "商店\n買賣・刷新貨架",
            MapNodeKind.Blacksmith => "鐵匠鋪\n強化・撕牌・烙印",
            MapNodeKind.Altar => "血墨祭壇\n契約・付費重抽",
            MapNodeKind.Oasis => "幽暗綠洲\n回血・付費調養",
            MapNodeKind.UnknownEvent => "未知事件（？）\n詭譎的牌桌奇遇",
            _ => kind.ToString()
        };
    }
}
