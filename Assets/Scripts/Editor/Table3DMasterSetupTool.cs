#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 階段 6/7 精簡雙選單整合工具（專供 Assets/Scenes/SampleScene_3D.unity，絕不修改 SampleScene.unity）：
    /// - Tools -> Holdem 3D -> 1. Rebuild & Sync SampleScene_3D (All-in-One)
    /// - Tools -> Holdem 3D -> 2. Validate Scene & Missing Scripts
    /// </summary>
    public static class Table3DMasterSetupTool
    {
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string PreviewRtAssetPath = "Assets/Settings/ItemPreview_RT.renderTexture";
        private const string VisualCatalogAssetPath = "Assets/Settings/ItemVisualCatalog3D.asset";
        private const string MapParchmentBgPath = "Assets/Art/UI/Map_Parchment_BG.jpeg";
        private const string AudioFolderPath = "Assets/Audio";
        private const int Holdem3DRendererIndex = 1;
        private static readonly Vector3 StudioWorldPos = new Vector3(0f, -40f, 0f);

        [MenuItem("Tools/Holdem 3D/1. Rebuild & Sync SampleScene_3D (All-in-One)", priority = 1)]
        public static void RebuildAndSyncSampleScene3D()
        {
            // 0. 嚴格確保僅在 SampleScene_3D.unity 執行（絕不碰 SampleScene.unity）
            Scene activeScene = EnsureSampleScene3DOpen();
            if (activeScene.path != Target3DScenePath)
            {
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Rebuild & Sync SampleScene_3D (All-in-One)");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 清除場景中所有殘留的 Missing Script
            int removedMissing = CleanMissingScriptsInScene(activeScene, out List<string> cleanedPaths);

            // 2. 還原並綁定完整 v2.0《開牌之前》UI、Manager 與 F8~F11 熱鍵
            bool v2Ok = SceneAutoWiringTool.RunAutoSetupForCurrentScene(allowOn3DScene: true);
            if (!v2Ok)
            {
                Debug.LogError("[Table3DMasterSetupTool] 還原 v2.0 UI 中止，請確認 SampleScene_3D 含 BattlePanel 與 GameManagers。");
                return;
            }

            // 3. 確保外部 3D 模型資料夾（Assets/Art/Models/Items/）與覆寫目錄資產存在（絕不覆蓋已拖入的模型欄位）
            EnsureFolderExists("Assets", "Art");
            EnsureFolderExists("Assets/Art", "Models");
            EnsureFolderExists("Assets/Art/Models", "Items");
            ItemVisualCatalog3D visualCatalog = CreateOrLoadVisualCatalog();

            // 4. 依固定順序完整重建階段 6 / 7 全部 3D 系統（共用 ItemProp3DFactory 與 ItemVisualCatalog3D）
            Table3DWhiteboxBuilder.SetupSampleScene3DAndWhitebox();
            Table3DBattleWiringTool.Wire3DBattleAndTransparentHud();
            Table3DCandleBuilderTool.SetupLifeCandlesAndStakeFx();
            Table3DBossAndFxBuilderTool.SetupBossInkPresenceAnd1HpFx();
            Table3DCinematicAndPropsUpgradeTool.UpgradeCameraCeilingRoomAndItemProps(visualCatalog);

            // 5. 建立場外 3D 道具旋轉展示台（(0, -40, 0)，僅開圖鑑時啟用攝影機與局部燈光）與大廳 3D 圖鑑預覽 UI
            Table3DLayoutRef layoutRef = FindComponentInScene<Table3DLayoutRef>(activeScene);
            ItemProp3DFactory.PropMaterialSet sharedMats = Table3DCinematicAndPropsUpgradeTool.CreateOrLoadSharedPropMaterials();
            ItemPreviewStudio3D studio = BuildOrRebuildItemPreviewStudio(layoutRef, sharedMats, visualCatalog);
            BuildAndWire3DItemsCodexUI(activeScene, studio);

            // 5-1. 建立或找回 AudioManager，並從 Assets/Audio/ 自動綁定 11 個 WAV 音效（不使用 Resources.Load）
            BuildOrWireAudioManager(activeScene);

            // 5-2. 套用 3D 暗黑賭桌風格 MapPanel 羊皮紙底板、節點符號與連線透明度（僅作用於 SampleScene_3D）
            Style3DMapPanelDarkScroll(activeScene);

            // 5-3. 建立極簡音量調節 UI（TopBar_HUD ＋ StartMenuPanel 右上角按鈕與防穿透浮窗）
            AudioVolumeHudController volumeHud = BuildAndWireAudioVolumeHud(activeScene);

            // 5-4. 設定主選單 3D 活背景（半透明暗角遮罩 ＋ CanvasGroup ＋ 坐上牌桌一鏡到底運鏡綁定）
            Style3DStartMenuLiveBackdrop(activeScene, volumeHud);

            // 5-5. 建立 Boss「墨」非阻塞暗黑字幕條 BossDialogue_Panel（僅於給予墨的擦拭布時觸發）
            BuildAndWireBossDialogueUI(activeScene);

            // 5-6. 修正 EventPanel 內文框與選項按鈕排版（確保 8 則未知事件與狀態列絕不破框）
            Style3DEventPanelLayout(activeScene);

            // 6. 執行完整場景與 13 種道具幾何／外部模型一致性健檢
            List<string> issues = RunFullValidation(activeScene, sharedMats, visualCatalog, out int checkedItemCount, out int customModelCount);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();

            string cleanedSummary = removedMissing > 0
                ? $"已清除 {removedMissing} 個 Missing Script（{string.Join(", ", cleanedPaths)}）"
                : "未發現殘留 Missing Script";

            if (issues.Count > 0)
            {
                Debug.LogWarning(
                    "[Table3DMasterSetupTool] All-in-One 同步完成，但健檢回報以下異常：\n" +
                    $"- 前置清理：{cleanedSummary}\n" +
                    $"- 外部 3D 模型覆寫：{customModelCount} / {checkedItemCount}（目錄：{VisualCatalogAssetPath}）\n" +
                    $"- 檢測項目：\n  • {string.Join("\n  • ", issues)}");
            }
            else
            {
                Debug.Log(
                    "[Table3DMasterSetupTool] All-in-One 重建與全系統同步完成（全部健檢通過）！\n" +
                    $"- 前置清理：{cleanedSummary}；目前 Missing Script = 0。\n" +
                    $"- 共用 3D 道具工廠：已驗證全部 {checkedItemCount} 種道具皆具備專屬模型與完整材質（0 fallback）；外部 3D 模型覆寫：{customModelCount} / {checkedItemCount}。\n" +
                    $"- 外部模型目錄：{VisualCatalogAssetPath}（模型放置資料夾：Assets/Art/Models/Items/）。\n" +
                    "- 場外展示台：已於 (0, -40, 0) 建立 ItemPreviewStudio3D（512×512 RenderTexture、Holdem3D_Renderer、預設關閉維持戰鬥 0 開銷）並綁定至大廳「道具圖鑑」3D 拖曳預覽窗。\n" +
                    "- 請按 Ctrl + S 儲存 SampleScene_3D.unity 後按 Play 驗收！");
            }
        }

        [MenuItem("Tools/Holdem 3D/2. Validate Scene & Missing Scripts", priority = 2)]
        public static void ValidateSceneAndMissingScripts()
        {
            Scene activeScene = EnsureSampleScene3DOpen();
            if (activeScene.path != Target3DScenePath)
            {
                return;
            }

            // 1. 掃描並自動清除任何 Missing Script
            int removedMissing = CleanMissingScriptsInScene(activeScene, out List<string> cleanedPaths);
            if (removedMissing > 0)
            {
                EditorSceneManager.MarkSceneDirty(activeScene);
            }

            // 2. 執行全場景物件、組件、外部模型覆寫目錄與全部 ItemType 幾何一致性健檢
            ItemProp3DFactory.PropMaterialSet sharedMats = Table3DCinematicAndPropsUpgradeTool.CreateOrLoadSharedPropMaterials();
            ItemVisualCatalog3D visualCatalog = AssetDatabase.LoadAssetAtPath<ItemVisualCatalog3D>(VisualCatalogAssetPath);
            List<string> issues = RunFullValidation(activeScene, sharedMats, visualCatalog, out int checkedItemCount, out int customModelCount);

            string cleanLine = removedMissing > 0
                ? $"已自動清除 {removedMissing} 個 Missing Script（{string.Join(", ", cleanedPaths)}），請按 Ctrl+S 存檔。"
                : "Missing Script 掃描：0 個異常。";

            if (issues.Count > 0)
            {
                Debug.LogWarning(
                    $"[Validate Scene & Missing Scripts] 發現 {issues.Count} 項待修復問題！\n" +
                    $"- {cleanLine}\n" +
                    $"- 外部 3D 模型覆寫：{customModelCount} / {checkedItemCount}（已測試 {checkedItemCount} 種 ItemType 3D 模型生成與材質檢查）。\n" +
                    $"- 問題清單：\n  • {string.Join("\n  • ", issues)}\n" +
                    "建議點擊 Tools -> Holdem 3D -> 1. Rebuild & Sync SampleScene_3D (All-in-One) 一鍵修復。");
            }
            else
            {
                Debug.Log(
                    $"[Validate Scene & Missing Scripts] 全數通過（0 錯誤）！\n" +
                    $"- {cleanLine}\n" +
                    $"- 外部 3D 模型覆寫：{customModelCount} / {checkedItemCount}（目錄：{VisualCatalogAssetPath}）。\n" +
                    $"- 道具模型一致性：全部 {checkedItemCount} 種 ItemType 均通過 ItemProp3DFactory 實測（isFallback = false、材質齊全無遺失）。\n" +
                    "- 場景參照：v2.0 UI、9 張 Card3D、透明 HUD、10 根命火蠟燭、Boss 墨、運鏡與假體積光錐、2×2 桌前道具與場外 ItemPreviewStudio3D 全部綁定完整！");
            }
        }

        #region ItemPreviewStudio3D (Off-Table Turntable at (0, -40, 0))

        private static ItemVisualCatalog3D CreateOrLoadVisualCatalog()
        {
            EnsureFolderExists("Assets", "Settings");
            ItemVisualCatalog3D catalog = AssetDatabase.LoadAssetAtPath<ItemVisualCatalog3D>(VisualCatalogAssetPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<ItemVisualCatalog3D>();
                catalog.EnsureAllItemTypesPresent();
                AssetDatabase.CreateAsset(catalog, VisualCatalogAssetPath);
                EditorUtility.SetDirty(catalog);
            }
            else if (catalog.EnsureAllItemTypesPresent())
            {
                EditorUtility.SetDirty(catalog);
            }

            return catalog;
        }

        private static ItemPreviewStudio3D BuildOrRebuildItemPreviewStudio(
            Table3DLayoutRef layoutRef,
            in ItemProp3DFactory.PropMaterialSet mats,
            ItemVisualCatalog3D visualCatalog)
        {
            if (layoutRef == null) return null;

            DestroyAllChildrenNamed(layoutRef.transform, "ItemPreviewStudio3D");

            RenderTexture rt = CreateOrLoadPreviewRenderTexture();

            GameObject studioRoot = new GameObject("ItemPreviewStudio3D");
            studioRoot.transform.SetParent(layoutRef.transform, false);
            studioRoot.transform.position = StudioWorldPos;
            studioRoot.transform.rotation = Quaternion.identity;
            studioRoot.transform.localScale = Vector3.one;
            Undo.RegisterCreatedObjectUndo(studioRoot, "Build ItemPreviewStudio3D");

            ItemPreviewStudio3D studio = studioRoot.AddComponent<ItemPreviewStudio3D>();

            // 1. 旋轉底座與掛點（暗鐵極簡圓台＋古銅細邊）
            GameObject turntablePivot = new GameObject("TurntablePivot");
            turntablePivot.transform.SetParent(studioRoot.transform, false);
            turntablePivot.transform.localPosition = Vector3.zero;

            CreateStudioPrimitive("PedestalBase", PrimitiveType.Cylinder, turntablePivot.transform,
                new Vector3(0f, -0.024f, 0f), new Vector3(0.48f, 0.022f, 0.48f), mats.DarkIron);
            CreateStudioPrimitive("PedestalRim", PrimitiveType.Cylinder, turntablePivot.transform,
                new Vector3(0f, -0.004f, 0f), new Vector3(0.50f, 0.005f, 0.50f), mats.AntiqueBrass);

            GameObject propMount = new GameObject("PropMount");
            propMount.transform.SetParent(turntablePivot.transform, false);
            propMount.transform.localPosition = new Vector3(0f, 0.005f, 0f);

            // 2. 棚內攝影機（指定 Holdem3D_Renderer Index 1、farClip=8m、FOV=32°、預設關閉）
            GameObject camObj = new GameObject("ItemPreviewCamera");
            camObj.transform.SetParent(studioRoot.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 0.42f, -0.96f);
            camObj.transform.LookAt(studioRoot.transform.position + new Vector3(0f, 0.14f, 0f));

            Camera previewCam = camObj.AddComponent<Camera>();
            previewCam.orthographic = false;
            previewCam.fieldOfView = 32f;
            previewCam.nearClipPlane = 0.05f;
            previewCam.farClipPlane = 8f;
            previewCam.clearFlags = CameraClearFlags.SolidColor;
            previewCam.backgroundColor = HexColor("#10151D");
            previewCam.targetTexture = rt;
            previewCam.enabled = false;

            UniversalAdditionalCameraData urpCamData = camObj.AddComponent<UniversalAdditionalCameraData>();
            urpCamData.SetRenderer(Holdem3DRendererIndex);
            urpCamData.renderPostProcessing = false;

            // 3. 棚內單一近距離局部燈光（無陰影、預設關閉，僅開啟圖鑑時隨攝影棚同步啟用）
            GameObject lightObj = new GameObject("StudioKeyLight");
            lightObj.transform.SetParent(studioRoot.transform, false);
            lightObj.transform.localPosition = new Vector3(0.55f, 0.85f, -0.75f);

            Light keyLight = lightObj.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.color = new Color(1.0f, 0.96f, 0.90f, 1f);
            keyLight.intensity = 3.4f;
            keyLight.range = 4.2f;
            keyLight.shadows = LightShadows.None;
            keyLight.enabled = false;

            // 4. 序列化綁定 ItemPreviewStudio3D 與 Table3DLayoutRef
            SerializedObject studioSo = new SerializedObject(studio);
            SetObjRef(studioSo, "previewCamera", previewCam);
            SetObjRef(studioSo, "studioKeyLight", keyLight);
            SetObjRef(studioSo, "turntablePivot", turntablePivot.transform);
            SetObjRef(studioSo, "propMount", propMount.transform);
            SetObjRef(studioSo, "targetRenderTexture", rt);
            WritePropMaterialSet(studioSo.FindProperty("materialSet"), mats);
            SetObjRef(studioSo, "visualCatalog", visualCatalog);
            studioSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(studio);

            SerializedObject layoutSo = new SerializedObject(layoutRef);
            SetObjRef(layoutSo, "itemPreviewStudio", studio);
            layoutSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(layoutRef);

            return studio;
        }

        private static RenderTexture CreateOrLoadPreviewRenderTexture()
        {
            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(PreviewRtAssetPath);
            if (rt == null)
            {
                rt = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32)
                {
                    name = "ItemPreview_RT",
                    antiAliasing = 2,
                    filterMode = FilterMode.Bilinear
                };
                AssetDatabase.CreateAsset(rt, PreviewRtAssetPath);
                EditorUtility.SetDirty(rt);
            }
            return rt;
        }

        #endregion

        #region 3D Items Codex UI inside RulesPopupPanel (SampleScene_3D Only)

        private static void BuildAndWire3DItemsCodexUI(Scene scene, ItemPreviewStudio3D studio)
        {
            GameObject rulesPopup = FindSceneObjectByName(scene, "RulesPopupPanel");
            UIManager uiManager = FindComponentInScene<UIManager>(scene);
            if (rulesPopup == null || uiManager == null) return;

            Transform itemsTab = FindChildRecursive(rulesPopup.transform, "ItemsTab_Content");
            if (itemsTab == null) return;

            Transform legacyScroll = FindChildRecursive(itemsTab, "ItemsCatalogScrollView");
            DestroyAllChildrenNamed(itemsTab, "ItemsCodex3D_Container");

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) ?? TMP_Settings.defaultFontAsset;
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 建立 2 欄 3D 圖鑑容器（1080 × 620，完全鋪滿 ItemsTab_Content 且不擠壓文字）
            GameObject codexRoot = CreateUIObject("ItemsCodex3D_Container", itemsTab);
            RectTransform rootRt = codexRoot.GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            // --- 左欄（寬 360px）：13 種道具捲動選單 ---
            GameObject leftPanel = CreateUIObject("CodexList_ScrollView", codexRoot.transform);
            RectTransform leftRt = leftPanel.GetComponent<RectTransform>();
            leftRt.anchorMin = new Vector2(0f, 0f);
            leftRt.anchorMax = new Vector2(0f, 1f);
            leftRt.pivot = new Vector2(0f, 0.5f);
            leftRt.anchoredPosition = Vector2.zero;
            leftRt.sizeDelta = new Vector2(360f, 0f);

            Image leftBg = leftPanel.AddComponent<Image>();
            leftBg.sprite = uiSprite;
            leftBg.type = Image.Type.Sliced;
            leftBg.color = new Color(0.06f, 0.08f, 0.12f, 0.94f);

            ScrollRect listScroll = leftPanel.AddComponent<ScrollRect>();
            listScroll.horizontal = false;
            listScroll.vertical = true;
            listScroll.movementType = ScrollRect.MovementType.Clamped;
            listScroll.scrollSensitivity = 32f;

            GameObject leftViewport = CreateUIObject("Viewport", leftPanel.transform);
            RectTransform lvRt = leftViewport.GetComponent<RectTransform>();
            lvRt.anchorMin = Vector2.zero;
            lvRt.anchorMax = Vector2.one;
            lvRt.offsetMin = new Vector2(10f, 10f);
            lvRt.offsetMax = new Vector2(-10f, -10f);
            leftViewport.AddComponent<RectMask2D>();

            GameObject leftContent = CreateUIObject("Content", leftViewport.transform);
            RectTransform lcRt = leftContent.GetComponent<RectTransform>();
            lcRt.anchorMin = new Vector2(0f, 1f);
            lcRt.anchorMax = new Vector2(1f, 1f);
            lcRt.pivot = new Vector2(0.5f, 1f);
            lcRt.anchoredPosition = Vector2.zero;
            lcRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = leftContent.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(4, 4, 4, 8);
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = leftContent.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            listScroll.viewport = lvRt;
            listScroll.content = lcRt;

            List<ItemDefinition> allDefs = ItemData.GetAllDefinitions();
            Button[] entryButtons = new Button[allDefs.Count];
            for (int i = 0; i < allDefs.Count; i++)
            {
                GameObject btnObj = CreateUIObject($"CodexEntry_Btn_{i:00}", leftContent.transform);
                RectTransform bRt = btnObj.GetComponent<RectTransform>();
                bRt.sizeDelta = new Vector2(0f, 44f);

                LayoutElement le = btnObj.AddComponent<LayoutElement>();
                le.preferredHeight = 44f;

                Image bImg = btnObj.AddComponent<Image>();
                bImg.sprite = uiSprite;
                bImg.type = Image.Type.Sliced;
                bImg.color = new Color(0.14f, 0.17f, 0.23f, 0.96f);

                Button btn = btnObj.AddComponent<Button>();
                btn.targetGraphic = bImg;
                entryButtons[i] = btn;

                GameObject txtObj = CreateUIObject("Label", btnObj.transform);
                RectTransform tRt = txtObj.GetComponent<RectTransform>();
                tRt.anchorMin = Vector2.zero;
                tRt.anchorMax = Vector2.one;
                tRt.offsetMin = new Vector2(14f, 2f);
                tRt.offsetMax = new Vector2(-10f, -2f);

                TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
                if (font != null) tmp.font = font;
                tmp.text = allDefs[i].Name;
                tmp.fontSize = 20f;
                tmp.color = new Color(0.93f, 0.94f, 0.97f, 1f);
                tmp.alignment = TextAlignmentOptions.MidlineLeft;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.raycastTarget = false;
            }

            // --- 右欄（寬 704px）：上半 3D 預覽窗＋標題定位，下半基礎／強化效果對照 ---
            GameObject rightPanel = CreateUIObject("CodexDetail_Panel", codexRoot.transform);
            RectTransform rightRt = rightPanel.GetComponent<RectTransform>();
            rightRt.anchorMin = new Vector2(0f, 0f);
            rightRt.anchorMax = new Vector2(1f, 1f);
            rightRt.offsetMin = new Vector2(376f, 0f);
            rightRt.offsetMax = Vector2.zero;

            Image rightBg = rightPanel.AddComponent<Image>();
            rightBg.sprite = uiSprite;
            rightBg.type = Image.Type.Sliced;
            rightBg.color = new Color(0.07f, 0.09f, 0.14f, 0.94f);

            // 3D 預覽窗底框（左上角 286×286）
            GameObject previewFrame = CreateUIObject("Preview3D_Frame", rightPanel.transform);
            RectTransform pfRt = previewFrame.GetComponent<RectTransform>();
            pfRt.anchorMin = new Vector2(0f, 1f);
            pfRt.anchorMax = new Vector2(0f, 1f);
            pfRt.pivot = new Vector2(0f, 1f);
            pfRt.anchoredPosition = new Vector2(18f, -18f);
            pfRt.sizeDelta = new Vector2(286f, 286f);

            Image pfBg = previewFrame.AddComponent<Image>();
            pfBg.sprite = uiSprite;
            pfBg.type = Image.Type.Sliced;
            pfBg.color = new Color(0.05f, 0.07f, 0.10f, 1f);

            Outline pfOutline = previewFrame.AddComponent<Outline>();
            pfOutline.effectColor = new Color(0.76f, 0.60f, 0.30f, 0.72f);
            pfOutline.effectDistance = new Vector2(2f, -2f);

            // RawImage 輸出 ItemPreview_RT ＋ 滑鼠拖曳 360° 旋轉
            GameObject rawObj = CreateUIObject("ItemPreview_RawImage", previewFrame.transform);
            RectTransform rawRt = rawObj.GetComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(4f, 26f);
            rawRt.offsetMax = new Vector2(-4f, -4f);

            RawImage rawImg = rawObj.AddComponent<RawImage>();
            if (studio != null && studio.TargetRenderTexture != null)
            {
                rawImg.texture = studio.TargetRenderTexture;
            }
            rawImg.color = Color.white;
            rawImg.raycastTarget = true;

            ItemPreviewDragHandler dragHandler = rawObj.AddComponent<ItemPreviewDragHandler>();
            dragHandler.BindStudio(studio);
            EditorUtility.SetDirty(dragHandler);

            // 預覽窗左上角防呆狀態字（正常顯示造型名稱；異常亮紅字 ⚠ 未對應 3D 模型）
            TMP_Text statusTmp = CreateCodexText("PreviewModelStatus_Text", previewFrame.transform, font,
                "3D 造型：載入中", 13f, new Color(0.84f, 0.78f, 0.62f, 0.85f), TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(-16f, 22f));

            // 預覽窗底部極小拖曳提示
            CreateCodexText("PreviewDragHint_Text", previewFrame.transform, font,
                "拖曳旋轉檢視 3D 模型", 13f, new Color(0.75f, 0.79f, 0.86f, 0.75f), TextAlignmentOptions.Center,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 3f), new Vector2(-12f, 22f));

            // 右上角：道具名稱與稀有度／價格資訊
            TMP_Text titleTmp = CreateCodexText("CodexItemTitle_Text", rightPanel.transform, font,
                "道具名稱", 34f, new Color(1.0f, 0.90f, 0.62f, 1f), TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(322f, -26f), new Vector2(-340f, 48f));
            titleTmp.fontStyle = FontStyles.Bold;

            TMP_Text metaTmp = CreateCodexText("CodexItemMeta_Text", rightPanel.transform, font,
                "T1 普通｜商店售價 4 金", 20f, new Color(0.78f, 0.84f, 0.92f, 0.95f), TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(322f, -84f), new Vector2(-340f, 64f));
            metaTmp.textWrappingMode = TextWrappingModes.Normal;

            TMP_Text tipTmp = CreateCodexText("CodexStudioTip_Text", rightPanel.transform, font,
                "與牌桌採用同一套 3D 實體模型與材質，\n滑鼠可於左側視窗自由拖轉 360° 檢視。", 17f,
                new Color(0.64f, 0.70f, 0.78f, 0.85f), TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(322f, -162f), new Vector2(-340f, 120f));
            tipTmp.textWrappingMode = TextWrappingModes.Normal;

            // 下半部：基礎效果與鐵匠強化（+）完整對照
            GameObject detailBox = CreateUIObject("CodexDetail_Box", rightPanel.transform);
            RectTransform dbRt = detailBox.GetComponent<RectTransform>();
            dbRt.anchorMin = new Vector2(0f, 0f);
            dbRt.anchorMax = new Vector2(1f, 1f);
            dbRt.offsetMin = new Vector2(18f, 18f);
            dbRt.offsetMax = new Vector2(-18f, -318f);

            Image dbImg = detailBox.AddComponent<Image>();
            dbImg.sprite = uiSprite;
            dbImg.type = Image.Type.Sliced;
            dbImg.color = new Color(0.05f, 0.06f, 0.10f, 0.88f);

            TMP_Text detailTmp = CreateCodexText("CodexItemDetail_Text", detailBox.transform, font,
                "選擇左側道具查看詳細效果。", 21f, new Color(0.92f, 0.94f, 0.97f, 1f), TextAlignmentOptions.TopLeft,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-28f, -24f));
            detailTmp.textWrappingMode = TextWrappingModes.Normal;
            detailTmp.enableAutoSizing = true;
            detailTmp.fontSizeMin = 16f;
            detailTmp.fontSizeMax = 22f;

            // 預設保持啟用由 UIManager.SwitchRulesTab 動態控制顯示
            if (legacyScroll != null) legacyScroll.gameObject.SetActive(false);

            // 綁定至 UIManager（零 GameObject.Find）
            SerializedObject uiSo = new SerializedObject(uiManager);
            SetObjRef(uiSo, "itemPreviewStudio", studio);
            SetObjRef(uiSo, "itemsCodex3DContainer", codexRoot);
            SetObjRef(uiSo, "itemsCatalogLegacyScrollView", legacyScroll != null ? legacyScroll.gameObject : null);
            SetObjRef(uiSo, "itemPreviewRawImage", rawImg);
            SetObjRef(uiSo, "itemPreviewStatusText", statusTmp);
            SetObjRef(uiSo, "itemCodexTitleText", titleTmp);
            SetObjRef(uiSo, "itemCodexMetaText", metaTmp);
            SetObjRef(uiSo, "itemCodexDetailText", detailTmp);
            SetObjectArray(uiSo, "itemCodexEntryButtons", entryButtons);
            uiSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(uiManager);
        }

        #endregion

        #region AudioManager Auto-Setup & 11-Clip Wiring

        private static AudioManager BuildOrWireAudioManager(Scene scene)
        {
            AudioManager audioMgr = FindComponentInScene<AudioManager>(scene);
            GameObject rootObj;
            if (audioMgr == null)
            {
                rootObj = FindSceneObjectByName(scene, "AudioManager");
                if (rootObj == null)
                {
                    rootObj = new GameObject("AudioManager");
                    SceneManager.MoveGameObjectToScene(rootObj, scene);
                    Undo.RegisterCreatedObjectUndo(rootObj, "Create AudioManager");
                }
                audioMgr = Undo.AddComponent<AudioManager>(rootObj);
            }
            else
            {
                rootObj = audioMgr.gameObject;
            }

            // 清理 AudioManager 根物件上任何誤掛的殘留 AudioSource，確保僅由明確 3 條子音軌發聲
            AudioSource[] strayRootSources = rootObj.GetComponents<AudioSource>();
            for (int i = 0; i < strayRootSources.Length; i++)
            {
                Undo.DestroyObjectImmediate(strayRootSources[i]);
            }

            AudioClip bgmClip = LoadAudioClip("BGM_DarkTable");
            if (bgmClip == null)
            {
                bgmClip = LoadAudioClip("amb_dark_table");
            }

            // 打牌環境軌改為純燭火燃燒聲（優先載入獨立燭火音檔 Ambient_CandleFire；若無則留空由 AudioManager 即時生成純燭火＋劈啪聲，絕不載入 Ambient_BattleTable 低頻底噪）
            AudioClip battleCandleClip = LoadAudioClip("Ambient_CandleFire");
            if (battleCandleClip == null)
            {
                battleCandleClip = LoadAudioClip("amb_candle_fire");
            }

            AudioSource ambientSrc = EnsureChildAudioSource(rootObj.transform, "Ambient_AudioSource", loop: true, playOnAwake: true, defaultClip: bgmClip, defaultVolume: 0.40f);
            AudioSource battleAmbientSrc = EnsureChildAudioSource(rootObj.transform, "BattleAmbient_AudioSource", loop: true, playOnAwake: false, defaultClip: battleCandleClip, defaultVolume: 0f);
            AudioSource sfxSrc = EnsureChildAudioSource(rootObj.transform, "Sfx_AudioSource", loop: false, playOnAwake: false, defaultClip: null, defaultVolume: 1.0f);

            SerializedObject so = new SerializedObject(audioMgr);
            SetObjRef(so, "ambientSource", ambientSrc);
            SetObjRef(so, "battleAmbientSource", battleAmbientSrc);
            SetObjRef(so, "sfxSource", sfxSrc);
            SetFloatProp(so, "ambientBaseVolume", 0.40f);
            SetFloatProp(so, "battleCandleBaseVolume", 0.18f);
            SetFloatProp(so, "crossfadeDuration", 1.0f);

            SetObjRef(so, "ambDarkTable", bgmClip);
            SetObjRef(so, "battleAmbientClip", battleCandleClip);
            SetObjRef(so, "sfxBellChime", LoadAudioClip("sfx_bell_chime"));
            SetObjRef(so, "sfxCandleOut", LoadAudioClip("sfx_candle_out"));
            SetObjRef(so, "sfxCardDeal", LoadAudioClip("sfx_card_deal"));
            SetObjRef(so, "sfxCardFlip", LoadAudioClip("sfx_card_flip"));
            SetObjRef(so, "sfxChipClink", LoadAudioClip("sfx_chip_clink"));
            SetObjRef(so, "sfxClothWipe", LoadAudioClip("sfx_cloth_wipe"));
            SetObjRef(so, "sfxInkSplash", LoadAudioClip("sfx_ink_splash"));
            SetObjRef(so, "sfxRaiseFlame", LoadAudioClip("sfx_raise_flame"));
            SetObjRef(so, "sfxShowdownBoom1", LoadAudioClip("sfx_showdown_boom_1"));
            SetObjRef(so, "sfxShowdownBoom2", LoadAudioClip("sfx_showdown_boom_2"));

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(audioMgr);
            return audioMgr;
        }

        private static AudioSource EnsureChildAudioSource(
            Transform parent,
            string childName,
            bool loop,
            bool playOnAwake,
            AudioClip defaultClip,
            float defaultVolume)
        {
            Transform child = parent.Find(childName);
            GameObject go;
            if (child == null)
            {
                go = new GameObject(childName);
                go.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(go, $"Create {childName}");
            }
            else
            {
                go = child.gameObject;
            }

            AudioSource src = go.GetComponent<AudioSource>();
            if (src == null)
            {
                src = Undo.AddComponent<AudioSource>(go);
            }

            Undo.RecordObject(src, $"Configure {childName}");
            src.clip = defaultClip;
            src.loop = loop;
            src.playOnAwake = playOnAwake;
            src.spatialBlend = 0f;
            src.volume = defaultVolume;
            EditorUtility.SetDirty(src);
            return src;
        }

        private static AudioClip LoadAudioClip(string clipBaseName)
        {
            string wavPath = $"{AudioFolderPath}/{clipBaseName}.wav";
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(wavPath);
            if (clip != null) return clip;

            string[] exts = { ".ogg", ".mp3" };
            for (int i = 0; i < exts.Length; i++)
            {
                clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolderPath}/{clipBaseName}{exts[i]}");
                if (clip != null) return clip;
            }
            return null;
        }

        #endregion

        #region Full Validation & Missing Script Scanning

        private static List<string> RunFullValidation(
            Scene scene,
            in ItemProp3DFactory.PropMaterialSet sharedMats,
            ItemVisualCatalog3D visualCatalog,
            out int checkedItemCount,
            out int customModelCount)
        {
            List<string> issues = new List<string>();
            customModelCount = visualCatalog != null ? visualCatalog.CountAssignedCustomModels() : 0;

            if (visualCatalog == null)
            {
                issues.Add($"找不到外部模型覆寫目錄資產：{VisualCatalogAssetPath}");
            }

            // 1. 檢查 Missing Script
            int remainingMissing = CountMissingScriptsInScene(scene);
            if (remainingMissing > 0)
            {
                issues.Add($"場景仍殘留 {remainingMissing} 個 Missing Script");
            }

            // 2. 逐一測試全部 ItemType 呼叫 ItemProp3DFactory（含外部模型與幾何墊檔），確認無退回佔位模型或材質遺失
            if (!sharedMats.HasAllRequiredMaterials())
            {
                issues.Add("ItemProp3DFactory 共用 PropMaterialSet 有材質遺失（Assets/Materials/Table3D/Props/）");
            }

            Array allTypes = Enum.GetValues(typeof(ItemType));
            checkedItemCount = allTypes.Length;
            GameObject tempRoot = new GameObject("__TempItemFactoryValidation");
            try
            {
                foreach (ItemType type in allTypes)
                {
                    ItemProp3DFactory.BuildResult res = ItemProp3DFactory.BuildPropGeometry(
                        type, tempRoot.transform, sharedMats, castShadows: false, visualCatalog: visualCatalog);
                    if (res.Root == null || res.IsFallback)
                    {
                        issues.Add($"道具 {type}（{ItemData.GetName(type)}）缺少專屬 3D 幾何造型（isFallback = true）");
                    }
                    else
                    {
                        Renderer[] renderers = res.Root.GetComponentsInChildren<Renderer>(true);
                        if (renderers == null || renderers.Length == 0)
                        {
                            issues.Add($"道具 {type}（{ItemData.GetName(type)}）未生成任何 Renderer（外部模型可能為空物件）");
                        }
                        else
                        {
                            for (int r = 0; r < renderers.Length; r++)
                            {
                                Material[] smats = renderers[r].sharedMaterials;
                                if (smats == null || smats.Length == 0)
                                {
                                    issues.Add($"道具 {type}（{ItemData.GetName(type)}）子件 {renderers[r].name} 遺失材質陣列");
                                    continue;
                                }
                                for (int m = 0; m < smats.Length; m++)
                                {
                                    if (smats[m] == null)
                                    {
                                        string modeTag = res.IsCustomModel ? "外部 3D 模型" : "幾何墊檔";
                                        issues.Add($"道具 {type}（{ItemData.GetName(type)} / {modeTag}）子件 {renderers[r].name} 第 {m} 格材質為 null");
                                    }
                                }
                            }
                        }
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempRoot);
            }

            // 3. 檢查關鍵 v2.0 UI 與 3D 場景物件
            string[] requiredObjects =
            {
                "StartMenuPanel", "Start_Btn", "MenuRules_Btn", "MenuItems_Btn", "MenuAchievements_Btn",
                "Quit_Btn", "ContinueRun_Btn", "CareerStats_Box", "ProloguePanel", "AchievementsPanel",
                "RulesPopupPanel", "ItemsCodex3D_Container", "MapScroll_Frame", "BattleInspectorPanel",
                "TopBarLobby_Btn", "ConfirmNewRun_Dialog", "BossHud_GlassBg", "ItemHud_GlassBg",
                "ActionHud_GlassBg", "BetStake_Box", "Table3D_Root", "Cards3D_Container",
                "Candles3D_Container", "BossInkPresence3D", "TableItemProps3D", "ItemPreviewStudio3D",
                "PendantLamp_SwayPivot", "Lamp_VolumetricCone"
            };
            for (int i = 0; i < requiredObjects.Length; i++)
            {
                if (FindSceneObjectByName(scene, requiredObjects[i]) == null)
                {
                    issues.Add($"缺少場景物件：{requiredObjects[i]}");
                }
            }

            // 4. 檢查核心組件與 ItemPreviewStudio3D / TableItemProps3D 綁定完整性
            if (FindComponentInScene<PresentationHotkeyController>(scene) == null) issues.Add("缺少組件：PresentationHotkeyController");
            if (FindComponentInScene<BattlePresenter3D>(scene) == null) issues.Add("缺少組件：BattlePresenter3D");
            if (FindComponentInScene<TableCandleSystem3D>(scene) == null) issues.Add("缺少組件：TableCandleSystem3D");
            BossInkPresence3D bossPresence = FindComponentInScene<BossInkPresence3D>(scene);
            if (bossPresence == null)
            {
                issues.Add("缺少組件：BossInkPresence3D");
            }
            else if (!bossPresence.HasCloakModel)
            {
                issues.Add("BossInkPresence3D.cloakModelPrefab 未綁定（請確認 Assets/Art/Models/Boss/Ink/ 內含斗篷 FBX）");
            }
            if (FindComponentInScene<Table3DCameraController>(scene) == null) issues.Add("缺少組件：Table3DCameraController");

            TableItemProps3D props = FindComponentInScene<TableItemProps3D>(scene);
            if (props == null || props.PropSlots == null || props.PropSlots.Length < 4)
            {
                issues.Add("TableItemProps3D 未綁定完整 4 格 TableItemPropSlot3D");
            }
            else
            {
                for (int i = 0; i < 4; i++)
                {
                    if (props.PropSlots[i] == null) issues.Add($"TableItemProps3D.propSlots[{i}] 為 null");
                }
                if (props.VisualCatalog == null) issues.Add("TableItemProps3D.visualCatalog 未綁定 ItemVisualCatalog3D.asset");
            }

            ItemPreviewStudio3D studio = FindComponentInScene<ItemPreviewStudio3D>(scene);
            if (studio == null)
            {
                issues.Add("缺少組件：ItemPreviewStudio3D");
            }
            else
            {
                if (!studio.HasValidWiring) issues.Add("ItemPreviewStudio3D 攝影機／掛點／RenderTexture 欄位有斷線");
                if (!studio.HasValidMaterialSet) issues.Add("ItemPreviewStudio3D.materialSet 有材質欄位為 null");
                if (studio.VisualCatalog == null) issues.Add("ItemPreviewStudio3D.visualCatalog 未綁定 ItemVisualCatalog3D.asset");
            }

            AudioManager audioMgr = FindComponentInScene<AudioManager>(scene);
            if (audioMgr == null)
            {
                issues.Add("缺少組件：AudioManager");
            }
            else
            {
                if (!audioMgr.HasValidSources) issues.Add("AudioManager 的 Ambient / SFX AudioSource 未綁定完整");
                if (!audioMgr.HasAllClipsBound) issues.Add("AudioManager 11 個音效檔（Assets/Audio/*.wav）有欄位為 null");
            }

            return issues;
        }

        private static int CleanMissingScriptsInScene(Scene scene, out List<string> cleanedPaths)
        {
            cleanedPaths = new List<string>();
            int totalRemoved = 0;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CleanRecursive(roots[i].transform, roots[i].name, ref totalRemoved, cleanedPaths);
            }
            return totalRemoved;
        }

        private static void CleanRecursive(Transform current, string path, ref int totalRemoved, List<string> cleanedPaths)
        {
            if (current == null) return;

            int count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(current.gameObject);
            if (count > 0)
            {
                Undo.RegisterCompleteObjectUndo(current.gameObject, "Remove Missing Scripts");
                int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(current.gameObject);
                totalRemoved += removed;
                cleanedPaths.Add($"{path} ({removed})");
            }

            for (int i = 0; i < current.childCount; i++)
            {
                Transform child = current.GetChild(i);
                CleanRecursive(child, $"{path}/{child.name}", ref totalRemoved, cleanedPaths);
            }
        }

        private static int CountMissingScriptsInScene(Scene scene)
        {
            int total = 0;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                CountRecursive(roots[i].transform, ref total);
            }
            return total;
        }

        private static void CountRecursive(Transform current, ref int total)
        {
            if (current == null) return;
            total += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(current.gameObject);
            for (int i = 0; i < current.childCount; i++)
            {
                CountRecursive(current.GetChild(i), ref total);
            }
        }

        #endregion

        #region Utilities

        private static Scene EnsureSampleScene3DOpen()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target3DScenePath) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 SampleScene_3D.unity",
                    $"找不到 {Target3DScenePath}。\n請先確認 SampleScene_3D.unity 存在。",
                    "確定");
                return default;
            }

            Scene active = SceneManager.GetActiveScene();
            if (active.path != Target3DScenePath)
            {
                if (active.isDirty && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return default;
                }
                active = EditorSceneManager.OpenScene(Target3DScenePath, OpenSceneMode.Single);
            }
            return active;
        }

        private static void EnsureFolderExists(string parentFolder, string newFolderName)
        {
            string combined = $"{parentFolder}/{newFolderName}";
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parentFolder, newFolderName);
            }
        }

        private static Sprite LoadSpriteFromAssetPath(string assetPath)
        {
            Sprite direct = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (direct != null) return direct;

            UnityEngine.Object[] all = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (all != null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] is Sprite s) return s;
                }
            }
            return null;
        }

        private static void Style3DMapPanelDarkScroll(Scene activeScene)
        {
            GameObject mapPanel = FindSceneObjectByName(activeScene, "MapPanel");
            if (mapPanel == null) return;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            Sprite parchmentSprite = LoadSpriteFromAssetPath(MapParchmentBgPath);

            // 1. 套用羊皮紙底圖至 MapPanel 主底板（Color = 純白 #FFFFFF、Alpha 1.0，保留完整羊皮紙質感）
            Image panelBg = mapPanel.GetComponent<Image>();
            if (panelBg != null)
            {
                Undo.RecordObject(panelBg, "Apply Map_Parchment_BG to MapPanel");
                if (parchmentSprite != null)
                {
                    panelBg.sprite = parchmentSprite;
                    panelBg.type = Image.Type.Simple;
                    panelBg.preserveAspect = false;
                    panelBg.color = Color.white;
                }
                else
                {
                    Debug.LogWarning($"[Table3DMasterSetupTool] 找不到羊皮紙底圖 Sprite：{MapParchmentBgPath}，暫以深炭黑褐底色代替。");
                    Color darkBackdrop = HexColor("#1C1816");
                    darkBackdrop.a = 0.95f;
                    panelBg.color = darkBackdrop;
                }
            }

            // 2. 移除原本多餘的純色暗角遮罩層，避免蓋住羊皮紙邊框細節
            DestroyAllChildrenNamed(mapPanel.transform, "MapVignette_Overlay");

            // 3. 隱藏 MapScroll_Frame 原本重複的純色底板與多餘外框，僅保留作為節點／連線排版容器
            Transform scrollTrans = FindChildRecursive(mapPanel.transform, "MapScroll_Frame");
            if (scrollTrans != null)
            {
                Image scrollBg = scrollTrans.GetComponent<Image>();
                if (scrollBg != null)
                {
                    Undo.RecordObject(scrollBg, "Hide Redundant MapScroll_Frame Solid Fill");
                    scrollBg.color = new Color(0f, 0f, 0f, 0f);
                    scrollBg.enabled = false;
                }

                Outline scrollOutline = scrollTrans.GetComponent<Outline>();
                if (scrollOutline != null)
                {
                    Undo.RecordObject(scrollOutline, "Disable Redundant MapScroll_Frame Outline");
                    scrollOutline.enabled = false;
                }

                DestroyAllChildrenNamed(scrollTrans, "MapScroll_InnerRim");

                // 調整連線與節點容器範圍，讓頂部標題列與底部說明銘牌不壓到任何節點
                Transform linesTrans = scrollTrans.Find("MapLines_Container");
                if (linesTrans is RectTransform linesRt)
                {
                    Undo.RecordObject(linesRt, "Adjust MapLines_Container");
                    linesRt.offsetMin = new Vector2(48f, 82f);
                    linesRt.offsetMax = new Vector2(-48f, -86f);
                }

                Transform nodesTrans = scrollTrans.Find("MapNodes_Container");
                if (nodesTrans is RectTransform nodesRt)
                {
                    Undo.RecordObject(nodesRt, "Adjust MapNodes_Container");
                    nodesRt.offsetMin = new Vector2(48f, 82f);
                    nodesRt.offsetMax = new Vector2(-48f, -86f);
                }

                // 4. 頂部區域標題（左）＋ 簡易圖例（右）＋ 古銅金分隔線 ＋ 底部懸停提示銘牌
                Transform overlayTrans = scrollTrans.Find("MapOverlay_Bar");
                if (overlayTrans != null)
                {
                    DestroyAllChildrenNamed(overlayTrans, "MapHeader_Divider");
                    DestroyAllChildrenNamed(overlayTrans, "MapHoverHint_Bg");

                    GameObject divider = CreateUIObject("MapHeader_Divider", overlayTrans);
                    RectTransform divRt = divider.GetComponent<RectTransform>();
                    divRt.anchorMin = new Vector2(0f, 1f);
                    divRt.anchorMax = new Vector2(1f, 1f);
                    divRt.pivot = new Vector2(0.5f, 0.5f);
                    divRt.offsetMin = new Vector2(28f, -72f);
                    divRt.offsetMax = new Vector2(-28f, -70f);
                    Image divImg = divider.AddComponent<Image>();
                    divImg.color = new Color(0.70f, 0.54f, 0.28f, 0.45f);
                    divImg.raycastTarget = false;

                    TMP_Text titleTmp = FindChildRecursive(overlayTrans, "MapScrollTitle_Text")?.GetComponent<TMP_Text>();
                    if (titleTmp != null)
                    {
                        Undo.RecordObject(titleTmp.rectTransform, "Layout MapScrollTitle_Text Left");
                        Undo.RecordObject(titleTmp, "Style MapScrollTitle_Text");
                        RectTransform rt = titleTmp.rectTransform;
                        rt.anchorMin = new Vector2(0f, 1f);
                        rt.anchorMax = new Vector2(0f, 1f);
                        rt.pivot = new Vector2(0f, 0.5f);
                        rt.anchoredPosition = new Vector2(36f, -38f);
                        rt.sizeDelta = new Vector2(760f, 44f);

                        if (font != null) titleTmp.font = font;
                        titleTmp.text = "染墨前廳｜10 步路線（第 1 / 10 步）";
                        titleTmp.alignment = TextAlignmentOptions.Left;
                        titleTmp.color = new Color(0.98f, 0.88f, 0.58f, 1f);
                        titleTmp.fontStyle = FontStyles.Bold;
                        titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
                        titleTmp.enableAutoSizing = true;
                        titleTmp.fontSizeMin = 20f;
                        titleTmp.fontSizeMax = 28f;

                        Shadow titleShadow = titleTmp.GetComponent<Shadow>();
                        if (titleShadow == null) titleShadow = titleTmp.gameObject.AddComponent<Shadow>();
                        titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                        titleShadow.effectDistance = new Vector2(1.5f, -1.5f);
                    }

                    TMP_Text legendTmp = FindChildRecursive(overlayTrans, "MapLegend_Text")?.GetComponent<TMP_Text>();
                    if (legendTmp != null)
                    {
                        Undo.RecordObject(legendTmp.rectTransform, "Layout MapLegend_Text Top-Right");
                        Undo.RecordObject(legendTmp, "Style MapLegend_Text");
                        RectTransform rt = legendTmp.rectTransform;
                        rt.anchorMin = new Vector2(1f, 1f);
                        rt.anchorMax = new Vector2(1f, 1f);
                        rt.pivot = new Vector2(1f, 0.5f);
                        rt.anchoredPosition = new Vector2(-36f, -38f);
                        rt.sizeDelta = new Vector2(880f, 38f);

                        if (font != null) legendTmp.font = font;
                        legendTmp.text = "<color=#C93B60>★ Boss</color>   <color=#9B59D6>❖ 精英</color>   <color=#E6B84C>◎ 商店</color>   <color=#DF7A3B>‡ 鐵匠</color>   <color=#B84488>※ 祭壇</color>   <color=#6A7EE8>？ 事件</color>   <color=#2E9E6E>✚ 綠洲</color>";
                        legendTmp.alignment = TextAlignmentOptions.Right;
                        legendTmp.color = new Color(0.92f, 0.90f, 0.86f, 0.96f);
                        legendTmp.fontStyle = FontStyles.Normal;
                        legendTmp.textWrappingMode = TextWrappingModes.NoWrap;
                        legendTmp.enableAutoSizing = true;
                        legendTmp.fontSizeMin = 15f;
                        legendTmp.fontSizeMax = 18f;

                        Shadow legendShadow = legendTmp.GetComponent<Shadow>();
                        if (legendShadow == null) legendShadow = legendTmp.gameObject.AddComponent<Shadow>();
                        legendShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
                        legendShadow.effectDistance = new Vector2(1.2f, -1.2f);
                    }

                    // 底部暗金懸停說明銘牌（確保文字在羊皮紙上依然清晰易讀）
                    GameObject hintBgObj = CreateUIObject("MapHoverHint_Bg", overlayTrans);
                    hintBgObj.transform.SetAsFirstSibling();
                    RectTransform hintBgRt = hintBgObj.GetComponent<RectTransform>();
                    hintBgRt.anchorMin = new Vector2(0.5f, 0f);
                    hintBgRt.anchorMax = new Vector2(0.5f, 0f);
                    hintBgRt.pivot = new Vector2(0.5f, 0.5f);
                    hintBgRt.anchoredPosition = new Vector2(0f, 36f);
                    hintBgRt.sizeDelta = new Vector2(1580f, 42f);

                    Image hintBgImg = hintBgObj.AddComponent<Image>();
                    hintBgImg.color = new Color(0.06f, 0.05f, 0.045f, 0.78f);
                    hintBgImg.raycastTarget = false;

                    Outline hintOutline = hintBgObj.AddComponent<Outline>();
                    hintOutline.effectColor = new Color(0.68f, 0.52f, 0.26f, 0.62f);
                    hintOutline.effectDistance = new Vector2(1.2f, -1.2f);

                    TMP_Text hoverTmp = FindChildRecursive(overlayTrans, "MapHoverHint_Text")?.GetComponent<TMP_Text>();
                    if (hoverTmp != null)
                    {
                        Undo.RecordObject(hoverTmp.rectTransform, "Layout MapHoverHint_Text");
                        Undo.RecordObject(hoverTmp, "Style MapHoverHint_Text");
                        RectTransform rt = hoverTmp.rectTransform;
                        rt.anchorMin = new Vector2(0.5f, 0f);
                        rt.anchorMax = new Vector2(0.5f, 0f);
                        rt.pivot = new Vector2(0.5f, 0.5f);
                        rt.anchoredPosition = new Vector2(0f, 36f);
                        rt.sizeDelta = new Vector2(1540f, 36f);

                        if (font != null) hoverTmp.font = font;
                        hoverTmp.color = new Color(0.96f, 0.93f, 0.85f, 0.98f);
                        hoverTmp.alignment = TextAlignmentOptions.Center;
                        hoverTmp.fontSizeMin = 15f;
                        hoverTmp.fontSizeMax = 20f;
                    }
                }
            }

            // 5. 同步 MapPathVisualController 的暗黑古銅／亮金／低干擾暗灰連線色盤（未解鎖 alpha 0.22）
            MapPathVisualController pathCtrl = mapPanel.GetComponent<MapPathVisualController>();
            if (pathCtrl != null)
            {
                SerializedObject pathSo = new SerializedObject(pathCtrl);
                SetColorProp(pathSo, "traversedColor", new Color(0.80f, 0.45f, 0.22f, 0.96f));
                SetColorProp(pathSo, "nextAvailableColor", new Color(1.0f, 0.88f, 0.46f, 0.96f));
                SetColorProp(pathSo, "futureColor", new Color(0.46f, 0.48f, 0.52f, 0.22f));
                SetColorProp(pathSo, "missedColor", new Color(0.36f, 0.38f, 0.42f, 0.10f));
                SetFloatProp(pathSo, "traversedWidth", 5.0f);
                SetFloatProp(pathSo, "nextAvailableWidth", 4.0f);
                SetFloatProp(pathSo, "futureWidth", 2.0f);
                SetFloatProp(pathSo, "missedWidth", 1.8f);
                pathSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(pathCtrl);
            }

            // 6. 同步 MapGenerator 在 SampleScene_3D 的節點分級色盤與有機錯位幅度
            MapGenerator mapGen = FindComponentInScene<MapGenerator>(activeScene);
            if (mapGen != null)
            {
                SerializedObject mgSo = new SerializedObject(mapGen);
                SetFloatProp(mgSo, "jitterX", 12f);
                SetFloatProp(mgSo, "jitterY", 16f);
                SetColorProp(mgSo, "bossIconColor", new Color(0.72f, 0.20f, 0.33f, 1f));
                SetColorProp(mgSo, "eliteIconColor", new Color(0.61f, 0.35f, 0.84f, 1f));
                SetColorProp(mgSo, "mobIconColor", new Color(0.76f, 0.33f, 0.30f, 1f));
                SetColorProp(mgSo, "shopIconColor", new Color(0.90f, 0.72f, 0.30f, 1f));
                SetColorProp(mgSo, "blacksmithIconColor", new Color(0.87f, 0.48f, 0.23f, 1f));
                SetColorProp(mgSo, "eventIconColor", new Color(0.42f, 0.49f, 0.91f, 1f));
                SetColorProp(mgSo, "altarIconColor", new Color(0.72f, 0.27f, 0.53f, 1f));
                SetColorProp(mgSo, "oasisIconColor", new Color(0.18f, 0.62f, 0.43f, 1f));
                mgSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(mapGen);
            }
        }

        private static AudioVolumeHudController BuildAndWireAudioVolumeHud(Scene activeScene)
        {
            Canvas mainCanvas = FindComponentInScene<Canvas>(activeScene);
            UIManager uiMgr = FindComponentInScene<UIManager>(activeScene);
            if (mainCanvas == null || uiMgr == null) return null;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            List<Button> toggleButtons = new List<Button>(2);
            List<TMP_Text> toggleLabels = new List<TMP_Text>(2);

            // 1. TopBar_HUD 右上角極簡音量按鈕（置於 HorizontalLayoutGroup 最右側，不遮擋規則／返回大廳）
            GameObject topBar = FindSceneObjectByName(activeScene, "TopBar_HUD");
            if (topBar != null)
            {
                DestroyAllChildrenNamed(topBar.transform, "VolumeToggle_Btn");
                Button topVolBtn = CreateDarkMiniButton("VolumeToggle_Btn", topBar.transform, "音量", font, uiSprite, 21f, new Vector2(96f, 52f), out TMP_Text topVolLabel);
                LayoutElement le = topVolBtn.gameObject.AddComponent<LayoutElement>();
                le.minWidth = 90f;
                le.preferredWidth = 96f;
                le.flexibleWidth = 0f;
                le.preferredHeight = 52f;

                if (topBar.transform is RectTransform topRt)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(topRt);
                }

                toggleButtons.Add(topVolBtn);
                toggleLabels.Add(topVolLabel);
            }

            // 2. StartMenuPanel 右上角同步低調音量按鈕（讓玩家在主選單也能即時調整音量）
            GameObject startMenu = FindSceneObjectByName(activeScene, "StartMenuPanel");
            if (startMenu != null)
            {
                DestroyAllChildrenNamed(startMenu.transform, "MenuVolume_Btn");
                Button menuVolBtn = CreateDarkMiniButton("MenuVolume_Btn", startMenu.transform, "音量", font, uiSprite, 20f, new Vector2(100f, 44f), out TMP_Text menuVolLabel);
                RectTransform mRt = menuVolBtn.GetComponent<RectTransform>();
                mRt.anchorMin = new Vector2(1f, 1f);
                mRt.anchorMax = new Vector2(1f, 1f);
                mRt.pivot = new Vector2(1f, 1f);
                mRt.anchoredPosition = new Vector2(-28f, -24f);

                toggleButtons.Add(menuVolBtn);
                toggleLabels.Add(menuVolLabel);
            }

            // 3. 輕量音量浮窗 VolumePopup_Panel（掛於 Canvas 最上層、底板 raycastTarget = true 防止穿透 3D 牌桌）
            DestroyAllChildrenNamed(mainCanvas.transform, "VolumePopup_Panel");
            GameObject popup = CreateUIObject("VolumePopup_Panel", mainCanvas.transform);
            RectTransform popRt = popup.GetComponent<RectTransform>();
            popRt.anchorMin = new Vector2(1f, 1f);
            popRt.anchorMax = new Vector2(1f, 1f);
            popRt.pivot = new Vector2(1f, 1f);
            popRt.anchoredPosition = new Vector2(-24f, -86f);
            popRt.sizeDelta = new Vector2(330f, 218f);

            Image popBg = popup.AddComponent<Image>();
            popBg.sprite = uiSprite;
            popBg.type = Image.Type.Sliced;
            popBg.color = new Color(0.082f, 0.072f, 0.076f, 0.96f);
            popBg.raycastTarget = true;

            Outline popOutline = popup.AddComponent<Outline>();
            popOutline.effectColor = new Color(0.72f, 0.56f, 0.28f, 0.88f);
            popOutline.effectDistance = new Vector2(1.8f, -1.8f);

            // 標題與關閉鈕
            CreateCodexText("VolumeTitle_Text", popup.transform, font, "音量設定", 22f, new Color(0.96f, 0.86f, 0.56f, 1f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(18f, -14f), new Vector2(180f, 32f));

            Button closeBtn = CreateDarkMiniButton("CloseVolume_Btn", popup.transform, "×", font, uiSprite, 22f, new Vector2(34f, 32f), out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -12f);

            // 背景音拉桿
            Slider bgmSlider = CreateVolumeSliderRow(popup.transform, "Bgm", "背景音", -64f, font, uiSprite, out TMP_Text bgmValTmp);
            // 音效拉桿
            Slider sfxSlider = CreateVolumeSliderRow(popup.transform, "Sfx", "音效", -114f, font, uiSprite, out TMP_Text sfxValTmp);

            // 一鍵靜音切換鈕
            Button muteBtn = CreateDarkMiniButton("MuteToggle_Btn", popup.transform, "一鍵靜音", font, uiSprite, 19f, new Vector2(294f, 40f), out TMP_Text muteLabel);
            RectTransform muteRt = muteBtn.GetComponent<RectTransform>();
            muteRt.anchorMin = new Vector2(0.5f, 0f);
            muteRt.anchorMax = new Vector2(0.5f, 0f);
            muteRt.pivot = new Vector2(0.5f, 0f);
            muteRt.anchoredPosition = new Vector2(0f, 16f);

            popup.SetActive(false);

            // 將控制器掛於常駐啟用的 UIManager 物件上，確保浮窗關閉時依然能響應按鈕與事件
            AudioVolumeHudController controller = uiMgr.GetComponent<AudioVolumeHudController>();
            if (controller == null)
            {
                controller = Undo.AddComponent<AudioVolumeHudController>(uiMgr.gameObject);
            }

            SerializedObject ctrlSo = new SerializedObject(controller);
            SetObjectArray(ctrlSo, "togglePopupButtons", toggleButtons.ToArray());
            SetObjectArray(ctrlSo, "toggleButtonLabels", toggleLabels.ToArray());
            SetObjRef(ctrlSo, "popupRoot", popup);
            SetObjRef(ctrlSo, "closePopupButton", closeBtn);
            SetObjRef(ctrlSo, "bgmSlider", bgmSlider);
            SetObjRef(ctrlSo, "bgmValueText", bgmValTmp);
            SetObjRef(ctrlSo, "sfxSlider", sfxSlider);
            SetObjRef(ctrlSo, "sfxValueText", sfxValTmp);
            SetObjRef(ctrlSo, "muteToggleButton", muteBtn);
            SetObjRef(ctrlSo, "muteToggleLabel", muteLabel);
            SetObjRef(ctrlSo, "muteToggleBg", muteBtn.GetComponent<Image>());
            ctrlSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);

            // 確保 VolumePopup_Panel 已加入 Table3DCameraController 的阻擋陣列，避免拖曳拉桿時晃動鏡頭
            Table3DCameraController camCtrl = FindComponentInScene<Table3DCameraController>(activeScene);
            if (camCtrl != null)
            {
                SerializedObject camSo = new SerializedObject(camCtrl);
                SerializedProperty blockProp = camSo.FindProperty("blockingOverlayPanels");
                if (blockProp != null && blockProp.isArray)
                {
                    bool exists = false;
                    for (int i = 0; i < blockProp.arraySize; i++)
                    {
                        if (blockProp.GetArrayElementAtIndex(i).objectReferenceValue == popup)
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                    {
                        int idx = blockProp.arraySize;
                        blockProp.InsertArrayElementAtIndex(idx);
                        blockProp.GetArrayElementAtIndex(idx).objectReferenceValue = popup;
                        camSo.ApplyModifiedProperties();
                        EditorUtility.SetDirty(camCtrl);
                    }
                }
            }

            return controller;
        }

        private static Button CreateDarkMiniButton(
            string name,
            Transform parent,
            string label,
            TMP_FontAsset font,
            Sprite uiSprite,
            float fontSize,
            Vector2 sizeDelta,
            out TMP_Text labelTmp)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = sizeDelta;

            Image bg = go.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.15f, 0.14f, 0.16f, 0.94f);
            bg.raycastTarget = true;

            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.68f, 0.56f, 0.34f, 0.78f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);

            Button btn = go.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.highlightedColor = new Color(1.12f, 1.08f, 0.98f, 1f);
            colors.pressedColor = new Color(0.82f, 0.80f, 0.76f, 1f);
            btn.colors = colors;

            GameObject txtObj = CreateUIObject("Label_Text", go.transform);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(4f, 2f);
            txtRt.offsetMax = new Vector2(-4f, -2f);

            TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = label;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.95f, 0.90f, 0.78f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            labelTmp = tmp;

            return btn;
        }

        private static Slider CreateVolumeSliderRow(
            Transform parent,
            string key,
            string displayName,
            float posY,
            TMP_FontAsset font,
            Sprite uiSprite,
            out TMP_Text valueTmp)
        {
            CreateCodexText($"{key}Label_Text", parent, font, displayName, 18f, new Color(0.90f, 0.88f, 0.84f, 0.96f),
                TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(18f, posY), new Vector2(68f, 28f));

            valueTmp = CreateCodexText($"{key}Value_Text", parent, font, "100%", 17f, new Color(0.96f, 0.86f, 0.56f, 1f),
                TextAlignmentOptions.Right, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-16f, posY), new Vector2(54f, 28f));

            GameObject sliderObj = CreateUIObject($"{key}_Slider", parent);
            RectTransform sRt = sliderObj.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 0.5f);
            sRt.offsetMin = new Vector2(88f, posY - 12f);
            sRt.offsetMax = new Vector2(-72f, posY + 12f);

            // 背景軌道
            GameObject bgObj = CreateUIObject("Background", sliderObj.transform);
            RectTransform bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.32f);
            bgRt.anchorMax = new Vector2(1f, 0.68f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = uiSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = new Color(0.18f, 0.17f, 0.20f, 0.96f);

            // 填充區域
            GameObject fillArea = CreateUIObject("Fill Area", sliderObj.transform);
            RectTransform faRt = fillArea.GetComponent<RectTransform>();
            faRt.anchorMin = new Vector2(0f, 0.32f);
            faRt.anchorMax = new Vector2(1f, 0.68f);
            faRt.offsetMin = new Vector2(4f, 0f);
            faRt.offsetMax = new Vector2(-4f, 0f);

            GameObject fillObj = CreateUIObject("Fill", fillArea.transform);
            RectTransform fRt = fillObj.GetComponent<RectTransform>();
            fRt.anchorMin = Vector2.zero;
            fRt.anchorMax = Vector2.one;
            fRt.offsetMin = Vector2.zero;
            fRt.offsetMax = Vector2.zero;
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.sprite = uiSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.color = new Color(0.84f, 0.66f, 0.28f, 0.98f);

            // 拖曳把手
            GameObject handleArea = CreateUIObject("Handle Slide Area", sliderObj.transform);
            RectTransform haRt = handleArea.GetComponent<RectTransform>();
            haRt.anchorMin = Vector2.zero;
            haRt.anchorMax = Vector2.one;
            haRt.offsetMin = new Vector2(8f, 0f);
            haRt.offsetMax = new Vector2(-8f, 0f);

            GameObject handleObj = CreateUIObject("Handle", handleArea.transform);
            RectTransform hRt = handleObj.GetComponent<RectTransform>();
            hRt.sizeDelta = new Vector2(16f, 22f);
            Image handleImg = handleObj.AddComponent<Image>();
            handleImg.sprite = uiSprite;
            handleImg.type = Image.Type.Sliced;
            handleImg.color = new Color(0.98f, 0.92f, 0.74f, 1f);

            Slider slider = sliderObj.AddComponent<Slider>();
            slider.fillRect = fRt;
            slider.handleRect = hRt;
            slider.targetGraphic = handleImg;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.5f;
            return slider;
        }

        private static void Style3DStartMenuLiveBackdrop(Scene activeScene, AudioVolumeHudController volumeHud)
        {
            GameObject startMenu = FindSceneObjectByName(activeScene, "StartMenuPanel");
            if (startMenu == null) return;

            // 1. 將 StartMenuPanel 底板改為低透明度暗色遮罩（#0A0809，Alpha 0.45），透出背後 3D 牌桌、命火蠟燭與 Boss「墨」
            Image menuBg = startMenu.GetComponent<Image>();
            if (menuBg != null)
            {
                Undo.RecordObject(menuBg, "Set StartMenuPanel Translucent 3D Live Backdrop");
                Color veil = HexColor("#0A0809");
                veil.a = 0.45f;
                menuBg.color = veil;
            }

            // 2. 四周輕微暗角（raycastTarget = false，強化主視覺聚焦且不阻擋按鈕與背後 3D 牌桌）
            DestroyAllChildrenNamed(startMenu.transform, "StartMenuVignette_Overlay");
            GameObject vignette = CreateUIObject("StartMenuVignette_Overlay", startMenu.transform);
            vignette.transform.SetAsFirstSibling();
            RectTransform vRt = vignette.GetComponent<RectTransform>();
            vRt.anchorMin = Vector2.zero;
            vRt.anchorMax = Vector2.one;
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;

            Color edgeTint = new Color(0.02f, 0.015f, 0.018f, 0.48f);
            CreateSimpleEdgeOverlay("TopVignette", vignette.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 120f), edgeTint);
            CreateSimpleEdgeOverlay("BottomVignette", vignette.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 130f), edgeTint);
            CreateSimpleEdgeOverlay("LeftVignette", vignette.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(150f, 0f), edgeTint);
            CreateSimpleEdgeOverlay("RightVignette", vignette.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(150f, 0f), edgeTint);

            // 3. 確保 StartMenuPanel 掛載 CanvasGroup（供「坐上牌桌」0.35s 平滑淡出使用）
            CanvasGroup menuCg = startMenu.GetComponent<CanvasGroup>();
            if (menuCg == null)
            {
                menuCg = Undo.AddComponent<CanvasGroup>(startMenu);
            }
            menuCg.alpha = 1f;
            menuCg.interactable = true;
            menuCg.blocksRaycasts = true;
            EditorUtility.SetDirty(menuCg);

            // 4. 綁定 UIManager 與 Table3DCameraController（全序列化，零 GameObject.Find）
            Table3DCameraController camCtrl = FindComponentInScene<Table3DCameraController>(activeScene);
            if (camCtrl != null)
            {
                SerializedObject camSo = new SerializedObject(camCtrl);
                SetObjRef(camSo, "startMenuPanel", startMenu);
                camSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(camCtrl);
            }

            UIManager uiMgr = FindComponentInScene<UIManager>(activeScene);
            if (uiMgr != null)
            {
                SerializedObject uiSo = new SerializedObject(uiMgr);
                SetObjRef(uiSo, "startMenuCanvasGroup", menuCg);
                SetObjRef(uiSo, "table3DCameraController", camCtrl);
                SetObjRef(uiSo, "audioVolumeHudController", volumeHud);
                SetFloatProp(uiSo, "startMenuFadeOutDuration", 0.35f);
                uiSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(uiMgr);
            }
        }

        private static void CreateSimpleEdgeOverlay(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 sizeDelta,
            Color color)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = sizeDelta;
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        private static BossDialogueController BuildAndWireBossDialogueUI(Scene activeScene)
        {
            GameObject battlePanel = FindSceneObjectByName(activeScene, "BattlePanel");
            if (battlePanel == null) return null;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            GameManager gm = FindComponentInScene<GameManager>(activeScene);
            if (gm != null)
            {
                // 同步清理場景中已序列化的 Boss 名稱，移除舊版「（第 X 次相遇）」括號字樣
                SerializedObject gmSo = new SerializedObject(gm);
                string[] bossFields = { "bossInkEncounter1", "bossInkEncounter2", "bossInkEncounter3" };
                bool gmChanged = false;
                for (int i = 0; i < bossFields.Length; i++)
                {
                    SerializedProperty nameProp = gmSo.FindProperty($"{bossFields[i]}.displayName");
                    if (nameProp != null && !string.IsNullOrEmpty(nameProp.stringValue) &&
                        (nameProp.stringValue.Contains("相遇") || nameProp.stringValue.Contains("遭遇")))
                    {
                        nameProp.stringValue = "墨";
                        gmChanged = true;
                    }
                }
                if (gmChanged)
                {
                    gmSo.ApplyModifiedProperties();
                    EditorUtility.SetDirty(gm);
                }
            }

            DestroyAllChildrenNamed(battlePanel.transform, "BossDialogue_Panel");

            // 於畫面中上方（靠近 Boss「墨」處，不遮擋手牌、公牌與操作鈕）建立非阻塞暗黑半透明字幕框
            GameObject panel = CreateUIObject("BossDialogue_Panel", battlePanel.transform);
            RectTransform rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -112f);
            rt.sizeDelta = new Vector2(780f, 86f);

            Image bg = panel.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.045f, 0.050f, 0.072f, 0.86f);
            bg.raycastTarget = false;

            Outline outline = panel.AddComponent<Outline>();
            outline.effectColor = new Color(0.54f, 0.68f, 0.80f, 0.72f);
            outline.effectDistance = new Vector2(1.4f, -1.4f);

            CanvasGroup cg = panel.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            // 說話者標籤「墨」（淡金／冷藍高質感小標）
            TMP_Text speakerTmp = CreateCodexText(
                "BossDialogueSpeaker_Text",
                panel.transform,
                font,
                "墨",
                18f,
                new Color(0.76f, 0.86f, 0.96f, 0.96f),
                TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0.5f, 1f),
                new Vector2(0f, -7f),
                new Vector2(200f, 24f));
            speakerTmp.fontStyle = FontStyles.Bold;

            // 台詞文字（繁中 TMP 字型、自動縮放不換行爆框、raycastTarget = false）
            TMP_Text lineTmp = CreateCodexText(
                "BossDialogueLine_Text",
                panel.transform,
                font,
                "「看不清底牌了？拿去擦吧……別輸得太難看。」",
                22f,
                new Color(0.95f, 0.92f, 0.86f, 0.98f),
                TextAlignmentOptions.Center,
                new Vector2(0f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            RectTransform lineRt = lineTmp.rectTransform;
            lineRt.offsetMin = new Vector2(22f, 10f);
            lineRt.offsetMax = new Vector2(-22f, -30f);
            lineTmp.textWrappingMode = TextWrappingModes.Normal;
            lineTmp.enableAutoSizing = true;
            lineTmp.fontSizeMin = 16f;
            lineTmp.fontSizeMax = 23f;

            BossDialogueController controller = panel.AddComponent<BossDialogueController>();
            SerializedObject so = new SerializedObject(controller);
            SetObjRef(so, "canvasGroup", cg);
            SetObjRef(so, "speakerText", speakerTmp);
            SetObjRef(so, "dialogueText", lineTmp);
            SetObjRef(so, "gameManager", gm);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);

            return controller;
        }

        private static void Style3DEventPanelLayout(Scene activeScene)
        {
            GameObject eventPanel = FindSceneObjectByName(activeScene, "EventPanel");
            if (eventPanel == null) return;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            // 1. 確保 EventPanel 最外層為純暗黑半透明遮罩（微透背後 3D 賭桌）
            Image panelBg = eventPanel.GetComponent<Image>();
            if (panelBg != null)
            {
                Undo.RecordObject(panelBg, "Style EventPanel Dark Veil");
                panelBg.color = new Color(0.03f, 0.025f, 0.028f, 0.84f);
            }

            // 2. 先把核心互動／文字子物件暫時移回 EventPanel 根層，避免清理舊背景框時誤刪
            Transform titleTrans = FindChildRecursive(eventPanel.transform, "EventTitle_Text");
            Transform descTrans = FindChildRecursive(eventPanel.transform, "EventDesc_Text");
            Transform buttonsBarTrans = FindChildRecursive(eventPanel.transform, "EventButtons_Bar");
            Transform continueTrans = FindChildRecursive(eventPanel.transform, "EventContinue_Btn");
            Transform smugglerTrans = FindChildRecursive(eventPanel.transform, "EventSmuggler_Bar");

            if (titleTrans != null) Undo.SetTransformParent(titleTrans, eventPanel.transform, "Detach EventTitle_Text");
            if (descTrans != null) Undo.SetTransformParent(descTrans, eventPanel.transform, "Detach EventDesc_Text");
            if (buttonsBarTrans != null) Undo.SetTransformParent(buttonsBarTrans, eventPanel.transform, "Detach EventButtons_Bar");
            if (continueTrans != null) Undo.SetTransformParent(continueTrans, eventPanel.transform, "Detach EventContinue_Btn");
            if (smugglerTrans != null) Undo.SetTransformParent(smugglerTrans, eventPanel.transform, "Detach EventSmuggler_Bar");

            // 3. 徹底移除多餘的藍色背景框（EventCard_Bg）與任何歷史殘留底板
            string[] redundantBgNames =
            {
                "EventCard_Bg",
                "EventContent_Frame",
                "Background_Blue",
                "InnerPanel",
                "Overlay",
                "ContentBg",
                "EventBg"
            };
            for (int i = 0; i < redundantBgNames.Length; i++)
            {
                DestroyAllChildrenNamed(eventPanel.transform, redundantBgNames[i]);
            }

            // 4. 只保留單一統一的暗炭黑褐金邊底框 EventContent_Frame（一體包覆標題、內文與下方選項按鈕）
            GameObject contentFrame = CreateUIObject("EventContent_Frame", eventPanel.transform);
            contentFrame.transform.SetAsFirstSibling();
            RectTransform frameRt = contentFrame.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = new Vector2(0f, -24f);
            frameRt.sizeDelta = new Vector2(1520f, 740f);

            Image frameBg = contentFrame.AddComponent<Image>();
            frameBg.sprite = uiSprite;
            frameBg.type = Image.Type.Sliced;
            frameBg.color = new Color(0.085f, 0.072f, 0.068f, 0.96f);
            frameBg.raycastTarget = false;

            Outline frameOutline = contentFrame.AddComponent<Outline>();
            frameOutline.effectColor = new Color(0.72f, 0.56f, 0.28f, 0.90f);
            frameOutline.effectDistance = new Vector2(2.2f, -2.2f);

            // 標題與內文間細古銅分隔線
            GameObject divider = CreateUIObject("EventTitle_Divider", contentFrame.transform);
            RectTransform divRt = divider.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0f, 1f);
            divRt.anchorMax = new Vector2(1f, 1f);
            divRt.pivot = new Vector2(0.5f, 0.5f);
            divRt.offsetMin = new Vector2(72f, -108f);
            divRt.offsetMax = new Vector2(-72f, -106f);
            Image divImg = divider.AddComponent<Image>();
            divImg.color = new Color(0.72f, 0.56f, 0.28f, 0.48f);
            divImg.raycastTarget = false;

            // 5. 標題 EventTitle_Text 錨定於框內上方（左右內距 72px）
            if (titleTrans is RectTransform titleRt)
            {
                Undo.SetTransformParent(titleTrans, contentFrame.transform, "Parent EventTitle_Text into EventContent_Frame");
                Undo.RecordObject(titleRt, "Layout EventTitle_Text Padded");
                titleRt.anchorMin = new Vector2(0f, 1f);
                titleRt.anchorMax = new Vector2(1f, 1f);
                titleRt.pivot = new Vector2(0.5f, 1f);
                titleRt.offsetMin = new Vector2(72f, -94f);
                titleRt.offsetMax = new Vector2(-72f, -24f);

                TMP_Text t = titleTrans.GetComponent<TMP_Text>();
                if (t != null)
                {
                    Undo.RecordObject(t, "Configure EventTitle_Text Wrap & AutoSize");
                    if (font != null) t.font = font;
                    t.alignment = TextAlignmentOptions.Center;
                    t.textWrappingMode = TextWrappingModes.Normal;
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 24f;
                    t.fontSizeMax = 38f;
                    t.color = new Color(0.98f, 0.88f, 0.58f, 1f);
                    t.raycastTarget = false;
                }
            }

            // 6. 內文與狀態列 EventDesc_Text（左右內距 72px，上下留白適中，自動換行＋縮放 18～26，絕不破框）
            if (descTrans is RectTransform descRt)
            {
                Undo.SetTransformParent(descTrans, contentFrame.transform, "Parent EventDesc_Text into EventContent_Frame");
                Undo.RecordObject(descRt, "Layout EventDesc_Text Padded");
                descRt.anchorMin = Vector2.zero;
                descRt.anchorMax = Vector2.one;
                descRt.pivot = new Vector2(0.5f, 0.5f);
                descRt.offsetMin = new Vector2(72f, 225f);
                descRt.offsetMax = new Vector2(-72f, -128f);

                TMP_Text d = descTrans.GetComponent<TMP_Text>();
                if (d != null)
                {
                    Undo.RecordObject(d, "Configure EventDesc_Text Wrap & AutoSize");
                    if (font != null) d.font = font;
                    d.alignment = TextAlignmentOptions.Center;
                    d.textWrappingMode = TextWrappingModes.Normal;
                    d.enableAutoSizing = true;
                    d.fontSizeMin = 18f;
                    d.fontSizeMax = 26f;
                    d.color = new Color(0.95f, 0.92f, 0.87f, 0.98f);
                    d.raycastTarget = false;
                }
            }

            // 7. 下方選項按鈕列 EventButtons_Bar 收入金邊底框內部下方（左右留白各 36px，底部保留安全間距）
            if (buttonsBarTrans is RectTransform barRt)
            {
                Undo.SetTransformParent(buttonsBarTrans, contentFrame.transform, "Parent EventButtons_Bar into EventContent_Frame");
                Undo.RecordObject(barRt, "Layout EventButtons_Bar Inside Frame");
                barRt.anchorMin = new Vector2(0f, 0f);
                barRt.anchorMax = new Vector2(1f, 0f);
                barRt.pivot = new Vector2(0.5f, 0f);
                barRt.offsetMin = new Vector2(36f, 44f);
                barRt.offsetMax = new Vector2(-36f, 178f);

                HorizontalLayoutGroup hlg = barRt.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null)
                {
                    Undo.RecordObject(hlg, "Tune EventButtons_Bar Spacing");
                    hlg.childAlignment = TextAnchor.MiddleCenter;
                    hlg.spacing = 32f;
                }
            }

            if (continueTrans is RectTransform contRt)
            {
                Undo.SetTransformParent(continueTrans, contentFrame.transform, "Parent EventContinue_Btn into EventContent_Frame");
                Undo.RecordObject(contRt, "Layout EventContinue_Btn Inside Frame");
                contRt.anchorMin = new Vector2(0.5f, 0f);
                contRt.anchorMax = new Vector2(0.5f, 0f);
                contRt.pivot = new Vector2(0.5f, 0f);
                contRt.anchoredPosition = new Vector2(0f, 54f);
            }

            if (smugglerTrans is RectTransform smugRt)
            {
                Undo.SetTransformParent(smugglerTrans, contentFrame.transform, "Parent EventSmuggler_Bar into EventContent_Frame");
                Undo.RecordObject(smugRt, "Layout EventSmuggler_Bar Inside Frame");
                smugRt.anchorMin = new Vector2(0.5f, 0f);
                smugRt.anchorMax = new Vector2(0.5f, 0f);
                smugRt.pivot = new Vector2(0.5f, 0f);
                smugRt.anchoredPosition = new Vector2(0f, 36f);
            }

            // 8. 同步設定所有選項按鈕文字內距（左右 18px、上下 12px）、自動換行與縮放（16～22）
            string[] btnNames = { "OptionA_Btn", "EventReroll_Btn", "OptionB_Btn" };
            for (int i = 0; i < btnNames.Length; i++)
            {
                Transform btnTrans = FindChildRecursive(contentFrame.transform, btnNames[i]);
                if (btnTrans == null) continue;

                if (btnTrans is RectTransform btnRt)
                {
                    Undo.RecordObject(btnRt, $"Size {btnNames[i]}");
                    btnRt.sizeDelta = new Vector2(460f, 122f);
                }

                TMP_Text btnTmp = btnTrans.GetComponentInChildren<TMP_Text>(true);
                if (btnTmp != null)
                {
                    Undo.RecordObject(btnTmp, $"Configure {btnNames[i]} Text");
                    if (font != null) btnTmp.font = font;
                    btnTmp.textWrappingMode = TextWrappingModes.Normal;
                    btnTmp.enableAutoSizing = true;
                    btnTmp.fontSizeMin = 16f;
                    btnTmp.fontSizeMax = 22f;
                    btnTmp.alignment = TextAlignmentOptions.Center;

                    RectTransform bTxtRt = btnTmp.rectTransform;
                    if (bTxtRt != null)
                    {
                        Undo.RecordObject(bTxtRt, $"Pad {btnNames[i]} Text");
                        bTxtRt.anchorMin = Vector2.zero;
                        bTxtRt.anchorMax = Vector2.one;
                        bTxtRt.offsetMin = new Vector2(18f, 12f);
                        bTxtRt.offsetMax = new Vector2(-18f, -12f);
                    }
                }
            }
        }

        private static void SetColorProp(SerializedObject so, string propName, Color value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.colorValue = value;
        }

        private static void SetFloatProp(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = value;
        }

        private static void DestroyAllChildrenNamed(Transform parent, string name)
        {
            if (parent == null) return;
            Transform existing;
            while ((existing = parent.Find(name)) != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TMP_Text CreateCodexText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void CreateStudioPrimitive(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (mat != null) mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private static void WritePropMaterialSet(SerializedProperty prop, in ItemProp3DFactory.PropMaterialSet mats)
        {
            if (prop == null) return;
            SetChildObjRef(prop, "DeepIndigoCloth", mats.DeepIndigoCloth);
            SetChildObjRef(prop, "AntiqueBrass", mats.AntiqueBrass);
            SetChildObjRef(prop, "IvoryCard", mats.IvoryCard);
            SetChildObjRef(prop, "IceBlueMirror", mats.IceBlueMirror);
            SetChildObjRef(prop, "SilverSteel", mats.SilverSteel);
            SetChildObjRef(prop, "DarkIron", mats.DarkIron);
            SetChildObjRef(prop, "Parchment", mats.Parchment);
            SetChildObjRef(prop, "CrimsonWax", mats.CrimsonWax);
            SetChildObjRef(prop, "WoodHandle", mats.WoodHandle);
            SetChildObjRef(prop, "ObsidianFeather", mats.ObsidianFeather);
            SetChildObjRef(prop, "VioletGoldJoker", mats.VioletGoldJoker);
            SetChildObjRef(prop, "HoverGoldRing", mats.HoverGoldRing);
        }

        private static void SetChildObjRef(SerializedProperty parent, string relName, UnityEngine.Object value)
        {
            SerializedProperty child = parent.FindPropertyRelative(relName);
            if (child != null) child.objectReferenceValue = value;
        }

        private static void SetObjRef(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string propName, T[] items) where T : UnityEngine.Object
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray || items == null) return;
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                T found = roots[i].GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        private static GameObject FindSceneObjectByName(Scene scene, string targetName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform t = FindChildRecursive(roots[i].transform, targetName);
                if (t != null) return t.gameObject;
            }
            return null;
        }

        private static Transform FindChildRecursive(Transform current, string targetName)
        {
            if (current == null) return null;
            if (current.name == targetName) return current;
            for (int i = 0; i < current.childCount; i++)
            {
                Transform found = FindChildRecursive(current.GetChild(i), targetName);
                if (found != null) return found;
            }
            return null;
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        #endregion
    }
}
#endif
