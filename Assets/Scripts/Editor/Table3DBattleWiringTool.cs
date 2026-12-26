#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 階段 6（步驟 20-B & 20-C）3D 戰鬥實例化、表現層切換與透明 HUD 防穿透瘦身工具：
    /// 選單：Tools -> Holdem 3D -> 3. Wire 3D Battle & Transparent HUD
    /// - 嚴格僅對 Assets/Scenes/SampleScene_3D.unity 執行（絕不修改 SampleScene.unity）。
    /// - 隱藏 9 個白盒 PlaceholderMesh，於 9 個卡位錨點建立實體雙面 Card3D（復用繁中 TMP 字型與 URP/Lit 材質）。
    /// - 掛載並自動綁定 BattlePresenter3D（含 17 個阻擋面板清單與共用結算橫幅／字幕條），切換 GameManager 使用 3D 卡牌與 BattlePresenter3D。
    /// - 透明化 BattlePanel 與三區底圖並關閉 raycastTarget，隱藏 9 張 2D CardUI，將剩餘 HUD 緊貼邊緣為半透明深色玻璃框。
    /// </summary>
    public static class Table3DBattleWiringTool
    {
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string MaterialsFolder = "Assets/Materials/Table3D";

        private static readonly Vector3 CardBodySize = new Vector3(0.21f, 0.006f, 0.30f);
        private const float PlayerCardScaleFactor = 0.85f;
        private static readonly Color GlassBgColor = new Color(0.05f, 0.07f, 0.11f, 0.72f);
        private static readonly Color GlassOutlineColor = new Color(0.62f, 0.54f, 0.38f, 0.52f);

        // 由 Table3DMasterSetupTool.RebuildAndSyncSampleScene3D 統一呼叫（精簡選單）
        public static void Wire3DBattleAndTransparentHud()
        {
            // 0. 嚴格確保僅在 SampleScene_3D.unity 執行，絕不誤改 2D 原場景 SampleScene.unity
            Scene activeScene = EnsureSampleScene3DOpen();
            if (activeScene.path != Target3DScenePath)
            {
                return;
            }

            Table3DLayoutRef layoutRef = FindComponentInScene<Table3DLayoutRef>(activeScene);
            if (layoutRef == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 Table3DLayoutRef",
                    "SampleScene_3D 中尚未建立 Table3D_Root。\n請先執行 Tools -> Holdem 3D -> 1. Setup SampleScene_3D & Whitebox。",
                    "確定");
                return;
            }

            GameObject gameManagersObj = FindSceneObjectByName(activeScene, "GameManagers");
            GameObject battlePanelObj = FindSceneObjectByName(activeScene, "BattlePanel");
            if (gameManagersObj == null || battlePanelObj == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到必要物件",
                    "請確認 SampleScene_3D 中存在 GameManagers 與 BattlePanel。",
                    "確定");
                return;
            }

            GameManager gameManager = gameManagersObj.GetComponent<GameManager>();
            UIManager uiManager = gameManagersObj.GetComponent<UIManager>();
            if (gameManager == null || uiManager == null)
            {
                EditorUtility.DisplayDialog(
                    "缺少核心管理器",
                    "GameManagers 上缺少 GameManager 或 UIManager。",
                    "確定");
                return;
            }

            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (fontAsset == null)
            {
                Debug.LogWarning($"[Table3DBattleWiringTool] 找不到繁中字型 {FontAssetPath}，將退回 TMP 預設字型。");
                fontAsset = TMP_Settings.defaultFontAsset;
            }
            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Wire 3D Battle & Transparent HUD");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 確保根 Canvas 在 Edit Mode 維持啟用
            EnsureRootCanvasesActive(activeScene);

            // 2. 準備實體紙白與金屬背框 URP/Lit 材質
            EnsureCardMaterials(out Material cardPaperMat, out Material cardBackBorderMat, out Material removedSlotMat);

            // 3. 隱藏白盒 PlaceholderMesh，並於 9 個卡位錨點建立／重建實體雙面 Card3D
            HideAllPlaceholders(layoutRef);
            DestroyChildIfExists(layoutRef.transform, "Cards3D_Container");
            GameObject cardsContainer = new GameObject("Cards3D_Container");
            cardsContainer.transform.SetParent(layoutRef.transform, false);
            Undo.RegisterCreatedObjectUndo(cardsContainer, "Create Cards3D_Container");

            Card3D[] bossCard3Ds = SpawnCard3DGroup(
                "BossCard3D",
                layoutRef.BossCardAnchors,
                cardsContainer.transform,
                1f,
                cardPaperMat,
                cardBackBorderMat,
                removedSlotMat,
                fontAsset,
                uiSprite);

            Card3D[] communityCard3Ds = SpawnCard3DGroup(
                "CommunityCard3D",
                layoutRef.CommunityCardAnchors,
                cardsContainer.transform,
                1f,
                cardPaperMat,
                cardBackBorderMat,
                removedSlotMat,
                fontAsset,
                uiSprite);

            Card3D[] playerCard3Ds = SpawnCard3DGroup(
                "PlayerCard3D",
                layoutRef.PlayerCardAnchors,
                cardsContainer.transform,
                PlayerCardScaleFactor,
                cardPaperMat,
                cardBackBorderMat,
                removedSlotMat,
                fontAsset,
                uiSprite);

            // 4. 在 GameManagers 掛載並自動綁定 BattlePresenter3D，並切換 GameManager 指向 3D 卡牌與 BattlePresenter3D
            BattlePresenter3D presenter3D = gameManagersObj.GetComponent<BattlePresenter3D>();
            if (presenter3D == null)
            {
                presenter3D = Undo.AddComponent<BattlePresenter3D>(gameManagersObj);
            }

            List<string> warnings = new List<string>();
            WireBattlePresenter3D(
                activeScene,
                presenter3D,
                uiManager,
                gameManager,
                layoutRef,
                battlePanelObj,
                bossCard3Ds,
                communityCard3Ds,
                playerCard3Ds,
                warnings);

            WireGameManagerFor3D(
                gameManager,
                presenter3D,
                bossCard3Ds,
                communityCard3Ds,
                playerCard3Ds);

            // 5. 3D 戰鬥 HUD 透明瘦身、絕對座標重設與自我修復（重複執行 10 次位置依然 100% 一致）
            ApplyTransparentBattleHudSlimming(battlePanelObj.transform, uiSprite);

            // 6. 同步自我修復 GameManager / UIManager 對戰鬥按鈕與 HUD 文字的參照，防止誤執行舊工具後斷鏈
            RepairBattleHudManagerReferences(gameManager, uiManager, battlePanelObj.transform);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = gameManagersObj;

            if (warnings.Count > 0)
            {
                Debug.LogWarning("[Table3DBattleWiringTool] 已完成 3D 戰鬥綁定，但以下項目未找到：\n- " + string.Join("\n- ", warnings));
            }
            else
            {
                Debug.Log(
                    "[Table3DBattleWiringTool] 完成 SampleScene_3D 步驟 20-B & 20-C 整合！\n" +
                    "- 已隱藏 9 個白盒 PlaceholderMesh，並建立 9 張實體雙面 Card3D（繁中 TMP 字型、4 款成就牌背、RoyalDecree 鎏金邊框反光）。\n" +
                    "- 已將 GameManager 切換為 use3DCards = true 與 BattlePresenter3D（內建雙道防穿透射線與右側情報欄即時連動）。\n" +
                    "- 已將 BattlePanel 與三區底圖設為透明且 raycastTarget = false、隱藏 9 張 2D CardUI、收斂剩餘 HUD 至邊緣玻璃框。\n" +
                    "- 請按 Ctrl+S 儲存 SampleScene_3D.unity 並按 Play 驗收！");
            }
        }

        #region Scene Guard & Materials

        private static Scene EnsureSampleScene3DOpen()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target3DScenePath) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 SampleScene_3D.unity",
                    $"找不到 {Target3DScenePath}。\n請先執行 Tools -> Holdem 3D -> 1. Setup SampleScene_3D & Whitebox。",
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

        private static void EnsureRootCanvasesActive(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Canvas[] canvases = roots[i].GetComponentsInChildren<Canvas>(true);
                for (int j = 0; j < canvases.Length; j++)
                {
                    if (canvases[j].isRootCanvas && !canvases[j].gameObject.activeSelf)
                    {
                        Undo.RecordObject(canvases[j].gameObject, "Activate Root Canvas");
                        canvases[j].gameObject.SetActive(true);
                    }
                }
            }
        }

        private static void EnsureCardMaterials(out Material paperMat, out Material backBorderMat, out Material removedMat)
        {
            if (!AssetDatabase.IsValidFolder("Assets/Materials"))
                AssetDatabase.CreateFolder("Assets", "Materials");
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "Table3D");

            paperMat = CreateOrUpdateLitMat("Mat_CardPaper.mat", HexColor("#ECE6DA"), smoothness: 0.08f, metallic: 0.0f);
            backBorderMat = CreateOrUpdateLitMat("Mat_CardBackBorder.mat", HexColor("#8C6D46"), smoothness: 0.42f, metallic: 0.35f);
            removedMat = CreateOrUpdateLitMat("Mat_CardRemovedSlot.mat", HexColor("#1B1F26"), smoothness: 0.05f, metallic: 0.0f);
        }

        private static Material CreateOrUpdateLitMat(string fileName, Color color, float smoothness, float metallic)
        {
            string path = $"{MaterialsFolder}/{fileName}";
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != lit)
            {
                mat.shader = lit;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void HideAllPlaceholders(Table3DLayoutRef layoutRef)
        {
            HidePlaceholderArray(layoutRef.BossCardAnchors);
            HidePlaceholderArray(layoutRef.CommunityCardAnchors);
            HidePlaceholderArray(layoutRef.PlayerCardAnchors);
        }

        private static void HidePlaceholderArray(Transform[] anchors)
        {
            if (anchors == null) return;
            for (int i = 0; i < anchors.Length; i++)
            {
                if (anchors[i] == null) continue;
                Transform placeholder = anchors[i].Find("PlaceholderMesh");
                if (placeholder != null && placeholder.gameObject.activeSelf)
                {
                    Undo.RecordObject(placeholder.gameObject, "Hide Card PlaceholderMesh");
                    placeholder.gameObject.SetActive(false);
                }
            }
        }

        #endregion

        #region Card3D Physical Construction (Zero Z-Fighting, No GraphicRaycaster)

        private static Card3D[] SpawnCard3DGroup(
            string prefix,
            Transform[] anchors,
            Transform container,
            float scaleFactor,
            Material paperMat,
            Material backBorderMat,
            Material removedMat,
            TMP_FontAsset font,
            Sprite uiSprite)
        {
            int count = anchors != null ? anchors.Length : 0;
            Card3D[] results = new Card3D[count];

            for (int i = 0; i < count; i++)
            {
                Transform anchor = anchors[i];
                if (anchor == null) continue;

                results[i] = BuildSingleCard3D(
                    $"{prefix}_{i}",
                    container,
                    anchor.position,
                    anchor.rotation,
                    scaleFactor,
                    paperMat,
                    backBorderMat,
                    removedMat,
                    font,
                    uiSprite);
            }

            return results;
        }

        private static Card3D BuildSingleCard3D(
            string cardName,
            Transform parent,
            Vector3 worldPos,
            Quaternion worldRot,
            float scaleFactor,
            Material paperMat,
            Material backBorderMat,
            Material removedMat,
            TMP_FontAsset font,
            Sprite uiSprite)
        {
            GameObject root = new GameObject(cardName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = worldRot;
            root.transform.localScale = Vector3.one * scaleFactor;
            Undo.RegisterCreatedObjectUndo(root, $"Create {cardName}");

            Card3D card3D = root.AddComponent<Card3D>();

            // 視覺旋轉與抬升樞紐
            GameObject visualPivot = new GameObject("VisualPivot");
            visualPivot.transform.SetParent(root.transform, false);

            // 貼合牌身尺寸的 BoxCollider（置於 VisualPivot 隨抬升跟隨，供 BattlePresenter3D 射線偵測）
            BoxCollider boxCol = visualPivot.AddComponent<BoxCollider>();
            boxCol.center = Vector3.zero;
            boxCol.size = new Vector3(CardBodySize.x, 0.012f, CardBodySize.z);

            GameObject solidRoot = new GameObject("SolidCardRoot");
            solidRoot.transform.SetParent(visualPivot.transform, false);

            // 1. 牌體實體薄方塊（0.21m × 0.006m × 0.30m，低反光象牙紙白）
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "CardBody";
            body.transform.SetParent(solidRoot.transform, false);
            body.transform.localScale = CardBodySize;
            Object.DestroyImmediate(body.GetComponent<Collider>());
            MeshRenderer bodyRenderer = body.GetComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = paperMat;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.On;
            bodyRenderer.receiveShadows = true;

            // 2. 牌背 3D 金屬框條（4 條薄邊框於 -Y 背面，供 RoyalDecree 翻牌經過吊燈產生真實鎏金反光）
            Renderer[] backBorders = BuildBackMetallicBorderStrips(solidRoot.transform, backBorderMat);

            // 3. 正面 World Space Canvas（+Y 偏移 +0.004m，無 GraphicRaycaster 杜絕阻擋射線）
            Canvas frontCanvas = CreateCardFaceCanvas(
                "FrontCanvas",
                solidRoot.transform,
                localPos: new Vector3(0f, 0.004f, 0f),
                localEuler: new Vector3(90f, 0f, 0f));

            Image frontPaperBg = AddCardFaceImage("FrontPaperBg", frontCanvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, HexColor("#ECE6DA"), uiSprite);
            GameObject frontTempFrame = CreateCardBorderOverlay("FrontTempCopyFrame", frontCanvas.transform, new Color(0.22f, 0.80f, 0.94f, 0.92f), uiSprite, out _);
            frontTempFrame.SetActive(false);

            // 標準撲克牌對角角標：左上角（正向）與右下角（旋轉 180° 倒置對稱）
            TMP_Text cornerRank = AddCardFaceText("CornerRank_Text", frontCanvas.transform, "A", font, 44f, Color.black, TextAlignmentOptions.TopLeft, new Vector2(-56f, 108f), new Vector2(82f, 54f));
            TMP_Text cornerSuit = AddCardFaceText("CornerSuit_Text", frontCanvas.transform, "♠", font, 38f, Color.black, TextAlignmentOptions.TopLeft, new Vector2(-56f, 64f), new Vector2(82f, 48f));
            TMP_Text bottomCornerRank = AddCardFaceText("BottomCornerRank_Text", frontCanvas.transform, "A", font, 44f, Color.black, TextAlignmentOptions.TopLeft, new Vector2(56f, -108f), new Vector2(82f, 54f));
            bottomCornerRank.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);
            TMP_Text bottomCornerSuit = AddCardFaceText("BottomCornerSuit_Text", frontCanvas.transform, "♠", font, 38f, Color.black, TextAlignmentOptions.TopLeft, new Vector2(56f, -64f), new Vector2(82f, 48f));
            bottomCornerSuit.rectTransform.localEulerAngles = new Vector3(0f, 0f, 180f);

            // 中央區：一般牌僅顯示正中央單一放大版花色符號（centerRank 隱藏）；萬能牌／碎鏡廢牌才啟用雙行特殊標示
            TMP_Text centerRank = AddCardFaceText("CenterRank_Text", frontCanvas.transform, string.Empty, font, 72f, Color.black, TextAlignmentOptions.Center, new Vector2(0f, 32f), new Vector2(180f, 84f));
            centerRank.gameObject.SetActive(false);
            TMP_Text centerSuit = AddCardFaceText("CenterSuit_Text", frontCanvas.transform, "♠", font, 118f, Color.black, TextAlignmentOptions.Center, new Vector2(0f, 4f), new Vector2(180f, 132f));
            TMP_Text stateTag = AddCardFaceText("StateTag_Text", frontCanvas.transform, string.Empty, font, 22f, new Color(0.45f, 0.28f, 0.08f, 1f), TextAlignmentOptions.TopRight, new Vector2(54f, 114f), new Vector2(96f, 34f));

            // 烙印角標（血契／鍍金／重擊／暗眼）
            GameObject enchRoot = new GameObject("EnchantmentBadge", typeof(RectTransform));
            enchRoot.transform.SetParent(frontCanvas.transform, false);
            RectTransform enchRt = enchRoot.GetComponent<RectTransform>();
            enchRt.anchorMin = new Vector2(0.5f, 0f);
            enchRt.anchorMax = new Vector2(0.5f, 0f);
            enchRt.pivot = new Vector2(0.5f, 0f);
            enchRt.anchoredPosition = new Vector2(0f, 10f);
            enchRt.sizeDelta = new Vector2(128f, 34f);
            Image enchBg = enchRoot.AddComponent<Image>();
            enchBg.sprite = uiSprite;
            enchBg.type = Image.Type.Sliced;
            enchBg.color = new Color(0.68f, 0.14f, 0.20f, 0.95f);
            enchBg.raycastTarget = false;
            TMP_Text enchText = AddCardFaceText("Enchantment_Text", enchRoot.transform, "血契", font, 22f, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(120f, 32f));
            enchRoot.SetActive(false);

            // 封蠟標記（置於左下空角，避免與右下倒置角標及下方中央烙印徽章重疊）
            GameObject sealBadge = new GameObject("FrontSealBadge", typeof(RectTransform));
            sealBadge.transform.SetParent(frontCanvas.transform, false);
            RectTransform sealRt = sealBadge.GetComponent<RectTransform>();
            sealRt.anchorMin = new Vector2(0f, 0f);
            sealRt.anchorMax = new Vector2(0f, 0f);
            sealRt.pivot = new Vector2(0f, 0f);
            sealRt.anchoredPosition = new Vector2(10f, 10f);
            sealRt.sizeDelta = new Vector2(46f, 46f);
            Image sealBg = sealBadge.AddComponent<Image>();
            sealBg.sprite = uiSprite;
            sealBg.type = Image.Type.Sliced;
            sealBg.color = new Color(0.72f, 0.18f, 0.14f, 0.96f);
            sealBg.raycastTarget = false;
            AddCardFaceText("Seal_Text", sealBadge.transform, "封", font, 26f, new Color(1.0f, 0.90f, 0.65f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(44f, 44f));
            sealBadge.SetActive(false);

            // 追視鎖定覆蓋層
            GameObject lockOverlay = new GameObject("FrontLockOverlay", typeof(RectTransform));
            lockOverlay.transform.SetParent(frontCanvas.transform, false);
            RectTransform lockRt = lockOverlay.GetComponent<RectTransform>();
            lockRt.anchorMin = new Vector2(0.5f, 1f);
            lockRt.anchorMax = new Vector2(0.5f, 1f);
            lockRt.pivot = new Vector2(0.5f, 1f);
            lockRt.anchoredPosition = new Vector2(0f, -8f);
            lockRt.sizeDelta = new Vector2(138f, 34f);
            Image lockBg = lockOverlay.AddComponent<Image>();
            lockBg.sprite = uiSprite;
            lockBg.type = Image.Type.Sliced;
            lockBg.color = new Color(0.36f, 0.12f, 0.56f, 0.94f);
            lockBg.raycastTarget = false;
            AddCardFaceText("Lock_Text", lockOverlay.transform, "追視鎖定", font, 21f, new Color(0.96f, 0.84f, 1f, 1f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(132f, 32f));
            lockOverlay.SetActive(false);

            // 墨蝕覆蓋層（正面）
            GameObject frontInkOverlay = BuildInkOverlay("FrontInkOverlay", frontCanvas.transform, font, uiSprite);
            frontInkOverlay.SetActive(false);

            // 懸停／選取高亮框（正面）
            GameObject frontHighlight = CreateCardBorderOverlay("FrontHighlightFrame", frontCanvas.transform, new Color(0.98f, 0.78f, 0.24f, 1f), uiSprite, out Image frontHighlightImg);
            frontHighlight.SetActive(false);

            // 4. 背面 World Space Canvas（-Y 偏移 -0.004m，旋轉 (-90, 180, 0) 確保背面朝上時紋章正立無鏡像）
            Canvas backCanvas = CreateCardFaceCanvas(
                "BackCanvas",
                solidRoot.transform,
                localPos: new Vector3(0f, -0.004f, 0f),
                localEuler: new Vector3(-90f, 180f, 0f));

            Image backBaseImg = AddCardFaceImage("BackBaseBg", backCanvas.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, HexColor("#3A1419"), uiSprite);

            GameObject backInnerObj = new GameObject("BackInnerBorder", typeof(RectTransform));
            backInnerObj.transform.SetParent(backCanvas.transform, false);
            RectTransform backInnerRt = backInnerObj.GetComponent<RectTransform>();
            backInnerRt.anchorMin = Vector2.zero;
            backInnerRt.anchorMax = Vector2.one;
            backInnerRt.offsetMin = new Vector2(14f, 14f);
            backInnerRt.offsetMax = new Vector2(-14f, -14f);
            Image backInnerImg = backInnerObj.AddComponent<Image>();
            backInnerImg.color = new Color(0.22f, 0.08f, 0.10f, 0.06f);
            backInnerImg.raycastTarget = false;
            Outline backInnerOutline = backInnerObj.AddComponent<Outline>();
            backInnerOutline.effectColor = HexColor("#8C6D46");
            backInnerOutline.effectDistance = new Vector2(3f, -3f);

            TMP_Text backEmblem = AddCardFaceText("BackEmblem_Text", backCanvas.transform, string.Empty, font, 76f, new Color(0.83f, 0.66f, 0.34f, 0.50f), TextAlignmentOptions.Center, Vector2.zero, new Vector2(160f, 120f));
            backEmblem.gameObject.SetActive(false);

            // 墨蝕覆蓋層（背面同步，確保蓋牌狀態噴墨立刻可見、0 幀洩漏）
            GameObject backInkOverlay = BuildInkOverlay("BackInkOverlay", backCanvas.transform, font, uiSprite);
            backInkOverlay.SetActive(false);

            // 懸停／選取高亮框（背面）
            GameObject backHighlight = CreateCardBorderOverlay("BackHighlightFrame", backCanvas.transform, new Color(0.98f, 0.78f, 0.24f, 1f), uiSprite, out Image backHighlightImg);
            backHighlight.SetActive(false);

            // 5. 碎牌剪殘缺佔位標記（預設隱藏）
            GameObject removedVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            removedVisual.name = "RemovedSlotVisual";
            removedVisual.transform.SetParent(root.transform, false);
            removedVisual.transform.localScale = new Vector3(CardBodySize.x * 0.92f, 0.002f, CardBodySize.z * 0.92f);
            Object.DestroyImmediate(removedVisual.GetComponent<Collider>());
            MeshRenderer remMr = removedVisual.GetComponent<MeshRenderer>();
            remMr.sharedMaterial = removedMat;
            remMr.shadowCastingMode = ShadowCastingMode.Off;
            removedVisual.SetActive(false);

            // 6. SerializedObject 綁定 Card3D 所有欄位
            SerializedObject so = new SerializedObject(card3D);
            SetObjRef(so, "visualPivot", visualPivot.transform);
            SetObjRef(so, "solidCardRoot", solidRoot);
            SetObjRef(so, "cardCollider", boxCol);
            SetObjRef(so, "cardBodyRenderer", bodyRenderer);
            SetObjectArray(so, "backBorderRenderers", backBorders);
            SetObjRef(so, "removedHoleVisual", removedVisual);

            SetObjRef(so, "frontPaperBgImage", frontPaperBg);
            SetObjRef(so, "cornerRankText", cornerRank);
            SetObjRef(so, "cornerSuitText", cornerSuit);
            SetObjRef(so, "bottomCornerRankText", bottomCornerRank);
            SetObjRef(so, "bottomCornerSuitText", bottomCornerSuit);
            SetObjRef(so, "centerRankText", centerRank);
            SetObjRef(so, "centerSuitText", centerSuit);
            SetObjRef(so, "enchantmentBadgeRoot", enchRoot);
            SetObjRef(so, "enchantmentBadgeBg", enchBg);
            SetObjRef(so, "enchantmentBadgeText", enchText);
            SetObjRef(so, "stateTagText", stateTag);
            SetObjRef(so, "frontInkOverlay", frontInkOverlay);
            SetObjRef(so, "frontLockOverlay", lockOverlay);
            SetObjRef(so, "frontSealBadge", sealBadge);
            SetObjRef(so, "frontTempCopyFrame", frontTempFrame);
            SetObjRef(so, "frontHighlightFrame", frontHighlight);
            SetObjRef(so, "frontHighlightImage", frontHighlightImg);

            SetObjRef(so, "backBaseImage", backBaseImg);
            SetObjRef(so, "backInnerBorderImage", backInnerImg);
            SetObjRef(so, "backInnerBorderOutline", backInnerOutline);
            SetObjRef(so, "backEmblemText", backEmblem);
            SetObjRef(so, "backInkOverlay", backInkOverlay);
            SetObjRef(so, "backHighlightFrame", backHighlight);
            SetObjRef(so, "backHighlightImage", backHighlightImg);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(card3D);
            return card3D;
        }

        private static Renderer[] BuildBackMetallicBorderStrips(Transform parent, Material borderMat)
        {
            GameObject group = new GameObject("BackMetallicBorders");
            group.transform.SetParent(parent, false);

            float halfW = CardBodySize.x * 0.5f;
            float halfH = CardBodySize.z * 0.5f;
            float stripW = 0.007f;
            float stripY = -0.0038f;
            float stripThick = 0.0014f;

            (string name, Vector3 pos, Vector3 scale)[] strips =
            {
                ("Border_Top",    new Vector3(0f, stripY,  halfH - stripW * 0.5f), new Vector3(CardBodySize.x, stripThick, stripW)),
                ("Border_Bottom", new Vector3(0f, stripY, -halfH + stripW * 0.5f), new Vector3(CardBodySize.x, stripThick, stripW)),
                ("Border_Left",   new Vector3(-halfW + stripW * 0.5f, stripY, 0f), new Vector3(stripW, stripThick, CardBodySize.z - stripW * 2f)),
                ("Border_Right",  new Vector3( halfW - stripW * 0.5f, stripY, 0f), new Vector3(stripW, stripThick, CardBodySize.z - stripW * 2f))
            };

            Renderer[] renderers = new Renderer[strips.Length];
            for (int i = 0; i < strips.Length; i++)
            {
                GameObject s = GameObject.CreatePrimitive(PrimitiveType.Cube);
                s.name = strips[i].name;
                s.transform.SetParent(group.transform, false);
                s.transform.localPosition = strips[i].pos;
                s.transform.localScale = strips[i].scale;
                Object.DestroyImmediate(s.GetComponent<Collider>());
                MeshRenderer mr = s.GetComponent<MeshRenderer>();
                mr.sharedMaterial = borderMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
                renderers[i] = mr;
            }

            return renderers;
        }

        private static Canvas CreateCardFaceCanvas(string name, Transform parent, Vector3 localPos, Vector3 localEuler)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler;
            go.transform.localScale = new Vector3(0.001f, 0.001f, 0.001f); // 210x300 px -> 0.21m x 0.30m

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(210f, 300f);

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.overrideSorting = false;
            // 關鍵：不掛 GraphicRaycaster，避免 World Space 牌面觸發 EventSystem.IsPointerOverGameObject() 擋掉 3D 射線
            return canvas;
        }

        private static Image AddCardFaceImage(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            Color color,
            Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;

            Image img = go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static TMP_Text AddCardFaceText(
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
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static GameObject BuildInkOverlay(string name, Transform parent, TMP_FontAsset font, Sprite uiSprite)
        {
            GameObject overlay = new GameObject(name, typeof(RectTransform));
            overlay.transform.SetParent(parent, false);
            RectTransform rt = overlay.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Image bg = overlay.AddComponent<Image>();
            bg.sprite = uiSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(0.043f, 0.035f, 0.071f, 0.98f); // #0B0912 深濃暗墨
            bg.raycastTarget = false;

            Outline glowOutline = overlay.AddComponent<Outline>();
            glowOutline.effectColor = new Color(0.49f, 0.30f, 1.0f, 0.78f);
            glowOutline.effectDistance = new Vector2(3f, -3f);

            CanvasGroup cg = overlay.AddComponent<CanvasGroup>();
            cg.alpha = 1f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            AddCardFaceText("InkGlyph_Text", overlay.transform, "墨", font, 94f, new Color(0.93f, 0.89f, 1.0f, 1f), TextAlignmentOptions.Center, new Vector2(0f, 34f), new Vector2(180f, 110f));
            AddCardFaceText("InkQuestion_Text", overlay.transform, "?", font, 64f, new Color(0.76f, 0.65f, 0.98f, 0.96f), TextAlignmentOptions.Center, new Vector2(0f, -58f), new Vector2(160f, 80f));
            return overlay;
        }

        private static GameObject CreateCardBorderOverlay(string name, Transform parent, Color color, Sprite uiSprite, out Image borderTintImage)
        {
            GameObject frame = new GameObject(name, typeof(RectTransform));
            frame.transform.SetParent(parent, false);
            RectTransform rt = frame.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-4f, -4f);
            rt.offsetMax = new Vector2(4f, 4f);

            // 4 邊外框條組成中空亮框，絕不遮擋牌面文字
            Image top = AddCardFaceImage("Top", frame.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -9f), Vector2.zero, color, uiSprite);
            AddCardFaceImage("Bottom", frame.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 9f), color, uiSprite);
            AddCardFaceImage("Left", frame.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(9f, 0f), color, uiSprite);
            AddCardFaceImage("Right", frame.transform, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-9f, 0f), Vector2.zero, color, uiSprite);

            // 額外掛一個微透明內框（Outline 變色可一次同步四邊）
            Image mainImg = frame.AddComponent<Image>();
            mainImg.color = new Color(color.r, color.g, color.b, 0.08f);
            mainImg.raycastTarget = false;
            Outline outline = frame.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(5f, -5f);

            borderTintImage = top;
            return frame;
        }

        #endregion

        #region Wiring BattlePresenter3D & GameManager

        private static void WireBattlePresenter3D(
            Scene scene,
            BattlePresenter3D presenter,
            UIManager uiManager,
            GameManager gameManager,
            Table3DLayoutRef layoutRef,
            GameObject battlePanelObj,
            Card3D[] bossCards,
            Card3D[] communityCards,
            Card3D[] playerCards,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(presenter);

            SetObjRef(so, "uiManager", uiManager, warnings);
            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "layoutRef", layoutRef, warnings);
            if (layoutRef != null && layoutRef.TableCandleSystem != null)
            {
                SetObjRef(so, "tableCandleSystem", layoutRef.TableCandleSystem);
            }
            if (layoutRef != null && layoutRef.BossInkPresence != null)
            {
                SetObjRef(so, "bossInkPresence", layoutRef.BossInkPresence);
            }
            if (layoutRef != null && layoutRef.TableItemProps != null)
            {
                SetObjRef(so, "tableItemProps", layoutRef.TableItemProps);
            }
            SetObjRef(so, "battlePanel", battlePanelObj, warnings);

            SetObjectArray(so, "bossCards", bossCards);
            SetObjectArray(so, "communityCards", communityCards);
            SetObjectArray(so, "playerCards", playerCards);

            GameObject bossSubObj = FindSceneObjectByName(scene, "BossSubtitleBar");
            SetObjRef(so, "bossSubtitleBar", bossSubObj != null ? bossSubObj.GetComponent<BossSubtitleBarController>() : null, warnings);

            GameObject playerHpObj = FindSceneObjectByName(scene, "PlayerHP_Text");
            GameObject bossHpObj = FindSceneObjectByName(scene, "BossHP_Text");
            SetObjRef(so, "playerHpFeedbackTarget", playerHpObj != null ? playerHpObj.GetComponent<RectTransform>() : null);
            SetObjRef(so, "bossHpFeedbackTarget", bossHpObj != null ? bossHpObj.GetComponent<RectTransform>() : null);

            GameObject resOverlay = FindSceneObjectByName(scene, "ResolutionBanner_Overlay");
            SetObjRef(so, "resolutionBannerOverlay", resOverlay, warnings);
            if (resOverlay != null)
            {
                Transform rTrans = resOverlay.transform;
                Transform cardTrans = FindChildRecursive(rTrans, "ResolutionBanner_Card");
                SetObjRef(so, "resolutionBannerCard", cardTrans as RectTransform, warnings);
                SetObjRef(so, "resolutionFullScreenDismissButton", FindChildComponent<Button>(rTrans, "FullScreenDismiss_Btn"), warnings);
                SetObjRef(so, "resolutionHeadlineText", FindChildComponent<TMP_Text>(rTrans, "ResolutionHeadline_Text"), warnings);
                SetObjRef(so, "resolutionDetailText", FindChildComponent<TMP_Text>(rTrans, "ResolutionDetail_Text"), warnings);
                SetObjRef(so, "resolutionHintText", FindChildComponent<TMP_Text>(rTrans, "ResolutionHint_Text"), warnings);
            }

            // 第二道防穿透防線：完整綁定所有覆蓋型與非戰鬥面板
            string[] blockingNames =
            {
                "StartMenuPanel",
                "MapPanel",
                "ShopPanel",
                "EventPanel",
                "ResultPanel",
                "RulesPopupPanel",
                "ConfirmNewRun_Dialog",
                "SuitPickerPanel",
                "CardOptionPickerPanel",
                "DeckPickerPanel",
                "ItemOverflowPanel",
                "AchievementsPanel",
                "ProloguePanel",
                "TieDecisionPanel",
                "InkClothAdjustPanel",
                "ResolutionBanner_Overlay",
                "BossSubtitleBar"
            };

            List<GameObject> blockingPanels = new List<GameObject>(blockingNames.Length);
            for (int i = 0; i < blockingNames.Length; i++)
            {
                GameObject panel = FindSceneObjectByName(scene, blockingNames[i]);
                if (panel != null)
                {
                    blockingPanels.Add(panel);
                }
            }
            SetObjectArray(so, "blockingOverlayPanels", blockingPanels.ToArray());

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(presenter);
        }

        private static void WireGameManagerFor3D(
            GameManager gameManager,
            BattlePresenter3D presenter3D,
            Card3D[] bossCards,
            Card3D[] communityCards,
            Card3D[] playerCards)
        {
            SerializedObject so = new SerializedObject(gameManager);

            SerializedProperty use3DProp = so.FindProperty("use3DCards");
            if (use3DProp != null) use3DProp.boolValue = true;

            SetObjRef(so, "battlePresenterSource", presenter3D);
            SetObjectArray(so, "bossCard3Ds", bossCards);
            SetObjectArray(so, "communityCard3Ds", communityCards);
            SetObjectArray(so, "playerCard3Ds", playerCards);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(gameManager);
        }

        #endregion

        #region 3D Transparent Battle HUD Slimming (Idempotent, Self-Healing & Anti-Penetration)

        public static void ApplyTransparentBattleHudSlimming(Transform battlePanel, Sprite uiSprite)
        {
            if (battlePanel == null) return;

            // 1. 停用全螢幕 BattlePanel 與上／中／下三區的整片背景 Image 並強制 raycastTarget = false，徹底防止無形面板吃掉 3D 射線
            DisableBackdropImage(battlePanel);
            DisableBackdropImage(FindChildRecursive(battlePanel, "Top_BossArea"));
            DisableBackdropImage(FindChildRecursive(battlePanel, "Middle_CommunityArea"));
            DisableBackdropImage(FindChildRecursive(battlePanel, "Bottom_PlayerArea"));

            // 清除可能存在於 BattlePanel 本體上的干擾型 LayoutGroup / ContentSizeFitter
            DisableConflictingLayoutComponents(battlePanel.gameObject);

            // 2. 隱藏 2D 卡牌列與 2D Boss 頭像佔位框（3D 場景直接呈現實體牌與對手）
            HideChildIfExists(battlePanel, "BossHand_Row");
            HideChildIfExists(battlePanel, "Community_Row");
            HideChildIfExists(battlePanel, "PlayerHand_Row");
            HideChildIfExists(battlePanel, "BossPortrait");

            // 3. 右側 BattleInspectorPanel 調整為半透明深色玻璃質感（維持右側固定位，x = 1600..1900）
            Transform inspectorTrans = FindChildRecursive(battlePanel, "BattleInspectorPanel");
            if (inspectorTrans != null)
            {
                Undo.RecordObject(inspectorTrans.gameObject, "Activate BattleInspectorPanel");
                inspectorTrans.gameObject.SetActive(true);
                Image inspImg = inspectorTrans.GetComponent<Image>();
                if (inspImg != null)
                {
                    Undo.RecordObject(inspImg, "Glass Style BattleInspectorPanel");
                    inspImg.color = new Color(0.05f, 0.07f, 0.11f, 0.78f);
                }
            }

            // 4. 左上角精簡 Boss 情報玻璃框（緊貼 TopBar_HUD 下方、左緣留白，不遮蓋遠側 Boss 蓋牌與敵方紫火）
            GameObject bossGlass = CreateOrReuseGlassBox(
                "BossHud_GlassBg",
                battlePanel,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(0f, 1f),
                pivot: new Vector2(0f, 1f),
                anchoredPos: new Vector2(20f, -92f),
                sizeDelta: new Vector2(412f, 186f),
                uiSprite: uiSprite);

            ReparentAndResetHudText(
                FindChildRecursive(battlePanel, "BossName_Text"),
                bossGlass.transform,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 1f),
                anchoredPos: new Vector2(0f, -10f),
                sizeDelta: new Vector2(-28f, 38f),
                alignment: TextAlignmentOptions.MidlineLeft,
                minFont: 20f,
                maxFont: 28f,
                allowWrap: false);

            ReparentAndResetHudText(
                FindChildRecursive(battlePanel, "BossHP_Text"),
                bossGlass.transform,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 1f),
                anchoredPos: new Vector2(0f, -48f),
                sizeDelta: new Vector2(-28f, 32f),
                alignment: TextAlignmentOptions.MidlineLeft,
                minFont: 18f,
                maxFont: 24f,
                allowWrap: false);

            ReparentAndResetHudText(
                FindChildRecursive(battlePanel, "IntentDesc_Text"),
                bossGlass.transform,
                anchorMin: new Vector2(0f, 0f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 0.5f),
                anchoredPos: Vector2.zero,
                sizeDelta: Vector2.zero,
                alignment: TextAlignmentOptions.TopLeft,
                minFont: 14f,
                maxFont: 19f,
                allowWrap: true,
                stretchOffsets: true,
                offsetMin: new Vector2(14f, 10f),
                offsetMax: new Vector2(-14f, -84f));

            // 5. 左下角精簡道具與牌型玻璃框（緊貼左下安全區，右緣 x = 712 遠離中線，4 顆按鈕完全內縮絕不被左緣裁切）
            GameObject itemGlass = CreateOrReuseGlassBox(
                "ItemHud_GlassBg",
                battlePanel,
                anchorMin: new Vector2(0f, 0f),
                anchorMax: new Vector2(0f, 0f),
                pivot: new Vector2(0f, 0f),
                anchoredPos: new Vector2(20f, 18f),
                sizeDelta: new Vector2(692f, 134f),
                uiSprite: uiSprite);

            ReparentAndResetHudText(
                FindChildRecursive(battlePanel, "HandRank_Text"),
                itemGlass.transform,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 1f),
                anchoredPos: new Vector2(0f, -8f),
                sizeDelta: new Vector2(-28f, 34f),
                alignment: TextAlignmentOptions.MidlineLeft,
                minFont: 18f,
                maxFont: 24f,
                allowWrap: false);

            Transform itemBar = FindChildRecursive(battlePanel, "ItemBar");
            if (itemBar != null)
            {
                Undo.RecordObject(itemBar.gameObject, "Activate ItemBar");
                itemBar.gameObject.SetActive(true);
                Undo.SetTransformParent(itemBar, itemGlass.transform, "Move ItemBar to ItemHud_GlassBg");
                DisableContentSizeFitter(itemBar.gameObject);

                if (itemBar is RectTransform barRt)
                {
                    Undo.RecordObject(barRt, "Reset ItemBar RectTransform");
                    barRt.localRotation = Quaternion.identity;
                    barRt.localScale = Vector3.one;
                    barRt.anchorMin = new Vector2(0f, 0f);
                    barRt.anchorMax = new Vector2(1f, 0f);
                    barRt.pivot = new Vector2(0.5f, 0f);
                    barRt.anchoredPosition = new Vector2(0f, 12f);
                    barRt.sizeDelta = new Vector2(-24f, 74f); // 692 - 24 = 668px 淨寬，左右各留 12px 邊距
                }

                HorizontalLayoutGroup hlg = itemBar.GetComponent<HorizontalLayoutGroup>();
                if (hlg == null) hlg = Undo.AddComponent<HorizontalLayoutGroup>(itemBar.gameObject);
                Undo.RecordObject(hlg, "Configure ItemBar HorizontalLayoutGroup");
                hlg.enabled = true;
                hlg.padding = new RectOffset(4, 4, 2, 2);
                hlg.spacing = 10f;
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = true;
                hlg.childForceExpandHeight = true;
                hlg.childScaleWidth = false;
                hlg.childScaleHeight = false;

                for (int i = 0; i < itemBar.childCount; i++)
                {
                    Transform slot = itemBar.GetChild(i);
                    Undo.RecordObject(slot.gameObject, "Activate ItemSlot");
                    slot.gameObject.SetActive(true);
                    DisableConflictingLayoutComponents(slot.gameObject);

                    LayoutElement le = slot.GetComponent<LayoutElement>();
                    if (le != null)
                    {
                        Undo.RecordObject(le, "Reset ItemSlot LayoutElement");
                        le.ignoreLayout = false;
                        le.minWidth = 100f;
                        le.preferredWidth = 154f;
                        le.flexibleWidth = 1f;
                        le.preferredHeight = 70f;
                    }

                    if (slot is RectTransform slotRt)
                    {
                        Undo.RecordObject(slotRt, "Reset ItemSlot RectTransform");
                        slotRt.localRotation = Quaternion.identity;
                        slotRt.localScale = Vector3.one;
                        slotRt.sizeDelta = new Vector2(154f, 70f);
                    }

                    TMP_Text slotTmp = slot.GetComponentInChildren<TMP_Text>(true);
                    if (slotTmp != null)
                    {
                        Undo.RecordObject(slotTmp, "AutoSize ItemSlot Text");
                        slotTmp.enableAutoSizing = true;
                        slotTmp.fontSizeMin = 15f;
                        slotTmp.fontSizeMax = 21f;
                        slotTmp.textWrappingMode = TextWrappingModes.Normal;
                        slotTmp.raycastTarget = false;
                    }
                }

                if (itemBar is RectTransform rebuildBar)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(rebuildBar);
                }
            }

            // 6. 右下角行動與賭注玻璃框（緊貼右下安全區、位於 BattleInspectorPanel 左側，高 146px：頂 10 + 賭注 52 + 間距 10 + 按鈕 64 + 底 10）
            GameObject actionGlass = CreateOrReuseGlassBox(
                "ActionHud_GlassBg",
                battlePanel,
                anchorMin: new Vector2(1f, 0f),
                anchorMax: new Vector2(1f, 0f),
                pivot: new Vector2(1f, 0f),
                anchoredPos: new Vector2(-332f, 18f),
                sizeDelta: new Vector2(560f, 146f),
                uiSprite: uiSprite);

            Transform betStakeBox = FindChildRecursive(battlePanel, "BetStake_Box");
            if (betStakeBox != null)
            {
                Undo.RecordObject(betStakeBox.gameObject, "Activate BetStake_Box");
                betStakeBox.gameObject.SetActive(true);
                Undo.SetTransformParent(betStakeBox, actionGlass.transform, "Move BetStake_Box to ActionHud_GlassBg");
                DisableConflictingLayoutComponents(betStakeBox.gameObject);

                if (betStakeBox is RectTransform stakeRt)
                {
                    Undo.RecordObject(stakeRt, "Reset BetStake_Box RectTransform");
                    stakeRt.localRotation = Quaternion.identity;
                    stakeRt.localScale = Vector3.one;
                    stakeRt.anchorMin = new Vector2(0f, 1f);
                    stakeRt.anchorMax = new Vector2(1f, 1f);
                    stakeRt.pivot = new Vector2(0.5f, 1f);
                    stakeRt.anchoredPosition = new Vector2(0f, -10f);
                    stakeRt.sizeDelta = new Vector2(-24f, 52f); // 水平拉伸左右各留 12px 內距（560 - 24 = 536px），與下排 3 按鈕對齊
                }

                Image stakeImg = betStakeBox.GetComponent<Image>();
                if (stakeImg != null)
                {
                    Undo.RecordObject(stakeImg, "Disable BetStake_Box RaycastTarget");
                    stakeImg.enabled = true;
                    stakeImg.raycastTarget = false;
                }

                TMP_Text stakeTmp = betStakeBox.GetComponentInChildren<TMP_Text>(true);
                if (stakeTmp != null)
                {
                    Undo.RecordObject(stakeTmp.gameObject, "Activate BetStake_Text");
                    stakeTmp.gameObject.SetActive(true);
                    DisableConflictingLayoutComponents(stakeTmp.gameObject);
                    if (stakeTmp.rectTransform != null)
                    {
                        RectTransform stRt = stakeTmp.rectTransform;
                        Undo.RecordObject(stRt, "Reset BetStake_Text RectTransform");
                        stRt.localRotation = Quaternion.identity;
                        stRt.localScale = Vector3.one;
                        stRt.anchorMin = Vector2.zero;
                        stRt.anchorMax = Vector2.one;
                        stRt.pivot = new Vector2(0.5f, 0.5f);
                        stRt.offsetMin = new Vector2(10f, 2f);
                        stRt.offsetMax = new Vector2(-10f, -2f);
                    }
                    Undo.RecordObject(stakeTmp, "Style BetStake_Text");
                    stakeTmp.alignment = TextAlignmentOptions.Center;
                    stakeTmp.enableAutoSizing = true;
                    stakeTmp.fontSizeMin = 15f;
                    stakeTmp.fontSizeMax = 24f;
                    stakeTmp.textWrappingMode = TextWrappingModes.Normal;
                    stakeTmp.color = new Color(0.98f, 0.94f, 0.84f, 1f);
                    stakeTmp.raycastTarget = false;
                }
            }

            // 下排橫向等距配置：加注 / 棄牌 / 開牌（距框底 10px、高 64px，與上排賭注框保有 10px 間距）
            PlaceAndResetActionButton(FindChildRecursive(battlePanel, "Raise_Btn"), actionGlass.transform, new Vector2(-178f, 42f), new Vector2(168f, 64f));
            PlaceAndResetActionButton(FindChildRecursive(battlePanel, "Fold_Btn"), actionGlass.transform, new Vector2(0f, 42f), new Vector2(168f, 64f));
            PlaceAndResetActionButton(FindChildRecursive(battlePanel, "Showdown_Btn"), actionGlass.transform, new Vector2(178f, 42f), new Vector2(172f, 64f));

            // 7. PhaseMsg_Box 置於上方安全空隙處（raycastTarget = false 不擋射線，僅取消鈕可點）
            Transform phaseBox = FindChildRecursive(battlePanel, "PhaseMsg_Box");
            if (phaseBox != null)
            {
                Undo.SetTransformParent(phaseBox, battlePanel, "Move PhaseMsg_Box to BattlePanel Top Gap");
                DisableConflictingLayoutComponents(phaseBox.gameObject);
                if (phaseBox is RectTransform pRt)
                {
                    Undo.RecordObject(pRt, "Reset PhaseMsg_Box RectTransform");
                    pRt.localRotation = Quaternion.identity;
                    pRt.localScale = Vector3.one;
                    pRt.anchorMin = new Vector2(0.5f, 1f);
                    pRt.anchorMax = new Vector2(0.5f, 1f);
                    pRt.pivot = new Vector2(0.5f, 1f);
                    pRt.anchoredPosition = new Vector2(-110f, -92f);
                    pRt.sizeDelta = new Vector2(660f, 54f);
                }

                Image pImg = phaseBox.GetComponent<Image>();
                if (pImg != null)
                {
                    Undo.RecordObject(pImg, "PhaseMsg_Box Raycast False");
                    pImg.raycastTarget = false;
                }
            }

            // 確保關鍵彈窗（InkClothAdjustPanel、TieDecisionPanel、ResolutionBanner_Overlay）維持在最上層
            BringChildToFrontIfExists(battlePanel, "InkClothAdjustPanel");
            BringChildToFrontIfExists(battlePanel, "TieDecisionPanel");
            BringChildToFrontIfExists(battlePanel, "ResolutionBanner_Overlay");
        }

        private static void RepairBattleHudManagerReferences(GameManager gameManager, UIManager uiManager, Transform battlePanel)
        {
            if (gameManager != null)
            {
                SerializedObject gmSo = new SerializedObject(gameManager);
                SetObjRef(gmSo, "showdownButton", FindChildComponent<Button>(battlePanel, "Showdown_Btn"));
                SetObjRef(gmSo, "raiseButton", FindChildComponent<Button>(battlePanel, "Raise_Btn"));
                SetObjRef(gmSo, "foldButton", FindChildComponent<Button>(battlePanel, "Fold_Btn"));

                Transform itemBar = FindChildRecursive(battlePanel, "ItemBar");
                if (itemBar != null)
                {
                    List<Button> slotBtns = new List<Button>(4);
                    List<TMP_Text> slotTexts = new List<TMP_Text>(4);
                    for (int i = 0; i < itemBar.childCount; i++)
                    {
                        Transform child = itemBar.GetChild(i);
                        Button btn = child.GetComponent<Button>();
                        if (btn != null)
                        {
                            slotBtns.Add(btn);
                            slotTexts.Add(child.GetComponentInChildren<TMP_Text>(true));
                        }
                    }
                    SetObjectArray(gmSo, "itemSlotButtons", slotBtns.ToArray());
                    SetObjectArray(gmSo, "itemSlotTexts", slotTexts.ToArray());
                }

                gmSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(gameManager);
            }

            if (uiManager != null)
            {
                SerializedObject uiSo = new SerializedObject(uiManager);
                SetObjRef(uiSo, "bossNameText", FindChildComponent<TMP_Text>(battlePanel, "BossName_Text"));
                SetObjRef(uiSo, "bossHpText", FindChildComponent<TMP_Text>(battlePanel, "BossHP_Text"));
                SetObjRef(uiSo, "intentDescText", FindChildComponent<TMP_Text>(battlePanel, "IntentDesc_Text"));
                SetObjRef(uiSo, "handRankText", FindChildComponent<TMP_Text>(battlePanel, "HandRank_Text"));

                Transform stakeBox = FindChildRecursive(battlePanel, "BetStake_Box");
                TMP_Text stakeText = stakeBox != null ? stakeBox.GetComponentInChildren<TMP_Text>(true) : FindChildComponent<TMP_Text>(battlePanel, "BetStake_Text");
                SetObjRef(uiSo, "betStakeText", stakeText);

                Transform phaseBox = FindChildRecursive(battlePanel, "PhaseMsg_Box");
                SetObjRef(uiSo, "phaseMsgContainer", phaseBox != null ? phaseBox.gameObject : null);
                SetObjRef(uiSo, "phaseMsgText", FindChildComponent<TMP_Text>(battlePanel, "PhaseMsg_Text"));

                uiSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(uiManager);
            }
        }

        private static void DisableConflictingLayoutComponents(GameObject go)
        {
            if (go == null) return;
            LayoutGroup[] groups = go.GetComponents<LayoutGroup>();
            for (int i = 0; i < groups.Length; i++)
            {
                if (groups[i] != null && groups[i].enabled)
                {
                    Undo.RecordObject(groups[i], $"Disable LayoutGroup on {go.name}");
                    groups[i].enabled = false;
                }
            }
            DisableContentSizeFitter(go);
        }

        private static void DisableContentSizeFitter(GameObject go)
        {
            if (go == null) return;
            ContentSizeFitter csf = go.GetComponent<ContentSizeFitter>();
            if (csf != null && csf.enabled)
            {
                Undo.RecordObject(csf, $"Disable ContentSizeFitter on {go.name}");
                csf.enabled = false;
            }
        }

        private static void DisableBackdropImage(Transform target)
        {
            if (target == null) return;
            Image img = target.GetComponent<Image>();
            if (img != null)
            {
                Undo.RecordObject(img, $"Disable Backdrop Image on {target.name}");
                img.raycastTarget = false;
                img.enabled = false;
            }
        }

        private static void HideChildIfExists(Transform root, string childName)
        {
            Transform t = FindChildRecursive(root, childName);
            if (t != null && t.gameObject.activeSelf)
            {
                Undo.RecordObject(t.gameObject, $"Hide {childName}");
                t.gameObject.SetActive(false);
            }
        }

        private static void BringChildToFrontIfExists(Transform root, string childName)
        {
            Transform t = FindChildRecursive(root, childName);
            if (t != null)
            {
                t.SetAsLastSibling();
            }
        }

        private static GameObject CreateOrReuseGlassBox(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Sprite uiSprite)
        {
            Transform existing = parent.Find(name);
            GameObject go;
            if (existing != null)
            {
                go = existing.gameObject;
                Undo.RecordObject(go, $"Activate {name}");
                go.SetActive(true);
            }
            else
            {
                go = new GameObject(name, typeof(RectTransform));
                go.layer = LayerMask.NameToLayer("UI");
                go.transform.SetParent(parent, false);
                Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            }

            DisableConflictingLayoutComponents(go);

            RectTransform rt = go.GetComponent<RectTransform>();
            Undo.RecordObject(rt, $"Reset {name} RectTransform");
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.GetComponent<Image>() ?? Undo.AddComponent<Image>(go);
            Undo.RecordObject(img, $"Style {name}");
            img.enabled = true;
            img.sprite = uiSprite;
            img.type = Image.Type.Sliced;
            img.color = GlassBgColor;
            img.raycastTarget = false; // 玻璃底框不攔截 3D 射線，僅內部真實按鈕攔截

            Outline outline = go.GetComponent<Outline>() ?? Undo.AddComponent<Outline>(go);
            Undo.RecordObject(outline, $"Outline {name}");
            outline.effectColor = GlassOutlineColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            return go;
        }

        private static void ReparentAndResetHudText(
            Transform textTrans,
            Transform newParent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            TextAlignmentOptions alignment,
            float minFont,
            float maxFont,
            bool allowWrap,
            bool stretchOffsets = false,
            Vector2 offsetMin = default,
            Vector2 offsetMax = default)
        {
            if (textTrans == null) return;
            Undo.RecordObject(textTrans.gameObject, $"Activate {textTrans.name}");
            textTrans.gameObject.SetActive(true);
            Undo.SetTransformParent(textTrans, newParent, $"Move {textTrans.name}");
            DisableConflictingLayoutComponents(textTrans.gameObject);

            if (textTrans is RectTransform rt)
            {
                Undo.RecordObject(rt, $"Reset {textTrans.name} RectTransform");
                rt.localRotation = Quaternion.identity;
                rt.localScale = Vector3.one;
                rt.anchorMin = anchorMin;
                rt.anchorMax = anchorMax;
                rt.pivot = pivot;
                if (stretchOffsets)
                {
                    rt.offsetMin = offsetMin;
                    rt.offsetMax = offsetMax;
                }
                else
                {
                    rt.anchoredPosition = anchoredPos;
                    rt.sizeDelta = sizeDelta;
                }
            }

            TMP_Text tmp = textTrans.GetComponent<TMP_Text>();
            if (tmp != null)
            {
                Undo.RecordObject(tmp, $"Style {textTrans.name}");
                tmp.enabled = true;
                tmp.alignment = alignment;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = minFont;
                tmp.fontSizeMax = maxFont;
                tmp.textWrappingMode = allowWrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                tmp.overflowMode = TextOverflowModes.Ellipsis;
                tmp.raycastTarget = false;
            }
        }

        private static void PlaceAndResetActionButton(Transform btnTrans, Transform newParent, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            if (btnTrans == null) return;
            Undo.RecordObject(btnTrans.gameObject, $"Activate {btnTrans.name}");
            btnTrans.gameObject.SetActive(true);
            Undo.SetTransformParent(btnTrans, newParent, $"Move {btnTrans.name}");
            DisableConflictingLayoutComponents(btnTrans.gameObject);

            if (btnTrans is RectTransform rt)
            {
                Undo.RecordObject(rt, $"Reset {btnTrans.name} RectTransform");
                rt.localRotation = Quaternion.identity;
                rt.localScale = Vector3.one;
                rt.anchorMin = new Vector2(0.5f, 0f);
                rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = anchoredPos;
                rt.sizeDelta = sizeDelta;
            }

            TMP_Text btnTmp = btnTrans.GetComponentInChildren<TMP_Text>(true);
            if (btnTmp != null)
            {
                Undo.RecordObject(btnTmp, $"AutoSize {btnTrans.name} Text");
                btnTmp.enableAutoSizing = true;
                btnTmp.fontSizeMin = 18f;
                btnTmp.fontSizeMax = 26f;
                btnTmp.textWrappingMode = TextWrappingModes.NoWrap;
                btnTmp.raycastTarget = false;
            }
        }

        #endregion

        #region Utilities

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

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            Transform found = FindChildRecursive(parent, childName);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform existing = parent.Find(childName);
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        private static void SetObjRef(SerializedObject so, string propName, Object value, List<string> warnings = null)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                warnings?.Add($"{so.targetObject.GetType().Name}.{propName} 欄位不存在");
                return;
            }

            if (value == null)
            {
                warnings?.Add($"{so.targetObject.GetType().Name}.{propName} 找不到對應物件");
                return;
            }

            prop.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string propName, T[] items) where T : Object
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray || items == null) return;

            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        #endregion
    }
}
#endif
