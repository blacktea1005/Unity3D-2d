#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 一鍵完成三件事（不直接修改 .unity / .prefab YAML，全程支援 Ctrl+Z 復原）：
    /// 1. 在 BattlePanel 下建立「墨的擦身布」調整橫條 InkClothAdjustPanel（預設隱藏，含 4 個子物件）。
    /// 2. 確保 GameManagers 掛齊 UIManager、GameManager、LocationManager、MapGenerator，並修正 GameManager 預設數值（如 Boss Max HP = 2）。
    /// 3. 自動透過 SerializedObject 綁定這 4 支腳本的所有 Inspector 欄位。
    /// 使用方式：上方選單點選 Tools -> Holdem UI -> Auto-Setup InkCloth Panel & Wire All Managers
    /// </summary>
    public static class SceneAutoWiringTool
    {
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string MapNodePrefabPath = "Assets/Prefabs/MapNode_Btn.prefab";

        private static readonly Color PanelBgColor = new Color(0.10f, 0.12f, 0.18f, 0.96f);
        private static readonly Color OverlayDimColor = new Color(0.02f, 0.02f, 0.05f, 0.84f);
        private static readonly Color PopupCardColor = new Color(0.10f, 0.11f, 0.16f, 0.98f);
        private static readonly Color PlusBtnColor = new Color(0.18f, 0.52f, 0.34f, 1.0f);
        private static readonly Color MinusBtnColor = new Color(0.20f, 0.40f, 0.64f, 1.0f);
        private static readonly Color CancelBtnColor = new Color(0.42f, 0.24f, 0.28f, 1.0f);
        private static readonly Color RaiseBtnColor = new Color(0.76f, 0.46f, 0.12f, 1.0f);
        private static readonly Color FoldBtnColor = new Color(0.26f, 0.28f, 0.34f, 1.0f);
        private static readonly Color RulesBtnColor = new Color(0.24f, 0.30f, 0.44f, 1.0f);

        [MenuItem("Tools/Holdem UI/Auto-Setup InkCloth Panel & Wire All Managers", priority = 1)]
        public static void AutoSetupAndWireAll()
        {
            RunAutoSetupForCurrentScene(allowOn3DScene: false);
        }

        /// <summary>
        /// 供 Table3DMasterSetupTool 一鍵修復工具在 SampleScene_3D 上還原 v2.0 UI 與所有 Manager 參照（完畢後再串接 3D 管線）。
        /// </summary>
        internal static bool RunAutoSetupForCurrentScene(bool allowOn3DScene)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            bool is3DScene = activeScene.path.EndsWith("SampleScene_3D.unity") ||
                             Object.FindFirstObjectByType<Table3DLayoutRef>() != null;
            if (is3DScene && !allowOn3DScene)
            {
                EditorUtility.DisplayDialog(
                    "目前開啟的是 3D 場景（SampleScene_3D）",
                    "「Tools -> Holdem UI -> Auto-Setup」僅供原 2D 場景 SampleScene 使用，避免將 3D 透明戰鬥 HUD 覆寫回 2D 座標。\n\n" +
                    "若要一鍵修復或完整同步 SampleScene_3D 的 v2.0 UI、Missing Script 與全部 3D 牌桌系統，請改用：\n" +
                    "• Tools -> Holdem 3D -> 1. Rebuild & Sync SampleScene_3D (All-in-One)",
                    "了解");
                return false;
            }

            GameObject battlePanel = FindSceneObjectByName("BattlePanel");
            GameObject gameManagersObj = FindSceneObjectByName("GameManagers");

            if (battlePanel == null || gameManagersObj == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到必要場景物件",
                    "請確認已開啟正確場景，且場景中存在 BattlePanel 與 GameManagers。",
                    "確定");
                return false;
            }

            // 同步正式 Product Name（Unity API）
            if (PlayerSettings.productName != "BeforeTheShowdown")
            {
                PlayerSettings.productName = "BeforeTheShowdown";
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Auto-Setup InkCloth Panel & Wire All Managers");
            int undoGroup = Undo.GetCurrentGroup();

            // 0. 同步正式遊戲標題《開牌之前》（BEFORE THE SHOWDOWN）、主選單按鈕群與左下角生涯戰績卡
            BuildOrUpdateStartMenu(
                out TMP_Text startMenuTitleText,
                out Button continueRunBtn,
                out Button startBtn,
                out TMP_Text startBtnLabelText,
                out Button menuRulesBtn,
                out Button menuItemsBtn,
                out Button menuAchievementsBtn,
                out Button quitBtn,
                out TMP_Text careerStatsTierTitleText,
                out Outline careerStatsBoxOutline,
                out TMP_Text careerStatsBodyText);

            // 1. 建立（或重建）InkClothAdjustPanel（預設隱藏）、Raise_Btn、Fold_Btn、BetStake_Box
            GameObject inkClothPanel = BuildOrRebuildInkClothPanel(battlePanel.transform);
            BuildOrRebuildBetControls(battlePanel.transform, out Button raiseBtn, out Button foldBtn, out TMP_Text betStakeText);

            // 1-1. 2D 版面修正：道具欄補齊 4 格、提示橫幅放大（34~38pt）且完全不擋選牌（raycastTarget=false）＋右側獨立 [取消] 鈕、加寬 Boss 名稱
            EnsureItemBarSlotCount(battlePanel.transform, 4);
            Button cancelItemBtn = EnsurePhaseMsgBoxAndCancelButton(battlePanel.transform);
            WidenBossNameText(battlePanel.transform);

            // 1-2. 建立常駐 [規則] 與 [返回大廳] 按鈕、共用彈窗、右側情報欄、結算衝擊大字橫幅與輕量底部 Boss 字幕條
            Button rulesBtn = EnsureTopBarRulesButton();
            Button topBarLobbyBtn = EnsureTopBarLobbyButton();
            EnsureResultPanelDualButtons(out Button playAgainBtn, out Button returnToLobbyBtn);
            Transform canvasTrans = battlePanel.transform.parent;
            GameObject rulesPopup = BuildOrRebuildRulesPopupPanel(canvasTrans);
            GameObject confirmNewRunDialog = BuildOrRebuildConfirmNewRunDialog(canvasTrans);
            GameObject suitPicker = BuildOrRebuildSuitPickerPanel(canvasTrans);
            GameObject optionPicker = BuildOrRebuildCardOptionPickerPanel(canvasTrans);
            GameObject deckPicker = BuildOrRebuildDeckPickerPanel(canvasTrans);
            GameObject tiePanel = BuildOrRebuildTieDecisionPanel(battlePanel.transform);
            DestroyChildIfExists(battlePanel.transform, "ItemOverflowPanel");
            GameObject overflowPanel = BuildOrRebuildItemOverflowPanel(canvasTrans);
            BattleInspectorPanelController battleInspectorCtrl = BuildOrRebuildBattleInspectorPanel(battlePanel.transform);
            GameObject resolutionBanner = BuildOrRebuildResolutionBannerOverlay(battlePanel.transform);
            BossSubtitleBarController bossSubtitleCtrl = BuildOrRebuildBossSubtitleBar(canvasTrans);
            PrologueController prologueCtrl = BuildOrRebuildProloguePanel(canvasTrans);
            GameObject achievementsPanel = BuildOrRebuildAchievementsPanel(canvasTrans);
            BuildOrRebuildAchievementToastBanner(canvasTrans);
            TMP_Text demoToastText = BuildOrRebuildDemoToastText(canvasTrans);
            EnsureShopAndBlacksmithControls();
            EnsureEventPanelButtonBar();
            EnsureMapPanelLayoutAndProgressBar();
            EnsureTopBarFloorTextAutoSize();

            // 順手隱藏舊版 Swap_Btn（新版已改由「袖中備牌」道具換牌）
            Transform oldSwapBtn = FindChildRecursive(battlePanel.transform, "Swap_Btn");
            if (oldSwapBtn != null && oldSwapBtn.gameObject.activeSelf)
            {
                Undo.RecordObject(oldSwapBtn.gameObject, "Hide Legacy Swap_Btn");
                oldSwapBtn.gameObject.SetActive(false);
            }

            // 2. 確保 GameManagers 掛齊 4 支 Manager、BattlePresenter2D 與常駐熱鍵控制器 PresentationHotkeyController
            UIManager uiManager = GetOrAddComponent<UIManager>(gameManagersObj);
            GameManager gameManager = GetOrAddComponent<GameManager>(gameManagersObj);
            LocationManager locationManager = GetOrAddComponent<LocationManager>(gameManagersObj);
            MapGenerator mapGenerator = GetOrAddComponent<MapGenerator>(gameManagersObj);
            BattlePresenter2D battlePresenter = GetOrAddComponent<BattlePresenter2D>(gameManagersObj);
            PresentationHotkeyController hotkeyController = GetOrAddComponent<PresentationHotkeyController>(gameManagersObj);

            // 2-1. 為戰鬥道具欄與 9 張場上 CardUI 掛載並綁定懸停偵測元件 UIHoverInspectable
            AttachAndWireBattleHoverInspectables(battlePanel.transform, gameManager);

            List<string> missingWarnings = new List<string>();

            // 3. 自動綁定所有 Inspector 欄位
            WireUIManager(uiManager, startMenuTitleText, betStakeText, battleInspectorCtrl, topBarLobbyBtn, continueRunBtn, startBtnLabelText, menuRulesBtn, menuItemsBtn, menuAchievementsBtn, quitBtn, careerStatsTierTitleText, careerStatsBoxOutline, careerStatsBodyText, prologueCtrl, confirmNewRunDialog, returnToLobbyBtn, achievementsPanel, rulesBtn, rulesPopup, suitPicker, optionPicker, deckPicker, missingWarnings);
            WireBattlePresenter2D(battlePresenter, uiManager, bossSubtitleCtrl, resolutionBanner, missingWarnings);
            WireGameManager(
                gameManager,
                uiManager,
                battlePresenter,
                battlePanel.transform,
                inkClothPanel.transform,
                cancelItemBtn,
                raiseBtn,
                foldBtn,
                tiePanel.transform,
                overflowPanel.transform,
                missingWarnings);
            WireLocationManager(locationManager, gameManager, uiManager, missingWarnings);
            WireMapGenerator(mapGenerator, gameManager, locationManager, uiManager, startBtn, playAgainBtn, missingWarnings);
            WirePresentationHotkeyController(hotkeyController, gameManager, uiManager, mapGenerator, demoToastText, missingWarnings);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(gameManagersObj.scene);
            Selection.activeGameObject = gameManagersObj;

            if (missingWarnings.Count > 0)
            {
                Debug.LogWarning("[SceneAutoWiringTool] 已完成綁定，但以下項目未找到（請於 Inspector 檢查）：\n- " +
                    string.Join("\n- ", missingWarnings));
            }
            else
            {
                Debug.Log("[SceneAutoWiringTool] 完成！已同步《開牌之前》步驟 19（右側純資料情報欄 BattleInspectorPanel、輕量底部 BossSubtitleBar、IBattlePresenter 與 4 支 Manager 綁定）！請按 Ctrl+S 儲存場景。");
            }

            return true;
        }

        [MenuItem("Tools/Holdem UI/Reset Boss Intro Seen Flags", priority = 2)]
        public static void ResetBossIntroSeenFlags()
        {
            string[] keys =
            {
                BossSubtitleBarController.GetSeenPrefsKey(EnemyProfile.CreateInkBossEncounter(1)),
                BossSubtitleBarController.GetSeenPrefsKey(EnemyProfile.CreateInkBossEncounter(2)),
                BossSubtitleBarController.GetSeenPrefsKey(EnemyProfile.CreateInkBossEncounter(3))
            };

            for (int i = 0; i < keys.Length; i++)
            {
                PlayerPrefs.DeleteKey(keys[i]);
            }

            PlayerPrefs.Save();
            Debug.Log("[SceneAutoWiringTool] 已清除 Boss 對話字幕已讀紀錄（" + string.Join(", ", keys) + "），下次進戰將重播首次完整版台詞。");
        }

        [MenuItem("Tools/Holdem UI/Reset Career Stats", priority = 3)]
        public static void ResetCareerStats()
        {
            CareerStats.ResetAll();
            AchievementManager.ResetSelectedCardBack();
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[SceneAutoWiringTool] 已歸零所有生涯戰績紀錄（BTS_Career_*）並重置牌背為經典暗紅。");
        }

        [MenuItem("Tools/Holdem UI/Reset Prologue Seen Flag", priority = 4)]
        public static void ResetPrologueSeenFlag()
        {
            PrologueController.ResetPrologueSeen();
            Debug.Log("[SceneAutoWiringTool] 已清除序章已讀紀錄（BTS_PrologueSeen），下次點擊「坐上牌桌」將重播 3 句短序章。");
        }

        [MenuItem("Tools/Holdem UI/Reset Achievements", priority = 5)]
        public static void ResetAchievements()
        {
            AchievementManager.ResetAll();
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[SceneAutoWiringTool] 已清除全部 20 項成就紀錄（BTS_Ach_*）與牌背設定。");
        }

        [MenuItem("Tools/Holdem UI/Debug Achievements/Unlock 25% (5 / 20)", priority = 100)]
        public static void DebugUnlock25Percent()
        {
            AchievementManager.DebugSetUnlockedFirstN(5);
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[Debug Achievements] 已設為 25%（5 / 20）：稱號「前廳常客」、解鎖銀紋暗卡。");
        }

        [MenuItem("Tools/Holdem UI/Debug Achievements/Unlock 50% (10 / 20)", priority = 101)]
        public static void DebugUnlock50Percent()
        {
            AchievementManager.DebugSetUnlockedFirstN(10);
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[Debug Achievements] 已設為 50%（10 / 20）：稱號「改則老千」、解鎖染墨秘紋。");
        }

        [MenuItem("Tools/Holdem UI/Debug Achievements/Unlock 100% (20 / 20)", priority = 102)]
        public static void DebugUnlock100Percent()
        {
            AchievementManager.DebugSetUnlockedFirstN(20);
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[Debug Achievements] 已設為 100%（20 / 20）：稱號「莊家之上」、解鎖皇家敕令與第 1 步墨破牆台詞。");
        }

        [MenuItem("Tools/Holdem UI/Debug Achievements/Reset All Achievements & Card Back", priority = 103)]
        public static void DebugResetAllAchievementsAndCardBack()
        {
            AchievementManager.ResetAll();
            RefreshRuntimeUIIfPlaying();
            Debug.Log("[Debug Achievements] 已重置全部 20 項成就與牌背主題回初始狀態。");
        }

        private static void RefreshRuntimeUIIfPlaying()
        {
            if (!Application.isPlaying) return;
            UIManager activeUi = Object.FindFirstObjectByType<UIManager>();
            activeUi?.RefreshAllAchievementRelatedUI();
        }

        private static void BuildOrUpdateStartMenu(
            out TMP_Text startMenuTitleText,
            out Button continueRunBtn,
            out Button startBtn,
            out TMP_Text startBtnLabelText,
            out Button menuRulesBtn,
            out Button menuItemsBtn,
            out Button menuAchievementsBtn,
            out Button quitBtn,
            out TMP_Text careerStatsTierTitleText,
            out Outline careerStatsBoxOutline,
            out TMP_Text careerStatsBodyText)
        {
            startMenuTitleText = null;
            continueRunBtn = null;
            startBtn = null;
            startBtnLabelText = null;
            menuRulesBtn = null;
            menuItemsBtn = null;
            menuAchievementsBtn = null;
            quitBtn = null;
            careerStatsTierTitleText = null;
            careerStatsBoxOutline = null;
            careerStatsBodyText = null;

            GameObject startMenu = FindSceneObjectByName("StartMenuPanel");
            if (startMenu == null)
            {
                return;
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 隱藏舊版 4 / 6 / 8 層選擇鈕（改由 MapGenerator.useShortMvpMap 供開發測試切換）
            string[] legacyButtons = { "ShortMode_Btn", "MediumMode_Btn", "LongMode_Btn" };
            for (int i = 0; i < legacyButtons.Length; i++)
            {
                Transform legacy = FindChildRecursive(startMenu.transform, legacyButtons[i]);
                if (legacy != null && legacy.gameObject.activeSelf)
                {
                    Undo.RecordObject(legacy.gameObject, $"Hide {legacyButtons[i]}");
                    legacy.gameObject.SetActive(false);
                }
            }

            Transform titleTrans = FindChildRecursive(startMenu.transform, "GameTitle_Text");
            if (titleTrans != null)
            {
                TMP_Text titleTmp = titleTrans.GetComponent<TMP_Text>();
                if (titleTmp != null)
                {
                    Undo.RecordObject(titleTmp, "Update GameTitle_Text");
                    titleTmp.text = "開牌之前";
                    startMenuTitleText = titleTmp;
                }
            }

            Transform subTrans = FindChildRecursive(startMenu.transform, "GameSubtitle_Text");
            if (subTrans == null)
            {
                Vector2 subPos = new Vector2(0f, 132f);
                if (titleTrans is RectTransform titleRect)
                {
                    subPos = new Vector2(titleRect.anchoredPosition.x, titleRect.anchoredPosition.y - 84f);
                }

                CreateTMPText(
                    "GameSubtitle_Text",
                    startMenu.transform,
                    text: "BEFORE THE SHOWDOWN",
                    font: font,
                    fontSize: 28f,
                    color: new Color(0.84f, 0.78f, 0.66f, 0.92f),
                    alignment: TextAlignmentOptions.Center,
                    anchoredPos: subPos,
                    sizeDelta: new Vector2(960f, 48f));
            }
            else
            {
                TMP_Text subTmp = subTrans.GetComponent<TMP_Text>();
                if (subTmp != null)
                {
                    Undo.RecordObject(subTmp, "Update GameSubtitle_Text");
                    subTmp.text = "BEFORE THE SHOWDOWN";
                }
            }

            // 垂直排列主按鈕群：繼續牌局（預設隱藏，暖金框）/ 坐上牌桌 / 牌桌規則 / 道具圖鑑 / 成就殿堂 / 離開遊戲
            DestroyChildIfExists(startMenu.transform, "ContinueRun_Btn");
            DestroyChildIfExists(startMenu.transform, "Start_Btn");
            DestroyChildIfExists(startMenu.transform, "MenuRules_Btn");
            DestroyChildIfExists(startMenu.transform, "MenuItems_Btn");
            DestroyChildIfExists(startMenu.transform, "MenuAchievements_Btn");
            DestroyChildIfExists(startMenu.transform, "Quit_Btn");

            CreateButton(
                "ContinueRun_Btn",
                startMenu.transform,
                label: "繼續牌局",
                font: font,
                fontSize: 32f,
                bgColor: new Color(0.28f, 0.21f, 0.09f, 0.98f),
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, 86f),
                sizeDelta: new Vector2(440f, 74f));

            CreateButton(
                "Start_Btn",
                startMenu.transform,
                label: "坐上牌桌",
                font: font,
                fontSize: 34f,
                bgColor: new Color(0.68f, 0.18f, 0.22f, 1f),
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, 0f),
                sizeDelta: new Vector2(440f, 78f));

            CreateButton(
                "MenuRules_Btn",
                startMenu.transform,
                label: "牌桌規則",
                font: font,
                fontSize: 27f,
                bgColor: RulesBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -88f),
                sizeDelta: new Vector2(440f, 64f));

            CreateButton(
                "MenuItems_Btn",
                startMenu.transform,
                label: "道具圖鑑",
                font: font,
                fontSize: 27f,
                bgColor: MinusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -164f),
                sizeDelta: new Vector2(440f, 64f));

            CreateButton(
                "MenuAchievements_Btn",
                startMenu.transform,
                label: "成就殿堂",
                font: font,
                fontSize: 27f,
                bgColor: new Color(0.46f, 0.34f, 0.14f, 1f),
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -240f),
                sizeDelta: new Vector2(440f, 64f));

            CreateButton(
                "Quit_Btn",
                startMenu.transform,
                label: "離開遊戲",
                font: font,
                fontSize: 24f,
                bgColor: new Color(0.24f, 0.14f, 0.16f, 0.96f),
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -316f),
                sizeDelta: new Vector2(440f, 60f));

            continueRunBtn = FindChildComponent<Button>(startMenu.transform, "ContinueRun_Btn");
            if (continueRunBtn != null)
            {
                Outline contOutline = continueRunBtn.gameObject.AddComponent<Outline>();
                contOutline.effectColor = new Color(0.961f, 0.824f, 0.463f, 0.96f); // 暖金醒目框
                contOutline.effectDistance = new Vector2(2.5f, -2.5f);
                TMP_Text contTmp = continueRunBtn.GetComponentInChildren<TMP_Text>(true);
                if (contTmp != null) contTmp.color = new Color(1.0f, 0.93f, 0.72f, 1f);
                continueRunBtn.gameObject.SetActive(false); // 預設隱藏，僅於暫停牌局時顯示
            }

            startBtn = FindChildComponent<Button>(startMenu.transform, "Start_Btn");
            startBtnLabelText = startBtn != null ? startBtn.GetComponentInChildren<TMP_Text>(true) : null;
            menuRulesBtn = FindChildComponent<Button>(startMenu.transform, "MenuRules_Btn");
            menuItemsBtn = FindChildComponent<Button>(startMenu.transform, "MenuItems_Btn");
            menuAchievementsBtn = FindChildComponent<Button>(startMenu.transform, "MenuAchievements_Btn");
            quitBtn = FindChildComponent<Button>(startMenu.transform, "Quit_Btn");
            if (quitBtn != null)
            {
                Outline quitOutline = quitBtn.gameObject.AddComponent<Outline>();
                quitOutline.effectColor = new Color(0.55f, 0.34f, 0.38f, 0.80f);
                quitOutline.effectDistance = new Vector2(1.5f, -1.5f);
            }

            // 左下角輕量生涯戰績卡 CareerStats_Box（Bottom-Left, Pivot (0,0), (48, 48), 350 x 245，與中央主按鈕淨空 342px）
            DestroyChildIfExists(startMenu.transform, "CareerStats_Box");
            GameObject statsBox = CreateUIObject("CareerStats_Box", startMenu.transform);
            RectTransform statsRt = statsBox.GetComponent<RectTransform>();
            statsRt.anchorMin = Vector2.zero;
            statsRt.anchorMax = Vector2.zero;
            statsRt.pivot = Vector2.zero;
            statsRt.anchoredPosition = new Vector2(48f, 48f);
            statsRt.sizeDelta = new Vector2(350f, 245f);

            Image statsBg = statsBox.AddComponent<Image>();
            statsBg.sprite = uiSprite;
            statsBg.type = Image.Type.Sliced;
            statsBg.color = new Color(0.06f, 0.07f, 0.11f, 0.90f);
            statsBg.raycastTarget = false;

            Outline statsOutline = statsBox.AddComponent<Outline>();
            statsOutline.effectColor = new Color(0.46f, 0.52f, 0.64f, 0.78f);
            statsOutline.effectDistance = new Vector2(2.5f, -2.5f);
            careerStatsBoxOutline = statsOutline;

            CreateTMPText(
                "CareerStatsTitle_Text",
                statsBox.transform,
                text: "【牌桌紀錄】",
                font: font,
                fontSize: 22f,
                color: new Color(0.98f, 0.86f, 0.52f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(314f, 30f));
            TMP_Text statsTitleTmp = FindChildComponent<TMP_Text>(statsBox.transform, "CareerStatsTitle_Text");
            if (statsTitleTmp != null)
            {
                RectTransform rt = statsTitleTmp.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(18f, -12f);
            }

            CreateTMPText(
                "CareerStatsTierTitle_Text",
                statsBox.transform,
                text: "稱號：初入前廳",
                font: font,
                fontSize: 19f,
                color: new Color(0.76f, 0.82f, 0.90f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(314f, 28f));
            careerStatsTierTitleText = FindChildComponent<TMP_Text>(statsBox.transform, "CareerStatsTierTitle_Text");
            if (careerStatsTierTitleText != null)
            {
                RectTransform rt = careerStatsTierTitleText.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(18f, -44f);
                careerStatsTierTitleText.enableAutoSizing = true;
                careerStatsTierTitleText.fontSizeMin = 15f;
                careerStatsTierTitleText.fontSizeMax = 20f;
                careerStatsTierTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            }

            CreateTMPText(
                "CareerStatsBody_Text",
                statsBox.transform,
                text: "通關 / 場次：0 / 0\n最高進度：—\n單手最高傷害：0 HP\n歷史最強成牌：—\n成就解鎖：0 / 20",
                font: font,
                fontSize: 18f,
                color: new Color(0.90f, 0.92f, 0.96f, 0.95f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero);
            careerStatsBodyText = FindChildComponent<TMP_Text>(statsBox.transform, "CareerStatsBody_Text");
            if (careerStatsBodyText != null)
            {
                RectTransform rt = careerStatsBodyText.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(18f, 12f);
                rt.offsetMax = new Vector2(-18f, -78f);
                careerStatsBodyText.fontStyle = FontStyles.Normal;
                careerStatsBodyText.lineSpacing = 5f;
                careerStatsBodyText.enableAutoSizing = true;
                careerStatsBodyText.fontSizeMin = 15f;
                careerStatsBodyText.fontSizeMax = 19f;
            }
        }

        private static void BuildOrRebuildBetControls(
            Transform battlePanelTransform,
            out Button raiseBtn,
            out Button foldBtn,
            out TMP_Text betStakeText)
        {
            Transform bottomArea = FindChildRecursive(battlePanelTransform, "Bottom_PlayerArea");
            if (bottomArea == null)
            {
                bottomArea = battlePanelTransform;
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            DestroyChildIfExists(battlePanelTransform, "Raise_Btn");
            DestroyChildIfExists(battlePanelTransform, "Fold_Btn");
            DestroyChildIfExists(battlePanelTransform, "BetStake_Box");
            DestroyChildIfExists(battlePanelTransform, "BetStake_Text");

            CreateButton(
                "Raise_Btn",
                bottomArea,
                label: "加注（4血）",
                font: font,
                fontSize: 24f,
                bgColor: RaiseBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(195f, 96f),
                sizeDelta: new Vector2(190f, 62f));

            CreateButton(
                "Fold_Btn",
                bottomArea,
                label: "棄牌（-1血）",
                font: font,
                fontSize: 24f,
                bgColor: FoldBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(195f, 22f),
                sizeDelta: new Vector2(190f, 62f));

            // 本手賭注看板：置於中間公牌區右側空位（牌區寬 1560 內 x = +520，不碰最右側 BattleInspectorPanel）
            Transform middleArea = FindChildRecursive(battlePanelTransform, "Middle_CommunityArea");
            Transform stakeParent = middleArea != null ? middleArea : battlePanelTransform;
            Vector2 stakePos = middleArea != null ? new Vector2(520f, 38f) : new Vector2(360f, 50f);

            GameObject stakeBox = CreateUIObject("BetStake_Box", stakeParent);
            RectTransform stakeBoxRt = stakeBox.GetComponent<RectTransform>();
            SetCenteredRect(stakeBoxRt, stakePos, new Vector2(430f, 152f));

            Image stakeBg = stakeBox.AddComponent<Image>();
            stakeBg.sprite = uiSprite;
            stakeBg.type = Image.Type.Sliced;
            stakeBg.color = new Color(0.14f, 0.11f, 0.16f, 0.94f);
            stakeBg.raycastTarget = false;

            Outline stakeOutline = stakeBox.AddComponent<Outline>();
            stakeOutline.effectColor = new Color(0.95f, 0.74f, 0.26f, 0.92f);
            stakeOutline.effectDistance = new Vector2(3f, -3f);

            CreateTMPText(
                "BetStake_Text",
                stakeBox.transform,
                text: "<size=72%>本手賭注</size>\n<size=135%><b>2 血</b></size>",
                font: font,
                fontSize: 40f,
                color: new Color(1.0f, 0.88f, 0.45f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero);

            TMP_Text stakeTmp = FindChildComponent<TMP_Text>(stakeBox.transform, "BetStake_Text");
            if (stakeTmp != null)
            {
                RectTransform txtRt = stakeTmp.rectTransform;
                txtRt.anchorMin = Vector2.zero;
                txtRt.anchorMax = Vector2.one;
                txtRt.offsetMin = new Vector2(16f, 10f);
                txtRt.offsetMax = new Vector2(-16f, -10f);
                stakeTmp.enableAutoSizing = true;
                stakeTmp.fontSizeMin = 26f;
                stakeTmp.fontSizeMax = 44f;
                stakeTmp.textWrappingMode = TextWrappingModes.Normal;
            }

            raiseBtn = FindChildComponent<Button>(bottomArea, "Raise_Btn");
            foldBtn = FindChildComponent<Button>(bottomArea, "Fold_Btn");
            betStakeText = stakeTmp;
        }

        private static Button EnsureTopBarRulesButton()
        {
            GameObject topBar = FindSceneObjectByName("TopBar_HUD");
            if (topBar == null)
            {
                return null;
            }

            Transform existing = FindChildRecursive(topBar.transform, "Rules_Btn");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            CreateButton(
                "Rules_Btn",
                topBar.transform,
                label: "規則",
                font: font,
                fontSize: 24f,
                bgColor: RulesBtnColor,
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(120f, 54f));

            Transform created = FindChildRecursive(topBar.transform, "Rules_Btn");
            if (created == null)
            {
                return null;
            }

            LayoutElement le = created.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 110f;
            le.preferredWidth = 120f;
            le.flexibleWidth = 0f;
            le.preferredHeight = 52f;

            if (topBar.transform is RectTransform topRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(topRect);
            }

            return created.GetComponent<Button>();
        }

        private static Button EnsureTopBarLobbyButton()
        {
            GameObject topBar = FindSceneObjectByName("TopBar_HUD");
            if (topBar == null)
            {
                return null;
            }

            Transform existing = FindChildRecursive(topBar.transform, "TopBarLobby_Btn");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            CreateButton(
                "TopBarLobby_Btn",
                topBar.transform,
                label: "返回大廳",
                font: font,
                fontSize: 22f,
                bgColor: new Color(0.20f, 0.22f, 0.28f, 0.95f),
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(148f, 52f));

            Transform created = FindChildRecursive(topBar.transform, "TopBarLobby_Btn");
            if (created == null)
            {
                return null;
            }

            Outline outline = created.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.68f, 0.60f, 0.42f, 0.72f);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            LayoutElement le = created.gameObject.AddComponent<LayoutElement>();
            le.minWidth = 136f;
            le.preferredWidth = 148f;
            le.flexibleWidth = 0f;
            le.preferredHeight = 52f;

            if (topBar.transform is RectTransform topRect)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(topRect);
            }

            return created.GetComponent<Button>();
        }

        private static void EnsureResultPanelDualButtons(out Button playAgainBtn, out Button returnToLobbyBtn)
        {
            playAgainBtn = null;
            returnToLobbyBtn = null;

            GameObject resultPanel = FindSceneObjectByName("ResultPanel");
            if (resultPanel == null)
            {
                return;
            }

            // 隱藏或移除舊版單一 Restart_Btn，改用對稱並排雙按鈕列 ResultButtons_Bar
            Transform legacyRestart = FindChildRecursive(resultPanel.transform, "Restart_Btn");
            if (legacyRestart != null && legacyRestart.gameObject.activeSelf)
            {
                Undo.RecordObject(legacyRestart.gameObject, "Hide Legacy Restart_Btn");
                legacyRestart.gameObject.SetActive(false);
            }

            DestroyChildIfExists(resultPanel.transform, "ResultButtons_Bar");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject barObj = CreateUIObject("ResultButtons_Bar", resultPanel.transform);
            RectTransform barRt = barObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0f);
            barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(0f, 132f);
            barRt.sizeDelta = new Vector2(680f, 84f);

            HorizontalLayoutGroup hlg = barObj.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 48f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateButton(
                "PlayAgain_Btn",
                barObj.transform,
                label: "再來一局",
                font: font,
                fontSize: 28f,
                bgColor: new Color(0.68f, 0.18f, 0.22f, 1f),
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(300f, 74f));

            CreateButton(
                "ReturnToLobby_Btn",
                barObj.transform,
                label: "返回大廳",
                font: font,
                fontSize: 28f,
                bgColor: new Color(0.22f, 0.25f, 0.34f, 0.98f),
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(300f, 74f));

            playAgainBtn = FindChildComponent<Button>(barObj.transform, "PlayAgain_Btn");
            returnToLobbyBtn = FindChildComponent<Button>(barObj.transform, "ReturnToLobby_Btn");
            if (returnToLobbyBtn != null)
            {
                Outline lobbyOutline = returnToLobbyBtn.gameObject.AddComponent<Outline>();
                lobbyOutline.effectColor = new Color(0.76f, 0.64f, 0.40f, 0.85f);
                lobbyOutline.effectDistance = new Vector2(2f, -2f);
            }
        }

        private static GameObject BuildOrRebuildConfirmNewRunDialog(Transform canvasTransform)
        {
            if (canvasTransform == null)
            {
                return null;
            }

            DestroyChildIfExists(canvasTransform, "ConfirmNewRun_Dialog");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("ConfirmNewRun_Dialog", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("ConfirmNewRunCard", overlay.transform, new Vector2(680f, 270f), uiSprite);

            Outline cardOutline = card.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.831f, 0.659f, 0.341f, 0.92f);
            cardOutline.effectDistance = new Vector2(2.5f, -2.5f);

            CreateTMPText(
                "ConfirmNewRun_Text",
                card.transform,
                text: "目前尚有進行中的牌局，確定要放棄進度並開啟新局嗎？",
                font: font,
                fontSize: 26f,
                color: new Color(0.95f, 0.93f, 0.88f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 44f),
                sizeDelta: new Vector2(600f, 96f));

            CreateButton(
                "ConfirmNewRunYes_Btn",
                card.transform,
                label: "確定開新局",
                font: font,
                fontSize: 24f,
                bgColor: new Color(0.68f, 0.18f, 0.22f, 1f),
                btnSprite: uiSprite,
                anchoredPos: new Vector2(-138f, -68f),
                sizeDelta: new Vector2(240f, 62f));

            CreateButton(
                "ConfirmNewRunCancel_Btn",
                card.transform,
                label: "取消",
                font: font,
                fontSize: 24f,
                bgColor: FoldBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(138f, -68f),
                sizeDelta: new Vector2(240f, 62f));

            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject BuildOrRebuildRulesPopupPanel(Transform canvasTransform)
        {
            if (canvasTransform == null)
            {
                return null;
            }

            DestroyChildIfExists(canvasTransform, "RulesPopupPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("RulesPopupPanel", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("RulesCard", overlay.transform, new Vector2(1180f, 760f), uiSprite);

            // 頂部雙分頁按鈕與關閉鈕
            CreateButton(
                "TabRules_Btn",
                card.transform,
                label: "牌桌規則",
                font: font,
                fontSize: 26f,
                bgColor: RaiseBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(-280f, 322f),
                sizeDelta: new Vector2(260f, 62f));

            CreateButton(
                "TabItems_Btn",
                card.transform,
                label: "道具圖鑑",
                font: font,
                fontSize: 26f,
                bgColor: FoldBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, 322f),
                sizeDelta: new Vector2(260f, 62f));

            CreateButton(
                "CloseRules_Btn",
                card.transform,
                label: "關閉",
                font: font,
                fontSize: 26f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(465f, 322f),
                sizeDelta: new Vector2(150f, 62f));

            // 分頁 1：牌桌規則（一頁看完不需捲動）
            GameObject rulesTab = CreateUIObject("RulesTab_Content", card.transform);
            RectTransform rulesTabRect = rulesTab.GetComponent<RectTransform>();
            SetCenteredRect(rulesTabRect, new Vector2(0f, -38f), new Vector2(1080f, 620f));

            CreateTMPText(
                "RulesContent_Text",
                rulesTab.transform,
                text: UIManager.ShortDeckRulesText,
                font: font,
                fontSize: 25f,
                color: new Color(0.92f, 0.93f, 0.96f, 1f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(1060f, 600f));

            TMP_Text rulesTmp = FindChildComponent<TMP_Text>(rulesTab.transform, "RulesContent_Text");
            if (rulesTmp != null)
            {
                rulesTmp.fontStyle = FontStyles.Normal;
                rulesTmp.enableAutoSizing = true;
                rulesTmp.fontSizeMin = 20f;
                rulesTmp.fontSizeMax = 26f;
            }

            // 分頁 2：道具圖鑑（ScrollView 動態讀取 ItemData）
            GameObject itemsTab = CreateUIObject("ItemsTab_Content", card.transform);
            RectTransform itemsTabRect = itemsTab.GetComponent<RectTransform>();
            SetCenteredRect(itemsTabRect, new Vector2(0f, -38f), new Vector2(1080f, 620f));

            GameObject scrollObj = CreateUIObject("ItemsCatalogScrollView", itemsTab.transform);
            RectTransform scrollRectTransform = scrollObj.GetComponent<RectTransform>();
            scrollRectTransform.anchorMin = Vector2.zero;
            scrollRectTransform.anchorMax = Vector2.one;
            scrollRectTransform.offsetMin = Vector2.zero;
            scrollRectTransform.offsetMax = Vector2.zero;

            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.sprite = uiSprite;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = new Color(0.06f, 0.07f, 0.11f, 0.92f);

            ScrollRect scrollRect = scrollObj.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 36f;

            GameObject viewportObj = CreateUIObject("Viewport", scrollObj.transform);
            RectTransform viewportRect = viewportObj.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = new Vector2(16f, 12f);
            viewportRect.offsetMax = new Vector2(-16f, -12f);
            viewportObj.AddComponent<RectMask2D>();

            GameObject contentObj = CreateUIObject("Content", viewportObj.transform);
            RectTransform contentRect = contentObj.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup contentLayout = contentObj.AddComponent<VerticalLayoutGroup>();
            contentLayout.padding = new RectOffset(8, 8, 8, 16);
            contentLayout.childControlWidth = true;
            contentLayout.childControlHeight = true;
            contentLayout.childForceExpandWidth = true;
            contentLayout.childForceExpandHeight = false;

            ContentSizeFitter contentFitter = contentObj.AddComponent<ContentSizeFitter>();
            contentFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            GameObject catalogTextObj = CreateUIObject("ItemsCatalog_Text", contentObj.transform);
            TextMeshProUGUI catalogTmp = catalogTextObj.AddComponent<TextMeshProUGUI>();
            catalogTmp.text = "載入道具圖鑑中⋯⋯";
            if (font != null) catalogTmp.font = font;
            catalogTmp.fontSize = 23f;
            catalogTmp.color = new Color(0.92f, 0.93f, 0.96f, 1f);
            catalogTmp.alignment = TextAlignmentOptions.TopLeft;
            catalogTmp.textWrappingMode = TextWrappingModes.Normal;
            catalogTmp.raycastTarget = false;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;

            itemsTab.SetActive(false);

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject BuildOrRebuildSuitPickerPanel(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            DestroyChildIfExists(canvasTransform, "SuitPickerPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("SuitPickerPanel", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("SuitPickerCard", overlay.transform, new Vector2(860f, 380f), uiSprite);

            CreateTMPText(
                "SuitPickerTitle_Text",
                card.transform,
                text: "請選擇要修改的花色：",
                font: font,
                fontSize: 30f,
                color: new Color(1.0f, 0.84f, 0.42f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 120f),
                sizeDelta: new Vector2(780f, 60f));

            CreateButton("SuitSpades_Btn", card.transform, "♠ 黑桃", font, 28f, FoldBtnColor, uiSprite, new Vector2(-285f, 15f), new Vector2(170f, 84f));
            CreateButton("SuitHearts_Btn", card.transform, "♥ 紅心", font, 28f, new Color(0.68f, 0.18f, 0.22f, 1f), uiSprite, new Vector2(-95f, 15f), new Vector2(170f, 84f));
            CreateButton("SuitDiamonds_Btn", card.transform, "♦ 方塊", font, 28f, new Color(0.72f, 0.28f, 0.16f, 1f), uiSprite, new Vector2(95f, 15f), new Vector2(170f, 84f));
            CreateButton("SuitClubs_Btn", card.transform, "♣ 梅花", font, 28f, PlusBtnColor, uiSprite, new Vector2(285f, 15f), new Vector2(170f, 84f));

            CreateButton("SuitCancel_Btn", card.transform, "取消", font, 26f, CancelBtnColor, uiSprite, new Vector2(0f, -115f), new Vector2(220f, 66f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject BuildOrRebuildCardOptionPickerPanel(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            DestroyChildIfExists(canvasTransform, "CardOptionPickerPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("CardOptionPickerPanel", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("CardOptionCard", overlay.transform, new Vector2(1060f, 520f), uiSprite);

            CreateTMPText(
                "CardOptionTitle_Text",
                card.transform,
                text: "請選擇一項效果：",
                font: font,
                fontSize: 30f,
                color: new Color(1.0f, 0.84f, 0.42f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 185f),
                sizeDelta: new Vector2(960f, 64f));

            float[] yPositions = { 85f, -5f, -95f };
            Color[] btnColors = { PlusBtnColor, MinusBtnColor, RaiseBtnColor };
            for (int i = 0; i < 3; i++)
            {
                CreateButton(
                    $"CardOption_Btn_{i}",
                    card.transform,
                    label: $"選項 {i + 1}",
                    font: font,
                    fontSize: 24f,
                    bgColor: btnColors[i],
                    btnSprite: uiSprite,
                    anchoredPos: new Vector2(0f, yPositions[i]),
                    sizeDelta: new Vector2(920f, 76f));
            }

            CreateButton("CardOptionCancel_Btn", card.transform, "取消 / 保留原牌", font, 25f, CancelBtnColor, uiSprite, new Vector2(0f, -190f), new Vector2(360f, 66f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject BuildOrRebuildDeckPickerPanel(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            DestroyChildIfExists(canvasTransform, "DeckPickerPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("DeckPickerPanel", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("DeckPickerCard", overlay.transform, new Vector2(1320f, 820f), uiSprite);

            CreateTMPText(
                "DeckPickerTitle_Text",
                card.transform,
                text: "選擇專屬牌庫中的卡牌：",
                font: font,
                fontSize: 32f,
                color: new Color(1.0f, 0.84f, 0.42f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 355f),
                sizeDelta: new Vector2(1200f, 54f));

            CreateTMPText(
                "DeckPickerCount_Text",
                card.transform,
                text: "牌庫總張數：36 張（已選 0 / 1）",
                font: font,
                fontSize: 23f,
                color: new Color(0.84f, 0.88f, 0.94f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 305f),
                sizeDelta: new Vector2(1200f, 38f));

            GameObject scrollObj = CreateUIObject("DeckPickerScrollView", card.transform);
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            SetCenteredRect(scrollRt, new Vector2(0f, -5f), new Vector2(1220f, 540f));

            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.sprite = uiSprite;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = new Color(0.06f, 0.07f, 0.11f, 0.92f);

            ScrollRect sr = scrollObj.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 36f;

            GameObject viewportObj = CreateUIObject("Viewport", scrollObj.transform);
            RectTransform vpRt = viewportObj.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(14f, 12f);
            vpRt.offsetMax = new Vector2(-14f, -12f);
            viewportObj.AddComponent<RectMask2D>();

            GameObject contentObj = CreateUIObject("DeckGrid_Content", viewportObj.transform);
            RectTransform contentRt = contentObj.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = contentObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(118f, 118f);
            grid.spacing = new Vector2(12f, 12f);
            grid.padding = new RectOffset(10, 10, 10, 16);
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            CreateButton("DeckCardTemplate_Btn", contentObj.transform, "♠A", font, 26f, FoldBtnColor, uiSprite, Vector2.zero, new Vector2(118f, 118f));
            Transform templateTrans = FindChildRecursive(contentObj.transform, "DeckCardTemplate_Btn");
            if (templateTrans != null) templateTrans.gameObject.SetActive(false);

            sr.viewport = vpRt;
            sr.content = contentRt;

            CreateButton("DeckConfirm_Btn", card.transform, "確認選擇", font, 28f, PlusBtnColor, uiSprite, new Vector2(-160f, -335f), new Vector2(260f, 70f));
            CreateButton("DeckCancel_Btn", card.transform, "取消", font, 28f, CancelBtnColor, uiSprite, new Vector2(160f, -335f), new Vector2(260f, 70f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static void EnsureShopAndBlacksmithControls()
        {
            GameObject shopPanel = FindSceneObjectByName("ShopPanel");
            if (shopPanel == null) return;

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 略微上移 Shelf_Row（確保與下方 BlacksmithServices_Bar 保持充足間距不重疊）
            Transform shelfRow = FindChildRecursive(shopPanel.transform, "Shelf_Row");
            if (shelfRow is RectTransform shelfRect)
            {
                Undo.RecordObject(shelfRect, "Adjust Shelf_Row Position");
                shelfRect.anchoredPosition = new Vector2(shelfRect.anchoredPosition.x, 70f);
            }

            // 1. 建立／複用商店底部按鈕列 ShopBottomButtons_Bar（Bottom-Center, y = 90, 1100x80）
            Transform bottomBarTrans = FindChildRecursive(shopPanel.transform, "ShopBottomButtons_Bar");
            GameObject bottomBarObj;
            if (bottomBarTrans == null)
            {
                bottomBarObj = CreateUIObject("ShopBottomButtons_Bar", shopPanel.transform);
            }
            else
            {
                bottomBarObj = bottomBarTrans.gameObject;
            }

            RectTransform bottomBarRect = bottomBarObj.GetComponent<RectTransform>();
            Undo.RecordObject(bottomBarRect, "Configure ShopBottomButtons_Bar Rect");
            bottomBarRect.anchorMin = new Vector2(0.5f, 0f);
            bottomBarRect.anchorMax = new Vector2(0.5f, 0f);
            bottomBarRect.pivot = new Vector2(0.5f, 0.5f);
            bottomBarRect.anchoredPosition = new Vector2(0f, 90f);
            bottomBarRect.sizeDelta = new Vector2(1100f, 80f);

            HorizontalLayoutGroup bottomLayout = GetOrAddComponent<HorizontalLayoutGroup>(bottomBarObj);
            Undo.RecordObject(bottomLayout, "Configure ShopBottomButtons_Bar Layout");
            bottomLayout.childAlignment = TextAnchor.MiddleCenter;
            bottomLayout.spacing = 40f;
            bottomLayout.childControlWidth = false;
            bottomLayout.childControlHeight = false;
            bottomLayout.childForceExpandWidth = false;
            bottomLayout.childForceExpandHeight = false;
            bottomLayout.childScaleWidth = false;
            bottomLayout.childScaleHeight = false;

            // 取得或建立 3 顆商店底部按鈕並依序移入 ShopBottomButtons_Bar：出售背包道具 -> 刷新貨架 -> 進入下一場對戰
            Transform healTrans = FindChildRecursive(shopPanel.transform, "Heal_Btn");
            Transform leaveTrans = FindChildRecursive(shopPanel.transform, "LeaveShop_Btn");
            Transform refreshTrans = FindChildRecursive(shopPanel.transform, "ShopRefresh_Btn");

            if (refreshTrans == null)
            {
                CreateButton(
                    "ShopRefresh_Btn",
                    bottomBarObj.transform,
                    label: "刷新貨架（2 金）",
                    font: font,
                    fontSize: 26f,
                    bgColor: RaiseBtnColor,
                    btnSprite: uiSprite,
                    anchoredPos: Vector2.zero,
                    sizeDelta: new Vector2(300f, 68f));
                refreshTrans = FindChildRecursive(bottomBarObj.transform, "ShopRefresh_Btn");
            }

            Transform[] orderedBottomButtons = { healTrans, refreshTrans, leaveTrans };
            for (int i = 0; i < orderedBottomButtons.Length; i++)
            {
                Transform btnTrans = orderedBottomButtons[i];
                if (btnTrans == null) continue;

                if (btnTrans.parent != bottomBarObj.transform)
                {
                    Undo.SetTransformParent(btnTrans, bottomBarObj.transform, $"Move {btnTrans.name} to ShopBottomButtons_Bar");
                }

                btnTrans.SetSiblingIndex(i);
                if (btnTrans is RectTransform btnRt)
                {
                    Undo.RecordObject(btnRt, $"Resize {btnTrans.name}");
                    btnRt.sizeDelta = new Vector2(300f, 68f);
                }

                TMP_Text btnTmp = btnTrans.GetComponentInChildren<TMP_Text>(true);
                if (btnTmp != null)
                {
                    Undo.RecordObject(btnTmp, $"AutoSize {btnTrans.name} Text");
                    btnTmp.textWrappingMode = TextWrappingModes.NoWrap;
                    btnTmp.enableAutoSizing = true;
                    btnTmp.fontSizeMin = 20f;
                    btnTmp.fontSizeMax = 28f;
                }
            }

            // 2. 清理舊命名 BlacksmithService_Row，建立獨立鐵匠服務列 BlacksmithServices_Bar（Bottom-Center, y = 210）
            DestroyChildIfExists(shopPanel.transform, "BlacksmithService_Row");
            DestroyChildIfExists(shopPanel.transform, "BlacksmithServices_Bar");

            GameObject serviceBar = CreateUIObject("BlacksmithServices_Bar", shopPanel.transform);
            RectTransform serviceRt = serviceBar.GetComponent<RectTransform>();
            serviceRt.anchorMin = new Vector2(0.5f, 0f);
            serviceRt.anchorMax = new Vector2(0.5f, 0f);
            serviceRt.pivot = new Vector2(0.5f, 0.5f);
            serviceRt.anchoredPosition = new Vector2(0f, 210f);
            serviceRt.sizeDelta = new Vector2(1060f, 84f);

            HorizontalLayoutGroup serviceLayout = serviceBar.AddComponent<HorizontalLayoutGroup>();
            serviceLayout.childAlignment = TextAnchor.MiddleCenter;
            serviceLayout.spacing = 36f;
            serviceLayout.childControlWidth = false;
            serviceLayout.childControlHeight = false;
            serviceLayout.childForceExpandWidth = false;
            serviceLayout.childForceExpandHeight = false;
            serviceLayout.childScaleWidth = false;
            serviceLayout.childScaleHeight = false;

            CreateButton("BlacksmithUpgradeStatus_Btn", serviceBar.transform, "① 強化道具（下方自選）", font, 24f, FoldBtnColor, uiSprite, Vector2.zero, new Vector2(300f, 76f));
            CreateButton("BlacksmithTrimDeck_Btn", serviceBar.transform, "② 撕牌精簡牌庫（5 金）", font, 24f, RaiseBtnColor, uiSprite, Vector2.zero, new Vector2(300f, 76f));
            CreateButton("BlacksmithEnchantCard_Btn", serviceBar.transform, "③ 牌面烙印 2 選 1（7 金）", font, 24f, MinusBtnColor, uiSprite, Vector2.zero, new Vector2(300f, 76f));

            string[] serviceBtnNames = { "BlacksmithUpgradeStatus_Btn", "BlacksmithTrimDeck_Btn", "BlacksmithEnchantCard_Btn" };
            for (int i = 0; i < serviceBtnNames.Length; i++)
            {
                Transform sTrans = FindChildRecursive(serviceBar.transform, serviceBtnNames[i]);
                if (sTrans == null) continue;

                TMP_Text sTmp = sTrans.GetComponentInChildren<TMP_Text>(true);
                if (sTmp != null)
                {
                    sTmp.enableAutoSizing = true;
                    sTmp.fontSizeMin = 20f;
                    sTmp.fontSizeMax = 26f;
                    if (sTmp.rectTransform != null)
                    {
                        sTmp.rectTransform.offsetMin = new Vector2(12f, 6f);
                        sTmp.rectTransform.offsetMax = new Vector2(-12f, -6f);
                    }
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(bottomBarRect);
            LayoutRebuilder.ForceRebuildLayoutImmediate(serviceRt);
            serviceBar.SetActive(false);
        }

        private static void EnsureTopBarFloorTextAutoSize()
        {
            GameObject topBar = FindSceneObjectByName("TopBar_HUD");
            if (topBar == null) return;

            TMP_Text floorTmp = FindChildComponent<TMP_Text>(topBar.transform, "Floor_Text");
            if (floorTmp != null)
            {
                Undo.RecordObject(floorTmp, "AutoSize Floor_Text");
                floorTmp.textWrappingMode = TextWrappingModes.NoWrap;
                floorTmp.enableAutoSizing = true;
                floorTmp.fontSizeMin = 20f;
                floorTmp.fontSizeMax = 30f;

                LayoutElement le = GetOrAddComponent<LayoutElement>(floorTmp.gameObject);
                Undo.RecordObject(le, "Widen Floor_Text LayoutElement");
                le.minWidth = 340f;
                le.preferredWidth = 420f;
            }

            if (topBar.transform is RectTransform topRt)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(topRt);
            }
        }

        private static void EnsureMapPanelLayoutAndProgressBar()
        {
            GameObject mapPanel = FindSceneObjectByName("MapPanel");
            if (mapPanel == null) return;

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 隱藏舊版單排節點與底部膠囊列，改用染墨卷軸連線路徑圖
            Transform legacyTitle = FindChildRecursive(mapPanel.transform, "MapTitle_Text");
            if (legacyTitle != null && legacyTitle.gameObject.activeSelf)
            {
                Undo.RecordObject(legacyTitle.gameObject, "Hide Legacy MapTitle_Text");
                legacyTitle.gameObject.SetActive(false);
            }

            Transform legacyFloorRow = FindChildRecursive(mapPanel.transform, "FloorColumns_Row");
            if (legacyFloorRow != null && legacyFloorRow.gameObject.activeSelf)
            {
                Undo.RecordObject(legacyFloorRow.gameObject, "Hide Legacy FloorColumns_Row");
                legacyFloorRow.gameObject.SetActive(false);
            }

            DestroyChildIfExists(mapPanel.transform, "MapProgress_Bar");
            DestroyChildIfExists(mapPanel.transform, "MapScroll_Frame");

            // 1. 建立暗色染墨卷軸外框 MapScroll_Frame（1740 x 780，留出 TopBar_HUD 與四邊呼吸空間，未來可直接疊在 3D 牌桌上）
            GameObject scrollFrame = CreateUIObject("MapScroll_Frame", mapPanel.transform);
            RectTransform scrollRt = scrollFrame.GetComponent<RectTransform>();
            SetCenteredRect(scrollRt, new Vector2(0f, -30f), new Vector2(1740f, 780f));

            Image scrollBg = scrollFrame.AddComponent<Image>();
            scrollBg.sprite = uiSprite;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = new Color(0.05f, 0.05f, 0.08f, 0.90f);
            scrollBg.raycastTarget = false;

            Outline scrollOutline = scrollFrame.AddComponent<Outline>();
            scrollOutline.effectColor = new Color(0.68f, 0.54f, 0.28f, 0.86f);
            scrollOutline.effectDistance = new Vector2(2.5f, -2.5f);

            // 2. 層級 1：MapLines_Container（路徑連線層，永遠在節點下方，內部所有線段 raycastTarget = false）
            GameObject linesContainer = CreateUIObject("MapLines_Container", scrollFrame.transform);
            RectTransform linesRt = linesContainer.GetComponent<RectTransform>();
            linesRt.anchorMin = Vector2.zero;
            linesRt.anchorMax = Vector2.one;
            linesRt.offsetMin = new Vector2(50f, 100f);
            linesRt.offsetMax = new Vector2(-50f, -90f);

            // 3. 層級 2：MapNodes_Container（節點按鈕層，與連線層共用完全相同的座標空間 1640 x 590）
            GameObject nodesContainer = CreateUIObject("MapNodes_Container", scrollFrame.transform);
            RectTransform nodesRt = nodesContainer.GetComponent<RectTransform>();
            nodesRt.anchorMin = Vector2.zero;
            nodesRt.anchorMax = Vector2.one;
            nodesRt.offsetMin = new Vector2(50f, 100f);
            nodesRt.offsetMax = new Vector2(-50f, -90f);

            // 4. 層級 3：MapOverlay_Bar（頂部標題＋底部懸停預告＋極簡單行色標圖例）
            GameObject overlayBar = CreateUIObject("MapOverlay_Bar", scrollFrame.transform);
            RectTransform ovRt = overlayBar.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero;
            ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero;
            ovRt.offsetMax = Vector2.zero;

            // 頂部標題
            CreateTMPText(
                "MapScrollTitle_Text",
                overlayBar.transform,
                text: "第一區域：染墨前廳｜進度：第 1 / 10 步",
                font: font,
                fontSize: 28f,
                color: new Color(0.98f, 0.86f, 0.52f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(1580f, 48f));
            TMP_Text scrollTitleTmp = FindChildComponent<TMP_Text>(overlayBar.transform, "MapScrollTitle_Text");
            if (scrollTitleTmp != null)
            {
                RectTransform rt = scrollTitleTmp.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 1f);
                rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, -38f);
                scrollTitleTmp.textWrappingMode = TextWrappingModes.NoWrap;
                scrollTitleTmp.enableAutoSizing = true;
                scrollTitleTmp.fontSizeMin = 20f;
                scrollTitleTmp.fontSizeMax = 30f;
            }

            // 底部懸停預告說明欄
            CreateTMPText(
                "MapHoverHint_Text",
                overlayBar.transform,
                text: "將游標移至任意節點預覽詳情，點擊金色高亮節點前進",
                font: font,
                fontSize: 19f,
                color: new Color(0.92f, 0.93f, 0.96f, 0.95f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(1620f, 34f));
            TMP_Text hoverHintTmp = FindChildComponent<TMP_Text>(overlayBar.transform, "MapHoverHint_Text");
            if (hoverHintTmp != null)
            {
                RectTransform rt = hoverHintTmp.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, 64f);
                hoverHintTmp.fontStyle = FontStyles.Normal;
                hoverHintTmp.textWrappingMode = TextWrappingModes.NoWrap;
                hoverHintTmp.overflowMode = TextOverflowModes.Ellipsis;
                hoverHintTmp.enableAutoSizing = true;
                hoverHintTmp.fontSizeMin = 15f;
                hoverHintTmp.fontSizeMax = 20f;
            }

            // 底部極簡單行色標圖例
            CreateTMPText(
                "MapLegend_Text",
                overlayBar.transform,
                text: "<color=#E03B44>■ Boss 戰</color>   <color=#C45A52>■ 賭局</color>   <color=#B84AD4>■ 菁英</color>   <color=#F2C247>■ 商店</color>   <color=#E67338>■ 鐵匠鋪</color>   <color=#C03D8F>■ 祭壇</color>   <color=#3DC794>■ 綠洲</color>   <color=#758AEB>■ 未知事件</color>",
                font: font,
                fontSize: 17f,
                color: new Color(0.84f, 0.86f, 0.90f, 0.92f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(1660f, 30f));
            TMP_Text legendTmp = FindChildComponent<TMP_Text>(overlayBar.transform, "MapLegend_Text");
            if (legendTmp != null)
            {
                RectTransform rt = legendTmp.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, 26f);
                legendTmp.fontStyle = FontStyles.Normal;
                legendTmp.textWrappingMode = TextWrappingModes.NoWrap;
                legendTmp.enableAutoSizing = true;
                legendTmp.fontSizeMin = 14f;
                legendTmp.fontSizeMax = 18f;
            }

            // 5. 於 MapPanel 掛載並綁定 MapPathVisualController
            MapPathVisualController pathCtrl = GetOrAddComponent<MapPathVisualController>(mapPanel);
            SerializedObject pathSo = new SerializedObject(pathCtrl);
            List<string> dummyWarnings = new List<string>();
            SetObjRef(pathSo, "linesContainer", linesRt, dummyWarnings);
            pathSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(pathCtrl);
        }

        private static void EnsureEventPanelButtonBar()
        {
            GameObject eventPanel = FindSceneObjectByName("EventPanel");
            if (eventPanel == null) return;

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 1. 標題與事件敘述獨立置於上方（確保與下方選項欄、走私客背包清單與繼續前進鈕留有充足間距）
            Transform titleTrans = FindChildRecursive(eventPanel.transform, "EventTitle_Text");
            if (titleTrans is RectTransform titleRt)
            {
                Undo.RecordObject(titleRt, "Position EventTitle_Text");
                titleRt.anchorMin = new Vector2(0.5f, 1f);
                titleRt.anchorMax = new Vector2(0.5f, 1f);
                titleRt.pivot = new Vector2(0.5f, 0.5f);
                titleRt.anchoredPosition = new Vector2(0f, -170f);
                titleRt.sizeDelta = new Vector2(1420f, 70f);

                TMP_Text t = titleTrans.GetComponent<TMP_Text>();
                if (t != null)
                {
                    Undo.RecordObject(t, "AutoSize EventTitle_Text");
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 26f;
                    t.fontSizeMax = 42f;
                }
            }

            Transform descTrans = FindChildRecursive(eventPanel.transform, "EventDesc_Text");
            if (descTrans is RectTransform descRt)
            {
                Undo.RecordObject(descRt, "Position EventDesc_Text");
                descRt.anchorMin = new Vector2(0.5f, 1f);
                descRt.anchorMax = new Vector2(0.5f, 1f);
                descRt.pivot = new Vector2(0.5f, 0.5f);
                descRt.anchoredPosition = new Vector2(0f, -395f);
                descRt.sizeDelta = new Vector2(1440f, 310f);

                TMP_Text d = descTrans.GetComponent<TMP_Text>();
                if (d != null)
                {
                    Undo.RecordObject(d, "AutoSize EventDesc_Text");
                    d.textWrappingMode = TextWrappingModes.Normal;
                    d.enableAutoSizing = true;
                    d.fontSizeMin = 20f;
                    d.fontSizeMax = 30f;
                }
            }

            // 2. 建立／複用 EventButtons_Bar（Bottom-Center, y = 215）容納 OptionA_Btn、EventReroll_Btn、OptionB_Btn 防重疊
            Transform barTrans = FindChildRecursive(eventPanel.transform, "EventButtons_Bar");
            GameObject barObj = barTrans != null ? barTrans.gameObject : CreateUIObject("EventButtons_Bar", eventPanel.transform);

            RectTransform barRt = barObj.GetComponent<RectTransform>();
            Undo.RecordObject(barRt, "Configure EventButtons_Bar Rect");
            barRt.anchorMin = new Vector2(0.5f, 0f);
            barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(0f, 215f);
            barRt.sizeDelta = new Vector2(1600f, 134f);

            HorizontalLayoutGroup hlg = GetOrAddComponent<HorizontalLayoutGroup>(barObj);
            Undo.RecordObject(hlg, "Configure EventButtons_Bar Layout");
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 28f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childScaleWidth = false;
            hlg.childScaleHeight = false;

            Transform optATrans = FindChildRecursive(eventPanel.transform, "OptionA_Btn");
            Transform optBTrans = FindChildRecursive(eventPanel.transform, "OptionB_Btn");
            Transform rerollTrans = FindChildRecursive(eventPanel.transform, "EventReroll_Btn");

            if (rerollTrans == null)
            {
                CreateButton(
                    "EventReroll_Btn",
                    barObj.transform,
                    label: "獻祭重抽契約（3 金）",
                    font: font,
                    fontSize: 22f,
                    bgColor: RaiseBtnColor,
                    btnSprite: uiSprite,
                    anchoredPos: Vector2.zero,
                    sizeDelta: new Vector2(480f, 118f));
                rerollTrans = FindChildRecursive(barObj.transform, "EventReroll_Btn");
            }

            Transform[] ordered = { optATrans, rerollTrans, optBTrans };
            for (int i = 0; i < ordered.Length; i++)
            {
                Transform t = ordered[i];
                if (t == null) continue;

                if (t.parent != barObj.transform)
                {
                    Undo.SetTransformParent(t, barObj.transform, $"Move {t.name} to EventButtons_Bar");
                }

                t.SetSiblingIndex(i);
                if (t is RectTransform rt)
                {
                    Undo.RecordObject(rt, $"Resize {t.name}");
                    rt.sizeDelta = new Vector2(480f, 118f);
                }

                TMP_Text tmp = t.GetComponentInChildren<TMP_Text>(true);
                if (tmp != null)
                {
                    Undo.RecordObject(tmp, $"AutoSize {t.name} Text");
                    tmp.textWrappingMode = TextWrappingModes.Normal;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 17f;
                    tmp.fontSizeMax = 24f;
                    if (tmp.rectTransform != null)
                    {
                        tmp.rectTransform.offsetMin = new Vector2(16f, 10f);
                        tmp.rectTransform.offsetMax = new Vector2(-16f, -10f);
                    }
                }
            }

            if (rerollTrans != null)
            {
                rerollTrans.gameObject.SetActive(false);
            }

            // 3. 未知事件結算後的獨立「繼續前進」鈕（僅於隱藏 EventButtons_Bar 後顯示）
            DestroyChildIfExists(eventPanel.transform, "EventContinue_Btn");
            CreateButton(
                "EventContinue_Btn",
                eventPanel.transform,
                label: "繼續前進",
                font: font,
                fontSize: 28f,
                bgColor: PlusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(380f, 78f));

            Transform contTrans = FindChildRecursive(eventPanel.transform, "EventContinue_Btn");
            if (contTrans is RectTransform contRt)
            {
                contRt.anchorMin = new Vector2(0.5f, 0f);
                contRt.anchorMax = new Vector2(0.5f, 0f);
                contRt.pivot = new Vector2(0.5f, 0.5f);
                contRt.anchoredPosition = new Vector2(0f, 145f);
                contTrans.gameObject.SetActive(false);
            }

            // 4. 事件 #5「走私客的暗格」背包道具挑選面板 EventSmuggler_Bar（5 格網格 + 返回鈕，預設隱藏）
            DestroyChildIfExists(eventPanel.transform, "EventSmuggler_Bar");
            GameObject smugglerBar = CreateUIObject("EventSmuggler_Bar", eventPanel.transform);
            RectTransform smugRt = smugglerBar.GetComponent<RectTransform>();
            smugRt.anchorMin = new Vector2(0.5f, 0f);
            smugRt.anchorMax = new Vector2(0.5f, 0f);
            smugRt.pivot = new Vector2(0.5f, 0.5f);
            smugRt.anchoredPosition = new Vector2(0f, 235f);
            smugRt.sizeDelta = new Vector2(1540f, 260f);

            VerticalLayoutGroup smugVlg = smugglerBar.AddComponent<VerticalLayoutGroup>();
            smugVlg.childAlignment = TextAnchor.MiddleCenter;
            smugVlg.spacing = 16f;
            smugVlg.childControlWidth = false;
            smugVlg.childControlHeight = false;
            smugVlg.childForceExpandWidth = false;
            smugVlg.childForceExpandHeight = false;

            GameObject smugGridObj = CreateUIObject("SmugglerItems_Grid", smugglerBar.transform);
            RectTransform smugGridRt = smugGridObj.GetComponent<RectTransform>();
            smugGridRt.sizeDelta = new Vector2(1500f, 168f);

            GridLayoutGroup smugGrid = smugGridObj.AddComponent<GridLayoutGroup>();
            smugGrid.cellSize = new Vector2(470f, 74f);
            smugGrid.spacing = new Vector2(20f, 14f);
            smugGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            smugGrid.constraintCount = 3;
            smugGrid.childAlignment = TextAnchor.MiddleCenter;

            for (int i = 0; i < 5; i++)
            {
                CreateButton(
                    $"SmugglerItem_Btn_{i}",
                    smugGridObj.transform,
                    label: $"交出道具 {i + 1}（換 +6 金）",
                    font: font,
                    fontSize: 22f,
                    bgColor: MinusBtnColor,
                    btnSprite: uiSprite,
                    anchoredPos: Vector2.zero,
                    sizeDelta: new Vector2(470f, 74f));

                Transform itemBtnTrans = FindChildRecursive(smugGridObj.transform, $"SmugglerItem_Btn_{i}");
                TMP_Text itemTmp = itemBtnTrans != null ? itemBtnTrans.GetComponentInChildren<TMP_Text>(true) : null;
                if (itemTmp != null)
                {
                    itemTmp.enableAutoSizing = true;
                    itemTmp.fontSizeMin = 17f;
                    itemTmp.fontSizeMax = 23f;
                }
            }

            CreateButton(
                "SmugglerCancel_Btn",
                smugglerBar.transform,
                label: "返回選項",
                font: font,
                fontSize: 24f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(260f, 62f));

            LayoutRebuilder.ForceRebuildLayoutImmediate(barRt);
            LayoutRebuilder.ForceRebuildLayoutImmediate(smugRt);
            smugglerBar.SetActive(false);
        }

        private static GameObject BuildOrRebuildTieDecisionPanel(Transform battlePanelTransform)
        {
            DestroyChildIfExists(battlePanelTransform, "TieDecisionPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("TieDecisionPanel", battlePanelTransform, uiSprite);
            GameObject card = CreatePopupCard("TieDecisionCard", overlay.transform, new Vector2(1060f, 540f), uiSprite);

            CreateTMPText(
                "TieDecisionTitle_Text",
                card.transform,
                text: "雙方平手！不扣血——選擇下一手方案：",
                font: font,
                fontSize: 32f,
                color: new Color(1.0f, 0.84f, 0.42f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 200f),
                sizeDelta: new Vector2(960f, 64f));

            CreateButton(
                "TieRaiseHeal_Btn",
                card.transform,
                label: "加倍（4血）｜贏回 2 HP（滿血改獲 +4 金）",
                font: font,
                fontSize: 26f,
                bgColor: PlusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, 100f),
                sizeDelta: new Vector2(860f, 74f));

            CreateButton(
                "TieRaiseItem_Btn",
                card.transform,
                label: "加倍（4血）｜贏拿隨機道具",
                font: font,
                fontSize: 26f,
                bgColor: RaiseBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, 10f),
                sizeDelta: new Vector2(860f, 74f));

            CreateButton(
                "TieRaiseUpgrade_Btn",
                card.transform,
                label: "加倍（4血）｜贏強化 1 件道具（全滿級改獲 +4 金）",
                font: font,
                fontSize: 26f,
                bgColor: MinusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -80f),
                sizeDelta: new Vector2(860f, 74f));

            CreateButton(
                "TieDecline_Btn",
                card.transform,
                label: "拒絕加倍｜平穩發下一手（2血）",
                font: font,
                fontSize: 26f,
                bgColor: FoldBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -175f),
                sizeDelta: new Vector2(860f, 74f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject BuildOrRebuildItemOverflowPanel(Transform parentCanvasTransform)
        {
            if (parentCanvasTransform == null) return null;
            DestroyChildIfExists(parentCanvasTransform, "ItemOverflowPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("ItemOverflowPanel", parentCanvasTransform, uiSprite);
            GameObject card = CreatePopupCard("ItemOverflowCard", overlay.transform, new Vector2(1140f, 600f), uiSprite);

            CreateTMPText(
                "OverflowNewItem_Text",
                card.transform,
                text: "背包已滿（4/4）！獲得新道具，請選擇放棄或替換現有道具：",
                font: font,
                fontSize: 24f,
                color: new Color(1.0f, 0.86f, 0.48f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 200f),
                sizeDelta: new Vector2(1040f, 140f));

            Vector2[] slotPositions =
            {
                new Vector2(-265f, 45f),
                new Vector2(265f, 45f),
                new Vector2(-265f, -55f),
                new Vector2(265f, -55f)
            };

            for (int i = 0; i < 4; i++)
            {
                CreateButton(
                    $"OverflowReplace_Btn_{i}",
                    card.transform,
                    label: $"替換道具格 {i + 1}",
                    font: font,
                    fontSize: 22f,
                    bgColor: MinusBtnColor,
                    btnSprite: uiSprite,
                    anchoredPos: slotPositions[i],
                    sizeDelta: new Vector2(500f, 78f));
            }

            CreateButton(
                "OverflowAbandon_Btn",
                card.transform,
                label: "放棄新道具（+4 金）",
                font: font,
                fontSize: 26f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -195f),
                sizeDelta: new Vector2(460f, 78f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        private static GameObject CreateFullScreenOverlay(string name, Transform parent, Sprite uiSprite)
        {
            GameObject overlay = CreateUIObject(name, parent);
            RectTransform rt = overlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image dim = overlay.AddComponent<Image>();
            dim.sprite = uiSprite;
            dim.type = Image.Type.Sliced;
            dim.color = OverlayDimColor;
            dim.raycastTarget = true;
            return overlay;
        }

        private static GameObject CreatePopupCard(string name, Transform parent, Vector2 sizeDelta, Sprite uiSprite)
        {
            GameObject card = CreateUIObject(name, parent);
            RectTransform rt = card.GetComponent<RectTransform>();
            SetCenteredRect(rt, Vector2.zero, sizeDelta);

            Image bg = card.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = PopupCardColor;
            bg.raycastTarget = true;
            return card;
        }

        private static TMP_FontAsset LoadFontAsset()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            return font != null ? font : TMP_Settings.defaultFontAsset;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform existing = FindChildRecursive(parent, childName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        private static GameObject BuildOrRebuildInkClothPanel(Transform battlePanelTransform)
        {
            Transform existing = FindChildRecursive(battlePanelTransform, "InkClothAdjustPanel");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject panelObj = CreateUIObject("InkClothAdjustPanel", battlePanelTransform);
            RectTransform panelRect = panelObj.GetComponent<RectTransform>();
            SetCenteredRect(panelRect, new Vector2(-160f, -453f), new Vector2(1060f, 88f));

            Image panelBg = panelObj.AddComponent<Image>();
            panelBg.sprite = uiSprite;
            panelBg.type = Image.Type.Sliced;
            panelBg.color = PanelBgColor;

            // 1. InkClothHint_Text（TMP 提示文字）
            CreateTMPText(
                "InkClothHint_Text",
                panelRect,
                text: "請選擇 +1 或 -1 調整點數",
                font: font,
                fontSize: 24f,
                color: new Color(1.0f, 0.86f, 0.48f, 1.0f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: new Vector2(-205f, 0f),
                sizeDelta: new Vector2(600f, 70f));

            // 2. RankPlus_Btn（點數 +1）
            CreateButton(
                "RankPlus_Btn",
                panelRect,
                label: "點數 +1",
                font: font,
                fontSize: 24f,
                bgColor: PlusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(175f, 0f),
                sizeDelta: new Vector2(130f, 62f));

            // 3. RankMinus_Btn（點數 -1）
            CreateButton(
                "RankMinus_Btn",
                panelRect,
                label: "點數 -1",
                font: font,
                fontSize: 24f,
                bgColor: MinusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(320f, 0f),
                sizeDelta: new Vector2(130f, 62f));

            // 註：CancelItem_Btn 已移出本面板（本面板只在擦拭布 ±1 時顯示，放在這裡會導致其他道具選牌時看不到取消鍵）

            // 預設取消勾選隱藏
            panelObj.SetActive(false);
            return panelObj;
        }

        /// <summary>
        /// 在 Bottom_PlayerArea（舊 Swap_Btn 位置、緊鄰開牌鈕）建立獨立的「取消道具」按鈕，
        /// 由 GameManager.UpdateInteractionStates 在任何選牌型道具進行中顯示。
        /// </summary>
        private static Button BuildOrRebuildCancelButton(Transform battlePanelTransform)
        {
            Transform existing = FindChildRecursive(battlePanelTransform, "CancelItem_Btn");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            Transform parent = FindChildRecursive(battlePanelTransform, "Bottom_PlayerArea");
            if (parent == null)
            {
                parent = battlePanelTransform;
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            CreateButton(
                "CancelItem_Btn",
                parent,
                label: "取消道具",
                font: font,
                fontSize: 26f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(615f, 55f),
                sizeDelta: new Vector2(175f, 72f));

            Transform created = FindChildRecursive(parent, "CancelItem_Btn");
            if (created == null)
            {
                return null;
            }

            created.gameObject.SetActive(false);
            return created.GetComponent<Button>();
        }

        /// <summary>
        /// 確保 ItemBar 至少有 targetCount 顆道具鈕（複製最後一顆），並調整寬度避免溢出。
        /// </summary>
        private static void EnsureItemBarSlotCount(Transform battlePanelTransform, int targetCount)
        {
            Transform itemBar = FindChildRecursive(battlePanelTransform, "ItemBar");
            if (itemBar == null || itemBar.childCount == 0)
            {
                return;
            }

            Transform template = itemBar.GetChild(itemBar.childCount - 1);
            while (itemBar.childCount < targetCount)
            {
                GameObject clone = Object.Instantiate(template.gameObject, itemBar);
                clone.name = $"ItemSlot_Btn_{itemBar.childCount - 1}";
                Undo.RegisterCreatedObjectUndo(clone, "Add ItemSlot_Btn");

                TMP_Text label = clone.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.text = $"道具格 {itemBar.childCount}";
                }
            }

            RectTransform barRect = itemBar as RectTransform;
            if (barRect != null)
            {
                Undo.RecordObject(barRect, "Resize ItemBar");
                barRect.sizeDelta = new Vector2(Mathf.Max(barRect.sizeDelta.x, 960f), barRect.sizeDelta.y);
            }

            HorizontalLayoutGroup layout = itemBar.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                Undo.RecordObject(layout, "Adjust ItemBar Spacing");
                layout.spacing = 20f;
            }

            for (int i = 0; i < itemBar.childCount; i++)
            {
                RectTransform slot = itemBar.GetChild(i) as RectTransform;
                if (slot != null)
                {
                    Undo.RecordObject(slot, "Resize ItemSlot");
                    slot.sizeDelta = new Vector2(220f, slot.sizeDelta.y);
                }
            }

            if (barRect != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(barRect);
            }
        }

        /// <summary>
        /// 放大戰鬥提示橫幅（34~38pt 粗體亮金字＋半透明深底），強制底圖與文字 raycastTarget = false 完全不擋選牌，
        /// 並於橫幅右側建立獨立可點擊的 [ 取消 ] 按鈕（僅在道具選目標模式顯示）。
        /// </summary>
        private static Button EnsurePhaseMsgBoxAndCancelButton(Transform battlePanelTransform)
        {
            // 清除舊版位於 Bottom_PlayerArea 的 CancelItem_Btn
            DestroyChildIfExists(battlePanelTransform, "CancelItem_Btn");

            Transform msgText = FindChildRecursive(battlePanelTransform, "PhaseMsg_Text");
            if (msgText == null)
            {
                return null;
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Transform box = msgText.parent != null && msgText.parent.name == "PhaseMsg_Box"
                ? msgText.parent
                : null;

            if (box == null)
            {
                RectTransform textRect = msgText as RectTransform;
                GameObject boxObj = CreateUIObject("PhaseMsg_Box", msgText.parent);
                RectTransform boxRect = boxObj.GetComponent<RectTransform>();
                SetCenteredRect(boxRect, new Vector2(0f, -110f), new Vector2(1320f, 60f));
                boxObj.transform.SetSiblingIndex(msgText.GetSiblingIndex());

                Image boxImg = boxObj.AddComponent<Image>();
                boxImg.sprite = uiSprite;
                boxImg.type = Image.Type.Sliced;
                boxImg.color = new Color(0.04f, 0.05f, 0.08f, 0.90f);
                boxImg.raycastTarget = false;

                Undo.SetTransformParent(msgText, boxObj.transform, "Wrap PhaseMsg_Text");
                box = boxObj.transform;
            }
            else
            {
                // 移除舊版掛在 PhaseMsg_Box 上的 Button，確保橫幅完全不攔截滑鼠點擊
                Button legacyBoxBtn = box.GetComponent<Button>();
                if (legacyBoxBtn != null)
                {
                    Undo.DestroyObjectImmediate(legacyBoxBtn);
                }

                Image existingImg = box.GetComponent<Image>();
                if (existingImg != null)
                {
                    Undo.RecordObject(existingImg, "Disable PhaseMsg_Box RaycastTarget");
                    existingImg.color = new Color(0.04f, 0.05f, 0.08f, 0.90f);
                    existingImg.raycastTarget = false;
                }

                if (box is RectTransform boxRt)
                {
                    Undo.RecordObject(boxRt, "Resize PhaseMsg_Box Single-Line");
                    boxRt.anchoredPosition = new Vector2(0f, -110f);
                    boxRt.sizeDelta = new Vector2(1320f, 60f);
                }
            }

            RectTransform innerRect = msgText as RectTransform;
            if (innerRect != null)
            {
                Undo.RecordObject(innerRect, "Stretch PhaseMsg_Text");
                innerRect.anchorMin = Vector2.zero;
                innerRect.anchorMax = Vector2.one;
                innerRect.pivot = new Vector2(0.5f, 0.5f);
                innerRect.offsetMin = new Vector2(24f, 4f);
                innerRect.offsetMax = new Vector2(-160f, -4f);
            }

            TMP_Text tmp = msgText.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                Undo.RecordObject(tmp, "Configure PhaseMsg_Text Single-Line");
                tmp.fontStyle = FontStyles.Bold;
                tmp.color = new Color(1.0f, 0.92f, 0.62f, 1f);
                tmp.fontSize = 28f;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 22f;
                tmp.fontSizeMax = 30f;
                tmp.raycastTarget = false;
            }

            // 橫幅右側獨立 [ 取消 ] 按鈕（raycastTarget = true，僅於選目標模式顯示）
            CreateButton(
                "CancelItem_Btn",
                box,
                label: "[ 取消 ]",
                font: font,
                fontSize: 22f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(136f, 44f));

            Transform cancelTrans = FindChildRecursive(box, "CancelItem_Btn");
            if (cancelTrans is RectTransform cancelRt)
            {
                cancelRt.anchorMin = new Vector2(1f, 0.5f);
                cancelRt.anchorMax = new Vector2(1f, 0.5f);
                cancelRt.pivot = new Vector2(1f, 0.5f);
                cancelRt.anchoredPosition = new Vector2(-12f, 0f);
                cancelTrans.gameObject.SetActive(false);
            }

            box.gameObject.SetActive(false);
            return cancelTrans != null ? cancelTrans.GetComponent<Button>() : null;
        }

        private static void WidenBossNameText(Transform battlePanelTransform)
        {
            Transform bossName = FindChildRecursive(battlePanelTransform, "BossName_Text");
            if (bossName == null)
            {
                return;
            }

            RectTransform rect = bossName as RectTransform;
            if (rect != null)
            {
                Undo.RecordObject(rect, "Widen BossName_Text");
                rect.anchoredPosition = new Vector2(-320f, rect.anchoredPosition.y);
                rect.sizeDelta = new Vector2(440f, rect.sizeDelta.y);
            }

            TMP_Text tmp = bossName.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                Undo.RecordObject(tmp, "AutoSize BossName_Text");
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 24f;
                tmp.fontSizeMax = 38f;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        /// <summary>
        /// 在 BattlePanel 右側未佔用固定欄位建立純資料情報面板 BattleInspectorPanel（300 x 960），
        /// 並將左半牌桌三區統一收斂至寬 1560px（x = -940..+620），與右側情報欄（x = +640..+940）保留 20px 垂直淨空、零重疊。
        /// </summary>
        private static BattleInspectorPanelController BuildOrRebuildBattleInspectorPanel(Transform battlePanelTransform)
        {
            DestroyChildIfExists(battlePanelTransform, "BattleInspectorPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 1. 將上／中／下三牌區右側內縮 340px（左 20px、右 340px -> 寬 1560px，local 半寬 780px）
            string[] sectionNames = { "Top_BossArea", "Middle_CommunityArea", "Bottom_PlayerArea" };
            for (int i = 0; i < sectionNames.Length; i++)
            {
                Transform sec = FindChildRecursive(battlePanelTransform, sectionNames[i]);
                if (sec is RectTransform secRt)
                {
                    Undo.RecordObject(secRt, $"Reserve Right Column on {sectionNames[i]}");
                    secRt.offsetMin = new Vector2(20f, secRt.offsetMin.y);
                    secRt.offsetMax = new Vector2(-340f, secRt.offsetMax.y);
                }
            }

            // 2. 微調三區內子物件橫向座標，確保在 1560px 寬內與大型 BetStake_Box、按鈕、卡牌完全零重疊
            Transform intentTrans = FindChildRecursive(battlePanelTransform, "IntentDesc_Text");
            if (intentTrans is RectTransform intentRt)
            {
                Undo.RecordObject(intentRt, "Adjust IntentDesc_Text");
                intentRt.anchoredPosition = new Vector2(475f, intentRt.anchoredPosition.y);
                intentRt.sizeDelta = new Vector2(530f, intentRt.sizeDelta.y);
            }

            Transform bossNameTrans = FindChildRecursive(battlePanelTransform, "BossName_Text");
            if (bossNameTrans is RectTransform bossNameRt)
            {
                Undo.RecordObject(bossNameRt, "Adjust BossName_Text");
                bossNameRt.anchoredPosition = new Vector2(-360f, bossNameRt.anchoredPosition.y);
                bossNameRt.sizeDelta = new Vector2(360f, bossNameRt.sizeDelta.y);
            }

            Transform bossHpTrans = FindChildRecursive(battlePanelTransform, "BossHP_Text");
            if (bossHpTrans is RectTransform bossHpRt)
            {
                Undo.RecordObject(bossHpRt, "Adjust BossHP_Text");
                bossHpRt.anchoredPosition = new Vector2(-360f, bossHpRt.anchoredPosition.y);
                bossHpRt.sizeDelta = new Vector2(360f, bossHpRt.sizeDelta.y);
            }

            Transform commRowTrans = FindChildRecursive(battlePanelTransform, "Community_Row");
            if (commRowTrans is RectTransform commRowRt)
            {
                Undo.RecordObject(commRowRt, "Offset Community_Row Left for BetStake_Box");
                commRowRt.anchoredPosition = new Vector2(-160f, commRowRt.anchoredPosition.y);
            }

            Transform phaseBox = FindChildRecursive(battlePanelTransform, "PhaseMsg_Box");
            if (phaseBox is RectTransform phaseBoxRt)
            {
                Undo.RecordObject(phaseBoxRt, "Fit PhaseMsg_Box in 1560px Area");
                phaseBoxRt.anchoredPosition = new Vector2(0f, phaseBoxRt.anchoredPosition.y);
                phaseBoxRt.sizeDelta = new Vector2(1320f, phaseBoxRt.sizeDelta.y);
            }

            Transform handRankTrans = FindChildRecursive(battlePanelTransform, "HandRank_Text");
            if (handRankTrans is RectTransform handRankRt)
            {
                Undo.RecordObject(handRankRt, "Adjust HandRank_Text");
                handRankRt.anchoredPosition = new Vector2(-470f, handRankRt.anchoredPosition.y);
                handRankRt.sizeDelta = new Vector2(370f, handRankRt.sizeDelta.y);
            }

            Transform playerRowTrans = FindChildRecursive(battlePanelTransform, "PlayerHand_Row");
            if (playerRowTrans is RectTransform playerRowRt)
            {
                Undo.RecordObject(playerRowRt, "Adjust PlayerHand_Row");
                playerRowRt.anchoredPosition = new Vector2(-95f, playerRowRt.anchoredPosition.y);
            }

            Transform showdownTrans = FindChildRecursive(battlePanelTransform, "Showdown_Btn");
            if (showdownTrans is RectTransform showdownRt)
            {
                Undo.RecordObject(showdownRt, "Adjust Showdown_Btn");
                showdownRt.anchoredPosition = new Vector2(410f, showdownRt.anchoredPosition.y);
                showdownRt.sizeDelta = new Vector2(190f, showdownRt.sizeDelta.y);
            }

            // 3. 建立右側固定情報欄 BattleInspectorPanel（Top-Right，寬 300、高 960，畫面 x = +640..+940）
            GameObject panelObj = CreateUIObject("BattleInspectorPanel", battlePanelTransform);
            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(1f, 1f);
            panelRt.anchorMax = new Vector2(1f, 1f);
            panelRt.pivot = new Vector2(1f, 1f);
            panelRt.anchoredPosition = new Vector2(-20f, -90f);
            panelRt.sizeDelta = new Vector2(300f, 960f);

            Image bg = panelObj.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.07f, 0.08f, 0.12f, 0.94f);
            bg.raycastTarget = false;

            Outline outline = panelObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.46f, 0.54f, 0.70f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);

            VerticalLayoutGroup vlg = panelObj.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(16, 16, 18, 18);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // 標題
            CreateTMPText(
                "InspectorTitle_Text",
                panelObj.transform,
                text: "對局情報總覽",
                font: font,
                fontSize: 25f,
                color: new Color(1.0f, 0.86f, 0.48f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(268f, 46f));

            TMP_Text titleTmp = FindChildComponent<TMP_Text>(panelObj.transform, "InspectorTitle_Text");
            if (titleTmp != null)
            {
                titleTmp.enableAutoSizing = true;
                titleTmp.fontSizeMin = 19f;
                titleTmp.fontSizeMax = 26f;
                titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 標籤列
            CreateTMPText(
                "InspectorTags_Text",
                panelObj.transform,
                text: "對手：墨（第 1 次相遇）",
                font: font,
                fontSize: 18f,
                color: new Color(0.49f, 0.78f, 1.0f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(268f, 40f));

            TMP_Text tagsTmp = FindChildComponent<TMP_Text>(panelObj.transform, "InspectorTags_Text");
            if (tagsTmp != null)
            {
                tagsTmp.fontStyle = FontStyles.Normal;
                tagsTmp.enableAutoSizing = true;
                tagsTmp.fontSizeMin = 14f;
                tagsTmp.fontSizeMax = 19f;
                tagsTmp.textWrappingMode = TextWrappingModes.Normal;
            }

            // 分隔線
            GameObject divider = CreateUIObject("InspectorDivider", panelObj.transform);
            RectTransform divRt = divider.GetComponent<RectTransform>();
            divRt.sizeDelta = new Vector2(268f, 2f);
            Image divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.45f, 0.52f, 0.68f, 0.55f);
            divImg.raycastTarget = false;

            // 主說明內容（自動換行＋防爆框）
            CreateTMPText(
                "InspectorBody_Text",
                panelObj.transform,
                text: "滑鼠移至道具或場上牌面可檢視詳細情報。",
                font: font,
                fontSize: 19f,
                color: new Color(0.92f, 0.94f, 0.98f, 1f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(268f, 796f));

            TMP_Text bodyTmp = FindChildComponent<TMP_Text>(panelObj.transform, "InspectorBody_Text");
            if (bodyTmp != null)
            {
                bodyTmp.fontStyle = FontStyles.Normal;
                bodyTmp.enableAutoSizing = true;
                bodyTmp.fontSizeMin = 15f;
                bodyTmp.fontSizeMax = 20f;
                bodyTmp.textWrappingMode = TextWrappingModes.Normal;
                bodyTmp.overflowMode = TextOverflowModes.Ellipsis;
            }

            // 掛載並綁定純資料控制器 BattleInspectorPanelController
            BattleInspectorPanelController ctrl = panelObj.AddComponent<BattleInspectorPanelController>();
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            List<string> dummyWarnings = new List<string>();
            SetObjRef(ctrlSo, "titleText", titleTmp, dummyWarnings);
            SetObjRef(ctrlSo, "tagsText", tagsTmp, dummyWarnings);
            SetObjRef(ctrlSo, "bodyText", bodyTmp, dummyWarnings);
            ctrlSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(ctrl);

            LayoutRebuilder.ForceRebuildLayoutImmediate(panelRt);
            return ctrl;
        }

        private static void AttachAndWireBattleHoverInspectables(Transform battlePanelTransform, GameManager gameManager)
        {
            WireHoverGroup(FindChildRecursive(battlePanelTransform, "ItemBar"), InspectTargetKind.InventorySlot, gameManager);
            WireHoverGroup(FindChildRecursive(battlePanelTransform, "BossHand_Row"), InspectTargetKind.BossCard, gameManager);
            WireHoverGroup(FindChildRecursive(battlePanelTransform, "Community_Row"), InspectTargetKind.CommunityCard, gameManager);
            WireHoverGroup(FindChildRecursive(battlePanelTransform, "PlayerHand_Row"), InspectTargetKind.PlayerCard, gameManager);
        }

        private static void WireHoverGroup(Transform parent, InspectTargetKind kind, GameManager gameManager)
        {
            if (parent == null) return;

            for (int i = 0; i < parent.childCount; i++)
            {
                GameObject child = parent.GetChild(i).gameObject;
                UIHoverInspectable hover = GetOrAddComponent<UIHoverInspectable>(child);
                SerializedObject so = new SerializedObject(hover);
                SerializedProperty gmProp = so.FindProperty("gameManager");
                SerializedProperty kindProp = so.FindProperty("targetKind");
                SerializedProperty idxProp = so.FindProperty("slotIndex");

                if (gmProp != null) gmProp.objectReferenceValue = gameManager;
                if (kindProp != null) kindProp.enumValueIndex = (int)kind;
                if (idxProp != null) idxProp.intValue = i;

                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(hover);
            }
        }

        /// <summary>
        /// 在 BattlePanel 最上層建立勝負與扣血衝擊大字橫幅 ResolutionBanner_Overlay（全螢幕點擊或空白鍵關閉）。
        /// </summary>
        private static GameObject BuildOrRebuildResolutionBannerOverlay(Transform battlePanelTransform)
        {
            DestroyChildIfExists(battlePanelTransform, "ResolutionBanner_Overlay");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateUIObject("ResolutionBanner_Overlay", battlePanelTransform);
            RectTransform overlayRt = overlay.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            // 全螢幕透明微壓暗點擊接收層（alpha 0.35）
            GameObject dismissObj = CreateUIObject("FullScreenDismiss_Btn", overlay.transform);
            RectTransform dimRt = dismissObj.GetComponent<RectTransform>();
            dimRt.anchorMin = Vector2.zero;
            dimRt.anchorMax = Vector2.one;
            dimRt.offsetMin = Vector2.zero;
            dimRt.offsetMax = Vector2.zero;

            Image dimImg = dismissObj.AddComponent<Image>();
            dimImg.color = new Color(0.02f, 0.02f, 0.04f, 0.35f);
            dimImg.raycastTarget = true;

            Button dismissBtn = dismissObj.AddComponent<Button>();
            dismissBtn.transition = Selectable.Transition.None;
            dismissBtn.targetGraphic = dimImg;

            // 中央衝擊大字橫幅（1200 x 280，raycastTarget = false 讓點橫幅本身也由全屏層接收關閉）
            GameObject card = CreateUIObject("ResolutionBanner_Card", overlay.transform);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            SetCenteredRect(cardRt, Vector2.zero, new Vector2(1200f, 280f));

            Image cardBg = card.AddComponent<Image>();
            cardBg.sprite = uiSprite;
            cardBg.type = Image.Type.Sliced;
            cardBg.color = new Color(0.06f, 0.07f, 0.11f, 0.96f);
            cardBg.raycastTarget = false;

            Outline cardOutline = card.AddComponent<Outline>();
            cardOutline.effectColor = new Color(0.92f, 0.72f, 0.28f, 0.92f);
            cardOutline.effectDistance = new Vector2(3f, -3f);

            // 主標（扣血與勝負，52~60pt 粗體）
            CreateTMPText(
                "ResolutionHeadline_Text",
                card.transform,
                text: "墨 -4 HP！（四條 ×2 暴擊）",
                font: font,
                fontSize: 56f,
                color: new Color(1.0f, 0.88f, 0.36f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 64f),
                sizeDelta: new Vector2(1120f, 96f));
            TMP_Text headTmp = FindChildComponent<TMP_Text>(card.transform, "ResolutionHeadline_Text");
            if (headTmp != null)
            {
                headTmp.enableAutoSizing = true;
                headTmp.fontSizeMin = 40f;
                headTmp.fontSizeMax = 60f;
                headTmp.textWrappingMode = TextWrappingModes.NoWrap;
                headTmp.raycastTarget = false;
            }

            // 副標（牌型與烙印觸發明細，26~30pt）
            CreateTMPText(
                "ResolutionDetail_Text",
                card.transform,
                text: "你（四條） vs 墨（兩對）｜血契回2血、鍍金+4金",
                font: font,
                fontSize: 28f,
                color: new Color(0.94f, 0.95f, 0.98f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, -24f),
                sizeDelta: new Vector2(1120f, 76f));
            TMP_Text detailTmp = FindChildComponent<TMP_Text>(card.transform, "ResolutionDetail_Text");
            if (detailTmp != null)
            {
                detailTmp.fontStyle = FontStyles.Normal;
                detailTmp.enableAutoSizing = true;
                detailTmp.fontSizeMin = 22f;
                detailTmp.fontSizeMax = 30f;
                detailTmp.textWrappingMode = TextWrappingModes.Normal;
                detailTmp.raycastTarget = false;
            }

            // 底部小提示（20pt 淡灰）
            CreateTMPText(
                "ResolutionHint_Text",
                card.transform,
                text: "點擊畫面任意處或按空白鍵繼續",
                font: font,
                fontSize: 20f,
                color: new Color(0.76f, 0.80f, 0.86f, 0.92f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, -104f),
                sizeDelta: new Vector2(1120f, 36f));
            TMP_Text hintTmp = FindChildComponent<TMP_Text>(card.transform, "ResolutionHint_Text");
            if (hintTmp != null)
            {
                hintTmp.fontStyle = FontStyles.Normal;
                hintTmp.raycastTarget = false;
            }

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        /// <summary>
        /// 建立輕量底部 Boss 對話字幕條 BossSubtitleBar（全螢幕透明點擊推進層 ＋ 底部 1280x200 字幕條，無 2D 立繪、無全螢幕黑幕）。
        /// 置於主 Canvas 獨立層級，不受牌桌 isPresenting 輸入鎖影響。
        /// </summary>
        private static BossSubtitleBarController BuildOrRebuildBossSubtitleBar(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            // 移除舊版全螢幕 BossIntroPanel（避免 2D 重型遮罩殘留）
            DestroyChildIfExists(canvasTransform, "BossIntroPanel");
            DestroyChildIfExists(canvasTransform, "BossSubtitleBar");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 根容器鋪滿全螢幕以承載透明點擊推進層（無全屏黑幕）
            GameObject rootObj = CreateUIObject("BossSubtitleBar", canvasTransform);
            RectTransform rootRt = rootObj.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            CanvasGroup cg = rootObj.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // 1. 全螢幕透明點擊推進層（置於最底層、低於右上 [ 跳過 ] 按鈕，點畫面任何角落皆可補完／下一句）
            GameObject advanceObj = CreateUIObject("SubtitleFullScreenAdvance_Btn", rootObj.transform);
            RectTransform advRt = advanceObj.GetComponent<RectTransform>();
            advRt.anchorMin = Vector2.zero;
            advRt.anchorMax = Vector2.one;
            advRt.offsetMin = Vector2.zero;
            advRt.offsetMax = Vector2.zero;
            Image advImg = advanceObj.AddComponent<Image>();
            advImg.color = new Color(0f, 0f, 0f, 0f);
            advImg.raycastTarget = true;
            Button advanceBtn = advanceObj.AddComponent<Button>();
            advanceBtn.transition = Selectable.Transition.None;
            advanceBtn.targetGraphic = advImg;

            // 2. 底部半透明字幕條本體（Bottom-Center，1280 x 200，raycastTarget = false 讓點字幕條也由全屏層接收）
            GameObject barObj = CreateUIObject("SubtitleCard_Box", rootObj.transform);
            RectTransform barRt = barObj.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0f);
            barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(0f, 125f);
            barRt.sizeDelta = new Vector2(1280f, 200f);

            Image barBg = barObj.AddComponent<Image>();
            barBg.sprite = uiSprite;
            barBg.type = Image.Type.Sliced;
            barBg.color = new Color(0.04f, 0.05f, 0.08f, 0.91f);
            barBg.raycastTarget = false;

            Outline barOutline = barObj.AddComponent<Outline>();
            barOutline.effectColor = new Color(0.42f, 0.48f, 0.60f, 0.85f);
            barOutline.effectDistance = new Vector2(2f, -2f);

            // 頂部強調色條
            GameObject accentObj = CreateUIObject("Accent_Bar", barObj.transform);
            RectTransform accRt = accentObj.GetComponent<RectTransform>();
            accRt.anchorMin = new Vector2(0f, 1f);
            accRt.anchorMax = new Vector2(1f, 1f);
            accRt.pivot = new Vector2(0.5f, 1f);
            accRt.anchoredPosition = Vector2.zero;
            accRt.sizeDelta = new Vector2(0f, 5f);
            Image accentImg = accentObj.AddComponent<Image>();
            accentImg.color = new Color(0.28f, 0.42f, 0.48f, 1f);
            accentImg.raycastTarget = false;

            // 角色名稱（左上）
            CreateTMPText(
                "SpeakerName_Text",
                barObj.transform,
                text: "墨（第 1 次相遇）",
                font: font,
                fontSize: 30f,
                color: new Color(1.0f, 0.86f, 0.48f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(400f, 40f));
            TMP_Text nameTmp = FindChildComponent<TMP_Text>(barObj.transform, "SpeakerName_Text");
            if (nameTmp != null)
            {
                RectTransform rt = nameTmp.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(28f, -14f);
                nameTmp.enableAutoSizing = true;
                nameTmp.fontSizeMin = 22f;
                nameTmp.fontSizeMax = 30f;
                nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 副標頭銜（名牌右側）
            CreateTMPText(
                "SpeakerSubtitle_Text",
                barObj.transform,
                text: "染墨前廳・莊家｜第一階段：墨蝕",
                font: font,
                fontSize: 19f,
                color: new Color(0.68f, 0.80f, 0.88f, 0.95f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(620f, 36f));
            TMP_Text subTmp = FindChildComponent<TMP_Text>(barObj.transform, "SpeakerSubtitle_Text");
            if (subTmp != null)
            {
                RectTransform rt = subTmp.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(430f, -16f);
                subTmp.fontStyle = FontStyles.Normal;
                subTmp.enableAutoSizing = true;
                subTmp.fontSizeMin = 15f;
                subTmp.fontSizeMax = 20f;
                subTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            // 對話正文
            CreateTMPText(
                "DialogueBody_Text",
                barObj.transform,
                text: "",
                font: font,
                fontSize: 25f,
                color: new Color(0.95f, 0.96f, 0.98f, 1f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero);
            TMP_Text bodyTmp = FindChildComponent<TMP_Text>(barObj.transform, "DialogueBody_Text");
            if (bodyTmp != null)
            {
                RectTransform rt = bodyTmp.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(28f, 40f);
                rt.offsetMax = new Vector2(-28f, -62f);
                bodyTmp.fontStyle = FontStyles.Normal;
                bodyTmp.enableAutoSizing = true;
                bodyTmp.fontSizeMin = 19f;
                bodyTmp.fontSizeMax = 26f;
                bodyTmp.textWrappingMode = TextWrappingModes.Normal;
            }

            // 右下角繼續提示
            CreateTMPText(
                "ContinueHint_Text",
                barObj.transform,
                text: "點擊畫面任意處或按空白鍵繼續 ▼",
                font: font,
                fontSize: 18f,
                color: new Color(0.95f, 0.84f, 0.52f, 0.92f),
                alignment: TextAlignmentOptions.MidlineRight,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(460f, 30f));
            TMP_Text hintTmp = FindChildComponent<TMP_Text>(barObj.transform, "ContinueHint_Text");
            if (hintTmp != null)
            {
                RectTransform rt = hintTmp.rectTransform;
                rt.anchorMin = new Vector2(1f, 0f);
                rt.anchorMax = new Vector2(1f, 0f);
                rt.pivot = new Vector2(1f, 0f);
                rt.anchoredPosition = new Vector2(-24f, 10f);
                hintTmp.fontStyle = FontStyles.Normal;
            }

            // 3. 右上角低調小按鈕 [ 跳過 ]（高於全螢幕透明推進層，點擊不誤觸推進）
            CreateButton(
                "SkipSubtitle_Btn",
                barObj.transform,
                label: "[ 跳過 ]",
                font: font,
                fontSize: 19f,
                bgColor: new Color(0.18f, 0.20f, 0.26f, 0.90f),
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(124f, 38f));
            Transform skipTrans = FindChildRecursive(barObj.transform, "SkipSubtitle_Btn");
            if (skipTrans is RectTransform skipRt)
            {
                skipRt.anchorMin = new Vector2(1f, 1f);
                skipRt.anchorMax = new Vector2(1f, 1f);
                skipRt.pivot = new Vector2(1f, 1f);
                skipRt.anchoredPosition = new Vector2(-18f, -14f);
                skipTrans.SetAsLastSibling();
            }

            BossSubtitleBarController ctrl = rootObj.AddComponent<BossSubtitleBarController>();
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            List<string> dummyWarnings = new List<string>();
            SetObjRef(ctrlSo, "canvasGroup", cg, dummyWarnings);
            SetObjRef(ctrlSo, "accentBarImage", accentImg, dummyWarnings);
            SetObjRef(ctrlSo, "speakerNameText", nameTmp, dummyWarnings);
            SetObjRef(ctrlSo, "speakerSubtitleText", subTmp, dummyWarnings);
            SetObjRef(ctrlSo, "dialogueBodyText", bodyTmp, dummyWarnings);
            SetObjRef(ctrlSo, "continueHintText", hintTmp, dummyWarnings);
            SetObjRef(ctrlSo, "advanceBarButton", advanceBtn, dummyWarnings);
            SetObjRef(ctrlSo, "skipButton", skipTrans != null ? skipTrans.GetComponent<Button>() : null, dummyWarnings);
            ctrlSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(ctrl);

            rootObj.transform.SetAsLastSibling();
            rootObj.SetActive(false);
            return ctrl;
        }

        /// <summary>
        /// 在主 Canvas 最上層建立全螢幕純黑 3 句短序章面板 ProloguePanel（預設隱藏）。
        /// </summary>
        private static PrologueController BuildOrRebuildProloguePanel(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            DestroyChildIfExists(canvasTransform, "ProloguePanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject panelObj = CreateUIObject("ProloguePanel", canvasTransform);
            RectTransform panelRt = panelObj.GetComponent<RectTransform>();
            panelRt.anchorMin = Vector2.zero;
            panelRt.anchorMax = Vector2.one;
            panelRt.offsetMin = Vector2.zero;
            panelRt.offsetMax = Vector2.zero;

            Image blackBg = panelObj.AddComponent<Image>();
            blackBg.color = new Color(0.01f, 0.01f, 0.02f, 1.0f);
            blackBg.raycastTarget = true;

            CanvasGroup panelCg = panelObj.AddComponent<CanvasGroup>();
            panelCg.alpha = 0f;
            panelCg.interactable = false;
            panelCg.blocksRaycasts = false;

            // 1. 全螢幕透明點擊推進層（底層，不攔截右上 [ 跳過 ]）
            GameObject advObj = CreateUIObject("PrologueFullScreenAdvance_Btn", panelObj.transform);
            RectTransform advRt = advObj.GetComponent<RectTransform>();
            advRt.anchorMin = Vector2.zero;
            advRt.anchorMax = Vector2.one;
            advRt.offsetMin = Vector2.zero;
            advRt.offsetMax = Vector2.zero;
            Image advImg = advObj.AddComponent<Image>();
            advImg.color = new Color(0f, 0f, 0f, 0f);
            advImg.raycastTarget = true;
            Button advBtn = advObj.AddComponent<Button>();
            advBtn.transition = Selectable.Transition.None;
            advBtn.targetGraphic = advImg;

            // 2. 中央大字序章文字（36~40pt 暖白／淡金，附獨立 CanvasGroup 供逐句 0.35s 淡入）
            CreateTMPText(
                "PrologueBody_Text",
                panelObj.transform,
                text: "入座即押上命火。火滅前，無人能離席。",
                font: font,
                fontSize: 38f,
                color: new Color(0.96f, 0.94f, 0.88f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 20f),
                sizeDelta: new Vector2(1380f, 300f));
            TMP_Text bodyTmp = FindChildComponent<TMP_Text>(panelObj.transform, "PrologueBody_Text");
            CanvasGroup textCg = null;
            if (bodyTmp != null)
            {
                bodyTmp.fontStyle = FontStyles.Normal;
                bodyTmp.richText = true;
                bodyTmp.enableAutoSizing = true;
                bodyTmp.fontSizeMin = 30f;
                bodyTmp.fontSizeMax = 40f;
                bodyTmp.lineSpacing = 12f;
                bodyTmp.raycastTarget = false;
                textCg = bodyTmp.gameObject.AddComponent<CanvasGroup>();
                textCg.alpha = 0f;
            }

            // 3. 底部淡灰小提示（18~20pt）
            CreateTMPText(
                "PrologueHint_Text",
                panelObj.transform,
                text: "點擊畫面任意處繼續",
                font: font,
                fontSize: 19f,
                color: new Color(0.72f, 0.75f, 0.80f, 0.85f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(640f, 38f));
            TMP_Text hintTmp = FindChildComponent<TMP_Text>(panelObj.transform, "PrologueHint_Text");
            if (hintTmp != null)
            {
                RectTransform rt = hintTmp.rectTransform;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(0f, 72f);
                hintTmp.fontStyle = FontStyles.Normal;
                hintTmp.raycastTarget = false;
            }

            // 4. 右上角獨立 [ 跳過 ] 按鈕（置於最上層，點擊直接結束序章）
            CreateButton(
                "SkipPrologue_Btn",
                panelObj.transform,
                label: "[ 跳過 ]",
                font: font,
                fontSize: 22f,
                bgColor: new Color(0.16f, 0.18f, 0.24f, 0.88f),
                btnSprite: uiSprite,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(148f, 50f));
            Transform skipTrans = FindChildRecursive(panelObj.transform, "SkipPrologue_Btn");
            if (skipTrans is RectTransform skipRt)
            {
                skipRt.anchorMin = new Vector2(1f, 1f);
                skipRt.anchorMax = new Vector2(1f, 1f);
                skipRt.pivot = new Vector2(1f, 1f);
                skipRt.anchoredPosition = new Vector2(-42f, -36f);
                skipTrans.SetAsLastSibling();
            }

            PrologueController ctrl = panelObj.AddComponent<PrologueController>();
            SerializedObject ctrlSo = new SerializedObject(ctrl);
            List<string> dummyWarnings = new List<string>();
            SetObjRef(ctrlSo, "panelCanvasGroup", panelCg, dummyWarnings);
            SetObjRef(ctrlSo, "textCanvasGroup", textCg, dummyWarnings);
            SetObjRef(ctrlSo, "prologueBodyText", bodyTmp, dummyWarnings);
            SetObjRef(ctrlSo, "continueHintText", hintTmp, dummyWarnings);
            SetObjRef(ctrlSo, "fullScreenAdvanceButton", advBtn, dummyWarnings);
            SetObjRef(ctrlSo, "skipButton", skipTrans != null ? skipTrans.GetComponent<Button>() : null, dummyWarnings);
            ctrlSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(ctrl);

            panelObj.transform.SetAsLastSibling();
            panelObj.SetActive(false);
            return ctrl;
        }

        /// <summary>
        /// 建立 2 欄垂直捲動式成就殿堂面板 AchievementsPanel（支援滑鼠滾輪，20 張卡片 2×10，頂部標題與底部關閉鈕固定不重疊）。
        /// </summary>
        private static GameObject BuildOrRebuildAchievementsPanel(Transform canvasTransform)
        {
            if (canvasTransform == null) return null;

            DestroyChildIfExists(canvasTransform, "AchievementsPanel");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject overlay = CreateFullScreenOverlay("AchievementsPanel", canvasTransform, uiSprite);
            GameObject card = CreatePopupCard("AchievementsCard", overlay.transform, new Vector2(1260f, 840f), uiSprite);

            // 頂部固定標題列
            CreateTMPText(
                "AchievementsTitle_Text",
                card.transform,
                text: "【成就殿堂】",
                font: font,
                fontSize: 34f,
                color: new Color(1.0f, 0.86f, 0.48f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 372f),
                sizeDelta: new Vector2(900f, 48f));

            CreateTMPText(
                "AchievementsProgress_Text",
                card.transform,
                text: "已解鎖：0 / 20（公開 15｜隱藏 5）",
                font: font,
                fontSize: 21f,
                color: new Color(0.70f, 0.84f, 0.94f, 1f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 326f),
                sizeDelta: new Vector2(960f, 34f));

            // 中央 ScrollRect（頂 +272、底 -224，與下方 CardBackSelector_Bar 留 17px 淨空）
            GameObject scrollObj = CreateUIObject("AchievementsScrollView", card.transform);
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            SetCenteredRect(scrollRt, new Vector2(0f, 24f), new Vector2(1180f, 496f));

            Image scrollBg = scrollObj.AddComponent<Image>();
            scrollBg.sprite = uiSprite;
            scrollBg.type = Image.Type.Sliced;
            scrollBg.color = new Color(0.05f, 0.06f, 0.09f, 0.92f);

            ScrollRect sr = scrollObj.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 35f;

            // Viewport + RectMask2D
            GameObject viewportObj = CreateUIObject("Viewport", scrollObj.transform);
            RectTransform vpRt = viewportObj.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(16f, 12f);
            vpRt.offsetMax = new Vector2(-16f, -12f);
            viewportObj.AddComponent<RectMask2D>();

            // Content + 2 欄 GridLayoutGroup + ContentSizeFitter (Vertical = PreferredSize)
            GameObject contentObj = CreateUIObject("AchievementsGrid_Content", viewportObj.transform);
            RectTransform contentRt = contentObj.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = Vector2.zero;

            GridLayoutGroup grid = contentObj.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(548f, 108f);
            grid.spacing = new Vector2(18f, 14f);
            grid.padding = new RectOffset(8, 8, 8, 16);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter csf = contentObj.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 成就卡片模板（預設隱藏）
            GameObject tplObj = CreateUIObject("AchievementCardTemplate", contentObj.transform);
            RectTransform tplRt = tplObj.GetComponent<RectTransform>();
            tplRt.sizeDelta = new Vector2(548f, 108f);
            Image tplBg = tplObj.AddComponent<Image>();
            tplBg.sprite = uiSprite;
            tplBg.type = Image.Type.Sliced;
            tplBg.color = new Color(0.08f, 0.09f, 0.13f, 0.92f);
            Outline tplOutline = tplObj.AddComponent<Outline>();
            tplOutline.effectColor = new Color(0.32f, 0.36f, 0.44f, 0.80f);
            tplOutline.effectDistance = new Vector2(2f, -2f);

            CreateTMPText(
                "AchTitle_Text",
                tplObj.transform,
                text: "成就名稱",
                font: font,
                fontSize: 22f,
                color: new Color(1.0f, 0.88f, 0.48f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(390f, 34f));
            TMP_Text achTitle = FindChildComponent<TMP_Text>(tplObj.transform, "AchTitle_Text");
            if (achTitle != null)
            {
                RectTransform rt = achTitle.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(16f, -10f);
                achTitle.enableAutoSizing = true;
                achTitle.fontSizeMin = 17f;
                achTitle.fontSizeMax = 22f;
                achTitle.textWrappingMode = TextWrappingModes.NoWrap;
            }

            CreateTMPText(
                "AchStatus_Text",
                tplObj.transform,
                text: "未解鎖",
                font: font,
                fontSize: 17f,
                color: new Color(0.60f, 0.64f, 0.70f, 1f),
                alignment: TextAlignmentOptions.MidlineRight,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(120f, 30f));
            TMP_Text achStatus = FindChildComponent<TMP_Text>(tplObj.transform, "AchStatus_Text");
            if (achStatus != null)
            {
                RectTransform rt = achStatus.rectTransform;
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-16f, -12f);
                achStatus.textWrappingMode = TextWrappingModes.NoWrap;
            }

            CreateTMPText(
                "AchDesc_Text",
                tplObj.transform,
                text: "成就說明",
                font: font,
                fontSize: 17f,
                color: new Color(0.86f, 0.88f, 0.92f, 0.92f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero);
            TMP_Text achDesc = FindChildComponent<TMP_Text>(tplObj.transform, "AchDesc_Text");
            if (achDesc != null)
            {
                RectTransform rt = achDesc.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(16f, 8f);
                rt.offsetMax = new Vector2(-16f, -46f);
                achDesc.fontStyle = FontStyles.Normal;
                achDesc.enableAutoSizing = true;
                achDesc.fontSizeMin = 14f;
                achDesc.fontSizeMax = 18f;
                achDesc.textWrappingMode = TextWrappingModes.Normal;
            }

            tplObj.SetActive(false);

            sr.viewport = vpRt;
            sr.content = contentRt;

            // 牌背主題切換列 CardBackSelector_Bar（置於 ScrollView 下方 -280，與上方留 17px、下方關閉鈕留 18px）
            GameObject selectorBar = CreateUIObject("CardBackSelector_Bar", card.transform);
            RectTransform selRt = selectorBar.GetComponent<RectTransform>();
            SetCenteredRect(selRt, new Vector2(0f, -280f), new Vector2(1180f, 78f));

            Image selBg = selectorBar.AddComponent<Image>();
            selBg.sprite = uiSprite;
            selBg.type = Image.Type.Sliced;
            selBg.color = new Color(0.06f, 0.07f, 0.11f, 0.90f);
            selBg.raycastTarget = false;

            HorizontalLayoutGroup selHlg = selectorBar.AddComponent<HorizontalLayoutGroup>();
            selHlg.padding = new RectOffset(18, 18, 6, 6);
            selHlg.spacing = 16f;
            selHlg.childAlignment = TextAnchor.MiddleCenter;
            selHlg.childControlWidth = false;
            selHlg.childControlHeight = false;
            selHlg.childForceExpandWidth = false;
            selHlg.childForceExpandHeight = false;

            CreateTMPText(
                "CardBackLabel_Text",
                selectorBar.transform,
                text: "牌背主題：",
                font: font,
                fontSize: 21f,
                color: new Color(1.0f, 0.88f, 0.52f, 1f),
                alignment: TextAlignmentOptions.MidlineRight,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(130f, 62f));

            string[] styleDefaults = { "經典暗紅\n[使用中]", "銀紋暗卡\n[已鎖] 需 5/20", "染墨秘紋\n[已鎖] 需 10/20", "皇家敕令\n[已鎖] 需 20/20" };
            for (int i = 0; i < 4; i++)
            {
                CreateButton(
                    $"CardBack_Btn_{i}",
                    selectorBar.transform,
                    label: styleDefaults[i],
                    font: font,
                    fontSize: 19f,
                    bgColor: new Color(0.16f, 0.17f, 0.22f, 0.95f),
                    btnSprite: uiSprite,
                    anchoredPos: Vector2.zero,
                    sizeDelta: new Vector2(240f, 64f));

                Transform bTrans = FindChildRecursive(selectorBar.transform, $"CardBack_Btn_{i}");
                if (bTrans != null)
                {
                    Outline bOut = bTrans.gameObject.AddComponent<Outline>();
                    bOut.effectColor = new Color(0.45f, 0.48f, 0.56f, 0.75f);
                    bOut.effectDistance = new Vector2(2f, -2f);

                    TMP_Text bTmp = bTrans.GetComponentInChildren<TMP_Text>(true);
                    if (bTmp != null)
                    {
                        bTmp.enableAutoSizing = true;
                        bTmp.fontSizeMin = 14f;
                        bTmp.fontSizeMax = 20f;
                    }
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(selRt);

            // 底部固定關閉按鈕（與牌背切換列及捲動區完全分離）
            CreateButton(
                "CloseAchievements_Btn",
                card.transform,
                label: "[ 關閉 ]",
                font: font,
                fontSize: 24f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -366f),
                sizeDelta: new Vector2(260f, 58f));

            overlay.transform.SetAsLastSibling();
            overlay.SetActive(false);
            return overlay;
        }

        /// <summary>
        /// 建立右上角常駐監聽的成就解鎖彈出橫幅佇列 AchievementToast_Banner（主體常駐啟用，內卡預設隱藏於右側畫面外）。
        /// </summary>
        private static void BuildOrRebuildAchievementToastBanner(Transform canvasTransform)
        {
            if (canvasTransform == null) return;

            DestroyChildIfExists(canvasTransform, "AchievementToast_Banner");

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject hostObj = CreateUIObject("AchievementToast_Banner", canvasTransform);
            RectTransform hostRt = hostObj.GetComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = Vector2.zero;
            hostRt.offsetMax = Vector2.zero;

            GameObject cardObj = CreateUIObject("ToastCard", hostObj.transform);
            RectTransform cardRt = cardObj.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(1f, 1f);
            cardRt.anchorMax = new Vector2(1f, 1f);
            cardRt.pivot = new Vector2(1f, 1f);
            cardRt.anchoredPosition = new Vector2(460f, -98f);
            cardRt.sizeDelta = new Vector2(420f, 114f);

            Image bg = cardObj.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.11f, 0.09f, 0.06f, 0.96f);
            bg.raycastTarget = false;

            Outline outline = cardObj.AddComponent<Outline>();
            outline.effectColor = new Color(0.98f, 0.80f, 0.34f, 0.96f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);

            CanvasGroup cg = cardObj.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            CreateTMPText(
                "ToastHeader_Text",
                cardObj.transform,
                text: "★ 成就解鎖 ★",
                font: font,
                fontSize: 16f,
                color: new Color(1.0f, 0.84f, 0.40f, 1f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(388f, 24f));
            TMP_Text headerTmp = FindChildComponent<TMP_Text>(cardObj.transform, "ToastHeader_Text");
            if (headerTmp != null)
            {
                RectTransform rt = headerTmp.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(16f, -8f);
            }

            CreateTMPText(
                "ToastTitle_Text",
                cardObj.transform,
                text: "破墨而出",
                font: font,
                fontSize: 22f,
                color: Color.white,
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(388f, 32f));
            TMP_Text titleTmp = FindChildComponent<TMP_Text>(cardObj.transform, "ToastTitle_Text");
            if (titleTmp != null)
            {
                RectTransform rt = titleTmp.rectTransform;
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(16f, -32f);
                titleTmp.enableAutoSizing = true;
                titleTmp.fontSizeMin = 17f;
                titleTmp.fontSizeMax = 23f;
                titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
            }

            CreateTMPText(
                "ToastDesc_Text",
                cardObj.transform,
                text: "首次擊敗第 10 步完全體「墨」，通關染墨前廳。",
                font: font,
                fontSize: 15f,
                color: new Color(0.86f, 0.88f, 0.92f, 0.95f),
                alignment: TextAlignmentOptions.TopLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero);
            TMP_Text descTmp = FindChildComponent<TMP_Text>(cardObj.transform, "ToastDesc_Text");
            if (descTmp != null)
            {
                RectTransform rt = descTmp.rectTransform;
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(16f, 8f);
                rt.offsetMax = new Vector2(-16f, -64f);
                descTmp.fontStyle = FontStyles.Normal;
                descTmp.enableAutoSizing = true;
                descTmp.fontSizeMin = 13f;
                descTmp.fontSizeMax = 16f;
                descTmp.textWrappingMode = TextWrappingModes.Normal;
            }

            cardObj.SetActive(false);

            AchievementToastController ctrl = hostObj.AddComponent<AchievementToastController>();
            SerializedObject so = new SerializedObject(ctrl);
            List<string> dummyWarnings = new List<string>();
            SetObjRef(so, "toastCardRect", cardRt, dummyWarnings);
            SetObjRef(so, "toastCanvasGroup", cg, dummyWarnings);
            SetObjRef(so, "toastHeaderText", headerTmp, dummyWarnings);
            SetObjRef(so, "toastTitleText", titleTmp, dummyWarnings);
            SetObjRef(so, "toastDescText", descTmp, dummyWarnings);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(ctrl);

            hostObj.transform.SetAsLastSibling();
            hostObj.SetActive(true);
        }

        private static void WireBattlePresenter2D(
            BattlePresenter2D presenter,
            UIManager uiManager,
            BossSubtitleBarController bossSubtitleCtrl,
            GameObject resolutionBanner,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(presenter);
            SetObjRef(so, "uiManager", uiManager, warnings);
            SetObjRef(so, "bossSubtitleBar", bossSubtitleCtrl, warnings);

            TMP_Text playerHpTmp = FindComponentByName<TMP_Text>("PlayerHP_Text");
            TMP_Text bossHpTmp = FindComponentByName<TMP_Text>("BossHP_Text");
            SetObjRef(so, "playerHpFeedbackTarget", playerHpTmp != null ? playerHpTmp.rectTransform : null, warnings);
            SetObjRef(so, "bossHpFeedbackTarget", bossHpTmp != null ? bossHpTmp.rectTransform : null, warnings);

            SetObjRef(so, "resolutionBannerOverlay", resolutionBanner, warnings);
            if (resolutionBanner != null)
            {
                Transform rt = resolutionBanner.transform;
                Transform cardTrans = FindChildRecursive(rt, "ResolutionBanner_Card");
                SetObjRef(so, "resolutionBannerCard", cardTrans as RectTransform, warnings);
                SetObjRef(so, "resolutionFullScreenDismissButton", FindChildComponent<Button>(rt, "FullScreenDismiss_Btn"), warnings);
                SetObjRef(so, "resolutionHeadlineText", FindChildComponent<TMP_Text>(rt, "ResolutionHeadline_Text"), warnings);
                SetObjRef(so, "resolutionDetailText", FindChildComponent<TMP_Text>(rt, "ResolutionDetail_Text"), warnings);
                SetObjRef(so, "resolutionHintText", FindChildComponent<TMP_Text>(rt, "ResolutionHint_Text"), warnings);
            }

            SetFloatIfNonPositive(so, "speedMultiplier", 1f);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(presenter);
        }

        private static void WireUIManager(
            UIManager uiManager,
            TMP_Text startMenuTitleText,
            TMP_Text betStakeText,
            BattleInspectorPanelController battleInspectorCtrl,
            Button topBarLobbyBtn,
            Button continueRunBtn,
            TMP_Text startBtnLabelText,
            Button menuRulesBtn,
            Button menuItemsBtn,
            Button menuAchievementsBtn,
            Button quitBtn,
            TMP_Text careerStatsTierTitleText,
            Outline careerStatsBoxOutline,
            TMP_Text careerStatsBodyText,
            PrologueController prologueCtrl,
            GameObject confirmNewRunDialog,
            Button returnToLobbyBtn,
            GameObject achievementsPanel,
            Button rulesBtn,
            GameObject rulesPopup,
            GameObject suitPicker,
            GameObject optionPicker,
            GameObject deckPicker,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(uiManager);

            SetObjRef(so, "startMenuPanel", FindSceneObjectByName("StartMenuPanel"), warnings);
            SetObjRef(so, "mapPanel", FindSceneObjectByName("MapPanel"), warnings);
            SetObjRef(so, "battlePanel", FindSceneObjectByName("BattlePanel"), warnings);
            SetObjRef(so, "shopPanel", FindSceneObjectByName("ShopPanel"), warnings);
            SetObjRef(so, "eventPanel", FindSceneObjectByName("EventPanel"), warnings);
            SetObjRef(so, "resultPanel", FindSceneObjectByName("ResultPanel"), warnings);
            SetObjRef(so, "topBarHUD", FindSceneObjectByName("TopBar_HUD"), warnings);

            SetObjRef(so, "playerHpText", FindComponentByName<TMP_Text>("PlayerHP_Text"), warnings);
            SetObjRef(so, "goldText", FindComponentByName<TMP_Text>("Gold_Text"), warnings);
            SetObjRef(so, "floorText", FindComponentByName<TMP_Text>("Floor_Text"), warnings);
            SetObjRef(so, "topBarLobbyButton", topBarLobbyBtn, warnings);

            SetObjRef(so, "bossNameText", FindComponentByName<TMP_Text>("BossName_Text"), warnings);
            SetObjRef(so, "bossHpText", FindComponentByName<TMP_Text>("BossHP_Text"), warnings);
            SetObjRef(so, "intentDescText", FindComponentByName<TMP_Text>("IntentDesc_Text"), warnings);
            SetObjRef(so, "betStakeText", betStakeText, warnings);
            SetObjRef(so, "phaseMsgText", FindComponentByName<TMP_Text>("PhaseMsg_Text"), warnings);
            SetObjRef(so, "phaseMsgContainer", FindSceneObjectByName("PhaseMsg_Box"), warnings);

            // 提示橫幅改為不擋點擊（raycastTarget=false），清除舊版點擊關閉綁定
            SerializedProperty dismissProp = so.FindProperty("phaseMsgDismissButton");
            if (dismissProp != null) dismissProp.objectReferenceValue = null;
            SerializedProperty hintProp = so.FindProperty("appendDismissHint");
            if (hintProp != null) hintProp.boolValue = false;

            SetObjRef(so, "handRankText", FindComponentByName<TMP_Text>("HandRank_Text"), warnings);
            SetObjRef(so, "battleInspectorPanel", battleInspectorCtrl, warnings);

            SetObjRef(so, "startMenuTitleText", startMenuTitleText, warnings);
            SetObjRef(so, "continueRunButton", continueRunBtn, warnings);
            SetObjRef(so, "startButtonLabelText", startBtnLabelText, warnings);
            SetObjRef(so, "menuRulesButton", menuRulesBtn, warnings);
            SetObjRef(so, "menuItemsButton", menuItemsBtn, warnings);
            SetObjRef(so, "menuAchievementsButton", menuAchievementsBtn, warnings);
            SetObjRef(so, "quitButton", quitBtn, warnings);
            SetObjRef(so, "careerStatsTierTitleText", careerStatsTierTitleText, warnings);
            SetObjRef(so, "careerStatsBoxOutline", careerStatsBoxOutline, warnings);
            SetObjRef(so, "careerStatsBodyText", careerStatsBodyText, warnings);
            SetObjRef(so, "prologueController", prologueCtrl, warnings);

            SetObjRef(so, "confirmNewRunDialog", confirmNewRunDialog, warnings);
            if (confirmNewRunDialog != null)
            {
                Transform cTrans = confirmNewRunDialog.transform;
                SetObjRef(so, "confirmNewRunYesButton", FindChildComponent<Button>(cTrans, "ConfirmNewRunYes_Btn"), warnings);
                SetObjRef(so, "confirmNewRunCancelButton", FindChildComponent<Button>(cTrans, "ConfirmNewRunCancel_Btn"), warnings);
            }

            SetObjRef(so, "achievementsPanel", achievementsPanel, warnings);
            if (achievementsPanel != null)
            {
                Transform achTrans = achievementsPanel.transform;
                SetObjRef(so, "achievementsProgressText", FindChildComponent<TMP_Text>(achTrans, "AchievementsProgress_Text"), warnings);
                SetObjRef(so, "achievementsScrollRect", FindChildComponent<ScrollRect>(achTrans, "AchievementsScrollView"), warnings);
                Transform gridTrans = FindChildRecursive(achTrans, "AchievementsGrid_Content");
                SetObjRef(so, "achievementsGridContent", gridTrans, warnings);
                Transform tplTrans = FindChildRecursive(achTrans, "AchievementCardTemplate");
                SetObjRef(so, "achievementCardTemplate", tplTrans != null ? tplTrans.gameObject : null, warnings);
                SetObjRef(so, "closeAchievementsButton", FindChildComponent<Button>(achTrans, "CloseAchievements_Btn"), warnings);

                List<Button> cbBtns = new List<Button>(4);
                List<TMP_Text> cbTexts = new List<TMP_Text>(4);
                List<Outline> cbOutlines = new List<Outline>(4);
                for (int i = 0; i < 4; i++)
                {
                    Button b = FindChildComponent<Button>(achTrans, $"CardBack_Btn_{i}");
                    cbBtns.Add(b);
                    cbTexts.Add(b != null ? b.GetComponentInChildren<TMP_Text>(true) : null);
                    cbOutlines.Add(b != null ? b.GetComponent<Outline>() : null);
                }
                SetObjectArray(so, "cardBackButtons", cbBtns);
                SetObjectArray(so, "cardBackButtonTexts", cbTexts);
                SetObjectArray(so, "cardBackButtonOutlines", cbOutlines);
            }

            SetObjRef(so, "rulesButton", rulesBtn, warnings);
            SetObjRef(so, "rulesPopupPanel", rulesPopup, warnings);
            if (rulesPopup != null)
            {
                Transform popupTrans = rulesPopup.transform;
                SetObjRef(so, "rulesCloseButton", FindChildComponent<Button>(popupTrans, "CloseRules_Btn"), warnings);
                SetObjRef(so, "tabRulesButton", FindChildComponent<Button>(popupTrans, "TabRules_Btn"), warnings);
                SetObjRef(so, "tabItemsButton", FindChildComponent<Button>(popupTrans, "TabItems_Btn"), warnings);

                Transform rulesTab = FindChildRecursive(popupTrans, "RulesTab_Content");
                Transform itemsTab = FindChildRecursive(popupTrans, "ItemsTab_Content");
                SetObjRef(so, "rulesTabContent", rulesTab != null ? rulesTab.gameObject : null, warnings);
                SetObjRef(so, "itemsTabContent", itemsTab != null ? itemsTab.gameObject : null, warnings);
                SetObjRef(so, "rulesContentText", FindChildComponent<TMP_Text>(popupTrans, "RulesContent_Text"), warnings);
                SetObjRef(so, "itemsCatalogText", FindChildComponent<TMP_Text>(popupTrans, "ItemsCatalog_Text"), warnings);
                SetObjRef(so, "itemsCatalogScrollRect", FindChildComponent<ScrollRect>(popupTrans, "ItemsCatalogScrollView"), warnings);
            }

            // 第二波 3 個共用彈窗綁定
            SetObjRef(so, "suitPickerPanel", suitPicker, warnings);
            if (suitPicker != null)
            {
                Transform t = suitPicker.transform;
                SetObjRef(so, "suitPickerTitleText", FindChildComponent<TMP_Text>(t, "SuitPickerTitle_Text"), warnings);
                SetObjRef(so, "suitSpadesButton", FindChildComponent<Button>(t, "SuitSpades_Btn"), warnings);
                SetObjRef(so, "suitHeartsButton", FindChildComponent<Button>(t, "SuitHearts_Btn"), warnings);
                SetObjRef(so, "suitDiamondsButton", FindChildComponent<Button>(t, "SuitDiamonds_Btn"), warnings);
                SetObjRef(so, "suitClubsButton", FindChildComponent<Button>(t, "SuitClubs_Btn"), warnings);
                SetObjRef(so, "suitCancelButton", FindChildComponent<Button>(t, "SuitCancel_Btn"), warnings);
            }

            SetObjRef(so, "cardOptionPickerPanel", optionPicker, warnings);
            if (optionPicker != null)
            {
                Transform t = optionPicker.transform;
                SetObjRef(so, "cardOptionTitleText", FindChildComponent<TMP_Text>(t, "CardOptionTitle_Text"), warnings);
                SetObjRef(so, "cardOptionCancelButton", FindChildComponent<Button>(t, "CardOptionCancel_Btn"), warnings);

                List<Button> optBtns = new List<Button>(3);
                List<TMP_Text> optTexts = new List<TMP_Text>(3);
                for (int i = 0; i < 3; i++)
                {
                    Button b = FindChildComponent<Button>(t, $"CardOption_Btn_{i}");
                    optBtns.Add(b);
                    optTexts.Add(b != null ? b.GetComponentInChildren<TMP_Text>(true) : null);
                }
                SetObjectArray(so, "cardOptionButtons", optBtns);
                SetObjectArray(so, "cardOptionTexts", optTexts);
            }

            SetObjRef(so, "deckPickerPanel", deckPicker, warnings);
            if (deckPicker != null)
            {
                Transform t = deckPicker.transform;
                SetObjRef(so, "deckPickerTitleText", FindChildComponent<TMP_Text>(t, "DeckPickerTitle_Text"), warnings);
                SetObjRef(so, "deckPickerCountText", FindChildComponent<TMP_Text>(t, "DeckPickerCount_Text"), warnings);
                Transform gridContent = FindChildRecursive(t, "DeckGrid_Content");
                SetObjRef(so, "deckPickerGridContent", gridContent, warnings);
                SetObjRef(so, "deckPickerCardTemplate", FindChildComponent<Button>(t, "DeckCardTemplate_Btn"), warnings);
                SetObjRef(so, "deckPickerConfirmButton", FindChildComponent<Button>(t, "DeckConfirm_Btn"), warnings);
                SetObjRef(so, "deckPickerCancelButton", FindChildComponent<Button>(t, "DeckCancel_Btn"), warnings);
            }

            SetObjRef(so, "resultTitleText", FindComponentByName<TMP_Text>("ResultTitle_Text"), warnings);
            SetObjRef(so, "returnToLobbyButton", returnToLobbyBtn, warnings);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(uiManager);
        }

        private static void WireGameManager(
            GameManager gameManager,
            UIManager uiManager,
            BattlePresenter2D battlePresenter,
            Transform battlePanel,
            Transform inkClothPanel,
            Button cancelItemBtn,
            Button raiseBtn,
            Button foldBtn,
            Transform tiePanel,
            Transform overflowPanel,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(gameManager);

            SetObjRef(so, "uiManager", uiManager, warnings);
            SetObjRef(so, "battlePresenterSource", battlePresenter, warnings);

            // CardUI 陣列：從 BossHand_Row / Community_Row / PlayerHand_Row 抓取
            SetComponentArrayFromParent<CardUI>(so, "bossCardUIs", FindChildRecursive(battlePanel, "BossHand_Row"), 2, warnings);
            SetComponentArrayFromParent<CardUI>(so, "communityCardUIs", FindChildRecursive(battlePanel, "Community_Row"), 5, warnings);
            SetComponentArrayFromParent<CardUI>(so, "playerCardUIs", FindChildRecursive(battlePanel, "PlayerHand_Row"), 2, warnings);

            // 開牌、加注、棄牌按鈕
            Transform showdownTrans = FindChildRecursive(battlePanel, "Showdown_Btn");
            SetObjRef(so, "showdownButton", showdownTrans != null ? showdownTrans.GetComponent<Button>() : null, warnings);
            SetObjRef(so, "raiseButton", raiseBtn, warnings);
            SetObjRef(so, "foldButton", foldBtn, warnings);

            // 平手 4 鈕決策面板
            SetObjRef(so, "tieDecisionPanel", tiePanel != null ? tiePanel.gameObject : null, warnings);
            if (tiePanel != null)
            {
                SetObjRef(so, "tieDecisionTitleText", FindChildComponent<TMP_Text>(tiePanel, "TieDecisionTitle_Text"), warnings);
                SetObjRef(so, "tieRaiseHealButton", FindChildComponent<Button>(tiePanel, "TieRaiseHeal_Btn"), warnings);
                SetObjRef(so, "tieRaiseItemButton", FindChildComponent<Button>(tiePanel, "TieRaiseItem_Btn"), warnings);
                SetObjRef(so, "tieRaiseUpgradeButton", FindChildComponent<Button>(tiePanel, "TieRaiseUpgrade_Btn"), warnings);
                SetObjRef(so, "tieDeclineButton", FindChildComponent<Button>(tiePanel, "TieDecline_Btn"), warnings);
            }

            // 共用背包溢出選擇框
            SetObjRef(so, "itemOverflowPanel", overflowPanel != null ? overflowPanel.gameObject : null, warnings);
            if (overflowPanel != null)
            {
                SetObjRef(so, "overflowNewItemText", FindChildComponent<TMP_Text>(overflowPanel, "OverflowNewItem_Text"), warnings);
                SetObjRef(so, "overflowAbandonButton", FindChildComponent<Button>(overflowPanel, "OverflowAbandon_Btn"), warnings);

                List<Button> replaceBtns = new List<Button>(4);
                List<TMP_Text> replaceTexts = new List<TMP_Text>(4);
                for (int i = 0; i < 4; i++)
                {
                    Button rBtn = FindChildComponent<Button>(overflowPanel, $"OverflowReplace_Btn_{i}");
                    replaceBtns.Add(rBtn);
                    replaceTexts.Add(rBtn != null ? rBtn.GetComponentInChildren<TMP_Text>(true) : null);
                }

                SetObjectArray(so, "overflowReplaceButtons", replaceBtns);
                SetObjectArray(so, "overflowReplaceTexts", replaceTexts);
            }

            // ItemBar 底下的 4 顆道具按鈕與內部文字
            Transform itemBar = FindChildRecursive(battlePanel, "ItemBar");
            if (itemBar != null)
            {
                List<Button> itemBtns = new List<Button>();
                List<TMP_Text> itemTexts = new List<TMP_Text>();
                for (int i = 0; i < itemBar.childCount; i++)
                {
                    Transform child = itemBar.GetChild(i);
                    Button btn = child.GetComponent<Button>();
                    if (btn != null)
                    {
                        itemBtns.Add(btn);
                        itemTexts.Add(child.GetComponentInChildren<TMP_Text>(true));
                    }
                }

                SetObjectArray(so, "itemSlotButtons", itemBtns);
                SetObjectArray(so, "itemSlotTexts", itemTexts);
            }
            else
            {
                warnings.Add("GameManager: 找不到 ItemBar");
            }

            // InkClothAdjustPanel 與 4 個控制元件
            SetObjRef(so, "inkClothAdjustPanel", inkClothPanel.gameObject, warnings);
            SetObjRef(so, "rankPlusButton", FindChildComponent<Button>(inkClothPanel, "RankPlus_Btn"), warnings);
            SetObjRef(so, "rankMinusButton", FindChildComponent<Button>(inkClothPanel, "RankMinus_Btn"), warnings);
            SetObjRef(so, "cancelItemButton", cancelItemBtn, warnings);
            SetObjRef(so, "inkClothHintText", FindChildComponent<TMP_Text>(inkClothPanel, "InkClothHint_Text"), warnings);

            // 第一波 10 HP 博弈數值寫入（確保序列化場景值同步升級）
            SetIntValue(so, "defaultMaxPlayerHP", 10);
            SetIntValue(so, "bossMaxHP", 6);
            SetIntArray(so, "bossMaxHPByEncounter", new[] { 6, 8, 10 });
            SetIntValue(so, "baseDamage", 2);
            SetIntValue(so, "raisedDamage", 4);
            SetIntValue(so, "foldDamage", 1);
            SetIntValue(so, "bigHandBonusDamage", 1);
            SetIntValue(so, "superHandDamageMultiplier", 2);
            SetIntValue(so, "tieHealReward", 2);
            SetIntValue(so, "fallbackGoldReward", 4);
            SetFloatIfNonPositive(so, "bossRaiseChanceMin", 0.35f);
            SetFloatIfNonPositive(so, "bossRaiseChanceMax", 0.50f);
            SetIntValue(so, "maxInventorySize", 4);
            SetIntIfNonPositive(so, "startingRandomItemCount", 2);
            SetIntIfNonPositive(so, "bossClearGoldReward", 8);
            SetFloatIfNonPositive(so, "abilityResolveDelay", 1.1f);
            SetFloatIfNonPositive(so, "showdownResultDelay", 2.2f);

            SerializedProperty forbidProp = so.FindProperty("hasForbiddenItemType");
            if (forbidProp != null) forbidProp.boolValue = false;

            // 同步 Boss「墨」第 1 / 2 / 3 戰定稿登場文案（僅於空白時或初始化寫入，絕不覆蓋已指定的立繪 Sprite）
            SyncBossIntroProfile(so, "bossInkEncounter1", EnemyProfile.CreateInkBossEncounter(1));
            SyncBossIntroProfile(so, "bossInkEncounter2", EnemyProfile.CreateInkBossEncounter(2));
            SyncBossIntroProfile(so, "bossInkEncounter3", EnemyProfile.CreateInkBossEncounter(3));

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(gameManager);
        }

        private static void SyncBossIntroProfile(SerializedObject so, string propName, EnemyProfile template)
        {
            SerializedProperty profileProp = so.FindProperty(propName);
            if (profileProp == null || template == null) return;

            SerializedProperty areaProp = profileProp.FindPropertyRelative("areaId");
            if (areaProp != null && string.IsNullOrEmpty(areaProp.stringValue))
                areaProp.stringValue = template.areaId;

            SerializedProperty subProp = profileProp.FindPropertyRelative("introSubtitle");
            if (subProp != null)
                subProp.stringValue = template.introSubtitle;

            SerializedProperty accentProp = profileProp.FindPropertyRelative("introAccentColor");
            if (accentProp != null)
                accentProp.colorValue = template.introAccentColor;

            SetStringArrayProperty(profileProp.FindPropertyRelative("introLines"), template.introLines);
            SetStringArrayProperty(profileProp.FindPropertyRelative("repeatIntroLines"), template.repeatIntroLines);
        }

        private static void SetStringArrayProperty(SerializedProperty arrayProp, string[] values)
        {
            if (arrayProp == null || !arrayProp.isArray || values == null) return;
            arrayProp.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                arrayProp.GetArrayElementAtIndex(i).stringValue = values[i];
            }
        }

        private static void WireLocationManager(
            LocationManager locationManager,
            GameManager gameManager,
            UIManager uiManager,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(locationManager);

            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "uiManager", uiManager, warnings);

            GameObject shopPanel = FindSceneObjectByName("ShopPanel");
            if (shopPanel != null)
            {
                Transform shopTrans = shopPanel.transform;

                // shopTitleText 為可選（若場景沒有獨立標題文字則留空，shopGoldText 已含標題提示）
                TMP_Text shopTitle = FindChildComponent<TMP_Text>(shopTrans, "ShopTitle_Text");
                if (shopTitle != null)
                {
                    so.FindProperty("shopTitleText").objectReferenceValue = shopTitle;
                }

                SetObjRef(so, "shopGoldText", FindChildComponent<TMP_Text>(shopTrans, "ShopGold_Text"), warnings);
                SetObjRef(so, "healButton", FindChildComponent<Button>(shopTrans, "Heal_Btn"), warnings);
                SetObjRef(so, "shopRefreshButton", FindChildComponent<Button>(shopTrans, "ShopRefresh_Btn"), warnings);
                SetObjRef(so, "leaveShopButton", FindChildComponent<Button>(shopTrans, "LeaveShop_Btn"), warnings);

                Transform serviceRow = FindChildRecursive(shopTrans, "BlacksmithServices_Bar");
                SetObjRef(so, "blacksmithServiceRow", serviceRow != null ? serviceRow.gameObject : null, warnings);
                if (serviceRow != null)
                {
                    SetObjRef(so, "blacksmithUpgradeStatusButton", FindChildComponent<Button>(serviceRow, "BlacksmithUpgradeStatus_Btn"), warnings);
                    SetObjRef(so, "blacksmithTrimDeckButton", FindChildComponent<Button>(serviceRow, "BlacksmithTrimDeck_Btn"), warnings);
                    SetObjRef(so, "blacksmithEnchantCardButton", FindChildComponent<Button>(serviceRow, "BlacksmithEnchantCard_Btn"), warnings);
                }

                Transform shelfRow = FindChildRecursive(shopTrans, "Shelf_Row");
                if (shelfRow != null)
                {
                    List<TMP_Text> names = new List<TMP_Text>();
                    List<TMP_Text> descs = new List<TMP_Text>();
                    List<TMP_Text> prices = new List<TMP_Text>();
                    List<Button> buttons = new List<Button>();

                    for (int i = 0; i < shelfRow.childCount; i++)
                    {
                        Transform slot = shelfRow.GetChild(i);
                        names.Add(FindChildComponent<TMP_Text>(slot, "ItemName_Text"));
                        descs.Add(FindChildComponent<TMP_Text>(slot, "ItemDesc_Text"));
                        prices.Add(FindChildComponent<TMP_Text>(slot, "Price_Text"));
                        buttons.Add(FindChildComponent<Button>(slot, "Buy_Btn"));
                    }

                    SetObjectArray(so, "slotNameTexts", names);
                    SetObjectArray(so, "slotDescTexts", descs);
                    SetObjectArray(so, "slotPriceTexts", prices);
                    SetObjectArray(so, "slotButtons", buttons);
                }
                else
                {
                    warnings.Add("LocationManager: 找不到 Shelf_Row");
                }
            }
            else
            {
                warnings.Add("LocationManager: 找不到 ShopPanel");
            }

            GameObject eventPanel = FindSceneObjectByName("EventPanel");
            if (eventPanel != null)
            {
                Transform eventTrans = eventPanel.transform;
                SetObjRef(so, "eventTitleText", FindChildComponent<TMP_Text>(eventTrans, "EventTitle_Text"), warnings);
                SetObjRef(so, "eventDescText", FindChildComponent<TMP_Text>(eventTrans, "EventDesc_Text"), warnings);

                Transform eventBar = FindChildRecursive(eventTrans, "EventButtons_Bar");
                SetObjRef(so, "eventButtonsBar", eventBar != null ? eventBar.gameObject : null, warnings);

                Button optA = FindChildComponent<Button>(eventTrans, "OptionA_Btn");
                Button optReroll = FindChildComponent<Button>(eventTrans, "EventReroll_Btn");
                Button optB = FindChildComponent<Button>(eventTrans, "OptionB_Btn");
                SetObjRef(so, "optionAButton", optA, warnings);
                SetObjRef(so, "optionAText", optA != null ? optA.GetComponentInChildren<TMP_Text>(true) : null, warnings);
                SetObjRef(so, "optionRerollButton", optReroll, warnings);
                SetObjRef(so, "optionRerollText", optReroll != null ? optReroll.GetComponentInChildren<TMP_Text>(true) : null, warnings);
                SetObjRef(so, "optionBButton", optB, warnings);
                SetObjRef(so, "optionBText", optB != null ? optB.GetComponentInChildren<TMP_Text>(true) : null, warnings);

                SetObjRef(so, "eventContinueButton", FindChildComponent<Button>(eventTrans, "EventContinue_Btn"), warnings);

                Transform smugglerTrans = FindChildRecursive(eventTrans, "EventSmuggler_Bar");
                SetObjRef(so, "eventSmugglerPanel", smugglerTrans != null ? smugglerTrans.gameObject : null, warnings);
                if (smugglerTrans != null)
                {
                    List<Button> smugBtns = new List<Button>(5);
                    List<TMP_Text> smugTexts = new List<TMP_Text>(5);
                    for (int i = 0; i < 5; i++)
                    {
                        Button b = FindChildComponent<Button>(smugglerTrans, $"SmugglerItem_Btn_{i}");
                        smugBtns.Add(b);
                        smugTexts.Add(b != null ? b.GetComponentInChildren<TMP_Text>(true) : null);
                    }
                    SetObjectArray(so, "smugglerItemButtons", smugBtns);
                    SetObjectArray(so, "smugglerItemTexts", smugTexts);
                    SetObjRef(so, "smugglerCancelButton", FindChildComponent<Button>(smugglerTrans, "SmugglerCancel_Btn"), warnings);
                }
            }
            else
            {
                warnings.Add("LocationManager: 找不到 EventPanel");
            }

            SetIntValue(so, "blacksmithSubsequentUpgradeCost", 6);
            SetIntValue(so, "blacksmithUpgradeCostStep", 2);
            SetIntValue(so, "blacksmithTrimBaseCost", 5);
            SetIntValue(so, "blacksmithTrimCostStep", 3);
            SetIntValue(so, "blacksmithTrimBatchSize", 3);
            SetIntValue(so, "blacksmithEnchantBaseCost", 8);
            SetIntValue(so, "blacksmithEnchantCostStep", 3);
            SetIntValue(so, "shopRefreshBaseCost", 2);
            SetIntValue(so, "oasisHealAmount", 3);
            SetIntValue(so, "oasisPaidHealAmount", 2);
            SetIntValue(so, "oasisPaidHealBaseCost", 4);
            SetIntValue(so, "oasisPaidHealCostStep", 2);
            SetIntValue(so, "altarRerollBaseCost", 3);
            SetIntValue(so, "altarRerollCostStep", 2);
            SetIntValue(so, "altarMaxHpPenalty", 2);
            SetIntValue(so, "altarMinMaxHp", 2);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(locationManager);
        }

        private static void WireMapGenerator(
            MapGenerator mapGenerator,
            GameManager gameManager,
            LocationManager locationManager,
            UIManager uiManager,
            Button startBtn,
            Button playAgainBtn,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(mapGenerator);

            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "locationManager", locationManager, warnings);
            SetObjRef(so, "uiManager", uiManager, warnings);

            GameObject mapPanel = FindSceneObjectByName("MapPanel");
            if (mapPanel != null)
            {
                Transform mpTrans = mapPanel.transform;
                Transform nodesTrans = FindChildRecursive(mpTrans, "MapNodes_Container");
                SetObjRef(so, "mapNodesContainer", nodesTrans as RectTransform, warnings);
                SetObjRef(so, "mapPathVisualController", mapPanel.GetComponent<MapPathVisualController>(), warnings);
                SetObjRef(so, "mapTitleText", FindChildComponent<TMP_Text>(mpTrans, "MapScrollTitle_Text"), warnings);
                SetObjRef(so, "mapHoverHintText", FindChildComponent<TMP_Text>(mpTrans, "MapHoverHint_Text"), warnings);
            }
            else
            {
                warnings.Add("MapGenerator: 找不到 MapPanel");
            }

            GameObject floorColumns = FindSceneObjectByName("FloorColumns_Row");
            if (floorColumns != null)
            {
                SerializedProperty floorProp = so.FindProperty("floorColumnsRow");
                if (floorProp != null) floorProp.objectReferenceValue = floorColumns.transform;
            }

            GameObject mapNodePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapNodePrefabPath);
            SetObjRef(so, "mapNodeBtnPrefab", mapNodePrefab, warnings);

            // 清除舊版進度條參照（改由染墨卷軸連線路徑圖呈現）
            SerializedProperty progRootProp = so.FindProperty("mapProgressBarRoot");
            if (progRootProp != null) progRootProp.objectReferenceValue = null;

            // 主選單精簡為單一「坐上牌桌」開始鈕（Start_Btn），清空舊版多餘開始鈕陣列
            SetObjRef(so, "startGameButton", startBtn, warnings);
            SetObjectArray(so, "additionalStartButtons", new List<Button>());

            // 結算重玩鈕（對稱雙按鈕列左側 PlayAgain_Btn，相容回退 Restart_Btn）
            Button resolvedRestartBtn = playAgainBtn != null ? playAgainBtn : FindComponentByName<Button>("Restart_Btn");
            SetObjRef(so, "restartButton", resolvedRestartBtn, warnings);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(mapGenerator);
        }

        private static TMP_Text BuildOrRebuildDemoToastText(Transform canvasTrans)
        {
            if (canvasTrans == null) return null;

            TMP_FontAsset font = LoadFontAsset();
            DestroyChildIfExists(canvasTrans, "DemoToast_Text");

            GameObject go = CreateUIObject("DemoToast_Text", canvasTrans);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-28f, 22f);
            rt.sizeDelta = new Vector2(680f, 34f);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = string.Empty;
            if (font != null) tmp.font = font;
            tmp.fontSize = 17f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 14f;
            tmp.fontSizeMax = 18f;
            tmp.color = new Color(0.92f, 0.84f, 0.62f, 0f);
            tmp.alignment = TextAlignmentOptions.MidlineRight;
            tmp.fontStyle = FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            go.transform.SetAsLastSibling();
            return tmp;
        }

        private static void WirePresentationHotkeyController(
            PresentationHotkeyController hotkeyController,
            GameManager gameManager,
            UIManager uiManager,
            MapGenerator mapGenerator,
            TMP_Text demoToastText,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(hotkeyController);

            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "uiManager", uiManager, warnings);
            SetObjRef(so, "mapGenerator", mapGenerator, warnings);
            SetObjRef(so, "demoToastText", demoToastText, warnings);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(hotkeyController);
        }

        #region Helpers

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = Undo.AddComponent<T>(go);
            }
            return comp;
        }

        private static void SetObjRef(SerializedObject so, string propName, Object value, List<string> warnings)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 欄位名稱不存在");
                return;
            }

            if (value == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 找不到對應物件");
                return;
            }

            prop.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string propName, List<T> items) where T : Object
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return;

            prop.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void SetComponentArrayFromParent<T>(
            SerializedObject so,
            string propName,
            Transform parent,
            int expectedCount,
            List<string> warnings) where T : Component
        {
            if (parent == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 找不到父容器");
                return;
            }

            List<T> found = new List<T>();
            for (int i = 0; i < parent.childCount; i++)
            {
                T comp = parent.GetChild(i).GetComponent<T>();
                if (comp != null)
                {
                    found.Add(comp);
                }
            }

            if (found.Count < expectedCount)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 僅找到 {found.Count}/{expectedCount} 個 {typeof(T).Name}");
            }

            SetObjectArray(so, propName, found);
        }

        private static void SetIntValue(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetIntArray(SerializedObject so, string propName, int[] values)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray) return;

            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).intValue = values[i];
            }
        }

        private static void SetIntIfNonPositive(SerializedObject so, string propName, int defaultValue)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.intValue <= 0)
            {
                prop.intValue = defaultValue;
            }
        }

        private static void SetFloatIfNonPositive(SerializedObject so, string propName, float defaultValue)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.floatValue <= 0f)
            {
                prop.floatValue = defaultValue;
            }
        }

        private static GameObject FindSceneObjectByName(string targetName)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursive(roots[i].transform, targetName);
                if (found != null)
                    return found.gameObject;
            }
            return null;
        }

        private static T FindComponentByName<T>(string targetName) where T : Component
        {
            GameObject go = FindSceneObjectByName(targetName);
            return go != null ? go.GetComponent<T>() : null;
        }

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            Transform found = FindChildRecursive(parent, childName);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static Transform FindChildRecursive(Transform current, string targetName)
        {
            if (current == null) return null;
            if (current.name == targetName) return current;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform result = FindChildRecursive(current.GetChild(i), targetName);
                if (result != null) return result;
            }
            return null;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            return go;
        }

        private static void CreateTMPText(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
        }

        private static void CreateButton(
            string name,
            Transform parent,
            string label,
            TMP_FontAsset font,
            float fontSize,
            Color bgColor,
            Sprite btnSprite,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            Image img = go.AddComponent<Image>();
            img.sprite = btnSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            GameObject textObj = CreateUIObject("Text (TMP)", go.transform);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(6f, 4f);
            textRect.offsetMax = new Vector2(-6f, -4f);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
        }

        private static void SetCenteredRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        #endregion
    }
}
#endif
