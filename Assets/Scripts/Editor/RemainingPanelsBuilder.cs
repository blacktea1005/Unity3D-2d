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
    /// 一鍵建置 TopBar_HUD 與其餘 5 個 Panel（ShopPanel、MapPanel、EventPanel、StartMenuPanel、ResultPanel）。
    /// 僅透過 Unity Editor API 建立場景物件，不直接修改 .unity / .prefab YAML。
    /// 使用方式：上方選單點選 Tools -> Holdem UI -> 對應選項
    /// </summary>
    public static class RemainingPanelsBuilder
    {
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";

        private static readonly string[] FullScreenPanels =
        {
            "BattlePanel", "ShopPanel", "MapPanel", "EventPanel", "StartMenuPanel", "ResultPanel"
        };

        private static readonly Color TopBarBgColor = new Color(0.05f, 0.06f, 0.09f, 0.92f);
        private static readonly Color ShopBgColor = new Color(0.09f, 0.08f, 0.12f, 1.0f);
        private static readonly Color ShopSlotBgColor = new Color(0.14f, 0.16f, 0.22f, 0.95f);
        private static readonly Color MapBgColor = new Color(0.08f, 0.09f, 0.12f, 1.0f);
        private static readonly Color OverlayBgColor = new Color(0.05f, 0.05f, 0.08f, 0.92f);
        private static readonly Color CardFrameBgColor = new Color(0.12f, 0.14f, 0.19f, 0.98f);
        private static readonly Color StartMenuBgColor = new Color(0.07f, 0.06f, 0.09f, 1.0f);

        private static readonly Color HpTextColor = new Color(1.0f, 0.48f, 0.48f, 1.0f);
        private static readonly Color GoldTextColor = new Color(1.0f, 0.82f, 0.40f, 1.0f);
        private static readonly Color FloorTextColor = new Color(0.84f, 0.90f, 1.0f, 1.0f);
        private static readonly Color SubTextColor = new Color(0.84f, 0.87f, 0.91f, 1.0f);

        private static readonly Color BuyBtnColor = new Color(0.70f, 0.48f, 0.16f, 1.0f);
        private static readonly Color HealBtnColor = new Color(0.16f, 0.48f, 0.32f, 1.0f);
        private static readonly Color NeutralBtnColor = new Color(0.24f, 0.28f, 0.34f, 1.0f);
        private static readonly Color AccentBlueBtnColor = new Color(0.18f, 0.36f, 0.56f, 1.0f);
        private static readonly Color AccentAmberBtnColor = new Color(0.52f, 0.32f, 0.16f, 1.0f);
        private static readonly Color AccentRedBtnColor = new Color(0.58f, 0.16f, 0.22f, 1.0f);

        [MenuItem("Tools/Holdem UI/Build TopBar_HUD + Remaining 5 Panels", priority = 21)]
        public static void BuildTopBarAndRemainingPanels()
        {
            string activePath = SceneManager.GetActiveScene().path;
            if (activePath.EndsWith("SampleScene_3D.unity") || activePath.EndsWith("SampleScene.unity"))
            {
                EditorUtility.DisplayDialog(
                    "已阻擋舊版 v1.0 白盒重建工具",
                    "此工具為早期 v1.0 白盒建置腳本，執行會將主選單覆寫回舊版「暗黑德州撲克肉鴿／4・6・8 層」畫面！\n\n" +
                    "• 3D 場景（SampleScene_3D）請改用：Tools -> Holdem 3D -> 0. One-Click Repair & Sync All 3D Scene\n" +
                    "• 2D 場景（SampleScene）請勿再覆寫封存版。",
                    "了解");
                return;
            }

            string[] targetNames =
            {
                "TopBar_HUD", "ShopPanel", "MapPanel", "EventPanel", "StartMenuPanel", "ResultPanel"
            };

            List<GameObject> existingWithChildren = new List<GameObject>();
            foreach (string panelName in targetNames)
            {
                GameObject panel = FindSceneObjectByName(panelName);
                if (panel == null)
                {
                    EditorUtility.DisplayDialog(
                        "找不到 UI 物件",
                        $"在目前開啟的場景中找不到名為 \"{panelName}\" 的物件。\n請確認已開啟 MainGameScene。",
                        "確定");
                    return;
                }

                if (panel.transform.childCount > 0)
                    existingWithChildren.Add(panel);
            }

            if (existingWithChildren.Count > 0)
            {
                string names = string.Join("、", existingWithChildren.ConvertAll(p => p.name));
                bool confirmed = EditorUtility.DisplayDialog(
                    "重建 TopBar_HUD 與其餘 5 個 Panel？",
                    $"以下物件內目前已存在子物件：{names}\n是否清除現有子物件並全部重新建置？\n（此操作支援 Ctrl+Z 復原）",
                    "清除並重建",
                    "取消");
                if (!confirmed)
                    return;
            }

            TMP_FontAsset font = LoadFontAsset();
            Sprite uiSprite = LoadUISprite();

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build TopBar_HUD and Remaining 5 Panels");
            int undoGroup = Undo.GetCurrentGroup();

            // 先隱藏 BattlePanel 與其他全螢幕 Panel，避免互相疊加干擾檢視
            SetAllFullScreenPanelsActive(false);

            GameObject topBar = FindSceneObjectByName("TopBar_HUD");
            GameObject shopPanel = FindSceneObjectByName("ShopPanel");

            BuildTopBarHUDInternal(topBar, font);
            BuildShopPanelInternal(shopPanel, font, uiSprite);
            BuildMapPanelInternal(FindSceneObjectByName("MapPanel"), font, uiSprite);
            BuildEventPanelInternal(FindSceneObjectByName("EventPanel"), font, uiSprite);
            BuildStartMenuPanelInternal(FindSceneObjectByName("StartMenuPanel"), font, uiSprite);
            BuildResultPanelInternal(FindSceneObjectByName("ResultPanel"), font, uiSprite);

            // 預設開啟 TopBar_HUD 與 ShopPanel 方便立即檢視，其餘可於 Hierarchy 逐一勾選確認
            SetObjectActive(topBar, true);
            SetObjectActive(shopPanel, true);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = shopPanel;

            Debug.Log("[RemainingPanelsBuilder] 已隱藏 BattlePanel，並完成建置 TopBar_HUD、ShopPanel、MapPanel、EventPanel、StartMenuPanel、ResultPanel！請記得按 Ctrl+S 儲存場景。");
        }

        // =========================================================================
        // 1. TopBar_HUD（頂部狀態列：生命 / 金幣 / 樓層）
        // =========================================================================
        private static void BuildTopBarHUDInternal(GameObject topBar, TMP_FontAsset font)
        {
            ClearChildren(topBar);

            Image bgImg = topBar.GetComponent<Image>();
            if (bgImg != null)
            {
                Undo.RecordObject(bgImg, "Style TopBar_HUD Background");
                bgImg.color = TopBarBgColor;
                bgImg.raycastTarget = false;
            }

            HorizontalLayoutGroup layout = topBar.GetComponent<HorizontalLayoutGroup>();
            if (layout == null)
            {
                layout = Undo.AddComponent<HorizontalLayoutGroup>(topBar);
            }
            else
            {
                Undo.RecordObject(layout, "Configure TopBar_HUD Layout");
            }

            layout.padding = new RectOffset(80, 80, 0, 0);
            layout.spacing = 40f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childScaleWidth = false;
            layout.childScaleHeight = false;

            CreateTMPText(
                "PlayerHP_Text",
                topBar.transform,
                text: "生命：4 / 4",
                font: font,
                fontSize: 32f,
                color: HpTextColor,
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(400f, 60f),
                bold: true);

            CreateTMPText(
                "Gold_Text",
                topBar.transform,
                text: "金幣：0",
                font: font,
                fontSize: 32f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(400f, 60f),
                bold: true);

            CreateTMPText(
                "Floor_Text",
                topBar.transform,
                text: "樓層：1 / 6",
                font: font,
                fontSize: 32f,
                color: FloorTextColor,
                alignment: TextAlignmentOptions.MidlineRight,
                anchoredPos: Vector2.zero,
                sizeDelta: new Vector2(400f, 60f),
                bold: true);

            LayoutRebuilder.ForceRebuildLayoutImmediate(topBar.GetComponent<RectTransform>());
        }

        // =========================================================================
        // 2. ShopPanel（黑市商店）
        // =========================================================================
        private static void BuildShopPanelInternal(GameObject panel, TMP_FontAsset font, Sprite uiSprite)
        {
            PreparePanel(panel, ShopBgColor);

            // ShopGold_Text（TMP）
            CreateTMPText(
                "ShopGold_Text",
                panel.transform,
                text: "持有金幣：10 金",
                font: font,
                fontSize: 42f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 360f),
                sizeDelta: new Vector2(640f, 70f),
                bold: true);

            // Shelf_Row（空物件加 HorizontalLayoutGroup）-> 3 個 ShopSlot
            GameObject shelfRowObj = CreateUIObject("Shelf_Row", panel.transform);
            RectTransform shelfRowRect = shelfRowObj.GetComponent<RectTransform>();
            SetCenteredRect(shelfRowRect, new Vector2(0f, 20f), new Vector2(1380f, 480f));

            HorizontalLayoutGroup shelfLayout = shelfRowObj.AddComponent<HorizontalLayoutGroup>();
            shelfLayout.spacing = 45f;
            shelfLayout.childAlignment = TextAnchor.MiddleCenter;
            shelfLayout.childControlWidth = false;
            shelfLayout.childControlHeight = false;
            shelfLayout.childForceExpandWidth = false;
            shelfLayout.childForceExpandHeight = false;
            shelfLayout.childScaleWidth = false;
            shelfLayout.childScaleHeight = false;

            string[] sampleNames = { "放大鏡", "懷錶", "烏鴉羽毛" };
            string[] sampleDescs =
            {
                "翻開敵人隨機 1 張暗牌（持續至本回合結束）。",
                "本回合額外獲得 +1 次手牌換牌機會。",
                "選取 1 張已翻開的公牌棄掉並重抽替換。"
            };
            string[] samplePrices = { "3 金", "4 金", "4 金" };

            for (int i = 0; i < 3; i++)
            {
                CreateShopSlot(
                    $"ShopSlot_{i}",
                    shelfRowRect,
                    sampleNames[i],
                    sampleDescs[i],
                    samplePrices[i],
                    font,
                    uiSprite);
            }

            // Heal_Btn（Button：回復 1 血 / 4 金）
            CreateButton(
                "Heal_Btn",
                panel.transform,
                label: "回復 1 血 / 4 金",
                font: font,
                fontSize: 30f,
                bgColor: HealBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(-210f, -355f),
                sizeDelta: new Vector2(340f, 88f));

            // LeaveShop_Btn（Button：進入下一層）
            CreateButton(
                "LeaveShop_Btn",
                panel.transform,
                label: "進入下一層",
                font: font,
                fontSize: 30f,
                bgColor: NeutralBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(210f, -355f),
                sizeDelta: new Vector2(300f, 88f));

            LayoutRebuilder.ForceRebuildLayoutImmediate(shelfRowRect);
        }

        private static void CreateShopSlot(
            string name,
            Transform parent,
            string sampleName,
            string sampleDesc,
            string samplePrice,
            TMP_FontAsset font,
            Sprite uiSprite)
        {
            GameObject slotObj = CreateUIObject(name, parent);
            RectTransform slotRect = slotObj.GetComponent<RectTransform>();
            SetCenteredRect(slotRect, Vector2.zero, new Vector2(420f, 460f));

            Image slotBg = slotObj.AddComponent<Image>();
            slotBg.sprite = uiSprite;
            slotBg.type = Image.Type.Sliced;
            slotBg.color = ShopSlotBgColor;
            slotBg.raycastTarget = false;

            CreateTMPText(
                "ItemName_Text",
                slotRect,
                text: sampleName,
                font: font,
                fontSize: 34f,
                color: Color.white,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 165f),
                sizeDelta: new Vector2(360f, 60f),
                bold: true);

            CreateTMPText(
                "ItemDesc_Text",
                slotRect,
                text: sampleDesc,
                font: font,
                fontSize: 25f,
                color: SubTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 35f),
                sizeDelta: new Vector2(360f, 170f),
                bold: false);

            CreateTMPText(
                "Price_Text",
                slotRect,
                text: samplePrice,
                font: font,
                fontSize: 32f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, -88f),
                sizeDelta: new Vector2(320f, 50f),
                bold: true);

            CreateButton(
                "Buy_Btn",
                slotRect,
                label: "購買",
                font: font,
                fontSize: 30f,
                bgColor: BuyBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -168f),
                sizeDelta: new Vector2(240f, 72f));
        }

        // =========================================================================
        // 3. MapPanel（選路地圖）
        // =========================================================================
        private static void BuildMapPanelInternal(GameObject panel, TMP_FontAsset font, Sprite uiSprite)
        {
            PreparePanel(panel, MapBgColor);

            // MapTitle_Text（TMP）
            CreateTMPText(
                "MapTitle_Text",
                panel.transform,
                text: "選擇下一層路線",
                font: font,
                fontSize: 44f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 365f),
                sizeDelta: new Vector2(800f, 72f),
                bold: true);

            // FloorColumns_Row（空物件加 HorizontalLayoutGroup，Child Alignment = Middle Center, Spacing = 40）
            GameObject floorRowObj = CreateUIObject("FloorColumns_Row", panel.transform);
            RectTransform floorRowRect = floorRowObj.GetComponent<RectTransform>();
            SetCenteredRect(floorRowRect, new Vector2(0f, -45f), new Vector2(1760f, 720f));

            HorizontalLayoutGroup layout = floorRowObj.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 40f;
            layout.padding = new RectOffset(30, 30, 20, 20);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            layout.childScaleWidth = false;
            layout.childScaleHeight = false;

            LayoutRebuilder.ForceRebuildLayoutImmediate(floorRowRect);
        }

        // =========================================================================
        // 4. EventPanel（神秘事件：中間深色底框，下方左右並排 OptionA / OptionB）
        // =========================================================================
        private static void BuildEventPanelInternal(GameObject panel, TMP_FontAsset font, Sprite uiSprite)
        {
            PreparePanel(panel, OverlayBgColor);

            // 中間深色底框（不阻擋點擊）
            GameObject cardBgObj = CreateUIObject("EventCard_Bg", panel.transform);
            RectTransform cardBgRect = cardBgObj.GetComponent<RectTransform>();
            SetCenteredRect(cardBgRect, new Vector2(0f, -20f), new Vector2(1160f, 640f));
            Image cardBgImg = cardBgObj.AddComponent<Image>();
            cardBgImg.sprite = uiSprite;
            cardBgImg.type = Image.Type.Sliced;
            cardBgImg.color = CardFrameBgColor;
            cardBgImg.raycastTarget = false;

            // EventTitle_Text（TMP）
            CreateTMPText(
                "EventTitle_Text",
                panel.transform,
                text: "賭徒的交易",
                font: font,
                fontSize: 44f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 200f),
                sizeDelta: new Vector2(1020f, 74f),
                bold: true);

            // EventDesc_Text（TMP）
            CreateTMPText(
                "EventDesc_Text",
                panel.transform,
                text: "一名蒙面賭徒在陰暗的牌桌旁向你招手，提出了一場高風險的血色交易……",
                font: font,
                fontSize: 30f,
                color: SubTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 20f),
                sizeDelta: new Vector2(1000f, 220f),
                bold: false);

            // 下方左右並排 OptionA_Btn 與 OptionB_Btn
            CreateButton(
                "OptionA_Btn",
                panel.transform,
                label: "選項 A：扣 1 血，獲得 7 金",
                font: font,
                fontSize: 26f,
                bgColor: AccentRedBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(-255f, -205f),
                sizeDelta: new Vector2(470f, 110f));

            CreateButton(
                "OptionB_Btn",
                panel.transform,
                label: "選項 B：無事離開",
                font: font,
                fontSize: 26f,
                bgColor: NeutralBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(255f, -205f),
                sizeDelta: new Vector2(470f, 110f));
        }

        // =========================================================================
        // 5. StartMenuPanel（主選單）
        // =========================================================================
        private static void BuildStartMenuPanelInternal(GameObject panel, TMP_FontAsset font, Sprite uiSprite)
        {
            PreparePanel(panel, StartMenuBgColor);

            // GameTitle_Text（TMP）
            CreateTMPText(
                "GameTitle_Text",
                panel.transform,
                text: "暗黑德州撲克肉鴿",
                font: font,
                fontSize: 76f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 220f),
                sizeDelta: new Vector2(1200f, 140f),
                bold: true);

            // ShortMode_Btn（快節奏 4 層）
            CreateButton(
                "ShortMode_Btn",
                panel.transform,
                label: "快節奏（4 層）",
                font: font,
                fontSize: 32f,
                bgColor: AccentBlueBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -10f),
                sizeDelta: new Vector2(460f, 92f));

            // MediumMode_Btn（標準 6 層）
            CreateButton(
                "MediumMode_Btn",
                panel.transform,
                label: "標準（6 層）",
                font: font,
                fontSize: 32f,
                bgColor: AccentAmberBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -130f),
                sizeDelta: new Vector2(460f, 92f));

            // LongMode_Btn（長征 8 層）
            CreateButton(
                "LongMode_Btn",
                panel.transform,
                label: "長征（8 層）",
                font: font,
                fontSize: 32f,
                bgColor: AccentRedBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -250f),
                sizeDelta: new Vector2(460f, 92f));
        }

        // =========================================================================
        // 6. ResultPanel（結算畫面）
        // =========================================================================
        private static void BuildResultPanelInternal(GameObject panel, TMP_FontAsset font, Sprite uiSprite)
        {
            PreparePanel(panel, OverlayBgColor);

            // ResultTitle_Text（TMP）
            CreateTMPText(
                "ResultTitle_Text",
                panel.transform,
                text: "通關 / 落敗",
                font: font,
                fontSize: 72f,
                color: GoldTextColor,
                alignment: TextAlignmentOptions.Center,
                anchoredPos: new Vector2(0f, 100f),
                sizeDelta: new Vector2(1000f, 140f),
                bold: true);

            // Restart_Btn（重新開始）
            CreateButton(
                "Restart_Btn",
                panel.transform,
                label: "重新開始",
                font: font,
                fontSize: 36f,
                bgColor: AccentRedBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(0f, -110f),
                sizeDelta: new Vector2(360f, 96f));
        }

        // =========================================================================
        // Helpers
        // =========================================================================
        private static void SetAllFullScreenPanelsActive(bool active)
        {
            foreach (string name in FullScreenPanels)
            {
                GameObject go = FindSceneObjectByName(name);
                if (go != null)
                    SetObjectActive(go, active);
            }
        }

        private static void SetObjectActive(GameObject go, bool active)
        {
            if (go == null || go.activeSelf == active)
                return;
            Undo.RecordObject(go, active ? $"Activate {go.name}" : $"Deactivate {go.name}");
            go.SetActive(active);
        }

        private static void ClearChildren(GameObject parent)
        {
            for (int i = parent.transform.childCount - 1; i >= 0; i--)
            {
                Undo.DestroyObjectImmediate(parent.transform.GetChild(i).gameObject);
            }
        }

        private static void PreparePanel(GameObject panel, Color bgColor)
        {
            ClearChildren(panel);

            Image panelImg = panel.GetComponent<Image>();
            if (panelImg != null)
            {
                Undo.RecordObject(panelImg, $"Style {panel.name} Background");
                panelImg.color = bgColor;
            }
        }

        private static TMP_FontAsset LoadFontAsset()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
                Debug.LogWarning($"[RemainingPanelsBuilder] 找不到中文字型 {FontAssetPath}，將改用 TMP 預設字型。");
            }
            return font;
        }

        private static Sprite LoadUISprite()
        {
            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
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
            textRect.offsetMin = new Vector2(12f, 6f);
            textRect.offsetMax = new Vector2(-12f, -6f);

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
