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
    /// 階段 6/7 整合升級工具：
    /// 選單：Tools -> Holdem 3D -> 6. Upgrade Camera, Ceiling Room & Item Props
    /// - 嚴格僅對 Assets/Scenes/SampleScene_3D.unity 執行（絕不修改 SampleScene.unity）。
    /// - 效能硬性規範：零新增即時 Light 組件，所有暗房牆柱與橫樑關閉陰影投射。
    /// 1. 放緩鏡頭俯角至 31°（pos = (0.24, 1.66, -1.80)），同步調整 3 排牌傾角（20° / 20° / 38°）並抬高凸顯 Boss「墨」輪廓。
    /// 2. 補齊暗房四面牆壁、暗柱、天花板橫樑、鐵鏈與微晃吊燈腳本（抬頭環顧絕不露空）。
    /// 3. 掛載並綁定 Table3DCameraController（含所有 17 個阻擋面板與左下淡灰「按住右鍵 / W 抬頭環顧」提示）。
    /// 4. 重建桌前 4 格 13 種獨立幾何造型 TableItemProps3D，預設隱藏空槽並完成與左下 4 顆 2D 道具鈕雙向綁定。
    /// </summary>
    public static class Table3DCinematicAndPropsUpgradeTool
    {
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string RoomMaterialsFolder = "Assets/Materials/Table3D/Room";
        private const string BossMaterialsFolder = "Assets/Materials/Table3D/BossInk";
        private const string PropsMaterialsFolder = "Assets/Materials/Table3D/Props";
        private const float TabletopSurfaceY = 0.784f;

        // 放緩俯角後的新基準鏡頭（27° 俯角，維持 X 偏移 +0.24m 不擋右方蠟燭與公牌，牌桌微下移以完整露出 Boss 兜帽與雙眼）
        private static readonly Vector3 UpgradedCameraPos = new Vector3(0.24f, 1.74f, -1.96f);
        private static readonly Vector3 UpgradedCameraEuler = new Vector3(27f, 0f, 0f);

        // 搭配 31° 俯角重新校準的 9 張牌座標與傾角（Boss & 公牌 20°、玩家手牌 38°）
        private static readonly Vector3[] BossPositions = { new Vector3(-0.15f, 0.832f, 0.48f), new Vector3(0.15f, 0.832f, 0.48f) };
        private static readonly Vector3[] CommunityPositions =
        {
            new Vector3(-0.50f, 0.832f, -0.05f),
            new Vector3(-0.25f, 0.832f, -0.05f),
            new Vector3( 0.00f, 0.832f, -0.05f),
            new Vector3( 0.25f, 0.832f, -0.05f),
            new Vector3( 0.50f, 0.832f, -0.05f)
        };
        private static readonly Vector3[] PlayerPositions = { new Vector3(-0.14f, 0.862f, -0.63f), new Vector3(0.14f, 0.862f, -0.63f) };

        // 抬高並微拉近對面桌沿的 Boss「墨」位置（雙眼 v≈0.864 高於 Boss 牌 0.826、兜帽頂 v≈0.914 緊貼 TopBar 下方）
        private static readonly Vector3 RaisedBossPresencePos = new Vector3(0.00f, 0.64f, 0.86f);

        // 4 格常駐桌前迷你實體道具座標（2×2 方陣）＋ 第 5 格滿包暫擴彈性位（僅在 5/4 溢出時顯示，平時隱藏）：
        // 橫距 0.16m、縱距 0.14m，完整避開 L1/L2 蠟燭、第 1 張玩家手牌與左下 HUD
        private static readonly Vector3[] ItemPropSlotPositions =
        {
            new Vector3(-0.53f, TabletopSurfaceY + 0.001f, -0.59f), // Slot 0（後排左）
            new Vector3(-0.37f, TabletopSurfaceY + 0.001f, -0.59f), // Slot 1（後排右）
            new Vector3(-0.53f, 0.781f,                    -0.73f), // Slot 2（前排左）
            new Vector3(-0.37f, 0.781f,                    -0.73f), // Slot 3（前排右）
            new Vector3(-0.68f, TabletopSurfaceY + 0.001f, -0.50f)  // Slot 4（滿包暫擴第 5 格彈性位）
        };

        private const float PropVisualScale = 1.40f; // 較前版 1.65x 縮為約 0.85x（成品約 0.065m ~ 0.081m），精緻好辨認且絕不與鄰格穿模

        // 由 Table3DMasterSetupTool.RebuildAndSyncSampleScene3D 統一呼叫（不再單獨暴露多餘選單項目）
        public static void UpgradeCameraCeilingRoomAndItemProps(ItemVisualCatalog3D visualCatalog = null)
        {
            // 0. 嚴格確保僅在 SampleScene_3D.unity 執行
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

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Upgrade Camera, Ceiling Room & Item Props");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 準備暗房、Boss 輪廓反差與共用 13 種道具材質（供戰鬥牌桌與大廳 3D 展示台共用）
            RoomMaterials roomMats = CreateOrLoadRoomMaterials();
            ItemProp3DFactory.PropMaterialSet propMats = CreateOrLoadSharedPropMaterials();
            BoostBossSilhouetteContrast();

            // 2. 放緩鏡頭俯角至 31°、重校 3 排牌傾角（20°/20°/38°）與抬高 Boss「墨」站位
            Camera mainCam = RecalibrateCameraCardsAndBoss(layoutRef);

            // 3. 冪等補齊暗房四周牆壁、暗柱、天花板橫樑、鐵鏈與微晃吊燈腳本（零新增 Light）
            BuildEnclosedDarkRoomAndCeiling(layoutRef.transform, roomMats);
            UpgradeSwayingChainedPendantLamp(layoutRef, roomMats);

            // 4. 在 Main Camera 掛載並綁定 Table3DCameraController ＋ 建立左下淡灰環顧提示
            GameObject battlePanel = FindSceneObjectByName(activeScene, "BattlePanel");
            GameObject lookUpHintObj = EnsureLookUpHintText(battlePanel);
            Table3DCameraController camCtrl = SetupAndWireCameraController(activeScene, mainCam, battlePanel, lookUpHintObj);

            // 5. 重建 4 格 13 種獨立幾何造型 TableItemProps3D（有外部模型時優先載入，空槽隱藏）並與左下 4 顆 2D 按鈕雙向綁定
            TableItemProps3D itemProps = Rebuild13ShapeTableItemProps(activeScene, layoutRef, battlePanel, propMats, visualCatalog);

            // 6. 更新 Table3DLayoutRef 與 BattlePresenter3D 參照
            WireFinalReferences(activeScene, layoutRef, camCtrl, itemProps);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = mainCam != null ? mainCam.gameObject : layoutRef.gameObject;

            Debug.Log(
                "[Table3DCinematicAndPropsUpgradeTool] 完成步驟 6：鏡頭重構、暗房天花板微晃吊燈、電影運鏡與 13 造型雙向道具擺件！\n" +
                $"- Main Camera：Pos={UpgradedCameraPos}, Rot={UpgradedCameraEuler}（31° 俯角，Boss/公牌傾角 20°，玩家手牌 38°）。\n" +
                "- Boss「墨」：抬高至 (0.00, 0.64, 0.86) 並強化冷藍灰輪廓反差，頭肩與雙眼完整高於 Boss 牌且不觸頂。\n" +
                "- 暗房與吊燈：已建立四面牆壁、4 根暗柱、天花板與 3 根橫樑、鐵鏈吊燈與 PendantLampSway3D（新增即時燈光 = 0）。\n" +
                "- 電影運鏡：已綁定 Table3DCameraController（滑鼠微視差、按住右鍵/W 抬頭環顧並防誤觸、開牌推鏡／暴擊震鏡／能力抬頭）。\n" +
                "- 4 格桌前道具：已升級為 2×2 整齊方陣（橫距 0.16m、縱距 0.14m，1.40x 精緻比例、金環直徑 0.084m、預設隱藏空槽），並完成與左下 4 顆 2D 按鈕雙向懸停高亮與消耗動畫。\n" +
                "- 請按 Ctrl+S 儲存 SampleScene_3D.unity 後按 Play 驗收！");
        }

        #region Materials

        private struct RoomMaterials
        {
            public Material DarkStoneWall;
            public Material DarkWoodPillar;
            public Material WallTrimSlat;
            public Material CeilingPanel;
            public Material CeilingBeam;
            public Material IronChain;
            public Material LampMetal;
            public Material LampBulb;
            public Material LampInnerGlow;
            public Material VolumetricCone;
        }

        private static RoomMaterials CreateOrLoadRoomMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");
            EnsureFolderExists("Assets/Materials/Table3D", "Room");

            return new RoomMaterials
            {
                // 適度拉高暗房牆面、暗柱、木條與橫樑的深石板灰／暗木灰明度與微弱環境底色，確保抬頭環顧有清楚層次不融成純黑
                DarkStoneWall = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_RoomStoneWall.mat", HexColor("#1B2230"), smoothness: 0.14f, metallic: 0.04f, emission: HexColor("#0C121D") * 0.55f),
                DarkWoodPillar = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_RoomDarkPillar.mat", HexColor("#2A303D"), smoothness: 0.26f, metallic: 0.10f, emission: HexColor("#121722") * 0.50f),
                WallTrimSlat = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_RoomWallSlat.mat", HexColor("#232A36"), smoothness: 0.22f, metallic: 0.08f, emission: HexColor("#0F1520") * 0.45f),
                CeilingPanel = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_RoomCeiling.mat", HexColor("#151B26"), smoothness: 0.08f, metallic: 0.0f, emission: HexColor("#0A0F18") * 0.50f),
                CeilingBeam = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_RoomCeilingBeam.mat", HexColor("#322924"), smoothness: 0.22f, metallic: 0.10f, emission: HexColor("#191411") * 0.55f),
                IronChain = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_IronChain.mat", HexColor("#3F4754"), smoothness: 0.52f, metallic: 0.80f, emission: HexColor("#161C24") * 0.40f),
                LampMetal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Table3D/Mat_LampMetal.mat")
                            ?? CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_LampMetalFallback.mat", HexColor("#222832"), 0.48f, 0.78f),
                // 強化燈泡與燈罩內側冷白 HDR Emission（觸發 Bloom 1.4 門檻產生柔和光暈）
                LampBulb = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_LampBulbBright.mat", HexColor("#F2F8FF"), 0.20f, 0.0f, HexColor("#E2F1FF") * 3.2f),
                LampInnerGlow = CreateOrUpdateLitMat(RoomMaterialsFolder, "Mat_LampShadeInnerGlow.mat", HexColor("#DDEEFF"), 0.15f, 0.0f, HexColor("#C4E2FF") * 2.1f),
                VolumetricCone = CreateOrUpdateVolumetricConeMat(RoomMaterialsFolder, "Mat_LampVolumetricCone.mat")
            };
        }

        internal static ItemProp3DFactory.PropMaterialSet CreateOrLoadSharedPropMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");
            EnsureFolderExists("Assets/Materials/Table3D", "Props");

            return new ItemProp3DFactory.PropMaterialSet
            {
                DeepIndigoCloth = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_InkCloth.mat", HexColor("#2A2848"), 0.08f, 0.0f),
                AntiqueBrass = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_AntiqueBrass.mat", HexColor("#C7983E"), 0.65f, 0.82f),
                IvoryCard = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_IvoryCard.mat", HexColor("#EAE1CC"), 0.14f, 0.0f),
                IceBlueMirror = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_IceBlueMirror.mat", HexColor("#8AC6E8"), 0.92f, 0.85f, HexColor("#4A90B8") * 0.45f),
                SilverSteel = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_SilverSteel.mat", HexColor("#B6C0CC"), 0.72f, 0.84f),
                DarkIron = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_DarkIron.mat", HexColor("#2B303A"), 0.46f, 0.76f),
                Parchment = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_Parchment.mat", HexColor("#D2BE94"), 0.12f, 0.0f),
                CrimsonWax = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_CrimsonWax.mat", HexColor("#A81D26"), 0.36f, 0.06f),
                WoodHandle = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_WoodHandle.mat", HexColor("#4E2F1E"), 0.28f, 0.04f),
                ObsidianFeather = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_ObsidianFeather.mat", HexColor("#1D1B28"), 0.38f, 0.24f, HexColor("#4D2B7A") * 0.42f),
                VioletGoldJoker = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_Prop_VioletGoldJoker.mat", HexColor("#6D36B8"), 0.48f, 0.38f, HexColor("#7D42CC") * 0.65f),
                HoverGoldRing = CreateOrUpdateLitMat(PropsMaterialsFolder, "Mat_PropHoverGoldRing.mat", HexColor("#F5D276"), 0.72f, 0.78f, HexColor("#F5D276") * 1.75f)
            };
        }

        private static void BoostBossSilhouetteContrast()
        {
            string shadowMatPath = $"{BossMaterialsFolder}/Mat_BossShadow.mat";
            Material shadowMat = AssetDatabase.LoadAssetAtPath<Material>(shadowMatPath);
            if (shadowMat != null)
            {
                Undo.RecordObject(shadowMat, "Boost Boss Shadow Cold Slate Contrast");
                // 極低調冷藍灰基礎反差＋微弱冷光邊緣質感，確保與背後暗牆清楚分離不融成純黑
                shadowMat.SetColor("_BaseColor", HexColor("#161D28"));
                shadowMat.SetFloat("_Smoothness", 0.22f);
                shadowMat.SetFloat("_Metallic", 0.08f);
                shadowMat.EnableKeyword("_EMISSION");
                shadowMat.SetColor("_EmissionColor", HexColor("#0E1522") * 0.45f);
                EditorUtility.SetDirty(shadowMat);
            }
        }

        private static Material CreateOrUpdateLitMat(string folder, string fileName, Color color, float smoothness, float metallic, Color? emission = null)
        {
            string path = $"{folder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        #endregion

        #region 1. Camera, Card Tilts & Boss Height Recalibration

        private static Camera RecalibrateCameraCardsAndBoss(Table3DLayoutRef layoutRef)
        {
            Camera mainCam = layoutRef.MainCamera != null ? layoutRef.MainCamera : Camera.main;
            if (mainCam != null)
            {
                Undo.RecordObject(mainCam.transform, "Update Main Camera 31-deg Framing");
                mainCam.transform.position = UpgradedCameraPos;
                mainCam.transform.eulerAngles = UpgradedCameraEuler;
            }

            // 更新 9 個錨點與對應已實例化的 9 張 Card3D（傾角：Boss 20°、公牌 20°、玩家手牌 38°）
            UpdateAnchorAndCards(layoutRef.BossCardAnchors, layoutRef.transform, "BossCard3D", BossPositions, new Vector3(-20f, 0f, 0f));
            UpdateAnchorAndCards(layoutRef.CommunityCardAnchors, layoutRef.transform, "CommunityCard3D", CommunityPositions, new Vector3(-20f, 0f, 0f));
            UpdateAnchorAndCards(layoutRef.PlayerCardAnchors, layoutRef.transform, "PlayerCard3D", PlayerPositions, new Vector3(-38f, 0f, 0f));

            // 依是否已掛載 3D 連帽斗篷 FBX 套用對應精算站位（斗篷版 y=0.46, z=0.96；舊幾何保底版 y=0.64, z=0.86）
            Vector3 calibratedBossPos = (layoutRef.BossInkPresence != null && layoutRef.BossInkPresence.HasCloakModel)
                ? Table3DBossAndFxBuilderTool.BossPresenceWorldPos
                : RaisedBossPresencePos;

            if (layoutRef.BossPresenceAnchor != null)
            {
                Undo.RecordObject(layoutRef.BossPresenceAnchor, "Align BossPresenceAnchor");
                layoutRef.BossPresenceAnchor.position = calibratedBossPos;
            }

            if (layoutRef.BossInkPresence != null)
            {
                Undo.RecordObject(layoutRef.BossInkPresence.transform, "Align BossInkPresence3D");
                layoutRef.BossInkPresence.transform.position = calibratedBossPos;
            }

            return mainCam;
        }

        private static void UpdateAnchorAndCards(
            Transform[] anchors,
            Transform tableRoot,
            string cardPrefix,
            Vector3[] targetPositions,
            Vector3 targetEuler)
        {
            Transform cardsContainer = tableRoot.Find("Cards3D_Container");
            int count = Mathf.Min(anchors != null ? anchors.Length : 0, targetPositions.Length);

            for (int i = 0; i < count; i++)
            {
                if (anchors[i] != null)
                {
                    Undo.RecordObject(anchors[i], $"Update {cardPrefix} Anchor {i}");
                    anchors[i].localPosition = targetPositions[i];
                    anchors[i].localEulerAngles = targetEuler;
                }

                if (cardsContainer != null)
                {
                    Transform cardTrans = cardsContainer.Find($"{cardPrefix}_{i}");
                    if (cardTrans != null && anchors[i] != null)
                    {
                        Undo.RecordObject(cardTrans, $"Sync {cardPrefix}_{i} Pose");
                        cardTrans.position = anchors[i].position;
                        cardTrans.rotation = anchors[i].rotation;
                    }
                }
            }
        }

        #endregion

        #region 2. Enclosed Dark Room, Ceiling Beams & Swaying Chained Pendant Lamp

        private static void BuildEnclosedDarkRoomAndCeiling(Transform tableRoot, RoomMaterials mats)
        {
            DestroyChildIfExists(tableRoot, "RoomBackdrop");

            GameObject room = CreateChild("RoomBackdrop", tableRoot);
            Undo.RegisterCreatedObjectUndo(room, "Build Enclosed Dark Room & Ceiling");

            // 1. 地板（關閉陰影投射以省效能）
            CreateRoomPrimitive("Room_Floor", PrimitiveType.Cube, room.transform,
                new Vector3(0f, -0.05f, 0.0f), new Vector3(10f, 0.10f, 10f), mats.CeilingPanel);

            // 2. 四面牆壁（對面主牆、左右側牆、玩家後方幕牆——抬頭與大幅環顧完全不露空）
            CreateRoomPrimitive("Room_BackWall", PrimitiveType.Cube, room.transform,
                new Vector3(0f, 1.60f, 2.85f), new Vector3(9.0f, 3.60f, 0.16f), mats.DarkStoneWall);

            CreateRoomPrimitive("Room_FrontWall", PrimitiveType.Cube, room.transform,
                new Vector3(0f, 1.60f, -3.60f), new Vector3(9.0f, 3.60f, 0.16f), mats.DarkStoneWall);

            CreateRoomPrimitive("Room_LeftWall", PrimitiveType.Cube, room.transform,
                new Vector3(-3.80f, 1.60f, -0.2f), new Vector3(0.16f, 3.60f, 7.6f), mats.DarkStoneWall);

            CreateRoomPrimitive("Room_RightWall", PrimitiveType.Cube, room.transform,
                new Vector3(3.80f, 1.60f, -0.2f), new Vector3(0.16f, 3.60f, 7.6f), mats.DarkStoneWall);

            // 3. 四根角落與左右斜後方暗柱（拉出暗房縱深層次）
            Vector3[] pillarCoords =
            {
                new Vector3(-2.10f, 1.55f,  2.66f),
                new Vector3( 2.10f, 1.55f,  2.66f),
                new Vector3(-3.55f, 1.55f,  0.90f),
                new Vector3( 3.55f, 1.55f,  0.90f),
                new Vector3(-3.55f, 1.55f, -1.20f),
                new Vector3( 3.55f, 1.55f, -1.20f)
            };
            for (int i = 0; i < pillarCoords.Length; i++)
            {
                CreateRoomPrimitive($"Room_Pillar_{i + 1}", PrimitiveType.Cube, room.transform,
                    pillarCoords[i], new Vector3(0.32f, 3.20f, 0.32f), mats.DarkWoodPillar);
            }

            // 背後橫向腰板與頂部線板（強化暗房立體透視）
            CreateRoomPrimitive("Room_BackWainscot", PrimitiveType.Cube, room.transform,
                new Vector3(0f, 0.96f, 2.74f), new Vector3(7.6f, 0.16f, 0.08f), mats.DarkWoodPillar);
            CreateRoomPrimitive("Room_BackCornice", PrimitiveType.Cube, room.transform,
                new Vector3(0f, 2.86f, 2.74f), new Vector3(7.6f, 0.14f, 0.12f), mats.CeilingBeam);

            // 背景牆深淺交錯直立木板／石柱線條（讓抬頭環顧能清楚辨識空間輪廓）
            float[] backSlatXs = { -3.00f, -2.55f, -1.55f, -0.95f, -0.35f, 0.35f, 0.95f, 1.55f, 2.55f, 3.00f };
            for (int i = 0; i < backSlatXs.Length; i++)
            {
                CreateRoomPrimitive($"Room_BackWallSlat_{i + 1}", PrimitiveType.Cube, room.transform,
                    new Vector3(backSlatXs[i], 1.92f, 2.75f), new Vector3(0.14f, 1.84f, 0.05f), mats.WallTrimSlat);
            }

            // 左右側牆頂部線板與裝飾壁柱
            CreateRoomPrimitive("Room_LeftCornice", PrimitiveType.Cube, room.transform,
                new Vector3(-3.68f, 2.86f, -0.2f), new Vector3(0.14f, 0.14f, 7.2f), mats.CeilingBeam);
            CreateRoomPrimitive("Room_RightCornice", PrimitiveType.Cube, room.transform,
                new Vector3(3.68f, 2.86f, -0.2f), new Vector3(0.14f, 0.14f, 7.2f), mats.CeilingBeam);

            // 4. 天花板（y = 2.94m）與 3 根深木橫樑（y = 2.84m，確保抬頭 Pitch -14° 時橫樑與吊燈穩穩入鏡）
            CreateRoomPrimitive("Room_Ceiling", PrimitiveType.Cube, room.transform,
                new Vector3(0f, 2.96f, -0.2f), new Vector3(8.6f, 0.12f, 7.4f), mats.CeilingPanel);

            float[] beamZs = { 1.45f, 0.05f, -1.35f };
            for (int i = 0; i < beamZs.Length; i++)
            {
                CreateRoomPrimitive($"Room_CeilingBeam_{i + 1}", PrimitiveType.Cube, room.transform,
                    new Vector3(0f, 2.84f, beamZs[i]), new Vector3(7.8f, 0.18f, 0.22f), mats.CeilingBeam);
            }
        }

        private static void UpgradeSwayingChainedPendantLamp(Table3DLayoutRef layoutRef, RoomMaterials mats)
        {
            Transform lightingRig = layoutRef.transform.Find("Lighting_Rig");
            if (lightingRig == null)
            {
                GameObject rigObj = CreateChild("Lighting_Rig", layoutRef.transform);
                Undo.RegisterCreatedObjectUndo(rigObj, "Create Lighting_Rig");
                lightingRig = rigObj.transform;
            }

            // 保留既有的 Overhead_SpotLight（零新增 Light）
            Light existingSpot = layoutRef.OverheadSpotLight;
            if (existingSpot != null)
            {
                Undo.SetTransformParent(existingSpot.transform, lightingRig, "Temporarily Detach Overhead_SpotLight");
            }

            DestroyChildIfExists(lightingRig, "PendantLamp");
            DestroyChildIfExists(lightingRig, "PendantLamp_SwayPivot");

            // 樞紐置於中央天花板橫樑（y = 2.80m, z = 0.05m），讓吊鏈、燈罩、發光內壁、假體積光錐與主 Spot Light 同步微擺 ±1.2°
            GameObject swayPivot = CreateChild("PendantLamp_SwayPivot", lightingRig);
            swayPivot.transform.localPosition = new Vector3(0f, 2.80f, 0.05f);
            Undo.RegisterCreatedObjectUndo(swayPivot, "Create PendantLamp_SwayPivot");
            swayPivot.AddComponent<PendantLampSway3D>();

            // 天花板鐵掛座
            CreateRoomPrimitive("Ceiling_MountPlate", PrimitiveType.Cylinder, swayPivot.transform,
                new Vector3(0f, -0.02f, 0f), new Vector3(0.16f, 0.022f, 0.16f), mats.IronChain);

            // 分段鐵吊鏈（6 節交錯鏈環＋中心細鐵桿，從 y=2.80 垂降至燈罩 y=2.30）
            CreateRoomPrimitive("Chain_CoreRod", PrimitiveType.Cylinder, swayPivot.transform,
                new Vector3(0f, -0.24f, 0f), new Vector3(0.016f, 0.24f, 0.016f), mats.IronChain);

            for (int i = 0; i < 6; i++)
            {
                GameObject link = CreateRoomPrimitive($"Chain_Link_{i}", PrimitiveType.Cube, swayPivot.transform,
                    new Vector3(0f, -0.06f - i * 0.07f, 0f), new Vector3(0.042f, 0.058f, 0.016f), mats.IronChain);
                link.transform.localEulerAngles = new Vector3(0f, (i % 2 == 0) ? 0f : 90f, 0f);
            }

            // 工業風深金屬燈罩、燈罩內側發光反光盤與強發光冷白燈泡（燈罩 y = 2.30m，燈泡 y = 2.26m）
            CreateRoomPrimitive("Lamp_ShadeNeck", PrimitiveType.Cylinder, swayPivot.transform,
                new Vector3(0f, -0.45f, 0f), new Vector3(0.15f, 0.055f, 0.15f), mats.LampMetal);
            CreateRoomPrimitive("Lamp_ShadeRim", PrimitiveType.Cylinder, swayPivot.transform,
                new Vector3(0f, -0.50f, 0f), new Vector3(0.48f, 0.028f, 0.48f), mats.LampMetal);
            CreateRoomPrimitive("Lamp_ShadeInnerGlow", PrimitiveType.Cylinder, swayPivot.transform,
                new Vector3(0f, -0.515f, 0f), new Vector3(0.42f, 0.008f, 0.42f), mats.LampInnerGlow);
            CreateRoomPrimitive("Lamp_Bulb", PrimitiveType.Sphere, swayPivot.transform,
                new Vector3(0f, -0.54f, 0f), new Vector3(0.105f, 0.105f, 0.105f), mats.LampBulb);

            // 假體積光錐（Volumetric Light Cone：URP/Unlit 半透明冷白光束，無陰影、無碰撞體、隨吊燈搖擺）
            Mesh coneMesh = CreateOrLoadVolumetricConeMesh(RoomMaterialsFolder, "Mesh_LampVolumetricCone.asset");
            GameObject coneObj = CreateChild("Lamp_VolumetricCone", swayPivot.transform);
            coneObj.transform.localPosition = new Vector3(0f, -0.515f, 0f);
            MeshFilter mf = coneObj.AddComponent<MeshFilter>();
            mf.sharedMesh = coneMesh;
            MeshRenderer mr = coneObj.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mats.VolumetricCone;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;

            // 將既有主 Spot Light 掛進微晃樞紐，使桌面光圈隨吊燈自然微幅呼吸
            if (existingSpot != null)
            {
                Undo.SetTransformParent(existingSpot.transform, swayPivot.transform, "Attach SpotLight to SwayPivot");
                Undo.RecordObject(existingSpot.transform, "Align SpotLight under Pendant");
                existingSpot.transform.localPosition = new Vector3(0f, -0.60f, 0f);
                existingSpot.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            }
        }

        #endregion

        #region 3. Table3DCameraController & Look-Up Hint

        private static GameObject EnsureLookUpHintText(GameObject battlePanel)
        {
            if (battlePanel == null) return null;

            Transform existing = battlePanel.transform.Find("LookUpHint_Text");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath) ?? TMP_Settings.defaultFontAsset;

            GameObject go = new GameObject("LookUpHint_Text", typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(battlePanel.transform, false);
            Undo.RegisterCreatedObjectUndo(go, "Create LookUpHint_Text");

            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            // 緊貼左下角 ItemHud_GlassBg（高 134 + 底距 18 = 152）正上方，不擋任何按鈕與蠟燭
            rt.anchoredPosition = new Vector2(26f, 156f);
            rt.sizeDelta = new Vector2(360f, 26f);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = "按住右鍵 / W 抬頭環顧";
            if (font != null) tmp.font = font;
            tmp.fontSize = 16f;
            tmp.color = new Color(0.84f, 0.86f, 0.90f, 0.56f);
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.fontStyle = FontStyles.Normal;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            return go;
        }

        private static Table3DCameraController SetupAndWireCameraController(
            Scene scene,
            Camera mainCam,
            GameObject battlePanel,
            GameObject lookUpHintObj)
        {
            if (mainCam == null) return null;

            Table3DCameraController camCtrl = mainCam.GetComponent<Table3DCameraController>();
            if (camCtrl == null)
            {
                camCtrl = Undo.AddComponent<Table3DCameraController>(mainCam.gameObject);
            }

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
                "BossSubtitleBar",
                "VolumePopup_Panel"
            };

            List<GameObject> blockingList = new List<GameObject>(blockingNames.Length);
            for (int i = 0; i < blockingNames.Length; i++)
            {
                GameObject obj = FindSceneObjectByName(scene, blockingNames[i]);
                if (obj != null) blockingList.Add(obj);
            }

            // 綁定抬頭環顧時自動淡化的戰鬥周邊 HUD CanvasGroup（左上 Boss、左下道具、右下賭注操作、右側情報欄；保留 TopBar_HUD）
            string[] fadeHudNames = { "BossHud_GlassBg", "ItemHud_GlassBg", "ActionHud_GlassBg", "BattleInspectorPanel" };
            List<CanvasGroup> fadeGroups = new List<CanvasGroup>(fadeHudNames.Length);
            for (int i = 0; i < fadeHudNames.Length; i++)
            {
                GameObject hudObj = FindSceneObjectByName(scene, fadeHudNames[i]);
                if (hudObj == null) continue;
                CanvasGroup cg = hudObj.GetComponent<CanvasGroup>();
                if (cg == null) cg = Undo.AddComponent<CanvasGroup>(hudObj);
                cg.alpha = 1f;
                cg.blocksRaycasts = true;
                EditorUtility.SetDirty(cg);
                fadeGroups.Add(cg);
            }

            GameObject startMenuObj = FindSceneObjectByName(scene, "StartMenuPanel");
            SerializedObject so = new SerializedObject(camCtrl);
            SetObjRef(so, "startMenuPanel", startMenuObj);
            SetObjRef(so, "battlePanel", battlePanel);
            SetObjectArray(so, "blockingOverlayPanels", blockingList.ToArray());
            SetObjRef(so, "lookUpHintObject", lookUpHintObj);
            SetVector3(so, "baseWorldPosition", UpgradedCameraPos);
            SetVector3(so, "baseWorldEuler", UpgradedCameraEuler);
            SetFloat(so, "baseFov", mainCam.fieldOfView);
            SetFloat(so, "idleYawMax", 1.5f);
            SetFloat(so, "idlePitchMax", 0.8f);
            SetFloat(so, "idlePosShiftMax", 0.015f);
            SetFloat(so, "showdownFovOffset", -3.5f);
            SetFloat(so, "lookUpPitchOffset", -41f);
            SetFloat(so, "lookUpPitchFineMax", 6.0f);
            SetObjectArray(so, "lookUpFadeHudGroups", fadeGroups.ToArray());
            SetFloat(so, "lookUpHudMinAlpha", 0.12f);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(camCtrl);
            return camCtrl;
        }

        #endregion

        #region 4. 13-Shape TableItemProps3D & Bidirectional 2D ItemBar Binding

        private static TableItemProps3D Rebuild13ShapeTableItemProps(
            Scene scene,
            Table3DLayoutRef layoutRef,
            GameObject battlePanel,
            in ItemProp3DFactory.PropMaterialSet mats,
            ItemVisualCatalog3D visualCatalog)
        {
            DestroyChildIfExists(layoutRef.transform, "TableItemProps3D");

            GameObject root = CreateChild("TableItemProps3D", layoutRef.transform);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            Undo.RegisterCreatedObjectUndo(root, "Rebuild 13-Shape TableItemProps3D");
            TableItemProps3D propsController = root.AddComponent<TableItemProps3D>();

            TableItemPropSlot3D[] slots = new TableItemPropSlot3D[ItemPropSlotPositions.Length];
            for (int i = 0; i < ItemPropSlotPositions.Length; i++)
            {
                slots[i] = Build13ShapePropSlot(i, root.transform, ItemPropSlotPositions[i], mats, visualCatalog);
                // 預設隱藏空槽，進入戰鬥時由 TableItemProps3D.SyncInventory 嚴格依實際持有背包顯示對應造型
                slots[i].gameObject.SetActive(false);
            }

            // 抓取左下角 4 顆 2D 道具按鈕並確認掛有 UIHoverInspectable 轉發
            Button[] linkedButtons = new Button[4];
            GameManager gm = FindComponentInScene<GameManager>(scene);
            Transform itemBar = battlePanel != null ? FindChildRecursive(battlePanel.transform, "ItemBar") : null;
            if (itemBar != null)
            {
                int btnIdx = 0;
                for (int i = 0; i < itemBar.childCount && btnIdx < 4; i++)
                {
                    Transform child = itemBar.GetChild(i);
                    Button btn = child.GetComponent<Button>();
                    if (btn == null) continue;

                    linkedButtons[btnIdx] = btn;
                    UIHoverInspectable hoverComp = child.GetComponent<UIHoverInspectable>();
                    if (hoverComp == null) hoverComp = Undo.AddComponent<UIHoverInspectable>(child.gameObject);
                    hoverComp.Configure(gm, InspectTargetKind.InventorySlot, btnIdx);
                    EditorUtility.SetDirty(hoverComp);
                    btnIdx++;
                }
            }

            SerializedObject so = new SerializedObject(propsController);
            SetObjectArray(so, "propSlots", slots);
            SetObjectArray(so, "linked2DItemButtons", linkedButtons);
            SetObjRef(so, "visualCatalog", visualCatalog);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(propsController);
            return propsController;
        }

        private static TableItemPropSlot3D Build13ShapePropSlot(
            int slotIdx,
            Transform parent,
            Vector3 localPos,
            in ItemProp3DFactory.PropMaterialSet mats,
            ItemVisualCatalog3D visualCatalog)
        {
            GameObject slotObj = CreateChild($"TableItemPropSlot_{slotIdx}", parent);
            slotObj.transform.localPosition = localPos;
            slotObj.transform.localRotation = Quaternion.identity;
            slotObj.transform.localScale = Vector3.one;
            TableItemPropSlot3D slotComp = slotObj.AddComponent<TableItemPropSlot3D>();

            BoxCollider col = slotObj.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.036f, 0f);
            col.size = new Vector3(0.086f, 0.078f, 0.086f);

            // 底座金色高亮環（直徑 0.084m，較 0.14m 最小槽位間距留出 0.056m 淨空，鄰格金環絕不打架）
            GameObject hoverRing = CreateNoColliderPrimitive("HoverRing", PrimitiveType.Cylinder, slotObj.transform,
                new Vector3(0f, 0.0025f, 0f), new Vector3(0.084f, 0.0022f, 0.084f), mats.HoverGoldRing, false);
            hoverRing.SetActive(false);

            GameObject visualPivot = CreateChild("VisualPivot", slotObj.transform);

            // 極薄暗銅底座托盤（0.066m / 0.072m，較前版同步縮放約 0.85x），讓深色道具在毛氈與木緣上皆清楚顯露輪廓
            CreateNoColliderPrimitive("PropCoaster", PrimitiveType.Cylinder, visualPivot.transform,
                new Vector3(0f, 0.0026f, 0f), new Vector3(0.066f, 0.0022f, 0.066f), mats.DarkIron, false);
            CreateNoColliderPrimitive("PropCoasterRim", PrimitiveType.Cylinder, visualPivot.transform,
                new Vector3(0f, 0.0016f, 0f), new Vector3(0.072f, 0.0016f, 0.072f), mats.AntiqueBrass, false);

            // 獨立縮放容器（1.40x，約 0.065m ~ 0.081m 精緻實體擺件）
            GameObject shapesScaleRoot = CreateChild("ShapesScaleRoot", visualPivot.transform);
            shapesScaleRoot.transform.localPosition = new Vector3(0f, 0.0045f, 0f);
            shapesScaleRoot.transform.localScale = Vector3.one * PropVisualScale;

            GameObject upgradedGlow = CreateNoColliderPrimitive("UpgradedAccent", PrimitiveType.Sphere, visualPivot.transform,
                new Vector3(0.030f, 0.016f, -0.028f), new Vector3(0.014f, 0.014f, 0.014f), mats.HoverGoldRing, false);
            upgradedGlow.SetActive(false);

            // 統一透過共用工廠 ItemProp3DFactory 生成 13 種獨立幾何造型（與大廳 3D 圖鑑展示台 100% 一致）
            ItemType[] shapeOrder =
            {
                ItemType.InkCloth,
                ItemType.DealersBell,
                ItemType.SleeveCard,
                ItemType.UnderTableMirror,
                ItemType.CardShifterClip,
                ItemType.RubbingPaper,
                ItemType.Scissors,
                ItemType.WaxSeal,
                ItemType.BloodChalk,
                ItemType.LoadedDie,
                ItemType.PhantomHand,
                ItemType.SoulPactChip,
                ItemType.JokerWildcard
            };

            GameObject[] shapes = new GameObject[TableItemPropSlot3D.ShapeCount];
            for (int i = 0; i < shapeOrder.Length; i++)
            {
                ItemProp3DFactory.BuildResult built = ItemProp3DFactory.BuildPropGeometry(
                    shapeOrder[i],
                    shapesScaleRoot.transform,
                    mats,
                    castShadows: true,
                    customRootName: $"Shape_{i:00}_{shapeOrder[i]}",
                    visualCatalog: visualCatalog,
                    customModelTargetExtent: 0.055f);
                shapes[i] = built.Root;
                shapes[i].SetActive(false);
            }

            SerializedObject so = new SerializedObject(slotComp);
            SetInt(so, "slotIndex", slotIdx);
            SetObjRef(so, "visualPivot", visualPivot.transform);
            SetObjRef(so, "propCollider", col);
            SetObjRef(so, "hoverRingVisual", hoverRing);
            SetObjRef(so, "upgradedGlowVisual", upgradedGlow);
            SetObjectArray(so, "shapeMeshes", shapes);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(slotComp);
            return slotComp;
        }

        #endregion

        #region 5. Final Wiring

        private static void WireFinalReferences(
            Scene scene,
            Table3DLayoutRef layoutRef,
            Table3DCameraController camCtrl,
            TableItemProps3D itemProps)
        {
            SerializedObject layoutSo = new SerializedObject(layoutRef);
            SetObjRef(layoutSo, "cameraController", camCtrl);
            SetObjRef(layoutSo, "tableItemProps", itemProps);
            layoutSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(layoutRef);

            BattlePresenter3D presenter3D = FindComponentInScene<BattlePresenter3D>(scene);
            if (presenter3D != null)
            {
                SerializedObject pSo = new SerializedObject(presenter3D);
                SetObjRef(pSo, "cameraController", camCtrl);
                SetObjRef(pSo, "tableItemProps", itemProps);
                pSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(presenter3D);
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

        private static GameObject CreateChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreateRoomPrimitive(string name, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            return CreateNoColliderPrimitive(name, type, parent, localPos, localScale, mat, castShadows: false);
        }

        private static GameObject CreateNoColliderPrimitive(
            string name,
            PrimitiveType type,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.DestroyImmediate(go.GetComponent<Collider>());

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (material != null) mr.sharedMaterial = material;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
            return go;
        }

        private static void DestroyChildIfExists(Transform parent, string childName)
        {
            Transform existing;
            while ((existing = parent.Find(childName)) != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }
        }

        private static void EnsureFolderExists(string parentFolder, string newFolderName)
        {
            string combined = $"{parentFolder}/{newFolderName}";
            if (!AssetDatabase.IsValidFolder(combined))
            {
                AssetDatabase.CreateFolder(parentFolder, newFolderName);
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

        private static void SetObjRef(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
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

        private static void SetInt(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetFloat(SerializedObject so, string propName, float value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.floatValue = value;
        }

        private static void SetVector3(SerializedObject so, string propName, Vector3 value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.vector3Value = value;
        }

        /// <summary>
        /// 建立 URP/Unlit 半透明假體積光錐材質（冷白微光 alpha ≈ 0.065，無深度寫入、零即時燈光）。
        /// </summary>
        private static Material CreateOrUpdateVolumetricConeMat(string folder, string fileName)
        {
            string path = $"{folder}/{fileName}";
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Transparent");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            Color coneColor = new Color(0.84f, 0.92f, 1.0f, 0.07f);
            mat.SetColor("_BaseColor", coneColor);
            mat.SetColor("_Color", coneColor);
            Texture2D fadeTex = CreateOrLoadVerticalFadeTexture(folder, "Tex_VolumetricConeGrad.asset");
            if (fadeTex != null)
            {
                mat.SetTexture("_BaseMap", fadeTex);
                mat.SetTexture("_MainTex", fadeTex);
            }
            // 設定 URP Unlit 為 Transparent Alpha Blend（關閉 ZWrite、雙面繪製）
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetFloat("_Cull", (float)CullMode.Off);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>
        /// 建立並存檔 4×64 垂直羽化漸層貼圖（上方燈罩處柔亮，往下二次方衰減至完全透明，消除光錐底緣硬邊）。
        /// </summary>
        private static Texture2D CreateOrLoadVerticalFadeTexture(string folder, string fileName)
        {
            string path = $"{folder}/{fileName}";
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool isNew = tex == null;
            if (isNew)
            {
                tex = new Texture2D(4, 64, TextureFormat.RGBA32, false)
                {
                    name = "Tex_VolumetricConeGrad",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }

            Color[] pixels = new Color[4 * 64];
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f; // 0 = 底部，1 = 頂部燈罩緣
                // 頂部 92% 處微柔化、底部平滑二次方淡出至 0
                float topFade = Mathf.Clamp01((1f - v) / 0.08f);
                float alpha = v * v * Mathf.Lerp(0.75f, 1f, topFade);
                Color c = new Color(1f, 1f, 1f, alpha);
                for (int x = 0; x < 4; x++)
                {
                    pixels[y * 4 + x] = c;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, false);

            if (isNew)
            {
                AssetDatabase.CreateAsset(tex, path);
            }
            EditorUtility.SetDirty(tex);
            return tex;
        }

        /// <summary>
        /// 生成並存檔吊燈下方開口截圓錐 Mesh（頂半徑 0.21m 貼合燈罩，底半徑 0.96m，向下延伸 1.28m）。
        /// </summary>
        private static Mesh CreateOrLoadVolumetricConeMesh(string folder, string fileName)
        {
            string path = $"{folder}/{fileName}";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh { name = "LampVolumetricCone" };
            }
            else
            {
                mesh.Clear();
            }

            const int segments = 24;
            const float topRadius = 0.21f;
            const float bottomRadius = 0.96f;
            const float height = 1.28f;

            Vector3[] verts = new Vector3[(segments + 1) * 2];
            Vector2[] uvs = new Vector2[verts.Length];
            Color[] colors = new Color[verts.Length];
            int[] tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float frac = (float)i / segments;
                float angle = frac * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                int topIdx = i * 2;
                int botIdx = topIdx + 1;

                verts[topIdx] = new Vector3(cos * topRadius, 0f, sin * topRadius);
                verts[botIdx] = new Vector3(cos * bottomRadius, -height, sin * bottomRadius);

                uvs[topIdx] = new Vector2(frac, 1f);
                uvs[botIdx] = new Vector2(frac, 0f);

                colors[topIdx] = new Color(1f, 1f, 1f, 1f);
                colors[botIdx] = new Color(1f, 1f, 1f, 0f);

                if (i < segments)
                {
                    int t = i * 6;
                    tris[t + 0] = topIdx;
                    tris[t + 1] = botIdx;
                    tris[t + 2] = topIdx + 2;

                    tris[t + 3] = topIdx + 2;
                    tris[t + 4] = botIdx;
                    tris[t + 5] = botIdx + 2;
                }
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.colors = colors;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        #endregion
    }
}
#endif
