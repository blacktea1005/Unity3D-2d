#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 階段 6（步驟 20-A）3D 白盒暗黑賭桌建置工具：
    /// 1. 絕不修改原 2D 場景 SampleScene.unity；自動複製並開啟獨立場景 Assets/Scenes/SampleScene_3D.unity。
    /// 2. 驗證 UniversalRP.asset Index 1 為 Holdem3D_Renderer，並為 Main Camera 套用透視第一人稱視角。
    /// 3. 在 Table3D_Root 下可重複建立暗黑胡桃木／毛氈賭桌、冷白吊燈三點防全黑照明、輕量後製 Volume 與 9 牌位／蠟燭／Boss 錨點。
    /// 4. 自動綁定 Table3DLayoutRef 所有參照，零 GameObject.Find。
    /// </summary>
    public static class Table3DWhiteboxBuilder
    {
        private const string Source2DScenePath = "Assets/Scenes/SampleScene.unity";
        private const string Target3DScenePath = "Assets/Scenes/SampleScene_3D.unity";
        private const string UrpAssetPath = "Assets/Settings/UniversalRP.asset";
        private const string Renderer3DAssetPath = "Assets/Settings/Holdem3D_Renderer.asset";
        private const string VolumeProfilePath = "Assets/Settings/Holdem3D_VolumeProfile.asset";
        private const string MaterialsFolder = "Assets/Materials/Table3D";

        private const int Holdem3DRendererIndex = 1;

        // 賭桌尺寸常數（桌面高度 y = 0.78m，預留寬裕空間容納三排 0.21m × 0.30m 實體牌與呼吸間距）
        private const float TableTopY = 0.78f;
        private const float TableFrameWidth = 2.36f;
        private const float TableFrameDepth = 1.56f;
        private const float TableFrameThickness = 0.08f;
        private const float FeltWidth = 2.12f;
        private const float FeltDepth = 1.32f;
        private const float FeltThickness = 0.012f;

        // 第一人稱坐桌鏡頭（1920x1080, FOV 40° 精算：避開上緣 11% TopBar、右側 22% BattleInspectorPanel 與下緣 18% 操作列）
        private static readonly Vector3 CameraPosition = new Vector3(0.24f, 1.84f, -1.68f);
        private static readonly Vector3 CameraEuler = new Vector3(37f, 0f, 0f);

        // 9 張牌錨點世界座標（三排拉開呼吸感，完全落於左中無遮擋安全區）
        private static readonly Vector3[] BossCardPositions =
        {
            new Vector3(-0.15f, 0.825f, 0.46f),
            new Vector3( 0.15f, 0.825f, 0.46f)
        };

        private static readonly Vector3[] CommunityCardPositions =
        {
            new Vector3(-0.50f, 0.825f, -0.04f),
            new Vector3(-0.25f, 0.825f, -0.04f),
            new Vector3( 0.00f, 0.825f, -0.04f),
            new Vector3( 0.25f, 0.825f, -0.04f),
            new Vector3( 0.50f, 0.825f, -0.04f)
        };

        private static readonly Vector3[] PlayerCardPositions =
        {
            new Vector3(-0.14f, 0.862f, -0.58f),
            new Vector3( 0.14f, 0.862f, -0.58f)
        };

        // 佔位卡板尺寸（與正式 Card3D 實體尺寸 0.21m × 0.006m × 0.30m 一致；玩家手牌略縮 0.85x）
        private static readonly Vector3 CardPlaceholderScale = new Vector3(0.21f, 0.006f, 0.30f);
        private const float PlayerCardScaleFactor = 0.85f;

        // 由 Table3DMasterSetupTool.RebuildAndSyncSampleScene3D 統一呼叫（精簡選單，不重複暴露）
        public static void SetupSampleScene3DAndWhitebox()
        {
            // 0. 檢查 URP 雙 Renderer 設定（不重複新建 Renderer 資產）
            if (!VerifyUrpDualRendererSetup())
            {
                return;
            }

            // 1. 若 SampleScene_3D.unity 尚未存在，從 SampleScene.unity 複製（絕不修改 SampleScene.unity）
            if (!Ensure3DSceneAssetExists())
            {
                return;
            }

            // 2. 開啟 SampleScene_3D.unity（若目前正開著已修改的其他場景，先詢問使用者避免遺失）
            Scene activeScene = SceneManager.GetActiveScene();
            if (activeScene.path != Target3DScenePath)
            {
                if (activeScene.isDirty)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        return;
                    }
                }
                activeScene = EditorSceneManager.OpenScene(Target3DScenePath, OpenSceneMode.Single);
            }

            if (activeScene.path != Target3DScenePath)
            {
                Debug.LogError($"[Table3DWhiteboxBuilder] 無法開啟目標場景：{Target3DScenePath}");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Setup SampleScene_3D & Whitebox");
            int undoGroup = Undo.GetCurrentGroup();

            // 3. 停用 2D Global Light 避免干擾 3D 光照
            DisableScene2DGlobalLights(activeScene);

            // 4. 設定 Main Camera 為第一人稱坐桌透視鏡頭並套用 Renderer Index 1 (Holdem3D_Renderer)
            Camera mainCam = ConfigureMainCameraFor3D(activeScene);

            // 5. 確保所有白盒 URP Lit 材質實體存檔於 Assets/Materials/Table3D/
            TableMaterials mats = CreateOrLoadWhiteboxMaterials();

            // 6. 清除舊 Table3D_Root（支援重複執行）並重建完整白盒賭桌、三點防全黑燈光、Volume 與錨點
            DestroyExistingRootByName(activeScene, "Table3D_Root");

            GameObject tableRoot = new GameObject("Table3D_Root");
            tableRoot.transform.position = Vector3.zero;
            tableRoot.transform.rotation = Quaternion.identity;
            Undo.RegisterCreatedObjectUndo(tableRoot, "Create Table3D_Root");

            BuildEnvironmentAndTable(tableRoot.transform, mats);
            BuildLightingAndPendant(tableRoot.transform, mats, out Light spotLight, out Light warmFillLight);
            ConfigureProjectorFriendlyAmbient();
            Volume volume = BuildOrUpdatePostProcessVolume(tableRoot.transform);
            BuildAnchorsAndPlaceholders(
                tableRoot.transform,
                mats,
                out Transform[] bossAnchors,
                out Transform[] communityAnchors,
                out Transform[] playerAnchors,
                out Transform deckAnchor,
                out Transform[] candleAnchors,
                out Transform bossPresenceAnchor);

            // 7. 掛載並自動綁定 Table3DLayoutRef（零 GameObject.Find）
            Table3DLayoutRef layoutRef = Undo.AddComponent<Table3DLayoutRef>(tableRoot);
            WireTable3DLayoutRef(
                layoutRef,
                mainCam,
                volume,
                bossAnchors,
                communityAnchors,
                playerAnchors,
                deckAnchor,
                candleAnchors,
                bossPresenceAnchor,
                spotLight,
                warmFillLight);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(activeScene);
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = tableRoot;

            Debug.Log(
                "[Table3DWhiteboxBuilder] 完成 SampleScene_3D 3D 白盒賭桌建置！\n" +
                $"- 場景：{Target3DScenePath}（原 SampleScene.unity 未改動）\n" +
                $"- Main Camera：Pos={CameraPosition}, Rot={CameraEuler}, FOV=40, RendererIndex={Holdem3DRendererIndex} (Holdem3D_Renderer)\n" +
                "- 已建立 Table3D_Root、URP Lit 材質（Assets/Materials/Table3D/）、冷白吊燈三點防全黑照明、Holdem3D_VolumeProfile 與 9 牌位／10 蠟燭／Boss 錨點。\n" +
                "- 請按 Ctrl+S 儲存 SampleScene_3D.unity；可使用 Tools -> Holdem 3D -> 2. Toggle 2D Canvas Preview (Edit Mode) 檢視純 3D 構圖。");
        }

        // 輔助預覽方法（避免在 Tools -> Holdem 3D 暴露過多項目）
        public static void Toggle2DCanvasPreviewInEditMode()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[Table3DWhiteboxBuilder] 此預覽切換工具僅供 Edit Mode 檢視 3D 構圖使用。");
                return;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            List<Canvas> rootCanvases = new List<Canvas>();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Canvas[] canvases = roots[i].GetComponentsInChildren<Canvas>(true);
                for (int j = 0; j < canvases.Length; j++)
                {
                    if (canvases[j].isRootCanvas)
                    {
                        rootCanvases.Add(canvases[j]);
                    }
                }
            }

            if (rootCanvases.Count == 0)
            {
                Debug.LogWarning("[Table3DWhiteboxBuilder] 目前場景中找不到根 Canvas。");
                return;
            }

            bool anyActive = false;
            for (int i = 0; i < rootCanvases.Count; i++)
            {
                if (rootCanvases[i].gameObject.activeSelf)
                {
                    anyActive = true;
                    break;
                }
            }

            bool targetState = !anyActive;
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Toggle 2D Canvas Preview");

            for (int i = 0; i < rootCanvases.Count; i++)
            {
                Undo.RecordObject(rootCanvases[i].gameObject, "Toggle 2D Canvas Preview");
                rootCanvases[i].gameObject.SetActive(targetState);
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            Debug.Log($"[Table3DWhiteboxBuilder] 已將 2D Canvas 預覽切換為：{(targetState ? "顯示（含 HUD 疊加）" : "隱藏（純 3D 牌桌構圖）")}。");
        }

        #region URP & Scene Setup

        private static bool VerifyUrpDualRendererSetup()
        {
            UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(UrpAssetPath);
            if (urpAsset == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到 UniversalRP.asset",
                    $"請確認 {UrpAssetPath} 存在並已設定雙 Renderer。",
                    "確定");
                return false;
            }

            SerializedObject so = new SerializedObject(urpAsset);
            SerializedProperty listProp = so.FindProperty("m_RendererDataList");
            if (listProp == null || !listProp.isArray || listProp.arraySize <= Holdem3DRendererIndex)
            {
                EditorUtility.DisplayDialog(
                    "URP Renderer List 未完整設定",
                    $"請確認 {UrpAssetPath} 的 Renderer List 至少有 2 項（Index 0 = Renderer2D，Index 1 = Holdem3D_Renderer）。",
                    "確定");
                return false;
            }

            Object renderer1 = listProp.GetArrayElementAtIndex(Holdem3DRendererIndex).objectReferenceValue;
            Object expected3DRenderer = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(Renderer3DAssetPath);

            if (renderer1 == null || (expected3DRenderer != null && renderer1 != expected3DRenderer))
            {
                Debug.LogWarning(
                    $"[Table3DWhiteboxBuilder] UniversalRP.asset Index {Holdem3DRendererIndex} 目前為 '{(renderer1 != null ? renderer1.name : "null")}'，" +
                    $"預期為 '{Renderer3DAssetPath}'。請於 Inspector 檢查 Renderer List。");
            }
            else
            {
                Debug.Log($"[Table3DWhiteboxBuilder] 已驗證 {UrpAssetPath} Renderer List Index {Holdem3DRendererIndex} = {renderer1.name}。");
            }

            // 確保 URP 資產允許 Spot Light（Additional Light）投射軟陰影，不影響 2D Renderer2D
            bool urpChanged = false;
            SerializedProperty addShadowProp = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addShadowProp != null && !addShadowProp.boolValue)
            {
                addShadowProp.boolValue = true;
                urpChanged = true;
            }

            SerializedProperty softShadowProp = so.FindProperty("m_SoftShadowsSupported");
            if (softShadowProp != null && !softShadowProp.boolValue)
            {
                softShadowProp.boolValue = true;
                urpChanged = true;
            }

            if (urpChanged)
            {
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(urpAsset);
                Debug.Log("[Table3DWhiteboxBuilder] 已透過 Unity API 於 UniversalRP.asset 開啟 Additional Light Shadows 與 Soft Shadows，確保吊燈 Spot Light 陰影生效。");
            }

            return true;
        }

        private static bool Ensure3DSceneAssetExists()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Target3DScenePath) != null)
            {
                return true;
            }

            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Source2DScenePath) == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到來源場景",
                    $"無法複製場景，找不到 {Source2DScenePath}。",
                    "確定");
                return false;
            }

            bool copied = AssetDatabase.CopyAsset(Source2DScenePath, Target3DScenePath);
            if (!copied)
            {
                EditorUtility.DisplayDialog(
                    "場景複製失敗",
                    $"無法將 {Source2DScenePath} 複製為 {Target3DScenePath}。",
                    "確定");
                return false;
            }

            AssetDatabase.Refresh();
            Debug.Log($"[Table3DWhiteboxBuilder] 已從 {Source2DScenePath} 複製建立獨立 3D 場景：{Target3DScenePath}。");
            return true;
        }

        private static void DisableScene2DGlobalLights(Scene scene)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            int disabledCount = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                Light2D[] lights2D = roots[i].GetComponentsInChildren<Light2D>(true);
                for (int j = 0; j < lights2D.Length; j++)
                {
                    Light2D l2d = lights2D[j];
                    if (l2d.lightType == Light2D.LightType.Global || l2d.gameObject.name.Contains("Global Light 2D"))
                    {
                        if (l2d.gameObject.activeSelf)
                        {
                            Undo.RecordObject(l2d.gameObject, "Disable Global Light 2D");
                            l2d.gameObject.SetActive(false);
                            disabledCount++;
                        }
                    }
                }
            }

            if (disabledCount > 0)
            {
                Debug.Log($"[Table3DWhiteboxBuilder] 已於 SampleScene_3D 停用 {disabledCount} 個 2D Global Light。");
            }
        }

        private static Camera ConfigureMainCameraFor3D(Scene scene)
        {
            Camera mainCam = null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length && mainCam == null; i++)
            {
                Camera[] cams = roots[i].GetComponentsInChildren<Camera>(true);
                for (int j = 0; j < cams.Length; j++)
                {
                    if (cams[j].CompareTag("MainCamera") || cams[j].gameObject.name == "Main Camera")
                    {
                        mainCam = cams[j];
                        break;
                    }
                }
            }

            if (mainCam == null)
            {
                GameObject camObj = new GameObject("Main Camera");
                camObj.tag = "MainCamera";
                Undo.RegisterCreatedObjectUndo(camObj, "Create Main Camera");
                mainCam = camObj.AddComponent<Camera>();
                camObj.AddComponent<AudioListener>();
            }

            Undo.RecordObject(mainCam.transform, "Configure 3D Main Camera Transform");
            mainCam.transform.position = CameraPosition;
            mainCam.transform.eulerAngles = CameraEuler;

            Undo.RecordObject(mainCam, "Configure 3D Main Camera Settings");
            mainCam.orthographic = false;
            mainCam.fieldOfView = 40f;
            mainCam.nearClipPlane = 0.05f;
            mainCam.farClipPlane = 40f;
            mainCam.clearFlags = CameraClearFlags.SolidColor;
            mainCam.backgroundColor = HexColor("#090C11");

            UniversalAdditionalCameraData urpCamData = mainCam.GetComponent<UniversalAdditionalCameraData>();
            if (urpCamData == null)
            {
                urpCamData = Undo.AddComponent<UniversalAdditionalCameraData>(mainCam.gameObject);
            }

            Undo.RecordObject(urpCamData, "Configure URP 3D Camera Data");
            urpCamData.SetRenderer(Holdem3DRendererIndex);
            urpCamData.renderPostProcessing = true;
            EditorUtility.SetDirty(urpCamData);

            return mainCam;
        }

        #endregion

        #region Materials (URP/Lit)

        private struct TableMaterials
        {
            public Material WalnutWood;
            public Material InkFelt;
            public Material RoomBackdrop;
            public Material LampMetal;
            public Material LampBulb;
            public Material CardBackPlaceholder;
            public Material CardFrontPlaceholder;
            public Material DeckStack;
        }

        private static TableMaterials CreateOrLoadWhiteboxMaterials()
        {
            EnsureFolderExists("Assets", "Materials");
            EnsureFolderExists("Assets/Materials", "Table3D");

            return new TableMaterials
            {
                WalnutWood = CreateOrUpdateLitMaterial("Mat_WalnutWood.mat", HexColor("#1D1512"), smoothness: 0.32f, metallic: 0.05f),
                InkFelt = CreateOrUpdateLitMaterial("Mat_InkFelt.mat", HexColor("#131B1D"), smoothness: 0.06f, metallic: 0.0f),
                RoomBackdrop = CreateOrUpdateLitMaterial("Mat_RoomBackdrop.mat", HexColor("#0C1016"), smoothness: 0.08f, metallic: 0.0f),
                LampMetal = CreateOrUpdateLitMaterial("Mat_LampMetal.mat", HexColor("#1C2026"), smoothness: 0.48f, metallic: 0.78f),
                LampBulb = CreateOrUpdateLitMaterial("Mat_LampBulb.mat", HexColor("#EEF5FF"), smoothness: 0.25f, metallic: 0.0f, emissionColor: HexColor("#D8E8FF") * 2.4f),
                CardBackPlaceholder = CreateOrUpdateLitMaterial("Mat_CardPlaceholder_Back.mat", HexColor("#3A1419"), smoothness: 0.22f, metallic: 0.05f),
                CardFrontPlaceholder = CreateOrUpdateLitMaterial("Mat_CardPlaceholder_Front.mat", HexColor("#D9D2C5"), smoothness: 0.16f, metallic: 0.0f),
                DeckStack = CreateOrUpdateLitMaterial("Mat_DeckStack.mat", HexColor("#2A181C"), smoothness: 0.18f, metallic: 0.05f)
            };
        }

        private static Material CreateOrUpdateLitMaterial(
            string fileName,
            Color baseColor,
            float smoothness,
            float metallic,
            Color? emissionColor = null)
        {
            string fullPath = $"{MaterialsFolder}/{fileName}";
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null)
            {
                Debug.LogError("[Table3DWhiteboxBuilder] 找不到 Universal Render Pipeline/Lit Shader！");
                litShader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(fullPath);
            if (mat == null)
            {
                mat = new Material(litShader);
                AssetDatabase.CreateAsset(mat, fullPath);
            }
            else if (mat.shader != litShader)
            {
                mat.shader = litShader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);

            if (emissionColor.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor.Value);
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

        #region Table Whitebox, Lighting & Post-Processing

        private static void BuildEnvironmentAndTable(Transform root, TableMaterials mats)
        {
            GameObject tableGroup = CreateChild("TableGeometry", root);

            // 1. 胡桃木主桌板（上表面位於 TableTopY = 0.78m）
            CreatePrimitiveChild(
                "Table_WalnutFrame",
                PrimitiveType.Cube,
                tableGroup.transform,
                localPos: new Vector3(0f, TableTopY - TableFrameThickness * 0.5f, 0f),
                localScale: new Vector3(TableFrameWidth, TableFrameThickness, TableFrameDepth),
                material: mats.WalnutWood,
                castShadows: true);

            // 2. 防反光暗墨毛氈桌面（略高於胡桃木框 4mm，避免 Z-Fighting）
            CreatePrimitiveChild(
                "Table_InkFelt",
                PrimitiveType.Cube,
                tableGroup.transform,
                localPos: new Vector3(0f, TableTopY - FeltThickness * 0.5f + 0.004f, 0f),
                localScale: new Vector3(FeltWidth, FeltThickness, FeltDepth),
                material: mats.InkFelt,
                castShadows: false);

            // 3. 四根胡桃木桌腳
            float legHeight = TableTopY - TableFrameThickness;
            float legX = TableFrameWidth * 0.5f - 0.14f;
            float legZ = TableFrameDepth * 0.5f - 0.14f;
            Vector3[] legPositions =
            {
                new Vector3(-legX, legHeight * 0.5f, -legZ),
                new Vector3( legX, legHeight * 0.5f, -legZ),
                new Vector3(-legX, legHeight * 0.5f,  legZ),
                new Vector3( legX, legHeight * 0.5f,  legZ)
            };

            for (int i = 0; i < legPositions.Length; i++)
            {
                CreatePrimitiveChild(
                    $"Table_Leg_{i + 1}",
                    PrimitiveType.Cube,
                    tableGroup.transform,
                    localPos: legPositions[i],
                    localScale: new Vector3(0.10f, legHeight, 0.10f),
                    material: mats.WalnutWood,
                    castShadows: true);
            }

            // 4. 外圍暗色地板與背景幕牆（避免鏡頭邊緣露空）
            GameObject roomGroup = CreateChild("RoomBackdrop", root);
            CreatePrimitiveChild(
                "Room_Floor",
                PrimitiveType.Cube,
                roomGroup.transform,
                localPos: new Vector3(0f, -0.05f, 0.4f),
                localScale: new Vector3(12f, 0.1f, 12f),
                material: mats.RoomBackdrop,
                castShadows: false);

            CreatePrimitiveChild(
                "Room_BackWall",
                PrimitiveType.Cube,
                roomGroup.transform,
                localPos: new Vector3(0f, 2.2f, 3.2f),
                localScale: new Vector3(12f, 5.0f, 0.15f),
                material: mats.RoomBackdrop,
                castShadows: false);

            CreatePrimitiveChild(
                "Room_LeftWall",
                PrimitiveType.Cube,
                roomGroup.transform,
                localPos: new Vector3(-4.2f, 2.2f, 0.4f),
                localScale: new Vector3(0.15f, 5.0f, 10f),
                material: mats.RoomBackdrop,
                castShadows: false);

            CreatePrimitiveChild(
                "Room_RightWall",
                PrimitiveType.Cube,
                roomGroup.transform,
                localPos: new Vector3(4.2f, 2.2f, 0.4f),
                localScale: new Vector3(0.15f, 5.0f, 10f),
                material: mats.RoomBackdrop,
                castShadows: false);
        }

        private static void BuildLightingAndPendant(
            Transform root,
            TableMaterials mats,
            out Light spotLight,
            out Light warmFillLight)
        {
            GameObject lightGroup = CreateChild("Lighting_Rig", root);

            // 1. 極簡工業風吊燈模型（y = 2.45m）
            GameObject pendant = CreateChild("PendantLamp", lightGroup.transform);
            pendant.transform.localPosition = new Vector3(0f, 2.45f, -0.04f);

            // 吊線
            CreatePrimitiveChild(
                "Lamp_Cord",
                PrimitiveType.Cylinder,
                pendant.transform,
                localPos: new Vector3(0f, 0.65f, 0f),
                localScale: new Vector3(0.018f, 0.65f, 0.018f),
                material: mats.LampMetal,
                castShadows: false);

            // 深金屬燈罩（外擴碟狀）
            CreatePrimitiveChild(
                "Lamp_ShadeTop",
                PrimitiveType.Cylinder,
                pendant.transform,
                localPos: new Vector3(0f, 0.06f, 0f),
                localScale: new Vector3(0.14f, 0.05f, 0.14f),
                material: mats.LampMetal,
                castShadows: false);

            CreatePrimitiveChild(
                "Lamp_ShadeRim",
                PrimitiveType.Cylinder,
                pendant.transform,
                localPos: new Vector3(0f, 0.0f, 0f),
                localScale: new Vector3(0.44f, 0.025f, 0.44f),
                material: mats.LampMetal,
                castShadows: false);

            // 微發光燈泡球體
            CreatePrimitiveChild(
                "Lamp_Bulb",
                PrimitiveType.Sphere,
                pendant.transform,
                localPos: new Vector3(0f, -0.04f, 0f),
                localScale: new Vector3(0.085f, 0.085f, 0.085f),
                material: mats.LampBulb,
                castShadows: false);

            // 2. 主燈：1 盞朝下冷白 Spot Light（#DDE9F7、放寬至 80° 並微降強度防牌面過曝、開啟 Soft Shadows）
            GameObject spotObj = CreateChild("Overhead_SpotLight", lightGroup.transform);
            spotObj.transform.localPosition = new Vector3(0f, 2.34f, 0.02f);
            spotObj.transform.localEulerAngles = new Vector3(90f, 0f, 0f);
            spotLight = spotObj.AddComponent<Light>();
            spotLight.type = LightType.Spot;
            spotLight.color = HexColor("#DDE9F7");
            spotLight.intensity = 7.2f;
            spotLight.range = 7.2f;
            spotLight.spotAngle = 80f;
            spotLight.innerSpotAngle = 52f;
            spotLight.shadows = LightShadows.Soft;
            spotLight.shadowStrength = 0.68f;
            spotLight.shadowBias = 0.02f;
            spotLight.shadowNormalBias = 0.25f;

            // 3. 補光：1 盞玩家桌沿微弱暖橘點光（關閉陰影，預作未來 10 根命火蠟燭的暖色反差）
            GameObject fillObj = CreateChild("PlayerEdge_WarmFillLight", lightGroup.transform);
            fillObj.transform.localPosition = new Vector3(-0.08f, 1.08f, -0.84f);
            warmFillLight = fillObj.AddComponent<Light>();
            warmFillLight.type = LightType.Point;
            warmFillLight.color = HexColor("#FFAA5C");
            warmFillLight.intensity = 0.95f;
            warmFillLight.range = 2.8f;
            warmFillLight.shadows = LightShadows.None;
        }

        private static void ConfigureProjectorFriendlyAmbient()
        {
            // 投影機友善環境光：Flat 模式低明度冷石板藍灰（#1E2734），絕不設純黑
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = HexColor("#1E2734");
            RenderSettings.fog = false;
        }

        private static Volume BuildOrUpdatePostProcessVolume(Transform root)
        {
            EnsureFolderExists("Assets", "Settings");

            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            if (!profile.TryGet(out Bloom bloom))
            {
                bloom = profile.Add<Bloom>(true);
            }
            bloom.active = true;
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.40f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.22f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.50f;

            if (!profile.TryGet(out Vignette vignette))
            {
                vignette = profile.Add<Vignette>(true);
            }
            vignette.active = true;
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.26f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.38f;
            vignette.color.overrideState = true;
            vignette.color.value = HexColor("#07090E");

            EditorUtility.SetDirty(profile);

            GameObject volObj = CreateChild("PostProcess_GlobalVolume", root);
            Volume volume = volObj.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;
            return volume;
        }

        #endregion

        #region Anchors & Whitebox Placeholders

        private static void BuildAnchorsAndPlaceholders(
            Transform root,
            TableMaterials mats,
            out Transform[] bossAnchors,
            out Transform[] communityAnchors,
            out Transform[] playerAnchors,
            out Transform deckAnchor,
            out Transform[] candleAnchors,
            out Transform bossPresenceAnchor)
        {
            GameObject anchorsRoot = CreateChild("Table3D_Anchors", root);

            // 1. Boss 2 張手牌錨點（遠側推遠，朝鏡頭微傾 14°）
            GameObject bossGroup = CreateChild("BossCardAnchors", anchorsRoot.transform);
            bossAnchors = new Transform[BossCardPositions.Length];
            for (int i = 0; i < BossCardPositions.Length; i++)
            {
                GameObject anchor = CreateChild($"BossCardAnchor_{i}", bossGroup.transform);
                anchor.transform.localPosition = BossCardPositions[i];
                anchor.transform.localEulerAngles = new Vector3(-14f, 0f, 0f);
                CreateCardPlaceholder(anchor.transform, mats.CardBackPlaceholder, 1f);
                bossAnchors[i] = anchor.transform;
            }

            // 2. 公開牌 5 張錨點（中央均勻一排，朝鏡頭微傾 14° 防反光）
            GameObject communityGroup = CreateChild("CommunityCardAnchors", anchorsRoot.transform);
            communityAnchors = new Transform[CommunityCardPositions.Length];
            for (int i = 0; i < CommunityCardPositions.Length; i++)
            {
                GameObject anchor = CreateChild($"CommunityCardAnchor_{i}", communityGroup.transform);
                anchor.transform.localPosition = CommunityCardPositions[i];
                anchor.transform.localEulerAngles = new Vector3(-14f, 0f, 0f);
                CreateCardPlaceholder(anchor.transform, mats.CardFrontPlaceholder, 1f);
                communityAnchors[i] = anchor.transform;
            }

            // 3. 玩家 2 張手牌錨點（近側略縮 0.85x、傾角 36° 模擬手持視角，上緣不壓公牌、下緣避開底部按鈕）
            GameObject playerGroup = CreateChild("PlayerCardAnchors", anchorsRoot.transform);
            playerAnchors = new Transform[PlayerCardPositions.Length];
            for (int i = 0; i < PlayerCardPositions.Length; i++)
            {
                GameObject anchor = CreateChild($"PlayerCardAnchor_{i}", playerGroup.transform);
                anchor.transform.localPosition = PlayerCardPositions[i];
                anchor.transform.localEulerAngles = new Vector3(-36f, 0f, 0f);
                CreateCardPlaceholder(anchor.transform, mats.CardFrontPlaceholder, PlayerCardScaleFactor);
                playerAnchors[i] = anchor.transform;
            }

            // 4. 桌右上方莊家側薄牌堆錨點（貼近單張 Card3D 比例 0.21 × 0.045 × 0.30m，避開敵方紫火、公牌、所有蠟燭與右側情報欄）
            GameObject deckObj = CreateChild("DeckAnchor", anchorsRoot.transform);
            deckObj.transform.localPosition = new Vector3(0.80f, TableTopY + 0.004f, 0.44f);
            deckObj.transform.localEulerAngles = new Vector3(0f, -10f, 0f);
            CreatePrimitiveChild(
                "PlaceholderMesh",
                PrimitiveType.Cube,
                deckObj.transform,
                localPos: new Vector3(0f, 0.0225f, 0f),
                localScale: new Vector3(0.21f, 0.045f, 0.30f),
                material: mats.DeckStack,
                castShadows: true);
            deckAnchor = deckObj.transform;

            // 5. 10 根命火蠟燭錨點（索引 0..9 由內向外對稱排列，完全避開牌堆、9 張牌與四角玻璃 HUD）
            Vector3[] defaultCandlePositions =
            {
                new Vector3(-0.46f, TableTopY + 0.004f, -0.48f),
                new Vector3( 0.46f, TableTopY + 0.004f, -0.48f),
                new Vector3(-0.62f, TableTopY + 0.004f, -0.38f),
                new Vector3( 0.62f, TableTopY + 0.004f, -0.38f),
                new Vector3(-0.74f, TableTopY + 0.004f, -0.24f),
                new Vector3( 0.74f, TableTopY + 0.004f, -0.24f),
                new Vector3(-0.82f, TableTopY + 0.004f, -0.06f),
                new Vector3( 0.82f, TableTopY + 0.004f, -0.08f),
                new Vector3(-0.86f, TableTopY + 0.004f,  0.12f),
                new Vector3( 0.86f, TableTopY + 0.004f,  0.08f)
            };

            GameObject candleGroup = CreateChild("CandleAnchors", anchorsRoot.transform);
            candleAnchors = new Transform[defaultCandlePositions.Length];
            for (int i = 0; i < defaultCandlePositions.Length; i++)
            {
                GameObject candleAnchor = CreateChild($"CandleAnchor_{i}", candleGroup.transform);
                candleAnchor.transform.localPosition = defaultCandlePositions[i];
                candleAnchors[i] = candleAnchor.transform;
            }

            // 6. Boss「墨」對面座位陰影處錨點（供步驟 21-B 放暗影與追視眼球）
            GameObject bossPresenceObj = CreateChild("BossPresenceAnchor", anchorsRoot.transform);
            bossPresenceObj.transform.localPosition = new Vector3(0.00f, 1.00f, 0.92f);
            bossPresenceObj.transform.localEulerAngles = new Vector3(0f, 180f, 0f);
            bossPresenceAnchor = bossPresenceObj.transform;
        }

        private static void CreateCardPlaceholder(Transform parent, Material mat, float scaleFactor)
        {
            CreatePrimitiveChild(
                "PlaceholderMesh",
                PrimitiveType.Cube,
                parent,
                localPos: Vector3.zero,
                localScale: CardPlaceholderScale * scaleFactor,
                material: mat,
                castShadows: true);
        }

        private static void WireTable3DLayoutRef(
            Table3DLayoutRef layoutRef,
            Camera mainCam,
            Volume volume,
            Transform[] bossAnchors,
            Transform[] communityAnchors,
            Transform[] playerAnchors,
            Transform deckAnchor,
            Transform[] candleAnchors,
            Transform bossPresenceAnchor,
            Light spotLight,
            Light warmFillLight)
        {
            SerializedObject so = new SerializedObject(layoutRef);
            SetObjRef(so, "mainCamera", mainCam);
            SetObjRef(so, "postProcessVolume", volume);
            SetTransformArray(so, "bossCardAnchors", bossAnchors);
            SetTransformArray(so, "communityCardAnchors", communityAnchors);
            SetTransformArray(so, "playerCardAnchors", playerAnchors);
            SetObjRef(so, "deckAnchor", deckAnchor);
            SetTransformArray(so, "candleAnchors", candleAnchors);
            SetObjRef(so, "bossPresenceAnchor", bossPresenceAnchor);
            SetObjRef(so, "overheadSpotLight", spotLight);
            SetObjRef(so, "playerWarmFillLight", warmFillLight);
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(layoutRef);
        }

        #endregion

        #region Utilities

        private static GameObject CreateChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreatePrimitiveChild(
            string name,
            PrimitiveType primitiveType,
            Transform parent,
            Vector3 localPos,
            Vector3 localScale,
            Material material,
            bool castShadows)
        {
            GameObject go = GameObject.CreatePrimitive(primitiveType);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                if (material != null) mr.sharedMaterial = material;
                mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }

            return go;
        }

        private static void DestroyExistingRootByName(Scene scene, string rootName)
        {
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == rootName)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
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

        private static Color HexColor(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.magenta;
        }

        private static void SetObjRef(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetTransformArray(SerializedObject so, string propName, Transform[] values)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null || !prop.isArray || values == null) return;

            prop.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        #endregion
    }
}
#endif
