#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 一鍵在目前場景的 BattlePanel 下建置「上、中、下三排」完整戰鬥介面（1920x1080）。
    /// 僅透過 Unity Editor API 建立場景物件，不直接修改 .unity / .prefab YAML。
    /// 使用方式：上方選單點選 Tools -> Holdem UI -> Build BattlePanel
    /// </summary>
    public static class BattlePanelBuilder
    {
        private const string CardPrefabPath = "Assets/Prefabs/CardUI.prefab";
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string BattlePanelName = "BattlePanel";

        private static readonly Color PanelBgColor = new Color(0.08f, 0.10f, 0.13f, 1.0f);
        private static readonly Color RowBgColor = new Color(0.12f, 0.15f, 0.20f, 0.65f);
        private static readonly Color PortraitBgColor = new Color(0.22f, 0.16f, 0.20f, 1.0f);
        private static readonly Color SwapBtnColor = new Color(0.20f, 0.42f, 0.62f, 1.0f);
        private static readonly Color ShowdownBtnColor = new Color(0.68f, 0.18f, 0.22f, 1.0f);
        private static readonly Color ItemBtnColor = new Color(0.20f, 0.24f, 0.30f, 1.0f);

        [MenuItem("Tools/Holdem UI/Build BattlePanel", priority = 20)]
        public static void BuildBattlePanel()
        {
            string activePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            if (activePath.EndsWith("SampleScene_3D.unity") || activePath.EndsWith("SampleScene.unity"))
            {
                EditorUtility.DisplayDialog(
                    "已阻擋舊版 v1.0 白盒重建工具",
                    "此工具為早期 v1.0 戰鬥面板白盒腳本，執行會覆寫並遺失 v2.0 與 3D 透明 HUD 綁定！\n\n" +
                    "• 3D 場景（SampleScene_3D）請改用：Tools -> Holdem 3D -> 0. One-Click Repair & Sync All 3D Scene",
                    "了解");
                return;
            }

            GameObject battlePanel = FindSceneObjectByName(BattlePanelName);
            if (battlePanel == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 BattlePanel",
                    $"在目前開啟的場景中找不到名為 \"{BattlePanelName}\" 的物件。\n請確認已開啟 MainGameScene 且 Canvas 下有 {BattlePanelName}。",
                    "確定");
                return;
            }

            GameObject cardPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CardPrefabPath);
            if (cardPrefab == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 CardUI Prefab",
                    $"無法載入 {CardPrefabPath}，請確認 Prefab 路徑是否正確。",
                    "確定");
                return;
            }

            TMP_FontAsset fontAsset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (fontAsset == null)
            {
                fontAsset = TMP_Settings.defaultFontAsset;
                Debug.LogWarning($"[BattlePanelBuilder] 找不到中文字型 {FontAssetPath}，將改用 TMP 預設字型。");
            }

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            if (battlePanel.transform.childCount > 0)
            {
                bool confirmed = EditorUtility.DisplayDialog(
                    "重建 BattlePanel？",
                    "BattlePanel 內目前已存在子物件。\n是否清除現有子物件並重新建置？\n（此操作支援 Ctrl+Z 復原）",
                    "清除並重建",
                    "取消");
                if (!confirmed)
                    return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build BattlePanel UI");
            int undoGroup = Undo.GetCurrentGroup();

            // 清除舊子物件（支援 Undo）
            for (int i = battlePanel.transform.childCount - 1; i >= 0; i--)
            {
                Undo.DestroyObjectImmediate(battlePanel.transform.GetChild(i).gameObject);
            }

            // 設定 BattlePanel 背景顏色與開啟顯示方便即時預覽
            Image panelImage = battlePanel.GetComponent<Image>();
            if (panelImage != null)
            {
                Undo.RecordObject(panelImage, "Style BattlePanel Background");
                panelImage.color = PanelBgColor;
            }

            Undo.RecordObject(battlePanel, "Activate BattlePanel");
            battlePanel.SetActive(true);

            // =========================================================================
            // 1. 上方（Boss 區）：保留上方 80px 給 TopBar_HUD，高度 260px
            // =========================================================================
            RectTransform topArea = CreateSectionPanel(
                "Top_BossArea",
                battlePanel.transform,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 1f),
                anchoredPos: new Vector2(0f, -90f),
                sizeDelta: new Vector2(-60f, 260f),
                bgSprite: uiSprite);

            // BossPortrait（Image）
            GameObject bossPortraitObj = CreateUIObject("BossPortrait", topArea);
            RectTransform portraitRect = bossPortraitObj.GetComponent<RectTransform>();
            SetCenteredRect(portraitRect, new Vector2(-650f, 0f), new Vector2(180f, 180f));
            Image portraitImg = bossPortraitObj.AddComponent<Image>();
            portraitImg.sprite = uiSprite;
            portraitImg.type = Image.Type.Sliced;
            portraitImg.color = PortraitBgColor;
            portraitImg.raycastTarget = false;

            // BossName_Text（TMP）
            CreateTMPText(
                "BossName_Text",
                topArea,
                text: "傀儡師",
                font: fontAsset,
                fontSize: 38f,
                color: Color.white,
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: new Vector2(-375f, 44f),
                sizeDelta: new Vector2(320f, 54f),
                bold: true);

            // BossHP_Text（TMP）
            CreateTMPText(
                "BossHP_Text",
                topArea,
                text: "HP：4 / 4",
                font: fontAsset,
                fontSize: 32f,
                color: new Color(1.0f, 0.45f, 0.45f, 1.0f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: new Vector2(-375f, -20f),
                sizeDelta: new Vector2(320f, 48f),
                bold: true);

            // BossHand_Row（HorizontalLayoutGroup）-> 2 個 CardUI Prefab
            RectTransform bossHandRow = CreateHorizontalRow(
                "BossHand_Row",
                topArea,
                anchoredPos: new Vector2(0f, 0f),
                sizeDelta: new Vector2(340f, 210f),
                spacing: 24f);
            InstantiateCards(cardPrefab, bossHandRow, count: 2, prefix: "BossCard");

            // IntentDesc_Text（TMP，顯示 Boss 下回合意圖文字）
            CreateTMPText(
                "IntentDesc_Text",
                topArea,
                text: "下回合意圖：重擊（本回合贏牌扣 2 血）",
                font: fontAsset,
                fontSize: 28f,
                color: new Color(1.0f, 0.82f, 0.40f, 1.0f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: new Vector2(510f, 0f),
                sizeDelta: new Vector2(540f, 120f),
                bold: false);

            // =========================================================================
            // 2. 中間（公牌區）：y = -370 開始，高度 300px
            // =========================================================================
            RectTransform middleArea = CreateSectionPanel(
                "Middle_CommunityArea",
                battlePanel.transform,
                anchorMin: new Vector2(0f, 1f),
                anchorMax: new Vector2(1f, 1f),
                pivot: new Vector2(0.5f, 1f),
                anchoredPos: new Vector2(0f, -370f),
                sizeDelta: new Vector2(-60f, 300f),
                bgSprite: uiSprite);

            // Community_Row（HorizontalLayoutGroup）-> 5 個 CardUI Prefab
            RectTransform communityRow = CreateHorizontalRow(
                "Community_Row",
                middleArea,
                anchoredPos: new Vector2(0f, 35f),
                sizeDelta: new Vector2(840f, 210f),
                spacing: 24f);
            InstantiateCards(cardPrefab, communityRow, count: 5, prefix: "CommunityCard");

            // PhaseMsg_Text（TMP）
            CreateTMPText(
                "PhaseMsg_Text",
                middleArea,
                text: "請換牌或使用道具",
                font: fontAsset,
                fontSize: 32f,
                color: new Color(0.95f, 0.95f, 0.95f, 1.0f),
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, -108f),
                sizeDelta: new Vector2(1100f, 56f),
                bold: true);

            // =========================================================================
            // 3. 下方（玩家與操作區）：底部往上 20px，高度 370px
            // =========================================================================
            RectTransform bottomArea = CreateSectionPanel(
                "Bottom_PlayerArea",
                battlePanel.transform,
                anchorMin: new Vector2(0f, 0f),
                anchorMax: new Vector2(1f, 0f),
                pivot: new Vector2(0.5f, 0f),
                anchoredPos: new Vector2(0f, 20f),
                sizeDelta: new Vector2(-60f, 370f),
                bgSprite: uiSprite);

            // HandRank_Text（TMP，顯示目前牌型）
            CreateTMPText(
                "HandRank_Text",
                bottomArea,
                text: "目前牌型：一對",
                font: fontAsset,
                fontSize: 34f,
                color: new Color(0.55f, 0.90f, 1.0f, 1.0f),
                alignment: TextAlignmentOptions.MidlineRight,
                anchoredPos: new Vector2(-430f, 55f),
                sizeDelta: new Vector2(420f, 64f),
                bold: true);

            // PlayerHand_Row（HorizontalLayoutGroup）-> 2 個 CardUI Prefab
            RectTransform playerHandRow = CreateHorizontalRow(
                "PlayerHand_Row",
                bottomArea,
                anchoredPos: new Vector2(0f, 55f),
                sizeDelta: new Vector2(340f, 210f),
                spacing: 24f);
            InstantiateCards(cardPrefab, playerHandRow, count: 2, prefix: "PlayerCard");

            // Swap_Btn（Button：換牌）
            CreateButton(
                "Swap_Btn",
                bottomArea,
                label: "換牌",
                font: fontAsset,
                fontSize: 32f,
                bgColor: SwapBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(340f, 55f),
                sizeDelta: new Vector2(200f, 80f));

            // Showdown_Btn（Button：開牌）
            CreateButton(
                "Showdown_Btn",
                bottomArea,
                label: "開牌",
                font: fontAsset,
                fontSize: 32f,
                bgColor: ShowdownBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(570f, 55f),
                sizeDelta: new Vector2(200f, 80f));

            // ItemBar（HorizontalLayoutGroup）-> 4 顆 ItemSlot_Btn（對齊 GameManager.maxInventorySize = 4）
            RectTransform itemBar = CreateHorizontalRow(
                "ItemBar",
                bottomArea,
                anchoredPos: new Vector2(0f, -118f),
                sizeDelta: new Vector2(960f, 84f),
                spacing: 20f);

            for (int i = 0; i < 4; i++)
            {
                CreateButton(
                    $"ItemSlot_Btn_{i}",
                    itemBar,
                    label: $"道具格 {i + 1}",
                    font: fontAsset,
                    fontSize: 26f,
                    bgColor: ItemBtnColor,
                    btnSprite: uiSprite,
                    anchoredPos: Vector2.zero,
                    sizeDelta: new Vector2(220f, 72f));
            }

            // 立即刷新所有 HorizontalLayoutGroup 排版
            LayoutRebuilder.ForceRebuildLayoutImmediate(bossHandRow);
            LayoutRebuilder.ForceRebuildLayoutImmediate(communityRow);
            LayoutRebuilder.ForceRebuildLayoutImmediate(playerHandRow);
            LayoutRebuilder.ForceRebuildLayoutImmediate(itemBar);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(battlePanel.scene);
            Selection.activeGameObject = battlePanel;

            Debug.Log("[BattlePanelBuilder] BattlePanel 三排 UI 建置完成！請記得按 Ctrl+S 儲存場景。");
        }

        private static GameObject FindSceneObjectByName(string targetName)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindRecursive(roots[i].transform, targetName);
                if (found != null)
                    return found.gameObject;
            }
            return null;
        }

        private static Transform FindRecursive(Transform current, string targetName)
        {
            if (current.name == targetName)
                return current;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform result = FindRecursive(current.GetChild(i), targetName);
                if (result != null)
                    return result;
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

        private static RectTransform CreateSectionPanel(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            Sprite bgSprite)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Image img = go.AddComponent<Image>();
            img.sprite = bgSprite;
            img.type = Image.Type.Sliced;
            img.color = RowBgColor;
            img.raycastTarget = false;

            return rt;
        }

        private static RectTransform CreateHorizontalRow(
            string name,
            Transform parent,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            float spacing)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            HorizontalLayoutGroup layout = go.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childScaleWidth = false;
            layout.childScaleHeight = false;

            return rt;
        }

        private static void InstantiateCards(GameObject cardPrefab, Transform parent, int count, string prefix)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(cardPrefab, parent);
                instance.name = $"{prefix}_{i}";
                Undo.RegisterCreatedObjectUndo(instance, $"Instantiate {instance.name}");
            }
        }

        private static TextMeshProUGUI CreateTMPText(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPos,
            Vector2 sizeDelta,
            bool bold)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null)
                tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;

            return tmp;
        }

        private static Button CreateButton(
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
            textRect.offsetMin = new Vector2(8f, 4f);
            textRect.offsetMax = new Vector2(-8f, -4f);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            if (font != null)
                tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;

            return btn;
        }

        private static void SetCenteredRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }
    }
}
#endif
